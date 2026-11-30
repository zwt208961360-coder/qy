using Xunit;
using Qingyun.Core;
namespace Qingyun.Core.Tests
{
    public class SenseTests
    {
        [Fact] public void Sense_range_grows_with_realm()
        {
            var (sim, p, _) = H.World(); p.Realm = 1; float a = sim.SenseRange(p); p.Realm = 3; float b = sim.SenseRange(p);
            Assert.True(b > a && a > 0);
        }
        [Fact] public void Sense_sees_far_foe_only_within_range()
        {
            var (sim, p, _) = H.World(); sim.Assist = true; p.Realm = 1;
            var near = H.Foe(sim, 0, 20); var far = H.Foe(sim, 0, 300);
            Assert.True(sim.SenseOK(p, near)); Assert.False(sim.SenseOK(p, far));
        }
        static bool Shoot(bool wall)
        {
            var (sim, p, _) = H.World(); var lo = new Loadout { Jade = false, Blink = false, Wave = false, Guard = false, Qi = false };
            var e = H.Foe(sim, 0, 30, .1f, lo); e.Ai.DefP = 0; p.Ling = p.MaxLing; p.Hp = p.MaxHp = 9999; p.Lock = e; sim.Assist = true; sim.UpdateBoxes(p); sim.UpdateBoxes(e);
            if (wall) sim.Env.Colliders.Add(new Collider(0, 15, 3f, -5, 40));
            var w = p.Swords[0]; p.SwordCd = 0; sim.FireSword(p, e.Chest, e, null);
            float maxZ = 0; for (int k = 0; k < 360 && w.State == WState.Fly; k++) { sim.Step(1f / 60); if (w.Pos.Z > maxZ) maxZ = w.Pos.Z; }
            if (maxZ <= 22f) throw new System.Exception("maxZ=" + maxZ + " state=" + w.State + " pos=" + w.Pos + " smart=" + w.Smart + " home=" + w.HomeT);
            return true;      // 飞过了 z=15 处的石柱, 到达目标附近
        }
        [Fact] public void Control_sword_hits_without_collider() { Assert.True(Shoot(false)); }
        [Fact] public void Smart_sword_detours_around_collider() { Assert.True(Shoot(true)); }
    }
}
