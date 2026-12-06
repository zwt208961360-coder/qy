using System;

namespace Qingyun.Core
{
    public static partial class AiBrain
    {
        /// <summary>
        /// 符箓两派的 AI(HookThink 最前面, 永远返回 false: 移动/防御/其他出手照常交给通用 AI)。调的是玩家按键同一套 Sim 方法, 规则一样。
        /// 不浪费法力: 只对修士用(幻影/兵马/凡人兵不值一张符), 用完至少留两成法力; 冥约会立契前先看付不付得起账(定金 + 欠债)。
        /// 龙虎坛: 有敌方修士在 4~28 米内就立坛; 坛立着时五雷符必放(既打人又下令), 没坛时按技巧值抽签放。
        /// 冥约会: 敌方修士在 26 米内、法力够还债就立契; 契期内勾魂符打目标(法力要留够还债)。
        /// </summary>
        static bool AiFulu(Actor A, float dt, IWorldView w, IActorActions act, ref InputFrame fr)
        {
            var L = A.Loadout; if (!(L.Zhaojiang || L.Liqi || L.Wulei || L.Gouhun) || A.IsPlayer || A.Phantom) return false;
            var S = w as Sim; if (S == null) return false;
            A.FlAiT -= dt; if (A.FlAiT > 0) return false;
            A.FlAiT = .5f;
            var ai = A.Ai; var rng = w.Rng; float sk = ai.Skill; var T2 = A.Target;
            bool ok = Sim.FuluFoe(T2) && T2.Team != A.Team && !T2.Hid;
            float d = ok ? A.Chest.DistanceTo(T2.Chest) : 999, keep = A.MaxLing * .2f;
            if (!ok || A.Stagger > 0 || A.CtlW != null || A.FlCastT > 0) return false;
            if (L.Zhaojiang && !A.FlAltarOn && A.FlSummonCd <= 0 && d > 4 && d < 28 && A.Ling >= FuluTune.SummonCost + keep && rng.Next() < .4f + .5f * sk)
            { if (S.StartSummon(A)) return false; }
            if (L.Liqi && A.FlPactT <= 0 && A.FlSummonCd <= 0 && d < 26 && A.Ling >= FuluTune.PactDown + A.MaxLing * FuluTune.PactDebtK + keep * .5f && rng.Next() < .4f + .5f * sk)
            { if (S.StartPact(A)) return false; }
            if (A.FlTalCd > 0) return false;
            if (L.Wulei && d <= FuluTune.WuleiRange * .9f && A.Ling >= FuluTune.WuleiCost + keep && (A.FlAltarOn || rng.Next() < .3f + .4f * sk)) S.CastWulei(A, T2);
            else if (L.Gouhun && d <= FuluTune.GouhunRange * .9f && A.Ling >= FuluTune.GouhunCost + A.FlDebt + keep * .5f && (A.FlPactT > 0 || rng.Next() < .15f + .2f * sk)) S.CastGouhun(A, T2);
            return false;
        }
    }
}
