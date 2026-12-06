using System;

namespace Qingyun.Core
{
    public static partial class AiBrain
    {
        /// <summary>
        /// 符箓两派的 AI(HookThink 最前面, 永远返回 false: 移动/防御/其他出手照常交给通用 AI)。调的是玩家按键同一套 Sim 方法, 规则一样。
        /// 不浪费法力: 只对修士用(幻影/兵马/凡人兵不值一张符), 用完至少留两成法力; 冥约会立契前先看付不付得起账(定金 + 欠债)。
        /// 有坛用坛(Sim.Fulu.Site.cs): 召兵冷却好了、法力够, 己方能用的法坛 / 契坛在 SiteSeek 米内、目标也在坛的这片地方, 就先走到坛前开坛 / 签契(走的路上不用法扇 / 黄铜瓶); 没坛才随身召。
        /// 龙虎坛: 有敌方修士在 4~28 米内就用法扇立坛; 坛立着时五雷符必放(既打人又下令), 没坛时按技巧值抽签放。
        /// 冥约会: 敌方修士在 26 米内、法力够还债就开瓶立契; 契期内勾魂符打目标(法力要留够还债)。
        /// 所有修士 AI(不分门派): 敌方的坛正有人用着、坛就在身边的战团里, 按技巧值抽签朝坛身放飞剑(敌方没有打不坏的东西)。
        /// </summary>
        static bool AiFulu(Actor A, float dt, IWorldView w, IActorActions act, ref InputFrame fr)
        {
            if (!A.IsPlayer && !A.Phantom) AiHitSite(A, dt, w, act);
            var L = A.Loadout; if (!(L.Zhaojiang || L.Liqi || L.Wulei || L.Gouhun) || A.IsPlayer || A.Phantom) return false;
            var S = w as Sim; if (S == null) return false;
            A.FlAiT -= dt; if (A.FlAiT > 0) return false;
            A.FlAiT = .5f;
            var ai = A.Ai; var rng = w.Rng; float sk = ai.Skill; var T2 = A.Target;
            bool ok = Sim.FuluFoe(T2) && T2.Team != A.Team && !T2.Hid;
            float d = ok ? A.Chest.DistanceTo(T2.Chest) : 999, keep = A.MaxLing * .2f;
            if (!ok || A.Stagger > 0 || A.CtlW != null || A.FlCastT > 0) { if (!ok) A.FlGoSite = null; return false; }
            float need = L.Liqi ? FuluTune.PactDown + A.MaxLing * FuluTune.PactDebtK + keep * .5f : FuluTune.SummonCost + keep;
            bool idle = (L.Zhaojiang || L.Liqi) && !A.FlAltarOn && A.FlPactT <= 0 && A.FlSummonCd <= 0 && A.Ling >= need;
            var site = idle && !S.FlSiteOffLimits(A) ? S.FuluSiteFor(A, FuluTune.SiteSeek) : null;
            if (site != null && T2.Pos.DistanceTo(site.Pos) < FuluTune.SiteSeek)
            {
                A.FlGoSite = site;
                float dx = site.Pos.X - A.Pos.X, dz = site.Pos.Z - A.Pos.Z;
                if (dx * dx + dz * dz <= FuluTune.AltarNear * FuluTune.AltarNear * .8f && (L.Liqi ? S.StartPact(A) : S.StartSummon(A))) { A.FlGoSite = null; return false; }
            }
            else
            {
                A.FlGoSite = null;
                if (L.Zhaojiang && idle && d > 4 && d < 28 && rng.Next() < .4f + .5f * sk)
                { if (S.StartSummon(A)) return false; }
                if (L.Liqi && idle && d < 26 && rng.Next() < .4f + .5f * sk)
                { if (S.StartPact(A)) return false; }
            }
            if (A.FlTalCd > 0) return false;
            if (L.Wulei && d <= FuluTune.WuleiRange * .9f && A.Ling >= FuluTune.WuleiCost + keep && (A.FlAltarOn || rng.Next() < .3f + .4f * sk)) S.CastWulei(A, T2);
            else if (L.Gouhun && d <= FuluTune.GouhunRange * .9f && A.Ling >= FuluTune.GouhunCost + A.FlDebt + keep * .5f && (A.FlPactT > 0 || rng.Next() < .15f + .2f * sk)) S.CastGouhun(A, T2);
            return false;
        }

        /// <summary>
        /// 拆敌方的坛(敌我同一套, 不看门派): 每 .6 秒判一次; 敌方的坛正有人在用、坛身 30 米内、我没有目标或目标就在坛边 14 米内(打的就是守坛的人),
        /// 飞剑冷却好了、法力过三成, 按技巧值抽签(.25 + .35 × 技巧)朝坛身中心放一把飞剑(同玩家对着坛放剑, 撞上坛身就掉耐久)。
        /// </summary>
        static void AiHitSite(Actor A, float dt, IWorldView w, IActorActions act)
        {
            var S = w as Sim; if (S == null || S.FuluSites.Count == 0 || A.Ai == null || A.FlKind != FlTroop.None) return;
            A.FlHitT -= dt; if (A.FlHitT > 0) return;
            A.FlHitT = .6f;
            if (A.SwordCd > 0 || A.Stagger > 0 || A.Ling < A.MaxLing * .3f || A.CtlW != null) return;
            var s = S.EnemySiteInUse(A, 30f); if (s == null) return;
            var T2 = A.Target; if (T2 != null && !T2.Dead && T2.Pos.DistanceTo(s.Center) > 14f) return;
            if (w.Rng.Next() > .25f + .35f * A.Ai.Skill) return;
            act.FireSword(A, s.Center, null, null, false);
        }
    }
}
