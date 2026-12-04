using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 正道第六章 观星楼的动态外观(挂在场景根上, 只读 Sim.Gx, 不改模拟):
    /// · 黑甲军: 不建 ActorView(WorldView.Skip), 按兵种 × 姿势(持弓/拉弓/拔短剑/举盾/出剑/挺枪/前刺/骑兵/冲锋/校尉/床弩手)批量画(GPU instancing, Qingyun/Crowd 静止材质), 阵亡者倒地;
    /// · 箭 / 床弩矢(instancing), 床弩瞄准时的红色瞄线;
    /// · 会被打碎/打开的结构: 观星门、楼门、拒马、床弩、镇星符柱(红光符带随耐久变暗)、星锁(天井红光禁制)、大柱, 按 State 显隐;
    /// · 浑天仪(倒转的星环, 霍蚀死后停转、胜利后归位发金光)、血星引落点红圈、院子上空的血幕;
    /// · 过场镜头(GameApp.GuanxingCam: 1 开场远景推近, 2 尾声绕观星台)。
    /// </summary>
    public class GuanxingView : MonoBehaviour
    {
        // ============================================================ 实例网格
        enum M { ArcherIdle, ArcherAim, ArcherSword, ShieldIdle, ShieldStrike, SwordIdle, SpearBrace, SpearThrust, Cav, CavCharge, OfficerIdle, OfficerAim, OfficerStrike, Crew, Arrow, Bolt, Count }
        const int Kinds = (int)M.Count, MaxInst = 512;
        static Mesh[] _meshes, _allyMeshes; static Material _mat; static bool _tried;
        readonly Matrix4x4[][] _buf = new Matrix4x4[Kinds][], _abuf = new Matrix4x4[Kinds][]; readonly int[] _n = new int[Kinds], _an = new int[Kinds];

        sealed class Dyn { public Structure S; public GameObject Go, Ruin; public StructState Shown; public Material Glow; public Color GlowC; }
        readonly List<Dyn> _dyn = new List<Dyn>();
        WorldEnv _boundEnv;
        Transform _armRoot, _ring1, _ring2, _ring3; Material _armCore; Transform _armCoreT;
        Transform _star, _starFall; Material _starMat, _starFallMat;
        readonly LineRenderer[] _aim = new LineRenderer[3];
        GameObject _veil; Material _veilMat;
        System.Func<Actor, bool> _skip;

        void Start()
        {
            InitMeshes();
            for (int k = 0; k < Kinds; k++) { _buf[k] = new Matrix4x4[MaxInst]; _abuf[k] = new Matrix4x4[MaxInst]; }
            _skip = a => a.Kind == Sim.GxSoldierKind; WorldView.Skip = _skip;
            BuildArmillary();
            BuildStar();
            BuildVeil();
            for (int i = 0; i < _aim.Length; i++)
            {
                var g = new GameObject("ballistaAim" + i); g.transform.SetParent(transform, false);
                var lr = g.AddComponent<LineRenderer>(); lr.positionCount = 2; lr.widthMultiplier = .07f; lr.useWorldSpace = true; lr.sharedMaterial = Mats.Glow(new Color(1f, .2f, .15f), 2.2f, false);
                lr.shadowCastingMode = ShadowCastingMode.Off; lr.receiveShadows = false; _aim[i] = lr; g.SetActive(false);
            }
        }

        void OnDestroy() { if (WorldView.Skip == _skip) WorldView.Skip = null; }

        // ============================================================ 网格构建
        sealed class Mb
        {
            public readonly List<Vector3> V = new List<Vector3>(); public readonly List<Vector3> N = new List<Vector3>(); public readonly List<Color> C = new List<Color>(); public readonly List<Vector2> UV = new List<Vector2>(); public readonly List<int> T = new List<int>();
            static readonly Vector3[] Fn = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            public void Box(Vector3 c, Vector3 s, Color col, float e = 0, Quaternion? rot = null)
            {
                if (KitMesh.Linear) col = col.linear; var r = rot ?? Quaternion.identity; var h = s * .5f;
                for (int f = 0; f < 6; f++)
                {
                    var n = Fn[f]; Vector3 u, v;
                    if (f < 2) { u = Vector3.forward; v = Vector3.up; } else if (f < 4) { u = Vector3.right; v = Vector3.forward; } else { u = Vector3.right; v = Vector3.up; }
                    int b = V.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        float a = (k == 0 || k == 3) ? -1 : 1, bb = k < 2 ? -1 : 1;
                        V.Add(c + r * Vector3.Scale(n + u * a + v * bb, h)); N.Add(r * n); C.Add(col); UV.Add(new Vector2(0, e));
                    }
                    T.Add(b); T.Add(b + 1); T.Add(b + 2); T.Add(b); T.Add(b + 2); T.Add(b + 3);
                }
            }
            /// <summary>两点之间的方杆(兵器、四肢)。</summary>
            public void Rod(Vector3 a, Vector3 b, float w, Color col, float e = 0)
            {
                var d = b - a; float l = d.magnitude; if (l < 1e-4f) return;
                Box((a + b) * .5f, new Vector3(w, w, l), col, e, Quaternion.LookRotation(d / l, Mathf.Abs(d.y / l) > .98f ? Vector3.forward : Vector3.up));
            }
            public Mesh Make(string name)
            {
                var m = new Mesh { name = name }; m.SetVertices(V); m.SetNormals(N); m.SetColors(C); m.SetUVs(0, UV); m.SetTriangles(T, 0);
                m.RecalculateBounds(); var bb = m.bounds; bb.Expand(1f); m.bounds = bb; return m;
            }
        }

        // 军装配色: 黑甲叛军(默认) / 禁军(朱袍明光甲)。Make() 读当前配色, InitMeshes 各烘一套网格。
        static Color Armor, Armor2, Sash, Pants, Horse, Cape, ShieldC;
        static readonly Color Skin = new Color(.6f, .44f, .34f), Boot = new Color(.07f, .06f, .06f), Wood = new Color(.38f, .26f, .15f), Steel = new Color(.62f, .64f, .68f);
        static void Palette(bool ally)
        {
            if (!ally) { Armor = new Color(.11f, .11f, .13f); Armor2 = new Color(.2f, .19f, .2f); Sash = new Color(.55f, .08f, .06f); Pants = new Color(.14f, .12f, .11f); Horse = new Color(.13f, .1f, .09f); Cape = new Color(.5f, .06f, .05f); ShieldC = new Color(.3f, .08f, .06f); }
            else { Armor = new Color(.62f, .5f, .26f); Armor2 = new Color(.48f, .4f, .26f); Sash = new Color(.85f, .72f, .2f); Pants = new Color(.55f, .12f, .08f); Horse = new Color(.42f, .26f, .14f); Cape = new Color(.72f, .12f, .08f); ShieldC = new Color(.7f, .16f, .1f); }
        }

        /// <summary>一名黑甲兵(脚底为原点, +z 为面朝方向)。arms: 0 垂手 1 双手前举 2 右手前刺 3 拉弓 4 右手高举。</summary>
        static void Soldier(Mb m, int arms, bool cape, bool plume, float lean = 0)
        {
            var q = Quaternion.Euler(lean, 0, 0);
            Vector3 L(float x, float y, float z) => q * new Vector3(x, y, z);
            m.Box(new Vector3(-.12f, .42f, 0), new Vector3(.17f, .84f, .2f), Pants); m.Box(new Vector3(.12f, .42f, 0), new Vector3(.17f, .84f, .2f), Pants);
            m.Box(new Vector3(-.12f, .08f, .04f), new Vector3(.19f, .16f, .3f), Boot); m.Box(new Vector3(.12f, .08f, .04f), new Vector3(.19f, .16f, .3f), Boot);
            m.Box(L(0, .86f, 0), new Vector3(.58f, .34f, .36f), Armor2, 0, q);      // 甲裙
            m.Box(L(0, 1.24f, 0), new Vector3(.5f, .5f, .3f), Armor, 0, q);       // 胸甲
            m.Box(L(0, 1.04f, 0), new Vector3(.52f, .08f, .32f), Sash, 0, q);     // 红腰带
            m.Box(L(-.32f, 1.42f, 0), new Vector3(.2f, .14f, .3f), Armor2, 0, q); m.Box(L(.32f, 1.42f, 0), new Vector3(.2f, .14f, .3f), Armor2, 0, q);      // 披膊
            m.Box(L(0, 1.62f, .01f), new Vector3(.22f, .24f, .22f), Skin, 0, q);
            m.Box(L(0, 1.78f, 0), new Vector3(.28f, .13f, .28f), Armor, 0, q); m.Box(L(0, 1.7f, -.08f), new Vector3(.3f, .14f, .12f), Armor, 0, q);      // 兜鍪 + 顿项
            if (plume) m.Rod(L(0, 1.84f, 0), L(0, 2.12f, -.08f), .07f, Sash);
            if (cape) m.Box(L(0, 1.0f, -.22f), new Vector3(.56f, .9f, .05f), Cape, 0, q * Quaternion.Euler(-8, 0, 0));
            Vector3 sl = L(-.3f, 1.4f, 0), sr = L(.3f, 1.4f, 0);
            switch (arms)
            {
                case 0: m.Rod(sl, L(-.34f, .9f, .06f), .12f, Armor2); m.Rod(sr, L(.34f, .9f, .06f), .12f, Armor2); break;
                case 1: m.Rod(sl, L(-.16f, 1.2f, .5f), .12f, Armor2); m.Rod(sr, L(.16f, 1.2f, .5f), .12f, Armor2); break;
                case 2: m.Rod(sl, L(-.36f, .95f, .12f), .12f, Armor2); m.Rod(sr, L(.18f, 1.35f, .62f), .12f, Armor2); break;
                case 3: m.Rod(sl, L(-.08f, 1.45f, .68f), .12f, Armor2); m.Rod(sr, L(.06f, 1.5f, .1f), .12f, Armor2); break;
                default: m.Rod(sl, L(-.36f, .95f, .12f), .12f, Armor2); m.Rod(sr, L(.36f, 1.95f, .1f), .12f, Armor2); break;
            }
        }

        static void Bow(Mb m, Vector3 grip, bool drawn)
        {
            m.Rod(grip + new Vector3(0, .62f, -.12f), grip, .05f, Wood); m.Rod(grip, grip + new Vector3(0, -.62f, -.12f), .05f, Wood);
            var nock = drawn ? grip + new Vector3(.04f, .02f, -.6f) : grip + new Vector3(0, 0, -.16f);
            m.Rod(grip + new Vector3(0, .6f, -.12f), nock, .015f, new Color(.8f, .78f, .7f)); m.Rod(nock, grip + new Vector3(0, -.6f, -.12f), .015f, new Color(.8f, .78f, .7f));
            if (drawn) m.Rod(nock, grip + new Vector3(0, .02f, .2f), .025f, Wood, .2f);
        }

        static Mesh Make(M k)
        {
            var m = new Mb();
            switch (k)
            {
                case M.ArcherIdle: Soldier(m, 0, false, false); Bow(m, new Vector3(-.36f, .95f, .1f), false); m.Box(new Vector3(.22f, 1.25f, -.22f), new Vector3(.16f, .5f, .14f), Wood); break;      // 箭壶
                case M.ArcherAim: Soldier(m, 3, false, false); Bow(m, new Vector3(-.08f, 1.45f, .7f), true); m.Box(new Vector3(.22f, 1.25f, -.22f), new Vector3(.16f, .5f, .14f), Wood); break;
                case M.ArcherSword: Soldier(m, 2, false, false); m.Rod(new Vector3(.18f, 1.35f, .62f), new Vector3(.2f, 1.45f, 1.25f), .05f, Steel, .3f); break;
                case M.ShieldIdle: Soldier(m, 1, false, true); m.Box(new Vector3(-.05f, 1.05f, .56f), new Vector3(.72f, 1.15f, .08f), ShieldC); m.Box(new Vector3(-.05f, 1.1f, .61f), new Vector3(.2f, .2f, .04f), Steel, .2f); m.Rod(new Vector3(.34f, .9f, .06f), new Vector3(.4f, .3f, .4f), .05f, Steel); break;
                case M.ShieldStrike: Soldier(m, 2, false, true); m.Box(new Vector3(-.25f, 1.05f, .45f), new Vector3(.72f, 1.15f, .08f), ShieldC, 0, Quaternion.Euler(0, -20, 0)); m.Rod(new Vector3(.18f, 1.35f, .62f), new Vector3(.2f, 1.4f, 1.4f), .06f, Steel, .3f); break;
                case M.SwordIdle: Soldier(m, 2, false, true); m.Rod(new Vector3(.18f, 1.35f, .62f), new Vector3(.24f, 1.9f, 1.0f), .06f, Steel, .3f); break;
                case M.SpearBrace: Soldier(m, 1, false, false, 8); m.Rod(new Vector3(.05f, 1.0f, -1.2f), new Vector3(0, 1.3f, 2.4f), .06f, Wood); m.Rod(new Vector3(0, 1.3f, 2.4f), new Vector3(0, 1.33f, 2.8f), .08f, Steel, .3f); break;
                case M.SpearThrust: Soldier(m, 1, false, false, 16); m.Rod(new Vector3(.05f, 1.1f, -.4f), new Vector3(0, 1.3f, 3.3f), .06f, Wood); m.Rod(new Vector3(0, 1.3f, 3.3f), new Vector3(0, 1.32f, 3.7f), .08f, Steel, .4f); break;
                case M.Cav:
                case M.CavCharge:
                {
                    bool ch = k == M.CavCharge;
                    // 马: 身、颈、头、四腿、红鞍鞯; 人骑在 y≈1.3
                    m.Box(new Vector3(0, 1.3f, 0), new Vector3(.62f, .7f, 1.9f), Horse);
                    m.Box(new Vector3(0, 1.32f, -.1f), new Vector3(.68f, .4f, .9f), Sash);
                    m.Rod(new Vector3(0, 1.5f, .8f), new Vector3(0, 2.1f, 1.25f), .34f, Horse); m.Box(new Vector3(0, 2.05f, 1.5f), new Vector3(.26f, .3f, .6f), Horse, 0, Quaternion.Euler(30, 0, 0));
                    float fa = ch ? 28 : 6;
                    foreach (var (x, z, s) in new[] { (-.2f, .7f, 1f), (.2f, .7f, -1f), (-.2f, -.75f, -1f), (.2f, -.75f, 1f) })
                        m.Rod(new Vector3(x, 1.0f, z), new Vector3(x, .05f, z + Mathf.Sin(fa * s * Mathf.Deg2Rad) * .9f), .15f, Horse);
                    m.Rod(new Vector3(0, 1.5f, -.9f), new Vector3(0, .8f, -1.2f), .1f, Ink);      // 尾
                    // 骑手
                    var o = new Vector3(0, .9f, -.05f); var lq = Quaternion.Euler(ch ? 14 : 0, 0, 0);
                    m.Box(o + lq * new Vector3(0, 1.0f, 0), new Vector3(.5f, .5f, .3f), Armor, 0, lq); m.Box(o + lq * new Vector3(0, .8f, 0), new Vector3(.52f, .08f, .32f), Sash, 0, lq);
                    m.Box(o + lq * new Vector3(0, 1.38f, .02f), new Vector3(.22f, .24f, .22f), Skin, 0, lq); m.Box(o + lq * new Vector3(0, 1.54f, 0), new Vector3(.28f, .13f, .28f), Armor, 0, lq);
                    m.Rod(o + new Vector3(0, 1.6f, 0), o + new Vector3(0, 1.9f, -.1f), .07f, Sash);
                    m.Rod(o + new Vector3(-.2f, .75f, .1f), o + new Vector3(-.36f, .1f, .25f), .14f, Pants); m.Rod(o + new Vector3(.2f, .75f, .1f), o + new Vector3(.36f, .1f, .25f), .14f, Pants);
                    m.Rod(o + new Vector3(.3f, 1.15f, 0), o + new Vector3(.3f, .95f, .45f), .12f, Armor2); m.Rod(o + new Vector3(-.3f, 1.15f, 0), o + new Vector3(-.2f, .9f, .4f), .12f, Armor2);
                    var la = o + new Vector3(.32f, .95f, .4f); var tip = ch ? la + new Vector3(-.15f, -.15f, 3.2f) : la + new Vector3(0, 2.6f, .9f);
                    m.Rod(la - (tip - la).normalized * 1f, tip, .06f, Wood); m.Rod(tip, tip + (tip - la).normalized * .4f, .08f, Steel, .4f);
                    break;
                }
                case M.OfficerIdle: Soldier(m, 4, true, true); m.Rod(new Vector3(.36f, 1.95f, .1f), new Vector3(.4f, 2.75f, .25f), .06f, Steel, .3f); break;
                case M.OfficerAim: Soldier(m, 3, true, true); Bow(m, new Vector3(-.08f, 1.45f, .7f), true); break;
                case M.OfficerStrike: Soldier(m, 2, true, true); m.Rod(new Vector3(.18f, 1.35f, .62f), new Vector3(.2f, 1.45f, 1.35f), .06f, Steel, .3f); break;
                case M.Crew: Soldier(m, 1, false, false, 10); break;
                case M.Arrow:
                    m.Rod(new Vector3(0, 0, -.45f), new Vector3(0, 0, .45f), .03f, new Color(.5f, .38f, .22f), .5f); m.Rod(new Vector3(0, 0, .45f), new Vector3(0, 0, .55f), .05f, Steel, .8f);
                    m.Box(new Vector3(0, 0, -.4f), new Vector3(.01f, .1f, .14f), new Color(.9f, .85f, .8f), .5f); break;
                default:
                    m.Rod(new Vector3(0, 0, -1.1f), new Vector3(0, 0, 1.1f), .09f, new Color(.45f, .32f, .2f), .5f); m.Rod(new Vector3(0, 0, 1.1f), new Vector3(0, 0, 1.45f), .16f, Steel, .9f);
                    m.Box(new Vector3(0, 0, -1f), new Vector3(.02f, .28f, .3f), new Color(.6f, .1f, .08f), .5f); break;
            }
            return m.Make("gx_" + k);
        }
        static readonly Color Ink = new Color(.06f, .05f, .05f);

        static void InitMeshes()
        {
            if (_tried) return; _tried = true;
            var sh = Shader.Find("Qingyun/Crowd");
            if (sh == null || !sh.isSupported || !SystemInfo.supportsInstancing) { Debug.LogWarning("[Qingyun] GuanxingView: Qingyun/Crowd unavailable — soldiers not drawn"); return; }
            _mat = new Material(sh) { enableInstancing = true, name = "gx_soldier" }; _mat.SetFloat("_Anim", 0);
            _meshes = new Mesh[Kinds]; Palette(false); for (int k = 0; k < Kinds; k++) _meshes[k] = Make((M)k);
            _allyMeshes = new Mesh[Kinds]; Palette(true); for (int k = 0; k < Kinds; k++) _allyMeshes[k] = k >= (int)M.Arrow ? _meshes[k] : Make((M)k);
            Palette(false);
        }

        // ============================================================ 结构(会碎/会开)
        void Bind(Sim sim)
        {
            foreach (var d in _dyn) { if (d.Go != null) Destroy(d.Go); if (d.Ruin != null) Destroy(d.Ruin); }
            _dyn.Clear(); _boundEnv = sim.Env;
            Mesh pillar = null;
            foreach (var s in sim.Env.Structures)
            {
                if (!GuanxingScene.IsDynamic(s) || s.Name == "浑天仪") continue;
                var d = new Dyn { S = s, Shown = (StructState)(-1) };
                var k = new KitMesh(); string n = s.Name;
                if (n.StartsWith("大柱"))
                {
                    var b = s.Boxes[0];
                    if (pillar == null)
                    {
                        k.Prism(Vector3.zero, .95f, .9f, .5f, 8, GuanxingScene.Marble); k.Prism(new Vector3(0, .5f, 0), .62f, .58f, b.Y1 - b.Y0 - 1.1f, 8, new Color(.55f, .1f, .07f));
                        k.Box(new Vector3(0, b.Y1 - b.Y0 - .45f, 0), new Vector3(1.6f, .5f, 1.6f), GuanxingScene.Timber);
                        var g0 = k.Build("pillarMesh", transform, TownKit.Body, TownKit.Warm); pillar = g0.GetComponent<MeshFilter>().sharedMesh; pillar.name = "gx_pillar"; Destroy(g0); k.Clear();
                    }
                    d.Go = Art.MeshObj(n, transform, pillar, TownKit.Body, new Vector3(b.X, b.Y0, -b.Z), Vector3.one);
                }
                else
                {
                    var b = s.Boxes[0]; var c = new Vector3(b.X, b.Y0, -b.Z); var rot = Quaternion.Euler(0, -b.Yaw * Mathf.Rad2Deg, 0); k.Push(c, rot);
                    float w = b.HW * 2, dd = b.HD * 2, h = b.Y1 - b.Y0;
                    if (n == "观星门" || n == "楼门")
                    {
                        Color lac = new Color(.48f, .1f, .07f), gold = new Color(.75f, .55f, .2f);
                        for (int sd = -1; sd <= 1; sd += 2)
                        {
                            k.Box(new Vector3(sd * w * .25f, h * .5f, 0), new Vector3(w * .5f - .06f, h, dd), lac);
                            for (int r = 0; r < 7; r++) for (int cc = 0; cc < 5; cc++) k.Box(new Vector3(sd * (w * .06f + cc * w * .085f), .7f + r * (h - 1.4f) / 6f, dd * .5f + .06f), new Vector3(.16f, .16f, .12f), gold);
                            k.Box(new Vector3(sd * .45f, h * .48f, dd * .5f + .1f), new Vector3(.35f, .35f, .1f), gold);
                        }
                        k.Box(new Vector3(0, h * .52f, dd * .5f + .2f), new Vector3(w * .9f, .32f, .22f), new Color(.3f, .2f, .12f));      // 门闩
                    }
                    else if (n == "拒马")
                    {
                        k.Rod2(new Vector3(-w * .5f, .7f, 0), new Vector3(w * .5f, .7f, 0), .18f, GuanxingScene.Timber);
                        for (float u = -w * .5f + .4f; u <= w * .5f - .3f; u += 1.1f)
                        { k.Rod2(new Vector3(u, 0, -.9f), new Vector3(u, 1.6f, .9f), .12f, new Color(.4f, .28f, .16f)); k.Rod2(new Vector3(u, 0, .9f), new Vector3(u, 1.6f, -.9f), .12f, new Color(.4f, .28f, .16f)); }
                    }
                    else if (n.StartsWith("床弩"))
                    {
                        var wd = new Color(.36f, .24f, .14f);
                        k.Box(new Vector3(0, .35f, 0), new Vector3(w, .3f, dd), wd); foreach (var (x, z) in new[] { (-.9f, -1.3f), (.9f, -1.3f), (-.9f, 1.3f), (.9f, 1.3f) }) k.Box(new Vector3(x, .2f, z), new Vector3(.25f, .4f, .25f), wd);
                        k.Box(new Vector3(0, 1.0f, 0), new Vector3(.4f, .3f, dd + .6f), wd);
                        k.Rod2(new Vector3(0, 1.15f, 1.2f), new Vector3(-1.9f, 1.25f, .4f), .16f, wd); k.Rod2(new Vector3(0, 1.15f, 1.2f), new Vector3(1.9f, 1.25f, .4f), .16f, wd);
                        k.Rod2(new Vector3(-1.9f, 1.25f, .4f), new Vector3(0, 1.2f, -.9f), .03f, new Color(.8f, .78f, .7f)); k.Rod2(new Vector3(1.9f, 1.25f, .4f), new Vector3(0, 1.2f, -.9f), .03f, new Color(.8f, .78f, .7f));
                        k.Rod2(new Vector3(0, 1.3f, -.9f), new Vector3(0, 1.3f, 1.9f), .09f, new Color(.45f, .32f, .2f)); k.Rod2(new Vector3(0, 1.3f, 1.9f), new Vector3(0, 1.3f, 2.3f), .16f, new Color(.62f, .64f, .68f));
                    }
                    else if (n.StartsWith("星锁"))
                    {
                        var bar = new Color(.25f, .05f, .05f);
                        for (float u = -w * .5f; u <= w * .5f + .01f; u += 1.6f) { k.Box(new Vector3(u, h * .5f, 0), new Vector3(.16f, h, dd), bar); k.Box(new Vector3(0, h * .5f, u), new Vector3(w, h, .16f), bar); }
                        d.GlowC = new Color(1f, .15f, .12f); d.Glow = Mats.Glow(d.GlowC, 1.3f, false); d.Glow.mainTexture = FormationFx.RuneTex;
                    }
                    else if (n.StartsWith("镇星符柱"))
                    {
                        k.Prism(Vector3.zero, 1.1f, 1.0f, .5f, 8, GuanxingScene.Marble); k.Prism(new Vector3(0, .5f, 0), .78f, .7f, h - .9f, 8, new Color(.16f, .14f, .15f));
                        k.Prism(new Vector3(0, h - .4f, 0), .95f, .6f, .5f, 8, GuanxingScene.Bronze);
                        for (int f = 0; f < 4; f++) { float a = f * 90 + 45; var dir = Quaternion.Euler(0, a, 0) * Vector3.forward; k.Box(dir * .74f + new Vector3(0, h * .55f, 0), new Vector3(.36f, 1.6f, .03f), new Color(.85f, .75f, .45f), Quaternion.Euler(0, a, 0)); }      // 黄符
                        d.GlowC = new Color(1f, .16f, .1f); d.Glow = Mats.Glow(d.GlowC, 1.4f, false);
                    }
                    k.Pop();
                    d.Go = k.Build(n, transform, TownKit.Body, TownKit.Warm);
                    if (d.Glow != null)
                    {
                        if (n.StartsWith("星锁")) { var q = Prim.Make(PrimitiveType.Quad, d.Go.transform, d.Glow, c + Vector3.up * (h + .05f), new Vector3(w, dd, 1), "seal"); q.transform.rotation = Quaternion.Euler(90, 0, 0); var q2 = Prim.Make(PrimitiveType.Quad, d.Go.transform, d.Glow, c + Vector3.up * (h * .5f), new Vector3(w, dd, 1), "seal2"); q2.transform.rotation = Quaternion.Euler(-90, 0, 0); }
                        else { Prim.Make(PrimitiveType.Cylinder, d.Go.transform, d.Glow, c + Vector3.up * (h * .62f), new Vector3(1.72f, .9f, 1.72f), "band"); var halo = Prim.Make(PrimitiveType.Quad, d.Go.transform, Mats.Glow(d.GlowC, 1.6f), c + Vector3.up * (h + 1.2f), Vector3.one * 3.2f, "halo"); halo.AddComponent<Billboard>(); }
                    }
                    // 碎后残骸(门: 碎木板; 符柱: 断桩; 其余: 散木)
                    if (!n.StartsWith("星锁"))
                    {
                        var kr = new KitMesh(); var rnd = new System.Random(s.Id); kr.Push(c, rot);
                        if (n.StartsWith("镇星符柱")) kr.Prism(Vector3.zero, 1.1f, 1.0f, .5f, 8, GuanxingScene.Marble);
                        int pieces = n.EndsWith("门") ? 10 : 6;
                        for (int i = 0; i < pieces; i++)
                        {
                            float px = ((float)rnd.NextDouble() - .5f) * (w + 2), pz = ((float)rnd.NextDouble() - .5f) * (dd + 3);
                            kr.Box(new Vector3(px, .15f, pz), new Vector3(.4f + (float)rnd.NextDouble() * .8f, .25f, 1f + (float)rnd.NextDouble() * 1.6f), n.EndsWith("门") ? new Color(.4f, .09f, .06f) : n.StartsWith("镇星符柱") ? new Color(.18f, .16f, .17f) : new Color(.36f, .25f, .14f), Quaternion.Euler(0, (float)rnd.NextDouble() * 180, (float)rnd.NextDouble() * 20));
                        }
                        kr.Pop(); d.Ruin = kr.Build(n + "_ruin", transform, TownKit.Body, TownKit.Warm); d.Ruin.SetActive(false);
                    }
                }
                _dyn.Add(d);
            }
        }

        void Structures(Sim sim, float t)
        {
            foreach (var d in _dyn)
            {
                var s = d.S; bool gone = s.State == StructState.Destroyed;
                if (d.Shown != s.State)
                {
                    d.Shown = s.State;
                    if (d.Go != null && d.Go.activeSelf == gone) d.Go.SetActive(!gone);
                    if (d.Ruin != null && d.Ruin.activeSelf != gone) d.Ruin.SetActive(gone);
                }
                if (!gone && d.Glow != null)
                {
                    float hk = s.MaxHp > 0 && !s.Indestructible ? Mathf.Clamp01(s.Hp / s.MaxHp) : 1;
                    float k = (s.Name.StartsWith("星锁") ? .9f + .35f * Mathf.Sin(t * 2.2f + s.Id) : .7f + 1.1f * hk + .3f * Mathf.Sin(t * 5f + s.Id));
                    d.Glow.SetColor("_Color", new Color(d.GlowC.r * k, d.GlowC.g * k, d.GlowC.b * k, 1));
                    if (s.Name.StartsWith("星锁")) d.Glow.mainTextureOffset = new Vector2(t * .05f, 0);
                }
            }
        }

        // ============================================================ 浑天仪 / 血星 / 血幕
        void BuildArmillary()
        {
            var a = GuanxingPlan.Armillary; var c = new Vector3(a.X, a.Y, -a.Z);
            _armRoot = Prim.Empty("armillary", transform).transform; _armRoot.position = c;
            var k = new KitMesh();
            k.Box(new Vector3(0, .7f, 0), new Vector3(7, 1.4f, 7), GuanxingScene.Marble);
            foreach (var (x, z) in new[] { (1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f) }) k.Rod2(new Vector3(x * 2.6f, 1.4f, z * 2.6f), new Vector3(x * .4f, 3.6f, z * .4f), .28f, GuanxingScene.Bronze);      // 四龙柱
            k.Build("base", _armRoot, TownKit.Body, TownKit.Warm);
            Mesh Ring(float r, float w)
            {
                var kr = new KitMesh(); const int n = 40;
                for (int i = 0; i < n; i++) { float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n; kr.Rod2(new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, 0), new Vector3(Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, 0), w, GuanxingScene.Bronze); }
                var g = kr.Build("ring", transform, TownKit.Body, TownKit.Warm); var mesh = g.GetComponent<MeshFilter>().sharedMesh; mesh.name = "gx_ring"; Destroy(g); return mesh;
            }
            var hub = Prim.Empty("hub", _armRoot).transform; hub.localPosition = new Vector3(0, 4.2f, 0);
            _ring1 = Art.MeshObj("ring1", hub, Ring(2.6f, .22f), TownKit.Body, Vector3.zero, Vector3.one).transform;
            _ring2 = Art.MeshObj("ring2", hub, Ring(2.2f, .2f), TownKit.Body, Vector3.zero, Vector3.one).transform;
            _ring3 = Art.MeshObj("ring3", hub, Ring(1.8f, .18f), TownKit.Body, Vector3.zero, Vector3.one).transform;
            _armCore = Mats.Glow(new Color(1f, .15f, .12f), 2.4f);
            _armCoreT = Prim.Make(PrimitiveType.Quad, hub, _armCore, Vector3.zero, Vector3.one * 3.4f, "core").transform; _armCoreT.gameObject.AddComponent<Billboard>();
        }

        void BuildStar()
        {
            _starMat = Mats.Glow(new Color(1f, .2f, .15f), 2f, false); _starMat.mainTexture = FormationFx.RuneTex;
            var g = new GameObject("starRing"); g.transform.SetParent(transform, false);
            var mesh = new Mesh { name = "gx_starRing" }; const int n = 48; var vs = new Vector3[(n + 1) * 2]; var uv = new Vector2[vs.Length]; var tri = new int[n * 6];
            for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2 / n; vs[i * 2] = new Vector3(Mathf.Cos(a) * .82f, 0, Mathf.Sin(a) * .82f); vs[i * 2 + 1] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); uv[i * 2] = new Vector2(i * 6f / n, 0); uv[i * 2 + 1] = new Vector2(i * 6f / n, 1); }
            for (int i = 0; i < n; i++) { int a = i * 2; tri[i * 6] = a; tri[i * 6 + 1] = a + 1; tri[i * 6 + 2] = a + 2; tri[i * 6 + 3] = a + 1; tri[i * 6 + 4] = a + 3; tri[i * 6 + 5] = a + 2; }
            mesh.vertices = vs; mesh.uv = uv; mesh.triangles = tri; mesh.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = _starMat; r.shadowCastingMode = ShadowCastingMode.Off;
            _star = g.transform; g.SetActive(false);
            _starFallMat = Mats.Glow(new Color(1f, .3f, .2f), 3f);
            _starFall = Prim.Make(PrimitiveType.Quad, transform, _starFallMat, Vector3.zero, Vector3.one * 4f, "starFall").transform; _starFall.gameObject.AddComponent<Billboard>(); _starFall.gameObject.SetActive(false);
        }

        /// <summary>院子与广场上空的血幕(楼外禁空): 一张半透明的暗红天幕, 楼身处留洞。</summary>
        void BuildVeil()
        {
            _veilMat = Mats.Glow(new Color(.55f, .05f, .05f, .5f), .55f, false); _veilMat.mainTexture = FormationFx.RuneTex;
            var g = new GameObject("bloodVeil"); g.transform.SetParent(transform, false);
            float y = GuanxingPlan.CWallH + 2.6f, x0 = GuanxingPlan.CX0, x1 = GuanxingPlan.CX1, z0 = GuanxingPlan.CZ0, z1 = GuanxingPlan.PlazaZ1, th = GuanxingPlan.TH + 4.6f, tx = GuanxingPlan.TC.X, tz = GuanxingPlan.TC.Z;
            var rects = new[] { (x0, z0, x1, tz - th), (x0, tz + th, x1, z1), (x0, tz - th, tx - th, tz + th), (tx + th, tz - th, x1, tz + th) };
            var vs = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            foreach (var (a0, b0, a1, b1) in rects)
            {
                int i = vs.Count; vs.Add(new Vector3(a0, y, -b0)); vs.Add(new Vector3(a1, y, -b0)); vs.Add(new Vector3(a1, y, -b1)); vs.Add(new Vector3(a0, y, -b1));
                uv.Add(new Vector2(a0 / 24f, b0 / 24f)); uv.Add(new Vector2(a1 / 24f, b0 / 24f)); uv.Add(new Vector2(a1 / 24f, b1 / 24f)); uv.Add(new Vector2(a0 / 24f, b1 / 24f));
                tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3, i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            var m = new Mesh { name = "gx_veil" }; m.SetVertices(vs); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = _veilMat; r.shadowCastingMode = ShadowCastingMode.Off; _veil = g;
        }

        // ============================================================ 每帧
        void LateUpdate()
        {
            var app = GameApp.I; if (app == null || app.Sim == null) return;
            var sim = app.Sim; if (!(sim.Env is GuanxingEnv)) return;
            if (sim.Env != _boundEnv) Bind(sim);
            float t = Time.time; var G = sim.Gx;
            Structures(sim, t);
            Armillary(sim, G, t);
            Star(sim, G, t);
            bool veil = G == null || !G.Won; if (_veil.activeSelf != veil) _veil.SetActive(veil);
            if (veil) _veilMat.mainTextureOffset = new Vector2(t * .01f, t * .006f);
            Soldiers(sim, G, t);
            Cine(app, sim, t);
        }

        void Armillary(Sim sim, GuanxingState G, float t)
        {
            bool reversed = G != null && !G.Won && (G.Deputy == null || !G.Deputy.Dead);
            bool won = G != null && G.Won; float sp = won ? .25f : reversed ? -1.4f : .15f;
            _ring1.localRotation = Quaternion.Euler(0, t * 20f * sp, 23); _ring2.localRotation = Quaternion.Euler(t * 31f * sp, 0, 60); _ring3.localRotation = Quaternion.Euler(70, t * -44f * sp, t * 12f * sp);
            var c = won ? new Color(1f, .85f, .45f) * (1.6f + .3f * Mathf.Sin(t * 2)) : reversed ? new Color(1f, .15f, .12f) * (1.8f + .8f * Mathf.Sin(t * 6)) : new Color(.6f, .3f, .2f) * .6f;
            c.a = 1; _armCore.SetColor("_Color", c);
        }

        void Star(Sim sim, GuanxingState G, float t)
        {
            bool on = G != null && G.StarOn && !G.Won;
            if (_star.gameObject.activeSelf != on) _star.gameObject.SetActive(on);
            bool fall = on && G.StarWarnT < .55f;
            if (_starFall.gameObject.activeSelf != fall) _starFall.gameObject.SetActive(fall);
            if (!on) return;
            var p = new Vector3(G.StarPos.X, G.StarPos.Y + .12f, -G.StarPos.Z); float r = GxTune.StarR;
            _star.position = p; _star.localScale = new Vector3(r, 1, r); _star.localRotation = Quaternion.Euler(0, t * 40f, 0);
            float k = 1.4f + 1.2f * Mathf.Abs(Mathf.Sin(t * (G.StarWarnT < 1 ? 14 : 6))); _starMat.SetColor("_Color", new Color(k, .2f * k, .15f * k, 1));
            if (fall) { float u = Mathf.Clamp01(G.StarWarnT / .55f); _starFall.position = p + Vector3.up * (u * 22f + .5f); _starFall.localScale = Vector3.one * (3f + (1 - u) * 2f); }
        }

        void Soldiers(Sim sim, GuanxingState G, float t)
        {
            for (int k = 0; k < Kinds; k++) { _n[k] = 0; _an[k] = 0; }
            for (int i = 0; i < _aim.Length; i++) if (_aim[i].gameObject.activeSelf) _aim[i].gameObject.SetActive(false);
            if (_meshes == null || G == null) return;
            float now = sim.Time;
            foreach (var s in G.Soldiers) Soldier(G, s, now, _buf, _n);
            foreach (var s in G.Allies) Soldier(G, s, now, _abuf, _an);      // 禁军: 同款兵种网格, 朱袍明光甲; 上楼途中(Gone)不画
            foreach (var sh in G.Shots)
            {
                var p = new Vector3(sh.Pos.X, sh.Pos.Y, -sh.Pos.Z); var v = new Vector3(sh.Vel.X, sh.Vel.Y, -sh.Vel.Z); if (v.sqrMagnitude < 1e-4f) continue;
                int mi = sh.Kind == 1 ? (int)M.Bolt : (int)M.Arrow; if (_n[mi] < MaxInst) _buf[mi][_n[mi]++] = Matrix4x4.TRS(p, Quaternion.LookRotation(v), Vector3.one);
            }
            int layer = gameObject.layer;
            for (int k = 0; k < Kinds; k++) if (_n[k] > 0) Graphics.DrawMeshInstanced(_meshes[k], 0, _mat, _buf[k], _n[k], null, ShadowCastingMode.Off, false, layer);
            for (int k = 0; k < Kinds; k++) if (_an[k] > 0) Graphics.DrawMeshInstanced(_allyMeshes[k], 0, _mat, _abuf[k], _an[k], null, ShadowCastingMode.Off, false, layer);
        }

        void Soldier(GuanxingState G, GxSoldier s, float now, Matrix4x4[][] buf, int[] n)
        {
                var A = s.A; if (A.Gone && !A.Dead) return; if (A.Gone && A.Dead && !s.Active) return;
                var pos = new Vector3(A.Pos.X, A.Pos.Y, -A.Pos.Z); var rot = U.YawRot(A.Yaw);
                bool strike = now - s.StrikeT < .28f || s.Act == GxAct.Jump;
                M m; var R = s.Role;
                if (R == GuanxingPlan.Role.Cavalry) m = s.Act == GxAct.Charge || strike ? M.CavCharge : M.Cav;
                else if (R == GuanxingPlan.Role.Shield) m = strike || s.Act == GxAct.Wind ? M.ShieldStrike : s.Guard > 0 ? M.ShieldIdle : M.SwordIdle;
                else if (R == GuanxingPlan.Role.Spear) m = strike ? M.SpearThrust : M.SpearBrace;
                else if (R == GuanxingPlan.Role.Officer) m = strike || s.Act == GxAct.Wind ? M.OfficerStrike : s.Act == GxAct.Aim ? M.OfficerAim : M.OfficerIdle;
                else if (R == GuanxingPlan.Role.Ballista && s.Mount >= 0) m = M.Crew;
                else m = strike || s.Act == GxAct.Wind ? M.ArcherSword : s.Act == GxAct.Aim ? M.ArcherAim : M.ArcherIdle;
                Matrix4x4 mx;
                if (A.Dead)
                {
                    if (R == GuanxingPlan.Role.Cavalry) mx = Matrix4x4.TRS(pos + Vector3.up * .35f, rot * Quaternion.Euler(0, 0, 84), Vector3.one);
                    else mx = Matrix4x4.TRS(pos + Vector3.up * .18f, rot * Quaternion.Euler(-86, 0, 0) * Quaternion.Euler(0, 0, (s.A.Id % 5 - 2) * 8), Vector3.one);
                }
                else
                {
                    if (s.Act == GxAct.Wind && R == GuanxingPlan.Role.Spear) pos -= rot * Vector3.forward * .25f;      // 蓄力: 枪往回收
                    if (A.Stagger > 0) rot *= Quaternion.Euler(-12, 0, 0);
                    mx = Matrix4x4.TRS(pos, rot, Vector3.one);
                }
                int mi = (int)m; if (n[mi] < MaxInst) buf[mi][n[mi]++] = mx;
                // 床弩瞄线
                if (R == GuanxingPlan.Role.Ballista && s.Mount >= 0 && s.Act == GxAct.Aim && !A.Dead && s.Mount < _aim.Length && G.Ballistae[s.Mount] != null)
                {
                    var b = G.Ballistae[s.Mount]; var lr = _aim[s.Mount]; if (!lr.gameObject.activeSelf) lr.gameObject.SetActive(true);
                    var from = new Vector3(b.X, b.Boxes.Count > 0 ? b.Boxes[0].Y0 + 1.3f : 1.3f, -b.Z); var to = new Vector3(s.Aim.X, s.Aim.Y, -s.Aim.Z);
                    lr.SetPosition(0, from); lr.SetPosition(1, from + (to - from).normalized * Mathf.Min(90f, (to - from).magnitude + 6f));
                    lr.widthMultiplier = .04f + .05f * Mathf.Clamp01(s.ActT / GxTune.BallistaAim);
                }
        }

        // ============================================================ 过场镜头
        bool _camSnap = true;
        public void SnapCam() { _camSnap = true; }
        void Cine(GameApp app, Sim sim, float t)
        {
            int mode = app.GuanxingCam; if (mode == 0) return;
            bool cine = sim.Mode == GameMode.Dialogue || sim.Mode == GameMode.Wait || sim.Mode == GameMode.End;
            if (!cine) return;
            var cam = app.Cam; if (cam == null) return;
            var tower = new Vector3(GuanxingPlan.TC.X, 0, -GuanxingPlan.TC.Z);
            Vector3 pos, look;
            if (mode == 1)
            {   // 开场: 广场上空缓缓推向观星楼
                float u = Mathf.Repeat(t * .02f, 1f);
                pos = new Vector3(-16f + 8f * Mathf.Sin(t * .07f), 14f - 4f * u, -(GuanxingPlan.PlazaZ1 - 8f - 40f * u));
                look = tower + Vector3.up * 20f;
            }
            else
            {   // 尾声: 绕观星台
                float a = t * .1f; var top = tower + Vector3.up * (GuanxingPlan.SummitY + 3f);
                pos = top + new Vector3(Mathf.Sin(a) * 46f, 14f, Mathf.Cos(a) * 46f); look = top;
            }
            cam.transform.position = Vector3.Lerp(cam.transform.position, pos, _camSnap ? 1 : 1 - Mathf.Exp(-Time.deltaTime * 2.5f));
            var q = Quaternion.LookRotation(look - cam.transform.position, Vector3.up);
            cam.transform.rotation = _camSnap ? q : Quaternion.Slerp(cam.transform.rotation, q, 1 - Mathf.Exp(-Time.deltaTime * 3f));
            _camSnap = false;
        }
    }

    static class GxKitExt
    {
        /// <summary>KitMesh 两点之间的方杆(局部坐标)。</summary>
        public static void Rod2(this KitMesh k, Vector3 a, Vector3 b, float w, Color c) { k.Beam(a, b, w, w, c); }
    }
}
