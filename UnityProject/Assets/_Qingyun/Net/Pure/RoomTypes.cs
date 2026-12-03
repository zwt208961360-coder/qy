using System;
using System.Collections.Generic;

namespace Qingyun.Net.Wire
{
    public static class TeamId
    {
        public const byte Zheng = 0;     // 正道 / 青云门 / web team 'p'
        public const byte Xie = 1;       // 邪道 / 雾都 / web team 'e'
        public const byte None = 255;

        public static string Name(byte t) { return t == Zheng ? "正道" : (t == Xie ? "邪道" : "观战"); }
        public static string Sect(byte t) { return t == Zheng ? "青云门" : (t == Xie ? "雾都" : ""); }
        public static char WebTeam(byte t) { return t == Xie ? 'e' : 'p'; }
        public static byte Other(byte t) { return t == Zheng ? Xie : Zheng; }
    }

    public enum SeatKind : byte { Empty = 0, Human = 1, Ai = 2 }

    public enum ArenaPhase : byte { Lobby = 0, Countdown = 1, Playing = 2, Results = 3 }

    /// <summary>One entry of the 功法栏: Id indexes Catalog.GongfaIds, Lv 1..3.</summary>
    public struct GongfaLv
    {
        public byte Id;
        public byte Lv;
        public GongfaLv(int id, int lv) { Id = (byte)id; Lv = (byte)lv; }
    }

    /// <summary>
    /// Realm + carried 法宝 + 功法 of one fighter. Field names mirror Core.Sim.Loadout
    /// (Swords/Orb/Pofog/Guard/Jade/Qi/Blink/Wave/Mist/Palm) so the Game layer can copy them 1:1.
    /// </summary>
    public sealed class Loadout
    {
        public byte Realm = 1;          // 0 凡人, 1 筑基, 2 结丹, 3 元婴, 4 阳神
        public byte Stage = 2;          // 0 初期, 1 中期, 2 后期, 3 圆满
        public byte Swords = 3;         // 飞剑
        public byte Orbs;               // 控水珠 (Core: Loadout.Orb)
        public bool Guard, Jade, Qi;    // 随身剑 / 玉盾 / 黑煞真气
        public bool Blink;              // 人剑合一
        public bool Wave, Mist, Pofog, Palm;   // 剑气 / 聚云 / 破雾 / 破雾掌
        public bool Blood;              // 汲血(邪修专属)
        public readonly List<GongfaLv> Gongfa = new List<GongfaLv>();

        public int AttackCount { get { return Swords + Orbs; } }
        public int DefenseCount { get { return (Guard ? 1 : 0) + (Jade ? 1 : 0) + (Qi ? 1 : 0); } }
        public int SpellCount { get { return (Wave ? 1 : 0) + (Mist ? 1 : 0) + (Pofog ? 1 : 0) + (Palm ? 1 : 0) + (Blood ? 1 : 0); } }

        public int GongfaLevel(int id)
        {
            for (int i = 0; i < Gongfa.Count; i++) if (Gongfa[i].Id == id) return Gongfa[i].Lv;
            return 0;
        }

        public void CopyFrom(Loadout o)
        {
            Realm = o.Realm; Stage = o.Stage; Swords = o.Swords; Orbs = o.Orbs;
            Guard = o.Guard; Jade = o.Jade; Qi = o.Qi; Blink = o.Blink;
            Wave = o.Wave; Mist = o.Mist; Pofog = o.Pofog; Palm = o.Palm; Blood = o.Blood;
            Gongfa.Clear(); Gongfa.AddRange(o.Gongfa);
        }

        public Loadout Clone() { Loadout l = new Loadout(); l.CopyFrom(this); return l; }

        public bool SameAs(Loadout o)
        {
            if (Realm != o.Realm || Stage != o.Stage || Swords != o.Swords || Orbs != o.Orbs) return false;
            if (Guard != o.Guard || Jade != o.Jade || Qi != o.Qi || Blink != o.Blink) return false;
            if (Wave != o.Wave || Mist != o.Mist || Pofog != o.Pofog || Palm != o.Palm || Blood != o.Blood) return false;
            if (Gongfa.Count != o.Gongfa.Count) return false;
            for (int i = 0; i < Gongfa.Count; i++)
                if (Gongfa[i].Id != o.Gongfa[i].Id || Gongfa[i].Lv != o.Gongfa[i].Lv) return false;
            return true;
        }
    }

    /// <summary>Everything the host/owner can edit on a seat (human or AI).</summary>
    public sealed class SeatConfig
    {
        public const byte PresetCustom = 255;
        public byte Preset = PresetCustom;       // 0..2 role preset the loadout was filled from, 255 = 自定义
        public readonly Loadout Loadout = new Loadout();
        public byte AiSkill = 70;                // 战斗水平 percent (10..100) -> Core ai.skill = value / 100
        public bool AiSense = true;              // AI 神识
        public string AiName = "";               // AI display name

        public float SkillFloat { get { return AiSkill / 100f; } }

        public void CopyFrom(SeatConfig o)
        {
            Preset = o.Preset; Loadout.CopyFrom(o.Loadout); AiSkill = o.AiSkill; AiSense = o.AiSense; AiName = o.AiName;
        }

        public SeatConfig Clone() { SeatConfig c = new SeatConfig(); c.CopyFrom(this); return c; }
    }

    public sealed class SeatInfo
    {
        public SeatKind Kind;
        public bool Locked;                      // empty seat closed by the host
        public bool AutoFill;                    // AI created by "AI 补位" at match start (removed on return to room)
        public ulong ClientId;
        public string Nick = "";
        public bool Ready;
        public ushort RttMs;
        public short ActorId = -1;
        public readonly SeatConfig Cfg = new SeatConfig();

        public bool IsHuman { get { return Kind == SeatKind.Human; } }
        public bool IsAi { get { return Kind == SeatKind.Ai; } }
        public bool IsEmpty { get { return Kind == SeatKind.Empty; } }

        public void Clear()
        {
            Kind = SeatKind.Empty; Locked = false; AutoFill = false; ClientId = 0; Nick = ""; Ready = false; RttMs = 0; ActorId = -1;
            Cfg.CopyFrom(new SeatConfig());
        }
    }

    public static class ArenaMaps
    {
        public static readonly string[] Names = { "云海", "演武场", "废城" };
    }

    public sealed class RoomOptions
    {
        public string Name = "云海正邪";
        public byte Map;                         // 0 云海(全程空战) 1 演武场 2 废城
        public bool UniformRealm = true;         // 统一修为
        public byte UniRealm = 1;                // 统一修为时全员境界
        public byte UniStage = 2;                // 统一修为时全员小境界 (后期)
        public bool AiFill = false;              // 开局时空位自动补 AI (默认关闭: 房间设置几个人就是几个人)
        public ushort RoundSeconds = 300;
        public bool RespawnOn;                   // 复活开关
        public byte RespawnMax = 1;              // 每人复活次数
        public bool FriendlyFire;                // 友伤
        public byte SenseLimit;                  // 神识限制: 0 不限制(按功法) 1 全员禁用神识
        public byte CountdownSeconds = 3;        // 战前倒计时
        public bool FriendlySpawn = true;        // 己方出生点 (同队出生在一起)
        /// <summary>双方门派(Catalog.SectIds 下标, 与 Core Sects.Ids 同序): 队伍 0(我方/房主方) 默认青云, 队伍 1(敌方) 默认雾都。
        /// 决定该方全员(含 AI 补位)的法宝、功法与配色。</summary>
        public byte Sect0 = Catalog.DefaultSect0;
        public byte Sect1 = Catalog.DefaultSect1;

        public byte SectOf(int team) { return team == 1 ? Sect1 : Sect0; }
        public void SetSect(int team, byte sect) { if (team == 1) Sect1 = sect; else Sect0 = sect; }

        public void CopyFrom(RoomOptions o)
        {
            Sect0 = o.Sect0; Sect1 = o.Sect1;
            Name = o.Name; Map = o.Map; UniformRealm = o.UniformRealm; UniRealm = o.UniRealm; UniStage = o.UniStage;
            AiFill = o.AiFill; RoundSeconds = o.RoundSeconds; RespawnOn = o.RespawnOn; RespawnMax = o.RespawnMax;
            FriendlyFire = o.FriendlyFire; SenseLimit = o.SenseLimit; CountdownSeconds = o.CountdownSeconds; FriendlySpawn = o.FriendlySpawn;
        }

        public RoomOptions Clone() { RoomOptions r = new RoomOptions(); r.CopyFrom(this); return r; }
    }

    public sealed class RoomState
    {
        /// <summary>每方座位上限(实际不限人数: 32 人对 32 人以内都可)。座位号 = 队伍*SeatsPerTeam + 队内序号。</summary>
        public const int SeatsPerTeam = 16;
        public const int SeatCount = SeatsPerTeam * 2;

        public ushort Version;
        public ArenaPhase Phase;
        public byte Countdown;
        public uint Seed;
        public ulong HostId;
        public readonly RoomOptions Options = new RoomOptions();
        public readonly SeatInfo[] Seats = new SeatInfo[SeatCount];

        public RoomState()
        {
            for (int i = 0; i < SeatCount; i++) Seats[i] = new SeatInfo();
        }

        public static int TeamOf(int seat) { return seat / SeatsPerTeam; }
        public static int IndexOf(int seat) { return seat % SeatsPerTeam; }
        public static int SeatId(int team, int idx) { return team * SeatsPerTeam + idx; }

        public int FindSeat(ulong clientId)
        {
            for (int i = 0; i < SeatCount; i++) if (Seats[i].IsHuman && Seats[i].ClientId == clientId) return i;
            return -1;
        }

        public int Count(int team, SeatKind kind)
        {
            int n = 0;
            for (int i = 0; i < SeatsPerTeam; i++) if (Seats[SeatId(team, i)].Kind == kind) n++;
            return n;
        }

        public int HumanTotal { get { return Count(0, SeatKind.Human) + Count(1, SeatKind.Human); } }
    }

    public enum RoomCmdKind : byte
    {
        None = 0,
        Sit = 1,             // Seat = target seat
        SetReady = 2,        // Arg 0/1
        SetSeatConfig = 3,   // Seat + Cfg (owner or host)
        SetOptions = 4,      // host: Options
        Move = 5,            // host: Seat -> Arg (swap if occupied)
        Kick = 6,            // host: Seat
        AddAi = 7,           // host: Seat (+ optional Cfg: if HasCfg)
        RemoveAi = 8,        // host: Seat
        LockSeat = 9,        // host: Seat, Arg 0/1
        StartCountdown = 10, // host
        CancelCountdown = 11,// host
        BackToRoom = 12,     // host (from results)
        Rematch = 13         // host (from results)
    }

    public sealed class RoomCmd
    {
        public RoomCmdKind Kind;
        public byte Seat;
        public byte Arg;
        public bool HasCfg;
        public readonly SeatConfig Cfg = new SeatConfig();
        public bool HasOptions;
        public readonly RoomOptions Options = new RoomOptions();
    }

    public sealed class ChatMsg
    {
        public const int MaxChars = 120;
        public ulong SenderId;
        public byte Team = TeamId.None;
        public bool System;
        public string Nick = "";
        public string Text = "";
    }

    public struct ResultRow
    {
        public byte Team;
        public byte Seat;
        public bool IsAi;
        public string Nick;
        public ushort Kills, Deaths, PerfectDefs, RttMs;
        public float Damage;
        public float HpFrac;      // 0..1 remaining hp at the end
    }

    public sealed class MatchResultMsg
    {
        public const byte Draw = 255;
        public const byte ReasonElimination = 0;
        public const byte ReasonTimeUp = 1;
        public const byte ReasonAbandoned = 2;

        public byte Winner = Draw;
        public byte Reason;
        public float Duration;
        public float HpFracZheng, HpFracXie;
        public readonly List<ResultRow> Rows = new List<ResultRow>();
    }

    /// <summary>One fighter to spawn when the match starts (human seat or AI seat).</summary>
    public sealed class PlannedActor
    {
        public int SeatId;
        public byte Team;
        public byte Index;           // seat index inside the team (spawn point index)
        public bool IsAi;
        public ulong ClientId;
        public string Nick = "";
        public byte Preset;
        public byte Sect;            // 本方门派(Catalog.SectIds 下标): 开局按门派套法宝/功法/配色
        public float Skill = 0.7f;   // AI only: Core ai.skill
        public bool Sense = true;    // AI neural sense on; humans: whether sense is allowed (SenseLimit)
        public bool SenseAllowed = true;
        public Loadout Loadout = new Loadout();   // EFFECTIVE loadout (uniform realm already applied)
        public int ActorId = -1;
    }

    public sealed class TeamActorStatus
    {
        public int ActorId;
        public byte Team;
        public bool Alive;           // false while dead (and spectating)
        public bool OutForGood;      // dead with no respawn left
        public float HpFrac;         // 0..1
    }

    /// <summary>Filled by the Game layer on the host (INetTeamGameBridge.ServerQueryTeamStatus).</summary>
    public sealed class TeamStatus
    {
        public readonly List<TeamActorStatus> Actors = new List<TeamActorStatus>();
        public void Clear() { Actors.Clear(); }
    }
}
