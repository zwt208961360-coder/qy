using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Qingyun.Game
{
    /// <summary>
    /// 日间草甸的共享零件(MeadowScene 展台与青云山门 ShanmenDay 共用):
    /// 草叶/花/花瓣网格, 实例数据(web 空间: unity.z 取反), 分块间接实例化(视锥剔除 + 远处按比例减株), 日间全局参数(QYAtmo.hlsl), 日间天空材质。
    /// </summary>
    public static class MeadowKit
    {
        // ---------------- 日间全局参数(QYAtmo.hlsl) ----------------
        public static readonly string[] VecGlobals = { "_QYAtmo", "_QYFogCol", "_QYFogScat", "_QYFogH", "_QYMoonDir", "_QYAmbSky", "_QYAmbGnd", "_QYCloud", "_QYCloudCol", "_QYSunCol", "_QYWind", "_QYSkyTop", "_QYSkyHor", "_QYCloudLit" };
        public static Dictionary<string, Vector4> SaveGlobals() { var d = new Dictionary<string, Vector4>(); foreach (var n in VecGlobals) d[n] = Shader.GetGlobalVector(n); return d; }
        public static void RestoreGlobals(Dictionary<string, Vector4> d) { if (d == null) return; foreach (var kv in d) Shader.SetGlobalVector(kv.Key, kv.Value); }
        public static void SetG(string n, Vector4 v) { Shader.SetGlobalVector(n, v); }
        static Vector4 V(Color c, float w) { return new Vector4(c.r, c.g, c.b, w); }

        /// <summary>日间天光参数(颜色为线性值; sun 为 Unity 世界里指向太阳的方向)。</summary>
        public class Day
        {
            public Vector3 Sun = new Vector3(-0.45f, 0.42f, 0.78f);
            public Color SunCol = new Color(1.7f, 1.42f, 1.05f); public float CloudShade;      // CloudShade: 场景布景(QYToon)的云影强度, 0 = 不加
            public Color AmbSky = new Color(0.3f, 0.4f, 0.56f), AmbGnd = new Color(0.14f, 0.17f, 0.12f);
            public Color Fog = new Color(0.56f, 0.68f, 0.8f); public float Density = 0.0006f;
            public Color Scatter = new Color(1.0f, 0.86f, 0.66f); public float ScatterPow = 6f;
            public float FogBase = -1f, FogFalloff = 0.1f, GroundFog = 0.003f, FogMax = 0.9f;
            public Color SkyTop = new Color(0.2f, 0.42f, 0.74f), SkyHor = new Color(0.7f, 0.8f, 0.88f);
            public float Cloud = 0.5f, CloudSpeed = 0.012f, CloudScale = 1.0f, Horizon = 7f;
            public Color CloudCol = new Color(0.52f, 0.58f, 0.68f), CloudLit = new Color(1.0f, 0.96f, 0.9f);
            public Vector2 WindDir = new Vector2(0.8f, 0.6f); public float Wind = 1.0f, Gust = 0.35f;      // 风向在 web 空间 xz
            /// <summary>Atmo: _QYAtmo(开关, 细节, 墙脚压暗, 阴影); 展台不开(全 0), 山门开(布景走氛围路径)。</summary>
            public Vector4 Atmo = Vector4.zero;
        }

        public static void ApplyDay(Day d)
        {
            var sun = d.Sun.normalized;
            SetG("_QYAtmo", d.Atmo);
            SetG("_QYMoonDir", new Vector4(sun.x, sun.y, sun.z, 0));
            SetG("_QYSunCol", V(d.SunCol, d.CloudShade));
            SetG("_QYAmbSky", V(d.AmbSky, 0)); SetG("_QYAmbGnd", V(d.AmbGnd, 0));
            SetG("_QYFogCol", V(d.Fog, d.Density)); SetG("_QYFogScat", V(d.Scatter, d.ScatterPow));
            SetG("_QYFogH", new Vector4(d.FogBase, d.FogFalloff, d.GroundFog, d.FogMax));
            SetG("_QYSkyTop", V(d.SkyTop, 0)); SetG("_QYSkyHor", V(d.SkyHor, 0));
            SetG("_QYCloud", new Vector4(d.Cloud, d.CloudSpeed, d.CloudScale, d.Horizon)); SetG("_QYCloudCol", V(d.CloudCol, 0)); SetG("_QYCloudLit", V(d.CloudLit, 0));
            SetG("_QYWind", new Vector4(d.WindDir.x, d.WindDir.y, d.Wind, d.Gust));
        }

        /// <summary>日间天空材质(Qingyun/DaySky), 作为 RenderSettings.skybox 用: 天空盒在不透明物之后、只画在深度为空的像素上。</summary>
        public static Material SkyMat() { var sh = Shader.Find("Qingyun/DaySky"); return sh != null ? new Material(sh) { name = "QYDaySky" } : null; }

        // ---------------- 网格 ----------------
        public static Mesh Disc(float r, int seg)
        {
            var v = new Vector3[seg + 2]; var t = new int[seg * 3]; v[0] = Vector3.zero;
            for (int i = 0; i <= seg; i++) { float a = i * Mathf.PI * 2 / seg; v[i + 1] = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); }
            for (int i = 0; i < seg; i++) { t[i * 3] = 0; t[i * 3 + 1] = i + 2; t[i * 3 + 2] = i + 1; }
            var m = new Mesh { name = "MeadowWater" }; m.vertices = v; m.triangles = t; m.RecalculateBounds(); return m;
        }

        public static Mesh BladeMesh()
        {
            const int seg = 5; var v = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
            for (int i = 0; i <= seg; i++) { float t = i / (float)seg, w = 0.5f * (1 - t * t * 0.92f); v.Add(new Vector3(-w, t, 0)); v.Add(new Vector3(w, t, 0)); uv.Add(new Vector2(0, t)); uv.Add(new Vector2(1, t)); }
            for (int i = 0; i < seg; i++) { int a = i * 2; idx.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }); }
            return Finish(new Mesh { name = "MeadowBlade" }, v, uv, idx);
        }

        public static Mesh FlowerMesh()
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
            Action<float, float> quad = (ax, az) =>
            {
                int b = v.Count; v.Add(new Vector3(-ax, 0.7f, -az)); v.Add(new Vector3(ax, 0.7f, az)); v.Add(new Vector3(ax, 1f, az)); v.Add(new Vector3(-ax, 1f, -az));
                uv.Add(new Vector2(0, .7f)); uv.Add(new Vector2(1, .7f)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1)); idx.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            };
            quad(0.5f, 0); quad(0, 0.5f);
            int s = v.Count; v.Add(new Vector3(-.04f, 0, 0)); v.Add(new Vector3(.04f, 0, 0)); v.Add(new Vector3(.04f, .72f, 0)); v.Add(new Vector3(-.04f, .72f, 0));
            uv.Add(new Vector2(.5f, 0)); uv.Add(new Vector2(.5f, 0)); uv.Add(new Vector2(.5f, .6f)); uv.Add(new Vector2(.5f, .6f)); idx.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            return Finish(new Mesh { name = "MeadowFlower" }, v, uv, idx);
        }

        public static Mesh QuadMesh()
        {
            var v = new List<Vector3> { new Vector3(-.5f, 0, 0), new Vector3(.5f, 0, 0), new Vector3(.5f, 1, 0), new Vector3(-.5f, 1, 0) };
            var uv = new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            return Finish(new Mesh { name = "MeadowPetal" }, v, uv, new List<int> { 0, 1, 2, 0, 2, 3 });
        }

        static Mesh Finish(Mesh m, List<Vector3> v, List<Vector2> uv, List<int> idx) { m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(idx, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 5000); return m; }

        // ---------------- 实例数据(web 空间, 每实例 8 float: off.xyz, rnd.x, rnd.yzw, 0) ----------------
        public class Inst
        {
            public float[] Data; public int N;
            public Inst(int cap) { Data = new float[Math.Max(1, cap) * 8]; }
            /// <summary>加一株: x,y,z 为 web 空间(Unity z 取反后)。</summary>
            public bool Add(System.Random rng, double x, double y, double z)
            {
                if ((N + 1) * 8 > Data.Length) return false;
                int o = N * 8; Data[o] = (float)x; Data[o + 1] = (float)y; Data[o + 2] = (float)z; Data[o + 3] = (float)rng.NextDouble();
                Data[o + 4] = (float)rng.NextDouble(); Data[o + 5] = (float)rng.NextDouble(); Data[o + 6] = (float)rng.NextDouble(); N++; return true;
            }
        }

        /// <summary>落花: 盒内单位坐标(着色器里按 _PetalBox 展开, 跟随镜头)。</summary>
        public static Inst Petals(System.Random rng, int n)
        {
            var p = new Inst(n);
            for (int i = 0; i < n; i++) { int o = i * 8; for (int j = 0; j < 3; j++) p.Data[o + j] = (float)rng.NextDouble(); p.Data[o + 3] = (float)rng.NextDouble(); for (int j = 4; j < 7; j++) p.Data[o + j] = (float)rng.NextDouble(); }
            p.N = n; return p;
        }

        // ---------------- 分块间接实例化 ----------------
        /// <summary>
        /// 一层实例(草/花/落花): 按 chunk 米的网格把实例分块(块内保持随机顺序, 所以取前 k 个就是均匀抽稀),
        /// 每帧对每块做视锥剔除 + 按距离减株, 写进同一个间接参数缓冲, 每个可见块一次 RenderMeshIndirect(_InstBase 走 MaterialPropertyBlock)。
        /// chunk ≤ 0: 不分块(落花盒子跟着镜头, 永远可见)。
        /// </summary>
        public class Layer : IDisposable
        {
            public Mesh Mesh; public Material Mat;
            public float LodNear = 1e6f, LodFar = 2e6f, LodMin = 1f, Cull = 1e6f;      // 距离 < LodNear 全量; 到 LodFar 降到 LodMin; > Cull 不画
            public int Total { get; private set; }
            GraphicsBuffer _data, _args; Bounds[] _bounds; int[] _start, _count; RenderParams[] _rp; GraphicsBuffer.IndirectDrawIndexedArgs[] _a; uint _idx;
            readonly Plane[] _planes = new Plane[6];

            public Layer(Mesh mesh, Shader sh, string keyword, Inst inst, float chunk, float pad = 1.5f)
            {
                Mesh = mesh; Mat = new Material(sh) { name = "QYMeadow" + keyword }; Mat.EnableKeyword(keyword);
                int n = Math.Max(1, inst.N); Total = inst.N; _idx = mesh.GetIndexCount(0);
                float[] data = inst.Data; List<int> starts = new List<int>(), counts = new List<int>(); var bounds = new List<Bounds>();
                if (chunk > 0 && inst.N > 0)
                {
                    // 计数排序: 按块重排(块内保持原顺序)
                    float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
                    for (int i = 0; i < inst.N; i++) { float x = data[i * 8], z = data[i * 8 + 2]; minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minZ = Math.Min(minZ, z); maxZ = Math.Max(maxZ, z); }
                    int gx = Math.Max(1, (int)Math.Ceiling((maxX - minX + 1e-3f) / chunk)), gz = Math.Max(1, (int)Math.Ceiling((maxZ - minZ + 1e-3f) / chunk));
                    var cell = new int[inst.N]; var cnt = new int[gx * gz];
                    for (int i = 0; i < inst.N; i++) { int cx = Math.Min(gx - 1, (int)((data[i * 8] - minX) / chunk)), cz = Math.Min(gz - 1, (int)((data[i * 8 + 2] - minZ) / chunk)); cell[i] = cz * gx + cx; cnt[cell[i]]++; }
                    var off = new int[gx * gz]; int acc = 0; for (int c = 0; c < off.Length; c++) { off[c] = acc; acc += cnt[c]; }
                    var sorted = new float[inst.N * 8]; var fill = (int[])off.Clone();
                    for (int i = 0; i < inst.N; i++) { Array.Copy(data, i * 8, sorted, fill[cell[i]] * 8, 8); fill[cell[i]]++; }
                    data = sorted;
                    for (int c = 0; c < cnt.Length; c++)
                    {
                        if (cnt[c] == 0) continue;
                        Vector3 lo = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), hi = -lo;
                        for (int i = off[c]; i < off[c] + cnt[c]; i++) { var p = new Vector3(data[i * 8], data[i * 8 + 1], -data[i * 8 + 2]); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
                        var b = new Bounds(); b.SetMinMax(lo - Vector3.one * pad, hi + Vector3.one * pad); bounds.Add(b); starts.Add(off[c]); counts.Add(cnt[c]);
                    }
                }
                else { starts.Add(0); counts.Add(inst.N); bounds.Add(new Bounds(Vector3.zero, Vector3.one * 1e5f)); }
                _start = starts.ToArray(); _count = counts.ToArray(); _bounds = bounds.ToArray();
                _data = new GraphicsBuffer(GraphicsBuffer.Target.Structured, n * 2, 16); _data.SetData(data, 0, 0, Math.Max(inst.N, 0) * 8);
                Mat.SetBuffer("_Inst", _data);
                _args = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, _start.Length, GraphicsBuffer.IndirectDrawIndexedArgs.size);
                _a = new GraphicsBuffer.IndirectDrawIndexedArgs[_start.Length]; _rp = new RenderParams[_start.Length];
                for (int c = 0; c < _start.Length; c++)
                {
                    var mpb = new MaterialPropertyBlock(); mpb.SetFloat("_InstBase", _start[c]);
                    _rp[c] = new RenderParams(Mat) { worldBounds = _bounds[c], shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, layer = 0, matProps = mpb };
                    _a[c] = new GraphicsBuffer.IndirectDrawIndexedArgs { indexCountPerInstance = _idx, instanceCount = (uint)_count[c] };
                }
                _args.SetData(_a);
            }

            /// <summary>每帧调用(LateUpdate)。返回本帧画出的实例数。</summary>
            public int Draw(Camera cam)
            {
                if (_data == null || Total == 0) return 0;
                Vector3 cp = cam != null ? cam.transform.position : Vector3.zero; bool cull = cam != null && _start.Length > 1;
                if (cull) GeometryUtility.CalculateFrustumPlanes(cam, _planes);
                int drawn = 0;
                for (int c = 0; c < _start.Length; c++)
                {
                    uint k = (uint)_count[c];
                    if (cull)
                    {
                        float d = Mathf.Sqrt(_bounds[c].SqrDistance(cp));
                        if (d > Cull || !GeometryUtility.TestPlanesAABB(_planes, _bounds[c])) k = 0;
                        else if (d > LodNear) k = (uint)Mathf.CeilToInt(_count[c] * Mathf.Lerp(1f, LodMin, Mathf.InverseLerp(LodNear, LodFar, d)));
                    }
                    _a[c].instanceCount = k; drawn += (int)k;
                }
                _args.SetData(_a);
                for (int c = 0; c < _start.Length; c++) if (_a[c].instanceCount > 0) Graphics.RenderMeshIndirect(_rp[c], Mesh, _args, 1, c);
                return drawn;
            }

            public void Dispose()
            {
                _data?.Release(); _args?.Release(); _data = _args = null;
                if (Mat != null) UnityEngine.Object.Destroy(Mat); if (Mesh != null) UnityEngine.Object.Destroy(Mesh); Mat = null; Mesh = null;
            }
        }
    }
}
