using System;
using System.Collections.Generic;

namespace Qingyun.Net.Wire
{
    /// <summary>Output of SnapshotBuffer.Sample: the world state at (estimated server time - interpolation delay).</summary>
    public sealed class InterpFrame
    {
        public readonly List<ActorState> Actors = new List<ActorState>();
        public readonly List<WeaponState> Weapons = new List<WeaponState>();
        public readonly List<MistState> Mists = new List<MistState>();
        public byte Mode;
        public byte Wave;
        public float Timer;
        public double RenderServerTimeMs;
        public bool Extrapolated;
        public uint LatestSeq;

        public void Clear()
        {
            Actors.Clear(); Weapons.Clear(); Mists.Clear();
            Mode = 0; Wave = 0; Timer = 0; RenderServerTimeMs = 0; Extrapolated = false; LatestSeq = 0;
        }

        public int FindActor(ushort id)
        {
            for (int i = 0; i < Actors.Count; i++) if (Actors[i].Id == id) return i;
            return -1;
        }
    }

    /// <summary>
    /// Client-side snapshot ring with server clock estimation and ~100 ms interpolation.
    /// Pure code: caller supplies the local clock (ms) on every call.
    /// </summary>
    public sealed class SnapshotBuffer
    {
        public double InterpDelayMs = 100.0;
        public double MaxExtrapolateMs = 250.0;
        /// <summary>EMA factor for the server clock offset.</summary>
        public double OffsetSmoothing = 0.1;
        /// <summary>When a new offset sample differs by more than this, snap instead of smoothing.</summary>
        public double OffsetSnapMs = 500.0;

        private readonly SnapshotMsg[] _ring;
        private int _count;
        private int _head;               // index of the oldest element
        private double _offset;          // serverTime - localTime
        private bool _hasOffset;
        private uint _latestSeq;
        private bool _hasSeq;

        public SnapshotBuffer(int capacity)
        {
            if (capacity < 4) capacity = 4;
            _ring = new SnapshotMsg[capacity];
            for (int i = 0; i < capacity; i++) _ring[i] = new SnapshotMsg();
        }

        public SnapshotBuffer() : this(32) { }

        public int Count { get { return _count; } }
        public double OffsetMs { get { return _offset; } }
        public bool HasData { get { return _count > 0; } }

        public void Clear()
        {
            _count = 0; _head = 0; _hasOffset = false; _hasSeq = false; _latestSeq = 0; _offset = 0;
        }

        private SnapshotMsg At(int i) { return _ring[(_head + i) % _ring.Length]; }

        public SnapshotMsg Latest { get { return _count == 0 ? null : At(_count - 1); } }

        /// <summary>Store a copy of the snapshot. Returns false when it is stale/duplicate (older seq) and was dropped.</summary>
        public bool Push(SnapshotMsg m, double localNowMs)
        {
            if (_hasSeq && !NetMath.SeqNewer(m.Seq, _latestSeq)) return false;
            _hasSeq = true;
            _latestSeq = m.Seq;

            double sample = (double)m.ServerTimeMs - localNowMs;
            if (!_hasOffset || Math.Abs(sample - _offset) > OffsetSnapMs)
            {
                _offset = sample; _hasOffset = true;
            }
            else
            {
                _offset += (sample - _offset) * OffsetSmoothing;
            }

            SnapshotMsg slot;
            if (_count < _ring.Length)
            {
                slot = _ring[(_head + _count) % _ring.Length];
                _count++;
            }
            else
            {
                slot = _ring[_head];
                _head = (_head + 1) % _ring.Length;
            }
            slot.CopyFrom(m);
            return true;
        }

        /// <summary>Estimated current server time (ms) for a local clock value.</summary>
        public double EstimateServerTimeMs(double localNowMs) { return localNowMs + _offset; }

        /// <summary>Fill outFrame with the interpolated state. Returns false when there is no data yet.</summary>
        public bool Sample(double localNowMs, InterpFrame outFrame)
        {
            outFrame.Clear();
            if (_count == 0 || !_hasOffset) return false;
            double t = localNowMs + _offset - InterpDelayMs;
            outFrame.RenderServerTimeMs = t;
            SnapshotMsg newest = At(_count - 1);
            outFrame.LatestSeq = newest.Seq;

            if (_count == 1 || t >= newest.ServerTimeMs)
            {
                double ahead = t - newest.ServerTimeMs;
                if (ahead < 0) ahead = 0;
                if (ahead > MaxExtrapolateMs) ahead = MaxExtrapolateMs;
                CopyExtrapolated(newest, (float)(ahead / 1000.0), outFrame);
                outFrame.Extrapolated = ahead > 0;
                return true;
            }

            SnapshotMsg oldest = At(0);
            if (t <= oldest.ServerTimeMs)
            {
                CopyExtrapolated(oldest, 0f, outFrame);
                return true;
            }

            // find bracketing pair: a.time <= t < b.time
            for (int i = _count - 2; i >= 0; i--)
            {
                SnapshotMsg a = At(i);
                if (a.ServerTimeMs <= t)
                {
                    SnapshotMsg b = At(i + 1);
                    double span = (double)b.ServerTimeMs - (double)a.ServerTimeMs;
                    float alpha = span <= 0.0 ? 1f : (float)((t - a.ServerTimeMs) / span);
                    if (alpha < 0f) alpha = 0f;
                    if (alpha > 1f) alpha = 1f;
                    Interpolate(a, b, alpha, outFrame);
                    return true;
                }
            }
            CopyExtrapolated(oldest, 0f, outFrame);
            return true;
        }

        private static void CopyExtrapolated(SnapshotMsg s, float dt, InterpFrame f)
        {
            f.Mode = s.Mode; f.Wave = s.Wave; f.Timer = s.Timer;
            for (int i = 0; i < s.Actors.Count; i++)
            {
                ActorState a = s.Actors[i];
                if (dt > 0f && (a.Flags & ActorFlags.Dead) == 0) a.Pos = a.Pos + a.Vel * dt;
                f.Actors.Add(a);
            }
            f.Weapons.AddRange(s.Weapons);
            f.Mists.AddRange(s.Mists);
        }

        private static void Interpolate(SnapshotMsg a, SnapshotMsg b, float t, InterpFrame f)
        {
            f.Mode = t < 0.5f ? a.Mode : b.Mode;
            f.Wave = t < 0.5f ? a.Wave : b.Wave;
            f.Timer = NetMath.Lerp(a.Timer, b.Timer, t);

            for (int i = 0; i < b.Actors.Count; i++)
            {
                ActorState sb = b.Actors[i];
                int ia = a.FindActor(sb.Id);
                if (ia < 0) { f.Actors.Add(sb); continue; }
                ActorState sa = a.Actors[ia];
                ActorState r = t < 0.5f ? sa : sb;       // discrete fields
                r.Pos = NetVec3.Lerp(sa.Pos, sb.Pos, t);
                r.Vel = NetVec3.Lerp(sa.Vel, sb.Vel, t);
                r.Yaw = NetMath.Wrap2Pi(NetMath.LerpAngle(sa.Yaw, sb.Yaw, t));
                r.Pitch = NetMath.Lerp(sa.Pitch, sb.Pitch, t);
                r.Hp = NetMath.Lerp(sa.Hp, sb.Hp, t);
                r.Ling = NetMath.Lerp(sa.Ling, sb.Ling, t);
                r.Qi = NetMath.Lerp(sa.Qi, sb.Qi, t);
                r.TBind = NetMath.Lerp(sa.TBind, sb.TBind, t);
                r.TStagger = NetMath.Lerp(sa.TStagger, sb.TStagger, t);
                r.TRecall = NetMath.Lerp(sa.TRecall, sb.TRecall, t);
                r.TManaLock = NetMath.Lerp(sa.TManaLock, sb.TManaLock, t);
                f.Actors.Add(r);
            }
            // actors only present in a: dropped (despawned)

            for (int i = 0; i < b.Weapons.Count; i++)
            {
                WeaponState wb = b.Weapons[i];
                int ia = -1;
                for (int k = 0; k < a.Weapons.Count; k++) if (a.Weapons[k].Id == wb.Id) { ia = k; break; }
                if (ia < 0 || a.Weapons[ia].Kind != wb.Kind) { f.Weapons.Add(wb); continue; }
                WeaponState wa = a.Weapons[ia];
                WeaponState r = t < 0.5f ? wa : wb;
                r.Pos = NetVec3.Lerp(wa.Pos, wb.Pos, t);
                r.Dir = NetVec3.Lerp(wa.Dir, wb.Dir, t).Normalized();
                f.Weapons.Add(r);
            }
            if (t < 0.5f)
            {
                for (int i = 0; i < a.Weapons.Count; i++)
                {
                    bool inB = false;
                    for (int k = 0; k < b.Weapons.Count; k++) if (b.Weapons[k].Id == a.Weapons[i].Id) { inB = true; break; }
                    if (!inB) f.Weapons.Add(a.Weapons[i]);
                }
            }

            for (int i = 0; i < b.Mists.Count; i++)
            {
                MistState mb = b.Mists[i];
                int ia = -1;
                for (int k = 0; k < a.Mists.Count; k++) if (a.Mists[k].Id == mb.Id) { ia = k; break; }
                if (ia < 0) { f.Mists.Add(mb); continue; }
                MistState ma = a.Mists[ia];
                MistState r = mb;
                r.Center = NetVec3.Lerp(ma.Center, mb.Center, t);
                r.Radius = NetMath.Lerp(ma.Radius, mb.Radius, t);
                r.Life = NetMath.Lerp(ma.Life, mb.Life, t);
                f.Mists.Add(r);
            }
        }
    }

    /// <summary>
    /// Prediction-reconciliation helper for the local player's position.
    /// Usage: every input tick call Record(seq, predictedPos); every frame add Step(dt) to the local actor's position;
    /// on each snapshot call OnServerState(snapshot.AckInputSeq, serverPos of local actor).
    /// Small errors are blended out over SmoothTime; large errors (teleport, knock-back) snap immediately.
    /// </summary>
    public sealed class PredictionReconciler
    {
        public float SmoothTime = 0.1f;
        public float SnapDistance = 4f;
        public float Epsilon = 0.002f;

        private struct Entry { public uint Seq; public NetVec3 Pos; }

        private readonly Entry[] _ring;
        private int _count;
        private int _head;
        private NetVec3 _remaining;

        public PredictionReconciler(int capacity)
        {
            _ring = new Entry[capacity < 8 ? 8 : capacity];
        }

        public PredictionReconciler() : this(128) { }

        public NetVec3 Remaining { get { return _remaining; } }
        public int HistoryCount { get { return _count; } }

        public void Clear() { _count = 0; _head = 0; _remaining = new NetVec3(); }

        public void Record(uint seq, NetVec3 predictedPos)
        {
            Entry e; e.Seq = seq; e.Pos = predictedPos;
            if (_count < _ring.Length)
            {
                _ring[(_head + _count) % _ring.Length] = e;
                _count++;
            }
            else
            {
                _ring[_head] = e;
                _head = (_head + 1) % _ring.Length;
            }
        }

        /// <summary>
        /// Feed the authoritative position acknowledged up to ackSeq. Returns true when the error was too large
        /// and the caller must teleport by snapDelta (add snapDelta to the local actor position). Otherwise the
        /// error is queued and bled out by Step.
        /// </summary>
        public bool OnServerState(uint ackSeq, NetVec3 serverPos, out NetVec3 snapDelta)
        {
            snapDelta = new NetVec3();
            int found = -1;
            for (int i = _count - 1; i >= 0; i--)
            {
                Entry e = _ring[(_head + i) % _ring.Length];
                if (e.Seq == ackSeq || !NetMath.SeqNewer(e.Seq, ackSeq)) { found = i; break; }
            }
            if (found < 0) return false;     // nothing recorded at/before the ack: ignore this snapshot

            // drop everything older than the acked entry (keep it)
            int drop = found;
            _head = (_head + drop) % _ring.Length;
            _count -= drop;

            Entry acked = _ring[_head];
            NetVec3 err = serverPos - acked.Pos;
            if (err.Length > SnapDistance)
            {
                snapDelta = err;
                ShiftHistory(err);
                _remaining = new NetVec3();
                return true;
            }
            _remaining = err;
            return false;
        }

        /// <summary>Per-frame nudge to add to the local actor position (also shifts the stored history).</summary>
        public NetVec3 Step(float dt)
        {
            float len = _remaining.Length;
            if (len <= 0f) return new NetVec3();
            NetVec3 nudge;
            if (len < Epsilon || SmoothTime <= 0f)
            {
                nudge = _remaining;
                _remaining = new NetVec3();
            }
            else
            {
                float frac = 1f - (float)Math.Exp(-dt / SmoothTime);
                nudge = _remaining * frac;
                _remaining = _remaining - nudge;
            }
            ShiftHistory(nudge);
            return nudge;
        }

        private void ShiftHistory(NetVec3 d)
        {
            for (int i = 0; i < _count; i++)
            {
                int idx = (_head + i) % _ring.Length;
                Entry e = _ring[idx];
                e.Pos = e.Pos + d;
                _ring[idx] = e;
            }
        }
    }
}
