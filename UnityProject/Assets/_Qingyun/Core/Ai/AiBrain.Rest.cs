using System;

namespace Qingyun.Core
{
    public partial class AiState
    {
        /// <summary>收神识回蓝中: 法力见底且附近无敌 → 关神识(不再锁定、不耗神识法力), 退开一些回蓝, 回到 70% 再开神识重新接敌。</summary>
        public bool SenseRest;
        /// <summary>true = 不自动收神识回蓝(测试/特殊角色用)。</summary>
        public bool NoSenseRest;
        /// <summary>神识当前是否开着(有神识且未收起)。</summary>
        public bool SenseLive => Sense && !SenseRest;
    }

    public static partial class AiBrain
    {
        /// <summary>神识每秒耗法力(与玩家 G 开关同值, Sim.Player.cs)。</summary>
        public const float SenseUpkeep = 1.2f;
        /// <summary>收神识: 法力低于 RestLow 且 RestSafeR 米内无敌、无来剑; 回到 RestHigh 或敌人逼近到 RestWakeR 米内 / 有来剑 → 重开。</summary>
        public const float RestLow = .3f, RestHigh = .7f, RestSafeR = 30f, RestWakeR = 20f;

        /// <summary>
        /// 神识法力维持 + 收神识回蓝(Think 中算完移动意图之后、锁定之前调用)。
        /// busy: 缠斗/破幽冥刺/林霜追击/玩家点名移动中 → 不收。玩家战术令 2/3(撤退/固守)期间只关神识, 不改移动; 令 1(冲锋)强制重开。
        /// 邪道在己方雾里(雾内回蓝 ×2.2)、傀儡、鸟妖、幻影不收。
        /// </summary>
        static void AiSenseRest(Actor A, AiState ai, IWorldView w, bool busy, float dt, ref Vec3 mv)
        {
            if (!ai.Sense || A.Phantom || A.Kind == "puppet" || A.Kind.EndsWith("_bird")) { ai.SenseRest = false; return; }
            bool order = ai.TacticT > 0 && (ai.Tactic == 2 || ai.Tactic == 3);
            bool ownMist = A.Evil && A.InMist != null && A.InMist.Team == A.Team;
            bool threat = false; for (int i = 0; i < A.NThr; i++) if (A.Threats[i].Eta < 2.5f) { threat = true; break; }
            // 最近敌人的距离只拿来跟几个半径比: 先看便宜的条件, 真要比时才扫全场(几百人同场时每个 AI 每帧扫两遍很贵), 结果与原来逐项相同
            if (ai.SenseRest)
            {
                if (A.Ling >= A.MaxLing * RestHigh || threat || busy || ownMist || ai.NoSenseRest || (ai.TacticT > 0 && ai.Tactic == 1) || FoeWithin(A, w, RestWakeR * RestWakeR, false)) ai.SenseRest = false;
            }
            else if (!ai.NoSenseRest && !busy && !ownMist && !threat && A.Ling < A.MaxLing * RestLow && !(ai.TacticT > 0 && ai.Tactic == 1) && !FoeWithin(A, w, RestSafeR * RestSafeR, true))
                ai.SenseRest = true;

            if (!ai.SenseRest)
            {
                A.Ling -= SenseUpkeep * dt; if (A.Ling < 0) A.Ling = 0;      // 神识持续耗法力(与玩家同)
                return;
            }
            // 收神识回蓝: 不出手(攻击计时压住)、不遁(遁行不回蓝); 不强制落地, 可以继续飞
            ai.AtkT = MathF.Max(ai.AtkT, .5f); ai.BurstN = 0; A.WantDash = false;
            if (order) return;      // 撤退/固守令: 移动听玩家的
            Actor near = null; float nd2 = 1e12f;
            for (int i = 0; i < w.Actors.Count; i++)
            {
                var B = w.Actors[i]; if (B.Dead || B.Gone || B.Team == A.Team || B.Phantom) continue;
                float d2 = B.Chest.DistanceSq(A.Chest); if (d2 < nd2) { nd2 = d2; near = B; }
            }
            if (near != null && nd2 < 45f * 45f)
            {
                Vec3 away = new Vec3(A.Pos.X - near.Pos.X, 0, A.Pos.Z - near.Pos.Z);
                mv = away.LengthSq > 1e-4f ? SafeFleeDir(A, away.Normalized() * .6f, w, AvFoot) : Vec3.Zero;      // 退开时绕开墙/建筑/断崖
            }
            else mv = Vec3.Zero;      // 已拉开距离: 原地调息
        }

        /// <summary>A 的敌人(不含已死 / 不在场 / 幻影)里有没有离胸口距离平方 &lt; r2(inclusive: ≤ r2)的。等价于「最近敌人的距离平方 &lt; r2」, 但找到一个就停。</summary>
        static bool FoeWithin(Actor A, IWorldView w, float r2, bool inclusive)
        {
            for (int i = 0; i < w.Actors.Count; i++)
            {
                var B = w.Actors[i]; if (B.Dead || B.Gone || B.Team == A.Team || B.Phantom) continue;
                float d2 = B.Chest.DistanceSq(A.Chest); if (d2 < r2 || (inclusive && d2 == r2)) return true;
            }
            return false;
        }
    }
}
