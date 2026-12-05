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
    /// · 浑天仪内层的转环(倒转的星环, 霍蚀死后停转、胜利后归位发金光)、血星引落点红圈;
    /// (楼体全部部件 —— 墙、窗、柱、木梯、门、拒马、床弩 —— 的建模在 GuanxingModel, 打坏后的显隐在 GuanxingParts)
    /// · 过场镜头(GameApp.GuanxingCam: 1 开场远景推近, 2 尾声绕观星台)。
    /// </summary>
    public partial class GuanxingView : MonoBehaviour
    {
        // ============================================================ 实例网格
        enum M { ArcherIdle, ArcherAim, ArcherSword, ShieldIdle, ShieldStrike, SwordIdle, SpearBrace, SpearThrust, Cav, CavCharge, OfficerIdle, OfficerAim, OfficerStrike, Crew, Arrow, Bolt, Count }
        const int Kinds = (int)M.Count, MaxInst = 512;
        static Mesh[] _meshes, _allyMeshes; static Material _mat; static bool _tried;
        GuanxingCrowd _crowd; WorldEnv _crowdEnv;
        readonly Matrix4x4[][] _buf = new Matrix4x4[Kinds][], _abuf = new Matrix4x4[Kinds][]; readonly int[] _n = new int[Kinds], _an = new int[Kinds];

        Transform _armRoot, _ring1, _ring2, _ring3; Material _armCore; Transform _armCoreT;
        Transform _star, _starFall; Material _starMat, _starFallMat;
        readonly LineRenderer[] _aim = new LineRenderer[3];
        System.Func<Actor, bool> _skip;

        void Start()
        {
            InitMeshes();
            for (int k = 0; k < Kinds; k++) { _buf[k] = new Matrix4x4[MaxInst]; _abuf[k] = new Matrix4x4[MaxInst]; }
            _skip = a => a.Kind == Sim.GxSoldierKind; WorldView.Skip = _skip;
            BuildArmillary();
            BuildStar();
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
            _mat = MortalCrowd.OldCrowdMat(0) ?? new Material(sh) { enableInstancing = true, name = "gx_soldier" }; _mat.SetFloat("_Anim", 0);      // 从材质资产复制: 保住打包后的实例化变体
            _meshes = new Mesh[Kinds]; Palette(false); for (int k = 0; k < Kinds; k++) _meshes[k] = Make((M)k);
            _allyMeshes = new Mesh[Kinds]; Palette(true); for (int k = 0; k < Kinds; k++) _allyMeshes[k] = k >= (int)M.Arrow ? _meshes[k] : Make((M)k);
            Palette(false);
        }

        // ============================================================ 浑天仪 / 血星
        /// <summary>浑天仪: 须弥座、龙柱、外层三道定环(六合仪)都在 GuanxingModel 的静态网格里; 这里只建内层会转的三道环(三辰仪 / 四游仪)、窥管与环心的光。</summary>
        void BuildArmillary()
        {
            var a = GuanxingPlan.Armillary; var c = new Vector3(a.X, a.Y, -a.Z);
            _armRoot = Prim.Empty("armillary", transform).transform; _armRoot.position = c;
            var hub = Prim.Empty("hub", _armRoot).transform; hub.localPosition = new Vector3(0, GuanxingModel.ArmHub, 0);
            var rings = GuanxingModel.Rings(); var bronze = GuanxingModel.Mat("bronze");
            Transform Ring(string n, Mesh m, Transform parent)
            {
                var g = new GameObject(n); g.transform.SetParent(parent, false); g.AddComponent<MeshFilter>().sharedMesh = m;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = bronze; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return g.transform;
            }
            if (rings != null && bronze != null)
            {
                _ring1 = Ring("ring1", rings[0], hub); _ring2 = Ring("ring2", rings[1], hub); _ring3 = Ring("ring3", rings[2], hub);
                Ring("sight", rings[3], _ring3);      // 窥管: 装在最里面的四游环上, 跟着转
            }
            else { _ring1 = Prim.Empty("ring1", hub).transform; _ring2 = Prim.Empty("ring2", hub).transform; _ring3 = Prim.Empty("ring3", hub).transform; }
            _armCore = Mats.Glow(new Color(1f, .15f, .12f), 2.4f);
            _armCoreT = Prim.Make(PrimitiveType.Quad, hub, _armCore, Vector3.zero, Vector3.one * 2.6f, "core").transform; _armCoreT.gameObject.AddComponent<Billboard>();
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

        // ============================================================ 每帧
        void LateUpdate()
        {
            var app = GameApp.I; if (app == null || app.Sim == null) return;
            var sim = app.Sim; if (!(sim.Env is GuanxingEnv)) return;
            float t = Time.time; var G = sim.Gx;
            Armillary(sim, G, t);
            Blast(sim, G, t);       // 浑天仪炸开: 顶层冲击波 + 内环碎飞(GuanxingView.Fx.cs)
            MarkedPillar(sim, G, t);      // 四层机关柱: 符带 + 铜盘
            Cracks(sim);            // 带伤部件的裂纹
            Shocked(sim, G, t);     // 被震荡的人头顶转星
            Star(sim, G, t);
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
            if (_crowd == null && GuanxingCrowd.Ok) _crowd = new GuanxingCrowd();      // 凡人精模(MortalCrowd): 黑甲/禁军按兵种 × 动作帧实例化
            if (sim.Env != _crowdEnv) { _crowdEnv = sim.Env; if (_crowd != null) _crowd.Clear(); }
            foreach (var s in G.Soldiers) Soldier(G, s, now, _buf, _n);
            foreach (var s in G.Allies) Soldier(G, s, now, _abuf, _an);      // 禁军: 同款兵种网格, 朱袍明光甲; 上楼途中(Gone)不画
            foreach (var sh in G.Shots)
            {
                var p = new Vector3(sh.Pos.X, sh.Pos.Y, -sh.Pos.Z); var v = new Vector3(sh.Vel.X, sh.Vel.Y, -sh.Vel.Z); if (v.sqrMagnitude < 1e-4f) continue;
                int mi = sh.Kind == 1 ? (int)M.Bolt : (int)M.Arrow; if (_n[mi] < MaxInst) _buf[mi][_n[mi]++] = Matrix4x4.TRS(p, Quaternion.LookRotation(v), Vector3.one);
            }
            int layer = gameObject.layer;
            if (_crowd != null) _crowd.Flush(layer);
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
                int mi = (int)m;
                if (_crowd != null) _crowd.Add(s, now);      // 精模; 下面的旧方块兵只在精模不可用时画
                else if (n[mi] < MaxInst) buf[mi][n[mi]++] = mx;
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
