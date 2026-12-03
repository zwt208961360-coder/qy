using Xunit;
using Qingyun.Core;
namespace Qingyun.Core.Tests
{
    /// <summary>破幽冥刺: 青云/心灯庙 AI 看见风雨楼起手幽冥刺后贴身缠斗。</summary>
    public class AntiYoumingTests
    {
        static (Sim sim, Actor me, Actor fy) Setup(string sect)
        {
            var (sim, p, _) = H.World(3); p.Pos = new Vec3(60, 0, 0);
            var me = sim.CreateActor(new ActorSpec { Kind = "disciple", Name = "弟子", Team = Team.Player, Realm = 1, HbR = .5f, X = 0, Z = 20, Loadout = Sects.LoadoutOf(sect), Ai = new AiState { Skill = .8f, Want = 10 } });
            Sects.Apply(me, sect); sim.EnsurePools(me);
            var fy = sim.CreateActor(new ActorSpec { Kind = "fengyu", Name = "风雨楼", Team = Team.Enemy, Realm = 1, HbR = .5f, X = 0, Z = 40, Loadout = Sects.LoadoutOf("fengyu"), Ai = new AiState { Skill = .7f } });
            Sects.Apply(fy, "fengyu"); sim.EnsurePools(fy); fy.Hp = fy.MaxHp = 9999;
            return (sim, me, fy);
        }
        /// <param name="fired">false = 钉住一直蓄力; true = 刚放完(冷却中、法力见底)。</param>
        static float Run(Sim sim, Actor me, Actor fy, float secs, bool fired = false)
        {
            var at = fy.Pos;
            for (int k = 0; k < (int)(secs * 60); k++)
            {
                if (fired) { fy.YoumingSt = 0; fy.YoumingCd = Sim.YoumingCooldown - .5f; }
                else { fy.YoumingSt = 1; fy.YoumingT = 0; }
                fy.Pos = at; fy.Vel = Vec3.Zero; sim.UpdateBoxes(fy);
                sim.Step(1f / 60);
            }
            return Sim.FlatDist(me.Pos, fy.Pos);
        }

        [Theory]
        [InlineData("qingyun")]
        [InlineData("xindeng")]
        public void Righteous_ai_flees_charge_then_closes_in_after_fire(string sect)
        {
            var (sim, me, fy) = Setup(sect);
            float d0 = Sim.FlatDist(me.Pos, fy.Pos);
            float d1 = Run(sim, me, fy, 2f);
            Assert.True(me.Ai.AntiYoumingFlee, $"should flee while charging T={me.Ai.AntiYoumingT} flee={me.Ai.AntiYoumingFlee} d1={d1} merge={me.MergeT} ling={me.Ling}/{me.MaxLing} pos={me.Pos}");
            Assert.True(d1 > d0 + 3f, $"flee: d0={d0} d1={d1}");
            float d2 = Run(sim, me, fy, 7f, fired: true);
            Assert.False(me.Ai.AntiYoumingFlee);
            Assert.True(d2 <= 7f, $"punish: d1={d1} d2={d2}");
        }

        [Fact]
        public void Evil_ai_ignores_youming()
        {
            var (sim, me, fy) = Setup("wudu");
            Run(sim, me, fy, 1f);
            Assert.Equal(0f, me.Ai.AntiYoumingT);
        }

        [Fact]
        public void Player_retreat_order_wins()
        {
            var (sim, me, fy) = Setup("qingyun");
            me.Ai.Tactic = 2; me.Ai.TacticT = 10;
            float d = Run(sim, me, fy, 2f);
            Assert.Equal(0f, me.Ai.AntiYoumingT); Assert.True(d > 15f, "d=" + d);
        }
    }
}
