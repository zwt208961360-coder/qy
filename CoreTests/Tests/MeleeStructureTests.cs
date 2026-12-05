using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>近身斩能拆器械和建筑(Sim.Combat.cs: MeleeSlash / MeleeResolve / MeleeStructure)。用皇城的守城器械做靶子, 与皇城测试共用串行组。</summary>
    [Collection("Evil5Serial")]
    public class MeleeStructureTests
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

        [Fact]
        public void Melee_slash_damages_a_siege_machine_in_front()
        {
            var sim = new Sim(null, new CityEnv(), new SimEvents(), new Rng(11)); sim.EnvFactory = k => k == CityPlan.Scene ? new CityEnv() : new WorldEnv { Kind = k };
            sim.CreatePlayer(); sim.StoryE5 = Lines("evil5_lines.json");
            sim.StartFight(Sim.Evil5Kind); sim.Ready = 0;
            var m = sim.Evil5.Machines.First(x => x.Alive); var p = sim.Player;
            foreach (var a in sim.Actors) if (a != p) a.Gone = true;      // 清场: 面前没有人, 只有器械
            float hp0 = m.S.Hp;
            // 站到器械南侧 2 米, 面朝北(CamYaw = 0 → 朝 -Z)
            var bx = m.S.Boxes[0]; p.Loadout.Guard = true; p.Pos = new Vec3(m.S.X, bx.Y0, m.S.Z + m.S.D * .5f + 2f); p.Vel = Vec3.Zero; p.Fly = true; p.OnGround = false; p.Input.CamYaw = 0; sim.UpdateBoxes(p);
            p.MeleeCd = 0; p.SlashT = 0; p.Stagger = 0; p.Ling = p.MaxLing;
            Assert.True(sim.MeleeSlash(p));      // 面前没人也能对着器械挥
            Assert.Equal(0, sim.MeleeResolve(p));
            Assert.True(m.S.Hp < hp0, "近身斩应当伤到器械");
        }

        [Fact]
        public void Player_cannot_swing_at_thin_air()
        {
            var sim = new Sim(null, new CityEnv(), new SimEvents(), new Rng(11)); sim.EnvFactory = k => k == CityPlan.Scene ? new CityEnv() : new WorldEnv { Kind = k };
            sim.CreatePlayer(); sim.StoryE5 = Lines("evil5_lines.json");
            sim.StartFight(Sim.Evil5Kind); sim.Ready = 0;
            var p = sim.Player; foreach (var a in sim.Actors) if (a != p) a.Gone = true;
            p.Pos = new Vec3(0, 120, 300); p.Fly = true; p.OnGround = false; sim.UpdateBoxes(p); p.MeleeCd = 0; p.SlashT = 0;
            Assert.False(sim.MeleeSlash(p));
        }
    }
}
