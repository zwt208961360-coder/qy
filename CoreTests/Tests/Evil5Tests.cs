using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>邪道第五章「皇城」(Sim.Evil5.cs / CityPlan.cs): 开局阵容、护城大阵、阵眼 → 城门 → 守破口、守城器械、援兵、胜负。E5 为静态调参表, 与平衡测试共用串行组。</summary>
    [Collection("Evil5Serial")]
    public class Evil5Tests
    {
        static StoryLines Lines(string file)
        {
            var dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            {
                var p = Path.Combine(dir, "UnityProject", "Assets", "_Qingyun", "Data", file);
                if (File.Exists(p)) return StoryLines.Parse(File.ReadAllText(p));
            }
            return null;
        }

        static Sim Start(int seed = 11)
        {
            var sim = new Sim(null, new CityEnv(), new SimEvents(), new Rng(seed)); sim.EnvFactory = k => k == CityPlan.Scene ? new CityEnv() : new WorldEnv { Kind = k };
            sim.CreatePlayer(); sim.StoryE5 = Lines("evil5_lines.json");
            sim.StartFight(Sim.Evil5Kind); sim.Ready = 0;
            return sim;
        }

        static void Run(Sim sim, float sec) { for (float t = 0; t < sec; t += 1 / 30f) sim.Step(1 / 30f); }
        /// <summary>按战斗时钟推进(顿帧/慢动作时 FightT 比真实时间走得慢)。</summary>
        static void RunFight(Sim sim, float sec) { float t1 = sim.FightT + sec; for (int i = 0; i < 30 * 60 * 10 && sim.FightT < t1; i++) sim.Step(1 / 30f); }
        static void Put(Sim sim, Actor a, float x, float z) { a.Pos = new Vec3(x, sim.FloorAt(x, z), z); a.Vel = Vec3.Zero; a.Fly = false; a.OnGround = true; sim.UpdateBoxes(a); }
        static void BreakEyes(Sim sim) { foreach (var e in sim.Evil5.Eyes) sim.DamageStructure(e, e.Hp + 10, sim.Player); RunFight(sim, .1f); }
        static void BreakGate(Sim sim) { BreakEyes(sim); var d = sim.Evil5.Door; sim.DamageStructure(d, d.Hp + 10, sim.Player); RunFight(sim, .1f); }

        [Fact] public void Lines_have_every_section_and_bark_the_chapter_uses()
        {
            var L = Lines("evil5_lines.json"); Assert.NotNull(L);
            foreach (var s in new[] { "intro", "end_base", "end_boss_dead", "end_boss_alive", "end_tujiu_dead", "end_heavy", "end_light", "end_machines", "epilogue" }) Assert.NotEmpty(L.Section(s));
            foreach (var b in new[] { "start", "eye_down", "dome_down", "machine_down", "gate_down", "rein", "boss_down", "tujiu_down", "commander_down", "time_low", "yuanying_return", "rout", "win" })
                Assert.True(L.Bark(b) != null && L.Bark(b).Count > 0, "missing bark " + b);
            // 两份数据(Unity Resources 用 _Qingyun/Data, 打包用 StreamingAssets)必须一致
            var dir = AppContext.BaseDirectory; string a = null, c = null;
            for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            {
                var p = Path.Combine(dir, "UnityProject", "Assets", "_Qingyun", "Data", "evil5_lines.json"); var q = Path.Combine(dir, "UnityProject", "Assets", "StreamingAssets", "Data", "evil5_lines.json");
                if (File.Exists(p) && File.Exists(q)) { a = File.ReadAllText(p); c = File.ReadAllText(q); break; }
            }
            Assert.NotNull(a); Assert.Equal(a, c);
        }

        [Fact] public void Setup_has_fifty_attackers_thirty_defenders_eyes_machines_and_gate()
        {
            var sim = Start(); var E = sim.Evil5; var P = sim.Player;
            Assert.True(sim.Evil5On); Assert.IsType<CityEnv>(sim.Env); Assert.Equal(CityPlan.Scene, sim.Env.Kind);
            Assert.Equal(Team.Player, P.Team); Assert.Equal(2, P.Realm);
            Assert.Equal(E5.ATK_JD + E5.ATK_ZJ + 2, E.Attackers.Count); Assert.True(E.Attackers.Count >= 50, "attackers " + E.Attackers.Count);
            Assert.Equal(E5.DEF_JD + E5.DEF_ZJ, E.Defenders.Count); Assert.True(E.Defenders.Count >= 30, "defenders " + E.Defenders.Count);
            Assert.All(E.Attackers, a => { Assert.Equal(Team.Player, a.Team); Assert.True(a.Evil); Assert.Equal(1, a.SiegeRole); });
            Assert.All(E.Defenders, a => { Assert.Equal(Team.Enemy, a.Team); Assert.InRange(a.SiegeRole, 2, 4); });
            Assert.All(E.Attackers.Concat(E.Defenders), a => Assert.InRange(a.Realm, 1, 2));      // 只有结丹/筑基, 元婴在远空
            Assert.True(sim.Actors.Count >= 85, "actors " + sim.Actors.Count);
            Assert.Equal(3, E.EyesAlive); Assert.All(E.Eyes, e => Assert.Equal(E5.EYE_HP, e.MaxHp));
            Assert.NotNull(E.Door); Assert.Equal(E5.GATE_HP, E.Door.MaxHp);
            Assert.Equal(CityPlan.Machines.Length, E.Machines.Count); Assert.Contains(E.Machines, m => m.Kind == 0); Assert.Contains(E.Machines, m => m.Kind == 1); Assert.Contains(E.Machines, m => m.Kind == 2);
            Assert.All(E.Machines, m => Assert.True(m.Muzzle.Y >= CityPlan.WallH, "machines sit on the wall"));
            Assert.True(E.DomeOn); Assert.Equal(0, E.Phase); Assert.True(sim.EndT >= 99f, "result is held until the breach is held");
            Assert.NotNull(E.Commander); Assert.NotNull(E.Tujiu); Assert.Null(E.Boss);
            Assert.False(CityPlan.InDome(P.Pos)); foreach (var e in CityPlan.Eyes) Assert.False(CityPlan.InDome(e), "eyes sit outside the dome");
            Assert.True(CityPlan.InDome(CityPlan.Palace));
        }

        [Fact] public void Dome_pushes_evil_out_and_lets_righteous_in()
        {
            var sim = Start(); var P = sim.Player; sim.T.God = true;
            Put(sim, P, 0, -40); Assert.True(CityPlan.InDome(P.Pos));
            Run(sim, .2f);
            Assert.False(CityPlan.InDome(P.Pos, -.5f), "Mohan pushed out: " + P.Pos);
            var d = sim.Evil5.Defenders.First(a => a.SiegeRole == 4); Put(sim, d, 0, -12);
            sim.Step(1 / 30f);
            Assert.True(CityPlan.InDome(d.Pos), "defenders are not blocked");
        }

        [Fact] public void Only_evil_damage_counts_and_dome_falls_when_three_eyes_break()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true;
            // 墨寒近距离朝南阵眼出剑: 阵眼掉血
            foreach (var a in sim.Actors.Where(x => x.Team == Team.Enemy).ToList()) sim.KillActor(a);
            var eye = E.Eyes[1]; var P = sim.Player; Put(sim, P, eye.X, eye.Z + 9);
            float hp0 = eye.Hp;
            for (int i = 0; i < 150; i++) { if (i % 15 == 0) sim.FireSword(P, new Vec3(eye.X, 4, eye.Z), null, null, false); sim.Step(1 / 30f); }
            Assert.True(eye.Hp < hp0, "eye took damage from Mohan");
            for (int i = 0; i < 2; i++) { sim.DamageStructure(E.Eyes[i], E.Eyes[i].Hp + 10, P); }
            RunFight(sim, .1f); Assert.True(E.DomeOn); Assert.Equal(1, E.EyesAlive); Assert.Equal(0, E.Phase);
            sim.DamageStructure(E.Eyes[2], E.Eyes[2].Hp + 10, P); RunFight(sim, .1f);
            Assert.False(E.DomeOn); Assert.Equal(1, E.Phase); Assert.Equal(3, E.EyesDown);
            Assert.DoesNotContain(E.Defenders, a => !a.Dead && a.SiegeRole == 2);      // 守眼的人退回城门
        }

        [Fact] public void Gate_breaks_only_after_dome_and_brings_out_the_general()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true;
            BreakGate(sim);
            Assert.Equal(2, E.Phase); Assert.NotNull(E.Boss); Assert.Equal("秦怀素", E.Boss.Name); Assert.Equal(5, E.Boss.SiegeRole);
            Assert.Equal(E5.BOSS_GUARDS, E.Defenders.Count(a => a.Name == "守将亲卫"));
            Assert.Equal(0, E.HoldT);
        }

        [Fact] public void Holding_the_breach_wins()
        {
            var sim = Start(); var E = sim.Evil5; var P = sim.Player; sim.T.God = true; bool won = false; sim.OnFightWon = () => won = true;
            BreakGate(sim); E.NextReinT = 1e9f;
            foreach (var a in sim.Actors.Where(x => x.Team == Team.Enemy).ToList()) sim.KillActor(a);
            Put(sim, P, CityPlan.Breach.X, CityPlan.Breach.Z);
            Run(sim, E5.HOLD_T * .5f);
            Assert.InRange(E.HoldT, E5.HOLD_T * .4f, E5.HOLD_T * .6f); Assert.False(E.Won);
            // 离开破口: 守势缓慢回落
            Put(sim, P, 0, 60); float h = E.HoldT; Run(sim, 2f); Assert.True(E.HoldT < h);
            Put(sim, P, CityPlan.Breach.X, CityPlan.Breach.Z);
            for (float t = 0; t < E5.HOLD_T + 6 && !won; t += 1 / 30f) { sim.Step(1 / 30f); if (!P.Dead) Put(sim, P, CityPlan.Breach.X, CityPlan.Breach.Z); }
            Assert.True(E.Won); Assert.Equal(3, E.Phase); Assert.True(won, "OnFightWon fired");
        }

        [Fact] public void Outnumbered_breach_does_not_progress()
        {
            var sim = Start(); var E = sim.Evil5; var P = sim.Player; sim.T.God = true;
            BreakGate(sim); E.NextReinT = 1e9f;
            // 破口里正道人多(守将与亲卫就在边上), 己方大军都还在城外
            foreach (var a in E.Defenders.Where(x => !x.Dead).Take(10)) Put(sim, a, CityPlan.Breach.X + 3, CityPlan.Breach.Z - 3);
            Put(sim, P, CityPlan.Breach.X, CityPlan.Breach.Z);
            foreach (var a in E.Attackers) if (FlatD(a.Pos, CityPlan.Breach) < E5.HOLD_R + 2) Put(sim, a, a.Pos.X, 120);
            sim.Step(1 / 30f);
            Assert.True(E.HoldThem > E.HoldUs, $"us {E.HoldUs} them {E.HoldThem}"); Assert.True(E.HoldContested); Assert.Equal(0, E.HoldT);
        }
        static float FlatD(Vec3 a, Vec3 b) { float dx = a.X - b.X, dz = a.Z - b.Z; return MathF.Sqrt(dx * dx + dz * dz); }

        [Fact] public void Machines_aim_then_fire_at_attackers_in_range()
        {
            var sim = Start(); var E = sim.Evil5; var P = sim.Player; sim.T.God = true;
            BreakEyes(sim);
            Put(sim, P, 0, 60);
            Run(sim, 12f);
            Assert.Contains(E.Machines, m => m.Fired > 0);
            var mm = E.Machines.First(m => m.Alive); int down = E.MachinesDown; sim.DamageStructure(mm.S, mm.S.Hp + 10, P); RunFight(sim, .3f);
            Assert.False(mm.Alive); Assert.Equal(down + 1, E.MachinesDown); Assert.Equal(-1, mm.Fired);
        }

        [Fact] public void Reinforcements_arrive_in_waves_from_the_north()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true;
            int before = E.Defenders.Count;
            RunFight(sim, E5.REIN_FIRST - 1); Assert.Equal(0, E.ReinWaves);
            RunFight(sim, 2f);
            Assert.Equal(1, E.ReinWaves); Assert.InRange(E.ReinArrived, 1, E5.REIN_N);
            Assert.Equal(before + E.ReinArrived, E.Defenders.Count);
            var rein = E.Defenders.Skip(before).ToList(); Assert.All(rein, a => { Assert.Equal(Team.Enemy, a.Team); Assert.Equal(4, a.SiegeRole); Assert.True(a.Pos.Z < CityPlan.InnerN, "from the north"); });
            RunFight(sim, E5.REIN_GAP + 1); Assert.Equal(2, E.ReinWaves);
        }

        [Fact] public void Rout_loses()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true; string fail = null; sim.OnEvilFailed = t => fail = t;
            foreach (var a in E.Attackers.Skip(E5.ROUT_N - 1).ToList()) sim.KillActor(a);
            Run(sim, .2f);
            Assert.NotNull(fail); Assert.Equal("rout", E.Fail); Assert.True(sim.EvilFailed);
        }

        [Fact] public void Far_duel_ending_loses_on_time()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true; string fail = null; sim.OnEvilFailed = t => fail = t;
            sim.FightT = E5.TIME_LIMIT + .1f; Run(sim, .2f);
            Assert.NotNull(fail); Assert.Equal("time", E.Fail);
        }

        /// <summary>真实失败条件: 墨寒站着不动(不进破口), 攻城军自己赢不了 —— 墨寒战死 / 溃散 / 时限到, 总之是败。</summary>
        [Fact] public void Idle_hero_loses()
        {
            var sim = Start(23); var E = sim.Evil5; bool won = false; string fail = null;
            sim.OnFightWon = () => won = true; sim.OnEvilFailed = t => fail = t;
            // 按战斗时钟跑到时限之后(顿帧/慢动作时 FightT 比步数慢: 600 秒时限约要 611 秒的步数; 原先按步数只跑 610 秒, 射程翻倍后正好差一秒没到时限)
            for (int i = 0; i < 30 * (int)(E5.TIME_LIMIT + 120) && sim.FightT < E5.TIME_LIMIT + 5 && !won && fail == null && !sim.Player.Dead; i++) sim.Step(1 / 30f);
            Assert.False(won, "idle hero won");
            Assert.True(fail != null || sim.Player.Dead, "idle hero neither died nor failed: phase " + E.Phase);
        }

        [Fact] public void Restart_rebuilds_the_city()
        {
            var sim = Start(); BreakGate(sim); Assert.Equal(2, sim.Evil5.Phase);
            sim.StartFight(Sim.Evil5Kind); sim.Ready = 0;
            var E = sim.Evil5; Assert.Equal(0, E.Phase); Assert.True(E.DomeOn); Assert.Equal(3, E.EyesAlive); Assert.Equal(StructState.Intact, E.Door.State);
            Assert.Equal(E5.ATK_JD + E5.ATK_ZJ + 2 + 1, sim.Actors.Count(a => a.Team == Team.Player));
        }
    }
}
