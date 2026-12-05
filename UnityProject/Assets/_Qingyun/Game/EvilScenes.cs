using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>邪道·雾都线的场景: 山间小路(mountain_path)、心灯庙(xindeng_temple)。坐标为 Core 坐标, 经 P() 映射到 Unity(z 取反)。</summary>
    public static class EvilScenes
    {
        static Vector3 P(float x, float y, float z) => new Vector3(x, y, -z);

        // ============================================================ 灵光寺(心灯庙下院)
        public static TownInfo TempleInfo(TownInfo t)
        {
            t.Name = "灵光寺"; t.Radius = TemplePlan.Radius; t.SpawnX = TemplePlan.PlayerSpawn.X; t.SpawnZ = TemplePlan.PlayerSpawn.Z; t.ExitX = 0; t.ExitZ = 999; t.ExitLabel = "";
            return t;
        }

        /// <summary>灵光寺外观: 台地/石阶/悬崖/远山/云海 + TemplePlan 全部结构(TownKit, 殿宇可进入) + 甬道铺地、月台、放生池、石灯、松柏。</summary>
        public static TownInfo BuildTemple(TownInfo info)
        {
            var root = new GameObject("Scene_LingguangTemple"); info.Root = root; var t = root.transform;
            Scenery.SetupLight(t, new Color(.62f, .7f, .92f), .85f, new Color(.16f, .19f, .24f), new Color(.07f, .1f, .14f), .0058f, new Color(.08f, .16f, .26f));
            if (Scenery.Sun != null) Scenery.Sun.transform.rotation = Quaternion.Euler(34, 200, 0);
            Art.Moon(t, new Vector3(.35f, .42f, .85f), 30);
            TownKit.Reset(t, true); TownKit.Plaques["山门"] = "灵光寺";
            var plan = TemplePlan.Build();
            // 地面 / 山换装(LevelDress.Temple): 地形 + 松林 + 崖石 + 草换新画法; false = 不支持, 走旧画法
            bool nat = LevelDress.Temple(t, (x, z) => !UnderBuilding(plan, x, z, 1f), out var crag);
            if (!nat) BuildTempleTerrain(t);
            var bt = Prim.Empty("structures", t).transform;
            foreach (var s in plan) TownKit.Build(s, bt);
            BuildTempleGrounds(t, plan);
            if (!nat) BuildTempleForest(t);
            // 远山 + 云海(台地在山顶, 四周云海低于悬崖)
            var ridge = nat ? crag : Mats.Toon(new Color(.36f, .42f, .46f), .3f, null, .15f); var rnd = new System.Random(31);
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2 / 16 + (float)rnd.NextDouble() * .2f, r = 300 + (float)rnd.NextDouble() * 80; float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                float h = 80 + (float)rnd.NextDouble() * 70 + (z < 0 ? 50 : 0);
                Art.Peak(t, P(x, -90, z), h, 45 + (float)rnd.NextDouble() * 25, 2100 + i, false, ridge);
            }
            Scenery.CloudSea(t, -52f, 300, 150, 11, .5f, 30, 70);
            return info;
        }

        static void BuildTempleTerrain(Transform t)
        {
            const float x0 = -240, x1 = 240, z0 = -270, z1 = 240, step = 3f;
            int nx = Mathf.CeilToInt((x1 - x0) / step) + 1, nz = Mathf.CeilToInt((z1 - z0) / step) + 1;
            var v = new Vector3[nx * nz]; var col = new Color[nx * nz]; var hs = new float[nx * nz];
            Color court = new Color(.25f, .27f, .24f), grass = new Color(.15f, .24f, .16f), rock = new Color(.3f, .32f, .35f), stair = new Color(.4f, .39f, .37f), high = new Color(.38f, .41f, .45f);
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
                {
                    float x = x0 + i * step, z = z0 + j * step; float h = TemplePlan.Height(x, z); hs[j * nx + i] = h; v[j * nx + i] = P(x, h - .02f, z);
                    bool inWall = Mathf.Abs(x) < 58.5f && z > -71.5f && z < 61.5f; bool plat = Mathf.Abs(x) <= TemplePlan.PlateauHW && z >= TemplePlan.PlateauN && z <= TemplePlan.PlateauS;
                    float k = Mathf.Abs((float)((i * 7349 + j * 1931) % 97)) / 97f;
                    Color c = inWall ? court : plat ? grass : Mathf.Abs(x) <= 6.5f && z > 66 && z < 127 ? stair : Color.Lerp(grass, rock, Mathf.Clamp01(-h / 40f));
                    if (h > 8) c = Color.Lerp(c, high, Mathf.Clamp01((h - 8) / 20f));
                    c *= .9f + k * .18f; c.a = 1; col[j * nx + i] = c;
                }
            for (int j = 1; j < nz - 1; j++) for (int i = 1; i < nx - 1; i++)
                {
                    float gx = (hs[j * nx + i + 1] - hs[j * nx + i - 1]) / (2 * step), gz = (hs[(j + 1) * nx + i] - hs[(j - 1) * nx + i]) / (2 * step);
                    float sl = Mathf.Sqrt(gx * gx + gz * gz); if (sl > .65f) col[j * nx + i] = Color.Lerp(col[j * nx + i], rock, Mathf.Clamp01((sl - .65f) * 1.5f));
                }
            var tris = new int[(nx - 1) * (nz - 1) * 6]; int q = 0;
            for (int j = 0; j + 1 < nz; j++) for (int i = 0; i + 1 < nx; i++) { int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1; tris[q++] = a; tris[q++] = b; tris[q++] = c; tris[q++] = b; tris[q++] = d; tris[q++] = c; }
            var m = new Mesh { name = "templeTerrain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, colors = Lin(col), triangles = tris };
            m.RecalculateNormals(); m.RecalculateBounds();
            if (m.normals.Length > 0 && m.normals[nx * (nz / 2) + nx / 2].y < 0) { System.Array.Reverse(tris); m.triangles = tris; m.RecalculateNormals(); }
            var g = new GameObject("terrain"); g.transform.SetParent(t, false); g.AddComponent<MeshFilter>().sharedMesh = m;
            var mat = Mats.Toon(Color.white, 0f, null, .2f); if (mat.HasProperty("_Flat")) mat.SetFloat("_Flat", 1f); mat.enableInstancing = true;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static bool UnderBuilding(List<Structure> plan, float x, float z, float pad)
        {
            foreach (var s in plan)
            {
                if (!s.Hollow && s.Kind != StructureKind.Pagoda && s.Kind != StructureKind.Shrine && s.Kind != StructureKind.Statue) continue;
                float c = Mathf.Cos(s.Yaw), sn = Mathf.Sin(s.Yaw), dx = x - s.X, dz = z - s.Z; float lx = dx * c - dz * sn, lz = dx * sn + dz * c;
                if (Mathf.Abs(lx) < s.W * .5f + pad && Mathf.Abs(lz) < s.D * .5f + pad) return true;
            }
            return false;
        }

        /// <summary>石灯笼(石座 + 灯室 + 宝顶), 灯室发光。</summary>
        static void StoneLantern(KitMesh k, Transform glowParent, Vector3 p, float s, bool lit)
        {
            Color st = new Color(.52f, .51f, .48f);
            k.Prism(p, .45f * s, .4f * s, .25f * s, 6, st * .85f); k.Prism(p + new Vector3(0, .25f * s, 0), .14f * s, .14f * s, .9f * s, 6, st);
            k.Prism(p + new Vector3(0, 1.15f * s, 0), .38f * s, .32f * s, .12f * s, 6, st);
            k.Sub = lit ? 1 : 0; k.Box(p + new Vector3(0, 1.48f * s, 0), new Vector3(.36f, .42f, .36f) * s, lit ? new Color(1f, .78f, .45f) : new Color(.2f, .18f, .16f)); k.Sub = 0;
            for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2) k.Box(p + new Vector3(sx * .2f * s, 1.48f * s, sz * .2f * s), new Vector3(.08f, .44f, .08f) * s, st);
            k.Prism(p + new Vector3(0, 1.7f * s, 0), .55f * s, .08f * s, .35f * s, 6, st * .9f); k.Ellipsoid(p + new Vector3(0, 2.1f * s, 0), new Vector3(.1f, .12f, .1f) * s, st, 6, 3);
            if (lit) TownKit.Glow(glowParent, p + new Vector3(0, 1.48f * s, 0), 2.2f * s, new Color(1f, .62f, .28f, .5f));
        }

        static void BuildTempleGrounds(Transform t, List<Structure> plan)
        {
            var k = new KitMesh(); var rnd = new System.Random(12); var gp = Prim.Empty("grounds", t).transform;
            TownKit.GlowBatchBegin(gp);
            // 中庭铺地: 方石板(避开殿宇地面), 中轴甬道用更浅的长条石
            for (float z = -46; z < 58; z += 2.4f) for (float x = -30; x < 30; x += 2.4f)
                {
                    float cx = x + 1.2f, cz = z + 1.2f; if (UnderBuilding(plan, cx, cz, .3f)) continue; if (cz > 24 && cz < 30 && Mathf.Abs(cx) < 7.6f) continue;
                    bool axis = Mathf.Abs(cx) < 3.2f; float kk = .85f + (float)rnd.NextDouble() * .2f; Color c = axis ? new Color(.46f * kk, .45f * kk, .42f * kk) : new Color(.35f * kk, .35f * kk, .34f * kk);
                    float y = axis ? .035f : .02f; k.Quad(P(x + .05f, y, z + .05f), P(x + 2.35f, y, z + .05f), P(x + 2.35f, y, z + 2.35f), P(x + .05f, y, z + 2.35f), c, Vector3.up);
                }
            // 甬道通往两侧(僧寮、塔林)与后院
            for (float x = -54; x < 54; x += 2.2f) foreach (float z in new[] { 8f, -34f })
                {
                    if (Mathf.Abs(x) < 30 || UnderBuilding(plan, x + 1.1f, z, .3f)) continue; float kk = .85f + (float)rnd.NextDouble() * .2f;
                    k.Quad(P(x + .05f, .03f, z - 1.4f), P(x + 2.15f, .03f, z - 1.4f), P(x + 2.15f, .03f, z + 1.4f), P(x + .05f, .03f, z + 1.4f), new Color(.42f * kk, .41f * kk, .39f * kk), Vector3.up);
                }
            // 大殿前月台 + 石栏 + 香炉前供台
            k.Box(P(0, .06f, 1.2f), new Vector3(26, .12f, 8.4f), new Color(.44f, .43f, .41f));
            for (int sd = -1; sd <= 1; sd += 2)
            {
                for (float x = 3.5f; x <= 13; x += 1.9f) { k.Box(P(sd * x, .6f, 5.3f), new Vector3(.3f, 1f, .3f), new Color(.6f, .59f, .56f)); k.Ellipsoid(P(sd * x, 1.15f, 5.3f), new Vector3(.17f, .15f, .17f), new Color(.6f, .59f, .56f), 6, 3); }
                k.Box(P(sd * 8.25f, .85f, 5.3f), new Vector3(9.5f, .14f, .16f), new Color(.6f, .59f, .56f)); k.Box(P(sd * 8.25f, .3f, 5.3f), new Vector3(9.5f, .4f, .12f), new Color(.55f, .54f, .51f));
                k.Box(P(sd * 13, .6f, .8f), new Vector3(.16f, .14f, 8.6f) + new Vector3(0, .0f, 0), new Color(.6f, .59f, .56f));
            }
            // 放生池: 石砌池沿 + 水面 + 荷叶 + 中间石板桥
            float pz = 27, phw = 7, phd = 2.5f; var water = new KitMesh();
            water.Quad(P(-phw, .04f, pz - phd), P(phw, .04f, pz - phd), P(phw, .04f, pz + phd), P(-phw, .04f, pz + phd), Color.white, Vector3.up);
            water.Build("pond water", gp, TownKit.WaterMat, TownKit.Warm);
            Color rim = new Color(.5f, .49f, .46f);
            for (int sd = -1; sd <= 1; sd += 2) { k.Box(P(0, .2f, pz + sd * (phd + .25f)), new Vector3(phw * 2 + 1, .4f, .5f), rim); k.Box(P(sd * (phw + .25f), .2f, pz), new Vector3(.5f, .4f, phd * 2), rim); }
            for (int i = 0; i < 16; i++) { float x = ((float)rnd.NextDouble() * 2 - 1) * (phw - .6f), z = pz + ((float)rnd.NextDouble() * 2 - 1) * (phd - .4f); if (Mathf.Abs(x) < 1.8f) continue; k.Prism(P(x, .05f, z), .4f + (float)rnd.NextDouble() * .3f, .4f, .03f, 8, new Color(.16f, .32f, .18f)); if (i % 4 == 0) k.Ellipsoid(P(x + .2f, .22f, z), new Vector3(.13f, .16f, .13f), new Color(.9f, .55f, .62f), 6, 3); }
            k.Box(P(0, .2f, pz), new Vector3(2.8f, .2f, phd * 2 + 1.4f), new Color(.52f, .51f, .48f));
            for (int sd = -1; sd <= 1; sd += 2) { k.Box(P(sd * 1.35f, .55f, pz), new Vector3(.14f, .12f, phd * 2 + 1.2f), rim); for (int q = -1; q <= 1; q++) k.Box(P(sd * 1.35f, .4f, pz + q * phd), new Vector3(.2f, .5f, .2f), rim); }
            // 石阶: 台地南缘 z=70 → 125 逐级下降; 两侧石栏 + 石灯
            float zs = TemplePlan.PlateauS; int n = 61; float run = 55f / n;
            k.Box(P(0, .05f, 66), new Vector3(12, .1f, 8), new Color(.45f, .44f, .42f));
            for (int i = 0; i < n; i++)
            {
                float za = zs + i * run, zb = za + run, ya = TemplePlan.Height(0, za), yb = TemplePlan.Height(0, zb); float kk = .9f + (float)rnd.NextDouble() * .12f;
                k.Box(P(0, (ya + yb) * .5f - .15f, (za + zb) * .5f), new Vector3(11.6f, ya - yb + .3f, run + .02f), new Color(.46f * kk, .45f * kk, .43f * kk));
            }
            for (int sd = -1; sd <= 1; sd += 2)
            {
                for (int i = 0; i < 11; i++)
                {
                    float za = zs + i * 5, zb = za + 5, ya = TemplePlan.Height(0, za), yb = TemplePlan.Height(0, zb);
                    k.Beam(P(sd * 6.1f, ya + .9f, za), P(sd * 6.1f, yb + .9f, zb), .22f, .16f, new Color(.58f, .57f, .54f));
                    k.Box(P(sd * 6.1f, ya + .45f, za), new Vector3(.3f, 1.1f, .3f), new Color(.55f, .54f, .51f));
                    if (i % 2 == 0) StoneLantern(k, gp, P(sd * 7.6f, TemplePlan.Height(sd * 7.6f > 6.5f ? 0 : 0, za + 2.5f) - .05f, za + 2.5f), 1f, true);
                }
            }
            // 中庭石灯(中轴两侧) + 塔林前、僧寮前
            foreach (float z in new[] { 52f, 44f, 12f, 4f, -40f })
                for (int sd = -1; sd <= 1; sd += 2) StoneLantern(k, gp, P(sd * 5f, 0, z), 1.1f, true);
            foreach (var p in new[] { new Vector2(-34, -46), new Vector2(-46, -26), new Vector2(31, 30), new Vector2(31, 8), new Vector2(31, -14) }) StoneLantern(k, gp, P(p.x, 0, p.y), .9f, rnd.NextDouble() < .8);
            // 庭院里的小灌木/石块
            for (int i = 0; i < 40; i++)
            {
                float x = ((float)rnd.NextDouble() * 2 - 1) * 56, z = -70 + (float)rnd.NextDouble() * 130; if (Mathf.Abs(x) < 31 && z > -47 && z < 58 || UnderBuilding(plan, x, z, 1.5f)) continue;
                k.Ellipsoid(P(x, .2f, z), new Vector3(.8f, .6f, .8f) * (.7f + (float)rnd.NextDouble() * .6f), new Color(.12f, .25f, .15f), 6, 3);
            }
            TownKit.GlowBatchEnd();
            k.Build("temple grounds", gp, TownKit.Body, TownKit.Warm);
        }

        /// <summary>台地四周山坡上的松林(按区块合并网格)。</summary>
        static void BuildTempleForest(Transform t)
        {
            var chunks = new Dictionary<int, KitMesh>(); var rnd = new System.Random(77); int made = 0;
            for (int i = 0; i < 6000 && made < 520; i++)
            {
                float x = (float)(rnd.NextDouble() * 2 - 1) * 230, z = -260 + (float)rnd.NextDouble() * 490;
                if (Mathf.Abs(x) < TemplePlan.PlateauHW + 3 && z > TemplePlan.PlateauN - 3 && z < TemplePlan.PlateauS + 3) continue;
                if (Mathf.Abs(x) < 10 && z > 66 && z < 132) continue;
                float h = TemplePlan.Height(x, z); if (h < -48) continue;
                float gx = TemplePlan.Height(x + 2, z) - TemplePlan.Height(x - 2, z), gz = TemplePlan.Height(x, z + 2) - TemplePlan.Height(x, z - 2); if (Mathf.Sqrt(gx * gx + gz * gz) / 4 > 1.6f && rnd.NextDouble() < .7) continue;
                int key = Mathf.FloorToInt(x / 80) * 100 + Mathf.FloorToInt(z / 80); KitMesh k; if (!chunks.TryGetValue(key, out k)) chunks[key] = k = new KitMesh();
                if (rnd.NextDouble() < .2) TownKit.Cypress(k, P(x, h - .3f, z), 7 + (float)rnd.NextDouble() * 4, rnd, false); else TownKit.Pine(k, P(x, h - .3f, z), 6 + (float)rnd.NextDouble() * 6, rnd);
                made++;
            }
            var fp = Prim.Empty("forest", t).transform;
            foreach (var kv in chunks) kv.Value.Build("pines_" + kv.Key, fp, TownKit.Body, TownKit.Warm);
            // 悬崖边的山石
            var rockMat = Mats.Toon(new Color(.34f, .37f, .40f), .5f); rockMat.enableInstancing = true;
            for (int i = 0; i < 26; i++)
            {
                float a = i * Mathf.PI * 2 / 26; float x = Mathf.Clamp(Mathf.Cos(a) * 80, -64, 64), z = Mathf.Clamp(Mathf.Sin(a) * 90, -84, 76); if (Mathf.Abs(x) < 12 && z > 60) continue;
                float h = TemplePlan.Height(x, z); var g = new GameObject("cliff rock"); g.transform.SetParent(fp, false); g.transform.localPosition = P(x, h - 1.5f, z);
                g.AddComponent<MeshFilter>().sharedMesh = Art.RockMesh(800 + i, 3 + (i % 3), 2.5f + (i % 4) * .6f); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = rockMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // ============================================================ 山间小路
        public static TownInfo MountainInfo(TownInfo t)
        {
            t.Name = "青云山道"; t.Radius = MountainPath.Radius; t.SpawnX = -22; t.SpawnZ = 18; t.ExitX = 0; t.ExitZ = 999; t.ExitLabel = "";
            return t;
        }

        public static TownInfo BuildMountainPath(TownInfo info)
        {
            var root = new GameObject("Scene_MountainPath"); info.Root = root; var t = root.transform;
            // 月夜山谷: 冷月光 + 低雾
            Scenery.SetupLight(t, new Color(.62f, .7f, .92f), .85f, new Color(.16f, .19f, .24f), new Color(.07f, .1f, .14f), .0068f, new Color(.08f, .16f, .26f));
            if (Scenery.Sun != null) Scenery.Sun.transform.rotation = Quaternion.Euler(28, 210, 0);
            Art.Moon(t, new Vector3(-.4f, .45f, .8f), 26);
            bool nat = LevelDress.MountainPath(t);      // 新地表 / 路 / 石 / 松 / 草(NatureKit, 只是外观); 不支持时回到下面的旧画法
            if (!nat) BuildTerrain(t);
            BuildWater(t);
            var rnd = new System.Random(7);
            if (!nat) {
            // 松林: 坡上成片, 路边稀疏, 路面不长树
            // (性能) 300 棵松按 80 米分块合并成少数几个网格, 共享 TownKit 的顶点色材质
            int pines = 0; var pineChunks = new Dictionary<int, KitMesh>();
            for (int i = 0; i < 2400 && pines < 320; i++)
            {
                float x = (float)(rnd.NextDouble() * 2 - 1) * 300, z = (float)(rnd.NextDouble() * 2 - 1) * 300;
                float d = MountainPath.Nearest(x, z, out _, out _, out _); if (d < 7 || d > 120) continue;
                float h = MountainPath.Height(x, z); if (h < MountainPath.WaterY + 1) continue;
                if (d > 30 && rnd.NextDouble() < .35) continue;
                int key = Mathf.FloorToInt(x / 80) * 100 + Mathf.FloorToInt(z / 80); KitMesh pk; if (!pineChunks.TryGetValue(key, out pk)) pineChunks[key] = pk = new KitMesh();
                TownKit.Pine(pk, P(x, h - .2f, z), 5f * (.9f + (float)rnd.NextDouble() * .9f), rnd); pines++;
            }
            var forest = Prim.Empty("forest", t).transform; foreach (var kv in pineChunks) kv.Value.Build("pines_" + kv.Key, forest, TownKit.Body, TownKit.Warm);
            // 路边山石(与 Core 碰撞同源)
            var rockMat = Mats.Toon(new Color(.34f, .37f, .40f), .5f);
            int ri = 0;
            foreach (var c in MountainPath.Rocks(11))
            {
                var g = new GameObject("rock"); g.transform.SetParent(t, false); g.transform.localPosition = P(c.X, c.Y0 + 1.2f, c.Z);
                g.AddComponent<MeshFilter>().sharedMesh = Art.RockMesh(500 + ri++, c.R * 1.6f, c.R);
                g.AddComponent<MeshRenderer>().sharedMaterial = rockMat; g.transform.localRotation = Quaternion.Euler(0, ri * 47, 0);
            }
            // 路面: 沿路撒石阶/踏石, 上坡段更密
            var step = Mats.Toon(new Color(.46f, .43f, .38f), .4f);
            foreach (var route in MountainPath.Routes)
                for (int i = 0; i + 1 < route.Length; i++)
                {
                    var a = route[i]; var b = route[i + 1]; float len = Mathf.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z)); float slope = Mathf.Abs(b.H - a.H) / Mathf.Max(1, len);
                    int n = Mathf.RoundToInt(len / (slope > .12f ? 2.2f : 5.5f)); float yaw = Mathf.Atan2(b.X - a.X, -(b.Z - a.Z)) * Mathf.Rad2Deg;
                    for (int k = 0; k < n; k++)
                    {
                        float u = (k + .5f) / n, x = Mathf.Lerp(a.X, b.X, u), z = Mathf.Lerp(a.Z, b.Z, u); if (rnd.NextDouble() < .25) continue;
                        float h = MountainPath.Height(x, z);
                        var s = Prim.Make(PrimitiveType.Cube, t, step, P(x + (float)(rnd.NextDouble() - .5) * 1.2f, h + .02f, z), new Vector3(slope > .12f ? 4.6f : 1.2f + (float)rnd.NextDouble(), .18f, slope > .12f ? .8f : .9f));
                        s.transform.localRotation = Quaternion.Euler(0, yaw + (float)(rnd.NextDouble() - .5) * 14, 0);
                    }
                }
            }      // !nat
            BuildJunction(t);
            BuildBrokenBridge(t);
            BuildFerry(t);
            BuildPassGate(t);
            return info;
        }

        static void BuildTerrain(Transform t)
        {
            const float x0 = -300, x1 = 330, z0 = -310, z1 = 200, step = 4f;
            int nx = Mathf.CeilToInt((x1 - x0) / step) + 1, nz = Mathf.CeilToInt((z1 - z0) / step) + 1;
            var v = new Vector3[nx * nz]; var col = new Color[nx * nz]; var hs = new float[nx * nz];
            Color path = new Color(.42f, .36f, .28f), verge = new Color(.24f, .30f, .20f), grass = new Color(.16f, .25f, .17f), rock = new Color(.30f, .32f, .34f), high = new Color(.38f, .40f, .44f), shore = new Color(.30f, .28f, .22f);
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
                {
                    float x = x0 + i * step, z = z0 + j * step; float h = MountainPath.Height(x, z); hs[j * nx + i] = h; v[j * nx + i] = P(x, h, z);
                    float d = MountainPath.Nearest(x, z, out float ph, out _, out _);
                    Color c = d < MountainPath.PathHalf + .6f ? path : d < 9 ? Color.Lerp(path, verge, (d - MountainPath.PathHalf) / 6f) : grass;
                    float k = Mathf.Abs((float)((i * 7349 + j * 1931) % 97)) / 97f; c *= .9f + k * .18f;
                    if (h - ph > 26) c = Color.Lerp(c, high, Mathf.Clamp01((h - ph - 26) / 30f));
                    if (h < MountainPath.WaterY + 1.5f) c = shore;
                    col[j * nx + i] = c;
                }
            // 陡坡着岩色
            for (int j = 1; j < nz - 1; j++) for (int i = 1; i < nx - 1; i++)
                {
                    float gx = (hs[j * nx + i + 1] - hs[j * nx + i - 1]) / (2 * step), gz = (hs[(j + 1) * nx + i] - hs[(j - 1) * nx + i]) / (2 * step);
                    float sl = Mathf.Sqrt(gx * gx + gz * gz); if (sl > .7f) col[j * nx + i] = Color.Lerp(col[j * nx + i], rock, Mathf.Clamp01((sl - .7f) * 1.5f));
                }
            var tris = new int[(nx - 1) * (nz - 1) * 6]; int q = 0;
            for (int j = 0; j + 1 < nz; j++) for (int i = 0; i + 1 < nx; i++)
                {
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                    // Unity z 取反后绕序翻转, 保证法线朝上
                    tris[q++] = a; tris[q++] = b; tris[q++] = c; tris[q++] = b; tris[q++] = d; tris[q++] = c;
                }
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, colors = Lin(col), triangles = tris };
            m.RecalculateNormals(); m.RecalculateBounds();
            if (m.normals.Length > 0 && m.normals[nx * (nz / 2) + nx / 2].y < 0) { System.Array.Reverse(tris); m.triangles = tris; m.RecalculateNormals(); }
            var g = new GameObject("terrain"); g.transform.SetParent(t, false);
            g.AddComponent<MeshFilter>().sharedMesh = m; var mat = Mats.Toon(Color.white, 0f, null, .2f); if (mat.HasProperty("_Flat")) mat.SetFloat("_Flat", 1f);
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
        static Color[] Lin(Color[] c) { if (QualitySettings.activeColorSpace == ColorSpace.Linear) for (int i = 0; i < c.Length; i++) c[i] = c[i].linear; return c; }

        static void BuildWater(Transform t)
        {
            var w = Prim.Make(PrimitiveType.Cube, t, Mats.Glass(new Color(.10f, .20f, .28f, .82f)), P(320, MountainPath.WaterY, -10), new Vector3(220, .05f, 380), "river");
            Prim.Make(PrimitiveType.Cube, t, Mats.Glow(new Color(.35f, .5f, .7f, .25f), .6f), P(300, MountainPath.WaterY + .06f, -10), new Vector3(140, .02f, 3), "moon glint");
        }

        /// <summary>岔口: 路亭 + 指路石 + 两块路牌。</summary>
        static void BuildJunction(Transform t)
        {
            float h = MountainPath.Height(9, 9);
            Art.Pavilion(t, P(10, h, 10), 1.6f);
            var stone = Mats.Toon(new Color(.52f, .5f, .46f), .5f); var wood = Mats.Toon(new Color(.36f, .24f, .16f), .5f);
            float hs = MountainPath.Height(-6, 4);
            Prim.Make(PrimitiveType.Cube, t, stone, P(-6, hs + 1.1f, 4), new Vector3(1.1f, 2.4f, .4f), "stele");
            Label(t, "青云山道", P(-6, hs + 1.3f, 3.7f), 34, new Color(.85f, .82f, .7f), 180);
            // 路牌: 北→山门 东→渡口
            float hp = MountainPath.Height(4, -6);
            Prim.Make(PrimitiveType.Cylinder, t, wood, P(4, hp + 1.4f, -6), new Vector3(.18f, 1.4f, .18f));
            var n = Prim.Make(PrimitiveType.Cube, t, wood, P(3.2f, hp + 2.5f, -6.4f), new Vector3(1.8f, .45f, .08f)); n.transform.localRotation = Quaternion.Euler(0, -70, 0);
            var e = Prim.Make(PrimitiveType.Cube, t, wood, P(5f, hp + 2.0f, -6), new Vector3(1.8f, .45f, .08f)); e.transform.localRotation = Quaternion.Euler(0, 10, 0);
            Label(t, "北 · 青云山门", P(2.4f, hp + 3.1f, -6.2f), 22, new Color(.95f, .9f, .75f), 0);
            Label(t, "东 · 江口渡", P(6.0f, hp + 1.55f, -6f), 22, new Color(.95f, .9f, .75f), 0);
        }

        /// <summary>东支跨山涧的木桥(半边塌了, 还能走)。</summary>
        static void BuildBrokenBridge(Transform t)
        {
            var wood = Mats.Toon(new Color(.32f, .21f, .14f), .5f); var rope = Mats.Toon(new Color(.5f, .42f, .3f), .3f);
            float x0 = 84, z0 = 2, x1 = 98, z1 = 9;
            float h0 = MountainPath.Height(x0, z0), h1 = MountainPath.Height(x1, z1); float yaw = Mathf.Atan2(x1 - x0, -(z1 - z0)) * Mathf.Rad2Deg;
            for (int k = 0; k < 9; k++)
            {
                float u = k / 8f; var p = P(Mathf.Lerp(x0, x1, u), Mathf.Lerp(h0, h1, u) + .25f, Mathf.Lerp(z0, z1, u));
                var plank = Prim.Make(PrimitiveType.Cube, t, wood, p, new Vector3(4.2f, .16f, 1.3f)); plank.transform.localRotation = Quaternion.Euler(k == 5 ? 12 : 0, yaw + 90, k == 5 ? 9 : 0);
            }
            foreach (float side in new[] { -2.1f, 2.1f })
                for (int k = 0; k <= 2; k++) { float u = k / 2f; Prim.Make(PrimitiveType.Cylinder, t, rope, P(Mathf.Lerp(x0, x1, u) + side * .4f, Mathf.Lerp(h0, h1, u) + .9f, Mathf.Lerp(z0, z1, u) + side), new Vector3(.16f, .9f, .16f)); }
        }

        /// <summary>东支尽头: 江边渡口(栈桥 + 系着的渡船 + 船灯)。</summary>
        static void BuildFerry(Transform t)
        {
            var wood = Mats.Toon(new Color(.30f, .20f, .13f), .5f); var dark = Mats.Toon(new Color(.16f, .12f, .10f), .5f);
            var f = MountainPath.Ferry; float h = MountainPath.Height(f.X, f.Z);
            var pier = Prim.Make(PrimitiveType.Cube, t, wood, P(f.X + 14, MountainPath.WaterY + .9f, f.Z), new Vector3(26, .3f, 3.4f), "pier");
            for (int k = 0; k < 6; k++) { Prim.Make(PrimitiveType.Cylinder, t, dark, P(f.X + 3 + k * 4.6f, MountainPath.WaterY - .6f, f.Z - 1.7f), new Vector3(.3f, 1.6f, .3f)); Prim.Make(PrimitiveType.Cylinder, t, dark, P(f.X + 3 + k * 4.6f, MountainPath.WaterY - .6f, f.Z + 1.7f), new Vector3(.3f, 1.6f, .3f)); }
            var boat = Prim.Empty("ferry boat", t); boat.transform.localPosition = P(f.X + 24, MountainPath.WaterY + .2f, f.Z + 4.5f);
            Prim.Make(PrimitiveType.Cube, boat.transform, dark, new Vector3(0, .3f, 0), new Vector3(2.6f, .7f, 9));
            Prim.Make(PrimitiveType.Cube, boat.transform, wood, new Vector3(0, 1.3f, .5f), new Vector3(2.2f, 1.3f, 3.2f));
            Art.Lantern(boat.transform, new Vector3(0, 2.4f, -3.6f), .8f);
            Art.Lantern(t, P(f.X + 2, h + 2.2f, f.Z - 2.2f), 1f);
            Label(t, "江口渡", P(f.X - 1, h + 3.6f, f.Z), 30, new Color(1f, .85f, .55f), 90);
        }

        /// <summary>北支尽头: 青云山口石关(过了关就是青云地界)。</summary>
        static void BuildPassGate(Transform t)
        {
            var stone = Mats.Toon(new Color(.48f, .48f, .5f), .6f); var roof = Mats.Toon(new Color(.16f, .27f, .33f), .6f, null, .7f); var red = Mats.Toon(new Color(.5f, .14f, .12f), .5f);
            var p = MountainPath.Pass; float h = MountainPath.Height(p.X, p.Z);
            var g = Prim.Empty("pass gate", t); g.transform.localPosition = P(p.X, h, p.Z + 6); g.transform.localRotation = Quaternion.Euler(0, 12, 0);
            Prim.Make(PrimitiveType.Cube, g.transform, stone, new Vector3(-5.5f, 4, 0), new Vector3(5, 8, 5));
            Prim.Make(PrimitiveType.Cube, g.transform, stone, new Vector3(5.5f, 4, 0), new Vector3(5, 8, 5));
            Prim.Make(PrimitiveType.Cube, g.transform, stone, new Vector3(0, 9, 0), new Vector3(16, 2.4f, 5.4f));
            Prim.Make(PrimitiveType.Cube, g.transform, red, new Vector3(0, 11.6f, 0), new Vector3(10, 2.8f, 4));
            MeshObj("roof", g.transform, Art.RoofMesh(), roof, new Vector3(0, 13.2f, 0), new Vector3(7.5f, 2.4f, 3.6f));
            Label(g.transform, "青云关", new Vector3(0, 9.1f, -2.8f), 40, new Color(1f, .9f, .6f), 180);
            Art.Lantern(g.transform, new Vector3(-3, 6.8f, -2.8f), 1f); Art.Lantern(g.transform, new Vector3(3, 6.8f, -2.8f), 1f);
        }

        public static GameObject MeshObj(string name, Transform parent, Mesh m, Material mat, Vector3 pos, Vector3 scale, Quaternion? rot = null)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale; if (rot.HasValue) g.transform.localRotation = rot.Value;
            g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mat; return g;
        }

        public static void Label(Transform parent, string text, Vector3 localPos, int size, Color c, float yawDeg)
        {
            var g = new GameObject("label " + text); g.transform.SetParent(parent, false); g.transform.localPosition = localPos; g.transform.localRotation = Quaternion.Euler(0, yawDeg, 0);
            var tm = g.AddComponent<TextMesh>(); tm.font = Fonts.Cjk; tm.text = text; tm.anchor = TextAnchor.MiddleCenter; tm.fontSize = size * 2; tm.characterSize = .05f; tm.color = c;
            if (tm.font != null) g.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
        }
    }
}
