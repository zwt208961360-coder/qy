using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 邪道第三章 · 古修洞府(gu_palace): 地底巨大溶洞里的金碧辉煌古修宫阙。
    /// 金瓦朱柱(TownKit.PalaceContext) + 汉白玉台阶栏杆 + 灵池 + 浮空金灯/金色光尘 + 金身镇兽 + 主殿夺宝祭台(古修遗宝)。
    /// 洞壁/穹顶/钟乳石在 PalacePlan.Radius 之外。坐标为 Core 坐标, 经 P() 映射到 Unity(z 取反)。
    /// 性能: 地形/洞壁/装饰全部合并成少数 KitMesh, 共享材质; 光晕合批; 只有一盏点光(祭台)。
    /// </summary>
    public static class PalaceScene
    {
        static Vector3 P(float x, float y, float z) => new Vector3(x, y, -z);
        static float H(float x, float z) => PalacePlan.Height(x, z);
        static Color Cl(float r, float g, float b) => new Color(r, g, b, 1);

        /// <summary>祭台上的古修遗宝(夺宝成功后隐藏, 重来时恢复)。</summary>
        public static GameObject Treasure;

        // ------------------------------------------------------------ 共享材质(跨场景重建复用)
        static Material _gold, _spirit, _terrain, _rock;
        /// <summary>金箔: 白底顶点色 + 暖金自发光 + 强边缘光。</summary>
        static Material GoldMat
        {
            get
            {
                if (_gold == null)
                {
                    _gold = Mats.Toon(Color.white, 0f, new Color(.34f, .21f, .05f), .8f); _gold.enableInstancing = true;
                    if (_gold.HasProperty("_ShadeColor")) _gold.SetColor("_ShadeColor", new Color(.5f, .32f, .14f));
                    if (_gold.HasProperty("_RimColor")) _gold.SetColor("_RimColor", new Color(1f, .82f, .45f));
                }
                return _gold;
            }
        }
        /// <summary>灵池水: 不透明碧玉色 + 自发光。</summary>
        static Material SpiritMat { get { if (_spirit == null) { _spirit = Mats.Toon(new Color(.12f, .42f, .4f), 0f, new Color(.06f, .38f, .34f), .9f); _spirit.enableInstancing = true; } return _spirit; } }
        static Material TerrainMat { get { if (_terrain == null) { _terrain = Mats.Toon(Color.white, 0f, null, .2f); if (_terrain.HasProperty("_Flat")) _terrain.SetFloat("_Flat", 1f); _terrain.enableInstancing = true; } return _terrain; } }
        static Material RockMat { get { if (_rock == null) { _rock = Mats.Toon(new Color(.3f, .25f, .21f), .4f, null, .25f); _rock.enableInstancing = true; } return _rock; } }

        static readonly Color Marble = Cl(.84f, .82f, .76f), MarbleD = Cl(.68f, .66f, .6f), GoldC = Cl(1f, .8f, .4f), GoldD = Cl(.8f, .58f, .24f), Vermil = Cl(.66f, .15f, .09f);
        static readonly Color RockC = Cl(.27f, .22f, .19f), RockD = Cl(.17f, .14f, .13f), RockGold = Cl(.48f, .38f, .2f);

        static float Rw => PalacePlan.CaveR;          // 洞壁起坡半径(再往外不可走)
        const float DomeY = 62f, DomeRise = 55f;

        // ------------------------------------------------------------ 入口
        public static TownInfo Info(TownInfo t)
        {
            t.Name = "古修洞府"; t.Radius = PalacePlan.Radius; t.SpawnX = PalacePlan.PlayerSpawn.X; t.SpawnZ = PalacePlan.PlayerSpawn.Z; t.ExitX = 0; t.ExitZ = 999; t.ExitLabel = "";
            return t;
        }

        public static TownInfo Build(TownInfo info)
        {
            var root = new GameObject("Scene_GuPalace"); info.Root = root; var t = root.transform;
            SetupLight(t);
            TownKit.Reset(t, true); TownKit.PalaceContext = true;
            var plan = PalacePlan.Build();
            var bt = Prim.Empty("structures", t).transform;
            Structure altar = null;
            foreach (var s in plan) { if (s.Name == "古修祭台") { altar = s; continue; } TownKit.Build(s, bt); }     // 祭台自己画(须弥座 + 遗宝)
            // 宫墙外的溶洞地面 + 洞壁下段换装(LevelDress.Palace, 种类 23 / 崖壁); 宫墙内汉白玉与灵池照旧(旧网格只留这部分)。false = 不支持, 全走旧画法
            bool nat = LevelDress.Palace(t, (x, z) => TerrH(x, z) - .02f, (x, z) => !Inner(x, z), Rw + 60f, 3f);
            BuildTerrain(t, nat);
            BuildCavern(t);
            BuildGrounds(t, plan);
            BuildAltar(t, altar);
            BuildMotes(t);
            return info;
        }

        /// <summary>地底: 暖金色顶光(穹顶裂隙透下的灵光) + 暖褐环境光 + 暗金雾。不黑, 保证可读。</summary>
        static void SetupLight(Transform t)
        {
            Color sun = new Color(1f, .8f, .52f), amb = new Color(.33f, .26f, .19f), fog = new Color(.16f, .11f, .07f);
            Scenery.SetupLight(t, sun, .8f, amb, fog, .0042f, new Color(.12f, .08f, .05f));
            // SetupLight 在夜景模式下会换成冷色月光, 这里强制回暖色
            if (Scenery.Sun != null) { Scenery.Sun.color = sun; Scenery.Sun.intensity = .8f; Scenery.Sun.transform.rotation = Quaternion.Euler(64, 150, 0); }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = amb;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogColor = fog; RenderSettings.fogDensity = .0042f;
        }

        // ------------------------------------------------------------ 地面 + 洞壁下段(一张网格)
        static float WallRise(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z); if (r <= Rw) return 0;
            float d = r - Rw, n = Mathf.PerlinNoise(x * .045f + 31, z * .045f + 7) * 10f * Mathf.Clamp01(d / 12f);
            return Mathf.Min(74f, d * 1.35f + d * d * .013f + n);
        }

        static float TerrH(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z), bx = x, bz = z; if (r > Rw) { bx = x * Rw / r; bz = z * Rw / r; }
            return H(bx, bz) + WallRise(x, z);
        }
        /// <summary>旧网格保留的部分(换装时): 宫墙内铺地与灵池。</summary>
        static bool Inner(float x, float z) { return WallRise(x, z) <= 0 && (InWalls(x, z) || InPool(x, z, 1.05f)); }

        static void BuildTerrain(Transform t, bool innerOnly = false)
        {
            float E = Rw + 60f, step = 3f; float x0 = -E, z0 = -E;
            int nx = Mathf.CeilToInt(2 * E / step) + 1, nz = nx;
            var v = new Vector3[nx * nz]; var col = new Color[nx * nz]; var hs = new float[nx * nz];
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
                {
                    float x = x0 + i * step, z = z0 + j * step, r = Mathf.Sqrt(x * x + z * z);
                    float bx = x, bz = z; if (r > Rw) { bx = x * Rw / r; bz = z * Rw / r; }
                    float rise = WallRise(x, z), h = H(bx, bz) + rise; hs[j * nx + i] = h; v[j * nx + i] = P(x, h - .02f, z);
                    float k = Mathf.Abs((float)((i * 7349 + j * 1931) % 97)) / 97f;
                    Color c;
                    if (rise <= 0 && InPool(x, z, 1.05f)) c = Cl(.1f, .26f, .24f);                                          // 灵池底
                    else if (rise <= 0 && InWalls(x, z)) c = Color.Lerp(Marble, MarbleD, .35f + k * .3f);                   // 宫墙内: 汉白玉铺地
                    else if (rise <= 0) c = Color.Lerp(Cl(.36f, .3f, .25f), RockC, Mathf.Clamp01(h / 6f) + k * .2f);       // 溶洞地面
                    else c = Color.Lerp(RockC, RockD, Mathf.Clamp01(rise / 60f) * .7f + k * .3f);
                    if (rise > 4 && Mathf.PerlinNoise(x * .11f, z * .11f) > .68f) c = Color.Lerp(c, RockGold, .7f);   // 金色矿脉
                    c *= .92f + k * .14f; c.a = 1; col[j * nx + i] = c;
                }
            var tris = new int[(nx - 1) * (nz - 1) * 6]; int q = 0;
            for (int j = 0; j + 1 < nz; j++) for (int i = 0; i + 1 < nx; i++)
                {
                    if (innerOnly && !Inner(x0 + (i + .5f) * step, z0 + (j + .5f) * step)) continue;      // 换装: 格子划分同 LevelDress.Palace 的地形, 两边正好互补
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1; tris[q++] = a; tris[q++] = b; tris[q++] = c; tris[q++] = b; tris[q++] = d; tris[q++] = c;
                }
            if (q < tris.Length) System.Array.Resize(ref tris, q);
            var m = new Mesh { name = "palaceTerrain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, colors = Lin(col), triangles = tris };
            m.RecalculateNormals(); m.RecalculateBounds();
            if (m.normals.Length > 0 && m.normals[nx * (nz / 2) + nx / 2].y < 0) { System.Array.Reverse(tris); m.triangles = tris; m.RecalculateNormals(); }
            var g = new GameObject("terrain"); g.transform.SetParent(t, false); g.AddComponent<MeshFilter>().sharedMesh = m;
            var r0 = g.AddComponent<MeshRenderer>(); r0.sharedMaterial = TerrainMat; r0.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        static Color[] Lin(Color[] c) { if (QualitySettings.activeColorSpace == ColorSpace.Linear) for (int i = 0; i < c.Length; i++) c[i] = c[i].linear; return c; }

        // ------------------------------------------------------------ 穹顶 + 钟乳石 + 洞壁金晶 + 巨石
        static void BuildCavern(Transform t)
        {
            var cp = Prim.Empty("cavern", t).transform; var rnd = new System.Random(4242);
            var k = new KitMesh();
            float Rc = Rw + 46f; const int seg = 40, rings = 9;
            System.Func<int, int, Vector3> dome = (ri, si) =>
            {
                float ph = ri / (float)rings * 1.45f, th = si * Mathf.PI * 2 / seg;
                float n = 1f + (Mathf.PerlinNoise(si * .37f + 3, ri * .53f + 9) - .5f) * .16f;
                float rr = Mathf.Cos(ph) * Rc * n; return P(Mathf.Cos(th) * rr, DomeY + Mathf.Sin(ph) * DomeRise * n, Mathf.Sin(th) * rr);
            };
            for (int ri = 0; ri < rings; ri++)
                for (int si = 0; si < seg; si++)
                {
                    Vector3 a = dome(ri, si), b = dome(ri, si + 1), c = dome(ri + 1, si + 1), d = dome(ri + 1, si);
                    Vector3 cen = (a + b + c + d) * .25f, inward = new Vector3(0, DomeY + 10, 0) - cen;
                    float kk = (float)rnd.NextDouble(); Color col = Color.Lerp(RockD, RockC, kk * .7f); if (kk > .9f) col = Color.Lerp(col, RockGold, .6f);
                    k.Quad(a, b, c, d, col, inward);
                }
            // 顶心封口
            Vector3 apex = P(0, DomeY + DomeRise + 4, 0);
            for (int si = 0; si < seg; si++) k.Tri(dome(rings, si), dome(rings, si + 1), apex, RockD, Vector3.down);
            // 钟乳石(倒挂) + 石笋
            for (int i = 0; i < 90; i++)
            {
                float th = (float)rnd.NextDouble() * Mathf.PI * 2, ph = .15f + (float)rnd.NextDouble() * 1.1f;
                float rr = Mathf.Cos(ph) * Rc * .97f, y = DomeY + Mathf.Sin(ph) * DomeRise * .95f, len = 5 + (float)rnd.NextDouble() * 16, rad = 1.2f + (float)rnd.NextDouble() * 2.6f;
                var p = P(Mathf.Cos(th) * rr, y - len, Mathf.Sin(th) * rr); Color c = Color.Lerp(RockC, RockD, (float)rnd.NextDouble());
                k.Prism(p, .12f, rad, len + 3, 6, c, (float)rnd.NextDouble() * 3);
                if (rnd.NextDouble() < .3) k.Prism(p + new Vector3(rad * .9f, len * .45f, 0), .08f, rad * .5f, len * .55f + 2, 5, c);
            }
            for (int i = 0; i < 70; i++)
            {
                float th = (float)rnd.NextDouble() * Mathf.PI * 2, r = Rw + 3 + (float)rnd.NextDouble() * 22; float x = Mathf.Cos(th) * r, z = Mathf.Sin(th) * r;
                float h = H(x * Rw / r, z * Rw / r) + WallRise(x, z), len = 3 + (float)rnd.NextDouble() * 9;
                k.Prism(P(x, h - 1, z), 1 + (float)rnd.NextDouble() * 1.8f, .1f, len, 6, Color.Lerp(RockC, RockGold, (float)rnd.NextDouble() * .4f), (float)rnd.NextDouble() * 3);
            }
            k.Build("dome", cp, TownKit.Body, TownKit.Warm);

            // 洞壁金晶簇(自发光) + 光晕
            var cr = new KitMesh(); TownKit.GlowBatchBegin(cp);
            for (int i = 0; i < 46; i++)
            {
                float th = i * Mathf.PI * 2 / 46 + (float)rnd.NextDouble() * .1f, r = Rw + 6 + (float)rnd.NextDouble() * 26; float x = Mathf.Cos(th) * r, z = Mathf.Sin(th) * r;
                float h = H(x * Rw / r, z * Rw / r) + WallRise(x, z) + .2f; bool jade = i % 3 == 0; Color cc = jade ? Cl(.45f, 1f, .82f) : Cl(1f, .82f, .42f);
                var p = P(x, h, z); cr.Sub = 1;
                for (int q = 0; q < 4; q++)
                {
                    float len = 1.6f + (float)rnd.NextDouble() * 3.2f;
                    cr.Push(p, Quaternion.Euler((float)rnd.NextDouble() * 50 - 25, (float)rnd.NextDouble() * 360, (float)rnd.NextDouble() * 50 - 25));
                    cr.Prism(Vector3.zero, .35f, .02f, len, 5, cc); cr.Pop();
                }
                cr.Sub = 0;
                TownKit.Glow(cp, p + Vector3.up * 1.5f, 6f, jade ? new Color(.3f, .95f, .75f, .3f) : new Color(1f, .7f, .3f, .32f));
            }
            TownKit.GlowBatchEnd();
            cr.Build("crystals", cp, GoldMat, TownKit.Warm);

            // 洞壁脚下巨石(共享网格材质)
            for (int i = 0; i < 28; i++)
            {
                float th = i * Mathf.PI * 2 / 28 + .05f, r = Rw + 1 + (i % 3) * 3; float x = Mathf.Cos(th) * r, z = Mathf.Sin(th) * r;
                var g = new GameObject("cave rock"); g.transform.SetParent(cp, false); g.transform.localPosition = P(x, H(x * Rw / r, z * Rw / r) + WallRise(x, z) - 1.5f, z);
                g.transform.localRotation = Quaternion.Euler(0, i * 53, 0);
                g.AddComponent<MeshFilter>().sharedMesh = Art.RockMesh(900 + i, 4 + (i % 4) * 1.5f, 3.5f + (i % 3)); var rr = g.AddComponent<MeshRenderer>(); rr.sharedMaterial = RockMat; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // ------------------------------------------------------------ 地面装饰
        static bool InWalls(float x, float z) => Mathf.Abs(x) < PalacePlan.WallHW - 1 && z > PalacePlan.WallN + 1 && z < PalacePlan.WallS - 1;
        static bool InPool(float x, float z, float grow = 1f) { float ex = x / (PalacePlan.PoolRX * grow), ez = (z - PalacePlan.PoolZ) / (PalacePlan.PoolRZ * grow); return ex * ex + ez * ez < 1; }
        static bool UnderBuilding(List<Structure> plan, float x, float z, float pad)
        {
            foreach (var s in plan)
            {
                if (s.Kind == StructureKind.Wall) continue;
                float c = Mathf.Cos(s.Yaw), sn = Mathf.Sin(s.Yaw), dx = x - s.X, dz = z - s.Z; float lx = dx * c - dz * sn, lz = dx * sn + dz * c;
                if (Mathf.Abs(lx) < s.W * .5f + pad && Mathf.Abs(lz) < s.D * .5f + pad) return true;
            }
            return false;
        }
        static bool Free(List<Structure> plan, float x, float z, float pad) => PalacePlan.Walkable(x, z) && !InPool(x, z, 1.08f) && !UnderBuilding(plan, x, z, pad) && x * x + z * z < (Rw - 3) * (Rw - 3);

        /// <summary>浮空金灯: 金框六角灯笼, 灯纸发光 + 光晕。</summary>
        static void GoldLamp(KitMesh k, KitMesh gold, Transform gp, Vector3 p, float s)
        {
            gold.Prism(p + new Vector3(0, -.62f * s, 0), .16f * s, .42f * s, .16f * s, 6, GoldC);
            k.Sub = 1; k.Prism(p + new Vector3(0, -.46f * s, 0), .4f * s, .4f * s, .9f * s, 6, Cl(1f, .82f, .5f)); k.Sub = 0;
            gold.Prism(p + new Vector3(0, .44f * s, 0), .46f * s, .12f * s, .3f * s, 6, GoldC);
            gold.Ellipsoid(p + new Vector3(0, .86f * s, 0), new Vector3(.1f, .14f, .1f) * s, GoldC, 6, 3);
            gold.Prism(p + new Vector3(0, -.95f * s, 0), .03f * s, .03f * s, .33f * s, 4, Vermil);   // 流苏
            TownKit.Glow(gp, p, 3.2f * s, new Color(1f, .7f, .32f, .5f));
        }

        /// <summary>金身镇兽(蹲坐的狻猊): 汉白玉须弥座 + 金箔兽身。yaw 为 Unity 角度, 兽首在局部 -z。</summary>
        static void GoldGuardian(KitMesh body, KitMesh gold, Vector3 p, float yaw, float s)
        {
            var r = Quaternion.Euler(0, yaw, 0);
            body.Push(p, r); body.Box(new Vector3(0, .35f, 0) * s, new Vector3(2.2f, .7f, 2.8f) * s, Marble); body.Box(new Vector3(0, .85f, 0) * s, new Vector3(1.9f, .3f, 2.5f) * s, MarbleD); body.Box(new Vector3(0, 1.1f, 0) * s, new Vector3(2.1f, .2f, 2.7f) * s, Marble); body.Pop();
            gold.Push(p + new Vector3(0, 1.2f * s, 0), r);
            gold.Ellipsoid(new Vector3(0, .9f, .35f) * s, new Vector3(.62f, .7f, .8f) * s, GoldD, 8, 5);                 // 后臀
            gold.Ellipsoid(new Vector3(0, 1.55f, -.35f) * s, new Vector3(.56f, .72f, .55f) * s, GoldC, 8, 5);            // 胸
            gold.Ellipsoid(new Vector3(0, 2.25f, -.55f) * s, new Vector3(.62f, .55f, .5f) * s, GoldD, 8, 5);             // 鬃
            gold.Ellipsoid(new Vector3(0, 2.35f, -.85f) * s, new Vector3(.42f, .4f, .42f) * s, GoldC, 8, 5);             // 头
            gold.Ellipsoid(new Vector3(0, 2.2f, -1.2f) * s, new Vector3(.22f, .18f, .2f) * s, GoldC, 6, 3);              // 吻
            for (int sd = -1; sd <= 1; sd += 2)
            {
                gold.Box(new Vector3(sd * .3f, .55f, -.55f) * s, new Vector3(.24f, 1.1f, .26f) * s, GoldC);              // 前腿
                gold.Ellipsoid(new Vector3(sd * .3f, .08f, -.68f) * s, new Vector3(.18f, .1f, .22f) * s, GoldD, 6, 3);
                gold.Ellipsoid(new Vector3(sd * .48f, .55f, .55f) * s, new Vector3(.25f, .5f, .45f) * s, GoldC, 6, 3);   // 后腿
                gold.Ellipsoid(new Vector3(sd * .3f, 2.72f, -.72f) * s, new Vector3(.1f, .14f, .08f) * s, GoldD, 6, 3);  // 耳
            }
            gold.Ellipsoid(new Vector3(0, 1.3f, 1.05f) * s, new Vector3(.25f, .55f, .2f) * s, GoldD, 6, 3);              // 尾
            gold.Pop();
        }

        /// <summary>汉白玉栏杆一段(a→b): 望柱 + 寻杖 + 栏板; 柱头鎏金。</summary>
        static void Balustrade(KitMesh k, KitMesh gold, Vector3 a, Vector3 b)
        {
            k.Box(a + new Vector3(0, .55f, 0), new Vector3(.28f, 1.1f, .28f), Marble);
            gold.Ellipsoid(a + new Vector3(0, 1.2f, 0), new Vector3(.17f, .17f, .17f), GoldC, 6, 3);
            k.Beam(a + new Vector3(0, .9f, 0), b + new Vector3(0, .9f, 0), .14f, .12f, Marble);
            k.Beam(a + new Vector3(0, .3f, 0), b + new Vector3(0, .3f, 0), .1f, .5f, MarbleD);
        }

        static void BuildGrounds(Transform t, List<Structure> plan)
        {
            var gp = Prim.Empty("grounds", t).transform; var rnd = new System.Random(88);
            var k = new KitMesh(); var gold = new KitMesh();
            TownKit.GlowBatchBegin(gp);
            // 中轴御道(宫门外出生点 → 正殿): 汉白玉长条石 + 金边 + 中间丹陛金带; 压到建筑/桥/池处跳过
            float zA = PalacePlan.PlayerSpawn.Z + 4, zB = PalacePlan.HallZ + PalacePlan.HallD * .5f; const float hw = 3.2f, seg = 2.4f;
            for (float z = zA; z > zB; z -= seg)
            {
                float cz = z - seg * .5f; if (!Free(plan, 0, cz, .3f)) continue;
                float y = H(0, cz) + .04f, kk = .92f + (float)rnd.NextDouble() * .1f; float z0 = z - .04f, z1 = z - seg + .04f;
                k.Quad(P(-hw, y, z0), P(hw, y, z0), P(hw, y, z1), P(-hw, y, z1), Marble * kk, Vector3.up);
                gold.Quad(P(-.7f, y + .01f, z0), P(.7f, y + .01f, z0), P(.7f, y + .01f, z1), P(-.7f, y + .01f, z1), GoldD, Vector3.up);
                for (int sd = -1; sd <= 1; sd += 2) gold.Box(P(sd * (hw + .2f), y + .03f, cz), new Vector3(.4f, .14f, seg - .3f), GoldC);
            }
            // 宫门外: 一对金身镇兽(面朝御道) + 两列浮空金灯引路
            for (int sd = -1; sd <= 1; sd += 2)
            {
                float gx = sd * 11f, gz = PalacePlan.WallS + 9f; GoldGuardian(k, gold, P(gx, H(gx, gz), gz), sd < 0 ? -90 : 90, 1.3f);
                TownKit.Glow(gp, P(gx, H(gx, gz) + 3.4f, gz), 5f, new Color(1f, .72f, .3f, .22f));
                for (float z = PalacePlan.WallS + 6; z < PalacePlan.PlayerSpawn.Z + 14; z += 7) { float lx = sd * 6.5f; GoldLamp(k, gold, gp, P(lx, H(lx, z) + 4.6f + Mathf.Sin(z) * .4f, z), 1.1f); }
            }
            // 长庭: 两列浮空金灯(在 Core 的落地金灯 ±9 外侧更高处)
            for (int sd = -1; sd <= 1; sd += 2)
                for (float z = 62; z > 4; z -= 9.5f) { float lx = sd * 12.5f; if (Free(plan, lx, z, 1f)) GoldLamp(k, gold, gp, P(lx, 6.2f + Mathf.Sin(z * .6f) * .6f, z), 1.25f); }
            // 灵池: 碧玉发光水面 + 汉白玉池沿/栏杆(桥口留空) + 金莲 + 池上雾光
            SpiritPool(k, gold, gp, plan, rnd);
            // 正殿前月台(汉白玉) + 两侧栏杆
            float hz = PalacePlan.HallZ + PalacePlan.HallD * .5f;
            k.Box(P(0, .06f, hz + 3.2f), new Vector3(PalacePlan.HallW - 4, .12f, 6.4f), Marble);
            for (int sd = -1; sd <= 1; sd += 2)
                for (float x = 4.5f; x + 1.9f < PalacePlan.HallW * .5f - 2; x += 1.9f) Balustrade(k, gold, P(sd * x, .12f, hz + 6.2f), P(sd * (x + 1.9f), .12f, hz + 6.2f));
            // 宫墙内铺地之外: 散布高处浮空金灯 + 溶洞地面石笋
            for (int i = 0, made = 0; i < 600 && made < 30; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2, r = 10 + (float)rnd.NextDouble() * (Rw - 16); float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                if (Mathf.Abs(x) < 16 && z > -30 && z < 100) continue;                                         // 中轴上方留给长庭灯
                float y = H(x, z) + (UnderBuilding(plan, x, z, 2f) ? 26 + (float)rnd.NextDouble() * 8 : 10 + (float)rnd.NextDouble() * 16);
                GoldLamp(k, gold, gp, P(x, y, z), 1.1f + (float)rnd.NextDouble() * .6f); made++;
            }
            for (int i = 0, made = 0; i < 400 && made < 40; i++)
            {
                float x = ((float)rnd.NextDouble() * 2 - 1) * Rw, z = ((float)rnd.NextDouble() * 2 - 1) * Rw;
                if (InWalls(x, z) || Mathf.Abs(x) < PalacePlan.WallHW + 4 && z > PalacePlan.WallN - 4 && z < PalacePlan.WallS + 4 || Mathf.Abs(x) < 12 && z > PalacePlan.WallS) continue;
                if (x * x + z * z > (Rw - 2) * (Rw - 2)) continue;
                float len = 1.5f + (float)rnd.NextDouble() * 5; Color c = Color.Lerp(RockC, RockGold, (float)rnd.NextDouble() * .35f);
                k.Prism(P(x, H(x, z) - .3f, z), .6f + (float)rnd.NextDouble() * 1.2f, .08f, len, 6, c, (float)rnd.NextDouble() * 3); made++;
                if (rnd.NextDouble() < .25) { k.Sub = 1; k.Prism(P(x + 1.2f, H(x, z) - .1f, z), .3f, .02f, 1.4f, 5, Cl(1f, .82f, .42f)); k.Sub = 0; TownKit.Glow(gp, P(x + 1.2f, H(x, z) + .9f, z), 3f, new Color(1f, .7f, .3f, .3f)); }
            }
            TownKit.GlowBatchEnd();
            k.Build("palace grounds", gp, TownKit.Body, TownKit.Warm);
            gold.Build("gold leaf", gp, GoldMat, TownKit.Warm);
        }

        static bool BridgeGap(float x) => Mathf.Abs(x) < 3.6f || Mathf.Abs(Mathf.Abs(x) - 12) < 2.4f;

        /// <summary>灵池(PalacePlan 的椭圆浅凹): 水面一张椭圆网格(碧玉自发光), 池沿白玉 + 栏杆(三座桥头留口), 金莲与雾光。</summary>
        static void SpiritPool(KitMesh k, KitMesh gold, Transform gp, List<Structure> plan, System.Random rnd)
        {
            float rx = PalacePlan.PoolRX, rz = PalacePlan.PoolRZ, pz = PalacePlan.PoolZ, wy = -.28f; const int n = 48;
            var water = new KitMesh();
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n;
                water.Tri(P(0, wy, pz), P(Mathf.Cos(a0) * rx * 1.02f, wy, pz + Mathf.Sin(a0) * rz * 1.02f), P(Mathf.Cos(a1) * rx * 1.02f, wy, pz + Mathf.Sin(a1) * rz * 1.02f), Color.white, Vector3.up);
            }
            water.Build("spirit water", gp, SpiritMat, TownKit.Warm);
            // 池沿 + 栏杆: 沿椭圆走 n 段
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n;
                float x0 = Mathf.Cos(a0) * (rx + .5f), z0 = pz + Mathf.Sin(a0) * (rz + .5f), x1 = Mathf.Cos(a1) * (rx + .5f), z1 = pz + Mathf.Sin(a1) * (rz + .5f);
                k.Beam(P(x0, .08f, z0), P(x1, .08f, z1), .9f, .16f, Marble);
                if (BridgeGap(x0) || BridgeGap(x1)) continue;
                Balustrade(k, gold, P(x0, .12f, z0), P(x1, .12f, z1));
            }
            // 荷叶 + 金莲
            for (int i = 0, made = 0; i < 200 && made < 26; i++)
            {
                float x = ((float)rnd.NextDouble() * 2 - 1) * rx, z = pz + ((float)rnd.NextDouble() * 2 - 1) * rz;
                if (!InPool(x, z, .9f) || BridgeGap(x)) continue; made++;
                k.Prism(P(x, wy + .02f, z), .5f + (float)rnd.NextDouble() * .3f, .5f, .03f, 8, Cl(.18f, .42f, .26f));
                if (made % 3 == 0) { gold.Prism(P(x + .1f, wy + .05f, z), .08f, .32f, .3f, 8, GoldC); TownKit.Glow(gp, P(x + .1f, wy + .45f, z), 1.5f, new Color(1f, .8f, .4f, .45f)); }
            }
            for (int i = -2; i <= 2; i++) TownKit.Glow(gp, P(i * rx * .38f, .5f, pz), 9f, new Color(.25f, .9f, .75f, .2f));
        }

        // ------------------------------------------------------------ 主殿夺宝祭台 + 古修遗宝
        /// <summary>祭台(PalacePlan 的 "古修祭台" 3×2×1.2 不可破坏盒子, 这里自己画, 不走 TownKit) + 悬浮的古修遗宝。</summary>
        static void BuildAltar(Transform t, Structure altar)
        {
            var tp = PalacePlan.TreasurePos; float by = H(tp.X, tp.Z);
            float aw = altar != null ? altar.W : 3f, ad = altar != null ? altar.D : 2f, ah = altar != null ? altar.H : 1.2f;
            var root = Prim.Empty("treasure altar", t).transform; root.localPosition = P(tp.X, by, tp.Z);
            var k = new KitMesh(); var gold = new KitMesh(); TownKit.GlowBatchBegin(root);
            // 八角汉白玉地台(很薄, 不影响走动) + 金边
            k.Prism(Vector3.zero, 3.6f, 3.5f, .1f, 8, Marble, Mathf.PI / 8); gold.Prism(new Vector3(0, .1f, 0), 3.45f, 3.45f, .03f, 8, GoldC, Mathf.PI / 8, 1, 1, false);
            // 祭台: 须弥座式(下枭 / 束腰 / 上枭), 外形贴合碰撞盒
            k.Box(new Vector3(0, ah * .16f, 0), new Vector3(aw, ah * .32f, ad), Marble);
            k.Box(new Vector3(0, ah * .5f, 0), new Vector3(aw - .3f, ah * .36f, ad - .3f), Vermil);
            gold.Box(new Vector3(0, ah * .5f, -(ad - .3f) * .5f - .01f), new Vector3(aw - .7f, ah * .2f, .02f), GoldC);
            gold.Box(new Vector3(0, ah * .5f, (ad - .3f) * .5f + .01f), new Vector3(aw - .7f, ah * .2f, .02f), GoldC);
            k.Box(new Vector3(0, ah * .84f, 0), new Vector3(aw + .1f, ah * .32f, ad + .1f), Marble);
            gold.Box(new Vector3(0, ah + .015f, 0), new Vector3(aw - .1f, .03f, ad - .1f), GoldD);
            // 金莲台(托住遗宝)
            gold.Prism(new Vector3(0, ah, 0), .45f, .3f, .35f, 8, GoldD); gold.Prism(new Vector3(0, ah + .35f, 0), .3f, .75f, .3f, 12, GoldC);
            for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4; gold.Ellipsoid(new Vector3(Mathf.Cos(a) * .66f, ah + .62f, Mathf.Sin(a) * .66f), new Vector3(.2f, .18f, .2f), GoldC, 6, 3); }
            TownKit.GlowBatchEnd();
            k.Build("altar stone", root, TownKit.Body, TownKit.Warm);
            gold.Build("altar gold", root, GoldMat, TownKit.Warm);

            float ty = ah + 1.75f;
            // 古修遗宝: 悬浮旋转的金色灵晶(双锥) + 外环, 光柱 + 闪烁光晕 + 一盏暖色点光
            var tr = Prim.Empty("古修遗宝", root).transform; tr.localPosition = new Vector3(0, ty, 0); Treasure = tr.gameObject;
            var gem = new KitMesh();
            gem.Sub = 1; gem.Prism(new Vector3(0, -.75f, 0), .02f, .5f, .75f, 8, Cl(1f, .85f, .45f)); gem.Prism(Vector3.zero, .5f, .02f, .9f, 8, Cl(1f, .9f, .6f)); gem.Sub = 0;
            gem.Build("gem", tr, GoldMat, TownKit.Warm);
            var ringT = Prim.Empty("ring", tr).transform; var ring = new KitMesh();
            for (int i = 0; i < 24; i++) { float a0 = i * Mathf.PI * 2 / 24, a1 = (i + 1) * Mathf.PI * 2 / 24; ring.Beam(new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * 1.15f, new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * 1.15f, .07f, .07f, GoldC); }
            for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2; ring.Ellipsoid(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.15f, Vector3.one * .12f, Cl(.5f, 1f, .85f), 6, 3); }
            ring.Build("ring mesh", ringT, GoldMat, TownKit.Warm); ringT.localRotation = Quaternion.Euler(18, 0, 10);
            var drift = tr.gameObject.AddComponent<PalaceDrift>(); drift.Spin = 40; drift.Bob = .18f;
            ringT.gameObject.AddComponent<PalaceDrift>().Spin = -70;
            TownKit.Glow(tr, Vector3.zero, 4.2f, new Color(1f, .78f, .36f, .7f), true);
            TownKit.Glow(tr, Vector3.zero, 1.6f, new Color(1f, .95f, .8f, .9f), true);
            var beam = TownKit.Glow(tr, new Vector3(0, 5f, 0), 1f, new Color(1f, .75f, .35f, .3f)); if (beam != null) beam.transform.localScale = new Vector3(2f, 12f, 2f);
            var lg = new GameObject("treasure light"); lg.transform.SetParent(tr, false);
            var L = lg.AddComponent<Light>(); L.type = LightType.Point; L.color = new Color(1f, .74f, .4f); L.range = 22; L.intensity = 2.6f; L.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------ 金色光尘(合并成一个网格, 整体缓慢旋转)
        static void BuildMotes(Transform t)
        {
            var mt = Prim.Empty("gold motes", t).transform; var rnd = new System.Random(1717);
            TownKit.GlowBatchBegin(mt);
            for (int i = 0; i < 240; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2, r = Mathf.Sqrt((float)rnd.NextDouble()) * (Rw - 6); float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                float y = H(x, z) + 1 + (float)rnd.NextDouble() * 22; bool jade = rnd.NextDouble() < .2;
                TownKit.Glow(mt, P(x, y, z), .25f + (float)rnd.NextDouble() * .45f, jade ? new Color(.4f, 1f, .8f, .6f) : new Color(1f, .8f, .4f, .65f));
            }
            TownKit.GlowBatchEnd();
            mt.gameObject.AddComponent<PalaceDrift>().Spin = .6f;
        }
    }

    /// <summary>绕自身 Y 轴慢转 + 上下浮动(遗宝、光尘)。</summary>
    public class PalaceDrift : MonoBehaviour
    {
        public float Spin = 20f, Bob = 0f, BobHz = .5f;
        Vector3 _p; Quaternion _r;
        void Start() { _p = transform.localPosition; _r = transform.localRotation; }
        void Update()
        {
            float t = Time.time;
            transform.localRotation = _r * Quaternion.Euler(0, t * Spin, 0);
            if (Bob > 0) transform.localPosition = _p + new Vector3(0, Mathf.Sin(t * BobHz * Mathf.PI * 2) * Bob, 0);
        }
    }
}
