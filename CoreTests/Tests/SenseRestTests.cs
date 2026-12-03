using Xunit;
using Qingyun.Core;
namespace Qingyun.Core.Tests
{
    /// <summary>收神识回蓝: AI 法力见底且附近无敌 → 关神识退开回蓝, 回到 70% 再开神识。</summary>
    public class SenseRestTests
    {
        static (Sim sim, Actor me) Setup(bool noRest)
        {
            var (sim, p, _) = H.World(5); p.Pos = new Vec3(0, 0, 60);
            var me = sim.CreateActor(new ActorSpec { Kind = "foe", Name = "敌", Team = Team.Enemy, Realm = 1, HbR = .5f, X = 0, Z = 0, Loadout = new Loadout(), Ai = new AiState { Skill = .8f, Sense = true, Want = 10, NoSenseRest = noRest } });
            me.Ling = me.MaxLing * .15f;
            return (sim, me);
        }

        [Fact]
        public void Low_mana_ai_drops_sense_regens_faster_then_reengages()
        {
            var (sim, me) = Setup(false);
            var (sim2, me2) = Setup(true);
            sim.Run(.5f); sim2.Run(.5f);
            Assert.True(me.Ai.SenseRest, $"should rest ling={me.Ling}/{me.MaxLing}");
            Assert.Null(me.Lock); Assert.False(sim.SenseOn(me));
            Assert.False(me2.Ai.SenseRest); Assert.True(sim2.SenseOn(me2));
            float a0 = me.Ling, b0 = me2.Ling;
            sim.Run(3f); sim2.Run(3f);
            float ga = me.Ling - a0, gb = me2.Ling - b0;
            Assert.True(ga > gb + 2f, $"rest gain {ga} vs sense-on gain {gb}");
            for (int k = 0; k < 40 * 60 && me.Ling < me.MaxLing * AiBrain.RestHigh; k++) sim.Step(1f / 60);
            sim.Run(.1f);
            Assert.False(me.Ai.SenseRest, $"should re-engage ling={me.Ling}/{me.MaxLing}");
            Assert.True(sim.SenseOn(me));
        }

        [Fact]
        public void No_rest_when_enemy_close()
        {
            var (sim, me) = Setup(false);
            sim.Player.Pos = new Vec3(0, 0, 12);
            sim.Run(.5f);
            Assert.False(me.Ai.SenseRest);
        }
    }
}
