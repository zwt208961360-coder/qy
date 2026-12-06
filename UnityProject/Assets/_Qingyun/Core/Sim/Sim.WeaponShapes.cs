using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 武器的体按真实体积(策划 2026-12-06 定, 方案见 Docs/DESIGN_碰撞体积.md 第二步; 体表 Core/Data/WeaponShapes.cs)。
    // · 凡人近战(枪、刀)、凡人的箭(含床弩矢)、修士随身剑的近身斩: 命中 = "武器的线段" 对 "人的身体胶囊" 与 "敌方盾兵的盾板", 沿线段谁先碰到算谁。
    //   - 枪: 从胸口往目标胸口伸出一条 3.1 米的线段(半径 3.5 厘米); 先碰到盾板就被挡(盾的耐久 / 减伤 / 破盾沿用 GxTune 与 MortalShieldBlock),
    //     从两面盾之间的缝穿过去就刺到后面的人(这一下不再按正面锥角挡: 板没碰到就是没挡住)。
    //   - 刀: 从右往左挥过 100 度, 7 条线段近似扇面; 第一条碰到东西的线段决定砍在盾上还是人身上(刀只砍一个)。
    //   - 箭: 每帧从上一位置到这一位置的细线段; 射在盾板上被挡, 从缝里 / 盾的上方过去的照常命中。
    //   - 随身剑近身斩(修士, 敌我同一套): 扫过 MELEE_CONE 的 13 条线段, 够得着 MELEE_REACH; 剑芒穿人(扇面里的人各挨一下, 同旧规则),
    //     但碰到凡人的盾板这条线就停下 —— 盾后面的人这条线砍不到, 持盾者按 MortalShieldBlock(盾耐久 / ShieldBlockK / 破盾)折算。
    // · 不变: 骑兵冲撞、纵跳刺击仍按距离; 剑气等法宝打凡人时遇盾按正面锥(各关通用的 MortalShieldDamage)。在飞的飞剑按盾板判(Sim.MortalArms.cs 的 FlyPlateHit)。
    // · 盾板只在手上有没碎的盾时存在: Actor.OffArm 是盾、没有硬直、不在纵跳(与 MortalShieldBlock 的条件一致)。凡人出手的形状随手里的兵器(长枪 / 刀 / 拳脚)。
    // 挂钩: Sim.Mortal.cs 的 MortalMelee 开头 / MortalShots 的命中段 / MortalStrike 的 shield 参数; Sim.Combat.cs 的 MeleeResolve; Sim.MortalArms.cs 的 MortalShieldDamage(_wsDecided)。

    public partial class Sim
    {
        /// <summary>沿武器线段碰到的一样东西: T = 线段上的参数(0 起点 1 尖端), Plate = 碰到的是 Who 的盾板(否则是 Who 的身体)。</summary>
        public struct WsEvent { public float T; public Actor Who; public bool Plate; public Vec3 At; }

        readonly List<Actor> _wsNear = new List<Actor>();
        readonly List<WsEvent> _wsEv = new List<WsEvent>();
        readonly HashSet<Actor> _wsDone = new HashSet<Actor>();
        readonly List<Actor> _wsHit = new List<Actor>(), _wsBlk = new List<Actor>();
        readonly List<Vec3> _wsBlkAt = new List<Vec3>();
        /// <summary>这一下打在谁身上 / 盾上已经由武器的体决定了: HurtActor 里的正面锥(MortalShieldDamage)不再挡第二次。</summary>
        bool _wsDecided;
        /// <summary>统计: 扎在盾上 / 从缝里穿过去刺中 / 刺中(含穿缝) / 落空。</summary>
        public int WsPlateBlocks, WsGapSlips, WsBodyHits, WsMisses;

        /// <summary>穿缝的判定余量: 线段在盾板的左右 SlipMargin 米内擦过(没碰到板)又刺中了人, 算"从缝里穿过去"。</summary>
        public const float SlipMargin = .45f;

        static Vec3 WsRight(float yaw) => new Vec3(MathF.Cos(yaw), 0, -MathF.Sin(yaw));

        /// <summary>
        /// 凡人盾兵的盾板(画面侧每帧可读): center = 板心, normal = 板面朝外的法线(= 持盾者朝向), right = 板的横向。
        /// 举不动盾(手上没盾 / 盾碎了 / 硬直 / 纵跳 / 倒下)返回 false。尺寸见 WeaponShapes.Shield。
        /// </summary>
        public bool ShieldPlateOf(Actor B, out Vec3 center, out Vec3 normal, out Vec3 right)
        {
            center = normal = right = Vec3.Zero;
            if (B == null || B.Dead || B.Gone) return false;
            var sh = B.OffArm; if (sh == null || sh.Broken || sh.Kind != ArmKind.Shield || B.Stagger > 0) return false;      // 手上有没碎的盾(Sim.MortalArms.cs)
            var s = MortalOf(B)?.S; if (s != null && s.Act == GxAct.Jump) return false;
            var P = WeaponShapes.Shield;
            normal = new Vec3(MathF.Sin(B.Yaw), 0, MathF.Cos(B.Yaw)); right = WsRight(B.Yaw);
            center = new Vec3(B.Pos.X + normal.X * P.Fwd, B.Pos.Y + P.CenterUp, B.Pos.Z + normal.Z * P.Fwd);
            return true;
        }

        static bool WsSlab(float o, float d, float e, ref float t0, ref float t1)
        {
            if (MathF.Abs(d) < 1e-7f) return o >= -e && o <= e;
            float a = (-e - o) / d, b = (e - o) / d; if (a > b) { float x = a; a = b; b = x; }
            if (a > t0) t0 = a; if (b < t1) t1 = b; return t0 <= t1;
        }

        /// <summary>线段 p0→p1(半径 r)进入盾板(按 r 加厚的长方体)时的参数; 碰不到返回 −1。ew = 横向再放宽多少(穿缝判定用)。</summary>
        static float WsSegPlate(Vec3 p0, Vec3 p1, float r, Vec3 c, Vec3 n, Vec3 rt, float ew = 0)
        {
            var P = WeaponShapes.Shield; Vec3 d = p1 - p0, o = p0 - c; float t0 = 0, t1 = 1;
            if (!WsSlab(o.Dot(rt), d.Dot(rt), P.Width * .5f + r + ew, ref t0, ref t1)) return -1;
            if (!WsSlab(o.Y, d.Y, P.Height * .5f + r, ref t0, ref t1)) return -1;
            if (!WsSlab(o.Dot(n), d.Dot(n), P.Thick * .5f + r, ref t0, ref t1)) return -1;
            return t0;
        }

        /// <summary>两线段最近点: 返回距离平方, s = 第一条线段上的参数。</summary>
        static float WsSegSeg(Vec3 p1, Vec3 q1, Vec3 p2, Vec3 q2, out float s)
        {
            Vec3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2; float t; const float EPS = 1e-8f;
            float a = d1.Dot(d1), e = d2.Dot(d2), f = d2.Dot(r);
            if (a <= EPS && e <= EPS) { s = 0; return r.LengthSq; }
            if (a <= EPS) { s = 0; t = MathUtil.Clamp(f / e, 0, 1); }
            else
            {
                float c = d1.Dot(r);
                if (e <= EPS) { t = 0; s = MathUtil.Clamp(-c / a, 0, 1); }
                else
                {
                    float b = d1.Dot(d2), den = a * e - b * b;
                    s = den > EPS ? MathUtil.Clamp((b * f - c * e) / den, 0, 1) : 0; t = (b * s + f) / e;
                    if (t < 0) { t = 0; s = MathUtil.Clamp(-c / a, 0, 1); } else if (t > 1) { t = 1; s = MathUtil.Clamp((b - c) / a, 0, 1); }
                }
            }
            float dx = r.X + d1.X * s - d2.X * t, dy = r.Y + d1.Y * s - d2.Y * t, dz = r.Z + d1.Z * s - d2.Z * t;
            return dx * dx + dy * dy + dz * dz;
        }

        /// <summary>
        /// 线段 p0→p1(半径 r)沿途碰到的东西(不是 team 一方的人的身体、不是 team 一方的盾兵的盾板), 按先后排进 ev。
        /// nearT / near = 擦着盾板边过去(没碰到)的最早位置与那面盾的主人(没有为 2 / null)。
        /// </summary>
        void WsLine(Team team, Actor self, Vec3 p0, Vec3 p1, float r, List<WsEvent> ev, out float nearT, out Actor near)
        {
            ev.Clear(); nearT = 2; near = null;
            const float pad = 2.5f;
            BodiesNear(MathF.Min(p0.X, p1.X) - pad, MathF.Min(p0.Z, p1.Z) - pad, MathF.Max(p0.X, p1.X) + pad, MathF.Max(p0.Z, p1.Z) + pad, _wsNear);
            float len = (p1 - p0).Length;
            for (int i = 0; i < _wsNear.Count; i++)
            {
                var B = _wsNear[i]; if (B == self || B.Team == team || B.Dead || B.Gone || B.Phantom) continue;
                float rr = B.HbR + r, d2 = WsSegSeg(p0, p1, B.HbA, B.HbB, out float s);
                if (d2 < rr * rr)
                {
                    float t = len > 1e-4f ? MathF.Max(0, s - MathF.Sqrt(rr * rr - d2) / len) : 0;
                    ev.Add(new WsEvent { T = t, Who = B, Plate = false, At = p0 + (p1 - p0) * s });
                }
                if (ShieldPlateOf(B, out var c, out var n, out var rt))
                {
                    float tp = WsSegPlate(p0, p1, r, c, n, rt);
                    if (tp >= 0) ev.Add(new WsEvent { T = tp, Who = B, Plate = true, At = p0 + (p1 - p0) * tp });
                    else { float tn = WsSegPlate(p0, p1, r, c, n, rt, SlipMargin); if (tn >= 0 && tn < nearT) { nearT = tn; near = B; } }
                }
            }
            if (ev.Count > 1) ev.Sort((a, b) => a.T.CompareTo(b.T));
        }

        /// <summary>出手方向 d0 往右(正)/ 往左(负)转 ang 弧度, 俯仰不变。</summary>
        static Vec3 WsTurn(Vec3 d0, float ang)
        {
            float h = MathF.Sqrt(d0.X * d0.X + d0.Z * d0.Z), yaw = MathUtil.LookYaw(d0.X, d0.Z) + ang;
            return new Vec3(MathF.Sin(yaw) * h, d0.Y, MathF.Cos(yaw) * h);
        }

        /// <summary>
        /// 凡人的枪 / 刀出手(替换 MortalMelee 的"距离"判定; 骑兵冲撞、纵跳刺击不走这里 → 返回 false 交回旧逻辑)。
        /// 枪 = 一条线段直刺 H 的胸口; 刀 = 从右往左扫过的若干线段。沿线第一样碰到的: 盾板 → 被挡(按盾的耐久 / 减伤); 身体 → 刺中那人(不一定是 H)。
        /// </summary>
        public bool MortalWeaponStrike(MortalArmy M, MortalUnit u, Actor H, float dmg)
        {
            if (!WeaponShapes.On || u == null || u.S.Act == GxAct.Jump || u.S.Role == GuanxingPlan.Role.Cavalry || H == null) return false;
            var A = u.A; if (H.Dead || H.Gone) return true;
            var arm = ArmMelee(A);      // 手里的兵器定形状: 长枪 / 刀(腰刀、短刀) / 全坏了用拳脚(Sim.MortalArms.cs)
            var sh = arm == null ? WeaponShapes.Fist : arm.Kind == ArmKind.Spear || arm.Kind == ArmKind.Lance ? WeaponShapes.Spear : WeaponShapes.Blade;
            var rt = WsRight(A.Yaw); var O = A.Chest + rt * sh.HandSide;
            var d0 = H.Chest - O; float dl = d0.Length; d0 = dl > 1e-3f ? d0 / dl : new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw));
            int n = Math.Max(1, sh.SweepN); float half = sh.SweepDeg * .5f * MathF.PI / 180f;
            for (int k = 0; k < n; k++)
            {
                float ang = n == 1 ? 0 : half - 2 * half * k / (n - 1);
                var d = WsTurn(d0, ang);
                WsLine(A.Team, A, O + d * sh.Start, O + d * sh.Tip, sh.Radius, _wsEv, out float nearT, out var near);
                if (_wsEv.Count == 0) continue;
                var e = _wsEv[0];
                if (e.Plate)
                {
                    WsPlateBlocks++; Events.WeaponBlocked(e.Who, A, sh.Id, e.At);
                    MortalStrike(M, e.Who, dmg, A, A.Chest, true, 1, 1);
                    if (arm != null) ArmWear(A, arm, arm.Def.WearPlate, IsMortalSoldier(e.Who));      // 砍在盾上: 刀枪多掉耐久
                    return true;
                }
                WsBodyHits++;
                if (near != null && nearT <= e.T) { WsGapSlips++; Events.WeaponSlipped(e.Who, A, sh.Id, e.At, near); }
                var V = e.Who;
                if (arm != null) ArmWear(A, arm, arm.Def.WearHit, IsMortalSoldier(V));
                if (MortalStrike(M, V, dmg, A, A.Chest, true, 1, 2) && !IsMortalSoldier(V) && !V.Dead)
                {   // 刀枪砍中修士: 打断(同一修士 StaggerGap 秒内只打断一次; 同 MortalMelee)
                    if (!_mortalStagT.TryGetValue(V, out float t0) || Time - t0 > MortalTune.StaggerGap)
                    { _mortalStagT[V] = Time; V.Stagger = MathF.Max(V.Stagger, MortalTune.MeleeStagger); M.Staggers++; }
                }
                return true;
            }
            WsMisses++; return true;
        }

        /// <summary>箭 / 床弩矢这一帧从 s.Pos 飞到 np: 沿途第一样碰到的 —— 盾板被挡, 身体照常命中。返回 true = 这支箭没了。</summary>
        public bool MortalShotHit(MortalArmy M, GxShot s, Vec3 np)
        {
            var sh = s.Kind == 1 ? WeaponShapes.Bolt : WeaponShapes.Arrow;
            WsLine(s.Team, s.Src, s.Pos, np, sh.Radius, _wsEv, out float nearT, out var near);
            if (_wsEv.Count == 0) return false;
            var e = _wsEv[0]; bool ok;
            if (e.Plate) { WsPlateBlocks++; Events.WeaponBlocked(e.Who, s.Src, sh.Id, e.At); ok = MortalStrike(M, e.Who, s.Dmg, s.Src, s.Pos, true, 0, 1); }
            else
            {
                WsBodyHits++; if (near != null && nearT <= e.T) { WsGapSlips++; Events.WeaponSlipped(e.Who, s.Src, sh.Id, e.At, near); }
                ok = MortalStrike(M, e.Who, s.Dmg, s.Src, s.Pos, true, 0, 2);
            }
            if (ok && s.Kind == 1) { e.Who.Kb += s.Vel.Normalized() * 8f; e.Who.Stagger = MathF.Max(e.Who.Stagger, .3f); }      // 床弩矢: 击退
            return true;
        }

        /// <summary>
        /// 修士随身剑近身斩(MeleeResolve 调用; 敌我同一套): 扫过 MELEE_CONE 的若干线段(够得着 reach), 扇面里碰到的人各挨一下(剑芒穿人);
        /// 碰到敌方凡人的盾板, 这条线就停下(盾后面的人这条线砍不到), 持盾者只挨盾挡后的那一点(MortalShieldBlock)。
        /// 贴身(到碰撞盒 ≤ .8 米)而扇面没扫到的, 补一条从胸口直指他的线(同旧规则: 贴身的总砍得到, 除非盾板挡在中间)。返回命中人数(含被盾挡下的)。
        /// </summary>
        int MeleeSweep(Actor A, Vec3 dir, float reach)
        {
            var sh = WeaponShapes.SuishenSword; _wsDone.Clear(); _wsHit.Clear(); _wsBlk.Clear(); _wsBlkAt.Clear();
            var rt = WsRight(MathUtil.LookYaw(dir.X, dir.Z)); var O = A.Chest + rt * sh.HandSide;
            int n = Math.Max(1, sh.SweepN); float half = T.MISC.MELEE_CONE * .5f * MathF.PI / 180f;
            for (int k = 0; k < n; k++)
            {
                var d = WsTurn(dir, n == 1 ? 0 : half - 2 * half * k / (n - 1));
                WsLine(A.Team, A, O + d * sh.Start, O + d * reach, sh.Radius, _wsEv, out _, out _);
                MeleeSweepLine(A);
            }
            BodiesNear(A.Pos.X - 2, A.Pos.Z - 2, A.Pos.X + 2, A.Pos.Z + 2, _wsNear);
            var close = new List<Actor>();
            foreach (var B in _wsNear) if (B != A && B.Team != A.Team && !B.Dead && !B.Gone && !B.Phantom && B.Invuln <= 0 && !_wsDone.Contains(B) && HbDist(A, B) <= .8f) close.Add(B);
            foreach (var B in close)
            {
                if (_wsDone.Contains(B)) continue;
                var d = B.Chest - A.Chest; float l = d.Length; d = l > 1e-3f ? d / l : dir;
                WsLine(A.Team, A, A.Chest, A.Chest + d * (l + B.HbR + .3f), sh.Radius, _wsEv, out _, out _);
                MeleeSweepLine(A);
                if (!_wsDone.Contains(B)) { _wsDone.Add(B); _wsHit.Add(B); }      // 线段刚好从身边擦过: 贴身照旧算砍中
            }
            int hits = 0;
            foreach (var B in _wsHit) { _wsDecided = true; try { MeleeHitActor(A, B); } finally { _wsDecided = false; } hits++; WsBodyHits++; }
            for (int i = 0; i < _wsBlk.Count; i++) { MeleePlateHit(A, _wsBlk[i], _wsBlkAt[i]); hits++; }
            return hits;
        }

        /// <summary>一条斩击线: 按先后走, 没定的人碰到身体 = 砍中(接着往后穿), 碰到盾板 = 被挡(这条线停下)。</summary>
        void MeleeSweepLine(Actor A)
        {
            foreach (var e in _wsEv)
            {
                var B = e.Who;
                if (e.Plate)
                {
                    if (!_wsDone.Contains(B)) { _wsDone.Add(B); _wsBlk.Add(B); _wsBlkAt.Add(e.At); }
                    return;
                }
                if (B.Invuln > 0 || _wsDone.Contains(B)) continue;
                _wsDone.Add(B); _wsHit.Add(B);
            }
        }

        /// <summary>近身斩砍在凡人盾上: 伤害同 MeleeHitActor, 按盾的规则折算(盾耐久 / ShieldBlockK / 重击破盾), 剩下的才落到人身上。</summary>
        void MeleePlateHit(Actor A, Actor B, Vec3 at)
        {
            WsPlateBlocks++; Events.WeaponBlocked(B, A, WeaponShapes.SuishenSword.Id, at);
            float q = A.Def.Shield.Q, dmg = T.Sword.Dmg * T.MISC.MELEE_DMG * A.St.Pow * A.St.SwordK * DmgK(q) * MeleeSectK(A);
            float fin = dmg * RealmDmgK(A, B) / MathF.Max(.1f, B.St.Pow);
            float rem = MortalShieldBlock(B, fin, A.Chest, false, false);
            Burst(at, 0xdff4ff, 6, 5, .25f, .35f);
            if (rem > 1e-3f) { _wsDecided = true; try { HurtActor(B, rem, A.Chest); } finally { _wsDecided = false; } }
        }
    }
}
