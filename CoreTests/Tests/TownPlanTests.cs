using System;
using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    [Collection("BloodFormationSerial")]      // TownPlan 用静态表: 与其他废城测试并行会互相踩
    public class TownPlanTests
    {
        static bool Inside(Structure s) => MathF.Abs(s.X) < 127 && MathF.Abs(s.Z) < 127;
        static bool Outside(Structure s) => MathF.Abs(s.X) > 134 || MathF.Abs(s.Z) > 134;
        static void Aabb(Structure s, out float x0, out float x1, out float z0, out float z1)
        {
            x0 = z0 = 1e9f; x1 = z1 = -1e9f;
            foreach (var b in s.Boxes)
            {
                float c = MathF.Abs(MathF.Cos(b.Yaw)), sn = MathF.Abs(MathF.Sin(b.Yaw)), ex = b.HW * c + b.HD * sn, ez = b.HW * sn + b.HD * c;
                x0 = MathF.Min(x0, b.X - ex); x1 = MathF.Max(x1, b.X + ex); z0 = MathF.Min(z0, b.Z - ez); z1 = MathF.Max(z1, b.Z + ez);
            }
        }

        [Fact] public void Town_plan_is_dense_and_deterministic()
        {
            var a = TownPlan.Build(42); var b = TownPlan.Build(42);
            Assert.Equal(a.Select(s => s.Kind + ":" + s.X + ":" + s.Z + ":" + s.State), b.Select(s => s.Kind + ":" + s.X + ":" + s.Z + ":" + s.State));
            Assert.True(a.Count(s => Inside(s) && !s.Name.StartsWith("城墙")) >= 120);
            Assert.True(a.Count(Outside) >= 15);
            foreach (var k in new[] { StructureKind.Gate, StructureKind.CornerTower, StructureKind.Pagoda, StructureKind.Yamen, StructureKind.Temple, StructureKind.Granary, StructureKind.Stable, StructureKind.Inn,
                                      StructureKind.Restaurant, StructureKind.Shop, StructureKind.Smithy, StructureKind.Workshop, StructureKind.Shrine, StructureKind.AncestralHall, StructureKind.Warehouse,
                                      StructureKind.Farmhouse, StructureKind.Pavilion, StructureKind.Archway, StructureKind.Bridge, StructureKind.Well, StructureKind.Wall, StructureKind.Stall, StructureKind.Tree,
                                      StructureKind.CourtyardHouse, StructureKind.Dwelling, StructureKind.BellTower })
                Assert.Contains(a, s => s.Kind == k);
            Assert.Equal(4, a.Count(s => s.Kind == StructureKind.Gate)); Assert.Equal(4, a.Count(s => s.Kind == StructureKind.Restaurant)); Assert.Equal(3, a.Count(s => s.Kind == StructureKind.Bridge && s.Name.Contains("桥")));
        }

        [Fact] public void Plaza_is_clear_and_buildings_do_not_overlap()
        {
            var t = TownPlan.Build(1);
            foreach (var s in t)
            {
                Aabb(s, out var x0, out var x1, out var z0, out var z1);
                float dx = MathF.Max(0, MathF.Max(x0, -x1)), dz = MathF.Max(0, MathF.Max(z0, -z1));
                Assert.True(MathF.Sqrt(dx * dx + dz * dz) >= TownPlan.PlazaR, s.Name + " 侵入广场");
            }
            var hol = t.Where(s => s.Hollow).ToList();
            for (int i = 0; i < hol.Count; i++) for (int j = i + 1; j < hol.Count; j++)
            {
                Aabb(hol[i], out var a0, out var a1, out var b0, out var b1); Aabb(hol[j], out var c0, out var c1, out var d0, out var d1);
                Assert.False(a0 < c1 - .05f && c0 < a1 - .05f && b0 < d1 - .05f && d0 < b1 - .05f, hol[i].Name + " 与 " + hol[j].Name + " 重叠");
            }
        }

        [Fact] public void Houses_are_enterable_hollow_shells()
        {
            var t = TownPlan.Build(1);
            foreach (var s in t.Where(s => (s.Kind == StructureKind.Dwelling || s.Kind == StructureKind.Shop || s.Kind == StructureKind.Restaurant || s.Kind == StructureKind.Inn) && s.State != StructState.Destroyed))      // 废城开局已倒塌的(TownPlan.Ruin)只剩瓦砾盒
            {
                Assert.True(s.Hollow); Assert.True(s.Boxes.Count >= 6);
                // 底层站立高度、门内一点不在任何盒子里
                Assert.DoesNotContain(s.Boxes, b => b.PointInside(new Vec3(s.X + MathF.Sin(s.Yaw) * .5f, 1, s.Z + MathF.Cos(s.Yaw) * .5f), .3f));
            }
            Assert.True(t.Where(s => s.Kind == StructureKind.Shop || s.Kind == StructureKind.Restaurant).All(s => s.Floors == 2));
            Assert.Equal(3, t.Single(s => s.Kind == StructureKind.Inn).Floors);
            int fell = t.Count(s => s.State == StructState.Destroyed && s.Kind != StructureKind.Wall), dmg = t.Count(s => s.State == StructState.Damaged);
            Assert.True(fell >= 80, "废城开局应有过半房屋倒塌: " + fell); Assert.InRange(dmg, 10, t.Count / 2);
            Assert.DoesNotContain(t, s => s.Kind == StructureKind.Gate && s.State != StructState.Intact);
            Assert.Equal(2, t.Count(s => s.Name.StartsWith("城墙") && s.State == StructState.Destroyed));      // 南、东各塌一段
        }

        [Fact] public void Oriented_box_pushes_out()
        {
            var b = new BoxCol(0, 0, 2, 1, 0, 0, 5); var p = b.PushOut(new Vec3(0, 0, 0), .5f);
            Assert.False(b.PointInside(p, .49f));
        }

        [Fact] public void Gates_and_spawn_are_clear()
        {
            var town = TownPlan.Build(7);
            foreach (var gate in town.Where(s => s.Kind == StructureKind.Gate))
            {
                float dx = MathF.Sin(gate.Yaw), dz = MathF.Cos(gate.Yaw);
                for (float u = -9; u <= 9; u += .5f) { var p = new Vec3(gate.X + dx * u, 1, gate.Z + dz * u); Assert.DoesNotContain(town, s => s.Boxes.Any(b => b.PointInside(p, .45f))); }
            }
            foreach (var s in town) foreach (var b in s.Boxes) Assert.False(b.PointInside(new Vec3(0, .5f, 150), 1.5f));
        }

        [Fact] public void Hide_spots_and_mortals_are_in_real_buildings()
        {
            var t = TownPlan.Build(1);
            Assert.Equal(3, TownPlan.HideSpots.Count); Assert.Equal(3, TownPlan.HideSpotPos.Count);
            var homes = TownPlan.HideSpots.Select(id => t.Single(s => s.Id == id)).ToList();
            Assert.All(homes, s => Assert.True(s.Hollow));
            Assert.Contains(homes, s => s.Kind == StructureKind.Granary); Assert.Contains(homes, s => s.Kind == StructureKind.Temple); Assert.Contains(homes, s => s.Kind == StructureKind.Dwelling);
            Assert.True(TownPlan.MortalSpots.Count >= 40);
            foreach (var m in TownPlan.MortalSpots) Assert.DoesNotContain(t, s => s.Boxes.Any(b => b.PointInside(new Vec3(m.Pos.X, .5f, m.Pos.Z), .3f)));
            Assert.All(TownPlan.MortalSpots.Where(m => m.HouseId > 0), m => Assert.True(t.Single(s => s.Id == m.HouseId).Hollow));
        }

        [Fact] public void Ground_lets_actor_climb_stairs_and_fall_off_slab()
        {
            var env = new WorldEnv(); env.Structures.Add(new Structure { Id = 1, W = 10, D = 10, H = 7.2f, Hollow = true, Floors = 2, Boxes = BuildingShell.Hollow(0, 0, 0, 10, 10, 7.2f, 2, 2.2f, false, 1.6f) });
            var sim = new Sim(null, env, new RecordingEvents(), new Rng(3)); var P = sim.CreatePlayer();
            P.Pos = new Vec3(-3.3f, 0, 3.5f);
            for (int i = 0; i < 400; i++) sim.MoveActor(P, new Vec3(0, 0, -1), false, 1 / 60f);
            Assert.True(P.Pos.Y > 3.4f);                                     // 沿楼梯上了二楼
            for (int i = 0; i < 200; i++) sim.MoveActor(P, new Vec3(1, 0, 0), false, 1 / 60f);
            Assert.Equal(3.6f, P.Pos.Y, 2);                                  // 站在楼板上
            P.Pos = new Vec3(0, 3.6f, -2.6f); P.OnGround = true;
            for (int i = 0; i < 90; i++) sim.MoveActor(P, new Vec3(-1, 0, 0), false, 1 / 60f);
            Assert.True(P.Pos.Y < 2.5f);                                     // 走出楼板边缘掉下去
            P.Pos = new Vec3(2, 0, 2); P.Fly = true; P.OnGround = false; P.Vel = Vec3.Zero;
            for (int i = 0; i < 200; i++) sim.MoveActor(P, new Vec3(0, 1, 0), false, 1 / 60f);
            Assert.True(P.Pos.Y + Sim.BodyH <= 3.31f);                       // 向上飞被楼板挡住
        }

        [Fact] public void Three_floor_inn_is_climbable()
        {
            var env = new WorldEnv(); env.Structures.Add(new Structure { Id = 1, W = 16, D = 20, H = 10.8f, Hollow = true, Floors = 3, Boxes = BuildingShell.Hollow(0, 0, 0, 16, 20, 10.8f, 3, 3, false, 2f) });
            var sim = new Sim(null, env, new RecordingEvents(), new Rng(3)); var P = sim.CreatePlayer(); P.Pos = new Vec3(-6.3f, 0, 0);
            void Go(float x, float z, int n) { for (int i = 0; i < n; i++) sim.MoveActor(P, new Vec3(x, 0, z), false, 1 / 60f); }
            Go(0, -1, 300); Assert.True(P.Pos.Y > 3.5f);
            Go(1, 0, 60); Go(0, 1, 150); Go(-1, 0, 60); Go(0, -1, 400);
            Assert.True(P.Pos.Y > 7f);
        }

        [Fact] public void Structure_damage_requires_destructible_world()
        {
            var sim = new Sim(); var s = new Structure { Hp = 100, MaxHp = 100 }; sim.Env.Structures.Add(s);
            sim.DamageStructure(s, 50, null); Assert.Equal(100, s.Hp);
            sim.Env.Destructible = true; sim.DamageStructure(s, 50, null); Assert.Equal(StructState.Damaged, s.State);
            sim.DamageStructure(s, 60, null); Assert.Equal(StructState.Destroyed, s.State); Assert.Single(s.Boxes);
        }

        [Fact] public void Collapse_kills_mortal_inside_hollow_house_and_hurts_cultivator()
        {
            var sim = new Sim(); sim.Env.Destructible = true; var P = sim.CreatePlayer(); P.Pos = new Vec3(1, 0, 0);
            var s = new Structure { Id = 1, Hp = 10, MaxHp = 10, W = 8, D = 8, H = 4, Hollow = true, Boxes = BuildingShell.Hollow(0, 0, 0, 8, 8, 4) }; sim.Env.Structures.Add(s);
            var m = new Mortal { Pos = new Vec3(-1, 0, -1), State = MortalState.Hide }; sim.Mortals.Add(m);
            float hp0 = P.Hp; sim.DamageStructure(s, 20, null);
            Assert.Equal(MortalState.Dead, m.State); Assert.Equal(hp0 - P.MaxHp * .15f, P.Hp, 3); Assert.Single(s.Boxes); Assert.True(s.Boxes[0].Y1 <= 1.21f);
        }

        [Fact] public void Damaged_hollow_house_gets_roof_hole()
        {
            var sim = new Sim(); sim.Env.Destructible = true;
            var s = new Structure { Id = 1, Hp = 100, MaxHp = 100, W = 10, D = 8, H = 4, RoofH = 1.6f, Hollow = true, Boxes = BuildingShell.Hollow(0, 0, 0, 10, 8, 4, 1, 2.2f, false, 1.6f) }; sim.Env.Structures.Add(s);
            int n = s.Boxes.Count; sim.DamageStructure(s, 50, null);
            Assert.Equal(StructState.Damaged, s.State); Assert.Equal(n + 3, s.Boxes.Count);
            Assert.True(TownPlan.RoofHole(s, out float hx, out float hz, out _, out _));
            Assert.DoesNotContain(s.Boxes, b => b.PointInside(new Vec3(hx, 4.8f, hz), 0));
        }

        [Fact] public void Junior_is_revealed_near_player()
        {
            var sim = new Sim(null, null, new RecordingEvents()); var p = sim.CreatePlayer(); sim.FightKind = "town_blood_pit"; sim.Env.Destructible = true; sim.Mode = GameMode.Fight;
            sim.Junior = sim.CreateActor(new ActorSpec { Kind = "junior", Name = "沈砚", Team = Team.Player, Realm = 1, Stage = 0, X = 5, Z = 0 }); sim.Junior.Gone = true; p.Pos = new Vec3(0, 0, 0); sim.Step(.05f); Assert.False(sim.Junior.Gone);
        }

        [Fact] public void Evil_blood_kills_mortal_and_heals_with_blood_ratio()
        {
            var sim = new Sim(); sim.Env.Destructible = true;
            var e = sim.CreateActor(new ActorSpec { Kind = "x", Name = "邪修", Team = Team.Enemy, Realm = 1, Stage = 0, Evil = true, Loadout = new Loadout { Blood = true } });
            e.Hp = e.MaxHp * .5f; float hp0 = e.Hp, ling0 = e.Ling;
            var m = new Mortal { Pos = new Vec3(4, 0, 0), State = MortalState.Cower, Hp = 30 }; sim.Mortals.Add(m);
            Assert.True(sim.BloodMortal(e, m));
            Assert.Equal(MortalState.Dead, m.State); Assert.Equal(hp0 + 30 * Sim.BloodHeal, e.Hp, 3); Assert.Equal(ling0 - Sim.BloodCost, e.Ling, 3); Assert.Equal(Sim.BloodCooldown, e.BloodCd, 3);
            Assert.False(sim.BloodMortal(e, new Mortal { Pos = new Vec3(4, 0, 0), State = MortalState.Cower }));      // 冷却中
        }

        [Fact] public void Town_fight_spawns_mortals_and_escorting_junior_only_when_destructible()
        {
            var env = new WorldEnv { Kind = "mortal_town", SpawnX = 0, SpawnZ = 150, FlyRadius = 205, Destructible = true, Structures = TownPlan.Build(1) };
            var sim = new Sim(null, env, new RecordingEvents(), new Rng(5)); sim.EnvFactory = k => env; sim.CreatePlayer();
            sim.StartFight("town_blood_pit");
            Assert.Equal(40, sim.Mortals.Count); Assert.NotNull(sim.Junior); Assert.False(sim.Junior.Gone);      // 沈砚开局现身, 带凡人出城
            Assert.Contains(TownPlan.HideSpotPos, v => MathF.Abs(v.X - sim.Junior.Pos.X) < .01f && MathF.Abs(v.Z - sim.Junior.Pos.Z) < .01f);
            Assert.Contains(sim.Mortals, m => m.State == MortalState.Flee);      // 身边的凡人跟着逃
            var start = sim.Junior.Pos; for (int i = 0; i < 60 * 8; i++) sim.Step(1 / 60f);
            Assert.True(sim.Junior.Pos.DistanceTo(start) > 5, "沈砚应沿街往城外走");
            env.Destructible = false; sim.StartFight("town_blood_pit");
            Assert.Empty(sim.Mortals); Assert.Null(sim.Junior);
        }

        [Theory, InlineData(5), InlineData(7)]
        public void Junior_fires_flare_escorts_briskly_then_follows_player(int seed)
        {
            var env = new WorldEnv { Kind = "mortal_town", SpawnX = 0, SpawnZ = 150, FlyRadius = 205, Destructible = true, Structures = TownPlan.Build(1) };
            var ev = new RecordingEvents(); var sim = new Sim(null, env, ev, new Rng(seed)); sim.EnvFactory = k => env; var p = sim.CreatePlayer(); sim.T.God = true;
            sim.StartFight("town_blood_pit"); var J = sim.Junior;
            float t = 0, exitT = -1, backT = -1;
            while (t < 100 && backT < 0)
            {
                sim.Step(1 / 60f); t += 1 / 60f;
                if (exitT < 0 && (MathF.Abs(J.Pos.X) > 136 || MathF.Abs(J.Pos.Z) > 136)) exitT = t;
                if (exitT > 0 && J.Pos.DistanceTo(p.Pos) < 12) backT = t;
            }
            Assert.Equal(1, ev.Flares);      // 出发前放一枚传讯烟花, 只放一次
            Assert.True(exitT > 0 && exitT < 35, $"沈砚应在 35 秒内把凡人送出城(实际 {exitT:0.0} 秒)");
            Assert.True(backT > 0, "沈砚送完凡人应回到师兄身边");
            float sum = 0; int n = 0;
            for (int i = 0; i < 60 * 20; i++) { sim.Step(1 / 60f); if (J.Dead) break; sum += J.Pos.DistanceTo(p.Pos); n++; }
            Assert.True(n > 0 && sum / n < 12, $"回城后应跟在师兄身边(平均 {sum / Math.Max(1, n):0.0} 米)");
            Assert.Equal(1, ev.Flares);
        }
    }
}
