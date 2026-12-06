using System;

namespace Qingyun.Core
{
    public partial class AiState
    {
        /// <summary>破幽冥刺: 看见风雨楼起手幽冥刺后贴身缠斗的剩余秒数(>0 生效) / 缠斗对象 / 本场已喊过话。</summary>
        public float AntiYoumingT; public Actor AntiYoumingTgt; public bool AntiYoumingBarked, AntiYoumingFleeBarked;
        /// <summary>true = 对方正在蓄力/悬浮幽冥刺 → 先跑开; false = 已出手(法力大耗) → 贴上去打。</summary>
        public bool AntiYoumingFlee;
    }

    public static partial class AiBrain
    {
        /// <summary>破幽冥刺持续时间(秒): 威胁仍在则持续刷新。</summary>
        public const float AntiYoumingDur = 7f, AntiYoumingSight = 90f, AntiYoumingWant = 1.6f, AntiYoumingPunish = 8f, AntiYoumingSafe = 45f, AntiYoumingNear = 22f;
        /// <summary>幽冥刺放完后, 多远之内才人剑合一扑过去(AI 合剑 1.3 秒约飞 40 余米; 再远扑不到, 先遁行靠近)。</summary>
        public const float AntiYoumingPounceR = 45f;

        /// <summary>青云 / 心灯庙(含未设门派的正道)修士才会这一手; 邪修、鸟妖、傀儡、逃跑中的不会。</summary>
        public static bool CanAntiYouming(Actor A)
        {
            var ai = A.Ai; if (ai == null || A.IsPlayer || A.Evil || A.Phantom || ai.Flee) return false;
            if (A.Kind == "puppet" || A.Kind.EndsWith("_bird")) return false;
            return A.Sect == "qingyun" || A.Sect == "xindeng" || ai.Monk || string.IsNullOrEmpty(A.Sect);
        }

        /// <summary>敌方是否正在用幽冥刺: 蓄力中 / 悬浮待发(→ 跑) / 刚发出 8 秒内(法力大耗 → 贴身打)。</summary>
        public static bool YoumingThreat(Actor B) =>
            B != null && !B.Dead && !B.Gone && B.Loadout != null && B.Loadout.Youming
            && (B.YoumingSt != 0 || B.YoumingCd > Sim.YoumingCooldown - AntiYoumingPunish);

        /// <summary>
        /// 每帧: 扫描 60 米内看得见(或 25 米内)的敌方幽冥刺起手 → 刷新计时并锁定他; 计时内返回缠斗对象(null = 不生效)。
        /// 玩家下令的脱离/恢复(Tactic 2/3)优先。
        /// </summary>
        static Actor AntiYouming(Actor A, float dt, IWorldView w, AiState ai)
        {
            if (ai.AntiYoumingT > 0) ai.AntiYoumingT = MathF.Max(0, ai.AntiYoumingT - dt);
            if (!CanAntiYouming(A) || (ai.TacticT > 0 && (ai.Tactic == 2 || ai.Tactic == 3))) { ai.AntiYoumingT = 0; ai.AntiYoumingTgt = null; return null; }
            Actor best = null; float bd = AntiYoumingSight * AntiYoumingSight;
            var list = w.Actors;
            for (int i = 0; i < list.Count; i++)
            {
                var B = list[i]; if (B.Team == A.Team || B.Phantom || !YoumingThreat(B)) continue;
                float d2 = B.Chest.DistanceSq(A.Chest); if (d2 > bd) continue;
                if (d2 > 25f * 25f && !w.CanSee(A, B)) continue;
                if (!Reachable(A, B.Chest, w)) continue;      // 隔着护城大阵(皇城罩内待命): 幽冥刺打不进来, 也扑不过去, 不被牵着跑
                bd = d2; best = B;
            }
            if (best != null)
            {
                ai.AntiYoumingT = AntiYoumingDur; ai.AntiYoumingTgt = best; ai.AntiYoumingFlee = best.YoumingSt != 0;
                if (w.Mode == GameMode.Fight && w is Sim sim)
                {
                    // 强制喊话(不受 5 秒全局喊话冷却吞掉; 邪道第二章台词多, 原先常常喊不出来), 全场同类 8 秒一次, 只由第一个发现的人喊
                    if (ai.AntiYoumingFlee) { if (MathF.Abs(sim.Time - sim.YoumingFleeBarkT) > 8) { sim.YoumingFleeBarkT = sim.Time; sim.Bark(A.Name, "他在蓄幽冥刺——散开，别站在他眼前！", true); } }
                    else if (MathF.Abs(sim.Time - sim.YoumingPunishBarkT) > 8) { sim.YoumingPunishBarkT = sim.Time; sim.Bark(A.Name, "幽冥刺放完了，他法力见底——贴上去打！", true); }
                }
            }
            else if (ai.AntiYoumingFlee && !YoumingThreat(ai.AntiYoumingTgt)) ai.AntiYoumingT = 0;      // 对方收手(作废/打断): 不必再躲
            var t = ai.AntiYoumingTgt;
            if (ai.AntiYoumingT <= 0 || t == null || t.Dead || t.Gone || t.Hid) { ai.AntiYoumingT = 0; ai.AntiYoumingTgt = null; return null; }
            return t;
        }

        /// <summary>
        /// 破幽冥刺走位: 对方蓄力/悬浮时侧向斜跑拉开(出 45 米后只横移躲线); 出手后直扑目标, 远了开遁或人剑合一追上, 贴身缠斗。
        /// </summary>
        static void AntiYoumingMove(Actor A, Actor T2, float dist, Vec3 ad, IWorldView w, IActorActions act, ref Vec3 mv, ref InputFrame fr)
        {
            if (A.Ai.AntiYoumingFlee)
            {
                var side = new Vec3(-ad.Z * A.Ai.Strafe, 0, ad.X * A.Ai.Strafe);
                mv = dist < AntiYoumingSafe ? (side * .6f - ad).Normalized() : side;
                if (A.Fly) mv.Y = 0;
                A.WantDash = dist < AntiYoumingSafe && A.Ling > 4;      // 见幽冥刺蓄力: 开遁全速跑
                var mv0 = mv; mv = SafeFleeDir(A, mv, w, A.WantDash ? AvFoot * 1.5f : AvFoot);      // 避开身后的墙/建筑/断崖(AiBrain.Avoid.cs)
                if (A.MergeT > 0) { A.MergeDir = SafeBlinkDir(A, mv0.Normalized(), w); if (dist >= AntiYoumingSafe) A.MergeT = 0; }      // 人剑合一中: 一路朝外飞(绕开建筑), 跑出安全距离再收
                else if (dist < AntiYoumingNear && A.Loadout.Blink && A.BlinkCd <= 0 && A.MoveLockT <= 0 && A.Ling > Sim.MergeCost + 2)
                { if (AiBlink(A, SafeBlinkDir(A, mv0.Normalized(), w), act, BkYmFlee)) fr.Blink = true; }      // 太近了: 直接遁法脱身(不合剑撞墙)
                return;
            }
            mv = dist > AntiYoumingWant ? ad : new Vec3(-ad.Z * A.Ai.Strafe, 0, ad.X * A.Ai.Strafe) * .4f;
            if (A.Fly) mv.Y = MathUtil.Clamp((T2.Pos.Y - A.Pos.Y) * .8f, -1, 1);
            A.WantDash = dist > 5f && A.Ling > A.MaxLing * .15f;
            // 扑过去(进攻性遁术): 遁完还有法力打(AtkBlinkMana), 一遁够得着(≤ AntiYoumingPounceR), 与其他战术遁法共用 TbGap 间隔。
            // 原先只要法力 > 26、远于 9 米就扑, 皇城里风雨楼一放幽冥刺, 罩内正道就隔着罩子一遍遍扑(一局六七十次, AiBlinkUsageTests)
            if (A.Loadout.Blink && !A.Evil && A.MergeT <= 0 && A.BlinkCd <= 0 && A.MoveLockT <= 0 && AtkBlinkMana(A) && dist > 9f && dist <= AntiYoumingPounceR && w.Time >= A.Ai.TbNext && InTether(A.Ai, T2))
            { if (AiBlink(A, (T2.Chest - A.Chest).Normalized(), act, BkYmChase)) { fr.Blink = true; A.Ai.TbNext = w.Time + TbGap; } }
            if (A.MergeT > 0) { A.MergeDir = (T2.Chest - A.Chest).Normalized(); if (dist < 3.2f) { A.MergeT = 0; A.BlinkCd = Sim.MergeCd; } }
        }
    }
}
