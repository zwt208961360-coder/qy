using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Qingyun.Game.BuildKit;

namespace Qingyun.Game
{
    /// <summary>
    /// 自然效果库(Tools/WebLab/fx.js + surf_nature.js 的 CPU 一侧, 逐函数移植; 说明见 Docs/BUILD_KIT.md「自然效果」): 风场、路与滩、河道中心线、场景烘焙图、
    /// 流水 / 水帘网格、树(枝进 BuildKit, 叶成实例)、树冠 / 草 / 飘落叶(GPU) / 落叶(CPU 模拟)、水珠 / 水雾。着色器: QYNature.hlsl、QYSurfNat/Wet.hlsl、QYNatFx / QYNatWater / QYNatSpray。
    /// 坐标一律是 web 空间(x 右 y 上, 北 = -z; Unity = (x, y, -z)), 与网页、Sim 同义; 只在生成 Unity 网格时换。
    /// 全局量(风、烘焙图、路、滩、石头、跌水)是静态的: 一次一个场景; 场景销毁时 Clear()。
    /// </summary>
    public static class NatureKit
    {
        // ================= 风场(fx.js wind / FXU.uWind) =================
        /// <summary>(风向 x, 风向 z, 基础风速, 阵风追加)。</summary>
        public static Vector4 WindA = new Vector4(-0.72f, -0.69f, 2.0f, 6.5f);
        /// <summary>(锋面推进 米/秒, 锋面间距 米, 小涡偏转 弧度, 0)。</summary>
        public static Vector4 WindB = new Vector4(7.0f, 46.0f, 0.5f, 0);
        public static void SetWind(float dx, float dz, float baseSp, float gust) { float l = Mathf.Sqrt(dx * dx + dz * dz); WindA = new Vector4(dx / l, dz / l, baseSp, gust); }
        static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        /// <summary>风场的 CPU 版, 与 QYNature.hlsl 的 qyWindT 逐项相同。返回 (x 向风速, z 向风速, 阵风强度)。</summary>
        public static Vector3 Wind(float x, float z, float t)
        {
            float dx = WindA.x, dz = WindA.y, al = x * dx + z * dz - WindB.x * t, ac = -x * dz + z * dx, kf = 6.2831853f / WindB.y;
            float n = .5f + .31f * Mathf.Sin(al * kf + 1.7f * Mathf.Sin(ac * .045f + t * .05f)) + .19f * Mathf.Sin(al * kf * .37f + 2.1f + 1.3f * Mathf.Sin(ac * .023f - 1));
            float g = SS(.58f, .92f, n), ed = .5f * Mathf.Sin(x * .37f + z * .21f + t * 1.3f) * Mathf.Sin(z * .41f - x * .19f - t * .9f);
            float sp = (WindA.z * (.6f + .4f * n) + WindA.w * g) * (1 + .4f * ed), a = ed * WindB.z * (1 + g), c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector3((dx * c - dz * s) * sp, (dz * c + dx * s) * sp, g);
        }
        /// <summary>每帧设一次(NatureDriver): 时间 + 风场参数。</summary>
        public static readonly Vector4 DefaultWind = new Vector4(-0.72f, -0.69f, 2.0f, 6.5f);
        /// <summary>当前占着路 / 滩 / 烘焙图这些全局量的场景驱动(锁龙涧 GorgeFx / 各关 NatureDress.Fx)。换场景时新场景先建好、旧根后销毁: 只有 Owner 才在销毁时 Clear。</summary>
        public static UnityEngine.Object Owner;
        public static void PushGlobals(float t) { Shader.SetGlobalFloat("_QYTime", t); Shader.SetGlobalVector("_QYWindN", WindA); Shader.SetGlobalVector("_QYWindN2", WindB); }

        // ================= 路与滩(surf_nature.js: 全局 _QYRoad / _QYRoadW / _QYBeach; CPU 用同一份数据的 RoadDist / BeachDist) =================
        public static readonly List<Vector4> Road = new List<Vector4>(), RoadW = new List<Vector4>(), Beach = new List<Vector4>();
        /// <summary>一条路: 类型 0 石板 / 1 土路, 半宽, 石板边长, 折线 [x, z, x, z, ...]。按段拆进全局数组(最多 16 段)。</summary>
        public static void AddRoad(int type, float hw, float size, params float[] xz)
        {
            for (int i = 2; i + 1 < xz.Length && Road.Count < 16; i += 2) { Road.Add(new Vector4(xz[i - 2], xz[i - 1], xz[i], xz[i + 1])); RoadW.Add(new Vector4(hw, type, size, 0)); }
        }
        /// <summary>椭圆形卵石滩(x, z, 半径 x, 半径 z), 最多 4 个。</summary>
        public static void AddBeach(float x, float z, float rx, float rz) { if (Beach.Count < 4) Beach.Add(new Vector4(x, z, rx, rz)); }
        public static void ApplyRoads()
        {
            var r = new Vector4[16]; var w = new Vector4[16]; var b = new Vector4[4];
            for (int i = 0; i < 16; i++) { r[i] = i < Road.Count ? Road[i] : Vector4.zero; w[i] = i < RoadW.Count ? RoadW[i] : new Vector4(1, 0, 1, 0); }
            for (int i = 0; i < 4; i++) b[i] = i < Beach.Count ? Beach[i] : new Vector4(0, 0, 1, 1);
            Shader.SetGlobalVectorArray("_QYRoad", r); Shader.SetGlobalVectorArray("_QYRoadW", w); Shader.SetGlobalVectorArray("_QYBeach", b);
            Shader.SetGlobalFloat("_QYRoadN", Road.Count); Shader.SetGlobalFloat("_QYBeachN", Beach.Count);
        }
        /// <summary>点到所有路的最小距离(减去半宽, 负 = 在路上)。type = -1 全部, 0 石板, 1 土路。种草 / 摆石头时避开路用。</summary>
        public static float RoadDist(float x, float z, int type = -1)
        {
            float m = 1e9f;
            for (int i = 0; i < Road.Count; i++)
            {
                var s = Road[i]; var w = RoadW[i]; if (type >= 0 && (int)w.y != type) continue;
                float abx = s.z - s.x, abz = s.w - s.y, t = Mathf.Clamp01(((x - s.x) * abx + (z - s.y) * abz) / Mathf.Max(abx * abx + abz * abz, 1e-4f));
                float dx = x - s.x - abx * t, dz = z - s.y - abz * t; m = Mathf.Min(m, Mathf.Sqrt(dx * dx + dz * dz) - w.x);
            }
            return m;
        }
        public static float BeachDist(float x, float z) { float m = 1e9f; foreach (var b in Beach) { float u = (x - b.x) / b.z, v = (z - b.y) / b.w; m = Mathf.Min(m, Mathf.Sqrt(u * u + v * v) - 1); } return m; }

        // ================= 水里的石头 / 跌水落点(FXU.uRock / uFallA) =================
        public static readonly List<Vector4> Rocks = new List<Vector4>(); public static Vector4 FallA0 = new Vector4(0, 0, 1, 0), FallA1 = new Vector4(0, 0, 1, 0);
        public static void ApplyRocks()
        {
            var r = new Vector4[8]; for (int i = 0; i < 8; i++) r[i] = i < Rocks.Count ? Rocks[i] : Vector4.zero;
            Shader.SetGlobalVectorArray("_QYRock", r); Shader.SetGlobalFloat("_QYRockN", Mathf.Min(8, Rocks.Count)); Shader.SetGlobalVectorArray("_QYFallA", new[] { FallA0, FallA1 });
        }

        /// <summary>离开场景: 路 / 滩 / 石头清零, 烘焙图换成「无水、无树」, 风停。其它场景的 QYSurf 画面不受影响。</summary>
        public static void Clear()
        {
            Road.Clear(); RoadW.Clear(); Beach.Clear(); Rocks.Clear(); ApplyRoads(); ApplyRocks();
            if (_blank == null) { _blank = new Texture2D(1, 1, TextureFormat.RGBAHalf, false, true); _blank.SetPixel(0, 0, new Color(0, 0, 0, -100)); _blank.Apply(); }
            Shader.SetGlobalTexture("_QYFxMapA", _blank); Shader.SetGlobalTexture("_QYFxMapB", _blank); Shader.SetGlobalVector("_QYFxBox", new Vector4(0, 0, 1e-6f, .5f));
        }
        static Texture2D _blank;

        // ================= 河道中心线(fx.js makePath / nearest / flowSpeed) =================
        /// <summary>一个采样点: x, z, 水面高 y, 半宽 hw, 中心水深 dp, 沿程 s, 切向 tx, tz。</summary>
        public struct PP { public float x, z, y, hw, dp, s, tx, tz; }
        /// <summary>控制点 [x, z, 水面高, 半宽, 中心水深] → 每 step 米一个采样点。平面走样条, 水面高在控制点之间缓入缓出(一潭一跌)。</summary>
        public static PP[] MakePath(float[][] pts, float step = .5f)
        {
            var P = new List<PP>(); int n = pts.Length;
            Func<float, float, float, float, float, float> cr = (a, b, c, d, t) => .5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
            for (int i = 0; i < n - 1; i++)
            {
                float[] p0 = pts[Math.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Math.Min(n - 1, i + 2)]; int m = Math.Max(1, JsRound(Math.Sqrt((p2[0] - p1[0]) * (p2[0] - p1[0]) + (p2[1] - p1[1]) * (p2[1] - p1[1])) / step));
                for (int j = 0; j < m + (i == n - 2 ? 1 : 0); j++) { float t = j / (float)m, e = t * t * (3 - 2 * t); P.Add(new PP { x = cr(p0[0], p1[0], p2[0], p3[0], t), z = cr(p0[1], p1[1], p2[1], p3[1], t), y = Lerpf(p1[2], p2[2], e), hw = Lerpf(p1[3], p2[3], e), dp = Lerpf(p1[4], p2[4], e) }); }
            }
            float s = 0; var R = P.ToArray();
            for (int i = 0; i < R.Length; i++)
            {
                var a = R[Math.Max(0, i - 1)]; var b = R[Math.Min(R.Length - 1, i + 1)]; float tx = b.x - a.x, tz = b.z - a.z, l = Mathf.Sqrt(tx * tx + tz * tz);
                if (i > 0) s += Mathf.Sqrt((R[i].x - R[i - 1].x) * (R[i].x - R[i - 1].x) + (R[i].z - R[i - 1].z) * (R[i].z - R[i - 1].z)); R[i].s = s; R[i].tx = tx / l; R[i].tz = tz / l;
            }
            return R;
        }
        public struct Near { public float y, hw, dp, s, tx, tz, lat, d; public bool cap; }
        /// <summary>点 (x,z) 在中心线上的最近点: 水面高 / 半宽 / 水深 / 切向, 横向偏移 lat(左负右正), 距离 d; cap = 落在线的两端之外。</summary>
        public static Near Nearest(PP[] P, float x, float z)
        {
            int bi = 0; float bd = 1e18f; for (int i = 0; i < P.Length; i++) { float dx = x - P[i].x, dz = z - P[i].z, d = dx * dx + dz * dz; if (d < bd) { bd = d; bi = i; } }
            var a = P[bi]; float al = (x - a.x) * a.tx + (z - a.z) * a.tz; var b = a; float t = 0; bool cap = false;
            if (al >= 0) { if (bi < P.Length - 1) { b = P[bi + 1]; t = Mathf.Min(1, al / (b.s - a.s)); } else cap = al > .25f; }
            else if (bi > 0) { b = P[bi - 1]; t = Mathf.Min(1, -al / (a.s - b.s)); } else cap = al < -.25f;
            float px = a.x + (b.x - a.x) * t, pz = a.z + (b.z - a.z) * t, ttx = a.tx + (b.tx - a.tx) * t, ttz = a.tz + (b.tz - a.tz) * t;
            return new Near { y = a.y + (b.y - a.y) * t, hw = a.hw + (b.hw - a.hw) * t, dp = a.dp + (b.dp - a.dp) * t, s = a.s + (b.s - a.s) * t, tx = ttx, tz = ttz, lat = (x - px) * -ttz + (z - pz) * ttx, d = Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz)), cap = cap };
        }
        /// <summary>连续性: 流量 Q 不变, 断面小(窄 / 浅)处流得急。1.33 = 抛物线断面的面积系数 ×2。</summary>
        public static float FlowSpeed(float hw, float dp, float Q) { return Mathf.Min(3.2f, Mathf.Max(.04f, Q / (1.33f * hw * dp))); }

        // ================= 场景烘焙(fx.js bake): 地面高 / 水位 / 流速网格(CPU) + 两张贴图(GPU) =================
        public class Path { public PP[] P; public float Q, Margin = .6f; }
        public class Surf { public float x0, x1, z0, z1, y; public Vector3? col; }
        public class Blob { public float x, y, z, r, ry; public Vector3 col; }
        /// <summary>场景网格: Terrain(x,z) 地形高(双线性); Ground(x,z,yFrom) 从高处往下落落在哪, 之后读 Water / Fx,Fz / Nx,Ny,Nz / Out。</summary>
        public class Grid
        {
            public int n; public float cell, x0, z0, size; public float[] h, wl, flx, flz; public List<Surf> surfs;
            public bool water, @out; public float fx, fz, nx, ny = 1, nz; int _k;
            public Texture2D A, B;
            public float Terrain(float x, float z)
            {
                float fxx = Mathf.Min(n - 1.001f, Mathf.Max(0, (x - x0) / cell)), fzz = Mathf.Min(n - 1.001f, Mathf.Max(0, (z - z0) / cell)); int ix = (int)fxx, iz = (int)fzz, k = iz * n + ix; float u = fxx - ix, v = fzz - iz;
                float a = h[k], b = h[k + 1], c = h[k + n], d = h[k + n + 1]; nx = -((b - a) * (1 - v) + (d - c) * v) / cell; nz = -((c - a) * (1 - u) + (d - b) * u) / cell; _k = (v > .5f ? k + n : k) + (u > .5f ? 1 : 0);
                return (a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v;
            }
            public float Ground(float x, float z, float yFrom)
            {
                @out = x < x0 + 1 || z < z0 + 1 || x > x0 + size - 1 || z > z0 + size - 1; float y = Terrain(x, z); int k = _k; float l = 1 / Mathf.Sqrt(nx * nx + 1 + nz * nz); nx *= l; nz *= l; ny = l;
                foreach (var s in surfs) if (x > s.x0 && x < s.x1 && z > s.z0 && z < s.z1 && s.y <= yFrom + .3f && s.y > y) { y = s.y; nx = 0; ny = 1; nz = 0; }
                water = wl[k] > y; if (water) { fx = flx[k]; fz = flz[k]; return wl[k]; }
                return y;
            }
        }
        /// <summary>
        /// 烘焙: n×n 格(默认 256, 128 米见方)。贴图 A = 俯视颜色 + 遮挡物顶高(水面反射 / 水面阴影 / 积叶 / 飘落叶的出发高度都查它), B = (近水的水位, 地面/台面高, 0, 水面高)。
        /// 设成全局 _QYFxMapA / _QYFxMapB / _QYFxBox。colorAt(x, z, h, 坡度) 给地面的俯视颜色。
        /// </summary>
        public static Grid Bake(float cx, float cz, float size, int n, Func<float, float, float> hT, List<Path> paths, List<Surf> surfs, List<Blob> blobs, Func<float, float, float, float, Vector3> colorAt)
        {
            float cell = size / n, x0 = cx - size / 2, z0 = cz - size / 2;
            var G = new Grid { n = n, cell = cell, x0 = x0, z0 = z0, size = size, h = new float[n * n], wl = new float[n * n], flx = new float[n * n], flz = new float[n * n], surfs = surfs ?? new List<Surf>() };
            var A = new ushort[n * n * 4]; var B = new ushort[n * n * 4];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) G.h[j * n + i] = hT(x0 + i * cell, z0 + j * cell);
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                {
                    int k = j * n + i; float x = x0 + i * cell, z = z0 + j * cell, h = G.h[k], wl = -100, wet = -100, best = 1e9f;
                    foreach (var p in paths)
                    {
                        var q = Nearest(p.P, x, z); if (q.cap) continue; float e = q.d - q.hw;
                        if (e < p.Margin && q.y > h) { wl = q.y; float r = q.lat / q.hw, sp = FlowSpeed(q.hw, q.dp, p.Q) * (1 - .7f * Mathf.Min(1, r * r)); G.flx[k] = q.tx * sp; G.flz[k] = q.tz * sp; }
                        if (e < 6 && e < best && q.y > h - 2.5f) { best = e; wet = q.y; }
                    }
                    G.wl[k] = wl;
                    int i1 = Math.Min(n - 1, i + 1), j1 = Math.Min(n - 1, j + 1); float sl = Mathf.Sqrt((G.h[j * n + i1] - h) * (G.h[j * n + i1] - h) + (G.h[j1 * n + i] - h) * (G.h[j1 * n + i] - h)) / cell; float top = Mathf.Max(h, wl); var col = colorAt(x, z, h, sl);
                    foreach (var s in G.surfs) if (x > s.x0 && x < s.x1 && z > s.z0 && z < s.z1 && s.y > top) { top = s.y; col = s.col ?? new Vector3(.3f, .29f, .27f); }
                    float gt = top;
                    if (blobs != null) foreach (var b in blobs) { float d = Mathf.Sqrt((x - b.x) * (x - b.x) + (z - b.z) * (z - b.z)) / b.r; if (d < 1) { float y = b.y + Mathf.Sqrt(1 - d * d) * b.ry; if (y > top) { top = y; col = b.col; } } }
                    A[k * 4] = Mathf.FloatToHalf(col.x); A[k * 4 + 1] = Mathf.FloatToHalf(col.y); A[k * 4 + 2] = Mathf.FloatToHalf(col.z); A[k * 4 + 3] = Mathf.FloatToHalf(top);
                    B[k * 4] = Mathf.FloatToHalf(wet); B[k * 4 + 1] = Mathf.FloatToHalf(gt); B[k * 4 + 2] = 0; B[k * 4 + 3] = Mathf.FloatToHalf(wl);
                }
            Texture2D Tex(ushort[] d) { var t = new Texture2D(n, n, TextureFormat.RGBAHalf, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "QYFxMap" }; t.SetPixelData(d, 0); t.Apply(false, false); return t; }
            G.A = Tex(A); G.B = Tex(B);
            Shader.SetGlobalTexture("_QYFxMapA", G.A); Shader.SetGlobalTexture("_QYFxMapB", G.B); Shader.SetGlobalVector("_QYFxBox", new Vector4(x0, z0, 1 / size, .5f / n));
            return G;
        }

        // ================= 网格(web 空间建, 换到 Unity: z 取反) =================
        static Mesh UMesh(string name, List<Vector3> v, List<int> t, List<Vector2> uv0, List<Vector2> uv1 = null, List<Vector2> uv2 = null)
        {
            var vv = new List<Vector3>(v.Count); foreach (var p in v) vv.Add(new Vector3(p.x, p.y, -p.z));
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; m.SetVertices(vv); m.SetUVs(0, uv0); if (uv1 != null) m.SetUVs(1, uv1); if (uv2 != null) m.SetUVs(2, uv2);
            m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        /// <summary>fx.js makeStream: 一条水带。hT 给了就按地形算水深, 否则 depth(定值, 石渠); speed &gt; 0 定值, 否则按连续性(Q); margin 水带比河道两侧各多出多少(盖住岸线)。</summary>
        public static Mesh MakeStream(PP[] P, Func<float, float, float> hT, float Q, float depth = 0, float speed = 0, float margin = .6f, int nc = 16)
        {
            var pos = new List<Vector3>(); var uv = new List<Vector2>(); var u1 = new List<Vector2>(); var u2 = new List<Vector2>(); var idx = new List<int>();
            for (int i = 0; i < P.Length; i++)
            {
                var a = P[i];
                for (int j = 0; j <= nc; j++)
                {
                    float t = j / (float)nc * 2 - 1, L = t * (a.hw + margin), x = a.x - a.tz * L, z = a.z + a.tx * L, tn = Mathf.Min(1, Mathf.Abs(L) / a.hw);
                    pos.Add(new Vector3(x, a.y, z)); uv.Add(new Vector2(a.s, L)); u1.Add(new Vector2(a.tx, a.tz));
                    u2.Add(new Vector2((speed > 0 ? speed : FlowSpeed(a.hw, a.dp, Q)) * (1 - .7f * tn * tn), hT != null ? a.y - hT(x, z) : depth));
                }
                if (i > 0) for (int j = 0; j < nc; j++) { int p = (i - 1) * (nc + 1) + j, q = p + nc + 1; idx.Add(p); idx.Add(p + 1); idx.Add(q); idx.Add(p + 1); idx.Add(q + 1); idx.Add(q); }
            }
            return UMesh("stream", pos, idx, uv, u1, u2);
        }
        public const float GRAV = 9.8f;
        /// <summary>fx.js makeFall: 水帘, 从 (x,y,z) 以水平初速 v0 沿 (dx,dz) 冲出, 落差 H。网格按下落时间均匀分段(花纹按时间平移, 越往下拉得越长 = 加速)。</summary>
        public static Mesh MakeFall(float x, float y, float z, float dx, float dz, float v0, float w, float H, out float Tf)
        {
            Tf = Mathf.Sqrt(2 * H / GRAV); const int nu = 20, nv = 36; float lx = -dz, lz = dx;
            var pos = new List<Vector3>(); var uv = new List<Vector2>(); var ed = new List<Vector2>(); var idx = new List<int>();
            for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++)
                {
                    float tau = Tf * j / nv, a = i / (float)nu * 2 - 1, hw = w / 2 * (1 + .3f * tau / Tf);
                    pos.Add(new Vector3(x + lx * a * hw + dx * v0 * tau, y - GRAV / 2 * tau * tau, z + lz * a * hw + dz * v0 * tau)); uv.Add(new Vector2(a * hw, tau)); ed.Add(new Vector2(1 - Mathf.Abs(a), 0));
                }
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { int p = j * (nu + 1) + i, q = p + nu + 1; idx.Add(p); idx.Add(q); idx.Add(p + 1); idx.Add(p + 1); idx.Add(q); idx.Add(q + 1); }
            return UMesh("fall", pos, idx, uv, ed);
        }

        // ---------------- 叶片 / 草叶 / 方片几何(原始坐标, 不换系: 着色器里自己摆) ----------------
        static Mesh FanGeo(List<Vector2> outline, float cz, float stalk)
        {
            var v = new List<Vector3> { new Vector3(0, 0, cz) }; var idx = new List<int>();
            foreach (var o in outline) v.Add(new Vector3(Mathf.Sin(o.x) * o.y, 0, cz + Mathf.Cos(o.x) * o.y));
            for (int i = 1; i < outline.Count; i++) { idx.Add(0); idx.Add(i); idx.Add(i + 1); }
            int b = v.Count; v.Add(new Vector3(-.02f, 0, 0)); v.Add(new Vector3(.02f, 0, 0)); v.Add(new Vector3(.02f, 0, stalk)); v.Add(new Vector3(-.02f, 0, stalk)); idx.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            var uv = new List<Vector2>(); var nr = new List<Vector3>(); foreach (var p in v) { uv.Add(new Vector2(p.x + .5f, p.z)); nr.Add(Vector3.up); }
            var m = new Mesh { name = "leaf" }; m.SetVertices(v); m.SetNormals(nr); m.SetUVs(0, uv); m.SetTriangles(idx, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f); return m;
        }
        /// <summary>银杏叶: 扇形, 顶端中间一道缺刻, 长叶柄。</summary>
        public static Mesh GinkgoGeo() { var o = new List<Vector2>(); for (int i = 0; i <= 10; i++) { float a = (i / 10f * 2 - 1) * 1.12f; o.Add(new Vector2(a, i == 5 ? .7f : (1 - .06f * Mathf.Abs(i - 5) / 5) * (i % 2 == 1 ? 1 : .96f))); } return FanGeo(o, .45f, .5f); }
        /// <summary>枫叶: 掌状五裂(裂片尖 / 裂口交替), 叶柄。</summary>
        public static Mesh MapleGeo()
        {
            float[,] L = { { 0, .85f }, { .42f, .36f }, { .9f, .74f }, { 1.3f, .3f }, { 1.85f, .52f }, { 2.4f, .2f }, { 3.14159f, .16f } }; var o = new List<Vector2>();
            for (int i = 6; i > 0; i--) o.Add(new Vector2(-L[i, 0], L[i, 1])); for (int i = 0; i < 7; i++) o.Add(new Vector2(L[i, 0], L[i, 1])); return FanGeo(o, .62f, .5f);
        }
        public static Mesh BladeGeo()
        {
            const int seg = 5; var v = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
            for (int i = 0; i <= seg; i++) { float t = i / (float)seg, w = .5f * (1 - t * t * .92f); v.Add(new Vector3(-w, t, 0)); v.Add(new Vector3(w, t, 0)); uv.Add(new Vector2(0, t)); uv.Add(new Vector2(1, t)); }
            for (int i = 0; i < seg; i++) { int a = i * 2; idx.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }); }
            var m = new Mesh { name = "blade" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(idx, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f); return m;
        }
        public static Mesh QuadGeo()
        {
            var m = new Mesh { name = "quad" }; m.SetVertices(new List<Vector3> { new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0) });
            m.SetUVs(0, new List<Vector2> { new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0) }); m.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f); return m;
        }

        // ================= 实例化绘制: StructuredBuffer _Inst + RenderMeshIndirect(MeadowKit.Layer 同一写法, 不分块) =================
        public sealed class Inst : IDisposable
        {
            public Mesh Mesh; public Material Mat; public int Max, Count; public GraphicsBuffer Data; GraphicsBuffer _args; readonly GraphicsBuffer.IndirectDrawIndexedArgs[] _a = new GraphicsBuffer.IndirectDrawIndexedArgs[1]; RenderParams _rp;
            /// <summary>k = 每实例几个 float4。cast = 投影。</summary>
            public Inst(Mesh mesh, Shader sh, string keyword, float[] data, int k, bool cast, int queue = -1)
            {
                Mesh = mesh; Mat = new Material(sh) { name = "QYNat" + keyword }; Mat.EnableKeyword(keyword); if (queue > 0) Mat.renderQueue = queue;
                Max = Count = data.Length / (4 * k); Data = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Math.Max(1, Max * k), 16); if (Max > 0) Data.SetData(data); Mat.SetBuffer("_Inst", Data);
                _args = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size);
                _rp = new RenderParams(Mat) { worldBounds = new Bounds(Vector3.zero, Vector3.one * 4000), shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true, layer = 0 };
            }
            public void Draw()
            {
                int c = Math.Min(Count, Max); if (c <= 0 || Mat == null) return;
                _a[0] = new GraphicsBuffer.IndirectDrawIndexedArgs { indexCountPerInstance = Mesh.GetIndexCount(0), instanceCount = (uint)c }; _args.SetData(_a);
                Graphics.RenderMeshIndirect(_rp, Mesh, _args, 1, 0);
            }
            public void Dispose() { Data?.Release(); _args?.Release(); Data = null; _args = null; if (Mat != null) UnityEngine.Object.Destroy(Mat); Mat = null; }
        }
        static System.Random _mr = new System.Random(20261206);
        /// <summary>Math.random() 的替身(固定种子: 同一场景每次进来一样)。</summary>
        public static float MR() { return (float)_mr.NextDouble(); }
        public static void ResetMR(int seed) { _mr = new System.Random(seed); }
        static Shader FxShader => Shader.Find("Qingyun/NatFx");

        // ================= 树: 按分枝规则生成枝(BuildKit.Limb)与叶(实例) =================
        public class LeafSet { public readonly List<float> Base = new List<float>(), Tip = new List<float>(), Nrm = new List<float>(), Ctr = new List<float>(), Spawn = new List<float>(); public readonly List<Blob> Blobs = new List<Blob>(); }
        static Vector3 VN(Vector3 v) { float l = v.magnitude; return l > 0 ? v / l : v; }
        /// <summary>与 d 夹角 el、绕 d 转 az 的方向(az = 0 / π 是水平的左右两侧)。</summary>
        static Vector3 VAround(Vector3 d, float az, float el)
        {
            var u = VN(Vector3.Cross(d, Mathf.Abs(d.y) > .95f ? new Vector3(1, 0, 0) : new Vector3(0, 1, 0))); var w = Vector3.Cross(d, u); float c = Mathf.Cos(el), s = Mathf.Sin(el), ca = Mathf.Cos(az) * s, sa = Mathf.Sin(az) * s;
            return VN(d * c + u * ca + w * sa);
        }
        class Br
        {
            public List<Vector3> pts = new List<Vector3>(), dirs = new List<Vector3>(); public int n; public float rad, tp;
            public void At(float t, out Vector3 p, out Vector3 d, out float r) { float f = Mathf.Min(.9999f, t) * n; int i = (int)Mathf.Floor(f); p = pts[i] + (pts[i + 1] - pts[i]) * (f - i); d = dirs[i + 1]; r = rad * (1 - tp * t); }
        }
        /// <summary>fx.js tree(): kind "ginkgo" 银杏(中央主干直通到顶, 主枝螺旋着生, 叶成簇长在短枝上) / "maple" 枫(低处分叉, 逐级二叉, 小枝上叶对生)。枝进 BuildKit 的材质键 barkG / barkM; 叶记进 L。随机数用 BuildKit.Rnd(调用顺序同 JS)。</summary>
        public static void Tree(string kind, float x, float y, float z, float H, LeafSet L, float dens = 1)
        {
            bool G = kind == "ginkgo"; float r0 = H * (G ? .028f : .036f); var ctr = new Vector3(x, y + H * (G ? .6f : .7f), z); float cR = H * (G ? .36f : .5f), sz = G ? .25f : .3f; string key = G ? "barkG" : "barkM"; int cnt = 0;
            var up = new Vector3(0, 1, 0);
            Action<Vector3, Vector3, Vector3, float> leaf = (p, tip, nr, s) =>
            {
                nr = VN(nr - tip * Vector3.Dot(nr, tip)); float dx = p.x - ctr.x, dy = (p.y - ctr.y) * (G ? .55f : 1), dz = p.z - ctr.z, dc = Mathf.Sqrt(dx * dx + dy * dy + dz * dz) / cR;
                L.Base.Add(p.x); L.Base.Add(p.y); L.Base.Add(p.z); L.Base.Add(s); L.Tip.Add(tip.x); L.Tip.Add(tip.y); L.Tip.Add(tip.z); L.Tip.Add(Rnd());
                L.Nrm.Add(nr.x); L.Nrm.Add(nr.y); L.Nrm.Add(nr.z); L.Nrm.Add(SS(.15f, 1, (p.y - y) / H)); L.Ctr.Add(ctr.x); L.Ctr.Add(ctr.y); L.Ctr.Add(ctr.z); L.Ctr.Add(.3f + .7f * SS(.2f, .95f, dc));
                if (cnt++ % 5 == 0) { L.Spawn.Add(p.x); L.Spawn.Add(p.y); L.Spawn.Add(p.z); }
            };
            Func<Vector3, Vector3, float, float, int, Br> branch = (a, d, len, rad, lv) =>
            {      // 一根枝: 分段生长(向光的趋性 + 抖动)
                int n = lv == 0 ? 8 : (lv == 1 ? 5 : 3); float trop = lv == 0 ? 0 : (G ? .1f : (lv < 3 ? .12f : -.05f)), jit = lv == 0 ? .05f : .16f, tp = lv == 0 ? (G ? .8f : .35f) : .7f;
                var b = new Br { n = n, rad = rad, tp = tp }; b.pts.Add(a); b.dirs.Add(d);
                for (int i = 0; i < n; i++)
                {
                    float rx = (Rnd() - .5f) * jit, ry = (Rnd() - .5f) * jit * .5f, rz = (Rnd() - .5f) * jit;
                    d = VN(new Vector3(d.x + rx, d.y + trop + ry, d.z + rz)); var e = b.pts[i] + d * (len / n);
                    Limb(key, b.pts[i], e, rad * (1 - tp * i / n), rad * (1 - tp * (i + 1) / n), lv == 0 ? 9 : (lv == 1 ? 6 : 4)); b.pts.Add(e); b.dirs.Add(d);
                }
                return b;
            };
            if (G)
            {
                Action<Vector3, Vector3> cluster = (p, bd) =>
                {      // 短枝: 一簇 4~6 片扇形叶, 叶柄外展下垂
                    var s = VN(VAround(bd, Rnd() * 6.28f, 1.35f) + up * .6f); int nL = 4 + (int)Mathf.Floor(Rnd() * 3);
                    for (int i = 0; i < nL; i++) { float az = i / (float)nL * 6.28f + Rnd(), el = .9f + Rnd() * .4f; var tip = VAround(s, az, el); tip.y -= .3f; var pp = p + s * .04f; var tn = VN(tip); var nr = s + up * .7f; leaf(pp, tn, nr, sz * (.8f + .4f * Rnd())); }
                };
                Action<Br, float, float> leafy = (b, len, t0) => { float st = .1f / dens; for (float s = t0 * len; s < len; s += st * (.7f + .6f * Rnd())) { b.At(s / len, out var p, out var d, out _); cluster(p, d); } };
                var tr = branch(new Vector3(x, y, z), up, H, r0, 0); int nS = JsRound(H * 1.7f);
                for (int i = 0; i < nS; i++)
                {      // 主枝: 沿主干螺旋着生(137.5°), 下部平展, 上部斜升
                    float t = .26f + .7f * i / (nS - 1); tr.At(t, out var p, out _, out var r);
                    float len = H * (.1f + .3f * Mathf.Pow(1 - t, .8f)) * (.8f + .4f * Rnd()); var dir = VAround(up, i * 2.39996f + Rnd() * .5f, Lerpf(1.15f, .5f, t)); var b = branch(p, dir, len, Mathf.Max(.02f, r * .42f), 1); leafy(b, len, .12f);
                    for (int k = 0; k < 4; k++)
                    {
                        float tt = .25f + .18f * k + Rnd() * .08f; b.At(tt, out var q, out var bd, out var br); float sl = len * (1 - tt) * (.55f + .3f * Rnd()); if (sl < .35f) continue;
                        var dd = VAround(bd, (k % 2 == 1 ? 0 : 3.14159f) + (Rnd() - .5f), .75f); leafy(branch(q, dd, sl, br * .5f, 2), sl, 0);
                    }
                }
                tr.At(1, out var top, out _, out _); for (int i = 0; i < 6; i++) cluster(top, up);
            }
            else
            {
                Action<Vector3, Vector3> twig = (p, bd) =>
                {
                    var td = VAround(bd, Rnd() * 6.28f, 1 + Rnd() * .4f); td.y = td.y * .4f - .05f; var d = VN(td); float tl = .3f + .25f * Rnd(); var e = p + d * tl; var side = VN(Vector3.Cross(d, up)); Limb(key, p, e, .012f, .006f, 3);
                    for (int i = 0; i < 3; i++)
                    {      // 交互对生: 每节一对, 相邻两节互相垂直; 叶面朝上
                        var q = p + d * (tl * (.35f + .3f * i)); var ax = i % 2 == 1 ? up : side;
                        foreach (float s in new[] { -1f, 1f })
                        {
                            float a1 = (Rnd() - .5f) * .3f; float b1 = (Rnd() - .5f) * .3f; var tip = VN(new Vector3(d.x * .5f + ax.x * s + a1, d.y * .5f + ax.y * s * .5f - .35f, d.z * .5f + ax.z * s + b1));
                            float c1 = (Rnd() - .5f) * .5f, c2 = (Rnd() - .5f) * .5f; var nr = new Vector3(c1, 1, c2); leaf(q, tip, nr, sz * (.75f + .5f * Rnd()));
                        }
                    }
                    leaf(e, VN(new Vector3(d.x, d.y - .3f, d.z)), up, sz);
                };
                Action<Br, float> leafy = (b, len) => { float st = .2f / dens; for (float s = st; s < len; s += st * (.7f + .6f * Rnd())) { b.At(s / len, out var p, out var d, out _); twig(p, d); } };
                Action<Vector3, Vector3, float, float, int> fork = null;
                fork = (p, d, len, rad, lv) =>
                {
                    var b = branch(p, d, len, rad, lv); if (lv >= 3) leafy(b, len); if (lv >= 5 || len < .45f) return;
                    b.At(1, out var e, out var ed, out var er); float az = Rnd() * 6.28f; int nk = lv == 1 && Rnd() < .4f ? 3 : 2;
                    for (int k = 0; k < nk; k++) { var dd = VAround(ed, az + k * 6.28f / nk, .5f + Rnd() * .2f); fork(e, dd, len * (.66f + .14f * Rnd()), er * .72f, lv + 1); }
                    if (lv >= 2 && Rnd() < .6f) { b.At(.45f + Rnd() * .2f, out var q, out var qd, out var qr); var dd = VAround(qd, Rnd() * 6.28f, .9f); fork(q, dd, len * .55f, qr * .5f, Math.Min(5, lv + 2)); }
                };
                float tx = (Rnd() - .5f) * .2f, tz = (Rnd() - .5f) * .2f; var trk = branch(new Vector3(x, y, z), VN(new Vector3(tx, 1, tz)), H * .3f, r0, 0); trk.At(1, out var e0, out _, out var er0); int nL2 = 3 + (int)Mathf.Floor(Rnd() * 2); float a0 = Rnd() * 6.28f;
                for (int k = 0; k < nL2; k++) { var dd = VAround(up, a0 + k * 6.28f / nL2 + Rnd() * .4f, .6f + Rnd() * .25f); fork(e0, dd, H * .3f * (.85f + .3f * Rnd()), er0 * .6f, 1); }
            }
            L.Blobs.Add(new Blob { x = x, z = z, y = y + H * (G ? .3f : .45f), r = cR * (G ? .8f : 1), ry = H * (G ? .68f : .5f) });
        }
        /// <summary>fx.js pine(): 直立主干(微斜) + 一轮一轮的主枝(下长上短、下部略垂、上部斜升), 针叶是扇形针簇(PineGeo), 沿枝两侧朝外上翘。枝进材质键 barkP; 不进 L.Blobs(松针不飘落)。随机数顺序同 JS。</summary>
        public static void Pine(float x, float y, float z, float H, LeafSet L, float dens = 1)
        {
            float r0 = H * .022f, cR = H * .33f; var ctr = new Vector3(x, y + H * .55f, z); var b0 = new Vector3(x, y, z); const string key = "barkP";
            Action<Vector3, Vector3, Vector3, float> leaf = (p, tip, nr, s) =>
            {
                nr = VN(nr - tip * Vector3.Dot(nr, tip)); float dx = p.x - ctr.x, dy = (p.y - ctr.y) * .45f, dz = p.z - ctr.z, dc = Mathf.Sqrt(dx * dx + dy * dy + dz * dz) / cR;
                L.Base.Add(p.x); L.Base.Add(p.y); L.Base.Add(p.z); L.Base.Add(s); L.Tip.Add(tip.x); L.Tip.Add(tip.y); L.Tip.Add(tip.z); L.Tip.Add(Rnd());
                L.Nrm.Add(nr.x); L.Nrm.Add(nr.y); L.Nrm.Add(nr.z); L.Nrm.Add(SS(.15f, 1, (p.y - y) / H)); L.Ctr.Add(ctr.x); L.Ctr.Add(ctr.y); L.Ctr.Add(ctr.z); L.Ctr.Add(.3f + .7f * SS(.2f, .95f, dc));
            };
            float ax0 = (Rnd() - .5f) * .08f, az0 = (Rnd() - .5f) * .08f; var ax = VN(new Vector3(ax0, 1, az0)); var top = b0 + ax * H;
            for (int i = 0; i < 6; i++) Limb(key, b0 + ax * (H * i / 6), b0 + ax * (H * (i + 1) / 6), r0 * (1 - .85f * i / 6), r0 * (1 - .85f * (i + 1) / 6), 7);
            int nW = Math.Max(5, JsRound(H * 1.05f));
            for (int w = 0; w < nW; w++)
            {
                float t = .22f + .74f * w / (nW - 1); var p = b0 + ax * (H * t); int nb = 5 + (int)Mathf.Floor(Rnd() * 2); float a0 = Rnd() * 6.28f;
                for (int k = 0; k < nb; k++)
                {
                    float az = a0 + k * 6.28f / nb + (Rnd() - .5f) * .6f, len = H * (.06f + .3f * Mathf.Pow(1 - t, 1.1f)) * (.8f + .4f * Rnd()); float dy = Lerpf(-.35f, .35f, t) + (Rnd() - .5f) * .2f;
                    var dr = VN(new Vector3(Mathf.Cos(az), dy, Mathf.Sin(az))); var e = p + dr * len; var sag = new Vector3(e.x, e.y - len * .12f, e.z); Limb(key, p, sag, r0 * .3f * (1 - t * .6f), .01f, 4);
                    float st = .16f / dens;
                    for (float s = st * .5f; s < len; s += st * (.7f + .6f * Rnd()))
                    {      // 针簇: 沿枝两侧与梢头, 朝外上翘
                        float u = s / len; var q = p + (sag - p) * u; float ox = dr.x + (Rnd() - .5f) * .8f, oy = -.3f + Rnd() * .85f, oz = dr.z + (Rnd() - .5f) * .8f;
                        leaf(q, VN(new Vector3(ox, oy, oz)), new Vector3(0, 1, 0), .48f + .34f * (1 - u) * Rnd());
                    }
                }
            }
            for (int i = 0; i < 5; i++) { float tx = (Rnd() - .5f) * .6f, tz = (Rnd() - .5f) * .6f; var tp = VN(new Vector3(tx, 1, tz)); float nx = Rnd() - .5f, nz = Rnd() - .5f; leaf(top, tp, new Vector3(nx, 0, nz), .4f); }
        }
        /// <summary>松针簇: 一把向前张开的细针(长短相间的尖), 心在根部。</summary>
        public static Mesh PineGeo() { var o = new List<Vector2>(); for (int i = 0; i <= 18; i++) o.Add(new Vector2((i / 18f * 2 - 1) * 1.2f, i % 2 == 1 ? .62f : 1f)); return FanGeo(o, .05f, .05f); }
        /// <summary>fx.js makeCanopy: 树冠的叶, 一次绘制(打乱顺序: 降档时均匀变疏)。</summary>
        public static Inst MakeCanopy(LeafSet L, Mesh geo, Vector3 colA, Vector3 colB, Vector3 colC, bool cast = true)
        {
            int n = L.Base.Count / 4; var ord = new int[n]; for (int i = 0; i < n; i++) ord[i] = i;
            for (int i = n - 1; i > 0; i--) { int j = (int)Mathf.Floor(MR() * (i + 1)); int t = ord[i]; ord[i] = ord[j]; ord[j] = t; }
            var d = new float[n * 16]; List<float>[] src = { L.Base, L.Tip, L.Nrm, L.Ctr };
            for (int i = 0; i < n; i++) for (int a = 0; a < 4; a++) for (int k = 0; k < 4; k++) d[i * 16 + a * 4 + k] = src[a][ord[i] * 4 + k];
            var I = new Inst(geo, FxShader, "_FX_CANOPY", d, 4, cast); SetCols(I.Mat, colA, colB, colC); I.Mat.SetFloat("_Rough", .6f); return I;
        }
        static void SetCols(Material m, Vector3 a, Vector3 b, Vector3 c) { m.SetVector("_LeafA", a); m.SetVector("_LeafB", b); m.SetVector("_LeafC", c); }
        /// <summary>fx.js makeGrass: pts = [x,y,z, …]; h = (最矮, 最高), w = (最窄, 最宽), root / tip 颜色, stiff 硬挺程度(芦苇比草硬)。</summary>
        public static Inst MakeGrass(List<float> pts, Vector2? h = null, Vector2? w = null, Vector3? root = null, Vector3? tip = null, float stiff = 1)
        {
            int n = pts.Count / 3; var d = new float[n * 8];
            for (int i = 0; i < n; i++) { d[i * 8] = pts[i * 3]; d[i * 8 + 1] = pts[i * 3 + 1]; d[i * 8 + 2] = pts[i * 3 + 2]; for (int k = 0; k < 4; k++) d[i * 8 + 4 + k] = MR(); }
            var I = new Inst(BladeGeo(), FxShader, "_FX_GRASS", d, 2, false); var hh = h ?? new Vector2(.16f, .58f); var ww = w ?? new Vector2(.012f, .026f);
            I.Mat.SetVector("_Grass", new Vector4(hh.x, hh.y, ww.x, ww.y)); I.Mat.SetVector("_LeafA", root ?? new Vector3(.05f, .1f, .03f)); I.Mat.SetVector("_LeafB", tip ?? new Vector3(.2f, .33f, .09f)); I.Mat.SetFloat("_Stiff", stiff); I.Mat.SetFloat("_Rough", .85f);
            return I;
        }
        /// <summary>
        /// fx.js grassTufts: 草成丛成片 —— 大片噪声定哪里有草(片里密、片边疏、片外零星几丛, 露出地表), 每处一丛 4~13 根挤在半径 0.1~0.32 米内。
        /// pick() 给一个候选中心(x, z); ok(x, z) = false 的地方不种; y(x, z) 给地面高。返回 [x,y,z, …](直接给 MakeGrass)。
        /// </summary>
        public static List<float> GrassTufts(int blades, Func<Vector2> pick, Func<float, float, bool> ok, Func<float, float, float> y, float patchScale = .045f, float patchCut = .45f, float seed = 0)
        {
            var pts = new List<float>(blades * 3); int tries = 0;
            while (pts.Count < blades * 3 && tries++ < blades * 4)
            {
                var c = pick(); float patch = (float)Fbm2(c.x * patchScale + 3 + seed, c.y * patchScale + 1 + seed * .7f), dens = SS(patchCut, patchCut + .22f, patch);
                if (MR() > dens * .92f + .04f) continue; if (!ok(c.x, c.y)) continue;
                int n = 4 + (int)(MR() * 10 * (.35f + .65f * dens)); float r = .1f + .22f * MR();
                for (int i = 0; i < n; i++) { float a = MR() * 6.2832f, rr = r * Mathf.Sqrt(MR()), x = c.x + Mathf.Cos(a) * rr, z = c.y + Mathf.Sin(a) * rr; pts.Add(x); pts.Add(y(x, z)); pts.Add(z); }
            }
            return pts;
        }
        /// <summary>fx.js makeLeafFall: 飘落的叶(GPU), 跟着镜头的盒子 box = (宽, 最大落差)。</summary>
        public static Inst MakeLeafFall(Mesh geo, int max, float size, Vector2 box, Vector3 colA, Vector3 colB, Vector3 colC)
        {
            var d = new float[max * 4]; for (int i = 0; i < d.Length; i++) d[i] = MR();
            var I = new Inst(geo, FxShader, "_FX_FALL", d, 1, false); SetCols(I.Mat, colA, colB, colC); I.Mat.SetVector("_LBox", new Vector4(box.x, box.y, size, 0)); I.Mat.SetFloat("_Rough", .6f); return I;
        }
        /// <summary>fx.js makeSpray / makeMist: 水珠(uA = x,y,z,v0; uB = dx,dz,w,Tf) / 水雾(uA = x,y,z,r)。</summary>
        public static Inst MakeSpray(bool mist, int max, Vector4 uA, Vector4 uB)
        {
            var d = new float[max * 4]; for (int i = 0; i < d.Length; i++) d[i] = MR();
            var I = new Inst(QuadGeo(), Shader.Find("Qingyun/NatSpray"), mist ? "_S_MIST" : "_S_SPRAY", d, 1, false); I.Mat.SetVector("_UA", uA); I.Mat.SetVector("_UB", uB); return I;
        }

        // ================= 落叶(CPU): 脱落 → 飘落 → 落地堆积 / 漂在水上 → 被风吹走 / 被带起(fx.js Leaves) =================
        public const byte ST_IDLE = 0, ST_FALL = 1, ST_REST = 2, ST_SLIDE = 3, ST_FLOAT = 4;
        static void QMul(float[] a, float[] b, float[] o) { float x = a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1], y = a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0], z = a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3], w = a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2]; o[0] = x; o[1] = y; o[2] = z; o[3] = w; }
        static float[] QAxis(float[] o, int ax, float a) { float s = Mathf.Sin(a / 2); o[0] = ax == 0 ? s : 0; o[1] = ax == 1 ? s : 0; o[2] = ax == 2 ? s : 0; o[3] = Mathf.Cos(a / 2); return o; }
        public sealed class Leaves : IDisposable
        {
            public int N, n; public float Size, Rate; public List<float> SpawnPts; public List<float[]> Traps; public Grid G; public Inst Draw; int frame; float acc; public int Idle, Air;
            float[] p, v, ph, ax, sd, age, life, thr, sz, yaw; byte[] st; float[] buf;      // buf: 每片 12 个 float = 位置+大小, 四元数, 色号
            readonly float[] QA = { 0, 0, 0, 1 }, QB = { 0, 0, 0, 1 }, QC = { 0, 0, 0, 1 };
            /// <summary>max 片数, size 叶大小, spawn 树上的脱落点, traps [[x0,z0,x1,z1,nx,nz], …] 墙根 / 台阶根(初始堆积用), G 场景网格, rate 每秒脱落片数。</summary>
            public Leaves(Mesh geo, int max, float size, List<float> spawn, List<float[]> traps, Grid g, float rate, Vector3 colA, Vector3 colB, Vector3 colC)
            {
                N = n = max; Size = size; SpawnPts = spawn; Traps = traps ?? new List<float[]>(); G = g; Rate = rate;
                p = new float[N * 3]; v = new float[N * 3]; ph = new float[N]; ax = new float[N]; sd = new float[N * 4]; st = new byte[N]; age = new float[N]; life = new float[N]; thr = new float[N]; sz = new float[N]; yaw = new float[N]; buf = new float[N * 12];
                for (int i = 0; i < N; i++) { buf[i * 12 + 8] = MR(); buf[i * 12 + 7] = 1; }
                Draw = new Inst(geo, FxShader, "_FX_LEAVES", buf, 3, true); SetCols(Draw.Mat, colA, colB, colC); Draw.Mat.SetFloat("_Rough", .7f);
                for (int i = 0; i < N; i++) { for (int k = 0; k < 4; k++) sd[i * 4 + k] = MR(); sz[i] = size * (.8f + .4f * MR()); thr[i] = 4.2f + 3 * MR(); life[i] = 150 + 250 * MR(); }
                Seed(); Upload();
            }
            public void Upload() { Draw.Data.SetData(buf); Draw.Count = n; }
            /// <summary>开场的样子: 大部分已经落在树下(偏下风处)或漂在水上, 一部分堆在墙根 / 台阶根, 其余还在树上等着落。</summary>
            void Seed()
            {
                var sp = SpawnPts; var W = WindA;
                for (int i = 0; i < N; i++)
                {
                    float r = MR(); st[i] = ST_IDLE; buf[i * 12 + 3] = 0;
                    if (r < .62f && sp.Count >= 3) { int k = (int)Mathf.Floor(MR() * sp.Count / 3) * 3; float a = MR() * 6.28f, d = Mathf.Sqrt(-2 * Mathf.Log(1 - MR())) * 1.6f, dw = MR() * 5; Place(i, sp[k] + Mathf.Cos(a) * d + W.x * dw, sp[k + 2] + Mathf.Sin(a) * d + W.y * dw, 0); age[i] = MR() * life[i] * .8f; }
                    else if (r < .85f && Traps.Count > 0) { var t = Traps[(int)Mathf.Floor(MR() * Traps.Count)]; float u = MR(), d = -Mathf.Log(1 - MR()) * .22f + .05f; Place(i, Lerpf(t[0], t[2], u) + t[4] * d, Lerpf(t[1], t[3], u) + t[5] * d, Mathf.Max(0, .1f - d * .2f)); thr[i] += 2.5f; age[i] = MR() * life[i] * .5f; }
                }
            }
            void Place(int i, float x, float z, float pile) { float y = G.Ground(x, z, 50); if (G.@out) return; p[i * 3] = x; p[i * 3 + 2] = z; if (G.water) { p[i * 3 + 1] = y; st[i] = ST_FLOAT; yaw[i] = MR() * 6.28f; } else Rest(i, y, pile); Write(i); }
            /// <summary>落定: 贴着地面的法线躺下, 朝向随机, 略有翘起; pile &gt; 0 = 堆在墙根。</summary>
            void Rest(int i, float y, float pile)
            {
                st[i] = ST_REST; age[i] = 0; p[i * 3 + 1] = y + .012f + MR() * (.02f + pile);
                QA[0] = G.nz; QA[1] = 0; QA[2] = -G.nx; QA[3] = 1 + G.ny; float l = 1 / Mathf.Sqrt(QA[0] * QA[0] + QA[2] * QA[2] + QA[3] * QA[3]); QA[0] *= l; QA[2] *= l; QA[3] *= l;
                QMul(QA, QAxis(QB, 1, MR() * 6.28f), QC); QMul(QC, QAxis(QB, 0, (MR() - .5f) * (.3f + pile * 8)), QA); SetQ(i, QA);
            }
            void SetQ(int i, float[] q) { buf[i * 12 + 4] = q[0]; buf[i * 12 + 5] = q[1]; buf[i * 12 + 6] = q[2]; buf[i * 12 + 7] = q[3]; }
            void Write(int i) { buf[i * 12] = p[i * 3]; buf[i * 12 + 1] = p[i * 3 + 1]; buf[i * 12 + 2] = p[i * 3 + 2]; buf[i * 12 + 3] = st[i] == ST_IDLE ? 0 : sz[i]; }
            void Drop(int i) { var sp = SpawnPts; int k = (int)Mathf.Floor(MR() * sp.Count / 3) * 3; p[i * 3] = sp[k]; p[i * 3 + 1] = sp[k + 1]; p[i * 3 + 2] = sp[k + 2]; v[i * 3] = v[i * 3 + 1] = v[i * 3 + 2] = 0; st[i] = ST_FALL; ph[i] = MR() * 6.28f; ax[i] = MR() * 6.28f; }
            /// <summary>带起(阵风 / 扰动源): 给一个初速度, 之后按飘落处理。</summary>
            void Kick(int i, float vx, float vy, float vz) { st[i] = ST_FALL; v[i * 3] = vx; v[i * 3 + 1] = vy; v[i * 3 + 2] = vz; p[i * 3 + 1] += .06f; ph[i] = MR() * 6.28f; ax[i] = Mathf.Atan2(vz, vx); }
            public void Update(float t, float dt)
            {
                int fr = frame++, idle = 0, air = 0; if (SpawnPts.Count < 3) return;
                var W = Wind(SpawnPts[0], SpawnPts[2], t); acc += dt * Rate * (n / (float)N) * (1 + 6 * W.z);      // 脱落: 平时零星几片, 阵风扫到树上时成片落
                for (int i = 0; i < n; i++)
                {
                    byte s = st[i]; int k3 = i * 3;
                    if (s == ST_IDLE) { idle++; if (acc >= 1) { acc -= 1; Drop(i); Write(i); } continue; }
                    if (s == ST_REST)
                    {      // 落定的: 每 8 帧轮到一次。老了就收走; 风够大就贴地滚, 阵风里有一部分被整片掀起
                        age[i] += dt; if (((i + fr) & 7) != 0) continue;
                        if (age[i] > life[i]) { buf[i * 12 + 3] *= .8f; if (buf[i * 12 + 3] < .01f) { st[i] = ST_IDLE; buf[i * 12 + 3] = 0; } continue; }
                        W = Wind(p[k3], p[k3 + 2], t); float ws0 = Mathf.Sqrt(W.x * W.x + W.y * W.y);
                        if (ws0 > thr[i]) { if (W.z > .3f && MR() < .3f) Kick(i, W.x * .5f, 1.2f + 2.2f * MR(), W.y * .5f); else st[i] = ST_SLIDE; }
                        continue;
                    }
                    W = Wind(p[k3], p[k3 + 2], t); float ws = Mathf.Sqrt(W.x * W.x + W.y * W.y);
                    if (s == ST_FALL)
                    {      // 飘落: 左右摆荡(摆到头几乎停住、叶面立起, 过中点滑得快), 摆动轴慢慢转; 一部分连续翻转着斜落
                        air++; bool tumble = sd[i * 4 + 3] < .3f; float om = 2.2f + 2.6f * sd[i * 4], A = .8f + .9f * sd[i * 4 + 1], vt = 1 + .7f * sd[i * 4 + 2];
                        ph[i] += om * dt; ax[i] += (.3f + 1.1f * sd[i * 4 + 1]) * (sd[i * 4] < .5f ? -1 : 1) * dt;
                        float phh = ph[i], axx = ax[i], c = Mathf.Cos(phh), gy0 = G.Ground(p[k3], p[k3 + 2], p[k3 + 1]), hf = .45f + .55f * SS(0, 2.5f, p[k3 + 1] - gy0);      // 贴近地面风小
                        float gl = tumble ? A * .5f : A * c, ux = Mathf.Cos(axx) * gl, uz = Mathf.Sin(axx) * gl;
                        float uy = -vt * (tumble ? .9f : .3f + .7f * c * c) + W.z * hf * (1.3f + 2.4f * Mathf.Sin(phh * .37f + sd[i * 4 + 2] * 20));      // 阵风里的上下翻卷, 净向上
                        float kk = 1 - Mathf.Exp(-4 * dt); v[k3] += (W.x * hf + ux - v[k3]) * kk; v[k3 + 1] += (uy - v[k3 + 1]) * kk; v[k3 + 2] += (W.y * hf + uz - v[k3 + 2]) * kk;
                        p[k3] += v[k3] * dt; p[k3 + 1] += v[k3 + 1] * dt; p[k3 + 2] += v[k3 + 2] * dt;
                        float gy = G.Ground(p[k3], p[k3 + 2], p[k3 + 1]);
                        if (G.@out) st[i] = ST_IDLE;
                        else if (p[k3 + 1] <= gy + .02f) { if (G.water) { p[k3 + 1] = gy; st[i] = ST_FLOAT; yaw[i] = axx; } else Rest(i, gy, 0); }
                        else { QMul(QAxis(QA, 1, -axx), QAxis(QB, 2, tumble ? phh * 1.7f : .95f * Mathf.Sin(phh)), QC); QMul(QC, QAxis(QB, 0, .35f * Mathf.Sin(2 * phh + 1)), QA); SetQ(i, QA); }
                    }
                    else if (s == ST_SLIDE)
                    {      // 贴地滚: 顺风走, 边走边翻; 撞上墙根 / 台阶就停下, 滚出台沿就飘下去, 滚进水里就漂走
                        air++; float vx = W.x * .42f, vz = W.y * .42f, nx = p[k3] + vx * dt, nz = p[k3 + 2] + vz * dt, y = p[k3 + 1], g2 = G.Ground(nx, nz, y + .1f);
                        if (G.@out) st[i] = ST_IDLE;
                        else if (G.water) { p[k3] = nx; p[k3 + 2] = nz; p[k3 + 1] = g2; st[i] = ST_FLOAT; }
                        else if (g2 > y + .08f) { G.Ground(p[k3], p[k3 + 2], y + .1f); Rest(i, y - .012f, .08f); thr[i] = Mathf.Min(12, thr[i] + 2.5f); }
                        else if (g2 < y - .3f) { p[k3] = nx; p[k3 + 2] = nz; Kick(i, vx, 0, vz); }
                        else if (ws < thr[i] * .7f) Rest(i, g2, 0);
                        else if (W.z > .4f && MR() < dt * .5f) Kick(i, W.x * .5f, 1.5f + 2 * MR(), W.y * .5f);
                        else { ph[i] += ws * .42f / .07f * dt; p[k3] = nx; p[k3 + 2] = nz; p[k3 + 1] = g2 + .03f + .05f * Mathf.Abs(Mathf.Sin(ph[i] * .5f)); QMul(QAxis(QA, 1, Mathf.Atan2(-vz, vx) + 1.5708f), QAxis(QB, 0, ph[i]), QC); SetQ(i, QC); }
                    }
                    else
                    {      // 漂在水上: 跟着水流走(潭里很慢, 滩上很快), 风也推一点; 漂到跌水口就掉下去, 搁浅就留在岸边
                        G.Ground(p[k3], p[k3 + 2], p[k3 + 1] + .1f); float nx = p[k3] + (G.fx + W.x * .025f) * dt, nz = p[k3 + 2] + (G.fz + W.y * .025f) * dt;
                        foreach (var R in Rocks) { float dx = nx - R.x, dz = nz - R.y, d = Mathf.Sqrt(dx * dx + dz * dz), rr = R.z * 1.1f; if (d < rr && d > 1e-4f) { nx = R.x + dx / d * rr; nz = R.y + dz / d * rr; } }
                        float g2 = G.Ground(nx, nz, p[k3 + 1] + .1f);
                        if (G.@out) st[i] = ST_IDLE;
                        else if (!G.water) { if (g2 < p[k3 + 1] - .3f) { p[k3] = nx; p[k3 + 2] = nz; Kick(i, G.fx, 0, G.fz); } else if (MR() < dt * .3f) { p[k3] = nx; p[k3 + 2] = nz; Rest(i, g2, 0); } }
                        else { p[k3] = nx; p[k3 + 2] = nz; p[k3 + 1] = g2 + .012f; yaw[i] += (sd[i * 4] - .5f) * .5f * dt; QMul(QAxis(QA, 1, yaw[i]), QAxis(QB, 0, .06f * Mathf.Sin(t * 2 + sd[i * 4 + 1] * 30)), QC); SetQ(i, QC); }
                    }
                    Write(i);
                }
                Idle = idle; Air = air;
            }
            /// <summary>扰动源(人走过 / 剑气掠过): 球心 (x,y,z)、速度、半径 R 之内的叶被带起 —— 顺着扰动方向 + 向外 + 向上。</summary>
            public void Disturb(float x, float y, float z, float vx, float vy, float vz, float R)
            {
                float sp = Mathf.Sqrt(vx * vx + vy * vy + vz * vz);
                for (int i = 0; i < n; i++)
                {
                    if (st[i] == ST_IDLE) continue; float dx = p[i * 3] - x, dy = p[i * 3 + 1] - y, dz = p[i * 3 + 2] - z, d2 = dx * dx + dy * dy + dz * dz; if (d2 > R * R) continue;
                    float d = Mathf.Sqrt(d2) + 1e-3f, f = 1 - d / R, k = .35f + .5f * MR();
                    if (st[i] == ST_FALL) { v[i * 3] += (vx * .5f + dx / d * 2) * f * .3f; v[i * 3 + 1] += f * .5f; v[i * 3 + 2] += (vz * .5f + dz / d * 2) * f * .3f; }
                    else if (MR() < .25f + f) Kick(i, vx * k + dx / d * 2.5f * f, 1 + (1.5f + sp * .25f) * f * MR() + vy * .5f, vz * k + dz / d * 2.5f * f);
                }
            }
            public void SetCount(int c) { n = Math.Min(N, c); Draw.Count = n; }
            public void Dispose() { Draw?.Dispose(); }
        }
    }
}
