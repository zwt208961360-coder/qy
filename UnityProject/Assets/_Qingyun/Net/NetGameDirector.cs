using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Net.Wire;

namespace Qingyun.Net
{
    /// <summary>
    /// Wires NetSession + INetGameBridge + tick timing.
    ///   host : fixed 60 Hz simulation, 20 Hz snapshots (every 3rd tick), applies guest input every tick.
    ///   guest: 30 Hz input frames, snapshot interpolation (~100 ms), prediction + reconciliation of the local actor.
    /// Time source is Time.unscaledDeltaTime accumulators (independent of Time.timeScale and of Unity's FixedUpdate).
    /// </summary>
    public sealed class NetGameDirector : MonoBehaviour
    {
        public const float SimDt = 1f / 60f;
        public const float InputDt = 1f / 30f;
        public const int SnapshotEveryTicks = 3;     // 60 / 3 = 20 Hz
        public const int MaxCatchUpSteps = 5;
        public const double StaleInputSeconds = 0.5;

        private sealed class RemoteInput
        {
            public ulong ClientId;
            public readonly InputFrameMsg Latest = new InputFrameMsg();
            public readonly InputFrameMsg Work = new InputFrameMsg();
            public readonly List<ActionEvt> Pending = new List<ActionEvt>();
            public uint LastSeq;
            public bool HasSeq;
            public ushort LastActionSeq;
            public double LastRecv;
        }

        private NetSession _s;
        private INetGameBridge _bridge;
        private bool _playing;
        private NetModeStartInfo _info;

        // host
        private readonly Dictionary<ulong, RemoteInput> _remote = new Dictionary<ulong, RemoteInput>();
        private readonly InputFrameMsg _hostFrame = new InputFrameMsg();
        private readonly SnapshotMsg _snap = new SnapshotMsg();
        private readonly List<NetEvent> _evTick = new List<NetEvent>();
        private readonly List<NetEvent> _evNet = new List<NetEvent>();
        private double _simAcc;
        private long _tick;
        private uint _snapSeq;

        // guest
        private readonly SnapshotBuffer _snapBuf = new SnapshotBuffer(32);
        private readonly InterpFrame _interp = new InterpFrame();
        private readonly PredictionReconciler _recon = new PredictionReconciler(128);
        private readonly InputFrameMsg _sample = new InputFrameMsg();
        private readonly InputFrameMsg _sendFrame = new InputFrameMsg();
        private readonly List<ActionEvt> _unacked = new List<ActionEvt>();
        private double _inputAcc;
        private uint _inputSeq;
        private ushort _actionSeq;

        /// <summary>Short Chinese notices for the UI ("某某 已离线" etc.).</summary>
        public event Action<string> Notice;
        public event Action<bool> PlayingChanged;
        /// <summary>3v3: results arrived (host and guests).</summary>
        public event Action<MatchResultMsg> ResultReady;
        public MatchResultMsg LastResult { get; private set; }
        public bool MatchOver { get { return _matchOver; } }
        /// <summary>3v3 match clock in seconds (host authoritative).</summary>
        public float MatchTime { get { return _matchTime; } }
        public int SpectateTarget { get { return _specTarget; } }

        // ---- 3v3 team match ----
        private bool _matchOver;
        private float _matchTime;
        private float _statusAcc;
        private readonly TeamStatus _status = new TeamStatus();
        private bool _spectating;
        private int _specTarget = -1;
        private int _localSeat = -1;

        public bool IsPlaying { get { return _playing; } }
        public NetSession Session { get { return _s; } }
        public INetGameBridge Bridge { get { return _bridge; } }
        public NetModeStartInfo CurrentInfo { get { return _info; } }
        public SnapshotBuffer SnapshotBuffer { get { return _snapBuf; } }
        public PredictionReconciler Reconciler { get { return _recon; } }

        public void Init(NetSession session, INetGameBridge bridge)
        {
            if (_s != null)
            {
                _s.RosterChanged -= OnRoster;
                _s.PeerLeft -= OnPeerLeft;
                _s.InputReceived -= OnInput;
                _s.SnapshotReceived -= OnSnapshot;
                _s.EventsReceived -= OnEvents;
                _s.StateChanged -= OnSessionState;
                _s.CountdownFinished -= OnCountdownFinished;
                _s.ResultReceived -= OnResultReceived;
            }
            _s = session;
            _bridge = bridge;
            if (_s != null)
            {
                _s.RosterChanged += OnRoster;
                _s.PeerLeft += OnPeerLeft;
                _s.InputReceived += OnInput;
                _s.SnapshotReceived += OnSnapshot;
                _s.EventsReceived += OnEvents;
                _s.StateChanged += OnSessionState;
                _s.CountdownFinished += OnCountdownFinished;
                _s.ResultReceived += OnResultReceived;
            }
        }

        public void SetBridge(INetGameBridge bridge) { _bridge = bridge; }

        private static double NowMsD { get { return Time.realtimeSinceStartupAsDouble * 1000.0; } }
        private static uint NowMs { get { return unchecked((uint)(Time.realtimeSinceStartupAsDouble * 1000.0)); } }

        private void RaiseNotice(string s) { if (Notice != null) Notice(s); }

        private void SetPlaying(bool p)
        {
            if (_playing == p) return;
            _playing = p;
            if (PlayingChanged != null) PlayingChanged(p);
        }

        // =================================================================================
        //  Match lifecycle
        // =================================================================================
        /// <summary>Host: start the match with the currently selected mode (all guests must be ready).</summary>
        public bool HostStartGame()
        {
            if (_s == null || !_s.IsHost || _playing) return false;
            if (_bridge == null) { RaiseNotice("游戏层尚未接入 (INetGameBridge)"); return false; }
            if (!_s.AllGuestsReady) { RaiseNotice("还有玩家未准备"); return false; }

            RosterMsg roster = _s.Roster;
            NetModeStartInfo info = new NetModeStartInfo();
            info.Mode = roster.Mode;
            info.Seed = unchecked((uint)Environment.TickCount) ^ 0x5bd1e995u;
            info.IsHost = true;
            info.LocalClientId = _s.LocalClientId;
            for (int i = 0; i < roster.Entries.Count; i++)
            {
                RosterEntry e = roster.Entries[i];
                NetPlayerInfo p = new NetPlayerInfo();
                p.ClientId = e.ClientId;
                p.Nick = e.Nick;
                p.Slot = e.Slot;
                p.IsHost = e.ClientId == info.LocalClientId;
                info.Players.Add(p);
            }
            info.Players.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            _info = info;

            _remote.Clear();
            _evTick.Clear();
            _evNet.Clear();
            _bridge.OnModeStart(info);

            Dictionary<ulong, int> ids = new Dictionary<ulong, int>();
            for (int i = 0; i < info.Players.Count; i++)
            {
                NetPlayerInfo p = info.Players[i];
                p.ActorId = _bridge.ServerSpawnPlayer(p);
                ids[p.ClientId] = p.ActorId;
                if (p.ClientId == info.LocalClientId) info.LocalActorId = p.ActorId;
                else
                {
                    RemoteInput r = new RemoteInput();
                    r.ClientId = p.ClientId;
                    r.LastRecv = Time.realtimeSinceStartupAsDouble;
                    _remote[p.ClientId] = r;
                }
            }

            _simAcc = 0; _tick = 0; _snapSeq = 0;
            SetPlaying(true);
            _s.HostBeginGame(info.Seed, ids);
            return true;
        }

        /// <summary>Host: end the match for everyone and return to the lobby.</summary>
        public void HostEndMatch(string text)
        {
            if (_s == null || !_s.IsHost || !_playing) return;
            SetPlaying(false);
            if (_bridge != null) _bridge.OnModeEnd(NetEndReason.GameOver, text);
            _s.HostEndGame(text);
            _s.HostReturnToLobby();
            _remote.Clear();
        }

        /// <summary>Leave: host closes the room, guest disconnects.</summary>
        public void LeaveSession()
        {
            if (_s == null) return;
            bool wasPlaying = _playing;
            if (wasPlaying)
            {
                SetPlaying(false);
                if (_bridge != null) _bridge.OnModeEnd(NetEndReason.Manual, "已离开联机");
            }
            _remote.Clear();
            _s.Shutdown("已离开联机");
        }

        private void OnRoster(RosterMsg r)
        {
            if (_s == null || _s.IsHost) return;
            if (!_playing && r.Phase == RoomPhase.Playing) ClientBegin(r);
            else if (_playing && r.Phase != RoomPhase.Playing)
            {
                SetPlaying(false);
                string t = string.IsNullOrEmpty(r.Text) ? "房主已结束对局" : r.Text;
                if (_bridge != null) _bridge.OnModeEnd(NetEndReason.HostEnded, t);
                RaiseNotice(t);
            }
        }

        private void ClientBegin(RosterMsg r)
        {
            if (_bridge == null) { RaiseNotice("游戏层尚未接入 (INetGameBridge)"); return; }
            NetModeStartInfo info = new NetModeStartInfo();
            info.Mode = r.Mode;
            info.Seed = r.Seed;
            info.IsHost = false;
            info.LocalClientId = _s.LocalClientId;
            for (int i = 0; i < r.Entries.Count; i++)
            {
                RosterEntry e = r.Entries[i];
                NetPlayerInfo p = new NetPlayerInfo();
                p.ClientId = e.ClientId;
                p.Nick = e.Nick;
                p.Slot = e.Slot;
                p.ActorId = e.ActorId;
                p.IsHost = e.Slot == 0;
                info.Players.Add(p);
                if (e.ClientId == info.LocalClientId) info.LocalActorId = e.ActorId;
            }
            _info = info;
            _snapBuf.Clear();
            _recon.Clear();
            _unacked.Clear();
            _inputSeq = 0;
            _actionSeq = 0;
            _inputAcc = 0;
            _matchOver = false; _spectating = false; _specTarget = -1; LastResult = null;
            SetPlaying(true);
            _bridge.OnModeStart(info);
            INetTeamGameBridge tb = _bridge as INetTeamGameBridge;
            RoomState rs = _s.ArenaState;
            if (r.Mode == NetGameMode.Arena3v3 && tb != null && rs != null)
            {
                _localSeat = rs.FindSeat(_s.LocalClientId);
                tb.OnTeamMatchStart(rs, RoomModel.PlanFromState(rs));
            }
        }

        private void OnSessionState(NetSessionState state, string reason)
        {
            if (state == NetSessionState.Idle) { _matchOver = false; _spectating = false; _specTarget = -1; }
            if (state == NetSessionState.Idle && _playing)
            {
                SetPlaying(false);
                _remote.Clear();
                string t = reason ?? "连接已关闭";
                if (_bridge != null) _bridge.OnModeEnd(NetEndReason.Disconnected, t);
                RaiseNotice(t);
            }
        }

        private void OnPeerLeft(ulong clientId, string reason)
        {
            RemoteInput ri;
            if (_playing && _remote.TryGetValue(clientId, out ri))
            {
                _remote.Remove(clientId);
                NetPlayerInfo p = _info != null ? _info.FindPlayer(clientId) : null;
                if (p != null && _bridge != null) _bridge.ServerDespawnPlayer(p, reason);
            }
            RaiseNotice(reason);
        }

        // =================================================================================
        //  Receive paths
        // =================================================================================
        private void OnInput(ulong clientId, InputFrameMsg msg)
        {
            RemoteInput rs;
            if (!_playing || !_remote.TryGetValue(clientId, out rs)) return;
            if (rs.HasSeq && !NetMath.SeqNewer(msg.Seq, rs.LastSeq)) return;   // old / duplicate
            rs.HasSeq = true;
            rs.LastSeq = msg.Seq;
            rs.LastRecv = Time.realtimeSinceStartupAsDouble;
            rs.Latest.CopyFrom(msg);
            rs.Latest.Actions.Clear();
            for (int i = 0; i < msg.Actions.Count; i++)
            {
                ActionEvt a = msg.Actions[i];
                if (NetMath.SeqNewer16(a.Seq, rs.LastActionSeq))
                {
                    rs.Pending.Add(a);
                    rs.LastActionSeq = a.Seq;
                }
            }
        }

        private void OnSnapshot(SnapshotMsg m)
        {
            if (!_playing || _s.IsHost || _bridge == null) return;
            if (!_snapBuf.Push(m, NowMsD)) return;

            // drop acknowledged one-shot actions
            for (int i = _unacked.Count - 1; i >= 0; i--)
                if (!NetMath.SeqNewer16(_unacked[i].Seq, m.AckActionSeq)) _unacked.RemoveAt(i);

            if (_info != null && _info.LocalActorId >= 0)
            {
                int ia = m.FindActor((ushort)_info.LocalActorId);
                if (ia >= 0 && (m.Actors[ia].Flags & ActorFlags.Dead) == 0)
                {
                    NetVec3 snapDelta;
                    if (_recon.OnServerState(m.AckInputSeq, m.Actors[ia].Pos, out snapDelta))
                        _bridge.ClientApplyPositionCorrection(snapDelta);
                }
            }
            _bridge.ClientApplySnapshot(m);
            if (_info != null && _info.Mode == NetGameMode.Arena3v3) UpdateSpectateFromSnapshot(m);
        }

        private void OnEvents(List<NetEvent> events)
        {
            if (!_playing || _s.IsHost || _bridge == null) return;
            _bridge.ClientDispatchEvents(events);
        }

        // =================================================================================
        //  Update loop
        // =================================================================================
        private void Update()
        {
            if (!_playing || _bridge == null || _s == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.25f);
            if (_s.IsHost) HostUpdate(dt);
            else if (_s.IsJoined) ClientUpdate(dt);
        }

        private void HostUpdate(float dt)
        {
            _simAcc += dt;
            int steps = 0;
            while (_simAcc >= SimDt && steps < MaxCatchUpSteps)
            {
                _simAcc -= SimDt;
                steps++;
                HostTick();
            }
            if (steps == MaxCatchUpSteps) _simAcc = 0;
        }

        private void HostTick()
        {
            if (_matchOver) return;
            // local (host) player
            _hostFrame.Clear();
            if (!_bridge.ClientSampleInput(_hostFrame)) _hostFrame.Clear();
            _bridge.ServerApplyInput(_s.LocalClientId, _hostFrame, SimDt);

            // remote players
            double now = Time.realtimeSinceStartupAsDouble;
            foreach (KeyValuePair<ulong, RemoteInput> kv in _remote)
            {
                RemoteInput rs = kv.Value;
                InputFrameMsg f = rs.Work;
                f.CopyFrom(rs.Latest);
                f.Actions.Clear();
                if (rs.Pending.Count > 0) { f.Actions.AddRange(rs.Pending); rs.Pending.Clear(); }
                if (!rs.HasSeq || now - rs.LastRecv > StaleInputSeconds)
                {
                    f.MoveX = 0f; f.MoveZ = 0f; f.Buttons = 0;
                }
                _bridge.ServerApplyInput(kv.Key, f, SimDt);
            }

            _bridge.ServerStep(SimDt);
            _tick++;

            _evTick.Clear();
            _bridge.ServerDrainEvents(_evTick);
            if (_evTick.Count > 0)
            {
                _bridge.ClientDispatchEvents(_evTick);       // host presents its own events locally
                _evNet.AddRange(_evTick);
            }

            if (_tick % SnapshotEveryTicks == 0) HostSendSnapshots();

            if (_s.Room != null && _s.Room.State.Phase == ArenaPhase.Playing)
            {
                _matchTime += SimDt;
                _statusAcc += SimDt;
                if (_statusAcc >= 0.25f) { _statusAcc = 0f; CheckTeamMatch(); }
            }
        }

        // =================================================================================
        //  3v3 team match (host)
        // =================================================================================
        private void OnCountdownFinished()
        {
            if (!HostStartTeamMatch()) RaiseNotice("无法开始对局");
        }

        /// <summary>Host: spawn every fighter (humans + AI) and start. Called automatically when the room countdown ends.</summary>
        public bool HostStartTeamMatch()
        {
            if (_s == null || !_s.IsHost || _s.Room == null || _playing) return false;
            INetTeamGameBridge tb = _bridge as INetTeamGameBridge;
            if (tb == null)
            {
                RaiseNotice("游戏层未实现 INetTeamGameBridge, 无法开始 3v3");
                _s.Room.CancelCountdown();
                _s.BroadcastRoom();
                return false;
            }
            RoomModel room = _s.Room;
            List<PlannedActor> plan = room.BuildPlan();
            NetModeStartInfo info = new NetModeStartInfo();
            info.Mode = NetGameMode.Arena3v3;
            info.Seed = unchecked((uint)Environment.TickCount) ^ 0x2545F491u;
            info.IsHost = true;
            info.LocalClientId = _s.LocalClientId;
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan[i].IsAi) continue;
                NetPlayerInfo p = new NetPlayerInfo();
                p.ClientId = plan[i].ClientId; p.Nick = plan[i].Nick; p.Slot = plan[i].SeatId; p.IsHost = plan[i].ClientId == info.LocalClientId;
                info.Players.Add(p);
            }
            _info = info;
            _remote.Clear(); _evTick.Clear(); _evNet.Clear();
            _bridge.OnModeStart(info);
            tb.OnTeamMatchStart(room.State, plan);

            Dictionary<ulong, int> humanIds = new Dictionary<ulong, int>();
            Dictionary<int, int> bySeat = new Dictionary<int, int>();
            for (int i = 0; i < plan.Count; i++)
            {
                PlannedActor p = plan[i];
                p.ActorId = tb.ServerSpawnFighter(p);
                bySeat[p.SeatId] = p.ActorId;
                if (p.IsAi) continue;
                humanIds[p.ClientId] = p.ActorId;
                NetPlayerInfo np = info.FindPlayer(p.ClientId);
                if (np != null) np.ActorId = p.ActorId;
                if (p.ClientId == info.LocalClientId) { info.LocalActorId = p.ActorId; _localSeat = p.SeatId; }
                else
                {
                    RemoteInput r = new RemoteInput();
                    r.ClientId = p.ClientId;
                    r.LastRecv = Time.realtimeSinceStartupAsDouble;
                    _remote[p.ClientId] = r;
                }
            }
            room.MarkPlaying(info.Seed, bySeat);
            _s.BroadcastRoom();                    // seats + actor ids reach guests before the roster 'Playing' message
            _simAcc = 0; _tick = 0; _snapSeq = 0;
            _matchTime = 0f; _statusAcc = 0f; _matchOver = false; _spectating = false; _specTarget = -1; LastResult = null;
            SetPlaying(true);
            _s.HostBeginGame(info.Seed, humanIds);
            return true;
        }

        private void CheckTeamMatch()
        {
            INetTeamGameBridge tb = _bridge as INetTeamGameBridge;
            RoomModel room = _s.Room;
            if (tb == null || room == null || _matchOver) return;
            _status.Clear();
            tb.ServerQueryTeamStatus(_status);
            int[] inPlay = new int[2];
            float[] hp = new float[2];
            int[] n = new int[2];
            for (int i = 0; i < _status.Actors.Count; i++)
            {
                TeamActorStatus a = _status.Actors[i];
                int t = a.Team == TeamId.Xie ? 1 : 0;
                n[t]++;
                hp[t] += a.HpFrac < 0f ? 0f : (a.HpFrac > 1f ? 1f : a.HpFrac);
                if (!a.OutForGood) inPlay[t]++;
            }
            float hz = n[0] > 0 ? hp[0] / n[0] : 0f, hx = n[1] > 0 ? hp[1] / n[1] : 0f;
            UpdateSpectateFromStatus();
            bool timeUp = _matchTime >= room.State.Options.RoundSeconds;
            byte winner, reason;
            if (RoomRules.Decide(inPlay[0], inPlay[1], timeUp, hz, hx, out winner, out reason))
                FinishTeamMatch(winner, reason, hz, hx);
        }

        private void FinishTeamMatch(byte winner, byte reason, float hz, float hx)
        {
            INetTeamGameBridge tb = _bridge as INetTeamGameBridge;
            RoomModel room = _s.Room;
            MatchResultMsg r = new MatchResultMsg();
            tb.ServerCollectResults(r);
            r.Winner = winner; r.Reason = reason; r.Duration = _matchTime; r.HpFracZheng = hz; r.HpFracXie = hx;
            for (int i = 0; i < r.Rows.Count; i++)
            {
                ResultRow row = r.Rows[i];
                if (row.Seat < RoomState.SeatCount)
                {
                    SeatInfo s = room.State.Seats[row.Seat];
                    row.IsAi = s.IsAi;
                    row.Nick = s.IsAi ? s.Cfg.AiName : s.Nick;
                    row.RttMs = s.IsHuman ? s.RttMs : (ushort)0;
                    row.Team = (byte)RoomState.TeamOf(row.Seat);
                }
                r.Rows[i] = row;
            }
            _matchOver = true;
            LastResult = r;
            room.EndMatch();
            _s.BroadcastRoom();
            _s.HostSendResult(r);
            tb.OnMatchResult(r);
            if (ResultReady != null) ResultReady(r);
        }

        private void OnResultReceived(MatchResultMsg r)
        {
            if (!_playing || _s.IsHost) return;
            _matchOver = true;
            LastResult = r;
            INetTeamGameBridge tb = _bridge as INetTeamGameBridge;
            if (tb != null) tb.OnMatchResult(r);
            if (ResultReady != null) ResultReady(r);
        }

        /// <summary>Host: leave the results screen and return everyone to the room.</summary>
        public void HostBackToRoom()
        {
            if (_s == null || !_s.IsHost || _s.Room == null) return;
            EndTeamMatchLocal("返回房间");
            _s.Room.BackToRoom();
            _s.BroadcastRoom();
        }

        /// <summary>Host: results screen -> immediately start another round with the same room settings.</summary>
        public void HostRematch()
        {
            if (_s == null || !_s.IsHost || _s.Room == null) return;
            EndTeamMatchLocal("再来一局");
            string err;
            if (!_s.Room.Rematch(out err)) RaiseNotice(err);
            _s.BroadcastRoom();
        }

        private void EndTeamMatchLocal(string text)
        {
            bool was = _playing;
            _matchOver = false;
            if (_spectating) { _spectating = false; _specTarget = -1; INetTeamGameBridge tb = _bridge as INetTeamGameBridge; if (tb != null) tb.ClientSpectate(-1); }
            if (was)
            {
                SetPlaying(false);
                if (_bridge != null) _bridge.OnModeEnd(NetEndReason.GameOver, text);
                _s.HostEndGame(text);
                _s.HostReturnToLobby();
            }
            _remote.Clear();
        }

        // ---- spectating (after death, when no respawn is pending) ----
        private TeamActorStatus FindStatus(int actorId)
        {
            for (int i = 0; i < _status.Actors.Count; i++) if (_status.Actors[i].ActorId == actorId) return _status.Actors[i];
            return null;
        }

        private void UpdateSpectateFromStatus()
        {
            if (_info == null || _info.LocalActorId < 0) return;
            TeamActorStatus me = FindStatus(_info.LocalActorId);
            if (me == null) return;
            List<int> allies = new List<int>();
            for (int i = 0; i < _status.Actors.Count; i++)
            {
                TeamActorStatus a = _status.Actors[i];
                if (a.Team == me.Team && a.Alive && a.ActorId != me.ActorId) allies.Add(a.ActorId);
            }
            if (allies.Count == 0)      // 己方全部阵亡: 改为观战敌方存活者
                for (int i = 0; i < _status.Actors.Count; i++) { TeamActorStatus a = _status.Actors[i]; if (a.Team != me.Team && a.Alive) allies.Add(a.ActorId); }
            ApplySpectate(!me.Alive, allies);
        }

        private void UpdateSpectateFromSnapshot(SnapshotMsg m)
        {
            if (_info == null || _info.LocalActorId < 0) return;
            int ia = m.FindActor((ushort)_info.LocalActorId);
            if (ia < 0) return;
            ActorState me = m.Actors[ia];
            List<int> allies = new List<int>();
            for (int i = 0; i < m.Actors.Count; i++)
            {
                ActorState a = m.Actors[i];
                if (a.Team == me.Team && (a.Flags & ActorFlags.Dead) == 0 && a.Id != me.Id) allies.Add(a.Id);
            }
            if (allies.Count == 0)
                for (int i = 0; i < m.Actors.Count; i++) { ActorState a = m.Actors[i]; if (a.Team != me.Team && (a.Flags & ActorFlags.Dead) == 0) allies.Add(a.Id); }
            ApplySpectate((me.Flags & ActorFlags.Dead) != 0, allies);
        }

        private void ApplySpectate(bool localDead, List<int> livingAllies)
        {
            INetTeamGameBridge tb = _bridge as INetTeamGameBridge;
            if (tb == null || _matchOver) return;
            if (!localDead)
            {
                if (_spectating) { _spectating = false; _specTarget = -1; tb.ClientSpectate(-1); }
                return;
            }
            _spectating = true;
            _specAllies.Clear(); _specAllies.AddRange(livingAllies);
            if (livingAllies.Count == 0) { if (_specTarget != -1) { _specTarget = -1; tb.ClientSpectate(-1); } return; }
            if (!livingAllies.Contains(_specTarget)) { _specTarget = livingAllies[0]; tb.ClientSpectate(_specTarget); }
        }

        private readonly List<int> _specAllies = new List<int>();

        /// <summary>UI/input hook: cycle the spectated ally (call from the Game layer's "next target" key).</summary>
        public void SpectateNext(int dir)
        {
            INetTeamGameBridge tb = _bridge as INetTeamGameBridge;
            if (tb == null || !_spectating || _specAllies.Count == 0) return;
            int i = _specAllies.IndexOf(_specTarget);
            i = (i + (dir >= 0 ? 1 : _specAllies.Count - 1)) % _specAllies.Count;
            _specTarget = _specAllies[i];
            tb.ClientSpectate(_specTarget);
        }

        private void HostSendSnapshots()
        {
            if (_remote.Count == 0) { _evNet.Clear(); return; }
            _snap.Clear();
            _bridge.ServerFillSnapshot(_snap);
            _snap.Seq = ++_snapSeq;
            _snap.ServerTimeMs = NowMs;
            foreach (KeyValuePair<ulong, RemoteInput> kv in _remote)
            {
                _snap.AckInputSeq = kv.Value.LastSeq;
                _snap.AckActionSeq = kv.Value.LastActionSeq;
                _s.SendSnapshot(kv.Key, _snap);
            }
            if (_evNet.Count > 0)
            {
                _s.SendEventsToGuests(_evNet);
                _evNet.Clear();
            }
        }

        private void ClientUpdate(float dt)
        {
            _inputAcc += dt;
            int n = 0;
            while (_inputAcc >= InputDt && n < 3)
            {
                _inputAcc -= InputDt;
                n++;
                ClientInputTick();
            }
            if (n == 3) _inputAcc = 0;

            _bridge.ClientPredict(_sample, dt);

            NetVec3 nudge = _recon.Step(dt);
            if (nudge.X != 0f || nudge.Y != 0f || nudge.Z != 0f) _bridge.ClientApplyPositionCorrection(nudge);

            if (_snapBuf.Sample(NowMsD, _interp)) _bridge.ClientRender(_interp, dt);
        }

        private void ClientInputTick()
        {
            _sample.Clear();
            _bridge.ClientSampleInput(_sample);

            // assign sequence numbers to fresh one-shot actions and keep them until acked
            for (int i = 0; i < _sample.Actions.Count; i++)
            {
                ActionEvt a = _sample.Actions[i];
                a.Seq = unchecked((ushort)(++_actionSeq));
                _unacked.Add(a);
            }
            _sample.Actions.Clear();
            while (_unacked.Count > WireCodec.MaxActions) _unacked.RemoveAt(0);

            _sample.Seq = ++_inputSeq;
            _sample.ClientTimeMs = NowMs;

            _sendFrame.CopyFrom(_sample);
            _sendFrame.Actions.AddRange(_unacked);
            _s.SendInput(_sendFrame);

            NetVec3 pos;
            if (_bridge.ClientGetPredictedPosition(out pos)) _recon.Record(_sample.Seq, pos);
        }
    }
}
