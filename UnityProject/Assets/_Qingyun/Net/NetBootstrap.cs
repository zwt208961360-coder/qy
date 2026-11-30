using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Qingyun.Net
{
    /// <summary>Handle to everything NetBootstrap creates.</summary>
    public sealed class NetRuntime
    {
        public GameObject Root;
        public NetworkManager Manager;
        public UnityTransport Transport;
        public NetSession Session;
        public NetGameDirector Director;
        public LobbyView Lobby;
        public RoomView Room;
    }

    /// <summary>
    /// Creates NetworkManager + UnityTransport + NetSession + NetGameDirector (+ LobbyView) from code,
    /// so no prefab, scene object or NetworkManager asset is needed. Call NetBootstrap.EnsureRuntime(bridge)
    /// once (e.g. from the title screen's "联机" button); it is idempotent.
    /// </summary>
    public static class NetBootstrap
    {
        private static NetRuntime _rt;

        public static NetRuntime Runtime { get { return _rt; } }

        public static NetRuntime EnsureRuntime(INetGameBridge bridge, bool createLobbyView)
        {
            if (_rt != null && _rt.Root != null)
            {
                _rt.Director.SetBridge(bridge);
                if (createLobbyView && _rt.Lobby == null) _rt.Lobby = _rt.Root.AddComponent<LobbyView>();
                if (_rt.Lobby != null) _rt.Lobby.Bind(_rt.Session, _rt.Director);
                if (createLobbyView && _rt.Room == null) _rt.Room = _rt.Root.AddComponent<RoomView>();
                if (_rt.Room != null) _rt.Room.Bind(_rt.Session, _rt.Director);
                return _rt;
            }

            // An existing NetworkManager (e.g. placed by hand) would conflict with ours.
            if (NetworkManager.Singleton != null)
            {
                Debug.LogWarning("[Qingyun.Net] A NetworkManager already exists in the scene; NetBootstrap will not create another.");
                return null;
            }

            GameObject go = new GameObject("QY_Net");
            go.SetActive(false);                       // configure before Awake/OnEnable run
            NetworkManager nm = go.AddComponent<NetworkManager>();
            UnityTransport utp = go.AddComponent<UnityTransport>();

            NetworkConfig cfg = new NetworkConfig();
            cfg.NetworkTransport = utp;
            cfg.ConnectionApproval = true;             // build-version handshake lives in the approval callback
            cfg.EnableSceneManagement = false;         // no NetworkObjects / scene sync: everything is custom messages
            cfg.TickRate = 60;
            cfg.ClientConnectionBufferTimeout = 10;
            nm.NetworkConfig = cfg;

            NetSession session = go.AddComponent<NetSession>();
            session.Bind(nm, utp);
            NetGameDirector director = go.AddComponent<NetGameDirector>();
            director.Init(session, bridge);
            LobbyView lobby = null;
            if (createLobbyView)
            {
                lobby = go.AddComponent<LobbyView>();
                lobby.Bind(session, director);
            }

            RoomView room = null;
            if (createLobbyView)
            {
                room = go.AddComponent<RoomView>();
                room.Bind(session, director);
            }

            UnityEngine.Object.DontDestroyOnLoad(go);
            go.SetActive(true);

            _rt = new NetRuntime();
            _rt.Root = go;
            _rt.Manager = nm;
            _rt.Transport = utp;
            _rt.Session = session;
            _rt.Director = director;
            _rt.Lobby = lobby;
            _rt.Room = room;
            return _rt;
        }

        public static NetRuntime EnsureRuntime(INetGameBridge bridge)
        {
            return EnsureRuntime(bridge, true);
        }

        /// <summary>Shut down and destroy everything (e.g. when returning to the title screen for good).</summary>
        public static void Teardown()
        {
            if (_rt == null) return;
            if (_rt.Session != null) _rt.Session.Shutdown(null);
            if (_rt.Root != null) UnityEngine.Object.Destroy(_rt.Root);
            _rt = null;
        }
    }
}
