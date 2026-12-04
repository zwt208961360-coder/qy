using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Qingyun.Game
{
    /// <summary>
    /// 日间草甸展台(WebLab/lab.js 的 Unity 移植): 山体高度场 + 草(42 万叶, GPU 间接实例化) + 花 + 池塘 + 落花 + 日间天空。
    /// AutoShot: "meadow" 显示(隐藏当前场景所有 Renderer/Canvas), "meadow off" 还原, "meadow time N|off" 固定/恢复时间,
    /// "meadow ground x z tx tz [eye] [ty]" 用 web 坐标(与 lab.js 的 LAB.ground 相同, Z 取反由此处完成)设机位(走 AutoShot.CamAt)。
    /// 世界约定: Unity 左手系, unity.z = -web.z; 着色器内部全部在 web 空间(qyW)里取样噪声, 画面与网页版同向。
    /// </summary>
    public static class MeadowScene
    {
        // ---------------- 与 lab.js 同一套 CPU 高度场 ----------------
        static double Fr(double x) { return x - Math.Floor(x); }
        static double Hash3(double x, double y, double z) { x = Fr(x * 0.3183099 + 0.1) * 17; y = Fr(y * 0.3183099 + 0.1) * 17; z = Fr(z * 0.3183099 + 0.1) * 17; return Fr(x * y * z * (x + y + z)); }
        static double Noise3(double x, double y, double z)
        {
            double ix = Math.Floor(x), iy = Math.Floor(y), iz = Math.Floor(z), fx = x - ix, fy = y - iy, fz = z - iz;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
            double h000 = Hash3(ix, iy, iz), h100 = Hash3(ix + 1, iy, iz), h010 = Hash3(ix, iy + 1, iz), h110 = Hash3(ix + 1, iy + 1, iz);
            double h001 = Hash3(ix, iy, iz + 1), h101 = Hash3(ix + 1, iy, iz + 1), h011 = Hash3(ix, iy + 1, iz + 1), h111 = Hash3(ix + 1, iy + 1, iz + 1);
            double a = h000 + (h100 - h000) * fx, b = h010 + (h110 - h010) * fx, c = h001 + (h101 - h001) * fx, d = h011 + (h111 - h011) * fx;
            double e = a + (b - a) * fy, f = c + (d - c) * fy; return e + (f - e) * fz;
        }
        static double SStep(double a, double b, double x) { double t = Math.Min(1, Math.Max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t); }
        const double PondX = 16, PondZ = 6, PondR = 11, WaterY = -0.75;
        /// <summary>web 坐标下的地形高度(x, z 均为 web 空间, 即 Unity z 取反后)。</summary>
        public static double HeightAt(double x, double z)
        {
            double r = Math.Sqrt(x * x + z * z), mount = 0;
            if (r > 55)
            {
                double ridged = 0, amp = 1, f = 0.006, sum = 0;
                for (int i = 0; i < 5; i++) { double n = 1 - Math.Abs(Noise3(x * f + 31.7, i * 9.1, z * f + 12.3) * 2 - 1); ridged += n * n * amp; sum += amp; amp *= 0.5; f *= 2.05; }
                ridged /= sum;
                mount = SStep(55, 230, r) * (18 + ridged * 150) * (0.55 + 0.45 * Noise3(x * 0.0035, 3.3, z * 0.0035));
            }
            double roll = (Noise3(x * 0.03, 1.1, z * 0.03) - 0.5) * 3.2 + (Noise3(x * 0.11, 5.1, z * 0.11) - 0.5) * 0.6;
            double pd = Math.Sqrt((x - PondX) * (x - PondX) + (z - PondZ) * (z - PondZ)); double pond = -2.6 * (1 - SStep(PondR * 0.45, PondR * 1.25, pd));
            return mount + roll * SStep(6, 40, r + 20) + pond;
        }
        static double SlopeAt(double x, double z) { double a = HeightAt(x + 0.5, z) - HeightAt(x - 0.5, z), b = HeightAt(x, z + 0.5) - HeightAt(x, z - 0.5); return Math.Sqrt(a * a + b * b); }
        static bool GrassOK(double x, double z) { double dx = x - PondX, dz = z - PondZ; return Math.Sqrt(dx * dx + dz * dz) > PondR * 1.02 && SlopeAt(x, z) < 0.6; }

        // ---------------- 状态 ----------------
        class State
        {
            public GameObject Root; public Driver Drv;
            public readonly List<Renderer> HiddenR = new List<Renderer>(); public readonly List<Canvas> HiddenC = new List<Canvas>();
            public Dictionary<string, Vector4> Saved; public Material SavedSky, Sky;
            public float Fov, Far, Near; public bool CamSaved;
            public readonly List<MeadowKit.Layer> Layers = new List<MeadowKit.Layer>(); public readonly List<Material> Mats = new List<Material>();
            public readonly List<UnityEngine.Object> Objs = new List<UnityEngine.Object>();
        }
        static State _s;
        public static float? FixedTime;
        public static bool On { get { return _s != null; } }

        /// <summary>AutoShot 入口: meadow | meadow off | meadow time N|off | meadow ground x z tx tz [eye] [ty]</summary>
        public static string Command(string[] a)
        {
            string sub = a.Length > 1 ? a[1] : "on";
            if (sub == "off") { Hide(); return "meadow off | "; }
            if (sub == "time") { FixedTime = a.Length > 2 && a[2] != "off" ? float.Parse(a[2]) : (float?)null; return "meadow time " + FixedTime + " | "; }
            if (sub == "ground")
            {
                double x = double.Parse(a[2]), z = double.Parse(a[3]), tx = double.Parse(a[4]), tz = double.Parse(a[5]), eye = a.Length > 6 ? double.Parse(a[6]) : 1.7;
                double y = Math.Max(HeightAt(x, z), WaterY) + eye, ty = a.Length > 7 ? double.Parse(a[7]) : Math.Max(HeightAt(tx, tz), WaterY) + 1.2;
                AutoShot.CamAt = true; AutoShot.CamAtP = new Vector3((float)x, (float)y, (float)-z); AutoShot.CamAtT = new Vector3((float)tx, (float)ty, (float)-tz);
                return "meadow ground eye=" + AutoShot.CamAtP + " | ";
            }
            if (_s == null) { var sw = System.Diagnostics.Stopwatch.StartNew(); Show(); return "meadow built in " + sw.ElapsedMilliseconds + "ms | "; }
            return "meadow already on | ";
        }

        static void Show()
        {
            var s = _s = new State();
            s.Saved = MeadowKit.SaveGlobals();
            s.Root = new GameObject("MeadowScene");
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.enabled) { s.HiddenR.Add(r); r.enabled = false; }
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.enabled) { s.HiddenC.Add(c); c.enabled = false; }

            // 共享参数(lab.js U), 太阳方向 web(-0.45,0.42,-0.78) → Unity z 取反; 默认值即 lab.js 的草甸
            MeadowKit.ApplyDay(new MeadowKit.Day());

            var cam = Camera.main;
            if (cam != null) { s.Fov = cam.fieldOfView; s.Far = cam.farClipPlane; s.Near = cam.nearClipPlane; s.CamSaved = true; }

            var tr = s.Root.transform;
            // 天空: 用天空盒(原先的天空球画在 Background 队列、不写深度, 随后场景原有的夜空天空盒在空深度处把它整片盖掉 → 截图里是深蓝夜空)
            s.SavedSky = RenderSettings.skybox; s.Sky = MeadowKit.SkyMat(); if (s.Sky != null) { s.Mats.Add(s.Sky); RenderSettings.skybox = s.Sky; }
            // 山体
            var terrain = new GameObject("terrain"); terrain.transform.SetParent(tr, false);
            var tmesh = BuildTerrain(); s.Objs.Add(tmesh);
            terrain.AddComponent<MeshFilter>().sharedMesh = tmesh; Setup(terrain.AddComponent<MeshRenderer>(), Mk(s, Shader.Find("Qingyun/MeadowTerrain")));
            // 水
            var water = new GameObject("water"); water.transform.SetParent(tr, false);
            var wmesh = MeadowKit.Disc((float)(PondR * 1.3), 64); s.Objs.Add(wmesh);
            water.AddComponent<MeshFilter>().sharedMesh = wmesh; water.transform.position = new Vector3((float)PondX, (float)WaterY, (float)-PondZ);
            var wmat = Mk(s, Shader.Find("Qingyun/MeadowWater")); wmat.SetVector("_Pond", new Vector4((float)PondX, (float)PondZ, (float)PondR, 0)); wmat.renderQueue = 3002;
            Setup(water.AddComponent<MeshRenderer>(), wmat);

            // 草 / 花 / 落花: 间接实例化(分块)
            var rng = new System.Random(20260101);
            var grass = Scatter(rng, 420000, 52, (x, y, z) => GrassOK(x, z));
            var flowers = Scatter(rng, 2600, 58, (x, y, z) => GrassOK(x, z) && Noise3(x * 0.05 + 7, 2, z * 0.05 + 7) > 0.48);
            var petals = MeadowKit.Petals(rng, 520);
            var sh = Shader.Find("Qingyun/MeadowGrass");
            var d = s.Drv = s.Root.AddComponent<Driver>(); d.S = s;
            s.Layers.Add(new MeadowKit.Layer(MeadowKit.BladeMesh(), sh, "_KIND_GRASS", grass, 16f));
            s.Layers.Add(new MeadowKit.Layer(MeadowKit.FlowerMesh(), sh, "_KIND_FLOWER", flowers, 16f));
            var pl = new MeadowKit.Layer(MeadowKit.QuadMesh(), sh, "_KIND_PETAL", petals, 0f); s.Layers.Add(pl); d.Petal = pl.Mat;
            pl.Mat.SetVector("_PetalBox", new Vector4(46, 16, 46, 0)); pl.Mat.SetVector("_PetalTint", new Vector4(1.0f, 0.56f, 0.7f, 0));
            foreach (var l in s.Layers) l.Mat.SetVector("_Fade", new Vector4(0, 0, 40, 52));      // lab.js: 草在半径 40..52 间收矮
            Debug.Log("[Meadow] grass=" + grass.N + " flowers=" + flowers.N + " petals=" + petals.N);
        }

        static void Hide()
        {
            var s = _s; if (s == null) return; _s = null;
            foreach (var r in s.HiddenR) if (r != null) r.enabled = true;
            foreach (var c in s.HiddenC) if (c != null) c.enabled = true;
            MeadowKit.RestoreGlobals(s.Saved);
            if (RenderSettings.skybox == s.Sky) RenderSettings.skybox = s.SavedSky;
            var cam = Camera.main; if (cam != null && s.CamSaved) { cam.fieldOfView = s.Fov; cam.farClipPlane = s.Far; cam.nearClipPlane = s.Near; }
            AutoShot.CamAt = false; FixedTime = null;
            foreach (var l in s.Layers) l.Dispose();
            foreach (var m in s.Mats) if (m != null) UnityEngine.Object.Destroy(m);
            foreach (var o in s.Objs) if (o != null) UnityEngine.Object.Destroy(o);
            if (s.Root != null) UnityEngine.Object.Destroy(s.Root);
        }

        static Material Mk(State s, Shader sh) { var m = new Material(sh); s.Mats.Add(m); return m; }
        static void Setup(MeshRenderer r, Material m)
        {
            r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // ---------------- 几何 ----------------
        static Mesh BuildTerrain()
        {
            const int TN = 320; const float TS = 760f; int vn = TN + 1;
            var v = new Vector3[vn * vn]; var idx = new int[TN * TN * 6];
            for (int j = 0; j < vn; j++) for (int i = 0; i < vn; i++)
            {
                double x = -TS / 2 + TS * i / TN, z = -TS / 2 + TS * j / TN;      // web 坐标
                v[j * vn + i] = new Vector3((float)x, (float)HeightAt(x, z), (float)-z);
            }
            int k = 0;
            for (int j = 0; j < TN; j++) for (int i = 0; i < TN; i++)
            {
                // 网格 j 对应 web z 递增 = Unity z 递减; 按 Unity 顺时针为正面排列
                int a = j * vn + i, b = a + 1, c = a + vn, e = c + 1;      // a(i,j) b(i+1,j) c(i,j+1) e(i+1,j+1)
                idx[k++] = a; idx[k++] = b; idx[k++] = c;
                idx[k++] = b; idx[k++] = e; idx[k++] = c;
            }
            var m = new Mesh { name = "MeadowTerrain", indexFormat = IndexFormat.UInt32 };
            m.vertices = v; m.triangles = idx; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        // ---------------- 散布(web 空间, 种子固定) ----------------
        static MeadowKit.Inst Scatter(System.Random rng, int n, double radius, Func<double, double, double, bool> accept)
        {
            var inst = new MeadowKit.Inst(n); int tries = 0;
            while (inst.N < n && tries++ < n * 20)
            {
                double a = rng.NextDouble() * Math.PI * 2, r = Math.Pow(rng.NextDouble(), 0.72) * radius, x = Math.Cos(a) * r, z = Math.Sin(a) * r, y = HeightAt(x, z);
                if (!accept(x, y, z)) continue;
                inst.Add(rng, x, y, z);
            }
            return inst;
        }

        [DefaultExecutionOrder(5000)]
        class Driver : MonoBehaviour
        {
            public State S; public Material Petal;
            void LateUpdate()
            {
                if (S == null || _s != S) return;
                Shader.SetGlobalFloat("_QYTime", FixedTime ?? Time.time);
                var cam = Camera.main;
                if (cam != null)
                {
                    cam.fieldOfView = 55f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 3000f;      // lab.js: fov 55, near .1, far 3000
                    var p = cam.transform.position;
                    Petal.SetVector("_PetalCenter", new Vector4(p.x, p.y + 3, -p.z, 0));      // web 空间
                }
                foreach (var l in S.Layers) l.Draw(cam);
            }
        }
    }
}
