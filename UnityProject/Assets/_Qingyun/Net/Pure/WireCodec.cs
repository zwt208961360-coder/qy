using System;
using System.Collections.Generic;

namespace Qingyun.Net.Wire
{
    /// <summary>
    /// Pure binary (de)serialization of input frames, snapshots and event lists.
    /// Plain byte arrays only (no UnityEngine / Netcode), so it is unit-tested with dotnet.
    /// All multi-byte values are little-endian. Every message starts with a 1-byte wire version.
    /// </summary>
    public static class WireCodec
    {
        public const byte Version = 1;
        public const int MaxActors = 64;
        public const int MaxWeapons = 512;
        public const int MaxMists = 32;
        public const int MaxEvents = 64;
        public const int MaxActions = 16;

        // ------------------------------------------------------------------ helpers
        private static void WritePos(ByteWriter w, NetVec3 v)
        {
            w.WriteInt16(Quant.QPos(v.X));
            w.WriteInt16(Quant.QPos(v.Y));
            w.WriteInt16(Quant.QPos(v.Z));
        }

        private static NetVec3 ReadPos(ByteReader r)
        {
            float x = Quant.DPos(r.ReadInt16());
            float y = Quant.DPos(r.ReadInt16());
            float z = Quant.DPos(r.ReadInt16());
            return new NetVec3(x, y, z);
        }

        private static void WriteVel(ByteWriter w, NetVec3 v)
        {
            w.WriteInt16(Quant.QVel(v.X));
            w.WriteInt16(Quant.QVel(v.Y));
            w.WriteInt16(Quant.QVel(v.Z));
        }

        private static NetVec3 ReadVel(ByteReader r)
        {
            float x = Quant.DVel(r.ReadInt16());
            float y = Quant.DVel(r.ReadInt16());
            float z = Quant.DVel(r.ReadInt16());
            return new NetVec3(x, y, z);
        }

        private static void WriteDir(ByteWriter w, NetVec3 v)
        {
            w.WriteSByte(Quant.QUnit(v.X));
            w.WriteSByte(Quant.QUnit(v.Y));
            w.WriteSByte(Quant.QUnit(v.Z));
        }

        private static NetVec3 ReadDir(ByteReader r)
        {
            float x = Quant.DUnit(r.ReadSByte());
            float y = Quant.DUnit(r.ReadSByte());
            float z = Quant.DUnit(r.ReadSByte());
            return new NetVec3(x, y, z);
        }

        // ------------------------------------------------------------------ input frame (client -> server)
        public static void EncodeInput(InputFrameMsg m, ByteWriter w)
        {
            w.WriteByte(Version);
            w.WriteUInt32(m.Seq);
            w.WriteUInt32(m.ClientTimeMs);
            w.WriteSByte(Quant.QUnit(m.MoveX));
            w.WriteSByte(Quant.QUnit(m.MoveZ));
            w.WriteUInt16(m.Buttons);
            w.WriteUInt16(Quant.QYaw(m.Yaw));
            w.WriteInt16(Quant.QPitch(m.Pitch));
            w.WriteUInt16(m.LockId);
            int n = m.Actions.Count;
            if (n > MaxActions) n = MaxActions;
            w.WriteByte((byte)n);
            for (int i = 0; i < n; i++)
            {
                ActionEvt a = m.Actions[i];
                w.WriteUInt16(a.Seq);
                w.WriteByte(a.Kind);
                w.WriteInt16(a.Arg);
            }
        }

        public static byte[] EncodeInput(InputFrameMsg m)
        {
            ByteWriter w = new ByteWriter(64);
            EncodeInput(m, w);
            return w.ToArray();
        }

        public static bool TryDecodeInput(byte[] data, int offset, int count, InputFrameMsg into)
        {
            into.Clear();
            try
            {
                ByteReader r = new ByteReader(data, offset, count);
                if (r.ReadByte() != Version) return false;
                into.Seq = r.ReadUInt32();
                into.ClientTimeMs = r.ReadUInt32();
                into.MoveX = Quant.DUnit(r.ReadSByte());
                into.MoveZ = Quant.DUnit(r.ReadSByte());
                into.Buttons = r.ReadUInt16();
                into.Yaw = Quant.DYaw(r.ReadUInt16());
                into.Pitch = Quant.DPitch(r.ReadInt16());
                into.LockId = r.ReadUInt16();
                int n = r.ReadByte();
                if (n > MaxActions) return false;
                for (int i = 0; i < n; i++)
                {
                    ActionEvt a;
                    a.Seq = r.ReadUInt16();
                    a.Kind = r.ReadByte();
                    a.Arg = r.ReadInt16();
                    into.Actions.Add(a);
                }
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        public static bool TryDecodeInput(byte[] data, InputFrameMsg into)
        {
            return data != null && TryDecodeInput(data, 0, data.Length, into);
        }

        // ------------------------------------------------------------------ events
        private static void WriteEvent(ByteWriter w, NetEvent e)
        {
            w.WriteByte(e.Kind);
            w.WriteUInt16(e.Actor);
            WritePos(w, e.Pos);
            w.WriteInt16(e.Arg);
            w.WriteString(e.Text, NetEvent.MaxTextBytes);
        }

        private static NetEvent ReadEvent(ByteReader r)
        {
            NetEvent e;
            e.Kind = r.ReadByte();
            e.Actor = r.ReadUInt16();
            e.Pos = ReadPos(r);
            e.Arg = r.ReadInt16();
            e.Text = r.ReadString();
            return e;
        }

        public static void EncodeEvents(List<NetEvent> events, ByteWriter w)
        {
            w.WriteByte(Version);
            int n = events.Count;
            if (n > MaxEvents) n = MaxEvents;
            w.WriteByte((byte)n);
            for (int i = 0; i < n; i++) WriteEvent(w, events[i]);
        }

        public static byte[] EncodeEvents(List<NetEvent> events)
        {
            ByteWriter w = new ByteWriter(128);
            EncodeEvents(events, w);
            return w.ToArray();
        }

        public static bool TryDecodeEvents(byte[] data, int offset, int count, List<NetEvent> into)
        {
            into.Clear();
            try
            {
                ByteReader r = new ByteReader(data, offset, count);
                if (r.ReadByte() != Version) return false;
                int n = r.ReadByte();
                if (n > MaxEvents) return false;
                for (int i = 0; i < n; i++) into.Add(ReadEvent(r));
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        public static bool TryDecodeEvents(byte[] data, List<NetEvent> into)
        {
            return data != null && TryDecodeEvents(data, 0, data.Length, into);
        }

        // ------------------------------------------------------------------ snapshot (server -> client)
        public static void EncodeSnapshot(SnapshotMsg m, ByteWriter w)
        {
            w.WriteByte(Version);
            w.WriteUInt32(m.Seq);
            w.WriteUInt32(m.ServerTimeMs);
            w.WriteUInt32(m.AckInputSeq);
            w.WriteUInt16(m.AckActionSeq);
            w.WriteByte(m.Mode);
            w.WriteByte(m.Wave);
            w.WriteUInt16(Quant.QSmallTime(m.Timer));

            int na = m.Actors.Count; if (na > MaxActors) na = MaxActors;
            int nw = m.Weapons.Count; if (nw > MaxWeapons) nw = MaxWeapons;
            int nm = m.Mists.Count; if (nm > MaxMists) nm = MaxMists;
            int ne = m.Events.Count; if (ne > MaxEvents) ne = MaxEvents;
            w.WriteByte((byte)na);
            w.WriteUInt16((ushort)nw);
            w.WriteByte((byte)nm);
            w.WriteByte((byte)ne);

            for (int i = 0; i < na; i++)
            {
                ActorState a = m.Actors[i];
                w.WriteUInt16(a.Id);
                w.WriteByte(a.Team);
                w.WriteByte(a.Kind);
                w.WriteUInt16(a.Flags);
                WritePos(w, a.Pos);
                WriteVel(w, a.Vel);
                w.WriteUInt16(Quant.QYaw(a.Yaw));
                w.WriteInt16(Quant.QPitch(a.Pitch));
                w.WriteUInt16(Quant.QVital(a.Hp));
                w.WriteUInt16(Quant.QVital(a.Ling));
                w.WriteUInt16(Quant.QVital(a.Qi));
                w.WriteByte(Quant.QTimer(a.TBind));
                w.WriteByte(Quant.QTimer(a.TStagger));
                w.WriteByte(Quant.QTimer(a.TRecall));
                w.WriteByte(Quant.QTimer(a.TManaLock));
                w.WriteUInt16(a.LockId);
            }

            for (int i = 0; i < nw; i++)
            {
                WeaponState s = m.Weapons[i];
                w.WriteUInt16(s.Id);
                w.WriteUInt16(s.Owner);
                w.WriteByte(s.Kind);
                w.WriteByte(s.State);
                WritePos(w, s.Pos);
                WriteDir(w, s.Dir);
            }

            for (int i = 0; i < nm; i++)
            {
                MistState s = m.Mists[i];
                w.WriteUInt16(s.Id);
                w.WriteByte(s.Team);
                WritePos(w, s.Center);
                w.WriteUInt16(Quant.QSmallTime(s.Radius));
                w.WriteUInt16(Quant.QSmallTime(s.Life));
            }

            for (int i = 0; i < ne; i++) WriteEvent(w, m.Events[i]);
        }

        public static byte[] EncodeSnapshot(SnapshotMsg m)
        {
            ByteWriter w = new ByteWriter(1024);
            EncodeSnapshot(m, w);
            return w.ToArray();
        }

        public static bool TryDecodeSnapshot(byte[] data, int offset, int count, SnapshotMsg into)
        {
            into.Clear();
            try
            {
                ByteReader r = new ByteReader(data, offset, count);
                if (r.ReadByte() != Version) return false;
                into.Seq = r.ReadUInt32();
                into.ServerTimeMs = r.ReadUInt32();
                into.AckInputSeq = r.ReadUInt32();
                into.AckActionSeq = r.ReadUInt16();
                into.Mode = r.ReadByte();
                into.Wave = r.ReadByte();
                into.Timer = Quant.DSmallTime(r.ReadUInt16());
                int na = r.ReadByte();
                int nw = r.ReadUInt16();
                int nm = r.ReadByte();
                int ne = r.ReadByte();
                if (na > MaxActors || nw > MaxWeapons || nm > MaxMists || ne > MaxEvents) return false;

                for (int i = 0; i < na; i++)
                {
                    ActorState a = new ActorState();
                    a.Id = r.ReadUInt16();
                    a.Team = r.ReadByte();
                    a.Kind = r.ReadByte();
                    a.Flags = r.ReadUInt16();
                    a.Pos = ReadPos(r);
                    a.Vel = ReadVel(r);
                    a.Yaw = Quant.DYaw(r.ReadUInt16());
                    a.Pitch = Quant.DPitch(r.ReadInt16());
                    a.Hp = Quant.DVital(r.ReadUInt16());
                    a.Ling = Quant.DVital(r.ReadUInt16());
                    a.Qi = Quant.DVital(r.ReadUInt16());
                    a.TBind = Quant.DTimer(r.ReadByte());
                    a.TStagger = Quant.DTimer(r.ReadByte());
                    a.TRecall = Quant.DTimer(r.ReadByte());
                    a.TManaLock = Quant.DTimer(r.ReadByte());
                    a.LockId = r.ReadUInt16();
                    into.Actors.Add(a);
                }

                for (int i = 0; i < nw; i++)
                {
                    WeaponState s = new WeaponState();
                    s.Id = r.ReadUInt16();
                    s.Owner = r.ReadUInt16();
                    s.Kind = r.ReadByte();
                    s.State = r.ReadByte();
                    s.Pos = ReadPos(r);
                    s.Dir = ReadDir(r);
                    into.Weapons.Add(s);
                }

                for (int i = 0; i < nm; i++)
                {
                    MistState s = new MistState();
                    s.Id = r.ReadUInt16();
                    s.Team = r.ReadByte();
                    s.Center = ReadPos(r);
                    s.Radius = Quant.DSmallTime(r.ReadUInt16());
                    s.Life = Quant.DSmallTime(r.ReadUInt16());
                    into.Mists.Add(s);
                }

                for (int i = 0; i < ne; i++) into.Events.Add(ReadEvent(r));
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        public static bool TryDecodeSnapshot(byte[] data, SnapshotMsg into)
        {
            return data != null && TryDecodeSnapshot(data, 0, data.Length, into);
        }
    }
}
