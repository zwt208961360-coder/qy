using System;
using System.Collections.Generic;

namespace Qingyun.Net.Wire
{
    /// <summary>Binary codec for room state, commands, chat and match results. All reliable-channel messages.</summary>
    public static class RoomCodec
    {
        /// <summary>4: RoomOptions 末尾追加 Sect0/Sect1(双方门派)。旧版本消息一律拒收; 握手协议号同步升到 2, 旧客户端在审批时即被拒。</summary>
        public const byte Version = 4;

        // ---------------------------------------------------------------- loadout / seat config
        private const int F_Guard = 1, F_Jade = 2, F_Qi = 4, F_Blink = 8, F_Wave = 16, F_Mist = 32, F_Pofog = 64, F_Palm = 128;

        public static void WriteLoadout(ByteWriter w, Loadout l)
        {
            w.WriteByte(l.Realm);
            w.WriteByte(l.Stage);
            w.WriteByte(l.Swords);
            w.WriteByte(l.Orbs);
            int f = 0;
            if (l.Guard) f |= F_Guard; if (l.Jade) f |= F_Jade; if (l.Qi) f |= F_Qi; if (l.Blink) f |= F_Blink;
            if (l.Wave) f |= F_Wave; if (l.Mist) f |= F_Mist; if (l.Pofog) f |= F_Pofog; if (l.Palm) f |= F_Palm;
            w.WriteByte((byte)f);
            w.WriteByte((byte)(l.Blood ? 1 : 0));
            int n = l.Gongfa.Count; if (n > 8) n = 8;
            w.WriteByte((byte)n);
            for (int i = 0; i < n; i++) { w.WriteByte(l.Gongfa[i].Id); w.WriteByte(l.Gongfa[i].Lv); }
        }

        public static void ReadLoadout(ByteReader r, Loadout l)
        {
            l.Realm = r.ReadByte();
            l.Stage = r.ReadByte();
            l.Swords = r.ReadByte();
            l.Orbs = r.ReadByte();
            int f = r.ReadByte();
            l.Guard = (f & F_Guard) != 0; l.Jade = (f & F_Jade) != 0; l.Qi = (f & F_Qi) != 0; l.Blink = (f & F_Blink) != 0;
            l.Wave = (f & F_Wave) != 0; l.Mist = (f & F_Mist) != 0; l.Pofog = (f & F_Pofog) != 0; l.Palm = (f & F_Palm) != 0;
            l.Blood = (r.ReadByte() & 1) != 0;
            int n = r.ReadByte();
            if (n > 8) throw new FormatException("gongfa count");
            l.Gongfa.Clear();
            for (int i = 0; i < n; i++) { GongfaLv g; g.Id = r.ReadByte(); g.Lv = r.ReadByte(); l.Gongfa.Add(g); }
        }

        public static void WriteSeatConfig(ByteWriter w, SeatConfig c)
        {
            w.WriteByte(c.Preset);
            w.WriteByte(c.AiSkill);
            w.WriteBool(c.AiSense);
            w.WriteString(c.AiName, 40);
            WriteLoadout(w, c.Loadout);
        }

        public static void ReadSeatConfig(ByteReader r, SeatConfig c)
        {
            c.Preset = r.ReadByte();
            c.AiSkill = r.ReadByte();
            c.AiSense = r.ReadBool();
            c.AiName = r.ReadString();
            ReadLoadout(r, c.Loadout);
        }

        // ---------------------------------------------------------------- options
        public static void WriteOptions(ByteWriter w, RoomOptions o)
        {
            w.WriteString(o.Name, 40);
            w.WriteByte(o.Map);
            w.WriteBool(o.UniformRealm);
            w.WriteByte(o.UniRealm);
            w.WriteByte(o.UniStage);
            w.WriteBool(o.AiFill);
            w.WriteUInt16(o.RoundSeconds);
            w.WriteBool(o.RespawnOn);
            w.WriteByte(o.RespawnMax);
            w.WriteBool(o.FriendlyFire);
            w.WriteByte(o.SenseLimit);
            w.WriteByte(o.CountdownSeconds);
            w.WriteBool(o.FriendlySpawn);
            w.WriteByte(o.Sect0);
            w.WriteByte(o.Sect1);
        }

        public static void ReadOptions(ByteReader r, RoomOptions o)
        {
            o.Name = r.ReadString();
            o.Map = r.ReadByte();
            o.UniformRealm = r.ReadBool();
            o.UniRealm = r.ReadByte();
            o.UniStage = r.ReadByte();
            o.AiFill = r.ReadBool();
            o.RoundSeconds = r.ReadUInt16();
            o.RespawnOn = r.ReadBool();
            o.RespawnMax = r.ReadByte();
            o.FriendlyFire = r.ReadBool();
            o.SenseLimit = r.ReadByte();
            o.CountdownSeconds = r.ReadByte();
            o.FriendlySpawn = r.ReadBool();
            o.Sect0 = r.ReadByte();
            o.Sect1 = r.ReadByte();
            if (!Catalog.SectValid(o.Sect0) || !Catalog.SectValid(o.Sect1)) throw new FormatException("sect");
        }

        // ---------------------------------------------------------------- state
        public static byte[] EncodeState(RoomState s)
        {
            ByteWriter w = new ByteWriter(512);
            w.WriteByte(Version);
            w.WriteUInt16(s.Version);
            w.WriteByte((byte)s.Phase);
            w.WriteByte(s.Countdown);
            w.WriteUInt32(s.Seed);
            w.WriteUInt64(s.HostId);
            WriteOptions(w, s.Options);
            for (int i = 0; i < RoomState.SeatCount; i++)
            {
                SeatInfo e = s.Seats[i];
                w.WriteByte((byte)e.Kind);
                w.WriteBool(e.Locked);
                w.WriteBool(e.AutoFill);
                if (e.Kind == SeatKind.Empty) continue;
                w.WriteUInt64(e.ClientId);
                w.WriteString(e.Nick, 40);
                w.WriteBool(e.Ready);
                w.WriteUInt16(e.RttMs);
                w.WriteInt16(e.ActorId);
                WriteSeatConfig(w, e.Cfg);
            }
            return w.ToArray();
        }

        public static bool TryDecodeState(byte[] data, RoomState into)
        {
            if (data == null) return false;
            try
            {
                ByteReader r = new ByteReader(data);
                if (r.ReadByte() != Version) return false;
                into.Version = r.ReadUInt16();
                into.Phase = (ArenaPhase)r.ReadByte();
                into.Countdown = r.ReadByte();
                into.Seed = r.ReadUInt32();
                into.HostId = r.ReadUInt64();
                ReadOptions(r, into.Options);
                for (int i = 0; i < RoomState.SeatCount; i++)
                {
                    SeatInfo e = into.Seats[i];
                    e.Clear();
                    byte k = r.ReadByte();
                    if (k > 2) return false;
                    e.Kind = (SeatKind)k;
                    e.Locked = r.ReadBool();
                    e.AutoFill = r.ReadBool();
                    if (e.Kind == SeatKind.Empty) continue;
                    e.ClientId = r.ReadUInt64();
                    e.Nick = r.ReadString();
                    e.Ready = r.ReadBool();
                    e.RttMs = r.ReadUInt16();
                    e.ActorId = r.ReadInt16();
                    ReadSeatConfig(r, e.Cfg);
                }
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        // ---------------------------------------------------------------- command
        public static byte[] EncodeCmd(RoomCmd c)
        {
            ByteWriter w = new ByteWriter(128);
            w.WriteByte(Version);
            w.WriteByte((byte)c.Kind);
            w.WriteByte(c.Seat);
            w.WriteByte(c.Arg);
            w.WriteBool(c.HasCfg);
            if (c.HasCfg) WriteSeatConfig(w, c.Cfg);
            w.WriteBool(c.HasOptions);
            if (c.HasOptions) WriteOptions(w, c.Options);
            return w.ToArray();
        }

        public static bool TryDecodeCmd(byte[] data, RoomCmd into)
        {
            if (data == null) return false;
            try
            {
                ByteReader r = new ByteReader(data);
                if (r.ReadByte() != Version) return false;
                into.Kind = (RoomCmdKind)r.ReadByte();
                into.Seat = r.ReadByte();
                into.Arg = r.ReadByte();
                into.HasCfg = r.ReadBool();
                if (into.HasCfg) ReadSeatConfig(r, into.Cfg);
                into.HasOptions = r.ReadBool();
                if (into.HasOptions) ReadOptions(r, into.Options);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        // ---------------------------------------------------------------- chat
        public static byte[] EncodeChat(ChatMsg m)
        {
            ByteWriter w = new ByteWriter(128);
            w.WriteByte(Version);
            w.WriteUInt64(m.SenderId);
            w.WriteByte(m.Team);
            w.WriteBool(m.System);
            w.WriteString(m.Nick, 40);
            w.WriteLongString(m.Text, ChatMsg.MaxChars * 4);
            return w.ToArray();
        }

        public static bool TryDecodeChat(byte[] data, ChatMsg into)
        {
            if (data == null) return false;
            try
            {
                ByteReader r = new ByteReader(data);
                if (r.ReadByte() != Version) return false;
                into.SenderId = r.ReadUInt64();
                into.Team = r.ReadByte();
                into.System = r.ReadBool();
                into.Nick = r.ReadString();
                into.Text = r.ReadLongString();
                if (into.Text.Length > ChatMsg.MaxChars) into.Text = into.Text.Substring(0, ChatMsg.MaxChars);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        // ---------------------------------------------------------------- results
        public static byte[] EncodeResult(MatchResultMsg m)
        {
            ByteWriter w = new ByteWriter(256);
            w.WriteByte(Version);
            w.WriteByte(m.Winner);
            w.WriteByte(m.Reason);
            w.WriteUInt16(Quant.QSmallTime(m.Duration));
            w.WriteUInt16(Quant.QVital(m.HpFracZheng * 100f));
            w.WriteUInt16(Quant.QVital(m.HpFracXie * 100f));
            int n = m.Rows.Count; if (n > RoomState.SeatCount) n = RoomState.SeatCount;
            w.WriteByte((byte)n);
            for (int i = 0; i < n; i++)
            {
                ResultRow e = m.Rows[i];
                w.WriteByte(e.Team);
                w.WriteByte(e.Seat);
                w.WriteBool(e.IsAi);
                w.WriteString(e.Nick, 40);
                w.WriteUInt16(e.Kills);
                w.WriteUInt16(e.Deaths);
                w.WriteUInt16(e.PerfectDefs);
                w.WriteUInt16(e.RttMs);
                float d = e.Damage < 0f ? 0f : (e.Damage > 4e9f ? 4e9f : e.Damage);
                w.WriteUInt32((uint)d);
                w.WriteUInt16(Quant.QVital(e.HpFrac * 100f));
            }
            return w.ToArray();
        }

        public static bool TryDecodeResult(byte[] data, MatchResultMsg into)
        {
            into.Rows.Clear();
            if (data == null) return false;
            try
            {
                ByteReader r = new ByteReader(data);
                if (r.ReadByte() != Version) return false;
                into.Winner = r.ReadByte();
                into.Reason = r.ReadByte();
                into.Duration = Quant.DSmallTime(r.ReadUInt16());
                into.HpFracZheng = Quant.DVital(r.ReadUInt16()) / 100f;
                into.HpFracXie = Quant.DVital(r.ReadUInt16()) / 100f;
                int n = r.ReadByte();
                if (n > RoomState.SeatCount) return false;
                for (int i = 0; i < n; i++)
                {
                    ResultRow e;
                    e.Team = r.ReadByte();
                    e.Seat = r.ReadByte();
                    e.IsAi = r.ReadBool();
                    e.Nick = r.ReadString();
                    e.Kills = r.ReadUInt16();
                    e.Deaths = r.ReadUInt16();
                    e.PerfectDefs = r.ReadUInt16();
                    e.RttMs = r.ReadUInt16();
                    e.Damage = r.ReadUInt32();
                    e.HpFrac = Quant.DVital(r.ReadUInt16()) / 100f;
                    into.Rows.Add(e);
                }
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}
