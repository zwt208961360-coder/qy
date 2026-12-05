using System;
using Qingyun.Core;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>所有关卡默认全开放: 全新存档(无任何通关记录)下, 正道、邪道各章与试剑塔十二层都能直接开打。</summary>
    public class LevelAccessTests
    {
        static void AssertEnters(Sim sim, string kind)
        {
            sim.StartFight(kind);
            Assert.Equal(kind, sim.FightKind);
            Assert.Equal(GameMode.Fight, sim.Mode);
            Assert.NotNull(sim.Player); Assert.False(sim.Player.Dead);
        }

        [Theory]
        [InlineData("puppet")] [InlineData("zhaoling")] [InlineData("cloudgroup")] [InlineData("town_blood_pit")]      // 正道第一到三章
        [InlineData("evil_ambush")] [InlineData("evil_temple")] [InlineData("evil_palace")]                            // 邪道第一到三章
        public void Fresh_save_enters_story_level(string kind)
        {
            WorldEnv env0 = kind == "town_blood_pit" ? LevelWinRateTests.MakeEnv("mortal_town") : kind == "cloudgroup" ? LevelWinRateTests.MakeEnv("cloud") : LevelWinRateTests.MakeEnv("plaza");
            var sim = new Sim(null, env0, new SimEvents(), new Rng(5));
            sim.EnvFactory = k => k == env0.Kind ? env0 : LevelWinRateTests.MakeEnv(k);
            sim.CreatePlayer();
            AssertEnters(sim, kind);
        }

        [Fact] public void Fresh_save_enters_later_chapters()
        {
            var hunt = new Sim(null, new ValleyEnv(), new SimEvents(), new Rng(2)); hunt.EnvFactory = k => k == Sim.HuntScene ? new ValleyEnv() : new WorldEnv { Kind = k };
            hunt.CreatePlayer(); AssertEnters(hunt, Sim.HuntKind);                       // 正道第四章
            AssertEnters(RescueBalanceTests.NewSim(2), Sim.RescueKind);                  // 正道第五章
            AssertEnters(GuanxingTests.NewSim(2), Sim.GxKind);                           // 正道第六章
            var e4 = new Sim(null, new ValleyEnv(), new SimEvents(), new Rng(2)); e4.EnvFactory = k => k == Sim.HuntScene ? new ValleyEnv() : new WorldEnv { Kind = k };
            e4.CreatePlayer(); AssertEnters(e4, Sim.Evil4Kind);                          // 邪道第四章
            var e5 = new Sim(null, new CityEnv(), new SimEvents(), new Rng(2)); e5.EnvFactory = k => k == CityPlan.Scene ? new CityEnv() : new WorldEnv { Kind = k };
            e5.CreatePlayer(); e5.StoryE5 = StoryLines.Parse(H.Data("evil5_lines.json")); AssertEnters(e5, Sim.Evil5Kind);      // 邪道第五章
        }

        [Fact] public void Fresh_save_opens_every_tower_floor()
        {
            var p = TowerProgress.Load("");
            Assert.Equal(0, p.Highest);
            for (int n = 1; n <= Sim.TowerFloorCount; n++)
            {
                Assert.True(p.Unlocked(n), "第" + n + "层应默认开放");
                var sim = new Sim(null, null, new RecordingEvents(), new Rng(3)); sim.CreatePlayer();
                sim.TowerSect = "qingyun"; AssertEnters(sim, Sim.TowerPrefix + n);
            }
            Assert.False(p.Unlocked(0)); Assert.False(p.Unlocked(Sim.TowerFloorCount + 1));
        }
    }
}
