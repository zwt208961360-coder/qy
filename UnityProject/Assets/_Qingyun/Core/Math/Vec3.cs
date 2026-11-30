using System;

namespace Qingyun.Core
{
    /// <summary>自带的三维向量(无 UnityEngine 依赖)。运算语义对齐 three.js 的 Vector3。</summary>
    public struct Vec3 : IEquatable<Vec3>
    {
        public float X, Y, Z;
        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }

        public static Vec3 Zero => new Vec3(0, 0, 0);
        public static Vec3 Up => new Vec3(0, 1, 0);
        public static Vec3 UnitZ => new Vec3(0, 0, 1);

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator -(Vec3 a) => new Vec3(-a.X, -a.Y, -a.Z);
        public static Vec3 operator *(Vec3 a, float s) => new Vec3(a.X * s, a.Y * s, a.Z * s);
        public static Vec3 operator *(float s, Vec3 a) => new Vec3(a.X * s, a.Y * s, a.Z * s);
        public static Vec3 operator /(Vec3 a, float s) => new Vec3(a.X / s, a.Y / s, a.Z / s);
        public static bool operator ==(Vec3 a, Vec3 b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z;
        public static bool operator !=(Vec3 a, Vec3 b) => !(a == b);
        public bool Equals(Vec3 o) => this == o;
        public override bool Equals(object o) => o is Vec3 v && v == this;
        public override int GetHashCode() => X.GetHashCode() ^ (Y.GetHashCode() << 2) ^ (Z.GetHashCode() >> 2);
        public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";

        public float Dot(Vec3 o) => X * o.X + Y * o.Y + Z * o.Z;
        public Vec3 Cross(Vec3 o) => new Vec3(Y * o.Z - Z * o.Y, Z * o.X - X * o.Z, X * o.Y - Y * o.X);
        public float LengthSq => X * X + Y * Y + Z * Z;
        public float Length => MathF.Sqrt(LengthSq);
        /// <summary>three.js 语义: 零向量保持为零。</summary>
        public Vec3 Normalized() { float l = Length; if (l < 1e-20f) return this; return this / l; }
        public float DistanceTo(Vec3 o) => (this - o).Length;
        public float DistanceSq(Vec3 o) => (this - o).LengthSq;
        public Vec3 WithY(float y) => new Vec3(X, y, Z);
        public Vec3 Flat() => new Vec3(X, 0, Z);

        /// <summary>两向量夹角(弧度), 同 three.js angleTo。</summary>
        public float AngleTo(Vec3 o)
        {
            float den = MathF.Sqrt(LengthSq * o.LengthSq);
            if (den == 0) return MathF.PI / 2;
            float t = Dot(o) / den;
            return MathF.Acos(t < -1 ? -1 : t > 1 ? 1 : t);
        }

        public static Vec3 Lerp(Vec3 a, Vec3 b, float t) => new Vec3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);

        /// <summary>绕(单位)轴旋转 angle 弧度(Rodrigues)。</summary>
        public Vec3 RotatedAxis(Vec3 axis, float angle)
        {
            float c = MathF.Cos(angle), s = MathF.Sin(angle);
            return this * c + axis.Cross(this) * s + axis * (axis.Dot(this) * (1 - c));
        }

        /// <summary>按 three.js Euler 'YXZ' 顺序(R=Ry*Rx*Rz)旋转向量; 用于背剑点随腾空倾斜。</summary>
        public Vec3 RotatedYXZ(float ex, float ey, float ez)
        {
            float cz = MathF.Cos(ez), sz = MathF.Sin(ez);
            float x1 = X * cz - Y * sz, y1 = X * sz + Y * cz, z1 = Z;
            float cx = MathF.Cos(ex), sx = MathF.Sin(ex);
            float y2 = y1 * cx - z1 * sx, z2 = y1 * sx + z1 * cx, x2 = x1;
            float cy = MathF.Cos(ey), sy = MathF.Sin(ey);
            return new Vec3(x2 * cy + z2 * sy, y2, -x2 * sy + z2 * cy);
        }
    }

    /// <summary>通用数学函数(与网页原型同名同义)。</summary>
    public static class MathUtil
    {
        public const float TAU = MathF.PI * 2f;
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
        /// <summary>JS Math.round: .5 向正无穷取整。</summary>
        public static float JsRound(float x) => MathF.Floor(x + 0.5f);
        public static float LookYaw(float dx, float dz) => MathF.Atan2(dx, dz);

        public static float AngLerp(float a, float b, float k)
        {
            float d = b - a;
            while (d > MathF.PI) d -= TAU;
            while (d < -MathF.PI) d += TAU;
            return a + d * k;
        }

        /// <summary>线段-线段最近距离平方(game.js segSegDist2)。</summary>
        public static float SegSegDist2(Vec3 p1, Vec3 q1, Vec3 p2, Vec3 q2)
        {
            Vec3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = d1.Dot(d1), e = d2.Dot(d2), f = d2.Dot(r), s, t; const float EPS = 1e-8f;
            if (a <= EPS && e <= EPS) return r.LengthSq;
            if (a <= EPS) { s = 0; t = Clamp(f / e, 0, 1); }
            else
            {
                float c = d1.Dot(r);
                if (e <= EPS) { t = 0; s = Clamp(-c / a, 0, 1); }
                else
                {
                    float b = d1.Dot(d2), den = a * e - b * b;
                    s = den > EPS ? Clamp((b * f - c * e) / den, 0, 1) : 0; t = (b * s + f) / e;
                    if (t < 0) { t = 0; s = Clamp(-c / a, 0, 1); } else if (t > 1) { t = 1; s = Clamp((b - c) / a, 0, 1); }
                }
            }
            float dx = r.X + d1.X * s - d2.X * t, dy = r.Y + d1.Y * s - d2.Y * t, dz = r.Z + d1.Z * s - d2.Z * t;
            return dx * dx + dy * dy + dz * dz;
        }
    }

    /// <summary>随机数接口: 便于测试注入可预测序列。</summary>
    public interface IRng
    {
        /// <summary>[0,1)</summary>
        float Next();
    }

    public static class RngExt
    {
        public static float Range(this IRng r, float a, float b) => a + r.Next() * (b - a);
        public static int Int(this IRng r, int n) => (int)(r.Next() * n);
    }

    /// <summary>带种子的 xorshift32 随机数。</summary>
    public sealed class Rng : IRng
    {
        uint _s;
        public Rng(int seed = 12345) { _s = seed == 0 ? 0x9E3779B9u : (uint)seed; }
        public float Next()
        {
            _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5;
            return (_s & 0xFFFFFF) / 16777216f;
        }
    }

    /// <summary>固定值/循环序列随机数(测试用)。</summary>
    public sealed class ScriptedRng : IRng
    {
        readonly float[] _v; int _i;
        public ScriptedRng(params float[] values) { _v = values.Length == 0 ? new[] { 0.5f } : values; }
        public float Next() { float v = _v[_i % _v.Length]; _i++; return v; }
    }
}
