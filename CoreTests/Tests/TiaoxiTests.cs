using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>青云调息: 取代聚云, 原地不动, 回蓝/真气加快, 少量回血。</summary>
    public class TiaoxiTests
    {
        static (Sim sim, Actor me) Setup(string sect)
        {
            var (sim, p, _) = H.World(3); p.Pos = new Vec3(200, 0, 200);
            var me = sim.CreateActor(new ActorSpec { Kind = "disciple", Name = "弟子", Team = Team.Player, Realm = 1, HbR = .5f, X = 0, Z = 0, Loadout = Sects.LoadoutOf(sect), Ai = new AiState { Skill = .8f } });
            Sects.Apply(me, sect); sim.EnsurePools(me); H.Foe(sim, 300, 300);
            return (sim, me);
        }

        [Fact] public void Qingyun_x_is_tiaoxi_not_mist()
        {
            var (sim, me) = Setup("qingyun");
            Assert.True(sim.UsesTiaoxi(me)); Assert.True(me.Loadout.Mist);
            Assert.True(sim.CastMist(me));
            Assert.True(me.TiaoxiT > 0); Assert.Equal(0, sim.MistN);
            var (sim2, evil) = Setup("wudu");
            Assert.False(sim2.UsesTiaoxi(evil));
        }

        [Fact] public void Tiaoxi_roots_and_regens_faster()
        {
            var (simA, a) = Setup("qingyun"); var (simB, b) = Setup("qingyun");
            foreach (var x in new[] { a, b }) { x.Ling = x.MaxLing * .2f; x.Hp = x.MaxHp * .5f; x.Qi = x.MaxQi; }      // 真气满: 避免 AI 把法力转成真气干扰对比
            b.MistCd = 999;      // 对照组不许调息
            simA.CastTiaoxi(a);
            var p0 = a.Pos;
            for (int i = 0; i < 120; i++) { a.Mv = new Vec3(1, 0, 0); simA.Step(1 / 60f); simB.Step(1 / 60f); }
            Assert.True(Sim.FlatDist(p0, a.Pos) < .2f, "rooted");
            Assert.True(a.Ling > b.Ling + a.MaxLing * .1f, $"ling a={a.Ling} b={b.Ling} max={a.MaxLing} dash={a.Dashing} lock={a.ManaLock} fly={a.Fly} sense={a.Ai?.Sense} t={a.TiaoxiT} mode={simA.Mode}");
            Assert.True(a.Hp > b.Hp + a.MaxHp * .02f, $"hp a={a.Hp} b={b.Hp}");

        }
    }
}
