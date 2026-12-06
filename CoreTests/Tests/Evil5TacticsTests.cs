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
            sim.E5Bats.Off = true;      // 只验阶段计时: 守军被清空后血蝠会把阵法核心啃碎提前判胜(那条见 Evil5BatTests)
            Assert.Equal(0, E.Phase); Assert.True(E.DomeOn);
            BreakEyes(sim); Assert.Equal(1, E.Phase); Assert.False(E.DomeOn);
            var d = E.Door; sim.DamageStructure(d, d.Hp + 10, sim.Player); Run(sim, .1f);
            Assert.Equal(2, E.Phase); Assert.False(E.Retreat); Assert.Equal(100, sim.Evil5Mortals.Rein.Count);      // 援军百人队门破即出发(策划 2026-12-06)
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
            // 2026-12-06 阵眼加厚到打不穿: 这条只验「凡人砸阵眼算数」。原来靠修士 60 秒内打不穿三处(seed 7 原本 50 秒破阵, 黑甲军刚到只砸了 600),
            // 换了门派后同一种子 44 秒就破、黑甲军还没到; 六个种子量过破阵时间并没有整体变快(见 Docs/DESIGN_武道.md), 是测试前提踩在边上
            foreach (var e in E.Eyes) { e.MaxHp *= 100; e.Hp = e.MaxHp; }
            Run(sim, 60f);
            _out.WriteLine($"60s: eyes {string.Join(",", E.Eyes.Select(e => e.Hp.ToString("0")))} mortal dmg {E.MortalEyeDmg:0} wrecks {sim.Evil5Mortals.Wrecks} sorties {E.HarassSorties} backs {E.HarassBacks}");
            Assert.True(E.MortalEyeDmg > 0, "the black army never reached the eyes");
        }

        // 2026-12-06 删去 Harassers_hit_and_run_while_the_dome_holds: 策划改了战术(「正道不再出去骚扰, 而是等阵破后和骑兵一起反冲锋」), 出阵骚扰整套撤掉, 换成下面两条。

        [Fact] public void Righteous_cultivators_stay_inside_the_dome_while_it_holds()
        {
            var sim = Start(5); var E = sim.Evil5; sim.T.God = true;
            int samples = 0, outside = 0; string worst = "";
            for (int f = 0; f < 30 * 60 && E.DomeOn; f++)
            {
                sim.Step(1 / 30f); if (f % 10 != 0) continue;
                foreach (var a in sim.Actors)
                {
                    if (a.Team != Team.Enemy || a.Dead || a.Gone || a.Realm <= 0 || Sim.IsMortalSoldier(a)) continue;
                    samples++; if (!CityPlan.InDome(a.Pos, 3f /* 罩边上挨打时会被击退出半米一米, 下一帧推回 */)) { outside++; worst = a.Name + " " + a.Pos; }
                }
            }
            _out.WriteLine($"samples {samples}, outside the dome {outside} {worst}; sorties {E.HarassSorties}");
            Assert.True(samples > 500);
            Assert.True(outside * 1000 <= samples, $"outside {outside}/{samples}: {worst}");      // 被重击击飞出罩面那一两帧不算(下一帧就推回); 走出去的会持续好多个采样
            Assert.Equal(0, E.HarassSorties);      // 大阵在时没有人出阵
        }

        [Fact] public void Sally_cultivators_go_out_with_the_cavalry_when_the_gate_breaks()
        {
            var sim = Start(3); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals;
            sim.E5Bats.Off = true;      // 2026-12-06 母舰加量(血蝠每拨 15 群 + 契坛兵马)后核心二十几秒就被啃碎、提前收场, 这条只测别的机制
            var sal = E.Defenders.Where(a => a.SiegeRole == 6).ToList(); Assert.Equal(E5.DEF_HARASS, sal.Count);
            foreach (var a in sal) a.MaxHp = a.Hp = 1e6f;      // 只看时机与去向
            Run(sim, 10f); BreakEyes(sim); Run(sim, 10f);
            Assert.True(sim.E5SallyT < 0, "sallied before the gate broke (SALLY_AT = 0)");
            Assert.All(sal, a => Assert.True(a.Pos.Z < CityPlan.InnerS + 6, "sally cultivator went out early " + a.Pos));
            var d = E.Door; sim.DamageStructure(d, d.Hp + 10, sim.Player); Run(sim, .2f);
            Assert.True(sim.E5SallyT >= 0); Assert.Equal(sim.E5SallyEndT, X.SallyEndT, 1);      // 与骑兵同时出、同时收
            Assert.All(sal, a => Assert.True(a.SiegeHarOut));
            RunFight(sim, 12f);
            int outN = sal.Count(a => a.Pos.Z > CityPlan.InnerS + 6), cav = X.M.Units.Count(u => u.Group == 19 && !u.A.Dead && u.A.Pos.Z > CityPlan.InnerS + 6);
            _out.WriteLine($"12s after the gate broke: sally cultivators outside {outN}/{sal.Count}, cavalry outside {cav}");
            Assert.True(outN >= sal.Count / 2, "sally cultivators did not go out");
            int rn = E5.ROUT_N, rm = E5.ROUT_M; E5.ROUT_N = E5.ROUT_M = 0;      // 守方修士打不死(上面设的), 攻方可能先溃散收场; 这里只看冲完回不回
            try { RunFight(sim, E5Army.CAV_SALLY_T); } finally { E5.ROUT_N = rn; E5.ROUT_M = rm; }
            Assert.All(sal, a => { Assert.Equal(4, a.SiegeRole); Assert.False(a.SiegeHarOut); });      // 冲完回门内, 配合堵门的禁军
        }

        [Fact] public void Sally_switch_can_launch_at_the_dome_falling()
        {
            int s0 = E5.SALLY_AT; E5.SALLY_AT = 1;
            try { var sim = Start(3); sim.T.God = true; Run(sim, 2f); Assert.True(sim.E5SallyT < 0); BreakEyes(sim); Run(sim, .2f); Assert.True(sim.E5SallyT >= 0); Assert.Equal(1, sim.Evil5.Phase); }
            finally { E5.SALLY_AT = s0; }
        }

        [Fact] public void Gate_guard_holds_the_gateway_and_refills_the_front()
        {
            var sim = Start(3); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals;
            Assert.Equal(100, X.Guard.Count); Assert.NotNull(X.GuardCaptain); Assert.Equal(2, X.GuardCaptain.Realm);
            Assert.Equal(10, X.M.Squads.Count(q => q.Men.Count > 0 && q.Men.All(u => u.Group >= 24)));
            Assert.Equal(5, X.M.Squads.Count(q => q.Men.Count > 0 && q.Men.All(u => u.Group == 19)));      // 五十骑 = 五个十人队
            BreakGate(sim); foreach (var a in E.Defenders.Where(a => !a.Dead).ToList()) sim.KillActor(a); E.NextReinT = 1e9f;
            foreach (var u in X.Rein) sim.KillActor(u.A);      // 只看堵门补位: 门破即到的援军百人队会在门洞里把前排一个个捅倒, 补位来不及的那一帧会误判
            Run(sim, E5Army.GUARD_DELAY - 1); Assert.False(X.GuardUp, "guard came up before the cavalry went out");
            RunFight(sim, 10f);
            Assert.True(X.GuardUp); Assert.True(X.Held); Assert.False(X.Cleared);
            int atPost = X.GateFront.Count(u => u != null && !u.A.Dead && Sim.FlatDist(u.A.Pos, u.Post) < 1.6f);
            int manned = X.GateFront.Count(u => u != null && !u.A.Dead && Sim.FlatDist(u.A.Pos, u.Post) < 5f);      // 在岗, 或补位的人已到跟前(攻方修士刚捅倒的前排, 后备正从身后两三米处补上来)
            int shields = X.GateFront.Take(9).Count(u => u != null && u.Group == 24);
            _out.WriteLine($"front at post {atPost}/{Sim.GateFrontN}, manned {manned}, shields in the wall {shields}, fills {X.GuardFills}");
            Assert.True(manned >= 18 && atPost >= 12, "guard did not form up in the gateway");      // 2026-12-06: 原为某一瞬间在岗 ≥ 18; 皇城换进武道 / 符箓修士后, 门洞里被捅倒的前排补位还在路上的那一刻会误判, 改为「位置上有活人且在岗或正在补」
            Assert.True(shields >= 7);
            int f0 = X.GuardFills; var kill = X.GateFront.Where(u => u != null && !u.A.Dead).Take(4).ToList();
            foreach (var u in kill) sim.KillActor(u.A);
            Run(sim, 1f);
            Assert.True(X.GuardFills >= f0 + 4, "dead front men not replaced");
            Assert.All(X.GateFront, u => Assert.True(u == null || !u.A.Dead || X.Guard.Count(g => !g.A.Dead && g.Group != 26 && g.Task == 9) == 0));
        }

        [Fact] public void Wall_segment_can_be_breached_and_counts_as_the_city_falling()
        {
            var sim = Start(); var E = sim.Evil5; var P = sim.Player; sim.T.God = true; var X = sim.Evil5Mortals;
            Assert.DoesNotContain(sim.Env.Structures, s => s.Indestructible);      // 皇城里没有打不坏的东西
            Assert.True(sim.Evil5Walls.Count >= 20);
            var w = sim.Evil5Walls.First(q => q.Kind == 0 && q.Side == 0 && q.S.X < 0 && q.S.X > -40);
            Assert.Equal(E5.WALL_HP, w.S.MaxHp); Assert.InRange(E5.WALL_HP / E5.GATE_HP, 4f, 6f);
            BreakEyes(sim); Assert.Equal(1, E.Phase);
            var def = E.Defenders.First(a => !a.Dead); sim.DamageStructure(w.S, 5000, def); Assert.Equal(E5.WALL_HP, w.S.Hp);      // 守军的伤害不算
            sim.DamageStructure(w.S, 5000, P); Assert.Equal(E5.WALL_HP - 5000, w.S.Hp);
            var onIt = X.M.Units.Where(u => u.Wall && !u.A.Dead && u.A.Pos.X > w.S.X - w.S.W * .5f && u.A.Pos.X < w.S.X + w.S.W * .5f).ToList();
            Assert.NotEmpty(onIt);
            sim.DamageStructure(w.S, w.S.Hp + 1, P); Run(sim, .1f);
            Assert.True(w.Breached); Assert.Equal(1, sim.Evil5Breaches); Assert.Equal(2, E.Phase);      // 破门阶段打穿一段 = 城破
            Assert.NotEqual(StructState.Destroyed, E.Door.State);
            Assert.All(onIt, u => Assert.True(u.A.Dead, "wall archer did not fall"));
            Assert.All(w.S.Boxes, b => Assert.True(b.Y1 <= .4f, "breach is not walkable"));
        }

        [Fact] public void Cultivators_enter_flying()
        {
            var sim = Start(); int n = 0;
            foreach (var a in sim.Actors)
            {
                if (a.Dead || a.Realm <= 0 || Sim.IsMortalSoldier(a) || a.Kind == "blood_bird") continue;
                if (a.Kind == E5R.LeadKind) continue;      // 驭禽队正骑在鸟上(骑队自己摆位置)
                if (a.SiegeRole == 7) { Assert.True(Sim.InHall(a.Pos), a.Name + " not in the hall"); continue; }      // 殿中守坛小队开局就站在承天殿里(策划 2026-12-06 加)
                n++; Assert.True(a.Fly, a.Name + " not flying"); Assert.True(a.Pos.Y > sim.FloorAt(a.Pos.X, a.Pos.Z) + 3f, a.Name + " too low " + a.Pos);
            }
            Assert.True(n > 90, "cultivators " + n);
            Assert.All(sim.Evil5Mortals.M.Units, u => Assert.False(u.A.Fly));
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

        /// <summary>
        /// 策划 2026-12-06「黑甲军结阵挡骑兵」: 骑兵出城反冲锋时, 门外的黑甲盾兵朝骑兵来处横成一排(间距 ShieldRowSp)、枪兵两排在盾后、都尉旗手在阵后; 不追骑兵;
        /// 骑兵冲锋结束后解阵, 按原战术往门洞压上去。
        /// </summary>
        [Fact] public void Black_army_braces_against_the_cavalry_sally_then_presses_on()
        {
            var sim = Start(3); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals;
            sim.E5Bats.Off = true;      // 2026-12-06 母舰加量(血蝠每拨 15 群 + 契坛兵马)后核心二十几秒就被啃碎、提前收场, 这条只测别的机制
            // 门破前骑兵钉成不死(同 Cavalry_counter_charges_only_after_the_gate_breaks: 攻方结丹的飞剑常在门破前就把门后的骑兵杀光); 门破时还原成原本的血量
            var cavs = X.M.Units.Where(u => u.Def && u.Group == 19).ToList(); float cavHp = cavs[0].A.MaxHp;
            foreach (var u in cavs) u.A.MaxHp = u.A.Hp = 1e6f;
            Run(sim, 20f); BreakEyes(sim);
            int rn = E5.ROUT_N, rm = E5.ROUT_M; E5.ROUT_N = E5.ROUT_M = 0;
            try
            {
                // 只看凡人对凡人: 两边攻守修士都撤掉(反冲锋的正道修士会从头顶上把阵打散, 攻城修士的飞剑会在骑兵撞上阵之前把骑兵杀光); 带队的队正留着
                foreach (var a in E.Defenders.Concat(E.Attackers).Where(a => !a.Dead).ToList()) sim.KillActor(a); E.NextReinT = 1e9f;
                RunFight(sim, 25f);      // 黑甲军退到墙头射程外待命(按战斗时钟: 杀人有顿帧)
                Assert.False(X.Braced);
                foreach (var u in cavs) u.A.MaxHp = u.A.Hp = cavHp;
                var d = E.Door; sim.DamageStructure(d, d.Hp + 10, sim.Player); RunFight(sim, .2f);
                Assert.True(X.Braced, $"black army did not brace when the cavalry sallied: phase {E.Phase} mode {sim.Mode} braceT {X.BraceT} men {X.BraceMen} t {sim.Time:0.0} sallyEnd {X.SallyEndT:0.0} xph {X.Phase} ready {sim.Ready} failed {sim.EvilFailed} {E.Fail} won {E.Won} pdead {sim.Player.Dead} cav {cavs.Count(u => !u.A.Dead)} black outside {X.M.Units.Count(u => !u.Def && !u.A.Dead && u.A.Pos.Z > 26)}");
                var C = X.BraceC; var f = X.BraceF; var rt = new Vec3(-f.Z, 0, f.X); float sp = sim.T.BODY.ShieldRowSp;
                var mouth = new Vec3(0, 0, CityPlan.MoatOut - 6f) - C; mouth.Y = 0;
                Assert.True(f.Dot(mouth.Normalized()) > .99f, "formation does not face the gateway");
                var cav = X.M.Units.Where(u => u.Def && u.Group == 19 && !u.A.Dead).ToList();
                var cc = cav.Aggregate(Vec3.Zero, (s, u) => s + u.A.Pos) / cav.Count;
                Assert.True((cc - C).Dot(f) > 20f, "cavalry are not in front of the formation");
                var line = X.Brace.Where(b => b.Kind == 0).ToList(); var spears = X.Brace.Where(b => b.Kind == 1).ToList();
                Assert.True(line.Count >= 15, "shield row " + line.Count); Assert.True(spears.Count >= 15, "spear rows " + spears.Count);
                Assert.All(line, b => Assert.Equal(GuanxingPlan.Role.Shield, b.U.S.Role));
                Assert.All(spears, b => Assert.Equal(GuanxingPlan.Role.Spear, b.U.S.Role));
                // 盾排是一条横线(间距 ShieldRowSp), 枪在盾后
                var lat = line.Select(b => (b.P - C).Dot(rt)).OrderBy(v => v).ToList();
                for (int i = 1; i < lat.Count; i++) Assert.InRange(lat[i] - lat[i - 1], sp - .01f, sp + .01f);
                Assert.All(line, b => Assert.InRange((b.P - C).Dot(f), -.01f, .01f));
                Assert.All(spears, b => Assert.InRange((b.P - C).Dot(f), -3f, -1f));
                Assert.All(X.Brace.Where(b => b.Kind >= 2), b => Assert.True((b.P - C).Dot(f) < -3.5f));
                // 不追骑兵: 冲锋期间阵线上的人基本都在岗(被马撞开一下不算)
                int samples = 0, near = 0, far = 0; float t1 = X.SallyEndT - .5f; bool formed = false;
                for (int k = 0; sim.Time < t1 && X.Braced; k++)
                {
                    sim.Step(1 / 30f); if (k % 15 != 0 || sim.Time - X.BraceT < 5f) continue;
                    foreach (var b in X.Brace) if (b.Kind <= 1 && b.U != null && !b.U.A.Dead) { samples++; float dd = Sim.FlatDist(b.U.A.Pos, b.P); if (dd < 1.6f) near++; if (dd > 6f) far++; }
                    if (!formed) { formed = true; _out.WriteLine($"5 s in: line at post {near}/{samples}"); }
                }
                _out.WriteLine($"brace {X.BraceMen} men, shield row {X.BraceN}, fills {X.BraceFills}; line samples {samples}: at post {near}, >6 m off {far}; cav charges {X.CavChargesAfter}, cav alive {X.M.Units.Count(u => u.Def && u.Group == 19 && !u.A.Dead)}, black alive {X.M.Alive(false)}");
                Assert.True(samples > 100);
                Assert.True(near >= samples * .6f, $"formation not held: {near}/{samples}");
                Assert.True(far <= samples * .05f, $"line men chased: {far}/{samples}");
                // 骑兵冲锋结束: 解阵, 按原战术压上去
                RunFight(sim, MathF.Max(0, X.SallyEndT - sim.Time) + .5f);
                Assert.False(X.Braced); Assert.True(X.BraceEndT > 0);
                Assert.DoesNotContain(X.M.Units, u => u.Task == 10);
                var press = X.M.Units.Where(u => !u.Def && !u.A.Dead && (u.Group == 0 || u.Group == 1) && !u.Wall).ToList();
                Assert.All(press, u => Assert.True(u.Post.Z < 25f, "post after the sally " + u.Post));      // 门洞(顶着人墙: 盾 z≈10、枪排到 z≈21; 人墙没了就进门内)
                float z0 = press.Average(u => u.A.Pos.Z);
                RunFight(sim, 8f);
                float z1 = press.Where(u => !u.A.Dead).Average(u => u.A.Pos.Z);
                _out.WriteLine($"after the sally: shields/spears mean z {z0:0} -> {z1:0}");
                Assert.True(z1 < z0 - 10f, "black army did not press on after the cavalry charge");
            }
            finally { E5.ROUT_N = rn; E5.ROUT_M = rm; }
        }

        // ===== 凡人溃散不判负(策划 2026-12-06: 「凡人溃散不判定失败, 只是凡人溃散。有支援前来或者一段时间后凡人会继续往回杀。」) =====
        /// <summary>把一边的凡人杀到只剩 keep 个(留下的挑地面上编组 keepGroups 里的)。</summary>
        static void CullMortals(Sim sim, bool def, int keep, params int[] keepGroups)
        {
            var X = sim.Evil5Mortals; var men = X.M.Units.Where(u => u.Def == def && !u.A.Dead).ToList();
            var stay = men.Where(u => !u.Wall && keepGroups.Contains(u.Group)).Take(keep).ToList();
            foreach (var u in men) if (!stay.Contains(u)) sim.KillActor(u.A);
        }

        [Fact] public void Black_army_rout_is_not_a_loss_and_rallies_after_a_while()
        {
            var sim = Start(3); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals; string fail = null; sim.OnEvilFailed = t => fail = t;
            BreakGate(sim); E.NextReinT = 1e9f; RunFight(sim, 3f);
            Assert.False(X.Routed[0]);
            CullMortals(sim, false, E5.ROUT_M - 1, 0, 1); RunFight(sim, .5f);
            Assert.Null(fail); Assert.Equal(GameMode.Fight, sim.Mode); Assert.False(sim.EvilFailed);
            Assert.True(X.Routed[0], "black army did not rout"); Assert.False(X.Braced);
            var men = X.M.Units.Where(u => !u.Def && !u.Wall && (u.Group == 0 || u.Group == 1)).ToList();
            Assert.All(men, u => Assert.True(u.Post.Z > 80f, "routed post " + u.Post));      // 撤回外城待命线(墙头弓手射程外)
            RunFight(sim, E5.RALLY_T - 2f); Assert.True(X.Routed[0], "rallied too early");
            RunFight(sim, 3f);
            _out.WriteLine($"routs {X.Routs[0]} rallies {X.Rallies[0]}, alive {X.M.Alive(false)}, fail {fail}");
            Assert.Null(fail); Assert.False(X.Routed[0]); Assert.Equal(1, X.Rallies[0]);
            Assert.All(men, u => Assert.True(u.Post.Z < 25f, "post after rallying " + u.Post + " task " + u.Task + " rout " + u.RoutT + " braced " + X.Braced));      // 重新集结后照原战术往门洞压
        }

        [Fact] public void Black_army_rallies_at_once_when_the_reinforcements_arrive()
        {   // 援军门破即到(策划 2026-12-06): 门前就溃散了的黑甲军, 门一破跟着援军立刻杀回去, 不用等满 RALLY_T
            var sim = Start(3); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals; string fail = null; sim.OnEvilFailed = t => fail = t;
            BreakEyes(sim); RunFight(sim, 1f);
            CullMortals(sim, false, E5.ROUT_M - 1, 0, 1); RunFight(sim, .5f);
            Assert.True(X.Routed[0]); Assert.Empty(X.Rein);
            BreakGate(sim); RunFight(sim, .3f);
            Assert.Equal(100, X.Rein.Count); Assert.False(E.Retreat);
            Assert.False(X.Routed[0], "remnants did not rally with the reinforcements"); Assert.Equal(1, X.Rallies[0]);
            Assert.Null(fail);
            // 集结后照门破战术打(骑兵正出城时就地结阵, 见 Black_army_braces_against_the_cavalry_sally_then_presses_on), 不再待在外城待命线
        }

        [Fact] public void Guard_army_rout_follows_the_same_rule()
        {
            var sim = Start(3); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals; bool won = false; sim.OnFightWon = () => won = true;
            BreakGate(sim); E.NextReinT = 1e9f; RunFight(sim, E5Army.GUARD_DELAY + 1f);
            Assert.True(X.GuardUp); Assert.False(X.Routed[1]);
            CullMortals(sim, true, E5.ROUT_M - 1, 24, 25); RunFight(sim, .5f);
            Assert.True(X.Routed[1], "guard army did not rout"); Assert.False(won); Assert.False(E.Won);
            var men = X.M.Units.Where(u => u.Def && !u.A.Dead && !u.Wall).ToList();
            Assert.All(men, u => Assert.True(u.Post.Z < -80f, "routed guard post " + u.Post));      // 退到承天殿前
            RunFight(sim, E5.RALLY_T + 1f);
            Assert.False(X.Routed[1]); Assert.Equal(1, X.Rallies[1]);
            if (!E.Retreat) Assert.All(men.Where(u => !u.A.Dead && u.Group >= 24), u => Assert.True(u.Post.Z > 0f, "guard did not go back to the gateway " + u.Post));      // 集结后重开门洞
        }

        [Fact] public void Black_army_clears_the_plaza_then_takes_the_wall()
        {
            var sim = Start(3); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals;
            sim.E5Bats.Off = true;      // 只看凡人战术: 守方修士清空后血蝠会把阵法核心啃碎提前判胜, 凡人来不及上墙(血蝠见 Evil5BatTests)
            BreakGate(sim); E.NextReinT = 1e9f; foreach (var a in E.Defenders.Where(a => !a.Dead).ToList()) sim.KillActor(a);      // 只看凡人战术: 正道修士放着不管会把凡人一扫而空(那是墨寒和攻城修士的活)
            foreach (var u in X.Guard) sim.KillActor(u.A);      // 只看人墙打穿之后的清场与上墙(堵门另有 Gate_guard_holds_the_gateway_and_refills_the_front)
            int mach0 = E.MachinesDown;
            RunFight(sim, E5Army.CLEAR_T + 60f);
            int onWall = X.M.Units.Count(u => !u.Def && u.Wall && !u.A.Dead);
            _out.WriteLine($"cleared {X.Cleared}, climbed {X.Climbed}, on wall {onWall}, wall def alive {X.M.Units.Count(u => u.Def && u.Wall && !u.A.Dead)}, machines down {E.MachinesDown - mach0}, mortal machine dmg {E.MortalMachineDmg:0}");
            Assert.True(X.Cleared); Assert.True(X.Climbed > 0, "nobody went up the wall");
            Assert.True(X.M.Units.Where(u => !u.Def && u.Wall).All(u => u.Group == 1 || u.Group == 7), "only spears and wreckers go up");
            Assert.True(E.MortalMachineDmg > 0 || X.M.Units.Count(u => u.Def && u.Wall && u.A.Dead) > 0, "wall party neither wrecked machines nor killed archers");
        }

        // ================= 进城后别在城墙上发呆(策划 2026-12-06:「我发现很多邪道攻进城池后就在城墙上站着无所事事。」) =================
        /// <summary>闲着 = 没在走(水平速度 &lt; .5)、不在马道上、2.5 秒内没出过手(劈砍 / 放箭)。</summary>
        static bool MortalIdle(Sim sim, MortalUnit u) => !u.Climbing && u.A.Hspeed < .5f && sim.Time - u.S.StrikeT > 2.5f && sim.Time - u.S.ShotT > 2.5f;

        /// <summary>
        /// 原因: 清场后上了墙的黑甲枪兵 / 破阵手(Task 7)把本侧墙头的弓手杀光、器械拆光以后, 岗位只剩「本侧墙段中间」, 又不归地面排岗(u.Wall 跳过), 就一直站在墙上到收场。
        /// 改后: 本侧墙头打完(守方墙头的人死光、器械拆光)就走回马道顶、排队顺马道下墙, 回地面按当时的战术重排岗位(门内清场 / 围殿砸 / 护核心); 打完的那半边不再派人上去。
        /// 量: 上了墙以后每秒采样墙上的黑甲兵, 闲着的比例; 本侧打完后 STAIR_T + 排队的时间内都下了墙。
        /// </summary>
        [Fact] public void Wall_party_comes_down_once_its_half_of_the_wall_is_done()
        {
            var sim = Start(3); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals;
            sim.E5Bats.Off = true;      // 同 Black_army_clears_the_plaza_then_takes_the_wall: 只看凡人战术
            BreakGate(sim); E.NextReinT = 1e9f; foreach (var a in E.Defenders.Where(a => !a.Dead).ToList()) sim.KillActor(a);
            foreach (var u in X.Guard) sim.KillActor(u.A);
            int samples = 0, idle = 0; float next = 0; var doneAt = new float[] { -1, -1 }; int stuck = 0;
            for (int i = 0; i < 30 * 240 && sim.Mode == GameMode.Fight && !(X.WallDone[0] && X.WallDone[1] && !X.M.Units.Any(u => !u.Def && u.Wall && !u.A.Dead)); i++)
            {
                sim.Step(1 / 30f);
                for (int s = 0; s < 2; s++) if (doneAt[s] < 0 && X.WallDone[s]) doneAt[s] = sim.Time;
                if (sim.Time < next || X.Climbed == 0) continue; next = sim.Time + 1f;
                foreach (var u in X.M.Units)
                {
                    if (u.Def || !u.Wall || u.A.Dead || u.A.Gone) continue;
                    samples++; if (MortalIdle(sim, u)) idle++;
                    int side = u.X0 + u.X1 < 0 ? 0 : 1;
                    if (doneAt[side] >= 0 && sim.Time - doneAt[side] > 45f) stuck++;      // 本侧打完 45 秒了还在墙上
                }
            }
            float k = idle / (float)Math.Max(1, samples);
            int left = X.M.Units.Count(u => !u.Def && u.Wall && !u.A.Dead);
            var down = X.M.Units.Where(u => !u.Def && !u.Wall && !u.A.Dead && (u.Group == 1 || u.Group == 7) && u.A.Pos.Z < CityPlan.InnerS).ToList();
            _out.WriteLine($"climbed {X.Climbed}, descended {X.Descended}, wall done W {doneAt[0]:0} E {doneAt[1]:0}, still on wall {left}, wall samples {samples}, idle {idle} ({k:P0}), stuck {stuck}, back on the ground in the city {down.Count}");
            Assert.True(X.Climbed > 0, "nobody went up the wall");
            Assert.True(X.WallDone[0] || X.WallDone[1], "neither half of the wall was finished");
            Assert.True(X.Descended > 0, "nobody came down");
            Assert.Equal(0, stuck);
            Assert.True(k < .15f, $"wall party idle {k:P0}");      // 改后这一局实测 1%; 代打 4 局采样: 改前墙上黑甲兵 59% 的采样在发呆, 改后 7%(多是马道顶排队)。阈值 15%(见设定文档第四节)
            Assert.All(down, u => Assert.True(u.Post.Y < 3f && u.Task == 0, "descended unit has no ground post: " + u.Post + " task " + u.Task));      // 回地面按战术排岗
        }

        /// <summary>
        /// 攻城修士进城后不发呆: 门破后进了城的攻城修士(SiegeRole 1)每秒采样一次, 闲着(没在走、2 秒内没放出飞剑 / 没在施法)的比例。
        /// 排查结论: 修士这边没有站墙不动的毛病(打不着人时 SiegeSteer 把人拉回门内广场 / 殿前站位), 发呆的是上了墙的黑甲凡人(上一条); 这条守住修士这边。
        /// </summary>
        [Fact] public void City_attacker_cultivators_are_not_idle()
        {
            var sim = Start(5039); var E = sim.Evil5; sim.T.God = true;
            sim.E5Bats.Off = true;      // 血蝠 / 兵马会提前啃碎核心收场
            BreakGate(sim);
            var busy = new System.Collections.Generic.Dictionary<Actor, float>(); int samples = 0, idle = 0; float next = sim.Time + 8f;
            for (int i = 0; i < 30 * 60 && sim.Mode == GameMode.Fight; i++)
            {
                sim.Step(1 / 30f);
                foreach (var w in sim.Weapons) if (w.Owner != null && w.State == WState.Fly) busy[w.Owner] = sim.Time;
                foreach (var a in E.Attackers) if (a.CastT > 0) busy[a] = sim.Time;
                if (sim.Time < next) continue; next = sim.Time + 1f;
                foreach (var a in E.Attackers)
                {
                    if (a.Dead || a.Gone || a.IsPlayer || a.SiegeRole != 1 || !(Math.Abs(a.Pos.X) < CityPlan.InnerHW + 5 && a.Pos.Z < CityPlan.InnerS + 5)) continue;
                    samples++; if (a.Hspeed < .6f && !(busy.TryGetValue(a, out var t) && sim.Time - t < 2f)) idle++;
                }
            }
            float k = idle / (float)Math.Max(1, samples);
            _out.WriteLine($"attacker cultivators in the city: samples {samples}, idle {idle} ({k:P1})");
            Assert.True(samples > 50, "too few attackers got into the city");
            Assert.True(k < .1f, $"city attackers idle {k:P1}");      // 这一局实测 0%; 代打 4 局采样改前改后都在 0%~1%(见设定文档第四节), 阈值 10%
        }

        /// <summary>守方同一条规矩: 正道撤离后, 墙头的禁军弓手 / 校尉旗手 WALL_IDLE_T 秒没出手(底下没有够得着的人)就顺马道下墙退往殿前, 不在墙上干站着。</summary>
        [Fact] public void Righteous_wall_archers_come_down_after_the_retreat_when_idle()
        {
            float hold0 = E5.HOLD_T; E5.HOLD_T = 30f;
            try
            {
                var sim = Start(); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals; sim.E5Bats.Off = true;
                BreakGate(sim); E.NextReinT = 1e9f;
                RunFight(sim, E5.HOLD_T + 1f); Assert.True(E.Retreat);
                var idleFor = new System.Collections.Generic.Dictionary<MortalUnit, float>(); float worst = 0; int wall0 = X.M.Units.Count(u => u.Def && u.Wall && !u.A.Dead && (u.Group == 10 || u.Group == 13));
                for (int i = 0; i < 30 * 40; i++)
                {
                    sim.Step(1 / 30f);
                    foreach (var u in X.M.Units)
                    {
                        if (!u.Def || !u.Wall || u.A.Dead || u.Group != 10 || u.RoutT > 0 || (u.X0 > -44.5f && u.X1 < 44.5f)) { idleFor.Remove(u); continue; }
                        if (MortalIdle(sim, u)) { idleFor.TryGetValue(u, out var t); idleFor[u] = t + 1 / 30f; worst = Math.Max(worst, idleFor[u]); } else idleFor[u] = 0;
                    }
                }
                int wall1 = X.M.Units.Count(u => u.Def && u.Wall && !u.A.Dead && (u.Group == 10 || u.Group == 13));
                _out.WriteLine($"retreat: wall archers / flags {wall0} -> {wall1}, descended {X.M.Units.Count(u => u.Def && !u.Wall && !u.A.Dead && (u.Group == 10 || u.Group == 13))}, longest idle stand on the wall {worst:0.0}s");
                Assert.True(worst < E5Army.WALL_IDLE_T + 1.5f + 20f * E5Army.STAIR_GAP, $"an archer stood idle on the wall {worst:0.0}s");      // 没仗可打 4 秒就走; 加上走到马道顶、排队(一人 .7 秒)的时间
            }
            finally { E5.HOLD_T = hold0; }
        }

        [Fact] public void Reinforcements_arrive_on_time_and_the_righteous_fall_back()
        {
            float hold0 = E5.HOLD_T; E5.HOLD_T = 30f;      // 门破后守 30 秒就撤(默认 60 秒时守方修士多半已战死, 看不出"撤")
            try {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true; var X = sim.Evil5Mortals;
            sim.E5Bats.Off = true;      // 只看援军与撤离: 回防拦血蝠会把修士调去殿前、核心被啃碎会提前收场, 两样都会搅乱「往殿退」的量法(回防见 Evil5BatTests)
            BreakGate(sim); E.NextReinT = 1e9f;
            Assert.Equal(100, X.Rein.Count);      // 援军门破即出发(策划 2026-12-06「援军早到, 破门就有援军顶上」), 不再等 HOLD_T
            RunFight(sim, E5.HOLD_T - 1); Assert.False(E.Retreat);
            RunFight(sim, 1.6f); Assert.True(E.Retreat, $"hold {E.HoldT:0.0} phase {E.Phase} mode {sim.Mode}");
            Assert.Equal(100, X.Rein.Count); Assert.All(X.Rein, u => { Assert.False(u.Def); Assert.Equal(Team.Player, u.A.Team); Assert.Equal(0, u.A.Realm); });
            // 编制: 援军也是十个十人队(筑基队正) + 一名结丹百夫长
            var sq = X.M.Squads.Where(q => q.Men.Count > 0 && q.Men.Any(u => !u.Def && u.Group >= 20) && q.Men.Count(u => !u.Def && u.Group >= 20) * 2 > q.Men.Count).ToList();      // 以援军为主的队(24 起是守门禁军; 黑甲军残队可能并进来)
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
            var sim = Start(); var E = sim.Evil5; sim.T.God = true; sim.E5Bats.Off = true;      // 2026-12-06 母舰加量(血蝠每拨 15 群 + 契坛兵马)后核心二十几秒就被啃碎、提前收场, 这条只测别的机制
            BreakGate(sim); KillDefenders(sim);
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
            sim.E5Bats.Off = true;      // 2026-12-06 凡人兵器(盾各关挡飞剑)后种子 17 的血蝠在约 89 秒啃碎核心、提前收场(原约 100 秒), 门破后的近身混战只剩十几秒, 只采到 5 个样本(原 58)。这条只看凡人发不发呆, 同 Hall_is_reachable_on_foot_and_by_air 关掉血蝠
            int cases = 0, idle = 0;
            for (int f = 0; f < 30 * 150; f++)
            {
                if (f == 30 * 60 && E.Phase == 0) BreakEyes(sim);
                if (f == 30 * 75 && E.Phase == 1) { var d = E.Door; sim.DamageStructure(d, d.Hp + 10, sim.Player); }
                sim.Step(1 / 30f);
                if (sim.Mode != GameMode.Fight) break;      // 2026-12-06: 这一关打完(攻城军溃散 / 胜)后场上凡人都停下, 不再算「挨着敌人发呆」。合并皇城第二轮后种子 17 在约 100 秒溃散, 之后冻住的 229 个样本全被算成发呆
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
