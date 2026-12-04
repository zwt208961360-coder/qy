using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Qingyun.Game
{
    /// <summary>
    /// 青云山门(场景 "plaza")的纯代码建模: Tools/WebLab/shanmen.js 的逐函数移植(函数名/参数/数值照搬, 注释标出对应的 JS 函数)。
    /// 先在 web 空间(右手系, x 右 y 上, 北 = -z, 与 Sim 坐标同义)里拼几何, 最后按材质键合并成少数几个 Mesh, 统一换到 Unity 空间:
    /// Unity = (x, y, -z)(同 Town.cs 的 P()), 镜像后三角形绕序翻转。花纹全在 Qingyun/Surf 着色器(QYSurf.shader, 即 JS 的 qySurf)里, 按 web 空间世界坐标取样。
    /// 玩法不变: 半径 44 米圆台顶面 y=0; 八根华表正好立在 ArenaEnv.Make("plaza") 的八个圆柱碰撞上。网格建一次后静态缓存。
    /// </summary>
    public static class ShanmenModel
    {
        // ---------------- 几何容器(web 空间) ----------------
        class Geo { public List<Vector3> V = new List<Vector3>(); public List<Vector3> N = new List<Vector3>(); public List<Vector2> UV = new List<Vector2>(); public List<int> T = new List<int>(); public bool UvM; public List<Vector3[]> Hips; }
        class Part { public List<Vector3> V = new List<Vector3>(); public List<Vector3> N = new List<Vector3>(); public List<Vector2> UV = new List<Vector2>(); public List<int> T = new List<int>(); }

        static Dictionary<string, Part> _parts; static bool _xf; static Matrix4x4 _xfM; static float _xfS;
        static Dictionary<string, Mesh> _meshes; static Mesh _sea, _mist; static Texture2D _plaqueTex;

        // ---------------- 数学(JS: fr / lerp / sstep / h2 / n2 / fbm2 / rnd) ----------------
        static double Fr(double x) { return x - Math.Floor(x); }
        static double Lerp(double a, double b, double t) { return a + (b - a) * t; }
        static float Lerpf(float a, float b, float t) { return a + (b - a) * t; }
        static double SStep(double a, double b, double x) { double t = Math.Min(1, Math.Max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t); }
        static double H2(double x, double y) { return Fr(Math.Sin(x * 127.1 + y * 311.7) * 43758.5453); }
        static double N2(double x, double y)
        {
            double ix = Math.Floor(x), iy = Math.Floor(y), fx = x - ix, fy = y - iy; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Lerp(Lerp(H2(ix, iy), H2(ix + 1, iy), fx), Lerp(H2(ix, iy + 1), H2(ix + 1, iy + 1), fx), fy);
        }
        static double Fbm2(double x, double y) { return N2(x, y) * .5 + N2(x * 2.03 + 7.1, y * 2.03 + 3.3) * .25 + N2(x * 4.1 + 13.7, y * 4.1 + 1.9) * .125 + N2(x * 8.3 + 3.3, y * 8.3 + 5.1) * .0625; }
        static long _seed = 7;
        static float Rnd() { _seed = (_seed * 16807) % 2147483647; return (float)(_seed / 2147483647.0); }      // JS rnd(): Lehmer, seed = 7
        static int JsRound(double v) { return (int)Math.Floor(v + 0.5); }
        const float PI = Mathf.PI;

        // ---------------- 变换(three.js 右手系矩阵, Euler 'YXZ' = Ry * Rx * Rz) ----------------
        static Matrix4x4 RotX(float a) { float c = Mathf.Cos(a), s = Mathf.Sin(a); var m = Matrix4x4.identity; m.m11 = c; m.m12 = -s; m.m21 = s; m.m22 = c; return m; }
        static Matrix4x4 RotY(float a) { float c = Mathf.Cos(a), s = Mathf.Sin(a); var m = Matrix4x4.identity; m.m00 = c; m.m02 = s; m.m20 = -s; m.m22 = c; return m; }
        static Matrix4x4 RotZ(float a) { float c = Mathf.Cos(a), s = Mathf.Sin(a); var m = Matrix4x4.identity; m.m00 = c; m.m01 = -s; m.m10 = s; m.m11 = c; return m; }
        static Matrix4x4 Euler(float rx, float ry, float rz) { return RotY(ry) * RotX(rx) * RotZ(rz); }
        static void Apply(Geo g, Matrix4x4 m) { for (int i = 0; i < g.V.Count; i++) { g.V[i] = m.MultiplyPoint3x4(g.V[i]); g.N[i] = m.MultiplyVector(g.N[i]).normalized; } }

        /// <summary>JS put(): 本地旋转(YXZ) + 平移; scaled() 里再乘整体放大, 米制 uv(uvM)跟着乘 S。</summary>
        static Geo Put(string key, Geo g, float x = 0, float y = 0, float z = 0, float ry = 0, float rx = 0, float rz = 0)
        {
            var m = Matrix4x4.Translate(new Vector3(x, y, z)) * Euler(rx, ry, rz);
            if (_xf) m = _xfM * m;
            AddTo(key, g, m, _xf && g.UvM ? _xfS : 1f); return g;
        }
        static void AddTo(string key, Geo g, Matrix4x4 m, float uvS)
        {
            if (!_parts.TryGetValue(key, out var p)) { p = new Part(); _parts[key] = p; }
            int b = p.V.Count;
            for (int i = 0; i < g.V.Count; i++) { p.V.Add(m.MultiplyPoint3x4(g.V[i])); p.N.Add(m.MultiplyVector(g.N[i]).normalized); p.UV.Add(g.UV[i] * uvS); }
            for (int i = 0; i < g.T.Count; i++) p.T.Add(g.T[i] + b);
        }
        /// <summary>JS scaled(): 在 fn 里按原点建模, 放大 S 倍后移到 (x,y,z)。</summary>
        static void Scaled(float S, float x, float y, float z, Action fn) { _xfM = Matrix4x4.Translate(new Vector3(x, y, z)) * Matrix4x4.Scale(new Vector3(S, S, S)); _xfS = S; _xf = true; fn(); _xf = false; }
        /// <summary>JS limb(): 两点之间的一段圆台(树干/枝)。不受 scaled 影响(同 JS)。</summary>
        static void Limb(string key, Vector3 A, Vector3 B, float ra, float rb, int seg = 6)
        {
            var d = B - A; float len = d.magnitude; if (len < 1e-5f) return;
            var g = Cyl(rb, ra, len, seg);
            AddTo(key, g, Matrix4x4.Translate((A + B) * .5f) * Matrix4x4.Rotate(Quaternion.FromToRotation(Vector3.up, d / len)), 1f);
        }

        // ---------------- three.js 几何体的移植(顶点顺序同 three, 法线 = 面法线按顶点累加, 接缝列焊合) ----------------
        static void Normals(Geo g)
        {
            var n = new Vector3[g.V.Count];
            for (int i = 0; i < g.T.Count; i += 3) { int a = g.T[i], b = g.T[i + 1], c = g.T[i + 2]; var f = Vector3.Cross(g.V[b] - g.V[a], g.V[c] - g.V[a]); n[a] += f; n[b] += f; n[c] += f; }
            g.N.Clear(); for (int i = 0; i < n.Length; i++) g.N.Add(n[i].sqrMagnitude > 1e-20f ? n[i].normalized : Vector3.up);
        }
        /// <summary>网格(rows × (cols+1))首末两列在同一位置(圆周接缝): 法线取平均, 免得柱子上一道竖缝。</summary>
        static void WeldSeam(Geo g, int start, int rows, int cols)
        {
            for (int r = 0; r < rows; r++) { int a = start + r * (cols + 1), b = a + cols; var n = (g.N[a] + g.N[b]); n = n.sqrMagnitude > 1e-12f ? n.normalized : g.N[a]; g.N[a] = n; g.N[b] = n; }
        }
        static void Quad(Geo g, Vector3 c, Vector3 u, Vector3 v)
        {
            int b = g.V.Count; g.V.Add(c - u - v); g.V.Add(c + u - v); g.V.Add(c + u + v); g.V.Add(c - u + v);
            g.UV.Add(new Vector2(0, 0)); g.UV.Add(new Vector2(1, 0)); g.UV.Add(new Vector2(1, 1)); g.UV.Add(new Vector2(0, 1));
            g.T.Add(b); g.T.Add(b + 1); g.T.Add(b + 2); g.T.Add(b); g.T.Add(b + 2); g.T.Add(b + 3);
        }
        /// <summary>JS box() = THREE.BoxGeometry(w, h, d)。</summary>
        static Geo Box(float w, float h, float d)
        {
            var g = new Geo(); float a = w / 2, b = h / 2, c = d / 2;
            Quad(g, new Vector3(a, 0, 0), new Vector3(0, 0, -c), new Vector3(0, b, 0)); Quad(g, new Vector3(-a, 0, 0), new Vector3(0, 0, c), new Vector3(0, b, 0));
            Quad(g, new Vector3(0, b, 0), new Vector3(a, 0, 0), new Vector3(0, 0, -c)); Quad(g, new Vector3(0, -b, 0), new Vector3(a, 0, 0), new Vector3(0, 0, c));
            Quad(g, new Vector3(0, 0, c), new Vector3(a, 0, 0), new Vector3(0, b, 0)); Quad(g, new Vector3(0, 0, -c), new Vector3(-a, 0, 0), new Vector3(0, b, 0));
            Normals(g); return g;
        }
        /// <summary>JS cyl(r1, r2, h, seg) = THREE.CylinderGeometry(radiusTop, radiusBottom, height, radialSegments, heightSegments, openEnded)。</summary>
        static Geo Cyl(float rT, float rB, float h, int seg = 18, int hs = 1, bool open = false)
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
        static Geo Lathe(float[,] pts, int seg = 24)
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
        static Geo Ball(float r, int ws = 10, int hs = 8, bool normals = true)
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
        static void BallNormals(Geo g, int ws, int hs) { Normals(g); WeldSeam(g, 0, hs + 1, ws); }
        /// <summary>THREE.CircleGeometry(r, seg)(xy 平面)。</summary>
        static Geo Circle(float r, int seg)
        {
            var g = new Geo(); g.V.Add(Vector3.zero); g.UV.Add(new Vector2(.5f, .5f));
            for (int s = 0; s <= seg; s++) { float a = s / (float)seg * PI * 2; g.V.Add(new Vector3(r * Mathf.Cos(a), r * Mathf.Sin(a), 0)); g.UV.Add(new Vector2((Mathf.Cos(a) + 1) / 2, (Mathf.Sin(a) + 1) / 2)); }
            for (int i = 1; i <= seg; i++) { g.T.Add(i); g.T.Add(i + 1); g.T.Add(0); }
            Normals(g); return g;
        }
        /// <summary>THREE.PlaneGeometry(w, h, ws, hs)(xy 平面, 朝 +z)。</summary>
        static Geo Plane(float w, float h, int ws = 1, int hs = 1)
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
        static Geo Tube(Vector3[] pts, int tub, float rad, int radial)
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
        static Geo HipRoof(float Wd, float D, float Hh, float L, float lift = .5f, float k = 1.9f, int nu = 24, int nv = 10)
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
        static void RoofAt(float x, float y, float z, float Wd, float D, float Hh, float L, float lift)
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
        static void Dougong(float x0, float x1, float y, float z)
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
        /// <summary>JS pailou(): 四柱三间三楼牌楼, 立在 (0,y0,z0), 面朝 +z。</summary>
        static void Pailou(float y0, float z0)
        {
            float[] cx = { 3.3f, 8.0f };
            foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 2; i++)
            {
                float x = s * cx[i], hCol = i == 0 ? 8.8f : 7.1f;
                Put("wood", Cyl(.3f, .33f, hCol, 20), x, y0 + hCol / 2, z0);
                Put("stone", Box(1.15f, 2.0f, 1.5f), x, y0 + 1.0f, z0); Put("stone", Box(1.3f, .3f, 1.7f), x, y0 + .15f, z0); Put("iron", Box(1.19f, .1f, 1.54f), x, y0 + 1.5f, z0); Put("iron", Box(1.19f, .1f, 1.54f), x, y0 + .7f, z0);
                foreach (int f in new[] { -1, 1 }) { Put("stone", Box(.7f, .5f, .9f), x, y0 + .25f, z0 + f * 1.15f); Put("stone", Cyl(.52f, .52f, .36f, 24), x, y0 + .98f, z0 + f * 1.12f, 0, 0, PI / 2); Put("stone", Cyl(.2f, .2f, .44f, 16), x, y0 + .98f, z0 + f * 1.12f, 0, 0, PI / 2); }
            }
            Func<float, float, float, bool, float> bay = (xa, xb, yb, top) =>
            {
                float w = xb - xa, xm = (xa + xb) / 2;
                Put("paintG", Box(w, .5f, .42f), xm, y0 + yb, z0); Put("gold", Box(w - .7f, .06f, .46f), xm, y0 + yb - .16f, z0);
                Put("paintB", Box(w - .6f, top ? 1.3f : .9f, .14f), xm, y0 + yb + (top ? .9f : .7f), z0);
                int nz = JsRound(w / 1.1); for (int i = 1; i < nz; i++) Put("wood", Box(.16f, top ? 1.3f : .9f, .2f), xa + w * i / nz, y0 + yb + (top ? .9f : .7f), z0);
                float yb2 = yb + (top ? 1.9f : 1.5f);
                Put("paintG", Box(w, .66f, .5f), xm, y0 + yb2, z0); Put("gold", Box(w - .7f, .06f, .54f), xm, y0 + yb2 + .2f, z0); Put("gold", Box(w - .7f, .06f, .54f), xm, y0 + yb2 - .2f, z0);
                Put("paintB", Box(w + .6f, .2f, .74f), xm, y0 + yb2 + .43f, z0);
                Dougong(xa - .1f, xb + .1f, y0 + yb2 + .53f, z0);
                return yb2 + .53f + .66f;
            };
            float yc = bay(-3.3f, 3.3f, 6.5f, true); RoofAt(0, y0 + yc, z0, 9.4f, 3.8f, 1.75f, 5.6f, .55f);
            foreach (int s in new[] { -1, 1 }) { float ys = bay(s > 0 ? 3.3f : -8.0f, s > 0 ? 8.0f : -3.3f, 5.1f, false); RoofAt(s * 5.9f, y0 + ys, z0, 7.0f, 3.3f, 1.35f, 3.8f, .5f); }
            foreach (int f in new[] { -1, 1 }) { Put("plaque", Plane(2.7f, 1.25f), 0, y0 + 7.42f, z0 + f * .14f, f < 0 ? PI : 0, .1f); Put("gold", Box(2.9f, 1.45f, .06f), 0, y0 + 7.42f, z0 + f * .1f, 0, f * .1f); }
        }
        static readonly float[,] Baluster = { { 0, 0 }, { .13f, .02f }, { .15f, .1f }, { .1f, .2f }, { .13f, .26f }, { .07f, .36f }, { 0, .4f } };
        /// <summary>JS balustrade(): 望柱 + 栏板一段, 从 A 到 B(水平), y 为地面。</summary>
        static void Balustrade(float ax, float az, float bx, float bz, float y)
        {
            float dx = bx - ax, dz = bz - az, len = Mathf.Sqrt(dx * dx + dz * dz), ry = Mathf.Atan2(-dz, dx), mx = (ax + bx) / 2, mz = (az + bz) / 2;
            Put("stone", Box(.24f, 1.25f, .24f), ax, y + .625f, az, ry); Put("stone", Lathe(Baluster, 10), ax, y + 1.25f, az);
            Put("stone", Box(len - .24f, .16f, .3f), mx, y + .08f, mz, ry); Put("stone", Box(len - .24f, .5f, .08f), mx, y + .45f, mz, ry); Put("stone", Box(len - .24f, .1f, .14f), mx, y + 1.0f, mz, ry);
            Put("stone", Box(len - .24f, .07f, .13f), mx, y + .7f, mz, ry); Put("stone", Box(len - .5f, .26f, .12f), mx, y + .43f, mz, ry);
            foreach (float t in new[] { .25f, .5f, .75f }) Put("stone", Cyl(.05f, .07f, .24f, 8), Lerpf(ax, bx, t), y + .83f, Lerpf(az, bz, t));
        }
        /// <summary>JS lantern(): 石灯。</summary>
        static void Lantern(float x, float z, float y = 0)
        {
            Put("stone", Box(.72f, .24f, .72f), x, y + .12f, z); Put("stone", Cyl(.15f, .19f, 1.1f, 8), x, y + .79f, z); Put("stone", Box(.62f, .12f, .62f), x, y + 1.4f, z);
            Put("stone", Box(.44f, .44f, .44f), x, y + 1.68f, z); Put("glow", Box(.3f, .26f, .46f), x, y + 1.68f, z); Put("glow", Box(.46f, .26f, .3f), x, y + 1.68f, z);
            Put("stone", Cyl(0, .56f, .4f, 4), x, y + 2.1f, z, PI / 4); Put("stone", Ball(.09f, 8, 6), x, y + 2.34f, z);
        }
        /// <summary>JS pine(): 黄山松式 —— 弯干 + 平展的枝 + 扁平松针团(底平顶圆)。离圆台中心 110 米外用简化松针团。</summary>
        static void Pine(float x, float y, float z, float hgt)
        {
            float lean = Rnd() * 6.28f, bend = .08f + Rnd() * .22f, r0 = .12f + hgt * .022f; const int segs = 6; bool near = Mathf.Sqrt(x * x + z * z) < 110;
            var P = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++) { float t = i / (float)segs; P[i] = new Vector3(x + Mathf.Cos(lean) * bend * hgt * t * t, y + hgt * t, z + Mathf.Sin(lean) * bend * hgt * t * t); }
            for (int i = 0; i < segs; i++) Limb("bark", P[i], P[i + 1], r0 * (1 - .78f * i / segs), r0 * (1 - .78f * (i + 1) / segs), 7);
            Action<float, float, float, float, float, float, float> pad = (cx, cy, cz, rx, ry, rz, yaw) =>
            {
                if (!near)
                {
                    var g = Ball(1, 9, 6, false);
                    for (int i = 0; i < g.V.Count; i++) { var v = g.V[i]; float f = .72f + .56f * (float)N2(v.x * 2.1 + cx, v.z * 2.1 + cz + v.y * 1.3); g.V[i] = new Vector3(v.x * f * rx, (v.y < 0 ? v.y * .3f : v.y) * f * ry * .8f, v.z * f * rz); }
                    BallNormals(g, 9, 6); Put("needle", g, cx, cy, cz, yaw); return;
                }
                int nL = 9 + (int)Math.Floor(Rnd() * 6); float cy_ = Mathf.Cos(yaw), sy_ = Mathf.Sin(yaw);
                for (int q = 0; q < nL; q++)
                {
                    float a = Rnd() * 6.2831853f, rr = Mathf.Sqrt(Rnd()) * .8f, lx = Mathf.Cos(a) * rr * rx, lz = Mathf.Sin(a) * rr * rz, ly = (Rnd() * .5f) * ry * (1 - rr * rr * .7f), sz = (.26f + Rnd() * .24f) * Mathf.Max(rx, rz) * (1.05f - rr * .45f);
                    var g = Ball(1, 7, 5, false);
                    for (int i = 0; i < g.V.Count; i++) { var v = g.V[i]; float f = .78f + .44f * (float)N2(v.x * 2.6 + cx + q, v.z * 2.6 + cz + v.y * 1.7); g.V[i] = new Vector3(v.x * f * sz, (v.y < 0 ? v.y * .22f : v.y * .42f) * f * sz, v.z * f * sz); }
                    BallNormals(g, 7, 5); Put("needle", g, cx + lx * cy_ + lz * sy_, cy + ly, cz - lx * sy_ + lz * cy_, Rnd() * 3);
                }
            };
            int tiers = 5 + (int)Math.Floor(Rnd() * 4);
            for (int k = 0; k < tiers; k++)
            {
                float t = .42f + .55f * k / (tiers - 1); int i = Math.Min(segs - 1, (int)Math.Floor(t * segs)); float f = t * segs - i; var b = Vector3.Lerp(P[i], P[i + 1], f);
                float a = lean + k * 2.4f + Rnd() * 1.2f, L = hgt * (.46f - .3f * t) * (.7f + Rnd() * .6f); var e = new Vector3(b.x + Mathf.Cos(a) * L, 0, b.z + Mathf.Sin(a) * L); e.y = b.y + L * (.12f + Rnd() * .12f);
                // JS 数组字面量从左到右求值: e[1] 的 rnd() 在 e[0] 之后、e[2] 之前, e[0]/e[2] 不含 rnd, 顺序等价
                Limb("bark", b, e, r0 * .32f * (1.2f - t), r0 * .1f, 5);
                pad(e.x, e.y + L * .08f, e.z, L * .78f, L * .3f, L * .6f, -a); if (Rnd() < .6f) pad(Lerpf(b.x, e.x, .5f), Lerpf(b.y, e.y, .5f) + L * .1f, Lerpf(b.z, e.z, .5f), L * .5f, L * .24f, L * .42f, -a + .6f);
            }
            var T = P[segs]; pad(T.x, T.y, T.z, hgt * .2f, hgt * .1f, hgt * .18f, Rnd() * 3);
        }
        /// <summary>JS huabiao(): 华表式石柱, 总高约 9 米, 底座半径不超过 1.1 米(游戏里的碰撞)。</summary>
        static void Huabiao(float x, float z)
        {
            Put("stone", Box(1.9f, .45f, 1.9f), x, .225f, z); Put("stone", Box(1.6f, .3f, 1.6f), x, .6f, z); Put("stone", Cyl(.62f, .78f, .5f, 8), x, 1.0f, z); Put("stone", Cyl(.44f, .54f, 6.4f, 16), x, 4.45f, z);
            Put("stone", Box(2.4f, .44f, .2f), x, 6.9f, z, Mathf.Atan2(x, z + 8)); Put("stone", Cyl(.7f, .46f, .32f, 16), x, 7.8f, z); Put("stone", Lathe(new float[,] { { 0, 0 }, { .34f, .05f }, { .4f, .34f }, { .22f, .62f }, { .1f, .86f }, { 0, 1.0f } }, 12), x, 7.96f, z);
        }

        // ---------------- 地形: JS hT() ----------------
        const double ZS = -4.6;      // 北侧建筑整体北移: 踏跺从圆台外沿(z=-44.6)起步
        const double S2z0 = -80.5 + ZS, S2rise = .15, S2run = .35; const int S2n = 170;
        static double Stair2Y(double z) { return 4.5 + Math.Min(S2n * S2rise, Math.Max(0, (S2z0 - z) / S2run * S2rise)); }
        public static double HT(double x, double z)
        {
            double r = Math.Sqrt(x * x + z * z), ax = Math.Abs(x), n = Fbm2(x * .01, z * .01);
            double rid = 1 - Math.Abs(2 * Fbm2(x * .022 + 9, z * .022 + 4) - 1), rid2 = 1 - Math.Abs(2 * Fbm2(x * .07 + 3, z * .07 + 8) - 1);
            double north = SStep(-50, -260, z) * SStep(-470, -330, z), fall = SStep(47, 88, r) * (1 - SStep(-25, -95, z));
            double wx = x + 34 * Fbm2(x * .008 + 5, z * .008), wz = z + 34 * Fbm2(x * .008, z * .008 + 7);
            double crag = Math.Pow(1 - Math.Abs(2 * Fbm2(wx * .03, wz * .03) - 1), 2.2), summit = .55 + .9 * Fbm2(x * .006 + 1, z * .006 + 2);
            double h = -4 + north * 175 * summit * (.45 + .55 * SStep(0, 130, ax)) - fall * 90 + (n - .5) * 34 * (.15 + north + fall * .5) + rid * 14 * (north + fall * .7) + rid2 * 4.5 * (north + fall)
                + crag * (north * 58 + fall * 20) + Fbm2(wx * .1 + 2, wz * .1 + 6) * 8 * (north + fall);
            { double band = 24, q = h / band, f = q - Math.Floor(q); h = Lerp(h, (Math.Floor(q) + SStep(.38, .62, f)) * band, .72 * Math.Max(north, fall * .8)); }
            h = Lerp(h, -1.0, SStep(53, 46, r));
            double zz = z - ZS;
            if (zz < -49 && zz > -84) h = Lerp(h, 4.2, SStep(37, 31, ax) * SStep(-49, -51, zz) * SStep(-84, -81, zz));
            if (zz < -80 && zz > -142) h = Lerp(h, Stair2Y(z) - .5, SStep(12, 6, ax));
            if (zz < -138 && zz > -172) h = Lerp(h, 29.6, SStep(26, 19, ax) * SStep(-138, -141, zz) * SStep(-172, -167, zz));
            return h;
        }

        // ================= 搭场景(JS "搭场景" 一节, 顺序照搬: rnd 的消耗顺序决定松树/远峰的位置) =================
        static void BuildParts()
        {
            _parts = new Dictionary<string, Part>(); _seed = 7; _xf = false;
            const float R = 44; float zs = (float)ZS;
            // 广场: 圆台 R=44, 台帮条石, 台面环形铺地
            { var top = Circle(R, 128); Apply(top, RotX(-PI / 2)); Put("paving", top, 0, 0, 0);
              var wall = Cyl(R, R + .5f, 5, 128, 1, true); for (int i = 0; i < wall.UV.Count; i++) wall.UV[i] = new Vector2(wall.UV[i].x * 2 * PI * R, wall.UV[i].y * 5); Put("wallUv", wall, 0, -2.5f, 0);
              var lip = Cyl(R + .18f, R + .18f, .22f, 128, 1, true); Put("stone", lip, 0, -.13f, 0); }
            // 栏杆: 沿圆周每 2.4 米一根望柱, 南北各留口
            { float rr = R - .5f; int N = JsRound(2 * Math.PI * rr / 2.4);
              for (int i = 0; i < N; i++)
              {
                  float a0 = i / (float)N * 6.2831853f, a1 = (i + 1) / (float)N * 6.2831853f, ax = Mathf.Cos(a0) * rr, az = Mathf.Sin(a0) * rr, bx = Mathf.Cos(a1) * rr, bz = Mathf.Sin(a1) * rr;
                  if ((az > 0 && Mathf.Abs(ax) < 7.2f && Mathf.Abs(bx) < 7.2f) || (az < 0 && Mathf.Abs(ax) < 11.8f && Mathf.Abs(bx) < 11.8f)) continue; Balustrade(ax, az, bx, bz, 0);
              } }
            // 北踏跺(30 级)上二台, 垂带 + 栏
            { for (int i = 0; i < 30; i++) Put("step", Box(20, (i + 1) * .15f, .35f), 0, (i + 1) * .075f, -40 + zs - i * .35f - .175f);
              Put("step", Box(21.6f, .5f, 3.4f), 0, -.26f, -43.2f);
              float ang = Mathf.Atan2(4.5f, 10.5f), len = Mathf.Sqrt(4.5f * 4.5f + 10.5f * 10.5f);
              foreach (int s in new[] { -1, 1 })
              {
                  Put("stone", Box(.8f, .55f, len + .3f), s * 10.4f, 2.3f, -45.25f + zs, 0, ang); Put("stone", Box(.16f, .12f, len), s * 10.4f, 3.45f, -45.25f + zs, 0, ang);
                  for (int k = 0; k <= 5; k++) { float t = k / 5f; Put("stone", Box(.24f, 1.3f, .24f), s * 10.4f, t * 4.5f + .85f, -40 + zs - t * 10.5f); Put("stone", Lathe(Baluster, 10), s * 10.4f, t * 4.5f + 1.5f, -40 + zs - t * 10.5f); }
              } }
            // 二台(64×30) + 须弥座 + 牌楼
            Put("terrace", Box(64, 5.5f, 30), 0, 1.75f, -65.5f + zs); Put("stone", Box(64.5f, .24f, 30.5f), 0, 4.4f, -65.5f + zs); Put("stone", Box(64.24f, .16f, 30.24f), 0, 4.2f, -65.5f + zs); Put("stone", Box(64.5f, .5f, 30.5f), 0, -.6f, -65.5f + zs);
            foreach (int s in new[] { -1, 1 })
            {
                float zb = -50.9f + zs; for (int k = 0; k < 8; k++) Balustrade(s * (11.2f + k * 2.6f), zb, s * (11.2f + (k + 1) * 2.6f), zb, 4.5f); for (int k = 0; k < 12; k++) Balustrade(s * 32, zb - k * 2.45f, s * 32, zb - (k + 1) * 2.45f, 4.5f);
                Balustrade(s * 11.75f, -41.9f, s * 10.4f, -44.5f, 0);
            }
            Scaled(1.6f, 0, 4.5f, -59 + zs, () => Pailou(0, 0));
            // 上山长阶 + 远处大殿
            for (int i = 0; i < S2n; i++) Put("step", Box(10, .34f, .36f), 0, 4.5f + (i + 1) * .15f - .17f, (float)S2z0 - i * .35f - .175f);
            { float y = 30, z = -154 + zs; Put("terrace", Box(34, 2.2f, 20), 0, y - .1f, z); Put("wallRed", Box(26, 6.2f, 11), 0, y + 4.1f, z - .5f);
              for (int i = 0; i < 8; i++) foreach (int f in new[] { 1, -1 }) Put("wood", Cyl(.36f, .4f, 6.4f, 16), -12.6f + i * 3.6f, y + 4.2f, z + f * 7.2f);
              Put("paintG", Box(27.5f, .8f, .5f), 0, y + 7.0f, z + 7.2f); Put("paintG", Box(27.5f, .8f, .5f), 0, y + 7.0f, z - 7.2f); RoofAt(0, y + 7.5f, z, 33, 20, 5.6f, 19, 1.3f); }
            // 石灯、香炉、华表、下山踏跺
            foreach (float z in new[] { -32f, -22f, -12f, 12f, 22f, 32f }) foreach (int s in new[] { -1, 1 }) Lantern(s * 3.5f, z);
            { float z = -14; Put("stone", Cyl(1.7f, 1.85f, .5f, 32), 0, .25f, z); Put("stone", Cyl(1.3f, 1.5f, .3f, 32), 0, .65f, z);
              Put("bronze", Lathe(new float[,] { { 0, .55f }, { .55f, .6f }, { .95f, .95f }, { 1.05f, 1.4f }, { .98f, 1.8f }, { .86f, 1.95f }, { .98f, 2.02f }, { 1.02f, 2.12f }, { .9f, 2.14f }, { .86f, 2.02f } }, 32), 0, .55f, z);
              for (int i = 0; i < 3; i++) { float a = i * 2.094f + .5f; Put("bronze", Cyl(.16f, .1f, .75f, 10), Mathf.Cos(a) * .7f, 1.1f, z + Mathf.Sin(a) * .7f); }
              foreach (int s in new[] { -1, 1 }) Put("bronze", Box(.12f, .5f, .34f), s * 1.0f, 2.85f, z); }
            for (int i = 0; i < 8; i++) { float a = i * PI / 4 + .2f; Huabiao(Mathf.Cos(a) * 30, Mathf.Sin(a) * 30 - 8); }      // 位置同 ArenaEnv.Make("plaza") 的八根柱
            for (int i = 0; i < 60; i++) Put("step", Box(13, .34f, .36f), 0, -(i + 1) * .15f + .01f, 43.9f + i * .35f);
            // 山体: 780 米见方, 380 段
            { const float S = 780; const int seg = 380; var g = Plane(S, S, seg, seg); Apply(g, RotX(-PI / 2));
              for (int i = 0; i < g.V.Count; i++) { var v = g.V[i]; g.V[i] = new Vector3(v.x, (float)HT(v.x, v.z - 110), v.z - 110); }
              Normals(g); Put("rock", g); }
            // 远峰: 一圈石峰(石林式), 每座 = 主峰 + 两三根贴着的副峰
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * 6.2831853f + Rnd() * .25f, d = 420 + Rnd() * 520, H0 = 240 + Rnd() * 280, R0 = 110 + Rnd() * 110, cx = Mathf.Cos(a) * d, cz = Mathf.Sin(a) * d - 60; int nSub = 2 + (int)Math.Floor(Rnd() * 3);
                for (int j = 0; j <= nSub; j++)
                {
                    float sc = j == 0 ? 1 : .35f + Rnd() * .4f, hgt = H0 * (j == 0 ? 1 : .55f + Rnd() * .35f), rb = R0 * sc, oa = Rnd() * 6.28f, od = j == 0 ? 0 : R0 * (.45f + Rnd() * .3f);
                    var g = Cyl(1, 1, 1, 40, 30, true); float lx = (Rnd() - .5f) * .5f, lz = (Rnd() - .5f) * .5f, sd = i * 7.3f + j * 3.1f;
                    for (int k = 0; k < g.V.Count; k++)
                    {
                        var p = g.V[k]; double an = Math.Atan2(p.z, p.x), t0 = p.y + .5, ca = Math.Cos(an), sa = Math.Sin(an);
                        double t = Math.Min(1, t0 * (.82 + .36 * Fbm2(ca * 1.3 + sd, sa * 1.3))), st = Lerp(t, (Math.Floor(t * 5) + SStep(.3, .7, t * 5 - Math.Floor(t * 5))) / 5, .5);
                        double rad = rb * (.07 + .93 * Math.Pow(1 - st, 1.25)) * (.5 + .95 * Fbm2(ca * 2.2 + sd, sa * 2.2 + t * 3.4)) * (1 + .16 * Math.Sin(an * 5 + sd) + .08 * Math.Sin(an * 13 + t * 9));
                        g.V[k] = new Vector3((float)(ca * rad + lx * t * rb), (float)((t - .5) * hgt), (float)(sa * rad + lz * t * rb));
                    }
                    Normals(g); WeldSeam(g, 0, 31, 40); Put("rock", g, cx + Mathf.Cos(oa) * od, hgt / 2 - 130, cz + Mathf.Sin(oa) * od);
                }
            }
            // 松: 只长在山坡和崖边, 不长在石台上
            { int n = 0; for (int k = 0; k < 20000 && n < 280; k++)
              {
                  float x = (Rnd() - .5f) * 360, z = -260 + Rnd() * 330, r = Mathf.Sqrt(x * x + z * z), ax = Mathf.Abs(x);
                  float zz = z - zs; if (r < 49 || (ax < 35 && zz < -40 && zz > -86) || (ax < 13 && zz < -80 && zz > -144) || (ax < 28 && zz < -136 && zz > -176)) continue;
                  double y = HT(x, z), sl = Math.Sqrt(Math.Pow(HT(x + 1, z) - HT(x - 1, z), 2) + Math.Pow(HT(x, z + 1) - HT(x, z - 1), 2)); if (y < -30 || sl > 1.3) continue;
                  float py = (float)Math.Min(Math.Min(Math.Min(y, HT(x + 1.5, z)), Math.Min(HT(x - 1.5, z), HT(x, z + 1.5))), HT(x, z - 1.5)) - .4f;
                  Pine(x, py, z, 5 + Rnd() * Rnd() * 14); n++;
              } }
            foreach (var w in new[] { new Vector3(-50.5f, 10, 15), new Vector3(51, -12, 13), new Vector3(-49, -27, 11), new Vector3(47.5f, 22, 12) }) Pine(w.x, (float)Math.Min(HT(w.x, w.y), -1) - .5f, w.y, w.z);      // 崖边的迎客松
        }

        /// <summary>web 空间 → Unity: z 取反, 三角形绕序翻转。</summary>
        static Mesh ToMesh(string name, List<Vector3> V, List<Vector3> N, List<Vector2> UV, List<int> T)
        {
            var v = new List<Vector3>(V.Count); var n = new List<Vector3>(N.Count);
            for (int i = 0; i < V.Count; i++) { v.Add(new Vector3(V[i].x, V[i].y, -V[i].z)); n.Add(new Vector3(N[i].x, N[i].y, -N[i].z)); }
            var t = new int[T.Count]; for (int i = 0; i < T.Count; i += 3) { t[i] = T[i]; t[i + 1] = T[i + 2]; t[i + 2] = T[i + 1]; }
            var m = new Mesh { name = "shanmen_" + name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, UV); m.SetTriangles(t, 0, true); m.UploadMeshData(true); return m;
        }

        static void EnsureMeshes()
        {
            bool ok = _meshes != null && _sea != null && _mist != null; if (ok) foreach (var kv in _meshes) if (kv.Value == null) { ok = false; break; }
            if (ok) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            BuildParts(); _meshes = new Dictionary<string, Mesh>(); int nv = 0;
            foreach (var kv in _parts) { _meshes[kv.Key] = ToMesh(kv.Key, kv.Value.V, kv.Value.N, kv.Value.UV, kv.Value.T); nv += kv.Value.V.Count; }
            _parts = null;
            // 云海: JS sea = PlaneGeometry(5000, 5000, 220, 220).rotateX(-π/2), y = -42(起伏在着色器里)
            { var g = Plane(5000, 5000, 220, 220); Apply(g, RotX(-PI / 2)); _sea = ToMesh("sea", g.V, g.N, g.UV, g.T); }
            // 山岚: 六片横在山腰的薄云带(JS mistMat 那几片)
            {
                var all = new Geo();
                foreach (var q in new[] { new[] { -40f, 22, -105, 420, 50 }, new[] { 60f, 52, -170, 520, 70 }, new[] { -80f, 86, -250, 640, 90 }, new[] { 0f, -18, 95, 700, 60 }, new[] { 170f, 4, -40, 300, 60 }, new[] { -170f, 0, -30, 300, 60 } })
                {
                    var g = Plane(q[3], q[4]); Apply(g, Matrix4x4.Translate(new Vector3(q[0], q[1], q[2])) * RotY(Mathf.Abs(q[0]) > 150 ? PI / 2 : 0));
                    int b = all.V.Count; all.V.AddRange(g.V); all.N.AddRange(g.N); all.UV.AddRange(g.UV); foreach (var i in g.T) all.T.Add(i + b);
                }
                _mist = ToMesh("mist", all.V, all.N, all.UV, all.T);
            }
            Debug.Log("[ShanmenModel] parts=" + _meshes.Count + " verts=" + nv + " in " + sw.ElapsedMilliseconds + "ms");
        }

        // ---------------- 材质表(JS 的 M): kind, 底色(sRGB hex), blk, bump, 双面 ----------------
        struct MatDef { public int Kind; public int Hex; public Vector2 Blk; public float Bump; public bool Two; public MatDef(int k, int h, float bx = 1.2f, float by = .4f, float bump = 1.5f, bool two = false) { Kind = k; Hex = h; Blk = new Vector2(bx, by); Bump = bump; Two = two; } }
        static readonly Dictionary<string, MatDef> M = new Dictionary<string, MatDef>
        {
            ["paving"] = new MatDef(1, 0x8c867d), ["wallUv"] = new MatDef(8, 0x736f68, 1.3f, .5f, 2), ["terrace"] = new MatDef(2, 0x76726b, 1.2f, .55f, 2),
            ["step"] = new MatDef(2, 0x7f7b74, 1.8f, 100), ["stone"] = new MatDef(0, 0x7e7a72), ["iron"] = new MatDef(6, 0x2a2622),
            ["tile"] = new MatDef(3, 0x1b4040, bump: 1.2f, two: true), ["ridge"] = new MatDef(4, 0x1a3b3b), ["wood"] = new MatDef(4, 0x5c1710), ["wallRed"] = new MatDef(4, 0x7a251a),
            ["paintG"] = new MatDef(11, 0x22483e), ["paintB"] = new MatDef(11, 0x1e3357), ["gold"] = new MatDef(6, 0xc79a3a), ["bronze"] = new MatDef(6, 0x4a3a22),
            ["rock"] = new MatDef(5, 0x625c53, bump: 1.3f), ["bark"] = new MatDef(0, 0x3a2a1e), ["needle"] = new MatDef(7, 0x24471c, bump: 1),
            ["plaque"] = new MatDef(9, 0xffffff), ["glow"] = new MatDef(10, 0xffffff),
        };
        static Dictionary<string, Material> _mats; static Material _seaMat, _mistMat;
        static Vector4 Lin(int hex) { var c = new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f).linear; return new Vector4(c.r, c.g, c.b, 1); }
        static Material Mat(string key)
        {
            if (_mats == null) _mats = new Dictionary<string, Material>();
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            var sh = Shader.Find("Qingyun/Surf"); if (sh == null) return null;
            var d = M.TryGetValue(key, out var dd) ? dd : new MatDef(0, 0x808080);
            m = new Material(sh) { name = "shanmen_" + key };
            m.SetFloat("_Kind", d.Kind); m.SetVector("_Base", key == "glow" ? new Vector4(1.6f, 1.0f, .45f, 1) : Lin(d.Hex)); m.SetVector("_Blk", d.Blk); m.SetFloat("_Bump", d.Bump); m.SetFloat("_Cull", d.Two ? 0 : 2);
            if (key == "plaque") { m.SetTexture("_MainTex", PlaqueTex()); m.SetFloat("_Rough", .45f); m.SetFloat("_Metal", .2f); }
            _mats[key] = m; return m;
        }

        /// <summary>匾额「青雲」: 深蓝底、金框、金字(JS 用 canvas 画; 这里用 GL 往 RenderTexture 里画, 楷体找不到就用雅黑/黑体)。</summary>
        static Texture2D PlaqueTex()
        {
            if (_plaqueTex != null) return _plaqueTex;
            const int W = 540, H = 250;
            var rt = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var prev = RenderTexture.active; RenderTexture.active = rt;
            Func<int, Color> lin = hx => new Color(((hx >> 16) & 255) / 255f, ((hx >> 8) & 255) / 255f, (hx & 255) / 255f).linear;
            GL.Clear(true, true, lin(0x0b1a33));
            GL.PushMatrix(); GL.LoadPixelMatrix(0, W, 0, H);      // y 向上; canvas 的 y_c → H - y_c
            var solid = new Material(Shader.Find("Hidden/Internal-Colored")); solid.SetInt("_Cull", 0); solid.SetInt("_ZTest", (int)CompareFunction.Always); solid.SetPass(0);
            GL.Begin(GL.QUADS); GL.Color(lin(0xc9a24a));
            Action<float, float, float, float> rect = (x0, y0, x1, y1) => { GL.Vertex3(x0, H - y0, 0); GL.Vertex3(x1, H - y0, 0); GL.Vertex3(x1, H - y1, 0); GL.Vertex3(x0, H - y1, 0); };
            rect(7, 7, 533, 17); rect(7, 233, 533, 243); rect(7, 7, 17, 243); rect(523, 7, 533, 243);      // strokeRect(12,12,516,226), 线宽 10
            GL.End();
            Font font = null;
            try { font = Font.CreateDynamicFontFromOSFont(new[] { "KaiTi", "STKaiti", "SimKai", "Kaiti SC", "Microsoft YaHei", "SimHei" }, 170); } catch (Exception) { }
            if (font == null) font = Fonts.Cjk;
            if (font != null)
            {
                const string txt = "青雲"; const int size = 170; font.RequestCharactersInTexture(txt, size, FontStyle.Bold);
                float total = 0, ymin = 1e9f, ymax = -1e9f; var infos = new CharacterInfo[txt.Length];
                for (int i = 0; i < txt.Length; i++) { font.GetCharacterInfo(txt[i], out infos[i], size, FontStyle.Bold); total += infos[i].advance; ymin = Mathf.Min(ymin, infos[i].minY); ymax = Mathf.Max(ymax, infos[i].maxY); }
                float pen = 270 - total / 2, baseY = (H - 132) - (ymin + ymax) / 2;      // textAlign center, textBaseline middle @ (270, 132)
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
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { name = "shanmen_plaque", wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(true);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.Destroy(solid);
            _plaqueTex = tex; return tex;
        }

        /// <summary>给 plaza 场景根挂上山门全部画面(各材质一个 Mesh) + 云海 + 山岚; 相机远裁剪面拉到 3000 米(远峰在 400~950 米外)。</summary>
        public static void Build(Transform root)
        {
            if (Shader.Find("Qingyun/Surf") == null) { Debug.LogWarning("[ShanmenModel] Qingyun/Surf 着色器缺失"); return; }
            EnsureMeshes();
            var g0 = new GameObject("shanmen"); g0.transform.SetParent(root, false);
            foreach (var kv in _meshes)
            {
                var go = new GameObject(kv.Key); go.transform.SetParent(g0.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = kv.Value; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Mat(kv.Key);
                mr.shadowCastingMode = kv.Key == "glow" ? ShadowCastingMode.Off : ShadowCastingMode.On; mr.receiveShadows = kv.Key != "glow";
                mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            if (_seaMat == null) { var s = Shader.Find("Qingyun/ShanmenSea"); if (s != null) _seaMat = new Material(s) { name = "shanmen_sea" }; }
            if (_mistMat == null) { var s = Shader.Find("Qingyun/ShanmenMist"); if (s != null) _mistMat = new Material(s) { name = "shanmen_mist" }; }
            if (_seaMat != null) { var go = new GameObject("sea"); go.transform.SetParent(g0.transform, false); go.transform.localPosition = new Vector3(0, -42, 0); go.AddComponent<MeshFilter>().sharedMesh = _sea; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = _seaMat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; }
            if (_mistMat != null) { var go = new GameObject("mist"); go.transform.SetParent(g0.transform, false); go.AddComponent<MeshFilter>().sharedMesh = _mist; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = _mistMat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; }
            g0.AddComponent<FarClip>();
        }

        class FarClip : MonoBehaviour
        {
            Camera _cam; float _was;
            void OnEnable() { _cam = Camera.main; if (_cam != null) { _was = _cam.farClipPlane; _cam.farClipPlane = Mathf.Max(_was, 3000f); } }
            void OnDestroy() { if (_cam != null && _was > 0) _cam.farClipPlane = _was; }
        }
    }
}
