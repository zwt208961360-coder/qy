import io
def rd(p): return io.open(p, encoding='utf8').read()
def wr(p, s): io.open(p, 'w', encoding='utf8', newline='').write(s)
A = 'C:/QingyunUnity/UnityProject/Assets/_Qingyun/'

# ---- 观战: 己方全灭后改看敌方存活者; 候选列表每次都更新
p = A + 'Net/NetGameDirector.cs'; s = rd(p)
old = '''                if (a.Team == me.Team && a.Alive && a.ActorId != me.ActorId) allies.Add(a.ActorId);
            }
            ApplySpectate(!me.Alive, allies);'''
assert old in s
s = s.replace(old, '''                if (a.Team == me.Team && a.Alive && a.ActorId != me.ActorId) allies.Add(a.ActorId);
            }
            if (allies.Count == 0)      // 己方全部阵亡: 改为观战敌方存活者
                for (int i = 0; i < _status.Actors.Count; i++) { TeamActorStatus a = _status.Actors[i]; if (a.Team != me.Team && a.Alive) allies.Add(a.ActorId); }
            ApplySpectate(!me.Alive, allies);''')
old = '''                if (a.Team == me.Team && (a.Flags & ActorFlags.Dead) == 0 && a.Id != me.Id) allies.Add(a.Id);
            }
            ApplySpectate((me.Flags & ActorFlags.Dead) != 0, allies);'''
assert old in s
s = s.replace(old, '''                if (a.Team == me.Team && (a.Flags & ActorFlags.Dead) == 0 && a.Id != me.Id) allies.Add(a.Id);
            }
            if (allies.Count == 0)
                for (int i = 0; i < m.Actors.Count; i++) { ActorState a = m.Actors[i]; if (a.Team != me.Team && (a.Flags & ActorFlags.Dead) == 0) allies.Add(a.Id); }
            ApplySpectate((me.Flags & ActorFlags.Dead) != 0, allies);''')
old = '''            _spectating = true;
            if (livingAllies.Count == 0) { if (_specTarget != -1) { _specTarget = -1; tb.ClientSpectate(-1); } return; }
            if (!livingAllies.Contains(_specTarget)) { _specTarget = livingAllies[0]; tb.ClientSpectate(_specTarget); }
            _specAllies.Clear(); _specAllies.AddRange(livingAllies);'''
assert old in s
s = s.replace(old, '''            _spectating = true;
            _specAllies.Clear(); _specAllies.AddRange(livingAllies);
            if (livingAllies.Count == 0) { if (_specTarget != -1) { _specTarget = -1; tb.ClientSpectate(-1); } return; }
            if (!livingAllies.Contains(_specTarget)) { _specTarget = livingAllies[0]; tb.ClientSpectate(_specTarget); }''')
wr(p, s)

# ---- Control: 联机阶段 Esc 直接开菜单
p = A + 'Game/Control.cs'; s = rd(p)
old = 'if (Pressed(Key.Escape)) { if (CursorLocked) SetCursor(false); else if (OnEscape != null) OnEscape(); }'
assert old in s
s = s.replace(old, 'if (Pressed(Key.Escape)) { if (CursorLocked && !EscapeOpensMenu) SetCursor(false); else if (OnEscape != null) OnEscape(); }')
s = s.replace('public bool WantLock; public bool NoSense;', 'public bool WantLock; public bool NoSense; public bool EscapeOpensMenu;      // 联机对局中 Esc 直接打开「离开对局」菜单')
wr(p, s)

# ---- GameApp: Esc 菜单 + 观战切换键 + 退出
p = A + 'Game/GameApp.cs'; s = rd(p)
old = 'Ctl.OnEscape = () => { if (_cultivationOpen)'
assert old in s
s = s.replace(old, 'Ctl.OnEscape = () => { if (Phase == Phase.Net) { ToggleNetMenu(); return; } if (_cultivationOpen)')
wr(p, s)

p = A + 'Game/GameApp.Net.cs'; s = rd(p)
a = s.index('        void NetUpdate(float dt)')
new = '''        bool _netMenu;
        void ToggleNetMenu()
        {
            _netMenu = !_netMenu; Ctl.InputBlocked = _netMenu; Ctl.SetCursor(!_netMenu);
        }

        void NetUpdate(float dt)
        {
            if (Sim.Mode != GameMode.Fight) Sim.Mode = GameMode.Fight;
            Ctl.EscapeOpensMenu = Phase == Phase.Net;
            if (_bridge != null && _bridge.IsTeam) Hud.TopText = "剩余 " + Mathf.CeilToInt(_bridge.TimeLeft) + " 秒";
            else Hud.TopText = "";
            // 阵亡观战: Tab/→/D 下一个, ←/A 上一个, 左键下一个
            var P = Local; var kb = UnityEngine.InputSystem.Keyboard.current; var ms = UnityEngine.InputSystem.Mouse.current;
            if (P != null && P.Dead && kb != null && !_netMenu)
            {
                var rt = NetBootstrap.Runtime; var dir = rt != null ? rt.Director : null;
                if (dir != null)
                {
                    if (kb[UnityEngine.InputSystem.Key.Tab].wasPressedThisFrame || kb[UnityEngine.InputSystem.Key.RightArrow].wasPressedThisFrame || kb[UnityEngine.InputSystem.Key.D].wasPressedThisFrame || (ms != null && ms.leftButton.wasPressedThisFrame)) dir.SpectateNext(1);
                    else if (kb[UnityEngine.InputSystem.Key.LeftArrow].wasPressedThisFrame || kb[UnityEngine.InputSystem.Key.A].wasPressedThisFrame) dir.SpectateNext(-1);
                }
            }
        }

        void DrawNetHud()
        {
            var P = Local; if (P == null) return;
            if (P.Dead)
            {
                Hud.Text(new Rect(0, Screen.height * .12f, Screen.width, 40), SpectateActor != null ? "已阵亡 · 观战 " + SpectateActor.Name : "已阵亡 · 无可观战对象", Hud.Title, new Color(1f, .5f, .4f), TextAnchor.MiddleCenter);
                Hud.Text(new Rect(0, Screen.height * .12f + 38, Screen.width, 26), "Tab / 左键 / → 下一个   ← 上一个   Esc 菜单", Hud.Small, new Color(.85f, .9f, .95f), TextAnchor.MiddleCenter);
            }
            if (_netMenu)
            {
                float w = 320, h = 190, x = (Screen.width - w) * .5f, y = (Screen.height - h) * .5f;
                GUI.Box(new Rect(x, y, w, h), "");
                Hud.Text(new Rect(x, y + 12, w, 30), "对局菜单", Hud.Title, new Color(1f, .93f, .75f), TextAnchor.MiddleCenter);
                if (Button(new Rect(x + 40, y + 60, w - 80, 40), "继续")) ToggleNetMenu();
                if (Button(new Rect(x + 40, y + 112, w - 80, 40), "离开对局"))
                {
                    _netMenu = false; Ctl.InputBlocked = false;
                    var rt = NetBootstrap.Runtime; if (rt != null && rt.Director != null) rt.Director.LeaveSession(); else ToTitle();
                }
            }
        }
    }
}
'''
s = s[:a] + new
wr(p, s)
print('ok')
