using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>X 键门派分流: 心灯庙禅定罩 / 风雨楼蛰伏。</summary>
    public class XSkillTests
    {
        static (Sim sim, Actor me) Setup(string sect, int realm = 1)
        {
            var (sim, p, _) = H.World(3); p.Pos = new Vec3(200, 0, 200);
            var me = sim.CreateActor(new ActorSpec { Kind = "disciple", Name = "弟子", Team = Team.Player, Realm = realm, HbR = .5f, X = 0, Z = 0, Loadout = Sects.LoadoutOf(sect), Ai = new AiState { Skill = .8f } });
            Sects.Apply(me, sect); sim.EnsurePools(me); H.Foe(sim, 300, 300);
            return (sim, me);
        }

        [Fact] public void XSkill_by_sect()
        {
            Assert.Equal(1, Setup("qingyun").Item1.XSkill(Setup("qingyun").me));
            var (s2, m2) = Setup("xindeng"); Assert.Equal(2, s2.XSkill(m2)); Assert.True(m2.Loadout.Mist);
            var (s3, m3) = Setup("fengyu"); Assert.Equal(3, s3.XSkill(m3));
            var (s4, m4) = Setup("wudu"); Assert.Equal(0, s4.XSkill(m4));
        }

        [Fact] public void Chanding_bubble_absorbs_ally_damage_then_breaks()
        {
            var (sim, me) = Setup("xindeng");
            var ally = sim.Player; ally.Pos = me.Pos + new Vec3(2, 0, 0); sim.UpdateBoxes(ally); sim.UpdateBoxes(me);
            float ling = me.Ling;
            Assert.True(sim.CastMist(me));
            Assert.Equal(ling, me.Ling); Assert.Equal(Sim.ChandingCd, me.MistCd); Assert.Equal(0, sim.MistN);
            var b = System.Array.Find(sim.Bubbles, x => x.On); Assert.NotNull(b);
            Assert.Equal(me.MaxHp * Sim.ChandingHpK, b.MaxHp, 3);
            ally.Qi = 0; float hp0 = ally.Hp;
            sim.HurtActor(ally, 5, me.Chest + new Vec3(5, 0, 0));
            Assert.Equal(hp0, ally.Hp); Assert.Equal(b.MaxHp - 5, b.Hp, 3);
            // 罩外友军不受保护
            var far = H.Foe(sim, 150, 150); far.Team = Team.Player; sim.UpdateBoxes(far); far.Qi = 0; float fh = far.Hp;
            sim.HurtActor(far, 3, far.Chest); Assert.True(far.Hp < fh);
            // 打穿: 余伤落到气血上
            float big = b.Hp + 4; ally.Invuln = 0;
            sim.HurtActor(ally, big, me.Chest);
            Assert.False(b.On); Assert.Equal(hp0 - 4, ally.Hp, 2);
        }

        [Fact] public void Chanding_bubble_expires()
        {
            var (sim, me) = Setup("xindeng");
            Assert.True(sim.CastChanding(me));
            for (int i = 0; i < (int)((Sim.ChandingDur + .5f) * 60); i++) sim.Step(1 / 60f);
            Assert.DoesNotContain(sim.Bubbles, x => x.On && x.Owner == me);
        }

        [Fact] public void Zhefu_blocks_lock_up_to_one_realm_higher()
        {
            var (sim, me) = Setup("fengyu", 1);
            var P = sim.Player; me.Team = Team.Enemy; sim.Assist = true;
            P.Pos = me.Pos + new Vec3(6, 0, 0); sim.UpdateBoxes(P); sim.UpdateBoxes(me);
            P.Realm = 1; Assert.True(sim.LockValid(P, me));
            P.Lock = me;
            Assert.True(sim.CastMist(me)); Assert.True(me.ZhefuT > 0);
            Assert.Null(P.Lock);
            Assert.False(sim.LockValid(P, me));
            P.Realm = 2; Assert.False(sim.LockValid(P, me));
            P.Realm = 3; Assert.True(sim.LockValid(P, me));
            me.ZhefuT = 0; P.Realm = 1; Assert.True(sim.LockValid(P, me));
        }

        [Fact] public void Zhefu_speeds_movement()
        {
            var (simA, a) = Setup("fengyu"); var (simB, b) = Setup("fengyu");
            a.ZhefuT = 99; var pa = a.Pos; var pb = b.Pos;
            for (int i = 0; i < 60; i++) { simA.MoveActor(a, new Vec3(1, 0, 0), false, 1 / 60f); simB.MoveActor(b, new Vec3(1, 0, 0), false, 1 / 60f); }
            float da = Sim.FlatDist(pa, a.Pos), db = Sim.FlatDist(pb, b.Pos);
            Assert.True(da > db * 1.3f, $"a={da} b={db}");
        }
    }
}
