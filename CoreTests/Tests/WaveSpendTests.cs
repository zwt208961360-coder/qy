using System;
using System.Linq;
using Qingyun.Core;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>掌风 / 剑气穿人要花力道(Sim.WaveSpend): 一掌在凡人堆里只打倒力道够打倒的几个; 打不倒的人挡下整股掌风; 自己人不挨。</summary>
    public class WaveSpendTests
    {
        readonly ITestOutputHelper _o; public WaveSpendTests(ITestOutputHelper o) { _o = o; }

        static (Sim sim, Actor p) Caster(string sect)
        {
            var (sim, p, _) = H.World(1);
            Sects.Apply(p, sect); p.Realm = 2; sim.EnsurePools(p); sim.CalcStats(p); p.Loadout.Palm = true; p.Loadout.Wave = true;
            p.Pos = new Vec3(0, 0, 0); p.Yaw = 0; p.AimDir = new Vec3(0, 0, 1); p.Fly = false; p.OnGround = true; sim.UpdateBoxes(p);
            p.Hp = p.MaxHp; p.Ling = p.MaxLing; p.Qi = p.MaxQi;
            return (sim, p);
        }

        static void Fly(Sim sim, Actor p, System.Collections.Generic.List<Actor> pin, float sec = 4)
        {
            for (int i = 0; i < 30 * sec; i++)
            {
                foreach (var a in pin) if (!a.Dead) a.Vel = Vec3.Zero;
                p.Pos = Vec3.Zero; p.Vel = Vec3.Zero; sim.Step(1 / 30f);
            }
        }

        [Theory]
        [InlineData("qingyun", true)]
        [InlineData("wudu", true)]
        [InlineData("fengyu", true)]
        [InlineData("xindeng", true)]
        [InlineData("qingyun", false)]
        public void Palm_into_a_mortal_block_fells_only_what_its_force_can_and_spares_allies(string sect, bool palm)
        {
            var (sim, p) = Caster(sect);
            var M = new MortalArmy();
            // 敌方 5 列 × 4 排挤在 z=10..16, 友方在敌阵两旁和后面
            for (int r = 0; r < 4; r++) for (int c = 0; c < 5; c++) sim.MortalSpawn(M, GuanxingPlan.Role.Spear, false, Team.Enemy, "e", -2 + c, 0, 10 + r * 2, 0);
            foreach (var (x, z) in new[] { (-5f, 12f), (5f, 12f), (0f, 20f), (-1f, 22f), (1f, 22f), (-4f, 14f), (4f, 14f) })
                sim.MortalSpawn(M, GuanxingPlan.Role.Spear, true, Team.Player, "a", x, 0, z, 0);
            var all = M.Units.Select(u => u.A).ToList();
            var hp0 = all.ToDictionary(a => a, a => a.Hp);
            var tgt = all.First(a => a.Team == Team.Enemy);
            Assert.True(sim.FireWave(p, tgt.Chest, tgt, palm));
            var w = (palm ? p.Palms : p.Waves).First(x => x.State == WState.Fly); float dmg = w.Dmg;
            Fly(sim, p, all);
            int dead = all.Count(a => a.Team == Team.Enemy && a.Dead), most = (int)MathF.Ceiling(dmg / tgt.MaxHp);
            _o.WriteLine($"[{sect} palm={palm}] dmg={dmg:F1} mortalHp={tgt.MaxHp} dead={dead} (力道最多够 {most} 个)");
            Assert.InRange(dead, 2, most);
            Assert.All(all.Where(a => a.Team == Team.Player), a => Assert.Equal(hp0[a], a.Hp));
        }

        /// <summary>打不倒的人, 掌风照旧穿过去、力道不减(修士斗法不变); 打倒的人吃掉他那份力道, 后面的人挨的就少。</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Palm_passes_a_foe_who_stands_but_spends_force_on_one_it_fells(bool frontFalls)
        {
            var (sim, p) = Caster("qingyun");
            var front = H.Foe(sim, 0, 10); var back = H.Foe(sim, 0, 13);
            foreach (var f in new[] { front, back }) { f.MaxHp = f.Hp = 9999; f.Qi = f.MaxQi = 0; f.Stagger = 99; f.Team = Team.Enemy; sim.UpdateBoxes(f); }
            Assert.True(sim.FireWave(p, front.Chest, front, true));
            var w = p.Palms.First(x => x.State == WState.Fly); float full = w.Dmg * sim.RealmDmgK(p, back) / back.St.Pow;
            if (frontFalls) front.Hp = full * .6f;      // 前面这人只剩这一掌的六成血: 打倒他用掉六成力道
            Fly(sim, p, new System.Collections.Generic.List<Actor> { front, back }, 2);
            Assert.Equal(frontFalls, front.Dead);
            float got = 9999 - back.Hp;
            _o.WriteLine($"front fell={front.Dead} back took {got:F1} of {full:F1}");
            if (frontFalls) Assert.InRange(got, full * .35f, full * .45f);
            else Assert.InRange(got, full * .95f, full * 1.05f);
        }
    }
}
