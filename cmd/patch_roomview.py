import io
def rd(p): return io.open(p, encoding='utf8').read()
def wr(p, s): io.open(p, 'w', encoding='utf8', newline='').write(s)
p = 'C:/QingyunUnity/UnityProject/Assets/_Qingyun/Net/RoomView.cs'; s = rd(p)

a = s.index('        private void DrawTeams(Rect r, RoomState st)'); b = s.index('        private void DrawSeat(Rect c, RoomState st, int seat)')
new = '''        private readonly Vector2[] _teamScroll = new Vector2[2];
        private void DrawTeams(Rect r, RoomState st)
        {
            float colW = (r.width - 8f) * 0.5f;
            const float cardH = 118f, gap = 4f;
            for (int team = 0; team < 2; team++)
            {
                Rect col = new Rect(r.x + team * (colW + 8f), r.y, colW, r.height);
                GUI.color = TeamColor(team);
                int total = st.Count(team, SeatKind.Human) + st.Count(team, SeatKind.Ai);
                GUI.Label(new Rect(col.x + 4f, col.y, col.width, 24f), TeamId.Name((byte)team) + " · " + TeamId.Sect((byte)team) + "  (" + total + " 人, 不限人数)", _lbl);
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

'''
s = s[:a] + new + s[b:]
s = s.replace('for (int i = 0; i < 3; i++)\n            {\n                int id = RoomState.SeatId(team, i);', 'for (int i = 0; i < RoomState.SeatsPerTeam; i++)\n            {\n                int id = RoomState.SeatId(team, i);')
s = s.replace('"云海正邪 3v3 · " + st.Options.Name', '"云海正邪 · " + st.Options.Name')

old = '''                int ur = GUILayout.Toolbar(o.UniRealm, Catalog.RealmNames, _btn);
                if (ur != o.UniRealm) { o.UniRealm = (byte)ur; changed = true; }
                int us = GUILayout.Toolbar(o.UniStage, Catalog.StageNames, _btn);
                if (us != o.UniStage) { o.UniStage = (byte)us; changed = true; }'''
assert old in s
s = s.replace(old, '''                int ur = GUILayout.Toolbar(o.UniRealm, Catalog.RealmNames, _btn);
                if (ur != o.UniRealm) { o.UniRealm = (byte)ur; changed = true; applyNow = true; }
                int us = GUILayout.Toolbar(o.UniStage, Catalog.StageNames, _btn);
                if (us != o.UniStage) { o.UniStage = (byte)us; changed = true; applyNow = true; }''')
old = '''            RoomOptions o = _opt;
            bool changed = false;
'''
assert old in s
s = s.replace(old, '''            RoomOptions o = _opt;
            bool changed = false, applyNow = false;      // applyNow: 修为/境界一改立即生效, 不必再点「应用房间设置」
''', 1)
old = '''            if (uni != o.UniformRealm) { o.UniformRealm = uni; changed = true; }'''
assert old in s
s = s.replace(old, '''            if (uni != o.UniformRealm) { o.UniformRealm = uni; changed = true; applyNow = true; }''')
old = '''            if (changed) _optDirty = true;
            GUI.enabled = true;
            if (host && lobby)'''
assert old in s
s = s.replace(old, '''            if (changed) _optDirty = true;
            GUI.enabled = true;
            if (applyNow && host && lobby)
            {
                RoomCmd ac = new RoomCmd(); ac.Kind = RoomCmdKind.SetOptions; ac.HasOptions = true; ac.Options.CopyFrom(_opt);
                _s.SendRoomCmd(ac); _optDirty = false; _seenVersion = 0xFFFF;
            }
            if (host && lobby)''')

old = '''                int r = GUILayout.Toolbar(l.Realm, Catalog.RealmNames, _btn);
                if (r != l.Realm) { l.Realm = (byte)r; LoadoutRules.StripGated(l); changed = true; }
                GUI.enabled = canEdit && l.Realm > 0;
                int sg = GUILayout.Toolbar(l.Stage, Catalog.StageNames, _btn);
                if (sg != l.Stage) { l.Stage = (byte)sg; changed = true; }'''
assert old in s
s = s.replace(old, '''                int r = GUILayout.Toolbar(l.Realm, Catalog.RealmNames, _btn);
                if (r != l.Realm) { l.Realm = (byte)r; LoadoutRules.StripGated(l); changed = true; realmApply = true; }
                GUI.enabled = canEdit && l.Realm > 0;
                int sg = GUILayout.Toolbar(l.Stage, Catalog.StageNames, _btn);
                if (sg != l.Stage) { l.Stage = (byte)sg; changed = true; realmApply = true; }''')
old = '''            bool changed = false;
            bool presetClicked = false;
'''
assert old in s
s = s.replace(old, '''            bool changed = false, realmApply = false;
            bool presetClicked = false;
''', 1)
old = '''            if (changed) { _cfgDirty = true; if (!presetClicked) _cfg.Preset = SeatConfig.PresetCustom; }
'''
assert old in s
s = s.replace(old, old + '''            if (realmApply && canEdit)
            {
                // 改境界/小境界: 校验通过就直接发给房主生效(不必再点「应用到座位」)
                Loadout rc = _cfg.Loadout.Clone(); List<string> e0 = new List<string>(), w0 = new List<string>();
                if (LoadoutRules.Validate(rc, e0, w0))
                {
                    RoomCmd c0 = new RoomCmd(); c0.Kind = RoomCmdKind.SetSeatConfig; c0.Seat = (byte)seat; c0.HasCfg = true; c0.Cfg.CopyFrom(_cfg);
                    _s.SendRoomCmd(c0); _cfgDirty = false; _cfgSeat = -2;
                }
            }
''')
old = '''            MatchResultMsg res = _d.LastResult;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);'''
assert old in s
s = s.replace(old, '''            MatchResultMsg res = _d.LastResult;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;      // 结算界面必须有鼠标, 否则点不了「离开」
            GUI.color = new Color(0f, 0f, 0f, 0.6f);''')
old = '''            if (GUI.Button(new Rect(r.xMax - 140f, by, 120f, 34f), "离开", _btn)) _d.LeaveSession();
        }'''
assert old in s
s = s.replace(old, '''            if (GUI.Button(new Rect(r.xMax - 140f, by, 120f, 34f), "离开", _btn)) _d.LeaveSession();
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape) { Event.current.Use(); _d.LeaveSession(); }
        }''')
wr(p, s)
print('ok')
