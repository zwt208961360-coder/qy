using Xunit;
using Qingyun.Core;
namespace Qingyun.Core.Tests
{
    [Collection("BloodFormationSerial")]      // 第三章废城用 TownPlan 静态表, 必须与其他废城测试串行
    public class WaveTests
    {
        static (Sim sim, Actor p) Ch3()
        {
            var (sim, p, _) = H.World(); sim.StartFight("town_blood_pit"); sim.Ready = 0; p.Ling = p.MaxLing; return (sim, p);
        }
        [Fact] public void Wave_fires_in_chapter3_fight()
        {
            var (sim, p) = Ch3(); Assert.True(p.Loadout.Wave); Assert.True(p.Waves.Count > 0);
            sim.KeyWave(p); Assert.Contains(p.Waves, w => w.State == WState.Fly);
        }
        [Fact] public void Wave_not_queued_behind_incoming_sword_when_sense_on()
        {
            var (sim, p) = Ch3(); sim.Assist = true; p.NThr = 1; p.Threats.Clear();
            sim.KeyWave(p); Assert.Null(p.Q);
        }
        [Fact] public void Charged_wave_release_fires_big_wave_not_pofog()
        {
            var (sim, p) = Ch3(); p.Loadout.Pofog = 0;
            sim.BeginSkillCharge(p, false); for (int i = 0; i < 90; i++) sim.Step(1f / 60);
            sim.ReleaseSkillCharge(p, false);
            var w = p.Waves.Find(x => x.State == WState.Fly); Assert.NotNull(w); Assert.True(w.VisualScale > 1.05f);
        }
    }
}
namespace Qingyun.Core.Tests
{
    [Collection("BloodFormationSerial")]
    public class EdgeThoughtTests
    {
        [Fact] public void Chapter3_edge_says_protect_mortals_once()
        {
            var (sim, p, ev) = H.World(); sim.StartFight("town_blood_pit"); sim.Ready = 0; ev.Clear();
            p.Pos = new Vec3(0, 0, 185); sim.Step(1f / 60); sim.Step(1f / 60);
            Assert.Single(ev.Barks.FindAll(b => b.Contains("保护城里的凡人")));
            p.Pos = new Vec3(0, 0, 100); sim.Step(1f / 60); sim.Run(3f); ev.Clear();      // 退回场内再走到边缘: 再次触发
            p.Pos = new Vec3(0, 0, 185); sim.Step(1f / 60); sim.Step(1f / 60);
            Assert.Single(ev.Barks.FindAll(b => b.Contains("保护城里的凡人")));
        }
        [Fact] public void Merge_costs_mana_and_has_cooldown_and_exits()
        {
            var (sim, p, _) = H.World(); sim.Ready = 0; p.Ling = p.MaxLing; p.AimDir = new Vec3(0, 0, 1);
            Assert.True(sim.KeyBlink(p)); Assert.True(p.MergeT > 0); Assert.Equal(sim.T.Sword.Speed * p.St.Wspd, p.Vel.Length, 1); Assert.True(p.Ling <= p.MaxLing - Sim.MergeCost + .01f);
            sim.KeyBlink(p); Assert.Equal(0f, p.MergeT); Assert.True(p.BlinkCd >= Sim.MergeCd - .01f);
            p.Ling = p.MaxLing; Assert.False(sim.KeyBlink(p));
        }
    }
}
namespace Qingyun.Core.Tests
{
    public class BloodTests
    {
        [Fact] public void Blood_drains_enemy_and_heals_caster_evil_only()
        {
            var (sim, p, _) = H.World(); sim.Ready = 0; var e = H.Foe(sim, 0, -15);
            p.Loadout.Blood = true; p.Evil = false; p.Ling = p.MaxLing; p.Hp = p.MaxHp - 20;
            Assert.False(sim.StartBlood(p, e));                    // 正道不能用
            p.Evil = true; float hp0 = e.Hp, mine = p.Hp, ling0 = p.Ling;
            Assert.True(sim.StartBlood(p, e)); Assert.True(p.Ling < ling0);
            sim.Run(1.5f);
            if (!(e.Hp < hp0 && p.Hp > mine)) throw new System.Exception("e " + hp0 + "->" + e.Hp + " me " + mine + "->" + p.Hp + " bloodT=" + p.BloodT + " tgt=" + (p.BloodTgt != null) + " stag=" + p.Stagger + " ling=" + p.Ling + " dead=" + e.Dead);
            sim.Run(5f); Assert.Equal(0f, p.BloodT);                // 到时自动结束
            Assert.False(sim.StartBlood(p, e));                    // 冷却中
        }
        [Fact] public void Blood_needs_range_and_target()
        {
            var (sim, p, _) = H.World(); sim.Ready = 0; var far = H.Foe(sim, 0, -60); far.Ai = null;
            p.Evil = true; p.Loadout.Blood = true; p.Ling = p.MaxLing;
            Assert.False(sim.StartBlood(p, far)); Assert.False(sim.StartBlood(p, null));
        }
    }
}
namespace Qingyun.Core.Tests
{
    public class BloodEscapeTests
    {
        [Fact] public void Blood_escape_costs_8pct_no_mana_and_has_5s_cooldown()
        {
            var (sim, p, _) = H.World(); sim.Ready = 0; p.Evil = true; p.Loadout.Blink = true; p.Ling = p.MaxLing; p.Hp = p.MaxHp;
            float hp0 = p.Hp, ling0 = p.Ling; Assert.True(sim.BloodEscape(p, new Vec3(0, 0, 1)));
            Assert.Equal(hp0 - p.MaxHp * .08f, p.Hp, 2); Assert.Equal(ling0, p.Ling, 3); Assert.True(p.BlinkCd >= 4.9f);
            Assert.False(sim.BloodEscape(p, new Vec3(0, 0, 1)));
        }
    }
}
namespace Qingyun.Core.Tests
{
    public class TacticsTests
    {
        [Fact] public void Wudu_in_own_mist_gets_fog_reduction_and_heal()
        {
            var (sim, p, _) = H.World(); sim.Ready = 0; p.Evil = true; p.Realm = 2; sim.CalcStats(p); p.Loadout.Mist = true; p.Gongfa.Add(new GongfaLv("wudu", 1)); p.Ling = p.MaxLing;
            Assert.True(sim.CastMist(p, null)); sim.Run(.7f);
            Assert.True(p.MFog && p.Mheal);
            float hp0 = p.Hp; p.Hp = p.MaxHp - 10; float before = p.Hp; sim.Run(1f); Assert.True(p.Hp > before);      // 回血
            var c = new GongfaLv("wudu", 0); // 无雾都心法者不享受
            var q = H.Foe(sim, 1, 1); q.Team = Team.Enemy; q.Evil = true; sim.UpdateBoxes(q);
        }

    }
}
namespace Qingyun.Core.Tests
{
    public class FogManaTests
    {
        [Fact] public void Evil_regens_mana_faster_inside_own_mist()
        {
            var (sim, p, _) = H.World(); sim.Ready = 0; p.Evil = true; p.Realm = 2; sim.CalcStats(p); p.Loadout.Mist = true; p.Gongfa.Add(new GongfaLv("wudu", 1)); p.Ling = p.MaxLing;
            var q = H.Foe(sim, 0, -20); q.Evil = true; q.Realm = 2; sim.CalcStats(q); q.Ling = q.MaxLing * .3f; p.Ling = p.MaxLing * .3f; sim.UpdateBoxes(q);
            float pOut = p.Ling, qOut = q.Ling; sim.Run(2f); float gainOut = q.Ling - qOut;
            p.Ling = p.MaxLing; Assert.True(sim.CastMist(p, null)); p.Ling = p.MaxLing * .3f; sim.Run(.7f);
            float b = p.Ling; sim.Run(2f); float gainIn = p.Ling - b;
            Assert.True(gainIn > gainOut * 1.5f, "in " + gainIn + " out " + gainOut);
        }
    }
}
