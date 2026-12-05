using System;

namespace Qingyun.Core
{
    /// <summary>
    /// 御剑·精细控制法宝。按住左键 ≥ hold 秒: 一把飞剑进入"自由飞行"(w.Ctl), 恒速飞行(W 加速/S 减速/Shift 疾冲/滚轮调速),
    /// 转向速率受限(turn 弧度/秒)。仍是普通 fly 状态的飞剑: 碰撞/伤害/耐久/被挡/精防反震都走同一套。
    /// 结束(松开左键/超时/法力尽/命中/被挡/右键取消): CtlStop → EndFly(普通召回); 松开/超时且锁定着敌人则继续自动追击一小段。
    /// AI(skill ≥ aiSkill)用同一函数, 转向由追击曲线给出。
    /// </summary>
    public partial class Sim
    {
        public bool CtlStart(Actor A, Actor tgt)
        {
            var C = T.Ctrl;
            if (Mode != GameMode.Fight || Ready > 0 || A.Dead || A.Gone || A.CtlW != null || A.Stagger > 0 || A.SlashT > 0) return false;
            if (A.Realm == 0) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "凡人不能御剑", "hurt"); A.NoManaT = Time; } return false; }
            var w = PickOrbit(AtkList(A)); if (w == null) return false;
            if (A.Ling < C.Start) { NoMana(A); return false; }
            A.Ling -= C.Start;
            var F = WeaponF(w); float q = w.Q;
            SlotPos(w, out var sp, out _); w.Pos = sp; w.Age = 0; w.Hit.Clear(); w.DetourT = 0; w.State = WState.Fly; w.Team = A.Team; w.Life = T.MISC.SWORD_RANGE; w.Reflected = false; w.Passed = false; w.SlowR = false;
            w.Speed = C.Speed * A.St.Wspd * SpdK(q); w.Dmg = F.Dmg * A.St.Pow * A.St.SwordK * (w.IsOrb ? A.St.WaterK : 1) * DmgK(q) * T.MISC.CTRL_DMG_K; w.AtkPow = A.St.Pow * A.St.SwordK;      // 御剑: 伤害更高
            w.Steer = 0; w.Target = null; w.TgtAct = null; w.HomeT = 0; w.HasTgtPos = false;
            if (A.IsPlayer) w.Dir = A.AimDir;
            else { Vec3 tp = (tgt ?? A).Chest - w.Pos; if (tp.LengthSq < 1e-4f) tp = new Vec3(0, 0, 1); w.Dir = tp.Normalized(); }
            var c = w.Ctl = new CtlState { T = 0, K = 1, Base = w.Speed, Py = 0, Pp = 0, Wh = 1, Ph = Rng.Next() * 6.28f, Sk = 1, Dm = 1, Tgt = tgt };
            c.Up = A.IsPlayer ? A.CtlUp : A.CtlUp;
            if (!A.IsPlayer)
            {
                float sk = A.Ai != null ? A.Ai.Skill : .7f; c.Sk = sk; c.Dm = MathUtil.Clamp((sk - .35f) / .5f, .35f, 1);      // AI: 技能越低 持续越短、瞄点误差越大
                c.Err = new Vec3(Rng.Range(-1, 1), Rng.Range(-.6f, .6f), Rng.Range(-1, 1)) * ((1 - sk) * 6);
            }
            Vec3 up = new Vec3(0, 1, 0) + w.Dir * (-w.Dir.Y);
            if (up.LengthSq < 1e-4f) up = new Vec3(MathF.Sin(A.Input != null ? A.Input.CamYaw : A.Yaw), 0, MathF.Cos(A.Input != null ? A.Input.CamYaw : A.Yaw));
            c.Up = up.Normalized(); A.CtlUp = c.Up;
            A.CtlW = w; A.CastT = .35f; Sfx("xiu");
            if (A.IsPlayer) { A.ShieldUp = false; A.ShieldHeld = A.JadeHeld = A.QiHeld = false; A.Q = null; A.CtlK = 1; A.CtlLast = w; Events.Banner("御剑", 1); }
            return true;
        }

        /// <summary>结束御剑。home=true(松开左键/超时): 若锁定着敌人, 剑不回袖而继续自动追击锁定目标 2.5 秒。</summary>
        public void CtlStop(Weapon w, bool home = false)
        {
            var A = w.Owner; var c = w.Ctl; bool live = w.State == WState.Fly && !w.Reflected;
            Actor tg = c != null ? (A.IsPlayer ? A.Lock : c.Tgt) : null;
            CtlClear(w);
            if (live && home && tg != null && !tg.Dead && !tg.Gone && (!A.IsPlayer || LockValid(A, tg)))
            {
                var F = WeaponF(w); w.TgtAct = tg; w.HomeT = 2.5f; w.Aimed = false; w.DetourT = 0; w.Steer = 1.8f; w.HasTgtPos = false; w.Speed = F.Speed * A.St.Wspd * SpdK(w.Q); return;
            }
            if (live) EndFly(w);
        }

        /// <summary>御剑轻度辅助转向的速率(占 turn 的比例) / 无锁定时剑尖前方吸附锥半角(弧度) / 锁定目标在操控中仍吸附的锥半角。</summary>
        public const float CTL_ASSIST = .15f, CTL_CONE = .2f, CTL_LOCK_CONE = .35f;

        /// <summary>
        /// 御剑(玩家)当前的辅助目标(画面层可用来画准星吸附/锁定标记): 需神识辅助。
        /// 有效锁定: 鼠标无输入时总是它; 正在操控时只在剑尖 CTL_LOCK_CONE 内才算。无锁定: 剑尖 CTL_CONE 内、锁定距离内角度最小的敌人。
        /// </summary>
        public Actor CtlAssistTarget(Actor A, Weapon w)
        {
            if (w == null || !A.IsPlayer || !SenseAim(A)) return null;
            bool idle = A.Input.CamMt <= 0 && (w.Ctl == null || MathF.Sqrt(w.Ctl.Py * w.Ctl.Py + w.Ctl.Pp * w.Ctl.Pp) < .02f);
            if (A.Lock != null && LockValid(A, A.Lock))
            {
                if (idle || (A.Lock.Chest - w.Pos).Normalized().AngleTo(w.Dir) < CTL_LOCK_CONE) return A.Lock;
                return null;      // 有锁定但玩家正把剑往别处带: 不吸别人, 也不拽回锁定目标
            }
            Actor best = null; float ba = CTL_CONE, r2 = T.MISC.LOCK_R * T.MISC.LOCK_R;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Team == A.Team || B.Phantom || !LockValid(A, B)) continue;
                Vec3 v = B.Chest - w.Pos; if (v.LengthSq > r2 || v.LengthSq < 1) continue;
                float a = v.Normalized().AngleTo(w.Dir); if (a < ba) { ba = a; best = B; }
            }
            return best;
        }

        /// <summary>每个子步: 玩家按待转角度(受 turn 限速)转向; AI 朝目标追击曲线转向(同样限速)。</summary>
        void CtlSteer(Weapon w, float h)
        {
            var c = w.Ctl; var A = w.Owner; float lim = T.Ctrl.Turn * h;
            if (A.IsPlayer)
            {
                float m = MathF.Sqrt(c.Py * c.Py + c.Pp * c.Pp);
                if (m > 1e-6f)
                {
                    float k = MathF.Min(1, lim / m), dy = c.Py * k, dp = c.Pp * k; c.Py -= dy; c.Pp -= dp;
                    if (dy != 0) w.Dir = w.Dir.RotatedAxis(c.Up, dy);
                    if (dp != 0) { Vec3 cr = w.Dir.Cross(c.Up).Normalized(); w.Dir = w.Dir.RotatedAxis(cr, dp); c.Up = c.Up.RotatedAxis(cr, dp); }
                    w.Dir = w.Dir.Normalized(); c.Up = (c.Up - w.Dir * c.Up.Dot(w.Dir)).Normalized();
                }
                var at = CtlAssistTarget(A, w); bool idle = A.Input.CamMt <= 0 && m < .02f;
                if (at != null)          // 御剑辅助转向(需神识): 锁定目标且鼠标无输入 → 软追踪 0.45×turn(原有); 其余(正在操控 / 剑尖小锥角内的敌人)只轻吸 CTL_ASSIST×turn
                {
                    Vec3 cd = (at.Chest - w.Pos).Normalized(); float ang = w.Dir.AngleTo(cd);
                    if (ang > 1e-3f && cd.LengthSq > .5f)
                    {
                        Vec3 cr = w.Dir.Cross(cd); float st = MathF.Min(ang, lim * (at == A.Lock && idle ? .45f : CTL_ASSIST));
                        if (cr.LengthSq > 1e-8f) { cr = cr.Normalized(); w.Dir = w.Dir.RotatedAxis(cr, st); c.Up = c.Up.RotatedAxis(cr, st); w.Dir = w.Dir.Normalized(); c.Up = (c.Up - w.Dir * c.Up.Dot(w.Dir)).Normalized(); }
                    }
                }
                if (c.Up.Y > .05f && MathF.Abs(w.Dir.Y) < .96f)          // 自动摆正(翻到背面的大回环中不干预)
                {
                    Vec3 pr = (new Vec3(0, 1, 0) + w.Dir * (-w.Dir.Y)).Normalized();
                    c.Up = Vec3.Lerp(c.Up, pr, MathF.Min(1, 1.6f * h)); c.Up = (c.Up - w.Dir * c.Up.Dot(w.Dir)).Normalized();
                }
                A.CtlUp = c.Up;
            }
            else
            {
                var t = c.Tgt; if (t == null || t.Dead || t.Gone || ZhefuHides(A, t)) t = c.Tgt = NearestFoe(A, w.Pos); if (t == null || ZhefuHides(A, t)) return;      // 蛰伏: 御剑也追不上
                Vec3 cdv = t.Chest - w.Pos; float dist = cdv.Length; if (dist < 1e-3f) return;
                if (dist > 6)          // 远处: 技能高 → 绕到目标背侧(避开举盾正面); 技能低 → 瞄点带误差
                {
                    if (c.Sk >= .75f)
                    {
                        Vec3 pr = t.IsPlayer ? new Vec3(-MathF.Sin(t.Input.CamYaw), 0, -MathF.Cos(t.Input.CamYaw)) : new Vec3(MathF.Sin(t.Yaw), 0, MathF.Cos(t.Yaw));
                        cdv += pr * (-MathF.Min(6, dist * .3f) * (c.Sk - .6f) * 2.5f);
                    }
                    else cdv += c.Err;
                    dist = cdv.Length; if (dist < 1e-3f) return;
                }
                cdv = cdv / dist;
                if (dist > 7)
                {
                    Vec3 cr = cdv.Cross(Vec3.Up);
                    if (cr.LengthSq > 1e-6f) { cr = cr.Normalized(); cdv = (cdv + cr * (MathF.Sin(c.T * 4 + c.Ph) * MathF.Min(.45f, dist * .02f) * (.3f + c.Sk))).Normalized(); }      // 远处侧向摆动, 近处纯追击
                }
                float ang = w.Dir.AngleTo(cdv); if (ang < 1e-4f) return; float lim2 = lim * (.55f + .45f * c.Sk);
                Vec3 cross = w.Dir.Cross(cdv); if (cross.LengthSq < 1e-8f) cross = new Vec3(-w.Dir.Z, 0, w.Dir.X); cross = cross.Normalized();
                w.Dir = w.Dir.RotatedAxis(cross, MathF.Min(ang, lim2)).Normalized();
            }
        }

        /// <summary>每帧一次: 计时 / 法力 / 速度档 / 结束条件。</summary>
        void CtlTick(Weapon w, float dt)
        {
            var A = w.Owner; var c = w.Ctl; var C = T.Ctrl; if (c == null) return;
            if (Mode != GameMode.Fight || Ready > 0 || A.Dead || A.Gone || w.State != WState.Fly || w.Reflected || w.Team != A.Team) { CtlStop(w, false); return; }
            c.T += dt; float want = c.Wh != 0 ? c.Wh : 1; bool boost = false;
            if (A.IsPlayer)
            {
                var I = A.Input;
                if (I.Forward) want *= C.Fast; else if (I.Back) want *= C.Slow;
                boost = I.Dash && A.Ling > 2; if (boost) want *= C.Boost;
                int ax = (I.ArrowLeft ? 1 : 0) - (I.ArrowRight ? 1 : 0), ay = (I.ArrowUp ? 1 : 0) - (I.ArrowDown ? 1 : 0);
                if (ax != 0 || ay != 0) { c.Py = MathUtil.Clamp(c.Py + ax * 2.6f * dt, -1.4f, 1.4f); c.Pp = MathUtil.Clamp(c.Pp + ay * 1.7f * dt, -1.4f, 1.4f); }
                A.CtlK = c.K; A.CtlBoost = boost;
            }
            c.K = MathUtil.Lerp(c.K, want, 1 - MathF.Exp(-dt * 6)); w.Speed = c.Base * c.K;
            A.Ling -= (C.Cost + (boost ? C.BoostCost : 0)) * dt; A.ManaLock = MathF.Max(A.ManaLock, .12f);
            if (A.Ling <= 0) { A.Ling = 0; CtlStop(w, false); return; }
            if (c.T >= C.Dur * c.Dm || (A.IsPlayer && !A.LmbDown) || (!A.IsPlayer && A.Ling < A.MaxLing * AiBrain.LowMana * .5f)) CtlStop(w, true);      // AI 御剑到法力 15% 就收手, 不再一路耗到枯竭
        }

        /// <summary>滚轮调速(上滚加速 / 下滚减速), 倍率夹在 [wheelMin, wheelMax]。</summary>
        public void CtlWheel(Actor A, float deltaY)
        {
            if (A.CtlW == null && A.MergeT > 0) { A.MergeK = MathUtil.Clamp(A.MergeK * (deltaY < 0 ? 1.12f : 1 / 1.12f), .5f, 2f); return; }      // 人剑合一: 滚轮调速(越快越耗法力)
            var cw = A.CtlW; var c = cw?.Ctl; if (c == null) return; var C = T.Ctrl;
            c.Wh = MathUtil.Clamp((c.Wh != 0 ? c.Wh : 1) * (deltaY < 0 ? C.WheelStep : 1 / C.WheelStep), C.WheelMin, C.WheelMax);
        }

        /// <summary>鼠标增量转为剑的转向输入(御剑中镜头不动)</summary>
        public void CtlMouse(Actor A, float dx, float dy, float sens)
        {
            var c = A.CtlW?.Ctl; if (c == null) return;
            c.Py = MathUtil.Clamp(c.Py - dx * sens, -1.4f, 1.4f); c.Pp = MathUtil.Clamp(c.Pp - dy * sens, -1.4f, 1.4f);
        }
    }
}
