using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Net.Wire;

namespace Qingyun.Net
{
    /// <summary>
    /// Self-contained network smoke test that needs NO Game layer: players are dots on a flat plane moved with
    /// WASD / arrows, Space fires a "sword" action (event + weapon). It exercises approval, lobby, input frames,
    /// snapshots, interpolation, prediction/reconciliation, events and ping.
    /// Start it by adding the NetDemo component to any GameObject, or launch the player/editor with the
    /// command line argument  -qynetdemo  (empty scene is fine).
    /// </summary>
    public sealed class NetDemo : MonoBehaviour
    {
        public static bool KeyW, KeyA, KeyS, KeyD, KeyFire;
        private NetDemoBridge _bridge;
        private NetRuntime _rt;
        private Texture2D _white;
        private GUIStyle _label;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-qynetdemo")
                {
                    new GameObject("QY_NetDemo").AddComponent<NetDemo>();
                    return;
                }
            }
        }

        private void Start()
        {
            _bridge = new NetDemoBridge();
            _rt = NetBootstrap.EnsureRuntime(_bridge, true);
            _white = Texture2D.whiteTexture;
        }

        private void OnGUI()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown || e.type == EventType.KeyUp)
            {
                bool down = e.type == EventType.KeyDown;
                switch (e.keyCode)
                {
                    case KeyCode.W: case KeyCode.UpArrow: KeyW = down; break;
                    case KeyCode.S: case KeyCode.DownArrow: KeyS = down; break;
                    case KeyCode.A: case KeyCode.LeftArrow: KeyA = down; break;
                    case KeyCode.D: case KeyCode.RightArrow: KeyD = down; break;
                    case KeyCode.Space: KeyFire = down; break;
                }
            }
            if (e.type != EventType.Repaint || _bridge == null || _rt == null || !_rt.Director.IsPlaying) return;
            if (_label == null) { _label = new GUIStyle(GUI.skin.label); _label.fontSize = 14; }
            _bridge.Draw(_white, _label);
        }
    }

    public sealed class NetDemoBridge : INetGameBridge
    {
        private const float Speed = 6f;
        private const float Scale = 12f;          // pixels per metre

        private sealed class Dot { public ushort Id; public ulong Client; public string Nick; public NetVec3 Pos; public NetVec3 Vel; public float Mx, Mz; }
        private sealed class Shot { public ushort Id; public ushort Owner; public NetVec3 Pos; public NetVec3 Dir; public float Life; }

        // server state
        private readonly Dictionary<ulong, Dot> _dots = new Dictionary<ulong, Dot>();
        private readonly List<Shot> _shots = new List<Shot>();
        private readonly List<NetEvent> _events = new List<NetEvent>();
        private ushort _nextId = 1;
        private float _time;

        // client state
        private NetVec3 _predicted;
        private bool _hasPredicted;
        private float _localYaw;
        private InterpFrame _frame = new InterpFrame();
        private readonly List<string> _log = new List<string>();
        private NetModeStartInfo _info;
        private bool _isHost;
        private ushort _localActor = ushort.MaxValue;
        private readonly Dictionary<ushort, string> _names = new Dictionary<ushort, string>();

        public void OnModeStart(NetModeStartInfo info)
        {
            _info = info; _isHost = info.IsHost; _dots.Clear(); _shots.Clear(); _events.Clear(); _time = 0f;
            _hasPredicted = false; _frame.Clear(); _names.Clear(); _log.Clear();
            _localActor = info.LocalActorId >= 0 ? (ushort)info.LocalActorId : ushort.MaxValue;
            for (int i = 0; i < info.Players.Count; i++)
                if (info.Players[i].ActorId >= 0) _names[(ushort)info.Players[i].ActorId] = info.Players[i].Nick;
            AddLog("对局开始 · 模式 " + info.Mode + " · seed " + info.Seed);
        }

        public void OnModeEnd(NetEndReason reason, string text) { AddLog("对局结束: " + reason + " " + text); _dots.Clear(); _shots.Clear(); }

        public int ServerSpawnPlayer(NetPlayerInfo player)
        {
            Dot d = new Dot();
            d.Id = _nextId++;
            d.Client = player.ClientId;
            d.Nick = player.Nick;
            d.Pos = new NetVec3(player.Slot * 6f - 3f, 0f, 0f);
            _dots[player.ClientId] = d;
            _names[d.Id] = player.Nick;
            if (player.ClientId == _info.LocalClientId) { _localActor = d.Id; _predicted = d.Pos; _hasPredicted = true; }
            return d.Id;
        }

        public void ServerDespawnPlayer(NetPlayerInfo player, string reason) { _dots.Remove(player.ClientId); AddLog(reason); }

        public void ServerApplyInput(ulong clientId, InputFrameMsg input, float dt)
        {
            Dot d;
            if (!_dots.TryGetValue(clientId, out d)) return;
            d.Mx = input.MoveX; d.Mz = input.MoveZ;
            for (int i = 0; i < input.Actions.Count; i++)
            {
                if (input.Actions[i].Kind != (byte)ActionKind.Sword) continue;
                Shot s = new Shot();
                s.Id = _nextId++; s.Owner = d.Id; s.Pos = d.Pos; s.Dir = new NetVec3(1f, 0f, 0f); s.Life = 1.5f;
                _shots.Add(s);
                NetEvent ev; ev.Kind = (byte)NetEventKind.FloatText; ev.Actor = d.Id; ev.Pos = d.Pos; ev.Arg = 0; ev.Text = d.Nick + " 出剑";
                _events.Add(ev);
            }
        }

        public void ServerStep(float dt)
        {
            _time += dt;
            foreach (KeyValuePair<ulong, Dot> kv in _dots)
            {
                Dot d = kv.Value;
                d.Vel = new NetVec3(d.Mx * Speed, 0f, d.Mz * Speed);
                d.Pos = d.Pos + d.Vel * dt;
            }
            for (int i = _shots.Count - 1; i >= 0; i--)
            {
                Shot s = _shots[i];
                s.Pos = s.Pos + s.Dir * (20f * dt);
                s.Life -= dt;
                if (s.Life <= 0f) _shots.RemoveAt(i);
            }
        }

        public void ServerFillSnapshot(SnapshotMsg into)
        {
            into.Mode = (byte)(_info != null ? _info.Mode : NetGameMode.Coop);
            into.Timer = _time;
            foreach (KeyValuePair<ulong, Dot> kv in _dots)
            {
                Dot d = kv.Value;
                ActorState a = new ActorState();
                a.Id = d.Id; a.Team = 0; a.Pos = d.Pos; a.Vel = d.Vel; a.Hp = 60f; a.Ling = 100f; a.Qi = 30f; a.LockId = ActorState.NoTarget;
                into.Actors.Add(a);
            }
            for (int i = 0; i < _shots.Count; i++)
            {
                WeaponState w = new WeaponState();
                w.Id = _shots[i].Id; w.Owner = _shots[i].Owner; w.Kind = 1; w.State = 1; w.Pos = _shots[i].Pos; w.Dir = _shots[i].Dir;
                into.Weapons.Add(w);
            }
        }

        public void ServerDrainEvents(List<NetEvent> into) { into.AddRange(_events); _events.Clear(); }

        public bool ClientSampleInput(InputFrameMsg into)
        {
            float mx = (NetDemo.KeyD ? 1f : 0f) - (NetDemo.KeyA ? 1f : 0f);
            float mz = (NetDemo.KeyW ? 1f : 0f) - (NetDemo.KeyS ? 1f : 0f);
            float l = Mathf.Sqrt(mx * mx + mz * mz);
            if (l > 1f) { mx /= l; mz /= l; }
            into.MoveX = mx; into.MoveZ = mz; into.Yaw = _localYaw;
            if (NetDemo.KeyFire)
            {
                NetDemo.KeyFire = false;       // one-shot
                ActionEvt a; a.Seq = 0; a.Kind = (byte)ActionKind.Sword; a.Arg = 0;
                into.Actions.Add(a);
            }
            return true;
        }

        public void ClientPredict(InputFrameMsg latestInput, float dt)
        {
            if (!_hasPredicted) { _hasPredicted = true; }
            _predicted = _predicted + new NetVec3(latestInput.MoveX * Speed, 0f, latestInput.MoveZ * Speed) * dt;
        }

        public bool ClientGetPredictedPosition(out NetVec3 pos) { pos = _predicted; return _hasPredicted; }
        public void ClientApplyPositionCorrection(NetVec3 delta) { _predicted = _predicted + delta; }

        public void ClientApplySnapshot(SnapshotMsg snapshot)
        {
            if (!_hasPredicted)
            {
                int i = snapshot.FindActor(_localActor);
                if (i >= 0) { _predicted = snapshot.Actors[i].Pos; _hasPredicted = true; }
            }
        }

        public void ClientRender(InterpFrame frame, float dt)
        {
            _frame.Clear();
            _frame.Actors.AddRange(frame.Actors);
            _frame.Weapons.AddRange(frame.Weapons);
        }

        public void ClientDispatchEvents(List<NetEvent> events)
        {
            for (int i = 0; i < events.Count; i++) AddLog(events[i].Text);
        }

        private void AddLog(string s)
        {
            _log.Add(s);
            if (_log.Count > 6) _log.RemoveAt(0);
        }

        // ---- drawing (called from NetDemo.OnGUI) ----
        public void Draw(Texture2D white, GUIStyle label)
        {
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            Color old = GUI.color;
            if (_isHost)
            {
                foreach (KeyValuePair<ulong, Dot> kv in _dots) DrawDot(white, label, cx, cy, kv.Value.Pos, kv.Value.Nick, kv.Value.Id == _localActor ? Color.cyan : Color.yellow);
                for (int i = 0; i < _shots.Count; i++) DrawDot(white, label, cx, cy, _shots[i].Pos, null, Color.white, 4f);
            }
            else
            {
                for (int i = 0; i < _frame.Actors.Count; i++)
                {
                    ActorState a = _frame.Actors[i];
                    string nm; _names.TryGetValue(a.Id, out nm);
                    if (a.Id == _localActor) DrawDot(white, label, cx, cy, _predicted, nm, Color.cyan);
                    else DrawDot(white, label, cx, cy, a.Pos, nm, Color.yellow);
                }
                for (int i = 0; i < _frame.Weapons.Count; i++) DrawDot(white, label, cx, cy, _frame.Weapons[i].Pos, null, Color.white, 4f);
            }
            GUI.color = old;
            for (int i = 0; i < _log.Count; i++) GUI.Label(new Rect(10f, 60f + i * 20f, 600f, 22f), _log[i], label);
            GUI.Label(new Rect(10f, 40f, 600f, 22f), "WASD 移动 · 空格 出剑 (演示)", label);
        }

        private static void DrawDot(Texture2D white, GUIStyle label, float cx, float cy, NetVec3 p, string name, Color c, float size)
        {
            GUI.color = c;
            GUI.DrawTexture(new Rect(cx + p.X * Scale - size, cy - p.Z * Scale - size, size * 2f, size * 2f), white);
            if (name != null) { GUI.color = Color.white; GUI.Label(new Rect(cx + p.X * Scale + 10f, cy - p.Z * Scale - 10f, 160f, 22f), name, label); }
        }

        private static void DrawDot(Texture2D white, GUIStyle label, float cx, float cy, NetVec3 p, string name, Color c)
        {
            DrawDot(white, label, cx, cy, p, name, c, 9f);
        }
    }
}
