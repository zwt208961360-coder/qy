using System;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>顿帧只跟玩家自己的出手走: 玩家的剑被敌人精准防御弹回之后, 再打中谁都不该让画面停一下(用户反馈: 皇城关「别人弹反我会有一下卡顿」)。</summary>
    public class HitstopTests
    {
        static Actor Ally(Sim sim, float x, float z)
        {
            return sim.CreateActor(new ActorSpec { Kind = "ally", Name = "友军", Team = Team.Player, Realm = 1, Stage = 0, HbR = .5f, X = x, Z = z, Loadout = new Loadout(), Ai = new AiState { Skill = .5f } });
        }

        [Fact] public void Reflected_player_sword_hitting_an_ally_does_not_freeze()
        {
            var (sim, p, ev) = H.World(3); var e = H.Foe(sim, 0, 20); var ally = Ally(sim, 6, 14);
            p.Pos = new Vec3(-40, 0, -40); ally.Qi = 0; ally.Stagger = 99; e.Stagger = 99; sim.UpdateBoxes(p); sim.UpdateBoxes(e); sim.UpdateBoxes(ally);
            var w = p.Swords[0]; w.State = WState.Fly; w.Pos = e.Chest; w.Dmg = 5; w.AtkPow = 1; w.Team = Team.Player;
            sim.Reflect(w, e);      // 敌人精准防御: 剑弹回, 找最近的对头(这里是友军)
            Assert.True(w.Reflected); float hp0 = ally.Hp; ev.Clear();
            for (int i = 0; i < 120 && ally.Hp >= hp0; i++) { ally.Stagger = 99; e.Stagger = 99; sim.Step(1 / 60f); }
            Assert.True(ally.Hp < hp0, "reflected sword should have hit the ally");
            Assert.Equal(0f, ev.HitstopTotal);
        }

        [Fact] public void Player_sword_hitting_a_foe_still_freezes()
        {
            var (sim, p, ev) = H.World(3); var e = H.Foe(sim, 0, 12);
            p.Pos = Vec3.Zero; e.Qi = 0; e.Stagger = 99; sim.UpdateBoxes(p); sim.UpdateBoxes(e);
            var w = p.Swords[0]; w.State = WState.Fly; w.Pos = new Vec3(0, e.Chest.Y, 9); w.Dir = new Vec3(0, 0, 1); w.Speed = 40; w.Life = 30; w.Dmg = 5; w.AtkPow = 1; w.Team = Team.Player;
            float hp0 = e.Hp; ev.Clear();
            for (int i = 0; i < 60 && e.Hp >= hp0; i++) { e.Stagger = 99; sim.Step(1 / 60f); }
            Assert.True(e.Hp < hp0); Assert.True(ev.HitstopTotal > 0);
        }
    }
}
