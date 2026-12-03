using System.Collections.Generic;
using System.Linq;
using Xunit;
using Qingyun.Core;
namespace Qingyun.Core.Tests
{
    /// <summary>青云心法: 高级(≥4 层)以身合剑三剑齐射; 随身剑近身斩四门最高; 顾长风青云心法 5 层。</summary>
    public class QingyunAdvTests
    {
        static (Sim sim, Actor me, Actor foe) Setup(int qingyunLv)
        {
            var (sim, p, _) = H.World(3); p.Pos = new Vec3(60, 0, 0); sim.UpdateBoxes(p);
            var me = sim.CreateActor(new ActorSpec { Kind = "disciple", Name = "弟子", Team = Team.Player, Realm = 1, HbR = .5f, X = 0, Z = 0, Loadout = Sects.LoadoutOf("qingyun"), Ai = new AiState { Skill = .8f, Want = 10 } });
            Sects.Apply(me, "qingyun"); me.Gongfa = new List<GongfaLv> { new GongfaLv("qingyun", qingyunLv) }; sim.EnsurePools(me); sim.ApplyRealm(me);
            var foe = H.Foe(sim, 0, 20); foe.Hp = foe.MaxHp = 9999;
            sim.UpdateBoxes(me); sim.UpdateBoxes(foe);
            me.Ling = me.MaxLing = 500; me.Lock = foe; me.AimDir = new Vec3(0, 0, 1);
            return (sim, me, foe);
        }

        [Fact]
        public void Advanced_merge_launches_three_swords_at_lock()
        {
            var (sim, me, foe) = Setup(4);
            Assert.True(sim.GongfaAdv(me, "qingyun"));
            Assert.Equal(3, me.Swords.Count);
            Assert.True(sim.StartSwordMerge(me));
            Assert.True(me.MergeT > 0);
            var fly = me.Swords.Where(w => w.State == WState.Fly).ToList();
            Assert.Equal(3, fly.Count);
            Assert.All(fly, w => Assert.Same(foe, w.TgtAct));
            Assert.All(fly, w => Assert.True(w.HomeT > 0));
        }

        [Fact]
        public void Advanced_merge_only_launches_idle_swords()
        {
            var (sim, me, foe) = Setup(5);
            Assert.True(sim.FireSword(me, foe.Chest, foe, null, false));      // 先放出一把
            me.SwordCd = 0;
            Assert.True(sim.StartSwordMerge(me));
            Assert.Equal(3, me.Swords.Count(w => w.State == WState.Fly));
        }

        [Fact]
        public void Non_advanced_merge_launches_no_swords()
        {
            var (sim, me, _) = Setup(3);
            Assert.False(sim.GongfaAdv(me, "qingyun"));
            Assert.True(sim.StartSwordMerge(me));
            Assert.Equal(0, me.Swords.Count(w => w.State == WState.Fly));
        }

        static float SlashDamage(string sect)
        {
            var (sim, p, _) = H.World(5); p.Pos = new Vec3(60, 0, 0); sim.UpdateBoxes(p);
            var me = sim.CreateActor(new ActorSpec { Kind = "disciple", Name = "弟子", Team = Team.Player, Realm = 1, HbR = .5f, X = 0, Z = 0, Loadout = Sects.LoadoutOf(sect), Ai = new AiState { Skill = .8f } });
            Sects.Apply(me, sect); me.Gongfa = new List<GongfaLv>(); sim.EnsurePools(me); sim.ApplyRealm(me);      // 去掉功法加成, 只比门派系数
            var foe = H.Foe(sim, 0, 1.5f); foe.Hp = foe.MaxHp = 9999; foe.Qi = 0;
            sim.UpdateBoxes(me); sim.UpdateBoxes(foe);
            me.SlashTgt = foe; me.SlashDir = new Vec3(0, 0, 1);
            Assert.Equal(1, sim.MeleeResolve(me));
            return 9999 - foe.Hp;
        }

        [Fact]
        public void Qingyun_slash_hits_hardest()
        {
            float qy = SlashDamage("qingyun");
            Assert.True(qy > 0);
            foreach (var s in new[] { "xindeng", "wudu", "fengyu" })
            {
                float d = SlashDamage(s);
                Assert.True(qy > d, $"qingyun {qy} vs {s} {d}");
            }
        }
        // 顾长风青云心法 5 层: 见 EvilPalaceTests.Palace_fight_setup_boss_and_win_after_seizing_treasure(需其私有 PalaceEnv)
    }
}
