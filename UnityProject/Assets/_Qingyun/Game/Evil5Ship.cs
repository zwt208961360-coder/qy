using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 邪道第五章皇城上空的雾都空天母舰(只是外形, 见 Core/Sim/Sim.Evil5.Bats.cs 与设定文档第八节)和母舰放出的血蝠群的画法。
    /// 母舰以 E5Bat.SHIP(血池液面中心)为原点: 倒锥形船底、四层环楼围着中间的大血池(环楼朝池一面一层层退台)、首尾两座尖塔、两侧蝠翼, 外面罩一层血色六边形护罩。
    /// draw call: 船身 2(本体 / 红窗) + 血池 1 + 光晕 1 + 血雾 1 + 护罩 1 + 蝙蝠 1。血池每帧在 CPU 上起伏、换色(几百个顶点)。
    /// 血蝠群: 每群一个 Actor(不建 ActorView, WorldView.Skip), 这里按群剩下的只数画几十只扇翅的蝙蝠(全部合进一个动态网格); 扑出去的那一契是真正的血蝠契蝙蝠, 由法宝画面照常画。
    /// </summary>
    public sealed class Evil5Ship : MonoBehaviour
    {
        static Evil5Ship _i; static System.Func<Actor, bool> _mine; static readonly Actor _probe = new Actor { Kind = E5Bat.Kind }, _probeT = new Actor { Kind = E5Troop.Kind };
        /// <summary>上一帧画了多少只蝙蝠 / 多少个兵马 / 多少条阴气索(AutoShot ev5perf 用)。</summary>
        public static int DrawnBats, DrawnTroops, DrawnRopes;

        Transform _root, _mist; Material _shieldMat; Mesh _pool, _bats; Vector3[] _pv; Color[] _pc; WorldEnv _env;
        readonly List<Vector3> _bv = new List<Vector3>(2048); readonly List<Color> _bc = new List<Color>(2048); readonly List<int> _bi = new List<int>(4096);

        // 船体尺寸(Unity 局部米, 原点 = 血池液面中心): 船身半宽 / 半长, 血池半轴, 护罩中心高度与三个半轴(罩底离地 80 米, 高过大阵罩顶 78 米)
        const float HX = 24f, HZ = 34f, PX = 10f, PZ = 16f, SH_Y = 8f, SH_RX = 64f, SH_RY = 40f, SH_RZ = 44f;
        /// <summary>母舰四周常绕的蝙蝠只数(纯画面, 不进模拟)。每群画多少只 = 模拟里这群还剩几只(一比一, 天上看到的就是真有的几百只; 不设单群上限)。</summary>
        const int AMBIENT = 120;

        /// <summary>GameApp.BeginEvil5Fight 调用: 挂上常驻组件, 并让 WorldView 不给血蝠群建 ActorView。</summary>
        public static void Ensure(Transform parent)
        {
            if (_i == null) { var g = new GameObject("QY_Evil5Ship"); g.transform.SetParent(parent, false); _i = g.AddComponent<Evil5Ship>(); }
            InstallSkip();
        }

        /// <summary>WorldView.Skip 是单个委托(凡人兵、骑手、观星楼也会设): 包在已有的外面; 已经能跳过血蝠群就不再包。</summary>
        static void InstallSkip()
        {
            var cur = WorldView.Skip; if (cur != null && cur(_probe) && cur(_probeT)) return;
            _mine = a => a.Kind == E5Bat.Kind || a.Kind == E5Troop.Kind || (cur != null && cur(a)); WorldView.Skip = _mine;      // 母舰的兵马队也不建 ActorView(这里按只数画)
        }

        static readonly Unity.Profiling.ProfilerMarker Pm = new Unity.Profiling.ProfilerMarker("QY.Evil5Ship");      // 帧时间分项(AutoShot perf)
        void LateUpdate() { Pm.Begin(); try { Tick(); } finally { Pm.End(); } }

        void Tick()
        {
            DrawnBats = 0; DrawnTroops = 0; DrawnRopes = 0;
            var app = GameApp.I; var sim = app != null ? app.Sim : null;
            bool on = sim != null && sim.Evil5On && sim.Evil5 != null;
            if (!on) { Show(false); return; }
            if (WorldView.Skip == null) InstallSkip();
            if (_root == null || sim.Env != _env) { _env = sim.Env; Build(); }
            Show(true); _batT.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            float t = Time.time;
            _root.position = U.V(E5Bat.SHIP) + new Vector3(0, Mathf.Sin(t * .21f) * .6f, 0);      // 缓缓浮动(不到一米, 血蝠出发点照旧是 SHIP)
            _root.rotation = Quaternion.Euler(Mathf.Sin(t * .17f) * .5f, 0, Mathf.Sin(t * .13f) * .7f);
            if (_mist != null) _mist.localRotation = Quaternion.Euler(0, t * 4f, 0);
            AnimPool(t);
            if (_shieldMat != null)
            {
                _shieldMat.mainTextureOffset = new Vector2(t * .006f, t * .011f);
                float pulse = .075f + .02f * Mathf.Sin(t * 1.3f);
                _shieldMat.SetColor("_Color", new Color(1.6f, .14f, .1f, pulse));
            }
            DrawBats(sim, t);
            _trT.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            DrawTroops(sim, t);
        }

        void Show(bool v)
        {
            if (_root != null && _root.gameObject.activeSelf != v) _root.gameObject.SetActive(v);
            if (_batT != null && _batT.gameObject.activeSelf != v) _batT.gameObject.SetActive(v);
            if (_trT != null && _trT.gameObject.activeSelf != v) _trT.gameObject.SetActive(v);
        }

        // ============================================================ 构建
        void Build()
        {
            if (_root != null) Destroy(_root.gameObject);
            _root = Prim.Empty("e5_ship", transform).transform; var t = _root; t.position = U.V(E5Bat.SHIP);

            var k = new KitMesh();
            // 夜里从城里仰看只看得到船底的背光面: 颜色取亮一些, 船底再加发光的血脉(第二子网格), 才看得出船形
            Color iron = new Color(.4f, .3f, .32f), hull = new Color(.5f, .22f, .22f), wall = new Color(.56f, .32f, .3f), trim = new Color(.66f, .46f, .3f),
                  stone = new Color(.46f, .3f, .28f), roof = new Color(.26f, .12f, .14f), wing = new Color(.5f, .12f, .14f), rib = new Color(.2f, .12f, .13f), drip = new Color(.6f, .1f, .1f), win = new Color(1f, .3f, .25f);

            // —— 船底: 倒锥形龙骨(一道道发光的血脉 + 两圈红灯) + 外翻的下舷 + 底下垂着的血棱 ——
            k.Prism(new Vector3(0, -26, 0), .1f, .92f, 16, 20, iron, 0, HX, HZ);
            k.Prism(new Vector3(0, -10, 0), .92f, 1f, 6, 24, hull, 0, HX, HZ, false);
            k.Sub = 1;
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2 / 14 + .11f; var d = new Vector3(Mathf.Cos(a) * HX, 0, Mathf.Sin(a) * HZ);
                k.Beam(d * .93f + new Vector3(0, -10.2f, 0), d * .14f + new Vector3(0, -25.6f, 0), .45f, .45f, win);
            }
            for (int ring = 0; ring < 2; ring++)
            {
                float y = ring == 0 ? -14f : -20f, f = .1f + .82f * (y + 26f) / 16f + .015f; int m = ring == 0 ? 26 : 16;
                for (int i = 0; i < m; i++) { float a = i * Mathf.PI * 2 / m; var p = new Vector3(Mathf.Cos(a) * HX * f, y, Mathf.Sin(a) * HZ * f); k.Box(p, new Vector3(.9f, .6f, .9f), win); }
            }
            k.Sub = 0;
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2 / 10 + .3f, r = i % 2 == 0 ? .55f : .78f;
                var c = new Vector3(Mathf.Cos(a) * HX * r, -18 + (1 - r) * 10, Mathf.Sin(a) * HZ * r);
                k.Prism(c + new Vector3(0, -6, 0), 0, 1f, 6, 5, drip);
            }
            // —— 四层外墙(每层一道檐) + 每层一圈红窗 ——
            k.Prism(new Vector3(0, -4, 0), 1f, .97f, 18, 24, wall, 0, HX, HZ, false);
            for (int f = 0; f <= 4; f++) k.Prism(new Vector3(0, -4.4f + f * 4.5f, 0), 1.035f, 1.035f, .8f, 24, trim, 0, HX, HZ, false);
            for (int f = 0; f < 4; f++)
            {
                float y = -1.75f + f * 4.5f, rk = 1f - .03f * (y + 4) / 18f; int m = 22;
                for (int i = 0; i < m; i++)
                {
                    float a = (i + .5f * (f & 1)) * Mathf.PI * 2 / m; if (Mathf.Abs(Mathf.Sin(a)) > .93f) continue;      // 首尾塔的位置不开窗
                    var p = new Vector3(Mathf.Cos(a) * HX * rk, y, Mathf.Sin(a) * HZ * rk); var n = new Vector3(Mathf.Cos(a) / HX, 0, Mathf.Sin(a) / HZ).normalized;
                    k.Sub = 1; k.Box(p + n * .1f, new Vector3(1.1f, 1.9f, .5f), win, Quaternion.LookRotation(n)); k.Sub = 0;
                }
            }
            // —— 环楼朝血池一面: 四层退台(像看台一样围着池子), 每层台壁上一圈红窗 ——
            float yPrev = -1.5f;
            for (int f = 0; f < 4; f++)
            {
                float top = 1f + 3.2f * f, ix = PX + 2.3f * f, iz = PZ + 3.4f * f;
                float ox = f < 3 ? PX + 2.3f * (f + 1) : HX * .985f, oz = f < 3 ? PZ + 3.4f * (f + 1) : HZ * .985f;
                Ring(k, yPrev, top, ix, iz, ox, oz, 28, stone, f == 0 ? new Color(.22f, .06f, .06f) : stone);
                for (int i = 0; i < 14; i++)
                {
                    float a = (i + .5f * (f & 1)) * Mathf.PI * 2 / 14; var n = -new Vector3(Mathf.Cos(a) / ix, 0, Mathf.Sin(a) / iz).normalized;
                    var p = new Vector3(Mathf.Cos(a) * ix, (yPrev + top) * .5f + .2f, Mathf.Sin(a) * iz);
                    if (top - yPrev > 2.4f) { k.Sub = 1; k.Box(p + n * .08f, new Vector3(.9f, 1.3f, .4f), win, Quaternion.LookRotation(n)); k.Sub = 0; }
                }
                yPrev = top;
            }
            Ring(k, yPrev, 14f, HX * .97f, HZ * .97f, HX * .985f, HZ * .985f, 24, wall, trim);      // 女墙内侧
            // —— 首尾两座尖塔 + 船舷上的尖刺 ——
            for (int s = -1; s <= 1; s += 2)
            {
                var b = new Vector3(0, -4, s * (HZ - 3)); k.Prism(b, 5.5f, 4.2f, 28, 8, wall, .39f);
                k.Prism(b + new Vector3(0, 28, 0), 6.2f, 0, 11, 8, roof, .39f);
                for (int f = 0; f < 4; f++) for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI * 2 / 6 + .2f * f, y = 4 + f * 6, rr = 5.5f - 1.3f * (y + 4) / 28f;
                        var n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); k.Sub = 1; k.Box(b + new Vector3(0, y + 4, 0) + n * rr, new Vector3(.9f, 1.8f, .5f), win, Quaternion.LookRotation(n)); k.Sub = 0;
                    }
            }
            foreach (float deg in new[] { 0f, 35f, 145f, 180f, 215f, 325f })
            {
                float a = deg * Mathf.Deg2Rad; k.Prism(new Vector3(Mathf.Cos(a) * HX * .96f, 14, Mathf.Sin(a) * HZ * .96f), 1.3f, .08f, 10, 6, roof);
            }
            // —— 两侧蝠翼: 扇骨 + 扇贝边的膜(两面都画) ——
            for (int s = -1; s <= 1; s += 2)
            {
                var C = new Vector3(s * 30, 4, 0);
                var poly = new List<Vector3> { new Vector3(s * 22, 12, -12) };
                Vector3[] tips = { new Vector3(s * 52, 18, -16), new Vector3(s * 58, 8, -4), new Vector3(s * 55, -2, 8), new Vector3(s * 44, -10, 18) };
                for (int i = 0; i < tips.Length; i++)
                {
                    poly.Add(tips[i]);
                    if (i + 1 < tips.Length) poly.Add(Vector3.Lerp((tips[i] + tips[i + 1]) * .5f, C, .35f));
                    k.Beam(new Vector3(s * 23, 4, 0), tips[i], 1.1f, 1.1f, rib);
                    k.Sub = 1; k.Beam(new Vector3(s * 24, 4.6f, 0), Vector3.Lerp(new Vector3(s * 24, 4.6f, 0), tips[i], .92f), .35f, .35f, win); k.Sub = 0;      // 扇骨上的血脉(发光, 夜里看得出翼形)
                }
                poly.Add(new Vector3(s * 22, -6, 12));
                for (int i = 0; i < poly.Count; i++)
                {
                    var a = poly[i]; var b2 = poly[(i + 1) % poly.Count]; var nrm = Vector3.Cross(a - C, b2 - C);
                    k.Tri(C, a, b2, wing, nrm); k.Tri(C, a, b2, wing, -nrm);
                }
            }
            var body = Mats.Toon(Color.white, 0f, null, .3f); var warm = Mats.Toon(Color.white, 0f, new Color(1.7f, .16f, .1f), 0f);
            if (body.HasProperty("_ShadeColor")) body.SetColor("_ShadeColor", new Color(.3f, .26f, .38f));
            k.Build("hull", t, body, warm);

            // —— 血池: 椭圆液面, 每帧起伏、换色 ——
            BuildPool(t);
            // —— 光晕(不动): 池面红光、船底红光、塔顶 ——
            TownKit.GlowBatchBegin(t);
            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; TownKit.Glow(t, new Vector3(Mathf.Cos(a) * PX * .5f, 1.2f, Mathf.Sin(a) * PZ * .5f), 13f, new Color(1f, .14f, .1f, .35f)); }
            TownKit.Glow(t, new Vector3(0, -24, 0), 46f, new Color(1f, .1f, .08f, .16f));
            for (int s = -1; s <= 1; s += 2) TownKit.Glow(t, new Vector3(0, 36, s * (HZ - 3)), 7f, new Color(1f, .2f, .15f, .5f));
            TownKit.GlowBatchEnd();
            // —— 血雾(慢慢转): 池子上方一团团红雾 ——
            _mist = Prim.Empty("blood_mist", t).transform;
            TownKit.GlowBatchBegin(_mist);
            var rnd = new System.Random(5);
            for (int i = 0; i < 12; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2, r = .25f + .6f * (float)rnd.NextDouble();
                TownKit.Glow(_mist, new Vector3(Mathf.Cos(a) * PX * r, 2.5f + 4f * (float)rnd.NextDouble(), Mathf.Sin(a) * PZ * r), 9f + 8f * (float)rnd.NextDouble(), new Color(.85f, .1f, .08f, .16f));
            }
            TownKit.GlowBatchEnd();
            // —— 血色护罩 ——
            var sp = GameObject.CreatePrimitive(PrimitiveType.Sphere); var sm = sp.GetComponent<MeshFilter>().sharedMesh; Destroy(sp);
            _shieldMat = Art.GlowTex(Evil5View.HexTex, new Color(1.6f, .14f, .1f, .12f)); _shieldMat.mainTextureScale = new Vector2(16, 8);
            var sh = new GameObject("blood_shield"); sh.transform.SetParent(t, false); sh.transform.localPosition = new Vector3(0, SH_Y, 0); sh.transform.localScale = new Vector3(SH_RX * 2, SH_RY * 2, SH_RZ * 2);
            sh.AddComponent<MeshFilter>().sharedMesh = sm; var sr = sh.AddComponent<MeshRenderer>(); sr.sharedMaterial = _shieldMat; sr.shadowCastingMode = ShadowCastingMode.Off; sr.receiveShadows = false;
            // —— 蝙蝠(动态网格, 世界坐标) ——
            if (_batT != null) Destroy(_batT.gameObject);
            _bats = new Mesh { name = "e5_bats" }; _bats.MarkDynamic();
            var bg = new GameObject("e5_swarm_bats"); bg.transform.SetParent(transform, false); _batT = bg.transform;      // 不挂在船下(船在浮动); 每帧摆回世界原点
            bg.AddComponent<MeshFilter>().sharedMesh = _bats; var br = bg.AddComponent<MeshRenderer>(); br.sharedMaterial = Mats.Glass(Color.white); br.shadowCastingMode = ShadowCastingMode.Off; br.receiveShadows = false;
            // —— 母舰契坛的兵马与阴气索(动态网格, 世界坐标; 一个 draw call) ——
            if (_trT != null) Destroy(_trT.gameObject);
            _troops = new Mesh { name = "e5_troops", indexFormat = IndexFormat.UInt32 }; _troops.MarkDynamic();
            var tg = new GameObject("e5_ship_troops"); tg.transform.SetParent(transform, false); _trT = tg.transform;
            tg.AddComponent<MeshFilter>().sharedMesh = _troops; var tr = tg.AddComponent<MeshRenderer>(); tr.sharedMaterial = Mats.Glass(Color.white); tr.shadowCastingMode = ShadowCastingMode.Off; tr.receiveShadows = false;
        }
        Transform _batT, _trT; Mesh _troops;
        readonly List<Vector3> _tv = new List<Vector3>(8192); readonly List<Color> _tc = new List<Color>(8192); readonly List<int> _ti = new List<int>(12288);

        /// <summary>椭圆环楼(内半轴 ix/iz → 外半轴 ox/oz): 朝池子的内壁(y0 → y1) + 顶面(y1)。</summary>
        static void Ring(KitMesh k, float y0, float y1, float ix, float iz, float ox, float oz, int n, Color topC, Color wallC)
        {
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n, am = (a0 + a1) * .5f;
                Vector3 i0 = new Vector3(Mathf.Cos(a0) * ix, 0, Mathf.Sin(a0) * iz), i1 = new Vector3(Mathf.Cos(a1) * ix, 0, Mathf.Sin(a1) * iz);
                Vector3 o0 = new Vector3(Mathf.Cos(a0) * ox, 0, Mathf.Sin(a0) * oz), o1 = new Vector3(Mathf.Cos(a1) * ox, 0, Mathf.Sin(a1) * oz);
                var inward = -new Vector3(Mathf.Cos(am), 0, Mathf.Sin(am));
                k.Quad(i0 + Vector3.up * y0, i1 + Vector3.up * y0, i1 + Vector3.up * y1, i0 + Vector3.up * y1, wallC, inward);
                k.Quad(i0 + Vector3.up * y1, i1 + Vector3.up * y1, o1 + Vector3.up * y1, o0 + Vector3.up * y1, topC, Vector3.up);
            }
        }

        // ============================================================ 血池
        const int PR = 5, PS = 36;
        void BuildPool(Transform t)
        {
            _pool = new Mesh { name = "e5_blood_pool" }; _pool.MarkDynamic();
            int nv = 1 + PR * PS; _pv = new Vector3[nv]; _pc = new Color[nv]; var tri = new List<int>();
            for (int s = 0; s < PS; s++) { tri.Add(0); tri.Add(1 + (s + 1) % PS); tri.Add(1 + s); }
            for (int r = 1; r < PR; r++) for (int s = 0; s < PS; s++)
                {
                    int a = 1 + (r - 1) * PS + s, b = 1 + (r - 1) * PS + (s + 1) % PS, c = 1 + r * PS + s, d = 1 + r * PS + (s + 1) % PS;
                    tri.Add(a); tri.Add(b); tri.Add(d); tri.Add(a); tri.Add(d); tri.Add(c);
                }
            AnimPool(0, true);
            _pool.vertices = _pv; _pool.colors = _pc; _pool.SetTriangles(tri, 0); _pool.RecalculateNormals(); _pool.bounds = new Bounds(Vector3.zero, new Vector3(PX * 2.2f, 4, PZ * 2.2f));
            var g = new GameObject("blood_pool"); g.transform.SetParent(t, false);
            g.AddComponent<MeshFilter>().sharedMesh = _pool; var r2 = g.AddComponent<MeshRenderer>();
            var m = Mats.Toon(Color.white, 0f, new Color(.2f, .012f, .012f), .5f); if (m.HasProperty("_ShadeColor")) m.SetColor("_ShadeColor", new Color(.25f, .02f, .03f));
            r2.sharedMaterial = m; r2.shadowCastingMode = ShadowCastingMode.Off; r2.receiveShadows = false;
        }
        float _poolT = -1;
        void AnimPool(float t, bool force = false)
        {
            if (_pv == null) return;
            if (!force && t - _poolT < 1f / 30f) return; _poolT = t;      // 30 帧/秒够了
            Color dark = new Color(.2f, .015f, .02f), lite = new Color(.62f, .06f, .05f); bool lin = KitMesh.Linear;
            _pv[0] = new Vector3(0, Mathf.Sin(t * .8f) * .15f, 0); _pc[0] = Col(dark, lite, .5f + .5f * Mathf.Sin(t * .5f), lin);
            for (int r = 1; r <= PR; r++)
            {
                float rr = r / (float)PR * 1.04f;
                for (int s = 0; s < PS; s++)
                {
                    float a = s * Mathf.PI * 2 / PS;
                    float h = (Mathf.Sin(t * .7f + rr * 7f - a * 2f) * .22f + Mathf.Sin(t * 1.1f - rr * 5f + a * 3f) * .12f) * (1f - rr * .6f);      // 慢慢翻涌, 中间起伏大
                    _pv[1 + (r - 1) * PS + s] = new Vector3(Mathf.Cos(a) * PX * rr, h, Mathf.Sin(a) * PZ * rr);
                    float sw = .5f + .5f * Mathf.Sin(a * 3f + rr * 6f - t * .45f);      // 旋涡状的明暗
                    _pc[1 + (r - 1) * PS + s] = Col(dark, lite, sw * sw, lin);
                }
            }
            if (force || _pool == null) return;
            _pool.vertices = _pv; _pool.colors = _pc; _pool.RecalculateNormals();
        }
        static Color Col(Color a, Color b, float k, bool lin) { var c = Color.Lerp(a, b, k); return lin ? c.linear : c; }

        // ============================================================ 蝙蝠
        static float H(int i, int k) { uint x = (uint)(i * 73856093) ^ (uint)(k * 19349663); x ^= x >> 13; x *= 0x5bd1e995; x ^= x >> 15; return (x & 0xffffff) / 16777216f; }

        void DrawBats(Sim sim, float t)
        {
            _bv.Clear(); _bc.Clear(); _bi.Clear();
            var B = sim.E5Bats;
            if (B != null && B.Started)
            {
                // 母舰四周一直绕着一大群(还在出舰的; 绕在船身外、护罩里, 城里仰头看得见)
                var ship = _root.position;
                for (int j = 0; j < AMBIENT; j++)
                {
                    float r = 32f + 14f * H(j, 1), sp = (.18f + .25f * H(j, 2)) * (H(j, 3) > .5f ? 1 : -1), a = H(j, 4) * 6.283f + t * sp;
                    var p = ship + new Vector3(Mathf.Cos(a) * r * 1.1f, -18f + 30f * H(j, 5) + Mathf.Sin(t * 1.3f + j) * 1.2f, Mathf.Sin(a) * r * .85f);
                    var f = new Vector3(-Mathf.Sin(a), .1f * Mathf.Cos(t + j), Mathf.Cos(a)) * Mathf.Sign(sp);
                    Bat(p, f, t, j, 2.2f);
                }
                foreach (var s in B.Swarms)
                {
                    if (s.Done || s.A == null || s.A.Gone || s.Troop != FlTroop.None) continue;      // 兵马队另画(DrawTroops)
                    int n = s.Left; if (n <= 0) continue;
                    var c = U.V(s.A.Chest); var v = U.V(s.Vel); float vl = v.magnitude; var vd = vl > .3f ? v / vl : Vector3.forward;
                    int id = s.A.Id * 131;
                    for (int j = 0; j < n; j++)
                    {
                        float r = 1f + 3.4f * H(id + j, 1), sp = (1.4f + 1.6f * H(id + j, 2)) * (H(id + j, 3) > .5f ? 1 : -1), a = H(id + j, 4) * 6.283f + t * sp;
                        var off = new Vector3(Mathf.Cos(a) * r, (H(id + j, 5) - .5f) * 2.6f + Mathf.Sin(t * 2.3f + j) * .4f, Mathf.Sin(a) * r) + vd * ((H(id + j, 6) - .5f) * Mathf.Min(6f, vl * .3f));
                        var tan = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * Mathf.Sign(sp);
                        Bat(c + off, (vd * Mathf.Min(1.5f, vl * .1f) + tan).normalized, t, id + j, 1.4f);
                    }
                    if (s.ToCore && s.AtDoor)
                    {   // 扑核心的群停在门窗外: 一串蝙蝠从群里钻进殿里(殿墙挡住后半截, 看上去就是钻进门窗)
                        var core = U.V(new Vec3(CityPlan.CorePos.X, CityPlan.CoreY0 + CityPlan.CoreH * .6f, CityPlan.CorePos.Z));
                        for (int j = 0; j < 10; j++)
                        {
                            float u = Mathf.Repeat(t * .9f + j / 10f, 1f); var p = Vector3.Lerp(c, core, u) + new Vector3(Mathf.Sin(t * 7f + j) * .5f, Mathf.Sin(t * 5f + j * 2f) * .4f, 0);
                            Bat(p, (core - c).normalized, t, id + 500 + j, 1.2f);
                        }
                    }
                }
            }
            DrawnBats = _bv.Count / 6;
            _bats.Clear();
            if (_bv.Count == 0) return;
            _bats.SetVertices(_bv); _bats.SetColors(_bc); _bats.SetTriangles(_bi, 0); _bats.RecalculateBounds();
        }

        /// <summary>一只蝙蝠: 6 个顶点(肩、尾、左肘、左翼尖、右肘、右翼尖), 4 个三角形; 翼尖随扇翅上下。</summary>
        void Bat(Vector3 p, Vector3 fwd, float t, int seed, float size)
        {
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            var f = fwd.normalized; var r = Vector3.Cross(Vector3.up, f); if (r.sqrMagnitude < 1e-4f) r = Vector3.right; r.Normalize(); var u = Vector3.Cross(f, r);
            float flap = Mathf.Sin(t * (13f + 7f * H(seed, 7)) + seed * 1.37f); float s = .75f * size;
            int b = _bv.Count;
            _bv.Add(p + f * .2f * size); _bv.Add(p - f * .25f * size);
            _bv.Add(p - r * .4f * s + u * flap * .22f * s + f * .12f * size); _bv.Add(p - r * s + u * flap * .5f * s - f * .06f * size);
            _bv.Add(p + r * .4f * s + u * flap * .22f * s + f * .12f * size); _bv.Add(p + r * s + u * flap * .5f * s - f * .06f * size);
            Color body = new Color(.1f, .015f, .02f), tip = new Color(.8f, .1f, .09f);      // 黑身、翼尖带血红(夜空和红罩前都看得出)
            _bc.Add(body); _bc.Add(body); _bc.Add(body); _bc.Add(tip); _bc.Add(body); _bc.Add(tip);
            _bi.Add(b); _bi.Add(b + 2); _bi.Add(b + 3); _bi.Add(b); _bi.Add(b + 3); _bi.Add(b + 1);
            _bi.Add(b); _bi.Add(b + 5); _bi.Add(b + 4); _bi.Add(b); _bi.Add(b + 1); _bi.Add(b + 5);
        }

        // ============================================================ 母舰契坛的兵马(骨卒 / 影卒)与阴气索
        /// <summary>
        /// 每队一个模拟实体, 这里按剩下的只数一个个画: 滑降时一串挂在阴气索上(从队头往上排), 落地后排成方阵(肩宽 .8 米)朝前走, 到了核心边上挤成一团。
        /// 每个兵 8 个十字交叉的竖片(身子 2、两腿各 2、两臂各 1), 腿和臂随步子摆; 骨卒骨白, 影卒近黑、两点绿眼。阴气索 = 两片交叉的长条(灰绿、半透明, 中间一道亮线)。
        /// </summary>
        void DrawTroops(Sim sim, float t)
        {
            _tv.Clear(); _tc.Clear(); _ti.Clear();
            var B = sim.E5Bats; int figs = 0, ropes = 0;
            if (B != null && B.Started)
            {
                foreach (var s in B.Swarms)
                {
                    if (s.Troop == FlTroop.None || s.Done || s.A == null || s.A.Gone) continue;
                    int n = s.Left; if (n <= 0) continue;
                    bool bone = s.Troop == FlTroop.Bone; int id = s.A.Id * 977;
                    var p0 = U.V(s.A.Pos); var land = U.V(s.Land); var top = U.V(s.RopeTop);
                    if (s.Leg == 0 || sim.Time - s.LandT < E5Troop.ROPE_FADE)
                    {
                        float a = s.Leg == 0 ? 1f : 1f - (sim.Time - s.LandT) / E5Troop.ROPE_FADE;
                        Rope(top, land, a, t + s.Deck); ropes++;
                    }
                    if (s.Leg == 0)
                    {   // 一串挂在索上: 队头在最下面, 往上一只隔 1.1 米
                        var up = (top - p0); float ul = up.magnitude; var ud = ul > .1f ? up / ul : Vector3.up;
                        for (int j = 0; j < n; j++)
                        {
                            float k = j * 1.1f; if (k > ul) break;
                            var side = new Vector3(Mathf.Sin(j * 2.1f + id), 0, Mathf.Cos(j * 2.1f + id)) * .35f;
                            Figure(p0 + ud * k + side + Vector3.down * 1.0f, Vector3.forward, t * 3f, id + j, bone, true); figs++;
                        }
                        continue;
                    }
                    // 方阵: 前进方向(到了核心边上就朝核心)
                    Vector3 fwd;
                    if (s.Leg == 2) { var c = U.V(CityPlan.CorePos); fwd = c - p0; fwd.y = 0; }
                    else { var v = U.V(s.A.Vel); v.y = 0; fwd = v.sqrMagnitude > .01f ? v : new Vector3(Mathf.Sin(s.A.Yaw), 0, Mathf.Cos(s.A.Yaw)); }
                    if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; fwd.Normalize(); var right = new Vector3(fwd.z, 0, -fwd.x);
                    int cols = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(n))); float sp = s.Leg == 2 ? .62f : .82f;
                    bool walking = s.Leg == 1; float gait = walking ? t * (bone ? 9f : 7.5f) : t * 2f;
                    for (int j = 0; j < n; j++)
                    {
                        int r = j / cols, cc = j % cols; float x = (cc - (cols - 1) * .5f) * sp + (H(id + j, 1) - .5f) * .25f, z = -r * sp + (H(id + j, 2) - .5f) * .25f;
                        var p = p0 + right * x + fwd * z; p.y = p0.y;
                        if (s.Leg == 2 && r == 0 && sim.Time - s.DiveT < .3f) p += fwd * .25f;      // 前排扑上去咬
                        Figure(p, fwd, gait + H(id + j, 3) * 6.28f, id + j, bone, false); figs++;
                    }
                }
            }
            DrawnTroops = figs; DrawnRopes = ropes;
            _troops.Clear();
            if (_tv.Count == 0) return;
            _troops.SetVertices(_tv); _troops.SetColors(_tc); _troops.SetTriangles(_ti, 0); _troops.RecalculateBounds();
        }

        /// <summary>一个兵(原点在脚下): 十字交叉的竖片, 身高约 1.7 米。phase 是步子的相位; hang = 挂在索上(手举过头、腿并拢)。</summary>
        void Figure(Vector3 p, Vector3 fwd, float phase, int seed, bool bone, bool hang)
        {
            var f = fwd; var r = new Vector3(f.z, 0, -f.x); var u = Vector3.up;
            float sw = hang ? 0 : Mathf.Sin(phase) * .32f, h = bone ? 1.72f : 1.82f, w = bone ? .34f : .42f;
            Color body = bone ? new Color(.78f, .74f, .62f) : new Color(.07f, .08f, .08f, .92f), limb = bone ? new Color(.66f, .62f, .5f) : new Color(.05f, .06f, .06f, .9f);
            var hip = p + u * h * .5f; var top = p + u * h;
            // 身子(含头): 正交两片
            Strip(hip, top, w, r, body, body); Strip(hip, top, w * .7f, f, body, body);
            // 腿: 胯 → 脚, 前后摆
            for (int s = -1; s <= 1; s += 2)
            {
                var foot = p + r * (s * w * .28f) + f * (sw * s);
                var hp = hip + r * (s * w * .22f);
                Strip(foot, hp, .1f, r, limb, limb); Strip(foot, hp, .1f, f, limb, limb);
                // 臂: 肩 → 手(和腿反着摆; 挂在索上就举过头)
                var sh = p + u * h * .8f + r * (s * w * .5f);
                var hand = hang ? sh + u * .6f : sh - u * h * .32f - f * (sw * s * .8f) + r * (s * .06f);
                Strip(hand, sh, .08f, f, limb, limb);
            }
            if (!bone)
            {   // 影卒: 两点绿眼(朝前一小片, 夜里看得见)
                var e = p + u * h * .92f + f * .12f; var eye = new Color(.4f, 1f, .55f);
                Strip(e - u * .03f, e + u * .03f, .16f, f, eye, eye);
            }
        }

        /// <summary>a → b 的一根竖条(宽 w, 片的法线是 n): 4 个顶点, 2 个三角形(Sprites/Default 不剔背面)。</summary>
        void Strip(Vector3 a, Vector3 b, float w, Vector3 n, Color ca, Color cb)
        {
            var d = b - a; var side = Vector3.Cross(d, n); float sl = side.magnitude; side = sl > 1e-5f ? side / sl * (w * .5f) : Vector3.right * (w * .5f);
            int i = _tv.Count;
            _tv.Add(a - side); _tv.Add(a + side); _tv.Add(b + side); _tv.Add(b - side);
            _tc.Add(ca); _tc.Add(ca); _tc.Add(cb); _tc.Add(cb);
            _ti.Add(i); _ti.Add(i + 1); _ti.Add(i + 2); _ti.Add(i); _ti.Add(i + 2); _ti.Add(i + 3);
        }

        /// <summary>阴气索: 船底 → 落点, 两片交叉的宽条(灰绿、半透明, 上浓下淡) + 一道亮线, 慢慢扭动。</summary>
        void Rope(Vector3 top, Vector3 land, float a, float t)
        {
            var d = land - top; var n1 = Vector3.Cross(d, Vector3.right).normalized; var n2 = Vector3.Cross(d, n1).normalized;
            Color c0 = new Color(.32f, .42f, .34f, .55f * a), c1 = new Color(.2f, .28f, .22f, .18f * a), core = new Color(.62f, .95f, .7f, .7f * a);
            const int seg = 6; var prev = top;
            for (int i = 1; i <= seg; i++)
            {
                float k = i / (float)seg; var q = Vector3.Lerp(top, land, k) + new Vector3(Mathf.Sin(t * 1.7f + k * 5f), 0, Mathf.Cos(t * 1.3f + k * 4f)) * (.6f * Mathf.Sin(k * Mathf.PI));
                if (i == seg) q = land;
                Color ca = Color.Lerp(c0, c1, (i - 1) / (float)seg), cb = Color.Lerp(c0, c1, k);
                Strip(prev, q, 1.6f, n1, ca, cb); Strip(prev, q, 1.6f, n2, ca, cb); Strip(prev, q, .22f, n1, core, core);
                prev = q;
            }
        }
    }
}
