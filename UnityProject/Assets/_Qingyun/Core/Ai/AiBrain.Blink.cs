using System;

namespace Qingyun.Core
{
    public partial class AiState
    {
        /// <summary>战术遁法: 下次允许的时间 / 反应倒计时(-1 = 未起) / 当前遁法用途(0 无 1 截击 2 欺身 3 闪避) / 追的人 / 闪避剩余秒数。</summary>
        public float TbNext, TbReact = -1, TbHold; public int TbMode; public Actor TbTgt;
        /// <summary>统计(只给测试/调参看, 不参与决策): 各用途遁术次数(下标 AiBrain.Bk*) / 起手花掉的法力(人剑合一 22 + 青云齐射; 合剑途中每秒 9 不在此列)。</summary>
        public readonly int[] BlinkN = new int[AiBrain.BkN]; public float BlinkLing;
    }

    public static partial class AiBrain
    {
        public const float TbGap = 4f, TbLead = .6f, TbFastSpd = 6f, TbNear = 14f, TbFar = 60f, TbDryDist = 9f, TbDodgeR = 30f, TbDodgeHold = .45f;
        /// <summary>AI 遁术用途(AiState.BlinkN 的下标): 来剑 / 林霜追血遁·演武 / 闪避蓄力重招 / 截击 / 扑枯竭 / 青云收割 / 破幽冥刺·躲 / 破幽冥刺·扑。</summary>
        public const int BkDefend = 0, BkLin = 1, BkDodge = 2, BkIntercept = 3, BkPounce = 4, BkReap = 5, BkYmFlee = 6, BkYmChase = 7, BkN = 8;

        /// <summary>AI 一次人剑合一大约花的法力: 起手 Sim.MergeCost(22) + AI 合剑 1.3 秒途中每秒 Sim.MergeDrain(9) ≈ 34(高级青云心法的齐射另算)。</summary>
        public const float AiMergeSpend = Sim.MergeCost + Sim.MergeDrain * 1.3f;
        /// <summary>交手范围: 这么近之内有够得着的敌方修士才算"正在交手"(= AI 出手射程 Tuning.MISC.AI_ATK_RANGE 的缺省值)。</summary>
        public const float EngageR = 40f;

        /// <summary>
        /// 进攻性遁术(截击 / 扑枯竭 / 青云收割 / 扑幽冥刺 / 林霜追)的法力底线: 遁完(约 AiMergeSpend)还剩不少于 LowMana(三成)才遁。
        /// 三成是 AI 的低法力线(低于它只放单剑、不御剑), 扑过去只剩单剑可放就白扑了。邪修血遁付的是气血, 不受此限。保命的遁(重招来剑 / 闪避蓄力 / 躲幽冥刺)也不受此限。
        /// </summary>
        public static bool AtkBlinkMana(Actor A) => A.Evil || A.Ling - AiMergeSpend >= A.MaxLing * LowMana;

        /// <summary>遁得过去: 中间没有挡人的阵法(皇城护城大阵在时罩内罩外互不相通, Sim.BarrierBetween)。</summary>
        static bool Reachable(Actor A, Vec3 p, IWorldView w) => !(w is Sim s && s.BarrierBetween(A.Chest, p));

        /// <summary>敌方修士(凡人兵、幻影、阵眼之类不算): 进攻性遁术只冲修士去。</summary>
        static bool FoeCultivator(Actor B) => B != null && !B.Dead && !B.Gone && !B.Phantom && B.Realm > 0 && !Sim.IsMortalSoldier(B);

        /// <summary>
        /// 正在跟敌方修士交手: EngageR 米内有看得见、够得着(不隔阵法)的敌方修士。
        /// 不在交手(皇城罩内待命、换位、赶路)时不用进攻性遁术; 保命的遁由来招本身判断(来得了的重招就是在交手)。
        /// </summary>
        public static bool Engaged(Actor A, IWorldView w)
        {
            var list = w.Actors;
            for (int i = 0; i < list.Count; i++)
            {
                var B = list[i]; if (B.Team == A.Team || !FoeCultivator(B) || B.Chest.DistanceSq(A.Chest) > EngageR * EngageR) continue;
                if (Reachable(A, B.Chest, w) && w.CanSee(A, B)) return true;
            }
            return false;
        }

        /// <summary>AI 的遁术都从这里出(与玩家同一个 act.Blink), 顺带记用途与起手法力。</summary>
        static bool AiBlink(Actor A, Vec3 dir, IActorActions act, int src)
        {
            float l0 = A.Ling;
            if (!act.Blink(A, dir)) return false;
            var ai = A.Ai; if (ai != null) { ai.BlinkN[src]++; ai.BlinkLing += MathF.Max(0, l0 - A.Ling); }
            return true;
        }

        /// <summary>
        /// 战术遁法(正道人剑合一 / 邪修血遁): 截击快速远离或逃跑的敌人、扑向法力枯竭的敌人、横向躲开瞄着自己蓄力的重招。
        /// 反应延迟随技能, 每人至少间隔 TbGap 秒; 玩家下令脱离/恢复(Tactic 2/3)时不用。幽冥刺由 AntiYouming 处理。
        /// </summary>
        static void AiTacticalBlink(Actor A, Actor T2, bool brawl, bool skip, IWorldView w, IActorActions act, AiState ai, float dt, ref InputFrame fr)
        {
            // —— 已在遁中: 截击/欺身一路咬住提前量点, 贴身收; 闪避飞一小段就收 ——
            if (ai.TacticT > 0 && (ai.Tactic == 2 || ai.Tactic == 3)) skip = true;
            if (ai.TbMode != 0 && skip) { ai.TbMode = 0; ai.TbTgt = null; }      // 破幽冥刺/林霜追击/玩家指令接管遁法方向
            if (ai.TbMode != 0)
            {
                bool merging = A.MergeT > 0, dashing = A.Evil && A.BloodDashT > 0;
                var t = ai.TbTgt;
                if (!merging && !dashing) { ai.TbMode = 0; ai.TbTgt = null; }
                else if (ai.TbMode == 3) { ai.TbHold -= dt; if (ai.TbHold <= 0) { EndTb(A); ai.TbMode = 0; } }
                else if (t == null || t.Dead || t.Gone || t.Hid) { EndTb(A); ai.TbMode = 0; ai.TbTgt = null; }
                else
                {
                    Vec3 lp = t.Chest + t.Vel * (ai.TbMode == 1 ? TbLead * .5f : 0);
                    Vec3 d = lp - A.Chest; if (d.LengthSq > 1e-4f) d = d.Normalized();
                    if (merging) A.MergeDir = d; else { d.Y = 0; if (d.LengthSq > 1e-4f) A.BloodDashDir = d.Normalized(); }
                    if (A.Chest.DistanceSq(t.Chest) < 9f) { EndTb(A); ai.TbMode = 0; ai.TbTgt = null; }
                }
                return;
            }
            if (skip || !A.Loadout.Blink || A.IsPlayer || A.Phantom || ai.Flee || A.Dead || A.Stagger > 0) { ai.TbReact = -1; return; }
            if (ai.TacticT > 0 && (ai.Tactic == 2 || ai.Tactic == 3)) { ai.TbReact = -1; return; }
            float now = w.Time;
            if (now < ai.TbNext || A.MoveLockT > 0 || A.BlinkCd > 0 || A.MergeT > 0 || A.BloodDashT > 0) return;
            if (A.Evil ? A.Hp <= A.MaxHp * .35f : A.Ling <= Sim.MergeCost + A.MaxLing * .15f) { ai.TbReact = -1; return; }

            // —— 选用途: 闪避优先(保命), 其次截击, 再次欺身 ——
            int mode = 0; Vec3 dir = Vec3.Zero; Actor tgt = null;
            var list = w.Actors;
            for (int i = 0; i < list.Count; i++)
            {
                var B = list[i]; if (B.Team == A.Team || B.Dead || B.Gone || B.Phantom) continue;
                Vec3 ba = A.Chest - B.Chest; float d2 = ba.LengthSq; if (d2 > TbDodgeR * TbDodgeR || d2 < 1f) continue;
                if (!ChargingAt(B, A, ba, d2)) continue;
                if (d2 > 25f * 25f && !w.CanSee(A, B)) continue;
                if (!Reachable(A, B.Chest, w)) continue;      // 隔着护城大阵: 他的重招打不进来, 不必躲
                float side = ai.Strafe != 0 ? ai.Strafe : 1;
                dir = new Vec3(-ba.Z * side, 0, ba.X * side); mode = 3; break;
            }
            // 截击 / 欺身是进攻性遁术: 只冲够得着的敌方修士去, 正在交手、且遁完还有法力打(AtkBlinkMana)才用
            if (mode == 0 && FoeCultivator(T2) && !T2.Hid && !(A.Evil && A.InMist != null && A.InMist.Team == A.Team) && AtkBlinkMana(A) && Reachable(A, T2.Chest, w) && InTether(ai, T2))      // 带队修士只冲本队跟随圈里的人去(AiBrain.Tether.cs)
            {
                Vec3 at = new Vec3(T2.Pos.X - A.Pos.X, 0, T2.Pos.Z - A.Pos.Z); float dist = at.Length;
                if (dist > 1e-3f)
                {
                    Vec3 ad = at / dist; Vec3 tv = new Vec3(T2.Vel.X, 0, T2.Vel.Z); float sp = tv.Length;
                    bool away = sp > TbFastSpd && tv.Dot(ad) > sp * .5f;
                    bool fleeing = (T2.Ai != null && T2.Ai.Flee) || T2.BloodDashT > 0 || (T2.IsPlayer && w is Sim s && s.PalaceSeized);
                    if ((away || fleeing) && dist >= TbNear && dist <= TbFar && ai.Sty != StyWudu) { mode = 1; tgt = T2; }      // 雾都(阵地战风格, AiBrain.Style.cs)不遁出去截击
                    else if (brawl && dist > TbDryDist && (T2.Dry || T2.Ling < T2.MaxLing * .08f) && A.Hp > A.MaxHp * .2f) { mode = 2; tgt = T2; }
                    if (mode != 0 && !(mode == 1 && fleeing) && !Engaged(A, w)) { mode = 0; tgt = null; }      // 追逃跑的(逃跑 AI / 血遁)本身就是交手; 放在最后判断: 要扫全场, 大战里每帧每人都扫太费
                    if (mode != 0)
                    {
                        Vec3 lp = T2.Chest + (mode == 1 ? T2.Vel * TbLead : Vec3.Zero);
                        dir = lp - A.Chest; if (A.Evil) dir.Y = 0;
                    }
                }
            }
            if (mode == 0 || dir.LengthSq < 1e-4f) { ai.TbReact = -1; return; }
            // —— 反应延迟: 条件持续成立满 TbReact 秒才动 ——
            if (ai.TbReact < 0) { ai.TbReact = .12f + (1 - ai.Skill) * .55f + w.Rng.Range(0, .15f); return; }
            ai.TbReact -= dt; if (ai.TbReact > 0) return;
            ai.TbReact = -1;
            if (A.Fly && mode == 3) dir.Y = 0;
            float hold = TbDodgeHold;
            if (mode == 3 && Tethered(ai))
            {   // 带队修士闪避: 往本队那边闪、落点不出跟随圈太远(超了截短); 截短后躲不开就侧移(AiBrain.Tether.cs)
                if (!TetherDodge(A, ai, dir.Normalized(), Vec3.Zero, false, w.T, out var td, out float th)) { TetherSidestep(A, ai, dir.Normalized()); ai.TbNext = now + TbGap; return; }
                dir = td; if (th >= 0) hold = MathF.Min(hold, th);
            }
            if (mode == 3) dir = SafeDodgeDir(A, dir.Normalized(), w);      // 闪避: 不往墙/建筑/断崖里遁(AiBrain.Avoid.cs)
            if (!AiBlink(A, dir.Normalized(), act, mode == 3 ? BkDodge : mode == 1 ? BkIntercept : BkPounce)) return;
            fr.Blink = true; ai.TbMode = mode; ai.TbTgt = tgt; ai.TbHold = hold; ai.TbNext = now + TbGap + w.Rng.Range(0, 1.5f);
        }

        /// <summary>B 是否正对着 A 蓄重招: 剑气/破雾掌蓄力已成(瞄准 A 附近或锁定 A), 或对 A 结镇心印。</summary>
        static bool ChargingAt(Actor B, Actor A, Vec3 ba, float d2)
        {
            if (B.SealCastT > 0 && B.SealTarget == A) return true;
            if (!(B.SkillChargeHeld && B.SkillChargePaid && B.SkillChargeT >= Sim.ChargeHold)) return false;
            if (B.Lock == A) return true;
            float dot = B.AimDir.Dot(ba);
            return dot > 0 && dot * dot > d2 * .85f * B.AimDir.LengthSq;      // 夹角 < ~23°
        }

        static void EndTb(Actor A)
        {
            if (A.MergeT > 0) { A.MergeT = 0; A.BlinkCd = MathF.Max(A.BlinkCd, Sim.MergeCd); }
            if (A.Evil && A.BloodDashT > 0) A.BloodDashT = 0;
        }
    }
}
