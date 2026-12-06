using System;
using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 符箓兵马分三坛(Docs/SETTINGS_符箓门派.md 2.1, 2026-12-07 策划定): 法扇 / 法坛召的是中坛兵马(护坛兵、雷兵、神将), 神将会本门五行神通(门派 → 五行查 FuluTune.SectWx);
    /// 上坛天将只出自关卡明确设了「能请上坛」的法坛(FlSite.Shangtan), 与修士无差别(修士白板)。
    /// </summary>
    public class FuluTierTests
    {
        const float Dt = 1f / 60;
        static Loadout Lo(Action<Loadout> f) { var L = Gear.Empty(); f(L); return L; }
        static void Pin(Sim sim, Actor a, Vec3 pos) { a.Pos = pos; a.Vel = Vec3.Zero; a.Kb = Vec3.Zero; sim.UpdateBoxes(a); }
        static void Ground(Sim sim, Actor a, Vec3 pos) { a.Fly = false; a.OnGround = true; Pin(sim, a, pos); }
        static void Run(Sim sim, float sec, Action each = null) { for (float t = 0; t < sec; t += Dt) { each?.Invoke(); sim.Step(Dt); } }
        static Vec3 Spot(FlSite s) => new Vec3(s.Pos.X, s.Pos.Y, s.Pos.Z);
        static Actor[] Heaven(Sim sim, Actor c) => sim.Actors.Where(a => a.FlHeavenOf == c && !a.Gone).ToArray();

        /// <summary>开坛(站在坛前按召将, 读条完)。</summary>
        static void Open(Sim sim, Actor p, FlSite site)
        {
            p.Loadout = Lo(L => L.Zhaojiang = true); p.Ling = p.MaxLing; Pin(sim, p, Spot(site));
            Assert.True(sim.StartSummon(p));
            Run(sim, FuluTune.AltarCast + .1f, () => Pin(sim, p, Spot(site)));
            Assert.True(p.FlAltarOn); Assert.Equal(site, p.FlSite);
        }

        /// <summary>改名: 法扇和法坛召的是同一种中坛兵马, 名字跟着三坛走(护坛兵 / 雷兵); 「天兵」「雷将」不再出现在兵马名上。</summary>
        [Fact]
        public void Troop_names_follow_the_three_tiers()
        {
            Assert.Equal("护坛兵", FuluTune.Shield.Name); Assert.Equal("雷兵", FuluTune.Thunder.Name); Assert.Equal("神将", FuluTune.General.Name);
            var (sim, p, _) = H.World(3);
            p.Loadout = Lo(L => L.Zhaojiang = true); p.Ling = p.MaxLing; Pin(sim, p, Vec3.Zero);
            sim.KeyFuluSummon(p); Run(sim, FuluTune.SummonCast + .1f, () => Pin(sim, p, Vec3.Zero));
            Assert.Contains(p.FlTroops, t => t.Name == "护坛兵"); Assert.Contains(p.FlTroops, t => t.Name == "雷兵");
            Assert.DoesNotContain(p.FlTroops, t => t.Name == "天兵" || t.Name == "雷将");
        }

        /// <summary>
        /// 中坛神将会五行神通: 用基础五行诀的「放」(同一套 WxCast: 付法力、走飞行与命中), 哪一行按召唤者门派查表(龙虎坛 = 木: 藤蔓追人定身)。
        /// 表里没有的门派, 神将不会五行; 护坛兵 / 雷兵不会; 冥约会的阴兵(下坛)不会。
        /// </summary>
        [Fact]
        public void General_casts_wuxing_by_summoner_sect()
        {
            var (sim, p, _) = H.World(3);
            p.Sect = "longhu";
            var site = sim.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, false, 2);
            var foe = H.Foe(sim, 0, 10, 0f, Gear.Empty()); foe.MaxHp = foe.Hp = 99999;
            Open(sim, p, site);
            var g = p.FlTroops.Single(t => t.FlKind == FlTroop.General);
            Assert.Equal(Wx.Wood, FuluTune.WxOf("longhu")); Assert.Equal(Wx.Wood, g.FlWx);
            Assert.Equal(MathUtil.JsRound(sim.T.REALMS[p.Realm].Ling * FuluTune.General.LingK), g.MaxLing);
            Assert.All(p.FlTroops.Where(t => t.FlKind != FlTroop.General), t => Assert.Equal(Wx.None, t.FlWx));
            Assert.True(sim.WxCanUse(g)); Assert.False(sim.WxCanUse(p.FlTroops.First(t => t.FlKind == FlTroop.Shield)));
            bool vine = false; float root = 0;
            Run(sim, 6f, () =>
            {
                Pin(sim, p, Spot(site)); Ground(sim, foe, new Vec3(0, 0, 10)); foe.Hp = foe.MaxHp;
                foreach (var t in p.FlTroops) t.FlAtkCd = 9;      // 只看五行: 兵马不近身打(近身打中给受击无敌, 藤蔓会穿过去)
                if (sim.Weapons.Any(w => w.Owner == g && sim.WxTagOf(w) is WxTag tg && tg.Shot && tg.El == Wx.Wood)) vine = true;
                root = MathF.Max(root, foe.RootT);
            });
            Assert.True(g.WxCasts >= 1, "神将没有放五行");
            Assert.True(vine, "神将放出的不是木(藤蔓)");
            Assert.True(root > 0, "藤蔓没有定住脚踏实地的目标");
            Assert.True(g.WxCasts <= 1 + (int)(6f / FuluTune.TroopWxCd), "神将放五行没守冷却");

            // 门派表里没有的: 神将不会五行
            var (s2, q, _) = H.World(3);
            q.Sect = "qingyun";
            var site2 = s2.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, false, 2);
            var foe2 = H.Foe(s2, 0, 10, 0f, Gear.Empty()); foe2.MaxHp = foe2.Hp = 99999;
            Open(s2, q, site2);
            var g2 = q.FlTroops.Single(t => t.FlKind == FlTroop.General);
            Assert.Equal(Wx.None, g2.FlWx); Assert.Equal(0, g2.MaxLing); Assert.False(s2.WxCanUse(g2));
            Run(s2, 4f, () => { Pin(s2, q, Spot(site2)); Ground(s2, foe2, new Vec3(0, 0, 10)); foe2.Hp = foe2.MaxHp; });
            Assert.Equal(0, g2.WxCasts);

            // 冥约会: 下坛阴兵不会五行
            Assert.Equal(Wx.None, FuluTune.WxOf("mingyue"));
            Assert.False(FuluTune.Bone.WxOk || FuluTune.Shade.WxOk);
        }

        /// <summary>
        /// 上坛天将 = 修士白板: 气血、法力、护体真气、速度、法宝飞速都和同境界同小境界、不带心法的修士一样(召唤者的境界与小境界), 不挂系数。
        /// 它是修士不是兵马: 不是幻影、能被锁定、有 AI; 不占兵马上限; 留坛时限到了回天; 这座坛要隔 HeavenCd 秒才能再请。
        /// </summary>
        [Fact]
        public void Heaven_general_is_a_cultivator_baseline()
        {
            var (sim, p, _) = H.World(3);
            p.Realm = 2; p.Stage = 1; sim.ApplyRealm(p);      // 结丹中期的请神者
            var site = sim.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, false, 3, null, shangtan: true);
            Assert.True(site.Shangtan); Assert.True(sim.ShangtanReady(site));
            Open(sim, p, site);
            var hs = Heaven(sim, p);
            Assert.Equal(FuluTune.HeavenN, hs.Length);
            var tr = FuluTune.LonghuSite[3];
            Assert.Equal(tr.Shield + tr.Thunder + tr.General, sim.Actors.Count(a => a.Summoner == p && Sim.IsFuluTroop(a)));      // 中坛兵马照香火出, 天将另算
            Assert.True(p.FlTroops.Count(t => t.FlHeavenOf == null) <= FuluTune.MaxTroops);
            var refA = sim.CreateActor(new ActorSpec { Kind = "ref", Name = "同境界修士", Team = Team.Player, Realm = 2, Stage = 1, Loadout = Gear.Empty() });
            foreach (var h in hs)
            {
                Assert.Equal(p.Realm, h.Realm); Assert.Equal(p.Stage, h.Stage); Assert.Empty(h.Gongfa);
                Assert.Equal(refA.MaxHp, h.MaxHp); Assert.Equal(refA.MaxLing, h.MaxLing); Assert.Equal(refA.MaxQi, h.MaxQi);
                Assert.Equal(refA.St.Pow, h.St.Pow); Assert.Equal(refA.St.Spd, h.St.Spd); Assert.Equal(refA.St.Wspd, h.St.Wspd);
                Assert.Equal(h.MaxHp, h.Hp); Assert.Equal(h.MaxQi, h.Qi);
                Assert.False(h.Phantom); Assert.False(Sim.IsFuluTroop(h)); Assert.NotNull(h.Ai); Assert.True(h.Swords.Count > 0);
                Assert.Equal(FuluTune.HeavenName, h.Name);
            }
            Assert.False(sim.ShangtanReady(site));      // 刚请过: 冷却中
            Assert.InRange(site.ShangReadyT, sim.Time + FuluTune.HeavenCd - .5f, sim.Time + FuluTune.HeavenCd);

            // 留坛时限: 到了就回天, 中坛兵马照旧(法坛的坛期比天将长)
            Run(sim, FuluTune.HeavenDur + .3f, () => { Pin(sim, p, Spot(site)); p.Hp = p.MaxHp; });
            Assert.Empty(Heaven(sim, p)); Assert.True(p.FlAltarOn);
            Assert.DoesNotContain(p.FlTroops, t => t.FlHeavenOf != null);

            // 同一座坛冷却没好: 再开坛只出中坛兵马
            p.FlAltarT = 0; Run(sim, .1f, () => Pin(sim, p, Spot(site)));
            Assert.False(p.FlAltarOn);
            p.FlSummonCd = 0; Open(sim, p, site);
            Assert.Empty(Heaven(sim, p));
            // 冷却过了(这里直接把时刻拨到): 再开坛又请得下
            p.FlAltarT = 0; Run(sim, .1f, () => Pin(sim, p, Spot(site)));
            site.ShangReadyT = sim.Time; p.FlSummonCd = 0; Open(sim, p, site);
            Assert.Equal(FuluTune.HeavenN, Heaven(sim, p).Length);
        }

        /// <summary>天将是修士: 会自己找敌方修士打(AI 出飞剑), 打死了就散(从场上和施法者的兵马里清掉); 施法者收坛 / 坛毁时随坛散。</summary>
        [Fact]
        public void Heaven_general_fights_and_goes_with_the_altar()
        {
            var (sim, p, _) = H.World(5);
            var site = sim.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, false, 1, null, shangtan: true);
            var foe = H.Foe(sim, 0, 12, 0f, Gear.Empty()); foe.MaxHp = foe.Hp = 99999;
            Open(sim, p, site);
            var h = Heaven(sim, p).Single();
            bool shot = false;
            Run(sim, 8f, () => { Pin(sim, p, Spot(site)); p.Hp = p.MaxHp; Ground(sim, foe, new Vec3(0, 0, 12)); if (sim.Weapons.Any(w => w.Owner == h && w.State == WState.Fly)) shot = true; });
            Assert.True(shot, "天将没有出手");
            Assert.True(foe.Hp < foe.MaxHp || foe.Qi < foe.MaxQi, "天将没打到人");
            sim.HurtActor(h, h.Hp + h.Qi + 999, foe.Chest);
            Run(sim, .6f, () => Pin(sim, p, Spot(site)));
            Assert.DoesNotContain(h, sim.Actors); Assert.DoesNotContain(h, p.FlTroops);
            Assert.True(p.FlAltarOn);      // 中坛兵马还在

            // 坛毁: 天将随坛散
            p.FlAltarT = 0; Run(sim, .1f, () => Pin(sim, p, Spot(site)));
            site.ShangReadyT = sim.Time; p.FlSummonCd = 0; Open(sim, p, site);
            var h2 = Heaven(sim, p).Single();
            sim.DamageStructure(site.S, site.S.MaxHp + 1, foe);
            Run(sim, .1f, () => Pin(sim, p, Spot(site)));
            Assert.DoesNotContain(h2, sim.Actors); Assert.False(p.FlAltarOn);
        }

        /// <summary>请上坛看坛, 不看香火: 没设「能请上坛」的坛(香火 3 的城隍庙也一样)请不下天将; 设了的坛香火 1 也请得下; 法扇、契坛都没有上坛。</summary>
        [Theory, InlineData(1), InlineData(2), InlineData(3)]
        public void Only_shangtan_altars_call_heaven(int xiang)
        {
            var (sim, p, _) = H.World(3);
            var site = sim.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, false, xiang);
            Assert.False(site.Shangtan); Assert.False(sim.ShangtanReady(site));
            Open(sim, p, site);
            Assert.Empty(Heaven(sim, p));

            var (s2, q, _) = H.World(3);
            var up = s2.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, false, xiang, "承天殿", shangtan: true);
            Assert.Equal("法坛·承天殿", up.S.Name);
            Open(s2, q, up);
            Assert.Equal(FuluTune.HeavenN, Heaven(s2, q).Length);

            // 法扇(随身令旗)没有上坛
            var (s3, f, _) = H.World(3);
            f.Loadout = Lo(L => L.Zhaojiang = true); f.Ling = f.MaxLing; Pin(s3, f, Vec3.Zero);
            s3.KeyFuluSummon(f); Run(s3, FuluTune.SummonCast + .1f, () => Pin(s3, f, Vec3.Zero));
            Assert.True(f.FlAltarOn); Assert.Empty(Heaven(s3, f));

            // 契坛设了也不算(上坛只对龙虎坛的法坛)
            var (s4, _, _) = H.World(3);
            var yin = s4.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, true, xiang, null, shangtan: true);
            Assert.False(yin.Shangtan);
        }
    }
}
