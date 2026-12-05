using System;
using System.Collections.Generic;
using UnityEngine;
using K = Qingyun.Game.BuildKit;
using N = Qingyun.Game.NatureKit;
using D = Qingyun.Game.NatureDress;

namespace Qingyun.Game
{
    /// <summary>
    /// 各关地面 / 山换装(Docs/BUILD_KIT.md「各关地面 / 山换装清单」), 每关一个函数。只换外观: 高度 / 路线 / 石头位置都取 Core 里那一关的数据(与碰撞同源), 碰撞 / 站位 / 玩法一个不动。
    /// 返回 false = 着色器或显卡不支持(间接实例化要 StructuredBuffer), 调用方回到旧画法。
    /// </summary>
    public static class LevelDress
    {
        static bool Ok() { return Shader.Find("Qingyun/Surf") != null && Shader.Find("Qingyun/NatFx") != null && SystemInfo.supportsComputeShaders; }

        // ================= 邪道第一章 山道截杀 mountain_path =================
        /// <summary>
        /// 月夜山道: 地形 = 溪谷地表(种类 23, 2 米一格, 高度取 MountainPath.Height); 北支上山口的陡路铺石板, 南路 / 东路是土路(路线即 MountainPath.Routes);
        /// 路边山石(MountainPath.Rocks, 碰撞同源) = 河石(种类 24), 坡上再撒些崖石(种类 22, 坡上按最低处沉下去); 松(位置同旧版, 新做法: 枝 + 实例化针簇); 草成丛成片。
        /// </summary>
        public static bool MountainPath(Transform t)
        {
            if (!Ok()) return false;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var fx = D.Begin(t, 1101, "mpath", new Vector4(-.4f, .8f, 1.3f, 3.5f));
            Func<float, float, float> hT = Core.MountainPath.Height;
            foreach (var route in Core.MountainPath.Routes)
            {
                var xz = new List<float>(); foreach (var n in route) { xz.Add(n.X); xz.Add(n.Z); }
                bool north = route == Core.MountainPath.North; N.AddRoad(north ? 0 : 1, north ? 2.5f : 2.3f, .95f, xz.ToArray());      // 北支上坡铺石板, 南 / 东是土路
            }
            N.ApplyRoads();
            D.Terrain(fx, t, "terrain", 15, -55, 630, 510, 2f, hT, D.Ground(fx, "ground", 0x5e5a52, 1.3f));
            var rnd = new System.Random(7);
            D.Props(fx, t, 1102, kit =>
            {
                foreach (var c in Core.MountainPath.Rocks(11)) kit.RockOnSlope(hT, c.X, c.Z, c.R * 1.2f, .8f, "boulder", .15f);      // 路边山石: 位置 / 大小同碰撞柱
                int n = 0; for (int i = 0; i < 3000 && n < 70; i++)
                {      // 坡上的崖石(离路 20 米外, 不挡路)
                    float x = (K.Rnd() * 2 - 1) * 290, z = (K.Rnd() * 2 - 1) * 290, d = Core.MountainPath.Nearest(x, z, out _, out _, out _); if (d < 20 || d > 150) continue;
                    float h = hT(x, z); if (h < Core.MountainPath.WaterY + 2) continue; float s = 2f + K.Rnd() * K.Rnd() * 7f; kit.RockOnSlope(hT, x, z, s, .8f, "crag"); n++;
                }
                int pines = 0;
                for (int i = 0; i < 2400 && pines < 320; i++)
                {      // 松林: 坡上成片, 路边稀疏, 路面不长树(取法同旧版)
                    float x = (float)(rnd.NextDouble() * 2 - 1) * 300, z = (float)(rnd.NextDouble() * 2 - 1) * 300;
                    float d = Core.MountainPath.Nearest(x, z, out _, out _, out _); if (d < 7 || d > 120) continue;
                    float h = hT(x, z); if (h < Core.MountainPath.WaterY + 1) continue;
                    if (d > 30 && rnd.NextDouble() < .35) continue;
                    float H = 5f * (.9f + (float)rnd.NextDouble() * .9f) * 1.25f; kit.Pine(x, h - .25f, z, H); pines++;
                }
            }, canopyShadow: false);
            D.Grass(fx, 160000, -290, -300, 300, 190, hT, (x, z) => hT(x, z) > Core.MountainPath.WaterY + 1.2f && x * x + z * z < 320 * 320, .8f, .05f, .42f,
                null, new Vector3(.045f, .08f, .035f), new Vector3(.17f, .26f, .1f));
            Debug.Log("[LevelDress] mountain_path ms=" + sw.ElapsedMilliseconds);
            return true;
        }
        // ================= 正道 废城外野地 mortal_town =================
        /// <summary>
        /// 废城城外: 墙外地形 = 溪谷地表(种类 23); 可走半径(190)内保持 y = 0(与碰撞平地一致), 再往外缓缓升成山脚接外围山; 城外四条大路 = 土路(位置同 TownPlan.Streets);
        /// 外围山(碰撞同源 MortalColliders, 形状不动)换崖壁材质(crag 输出, 种类 22); 山脚撒崖石、松(都在可走半径外, 不会被当成能站的东西); 草成丛成片, 避开田、河、城外建筑(free)。
        /// </summary>
        public static bool MortalTown(Transform t, Func<float, float, bool> free, out Material crag)
        {
            crag = null; if (!Ok()) return false;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var fx = D.Begin(t, 1201, "town", new Vector4(.6f, -.8f, 1.1f, 3f));
            Func<float, float, float> hT = (x, z) =>
            {
                float r = Mathf.Sqrt(x * x + z * z), s = Mathf.Clamp01((r - 196f) / 74f); if (s <= 0) return 0;
                s = s * s * (3 - 2 * s); return s * s * 30f + s * 9f * ((float)K.Fbm2(x * .02 + 3, z * .02 + 5) - .5f) * 2f;
            };
            float[][] roads = { new float[] { 0, 128, 0, 190, -6, 222, -2, 262 }, new float[] { 0, -128, 0, -190, 7, -224, 3, -262 },
                new float[] { 128, 0, 190, 0, 222, 6, 262, 2 }, new float[] { -128, 0, -190, 0, -222, -7, -262, -3 } };
            for (int i = 0; i < 4; i++) N.AddRoad(1, i == 0 ? 5f : 4f, .95f, roads[i]);
            N.ApplyRoads();
            D.Terrain(fx, t, "terrain", 0, 0, 560, 560, 2f, hT, D.Ground(fx, "ground", 0x57524a, 1.3f), (x, z) => Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) > 126);
            crag = D.Mat(fx, "peak", 22, 0x4c4842, 2.4f);
            D.Props(fx, t, 1202, kit =>
            {
                int n = 0; for (int i = 0; i < 4000 && n < 80; i++)
                {      // 山脚崖石: 可走半径外
                    float a = K.Rnd() * 6.2832f, r = 198 + K.Rnd() * 60, x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r; if (N.RoadDist(x, z) < 6) continue;
                    float s = 1.5f + K.Rnd() * K.Rnd() * 6f; kit.RockOnSlope(hT, x, z, s, .75f, "crag"); n++;
                }
                int p = 0; for (int i = 0; i < 4000 && p < 220; i++)
                {      // 山脚松林(一片片): 可走半径外
                    float a = K.Rnd() * 6.2832f, r = 199 + K.Rnd() * 55, x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r; if (N.RoadDist(x, z) < 5) continue;
                    if (K.Fbm2(x * .03 + 11, z * .03) < .47f) continue;
                    float H = 6f * (.8f + K.Rnd() * .9f); kit.Pine(x, hT(x, z) - .25f, z, H); p++;
                }
            }, canopyShadow: false);
            D.Grass(fx, 170000, -262, -262, 262, 262, hT, (x, z) =>
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < 134.5f || x * x + z * z > 250 * 250) return false;
                if (Mathf.Abs(x - Core.TownPlan.RiverX) < Core.TownPlan.RiverW * .5f + 1.5f && Mathf.Abs(z) < 167) return false;
                foreach (var f in Core.TownPlan.Fields) if (Mathf.Abs(x - f.X) < f.W * .5f + .6f && Mathf.Abs(z - f.Z) < f.D * .5f + .6f) return false;
                return free(x, z);
            }, .8f, .05f, .42f, null, new Vector3(.05f, .07f, .04f), new Vector3(.16f, .2f, .11f));
            Debug.Log("[LevelDress] mortal_town ms=" + sw.ElapsedMilliseconds);
            return true;
        }
        /// <summary>EnvPolish.Apply(mortal_town) 在 Atmo 之后调: 那里已设雾 / 环境光 / 月向, 这里只补新地表 / 草 / 树冠要的主光色与天色(血月偏暖)。</summary>
        public static void MortalTownLight()
        {
            Shader.SetGlobalVector("_QYSunCol", new Vector4(.4f, .25f, .22f, 0)); Shader.SetGlobalVector("_QYSkyTop", new Vector4(.012f, .012f, .03f, 0)); Shader.SetGlobalVector("_QYSkyHor", new Vector4(.2f, .075f, .075f, 0));
        }

        // ================= 邪道 灵光寺 lingguang_temple =================
        /// <summary>
        /// 山顶古寺: 地形 = 溪谷地表(种类 23, 高度 TemplePlan.Height, 与碰撞同源; 台地平处土草, 悬崖自动转崖壁); 寺墙内的铺地 / 石阶 / 月台照旧(旧网格压在地形上面)。
        /// 松林换新做法(位置取法同旧版 BuildTempleForest), 崖边山石换崖石(种类 22, 按坡沉), 远山换崖壁材质(crag 输出); 草避开寺墙内、石阶、殿宇(free)。
        /// </summary>
        public static bool Temple(Transform t, Func<float, float, bool> free, out Material crag)
        {
            crag = null; if (!Ok()) return false;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var fx = D.Begin(t, 1301, "temple", new Vector4(.7f, -.7f, 1.4f, 4f));
            Func<float, float, float> hT = (x, z) => Core.TemplePlan.Height(x, z) - .02f;
            D.Terrain(fx, t, "terrain", 0, -15, 480, 510, 2f, hT, D.Ground(fx, "ground", 0x5a5850, 1.3f));
            crag = D.Mat(fx, "peak", 22, 0x5d6066, 2.4f);
            var rnd = new System.Random(77);
            D.Props(fx, t, 1302, kit =>
            {
                for (int i = 0; i < 26; i++)
                {      // 崖边山石(位置同旧版)
                    float a = i * Mathf.PI * 2 / 26; float x = Mathf.Clamp(Mathf.Cos(a) * 80, -64, 64), z = Mathf.Clamp(Mathf.Sin(a) * 90, -84, 76); if (Mathf.Abs(x) < 12 && z > 60) continue;
                    kit.RockOnSlope(hT, x, z, 3 + (i % 4) * .7f, .8f, "crag");
                }
                int made = 0;
                for (int i = 0; i < 6000 && made < 460; i++)
                {      // 台地四周山坡上的松林(取法同旧版)
                    float x = (float)(rnd.NextDouble() * 2 - 1) * 230, z = -260 + (float)rnd.NextDouble() * 490;
                    if (Mathf.Abs(x) < Core.TemplePlan.PlateauHW + 3 && z > Core.TemplePlan.PlateauN - 3 && z < Core.TemplePlan.PlateauS + 3) continue;
                    if (Mathf.Abs(x) < 10 && z > 66 && z < 132) continue;
                    float h = hT(x, z); if (h < -48) continue;
                    float gx = hT(x + 2, z) - hT(x - 2, z), gz = hT(x, z + 2) - hT(x, z - 2); if (Mathf.Sqrt(gx * gx + gz * gz) / 4 > 1.6f && rnd.NextDouble() < .7) continue;
                    kit.Pine(x, h - .3f, z, 6 + (float)rnd.NextDouble() * 6); made++;
                }
            }, canopyShadow: false);
            D.Grass(fx, 170000, -235, -265, 235, 235, hT, (x, z) =>
            {
                if (Mathf.Abs(x) < 58.5f && z > -71.5f && z < 61.5f) return false;      // 寺墙内
                if (Mathf.Abs(x) < 7.5f && z > 62 && z < 130) return false;      // 石阶
                return hT(x, z) > -48 && free(x, z);
            }, .78f, .05f, .42f, null, new Vector3(.04f, .07f, .05f), new Vector3(.15f, .22f, .14f));
            Debug.Log("[LevelDress] lingguang_temple ms=" + sw.ElapsedMilliseconds);
            return true;
        }
        /// <summary>EnvPolish.Apply(lingguang_temple): 冷月光(方向同旧版主光 Euler(34, 200, 0)) + 夜色, 给新地表 / 草 / 树冠用。</summary>
        public static void TempleLight()
        {
            var to = -(Quaternion.Euler(34, 200, 0) * Vector3.forward);
            D.Light(to, new Color(.36f, .43f, .6f), new Color(.16f, .2f, .27f), new Color(.05f, .06f, .07f), new Color(.08f, .15f, .22f), .0045f, new Color(.012f, .03f, .085f), new Color(.23f, .37f, .45f));
        }

        // ================= 正道第四章 断云谷 beast_valley =================
        /// <summary>
        /// 黎明的山谷: 地形 = 溪谷地表(种类 23, BeastValley.Height, 谷底土草、山壁自动转崖壁); 谷心 → 兽穴的兽道 = 土路; 谷底巨岩(碰撞同源 BeastValley.Rocks, 大小 / 高度对齐碰撞柱) = 河石;
        /// 山坡崖石(种类 22, 按坡沉); 树(位置同 BeastValley.Trees, 新做法的松); 远山换崖壁材质(crag 输出); 草成丛成片, 谷心踩秃的一圈、兽穴口不长。
        /// </summary>
        public static bool Valley(Transform t, out Material crag)
        {
            crag = null; if (!Ok()) return false;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var fx = D.Begin(t, 1401, "valley", new Vector4(.15f, 1f, 1.6f, 4.5f));
            Func<float, float, float> hT = Core.BeastValley.Height;
            var trail = new List<float>(); for (float z = 12; z >= -184; z -= 14) { trail.Add(-4 * Mathf.Sin(z * .03f)); trail.Add(z); }
            N.AddRoad(1, 6f, .95f, trail.ToArray()); N.ApplyRoads();
            D.Terrain(fx, t, "terrain", 0, -12, 580, 496, 2f, hT, D.Ground(fx, "ground", 0x5f5a4e, 1.3f));
            crag = D.Mat(fx, "peak", 22, 0x8a8a8c, 2.4f);
            D.Props(fx, t, 1402, kit =>
            {
                foreach (var c in Core.BeastValley.Rocks()) { float h = hT(c.X, c.Z); kit.Rock(c.X, h + c.R * .45f, c.Z, c.R * 1.15f, 1.15f, "boulder"); }      // 碰撞柱: 底 h-1, 顶 h+1.7R
                var rnd = new System.Random(31);
                for (int i = 0; i < 46; i++)
                {      // 山坡崖石(取法同旧版)
                    float z = -200 + (float)rnd.NextDouble() * 360, side = rnd.NextDouble() < .5 ? -1 : 1, x = side * (Core.BeastValley.HalfWidth(z) + 6 + (float)rnd.NextDouble() * 60);
                    kit.RockOnSlope(hT, x, z, 2.5f + (float)rnd.NextDouble() * 6f, .85f, "crag");
                }
                foreach (var tr in Core.BeastValley.Trees()) kit.Pine(tr.X, hT(tr.X, tr.Z) - .3f, tr.Z, 8.5f * tr.S);
            });
            float lz = Core.BeastValley.Lair.Z;
            D.Grass(fx, 220000, -280, -250, 280, 230, hT, (x, z) =>
            {
                float rc = x * x + z * z; if (rc < 24 * 24) return false;      // 谷心踩秃
                if (Mathf.Abs(x) < 30 && z < lz + 45) return false;      // 兽穴口
                return hT(x, z) < 60;
            }, .8f, .05f, .4f);
            Debug.Log("[LevelDress] beast_valley ms=" + sw.ElapsedMilliseconds);
            return true;
        }
        /// <summary>EnvPolish.Apply(beast_valley): 黎明(主光方向同旧版 Euler(30, 118, 0)): 暖白日光 + 冷青天光 + 谷中薄雾。</summary>
        public static void ValleyLight()
        {
            var to = -(Quaternion.Euler(30, 118, 0) * Vector3.forward);
            D.Light(to, new Color(1.3f, 1.05f, .8f), new Color(.32f, .37f, .48f), new Color(.17f, .17f, .16f), new Color(.34f, .42f, .54f), .0022f, new Color(.1f, .16f, .3f), new Color(.86f, .66f, .5f), .03f, .85f);
        }

        // ================= 古修洞府外 gu_palace =================
        /// <summary>
        /// 地底溶洞: 宫墙外的洞底与洞壁下段 = 溪谷地表(种类 23, 暖褐; 洞壁陡处自动转崖壁), 高度取 PalaceScene 旧地形(与 PalacePlan.Height 同源)。
        /// 格子与旧网格(起点 -E, 每格 cell)完全对齐, keep = 旧网格不画的部分, 两边互补不重叠。洞里不长草。
        /// </summary>
        public static bool Palace(Transform t, Func<float, float, float> hT, Func<float, float, bool> keep, float E, float cell)
        {
            if (!Ok()) return false;
            var fx = D.Begin(t, 1501, "palace");
            float w = cell * Mathf.Ceil(2 * E / cell);
            D.Terrain(fx, t, "terrain", -E + w * .5f, -E + w * .5f, w, w, cell, hT, D.Ground(fx, "ground", 0x5c4a3a, 1.5f), keep);
            return true;
        }
        /// <summary>EnvPolish.Apply(gu_palace): 穹顶裂隙透下的暖金顶光(方向同旧版主光 Euler(64, 150, 0)) + 暖褐环境 + 暗金雾。</summary>
        public static void PalaceLight()
        {
            var to = -(Quaternion.Euler(64, 150, 0) * Vector3.forward);
            D.Light(to, new Color(.9f, .7f, .46f), new Color(.34f, .27f, .2f), new Color(.2f, .15f, .11f), new Color(.16f, .11f, .07f), .003f, new Color(.12f, .08f, .05f), new Color(.22f, .15f, .09f));
        }

        /// <summary>EnvPolish.Apply(mountain_path): 月光(方向同旧版主光 Euler(28, 210, 0))与夜色, 给新地表 / 草 / 树冠用; 旧着色器不受影响(_QYAtmo 仍为 0)。</summary>
        public static void MountainPathLight()
        {
            var to = -(Quaternion.Euler(28, 210, 0) * Vector3.forward);
            D.Light(to, new Color(.3f, .36f, .52f), new Color(.13f, .16f, .24f), new Color(.045f, .05f, .06f), new Color(.08f, .12f, .17f), .0042f, new Color(.02f, .045f, .1f), new Color(.14f, .22f, .28f));
        }
    }
}
