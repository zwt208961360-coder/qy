using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 正道第四章「断云谷」外观: 黎明前的南北向山谷, 谷底草甸 + 兽道 + 两侧松林山壁, 北端崖脚是撼山兕的兽穴。
    /// 地形与碰撞同源(BeastValley); 树木按 80 米分块合并网格, 岩石共享材质(RTX 5060 笔记本也稳)。
    /// 撼山兕本体/预警/旗阵的动态外观见 HuntView.cs(挂在场景根上)。
    /// </summary>
    public static class HuntScene
    {
        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, -z); }
        static Color[] Lin(Color[] c) { if (QualitySettings.activeColorSpace == ColorSpace.Linear) for (int i = 0; i < c.Length; i++) c[i] = c[i].linear; return c; }

        public static TownInfo Build(TownInfo info)
        {
            info.Name = "断云谷"; info.Radius = BeastValley.Radius; info.SpawnX = BeastValley.PartySpawn.X; info.SpawnZ = BeastValley.PartySpawn.Z; info.ExitX = 0; info.ExitZ = 999; info.ExitLabel = "";
            info.Spots.Add(new Vector2(info.SpawnX, info.SpawnZ));
            var root = new GameObject("Scene_BeastValley"); info.Root = root; var t = root.transform;
            // 黎明前: 冷青天光 + 东边一线暖色, 谷中低雾
            Scenery.SetupLight(t, new Color(1f, .84f, .66f), 1.55f, new Color(.46f, .49f, .56f), new Color(.52f, .56f, .62f), .0036f, new Color(.32f, .45f, .62f));
            if (Scenery.Sun != null) Scenery.Sun.transform.rotation = Quaternion.Euler(30, 118, 0);
            EnvPolish.Sky(new Color(.10f, .16f, .30f), new Color(.34f, .42f, .54f), new Color(.86f, .66f, .50f), .05f);
            // 地面 / 山换装(LevelDress.Valley): 地形 + 巨岩 + 崖石 + 树 + 草换新画法; false = 不支持, 走旧画法
            bool nat = LevelDress.Valley(t, out var crag);
            if (!nat) { BuildTerrain(t); BuildRocks(t); BuildTrees(t); }
            BuildLair(t);
            BuildBait(t);
            BuildFlagStones(t);
            BuildFar(t, crag);
            if (Shader.Find("Qingyun/Fog") != null)
            {
                EnvPolish.HazeRing(t, Vector3.zero, 230f, -6f, 36f, new Color(.30f, .38f, .46f, .55f), 4f);
                EnvPolish.HazeRing(t, Vector3.zero, 340f, -10f, 90f, new Color(.36f, .42f, .50f, .9f), 3f);
            }
            root.AddComponent<HuntView>();
            return info;
        }

        // ------------------------------------------------------------ 地形
        static void BuildTerrain(Transform t)
        {
            const float x0 = -290, x1 = 290, z0 = -260, z1 = 236, step = 4f;
            int nx = Mathf.CeilToInt((x1 - x0) / step) + 1, nz = Mathf.CeilToInt((z1 - z0) / step) + 1;
            var v = new Vector3[nx * nz]; var col = new Color[nx * nz]; var hs = new float[nx * nz];
            Color grass = new Color(.25f, .31f, .18f), dry = new Color(.40f, .37f, .24f), trail = new Color(.36f, .29f, .21f), trampled = new Color(.33f, .30f, .22f);
            Color rock = new Color(.34f, .33f, .31f), high = new Color(.44f, .44f, .45f), snow = new Color(.82f, .85f, .9f);
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
                {
                    float x = x0 + i * step, z = z0 + j * step, h = BeastValley.Height(x, z); hs[j * nx + i] = h; v[j * nx + i] = P(x, h, z);
                    float n = Mathf.PerlinNoise(x * .021f + 3.1f, z * .021f + 7.7f), n2 = Mathf.PerlinNoise(x * .09f, z * .09f);
                    Color c = Color.Lerp(grass, dry, Mathf.Clamp01((n - .45f) * 2.2f));
                    float rc = Mathf.Sqrt(x * x + z * z);
                    if (rc < 40) c = Color.Lerp(trampled, c, Mathf.Clamp01((rc - 22) / 18f));
                    if (z < 10 && z > -182) { float tw = 9 + 3 * n2; c = Color.Lerp(trail, c, Mathf.Clamp01((Mathf.Abs(x + 4 * Mathf.Sin(z * .03f)) - tw) / 6f)); }
                    float side = Mathf.Abs(x) - BeastValley.HalfWidth(z);
                    if (side > 6) c = Color.Lerp(c, rock, Mathf.Clamp01((side - 6) / 30f) * .7f);
                    if (h > 40) c = Color.Lerp(c, high, Mathf.Clamp01((h - 40) / 30f));
                    if (h > 78) c = Color.Lerp(c, snow, Mathf.Clamp01((h - 78 + n2 * 8) / 14f));
                    c *= .9f + n2 * .18f; c.a = 1; col[j * nx + i] = c;
                }
            for (int j = 1; j < nz - 1; j++) for (int i = 1; i < nx - 1; i++)
                {
                    float gx = (hs[j * nx + i + 1] - hs[j * nx + i - 1]) / (2 * step), gz = (hs[(j + 1) * nx + i] - hs[(j - 1) * nx + i]) / (2 * step);
                    float sl = Mathf.Sqrt(gx * gx + gz * gz); if (sl > .65f) col[j * nx + i] = Color.Lerp(col[j * nx + i], rock * (.85f + .1f * (i % 3)), Mathf.Clamp01((sl - .65f) * 1.6f));
                }
            var tris = new int[(nx - 1) * (nz - 1) * 6]; int q = 0;
            for (int j = 0; j + 1 < nz; j++) for (int i = 0; i + 1 < nx; i++)
                { int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1; tris[q++] = a; tris[q++] = b; tris[q++] = c; tris[q++] = b; tris[q++] = d; tris[q++] = c; }
            var m = new Mesh { indexFormat = IndexFormat.UInt32, vertices = v, colors = Lin(col), triangles = tris };
            m.RecalculateNormals(); m.RecalculateBounds();
            if (m.normals[nx * (nz / 2) + nx / 2].y < 0) { System.Array.Reverse(tris); m.triangles = tris; m.RecalculateNormals(); }
            var g = new GameObject("terrain"); g.transform.SetParent(t, false);
            g.AddComponent<MeshFilter>().sharedMesh = m; var mat = Mats.Toon(Color.white, 0f, null, .18f); if (mat.HasProperty("_Flat")) mat.SetFloat("_Flat", 1f);
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------ 岩石(碰撞同源 + 山坡上的装饰石)
        static Material _rockMat; static Mesh[] _boulders;
        public static Material RockMat { get { if (_rockMat == null) _rockMat = Mats.Toon(Color.white, .4f, null, .2f); return _rockMat; } }
        /// <summary>灰褐巨岩(顶点色, 共 6 种形状轮换): 半埋的隆起岩块。</summary>
        public static Mesh Boulder(int i)
        {
            if (_boulders == null) { _boulders = new Mesh[6]; for (int k = 0; k < 6; k++) _boulders[k] = BeastMesh.Plate(new Vector3(1f, .75f + .1f * (k % 3), 1.1f), 500 + k, false, new Color(.38f, .37f, .35f), new Color(.52f, .50f, .46f), new Color(.34f, .38f, .26f)); }
            return _boulders[((i % 6) + 6) % 6];
        }
        static void BuildRocks(Transform t)
        {
            int ri = 0;
            foreach (var c in BeastValley.Rocks())
            {
                var g = Art.MeshObj("boulder", t, Boulder(ri), RockMat, P(c.X, c.Y0 + .6f, c.Z), new Vector3(c.R * 1.25f, c.R * 1.7f, c.R * 1.2f), Quaternion.Euler(0, ri * 53, 0)); ri++;
            }
            var rnd = new System.Random(31);
            for (int i = 0; i < 46; i++)
            {
                float z = -200 + (float)rnd.NextDouble() * 360, side = rnd.NextDouble() < .5 ? -1 : 1, x = side * (BeastValley.HalfWidth(z) + 6 + (float)rnd.NextDouble() * 60);
                float h = BeastValley.Height(x, z), s = 2.5f + (float)rnd.NextDouble() * 6f;
                var g = Art.MeshObj("crag", t, Boulder(i + 3), RockMat, P(x, h - s * .25f, z), new Vector3(s * 1.2f, s * 1.1f, s), Quaternion.Euler(0, i * 71, 0));
                g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // ------------------------------------------------------------ 树(分块合并)
        static void BuildTrees(Transform t)
        {
            var chunks = new Dictionary<int, KitMesh>(); var rnd = new System.Random(5);
            foreach (var tr in BeastValley.Trees())
            {
                float h = BeastValley.Height(tr.X, tr.Z); var r = new System.Random(tr.Seed);
                int key = Mathf.FloorToInt(tr.X / 80) * 100 + Mathf.FloorToInt(tr.Z / 80); if (!chunks.TryGetValue(key, out var k)) chunks[key] = k = new KitMesh();
                if (r.NextDouble() < .78) TownKit.Pine(k, P(tr.X, h - .3f, tr.Z), 8.5f * tr.S, r); else TownKit.Cypress(k, P(tr.X, h - .3f, tr.Z), 7.5f * tr.S, r, false);
            }
            var forest = Prim.Empty("forest", t).transform;
            foreach (var kv in chunks) { var g = kv.Value.Build("trees_" + kv.Key, forest, TownKit.Body, TownKit.Warm); foreach (var rr in g.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = ShadowCastingMode.Off; }
        }

        // ------------------------------------------------------------ 兽穴(北端崖脚)
        static void BuildLair(Transform t)
        {
            var k = new KitMesh(); float lz = BeastValley.Lair.Z - 13f, h = BeastValley.Height(0, lz);
            Color dark = new Color(.035f, .03f, .03f), lip = new Color(.25f, .22f, .2f), bone = new Color(.78f, .74f, .64f);
            k.Ellipsoid(P(0, h + 5, lz - 3), new Vector3(13, 13, 6), dark, 16, 8);      // 洞口的黑
            for (int i = 0; i < 11; i++)
            {
                float a = Mathf.PI * (i / 10f); var p = P(Mathf.Cos(a) * 14.5f, h + Mathf.Sin(a) * 14f - 1f, lz + 1.5f);
                k.Ellipsoid(p, new Vector3(3.6f, 3.2f, 3.4f), lip * (.85f + .03f * (i % 4)), 7, 4);
            }
            // 散落的兽骨
            var rnd = new System.Random(9);
            for (int i = 0; i < 16; i++)
            {
                float x = ((float)rnd.NextDouble() * 2 - 1) * 26, z = lz + 6 + (float)rnd.NextDouble() * 34, y = BeastValley.Height(x, z);
                float a = (float)rnd.NextDouble() * 6.28f, L = 2 + (float)rnd.NextDouble() * 4;
                var p = P(x, y + .25f, z); k.Beam(p, p + new Vector3(Mathf.Cos(a) * L, .15f, Mathf.Sin(a) * L), .35f, .35f, bone);
                if (i % 4 == 0) k.Ellipsoid(p + new Vector3(0, .5f, 0), new Vector3(1.1f, .8f, 1.4f), bone * .92f, 8, 4);      // 兽颅
            }
            // 崖上巨爪痕
            for (int i = 0; i < 3; i++) k.Beam(P(-22 + i * 2.2f, h + 6, lz - 1), P(-19 + i * 2.2f, h + 18, lz - 4), .6f, .5f, new Color(.12f, .1f, .09f));
            var g = k.Build("lair", t, TownKit.Body, TownKit.Warm);
            // 洞里两点幽光(兽穴深处)
            var glow = Mats.Glow(new Color(1f, .55f, .2f, .5f), 1.6f);
            Prim.Make(PrimitiveType.Sphere, t, glow, P(0, h + 3, lz - 6), new Vector3(9, 5, 1), "lair glow");
        }

        // ------------------------------------------------------------ 谷心诱饵: 石台上的血灵果 + 缚兽桩
        static void BuildBait(Transform t)
        {
            var k = new KitMesh(); float h = BeastValley.Height(0, 0);
            k.Prism(P(0, h - .2f, 0), 3.4f, 3.0f, .9f, 8, new Color(.46f, .44f, .41f));
            k.Prism(P(0, h + .7f, 0), 2.2f, 2.0f, .35f, 8, new Color(.52f, .5f, .46f));
            var wood = new Color(.36f, .25f, .16f);
            for (int i = 0; i < 4; i++) { float a = i * Mathf.PI * .5f + .4f; k.Beam(P(Mathf.Cos(a) * 4.5f, h - .3f, Mathf.Sin(a) * 4.5f), P(Mathf.Cos(a) * 4.0f, h + 3.4f, Mathf.Sin(a) * 4.0f), .45f, .45f, wood); }
            k.Build("bait", t, TownKit.Body, TownKit.Warm);
            var fruit = Mats.Toon(new Color(.75f, .1f, .1f), 0f, new Color(.9f, .15f, .08f), .6f);
            var rnd = new System.Random(3);
            for (int i = 0; i < 7; i++) { float a = i * .9f, d = i == 0 ? 0 : .9f; Prim.Make(PrimitiveType.Sphere, t, fruit, P(Mathf.Cos(a) * d, h + 1.45f + (i == 0 ? .5f : 0), Mathf.Sin(a) * d), Vector3.one * (.7f + (float)rnd.NextDouble() * .25f), "blood fruit"); }
            Prim.Make(PrimitiveType.Sphere, t, Mats.Glow(new Color(1f, .3f, .15f, .35f), 1.4f), P(0, h + 1.8f, 0), new Vector3(5, 3, 5), "fruit glow");
            for (int i = 0; i < 4; i++) { float a = i * Mathf.PI * .5f + .4f; Art.Banner(t, P(Mathf.Cos(a) * 4.0f, h + 3.2f, Mathf.Sin(a) * 4.0f), new Color(.75f, .15f, .12f), 1.6f); }
        }

        /// <summary>四面困兽旗的旗座(刻符石墩, 插旗位置同 Sim.StartHuntFight)。</summary>
        static void BuildFlagStones(Transform t)
        {
            var k = new KitMesh();
            for (int i = 0; i < 4; i++)
            {
                float ang = Mathf.PI * .25f + i * Mathf.PI * .5f, x = Mathf.Sin(ang) * HB.FLAG_R, z = Mathf.Cos(ang) * HB.FLAG_R, h = BeastValley.Height(x, z);
                k.Prism(P(x, h - .3f, z), 1.9f, 1.5f, .8f, 6, new Color(.42f, .43f, .45f));
                for (int j = 0; j < 3; j++) { float a = ang + j * 2.1f; k.Box(P(x + Mathf.Sin(a) * 2.6f, h + .1f, z + Mathf.Cos(a) * 2.6f), new Vector3(.9f, .5f, .7f), new Color(.38f, .38f, .38f), Quaternion.Euler(0, a * 57, 0)); }
            }
            k.Build("flag stones", t, TownKit.Body, TownKit.Warm);
        }

        // ------------------------------------------------------------ 远山
        static void BuildFar(Transform t, Material crag = null)
        {
            var mat = crag != null ? crag : Mats.Toon(new Color(1.1f, 1.1f, 1.2f), 0f, null, .3f);
            var rnd = new System.Random(17);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2 + (float)rnd.NextDouble() * .3f, d = 330 + (float)rnd.NextDouble() * 70;
                Art.Peak(t, P(Mathf.Sin(a) * d, -10, Mathf.Cos(a) * d), 120 + (float)rnd.NextDouble() * 90, 70 + (float)rnd.NextDouble() * 40, 600 + i, false, mat);
            }
        }
    }
}
