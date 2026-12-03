using System;
using Qingyun.Core;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>心灯庙招式: 金刚杵(一件, 命中定身+重伤) / 拈花指(远处低伤, 贴身夺法力) / 狮子吼(震伤+定身, 高级心灯录大范围) / 镇心印冷却与伤害。</summary>
    public class XindengMoveTests
    {
        // 玩家套心灯庙; 敌人不带攻击/防御法宝(不会格挡、不耗法力)
        static (Sim sim, Actor p, Actor e) Setup(float ez, int lv = 2)
        {
            var (sim, p, _) = H.World(3);
            Sects.Apply(p, "xindeng", lv); sim.EnsurePools(p); sim.ApplyRealm(p); p.Ling = p.MaxLing;
            var lo = new Loadout { Swords = 0, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false, Pofog = 0 };
            var e = H.Foe(sim, 0, ez, .1f, lo);
            p.Pos = Vec3.Zero; p.Yaw = 0; p.Fly = false; p.OnGround = true; e.Fly = false; e.OnGround = true; e.Pos = new Vec3(0, 0, ez);
            e.Qi = 0; e.Invuln = 0; sim.UpdateBoxes(p); sim.UpdateBoxes(e);
            return (sim, p, e);
        }

        [Fact] public void Xindeng_loadout_has_one_pestle_finger_and_no_blink()
        {
            var L = Sects.LoadoutOf("xindeng");
            Assert.False(L.Blink); Assert.Equal(0, L.Pofog); Assert.True(L.Nianhua); Assert.True(L.Pestle); Assert.Equal(1, L.Swords);
            var (sim, p, _) = Setup(20);      // 玩家原有 3 把飞剑 → 套心灯庙后只剩 1 件金刚杵
            Assert.Single(p.Swords); Assert.True(p.Swords[0].IsPestle); Assert.Equal("金刚杵", p.Swords[0].Name);
            Assert.NotEmpty(p.Beams); Assert.All(p.Beams, w => Assert.True(w.IsFinger));
            Assert.Same(sim.T.Pestle, sim.SwordF(p));
        }

        [Fact] public void Roar_damages_knocks_back_and_roots()
        {
            var (sim, p, e) = Setup(5); var XD = sim.T.XINDENG; float hp0 = e.Hp;
            sim.KeyRoar(p);
            Assert.Equal(XD.ROAR_CD, p.RoarCd);
            Assert.True(e.Hp < hp0, $"hp0={hp0} hp={e.Hp}");
            Assert.True(e.RootT > 0 && e.MoveLockT > 0, "狮子吼应定身");
            Assert.True(e.Kb.Z > 1, "仍有击退");
            // 定身: 走不动(没有击退时位置不变)
            e.Kb = Vec3.Zero; e.Vel = Vec3.Zero; var at = e.Pos;
            sim.MoveActor(e, new Vec3(1, 0, 0), true, .1f);
            Assert.True(MathF.Abs(e.Pos.X - at.X) < 1e-3f, $"定身中移动了 {e.Pos.X - at.X}");
            Assert.False(e.Dashing);
        }

        [Fact] public void Advanced_xindeng_roar_reaches_far()
        {
            var XD = new Tuning().XINDENG; float z = (XD.ROAR_R + XD.ROAR_ADV_R) * .5f;
            var (s1, p1, e1) = Setup(z, 3); float h1 = e1.Hp; s1.KeyRoar(p1);
            Assert.Equal(h1, e1.Hp); Assert.Equal(0, e1.RootT);
            var (s2, p2, e2) = Setup(z, Sim.GongfaAdvLv); float h2 = e2.Hp; s2.KeyRoar(p2);
            Assert.True(s2.GongfaAdv(p2, "xindeng"));
            Assert.True(e2.Hp < h2 && e2.RootT > 0, "高级心灯录: 狮子吼覆盖 ROAR_ADV_R");
        }

        [Fact] public void Seal_cooldown_is_11_and_hit_deals_damage()
        {
            var (sim, p, e) = Setup(10); var XD = sim.T.XINDENG;
            Assert.Equal(11f, XD.SEAL_CD);
            p.Lock = e; sim.KeySeal(p); Assert.Equal(XD.SEAL_CD, p.SealCd);
            float hp0 = e.Hp; sim.SealHit(e, p);
            Assert.True(e.Hp < hp0); Assert.True(e.MoveLockT >= XD.SEAL_LOCK - 1e-3f);
        }

        // 发一指拈花指, 推进到命中; 返回目标法力的减少量
        static float FingerDrain(float dist)
        {
            var (sim, p, e) = Setup(dist); e.Ling = e.MaxLing; float l0 = e.Ling, hp0 = e.Hp;
            Assert.True(sim.FireSword(p, e.Chest, e, null, true));
            bool hit = false;
            for (int k = 0; k < 120 && !hit; k++) { sim.Step(1f / 60); hit = e.Hp < hp0; }
            Assert.True(hit, $"拈花指没打中({dist} 米)");
            return l0 - e.Ling;
        }

        [Fact] public void Finger_drains_mana_only_up_close()
        {
            var XD = new Tuning().XINDENG;
            float near = FingerDrain(2.5f), far = FingerDrain(15f);
            var (_, _, e) = Setup(5);
            Assert.True(near >= e.MaxLing * XD.FINGER_DRAIN * .8f, $"贴身夺法力 {near}");
            Assert.True(far < e.MaxLing * .08f, $"远处不夺法力 {far}");
        }

        [Fact] public void Pestle_hit_roots_and_hits_hard()
        {
            var (sim, p, e) = Setup(8); float hp0 = e.Hp;
            Assert.True(sim.FireSword(p, e.Chest, e, null, false));
            var w = p.Swords[0]; Assert.True(w.IsPestle); float dmg = w.Dmg / e.St.Pow;
            Assert.True(w.Speed >= sim.T.Sword.Speed * p.St.Wspd * 1.4f, "金刚杵全速飞行");
            for (int k = 0; k < 90 && e.RootT <= 0; k++) sim.Step(1f / 60);
            Assert.True(e.RootT > 0, "金刚杵命中应定身");
            Assert.True(hp0 - e.Hp >= dmg * .95f, $"伤害 {hp0 - e.Hp} < {dmg}");
            Assert.True(sim.T.Pestle.Dmg >= sim.T.Sword.Dmg * 1.8f);
        }
    }
}
