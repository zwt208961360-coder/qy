using System;
using System.Text;

namespace Qingyun.Net.Wire
{
    /// <summary>Little-endian byte writer over a growable plain byte[] (no UnityEngine, unit-testable).</summary>
    public sealed class ByteWriter
    {
        private byte[] _buf;
        private int _len;

        public ByteWriter(int capacity)
        {
            _buf = new byte[capacity < 16 ? 16 : capacity];
        }

        public ByteWriter() : this(512) { }

        public int Length { get { return _len; } }
        public byte[] Buffer { get { return _buf; } }
        public void Reset() { _len = 0; }

        public byte[] ToArray()
        {
            byte[] r = new byte[_len];
            Array.Copy(_buf, 0, r, 0, _len);
            return r;
        }

        private void Ensure(int n)
        {
            int need = _len + n;
            if (need <= _buf.Length) return;
            int c = _buf.Length * 2;
            while (c < need) c *= 2;
            Array.Resize(ref _buf, c);
        }

        public void WriteByte(byte v) { Ensure(1); _buf[_len++] = v; }
        public void WriteSByte(sbyte v) { WriteByte(unchecked((byte)v)); }
        public void WriteBool(bool v) { WriteByte(v ? (byte)1 : (byte)0); }

        public void WriteUInt16(ushort v)
        {
            Ensure(2);
            _buf[_len++] = (byte)(v & 0xFF);
            _buf[_len++] = (byte)((v >> 8) & 0xFF);
        }

        public void WriteInt16(short v) { WriteUInt16(unchecked((ushort)v)); }

        public void WriteUInt32(uint v)
        {
            Ensure(4);
            _buf[_len++] = (byte)(v & 0xFF);
            _buf[_len++] = (byte)((v >> 8) & 0xFF);
            _buf[_len++] = (byte)((v >> 16) & 0xFF);
            _buf[_len++] = (byte)((v >> 24) & 0xFF);
        }

        public void WriteInt32(int v) { WriteUInt32(unchecked((uint)v)); }

        public void WriteUInt64(ulong v)
        {
            WriteUInt32((uint)(v & 0xFFFFFFFFUL));
            WriteUInt32((uint)(v >> 32));
        }

        /// <summary>UTF-8, 1-byte length prefix, truncated on a character boundary to maxBytes (&lt;=255).</summary>
        public void WriteString(string s, int maxBytes)
        {
            if (maxBytes > 255) maxBytes = 255;
            if (string.IsNullOrEmpty(s)) { WriteByte(0); return; }
            byte[] bytes = Encoding.UTF8.GetBytes(s);
            int n = bytes.Length;
            if (n > maxBytes)
            {
                n = maxBytes;
                while (n > 0 && (bytes[n] & 0xC0) == 0x80) n--;
            }
            WriteByte((byte)n);
            Ensure(n);
            Array.Copy(bytes, 0, _buf, _len, n);
            _len += n;
        }

        public void WriteString(string s) { WriteString(s, 255); }

        /// <summary>UTF-8 with 2-byte length prefix (chat text), truncated on a character boundary.</summary>
        public void WriteLongString(string s, int maxBytes)
        {
            if (maxBytes > 4000) maxBytes = 4000;
            if (string.IsNullOrEmpty(s)) { WriteUInt16(0); return; }
            byte[] bytes = Encoding.UTF8.GetBytes(s);
            int n = bytes.Length;
            if (n > maxBytes)
            {
                n = maxBytes;
                while (n > 0 && (bytes[n] & 0xC0) == 0x80) n--;
            }
            WriteUInt16((ushort)n);
            Ensure(n);
            Array.Copy(bytes, 0, _buf, _len, n);
            _len += n;
        }
    }

    /// <summary>Little-endian reader; throws FormatException on overrun (decoders catch and return false).</summary>
    public sealed class ByteReader
    {
        private byte[] _b;
        private int _pos;
        private int _end;

        public ByteReader(byte[] data, int offset, int count)
        {
            Reset(data, offset, count);
        }

        public ByteReader(byte[] data) : this(data, 0, data == null ? 0 : data.Length) { }

        public void Reset(byte[] data, int offset, int count)
        {
            if (data == null || offset < 0 || count < 0 || offset + count > data.Length)
                throw new FormatException("bad buffer");
            _b = data;
            _pos = offset;
            _end = offset + count;
        }

        public int Remaining { get { return _end - _pos; } }

        private void Need(int n)
        {
            if (n < 0 || _pos + n > _end) throw new FormatException("overrun");
        }

        public byte ReadByte() { Need(1); return _b[_pos++]; }
        public sbyte ReadSByte() { return unchecked((sbyte)ReadByte()); }
        public bool ReadBool() { return ReadByte() != 0; }

        public ushort ReadUInt16()
        {
            Need(2);
            ushort v = (ushort)(_b[_pos] | (_b[_pos + 1] << 8));
            _pos += 2;
            return v;
        }

        public short ReadInt16() { return unchecked((short)ReadUInt16()); }

        public uint ReadUInt32()
        {
            Need(4);
            uint v = (uint)_b[_pos] | ((uint)_b[_pos + 1] << 8) | ((uint)_b[_pos + 2] << 16) | ((uint)_b[_pos + 3] << 24);
            _pos += 4;
            return v;
        }

        public int ReadInt32() { return unchecked((int)ReadUInt32()); }

        public ulong ReadUInt64()
        {
            ulong lo = ReadUInt32();
            ulong hi = ReadUInt32();
            return lo | (hi << 32);
        }

        public string ReadLongString()
        {
            int n = ReadUInt16();
            if (n == 0) return string.Empty;
            if (n > 4000) throw new FormatException("string too long");
            Need(n);
            string s = Encoding.UTF8.GetString(_b, _pos, n);
            _pos += n;
            return s;
        }

        public string ReadString()
        {
            int n = ReadByte();
            if (n == 0) return string.Empty;
            Need(n);
            string s = Encoding.UTF8.GetString(_b, _pos, n);
            _pos += n;
            return s;
        }
    }
}
