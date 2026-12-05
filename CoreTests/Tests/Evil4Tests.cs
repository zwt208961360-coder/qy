using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>邪道第四章 断云谷夺丹(Sim.Evil4.cs): 三方混战、潜伏察觉、污旗、夺丹读条、脱身。与 HuntTests 共用串行组(HB/E4 为静态调参表, 本组不改)。</summary>
    [Collection("HuntSerial")]
    public class Evil4Tests
    {
        static StoryLines Lines(string file)
        {
            var dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            {
                var p = Path.Combine(dir, "UnityProject", "Assets", "_Qingyun", "Data", file);
                if (File.Exists(p)) return StoryLines.Parse(File.ReadAllText(p));
            }
            return null;
        }

        static Sim Start(int seed = 5)
        {
            var sim = new Sim(null, new ValleyEnv(), new SimEvents(), new Rng(seed)); sim.EnvFactory = k => k == Sim.HuntScene ? new ValleyEnv() : new WorldEnv { Kind = k };
            sim.CreatePlayer(); sim.Story4 = Lines("story4_lines.json"); sim.StoryE4 = Lines("evil4_lines.json");
            sim.StartFight(Sim.Evil4Kind); sim.Ready = 0;
            return sim;
        }

        static void Put(Sim sim, Actor a, float x, float z) { a.Pos = new Vec3(x, sim.FloorAt(x, z), z); a.Vel = Vec3.Zero; a.Fly = false; a.OnGround = true; }

        static void KillBeast(Sim sim)
        {
            var H = sim.Hunt;
            foreach (var p in H.Plates) sim.KillActor(p.A); for (int i = 0; i < 20; i++) sim.Step(1 / 60f);
            H.Body.Hp = 5; sim.HurtActor(H.Body, 500, H.Body.Chest + new Vec3(0, -30, 0));
            for (int i = 0; i < 60 * 3 && !sim.Evil4.DanOut; i++) sim.Step(1 / 60f);
        }

        [Fact] public void Evil4_lines_have_every_section_and_bark_the_chapter_uses()
        {
            var L = Lines("evil4_lines.json"); Assert.NotNull(L);
            foreach (var s in new[] { "intro", "end_base", "end_unseen", "end_seen", "end_lin_dead", "end_lin_alive", "end_heavy", "end_taint", "end_killed", "end_tujiu_dead", "end_crow_dead", "epilogue" }) Assert.NotEmpty(L.Section(s));
            foreach (var b in new[] { "start", "near_death", "noticed", "taint", "flag_tainted", "allies_strike", "dan_out", "harvest", "dan_lost", "grab", "dan_stolen", "chase", "hold", "escape" })
                Assert.True(L.Bark(b) != null && L.Bark(b).Count > 0, "missing bark " + b);
            Assert.Contains(L.Section("end_killed"), l => l.Text.Contains("{0}"));
        }

        [Fact] public void Setup_is_a_three_way_fight()
        {
            var sim = Start(); var H = sim.Hunt; var E = sim.Evil4;
            Assert.True(sim.Evil4On); Assert.True(sim.HuntOn); Assert.True(H.Rival); Assert.IsType<ValleyEnv>(sim.Env);
            Assert.Equal("mohan", sim.Player.Tag); Assert.Equal(Team.Player, sim.Player.Team);
            Assert.Equal(Team.Wild, H.Body.Team); Assert.All(H.Plates, p => Assert.Equal(Team.Wild, p.A.Team));
            Assert.Equal(7, H.Party.Count); Assert.All(H.Party, a => Assert.Equal(Team.Enemy, a.Team));
            Assert.Equal(2, E.Allies.Count); Assert.All(E.Allies, a => Assert.Equal(Team.Player, a.Team));
            Assert.Equal(4, H.Flags.Count); Assert.False(E.Exposed);
            Assert.True(sim.EndT >= 99f, "result is held until the escape");
        }

        [Fact] public void Righteous_cannot_see_the_lurkers_until_exposed()
        {
            var sim = Start(); var H = sim.Hunt; var E = sim.Evil4; var P = sim.Player; var lin = H.Party[0];
            Assert.False(sim.CanSee(lin, P)); Assert.False(sim.CanSee(E.Tujiu, lin));
            Assert.True(sim.CanSee(lin, H.Body)); Assert.True(sim.CanSee(P, lin));
            sim.HurtActor(lin, 1, P.Chest);      // 墨寒偷袭林霜 = 暴露
            Assert.True(E.Exposed);
            Assert.True(sim.CanSee(lin, P)); Assert.True(sim.CanSee(E.Tujiu, lin));
        }

        static float GainAt(Sim sim, float x, float z, bool zhefu)
        {
            var H = sim.Hunt; var E = sim.Evil4; var P = sim.Player; var lin = H.Party[0];
            foreach (var a in H.Party) a.Gone = a != lin;
            foreach (var a in E.Allies) a.Gone = true;
            Put(sim, P, x, z); Put(sim, lin, x + 30, z);
            P.ZhefuT = zhefu ? 5f : 0f; E.Suspicion = 0;
            sim.Step(1 / 60f);
            return E.Gain;
        }

        [Fact] public void Suspicion_rises_near_lin_less_in_fog_and_not_at_all_under_zhefu()
        {
            var sim = Start();
            float ox = 40, oz = 60; Assert.False(Sim.InValleyFog(new Vec3(ox, sim.FloorAt(ox, oz), oz), sim.FloorAt(ox, oz)));
            var f = E4.Fog[0]; Assert.True(Sim.InValleyFog(new Vec3(f.X, sim.FloorAt(f.X, f.Z), f.Z), sim.FloorAt(f.X, f.Z)));
            float open = GainAt(sim, ox, oz, false);
            float fog = GainAt(sim, f.X, f.Z, false);
            float hid = GainAt(sim, ox, oz, true);
            Assert.True(open > 0, "lin should sense mohan 30m away in the open");
            Assert.True(fog < open * .7f, $"fog should hide: fog {fog} open {open}");
            Assert.Equal(0f, hid);
        }

        [Fact] public void Tainting_a_flag_breaks_the_formation_and_blocks_planting()
        {
            var sim = Start(); var H = sim.Hunt; var E = sim.Evil4; var P = sim.Player; sim.T.God = true;
            foreach (var g in H.Flags) g.Planted = true; H.Formation = true;
            var f = H.Flags[2];
            for (int i = 0; i < 60 * (E4.TAINT_T + 1) && !f.Tainted; i++) { Put(sim, P, f.Pos.X + 1, f.Pos.Z); sim.Step(1 / 60f); }
            Assert.True(f.Tainted); Assert.Equal(1, E.Taints); Assert.True(E.Alert);
            Assert.False(H.Formation); Assert.True(H.FormationBroken); Assert.False(f.Planted);
            for (int i = 0; i < 60 * 6; i++) { Put(sim, P, 0, 200); sim.Step(1 / 60f); }
            Assert.False(f.Planted); Assert.Null(f.Planter);
        }

        [Fact] public void Grabbing_the_dan_exposes_and_hits_interrupt_the_channel()
        {
            var sim = Start(); var H = sim.Hunt; var E = sim.Evil4; var P = sim.Player; sim.T.God = true;
            KillBeast(sim); Assert.True(H.Dead); Assert.True(E.DanOut);
            Put(sim, P, E.DanPos.X + 1, E.DanPos.Z); sim.Step(1 / 60f);
            Assert.True(E.PlayerChan > 0);
            E.PlayerChan = .8f; E.RightChan = 0; sim.T.God = false; sim.HurtActor(P, 1, H.Party[0].Chest); sim.T.God = true;
            Assert.InRange(E.PlayerChan, .3f, .5f);
            for (int i = 0; i < 60 * (E4.PLAYER_CHAN_T + 1) && !E.DanTaken; i++) { Put(sim, P, E.DanPos.X + 1, E.DanPos.Z); sim.Step(1 / 60f); }
            Assert.True(E.DanTaken); Assert.True(E.Exposed);
            Assert.All(H.Party.Where(a => !a.Dead), a => Assert.Equal(sim.Evil4Chaser(a) ? "player" : null, a.Ai.Prefer));
            Assert.True(E.VeilUntil > sim.Time, "屠九's blood mist covers the grab");
            var lin = H.Party.First(a => a.Kind == "lin"); Put(sim, lin, P.Pos.X - 40, P.Pos.Z);
            Assert.False(sim.CanSee(lin, P));      // 血雾里看不见
            sim.Time = E.VeilUntil + .1f;
            Assert.True(sim.CanSee(lin, P));       // 血雾一散: 追兵咬住墨寒
        }

        [Fact] public void Carrying_the_dan_does_not_slow_mohan()
        {
            var sim = Start(); var E = sim.Evil4; var P = sim.Player; sim.T.God = true;
            float Speed()
            {
                Put(sim, P, E4.LurkSpawn.X, E4.LurkSpawn.Z + 40); P.Input.CamYaw = MathF.PI; P.Input.Forward = true;
                for (int i = 0; i < 60; i++) sim.Step(1 / 60f);
                var p0 = P.Pos; for (int i = 0; i < 30; i++) sim.Step(1 / 60f);
                P.Input.Forward = false; return Sim.FlatDist(p0, P.Pos);
            }
            float free = Speed();
            KillBeast(sim); E.DanTaken = true; E.DanTakenT = sim.Time;
            float laden = Speed();
            Assert.True(laden > free * .9f, $"laden {laden} free {free}");
        }

        [Fact] public void Chasers_close_in_after_the_grab()
        {
            var sim = Start(); var H = sim.Hunt; var E = sim.Evil4; var P = sim.Player; sim.T.God = true;
            KillBeast(sim);
            for (int i = 0; i < 60 * (E4.PLAYER_CHAN_T + 2) && !E.DanTaken; i++) { Put(sim, P, E.DanPos.X + 1, E.DanPos.Z); sim.Step(1 / 60f); }
            Assert.True(E.DanTaken);
            var lin = H.Party.First(a => a.Kind == "lin"); Assert.True(sim.Evil4Chaser(lin)); Assert.Equal("player", lin.Ai.Prefer);
            Assert.True(lin.Ling >= lin.MaxLing * E4.CHASE_LING - 1f, "chasers refill spirit power to pursue");
            Put(sim, P, E4.Exit.X, E4.Exit.Z - 60); Put(sim, lin, E4.Exit.X + 30, E4.Exit.Z - 160);
            float d0 = Sim.FlatDist(lin.Pos, P.Pos);
            for (int i = 0; i < 60 * 4; i++) { Put(sim, P, E4.Exit.X, E4.Exit.Z - 60); sim.Step(1 / 60f); }
            float d1 = Sim.FlatDist(lin.Pos, P.Pos); Assert.True(d1 < d0 - 20f, $"lin should pursue: {d0} -> {d1}");
        }

        [Fact] public void Beast_starts_near_death_and_never_breaks_out()
        {
            var sim = Start(); var H = sim.Hunt;
            Assert.All(H.Plates, p => Assert.True(p.Broken));
            Assert.InRange(H.Body.Hp / H.Body.MaxHp, E4.START_HP_K - .01f, E4.START_HP_K + .01f);
            Assert.True(H.Formation); Assert.Equal(4, H.FlagsPlanted);
            Assert.All(H.Party, a => Assert.True(Sim.FlatDist(a.Pos, H.Pos) < 30f, a.Name + " should stand around the beast"));
            H.Body.Hp = H.Body.MaxHp * .02f; float hp0 = H.Body.Hp;
            for (int i = 0; i < 60 * 3; i++) sim.Step(1 / 60f);
            Assert.False(H.Enraged); Assert.NotEqual(BeastAct.Run, H.Act);
        }

        [Fact] public void Righteous_sealing_the_dan_fails_the_chapter()
        {
            var sim = Start(); var H = sim.Hunt; var E = sim.Evil4; var P = sim.Player; sim.T.God = true; string failed = null; sim.OnEvilFailed = t => failed = t;
            KillBeast(sim); Assert.True(E.DanOut);
            for (int i = 0; i < 60 * (E4.RIGHT_CHAN_T + 3) && failed == null; i++)
            {
                Put(sim, P, E4.LurkSpawn.X, E4.LurkSpawn.Z);
                if (E.Harvester != null) Put(sim, E.Harvester, E.DanPos.X + 1, E.DanPos.Z);
                sim.Step(1 / 60f);
            }
            Assert.NotNull(failed); Assert.True(E.DanLost); Assert.Contains("妖丹", failed); Assert.False(E.DanTaken);
        }

        [Fact] public void Reaching_the_pass_with_the_dan_wins()
        {
            var sim = Start(); var E = sim.Evil4; var P = sim.Player; sim.T.God = true; bool won = false; sim.OnFightWon = () => won = true;
            KillBeast(sim);
            for (int i = 0, n = (int)(60 * (E4.PLAYER_CHAN_T + 1)); i < n && !E.DanTaken; i++) { Put(sim, P, E.DanPos.X + 1, E.DanPos.Z); sim.Step(1 / 60f); if (sim.Freeze > 0) n++; }      // 顿帧时读条不走, 不算在时限里
            Assert.True(E.DanTaken); Assert.False(won);
            foreach (var a in sim.Hunt.Party) a.Gone = true;      // 追兵不在场: 只验雾门计时
            for (int i = 0; i < 30 && E.HoldT <= 0; i++) { Put(sim, P, E4.Exit.X, E4.Exit.Z); sim.Step(1 / 60f); }      // 取丹那一下的顿帧还没过完时这一帧不走
            Assert.True(E.HoldT > 0); Assert.False(E.Escaped);
            for (int i = 0; i < 60 * 2; i++) { Put(sim, P, E4.Exit.X, E4.Exit.Z); sim.Step(1 / 60f); }
            Assert.False(won); Assert.False(E.Escaped, "must hold at the pass");
            for (int i = 0; i < 60 * (E4.EXIT_HOLD + 3) && !won; i++) { Put(sim, P, E4.Exit.X, E4.Exit.Z); sim.Step(1 / 60f); }
            Assert.True(E.Escaped); Assert.True(won);
        }

        [Fact] public void Getting_hit_at_the_pass_sets_the_mist_gate_back()
        {
            var sim = Start(); var E = sim.Evil4; var P = sim.Player; var H = sim.Hunt;
            KillBeast(sim);
            E.DanTaken = true; E.DanTakenT = sim.Time; E.Exposed = true; E.HoldT = 5f;
            Put(sim, P, E4.Exit.X, E4.Exit.Z);
            sim.HurtActor(P, 5, H.Party[0].Chest);
            Assert.InRange(E.HoldT, 5f - E4.HOLD_HIT_LOSS - .01f, 5f - E4.HOLD_HIT_LOSS + .01f);
        }

        [Fact] public void Pacing_changes_apply_only_to_the_rival_hunt()
        {
            var sim = Start(); Assert.Equal(E4.NO_BREAKOUT, sim.Hunt.EnrageAt);
            var r = new Sim(null, new ValleyEnv(), new SimEvents(), new Rng(2)); r.EnvFactory = k => k == Sim.HuntScene ? new ValleyEnv() : new WorldEnv { Kind = k };
            r.CreatePlayer(); r.StartFight(Sim.HuntKind);
            Assert.False(r.Hunt.Rival); Assert.Equal(HB.ENRAGE_K, r.Hunt.EnrageAt); Assert.False(r.Evil4On);
        }

        /// <summary>同境界白板一致: 两条线的第四章是同一场围猎 —— 正道七人境界、小境界、气血 / 灵力上限一致, 开局满血; 撼山兕气血上限相同(濒死只体现在余血)。</summary>
        [Fact] public void Rival_party_matches_the_righteous_hunt_party()
        {
            var sim = Start();
            var r = new Sim(null, new ValleyEnv(), new SimEvents(), new Rng(2)); r.EnvFactory = k => k == Sim.HuntScene ? new ValleyEnv() : new WorldEnv { Kind = k };
            r.CreatePlayer(); r.StartFight(Sim.HuntKind);
            Assert.Equal(r.Hunt.Party.Count, sim.Hunt.Party.Count);
            for (int i = 0; i < r.Hunt.Party.Count; i++)
            {
                Actor a = sim.Hunt.Party[i], b = r.Hunt.Party[i];
                Assert.Equal(b.Kind, a.Kind); Assert.Equal(b.Realm, a.Realm); Assert.Equal(b.Stage, a.Stage);
                Assert.Equal(b.MaxHp, a.MaxHp, 3); Assert.Equal(b.MaxLing, a.MaxLing, 3); Assert.Equal(a.MaxHp, a.Hp, 3);
            }
            Assert.Equal(r.Hunt.Body.MaxHp, sim.Hunt.Body.MaxHp, 3);
            Assert.Equal(sim.Hunt.Body.MaxHp * E4.START_HP_K, sim.Hunt.Body.Hp, 1);
        }

        [Fact] public void Leaving_for_another_fight_turns_evil4_off()
        {
            var sim = Start(); Assert.True(sim.Evil4On);
            sim.StartFight("puppet");
            Assert.False(sim.Evil4On); Assert.Null(sim.Hunt);
        }
    }
}
