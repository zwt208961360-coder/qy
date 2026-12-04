using System;
using System.Collections.Generic;
using System.Linq;
using Qingyun.Core;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>心灯庙(evil_temple / lingguang_temple): 地形 Walkable/Height 一致性 + AI 追击石阶上的目标不被建筑卡死。</summary>
    public class TemplePathTests
    {
        readonly ITestOutputHelper _out;
        public TemplePathTests(ITestOutputHelper o) { _out = o; }

        sealed class TempleEnv : WorldEnv
        {
            public TempleEnv()
            {
                Kind = "lingguang_temple"; AirOnly = false; FlyRadius = 150; Destructible = true;
                SpawnX = 0; SpawnZ = 118; MinFlyY = -80; FallY = -70; Structures = TemplePlan.Build();
            }
            public override float TerrainH(float x, float z) => TemplePlan.Height(x, z);
            public override bool Walkable(float x, float z) => TemplePlan.Walkable(x, z);
        }

        static Sim NewSim()
        {
            var sim = new Sim(null, new TempleEnv(), new RecordingEvents(), new Rng(11)); sim.EnvFactory = k => k == "lingguang_temple" ? new TempleEnv() : Sim.DefaultEnv(k);
            sim.CreatePlayer(); return sim;
        }

        /// <summary>扫描整张台地/石阶: 可走格子之间的高差不超过一级台阶, 可走处不是悬崖, 台地外的石阶上没有结构挡路。</summary>
        [Fact] public void Walkable_and_height_agree()
        {
            var sim = NewSim(); var env = sim.Env; const float h = .25f; var bad = new List<string>();
            for (float x = -64; x <= 64; x += h)
                for (float z = -82; z <= 140; z += h)
                {
                    if (!TemplePlan.Walkable(x, z)) continue;
                    float y = TemplePlan.Height(x, z);
                    if (y < -17f || y > .01f) bad.Add($"cliff ({x:0.##},{z:0.##}) h={y:0.##}");
                    foreach (var (nx, nz) in new[] { (x + h, z), (x, z + h) })
                    {
                        if (!TemplePlan.Walkable(nx, nz)) continue;
                        float dy = MathF.Abs(TemplePlan.Height(nx, nz) - y);
                        if (dy > Sim.StepUp * h) bad.Add($"jump ({x:0.##},{z:0.##})->({nx:0.##},{nz:0.##}) dh={dy:0.##}");
                    }
                    if (z > TemplePlan.PlateauS - 3 && sim.StructureAt(new Vec3(x, y + .9f, z), .3f) is Structure st) bad.Add($"blocked ({x:0.##},{z:0.##}) by {st.Name}");
                }
            foreach (var b in bad.Take(40)) _out.WriteLine(b);
            Assert.True(bad.Count == 0, $"{bad.Count} inconsistent cells, first: {bad.FirstOrDefault()}");
            // 石阶底部(出生点)可走、站得住
            Assert.True(TemplePlan.Walkable(TemplePlan.PlayerSpawn.X, TemplePlan.PlayerSpawn.Z));
            Assert.InRange(TemplePlan.Height(0, 127), -16.01f, -15.99f);
        }

        /// <summary>中庭里的 AI(走路 / 低空飞)去追站在石阶上的目标: 要绕过天王殿/山门/围墙, 不能顶着墙原地踏步(旧版在天王殿后墙、山门墙角卡死)。</summary>
        [Theory]
        [InlineData(-9f, 22f, 0f, 92f, false)]
        [InlineData(9f, 24f, 2f, 104f, false)]
        [InlineData(-30f, 30f, -3f, 84f, false)]
        [InlineData(30f, 5f, 0f, 112f, false)]
        [InlineData(9f, 24f, 2f, 104f, true)]
        [InlineData(-22f, -2f, 0f, 120f, true)]
        public void Ai_reaches_target_on_steps(float ax, float az, float px, float pz, bool fly)
        {
            var sim = NewSim(); sim.StartFight("evil_temple"); sim.T.God = true;
            var P = sim.Player; P.Pos = new Vec3(px, sim.Env.TerrainH(px, pz), pz); P.Vel = Vec3.Zero; P.Fly = false; P.OnGround = true; P.Hid = true; sim.UpdateBoxes(P);
            Actor chaser = null;
            foreach (var A in sim.Actors)
            {
                if (A.IsPlayer) continue;
                if (chaser == null && (A.Kind == "linchuan" || A.Kind == "bailu" || A.Kind == "mingdeng")) { chaser = A; continue; }      // 明灯禅师先生成, 总是第一个
                A.Gone = true;      // 只留一个追击者, 结果可复现
            }
            Assert.NotNull(chaser);
            chaser.TmFree = true;      // 本测试只测寻路: 不受第二章"固守"拴绳约束(Sim.EvilTemple.cs)
            chaser.Pos = new Vec3(ax, sim.Env.TerrainH(ax, az) + (fly ? 1.2f : 0), az); chaser.Vel = Vec3.Zero; chaser.Fly = fly; chaser.OnGround = !fly; sim.UpdateBoxes(chaser);
            chaser.Ai.CanFly = fly; chaser.Ai.Want = 4; chaser.Ai.AtkT = 999; chaser.Ai.MistUse = false; chaser.Loadout.Mist = false; chaser.Loadout.Blink = false;
            P.Hid = false;
            float best = 1e9f, t = 0;
            for (int i = 0; i < 60 * 30; i++)
            {
                chaser.Ai.AtkT = 999; chaser.Ai.BurstN = 0; chaser.Ai.CtlInit = true; chaser.Ai.CtlT = 999;
                P.Pos = new Vec3(px, sim.Env.TerrainH(px, pz), pz); P.Vel = Vec3.Zero;
                sim.Step(1 / 60f); t += 1 / 60f;
                float d = MathF.Sqrt((chaser.Pos.X - px) * (chaser.Pos.X - px) + (chaser.Pos.Z - pz) * (chaser.Pos.Z - pz));
                if (d < best) best = d;
                if (i % 60 == 0) _out.WriteLine($"t={t:0.0} pos=({chaser.Pos.X:0.0},{chaser.Pos.Y:0.0},{chaser.Pos.Z:0.0}) d={d:0.0} fly={chaser.Fly} nav={chaser.Ai.NavI}/{chaser.Ai.NavCount}");
                if (best < 9) break;
            }
            _out.WriteLine($"reached in {t:0.0}s");
            Assert.True(best < 9, $"chaser stalled: closest {best:0.0} m, ended at ({chaser.Pos.X:0.0},{chaser.Pos.Z:0.0})");
        }
    }
}
