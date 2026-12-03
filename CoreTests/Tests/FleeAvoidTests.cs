using Xunit;
using Qingyun.Core;
namespace Qingyun.Core.Tests
{
    /// <summary>紧急脱身避障(AiBrain.Avoid.cs): 避幽冥刺 / 闪避遁法时身后、身侧有墙不一头撞上去。</summary>
    public class FleeAvoidTests
    {
        /// <summary>加一堵不可摧毁的高墙(中心 cx,cz; 半宽 hw(X) 半厚 hd(Z); 高 40 米, 飞不过去)。</summary>
        static BoxCol AddWall(Sim sim, float cx, float cz, float hw, float hd)
        {
            var b = new BoxCol(cx, cz, hw, hd, 0, 0, 40);
            var s = new Structure { Id = 900, Name = "墙", X = cx, Z = cz, W = hw * 2, D = hd * 2, H = 40, Hp = 1e6f, MaxHp = 1e6f, Indestructible = true };
            s.Boxes.Add(b); sim.Env.Structures.Add(s); return b;
        }

        /// <summary>贴着墙(离墙面不到 .4 米): 顶墙/蹭墙。</summary>
        static bool Near(BoxCol b, Actor A) => A.Pos.Y < b.Y1 && System.MathF.Abs(A.Pos.X - b.X) < b.HW + A.HbR + .4f && System.MathF.Abs(A.Pos.Z - b.Z) < b.HD + A.HbR + .4f;
        static bool Overlaps(BoxCol b, Actor A) =>
            A.Pos.Y < b.Y1 && A.Pos.Y + Sim.BodyH > b.Y0
            && System.MathF.Abs(A.Pos.X - b.X) < b.HW + A.HbR * .5f && System.MathF.Abs(A.Pos.Z - b.Z) < b.HD + A.HbR * .5f;

        [Fact]
        public void SafeFleeDir_turns_away_from_wall_behind()
        {
            var (sim, p, _) = H.World(3); p.Pos = new Vec3(60, 0, 0);
            var me = sim.CreateActor(new ActorSpec { Kind = "disciple", Name = "弟子", Team = Team.Player, Realm = 1, HbR = .5f, X = 0, Z = 20, Loadout = Sects.LoadoutOf("qingyun"), Ai = new AiState { Skill = .8f } });
            AddWall(sim, 0, 15, 14, 1);
            var want = new Vec3(0, 0, -1);
            Assert.True(sim.FleeReach(me, 0, -1, 0, AiBrain.AvFoot, false) < 4f);
            var d = AiBrain.SafeFleeDir(me, want, sim, AiBrain.AvFoot, false);
            float hl = System.MathF.Sqrt(d.X * d.X + d.Z * d.Z);
            Assert.InRange(hl, .99f, 1.01f);
            Assert.True(sim.FleeReach(me, d.X / hl, d.Z / hl, 0, AiBrain.AvFoot, false) >= AiBrain.AvFoot - .01f, "chosen dir " + d);
            // 无障碍时原样返回
            var free = AiBrain.SafeFleeDir(me, new Vec3(0, 0, 1), sim, AiBrain.AvFoot, false);
            Assert.True(free.Z > .99f, "free " + free);
        }

        [Fact]
        public void Flees_youming_charge_without_hitting_wall_behind()
        {
            var (sim, p, _) = H.World(3); p.Pos = new Vec3(60, 0, 0);
            var me = sim.CreateActor(new ActorSpec { Kind = "disciple", Name = "弟子", Team = Team.Player, Realm = 1, HbR = .5f, X = 0, Z = 20, Loadout = Sects.LoadoutOf("qingyun"), Ai = new AiState { Skill = .8f, Want = 10 } });
            Sects.Apply(me, "qingyun"); sim.EnsurePools(me);
            var fy = sim.CreateActor(new ActorSpec { Kind = "fengyu", Name = "风雨楼", Team = Team.Enemy, Realm = 1, HbR = .5f, X = 0, Z = 40, Loadout = Sects.LoadoutOf("fengyu"), Ai = new AiState { Skill = .7f } });
            Sects.Apply(fy, "fengyu"); sim.EnsurePools(fy); fy.Hp = fy.MaxHp = 9999;
            var wall = AddWall(sim, 0, 15, 14, 1);      // 正背后 4 米: 长 28 米的高墙
            var at = fy.Pos; var start = me.Pos; float d0 = Sim.FlatDist(me.Pos, fy.Pos), path = 0; var last = me.Pos; int hits = 0, near = 0;
            for (int k = 0; k < 180; k++)
            {
                fy.YoumingSt = 1; fy.YoumingT = 0; fy.Pos = at; fy.Vel = Vec3.Zero; sim.UpdateBoxes(fy);
                sim.Step(1f / 60);
                if (Overlaps(wall, me)) hits++; if (Near(wall, me)) near++;
                path += Sim.FlatDist(me.Pos, last); last = me.Pos;
            }
            float d1 = Sim.FlatDist(me.Pos, fy.Pos);
            Assert.True(hits == 0, $"overlapped wall {hits} frames, pos={me.Pos}");
            Assert.True(near < 6, $"ran into the wall: {near} frames touching it, pos={me.Pos}");
            Assert.True(d1 > d0 + 3f, $"d0={d0} d1={d1} pos={me.Pos} merge={me.MergeT}");
            Assert.True(Sim.FlatDist(me.Pos, start) > 6f, $"stuck: moved {Sim.FlatDist(me.Pos, start)} (path {path}) pos={me.Pos}");
        }

        [Fact]
        public void Dodge_blink_does_not_go_into_wall()
        {
            var (sim, p, _) = H.World(5); p.Pos = new Vec3(80, 0, -60);
            var me = sim.CreateActor(new ActorSpec { Kind = "disciple", Name = "弟子", Team = Team.Player, Realm = 1, HbR = .5f, X = 0, Z = 20, Loadout = Sects.LoadoutOf("qingyun"), Ai = new AiState { Skill = .8f, Want = 10 } });
            Sects.Apply(me, "qingyun"); sim.EnsurePools(me);
            var foe = H.Foe(sim, 0, 40); foe.Hp = foe.MaxHp = 9999;
            foe.Ai.Tactic = 3; foe.Ai.TacticT = 999;
            var wall = AddWall(sim, 4f, 20, 1, 25);      // 闪避的那一侧(+X) 3 米处一堵长墙
            var at = foe.Pos; bool blinked = false; int hits = 0, near = 0;
            for (int k = 0; k < 90; k++)
            {
                foe.Pos = at; foe.Vel = Vec3.Zero; sim.UpdateBoxes(foe);
                foe.SkillChargeHeld = foe.SkillChargeArmed = foe.SkillChargePaid = true; foe.SkillChargeT = 1f;
                foe.AimDir = (me.Chest - foe.Chest).Normalized();
                me.Ai.Strafe = 1; me.Ai.StrafeT = 99;      // ba=(0,0,-20), Strafe=1 → 横闪方向 +X(正对墙)
                sim.Step(1f / 60);
                if (me.MergeT > 0 && me.Ai.TbMode == 3) blinked = true;
                if (Overlaps(wall, me)) hits++; if (Near(wall, me)) near++;
            }
            Assert.True(blinked, $"no dodge blink ling={me.Ling}");
            Assert.True(hits == 0, $"overlapped wall {hits} frames pos={me.Pos}");
            Assert.True(near < 6, $"blinked into the wall: {near} frames touching it, pos={me.Pos}");
            Assert.True(me.Pos.X < 2.6f, "pos=" + me.Pos);
        }
    }
}
