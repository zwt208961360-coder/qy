using Xunit;
using Qingyun.Core;
namespace Qingyun.Core.Tests
{
    /// <summary>幽冥刺: 追踪神识锁定目标(限速转向); 高级听雨诀: 护体真气随刺射出并作为额外伤害。</summary>
    public class YoumingAdvTests
    {
        static (Sim sim, Actor p, Actor foe) Setup(int tingyuLv, float fx, float fz)
        {
            var (sim, p, _) = H.World(3);
            p.Loadout = Sects.LoadoutOf("fengyu");
            p.Gongfa.Clear(); p.Gongfa.Add(new GongfaLv("tingyu", tingyuLv)); p.Gongfa.Add(new GongfaLv("guanwei", 3)); sim.CalcStats(p);
            p.Fly = true; p.OnGround = false; p.Pos = new Vec3(0, 20, 0); p.Vel = Vec3.Zero; sim.UpdateBoxes(p);
            p.Ling = p.MaxLing; p.Qi = p.MaxQi; sim.Assist = true;
            var foe = H.Foe(sim, fx, fz); foe.Fly = true; foe.OnGround = false; foe.Pos = new Vec3(fx, 20, fz); sim.UpdateBoxes(foe);
            foe.Hp = foe.MaxHp = 9999; foe.Qi = 0;
            p.YoumingSt = 2; p.YoumingT = 0;      // 已蓄满悬浮
            return (sim, p, foe);
        }

        static void Pin(Sim sim, Actor p, Actor foe, Vec3 foePos, Vec3 foeVel, bool locked)
        {
            p.Pos = new Vec3(0, 20, 0); p.Vel = Vec3.Zero; p.Ling = p.MaxLing; sim.UpdateBoxes(p);
            foe.Pos = foePos; foe.Vel = foeVel; foe.ShieldUp = false; foe.ShieldCd = 9; foe.Qi = 0; sim.UpdateBoxes(foe);
            if (locked) p.Lock = foe; else p.Lock = null;
        }

        /// <summary>目标横移 12 米/秒, 0.3 秒后刺与目标的横向偏差。</summary>
        static (float lateralGap, float dirX) Chase(bool locked)
        {
            var (sim, p, foe) = Setup(1, 0, 45);
            Vec3 vel = new Vec3(12, 0, 0), fp = foe.Pos;
            Pin(sim, p, foe, fp, vel, locked);
            Assert.True(sim.FireYouming(p, foe.Chest));
            var w = p.FyYoumingW; Assert.NotNull(w);
            for (int k = 0; k < 18; k++)
            {
                fp = fp + vel * (1f / 60);
                Pin(sim, p, foe, fp, vel, locked);
                sim.Step(1f / 60);
                Assert.True(w.State == WState.Fly, "youming ended early at step " + k);
            }
            return (foe.Chest.X - w.Pos.X, w.Dir.X);
        }

        [Fact]
        public void Fired_youming_curves_toward_locked_moving_target()
        {
            var (gapLocked, dirLocked) = Chase(true);
            var (gapFree, dirFree) = Chase(false);
            Assert.True(dirLocked > .05f, $"locked dir.X={dirLocked}");
            Assert.True(System.MathF.Abs(dirFree) < .02f, $"unlocked should fly straight, dir.X={dirFree}");
            Assert.True(gapLocked < gapFree - .3f, $"locked gap={gapLocked} free gap={gapFree}");
        }

        [Fact]
        public void Turn_rate_is_limited()
        {
            var (sim, p, foe) = Setup(1, 0, 45);
            Pin(sim, p, foe, foe.Pos, Vec3.Zero, true);
            Assert.True(sim.FireYouming(p, new Vec3(40, 20, 45)));      // 故意偏 ~43°
            var w = p.FyYoumingW; Vec3 d0 = w.Dir;
            Pin(sim, p, foe, foe.Pos, Vec3.Zero, true); sim.Step(1f / 60);
            float turned = System.MathF.Acos(System.Math.Clamp(d0.Dot(w.Dir), -1f, 1f));
            Assert.True(turned > 0 && turned <= Sim.YoumingTurn / 60f + 1e-3f, "turned=" + turned);
        }

        static (float hpLoss, float qiFired, float qiAfter) Shoot(int tingyuLv)
        {
            var (sim, p, foe) = Setup(tingyuLv, 0, 20);
            Vec3 fp = foe.Pos;
            Pin(sim, p, foe, fp, Vec3.Zero, false);
            float qi0 = p.Qi; Assert.True(qi0 > 0, "player MaxQi should be > 0");
            Assert.True(sim.FireYouming(p, foe.Chest));
            float qiAfter = p.Qi, fired = p.FyYoumingQi;
            Assert.Equal(qi0 - qiAfter, fired, 3);
            float hp0 = foe.Hp;
            for (int k = 0; k < 60 && p.FyYoumingW != null && p.FyYoumingW.State == WState.Fly; k++) { Pin(sim, p, foe, fp, Vec3.Zero, false); sim.Step(1f / 60); }
            Assert.Equal(0f, p.FyYoumingQi);
            return (hp0 - foe.Hp, fired, qiAfter);
        }

        [Fact]
        public void Advanced_tingyu_fires_qi_with_youming_and_adds_it_to_damage()
        {
            var adv = Shoot(Sim.GongfaAdvLv);
            var basic = Shoot(1);
            Assert.Equal(0f, adv.qiAfter);
            Assert.True(adv.qiFired > 0, "qiFired=" + adv.qiFired);
            Assert.Equal(0f, basic.qiFired);
            Assert.True(basic.qiAfter > 0, "non-advanced keeps qi: " + basic.qiAfter);
            Assert.True(basic.hpLoss > 0, "basic hit hp loss=" + basic.hpLoss);
            Assert.Equal(basic.hpLoss + adv.qiFired, adv.hpLoss, 1);
        }
    }
}
