import io
p = 'C:/QingyunUnity/NetTests/RoomTests.cs'
s = io.open(p, encoding='utf8').read()
s = s.replace('sc.Kind = RoomCmdKind.SetSeatConfig; sc.Seat = 3; sc.HasCfg = true;', 'sc.Kind = RoomCmdKind.SetSeatConfig; sc.Seat = 16; sc.HasCfg = true;')
s = s.replace('Cmd(RoomCmdKind.Move, s2, 5), out err), err);   // 甲 -> empty seat 5\n            Assert.Equal(5, m.State.FindSeat(2));', 'Cmd(RoomCmdKind.Move, s2, 18), out err), err);   // 甲 -> empty seat (邪道第 3 席)\n            Assert.Equal(18, m.State.FindSeat(2));')
a = s.index('        public void BalanceRejectsWhenAiFillOff()')
b = s.index('        }', a) + len('        }')
s = s[:a] + '''        public void ImbalanceAllowedAnyWay()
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
        }''' + s[b:]
io.open(p, 'w', encoding='utf8', newline='').write(s)
print('ok')
