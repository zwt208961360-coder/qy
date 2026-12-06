using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>皇城凡人军队(Sim.Evil5.Army.cs)与通用凡人作战逻辑(Sim.Mortal.cs): 编制、兵种数值同观星楼、作战优先级、墙头射击、不会飞、撞门上限、性能。</summary>
    [Collection("Evil5Serial")]
    public class Evil5ArmyTests
    {
        readonly ITestOutputHelper _out;
        public Evil5ArmyTests(ITestOutputHelper o) { _out = o; }

        /// <summary>开局并关掉余波(余波不分敌我, 凡人在圈里直接倒下; 只检验凡人自身逻辑的测试不要它)。</summary>
        static Sim Start(int seed = 11) { var sim = Evil5BalanceTests.Make(seed); sim.StartFight(Sim.Evil5Kind); sim.Ready = 0; sim.Evil5.NextShockT = 1e9f; return sim; }
        static void Run(Sim sim, float sec) { for (float t = 0; t < sec; t += 1 / 30f) sim.Step(1 / 30f); }
        static void Put(Sim sim, Actor a, float x, float z) { a.Pos = new Vec3(x, sim.FloorAt(x, z), z); a.Vel = Vec3.Zero; a.Fly = false; a.OnGround = true; sim.UpdateBoxes(a); }
        static void BreakEyes(Sim sim) { foreach (var e in sim.Evil5.Eyes) sim.DamageStructure(e, e.Hp + 10, sim.Player); Run(sim, .1f); }

        [Fact] public void Army_spawns_both_sides_as_grounded_mortals()
        {
            var sim = Start(); var X = sim.Evil5Mortals; Assert.NotNull(X);
            int def = X.M.Units.Count(u => u.Def), atk = X.M.Units.Count(u => !u.Def);
            _out.WriteLine($"def {def} atk {atk} total {def + atk}, actors {sim.Actors.Count}");
            Assert.InRange(def + atk, 150, 450);
            Assert.Equal(100 - 18 + E5Army.GATE_CAV + 100, def); Assert.Equal(100, atk);      // 守方: 禁军(骑兵 2026-12-06 加到 50) + 守门百人队; 攻方一个百人队; 邪道援军百人队门破后才来
            Assert.All(X.M.Units, u =>
            {
                var A = u.A; Assert.Equal(0, A.Realm); Assert.Null(A.Ai); Assert.False(A.St.CanFly); Assert.False(A.Fly); Assert.Equal(0, A.MaxQi);
                Assert.Equal(u.Def ? Team.Enemy : Team.Player, A.Team); Assert.Equal(Sim.GxSoldierKind, A.Kind);
                Assert.Equal(0, A.Swords.Count);
            });
            // 墙头守军站在墙顶、面朝城外(南 = +z, yaw 0); 南墙弓手不少于 30(百人队里弓手 36)
            var wall = X.M.Units.Where(u => u.Def && u.Wall && u.Group == 10).ToList();
            Assert.True(wall.Count >= 30, "wall archers " + wall.Count);
            Assert.All(wall, u => { Assert.InRange(u.A.Pos.Y, CityPlan.WallH - .1f, CityPlan.WallH + .3f); Assert.True(MathF.Cos(u.A.Yaw) > .95f, "facing " + u.A.Yaw); });
            // 攻城军阵开局在墙头弓箭射程外
            Assert.All(X.M.Units.Where(u => !u.Def), u => Assert.True(u.A.Pos.Z > CityPlan.InnerS + GxTune.ArcherRange + 10, "atk at " + u.A.Pos));
        }

        [Fact] public void Unit_stats_match_guanxing_soldiers()
        {
            var gx = GuanxingTests.NewSim(1); gx.StartFight(Sim.GxKind);
            var sim = Start(); var X = sim.Evil5Mortals;
            foreach (GuanxingPlan.Role r in Enum.GetValues(typeof(GuanxingPlan.Role)))
            {
                var g = gx.Gx.Soldiers.Concat(gx.Gx.Allies).FirstOrDefault(s => s.Role == r); var c = X.M.Units.FirstOrDefault(u => u.S.Role == r);
                if (g == null || c == null) continue;
                Assert.Equal(g.A.MaxHp, c.A.MaxHp); Assert.Equal(g.Guard, c.S.Guard); Assert.Equal(g.A.HbR, c.A.HbR); Assert.Equal(g.A.Realm, c.A.Realm);
                Assert.Equal(g.A.St.Spd, c.A.St.Spd); Assert.Equal(g.A.MaxQi, c.A.MaxQi);
                _out.WriteLine($"{r}: hp {c.A.MaxHp} guard {c.S.Guard}");
            }
            foreach (var r in new[] { GuanxingPlan.Role.Archer, GuanxingPlan.Role.Shield, GuanxingPlan.Role.Spear, GuanxingPlan.Role.Cavalry, GuanxingPlan.Role.Officer, GuanxingPlan.Role.Ballista })
                Assert.Contains(X.M.Units, u => u.S.Role == r);
        }

        /// <summary>远离主战场摆一个小场面: 黑甲都尉(远射) + 黑甲盾兵, 一名禁军守眼步卒(敌方凡人), 一对正在缠斗的修士。(黑甲百人队按战术不带弓手, 改用同样放箭的都尉。)</summary>
        static (MortalUnit archer, MortalUnit shield, MortalUnit foe, Actor enemyCult) Scene(Sim sim)
        {
            var X = sim.Evil5Mortals; var E = sim.Evil5;
            var archer = X.M.Units.First(u => !u.Def && u.Group == 4 && !u.Flag); var shield = X.M.Units.First(u => !u.Def && u.Group == 0); var foe = X.M.Units.First(u => u.Def && u.Group == 18);
            var C = E.Defenders.First(a => a.Realm >= 1); var K = E.Attackers.First(a => a != E.Commander && a != E.Tujiu);
            float bx = -100, bz = 232;
            Put(sim, archer.A, bx, bz); Put(sim, shield.A, bx + 2, bz - 2); Put(sim, foe.A, bx, bz - 30);
            Put(sim, C, bx + 6, bz - 9); Put(sim, K, bx + 7, bz - 11);
            foreach (var u in new[] { archer, shield, foe }) { u.Post = u.A.Pos; u.Leash = 60; u.S.Tgt = null; u.S.PickT = 0; u.A.MaxHp = u.A.Hp = 1e6f; }      // 挨得住: 只看选靶
            C.Hp = C.MaxHp = 1e6f; K.Hp = K.MaxHp = 1e6f;
            foreach (var a in new[] { C, K }) { a.SiegeRole = 0; a.Ai.CanFly = false; }      // 不回岗、不起飞: 就在地上缠斗
            return (archer, shield, foe, C);
        }

        [Fact] public void Mortals_fight_enemy_mortals_first_then_help_cultivators()
        {
            var sim = Start(31); sim.T.God = true; var (archer, shield, foe, C) = Scene(sim);
            var K = sim.Evil5.Attackers.First(a => a != sim.Evil5.Commander && a != sim.Evil5.Tujiu);
            for (int i = 0; i < 45; i++)
            {
                C.Target = K; sim.Step(1 / 30f);
                foreach (var u in new[] { archer, shield }) if (u.S.Tgt != null) Assert.True(Sim.IsMortalSoldier(u.S.Tgt), $"{u.A.Name} targets {u.S.Tgt.Name} while an enemy mortal is near");
            }
            Assert.Equal(foe.A, archer.S.Tgt); Assert.Equal(1, archer.Why);
            sim.KillActor(foe.A);
            bool shieldHelps = false;      // 盾兵: 这段时间里扑向过正与我方修士缠斗的敌修(修士自己的 AI 会换靶, 只看某一帧不稳)
            for (int i = 0; i < 45; i++) { C.Target = K; sim.Step(1 / 30f); if (shield.S.Tgt == C && shield.Why == 2) shieldHelps = true; }
            Assert.True(C == archer.S.Tgt, $"archer tgt {archer.S.Tgt} why {archer.Why} foe {foe.A} dead {foe.A.Dead} archer dead {archer.A.Dead} at {archer.A.Pos} C at {C.Pos} C.tgt {C.Target} mode {sim.Mode}");
            Assert.Equal(2, archer.Why);
            Assert.True(shieldHelps, $"shield tgt {shield.S.Tgt} why {shield.Why}");
        }

        [Fact] public void Wall_defenders_shoot_down_at_attackers()
        {
            var sim = Start(5); sim.T.God = true; var X = sim.Evil5Mortals;
            BreakEyes(sim); Assert.Equal(1, sim.Evil5.Phase);
            int a0 = X.M.Arrows; float t = 0; bool down = false;
            for (; t < 40 && !down; t += 1 / 30f)
            {
                sim.Step(1 / 30f);
                foreach (var u in X.M.Units) if (u.Def && u.Wall && u.Group == 10 && u.S.Tgt != null && !u.S.Tgt.Dead && u.S.Tgt.Pos.Y < CityPlan.WallH - 2 && sim.Time - u.S.ShotT < .1f) { down = true; break; }      // 2026-12-06 起修士飞着入场: 墙头往下射(目标低于墙顶)即可, 不再要求目标落地
            }
            _out.WriteLine($"first wall shot at a grounded attacker after {t:0.0}s; arrows {X.M.Arrows - a0}; atk alive {X.M.Alive(false)}/{X.AtkN}");
            Assert.True(down, "no wall archer shot down at a grounded attacker");
        }

        /// <summary>改写(原"撞车推到城下"): 按双方战术破门归修士、撞车云梯已撤; 大阵破后黑甲军退到墙头弓箭射程外待命, 凡人始终不飞。</summary>
        [Fact] public void Mortals_never_fly_and_wait_out_of_bow_range_while_the_gate_holds()
        {
            var sim = Start(9); sim.T.God = true; var X = sim.Evil5Mortals;
            BreakEyes(sim);
            for (float t = 0; t < 60; t += 1 / 30f)
            {
                sim.Step(1 / 30f);
                foreach (var u in X.M.Units) if (!u.A.Dead && !u.Climbing) Assert.False(u.A.Fly, u.A.Name + " flies at " + u.A.Pos);
            }
            var atk = X.M.Units.Where(u => !u.Def && !u.A.Dead).ToList();
            float z = atk.Average(u => u.A.Pos.Z);
            _out.WriteLine($"atk alive {atk.Count}, mean z {z:0.0}; volleys {X.Volleys}; def {X.M.Alive(true)}");
            Assert.True(z > CityPlan.InnerS + GxTune.ArcherRange, "black army mean z " + z);
        }

        [Fact] public void Mortals_scatter_out_of_a_shock_warning()
        {
            var sim = Start(13); sim.T.God = true; var X = sim.Evil5Mortals;
            var grp = X.M.Units.Where(u => !u.Def && u.Group == 0).Take(10).ToList();      // 黑甲盾兵前排
            var c = new Vec3(grp.Average(u => u.A.Pos.X), 0, grp.Average(u => u.A.Pos.Z));
            sim.Evil5.ShockWarn.Add(new E5Shock { Kind = 0, Pos = c, R = 7f, WarnT = 6f, WarnMax = 6f });
            var d0 = grp.ToDictionary(u => u, u => Sim.FlatDist(u.A.Pos, c));
            Run(sim, 2.5f);
            int fled = grp.Count(u => !u.A.Dead && Sim.FlatDist(u.A.Pos, c) > d0[u] + 2f);
            _out.WriteLine($"fled {fled}/{grp.Count}");
            Assert.True(fled >= grp.Count * 7 / 10, "only " + fled + " left the warning circle");
        }

        // 原 Ram_cannot_take_the_gate_alone 删去: 按策划定的双方战术, 破门是修士合力轰门, 撞车已撤(凡人改为拆阵眼、上墙拆器械、拆承天殿, 见 Evil5TacticsTests)。

        [Fact] public void Squads_get_one_jidi_per_ten_and_one_jiedan_per_hundred()
        {
            Sim.MortalCadre(10, out int a, out int b, out int c); Assert.Equal((1, 0, 0), (a, b, c));
            Sim.MortalCadre(120, out a, out b, out c); Assert.Equal((12, 1, 0), (a, b, c));
            Sim.MortalCadre(10000, out a, out b, out c); Assert.Equal((1000, 100, 1), (a, b, c));
            var sim = Start(); var X = sim.Evil5Mortals; var M = X.M;
            foreach (bool def in new[] { true, false })
            {
                int n = M.Units.Count(u => u.Def == def); Sim.MortalCadre(n, out int zj, out int jd, out _);
                if (def) jd = M.Units.Count(u => u.Def && u.Group <= 19) / MortalTune.CaptainPer;      // 守门百人队的百夫长自己护队(X.GuardCaptain), 不占 M.Captain
                var sq = M.Squads.Where(q => q.Def == def).ToList();
                Assert.Equal(zj, sq.Count);
                Assert.All(sq, q => { Assert.NotNull(q.Leader); Assert.Equal(Tuning.R_JIDI, q.Leader.Realm); Assert.InRange(q.Men.Count, 8, 12); Assert.NotNull(q.Leader.Ai);
                    Assert.Contains(q.Leader.Sect, def ? new[] { "qingyun", "xindeng" } : new[] { "wudu", "fengyu" }); Assert.Equal(def ? Team.Enemy : Team.Player, q.Leader.Team); });
                Assert.Equal(n, sq.Sum(q => q.Men.Count));
                var cap = M.Captain[def ? 1 : 0]; Assert.Equal(jd, cap == null ? 0 : 1); Assert.Equal(2, cap.Realm);
                _out.WriteLine($"{(def ? "守" : "攻")}: {n} 兵 / {sq.Count} 什长 / 百夫长 {cap.Name} {cap.Sect}");
            }
            _out.WriteLine($"攻方修士 {sim.Actors.Count(a => a.Team == Team.Player && a.Realm > 0 && a.Kind != "blood_bird")}, 其中带队 {X.Leaders.Count(a => a.Team == Team.Player)}, 攻城名单 {sim.Evil5.Attackers.Count}");
            Assert.All(X.Leaders, L => { Assert.DoesNotContain(L, sim.Evil5.Attackers); Assert.DoesNotContain(L, sim.Evil5.Defenders); Assert.Equal(0, L.SiegeRole); });
        }

        [Fact] public void Squad_leader_stays_with_its_squad()
        {
            var sim = Start(23); sim.T.God = true; var M = sim.Evil5Mortals.M;
            var sq = M.Squads.First(q => !q.Def && q.Men.All(u => u.Group == 0)); var L = sq.Leader;
            var c0 = sq.Center; Put(sim, L, c0.X + 45, c0.Z + 30);      // 把什长扔到 50 多米外: 他得自己回队
            float d0 = Sim.FlatDist(L.Pos, sq.Center);
            float dmin = 1e9f; for (float t = 0; t < 12; t += 1 / 30f) { sim.Step(1 / 30f); dmin = MathF.Min(dmin, Sim.FlatDist(L.Pos, sq.Center)); }
            float d1 = Sim.FlatDist(L.Pos, sq.Center);
            _out.WriteLine($"leader {L.Name} {d0:0} m -> closest {dmin:0} m, end {d1:0} m from squad (target {L.Target?.Name})");
            Assert.True(dmin < MortalTune.LeadR + 6, $"leader never came back: closest {dmin:0} m");
            Assert.True(d1 < MortalTune.GuardR, $"leader wandered off: {d1:0} m");      // 回来后可能在本队附近和敌修交手(护队), 不必贴着站
            Assert.True(L.Ai.Leader != null && Sim.IsMortalSoldier(L.Ai.Leader), "护队: Ai.Leader 指向本队的兵");
        }

        /// <summary>
        /// 策划 2026-12-06「队正会跟着自己的部下一起突进而不是脱离军队独自作战」: 门破 → 黑甲军结阵挡骑兵 → 冲锋结束解阵压上去, 这一段里
        /// 黑甲军每个十人队的队正都在本队里(离本队重心 MortalTune.LeadR 米上下), 本队往前压时他也一起往前压。两边的队正都在(互为敌修), 攻守修士撤掉。
        /// </summary>
        [Fact] public void Squad_leaders_advance_and_charge_with_their_men()
        {
            var sim = Start(3); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals;
            sim.E5Bats.Off = true;      // 只看凡人队正: 两边修士都杀了以后, 母舰的血蝠和兵马(2026-12-06 加量)二十几秒就把阵法核心啃碎, 战斗结束、FightT 不再走, 下面按战斗钟的循环就停不下来
            var cavs = X.M.Units.Where(u => u.Def && u.Group == 19).ToList(); float cavHp = cavs[0].A.MaxHp;
            foreach (var u in cavs) u.A.MaxHp = u.A.Hp = 1e6f;      // 门破前骑兵钉成不死(同 Black_army_braces_against_the_cavalry_sally_then_presses_on)
            Run(sim, 20f); BreakEyes(sim);
            int rn = E5.ROUT_N, rm = E5.ROUT_M; E5.ROUT_N = E5.ROUT_M = 0;
            try
            {
                foreach (var a in E.Defenders.Concat(E.Attackers).Where(a => !a.Dead).ToList()) sim.KillActor(a); E.NextReinT = 1e9f;
                for (float t1 = sim.FightT + 25f; sim.FightT < t1;) sim.Step(1 / 30f);
                foreach (var u in cavs) u.A.MaxHp = u.A.Hp = cavHp;
                var d = E.Door; sim.DamageStructure(d, d.Hp + 10, sim.Player);
                var sqs = X.M.Squads.Where(q => !q.Def && q.Leader != null && !q.Leader.Dead).ToList();
                var z0 = sqs.ToDictionary(q => q, q => (men: q.Center.Z, lead: q.Leader.Pos.Z));
                int n = 0, near = 0, far = 0; float worst = 0; var dists = new System.Collections.Generic.List<float>();
                float tEnd = sim.FightT + E5Army.CAV_SALLY_T + 15f;      // 结阵挡骑兵 → 解阵压上去 15 秒
                for (int k = 0; sim.FightT < tEnd; k++)
                {
                    sim.Step(1 / 30f); if (k % 15 != 0) continue;
                    foreach (var q in sqs)
                    {
                        var L = q.Leader; if (L.Dead || q.Broken || q.Alive < 3) continue;
                        float dc = Sim.FlatDist(L.Pos, q.Center); n++; dists.Add(dc); worst = MathF.Max(worst, dc);
                        if (dc <= MortalTune.LeadR + 3f) near++; if (dc > 2 * MortalTune.LeadR + 5f) far++;
                    }
                }
                dists.Sort(); float p50 = dists[dists.Count / 2], p95 = dists[(int)(dists.Count * .95f)];
                var moved = sqs.Where(q => !q.Leader.Dead && !q.Broken && q.Alive >= 3).Select(q => (men: z0[q].men - q.Center.Z, lead: z0[q].lead - q.Leader.Pos.Z)).ToList();
                _out.WriteLine($"{sqs.Count} squads, {n} samples: leader-squad median {p50:0.0} m, p95 {p95:0.0} m, worst {worst:0} m; within LeadR+3 {near}/{n}, beyond 2·LeadR+5 {far}; advance men/leader: {string.Join(" ", moved.Select(m => $"{m.men:0}/{m.lead:0}"))}");
                Assert.True(n > 200, "samples " + n);
                Assert.True(near >= n * .85f, $"leaders not with their squads: {near}/{n} within {MortalTune.LeadR + 3} m");
                Assert.True(far <= n * .03f, $"leaders off on their own: {far}/{n} beyond {2 * MortalTune.LeadR + 5} m");
                Assert.True(moved.Count >= 3, "squads left " + moved.Count);
                Assert.All(moved, m => { if (m.men > 15f) Assert.True(m.lead > m.men - 15f, $"squad advanced {m.men:0} m but its leader only {m.lead:0} m"); });
            }
            finally { E5.ROUT_N = rn; E5.ROUT_M = rm; }
        }

        [Fact] public void Squad_breaks_when_its_leader_dies_then_joins_a_neighbour()
        {
            var sim = Start(29); sim.T.God = true; var M = sim.Evil5Mortals.M;
            var sq = M.Squads.First(q => !q.Def && q.Men.All(u => u.Group == 1)); var men = sq.Men.Where(u => !u.A.Dead).ToList();
            var z0 = men.Average(u => u.A.Pos.Z);
            sim.KillActor(sq.Leader); Run(sim, 1.5f);
            Assert.True(sq.Broken);
            Assert.True(men.Count(u => u.RoutT > 0 && u.Why == 5) >= men.Count * .8f, "什长一死, 本队士气受挫");
            Assert.True(men.Average(u => u.A.Pos.Z) > z0 + 2, "黑甲兵往城外退");
            Run(sim, MortalTune.RoutT * 1.3f + 1);
            var alive = men.Where(u => !u.A.Dead).ToList();
            Assert.All(alive, u => { Assert.True(u.RoutT <= 0); Assert.NotNull(u.Squad); Assert.NotSame(sq, u.Squad); Assert.False(u.Squad.Leader.Dead); Assert.Contains(u, u.Squad.Men); });
            _out.WriteLine($"{alive.Count} men merged into squads {string.Join(",", alive.Select(u => u.Squad.Id).Distinct())}");
        }

        [Fact] public void Sim_step_is_fast_with_the_army()
        {
            var sim = Evil5BalanceTests.Make(77); sim.StartFight(Sim.Evil5Kind); sim.Ready = 0; sim.T.God = true;
            int actors = sim.Actors.Count, mortals = sim.Evil5Mortals.M.Units.Count;
            var sw = new Stopwatch(); float dt = 1 / 60f; double tot = 0, worst = 0; int n = 0;
            for (float t = 0; t < 90; t += dt)
            {
                if (t > 30 && sim.Evil5.Phase == 0) foreach (var e in sim.Evil5.Eyes) sim.DamageStructure(e, e.Hp + 10, sim.Player);      // 后 60 秒在大阵破后(两军接战)
                sw.Restart(); sim.Step(dt); sw.Stop(); double ms = sw.Elapsed.TotalMilliseconds; if (t > 1) { tot += ms; n++; worst = Math.Max(worst, ms); }
            }
            long g0 = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 600; i++) sim.Step(dt); long alloc = GC.GetAllocatedBytesForCurrentThread() - g0;
            string msg = $"evil_siege + army: actors={actors} (mortals {mortals}, alive {sim.Actors.Count(a => !a.Dead)}) step avg {tot / n:0.00}ms worst {worst:0.0}ms alloc/step {alloc / 600}B";
            _out.WriteLine(msg); File.WriteAllText(Path.Combine(Path.GetTempPath(), "evil5_army_perf.txt"), msg);
            Assert.True(tot / n < 8.0, msg);
        }
    }
}
