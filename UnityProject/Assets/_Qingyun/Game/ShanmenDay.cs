using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Qingyun.Game
{
    /// <summary>
    /// 青云山门广场(场景 "plaza")的白昼: 日间天空(流云) + 高度雾/岚气 + 云影 + 随风草地与野花 + 落花。只改画面, 不碰碰撞/玩法。
    /// 由 EnvPolish.Apply("plaza") 调用; 每次换场景 EnvPolish.Apply 先调 Off(), 把天空盒与云影全局量还原, 其它场景画面不变。
    /// 山门本体是 ShanmenModel(shanmen.js 移植)。石台上不撒草: 草只由山岩着色器(QYSurf kind 5)长在山坡平处; 这里只留落花(着色器同 MeadowScene, MeadowKit 共享)。
    /// </summary>
    public static class ShanmenDay
    {
        /// <summary>山门白昼的天光, 与 Tools/WebLab/shanmen.js 的 U 一致。太阳从西南(出生点朝牌楼望去的左后方)高处照来。
        /// Sun 是 Unity 世界方向: JS uSunDir (-0.78, 0.42, 0.3) 的 z 取反。AmbSky/AmbGnd ≈ JS 半球光 + 天空环境图(0.55)折算的漫反射环境光。</summary>
        public static MeadowKit.Day Params()
        {
            return new MeadowKit.Day
            {
                Sun = new Vector3(-0.78f, 0.42f, -0.3f),
                SunCol = new Color(1.6f, 1.36f, 1.04f), CloudShade = 0.5f,
                AmbSky = new Color(0.38f, 0.53f, 0.8f), AmbGnd = new Color(0.47f, 0.47f, 0.5f),      // 半球光 天(0.5,.66,1)×0.72 / 地(0.52,.42,.3)×0.72 比旧值(×0.6, 地 .3,.27,.22)多出的部分, 叠到旧折算值上
                Fog = new Color(0.52f, 0.63f, 0.78f), Density = 0.00042f, Scatter = new Color(1.0f, 0.88f, 0.7f), ScatterPow = 6f,
                FogBase = -34f, FogFalloff = 0.045f, GroundFog = 0.0045f, FogMax = 0.84f,
                SkyTop = new Color(0.13f, 0.34f, 0.74f), SkyHor = new Color(0.62f, 0.78f, 0.95f),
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
            if (_cur != null) { if (RenderSettings.skybox == _cur.Sky && _cur.SavedSky != null) RenderSettings.skybox = _cur.SavedSky; if (_cur.SunSet && RenderSettings.sun == Scenery.Sun) { RenderSettings.sun = _cur.SavedSun; _cur.SunSet = false; } _cur.Active = false; _cur = null; }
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
                sun.shadows = LightShadows.Soft; sun.shadowStrength = 1f; sun.shadowBias = 0.06f; sun.shadowNormalBias = 0.5f;
            }
            var fill = root.Find("fillLight"); if (fill != null) { var L = fill.GetComponent<Light>(); if (L != null) { L.color = new Color(0.62f, 0.74f, 0.92f); L.intensity = 0.22f; } }
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.5f, 0.55f, 0.62f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogColor = new Color(0.64f, 0.73f, 0.83f); RenderSettings.fogDensity = 0.0024f;

            var drv = new GameObject("shanmenDay").AddComponent<Driver>(); drv.transform.SetParent(root, false);
            drv.SavedSky = RenderSettings.skybox; drv.Sky = BuildKit.KitSky(new Color(1.15f, 1.1155f, 1.058f), new Color(0.6f, 0.66f, 0.77f), 0f) ?? MeadowKit.SkyMat(); if (drv.Sky != null) RenderSettings.skybox = drv.Sky;      // 与网页 shanmen.js 同一套天空(kit.js skyMat)

            // 夜景专属: 月亮收起; 云海/雾盘换成日光下的白云
            var moon = root.Find("moon2"); if (moon != null) moon.gameObject.SetActive(false);
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c.name == "cloudSea") foreach (var r in c.GetComponentsInChildren<Renderer>(true)) { var m = r.sharedMaterial; if (m != null && m.HasProperty("_Color")) { var k = m.GetColor("_Color"); m.SetColor("_Color", new Color(0.86f, 0.9f, 0.95f, k.a * 0.85f)); } }
                if (c.name == "mistFloor") { var r = c.GetComponent<Renderer>(); if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor")) r.sharedMaterial.SetColor("_BaseColor", new Color(0.8f, 0.86f, 0.92f, 0.96f)); }
            }

            BuildPetals(drv, gshader);      // 石台上不长草: 草只由山岩着色器(QYSurf kind 5)画在山坡平处; 这里只留落花
            // URP 投影用的主光取 RenderSettings.sun: 编辑器场景里自带的 "Directional Light"(正午角度)若占着它, 影子方向就与着色器里的太阳(Sun)对不上 → 指到 Scenery.Sun, 离场还原
            if (sun != null && RenderSettings.sun != sun) { drv.SavedSun = RenderSettings.sun; drv.SunSet = true; RenderSettings.sun = sun; }
            _cur = drv; drv.Active = true;
            Debug.Log("[ShanmenDay] grass=" + drv.GrassCount + " flowers=" + drv.FlowerCount + " in " + sw.ElapsedMilliseconds + "ms");
        }

        // ---------------- 落花(石台上不再撒草和野花; 山坡上的草由 QYSurf 山岩着色器画) ----------------
        static void BuildPetals(Driver drv, Shader gshader)
        {
            var rng = new System.Random(20261204);
            var pl = new MeadowKit.Layer(MeadowKit.QuadMesh(), gshader, "_KIND_PETAL", MeadowKit.Petals(rng, 420), 0f);
            pl.Mat.SetVector("_PetalBox", new Vector4(40, 14, 40, 0)); pl.Mat.SetVector("_PetalTint", new Vector4(1.0f, 0.66f, 0.76f, 0));
            drv.Layers.Add(pl); drv.Petal = pl.Mat;
        }

        [DefaultExecutionOrder(5000)]
        class Driver : MonoBehaviour
        {
            public bool Active; public Material Sky, SavedSky, Petal; public int GrassCount, FlowerCount; public Light SavedSun; public bool SunSet;
            public readonly List<MeadowKit.Layer> Layers = new List<MeadowKit.Layer>(); public readonly List<Object> Owned = new List<Object>();
            void LateUpdate()
            {
                if (!Active || MeadowScene.On || NatureScene.On) return;      // 换场景后(Off)或草甸 / 自然效果展台打开时不画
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
                if (SunSet && RenderSettings.sun == Scenery.Sun) RenderSettings.sun = SavedSun;
            }
        }
    }
}
