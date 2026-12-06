using System;
using System.Diagnostics;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 邪道第五章「皇城」双方战术(Sim.Evil5.Tactics.cs / Sim.Evil5.Army.cs; 策划 2026-12-05 定):
    /// 阶段切换、凡人拆阵眼算数、阵破后弓手齐射、门破后骑兵反冲锋、援军按时到与正道撤离、拆承天殿获胜、宫城走得通、骚扰打了就走、凡人不发呆、编制。
    /// </summary>
    [Collection("Evil5Serial")]
    public class Evil5TacticsTests
    {
        readonly ITestOutputHelper _out;
        public Evil5TacticsTests(ITestOutputHelper o) { _out = o; }

        /// <summary>开局并关掉余波(只检验战术本身)。</summary>
        static Sim Start(int seed = 11) { var sim = Evil5BalanceTests.Make(seed); sim.StartFight(Sim.Evil5Kind); sim.Ready = 0; sim.Evil5.NextShockT = 1e9f; return sim; }
        static void Run(Sim sim, float sec) { for (float t = 0; t < sec; t += 1 / 30f) sim.Step(1 / 30f); }
        /// <summary>按战斗时钟推进(顿帧时 FightT 走得慢; 门破后的计时按战斗时钟)。</summary>
        static void RunFight(Sim sim, float sec) { float t1 = sim.FightT + sec; for (int i = 0; i < 30 * 600 && sim.FightT < t1; i++) sim.Step(1 / 30f); }
        static void Put(Sim sim, Actor a, float x, float z) { a.Pos = new Vec3(x, sim.FloorAt(x, z), z); a.Vel = Vec3.Zero; a.Fly = false; a.OnGround = true; sim.UpdateBoxes(a); }
        static void BreakEyes(Sim sim) { foreach (var e in sim.Evil5.Eyes) sim.DamageStructure(e, e.Hp + 10, sim.Player); Run(sim, .1f); }
        static void BreakGate(Sim sim) { BreakEyes(sim); var d = sim.Evil5.Door; sim.DamageStructure(d, d.Hp + 10, sim.Player); Run(sim, .1f); }
        static void KillDefenders(Sim sim) { foreach (var a in sim.Actors.Where(x => x.Team == Team.Enemy && !x.Dead).ToList()) sim.KillActor(a); sim.Evil5.NextReinT = 1e9f; }

        [Fact] public void Phases_go_dome_gate_breach_then_retreat()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true;
            Assert.Equal(0, E.Phase); Assert.True(E.DomeOn);
            BreakEyes(sim); Assert.Equal(1, E.Phase); Assert.False(E.DomeOn);
            var d = E.Door; sim.DamageStructure(d, d.Hp + 10, sim.Player); Run(sim, .1f);
            Assert.Equal(2, E.Phase); Assert.False(E.Retreat); Assert.Empty(sim.Evil5Mortals.Rein);
            KillDefenders(sim);      // 开局就秒破阵和门, 大军还没到门口; 只验计时 → 撤离, 别让守军先把攻方打溃
            RunFight(sim, E5.HOLD_T + .5f);
            Assert.True(E.Retreat); Assert.Equal(2, E.Phase); Assert.False(E.Won);
            Assert.Equal(sim.Evil5Objective(0), CityPlan.HallFront);
        }

        [Fact] public void Mortal_wreckers_damage_the_eye()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true; KillDefenders(sim);
            var X = sim.Evil5Mortals; var eye = E.Eyes[1]; float hp0 = eye.Hp;
            var men = X.M.Units.Where(u => !u.Def && u.Group == 7).Take(5).ToList();
            for (int i = 0; i < men.Count; i++) { float a = i * 1.2566f; Put(sim, men[i].A, eye.X + MathF.Cos(a) * 3.1f, eye.Z + MathF.Sin(a) * 3.1f); men[i].Post = men[i].A.Pos; }
            Run(sim, 4f);
            _out.WriteLine($"eye {hp0:0} -> {eye.Hp:0}, mortal eye dmg {E.MortalEyeDmg:0}, wrecks {X.Wrecks}");
            Assert.True(E.MortalEyeDmg > 0, "mortals did not hit the eye");
            Assert.True(eye.Hp <= hp0 - E.MortalEyeDmg + 1, "mortal damage counts");
        }

        [Fact] public void Eyes_fall_to_mortals_and_cultivators_together()
        {
            // 不放墨寒出手: 只看黑甲军开拔到阵眼后确实在砸(阵眼掉血里有凡人那一份)
            var sim = Start(7); var E = sim.Evil5; sim.T.God = true;
            Run(sim, 60f);
            _out.WriteLine($"60s: eyes {string.Join(",", E.Eyes.Select(e => e.Hp.ToString("0")))} mortal dmg {E.MortalEyeDmg:0} wrecks {sim.Evil5Mortals.Wrecks} sorties {E.HarassSorties} backs {E.HarassBacks}");
            Assert.True(E.MortalEyeDmg > 0, "the black army never reached the eyes");
        }

        [Fact] public void Harassers_hit_and_run_while_the_dome_holds()
        {
            var sim = Start(5); var E = sim.Evil5; sim.T.God = true;
            var har = E.Defenders.Where(a => a.SiegeRole == 6).ToList(); Assert.Equal(E5.DEF_HARASS, har.Count);
            float outMax = 0; var outT = har.ToDictionary(a => a, a => 0f);
            for (float t = 0; t < 50; t += 1 / 30f)
            {
                float f0 = sim.FightT; sim.Step(1 / 30f); float fd = sim.FightT - f0;
                // 2026-12-06: 出阵时长按战斗时钟量(出阵计时本来就走战斗时钟)。原按步数量, 全场每杀一人顿帧 .05 秒, 开五行后杀得多, 一次出阵里顿帧累计 2 秒, 实际出阵时长没变也超线
                foreach (var a in har) { if (a.Dead) continue; outT[a] = a.SiegeHarOut ? outT[a] + fd : 0; outMax = MathF.Max(outMax, outT[a]); }
            }
            _out.WriteLine($"sorties {E.HarassSorties} backs {E.HarassBacks} longest sortie {outMax:0.0}s");
            Assert.True(E.HarassSorties >= 3, "harassers did not sortie");
            Assert.True(E.HarassBacks >= 2, "harassers did not come back");
            Assert.True(outMax <= E5.HAR_OUT * 1.15f + 1.5f, "a harasser stayed out " + outMax);      // 不恋战(出阵计时按战斗时钟, 顿帧时略长于真实秒数)
        }

        [Fact] public void Wall_archers_volley_after_the_dome_falls()
        {
            var sim = Start(5); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals;
            Run(sim, 10f);
            Assert.Equal(0, X.Volleys);
            BreakEyes(sim); Run(sim, .3f);
            // 外城广场上留一队黑甲兵(按战术他们正往射程外撤; 这里钉住十个人在弓手射程里)
            var men = X.M.Units.Where(u => !u.Def && u.Group == 0 && !u.A.Dead).Take(10).ToList();
            for (int i = 0; i < men.Count; i++) { var u = men[i]; Put(sim, u.A, -36 + (i % 5) * 2.5f, 42 + (i / 5) * 2.5f); u.Post = u.A.Pos; u.Leash = 2; u.A.MaxHp = u.A.Hp = 1e6f; }
            int v0 = X.Volleys; float tv = -1; int sync = 0;
            for (float t = 0; t < 12 && sync < 6; t += 1 / 30f)
            {
                sim.Step(1 / 30f);
                if (tv < 0 && X.Volleys > v0) tv = sim.Time;
                if (tv >= 0) sync = X.M.Units.Count(u => u.Def && u.Group == 10 && u.S.ShotT >= tv - .05f && u.S.ShotT <= tv + 1.5f);
            }
            _out.WriteLine($"volleys {X.Volleys}, archers loosing together {sync}");
            Assert.True(X.Volleys > v0, "no volley after the dome fell");
            Assert.True(sync >= 6, "archers did not loose together: " + sync);
        }

        [Fact] public void Cavalry_counter_charges_only_after_the_gate_breaks()
        {
            var sim = Start(3); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals;
            // 只看骑兵的战术时机: 骑兵钉成不死(同 Wall_archers 钉住的黑甲兵)。2026-12-06: 局面稍一漂移(开不开五行都一样), 攻方雾都结丹的飞剑就会在门破前后把这队骑兵杀光, 测不到冲锋
            foreach (var u in X.M.Units.Where(u => u.Def && u.Group == 19)) u.A.MaxHp = u.A.Hp = 1e6f;
            Run(sim, 20f); BreakEyes(sim); Run(sim, 25f);
            Assert.Equal(0, X.CavChargesBefore);
            var d = E.Door; sim.DamageStructure(d, d.Hp + 10, sim.Player); Run(sim, .1f); float t0 = sim.Time;
            Run(sim, E5Army.CAV_SALLY_T);
            _out.WriteLine($"charges before {X.CavChargesBefore} after {X.CavChargesAfter}, first {X.FirstCavChargeT - t0:0.0}s after the gate broke");
            Assert.True(X.CavChargesAfter > 0, "cavalry never charged");
            Assert.True(X.FirstCavChargeT >= t0, "charge came before the gate broke");
        }

        [Fact] public void Black_army_clears_the_plaza_then_takes_the_wall()
        {
            var sim = Start(3); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals;
            BreakGate(sim); E.NextReinT = 1e9f; foreach (var a in E.Defenders.Where(a => !a.Dead).ToList()) sim.KillActor(a);      // 只看凡人战术: 正道修士放着不管会把凡人一扫而空(那是墨寒和攻城修士的活)
            int mach0 = E.MachinesDown;
            RunFight(sim, E5Army.CLEAR_T + 60f);
            int onWall = X.M.Units.Count(u => !u.Def && u.Wall && !u.A.Dead);
            _out.WriteLine($"cleared {X.Cleared}, climbed {X.Climbed}, on wall {onWall}, wall def alive {X.M.Units.Count(u => u.Def && u.Wall && !u.A.Dead)}, machines down {E.MachinesDown - mach0}, mortal machine dmg {E.MortalMachineDmg:0}");
            Assert.True(X.Cleared); Assert.True(X.Climbed > 0, "nobody went up the wall");
            Assert.True(X.M.Units.Where(u => !u.Def && u.Wall).All(u => u.Group == 1 || u.Group == 7), "only spears and wreckers go up");
            Assert.True(E.MortalMachineDmg > 0 || X.M.Units.Count(u => u.Def && u.Wall && u.A.Dead) > 0, "wall party neither wrecked machines nor killed archers");
        }

        [Fact] public void Reinforcements_arrive_on_time_and_the_righteous_fall_back()
        {
            float hold0 = E5.HOLD_T; E5.HOLD_T = 30f;      // 门破后守 30 秒就撤(默认 60 秒时守方修士多半已战死, 看不出"撤")
            try {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals;
            BreakGate(sim); E.NextReinT = 1e9f;
            RunFight(sim, E5.HOLD_T - 1); Assert.False(E.Retreat); Assert.Empty(X.Rein);
            RunFight(sim, 1.6f); Assert.True(E.Retreat);
            Assert.Equal(100, X.Rein.Count); Assert.All(X.Rein, u => { Assert.False(u.Def); Assert.Equal(Team.Player, u.A.Team); Assert.Equal(0, u.A.Realm); });
            // 编制: 援军也是十个十人队(筑基队正) + 一名结丹百夫长
            // 按"队里有援军"数队: 什长战死的黑甲军散兵会并入最近的同侧队(MortalJoinSquad), 援军队里可能混进一两个(2026-12-06 全员软推后此种子出现 1 人)
            var sq = X.M.Squads.Where(q => q.Men.Any(u => u.Group >= 20)).ToList();
            Assert.Equal(10, sq.Count); Assert.All(sq, q => Assert.Equal(Tuning.R_JIDI, q.Leader.Realm));
            Assert.NotNull(X.ReinCaptain); Assert.Equal(2, X.ReinCaptain.Realm);
            // 正道撤离: 修士往承天殿退
            var defs = E.Defenders.Where(a => !a.Dead).ToList(); float d0 = defs.Average(a => Sim.FlatDist(a.Pos, CityPlan.HallFront));
            RunFight(sim, 40f);      // 且战且退: 按战斗时钟给 40 秒(顿帧时实时会比战斗钟快)
            var alive = defs.Where(a => !a.Dead).ToList(); float d1 = alive.Average(a => Sim.FlatDist(a.Pos, CityPlan.HallFront));
            int near = alive.Count(a => Sim.FlatDist(a.Pos, CityPlan.HallFront) < 35);
            _out.WriteLine($"righteous mean distance to the hall {d0:0} -> {d1:0}; {near}/{alive.Count} within 35 m; rein alive {X.Rein.Count(u => !u.A.Dead)}");
            Assert.True(d1 < d0 - 20, "the righteous did not fall back");
            Assert.True(near >= alive.Count * .5f, "most righteous should be at the hall");
            var ground = X.M.Units.Where(u => u.Def && !u.Wall && !u.A.Dead && u.A.Pos.Y < 3f && u.Post.Y < 3f).ToList();      // 墙头 / 马道上的弓手不算地面
            Assert.All(ground, u => Assert.True(u.Post.Z < -80, "def mortal post " + u.Post));
            } finally { E5.HOLD_T = hold0; }
        }

        [Fact] public void Dome_surface_passes_through_the_three_weak_points()
        {
            var sim = Start(); var E = sim.Evil5;
            for (int i = 0; i < 3; i++)
            {
                var e = CityPlan.Eyes[i]; float ex = (e.X - CityPlan.DomeC.X) / CityPlan.DomeRX, ez = (e.Z - CityPlan.DomeC.Z) / CityPlan.DomeRZ;
                Assert.InRange(ex * ex + ez * ez, .99f, 1.01f);      // 罩面正好经过薄弱处
                Assert.StartsWith(CityPlan.EyePrefix, E.Eyes[i].Name); Assert.Equal(E5.EYE_HP, E.Eyes[i].MaxHp);
                var o = e + CityPlan.DomeOut(e) * 6f; Assert.False(CityPlan.InDome(o), "outer side of the weak point is outside the dome");
            }
            // 黑甲军阶段一的站位都在罩外
            Run(sim, 1f); var X = sim.Evil5Mortals;
            foreach (var u in X.M.Units) if (!u.Def && !u.A.Dead) Assert.False(CityPlan.InDome(u.Post), "evil post inside the dome " + u.Post + " group " + u.Group);
        }

        [Fact] public void Breaking_the_hall_alone_does_not_win()
        {
            var sim = Start(); var E = sim.Evil5; var P = sim.Player; sim.T.God = true;
            BreakGate(sim); KillDefenders(sim);
            // 殿没塌时核心打不到
            sim.CoreDamage(500, P, CityPlan.CorePos); Assert.Equal(E5.CORE_HP, E.Core.Hp);
            foreach (var s in E.Hall.Where(s => s.Name.Contains("柱")).ToList()) sim.HallDamage(s, s.Hp + 1, P, new Vec3(s.X, 3, s.Z));
            Assert.True(E.HallDown); RunFight(sim, 5f);
            Assert.False(E.Won); Assert.False(E.CoreDown); Assert.True(string.IsNullOrEmpty(E.Fail), "fail " + E.Fail);
        }

        [Fact] public void Destroying_the_core_wins()
        {
            var sim = Start(); var E = sim.Evil5; var P = sim.Player; sim.T.God = true; bool won = false; sim.OnFightWon = () => won = true;
            BreakGate(sim); KillDefenders(sim);
            // 修士法宝打殿: 邪道算数, 正道不算
            var pillar = E.Hall.First(s => s.Name.Contains("前檐柱") && s.X > 0 && s.X < 10); float hp0 = pillar.Hp;
            Put(sim, P, pillar.X, pillar.Z + 9);
            for (int i = 0; i < 120; i++) { if (i % 15 == 0) sim.FireSword(P, new Vec3(pillar.X, 5, pillar.Z), null, null, false); sim.Step(1 / 30f); }
            Assert.True(pillar.Hp < hp0, "Mohan's sword did not hurt the pillar");
            // 凡人砸殿: 放一名援军枪兵到殿前
            var X = sim.Evil5Mortals; var spear = X.M.Units.First(u => !u.Def && u.Group == 1);
            var door = E.Hall.First(s => s.Name.EndsWith("殿门")); Put(sim, spear.A, door.X + .5f, door.Z + 1.6f); spear.Post = spear.A.Pos; spear.Task = 0;
            float m0 = E.MortalHallDmg; Run(sim, 3f); Assert.True(E.MortalHallDmg > m0, "mortal did not hit the hall");
            // 断三根柱子不垮, 断到只剩一半就垮 → 胜
            var pillars = E.Hall.Where(s => s.Name.Contains("柱")).ToList(); Assert.Equal(8, pillars.Count);
            for (int i = 0; i < pillars.Count - CityPlan.HallPillarMin - 1; i++) sim.HallDamage(pillars[i], pillars[i].Hp + 1, P, new Vec3(pillars[i].X, 3, pillars[i].Z));
            Assert.False(E.HallDown); Assert.False(E.Won);
            var last = pillars[pillars.Count - CityPlan.HallPillarMin - 1]; sim.HallDamage(last, last.Hp + 1, P, new Vec3(last.X, 3, last.Z));
            Assert.True(E.HallDown); Assert.False(E.Won, "hall down is not the win: the array core is");
            Assert.Equal(StructState.Destroyed, E.HallShell.State);
            // 殿塌了核心露出来: 墨寒的剑打得到核心
            var c = E.Core; float c0 = c.Hp; Put(sim, P, c.X, c.Z + 8);
            for (int i = 0; i < 60; i++) { if (i % 15 == 0) sim.FireSword(P, new Vec3(c.X, 3, c.Z), null, null, false); sim.Step(1 / 30f); }
            Assert.True(c.Hp < c0, "Mohan's sword did not hurt the core");
            // 核心只认墨寒: 别的攻城修士 / 凡人打核心按 CORE_AI_K / CORE_MORTAL_K 算(默认 0)
            float k1 = c.Hp; sim.CoreDamage(500, E.Attackers.First(a => !a.Dead), CityPlan.CorePos); sim.CoreDamage(500, spear.A, CityPlan.CorePos);
            Assert.Equal(k1 - 500 * (E5.CORE_AI_K + E5.CORE_MORTAL_K), c.Hp, 1);
            sim.CoreDamage(c.Hp + 1, P, CityPlan.CorePos);
            Assert.True(E.CoreDown); Assert.True(E.Won); Assert.Equal(3, E.Phase);
            Run(sim, 3f); Assert.True(won, "OnFightWon fired");
        }

        [Fact] public void Roof_frame_down_also_brings_the_hall_down_but_does_not_win()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true; BreakGate(sim);
            var roof = E.Hall.First(s => s.Name.EndsWith("屋架")); sim.HallDamage(roof, roof.MaxHp * .5f, sim.Player, new Vec3(0, 16, CityPlan.HallZ));
            Assert.False(E.HallDown); Assert.Equal(roof.MaxHp * .5f, roof.Hp, 1);      // 没有护盾、不回血: 打多少掉多少
            sim.HallDamage(roof, roof.Hp + 1, sim.Player, new Vec3(0, 16, CityPlan.HallZ));
            Assert.True(E.HallDown); Assert.False(E.Won); Assert.False(E.CoreDown);
        }

        [Fact] public void Core_ring_is_reachable_on_foot_after_the_hall_falls()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true; BreakGate(sim); KillDefenders(sim);
            foreach (var s in E.Hall.Where(s => s.Name.EndsWith("屋架")).ToList()) sim.HallDamage(s, s.Hp + 1, sim.Player, new Vec3(0, 16, CityPlan.HallZ));
            var X = sim.Evil5Mortals; X.SallyEndT = -1; X.Cleared = true;
            var us = X.M.Units.Where(u => !u.Def && !u.A.Dead && (u.Group == 1 || u.Group == 7)).Take(8).ToList();
            for (int i = 0; i < us.Count; i++) { Put(sim, us[i].A, -10 + i * 3, CityPlan.HallZ + CityPlan.HallHD + 9); us[i].A.MaxHp = us[i].A.Hp = 1e6f; }
            float c0 = E.Core.Hp; E.Retreat = true; X.PostKey = -1; RunFight(sim, 25f);
            Assert.All(us, u => Assert.True(Sim.FlatDist(u.Post, CityPlan.CorePos) < 12.5f, "post not around the core " + u.Post));
            int near = us.Count(u => !u.A.Dead && Sim.FlatDist(u.A.Pos, u.Post) < 3f);
            _out.WriteLine($"at post {near}/{us.Count}; mortal core dmg {E.MortalCoreDmg:0}");
            Assert.True(near >= us.Count - 1, "mortals did not reach the core ring");
        }

        [Fact] public void Hall_is_reachable_on_foot_and_by_air()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true; BreakGate(sim); KillDefenders(sim);
            var X = sim.Evil5Mortals; X.SallyEndT = -1; X.Cleared = true;      foreach (var s in E.Hall) s.MaxHp = s.Hp = 1e9f;      // 跳过骑兵出城与清场; 殿不让砸塌(只看走路, 否则殿塌后岗位改成围核心)
            E.HoldT = E5.HOLD_T; RunFight(sim, .2f); Assert.True(E.Retreat);
            // 凡人: 从门外 / 门内广场各派几个去殿前、殿侧、殿后的砸殿位置
            var men = X.M.Units.Where(u => !u.Def && u.Group == 0).Take(6).ToList();
            float[] starts = { 40, 30, -10, -12, 0, 35 }; int[] spots = { 3, 40, 60, 10, 33, 70 };
            for (int i = 0; i < men.Count; i++)
            {
                var u = men[i]; Put(sim, u.A, (i - 2.5f) * 3f, starts[i]);
                u.Post = Sim.HallWreckSpot(spots[i], out _); u.Leash = 5; u.Run = 1; u.Task = 0;
            }
            // 修士: 一名攻城修士按殿前站位走
            var K = E.Attackers.First(a => a != E.Commander && a != E.Tujiu); Put(sim, K, 6, 30);
            Run(sim, 60f);
            for (int i = 0; i < men.Count; i++)
            {
                var u = men[i]; float d = Sim.FlatDist(u.A.Pos, u.Post);
                _out.WriteLine($"{u.A.Name} from z {starts[i]} -> {u.A.Pos} (post {u.Post}) {d:0.0} m");
                Assert.True(d < 3f, $"mortal stuck at {u.A.Pos}, post {u.Post}");
            }
            float dk = Sim.FlatDist(K.Pos, CityPlan.HallFront); _out.WriteLine($"cultivator {dk:0} m from the hall front");
            Assert.True(dk < 25, "cultivator did not reach the hall: " + K.Pos);
        }

        /// <summary>凡人面对敌人不发呆: 身边 5 米内有够得着的敌方凡人时, 必须有对手(或正在躲 / 后撤 / 被关卡接管)。</summary>
        [Fact] public void Mortals_do_not_idle_next_to_enemies()
        {
            var sim = Start(17); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals; var M = X.M;
            int cases = 0, idle = 0;
            for (int f = 0; f < 30 * 150; f++)
            {
                if (f == 30 * 60 && E.Phase == 0) BreakEyes(sim);
                if (f == 30 * 75 && E.Phase == 1) { var d = E.Door; sim.DamageStructure(d, d.Hp + 10, sim.Player); }
                sim.Step(1 / 30f);
                if (f % 15 != 0) continue;
                foreach (var u in M.Units)
                {
                    var A = u.A; if (A.Dead || A.Gone || u.Busy || u.FleeT > 0 || u.RoutT > 0 || A.Stagger > 0) continue;
                    bool foe = false;
                    foreach (var e in M.Units) { if (e.Def == u.Def || e.A.Dead || e.A.Gone) continue; if (Sim.FlatDist(e.A.Pos, A.Pos) < 5 && MathF.Abs(e.A.Pos.Y - A.Pos.Y) < 3) { foe = true; break; } }
                    if (!foe) continue;
                    cases++; if (u.S.Tgt == null || u.S.Tgt.Dead) idle++;
                }
            }
            _out.WriteLine($"close-contact samples {cases}, idle {idle} ({(cases > 0 ? idle * 100f / cases : 0):0.0}%)");
            Assert.True(cases > 50, "no close fighting sampled");
            Assert.True(idle <= cases * .05f, $"idle {idle}/{cases}");
        }

        /// <summary>步进耗时: 双方百人队 + 修士 + 骑禽队, 打到门破、援军到(峰值人数), 单线程无头。</summary>
        [Fact] public void Sim_step_time_through_the_whole_fight()
        {
            var sim = Evil5BalanceTests.Make(77); sim.StartFight(Sim.Evil5Kind); sim.Ready = 0; sim.T.God = true; var E = sim.Evil5;
            int a0 = sim.Actors.Count;
            var sw = new Stopwatch(); float dt = 1 / 60f; double tot = 0, worst = 0; int n = 0; int peak = 0;
            for (float t = 0; t < 120; t += dt)
            {
                if (t > 30 && E.Phase == 0) foreach (var e in E.Eyes) sim.DamageStructure(e, e.Hp + 10, sim.Player);
                if (t > 50 && E.Phase == 1) sim.DamageStructure(E.Door, E.Door.Hp + 10, sim.Player);
                if (t > 60 && E.Phase == 2 && !E.Retreat) E.HoldT = E5.HOLD_T;
                sw.Restart(); sim.Step(dt); sw.Stop(); double ms = sw.Elapsed.TotalMilliseconds; if (t > 1) { tot += ms; n++; worst = Math.Max(worst, ms); }
                peak = Math.Max(peak, sim.Actors.Count(a => !a.Dead && !a.Gone));
            }
            string msg = $"evil_siege tactics: actors at start {a0}, peak alive {peak}, total {sim.Actors.Count}; step avg {tot / n:0.00}ms worst {worst:0.0}ms";
            _out.WriteLine(msg); System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "evil5_tactics_perf.txt"), msg);
            Assert.True(a0 >= 300, "actors " + a0);
            Assert.True(tot / n < 8.0, msg);      // 与 Sim_step_is_fast_with_the_army 同一上限; 目标 < 4 ms(实测写进设定文档)
        }
    }
}
