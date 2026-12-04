using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 建筑外观工具箱(废城、灵光寺共用): 按 Structure.Kind 画低模古建, 三态(完好/半毁/倒塌), 外观与 BuildingShell 碰撞外壳一致
    /// (墙厚 .5、门洞 DoorW、门高 min(2.8,h-.4)、层高 3.6、楼板留左后角楼梯井、屋顶在 h 之上 RoofH 高)。
    /// 每座建筑 = 一个顶点色合并网格(两个共享材质) + 少量发光片 + 匾额文字。
    /// 局部坐标: 建筑中心为原点, Unity 局部 -z 是正面(Core 的 +lz)。
    /// </summary>
    public static partial class TownKit
    {
        // ================================================================ 注册表 / 场景语境
        class Entry { public GameObject Go; public StructState Shown; public bool Temple, Palace; }
        static readonly Dictionary<int, Entry> _views = new Dictionary<int, Entry>();
        /// <summary>Build 时的语境: true = 灵光寺(朱墙红柱、僧寮), false = 凡人废城。</summary>
        public static bool TempleContext;
        /// <summary>古修洞府语境(在 TempleContext 之上): 朱墙金柱金瓦、汉白玉台基。Reset 时清零, 由场景在 Reset 后打开。</summary>
        public static bool PalaceContext;
        /// <summary>结构名 → 匾额文字(如 "山门" → "灵光寺")。</summary>
        public static readonly Dictionary<string, string> Plaques = new Dictionary<string, string>();
        /// <summary>匾额/招牌上是否写字(建筑名)。默认不写: 平时不显示建筑名, 被打中时由 Hud 弹出名字 + 耐久条。</summary>
        public static bool SignText = false;
        public static Transform SceneRoot;

        /// <summary>新场景开始前调用: 清空注册表, 设置语境与特效父节点。</summary>
        public static void Reset(Transform root, bool temple)
        {
            _views.Clear(); Plaques.Clear(); SceneRoot = root; TempleContext = temple; PalaceContext = false;
        }
        public static GameObject ViewOf(int id) { Entry e; return _views.TryGetValue(id, out e) ? e.Go : null; }

        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, -z); }
        /// <summary>Core 局部(lx, y, lz) → Unity 局部。</summary>
        static Vector3 L(float lx, float y, float lz) { return new Vector3(lx, y, -lz); }

        // ================================================================ 共享材质
        static Material _body, _warm, _glow, _water;
        public static Material Body { get { if (_body == null) { _body = Mats.Toon(Color.white, .32f, null, .22f); Shade(_body); } return _body; } }
        public static Material Warm { get { if (_warm == null) { _warm = Mats.Toon(Color.white, 0f, new Color(1.25f, .6f, .22f), 0f); Shade(_warm); } return _warm; } }
        /// <summary>加色发光(颜色在顶点色里)。</summary>
        public static Material GlowMat { get { if (_glow == null) { _glow = Mats.Glow(Color.white, 1.7f); _glow.enableInstancing = true; } return _glow; } }
        public static Material WaterMat { get { if (_water == null) { _water = Mats.Toon(new Color(.07f, .15f, .19f), 0f, new Color(.012f, .03f, .045f), .9f); _water.enableInstancing = true; } return _water; } }
        static void Shade(Material m) { if (m == null) return; m.enableInstancing = true; if (m.HasProperty("_ShadeColor")) m.SetColor("_ShadeColor", new Color(.34f, .4f, .56f)); }

        static readonly Dictionary<int, Mesh> _glowMeshes = new Dictionary<int, Mesh>();
        /// <summary>十字交叉的软光片(四面), 顶点色带色调。</summary>
        static Mesh GlowMesh(Color c)
        {
            int key = ((int)(c.r * 15) << 12) | ((int)(c.g * 15) << 8) | ((int)(c.b * 15) << 4) | (int)(Mathf.Clamp01(c.a) * 15);
            Mesh m; if (_glowMeshes.TryGetValue(key, out m) && m != null) return m;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); var col = new List<Color>();
            for (int q = 0; q < 4; q++)
            {
                Quaternion r = q < 3 ? Quaternion.Euler(0, q * 60, 0) : Quaternion.Euler(90, 0, 0); int b = v.Count;
                v.Add(r * new Vector3(-.5f, -.5f, 0)); v.Add(r * new Vector3(.5f, -.5f, 0)); v.Add(r * new Vector3(.5f, .5f, 0)); v.Add(r * new Vector3(-.5f, .5f, 0));
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                for (int k = 0; k < 4; k++) col.Add(c);
                tri.Add(b); tri.Add(b + 2); tri.Add(b + 1); tri.Add(b); tri.Add(b + 3); tri.Add(b + 2);
            }
            m = new Mesh { name = "kitGlow" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(col); m.SetTriangles(tri, 0); m.RecalculateBounds();
            _glowMeshes[key] = m; return m;
        }
        // 静态光晕累加器: Fill 期间, 挂在当前建筑上的不闪光晕合并进一个网格(每座建筑第 3 个 draw call)。
        static Transform _glowT; static readonly List<Vector3> _gv = new List<Vector3>(); static readonly List<Vector2> _guv = new List<Vector2>(); static readonly List<Color> _gc = new List<Color>(); static readonly List<int> _gi = new List<int>();
        static void GlowAcc(Vector3 p, float size, Color c)
        {
            for (int q = 0; q < 4; q++)
            {
                Quaternion r = q < 3 ? Quaternion.Euler(0, q * 60, 0) : Quaternion.Euler(90, 0, 0); int b = _gv.Count;
                _gv.Add(p + r * new Vector3(-.5f, -.5f, 0) * size); _gv.Add(p + r * new Vector3(.5f, -.5f, 0) * size); _gv.Add(p + r * new Vector3(.5f, .5f, 0) * size); _gv.Add(p + r * new Vector3(-.5f, .5f, 0) * size);
                _guv.Add(new Vector2(0, 0)); _guv.Add(new Vector2(1, 0)); _guv.Add(new Vector2(1, 1)); _guv.Add(new Vector2(0, 1));
                for (int k = 0; k < 4; k++) _gc.Add(c);
                _gi.Add(b); _gi.Add(b + 2); _gi.Add(b + 1); _gi.Add(b); _gi.Add(b + 3); _gi.Add(b + 2);
            }
        }
        static void GlowFlush(Transform t)
        {
            if (_gv.Count > 0 && t != null)
            {
                var m = new Mesh { name = "kit_glow" }; if (_gv.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(_gv); m.SetUVs(0, _guv); m.SetColors(_gc); m.SetTriangles(_gi, 0); m.RecalculateBounds();
                var g = new GameObject("glows"); g.transform.SetParent(t, false); g.AddComponent<MeshFilter>().sharedMesh = m;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = GlowMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
            _gv.Clear(); _guv.Clear(); _gc.Clear(); _gi.Clear();
        }
        /// <summary>场景装饰用: 在 t 下累加不闪的光晕, GlowBatchEnd 时合并成一个网格。</summary>
        public static void GlowBatchBegin(Transform t) { GlowFlush(null); _glowT = t; }
        public static void GlowBatchEnd() { GlowFlush(_glowT); _glowT = null; }
        public static GameObject Glow(Transform parent, Vector3 localPos, float size, Color c, bool flicker = false)
        {
            if (!flicker && parent != null && parent == _glowT) { GlowAcc(localPos, size, c); return null; }
            var g = new GameObject("glow"); g.transform.SetParent(parent, false); g.transform.localPosition = localPos; g.transform.localScale = Vector3.one * size;
            g.AddComponent<MeshFilter>().sharedMesh = GlowMesh(c); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = GlowMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (flicker) g.AddComponent<KitFlicker>();
            return g;
        }

        // ================================================================ 构建 / 刷新
        static readonly KitMesh _km = new KitMesh();

        /// <summary>按 s.Kind / s.State 画一座结构, 返回其根物体(已登记, 供 Refresh 使用)。</summary>
        public static GameObject Build(Structure s, Transform parent)
        {
            var go = new GameObject((string.IsNullOrEmpty(s.Name) ? s.Kind.ToString() : s.Name) + "_" + s.Id); go.transform.SetParent(parent, false);
            go.transform.localPosition = P(s.X, 0, s.Z); go.transform.localRotation = Quaternion.Euler(0, -s.Yaw * Mathf.Rad2Deg, 0);
            _views[s.Id] = new Entry { Go = go, Shown = s.State, Temple = TempleContext, Palace = PalaceContext };
            Fill(s, go.transform, TempleContext);
            return go;
        }

        static void Fill(Structure s, Transform t, bool temple)
        {
            var c = new Ctx(s, t, temple, _km); _km.Clear(); _glowT = t; GlowFlush(null);
            try { Draw(c); }
            catch (Exception ex) { Debug.LogWarning("[TownKit] " + s.Kind + " " + s.Name + ": " + ex.Message); }
            _km.Build("body", t, Body, Warm); _km.Clear(); GlowFlush(t); _glowT = null;
        }

        /// <summary>按 Id 找到已登记的外观并刷新(Ev.OnStructureChanged 用)。</summary>
        public static void Refresh(Structure s) { if (s == null) return; Entry e; if (_views.TryGetValue(s.Id, out e) && e.Go != null) Refresh(s, e.Go); }

        /// <summary>状态变化: 重建外观; 变半毁/倒塌时播放尘土与碎块(倒塌时旧外观下沉消失)。</summary>
        public static void Refresh(Structure s, GameObject go)
        {
            if (s == null || go == null) return;
            Entry e; _views.TryGetValue(s.Id, out e);
            bool temple = e != null ? e.Temple : TempleContext; var prev = e != null ? e.Shown : StructState.Intact;
            if (e == null) _views[s.Id] = e = new Entry { Go = go, Temple = temple, Palace = PalaceContext }; e.Shown = s.State;
            var t = go.transform;
            if (Application.isPlaying && s.State == StructState.Destroyed && prev != StructState.Destroyed && t.childCount > 0)
            {
                var sink = new GameObject("collapse_" + s.Id); sink.transform.SetParent(t.parent, false); sink.transform.localPosition = t.localPosition; sink.transform.localRotation = t.localRotation;
                while (t.childCount > 0) t.GetChild(0).SetParent(sink.transform, false);
                var k = sink.AddComponent<KitSink>(); k.Depth = Mathf.Max(2f, s.H * .85f); k.Seed = s.Id;
            }
            else ClearChildren(t);
            bool pc = PalaceContext; if (e != null) PalaceContext = e.Palace;      // 皇城: 宫城与外城共用一张注册表, 刷新时按建造时的语境配色
            Fill(s, t, temple); PalaceContext = pc;
            if (s.State != prev && s.State != StructState.Intact) Collapse(s, go, s.State == StructState.Destroyed);
        }

        public static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Kill(t.GetChild(i).gameObject);
        }
        public static void Kill(GameObject g)
        {
            if (g == null) return;
            foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("kit_")) { var m = mf.sharedMesh; mf.sharedMesh = null; if (Application.isPlaying) UnityEngine.Object.Destroy(m); else UnityEngine.Object.DestroyImmediate(m); }
            if (Application.isPlaying) UnityEngine.Object.Destroy(g); else UnityEngine.Object.DestroyImmediate(g);
        }

        // ================================================================ 绘制上下文
        class Rect2 { public float X0, Z0, X1, Z1; public int F; }
        class Ctx
        {
            public Structure S; public Transform T; public bool Temple; public KitMesh K;
            public System.Random R;   // 随状态变化(破洞、瓦砾)
            public System.Random RV;  // 只随 Seed/Variant(颜色、招牌、窗型)
            public bool Dmg;
            // 屋内布置用
            public Spec Sp; public float Hw, Hd; public readonly List<Rect2> Used = new List<Rect2>();
            public Ctx(Structure s, Transform t, bool temple, KitMesh k)
            {
                S = s; T = t; Temple = temple; K = k; Dmg = s.State == StructState.Damaged;
                int seed = s.Seed ^ (s.Variant * 7919) ^ (s.Id * 104729);
                RV = new System.Random(seed); R = new System.Random(seed ^ ((int)s.State * 15485863 + 7));
            }
            public float F(float a, float b) { return a + (float)R.NextDouble() * (b - a); }
            public float FV(float a, float b) { return a + (float)RV.NextDouble() * (b - a); }
            public T2 Pick<T2>(T2[] arr) { return arr[RV.Next(arr.Length)]; }
        }

        class Spec
        {
            public float W, D, H; public int Floors = 1; public float DoorW = 2.2f; public bool Back; public float RoofH = 1.6f; public bool Closed;
            public RoofStyle RS = RoofStyle.Gable; public bool DoubleEave; public float Upturn; public float Overhang = .8f;
            public bool Columns, Brackets, WaistEaves, Balcony, ShopFront, Lanterns, PlaqueUnderEave, MasonryBase, NoRoof;
            public Color Wall, Plinth, Beam, Col, Frame, Roof, Ridge, Under, Floor, Gable;
            public float Lit = .12f; public string Plaque;
        }

        // ================================================================ 调色板
        static Color Cl(float r, float g, float b) { return new Color(r, g, b, 1); }
        static Color Mul(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, 1); }
        static readonly Color[] RoofsTown = { Cl(.23f, .26f, .29f), Cl(.19f, .22f, .25f), Cl(.26f, .27f, .29f), Cl(.21f, .25f, .27f) };
        static readonly Color[] WallsWhite = { Cl(.76f, .74f, .68f), Cl(.70f, .69f, .65f), Cl(.72f, .68f, .6f) };
        static readonly Color[] WallsEarth = { Cl(.55f, .44f, .32f), Cl(.5f, .41f, .31f), Cl(.58f, .48f, .35f) };
        static readonly Color Plinth0 = Cl(.34f, .34f, .36f), BeamWood = Cl(.27f, .18f, .13f), FrameWood = Cl(.33f, .21f, .14f), ColBrown = Cl(.36f, .22f, .14f), ColRed = Cl(.52f, .13f, .1f);
        static readonly Color Ridge0 = Cl(.13f, .15f, .17f), Under0 = Cl(.2f, .14f, .1f), FloorWood = Cl(.36f, .27f, .19f), FloorStone = Cl(.38f, .37f, .36f), FloorEarth = Cl(.31f, .26f, .21f);
        static readonly Color TRed0 = Cl(.56f, .2f, .14f), TCol0 = Cl(.6f, .14f, .1f), TFrame0 = Cl(.5f, .16f, .11f), TBeam0 = Cl(.16f, .3f, .32f), TRoof0 = Cl(.2f, .25f, .29f), TPlinth0 = Cl(.44f, .43f, .44f);
        // 古修洞府: 朱红墙、朱漆柱、金框、青绿彩画梁、琉璃金瓦、汉白玉台基
        static readonly Color PRed = Cl(.66f, .16f, .1f), PCol = Cl(.72f, .13f, .08f), PFrame = Cl(.82f, .6f, .22f), PBeam = Cl(.1f, .38f, .34f), PRoof = Cl(.9f, .66f, .2f), PPlinth = Cl(.84f, .82f, .76f);
        static Color TRed => PalaceContext ? PRed : TRed0; static Color TCol => PalaceContext ? PCol : TCol0; static Color TFrame => PalaceContext ? PFrame : TFrame0;
        static Color TBeam => PalaceContext ? PBeam : TBeam0; static Color TRoof => PalaceContext ? PRoof : TRoof0; static Color TPlinth => PalaceContext ? PPlinth : TPlinth0;
        static readonly Color Gold = Cl(.86f, .66f, .26f), GoldDark = Cl(.62f, .44f, .16f), Brick = Cl(.38f, .38f, .4f), Thatch = Cl(.42f, .35f, .22f), Plank = Cl(.38f, .27f, .18f);
        static readonly Color Lacquer = Cl(.07f, .08f, .13f), Cloth = Cl(.55f, .5f, .4f);

        static bool IsCjk(string s) { if (string.IsNullOrEmpty(s)) return false; foreach (char ch in s) if (ch >= 0x4e00 && ch <= 0x9fff) return true; return false; }
        static readonly HashSet<string> Generic = new HashSet<string> { "民居", "四合院", "商铺", "酒楼", "茶楼", "客栈", "县衙", "寺庙", "宝塔", "钟楼", "鼓楼", "仓廒", "马厩", "铁匠铺", "作坊", "土地庙", "祠堂", "货栈", "农舍", "凉亭", "驿亭", "牌坊", "石桥", "水井", "城墙", "城门", "角楼", "摊位", "树", "正房", "厢房", "倒座房", "僧寮", "门楼" };
        /// <summary>匾额/招牌文字: 字典覆盖 → 有意义的中文名 → 按种子从列表里挑。</summary>
        static string Title(Ctx c, string[] fallback)
        {
            string t; if (Plaques.TryGetValue(c.S.Name ?? "", out t)) return t;
            var n = Short(c.S.Name); var pre = Prefix(c.S.Name);
            if ((n == "山门" || n == "大门") && IsCjk(pre)) return pre;
            if (IsCjk(n) && n.Length <= 6 && !Generic.Contains(n)) return n;
            return fallback == null ? null : c.Pick(fallback);
        }
        /// <summary>"商铺·布庄" → "布庄"。</summary>
        static string Short(string n) { if (string.IsNullOrEmpty(n)) return ""; int i = n.LastIndexOf('·'); return i >= 0 ? n.Substring(i + 1) : n; }
        static string Prefix(string n) { if (string.IsNullOrEmpty(n)) return ""; int i = n.IndexOf('·'); return i > 0 ? n.Substring(0, i) : ""; }
        static readonly string[] ShopNames = { "米铺", "布庄", "茶庄", "药铺", "当铺", "油坊", "杂货", "绸缎庄", "酱园", "香烛铺", "粮行", "南货" };
        static readonly string[] InnNames = { "悦来客栈", "同福客栈", "平安客栈", "福来客栈" };
        static readonly string[] RestNames = { "醉仙楼", "望江楼", "太白居", "聚福楼", "得月楼", "迎宾楼" };
        static readonly string[] HallNames = { "陈氏宗祠", "李氏宗祠", "王氏宗祠", "张氏宗祠" };
        static readonly string[] ArchNames = { "节孝流芳", "乐善好施", "德被乡邻", "清风两袖", "圣旨" };

        // ================================================================ 分派
        static void Draw(Ctx c)
        {
            var s = c.S; var k = c.K;
            if (s.State == StructState.Destroyed) { Destroyed(c); return; }
            if (!c.Temple && c.Dmg) k.Soot = .35f;
            switch (s.Kind)
            {
                case StructureKind.Statue: StatueKind(c); return;
                case StructureKind.Lamp: LampKind(c); return;
                case StructureKind.Tree: TreeKind(c); return;
                case StructureKind.Well: WellKind(c); return;
                case StructureKind.Stall: StallKind(c); return;
                case StructureKind.Bridge: BridgeKind(c); return;
                case StructureKind.Archway: ArchwayKind(c); return;
                case StructureKind.Rubble: Rubble(c, Mathf.Max(.6f, s.W * .5f), Mathf.Max(.6f, s.D * .5f), Mathf.Clamp(s.H, .6f, 1.4f)); return;
                case StructureKind.Stairs: BoxesKind(c, TPlinth); return;
                case StructureKind.Pagoda: PagodaKind(c); return;
                case StructureKind.Gate: GateKind(c); return;
                case StructureKind.CornerTower: CornerTowerKind(c); return;
                case StructureKind.Wall: if (!s.Hollow) { WallKind(c); return; } break;
                case StructureKind.BellTower: if (LiftedKind(c)) return; break;
                case StructureKind.Pavilion: if (!s.Hollow) { PavilionKind(c); return; } break;
                case StructureKind.Shrine: if (!s.Hollow && (s.Name.Contains("香炉") || s.Name.Contains("塔") || s.Name.Contains("炉") || s.Name.Contains("坟"))) { ShrineSolid(c); return; } break;
                case StructureKind.Yamen: if (!s.Hollow && s.Name.Contains("照壁")) { ScreenWall(c); return; } break;
            }
            if (!s.Hollow && (s.Name ?? "").Contains("墙")) { WallKind(c); return; }
            if (!s.Hollow && s.Boxes.Count > 1) { Compound(c); return; }
            var sp = StyleFor(c); Hall(c, sp); Furnish(c, sp); Extras(c, sp);
        }

        // ================================================================ 风格
        static Spec StyleFor(Ctx c)
        {
            var s = c.S; var sp = new Spec();
            sp.W = Mathf.Max(2.5f, s.W); sp.D = Mathf.Max(2.5f, s.D); sp.H = Mathf.Max(2.6f, s.H);
            sp.Floors = Mathf.Max(1, s.Floors); sp.DoorW = Mathf.Clamp(s.DoorW, .8f, sp.W - 1.2f); sp.Back = s.BackDoor; sp.RoofH = s.RoofH > .2f ? s.RoofH : 1.6f;
            sp.Closed = !s.Hollow;
            if (sp.Closed)
            {   // 实心旧数据: 整体高度含屋顶, 按比例拆成墙 + 屋顶
                sp.RoofH = Mathf.Clamp(s.H * .3f, 1.2f, 4f); sp.H = Mathf.Max(2.6f, s.H - sp.RoofH); sp.Floors = Mathf.Max(1, Mathf.FloorToInt(sp.H / 3.4f));
                sp.DoorW = Mathf.Clamp(sp.W * .28f, 1.2f, 3f);
            }
            sp.Wall = c.Pick(WallsWhite); sp.Plinth = Plinth0; sp.Beam = BeamWood; sp.Col = ColBrown; sp.Frame = FrameWood; sp.Roof = c.Pick(RoofsTown);
            sp.Ridge = Ridge0; sp.Under = Under0; sp.Floor = FloorEarth; sp.Gable = sp.Wall; sp.Overhang = .8f; sp.Lit = .12f;
            switch (s.Kind)
            {
                case StructureKind.Dwelling:
                    if (c.RV.Next(3) == 0) sp.Wall = c.Pick(WallsEarth); sp.Gable = sp.Wall; sp.Floor = c.RV.Next(2) == 0 ? FloorEarth : FloorWood; break;
                case StructureKind.Farmhouse:
                    sp.Wall = c.Pick(WallsEarth); sp.Gable = sp.Wall; sp.Roof = Mul(Thatch, c.FV(.85f, 1.1f)); sp.Ridge = Cl(.3f, .25f, .16f); sp.Overhang = 1f; break;
                case StructureKind.CourtyardHouse:
                    sp.Columns = true; sp.Floor = FloorWood; sp.Lit = .18f; break;
                case StructureKind.Shop:
                    sp.ShopFront = true; sp.Columns = true; sp.Floor = FloorWood; if (c.RV.Next(3) == 0) { sp.Wall = Plank; sp.Gable = Plank; } sp.Lit = .2f; sp.Plaque = Title(c, ShopNames); break;
                case StructureKind.Restaurant:
                    sp.Wall = Cl(.78f, .75f, .68f); sp.Col = ColRed; sp.Frame = Cl(.45f, .15f, .1f); sp.RS = RoofStyle.HipGable; sp.Upturn = .75f; sp.WaistEaves = true; sp.Lanterns = true;
                    sp.Columns = true; sp.Brackets = true; sp.Floor = FloorWood; sp.Lit = .4f; sp.Plaque = Title(c, RestNames); sp.Gable = Cl(.45f, .15f, .1f); break;
                case StructureKind.Inn:
                    sp.Wall = Cl(.76f, .73f, .66f); sp.Col = ColRed; sp.Frame = Cl(.42f, .16f, .1f); sp.RS = RoofStyle.HipGable; sp.Upturn = .6f; sp.Balcony = true; sp.Overhang = 1.4f;
                    sp.Lanterns = true; sp.Columns = true; sp.Floor = FloorWood; sp.Lit = .4f; sp.Plaque = Title(c, InnNames); sp.Gable = Cl(.42f, .16f, .1f); break;
                case StructureKind.Yamen:
                    sp.Wall = Cl(.55f, .2f, .15f); sp.Col = ColRed; sp.Frame = TFrame; sp.RS = RoofStyle.HipGable; sp.Upturn = .55f; sp.Columns = true; sp.Brackets = true; sp.Floor = FloorStone;
                    sp.Plaque = Title(c, new[] { "县衙" }); sp.Gable = TFrame; sp.Lanterns = true;
                    if (s.Name.Contains("吏舍")) { sp.Plaque = null; sp.Lanterns = false; sp.Brackets = false; sp.RS = RoofStyle.Gable; sp.Wall = c.Pick(WallsWhite); sp.Gable = sp.Wall; }
                    break;
                case StructureKind.Temple:
                    sp.Wall = TRed; sp.Col = TCol; sp.Frame = TFrame; sp.Beam = TBeam; sp.RS = RoofStyle.HipGable; sp.Upturn = .9f; sp.Columns = true; sp.Brackets = true; sp.Floor = FloorStone;
                    sp.Plinth = TPlinth; sp.Roof = TRoof; sp.Gable = TFrame; sp.Lanterns = true; sp.PlaqueUnderEave = true; sp.Lit = .5f; sp.Overhang = 1.2f;
                    sp.Plaque = Title(c, new[] { "大雄宝殿" });
                    if (s.Name.Contains("大雄") || (s.W >= 26 && s.D >= 16)) { sp.DoubleEave = true; sp.RS = RoofStyle.Hip; sp.Overhang = s.W >= 26 ? 1.6f : 1.2f; }
                    if (s.Name.Contains("山门")) { sp.Overhang = .9f; sp.PlaqueUnderEave = false; }
                    if (sp.Floors > 1) sp.WaistEaves = true;
                    break;
                case StructureKind.BellTower:
                    sp.Wall = c.Temple ? TRed : Brick; sp.Col = ColRed; sp.Frame = TFrame; sp.Beam = TBeam; sp.RS = Mathf.Abs(sp.W - sp.D) < 1 ? RoofStyle.Pyramid : RoofStyle.HipGable; sp.Upturn = .9f;
                    sp.Columns = true; sp.Brackets = true; sp.WaistEaves = sp.Floors > 1; sp.Floor = FloorStone; sp.Plinth = TPlinth; sp.Lanterns = true; sp.Lit = .3f; sp.Overhang = 1.1f;
                    sp.Plaque = IsCjk(s.Name) ? s.Name : "鼓楼"; sp.PlaqueUnderEave = true; sp.Gable = TFrame; sp.MasonryBase = !c.Temple; break;
                case StructureKind.Granary:
                    sp.Wall = c.Pick(WallsEarth); sp.RS = RoofStyle.Hip; sp.Upturn = .15f; sp.Floor = FloorWood; sp.Lit = 0; sp.Gable = sp.Wall; break;
                case StructureKind.Stable:
                    sp.Wall = Plank; sp.Gable = Plank; sp.Floor = FloorEarth; sp.Lit = 0; sp.Columns = true; break;
                case StructureKind.Smithy:
                    sp.Wall = Cl(.42f, .38f, .35f); sp.Gable = sp.Wall; sp.Floor = FloorEarth; sp.Lit = 0; break;
                case StructureKind.Workshop:
                    sp.Wall = c.RV.Next(2) == 0 ? Plank : c.Pick(WallsEarth); sp.Gable = sp.Wall; sp.Floor = FloorEarth; sp.Lit = .1f; break;
                case StructureKind.Warehouse:
                    sp.Wall = c.RV.Next(2) == 0 ? Plank : Brick; sp.Gable = sp.Wall; sp.Floor = FloorWood; sp.Lit = 0; sp.Columns = true; break;
                case StructureKind.Shrine:
                    sp.Wall = TRed; sp.Col = TCol; sp.Frame = TFrame; sp.RS = RoofStyle.HipGable; sp.Upturn = .8f; sp.Columns = true; sp.Floor = FloorStone; sp.Lit = .6f;
                    sp.Plaque = Title(c, new[] { "土地庙" }); sp.Gable = TFrame; break;
                case StructureKind.AncestralHall:
                    sp.Wall = Cl(.8f, .78f, .72f); sp.Col = Cl(.3f, .1f, .08f); sp.Frame = Cl(.28f, .12f, .09f); sp.RS = RoofStyle.HipGable; sp.Upturn = .5f; sp.Columns = true; sp.Brackets = true;
                    sp.Floor = FloorStone; sp.Lit = .3f; sp.Plaque = Title(c, HallNames); sp.Gable = Cl(.28f, .12f, .09f); break;
                case StructureKind.Gate:
                    sp.Wall = TRed; sp.Col = TCol; sp.Frame = TFrame; sp.Beam = TBeam; sp.RS = RoofStyle.HipGable; sp.Upturn = .9f; sp.Columns = true; sp.Brackets = true; sp.Floor = FloorStone;
                    sp.Plinth = TPlinth; sp.Roof = TRoof; sp.Gable = TFrame; sp.Lanterns = true; sp.PlaqueUnderEave = true; sp.Overhang = 1.2f; sp.Plaque = Title(c, new[] { "山门" }); break;
            }
            if (c.Temple)
            {
                if (s.Kind == StructureKind.Dwelling || s.Name.Contains("僧"))
                {
                    sp.Wall = Cl(.8f, .78f, .72f); sp.Gable = sp.Wall; sp.Frame = Cl(.42f, .16f, .1f); sp.Col = TCol; sp.Columns = true; sp.Roof = TRoof; sp.Floor = FloorWood; sp.Lit = .45f; sp.Plinth = TPlinth;
                }
                else { sp.Roof = TRoof; sp.Plinth = TPlinth; }
                if (PalaceContext) { sp.Ridge = Cl(.98f, .74f, .26f); sp.Under = Cl(.1f, .34f, .3f); if (s.Kind == StructureKind.Dwelling) sp.Wall = sp.Gable = PRed; }
            }
            return sp;
        }
        static byte WinK(Ctx c, Spec sp) { return (byte)(c.RV.NextDouble() < sp.Lit ? 2 : 1); }

        // ================================================================ 空心殿屋(与 BuildingShell.Hollow 一致)
        static void Hall(Ctx c, Spec sp)
        {
            var k = c.K; var r = c.R; float W = sp.W, D = sp.D, H = sp.H, hw = W * .5f, hd = D * .5f, t = BuildingShell.Wall * .5f;
            float doorH = Mathf.Min(2.8f, H - .4f), SH = BuildingShell.StoryH; int floors = sp.Floors;
            c.Sp = sp; c.Hw = hw; c.Hd = hd;
            // 台基 + 室内地面
            k.Box(new Vector3(0, .05f, 0), new Vector3(W + .8f, .1f, D + .8f), Mul(sp.Plinth, .9f));
            if (!sp.Closed) k.Box(new Vector3(0, .115f, 0), new Vector3(W - 1f, .03f, D - 1f), sp.Floor);
            // ---- 墙洞
            var front = new List<KitMesh.Opening>(); var back = new List<KitMesh.Opening>(); var left = new List<KitMesh.Opening>(); var right = new List<KitMesh.Opening>();
            float span = (hw - .5f) - sp.DoorW * .5f;
            for (int f = 0; f < floors; f++)
            {
                float fy = f * SH, top = f == floors - 1 ? H : (f + 1) * SH; if (top - fy < 1.6f) continue;
                if (f == 0)
                {
                    front.Add(new KitMesh.Opening(0, sp.DoorW, 0, doorH, 0));
                    if (span >= 1.3f)
                    {
                        float ww = sp.ShopFront ? span - .35f : Mathf.Min(1.8f, span - .5f), y0 = sp.ShopFront ? .85f : 1.0f, y1 = sp.ShopFront ? doorH - .05f : Mathf.Min(2.3f, top - .45f);
                        if (y1 - y0 > .5f) for (int s2 = -1; s2 <= 1; s2 += 2) front.Add(new KitMesh.Opening(s2 * (sp.DoorW * .5f + span * .5f), ww, y0, y1, sp.ShopFront ? (byte)6 : WinK(c, sp)));
                    }
                    if (sp.Back) back.Add(new KitMesh.Opening(0, sp.DoorW, 0, doorH, 0));
                    else if (W > 5) for (int s2 = -1; s2 <= 1; s2 += 2) back.Add(new KitMesh.Opening(s2 * hw * .45f, Mathf.Min(1.2f, hw * .4f), 1.4f, Mathf.Min(2.3f, top - .45f), WinK(c, sp)));
                }
                else
                {
                    int n = Mathf.Max(1, Mathf.FloorToInt((W - 1) / 3.2f)); float cw = (W - 1) / n, ww = Mathf.Min(1.6f, cw - .6f), y0 = fy + .9f, y1 = Mathf.Min(fy + 2.4f, top - .35f);
                    if (ww > .5f && y1 - y0 > .5f) for (int i = 0; i < n; i++) { float u = -hw + .5f + (i + .5f) * cw; front.Add(new KitMesh.Opening(u, ww, y0, y1, WinK(c, sp))); if (i % 2 == 0) back.Add(new KitMesh.Opening(-u, ww, y0, y1, WinK(c, sp))); }
                }
                int ns = Mathf.Max(1, Mathf.FloorToInt((D - 1) / 3.6f)); float cs = (D - 1) / ns, ws = Mathf.Min(1.4f, cs - .7f), sy0 = fy + 1.15f, sy1 = Mathf.Min(fy + 2.3f, top - .35f);
                if (ws > .5f && sy1 - sy0 > .4f && !(sp.Closed && f > 0))
                    for (int i = 0; i < ns; i++) { float u = -(hd - .5f) + (i + .5f) * cs; right.Add(new KitMesh.Opening(u, ws, sy0, sy1, WinK(c, sp))); left.Add(new KitMesh.Opening(-u, ws, sy0, sy1, WinK(c, sp))); }
            }
            // 半毁: 一处墙洞 + 一角塌落
            if (c.Dmg)
            {
                var walls = new[] { right, left, back, front }; float[] lens = { D, D, W - 1, W - 1 };
                int wi = r.Next(3); float len = lens[wi]; float bw = c.F(1.3f, Mathf.Min(2.6f, len * .4f)), bu = c.F(-len * .5f + bw * .5f + .4f, len * .5f - bw * .5f - .4f), by0 = c.F(.3f, 1.2f);
                TryAdd(walls[wi], new KitMesh.Opening(bu, bw, by0, Mathf.Min(H - .3f, by0 + c.F(1.4f, 2.6f)), 3));
                int wj = (wi + 1 + r.Next(3)) % 4; len = lens[wj]; float cw2 = c.F(1.4f, Mathf.Min(3f, len * .35f)); float sgn = r.Next(2) == 0 ? -1 : 1;
                TryAdd(walls[wj], new KitMesh.Opening(sgn * (len * .5f - cw2 * .5f), cw2 + .02f, H * c.F(.5f, .7f), H + .5f, 3));
            }
            var wc = new KitMesh.WallCols { Wall = sp.Wall, Plinth = sp.MasonryBase ? Brick : sp.Plinth, Beam = sp.Beam, Frame = sp.Frame, PlinthH = sp.MasonryBase ? Mathf.Min(SH, H * .5f) : .55f, BeamH = .32f };
            k.Push(new Vector3(0, 0, -(hd - t)), Quaternion.identity); k.Wall(-(hw - .5f), hw - .5f, 0, H, .5f, front, wc, r); k.Pop();
            k.Push(new Vector3(0, 0, hd - t), Quaternion.Euler(0, 180, 0)); k.Wall(-(hw - .5f), hw - .5f, 0, H, .5f, back, wc, r); k.Pop();
            k.Push(new Vector3(hw - t, 0, 0), Quaternion.Euler(0, -90, 0)); k.Wall(-hd, hd, 0, H, .5f, right, wc, r); k.Pop();
            k.Push(new Vector3(-(hw - t), 0, 0), Quaternion.Euler(0, 90, 0)); k.Wall(-hd, hd, 0, H, .5f, left, wc, r); k.Pop();
            // 门扇: 开着贴在内墙上; 实心(旧数据)则关着
            Color leaf = Mul(sp.Frame, .9f);
            if (sp.Closed)
            {
                for (int s2 = -1; s2 <= 1; s2 += 2) k.Box(new Vector3(s2 * sp.DoorW * .25f, doorH * .5f, -(hd - t)), new Vector3(sp.DoorW * .5f - .04f, doorH - .1f, .3f), leaf);
                if (c.Temple || sp.Brackets) Studs(k, sp.DoorW, doorH, -(hd + .02f));
            }
            else
            {
                float lw = Mathf.Min(sp.DoorW * .5f, span + .3f);
                for (int s2 = -1; s2 <= 1; s2 += 2) k.Box(new Vector3(s2 * (sp.DoorW * .5f + lw * .5f), doorH * .5f, -(hd - .5f - .06f)), new Vector3(lw - .04f, doorH - .1f, .08f), leaf);
                if (sp.Back) for (int s2 = -1; s2 <= 1; s2 += 2) k.Box(new Vector3(s2 * (sp.DoorW * .5f + lw * .5f), doorH * .5f, hd - .5f - .06f), new Vector3(lw - .04f, doorH - .1f, .08f), leaf);
                k.Box(new Vector3(0, .1f, -(hd + .5f)), new Vector3(sp.DoorW + .6f, .2f, .7f), Mul(sp.Plinth, 1.1f));   // 门前踏步
            }
            // 柱
            if (sp.Columns)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    int n = Mathf.Max(1, Mathf.RoundToInt(W / 3.4f)); var ops = side < 0 ? front : back;
                    for (int i = 0; i <= n; i++)
                    {
                        float x = Mathf.Lerp(-(hw - .2f), hw - .2f, i / (float)n); bool hit = false;
                        foreach (var o in ops) { float ox = side < 0 ? o.U : -o.U; if (Mathf.Abs(x - ox) < o.W * .5f + .25f && o.Y0 < 1.5f) hit = true; }
                        if (hit) continue;
                        k.Prism(new Vector3(x, .1f, side * (hd + .02f)), .22f, .2f, H - .1f, 8, sp.Col);
                        k.Prism(new Vector3(x, .08f, side * (hd + .02f)), .32f, .3f, .22f, 8, Mul(sp.Plinth, 1.15f));
                    }
                }
                for (int sx = -1; sx <= 1; sx += 2) for (int i = 1; i < Mathf.RoundToInt(D / 3.6f); i++) { float z = Mathf.Lerp(-hd, hd, i / Mathf.Round(D / 3.6f)); bool hit = false; foreach (var o in (sx > 0 ? right : left)) if (Mathf.Abs(z * (sx > 0 ? 1 : -1) - o.U) < o.W * .5f + .25f) hit = true; if (!hit) k.Prism(new Vector3(sx * (hw + .02f), .1f, z), .2f, .18f, H - .1f, 8, sp.Col); }
            }
            else
                for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2) k.Box(new Vector3(sx * (hw - .1f), H * .5f, sz * (hd - .1f)), new Vector3(.36f, H, .36f), sp.Beam);
            // 楼层分界梁
            for (int f = 1; f < floors; f++) { float y = f * SH; k.Box(new Vector3(0, y, -(hd - t)), new Vector3(W + .1f, .3f, .6f), sp.Beam); k.Box(new Vector3(0, y, hd - t), new Vector3(W + .1f, .3f, .6f), sp.Beam); k.Box(new Vector3(-(hw - t), y, 0), new Vector3(.6f, .3f, D + .1f), sp.Beam); k.Box(new Vector3(hw - t, y, 0), new Vector3(.6f, .3f, D + .1f), sp.Beam); }
            // 楼板 + 楼梯(左后角楼梯井, 与 BuildingShell 同公式)
            if (!sp.Closed)
                for (int f = 1; f < floors; f++)
                {
                    float fy = f * SH, wellW = 2.4f, wellD = Mathf.Min(D * .55f, SH / .3f * .28f);
                    float rx0 = -hw + BuildingShell.Wall + wellW, rw = (hw - BuildingShell.Wall) - rx0;
                    k.Box(L(rx0 + rw * .5f, fy - .15f, 0), new Vector3(rw, .3f, (hd - BuildingShell.Wall) * 2), Mul(sp.Floor == FloorEarth ? FloorWood : sp.Floor, .95f));
                    float fz1 = hd - BuildingShell.Wall, fz0 = -hd + BuildingShell.Wall + wellD;
                    if (fz1 > fz0) k.Box(L(-hw + BuildingShell.Wall + wellW * .5f, fy - .15f, (fz0 + fz1) * .5f), new Vector3(wellW, .3f, fz1 - fz0), Mul(FloorWood, .95f));
                    int steps = Mathf.CeilToInt(SH / .3f); float run = wellD / steps, by = (f - 1) * SH;
                    for (int i = 0; i < steps; i++)
                    {
                        float top = by + (i + 1) * .3f, lz = fz0 - (i + .5f) * run, bot = f == 1 ? 0 : Mathf.Max(by, top - .35f);   // 与 BuildingShell 一致: 一楼实心, 二楼以上薄踏步
                        k.Box(L(-hw + BuildingShell.Wall + wellW * .5f, (bot + top) * .5f, lz), new Vector3(wellW, top - bot, run + .04f), i % 2 == 0 ? Cl(.4f, .29f, .19f) : Cl(.34f, .24f, .16f));
                        if (f > 1 && i % 4 == 0) k.Box(L(-hw + BuildingShell.Wall + wellW - .1f, (by + bot) * .5f, lz), new Vector3(.12f, Mathf.Max(.05f, bot - by), .12f), WoodD);
                    }
                    // 楼梯井栏杆
                    Color rail = sp.Frame; float ry = fy + .95f;
                    k.Beam(L(rx0, ry, fz0), L(rx0, ry, -hd + BuildingShell.Wall + 1.4f), .08f, .08f, rail);
                    k.Beam(L(-hw + BuildingShell.Wall, ry, fz0), L(rx0, ry, fz0), .08f, .08f, rail);
                    for (int i = 0; i <= 3; i++) { float zz = Mathf.Lerp(fz0, -hd + BuildingShell.Wall + 1.4f, i / 3f); k.Box(L(rx0, fy + .47f, zz), new Vector3(.08f, .95f, .08f), rail); }
                    for (int i = 0; i <= 2; i++) { float xx = Mathf.Lerp(-hw + BuildingShell.Wall, rx0, i / 2f); k.Box(L(xx, fy + .47f, fz0), new Vector3(.08f, .95f, .08f), rail); }
                }
            // 屋内大梁
            if (!sp.Closed) { int nb = Mathf.Max(1, Mathf.FloorToInt(D / 3.5f)); for (int i = 0; i < nb; i++) { float z = Mathf.Lerp(-hd, hd, (i + .5f) / nb); k.Box(new Vector3(0, H - .2f, z), new Vector3(W - .9f, .32f, .32f), Mul(sp.Beam, .85f)); } }
            // 腰檐
            if (sp.WaistEaves) for (int f = 1; f < floors; f++) { float ring = 1.3f; float hdR = hd + 1.1f; float rise = .75f / Mathf.Max(.02f, G(ring / hdR)); k.Roof(new Vector3(0, f * SH + .2f, 0), hw + 1.1f, hdR, rise, RoofStyle.Hip, sp.Roof, sp.Ridge, sp.Under, .35f, null, ring); }
            // 回廊(客栈)
            if (sp.Balcony) for (int f = 1; f < floors; f++) Balcony(c, sp, f * SH);
            // 斗拱
            if (sp.Brackets) Brackets(k, hw, hd, H, Cl(.17f, .33f, .33f), Cl(.55f, .16f, .1f));
            // 屋顶
            if (!sp.NoRoof) Roofs(c, sp, H);
            // 匾额
            if (!string.IsNullOrEmpty(sp.Plaque))
            {
                float y = sp.PlaqueUnderEave ? H - .85f : Mathf.Min(doorH + .65f, H - .5f); if (sp.Brackets && sp.PlaqueUnderEave) y = H - 1.05f;
                float pw = Mathf.Clamp(sp.Plaque.Length * .7f + .6f, 1.6f, Mathf.Min(W * .55f, 6f)), ph = Mathf.Clamp(pw * .32f, .65f, 1.3f);
                Plaque(c, sp.Plaque, new Vector3(0, y, -(hd + .14f)), pw, ph, Quaternion.identity);
            }
            if (sp.Lanterns) for (int s2 = -1; s2 <= 1; s2 += 2) Lantern(c, new Vector3(s2 * Mathf.Min(hw - .6f, sp.DoorW * .5f + 1.4f), Mathf.Min(H - .4f, doorH + 1f), -(hd + .55f)), 1f, !c.Dmg || c.R.Next(2) == 0);
            // 半毁: 屋里斜落的梁 + 门外碎瓦
            if (c.Dmg)
            {
                float x0 = c.F(-hw * .6f, hw * .6f);
                k.Beam(new Vector3(x0, H - .3f, c.F(-hd * .5f, hd * .5f)), new Vector3(x0 + c.F(-1.5f, 1.5f), .25f, c.F(-hd * .6f, hd * .6f)), .3f, .3f, Mul(sp.Beam, .8f));
                Scatter(c, hw + 1.6f, hd + 1.6f, 14, sp.Roof, .12f, hw - .2f, hd - .2f);
            }
        }
        static void TryAdd(List<KitMesh.Opening> list, KitMesh.Opening o)
        {
            foreach (var q in list) if (Mathf.Abs(q.U - o.U) < (q.W + o.W) * .5f + .25f && q.Y0 < o.Y1 && o.Y0 < q.Y1) return;
            list.Add(o);
        }
        static float G(float t) { t = Mathf.Clamp01(t); return .25f * t + .75f * t * t; }

        static void Studs(KitMesh k, float doorW, float doorH, float z)
        {
            for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 5; i++) for (int j = 0; j < 3; j++)
                        k.Box(new Vector3(s * (doorW * .25f + (j - 1) * doorW * .12f), doorH * (.25f + i * .13f), z), new Vector3(.09f, .09f, .06f), Gold);
        }

        static void Roofs(Ctx c, Spec sp, float H)
        {
            var k = c.K; float hw = sp.W * .5f, hd = sp.D * .5f, ov = sp.Overhang;
            List<Vector3> holes = null;
            if (c.Dmg)
            {
                holes = new List<Vector3>(); float lx, lz, rhw, rhd;
                if (c.S.Hollow && TownPlan.RoofHole(c.S, out lx, out lz, out rhw, out rhd)) holes.Add(new Vector3(lx, -lz, Mathf.Max(rhw, rhd) * 1.15f));   // 与碰撞的屋顶破洞一致
                else { int nh = 1 + c.R.Next(2); for (int i = 0; i < nh; i++) holes.Add(new Vector3(c.F(-hw * .7f, hw * .7f), c.F(-hd * .6f, hd * .6f), c.F(.9f, 2.1f))); }
            }
            if (sp.DoubleEave)
            {
                float ring = Mathf.Min(2.8f, Mathf.Min(hw, hd) * .38f); float hdR = hd + ov; float rise = 1.4f / Mathf.Max(.02f, G((ring + ov) / hdR));
                k.Roof(new Vector3(0, H, 0), hw + ov, hdR, rise, RoofStyle.Hip, sp.Roof, sp.Ridge, sp.Under, sp.Upturn * .8f, holes, ring + ov);
                float iw = hw - ring + .2f, id = hd - ring + .2f, y2 = H + 1.6f;
                // 两重檐之间的短墙 + 小斗拱
                k.Box(new Vector3(0, H + .8f, -id), new Vector3(iw * 2, 1.6f, .4f), sp.Wall); k.Box(new Vector3(0, H + .8f, id), new Vector3(iw * 2, 1.6f, .4f), sp.Wall);
                k.Box(new Vector3(-iw, H + .8f, 0), new Vector3(.4f, 1.6f, id * 2), sp.Wall); k.Box(new Vector3(iw, H + .8f, 0), new Vector3(.4f, 1.6f, id * 2), sp.Wall);
                k.Box(new Vector3(0, y2 - .2f, -id - .05f), new Vector3(iw * 2 + .2f, .35f, .5f), sp.Beam); k.Box(new Vector3(0, y2 - .2f, id + .05f), new Vector3(iw * 2 + .2f, .35f, .5f), sp.Beam);
                Brackets(k, iw, id, y2, Cl(.17f, .33f, .33f), Cl(.55f, .16f, .1f));
                k.Roof(new Vector3(0, y2, 0), iw + ov * .8f, id + ov * .8f, Mathf.Max(1.4f, sp.RoofH - 1.6f), sp.RS == RoofStyle.Gable ? RoofStyle.HipGable : sp.RS, sp.Roof, sp.Ridge, sp.Under, sp.Upturn, holes, 0, sp.Gable);
                return;
            }
            k.Roof(new Vector3(0, H, 0), hw + ov, hd + ov, sp.RoofH, sp.RS, sp.Roof, sp.Ridge, sp.Under, sp.Upturn, holes, 0, sp.Gable);
            // 悬山: 两端山墙补到屋面下
            if (sp.RS == RoofStyle.Gable)
            {
                int n = 8; float hdR = hd + ov;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int j = 0; j < n; j++)
                    {
                        float va = Mathf.Lerp(-hd, hd, j / (float)n), vb = Mathf.Lerp(-hd, hd, (j + 1) / (float)n);
                        float ya = H + KitMesh.RoofY(0, va, hw + ov, hdR, sp.RoofH, RoofStyle.Gable) - .22f, yb = H + KitMesh.RoofY(0, vb, hw + ov, hdR, sp.RoofH, RoofStyle.Gable) - .22f;
                        for (int face = 0; face < 2; face++)
                        {
                            float x = sx * (face == 0 ? hw : hw - .5f);
                            k.Quad(new Vector3(x, H - .05f, va), new Vector3(x, H - .05f, vb), new Vector3(x, Mathf.Max(H, yb), vb), new Vector3(x, Mathf.Max(H, ya), va), sp.Gable, new Vector3(face == 0 ? sx : -sx, 0, 0));
                        }
                    }
            }
            // 破洞处露出的椽子
            if (holes != null)
                foreach (var h in holes)
                    for (int i = -1; i <= 1; i++)
                    {
                        float u = h.x + i * h.z * .45f; if (Mathf.Abs(u) > hw + ov - .3f) continue;
                        float v0 = Mathf.Clamp(h.y - h.z, -hd - ov + .2f, hd + ov - .2f), v1 = Mathf.Clamp(h.y + h.z, -hd - ov + .2f, hd + ov - .2f);
                        var pts = new Vector3[4];
                        for (int q = 0; q < 4; q++) { float v = Mathf.Lerp(v0, v1, q / 3f); pts[q] = new Vector3(u, H + KitMesh.RoofY(u, v, hw + ov, hd + ov, sp.RoofH, sp.RS) - .2f, v); }
                        k.Limb(sp.Under, .12f, pts);
                    }
        }

        static void Brackets(KitMesh k, float hw, float hd, float H, Color a, Color b)
        {
            for (int side = 0; side < 4; side++)
            {
                bool fb = side < 2; float sgn = side % 2 == 0 ? -1 : 1; float len = fb ? hw * 2 : hd * 2; int n = Mathf.Max(2, Mathf.RoundToInt(len / .9f));
                for (int i = 0; i <= n; i++)
                {
                    float u = Mathf.Lerp(-len * .5f + .2f, len * .5f - .2f, i / (float)n);
                    Vector3 p1 = fb ? new Vector3(u, H - .32f, sgn * (hd + .22f)) : new Vector3(sgn * (hw + .22f), H - .32f, u);
                    Vector3 p2 = fb ? new Vector3(u, H - .12f, sgn * (hd + .32f)) : new Vector3(sgn * (hw + .32f), H - .12f, u);
                    k.Box(p1, fb ? new Vector3(.22f, .2f, .5f) : new Vector3(.5f, .2f, .22f), a);
                    k.Box(p2, fb ? new Vector3(.5f, .14f, .26f) : new Vector3(.26f, .14f, .5f), i % 2 == 0 ? a : b);
                }
            }
        }

        static void Balcony(Ctx c, Spec sp, float y)
        {
            var k = c.K; float hw = sp.W * .5f, hd = sp.D * .5f, o = 1.1f; Color wood = Cl(.38f, .25f, .16f), rail = sp.Frame;
            k.Box(new Vector3(0, y - .09f, -(hd + o * .5f)), new Vector3(sp.W + o * 2, .18f, o), wood);
            for (int s = -1; s <= 1; s += 2) k.Box(new Vector3(s * (hw + o * .5f), y - .09f, 0), new Vector3(o, .18f, sp.D), wood);
            // 栏杆
            k.Box(new Vector3(0, y + .95f, -(hd + o - .05f)), new Vector3(sp.W + o * 2, .1f, .1f), rail); k.Box(new Vector3(0, y + .45f, -(hd + o - .05f)), new Vector3(sp.W + o * 2, .06f, .06f), rail);
            for (int s = -1; s <= 1; s += 2) { k.Box(new Vector3(s * (hw + o - .05f), y + .95f, 0), new Vector3(.1f, .1f, sp.D), rail); k.Box(new Vector3(s * (hw + o - .05f), y + .45f, 0), new Vector3(.06f, .06f, sp.D), rail); }
            int n = Mathf.RoundToInt((sp.W + o * 2) / 1.1f);
            for (int i = 0; i <= n; i++) { float x = Mathf.Lerp(-hw - o + .05f, hw + o - .05f, i / (float)n); k.Box(new Vector3(x, y + .5f, -(hd + o - .05f)), new Vector3(.08f, 1f, .08f), rail); }
            for (int s = -1; s <= 1; s += 2) { k.Prism(new Vector3(s * (hw + o - .05f), y, -(hd + o - .05f)), .12f, .12f, BuildingShell.StoryH - .1f, 6, sp.Col); k.Prism(new Vector3(s * (hw + o - .05f), y - BuildingShell.StoryH, -(hd + o - .05f)), .12f, .12f, BuildingShell.StoryH, 6, sp.Col); }
            // 托架
            for (int i = 0; i <= 3; i++) { float x = Mathf.Lerp(-hw + .5f, hw - .5f, i / 3f); k.Beam(new Vector3(x, y - 1.0f, -hd), new Vector3(x, y - .15f, -(hd + o - .1f)), .12f, .12f, wood); }
        }

        /// <summary>匾额: 深色底板 + 金边 + 金字(TextMesh, 自动按板宽缩放)。</summary>
        static void Plaque(Ctx c, string text, Vector3 pos, float w, float h, Quaternion rot, bool vertical = false)
        {
            var k = c.K; k.Push(pos, rot);
            k.Box(Vector3.zero, new Vector3(w, h, .1f), Lacquer);
            k.Box(new Vector3(0, h * .5f, -.03f), new Vector3(w + .1f, .08f, .12f), Gold); k.Box(new Vector3(0, -h * .5f, -.03f), new Vector3(w + .1f, .08f, .12f), Gold);
            k.Box(new Vector3(-w * .5f, 0, -.03f), new Vector3(.08f, h, .12f), Gold); k.Box(new Vector3(w * .5f, 0, -.03f), new Vector3(.08f, h, .12f), Gold);
            k.Pop();
            if (SignText) Text(c.T, vertical ? Vert(text) : text, k.ToLocal(pos + rot * new Vector3(0, 0, -.08f)), k.RotLocal() * rot, w * .84f, h * .72f, new Color(1f, .84f, .45f));
        }
        static string Vert(string s) { var sb = new System.Text.StringBuilder(); for (int i = 0; i < s.Length; i++) { if (i > 0) sb.Append('\n'); sb.Append(s[i]); } return sb.ToString(); }

        /// <summary>立在物体局部坐标里的文字, 缩放到不超过 maxW × maxH。</summary>
        public static GameObject Text(Transform parent, string text, Vector3 localPos, Quaternion rot, float maxW, float maxH, Color col)
        {
            var g = new GameObject("text " + text); g.transform.SetParent(parent, false); g.transform.localPosition = localPos; g.transform.localRotation = rot;
            var tm = g.AddComponent<TextMesh>(); tm.font = Fonts.Cjk; tm.text = text; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 64; tm.characterSize = .1f; tm.color = col; tm.lineSpacing = .85f;
            var mr = g.GetComponent<MeshRenderer>(); if (tm.font != null) mr.sharedMaterial = tm.font.material; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // 估算尺寸: 64 号字 × .1 ≈ .64 米/字
            int lines = 1, maxLine = 0, cur = 0; foreach (char ch in text) { if (ch == '\n') { lines++; cur = 0; } else { cur++; maxLine = Mathf.Max(maxLine, cur); } }
            float estW = Mathf.Max(1, maxLine) * .64f, estH = lines * .64f * .95f;
            try { var b = mr.localBounds; if (b.size.x > .01f && b.size.y > .01f) { estW = b.size.x; estH = b.size.y; } } catch (Exception) { }
            float sc = Mathf.Min(maxW / estW, maxH / estH); g.transform.localScale = Vector3.one * sc;
            return g;
        }

        /// <summary>红灯笼(挂在 pos 处, 亮的会带光晕并闪动)。</summary>
        static void Lantern(Ctx c, Vector3 pos, float s, bool lit)
        {
            var k = c.K;
            k.Beam(pos + new Vector3(0, .38f * s, 0), pos + new Vector3(0, .9f * s, 0), .03f, .03f, Ridge0);
            k.Prism(pos + new Vector3(0, .3f * s, 0), .14f * s, .14f * s, .08f * s, 6, Cl(.15f, .1f, .08f));
            k.Prism(pos + new Vector3(0, -.38f * s, 0), .14f * s, .14f * s, .08f * s, 6, Cl(.15f, .1f, .08f));
            k.Box(pos + new Vector3(0, -.55f * s, 0), new Vector3(.05f, .25f, .05f) * s, Cl(.7f, .5f, .2f));
            int sub = k.Sub; if (lit) k.Sub = 1;
            k.Ellipsoid(pos, new Vector3(.27f, .34f, .27f) * s, lit ? Cl(1f, .32f, .16f) : Cl(.32f, .07f, .06f), 8, 5);
            k.Sub = sub;
            if (lit) Glow(c.T, c.K.ToLocal(pos), 1.5f * s, new Color(1f, .35f, .15f, .55f));
        }

        /// <summary>地面散落的碎瓦/碎砖(在 [-ax,ax]×[-az,az] 内, 避开 [-ix,ix]×[-iz,iz])。</summary>
        static void Scatter(Ctx c, float ax, float az, int n, Color col, float th, float ix, float iz)
        {
            for (int i = 0; i < n; i++)
            {
                float x = c.F(-ax, ax), z = c.F(-az, az); if (Mathf.Abs(x) < ix && Mathf.Abs(z) < iz) continue;
                c.K.Box(new Vector3(x, th * .5f, z), new Vector3(c.F(.25f, .6f), th, c.F(.2f, .45f)), Mul(col, c.F(.8f, 1.1f)), Quaternion.Euler(c.F(-10, 10), c.F(0, 180), c.F(-10, 10)));
            }
        }

        // ================================================================ 屋内陈设
        static bool Place(Ctx c, int f, float x, float z, float rx, float rz)
        {
            var sp = c.Sp; if (sp == null || sp.Closed) return false;
            float hw = c.Hw, hd = c.Hd, SH = BuildingShell.StoryH;
            if (Mathf.Abs(x) + rx > hw - .55f || Mathf.Abs(z) + rz > hd - .55f) return false;
            if (f == 0 && Mathf.Abs(x) < sp.DoorW * .5f + .6f + rx && z - rz < -(hd - 2.6f)) return false;
            if (f == 0 && sp.Back && Mathf.Abs(x) < sp.DoorW * .5f + .6f + rx && z + rz > hd - 2.6f) return false;
            if (sp.Floors > 1)
            {
                float wellD = Mathf.Min(sp.D * .55f, SH / .3f * .28f), fz0 = -hd + BuildingShell.Wall + wellD;   // Core lz
                // 楼梯井(Unity z = -lz): x∈[-hw, -hw+3.6], z∈[-(fz0+1.3), hd]
                if (x - rx < -hw + 3.6f && z + rz > -(fz0 + 1.3f)) return false;
                float rx0 = -hw + BuildingShell.Wall + 2.4f;
                if (f > 0 && x - rx < rx0 + 1.5f && z + rz > hd - 2f) return false;
            }
            foreach (var u in c.Used) if (u.F == f && x - rx < u.X1 && x + rx > u.X0 && z - rz < u.Z1 && z + rz > u.Z0) return false;
            c.Used.Add(new Rect2 { X0 = x - rx, X1 = x + rx, Z0 = z - rz, Z1 = z + rz, F = f }); return true;
        }

        static readonly Color Wood = Cl(.4f, .27f, .17f), WoodD = Cl(.26f, .17f, .11f);
        static void Table(KitMesh k, Vector3 p, float w, float d, float h, Color col)
        {
            k.Box(p + new Vector3(0, h - .04f, 0), new Vector3(w, .08f, d), col);
            for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2) k.Box(p + new Vector3(sx * (w * .5f - .07f), (h - .08f) * .5f, sz * (d * .5f - .07f)), new Vector3(.08f, h - .08f, .08f), Mul(col, .8f));
        }
        static void Stool(KitMesh k, Vector3 p, Color col) { k.Box(p + new Vector3(0, .42f, 0), new Vector3(.38f, .06f, .38f), col); k.Box(p + new Vector3(0, .2f, 0), new Vector3(.28f, .4f, .28f), Mul(col, .75f)); }
        static void Bench(KitMesh k, Vector3 p, float len, bool alongX, Color col)
        {
            Vector3 s = alongX ? new Vector3(len, .06f, .3f) : new Vector3(.3f, .06f, len); k.Box(p + new Vector3(0, .45f, 0), s, col);
            for (int i = -1; i <= 1; i += 2) k.Box(p + (alongX ? new Vector3(i * (len * .5f - .12f), .21f, 0) : new Vector3(0, .21f, i * (len * .5f - .12f))), alongX ? new Vector3(.06f, .42f, .26f) : new Vector3(.26f, .42f, .06f), Mul(col, .8f));
        }
        static void Cabinet(KitMesh k, Vector3 p, float w, float d, float h, Color col, bool doorsFront = true)
        {
            k.Box(p + new Vector3(0, h * .5f, 0), new Vector3(w, h, d), col);
            float z = p.z - d * .5f - .01f;
            k.Box(new Vector3(p.x, p.y + h * .5f, z), new Vector3(.03f, h * .9f, .02f), Mul(col, .5f));
            k.Box(new Vector3(p.x - .08f, p.y + h * .5f, z - .02f), new Vector3(.05f, .12f, .03f), Gold); k.Box(new Vector3(p.x + .08f, p.y + h * .5f, z - .02f), new Vector3(.05f, .12f, .03f), Gold);
        }
        static void Bed(KitMesh k, Vector3 p, float w, float len, Color frame, Color quilt)
        {
            k.Box(p + new Vector3(0, .25f, 0), new Vector3(w, .5f, len), frame);
            k.Box(p + new Vector3(0, .56f, .1f), new Vector3(w - .12f, .14f, len - .35f), quilt);
            k.Box(p + new Vector3(0, .58f, -(len * .5f - .25f)), new Vector3(w * .5f, .14f, .3f), Cl(.75f, .72f, .62f));
            k.Box(p + new Vector3(0, .8f, len * .5f - .04f), new Vector3(w, .6f, .08f), frame);
        }
        static void Stove(Ctx c, Vector3 p)
        {
            var k = c.K; k.Box(p + new Vector3(0, .4f, 0), new Vector3(1.6f, .8f, .9f), Cl(.45f, .4f, .36f));
            k.Prism(p + new Vector3(-.35f, .8f, 0), .32f, .36f, .16f, 8, Cl(.12f, .12f, .13f)); k.Prism(p + new Vector3(.4f, .8f, 0), .22f, .24f, .12f, 8, Cl(.12f, .12f, .13f));
            k.Box(p + new Vector3(.4f, 1.6f, .3f), new Vector3(.3f, 1.6f, .3f), Cl(.4f, .36f, .33f));
            if (c.R.Next(3) == 0) { int s = k.Sub; k.Sub = 1; k.Box(p + new Vector3(-.35f, .3f, -.46f), new Vector3(.36f, .24f, .04f), Cl(1f, .45f, .15f)); k.Sub = s; Glow(c.T, c.K.ToLocal(p + new Vector3(-.35f, .35f, -.6f)), .9f, new Color(1f, .45f, .15f, .5f)); }
        }
        static void Jar(KitMesh k, Vector3 p, float r, float h, Color col)
        {
            k.Prism(p, r * .7f, r, h * .55f, 8, col, 0, 1, 1, false); k.Prism(p + new Vector3(0, h * .55f, 0), r, r * .55f, h * .45f, 8, col);
            k.Prism(p, r * .7f, r * .7f, .01f, 8, col);
        }
        static void Shelf(Ctx c, Vector3 p, float w, float d, float h, Color col, Color[] goods)
        {
            var k = c.K; k.Box(p + new Vector3(-w * .5f + .04f, h * .5f, 0), new Vector3(.08f, h, d), col); k.Box(p + new Vector3(w * .5f - .04f, h * .5f, 0), new Vector3(.08f, h, d), col);
            k.Box(p + new Vector3(0, h * .5f, d * .5f - .02f), new Vector3(w, h, .04f), Mul(col, .7f));
            int boards = Mathf.Max(2, Mathf.RoundToInt(h / .55f));
            for (int i = 0; i < boards; i++)
            {
                float y = .1f + i * (h - .15f) / (boards - 1); k.Box(p + new Vector3(0, y, 0), new Vector3(w, .05f, d), col);
                if (goods == null || i == boards - 1) continue;
                float x = -w * .5f + .15f;
                while (x < w * .5f - .2f) { float gw = c.F(.14f, .32f), gh = c.F(.12f, .34f); if (c.R.Next(5) > 0) k.Box(p + new Vector3(x + gw * .5f, y + gh * .5f + .03f, c.F(-.05f, .05f)), new Vector3(gw, gh, d * .7f), goods[c.R.Next(goods.Length)]); x += gw + .05f; }
            }
        }
        static void Cushion(KitMesh k, Vector3 p, Color col) { k.Prism(p, .32f, .3f, .14f, 8, col); }
        static void Candle(Ctx c, Vector3 p, float h)
        {
            var k = c.K; k.Prism(p, .12f, .1f, .08f, 6, GoldDark); k.Prism(p + new Vector3(0, .08f, 0), .05f, .05f, h, 6, Cl(.85f, .2f, .15f));
            int s = k.Sub; k.Sub = 1; k.Ellipsoid(p + new Vector3(0, h + .16f, 0), new Vector3(.04f, .09f, .04f), Cl(1f, .8f, .4f), 5, 3); k.Sub = s;
            Glow(c.T, c.K.ToLocal(p + new Vector3(0, h + .16f, 0)), .7f, new Color(1f, .7f, .3f, .55f));
        }
        static void Altar(Ctx c, Vector3 p, float w, float d, float h, bool candles)
        {
            var k = c.K; Table(k, p, w, d, h, Cl(.42f, .14f, .1f));
            k.Box(p + new Vector3(0, h * .55f, -d * .5f - .01f), new Vector3(w * .92f, h * .8f, .03f), Cl(.75f, .58f, .18f));
            k.Prism(p + new Vector3(0, h, 0), .22f, .25f, .25f, 8, Cl(.4f, .32f, .2f));
            for (int i = -1; i <= 1; i++) k.Beam(p + new Vector3(i * .05f, h + .25f, 0), p + new Vector3(i * .08f, h + .6f, 0), .02f, .02f, Cl(.6f, .5f, .3f));
            if (candles) for (int s = -1; s <= 1; s += 2) Candle(c, p + new Vector3(s * w * .38f, h, 0), .3f);
        }
        static void Crate(KitMesh k, Vector3 p, float s, Color col)
        {
            k.Box(p + new Vector3(0, s * .5f, 0), Vector3.one * s, col);
            k.Box(p + new Vector3(0, s * .5f, -s * .5f - .01f), new Vector3(s * 1.02f, .08f, .03f), Mul(col, .7f));
        }
        static void Sack(KitMesh k, Vector3 p) { k.Ellipsoid(p + new Vector3(0, .28f, 0), new Vector3(.32f, .3f, .26f), Cl(.66f, .58f, .42f), 6, 4); }
        static void Barrel(KitMesh k, Vector3 p, float r, float h, Color col)
        {
            k.Prism(p, r * .85f, r, h * .5f, 8, col, 0, 1, 1, false); k.Prism(p + new Vector3(0, h * .5f, 0), r, r * .85f, h * .5f, 8, col);
            k.Prism(p + new Vector3(0, h * .2f, 0), r * .97f, r * .99f, .06f, 8, Cl(.2f, .2f, .22f), 0, 1, 1, false); k.Prism(p + new Vector3(0, h * .78f, 0), r * .99f, r * .97f, .06f, 8, Cl(.2f, .2f, .22f), 0, 1, 1, false);
        }
        static void SutraShelf(Ctx c, Vector3 p, float w, float h, bool alongX)
        {
            var k = c.K; k.Push(p, alongX ? Quaternion.identity : Quaternion.Euler(0, 90, 0));
            Shelf(c, Vector3.zero, w, .55f, h, Cl(.42f, .15f, .1f), new[] { Cl(.8f, .65f, .25f), Cl(.25f, .32f, .55f), Cl(.7f, .55f, .3f), Cl(.6f, .22f, .15f) });
            k.Pop();
        }

        static void Furnish(Ctx c, Spec sp)
        {
            if (sp.Closed) return;
            var k = c.K; var s = c.S; float hw = c.Hw, hd = c.Hd, SH = BuildingShell.StoryH; int floors = sp.Floors; float y0 = .13f;
            string n = s.Name ?? "";
            Func<int, float> FY = f => f == 0 ? y0 : f * SH;
            switch (s.Kind)
            {
                case StructureKind.Shop:
                    {
                        if (Place(c, 0, hw * .45f, -(hd - 2.3f) + .3f, 1.3f, .35f)) { k.Box(new Vector3(hw * .45f, y0 + .5f, -(hd - 2.6f)), new Vector3(2.6f, 1f, .6f), WoodD); k.Box(new Vector3(hw * .45f, y0 + 1.03f, -(hd - 2.6f)), new Vector3(2.7f, .06f, .7f), Wood); }
                        var goods = new[] { Cl(.7f, .2f, .15f), Cl(.25f, .35f, .55f), Cl(.75f, .65f, .4f), Cl(.4f, .5f, .3f), Cl(.6f, .5f, .35f) };
                        for (int i = -1; i <= 1; i++) { float x = i * Mathf.Min(1.9f, hw * .5f); if (Place(c, 0, x, hd - .85f, .85f, .3f)) Shelf(c, new Vector3(x, y0, hd - .85f), 1.7f, .5f, 2.2f, Wood, goods); }
                        for (int i = 0; i < 3; i++) { float x = c.F(-hw + 1, hw - 1), z = c.F(-hd + 1, hd - 1); if (Place(c, 0, x, z, .4f, .4f)) { if (i % 2 == 0) Jar(k, new Vector3(x, y0, z), .3f, .7f, Cl(.35f, .25f, .18f)); else Sack(k, new Vector3(x, y0, z)); } }
                        for (int f = 1; f < floors; f++) FurnishHome(c, f, FY(f));
                    }
                    break;
                case StructureKind.Restaurant:
                case StructureKind.Inn:
                    {
                        bool inn = s.Kind == StructureKind.Inn;
                        if (Place(c, 0, hw - 1.6f, hd - 1.2f, 1.3f, .45f)) { k.Box(new Vector3(hw - 1.6f, y0 + .55f, hd - 1.2f), new Vector3(2.4f, 1.1f, .7f), WoodD); for (int i = 0; i < 3; i++) Jar(k, new Vector3(hw - 2.4f + i * .7f, y0 + 1.1f, hd - 1.2f), .18f, .4f, Cl(.3f, .2f, .14f)); }
                        for (int i = 0; i < 3; i++) Jar(k, new Vector3(hw - .9f, y0, hd - 2.4f - i * .75f), .32f, .8f, Cl(.35f, .24f, .16f));
                        for (int f = 0; f < floors; f++)
                        {
                            if (inn && f > 0) { FurnishHome(c, f, FY(f)); continue; }
                            for (int gx = -2; gx <= 2; gx++) for (int gz = -1; gz <= 1; gz++)
                                {
                                    float x = gx * 2.8f, z = gz * 2.6f; if (!Place(c, f, x, z, 1.1f, 1f)) continue;
                                    var p = new Vector3(x, FY(f), z); if (c.Dmg && c.R.Next(3) == 0) { k.Push(p + new Vector3(0, .45f, 0), Quaternion.Euler(c.F(60, 90), c.F(0, 360), 0)); Table(k, Vector3.zero, .9f, .9f, .8f, Wood); k.Pop(); continue; }
                                    Table(k, p, .9f, .9f, .8f, Wood); Bench(k, p + new Vector3(0, 0, -.75f), 1f, true, WoodD); Bench(k, p + new Vector3(0, 0, .75f), 1f, true, WoodD);
                                    if (c.R.Next(2) == 0) k.Prism(p + new Vector3(.15f, .8f, 0), .1f, .08f, .12f, 6, Cl(.85f, .85f, .8f));
                                }
                        }
                    }
                    break;
                case StructureKind.Yamen:
                    if (n.Contains("门")) break;
                    {
                        float z = hd - 1.6f;
                        if (Place(c, 0, 0, z, 2.2f, 1.2f))
                        {
                            k.Box(new Vector3(0, y0 + .15f, z), new Vector3(4.4f, .3f, 2.4f), Cl(.45f, .14f, .1f));
                            Table(k, new Vector3(0, y0 + .3f, z - .3f), 2.4f, .8f, .95f, Cl(.4f, .12f, .09f)); k.Box(new Vector3(0, y0 + .75f, z - .71f), new Vector3(2.3f, .8f, .03f), Cl(.7f, .15f, .1f));
                            k.Box(new Vector3(0, y0 + .9f, z + .45f), new Vector3(.7f, 1.2f, .6f), WoodD);
                            Text(c.T, "明镜高悬", k.ToLocal(new Vector3(0, Mathf.Min(sp.H - .8f, 3.6f), hd - .55f)), k.RotLocal(), 3.2f, .8f, new Color(1f, .84f, .45f));
                            k.Box(new Vector3(0, Mathf.Min(sp.H - .8f, 3.6f), hd - .5f), new Vector3(3.6f, 1f, .06f), Lacquer);
                        }
                        for (int s2 = -1; s2 <= 1; s2 += 2) { float x = s2 * (hw - 1.2f); if (Place(c, 0, x, 0, .3f, 1.6f)) { for (int i = 0; i < 4; i++) k.Beam(new Vector3(x, y0, -1.2f + i * .8f), new Vector3(x, y0 + 2.6f, -1.2f + i * .8f), .06f, .06f, WoodD); k.Box(new Vector3(x, y0 + 1.2f, 0), new Vector3(.15f, .1f, 3f), WoodD); } }
                    }
                    break;
                case StructureKind.Temple:
                    {
                        bool big = sp.DoubleEave, lib = n.Contains("经") || floors > 1, gateHall = n.Contains("天王");
                        if (lib)
                        {
                            for (int f = 0; f < floors; f++)
                                for (int row = -1; row <= 1; row++) for (int col = 0; col < 3; col++)
                                    {
                                        float x = -hw + 4.6f + col * Mathf.Max(2.8f, (hw * 2 - 6f) / 3f), z = row * 2.8f; if (Place(c, f, x, z, 1.1f, .35f)) SutraShelf(c, new Vector3(x, FY(f), z), 2.1f, 2.4f, true);
                                    }
                            if (Place(c, 0, hw - 2f, -1.2f, .8f, .5f)) { Table(k, new Vector3(hw - 2f, y0, -1.2f), 1.4f, .7f, .45f, Wood); Cushion(k, new Vector3(hw - 2f, y0, -.4f), Cl(.75f, .55f, .2f)); }
                            break;
                        }
                        if (big)
                        {
                            for (int i = 0; i < 3; i++) for (int j = 0; j < 6; j++) { float x = (j - 2.5f) * 1.4f, z = -(hd - 3.5f) + i * 1.3f; Cushion(k, new Vector3(x + (x < 0 ? -1.6f : 1.6f), y0, z), Cl(.78f, .58f, .2f)); }
                            float ax = hw >= 14 ? 8 : hw * .55f, az = hw >= 14 ? 3.2f : 1.4f;
                            for (int s2 = -1; s2 <= 1; s2 += 2) { Altar(c, new Vector3(s2 * ax, y0, az), Mathf.Min(3f, hw * .3f), .9f, 1f, true); for (int q = 0; q < 2; q++) Candle(c, new Vector3(s2 * (hw - 2f), y0, -2f + q * 4f), 1.5f); }
                            Color[] fl = { Cl(.85f, .62f, .2f), Cl(.65f, .16f, .12f), Cl(.3f, .4f, .6f) };
                            for (int i = 0; i < 6; i++) { float x = (i < 3 ? -1 : 1) * (3.5f + (i % 3) * 3.2f); if (Mathf.Abs(x) > hw - 1.2f) continue; k.Box(new Vector3(x, sp.H - 2.4f, -2f), new Vector3(.7f, 3.4f, .05f), fl[i % 3]); k.Box(new Vector3(x, sp.H - .65f, -2f), new Vector3(.9f, .12f, .12f), GoldDark); }
                            k.Box(new Vector3(-(hw - 2.5f), y0 + .5f, -(hd - 2.2f)), new Vector3(.4f, 1f, .4f), WoodD); k.Ellipsoid(new Vector3(-(hw - 2.5f), y0 + 1.35f, -(hd - 2.2f)), new Vector3(.45f, .4f, .4f), Cl(.6f, .25f, .12f));   // 木鱼
                            break;
                        }
                        if (n.Contains("山门")) break;
                        if (gateHall) { Altar(c, new Vector3(0, y0, .6f), 2f, .7f, .95f, true); for (int i = -1; i <= 1; i += 2) Cushion(k, new Vector3(i * .8f, y0, -.4f), Cl(.78f, .58f, .2f)); break; }
                        // 城里的寺庙: 自带一尊坐佛
                        if (!c.Temple && Place(c, 0, 0, hd - 2.2f, 1.8f, 1.6f)) { k.Push(new Vector3(0, y0, hd - 2.2f), Quaternion.identity); SeatedBuddha(c, Mathf.Min(sp.H * .7f, 5.5f), 1, c.Dmg); k.Pop(); }
                        Altar(c, new Vector3(0, y0, hd - 4.4f), 2.4f, .8f, 1f, true);
                        for (int i = 0; i < 4; i++) Cushion(k, new Vector3((i - 1.5f) * 1.2f, y0, hd - 6f), Cl(.78f, .58f, .2f));
                    }
                    break;
                case StructureKind.BellTower:
                    {
                        int f = floors - 1; float fy = FY(f); bool drum = n.Contains("鼓");
                        float cx = floors > 1 ? Mathf.Max(0, -hw + 3.6f + 1.2f) : 0; cx = Mathf.Min(cx, hw - 1.6f);
                        if (drum)
                        {
                            k.Box(new Vector3(cx, fy + .4f, 0), new Vector3(1.8f, .8f, .9f), WoodD);
                            k.Push(new Vector3(cx, fy + 1.55f, 0), Quaternion.Euler(0, 0, 90)); k.Prism(new Vector3(0, -.5f, 0), .85f, .85f, 1f, 12, Cl(.6f, .14f, .1f)); k.Prism(new Vector3(0, -.52f, 0), .78f, .78f, 1.04f, 12, Cl(.82f, .74f, .55f)); k.Pop();
                        }
                        else
                        {
                            float top = sp.H - .4f; k.Box(new Vector3(cx, top, 0), new Vector3(2.6f, .3f, .3f), WoodD);
                            for (int s2 = -1; s2 <= 1; s2 += 2) k.Box(new Vector3(cx + s2 * 1.2f, (fy + top) * .5f, 0), new Vector3(.22f, top - fy, .22f), WoodD);
                            float by = Mathf.Max(fy + .5f, top - 2.0f);
                            k.Prism(new Vector3(cx, by, 0), .75f, .52f, 1.2f, 12, Cl(.32f, .36f, .3f)); k.Prism(new Vector3(cx, by + 1.2f, 0), .52f, .3f, .3f, 12, Cl(.32f, .36f, .3f));
                            k.Prism(new Vector3(cx, by + .25f, 0), .69f, .68f, .08f, 12, Cl(.42f, .46f, .36f), 0, 1, 1, false);
                            k.Beam(new Vector3(cx, by + 1.5f, 0), new Vector3(cx, top, 0), .1f, .1f, Cl(.25f, .25f, .25f));
                            k.Beam(new Vector3(cx - 1.4f, by + .5f, 0), new Vector3(cx - .8f, by + .5f, 0), .2f, .2f, Wood);   // 撞木
                        }
                    }
                    break;
                case StructureKind.Granary:
                    for (int i = 0; i < 4; i++) { float x = c.F(-hw + 1.6f, hw - 1.6f), z = c.F(-hd + 1.6f, hd - 1.6f); if (Place(c, 0, x, z, 1.4f, 1.4f)) k.Ellipsoid(new Vector3(x, y0, z), new Vector3(1.4f, c.F(.6f, 1.1f), 1.4f), Cl(.72f, .6f, .3f), 8, 4); }
                    for (int i = 0; i < 10; i++) { float x = c.F(-hw + .9f, hw - .9f), z = c.F(-hd + .9f, hd - .9f); if (Place(c, 0, x, z, .35f, .35f)) Sack(k, new Vector3(x, y0, z)); }
                    break;
                case StructureKind.Stable:
                    {
                        int nst = Mathf.Max(1, Mathf.FloorToInt((hw * 2 - 1) / 2.4f));
                        for (int i = 0; i <= nst; i++) { float x = -hw + .5f + i * (hw * 2 - 1) / nst; k.Box(new Vector3(x, y0 + .55f, hd - 1.6f), new Vector3(.12f, 1.1f, 2.2f), Plank); }
                        for (int i = 0; i < nst; i++) { float x = -hw + .5f + (i + .5f) * (hw * 2 - 1) / nst; k.Box(new Vector3(x, y0 + .4f, hd - .8f), new Vector3(1.6f, .35f, .45f), WoodD); if (c.R.Next(2) == 0) k.Ellipsoid(new Vector3(x + .3f, y0, hd - 1.9f), new Vector3(.8f, .5f, .7f), Cl(.72f, .62f, .32f), 6, 4); }
                    }
                    break;
                case StructureKind.Smithy:
                    {
                        Vector3 fp = new Vector3(hw - 1.4f, y0, hd - 1.3f); Vector3 fsz = new Vector3(1.8f, 1f, 1.5f);
                        foreach (var b in s.Boxes) if (b.Y0 < .05f && b.Y1 < 1.5f && b.HW >= 1f) { Vector3 fbp; Quaternion fbr; BoxLocal(s, b, out fbp, out fbr, out fsz); fp = new Vector3(fbp.x, y0, fbp.z); fsz.y = b.Y1 - .1f; }
                        Place(c, 0, fp.x, fp.z, fsz.x * .5f, fsz.z * .5f);
                        k.Box(fp + new Vector3(0, fsz.y * .5f, 0), fsz, Cl(.4f, .33f, .3f));
                        int sb = k.Sub; k.Sub = 1; k.Box(fp + new Vector3(0, fsz.y + .02f, 0), new Vector3(fsz.x * .6f, .06f, fsz.z * .6f), Cl(1f, .4f, .12f)); k.Sub = sb;
                        if (!c.Dmg || c.R.Next(2) == 0) { Glow(c.T, fp + new Vector3(0, 1.3f, 0), 2.6f, new Color(1f, .4f, .12f, .65f), true); Glow(c.T, fp + new Vector3(0, 1.1f, 0), 1.2f, new Color(1f, .7f, .3f, .8f), true); }
                        Vector3 ap = new Vector3(hw - 3.4f, y0, hd - 2.4f); if (Place(c, 0, ap.x, ap.z, .5f, .5f)) { k.Prism(ap, .35f, .32f, .5f, 8, WoodD); k.Box(ap + new Vector3(0, .65f, 0), new Vector3(.8f, .3f, .35f), Cl(.18f, .18f, .2f)); k.Box(ap + new Vector3(.45f, .7f, 0), new Vector3(.3f, .15f, .2f), Cl(.18f, .18f, .2f)); }
                        Vector3 bp = new Vector3(hw - 1.2f, y0, hd - 3.2f); if (Place(c, 0, bp.x, bp.z, .5f, .5f)) { Barrel(k, bp, .42f, .8f, Wood); k.Prism(bp + new Vector3(0, .78f, 0), .38f, .38f, .02f, 8, Cl(.08f, .12f, .15f)); }
                        k.Box(new Vector3(-(hw - .6f), y0 + 1.6f, 0), new Vector3(.1f, .1f, Mathf.Min(3f, hd)), WoodD);
                        for (int i = 0; i < 4; i++) k.Box(new Vector3(-(hw - .66f), y0 + 1.3f, -1f + i * .6f), new Vector3(.05f, .6f, .12f), Cl(.25f, .25f, .27f));
                        for (int i = 0; i < 6; i++) k.Ellipsoid(new Vector3(hw - 2.6f + c.F(-.4f, .4f), y0, hd - .9f + c.F(-.2f, .2f)), new Vector3(.4f, .25f, .3f), Cl(.1f, .1f, .11f), 5, 3);
                    }
                    break;
                case StructureKind.Workshop:
                    {
                        if (Place(c, 0, hw * .3f, 0, 1.3f, .5f)) { Table(k, new Vector3(hw * .3f, y0, 0), 2.4f, .9f, .85f, Wood); k.Box(new Vector3(hw * .3f - .5f, y0 + .9f, 0), new Vector3(.6f, .1f, .2f), Plank); }
                        Color[] dye = { Cl(.2f, .28f, .55f), Cl(.6f, .15f, .12f), Cl(.75f, .6f, .25f), Cl(.25f, .45f, .35f) };
                        if (Place(c, 0, -hw * .2f, hd - 1.2f, 1.6f, .4f)) { k.Box(new Vector3(-hw * .2f, y0 + 2.2f, hd - 1.2f), new Vector3(3.2f, .08f, .08f), WoodD); for (int i = 0; i < 4; i++) k.Box(new Vector3(-hw * .2f - 1.2f + i * .8f, y0 + 1.5f, hd - 1.2f), new Vector3(.6f, 1.4f, .03f), dye[c.RV.Next(dye.Length)]); }
                        for (int i = 0; i < 4; i++) { float x = c.F(-hw + 1, hw - 1), z = c.F(-hd + 1, hd - 1); if (Place(c, 0, x, z, .45f, .45f)) Barrel(k, new Vector3(x, y0, z), .4f, .9f, Wood); }
                    }
                    break;
                case StructureKind.Warehouse:
                    for (int i = 0; i < 12; i++)
                    {
                        float x = c.F(-hw + 1.1f, hw - 1.1f), z = c.F(-hd + 1.1f, hd - 1.1f); float sz = c.F(.7f, 1.1f); if (!Place(c, 0, x, z, sz * .55f, sz * .55f)) continue;
                        int st = 1 + c.R.Next(3); for (int q = 0; q < st; q++) { if (i % 3 == 2) { Sack(k, new Vector3(x, y0 + q * .5f, z)); continue; } Crate(k, new Vector3(x, y0 + q * sz, z), sz * (1 - q * .05f), Mul(Plank, c.F(.9f, 1.2f))); }
                    }
                    break;
                case StructureKind.AncestralHall:
                    {
                        float z = hd - 1.1f; k.Box(new Vector3(0, y0 + .5f, z), new Vector3(Mathf.Min(5f, hw * 1.4f), 1f, 1f), Cl(.3f, .12f, .09f));
                        for (int tier = 0; tier < 3; tier++) for (int i = -3 + tier; i <= 3 - tier; i++) k.Box(new Vector3(i * .5f, y0 + 1.25f + tier * .55f, z + .2f - tier * .12f), new Vector3(.22f, .55f, .06f), Lacquer);
                        Altar(c, new Vector3(0, y0, z - 1.8f), 2.4f, .8f, .95f, true);
                        for (int i = 0; i < 3; i++) Cushion(k, new Vector3((i - 1) * 1.1f, y0, z - 3.2f), Cl(.6f, .15f, .1f));
                    }
                    break;
                case StructureKind.Shrine:
                    {
                        float z = hd - 1.2f; k.Push(new Vector3(0, y0 + .5f, z), Quaternion.identity); k.Box(new Vector3(0, -.25f, 0), new Vector3(1.6f, .5f, 1f), Cl(.45f, .14f, .1f)); EarthGod(c, Mathf.Min(1.6f, sp.H * .5f)); k.Pop();
                        Altar(c, new Vector3(0, y0, z - 1.3f), 1.4f, .6f, .85f, true);
                    }
                    break;
                case StructureKind.Gate:
                case StructureKind.CornerTower:
                    break;
                default:
                    for (int f = 0; f < floors; f++) FurnishHome(c, f, FY(f));
                    break;
            }
        }

        /// <summary>民居/客房: 床、桌凳、柜子、灶台、缸; 僧寮则是几张床铺与蒲团、小佛龛。</summary>
        static void FurnishHome(Ctx c, int f, float fy)
        {
            var k = c.K; float hw = c.Hw, hd = c.Hd; bool monk = c.Temple; Color quilt = monk ? Cl(.72f, .55f, .22f) : c.Pick(new[] { Cl(.25f, .32f, .5f), Cl(.55f, .2f, .16f), Cl(.4f, .45f, .3f) });
            int beds = monk ? Mathf.Max(2, Mathf.FloorToInt((hw * 2 - 2) / 2.2f)) : 1;
            for (int i = 0; i < beds; i++)
            {
                float x = monk ? -hw + 1.6f + i * 2.2f : hw - 1.4f, z = hd - 1.6f; if (Place(c, f, x, z, .8f, 1.1f)) Bed(k, new Vector3(x, fy, z), 1.4f, 2.1f, WoodD, quilt);
                if (monk && Place(c, f, x, z - 1.8f, .35f, .35f)) Cushion(k, new Vector3(x, fy, z - 1.8f), Cl(.78f, .58f, .2f));
            }
            if (monk)
            {
                if (Place(c, f, hw - 1f, -.5f, .5f, .7f)) { Table(k, new Vector3(hw - 1f, fy, -.5f), .8f, 1.2f, .9f, Cl(.42f, .14f, .1f)); k.Push(new Vector3(hw - 1f, fy + .9f, -.5f), Quaternion.Euler(0, 90, 0)); SeatedBuddha(c, .7f, 2, false); k.Pop(); Candle(c, new Vector3(hw - 1f, fy + .9f, -1f), .15f); }
                return;
            }
            float tx = c.F(-hw * .3f, hw * .3f), tz = c.F(-hd * .2f, hd * .25f);
            if (Place(c, f, tx, tz, 1f, 1f))
            {
                var p = new Vector3(tx, fy, tz);
                if (c.Dmg && c.R.Next(2) == 0) { k.Push(p + new Vector3(0, .45f, 0), Quaternion.Euler(80, c.F(0, 360), 0)); Table(k, Vector3.zero, 1f, .8f, .8f, Wood); k.Pop(); }
                else Table(k, p, 1f, .8f, .8f, Wood);
                for (int i = 0; i < 3; i++) { float a = i * 2.1f + .4f; Stool(k, p + new Vector3(Mathf.Cos(a) * .85f, 0, Mathf.Sin(a) * .75f), WoodD); }
                if (c.R.Next(2) == 0) k.Prism(p + new Vector3(.2f, .8f, 0), .09f, .07f, .1f, 6, Cl(.85f, .85f, .8f));
            }
            if (Place(c, f, -(hw - .9f), -(hd * .25f), .35f, .55f)) Cabinet(k, new Vector3(-(hw - .9f), fy, -(hd * .25f)), .6f, 1f, 1.6f, WoodD);
            if (f == 0)
            {
                float sx = -(hw - 1.4f), sz = hd - 1.1f;
                if (Place(c, f, sx, sz, .85f, .5f)) Stove(c, new Vector3(sx, fy, sz));
                else if (Place(c, f, hw - 1.3f, -(hd - 1.6f) + .2f, .85f, .5f)) Stove(c, new Vector3(hw - 1.3f, fy, -(hd - 1.8f)));
                for (int i = 0; i < 2; i++) { float x = c.F(-hw + .8f, hw - .8f), z = c.F(-hd + .8f, hd - .8f); if (Place(c, f, x, z, .35f, .35f)) Jar(k, new Vector3(x, fy, z), .3f, .65f, Cl(.3f, .22f, .16f)); }
                if (c.S.Kind == StructureKind.Farmhouse) { float x = c.F(-hw + 1, hw - 1), z = c.F(-hd + 1, hd - 1); if (Place(c, f, x, z, .8f, .7f)) k.Ellipsoid(new Vector3(x, fy, z), new Vector3(.9f, .6f, .7f), Cl(.72f, .62f, .32f), 6, 4); }
            }
            else if (Place(c, f, hw - 1f, -(hd - 1.2f), .5f, .4f)) Cabinet(k, new Vector3(hw - 1f, fy, -(hd - 1.2f)), .9f, .6f, .8f, Wood);
        }

        // ================================================================ 外部附加物
        static void Extras(Ctx c, Spec sp)
        {
            var k = c.K; var s = c.S; float hw = sp.W * .5f, hd = sp.D * .5f, H = sp.H, doorH = Mathf.Min(2.8f, H - .4f);
            switch (s.Kind)
            {
                case StructureKind.Shop:
                    {
                        // 前檐(挑出的小坡顶) + 两根檐柱
                        float y = doorH + .5f, ext = 1.5f;
                        k.Box(new Vector3(0, y, -(hd + ext * .5f)), new Vector3(Mathf.Min(sp.W - .6f, sp.DoorW + 4f), .14f, ext + .2f), sp.Roof, Quaternion.Euler(-12, 0, 0));
                        for (int s2 = -1; s2 <= 1; s2 += 2) { k.Box(new Vector3(s2 * Mathf.Min(hw - .5f, sp.DoorW * .5f + 1.8f), (y - .2f) * .5f, -(hd + ext - .1f)), new Vector3(.14f, y - .2f, .14f), sp.Beam); }
                        // 竖招牌
                        float sx = Mathf.Min(hw - .4f, sp.DoorW * .5f + .7f);
                        k.Box(new Vector3(sx, 1.1f, -(hd + .35f)), new Vector3(.08f, 2.2f, .08f), sp.Beam);
                        string sign = sp.Plaque ?? "杂货"; if (sign.Length > 4) sign = sign.Substring(0, 4);
                        k.Box(new Vector3(sx, 1.7f, -(hd + .55f)), new Vector3(.55f, sign.Length * .5f + .3f, .06f), Cl(.82f, .72f, .48f));
                        if (SignText) Text(c.T, Vert(sign), new Vector3(sx, 1.7f, -(hd + .6f)), Quaternion.identity, .45f, sign.Length * .5f + .1f, Cl(.15f, .1f, .08f));
                        // 门板(卸下靠墙)
                        for (int i = 0; i < 4; i++) k.Box(new Vector3(-sx - .2f - i * .14f, 1.15f, -(hd + .25f + i * .05f)), new Vector3(.32f, 2.3f, .05f), Mul(Plank, c.F(.9f, 1.1f)), Quaternion.Euler(-8, 0, 0));
                    }
                    break;
                case StructureKind.Restaurant:
                    {
                        // 酒旗
                        float px = -(hw + .6f), pz = -(hd + .3f), top = Mathf.Min(H + 1.2f, H + sp.RoofH * .6f);
                        k.Prism(new Vector3(px, 0, pz), .09f, .07f, top, 6, sp.Beam);
                        k.Box(new Vector3(px - .55f, top - .1f, pz), new Vector3(1.2f, .06f, .06f), sp.Beam);
                        k.Box(new Vector3(px - .6f, top - 1.3f, pz), new Vector3(.95f, 2.3f, .04f), Cl(.82f, .72f, .5f));
                        k.Box(new Vector3(px - .6f, top - .25f, pz), new Vector3(.97f, .22f, .05f), Cl(.6f, .1f, .08f));
                        Text(c.T, s.Name.Contains("茶") ? "茶" : "酒", new Vector3(px - .6f, top - 1.35f, pz - .04f), Quaternion.identity, .8f, .9f, Cl(.12f, .08f, .06f));
                        for (int i = 0; i < 4; i++) Lantern(c, new Vector3(Mathf.Lerp(-hw + .8f, hw - .8f, i / 3f), BuildingShell.StoryH * sp.Floors - .9f, -(hd + 1f)), .9f, !c.Dmg || i % 2 == 0);
                    }
                    break;
                case StructureKind.Inn:
                    {
                        float sx = -(hw - .2f); string sign = sp.Plaque ?? "客栈";
                        k.Box(new Vector3(sx, 2.4f, -(hd + .3f)), new Vector3(.7f, sign.Length * .55f + .3f, .08f), Lacquer);
                        if (SignText) Text(c.T, Vert(sign), new Vector3(sx, 2.4f, -(hd + .36f)), Quaternion.identity, .55f, sign.Length * .55f + .1f, new Color(1f, .84f, .45f));
                    }
                    break;
                case StructureKind.Smithy:
                    {
                        float cx = hw - 1.4f, cz = hd - 1.3f, top = H + sp.RoofH + 1.4f;
                        foreach (var b in s.Boxes) if (b.Y1 > top - .01f || b.Y1 > H + sp.RoofH + .5f) { Vector3 bp; Quaternion br; Vector3 bs; BoxLocal(s, b, out bp, out br, out bs); cx = bp.x; cz = bp.z; top = b.Y1; }
                        k.BoxT(new Vector3(cx, 1.1f, cz), .55f, .55f, .4f, .4f, top - 1.1f, Cl(.36f, .32f, .3f));
                        k.Box(new Vector3(cx, top, cz), new Vector3(1f, .2f, 1f), Cl(.3f, .27f, .25f));
                        Smoke(c.T, new Vector3(cx, top + .2f, cz), .5f, false);
                        // 门口一堆柴与炉光
                        for (int i = 0; i < 5; i++) k.Prism(new Vector3(-hw + .3f + i * .22f, .1f, -(hd + .8f)), .1f, .1f, 1.2f, 6, Wood);
                    }
                    break;
                case StructureKind.Granary:
                    for (int s2 = -1; s2 <= 1; s2 += 2) for (int i = 0; i < 3; i++) k.Box(new Vector3(s2 * (hw + .01f), H - .9f, Mathf.Lerp(-hd + 1.5f, hd - 1.5f, i / 2f)), new Vector3(.05f, .45f, .6f), Cl(.12f, .1f, .09f));
                    break;
                case StructureKind.Temple:
                    if (s.Name.Contains("山门")) for (int s2 = -1; s2 <= 1; s2 += 2) StoneLion(c, new Vector3(s2 * (sp.DoorW * .5f + 1.6f), 0, -(hd + 1.4f)), s2);
                    break;
                case StructureKind.Yamen:
                case StructureKind.Gate:
                case StructureKind.AncestralHall:
                    if (s.Kind == StructureKind.Yamen && !s.Name.Contains("大门")) break;
                    for (int s2 = -1; s2 <= 1; s2 += 2) StoneLion(c, new Vector3(s2 * (sp.DoorW * .5f + 1.6f), 0, -(hd + 1.4f)), s2);
                    if (s.Kind == StructureKind.Gate && c.Temple && !sp.Closed)
                        for (int s2 = -1; s2 <= 1; s2 += 2) { k.Push(new Vector3(s2 * (hw - 1.6f), .13f, .3f), Quaternion.Euler(0, s2 * 90, 0)); KingFigure(c, Mathf.Min(3.6f, H - .6f), s2 < 0 ? 4 : 5, false); k.Pop(); }
                    if (s.Kind == StructureKind.Yamen) { k.Box(new Vector3(hw * .6f, .9f, -(hd + 1f)), new Vector3(.9f, 1.8f, .3f), WoodD); k.Push(new Vector3(hw * .6f, 1.6f, -(hd + 1f)), Quaternion.Euler(0, 0, 90)); k.Prism(new Vector3(0, -.35f, 0), .5f, .5f, .7f, 10, Cl(.55f, .12f, .1f)); k.Pop(); }
                    break;
            }
        }

        static void StoneLion(Ctx c, Vector3 p, int side)
        {
            var k = c.K; Color st = Cl(.52f, .52f, .5f);
            k.BoxT(p, .55f, .75f, .5f, .7f, .7f, Mul(st, .85f));
            k.Push(p + new Vector3(0, .7f, 0), Quaternion.Euler(0, side * -10, 0));
            k.Ellipsoid(new Vector3(0, .45f, .15f), new Vector3(.38f, .5f, .45f), st, 8, 5);
            k.Ellipsoid(new Vector3(0, 1.05f, -.15f), new Vector3(.36f, .36f, .34f), st, 8, 5);
            k.Ellipsoid(new Vector3(0, 1.05f, -.05f), new Vector3(.46f, .44f, .3f), Mul(st, .9f), 8, 5);   // 鬃毛
            k.Box(new Vector3(0, .95f, -.45f), new Vector3(.25f, .18f, .16f), Mul(st, 1.05f));
            k.Beam(new Vector3(-.2f, .5f, -.2f), new Vector3(-.22f, 0, -.35f), .16f, .16f, st); k.Beam(new Vector3(.2f, .5f, -.2f), new Vector3(.22f, 0, -.35f), .16f, .16f, st);
            k.Ellipsoid(new Vector3(side * .3f, .15f, -.45f), new Vector3(.18f, .18f, .18f), Mul(st, 1.1f), 6, 4);   // 绣球/幼狮
            k.Pop();
        }

        /// <summary>烟(铁匠铺烟囱、香炉)。粒子系统, 播放中才会冒烟。</summary>
        public static GameObject Smoke(Transform parent, Vector3 localPos, float scale, bool incense)
        {
            var g = new GameObject(incense ? "incense smoke" : "chimney smoke"); g.transform.SetParent(parent, false); g.transform.localPosition = localPos;
            var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = true; main.startLifetime = incense ? 5f : 4f; main.startSpeed = incense ? .5f : 1.2f; main.startSize = new ParticleSystem.MinMaxCurve(.8f * scale, 1.8f * scale);
            main.startColor = incense ? new Color(.62f, .66f, .72f, .22f) : new Color(.25f, .24f, .25f, .35f); main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 60; main.gravityModifier = -.03f;
            var em = ps.emission; em.rateOverTime = incense ? 3f : 5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = .2f * scale; sh.rotation = new Vector3(-90, 0, 0);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .5f, 1, 2.2f));
            var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(0, 1) }); col.color = gr;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.x = new ParticleSystem.MinMaxCurve(.15f, .5f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(-.1f, .1f);
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = DustMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return g;
        }
        static Material _dust;
        static Material DustMat { get { if (_dust == null) _dust = Mats.Glass(Color.white, true); return _dust; } }
    }
}
