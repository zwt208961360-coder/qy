using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    static class H
    {
        public static string Root()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !Directory.Exists(Path.Combine(d.FullName, "UnityProject"))) d = d.Parent;
            return d.FullName;
        }
        public static string Data(string f) => File.ReadAllText(Path.Combine(Root(), "UnityProject", "Assets", "_Qingyun", "Data", f));

        public static (Sim sim, Actor p, RecordingEvents ev) World(int seed = 1)
        {
            var ev = new RecordingEvents(); var sim = new Sim(null, null, ev, new Rng(seed));
            var p = sim.CreatePlayer(); sim.Mode = GameMode.Fight; sim.Ready = 0; return (sim, p, ev);
        }
        public static Actor Foe(Sim sim, float x, float z, float skill = .7f, Loadout lo = null)
        {
            var s = new ActorSpec { Kind = "foe", Name = "敌", Team = Team.Enemy, Realm = 1, Stage = 0, HbR = .5f, X = x, Z = z, Loadout = lo ?? new Loadout(), Ai = new AiState { Skill = skill } };
            return sim.CreateActor(s);
        }
    }

    public class StatsTests
    {
        [Fact] public void Realm_stats_and_gongfa()
        {
            var (sim, p, _) = H.World();
            Assert.Equal(66f, p.MaxHp);                  // 60 * (1+.10)
            Assert.Equal(30f, p.MaxQi); Assert.Equal(100f, p.MaxLing);
            sim.LevelGongfa(p, "qingyun", 2);            // lv3: hp .10+.06*2 = .22 ; sword .20
            Assert.Equal(MathUtil.JsRound(60 * 1.22f), p.MaxHp); Assert.Equal(1.20f, p.St.SwordK, 3);
            p.Stage = 3; sim.CalcStats(p);
            Assert.Equal(112f, p.MaxLing, 2); Assert.Equal(33.6f, p.MaxQi, 2);
        }
        [Fact] public void Wudu_and_xuesha_levels()
        {
            var (sim, p, _) = H.World();
            p.Gongfa.Add(new GongfaLv("wudu", 2)); p.Gongfa.Add(new GongfaLv("xuesha", 1)); sim.CalcStats(p);
            Assert.Equal(1 + .3f, p.St.WaterK, 3); Assert.Equal(1 + .5f, p.St.MistK, 3); Assert.Equal(1.15f + .1f, p.St.SwordK, 3);
        }
        [Fact] public void Sky_wind_rates()
        {
            var sky = new Tuning().SKY;
            Assert.Equal(0f, sky.WindRate(149)); Assert.Equal(.006f, sky.WindRate(150), 5);
            Assert.Equal(.0192f, sky.WindRate(190), 4);
            Assert.Equal(.006f * 1.55f, sky.WindRate(160), 5);
            Assert.Equal("warn", sky.Zone(130)); Assert.Equal("低云层", sky.LayerAt(50).Name);
        }
        [Fact] public void Wind_hurts_flying_player_for_maxhp_fraction()
        {
            var (sim, p, _) = H.World(); p.Fly = true; p.OnGround = false; p.Pos = new Vec3(0, 150, 0); p.Qi = 0;
            float hp0 = p.Hp; sim.UpdateActorCommon(p, 1f);
            Assert.Equal(hp0 - 66 * .006f, p.Hp, 3);
        }
        [Fact] public void Tuning_json_override()
        {
            var t = new Tuning(); int n = t.ApplyJson("{\"MISC.DUR_PARRY\":20,\"FABAO\":{\"sword\":{\"dmg\":15}},\"REALMS\":[{\"hp\":31}]}");
            Assert.Equal(3, n); Assert.Equal(20f, t.MISC.DUR_PARRY); Assert.Equal(15f, t.Sword.Dmg); Assert.Equal(31f, t.REALMS[0].Hp);
            Assert.False(t.Set("FABAO.nope.x", 1));
        }
    }

    public class DamageTests
    {
        [Fact] public void Qi_absorbs_then_spills()
        {
            var (sim, p, _) = H.World(); p.Qi = 30; float hp = p.Hp;
            Assert.True(sim.HurtActor(p, 10, new Vec3(0, 0, 5))); Assert.Equal(20f, p.Qi, 3); Assert.Equal(hp, p.Hp);
            p.Invuln = 0; sim.HurtActor(p, 25, new Vec3(0, 0, 5));
            Assert.Equal(0f, p.Qi); Assert.Equal(hp - 5, p.Hp, 3);
        }
        [Fact] public void Invuln_and_god_block_damage()
        {
            var (sim, p, _) = H.World(); p.Invuln = .5f; Assert.False(sim.HurtActor(p, 5, Vec3.Zero));
            p.Invuln = 0; sim.T.God = true; Assert.False(sim.HurtActor(p, 5, Vec3.Zero));
        }
        [Fact] public void Durability_rules()
        {
            Assert.Equal(1f, Sim.DmgK(1)); Assert.Equal(.4f, Sim.DmgK(0)); Assert.Equal(.6f, Sim.SpdK(0)); Assert.Equal(2f, Sim.CostK(0));
            var (sim, p, _) = H.World(); var w = p.Swords[0];
            sim.HitDur(w, 150, 1); Assert.True(w.Broken); Assert.Equal(sim.T.MISC.REPAIR_T, w.RepairT);
            sim.Time = 100; sim.DurTick(w, 11.9f); Assert.True(w.Broken); sim.DurTick(w, .2f);
            Assert.False(w.Broken); Assert.Equal(75 * .4f, w.Dur, 3);          // 飞剑耐久上限 75
            sim.Time = 200; w.HitT = 195; sim.DurTick(w, 1); Assert.Equal(75 * .4f + 75 * .015f, w.Dur, 3);
            w.HitT = 199.5f; sim.DurTick(w, 1); Assert.Equal(75 * .4f + 75 * .015f, w.Dur, 3);          // 被打后 3 秒内不回
        }
        [Fact] public void Mana_regen_lockout_1_5s()
        {
            var (sim, p, _) = H.World(); p.Ling = 0; sim.UpdateActorCommon(p, .01f);
            Assert.True(p.Dry); Assert.Equal(1.5f, p.ManaLock, 3);
            for (int i = 0; i < 100; i++) sim.UpdateActorCommon(p, .01f);      // 1 秒内不回复
            Assert.Equal(0f, p.Ling, 3);
            for (int i = 0; i < 100; i++) sim.UpdateActorCommon(p, .01f);
            Assert.True(p.Ling > 0); Assert.False(p.Dry);
        }
        [Fact] public void Mana_regen_rates_ground_fly_guard()
        {
            var (sim, p, _) = H.World(); p.Ling = 50; sim.UpdateActorCommon(p, 1); Assert.Equal(54f, p.Ling, 2);
            p.Ling = 50; p.Fly = true; sim.UpdateActorCommon(p, 1); Assert.Equal(52f, p.Ling, 2);
        }
        [Fact] public void Cloud_cast_costs_5_and_no_drain()
        {
            var (sim, p, _) = H.World(); p.Ling = 100; Assert.True(sim.CloudCast(p)); Assert.Equal(95f, p.Ling, 3); Assert.True(p.Fly);
            p.Ling = 50; p.Dashing = true; for (int i = 0; i < 60; i++) sim.UpdateActorCommon(p, 1f / 60); Assert.Equal(50f, p.Ling, 3);   // 飞行不耗
            p.Ling = 4; Assert.False(sim.CloudCast(p));
        }
        [Fact] public void Break_cloud_and_disperse()
        {
            var (sim, p, _) = H.World(); var e = H.Foe(sim, 0, 5); e.Fly = true; e.Pos = new Vec3(0, 5, 5); sim.UpdateBoxes(e);
            sim.Disperse(e.Chest, 3, Team.Player); Assert.False(e.Fly); Assert.True(e.CloudBroken);
        }
        [Fact] public void Qi_channel_converts_2_to_1_at_6_per_s()
        {
            var (sim, p, _) = H.World(); p.Qi = 0; p.Ling = 100; Assert.True(sim.QiChannel(p, 1)); Assert.Equal(6f, p.Qi, 3); Assert.Equal(88f, p.Ling, 3);
            p.ManaLock = 1; Assert.False(sim.QiChannel(p, 1));
        }
    }

    public class DefenseTests
    {
        static (Sim sim, Actor p, Actor e, Weapon w) Setup(DefKind kind, bool qingyun = true)
        {
            var (sim, p, ev) = H.World(7); if (!qingyun) { p.Gongfa.Clear(); sim.CalcStats(p); }
            var e = H.Foe(sim, 0, 20); p.Qi = 0; p.Pos = Vec3.Zero; sim.UpdateBoxes(p); sim.UpdateBoxes(e);
            var w = e.Swords[0]; w.State = WState.Fly; w.Pos = new Vec3(0, 1.15f, 4); w.Dir = new Vec3(0, 0, -1); w.Speed = 40; w.Life = 30; w.Team = Team.Enemy; w.Dmg = 12; w.AtkPow = 1;
            p.Yaw = 0; p.Input.CamYaw = MathF.PI; p.AimDir = new Vec3(0, 0, 1);
            p.ShieldUp = true; p.DefKind = kind; p.ShieldT = 0; p.Ling = 100;
            sim.UpdateGuardGeometry(p, 1, new Vec3(0, 0, 1), new Vec3(0, 0, 1)); sim.UpdateGuardGeometry(p, 1, new Vec3(0, 0, 1), new Vec3(0, 0, 1));
            return (sim, p, e, w);
        }
        [Fact] public void Jade_blocks_no_perfect_no_attacker_wear()
        {
            var (sim, p, e, w) = Setup(DefKind.Jade); sim.ShieldHit(p, w);
            Assert.Equal(w.MaxDur, w.Dur); Assert.Equal(WState.Down, w.State); Assert.Equal(0, p.NPerfect);
            Assert.True(p.Def.Jade.Dur < 100); Assert.Equal(p.Def.Jade.MaxDur - 3.6f, p.Def.Jade.Dur, 2);
            Assert.Equal(100 - 12 * .5f, p.Ling, 2);
        }
        [Fact] public void Qi_shield_no_perfect()
        {
            var (sim, p, e, w) = Setup(DefKind.Qi); sim.ShieldHit(p, w);
            Assert.Equal(0, p.NPerfect); Assert.Equal(w.MaxDur, w.Dur); Assert.Equal(p.Def.Qi.MaxDur - 4.3f, p.Def.Qi.Dur, 2);
        }
        [Fact] public void Guard_sword_normal_block_wears_attacker()
        {
            var (sim, p, e, w) = Setup(DefKind.Sword); p.ShieldT = 5; sim.ShieldHit(p, w);
            Assert.Equal(0, p.NPerfect); Assert.Equal(w.MaxDur - 5f, w.Dur, 2); Assert.Equal(WState.Down, w.State);
        }
        [Fact] public void Guard_sword_perfect_qingyun_reflects_with_level_scaling()
        {
            var (sim, p, e, w) = Setup(DefKind.Sword); sim.LevelGongfa(p, "qingyun", 2); p.ShieldT = 0; sim.ShieldHit(p, w);
            Assert.Equal(1, p.NPerfect); Assert.Equal(WState.Fly, w.State); Assert.Equal(Team.Player, w.Team); Assert.True(w.Reflected);
            Assert.Equal(22f * (1 + .06f * 2), w.Dmg, 3); Assert.Equal(w.MaxDur - 11f, w.Dur, 2); Assert.True(p.Invuln >= .35f);
        }
        [Fact] public void Guard_sword_perfect_wudu_slows_recall()
        {
            var (sim, p, e, w) = Setup(DefKind.Sword, false); p.Gongfa.Add(new GongfaLv("wudu", 1)); sim.ShieldHit(p, w);
            Assert.Equal(1, p.NPerfect); Assert.Equal(WState.Down, w.State); Assert.True(w.SlowR); Assert.Equal(4f, e.RecallSlow);
        }
        [Fact] public void Guard_sword_perfect_plain_knocks_down_and_staggers()
        {
            var (sim, p, e, w) = Setup(DefKind.Sword, false); sim.ShieldHit(p, w);
            Assert.Equal(WState.Down, w.State); Assert.Equal(.8f, e.SwordCd, 3); Assert.Equal(.4f, e.BeamCd, 3);
        }
        [Fact] public void Perfect_window_shrinks_with_durability()
        {
            var (sim, p, e, w) = Setup(DefKind.Sword); Assert.Equal(.3f, sim.WinOf(p), 3);
            p.Def.Shield.Dur = 0; Assert.Equal(.18f, sim.WinOf(p), 3); Assert.Equal(0f, sim.WinOfK(p, DefKind.Jade));
        }
        [Fact] public void Flying_sword_collides_with_raised_guard_in_stepping()
        {
            var (sim, p, e, w) = Setup(DefKind.Sword); p.ShieldT = 5; p.ShieldHeld = true; sim.Mode = GameMode.Fight;
            for (int i = 0; i < 20 && w.State == WState.Fly; i++) sim.Step(1f / 60);
            Assert.NotEqual(WState.Fly, w.State); Assert.True(p.NBlock >= 1);
        }
        [Fact] public void Melee_slash_hits_and_costs_mana()
        {
            var (sim, p, _) = H.World(); var e = H.Foe(sim, 0, 4); e.Qi = 0; sim.UpdateBoxes(p); sim.UpdateBoxes(e);
            p.Input.CamYaw = 0; p.Qi = 0; p.Ling = 100;
            Assert.True(sim.MeleeSlash(p)); Assert.Equal(100f, p.Ling, 3);      // 随身攻击不耗法力
            sim.Run(.4f); Assert.True(e.Hp < e.MaxHp);
        }
        [Fact] public void Mist_visibility_rules()
        {
            var (sim, p, _) = H.World(); var e = H.Foe(sim, 0, 40); e.Realm = 2; sim.CalcStats(e); e.Loadout.Mist = true; e.Gongfa.Add(new GongfaLv("wudu", 1));
            e.Ling = 200; sim.UpdateBoxes(e); Assert.True(sim.CastMist(e, null)); Assert.Equal(200f, e.Ling, 2);  // 聚云无消耗
            sim.Run(.6f);
            Assert.True(e.InMist != null); Assert.False(sim.CanSee(p, e));      // 云里的人肉眼仍看不见
            p.Pos = new Vec3(0, 0, 28); sim.UpdateBoxes(p); sim.Run(.1f); Assert.False(p.Dis);      // 雾气不再屏蔽神识
            sim.Assist = true; Assert.True(sim.SenseOK(p, e));
        }
        [Fact] public void Lock_requires_sense()
        {
            var (sim, p, _) = H.World(); var e = H.Foe(sim, 0, 20); sim.UpdateBoxes(e);
            Assert.True(sim.LockValid(p, e)); sim.Assist = false; Assert.False(sim.LockValid(p, e)); sim.Assist = true;
            p.Ling = 0; Assert.False(sim.LockValid(p, e)); p.Ling = 50; e.Pos = new Vec3(0, 0, 80); sim.UpdateBoxes(e); Assert.False(sim.LockValid(p, e));
        }
        [Fact] public void Ctl_costs_and_wheel_limits()
        {
            var (sim, p, _) = H.World(); var e = H.Foe(sim, 0, 20); p.Ling = 100; p.AimDir = new Vec3(0, 0, 1);
            Assert.True(sim.CtlStart(p, null)); Assert.Equal(96f, p.Ling, 3);
            for (int i = 0; i < 40; i++) sim.CtlWheel(p, -1); Assert.Equal(1.7f, p.CtlW.Ctl.Wh, 3);
            for (int i = 0; i < 80; i++) sim.CtlWheel(p, 1); Assert.Equal(.3f, p.CtlW.Ctl.Wh, 3);
            p.LmbDown = true; float l0 = p.Ling; sim.Run(.5f); Assert.True(p.Ling < l0 - 1.5f);   // 约每秒 3.5
            p.LmbDown = false; sim.Step(.02f); Assert.Null(p.CtlW);
        }
        [Fact] public void Ctl_release_with_lock_keeps_homing()
        {
            var (sim, p, _) = H.World(); var e = H.Foe(sim, 0, 20); sim.UpdateBoxes(e); p.AimDir = new Vec3(0, 0, 1); p.Lock = e;
            sim.CtlStart(p, null); var w = p.CtlW; p.LmbDown = false; sim.Step(.02f);
            Assert.Null(p.CtlW); Assert.Equal(WState.Fly, w.State); Assert.Equal(e, w.TgtAct); Assert.Equal(2.5f, w.HomeT, 1);
        }
        [Fact] public void Blink_costs_and_invuln()
        {
            var (sim, p, _) = H.World(); Assert.True(sim.Blink(p, new Vec3(0, 0, 1))); Assert.Equal(100f - Sim.MergeCost, p.Ling, 3); Assert.True(p.MergeT > 0); Assert.True(p.Fly);      // 闪现已换成人剑合一: 耗法力、进入合剑飞行, 不再瞬移/无敌
        }
    }

    public class AiTests
    {
        static float PerfectRate(float skill, int trials)
        {
            int perfect = 0, total = 0;
            for (int i = 0; i < trials; i++)
            {
                var ev = new RecordingEvents(); var sim = new Sim(null, null, ev, new Rng(100 + i));
                var p = sim.CreatePlayer(); p.Gongfa.Clear(); sim.CalcStats(p); p.Pos = new Vec3(0, 0, 30); sim.Mode = GameMode.Fight; sim.Ready = 0;
                var s = new ActorSpec { Kind = "foe", Name = "敌", Team = Team.Enemy, Realm = 1, HbR = .5f, X = 0, Z = 0, Loadout = new Loadout { Jade = false, Blink = false, Wave = false }, Ai = new AiState { Skill = skill, Want = 10, DefP = 1 } };
                var a = sim.CreateActor(s); a.Yaw = 0; a.Qi = 0; p.Qi = 0; p.Hp = p.MaxHp = 9999;
                var w = p.Swords[0]; p.SwordCd = 0;
                sim.UpdateBoxes(p); sim.UpdateBoxes(a); a.Pos = new Vec3(0, 0, 0); sim.UpdateBoxes(a);
                sim.FireSword(p, a.Chest, null, null, false);
                for (int k = 0; k < 120 && w.State == WState.Fly; k++) sim.Step(1f / 60);
                total++; perfect += a.NPerfect > 0 ? 1 : 0;
            }
            return (float)perfect / total;
        }
        [Fact] public void Perfect_defense_rate_rises_with_skill()
        {
            float lo = PerfectRate(.1f, 80), mid = PerfectRate(.65f, 80), hi = PerfectRate(.9f, 80);
            Assert.True(hi > lo, $"hi {hi} lo {lo}"); Assert.True(hi >= mid, $"hi {hi} mid {mid}");
        }
        [Fact] public void Defend_base_table()
        {
            Assert.Equal(.05f, AiBrain.DefendBase(.1f)); Assert.Equal(.7f, AiBrain.DefendBase(.7f), 3); Assert.Equal(.8f, AiBrain.DefendBase(.9f), 3);
        }
        [Fact] public void Ai_attacks_and_moves_toward_player()
        {
            var (sim, p, ev) = H.World(3); var e = H.Foe(sim, 0, -30, .75f); e.Ai.Want = 9; sim.Run(4);
            Assert.True(e.Pos.Z > -30);
            Assert.True(e.Ling < e.MaxLing || sim.Weapons.Any(w => w.Owner == e && w.State != WState.Orbit));
        }
        [Fact] public void Ai_escapes_enemy_mist_and_takes_cloud()
        {
            var (sim, p, _) = H.World(); var e = H.Foe(sim, 0, 10, .7f); e.Ai.CanFly = true; sim.Run(.2f); Assert.True(e.Fly);      // 腾空耗 5
        }
        [Fact] public void Skill_table_in_roster()
        {
            var sim = new Sim(); sim.LoadScene("cloud"); var r = sim.CloudRoster().ToDictionary(x => x.Kind);
            Assert.Equal(.9f, r["lin"].Ai.Skill); Assert.Equal(.9f, r["yanwu"].Ai.Skill); Assert.Equal(.7f, r["xueying"].Ai.Skill); Assert.Equal(.65f, r["guishou"].Ai.Skill);
            var s2 = new Sim(); var z = s2.SpawnEnemy("zhaoling", 1, 3, Vec3.Zero); var pu = s2.SpawnEnemy("puppet", 1, 0, Vec3.Zero);
            Assert.Equal(StoryTune.ZhaolingSkill, z.Ai.Skill); Assert.Equal(StoryTune.PuppetSkill, pu.Ai.Skill); Assert.Equal(2, GongfaOf(s2, z));
        }

        /// <summary>试炼木傀儡只有一把飞剑, 别的都不会(策划 2026-12-06): 不举剑格挡、不摄五行(原来会摄土立墙)。</summary>
        [Fact] public void Puppet_has_one_flying_sword_and_nothing_else()
        {
            var sim = new Sim(); var pu = sim.SpawnEnemy("puppet", 1, 0, Vec3.Zero); var L = pu.Loadout;
            Assert.Equal(1, L.Swords);
            Assert.False(L.Guard || L.Jade || L.Blink || L.Wave || L.Mist || L.Qi || L.Palm || L.Blood || L.Orb > 0 || L.Pofog > 0);
            Assert.False(sim.WxCanUse(pu));
        }

        /// <summary>站着不动必输: 只有一把飞剑的木傀儡也打得倒挂机的主角。</summary>
        [Fact] public void Idle_hero_loses_to_the_puppet()
        {
            int lost = 0;
            for (int seed = 1; seed <= 8; seed++)
            {
                var sim = new Sim(null, null, new SimEvents(), new Rng(seed)); var p = sim.CreatePlayer(); sim.StartFight("puppet"); sim.Ready = 0;
                for (int i = 0; i < 30 * 300 && !p.Dead; i++) sim.Step(1 / 30f);
                if (p.Dead) lost++;
            }
            Assert.Equal(8, lost);
        }
        static int GongfaOf(Sim s, Actor a) => s.GongfaLv(a, "qingyun");
    }

    public class DataTests
    {
        [Fact] public void Fnv_known_values()
        {
            Assert.Equal("811c9dc5", Voice.Hash(""));
            Assert.Equal("e40c292c", Voice.Hash("a"));
        }
        [Fact] public void Every_line_has_audio_file_with_matching_hash()
        {
            var audio = new HashSet<string>(Directory.GetFiles(Path.Combine(H.Root(), "UnityProject", "Assets", "StreamingAssets", "Audio"), "*.mp3").Select(f => Path.GetFileNameWithoutExtension(f)));
            Assert.True(audio.Count > 100);
            var lines = StoryLines.Parse(H.Data("story1_lines.json")).AllLines().Concat(StoryLines.Parse(H.Data("story2_lines.json")).AllLines()).Concat(NpcDatabase.Parse(H.Data("npcs.json")).AllLines()).ToList();
            Assert.True(lines.Count > 100);
            var missing = lines.Where(l => !audio.Contains(l.VoiceHash)).Select(l => l.Who + "|" + l.Text).Distinct().ToList();
            Assert.True(missing.Count == 0, "missing audio ("+missing.Count+" of "+lines.Count+"): " + string.Join(" ;; ", missing.Take(5)));
        }
        [Fact] public void Story_loaders()
        {
            var s2 = StoryLines.Parse(H.Data("story2_lines.json")); Assert.Equal(12, s2.Section("ch2_intro").Count); Assert.Equal(3, s2.Bark("start").Count);
            var db = NpcDatabase.Parse(H.Data("npcs.json")); Assert.Equal(7, db.Locations.Count); Assert.True(db.Locations.ContainsKey("mortal_town")); Assert.Contains(db.Locations["plaza"].Npcs, n => n.Name == "守门弟子");      // 第7个场景 mortal_town = 第三章凡人城镇
        }
    }

    public class JourneyTests
    {
        static JourneyState J() { var j = new JourneyState(NpcDatabase.Parse(H.Data("npcs.json"))); j.NewGame(); return j; }
        [Fact] public void Talk_selection_if_set_after()
        {
            var j = J(); var gate = j.Npcs.Locations["plaza"].Npcs.First(n => n.Id == "gatekeeper");
            var a = j.PickTalk(gate); Assert.Contains("山门每日", a.Lines[0].Text); Assert.True(j.Flag("met_gate")); Assert.True(j.Flag("told_gatekeeper_first"));
            var b = j.PickTalk(gate); Assert.True(j.Flag("heard_wudu")); Assert.Contains("货郎", b.Lines[0].Text);
            var c = j.PickTalk(gate); Assert.Equal(gate.After[0].Text, c.Lines[0].Text);
        }
        [Fact] public void Negated_condition()
        {
            var j = J(); Assert.True(j.CondOK(new List<string> { "!x" })); j.SetFlag("x"); Assert.False(j.CondOK(new List<string> { "!x" })); Assert.True(j.CondOK(new List<string> { "x" }));
        }
        [Fact] public void Lin_shuang_triggers_ch2_until_done_and_flow()
        {
            var j = J(); var lin = j.Npcs.Locations["duel"].Npcs.First(n => n.Id == "lin_shuang");
            Assert.False(j.PickTalk(lin).Trigger); j.OnExamEnd(); Assert.Equal("elder", j.Stage); Assert.True(j.Flag("exam_done"));
            Assert.False(j.PickTalk(lin).Trigger); Assert.Contains("待调令送到", j.QuestLine());      // 调令要隔一天才到(lin_invitation)
            j.AdvanceDays(1); Assert.True(j.PickTalk(lin).Trigger);
            Assert.Equal("去问剑台，寻林霜师姐。", j.QuestLine()); j.OnLinCalled(); j.OnCh2End(); Assert.Equal("epilogue", j.Stage);
            Assert.False(j.PickTalk(lin).Trigger);
        }
        [Fact] public void Save_roundtrip_v3()
        {
            var sim = new Sim(); var p = sim.CreatePlayer(); var j = J(); j.Site = "duel"; j.Visited["hall"] = true; j.SetFlag("met_gate"); j.SetFlag("exam_started");
            string json = j.Save(p); var d = JourneyState.ReadSave(json);
            Assert.Equal(3, d.V); Assert.Equal("duel", d.Site); Assert.True(d.Visited["hall"]); Assert.Equal(1, d.Gongfa.Count);
            Assert.Null(JourneyState.ReadSave("{\"v\":2}")); Assert.Null(JourneyState.ReadSave("garbage"));
            var j2 = new JourneyState(); var p2 = sim.CreatePlayer(); Assert.True(j2.Continue(json, p2)); Assert.True(j2.Flag("met_gate")); Assert.Equal("map", j2.Stage);
        }
    }

    public class FlowTests
    {
        [Fact] public void Start_puppet_fight_and_win_via_story()
        {
            var ev = new RecordingEvents(); var sim = new Sim(null, null, ev, new Rng(5));
            sim.Story1 = StoryLines.Parse(H.Data("story1_lines.json")); sim.Story2 = StoryLines.Parse(H.Data("story2_lines.json"));
            var p = sim.CreatePlayer(); sim.StartFight("puppet"); Assert.Equal(GameMode.Fight, sim.Mode); Assert.Equal(1, sim.EAlive);
            Assert.True(sim.Ready > 1.9f);
            var pu = sim.FindByKind("puppet"); bool won = false; sim.OnFightWon = () => won = true;
            sim.KillActor(pu); sim.Run(4); Assert.True(won); Assert.Equal(GameMode.Wait, sim.Mode);
        }
        [Fact] public void Cloud_group_roster()
        {
            var sim = new Sim(null, null, new RecordingEvents(), new Rng(2)); sim.Story2 = StoryLines.Parse(H.Data("story2_lines.json"));
            var p = sim.CreatePlayer(); sim.StartFight("cloudgroup");
            Assert.True(sim.AirOnly); Assert.Equal(3, sim.EAlive); Assert.Equal(4, sim.Actors.Count - 1); Assert.True(p.Fly);
            Assert.NotEmpty(sim.Script); sim.Run(3);
        }
        [Fact] public void Zhaoling_phase2_barks_and_speeds_up()
        {
            var sim = new Sim(null, null, new RecordingEvents(), new Rng(2)); sim.Story1 = StoryLines.Parse(H.Data("story1_lines.json"));
            sim.CreatePlayer(); sim.StartFight("zhaoling"); sim.Ready = 0; var z = sim.FindByKind("zhaoling"); float min0 = z.Ai.AtkMin; z.Qi = 0; z.Hp = z.MaxHp * .45f + 1; sim.HurtActor(z, 2, Vec3.Zero);
            Assert.True(z.Phase2); Assert.Equal(min0 * .7f, z.Ai.AtkMin, 3);
        }
        [Fact] public void Long_simulation_is_stable()
        {
            var sim = new Sim(null, null, new RecordingEvents(), new Rng(9)); sim.Story2 = StoryLines.Parse(H.Data("story2_lines.json"));
            var p = sim.CreatePlayer(); p.Input.Dash = false; sim.StartFight("cloudgroup"); sim.Run(40);
            foreach (var a in sim.Actors) { Assert.False(float.IsNaN(a.Pos.X + a.Pos.Y + a.Pos.Z)); Assert.False(float.IsNaN(a.Hp)); }
        }
    }
}
