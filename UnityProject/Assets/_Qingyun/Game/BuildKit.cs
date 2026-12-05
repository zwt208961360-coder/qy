using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Qingyun.Game
{
    /// <summary>
    /// 建筑构件库(建筑流水线的 Unity 一侧, 说明见 Docs/BUILD_KIT.md): Tools/WebLab/kit.js 的逐函数移植(函数名/参数/数值照搬)。
    /// 各场景的建模文件(ShanmenModel 山门、GuanxingModel 观星楼 …)写 using static Qingyun.Game.BuildKit, 直接调用这里的函数, 写法与对应的 JS 一样。
    /// 先在 web 空间(右手系, x 右 y 上, 北 = -z, 与 Sim 坐标同义)里拼几何, End() 时按材质键合并成少数几个 Mesh 并换到 Unity 空间:
    /// Unity = (x, y, -z), 镜像后三角形绕序翻转。花纹全在 Qingyun/Surf 着色器(QYSurf.shader, 即 JS 的 qySurf)里, 按 web 空间世界坐标取样。
    /// 部件显隐: SetPart(序号) 把部件序号写进顶点 uv1; PartTable 管一张「已毁部件表」贴图, 着色器据此把已毁部件的顶点塌缩掉、把它的残骸放出来 —— 不重建网格, 批次数 = 材质数。
    /// 状态是静态的(同 JS 的模块级变量): 只在主线程上、一次搭一个场景。
    /// </summary>
    public static class BuildKit
    {
        // ---------------- 几何容器(web 空间) ----------------
        public class Geo { public List<Vector3> V = new List<Vector3>(); public List<Vector3> N = new List<Vector3>(); public List<Vector2> UV = new List<Vector2>(); public List<int> T = new List<int>(); public bool UvM; public List<Vector3[]> Hips; public Vector3[] HipA, HipB; }
        public class Part { public List<Vector3> V = new List<Vector3>(); public List<Vector3> N = new List<Vector3>(); public List<Vector2> UV = new List<Vector2>(); public List<Vector2> UV1 = new List<Vector2>(); public List<int> T = new List<int>(); public bool HasIds; }

        static Dictionary<string, Part> _parts; static bool _xf; static Matrix4x4 _xfM; static float _xfS; static int _pid; static bool _ruin;

        /// <summary>开始搭一个场景: 清空部件表, 随机数种子复位(JS: parts = {}, seed = n)。搭完用 End() 取网格。</summary>
        public static void Begin(long seed = 7) { _parts = new Dictionary<string, Part>(); _seed = seed; _xf = false; _pid = 0; _ruin = false; }
        /// <summary>JS reseed()。</summary>
        public static void Reseed(long seed) { _seed = seed; }
        /// <summary>
        /// JS part(id, ruin): 之后 Put/Limb 进来的几何都记在「部件序号 ix」名下(0 = 不属于任何可破坏部件); ruin = 该部件打坏后才出现的残骸。
        /// 序号与残骸标记写进顶点 uv1 = (ix, ruin ? 1 : 0); Qingyun/Surf 着色器(_Parts = 1 的材质)按全局「已毁部件表」_QYPartTex 把不该出现的顶点塌缩掉, 见 PartTable。
        /// </summary>
        public static void SetPart(int ix = 0, bool ruin = false) { _pid = ix; _ruin = ruin; }
        /// <summary>
        /// 搭完: 每个材质键一个 Mesh(名字 = prefix + 键), 并清空部件表。ids = true(用了 SetPart 的场景): 所有网格都带 uv1 ——
        /// 没有任何部件的网格(地面、灯)也要带, 否则着色器读到的 uv1 是未定义的值, 会把顶点乱塌一气(实测: 地面成了一片平色, 灯拉出长条)。
        /// </summary>
        public static Dictionary<string, Mesh> End(string prefix, out int verts, bool ids = false)
        {
            var d = new Dictionary<string, Mesh>(); verts = 0;
            foreach (var kv in _parts) { d[kv.Key] = ToMesh(prefix + kv.Key, kv.Value.V, kv.Value.N, kv.Value.UV, kv.Value.T, ids || kv.Value.HasIds ? kv.Value.UV1 : null); verts += kv.Value.V.Count; }
            _parts = null; return d;
        }

        // ---------------- 数学(JS: fr / lerp / sstep / h2 / n2 / fbm2 / rnd) ----------------
        public static double Fr(double x) { return x - Math.Floor(x); }
        public static double Lerp(double a, double b, double t) { return a + (b - a) * t; }
        public static float Lerpf(float a, float b, float t) { return a + (b - a) * t; }
        public static double SStep(double a, double b, double x) { double t = Math.Min(1, Math.Max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t); }
        public static double H2(double x, double y) { return Fr(Math.Sin(x * 127.1 + y * 311.7) * 43758.5453); }
        public static double N2(double x, double y)
        {
            double ix = Math.Floor(x), iy = Math.Floor(y), fx = x - ix, fy = y - iy; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Lerp(Lerp(H2(ix, iy), H2(ix + 1, iy), fx), Lerp(H2(ix, iy + 1), H2(ix + 1, iy + 1), fx), fy);
        }
        public static double Fbm2(double x, double y) { return N2(x, y) * .5 + N2(x * 2.03 + 7.1, y * 2.03 + 3.3) * .25 + N2(x * 4.1 + 13.7, y * 4.1 + 1.9) * .125 + N2(x * 8.3 + 3.3, y * 8.3 + 5.1) * .0625; }
        public static long _seed = 7;
        public static float Rnd() { _seed = (_seed * 16807) % 2147483647; return (float)(_seed / 2147483647.0); }      // JS rnd(): Lehmer, seed = 7
        public static int JsRound(double v) { return (int)Math.Floor(v + 0.5); }
        public const float PI = Mathf.PI;

        // ---------------- 变换(three.js 右手系矩阵, Euler 'YXZ' = Ry * Rx * Rz) ----------------
        public static Matrix4x4 RotX(float a) { float c = Mathf.Cos(a), s = Mathf.Sin(a); var m = Matrix4x4.identity; m.m11 = c; m.m12 = -s; m.m21 = s; m.m22 = c; return m; }
        public static Matrix4x4 RotY(float a) { float c = Mathf.Cos(a), s = Mathf.Sin(a); var m = Matrix4x4.identity; m.m00 = c; m.m02 = s; m.m20 = -s; m.m22 = c; return m; }
        public static Matrix4x4 RotZ(float a) { float c = Mathf.Cos(a), s = Mathf.Sin(a); var m = Matrix4x4.identity; m.m00 = c; m.m01 = -s; m.m10 = s; m.m11 = c; return m; }
        public static Matrix4x4 Euler(float rx, float ry, float rz) { return RotY(ry) * RotX(rx) * RotZ(rz); }
        public static void Apply(Geo g, Matrix4x4 m) { for (int i = 0; i < g.V.Count; i++) { g.V[i] = m.MultiplyPoint3x4(g.V[i]); g.N[i] = m.MultiplyVector(g.N[i]).normalized; } }


        /// <summary>JS put(): 本地旋转(YXZ) + 平移; scaled() 里再乘整体放大, 米制 uv(uvM)跟着乘 S。</summary>
        public static Geo Put(string key, Geo g, float x = 0, float y = 0, float z = 0, float ry = 0, float rx = 0, float rz = 0)
        {
            var m = Matrix4x4.Translate(new Vector3(x, y, z)) * Euler(rx, ry, rz);
            if (_xf) m = _xfM * m;
            AddTo(key, g, m, _xf && g.UvM ? _xfS : 1f); return g;
        }
        public static void AddTo(string key, Geo g, Matrix4x4 m, float uvS)
        {
            if (!_parts.TryGetValue(key, out var p)) { p = new Part(); _parts[key] = p; }
            int b = p.V.Count;
            for (int i = 0; i < g.V.Count; i++) { p.V.Add(m.MultiplyPoint3x4(g.V[i])); p.N.Add(m.MultiplyVector(g.N[i]).normalized); p.UV.Add(g.UV[i] * uvS); }
            var id = new Vector2(_pid, _ruin ? 1 : 0); if (_pid != 0) p.HasIds = true; for (int i = 0; i < g.V.Count; i++) p.UV1.Add(id);
            for (int i = 0; i < g.T.Count; i++) p.T.Add(g.T[i] + b);
        }
        /// <summary>JS scaled(): 在 fn 里按原点建模, 放大 S 倍后移到 (x,y,z)。</summary>
        public static void Scaled(float S, float x, float y, float z, Action fn) { _xfM = Matrix4x4.Translate(new Vector3(x, y, z)) * Matrix4x4.Scale(new Vector3(S, S, S)); _xfS = S; _xf = true; fn(); _xf = false; }
        /// <summary>JS limb(): 两点之间的一段圆台(树干/枝)。不受 scaled 影响(同 JS)。</summary>
        public static void Limb(string key, Vector3 A, Vector3 B, float ra, float rb, int seg = 6)
        {
            var d = B - A; float len = d.magnitude; if (len < 1e-5f) return;
            var g = Cyl(rb, ra, len, seg);
            AddTo(key, g, Matrix4x4.Translate((A + B) * .5f) * Matrix4x4.Rotate(Quaternion.FromToRotation(Vector3.up, d / len)), 1f);
        }

        // ---------------- three.js 几何体的移植(顶点顺序同 three, 法线 = 面法线按顶点累加, 接缝列焊合) ----------------
        public static void Normals(Geo g)
        {
            var n = new Vector3[g.V.Count];
            for (int i = 0; i < g.T.Count; i += 3) { int a = g.T[i], b = g.T[i + 1], c = g.T[i + 2]; var f = Vector3.Cross(g.V[b] - g.V[a], g.V[c] - g.V[a]); n[a] += f; n[b] += f; n[c] += f; }
            g.N.Clear(); for (int i = 0; i < n.Length; i++) g.N.Add(n[i].sqrMagnitude > 1e-20f ? n[i].normalized : Vector3.up);
        }
        /// <summary>网格(rows × (cols+1))首末两列在同一位置(圆周接缝): 法线取平均, 免得柱子上一道竖缝。</summary>
        public static void WeldSeam(Geo g, int start, int rows, int cols)
        {
            for (int r = 0; r < rows; r++) { int a = start + r * (cols + 1), b = a + cols; var n = (g.N[a] + g.N[b]); n = n.sqrMagnitude > 1e-12f ? n.normalized : g.N[a]; g.N[a] = n; g.N[b] = n; }
        }
        public static void Quad(Geo g, Vector3 c, Vector3 u, Vector3 v)
        {
            int b = g.V.Count; g.V.Add(c - u - v); g.V.Add(c + u - v); g.V.Add(c + u + v); g.V.Add(c - u + v);
            g.UV.Add(new Vector2(0, 0)); g.UV.Add(new Vector2(1, 0)); g.UV.Add(new Vector2(1, 1)); g.UV.Add(new Vector2(0, 1));
            g.T.Add(b); g.T.Add(b + 1); g.T.Add(b + 2); g.T.Add(b); g.T.Add(b + 2); g.T.Add(b + 3);
        }
        /// <summary>JS box() = THREE.BoxGeometry(w, h, d)。</summary>
        public static Geo Box(float w, float h, float d)
        {
            var g = new Geo(); float a = w / 2, b = h / 2, c = d / 2;
            Quad(g, new Vector3(a, 0, 0), new Vector3(0, 0, -c), new Vector3(0, b, 0)); Quad(g, new Vector3(-a, 0, 0), new Vector3(0, 0, c), new Vector3(0, b, 0));
            Quad(g, new Vector3(0, b, 0), new Vector3(a, 0, 0), new Vector3(0, 0, -c)); Quad(g, new Vector3(0, -b, 0), new Vector3(a, 0, 0), new Vector3(0, 0, c));
            Quad(g, new Vector3(0, 0, c), new Vector3(a, 0, 0), new Vector3(0, b, 0)); Quad(g, new Vector3(0, 0, -c), new Vector3(-a, 0, 0), new Vector3(0, b, 0));
            Normals(g); return g;
        }
        /// <summary>JS cyl(r1, r2, h, seg) = THREE.CylinderGeometry(radiusTop, radiusBottom, height, radialSegments, heightSegments, openEnded)。</summary>
        public static Geo Cyl(float rT, float rB, float h, int seg = 18, int hs = 1, bool open = false)
        {
            var g = new Geo(); float hh = h / 2;
            for (int y = 0; y <= hs; y++)
            {
                float v = y / (float)hs, r = v * (rB - rT) + rT;
                for (int x = 0; x <= seg; x++) { float u = x / (float)seg, th = u * PI * 2; g.V.Add(new Vector3(r * Mathf.Sin(th), -v * h + hh, r * Mathf.Cos(th))); g.UV.Add(new Vector2(u, 1 - v)); }
            }
            for (int x = 0; x < seg; x++) for (int y = 0; y < hs; y++)
            {
                int a = y * (seg + 1) + x, b = (y + 1) * (seg + 1) + x, c = (y + 1) * (seg + 1) + x + 1, d = y * (seg + 1) + x + 1;
                if (rT > 0 || y != 0) { g.T.Add(a); g.T.Add(b); g.T.Add(d); }
                if (rB > 0 || y != hs - 1) { g.T.Add(b); g.T.Add(c); g.T.Add(d); }
            }
            int torso = g.V.Count;
            if (!open)
            {
                for (int k = 0; k < 2; k++)
                {
                    bool top = k == 0; float r = top ? rT : rB; if (r <= 0) continue; float sy = top ? 1 : -1;
                    int c0 = g.V.Count; for (int x = 1; x <= seg; x++) { g.V.Add(new Vector3(0, hh * sy, 0)); g.UV.Add(new Vector2(.5f, .5f)); }
                    int e0 = g.V.Count; for (int x = 0; x <= seg; x++) { float th = x / (float)seg * PI * 2; g.V.Add(new Vector3(r * Mathf.Sin(th), hh * sy, r * Mathf.Cos(th))); g.UV.Add(new Vector2(.5f + .5f * Mathf.Cos(th) * sy, .5f + .5f * Mathf.Sin(th))); }
                    for (int x = 0; x < seg; x++) { int c = c0 + x, i = e0 + x; if (top) { g.T.Add(i); g.T.Add(i + 1); g.T.Add(c); } else { g.T.Add(i + 1); g.T.Add(i); g.T.Add(c); } }
                }
            }
            Normals(g); WeldSeam(g, 0, hs + 1, seg);
            if (!open && (rT <= 0 || rB <= 0)) { } // 锥尖: three 也是每段一个顶点, 保持
            return g;
        }
        /// <summary>JS lathe(pts, seg) = THREE.LatheGeometry。</summary>
        public static Geo Lathe(float[,] pts, int seg = 24)
        {
            var g = new Geo(); int n = pts.GetLength(0);
            for (int i = 0; i <= seg; i++)
            {
                float phi = i / (float)seg * PI * 2, s = Mathf.Sin(phi), c = Mathf.Cos(phi);
                for (int j = 0; j < n; j++) { g.V.Add(new Vector3(pts[j, 0] * s, pts[j, 1], pts[j, 0] * c)); g.UV.Add(new Vector2(i / (float)seg, j / (float)(n - 1))); }
            }
            for (int i = 0; i < seg; i++) for (int j = 0; j < n - 1; j++)
            {
                int b0 = j + i * n, a = b0, b = b0 + n, c = b0 + n + 1, d = b0 + 1;
                g.T.Add(a); g.T.Add(b); g.T.Add(d); g.T.Add(c); g.T.Add(d); g.T.Add(b);
            }
            Normals(g);
            for (int j = 0; j < n; j++) { int a = j, b = j + seg * n; var nn = g.N[a] + g.N[b]; if (nn.sqrMagnitude > 1e-12f) { nn.Normalize(); g.N[a] = nn; g.N[b] = nn; } }
            return g;
        }
        /// <summary>JS ball(r, ws, hs) = THREE.SphereGeometry。顶点数组可再变形(变形后调 Normals)。</summary>
        public static Geo Ball(float r, int ws = 10, int hs = 8, bool normals = true)
        {
            var g = new Geo(); var grid = new int[hs + 1, ws + 1];
            for (int iy = 0; iy <= hs; iy++)
            {
                float v = iy / (float)hs;
                for (int ix = 0; ix <= ws; ix++)
                {
                    float u = ix / (float)ws;
                    g.V.Add(new Vector3(-r * Mathf.Cos(u * PI * 2) * Mathf.Sin(v * PI), r * Mathf.Cos(v * PI), r * Mathf.Sin(u * PI * 2) * Mathf.Sin(v * PI))); g.UV.Add(new Vector2(u, 1 - v));
                    grid[iy, ix] = g.V.Count - 1;
                }
            }
            for (int iy = 0; iy < hs; iy++) for (int ix = 0; ix < ws; ix++)
            {
                int a = grid[iy, ix + 1], b = grid[iy, ix], c = grid[iy + 1, ix], d = grid[iy + 1, ix + 1];
                if (iy != 0) { g.T.Add(a); g.T.Add(b); g.T.Add(d); }
                if (iy != hs - 1) { g.T.Add(b); g.T.Add(c); g.T.Add(d); }
            }
            if (normals) BallNormals(g, ws, hs);
            return g;
        }
        public static void BallNormals(Geo g, int ws, int hs) { Normals(g); WeldSeam(g, 0, hs + 1, ws); }
        /// <summary>THREE.CircleGeometry(r, seg)(xy 平面)。</summary>
        public static Geo Circle(float r, int seg)
        {
            var g = new Geo(); g.V.Add(Vector3.zero); g.UV.Add(new Vector2(.5f, .5f));
            for (int s = 0; s <= seg; s++) { float a = s / (float)seg * PI * 2; g.V.Add(new Vector3(r * Mathf.Cos(a), r * Mathf.Sin(a), 0)); g.UV.Add(new Vector2((Mathf.Cos(a) + 1) / 2, (Mathf.Sin(a) + 1) / 2)); }
            for (int i = 1; i <= seg; i++) { g.T.Add(i); g.T.Add(i + 1); g.T.Add(0); }
            Normals(g); return g;
        }
        /// <summary>THREE.PlaneGeometry(w, h, ws, hs)(xy 平面, 朝 +z)。</summary>
        public static Geo Plane(float w, float h, int ws = 1, int hs = 1)
        {
            var g = new Geo(); float sw = w / ws, sh = h / hs;
            for (int iy = 0; iy <= hs; iy++) { float y = iy * sh - h / 2; for (int ix = 0; ix <= ws; ix++) { g.V.Add(new Vector3(ix * sw - w / 2, -y, 0)); g.UV.Add(new Vector2(ix / (float)ws, 1 - iy / (float)hs)); } }
            for (int iy = 0; iy < hs; iy++) for (int ix = 0; ix < ws; ix++)
            {
                int a = ix + (ws + 1) * iy, b = ix + (ws + 1) * (iy + 1), c = ix + 1 + (ws + 1) * (iy + 1), d = ix + 1 + (ws + 1) * iy;
                g.T.Add(a); g.T.Add(b); g.T.Add(d); g.T.Add(b); g.T.Add(c); g.T.Add(d);
            }
            for (int i = 0; i < g.V.Count; i++) g.N.Add(new Vector3(0, 0, 1));
            return g;
        }
        /// <summary>THREE.TubeGeometry(CatmullRomCurve3(pts), tubular, radius, radial) 的近似: 均匀 Catmull-Rom + 平行移动标架。</summary>
        public static Geo Tube(Vector3[] pts, int tub, float rad, int radial)
        {
            Func<float, Vector3> at = t =>
            {
                int l = pts.Length; float p = (l - 1) * t; int i = Mathf.Min(Mathf.FloorToInt(p), l - 2); float w = p - i;
                Vector3 p0 = i > 0 ? pts[i - 1] : 2 * pts[0] - pts[1], p1 = pts[i], p2 = pts[i + 1], p3 = i + 2 < l ? pts[i + 2] : 2 * pts[l - 1] - pts[l - 2];
                return .5f * (2 * p1 + (-p0 + p2) * w + (2 * p0 - 5 * p1 + 4 * p2 - p3) * w * w + (-p0 + 3 * p1 - 3 * p2 + p3) * w * w * w);
            };
            var P = new Vector3[tub + 1]; for (int i = 0; i <= tub; i++) P[i] = at(i / (float)tub);
            var g = new Geo(); Vector3 N = Vector3.zero, B = Vector3.zero;
            for (int i = 0; i <= tub; i++)
            {
                var T = (P[Mathf.Min(tub, i + 1)] - P[Mathf.Max(0, i - 1)]).normalized;
                if (i == 0) { var ax = Mathf.Abs(T.x) <= Mathf.Abs(T.y) && Mathf.Abs(T.x) <= Mathf.Abs(T.z) ? Vector3.right : Mathf.Abs(T.y) <= Mathf.Abs(T.z) ? Vector3.up : Vector3.forward; N = Vector3.Cross(T, Vector3.Cross(ax, T)).normalized; }
                else N = Vector3.Cross(B, T).normalized;
                B = Vector3.Cross(T, N);
                for (int j = 0; j <= radial; j++) { float v = j / (float)radial * PI * 2, s = Mathf.Sin(v), c = -Mathf.Cos(v); var nn = (c * N + s * B).normalized; g.V.Add(P[i] + rad * nn); g.N.Add(nn); g.UV.Add(new Vector2(i / (float)tub, j / (float)radial)); }
            }
            for (int j = 1; j <= tub; j++) for (int i = 1; i <= radial; i++)
            {
                int a = (radial + 1) * (j - 1) + (i - 1), b = (radial + 1) * j + (i - 1), c = (radial + 1) * j + i, d = (radial + 1) * (j - 1) + i;
                g.T.Add(a); g.T.Add(b); g.T.Add(d); g.T.Add(b); g.T.Add(c); g.T.Add(d);
            }
            return g;
        }

        // ---------------- 营造(JS 同名函数) ----------------
        /// <summary>JS hipRoof(): 庑殿顶, 举折 + 翼角起翘; uv = (沿檐口米数, 顺坡米数)。</summary>
        public static Geo HipRoof(float Wd, float D, float Hh, float L, float lift = .5f, float k = 1.9f, int nu = 24, int nv = 10)
        {
            float a = Wd / 2, b = D / 2, l = L / 2; var g = new Geo { UvM = true };
            Func<Vector2, Vector2, float, float, Vector3> pt = (R, E, s, tc) =>
            {
                float o = 1 + .06f * tc * tc * tc * s;
                return new Vector3(Lerpf(R.x, E.x, s) * o, Hh * Mathf.Pow(1 - s, k) + lift * tc * tc * tc * s * s, Lerpf(R.y, E.y, s) * o);
            };
            Action<Vector2, Vector2, Vector2, Vector2> face = (R0, R1, E0, E1) =>
            {
                int bs = g.V.Count; bool alongX = Mathf.Abs(E1.x - E0.x) > Mathf.Abs(E1.y - E0.y);
                for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++)
                {
                    float t = i / (float)nu, s = j / (float)nv; var R = Vector2.Lerp(R0, R1, t); var E = Vector2.Lerp(E0, E1, t);
                    var p = pt(R, E, s, Mathf.Abs(t * 2 - 1)); g.V.Add(p);
                    g.UV.Add(new Vector2(alongX ? p.x : p.z, s * Mathf.Sqrt(Hh * Hh + (E.x - R.x) * (E.x - R.x) + (E.y - R.y) * (E.y - R.y))));
                }
                for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { int p = bs + j * (nu + 1) + i, q = p + nu + 1; g.T.Add(p); g.T.Add(q); g.T.Add(p + 1); g.T.Add(p + 1); g.T.Add(q); g.T.Add(q + 1); }
            };
            face(new Vector2(-l, 0), new Vector2(l, 0), new Vector2(-a, b), new Vector2(a, b)); face(new Vector2(l, 0), new Vector2(-l, 0), new Vector2(a, -b), new Vector2(-a, -b));
            face(new Vector2(l, 0), new Vector2(l, 0), new Vector2(a, b), new Vector2(a, -b)); face(new Vector2(-l, 0), new Vector2(-l, 0), new Vector2(-a, -b), new Vector2(-a, b));
            Normals(g);
            g.Hips = new List<Vector3[]>();
            foreach (var sxz in new[] { new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(-1, -1) })
            {
                var c = new Vector3[9]; for (int j = 0; j <= 8; j++) { var p = pt(new Vector2(sxz.x * l, 0), new Vector2(sxz.x * a, sxz.y * b), j / 8f, 1); c[j] = new Vector3(p.x, p.y + .06f, p.z); }
                g.Hips.Add(c);
            }
            return g;
        }
        /// <summary>JS roofAt(): 瓦面 + 正脊 + 鸱吻 + 四条垂脊 + 檐椽 + 望板。(x,y,z) 是檐口中心。</summary>
        public static void RoofAt(float x, float y, float z, float Wd, float D, float Hh, float L, float lift)
        {
            var g = HipRoof(Wd, D, Hh, L, lift); var hips = g.Hips; Put("tile", g, x, y, z);
            Put("ridge", Box(L + .5f, .34f, .24f), x, y + Hh + .1f, z);
            foreach (int s in new[] { -1, 1 }) { Put("ridge", Box(.3f, .8f, .28f), x + s * (L / 2 + .16f), y + Hh + .42f, z, 0, 0, -s * .28f); Put("ridge", Box(.22f, .34f, .24f), x + s * (L / 2 + .4f), y + Hh + .86f, z, 0, 0, -s * .9f); }
            foreach (var c in hips) { Put("ridge", Tube(c, 12, .1f, 6), x, y, z); var e = c[c.Length - 1]; Put("ridge", Box(.2f, .3f, .2f), x + e.x, y + e.y + .12f, z + e.z); }
            float a = Wd / 2, b = D / 2;
            for (double px = -a + .25; px <= a - .25; px += .34) foreach (int s in new[] { -1, 1 }) Put("wood", Box(.1f, .1f, 1.0f), x + (float)px, y - .07f, z + s * (b - .55f));
            for (double pz = -b + .25; pz <= b - .25; pz += .34) foreach (int s in new[] { -1, 1 }) Put("wood", Box(1.0f, .1f, .1f), x + s * (a - .55f), y - .07f, z + (float)pz);
            Put("ridge", Box(Wd - 1.1f, .1f, D - 1.1f), x, y - .16f, z);      // 望板: 素色, 不画彩画
        }
        /// <summary>JS dougong(): 一排斗拱(沿 x)。</summary>
        public static void Dougong(float x0, float x1, float y, float z)
        {
            int n = Math.Max(2, JsRound((x1 - x0) / .86));
            for (int i = 0; i <= n; i++)
            {
                float x = Lerpf(x0, x1, i / (float)n);
                Put("paintB", Box(.34f, .2f, .34f), x, y + .1f, z); Put("paintG", Box(1.0f, .14f, .16f), x, y + .27f, z); Put("paintG", Box(.16f, .14f, 1.1f), x, y + .27f, z);
                foreach (float d in new[] { -.42f, 0f, .42f }) Put("paintB", Box(.24f, .13f, .24f), x + d, y + .41f, z);
                Put("paintG", Box(1.5f, .14f, .16f), x, y + .55f, z); Put("paintG", Box(.16f, .14f, 1.7f), x, y + .55f, z);
            }
        }
        public static readonly float[,] Baluster = { { 0, 0 }, { .13f, .02f }, { .15f, .1f }, { .1f, .2f }, { .13f, .26f }, { .07f, .36f }, { 0, .4f } };
        /// <summary>JS balustrade(): 望柱 + 栏板一段, 从 A 到 B(水平), y 为地面。</summary>
        public static void Balustrade(float ax, float az, float bx, float bz, float y)
        {
            float dx = bx - ax, dz = bz - az, len = Mathf.Sqrt(dx * dx + dz * dz), ry = Mathf.Atan2(-dz, dx), mx = (ax + bx) / 2, mz = (az + bz) / 2;
            Put("stone", Box(.24f, 1.25f, .24f), ax, y + .625f, az, ry); Put("stone", Lathe(Baluster, 10), ax, y + 1.25f, az);
            Put("stone", Box(len - .24f, .16f, .3f), mx, y + .08f, mz, ry); Put("stone", Box(len - .24f, .5f, .08f), mx, y + .45f, mz, ry); Put("stone", Box(len - .24f, .1f, .14f), mx, y + 1.0f, mz, ry);
            Put("stone", Box(len - .24f, .07f, .13f), mx, y + .7f, mz, ry); Put("stone", Box(len - .5f, .26f, .12f), mx, y + .43f, mz, ry);
            foreach (float t in new[] { .25f, .5f, .75f }) Put("stone", Cyl(.05f, .07f, .24f, 8), Lerpf(ax, bx, t), y + .83f, Lerpf(az, bz, t));
        }
        /// <summary>JS lantern(): 石灯。</summary>
        public static void Lantern(float x, float z, float y = 0)
        {
            Put("stone", Box(.72f, .24f, .72f), x, y + .12f, z); Put("stone", Cyl(.15f, .19f, 1.1f, 8), x, y + .79f, z); Put("stone", Box(.62f, .12f, .62f), x, y + 1.4f, z);
            Put("stone", Box(.44f, .44f, .44f), x, y + 1.68f, z); Put("glow", Box(.3f, .26f, .46f), x, y + 1.68f, z); Put("glow", Box(.46f, .26f, .3f), x, y + 1.68f, z);
            Put("stone", Cyl(0, .56f, .4f, 4), x, y + 2.1f, z, PI / 4); Put("stone", Ball(.09f, 8, 6), x, y + 2.34f, z);
        }

        /// <summary>web 空间 → Unity: z 取反, 三角形绕序翻转。</summary>
        public static Mesh ToMesh(string name, List<Vector3> V, List<Vector3> N, List<Vector2> UV, List<int> T, List<Vector2> UV1 = null)
        {
            var v = new List<Vector3>(V.Count); var n = new List<Vector3>(N.Count);
            for (int i = 0; i < V.Count; i++) { v.Add(new Vector3(V[i].x, V[i].y, -V[i].z)); n.Add(new Vector3(N[i].x, N[i].y, -N[i].z)); }
            var t = new int[T.Count]; for (int i = 0; i < T.Count; i += 3) { t[i] = T[i]; t[i + 1] = T[i + 2]; t[i + 2] = T[i + 1]; }
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, UV); if (UV1 != null) m.SetUVs(1, UV1); m.SetTriangles(t, 0, true); m.UploadMeshData(true); return m;
        }

        // ---------------- 材质(JS surfMat): kind, 底色(sRGB hex), blk, bump, 双面, 自发光 ----------------
        public struct MatDef { public int Kind; public int Hex; public Vector2 Blk; public float Bump; public bool Two; public float Emit; public MatDef(int k, int h, float bx = 1.2f, float by = .4f, float bump = 1.5f, bool two = false, float emit = 0) { Kind = k; Hex = h; Blk = new Vector2(bx, by); Bump = bump; Two = two; Emit = emit; } }
        public static Vector4 Lin(int hex) { var c = new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f).linear; return new Vector4(c.r, c.g, c.b, 1); }
        /// <summary>JS surfMat(): 一个 Qingyun/Surf 材质。parts = true: 这个材质的网格带部件号(uv1), 着色器按已毁部件表裁剪。</summary>
        public static Material SurfMat(string name, MatDef d, bool parts = false)
        {
            var sh = Shader.Find("Qingyun/Surf"); if (sh == null) return null;
            var m = new Material(sh) { name = name };
            m.SetFloat("_Kind", d.Kind); m.SetVector("_Base", Lin(d.Hex)); m.SetVector("_Blk", d.Blk); m.SetFloat("_Bump", d.Bump); m.SetFloat("_Cull", d.Two ? 0 : 2); m.SetFloat("_Emit", d.Emit); m.SetFloat("_Parts", parts ? 1 : 0);
            if (d.Kind >= 19) m.EnableKeyword("QY_NAT");      // 19+ 的花纹(QYSurfNat.hlsl)只编进用到它的材质(JS: m.defines = { QY_NAT })
            return m;
        }

        static readonly Dictionary<string, Texture2D> _plaques = new Dictionary<string, Texture2D>();
        /// <summary>匾额「青雲」: 深蓝底、金框、金字(JS 用 canvas 画; 这里用 GL 往 RenderTexture 里画, 楷体找不到就用雅黑/黑体)。</summary>
        public static Texture2D PlaqueTex(string txt = "青雲", int W = 540, int H = 250, int size = 170)
        {
            if (_plaques.TryGetValue(txt, out var cached) && cached != null) return cached;
            var rt = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var prev = RenderTexture.active; RenderTexture.active = rt;
            Func<int, Color> lin = hx => new Color(((hx >> 16) & 255) / 255f, ((hx >> 8) & 255) / 255f, (hx & 255) / 255f).linear;
            GL.Clear(true, true, lin(0x0b1a33));
            GL.PushMatrix(); GL.LoadPixelMatrix(0, W, 0, H);      // y 向上; canvas 的 y_c → H - y_c
            var solid = new Material(Shader.Find("Hidden/Internal-Colored")); solid.SetInt("_Cull", 0); solid.SetInt("_ZTest", (int)CompareFunction.Always); solid.SetPass(0);
            GL.Begin(GL.QUADS); GL.Color(lin(0xc9a24a));
            Action<float, float, float, float> rect = (x0, y0, x1, y1) => { GL.Vertex3(x0, H - y0, 0); GL.Vertex3(x1, H - y0, 0); GL.Vertex3(x1, H - y1, 0); GL.Vertex3(x0, H - y1, 0); };
            rect(7, 7, W - 7, 17); rect(7, H - 17, W - 7, H - 7); rect(7, 7, 17, H - 7); rect(W - 17, 7, W - 7, H - 7);      // strokeRect(12,12,516,226), 线宽 10
            GL.End();
            Font font = null;
            try { font = Font.CreateDynamicFontFromOSFont(new[] { "KaiTi", "STKaiti", "SimKai", "Kaiti SC", "Microsoft YaHei", "SimHei" }, size); } catch (Exception) { }
            if (font == null) font = Fonts.Cjk;
            if (font != null)
            {
                font.RequestCharactersInTexture(txt, size, FontStyle.Bold);
                float total = 0, ymin = 1e9f, ymax = -1e9f; var infos = new CharacterInfo[txt.Length];
                for (int i = 0; i < txt.Length; i++) { font.GetCharacterInfo(txt[i], out infos[i], size, FontStyle.Bold); total += infos[i].advance; ymin = Mathf.Min(ymin, infos[i].minY); ymax = Mathf.Max(ymax, infos[i].maxY); }
                float pen = W / 2f - total / 2, baseY = (H - H * .528f) - (ymin + ymax) / 2;      // textAlign center, textBaseline middle @ (270, 132)
                var fm = new Material(font.material); fm.SetPass(0);
                GL.Begin(GL.QUADS); GL.Color(lin(0xe2bd62));
                foreach (var ci in infos)
                {
                    GL.TexCoord(ci.uvBottomLeft); GL.Vertex3(pen + ci.minX, baseY + ci.minY, 0);
                    GL.TexCoord(ci.uvTopLeft); GL.Vertex3(pen + ci.minX, baseY + ci.maxY, 0);
                    GL.TexCoord(ci.uvTopRight); GL.Vertex3(pen + ci.maxX, baseY + ci.maxY, 0);
                    GL.TexCoord(ci.uvBottomRight); GL.Vertex3(pen + ci.maxX, baseY + ci.minY, 0);
                    pen += ci.advance;
                }
                GL.End(); UnityEngine.Object.Destroy(fm);
            }
            GL.PopMatrix();
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { name = "plaque_" + txt, wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(true);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.Destroy(solid);
            _plaques[txt] = tex; return tex;
        }

        // ================= 山门之后加的通用构件(JS 同名函数) =================
        /// <summary>JS placed(): 在 fn 里按原点建模(+z 为正面), 绕 y 转 ry 后移到 (x,y,z)。</summary>
        public static void Placed(float x, float y, float z, float ry, Action fn) { _xfM = Matrix4x4.Translate(new Vector3(x, y, z)) * RotY(ry); _xfS = 1; _xf = true; fn(); _xf = false; }
        /// <summary>JS frust(): 收分的方台, 底 w×d, 顶 tw×td, 高 h。</summary>
        public static Geo Frust(float w, float h, float d, float tw, float td)
        {
            var g = Box(w, h, d); for (int i = 0; i < g.V.Count; i++) { var v = g.V[i]; if (v.y > 0) g.V[i] = new Vector3(v.x * tw / w, v.y, v.z * td / d); }
            Normals(g); return g;
        }
        /// <summary>JS panel(): 竖直面板 w×h(朝 +z, 底边在 y=0), uv 为米。</summary>
        public static Geo Panel(float w, float h)
        {
            var g = Plane(w, h); for (int i = 0; i < g.V.Count; i++) { g.V[i] += new Vector3(0, h / 2, 0); g.UV[i] = new Vector2(g.UV[i].x * w, g.UV[i].y * h); }
            return g;
        }
        /// <summary>JS bar(): 两点之间的方木(截面 w 宽 × h 高, 不带侧滚)。</summary>
        public static Geo Bar(string key, Vector3 a, Vector3 b, float w, float h)
        {
            var d = b - a; float len = d.magnitude; var m = (a + b) * .5f;
            return Put(key, Box(w, h, len), m.x, m.y, m.z, Mathf.Atan2(d.x, d.z), -Mathf.Asin(d.y / len));
        }
        /// <summary>JS tube(): 沿折线的圆管(戗脊)。</summary>
        public static Geo TubeOf(Vector3[] pts, float r, int seg = 12) { return Tube(pts, seg, r, 6); }
        /// <summary>JS torus() = THREE.TorusGeometry(radius, tube, radialSegments, tubularSegments): 圆环, 躺在 xy 平面。</summary>
        public static Geo Torus(float r, float t, int rs = 8, int ts = 48)
        {
            var g = new Geo();
            for (int j = 0; j <= rs; j++) for (int i = 0; i <= ts; i++)
            {
                float u = i / (float)ts * PI * 2, v = j / (float)rs * PI * 2;
                var p = new Vector3((r + t * Mathf.Cos(v)) * Mathf.Cos(u), (r + t * Mathf.Cos(v)) * Mathf.Sin(u), t * Mathf.Sin(v));
                g.V.Add(p); g.N.Add((p - new Vector3(r * Mathf.Cos(u), r * Mathf.Sin(u), 0)).normalized); g.UV.Add(new Vector2(i / (float)ts, j / (float)rs));
            }
            for (int j = 1; j <= rs; j++) for (int i = 1; i <= ts; i++)
            {
                int a = (ts + 1) * j + i - 1, b = (ts + 1) * (j - 1) + i - 1, c = (ts + 1) * (j - 1) + i, d = (ts + 1) * j + i;
                g.T.Add(a); g.T.Add(b); g.T.Add(d); g.T.Add(b); g.T.Add(c); g.T.Add(d);
            }
            return g;
        }
        /// <summary>JS dougongLine(): 一排斗拱, 从 A 到 B(水平任意方向), sc 整体放大。</summary>
        public static void DougongLine(float ax, float az, float bx, float bz, float y, float sc = 1)
        {
            float dx = bx - ax, dz = bz - az, len = Mathf.Sqrt(dx * dx + dz * dz), ry = Mathf.Atan2(-dz, dx), ux = dx / len, uz = dz / len; int n = Math.Max(1, JsRound(len / (.86 * sc)));
            for (int i = 0; i < n; i++)
            {
                float t = (i + .5f) / n, x = Lerpf(ax, bx, t), z = Lerpf(az, bz, t);
                Put("paintB", Box(.34f * sc, .2f * sc, .34f * sc), x, y + .1f * sc, z, ry); Put("paintG", Box(1.0f * sc, .14f * sc, .16f * sc), x, y + .27f * sc, z, ry); Put("paintG", Box(.16f * sc, .14f * sc, 1.1f * sc), x, y + .27f * sc, z, ry);
                foreach (float d in new[] { -.42f, 0f, .42f }) Put("paintB", Box(.24f * sc, .13f * sc, .24f * sc), x + d * sc * ux, y + .41f * sc, z + d * sc * uz, ry);
                Put("paintG", Box(1.5f * sc, .14f * sc, .16f * sc), x, y + .55f * sc, z, ry); Put("paintG", Box(.16f * sc, .14f * sc, 1.7f * sc), x, y + .55f * sc, z, ry);
            }
        }
        /// <summary>
        /// JS eave(): 披檐(腰檐)一段的瓦面。A→B 墙面线(檐的上沿, 高 y+rise); 檐口在墙外 out 米处、高 y; (nx,nz) 墙面外法线; ea/eb: 该端是转角(多伸出 out 米成 45° 斜接并起翘 lift)。
        /// uv = (沿檐米数, 顺坡米数)。HipA/HipB: 转角斜接线上的点(做戗脊)。
        /// </summary>
        public static Geo Eave(float ax, float az, float bx, float bz, float nx, float nz, float y, float o, float rise, bool ea, bool eb, float lift = .9f, float k = 1.6f, int nv = 6)
        {
            float dx = bx - ax, dz = bz - az, len = Mathf.Sqrt(dx * dx + dz * dz), ux = dx / len, uz = dz / len; int nu = Math.Max(2, (int)Math.Ceiling(len / 1.0)); const float Lc = 7.0f;
            float eax = ax + nx * o - (ea ? ux * o : 0), eaz = az + nz * o - (ea ? uz * o : 0), ebx = bx + nx * o + (eb ? ux * o : 0), ebz = bz + nz * o + (eb ? uz * o : 0);
            float elen = Mathf.Sqrt((ebx - eax) * (ebx - eax) + (ebz - eaz) * (ebz - eaz)), slope = Mathf.Sqrt(o * o + rise * rise); var g = new Geo { UvM = true };
            Func<float, float, Vector3> pt = (t, s) =>
            {
                float tx = Lerpf(ax, bx, t), tz = Lerpf(az, bz, t), ex = Lerpf(eax, ebx, t), ez = Lerpf(eaz, ebz, t);
                float ta = ea ? Mathf.Max(0, 1 - t * elen / Lc) : 0, tb = eb ? Mathf.Max(0, 1 - (1 - t) * elen / Lc) : 0, tc = ta * ta * ta + tb * tb * tb;
                return new Vector3(Lerpf(tx, ex, s), y + rise * Mathf.Pow(1 - s, k) + lift * tc * s * s, Lerpf(tz, ez, s));
            };
            for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++) { var p = pt(i / (float)nu, j / (float)nv); g.V.Add(p); g.UV.Add(new Vector2((p.x - ax) * ux + (p.z - az) * uz, j / (float)nv * slope)); }
            bool flip = nz * ux - nx * uz < 0;
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++)
            {
                int p = j * (nu + 1) + i, q = p + nu + 1;
                if (flip) { g.T.Add(p); g.T.Add(p + 1); g.T.Add(q); g.T.Add(p + 1); g.T.Add(q + 1); g.T.Add(q); } else { g.T.Add(p); g.T.Add(q); g.T.Add(p + 1); g.T.Add(p + 1); g.T.Add(q); g.T.Add(q + 1); }
            }
            Normals(g);
            Func<float, Vector3[]> hip = t => { var c = new Vector3[7]; for (int j = 0; j <= 6; j++) { var p = pt(t, j / 6f); c[j] = new Vector3(p.x, p.y + .08f, p.z); } return c; };
            g.HipA = ea ? hip(0) : null; g.HipB = eb ? hip(1) : null;
            return g;
        }

        /// <summary>JS peak(): 远山, 一座石峰(山门远峰的做法, 简化)。</summary>
        public static Geo Peak(string key, float cx, float y0, float cz, float rb, float hgt, float sd)
        {
            var g = Cyl(1, 1, 1, 28, 12, true);
            for (int k = 0; k < g.V.Count; k++)
            {
                var p = g.V[k]; double an = Math.Atan2(p.z, p.x), t = p.y + .5, ca = Math.Cos(an), sa = Math.Sin(an);
                double rad = rb * (.03 + .97 * Math.Pow(1 - t, .85)) * (.45 + 1.1 * Fbm2(ca * 1.1 + sd, sa * 1.1 + t * 1.5));
                g.V[k] = new Vector3((float)(ca * rad), (float)(t * hgt * (.75 + .5 * Fbm2(ca * 2 + sd * 1.3, sa * 2))), (float)(sa * rad));
            }
            Normals(g); WeldSeam(g, 0, 13, 28); return Put(key, g, cx, y0, cz);
        }

        // ================= 接触暗影与灯(JS setAO / setLamps; 着色器: QYSurf 的 qyAO / qyLamps) =================
        static readonly Vector4[] _aoA = new Vector4[8], _aoB = new Vector4[8], _aoC = new Vector4[8], _lamp = new Vector4[16], _lampOut = new Vector4[16];
        /// <summary>
        /// 接触暗影(廉价 AO, 不用改渲染器资产): 最多 8 条, 每条 { 类型, cx, cz, hx, hz, y0, y1, 强度, p1, p2, p3 }(web 空间; 矩形是墙面线)。
        /// 类型 0 挑檐(檐底高 y1, p1 出檐, p2 向下淡出的高度) / 1 接地(底面高 y0, p1 水平范围, p2 竖向范围) / 2 室内(y0..y1, p1 层高, p2 顶棚压暗高度, p3 顶棚再压暗多少)。
        /// 是全局量: 离开这个场景时必须 ClearFx(), 否则会压到别的场景头上。
        /// </summary>
        public static void SetAO(float[][] list)
        {
            for (int i = 0; i < 8; i++)
            {
                if (i >= list.Length) { _aoA[i] = _aoB[i] = _aoC[i] = Vector4.zero; continue; }
                var a = list[i]; _aoA[i] = new Vector4(a[1], a[2], a[3], a[4]); _aoB[i] = new Vector4(a[5], a[6], a[0], a[7]); _aoC[i] = new Vector4(a.Length > 8 ? a[8] : 0, a.Length > 9 ? a[9] : 0, a.Length > 10 ? a[10] : 0, 0);
            }
            Shader.SetGlobalVectorArray("_QYAoA", _aoA); Shader.SetGlobalVectorArray("_QYAoB", _aoB); Shader.SetGlobalVectorArray("_QYAoC", _aoC); Shader.SetGlobalFloat("_QYAoN", Mathf.Min(8, list.Length));
        }
        /// <summary>
        /// 灯真的照亮周围: 室内灯 lamps = (x, z, 离本层楼面的高度, 照射半径)(每层同一组位置, 只照本层; 楼板不用投影就挡住了), box = 楼的内轮廓 (cx, cz, hx, hz);
        /// 室外灯 outLamps = (x, y, z, 半径)(只照楼外)。各最多 16 盏。web 空间。同样是全局量, 离场 ClearFx()。
        /// </summary>
        public static void SetLamps(IList<Vector4> lamps, Vector4 box, float y0, float storeyH, int storeys, float intensity, Color col, IList<Vector4> outLamps)
        {
            for (int i = 0; i < 16; i++) { _lamp[i] = i < lamps.Count ? lamps[i] : Vector4.zero; _lampOut[i] = outLamps != null && i < outLamps.Count ? outLamps[i] : Vector4.zero; }
            Shader.SetGlobalVectorArray("_QYLamp", _lamp); Shader.SetGlobalVectorArray("_QYLampOut", _lampOut); Shader.SetGlobalVector("_QYLampBox", box);
            Shader.SetGlobalVector("_QYLampY", new Vector4(y0, storeyH, storeys, intensity)); Shader.SetGlobalVector("_QYLampCol", new Vector4(col.r, col.g, col.b, 1));
            Shader.SetGlobalFloat("_QYLampN", Mathf.Min(16, lamps.Count)); Shader.SetGlobalFloat("_QYLampOutN", outLamps != null ? Mathf.Min(16, outLamps.Count) : 0);
        }
        /// <summary>关掉接触暗影与灯(场景销毁时调)。</summary>
        public static void ClearFx() { Shader.SetGlobalFloat("_QYAoN", 0); Shader.SetGlobalFloat("_QYLampN", 0); Shader.SetGlobalFloat("_QYLampOutN", 0); }

        /// <summary>网页那套天空(kit.js 的 skyMat → Qingyun/KitSky): 受光云色 / 背光云色 / 云量偏移(JS uCloudLit / uCloudDark / uCloudCov)。着色器缺失返回 null。</summary>
        public static Material KitSky(Color lit, Color dark, float cov)
        {
            var sh = Shader.Find("Qingyun/KitSky"); if (sh == null) return null;
            var m = new Material(sh) { name = "QYKitSky" }; m.SetVector("_Lit", new Vector4(lit.r, lit.g, lit.b, 0)); m.SetVector("_Dark", new Vector4(dark.r, dark.g, dark.b, 0)); m.SetFloat("_Cov", cov); return m;
        }

        // ================= 部件显隐: 已毁部件表 =================
        /// <summary>
        /// 一个场景的「已毁部件表」: 1024×1 的 R8 贴图, 第 ix 个像素 = 部件 ix 是否已毁(设成全局 _QYPartTex)。
        /// Qingyun/Surf(_Parts = 1)在顶点着色器里按 uv1.x 取这一格: 已毁 → 该部件的几何塌缩成一个点(不出片元, 也不投影); uv1.y = 1 的残骸几何反过来, 只在已毁时出现。
        /// 为什么这样做: 几百个部件若各自一个 GameObject, 就是几百到上千个绘制批次(每件还要进 4 级阴影); 合并成每材质一个网格后批次数只等于材质数(二十来个),
        /// 打坏一件只改贴图里一个字节, 不重建网格、不产生 GC。代价是顶点着色器多一次取样, 以及已毁部件的顶点仍然过一遍顶点阶段(可忽略)。
        /// </summary>
        public sealed class PartTable
        {
            public const int Size = 1024;
            readonly Texture2D _tex; readonly byte[] _buf = new byte[Size]; bool _dirty = true;
            public PartTable() { _tex = new Texture2D(Size, 1, TextureFormat.R8, false, true) { name = "QYPartTex", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; }
            public bool Dead(int ix) { return ix > 0 && ix < Size && _buf[ix] != 0; }
            /// <summary>登记部件 ix 的状态(0 号保留给「不属于任何部件」的几何, 永远不毁)。</summary>
            public void Set(int ix, bool dead) { if (ix <= 0 || ix >= Size) return; byte v = dead ? (byte)255 : (byte)0; if (_buf[ix] != v) { _buf[ix] = v; _dirty = true; } }
            /// <summary>有改动就上传, 并设为全局贴图(每帧调一次即可)。</summary>
            public void Apply() { if (_dirty) { _tex.LoadRawTextureData(_buf); _tex.Apply(false, false); _dirty = false; } Shader.SetGlobalTexture("_QYPartTex", _tex); }
            public void Dispose() { if (_tex != null) UnityEngine.Object.Destroy(_tex); }
        }
    }
}
