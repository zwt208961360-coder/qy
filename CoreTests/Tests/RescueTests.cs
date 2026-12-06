using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>正道第五章 驰援·锁龙涧: 开战布置 / 阵眼无护罩 / 守阵集火 / 血羽猎手 / 破阵震荡后接着打、杀光才胜 / 超时即败 / 飞舟过场 / 旅程收尾。挂机必败见 RescueBalanceTests。</summary>
    [Collection("RescueSerial")]
    public class RescueTests
    {
        static Sim Start(int seed = 7)
        {
            var sim = RescueBalanceTests.NewSim(seed);
            sim.StartFight(Sim.RescueKind); sim.Ready = 0;
            return sim;
        }

        [Fact] public void Start_spawns_five_eyes_keepers_and_full_party()
        {
            var sim = Start(); var R = sim.Rescue;
            Assert.True(sim.RescueOn);
            Assert.Equal(5, R.Eyes.Count);
            Assert.Equal(Sim.RescuePartySize, R.Party.Count);
            Assert.True(R.Party.Count >= 20);
            Assert.All(R.Party, a => Assert.True(a.Realm <= 2, a.Name + " realm " + a.Realm));      // 元婴以下
            Assert.All(R.Eyes, e => { Assert.True(e.Guarded); Assert.True(e.KeepersAlive >= RT.KEEPERS); Assert.NotNull(e.Lead); });
            Assert.NotNull(R.Boss);
            // 每队都有人
            for (int i = 0; i < 5; i++) Assert.True(R.SquadAlive(i) >= 3, "squad " + i);
            Assert.Equal(300f, R.Limit);
        }

        [Fact] public void Every_eye_is_held_by_a_jindan_keeper()
        {
            var sim = Start(); var R = sim.Rescue;
            Assert.All(R.Eyes, e =>
            {
                Assert.Equal(RT.KEEPERS, e.Keepers.Count);
                Assert.Equal(2, e.Keepers[0].Realm);      // 0 号 = 结丹执事(金眼是厉枭)
                Assert.All(e.Keepers.Skip(1), k => Assert.Equal(1, k.Realm));
                Assert.Equal(RT.BEASTS, e.Beasts.Count);
            });
            Assert.Same(R.Eyes[0].Keepers[0], R.Boss);
            Assert.Equal("厉枭", R.Boss.Name);
        }

        [Fact] public void Eye_has_no_shield_and_is_not_an_hp_sponge()
        {
            var sim = Start(); var e = sim.Rescue.Eyes[1]; var P = sim.Player;
            Assert.True(e.Guarded);
            float hp0 = e.A.Hp; sim.HurtActor(e.A, 100, P.Chest);
            Assert.Equal(100f, hp0 - e.A.Hp, 2);      // 守卫在旁也吃满
            // 阵眼气血不超过三名结丹修士的气血: 难度来自守阵邪修, 不是磨血
            Assert.True(e.A.MaxHp <= 3 * P.MaxHp, "eye hp " + e.A.MaxHp + " vs hero " + P.MaxHp);
            Assert.All(sim.Rescue.Eyes, x => Assert.Equal(e.A.MaxHp, x.A.MaxHp));      // 金眼也不靠血量倍率拖时间
        }

        [Fact] public void Keepers_sortie_to_intercept_the_hero_but_the_elder_holds_the_eye()
        {
            var sim = Start(); var R = sim.Rescue; var e = R.Eyes[4]; var P = sim.Player;
            var dir = (new Vec3(0, 0, 12) - e.Pos); dir.Y = 0; dir = dir.Normalized();
            P.Pos = e.Pos + dir * ((RT.FOCUS_R + RT.INTERCEPT_R) / 2) + new Vec3(0, 6, 0); P.Fly = true; P.OnGround = false;
            sim.Step(1 / 30f);
            Assert.All(e.Keepers.Skip(1), k => { Assert.Same(P, k.Ai.Leader); Assert.Equal("player", k.Ai.Prefer); });
            Assert.Same(e.A, e.Keepers[0].Ai.Leader);      // 结丹执事坐镇
            Assert.All(R.Eyes[1].Keepers, k => Assert.NotSame(P, k.Ai.Leader));
            // 主角走远 → 截击的人回眼
            P.Pos = e.Pos + dir * (RT.INTERCEPT_R + 40) + new Vec3(0, 6, 0); sim.Step(1 / 30f);
            Assert.All(e.Keepers, k => Assert.Same(e.A, k.Ai.Leader));
        }

        /// <summary>
        /// 摸到就很快打掉: 守卫清空、同门不在场, 主角(AI 代打, 技能 .7)单独集火一眼(含金眼), 十来秒内必碎。
        /// 秒数写到 obj/tmp/rescue_eye_ttk.txt(临时目录)。
        /// </summary>
        [Fact] public void A_lone_jindan_breaks_an_unguarded_eye_in_seconds()
        {
            var lines = new System.Text.StringBuilder(); float worst = 0;
            foreach (int ei in new[] { 0, 1, 3 })
            {
                var sim = Start(11 + ei); var R = sim.Rescue; var e = R.Eyes[ei];
                foreach (var a in R.Party) a.Gone = true;
                foreach (var x in R.Eyes) { foreach (var k in x.Keepers) sim.KillActor(k); foreach (var b in x.Beasts) sim.KillActor(b); x.SpawnT = 1e9f; }
                sim.RescueProxyHero(); var P = sim.RescueHero; R.HeroEye = ei; P.Ai.Leader = e.A; P.Ai.Prefer = e.A.Kind; P.Ai.LeashR = RT.TARGET_R;
                P.Pos = e.Pos + new Vec3(0, 1, 14); sim.Step(1 / 30f);
                float t0 = R.Elapsed, hit = -1;
                for (int i = 0; i < 30 * 40 && !e.Broken; i++) { R.HeroEye = ei; sim.Step(1 / 30f); if (hit < 0 && e.A.Hp < e.A.MaxHp) hit = R.Elapsed; }
                Assert.True(e.Broken, e.Name + " not broken, hp " + e.A.Hp + "/" + e.A.MaxHp);
                float ttk = R.Elapsed - (hit < 0 ? t0 : hit); worst = System.MathF.Max(worst, ttk);
                lines.AppendLine($"{e.Name}: hp {e.A.MaxHp:0} first hit {hit - t0:0.0}s, broken {ttk:0.0}s after first hit (hero {P.MaxHp:0} hp)");
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "rescue_eye_ttk.txt"), lines.ToString());
            Assert.True(worst <= 12f, lines.ToString());
        }

        [Fact] public void Keepers_focus_the_hero_when_he_comes_to_their_eye()
        {
            var sim = Start(); var R = sim.Rescue; var e = R.Eyes[3]; var P = sim.Player;
            P.Pos = e.Pos + new Vec3(6, 4, 0); P.Fly = true; P.OnGround = false;
            sim.Step(1 / 30f);
            Assert.All(e.Keepers, k => Assert.Equal("player", k.Ai.Prefer));
            Assert.All(R.Eyes[1].Keepers, k => Assert.NotEqual("player", k.Ai.Prefer));
        }

        [Fact] public void Hunters_come_for_a_hero_who_stays_away_from_the_eyes()
        {
            var sim = Start(); var R = sim.Rescue;
            for (int i = 0; i < 30 * 60 && R.Elapsed < RT.HUNT_IDLE_T - 1; i++) sim.Step(1 / 30f);      // 本关时间会被慢动作拉长, 按关内计时算
            Assert.False(R.HuntSent);
            for (int i = 0; i < 30 * 10 && !R.HuntSent; i++) sim.Step(1 / 30f);
            Assert.True(R.HuntSent, "away " + R.AwayT + " t " + R.Elapsed);
            Assert.Equal(RT.HUNTERS, R.Hunters.Count);
            Assert.All(R.Hunters, h => { Assert.Equal(2, h.Realm); Assert.Same(sim.Player, h.Ai.Leader); Assert.Equal("player", h.Ai.Prefer); });
        }

        static void Run(Sim sim, float sec) { for (float t = 0; t < sec; t += 1 / 30f) sim.Step(1 / 30f); }

        /// <summary>
        /// 破阵那一刻: 场上所有邪修(厉枭、血羽执事、守阵邪修)被阵崩震住约 RT.ROUT_STUN 秒, 之后恢复行动、不再拴在阵眼上(结丹的盯主角);
        /// 噬灵鹫不受震荡。破阵不判胜, 也没人四散离场。
        /// 先碎木水火土四眼(那几眼的妖禽吃了碎眼反噬的硬直, 等它过去), 再碎金眼破阵, 看妖禽是否照常行动。
        /// </summary>
        [Fact] public void Breaking_the_formation_stuns_every_cultist_for_two_seconds_but_not_the_birds()
        {
            var sim = Start(); var R = sim.Rescue;
            for (int i = 1; i < 5; i++) sim.KillActor(R.Eyes[i].A);
            Run(sim, 2.6f);
            Assert.Equal(1, R.EyesLeft); Assert.False(R.Collapsed);
            var birds = R.Eyes.Skip(1).SelectMany(e => e.Beasts).Where(b => !b.Dead && !b.Gone).ToList();
            Assert.NotEmpty(birds);
            sim.KillActor(R.Eyes[0].A);
            for (int i = 0; i < 10 && !R.Collapsed; i++) sim.Step(1 / 30f);
            Assert.True(R.Collapsed);
            float t0 = sim.Time;
            var cultists = sim.Actors.Where(a => a.Team == Team.Enemy && !a.Dead && !a.Gone && !sim.IsRescueEye(a) && a.Kind != "blood_bird").ToList();
            Assert.True(cultists.Count >= 10, "cultists " + cultists.Count);
            Assert.All(cultists, a => { Assert.Contains(a, R.Shocked); Assert.True(a.Stagger > 1.5f && a.RootT > 1.5f && a.MoveLockT > 1.5f, a.Name + " stagger " + a.Stagger); });
            Assert.All(birds.Where(b => !b.Dead), b => { Assert.DoesNotContain(b, R.Shocked); Assert.True(b.Stagger <= .8f, "bird stagger " + b.Stagger); });
            // 震荡中: 不能出手、不能走
            var pos = cultists.ToDictionary(a => a, a => a.Pos);
            while (sim.Time - t0 < 1.7f) sim.Step(1 / 30f);
            Assert.All(cultists.Where(a => !a.Dead), a => { Assert.True(a.Stagger > 0 && a.RootT > 0, a.Name + " recovered early at " + (sim.Time - t0)); });
            Assert.False(R.Won); Assert.All(cultists, a => Assert.False(a.Gone, a.Name + " left the field"));
            // 约 2 秒后恢复行动, 不再拴在阵眼上: 结丹盯主角, 都能走动
            while (sim.Time - t0 < RT.ROUT_STUN + .3f) sim.Step(1 / 30f);
            Assert.Empty(R.Shocked);
            var up = cultists.Where(a => !a.Dead).ToList();
            Assert.All(up, a => Assert.Null(a.Ai.Leader));
            Assert.True(up.Count(a => a.Stagger == 0 && a.RootT == 0 && a.MoveLockT <= 0) >= up.Count - 2, "still stunned: " + string.Join(",", up.Where(a => a.Stagger > 0 || a.RootT > 0).Select(a => a.Name + " " + a.Stagger.ToString("0.00") + "/" + a.RootT.ToString("0.00"))));      // 刚好挨了同门一下硬直的可以有一两个
            Assert.All(cultists.Where(a => !a.Dead && a.Realm >= 2), a => Assert.Equal("player", a.Ai.Prefer));
            Run(sim, 3f);
            Assert.Contains(cultists, a => !a.Dead && a.Pos.DistanceTo(pos[a]) > 3f);      // 震荡完接着打(扑向主角与同门)
            Assert.False(R.Won); Assert.True(sim.EAlive > 0);
        }

        /// <summary>破阵后不判胜、不四散、不再计时; 血羽会邪修与噬灵鹫全部倒下才胜。阵眼都碎了, 不再唤出新的妖禽。</summary>
        [Fact] public void After_the_break_the_fight_goes_on_until_every_cultist_and_bird_is_down()
        {
            var sim = Start(); var R = sim.Rescue; bool won = false; sim.OnFightWon = () => won = true; sim.T.God = true;
            foreach (var e in R.Eyes) { foreach (var k in e.Keepers) sim.KillActor(k); sim.KillActor(e.A); }
            int birds0 = R.Eyes.Sum(e => e.Beasts.Count);
            Run(sim, 4f);
            Assert.True(R.Collapsed); Assert.Equal(0, R.EyesLeft);
            Assert.False(R.Won); Assert.False(won);
            Assert.True(sim.RescueFoesLeft() > 0, "birds all died within 4s; test needs a live bird");
            Assert.Contains(R.Eyes.SelectMany(e => e.Beasts), b => !b.Dead && !b.Gone);      // 妖禽不四散
            Assert.Empty(R.Shocked);      // 妖禽不震荡(邪修都死了, 没人可震)
            // 计时停了: 原来的五分钟到了也不合拢
            R.Elapsed = R.Limit + 5; Run(sim, .5f);
            Assert.False(sim.RescueFailed); Assert.True(R.TimeLeft > 0);
            Run(sim, 40f);      // 阵眼都碎了, 不再唤兽
            Assert.Equal(birds0, R.Eyes.Sum(e => e.Beasts.Count));
            if (!R.Won) Assert.True(sim.RescueFoesLeft() > 0);
            foreach (var a in sim.Actors.ToList()) if (a.Team == Team.Enemy && !a.Dead) sim.KillActor(a);
            for (int i = 0; i < 30 * 8 && !won; i++) sim.Step(1 / 30f);
            Assert.True(R.Won); Assert.True(won);
        }

        [Fact] public void Hero_death_after_the_break_loses()
        {
            var sim = Start(); var R = sim.Rescue; var P = sim.Player;
            foreach (var e in R.Eyes) sim.KillActor(e.A);
            Run(sim, .5f);
            Assert.True(R.Collapsed); Assert.False(R.Won);
            P.Invuln = 0; P.Qi = 0; sim.HurtActor(P, P.Hp * 100 + 1e5f, P.Chest + new Vec3(1, 0, 0));
            Assert.True(P.Dead);
            Run(sim, 1f);
            Assert.Equal(GameMode.Dead, sim.Mode);
            Assert.False(R.Won);
        }

        [Fact] public void Eye_break_weakens_formation_and_backlashes_keepers()
        {
            var sim = Start(); var R = sim.Rescue; var e = R.Eyes[2];
            float kh = e.Keepers[0].Hp;
            sim.KillActor(e.A); for (int i = 0; i < 15 && !e.Broken; i++) sim.Step(1 / 30f);
            Assert.True(e.Broken);
            Assert.Equal(4, R.EyesLeft);
            Assert.True(R.Power < 1f);
            Assert.True(e.Keepers[0].Dead || e.Keepers[0].Hp < kh, "kh=" + kh + " hp=" + e.Keepers[0].Hp + " max=" + e.Keepers[0].MaxHp + " gone=" + e.Keepers[0].Gone);
        }

        [Fact] public void Squads_are_assigned_and_regroup_after_an_eye_breaks()
        {
            var sim = Start(); var R = sim.Rescue;
            Assert.Equal(R.Party.Count, R.Squad.Count);      // 每名修士都有所属阵眼
            Assert.All(R.Party, a => Assert.True(a.Ai.Leader == R.Eyes[R.Squad[a]].A, a.Name + " 拴在本队阵眼"));
            var e = R.Eyes[2]; var squad = R.Party.Where(a => R.Squad[a] == 2 && !a.Dead).ToList();
            Assert.NotEmpty(squad);
            sim.KillActor(e.A); for (int i = 0; i < 15 && !e.Broken; i++) sim.Step(1 / 30f);
            Assert.True(e.Broken);
            Assert.True(R.Reassigns >= squad.Count, "reassigns " + R.Reassigns);
            Assert.All(squad.Where(a => !a.Dead), a => { Assert.NotEqual(2, R.Squad[a]); Assert.False(R.Eyes[R.Squad[a]].Broken); });
        }

        [Fact] public void Player_death_loses_the_fight()
        {
            var sim = Start(); var P = sim.Player; P.Invuln = 0; P.Qi = 0;
            sim.HurtActor(P, P.Hp * 100 + 1e5f, P.Chest + new Vec3(1, 0, 0));
            Assert.True(P.Dead);
            Assert.Equal(GameMode.Dead, sim.Mode);
            Assert.False(sim.Rescue.Won);
        }

        [Fact] public void Timeout_fails()
        {
            var sim = Start(); string why = null; sim.OnRescueFailed = t => why = t;
            sim.Rescue.Elapsed = sim.Rescue.Limit - .1f;
            for (int i = 0; i < 10 && !sim.RescueFailed; i++) sim.Step(1 / 30f);
            Assert.True(sim.RescueFailed);
            Assert.False(string.IsNullOrEmpty(why));
            Assert.Equal(GameMode.Wait, sim.Mode);
        }

        [Fact] public void Dome_keeps_everyone_inside()
        {
            var sim = Start(); var P = sim.Player;
            P.Pos = new Vec3(RT.DOME_R + 30, 20, 0);
            for (int i = 0; i < 5; i++) sim.Step(1 / 30f);
            float r = System.MathF.Sqrt(P.Pos.X * P.Pos.X + P.Pos.Z * P.Pos.Z);
            Assert.True(r < RT.DOME_R + .5f, "r=" + r);
        }

        [Fact] public void Voyage_pins_party_on_deck_then_fight_starts_on_ground()
        {
            var sim = RescueBalanceTests.NewSim(3);
            sim.RescueBoard(); var R = sim.Rescue;
            Assert.True(R.Voyage);
            Assert.False(sim.RescueOn);
            sim.Mode = GameMode.Dialogue;
            for (int i = 0; i < 30; i++) sim.Step(1 / 30f);
            Assert.True(R.BoatU > 0);
            SuolongGorge.BoatPose(R.BoatU, out var bp, out _, out _, out _);
            Assert.True(System.MathF.Abs(sim.Player.Pos.Y - (bp.Y + SuolongGorge.DeckY)) < 1f);
            sim.RescueAmbush();
            for (int i = 0; i < 30 * 7; i++) sim.Step(1 / 30f);
            Assert.True(R.BoatU >= 1.99f);
            sim.StartFight(Sim.RescueKind);
            Assert.False(sim.Rescue.Voyage);
            Assert.True(sim.RescueOn);
            Assert.Equal(5, sim.Rescue.Eyes.Count);
        }

        [Fact] public void Other_fight_exits_rescue_state()
        {
            var sim = Start();
            sim.StartFight("puppet");
            Assert.Null(sim.Rescue);
            Assert.False(sim.Actors.Any(a => sim.IsRescueEye(a)));
        }

        [Fact] public void Journey_ch5_end_sets_flag_and_quest_line()
        {
            var j = new JourneyState(); j.NewGame();
            foreach (var f in new[] { "exam_started", "exam_done", "ch2_done", "jindan_breakthrough", "town_story_started", "town_story_done", "hunt_started", "hunt_done" }) j.SetFlagTrue(f);
            j.Stage = "map";
            string before = j.QuestLine();
            j.OnCh5End();
            Assert.True(j.Flag("rescue_done"));
            Assert.NotEqual(before, j.QuestLine());
        }

        [Fact] public void Story5_has_all_sections()
        {
            var L = RescueBalanceTests.Story5(); Assert.NotNull(L);
            foreach (var k in new[] { "deacon_call", "rescue_voyage", "rescue_ambush", "rescue_end_clean", "rescue_end_loss", "rescue_end_heavy", "rescue_epilogue" })
                Assert.True(L.Section(k) != null && L.Section(k).Count > 0, k);
            foreach (var k in new[] { "start", "eye_break", "pulse_warn", "time60", "timeout", "all_broken", "hunters", "rout_rally", "all_down", "boss_dead_late" })
                Assert.True(L.Bark(k) != null && L.Bark(k).Count > 0, k);
        }
    }
}
