using System;
using System.Collections.Generic;

namespace Qingyun.Net.Wire
{
    /// <summary>
    /// Authoritative room logic (host side), pure C#. NetSession routes RoomCmd messages into Apply();
    /// every accepted change bumps State.Version and the session rebroadcasts State (reliable).
    /// Guests only ever hold a decoded RoomState replica.
    /// </summary>
    public sealed class RoomModel
    {
        public readonly RoomState State = new RoomState();
        /// <summary>Clients the host must disconnect (filled by Kick).</summary>
        public readonly List<ulong> PendingKicks = new List<ulong>();
        private readonly Random _rng;

        public RoomModel(ulong hostId, string hostNick, int rngSeed)
        {
            _rng = new Random(rngSeed);
            State.HostId = hostId;
            SeatInfo h = State.Seats[0];
            h.Kind = SeatKind.Human;
            h.ClientId = hostId;
            h.Nick = Handshake.SanitizeNick(hostNick);
            h.Ready = true;
            ApplyDefaultCfg(h, 0);
            Touch();
        }

        private void Touch() { unchecked { State.Version++; } }

        public bool IsHost(ulong id) { return id == State.HostId; }

        // ------------------------------------------------------------------ helpers
        private void ApplyDefaultCfg(SeatInfo seat, int seatId)
        {
            byte team = (byte)RoomState.TeamOf(seatId);
            int idx = RoomState.IndexOf(seatId);
            int realm = State.Options.UniformRealm ? State.Options.UniRealm : 1;
            int stage = State.Options.UniformRealm ? State.Options.UniStage : 2;
            int pi = idx % LoadoutTable.PresetCount;
            seat.Cfg.Preset = (byte)pi;
            byte side = (byte)(Catalog.SectEvil(State.Options.SectOf(team)) ? TeamId.Xie : TeamId.Zheng);     // 预设表按本方门派正邪取
            seat.Cfg.Loadout.CopyFrom(LoadoutTable.Get(side, pi, realm, stage));
            seat.Cfg.AiSkill = RoomRules.DefaultAiSkill(team, pi);
            seat.Cfg.AiSense = true;
        }

        private int HumansIn(int team) { return State.Count(team, SeatKind.Human); }
        private int TeamOccupied(int team) { int n = 0; for (int i = 0; i < RoomState.SeatsPerTeam; i++) if (!State.Seats[RoomState.SeatId(team, i)].IsEmpty) n++; return n; }
        public const int AiFillMin = 3;
        /// <summary>按当前座位和「AI 补位」设置, 开局时双方各有多少人(界面预览用)。</summary>
        public static void PlannedCounts(RoomState st, out int zheng, out int xie)
        {
            int[] occ = new int[2];
            for (int t = 0; t < 2; t++) for (int i = 0; i < RoomState.SeatsPerTeam; i++) if (!st.Seats[RoomState.SeatId(t, i)].IsEmpty) occ[t]++;
            if (st.Options.AiFill) { int tg = Math.Max(AiFillMin, Math.Max(occ[0], occ[1])); for (int t = 0; t < 2; t++) { int free = 0; for (int i = 0; i < RoomState.SeatsPerTeam; i++) { SeatInfo s = st.Seats[RoomState.SeatId(t, i)]; if (s.IsEmpty && !s.Locked) free++; } occ[t] = Math.Max(occ[t], Math.Min(tg, occ[t] + free)); } }
            zheng = occ[0]; xie = occ[1];
        }
        private int AiFillTarget() { return Math.Max(AiFillMin, Math.Max(TeamOccupied(0), TeamOccupied(1))); }

        private int PalmCount(int team, int exceptSeat)
        {
            int n = 0;
            for (int i = 0; i < RoomState.SeatsPerTeam; i++)
            {
                int sid = RoomState.SeatId(team, i);
                if (sid == exceptSeat) continue;
                SeatInfo s = State.Seats[sid];
                if (!s.IsEmpty && s.Cfg.Loadout.Palm) n++;
            }
            return n;
        }

        private List<string> UsedAiNames()
        {
            List<string> u = new List<string>();
            for (int i = 0; i < RoomState.SeatCount; i++)
                if (!State.Seats[i].IsEmpty) u.Add(State.Seats[i].IsAi ? State.Seats[i].Cfg.AiName : State.Seats[i].Nick);
            return u;
        }

        /// <summary>The loadout actually used in the match for a seat (uniform realm override applied).</summary>
        public Loadout Effective(int seatId) { return EffectiveFor(State, seatId); }

        public static Loadout EffectiveFor(RoomState st, int seatId)
        {
            Loadout l = st.Seats[seatId].Cfg.Loadout.Clone();
            if (st.Options.UniformRealm)
            {
                l.Realm = st.Options.UniRealm;
                l.Stage = st.Options.UniStage;
                LoadoutRules.StripGated(l);
            }
            return l;
        }

        /// <summary>Fighters described by a room state (host after AI fill, or a guest's replica when the match starts).</summary>
        public static List<PlannedActor> PlanFromState(RoomState st)
        {
            List<PlannedActor> plan = new List<PlannedActor>();
            bool senseOk = st.Options.SenseLimit == 0;
            for (int i = 0; i < RoomState.SeatCount; i++)
            {
                SeatInfo s = st.Seats[i];
                if (s.IsEmpty) continue;
                PlannedActor p = new PlannedActor();
                p.SeatId = i;
                p.Team = (byte)RoomState.TeamOf(i);
                p.Index = (byte)RoomState.IndexOf(i);
                p.IsAi = s.IsAi;
                p.ClientId = s.IsHuman ? s.ClientId : 0;
                p.Nick = s.IsAi ? s.Cfg.AiName : s.Nick;
                p.Preset = s.Cfg.Preset;
                p.Sect = st.Options.SectOf(p.Team);
                p.Skill = AiTier.Clamp(s.Cfg.AiSkill) / 100f;
                p.SenseAllowed = senseOk;
                p.Sense = senseOk && s.Cfg.AiSense;
                p.Loadout = EffectiveFor(st, i);
                p.ActorId = s.ActorId;
                plan.Add(p);
            }
            return plan;
        }

        private bool CheckSeatLoadout(int seatId, SeatConfig cfg, out string err)
        {
            err = null;
            Loadout l = cfg.Loadout.Clone();
            if (State.Options.UniformRealm) { l.Realm = State.Options.UniRealm; l.Stage = State.Options.UniStage; }
            List<string> errs = new List<string>();
            List<string> warns = new List<string>();
            if (!LoadoutRules.Validate(l, errs, warns)) { err = errs[0]; return false; }
            int team = RoomState.TeamOf(seatId);
            if (l.Blood && !Catalog.SectEvil(State.Options.SectOf(team))) { err = "汲血是邪修(雾都/风雨楼)专属神通"; return false; }
            if (l.Palm && RoomRules.MaxPalmPerTeam > 0 && PalmCount(team, seatId) >= RoomRules.MaxPalmPerTeam)
            {
                err = "五行掌诀每队至多 " + RoomRules.MaxPalmPerTeam + " 人携带";
                return false;
            }
            return true;
        }

        public bool CanEditSeat(ulong sender, int seatId)
        {
            if (seatId < 0 || seatId >= RoomState.SeatCount) return false;
            SeatInfo s = State.Seats[seatId];
            if (s.IsEmpty) return false;
            if (IsHost(sender)) return true;
            return s.IsHuman && s.ClientId == sender;
        }

        // ------------------------------------------------------------------ join / leave
        public bool OnJoin(ulong id, string nick)
        {
            if (State.FindSeat(id) >= 0) return true;
            int z = HumansIn(TeamId.Zheng), x = HumansIn(TeamId.Xie);
            byte first = z <= x ? TeamId.Zheng : TeamId.Xie;
            if (z == x) first = TeamId.Xie;       // host sits in 正道: first guest goes to 邪道
            int seat = FreeSeat(first);
            if (seat < 0) seat = FreeSeat(TeamId.Other(first));
            if (seat < 0) seat = ReplaceAutoSeat(first);
            if (seat < 0) return false;
            SeatInfo s = State.Seats[seat];
            s.Clear();
            s.Kind = SeatKind.Human;
            s.ClientId = id;
            s.Nick = Handshake.SanitizeNick(nick);
            ApplyDefaultCfg(s, seat);
            Touch();
            return true;
        }

        private int FreeSeat(byte team)
        {
            for (int i = 0; i < RoomState.SeatsPerTeam; i++)
            {
                int sid = RoomState.SeatId(team, i);
                SeatInfo s = State.Seats[sid];
                if (s.IsEmpty && !s.Locked) return sid;
            }
            return -1;
        }

        /// <summary>When the room is full of AI seats a joining human replaces an AI in the (smaller) team.</summary>
        private int ReplaceAutoSeat(byte team)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                byte t = pass == 0 ? team : TeamId.Other(team);
                for (int i = RoomState.SeatsPerTeam - 1; i >= 0; i--)
                {
                    int sid = RoomState.SeatId(t, i);
                    if (State.Seats[sid].IsAi) { State.Seats[sid].Clear(); return sid; }
                }
            }
            return -1;
        }

        public void OnLeave(ulong id)
        {
            int s = State.FindSeat(id);
            if (s < 0) return;
            if (State.Phase == ArenaPhase.Lobby || State.Phase == ArenaPhase.Countdown || State.Phase == ArenaPhase.Results)
                State.Seats[s].Clear();
            else
            {
                // match running: keep the seat entry (stats / spectators) but detach the connection
                State.Seats[s].ClientId = 0;
                State.Seats[s].Kind = SeatKind.Ai;
                State.Seats[s].Cfg.AiName = State.Seats[s].Nick + "(托管)";
                State.Seats[s].AutoFill = true;
            }
            if (State.Phase == ArenaPhase.Countdown) CancelCountdown();
            Touch();
        }

        public void SetRtt(ulong id, int ms)
        {
            int s = State.FindSeat(id);
            if (s < 0) return;
            ushort v = (ushort)(ms < 0 ? 0 : (ms > 65535 ? 65535 : ms));
            if (State.Seats[s].RttMs != v) { State.Seats[s].RttMs = v; }
        }

        // ------------------------------------------------------------------ commands
        public bool Apply(ulong sender, RoomCmd c, out string err)
        {
            err = null;
            bool host = IsHost(sender);
            int seat = c.Seat;
            switch (c.Kind)
            {
                case RoomCmdKind.Sit: return DoSit(sender, seat, out err);
                case RoomCmdKind.SetReady: return DoReady(sender, c.Arg != 0, out err);
                case RoomCmdKind.SetSeatConfig: return DoSetConfig(sender, seat, c.Cfg, out err);
                case RoomCmdKind.SetOptions:
                    if (!host) { err = "只有房主可以修改房间设置"; return false; }
                    return DoSetOptions(c.Options, out err);
                case RoomCmdKind.Move:
                    if (!host) { err = "只有房主可以调整座位"; return false; }
                    return DoMove(seat, c.Arg, out err);
                case RoomCmdKind.Kick:
                    if (!host) { err = "只有房主可以踢人"; return false; }
                    return DoKick(seat, out err);
                case RoomCmdKind.AddAi:
                    if (!host) { err = "只有房主可以添加 AI"; return false; }
                    return DoAddAi(seat, c.HasCfg ? c.Cfg : null, out err);
                case RoomCmdKind.RemoveAi:
                    if (!host) { err = "只有房主可以移除 AI"; return false; }
                    return DoRemoveAi(seat, out err);
                case RoomCmdKind.LockSeat:
                    if (!host) { err = "只有房主可以锁定座位"; return false; }
                    return DoLock(seat, c.Arg != 0, out err);
                case RoomCmdKind.StartCountdown:
                    if (!host) { err = "只有房主可以开始"; return false; }
                    return StartCountdown(out err);
                case RoomCmdKind.CancelCountdown:
                    if (!host) { err = "只有房主可以取消"; return false; }
                    if (State.Phase != ArenaPhase.Countdown) return true;
                    CancelCountdown();
                    return true;
                case RoomCmdKind.BackToRoom:
                    if (!host) { err = "只有房主可以返回房间"; return false; }
                    BackToRoom();
                    return true;
                case RoomCmdKind.Rematch:
                    if (!host) { err = "只有房主可以再来一局"; return false; }
                    return Rematch(out err);
            }
            err = "未知指令";
            return false;
        }

        private bool LobbyOnly(out string err)
        {
            err = null;
            if (State.Phase != ArenaPhase.Lobby) { err = "对局进行中或倒计时中, 暂时不能修改"; return false; }
            return true;
        }

        private bool BalanceAfter(int humanZ, int humanX, out string err)
        {
            err = null;
            if (!RoomRules.BalanceOk(humanZ, humanX, State.Options.AiFill))
            {
                err = "双方人数差不能超过 1 (开启「AI 补位」可放宽)";
                return false;
            }
            return true;
        }

        private bool DoSit(ulong sender, int target, out string err)
        {
            if (!LobbyOnly(out err)) return false;
            int cur = State.FindSeat(sender);
            if (cur < 0) { err = "你不在房间里"; return false; }
            if (target < 0 || target >= RoomState.SeatCount) { err = "座位无效"; return false; }
            if (target == cur) return true;
            SeatInfo t = State.Seats[target];
            if (!t.IsEmpty || t.Locked) { err = t.Locked ? "该座位已被房主锁定" : "该座位已有人"; return false; }
            int z = HumansIn(0), x = HumansIn(1);
            int tc = RoomState.TeamOf(cur), tt = RoomState.TeamOf(target);
            if (tc != tt) { if (tc == 0) { z--; x++; } else { x--; z++; } }
            if (!BalanceAfter(z, x, out err)) return false;
            MoveSeat(cur, target);
            State.Seats[target].Ready = IsHost(sender);
            FixPalm(target);
            Touch();
            return true;
        }

        /// <summary>Move a seat's occupant (any kind) to an empty seat, re-deriving team-dependent defaults.</summary>
        private void MoveSeat(int from, int to)
        {
            SeatInfo a = State.Seats[from], b = State.Seats[to];
            CopySeat(a, b);
            bool keepLock = a.Locked;
            a.Clear();
            a.Locked = false;
            if (keepLock) a.Locked = false;
        }

        private static void CopySeat(SeatInfo src, SeatInfo dst)
        {
            dst.Kind = src.Kind; dst.AutoFill = src.AutoFill; dst.ClientId = src.ClientId; dst.Nick = src.Nick;
            dst.Ready = src.Ready; dst.RttMs = src.RttMs; dst.ActorId = src.ActorId; dst.Cfg.CopyFrom(src.Cfg);
        }

        /// <summary>If a seat moved to another team and now breaks the palm limit, drop the palm there.</summary>
        private void FixPalm(int seatId)
        {
            SeatInfo s = State.Seats[seatId];
            if (RoomRules.MaxPalmPerTeam > 0 && s.Cfg.Loadout.Palm && PalmCount(RoomState.TeamOf(seatId), seatId) >= RoomRules.MaxPalmPerTeam)
            {
                s.Cfg.Loadout.Palm = false;
                s.Cfg.Preset = SeatConfig.PresetCustom;
            }
        }

        private bool DoReady(ulong sender, bool ready, out string err)
        {
            err = null;
            int s = State.FindSeat(sender);
            if (s < 0) { err = "你不在房间里"; return false; }
            if (State.Phase == ArenaPhase.Countdown && !ready) { CancelCountdown(); }
            else if (State.Phase != ArenaPhase.Lobby && State.Phase != ArenaPhase.Results) { err = "对局进行中"; return false; }
            State.Seats[s].Ready = IsHost(sender) ? true : ready;
            Touch();
            return true;
        }

        private bool DoSetConfig(ulong sender, int seatId, SeatConfig cfg, out string err)
        {
            if (!LobbyOnly(out err)) return false;
            if (!CanEditSeat(sender, seatId)) { err = "你只能编辑自己的座位"; return false; }
            SeatConfig c = cfg.Clone();
            LoadoutRules.Normalize(c.Loadout);
            c.AiSkill = AiTier.Clamp(c.AiSkill);
            if (c.AiName != null && c.AiName.Length > 12) c.AiName = c.AiName.Substring(0, 12);
            if (c.Preset >= LoadoutTable.PresetCount) c.Preset = SeatConfig.PresetCustom;
            if (!CheckSeatLoadout(seatId, c, out err)) return false;
            SeatInfo s = State.Seats[seatId];
            if (!s.IsAi)
            {
                // AI-only knobs are ignored for humans
                c.AiSkill = s.Cfg.AiSkill; c.AiSense = s.Cfg.AiSense; c.AiName = s.Cfg.AiName;
            }
            else if (string.IsNullOrEmpty(c.AiName)) c.AiName = s.Cfg.AiName;
            s.Cfg.CopyFrom(c);
            if (!IsHost(s.ClientId) || !s.IsHuman) s.Ready = s.IsHuman ? false : s.Ready;
            Touch();
            return true;
        }

        private bool DoSetOptions(RoomOptions o, out string err)
        {
            if (!LobbyOnly(out err)) return false;
            RoomOptions n = o.Clone();
            string nm = Handshake.SanitizeNick(n.Name);
            n.Name = (nm == "无名") ? "云海正邪" : nm;
            if (n.Name.Length > 16) n.Name = n.Name.Substring(0, 16);
            if (n.Map >= ArenaMaps.Names.Length) n.Map = 0;
            if (n.UniRealm >= Catalog.RealmNames.Length) n.UniRealm = (byte)(Catalog.RealmNames.Length - 1);
            if (n.UniStage >= Catalog.StageNames.Length) n.UniStage = (byte)(Catalog.StageNames.Length - 1);
            if (n.RoundSeconds < RoomRules.MinRoundSeconds) n.RoundSeconds = (ushort)RoomRules.MinRoundSeconds;
            if (n.RoundSeconds > RoomRules.MaxRoundSeconds) n.RoundSeconds = (ushort)RoomRules.MaxRoundSeconds;
            if (n.RespawnMax > 9) n.RespawnMax = 9;
            if (n.SenseLimit > 1) n.SenseLimit = 1;
            if (n.CountdownSeconds < 1) n.CountdownSeconds = 1;
            if (n.CountdownSeconds > 10) n.CountdownSeconds = 10;
            if (!RoomRules.BalanceOk(HumansIn(0), HumansIn(1), n.AiFill))
            {
                err = "关闭「AI 补位」前请先让双方人数差不超过 1";
                return false;
            }
            if (!Catalog.SectValid(n.Sect0)) n.Sect0 = Catalog.DefaultSect0;
            if (!Catalog.SectValid(n.Sect1)) n.Sect1 = Catalog.DefaultSect1;
            err = null;
            bool realmChanged = n.UniformRealm != State.Options.UniformRealm || n.UniRealm != State.Options.UniRealm || n.UniStage != State.Options.UniStage;
            bool sectChanged = n.Sect0 != State.Options.Sect0 || n.Sect1 != State.Options.Sect1;
            State.Options.CopyFrom(n);
            if (sectChanged)
            {
                // 门派改了: 立即生效(随 RoomState 广播); 非邪道门派的一方去掉座位里的汲血, 并取消客人的准备
                for (int i = 0; i < RoomState.SeatCount; i++)
                {
                    SeatInfo s = State.Seats[i];
                    if (s.IsEmpty) continue;
                    if (s.Cfg.Loadout.Blood && !Catalog.SectEvil(n.SectOf(RoomState.TeamOf(i)))) s.Cfg.Loadout.Blood = false;
                    if (s.IsHuman && !IsHost(s.ClientId)) s.Ready = false;
                }
            }
            if (realmChanged)
            {
                for (int i = 0; i < RoomState.SeatCount; i++)
                {
                    SeatInfo s = State.Seats[i];
                    if (s.IsEmpty) continue;
                    if (n.UniformRealm)
                    {
                        s.Cfg.Loadout.Realm = n.UniRealm; s.Cfg.Loadout.Stage = n.UniStage;
                        LoadoutRules.StripGated(s.Cfg.Loadout);
                    }
                    if (s.IsHuman && !IsHost(s.ClientId)) s.Ready = false;
                }
            }
            Touch();
            return true;
        }

        private bool DoMove(int from, int to, out string err)
        {
            if (!LobbyOnly(out err)) return false;
            if (from < 0 || from >= RoomState.SeatCount || to < 0 || to >= RoomState.SeatCount) { err = "座位无效"; return false; }
            if (from == to) return true;
            SeatInfo a = State.Seats[from], b = State.Seats[to];
            if (a.IsEmpty) { err = "起始座位是空的"; return false; }
            if (b.IsEmpty && b.Locked) { err = "目标座位已锁定"; return false; }
            // humans per team after the move/swap
            int z = HumansIn(0), x = HumansIn(1);
            int tf = RoomState.TeamOf(from), tt = RoomState.TeamOf(to);
            if (tf != tt)
            {
                if (a.IsHuman) { if (tf == 0) { z--; x++; } else { x--; z++; } }
                if (b.IsHuman) { if (tt == 0) { z--; x++; } else { x--; z++; } }
            }
            if (!BalanceAfter(z, x, out err)) return false;
            if (b.IsEmpty) MoveSeat(from, to);
            else
            {
                SeatInfo tmp = new SeatInfo();
                CopySeat(a, tmp);
                CopySeat(b, a);
                CopySeat(tmp, b);
            }
            if (tf != tt)
            {
                FixPalm(to);
                if (!State.Seats[from].IsEmpty) FixPalm(from);
            }
            Touch();
            return true;
        }

        private bool DoKick(int seat, out string err)
        {
            err = null;
            if (seat < 0 || seat >= RoomState.SeatCount) { err = "座位无效"; return false; }
            SeatInfo s = State.Seats[seat];
            if (!s.IsHuman) { err = "该座位没有玩家"; return false; }
            if (IsHost(s.ClientId)) { err = "不能踢出房主"; return false; }
            PendingKicks.Add(s.ClientId);
            OnLeave(s.ClientId);
            return true;
        }

        private bool DoAddAi(int seat, SeatConfig cfg, out string err)
        {
            if (!LobbyOnly(out err)) return false;
            if (seat < 0 || seat >= RoomState.SeatCount) { err = "座位无效"; return false; }
            SeatInfo s = State.Seats[seat];
            if (!s.IsEmpty) { err = "该座位已有人"; return false; }
            if (s.Locked) { err = "该座位已锁定"; return false; }
            FillAi(seat, false);
            if (cfg != null)
            {
                SeatConfig c = cfg.Clone();
                LoadoutRules.Normalize(c.Loadout);
                c.AiSkill = AiTier.Clamp(c.AiSkill);
                if (string.IsNullOrEmpty(c.AiName)) c.AiName = State.Seats[seat].Cfg.AiName;
                string e2;
                if (CheckSeatLoadout(seat, c, out e2)) State.Seats[seat].Cfg.CopyFrom(c);
            }
            Touch();
            return true;
        }

        private void FillAi(int seat, bool auto)
        {
            SeatInfo s = State.Seats[seat];
            s.Clear();
            s.Kind = SeatKind.Ai;
            s.AutoFill = auto;
            s.Ready = true;
            ApplyDefaultCfg(s, seat);
            // avoid a second palm in the team
            FixPalm(seat);
            s.Cfg.AiName = AiNames.Pick(_rng, UsedAiNames());
            s.Nick = s.Cfg.AiName;
        }

        private bool DoRemoveAi(int seat, out string err)
        {
            if (!LobbyOnly(out err)) return false;
            if (seat < 0 || seat >= RoomState.SeatCount || !State.Seats[seat].IsAi) { err = "该座位不是 AI"; return false; }
            State.Seats[seat].Clear();
            Touch();
            return true;
        }

        private bool DoLock(int seat, bool locked, out string err)
        {
            if (!LobbyOnly(out err)) return false;
            if (seat < 0 || seat >= RoomState.SeatCount) { err = "座位无效"; return false; }
            SeatInfo s = State.Seats[seat];
            if (!s.IsEmpty) { err = "只能锁定空座位"; return false; }
            s.Locked = locked;
            Touch();
            return true;
        }

        // ------------------------------------------------------------------ start / match
        /// <summary>Why the match cannot start yet (null when it can).</summary>
        public string WhyCannotStart()
        {
            if (State.Phase != ArenaPhase.Lobby) return "房间不在准备阶段";
            if (State.HumanTotal < 1) return "房间里没有玩家";
            for (int i = 0; i < RoomState.SeatCount; i++)
            {
                SeatInfo s = State.Seats[i];
                if (s.IsHuman && !s.Ready && !IsHost(s.ClientId)) return s.Nick + " 尚未准备";
            }
            int[] actors = new int[2];
            for (int i = 0; i < RoomState.SeatCount; i++)
            {
                SeatInfo s = State.Seats[i];
                int t = RoomState.TeamOf(i);
                if (!s.IsEmpty) actors[t]++;
                if (!s.IsEmpty)
                {
                    string err;
                    if (!CheckSeatLoadout(i, s.Cfg, out err)) return TeamId.Name((byte)t) + "第" + (RoomState.IndexOf(i) + 1) + "席: " + err;
                }
            }
            if (State.Options.AiFill) { int tg = AiFillTarget(); for (int t = 0; t < 2; t++) if (actors[t] < tg) actors[t] = tg; }
            if (actors[0] < 1 || actors[1] < 1) return "双方至少各需要一名参战者 (可添加 AI 或开启 AI 补位)";
            return null;
        }

        public bool StartCountdown(out string err)
        {
            err = WhyCannotStart();
            if (err != null) return false;
            State.Phase = ArenaPhase.Countdown;
            State.Countdown = State.Options.CountdownSeconds;
            Touch();
            return true;
        }

        public void CancelCountdown()
        {
            if (State.Phase != ArenaPhase.Countdown) return;
            State.Phase = ArenaPhase.Lobby;
            State.Countdown = 0;
            Touch();
        }

        /// <summary>Call once per second during Countdown. Returns true when it reached zero (start the match now).</summary>
        public bool TickCountdown()
        {
            if (State.Phase != ArenaPhase.Countdown) return false;
            if (State.Countdown > 0) State.Countdown--;
            Touch();
            return State.Countdown == 0;
        }

        /// <summary>Fill empty seats with AI (if enabled), return the fighters to spawn. Phase stays Countdown until MarkPlaying.</summary>
        public List<PlannedActor> BuildPlan()
        {
            if (State.Options.AiFill)
            {
                // 每方补到「双方现有人数较大者(至少 3 人)」, 不再固定补满座位
                int target = AiFillTarget();
                for (int t = 0; t < 2; t++)
                {
                    int have = TeamOccupied(t);
                    for (int i = 0; i < RoomState.SeatsPerTeam && have < target; i++)
                    {
                        int sid = RoomState.SeatId(t, i);
                        if (State.Seats[sid].IsEmpty && !State.Seats[sid].Locked) { FillAi(sid, true); have++; }
                    }
                }
            }
            return PlanFromState(State);
        }

        public void MarkPlaying(uint seed, Dictionary<int, int> actorIdBySeat)
        {
            State.Phase = ArenaPhase.Playing;
            State.Countdown = 0;
            State.Seed = seed;
            for (int i = 0; i < RoomState.SeatCount; i++)
            {
                int aid;
                State.Seats[i].ActorId = (actorIdBySeat != null && actorIdBySeat.TryGetValue(i, out aid)) ? (short)aid : (short)-1;
            }
            Touch();
        }

        public void EndMatch()
        {
            State.Phase = ArenaPhase.Results;
            Touch();
        }

        public void BackToRoom()
        {
            State.Phase = ArenaPhase.Lobby;
            State.Countdown = 0;
            for (int i = 0; i < RoomState.SeatCount; i++)
            {
                SeatInfo s = State.Seats[i];
                s.ActorId = -1;
                if (s.AutoFill || (s.IsAi && s.Cfg.AiName != null && s.Cfg.AiName.EndsWith("(托管)"))) { s.Clear(); continue; }
                if (s.IsHuman) s.Ready = IsHost(s.ClientId);
            }
            Touch();
        }

        public bool Rematch(out string err)
        {
            err = null;
            BackToRoom();
            for (int i = 0; i < RoomState.SeatCount; i++) if (State.Seats[i].IsHuman) State.Seats[i].Ready = true;
            return StartCountdown(out err);
        }
    }
}
