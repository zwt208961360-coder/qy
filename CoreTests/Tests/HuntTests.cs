using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>正道第四章 围猎撼山兕(Sim.Hunt.cs)。HB 为静态调参表: 本组串行, 且不改 HB。</summary>
    [CollectionDefinition("HuntSerial", DisableParallelization = true)] public class HuntSerial { }

    [Collection("HuntSerial")]
    public class HuntTests
    {
        static StoryLines Story4()
        {
            var dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            {
                var p = Path.Combine(dir, "UnityProject", "Assets", "_Qingyun", "Data", "story4_lines.json");
                if (File.Exists(p)) return StoryLines.Parse(File.ReadAllText(p));
            }
            return null;
        }

        static Sim Start(int seed = 3)
        {
            var sim = new Sim(null, new ValleyEnv(), new SimEvents(), new Rng(seed)); sim.EnvFactory = k => k == Sim.HuntScene ? new ValleyEnv() : new WorldEnv { Kind = k };
            sim.CreatePlayer(); sim.Story4 = Story4();
            sim.StartFight(Sim.HuntKind); sim.Ready = 0;
            return sim;
        }

        [Fact] public void Story4_has_every_section_and_bark_the_chapter_uses()
        {
            var L = Story4(); Assert.NotNull(L);
            foreach (var s in new[] { "deacon_call", "hunt_intro", "hunt_end_clean", "hunt_end_loss", "hunt_end_heavy", "hunt_epilogue" }) Assert.NotEmpty(L.Section(s));
            foreach (var b in new[] { "start", "lured", "stomp", "breath", "tail", "rock", "roar", "minion", "plate_break", "armor_gone", "flag_planted", "formation", "beast_phase2", "breakout", "ram", "barrier_break", "disciple_down", "beast_dead", "escaped" })
                Assert.True(L.Bark(b) != null && L.Bark(b).Count > 0, "missing bark " + b);
            Assert.Contains(L.Section("hunt_end_loss"), l => l.Text.Contains("{0}"));
        }

        [Fact] public void Setup_spawns_beast_plates_party_and_flags()
        {
            var sim = Start(); var H = sim.Hunt;
            Assert.True(sim.HuntOn); Assert.IsType<ValleyEnv>(sim.Env);
            Assert.Equal(4, H.Plates.Count); Assert.Equal(4, H.Flags.Count); Assert.Equal(7, H.Party.Count);
            Assert.Equal("林霜", H.Party[0].Name); Assert.Equal(2, H.Party[0].Realm);
            Assert.All(H.Party.Skip(1), a => Assert.Equal(1, a.Realm));
            Assert.Equal(2, H.Party.Count(a => a.Ai.Monk));
            Assert.All(H.Party, a => Assert.Equal(Team.Player, a.Team));
            Assert.Equal(2, sim.Player.Realm);
            Assert.All(H.Flags, f => Assert.NotNull(f.Assigned));
        }

        [Fact] public void Armor_soaks_body_damage_until_plates_break()
        {
            var sim = Start(); var H = sim.Hunt; var B = H.Body; float far = 30;
            var from = B.Chest + new Vec3(0, -far, 0);      // 从腹下打: 不贴近任何玄甲
            float hp0 = B.Hp; sim.HurtActor(B, 100, from); float armored = hp0 - B.Hp;
            Assert.InRange(armored, 1, 100 * (HB.ARMOR_K0 + .01f));
            foreach (var p in H.Plates) sim.KillActor(p.A);
            for (int i = 0; i < 40; i++) sim.Step(1 / 60f);      // 击杀顿帧(Hitstop)过后才结算
            Assert.Equal(4, H.PlatesBroken);
            H.Act = BeastAct.Idle; H.StaggerT = 0;
            hp0 = B.Hp; sim.HurtActor(B, 100, from); float bare = hp0 - B.Hp;
            Assert.True(bare > armored * 3, $"bare {bare} vs armored {armored}");
        }

        [Fact] public void Hits_near_a_plate_land_on_the_plate()
        {
            var sim = Start(); var H = sim.Hunt; var p = H.Plates[2];
            float php = p.A.Hp, bhp = H.Body.Hp;
            sim.HurtActor(H.Body, 50, p.World + p.WorldN * 1f);
            Assert.True(p.A.Hp < php, "plate should take the hit"); Assert.Equal(bhp, H.Body.Hp);
        }

        [Fact] public void Flags_wait_for_the_lure_then_four_make_the_formation()
        {
            var sim = Start(); var H = sim.Hunt; var P = sim.Player; sim.T.God = true;
            foreach (var a in H.Party) sim.GoneActor(a);       // 只留主角, 让测试可控
            H.Lured = false; H.Pos = BeastValley.BeastSpawn;
            var f0 = H.Flags[0]; f0.Assigned = P;
            P.Fly = false; P.OnGround = true; P.Pos = new Vec3(f0.Pos.X, sim.FloorAt(f0.Pos.X, f0.Pos.Z), f0.Pos.Z);
            for (int i = 0; i < 60; i++) { H.Pos = BeastValley.BeastSpawn; H.Elapsed = 0; sim.Step(1 / 60f); P.Pos = new Vec3(f0.Pos.X, sim.FloorAt(f0.Pos.X, f0.Pos.Z), f0.Pos.Z); }
            Assert.False(H.Lured); Assert.Equal(0f, f0.Progress);
            H.Lured = true;
            foreach (var f in H.Flags.Skip(1)) f.Planted = true;
            for (int i = 0; i < 60 * 8 && !H.Formation; i++) { sim.Step(1 / 60f); P.Pos = new Vec3(f0.Pos.X, sim.FloorAt(f0.Pos.X, f0.Pos.Z), f0.Pos.Z); P.Vel = Vec3.Zero; }
            Assert.True(f0.Planted, "player standing on the stone should plant it"); Assert.True(H.Formation);
            Assert.Equal(HB.BARRIER_HITS, H.BarrierHp);
        }

        [Fact] public void Enraged_beast_reaching_the_lair_fails_the_chapter()
        {
            var sim = Start(); var H = sim.Hunt; string failed = null; sim.OnHuntFailed = t => failed = t; sim.T.God = true;
            H.Body.Hp = H.Body.MaxHp * HB.ENRAGE_K * .5f;
            H.Pos = BeastValley.Lair + new Vec3(0, 0, 40); H.Pos.Y = sim.Env.TerrainH(H.Pos.X, H.Pos.Z); H.Yaw = MathF.PI;
            for (int i = 0; i < 60 * 40 && failed == null; i++) sim.Step(1 / 60f);
            Assert.True(H.Enraged); Assert.NotNull(failed); Assert.True(sim.HuntFailed); Assert.True(H.Escaped);
        }

        [Fact] public void Killing_the_body_wins_and_fallen_disciples_are_remembered()
        {
            var sim = Start(); var H = sim.Hunt; bool won = false; sim.OnFightWon = () => won = true; sim.T.God = true;
            var du = H.Party.First(a => a.Name == "杜衡"); sim.KillActor(du); for (int i = 0; i < 40; i++) sim.Step(1 / 60f);
            Assert.Contains("杜衡", H.Fallen);
            foreach (var p in H.Plates) sim.KillActor(p.A); for (int i = 0; i < 40; i++) sim.Step(1 / 60f);
            H.Body.Hp = 5; sim.HurtActor(H.Body, 500, H.Body.Chest + new Vec3(0, -30, 0));
            for (int i = 0; i < 60 * 10 && !won; i++) sim.Step(1 / 60f);
            Assert.True(H.Dead); Assert.True(won);
        }

        [Fact] public void Starting_another_fight_leaves_the_hunt()
        {
            var sim = Start(); var s3 = new StoryLines();
            Assert.Same(sim.Story4, sim.Story3);
            sim.StartFight("puppet");
            Assert.Null(sim.Hunt); Assert.False(sim.HuntOn); Assert.NotSame(sim.Story4, sim.Story3);
        }

        static void Place(Sim sim, Actor a, Vec3 p, bool fly = false)
        {
            float g = sim.Env.TerrainH(p.X, p.Z); a.Pos = new Vec3(p.X, fly ? g + p.Y : g, p.Z); a.Vel = Vec3.Zero; a.Kb = Vec3.Zero; a.Fly = fly; a.OnGround = !fly; sim.UpdateBoxes(a);
        }

        /// <summary>只留撼山兕与指定的人(其余同门撤场), 兽在谷心朝南。</summary>
        static Sim Duel(params string[] keep)
        {
            var sim = Start(); var H = sim.Hunt;
            foreach (var a in H.Party) if (Array.IndexOf(keep, a.Name) < 0) sim.GoneActor(a);
            H.Pos = new Vec3(0, sim.Env.TerrainH(0, 0), 0); H.Yaw = 0; H.Act = BeastAct.Idle; H.Gap = 99; H.Lured = true;
            return sim;
        }

        [Fact] public void Charge_telegraphs_then_nearly_kills_a_zhuji_and_maims_a_jindan()
        {
            var sim = Duel("杜衡"); var H = sim.Hunt; var du = H.Party.First(a => a.Name == "杜衡"); var P = sim.Player;
            du.Ai.Skill = -5;      // 反应慢到躲不开(只测伤害)
            Place(sim, du, new Vec3(0, 0, 32)); Place(sim, P, new Vec3(-40, 0, -60));
            sim.ForceBeastAct(BeastAct.Charge, du);
            Assert.Equal(BeastAct.Charge, H.Act); Assert.True(H.Winding); Assert.True(H.Wind >= 1.1f, "charge wind-up " + H.Wind);
            Assert.True(sim.InChargeLane(du.Pos), "target should stand in the telegraphed lane");
            float pool0 = du.Hp + du.Qi;
            for (int i = 0; i < 60 * 5 && H.Act == BeastAct.Charge; i++) { sim.Step(1 / 60f); if (!H.Released) Place(sim, du, new Vec3(0, 0, 32)); }
            Assert.True(du.Dead || du.Hp < du.MaxHp * .2f, $"zhuji hp {du.Hp}/{du.MaxHp}");
            Assert.True(H.ChargeHits >= 1);

            // 结丹(主角)正面吃一撞: 护体真气打穿, 气血去掉三成以上
            var sim2 = Duel(); var H2 = sim2.Hunt; var P2 = sim2.Player; P2.Hp = P2.MaxHp; P2.Qi = P2.MaxQi;
            Place(sim2, P2, new Vec3(0, 0, 30)); sim2.ForceBeastAct(BeastAct.Charge, P2);
            for (int i = 0; i < 60 * 5 && H2.ChargeHits == 0 && !P2.Dead; i++) { sim2.Step(1 / 60f); Place(sim2, P2, new Vec3(P2.Pos.X, 0, 30)); P2.Invuln = 0; }
            Assert.Equal(0f, P2.Qi, 1); Assert.True(P2.Hp < P2.MaxHp * .7f, $"jindan hp {P2.Hp}/{P2.MaxHp}");
        }

        [Fact] public void Ai_ally_with_quick_reflexes_sidesteps_the_charge()
        {
            var sim = Duel("林霜"); var H = sim.Hunt; var lin = H.Party[0]; lin.Ai.Skill = 1;
            Place(sim, lin, new Vec3(0, 0, 34)); Place(sim, sim.Player, new Vec3(-40, 0, -60));
            float hp0 = lin.Hp + lin.Qi; sim.ForceBeastAct(BeastAct.Charge, lin);
            for (int i = 0; i < 60 * 5 && H.Act == BeastAct.Charge; i++) sim.Step(1 / 60f);
            Assert.Equal(0, H.ChargeHits);
        }

        [Fact] public void Charge_into_a_boulder_staggers_the_beast()
        {
            var sim = Duel(); var H = sim.Hunt; var rock = sim.Env.Colliders[0]; sim.T.God = true;
            var dir = new Vec3(rock.X, 0, rock.Z).Normalized(); var start = new Vec3(rock.X, 0, rock.Z) - dir * 40f;      // 兽在巨岩前 40 米, 正对巨岩
            H.Pos = new Vec3(start.X, sim.Env.TerrainH(start.X, start.Z), start.Z); H.Yaw = MathUtil.LookYaw(dir.X, dir.Z);
            var P = sim.Player; Place(sim, P, new Vec3(rock.X - dir.X * 5f + dir.Z * 6, 0, rock.Z - dir.Z * 5f - dir.X * 6));
            sim.ForceBeastAct(BeastAct.Charge, P);
            bool staggered = false;
            for (int i = 0; i < 60 * 6 && !staggered; i++) { sim.Step(1 / 60f); if (!H.Released) H.Yaw = MathUtil.LookYaw(dir.X, dir.Z); staggered = H.Act == BeastAct.Stagger; }
            Assert.True(staggered, "charging into a boulder should stun the beast"); Assert.True(H.WallT > 0);
        }

        [Fact] public void Leap_reaches_a_flier_high_above_and_shakes_the_ground()
        {
            var sim = Duel("沈砚"); var H = sim.Hunt; var P = sim.Player; var sy = H.Party.First(a => a.Name == "沈砚"); sy.Ai.Skill = -5;
            Place(sim, P, new Vec3(0, 18, 34), true); Place(sim, sy, new Vec3(-60, 0, -60));
            float g0 = H.Pos.Y, top = 0, pool0 = P.Hp + P.Qi;
            sim.ForceBeastAct(BeastAct.Leap, P);
            Assert.True(H.Winding); Assert.True(H.Wind >= 1.1f); Assert.True(System.MathF.Abs(H.AimPos.Z - 34) < 3, "landing marker under the flier");
            for (int i = 0; i < 60 * 5 && H.Act == BeastAct.Leap; i++) { sim.Step(1 / 60f); Place(sim, P, new Vec3(0, 18, 34), true); P.Invuln = 0; top = System.MathF.Max(top, H.Pos.Y - g0); }
            Assert.True(top > 8f, "beast should rise high, got " + top);
            Assert.True(P.Hp + P.Qi < pool0, "a hovering hero right above the landing point gets swatted");
            Assert.True(H.ShockT > 0 && H.ShockR >= HB.LEAP_R - .01f, "landing shockwave");
            Assert.True(System.MathF.Abs(H.Pos.Y - sim.Env.TerrainH(H.Pos.X, H.Pos.Z)) < .01f, "lands back on the ground");
        }

        [Fact] public void Beast_attacks_telegraph_before_they_land()
        {
            var sim = Start(); var H = sim.Hunt; sim.T.God = true;
            BeastAct seen = BeastAct.Idle; float wind = 0;
            for (int i = 0; i < 60 * 90 && seen == BeastAct.Idle; i++)
            {
                sim.Step(1 / 60f);
                if (H.Act == BeastAct.Stomp || H.Act == BeastAct.Breath || H.Act == BeastAct.Tail || H.Act == BeastAct.Throw) { seen = H.Act; wind = H.Wind; Assert.False(H.Released); }
            }
            Assert.NotEqual(BeastAct.Idle, seen); Assert.True(wind >= .9f, $"wind-up {wind}s too short to react");
        }
    }
}
