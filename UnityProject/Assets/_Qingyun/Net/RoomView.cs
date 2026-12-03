using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Net.Wire;

namespace Qingyun.Net
{
    /// <summary>
    /// 「云海正邪 3v3」 room screen drawn with IMGUI (OnGUI): no prefab, canvas or UI asset needed.
    /// Layout: title bar | two team columns of seat cards (left) + settings tabs (right) | chat + start bar (bottom).
    /// Tabs: 房间 (options) / 我的法宝功法 (realm, 法宝, 功法, validation, stat card, save/load) / AI 管理 (host).
    /// All edits are sent as RoomCmd; the host validates and rebroadcasts the room state.
    /// </summary>
    public sealed class RoomView : MonoBehaviour
    {
        public bool Visible = true;

        private NetSession _s;
        private NetGameDirector _d;

        // fonts / styles
        private Font _font;
        private bool _fontTried;
        private GUIStyle _lbl, _small, _title, _btn, _field, _box, _chip, _big;
        private int _styleSize;

        // ui state
        private int _tab;
        private int _sel = -1;
        private Vector2 _tabScroll, _chatScroll, _resScroll;
        private readonly List<string> _chat = new List<string>();
        private string _chatInput = "";
        private string _notice = "";
        private double _noticeUntil;

        // working copies
        private RoomOptions _opt = new RoomOptions();
        private bool _optDirty;
        private ushort _seenVersion = 0xFFFF;
        private SeatConfig _cfg = new SeatConfig();
        private int _cfgSeat = -1;
        private bool _cfgDirty;
        private string _saveName = "我的配置";
        private LoadoutLibraryDto _lib;

        private static readonly string[] TabNames = { "房间", "我的法宝功法", "AI 管理" };

        public void Bind(NetSession session, NetGameDirector director)
        {
            if (_s != null)
            {
                _s.ChatReceived -= OnChat;
                _s.RoomError -= OnRoomError;
            }
            if (_d != null) _d.Notice -= OnNotice;
            _s = session;
            _d = director;
            if (_s != null)
            {
                _s.ChatReceived += OnChat;
                _s.RoomError += OnRoomError;
            }
            if (_d != null) _d.Notice += OnNotice;
        }

        private void OnDestroy()
        {
            if (_s != null) { _s.ChatReceived -= OnChat; _s.RoomError -= OnRoomError; }
            if (_d != null) _d.Notice -= OnNotice;
        }

        private void OnChat(ChatMsg m)
        {
            string prefix = m.System ? "[系统] " : (m.Team == TeamId.None ? "" : "[" + TeamId.Name(m.Team) + "] ") + m.Nick + ": ";
            _chat.Add(prefix + m.Text);
            if (_chat.Count > 80) _chat.RemoveAt(0);
            _chatScroll.y = 1e6f;
        }

        private void OnRoomError(string e) { SetNotice(e); }
        private void OnNotice(string e) { SetNotice(e); }

        private void SetNotice(string t)
        {
            _notice = t ?? "";
            _noticeUntil = Time.realtimeSinceStartupAsDouble + 6.0;
        }

        // ------------------------------------------------------------------ styles
        private void EnsureStyles(int size)
        {
            if (_box != null && _styleSize == size) return;
            _styleSize = size;
            if (!_fontTried)
            {
                _fontTried = true;
                try
                {
                    _font = Font.CreateDynamicFontFromOSFont(
                        new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "微软雅黑", "PingFang SC", "Noto Sans CJK SC", "Source Han Sans SC", "SimHei", "Arial" }, 16);
                }
                catch (Exception) { _font = null; }
            }
            _lbl = new GUIStyle(GUI.skin.label); _lbl.fontSize = size; _lbl.wordWrap = false;
            _small = new GUIStyle(GUI.skin.label); _small.fontSize = size - 3; _small.wordWrap = true;
            _chip = new GUIStyle(GUI.skin.label); _chip.fontSize = size - 4; _chip.wordWrap = true;
            _title = new GUIStyle(GUI.skin.label); _title.fontSize = size + 6; _title.fontStyle = FontStyle.Bold;
            _big = new GUIStyle(GUI.skin.label); _big.fontSize = size * 4; _big.fontStyle = FontStyle.Bold; _big.alignment = TextAnchor.MiddleCenter;
            _btn = new GUIStyle(GUI.skin.button); _btn.fontSize = size - 2;
            _field = new GUIStyle(GUI.skin.textField); _field.fontSize = size - 1;
            _box = new GUIStyle(GUI.skin.box); _box.fontSize = size;
            if (_font != null)
            {
                _lbl.font = _font; _small.font = _font; _chip.font = _font; _title.font = _font; _big.font = _font;
                _btn.font = _font; _field.font = _font; _box.font = _font;
            }
        }

        private static Color TeamColor(int team) { return team == 0 ? new Color(0.95f, 0.78f, 0.35f) : new Color(0.72f, 0.52f, 0.95f); }

        // ------------------------------------------------------------------ main
        private void OnGUI()
        {
            if (_s == null || !Visible || !_s.IsActive || !_s.IsArena) return;
            RoomState st = _s.ArenaState;
            if (st == null) return;
            bool playing = _d != null && _d.IsPlaying;
            bool results = st.Phase == ArenaPhase.Results && _d != null && _d.LastResult != null;
            if (playing && !results) return;

            float scale = Mathf.Max(1f, Screen.height / 720f);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            EnsureStyles(16);
            float vw = Screen.width / scale, vh = Screen.height / scale;
            Color oldColor = GUI.color;

            if (results)
            {
                DrawResults(new Rect(vw * 0.5f - 400f, 40f, 800f, vh - 80f), st);
            }
            else
            {
                SyncWorkingCopies(st);
                DrawRoom(new Rect(10f, 10f, vw - 20f, vh - 20f), st);
            }
            GUI.color = oldColor;
            GUI.matrix = old;
        }

        private void SyncWorkingCopies(RoomState st)
        {
            int me = st.FindSeat(_s.LocalClientId);
            if (_sel < 0 || _sel >= RoomState.SeatCount || st.Seats[_sel].IsEmpty) _sel = me;
            if (st.Version != _seenVersion)
            {
                _seenVersion = st.Version;
                if (!_optDirty) _opt = st.Options.Clone();
                if (!_cfgDirty) _cfgSeat = -2;      // force reload
            }
            if (_sel >= 0 && (_cfgSeat != _sel) && !_cfgDirty)
            {
                _cfgSeat = _sel;
                _cfg = st.Seats[_sel].Cfg.Clone();
            }
        }

        // ------------------------------------------------------------------ room layout
        private void DrawRoom(Rect r, RoomState st)
        {
            GUI.Box(r, GUIContent.none, _box);
            bool host = _s.IsHost;

            // title bar
            string addr = !string.IsNullOrEmpty(_s.RelayJoinCode) ? "Relay 房间码 " + _s.RelayJoinCode
                : (host ? "房号 " + FirstIp() + ":" + _s.ListenPort : "已连接房主");
            GUI.Label(new Rect(r.x + 14f, r.y + 6f, 460f, 34f), "云海正邪 · " + st.Options.Name, _title);
            GUI.Label(new Rect(r.x + 480f, r.y + 12f, 380f, 24f), addr, _lbl);
            if (host && GUI.Button(new Rect(r.x + 840f, r.y + 10f, 56f, 24f), "复制", _btn)) GUIUtility.systemCopyBuffer = FirstIp() + ":" + _s.ListenPort;
            GUI.Label(new Rect(r.xMax - 270f, r.y + 12f, 150f, 24f), host ? "房主" : "延迟 " + _s.LocalRttMs + " ms", _lbl);
            { int pz, px; RoomModel.PlannedCounts(st, out pz, out px); GUI.Label(new Rect(r.xMax - 430f, r.y + 12f, 150f, 24f), "开局 " + pz + " v " + px, _lbl); }
            if (GUI.Button(new Rect(r.xMax - 110f, r.y + 10f, 96f, 26f), host ? "关闭房间" : "离开", _btn))
                _d.LeaveSession();

            float top = r.y + 46f;
            float bottomH = 190f;
            float contentH = r.height - 46f - bottomH - 8f;
            float leftW = Mathf.Floor(r.width * 0.60f);

            DrawTeams(new Rect(r.x + 8f, top, leftW - 12f, contentH), st);
            DrawTabs(new Rect(r.x + leftW, top, r.width - leftW - 8f, contentH), st);
            DrawBottom(new Rect(r.x + 8f, top + contentH + 6f, r.width - 16f, bottomH), st);

            if (st.Phase == ArenaPhase.Countdown)
            {
                GUI.color = new Color(0f, 0f, 0f, 0.55f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(r.x, r.y + r.height * 0.3f, r.width, 140f), st.Countdown.ToString(), _big);
                GUI.Label(new Rect(r.x, r.y + r.height * 0.3f + 130f, r.width, 28f), "即将进入 " + ArenaMaps.Names[Mathf.Clamp(st.Options.Map, 0, 2)] + " ...", _lbl);
                if (host && GUI.Button(new Rect(r.center.x - 60f, r.y + r.height * 0.3f + 170f, 120f, 30f), "取消", _btn)) Send(RoomCmdKind.CancelCountdown, 0, 0);
            }

            if (!string.IsNullOrEmpty(_notice) && Time.realtimeSinceStartupAsDouble < _noticeUntil)
            {
                GUI.color = new Color(1f, 0.85f, 0.4f);
                GUI.Label(new Rect(r.x + 14f, r.yMax - 24f, r.width - 28f, 22f), _notice, _small);
                GUI.color = Color.white;
            }
        }

        private string FirstIp()
        {
            List<string> ips = LocalAddress.GetIPv4List();
            return ips.Count > 0 ? ips[0] : "127.0.0.1";
        }

        private void Send(RoomCmdKind k, int seat, int arg)
        {
            RoomCmd c = new RoomCmd();
            c.Kind = k; c.Seat = (byte)seat; c.Arg = (byte)arg;
            _s.SendRoomCmd(c);
        }

        // ------------------------------------------------------------------ team columns
        private readonly Vector2[] _teamScroll = new Vector2[2];
        private void DrawTeams(Rect r, RoomState st)
        {
            float colW = (r.width - 8f) * 0.5f;
            const float cardH = 118f, gap = 4f;
            for (int team = 0; team < 2; team++)
            {
                Rect col = new Rect(r.x + team * (colW + 8f), r.y, colW, r.height);
                GUI.color = TeamColor(team);
                int total = st.Count(team, SeatKind.Human) + st.Count(team, SeatKind.Ai);
                byte sect = st.Options.SectOf(team);
                GUI.Label(new Rect(col.x + 4f, col.y, col.width, 24f), (team == 0 ? "我方 · " : "敌方 · ") + Catalog.TeamLabel(st.Options, team) + (Catalog.SectEvil(sect) ? " (邪道)" : " (正道)") + "  (" + total + " 人, 不限人数)", _lbl);
                GUI.color = Color.white;
                // 显示: 已有人/已锁定的座位 + 1 个空座, 避免 16 个空位铺满屏幕
                List<int> shown = new List<int>();
                bool showedEmpty = false;
                for (int i = 0; i < RoomState.SeatsPerTeam; i++)
                {
                    int sid = RoomState.SeatId(team, i);
                    SeatInfo si = st.Seats[sid];
                    if (!si.IsEmpty || si.Locked) { shown.Add(sid); continue; }
                    if (!showedEmpty) { shown.Add(sid); showedEmpty = true; }
                }
                Rect view = new Rect(col.x, col.y + 28f, col.width, col.height - 28f);
                Rect content = new Rect(0, 0, view.width - 16f, shown.Count * (cardH + gap));
                _teamScroll[team] = GUI.BeginScrollView(view, _teamScroll[team], content);
                for (int k = 0; k < shown.Count; k++)
                {
                    Rect card = new Rect(0, k * (cardH + gap), content.width, cardH);
                    DrawSeat(card, st, shown[k]);
                }
                GUI.EndScrollView();
            }
        }

        private void DrawSeat(Rect c, RoomState st, int seat)
        {
            SeatInfo s = st.Seats[seat];
            bool host = _s.IsHost;
            bool lobby = st.Phase == ArenaPhase.Lobby;
            int team = RoomState.TeamOf(seat);
            int me = st.FindSeat(_s.LocalClientId);

            GUI.color = seat == _sel ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 1f, 1f, 0.85f);
            GUI.Box(c, GUIContent.none, _box);
            GUI.color = Color.white;

            if (s.IsEmpty)
            {
                GUI.Label(new Rect(c.x + 10f, c.y + 8f, c.width - 20f, 24f), s.Locked ? "座位已锁定" : "空位", _lbl);
                if (!s.Locked) GUI.Label(new Rect(c.x + 10f, c.y + 32f, c.width - 20f, 40f), st.Options.AiFill ? "开局时由 AI 补位 (或房主手动添加)" : "AI 补位已关闭, 该座位将保持空缺", _small);
                float y = c.yMax - 30f;
                float x = c.x + 8f;
                GUI.enabled = lobby && !s.Locked && me >= 0;
                if (GUI.Button(new Rect(x, y, 70f, 24f), "坐这里", _btn)) Send(RoomCmdKind.Sit, seat, 0);
                x += 76f;
                GUI.enabled = host && lobby;
                if (host)
                {
                    GUI.enabled = lobby && !s.Locked;
                    if (GUI.Button(new Rect(x, y, 84f, 24f), "+ 添加 AI", _btn)) Send(RoomCmdKind.AddAi, seat, 0);
                    x += 90f;
                    GUI.enabled = lobby;
                    if (GUI.Button(new Rect(x, y, 70f, 24f), s.Locked ? "解锁" : "锁定", _btn)) Send(RoomCmdKind.LockSeat, seat, s.Locked ? 0 : 1);
                }
                GUI.enabled = true;
                return;
            }

            // avatar placeholder (click = select seat for editing)
            Rect av = new Rect(c.x + 8f, c.y + 8f, 46f, 46f);
            GUI.color = TeamColor(team);
            GUI.DrawTexture(av, Texture2D.whiteTexture);
            GUI.color = Color.black;
            string nm = s.IsAi ? s.Cfg.AiName : s.Nick;
            GUI.Label(new Rect(av.x + 12f, av.y + 8f, 30f, 30f), string.IsNullOrEmpty(nm) ? "?" : nm.Substring(0, 1), _lbl);
            GUI.color = Color.white;
            if (GUI.Button(av, GUIContent.none, GUIStyle.none)) { if (_sel != seat) { _sel = seat; _cfgSeat = -2; _cfgDirty = false; } }

            string tag = "";
            if (s.IsHuman && s.ClientId == st.HostId) tag = "[房主] ";
            else if (s.IsAi) tag = "[AI] ";
            string you = (s.IsHuman && s.ClientId == _s.LocalClientId) ? " (你)" : "";
            GUI.Label(new Rect(c.x + 62f, c.y + 6f, c.width - 200f, 22f), tag + nm + you, _lbl);

            // badges
            string badge;
            if (s.IsAi) badge = AiTier.Label(s.Cfg.AiSkill) + (s.Cfg.AiSense ? " 神识" : "");
            else badge = (s.Ready ? "已准备" : "未准备") + (s.ClientId == st.HostId ? "" : "  " + s.RttMs + "ms");
            GUI.color = s.IsAi ? new Color(0.7f, 0.85f, 1f) : (s.Ready ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.7f, 0.5f));
            GUI.Label(new Rect(c.xMax - 150f, c.y + 6f, 144f, 22f), badge, _small);
            GUI.color = Color.white;

            Loadout eff = RoomModel.EffectiveFor(st, seat);
            string realm = Catalog.RealmLabel(eff.Realm, eff.Stage) + (st.Options.UniformRealm ? " (统一)" : "");
            string preset = s.Cfg.Preset < LoadoutTable.PresetCount ? LoadoutTable.PresetName((byte)(Catalog.SectEvil(st.Options.SectOf(team)) ? TeamId.Xie : TeamId.Zheng), s.Cfg.Preset) : "自定义";
            GUI.Label(new Rect(c.x + 62f, c.y + 28f, c.width - 70f, 22f), realm + " · " + preset, _small);

            // 开局按本方门派套法宝功法(Sects.Apply), 所以卡片显示门派配置而不是座位里的自定义法宝
            byte sect = st.Options.SectOf(team);
            GUI.Label(new Rect(c.x + 8f, c.y + 56f, c.width - 16f, c.height - 88f), Catalog.SectName(sect) + ": " + Catalog.SectDesc[Catalog.SectValid(sect) ? sect : 0], _chip);

            // actions
            float by = c.yMax - 28f;
            float bx = c.x + 8f;
            bool canEdit = _s.IsHost || (s.IsHuman && s.ClientId == _s.LocalClientId);
            if (canEdit && GUI.Button(new Rect(bx, by, 60f, 24f), "编辑", _btn)) { _sel = seat; _cfgSeat = -2; _cfgDirty = false; _tab = 1; }
            bx += 66f;
            if (host && lobby)
            {
                if (s.IsAi && GUI.Button(new Rect(bx, by, 60f, 24f), "移除", _btn)) Send(RoomCmdKind.RemoveAi, seat, 0);
                if (s.IsHuman && s.ClientId != st.HostId && GUI.Button(new Rect(bx, by, 60f, 24f), "踢出", _btn)) Send(RoomCmdKind.Kick, seat, 0);
                bx += 66f;
                int other = FirstOpenSeat(st, 1 - team);
                GUI.enabled = other >= 0;
                if (GUI.Button(new Rect(bx, by, 90f, 24f), "换到" + (team == 0 ? "敌方" : "我方"), _btn)) Send(RoomCmdKind.Move, seat, other);
                GUI.enabled = true;
            }
        }

        private static int FirstOpenSeat(RoomState st, int team)
        {
            for (int i = 0; i < RoomState.SeatsPerTeam; i++)
            {
                int id = RoomState.SeatId(team, i);
                if (st.Seats[id].IsEmpty && !st.Seats[id].Locked) return id;
            }
            return -1;
        }

        // ------------------------------------------------------------------ tabs
        private void DrawTabs(Rect r, RoomState st)
        {
            GUI.Box(r, GUIContent.none, _box);
            _tab = GUI.Toolbar(new Rect(r.x + 6f, r.y + 6f, r.width - 12f, 28f), _tab, TabNames, _btn);
            Rect body = new Rect(r.x + 8f, r.y + 40f, r.width - 16f, r.height - 46f);
            GUILayout.BeginArea(body);
            _tabScroll = GUILayout.BeginScrollView(_tabScroll);
            if (_tab == 0) TabRoom(st);
            else if (_tab == 1) TabLoadout(st);
            else TabAi(st);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private bool Row(string label, float w)
        {
            GUILayout.Label(label, _lbl, GUILayout.Width(w));
            return true;
        }

        // ---- tab 0: room options ----
        private void TabRoom(RoomState st)
        {
            bool host = _s.IsHost;
            bool lobby = st.Phase == ArenaPhase.Lobby;
            GUI.enabled = host && lobby;
            RoomOptions o = _opt;
            bool changed = false, applyNow = false;      // applyNow: 修为/境界一改立即生效, 不必再点「应用房间设置」

            GUILayout.BeginHorizontal(); Row("房间名", 70f);
            string nn = GUILayout.TextField(o.Name ?? "", 16, _field);
            if (nn != o.Name) { o.Name = nn; changed = true; }
            GUILayout.EndHorizontal();

            GUILayout.Label("地图", _lbl);
            int map = GUILayout.Toolbar(o.Map, ArenaMaps.Names, _btn);
            if (map != o.Map) { o.Map = (byte)map; changed = true; applyNow = true; }

            // 双方门派: 决定该方全员(含 AI 补位)的法宝功法与配色; 一改立即同步给所有客人
            for (int t = 0; t < 2; t++)
            {
                GUILayout.Label((t == 0 ? "我方门派" : "敌方门派") + " · " + Catalog.SectName(o.SectOf(t)), _lbl);
                int sc = GUILayout.Toolbar(o.SectOf(t), Catalog.SectNames, _btn);
                if (sc != o.SectOf(t)) { o.SetSect(t, (byte)sc); changed = true; applyNow = true; }
                GUILayout.Label(Catalog.SectDesc[Catalog.SectValid(o.SectOf(t)) ? o.SectOf(t) : 0], _small);
            }

            bool uni = GUILayout.Toggle(o.UniformRealm, " 统一修为 (全员同一境界)", _lbl);
            if (uni != o.UniformRealm) { o.UniformRealm = uni; changed = true; applyNow = true; }
            if (o.UniformRealm)
            {
                int ur = GUILayout.Toolbar(o.UniRealm, Catalog.RealmNames, _btn);
                if (ur != o.UniRealm) { o.UniRealm = (byte)ur; changed = true; applyNow = true; }
                int us = GUILayout.Toolbar(o.UniStage, Catalog.StageNames, _btn);
                if (us != o.UniStage) { o.UniStage = (byte)us; changed = true; applyNow = true; }
            }
            else GUILayout.Label("关闭统一修为: 每个座位在「我的法宝功法」里自选境界", _small);

            bool aif = GUILayout.Toggle(o.AiFill, " 开局时 AI 补位空座位", _lbl);
            if (aif != o.AiFill) { o.AiFill = aif; changed = true; applyNow = true; }

            GUILayout.BeginHorizontal(); Row("回合 " + o.RoundSeconds / 60 + ":" + (o.RoundSeconds % 60).ToString("00"), 100f);
            float rs = GUILayout.HorizontalSlider(o.RoundSeconds, RoomRules.MinRoundSeconds, RoomRules.MaxRoundSeconds);
            if (Mathf.Abs(rs - o.RoundSeconds) > 0.5f) { o.RoundSeconds = (ushort)(Mathf.Round(rs / 30f) * 30f); changed = true; }
            GUILayout.EndHorizontal();

            bool rp = GUILayout.Toggle(o.RespawnOn, " 允许复活", _lbl);
            if (rp != o.RespawnOn) { o.RespawnOn = rp; changed = true; applyNow = true; }
            if (o.RespawnOn)
            {
                GUILayout.BeginHorizontal(); Row("复活次数 " + o.RespawnMax, 100f);
                int rm = Mathf.RoundToInt(GUILayout.HorizontalSlider(o.RespawnMax, 1, 9));
                if (rm != o.RespawnMax) { o.RespawnMax = (byte)rm; changed = true; }
                GUILayout.EndHorizontal();
            }
            else GUILayout.Label("不复活: 阵亡后可旁观队友 (第三人称跟随)", _small);

            bool ff = GUILayout.Toggle(o.FriendlyFire, " 友伤", _lbl);
            if (ff != o.FriendlyFire) { o.FriendlyFire = ff; changed = true; applyNow = true; }
            bool sl = GUILayout.Toggle(o.SenseLimit == 1, " 神识限制 (全员禁用神识)", _lbl);
            if (sl != (o.SenseLimit == 1)) { o.SenseLimit = (byte)(sl ? 1 : 0); changed = true; applyNow = true; }
            bool fs = GUILayout.Toggle(o.FriendlySpawn, " 同队出生在一起", _lbl);
            if (fs != o.FriendlySpawn) { o.FriendlySpawn = fs; changed = true; applyNow = true; }

            GUILayout.BeginHorizontal(); Row("战前倒计时 " + o.CountdownSeconds + " 秒", 130f);
            int cd = Mathf.RoundToInt(GUILayout.HorizontalSlider(o.CountdownSeconds, 1, 10));
            if (cd != o.CountdownSeconds) { o.CountdownSeconds = (byte)cd; changed = true; }
            GUILayout.EndHorizontal();

            if (changed) _optDirty = true;
            GUI.enabled = true;
            if (_optDirty && host && lobby && Event.current.type == EventType.MouseUp) applyNow = true;      // 滑条/房间名: 松开鼠标即生效
            if (applyNow && host && lobby)
            {
                RoomCmd ac = new RoomCmd(); ac.Kind = RoomCmdKind.SetOptions; ac.HasOptions = true; ac.Options.CopyFrom(_opt);
                _s.SendRoomCmd(ac); _optDirty = false; _seenVersion = 0xFFFF;
            }
            if (host && lobby)
            {
                GUILayout.BeginHorizontal();
                GUI.enabled = _optDirty;
                if (GUILayout.Button("应用房间设置", _btn))
                {
                    RoomCmd c = new RoomCmd(); c.Kind = RoomCmdKind.SetOptions; c.HasOptions = true; c.Options.CopyFrom(_opt);
                    _s.SendRoomCmd(c);
                    _optDirty = false; _seenVersion = 0xFFFF;
                }
                if (GUILayout.Button("还原", _btn)) { _opt = st.Options.Clone(); _optDirty = false; }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            else if (!host) GUILayout.Label("只有房主可以修改房间设置", _small);

            // warnings
            if (st.Options.Map == 0)
                GUILayout.Label("云海为全程空战地图: 凡人无法腾空, 请谨慎选择。", _small);
        }

        // ---- tab 1: loadout editor ----
        private void TabLoadout(RoomState st)
        {
            int seat = _sel;
            if (seat < 0 || seat >= RoomState.SeatCount || st.Seats[seat].IsEmpty)
            {
                GUILayout.Label("请先在左侧入座, 或点击座位头像选择要编辑的座位。", _small);
                return;
            }
            SeatInfo s = st.Seats[seat];
            bool lobby = st.Phase == ArenaPhase.Lobby;
            bool canEdit = lobby && (_s.IsHost || (s.IsHuman && s.ClientId == _s.LocalClientId));
            int team = RoomState.TeamOf(seat);
            string who = s.IsAi ? s.Cfg.AiName : s.Nick;
            GUILayout.Label("正在编辑: " + Catalog.TeamLabel(st.Options, team) + "第" + (RoomState.IndexOf(seat) + 1) + "席 · " + who + (canEdit ? "" : " (只读)"), _lbl);
            GUILayout.Label("注意: 开局时按本方门派「" + Catalog.SectName(st.Options.SectOf(team)) + "」统一套用门派法宝、功法与配色, 这里只有境界(未统一修为时)生效。", _small);
            GUI.enabled = canEdit;
            Loadout l = _cfg.Loadout;
            bool changed = false, realmApply = false;
            bool presetClicked = false;

            // role presets
            GUILayout.Label("角色预设 (快速填充)", _small);
            GUILayout.BeginHorizontal();
            byte side = (byte)(Catalog.SectEvil(st.Options.SectOf(team)) ? TeamId.Xie : TeamId.Zheng);     // 预设表按本方门派正邪取
            for (int p = 0; p < LoadoutTable.PresetCount; p++)
            {
                if (GUILayout.Button(LoadoutTable.PresetName(side, p), _btn))
                {
                    int realm = st.Options.UniformRealm ? st.Options.UniRealm : l.Realm;
                    int stage = st.Options.UniformRealm ? st.Options.UniStage : l.Stage;
                    l.CopyFrom(LoadoutTable.Get(side, p, realm, stage));
                    _cfg.Preset = (byte)p; changed = true; presetClicked = true;
                }
            }
            if (GUILayout.Button("自定义", _btn)) { _cfg.Preset = SeatConfig.PresetCustom; changed = true; presetClicked = true; }
            GUILayout.EndHorizontal();
            if (_cfg.Preset < LoadoutTable.PresetCount) GUILayout.Label(LoadoutTable.PresetDesc((byte)team, _cfg.Preset), _small);

            // realm
            if (st.Options.UniformRealm)
                GUILayout.Label("修为: " + Catalog.RealmLabel(st.Options.UniRealm, st.Options.UniStage) + " (房主已设为统一修为)", _lbl);
            else
            {
                GUILayout.Label("修为", _lbl);
                int r = GUILayout.Toolbar(l.Realm, Catalog.RealmNames, _btn);
                if (r != l.Realm) { l.Realm = (byte)r; LoadoutRules.StripGated(l); changed = true; realmApply = true; }
                GUI.enabled = canEdit && l.Realm > 0;
                int sg = GUILayout.Toolbar(l.Stage, Catalog.StageNames, _btn);
                if (sg != l.Stage) { l.Stage = (byte)sg; changed = true; realmApply = true; }
                GUI.enabled = canEdit;
            }
            int effRealm = st.Options.UniformRealm ? st.Options.UniRealm : l.Realm;

            // attack
            GUILayout.Label("攻击法宝位 (飞剑/控水珠合计 ≤ " + Catalog.SlotSword + ")", _small);
            GUILayout.BeginHorizontal();
            changed |= Counter("飞剑", l.Swords, 0, effRealm, out l.Swords);
            changed |= Counter("控水珠", l.Orbs, 1, effRealm, out l.Orbs);
            GUILayout.EndHorizontal();
            // defense
            GUILayout.Label("防御法宝位 (≤ " + Catalog.SlotDefense + ")", _small);
            GUILayout.BeginHorizontal();
            changed |= ToggleItem("guard", ref l.Guard, effRealm);
            changed |= ToggleItem("jade", ref l.Jade, effRealm);
            changed |= ToggleItem("qi", ref l.Qi, effRealm);
            GUILayout.EndHorizontal();
            GUILayout.Label("功能位 (≤ " + Catalog.SlotFunc + ") / 神通位 (≤ " + Catalog.SlotSpell + ")", _small);
            GUILayout.BeginHorizontal();
            changed |= ToggleItem("blink", ref l.Blink, effRealm);
            changed |= ToggleItem("wave", ref l.Wave, effRealm);
            changed |= ToggleItem("mist", ref l.Mist, effRealm);
            changed |= ToggleItem("pofog", ref l.Pofog, effRealm);
            changed |= ToggleItem("palm", ref l.Palm, effRealm);
            if (Catalog.SectEvil(st.Options.SectOf(team))) changed |= ToggleItem("blood", ref l.Blood, effRealm);      // 汲血: 邪修(雾都/风雨楼)专属
            GUILayout.EndHorizontal();

            // gongfa
            GUILayout.Label("功法栏 (≤ " + Catalog.SlotGongfa + " 项, 层数 1-" + Catalog.GongfaMaxLv + ")", _small);
            for (int g = 0; g < Catalog.GongfaIds.Length; g++)
            {
                int lv = l.GongfaLevel(g);
                bool gated = Catalog.GongfaMinRealm[g] > effRealm;
                GUILayout.BeginHorizontal();
                GUILayout.Label(Catalog.GongfaNames[g] + (gated ? " (需" + Catalog.RealmNames[Catalog.GongfaMinRealm[g]] + ")" : ""), _lbl, GUILayout.Width(150f));
                GUI.enabled = canEdit && !gated;
                int nlv = GUILayout.Toolbar(lv, new string[] { "未学", "1", "2", "3" }, _btn);
                GUI.enabled = canEdit;
                GUILayout.EndHorizontal();
                if (nlv != lv)
                {
                    for (int k = l.Gongfa.Count - 1; k >= 0; k--) if (l.Gongfa[k].Id == g) l.Gongfa.RemoveAt(k);
                    if (nlv > 0) l.Gongfa.Add(new GongfaLv(g, nlv));
                    changed = true;
                }
            }
            if (changed) { _cfgDirty = true; if (!presetClicked) _cfg.Preset = SeatConfig.PresetCustom; }
            if (realmApply && canEdit)
            {
                // 改境界/小境界: 校验通过就直接发给房主生效(不必再点「应用到座位」)
                Loadout rc = _cfg.Loadout.Clone(); List<string> e0 = new List<string>(), w0 = new List<string>();
                if (LoadoutRules.Validate(rc, e0, w0))
                {
                    RoomCmd c0 = new RoomCmd(); c0.Kind = RoomCmdKind.SetSeatConfig; c0.Seat = (byte)seat; c0.HasCfg = true; c0.Cfg.CopyFrom(_cfg);
                    _s.SendRoomCmd(c0); _cfgDirty = false; _cfgSeat = -2;
                }
            }

            // validation (against the EFFECTIVE realm)
            Loadout chk = l.Clone();
            if (st.Options.UniformRealm) { chk.Realm = st.Options.UniRealm; chk.Stage = st.Options.UniStage; }
            List<string> errs = new List<string>(), warns = new List<string>();
            bool ok = LoadoutRules.Validate(chk, errs, warns);
            GUILayout.Space(4f);
            for (int i = 0; i < errs.Count; i++) { GUI.color = new Color(1f, 0.45f, 0.4f); GUILayout.Label("✗ " + errs[i], _small); }
            for (int i = 0; i < warns.Count; i++) { GUI.color = new Color(1f, 0.9f, 0.4f); GUILayout.Label("! " + warns[i], _small); }
            GUI.color = Color.white;

            // stat card
            StatPreview sp = StatPreview.Compute(chk);
            GUILayout.Label("— 属性预览 · " + sp.Label + " —", _lbl);
            GUILayout.Label("气血 " + sp.Hp.ToString("0") + "   法力 " + sp.Ling.ToString("0") + "   护体真气 " + sp.Qi.ToString("0.0")
                + "\n遁速 ×" + sp.Spd.ToString("0.00") + "   飞剑威力 ×" + sp.SwordK.ToString("0.00") + "   聚云 ×" + sp.MistK.ToString("0.00")
                + "   " + (sp.CanFly ? "可腾空" : "不能腾空"), _small);

            // apply
            GUILayout.BeginHorizontal();
            GUI.enabled = canEdit && _cfgDirty && ok;
            if (GUILayout.Button("应用到座位", _btn))
            {
                RoomCmd c = new RoomCmd(); c.Kind = RoomCmdKind.SetSeatConfig; c.Seat = (byte)seat; c.HasCfg = true; c.Cfg.CopyFrom(_cfg);
                _s.SendRoomCmd(c);
                _cfgDirty = false; _cfgSeat = -2;
            }
            GUI.enabled = canEdit && _cfgDirty;
            if (GUILayout.Button("放弃修改", _btn)) { _cfgDirty = false; _cfgSeat = -2; }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            // save / load
            GUILayout.Space(6f);
            GUILayout.Label("— 保存 / 载入 (本机) —", _small);
            if (_lib == null) _lib = LoadoutStore.Load();
            GUILayout.BeginHorizontal();
            _saveName = GUILayout.TextField(_saveName ?? "", 16, _field);
            if (GUILayout.Button("保存当前", _btn, GUILayout.Width(90f)))
            {
                if (!string.IsNullOrEmpty(_saveName))
                {
                    _lib.Upsert(LoadoutDto.From(_saveName, _cfg));
                    if (!LoadoutStore.Save(_lib)) SetNotice("无法写入 " + LoadoutStore.FilePath);
                    else SetNotice("已保存: " + _saveName);
                }
            }
            GUILayout.EndHorizontal();
            for (int i = 0; i < _lib.items.Count; i++)
            {
                LoadoutDto d = _lib.items[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label(d.name + "  (" + Catalog.RealmLabel(d.realm, d.stage) + ")", _small);
                GUI.enabled = canEdit;
                if (GUILayout.Button("载入", _btn, GUILayout.Width(56f)))
                {
                    SeatConfig loaded = d.ToConfig();
                    _cfg.Loadout.CopyFrom(loaded.Loadout);
                    _cfg.Preset = SeatConfig.PresetCustom;
                    if (s.IsAi) { _cfg.AiSkill = loaded.AiSkill; _cfg.AiSense = loaded.AiSense; }
                    if (st.Options.UniformRealm) { _cfg.Loadout.Realm = st.Options.UniRealm; _cfg.Loadout.Stage = st.Options.UniStage; LoadoutRules.StripGated(_cfg.Loadout); }
                    _cfgDirty = true;
                }
                GUI.enabled = true;
                if (GUILayout.Button("删除", _btn, GUILayout.Width(56f))) { _lib.Remove(d.name); LoadoutStore.Save(_lib); GUILayout.EndHorizontal(); break; }
                GUILayout.EndHorizontal();
            }
            GUI.enabled = true;
        }

        private bool Counter(string name, byte value, int itemIndex, int realm, out byte result)
        {
            ItemDef def = Catalog.Item(itemIndex == 0 ? "sword" : "orb");
            bool gated = def.MinRealm > realm;
            result = value;
            bool changed = false;
            GUILayout.Label(name + (gated ? "(需" + Catalog.RealmNames[def.MinRealm] + ")" : "") + " " + value, _lbl, GUILayout.Width(130f));
            bool en = GUI.enabled;
            GUI.enabled = en && value > 0;
            if (GUILayout.Button("-", _btn, GUILayout.Width(28f))) { result = (byte)(value - 1); changed = true; }
            GUI.enabled = en && !gated && value < 3;
            if (GUILayout.Button("+", _btn, GUILayout.Width(28f))) { result = (byte)(value + 1); changed = true; }
            GUI.enabled = en;
            return changed;
        }

        private bool ToggleItem(string key, ref bool value, int realm)
        {
            ItemDef def = Catalog.Item(key);
            bool gated = def.MinRealm > realm;
            bool en = GUI.enabled;
            GUI.enabled = en && (!gated || value);
            bool nv = GUILayout.Toggle(value, " " + def.Name + (gated ? "(需" + Catalog.RealmNames[def.MinRealm] + ")" : ""), _small);
            GUI.enabled = en;
            if (nv != value) { value = nv; return true; }
            return false;
        }

        // ---- tab 2: AI management ----
        private void TabAi(RoomState st)
        {
            bool host = _s.IsHost;
            bool lobby = st.Phase == ArenaPhase.Lobby;
            if (!host) { GUILayout.Label("只有房主可以管理 AI。", _small); return; }
            GUILayout.BeginHorizontal();
            for (int team = 0; team < 2; team++)
            {
                int open = FirstOpenSeat(st, team);
                GUI.enabled = lobby && open >= 0;
                if (GUILayout.Button("+ " + Catalog.TeamLabel(st.Options, team) + " AI", _btn)) Send(RoomCmdKind.AddAi, open, 0);
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Label("AI 战斗水平对应 Core 的 ai.skill (0.1-1.0)。空座位在开局时按「AI 补位」默认水平自动补齐。", _small);

            bool any = false;
            for (int seat = 0; seat < RoomState.SeatCount; seat++)
            {
                SeatInfo s = st.Seats[seat];
                if (!s.IsAi) continue;
                any = true;
                GUILayout.Space(4f);
                GUILayout.Label(Catalog.TeamLabel(st.Options, RoomState.TeamOf(seat)) + "第" + (RoomState.IndexOf(seat) + 1) + "席 · " + s.Cfg.AiName
                    + (s.AutoFill ? " (补位)" : ""), _lbl);
                SeatConfig c = s.Cfg.Clone();
                bool changed = false;

                GUILayout.BeginHorizontal();
                GUILayout.Label("名字", _small, GUILayout.Width(40f));
                string nn = GUILayout.TextField(c.AiName ?? "", 12, _field);
                if (nn != c.AiName) { c.AiName = nn; changed = true; }
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("水平 " + AiTier.Label(c.AiSkill), _small, GUILayout.Width(120f));
                float sv = GUILayout.HorizontalSlider(c.AiSkill, 10f, 100f);
                if (Mathf.Abs(sv - c.AiSkill) > 0.5f) { c.AiSkill = AiTier.Clamp(Mathf.RoundToInt(sv / 5f) * 5); changed = true; }
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                for (int t = 0; t < AiTier.Values.Length; t++)
                    if (GUILayout.Button(AiTier.Names[t] + " " + (AiTier.Values[t] / 100f).ToString("0.##"), _btn)) { c.AiSkill = AiTier.Values[t]; changed = true; }
                GUILayout.EndHorizontal();

                bool sense = GUILayout.Toggle(c.AiSense, " AI 神识", _small);
                if (sense != c.AiSense) { c.AiSense = sense; changed = true; }

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("编辑法宝/修为", _btn)) { _sel = seat; _cfgSeat = -2; _cfgDirty = false; _tab = 1; }
                GUI.enabled = lobby;
                if (GUILayout.Button("移除", _btn)) Send(RoomCmdKind.RemoveAi, seat, 0);
                GUI.enabled = true;
                GUILayout.EndHorizontal();

                if (changed && lobby)
                {
                    RoomCmd cmd = new RoomCmd(); cmd.Kind = RoomCmdKind.SetSeatConfig; cmd.Seat = (byte)seat; cmd.HasCfg = true; cmd.Cfg.CopyFrom(c);
                    _s.SendRoomCmd(cmd);
                }
            }
            if (!any) GUILayout.Label("当前没有手动添加的 AI。", _small);
        }

        // ------------------------------------------------------------------ bottom: chat + start
        private void DrawBottom(Rect r, RoomState st)
        {
            float startW = 220f;
            Rect chatR = new Rect(r.x, r.y, r.width - startW - 8f, r.height);
            GUI.Box(chatR, GUIContent.none, _box);
            Rect logR = new Rect(chatR.x + 6f, chatR.y + 6f, chatR.width - 12f, chatR.height - 44f);
            float lineH = 20f;
            Rect content = new Rect(0f, 0f, logR.width - 20f, Mathf.Max(logR.height, _chat.Count * lineH));
            _chatScroll = GUI.BeginScrollView(logR, _chatScroll, content);
            for (int i = 0; i < _chat.Count; i++) GUI.Label(new Rect(0f, i * lineH, content.width, lineH), _chat[i], _small);
            GUI.EndScrollView();

            Event e = Event.current;
            bool enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && GUI.GetNameOfFocusedControl() == "qychat";
            GUI.SetNextControlName("qychat");
            _chatInput = GUI.TextField(new Rect(chatR.x + 6f, chatR.yMax - 34f, chatR.width - 90f, 28f), _chatInput ?? "", ChatMsg.MaxChars, _field);
            bool send = GUI.Button(new Rect(chatR.xMax - 78f, chatR.yMax - 34f, 72f, 28f), "发送", _btn);
            if (enter) e.Use();
            if ((send || enter) && !string.IsNullOrEmpty(_chatInput))
            {
                _s.SendChat(_chatInput);
                _chatInput = "";
            }

            // start / ready area
            Rect sr = new Rect(r.xMax - startW, r.y, startW, r.height);
            GUI.Box(sr, GUIContent.none, _box);
            bool host = _s.IsHost;
            bool lobby = st.Phase == ArenaPhase.Lobby;
            if (host)
            {
                string why = lobby ? _s.Room.WhyCannotStart() : null;
                GUI.enabled = lobby && why == null;
                if (GUI.Button(new Rect(sr.x + 12f, sr.y + 14f, sr.width - 24f, 54f), "开始", _btn)) Send(RoomCmdKind.StartCountdown, 0, 0);
                GUI.enabled = true;
                if (lobby && why != null)
                {
                    GUI.color = new Color(1f, 0.8f, 0.5f);
                    GUI.Label(new Rect(sr.x + 12f, sr.y + 74f, sr.width - 24f, sr.height - 80f), why, _small);
                    GUI.color = Color.white;
                }
                else GUI.Label(new Rect(sr.x + 12f, sr.y + 74f, sr.width - 24f, sr.height - 80f),
                    "所有玩家已准备, 点击开始进入 " + st.Options.CountdownSeconds + " 秒倒计时。", _small);
            }
            else
            {
                int me = st.FindSeat(_s.LocalClientId);
                bool ready = me >= 0 && st.Seats[me].Ready;
                GUI.enabled = me >= 0 && lobby;
                if (GUI.Button(new Rect(sr.x + 12f, sr.y + 14f, sr.width - 24f, 54f), ready ? "取消准备" : "准备", _btn)) Send(RoomCmdKind.SetReady, 0, ready ? 0 : 1);
                GUI.enabled = true;
                GUI.Label(new Rect(sr.x + 12f, sr.y + 74f, sr.width - 24f, sr.height - 80f),
                    me < 0 ? "你还没有座位, 点击空位入座。" : "修改法宝/功法后需要重新点「准备」。", _small);
            }
        }

        // ------------------------------------------------------------------ results
        private void DrawResults(Rect r, RoomState st)
        {
            MatchResultMsg res = _d.LastResult;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;      // 结算界面必须有鼠标, 否则点不了「离开」
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Box(r, GUIContent.none, _box);
            string head = res.Winner == MatchResultMsg.Draw ? "平局" : Catalog.TeamLabel(st.Options, res.Winner) + "获胜";
            string why = res.Reason == MatchResultMsg.ReasonElimination ? "全歼对手" : (res.Reason == MatchResultMsg.ReasonTimeUp ? "时间到, 按总气血比例判定" : "对局中断");
            GUI.color = res.Winner == MatchResultMsg.Draw ? Color.white : TeamColor(res.Winner);
            GUI.Label(new Rect(r.x + 20f, r.y + 10f, r.width - 40f, 40f), head, _title);
            GUI.color = Color.white;
            GUI.Label(new Rect(r.x + 20f, r.y + 50f, r.width - 40f, 24f),
                why + " · 用时 " + ((int)res.Duration / 60) + ":" + ((int)res.Duration % 60).ToString("00")
                + " · 剩余气血 " + Catalog.TeamLabel(st.Options, 0) + " " + (res.HpFracZheng * 100f).ToString("0") + "% / " + Catalog.TeamLabel(st.Options, 1) + " " + (res.HpFracXie * 100f).ToString("0") + "%", _small);

            float y = r.y + 84f;
            string[] cols = { "队伍", "玩家", "击杀", "死亡", "伤害", "精防", "延迟", "气血" };
            float[] w = { 70f, 200f, 60f, 60f, 100f, 60f, 70f, 70f };
            float x = r.x + 20f;
            for (int i = 0; i < cols.Length; i++) { GUI.Label(new Rect(x, y, w[i], 22f), cols[i], _small); x += w[i]; }
            y += 24f;
            for (int i = 0; i < res.Rows.Count; i++)
            {
                ResultRow row = res.Rows[i];
                x = r.x + 20f;
                GUI.color = TeamColor(row.Team);
                string[] cells = { Catalog.TeamLabel(st.Options, row.Team),(row.IsAi ? "[AI] " : "") + row.Nick, row.Kills + "", row.Deaths + "", row.Damage.ToString("0"),
                    row.PerfectDefs + "", row.IsAi ? "-" : row.RttMs + "ms", (row.HpFrac * 100f).ToString("0") + "%" };
                for (int k = 0; k < cells.Length; k++) { GUI.Label(new Rect(x, y, w[k], 22f), cells[k], _small); x += w[k]; }
                GUI.color = Color.white;
                y += 24f;
            }

            float by = r.yMax - 52f;
            if (_s.IsHost)
            {
                if (GUI.Button(new Rect(r.x + 20f, by, 150f, 34f), "再来一局", _btn)) _d.HostRematch();
                if (GUI.Button(new Rect(r.x + 180f, by, 150f, 34f), "回到房间", _btn)) _d.HostBackToRoom();
            }
            else GUI.Label(new Rect(r.x + 20f, by + 4f, 400f, 26f), "等待房主选择「再来一局」或「回到房间」...", _small);
            if (GUI.Button(new Rect(r.xMax - 140f, by, 120f, 34f), "离开", _btn)) _d.LeaveSession();
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape) { Event.current.Use(); _d.LeaveSession(); }
        }
    }
}
