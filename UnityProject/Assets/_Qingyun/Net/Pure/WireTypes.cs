using System;
using System.Collections.Generic;

namespace Qingyun.Net.Wire
{
    public struct NetVec3
    {
        public float X, Y, Z;
        public NetVec3(float x, float y, float z) { X = x; Y = y; Z = z; }

        public static NetVec3 operator +(NetVec3 a, NetVec3 b) { return new NetVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static NetVec3 operator -(NetVec3 a, NetVec3 b) { return new NetVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static NetVec3 operator *(NetVec3 a, float s) { return new NetVec3(a.X * s, a.Y * s, a.Z * s); }

        public float Length { get { return (float)Math.Sqrt(X * X + Y * Y + Z * Z); } }

        public NetVec3 Normalized()
        {
            float l = Length;
            if (l < 1e-6f) return new NetVec3(0f, 0f, 1f);
            return new NetVec3(X / l, Y / l, Z / l);
        }

        public static NetVec3 Lerp(NetVec3 a, NetVec3 b, float t)
        {
            return new NetVec3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
        }

        public override string ToString() { return "(" + X.ToString("0.###") + "," + Y.ToString("0.###") + "," + Z.ToString("0.###") + ")"; }
    }

    /// <summary>Bit layout of ActorState.Flags (ushort).</summary>
    public static class ActorFlags
    {
        public const ushort Fly = 1 << 0;
        public const ushort ShieldUp = 1 << 1;
        public const int DefKindShift = 2;                 // bits 2..3: 0 sword, 1 jade shield, 2 black qi, 3 reserved
        public const ushort DefKindMask = 3 << 2;
        public const ushort Dead = 1 << 4;
        public const ushort Bind = 1 << 5;
        public const ushort CloudBroken = 1 << 6;
        public const ushort Dashing = 1 << 7;
        public const ushort Ctl = 1 << 8;                  // sword-riding / control
        public const ushort OnGround = 1 << 9;
        public const ushort Hidden = 1 << 10;
        public const ushort Stagger = 1 << 11;
        public const ushort Slashing = 1 << 12;
        public const ushort QiChannel = 1 << 13;
        public const ushort ManaDry = 1 << 14;
        public const ushort Reserved = 1 << 15;
        /// <summary>幻化出来的分身(羽灯鸟妖): 客人据此把镜像 actor 标为幻影(Summoner = 同队最近的施术者)。与 Reserved 同位。</summary>
        public const ushort Phantom = 1 << 15;

        public static int GetDefKind(ushort flags) { return (flags & DefKindMask) >> DefKindShift; }
        public static ushort SetDefKind(ushort flags, int kind)
        {
            return (ushort)((flags & ~DefKindMask) | ((kind & 3) << DefKindShift));
        }
    }

    public struct ActorState
    {
        public ushort Id;
        public byte Team;
        public byte Kind;          // character archetype id (game-defined)
        public ushort Flags;
        public NetVec3 Pos;
        public NetVec3 Vel;
        public float Yaw;          // radians
        public float Pitch;        // radians
        public float Hp, Ling, Qi;
        public float TBind, TStagger, TRecall, TManaLock;   // status timers (s), 0..6.375
        public ushort LockId;      // locked target actor id, 0xFFFF none

        public const ushort NoTarget = 0xFFFF;
    }

    public struct WeaponState
    {
        public ushort Id;
        public ushort Owner;       // owner actor id
        public byte Kind;
        public byte State;
        public NetVec3 Pos;
        public NetVec3 Dir;        // approx unit vector
    }

    public struct MistState
    {
        public ushort Id;
        public byte Team;
        public NetVec3 Center;
        public float Radius;       // m, 0..6553
        public float Life;         // s, 0..6553
    }

    public enum NetEventKind : byte
    {
        None = 0,
        FloatText = 1,
        Sfx = 2,
        Burst = 3,
        Bark = 4,
        Banner = 5
    }

    public struct NetEvent
    {
        public byte Kind;          // NetEventKind
        public ushort Actor;       // related actor id (0xFFFF none)
        public NetVec3 Pos;
        public short Arg;          // style / sfx id / color index (game-defined)
        public string Text;        // max 120 bytes UTF-8

        public const int MaxTextBytes = 120;
    }

    public enum ActionKind : byte
    {
        None = 0,
        Sword = 1,
        Wave = 2,
        Blink = 3,
        Mist = 4,
        Jade = 5,
        Qi = 6,
        Melee = 7,
        CtlStart = 8,
        CtlEnd = 9,
        CloudCast = 10,
        Blood = 11,
        /// <summary>门派神通, Arg 见 SectAct: 飘摇/幽冥刺按下/松开/羽灯/镇心印/狮子吼/金刚定。</summary>
        Sect = 12
    }

    /// <summary>ActionKind.Sect 的 Arg, 与客人动作字符串一一对应。</summary>
    public static class SectAct
    {
        public const short Piaoyao = 1;        // "piao"   -> Sim.KeyPiaoyao
        public const short YoumingPress = 2;   // "you+"   -> Sim.YoumingPress
        public const short YoumingRelease = 3; // "you-"   -> Sim.YoumingRelease
        public const short Yudeng = 4;         // "yudeng" -> Sim.KeyYudeng
        public const short Seal = 5;           // "seal"   -> Sim.KeySeal
        public const short Roar = 6;           // "roar"   -> Sim.KeyRoar
        public const short Vajra = 7;          // "vajra"  -> Sim.KeyVajra

        public const short Xuefu = 8;          // "xuefu"   -> Sim.KeyXuefu
        public const short Panshu = 9;         // "panshu"  -> Sim.KeyPanshu
        public const short Tiyun = 10;         // "tiyun"   -> Sim.KeyTiyun (上/下由输入帧的 Down 位决定)
        public const short Jiangang = 11;      // "jiangang"-> Sim.KeyJiangang
        public const short Nizhong = 12;       // "nizhong" -> Sim.KeyNizhong
        public const short XuefuUp = 13;       // "xfn+"    -> Sim.KeyXuefuCount(+1)
        public const short XuefuDown = 14;     // "xfn-"    -> Sim.KeyXuefuCount(-1)
        public const short WxDraw = 15;        // "wx_draw"  -> Sim.KeyWxDraw  (基础五行诀·摄取)
        public const short WxCast = 16;        // "wx_cast"  -> Sim.KeyWxCast  (放)
        public const short WxImbue = 17;       // "wx_imbue" -> Sim.KeyWxImbue (附)
        public const short WxCycle = 18;       // "wx_cycle" -> Sim.KeyWxCycle (切换体内五行)
        public const short FuluSummon = 19;    // "fulu_summon" -> Sim.KeyFuluSummon (符箓: 召将 / 立契)
        public const short FuluTal = 20;       // "fulu_tal"    -> Sim.KeyFuluTalisman (五雷符 / 勾魂符)

        private static readonly string[] Names = { null, "piao", "you+", "you-", "yudeng", "seal", "roar", "vajra", "xuefu", "panshu", "tiyun", "jiangang", "nizhong", "xfn+", "xfn-", "wx_draw", "wx_cast", "wx_imbue", "wx_cycle", "fulu_summon", "fulu_tal" };

        /// <summary>动作字符串 -> Arg; 不是门派动作返回 0。</summary>
        public static short FromString(string a)
        {
            for (int i = 1; i < Names.Length; i++) if (Names[i] == a) return (short)i;
            return 0;
        }

        public static string ToActString(short arg) { return arg > 0 && arg < Names.Length ? Names[arg] : null; }
    }

    /// <summary>One-shot action produced by the client; resent in every input frame until acked.</summary>
    public struct ActionEvt
    {
        public ushort Seq;         // 16-bit wrapping action sequence
        public byte Kind;          // ActionKind
        public short Arg;
    }

    public static class InputButtons
    {
        public const ushort Up = 1 << 0;
        public const ushort Down = 1 << 1;
        public const ushort Dash = 1 << 2;
        public const ushort Shield = 1 << 3;
        public const ushort Lmb = 1 << 4;
        public const ushort Rmb = 1 << 5;
        public const ushort Ctl = 1 << 6;
        public const ushort QiConv = 1 << 7;
    }

    public sealed class InputFrameMsg
    {
        public uint Seq;
        public uint ClientTimeMs;
        public float MoveX, MoveZ;         // -1..1
        public ushort Buttons;
        public float Yaw, Pitch;
        public ushort LockId = ActorState.NoTarget;
        public readonly List<ActionEvt> Actions = new List<ActionEvt>();

        public void Clear()
        {
            Seq = 0; ClientTimeMs = 0; MoveX = 0; MoveZ = 0; Buttons = 0; Yaw = 0; Pitch = 0;
            LockId = ActorState.NoTarget;
            Actions.Clear();
        }

        public void CopyFrom(InputFrameMsg o)
        {
            Seq = o.Seq; ClientTimeMs = o.ClientTimeMs; MoveX = o.MoveX; MoveZ = o.MoveZ;
            Buttons = o.Buttons; Yaw = o.Yaw; Pitch = o.Pitch; LockId = o.LockId;
            Actions.Clear();
            Actions.AddRange(o.Actions);
        }
    }

    public sealed class SnapshotMsg
    {
        public uint Seq;
        public uint ServerTimeMs;
        public uint AckInputSeq;           // last input frame seq the server received from the recipient
        public ushort AckActionSeq;        // last action seq applied for the recipient
        public byte Mode;
        public byte Wave;
        public float Timer;                // mode timer, seconds
        public readonly List<ActorState> Actors = new List<ActorState>();
        public readonly List<WeaponState> Weapons = new List<WeaponState>();
        public readonly List<MistState> Mists = new List<MistState>();
        public readonly List<NetEvent> Events = new List<NetEvent>();

        public void Clear()
        {
            Seq = 0; ServerTimeMs = 0; AckInputSeq = 0; AckActionSeq = 0; Mode = 0; Wave = 0; Timer = 0;
            Actors.Clear(); Weapons.Clear(); Mists.Clear(); Events.Clear();
        }

        public void CopyFrom(SnapshotMsg o)
        {
            Seq = o.Seq; ServerTimeMs = o.ServerTimeMs; AckInputSeq = o.AckInputSeq; AckActionSeq = o.AckActionSeq;
            Mode = o.Mode; Wave = o.Wave; Timer = o.Timer;
            Actors.Clear(); Actors.AddRange(o.Actors);
            Weapons.Clear(); Weapons.AddRange(o.Weapons);
            Mists.Clear(); Mists.AddRange(o.Mists);
            Events.Clear(); Events.AddRange(o.Events);
        }

        public int FindActor(ushort id)
        {
            for (int i = 0; i < Actors.Count; i++) if (Actors[i].Id == id) return i;
            return -1;
        }
    }
}
