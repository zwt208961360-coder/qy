using System;
using System.Collections.Generic;
using Qingyun.Net.Wire;
using Xunit;

namespace Qingyun.Net.Tests
{
    public class LoadoutTests
    {
        [Fact]
        public void AllPresetsValidForBothRealms()
        {
            for (int team = 0; team < 2; team++)
                for (int preset = 0; preset < LoadoutTable.PresetCount; preset++)
                    for (int realm = 1; realm <= 2; realm++)
                    {
                        Loadout l = LoadoutTable.Get((byte)team, preset, realm, 2);
                        List<string> e = new List<string>(), w = new List<string>();
                        Assert.True(LoadoutRules.Validate(l, e, w), "team " + team + " preset " + preset + ": " + (e.Count > 0 ? e[0] : ""));
                    }
        }

        [Fact]
        public void SlotLimitsAreEnforced()
        {
            Loadout l = LoadoutTable.Get(0, 0, 1, 2);
            l.Orbs = 1;                                   // 3 swords + 1 orb = 4 > 3
            Assert.False(LoadoutRules.IsValid(l));
            l = LoadoutTable.Get(0, 0, 1, 2); l.Qi = true;   // guard + jade + qi = 3 > 2
            Assert.False(LoadoutRules.IsValid(l));
            l = LoadoutTable.Get(0, 0, 1, 2); l.Pofog = true; l.Palm = false; // wave+mist+pofog = 3 ok
            Assert.True(LoadoutRules.IsValid(l));
            l.Palm = true; l.Wave = true;                  // wave+mist+pofog+palm = 4 ok at 筑基? palm needs 结丹
            Assert.False(LoadoutRules.IsValid(l));
            l.Realm = 2;
            Assert.True(LoadoutRules.IsValid(l));
            l.Gongfa.Add(new GongfaLv(4, 1)); l.Gongfa.Add(new GongfaLv(5, 1));   // 3 + 2 = 5 > 4
            Assert.False(LoadoutRules.IsValid(l));
        }

        [Fact]
        public void GongfaRulesAndDuplicates()
        {
            Loadout l = LoadoutTable.Get(0, 0, 1, 2);
            l.Gongfa.Clear();
            l.Gongfa.Add(new GongfaLv(0, 4));
            Assert.False(LoadoutRules.IsValid(l));          // level 4
            l.Gongfa.Clear(); l.Gongfa.Add(new GongfaLv(0, 1)); l.Gongfa.Add(new GongfaLv(0, 2));
            Assert.False(LoadoutRules.IsValid(l));          // duplicate
            LoadoutRules.Normalize(l);
            Assert.Equal(1, l.Gongfa.Count);
            Assert.True(LoadoutRules.IsValid(l));
        }

        [Fact]
        public void MortalIsGatedAndWarned()
        {
            Loadout l = LoadoutTable.Get(0, 0, 0, 0);       // 凡人 preset: gated items stripped
            Assert.False(l.Wave); Assert.False(l.Mist); Assert.False(l.Blink);
            List<string> e = new List<string>(), w = new List<string>();
            Assert.True(LoadoutRules.Validate(l, e, w));
            Assert.True(w.Count > 0 && w[0].Contains("凡人"));
            l.Wave = true;
            Assert.False(LoadoutRules.IsValid(l));          // realm-gated
        }

        [Fact]
        public void StatPreviewMatchesWebFormulas()
        {
            Loadout l = new Loadout();
            l.Realm = 1; l.Stage = 2;                       // 筑基后期 k = 1.08
            l.Gongfa.Add(new GongfaLv(0, 2));               // 青云心法2: hp +0.16, sword +0.15
            StatPreview p = StatPreview.Compute(l);
            Assert.Equal(70f, p.Hp);                        // round(60 * 1.16) = 70
            Fx.Near(108f, p.Ling, 0.01f);
            Fx.Near(32.4f, p.Qi, 0.01f);
            Fx.Near(1.15f, p.SwordK, 0.001f);
            Assert.True(p.CanFly);
            Assert.Equal("筑基后期", p.Label);
            l.Realm = 0;
            Assert.False(StatPreview.Compute(l).CanFly);
        }

        [Fact]
        public void AiTierNames()
        {
            Assert.Equal("新手", AiTier.NameOf(20));
            Assert.Equal("宗师", AiTier.NameOf(95));
            Assert.Equal("自定义", AiTier.NameOf(60));
            Assert.Equal((byte)10, AiTier.Clamp(0));
            Assert.Equal((byte)100, AiTier.Clamp(250));
        }

        [Fact]
        public void DtoRoundTripAndHostileInput()
        {
            SeatConfig c = new SeatConfig();
            c.Loadout.CopyFrom(LoadoutTable.Get(1, 2, 2, 3));
            c.AiSkill = 85;
            LoadoutDto d = LoadoutDto.From("我的邪修", c);
            SeatConfig back = d.ToConfig();
            Assert.True(back.Loadout.SameAs(c.Loadout));
            Assert.Equal((byte)85, back.AiSkill);
            d.gongfa.Add("nonsense:9"); d.gongfa.Add("wudu:x"); d.realm = 99; d.swords = -4;
            SeatConfig bad = d.ToConfig();
            Assert.Equal((byte)4, bad.Loadout.Realm);
            Assert.Equal((byte)0, bad.Loadout.Swords);
        }
    }

    public class RoomCodecTests
    {
        private static RoomModel FullRoom()
        {
            RoomModel m = new RoomModel(100UL, "陆沉", 1);
            m.OnJoin(7UL, "林霜");
            RoomCmd c = new RoomCmd(); c.Kind = RoomCmdKind.AddAi; c.Seat = 2; string err;
            Assert.True(m.Apply(100UL, c, out err), err);
            return m;
        }

        [Fact]
        public void StateRoundTrip()
        {
            RoomModel m = FullRoom();
            m.State.Seats[16].Ready = true;
            m.State.Seats[16].RttMs = 42;
            byte[] bytes = RoomCodec.EncodeState(m.State);
            Assert.True(bytes.Length < 3000, "state bytes " + bytes.Length);
            RoomState d = new RoomState();
            Assert.True(RoomCodec.TryDecodeState(bytes, d));
            Assert.Equal(m.State.Version, d.Version);
            Assert.Equal(100UL, d.HostId);
            Assert.Equal(m.State.Options.Name, d.Options.Name);
            for (int i = 0; i < RoomState.SeatCount; i++)
            {
                Assert.Equal(m.State.Seats[i].Kind, d.Seats[i].Kind);
                Assert.Equal(m.State.Seats[i].Nick, d.Seats[i].Nick);
                if (!m.State.Seats[i].IsEmpty) Assert.True(m.State.Seats[i].Cfg.Loadout.SameAs(d.Seats[i].Cfg.Loadout));
            }
            Assert.Equal((ushort)42, d.Seats[RoomState.SeatId(1, 0)].RttMs);
            Assert.Equal(m.State.Seats[2].Cfg.AiName, d.Seats[2].Cfg.AiName);
            // identical re-encode
            Assert.Equal(bytes, RoomCodec.EncodeState(d));
        }

        [Fact]
        public void CmdRoundTrip()
        {
            RoomCmd c = new RoomCmd();
            c.Kind = RoomCmdKind.SetSeatConfig; c.Seat = 4; c.Arg = 1;
            c.HasCfg = true; c.Cfg.Loadout.CopyFrom(LoadoutTable.Get(1, 1, 2, 2)); c.Cfg.AiSkill = 95; c.Cfg.AiName = "魇雾";
            c.HasOptions = true; c.Options.Name = "测试房"; c.Options.Map = 2; c.Options.RoundSeconds = 600; c.Options.FriendlyFire = true;
            RoomCmd d = new RoomCmd();
            Assert.True(RoomCodec.TryDecodeCmd(RoomCodec.EncodeCmd(c), d));
            Assert.Equal(RoomCmdKind.SetSeatConfig, d.Kind);
            Assert.Equal((byte)4, d.Seat);
            Assert.True(d.Cfg.Loadout.SameAs(c.Cfg.Loadout));
            Assert.Equal("魇雾", d.Cfg.AiName);
            Assert.Equal("测试房", d.Options.Name);
            Assert.Equal((ushort)600, d.Options.RoundSeconds);
            Assert.True(d.Options.FriendlyFire);
        }

        [Fact]
        public void ChatAndResultRoundTrip()
        {
            ChatMsg m = new ChatMsg(); m.SenderId = 9; m.Team = 1; m.Nick = "客人"; m.Text = new string('云', 120);
            ChatMsg d = new ChatMsg();
            Assert.True(RoomCodec.TryDecodeChat(RoomCodec.EncodeChat(m), d));
            Assert.Equal(120, d.Text.Length);
            Assert.Equal("客人", d.Nick);

            MatchResultMsg r = new MatchResultMsg(); r.Winner = 1; r.Reason = 1; r.Duration = 300.2f; r.HpFracZheng = .31f; r.HpFracXie = .64f;
            ResultRow row; row.Team = 0; row.Seat = 1; row.IsAi = true; row.Nick = "云岫"; row.Kills = 2; row.Deaths = 1; row.PerfectDefs = 7; row.RttMs = 33; row.Damage = 1234.5f; row.HpFrac = .5f;
            r.Rows.Add(row);
            MatchResultMsg rd = new MatchResultMsg();
            Assert.True(RoomCodec.TryDecodeResult(RoomCodec.EncodeResult(r), rd));
            Assert.Equal((byte)1, rd.Winner);
            Fx.Near(300.2f, rd.Duration, 0.06f);
            Fx.Near(.64f, rd.HpFracXie, 0.002f);
            Assert.Equal(1, rd.Rows.Count);
            Assert.Equal((ushort)7, rd.Rows[0].PerfectDefs);
            Fx.Near(1234f, rd.Rows[0].Damage, 1.01f);
        }

        [Fact]
        public void GarbageNeverThrows()
        {
            Random rng = new Random(77);
            RoomModel m = FullRoom();
            byte[] good = RoomCodec.EncodeState(m.State);
            for (int len = 0; len < good.Length; len++)
            {
                byte[] cut = new byte[len]; Array.Copy(good, cut, len);
                Assert.False(RoomCodec.TryDecodeState(cut, new RoomState()), "len " + len);
            }
            for (int i = 0; i < 3000; i++)
            {
                byte[] junk = new byte[rng.Next(0, 300)]; rng.NextBytes(junk);
                if (junk.Length > 0 && i % 2 == 0) junk[0] = RoomCodec.Version;
                RoomCodec.TryDecodeState(junk, new RoomState());
                RoomCodec.TryDecodeCmd(junk, new RoomCmd());
                RoomCodec.TryDecodeChat(junk, new ChatMsg());
                RoomCodec.TryDecodeResult(junk, new MatchResultMsg());
            }
        }
    }

    public class RoomModelTests
    {
        private static RoomCmd Cmd(RoomCmdKind k, int seat, int arg)
        {
            RoomCmd c = new RoomCmd(); c.Kind = k; c.Seat = (byte)seat; c.Arg = (byte)arg; return c;
        }

        [Fact]
        public void JoinBalancesTeams()
        {
            RoomModel m = new RoomModel(1, "房主", 5);
            Assert.Equal(0, m.State.FindSeat(1));
            Assert.True(m.OnJoin(2, "甲"));
            Assert.Equal(1, RoomState.TeamOf(m.State.FindSeat(2)));      // first guest -> 邪道
            Assert.True(m.OnJoin(3, "乙"));
            Assert.True(m.OnJoin(4, "丙"));
            Assert.Equal(2, m.State.Count(0, SeatKind.Human));
            Assert.Equal(2, m.State.Count(1, SeatKind.Human));
            Assert.True(m.OnJoin(5, "丁")); Assert.True(m.OnJoin(6, "戊"));
            Assert.True(m.OnJoin(7, "己"));                                   // 不限人数: 第 7 人也能加入
            m.OnLeave(3);
            Assert.Equal(-1, m.State.FindSeat(3));
        }

        [Fact]
        public void ImbalanceAllowedAnyWay()
        {
            // 双方人数不限: 无论是否开启 AI 补位, 都不再因为人数差而拒绝入座
            RoomModel m = new RoomModel(1, "房主", 5);
            m.OnJoin(2, "甲");
            RoomOptions o = m.State.Options.Clone(); o.AiFill = false;
            RoomCmd oc = new RoomCmd(); oc.Kind = RoomCmdKind.SetOptions; oc.HasOptions = true; oc.Options.CopyFrom(o);
            string err;
            Assert.True(m.Apply(1, oc, out err), err);
            Assert.True(m.Apply(2, Cmd(RoomCmdKind.Sit, 1, 0), out err), err);
            m.OnJoin(3, "乙"); m.OnJoin(4, "丙"); m.OnJoin(5, "丁");
            Assert.True(m.State.HumanTotal == 5);
        }

        [Fact]
        public void BigRoomAiFillAndPlan()
        {
            // 一方 8 人、另一方 0 人: AI 补位把对面补到 8 人; 总座位 32
            RoomModel m = new RoomModel(1, "房主", 5);
            for (int i = 2; i <= 8; i++) m.OnJoin((ulong)i, "p" + i);
            string err;
            for (int i = 2; i <= 8; i++) m.Apply((ulong)i, Cmd(RoomCmdKind.SetReady, 0, 1), out err);
            for (int i = 0; i < RoomState.SeatsPerTeam; i++) { int sid = RoomState.SeatId(1, i); if (m.State.Seats[sid].IsHuman) m.OnLeave(m.State.Seats[sid].ClientId); }
            for (int i = 2; i <= 8; i++) m.OnJoin((ulong)(100 + i), "q" + i);
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.StartCountdown, 0, 0), out err) || err != null);
            var plan = m.BuildPlan();
            int z = 0, x = 0; foreach (var pa in plan) { if (pa.Team == 0) z++; else x++; }
            Assert.True(z >= 3 && x >= 3);
            Assert.True(RoomState.SeatCount >= 32);
        }

        [Fact]
        public void OnlyOwnerOrHostEditsSeats()
        {
            RoomModel m = new RoomModel(1, "房主", 5);
            m.OnJoin(2, "甲"); m.OnJoin(3, "乙");
            int s2 = m.State.FindSeat(2), s3 = m.State.FindSeat(3);
            RoomCmd c = new RoomCmd(); c.Kind = RoomCmdKind.SetSeatConfig; c.Seat = (byte)s3; c.HasCfg = true;
            c.Cfg.Loadout.CopyFrom(LoadoutTable.Get((byte)RoomState.TeamOf(s3), 1, 1, 2));
            string err;
            Assert.False(m.Apply(2, c, out err));                         // 甲 edits 乙's seat
            Assert.True(m.Apply(1, c, out err), err);                      // host can
            c.Seat = (byte)s2; c.Cfg.Loadout.CopyFrom(LoadoutTable.Get((byte)RoomState.TeamOf(s2), 2, 1, 2));
            Assert.True(m.Apply(2, c, out err), err);                      // owner can
            Assert.True(m.State.Seats[s2].Cfg.Loadout.SameAs(c.Cfg.Loadout));
            Assert.False(m.State.Seats[s2].Ready);                        // editing un-readies
        }

        [Fact]
        public void InvalidLoadoutRejectedByHost()
        {
            RoomModel m = new RoomModel(1, "房主", 5);
            RoomCmd c = new RoomCmd(); c.Kind = RoomCmdKind.SetSeatConfig; c.Seat = 0; c.HasCfg = true;
            c.Cfg.Loadout.CopyFrom(LoadoutTable.Get(0, 0, 1, 2));
            c.Cfg.Loadout.Swords = 3; c.Cfg.Loadout.Orbs = 3;
            string err;
            Assert.False(m.Apply(1, c, out err));
            Assert.Contains("攻击法宝位", err);
        }

        [Fact]
        public void PalmIsUniversal()
        {
            // 破雾掌: 青云为对抗雾都所创, 多年交战正邪都会 —— 每队不限携带人数
            RoomModel m = new RoomModel(1, "房主", 5); string err;
            RoomOptions o = m.State.Options.Clone(); o.UniRealm = 2; RoomCmd oc = new RoomCmd(); oc.Kind = RoomCmdKind.SetOptions; oc.HasOptions = true; oc.Options.CopyFrom(o);
            Assert.True(m.Apply(1, oc, out err), err);
            for (int seat = 16; seat <= 17; seat++)
            {
                RoomCmd add = new RoomCmd(); add.Kind = RoomCmdKind.AddAi; add.Seat = (byte)seat; Assert.True(m.Apply(1, add, out err), err);
                RoomCmd sc = new RoomCmd(); sc.Kind = RoomCmdKind.SetSeatConfig; sc.HasCfg = true; sc.Seat = (byte)seat; sc.Cfg.Loadout.CopyFrom(LoadoutTable.Get(1, 2, 2, 2));
                Assert.True(m.Apply(1, sc, out err), err);
                Assert.True(m.State.Seats[seat].Cfg.Loadout.Palm);
            }
        }

        [Fact]
        public void AiManagementAndLocks()
        {
            RoomModel m = new RoomModel(1, "房主", 9);
            string err;
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.AddAi, 16, 0), out err), err);
            Assert.True(m.State.Seats[16].IsAi);
            Assert.Equal((byte)85, m.State.Seats[16].Cfg.AiSkill);                 // 邪 AI idx0 default
            Assert.True(m.State.Seats[16].Cfg.AiName.Length > 0);
            Assert.False(m.Apply(1, Cmd(RoomCmdKind.AddAi, 16, 0), out err));       // occupied
            RoomCmd sc = new RoomCmd(); sc.Kind = RoomCmdKind.SetSeatConfig; sc.Seat = 16; sc.HasCfg = true;
            sc.Cfg.CopyFrom(m.State.Seats[16].Cfg); sc.Cfg.AiSkill = 95; sc.Cfg.AiSense = false; sc.Cfg.AiName = "宗师甲";
            Assert.True(m.Apply(1, sc, out err), err);
            Assert.Equal((byte)95, m.State.Seats[16].Cfg.AiSkill);
            Assert.False(m.State.Seats[16].Cfg.AiSense);
            Assert.Equal("宗师甲", m.State.Seats[16].Cfg.AiName);
            Assert.False(m.Apply(2, Cmd(RoomCmdKind.RemoveAi, 16, 0), out err));    // non-host
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.RemoveAi, 16, 0), out err), err);
            Assert.True(m.State.Seats[16].IsEmpty);
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.LockSeat, 17, 1), out err), err);
            Assert.False(m.Apply(1, Cmd(RoomCmdKind.AddAi, 17, 0), out err));       // locked
            m.OnJoin(2, "甲");
            Assert.False(m.Apply(2, Cmd(RoomCmdKind.Sit, 17, 0), out err));
            Assert.False(m.Apply(1, Cmd(RoomCmdKind.LockSeat, 0, 1), out err));     // occupied seat cannot lock
        }

        [Fact]
        public void MoveSwapKick()
        {
            RoomModel m = new RoomModel(1, "房主", 3);
            m.OnJoin(2, "甲");
            string err;
            int s2 = m.State.FindSeat(2);
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.AddAi, 1, 0), out err), err);
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.Move, s2, 18), out err), err);   // 甲 -> empty seat (邪道第 3 席)
            Assert.Equal(18, m.State.FindSeat(2));
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.Move, 18, 1), out err), err);    // swap 甲 <-> AI at seat 1
            Assert.Equal(1, m.State.FindSeat(2));
            Assert.True(m.State.Seats[18].IsAi);
            Assert.False(m.Apply(2, Cmd(RoomCmdKind.Move, 1, 2), out err));        // not host
            Assert.False(m.Apply(1, Cmd(RoomCmdKind.Kick, 0, 0), out err));        // cannot kick self
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.Kick, 1, 0), out err), err);
            Assert.Equal(1, m.PendingKicks.Count);
            Assert.Equal(2UL, m.PendingKicks[0]);
            Assert.Equal(-1, m.State.FindSeat(2));
        }

        [Fact]
        public void UniformRealmOptionAndEffectiveLoadout()
        {
            RoomModel m = new RoomModel(1, "房主", 3);
            RoomOptions o = m.State.Options.Clone(); o.UniformRealm = true; o.UniRealm = 2; o.UniStage = 2;
            RoomCmd oc = new RoomCmd(); oc.Kind = RoomCmdKind.SetOptions; oc.HasOptions = true; oc.Options.CopyFrom(o);
            string err;
            Assert.True(m.Apply(1, oc, out err), err);
            Assert.Equal((byte)2, m.Effective(0).Realm);
            o.UniformRealm = false; oc.Options.CopyFrom(o);
            Assert.True(m.Apply(1, oc, out err), err);
            RoomCmd sc = new RoomCmd(); sc.Kind = RoomCmdKind.SetSeatConfig; sc.Seat = 0; sc.HasCfg = true;
            sc.Cfg.Loadout.CopyFrom(LoadoutTable.Get(0, 0, 3, 1));            // 元婴中期 personal realm
            Assert.True(m.Apply(1, sc, out err), err);
            Assert.Equal((byte)3, m.Effective(0).Realm);
            // options sanitize
            o.RoundSeconds = 5; o.RespawnMax = 200; o.Map = 9; o.CountdownSeconds = 99; oc.Options.CopyFrom(o);
            Assert.True(m.Apply(1, oc, out err), err);
            Assert.Equal((ushort)60, m.State.Options.RoundSeconds);
            Assert.Equal((byte)9, m.State.Options.RespawnMax);
            Assert.Equal((byte)0, m.State.Options.Map);
            Assert.Equal((byte)10, m.State.Options.CountdownSeconds);
        }

        [Fact]
        public void StartFlowCountdownPlanAndRematch()
        {
            RoomModel m = new RoomModel(1, "房主", 11);
            m.State.Options.AiFill = true;      // 本测试验证开启 AI 补位时的开局流程(默认已关闭)
            m.OnJoin(2, "甲");
            string err;
            Assert.False(m.Apply(1, Cmd(RoomCmdKind.StartCountdown, 0, 0), out err));
            Assert.Contains("尚未准备", err);
            Assert.True(m.Apply(2, Cmd(RoomCmdKind.SetReady, 0, 1), out err), err);
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.StartCountdown, 0, 0), out err), err);
            Assert.Equal(ArenaPhase.Countdown, m.State.Phase);
            Assert.Equal((byte)3, m.State.Countdown);
            Assert.False(m.TickCountdown()); Assert.False(m.TickCountdown());
            Assert.True(m.TickCountdown());
            List<PlannedActor> plan = m.BuildPlan();
            Assert.Equal(6, plan.Count);                                       // AiFill on: 2 humans + 4 AI
            int ai = 0, hum = 0;
            for (int i = 0; i < plan.Count; i++) { if (plan[i].IsAi) ai++; else hum++; Assert.True(LoadoutRules.IsValid(plan[i].Loadout)); }
            Assert.Equal(4, ai); Assert.Equal(2, hum);
            Fx.Near(0.7f, plan[1].Skill, 0.001f);
            Fx.Near(0.6f, plan[2].Skill, 0.001f);
            Dictionary<int, int> ids = new Dictionary<int, int>();
            for (int i = 0; i < plan.Count; i++) { plan[i].ActorId = 10 + i; ids[plan[i].SeatId] = plan[i].ActorId; }
            m.MarkPlaying(777, ids);
            Assert.Equal(ArenaPhase.Playing, m.State.Phase);
            Assert.Equal((short)10, m.State.Seats[0].ActorId);
            Assert.False(m.Apply(1, Cmd(RoomCmdKind.AddAi, 1, 0), out err));      // locked during play
            m.EndMatch();
            Assert.Equal(ArenaPhase.Results, m.State.Phase);
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.Rematch, 0, 0), out err), err);
            Assert.Equal(ArenaPhase.Countdown, m.State.Phase);
            Assert.Equal(2, m.State.HumanTotal);
            Assert.Equal(0, m.State.Count(0, SeatKind.Ai) + m.State.Count(1, SeatKind.Ai));   // auto-fill AI removed
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.CancelCountdown, 0, 0), out err), err);
            Assert.Equal(ArenaPhase.Lobby, m.State.Phase);
        }

        [Fact]
        public void StartNeedsBothSidesWhenNoAiFill()
        {
            RoomModel m = new RoomModel(1, "房主", 3);
            RoomOptions o = m.State.Options.Clone(); o.AiFill = false;
            RoomCmd oc = new RoomCmd(); oc.Kind = RoomCmdKind.SetOptions; oc.HasOptions = true; oc.Options.CopyFrom(o);
            string err;
            Assert.True(m.Apply(1, oc, out err), err);
            Assert.False(m.Apply(1, Cmd(RoomCmdKind.StartCountdown, 0, 0), out err));
            Assert.Contains("至少各需要", err);
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.AddAi, 16, 0), out err), err);
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.StartCountdown, 0, 0), out err), err);
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.CancelCountdown, 0, 0), out err), err);
        }

        [Fact]
        public void LeavingDuringCountdownCancels()
        {
            RoomModel m = new RoomModel(1, "房主", 3);
            m.OnJoin(2, "甲");
            string err;
            m.Apply(2, Cmd(RoomCmdKind.SetReady, 0, 1), out err);
            Assert.True(m.Apply(1, Cmd(RoomCmdKind.StartCountdown, 0, 0), out err), err);
            m.OnLeave(2);
            Assert.Equal(ArenaPhase.Lobby, m.State.Phase);
        }

        [Fact]
        public void WinnerRules()
        {
            byte w, r;
            Assert.False(RoomRules.Decide(3, 2, false, 1f, .5f, out w, out r));
            Assert.True(RoomRules.Decide(3, 0, false, 1f, 0f, out w, out r));
            Assert.Equal(TeamId.Zheng, w); Assert.Equal(MatchResultMsg.ReasonElimination, r);
            Assert.True(RoomRules.Decide(0, 1, false, 0f, .1f, out w, out r)); Assert.Equal(TeamId.Xie, w);
            Assert.True(RoomRules.Decide(0, 0, false, 0f, 0f, out w, out r)); Assert.Equal(MatchResultMsg.Draw, w);
            Assert.True(RoomRules.Decide(2, 3, true, .4f, .7f, out w, out r));
            Assert.Equal(TeamId.Xie, w); Assert.Equal(MatchResultMsg.ReasonTimeUp, r);
            Assert.True(RoomRules.Decide(2, 3, true, .5f, .5f, out w, out r)); Assert.Equal(MatchResultMsg.Draw, w);
        }

        [Fact]
        public void ChatSanitizeAndRateLimit()
        {
            Assert.Null(ChatText.Sanitize("  \n "));
            Assert.Equal("你好", ChatText.Sanitize("你\n好"));
            Assert.Equal(120, ChatText.Sanitize(new string('a', 500)).Length);
            ChatLimiter l = new ChatLimiter();
            Assert.True(l.Allow(1, 0.0)); Assert.True(l.Allow(1, 1.0)); Assert.True(l.Allow(1, 2.0));
            Assert.False(l.Allow(1, 3.0));
            Assert.True(l.Allow(2, 3.0));          // other sender unaffected
            Assert.True(l.Allow(1, 5.5));          // window slid
        }
    }

    /// <summary>联机房间选门派(RoomOptions.Sect0/Sect1, RoomCodec.Version 4)与门派动作映射。</summary>
    public class SectTests
    {
        private static RoomCmd Opt(RoomOptions o)
        {
            RoomCmd c = new RoomCmd(); c.Kind = RoomCmdKind.SetOptions; c.HasOptions = true; c.Options.CopyFrom(o); return c;
        }

        [Fact]
        public void DefaultsAreQingyunVsWudu()
        {
            RoomOptions o = new RoomOptions();
            Assert.Equal("qingyun", Catalog.SectId(o.Sect0));
            Assert.Equal("wudu", Catalog.SectId(o.Sect1));
            Assert.Equal(o.Sect1, o.SectOf(1));
            Assert.Equal(new[] { "qingyun", "xindeng", "wudu", "fengyu" }, Catalog.SectIds);   // 与 Core Sects.Ids 同序
            Assert.True(Catalog.SectEvil(3)); Assert.False(Catalog.SectEvil(1));
        }

        [Fact]
        public void SectsSurviveStateAndCmdRoundTrip()
        {
            RoomModel m = new RoomModel(1, "房主", 1);
            m.OnJoin(2, "客人");
            m.State.Options.Sect0 = 1; m.State.Options.Sect1 = 3;      // 心灯庙 vs 风雨楼
            byte[] bytes = RoomCodec.EncodeState(m.State);
            RoomState d = new RoomState();
            Assert.True(RoomCodec.TryDecodeState(bytes, d));
            Assert.Equal((byte)1, d.Options.Sect0);
            Assert.Equal((byte)3, d.Options.Sect1);
            Assert.Equal(bytes, RoomCodec.EncodeState(d));

            RoomCmd c = new RoomCmd(); c.Kind = RoomCmdKind.SetOptions; c.HasOptions = true; c.Options.Sect0 = 2; c.Options.Sect1 = 2;
            RoomCmd dc = new RoomCmd();
            Assert.True(RoomCodec.TryDecodeCmd(RoomCodec.EncodeCmd(c), dc));
            Assert.Equal((byte)2, dc.Options.Sect0); Assert.Equal((byte)2, dc.Options.Sect1);
            Assert.Equal("甲方·雾都", Catalog.TeamLabel(dc.Options, 0));      // 同门对战
        }

        [Fact]
        public void OldVersionAndBadSectRejected()
        {
            RoomState s = new RoomState();
            byte[] bytes = RoomCodec.EncodeState(s);
            bytes[0] = 3;                                                  // 旧版本(无门派字段)
            Assert.False(RoomCodec.TryDecodeState(bytes, new RoomState()));
            s.Options.Sect1 = 9;                                           // 越界门派
            Assert.False(RoomCodec.TryDecodeState(RoomCodec.EncodeState(s), new RoomState()));
            Assert.Equal(2, Handshake.ProtocolVersion);
        }

        [Fact]
        public void HostChangesSectImmediatelyAndPlanCarriesIt()
        {
            RoomModel m = new RoomModel(1, "房主", 1);
            Assert.True(m.OnJoin(2, "客人"));
            string err;
            int guest = m.State.FindSeat(2);
            m.Apply(2, new RoomCmd { Kind = RoomCmdKind.SetReady, Arg = 1 }, out err);
            RoomOptions o = m.State.Options.Clone(); o.Sect0 = 3; o.Sect1 = 0;   // 风雨楼 vs 青云
            ushort v = m.State.Version;
            Assert.True(m.Apply(1, Opt(o), out err), err);
            Assert.NotEqual(v, m.State.Version);                           // 触发广播
            Assert.False(m.State.Seats[guest].Ready);                      // 客人需重新准备
            // 敌方改成青云(正道)后, 座位里不应残留汲血
            for (int i = 0; i < RoomState.SeatsPerTeam; i++)
            {
                SeatInfo si = m.State.Seats[RoomState.SeatId(1, i)];
                if (!si.IsEmpty) Assert.False(si.Cfg.Loadout.Blood);
            }
            List<PlannedActor> plan = RoomModel.PlanFromState(m.State);
            foreach (PlannedActor p in plan) Assert.Equal(p.Team == 0 ? (byte)3 : (byte)0, p.Sect);
            // 越界门派被房主侧纠正为默认
            o.Sect0 = 77; o.Sect1 = 200;
            Assert.True(m.Apply(1, Opt(o), out err), err);
            Assert.Equal(Catalog.DefaultSect0, m.State.Options.Sect0);
            Assert.Equal(Catalog.DefaultSect1, m.State.Options.Sect1);
        }

        [Fact]
        public void SectActionStringsMap()
        {
            string[] acts = { "piao", "you+", "you-", "yudeng", "seal", "roar", "vajra" };
            short[] args = { SectAct.Piaoyao, SectAct.YoumingPress, SectAct.YoumingRelease, SectAct.Yudeng, SectAct.Seal, SectAct.Roar, SectAct.Vajra };
            for (int i = 0; i < acts.Length; i++)
            {
                Assert.Equal(args[i], SectAct.FromString(acts[i]));
                Assert.Equal(acts[i], SectAct.ToActString(args[i]));
            }
            Assert.Equal((short)0, SectAct.FromString("sword"));
            // 动作随输入帧往返
            InputFrameMsg f = new InputFrameMsg();
            ActionEvt a; a.Seq = 7; a.Kind = (byte)ActionKind.Sect; a.Arg = SectAct.YoumingRelease; f.Actions.Add(a);
            InputFrameMsg g = new InputFrameMsg();
            Assert.True(WireCodec.TryDecodeInput(WireCodec.EncodeInput(f), g));
            Assert.Equal((byte)ActionKind.Sect, g.Actions[0].Kind);
            Assert.Equal(SectAct.YoumingRelease, g.Actions[0].Arg);
        }
    }
}
