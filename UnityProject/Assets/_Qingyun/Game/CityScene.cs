using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 承天京 · 皇城 外观(邪道第五章「皇城」; 正道第六章「观星楼」也在这座城里, 可直接复用)。
    /// 地形 / 碰撞同源 Core 的 <see cref="CityPlan"/>(护城河凹地 = CityPlan.Height), 结构按 CityPlan.Build 逐座交给 TownKit 画(可被打塌, 刷新走 TownKit 注册表);
    /// 攻城专用的「薄弱处·*」「器械·*」「正阳门·门扇」不在这里画, 由 Evil5View 画。
    ///
    /// 复用入口(全部是 static, 只读 Core 数据, 不碰 Sim):
    ///   <see cref="Build"/>              整座城: 夜色/火光 + 地面街道护城河 + 全部结构 + 道具 + 火头 + 远景大城 + 雾带 + 布景拼杀。
    ///   <see cref="ApplyNightLight"/>     只设灯光 / 雾 / 天色(战火之夜)。
    ///   <see cref="BuildGround"/>         地面(顶点色: 夯土 / 石板街 / 御街 / 宫城铺地 / 阵眼广场)+ 护城河水面 + 金水桥栏杆。
    ///   <see cref="BuildStructures"/>     CityPlan 结构 → TownKit(宫城用朱墙金瓦语境)。
    ///   <see cref="BuildBackdrop"/>       远景: 外城街坊(合并网格, 按 128 米分块)、外郭城墙与城楼、远山; 可指定中心、半径、留空区域。
    ///   <see cref="SkirmishSpots"/>       城中布景拼杀的默认点位(给 <see cref="CitySkirmish.Spawn"/>)。
    ///   <see cref="CityFires"/>           火头(火光 + 烟柱, 一个组件统一动画)。
    /// 坐标: Core 北 = -z, Unity 位置 = (x, y, -z)。
    /// </summary>
    public static class CityScene
    {
        public const string Kind = CityPlan.Scene;
        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, -z); }
        static Color Lc(Color c) { c.a = 1; return KitMesh.Linear ? c.linear : c; }

        /// <summary>攻城专用结构(Evil5View 画): 阵法薄弱处 / 守城器械 / 正阳门门扇。</summary>
        public static bool IsSiegePart(string name) { return name != null && (name.StartsWith(CityPlan.EyePrefix) || name.StartsWith("阵眼") || name.StartsWith("器械·") || name == "正阳门·门扇"); }
        /// <summary>点是否在宫城(含城墙)范围内(Core 坐标)。</summary>
        public static bool InImperial(float x, float z) { return Mathf.Abs(x) <= CityPlan.InnerHW + 8 && z >= CityPlan.InnerN - 8 && z <= CityPlan.InnerS + 8; }
        /// <summary>可走范围外扩 6 米(Core x/z)。远景街坊不进这个矩形(那里是可玩区, 不能有没碰撞的房子)。</summary>
        public static Rect PlayRect { get { return Rect.MinMaxRect(-CityPlan.HalfX - 6, CityPlan.MinZ - 6, CityPlan.HalfX + 6, CityPlan.MaxZ + 6); } }
        /// <summary>近景地面网格覆盖范围(Core x/z)。</summary>
        public static Rect GroundRect { get { return Rect.MinMaxRect(-306, -342, 306, 334); } }

        // ================================================================ 整城
        /// <summary>
        /// 建整座城(根物体在 info.Root)。seed 必须与 Core 的 CityEnv 一致(缺省 7), 结构 Id 才对得上(被打塌时 TownKit 按 Id 刷新)。
        /// skirmish=false 不放布景拼杀; backdropR = 远景半径(米)。场景根上挂 <see cref="CityFires"/> 与远裁剪面保护(离开场景时还原相机 far)。
        /// </summary>
        public static TownInfo Build(TownInfo info, int seed = 7, bool skirmish = true, float backdropR = 900f)
        {
            info.Kind = Kind; info.Name = "承天京 · 皇城"; info.Radius = CityPlan.FlyR;
            info.SpawnX = CityPlan.ArmySpawn.X; info.SpawnZ = CityPlan.ArmySpawn.Z; info.ExitX = 0; info.ExitZ = 9999; info.ExitLabel = "";
            info.Spots.Add(new Vector2(info.SpawnX, info.SpawnZ));
            var root = new GameObject("Scene_ImperialCity"); info.Root = root; var t = root.transform;
            root.AddComponent<CityCamFar>();
            ApplyNightLight(t);
            var plan = CityPlan.Build(seed);
            BuildGround(t);
            BuildStructures(t, plan);
            BuildProps(t, plan, seed);
            var fires = root.AddComponent<CityFires>();
            AddStructureFires(fires, plan, seed);
            var spots = SkirmishSpots(seed);
            BuildBackdrop(t, Vector3.zero, seed, backdropR, PlayRect, spots, fires);
            if (Shader.Find("Qingyun/Fog") != null)
            {
                EnvPolish.HazeRing(t, Vector3.zero, 470f, -6f, 34f, new Color(.32f, .13f, .08f, .55f), 4f);
                EnvPolish.HazeRing(t, Vector3.zero, 780f, -12f, 150f, new Color(.3f, .12f, .08f, .9f), 3f);
            }
            if (skirmish) CitySkirmish.Spawn(t, spots, seed, 1);
            return info;
        }

        /// <summary>战火之夜: 冷月光 + 暗红天际 + 烟尘色的雾(远景街坊在 500 米外约剩 1/4 的对比)。</summary>
        public static void ApplyNightLight(Transform root)
        {
            Scenery.SetupLight(root, new Color(.6f, .66f, .92f), .78f, new Color(.22f, .17f, .18f), new Color(.16f, .085f, .075f), .0026f, new Color(.3f, .1f, .08f));
            if (Scenery.Sun != null) { Scenery.Sun.color = new Color(.62f, .68f, .95f); Scenery.Sun.intensity = .8f; Scenery.Sun.transform.rotation = Quaternion.Euler(40, 160, 0); }
            RenderSettings.ambientLight = new Color(.24f, .18f, .19f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogColor = new Color(.17f, .085f, .07f); RenderSettings.fogDensity = .0026f;
            EnvPolish.Sky(new Color(.02f, .016f, .04f), new Color(.17f, .065f, .06f), new Color(.52f, .19f, .09f), .3f);
        }

        // ================================================================ 地面
        static readonly float[] Streets = { 40, 72, 100, 135, 170, 210 };
        static float StreetHalf(float sz) { return sz == 100 || sz == 170 ? 9f : 4.5f; }

        /// <summary>地面顶点色(Core 坐标)。</summary>
        public static Color GroundColor(float x, float z, float h)
        {
            float n = Mathf.PerlinNoise(x * .031f + 5.3f, z * .031f + 9.1f), n2 = Mathf.PerlinNoise(x * .13f + 1.7f, z * .13f + 2.9f);
            float ax = Mathf.Abs(x);
            Color earth = Color.Lerp(new Color(.25f, .21f, .17f), new Color(.31f, .26f, .2f), n);
            Color pave = new Color(.36f, .34f, .32f), imp = new Color(.47f, .45f, .42f), palace = new Color(.55f, .53f, .5f);
            Color c = earth;
            if (h < -.25f) return Color.Lerp(new Color(.3f, .29f, .27f), new Color(.14f, .13f, .12f), Mathf.Clamp01(-h / 1.6f));      // 护城河石岸 → 河底
            bool walk = ax <= CityPlan.HalfX && z >= CityPlan.MinZ && z <= CityPlan.MaxZ;
            if (!walk) c = Color.Lerp(earth, new Color(.2f, .19f, .16f), .5f);
            if (ax < CityPlan.InnerHW && z > CityPlan.InnerN && z < CityPlan.InnerS)
            {
                c = palace; float gx = Mathf.Repeat(x, 4f), gz = Mathf.Repeat(z, 4f);
                if (gx < .14f || gz < .14f) c *= .86f;
                if (ax < 7f) c = Color.Lerp(c, new Color(.62f, .6f, .56f), .6f);      // 御道
                return c * (.94f + .08f * n2);
            }
            bool street = false;
            if (walk && ax < 190) foreach (var sz in Streets) if (Mathf.Abs(z - sz) < StreetHalf(sz)) street = true;
            if (Mathf.Abs(ax - 100) < 6f && z > CityPlan.MoatOut + 6 && walk) street = true;
            if ((Mathf.Abs(ax - 128) < 4.6f || Mathf.Abs(ax - 172) < 4.6f) && z > -242 && z < 22) street = true;
            if (Mathf.Abs(z + 195.5f) < 4.6f && ax < 112) street = true;
            if (street) c = pave * (.9f + .14f * n2);
            if (ax < 15f && z > CityPlan.InnerS && z < CityPlan.MaxZ + 4)
            {
                c = imp; float gz = Mathf.Repeat(z, 3f); if (gz < .12f || Mathf.Abs(ax - 7.5f) < .1f) c *= .85f;      // 御街大石板
                c *= .94f + .1f * n2;
            }
            // 河岸石砌(护城河两侧 4 米)
            float sx = CityPlan.InnerHW + (CityPlan.MoatOut - CityPlan.InnerS);
            if (ax < sx + 6 && z > CityPlan.MoatIn - 6 && z < CityPlan.MoatOut + 5 && ax > CityPlan.BridgeHW) c = Color.Lerp(c, new Color(.34f, .32f, .3f), .7f);
            if (ax > CityPlan.InnerHW + 1 && ax < CityPlan.InnerHW + 21 && z > CityPlan.InnerN - 12 && z < CityPlan.MoatOut) c = Color.Lerp(c, new Color(.34f, .32f, .3f), .6f);
            // 阵眼广场
            for (int i = 0; i < CityPlan.Eyes.Length; i++)
            {
                var e = CityPlan.Eyes[i]; float d = Mathf.Sqrt((x - e.X) * (x - e.X) + (z - e.Z) * (z - e.Z));
                if (d < CityPlan.PlazaR) { c = new Color(.42f, .4f, .37f) * (.93f + .1f * n2); if (Mathf.Abs(d - 8f) < .35f || Mathf.Abs(d - 15f) < .3f) c *= .7f; }
            }
            // 出兵地: 被踩烂的泥
            { float dz = z - CityPlan.ArmySpawn.Z; if (ax < 36 && Mathf.Abs(dz) < 30 && !(ax < 15f)) c = Color.Lerp(c, new Color(.2f, .17f, .14f), .55f); }
            // 焦痕(外城南半)
            if (z > 30 && n2 > .74f && !(ax < 15)) c = Color.Lerp(c, new Color(.08f, .07f, .07f), (n2 - .74f) * 2.2f);
            return c;
        }

        /// <summary>地面(覆盖 <see cref="GroundRect"/>, 3 米网格, 高度 = CityPlan.Height) + 护城河水面 + 金水桥栏杆。</summary>
        public static void BuildGround(Transform t)
        {
            var R = GroundRect; const float st = 3f;
            int nx = Mathf.CeilToInt(R.width / st) + 1, nz = Mathf.CeilToInt(R.height / st) + 1;
            var v = new Vector3[nx * nz]; var col = new Color[nx * nz]; var tri = new int[(nx - 1) * (nz - 1) * 6];
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
                {
                    float x = R.xMin + i * st, z = R.yMin + j * st, h = CityPlan.Height(x, z);
                    v[j * nx + i] = P(x, h, z); col[j * nx + i] = Lc(GroundColor(x, z, h));
                }
            int q = 0;
            for (int j = 0; j < nz - 1; j++) for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                    tri[q++] = a; tri[q++] = b; tri[q++] = d; tri[q++] = a; tri[q++] = d; tri[q++] = c;      // Unity z 取反后, 这个绕序朝上
                }
            var m = new Mesh { name = "city_ground", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.vertices = v; m.colors = col; m.triangles = tri; m.RecalculateNormals(); m.RecalculateBounds();
            var g = Art.MeshObj("ground", t, m, TownKit.Body, Vector3.zero, Vector3.one);
            var r = g.GetComponent<MeshRenderer>(); if (r != null) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }

            // 护城河水面(低于岸 .75 米)
            var k = new KitMesh(); float sx = CityPlan.InnerHW + (CityPlan.MoatOut - CityPlan.InnerS) + 2, wy = -.75f;
            float z0 = CityPlan.MoatIn - 1.4f, z1 = CityPlan.MoatOut + 1.4f;
            for (int sd = -1; sd <= 1; sd += 2)
            {
                float xa = sd * CityPlan.BridgeHW, xb = sd * sx;
                k.Quad(P(xa, wy, z0), P(xb, wy, z0), P(xb, wy, z1), P(xa, wy, z1), Color.white, Vector3.up);
                float ia = sd * (CityPlan.InnerHW + 4.6f), ib = sd * (CityPlan.InnerHW + 17.4f);
                k.Quad(P(ia, wy, CityPlan.InnerN - 9f), P(ib, wy, CityPlan.InnerN - 9f), P(ib, wy, z0), P(ia, wy, z0), Color.white, Vector3.up);
            }
            k.Build("moat_water", t, TownKit.WaterMat, TownKit.WaterMat); k.Clear();
            // 金水桥: 汉白玉栏杆 + 望柱
            var marble = new Color(.78f, .76f, .72f);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                float x = sd * (CityPlan.BridgeHW - .3f), za = CityPlan.MoatIn - 2.5f, zb = CityPlan.MoatOut + 2.5f;
                k.Box(P(x, .55f, (za + zb) * .5f), new Vector3(.32f, 1.1f, zb - za), marble);
                for (float z = za; z <= zb + .01f; z += 2.5f) k.Box(P(x, .75f, z), new Vector3(.42f, 1.5f, .42f), marble);
            }
            k.Build("bridge_rails", t, TownKit.Body, TownKit.Warm);
        }

        // ================================================================ 结构
        /// <summary>CityPlan 结构 → TownKit(跳过攻城专用件)。宫城内(含城墙/城门)用朱墙金瓦的古修洞府语境, 殿宇另开寺院语境。返回 structures 根。</summary>
        public static Transform BuildStructures(Transform t, List<Structure> plan)
        {
            TownKit.Reset(t, false);
            var bt = Prim.Empty("structures", t).transform;
            foreach (var s in plan)
            {
                if (IsSiegePart(s.Name)) continue;
                bool imp = InImperial(s.X, s.Z);
                bool hall = imp && (s.Kind == StructureKind.Temple || s.Kind == StructureKind.BellTower || s.Kind == StructureKind.Pagoda || s.Kind == StructureKind.CourtyardHouse);
                TownKit.TempleContext = hall; TownKit.PalaceContext = imp;
                TownKit.Build(s, bt);
            }
            TownKit.TempleContext = false; TownKit.PalaceContext = false;
            return bt;
        }

        // ================================================================ 道具(合并网格, 128 米分块)
        sealed class Chunks
        {
            readonly Dictionary<int, KitMesh> _c = new Dictionary<int, KitMesh>(); readonly float _cell;
            public Chunks(float cell) { _cell = cell; }
            public KitMesh At(Vector3 u) { int key = (Mathf.FloorToInt(u.x / _cell) + 200) * 1000 + Mathf.FloorToInt(u.z / _cell) + 200; KitMesh k; if (!_c.TryGetValue(key, out k)) { k = new KitMesh(); _c[key] = k; } return k; }
            public int Verts { get { int n = 0; foreach (var kv in _c) n += kv.Value.Count; return n; } }
            public void Build(Transform parent, string name) { foreach (var kv in _c) kv.Value.Build(name + "_" + kv.Key, parent, TownKit.Body, TownKit.Warm); _c.Clear(); }
        }

        static bool NearStructure(List<Structure> plan, float x, float z, float pad)
        {
            foreach (var s in plan) { float r = Mathf.Max(s.W, s.D) * .5f + pad; float dx = s.X - x, dz = s.Z - z; if (dx * dx + dz * dz < r * r) return true; }
            return false;
        }

        /// <summary>御街灯杆、拒马、翻倒的车、碎砖、城头旗、空地上的树。</summary>
        public static void BuildProps(Transform t, List<Structure> plan, int seed)
        {
            var ch = new Chunks(128); var rnd = new System.Random(seed * 31 + 5);
            float R() => (float)rnd.NextDouble();
            Color wood = new Color(.3f, .2f, .13f), dark = new Color(.16f, .12f, .1f), red = new Color(.62f, .12f, .08f), gold = new Color(.9f, .7f, .28f), brick = new Color(.36f, .34f, .33f);
            // 御街两侧红灯笼杆(部分被撞歪)
            for (float z = 30; z < 255; z += 15)
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    if (Mathf.Abs(z - 120) < 4 || Mathf.Abs(z - 188) < 4) continue;
                    var u = P(sd * 13.5f, 0, z); var k = ch.At(u); float tilt = R() < .25f ? (R() - .5f) * 50 : 0;
                    k.Push(u, Quaternion.Euler(tilt, 0, tilt * .6f));
                    k.Box(new Vector3(0, 2.2f, 0), new Vector3(.18f, 4.4f, .18f), dark);
                    k.Box(new Vector3(sd * -.5f, 4.2f, 0), new Vector3(1.1f, .12f, .12f), dark);
                    if (R() < .8f) { k.Sub = 1; k.Box(new Vector3(sd * -.9f, 3.65f, 0), new Vector3(.55f, .7f, .55f), red); k.Sub = 0; }
                    k.Pop();
                }
            // 拒马: 横街口、御街两旁
            void Juma(Vector3 u, float yaw)
            {
                var k = ch.At(u); k.Push(u, Quaternion.Euler(0, yaw, 0));
                k.Box(new Vector3(0, .7f, 0), new Vector3(5.5f, .22f, .22f), wood);
                for (float x = -2.4f; x <= 2.41f; x += 1.2f) { k.Push(new Vector3(x, .7f, 0), Quaternion.Euler(45, 0, 0)); k.Box(Vector3.zero, new Vector3(.12f, .12f, 2.4f), wood); k.Pop(); k.Push(new Vector3(x + .6f, .7f, 0), Quaternion.Euler(-45, 0, 0)); k.Box(Vector3.zero, new Vector3(.12f, .12f, 2.4f), wood); k.Pop(); }
                k.Pop();
            }
            foreach (var sz in Streets) for (int sd = -1; sd <= 1; sd += 2) { Juma(P(sd * (24 + R() * 6), 0, sz + (R() - .5f) * 3), 90 + (R() - .5f) * 30); if (R() < .5f) Juma(P(sd * (140 + R() * 30), 0, sz), (R() - .5f) * 40); }
            for (int i = 0; i < 6; i++) Juma(P((i - 2.5f) * 9, 0, CityPlan.MoatOut + 8 + R() * 4), (R() - .5f) * 20);
            // 翻倒的车 + 散落的箱笼 + 碎砖堆
            for (int i = 0; i < 34; i++)
            {
                float x = (R() - .5f) * 380, z = 30 + R() * 220; if (Mathf.Abs(x) < 16 || NearStructure(plan, x, z, 2f)) continue;
                var u = P(x, 0, z); var k = ch.At(u); float yaw = R() * 360;
                k.Push(u, Quaternion.Euler(0, yaw, 0));
                int kind = i % 3;
                if (kind == 0) { k.Push(new Vector3(0, .7f, 0), Quaternion.Euler(0, 0, R() < .5f ? 78 : 0)); k.Box(Vector3.zero, new Vector3(1.8f, .5f, 3.2f), wood); k.Box(new Vector3(0, .5f, -1.2f), new Vector3(1.8f, .6f, .12f), wood); k.Disc(new Vector3(1f, -.1f, .4f), .65f, .65f, .14f, dark, 10); k.Disc(new Vector3(-1f, -.1f, .4f), .65f, .65f, .14f, dark, 10); k.Pop(); }
                else if (kind == 1) { for (int b = 0; b < 4; b++) k.Box(new Vector3((R() - .5f) * 2.5f, .3f + (b == 3 ? .6f : 0), (R() - .5f) * 2.5f), new Vector3(.8f, .6f, .6f), Color.Lerp(wood, red, R() * .4f)); }
                else { for (int b = 0; b < 7; b++) k.Box(new Vector3((R() - .5f) * 3f, .15f + R() * .3f, (R() - .5f) * 3f), new Vector3(.5f + R() * .5f, .3f, .3f + R() * .3f), Color.Lerp(brick, dark, R() * .5f), Quaternion.Euler(0, R() * 180, (R() - .5f) * 30)); }
                k.Pop();
            }
            // 城头旗: 宫城四面墙顶(红底金边)
            void WallFlag(float x, float z)
            {
                var u = P(x, CityPlan.WallH, z); var k = ch.At(u);
                k.Box(u + new Vector3(0, 2.6f, 0), new Vector3(.12f, 5.2f, .12f), dark);
                k.Box(u + new Vector3(.62f, 4.3f, 0), new Vector3(1.2f, 1.7f, .05f), red);
                k.Box(u + new Vector3(1.25f, 4.3f, 0), new Vector3(.08f, 1.8f, .07f), gold);
            }
            for (float x = -50; x <= 50.1f; x += 12.5f) { if (Mathf.Abs(x) < 15) continue; WallFlag(x, CityPlan.InnerS + 2.6f); WallFlag(x, CityPlan.InnerN - 2.6f); }
            for (float z = CityPlan.InnerN + 15; z < CityPlan.InnerS - 10; z += 20) { WallFlag(-CityPlan.InnerHW - 2.6f, z); WallFlag(CityPlan.InnerHW + 2.6f, z); }
            // 空地上的槐树(可玩区边缘 x 190~232 的空坊、北外城两侧)
            int trees = 0;
            for (int i = 0; i < 400 && trees < 150; i++)
            {
                float x = (R() < .5f ? -1 : 1) * (186 + R() * 46), z = -260 + R() * 515;
                if (R() < .3f) { x = (R() - .5f) * 440; z = -268 + R() * 50; }
                if (NearStructure(plan, x, z, 3f)) continue;
                bool st = false; foreach (var sz in Streets) if (Mathf.Abs(z - sz) < StreetHalf(sz) + 1) st = true; if (st) continue;
                var u = P(x, 0, z); TownKit.BroadTree(ch.At(u), u, 6f + R() * 4f, rnd, R() < .2f, false); trees++;
            }
            var root = Prim.Empty("props", t).transform; ch.Build(root, "props");
        }

        // ================================================================ 火头
        /// <summary>在外城随机挑约 26 座民居/商铺放火头(屋顶上火光 + 每三处一根烟柱)。</summary>
        public static void AddStructureFires(CityFires fires, List<Structure> plan, int seed)
        {
            if (fires == null) return;
            var rnd = new System.Random(seed * 17 + 3); int n = 0;
            var cand = new List<Structure>();
            foreach (var s in plan)
            {
                if (s.Hollow || InImperial(s.X, s.Z)) continue;
                if (s.Kind != StructureKind.Dwelling && s.Kind != StructureKind.Shop && s.Kind != StructureKind.Restaurant && s.Kind != StructureKind.Inn && s.Kind != StructureKind.Workshop) continue;
                cand.Add(s);
            }
            for (int i = 0; i < cand.Count && n < 26; i++)
            {
                var s = cand[rnd.Next(cand.Count)];
                bool far = Mathf.Abs(s.X) > 110 || s.Z < -150 || s.Z > 150;      // 远离阵眼的地方烧得多
                if (!far && rnd.NextDouble() < .6) continue;
                fires.Add(P(s.X + (float)(rnd.NextDouble() - .5) * s.W * .4f, s.H + .6f, s.Z), 3.2f + (float)rnd.NextDouble() * 2.6f, n % 3 == 0);
                n++;
            }
        }

        // ================================================================ 远景大城
        /// <summary>远景(缺省留空 <see cref="PlayRect"/>)。center: Unity 位置(城心); radius: 远景半径(米, 建议 700~1000)。</summary>
        public static GameObject BuildBackdrop(Transform parent, Vector3 center, int seed, float radius)
        {
            return BuildBackdrop(parent, center, seed, radius, PlayRect, null, null);
        }

        /// <summary>
        /// 远景: 地面(32 米格, 跳过 clearCore 外扩 64 米以内——那里由近景地面盖着)、外城街坊(22 米一坊, 每 5 坊一条大街; 520 米外改成整坊体块)、
        /// 部分屋子窗里有灯、南半城有起火的屋子(fires 非空时加火光)、外郭城墙 + 城楼 + 四门、北面与西面远山。
        /// clearCore: Core 坐标(相对 center)下不放房子的矩形; keepClear: 不放房子的点(Unity 局部, 半径 14 米, 例如布景拼杀的点位)。
        /// 全部按 128 米分块合并成静态网格(约 25 万顶点, 30~40 个 draw call)。返回远景根物体。
        /// </summary>
        public static GameObject BuildBackdrop(Transform parent, Vector3 center, int seed, float radius, Rect clearCore, IList<Vector3> keepClear, CityFires fires)
        {
            var root = Prim.Empty("backdrop", parent); root.transform.localPosition = center; var t = root.transform;
            var rnd = new System.Random(seed * 101 + 7); float R() => (float)rnd.NextDouble();
            var ch = new Chunks(128);
            var gclear = Rect.MinMaxRect(clearCore.xMin - 64, clearCore.yMin - 64, clearCore.xMax + 64, clearCore.yMax + 64);
            float wallX = radius * .72f, wallN = -radius * .7f, wallS = radius * .74f;      // 外郭(Core: 北 = -z)
            // —— 地面 ——
            const float gc = 32f;
            for (float z = -radius; z < radius; z += gc) for (float x = -radius; x < radius; x += gc)
                {
                    float cx = x + gc * .5f, cz = z + gc * .5f; if (cx * cx + cz * cz > (radius + 40) * (radius + 40)) continue;
                    if (gclear.Contains(new Vector2(cx, cz)) && gclear.Contains(new Vector2(x, z)) && gclear.Contains(new Vector2(x + gc, z + gc))) continue;
                    bool inWall = Mathf.Abs(cx) < wallX && cz > wallN && cz < wallS;
                    float n = Mathf.PerlinNoise(cx * .01f + 3, cz * .01f + 1);
                    var c = inWall ? Color.Lerp(new Color(.22f, .19f, .16f), new Color(.27f, .23f, .18f), n) : Color.Lerp(new Color(.15f, .17f, .12f), new Color(.2f, .2f, .14f), n);
                    var u = P(cx, 0, cz); ch.At(u).Quad(P(x, -.12f, z), P(x + gc, -.12f, z), P(x + gc, -.12f, z + gc), P(x, -.12f, z + gc), c, Vector3.up);
                }
            // —— 街坊 ——
            Color[] walls = { new Color(.5f, .46f, .4f), new Color(.42f, .38f, .33f), new Color(.56f, .52f, .46f), new Color(.38f, .33f, .3f) };
            Color[] roofs = { new Color(.2f, .2f, .22f), new Color(.25f, .24f, .25f), new Color(.17f, .17f, .19f), new Color(.3f, .22f, .18f) };
            const float lot = 22f; int n0 = Mathf.CeilToInt(radius / lot);
            var keep = keepClear;
            for (int iz = -n0; iz <= n0; iz++) for (int ix = -n0; ix <= n0; ix++)
                {
                    if (ix % 5 == 0 || iz % 5 == 0) continue;      // 大街
                    float lx = ix * lot, lz = iz * lot, d = Mathf.Sqrt(lx * lx + lz * lz);
                    if (d > radius - 20) continue;
                    if (Mathf.Abs(lx) > wallX - 14 || lz < wallN + 14 || lz > wallS - 14) continue;      // 外郭内
                    if (lx + lot * .5f > clearCore.xMin - 4 && lx - lot * .5f < clearCore.xMax + 4 && lz + lot * .5f > clearCore.yMin - 4 && lz - lot * .5f < clearCore.yMax + 4) continue;
                    if (keep != null) { bool hit = false; var lu = P(lx, 0, lz); foreach (var kp in keep) { float dx = kp.x - lu.x, dz = kp.z - lu.z; if (dx * dx + dz * dz < 22f * 22f) { hit = true; break; } } if (hit) continue; }
                    bool south = lz > 0; bool burning = south && R() < .06f;
                    if (d > 520)
                    {
                        // 整坊体块: 一块矮墙 + 屋顶色的顶面
                        float w = lot - 3 - R() * 3, dp = lot - 3 - R() * 3, h = 4 + R() * 4;
                        var u = P(lx, 0, lz); var k = ch.At(u);
                        k.Box(u + new Vector3(0, h * .5f, 0), new Vector3(w, h, dp), walls[rnd.Next(walls.Length)]);
                        if (burning) k.Sub = 1;
                        k.Prism(u + new Vector3(0, h, 0), w * .62f, w * .2f, 2.4f, 4, roofs[rnd.Next(roofs.Length)], Mathf.PI * .25f, 1, dp / w);
                        k.Sub = 0;
                        if (burning && fires != null && R() < .5f) fires.Add(t.localPosition + u + new Vector3(0, h + 3, 0), 6f + R() * 4, R() < .3f);
                        continue;
                    }
                    int hn = 1 + (R() < .55f ? 1 : 0);
                    for (int hi = 0; hi < hn; hi++)
                    {
                        float w = 8 + R() * 6, dp = 7 + R() * 5, h = 4 + R() * 3.6f;
                        if (R() < .06f) h += 4;      // 偶有二层楼
                        float ox = hn == 1 ? (R() - .5f) * 4 : (hi == 0 ? -1 : 1) * (lot * .25f), oz = (R() - .5f) * 4;
                        var u = P(lx + ox, 0, lz + oz); var k = ch.At(u); float yaw = (rnd.Next(2) == 0 ? 0 : 90) + (R() - .5f) * 6;
                        k.Push(u, Quaternion.Euler(0, yaw, 0));
                        k.Box(new Vector3(0, h * .5f, 0), new Vector3(w, h, dp), walls[rnd.Next(walls.Length)]);
                        // 双坡屋顶: 两片坡面 + 两个山墙三角
                        float rh = 1.6f + w * .12f, hw = w * .5f + .5f, hd = dp * .5f + .6f; var rc = roofs[rnd.Next(roofs.Length)];
                        if (burning) k.Sub = 1;
                        k.Quad(new Vector3(-hw, h, -hd), new Vector3(hw, h, -hd), new Vector3(hw, h + rh, 0), new Vector3(-hw, h + rh, 0), rc, new Vector3(0, 1, -1));
                        k.Quad(new Vector3(-hw, h, hd), new Vector3(hw, h, hd), new Vector3(hw, h + rh, 0), new Vector3(-hw, h + rh, 0), rc, new Vector3(0, 1, 1));
                        k.Sub = 0;
                        k.Tri(new Vector3(-w * .5f, h, -dp * .5f), new Vector3(-w * .5f, h, dp * .5f), new Vector3(-w * .5f, h + rh * .9f, 0), walls[0], Vector3.left);
                        k.Tri(new Vector3(w * .5f, h, -dp * .5f), new Vector3(w * .5f, h, dp * .5f), new Vector3(w * .5f, h + rh * .9f, 0), walls[0], Vector3.right);
                        if (R() < .22f) { k.Sub = 1; k.Quad(new Vector3(-.8f, 1.4f, -dp * .5f - .05f), new Vector3(.8f, 1.4f, -dp * .5f - .05f), new Vector3(.8f, 2.4f, -dp * .5f - .05f), new Vector3(-.8f, 2.4f, -dp * .5f - .05f), Color.white, Vector3.back); k.Sub = 0; }
                        k.Pop();
                        if (burning && hi == 0 && fires != null && d < 600) fires.Add(t.localPosition + u + new Vector3(0, h + 1.5f, 0), 4.5f + R() * 3.5f, R() < .25f);
                    }
                }
            // —— 外郭城墙 + 城楼 ——
            Color wallC = new Color(.4f, .38f, .36f), wallTop = new Color(.3f, .29f, .28f), towerC = new Color(.55f, .18f, .12f), tile = new Color(.18f, .18f, .2f);
            void WallSeg(float x0, float z0, float x1, float z1)
            {
                float mx = (x0 + x1) * .5f, mz = (z0 + z1) * .5f; if (mx * mx + mz * mz > (radius + 60) * (radius + 60)) return;
                float len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0)); var u = P(mx, 0, mz); var k = ch.At(u);
                k.Push(u, Quaternion.Euler(0, Mathf.Atan2(x1 - x0, -(z1 - z0)) * Mathf.Rad2Deg, 0));
                k.BoxT(Vector3.zero, 6.5f, len * .5f, 5f, len * .5f, 13f, wallC);
                for (float s = -len * .5f + 1.5f; s < len * .5f - 1; s += 3f) k.Box(new Vector3(4.6f, 13.5f, s), new Vector3(.8f, 1f, 1.6f), wallTop);
                k.Pop();
            }
            void Tower(float x, float z, bool gate)
            {
                if (x * x + z * z > (radius + 60) * (radius + 60)) return;
                var u = P(x, 0, z); var k = ch.At(u); float s = gate ? 26 : 16, h = gate ? 15 : 14;
                k.Box(u + new Vector3(0, h * .5f, 0), new Vector3(s, h, s), wallC);
                float bh = gate ? 7 : 5; k.Box(u + new Vector3(0, h + bh * .5f, 0), new Vector3(s * .7f, bh, s * .55f), towerC);
                k.Prism(u + new Vector3(0, h + bh, 0), s * .6f, s * .18f, gate ? 6 : 4, 4, tile, Mathf.PI * .25f, 1, .8f);
                if (gate) { k.Box(u + new Vector3(0, h + bh + 4.6f, 0), new Vector3(s * .5f, 3.5f, s * .4f), towerC); k.Prism(u + new Vector3(0, h + bh + 6.3f, 0), s * .45f, s * .12f, 4, 4, tile, Mathf.PI * .25f, 1, .8f); k.Sub = 1; k.Box(u + new Vector3(0, h + 2.6f, 0), new Vector3(s * .35f, 1.2f, s * .58f), Color.white); k.Sub = 0; }
            }
            const float segL = 40f;
            for (float x = -wallX; x < wallX - 1; x += segL) { WallSeg(x, wallN, Mathf.Min(x + segL, wallX), wallN); WallSeg(x, wallS, Mathf.Min(x + segL, wallX), wallS); }
            for (float z = wallN; z < wallS - 1; z += segL) { WallSeg(-wallX, z, -wallX, Mathf.Min(z + segL, wallS)); WallSeg(wallX, z, wallX, Mathf.Min(z + segL, wallS)); }
            for (float x = -wallX; x <= wallX + 1; x += 160) { Tower(x, wallN, false); Tower(x, wallS, false); }
            for (float z = wallN; z <= wallS + 1; z += 160) { Tower(-wallX, z, false); Tower(wallX, z, false); }
            Tower(0, wallN, true); Tower(0, wallS, true); Tower(-wallX, 0, true); Tower(wallX, 0, true);
            // —— 外郭外: 远山(北、西两面) ——
            var rock = Mats.Toon(new Color(.24f, .22f, .24f), 0f, null, .15f);
            for (int i = 0; i < 13; i++)
            {
                float a = Mathf.Lerp(Mathf.PI * .95f, Mathf.PI * 2.05f, i / 12f) + (R() - .5f) * .1f;      // 西 → 北 → 东北(Core: 北 = -z)
                float rr = radius * (1.02f + R() * .12f), x = Mathf.Cos(a) * rr, z = Mathf.Sin(a) * rr;
                Art.Peak(t, t.position + P(x, -6, z), 80 + R() * 90, 110 + R() * 70, 4100 + i, false, rock);
            }
            ch.Build(t, "far");
            return root;
        }

        // ================================================================ 布景拼杀点位
        /// <summary>
        /// 城中禁军与魔教拼杀的默认点位(Unity 坐标, y = 地面): 避开阵眼广场、正阳门破口、出兵地这些 Sim 主战场,
        /// 放在两翼坊街、东西横街远端、北外城、可玩区外的外城街口。
        /// </summary>
        public static List<Vector3> SkirmishSpots(int seed)
        {
            var core = new List<Vector2>
            {
                new Vector2(-150, 100), new Vector2(150, 100), new Vector2(-160, 170), new Vector2(165, 170),
                new Vector2(-150, -60), new Vector2(150, -60), new Vector2(-150, -180), new Vector2(150, -180),
                new Vector2(-60, -196), new Vector2(60, -196), new Vector2(-205, 40), new Vector2(205, 40),
                new Vector2(-280, 60), new Vector2(280, 60), new Vector2(-300, -110), new Vector2(300, -110),
                new Vector2(-265, 235), new Vector2(265, 235), new Vector2(-120, 295), new Vector2(120, 295),
                new Vector2(-190, -300), new Vector2(190, -300), new Vector2(0, -305), new Vector2(0, 305),
            };
            var rnd = new System.Random(seed * 13 + 1); var list = new List<Vector3>(core.Count);
            foreach (var c in core) { float x = c.x + (float)(rnd.NextDouble() - .5) * 6, z = c.y + (float)(rnd.NextDouble() - .5) * 6; list.Add(P(x, Mathf.Max(0, CityPlan.Height(x, z)), z)); }
            return list;
        }
    }

    /// <summary>
    /// 火头: 每处两片朝向相机的发光片(外焰橙 + 内焰黄, 按噪声跳动) + 可选烟柱(TownKit.Smoke)。全部火头由这一个组件统一驱动, 无逐帧分配。
    /// Add 的坐标是挂载物体的局部坐标(场景根在原点时即 Unity 世界坐标)。
    /// </summary>
    public sealed class CityFires : MonoBehaviour
    {
        static Material _outer, _inner; static Mesh _quad;
        readonly List<Transform> _f = new List<Transform>(); readonly List<float> _s = new List<float>();
        int _smoke;
        public int Count => _f.Count;
        /// <summary>最多 6 处带烟柱以外的烟由 smoke 参数决定(总烟柱数上限 14)。</summary>
        public void Add(Vector3 localPos, float size, bool smoke)
        {
            if (_outer == null) { _outer = Mats.Glow(new Color(1f, .42f, .12f), 2.2f); _inner = Mats.Glow(new Color(1f, .78f, .35f), 2.6f); }
            if (_quad == null) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); _quad = q.GetComponent<MeshFilter>().sharedMesh; Destroy(q); }
            var g = new GameObject("fire"); g.transform.SetParent(transform, false); g.transform.localPosition = localPos;
            var o = new GameObject("outer"); o.transform.SetParent(g.transform, false); o.transform.localScale = new Vector3(1f, 1.5f, 1f); o.transform.localPosition = new Vector3(0, .35f, 0);
            o.AddComponent<MeshFilter>().sharedMesh = _quad; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = _outer; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            var i = new GameObject("inner"); i.transform.SetParent(g.transform, false); i.transform.localScale = new Vector3(.55f, .8f, 1f); i.transform.localPosition = new Vector3(0, .1f, -.02f);
            i.AddComponent<MeshFilter>().sharedMesh = _quad; r = i.AddComponent<MeshRenderer>(); r.sharedMaterial = _inner; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            g.transform.localScale = Vector3.one * size;
            _f.Add(g.transform); _s.Add(size);
            if (smoke && _smoke < 14) { _smoke++; TownKit.Smoke(transform, localPos + new Vector3(0, size * .6f, 0), size * .9f, false); }
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null) return;
            var rot = cam.transform.rotation; var cp = cam.transform.position; float t = Time.time;
            for (int i = 0; i < _f.Count; i++)
            {
                var f = _f[i]; if ((f.position - cp).sqrMagnitude > 1100f * 1100f) continue;
                float k = .86f + .14f * Mathf.Sin(t * 7.3f + i * 1.7f) + .08f * Mathf.Sin(t * 13.1f + i * .61f);
                f.rotation = rot; float s = _s[i]; f.localScale = new Vector3(s * (1.04f - (k - .86f) * .4f), s * k, s);
            }
        }
    }

    /// <summary>皇城场景远, 进场时把主相机远裁剪面放到 1400 米(远景外郭 / 远山), 场景销毁时还原。</summary>
    public sealed class CityCamFar : MonoBehaviour
    {
        Camera _cam; float _was;
        void OnEnable() { _cam = Camera.main; if (_cam != null) { _was = _cam.farClipPlane; _cam.farClipPlane = Mathf.Max(_was, 1400f); } }
        void OnDestroy() { if (_cam != null && _was > 0) _cam.farClipPlane = _was; }
    }
}
