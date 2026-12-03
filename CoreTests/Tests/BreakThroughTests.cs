using System;
using Xunit;
using Qingyun.Core;
namespace Qingyun.Core.Tests
{
    /// <summary>破防: 法宝/神通打碎防御法宝后, 余势仍按比例伤人; 普通格挡(没打碎)不伤人。</summary>
    public class BreakThroughTests
    {
        static (Sim sim, Actor p, Actor e, Weapon w) Setup(DefKind kind)
        {
            var (sim, p, _) = H.World(7);
            var e = H.Foe(sim, 0, 20); p.Qi = 0; p.Invuln = 0; p.Pos = Vec3.Zero; sim.UpdateBoxes(p); sim.UpdateBoxes(e);
            var w = e.Swords[0]; w.State = WState.Fly; w.Pos = new Vec3(0, 1.15f, 4); w.Dir = new Vec3(0, 0, -1); w.Speed = 40; w.Life = 30; w.Team = Team.Enemy; w.Dmg = 12; w.AtkPow = 1;
            p.Yaw = 0; p.Input.CamYaw = MathF.PI; p.AimDir = new Vec3(0, 0, 1);
            p.ShieldUp = true; p.DefKind = kind; p.ShieldT = 5; p.Ling = 100;
            sim.UpdateGuardGeometry(p, 1, new Vec3(0, 0, 1), new Vec3(0, 0, 1)); sim.UpdateGuardGeometry(p, 1, new Vec3(0, 0, 1), new Vec3(0, 0, 1));
            return (sim, p, e, w);
        }

        [Fact] public void Sword_breaking_nearly_broken_jade_still_hurts()
        {
            var (sim, p, e, w) = Setup(DefKind.Jade); p.Def.Jade.Dur = .5f; float hp0 = p.Hp;
            sim.ShieldHit(p, w);
            Assert.True(p.Def.Jade.Broken);
            Assert.True(p.Hp < hp0, $"hp0={hp0} hp={p.Hp}");
            Assert.True(p.Hp > hp0 - w.Dmg / p.St.Pow - 1e-3f, "穿透不超过整击伤害");
        }

        [Fact] public void Normal_block_does_not_hurt()
        {
            var (sim, p, e, w) = Setup(DefKind.Jade); float hp0 = p.Hp;
            sim.ShieldHit(p, w);
            Assert.False(p.Def.Jade.Broken);
            Assert.Equal(hp0, p.Hp);
        }

        [Fact] public void Breakthrough_scales_with_remaining_durability()
        {
            var (s1, p1, _, w1) = Setup(DefKind.Jade); p1.Def.Jade.Dur = .2f; float a = p1.Hp; s1.ShieldHit(p1, w1); float d1 = a - p1.Hp;
            var (s2, p2, _, w2) = Setup(DefKind.Jade); p2.Def.Jade.Dur = 2f; float b = p2.Hp; s2.ShieldHit(p2, w2); float d2 = b - p2.Hp;
            Assert.True(d1 > d2 && d2 > 0, $"d1={d1} d2={d2}");
        }

        [Fact] public void Youming_destroying_guard_sword_still_hurts()
        {
            var (sim, p, e, w) = Setup(DefKind.Sword);
            p.ShieldHeld = true; p.Qi = 0; float hp0 = p.Hp;
            e.FyYoumingW = w; w.MaxDur = float.PositiveInfinity; w.Dur = 1; w.Speed = 60; w.Dmg = sim.T.REALMS[e.Realm].Hp * Sim.YoumingDmgK; w.AtkPow = e.St.Pow;
            for (int k = 0; k < 30 && w.State == WState.Fly; k++) { p.ShieldHeld = true; sim.Step(1f / 60); }
            Assert.True(p.Def.Shield.Broken, "随身剑应被幽冥刺毁掉");
            Assert.True(p.Hp < hp0, $"hp0={hp0} hp={p.Hp}");
        }
    }
}
