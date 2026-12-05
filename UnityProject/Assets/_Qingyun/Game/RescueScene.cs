using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;
using K = Qingyun.Game.BuildKit;
using N = Qingyun.Game.NatureKit;

namespace Qingyun.Game
{
    /// <summary>
    /// 正道第五章「锁龙涧」外观: 暮色深涧, 涧底碎石滩 + 一道浅溪, 两侧绝壁松林, 北方天际皇城灯火。
    /// 地形与碰撞同源(SuolongGorge); 树木按 80 米分块合并网格, 岩石共享材质。
    /// 飞舟(青鸾号)网格见 BuildBoat; 阵罩/阵眼/飞舟动画/过场镜头见 RescueView.cs(挂在场景根上)。
    /// </summary>
    public static class RescueScene
    {
        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, -z); }
        static Color[] Lin(Color[] c) { if (QualitySettings.activeColorSpace == ColorSpace.Linear) for (int i = 0; i < c.Length; i++) c[i] = c[i].linear; return c; }

        public static TownInfo Build(TownInfo info)
        {
            info.Name = "锁龙涧"; info.Radius = RT.DOME_R; var env = new GorgeEnv(); info.SpawnX = env.SpawnX; info.SpawnZ = env.SpawnZ; info.ExitX = 0; info.ExitZ = 999; info.ExitLabel = "";
            info.Spots.Add(new Vector2(info.SpawnX, info.SpawnZ));
            var root = new GameObject("Scene_SuolongGorge"); info.Root = root; var t = root.transform;
            // 暮色: 冷青天光 + 西南一线残阳
            Scenery.SetupLight(t, new Color(1f, .72f, .52f), 1.35f, new Color(.36f, .40f, .50f), new Color(.30f, .36f, .46f), .0032f, new Color(.22f, .32f, .5f));
            if (Scenery.Sun != null) Scenery.Sun.transform.rotation = Quaternion.Euler(22, 212, 0);
            EnvPolish.Sky(new Color(.07f, .10f, .22f), new Color(.30f, .34f, .48f), new Color(.92f, .58f, .40f), .25f);
            BuildNature(root);      // 地表 / 溪 / 石 / 草 / 落叶(NatureKit, 与 nature 演示台同一套); 碰撞仍是 SuolongGorge 那一份, 这里只换外观
            BuildEyeAltars(t);      // 崖上的松在 BuildNature 里(N.Pine); 旧的 BuildTrees(TownKit.Pine 方块)不再用
            BuildCity(t);
            if (Shader.Find("Qingyun/Fog") != null)
            {
                EnvPolish.HazeRing(t, Vector3.zero, 250f, -4f, 40f, new Color(.28f, .32f, .42f, .55f), 4f);
                EnvPolish.HazeRing(t, Vector3.zero, 380f, -10f, 110f, new Color(.34f, .36f, .46f, .9f), 3f);
            }
            root.AddComponent<RescueView>();
            return info;
        }

        // ------------------------------------------------------------ 自然外观(NatureKit / QYSurf 19~24, 与 nature 演示台同一套着色器)
        // 地表 = 溪谷地表(kind 23: 平处土草、陡处自动转崖面 + 路 / 滩) + 近水湿痕 / 河床卵石 / 积叶(QY_WET); 崖脚巨石 = 崖(kind 22); 碰撞石 / 碎石 = 卵石块(kind 24)。
        // 溪 = NatureKit 流水(沿 StreamX 每 2 米一个断面, 水面 = 溪床 + 0.45); 草 / 树冠 / 飘落叶 = GPU 实例化。全部是外观, 碰撞与站位仍取 SuolongGorge。
        const float BAKE = 680; const int BAKE_N = 512;      // 烘焙图: 以原点为中心 680 米见方(盖住整条涧), 512² ≈ 1.33 米一格
        static float SX(float z) => SuolongGorge.StreamX(z);
        static float HT(float x, float z) => SuolongGorge.Height(x, z);

        static void BuildNature(GameObject root)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); var t = root.transform; var drv = root.AddComponent<GorgeFx>(); var objs = drv.Objs;
            N.ResetMR(905); N.SetWind(.15f, 1f, 1.6f, 4.5f);      // 风顺着涧走
            // ---- 路与滩(全局 _QYRoad / _QYBeach; 种草摆石用同一份 RoadDist / BeachDist) ----
            N.Road.Clear(); N.RoadW.Clear(); N.Beach.Clear(); N.Rocks.Clear();
            N.AddRoad(0, 1.3f, .9f, -42, 56, -24, 34, -8, 20, -12, -8, -30, -30, -46, -42);      // 石板路: 飞舟落点 → 西岸两处阵眼
            N.AddRoad(1, .9f, 1, -8, 20, 14, 2, 30, -16, 48, -30);      // 土路: 落点 → 涉溪 → 东岸阵眼
            N.AddRoad(1, .9f, 1, -8, 20, 8, 48, 22, 74, 38, 92);
            N.AddRoad(1, .9f, 1, -12, -8, -14, -40, -8, -72, 0, -100);
            foreach (var b in new[] { new[] { -60f, 5, 8, 20 }, new[] { -20f, 4, 7, 18 }, new[] { 40f, 5, 6, 16 }, new[] { 110f, -4.5f, 7, 18 } }) N.AddBeach(SX(b[0]) + b[1], b[0], b[2], b[3]);      // 溪弯内侧的卵石滩
            N.ApplyRoads();
            bool Off(float x, float z, float m) => N.RoadDist(x, z) > m && N.BeachDist(x, z) > m * .5f;

            // ---- 溪的中心线: [x, z, 水面高, 半宽, 中心水深], 每 2 米一个 ----
            var pts = new List<float[]>(); for (float z = -334; z <= 334; z += 2) { float sx = SX(z); pts.Add(new[] { sx, z, HT(sx, z) + .45f, 4.2f, .45f }); }
            var STR = N.MakePath(pts.ToArray(), 2f);

            // ---- 网格(BuildKit, web 空间) ----
            K.Begin(905);
            { var g = K.Plane(480, 660, 240, 330); K.Apply(g, K.RotX(-Mathf.PI / 2)); for (int i = 0; i < g.V.Count; i++) { var p = g.V[i]; g.V[i] = new Vector3(p.x, HT(p.x, p.z), p.z); } K.Normals(g); K.Put("ground", g); }
            void Rock(float x, float y, float z, float r, float sq, string mk)
            {      // 一块石头: 圆球按噪声捏出棱角(同 NatureScene.Rock)
                var g = K.Ball(1, 18, 13, false); float sd = K.Rnd() * 50;
                for (int i = 0; i < g.V.Count; i++) { var v = g.V[i]; float f = .7f + .6f * (float)K.Fbm2(v.x * 1.3 + sd + v.y, v.z * 1.3 + v.y * .7 + sd); g.V[i] = new Vector3(v.x * f * r, v.y * f * r * sq, v.z * f * r); }
                K.Normals(g); K.Put(mk, g, x, y, z, K.Rnd() * 6);
            }
            foreach (var c in SuolongGorge.Rocks()) Rock(c.X, c.Y0 + .8f, c.Z, c.R * 1.1f, 1.1f, "boulder");      // 碰撞石: 位置 / 大小同碰撞柱
            var rnd = new System.Random(77);
            for (int i = 0; i < 70; i++)
            {      // 崖脚的巨岩(位置同旧版)
                float z = -300 + (float)rnd.NextDouble() * 600, side = rnd.NextDouble() < .5 ? -1 : 1, x = SX(z) * .35f + side * (SuolongGorge.HalfWidth(z) + 4 + (float)rnd.NextDouble() * 50);
                float s = 3f + (float)rnd.NextDouble() * 8f; rnd.NextDouble();
                float lo = HT(x, z); for (int k = 0; k < 8; k++) { float a = k * .785f; lo = Mathf.Min(lo, HT(x + Mathf.Cos(a) * s * .9f, z + Mathf.Sin(a) * s * .9f)); }      // 坡上: 按脚下一圈最低处沉下去, 下坡一侧不悬空
                Rock(x, lo - s * .2f, z, s, 1.35f, "crag");
            }
            for (int i = 0; i < 60; i++)
            {      // 涧底碎石
                float z = -120 + (float)rnd.NextDouble() * 240, x = SX(z) * .35f + ((float)rnd.NextDouble() * 2 - 1) * (SuolongGorge.HalfWidth(z) - 4), s = .5f + (float)rnd.NextDouble() * 1.2f;
                if (Off(x, z, s)) Rock(x, HT(x, z) - s * .15f, z, s * .55f, .6f, "stone");
            }
            foreach (var r in new[] { new[] { -96f, -.8f, .5f }, new[] { -52f, 1.1f, .45f }, new[] { -14f, -.6f, .55f }, new[] { 26f, .9f, .5f }, new[] { 62f, -1.0f, .6f }, new[] { 88f, .7f, .45f }, new[] { 118f, -.4f, .5f }, new[] { -128f, .5f, .5f } })
            {      // 溪里几块石头(水面绕流 / 尾涡 / 白沫用 _QYRock)。没有碰撞: 做小做扁, 只比水面高出一点, 不像能站人的踏脚石
                float z = r[0], x = SX(z) + r[1], rr = r[2] * .5f; N.Rocks.Add(new Vector4(x, z, rr, 0)); Rock(x, HT(x, z) + .35f, z, rr * 1.1f, .55f, "stone");
            }
            N.FallA0 = N.FallA1 = new Vector4(0, 0, 1, 0); N.ApplyRocks();
            // 崖脚几棵枫 / 银杏(纯外观): 涧底两侧贴着崖, 避开阵眼、飞舟落点、碰撞石
            var LG = new N.LeafSet(); var LM = new N.LeafSet(); var cols = SuolongGorge.Rocks(); int nt = 0;
            foreach (float tz in new[] { -112f, -78f, -44f, -8f, 28f, 64f, 98f })
                foreach (float sd in new[] { -1f, 1f })
                {
                    float x = SX(tz) * .35f + sd * (SuolongGorge.HalfWidth(tz) - 2.5f), z = tz + sd * 9; if (x * x + z * z > 126 * 126) continue; bool bad = false;
                    foreach (var e in SuolongGorge.EyePos) if ((x - e.X) * (x - e.X) + (z - e.Z) * (z - e.Z) < 16 * 16) bad = true;
                    foreach (var c in cols) if ((x - c.X) * (x - c.X) + (z - c.Z) * (z - c.Z) < 8 * 8) bad = true;
                    if (bad) continue; bool gk = (nt++ % 2) == 0; N.Tree(gk ? "ginkgo" : "maple", x, HT(x, z) - .2f, z, gk ? 12.5f : 9.5f, gk ? LG : LM);
                }
            var LP = new N.LeafSet();      // 崖上的松(位置 / 大小同 SuolongGorge.Trees, 旧版是 TownKit.Pine 方块): 与枫 / 银杏同一套枝 + 实例化针簇
            foreach (var tr in SuolongGorge.Trees()) N.Pine(tr.X, HT(tr.X, tr.Z) - .3f, tr.Z, 8.5f * tr.S, LP, 1.15f);
            foreach (var b in LG.Blobs) b.col = new Vector3(.5f, .36f, .06f); foreach (var b in LM.Blobs) b.col = new Vector3(.36f, .09f, .035f);
            var blobs = new List<N.Blob>(LG.Blobs); blobs.AddRange(LM.Blobs);

            // ---- 烘焙(水位 / 遮挡顶高 / 俯视色) ----
            var G = drv.G = N.Bake(0, 0, BAKE, BAKE_N, HT, new List<N.Path> { new N.Path { P = STR, Q = 2.2f } }, null, blobs,
                (x, z, h, sl) => sl > .9f ? new Vector3(.2f, .19f, .17f) : new Vector3(.1f, .14f, .05f));
            objs.Add(G.A); objs.Add(G.B);

            // ---- 材质 ----
            Material SM(string k, int kind, int hex, float bump) { var m = K.SurfMat("gorge_" + k, new K.MatDef(kind, hex, 1.2f, .4f, bump)); objs.Add(m); return m; }
            var M = new Dictionary<string, Material>
            {
                ["ground"] = NatureScene.Wet(SM("ground", 23, 0x625c53, 1.3f), pebble: 1, litter: 1), ["crag"] = NatureScene.Wet(SM("crag", 22, 0x6a655c, 2.2f)), ["boulder"] = NatureScene.Wet(SM("boulder", 24, 0x77716a, 2.2f)),
                ["stone"] = NatureScene.Wet(SM("stone", 24, 0x86807a, 2f)), ["barkG"] = SM("barkG", 0, 0x5a5146, 1.5f), ["barkM"] = SM("barkM", 0, 0x3d2f26, 1.5f), ["barkP"] = SM("barkP", 0, 0x4a3a2e, 1.5f),
            };
            var meshes = K.End("gorge_", out int nv);
            foreach (var kv in meshes)
            {
                var go = new GameObject(kv.Key); go.transform.SetParent(t, false); go.AddComponent<MeshFilter>().sharedMesh = kv.Value; objs.Add(kv.Value);
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = M.TryGetValue(kv.Key, out var mm) ? mm : M["stone"];
                mr.shadowCastingMode = kv.Key == "ground" || kv.Key == "crag" ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
            // ---- 水 ----
            var wm = new Material(Shader.Find("Qingyun/NatWater")) { name = "gorge_water" }; wm.EnableKeyword("_W_STREAM"); wm.renderQueue = 3002; objs.Add(wm);
            { var mesh = N.MakeStream(STR, HT, 2.2f); objs.Add(mesh); var go = new GameObject("stream"); go.transform.SetParent(t, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = wm; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }

            // ---- 树冠 / 草 / 飘落叶(GPU 实例化) ----
            Vector3 gA = new Vector3(.72f, .48f, .05f), gB = new Vector3(.62f, .56f, .1f), gC = new Vector3(.34f, .4f, .08f), mA = new Vector3(.5f, .07f, .025f), mB = new Vector3(.68f, .26f, .04f), mC = new Vector3(.42f, .2f, .04f);
            drv.CanG = N.MakeCanopy(LG, N.GinkgoGeo(), gA, gB, gC); drv.CanM = N.MakeCanopy(LM, N.MapleGeo(), mA, mB, mC);
            drv.CanP = N.MakeCanopy(LP, N.PineGeo(), new Vector3(.035f, .07f, .03f), new Vector3(.06f, .1f, .04f), new Vector3(.09f, .1f, .045f)); drv.CanP.Mat.SetFloat("_Rough", .92f);      // 针叶不反光(粗糙度高, 免得斜看发白)
            // 草: 成丛成片(片里密、片边疏、露出地表), 崖脚更容易成片; 避开路、滩、水、阵眼石台、飞舟落点
            var grass = N.GrassTufts(GRASS, () => new Vector2((N.MR() * 2 - 1) * 128, (N.MR() * 2 - 1) * 128), (x, z) =>
            {
                if (x * x + z * z > 128 * 128) return false;
                float off = Mathf.Abs(x - SX(z) * .35f) - SuolongGorge.HalfWidth(z); if (off > 4) return false;
                if (off < -10 && N.MR() < .35f) return false;      // 谷心比崖脚稀
                if (Mathf.Abs(x - SX(z)) < 5.5f || !Off(x, z, .4f)) return false;
                if ((x - SuolongGorge.BoatRest.X) * (x - SuolongGorge.BoatRest.X) + (z - SuolongGorge.BoatRest.Z) * (z - SuolongGorge.BoatRest.Z) < 12 * 12) return false;
                foreach (var e in SuolongGorge.EyePos) if ((x - e.X) * (x - e.X) + (z - e.Z) * (z - e.Z) < 8 * 8) return false;
                G.Ground(x, z, 200); return !(G.water || G.ny < .82f);
            }, HT, .05f, .4f);
            drv.Grass = N.MakeGrass(grass);
            drv.FallG = N.MakeLeafFall(N.GinkgoGeo(), 4000, .15f, new Vector2(40, 14), gA, gB, gC); drv.FallM = N.MakeLeafFall(N.MapleGeo(), 4000, .19f, new Vector2(40, 11), mA, mB, mC);
            Debug.Log("[Gorge] nature verts=" + nv + " canopy=" + drv.CanG.Max + "+" + drv.CanM.Max + " grass=" + grass.Count / 3 + " trees=" + nt + " ms=" + sw.ElapsedMilliseconds);
        }
        const int GRASS = 240000;

        /// <summary>每帧: 时间 / 风推给着色器, 画草、树冠、飘落叶; 场景销毁时释放缓冲、清掉路 / 滩 / 烘焙图(NatureKit.Clear), 还原天空盒与主光。</summary>
        [DefaultExecutionOrder(5000)]
        public class GorgeFx : MonoBehaviour
        {
            public N.Grid G; public N.Inst CanG, CanM, CanP, Grass, FallG, FallM; public readonly List<Object> Objs = new List<Object>();
            public Material Sky, SavedSky; public Light SavedSun; public bool SunSet; static GorgeFx _cur;
            /// <summary>AutoShot「gorgefx off|on」: 关掉草 / 树冠 / 飘落叶 / 溪水(测帧时间对照用)。</summary>
            public static bool Skip;
            void Awake() { _cur = this; N.Owner = this; }
            void LateUpdate()
            {
                if (NatureScene.On) return;
                N.PushGlobals(Time.time); var w = transform.Find("stream"); if (w != null) w.gameObject.SetActive(!Skip); if (Skip) return;
                foreach (var I in new[] { CanG, CanM, CanP, Grass, FallG, FallM }) I?.Draw();
            }
            void OnDestroy()
            {
                foreach (var I in new[] { CanG, CanM, CanP, Grass, FallG, FallM }) I?.Dispose();
                foreach (var o in Objs) if (o != null) Destroy(o);
                if (Sky != null) { if (RenderSettings.skybox == Sky) RenderSettings.skybox = SavedSky; Destroy(Sky); }
                if (SunSet && RenderSettings.sun == Scenery.Sun) RenderSettings.sun = SavedSun;
                if (_cur == this) _cur = null;
                if (N.Owner == this) { N.Owner = null; N.Clear(); N.WindA = N.DefaultWind; }      // 重进本关时新场景先建好、旧根后销毁: 只有当前这份才清全局
            }
        }

        /// <summary>
        /// EnvPolish.Apply(suolong_gorge) 调用(换场景的全局复位之后): 暮色天光 —— 冷青天 + 西南一线残阳(主光方向同旧版 Euler(22, 212, 0)),
        /// 设 QYAtmo / 天空的全局量(MeadowKit.Day, 与山门 / 观星楼同一套), 主光交给 RenderSettings.sun(URP 投影取它), 天空盒换 KitSky。
        /// </summary>
        public static MeadowKit.Day DuskParams()
        {
            return new MeadowKit.Day
            {
                Sun = new Vector3(0.49f, 0.37f, 0.79f),      // Unity 空间(同 MeadowKit.Day 约定)
                SunCol = new Color(1.55f, 1.0f, 0.64f), CloudShade = 0.15f,
                AmbSky = new Color(0.30f, 0.35f, 0.48f), AmbGnd = new Color(0.17f, 0.17f, 0.17f),
                Fog = new Color(0.30f, 0.34f, 0.46f), Density = 0.0011f, Scatter = new Color(1.0f, 0.6f, 0.38f), ScatterPow = 4f,
                FogBase = 0f, FogFalloff = 0.035f, GroundFog = 0.002f, FogMax = 0.85f,
                SkyTop = new Color(0.07f, 0.10f, 0.24f), SkyHor = new Color(0.66f, 0.54f, 0.50f),
                Cloud = 0.45f, CloudSpeed = 0.01f, CloudScale = 1.0f, Horizon = 5f,
                CloudCol = new Color(0.20f, 0.22f, 0.32f), CloudLit = new Color(1.2f, 0.66f, 0.45f),
                WindDir = new Vector2(0.15f, 1f), Wind = 0.6f, Gust = 0.3f,
            };
        }
        public static void Dusk(Transform root)
        {
            if (root == null) return; var drv = root.GetComponent<GorgeFx>(); if (drv == null) return;
            var d = DuskParams(); MeadowKit.ApplyDay(d);
            var sun = Scenery.Sun;
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.LookRotation(-d.Sun.normalized, Vector3.up); sun.color = new Color(1f, .72f, .52f); sun.intensity = 1.3f;
                sun.shadows = LightShadows.Soft; sun.shadowStrength = 1f; sun.shadowBias = 0.06f; sun.shadowNormalBias = 0.5f;
                if (RenderSettings.sun != sun) { if (!drv.SunSet) { drv.SavedSun = RenderSettings.sun; drv.SunSet = true; } RenderSettings.sun = sun; }
            }
            if (drv.Sky == null) { drv.SavedSky = RenderSettings.skybox; drv.Sky = K.KitSky(d.CloudLit, d.CloudCol, -0.03f); }
            if (drv.Sky != null) RenderSettings.skybox = drv.Sky;
        }

        static void BuildTrees(Transform t)
        {
            var chunks = new Dictionary<int, KitMesh>();
            foreach (var tr in SuolongGorge.Trees())
            {
                float h = SuolongGorge.Height(tr.X, tr.Z); var r = new System.Random(tr.Seed);
                int key = Mathf.FloorToInt(tr.X / 80) * 100 + Mathf.FloorToInt(tr.Z / 80); if (!chunks.TryGetValue(key, out var k)) chunks[key] = k = new KitMesh();
                if (r.NextDouble() < .85) TownKit.Pine(k, P(tr.X, h - .3f, tr.Z), 8f * tr.S, r); else TownKit.Cypress(k, P(tr.X, h - .3f, tr.Z), 7f * tr.S, r, false);
            }
            var forest = Prim.Empty("forest", t).transform;
            foreach (var kv in chunks) { var g = kv.Value.Build("trees_" + kv.Key, forest, TownKit.Body, TownKit.Warm); foreach (var rr in g.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = ShadowCastingMode.Off; }
        }

        /// <summary>五处阵眼石台(静态部分; 阵柱/光柱/裂纹见 RescueView)。</summary>
        static void BuildEyeAltars(Transform t)
        {
            var k = new KitMesh();
            for (int i = 0; i < SuolongGorge.EyePos.Length; i++)
            {
                var e = SuolongGorge.EyePos[i]; float h = SuolongGorge.Height(e.X, e.Z); var c = P(e.X, h - .4f, e.Z);
                Color stone = new Color(.36f, .34f, .33f), dark = new Color(.22f, .20f, .21f);
                k.Prism(c, 6.2f, 5.6f, .7f, 8, stone, Mathf.PI / 8);
                k.Prism(c + Vector3.up * .7f, 4.4f, 4.0f, .5f, 8, dark, Mathf.PI / 8);
                for (int s = 0; s < 8; s++)
                {
                    float a = s * Mathf.PI / 4 + Mathf.PI / 8; var q = c + new Vector3(Mathf.Cos(a) * 5.5f, .7f, Mathf.Sin(a) * 5.5f);
                    k.Prism(q, .38f, .3f, 1.6f + (s % 2) * .6f, 6, stone);
                }
            }
            var g = k.Build("eyeAltars", t, TownKit.Body, TownKit.Warm);
        }

        /// <summary>北方天际: 皇城的城墙剪影与万家灯火(远景, 不可达)。</summary>
        static void BuildCity(Transform t)
        {
            var k = new KitMesh(); var rnd = new System.Random(9);
            float baseZ = -560, y0 = 18;
            Color wall = new Color(.16f, .15f, .2f), roof = new Color(.12f, .12f, .17f);
            k.Box(P(0, y0 + 9, baseZ), new Vector3(520, 18, 8), wall);
            for (int i = 0; i < 26; i++)
            {
                float x = -240 + i * 19 + (float)rnd.NextDouble() * 6, z = baseZ - 20 - (float)rnd.NextDouble() * 120, hh = 12 + (float)rnd.NextDouble() * 26;
                k.Box(P(x, y0 + hh * .5f, z), new Vector3(12, hh, 10), wall);
                k.Roof(P(x, y0 + hh, z), 8, 7, 4, RoofStyle.HipGable, roof, roof, roof, .5f);
            }
            k.Box(P(0, y0 + 30, baseZ - 160), new Vector3(60, 60, 30), wall);
            k.Roof(P(0, y0 + 60, baseZ - 160), 38, 22, 12, RoofStyle.HipGable, roof, roof, roof, .8f);
            k.Sub = 1;
            for (int i = 0; i < 140; i++)
            {
                float x = -250 + (float)rnd.NextDouble() * 500, z = baseZ - 10 - (float)rnd.NextDouble() * 170, y = y0 + 2 + (float)rnd.NextDouble() * 34;
                k.Box(P(x, y, z), Vector3.one * (1.2f + (float)rnd.NextDouble() * 1.6f), Color.white);
            }
            var g = k.Build("imperialCity", t, TownKit.Body, TownKit.Warm);
        }

        // ============================================================ 飞舟 · 青鸾号
        public sealed class Boat
        {
            public Transform Root, Hull, SailFore, SailMain; public Material Glow, LampMat; public Transform[] Lamps;
        }

        static Color Wood = new Color(.30f, .19f, .12f), WoodDark = new Color(.20f, .13f, .09f), Lacquer = new Color(.55f, .13f, .09f), Copper = new Color(.78f, .55f, .28f), Deck = new Color(.52f, .40f, .27f), Jade = new Color(.26f, .55f, .52f);

        static float HullW(float t) => 4.4f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.PI * t)), .45f) * (t > .5f ? 1f - .18f * (t - .5f) * 2f : 1f);
        static float KeelY(float t) { float u = 2 * t - 1; return Mathf.Pow(Mathf.Abs(u), 4) * (u > 0 ? 2.4f : 1.6f); }
        static float SheerY(float t) { float u = 2 * t - 1; return 3.65f + Mathf.Pow(Mathf.Abs(u), 3) * (u > 0 ? 2.6f : 1.7f); }
        const float DeckY0 = 2.9f;

        /// <summary>青鸾号: 放样船体(上翘船艏船艉) + 甲板 + 两层楼阁 + 桅杆云帆 + 两舷灵灯 + 船艏青鸾首。原点 = 船底中心, z 向前(船首)。</summary>
        public static Boat BuildBoat(Transform parent)
        {
            var b = new Boat();
            var root = Prim.Empty("QingluanBoat", parent).transform; b.Root = root;
            var hull = Prim.Empty("hull", root).transform; b.Hull = hull;
            var k = new KitMesh();
            const int N = 30, S = 7;
            float z0 = -17, z1 = 17;
            // 船壳(左右舷)
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < N; i++)
                {
                    float ta = i / (float)N, tb = (i + 1) / (float)N;
                    for (int s = 0; s < S; s++)
                    {
                        float sa = s / (float)S, sb = (s + 1) / (float)S;
                        Vector3 A = Sec(ta, sa, side), B = Sec(tb, sa, side), C = Sec(tb, sb, side), D = Sec(ta, sb, side);
                        float smid = (sa + sb) * .5f;
                        Color col = smid > .86f ? Lacquer : smid > .8f ? Copper : Color.Lerp(WoodDark, Wood, smid);
                        if (((i / 3) % 2 == 0) && smid < .8f) col *= .92f;      // 船板
                        k.Quad(A, B, C, D, col, new Vector3(side, -.3f, 0));
                    }
                }
            // 舷墙内侧 + 舷顶压条
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < N; i++)
                {
                    float ta = i / (float)N, tb = (i + 1) / (float)N;
                    Vector3 a0 = Sec(ta, 1, side), b0 = Sec(tb, 1, side);
                    float da = Mathf.Max(DeckY0, KeelY(ta) + .3f), db = Mathf.Max(DeckY0, KeelY(tb) + .3f);
                    Vector3 a1 = new Vector3(a0.x * .94f, Mathf.Min(a0.y, da), a0.z), b1 = new Vector3(b0.x * .94f, Mathf.Min(b0.y, db), b0.z);
                    k.Quad(new Vector3(a0.x * .94f, a0.y, a0.z), new Vector3(b0.x * .94f, b0.y, b0.z), b1, a1, Lacquer * .8f, new Vector3(-side, 0, 0));
                    k.Beam(a0 + Vector3.up * .06f, b0 + Vector3.up * .06f, .22f, .12f, Copper);
                }
            // 甲板
            for (int i = 2; i < N - 2; i++)
            {
                float ta = i / (float)N, tb = (i + 1) / (float)N;
                float wa = HullW(ta) * .95f, wb = HullW(tb) * .95f, za = Mathf.Lerp(z0, z1, ta), zb = Mathf.Lerp(z0, z1, tb);
                k.Quad(new Vector3(-wa, DeckY0, za), new Vector3(wa, DeckY0, za), new Vector3(wb, DeckY0, zb), new Vector3(-wb, DeckY0, zb), (i % 2 == 0) ? Deck : Deck * .93f, Vector3.up);
            }
            // 船艏/船艉封板
            k.Box(new Vector3(0, DeckY0 + .4f, z0 + 2.2f), new Vector3(3.6f, 1.2f, .3f), Lacquer);
            // 楼阁: 下层厅堂 + 上层望楼
            Color wall = new Color(.82f, .74f, .62f), pillar = new Color(.50f, .11f, .08f), tile = new Color(.16f, .24f, .28f), ridge = new Color(.10f, .14f, .16f), under = new Color(.42f, .22f, .14f);
            var hc = new Vector3(0, DeckY0, -1.1f);
            k.Box(hc + new Vector3(0, .15f, 0), new Vector3(6.6f, .3f, 6.2f), WoodDark);
            k.Box(hc + new Vector3(0, 1.65f, 0), new Vector3(5.6f, 2.7f, 5.0f), wall);
            for (int px = -1; px <= 1; px += 2) for (int pz = -1; pz <= 1; pz += 2) k.Prism(hc + new Vector3(px * 2.9f, .3f, pz * 2.6f), .18f, .18f, 2.9f, 8, pillar);
            for (int s = -1; s <= 1; s += 2) { k.Box(hc + new Vector3(s * 2.81f, 1.7f, 0), new Vector3(.05f, 1.4f, 3.2f), new Color(.35f, .2f, .12f)); k.Box(hc + new Vector3(0, 1.7f, s * 2.51f), new Vector3(3.0f, 1.4f, .05f), new Color(.35f, .2f, .12f)); }
            k.Roof(hc + new Vector3(0, 3.2f, 0), 4.3f, 3.9f, 1.5f, RoofStyle.HipGable, tile, ridge, under, .7f);
            k.Box(hc + new Vector3(0, 4.3f, 0), new Vector3(3.2f, 1.9f, 2.9f), wall);
            for (int px = -1; px <= 1; px += 2) for (int pz = -1; pz <= 1; pz += 2) k.Prism(hc + new Vector3(px * 1.65f, 3.3f, pz * 1.5f), .14f, .14f, 2.0f, 8, pillar);
            k.Roof(hc + new Vector3(0, 5.35f, 0), 2.6f, 2.4f, 1.4f, RoofStyle.Pyramid, tile, ridge, under, .8f);
            k.Prism(hc + new Vector3(0, 6.6f, 0), .16f, .05f, .9f, 6, Copper);
            // 桅杆 + 帆桁
            var mast = new Vector3(0, DeckY0, 6f);
            k.Prism(mast, .28f, .18f, 15f, 8, WoodDark);
            k.Beam(mast + new Vector3(-3.6f, 13.8f, 0), mast + new Vector3(3.6f, 13.8f, 0), .2f, .2f, WoodDark);
            k.Beam(mast + new Vector3(-4.2f, 4.2f, 0), mast + new Vector3(4.2f, 4.2f, 0), .2f, .2f, WoodDark);
            var mast2 = new Vector3(0, DeckY0, -9.6f);
            k.Prism(mast2, .22f, .14f, 10f, 8, WoodDark);
            k.Beam(mast2 + new Vector3(-2.6f, 9.2f, 0), mast2 + new Vector3(2.6f, 9.2f, 0), .16f, .16f, WoodDark);
            k.Beam(mast2 + new Vector3(-3f, 3.6f, 0), mast2 + new Vector3(3f, 3.6f, 0), .16f, .16f, WoodDark);
            // 栏杆
            for (int side = -1; side <= 1; side += 2)
                for (int i = 3; i < N - 3; i += 2)
                {
                    float ta = i / (float)N; var p = Sec(ta, 1, side) * 1f; p.x *= .96f;
                    k.Prism(p, .06f, .06f, .75f, 5, Lacquer * .7f);
                }
            // 船艏青鸾首
            var bowTip = Sec(1f, 1f, 1); bowTip.x = 0;
            k.Limb(Jade, .55f, bowTip + new Vector3(0, -.4f, -.6f), bowTip + new Vector3(0, .8f, .3f), bowTip + new Vector3(0, 2.0f, .5f));
            k.Ellipsoid(bowTip + new Vector3(0, 2.35f, .75f), new Vector3(.45f, .45f, .62f), Jade, 8, 5);
            k.Push(bowTip + new Vector3(0, 2.3f, 1.35f), Quaternion.Euler(80, 0, 0)); k.Prism(Vector3.zero, .16f, 0f, .7f, 5, Copper); k.Pop();
            for (int f = 0; f < 5; f++) k.Beam(bowTip + new Vector3(0, 2.6f, .5f), bowTip + new Vector3((f - 2) * .18f, 3.6f + (2 - Mathf.Abs(f - 2)) * .25f, -.6f - f % 2 * .2f), .09f, .05f, f % 2 == 0 ? Jade : Copper);
            // 船艉尾羽
            var sternTip = Sec(0f, 1f, 1); sternTip.x = 0;
            for (int f = 0; f < 5; f++) k.Beam(sternTip + new Vector3(0, -.2f, .4f), sternTip + new Vector3((f - 2) * .55f, 1.6f + (2 - Mathf.Abs(f - 2)) * .3f, -1.6f), .14f, .06f, f % 2 == 0 ? Jade : Lacquer);
            var hullGo = k.Build("hullMesh", hull, TownKit.Body, TownKit.Warm);

            // 帆(单独网格: 随风鼓动)
            b.SailMain = SailObj("sailMain", hull, mast + new Vector3(0, 4.4f, 0), 8f, 9.2f);
            b.SailFore = SailObj("sailAft", hull, mast2 + new Vector3(0, 3.8f, 0), 5.6f, 5.2f);

            // 灵纹(船腹一圈青光) + 灵灯
            b.Glow = Mats.Glow(new Color(.35f, .95f, 1f), 1.8f, false);
            var gm = new Mesh { name = "boatGlow" }; var gv = new List<Vector3>(); var gc = new List<Color>(); var gt = new List<int>();
            for (int side = -1; side <= 1; side += 2)
            {
                int start = gv.Count;
                for (int i = 2; i <= N - 2; i++) { float ta = i / (float)N; var a = Sec(ta, .4f, side) * 1.01f; var c = Sec(ta, .46f, side) * 1.01f; gv.Add(a); gv.Add(c); gc.Add(Color.white); gc.Add(new Color(1, 1, 1, .2f)); }
                for (int i = 0; i + 3 < gv.Count - start; i += 2) { int o = start + i; gt.Add(o); gt.Add(o + 1); gt.Add(o + 2); gt.Add(o + 1); gt.Add(o + 3); gt.Add(o + 2); }
            }
            gm.SetVertices(gv); gm.SetColors(gc); gm.SetTriangles(gt, 0); gm.RecalculateBounds();
            var gg = new GameObject("glowRune"); gg.transform.SetParent(hull, false); gg.AddComponent<MeshFilter>().sharedMesh = gm; var gr = gg.AddComponent<MeshRenderer>(); gr.sharedMaterial = b.Glow; gr.shadowCastingMode = ShadowCastingMode.Off;
            b.LampMat = Mats.Glow(new Color(1f, .72f, .35f), 2.4f);
            var lamps = new List<Transform>(); var lampBody = Mats.Toon(new Color(.85f, .3f, .18f), .3f, new Color(.9f, .35f, .12f));
            for (int side = -1; side <= 1; side += 2)
                for (int i = 6; i < N - 4; i += 4)
                {
                    float ta = i / (float)N; var p = Sec(ta, 1, side); p.x *= 1.04f; p.y -= .5f;
                    var l = Prim.Make(PrimitiveType.Sphere, hull, lampBody, p, new Vector3(.38f, .5f, .38f), "lamp");
                    var h = Prim.Make(PrimitiveType.Quad, l.transform, b.LampMat, Vector3.zero, Vector3.one * 3.2f, "halo"); h.AddComponent<Billboard>();
                    lamps.Add(l.transform);
                }
            b.Lamps = lamps.ToArray();
            return b;
        }

        /// <summary>船体截面点: t 沿船长(0 船艉 → 1 船艏), s 从龙骨(0)到舷顶(1), side ±1。</summary>
        static Vector3 Sec(float t, float s, int side)
        {
            float w = HullW(t), ky = KeelY(t), sy = SheerY(t), z = Mathf.Lerp(-17, 17, t);
            float x = w * Mathf.Pow(Mathf.Sin(s * Mathf.PI * .5f), .55f), y = ky + (sy - ky) * Mathf.Pow(s, 1.5f);
            return new Vector3(side * x, y, z);
        }

        static Material _sailMat;
        static Transform SailObj(string name, Transform parent, Vector3 basePos, float w, float h)
        {
            if (_sailMat == null) _sailMat = Mats.Toon(Color.white, 0f, null, .3f);
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = basePos;
            const int nx = 6, ny = 8; var vs = new List<Vector3>(); var cs = new List<Color>(); var tri = new List<int>();
            for (int face = 0; face < 2; face++)      // 正反两层顶点(双面, 法线各自朝外)
            {
                int o = vs.Count;
                for (int j = 0; j <= ny; j++) for (int i = 0; i <= nx; i++)
                    {
                        float u = i / (float)nx - .5f, v = j / (float)ny, belly = (1 - 4 * u * u) * Mathf.Sin(v * Mathf.PI) * .9f;
                        vs.Add(new Vector3(u * w * (1 - .12f * v), v * h, belly + (face == 0 ? .02f : -.02f)));
                        bool rib = j % 2 == 0; var c = rib ? new Color(.45f, .26f, .16f) : (i % 2 == 0 ? new Color(.86f, .80f, .66f) : new Color(.80f, .74f, .60f));
                        cs.Add(KitMesh.Linear ? c.linear : c);
                    }
                for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
                    {
                        int a = o + j * (nx + 1) + i, bb = a + 1, c = a + nx + 1, d = c + 1;
                        if (face == 0) { tri.Add(a); tri.Add(c); tri.Add(bb); tri.Add(bb); tri.Add(c); tri.Add(d); }
                        else { tri.Add(a); tri.Add(bb); tri.Add(c); tri.Add(bb); tri.Add(d); tri.Add(c); }
                    }
            }
            var m = new Mesh { name = name }; m.SetVertices(vs); m.SetColors(cs); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = _sailMat; r.shadowCastingMode = ShadowCastingMode.Off;
            return g.transform;
        }
    }
}
