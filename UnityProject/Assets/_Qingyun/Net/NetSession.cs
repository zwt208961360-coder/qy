using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using Qingyun.Net.Wire;

namespace Qingyun.Net
{
    public enum NetSessionState
    {
        Idle = 0,
        Hosting = 1,      // listening (host is also a player)
        Connecting = 2,   // client waiting for connection + approval
        Joined = 3        // client connected and approved
    }

    /// <summary>
    /// Host/join by IP:port over Netcode for GameObjects + Unity Transport. Uses only custom named messages
    /// (no NetworkObjects, no scene management), so no prefab setup is needed. Created by NetBootstrap.
    /// Host-authoritative: host = server + player 0; max MaxPlayers.
    /// </summary>
    public sealed class NetSession : MonoBehaviour
    {
        // ---- message names (named messages through CustomMessagingManager) ----
        public const string MsgInput = "qy.in";        // client -> server, unreliable sequenced
        public const string MsgSnap = "qy.snap";       // server -> client, unreliable sequenced (reliable fragmented if big)
        public const string MsgEvents = "qy.ev";       // server -> client, reliable
        public const string MsgRoster = "qy.roster";   // server -> client, reliable (lobby / start / end)
        public const string MsgReady = "qy.ready";     // client -> server, reliable
        public const string MsgPing = "qy.ping";       // server -> client, unreliable
        public const string MsgPong = "qy.pong";       // client -> server, unreliable
        public const string MsgRoomState = "qy.room";  // server -> client, reliable (3v3 room state)
        public const string MsgRoomCmd = "qy.rcmd";    // client -> server, reliable (3v3 room command)
        public const string MsgChat = "qy.chat";       // both ways, reliable (client -> server -> everyone)
        public const string MsgResult = "qy.res";      // server -> client, reliable (match results)

        public const int SnapshotUnreliableMaxBytes = 1100;
        public const float PingInterval = 1f;
        public const float TimeoutSeconds = 8f;
        public const float ConnectTimeoutSeconds = 12f;

        /// <summary>Optional Unity Relay provider (registered by Qingyun.Net.UGS when QY_UGS is defined).</summary>
        public static INetRelayProvider RelayProvider;

        /// <summary>Override the build id used for the handshake (default Application.version).</summary>
        public static string BuildIdOverride;

        public static string BuildId
        {
            get { return string.IsNullOrEmpty(BuildIdOverride) ? Application.version : BuildIdOverride; }
        }

        public static NetSession Current { get; private set; }

        public int MaxPlayers = 2;

        // ---- state -----------------------------------------------------------------------
        public NetSessionState State { get; private set; }
        public string LastReason { get; private set; }
        public string LocalNick { get; private set; }
        public bool IsHost { get { return State == NetSessionState.Hosting; } }
        public bool IsJoined { get { return State == NetSessionState.Joined; } }
        public bool IsActive { get { return State != NetSessionState.Idle; } }
        public ulong LocalClientId { get { return _nm != null ? _nm.LocalClientId : 0UL; } }
        public RosterMsg Roster { get { return _roster; } }
        public UnityTransport Transport { get { return _utp; } }
        public string RelayJoinCode { get; private set; }

        // ---- 3v3 room (mode Arena3v3) ----
        /// <summary>Host only: authoritative room model (null unless the mode is Arena3v3).</summary>
        public RoomModel Room { get; private set; }
        private readonly RoomState _roomReplica = new RoomState();
        private bool _hasReplica;
        private readonly ChatLimiter _chatLimiter = new ChatLimiter();
        private readonly RoomCmd _rxCmd = new RoomCmd();
        private readonly ChatMsg _rxChat = new ChatMsg();
        private readonly MatchResultMsg _rxResult = new MatchResultMsg();
        private double _cdAcc;
        public bool IsArena { get { return _roster.Mode == NetGameMode.Arena3v3; } }
        /// <summary>Room state: authoritative on the host, last received replica on guests (null before the first message).</summary>
        public RoomState ArenaState { get { return Room != null ? Room.State : (_hasReplica ? _roomReplica : null); } }
        public ushort ListenPort { get; private set; }

        /// <summary>Round trip time to the host in ms (0 on the host itself).</summary>
        public int LocalRttMs
        {
            get
            {
                if (IsHost) return 0;
                int i = _roster.Find(LocalClientId);
                return i < 0 ? 0 : _roster.Entries[i].RttMs;
            }
        }

        public bool AllGuestsReady
        {
            get
            {
                for (int i = 0; i < _roster.Entries.Count; i++)
                {
                    RosterEntry e = _roster.Entries[i];
                    if (e.Slot != 0 && !e.Ready) return false;
                }
                return true;
            }
        }

        // ---- events ----------------------------------------------------------------------
        public event Action<NetSessionState, string> StateChanged;
        public event Action<RosterMsg> RosterChanged;
        public event Action<ulong, string> PeerJoined;                 // host: clientId, nick
        public event Action<ulong, string> PeerLeft;                   // host: clientId, reason
        public event Action<ulong, InputFrameMsg> InputReceived;       // host
        public event Action<SnapshotMsg> SnapshotReceived;             // client (instance reused: copy if you keep it)
        public event Action<List<NetEvent>> EventsReceived;            // client
        public event Action<RoomState> RoomChanged;                    // host + client
        public event Action<ChatMsg> ChatReceived;                     // host + client
        public event Action<MatchResultMsg> ResultReceived;            // client
        public event Action<string> RoomError;                         // host local command rejected (Chinese text)
        public event Action CountdownFinished;                         // host: start the match now

        // ---- internals -------------------------------------------------------------------
        private NetworkManager _nm;
        private UnityTransport _utp;
        private bool _hooked;
        private bool _handlersRegistered;
        private readonly List<string> _registered = new List<string>();
        private RosterMsg _roster = new RosterMsg();
        private readonly Dictionary<ulong, string> _pendingNicks = new Dictionary<ulong, string>();
        private readonly Dictionary<ulong, double> _lastPong = new Dictionary<ulong, double>();
        private readonly InputFrameMsg _rxInput = new InputFrameMsg();
        private readonly SnapshotMsg _rxSnap = new SnapshotMsg();
        private readonly List<NetEvent> _rxEvents = new List<NetEvent>();
        private readonly ByteWriter _txInput = new ByteWriter(128);
        private readonly ByteWriter _txSnap = new ByteWriter(2048);
        private double _connectStart;
        private double _lastRx;
        private double _nextPing;
        private Action _deferredStart;

        public int LastSnapshotBytes { get; private set; }
        public long BytesSent { get; private set; }
        public long BytesReceived { get; private set; }

        private static double Now { get { return Time.realtimeSinceStartupAsDouble; } }
        private static uint NowMs { get { return unchecked((uint)(Time.realtimeSinceStartupAsDouble * 1000.0)); } }

        public void Bind(NetworkManager nm, UnityTransport utp)
        {
            _nm = nm;
            _utp = utp;
            Current = this;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_nm != null && (_nm.IsListening || _nm.ShutdownInProgress))
            {
                UnhookCallbacks();
                UnregisterHandlers();
            }
        }

        // =================================================================================
        //  Host / Join
        // =================================================================================
        /// <summary>Start hosting on all interfaces at the given port (default 7777).</summary>
        public bool StartHost(ushort port, string nick, NetGameMode mode)
        {
            return StartHostCore(port, nick, mode, false);
        }

        /// <summary>Join "ip", "ip:port" (default port 7777). Returns false on a bad address.</summary>
        public bool StartJoin(string endpoint, string nick)
        {
            string host; ushort port;
            if (!Endpoint.TryParse(endpoint, out host, out port))
            {
                SetState(State, "地址格式不正确, 例如 192.168.1.10:7777");
                return false;
            }
            return StartClientCore(host, port, nick, false);
        }

        /// <summary>Host through Unity Relay (needs QY_UGS + UGS packages). onJoinCode gets the code to share.</summary>
        public void StartHostRelay(string nick, NetGameMode mode, Action<string> onJoinCode, Action<string> onError)
        {
            if (RelayProvider == null) { onError("未启用 Unity Relay (需定义 QY_UGS 并安装 UGS 包, 见 NET_UNITY.md)"); return; }
            if (State != NetSessionState.Idle || _nm.ShutdownInProgress) { onError("请先关闭当前连接"); return; }
            RelayProvider.PrepareHost(_utp, Mathf.Max(1, MaxPlayers - 1), (code, err) =>
            {
                if (err != null) { onError(err); return; }
                if (!StartHostCore(0, nick, mode, true)) { onError(LastReason ?? "启动失败"); return; }
                RelayJoinCode = code;
                onJoinCode(code);
            });
        }

        /// <summary>Join through Unity Relay with a join code.</summary>
        public void StartJoinRelay(string joinCode, string nick, Action<string> onError)
        {
            if (RelayProvider == null) { onError("未启用 Unity Relay (需定义 QY_UGS 并安装 UGS 包, 见 NET_UNITY.md)"); return; }
            if (State != NetSessionState.Idle || _nm.ShutdownInProgress) { onError("请先关闭当前连接"); return; }
            RelayProvider.PrepareClient(_utp, (joinCode ?? "").Trim(), err =>
            {
                if (err != null) { onError(err); return; }
                if (!StartClientCore(null, 0, nick, true)) onError(LastReason ?? "连接失败");
            });
        }

        private bool StartHostCore(ushort port, string nick, NetGameMode mode, bool relay)
        {
            if (_nm == null) return false;
            if (State != NetSessionState.Idle) return false;
            if (_nm.ShutdownInProgress) { SetState(State, "上一次连接仍在关闭, 请稍候再试"); return false; }
            if (port == 0 && !relay) port = Endpoint.DefaultPort;

            LocalNick = Handshake.SanitizeNick(nick);
            ListenPort = port;
            RelayJoinCode = null;
            _roster = new RosterMsg();
            _roster.Mode = mode;
            _roster.Phase = RoomPhase.Lobby;
            _pendingNicks.Clear();
            _lastPong.Clear();

            if (!relay) _utp.SetConnectionData("127.0.0.1", port, "0.0.0.0");   // (server address, port, listen address)
            ApplyTransportTimeouts();
            _nm.ConnectionApprovalCallback = ApproveConnection;
            HookCallbacks();

            bool ok;
            try { ok = _nm.StartHost(); }
            catch (Exception e) { Debug.LogException(e); ok = false; }
            if (!ok)
            {
                UnhookCallbacks();
                SetState(NetSessionState.Idle, "无法创建房间: 端口 " + port + " 可能已被占用");
                return false;
            }

            RegisterHandlers();
            SetupRoomForMode(mode);
            RosterEntry me;
            me.ClientId = _nm.LocalClientId;
            me.Nick = LocalNick;
            me.Ready = true;
            me.RttMs = 0;
            me.ActorId = -1;
            me.Slot = 0;
            _roster.Entries.Add(me);
            _nextPing = Now + PingInterval;
            SetState(NetSessionState.Hosting, null);
            RaiseRoster();
            return true;
        }

        private bool StartClientCore(string host, ushort port, string nick, bool relay)
        {
            if (_nm == null) return false;
            if (State != NetSessionState.Idle) return false;
            if (_nm.ShutdownInProgress) { SetState(State, "上一次连接仍在关闭, 请稍候再试"); return false; }

            LocalNick = Handshake.SanitizeNick(nick);
            _roster = new RosterMsg();
            if (!relay) _utp.SetConnectionData(host, port);
            ApplyTransportTimeouts();
            _nm.NetworkConfig.ConnectionData = Handshake.Encode(BuildId, LocalNick);
            HookCallbacks();

            bool ok;
            try { ok = _nm.StartClient(); }
            catch (Exception e) { Debug.LogException(e); ok = false; }
            if (!ok)
            {
                UnhookCallbacks();
                SetState(NetSessionState.Idle, "无法启动客户端");
                return false;
            }
            RegisterHandlers();
            _connectStart = Now;
            _lastRx = Now;
            SetState(NetSessionState.Connecting, null);
            return true;
        }

        private void ApplyTransportTimeouts()
        {
#if !QY_NO_UTP_TIMEOUTS
            // If these members do not compile against your Unity Transport version, define QY_NO_UTP_TIMEOUTS.
            _utp.ConnectTimeoutMS = 1000;
            _utp.MaxConnectAttempts = 8;
            _utp.DisconnectTimeoutMS = 6000;
#endif
        }

        /// <summary>Leave / close the room. Safe to call at any time.</summary>
        public void Shutdown(string reason)
        {
            if (_nm == null) return;
            bool wasActive = State != NetSessionState.Idle;
            UnhookCallbacks();
            UnregisterHandlers();
            if (_nm.IsListening || _nm.IsServer || _nm.IsClient)
            {
                try { _nm.Shutdown(); }
                catch (Exception e) { Debug.LogException(e); }
            }
            _roster = new RosterMsg();
            _pendingNicks.Clear();
            _lastPong.Clear();
            RelayJoinCode = null;
            Room = null;
            _hasReplica = false;
            MaxPlayers = 2;
            if (wasActive || reason != null) SetState(NetSessionState.Idle, reason);
        }

        private void FailAndShutdown(string reason)
        {
            Shutdown(reason);
        }

        // =================================================================================
        //  Connection approval (host)
        // =================================================================================
        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            response.Pending = false;

            if (request.ClientNetworkId == NetworkManager.ServerClientId)
            {
                response.Approved = true;
                return;
            }

            HandshakePayload hello;
            string reason;
            if (!Handshake.Validate(request.Payload, BuildId, out hello, out reason))
            {
                response.Approved = false;
                response.Reason = reason;
                return;
            }
            if (_roster.Phase == RoomPhase.Playing)
            {
                response.Approved = false;
                response.Reason = "对局已开始, 暂时无法加入";
                return;
            }
            if (Room != null && Room.State.Phase != ArenaPhase.Lobby)
            {
                response.Approved = false;
                response.Reason = "房间正在倒计时或对局中, 暂时无法加入";
                return;
            }
            if (_roster.Entries.Count >= MaxPlayers)
            {
                response.Approved = false;
                response.Reason = "房间已满";
                return;
            }

            string nick = hello.Nick;
            int dup = 2;
            string baseNick = nick;
            while (NickTaken(nick)) { nick = baseNick + "#" + dup; dup++; }
            _pendingNicks[request.ClientNetworkId] = nick;
            response.Approved = true;
        }

        private bool NickTaken(string nick)
        {
            for (int i = 0; i < _roster.Entries.Count; i++) if (_roster.Entries[i].Nick == nick) return true;
            foreach (KeyValuePair<ulong, string> kv in _pendingNicks) if (kv.Value == nick) return true;
            return false;
        }

        // =================================================================================
        //  NGO callbacks
        // =================================================================================
        private void HookCallbacks()
        {
            if (_hooked) return;
            _nm.OnClientConnectedCallback += OnClientConnected;
            _nm.OnClientDisconnectCallback += OnClientDisconnect;
            _hooked = true;
        }

        private void UnhookCallbacks()
        {
            if (!_hooked || _nm == null) return;
            _nm.OnClientConnectedCallback -= OnClientConnected;
            _nm.OnClientDisconnectCallback -= OnClientDisconnect;
            _hooked = false;
        }

        private void OnClientConnected(ulong clientId)
        {
            if (_nm.IsServer)
            {
                if (clientId == _nm.LocalClientId) return;
                string nick;
                if (!_pendingNicks.TryGetValue(clientId, out nick)) nick = "玩家" + clientId;
                _pendingNicks.Remove(clientId);

                RosterEntry e;
                e.ClientId = clientId;
                e.Nick = nick;
                e.Ready = false;
                e.RttMs = 0;
                e.ActorId = -1;
                e.Slot = (byte)NextFreeSlot();
                _roster.Entries.Add(e);
                _lastPong[clientId] = Now;
                if (PeerJoined != null) PeerJoined(clientId, nick);
                if (Room != null)
                {
                    if (!Room.OnJoin(clientId, nick))
                    {
                        _roster.Entries.RemoveAt(_roster.Entries.Count - 1);
                        try { _nm.DisconnectClient(clientId); } catch (Exception ex) { Debug.LogException(ex); }
                        return;
                    }
                    BroadcastRoom();
                    HostSystemChat(nick + " 加入了房间", 0UL, false);
                }
                BroadcastRoster();
            }
            else
            {
                if (clientId != _nm.LocalClientId) return;
                _lastRx = Now;
                SetState(NetSessionState.Joined, null);
            }
        }

        private void OnClientDisconnect(ulong clientId)
        {
            if (_nm.IsServer)
            {
                if (clientId == _nm.LocalClientId) return;
                _pendingNicks.Remove(clientId);
                _lastPong.Remove(clientId);
                int i = _roster.Find(clientId);
                if (i < 0) return;
                string nick = _roster.Entries[i].Nick;
                _roster.Entries.RemoveAt(i);
                _chatLimiter.Forget(clientId);
                if (PeerLeft != null) PeerLeft(clientId, nick + " 已离线");
                if (Room != null)
                {
                    Room.OnLeave(clientId);
                    BroadcastRoom();
                    HostSystemChat(nick + " 离开了房间", 0UL, false);
                }
                BroadcastRoster();
            }
            else
            {
                string r = _nm.DisconnectReason;
                if (string.IsNullOrEmpty(r))
                {
                    r = State == NetSessionState.Joined
                        ? "与房主的连接已断开"
                        : "无法连接到房主: 请检查 IP/端口/防火墙, 并确认房主已创建房间";
                }
                FailAndShutdown(r);
            }
        }

        private int NextFreeSlot()
        {
            for (int s = 1; s < 16; s++)
            {
                bool used = false;
                for (int i = 0; i < _roster.Entries.Count; i++) if (_roster.Entries[i].Slot == s) { used = true; break; }
                if (!used) return s;
            }
            return 15;
        }

        // =================================================================================
        //  Messaging
        // =================================================================================
        private void RegisterHandlers()
        {
            if (_handlersRegistered) return;
            CustomMessagingManager cm = _nm.CustomMessagingManager;
            if (cm == null) return;
            Reg(cm, MsgInput, OnRawInput);
            Reg(cm, MsgReady, OnRawReady);
            Reg(cm, MsgPong, OnRawPong);
            Reg(cm, MsgSnap, OnRawSnap);
            Reg(cm, MsgEvents, OnRawEvents);
            Reg(cm, MsgRoster, OnRawRoster);
            Reg(cm, MsgPing, OnRawPing);
            Reg(cm, MsgRoomState, OnRawRoomState);
            Reg(cm, MsgRoomCmd, OnRawRoomCmd);
            Reg(cm, MsgChat, OnRawChat);
            Reg(cm, MsgResult, OnRawResult);
            _handlersRegistered = true;
        }

        private void Reg(CustomMessagingManager cm, string name, Action<ulong, byte[]> fn)
        {
            cm.RegisterNamedMessageHandler(name, (ulong sender, FastBufferReader reader) =>
            {
                byte[] data;
                try { reader.ReadValueSafe(out data); }
                catch (Exception) { return; }
                BytesReceived += data.Length;
                try { fn(sender, data); }
                catch (Exception e) { Debug.LogException(e); }
            });
            _registered.Add(name);
        }

        private void UnregisterHandlers()
        {
            if (!_handlersRegistered) { _registered.Clear(); return; }
            CustomMessagingManager cm = _nm != null ? _nm.CustomMessagingManager : null;
            if (cm != null)
            {
                for (int i = 0; i < _registered.Count; i++)
                {
                    try { cm.UnregisterNamedMessageHandler(_registered[i]); }
                    catch (Exception) { }
                }
            }
            _registered.Clear();
            _handlersRegistered = false;
        }

        private bool SendRaw(string name, ulong target, byte[] data, NetworkDelivery delivery)
        {
            if (_nm == null) return false;
            CustomMessagingManager cm = _nm.CustomMessagingManager;
            if (cm == null || !_nm.IsListening) return false;
            using (FastBufferWriter w = new FastBufferWriter(data.Length + 16, Allocator.Temp))
            {
                w.WriteValueSafe(data);
                cm.SendNamedMessage(name, target, w, delivery);
            }
            BytesSent += data.Length;
            return true;
        }

        // ---- client -> server ----
        /// <summary>Guest: send an input frame to the host (unreliable sequenced).</summary>
        public void SendInput(InputFrameMsg frame)
        {
            if (State != NetSessionState.Joined) return;
            _txInput.Reset();
            WireCodec.EncodeInput(frame, _txInput);
            SendRaw(MsgInput, NetworkManager.ServerClientId, _txInput.ToArray(), NetworkDelivery.UnreliableSequenced);
        }

        /// <summary>Guest: toggle ready in the lobby.</summary>
        public void SendReady(bool ready)
        {
            if (State != NetSessionState.Joined) return;
            SendRaw(MsgReady, NetworkManager.ServerClientId, new byte[] { ready ? (byte)1 : (byte)0 }, NetworkDelivery.ReliableSequenced);
        }

        // ---- server -> client ----
        /// <summary>Host: send a snapshot to one guest. Large snapshots fall back to reliable fragmented delivery.</summary>
        public void SendSnapshot(ulong clientId, SnapshotMsg snap)
        {
            if (!IsHost || clientId == LocalClientId) return;
            _txSnap.Reset();
            WireCodec.EncodeSnapshot(snap, _txSnap);
            LastSnapshotBytes = _txSnap.Length;
            NetworkDelivery d = _txSnap.Length <= SnapshotUnreliableMaxBytes
                ? NetworkDelivery.UnreliableSequenced
                : NetworkDelivery.ReliableFragmentedSequenced;
            SendRaw(MsgSnap, clientId, _txSnap.ToArray(), d);
        }

        /// <summary>Host: send one-shot events (reliable) to every guest.</summary>
        public void SendEventsToGuests(List<NetEvent> events)
        {
            if (!IsHost || events.Count == 0) return;
            byte[] data = WireCodec.EncodeEvents(events);
            for (int i = 0; i < _roster.Entries.Count; i++)
            {
                ulong id = _roster.Entries[i].ClientId;
                if (id == LocalClientId) continue;
                SendRaw(MsgEvents, id, data, NetworkDelivery.ReliableSequenced);
            }
        }

        // ---- roster / lobby control (host) ----
        public void HostSetMode(NetGameMode mode)
        {
            if (!IsHost || _roster.Phase != RoomPhase.Lobby) return;
            if (mode != NetGameMode.Arena3v3 && _roster.Entries.Count > 2) return;     // too many people for 2-player modes
            _roster.Mode = mode;
            SetupRoomForMode(mode);
            BroadcastRoster();
        }

        private void SetupRoomForMode(NetGameMode mode)
        {
            if (mode == NetGameMode.Arena3v3)
            {
                MaxPlayers = RoomState.SeatCount;
                if (Room == null)
                {
                    Room = new RoomModel(_nm.LocalClientId, LocalNick, Environment.TickCount);
                    for (int i = 0; i < _roster.Entries.Count; i++)
                        if (_roster.Entries[i].ClientId != _nm.LocalClientId) Room.OnJoin(_roster.Entries[i].ClientId, _roster.Entries[i].Nick);
                    BroadcastRoom();
                }
            }
            else
            {
                MaxPlayers = 2;
                Room = null;
            }
        }

        /// <summary>Host: mark the match as started; actorIds maps clientId to actor id (spawned by the bridge).</summary>
        public void HostBeginGame(uint seed, Dictionary<ulong, int> actorIds)
        {
            if (!IsHost) return;
            _roster.Phase = RoomPhase.Playing;
            _roster.Seed = seed;
            _roster.Text = "";
            for (int i = 0; i < _roster.Entries.Count; i++)
            {
                RosterEntry e = _roster.Entries[i];
                int aid;
                e.ActorId = (actorIds != null && actorIds.TryGetValue(e.ClientId, out aid)) ? (short)aid : (short)-1;
                _roster.Entries[i] = e;
            }
            BroadcastRoster();
        }

        public void HostEndGame(string text)
        {
            if (!IsHost) return;
            _roster.Phase = RoomPhase.Ended;
            _roster.Text = text ?? "";
            BroadcastRoster();
        }

        public void HostReturnToLobby()
        {
            if (!IsHost) return;
            _roster.Phase = RoomPhase.Lobby;
            _roster.Text = "";
            for (int i = 0; i < _roster.Entries.Count; i++)
            {
                RosterEntry e = _roster.Entries[i];
                e.ActorId = -1;
                e.Ready = e.Slot == 0;
                _roster.Entries[i] = e;
            }
            BroadcastRoster();
        }

        private void BroadcastRoster()
        {
            if (IsHost)
            {
                byte[] data = ControlCodec.EncodeRoster(_roster);
                for (int i = 0; i < _roster.Entries.Count; i++)
                {
                    ulong id = _roster.Entries[i].ClientId;
                    if (id == LocalClientId) continue;
                    SendRaw(MsgRoster, id, data, NetworkDelivery.ReliableFragmentedSequenced);
                }
            }
            RaiseRoster();
        }

        private void RaiseRoster()
        {
            if (RosterChanged != null) RosterChanged(_roster);
        }

        // =================================================================================
        //  3v3 room: commands, chat, results
        // =================================================================================
        private void RaiseRoomChanged()
        {
            if (RoomChanged != null) RoomChanged(ArenaState);
        }

        /// <summary>Host: rebroadcast the room state (reliable) after any change, and disconnect kicked players.</summary>
        public void BroadcastRoom()
        {
            if (!IsHost || Room == null) return;
            byte[] data = RoomCodec.EncodeState(Room.State);
            for (int i = 0; i < _roster.Entries.Count; i++)
            {
                ulong id = _roster.Entries[i].ClientId;
                if (id == LocalClientId) continue;
                SendRaw(MsgRoomState, id, data, NetworkDelivery.ReliableFragmentedSequenced);
            }
            RaiseRoomChanged();
            if (Room.PendingKicks.Count > 0)
            {
                List<ulong> kicks = new List<ulong>(Room.PendingKicks);
                Room.PendingKicks.Clear();
                for (int i = 0; i < kicks.Count; i++)
                {
                    try { _nm.DisconnectClient(kicks[i]); } catch (Exception ex) { Debug.LogException(ex); }
                }
            }
        }

        /// <summary>Send a room command. On the host it is applied immediately (errors via RoomError); on guests it goes to the host.</summary>
        public void SendRoomCmd(RoomCmd cmd)
        {
            if (IsHost && Room != null)
            {
                string err;
                if (!Room.Apply(LocalClientId, cmd, out err)) { if (RoomError != null) RoomError(err); return; }
                BroadcastRoom();
            }
            else if (State == NetSessionState.Joined)
            {
                SendRaw(MsgRoomCmd, NetworkManager.ServerClientId, RoomCodec.EncodeCmd(cmd), NetworkDelivery.ReliableSequenced);
            }
        }

        /// <summary>Post a chat line (max 120 chars, rate limited by the host: 3 messages / 5 s).</summary>
        public void SendChat(string text)
        {
            string t = ChatText.Sanitize(text);
            if (t == null) return;
            if (IsHost) HostPostChat(LocalClientId, t);
            else if (State == NetSessionState.Joined)
            {
                ChatMsg m = new ChatMsg(); m.SenderId = LocalClientId; m.Text = t;
                SendRaw(MsgChat, NetworkManager.ServerClientId, RoomCodec.EncodeChat(m), NetworkDelivery.ReliableSequenced);
            }
        }

        private void HostPostChat(ulong sender, string text)
        {
            if (!IsHost) return;
            if (!_chatLimiter.Allow(sender, Now))
            {
                if (sender == LocalClientId) { if (RoomError != null) RoomError("发言太快了, 请稍后再说"); }
                else HostSystemChat("发言太快了, 请稍后再说", sender, true);
                return;
            }
            ChatMsg m = new ChatMsg();
            m.SenderId = sender;
            m.Text = text;
            int i = _roster.Find(sender);
            m.Nick = i >= 0 ? _roster.Entries[i].Nick : "?";
            m.Team = TeamId.None;
            if (Room != null)
            {
                int seat = Room.State.FindSeat(sender);
                if (seat >= 0) m.Team = (byte)RoomState.TeamOf(seat);
            }
            BroadcastChat(m, 0UL, false);
        }

        /// <summary>Host: system line to everyone, or only to one client.</summary>
        public void HostSystemChat(string text, ulong onlyTo, bool useOnlyTo)
        {
            if (!IsHost) return;
            ChatMsg m = new ChatMsg(); m.System = true; m.Text = text; m.Nick = "系统"; m.SenderId = ulong.MaxValue;
            BroadcastChat(m, onlyTo, useOnlyTo);
        }

        private void BroadcastChat(ChatMsg m, ulong onlyTo, bool useOnlyTo)
        {
            byte[] data = RoomCodec.EncodeChat(m);
            for (int i = 0; i < _roster.Entries.Count; i++)
            {
                ulong id = _roster.Entries[i].ClientId;
                if (id == LocalClientId) continue;
                if (useOnlyTo && id != onlyTo) continue;
                SendRaw(MsgChat, id, data, NetworkDelivery.ReliableSequenced);
            }
            if (!useOnlyTo || onlyTo == LocalClientId) { if (ChatReceived != null) ChatReceived(m); }
        }

        /// <summary>Host: send the final results to every guest.</summary>
        public void HostSendResult(MatchResultMsg r)
        {
            if (!IsHost) return;
            byte[] data = RoomCodec.EncodeResult(r);
            for (int i = 0; i < _roster.Entries.Count; i++)
            {
                ulong id = _roster.Entries[i].ClientId;
                if (id == LocalClientId) continue;
                SendRaw(MsgResult, id, data, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        private void OnRawRoomState(ulong sender, byte[] data)
        {
            if (IsHost) return;
            _lastRx = Now;
            if (!RoomCodec.TryDecodeState(data, _roomReplica)) return;
            _hasReplica = true;
            RaiseRoomChanged();
        }

        private void OnRawRoomCmd(ulong sender, byte[] data)
        {
            if (!IsHost || Room == null) return;
            if (!RoomCodec.TryDecodeCmd(data, _rxCmd)) return;
            string err;
            if (!Room.Apply(sender, _rxCmd, out err))
            {
                HostSystemChat(err, sender, true);
                return;
            }
            BroadcastRoom();
        }

        private void OnRawChat(ulong sender, byte[] data)
        {
            if (!RoomCodec.TryDecodeChat(data, _rxChat)) return;
            if (IsHost)
            {
                string t = ChatText.Sanitize(_rxChat.Text);
                if (t != null && _roster.Find(sender) >= 0) HostPostChat(sender, t);
            }
            else
            {
                _lastRx = Now;
                ChatMsg m = new ChatMsg();
                m.SenderId = _rxChat.SenderId; m.Team = _rxChat.Team; m.System = _rxChat.System; m.Nick = _rxChat.Nick; m.Text = _rxChat.Text;
                if (ChatReceived != null) ChatReceived(m);
            }
        }

        private void OnRawResult(ulong sender, byte[] data)
        {
            if (IsHost) return;
            _lastRx = Now;
            if (!RoomCodec.TryDecodeResult(data, _rxResult)) return;
            MatchResultMsg m = new MatchResultMsg();
            m.Winner = _rxResult.Winner; m.Reason = _rxResult.Reason; m.Duration = _rxResult.Duration;
            m.HpFracZheng = _rxResult.HpFracZheng; m.HpFracXie = _rxResult.HpFracXie; m.Rows.AddRange(_rxResult.Rows);
            if (ResultReceived != null) ResultReceived(m);
        }

        // =================================================================================
        //  Raw receive handlers
        // =================================================================================
        private void OnRawInput(ulong sender, byte[] data)
        {
            if (!IsHost) return;
            if (_roster.Find(sender) < 0) return;
            if (!WireCodec.TryDecodeInput(data, _rxInput)) return;
            if (InputReceived != null) InputReceived(sender, _rxInput);
        }

        private void OnRawReady(ulong sender, byte[] data)
        {
            if (!IsHost || data.Length < 1) return;
            int i = _roster.Find(sender);
            if (i < 0 || _roster.Phase != RoomPhase.Lobby) return;
            RosterEntry e = _roster.Entries[i];
            e.Ready = data[0] != 0;
            _roster.Entries[i] = e;
            BroadcastRoster();
        }

        private void OnRawPong(ulong sender, byte[] data)
        {
            if (!IsHost || data.Length < 4) return;
            _lastPong[sender] = Now;
            uint sent = new ByteReader(data).ReadUInt32();
            uint rtt = unchecked(NowMs - sent);
            if (rtt > 5000) return;
            int i = _roster.Find(sender);
            if (i < 0) return;
            RosterEntry e = _roster.Entries[i];
            e.RttMs = e.RttMs == 0 ? (ushort)rtt : (ushort)(e.RttMs * 0.7f + rtt * 0.3f);
            _roster.Entries[i] = e;
        }

        private void OnRawSnap(ulong sender, byte[] data)
        {
            if (IsHost) return;
            _lastRx = Now;
            if (!WireCodec.TryDecodeSnapshot(data, _rxSnap)) return;
            if (SnapshotReceived != null) SnapshotReceived(_rxSnap);
        }

        private void OnRawEvents(ulong sender, byte[] data)
        {
            if (IsHost) return;
            _lastRx = Now;
            if (!WireCodec.TryDecodeEvents(data, _rxEvents)) return;
            if (EventsReceived != null) EventsReceived(_rxEvents);
        }

        private void OnRawRoster(ulong sender, byte[] data)
        {
            if (IsHost) return;
            _lastRx = Now;
            RosterMsg m = new RosterMsg();
            if (!ControlCodec.TryDecodeRoster(data, m)) return;
            _roster = m;
            RaiseRoster();
        }

        private void OnRawPing(ulong sender, byte[] data)
        {
            if (IsHost || data.Length < 4) return;
            _lastRx = Now;
            SendRaw(MsgPong, NetworkManager.ServerClientId, data, NetworkDelivery.Unreliable);
        }

        // =================================================================================
        //  Update: ping, timeouts
        // =================================================================================
        private void Update()
        {
            if (_nm == null) return;
            double now = Now;

            if (State == NetSessionState.Hosting && Room != null && Room.State.Phase == ArenaPhase.Countdown)
            {
                _cdAcc += Time.unscaledDeltaTime;
                while (_cdAcc >= 1.0 && Room.State.Phase == ArenaPhase.Countdown)
                {
                    _cdAcc -= 1.0;
                    bool fin = Room.TickCountdown();
                    BroadcastRoom();
                    if (fin) { if (CountdownFinished != null) CountdownFinished(); break; }
                }
            }
            else _cdAcc = 0;

            if (State == NetSessionState.Connecting)
            {
                if (now - _connectStart > ConnectTimeoutSeconds)
                    FailAndShutdown("连接超时: 请检查 IP/端口/防火墙, 并确认房主已创建房间");
            }
            else if (State == NetSessionState.Joined)
            {
                if (now - _lastRx > TimeoutSeconds) FailAndShutdown("与房主的连接超时");
            }
            else if (State == NetSessionState.Hosting)
            {
                if (now >= _nextPing)
                {
                    _nextPing = now + PingInterval;
                    ByteWriter w = new ByteWriter(8);
                    w.WriteUInt32(NowMs);
                    byte[] ping = w.ToArray();
                    List<ulong> dead = null;
                    for (int i = 0; i < _roster.Entries.Count; i++)
                    {
                        ulong id = _roster.Entries[i].ClientId;
                        if (id == LocalClientId) continue;
                        double lp;
                        if (_lastPong.TryGetValue(id, out lp) && now - lp > TimeoutSeconds)
                        {
                            if (dead == null) dead = new List<ulong>();
                            dead.Add(id);
                            continue;
                        }
                        SendRaw(MsgPing, id, ping, NetworkDelivery.Unreliable);
                    }
                    if (dead != null)
                    {
                        for (int i = 0; i < dead.Count; i++)
                        {
                            try { _nm.DisconnectClient(dead[i]); }
                            catch (Exception e) { Debug.LogException(e); }
                        }
                    }
                    if (_roster.Entries.Count > 1) BroadcastRoster();   // carries fresh RTTs
                    if (Room != null)
                    {
                        for (int i = 0; i < _roster.Entries.Count; i++) Room.SetRtt(_roster.Entries[i].ClientId, _roster.Entries[i].RttMs);
                        BroadcastRoom();
                    }
                }
            }
        }

        private void SetState(NetSessionState s, string reason)
        {
            State = s;
            LastReason = reason;
            if (StateChanged != null) StateChanged(s, reason);
        }
    }
}
