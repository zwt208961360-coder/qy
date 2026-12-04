using System.Collections.Generic;
using Xunit;
using Qingyun.Core;
namespace Qingyun.Core.Tests
{
    /// <summary>高级雾都心法(≥4 层): 破雾掌范围×AdvR、破雾命中半径×AdvR/射程×AdvRange, 二者威力×AdvDmg。</summary>
    public class WuduAdvTests
    {
        static (Sim sim, Actor me, Actor foe) Setup(int wuduLv, float fx, float fz)
        {
            var (sim, me, _) = H.World(3);
            Sects.Apply(me, "wudu"); me.Gongfa = new List<GongfaLv> { new GongfaLv("wudu", wuduLv) }; sim.EnsurePools(me); sim.ApplyRealm(me);
            me.Pos = new Vec3(0, 0, 0); me.Yaw = 0; sim.UpdateBoxes(me);
            var foe = H.Foe(sim, fx, fz); foe.Hp = foe.MaxHp = 9999; foe.Qi = 0; foe.Stagger = 99;
            sim.UpdateBoxes(foe);
            me.Ling = me.MaxLing = 500; me.Lock = null;
            return (sim, me, foe);
        }

        static float Shoot(int wuduLv, bool palm, float fx, float fz)
        {
            var (sim, me, foe) = Setup(wuduLv, fx, fz);
            Vec3 aim = me.Chest + new Vec3(0, 0, 60);      // 正前方直射, 不追踪
            Assert.True(palm ? sim.FireWave(me, aim, null, true) : sim.FireSword(me, aim, null, null, true));
            for (int i = 0; i < 240; i++) { foe.Stagger = 99; foe.Pos.X = fx; foe.Pos.Z = fz; sim.UpdateBoxes(foe); sim.Step(1f / 60); }
            return 9999 - foe.Hp;
        }

        [Fact]
        public void Advanced_palm_wider_and_stronger()
        {
            Assert.True(Shoot(3, true, 6, 15) <= 0, "normal palm should miss at lateral 6m");
            Assert.True(Shoot(4, true, 6, 15) > 0, "advanced palm should hit at lateral 6m");
            float n = Shoot(3, true, 0, 15), a = Shoot(4, true, 0, 15);
            Assert.True(n > 0 && a >= n * 1.7f, $"palm dmg normal {n} adv {a}");
        }

        [Fact]
        public void Advanced_pofog_wider_longer_and_stronger()
        {
            Assert.True(Shoot(3, false, 1.5f, 15) <= 0, "normal pofog should miss at lateral 1.5m");
            Assert.True(Shoot(4, false, 1.5f, 15) > 0, "advanced pofog should hit at lateral 1.5m");
            float far = Tuning.Default().MISC.SWORD_RANGE * 1.25f;      // 普通破雾飞 SWORD_RANGE(60 米), 高级 ×AdvRange(1.5 → 90 米): 75 米处一个够不着一个够得着
            Assert.True(Shoot(3, false, 0, far) <= 0, $"normal pofog should run out of range at {far}m");
            Assert.True(Shoot(4, false, 0, far) > 0, $"advanced pofog should reach {far}m");
            float n = Shoot(3, false, 0, 15), a = Shoot(4, false, 0, 15);
            Assert.True(n > 0 && a >= n * 1.7f, $"pofog dmg normal {n} adv {a}");
        }
    }
}
