using System;

namespace Qingyun.Net.Wire
{
    /// <summary>
    /// Quantization helpers. Max absolute error (after Q then D):
    ///  position 0.05 m (range +-3276.7 m), velocity 0.005 m/s (range +-327 m/s),
    ///  yaw ~4.8e-5 rad, pitch ~2.4e-5 rad, vital (hp/ling/qi) 0.05 (0..6553.5),
    ///  timers 0.0125 s (0..6.375 s), direction component 0.004 (unit vector), move axis 0.004.
    /// </summary>
    public static class Quant
    {
        public const float PosScale = 10f;
        public const float VelScale = 100f;
        public const float VitalScale = 10f;
        public const float TimerScale = 40f;
        public const float SmallTimeScale = 10f;     // snapshot timer, mist life/radius
        public const float PosMax = 32767f / PosScale;
        public const float VelMax = 32767f / VelScale;
        public const float VitalMax = 65535f / VitalScale;
        public const float TimerMax = 255f / TimerScale;

        public static short QPos(float v) { return ClampRoundS16(v * PosScale); }
        public static float DPos(short q) { return q / PosScale; }

        public static short QVel(float v) { return ClampRoundS16(v * VelScale); }
        public static float DVel(short q) { return q / VelScale; }

        public static ushort QVital(float v) { return ClampRoundU16(v * VitalScale); }
        public static float DVital(ushort q) { return q / VitalScale; }

        public static byte QTimer(float t)
        {
            float f = t * TimerScale;
            if (float.IsNaN(f) || f <= 0f) return 0;
            if (f >= 255f) return 255;
            return (byte)(int)Math.Floor(f + 0.5f);
        }
        public static float DTimer(byte q) { return q / TimerScale; }

        public static ushort QSmallTime(float t) { return ClampRoundU16(t * SmallTimeScale); }
        public static float DSmallTime(ushort q) { return q / SmallTimeScale; }

        /// <summary>Yaw in radians, any range; encoded over [0, 2pi).</summary>
        public static ushort QYaw(float rad)
        {
            if (float.IsNaN(rad) || float.IsInfinity(rad)) return 0;
            float t = NetMath.Wrap2Pi(rad);
            int q = (int)Math.Floor(t / NetMath.TwoPi * 65536f + 0.5f);
            return (ushort)(q & 0xFFFF);
        }
        public static float DYaw(ushort q) { return q * NetMath.TwoPi / 65536f; }

        public static short QPitch(float rad)
        {
            if (float.IsNaN(rad)) return 0;
            if (rad > NetMath.HalfPi) rad = NetMath.HalfPi;
            if (rad < -NetMath.HalfPi) rad = -NetMath.HalfPi;
            return ClampRoundS16(rad / NetMath.HalfPi * 32767f);
        }
        public static float DPitch(short q) { return q / 32767f * NetMath.HalfPi; }

        /// <summary>Unit-range component (direction / move axis) to sbyte.</summary>
        public static sbyte QUnit(float v)
        {
            if (float.IsNaN(v)) return 0;
            if (v > 1f) v = 1f;
            if (v < -1f) v = -1f;
            return (sbyte)RoundAway(v * 127f);
        }
        public static float DUnit(sbyte q) { return q / 127f; }

        private static short ClampRoundS16(float f)
        {
            if (float.IsNaN(f)) return 0;
            if (f >= 32767f) return 32767;
            if (f <= -32768f) return -32768;
            return (short)RoundAway(f);
        }

        private static ushort ClampRoundU16(float f)
        {
            if (float.IsNaN(f) || f <= 0f) return 0;
            if (f >= 65535f) return 65535;
            return (ushort)(int)Math.Floor(f + 0.5f);
        }

        /// <summary>Round half away from zero.</summary>
        private static int RoundAway(float f)
        {
            return f >= 0f ? (int)Math.Floor(f + 0.5f) : -(int)Math.Floor(-f + 0.5f);
        }
    }

    public static class NetMath
    {
        public const float Pi = 3.14159265358979f;
        public const float TwoPi = 6.28318530717959f;
        public const float HalfPi = 1.5707963267949f;

        /// <summary>Wrap to [0, 2pi).</summary>
        public static float Wrap2Pi(float x)
        {
            x = x % TwoPi;
            if (x < 0f) x += TwoPi;
            if (x >= TwoPi) x -= TwoPi;
            return x;
        }

        /// <summary>Wrap to (-pi, pi].</summary>
        public static float WrapPi(float x)
        {
            x = x % TwoPi;
            if (x > Pi) x -= TwoPi;
            else if (x <= -Pi) x += TwoPi;
            return x;
        }

        public static float LerpAngle(float a, float b, float t)
        {
            return a + WrapPi(b - a) * t;
        }

        public static float Lerp(float a, float b, float t) { return a + (b - a) * t; }

        public static float Clamp(float v, float lo, float hi) { return v < lo ? lo : (v > hi ? hi : v); }

        /// <summary>True when a is newer than b in wrapping 32-bit sequence space.</summary>
        public static bool SeqNewer(uint a, uint b) { return unchecked((int)(a - b)) > 0; }

        /// <summary>True when a is newer than b in wrapping 16-bit sequence space.</summary>
        public static bool SeqNewer16(ushort a, ushort b) { return unchecked((short)(ushort)(a - b)) > 0; }
    }
}
