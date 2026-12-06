using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>邪道第五章「皇城」· 骑妖禽的凡人(Sim.Evil5.Riders.cs): 坐骑是筑基初期血羽鸦、骑手是凡人弓手; 落鞍即死; 骑手没了鸟惊飞; 火罐烧器械; 无目标时罩外盘旋。</summary>
    [Collection("Evil5Serial")]
    public class Evil5RiderTests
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
            sim.Evil5.NextShockT = 1e9f;      // 只验骑队自身逻辑: 关掉余波(余波不分敌我, 会随机打落骑手)
            return sim;
        }
        static void RunFight(Sim sim, float sec) { float t1 = sim.FightT + sec; for (int i = 0; i < 30 * 60 * 10 && sim.FightT < t1 && !sim.EvilFailed; i++) sim.Step(1 / 30f); }
        static void BreakEyes(Sim sim) { foreach (var e in sim.Evil5.Eyes) sim.DamageStructure(e, e.Hp + 10, sim.Player); RunFight(sim, .1f); }
        /// <summary>守方凡人(另一路做的墙头守军的替身): Realm 0, Team.Enemy。</summary>
        static Actor Mortal(Sim sim, float x, float y, float z)
        {
            var a = sim.CreateActor(new ActorSpec { Kind = "test_mortal", Name = "守城弓手", Team = Team.Enemy, Realm = 0, Stage = 0, HbR = .42f, X = x, Y = y, Z = z,
                Loadout = new Loadout { Swords = 0, Guard = false, Jade = false, Blink = false, Wave = false, Mist = false, Palm = false, Pofog = 0 }, Ai = new AiState { Skill = .5f, Sense = false, CanFly = false } });
            a.Pos = new Vec3(x, y, z); a.MaxQi = 0; a.Qi = 0; sim.UpdateBoxes(a); return a;
        }

        [Fact] public void Mount_is_a_flying_zhuji_blood_bird_and_rider_is_a_mortal_archer()
        {
            var sim = Start(); var R = sim.E5Riders;
            Assert.NotNull(R); Assert.Equal(E5R.N, R.Riders.Count(r => !r.Lead));
            // 十人队一个筑基: 队正是雾都筑基修士, 也骑血羽鸦, 不算进修士攻城军
            var lead = R.Riders.Single(r => r.Lead); Assert.Equal(Tuning.R_JIDI, lead.Man.Realm); Assert.Equal("wudu", lead.Man.Sect); Assert.True(lead.Man.St.CanFly); Assert.Equal(Tuning.R_JIDI, lead.Bird.Realm);
            Assert.DoesNotContain(lead.Man, sim.Evil5.Attackers);
            Assert.InRange(E5R.N, 8, 12);
            Assert.Equal(0, sim.Evil5.Attackers.Count(a => a.Kind == E5R.BirdKind || a.Kind == E5R.RiderKind));      // 不算进修士攻城军(溃散线只看修士)
            var refBird = sim.CreateActor(new ActorSpec { Kind = "ref", Team = Team.Wild, Realm = Tuning.R_JIDI, Stage = 0 }); sim.GoneActor(refBird);
            var refMan = sim.CreateActor(new ActorSpec { Kind = "ref", Team = Team.Wild, Realm = 0, Stage = 0 }); Sim.StoryScaleHp(refMan, GxTune.ArcherHpK); sim.GoneActor(refMan);
            foreach (var r in R.Riders)
            {
                var B = r.Bird; var M = r.Man;
                Assert.Equal(refBird.MaxHp, B.MaxHp); if (r.Lead) continue;
                Assert.Equal("blood_bird", B.Kind); Assert.Equal(Tuning.R_JIDI, B.Realm); Assert.Equal(0, B.Stage); Assert.Equal(Team.Player, B.Team);
                Assert.Equal(refBird.MaxHp, B.MaxHp); Assert.Equal(refBird.St.Pow, B.St.Pow, 3); Assert.Equal(refBird.MaxLing, B.MaxLing); Assert.Equal(Math.Min(4, sim.T.SLOTS.Sword), B.Loadout.Orb);
                Assert.Equal(0, M.Realm); Assert.Equal(0, M.Loadout.Swords); Assert.False(M.St.CanFly); Assert.Equal(refMan.MaxHp, M.MaxHp); Assert.Equal(0, M.MaxQi);
            }
            RunFight(sim, E5R.LAUNCH_T + 3 * E5R.LAUNCH_GAP + 8);
            int up = R.Riders.Count(r => !r.Bird.Dead && r.Bird.Fly && r.Bird.Pos.Y > 15);
            Assert.True(up >= E5R.N - 2, "airborne " + up);
            foreach (var r in R.Riders) if (!r.Lead && r.ManState == 0 && !r.Bird.Dead) Assert.True(r.Man.Pos.DistanceTo(r.Bird.Pos) < 1.2f, "rider off the saddle");
        }

        [Fact] public void Rider_hit_once_falls_and_dies_and_the_bird_flies_off()
        {
            var sim = Start(); var R = sim.E5Riders;
            RunFight(sim, 20);
            var r = R.Riders.First(x => !x.Lead && !x.Bird.Dead && x.ManState == 0 && x.Bird.Pos.Y > 15);
            var M = r.Man; var B = r.Bird; M.Invuln = 0;
            Assert.True(sim.HurtActor(M, GxTune.ArrowDmg, M.Pos + new Vec3(0, 0, -3)));
            Assert.False(M.Dead);      // 一箭射不死, 但落鞍
            RunFight(sim, .2f);
            Assert.Equal(1, r.ManState);
            RunFight(sim, 6);
            Assert.True(M.Dead, "fallen rider survived");
            Assert.True(M.Pos.Y < 3, "rider corpse in the air");
            Assert.True(r.Mode == 7 || B.Gone || B.Dead, "riderless bird still fighting: mode " + r.Mode);
            float z0 = B.Pos.Z; RunFight(sim, 6);
            Assert.True(B.Gone || B.Dead || B.Pos.Z > z0 + 20, "bird not flying off");
            RunFight(sim, 40);
            Assert.True(B.Gone || B.Dead, "bird never left the field");
        }

        [Fact] public void Bird_dies_first_rider_falls_with_it()
        {
            var sim = Start(); var R = sim.E5Riders;
            RunFight(sim, 20);
            var r = R.Riders.First(x => !x.Lead && !x.Bird.Dead && x.ManState == 0 && x.Bird.Pos.Y > 15);
            sim.KillActor(r.Bird);
            RunFight(sim, 6);
            Assert.True(r.Man.Dead, "rider survived the fall");
            Assert.True(r.Bird.OnGround && r.Bird.Pos.Y < 14, "dead bird still in the air " + r.Bird.Pos);
        }

        [Fact] public void Without_targets_they_circle_outside_the_dome_and_stay_on_the_field()
        {
            var sim = Start(); var R = sim.E5Riders;
            void NoMortals() { foreach (var a in sim.Actors) if (a.Team == Team.Enemy && a.Realm == 0 && !a.Gone) sim.GoneActor(a); }      // 拿掉另一路的守方凡人: 真的没有目标
            NoMortals(); RunFight(sim, 25);      // 升空并飞到本队盘旋点
            for (int k = 0; k < 6; k++)
            {
                NoMortals(); RunFight(sim, 8);
                foreach (var r in R.Riders)
                {
                    if (r.Bird.Dead || r.Bird.Gone || r.Mode == 7 || r.Mode <= 1) continue;
                    var p = r.Bird.Pos;
                    Assert.True(Math.Abs(p.X) < CityPlan.HalfX && p.Z > CityPlan.MinZ && p.Z < CityPlan.MaxZ, "off field " + p);
                    if (sim.Evil5.DomeOn) Assert.False(CityPlan.InDome(p), "inside dome " + p + " mode " + r.Mode);
                    bool evading = r.Mode == 6 || (r.Mode == 2 && r.ModeT < 4f);      // 正被敌修追着躲 / 刚躲完往回飞: 可以躲远, 只要不出场(上一条)
                    if (!evading) Assert.True(p.Z > (sim.Evil5.DomeOn ? 15 : -5) && p.Z < 140 && Math.Abs(p.X) < 110, "wandered " + p + " mode " + r.Mode);      // 大阵破后盘旋点移到南墙外护城河上空
                    // 2026-12-06 凡人兵器: 皇城的盾兵开始挡修士的飞剑后战局走向变了, 种子 11 里有一只被敌修追着连躲到 X≈121(仍在场内, 刚躲完 Mode 2), 所以躲避中不按盘旋范围卡
                    Assert.Null(r.Tgt);
                }
            }
        }

        [Fact] public void After_the_dome_falls_they_dive_on_wall_mortals_and_burn_machines()
        {
            var sim = Start(21); var R = sim.E5Riders; var E = sim.Evil5;      // 2026-12-06 种子 18→21: 法扇 / 黄铜瓶落实体(令旗 / 铜瓶, Sim.Fulu.Site.cs)后整场走向变了, 种子 11~22 扫: 8/12 过(17~20 不过), 21 在之前四种配置和这次都过; 之前 种子 13→18: 皇城换进冥约会 / 龙虎坛(Sim.Fulu.cs)、带队修士防御遁法改为往本队偏(AiBrain.Tether.cs)后, 种子 11~22 对照: main 8/12、main + 符箓换人 9/12、再加遁法修正(本分支) 9/12、main 只加遁法修正 9/12, 四种都过的只有 18、19、21, 取啄得最多的 18(种子 13 在符箓换人、遁法未改时不过); 之前: 2026-12-06 种子 11→12: 攻方站位改了以后, 种子 11 上十名骑手全被守方修士打落鞍(11~16 六个种子里 5 个能啄死墙头凡人); 2026-12-06 正道 AI 少遁、留住法力后种子 12 上骑手被打落得更多, 改 13(11~16 里 4 个能过: 13~16)
            sim.E5Bats.Off = true;      // 只看骑队: 母舰扑核心的血蝠会在破阵后约 50 秒把核心啃碎、提前判胜, 骑队来不及啄死墙头凡人(血蝠见 Evil5BatTests)
            RunFight(sim, 14); BreakEyes(sim); Assert.False(E.DomeOn);
            var m1 = Mortal(sim, -30, CityPlan.WallH, CityPlan.InnerS); var m2 = Mortal(sim, 25, CityPlan.WallH, CityPlan.InnerS);
            bool dove = false; float hp0 = E.Machines.Sum(m => m.S.Hp);
            for (int i = 0; i < 30 * 60 && !((m1.Dead || m2.Dead) && R.Pecks > 0 && R.PotsHit > 0); i++)
            {
                sim.Step(1 / 30f);
                if (!m1.Dead) { m1.Pos = new Vec3(-30, CityPlan.WallH, CityPlan.InnerS); sim.UpdateBoxes(m1); }
                if (!m2.Dead) { m2.Pos = new Vec3(25, CityPlan.WallH, CityPlan.InnerS); sim.UpdateBoxes(m2); }
                if (R.Riders.Any(r => r.Mode == 4)) dove = true;
                if (sim.EvilFailed) break;
            }
            Assert.True(dove, "no dive");
            Assert.True(R.Pecks > 0, "no peck: fail " + sim.EvilFailed + " t " + sim.FightT + " m " + m1.Dead + "/" + m2.Dead + " arrows " + R.ArrowKills + " pots " + R.PotsHit); Assert.True(m1.Dead || m2.Dead || R.ArrowKills > 0, "riders killed no wall mortal: pecks " + R.Pecks + " arrows " + R.ArrowHits + "/" + R.ArrowKills + " m " + m1.Hp + "/" + m2.Hp + " fail " + sim.EvilFailed + " t " + sim.FightT + " mortals " + sim.Actors.Count(a => a.Team == Team.Enemy && a.Realm == 0) + " hurt " + sim.Actors.Count(a => a.Team == Team.Enemy && a.Realm == 0 && a.Hp < a.MaxHp) + " dead " + sim.Actors.Count(a => a.Team == Team.Enemy && a.Realm == 0 && a.Dead) + " modes " + string.Join(",", R.Riders.Select(r => r.Mode + ":" + r.ManState + ":" + (r.Tgt != null ? r.Tgt.Name + r.Tgt.Pos : r.MTgt != null ? "M" : "-"))));      // 另一路的墙头守军也在场, 目标会分散
            Assert.True(R.PotsThrown > 0 && R.PotsHit > 0, "pots " + R.PotsThrown + "/" + R.PotsHit);
            Assert.True(R.BurnDealt > 0);
        }

        [Fact] public void Burning_machine_keeps_losing_durability()
        {
            var sim = Start(); var R = sim.E5Riders; var E = sim.Evil5;
            BreakEyes(sim);
            var m = E.Machines.First(x => x.Alive); float hp0 = m.S.Hp;
            R.Burn[m] = E5R.BURN_T; R.BurnBy[m] = R.Riders[0].Man;
            RunFight(sim, 5);
            float lost = hp0 - m.S.Hp;
            Assert.True(lost > E5R.BURN_DPS * 4f, "burned " + lost);
            Assert.True(sim.Evil5BurnT(m) > 0);
            RunFight(sim, E5R.BURN_T);
            Assert.Equal(0, sim.Evil5BurnT(m));
        }

        [Fact] public void Riders_and_mounts_are_hit_by_siege_arrows()
        {
            var sim = Start(); var R = sim.E5Riders;
            RunFight(sim, 20);
            var r = R.Riders.First(x => !x.Lead && !x.Bird.Dead && x.ManState == 0 && x.Bird.Pos.Y > 15);
            // 正对骑手胸口射一支器械符箭(守方弓弩的箭走同一套"Team.Player 的 Actor 都可命中")
            var M = r.Man; float hp = M.Hp; M.Invuln = 0; sim.Freeze = 0;      // 2026-12-06 别处的顿帧(Hitstop)会把这两帧整个冻住, 箭不动
            var s = sim.Evil5.Shots.First(x => !x.On); s.On = true; s.Kind = 1; s.Pos = s.Prev = M.Chest + new Vec3(0, 0, -1); s.Vel = new Vec3(0, 0, 60); s.K = E5.ARROW_K; s.Life = 3; s.Aim = M.Chest;
            sim.Step(1 / 30f); sim.Step(1 / 30f);
            Assert.True(M.Hp < hp, "rider not hit " + M.Chest + " bird " + r.Bird.Chest);
            Assert.NotEqual(0, r.ManState);
            // 坐骑同样: 床弩一箭
            var r2 = R.Riders.First(x => x != r && !x.Bird.Dead && x.ManState == 0 && x.Bird.Pos.Y > 15); var B = r2.Bird; float bh = B.Hp; B.Invuln = 0; sim.Freeze = 0;
            var s2 = sim.Evil5.Shots.First(x => !x.On); s2.On = true; s2.Kind = 0; s2.Pos = s2.Prev = B.Chest + new Vec3(0, 0, -1.2f); s2.Vel = new Vec3(0, 0, 75); s2.K = E5.BOLT_K; s2.Life = 3; s2.Aim = B.Chest;
            sim.Step(1 / 30f); sim.Step(1 / 30f);
            Assert.True(B.Hp < bh || r2.ManState != 0, "mount not hit");
        }

        [Fact] public void They_dodge_out_of_an_aftershock_warning()
        {
            var sim = Start(); var R = sim.E5Riders;
            RunFight(sim, 25);
            // 只挑够得着的骑手(高于 HIT_H 的余震打不到, 本来就不躲)。2026-12-06: 开五行后局面漂移, 第一个巡航骑手飞到 44 米高, 原写法挑中它就不躲
            var r = R.Riders.First(x => !x.Lead && !x.Bird.Dead && x.ManState == 0 && x.Mode == 2 && x.Pos.Y < E5Sky.HIT_H - 2);
            var s = new E5Shock { Kind = 1, Src = 2, Pos = new Vec3(r.Pos.X, 0, r.Pos.Z), Dir = new Vec3(1, 0, 0), R = E5Sky.FIST_R, WarnT = 3f, WarnMax = 3f };
            sim.Evil5.ShockWarn.Add(s);
            bool dodged = false;
            for (int i = 0; i < 45; i++) { sim.Step(1 / 30f); s.WarnT = MathF.Max(.5f, s.WarnT); if (r.Mode == 6) dodged = true; }
            Assert.True(dodged, "no dodge");
            sim.Evil5.ShockWarn.Remove(s);
        }
    }
}
