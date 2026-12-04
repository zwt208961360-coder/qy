using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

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
            BuildTerrain(t);
            BuildStream(t);
            BuildRocks(t);
            BuildTrees(t);
            BuildEyeAltars(t);
            BuildCity(t);
            if (Shader.Find("Qingyun/Fog") != null)
            {
                EnvPolish.HazeRing(t, Vector3.zero, 250f, -4f, 40f, new Color(.28f, .32f, .42f, .55f), 4f);
                EnvPolish.HazeRing(t, Vector3.zero, 380f, -10f, 110f, new Color(.34f, .36f, .46f, .9f), 3f);
            }
            root.AddComponent<RescueView>();
            return info;
        }

        // ------------------------------------------------------------ 地形
        static void BuildTerrain(Transform t)
        {
            const float x0 = -240, x1 = 240, z0 = -330, z1 = 330, step = 4f;
            int nx = Mathf.CeilToInt((x1 - x0) / step) + 1, nz = Mathf.CeilToInt((z1 - z0) / step) + 1;
            var v = new Vector3[nx * nz]; var col = new Color[nx * nz]; var hs = new float[nx * nz];
            Color gravel = new Color(.40f, .38f, .34f), gravel2 = new Color(.33f, .32f, .30f), moss = new Color(.24f, .30f, .20f), wet = new Color(.20f, .22f, .22f);
            Color rock = new Color(.30f, .30f, .31f), high = new Color(.40f, .41f, .44f), pineSlope = new Color(.18f, .24f, .18f);
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
                {
                    float x = x0 + i * step, z = z0 + j * step, h = SuolongGorge.Height(x, z); hs[j * nx + i] = h; v[j * nx + i] = P(x, h, z);
                    float n = Mathf.PerlinNoise(x * .03f + 5.1f, z * .03f + 2.7f), n2 = Mathf.PerlinNoise(x * .11f, z * .11f);
                    Color c = Color.Lerp(gravel, gravel2, n2);
                    c = Color.Lerp(c, moss, Mathf.Clamp01((n - .55f) * 2.5f));
                    float sx = SuolongGorge.StreamX(z), ds = Mathf.Abs(x - sx);
                    if (ds < 9) c = Color.Lerp(wet, c, Mathf.Clamp01((ds - 4) / 5f));
                    float side = Mathf.Abs(x - sx * .35f) - SuolongGorge.HalfWidth(z);
                    if (side > 2) c = Color.Lerp(c, rock, Mathf.Clamp01((side - 2) / 14f));
                    if (side > 20) c = Color.Lerp(c, pineSlope, Mathf.Clamp01((side - 20) / 30f) * .55f * n);
                    if (h > 70) c = Color.Lerp(c, high, Mathf.Clamp01((h - 70) / 25f));
                    c *= .88f + n2 * .2f; c.a = 1; col[j * nx + i] = c;
                }
            for (int j = 1; j < nz - 1; j++) for (int i = 1; i < nx - 1; i++)
                {
                    float gx = (hs[j * nx + i + 1] - hs[j * nx + i - 1]) / (2 * step), gz = (hs[(j + 1) * nx + i] - hs[(j - 1) * nx + i]) / (2 * step);
                    float sl = Mathf.Sqrt(gx * gx + gz * gz); if (sl > .8f) col[j * nx + i] = Color.Lerp(col[j * nx + i], rock * (.8f + .12f * ((i + j) % 3)), Mathf.Clamp01((sl - .8f) * 1.4f));
                }
            var tris = new int[(nx - 1) * (nz - 1) * 6]; int q = 0;
            for (int j = 0; j + 1 < nz; j++) for (int i = 0; i + 1 < nx; i++)
                { int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1; tris[q++] = a; tris[q++] = b; tris[q++] = c; tris[q++] = b; tris[q++] = d; tris[q++] = c; }
            var m = new Mesh { indexFormat = IndexFormat.UInt32, vertices = v, colors = Lin(col), triangles = tris };
            m.RecalculateNormals(); m.RecalculateBounds();
            if (m.normals[nx * (nz / 2) + nx / 2].y < 0) { System.Array.Reverse(tris); m.triangles = tris; m.RecalculateNormals(); }
            var g = new GameObject("terrain"); g.transform.SetParent(t, false);
            g.AddComponent<MeshFilter>().sharedMesh = m; var mat = Mats.Toon(Color.white, 0f, null, .16f); if (mat.HasProperty("_Flat")) mat.SetFloat("_Flat", 1f);
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>浅溪: 沿溪床的一条水面带(略高于溪床)。</summary>
        static void BuildStream(Transform t)
        {
            var vs = new List<Vector3>(); var cs = new List<Color>(); var tri = new List<int>();
            for (float z = -320; z <= 320; z += 4)
            {
                float sx = SuolongGorge.StreamX(z), w = 3.2f + .8f * Mathf.Sin(z * .05f);
                float y = SuolongGorge.Height(sx, z) + .45f;
                vs.Add(P(sx - w, y, z)); vs.Add(P(sx + w, y, z));
                cs.Add(new Color(.10f, .20f, .24f)); cs.Add(new Color(.12f, .24f, .28f));
            }
            for (int i = 0; i + 3 < vs.Count; i += 2) { tri.Add(i); tri.Add(i + 2); tri.Add(i + 1); tri.Add(i + 1); tri.Add(i + 2); tri.Add(i + 3); }
            var m = new Mesh { name = "stream" }; m.SetVertices(vs); m.SetColors(cs); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            if (m.normals[2].y < 0) { tri.Reverse(); m.SetTriangles(tri, 0); m.RecalculateNormals(); }
            var g = new GameObject("stream"); g.transform.SetParent(t, false); g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = TownKit.WaterMat; r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void BuildRocks(Transform t)
        {
            int ri = 0;
            foreach (var c in SuolongGorge.Rocks())
            {
                Art.MeshObj("boulder", t, HuntScene.Boulder(ri), HuntScene.RockMat, P(c.X, c.Y0 + .6f, c.Z), new Vector3(c.R * 1.25f, c.R * 1.6f, c.R * 1.2f), Quaternion.Euler(0, ri * 47, 0)); ri++;
            }
            var rnd = new System.Random(77);
            for (int i = 0; i < 70; i++)
            {
                float z = -300 + (float)rnd.NextDouble() * 600, side = rnd.NextDouble() < .5 ? -1 : 1, x = SuolongGorge.StreamX(z) * .35f + side * (SuolongGorge.HalfWidth(z) + 4 + (float)rnd.NextDouble() * 50);
                float h = SuolongGorge.Height(x, z), s = 3f + (float)rnd.NextDouble() * 8f;
                var g = Art.MeshObj("crag", t, HuntScene.Boulder(i + 2), HuntScene.RockMat, P(x, h - s * .3f, z), new Vector3(s * 1.1f, s * 1.5f, s), Quaternion.Euler(0, i * 67, (float)rnd.NextDouble() * 14 - 7));
                g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            // 涧底碎石(小)
            for (int i = 0; i < 60; i++)
            {
                float z = -120 + (float)rnd.NextDouble() * 240, x = SuolongGorge.StreamX(z) * .35f + ((float)rnd.NextDouble() * 2 - 1) * (SuolongGorge.HalfWidth(z) - 4);
                float s = .5f + (float)rnd.NextDouble() * 1.2f, h = SuolongGorge.Height(x, z);
                var g = Art.MeshObj("pebble", t, HuntScene.Boulder(i), HuntScene.RockMat, P(x, h - s * .2f, z), new Vector3(s, s * .6f, s * 1.1f), Quaternion.Euler(0, i * 37, 0));
                g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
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
