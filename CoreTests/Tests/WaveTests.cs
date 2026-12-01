using Xunit;
using Qingyun.Core;
namespace Qingyun.Core.Tests
{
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
    public class EdgeThoughtTests
    {
        [Fact] public void Chapter3_edge_says_protect_mortals_once()
        {
            var (sim, p, ev) = H.World(); sim.StartFight("town_blood_pit"); sim.Ready = 0; ev.Clear();
            p.Pos = new Vec3(0, 0, 95); sim.Step(1f / 60); sim.Step(1f / 60);
            Assert.Single(ev.Barks.FindAll(b => b.Contains("保护城里的凡人")));
            p.Pos = new Vec3(0, 0, 50); sim.Step(1f / 60); sim.Run(3f); ev.Clear();      // 退回场内再走到边缘: 再次触发
            p.Pos = new Vec3(0, 0, 95); sim.Step(1f / 60); sim.Step(1f / 60);
            Assert.Single(ev.Barks.FindAll(b => b.Contains("保护城里的凡人")));
        }
        [Fact] public void Merge_costs_mana_and_has_cooldown_and_exits()
        {
            var (sim, p, _) = H.World(); sim.Ready = 0; p.Ling = p.MaxLing; p.AimDir = new Vec3(0, 0, 1);
            Assert.True(sim.KeyBlink(p)); Assert.True(p.MergeT > 0); Assert.True(p.Ling <= p.MaxLing - Sim.MergeCost + .01f);
            sim.KeyBlink(p); Assert.Equal(0f, p.MergeT); Assert.True(p.BlinkCd >= Sim.MergeCd - .01f);
            p.Ling = p.MaxLing; Assert.False(sim.KeyBlink(p));
        }
    }
}
