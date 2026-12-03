using System;
using System.Collections.Generic;
using System.Text;

namespace Qingyun.Net.Wire
{
    public enum NetGameMode : byte
    {
        Coop = 0,      // 合作·云海群战
        Duel = 1,      // 对战·演武场
        Arena3v3 = 2   // 云海正邪 3v3 (房间模式, 见 RoomModel)
    }

    public enum RoomPhase : byte
    {
        Lobby = 0,
        Playing = 1,
        Ended = 2
    }

    public struct RosterEntry
    {
        public ulong ClientId;
        public string Nick;
        public bool Ready;
        public ushort RttMs;
        public short ActorId;      // -1 until spawned
        public byte Slot;          // 0 = host
    }

    /// <summary>Lobby roster / start / end broadcast (host -> clients, reliable).</summary>
    public sealed class RosterMsg
    {
        public RoomPhase Phase;
        public NetGameMode Mode;
        public uint Seed;
        public string Text = "";          // end reason / banner
        public readonly List<RosterEntry> Entries = new List<RosterEntry>();

        public const int MaxEntries = 8;

        public int Find(ulong clientId)
        {
            for (int i = 0; i < Entries.Count; i++) if (Entries[i].ClientId == clientId) return i;
            return -1;
        }
    }

    /// <summary>Binary codec for control messages and the connection-approval handshake payload.</summary>
    public static class ControlCodec
    {
        public const byte Version = 1;

        public static byte[] EncodeRoster(RosterMsg m)
        {
            ByteWriter w = new ByteWriter(128);
            w.WriteByte(Version);
            w.WriteByte((byte)m.Phase);
            w.WriteByte((byte)m.Mode);
            w.WriteUInt32(m.Seed);
            w.WriteString(m.Text, 200);
            int n = m.Entries.Count; if (n > RosterMsg.MaxEntries) n = RosterMsg.MaxEntries;
            w.WriteByte((byte)n);
            for (int i = 0; i < n; i++)
            {
                RosterEntry e = m.Entries[i];
                w.WriteUInt64(e.ClientId);
                w.WriteString(e.Nick, 40);
                w.WriteBool(e.Ready);
                w.WriteUInt16(e.RttMs);
                w.WriteInt16(e.ActorId);
                w.WriteByte(e.Slot);
            }
            return w.ToArray();
        }

        public static bool TryDecodeRoster(byte[] data, RosterMsg into)
        {
            into.Entries.Clear();
            if (data == null) return false;
            try
            {
                ByteReader r = new ByteReader(data);
                if (r.ReadByte() != Version) return false;
                into.Phase = (RoomPhase)r.ReadByte();
                into.Mode = (NetGameMode)r.ReadByte();
                into.Seed = r.ReadUInt32();
                into.Text = r.ReadString();
                int n = r.ReadByte();
                if (n > RosterMsg.MaxEntries) return false;
                for (int i = 0; i < n; i++)
                {
                    RosterEntry e;
                    e.ClientId = r.ReadUInt64();
                    e.Nick = r.ReadString();
                    e.Ready = r.ReadBool();
                    e.RttMs = r.ReadUInt16();
                    e.ActorId = r.ReadInt16();
                    e.Slot = r.ReadByte();
                    into.Entries.Add(e);
                }
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }

    public sealed class HandshakePayload
    {
        public byte Protocol;
        public string Build = "";
        public string Nick = "";
    }

    /// <summary>Connection-approval payload: magic 'Q''Y', protocol, build id, nickname.</summary>
    public static class Handshake
    {
        /// <summary>2: 房间配置加入双方门派(RoomCodec.Version 4)、新动作 ActionKind.Sect。旧客户端(1)审批时被拒并提示更新。</summary>
        public const byte ProtocolVersion = 2;
        public const int MaxNickChars = 12;

        public static byte[] Encode(string build, string nick)
        {
            ByteWriter w = new ByteWriter(64);
            w.WriteByte((byte)'Q');
            w.WriteByte((byte)'Y');
            w.WriteByte(ProtocolVersion);
            w.WriteString(build, 60);
            w.WriteString(SanitizeNick(nick), 40);
            return w.ToArray();
        }

        public static bool TryDecode(byte[] data, HandshakePayload into)
        {
            if (data == null || data.Length < 3) return false;
            try
            {
                ByteReader r = new ByteReader(data);
                if (r.ReadByte() != (byte)'Q' || r.ReadByte() != (byte)'Y') return false;
                into.Protocol = r.ReadByte();
                into.Build = r.ReadString();
                into.Nick = r.ReadString();
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        /// <summary>
        /// Validate a client's approval payload on the host. Returns true when the client may join;
        /// otherwise reason holds a short Chinese message (kept short: it travels in the disconnect reason).
        /// </summary>
        public static bool Validate(byte[] payload, string hostBuild, out HandshakePayload hello, out string reason)
        {
            hello = new HandshakePayload();
            reason = null;
            if (!TryDecode(payload, hello))
            {
                reason = "握手数据无效(非青云试剑客户端)";
                return false;
            }
            if (hello.Protocol != ProtocolVersion)
            {
                reason = "联机协议版本不一致, 请更新到相同版本";
                return false;
            }
            if (!string.Equals(hello.Build, hostBuild, StringComparison.Ordinal))
            {
                reason = "版本不一致: 房主 " + Trunc(hostBuild, 16) + " / 你 " + Trunc(hello.Build, 16);
                return false;
            }
            hello.Nick = SanitizeNick(hello.Nick);
            return true;
        }

        private static string Trunc(string s, int n)
        {
            if (s == null) return "?";
            return s.Length <= n ? s : s.Substring(0, n);
        }

        /// <summary>Strip control characters, trim, cap to MaxNickChars; empty becomes "无名".</summary>
        public static string SanitizeNick(string nick)
        {
            if (nick == null) return "无名";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < nick.Length && sb.Length < MaxNickChars; i++)
            {
                char c = nick[i];
                if (char.IsControl(c) || c == '<' || c == '>') continue;
                sb.Append(c);
            }
            string s = sb.ToString().Trim();
            return s.Length == 0 ? "无名" : s;
        }
    }

    public static class Endpoint
    {
        public const ushort DefaultPort = 7777;

        /// <summary>
        /// Parse "host", "host:port", "1.2.3.4:7777" (also accepts the full-width colon). Port defaults to 7777.
        /// IPv6 literals are not supported (use IPv4 / hostnames).
        /// </summary>
        public static bool TryParse(string text, out string host, out ushort port)
        {
            host = null;
            port = DefaultPort;
            if (string.IsNullOrEmpty(text)) return false;
            string t = text.Trim().Replace('：', ':');
            if (t.Length == 0) return false;
            int idx = t.LastIndexOf(':');
            string h = t;
            if (idx >= 0)
            {
                h = t.Substring(0, idx).Trim();
                string p = t.Substring(idx + 1).Trim();
                int pv;
                if (p.Length == 0) pv = DefaultPort;
                else if (!int.TryParse(p, out pv)) return false;
                if (pv < 1 || pv > 65535) return false;
                port = (ushort)pv;
            }
            if (h.Length == 0 || h.IndexOf(' ') >= 0 || h.IndexOf(':') >= 0) return false;
            host = h;
            return true;
        }
    }
}
