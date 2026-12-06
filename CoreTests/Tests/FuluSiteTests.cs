using System;
using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 符箓的固定坛(Sim.Fulu.Site.cs): 龙虎坛的法坛 / 冥约会的契坛。坛前召的兵马多、强、留得久(按香火 / 祭品分档), 随身的法扇 / 黄铜瓶弱;
    /// 坛能被敌方打坏, 坛毁兵马散; 守坛之戒照旧; AI 有坛就走到坛前召, 没坛用法扇。
    /// </summary>
    public class FuluSiteTests
    {
        const float Dt = 1f / 60;
        static Loadout Lo(Action<Loadout> f) { var L = Gear.Empty(); f(L); return L; }
        static void Pin(Sim sim, Actor a, Vec3 pos) { a.Pos = pos; a.Vel = Vec3.Zero; a.Kb = Vec3.Zero; sim.UpdateBoxes(a); }
        static int Troops(Sim sim, Actor c) => sim.Actors.Count(a => a.Summoner == c && Sim.IsFuluTroop(a));
        static int Kind(Actor c, FlTroop k) => c.FlTroops.Count(t => t.FlKind == k);
        static void Run(Sim sim, float sec, Action each = null) { for (float t = 0; t < sec; t += Dt) { each?.Invoke(); sim.Step(Dt); } }
        static Vec3 Spot(FlSite s) => new Vec3(s.Pos.X, s.Pos.Y, s.Pos.Z);

        /// <summary>站在法坛前按召将 = 都功印开坛(读条 2 秒), 兵马按香火出; 离坛远了按同一个键 = 法扇(1 盾 1 雷, 16 秒)。法坛的兵马更多、更强(有神将)、留得更久。</summary>
        [Fact]
        public void Altar_summon_is_stronger_than_fan()
        {
            var (sim, p, _) = H.World(3);
            var site = sim.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, false, 2);
            p.Loadout = Lo(L => L.Zhaojiang = true); p.Ling = p.MaxLing; Pin(sim, p, Spot(site));
            Assert.True(sim.StartSummon(p));
            Assert.Equal(FuluTune.AltarCast, p.FlCastT, 3);
            Assert.Equal(p, site.User);      // 读条时就占住
            Run(sim, FuluTune.SummonCast + .1f, () => Pin(sim, p, Spot(site)));
            Assert.False(p.FlAltarOn);       // 开坛比法扇慢
            Run(sim, FuluTune.AltarCast - FuluTune.SummonCast, () => Pin(sim, p, Spot(site)));
            Assert.True(p.FlAltarOn); Assert.Equal(site, p.FlSite);
            var tr = FuluTune.LonghuSite[2];
            Assert.Equal(tr.Shield, Kind(p, FlTroop.Shield)); Assert.Equal(tr.Thunder, Kind(p, FlTroop.Thunder)); Assert.Equal(tr.General, Kind(p, FlTroop.General));
            Assert.Equal(tr.Dur, p.FlDurMax); Assert.Equal(FuluTune.AltarCd, p.FlSummonCd, 0);
            int altarN = Troops(sim, p);

            var (s2, q, _) = H.World(3);
            s2.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, false, 2);
            q.Loadout = Lo(L => L.Zhaojiang = true); q.Ling = q.MaxLing; Pin(s2, q, new Vec3(12, 0, 12));      // 离坛 12 米: 不在坛前
            Assert.True(s2.StartSummon(q));
            Assert.Equal(FuluTune.SummonCast, q.FlCastT, 3);
            Run(s2, FuluTune.SummonCast + .1f, () => Pin(s2, q, new Vec3(12, 0, 12)));
            Assert.True(q.FlAltarOn); Assert.True(q.FlSite != null && q.FlSite.Temp);      // 法扇: 随身令旗
            Assert.True(Troops(s2, q) < altarN, "法扇的兵马不比法坛少");
            Assert.True(q.FlDurMax < p.FlDurMax, "法扇的兵马不比法坛留得短");
            Assert.Equal(0, Kind(q, FlTroop.General));      // 神将只出自法坛
            Assert.True(FuluTune.General.HpK > FuluTune.Shield.HpK && FuluTune.General.DmgK > FuluTune.Shield.DmgK);
        }

        /// <summary>香火越足, 兵马越多、档次越高、留得越久(临时坛 &lt; 宫观坛 &lt; 城隍庙); 同一种兵马各处一样(气血只看境界)。</summary>
        [Theory, InlineData(1), InlineData(2), InlineData(3)]
        public void Xiang_decides_troops(int xiang)
        {
            var (sim, p, _) = H.World(3);
            var site = sim.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, false, xiang);
            p.Loadout = Lo(L => L.Zhaojiang = true); p.Ling = p.MaxLing; Pin(sim, p, Spot(site));
            sim.KeyFuluSummon(p); Run(sim, FuluTune.AltarCast + .1f, () => Pin(sim, p, Spot(site)));
            var tr = FuluTune.LonghuSite[xiang];
            Assert.Equal(tr.Shield + tr.Thunder + tr.General, Troops(sim, p));
            Assert.Equal(tr.General, Kind(p, FlTroop.General));
            Assert.True(Troops(sim, p) <= FuluTune.MaxTroops);
            foreach (var t in p.FlTroops) Assert.Equal(MathUtil.JsRound(sim.T.REALMS[p.Realm].Hp * FuluTune.Of(t.FlKind).HpK), t.MaxHp);
            if (xiang > 1)
            {
                var lo = FuluTune.LonghuSite[xiang - 1];
                Assert.True(tr.Shield + tr.Thunder + tr.General > lo.Shield + lo.Thunder + lo.General || tr.General > lo.General);
                Assert.True(tr.Dur > lo.Dur);
                var ml = FuluTune.MingyueSite[xiang - 1]; var mh = FuluTune.MingyueSite[xiang];
                Assert.True(mh.Bone + mh.Shade > ml.Bone + ml.Shade && mh.Dur > ml.Dur);
            }
        }

        /// <summary>坛能被敌方打坏(场景不可破坏也一样), 坛毁兵马当场散; 自己人打不坏自己的坛; 坛毁了不能再开。</summary>
        [Fact]
        public void Destroyed_altar_disperses_troops()
        {
            var (sim, p, _) = H.World(3);
            var foe = H.Foe(sim, 0, 30, .7f, Gear.Empty()); foe.Ai.Skill = 0;
            var site = sim.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, false, 1);
            Assert.Contains(site.S, sim.Env.Structures);
            p.Loadout = Lo(L => L.Zhaojiang = true); p.Ling = p.MaxLing; Pin(sim, p, Spot(site));
            sim.KeyFuluSummon(p); Run(sim, FuluTune.AltarCast + .1f, () => { Pin(sim, p, Spot(site)); Pin(sim, foe, new Vec3(0, 0, 30)); });
            Assert.True(Troops(sim, p) > 0);
            sim.DamageStructure(site.S, 9999, p);      // 自己人
            Assert.False(site.Down);
            sim.DamageStructure(site.S, site.S.MaxHp * .5f, foe);
            Assert.False(site.Down); Assert.True(site.S.Hp < site.S.MaxHp);
            sim.DamageStructure(site.S, site.S.MaxHp, foe);
            Assert.True(site.Down);
            Assert.False(p.FlAltarOn); Assert.Null(p.FlSite); Assert.Null(site.User);
            Assert.DoesNotContain(site.S, sim.Env.Structures);
            Run(sim, .1f, () => Pin(sim, p, Spot(site)));
            Assert.Equal(0, Troops(sim, p));
            p.FlSummonCd = 0; p.Ling = p.MaxLing; sim.KeyFuluSummon(p);
            Assert.Equal(FuluTune.SummonCast, p.FlCastT, 3);      // 坛没了: 只能用法扇
        }

        /// <summary>敌方的飞剑撞上坛身就掉耐久(同打别的建筑); 自己一方的飞剑穿过去。</summary>
        [Fact]
        public void Swords_hit_enemy_altar_and_pass_own()
        {
            var (sim, p, _) = H.World(3);
            var site = sim.PlaceFuluAltar(new Vec3(0, 0, 10), 0, Team.Enemy, false, 1);
            p.Loadout = Lo(L => L.Swords = 1); sim.ApplyGear(p, p.Loadout, null); p.Ling = p.MaxLing; Pin(sim, p, new Vec3(0, 0, 0));
            float hp0 = site.S.Hp; bool hit = false;
            for (int k = 0; k < 4 && !hit; k++)
            {
                p.SwordCd = 0; sim.FireSword(p, site.Center, null, null, false);
                Run(sim, 1f, () => Pin(sim, p, Vec3.Zero)); hit = site.S.Hp < hp0;
            }
            Assert.True(hit, "飞剑打不到敌方的坛");
            var (s2, q, _) = H.World(3);
            var own = s2.PlaceFuluAltar(new Vec3(0, 0, 10), 0, Team.Player, false, 1);
            q.Loadout = Lo(L => L.Swords = 1); s2.ApplyGear(q, q.Loadout, null); q.Ling = q.MaxLing; Pin(s2, q, Vec3.Zero);
            q.SwordCd = 0; s2.FireSword(q, own.Center, null, null, false);
            Run(s2, 1f, () => Pin(s2, q, Vec3.Zero));
            Assert.Equal(own.S.MaxHp, own.S.Hp);
        }

        /// <summary>守坛之戒照旧: 开了法坛的人离坛 22 米外累计 2 秒 = 犯戒, 兵马散, 冷却加罚; 坛让出来。</summary>
        [Fact]
        public void Leaving_fixed_altar_breaks_the_pact()
        {
            var (sim, p, _) = H.World(3);
            var site = sim.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, false, 3);
            p.Loadout = Lo(L => L.Zhaojiang = true); p.Ling = p.MaxLing; Pin(sim, p, Spot(site));
            sim.KeyFuluSummon(p); Run(sim, FuluTune.AltarCast + .1f, () => Pin(sim, p, Spot(site)));
            Assert.True(p.FlAltarOn);
            Run(sim, 1.5f, () => Pin(sim, p, new Vec3(0, 0, 30)));
            Assert.True(p.FlAltarOn);
            Run(sim, .7f, () => Pin(sim, p, new Vec3(0, 0, 30)));
            Assert.False(p.FlAltarOn);
            Run(sim, .1f);
            Assert.Equal(0, Troops(sim, p));
            Assert.True(p.FlSummonCd > FuluTune.AltarCd + FuluTune.BreachCd - 4f);
            Assert.Null(site.User);
        }

        /// <summary>一座坛同一时间只给一个人用。</summary>
        [Fact]
        public void One_user_per_altar()
        {
            var (sim, p, _) = H.World(3);
            var site = sim.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, false, 2);
            var ally = sim.CreateActor(new ActorSpec { Kind = "ally", Name = "友", Team = Team.Player, Realm = 1, HbR = .5f, X = site.Pos.X + 1, Z = site.Pos.Z, Loadout = Lo(L => L.Zhaojiang = true), Ai = new AiState { Skill = 0 } });
            p.Loadout = Lo(L => L.Zhaojiang = true); p.Ling = p.MaxLing; ally.Ling = ally.MaxLing; Pin(sim, p, Spot(site));
            Assert.True(sim.StartSummon(p));
            Assert.Null(sim.FuluSiteFor(ally, FuluTune.AltarNear));
            Assert.True(sim.StartSummon(ally));
            Assert.Null(ally.FlCastSite);      // 坛有人: 只能用法扇
        }

        /// <summary>冥约会: 契坛签契(读条 1 秒)按祭品出骨卒 + 影卒, 契期长; 黄铜瓶 3 只骨卒 12 秒。欠债规矩一样(最大法力 30%); 契坛被毁 = 骨军散, 照样结账。</summary>
        [Fact]
        public void Mingyue_pact_altar_vs_bottle()
        {
            var (sim, p, _) = H.World(3);
            var site = sim.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, true, 3);
            Assert.StartsWith("契坛", site.S.Name);
            var foe = H.Foe(sim, 0, 40, .7f, Gear.Empty()); foe.Ai.Skill = 0;
            p.Loadout = Lo(L => L.Liqi = true); p.Ling = p.MaxLing; Pin(sim, p, Spot(site));
            sim.KeyFuluSummon(p);
            Assert.Equal(FuluTune.SitePactCast, p.FlCastT, 3);
            Run(sim, FuluTune.SitePactCast + .1f, () => { Pin(sim, p, Spot(site)); Pin(sim, foe, new Vec3(0, 0, 40)); });
            var tr = FuluTune.MingyueSite[3];
            Assert.Equal(tr.Bone, Kind(p, FlTroop.Bone)); Assert.Equal(tr.Shade, Kind(p, FlTroop.Shade));
            Assert.Equal(tr.Dur, p.FlDurMax); Assert.Equal(site, p.FlSite);
            Assert.Equal(MathF.Round(p.MaxLing * FuluTune.PactDebtK), p.FlDebt);
            // 主人走开: 契坛的阴兵守在坛边, 不跟着走; 没有戒律, 契照旧
            Run(sim, 3f, () => { Pin(sim, p, new Vec3(30, 0, 0)); Pin(sim, foe, new Vec3(0, 0, 40)); });
            Assert.True(p.FlPactT > 0);
            Assert.All(p.FlTroops, t => Assert.True(Math.Sqrt((t.Pos.X - site.Pos.X) * (t.Pos.X - site.Pos.X) + (t.Pos.Z - site.Pos.Z) * (t.Pos.Z - site.Pos.Z)) < 8, "阴兵离了契坛"));
            // 契坛被毁: 骨军散, 结账(先扣法力)
            float debt = p.FlDebt; p.Ling = 80;
            sim.DamageStructure(site.S, 99999, foe);
            Assert.True(site.Down); Assert.Equal(0, p.FlPactT); Assert.Equal(80 - debt, p.Ling, 0);
            Run(sim, .1f, () => Pin(sim, p, new Vec3(30, 0, 0)));
            Assert.Equal(0, Troops(sim, p));

            var (s2, q, _) = H.World(3);
            q.Loadout = Lo(L => L.Liqi = true); q.Ling = q.MaxLing; Pin(s2, q, Vec3.Zero);
            s2.KeyFuluSummon(q); Run(s2, FuluTune.PactCast + .05f, () => Pin(s2, q, Vec3.Zero));
            Assert.True(q.FlSite != null && q.FlSite.Temp);      // 黄铜瓶立在地上
            Assert.Equal(FuluTune.BoneCount(1), Troops(s2, q)); Assert.Equal(0, Kind(q, FlTroop.Shade));
            Assert.True(Troops(s2, q) < tr.Bone + tr.Shade && FuluTune.PactDur < FuluTune.MingyueSite[1].Dur);
            Assert.Equal(MathF.Round(q.MaxLing * FuluTune.PactDebtK), q.FlDebt);      // 欠债坛瓶一样
        }

        /// <summary>AI 与玩家同一套: 有己方的坛在附近就走到坛前开坛(兵马按香火出); 没坛就地用法扇。</summary>
        [Theory, InlineData("longhu"), InlineData("mingyue")]
        public void Ai_uses_altar_when_there_is_one(string sect)
        {
            bool yin = sect == "mingyue";
            var (sim, p, _) = H.World(5);
            var site = sim.PlaceFuluAltar(new Vec3(-12, 0, 6), 0, Team.Enemy, yin, 2);
            var foe = H.Foe(sim, 0, 14, .8f, Sects.LoadoutOf(sect)); Sects.Apply(foe, sect, 1); sim.CalcStats(foe); foe.Ling = foe.MaxLing;
            p.Loadout = Gear.Empty(); p.MaxHp = p.Hp = 9999;
            bool used = false, fan = false;
            Run(sim, 15f, () => { Pin(sim, p, Vec3.Zero); if (foe.FlTroops.Count > 0) { if (foe.FlSite == site) used = true; else fan = true; } });
            Assert.True(used, sect + " AI 没有去坛前召");
            Assert.False(fan, sect + " AI 有坛还用了随身的");

            var (s2, p2, _) = H.World(5);
            var foe2 = H.Foe(s2, 0, 14, .8f, Sects.LoadoutOf(sect)); Sects.Apply(foe2, sect, 1); s2.CalcStats(foe2); foe2.Ling = foe2.MaxLing;
            p2.Loadout = Gear.Empty(); p2.MaxHp = p2.Hp = 9999;
            bool any = false;
            Run(s2, 6f, () => { Pin(s2, p2, Vec3.Zero); if (foe2.FlTroops.Count > 0) { any = true; Assert.Null(Sim.FixedSiteOf(foe2)); } });
            Assert.True(any, sect + " AI 没坛时没有用随身的召兵");
        }

        /// <summary>敌方的坛有人用着、就在战团里: AI 修士(不分门派)会朝坛身放飞剑把它拆掉。</summary>
        [Fact]
        public void Ai_attacks_enemy_altar_in_use()
        {
            var (sim, p, _) = H.World(7);
            var site = sim.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, false, 1);
            p.Loadout = Lo(L => L.Zhaojiang = true); p.Ling = p.MaxLing; p.MaxHp = p.Hp = 99999; Pin(sim, p, Spot(site));
            sim.KeyFuluSummon(p); Run(sim, FuluTune.AltarCast + .1f, () => Pin(sim, p, Spot(site)));
            Assert.True(p.FlAltarOn);
            var foe = H.Foe(sim, 16, -2, .9f, Lo(L => L.Swords = 2));      // 从侧面: 剑路上不隔着守坛的人
            sim.ApplyGear(foe, foe.Loadout, null); foe.MaxHp = foe.Hp = 99999;
            bool aimed = false;      // 剑路上有兵马挡着时剑先打在兵马身上(兵马护坛), 这里只看 AI 有没有朝坛身出剑; 剑打得坏坛见 Swords_hit_enemy_altar_and_pass_own
            Run(sim, 12f, () => { Pin(sim, p, Spot(site)); p.Hp = p.MaxHp; foe.Ling = foe.MaxLing; foe.Hp = foe.MaxHp; if (sim.Weapons.Any(w => w.Owner == foe && w.HasTgtPos && w.TgtPos.DistanceTo(site.Center) < .1f)) aimed = true; });
            Assert.True(aimed, "AI 没有朝敌方的坛出剑");
            // 关卡重开拆坛: 坛上的兵马随之散去
            sim.ClearFuluAltars(); Assert.Empty(sim.FuluSites); Assert.False(p.FlAltarOn); Assert.DoesNotContain(site.S, sim.Env.Structures);
        }

        // ---------------- 随身临时坛的实体: 法扇 = 地上一面令旗, 黄铜瓶 = 地上一只铜瓶 ----------------

        /// <summary>开临时坛(随身的): 身后落一个实体, 在场景建筑里(挡人挡剑), 耐久低于香火 1 的固定坛。返回这个临时坛。</summary>
        static FlSite OpenTemp(Sim sim, Actor c, bool yin)
        {
            c.Loadout = Lo(L => { if (yin) L.Liqi = true; else L.Zhaojiang = true; }); c.Ling = c.MaxLing; Pin(sim, c, Vec3.Zero);
            sim.KeyFuluSummon(c); Run(sim, (yin ? FuluTune.PactCast : FuluTune.SummonCast) + .1f, () => Pin(sim, c, Vec3.Zero));
            var t = c.FlSite;
            Assert.True(t != null && t.Temp && t.User == c, "随身召兵没有落实体");
            Assert.Contains(t, sim.FuluSites); Assert.Contains(t.S, sim.Env.Structures);
            Assert.Equal(t.S, sim.StructureAt(t.Center, .1f));      // 进了碰撞: 挡人挡剑
            Assert.StartsWith(yin ? "契坛" : "法坛", t.S.Name);      // 近身兵器同样砍得动(按器械算)
            Assert.Equal(yin ? FuluTune.BottleHp : FuluTune.FlagHp, t.S.MaxHp);
            Assert.True(t.S.MaxHp < FuluTune.Tier(yin, 1).Hp, "临时坛不比香火 1 的固定坛脆");
            float dx = t.S.X - c.Pos.X, dz = t.S.Z - c.Pos.Z;
            Assert.InRange(MathF.Sqrt(dx * dx + dz * dz), FuluTune.TempBack - .05f, FuluTune.TempBack + .05f);      // 实体在身后 2 米
            Assert.Equal(c.Pos.X, t.Pos.X, 3); Assert.Equal(c.Pos.Z, t.Pos.Z, 3);      // 坛前站位点 = 立坛时人站的地方
            Assert.Null(sim.FuluSiteFor(c, 99f));      // 临时坛不算固定坛, 别人也用不了
            return t;
        }

        /// <summary>敌方从令旗 / 铜瓶背后放一把飞剑: 撞上实体掉耐久(剑被挡下)。</summary>
        static void SwordHits(Sim sim, Actor c, FlSite t)
        {
            Vec3 d = new Vec3(t.S.X - c.Pos.X, 0, t.S.Z - c.Pos.Z).Normalized(); Vec3 fp = new Vec3(t.S.X, 0, t.S.Z) + d * 10f;
            var foe = H.Foe(sim, fp.X, fp.Z, 0f, Lo(L => L.Swords = 1)); sim.ApplyGear(foe, foe.Loadout, null); foe.Ling = foe.MaxLing; foe.MaxHp = foe.Hp = 99999;
            float hp0 = t.S.Hp; foe.SwordCd = 0; sim.FireSword(foe, t.Center, null, null, false);
            Run(sim, 1f, () => { Pin(sim, c, Vec3.Zero); Pin(sim, foe, fp); foe.SwordCd = 9; });
            Assert.True(t.Down || t.S.Hp < hp0, "敌方的飞剑没打在临时坛上");
        }

        /// <summary>龙虎坛 · 法扇: 身后插一面令旗; 守坛之戒以令旗为准; 敌方飞剑打得到; 令旗被打折 = 兵马当场散(收坛, 不算犯戒)。</summary>
        [Fact]
        public void Fan_flag_is_an_entity_and_breaking_it_disperses_troops()
        {
            var (sim, p, _) = H.World(3);
            var flag = OpenTemp(sim, p, false);
            Assert.True(p.FlAltarOn && Troops(sim, p) > 0);
            Assert.Equal(flag.Pos.X, p.FlAltar.X, 3); Assert.Equal(flag.Pos.Z, p.FlAltar.Z, 3);      // 兵马阵形 / 守坛之戒的中心 = 令旗前站位点(同固定坛)
            var (s2, q, _) = H.World(3);
            var f2 = OpenTemp(s2, q, false);
            SwordHits(s2, q, f2);
            float cd = p.FlSummonCd;
            sim.DamageStructure(flag.S, 9999, p);      // 自己人打不坏
            Assert.False(flag.Down);
            var foe = H.Foe(sim, 0, 40, 0f, Gear.Empty());
            sim.DamageStructure(flag.S, flag.S.MaxHp, foe);
            Assert.True(flag.Down); Assert.False(p.FlAltarOn); Assert.Null(p.FlSite);
            Assert.DoesNotContain(flag.S, sim.Env.Structures); Assert.DoesNotContain(flag, sim.FuluSites);
            Assert.True(p.FlSummonCd <= cd, "令旗被打折不该按犯戒加罚");
            Run(sim, .1f, () => Pin(sim, p, Vec3.Zero));
            Assert.Equal(0, Troops(sim, p));
        }

        /// <summary>冥约会 · 黄铜瓶: 签契时瓶立在身后地上; 敌方飞剑打得到; 瓶被砸 = 契断、骨军散, 照常结账(先扣法力)。</summary>
        [Fact]
        public void Bottle_is_an_entity_and_smashing_it_breaks_the_pact()
        {
            var (sim, p, _) = H.World(3);
            var bottle = OpenTemp(sim, p, true);
            Assert.True(p.FlPactT > 0 && Troops(sim, p) > 0);
            var (s2, q, _) = H.World(3);
            var b2 = OpenTemp(s2, q, true);
            SwordHits(s2, q, b2);
            float debt = p.FlDebt; p.Ling = 80;
            var foe = H.Foe(sim, 0, 40, 0f, Gear.Empty());
            sim.DamageStructure(bottle.S, bottle.S.MaxHp, foe);
            Assert.True(bottle.Down); Assert.Equal(0, p.FlPactT); Assert.Null(p.FlSite);
            Assert.Equal(80 - debt, p.Ling, 0);      // 照常结账
            Assert.DoesNotContain(bottle.S, sim.Env.Structures); Assert.DoesNotContain(bottle, sim.FuluSites);
            Run(sim, .1f, () => Pin(sim, p, Vec3.Zero));
            Assert.Equal(0, Troops(sim, p));
        }

        /// <summary>临时坛只在用着时立着: 兵马到期 / 契满就收走, 不留在场上。</summary>
        [Theory, InlineData(false), InlineData(true)]
        public void Temp_altar_is_taken_away_when_done(bool yin)
        {
            var (sim, p, _) = H.World(3);
            var t = OpenTemp(sim, p, yin);
            p.Ling = p.MaxLing;
            Run(sim, (yin ? FuluTune.PactDur : FuluTune.SummonDur) + .5f, () => { Pin(sim, p, Vec3.Zero); p.Ling = p.MaxLing; });
            Assert.False(p.FlAltarOn); Assert.Equal(0, p.FlPactT); Assert.Null(p.FlSite);
            Assert.DoesNotContain(t.S, sim.Env.Structures); Assert.DoesNotContain(t, sim.FuluSites);
        }

        /// <summary>AI 拆坛也拆临时坛: 敌方的令旗 / 铜瓶正用着、就在战团里, AI 修士朝它出剑。</summary>
        [Theory, InlineData(false), InlineData(true)]
        public void Ai_attacks_enemy_temp_altar(bool yin)
        {
            var (sim, p, _) = H.World(7);
            p.MaxHp = p.Hp = 99999;
            var t = OpenTemp(sim, p, yin);
            var foe = H.Foe(sim, 12, -3, .9f, Lo(L => L.Swords = 2)); sim.ApplyGear(foe, foe.Loadout, null); foe.MaxHp = foe.Hp = 99999;
            bool aimed = false;
            Run(sim, 8f, () => { Pin(sim, p, Vec3.Zero); p.Hp = p.MaxHp; foe.Ling = foe.MaxLing; foe.Hp = foe.MaxHp; if (!t.Down && sim.Weapons.Any(w => w.Owner == foe && w.HasTgtPos && w.TgtPos.DistanceTo(t.Center) < .1f)) aimed = true; });
            Assert.True(aimed, "AI 没有朝敌方的临时坛出剑");
        }
    }
}
