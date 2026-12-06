using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 皇城 · 母舰契坛召来的兵马(Sim.Evil5.Troops.cs, 策划 2026-12-06「破阵后空天母舰中召唤出极大量血蝠和兵马……要做出铺天盖地的效果」):
    /// 破阵后按契坛冷却一轮轮出兵、顺阴气索落进宫城、走进殿里咬阵法核心(打建筑的通用算法); 守方能打死; 一只的数值和符箓门派同种兵马一样。
    /// </summary>
    [Collection("Evil5Serial")]
    public class Evil5TroopTests
    {
        readonly ITestOutputHelper _out;
        public Evil5TroopTests(ITestOutputHelper o) { _out = o; }

        static Sim Start(int seed = 11) { var sim = Evil5BalanceTests.Make(seed); sim.StartFight(Sim.Evil5Kind); sim.Ready = 0; return sim; }
        static void RunFight(Sim sim, float sec) { float t1 = sim.FightT + sec; for (int i = 0; i < 30 * 60 * 10 && sim.FightT < t1; i++) sim.Step(1 / 30f); }
        static void RunUntil(Sim sim, Func<bool> done, float maxSec) { float t1 = sim.FightT + maxSec; for (int i = 0; i < 30 * 60 * 20 && sim.FightT < t1 && !done() && sim.Mode == GameMode.Fight; i++) sim.Step(1 / 30f); }
        static void BreakEyes(Sim sim) { foreach (var e in sim.Evil5.Eyes) sim.DamageStructure(e, e.Hp + 10, sim.Player); RunFight(sim, .1f); }
        static List<E5Swarm> Squads(Sim sim) => sim.E5Bats.Swarms.Where(s => s.Troop != FlTroop.None).ToList();

        /// <summary>没有正道修士拦路: 都挪到外城东南角定住(杀光会直接判胜), 殿中小队撤掉, 不回防。</summary>
        static void NoDefence(Sim sim)
        {
            int k = 0;
            foreach (var a in sim.Actors.Where(x => x.Team == Team.Enemy && x.Realm > 0 && !Sim.IsMortalSoldier(x)).ToList())
            {
                float x = 60 + (k % 8) * 6, z = 200 + (k / 8) * 6; k++;
                a.Pos = new Vec3(x, sim.FloorAt(x, z), z); a.Fly = false; a.OnGround = true; a.Vel = Vec3.Zero; a.RootT = 1e6f; sim.UpdateBoxes(a);
            }
        }

        [Fact] public void Ship_altars_release_troop_squads_with_the_fulu_troop_stats()
        {
            var sim = Start(); sim.T.God = true; var B = sim.E5Bats;
            RunFight(sim, 20); Assert.Empty(Squads(sim));      // 大阵在: 不出兵
            BreakEyes(sim);
            var tier = FuluTune.MingyueSite[E5Troop.XIANG]; var sq = Squads(sim);
            Assert.Equal(1, B.TroopRounds);
            Assert.Equal(E5Troop.DECKS * 2, sq.Count);      // 每层一队骨卒、一队影卒
            Assert.Equal(E5Troop.DECKS * E5Troop.PER_DECK * (tier.Bone + tier.Shade), B.TroopsOut);      // 4 层 × 6 座坛 × (6 骨 + 3 影) = 216 只
            Assert.Equal(E5Troop.Tier.Dur, E5Troop.Dur); Assert.Equal(FuluTune.SitePactCd, E5Troop.Gap);
            foreach (var s in sq)
            {
                var A = s.A; var sp = FuluTune.Of(s.Troop);
                Assert.Equal(E5Troop.Kind, A.Kind); Assert.Equal(Team.Player, A.Team); Assert.Equal(E5Troop.REALM, A.Realm); Assert.Equal(0, A.MaxQi);
                Assert.Equal(s.Troop == FlTroop.Bone ? tier.Bone * E5Troop.PER_DECK : tier.Shade * E5Troop.PER_DECK, s.N0);
                float unit = MathUtil.JsRound(sim.T.REALMS[E5Troop.REALM].Hp * sp.HpK);
                Assert.Equal(unit, A.E5Unit); Assert.Equal(unit, sim.E5TroopHp(s.Troop)); Assert.Equal(s.N0 * unit, A.MaxHp, 3);
                Assert.True(A.Pos.Y > E5Bat.SHIP.Y - 30 && A.Pos.DistanceTo(s.RopeTop) < E5Troop.ROPE_SPD * .2f + 1f, "squad not at the ship's rope: " + A.Pos);      // 从船底的阴气索上下来
                Assert.True(Sim.IsE5Swarm(A) && Sim.IsE5Troop(A));
                Assert.Equal(FuluTune.IsYin(s.Troop), sim.E5TroopYin(A));      // 阴兵: 五雷打它 × YangVsYinK
            }
            // 打核心一口 = 扑咬伤害 × StructDmgK × 筑基拆建筑倍率(1)
            Assert.Equal(sim.T.Sword.Dmg * FuluTune.Bone.DmgK * Sim.StructDmgK, sim.E5TroopCoreBite(FlTroop.Bone), 3);
            Assert.Equal(sim.T.Sword.Dmg * FuluTune.Shade.DmgK * Sim.StructDmgK, sim.E5TroopCoreBite(FlTroop.Shade), 3);

            // 和符箓门派里同一座三档契坛、筑基契客签出来的兵马逐只对照
            var (w, p, _) = H.World(3);
            var site = w.PlaceFuluAltar(new Vec3(0, 0, 0), 0, Team.Player, true, E5Troop.XIANG);
            p.Realm = E5Troop.REALM; p.Loadout = Gear.Empty(); p.Loadout.Liqi = true; p.Ling = p.MaxLing; p.Pos = site.Pos; w.UpdateBoxes(p);
            w.KeyFuluSummon(p); for (float t = 0; t < FuluTune.SitePactCast + .1f; t += 1 / 60f) { p.Pos = site.Pos; p.Vel = Vec3.Zero; w.UpdateBoxes(p); w.Step(1 / 60f); }
            Assert.Equal(tier.Bone, p.FlTroops.Count(t => t.FlKind == FlTroop.Bone)); Assert.Equal(tier.Shade, p.FlTroops.Count(t => t.FlKind == FlTroop.Shade));
            Assert.Equal(tier.Dur, p.FlDurMax);
            foreach (var t in p.FlTroops) { Assert.Equal(sim.E5TroopHp(t.FlKind), t.MaxHp); Assert.Equal(t.St.Spd, sq.First(s => s.Troop == t.FlKind).A.St.Spd, 4); }
        }

        [Fact] public void Troops_slide_down_land_by_the_hall_walk_in_and_bite_the_core()
        {
            int gm = E5Bat.GUARD_MAX; E5Bat.GUARD_MAX = 0;
            try
            {
                var sim = Start(); sim.T.God = true; var E = sim.Evil5; var B = sim.E5Bats; B.BatsOff = true;      // 只看兵马
                NoDefence(sim); foreach (var g in E.CoreGuard) sim.KillActor(g);
                BreakEyes(sim); float t0 = sim.Time; var sq = Squads(sim); float hp0 = E.Core.Hp;
                float landT = -1, inT = -1, biteT = -1; var walk = new Dictionary<E5Swarm, (Vec3 p, float t)>(); float vMax = 0;
                bool hallUp = true;
                RunUntil(sim, () =>
                {
                    hallUp &= !E.HallDown;
                    if (landT < 0 && B.TroopLanded > 0) landT = sim.Time - t0;
                    if (inT < 0 && B.TroopIn > 0) inT = sim.Time - t0;
                    if (biteT < 0 && B.TroopBites > 0) biteT = sim.Time - t0;
                    foreach (var s in sq.Where(s => s.Leg == 1 && !s.Done))
                    {   // 走路的速度 = 基础奔跑 × 境界身法 × 兵种 SpdK
                        if (walk.TryGetValue(s, out var w) && sim.Time - w.t >= .5f)
                        {
                            float v = Sim.FlatDist(s.A.Pos, w.p) / (sim.Time - w.t), want = sim.T.MISC.BASE_RUN * s.A.St.Spd * FuluTune.Of(s.Troop).SpdK;
                            vMax = Math.Max(vMax, v / want); walk[s] = (s.A.Pos, sim.Time);
                        }
                        else if (!walk.ContainsKey(s)) walk[s] = (s.A.Pos, sim.Time);
                    }
                    return E.CoreDown;
                }, E5Troop.Dur);
                float lost = hp0 - E.Core.Hp;
                _out.WriteLine($"troops unopposed: first landed {landT:0.0}s, first in hall {inT:0.0}s, first bite {biteT:0.0}s, landed {B.TroopLanded}/{B.TroopSquads}, in {B.TroopIn}, bites {B.TroopBites}, core {hp0:0} -> {E.Core.Hp:0} (troop dmg {B.TroopCoreDmg:0}), down {E.CoreDown} at {sim.Time - t0:0.0}s, walk speed max {vMax:P0} of formula");
                Assert.True(hallUp, "hall fell");      // 殿立着: 从殿门走进去
                foreach (var s in sq) Assert.True(Math.Abs(s.Land.Z - CityPlan.HallZ) < 30 && Math.Abs(s.Land.X) < CityPlan.HallHW + 8, "landed away from the hall: " + s.Land);      // 落在殿前广场 / 殿两侧
                Assert.True(landT > 0 && landT < 10, "ropes too slow");
                Assert.Equal(sq.Count, B.TroopLanded);
                Assert.True(B.TroopIn > 0, "no squad walked into the hall");
                Assert.True(B.TroopBites > 0, "troops never bit the core");
                Assert.Equal(B.TroopCoreDmg, lost, 0);      // 核心掉的耐久都是兵马咬的
                Assert.InRange(vMax, .8f, 1.05f);      // 走得不比公式快
                Assert.True(E.CoreDown, "one round of troops unopposed did not break the core");
            }
            finally { E5Bat.GUARD_MAX = gm; }
        }

        [Fact] public void Only_the_ring_around_the_core_bites_at_once()
        {
            int gm = E5Bat.GUARD_MAX; E5Bat.GUARD_MAX = 0;
            try
            {
                var sim = Start(); sim.T.God = true; var E = sim.Evil5; var B = sim.E5Bats; B.BatsOff = true;
                NoDefence(sim); foreach (var g in E.CoreGuard) sim.KillActor(g);
                BreakEyes(sim); int peakRing = 0;
                Assert.Equal(19, E5Troop.RingSlots);      // 核心 2.8 米见方外扩 .5 米, 肩宽 .8 米
                RunUntil(sim, () =>
                {
                    int ring = B.Swarms.Where(s => s.Troop != FlTroop.None && !s.Done).Sum(s => s.Ring); peakRing = Math.Max(peakRing, ring);
                    E.Core.Hp = E.Core.MaxHp;      // 核心回满, 看满圈时的咬速
                    return sim.Time - B.StartT > 25;
                }, 30);
                _out.WriteLine($"peak ring {peakRing}/{E5Troop.RingSlots}, bites {B.TroopBites}");
                Assert.Equal(E5Troop.RingSlots, peakRing);      // 站满一圈
                Assert.True(B.TroopBites <= E5Troop.RingSlots / FuluTune.Bone.Cd * 25f, "bites faster than the ring allows");
            }
            finally { E5Bat.GUARD_MAX = gm; }
        }

        [Fact] public void Troop_rounds_follow_the_pact_cooldown_until_release_ends_and_expire()
        {
            var sim = Start(17); sim.T.God = true; var E = sim.Evil5; var B = sim.E5Bats; B.BatsOff = true;
            BreakEyes(sim); int maxAlive = 0;
            RunUntil(sim, () => { E.Core.Hp = E.Core.MaxHp; maxAlive = Math.Max(maxAlive, B.TroopsAlive); return sim.Time - B.StartT > E5Bat.RELEASE_T + E5Troop.Dur + 3; }, E5Bat.RELEASE_T + E5Troop.Dur + 10);
            int rounds = (int)(E5Bat.RELEASE_T / E5Troop.Gap) + 1;
            _out.WriteLine($"rounds {B.TroopRounds} (expect {rounds}), squads {B.TroopSquads}, troops {B.TroopsOut}, max alive {maxAlive}, shot {B.TroopsShot}, squads killed {B.TroopSquadsKilled}, expired {B.TroopExpired}, bites {B.TroopBites}");
            Assert.Equal(rounds, B.TroopRounds);
            Assert.Equal(B.TroopSquads, B.TroopSquadsKilled + B.TroopExpired);      // 都收场了(打光或契满散去)
            Assert.Empty(sim.Actors.Where(a => Sim.IsE5Troop(a) && !a.Gone));
            Assert.True(maxAlive <= B.TroopsOut / rounds, "rounds overlap");      // 契期 30 秒 < 冷却 36 秒: 同时最多一轮
        }

        [Fact] public void Defenders_kill_troops_and_area_hits_take_many()
        {
            var sim = Start(5052); sim.T.God = true; var E = sim.Evil5; var B = sim.E5Bats; B.BatsOff = true;
            BreakEyes(sim);
            var s = Squads(sim).First(q => q.Troop == FlTroop.Bone); var A = s.A; float unit = A.E5Unit; int n0 = s.Left;
            // 单体一下打中一只; 范围罩住 (r / 半径)² 那么多; 法炮按罩住的只数 × 一只的气血上限
            Assert.Equal(1, sim.E5AreaUnits(A, 0)); Assert.Equal(n0, sim.E5AreaUnits(A, 99f));
            int half = sim.E5AreaUnits(A, A.HbR * .7071f); Assert.InRange(half, n0 / 2, n0 / 2 + 1);
            Assert.Equal(unit * half, sim.E5ShotBase(A, A.HbR * .7071f), 3); Assert.Equal(unit, sim.E5ShotBase(A, 0), 3);
            sim.HurtActor(A, unit * 3, A.Chest); Assert.Equal(n0 - 3, s.Left); Assert.Equal(3, B.TroopsShot);
            // 正道自己会打: 一阵之后有兵马被打死(殿门 / 殿里)
            RunFight(sim, 40f);
            _out.WriteLine($"40s after dome fall: troops out {B.TroopsOut}, shot {B.TroopsShot}, squads killed {B.TroopSquadsKilled}, in {B.TroopIn}, bites {B.TroopBites}, core {sim.CoreIntegrity:P0}");
            Assert.True(B.TroopsShot > 20, "defenders hardly touched the troops");
            Assert.True(B.TroopSquadsKilled > 0, "no squad wiped out");
        }
    }
}
