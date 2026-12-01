import io
A = 'C:/QingyunUnity/UnityProject/Assets/_Qingyun/'
def rd(p): return io.open(A + p, encoding='utf8').read()
def wr(p, s): io.open(A + p, 'w', encoding='utf8', newline='').write(s)

# ---- 结算面板为空: ServerCollectResults 原先遍历一个空列表, 从未创建任何行
s = rd('Game/NetBridge.cs')
a = s.index('        public void ServerCollectResults(MatchResultMsg into)')
b = s.index('        public void OnMatchResult(MatchResultMsg result)')
s = s[:a] + '''        public void ServerCollectResults(MatchResultMsg into)
        {
            _over = true;
            into.Rows.Clear();
            foreach (var kv in _planOf)
            {
                var a = kv.Key; var p = kv.Value;
                int k, d; float dm; _kills.TryGetValue(a, out k); _deaths.TryGetValue(a, out d); _dmg.TryGetValue(a, out dm);
                var row = new ResultRow { Team = p.Team, Seat = (byte)p.SeatId, IsAi = p.IsAi, Nick = p.Nick ?? "" };
                row.Kills = (ushort)k; row.Deaths = (ushort)d; row.Damage = dm > 0 ? dm : Mathf.Max(0, a.MaxHp - a.Hp);
                row.PerfectDefs = (ushort)a.NPerfect; row.HpFrac = a.MaxHp > 0 ? Mathf.Clamp01(a.Hp / a.MaxHp) : 0;
                into.Rows.Add(row);
            }
            into.Rows.Sort((x, y) => x.Team != y.Team ? x.Team.CompareTo(y.Team) : y.Kills.CompareTo(x.Kills));
        }

''' + s[b:]
wr('Game/NetBridge.cs', s)

# ---- 房间里显示「开局人数」, 避免 AI 补位的结果出人意料
s = rd('Net/Pure/RoomModel.cs')
s = s.replace('        public const int AiFillMin = 3;', '''        public const int AiFillMin = 3;
        /// <summary>按当前座位和「AI 补位」设置, 开局时双方各有多少人(界面预览用)。</summary>
        public static void PlannedCounts(RoomState st, out int zheng, out int xie)
        {
            int[] occ = new int[2];
            for (int t = 0; t < 2; t++) for (int i = 0; i < RoomState.SeatsPerTeam; i++) if (!st.Seats[RoomState.SeatId(t, i)].IsEmpty) occ[t]++;
            if (st.Options.AiFill) { int tg = Math.Max(AiFillMin, Math.Max(occ[0], occ[1])); for (int t = 0; t < 2; t++) { int free = 0; for (int i = 0; i < RoomState.SeatsPerTeam; i++) { SeatInfo s = st.Seats[RoomState.SeatId(t, i)]; if (s.IsEmpty && !s.Locked) free++; } occ[t] = Math.Max(occ[t], Math.Min(tg, occ[t] + free)); } }
            zheng = occ[0]; xie = occ[1];
        }''', 1)
wr('Net/Pure/RoomModel.cs', s)
s = rd('Net/RoomView.cs')
old = '        GUI.Label(new Rect(r.xMax - 270f, r.y + 12f, 150f, 24f), host ? "房主" : "延迟 " + _s.LocalRttMs + " ms", _lbl);'
if old not in s:
    old = '            GUI.Label(new Rect(r.xMax - 270f, r.y + 12f, 150f, 24f), host ? "房主" : "延迟 " + _s.LocalRttMs + " ms", _lbl);'
assert old in s
s = s.replace(old, old + '''
            { int pz, px; RoomModel.PlannedCounts(st, out pz, out px); GUI.Label(new Rect(r.xMax - 430f, r.y + 12f, 150f, 24f), "开局 " + pz + " v " + px, _lbl); }''')
wr('Net/RoomView.cs', s)
print('ok')
