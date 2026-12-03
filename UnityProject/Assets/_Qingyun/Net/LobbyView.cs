using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Net.Wire;

namespace Qingyun.Net
{
    /// <summary>
    /// Minimal lobby UI drawn with IMGUI (OnGUI): needs no prefab, canvas, UI Toolkit asset or input module.
    /// Host: mode, nickname, local LAN IP:port, 「创建房间」「开始」. Guest: IP:port, 「加入」「准备」.
    /// Also draws a small latency indicator during a match. The Game/UI layer may replace it with its own UI
    /// by driving NetSession / NetGameDirector directly; set Visible=false to hide this one.
    /// </summary>
    public sealed class LobbyView : MonoBehaviour
    {
        public bool Visible = true;
        public bool ShowLatencyHud = true;
        public string DefaultHostPort = "7777";

        private NetSession _s;
        private NetGameDirector _d;

        private string _nick;
        private string _portText;
        private string _joinText = "";
        private string _relayCode = "";
        private int _modeIdx;
        private List<string> _ips = new List<string>();
        private string _notice = "";
        private double _noticeUntil;
        private Font _font;
        private bool _fontTried;
        private GUIStyle _title, _label, _small, _btn, _field, _box;
        private int _lastStyleSize;

        private static readonly string[] ModeNames = { "合作·云海群战", "对战·演武场", "云海正邪 · 不限人数" };

        public void Bind(NetSession session, NetGameDirector director)
        {
            if (_d != null) _d.Notice -= OnNotice;
            if (_s != null) _s.StateChanged -= OnState;
            _s = session;
            _d = director;
            if (_d != null) _d.Notice += OnNotice;
            if (_s != null) _s.StateChanged += OnState;
        }

        private void OnDestroy()
        {
            if (_d != null) _d.Notice -= OnNotice;
            if (_s != null) _s.StateChanged -= OnState;
        }

        private void Awake()
        {
            _nick = PlayerPrefs.GetString("qy.nick", "云游客");
            _portText = DefaultHostPort;
            _joinText = PlayerPrefs.GetString("qy.joinAddr", "");
            _modeIdx = 0;
        }

        private void Start()
        {
            RefreshIps();
        }

        private void RefreshIps()
        {
            try { _ips = LocalAddress.GetIPv4List(); }
            catch (Exception) { _ips = new List<string>(); }
        }

        private void OnNotice(string t) { SetNotice(t); }

        private void OnState(NetSessionState st, string reason)
        {
            if (!string.IsNullOrEmpty(reason)) SetNotice(reason);
        }

        private void SetNotice(string t)
        {
            _notice = t ?? "";
            _noticeUntil = Time.realtimeSinceStartupAsDouble + 8.0;
        }

        private void EnsureFont()
        {
            if (_fontTried) return;
            _fontTried = true;
            try
            {
                _font = Font.CreateDynamicFontFromOSFont(
                    new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "微软雅黑", "PingFang SC", "Noto Sans CJK SC", "Source Han Sans SC", "SimHei", "Arial" }, 16);
            }
            catch (Exception) { _font = null; }
        }

        private void EnsureStyles(int size)
        {
            if (_box != null && _lastStyleSize == size) return;
            _lastStyleSize = size;
            EnsureFont();
            _title = new GUIStyle(GUI.skin.label); _title.fontSize = size + 6; _title.fontStyle = FontStyle.Bold;
            _label = new GUIStyle(GUI.skin.label); _label.fontSize = size; _label.wordWrap = true;
            _small = new GUIStyle(GUI.skin.label); _small.fontSize = size - 2; _small.wordWrap = true;
            _btn = new GUIStyle(GUI.skin.button); _btn.fontSize = size;
            _field = new GUIStyle(GUI.skin.textField); _field.fontSize = size;
            _box = new GUIStyle(GUI.skin.box); _box.fontSize = size;
            if (_font != null)
            {
                _title.font = _font; _label.font = _font; _small.font = _font;
                _btn.font = _font; _field.font = _font; _box.font = _font;
            }
        }

        private void OnGUI()
        {
            if (_s == null) return;
            float scale = Mathf.Max(1f, Screen.height / 720f);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            EnsureStyles(16);

            float vw = Screen.width / scale;
            float vh = Screen.height / scale;

            if (_d != null && _d.IsPlaying)
            {
                if (ShowLatencyHud) DrawHud(vw);
            }
            else if (Visible && !(_s.IsActive && _s.IsArena))
            {
                float w = Mathf.Min(520f, vw - 20f);
                float h = Mathf.Min(560f, vh - 20f);
                Rect r = new Rect((vw - w) * 0.5f, (vh - h) * 0.5f, w, h);
                GUI.Box(r, GUIContent.none, _box);
                GUILayout.BeginArea(new Rect(r.x + 14f, r.y + 12f, r.width - 28f, r.height - 24f));
                DrawLobby();
                GUILayout.EndArea();
            }

            if (!string.IsNullOrEmpty(_notice) && Time.realtimeSinceStartupAsDouble < _noticeUntil)
            {
                GUI.Label(new Rect(10f, vh - 34f, vw - 20f, 28f), _notice, _small);
            }
            GUI.matrix = old;
        }

        private void DrawHud(float vw)
        {
            string t;
            if (_s.IsHost) t = "联机 · 房主";
            else t = "联机 · 延迟 " + _s.LocalRttMs + " ms";
            float x = vw - 180f;      // 右上角: 左上角是玩家名字/气血条(Hud), 放那里会叠字、按钮被血条盖住
            GUI.Label(new Rect(x, 6f, 170f, 24f), t, _small);
            if (GUI.Button(new Rect(x, 30f, 96f, 24f), _s.IsHost ? (_s.IsArena ? "回到房间" : "结束对局") : "离开联机", _btn))
            {
                if (_s.IsHost) { if (_s.IsArena) _d.HostBackToRoom(); else _d.HostEndMatch("房主结束了对局"); }
                else _d.LeaveSession();
            }
        }

        private void DrawLobby()
        {
            GUILayout.Label("联机 · 青云试剑", _title);
            GUILayout.Space(4f);

            if (_s.State == NetSessionState.Idle) DrawIdle();
            else if (_s.State == NetSessionState.Connecting) DrawConnecting();
            else DrawRoom();

            GUILayout.FlexibleSpace();
            GUILayout.Label("版本 " + NetSession.BuildId + (NetSession.RelayProvider != null ? "   Relay 可用" : ""), _small);
        }

        private void DrawIdle()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("昵称", _label, GUILayout.Width(60f));
            _nick = GUILayout.TextField(_nick ?? "", Handshake.MaxNickChars, _field);
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("模式 (由房主决定)", _label);
            _modeIdx = GUILayout.Toolbar(_modeIdx, ModeNames, _btn);

            GUILayout.Space(10f);
            GUILayout.Label("—— 作为房主 ——", _label);
            GUILayout.BeginHorizontal();
            GUILayout.Label("端口", _label, GUILayout.Width(60f));
            _portText = GUILayout.TextField(_portText ?? "", 5, _field, GUILayout.Width(90f));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("刷新 IP", _btn, GUILayout.Width(90f))) RefreshIps();
            GUILayout.EndHorizontal();
            string ipLine = "本机局域网 IP: ";
            for (int i = 0; i < _ips.Count && i < 4; i++) ipLine += (i > 0 ? "  /  " : "") + _ips[i];
            GUILayout.Label(ipLine, _small);
            if (GUILayout.Button("创建房间", _btn, GUILayout.Height(30f)))
            {
                ushort port;
                if (!ushort.TryParse(_portText, out port) || port < 1024) { SetNotice("端口无效 (1024-65535)"); }
                else
                {
                    PlayerPrefs.SetString("qy.nick", _nick);
                    _s.StartHost(port, _nick, (NetGameMode)_modeIdx);
                }
            }

            GUILayout.Space(10f);
            GUILayout.Label("—— 作为客人 ——", _label);
            GUILayout.BeginHorizontal();
            GUILayout.Label("房主", _label, GUILayout.Width(60f));
            _joinText = GUILayout.TextField(_joinText ?? "", 64, _field);
            GUILayout.EndHorizontal();
            GUILayout.Label("填写房主的 IP:端口, 例如 192.168.1.10:7777 (省略端口则用 7777)", _small);
            if (GUILayout.Button("加入", _btn, GUILayout.Height(30f)))
            {
                PlayerPrefs.SetString("qy.nick", _nick);
                PlayerPrefs.SetString("qy.joinAddr", _joinText);
                _s.StartJoin(_joinText, _nick);
            }

            if (NetSession.RelayProvider != null)
            {
                GUILayout.Space(10f);
                GUILayout.Label("—— Unity Relay (跨网) ——", _label);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Relay 创建房间", _btn))
                {
                    _s.StartHostRelay(_nick, (NetGameMode)_modeIdx,
                        code => SetNotice("Relay 房间码: " + code),
                        err => SetNotice(err));
                }
                _relayCode = GUILayout.TextField(_relayCode ?? "", 12, _field, GUILayout.Width(110f));
                if (GUILayout.Button("Relay 加入", _btn))
                {
                    _s.StartJoinRelay(_relayCode, _nick, err => SetNotice(err));
                }
                GUILayout.EndHorizontal();
            }
        }

        private void DrawConnecting()
        {
            GUILayout.Space(20f);
            GUILayout.Label("正在连接房主…", _label);
            GUILayout.Label("若长时间无响应, 请检查 IP/端口、防火墙, 并确认房主已创建房间。", _small);
            GUILayout.Space(10f);
            if (GUILayout.Button("取消", _btn, GUILayout.Height(30f))) _s.Shutdown("已取消连接");
        }

        private void DrawRoom()
        {
            bool host = _s.IsHost;
            RosterMsg roster = _s.Roster;

            if (host)
            {
                string addr = _ips.Count > 0 ? _ips[0] : "127.0.0.1";
                if (!string.IsNullOrEmpty(_s.RelayJoinCode))
                {
                    GUILayout.Label("Relay 房间码: " + _s.RelayJoinCode, _label);
                }
                else
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("房间地址  " + addr + ":" + _s.ListenPort, _label);
                    if (GUILayout.Button("复制", _btn, GUILayout.Width(70f))) GUIUtility.systemCopyBuffer = addr + ":" + _s.ListenPort;
                    GUILayout.EndHorizontal();
                    GUILayout.Label("同一局域网/VPN 内的客人填写此地址; 公网需要在路由器做端口映射 (UDP " + _s.ListenPort + ") 并放行防火墙。", _small);
                }
                GUILayout.Space(6f);
                GUILayout.Label("模式", _label);
                int idx = (int)roster.Mode;
                int ni = GUILayout.Toolbar(idx, ModeNames, _btn);
                if (ni != idx) _s.HostSetMode((NetGameMode)ni);
            }
            else
            {
                GUILayout.Label("已连接房主 · 延迟 " + _s.LocalRttMs + " ms", _label);
                GUILayout.Label("模式: " + ModeNames[Mathf.Clamp((int)roster.Mode, 0, ModeNames.Length - 1)], _label);
            }

            GUILayout.Space(8f);
            GUILayout.Label("玩家", _label);
            for (int i = 0; i < roster.Entries.Count; i++)
            {
                RosterEntry e = roster.Entries[i];
                string line = (e.Slot == 0 ? "[房主] " : "[客人] ") + e.Nick
                    + (e.ClientId == _s.LocalClientId ? " (你)" : "")
                    + "    " + (e.Slot == 0 ? "—" : e.RttMs + " ms")
                    + "    " + (e.Ready ? "已准备" : "未准备");
                GUILayout.Label(line, _label);
            }
            if (roster.Entries.Count < 2) GUILayout.Label("等待客人加入…", _small);

            GUILayout.Space(10f);
            if (host)
            {
                bool can = roster.Entries.Count >= 1 && _s.AllGuestsReady;
                GUI.enabled = can;
                if (GUILayout.Button(roster.Entries.Count < 2 ? "开始 (单人测试)" : "开始", _btn, GUILayout.Height(34f)))
                {
                    if (!_d.HostStartGame()) SetNotice("无法开始: 请确认游戏层已接入");
                }
                GUI.enabled = true;
                if (!can) GUILayout.Label("需要所有客人点「准备」", _small);
                if (GUILayout.Button("关闭房间", _btn, GUILayout.Height(28f))) _s.Shutdown("房间已关闭");
            }
            else
            {
                int me = roster.Find(_s.LocalClientId);
                bool ready = me >= 0 && roster.Entries[me].Ready;
                if (GUILayout.Button(ready ? "取消准备" : "准备", _btn, GUILayout.Height(34f))) _s.SendReady(!ready);
                if (GUILayout.Button("离开", _btn, GUILayout.Height(28f))) _s.Shutdown("已离开房间");
            }
        }
    }
}
