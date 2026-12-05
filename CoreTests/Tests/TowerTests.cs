using System;
using System.Linq;
using Qingyun.Core;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>试剑塔(Sim.Tower.cs): 十二层都开得起来、各层胜负条件、塔主三相、进度存档、离塔换回陆沉。</summary>
    public class TowerTests
    {
        static Sim NewSim(RecordingEvents ev, int seed = 3)
        {
            var sim = new Sim(null, null, ev, new Rng(seed)); sim.CreatePlayer(); return sim;
        }

        static (Sim sim, Func<bool> won, Func<string> failed) Start(int floor, string sect = "qingyun")
        {
            var ev = new RecordingEvents(); var sim = NewSim(ev); bool w = false; string f = null;
            sim.OnFightWon = () => w = true; sim.OnTowerFailed = t => f = t;
            sim.TowerSect = sect; sim.StartFight(Sim.TowerPrefix + floor);
            return (sim, () => w, () => f);
        }

        static void KillFoes(Sim sim) { foreach (var a in sim.Actors.ToList()) if (a.Team == Team.Enemy && !a.Dead && !a.Gone && !a.Phantom) sim.KillActor(a); }

        [Fact] public void Every_floor_starts_with_hero_foes_and_goal()
        {
            Assert.Equal(12, Sim.TowerFloorCount);
            for (int n = 1; n <= Sim.TowerFloorCount; n++)
                foreach (var sect in Sects.Ids)
                {
                    var (sim, _, _) = Start(n, sect); var F = Sim.TowerFloors[n]; var P = sim.Player;
                    Assert.True(sim.TowerOn, "floor " + n);
                    Assert.Same(P, sim.TowerHero); Assert.Equal(Sim.TowerTag, P.Tag); Assert.Equal(sect, P.Sect);
                    Assert.Equal(F.PRealm, P.Realm); Assert.Equal(F.PStage, P.Stage); Assert.True(P.Loadout.Mist, "X skill on " + sect);
                    Assert.Equal(P.MaxHp, P.Hp); Assert.True(P.MaxHp > 0);
                    Assert.Equal(GameMode.Fight, sim.Mode); Assert.True(sim.HasFoes);
                    Assert.True(sim.TowerFoesAlive > 0, "floor " + n + " has foes");
                    Assert.All(sim.TowerFoes, a => { Assert.Equal(Team.Enemy, a.Team); Assert.False(string.IsNullOrEmpty(a.Sect)); Assert.True(a.MaxHp > 0); });
                    Assert.Equal(F.Scene == "cloud", sim.AirOnly);
                    Assert.False(string.IsNullOrEmpty(F.Goal)); Assert.False(string.IsNullOrEmpty(F.Intro));
                    if (F.Kind == TowerGoal.Protect) Assert.NotNull(sim.TowerWard);
                    if (F.Kind == TowerGoal.Boss) { Assert.NotNull(sim.TowerBoss); Assert.Equal(3, sim.TowerBoss.Realm); Assert.Equal(1, sim.TowerBossPhase); }
                    sim.Run(3f);      // 开打几秒不抛异常
                }
        }

        [Fact] public void Defeat_floors_win_when_all_foes_fall()
        {
            foreach (var n in new[] { 1, 2, 3, 4, 6, 8, 9, 11 })
            {
                var (sim, won, failed) = Start(n); sim.T.God = true;
                sim.Run(2.5f); Assert.False(won());
                KillFoes(sim); sim.Run(3f);
                Assert.True(sim.TowerCleared, "floor " + n); Assert.True(won(), "floor " + n); Assert.Null(failed());
                Assert.True(sim.TowerClearT > 0); Assert.Equal(GameMode.Wait, sim.Mode);
            }
        }

        [Fact] public void Survive_floor_wins_on_timer_and_birds_do_not_count()
        {
            var (sim, won, failed) = Start(5); sim.T.God = true;
            Assert.Equal(3, sim.TowerFoes.Count); Assert.All(sim.TowerFoes, a => Assert.True(a.Loadout.Yudeng));
            var P = sim.Player;
            void Hold(float s) { for (int i = 0; i < s * 60; i++) { if (!P.Dead) P.Hp = P.MaxHp; sim.Step(1 / 60f); } }      // 汲血绕过 God: 手动保命
            Hold(30f); Assert.False(won()); Assert.True(sim.TowerLeft > 0);
            for (int k = 0; k < 60 && !won() && sim.FightT < Sim.TowerFloors[5].Limit + 4; k++) Hold(1f);      // 按战斗时钟(顿帧/减速会让它慢于真实时间)
            Assert.True(sim.TowerCleared, $"mode={sim.Mode} t={sim.FightT} dead={P.Dead} failed={sim.TowerFailed} alive={sim.TowerFoesAlive}");Assert.True(won()); Assert.Null(failed());
            Assert.All(sim.TowerFoes, a => Assert.True(a.Dead || a.Gone));
        }

        [Fact] public void Survive_floor_also_wins_by_killing_the_lamp_keepers()
        {
            var (sim, won, _) = Start(5); sim.T.God = true; sim.Run(4f);
            KillFoes(sim); sim.Run(3f);
            Assert.True(won()); Assert.True(sim.TowerClearT < 10);
        }

        [Fact] public void Protect_floor_waves_hold_win_until_timer_and_ward_death_fails()
        {
            var (sim, won, failed) = Start(7); sim.T.God = true; var W = sim.TowerWard;
            Assert.Equal(Team.Player, W.Team); Assert.Equal(1, W.Realm); Assert.Equal(StatsOf(sim, W).MaxHp, W.MaxHp, 1);      // 周牧: 筑基白板气血 + 自己的功法, 不另乘系数
            sim.Run(3f); KillFoes(sim); sim.Run(4f);
            Assert.False(won()); Assert.False(sim.TowerCleared);      // 第二拨还没来: 不能提前结算
            Assert.True(sim.TowerWavesPending);
            for (int i = 0; i < 60 * 60 && !won(); i++) { W.Hp = W.MaxHp; if (i % 30 == 0) KillFoes(sim); sim.Step(1 / 60f); }
            Assert.True(won()); Assert.Null(failed());

            var (s2, won2, failed2) = Start(7); s2.T.God = true; s2.Run(3f);
            s2.KillActor(s2.TowerWard); s2.Run(.2f);
            Assert.True(s2.TowerFailed); Assert.NotNull(failed2()); Assert.Contains("周牧", failed2()); Assert.False(won2()); Assert.Equal(GameMode.Wait, s2.Mode);
        }

        [Fact] public void Ward_stays_put_while_breaking_through()
        {
            var (sim, _, _) = Start(7); sim.T.God = true; var W = sim.TowerWard; var p0 = W.Pos;
            for (int i = 0; i < 60 * 15; i++) { W.Kb = Vec3.Zero; sim.Step(1 / 60f); }      // 只验他自己不走动; 挨打被击退不算(2026-12-06: 开五行后劫道人妙诀/掌诀带定身、湿、缠, 打中更多, 击退累计会超 3 米)
            Assert.True(Sim.FlatDist(p0, W.Pos) < 3f, "ward drifted " + Sim.FlatDist(p0, W.Pos));
        }

        [Fact] public void Time_attack_fails_when_time_runs_out_and_wins_if_fast()
        {
            var (sim, won, failed) = Start(10); sim.T.God = true;
            Assert.Equal(4, sim.TowerFoes.Count);
            var P = sim.Player; sim.Run(2.5f);
            foreach (var a in sim.TowerFoes) { a.Hp = a.MaxHp = 9999; }      // 杀不完
            for (int i = 0; i < 60 * (sim.TowerLimit(Sim.TowerFloors[10]) + 60) && !sim.TowerFailed; i++) { P.Hp = P.MaxHp; sim.Step(1 / 60f); }      // 汲血绕过 God: 手动保命
            Assert.True(sim.TowerFailed, $"mode={sim.Mode} t={sim.FightT}"); Assert.Contains("时限", failed()); Assert.False(won()); Assert.Equal(GameMode.Wait, sim.Mode);

            var (s2, won2, failed2) = Start(10); s2.T.God = true; s2.Run(10f); KillFoes(s2); s2.Run(3f);
            Assert.True(won2(), $"cleared={s2.TowerCleared} failed={s2.TowerFailed}:{failed2()} mode={s2.Mode} alive={s2.TowerFoesAlive} hero={s2.Player?.Hp} dead={s2.Player?.Dead} endT={s2.EndT}"); Assert.Null(failed2());
        }

        [Fact] public void Hero_death_is_game_over_not_a_win()
        {
            var (sim, won, failed) = Start(1); sim.Run(2.5f); var P = sim.Player;
            for (int i = 0; i < 40 && !P.Dead; i++) { P.Invuln = 0; P.Qi = 0; sim.HurtActor(P, 50, P.Chest + new Vec3(0, 0, -3)); sim.Step(1 / 60f); }
            Assert.True(P.Dead); Assert.Equal(GameMode.Dead, sim.Mode);
            sim.Run(3f); Assert.False(won()); Assert.False(sim.TowerCleared);
        }

        [Fact] public void Boss_shifts_sect_through_three_phases_and_falls()
        {
            var (sim, won, _) = Start(12); sim.T.God = true; var B = sim.TowerBoss; sim.Run(2.5f);
            Assert.Equal("qingyun", B.Sect);
            B.Hp = B.MaxHp * (TowerTune.BossPhase2 - .05f); sim.Run(.1f);
            Assert.Equal(2, sim.TowerBossPhase); Assert.Equal("wudu", B.Sect); Assert.Empty(B.Swords); Assert.Equal(2, B.Orbs.Count);
            Assert.Equal(3, sim.TowerFoes.Count); Assert.Equal(StatsOf(sim, B).MaxHp, B.MaxHp, 1);      // 换相后仍是本境界白板 + 本相功法
            B.Invuln = 0; B.Hp = B.MaxHp * (TowerTune.BossPhase3 - .05f); sim.Run(.1f);
            Assert.Equal(3, sim.TowerBossPhase); Assert.Equal("fengyu", B.Sect); Assert.True(B.Loadout.Youming);
            Assert.False(won());
            sim.KillActor(B); sim.Run(3f);
            Assert.True(won()); Assert.True(sim.TowerCleared);      // 雾傀还活着也算赢(散去)
        }

        [Fact] public void Mist_fortress_holds_until_dispersed()
        {
            var (sim, _, _) = Start(6); sim.T.God = true;
            var fort = sim.Mists.Where(m => m.On && m.Life > 1000).ToList();
            Assert.Equal(TowerTune.FoeN[6] + 1, fort.Count); Assert.All(fort, m => Assert.Equal(Team.Enemy, m.Team));      // 每名守城人脚下一团 + 后方一团
            sim.Run(3f); var m0 = fort[0]; Assert.True(m0.Life > 1000);
            sim.Disperse(m0.C, 2f, Team.Player); sim.Run(1.2f);
            Assert.False(m0.On);
        }

        [Fact] public void Proxy_hero_fights_on_its_own()
        {
            var (sim, _, _) = Start(1); sim.TowerProxyHero(.8f); var H = sim.TowerHero;
            Assert.False(H.IsPlayer); Assert.Null(sim.Player);
            sim.Run(20f);
            Assert.True(sim.TowerCleared || H.Dead || sim.TowerFoes.Any(a => a.Hp < a.MaxHp) || H.Hp < H.MaxHp, "someone should have been hit");
        }

        [Fact] public void Leaving_tower_restores_lu_chen_and_stories()
        {
            var ev = new RecordingEvents(); var sim = NewSim(ev); var s1 = new StoryLines(); sim.Story1 = s1;
            sim.TowerSect = "fengyu"; sim.StartFight("tower_3");
            Assert.Equal("断弦", sim.Player.Name); Assert.NotSame(s1, sim.Story1);
            sim.StartFight("puppet");
            Assert.False(sim.TowerOn); Assert.Null(sim.TowerCur); Assert.Same(s1, sim.Story1);
            Assert.Equal("陆沉", sim.Player.Name); Assert.NotEqual(Sim.TowerTag, sim.Player.Tag); Assert.Equal("", sim.Player.Sect);
            sim.TowerSect = "xindeng"; sim.StartFight("tower_1"); sim.RestoreHero();
            Assert.Equal("陆沉", sim.Player.Name); Assert.Same(s1, sim.Story1);
        }

        [Fact] public void Retry_rebuilds_the_floor()
        {
            var (sim, _, _) = Start(6); sim.Run(3f); KillFoes(sim); sim.Run(3f);
            sim.StartFight(sim.FightKind);
            Assert.False(sim.TowerCleared); Assert.Equal(TowerTune.FoeN[6], sim.TowerFoesAlive); Assert.Equal(GameMode.Fight, sim.Mode);
            Assert.Equal(1, sim.Actors.Count(a => a.IsPlayer));
        }

        [Fact] public void Progress_unlocks_and_roundtrips()
        {
            var p = new TowerProgress();
            for (int n = 1; n <= Sim.TowerFloorCount; n++) Assert.True(p.Unlocked(n));      // 全新进度: 十二层全开放
            Assert.True(p.Clear(1, 40f, "qingyun")); Assert.True(p.ClearedFloor(1)); Assert.False(p.ClearedFloor(3));
            Assert.False(p.Clear(1, 50f, "wudu")); Assert.Equal(40f, p.BestOf(1));
            Assert.True(p.Clear(1, 31.5f, "wudu")); Assert.Equal(31.5f, p.BestOf(1));
            p.Clear(2, 70f, "fengyu");
            var q = TowerProgress.Load(p.Save());
            Assert.Equal(2, q.Highest); Assert.Equal(31.5f, q.BestOf(1), 2); Assert.Equal(70f, q.BestOf(2), 2); Assert.Equal(-1, q.BestOf(3));
            Assert.Equal(1, q.SectBest("qingyun")); Assert.Equal(2, q.SectBest("fengyu")); Assert.Equal(0, q.SectBest("xindeng"));
            Assert.Equal(0, TowerProgress.Load("garbage{").Highest); Assert.Equal(0, TowerProgress.Load("").Highest);
            Assert.False(p.Unlocked(13)); Assert.False(p.Unlocked(0));
        }

        /// <summary>同一份功法在一个新 Sim 里按白板重算的属性(气血/法力/护体真气/威力)。</summary>
        static Actor StatsOf(Sim sim, Actor A)
        {
            var fresh = new Sim(null, null, new RecordingEvents(), new Rng(3)); var Q = fresh.CreatePlayer();
            Q.Realm = A.Realm; Q.Stage = A.Stage; Q.Gongfa.Clear(); Q.Gongfa.AddRange(A.Gongfa); Q.Sect = A.Sect; fresh.CalcStats(Q); return Q;
        }

        [Fact] public void Same_realm_baseline_everywhere_no_hidden_scaling()
        {
            // 硬规矩: 同境界同小境界的白板属性一律由 T.REALMS / T.STAGES(+ 功法)决定, 塔里任何层、任何门派都不另乘系数。
            for (int n = 1; n <= Sim.TowerFloorCount; n++)
                foreach (var sect in Sects.Ids)
                {
                    var (sim, _, _) = Start(n, sect);
                    var all = sim.Actors.Where(a => !a.Dead && !a.Gone && !a.Phantom && a.Realm > 0).ToList();
                    foreach (var A in all)
                    {
                        var Q = StatsOf(sim, A); string who = $"F{n} {sect} {A.Name}";
                        Assert.True(MathF.Abs(Q.MaxHp - A.MaxHp) < .6f, who + " hp " + A.MaxHp + " vs " + Q.MaxHp);
                        Assert.True(MathF.Abs(Q.MaxLing - A.MaxLing) < .6f, who + " ling " + A.MaxLing + " vs " + Q.MaxLing);
                        Assert.True(MathF.Abs(Q.MaxQi - A.MaxQi) < .6f, who + " qi " + A.MaxQi + " vs " + Q.MaxQi);
                        Assert.Equal(Q.St.Pow, A.St.Pow, 3);
                    }
                }
        }

        [Fact] public void Original_lineups_same_for_every_sect()
        {
            // 编成是设计的一部分: 每层人数与在场者对四派一样(原设计 179a296), 难度只靠境界 / 功法 / AI / 时限调。按门派不同的时限必须写在层目标里。
            int[] start = { 0, 1, 1, 1, 1, 3, 2, 2, 2, 1, 4, 3, 1 };
            foreach (var sect in Sects.Ids)
                for (int n = 1; n <= Sim.TowerFloorCount; n++)
                {
                    var (sim, _, _) = Start(n, sect);
                    Assert.True(start[n] == sim.TowerFoes.Count, $"F{n} {sect}: {sim.TowerFoes.Count}");
                }
            foreach (var sect in Sects.Ids)
            {
                var (w7, _, _) = Start(7, sect); w7.T.God = true; var W = w7.TowerWard;
                for (int i = 0; i < 60 * 45; i++) { W.Hp = W.MaxHp; w7.Player.Hp = w7.Player.MaxHp; w7.Step(1 / 60f); }
                Assert.Equal(4, w7.TowerFoes.Count);      // 甲乙开场, 丙、丁陆续到
                var (m, _, _) = Start(8, sect); Assert.Equal(new[] { 2, 2 }, m.TowerFoes.Select(a => a.Realm).ToArray());      // 两名结丹僧人
                var (e, _, _) = Start(11, sect); Assert.All(e.TowerFoes, a => Assert.Equal(2, a.Realm)); Assert.NotNull(e.TowerAlly);
                var (b, _, _) = Start(12, sect); Assert.Equal(3, b.TowerBoss.Realm); Assert.Equal(2, b.TowerHero.Realm); Assert.Equal(2, b.TowerHero.Stage);      // 结丹后期挑元婴
            }
            Assert.Contains("四名", Sim.TowerFloors[10].Goal); Assert.Contains("三名结丹", Sim.TowerFloors[11].Goal); Assert.Contains("两名结丹", Sim.TowerFloors[8].Goal);
            var (s9, _, _) = Start(9, "qingyun"); Assert.Equal(2, s9.TowerFoes[0].Realm); Assert.Equal(2, s9.TowerFoes[0].Stage);      // 结丹后期
            for (int si = 0; si < 4; si++)
            {
                string sect = Sects.Ids.First(x => TowerTune.SectIdx(x) == si);
                var (q5, _, _) = Start(5, sect); float l5 = q5.TowerLimit(Sim.TowerFloors[5]);
                if (MathF.Abs(l5 - Sim.TowerFloors[5].Limit) > .5f) Assert.Contains(l5.ToString("0") + " 秒", Sim.TowerFloors[5].Goal);
                var (q10, _, _) = Start(10, sect); float l10 = q10.TowerLimit(Sim.TowerFloors[10]);
                if (MathF.Abs(l10 - Sim.TowerFloors[10].Limit) > .5f) Assert.Contains(l10.ToString("0") + " 秒", Sim.TowerFloors[10].Goal);
            }
        }

        /// <summary>每层主角站着不动都必须输(战死 / 周牧倒下 / 时限到); 存活层除外——站桩撑过时限本就是该层的胜法之一, 但站桩不该稳赢。</summary>
        [Fact] public void Idle_hero_loses()
        {
            for (int n = 1; n <= Sim.TowerFloorCount; n++)
            {
                if (Sim.TowerFloors[n].Kind == TowerGoal.Survive) continue;
                foreach (var sect in new[] { "qingyun", "fengyu" })
                {
                    var (sim, won, _) = Start(n, sect); var P = sim.Player;
                    for (int i = 0; i < 60 * 240 && !won() && !sim.TowerFailed && !P.Dead; i++) sim.Step(1 / 60f);
                    Assert.False(won(), $"F{n} {sect}: idle hero won");
                    Assert.True(sim.TowerFailed || P.Dead, $"F{n} {sect}: idle hero neither died nor failed by t={sim.FightT}");
                }
            }
        }

        [Fact] public void Floor_kind_parsing()
        {
            Assert.Null(Sim.TowerFloorOf("puppet")); Assert.Null(Sim.TowerFloorOf("tower_0")); Assert.Null(Sim.TowerFloorOf("tower_13")); Assert.Null(Sim.TowerFloorOf("tower_x"));
            Assert.Equal(7, Sim.TowerFloorOf("tower_7").N);
            for (int n = 1; n <= 12; n++) Assert.StartsWith("试剑塔 · 第", Sim.TowerFloors[n].Title);
        }
    }
}
