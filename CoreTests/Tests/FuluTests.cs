using System;
using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>符箓两派(Sim.Fulu.cs): 召将 / 立契 / 五雷符 / 勾魂符 —— 兵马数量上限与清场、代价(守坛之戒 / 欠债)、玩家与 AI 同一套规则。</summary>
    public class FuluTests
    {
        const float Dt = 1f / 60;
        static Loadout Lo(Action<Loadout> f) { var L = Gear.Empty(); f(L); return L; }
        static void Pin(Sim sim, Actor a, Vec3 pos) { a.Pos = pos; a.Vel = Vec3.Zero; a.Kb = Vec3.Zero; sim.UpdateBoxes(a); }
        static int Troops(Sim sim, Actor c) => sim.Actors.Count(a => a.Summoner == c && Sim.IsFuluTroop(a));
        static void Run(Sim sim, float sec, Action each = null) { for (float t = 0; t < sec; t += Dt) { each?.Invoke(); sim.Step(Dt); } }

        /// <summary>法扇立坛要站定读条; 兵马按盟威箓层数(没修 = 1 盾 1 雷), 坛期满后全部从场上清掉。</summary>
        [Fact]
        public void Longhu_summon_forms_up_and_is_cleared_when_altar_ends()
        {
            var (sim, p, _) = H.World(3);
            p.Loadout = Lo(L => L.Zhaojiang = true); p.Ling = p.MaxLing; Pin(sim, p, new Vec3(0, 0, 0));
            int n0 = sim.Actors.Count;
            sim.KeyFuluSummon(p);
            Assert.Equal(p.MaxLing - FuluTune.SummonCost, p.Ling, 2);
            Assert.True(p.RootT > 0);      // 站定读条
            Assert.Equal(0, Troops(sim, p));
            Run(sim, FuluTune.SummonCast + .1f);
            Assert.True(p.FlAltarOn);
            Assert.Null(Sim.FixedSiteOf(p)); Assert.True(p.FlSite.Temp);      // 没有法坛: 法扇(随身令旗)
            Assert.Equal(FuluTune.SummonDur, p.FlDurMax);
            Assert.Equal(1, sim.Actors.Count(a => a.Summoner == p && a.FlKind == FlTroop.Shield));
            Assert.Equal(1, sim.Actors.Count(a => a.Summoner == p && a.FlKind == FlTroop.Thunder));
            foreach (var t in p.FlTroops) { Assert.True(t.Phantom); Assert.Null(t.Ai); Assert.Equal(MathUtil.JsRound(sim.T.REALMS[p.Realm].Hp * FuluTune.Of(t.FlKind).HpK), t.MaxHp); Assert.Equal(0, t.MaxQi); }
            p.Ling = 0; sim.KeyFuluSummon(p); Assert.Equal(2, Troops(sim, p));      // 坛已立: 不能再召
            Run(sim, FuluTune.SummonDur + .5f, () => Pin(sim, p, new Vec3(0, 0, 0)));
            Assert.False(p.FlAltarOn);
            Assert.Equal(n0, sim.Actors.Count);      // 兵马已从场上清掉
            Assert.Empty(p.FlTroops);
        }

        /// <summary>法扇: 盟威箓层数决定兵马数(1 盾 1 雷 ~ 2 盾 2 雷), 不超过上限。</summary>
        [Theory, InlineData(1, 1, 1), InlineData(3, 2, 1), InlineData(4, 2, 2), InlineData(9, 2, 2)]
        public void Longhu_troop_count_follows_gongfa_level(int lv, int shields, int thunders)
        {
            var (sim, p, _) = H.World(3);
            p.Loadout = Lo(L => L.Zhaojiang = true); p.Gongfa.Add(new GongfaLv("mengwei", lv)); sim.CalcStats(p); p.Ling = p.MaxLing;
            sim.KeyFuluSummon(p); Run(sim, FuluTune.SummonCast + .1f, () => Pin(sim, p, Vec3.Zero));
            Assert.Equal(shields, p.FlTroops.Count(t => t.FlKind == FlTroop.Shield));
            Assert.Equal(thunders, p.FlTroops.Count(t => t.FlKind == FlTroop.Thunder));
            Assert.True(p.FlTroops.Count <= FuluTune.MaxTroops);
        }

        /// <summary>守坛之戒: 离坛 22 米外累计 2 秒, 兵马散去, 召将冷却再加 12 秒。</summary>
        [Fact]
        public void Leaving_the_altar_breaks_the_pact()
        {
            var (sim, p, _) = H.World(3);
            p.Loadout = Lo(L => L.Zhaojiang = true); p.Ling = p.MaxLing; Pin(sim, p, Vec3.Zero);
            sim.KeyFuluSummon(p); Run(sim, FuluTune.SummonCast + .1f, () => Pin(sim, p, Vec3.Zero));
            Assert.Equal(2, Troops(sim, p));
            Run(sim, 1.5f, () => Pin(sim, p, new Vec3(0, 0, 30)));
            Assert.True(p.FlAltarOn);      // 1.5 秒: 还没犯戒
            Run(sim, .7f, () => Pin(sim, p, new Vec3(0, 0, 30)));
            Assert.False(p.FlAltarOn);
            Run(sim, .1f);
            Assert.Equal(0, Troops(sim, p));
            Assert.True(p.FlSummonCd > FuluTune.SummonCd + FuluTune.BreachCd - 4f);
        }

        /// <summary>立契: 先付定金, 欠债 = 最大法力 30%; 契满结账先扣法力。</summary>
        [Fact]
        public void Pact_debt_is_paid_from_mana_at_the_end()
        {
            var (sim, p, _) = H.World(3);
            p.Loadout = Lo(L => L.Liqi = true); p.Ling = p.MaxLing; Pin(sim, p, Vec3.Zero);
            sim.KeyFuluSummon(p); Run(sim, FuluTune.PactCast + .05f, () => Pin(sim, p, Vec3.Zero));
            Assert.Equal(3, Troops(sim, p));      // 黄铜瓶: 冥契 1 层 3 只
            Assert.Equal(FuluTune.PactDur, p.FlDurMax);
            Assert.Equal(MathF.Round(p.MaxLing * FuluTune.PactDebtK), p.FlDebt);
            p.Ling = 80; float debt = p.FlDebt;
            p.FlPactT = .05f; Run(sim, .2f, () => { Pin(sim, p, Vec3.Zero); p.Ling = MathF.Min(p.Ling, 80); });
            Assert.Equal(80 - debt, p.Ling, 0);
            Assert.Equal(0, Troops(sim, p));
        }

        /// <summary>付不起: 法力不够的部分骨军反咬主人扣气血, 但不致死。再按一次 = 提前收兵结账。</summary>
        [Fact]
        public void Unpaid_debt_is_taken_from_blood_but_not_lethal()
        {
            var (sim, p, _) = H.World(3);
            p.Loadout = Lo(L => L.Liqi = true); p.Ling = p.MaxLing; Pin(sim, p, Vec3.Zero);
            sim.KeyFuluSummon(p); Run(sim, .4f, () => Pin(sim, p, Vec3.Zero));
            float debt = p.FlDebt; Assert.True(debt > 10);
            p.Ling = 5; float hp0 = p.Hp;
            sim.KeyFuluSummon(p);      // 收兵
            Assert.Equal(0, p.Ling, 2);
            Assert.Equal(hp0 - (debt - 5), p.Hp, 1);
            Assert.Equal(0, p.FlPactT);
            p.FlSummonCd = 0; p.Ling = p.MaxLing; sim.KeyFuluSummon(p); Run(sim, .4f);
            p.Ling = 0; p.Hp = 3; sim.KeyFuluSummon(p);
            Assert.Equal(1, p.Hp, 2);      // 不致死
            Assert.False(p.Dead);
        }

        /// <summary>骨卒咬人: 伤害抵债; 主人倒下后乱咬一阵, 随后散去清场。</summary>
        [Fact]
        public void Bones_bite_pay_debt_and_riot_after_master_falls()
        {
            var (sim, p, _) = H.World(3);
            var foe = H.Foe(sim, 0, 6, .7f, Gear.Empty()); foe.Ai.Skill = 0; foe.Ai.DefP = 0;      // 木桩: 不还手
            foe.MaxHp = foe.Hp = 9999; foe.MaxQi = foe.Qi = 0;
            p.Loadout = Lo(L => L.Liqi = true); p.Ling = p.MaxLing; Pin(sim, p, Vec3.Zero);
            sim.KeyFuluSummon(p); float debt0 = 0;
            Run(sim, 6f, () => { Pin(sim, p, Vec3.Zero); Pin(sim, foe, new Vec3(0, 0, 6)); if (debt0 == 0) debt0 = p.FlDebt; });
            Assert.True(foe.Hp < 9999, "骨卒没咬到人");
            Assert.True(p.FlDebt < debt0, "咬出的伤害没有抵债");
            Assert.Equal(MathF.Min(debt0, 9999 - foe.Hp), debt0 - p.FlDebt, 0);      // 咬出 1 点伤害抵 1 点债(抵完为止)
            int n = Troops(sim, p); Assert.True(n > 0);
            p.Hp = 0; p.Dead = true; sim.Mode = GameMode.Fight;      // 主人倒下(测试里直接标死, 不进结算)
            Run(sim, .2f);
            Assert.All(p.FlTroops, t => Assert.True(t.FlRiotT > 0));
            Run(sim, FuluTune.RiotT + .5f);
            Assert.Equal(0, Troops(sim, p));
        }

        /// <summary>五雷符: 预警后落在起手时目标的位置; 站着不动挨一下, 走开就躲掉; 举盾挡得住(扣法力)。</summary>
        [Fact]
        public void Wulei_hits_after_warning_can_be_dodged_or_blocked()
        {
            var (sim, p, _) = H.World(3);
            var foe = H.Foe(sim, 0, 20, .7f, Lo(L => { L.Guard = true; })); foe.Ai.Skill = 0; foe.Ai.DefP = 0; foe.MaxQi = foe.Qi = 0; foe.MaxHp = foe.Hp = 500;
            p.Loadout = Lo(L => L.Wulei = true); p.Ling = p.MaxLing; Pin(sim, p, Vec3.Zero);
            Assert.True(sim.CastWulei(p, foe));
            Assert.Equal(p.MaxLing - FuluTune.WuleiCost, p.Ling, 2);
            Run(sim, FuluTune.WuleiWarn + .05f, () => { Pin(sim, p, Vec3.Zero); Pin(sim, foe, new Vec3(0, 0, 20)); });
            float dmg = sim.T.Sword.Dmg * FuluTune.WuleiDmgK * sim.RealmDmgK(p, foe) / foe.St.Pow;
            Assert.Equal(500 - dmg, foe.Hp, 1);
            Assert.False(sim.CastWulei(p, foe));      // 冷却
            p.FlTalCd = 0; foe.Invuln = 0; float hp1 = foe.Hp;
            Assert.True(sim.CastWulei(p, foe));
            Run(sim, FuluTune.WuleiWarn + .05f, () => { Pin(sim, p, Vec3.Zero); Pin(sim, foe, new Vec3(6, 0, 20)); });      // 走开 6 米
            Assert.Equal(hp1, foe.Hp, 2);
            // 举着防御法宝: 雷从头顶落, 不看朝向, 挡下(扣法力)
            var (w2, me, _) = H.World(4);
            var caster = H.Foe(w2, 0, 20, .7f, Lo(L => L.Wulei = true)); caster.Ai.Skill = 0; caster.Ling = caster.MaxLing;
            me.Loadout = Lo(L => L.Jade = true); w2.ApplyGear(me, me.Loadout, null); me.MaxQi = me.Qi = 0; me.Ling = me.MaxLing; Pin(w2, me, Vec3.Zero);
            w2.GuardDown(me, DefKind.Jade); Run(w2, .5f, () => Pin(w2, me, Vec3.Zero));
            Assert.True(me.ShieldUp);
            float hp2 = me.Hp, l0 = me.Ling; caster.FlTalCd = 0;
            Assert.True(w2.CastWulei(caster, me));
            Run(w2, FuluTune.WuleiWarn + .05f, () => Pin(w2, me, Vec3.Zero));
            Assert.Equal(hp2, me.Hp, 2);
            Assert.True(me.Ling < l0 - 3, "挡雷没有扣法力");
        }

        /// <summary>勾魂符: 追着目标飞, 命中挂勾魂; 被勾魂的人死了 → 债清, 回法力。</summary>
        [Fact]
        public void Gouhun_marks_and_clears_debt_on_kill()
        {
            var (sim, p, _) = H.World(3);
            var foe = H.Foe(sim, 0, 15, .7f, Gear.Empty()); foe.Ai.Skill = 0; foe.Ai.DefP = 0; foe.MaxQi = foe.Qi = 0;
            p.Loadout = Lo(L => { L.Liqi = true; L.Gouhun = true; }); p.Ling = p.MaxLing; Pin(sim, p, Vec3.Zero);
            sim.KeyFuluSummon(p); Run(sim, .4f, () => { Pin(sim, p, Vec3.Zero); Pin(sim, foe, new Vec3(0, 0, 15)); });
            Assert.True(p.FlDebt > 0);
            Assert.True(sim.CastGouhun(p, foe));
            Run(sim, .6f, () => { Pin(sim, p, Vec3.Zero); Pin(sim, foe, new Vec3(3, 0, 15)); });
            Assert.Equal(foe, p.FlMark);
            float ling = p.Ling; sim.KillActor(foe);
            Run(sim, .5f, () => Pin(sim, p, Vec3.Zero));      // 击杀有顿帧
            Assert.Equal(0, p.FlDebt);
            Assert.True(p.Ling > ling);
            Assert.Null(p.FlMark);
        }

        /// <summary>兵马不算胜负、不能被锁定; 修士 AI 不把远处的兵马当目标。</summary>
        [Fact]
        public void Troops_do_not_count_for_victory_and_are_not_lockable()
        {
            var (sim, p, _) = H.World(3);
            var foe = H.Foe(sim, 0, 30, .7f, Lo(L => L.Zhaojiang = true)); foe.Ling = foe.MaxLing;
            sim.HasFoes = true; Pin(sim, p, Vec3.Zero);
            Assert.True(sim.StartSummon(foe));
            Run(sim, FuluTune.SummonCast + .1f, () => Pin(sim, p, Vec3.Zero));
            Assert.Equal(2, Troops(sim, foe));
            foreach (var t in foe.FlTroops) Assert.True(t.Phantom);      // 锁定/胜负/凡人兵都按幻影排除(同羽灯鸟妖)
            Run(sim, .1f, () => Pin(sim, p, Vec3.Zero));
            Assert.Equal(1, sim.EAlive);      // 两个兵马在场, 只算主人一个
            sim.KillActor(foe);
            Run(sim, .3f, () => Pin(sim, p, Vec3.Zero));
            Assert.Equal(0, sim.EAlive);      // 主人一倒, 兵马不拖胜负(坛也随之收起)
            Assert.Equal(0, Troops(sim, foe));
        }

        /// <summary>AI 与玩家同一套规则: 敌方修士在射程内、法力够才召/立契; 法力不够留底就不放。</summary>
        [Fact]
        public void Ai_summons_with_same_rules_and_keeps_mana()
        {
            foreach (var sect in Sects.FuluIds)
            {
                var (sim, p, _) = H.World(5);
                var foe = H.Foe(sim, 0, 14, .8f, Sects.LoadoutOf(sect)); Sects.Apply(foe, sect, 1); sim.CalcStats(foe); foe.Ling = foe.MaxLing;
                p.Loadout = Gear.Empty(); p.MaxHp = p.Hp = 9999;
                bool summoned = false;
                Run(sim, 6f, () => { Pin(sim, p, Vec3.Zero); if (foe.FlTroops.Count > 0) summoned = true; });
                Assert.True(summoned, sect + " AI 没有召兵");
                Assert.True(foe.FlTroops.Count <= FuluTune.MaxTroops);

                var (sim2, p2, _) = H.World(5);
                var poor = H.Foe(sim2, 0, 14, .8f, Sects.LoadoutOf(sect)); Sects.Apply(poor, sect, 1); sim2.CalcStats(poor);
                p2.Loadout = Gear.Empty(); p2.MaxHp = p2.Hp = 9999;
                float need = sect == "longhu" ? FuluTune.SummonCost + poor.MaxLing * .2f : FuluTune.PactDown + poor.MaxLing * FuluTune.PactDebtK + poor.MaxLing * .1f;
                Run(sim2, 4f, () => { Pin(sim2, p2, Vec3.Zero); poor.Ling = MathF.Min(poor.Ling, need - 2); });
                Assert.Empty(poor.FlTroops);
                Assert.Equal(0, poor.FlPactT);
            }
        }

        /// <summary>符箓两派的门派配置都过槽位校验, 新件都在背包里有名字。</summary>
        [Fact]
        public void Fulu_sects_have_legal_kits_and_names()
        {
            var T = new Tuning();
            foreach (var sect in Sects.FuluIds)
            {
                var err = new System.Collections.Generic.List<string>(); Gear.SlotErrors(Sects.LoadoutOf(sect), Sects.GongfaOf(sect).Count, T, err, sect);
                Assert.Empty(err);
                Assert.NotEqual("青云", Sects.Name(sect));
                foreach (var g in Sects.GongfaOf(sect)) Assert.True(T.GONGFA.ContainsKey(g.Id), g.Id);
            }
            Assert.True(Sects.IsEvil("mingyue")); Assert.False(Sects.IsEvil("longhu"));
            foreach (var id in new[] { "zhaojiang", "liqi", "wulei", "gouhun" }) Assert.NotEqual(id, Gear.Name(Gear.Find(id), T));
        }
    }
}
