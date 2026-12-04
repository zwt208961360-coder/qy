using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>TownPlan.Build 用静态表、非线程安全: 本组测试不与其他测试类并行。</summary>
    [CollectionDefinition("BloodFormationSerial", DisableParallelization = true)] public class BloodFormationSerial { }

    [Collection("BloodFormationSerial")]
    public class BloodFormationTests
    {
        sealed class FEvents : SimEvents
        {
            public int Hits, Broken, Breakthroughs; public readonly List<int> Warns = new List<int>(); public Actor Arrived;
            public override void EvilBreakthrough() => Breakthroughs++;
            public override void FormationHit(Vec3 at, float dmg) => Hits++;
            public override void FormationBroken(Vec3 c) => Broken++;
            public override void FormationWarn(int s) => Warns.Add(s);
            public override void YuanyingArrive(Actor a) => Arrived = a;
        }

        static Sim Start(out FEvents ev, bool destructible = true)
        {
            var env = new WorldEnv { Kind = "mortal_town", SpawnX = 0, SpawnZ = 150, FlyRadius = 205, Destructible = destructible, Structures = TownPlan.Build(1) };
            ev = new FEvents();
            var sim = new Sim(null, env, ev, new Rng(5)); sim.EnvFactory = k => env; sim.CreatePlayer();
            sim.StartFight("town_blood_pit"); sim.Ready = 0;
            return sim;
        }

        [Fact] public void Formation_exists_only_in_offline_town_fight()
        {
            var sim = Start(out _);
            Assert.NotNull(sim.Formation); Assert.True(sim.Formation.On); Assert.Equal(Sim.YuanyingDelay, sim.YuanyingETA);
            Assert.Equal(120f, Sim.BreakthroughDelay); Assert.Equal(360f, Sim.YuanyingDelay);      // 用户定: 两分钟突破结丹、六分钟元婴驾临
            Assert.True(sim.Formation.R >= 18 && sim.Formation.R <= 24);
            sim.Env.Destructible = false; sim.StartFight("town_blood_pit");
            Assert.Null(sim.Formation); Assert.Equal(0, sim.YuanyingETA);
        }

        [Fact] public void Player_is_pushed_out_of_dome()
        {
            var sim = Start(out _); var P = sim.Player;
            P.Pos = new Vec3(5, 0, 3); P.Fly = false; P.OnGround = true;
            sim.Step(1 / 60f);
            float d = MathF.Sqrt(P.Pos.X * P.Pos.X + P.Pos.Z * P.Pos.Z);
            Assert.True(d >= sim.Formation.R, $"player still inside at {d}");
            P.Pos = new Vec3(2, 6, 2); P.Fly = true; P.OnGround = false;
            sim.Step(1 / 60f);
            Assert.False(sim.Formation.Inside(P.Pos), "flying player should be pushed out too");
        }

        [Fact] public void Pool_still_heals_evil_after_formation_breaks()
        {
            var sim = Start(out _);
            Assert.Equal(5000f, sim.Formation.MaxHp);
            sim.DamageFormation(sim.Formation.MaxHp, Vec3.Zero, sim.Player);
            Assert.False(sim.Formation.On);
            var e = sim.Actors.First(a => a.Kind == "town_raider" && a.Name == "血池邪修");
            e.Pos = new Vec3(3, 2, 3); e.Hp = e.MaxHp * .3f; float hp0 = e.Hp;
            sim.Step(1 / 60f); sim.Run(1f);
            Assert.True(e.Hp > hp0 + e.MaxHp * .03f, "blood pool keeps healing evil after the dome breaks");
        }

        [Fact] public void Evil_regenerates_inside_and_holders_stay()
        {
            var sim = Start(out _);
            var e = sim.Actors.First(a => a.Kind == "town_raider" && a.Name == "血池邪修");
            e.Pos = new Vec3(3, 2, 3); e.Hp = e.MaxHp * .3f; float hp0 = e.Hp;
            sim.Step(1 / 60f); sim.Run(1f);
            Assert.True(e.Hp > hp0 + e.MaxHp * .03f, "evil inside formation should regen quickly");
            sim.Run(12f);
            int inside = sim.Actors.Count(a => a.Kind == "town_raider" && !a.Dead && sim.Formation.Inside(a.Pos, 1f));
            int alive = sim.Actors.Count(a => a.Kind == "town_raider" && !a.Dead);
            Assert.True(inside >= alive - 1, $"all raiders hold the formation (no roamer), {inside}/{alive} inside");
        }

        [Fact] public void Damage_breaks_formation_and_player_weapon_hits_dome()
        {
            var sim = Start(out var ev); var P = sim.Player;
            var w = sim.Weapons.First(x => x.Owner == P && x.Kind == WeaponKind.Sword);
            w.State = WState.Fly; w.Dmg = 12; w.Pos = new Vec3(0, 3, 0); w.Dir = new Vec3(0, 0, 1); w.Speed = 1; w.Life = 5;
            float hp0 = sim.Formation.Hp; sim.Step(1 / 60f);
            Assert.True(ev.Hits > 0); Assert.True(sim.Formation.Hp < hp0); Assert.NotEqual(WState.Fly, w.State);
            Assert.Equal(12 * Sim.StructDmgK * sim.StructRealmK(P), hp0 - sim.Formation.Hp, 1);
            sim.DamageFormation(sim.Formation.MaxHp, Vec3.Zero, P);
            Assert.False(sim.Formation.On); Assert.Equal(1, ev.Broken);
            P.Pos = new Vec3(5, 0, 3); P.Fly = false; P.OnGround = true; sim.Step(1 / 60f);
            Assert.True(MathF.Sqrt(P.Pos.X * P.Pos.X + P.Pos.Z * P.Pos.Z) < 10, "broken formation no longer blocks");
        }

        [Fact] public void Yuanying_arrives_when_timer_runs_out_and_restart_resets()
        {
            var sim = Start(out var ev);
            sim.YuanyingETA = 121; sim.Run(1.5f);
            Assert.Contains(120, ev.Warns);
            sim.YuanyingETA = .05f; sim.Run(.2f);
            Assert.True(sim.YuanyingCome); Assert.NotNull(ev.Arrived);
            var y = ev.Arrived; Assert.Equal(3, y.Realm); Assert.Equal(Team.Enemy, y.Team); Assert.True(y.Evil); Assert.False(y.Dead);
            Assert.Contains(30, ev.Warns);
            sim.Step(1 / 60f); Assert.True(sim.EAlive >= 1);
            sim.StartFight("town_blood_pit");
            Assert.False(sim.YuanyingCome); Assert.Equal(Sim.YuanyingDelay, sim.YuanyingETA); Assert.True(sim.Formation.On);
            Assert.DoesNotContain(sim.Actors, a => a.Name == "血河老祖");
        }

        [Theory, InlineData(5), InlineData(11)]
        public void Roster_is_five_zhuji_inside_formation_three_yudeng_two_orb(int seed)
        {
            var env = new WorldEnv { Kind = "mortal_town", SpawnX = 0, SpawnZ = 150, FlyRadius = 205, Destructible = true, Structures = TownPlan.Build(1) };
            var sim = new Sim(null, env, new FEvents(), new Rng(seed)); sim.EnvFactory = k => env; sim.CreatePlayer();
            sim.StartFight("town_blood_pit");
            var foes = sim.Actors.Where(a => a.Team == Team.Enemy && !a.Phantom).ToList();
            Assert.Equal(5, foes.Count); Assert.Equal(5, sim.EAlive);
            Assert.DoesNotContain(sim.Actors, a => a.Kind == "blood_bird");
            Assert.All(foes, a => { Assert.Equal("town_raider", a.Kind); Assert.Equal(1, a.Realm); Assert.True(a.Evil); Assert.True(sim.Formation.Inside(a.Pos), $"{a.Name} spawned outside at {a.Pos}"); });
            Assert.All(foes, a => { float r = MathF.Sqrt(a.Pos.X * a.Pos.X + a.Pos.Z * a.Pos.Z); Assert.InRange(r, Sim.TownSpawnRMin - .01f, Sim.TownSpawnRMax + .01f); });
            Assert.Equal(3, foes.Count(a => a.Loadout.Yudeng && a.Loadout.Orb == 0));
            Assert.Equal(2, foes.Count(a => !a.Loadout.Yudeng && a.Loadout.Orb > 0 && a.Loadout.Swords == 0));
            Assert.Contains(foes, a => a.Name == "血池邪修");
        }

        [Fact] public void Yudeng_raiders_summon_phantom_birds()
        {
            var sim = Start(out _); var P = sim.Player; P.Pos = new Vec3(0, 0, 28);
            sim.Run(20f);
            Assert.Contains(sim.Actors, a => a.Phantom && a.Summoner != null && a.Summoner.Kind == "town_raider");
        }

        [Fact] public void Raiders_break_through_to_jiedan_after_three_minutes()
        {
            var sim = Start(out var ev); sim.T.God = true;
            Assert.Equal(Sim.BreakthroughDelay, sim.BreakthroughETA);
            var e = sim.Actors.First(a => a.Kind == "town_raider" && a.Name == "血池邪修");
            sim.BreakthroughETA = .1f; sim.Run(.3f);
            Assert.Equal(1, ev.Breakthroughs); Assert.True(sim.BrokeThrough); Assert.Equal(0, sim.BreakthroughETA);
            Assert.All(sim.Actors.Where(a => a.Kind == "town_raider" && !a.Dead), a => { Assert.Equal(2, a.Realm); Assert.Equal(0, a.Stage); });
            Assert.True(e.Loadout.Yudeng || e.Loadout.Orb > 0);
            sim.StartFight("town_blood_pit");
            Assert.False(sim.BrokeThrough); Assert.Equal(Sim.BreakthroughDelay, sim.BreakthroughETA);
            Assert.All(sim.Actors.Where(a => a.Kind == "town_raider"), a => Assert.Equal(1, a.Realm));
        }

        [Fact] public void No_breakthrough_if_formation_broken_first()
        {
            var sim = Start(out var ev); sim.T.God = true;
            sim.DamageFormation(sim.Formation.MaxHp, Vec3.Zero, sim.Player);
            Assert.Equal(0, sim.BreakthroughETA);
            sim.Run(2f);
            Assert.Equal(0, ev.Breakthroughs); Assert.False(sim.BrokeThrough);
            Assert.All(sim.Actors.Where(a => a.Kind == "town_raider"), a => Assert.Equal(1, a.Realm));
        }

        [Fact] public void Victory_still_works_with_formation()
        {
            var sim = Start(out _); bool won = false; sim.OnFightWon = () => won = true;
            foreach (var a in sim.Actors.ToList()) if (a.Team == Team.Enemy) sim.KillActor(a);
            sim.Run(3f);
            Assert.True(won);
        }
    }
}
