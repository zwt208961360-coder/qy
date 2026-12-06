using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>风雨楼专用的运行时字段(只由 Sim.Fengyu.cs 读写; 前缀 Fy 避免与其他功能冲突)。</summary>
    public partial class Actor
    {
        /// <summary>幽冥刺: 已发射、仍在 Sim.Weapons 里的那根刺(null = 无)。</summary>
        public Weapon FyYoumingW;
        /// <summary>玩家是否按住 R(蓄力阶段松手 = 作废)。</summary>
        public bool FyYoumingHeld;
        /// <summary>高级听雨诀: 随幽冥刺一同射出的护体真气(发射时从 Qi 抽走, 命中时按剩余威力比例加伤; 消散即失)。</summary>
        public float FyYoumingQi;
        /// <summary>幽冥刺发射时神识锁定的目标(仍被锁定时限速转向追踪)。</summary>
        public Actor FyYoumingTgt;
        /// <summary>鸟妖: 绕目标盘旋的相位。</summary>
        public float FyAng;
        /// <summary>听雨诀: 距上次出手的秒数 / 已"上弦"等待命中的加成 / 上弦剩余时间。</summary>
        public float FyStill, FyArmed, FyArmedT;
        float _fyPrevSword, _fyPrevBeam, _fyPrevWave, _fyPrevPalm, _fyPrevMelee, _fyPrevYou;
        internal bool FyCdChanged()
        {
            bool hit = SwordCd > _fyPrevSword + 1e-4f || BeamCd > _fyPrevBeam + 1e-4f || WaveCd > _fyPrevWave + 1e-4f || PalmCd > _fyPrevPalm + 1e-4f || MeleeCd > _fyPrevMelee + 1e-4f || YoumingCd > _fyPrevYou + 1e-4f || CtlW != null;
            _fyPrevSword = SwordCd; _fyPrevBeam = BeamCd; _fyPrevWave = WaveCd; _fyPrevPalm = PalmCd; _fyPrevMelee = MeleeCd; _fyPrevYou = YoumingCd;
            return hit;
        }
        // AI 计时
        public float FyAiYudengT, FyAiYoumingT, FyAiFireT, FyAiPiaoT, FyDodgeTextT;
    }

    /// <summary>
    /// 风雨楼: 身法·飘摇 / 神通·幽冥刺 / 心法·听雨诀; 邪道法宝·羽灯(幻化两只鸟妖)。
    /// 设定见 Docs/SETTINGS_邪道线·风雨楼·心灯庙.md 第 2.2 / 3 节。
    /// </summary>
    public partial class Sim
    {
        // ---------------- 数值 ----------------
        public const float PiaoDist = 9f, PiaoTime = .35f, PiaoCost = 4f, PiaoCooldown = 1.2f, PiaoDodgeWin = .8f, PiaoDodgeP = .75f;
        public const float YoumingChargeT = 1.8f, YoumingHoverT = 6f, YoumingCostK = .5f, TingyuHpK = .5f, YoumingCooldown = 14f, YoumingDmgK = .48f, YoumingHpCap = .6f, YoumingRealmK = .5f, YoumingSpeed = 62f, YoumingRange = 90f;
        /// <summary>幽冥刺追踪神识锁定目标的最大转向角速度(弧度/秒): 转弯半径约 40 米, 急速横移/遁法仍可躲开。</summary>
        public const float YoumingTurn = 1.6f;
        /// <summary>正道 AI 对幽冥刺的喊话(蓄力→散开 / 放完→贴上去)上次时间, 全场节流。</summary>
        public float YoumingFleeBarkT = -99, YoumingPunishBarkT = -99;
        public const string YoumingName = "幽冥刺", PhantomKind = "phantom_bird";
        public const float YudengUpkeep = .015f, YudengBreakCd = 10f, PhantomHpK = .2f, PhantomBiteCd = 1.1f, PhantomBiteK = .8f;
        public const float TingyuStill = 3f, TingyuBase = .4f, TingyuPerSec = .1f, TingyuCap = .8f, TingyuCapLv = .1f, TingyuLingLv = .12f;      // 法力每层 +12%(原 6%): 气血减半后同阶胜率 5~10%, 法力多了幽冥刺才放得出(Docs/BALANCE_REPORT.md)

        public bool IsYouming(Weapon w) => w != null && w.Owner != null && w.Owner.FyYoumingW == w;
        public static bool HidesWeaponView(Weapon w) => w != null && w.Name == YoumingName;

        readonly List<Actor> _fyRemove = new List<Actor>();
        Actor _fyHitBy, _fyHitVictim; float _fyHitT = -99;

        // ================= 每帧 =================
        void FengyuTick(Actor A, float dt)
        {
            if (_fyRemove.Count > 0) { var tmp = _fyRemove.ToArray(); _fyRemove.Clear(); foreach (var ph in tmp) if (Actors.Contains(ph)) RemoveActor(ph); }
            TingyuTick(A, dt);
            TickPiao(A, dt);
            TickYouming(A, dt);
            TickYudeng(A, dt);
        }

        // ================= 听雨诀 =================
        /// <summary>当前蓄势加成(0 = 无): 已上弦的加成, 或"现在出手"会得到的加成。</summary>
        public float TingyuBonus(Actor A)
        {
            int lv = GongfaLv(A, "tingyu"); if (lv <= 0) return 0;
            return MathF.Max(A.FyArmedT > 0 ? A.FyArmed : 0, TingyuOf(A.FyStill, lv));
        }
        static float TingyuOf(float still, int lv)
        {
            if (lv <= 0 || still < TingyuStill) return 0;
            return MathF.Min(TingyuCap + TingyuCapLv * (lv - 1), TingyuBase + TingyuPerSec * (still - TingyuStill));
        }

        void TingyuTick(Actor A, float dt)
        {
            int lv = GongfaLv(A, "tingyu");
            if (lv <= 0) return;
            // 法力 +6%/层: CalcStats 只按境界算 MaxLing, 这里按层数修正(只在等于基础值时修正, 不与其他加成抢)
            float baseL = T.REALMS[A.Realm].Ling * T.STAGES[A.Stage].K, want = baseL * (1 + TingyuLingLv * lv);
            if (MathF.Abs(A.MaxLing - baseL) < .01f && MathF.Abs(want - baseL) > .01f) { bool full = A.Ling >= A.MaxLing - .01f; A.MaxLing = want; if (full) A.Ling = want; }
            // 出手检测: 任何攻击冷却被重新拉起 / 御剑中 = 出手
            if (A.FyCdChanged())
            {
                float b = TingyuOf(A.FyStill, lv);
                if (b > 0) { A.FyArmed = MathF.Max(A.FyArmedT > 0 ? A.FyArmed : 0, b); A.FyArmedT = 4f; }
                A.FyStill = 0;
            }
            else if (Mode == GameMode.Fight) A.FyStill += dt;
            if (A.FyArmedT > 0) { A.FyArmedT -= dt; if (A.FyArmedT <= 0) A.FyArmed = 0; }
        }

        /// <summary>攻击者 X 的蓄势用掉: 返回伤害倍率(1 = 无)。</summary>
        float TingyuConsume(Actor X)
        {
            if (X == null || GongfaLv(X, "tingyu") <= 0) return 1;
            float k = TingyuBonus(X); if (k <= 0) return 1;
            X.FyArmed = 0; X.FyArmedT = 0; X.FyStill = 0;
            return 1 + k;
        }

        float FengyuDamage(Actor B, float dmg, Vec3 from)
        {
            if (dmg <= 0) return dmg;
            // 听雨诀: 找到这一击的攻击者(飞行法宝在 FengyuBodyHit 里登记; 近身斩/合剑/扑咬按"from = 攻击者胸口"认人)
            Actor X = null;
            if (_fyHitVictim == B && _fyHitT == Time) X = _fyHitBy;
            else for (int i = 0; i < Actors.Count; i++) { var a = Actors[i]; if (a != B && !a.Dead && a.Chest == from) { X = a; break; } }
            _fyHitBy = null; _fyHitVictim = null;
            if (X != null && X.Team != B.Team)
            {
                float k = TingyuConsume(X);
                if (k > 1) { dmg *= k; Text(B.Chest + new Vec3(0, .45f, 0), "听雨 +" + MathUtil.JsRound((k - 1) * 100) + "%", "crit"); Burst(B.Chest, 0x9cc8e8, 14, 6, .4f, .5f); }
            }
            // 鸟妖: 一碰就碎(致命一击不走 KillActor, 不计击杀)
            if (B.Phantom && B.FlKind == FlTroop.None && dmg >= B.Hp) { Text(B.Chest, "幻影散", "stun"); ShatterPhantom(B); return 0; }
            return dmg;
        }

        // ================= 飘摇 =================
        /// <summary>E(风雨楼): 朝准星 / 锁定目标做 Z 字突进。</summary>
        public void KeyPiaoyao(Actor P)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P.Dead || P.CtlW != null || !P.Loadout.Piaoyao) return;
            Vec3 dir; float dist = PiaoDist;
            Vec3 mvIn = new Vec3(P.Mv.X, 0, P.Mv.Z);
            if (mvIn.LengthSq > .09f) dir = mvIn;      // 按着方向键: 朝移动方向飘(锁定着也一样, 不再被锁定目标拽过去)
            else if (P.Lock != null && LockValid(P, P.Lock)) { dir = P.Lock.Chest - P.Chest; dist = MathUtil.Clamp(dir.Length - 1.6f, 3f, PiaoDist); }      // 不按方向且锁定: 落在目标身侧
            else dir = P.AimDir;
            if (P.PiaoCd > 0 && P.PiaoT <= 0 && Time - P.NoManaT > .6f) { Text(P.Chest, "飘摇冷却", "hurt"); P.NoManaT = Time; }
            StartPiaoyao(P, dir, dist);
        }

        public bool StartPiaoyao(Actor A, Vec3 dir, float dist = PiaoDist)
        {
            if (!A.Loadout.Piaoyao || A.Dead || A.Gone || A.Stagger > 0 || A.PiaoT > 0 || A.MergeT > 0 || A.CtlW != null) return false;
            if (A.MoveLockT > 0) { if (A.IsPlayer) MoveLockedText(A); return false; }      // 镇心印: 身法被禁
            if (A.PiaoCd > 0) return false;
            if (A.Ling < PiaoCost) { NoMana(A); return false; }
            if (!A.Fly) dir.Y = 0;
            if (dir.LengthSq < 1e-4f) dir = FacingOf(A);
            dir = dir.Normalized(); dist = MathUtil.Clamp(dist, 2f, PiaoDist);
            A.Ling -= PiaoCost; A.PiaoCd = PiaoCooldown; A.PiaoT = A.PiaoDur = PiaoTime;
            Vec3 side = Vec3.Up.Cross(dir); if (side.LengthSq < 1e-4f) side = new Vec3(1, 0, 0); side = side.Normalized();
            float sg = Rng.Next() < .5f ? 1 : -1, amp = MathF.Min(2.4f, dist * .28f);
            A.PiaoP0 = A.Pos; A.PiaoP1 = A.Pos + dir * (dist * .32f) + side * (sg * amp); A.PiaoP2 = A.Pos + dir * (dist * .66f) - side * (sg * amp); A.PiaoP3 = A.Pos + dir * dist;
            A.Dashing = false; A.BloodDashT = 0;
            Sfx("swish"); Burst(A.Chest, 0x6a4a9a, 10, 5, .35f, .6f);
            Events.PiaoyaoStart(A);
            return true;
        }

        /// <summary>Z 字折线上的点(u: 0..1, 按长度等分, 略带缓出)。</summary>
        public static Vec3 PiaoAt(Actor A, float u)
        {
            u = MathUtil.Clamp(u, 0, 1); u = u * (1.35f - .35f * u);
            float l1 = A.PiaoP0.DistanceTo(A.PiaoP1), l2 = A.PiaoP1.DistanceTo(A.PiaoP2), l3 = A.PiaoP2.DistanceTo(A.PiaoP3), L = l1 + l2 + l3;
            if (L < 1e-4f) return A.PiaoP3;
            float s = u * L;
            if (s <= l1) return Vec3.Lerp(A.PiaoP0, A.PiaoP1, l1 > 0 ? s / l1 : 1); s -= l1;
            if (s <= l2) return Vec3.Lerp(A.PiaoP1, A.PiaoP2, l2 > 0 ? s / l2 : 1); s -= l2;
            return Vec3.Lerp(A.PiaoP2, A.PiaoP3, l3 > 0 ? s / l3 : 1);
        }

        bool PiaoBlocked(Actor A, Vec3 p)
        {
            float rad = A.HbR;
            if (!A.Fly && !Env.Walkable(p.X, p.Z)) return true;
            if (A.Fly && p.X * p.X + p.Z * p.Z > Env.FlyRadius * Env.FlyRadius) return true;
            foreach (var c in Env.Colliders)
            {
                if (p.Y > c.Y1 || p.Y + 1.7f < c.Y0) continue;
                float dx = p.X - c.X, dz = p.Z - c.Z, m = c.R + rad; if (dx * dx + dz * dz < m * m) return true;
            }
            var mid = new Vec3(p.X, p.Y + .9f, p.Z);
            if (Env.Structures != null && Env.Structures.Count > 0) { var ids = Nearby(mid.X, mid.Z, rad * 1.5f); for (int i = 0; i < ids.Count; i++) { int id = ids[i]; if (Grid.Box[id].Y1 <= 1.25f) continue; if (Grid.Inside(id, mid, rad)) return true; } }      // 空间网格; 矮台/瓦砾交给 MoveActor 抬上去
            return false;
        }

        /// <summary>飘摇期间接管位置(本帧在 MoveActor 之前): 沿折线推进, 撞墙/结构/不可走即停。</summary>
        void TickPiao(Actor A, float dt)
        {
            if (A.PiaoCd > 0) A.PiaoCd = MathF.Max(0, A.PiaoCd - dt);
            if (A.PiaoT <= 0) return;
            if (A.Dead || Mode != GameMode.Fight || A.MoveLockT > 0) { EndPiao(A); return; }
            A.PiaoT = MathF.Max(0, A.PiaoT - dt);
            Vec3 tgt = PiaoAt(A, 1 - A.PiaoT / A.PiaoDur), cur = A.Pos, d = tgt - cur; if (!A.Fly) d.Y = 0;
            if (A.Fly) { float g = Env.TerrainH(tgt.X, tgt.Z) + .25f; if (cur.Y + d.Y < g) d.Y = g - cur.Y; if (cur.Y + d.Y > T.SKY.CEIL) d.Y = T.SKY.CEIL - cur.Y; }
            int n = Math.Max(1, (int)MathF.Ceiling(d.Length / .25f)); bool blocked = false;
            for (int i = 1; i <= n; i++)
            {
                Vec3 p = cur + d * (i / (float)n);
                if (PiaoBlocked(A, p)) { blocked = true; break; }
                A.Pos.X = p.X; A.Pos.Z = p.Z; if (A.Fly) A.Pos.Y = p.Y;
            }
            A.Vel = Vec3.Zero; A.Kb = Vec3.Zero; A.Hspeed = PiaoDist / PiaoTime;
            UpdateBoxes(A);
            if (blocked || A.PiaoT <= 0) EndPiao(A);
        }

        void EndPiao(Actor A)
        {
            if (A.PiaoT > 0 || A.PiaoDur > 0)
            {
                Vec3 g = A.PiaoP3 - A.PiaoP2; if (!A.Fly) g.Y = 0;
                if (g.LengthSq > 1e-4f) A.Vel = g.Normalized() * (T.MISC.BASE_RUN * A.St.Spd * .8f);      // 收势: 留一点余速
            }
            A.PiaoT = 0;
        }

        /// <summary>飘摇擦身判定: 轨迹前 80% 时间内, 飞剑/控水珠/剑气/破雾掌(含传灯手)有 75% 落空。幽冥刺、破雾、近身斩不受影响。</summary>
        bool PiaoDodge(Actor B, Weapon w)
        {
            if (B.PiaoT <= 0 || B.PiaoDur <= 0 || 1 - B.PiaoT / B.PiaoDur >= PiaoDodgeWin) return false;
            if (IsYouming(w) || w.IsBeam) return false;
            if (Rng.Next() >= PiaoDodgeP) return false;
            w.Hit.Add(B);
            if (Time - B.FyDodgeTextT > .4f) { Text(B.Chest, "飘摇", "stun"); B.FyDodgeTextT = Time; }
            Burst(B.Chest, 0x8a6ad0, 6, 4, .3f, .5f); Sfx("pass");
            return true;
        }

        // ================= 幽冥刺 =================
        /// <summary>R 按下(风雨楼): 空闲 = 开始蓄力; 悬浮待发 = 发射。</summary>
        public void YoumingPress(Actor P)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P.Dead || P.CtlW != null || !P.Loadout.Youming) return;
            if (P.YoumingSt == 2) { var ap = AimPoint(P); FireYouming(P, ap.P); return; }
            if (P.YoumingSt == 1) return;
            P.FyYoumingHeld = true;
            StartYoumingCharge(P);
        }

        /// <summary>R 松开: 蓄力中松手 = 作废(未扣法力); 悬浮中松手无事(等再按一次发射)。</summary>
        public void YoumingRelease(Actor P)
        {
            P.FyYoumingHeld = false;
            if (P.YoumingSt == 1) CancelYouming(P, "蓄力中断");
        }

        public bool StartYoumingCharge(Actor A)
        {
            if (!A.Loadout.Youming || A.Dead || A.Gone || A.Stagger > 0 || A.YoumingSt != 0 || A.CtlW != null) return false;
            if (A.YoumingCd > 0) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "幽冥刺冷却 " + MathF.Ceiling(A.YoumingCd) + "秒", "hurt"); A.NoManaT = Time; } return false; }
            if (A.Ling < A.MaxLing * (YoumingCostK - .06f)) { NoMana(A); if (A.IsPlayer) Events.Hint("幽冥刺蓄满需耗最大法力的 " + (int)(YoumingCostK * 100) + "%", 2f); return false; }      // 回蓝也赶不上: 直接不让起手
            A.YoumingSt = 1; A.YoumingT = 0; A.CastT = MathF.Max(A.CastT, .3f);
            Sfx("cue"); Events.YoumingCharge(A);
            return true;
        }

        /// <summary>幽冥刺悬浮点: 胸前略高。</summary>
        public Vec3 YoumingHoverPos(Actor A)
        {
            Vec3 f = A.IsPlayer ? A.AimDir : FacingOf(A); f.Y = 0; f = f.LengthSq > 1e-4f ? f.Normalized() : FacingOf(A);
            return A.Chest + f * .95f + new Vec3(0, .38f, 0);
        }

        void CancelYouming(Actor A, string msg)
        {
            if (A.YoumingSt == 0) return;
            bool paid = A.YoumingSt == 2;
            Vec3 at = YoumingHoverPos(A);
            A.YoumingSt = 0; A.YoumingT = 0;
            if (paid) { A.YoumingCd = MathF.Max(A.YoumingCd, YoumingCooldown * .5f); Burst(at, 0x4a1a6a, 16, 4, .5f, .7f); Events.YoumingBurst(at, 2); }
            else A.YoumingCd = MathF.Max(A.YoumingCd, .5f);
            if (msg != null && (A.IsPlayer || paid)) Text(A.Chest, msg, "hurt");
        }

        void TickYouming(Actor A, float dt)
        {
            if (A.YoumingCd > 0) A.YoumingCd = MathF.Max(0, A.YoumingCd - dt);
            var yw = A.FyYoumingW;
            if (yw != null && yw.State != WState.Fly)
            {
                if (yw.State != WState.Idle) { Burst(yw.Pos, 0x4a1a6a, 14, 5, .45f, .7f); Events.YoumingBurst(yw.Pos, 2); }      // 撞墙/飞出射程/被斩落: 消散
                Weapons.Remove(yw); A.FyYoumingW = null; A.FyYoumingQi = 0; A.FyYoumingTgt = null;
            }
            else if (yw != null) YoumingSteer(A, yw, dt);
            if (A.YoumingSt == 0) return;
            if (A.Dead || A.Gone || Mode != GameMode.Fight || Ready > 0) { CancelYouming(A, null); return; }
            if (A.Stagger > 0) { CancelYouming(A, "幽冥刺被打断"); return; }
            A.YoumingT += dt;
            if (A.YoumingSt == 1)
            {
                A.CastT = MathF.Max(A.CastT, .1f);
                if (A.YoumingT >= YoumingChargeT)
                {
                    float cost = A.MaxLing * YoumingCostK;
                    if (A.Ling < cost) { CancelYouming(A, "法力不足"); A.YoumingCd = MathF.Max(A.YoumingCd, 1f); return; }
                    A.Ling -= cost; A.YoumingSt = 2; A.YoumingT = 0;
                    if (A.IsPlayer) { Events.Banner("幽冥刺", 1); DoShake(.15f); }
                    Sfx("stun"); Burst(YoumingHoverPos(A), 0x5a1a8a, 22, 6, .6f, .8f); Events.YoumingReady(A);
                }
            }
            else if (A.YoumingT >= YoumingHoverT) CancelYouming(A, "幽冥刺消散");
        }

        /// <summary>
        /// 发射悬浮的幽冥刺: 高速飞行, 不绕障; 发射时有神识锁定目标则限速转向追踪(YoumingSteer)。
        /// 高级听雨诀: 自身护体真气随刺一同射出(Qi 归零, 命中时作为额外伤害)。
        /// </summary>
        public bool FireYouming(Actor A, Vec3 aim)
        {
            if (A.YoumingSt != 2 || A.Dead || A.Gone) return false;
            Vec3 from = YoumingHoverPos(A), dir = aim - from; if (dir.LengthSq < 1e-4f) dir = FacingOf(A); dir = dir.Normalized();
            if (A.FyYoumingW != null) { Weapons.Remove(A.FyYoumingW); A.FyYoumingW = null; }
            var w = NewWeapon(A, WeaponKind.Sword, 7, WStyle.None);
            w.Name = YoumingName; w.MaxDur = float.PositiveInfinity; w.Dur = 1; w.Hl = .85f; w.R = .4f;
            w.Pos = from; w.Dir = dir; w.State = WState.Fly; w.Team = A.Team; w.Speed = YoumingSpeed * A.St.Wspd; w.Life = YoumingRange; w.Age = 0;
            w.Dmg = T.REALMS[A.Realm].Hp * YoumingDmgK; w.AtkPow = A.St.Pow;      // Dmg 只给 AI 判断"重击"与打建筑用; 打人按目标最大气血结算
            w.HomeT = 0; w.Smart = false; w.Steer = 0; w.Target = null; w.TgtAct = null; w.HasTgtPos = false; w.Reflected = false; w.Passed = false; w.Hit.Clear();
            A.FyYoumingW = w; A.YoumingSt = 0; A.YoumingT = 0; A.YoumingCd = YoumingCooldown; A.CastT = .4f;
            A.FyYoumingTgt = PanshuOn(A, A.PanshuTgt) ? A.PanshuTgt : YoumingLockOk(A, A.Lock) ? A.Lock : null;      // 判书: 认准被标记的人(Sim.NewFabao.cs)
            A.FyYoumingQi = 0;
            if (GongfaAdv(A, "tingyu") && A.Qi > 0) { A.FyYoumingQi = A.Qi; A.Qi = 0; Burst(A.Chest, 0x9a6acb, 14, 7, .4f, .6f); }      // 高级听雨诀: 护体真气随刺射出
            if (A.IsPlayer) DoShake(.35f);
            Sfx("wave"); Burst(from, 0x3a0a5a, 18, 9, .4f, .8f); Events.YoumingFire(A, w);
            return true;
        }

        /// <summary>神识锁定目标可供幽冥刺追踪: 存活、未隐没、敌方; 玩家施放时目标不能是隐身(Hid)状态。</summary>
        bool YoumingLockOk(Actor A, Actor B) => B != null && B != A && !B.Dead && !B.Gone && B.Team != A.Team && !(A.IsPlayer && B.Hid);

        /// <summary>幽冥刺追踪: 仍被神识锁定时, 以不超过 YoumingTurn 弧度/秒的角速度转向目标; 目标跑到身后(已错过)、脱锁或死亡 → 停止追踪, 直线飞完。</summary>
        void YoumingSteer(Actor A, Weapon w, float dt)
        {
            var B = A.FyYoumingTgt; if (B == null) return;
            bool mark = PanshuOn(A, B);      // 判书: 不看锁定、不限射程, 掉头也追(Sim.NewFabao.cs)
            if (!mark && (A.Lock != B || !YoumingLockOk(A, B))) { A.FyYoumingTgt = null; return; }
            if (mark) w.Life = MathF.Max(w.Life, YoumingRange * .5f);
            Vec3 to = B.Chest - w.Pos; float d = to.Length; if (d < 1e-3f) return;
            Vec3 tp = to / d, dir = w.Dir; float c = MathUtil.Clamp(dir.Dot(tp), -1, 1);
            if (c < 0 && !mark) { A.FyYoumingTgt = null; return; }      // 已擦身而过: 不回头
            float ang = MathF.Acos(c), max = (mark ? T.FABAO["panshu"].Turn : YoumingTurn) * dt;
            if (ang <= max) { w.Dir = tp; return; }
            Vec3 perp = tp - dir * c; float pl = perp.Length; if (pl < 1e-5f) return;
            perp = perp / pl;
            w.Dir = (dir * MathF.Cos(max) + perp * MathF.Sin(max)).Normalized();
        }

        /// <summary>
        /// 幽冥刺伤害(气血部分): 同境界 = 目标最大气血 48%(YoumingDmgK), 听雨诀蓄势照常加成但封顶 60%(YoumingHpCap); 目标每高一个大境界 ×0.5。
        /// 2026-12-05 由 40% / 封顶 50% 一起提高 20%(风雨楼开房间 3v3 偏弱, 用户定"听雨诀气血不动, 幽冥刺稍微提高"; 见 Docs/BALANCE_门派房间.md)。
        /// 另外先把目标当前护体真气整个打穿(见 FengyuBodyHit) → 同阶满真气也大约被打到半血。
        /// </summary>
        public float YoumingDamage(Actor A, Actor B, float bonus = 1f)
        {
            float k = YoumingDmgK; int gap = B.Realm - (A != null ? A.Realm : B.Realm);
            float rk = gap > 0 ? MathF.Pow(YoumingRealmK, gap) : 1f;
            return B.MaxHp * MathF.Min(k * bonus, YoumingHpCap) * rk;
        }

        void YoumingEnd(Weapon w, Vec3 at, int kind)
        {
            if (w.State == WState.Fly) { w.State = WState.Idle; w.Hit.Clear(); }
            if (w.Owner != null && w.Owner.FyYoumingW == w) { w.Owner.FyYoumingQi = 0; w.Owner.FyYoumingTgt = null; }      // 被挡/相撞消散: 随刺射出的真气一并散去
            Burst(at, 0x2a0640, 26, 10, .5f, .9f); Burst(at, 0x9a4adf, 14, 6, .35f, .6f);
            Events.YoumingBurst(at, kind);
        }

        /// <summary>法宝被幽冥刺直接毁掉: 耐久归零 → 损毁(REPAIR_T 秒后按原规则修复)。</summary>
        void DestroyDef(Actor B, DefObj o, Vec3 at)
        {
            o.Dur = 0; o.HitT = Time; if (!o.Broken) { o.Broken = true; o.RepairT = T.MISC.REPAIR_T; }
            if (B.ShieldUp && DefObjOf(B) == o) { B.ShieldUp = false; B.ShieldCd = 1; }
            Text(at, o.Name + "被毁", "hurt"); Sfx("shatter"); if (B.IsPlayer) DoShake(.5f);
            Burst(at, B.DefKind == DefKind.Jade ? 0xbfffe8 : B.DefKind == DefKind.Qi ? 0x9a6acb : 0xdff4ff, 24, 9, .6f, .6f);
            Events.FabaoShatter(at, B.DefKind == DefKind.Jade ? 1 : B.DefKind == DefKind.Qi ? 2 : 0);
        }

        /// <summary>幽冥刺被防御法宝挡下(法宝被毁)后穿透到人身上的比例。</summary>
        public const float YoumingThroughK = .6f;
        bool FengyuGuardHit(Actor B, Weapon w)
        {
            if (!IsYouming(w)) return false;
            Vec3 at = w.Pos; DestroyDef(B, DefObjOf(B), at); B.NBlock++;
            // 破防: 毁掉法宝后余势仍伤人 = 正常命中气血部分(不含听雨蓄势、不先打穿真气) × 剩余威力 × YoumingThroughK; 护体真气照常先吸收
            var A = w.Owner; float baseP = A != null ? T.REALMS[A.Realm].Hp * YoumingDmgK : w.Dmg, left = baseP > 0 ? MathUtil.Clamp(w.Dmg / baseP, 0, 1) : 1;
            BreakThrough(B, YoumingDamage(A, B) * left, YoumingThroughK, at);
            YoumingEnd(w, at, 1);      // 毁法宝后消散
            return true;
        }

        bool FengyuClash(Weapon w, Weapon o)
        {
            bool yw = IsYouming(w), yo = IsYouming(o);
            if (!yw && !yo) return false;
            // 相撞按威力抵消(Sim.Clash.cs): 幽冥刺威力远高于寻常飞剑, 撞毁对方后扣掉对方威力继续飞; 输了或打平则消散。
            // 被幽冥刺压过的法宝直接损毁(不只是击落)。之后命中身体的伤害按剩余威力比例打折(FengyuBodyHit)。
            var Y = yw ? w : o; var X = yw ? o : w; Vec3 at = X.Pos;
            var strong = PowerClash(w, o, destroyWeak: true);
            if (strong == null || !IsYouming(strong) || strong.Dmg <= 0) { if (yw) YoumingEnd(w, at, 2); if (yo) YoumingEnd(o, at, 2); }
            if (strong == Y && !IsYouming(X)) Events.FabaoShatter(at, X.IsOrb ? 3 : 0);
            return true;
        }

        bool FengyuBodyHit(Actor B, Weapon w)
        {
            if (IsYouming(w))
            {
                w.Hit.Add(B); var A = w.Owner;
                float baseP = A != null ? T.REALMS[A.Realm].Hp * YoumingDmgK : w.Dmg;      // 发射时的威力
                float left = baseP > 0 ? MathUtil.Clamp(w.Dmg / baseP, 0, 1) : 1;            // 途中相撞被抵消后剩下的比例
                float qi = A != null ? A.FyYoumingQi : 0;      // 高级听雨诀: 随刺射出的自身护体真气
                float dmg = (B.Qi + YoumingDamage(A, B, TingyuConsume(A)) + qi) * left;      // 真气先被整个打穿, 再伤气血
                if (A != null) { A.FyYoumingQi = 0; A.FyYoumingTgt = null; }
                bool ok = HurtActor(B, dmg, w.Pos);
                if (ok && !B.Dead) B.Stagger = MathF.Max(B.Stagger, .5f);
                Text(B.Chest + new Vec3(0, .5f, 0), "幽冥刺", "crit");
                if (B.IsPlayer || (A != null && A.IsPlayer)) { DoShake(.7f); Hitstop(.12f); }
                YoumingEnd(w, B.Chest, 0);
                return true;
            }
            if (PiaoDodge(B, w)) return true;
            if (!w.Reflected) { _fyHitBy = w.Owner; _fyHitVictim = B; _fyHitT = Time; }      // 听雨诀: 登记攻击者, 紧接着的 HurtActor 里结算
            return false;
        }

        // ================= 羽灯 =================
        /// <summary>5: 羽灯开 / 关。</summary>
        public void KeyYudeng(Actor P)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P.Dead) return;
            if (!P.Loadout.Yudeng) { Text(P.Chest, "未装备羽灯", "hurt"); return; }
            if (P.YudengOn) StopYudeng(P); else StartYudeng(P);
        }

        public bool StartYudeng(Actor A)
        {
            if (!A.Loadout.Yudeng || A.Dead || A.Gone || A.YudengOn || A.Phantom || Mode != GameMode.Fight) return false;
            if (A.YudengCd > 0) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "羽灯冷却 " + MathF.Ceiling(A.YudengCd) + "秒", "hurt"); A.NoManaT = Time; } return false; }
            if (A.Ling < A.MaxLing * YudengUpkeep * 2 * 3) { NoMana(A); return false; }      // 至少够维持 3 秒
            A.YudengOn = true; A.Phantoms.Clear();
            for (int i = 0; i < 2; i++) SpawnPhantom(A, i);
            if (A.IsPlayer) Events.Banner("羽灯", 1);
            Text(A.Chest, "羽灯", "stun"); Sfx("blink");
            return true;
        }

        Actor SpawnPhantom(Actor A, int i)
        {
            Vec3 fwd = FacingOf(A), side = new Vec3(fwd.Z, 0, -fwd.X); float s = i == 0 ? 1 : -1;
            Vec3 p = A.Pos + side * (1.6f * s) - fwd * .5f + new Vec3(0, A.Fly ? .5f : 1.3f, 0);
            var spec = new ActorSpec
            {
                Kind = PhantomKind, Name = "幻羽妖", Look = PhantomKind, Team = A.Team, Realm = A.Realm, Stage = 0, Evil = false, Fly = true, HbR = .55f, X = p.X, Y = p.Y, Z = p.Z,
                Loadout = new Loadout { Swords = 0, Orb = 0, Pofog = 0, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false, Blood = false },
                Ai = new AiState { Skill = .7f, Sense = true, CanFly = true, Want = 1.2f, AtkMin = 9, AtkMax = 9, WaveP = 0, BeamP = 0, PalmP = 0, DefP = 0, YudengP = 0 },
            };
            var ph = SpawnUnit(spec);
            ph.Summoner = A; ph.Sect = A.Sect;
            ph.MaxHp = MathF.Max(1, MathUtil.JsRound(ph.MaxHp * PhantomHpK)); ph.Hp = ph.MaxHp; ph.MaxQi = 0; ph.Qi = 0;      // 虚幻: 气血 20%, 无护体真气
            ph.Yaw = A.Yaw; ph.FyAng = i * MathF.PI; ph.MeleeCd = .4f + i * .35f;
            A.Phantoms.Add(ph);
            Burst(ph.Chest, 0x7fc8ff, 26, 5, .8f, .9f); Events.PhantomSpawn(ph);
            return ph;
        }

        /// <summary>关闭羽灯(再按 5 / 法力耗尽 / 主人倒下 / 离开战斗): 鸟妖消散。</summary>
        public void StopYudeng(Actor A)
        {
            foreach (var ph in A.Phantoms.ToArray()) DispelPhantom(ph, false);
            A.Phantoms.Clear();
            if (A.YudengOn) A.YudengCd = MathF.Max(A.YudengCd, 1f);
            A.YudengOn = false;
        }

        void DispelPhantom(Actor ph, bool shattered)
        {
            if (_fyRemove.Contains(ph)) return;
            ph.Dead = true; ph.Gone = true; ph.Hp = 0; ph.ShieldUp = false;
            Burst(ph.Chest, 0x7fc8ff, shattered ? 30 : 18, shattered ? 8 : 3, .9f, .8f);
            Events.PhantomFade(ph.Chest, shattered);
            _fyRemove.Add(ph);
            if (ph.Summoner != null) ph.Summoner.Phantoms.Remove(ph);
        }

        /// <summary>鸟妖被打散: 另一只继续; 全部被打散 → 羽灯冷却 10 秒。</summary>
        void ShatterPhantom(Actor ph)
        {
            var S = ph.Summoner; DispelPhantom(ph, true); Sfx("shatter");
            if (S != null && S.YudengOn && S.Phantoms.Count == 0)
            {
                S.YudengOn = false; S.YudengCd = MathF.Max(S.YudengCd, YudengBreakCd);
                if (S.IsPlayer) Events.Hint("鸟妖尽散 · 羽灯冷却 10 秒", 2f);
            }
        }

        void TickYudeng(Actor A, float dt)
        {
            if (A.YudengCd > 0) A.YudengCd = MathF.Max(0, A.YudengCd - dt);
            if (A.Phantom && A.FlKind == FlTroop.None)      // 符箓兵马另由 Sim.Fulu.cs 管
            {
                var S = A.Summoner; A.ShieldUp = false;      // 不能格挡
                if (A.Hp <= 0) { ShatterPhantom(A); return; }
                if (S.Dead || S.Gone || !S.YudengOn || Mode != GameMode.Fight || !Actors.Contains(S)) { DispelPhantom(A, false); if (S.Phantoms.Count == 0) S.YudengOn = false; }
                return;
            }
            for (int i = A.Phantoms.Count - 1; i >= 0; i--)
            {
                var ph = A.Phantoms[i];
                if (!Actors.Contains(ph)) { A.Phantoms.RemoveAt(i); continue; }      // 被外部清场(RemoveEnemies)
                if (ph.Dead && !_fyRemove.Contains(ph)) ShatterPhantom(ph);      // 罡风/建筑倒塌等直接 KillActor 的情况
            }
            if (!A.YudengOn) return;
            if (A.Phantoms.Count == 0) { A.YudengOn = false; return; }
            if (A.Dead || A.Gone || Mode != GameMode.Fight) { StopYudeng(A); return; }
            A.Ling -= A.MaxLing * YudengUpkeep * A.Phantoms.Count * dt;      // 每只每秒耗主人最大法力 1.5%
            if (A.Ling <= 0) { A.Ling = 0; StopYudeng(A); if (A.IsPlayer) Text(A.Chest, "羽灯熄灭", "hurt"); }
        }

        /// <summary>鸟妖扑咬: 贴身一口(不是飞行法宝); 被防御法宝挡下, 撞上精防直接碎。</summary>
        public void PhantomBite(Actor A, Actor B)
        {
            float dmg = T.Sword.Dmg * PhantomBiteK * A.St.Pow; Vec3 mp = (A.Chest + B.Chest) * .5f;
            A.Yaw = MathUtil.LookYaw(B.Pos.X - A.Pos.X, B.Pos.Z - A.Pos.Z);
            if (B.ShieldUp && GuardCovers(B, A))
            {
                var F = FabOf(B); var d = DefObjOf(B); bool perfect = F.Perfect && (B.ShieldT <= WinOf(B) || B.Grace > 0);
                B.NBlock++; if (B.DefKind == DefKind.Qi) B.Def.Qi.Pulse = .2f;
                if (perfect) { ParryOK(B, mp, "精防·斩碎"); ShatterPhantom(A); return; }
                Text(mp, "挡", "clash"); BlockSfx(B); B.Ling -= dmg * F.BlockK * CostK(d.Q) * .6f; BreakThrough(B, dmg * RealmDmgK(A, B) / MathF.Max(.1f, B.St.Pow), DefHit(B, d, F.WearN * .5f, A.St.Pow), A.Chest);
                Burst(mp, 0x7fc8ff, 8, 5, .3f, .4f);
                if (B.Ling < 0) { B.Ling = 0; ShieldBreak(B); }
                return;
            }
            if (HurtActor(B, dmg * RealmDmgK(A, B) / MathF.Max(.1f, B.St.Pow), A.Chest)) { Burst(B.Chest, 0x7fc8ff, 12, 7, .35f, .5f); if (B.IsPlayer) DoShake(.2f); }
            Sfx("swish");
        }

        /// <summary>鸟妖缠斗的目标: 主人锁定/当前目标 → 主人身边最近的真实敌人 → 最近的敌方鸟妖。</summary>
        public Actor PhantomTarget(Actor ph)
        {
            var M = ph.Summoner; if (M == null) return null;
            Actor t = M.IsPlayer ? M.Lock : M.Target;
            if (t != null && !t.Dead && !t.Gone && t.Team != ph.Team && t.Chest.DistanceSq(M.Chest) < 50 * 50) return t;
            Actor best = null, bestPh = null; float bd = 40 * 40, bp = 40 * 40;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Dead || B.Gone || B.Team == ph.Team) continue;
                float d = B.Chest.DistanceSq(M.Chest);
                if (B.Phantom) { if (d < bp) { bp = d; bestPh = B; } } else if (d < bd) { bd = d; best = B; }
            }
            return best ?? bestPh;
        }
    }

    public static partial class AiBrain
    {
        /// <summary>风雨楼/羽灯 AI: 鸟妖完全接管(缠斗); 带飘摇/幽冥刺/羽灯的邪修在这里用技能, 其余仍走通用 AI(返回 false)。</summary>
        static bool AiFengyu(Actor A, float dt, IWorldView w, IActorActions act, ref InputFrame fr)
        {
            var S = w as Sim; if (S == null) return false;
            if (A.Phantom) { PhantomThink(A, dt, S, ref fr); return true; }
            var L = A.Loadout; if (!(L.Piaoyao || L.Youming || L.Yudeng)) return false;
            var ai = A.Ai; var rng = w.Rng; var T2 = A.Target; float sk = ai.Skill;
            // —— 羽灯: 交战且法力 >50% 按 YudengP 开启; 法力 <20% 关闭 ——
            if (L.Yudeng)
            {
                if (A.YudengOn && A.Ling < A.MaxLing * .2f) S.StopYudeng(A);
                else if (!A.YudengOn && A.YudengCd <= 0 && T2 != null && !T2.Dead && A.Ling > A.MaxLing * .5f)
                {
                    A.FyAiYudengT -= dt;
                    if (A.FyAiYudengT <= 0) { A.FyAiYudengT = 1.5f; if (T2.Chest.DistanceTo(A.Chest) < 40 && rng.Next() < ai.YudengP) S.StartYudeng(A); }
                }
            }
            // —— 幽冥刺: 目标血量高、8~25 米、法力足够 → 蓄力; 悬浮后择机(带提前量)发射 ——
            if (L.Youming)
            {
                if (A.YoumingSt == 1) { ai.AtkT = MathF.Max(ai.AtkT, .4f); ai.BurstN = 0; }      // 蓄力: 不分心出手, 留住法力
                else if (A.YoumingSt == 2)
                {
                    ai.AtkT = MathF.Max(ai.AtkT, .4f); ai.BurstN = 0; A.FyAiFireT -= dt;
                    bool ok = T2 != null && !T2.Dead && !T2.Hid; float d = ok ? A.Chest.DistanceTo(T2.Chest) : 999;
                    bool mk = ok && S.PanshuOn(A, T2);      // 判书: 被标记的目标远也打
                    if (ok && d < (mk ? 90 : 32) && (A.FyAiFireT <= 0 || A.YoumingT > Sim.YoumingHoverT - .7f))
                    {
                        float tt = d / (Sim.YoumingSpeed * A.St.Wspd);
                        Vec3 lead = T2.Chest + T2.Vel * (tt * (.5f + .5f * sk));
                        lead.X += rng.Range(-1, 1) * (1 - sk) * 1.2f; lead.Y += rng.Range(-1, 1) * (1 - sk) * .6f;
                        if (A.Lock != T2 && S.SenseSees(A, T2) && !Sim.ZhefuHides(A, T2) && !A.Dry && A.Ling > 0) { A.Lock = T2; ai.LockT = 0; fr.LockOn = true; }      // 有神识: 出手前锁定目标, 让幽冥刺追踪
                        S.FireYouming(A, lead);
                    }
                }
                else if (A.YoumingCd <= 0 && T2 != null && !T2.Dead && !T2.Hid && !T2.Phantom && A.Stagger <= 0 && A.CtlW == null)
                {
                    A.FyAiYoumingT -= dt;
                    if (A.FyAiYoumingT <= 0)
                    {
                        A.FyAiYoumingT = .8f; float d = A.Chest.DistanceTo(T2.Chest);
                        if (d >= 8 && d <= (S.PanshuOn(A, T2) ? 70 : 25) && T2.Hp >= T2.MaxHp * .5f && A.Ling >= A.MaxLing * (Sim.YoumingCostK + .12f) && rng.Next() < .5f)
                            if (S.StartYoumingCharge(A)) A.FyAiFireT = rng.Range(.15f, 1.2f);
                    }
                }
            }
            // —— 飘摇: 躲来剑 / 贴近目标 ——
            if (L.Piaoyao && A.PiaoT <= 0 && A.PiaoCd <= 0 && A.MoveLockT <= 0 && A.Stagger <= 0 && A.Ling > 12 && T2 != null && !T2.Dead)
            {
                A.FyAiPiaoT -= dt;
                if (A.FyAiPiaoT <= 0)
                {
                    A.FyAiPiaoT = .2f;
                    Threat th = null; for (int i = 0; i < A.NThr && i < A.Threats.Count; i++) { var t = A.Threats[i]; if (!t.Blind && t.Eta < .5f && t.Eta > .04f) { th = t; break; } }
                    Vec3 to = T2.Chest - A.Chest; float d = to.Length; Vec3 toN = d > 1e-3f ? to / d : new Vec3(0, 0, 1);
                    if (th != null && !A.ShieldUp && rng.Next() < .3f + .45f * sk)
                    {
                        float side = rng.Next() < .5f ? 1 : -1; Vec3 perp = new Vec3(-th.W.Dir.Z, 0, th.W.Dir.X) * side;
                        Vec3 dir = (perp + toN * .6f).Normalized();
                        if (S.StartPiaoyao(A, dir, Sim.PiaoDist)) fr.Blink = true;
                    }
                    else if (d > 16 && rng.Next() < .3f)
                    { if (S.StartPiaoyao(A, toN, MathF.Min(Sim.PiaoDist, d - 8))) fr.Blink = true; }
                }
            }
            return false;
        }

        /// <summary>鸟妖: 扑向主人的目标, 绕身盘旋、贴身扑咬; 没有目标就伴飞主人。不格挡、不躲。</summary>
        static void PhantomThink(Actor A, float dt, Sim S, ref InputFrame fr)
        {
            var M = A.Summoner; Vec3 mv = Vec3.Zero; A.ShieldUp = false; A.WantLand = false;
            if (!A.Fly && A.St.CanFly) { A.Fly = true; A.OnGround = false; }
            var T2 = S.PhantomTarget(A); A.Target = T2;
            if (T2 != null)
            {
                A.FyAng += dt * 1.7f;
                Vec3 slot = T2.Pos + new Vec3(MathF.Cos(A.FyAng) * 1.25f, 1.0f + .35f * MathF.Sin(A.FyAng * 1.7f), MathF.Sin(A.FyAng) * 1.25f);
                Vec3 d = slot - A.Pos; float dl = d.Length;
                if (dl > .05f) mv = d / dl * MathUtil.Clamp(dl / 1.5f, .25f, 1f);
                A.WantDash = dl > 6;
                Vec3 ad = T2.Pos - A.Pos; A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(ad.X, ad.Z), 1 - MathF.Exp(-dt * 10));
                if (A.MeleeCd <= 0 && A.Stagger <= 0 && S.HbDist(A, T2) < 1.5f) { S.PhantomBite(A, T2); A.MeleeCd = Sim.PhantomBiteCd * S.Rng.Range(.85f, 1.15f); fr.Melee = true; }
            }
            else if (M != null)
            {
                A.FyAng += dt * .8f;
                Vec3 slot = M.Pos + new Vec3(MathF.Cos(A.FyAng) * 1.8f, 1.7f, MathF.Sin(A.FyAng) * 1.8f);
                Vec3 d = slot - A.Pos; float dl = d.Length;
                if (dl > .05f) mv = d / dl * MathUtil.Clamp(dl / 2f, .2f, 1f);
                A.WantDash = dl > 8; A.Yaw = MathUtil.AngLerp(A.Yaw, M.Yaw, 1 - MathF.Exp(-dt * 4));
            }
            if (mv.LengthSq > 1) mv = mv.Normalized();
            A.Mv = mv; fr.Move = mv; fr.Dash = A.WantDash; fr.WantLand = false;
        }
    }
}
