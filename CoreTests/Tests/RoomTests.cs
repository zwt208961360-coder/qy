using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    public class RoomTests
    {
        static RoomConfig Cfg3v3(bool aiSecond = true)
        {
            var c = new RoomConfig();
            for (int i = 0; i < 6; i++)
            {
                var s = new SeatConfig { Seat = i, Team = i / 3, Name = "s" + i, IsAi = i != 0 && (aiSecond || i != 3), AiSkill = .7f };
                s.Gongfa.Add(new GongfaLv("qingyun", 1)); c.Seats.Add(s);
            }
            return c;
        }
        static (Sim, Dictionary<int, Actor>, RoomConfig) Built(RoomConfig c = null)
        {
            c = c ?? Cfg3v3(); var sim = new Sim(null, null, new RecordingEvents(), new Rng(4)); var m = c.Build(sim); sim.Mode = GameMode.Fight; sim.Ready = 0; return (sim, m, c);
        }

        [Fact] public void Valid_default_config() { var r = Cfg3v3().Validate(new Tuning()); Assert.True(r.Ok, string.Join(";", r.Errors)); }
        [Fact] public void Slot_overflows_are_errors()
        {
            var T = new Tuning(); var c = Cfg3v3(); var s = c.Seats[1];
            s.Loadout.Swords = 3; s.Loadout.Orb = 1; Assert.Contains(c.Validate(T).Errors, e => e.Contains("攻击法宝"));
            s.Loadout.Orb = 0; s.Loadout.Guard = s.Loadout.Jade = s.Loadout.Qi = true; Assert.Contains(c.Validate(T).Errors, e => e.Contains("防御法宝"));
            s.Loadout.Qi = false; s.Loadout.Wave = s.Loadout.Mist = s.Loadout.Palm = true; s.Loadout.Pofog = 2; Assert.DoesNotContain(c.Validate(T).Errors, e => e.Contains("神通"));      // 4 类神通正好占满 4 位
            T.SLOTS.Spell = 3; Assert.Contains(c.Validate(T).Errors, e => e.Contains("神通"));
        }
        [Fact] public void Gongfa_rules()
        {
            var T = new Tuning(); var c = Cfg3v3(); var s = c.Seats[0];
            s.Gongfa[0] = new GongfaLv("qingyun", 4); Assert.False(c.Validate(T).Ok);
            s.Gongfa.Clear(); foreach (var id in new[] { "qingyun", "duanti", "guanwei", "juyun", "wudu" }) s.Gongfa.Add(new GongfaLv(id, 1)); Assert.Contains(c.Validate(T).Errors, e => e.Contains("功法超过"));
            s.Gongfa.RemoveAt(4); s.Gongfa.Add(new GongfaLv("qingyun", 1)); Assert.Contains(c.Validate(T).Errors, e => e.Contains("重复"));
            s.Gongfa[4] = new GongfaLv("nope", 1); Assert.Contains(c.Validate(T).Errors, e => e.Contains("未知"));
        }
        [Fact] public void Ai_skill_range_and_team_counts()
        {
            var T = new Tuning(); var c = Cfg3v3(); c.Seats[1].AiSkill = 1.2f; Assert.False(c.Validate(T).Ok);
            c.Seats[1].AiSkill = .05f; Assert.False(c.Validate(T).Ok); c.Seats[1].AiSkill = .1f; Assert.True(c.Validate(T).Ok);
            c.Seats.RemoveAll(s => s.Team == 1); Assert.Contains(c.Validate(T).Errors, e => e.Contains("没有参战者"));
            c = Cfg3v3(); var x = c.Seats[0].Clone(); x.Seat = 9; x.Team = 0; c.Seats.Add(x); Assert.Contains(c.Validate(T).Errors, e => e.Contains("超过 3"));
            c = Cfg3v3(); c.Options.TimeLimit = 30; Assert.False(c.Validate(T).Ok);
        }
        [Fact] public void Warnings_do_not_block()
        {
            var c = Cfg3v3(); c.Seats[2].Loadout.Mist = true; c.Seats[2].Realm = 0; var r = c.Validate(new Tuning());
            Assert.True(r.Ok); Assert.Contains(r.Warnings, w => w.Contains("聚云"));
        }
        [Fact] public void Factory_builds_identical_actors_for_human_and_ai_and_applies_uniform_realm()
        {
            var c = Cfg3v3(); c.Seats[0].Realm = 3; c.Seats[1].Realm = 0;   // 统一修为开启: 座位境界被忽略
            var (sim, m, _) = Built(c);
            Assert.Equal(6, m.Count); Assert.True(m[0].IsPlayer); Assert.False(m[1].IsPlayer); Assert.NotNull(m[1].Ai);
            Assert.Equal(m[0].MaxHp, m[1].MaxHp); Assert.Equal(m[0].MaxLing, m[4].MaxLing); Assert.Equal(2, m[1].Stage);
            Assert.Equal(Team.Player, m[2].Team); Assert.Equal(Team.Enemy, m[3].Team); Assert.True(m[0].Fly && m[3].Fly);
            Assert.Equal(.7f, m[1].Ai.Skill);
            c.Options.UniformRealm = false; var (sim2, m2, _) = Built(c); Assert.Equal(3, m2[0].Realm); Assert.Equal(0, m2[1].Realm);
        }
        [Fact] public void Sense_disallowed_turns_off_ai_sense()
        {
            var c = Cfg3v3(); c.Options.SenseAllowed = false; var (sim, m, _) = Built(c); Assert.False(m[1].Ai.Sense);
        }

        [Fact] public void Elimination_win()
        {
            var (sim, m, c) = Built(); var rules = new MatchRules(sim, c.Options, m.Values);
            Assert.False(rules.Tick(.1f).Over);
            foreach (var s in c.Seats.Where(s => s.Team == 1)) m[s.Seat].Dead = true;
            var r = rules.Tick(.1f); Assert.True(r.Over); Assert.Equal(0, r.Winner); Assert.Equal("全灭", r.Reason);
        }
        [Fact] public void Timeout_decided_by_hp_fraction()
        {
            var (sim, m, c) = Built(); var rules = new MatchRules(sim, c.Options, m.Values);
            m[3].Hp = m[3].MaxHp * .3f; rules.Elapsed = c.Options.TimeLimit - .05f;
            var r = rules.Tick(.1f); Assert.True(r.Over); Assert.Equal("超时", r.Reason); Assert.Equal(0, r.Winner);
            Assert.True(r.HpFrac0 > r.HpFrac1);
        }
        [Fact] public void Timeout_equal_is_draw()
        {
            var (sim, m, c) = Built(); var rules = new MatchRules(sim, c.Options, m.Values); rules.Elapsed = c.Options.TimeLimit;
            Assert.Equal(-1, rules.Tick(.1f).Winner);
        }
        [Fact] public void Respawn_counts_and_delay()
        {
            var c = Cfg3v3(); c.Options.Respawn = true; c.Options.RespawnCount = 1; var (sim, m, _) = Built(c); var rules = new MatchRules(sim, c.Options, m.Values);
            int respawns = 0; rules.OnRespawn = a => respawns++;
            foreach (var s in c.Seats.Where(s => s.Team == 1)) { m[s.Seat].Dead = true; m[s.Seat].Hp = 0; }
            Assert.False(rules.Tick(.1f).Over);                      // 仍可复活 = 在场
            for (int i = 0; i < 40; i++) rules.Tick(.1f);            // 3 秒后复活
            Assert.Equal(3, respawns); Assert.False(m[3].Dead); Assert.Equal(m[3].MaxHp, m[3].Hp); Assert.Equal(0, rules.LivesLeft(m[3]));
            foreach (var s in c.Seats.Where(s => s.Team == 1)) m[s.Seat].Dead = true;
            var r = rules.Tick(.1f); Assert.True(r.Over); Assert.Equal(0, r.Winner);
        }
        [Fact] public void Both_teams_down_is_draw()
        {
            var (sim, m, c) = Built(); var rules = new MatchRules(sim, c.Options, m.Values); foreach (var a in m.Values) a.Dead = true;
            Assert.Equal(-1, rules.Tick(.1f).Winner); Assert.True(rules.Result.Over);
        }
        [Fact] public void Simulated_match_runs_stably()
        {
            var (sim, m, c) = Built(); var rules = new MatchRules(sim, c.Options, m.Values);
            for (int i = 0; i < 60 * 30 && !rules.Result.Over; i++) { sim.Step(1f / 60); rules.Tick(1f / 60); }
            foreach (var a in m.Values) Assert.False(float.IsNaN(a.Pos.X + a.Hp));
        }
    }
}
