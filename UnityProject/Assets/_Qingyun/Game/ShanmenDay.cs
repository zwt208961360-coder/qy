using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Qingyun.Game
{
    /// <summary>
    /// 青云山门广场(场景 "plaza")的白昼: 日间天空(流云) + 高度雾/岚气 + 云影 + 随风草地与野花 + 落花。只改画面, 不碰碰撞/玩法。
    /// 由 EnvPolish.Apply("plaza") 调用; 每次换场景 EnvPolish.Apply 先调 Off(), 把天空盒与云影全局量还原, 其它场景画面不变。
    /// 草只长在广场外圈(灯柱环以外、护栏以内)和浮岛顶上: 中轴石道、山门、台阶、石柱、灯笼、桥口都留空(按场景里实际物体的包围盒栅格化避让)。
    /// 实例数据与草/花/落花着色器同 MeadowScene(MeadowKit 共享)。
    /// </summary>
    public static class ShanmenDay
    {
        /// <summary>山门白昼的天光。太阳从左前方高处照来(出生点朝山门望去时草叶逆光透亮)。</summary>
        public static MeadowKit.Day Params()
        {
            return new MeadowKit.Day
            {
                Sun = new Vector3(-0.6f, 0.5f, 0.62f),
                SunCol = new Color(1.6f, 1.36f, 1.04f), CloudShade = 0.55f,
                AmbSky = new Color(0.4f, 0.48f, 0.6f), AmbGnd = new Color(0.22f, 0.23f, 0.2f),
                Fog = new Color(0.6f, 0.7f, 0.81f), Density = 0.0011f, Scatter = new Color(1.0f, 0.88f, 0.7f), ScatterPow = 6f,
                FogBase = -16f, FogFalloff = 0.05f, GroundFog = 0.006f, FogMax = 0.9f,
                SkyTop = new Color(0.2f, 0.42f, 0.74f), SkyHor = new Color(0.66f, 0.78f, 0.9f),
                Cloud = 0.56f, CloudSpeed = 0.012f, CloudScale = 1.0f, Horizon = 7f,
                CloudCol = new Color(0.55f, 0.6f, 0.7f), CloudLit = new Color(1.0f, 0.97f, 0.92f),
                WindDir = new Vector2(0.8f, 0.6f), Wind = 0.9f, Gust = 0.35f,
                Atmo = new Vector4(1f, 0.6f, 0.6f, 0.72f),      // 布景走氛围路径: 细节噪声 / 墙脚压暗 / 主光阴影
            };
        }

        static Driver _cur;
        public static bool DrawGrass = true;

        /// <summary>AutoShot "shanmen grass 0|1 | shadow 0|1 | atmo 0|1": 同场景对比帧率用。</summary>
        public static string Command(string[] a)
        {
            if (a.Length > 1 && a[1] == "probe")
            {   // 列出覆盖镜头前地面、顶面在 -0.3..0.6 米之间的大物体(查地面上那层东西是谁)
                string o = ""; var cam = Camera.main; if (cam == null) return "";
                var at = cam.transform.position + cam.transform.forward * 6f;
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    var b = r.bounds; if (!r.enabled || b.max.y < -0.3f || b.max.y > 0.6f || b.min.x > at.x || b.max.x < at.x || b.min.z > at.z || b.max.z < at.z) continue;
                    string path = r.name; var tr = r.transform.parent; int n = 0; while (tr != null && n++ < 4) { path = tr.name + "/" + path; tr = tr.parent; }
                    o += path + " top=" + b.max.y.ToString("F3") + " size=" + b.size + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.shader.name : "-") + " | ";
                }
                return "probe@" + at + ": " + o;
            }
            if (a.Length < 3) return "shanmen ? | "; bool on = a[2] == "1";
            if (a[1] == "grass") DrawGrass = on;
            else if (a[1] == "shadow" && Scenery.Sun != null) Scenery.Sun.shadows = on ? LightShadows.Soft : LightShadows.None;
            else if (a[1] == "turf" || a[1] == "cloudSea" || a[1] == "mistFloor") { foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name == a[1]) foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = on; }
            else if (a[1] == "atmo") Shader.SetGlobalVector("_QYAtmo", on ? Params().Atmo : Vector4.zero);
            return "shanmen " + a[1] + "=" + on + " | ";
        }

        /// <summary>每次换场景先调(EnvPolish.Apply): 还原天空盒, 关掉布景云影(_QYSunCol.a), 旧草地停画(资源随旧场景根销毁释放)。</summary>
        public static void Off()
        {
            if (_cur != null) { if (RenderSettings.skybox == _cur.Sky && _cur.SavedSky != null) RenderSettings.skybox = _cur.SavedSky; _cur.Active = false; _cur = null; }
            Shader.SetGlobalVector("_QYSunCol", Vector4.zero);
        }

        /// <summary>给广场场景根加白昼。root = Art.BuildNightBattle("plaza") 的根(已挂好山门/台阶/灯柱)。</summary>
        public static void Apply(Transform root)
        {
            var gshader = Shader.Find("Qingyun/MeadowGrass");
            if (root == null || gshader == null || !SystemInfo.supportsComputeShaders) return;      // 间接实例化要 StructuredBuffer
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var d = Params(); MeadowKit.ApplyDay(d);

            // 灯光: 主光对齐天空里的太阳; 夜里的冷色补光改成淡天光; 角色(QYChar)与旧着色器走引擎雾和平光环境光, 一并换成白昼
            var sun = Scenery.Sun;
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.LookRotation(-d.Sun.normalized, Vector3.up); sun.color = new Color(1f, 0.92f, 0.8f); sun.intensity = 1.3f;
                sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.72f; sun.shadowBias = 0.06f; sun.shadowNormalBias = 0.5f;
            }
            var fill = root.Find("fillLight"); if (fill != null) { var L = fill.GetComponent<Light>(); if (L != null) { L.color = new Color(0.62f, 0.74f, 0.92f); L.intensity = 0.22f; } }
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.5f, 0.55f, 0.62f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogColor = new Color(0.64f, 0.73f, 0.83f); RenderSettings.fogDensity = 0.0024f;

            var drv = new GameObject("shanmenDay").AddComponent<Driver>(); drv.transform.SetParent(root, false);
            drv.SavedSky = RenderSettings.skybox; drv.Sky = MeadowKit.SkyMat(); if (drv.Sky != null) RenderSettings.skybox = drv.Sky;

            // 夜景专属: 月亮收起; 云海/雾盘换成日光下的白云
            var moon = root.Find("moon2"); if (moon != null) moon.gameObject.SetActive(false);
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c.name == "cloudSea") foreach (var r in c.GetComponentsInChildren<Renderer>(true)) { var m = r.sharedMaterial; if (m != null && m.HasProperty("_Color")) { var k = m.GetColor("_Color"); m.SetColor("_Color", new Color(0.86f, 0.9f, 0.95f, k.a * 0.85f)); } }
                if (c.name == "mistFloor") { var r = c.GetComponent<Renderer>(); if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor")) r.sharedMaterial.SetColor("_BaseColor", new Color(0.8f, 0.86f, 0.92f, 0.96f)); }
            }

            BuildGround(root, drv, gshader, d);
            _cur = drv; drv.Active = true;
            Debug.Log("[ShanmenDay] grass=" + drv.GrassCount + " flowers=" + drv.FlowerCount + " in " + sw.ElapsedMilliseconds + "ms");
        }

        // ---------------- 可长草的地面: 广场外圈 + 浮岛顶 ----------------
        /// <summary>一块水平地面(Unity 坐标): 顶面高度 Y, 圆心 C, 半径 R; Block 为避让栅格(场景物体包围盒落在这块地上的部分)。</summary>
        class Patch
        {
            public Vector2 C; public float Y, R, Cell = 0.25f; public int N; public bool[] Block;
            public Patch(Vector2 c, float y, float r) { C = c; Y = y; R = r; N = Mathf.CeilToInt(r * 2 / Cell) + 1; Block = new bool[N * N]; }
            public void Mark(Bounds b, float pad)
            {
                if (b.min.y > Y + 0.8f || b.max.y < Y - 0.05f) return;      // 悬在头顶(门楣/灯)或埋在地下的不挡草
                int x0 = Mathf.FloorToInt((b.min.x - pad - C.x + R) / Cell), x1 = Mathf.CeilToInt((b.max.x + pad - C.x + R) / Cell);
                int z0 = Mathf.FloorToInt((b.min.z - pad - C.y + R) / Cell), z1 = Mathf.CeilToInt((b.max.z + pad - C.y + R) / Cell);
                for (int z = Mathf.Max(0, z0); z <= Mathf.Min(N - 1, z1); z++) for (int x = Mathf.Max(0, x0); x <= Mathf.Min(N - 1, x1); x++) Block[z * N + x] = true;
            }
            public bool Blocked(float x, float z)
            {
                int ix = Mathf.FloorToInt((x - C.x + R) / Cell), iz = Mathf.FloorToInt((z - C.y + R) / Cell);
                return ix < 0 || iz < 0 || ix >= N || iz >= N || Block[iz * N + ix];
            }
        }

        // 不当作障碍的: 地面本身、半透明雾/云、护栏(草带外沿已收在护栏内侧)、远山
        static readonly HashSet<string> Skip = new HashSet<string> { "platform", "underrock", "inlay", "inlay2", "glowRing", "mistFloor", "rim", "rail", "hazeRing", "grass", "under", "waterfall", "arraySigil", "arrayBead" };

        static float Lawn(float x, float z) { return Mathf.PerlinNoise(x * 0.07f + 13.1f, z * 0.07f + 7.7f) * 0.7f + Mathf.PerlinNoise(x * 0.23f + 3.3f, z * 0.23f + 1.9f) * 0.3f; }
        static float SStep(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        const float LawnIn = 29.5f, Corridor = 4.2f;      // 草带内缘(灯柱环 r=27 以外, 留出灯座) / 中轴石道半宽(山门、台阶、桥口都在 x≈0 上)

        static void BuildGround(Transform root, Driver drv, Shader gshader, MeadowKit.Day d)
        {
            var patches = new List<Patch>(); var plaza = -1;
            var plat = root.Find("platform");
            if (plat != null) { var b = plat.GetComponent<Renderer>().bounds; plaza = patches.Count; patches.Add(new Patch(new Vector2(b.center.x, b.center.z), b.max.y, b.extents.x - 1.1f)); }
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i); if (c.name != "island" || !c.gameObject.activeInHierarchy) continue;
                var g = c.Find("grass"); if (g == null) continue; var b = g.GetComponent<Renderer>().bounds;
                patches.Add(new Patch(new Vector2(b.center.x, b.center.z), b.max.y, b.extents.x * 0.94f));
            }
            // 避让: 场景里所有落在这些地面上的实体(石柱座、山门柱、台阶、灯笼、旗杆、松树、亭子…)
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (Skip.Contains(r.name) || r.transform.parent != null && r.transform.parent.name == "cloudSea") continue;
                var b = r.bounds; if (b.size.x > 14f || b.size.z > 14f) continue;
                foreach (var p in patches)
                    if (Mathf.Abs(b.center.x - p.C.x) < p.R + b.extents.x && Mathf.Abs(b.center.z - p.C.y) < p.R + b.extents.z) p.Mark(b, 0.3f);
            }

            var rng = new System.Random(20261204);
            var grass = new MeadowKit.Inst(150000); var flowers = new MeadowKit.Inst(3000);
            var turfV = new List<Vector3>(); var turfT = new List<int>();
            for (int pi = 0; pi < patches.Count; pi++)
            {
                var p = patches[pi]; bool isPlaza = pi == plaza;
                float rIn = isPlaza ? LawnIn : 0f, area = Mathf.PI * (p.R * p.R - rIn * rIn);
                int tries = (int)(area * (isPlaza ? 58f : 46f));
                for (int k = 0; k < tries; k++)
                {
                    float a = (float)(rng.NextDouble() * Mathf.PI * 2), rr = Mathf.Sqrt(Mathf.Lerp(rIn * rIn, p.R * p.R, (float)rng.NextDouble()));
                    float x = p.C.x + Mathf.Cos(a) * rr, z = p.C.y + Mathf.Sin(a) * rr;
                    if (p.Blocked(x, z)) continue;
                    float keep;
                    if (isPlaza)
                    {
                        if (Mathf.Abs(x - p.C.x) < Corridor) continue;
                        keep = SStep(0.3f, 0.42f, Lawn(x, z)) * SStep(LawnIn, LawnIn + 1.5f, rr);
                    }
                    else keep = SStep(p.R, p.R * 0.8f, rr);
                    if (rng.NextDouble() > keep) continue;
                    grass.Add(rng, x, p.Y + 0.012f, -z);
                    if (rng.NextDouble() < 0.02 && Mathf.PerlinNoise(x * 0.11f + 40f, z * 0.11f + 9f) > 0.5f) flowers.Add(rng, x, p.Y + 0.012f, -z);
                }
                if (isPlaza) Turf(p, turfV, turfT);
            }

            // 草皮: 广场外圈草下面铺一层地皮(MeadowTerrain 着色器, 与草同色系), 草叶略伸出地皮边缘盖住接缝
            if (turfV.Count > 0)
            {
                var tm = new Mesh { name = "shanmenTurf", indexFormat = IndexFormat.UInt32 }; tm.SetVertices(turfV); tm.SetTriangles(turfT, 0);
                var nrm = new Vector3[turfV.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.up; tm.normals = nrm; tm.RecalculateBounds();
                var go = new GameObject("turf"); go.transform.SetParent(drv.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = tm; var mr = go.AddComponent<MeshRenderer>();
                var tmat = new Material(Shader.Find("Qingyun/MeadowTerrain")) { name = "shanmenTurf" }; mr.sharedMaterial = tmat;
                mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                drv.Owned.Add(tm); drv.Owned.Add(tmat);
            }

            var gl = new MeadowKit.Layer(MeadowKit.BladeMesh(), gshader, "_KIND_GRASS", grass, 12f) { LodNear = 28f, LodFar = 85f, LodMin = 0.3f, Cull = 125f };
            var fl = new MeadowKit.Layer(MeadowKit.FlowerMesh(), gshader, "_KIND_FLOWER", flowers, 12f) { LodNear = 30f, LodFar = 80f, LodMin = 0.4f, Cull = 100f };
            var pl = new MeadowKit.Layer(MeadowKit.QuadMesh(), gshader, "_KIND_PETAL", MeadowKit.Petals(rng, 420), 0f);
            gl.Mat.SetVector("_CamFade", new Vector4(95f, 125f, 0, 0)); gl.Mat.SetFloat("_GrassH", 0.9f); gl.Mat.SetVector("_GrassTint", new Vector4(0.95f, 1.0f, 0.92f, 0));
            fl.Mat.SetVector("_CamFade", new Vector4(80f, 100f, 0, 0)); fl.Mat.SetFloat("_GrassH", 0.8f);
            pl.Mat.SetVector("_PetalBox", new Vector4(40, 14, 40, 0)); pl.Mat.SetVector("_PetalTint", new Vector4(1.0f, 0.66f, 0.76f, 0));
            drv.Layers.Add(gl); drv.Layers.Add(fl); drv.Layers.Add(pl); drv.Petal = pl.Mat;
            drv.GrassCount = grass.N; drv.FlowerCount = flowers.N;
        }

        /// <summary>草皮网格: 0.5 米一格, 草带内(避开障碍、石道)且草密处才铺。</summary>
        static void Turf(Patch p, List<Vector3> v, List<int> t)
        {
            const float S = 0.5f; float y = p.Y + 0.012f; int n = Mathf.CeilToInt(p.R * 2 / S);
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                float x0 = p.C.x - p.R + i * S, z0 = p.C.y - p.R + j * S, cx = x0 + S * 0.5f, cz = z0 + S * 0.5f;
                float rr = Vector2.Distance(new Vector2(cx, cz), p.C);
                if (rr < LawnIn + 0.6f || rr > p.R - 0.3f || Mathf.Abs(cx - p.C.x) < Corridor + 0.4f || Lawn(cx, cz) < 0.38f) continue;
                if (p.Blocked(cx - S * 0.5f, cz - S * 0.5f) || p.Blocked(cx + S * 0.49f, cz + S * 0.49f) || p.Blocked(cx, cz)) continue;
                int b = v.Count; v.Add(new Vector3(x0, y, z0)); v.Add(new Vector3(x0, y, z0 + S)); v.Add(new Vector3(x0 + S, y, z0 + S)); v.Add(new Vector3(x0 + S, y, z0));
                t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);
            }
        }

        [DefaultExecutionOrder(5000)]
        class Driver : MonoBehaviour
        {
            public bool Active; public Material Sky, SavedSky, Petal; public int GrassCount, FlowerCount;
            public readonly List<MeadowKit.Layer> Layers = new List<MeadowKit.Layer>(); public readonly List<Object> Owned = new List<Object>();
            void LateUpdate()
            {
                if (!Active || MeadowScene.On) return;      // 换场景后(Off)或草甸展台打开时不画
                Shader.SetGlobalFloat("_QYTime", Time.time);
                var cam = Camera.main; if (cam == null) return;
                var p = cam.transform.position; Petal.SetVector("_PetalCenter", new Vector4(p.x, p.y + 2, -p.z, 0));      // web 空间
                if (DrawGrass) foreach (var l in Layers) l.Draw(cam);
            }
            void OnDestroy()
            {
                if (_cur == this) Off();
                foreach (var l in Layers) l.Dispose(); Layers.Clear();
                foreach (var o in Owned) if (o != null) Destroy(o);
                if (Sky != null) { if (RenderSettings.skybox == Sky) RenderSettings.skybox = SavedSky; Destroy(Sky); }
            }
        }
    }
}
