using System;
using System.Diagnostics;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 第五章飞舟「青鸾号」: 部件表(大小、分部件耐久)、能上船能走、部件毁坏的后果(掉人、连带塌、灵核炸裂)、床弩开火 / 哑火补位、敌方登船、步进耗时。
    /// 设计见 Docs/SETTINGS_正道第五章·驰援.md 第五节之二、第七节; 部件表 Core/World/RescueShipPlan.cs, 玩法 Core/Sim/Sim.RescueShip.cs。
    /// </summary>
    [Collection("RescueSerial")]
    public class RescueShipTests
    {
        readonly ITestOutputHelper _out;
        public RescueShipTests(ITestOutputHelper o) { _out = o; }

        static Sim Start(int seed = 7)
        {
            var sim = RescueBalanceTests.NewSim(seed);
            sim.StartFight(Sim.RescueKind); sim.Ready = 0;
            return sim;
        }
        static void Run(Sim sim, float sec) { for (float t = 0; t < sec; t += 1 / 30f) sim.Step(1 / 30f); }
        /// <summary>把所有守阵邪修与妖禽清掉、阵眼不再唤兽(只看飞舟本身)。</summary>
        static void ClearEyes(Sim sim) { foreach (var e in sim.Rescue.Eyes) { foreach (var k in e.Keepers) sim.KillActor(k); foreach (var b in e.Beasts) sim.KillActor(b); e.SpawnT = 1e9f; } }

        [Fact] public void Ship_is_a_large_partwise_structure()
        {
            var L = RescueShipPlan.Build();
            Assert.InRange(RescueShipPlan.Len, 40f, 50f);
            Assert.Equal(L.Count, L.Select(s => s.Id).Distinct().Count());
            Assert.Equal(L.Count, L.Select(s => s.Name).Distinct().Count());
            var parts = L.Where(s => !s.Indestructible).ToList();
            Assert.True(parts.Count >= 40, "parts " + parts.Count);
            foreach (var pre in new[] { "船壳·", "甲板·", "舷墙·", "桅·", "艉楼墙·", "艉楼顶·", "舱门·", "灵核舱" }) Assert.Contains(parts, s => s.Name.StartsWith(pre));
            Assert.Equal(4, parts.Count(s => s.IsMachine));
            Assert.All(parts, s => Assert.InRange(s.MaxHp, 250f, 1600f));      // 不靠血量拖时间: 结丹两三剑到十来剑
            Assert.All(L, s => Assert.NotEmpty(s.Boxes));
            Assert.Contains(L, s => s.Name == "跳板" && s.Indestructible);
            // 世界坐标: 船在涧底可走范围内, 不压在巨石上, 也不把涧堵死(两舷外都还有 30 米以上的路)
            var env = new GorgeEnv();
            RescueShipPlan.RestPose(out var pos, out float yaw);
            foreach (var s in env.Structures) foreach (var b in s.Boxes)
            {
                Assert.True(SuolongGorge.Walkable(b.X, b.Z), s.Name + " off the gorge floor");
                foreach (var c in env.Colliders) Assert.True(MathF.Sqrt((b.X - c.X) * (b.X - c.X) + (b.Z - c.Z) * (b.Z - c.Z)) > c.R + .3f || b.BoundR < 0, s.Name + " sits on a rock");
            }
            for (int k = -1; k <= 1; k += 2)
            {
                var side = RescueShipPlan.ToWorld(pos, yaw, new Vec3(k * 40f, 0, 0));
                Assert.True(SuolongGorge.Walkable(side.X, side.Z), "side " + k + " blocked");
            }
        }

        [Fact] public void Party_and_hero_start_on_the_ground_outside_the_hull()
        {
            var sim = Start(); var S = sim.Ship;
            foreach (var a in sim.Rescue.Party.Concat(new[] { sim.Player }))
            {
                var l = S.L(a.Pos);
                Assert.True(MathF.Abs(l.X) > RescueShipPlan.HalfBeam(l.Z) + .4f || MathF.Abs(l.Z) > 23.5f, a.Name + " spawned inside the hull at " + l);
                Assert.True(l.Y < 2.5f, a.Name + " not on the ground: " + l.Y);
            }
        }

        [Fact] public void Hero_walks_up_the_gangway_and_along_the_deck()
        {
            var sim = Start(); ClearEyes(sim); var S = sim.Ship; var P = sim.Player;
            P.Fly = false; P.OnGround = true;
            void Walk(Vec3 localDir, float sec, Func<Vec3, bool> stop = null)
            {
                var w = S.W(localDir) - S.Pos; w.Y = 0; w = w.Normalized();
                for (float t = 0; t < sec; t += 1 / 60f) { if (stop != null && stop(S.L(P.Pos))) break; P.Mv = w; P.Fly = false; sim.MoveActor(P, w, false, 1 / 60f); }
                P.Vel = Vec3.Zero;      // 站定再转向(不带着惯性擦过舷门)
            }
            var foot = S.W(new Vec3(6.5f, RescueShipPlan.GroundY, 5f)); P.Pos = new Vec3(foot.X, sim.FloorAt(foot.X, foot.Z), foot.Z); sim.UpdateBoxes(P);
            Walk(new Vec3(0, 0, -1), 3.5f, q => q.Z < RescueShipPlan.GateZ);      // 沿跳板往上(朝船尾), 到舷门外的顶平台
            var l = S.L(P.Pos); _out.WriteLine("gangway top " + l);
            Assert.InRange(l.Y, RescueShipPlan.DeckY - .05f, RescueShipPlan.DeckY + .3f);
            Walk(new Vec3(-1, 0, 0), 1.5f);      // 穿舷门上甲板
            l = S.L(P.Pos); Assert.True(l.X < 5f, "still outside the gate " + l);
            Walk(new Vec3(0, 0, 1), 4f);      // 沿甲板走向船首
            l = S.L(P.Pos); _out.WriteLine("on deck " + l);
            Assert.InRange(l.Y, RescueShipPlan.DeckY - .05f, RescueShipPlan.DeckY + .7f);
            Assert.True(l.Z > 3f, "did not walk along the deck " + l);
            Walk(new Vec3(1, 0, 0), 2f);      // 舷墙挡住, 走不出船
            l = S.L(P.Pos); Assert.True(l.X < RescueShipPlan.HalfBeam(l.Z) - RescueShipPlan.BulT, "walked through the bulwark " + l);
            Assert.True(l.Y > RescueShipPlan.DeckY - .1f);
        }

        [Fact] public void Broken_deck_drops_the_crew_and_the_ballista_on_it()
        {
            var sim = Start(); ClearEyes(sim); var S = sim.Ship;
            var m = S.Mounts.First(x => x.D.Name == "床弩·右舷"); var op = m.Op.A;
            Run(sim, .5f);
            Assert.InRange(S.L(op.Pos).Y, RescueShipPlan.DeckY + .3f, RescueShipPlan.DeckY + .8f);      // 站在弩台上
            var deck = S.ByName["甲板·右4"]; sim.DamageStructure(deck, deck.Hp + 1, null);
            Assert.Equal(StructState.Destroyed, deck.State);
            Assert.False(m.Alive, "ballista should fall with the deck under it");
            Run(sim, 2f);
            Assert.True(op.Dead || S.L(op.Pos).Y < RescueShipPlan.HoldY + .4f, "operator did not fall: " + S.L(op.Pos));
        }

        [Fact] public void Hull_castle_and_mast_losses_cascade()
        {
            var sim = Start(); ClearEyes(sim); var S = sim.Ship;
            void Break(string n) { var s = S.ByName[n]; sim.DamageStructure(s, s.Hp + 1, null); }
            Break("船壳·左3"); Assert.Equal(StructState.Destroyed, S.ByName["舷墙·左3"].State);
            Break("艉楼墙·左"); Assert.Equal(StructState.Intact, S.ByName["艉楼顶·右"].State);
            Break("船壳·艉");      // 艉板塌 → 艉楼后壁跟着塌 → 塌了两面墙, 艉楼顶落架, 顶上的床弩一起掉
            Assert.Equal(StructState.Destroyed, S.ByName["艉楼墙·后"].State);
            Assert.Equal(StructState.Destroyed, S.ByName["艉楼顶·左"].State);
            Assert.False(S.Mounts.First(x => x.D.Name == "床弩·艉楼").Alive);
            Break("桅·主"); Run(sim, .2f); Assert.False(S.LookoutLost); Assert.Equal(RT.SHIP_SENSE_MAST, S.Army.MountedSense);
            Break("桅·前"); Run(sim, .2f); Assert.True(S.LookoutLost); Assert.Equal(0f, S.Army.MountedSense);
        }

        [Fact] public void Core_burst_hurts_nearby_blows_the_deck_and_cuts_power()
        {
            var sim = Start(); ClearEyes(sim); var S = sim.Ship;
            var k = sim.Rescue.Eyes[1].Keepers[1]; k.Dead = false; k.Hp = k.MaxHp; var cp = S.Core.Chest + new Vec3(0, 2f, 0); k.Pos = cp; sim.UpdateBoxes(k);
            float hp0 = k.Hp + k.Qi;
            Assert.Equal(RT.SHIP_CORE_HP, S.Core.MaxHp);
            sim.HurtActor(S.Core, 100, S.Core.Chest); Assert.Equal(RT.SHIP_CORE_HP - 100, S.Core.Hp, 1);      // 没有护罩: 打到就吃满
            S.Core.Hp += 50; Run(sim, .1f); Assert.Equal(RT.SHIP_CORE_HP - 100, S.Core.Hp, 1);      // 不回血
            sim.HurtActor(S.Core, 1000, S.Core.Chest);
            Assert.True(S.Core.Dead); Assert.True(S.PowerLost);
            Assert.True(k.Hp + k.Qi < hp0 - 1, "keeper in the blast took no damage");
            Assert.Equal(StructState.Destroyed, S.ByName["甲板·左3"].State); Assert.Equal(StructState.Destroyed, S.ByName["灵核舱"].State);
        }

        /// <summary>摆一名守阵邪修在右舷外 25 米(自卫距离内), 船员只有床弩手: 右舷床弩开火; 杀掉操弩手 → 哑火, 别的船员补位后接着射。</summary>
        [Fact] public void Ballista_fires_goes_silent_and_is_remanned()
        {
            var sim = Start(); ClearEyes(sim); var S = sim.Ship;
            var k = sim.Rescue.Eyes[2].Keepers[1]; k.Dead = false; k.MaxHp = k.Hp = 1e6f;      // 只当靶子(测试里给足气血)
            var tp = S.W(new Vec3(25f, RescueShipPlan.DeckY + 1, 6f)); k.Pos = tp; k.Fly = true; k.Ai.Leader = null; sim.UpdateBoxes(k);
            var m = S.Mounts.First(x => x.D.Name == "床弩·右舷");
            for (float t = 0; t < 14 && m.Shots == 0; t += 1 / 30f) { k.Pos = tp; k.Vel = Vec3.Zero; sim.Step(1 / 30f); }
            _out.WriteLine($"shots {m.Shots} hits {S.BoltHits}");
            Assert.True(m.Shots > 0, "starboard ballista never fired");
            Assert.True(S.Mounts.First(x => x.D.Name == "床弩·左舷").Shots == 0, "port ballista fired outside its arc");
            var op0 = m.Op; sim.KillActor(op0.A);
            int s0 = m.Shots;
            Run(sim, .5f); Assert.NotSame(op0, m.Op);
            Assert.True(m.Op != null, "nobody came to man the ballista");
            for (float t = 0; t < 25 && m.Shots == s0; t += 1 / 30f) { k.Pos = tp; k.Vel = Vec3.Zero; sim.Step(1 / 30f); }
            _out.WriteLine($"refills {S.Refills} shots {m.Shots}");
            Assert.True(S.Refills >= 1); Assert.True(m.Shots > s0, "remanned ballista never fired");
        }

        /// <summary>血羽会分兵登船: 派出的筑基守阵邪修上船, 杀船员或拆器械。</summary>
        [Fact] public void Enemy_sends_boarders_who_reach_the_ship()
        {
            var sim = Start(11); var S = sim.Ship; var R = sim.Rescue; sim.Player.Gone = true;
            S.BoardCd = 0;
            Run(sim, .2f);
            Assert.Equal(RT.BOARDERS, S.Boarders.Count);
            var b = S.Boarders.ToArray();
            bool aboard = false; float t = 0;
            for (; t < 40 && !aboard; t += 1 / 30f)
            {
                sim.Step(1 / 30f);
                foreach (var a in b) if (!a.Dead) { var l = S.L(a.Pos); if (MathF.Abs(l.Z) < 24 && MathF.Abs(l.X) < 8 && l.Y > RescueShipPlan.DeckY - .5f && l.Y < RescueShipPlan.DeckY + 6) aboard = true; }
            }
            _out.WriteLine($"aboard after {t:0.0}s");
            Assert.True(aboard, "boarders never reached the deck");
            int crew0 = S.CrewAlive, mounts0 = S.MountsAlive;
            Run(sim, 40f);
            _out.WriteLine($"crew {crew0}->{S.CrewAlive} mounts {mounts0}->{S.MountsAlive} wrecks {S.Wrecks} parts lost {S.PartsLost}");
            Assert.True(S.CrewAlive < crew0 || S.MountsAlive < mounts0 || S.Captain.Dead || b.All(a => a.Dead), "boarders did nothing");
        }

        [Fact] public void Step_time_stays_small_with_the_ship()
        {
            var sim = Start(3); sim.RescueProxyHero(.7f);
            Run(sim, 2f);
            var sw = Stopwatch.StartNew(); int n = 0;
            for (float t = 0; t < 30; t += 1 / 30f) { sim.Step(1 / 30f); n++; }
            double ms = sw.Elapsed.TotalMilliseconds / n;
            _out.WriteLine($"avg step {ms:0.00} ms, actors {sim.Actors.Count}");
            Assert.True(ms < 12, "step " + ms + " ms");
        }
    }
}
