using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>皇城 · 雾都母舰的血蝠群(Sim.Evil5.Bats.cs): 大阵在时不出蝠; 破阵后从母舰出舰、只扑正道修士(穿过凡人兵)、能被打掉、同时在场有上限、散了及时清掉; 步进耗时不明显变差。</summary>
    [Collection("Evil5Serial")]
    public class Evil5BatTests
    {
        readonly ITestOutputHelper _out;
        public Evil5BatTests(ITestOutputHelper o) { _out = o; }

        static Sim Start(int seed = 11) { var sim = Evil5BalanceTests.Make(seed); sim.StartFight(Sim.Evil5Kind); sim.Ready = 0; return sim; }
        static void RunFight(Sim sim, float sec) { float t1 = sim.FightT + sec; for (int i = 0; i < 30 * 60 * 10 && sim.FightT < t1; i++) sim.Step(1 / 30f); }
        static void BreakEyes(Sim sim) { foreach (var e in sim.Evil5.Eyes) sim.DamageStructure(e, e.Hp + 10, sim.Player); RunFight(sim, .1f); }
        static IEnumerable<Actor> Swarms(Sim sim) => sim.Actors.Where(a => a.Kind == E5Bat.Kind && !a.Gone);

        [Fact] public void Ship_hangs_above_the_dome_out_of_reach()
        {
            Assert.True(E5Bat.SHIP.Y > CityPlan.DomeH + 20, "ship below dome top");
            Assert.True(E5Bat.SHIP.Y > E5Sky.HIT_H * 2, "ship within reach");
            Assert.True(CityPlan.InDome(new Vec3(E5Bat.SHIP.X, 0, E5Bat.SHIP.Z)), "ship not over the imperial city");      // 浮在皇城上(水平投影在罩内)
        }

        [Fact] public void No_bats_while_the_dome_stands()
        {
            var sim = Start(); sim.T.God = true; RunFight(sim, 30);
            Assert.True(sim.Evil5.DomeOn);
            Assert.Equal(0, sim.E5Bats.Launched); Assert.Empty(Swarms(sim));
        }

        [Fact] public void Dome_fall_releases_swarms_from_the_ship_with_the_xuefu_bat_spec()
        {
            var sim = Start(); sim.T.God = true; BreakEyes(sim);
            Assert.False(sim.Evil5.DomeOn);
            var sw = Swarms(sim).ToList(); Assert.Equal(E5Bat.FIRST_N, sw.Count); Assert.Equal(E5Bat.FIRST_N, sim.E5Bats.Launched);
            var F = sim.T.FABAO["xuefu"]; float blood = sim.T.REALMS[E5Bat.REALM].Hp * F.Pay / F.Count;
            Assert.Equal(blood, sim.E5BatBlood, 3); Assert.Equal(blood * F.Dmg / sim.T.REALMS[E5Bat.REALM].Dk, sim.E5BatDmg, 3);
            foreach (var a in sw)
            {
                Assert.True(a.Pos.DistanceTo(E5Bat.SHIP) < 15, "swarm not from the ship: " + a.Pos);
                Assert.Equal(Team.Player, a.Team); Assert.Equal(E5Bat.REALM, a.Realm); Assert.Equal(0, a.MaxQi);
                Assert.Equal(E5Bat.BATS * blood, a.MaxHp, 3);
            }
            // 扑下来: 盯的都是正道修士, 咬到了人
            int bad = 0;
            for (int i = 0; i < 30 * 25; i++) { sim.Step(1 / 30f); foreach (var s in sim.E5Bats.Swarms) if (!s.Done && s.Tgt != null && !Sim.E5BatFoe(s.Tgt)) bad++; }
            Assert.Equal(0, bad);
            _out.WriteLine($"25s after dome fall: launched {sim.E5Bats.Launched}, out {sim.E5Bats.BatsOut}, bites {sim.E5Bats.Bites} ({sim.E5Bats.BiteDmg:0} dmg), blocked {sim.E5Bats.Blocked}, shot {sim.E5Bats.BatsShot}, killed {sim.E5Bats.Killed}");
            Assert.True(sim.E5Bats.BatsOut > 0, "no bats released");
            Assert.True(sim.E5Bats.Bites + sim.E5Bats.Blocked > 0, "bats never reached a cultivator");      // 咬中或被举盾挡下(挡也耗对方法力)
        }

        static Weapon FireBat(Sim sim, Actor owner, Vec3 from, Vec3 to)
        {
            var d = (to - from).Normalized();
            var w = new Weapon { Owner = owner, Team = owner.Team, Kind = WeaponKind.Sword, State = WState.Fly, Pos = from, Dir = d, Speed = 40, Life = 200, R = .3f, Hl = .3f, Dmg = sim.E5BatDmg, Bat = true, Name = Sim.XuefuName, MaxDur = float.PositiveInfinity, Dur = 1 };
            sim.Weapons.Add(w); owner.Bats.Add(w); return w;
        }

        [Fact] public void Ship_bats_pass_mortal_soldiers_and_bite_cultivators()
        {
            var sim = Start(); sim.T.God = true; BreakEyes(sim);
            var owner = Swarms(sim).First();
            // 凡人兵: 穿过去, 不掉血
            var m = sim.Actors.First(a => a.Team == Team.Enemy && Sim.IsMortalSoldier(a) && !a.Dead);
            var p = new Vec3(-118, 0, 196); m.Pos = new Vec3(p.X, sim.FloorAt(p.X, p.Z), p.Z); m.Vel = Vec3.Zero; sim.UpdateBoxes(m); m.ShieldUp = false;
            float hp0 = m.Hp; var w = FireBat(sim, owner, m.Chest + new Vec3(4, 0, 0), m.Chest - new Vec3(4, 0, 0));
            for (int i = 0; i < 9; i++) { sim.Step(1 / 60f); m.Pos = new Vec3(p.X, sim.FloorAt(p.X, p.Z), p.Z); sim.UpdateBoxes(m); }
            Assert.Equal(hp0, m.Hp); Assert.True(w.Hit.Contains(m), "bat never reached the soldier");
            // 正道修士: 咬中(掉血或被举盾挡下)
            var c = sim.Actors.First(a => Sim.E5BatFoe(a) && a.Realm == 1);
            var q = new Vec3(118, 0, 196); c.Pos = new Vec3(q.X, sim.FloorAt(q.X, q.Z) + 6, q.Z); c.Vel = Vec3.Zero; c.Fly = true; c.OnGround = false; c.Invuln = 0; sim.UpdateBoxes(c);
            float pool0 = c.Hp + c.Qi; int blk0 = c.NBlock; int bites0 = sim.E5Bats.Bites;
            FireBat(sim, owner, c.Chest + new Vec3(4, 0, 0), c.Chest - new Vec3(4, 0, 0));
            for (int i = 0; i < 9; i++) sim.Step(1 / 60f);
            Assert.True(c.Hp + c.Qi < pool0 - .5f || c.NBlock > blk0, "bat did not engage the cultivator");
        }

        [Fact] public void Swarms_are_shot_down_by_bats_lost_and_cleared()
        {
            var sim = Start(); sim.T.God = true; BreakEyes(sim);
            var s = sim.E5Bats.Swarms[0]; var A = s.A; float blood = sim.E5BatBlood;
            int n0 = s.Left; Assert.Equal(E5Bat.BATS, n0);
            Assert.False(sim.HurtActor(A, blood * 3, A.Chest));      // 伤害由血蝠群自己结算(不走护体真气 / 无敌)
            sim.HurtActor(A, blood * 2, A.Chest);                    // 没有受击无敌: 紧接着再挨一下也算
            Assert.Equal(n0 - 5, s.Left); Assert.Equal(5, sim.E5Bats.BatsShot); Assert.Equal(0f, A.Invuln);
            sim.HurtActor(A, 999, A.Chest);
            Assert.True(s.Done && A.Gone && A.Dead); Assert.Equal(1, sim.E5Bats.Killed);
            RunFight(sim, 3f);
            Assert.DoesNotContain(A, sim.Actors);      // 散了(放出去的蝙蝠也飞完了)就从场上清掉
            // 正道修士的 AI 自己会打蝠群(同一套选目标): 一阵之后有蝙蝠被打死
            RunFight(sim, 40f);
            _out.WriteLine($"40s: launched {sim.E5Bats.Launched} killed {sim.E5Bats.Killed} spent {sim.E5Bats.Spent} shotBats {sim.E5Bats.BatsShot} out {sim.E5Bats.BatsOut} bites {sim.E5Bats.Bites}");
            Assert.True(sim.E5Bats.BatsShot > 5, "defenders never shot at the swarms");
        }

        [Fact] public void Live_swarms_are_capped_and_release_stops()
        {
            var sim = Start(23); sim.T.God = true; BreakEyes(sim);
            var B = sim.E5Bats; float t0 = B.StartT; int maxAlive = 0, stale = 0; var doneAt = new Dictionary<Actor, float>();
            int maxLaunch = E5Bat.FIRST_N + E5Bat.WAVE_N * (int)(E5Bat.RELEASE_T / E5Bat.GAP);
            for (int i = 0; i < 30 * 200 && sim.Mode == GameMode.Fight && !sim.EvilFailed; i++)
            {
                sim.Step(1 / 30f);
                maxAlive = Math.Max(maxAlive, B.Alive);
                Assert.True(sim.Actors.Count(a => a.Kind == E5Bat.Kind && !a.Gone) <= E5Bat.LIVE_CAP);
                foreach (var s in B.Swarms) if (s.Done && !doneAt.ContainsKey(s.A)) doneAt[s.A] = sim.Time;
                foreach (var kv in doneAt) if (sim.Time - kv.Value > 6f && sim.Actors.Contains(kv.Key)) stale++;
                if (sim.Time - t0 > E5Bat.RELEASE_T + 1) Assert.True(B.Launched <= maxLaunch, "launched after release window");
            }
            _out.WriteLine($"fight t={sim.FightT:0} launched {B.Launched} (max {maxLaunch}) maxAlive {maxAlive} killed {B.Killed} spent {B.Spent} expired {B.Expired} bites {B.Bites} dmg {B.BiteDmg:0}");
            Assert.True(maxAlive <= E5Bat.LIVE_CAP); Assert.True(maxAlive >= E5Bat.FIRST_N);
            Assert.True(B.Launched <= maxLaunch); Assert.True(B.Launched > E5Bat.FIRST_N, "no later waves");
            Assert.Equal(0, stale);
        }

        /// <summary>步进耗时: 同一局(种子 77, 同 Sim_step_time_through_the_whole_fight 的流程)关蝠 / 开蝠各跑一遍, 开蝠不明显变慢。</summary>
        [Fact] public void Swarms_do_not_slow_the_step_much()
        {
            double Run(bool on, out int peak, out int launched)
            {
                var sim = Evil5BalanceTests.Make(77); sim.StartFight(Sim.Evil5Kind); sim.Ready = 0; sim.T.God = true; var E = sim.Evil5; sim.E5Bats.Off = !on;
                var sw = new Stopwatch(); float dt = 1 / 60f; double tot = 0; int n = 0; peak = 0;
                for (float t = 0; t < 120; t += dt)
                {
                    if (t > 30 && E.Phase == 0) foreach (var e in E.Eyes) sim.DamageStructure(e, e.Hp + 10, sim.Player);
                    if (t > 50 && E.Phase == 1) sim.DamageStructure(E.Door, E.Door.Hp + 10, sim.Player);
                    if (t > 60 && E.Phase == 2 && !E.Retreat) E.HoldT = E5.HOLD_T;
                    sw.Restart(); sim.Step(dt); sw.Stop(); if (t > 31) { tot += sw.Elapsed.TotalMilliseconds; n++; }
                    peak = Math.Max(peak, sim.E5Bats.Alive);
                }
                launched = sim.E5Bats.Launched; return tot / Math.Max(1, n);
            }
            Run(false, out _, out _);      // 预热(JIT)
            double off = Run(false, out _, out _), on = Run(true, out int pk, out int ln);
            string msg = $"step after dome fall: bats off {off:0.00}ms, on {on:0.00}ms (swarms launched {ln}, peak alive {pk})";
            _out.WriteLine(msg); File.WriteAllText(Path.Combine(Path.GetTempPath(), "evil5_bats_perf.txt"), msg);
            Assert.True(ln > 0 && pk > 0);
            Assert.True(on < off * 1.25 + .5, msg);
        }
    }
}
