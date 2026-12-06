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
            foreach (var b in new[] { "eye_down", "dome_down", "machine_down", "gate_down", "rein", "boss_down", "tujiu_down", "commander_down", "time_low", "yuanying_return", "rout", "win" })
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
            Assert.Equal(E5.DEF_JD + E5.DEF_ZJ + E5.SQUAD_N, E.Defenders.Count); Assert.True(E.Defenders.Count >= 30, "defenders " + E.Defenders.Count);      // + 殿中守坛小队(策划 2026-12-06 加)
            Assert.Equal(E5.SQUAD_N, E.CoreGuard.Count); Assert.All(E.CoreGuard, g => Assert.Equal(7, g.SiegeRole));
            Assert.All(E.Attackers, a => { Assert.Equal(Team.Player, a.Team); Assert.True(a.Evil); Assert.Equal(1, a.SiegeRole); });
            Assert.All(E.Defenders, a => { Assert.Equal(Team.Enemy, a.Team); Assert.Contains(a.SiegeRole, new[] { 2, 4, 6, 7 }); });      // 守眼 / 预备队 / 出阵骚扰 / 殿中守坛
            Assert.Equal(E5.DEF_HARASS, E.Defenders.Count(a => a.SiegeRole == 6));
            Assert.Equal(16, E.Hall.Count); Assert.False(E.HallDown); Assert.NotNull(E.HallShell); Assert.Equal("承天殿", E.HallShell.Name);
            Assert.All(E.Attackers.Concat(E.Defenders), a => Assert.InRange(a.Realm, 1, 2));      // 只有结丹/筑基, 元婴在远空
            Assert.True(sim.Actors.Count >= 85, "actors " + sim.Actors.Count);
            Assert.Equal(3, E.EyesAlive); Assert.All(E.Eyes, e => Assert.Equal(E5.EYE_HP, e.MaxHp));
            Assert.NotNull(E.Door); Assert.Equal(E5.GATE_HP, E.Door.MaxHp);
            Assert.Equal(CityPlan.Machines.Length, E.Machines.Count); Assert.Contains(E.Machines, m => m.Kind == 0); Assert.Contains(E.Machines, m => m.Kind == 1); Assert.Contains(E.Machines, m => m.Kind == 2);
            Assert.All(E.Machines, m => Assert.True(m.Muzzle.Y >= CityPlan.WallH, "machines sit on the wall"));
            Assert.True(E.DomeOn); Assert.Equal(0, E.Phase); Assert.True(sim.EndT >= 99f, "result is held until the breach is held");
            Assert.NotNull(E.Commander); Assert.NotNull(E.Tujiu); Assert.Null(E.Boss);
            Assert.False(CityPlan.InDome(P.Pos)); foreach (var e in CityPlan.Eyes) { Assert.True(CityPlan.InDome(e, 1f)); Assert.False(CityPlan.InDome(e, -1f)); }      // 阵法薄弱处在罩面上(策划 2026-12-05: 罩子扩到原阵眼柱子处)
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
            Assert.InRange(E.HoldT, 0, .5f); Assert.False(E.Retreat);      // 门破后的计时刚开始(守够 HOLD_T 秒正道才撤; 援军门破即出发)
        }

        // 原 Holding_the_breach_wins / Outnumbered_breach_does_not_progress 删去: 胜利条件按策划定的双方战术改为"拆掉承天殿",
        // 不再有"守破口光圈"。对应的新测试见 Evil5TacticsTests(Destroying_the_hall_wins / Reinforcements_arrive_on_time_and_the_righteous_fall_back)。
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
            BreakGate(sim);      // 门破之后才看总时限(之前先撞上"超时未破阵 / 未破门")
            sim.FightT = E5.TIME_LIMIT + .1f; Run(sim, .2f);
            Assert.NotNull(fail); Assert.Equal("time", E.Fail);
        }

        /// <summary>正道拖时间成功: 超时未破阵 / 超时未破门即败。</summary>
        [Fact] public void Stalled_dome_or_gate_loses_on_time()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true; string fail = null; sim.OnEvilFailed = t => fail = t;
            sim.FightT = E5.DOME_LIMIT - 1; Run(sim, .2f); Assert.Null(fail);
            sim.FightT = E5.DOME_LIMIT + .1f; Run(sim, .2f);
            Assert.NotNull(fail); Assert.Equal("time_dome", E.Fail);
            sim = Start(); E = sim.Evil5; sim.T.God = true; fail = null; sim.OnEvilFailed = t => fail = t;
            BreakEyes(sim); sim.FightT = E5.DOME_LIMIT + 5; Run(sim, .2f); Assert.Null(fail);      // 大阵已破: 不再看破阵时限
            sim.FightT = E5.GATE_LIMIT + .1f; Run(sim, .2f);
            Assert.NotNull(fail); Assert.Equal("time_gate", E.Fail);
        }

        /// <summary>
        /// 站桩胜率: 墨寒站着不动, 攻城军(连同母舰的血蝠、兵马)自己赢的局要少于一成。
        /// 2026-12-06 策划放宽(原「站着不动必输」):「主角什么都不干胜率在百分之十以下就可以了」。20 个种子并行各跑一局(种子 23 + 5000 起每隔 13), 最多赢 1 局;
        /// 不为做到 0% 去调数值。每局按战斗时钟跑到时限之后(顿帧 / 慢动作时 FightT 比步数慢)。
        /// </summary>
        [Fact] public void Idle_hero_loses()
        {
            const int N = 20; var won = new bool[N]; var how = new string[N];
            System.Threading.Tasks.Parallel.For(0, N, k =>
            {
                int seed = k == 0 ? 23 : 5000 + 13 * (k - 1);
                var sim = Start(seed); var E = sim.Evil5; bool w = false; string fail = null;
                sim.OnFightWon = () => w = true; sim.OnEvilFailed = t => fail = t;
                for (int i = 0; i < 30 * (int)(E5.TIME_LIMIT + 120) && sim.FightT < E5.TIME_LIMIT + 5 && !w && fail == null && !sim.Player.Dead; i++) sim.Step(1 / 30f);
                won[k] = w; how[k] = $"seed {seed}: {(w ? "WIN" : fail ?? (sim.Player.Dead ? "dead" : "none"))} t={sim.FightT:0} phase {E.Phase} core {sim.CoreIntegrity:0.00}";
                Assert.True(w || fail != null || sim.Player.Dead, "idle hero neither won, died nor failed: " + how[k]);
            });
            int wins = won.Count(x => x);
            Assert.True(wins * 10 < N, $"idle hero won {wins}/{N}: " + string.Join("; ", how));
        }

        [Fact] public void Restart_rebuilds_the_city()
        {
            var sim = Start(); BreakGate(sim); Assert.Equal(2, sim.Evil5.Phase);
            sim.StartFight(Sim.Evil5Kind); sim.Ready = 0;
            var E = sim.Evil5; Assert.Equal(0, E.Phase); Assert.True(E.DomeOn); Assert.Equal(3, E.EyesAlive); Assert.Equal(StructState.Intact, E.Door.State);
            Assert.Equal(E5.ATK_JD + E5.ATK_ZJ + 2, E.Attackers.Count);
            Assert.Equal(E5.ATK_JD + E5.ATK_ZJ + 2 + 1, sim.Actors.Count(a => a.Team == Team.Player && a.Realm > 0 && a.Kind != "blood_bird" && a.Kind != "e5_rider_lead" && !sim.Evil5Mortals.Leaders.Contains(a)));      // 只数修士(凡人兵 / 妖禽另算)
            Assert.Empty(E.ShockWarn); Assert.Empty(E.Fogs);
        }

        // ================= 远空斗法与余波(Sim.Evil5.Sky.cs) =================
        static E5Shock Shock(Sim sim, int kind, Vec3 at)
        {
            var s = new E5Shock { Kind = kind, Src = kind == 0 ? 0 : kind == 1 ? 2 : 4, Pos = new Vec3(at.X, sim.Env.TerrainH(at.X, at.Z), at.Z), Dir = new Vec3(1, 0, 0), WarnT = E5Sky.WARN, WarnMax = E5Sky.WARN };
            s.R = kind == 0 ? E5Sky.FOG_R : kind == 1 ? E5Sky.FIST_R : E5Sky.BOLT_W * .5f; s.Len = kind == 2 ? E5Sky.BOLT_LEN : 0;
            return s;
        }

        [Fact] public void Five_yuanying_three_attack_two_defend_and_stay_far_away()
        {
            Assert.Equal(5, E5Sky.Five.Length); Assert.Equal(3, E5Sky.Five.Count(y => y.Atk)); Assert.Equal(2, E5Sky.Five.Count(y => !y.Atk));
            Assert.Equal(new[] { "wudu", "mingyue", "xiuluo" }, E5Sky.Five.Where(y => y.Atk).Select(y => y.Sect));
            Assert.Contains(E5Sky.Five, y => !y.Atk && y.Sect == "tianyan");
            var sim = Start(); var E = sim.Evil5;
            Assert.DoesNotContain(sim.Actors, a => a.Realm >= 3);      // 元婴不下场
            for (int i = 0; i < 5; i++) for (float t = 0; t < 60; t += 7.3f)
                {
                    var p = sim.Evil5SkyPos(i, t);
                    Assert.True(p.Y > 150 && p.Z < CityPlan.MinZ - 200, "far sky " + p);      // 远在可达范围之外
                }
            // 阵眼碎 → 交锋线向守方(东)推
            float x0 = sim.Evil5SkyPos(0, 0).X; BreakEyes(sim); RunFight(sim, 8f); Assert.True(E.SkyTilt > .9f, "tilt " + E.SkyTilt);
            Assert.True(sim.Evil5SkyPos(0, 0).X > x0 + 40, "attackers pushed east");
        }

        /// <summary>元婴掠空(策划 2026-12-06): 时不时一攻一守从头顶高空掠过(远高于可达高度、过音速), 起飞即排一道余波在过顶那一刻落地, 过顶时音爆。</summary>
        [Fact] public void Yuanying_fly_over_high_with_a_sonic_boom_and_an_aftershock()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true; E.NextShockT = 1e9f;      // 关掉普通余波, 只看掠空
            RunFight(sim, E5Sky.FLY_FIRST - 1); Assert.Equal(-1, E.FlyA); Assert.Equal(0, E.FlyCount);
            RunFight(sim, 1.2f);
            Assert.Equal(1, E.FlyCount); Assert.InRange(E.FlyA, 0, 2); Assert.InRange(E.FlyD, 3, 4);
            Assert.Single(E.ShockWarn); var s = E.ShockWarn[0]; Assert.Contains(s.Src, new[] { E.FlyA, E.FlyD });
            Assert.True((E.FlyP1 - E.FlyP0).Length / E5Sky.FLY_DUR > 340f, "faster than sound");
            Assert.True(sim.Evil5FlyPos(0, out var p0)); Assert.True(sim.Evil5FlyPos(1, out var p1));
            Assert.True(p0.Y > 120 && p1.Y > 120, "high overhead " + p0 + " " + p1);
            float boom0 = E.BoomT; RunFight(sim, E5Sky.FLY_DUR * .5f + .2f);
            Assert.True(E.BoomT > boom0, "sonic boom at the overhead pass"); Assert.Empty(E.ShockWarn);      // 余波同时落地
            Assert.InRange(Sim.FlatDist(E.BoomPos, sim.Player.Pos), 0, E5Sky.FLY_OFF + 30f);      // 就在墨寒头顶附近
            RunFight(sim, E5Sky.FLY_DUR); Assert.Equal(-1, E.FlyA); Assert.False(sim.Evil5FlyPos(0, out _));
            Assert.InRange(E.NextFlyT, E5Sky.FLY_FIRST + E5Sky.FLY_GAP_LO, E5Sky.FLY_FIRST + .3f + E5Sky.FLY_GAP_HI);      // 隔一阵又一趟(只看排期: 站桩久了攻城军会溃散收场, 那之后不再起飞)
            Assert.Equal(GameMode.Fight, sim.Mode); E.NextFlyT = sim.FightT; RunFight(sim, .5f); Assert.Equal(2, E.FlyCount);
        }

        [Fact] public void Aftershock_warns_first_then_lands_and_hurts_but_does_not_one_shot()
        {
            var sim = Start(); var E = sim.Evil5; var P = sim.Player;
            foreach (var a in sim.Actors.Where(x => x.Team == Team.Enemy).ToList()) sim.KillActor(a);
            E.NextShockT = 1e9f; E.NextReinT = 1e9f; foreach (var m in E.Machines) m.Cd = 1e9f;
            Put(sim, P, 0, 150); P.Qi = 0; float hp0 = P.Hp;
            var s = Shock(sim, 1, P.Pos); E.ShockWarn.Add(s);
            RunFight(sim, E5Sky.WARN * .6f);
            Assert.Single(E.ShockWarn); Assert.Equal(hp0, P.Hp);      // 预警期间不伤人
            Put(sim, P, 0, 150); P.Qi = 0; RunFight(sim, E5Sky.WARN * .5f);
            Assert.Empty(E.ShockWarn); Assert.True(E.LastShockT > 0);
            float lost = hp0 - P.Hp;
            Assert.True(lost >= 45f, "hurts at least like a heavy blow: " + lost);
            // 墨寒修听雨诀(气血减半, 112): 按「气血 + 护体真气」计不超过四成; 护体真气打空时一下约掉六成多气血, 也不会被秒
            Assert.True(lost <= (P.MaxHp + P.MaxQi) * .4f, "no more than 40% of hp+qi: " + lost + "/" + P.MaxHp + "+" + P.MaxQi);
            Assert.False(P.Dead);
        }

        [Fact] public void Aftershock_hits_both_sides_drops_mortals_and_damages_the_gate()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true;
            BreakEyes(sim);
            var at = new Vec3(0, 0, CityPlan.InnerS + 3);
            var atk = E.Attackers.First(); var def = E.Defenders.First(a => !a.Dead);
            Put(sim, atk, at.X + 2, at.Z + 2); Put(sim, def, at.X - 2, at.Z + 2); atk.Qi = def.Qi = 0;
            var mortal = sim.CreateActor(new ActorSpec { Kind = "test_mortal", Name = "凡人", Team = Team.Enemy, Realm = 0, X = at.X, Y = 0, Z = at.Z + 4, Ai = new AiState() });
            Put(sim, mortal, at.X, at.Z + 4);
            float ha = atk.Hp, hd = def.Hp, door = E.Door.Hp;
            sim.ResolveShock(Shock(sim, 1, at));
            Assert.True(atk.Hp < ha && def.Hp < hd, "both sides hurt");
            Assert.True(atk.Kb.LengthSq > 1 && def.Kb.LengthSq > 1, "knocked away");
            Assert.True(mortal.Dead, "mortal drops");
            Assert.True(E.Door.Hp < door, "gate takes a hit");
            // 雷光: 一道直线, 线外不伤
            var far = E.Attackers.Skip(1).First(); Put(sim, far, at.X, at.Z + 30); float hf = far.Hp; float hb = def.Hp;
            sim.ResolveShock(Shock(sim, 2, def.Pos));
            Assert.Equal(hf, far.Hp); Assert.True(def.Hp < hb || def.Dead);
            // 血雾: 留一团雾持续掉血
            sim.ResolveShock(Shock(sim, 0, new Vec3(0, 0, 150)));
            Assert.Single(E.Fogs);
        }

        [Fact] public void Aftershock_points_stay_on_the_field_and_repeat_with_the_seed()
        {
            string Seq(int seed)
            {
                var sim = Start(seed); var E = sim.Evil5; var sb = new System.Text.StringBuilder();
                for (int i = 0; i < 30; i++)
                {
                    var s = sim.PickShock();
                    Assert.InRange(s.Pos.X, -E5Sky.AREA_X, E5Sky.AREA_X); Assert.InRange(s.Pos.Z, E5Sky.AREA_Z0, E5Sky.AREA_Z1);
                    Assert.True(CityPlan.Walkable(s.Pos.X, s.Pos.Z));
                    sb.Append(s.Kind).Append(':').Append(s.Pos.X.ToString("0.0")).Append(',').Append(s.Pos.Z.ToString("0.0")).Append(';');
                }
                return sb.ToString();
            }
            var a = Seq(31); Assert.Equal(a, Seq(31)); Assert.NotEqual(a, Seq(32));
            Assert.Contains("0:", a); Assert.Contains("1:", a); Assert.Contains("2:", a);
        }

        [Fact] public void Aftershocks_come_every_twenty_to_thirty_five_seconds()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true;
            RunFight(sim, E5Sky.FIRST - 1); Assert.Equal(0, E.ShockCount);
            RunFight(sim, 2f); Assert.Equal(1, E.ShockCount); float gap = E.NextShockT - sim.FightT;
            Assert.InRange(gap, E5Sky.GAP_LO - E5Sky.GAP_LATE - 2.1f, E5Sky.GAP_HI);
            RunFight(sim, 3f); Assert.Empty(E.ShockWarn);
        }

        [Fact] public void Ai_runs_out_of_the_warning_circle()
        {
            var sim = Start(); var E = sim.Evil5; sim.T.God = true;
            E.NextShockT = 1e9f;
            var d = E.Defenders.First(a => a.SiegeRole == 4); Put(sim, d, 0, -12);
            var c = new Vec3(d.Pos.X + .5f, 0, d.Pos.Z); var s = Shock(sim, 1, c); E.ShockWarn.Add(s);
            for (int i = 0; i < (int)(E5Sky.WARN * 30) - 2; i++) sim.Step(1 / 30f);
            Assert.False(s.Covers(d.Pos, 0), "defender still inside at " + d.Pos);
        }
    }
}
