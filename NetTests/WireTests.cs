using System;
using System.Collections.Generic;
using Qingyun.Net.Wire;
using Xunit;

namespace Qingyun.Net.Tests
{
    internal static class Fx
    {
        public static void Near(float expected, float actual, float tol)
        {
            Assert.True(Math.Abs(expected - actual) <= tol, "expected " + expected + " but was " + actual + " (tol " + tol + ")");
        }

        public static ActorState Actor(Random rng, ushort id)
        {
            ActorState a = new ActorState();
            a.Id = id;
            a.Team = (byte)(id % 2);
            a.Kind = (byte)(id % 7);
            a.Flags = (ushort)(ActorFlags.Fly | ActorFlags.ShieldUp | ActorFlags.Dashing);
            a.Flags = ActorFlags.SetDefKind(a.Flags, 2);
            a.Pos = new NetVec3((float)(rng.NextDouble() * 600 - 300), (float)(rng.NextDouble() * 300), (float)(rng.NextDouble() * 600 - 300));
            a.Vel = new NetVec3((float)(rng.NextDouble() * 60 - 30), (float)(rng.NextDouble() * 20 - 10), (float)(rng.NextDouble() * 60 - 30));
            a.Yaw = (float)(rng.NextDouble() * 20 - 10);
            a.Pitch = (float)(rng.NextDouble() * 3 - 1.5);
            a.Hp = (float)(rng.NextDouble() * 2500);
            a.Ling = (float)(rng.NextDouble() * 800);
            a.Qi = (float)(rng.NextDouble() * 800);
            a.TBind = (float)(rng.NextDouble() * 6);
            a.TStagger = (float)(rng.NextDouble() * 6);
            a.TRecall = (float)(rng.NextDouble() * 6);
            a.TManaLock = 1.5f;
            a.LockId = id == 1 ? (ushort)3 : ActorState.NoTarget;
            return a;
        }

        public static SnapshotMsg Snapshot(Random rng, int actors, int weapons, int mists, int events)
        {
            SnapshotMsg m = new SnapshotMsg();
            m.Seq = 123456; m.ServerTimeMs = 987654321; m.AckInputSeq = 4242; m.AckActionSeq = 65534;
            m.Mode = 1; m.Wave = 3; m.Timer = 95.3f;
            for (int i = 0; i < actors; i++) m.Actors.Add(Actor(rng, (ushort)(i + 1)));
            for (int i = 0; i < weapons; i++)
            {
                WeaponState w = new WeaponState();
                w.Id = (ushort)(100 + i); w.Owner = (ushort)(1 + i % actors); w.Kind = (byte)(i % 5); w.State = (byte)(i % 4);
                w.Pos = new NetVec3((float)(rng.NextDouble() * 600 - 300), (float)(rng.NextDouble() * 200), (float)(rng.NextDouble() * 600 - 300));
                w.Dir = new NetVec3((float)(rng.NextDouble() * 2 - 1), (float)(rng.NextDouble() * 2 - 1), (float)(rng.NextDouble() * 2 - 1)).Normalized();
                m.Weapons.Add(w);
            }
            for (int i = 0; i < mists; i++)
            {
                MistState s = new MistState();
                s.Id = (ushort)(500 + i); s.Team = (byte)(i % 2);
                s.Center = new NetVec3(i * 30f - 40f, 120f, 10f * i);
                s.Radius = 25.5f; s.Life = 12.3f;
                m.Mists.Add(s);
            }
            for (int i = 0; i < events; i++)
            {
                NetEvent e;
                e.Kind = (byte)NetEventKind.FloatText; e.Actor = (ushort)(i + 1); e.Pos = new NetVec3(1.5f * i, 2f, -3f);
                e.Arg = (short)(i - 2); e.Text = i % 2 == 0 ? "-38 破盾" : "林霜: 师兄小心!";
                m.Events.Add(e);
            }
            return m;
        }
    }

    public class QuantTests
    {
        [Fact]
        public void PositionErrorWithinHalfDecimetre()
        {
            Random rng = new Random(1);
            for (int i = 0; i < 20000; i++)
            {
                float v = (float)(rng.NextDouble() * 6000 - 3000);
                float d = Quant.DPos(Quant.QPos(v));
                Assert.True(Math.Abs(d - v) <= 0.052f, "pos " + v + " -> " + d);
            }
        }

        [Fact]
        public void PositionClampsAndHandlesNaN()
        {
            Fx.Near(Quant.PosMax, Quant.DPos(Quant.QPos(1e9f)), 0.002f);
            Assert.Equal(0f, Quant.DPos(Quant.QPos(float.NaN)));
            Assert.True(Quant.DPos(Quant.QPos(-1e9f)) <= -3276.7f);
        }

        [Fact]
        public void VelocityVitalTimerErrors()
        {
            Random rng = new Random(2);
            for (int i = 0; i < 20000; i++)
            {
                float v = (float)(rng.NextDouble() * 600 - 300);
                Assert.True(Math.Abs(Quant.DVel(Quant.QVel(v)) - v) <= 0.0051f);
                float h = (float)(rng.NextDouble() * 6000);
                Assert.True(Math.Abs(Quant.DVital(Quant.QVital(h)) - h) <= 0.052f);
                float t = (float)(rng.NextDouble() * 6.3);
                Assert.True(Math.Abs(Quant.DTimer(Quant.QTimer(t)) - t) <= 0.0126f);
            }
            Assert.Equal(0f, Quant.DTimer(Quant.QTimer(-5f)));
            Fx.Near(Quant.TimerMax, Quant.DTimer(Quant.QTimer(99f)), 0.002f);
            Assert.Equal(0f, Quant.DVital(Quant.QVital(-3f)));
        }

        [Fact]
        public void YawWrapsAndIsAccurate()
        {
            Random rng = new Random(3);
            for (int i = 0; i < 20000; i++)
            {
                float y = (float)(rng.NextDouble() * 40 - 20);
                float d = Quant.DYaw(Quant.QYaw(y));
                float diff = Math.Abs(NetMath.WrapPi(d - y));
                Assert.True(diff <= 1e-4f, "yaw " + y + " diff " + diff);
                Assert.InRange(d, 0f, NetMath.TwoPi);
            }
        }

        [Fact]
        public void PitchAndUnitErrors()
        {
            Random rng = new Random(4);
            for (int i = 0; i < 20000; i++)
            {
                float p = (float)(rng.NextDouble() * 3.0 - 1.5);
                Assert.True(Math.Abs(Quant.DPitch(Quant.QPitch(p)) - p) <= 1e-4f);
                float u = (float)(rng.NextDouble() * 2 - 1);
                Assert.True(Math.Abs(Quant.DUnit(Quant.QUnit(u)) - u) <= 0.0040f);
            }
            Assert.Equal(1f, Quant.DUnit(Quant.QUnit(5f)));
            Assert.Equal(-1f, Quant.DUnit(Quant.QUnit(-5f)));
        }

        [Fact]
        public void SequenceCompareWraps()
        {
            Assert.True(NetMath.SeqNewer(1, 0));
            Assert.True(NetMath.SeqNewer(0, uint.MaxValue));
            Assert.False(NetMath.SeqNewer(uint.MaxValue, 0));
            Assert.False(NetMath.SeqNewer(5, 5));
            Assert.True(NetMath.SeqNewer16(0, 65535));
            Assert.False(NetMath.SeqNewer16(65535, 0));
        }

        [Fact]
        public void LerpAngleTakesShortestPath()
        {
            float r = NetMath.LerpAngle(0.1f, NetMath.TwoPi - 0.1f, 0.5f);
            Assert.True(Math.Abs(NetMath.WrapPi(r)) < 1e-4f);
        }
    }

    public class CodecTests
    {
        [Fact]
        public void ByteWriterReaderRoundTripAndTruncatedString()
        {
            ByteWriter w = new ByteWriter(4);
            w.WriteByte(7); w.WriteSByte(-5); w.WriteUInt16(65000); w.WriteInt16(-30000);
            w.WriteUInt32(4000000000u); w.WriteInt32(-2000000000); w.WriteUInt64(0x1122334455667788UL);
            w.WriteString("青云试剑"); w.WriteString(null); w.WriteString(new string('云', 200), 20);
            ByteReader r = new ByteReader(w.ToArray());
            Assert.Equal(7, r.ReadByte()); Assert.Equal(-5, r.ReadSByte());
            Assert.Equal(65000, r.ReadUInt16()); Assert.Equal(-30000, r.ReadInt16());
            Assert.Equal(4000000000u, r.ReadUInt32()); Assert.Equal(-2000000000, r.ReadInt32());
            Assert.Equal(0x1122334455667788UL, r.ReadUInt64());
            Assert.Equal("青云试剑", r.ReadString());
            Assert.Equal("", r.ReadString());
            string cut = r.ReadString();
            Assert.Equal(new string('云', 6), cut);      // 20 bytes -> 6 whole 3-byte chars
            Assert.Equal(0, r.Remaining);
            Assert.Throws<FormatException>(() => r.ReadByte());
        }

        [Fact]
        public void InputFrameRoundTrip()
        {
            InputFrameMsg m = new InputFrameMsg();
            m.Seq = 4000000000u; m.ClientTimeMs = 123456; m.MoveX = 0.6f; m.MoveZ = -1f;
            m.Buttons = (ushort)(InputButtons.Dash | InputButtons.Shield | InputButtons.Lmb);
            m.Yaw = 7.5f; m.Pitch = -0.4f; m.LockId = 9;
            ActionEvt a; a.Seq = 65535; a.Kind = (byte)ActionKind.Blink; a.Arg = -3; m.Actions.Add(a);
            a.Seq = 0; a.Kind = (byte)ActionKind.Sword; a.Arg = 2; m.Actions.Add(a);

            byte[] bytes = WireCodec.EncodeInput(m);
            Assert.True(bytes.Length < 64);
            InputFrameMsg d = new InputFrameMsg();
            Assert.True(WireCodec.TryDecodeInput(bytes, d));
            Assert.Equal(m.Seq, d.Seq);
            Assert.Equal(m.ClientTimeMs, d.ClientTimeMs);
            Assert.True(Math.Abs(d.MoveX - 0.6f) <= 0.004f);
            Assert.Equal(-1f, d.MoveZ);
            Assert.Equal(m.Buttons, d.Buttons);
            Assert.True(Math.Abs(NetMath.WrapPi(d.Yaw - 7.5f)) < 1e-4f);
            Assert.True(Math.Abs(d.Pitch + 0.4f) < 1e-4f);
            Assert.Equal((ushort)9, d.LockId);
            Assert.Equal(2, d.Actions.Count);
            Assert.Equal((ushort)65535, d.Actions[0].Seq);
            Assert.Equal((short)-3, d.Actions[0].Arg);
            Assert.Equal((byte)ActionKind.Sword, d.Actions[1].Kind);
        }

        [Fact]
        public void SnapshotRoundTripWithinQuantizationBounds()
        {
            Random rng = new Random(11);
            SnapshotMsg m = Fx.Snapshot(rng, 6, 40, 3, 4);
            byte[] bytes = WireCodec.EncodeSnapshot(m);
            SnapshotMsg d = new SnapshotMsg();
            Assert.True(WireCodec.TryDecodeSnapshot(bytes, d));

            Assert.Equal(m.Seq, d.Seq); Assert.Equal(m.ServerTimeMs, d.ServerTimeMs);
            Assert.Equal(m.AckInputSeq, d.AckInputSeq); Assert.Equal(m.AckActionSeq, d.AckActionSeq);
            Assert.Equal(m.Mode, d.Mode); Assert.Equal(m.Wave, d.Wave);
            Assert.True(Math.Abs(d.Timer - m.Timer) <= 0.052f);
            Assert.Equal(6, d.Actors.Count); Assert.Equal(40, d.Weapons.Count);
            Assert.Equal(3, d.Mists.Count); Assert.Equal(4, d.Events.Count);

            for (int i = 0; i < 6; i++)
            {
                ActorState a = m.Actors[i], b = d.Actors[i];
                Assert.Equal(a.Id, b.Id); Assert.Equal(a.Team, b.Team); Assert.Equal(a.Kind, b.Kind);
                Assert.Equal(a.Flags, b.Flags);
                Assert.Equal(2, ActorFlags.GetDefKind(b.Flags));
                Assert.True(Math.Abs(a.Pos.X - b.Pos.X) <= 0.052f && Math.Abs(a.Pos.Y - b.Pos.Y) <= 0.052f && Math.Abs(a.Pos.Z - b.Pos.Z) <= 0.052f);
                Assert.True(Math.Abs(a.Vel.X - b.Vel.X) <= 0.0051f && Math.Abs(a.Vel.Z - b.Vel.Z) <= 0.0051f);
                Assert.True(Math.Abs(NetMath.WrapPi(a.Yaw - b.Yaw)) < 1e-4f);
                Assert.True(Math.Abs(a.Pitch - b.Pitch) < 1e-4f);
                Assert.True(Math.Abs(a.Hp - b.Hp) <= 0.052f && Math.Abs(a.Ling - b.Ling) <= 0.052f && Math.Abs(a.Qi - b.Qi) <= 0.052f);
                Assert.True(Math.Abs(a.TBind - b.TBind) <= 0.0126f && Math.Abs(a.TManaLock - b.TManaLock) <= 0.0126f);
                Assert.Equal(a.LockId, b.LockId);
            }
            for (int i = 0; i < 40; i++)
            {
                WeaponState a = m.Weapons[i], b = d.Weapons[i];
                Assert.Equal(a.Id, b.Id); Assert.Equal(a.Owner, b.Owner); Assert.Equal(a.Kind, b.Kind); Assert.Equal(a.State, b.State);
                Assert.True(Math.Abs(a.Pos.X - b.Pos.X) <= 0.052f && Math.Abs(a.Pos.Z - b.Pos.Z) <= 0.052f);
                Assert.True(Math.Abs(a.Dir.X - b.Dir.X) <= 0.0040f && Math.Abs(a.Dir.Y - b.Dir.Y) <= 0.0040f && Math.Abs(a.Dir.Z - b.Dir.Z) <= 0.0040f);
            }
            for (int i = 0; i < 3; i++)
            {
                Assert.Equal(m.Mists[i].Id, d.Mists[i].Id);
                Assert.True(Math.Abs(m.Mists[i].Radius - d.Mists[i].Radius) <= 0.052f);
                Assert.True(Math.Abs(m.Mists[i].Life - d.Mists[i].Life) <= 0.052f);
            }
            Assert.Equal("-38 破盾", d.Events[0].Text);
            Assert.Equal("林霜: 师兄小心!", d.Events[1].Text);
            Assert.Equal((short)-2, d.Events[0].Arg);
        }

        [Fact]
        public void EncodingIsIdempotentAfterFirstQuantization()
        {
            SnapshotMsg m = Fx.Snapshot(new Random(5), 6, 40, 3, 2);
            byte[] b1 = WireCodec.EncodeSnapshot(m);
            SnapshotMsg d1 = new SnapshotMsg();
            Assert.True(WireCodec.TryDecodeSnapshot(b1, d1));
            byte[] b2 = WireCodec.EncodeSnapshot(d1);
            Assert.Equal(b1, b2);
        }

        [Fact]
        public void SnapshotSizeBudgetUnder3KB()
        {
            SnapshotMsg m = Fx.Snapshot(new Random(7), 6, 40, 3, 8);
            byte[] bytes = WireCodec.EncodeSnapshot(m);
            Assert.True(bytes.Length < 3072, "snapshot bytes = " + bytes.Length);
            // without events it should also fit one unreliable datagram (NetSession.SnapshotUnreliableMaxBytes = 1100)
            m.Events.Clear();
            Assert.True(WireCodec.EncodeSnapshot(m).Length < 1100, "no-event snapshot bytes = " + WireCodec.EncodeSnapshot(m).Length);
        }

        [Fact]
        public void TruncatedOrCorruptDataNeverThrows()
        {
            SnapshotMsg m = Fx.Snapshot(new Random(9), 6, 40, 3, 3);
            byte[] bytes = WireCodec.EncodeSnapshot(m);
            SnapshotMsg d = new SnapshotMsg();
            for (int len = 0; len < bytes.Length; len++)
            {
                byte[] cut = new byte[len];
                Array.Copy(bytes, cut, len);
                Assert.False(WireCodec.TryDecodeSnapshot(cut, d), "len " + len);
            }
            byte[] bad = (byte[])bytes.Clone();
            bad[0] = 99;     // wrong version
            Assert.False(WireCodec.TryDecodeSnapshot(bad, d));

            Random rng = new Random(10);
            for (int i = 0; i < 2000; i++)
            {
                byte[] junk = new byte[rng.Next(0, 200)];
                rng.NextBytes(junk);
                WireCodec.TryDecodeSnapshot(junk, d);
                WireCodec.TryDecodeInput(junk, new InputFrameMsg());
                WireCodec.TryDecodeEvents(junk, new List<NetEvent>());
                ControlCodec.TryDecodeRoster(junk, new RosterMsg());
            }
            Assert.False(WireCodec.TryDecodeInput(null, new InputFrameMsg()));
        }

        [Fact]
        public void EventsRoundTripAndLongTextIsTruncated()
        {
            List<NetEvent> l = new List<NetEvent>();
            NetEvent e;
            e.Kind = (byte)NetEventKind.Banner; e.Actor = 0xFFFF; e.Pos = new NetVec3(); e.Arg = 5; e.Text = new string('雾', 100);
            l.Add(e);
            List<NetEvent> d = new List<NetEvent>();
            Assert.True(WireCodec.TryDecodeEvents(WireCodec.EncodeEvents(l), d));
            Assert.Single(d);
            Assert.Equal(new string('雾', 40), d[0].Text);    // 120 bytes / 3
            Assert.Equal((ushort)0xFFFF, d[0].Actor);
        }

        [Fact]
        public void EncoderCapsCounts()
        {
            SnapshotMsg m = new SnapshotMsg();
            for (int i = 0; i < 100; i++) m.Actors.Add(new ActorState());
            SnapshotMsg d = new SnapshotMsg();
            Assert.True(WireCodec.TryDecodeSnapshot(WireCodec.EncodeSnapshot(m), d));
            Assert.Equal(WireCodec.MaxActors, d.Actors.Count);
        }
    }

    public class ControlTests
    {
        [Fact]
        public void RosterRoundTrip()
        {
            RosterMsg m = new RosterMsg();
            m.Phase = RoomPhase.Playing; m.Mode = NetGameMode.Duel; m.Seed = 0xDEADBEEF; m.Text = "对局开始";
            RosterEntry e;
            e.ClientId = 0; e.Nick = "陆沉"; e.Ready = true; e.RttMs = 0; e.ActorId = 1; e.Slot = 0; m.Entries.Add(e);
            e.ClientId = 7; e.Nick = "林霜"; e.Ready = false; e.RttMs = 43; e.ActorId = -1; e.Slot = 1; m.Entries.Add(e);
            RosterMsg d = new RosterMsg();
            Assert.True(ControlCodec.TryDecodeRoster(ControlCodec.EncodeRoster(m), d));
            Assert.Equal(RoomPhase.Playing, d.Phase); Assert.Equal(NetGameMode.Duel, d.Mode);
            Assert.Equal(0xDEADBEEF, d.Seed); Assert.Equal("对局开始", d.Text);
            Assert.Equal(2, d.Entries.Count);
            Assert.Equal("林霜", d.Entries[1].Nick); Assert.Equal((ushort)43, d.Entries[1].RttMs);
            Assert.Equal((short)-1, d.Entries[1].ActorId); Assert.Equal(1, d.Find(7UL) );
        }

        [Fact]
        public void HandshakeAcceptsSameBuild()
        {
            byte[] p = Handshake.Encode("0.3.1", "林霜");
            HandshakePayload h; string reason;
            Assert.True(Handshake.Validate(p, "0.3.1", out h, out reason));
            Assert.Null(reason);
            Assert.Equal("林霜", h.Nick);
        }

        [Fact]
        public void HandshakeRejectsMismatchWithChineseReason()
        {
            byte[] p = Handshake.Encode("0.3.0", "客人");
            HandshakePayload h; string reason;
            Assert.False(Handshake.Validate(p, "0.3.1", out h, out reason));
            Assert.Contains("版本不一致", reason);
            Assert.Contains("0.3.1", reason);
            Assert.True(System.Text.Encoding.UTF8.GetByteCount(reason) < 200);
        }

        [Fact]
        public void HandshakeRejectsGarbage()
        {
            HandshakePayload h; string reason;
            Assert.False(Handshake.Validate(null, "x", out h, out reason));
            Assert.False(Handshake.Validate(new byte[] { 1, 2, 3, 4 }, "x", out h, out reason));
            Assert.False(string.IsNullOrEmpty(reason));
            Assert.False(Handshake.Validate(new byte[] { (byte)'Q', (byte)'Y', 1, 200 }, "x", out h, out reason));
        }

        [Fact]
        public void NicknameSanitizing()
        {
            Assert.Equal("无名", Handshake.SanitizeNick(null));
            Assert.Equal("无名", Handshake.SanitizeNick("  \n\t "));
            Assert.Equal("ab", Handshake.SanitizeNick("a\nb"));
            Assert.Equal(Handshake.MaxNickChars, Handshake.SanitizeNick(new string('x', 100)).Length);
            Assert.Equal("abc", Handshake.SanitizeNick("<a>bc"));
        }

        [Theory]
        [InlineData("192.168.1.10:7777", "192.168.1.10", 7777, true)]
        [InlineData("192.168.1.10", "192.168.1.10", 7777, true)]
        [InlineData("  10.0.0.2 : 9000 ", "10.0.0.2", 9000, true)]
        [InlineData("host.example.com:80", "host.example.com", 80, true)]
        [InlineData("1.2.3.4：8888", "1.2.3.4", 8888, true)]
        [InlineData("1.2.3.4:", "1.2.3.4", 7777, true)]
        [InlineData("", null, 0, false)]
        [InlineData("1.2.3.4:99999", null, 0, false)]
        [InlineData("1.2.3.4:abc", null, 0, false)]
        [InlineData(":7777", null, 0, false)]
        [InlineData("a b:1", null, 0, false)]
        public void EndpointParsing(string text, string host, int port, bool ok)
        {
            string h; ushort p;
            bool r = Endpoint.TryParse(text, out h, out p);
            Assert.Equal(ok, r);
            if (ok) { Assert.Equal(host, h); Assert.Equal(port, (int)p); }
        }
    }

    public class SnapshotBufferTests
    {
        private static SnapshotMsg Snap(uint seq, uint timeMs, float x, float yaw, float hp)
        {
            SnapshotMsg m = new SnapshotMsg();
            m.Seq = seq; m.ServerTimeMs = timeMs;
            ActorState a = new ActorState();
            a.Id = 1; a.Pos = new NetVec3(x, 0, 0); a.Vel = new NetVec3(10, 0, 0); a.Yaw = yaw; a.Hp = hp; a.Flags = ActorFlags.Fly; a.LockId = ActorState.NoTarget;
            m.Actors.Add(a);
            return m;
        }

        [Fact]
        public void InterpolatesBetweenSnapshotsWith100msDelay()
        {
            SnapshotBuffer b = new SnapshotBuffer();
            // server times 1000, 1050, 1100, 1150; local clock = server time (offset 0) -> render time = local - 100
            b.Push(Snap(1, 1000, 0f, 0f, 100f), 1000);
            b.Push(Snap(2, 1050, 5f, 0f, 90f), 1050);
            b.Push(Snap(3, 1100, 10f, 0f, 80f), 1100);
            b.Push(Snap(4, 1150, 15f, 0f, 70f), 1150);
            InterpFrame f = new InterpFrame();
            Assert.True(b.Sample(1150, f));       // render t = 1050
            Fx.Near(5f, f.Actors[0].Pos.X, 0.002f);
            Assert.False(f.Extrapolated);
            Assert.True(b.Sample(1175, f));       // render t = 1075 -> halfway between seq2 and seq3
            Fx.Near(7.5f, f.Actors[0].Pos.X, 0.002f);
            Fx.Near(85f, f.Actors[0].Hp, 0.002f);
        }

        [Fact]
        public void YawInterpolatesAcrossWrap()
        {
            SnapshotBuffer b = new SnapshotBuffer();
            b.Push(Snap(1, 1000, 0f, 0.1f, 1f), 1000);
            b.Push(Snap(2, 1100, 0f, NetMath.TwoPi - 0.1f, 1f), 1100);
            InterpFrame f = new InterpFrame();
            Assert.True(b.Sample(1150, f));       // render t = 1050 -> halfway
            float y = NetMath.WrapPi(f.Actors[0].Yaw);
            Assert.True(Math.Abs(y) < 1e-3f, "yaw " + y);
        }

        [Fact]
        public void ExtrapolatesWithCap()
        {
            SnapshotBuffer b = new SnapshotBuffer();
            b.Push(Snap(1, 1000, 0f, 0f, 1f), 1000);
            b.Push(Snap(2, 1050, 5f, 0f, 1f), 1050);
            InterpFrame f = new InterpFrame();
            Assert.True(b.Sample(1250, f));       // render t = 1150, 100 ms ahead of newest, vel 10 m/s -> +1 m
            Assert.True(f.Extrapolated);
            Fx.Near(6f, f.Actors[0].Pos.X, 0.002f);
            Assert.True(b.Sample(5000, f));       // far ahead -> capped at 250 ms -> +2.5 m
            Fx.Near(7.5f, f.Actors[0].Pos.X, 0.002f);
        }

        [Fact]
        public void DropsOldAndDuplicateSnapshots()
        {
            SnapshotBuffer b = new SnapshotBuffer();
            Assert.True(b.Push(Snap(5, 1000, 0f, 0f, 1f), 1000));
            Assert.False(b.Push(Snap(5, 1000, 0f, 0f, 1f), 1001));
            Assert.False(b.Push(Snap(4, 990, 0f, 0f, 1f), 1002));
            Assert.True(b.Push(Snap(6, 1050, 0f, 0f, 1f), 1050));
            Assert.Equal(2, b.Count);
        }

        [Fact]
        public void ClockOffsetConvergesAndSnapsOnJump()
        {
            SnapshotBuffer b = new SnapshotBuffer();
            // server clock is 5000 ms ahead of local clock
            for (uint i = 0; i < 40; i++) b.Push(Snap(i + 1, 6000 + i * 50, 0, 0, 1), 1000 + i * 50);
            Assert.Equal(5000.0, b.OffsetMs, 1);
            b.Push(Snap(100, 20000, 0, 0, 1), 3000);      // jump > 500 ms: snap
            Assert.Equal(17000.0, b.OffsetMs, 1);
        }

        [Fact]
        public void WeaponsInterpolateAndAppearDisappear()
        {
            SnapshotMsg a = Snap(1, 1000, 0, 0, 1), c = Snap(2, 1100, 0, 0, 1);
            WeaponState w = new WeaponState(); w.Id = 7; w.Kind = 2; w.Pos = new NetVec3(0, 0, 0); w.Dir = new NetVec3(1, 0, 0);
            a.Weapons.Add(w);
            w.Pos = new NetVec3(10, 0, 0); c.Weapons.Add(w);
            WeaponState n = new WeaponState(); n.Id = 8; n.Kind = 1; n.Pos = new NetVec3(3, 3, 3); n.Dir = new NetVec3(0, 1, 0);
            c.Weapons.Add(n);
            SnapshotBuffer b = new SnapshotBuffer();
            b.Push(a, 1000); b.Push(c, 1100);
            InterpFrame f = new InterpFrame();
            Assert.True(b.Sample(1150, f));       // render t = 1050
            Assert.Equal(2, f.Weapons.Count);
            Fx.Near(5f, f.Weapons[0].Pos.X, 0.002f);
            Assert.Equal(8, f.Weapons[1].Id);
        }
    }

    public class ReconcilerTests
    {
        [Fact]
        public void SmallErrorIsBledOutSmoothly()
        {
            PredictionReconciler r = new PredictionReconciler();
            // the client predicted x = seq (1 m per tick); the server says seq 5 was actually at x = 5.5
            for (uint s = 1; s <= 8; s++) r.Record(s, new NetVec3(s, 0, 0));
            NetVec3 snap;
            Assert.False(r.OnServerState(5, new NetVec3(5.5f, 0, 0), out snap));
            Fx.Near(0.5f, r.Remaining.X, 0.002f);
            float total = 0f;
            for (int i = 0; i < 60; i++) total += r.Step(1f / 60f).X;
            Assert.True(total > 0.45f && total <= 0.5f + 1e-4f, "total " + total);   // ~1 s >> 0.1 s smoothing
            Assert.True(r.Remaining.Length < 0.01f);
        }

        [Fact]
        public void LargeErrorSnaps()
        {
            PredictionReconciler r = new PredictionReconciler();
            for (uint s = 1; s <= 4; s++) r.Record(s, new NetVec3(s, 0, 0));
            NetVec3 snap;
            Assert.True(r.OnServerState(3, new NetVec3(53f, 0, 0), out snap));
            Fx.Near(50f, snap.X, 0.002f);
            Assert.Equal(0f, r.Remaining.Length);
        }

        [Fact]
        public void ZeroErrorProducesNoNudge()
        {
            PredictionReconciler r = new PredictionReconciler();
            for (uint s = 1; s <= 4; s++) r.Record(s, new NetVec3(s, 2, 3));
            NetVec3 snap;
            Assert.False(r.OnServerState(4, new NetVec3(4, 2, 3), out snap));
            Assert.Equal(0f, r.Step(0.016f).Length);
        }

        [Fact]
        public void IgnoresAckOlderThanHistoryAndHandlesWrap()
        {
            PredictionReconciler r = new PredictionReconciler(8);
            NetVec3 snap;
            Assert.False(r.OnServerState(3, new NetVec3(), out snap));      // empty history
            uint start = uint.MaxValue - 2;
            for (uint i = 0; i < 6; i++) r.Record(unchecked(start + i), new NetVec3(i, 0, 0));
            Assert.False(r.OnServerState(unchecked(start + 4), new NetVec3(4.2f, 0, 0), out snap));   // seq wraps past 0
            Fx.Near(0.2f, r.Remaining.X, 0.002f);
        }

        [Fact]
        public void ConvergedNudgesKeepFutureAcksConsistent()
        {
            // after applying the nudge to the local actor, the next ack with the same server truth yields ~0 error
            PredictionReconciler r = new PredictionReconciler();
            float local = 0f;
            for (uint s = 1; s <= 10; s++) { local += 1f; r.Record(s, new NetVec3(local, 0, 0)); }
            NetVec3 snap;
            r.OnServerState(5, new NetVec3(5.4f, 0, 0), out snap);
            for (int i = 0; i < 120; i++) local += r.Step(1f / 60f).X;
            // server truth for seq 10 is 10.4 (offset persists); client is now at ~10.4
            Fx.Near(10.4f, local, 0.002f);
            r.OnServerState(10, new NetVec3(10.4f, 0, 0), out snap);
            Assert.True(Math.Abs(r.Remaining.X) < 0.02f, "remaining " + r.Remaining.X);
        }
    }
}
