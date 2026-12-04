using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 正道第六章「酣战」观星楼外观: 黄昏的承天京皇城西北角。门前广场 → 朱墙外院(墙头垛口、门楼) → 四层观星楼(每层腰檐、朱柱、天井) → 楼顶观星台(白石台沿 + 浑天仪)。
    /// 碰撞盒与 Core 同源(GuanxingPlan.Build): 拆不动的门楼/楼板/台沿合并成静态网格; 院墙段、楼墙段、窗棂由 GuanxingParts 逐件画(按 id 与 Core 部件一一对应, 打坏换残骸);
    /// 门、拒马、床弩、大柱由 GuanxingView 单独画并按状态显隐。
    /// 远景复用邪道第五章的皇城远景(CityScene.BuildBackdrop, 只读调用) + 禁军与魔教拼杀的布景人群(CitySkirmish.Spawn)。
    /// </summary>
    public static class GuanxingScene
    {
        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, -z); }
        public static readonly Color Brick = new Color(.36f, .33f, .31f), RedWall = new Color(.52f, .15f, .11f), Tile = new Color(.15f, .17f, .19f), TileGold = new Color(.62f, .45f, .16f),
            Timber = new Color(.34f, .11f, .07f), Floor = new Color(.36f, .26f, .18f), Marble = new Color(.74f, .72f, .68f), Bronze = new Color(.42f, .32f, .18f), Ink = new Color(.07f, .07f, .08f);
        static readonly Color Under = new Color(.22f, .1f, .07f);

        /// <summary>不进静态网格的结构(GuanxingView 画, 会被打碎/打开)。</summary>
        public static bool IsDynamic(Structure s)
        {
            var n = s.Name ?? "";
            return n == "观星门" || n == "楼门" || n == "拒马" || n.StartsWith("床弩") || n.StartsWith("大柱") || n == "浑天仪";
        }

        /// <summary>楼体墙面部件(院墙段 / 楼墙段 / 窗棂): 不进静态网格, GuanxingParts 逐件画。</summary>
        public static bool IsPart(Structure s) => GuanxingPlan.IsWallPart(s.Name);

        /// <summary>画一件墙面部件(世界坐标)。院墙: 青砖墙裙 + 朱墙 + 黄琉璃压顶 + 外侧垛口; 楼墙: 朱墙(一层带青砖墙裙, 窗槛横墙用木色); 窗: 朱漆窗框 + 木窗棂。</summary>
        public static void DrawPart(KitMesh k, Structure s)
        {
            string n = s.Name ?? ""; float cxm = (GuanxingPlan.CX0 + GuanxingPlan.CX1) * .5f, czm = (GuanxingPlan.CZ0 + GuanxingPlan.CZ1) * .5f;
            if (n.StartsWith("院墙"))
            {
                foreach (var b in s.Boxes)
                {
                    k.Box(P(b.X, 1f, b.Z), new Vector3(b.HW * 2 + .3f, 2f, b.HD * 2 + .3f), Brick);
                    k.Box(P(b.X, (2f + b.Y1) * .5f, b.Z), new Vector3(b.HW * 2, b.Y1 - 2f, b.HD * 2), RedWall);
                    k.Box(P(b.X, b.Y1 + .1f, b.Z), new Vector3(b.HW * 2 + .5f, .2f, b.HD * 2 + .5f), TileGold);
                    bool alongX = b.HW > b.HD; float len = alongX ? b.HW : b.HD;
                    float outS = alongX ? Mathf.Sign(b.Z - czm) : Mathf.Sign(b.X - cxm);
                    for (float u = -len + 1.2f; u <= len - 1.2f; u += 2.6f)
                    {
                        float mx = alongX ? b.X + u : b.X + outS * (b.HW - .25f), mz = alongX ? b.Z + outS * (b.HD - .25f) : b.Z + u;
                        k.Box(P(mx, b.Y1 + .65f, mz), alongX ? new Vector3(1.3f, 1.1f, .5f) : new Vector3(.5f, 1.1f, 1.3f), Brick);
                    }
                }
            }
            else if (n.StartsWith("窗·"))
            {
                foreach (var b in s.Boxes)
                {
                    bool alongX = b.HW > b.HD; float len = (alongX ? b.HW : b.HD) * 2, h = b.Y1 - b.Y0, th = Mathf.Max(.12f, (alongX ? b.HD : b.HW) * 2);
                    Vector3 U(float u, float y) => alongX ? P(b.X + u, y, b.Z) : P(b.X, y, b.Z + u);
                    Vector3 Sz(float w, float hh) => alongX ? new Vector3(w, hh, th) : new Vector3(th, hh, w);
                    for (float u = -len * .5f + .55f; u < len * .5f - .3f; u += .75f) k.Box(U(u, b.Y0 + h * .5f), Sz(.09f, h), Timber);      // 竖棂
                    for (float y = b.Y0 + .55f; y < b.Y1 - .3f; y += .75f) k.Box(U(0, y), Sz(len, .09f), Timber);      // 横棂
                    k.Box(U(0, b.Y0 + .08f), Sz(len, .16f), RedWall); k.Box(U(0, b.Y1 - .08f), Sz(len, .16f), RedWall);
                    k.Box(U(-len * .5f + .08f, b.Y0 + h * .5f), Sz(.16f, h), RedWall); k.Box(U(len * .5f - .08f, b.Y0 + h * .5f), Sz(.16f, h), RedWall);
                }
            }
            else
            {
                foreach (var b in s.Boxes)
                {
                    float h = b.Y1 - b.Y0; bool ground = b.Y0 < 1;
                    BoxOf(k, b, h < 1.5f ? Timber : RedWall);
                    if (ground && h > 3) k.Box(P(b.X, b.Y0 + .6f, b.Z), new Vector3(b.HW * 2 + .2f, 1.2f, b.HD * 2 + .2f), Brick);      // 一层青砖墙裙
                }
            }
        }

        /// <summary>部件打坏后的残骸: 部件底部一堆碎砖断木(院墙/一层落在地上, 楼上的落在本层楼板边)。</summary>
        public static void DrawRuin(KitMesh k, Structure s, System.Random rnd)
        {
            string n = s.Name ?? ""; bool window = n.StartsWith("窗·"); float y0 = float.MaxValue; foreach (var b in s.Boxes) y0 = Mathf.Min(y0, b.Y0);
            if (window) y0 -= 1.2f;      // 窗棂落在窗槛下的楼板上
            int pieces = window ? 6 : Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(s.W, s.D) * 1.4f), 6, 18);
            for (int i = 0; i < pieces; i++)
            {
                float u = ((float)rnd.NextDouble() - .5f) * Mathf.Max(s.W, s.D) * .9f, v = ((float)rnd.NextDouble() - .5f) * 2.6f;
                bool alongX = s.W >= s.D;
                if (y0 > 1) { float inward = alongX ? -Mathf.Sign(s.Z - GuanxingPlan.TC.Z) : -Mathf.Sign(s.X - GuanxingPlan.TC.X); v = (Mathf.Abs(v) + .5f) * inward; }      // 楼上的残骸落在楼板上(不悬在楼外)
                float x = s.X + (alongX ? u : v), z = s.Z + (alongX ? v : u);
                var col = window ? Timber : i % 3 == 0 ? Brick : n.StartsWith("院墙") && i % 3 == 1 ? TileGold : RedWall;
                float sz = window ? .2f : .5f + (float)rnd.NextDouble() * .9f;
                k.Box(P(x, y0 + sz * .4f, z), new Vector3(sz * (window ? 6 : 1.6f), sz * .8f, sz * (window ? .6f : 1.2f)), col, Quaternion.Euler((float)rnd.NextDouble() * 25, (float)rnd.NextDouble() * 180, (float)rnd.NextDouble() * 25));
            }
        }

        public static TownInfo Build(TownInfo info)
        {
            info.Kind = GuanxingPlan.Scene; info.Name = "观星楼"; info.Radius = 190; info.SpawnX = GuanxingPlan.Spawn.X; info.SpawnZ = GuanxingPlan.Spawn.Z; info.ExitX = 0; info.ExitZ = 9999; info.ExitLabel = "";
            info.Spots.Add(new Vector2(info.SpawnX, info.SpawnZ));
            var root = new GameObject("Scene_Guanxing"); info.Root = root; var t = root.transform;
            root.AddComponent<CityCamFar>();
            Light(t);
            var plan = GuanxingPlan.Build();
            BuildGround(t);
            BuildStatic(t, plan);
            BuildTowerDressing(t);
            BuildCourtDressing(t);
            var fires = root.AddComponent<CityFires>();
            var spots = SkirmishSpots();
            var clear = Rect.MinMaxRect(GuanxingPlan.CX0 - 14, GuanxingPlan.CZ0 - 14, GuanxingPlan.CX1 + 14, GuanxingPlan.PlazaZ1 + 6);
            CityScene.BuildBackdrop(t, Vector3.zero, 11, 760f, clear, spots, fires);
            // 近处几处着火的街坊(广场两侧外)
            foreach (var (x, z, s) in new[] { (-104f, 96f, 5f), (112f, 70f, 6f), (-96f, -30f, 4.5f), (118f, -60f, 5f), (-40f, 178f, 5.5f), (52f, 190f, 4f) }) fires.Add(P(x, 3.5f, z), s, true);
            if (Shader.Find("Qingyun/Fog") != null)
            {
                EnvPolish.HazeRing(t, Vector3.zero, 430f, -6f, 40f, new Color(.40f, .18f, .11f, .5f), 4f);
                EnvPolish.HazeRing(t, Vector3.zero, 720f, -12f, 150f, new Color(.42f, .2f, .12f, .9f), 3f);
            }
            CitySkirmish.Spawn(t, spots, 11, 1);
            root.AddComponent<GuanxingView>();
            root.AddComponent<GuanxingParts>();
            return info;
        }

        /// <summary>黄昏: 西边低垂的残阳 + 被战火映红的天际。</summary>
        static void Light(Transform t)
        {
            Scenery.SetupLight(t, new Color(1f, .58f, .34f), 1.25f, new Color(.30f, .22f, .22f), new Color(.36f, .19f, .13f), .0021f, new Color(.16f, .09f, .14f));
            if (Scenery.Sun != null) { Scenery.Sun.color = new Color(1f, .6f, .36f); Scenery.Sun.intensity = 1.2f; Scenery.Sun.transform.rotation = Quaternion.Euler(16, 248, 0); }
            RenderSettings.ambientLight = new Color(.30f, .22f, .22f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogColor = new Color(.36f, .19f, .13f); RenderSettings.fogDensity = .0021f;
            EnvPolish.Sky(new Color(.07f, .05f, .12f), new Color(.38f, .15f, .12f), new Color(.95f, .5f, .24f), .1f);
        }

        // ------------------------------------------------------------ 地面
        static void BuildGround(Transform t)
        {
            const float x0 = -176, x1 = 176, z0 = -166, z1 = 236, step = 4f;
            int nx = Mathf.CeilToInt((x1 - x0) / step) + 1, nz = Mathf.CeilToInt((z1 - z0) / step) + 1;
            var v = new Vector3[nx * nz]; var col = new Color[nx * nz];
            Color court = new Color(.42f, .40f, .37f), court2 = new Color(.36f, .35f, .33f), path = new Color(.56f, .54f, .5f), plaza = new Color(.46f, .43f, .39f), street = new Color(.30f, .28f, .26f), soot = new Color(.17f, .15f, .14f);
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
                {
                    float x = x0 + i * step, z = z0 + j * step; v[j * nx + i] = P(x, 0, z);
                    float n = Mathf.PerlinNoise(x * .05f + 3.3f, z * .05f + 1.7f), n2 = Mathf.PerlinNoise(x * .21f, z * .21f);
                    bool inCourt = x > GuanxingPlan.CX0 && x < GuanxingPlan.CX1 && z > GuanxingPlan.CZ0 && z < GuanxingPlan.CZ1;
                    bool inPlaza = Mathf.Abs(x) < GuanxingPlan.PlazaHX && z >= GuanxingPlan.CZ1 && z < GuanxingPlan.PlazaZ1;
                    Color c = inCourt ? Color.Lerp(court, court2, n2) : inPlaza ? Color.Lerp(plaza, court2, n2 * .6f) : Color.Lerp(street, court2, n2 * .5f);
                    if ((inCourt || inPlaza) && Mathf.Abs(x) < 5 && z > GuanxingPlan.TC.Z) c = Color.Lerp(c, path, .7f);      // 御道
                    c = Color.Lerp(c, soot, Mathf.Clamp01((n - .62f) * 3f) * .8f);      // 战火熏黑
                    c *= .9f + n2 * .14f; c.a = 1; col[j * nx + i] = KitMesh.Linear ? c.linear : c;
                }
            var tris = new int[(nx - 1) * (nz - 1) * 6]; int q = 0;
            for (int j = 0; j + 1 < nz; j++) for (int i = 0; i + 1 < nx; i++)
                { int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1; tris[q++] = a; tris[q++] = c; tris[q++] = b; tris[q++] = b; tris[q++] = c; tris[q++] = d; }
            var m = new Mesh { indexFormat = IndexFormat.UInt32, vertices = v, colors = col, triangles = tris }; m.RecalculateNormals(); m.RecalculateBounds();
            if (m.normals[nx * (nz / 2) + nx / 2].y < 0) { System.Array.Reverse(tris); m.triangles = tris; m.RecalculateNormals(); }
            var g = new GameObject("ground"); g.transform.SetParent(t, false); g.AddComponent<MeshFilter>().sharedMesh = m;
            var mat = Mats.Toon(Color.white, 0f, null, .14f); if (mat.HasProperty("_Flat")) mat.SetFloat("_Flat", 1f);
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------ 静态结构(碰撞盒原样 + 收边)
        static void BoxOf(KitMesh k, BoxCol b, Color c, float grow = 0)
        {
            k.Box(P(b.X, (b.Y0 + b.Y1) * .5f, b.Z), new Vector3(b.HW * 2 + grow, b.Y1 - b.Y0, b.HD * 2 + grow), c, Quaternion.Euler(0, -b.Yaw * Mathf.Rad2Deg, 0));
        }

        static void BuildStatic(Transform t, List<Structure> plan)
        {
            var k = new KitMesh();
            foreach (var s in plan)
            {
                if (IsDynamic(s) || IsPart(s)) continue; string n = s.Name ?? "";      // 院墙段、楼墙段、窗棂: GuanxingParts 逐件画
                if (n == "门楼")
                {
                    foreach (var b in s.Boxes) BoxOf(k, b, RedWall);
                    // 门楼: 墙顶上的一间重檐小楼
                    float y0 = GuanxingPlan.CWallH, z = GuanxingPlan.CZ1;
                    k.Box(P(0, y0 + .25f, z), new Vector3(15f, .5f, 5f), Marble);
                    foreach (var x in new[] { -6.5f, -2.2f, 2.2f, 6.5f }) foreach (var dz in new[] { -1.9f, 1.9f }) k.Prism(P(x, y0 + .5f, z + dz), .28f, .26f, 3.6f, 8, Timber);
                    k.Box(P(0, y0 + 4.1f, z), new Vector3(14f, .5f, 4.4f), Timber);
                    k.Roof(P(0, y0 + 4.3f, z), 9.2f, 4.2f, 2.6f, RoofStyle.HipGable, Tile, TileGold, Under, .5f);
                }
                else if (n.StartsWith("楼板") || n == "观星台")
                {
                    bool top = n == "观星台";
                    foreach (var b in s.Boxes) { BoxOf(k, b, top ? Marble : Floor); k.Box(P(b.X, b.Y0 - .15f, b.Z), new Vector3(b.HW * 2, .3f, b.HD * 2), Under); }
                }
                else if (n == "台沿")
                {
                    foreach (var b in s.Boxes)
                    {
                        BoxOf(k, b, Marble);
                        bool alongX = b.HW > b.HD; float len = alongX ? b.HW : b.HD;
                        for (float u = -len; u <= len + .01f; u += 3f) k.Box(P(alongX ? b.X + u : b.X, b.Y1 + .25f, alongX ? b.Z : b.Z + u), new Vector3(.5f, .5f, .5f), Marble);      // 望柱头
                    }
                }
                else foreach (var b in s.Boxes) BoxOf(k, b, Brick);
            }
            k.Build("guanxing_static", t, TownKit.Body, TownKit.Warm);
        }

        /// <summary>楼身装饰(无碰撞): 每层腰檐、檐下斗拱带、檐角灯笼、天井栏杆、观星台四角铜鹤、门匾底板。</summary>
        static void BuildTowerDressing(Transform t)
        {
            var k = new KitMesh(); float tx = GuanxingPlan.TC.X, tz = GuanxingPlan.TC.Z, th = GuanxingPlan.TH, sh = GuanxingPlan.SH;
            for (int st = 1; st <= GuanxingPlan.Storeys; st++)
            {
                float y = st * sh;
                // 腰檐: 外伸 4.5 米的一圈檐(最上一层是观星台, 只做一圈短檐托住台沿)
                float out1 = st < GuanxingPlan.Storeys ? 4.6f : 2.2f;
                k.Roof(P(tx, y - 1.9f, tz), th + out1, th + out1, st < GuanxingPlan.Storeys ? 12f : 6f, RoofStyle.Hip, Tile, TileGold, Under, .55f, null, out1 + .2f);
                // 檐下斗拱带
                foreach (var (sx, sz, w, d) in new[] { (0f, th + .5f, th * 2 + 1f, .9f), (0f, -th - .5f, th * 2 + 1f, .9f), (th + .5f, 0f, .9f, th * 2 + 1f), (-th - .5f, 0f, .9f, th * 2 + 1f) })
                    k.Box(P(tx + sx, y - 1.1f, tz + sz), new Vector3(w, .7f, d), Timber);
                // 檐角灯笼
                k.Sub = 1;
                foreach (var (sx, sz) in new[] { (1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f) })
                    k.Prism(P(tx + sx * (th + out1 - .6f), y - 3.1f, tz + sz * (th + out1 - .6f)), .35f, .35f, .8f, 8, new Color(1f, .55f, .25f));
                k.Sub = 0;
                // 天井栏杆(朱漆)
                if (st < GuanxingPlan.Storeys)
                {
                    float a = GuanxingPlan.AH + .15f;
                    foreach (var (sx, sz, w, d) in new[] { (0f, a, a * 2, .2f), (0f, -a, a * 2, .2f), (a, 0f, .2f, a * 2), (-a, 0f, .2f, a * 2) })
                    { k.Box(P(tx + sx, y + 1f, tz + sz), new Vector3(w, .14f, d), Timber); for (float u = -a; u <= a; u += 2f) k.Box(P(tx + (w > 1 ? u : sx), y + .5f, tz + (w > 1 ? sz : u)), new Vector3(.14f, 1f, .14f), Timber); }
                }
            }
            // 一层楼门门罩 + 匾
            float dz = tz + th + .9f;
            k.Box(P(tx, GuanxingPlan.DoorH + .5f, dz), new Vector3(GuanxingPlan.DoorW + 2.4f, .6f, 1.4f), Timber);
            k.Box(P(tx, GuanxingPlan.DoorH + 1.7f, dz - .1f), new Vector3(5.2f, 1.6f, .2f), Ink);
            k.Box(P(tx, GuanxingPlan.DoorH + 1.7f, dz), new Vector3(5.6f, 2f, .1f), TileGold);
            // 观星台四角铜鹤座 + 日晷
            float ys = GuanxingPlan.SummitY;
            foreach (var (sx, sz) in new[] { (1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f) })
            {
                var c = P(tx + sx * (th - 3f), ys, tz + sz * (th - 3f));
                k.Prism(c, .9f, .8f, .6f, 8, Marble); k.Prism(c + Vector3.up * .6f, .18f, .14f, 1.6f, 6, Bronze);
                k.Ellipsoid(c + Vector3.up * 2.4f, new Vector3(.4f, .45f, .7f), Bronze); k.Beam(c + Vector3.up * 2.6f, c + new Vector3(0, 3.6f, .5f), .12f, .12f, Bronze);
            }
            k.Prism(P(tx + 14, ys, tz + 14), 1.6f, 1.5f, .9f, 12, Marble); k.Disc(P(tx + 14, ys + 1.2f, tz + 14), 1.4f, 1.4f, .15f, Marble);
            k.Build("guanxing_dressing", t, TownKit.Body, TownKit.Warm);
        }

        /// <summary>外院 / 广场的零碎: 门前石狮、御道灯杆、倒伏的禁军旗、魔教黑旗、兵器架、散落的箭。</summary>
        static void BuildCourtDressing(Transform t)
        {
            var k = new KitMesh(); var rnd = new System.Random(66); float R() => (float)rnd.NextDouble();
            // 门前石狮
            foreach (var sx in new[] { -9f, 9f })
            {
                var c = P(sx, 0, GuanxingPlan.CZ1 + 6);
                k.Box(c + Vector3.up * .5f, new Vector3(2.2f, 1f, 2.6f), Marble); k.Ellipsoid(c + new Vector3(0, 1.9f, 0), new Vector3(.8f, 1f, 1.1f), Marble); k.Ellipsoid(c + new Vector3(0, 3f, -.4f), new Vector3(.6f, .6f, .6f), Marble);
            }
            // 御道两侧灯杆(广场)
            k.Sub = 0;
            for (float z = 72; z < 144; z += 14)
                foreach (var sx in new[] { -12f, 12f })
                {
                    var c = P(sx, 0, z); k.Prism(c, .25f, .2f, 4.2f, 6, Ink); k.Box(c + Vector3.up * 4.3f, new Vector3(1.2f, .15f, .15f), Ink);
                    k.Sub = 1; k.Prism(c + new Vector3(.5f, 3.4f, 0), .25f, .25f, .7f, 6, new Color(1f, .6f, .3f)); k.Sub = 0;
                }
            // 院墙上魔教黑旗(南墙内侧)
            foreach (var x in new[] { -60f, -33f, -21f, 21f, 33f, 60f })
            {
                var c = P(x, GuanxingPlan.CWallH, GuanxingPlan.CZ1 - 1.2f);
                k.Prism(c, .08f, .07f, 5f, 5, Ink); k.Box(c + new Vector3(.7f, 4.1f, 0), new Vector3(1.4f, 1.8f, .04f), new Color(.08f, .06f, .07f)); k.Box(c + new Vector3(.7f, 4.1f, .03f), new Vector3(.7f, .7f, .03f), new Color(.5f, .07f, .06f));
            }
            // 外院: 兵器架、箭靶、倒伏的禁军旗、散箭
            foreach (var (x, z) in new[] { (-34f, 44f), (34f, 44f), (-60f, -20f), (62f, -30f) })
            {
                var c = P(x, 0, z); k.Box(c + new Vector3(0, 1f, 0), new Vector3(2.6f, .12f, .3f), Timber); k.Box(c + new Vector3(-1.2f, .6f, 0), new Vector3(.15f, 1.2f, .3f), Timber); k.Box(c + new Vector3(1.2f, .6f, 0), new Vector3(.15f, 1.2f, .3f), Timber);
                for (int i = 0; i < 5; i++) k.Beam(c + new Vector3(-1f + i * .5f, 0, .1f), c + new Vector3(-1f + i * .5f + .1f, 2.4f, -.1f), .05f, .05f, new Color(.4f, .3f, .2f));
            }
            for (int i = 0; i < 9; i++)
            {
                float x = -70 + R() * 140, z = GuanxingPlan.CZ0 + 8 + R() * 110; if (Mathf.Abs(x) < 34 && z < 14 && z > -54) continue;
                var c = P(x, .1f, z); float a = R() * 360;
                k.Beam(c, c + Quaternion.Euler(0, a, 0) * new Vector3(0, .1f, 4.2f), .1f, .1f, new Color(.32f, .24f, .16f));
                k.Box(c + Quaternion.Euler(0, a, 0) * new Vector3(.5f, .05f, 3.4f), new Vector3(1.1f, .04f, .8f), new Color(.62f, .5f, .2f), Quaternion.Euler(0, a, 0));      // 禁军黄旗
            }
            for (int i = 0; i < 60; i++)
            {
                float x = -24 + R() * 48, z = 30 + R() * 40; var c = P(x, .05f, z); float a = R() * 360;
                k.Beam(c, c + Quaternion.Euler(0, a, 0) * new Vector3(0, .25f, .8f), .03f, .03f, new Color(.35f, .27f, .18f));
            }
            k.Build("guanxing_props", t, TownKit.Body, TownKit.Warm);
        }

        /// <summary>禁军与魔教拼杀的布景点位(Unity 坐标): 广场两翼外、院墙外的街口、南面远处的御街。</summary>
        public static List<Vector3> SkirmishSpots()
        {
            var core = new[] { (-112f, 120f), (112f, 118f), (-120f, 40f), (124f, 30f), (-118f, -50f), (120f, -70f), (-70f, 196f), (74f, 200f), (0f, 214f), (-46f, -118f), (52f, -120f), (-150f, 160f), (150f, 170f) };
            var L = new List<Vector3>(); foreach (var (x, z) in core) L.Add(P(x, 0, z)); return L;
        }
    }
}
