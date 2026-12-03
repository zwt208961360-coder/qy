using Xunit;
using Qingyun.Core;
namespace Qingyun.Core.Tests
{
    /// <summary>战术遁法(AiBrain.Blink.cs): 截击逃敌 / 扑向法力枯竭之敌 / 横闪蓄力重招 / 法力不足不遁。</summary>
    public class AiBlinkTests
    {
        static (Sim sim, Actor me, Actor foe) Setup(float foeZ = 40)
        {
            var (sim, p, _) = H.World(5); p.Pos = new Vec3(80, 0, -60);
            var me = sim.CreateActor(new ActorSpec { Kind = "disciple", Name = "弟子", Team = Team.Player, Realm = 1, HbR = .5f, X = 0, Z = 20, Loadout = Sects.LoadoutOf("qingyun"), Ai = new AiState { Skill = .8f, Want = 10 } });
            Sects.Apply(me, "qingyun"); sim.EnsurePools(me);
            var foe = H.Foe(sim, 0, foeZ); foe.Hp = foe.MaxHp = 9999;
            foe.Ai.Tactic = 3; foe.Ai.TacticT = 999;      // 不出手, 只当靶子
            return (sim, me, foe);
        }

        /// <summary>跑 secs 秒; 每帧钉住敌人(位置按 vel 推进)并调用 pin; 返回期间观察到的遁法用途位掩码(1&lt;&lt;mode)。</summary>
        static int Run(Sim sim, Actor me, Actor foe, float secs, Vec3 vel, System.Action pin = null)
        {
            var at = foe.Pos; int seen = 0; float dt = 1f / 60;
            for (int k = 0; k < (int)(secs * 60); k++)
            {
                at += vel * dt; foe.Pos = at; foe.Vel = vel; sim.UpdateBoxes(foe);
                pin?.Invoke();
                sim.Step(dt);
                if (me.MergeT > 0 && me.Ai.TbMode != 0) seen |= 1 << me.Ai.TbMode;
            }
            return seen;
        }

        [Fact]
        public void Blinks_to_intercept_fast_fleeing_target()
        {
            var (sim, me, foe) = Setup();
            float d0 = Sim.FlatDist(me.Pos, foe.Pos);
            int seen = Run(sim, me, foe, 2.5f, new Vec3(0, 0, 9f));
            Assert.True((seen & (1 << 1)) != 0, $"no intercept blink seen={seen} ling={me.Ling}");
            Assert.True(Sim.FlatDist(me.Pos, foe.Pos) < d0, $"d0={d0} d={Sim.FlatDist(me.Pos, foe.Pos)}");
        }

        [Fact]
        public void Blinks_in_on_dry_target()
        {
            var (sim, me, foe) = Setup();
            int seen = Run(sim, me, foe, 2.5f, Vec3.Zero, () => { foe.Dry = true; foe.Ling = 0; });
            Assert.True((seen & (1 << 2)) != 0, $"no brawl blink seen={seen}");
            Assert.True(Sim.FlatDist(me.Pos, foe.Pos) < 8f, "d=" + Sim.FlatDist(me.Pos, foe.Pos));
        }

        [Fact]
        public void Dodges_sideways_from_charging_attacker()
        {
            var (sim, me, foe) = Setup();
            float x0 = me.Pos.X;
            int seen = Run(sim, me, foe, 1.5f, Vec3.Zero, () =>
            {
                foe.SkillChargeHeld = foe.SkillChargeArmed = foe.SkillChargePaid = true; foe.SkillChargeT = 1f;
                foe.AimDir = (me.Chest - foe.Chest).Normalized();
            });
            Assert.True((seen & (1 << 3)) != 0, $"no dodge blink seen={seen}");
            Assert.True(System.MathF.Abs(me.Pos.X - x0) > 3f, $"lateral x0={x0} x={me.Pos.X}");
        }

        [Fact]
        public void No_blink_when_low_mana()
        {
            var (sim, me, foe) = Setup();
            bool merged = false;
            Run(sim, me, foe, 2.5f, new Vec3(0, 0, 9f), () => { me.Ling = Sim.MergeCost + 5; if (me.MergeT > 0) merged = true; });
            Assert.False(merged, "should keep mana reserve");
            Assert.Equal(0, me.Ai.TbMode);
        }
    }
}
