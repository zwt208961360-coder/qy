using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 玩家控制器: 新 Input System -> Core PlayerInput + 按键事件, 键位同网页。
    /// 同时拥有镜头 yaw/pitch/第一人称等状态。
    /// </summary>
    public class PlayerControl
    {
        public float Yaw, Pitch = -.14f, Sens = .0045f;
        public bool FirstPerson;
        public bool CursorLocked;
        public bool Enabled = true;                 // 对白/菜单时关闭
        public bool InputBlocked;                   // IMGUI 面板占用(F2)
        public bool Typing;                         // 正在战斗指令框里打字(NpcCommandBehavior.cs): 屏蔽全部游戏按键, Esc/Enter 也不进暂停/开发面板
        public Action OnToggleGongfa, OnToggleCultivation, OnToggleDev, OnEscape, OnInteract; public Action<string> OnSpar;
        public Func<Actor> LocalActor;
        public Sim Sim;
        // 联机用: 本帧一次性动作的回调(客人把动作发给房主, 不直接调用 Sim)
        public Action<string> OnAct;                // 若非空: 动作交给它(联机客人), 不在本地 Sim 执行
        public bool WantLock; public bool NoSense; public bool EscapeOpensMenu;      // 联机对局中 Esc 直接打开「离开对局」菜单
        Vector2 _mouseDelta;

        static bool Pressed(Key k) { var kb = Keyboard.current; return kb != null && kb[k].wasPressedThisFrame; }
        static bool Released(Key k) { var kb = Keyboard.current; return kb != null && kb[k].wasReleasedThisFrame; }
        static bool Held(Key k) { var kb = Keyboard.current; return kb != null && kb[k].isPressed; }

        Actor _doP;      // Do 的目标(避免每帧闭包捕获 P)
        void Do(string act, Action<Sim, Actor> local) { if (OnAct != null) OnAct(act); else local(Sim, _doP); }

        public void SetCursor(bool locked)
        {
            CursorLocked = locked; Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !locked;
        }

        /// <summary>每渲染帧调用: 读输入、写 Input、触发按键事件。</summary>
        public void Poll(float dt, bool fighting, bool town)
        {
            var kb = Keyboard.current; var mouse = Mouse.current; var P = LocalActor != null ? LocalActor() : null;
            if (kb == null || mouse == null) return;
            if (Typing)
            {   // 打字中: 不读任何游戏键(WASD/技能/数字/Esc/F2 ...), 只把移动输入清零, 视角保持
                if (P != null) { var TI = P.Input; TI.Forward = TI.Back = TI.Left = TI.Right = TI.Up = TI.Down = TI.Dash = TI.QiChannel = false; TI.ArrowLeft = TI.ArrowRight = TI.ArrowUp = TI.ArrowDown = false; TI.CamYaw = Yaw; TI.CamPitch = Pitch; }
                return;
            }
            if (Pressed(Key.F2) && OnToggleDev != null) OnToggleDev();
            if (Pressed(Key.Escape)) { if (CursorLocked && !EscapeOpensMenu) SetCursor(false); else if (OnEscape != null) OnEscape(); }
            if (Pressed(Key.B) && OnToggleGongfa != null && !InputBlocked) OnToggleGongfa();
            if (Pressed(Key.I) && OnToggleCultivation != null && !InputBlocked) OnToggleCultivation();
            if (Pressed(Key.Digit9) && !InputBlocked && GameAudio.Instance != null) GameAudio.Instance.ToggleBgm();
            if (Pressed(Key.V) && !InputBlocked) FirstPerson = !FirstPerson;
            if (P == null || Sim == null) return;
            var I = P.Input; _doP = P;
            if (InputBlocked || !Enabled)
            {
                I.Forward = I.Back = I.Left = I.Right = I.Up = I.Down = I.Dash = I.QiChannel = false;
                if (fighting || town) { if (Pressed(Key.E) && OnInteract != null) OnInteract(); }
                return;
            }
            // 点击锁定鼠标
            if (!CursorLocked && (fighting || town) && mouse.leftButton.wasPressedThisFrame && !WantLock) { SetCursor(true); }
            // 鼠标视角
            Vector2 d = CursorLocked ? mouse.delta.ReadValue() : Vector2.zero;
            if (Mathf.Abs(d.x) > 300 || Mathf.Abs(d.y) > 300) d = Vector2.zero;
            if (d.sqrMagnitude > 0) I.CamMt = .35f;
            if (P.CtlW != null && fighting && OnAct == null) Sim.CtlMouse(P, d.x, -d.y, Sens);
            else { Yaw -= d.x * Sens; Pitch = Mathf.Clamp(Pitch + d.y * Sens, -1.15f, 1.2f); }
            if (!(P.CtlW != null) || OnAct != null)
            {
                if (Held(Key.LeftArrow)) Yaw += 2.6f * dt; if (Held(Key.RightArrow)) Yaw -= 2.6f * dt;
                if (Held(Key.UpArrow)) Pitch += 1.7f * dt; if (Held(Key.DownArrow)) Pitch -= 1.7f * dt;
                Pitch = Mathf.Clamp(Pitch, -1.15f, 1.2f);
            }
            I.CamYaw = Yaw; I.CamPitch = Pitch;
            // 移动键
            I.Forward = Held(Key.W); I.Back = Held(Key.S); I.Left = Held(Key.A); I.Right = Held(Key.D);
            I.Up = Held(Key.Space); I.Down = Held(Key.C); I.Dash = Held(Key.LeftShift) || Held(Key.RightShift);
            I.ArrowLeft = Held(Key.LeftArrow); I.ArrowRight = Held(Key.RightArrow); I.ArrowUp = Held(Key.UpArrow); I.ArrowDown = Held(Key.DownArrow);
            I.QiChannel = Held(Key.Digit3);
            if (Pressed(Key.H) && OnSpar != null) OnSpar("puppet"); if (Pressed(Key.Y) && OnSpar != null) OnSpar("zhaoling");
            if (town)
            {
                if (Pressed(Key.E) || Pressed(Key.Enter)) { if (OnInteract != null) OnInteract(); }
                if (Pressed(Key.F)) Sim.KeyFly(P);
                if (Pressed(Key.Space) && !Held(Key.F)) Sim.KeyJump(P);
                return;
            }
            if (!fighting) return;
            bool ctl = P.CtlW != null;
            if (Pressed(Key.G) && !NoSense) Do("sense", (s, a) => s.ToggleSense(a));
            if (Pressed(Key.Space) && !ctl) Do("jump", (s, a) => s.KeyJump(a));
            if (Pressed(Key.F) && !ctl) Do("fly", (s, a) => s.KeyFly(a));
            if (Pressed(Key.E) && !ctl) { if (P.Loadout.Piaoyao) Do("piao", (s, a) => s.KeyPiaoyao(a)); else Do("blink", (s, a) => s.KeyBlink(a)); }      // 风雨楼: 飘摇替代乾坤梭
            if (P.Loadout.Youming)      // 风雨楼: 幽冥刺(按住蓄力, 悬浮后再按一次发射)
            {
                if (Pressed(Key.R) && !ctl) Do("you+", (s, a) => s.YoumingPress(a));
                if (Released(Key.R)) Do("you-", (s, a) => s.YoumingRelease(a));
            }
            else
            {
                if (Pressed(Key.R) && !ctl) Do("wave+", (s, a) => s.BeginSkillCharge(a, false));
                if (Released(Key.R)) Do("wave-", (s, a) => s.ReleaseSkillCharge(a, false));
            }
            if (Pressed(Key.Digit5) && !ctl) Do("yudeng", (s, a) => s.KeyYudeng(a));      // 羽灯
            if (Pressed(Key.Digit6) && !ctl) Do("seal", (s, a) => s.KeySeal(a));          // 镇心印
            if (Pressed(Key.Digit7) && !ctl) Do("roar", (s, a) => s.KeyRoar(a));          // 狮子吼
            if (Pressed(Key.Digit8) && !ctl) Do("vajra", (s, a) => s.KeyVajra(a));        // 金刚定
            if (Pressed(Key.Digit1) && !ctl) Do("spell1", (s, a) => s.KeyCastSpell(a, false));
            if (Pressed(Key.Digit4) && !ctl) Do("blood", (s, a) => s.KeyBlood(a));
            if (Pressed(Key.Digit2) && !ctl) Do("spell2+", (s, a) => s.BeginSkillCharge(a, true));
            if (Released(Key.Digit2)) Do("spell2-", (s, a) => s.ReleaseSkillCharge(a, true));
            if (Pressed(Key.X) && !ctl) Do("mist", (s, a) => s.KeyMist(a));
            if (Pressed(Key.J) && !ctl) Do("sword", (s, a) => s.PressAct(a, "sword"));
            if (Pressed(Key.K) && !ctl) Do("gd+K", (s, a) => s.GuardDown(a, DefKind.Sword)); if (Released(Key.K)) Do("gd-K", (s, a) => s.GuardUp(a, DefKind.Sword));
            if (Pressed(Key.Q) && !ctl) Do("gd+Q", (s, a) => s.GuardDown(a, DefKind.Jade)); if (Released(Key.Q)) Do("gd-Q", (s, a) => s.GuardUp(a, DefKind.Jade));
            if (Pressed(Key.Z) && !ctl) Do("gd+Z", (s, a) => s.GuardDown(a, DefKind.Qi)); if (Released(Key.Z)) Do("gd-Z", (s, a) => s.GuardUp(a, DefKind.Qi));
            if (CursorLocked)
            {
                if (mouse.leftButton.wasPressedThisFrame) Do("lmb+", (s, a) => s.LmbPress(a));
                if (mouse.leftButton.wasReleasedThisFrame) Do("lmb-", (s, a) => s.LmbRelease(a));
                if (mouse.rightButton.wasPressedThisFrame) Do("rmb+", (s, a) => s.RmbPress(a));
                if (mouse.rightButton.wasReleasedThisFrame) Do("rmb-", (s, a) => s.RmbRelease(a));
                if (mouse.middleButton.wasPressedThisFrame) Do("lock", (s, a) => s.LockPress(a));
                float sc = mouse.scroll.ReadValue().y; if (Mathf.Abs(sc) > .01f && (P.CtlW != null || P.MergeT > 0)) { if (OnAct != null) OnAct(sc > 0 ? "wheel+" : "wheel-"); else Sim.CtlWheel(P, -sc); }
            }
            // 沙盒/调试键(同网页, 仅演武场)
            if (Sim.Sandbox)
            {
                if (Pressed(Key.M)) Sim.LevelGongfa(P, "juyun", 1);
                if (Pressed(Key.Comma)) Sim.LevelGongfa(P, "guanwei", 1);
                if (Pressed(Key.N)) { Sim.LevelGongfa(P, "qingyun", 1); Sim.ApplyRealm(P); }
                if (Pressed(Key.T)) { P.Realm = (P.Realm + 1) % Sim.T.REALMS.Count; Sim.ApplyRealm(P); }
                if (Pressed(Key.O)) Sim.StartFight("cloudgroup", true);
            }
            if (!Application.isFocused) Sim.ReleaseAll(P);
        }

        public void LoseFocus() { var P = LocalActor != null ? LocalActor() : null; if (P != null && Sim != null) Sim.ReleaseAll(P); }
    }

    /// <summary>相机: 第三人称跟随(带碰撞)/第一人称/御剑剑视角/锁定软跟随/电影机位。</summary>
    public class CameraRig
    {
        public Camera Cam; public PlayerControl Ctl;
        float _ctlBlend; Vector3 _smooth; bool _hasSmooth; public bool Snap;
        public float Dist = 6.4f; public float DebugFront;
        Vector3 _cbase; Qingyun.Core.PlayerInput _specInput;

        public CameraRig(Camera cam, PlayerControl ctl) { Cam = cam; Ctl = ctl; }

        public Vec3 CamPosCore { get { return U.C(Cam.transform.position); } }

        public void Update(Sim sim, Actor P, float dt, bool cine, Vector3 cineCenter, bool fightMode)
        {
            var c = Cam; if (P == null) return;
            var I = P.Input ?? (_specInput ?? (_specInput = new Qingyun.Core.PlayerInput()));      // 观战 AI 时目标没有 Input(原先会每帧空引用, 相机卡死)
            bool ctl = P.CtlW != null && fightMode;
            _ctlBlend = Mathf.Clamp01(_ctlBlend + (ctl ? dt / .25f : -dt / .4f));
            var T = sim.T;
            bool merging = P.MergeT > 0;
            float sp = Mathf.Max(0, P.Hspeed - 6.5f); float baseFov = Ctl.FirstPerson ? 76 : 58; float fov = merging ? 84 + Mathf.Clamp(sp * .25f, 0, 6) : baseFov + Mathf.Clamp(sp * .7f, 0, 16);
            if (_ctlBlend > 0) fov = Mathf.Lerp(fov, T.Ctrl.Fov + Mathf.Clamp((P.CtlK - 1) * 28, -6, 22), _ctlBlend);
            c.fieldOfView = Mathf.Lerp(c.fieldOfView, fov, 1 - Mathf.Exp(-dt * 6));
            if (cine)
            {
                float a = Time.time * .12f + .4f;
                c.transform.position = cineCenter + new Vector3(Mathf.Sin(a) * 11, 3.4f + Mathf.Sin(Time.time * .2f) * .5f, Mathf.Cos(a) * 11 + 6);
                c.transform.LookAt(cineCenter + Vector3.up * 2.2f); return;
            }
            // 锁定软跟随(鼠标刚动过则不干预)
            if (fightMode && P.Lock != null && !ctl && I.CamMt <= 0)
            {
                Vec3 to = (P.Lock.Chest - I.CamPos); float len = to.Length;
                if (len > 1)
                {
                    float ty = Mathf.Atan2(-to.X, -to.Z), tp = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(to.Y / len, -1, 1)), -1.1f, 1.1f);
                    Ctl.Yaw = MathUtil.AngLerp(Ctl.Yaw, ty, 1 - Mathf.Exp(-dt * 4)); Ctl.Pitch = Mathf.Lerp(Ctl.Pitch, tp, 1 - Mathf.Exp(-dt * 4));
                }
            }
            Vector3 head = U.V(P.Pos) + Vector3.up * 1.55f; Vec3 fcore = Sim.AimFrom(Ctl.Yaw, Ctl.Pitch); Vector3 f = U.V(fcore).normalized;
            Vector3 pos;
            if (Ctl.FirstPerson) { pos = head + f * .12f; pos.y += Mathf.Sin(Time.time * 10) * .015f * Mathf.Clamp01(P.Hspeed / 8); _smooth = pos; _hasSmooth = true; }
            else
            {
                Vector3 rg = Vector3.Cross(Vector3.up, f).normalized;
                Vector3 want = head - f * Dist + rg * .75f + Vector3.up * .25f;
                // 碰撞: 地面 + Core 碰撞柱
                float gy = sim.Env.TerrainH(want.x, -want.z) + .55f; if (gy < -5) gy = -5; if (want.y < gy && sim.Env.Kind != "cloud") want.y = gy;
                foreach (var col in sim.Env.Colliders)
                {
                    if (want.y > col.Y1 + .5f || want.y < col.Y0 - .5f) continue;
                    float dx = want.x - col.X, dz = -want.z - col.Z, m = col.R + .6f;
                    if (dx * dx + dz * dz < m * m) { float dd = Mathf.Sqrt(dx * dx + dz * dz); if (dd > 1e-3f) { want.x = col.X + dx / dd * m; want.z = -(col.Z + dz / dd * m); } }
                }
                var cp=U.C(want);
                sim.CameraPushOut(ref cp, .6f);      // 结构盒子: 走 Sim 的空间网格(只查附近格子)
                want=U.V(cp);
                if (!_hasSmooth || Snap) { _smooth = want; _hasSmooth = true; Snap = false; } else _smooth = Vector3.Lerp(_smooth, want, 1 - Mathf.Exp(-dt * 30));
                pos = _smooth;
            }
            if (DebugFront > 0) { Vector3 fw = U.V(new Vec3(Mathf.Sin(P.Yaw), 0, Mathf.Cos(P.Yaw))); Vector3 tgt = U.V(P.Pos) + Vector3.up * 1.05f; Vector3 pp = tgt + fw * DebugFront + Vector3.up * .25f + Vector3.Cross(Vector3.up, fw) * .5f; c.transform.position = pp; c.transform.rotation = Quaternion.LookRotation((tgt - pp).normalized, Vector3.up); return; }
            c.transform.position = pos; c.transform.rotation = Quaternion.LookRotation((head + f * 30 - pos).normalized, Vector3.up);
            if (merging)
            {
                Vector3 ride = U.V(P.MergeDir).normalized; if (ride.sqrMagnitude < .01f) ride = f;
                c.transform.position = head - ride * 1.35f + Vector3.up * .12f;
                c.transform.rotation = Quaternion.LookRotation(ride, Vector3.up);
            }
            if (sim.Shake > 0) c.transform.position += UnityEngine.Random.insideUnitSphere * sim.Shake * .12f;
            // 御剑视角
            if (_ctlBlend > .001f && P.CtlLast != null)
            {
                var w = P.CtlLast; float e = _ctlBlend * _ctlBlend * (3 - 2 * _ctlBlend);
                Vector3 up = U.V(P.CtlUp); if (up.sqrMagnitude < .01f) up = Vector3.up;
                Vector3 cpos = U.V(w.Pos) - U.V(w.Dir) * T.Ctrl.CamBack + up.normalized * T.Ctrl.CamUp;
                Quaternion cq = Quaternion.LookRotation(U.V(w.Dir).normalized, up.normalized);
                c.transform.position = Vector3.Lerp(c.transform.position, cpos, e); c.transform.rotation = Quaternion.Slerp(c.transform.rotation, cq, e);
            }
            I.CamPos = U.C(c.transform.position);
        }
    }
}
