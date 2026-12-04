using System;
using System.Linq;
using Qingyun.Core;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>邪道线第三章·古修洞府(evil_palace / gu_palace)。</summary>
    public class EvilPalaceTests
    {
        sealed class PalaceEnv : WorldEnv
        {
            public PalaceEnv()
            {
                Kind = "gu_palace"; AirOnly = false; FlyRadius = PalacePlan.Radius; Destructible = true;
                SpawnX = PalacePlan.PlayerSpawn.X; SpawnZ = PalacePlan.PlayerSpawn.Z; Structures = PalacePlan.Build();
            }
            public override float TerrainH(float x, float z) => PalacePlan.Height(x, z);
            public override bool Walkable(float x, float z) => PalacePlan.Walkable(x, z);
        }

        static Sim NewSim(RecordingEvents ev)
        {
            var sim = new Sim(null, new PalaceEnv(), ev, new Rng(7)); sim.EnvFactory = k => k == "gu_palace" ? new PalaceEnv() : Sim.DefaultEnv(k);
            sim.CreatePlayer(); return sim;
        }

        /// <summary>把墨寒放到洞口(PalacePlan.BossExit 前 4 米)并跑到结算。</summary>
        static void RunToExit(Sim sim, ref bool won)
        {
            var P = sim.Player; var ex = PalacePlan.BossExit;
            for (int i = 0; i < 60 * 4 && !won; i++) { P.Pos = new Vec3(ex.X, sim.Env.TerrainH(ex.X, ex.Z - 4), ex.Z - 4); P.Vel = Vec3.Zero; sim.UpdateBoxes(P); sim.Step(1 / 60f); }
        }

        [Fact] public void Boss_death_brings_three_zhuji_pursuers_and_escape_wins()
        {
            var ev = new RecordingEvents(); var sim = NewSim(ev); bool won = false; string failed = null;
            sim.OnFightWon = () => won = true; sim.OnEvilFailed = t => failed = t;
            sim.StartFight("evil_palace"); sim.T.God = true; var P = sim.Player;
            sim.Run(3.2f);
            Assert.Empty(sim.PalacePursuers);
            sim.KillActor(sim.PalaceBoss); sim.Run(.5f);
            Assert.Equal(3, sim.PalacePursuers.Count); Assert.Equal(3, sim.PalacePursuersAlive);
            foreach (var a in sim.PalacePursuers)
            {
                Assert.Equal(Team.Enemy, a.Team); Assert.Equal(StoryTune.PalacePursuerRealm, a.Realm); Assert.False(a.Evil); Assert.False(a.Dead);
                Assert.Contains(a.Sect, new[] { "qingyun", "xindeng" }); Assert.Contains(a, sim.EvilTargets);
            }
            Assert.Contains(sim.PalacePursuers, a => a.Sect == "xindeng"); Assert.Contains(sim.PalacePursuers, a => a.Sect == "qingyun");
            Assert.True(sim.PalacePursuers.Count(a => Sim.FlatDist(a.Pos, PalacePlan.BossExit) < 20) >= 2, "two should block the cave mouth");
            Assert.Equal(3, sim.Count(Team.Enemy));
            Assert.Equal(2, StoryTune.PalacePursuerRealm);      // 三名正道结丹(原设计 179a296)
            Assert.Contains(ev.Hints, h => h.Contains("三名正道结丹"));      // 台词境界与代码一致
            // 杀光追兵也不结算(还没夺宝); 不携宝到洞口也不结算
            foreach (var a in sim.PalacePursuers.ToList()) sim.KillActor(a);
            RunToExit(sim, ref won); sim.Run(3f);
            Assert.False(won); Assert.False(sim.PalaceEscaped); Assert.Equal(GameMode.Fight, sim.Mode);
            // 只出现一次: 夺宝后不再刷追兵
            sim.DamagePalaceSeal(sim.Seal.Hp + 1, sim.Seal.C, P);
            var tp = PalacePlan.TreasurePos;
            for (int i = 0; i < 60 * 4 && !sim.PalaceSeized; i++) { P.Pos = new Vec3(tp.X, 0, tp.Z + 2); sim.Step(1 / 60f); }
            Assert.True(sim.PalaceSeized); Assert.Equal(3, sim.PalacePursuers.Count); Assert.False(won);
            RunToExit(sim, ref won);
            Assert.True(won); Assert.Null(failed);
        }

        [Fact] public void Grab_before_boss_brings_pursuers_and_escape_with_them_alive_wins()
        {
            var ev = new RecordingEvents(); var sim = NewSim(ev); bool won = false; string failed = null;
            sim.OnFightWon = () => won = true; sim.OnEvilFailed = t => failed = t;
            sim.StartFight("evil_palace"); sim.T.God = true; var P = sim.Player; var B = sim.PalaceBoss;
            sim.Run(3.2f);
            sim.DamagePalaceSeal(sim.Seal.Hp + 1, sim.Seal.C, P);
            var tp = PalacePlan.TreasurePos;
            for (int i = 0; i < 60 * 4 && !sim.PalaceSeized; i++) { P.Pos = new Vec3(tp.X, 0, tp.Z + 2); sim.Step(1 / 60f); }
            Assert.True(sim.PalaceSeized); Assert.False(B.Gone); Assert.False(B.Dead); Assert.False(won);      // 顾长风不走也不死: 一同追杀
            Assert.Equal("player", B.Ai.Prefer);
            Assert.Equal(3, sim.PalacePursuers.Count); Assert.Equal(3, sim.PalacePursuersAlive);
            float d0 = Sim.FlatDist(B.Pos, P.Pos);
            sim.Run(5f);
            Assert.False(won); Assert.Equal(GameMode.Fight, sim.Mode);
            Assert.True(sim.PalacePursuersAlive > 0);
            Assert.False(B.Gone); Assert.Same(P, B.Target);
            Assert.True(Sim.FlatDist(B.Pos, P.Pos) < MathF.Max(25f, d0), "顾长风 should close in on the player");
            RunToExit(sim, ref won);      // 追兵未清也能突围
            Assert.True(won); Assert.True(sim.PalaceEscaped); Assert.Null(failed);
            Assert.All(sim.PalacePursuers, a => Assert.True(a.Dead || a.Gone));
        }

        [Fact] public void Player_death_while_escaping_fails()
        {
            var ev = new RecordingEvents(); var sim = NewSim(ev); bool won = false;
            sim.OnFightWon = () => won = true;
            sim.StartFight("evil_palace"); var P = sim.Player;
            sim.Run(3.2f);
            sim.KillActor(sim.PalaceBoss); sim.Run(.5f);
            P.Hp = 0; P.Dead = true; sim.Mode = GameMode.Dead; sim.Run(3f);
            Assert.False(won); Assert.False(sim.PalaceEscaped); Assert.Equal(GameMode.Dead, sim.Mode);
        }

        [Fact] public void Plan_layout_is_sane()
        {
            var list = PalacePlan.Build();
            Assert.True(list.Count > 30);
            Assert.Equal(list.Count, list.Select(s => s.Id).Distinct().Count());
            Assert.Contains(list, s => s.Kind == StructureKind.Temple && s.Hollow && s.Name == "太虚正殿");
            foreach (var s in list) if (!s.Indestructible) Assert.True(s.MaxHp > 0 && Math.Abs(s.Hp - s.MaxHp) < 1e-3f, s.Name);
            Assert.True(PalacePlan.Walkable(PalacePlan.PlayerSpawn.X, PalacePlan.PlayerSpawn.Z));
            Assert.True(PalacePlan.Walkable(PalacePlan.TreasurePos.X, PalacePlan.TreasurePos.Z));
            Assert.False(PalacePlan.Walkable(0, 117)); Assert.False(PalacePlan.Walkable(90, 90));
            for (float x = -118; x <= 118; x += 4) for (float z = -118; z <= 118; z += 4) { float h = PalacePlan.Height(x, z); Assert.InRange(h, -1f, 7f); }
            // 中轴从宫门到祭台无实心阻挡(除桥面/门洞); 宫门在 z 82, 正殿门在 z -31
            Assert.Equal(0, PalacePlan.Height(0, 2)); Assert.Equal(0, PalacePlan.Height(0, -42));
        }

        [Fact] public void Palace_fight_setup_boss_and_win_after_seizing_treasure()
        {
            var ev = new RecordingEvents(); var sim = NewSim(ev);
            bool won = false; string failed = null; sim.OnFightWon = () => won = true; sim.OnEvilFailed = t => failed = t;
            sim.StartFight("evil_palace");
            Assert.Equal("gu_palace", sim.Env.Kind); Assert.True(sim.EvilFight); Assert.Equal(GameMode.Fight, sim.Mode);
            var P = sim.Player; Assert.Equal("mohan", P.Tag); Assert.Equal(2, P.Realm); Assert.Equal(1, P.Stage); Assert.Equal(StoryTune.PalaceHeroGongfa, sim.GongfaLv(P, "tingyu"));
            var B = sim.PalaceBoss; Assert.NotNull(B); Assert.Equal("guchangfeng", B.Kind); Assert.Equal(StoryTune.PalaceBossRealm, B.Realm); Assert.Equal(StoryTune.PalaceBossStage, B.Stage);
            Assert.Equal(2, B.Realm); Assert.Equal(3, B.Stage);      // 结丹圆满(与台词"青云首座顾长风，结丹圆满"一致)
            Assert.Equal("qingyun", B.Sect); Assert.False(B.Evil);
            Assert.Equal(StoryTune.PalaceBossSwords, B.Swords.Count); Assert.Equal(2, B.Waves.Count); Assert.Equal(2, B.Beams.Count); Assert.Single(B.Palms);
            Assert.True(B.Loadout.Guard && B.Loadout.Jade && B.Loadout.Blink && B.Loadout.Wave && B.Loadout.Palm && B.Loadout.Mist);
            Assert.Equal(5, sim.GongfaLv(B, "qingyun")); Assert.True(sim.GongfaAdv(B, "qingyun")); Assert.Equal(4, sim.GongfaLv(B, "guanwei"));
            Assert.Equal(3, sim.GongfaLv(B, "juyun")); Assert.Equal(StoryTune.PalaceBossDuantiLv, sim.GongfaLv(B, "duanti"));
            Assert.Equal(StoryTune.PalaceBossSkill, B.Ai.Skill); Assert.True(B.Ai.Sense && B.Ai.CanFly);
            Assert.Single(sim.EvilTargets); Assert.Equal(1, sim.Count(Team.Enemy));
            Assert.Equal(0, sim.Actors.Count(a => a.Kind == "blood_bird" && a.Team == Team.Player));      // 墨寒独闯洞府(原设计), 不带血羽鸦

            sim.T.God = true;
            Assert.NotNull(sim.Seal); Assert.True(sim.Seal.On); Assert.Equal(3000f, sim.Seal.MaxHp); Assert.True(sim.PalaceSealActive);
            sim.Run(10f);
            Assert.False(won); Assert.Null(failed);

            // 打败顾长风: 不会立即结算; 禁制仍在, 进不了殿
            if (!B.Dead) sim.KillActor(B);
            sim.Run(4f);
            Assert.True(sim.PalaceBossDown); Assert.False(won); Assert.Equal(GameMode.Fight, sim.Mode);

            // 破禁 → 走到祭台夺宝 → 胜利
            if (sim.Seal.On) sim.DamagePalaceSeal(sim.Seal.Hp + 1, sim.Seal.C);
            Assert.False(sim.Seal.On);
            var tp = PalacePlan.TreasurePos; P.Pos = new Vec3(tp.X, sim.Env.TerrainH(tp.X, tp.Z + 2), tp.Z + 2); P.Vel = Vec3.Zero; sim.UpdateBoxes(P);
            for (int i = 0; i < 60 * 4 && !won; i++) { P.Pos = new Vec3(tp.X, P.Pos.Y, tp.Z + 2); sim.Step(1 / 60f); }
            Assert.True(sim.PalaceSeized); Assert.False(won); Assert.Null(failed);      // 夺宝不即胜: 还须杀出洞府
            Assert.Contains(ev.Barks, b => b == "墨寒|沉手。是好货。");      // 夺宝喊话
            Assert.Equal(3, sim.PalacePursuers.Count);
            RunToExit(sim, ref won);
            Assert.True(won); Assert.True(sim.PalaceEscaped); Assert.Null(failed);
        }

        [Fact] public void Seal_blocks_both_teams_and_weapons_damage_it()
        {
            var ev = new RecordingEvents(); var sim = NewSim(ev);
            sim.StartFight("evil_palace"); sim.T.God = true; var P = sim.Player; var B = sim.PalaceBoss; var S = sim.Seal;
            sim.Run(3.2f);      // 过开场 Ready
            // 人: 硬塞进罩内也会被推回罩外(双方都一样)
            P.Pos = new Vec3(0, 0, -30); P.Vel = Vec3.Zero; sim.UpdateBoxes(P);
            B.Pos = new Vec3(6, 0, -40); B.Vel = Vec3.Zero; sim.UpdateBoxes(B);
            sim.Step(1 / 60f);
            Assert.False(S.Inside(P.Pos)); Assert.False(S.Inside(B.Pos));
            // 一路往殿里走: 始终进不去
            P.Pos = new Vec3(0, 0, -16); sim.UpdateBoxes(P);
            P.Input.CamYaw = 0; P.Input.Forward = true;
            for (int i = 0; i < 60 * 3; i++) { sim.Step(1 / 60f); Assert.False(S.Inside(P.Pos), "player at " + P.Pos.Z); Assert.False(S.Inside(B.Pos), "boss inside"); }
            Assert.True(P.Pos.Z < -18, "player should have walked up to the seal, z=" + P.Pos.Z); P.Input.Forward = false;
            Assert.False(sim.PalaceSeized);
            // 法宝: 双方的飞剑撞上禁制都伤禁制
            float hp0 = S.Hp;
            sim.DamagePalaceSeal(0, S.C);      // 0 伤害无效
            Assert.Equal(hp0, S.Hp);
            var aim = new Vec3(S.C.X, 4, S.C.Z);
            P.Pos = new Vec3(0, 0, -12); P.Ling = P.MaxLing; P.SwordCd = 0; sim.UpdateBoxes(P);
            Assert.True(sim.FireSword(P, aim, null, null, false));
            for (int i = 0; i < 60 * 2; i++) sim.Step(1 / 60f);
            Assert.True(S.Hp < hp0, "player sword should damage seal");
            float hp1 = S.Hp;
            B.Pos = new Vec3(8, 0, -12); B.Ling = B.MaxLing; B.SwordCd = 0; B.Stagger = 0; sim.UpdateBoxes(B);
            Assert.True(sim.FireSword(B, aim, null, null, false));
            for (int i = 0; i < 60 * 2; i++) sim.Step(1 / 60f);
            Assert.True(S.Hp < hp1, "boss sword should damage seal");
        }

        [Fact] public void Seal_breaks_at_3000_and_treasure_sealed_until_then()
        {
            var ev = new RecordingEvents(); var sim = NewSim(ev); bool won = false; sim.OnFightWon = () => won = true;
            sim.StartFight("evil_palace"); sim.T.God = true; var P = sim.Player; var S = sim.Seal; var tp = PalacePlan.TreasurePos;
            sim.KillActor(sim.PalaceBoss);
            for (int i = 0; i < 60 * 5; i++) { P.Pos = new Vec3(tp.X, 0, tp.Z + 2); sim.Step(1 / 60f); }
            Assert.False(sim.PalaceSeized); Assert.False(won); Assert.False(S.Inside(P.Pos));
            Assert.Contains(ev.Hints, h => h.Contains("禁制"));
            sim.DamagePalaceSeal(2999, S.C, P); Assert.True(S.On); Assert.True(S.Hp > 0);
            sim.DamagePalaceSeal(2, S.C, P); Assert.False(S.On); Assert.Equal(0, S.Hp); Assert.False(sim.PalaceSealActive);
            for (int i = 0; i < 60 * 4 && !sim.PalaceSeized; i++) { P.Pos = new Vec3(tp.X, 0, tp.Z + 2); sim.Step(1 / 60f); }
            Assert.True(sim.PalaceSeized); Assert.False(won);
            RunToExit(sim, ref won); Assert.True(won);
        }

        [Fact] public void Boss_breaks_seal_grabs_treasure_and_escapes_if_unopposed()
        {
            var ev = new RecordingEvents(); var sim = NewSim(ev); string failed = null; sim.OnEvilFailed = t => failed = t;
            sim.StartFight("evil_palace"); sim.T.God = true; var P = sim.Player; var B = sim.PalaceBoss;
            P.Gone = true;      // 墨寒不在场: 顾长风一心破禁夺宝
            float z0 = B.Pos.Z; bool sawHold = false; float brokeT = -1;
            for (int i = 0; i < 60 * 300 && failed == null; i++)
            {
                P.Pos = new Vec3(0, 0, 100); P.Vel = Vec3.Zero; sim.Step(1 / 60f);
                if (i == 60 * 7) { Assert.True(B.Pos.Z < z0 - 5, "boss should head for the seal, z=" + B.Pos.Z); Assert.Equal(0, sim.PalaceBossPhase); }
                if (brokeT < 0 && !sim.Seal.On) brokeT = i / 60f;
                if (sim.PalaceBossHolds) sawHold = true;
            }
            Assert.True(brokeT > 0, "seal never broken"); Assert.True(sawHold);
            Assert.Equal("顾长风夺走了古修遗宝", failed); Assert.True(sim.EvilFailed); Assert.True(B.Gone);
        }

        [Fact] public void Killing_boss_carrying_treasure_lets_player_take_it()
        {
            var ev = new RecordingEvents(); var sim = NewSim(ev); bool won = false; string failed = null;
            sim.OnFightWon = () => won = true; sim.OnEvilFailed = t => failed = t;
            sim.StartFight("evil_palace"); sim.T.God = true; var P = sim.Player; var B = sim.PalaceBoss;
            P.Gone = true;
            for (int i = 0; i < 60 * 300 && !sim.PalaceBossHolds && failed == null; i++) { P.Pos = new Vec3(0, 0, 100); sim.Step(1 / 60f); }
            Assert.True(sim.PalaceBossHolds); Assert.Null(failed);
            sim.Run(1f);
            P.Gone = false; sim.KillActor(B);
            sim.Run(3f);
            Assert.True(sim.PalaceBossDown); Assert.False(won);
            var at = sim.PalaceTreasureAt;
            for (int i = 0; i < 60 * 4 && !sim.PalaceSeized; i++) { P.Pos = new Vec3(at.X + 1, at.Y, at.Z); P.Vel = Vec3.Zero; sim.Step(1 / 60f); }
            Assert.True(sim.PalaceSeized); Assert.False(won); Assert.Null(failed);
            RunToExit(sim, ref won); Assert.True(won); Assert.Null(failed);
        }
    }
}
