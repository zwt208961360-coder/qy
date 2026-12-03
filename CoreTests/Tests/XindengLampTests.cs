using System;
using Qingyun.Core;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>心灯灵光: 未毁心灯周围的正道回复加快(法力 ×LAMP_LING_K, +LAMP_HP 气血/秒, +LAMP_QI 真气/秒)。</summary>
    public class XindengLampTests
    {
        static (Sim sim, Actor p) TempleWorld()
        {
            var env = new WorldEnv { Kind = "ling_temple", AirOnly = false, Structures = TemplePlan.Build() };
            var sim = new Sim(null, env, new RecordingEvents(), new Rng(1));
            var p = sim.CreatePlayer(); sim.Mode = GameMode.Fight; sim.Ready = 0; p.Evil = false; p.Fly = false; p.OnGround = true;
            return (sim, p);
        }

        // 一次 dt 的回复量(法力 / 气血 / 真气)
        static (float ling, float hp, float qi) Regen(Sim sim, Actor p, float x, float z, float dt = .1f)
        {
            p.Pos = new Vec3(x, p.Pos.Y, z); p.Ling = p.MaxLing * .5f; p.Hp = p.MaxHp * .5f; p.Qi = p.MaxQi * .5f;
            p.Dry = false; p.ManaLock = 0; p.InMist = null;
            float l0 = p.Ling, h0 = p.Hp, q0 = p.Qi;
            sim.UpdateActorCommon(p, dt);
            return (p.Ling - l0, p.Hp - h0, p.Qi - q0);
        }

        [Fact] public void Righteous_regen_faster_near_intact_heart_lamp()
        {
            var (sim, p) = TempleWorld(); var XD = sim.T.XINDENG; var L = sim.HeartLamp;
            Assert.NotNull(L); Assert.Equal(StructureKind.Lamp, L.Kind);
            float lx = TemplePlan.LampPos.X, lz = TemplePlan.LampPos.Z, dt = .1f;

            var far = Regen(sim, p, lx, lz + XD.LAMP_R + 20, dt); Assert.False(p.InLampAura);
            var near = Regen(sim, p, lx + 3, lz + 3, dt); Assert.True(p.InLampAura);
            Assert.Equal(far.ling * XD.LAMP_LING_K, near.ling, 3);
            Assert.Equal(far.hp + p.MaxHp * XD.LAMP_HP * dt, near.hp, 3);
            Assert.Equal(far.qi + p.MaxQi * XD.LAMP_QI * dt, near.qi, 3);

            // 邪道不受益
            p.Evil = true; var evil = Regen(sim, p, lx + 3, lz + 3, dt); Assert.False(p.InLampAura);
            Assert.Equal(far.hp, evil.hp, 3); Assert.Equal(far.qi, evil.qi, 3);
            p.Evil = false;

            // 心灯被毁 → 灵光消失
            L.State = StructState.Destroyed;
            var broken = Regen(sim, p, lx + 3, lz + 3, dt); Assert.False(p.InLampAura);
            Assert.Equal(far.ling, broken.ling, 3); Assert.Equal(far.hp, broken.hp, 3); Assert.Equal(far.qi, broken.qi, 3);
        }

        [Fact] public void No_heart_lamp_no_aura()
        {
            var ev = new RecordingEvents(); var sim = new Sim(null, null, ev, new Rng(1));
            var p = sim.CreatePlayer(); Assert.Null(sim.HeartLamp);
            sim.UpdateActorCommon(p, .1f); Assert.False(p.InLampAura);
        }
    }
}
