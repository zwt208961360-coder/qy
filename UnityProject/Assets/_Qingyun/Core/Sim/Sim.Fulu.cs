using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>符箓门派召来的兵马种类(None = 不是兵马)。</summary>
    public enum FlTroop : byte { None, Shield, Thunder, Bone }

    /// <summary>
    /// 符箓两派(龙虎坛 / 冥约会)的数值表。规则在 Sim.Fulu.cs, AI 在 AiBrain.Fulu.cs, 说明见 Docs/SETTINGS_符箓门派.md。
    /// 兵马不是修士: 气血 = 召唤者境界的基础气血 × HpK(同境界同样多, 不吃心法/小境界), 伤害 = 飞剑基础伤害 × DmgK × 境界伤害倍率(与修士同一条公式),
    /// 没有护体真气、不能格挡、不算胜负、不能被锁定; 修士 AI 只在兵马扑到 6 米内时才拿它当目标(同羽灯鸟妖)。兵马只和修士、敌方兵马交手, 不碰凡人兵。
    /// </summary>
    public static class FuluTune
    {
        // —— 龙虎坛 · 都功印·召将: 站定 1.2 秒盖印立坛, 兵马在坛前成阵 ——
        public const float SummonCost = 30, SummonCast = 1.2f, SummonCd = 26, SummonDur = 24;
        /// <summary>守坛之戒: 施法者离坛(水平)超过 AltarLeash 米累计 AltarLeaveT 秒 = 犯戒, 兵马当场散去, 召将冷却再加 BreachCd 秒。</summary>
        public const float AltarLeash = 22, AltarLeaveT = 2f, BreachCd = 12;
        /// <summary>天兵/雷将只在坛周 TroopLeash 米内接敌, 不追逃兵。</summary>
        public const float TroopLeash = 18;
        // —— 冥约会 · 黄铜瓶·立契: 先付定金, 契满结账 ——
        /// <summary>定金(法力) / 开瓶读条 / 冷却 / 契期 / 欠债 = 最大法力 × PactDebtK / 主人死后骨卒乱咬秒数 / 勾魂得手回的法力。</summary>
        public const float PactDown = 10, PactCast = .3f, PactCd = 24, PactDur = 15, PactDebtK = .3f, RiotT = 4, MarkGain = 15;
        // —— 五雷符(龙虎坛): 指定一名敌人, 预警 .6 秒后落雷; 同时是「令」: 兵马集火此人 ——
        public const float WuleiCost = 16, WuleiCd = 4.5f, WuleiRange = 40, WuleiWarn = .6f, WuleiR = 2.2f, WuleiDmgK = 2f, OrderT = 6;
        // —— 勾魂符(冥约会): 追踪符纸, 命中挂「勾魂」 ——
        public const float GouhunCost = 10, GouhunCd = 7, GouhunRange = 35, GouhunSpeed = 45, GouhunTurn = 3f, GouhunLife = 1.4f, GouhunDmgK = .7f, MarkT = 8, MarkBiteK = 1.3f;
        /// <summary>阳雷克阴兵: 雷(五雷符、掌心雷)打骨卒 ×1.5。</summary>
        public const float YangVsYinK = 1.5f;
        /// <summary>一个施法者同时在场的兵马上限(实际: 龙虎坛 3~5, 冥约会 4~6)。</summary>
        public const int MaxTroops = 6;

        public struct TroopSpec { public string Name, Look; public float HpK, DmgK, Cd, Reach, SpdK, HbR, FrontK, Range, Warn, R; }
        /// <summary>天兵·盾: 前排举盾, 正面(±70°)受伤 ×FrontK; 戟 1.8 米。</summary>
        public static readonly TroopSpec Shield = new TroopSpec { Name = "天兵", Look = "fl_shield", HpK = .4f, DmgK = .7f, Cd = 1.4f, Reach = 1.8f, SpdK = .7f, HbR = .45f, FrontK = .4f };
        /// <summary>雷将: 后排放掌心雷(预警 .8 秒, 半径 1.6, 射程 24)。</summary>
        public static readonly TroopSpec Thunder = new TroopSpec { Name = "雷将", Look = "fl_thunder", HpK = .3f, DmgK = .8f, Cd = 3.5f, Range = 24, SpdK = .7f, HbR = .42f, FrontK = 1, Warn = .8f, R = 1.6f };
        /// <summary>骨卒: 快, 一碰就散, 专咬气血比例最低的人。</summary>
        public static readonly TroopSpec Bone = new TroopSpec { Name = "骨卒", Look = "fl_bone", HpK = .2f, DmgK = .5f, Cd = 1.0f, Reach = 1.4f, SpdK = 1.25f, HbR = .38f, FrontK = 1 };
        public static TroopSpec Of(FlTroop k) => k == FlTroop.Shield ? Shield : k == FlTroop.Thunder ? Thunder : Bone;

        /// <summary>龙虎坛兵马数按盟威箓层数: 1~2 层 2 盾 1 雷, 3 层 2 盾 2 雷, 4 层起 3 盾 2 雷(没修盟威箓的按 1 层)。</summary>
        public static void LonghuCount(int lv, out int shields, out int thunders) { shields = lv >= 4 ? 3 : 2; thunders = lv >= 3 ? 2 : 1; }
        /// <summary>冥约会骨卒数按冥契层数: 1~2 层 4 只, 3 层 5 只, 4 层起 6 只。</summary>
        public static int BoneCount(int lv) => lv >= 4 ? 6 : lv >= 3 ? 5 : 4;
    }

    public partial class Loadout
    {
        /// <summary>龙虎坛: 都功印·召将(不占位) / 五雷符(神通)。冥约会: 黄铜瓶·立契(不占位) / 勾魂符(神通)。</summary>
        public bool Zhaojiang, Wulei, Liqi, Gouhun;
    }

    public partial class Actor
    {
        // ---- 兵马自己 ----
        /// <summary>非 None = 我是符箓召来的兵马(Summoner = 施法者)。</summary>
        public FlTroop FlKind;
        public float FlAtkCd, FlPickT, FlRiotT, FlAng; public int FlSlot, FlSlotN;
        // ---- 施法者 ----
        public readonly List<Actor> FlTroops = new List<Actor>();
        public float FlSummonCd, FlCastT, FlTalCd, FlLeaveT, FlAltarT, FlPactT, FlDebt, FlOrderT, FlMarkT, FlAiT, FlChkT;
        public bool FlAltarOn; public Vec3 FlAltar; public Actor FlOrder, FlMark;
    }

    public partial class Sim
    {
        public const string FlTroopKind = "fulu_troop";
        public static bool IsFuluTroop(Actor a) => a != null && a.FlKind != FlTroop.None;
        /// <summary>符箓的目标: 活着的修士(不是幻影/兵马/凡人兵)。</summary>
        public static bool FuluFoe(Actor B) => B != null && !B.Dead && !B.Gone && !B.Phantom && B.Realm > 0 && !IsMortalSoldier(B);

        class FlShot { public byte Kind; public Vec3 P, V; public float T, R, Dmg, TrailT; public Actor Owner, Caster, Tgt; public Team Team; }
        readonly List<Actor> _flCasters = new List<Actor>(), _flRemove = new List<Actor>();
        readonly List<FlShot> _flShots = new List<FlShot>();
        /// <summary>测试/HUD 用: 当前飞着或在预警的符/雷数。</summary>
        public int FuluShotCount => _flShots.Count;

        void FlTrack(Actor A) { if (!_flCasters.Contains(A)) _flCasters.Add(A); }

        // ================= 按键(玩家与 AI 同一套) =================
        /// <summary>「[」: 龙虎坛 召将 / 冥约会 立契(契期内再按 = 收兵结账)。</summary>
        public void KeyFuluSummon(Actor P)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P.Dead) return;
            var L = P.Loadout;
            if (L.Liqi) { if (P.FlPactT > 0) FuluSettle(P, "收兵"); else StartPact(P); }
            else if (L.Zhaojiang) StartSummon(P);
            else Text(P.Chest, "未装备召兵之符", "hurt");
        }

        /// <summary>「]」: 五雷符 / 勾魂符, 打锁定目标; 没锁定时打准星前方最近的敌方修士。</summary>
        public void KeyFuluTalisman(Actor P)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P.Dead) return;
            var L = P.Loadout; if (!L.Wulei && !L.Gouhun) { Text(P.Chest, "未装备符", "hurt"); return; }
            var t = TalismanTarget(P, L.Wulei ? FuluTune.WuleiRange : FuluTune.GouhunRange);
            if (L.Wulei) CastWulei(P, t); else CastGouhun(P, t);
        }

        Actor TalismanTarget(Actor P, float range)
        {
            if (P.Lock != null && LockValid(P, P.Lock) && FuluFoe(P.Lock)) return P.Lock;
            Vec3 aim = P.AimDir; Actor best = null; float bs = 1e9f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Team == P.Team || B.Hid || !FuluFoe(B)) continue;
                Vec3 d = B.Chest - P.Chest; float l = d.Length; if (l > range || l < .1f) continue;
                float c = d.Dot(aim) / l; if (c < .9f) continue;
                float sc = l * (2 - c); if (sc < bs) { bs = sc; best = B; }
            }
            return best;
        }

        bool FlCdText(Actor A, float cd, string what)
        {
            if (cd <= 0) return false;
            if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, what + "冷却 " + MathF.Ceiling(cd) + "秒", "hurt"); A.NoManaT = Time; }
            return true;
        }

        // ================= 龙虎坛 · 召将 =================
        public bool StartSummon(Actor A)
        {
            if (!A.Loadout.Zhaojiang || A.Dead || A.Gone || A.Phantom || Mode != GameMode.Fight || A.FlCastT > 0) return false;
            if (A.FlAltarOn) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "坛已立", "hurt"); A.NoManaT = Time; } return false; }
            if (FlCdText(A, A.FlSummonCd, "召将")) return false;
            if (A.Stagger > 0 || A.CtlW != null) return false;
            if (A.Ling < FuluTune.SummonCost) { NoMana(A); return false; }
            A.Ling -= FuluTune.SummonCost; A.FlCastT = FuluTune.SummonCast; A.RootT = MathF.Max(A.RootT, FuluTune.SummonCast);
            FlTrack(A); Text(A.Chest, "都功印·立坛", "stun"); Sfx("cue"); Events.FuluCast(A, 0);
            return true;
        }

        void PlantAltar(Actor A)
        {
            A.FlAltarOn = true; A.FlAltar = A.Pos; A.FlAltarT = FuluTune.SummonDur; A.FlSummonCd = FuluTune.SummonCd; A.FlLeaveT = 0;
            FuluTune.LonghuCount(GongfaLv(A, "mengwei"), out int ns, out int nt);
            for (int i = 0; i < ns; i++) SpawnTroop(A, FlTroop.Shield, i, ns);
            for (int i = 0; i < nt; i++) SpawnTroop(A, FlTroop.Thunder, i, nt);
            Burst(A.Pos + new Vec3(0, .3f, 0), 0xffd860, 30, 6, .8f, .9f); Sfx("blink");
            Events.FuluAltar(A, true);
            if (A.IsPlayer) Events.Banner("五营兵马", 1);
        }

        /// <summary>收坛: breach = 犯戒(冷却加罚)。</summary>
        void EndAltar(Actor A, bool breach)
        {
            if (!A.FlAltarOn) return;
            A.FlAltarOn = false; A.FlAltarT = 0; A.FlOrder = null; A.FlOrderT = 0;
            for (int i = A.FlTroops.Count - 1; i >= 0; i--) FlDisperse(A.FlTroops[i], false);
            if (breach) { A.FlSummonCd += FuluTune.BreachCd; Text(A.Chest, "离坛犯戒·兵马散", "hurt"); if (A.IsPlayer) Events.Hint("离坛太远, 兵马散了 · 召将冷却 +" + (int)FuluTune.BreachCd + " 秒", 2f); }
            Events.FuluAltar(A, false);
        }

        // ================= 冥约会 · 立契 =================
        public bool StartPact(Actor A)
        {
            if (!A.Loadout.Liqi || A.Dead || A.Gone || A.Phantom || Mode != GameMode.Fight || A.FlCastT > 0 || A.FlPactT > 0) return false;
            if (FlCdText(A, A.FlSummonCd, "立契")) return false;
            if (A.Stagger > 0 || A.CtlW != null) return false;
            if (A.Ling < FuluTune.PactDown) { NoMana(A); return false; }
            A.Ling -= FuluTune.PactDown; A.FlCastT = FuluTune.PactCast;
            FlTrack(A); Sfx("cue"); Events.FuluCast(A, 1);
            return true;
        }

        void OpenPact(Actor A)
        {
            A.FlPactT = FuluTune.PactDur; A.FlSummonCd = FuluTune.PactCd; A.FlDebt = MathF.Round(A.MaxLing * FuluTune.PactDebtK);
            int n = FuluTune.BoneCount(GongfaLv(A, "mingqi"));
            for (int i = 0; i < n; i++) SpawnTroop(A, FlTroop.Bone, i, n);
            Text(A.Chest, "立契 · 欠 " + (int)A.FlDebt, "stun"); Burst(A.Chest, 0xb8c8a0, 30, 7, .8f, .8f); Sfx("blink");
            if (A.IsPlayer) Events.Banner("骨军", 1);
        }

        /// <summary>契满 / 收兵 / 骨卒尽散: 结账。欠的先从法力里扣, 法力不够的骨军反咬主人(扣气血, 不致死: 至少留 1 点)。</summary>
        public void FuluSettle(Actor A, string why)
        {
            if (A.FlPactT <= 0 && A.FlDebt <= 0) return;
            float d = MathF.Max(0, A.FlDebt); A.FlDebt = 0; A.FlPactT = 0;
            for (int i = A.FlTroops.Count - 1; i >= 0; i--) FlDisperse(A.FlTroops[i], false);
            if (A.Dead) return;
            if (d <= 0) { Text(A.Chest, why + " · 契清", "stun"); return; }
            float pay = MathF.Min(MathF.Max(0, A.Ling), d); A.Ling -= pay; d -= pay;
            if (d > 0)
            {
                float hp = MathF.Min(d, A.Hp - 1);
                if (hp > 0) { A.Hp -= hp; Text(A.Chest, "骨军收债 -" + (int)MathUtil.JsRound(hp), "hurt"); Burst(A.Chest, 0xb8c8a0, 24, 6, .5f, .6f); Sfx("hurt"); if (A.IsPlayer) DoShake(.35f); }
            }
            else Text(A.Chest, why + " · 付契 " + (int)MathUtil.JsRound(pay) + " 法力", "qi");
        }

        // ================= 兵马 =================
        Actor SpawnTroop(Actor A, FlTroop kind, int i, int n)
        {
            var sp = FuluTune.Of(kind);
            Vec3 fwd = FacingOf(A), side = new Vec3(fwd.Z, 0, -fwd.X); float off = (i - (n - 1) * .5f) * 1.7f;
            Vec3 p = kind == FlTroop.Bone ? A.Pos + new Vec3(MathF.Cos(i * 6.283f / n) * 1.6f, 1.2f, MathF.Sin(i * 6.283f / n) * 1.6f)
                : A.Pos + fwd * (kind == FlTroop.Shield ? 2.4f : -1.4f) + side * off + new Vec3(0, .2f, 0);
            var spec = new ActorSpec
            {
                Kind = FlTroopKind, Name = sp.Name, Look = sp.Look, Team = A.Team, Realm = A.Realm, Stage = 0, Evil = A.Evil, Fly = true, HbR = sp.HbR,
                X = p.X, Y = p.Y, Z = p.Z, Loadout = Gear.Empty(),
            };
            var t = SpawnUnit(spec); t.Ai = null;      // 不走 AiBrain: 由 FuluDrive 驱动
            t.Summoner = A; t.FlKind = kind; t.Sect = A.Sect; t.FlSlot = i; t.FlSlotN = n; t.FlAng = i * 6.283f / n;
            int r = Math.Max(0, Math.Min(T.REALMS.Count - 1, A.Realm));
            t.MaxHp = MathF.Max(1, MathUtil.JsRound(T.REALMS[r].Hp * sp.HpK)); t.Hp = t.MaxHp; t.MaxQi = 0; t.Qi = 0; t.MaxLing = 0; t.Ling = 0;
            t.Yaw = A.Yaw; t.FlAtkCd = .4f + Rng.Next() * .6f;
            A.FlTroops.Add(t);
            Burst(t.Chest, kind == FlTroop.Bone ? 0xb8c8a0 : 0xffd860, 14, 4, .6f, .7f);
            return t;
        }

        /// <summary>兵马散去(被打散 / 收兵 / 犯戒): 当场标死, 下一帧从场上清掉。</summary>
        void FlDisperse(Actor t, bool shattered)
        {
            if (t == null || _flRemove.Contains(t)) return;
            t.Dead = true; t.Gone = true; t.Hp = 0; t.ShieldUp = false; t.Target = null;
            Burst(t.Chest, t.FlKind == FlTroop.Bone ? 0xb8c8a0 : 0xffd860, shattered ? 18 : 10, shattered ? 6 : 3, .6f, .6f);
            if (shattered) Sfx("shatter");
            _flRemove.Add(t);
            t.Summoner?.FlTroops.Remove(t);
        }

        /// <summary>伤害钩子(Sim.Hooks.cs, 在 FengyuDamage 之后): 天兵正面举盾减伤; 兵马致命一击直接散去(不走 KillActor, 不算击杀)。</summary>
        float FuluDamage(Actor B, float dmg, Vec3 from)
        {
            if (dmg <= 0 || B.FlKind == FlTroop.None) return dmg;
            if (B.FlKind == FlTroop.Shield)
            {
                Vec3 to = from - B.Chest; to.Y = 0; float l = to.Length;
                if (l > .05f && FacingOf(B).Dot(to / l) > .34f) dmg *= FuluTune.Shield.FrontK;
            }
            if (dmg >= B.Hp) { Text(B.Chest, B.FlKind == FlTroop.Bone ? "骨散" : "兵散", "stun"); FlDisperse(B, true); return 0; }
            return dmg;
        }

        /// <summary>UpdateEnemies 钩子: 兵马不走 AiBrain, 在这里决策并移动。返回 true = 已处理。</summary>
        bool FuluDrive(Actor A, float dt)
        {
            if (A.FlKind == FlTroop.None) return false;
            FlTroopStep(A, dt);
            MoveActor(A, A.Mv, false, dt);
            return true;
        }

        /// <summary>UpdateEnemies 钩子(AiBrain.Think 之后): 立了坛的 AI 不离坛太远(守坛之戒, 规则与玩家相同, 这里只是 AI 的走位)。</summary>
        void FuluSteer(Actor A)
        {
            if (!A.FlAltarOn || A.Ai == null || A.IsPlayer) return;
            Vec3 d = A.FlAltar - A.Pos; d.Y = 0; float l = d.Length, keep = FuluTune.AltarLeash * .6f;
            if (l <= keep) return;
            float k = MathUtil.Clamp((l - keep) / 5f, 0, 1); Vec3 back = d / l;
            A.Mv = new Vec3(MathUtil.Lerp(A.Mv.X, back.X, k), A.Mv.Y, MathUtil.Lerp(A.Mv.Z, back.Z, k));
            if (k > .5f) A.WantDash = false;
        }

        static Vec3 Flat(Vec3 v) { v.Y = 0; float l = v.Length; return l > 1e-4f ? v / l : Vec3.Zero; }

        /// <summary>坛的朝向: 坛 → 令所指 / 施法者的目标; 都没有就用施法者朝向。</summary>
        Vec3 AltarFront(Actor M)
        {
            Actor f = M.FlOrderT > 0 && M.FlOrder != null && !M.FlOrder.Dead ? M.FlOrder : M.IsPlayer ? M.Lock : M.Target;
            Vec3 d = f != null && !f.Dead ? Flat(f.Pos - M.FlAltar) : Vec3.Zero;
            return d.LengthSq > .5f ? d : FacingOf(M);
        }

        void FlTroopStep(Actor A, float dt)
        {
            var M = A.Summoner; var sp = FuluTune.Of(A.FlKind); A.ShieldUp = false; A.WantLand = false; A.WantDash = false;
            if (!A.Fly) { A.Fly = true; A.OnGround = false; }
            if (A.FlAtkCd > 0) A.FlAtkCd -= dt;
            bool riot = A.FlRiotT > 0;
            if (riot) { A.FlRiotT -= dt; if (A.FlRiotT <= 0) { FlDisperse(A, true); A.Mv = Vec3.Zero; return; } }
            bool bound = riot || (M != null && (A.FlKind == FlTroop.Bone ? M.FlPactT > 0 : M.FlAltarOn));      // 契还在 / 坛还在
            if (!bound) { FlDisperse(A, false); A.Mv = Vec3.Zero; return; }
            A.FlPickT -= dt;
            if (A.FlPickT <= 0 || A.Target == null || A.Target.Dead || A.Target.Gone) { A.FlPickT = .4f + Rng.Next() * .25f; A.Target = FlPick(A, M, riot); }
            var T2 = A.Target; Vec3 goal; Vec3 mv = Vec3.Zero;
            if (A.FlKind == FlTroop.Bone)
            {
                if (T2 != null)
                {
                    A.FlAng += dt * 2.2f;
                    goal = T2.Pos + new Vec3(MathF.Cos(A.FlAng) * 1.1f, .9f, MathF.Sin(A.FlAng) * 1.1f);
                    if (A.FlAtkCd <= 0 && A.Stagger <= 0 && HbDist(A, T2) < sp.Reach) { FlMelee(A, T2, sp); A.FlAtkCd = sp.Cd * Rng.Range(.85f, 1.15f); }
                }
                else if (!M.Dead) { A.FlAng += dt * .9f; goal = M.Pos + new Vec3(MathF.Cos(A.FlAng) * 2.2f, 1.6f, MathF.Sin(A.FlAng) * 2.2f); }
                else goal = A.Pos;
            }
            else
            {
                Vec3 C = M.FlAltar, fwd = AltarFront(M), side = new Vec3(fwd.Z, 0, -fwd.X);
                float off = (A.FlSlot - (A.FlSlotN - 1) * .5f) * 1.7f;
                Vec3 slot = C + fwd * (A.FlKind == FlTroop.Shield ? 2.4f : -1.4f) + side * off;
                if (A.FlKind == FlTroop.Shield)
                {
                    if (T2 != null)
                    {
                        Vec3 dir = Flat(T2.Pos - A.Pos); goal = T2.Pos - dir * 1.3f + side * (off * .4f); goal.Y = T2.Pos.Y;
                        Vec3 rel = goal - C; rel.Y = 0; float rl = rel.Length; if (rl > FuluTune.TroopLeash) { goal.X = C.X + rel.X / rl * FuluTune.TroopLeash; goal.Z = C.Z + rel.Z / rl * FuluTune.TroopLeash; }
                        if (A.FlAtkCd <= 0 && A.Stagger <= 0 && HbDist(A, T2) < sp.Reach) { FlMelee(A, T2, sp); A.FlAtkCd = sp.Cd * Rng.Range(.9f, 1.1f); }
                    }
                    else goal = slot;
                }
                else
                {
                    goal = slot;
                    if (T2 != null)
                    {
                        float d = A.Chest.DistanceTo(T2.Chest);
                        goal.Y = MathF.Max(C.Y, T2.Pos.Y - 2f);
                        if (A.FlAtkCd <= 0 && A.Stagger <= 0 && d <= sp.Range) { FlBolt(A, M, T2, 1, sp.Warn, sp.R, T.Sword.Dmg * sp.DmgK); A.FlAtkCd = sp.Cd * Rng.Range(.9f, 1.15f); }
                    }
                }
            }
            Vec3 g = goal - A.Pos; float gl = g.Length;
            if (gl > .05f) mv = g / gl * (MathUtil.Clamp(gl / 1.5f, .2f, 1f) * sp.SpdK);
            A.Mv = mv;
            Vec3 face = T2 != null ? T2.Pos - A.Pos : A.FlKind == FlTroop.Bone || M == null ? g : AltarFront(M);
            if (face.X * face.X + face.Z * face.Z > .01f) A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(face.X, face.Z), 1 - MathF.Exp(-dt * 8));
        }

        /// <summary>
        /// 兵马的目标(每 .4~.65 秒重选): 令(五雷符所指) / 勾魂所指优先; 天兵、雷将只认坛周的、近的先打(修士优先于兵马);
        /// 骨卒专咬气血比例最低的(主人 30 米内)。乱咬(主人死后): 身边 12 米内谁都咬, 不分敌我。
        /// </summary>
        Actor FlPick(Actor A, Actor M, bool riot)
        {
            bool bone = A.FlKind == FlTroop.Bone;
            Vec3 C = bone ? (M != null && !M.Dead && !riot ? M.Chest : A.Chest) : M.FlAltar;
            float R = riot ? 12f : bone ? 30f : A.FlKind == FlTroop.Shield ? FuluTune.TroopLeash + 3 : FuluTune.TroopLeash + FuluTune.Thunder.Range * .5f;
            if (!riot && M != null)
            {
                Actor f = !bone && M.FlOrderT > 0 ? M.FlOrder : bone && M.FlMarkT > 0 ? M.FlMark : null;
                if (f != null && f.Team != A.Team && FuluFoe(f) && !f.Hid && (f.Chest - C).LengthSq < R * R) return f;
            }
            Actor best = null; float bs = 1e9f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B == A || B.Dead || B.Gone || B.Hid) continue;
                bool troop = B.FlKind != FlTroop.None;
                if (riot) { if (B == M || (troop && B.Summoner == M)) continue; }
                else if (B.Team == A.Team) continue;
                if (!troop && !FuluFoe(B)) continue;
                float d2 = (B.Chest - C).LengthSq; if (d2 > R * R) continue;
                float sc = bone ? (troop ? 1.5f : B.Hp / MathF.Max(1, B.MaxHp)) + MathF.Sqrt(d2) * .01f
                    : (B.Chest - A.Chest).Length + (troop ? 3 : 0);
                if (sc < bs) { bs = sc; best = B; }
            }
            return best;
        }

        /// <summary>防御法宝挡符箓/兵马: facing = 要朝向来源(戟/咬/勾魂符); 雷从头顶落, 举着就挡。返回 true = 挡下(余势照常破防)。</summary>
        bool FlBlocked(Actor B, Actor src, float baseDmg, float raw, Vec3 at, bool facing, bool canPerfect)
        {
            if (!B.ShieldUp || B.Dead || B.FlKind != FlTroop.None) return false;
            if (facing && src != null && !GuardCovers(B, src)) return false;
            var F = FabOf(B); var d = DefObjOf(B); B.NBlock++; if (B.DefKind == DefKind.Qi) B.Def.Qi.Pulse = .2f;
            if (canPerfect && F.Perfect && (B.ShieldT <= WinOf(B) || B.Grace > 0))
            {
                ParryOK(B, at, "精防");
                if (src != null && src.FlKind == FlTroop.Bone) FlDisperse(src, true); else if (src != null && src.FlKind != FlTroop.None) { src.Stagger = MathF.Max(src.Stagger, .8f); src.FlAtkCd += 1f; }
                return true;
            }
            Text(at, "挡", "clash"); BlockSfx(B); B.Ling -= baseDmg * F.BlockK * CostK(d.Q) * .6f;
            BreakThrough(B, raw, DefHit(B, d, F.WearN * .5f, src != null ? MathF.Max(.1f, src.St.Pow) : 1), at);
            if (B.Ling < 0) { B.Ling = 0; ShieldBreak(B); }
            return true;
        }

        /// <summary>天兵出戟 / 骨卒扑咬(贴身一下, 不是飞行法宝)。骨卒造成的伤害抵欠债; 咬死修士 = 契成, 欠债清零。</summary>
        void FlMelee(Actor A, Actor B, FuluTune.TroopSpec sp)
        {
            var M = A.Summoner; float k = sp.DmgK;
            if (A.FlKind == FlTroop.Bone && M != null && M.FlMark == B && M.FlMarkT > 0) k *= FuluTune.MarkBiteK;
            float baseD = T.Sword.Dmg * k, raw = baseD * RealmDmgK(A, B) / MathF.Max(.1f, B.St.Pow); Vec3 mp = (A.Chest + B.Chest) * .5f;
            A.Yaw = MathUtil.LookYaw(B.Pos.X - A.Pos.X, B.Pos.Z - A.Pos.Z);
            Sfx(A.FlKind == FlTroop.Bone ? "swish" : "slash");
            if (FlBlocked(B, A, baseD, raw, mp, true, true)) return;
            bool cult = !IsFuluTroop(B);
            if (!HurtActor(B, raw, A.Chest)) return;
            Burst(B.Chest, A.FlKind == FlTroop.Bone ? 0xb8c8a0 : 0xffd860, 8, 5, .3f, .4f);
            if (A.FlKind == FlTroop.Bone && M != null && M.FlPactT > 0 && A.FlRiotT <= 0)
            {
                M.FlDebt = MathF.Max(0, M.FlDebt - raw);
                if (cult && B.Dead && M.FlDebt > 0) { M.FlDebt = 0; Text(M.Chest, "契成 · 债清", "stun"); }
            }
        }

        // ================= 符 =================
        public bool CastWulei(Actor A, Actor tgt)
        {
            if (!A.Loadout.Wulei || A.Dead || A.Gone || A.Phantom || Mode != GameMode.Fight || A.FlCastT > 0) return false;
            if (FlCdText(A, A.FlTalCd, "五雷符")) return false;
            if (!FuluFoe(tgt) || tgt.Team == A.Team) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "无目标", "hurt"); A.NoManaT = Time; } return false; }
            if (tgt.Chest.DistanceSq(A.Chest) > FuluTune.WuleiRange * FuluTune.WuleiRange) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "太远", "hurt"); A.NoManaT = Time; } return false; }
            if (A.Ling < FuluTune.WuleiCost) { NoMana(A); return false; }
            A.Ling -= FuluTune.WuleiCost; A.FlTalCd = FuluTune.WuleiCd; FlTrack(A);
            FlBolt(A, A, tgt, 0, FuluTune.WuleiWarn, FuluTune.WuleiR, T.Sword.Dmg * FuluTune.WuleiDmgK);
            A.FlOrder = tgt; A.FlOrderT = FuluTune.OrderT;
            Text(A.Chest, "五雷符", "stun"); Sfx("xiu"); Events.FuluCast(A, 2);
            return true;
        }

        public bool CastGouhun(Actor A, Actor tgt)
        {
            if (!A.Loadout.Gouhun || A.Dead || A.Gone || A.Phantom || Mode != GameMode.Fight || A.FlCastT > 0) return false;
            if (FlCdText(A, A.FlTalCd, "勾魂符")) return false;
            if (!FuluFoe(tgt) || tgt.Team == A.Team) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "无目标", "hurt"); A.NoManaT = Time; } return false; }
            if (tgt.Chest.DistanceSq(A.Chest) > FuluTune.GouhunRange * FuluTune.GouhunRange) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "太远", "hurt"); A.NoManaT = Time; } return false; }
            if (A.Ling < FuluTune.GouhunCost) { NoMana(A); return false; }
            A.Ling -= FuluTune.GouhunCost; A.FlTalCd = FuluTune.GouhunCd; FlTrack(A);
            Vec3 d = (tgt.Chest - A.Chest).Normalized();
            _flShots.Add(new FlShot { Kind = 2, Owner = A, Caster = A, Tgt = tgt, Team = A.Team, P = A.Chest + d * .8f, V = d * FuluTune.GouhunSpeed, T = FuluTune.GouhunLife, Dmg = T.Sword.Dmg * FuluTune.GouhunDmgK });
            Text(A.Chest, "勾魂符", "stun"); Sfx("xiu"); Events.FuluCast(A, 3);
            return true;
        }

        /// <summary>落雷预警: kind 0 = 五雷符, 1 = 雷将掌心雷。落点 = 起手时目标的胸口(走开就躲得掉)。</summary>
        void FlBolt(Actor owner, Actor caster, Actor tgt, byte kind, float warn, float r, float dmg)
        {
            var s = new FlShot { Kind = kind, Owner = owner, Caster = caster, Tgt = tgt, Team = owner.Team, P = tgt.Chest, T = warn, R = r, Dmg = dmg };
            _flShots.Add(s); Events.FuluWarn(s.P, r, warn, kind);
        }

        void FlStrike(FlShot s)
        {
            Events.FuluStrike(s.P, s.R, s.Kind); Sfx("wave"); Burst(s.P, 0xcfe8ff, s.Kind == 0 ? 26 : 14, 9, .45f, .6f);
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Team == s.Team || B.Dead || B.Gone) continue;
                if (!IsFuluTroop(B) && !FuluFoe(B)) continue;      // 凡人兵不在契内: 符箓与兵马不伤凡人
                float dx = B.Chest.X - s.P.X, dz = B.Chest.Z - s.P.Z, rr = s.R + B.HbR, dy = B.Chest.Y - s.P.Y;
                if (dx * dx + dz * dz > rr * rr || dy < -2f || dy > 2.5f) continue;
                float baseD = s.Dmg * (B.FlKind == FlTroop.Bone ? FuluTune.YangVsYinK : 1), raw = baseD * RealmDmgK(s.Owner, B) / MathF.Max(.1f, B.St.Pow);
                if (FlBlocked(B, s.Owner, baseD, raw, B.Chest, false, false)) continue;
                if (HurtActor(B, raw, s.P + new Vec3(0, 3, 0)) && B.IsPlayer) DoShake(.3f);
            }
        }

        void FlShotStep(FlShot s, float dt)
        {
            var B = s.Tgt;
            if (B != null && !B.Dead && !B.Gone)
            {
                Vec3 want = (B.Chest - s.P).Normalized(), cur = s.V.Normalized(); float ang = MathF.Acos(MathUtil.Clamp(cur.Dot(want), -1, 1)), mx = FuluTune.GouhunTurn * dt;
                if (ang > 1e-3f) { float k = MathF.Min(1, mx / ang); s.V = Vec3.Lerp(cur, want, k).Normalized() * FuluTune.GouhunSpeed; }
            }
            s.P = s.P + s.V * dt;
            s.TrailT -= dt; if (s.TrailT <= 0) { s.TrailT = .05f; Burst(s.P, 0xd8e0b0, 2, 1, .35f, .35f); }
            if (B == null || B.Dead || B.Gone) return;
            float rr = B.HbR + .5f; if ((B.Chest - s.P).LengthSq > rr * rr) return;
            s.T = -1;      // 命中, 本帧结束
            float baseD = s.Dmg, raw = baseD * RealmDmgK(s.Owner, B) / MathF.Max(.1f, B.St.Pow);
            if (FlBlocked(B, s.Owner, baseD, raw, s.P, true, true)) { Events.FuluStrike(s.P, .6f, 2); return; }
            HurtActor(B, raw, s.Owner.Chest);
            var C = s.Caster; C.FlMark = B; C.FlMarkT = FuluTune.MarkT;
            Text(B.Chest + new Vec3(0, .4f, 0), "勾魂", "stun"); Burst(B.Chest, 0xb8c8a0, 16, 4, .6f, .6f); Events.FuluStrike(s.P, .8f, 2);
        }

        // ================= 每帧(Step 在 UpdateEnemies 之后调) =================
        void UpdateFulu(float dt)
        {
            if (_flRemove.Count > 0) { for (int i = 0; i < _flRemove.Count; i++) RemoveActor(_flRemove[i]); _flRemove.Clear(); }
            if (_flCasters.Count == 0 && _flShots.Count == 0) return;
            bool fight = Mode == GameMode.Fight;
            for (int i = _flCasters.Count - 1; i >= 0; i--) if (!FlCasterTick(_flCasters[i], dt, fight)) _flCasters.RemoveAt(i);
            for (int i = _flShots.Count - 1; i >= 0; i--)
            {
                var s = _flShots[i];
                if (!fight || s.Owner == null) { _flShots.RemoveAt(i); continue; }
                if (s.Kind == 2) { FlShotStep(s, dt); s.T -= dt; if (s.T <= 0) _flShots.RemoveAt(i); continue; }
                s.T -= dt; if (s.T <= 0) { _flShots.RemoveAt(i); FlStrike(s); }
            }
        }

        /// <summary>施法者每帧: 冷却、读条、坛/契计时、守坛之戒、勾魂。返回 false = 已无任何状态, 移出名单。</summary>
        bool FlCasterTick(Actor A, float dt, bool fight)
        {
            A.FlChkT -= dt;
            if (A.FlChkT <= 0)
            {
                A.FlChkT = .5f;      // 被外部清场(换关 RemoveEnemies 等): 兵马已不在场上, 不结账直接收摊
                if (!Actors.Contains(A)) { FlReset(A); return false; }
                bool lost = false; for (int i = A.FlTroops.Count - 1; i >= 0; i--) if (!Actors.Contains(A.FlTroops[i])) { A.FlTroops.RemoveAt(i); lost = true; }
                if (lost && A.FlTroops.Count == 0) { FlReset(A); return false; }
            }
            if (!fight) { FlReset(A); return false; }
            if (A.FlSummonCd > 0) A.FlSummonCd = MathF.Max(0, A.FlSummonCd - dt);
            if (A.FlTalCd > 0) A.FlTalCd = MathF.Max(0, A.FlTalCd - dt);
            if (A.FlOrderT > 0) { A.FlOrderT -= dt; if (A.FlOrderT <= 0) A.FlOrder = null; }
            for (int i = A.FlTroops.Count - 1; i >= 0; i--) { var t = A.FlTroops[i]; if (t.Dead && !_flRemove.Contains(t)) FlDisperse(t, true); }      // 罡风/倒塌等直接 KillActor 的
            bool down = A.Dead || A.Gone;
            if (A.FlCastT > 0)
            {
                if (down || A.Stagger > 0) { A.FlCastT = 0; if (!down) { Text(A.Chest, "符被打断", "hurt"); if (A.Loadout.Zhaojiang && !A.Loadout.Liqi) A.FlSummonCd = MathF.Max(A.FlSummonCd, 3f); } }
                else { A.FlCastT -= dt; if (A.FlCastT <= 0) { A.FlCastT = 0; if (A.Loadout.Liqi) OpenPact(A); else PlantAltar(A); } }
            }
            if (A.FlAltarOn)
            {
                A.FlAltarT -= dt;
                if (down || A.FlAltarT <= 0 || A.FlTroops.Count == 0) EndAltar(A, false);
                else
                {
                    float dx = A.Pos.X - A.FlAltar.X, dz = A.Pos.Z - A.FlAltar.Z;
                    if (dx * dx + dz * dz > FuluTune.AltarLeash * FuluTune.AltarLeash) { A.FlLeaveT += dt; if (A.FlLeaveT >= FuluTune.AltarLeaveT) EndAltar(A, true); }
                    else A.FlLeaveT = MathF.Max(0, A.FlLeaveT - dt);
                }
            }
            if (A.FlPactT > 0)
            {
                if (down)
                {   // 主人倒了: 契约作废(死人不还债), 骨卒乱咬一阵后散去
                    A.FlPactT = 0; A.FlDebt = 0;
                    foreach (var t in A.FlTroops) { t.FlRiotT = FuluTune.RiotT; t.FlPickT = 0; }
                }
                else
                {
                    A.FlPactT -= dt;
                    if (A.FlPactT <= 0) FuluSettle(A, "契满");
                    else if (A.FlTroops.Count == 0) FuluSettle(A, "骨军尽散");
                }
            }
            if (A.FlMark != null)
            {
                A.FlMarkT -= dt;
                if (A.FlMark.Dead)
                {
                    if (!down) { if (A.FlPactT > 0 && A.FlDebt > 0) { A.FlDebt = 0; Text(A.Chest, "勾魂 · 债清", "stun"); } A.Ling = MathF.Min(A.MaxLing, A.Ling + FuluTune.MarkGain); }
                    A.FlMark = null; A.FlMarkT = 0;
                }
                else if (A.FlMarkT <= 0) { A.FlMark = null; A.FlMarkT = 0; }
            }
            return A.FlTroops.Count > 0 || A.FlAltarOn || A.FlPactT > 0 || A.FlCastT > 0 || A.FlSummonCd > 0 || A.FlTalCd > 0 || A.FlMark != null || A.FlOrderT > 0;
        }

        /// <summary>收摊: 兵马散去, 坛/契/勾魂/冷却全部清零(换关或离开战斗)。</summary>
        void FlReset(Actor A)
        {
            for (int i = A.FlTroops.Count - 1; i >= 0; i--) FlDisperse(A.FlTroops[i], false);
            A.FlTroops.Clear();
            if (A.FlAltarOn) Events.FuluAltar(A, false);
            A.FlAltarOn = false; A.FlAltarT = 0; A.FlPactT = 0; A.FlDebt = 0; A.FlCastT = 0; A.FlMark = null; A.FlMarkT = 0; A.FlOrder = null; A.FlOrderT = 0;
            A.FlSummonCd = 0; A.FlTalCd = 0; A.FlLeaveT = 0;
        }
    }
}
