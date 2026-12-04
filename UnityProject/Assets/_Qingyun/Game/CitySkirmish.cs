using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Qingyun.Game
{
    /// <summary>
    /// 布景: 凡人禁军在皇城各处和魔教军队拼杀(不是 Sim 角色, 打不到也挡不住人)。凡人不会心法, 按古代军队配置:
    /// 禁军 = 枪兵 / 剑盾兵 / 弓箭兵(腰挎短剑) / 骑兵(马上持枪); 魔教军 = 刀盾手 / 长柄刀手 / 弓手。步战的武者不时纵身高跳劈砍(着色器里做)。
    /// 每个"战团"(hotspot)里若干对捉对厮杀的小兵 + 阵后放箭的弓手 + 倒地的尸身 + 双方旗帜 + 兵刃交击的星芒。
    /// 画法: 6 种网格 × Graphics.DrawMeshInstanced(着色器 Qingyun/Crowd 在顶点里做劈砍/进退动作), 每帧只把视锥内、距离内的战团矩阵拷进共享数组,
    /// 无逐帧分配; 全城约 400~500 个实例 ≈ 8 个 draw call。
    /// 复用: <see cref="Spawn"/> 给一组地面点即可(Unity 坐标, 相对 parent); 皇城默认点位见 <see cref="CityScene.SkirmishSpots"/>。
    /// </summary>
    public sealed class CitySkirmish : MonoBehaviour
    {
        // 网格种类: 0 禁军枪兵 1 禁军剑盾兵 2 禁军弓箭兵 3 禁军骑兵 4 魔教刀盾手 5 魔教长柄刀手 6 魔教弓手 7 禁军旗 8 魔教旗 9 交击星芒;
        // 尸身用 DeadKind 里的网格 + 静止材质。顶点色 alpha = 1 的网格(步战近身的)会纵跳, 0 的(弓手/骑兵/旗/星芒)不跳。
        const int Kinds = 10, MaxInst = 1023, KBanImp = 7, KBanEvil = 8, KFlash = 9;
        static readonly int[] DeadKind = { 0, 1, 4, 5 };
        static Mesh[] _meshes; static Material _anim, _still; static bool _tried;
        /// <summary>着色器缺失(或不支持 instancing)时为 false, Spawn 会返回 null。</summary>
        public static bool Supported { get { Init(); return _anim != null; } }

        class Cluster { public Vector3 C; public float R; public Bounds B; public readonly List<Matrix4x4>[] Live = new List<Matrix4x4>[Kinds]; public readonly List<Matrix4x4>[] Dead = new List<Matrix4x4>[4]; public readonly List<Man> Men = new List<Man>(); public bool On = true; }
        /// <summary>精模凡人(MortalCrowd): K = 上面的兵种号 0..6, Dead = 尸身, Ph = 动作相位(0..1), M = 站位矩阵(直立)。</summary>
        struct Man { public Matrix4x4 M; public int K; public bool Dead; public float Ph; }
        static bool _men; static MortalCrowd.Kit[] _kit;      // 0..6 兵种 + 7 禁军战马 + 8 魔教刀盾手(盾碎了的不画, 战团里都带盾)
        readonly List<Cluster> _clusters = new List<Cluster>();
        readonly Matrix4x4[][] _bufLive = new Matrix4x4[Kinds][]; readonly int[] _nLive = new int[Kinds];
        readonly Matrix4x4[][] _bufDead = new Matrix4x4[4][]; readonly int[] _nDead = new int[4];
        readonly Plane[] _planes = new Plane[6];
        /// <summary>超过这个距离(米)的战团不画。</summary>
        public float CullDist = 430f;
        /// <summary>实例总数(活人 + 尸身 + 旗 + 星芒)。</summary>
        public int Instances { get; private set; }
        public int Hotspots => _clusters.Count;
        /// <summary>上一帧画出的战团数 / 实例数(调试)。</summary>
        public int DrawnClusters { get; private set; }
        public int DrawnInstances { get; private set; }

        /// <summary>
        /// 在 parent 下生成布景拼杀。hotspots: 战团中心(parent 局部 Unity 坐标, y = 地面高度); density 1 ≈ 每团 7 对厮杀 + 3 具尸身(0 = 每团 4 对, 2 = 10 对)。
        /// 总实例数会被限制在约 520 以内。返回组件(可 SetActive / SetHotspot 开关单个战团); 不支持时返回 null。
        /// </summary>
        public static CitySkirmish Spawn(Transform parent, IList<Vector3> hotspots, int seed, int density = 1)
        {
            if (!Supported || hotspots == null || hotspots.Count == 0) return null;
            var g = new GameObject("CitySkirmish"); g.transform.SetParent(parent, false);
            var k = g.AddComponent<CitySkirmish>(); k.Fill(parent, hotspots, seed, density); return k;
        }

        /// <summary>开关第 i 个战团(例如剧情推进到某处后, 那里的仗打完了)。</summary>
        public void SetHotspot(int i, bool on) { if (i >= 0 && i < _clusters.Count) _clusters[i].On = on; }

        void Fill(Transform parent, IList<Vector3> spots, int seed, int density)
        {
            var rnd = new System.Random(seed * 7 + 13);
            float R() => (float)rnd.NextDouble();
            int pairs = Mathf.Clamp(4 + 3 * density, 2, 14);
            int budget = 520 / Mathf.Max(1, spots.Count);
            pairs = Mathf.Min(pairs, Mathf.Max(2, (budget - 6) / 2));
            var M = parent != null ? parent.localToWorldMatrix : Matrix4x4.identity;
            int total = 0;
            for (int h = 0; h < spots.Count; h++)
            {
                var c = new Cluster { C = M.MultiplyPoint3x4(spots[h]), R = 9f + pairs * .6f };
                for (int q = 0; q < Kinds; q++) c.Live[q] = new List<Matrix4x4>();
                for (int q = 0; q < 4; q++) c.Dead[q] = new List<Matrix4x4>();
                float front = R() * Mathf.PI * 2;      // 两军交锋线的朝向: 禁军在一侧, 魔教在另一侧
                var fdir = new Vector3(Mathf.Sin(front), 0, Mathf.Cos(front)); var side = new Vector3(fdir.z, 0, -fdir.x);
                for (int i = 0; i < pairs; i++)
                {
                    float along = (R() - .5f) * c.R * 1.5f, depth = (R() - .5f) * c.R * .7f;
                    var mid = spots[h] + side * along + fdir * depth;
                    float yaw = front + (R() - .5f) * 1.1f; var d = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
                    float gap = .85f + R() * .35f;
                    float rk = R(); int kj = rk < .42f ? 0 : rk < .86f ? 1 : 3, km = R() < .55f ? 4 : 5;
                    if (kj == 3) gap += 1.1f;      // 骑兵: 马身长, 隔得远些
                    float sj = .94f + R() * .1f, sm = .94f + R() * .12f;
                    c.Live[kj].Add(M * Matrix4x4.TRS(mid - d * gap, Quaternion.LookRotation(d), Vector3.one * sj));      // 禁军面朝魔教
                    c.Live[km].Add(M * Matrix4x4.TRS(mid + d * gap, Quaternion.LookRotation(-d), Vector3.one * sm));
                    float pp = R();      // 一对人的出手相位: 一个攻时另一个守(错开半拍)
                    c.Men.Add(new Man { M = M * Matrix4x4.TRS(mid - d * gap, Quaternion.LookRotation(d), Vector3.one * sj), K = kj, Ph = pp });
                    c.Men.Add(new Man { M = M * Matrix4x4.TRS(mid + d * gap, Quaternion.LookRotation(-d), Vector3.one * sm), K = km, Ph = Mathf.Repeat(pp + .5f, 1f) });
                    if (R() < .45f) c.Live[KFlash].Add(M * Matrix4x4.TRS(mid + Vector3.up * (1.25f + R() * .4f), Quaternion.Euler(R() * 360, R() * 360, R() * 360), Vector3.one * (.8f + R() * .5f)));
                }
                // 弓手: 各在自家阵后一排, 朝对面放箭(禁军 2~3 人, 魔教 1~2 人)
                int nb = 2 + (int)(R() * 2), ne = 1 + (int)(R() * 2);
                for (int i = 0; i < nb + ne; i++)
                {
                    bool imp = i < nb; float along = (R() - .5f) * c.R * 1.3f;
                    var p = spots[h] + side * along + fdir * ((imp ? -1 : 1) * (c.R * .5f + R() * 2.5f));
                    float yaw = front + (imp ? 0 : Mathf.PI) + (R() - .5f) * .5f;
                    var am = M * Matrix4x4.TRS(p, Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0), Vector3.one * (.95f + R() * .08f));
                    c.Live[imp ? 2 : 6].Add(am); c.Men.Add(new Man { M = am, K = imp ? 2 : 6, Ph = R() });
                }
                // 尸身: 横七竖八, 两军都有
                int dead = 2 + density + (int)(R() * 2);
                for (int i = 0; i < dead; i++)
                {
                    float a = R() * Mathf.PI * 2, r = R() * c.R; var p = spots[h] + new Vector3(Mathf.Cos(a) * r, .2f, Mathf.Sin(a) * r);
                    float dyaw = R() * 360; var rot = Quaternion.Euler(0, dyaw, 0) * Quaternion.Euler(R() < .5f ? 88 : -88, 0, (R() - .5f) * 30);
                    int dk = (int)(R() * 4) & 3;
                    c.Dead[dk].Add(M * Matrix4x4.TRS(p, rot, Vector3.one));
                    c.Men.Add(new Man { M = M * Matrix4x4.TRS(p - new Vector3(0, .2f, 0), Quaternion.Euler(0, dyaw, 0), Vector3.one), K = DeadKind[dk], Dead = true });      // 精模: 倒地姿势在骨骼里
                }
                // 旗: 两军各一面, 插在各自阵后
                c.Live[KBanImp].Add(M * Matrix4x4.TRS(spots[h] - fdir * (c.R * .55f) + side * ((R() - .5f) * 6), Quaternion.Euler(0, front * Mathf.Rad2Deg + 90 + (R() - .5f) * 30, (R() - .5f) * 8), Vector3.one));
                c.Live[KBanEvil].Add(M * Matrix4x4.TRS(spots[h] + fdir * (c.R * .55f) + side * ((R() - .5f) * 6), Quaternion.Euler(0, front * Mathf.Rad2Deg - 90 + (R() - .5f) * 30, (R() - .5f) * 8), Vector3.one));
                c.B = new Bounds(c.C + Vector3.up * 2.5f, new Vector3(c.R * 2.6f, 9f, c.R * 2.6f));
                for (int q = 0; q < Kinds; q++) total += c.Live[q].Count; for (int q = 0; q < 4; q++) total += c.Dead[q].Count;
                _clusters.Add(c);
            }
            Instances = total;
            for (int q = 0; q < Kinds; q++) _bufLive[q] = new Matrix4x4[MaxInst];
            for (int q = 0; q < 4; q++) _bufDead[q] = new Matrix4x4[MaxInst];
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null || _meshes == null) return;
            GeometryUtility.CalculateFrustumPlanes(cam, _planes);
            var cp = cam.transform.position; float cd2 = CullDist * CullDist;
            for (int q = 0; q < Kinds; q++) _nLive[q] = 0; for (int q = 0; q < 4; q++) _nDead[q] = 0;
            int dc = 0;
            for (int i = 0; i < _clusters.Count; i++)
            {
                var c = _clusters[i]; if (!c.On) continue;
                if ((c.C - cp).sqrMagnitude > cd2 || !GeometryUtility.TestPlanesAABB(_planes, c.B)) continue;
                dc++;
                if (_men)
                {   // 精模: 旗与星芒仍用旧网格, 兵卒与尸身走 MortalCrowd
                    for (int q = KBanImp; q < Kinds; q++) { var l = c.Live[q]; var buf = _bufLive[q]; for (int j = 0; j < l.Count && _nLive[q] < MaxInst; j++) buf[_nLive[q]++] = l[j]; }
                    float tt = Time.time; foreach (var m in c.Men) Animate(m, tt);
                    continue;
                }
                for (int q = 0; q < Kinds; q++) { var l = c.Live[q]; var buf = _bufLive[q]; for (int j = 0; j < l.Count && _nLive[q] < MaxInst; j++) buf[_nLive[q]++] = l[j]; }
                for (int q = 0; q < 4; q++) { var l = c.Dead[q]; var buf = _bufDead[q]; for (int j = 0; j < l.Count && _nDead[q] < MaxInst; j++) buf[_nDead[q]++] = l[j]; }
            }
            int n = 0; int layer = gameObject.layer;
            if (_men) foreach (var k in _kit) if (k != null) { n += k.Pending; k.Flush(layer); }
            for (int q = 0; q < Kinds; q++) if (_nLive[q] > 0) { Graphics.DrawMeshInstanced(_meshes[q], 0, q == KBanImp || q == KBanEvil ? _still : _anim, _bufLive[q], _nLive[q], null, ShadowCastingMode.Off, false, layer); n += _nLive[q]; }
            for (int q = 0; q < 4; q++) if (_nDead[q] > 0) { Graphics.DrawMeshInstanced(_meshes[DeadKind[q]], 0, _still, _bufDead[q], _nDead[q], null, ShadowCastingMode.Off, false, layer); n += _nDead[q]; }
            DrawnClusters = dc; DrawnInstances = n;
        }

        /// <summary>
        /// 一名精模凡人的动作(布景, 不连 Sim): 捉对厮杀的按周期「对峙 → 前摇 → 劈砍/突刺 → 收招」循环(劈砍用 SwordSwing 同一条曲线),
        /// 弓手「开弓 → 撒放 → 再取箭」, 骑兵在原地勒马, 尸身倒地。周期相位来自生成时的随机数, 同一对人错开半拍(一攻一守)。
        /// </summary>
        void Animate(Man m, float t)
        {
            var mc = MortalCrowd.C.Idle; float u = t / 3.2f + m.Ph; var M = m.M;
            int k = m.K; MortalCrowd.Kit kit = k == 3 ? _kit[3] : _kit[k];
            if (m.Dead) { kit.Add(M, MortalCrowd.C.Dead, 1f); return; }
            if (k == 3)
            {   // 骑兵: 马原地踏步/勒马, 人竖枪, 不时平端冲刺的架势
                float x = Mathf.Repeat(t / 4.5f + m.Ph, 1f); var hc = x < .35f ? MortalCrowd.C.HWalk : MortalCrowd.C.Stand; float hu = x < .35f ? t * .9f + m.Ph : t * .3f + m.Ph;
                _kit[7].Add(M, hc, hu); kit.Add(M, x < .35f ? MortalCrowd.C.Charge : hc, hu); return;
            }
            if (k == 2 || k == 6)
            {
                float x = Mathf.Repeat(t / 3.6f + m.Ph, 1f) * 3.6f;
                if (x < .55f) { mc = MortalCrowd.C.Draw; u = x / .55f; } else if (x < .95f) { mc = MortalCrowd.C.Release; u = (x - .55f) / .4f; }
                kit.Add(M, mc, u); return;
            }
            bool pole = k == 0 || k == 5; float wind = pole ? .45f : .35f, P = 2.6f;
            float y = Mathf.Repeat(t / P + m.Ph, 1f) * P;
            M = M * Matrix4x4.Translate(new Vector3(0, 0, .22f * Mathf.Sin(t * .8f + m.Ph * 6.283f)));      // 进退步
            if (y >= 1f)
            {
                float a = y - 1f;
                if (pole) { mc = MortalCrowd.C.Thrust; u = a < wind ? a / wind * SwordSwing.HitU : SwordSwing.HitU + (1 - SwordSwing.HitU) * Mathf.Clamp01((a - wind) / .55f); }
                else
                {
                    float s = a < wind ? SwordSwing.MortalPhase(a / wind, -1) : SwordSwing.MortalPhase(-1, a - wind);
                    if (s >= 0 && s <= 1) { mc = MortalCrowd.C.Swing; u = s; } else if (s > 1) { mc = MortalCrowd.C.Recover; u = s - 1; }
                }
            }
            kit.Add(M, mc, u);
        }

        // ================================================================ 网格(一次性生成, 全局共享)
        static void Init()
        {
            if (_tried) return; _tried = true;
            var sh = Shader.Find("Qingyun/Crowd");
            if (sh == null || !sh.isSupported || !SystemInfo.supportsInstancing) { Debug.LogWarning("[Qingyun] CitySkirmish: Qingyun/Crowd shader unavailable — skirmish scenery off"); return; }
            // 材质从 Resources/Crowd/QYCrowd.mat 复制(资产勾了 GPU Instancing → 打包时保留实例化变体); 资产缺失时才退回运行时新建
            _anim = MortalCrowd.OldCrowdMat(1) ?? new Material(sh) { enableInstancing = true, name = "crowd_anim" }; _anim.SetFloat("_Anim", 1); _anim.SetFloat("_Speed", 1);
            _still = MortalCrowd.OldCrowdMat(0) ?? new Material(sh) { enableInstancing = true, name = "crowd_still" }; _still.SetFloat("_Anim", 0);
            // 兵卒精模(MortalCrowd): 禁军 枪兵/剑盾兵(长牌)/弓手/骑兵 + 战马, 魔教 刀盾手(圆盾)/长柄刀手/弓手
            if (MortalCrowd.Supported)
            {
                _kit = new[] { MortalCrowd.Get(MortalCrowd.Kind.Spear, true), MortalCrowd.Get(MortalCrowd.Kind.Sword, true), MortalCrowd.Get(MortalCrowd.Kind.Archer, true), MortalCrowd.Get(MortalCrowd.Kind.Rider, true),
                               MortalCrowd.Get(MortalCrowd.Kind.Dao, false), MortalCrowd.Get(MortalCrowd.Kind.Glaive, false), MortalCrowd.Get(MortalCrowd.Kind.Archer, false), MortalCrowd.Get(MortalCrowd.Kind.Horse, true) };
                _men = true; foreach (var kk in _kit) if (kk == null) _men = false;
            }
            _meshes = new Mesh[Kinds];
            for (int k = 0; k < Kinds; k++) _meshes[k] = BuildMesh(k);
        }

        class MB
        {
            public readonly List<Vector3> V = new List<Vector3>(); public readonly List<Vector3> N = new List<Vector3>(); public readonly List<Color> C = new List<Color>(); public readonly List<Vector2> UV = new List<Vector2>(); public readonly List<int> T = new List<int>();
            static readonly Vector3[] Fn = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            /// <summary>轴对齐盒(可绕 x 轴倾斜 tilt 度, 绕点 pivot)。sw = 手臂权重, e = 自发光。</summary>
            public void Box(Vector3 c, Vector3 s, Color col, float sw = 0, float e = 0, float tilt = 0, Vector3 pivot = default(Vector3))
            {
                if (KitMesh.Linear) col = col.linear;
                var r = Quaternion.Euler(tilt, 0, 0); var h = s * .5f;
                for (int f = 0; f < 6; f++)
                {
                    var n = Fn[f]; Vector3 u, v;
                    if (f < 2) { u = Vector3.forward; v = Vector3.up; } else if (f < 4) { u = Vector3.right; v = Vector3.forward; } else { u = Vector3.right; v = Vector3.up; }
                    int b = V.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        float a = (k == 0 || k == 3) ? -1 : 1, bb = k < 2 ? -1 : 1;
                        var p = Vector3.Scale(n + u * a + v * bb, h) + c;
                        p = r * (p - pivot) + pivot; V.Add(p); N.Add(r * n); C.Add(col); UV.Add(new Vector2(sw, e));
                    }
                    T.Add(b); T.Add(b + 1); T.Add(b + 2); T.Add(b); T.Add(b + 2); T.Add(b + 3);
                }
            }
            /// <summary>细长菱形片(星芒 / 旗面), 两面都画(着色器 Cull Off)。</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, float e = 0)
            {
                if (KitMesh.Linear) col = col.linear;
                var n = Vector3.Cross(b - a, c - a).normalized; int i = V.Count;
                V.Add(a); V.Add(b); V.Add(c); V.Add(d); for (int k = 0; k < 4; k++) { N.Add(n); C.Add(col); UV.Add(new Vector2(0, e)); }
                T.Add(i); T.Add(i + 1); T.Add(i + 2); T.Add(i); T.Add(i + 2); T.Add(i + 3);
            }
            public Mesh Make(string name)
            {
                var m = new Mesh { name = name }; m.SetVertices(V); m.SetNormals(N); m.SetColors(C); m.SetUVs(0, UV); m.SetTriangles(T, 0);
                m.RecalculateBounds(); var b = m.bounds; b.Expand(1.5f); b.max += Vector3.up * 2.6f; m.bounds = b; return m;      // 上方留出纵跳的高度
            }
        }

        static Mesh BuildMesh(int kind)
        {
            var m = new MB();
            if (kind == KFlash)
            {
                // 交击星芒: 三片交叉的细长菱形, 金白色(兵刃相撞的火星, 不是剑光)
                var gold = new Color(1f, .86f, .55f, 0);
                for (int q = 0; q < 3; q++)
                {
                    var r = Quaternion.Euler(q * 60, q * 35, q * 25); Vector3 a = r * new Vector3(0, .9f, 0), b = r * new Vector3(.05f, 0, 0), c = r * new Vector3(0, -.9f, 0), d = r * new Vector3(-.05f, 0, 0);
                    m.Quad(a, b, c, d, gold, 6f);
                    a = r * new Vector3(.35f, 0, 0); c = r * new Vector3(-.35f, 0, 0); b = r * new Vector3(0, .04f, 0); d = r * new Vector3(0, -.04f, 0);
                    m.Quad(a, b, c, d, gold, 6f);
                }
                return m.Make("crowd_flash");
            }
            if (kind == KBanImp || kind == KBanEvil)
            {
                bool imp = kind == KBanImp; var pole = new Color(.26f, .17f, .1f, 0);
                m.Box(new Vector3(0, 3.1f, 0), new Vector3(.12f, 6.2f, .12f), pole);
                var cloth = imp ? new Color(.72f, .12f, .08f, 0) : new Color(.1f, .08f, .1f, 0); var trim = imp ? new Color(.95f, .75f, .25f, 0) : new Color(.6f, .1f, .14f, 0);
                // 竖幅(略带弧度的两段), 一侧镶边
                m.Box(new Vector3(.75f, 4.9f, 0), new Vector3(1.4f, 2.2f, .04f), cloth);
                m.Box(new Vector3(.82f, 3.45f, .05f), new Vector3(1.25f, .8f, .04f), cloth);
                m.Box(new Vector3(1.47f, 4.4f, 0), new Vector3(.08f, 3.0f, .06f), trim);
                m.Box(new Vector3(.75f, 4.9f, .03f), new Vector3(.6f, .6f, .02f), trim, 0, imp ? .4f : .8f);      // 旗心字号(暗夜里略亮)
                m.Box(new Vector3(0, 6.3f, 0), new Vector3(.2f, .2f, .2f), trim);
                return m.Make(imp ? "crowd_banner_imp" : "crowd_banner_evil");
            }
            // —— 凡人兵卒(没有剑光法光, 全是铁木皮革) ——
            bool imp2 = kind <= 3, archer = kind == 2 || kind == 6, cav = kind == 3;
            float jump = archer || cav ? 0 : 1;      // 顶点色 alpha: 步战近身的武者会纵跳
            Color J(float r, float g, float b) => new Color(r, g, b, jump);
            Color skin = J(.78f, .6f, .48f), boot = J(.12f, .1f, .09f), steel = J(.72f, .74f, .78f), wood = J(.35f, .24f, .14f), leather = J(.36f, .25f, .16f);
            Color body, under, trimC, head;
            if (imp2) { body = J(.62f, .14f, .1f); under = J(.3f, .22f, .16f); trimC = J(.55f, .5f, .42f); head = J(.4f, .38f, .36f); }      // 禁军: 红袄 + 铁札甲 + 铁盔红缨
            else { body = J(.14f, .12f, .14f); under = J(.3f, .08f, .1f); trimC = J(.42f, .12f, .14f); head = J(.08f, .07f, .08f); }      // 魔教军: 黑衣暗红, 皮甲黑巾
            if (archer && imp2) { trimC = leather; }      // 弓手只穿皮甲
            float y0 = 0;
            if (cav)
            {
                // 战马: 躯干 + 颈 + 头 + 四腿(静止的奔跑姿) + 尾 + 鞍; 骑手坐在鞍上(y0 抬高)
                Color horse = J(.32f, .22f, .15f), mane = J(.1f, .08f, .07f), saddle = J(.5f, .1f, .08f);
                m.Box(new Vector3(0, 1.35f, 0), new Vector3(.62f, .7f, 1.9f), horse);
                m.Box(new Vector3(0, 1.85f, .95f), new Vector3(.34f, .8f, .4f), horse, 0, 0, -35, new Vector3(0, 1.55f, .85f));
                m.Box(new Vector3(0, 2.2f, 1.32f), new Vector3(.28f, .3f, .62f), horse);
                m.Box(new Vector3(0, 2.05f, .95f), new Vector3(.08f, .5f, .3f), mane, 0, 0, -35, new Vector3(0, 1.55f, .85f));
                m.Box(new Vector3(-.2f, .55f, .7f), new Vector3(.15f, 1.1f, .16f), horse, 0, 0, -18, new Vector3(-.2f, 1.1f, .7f));
                m.Box(new Vector3(.2f, .55f, .62f), new Vector3(.15f, 1.1f, .16f), horse, 0, 0, 12, new Vector3(.2f, 1.1f, .62f));
                m.Box(new Vector3(-.2f, .55f, -.7f), new Vector3(.15f, 1.1f, .16f), horse, 0, 0, 20, new Vector3(-.2f, 1.1f, -.7f));
                m.Box(new Vector3(.2f, .55f, -.62f), new Vector3(.15f, 1.1f, .16f), horse, 0, 0, -10, new Vector3(.2f, 1.1f, -.62f));
                m.Box(new Vector3(0, 1.35f, -1.1f), new Vector3(.1f, .6f, .12f), mane, 0, 0, 30, new Vector3(0, 1.6f, -.95f));
                m.Box(new Vector3(0, 1.74f, -.05f), new Vector3(.66f, .1f, .6f), saddle);
                y0 = 1.05f;
            }
            // 腿(步战弓步; 骑手两腿跨在马腹两侧) + 下摆 + 躯干 + 头
            if (cav) { m.Box(new Vector3(-.36f, 1.5f, .05f), new Vector3(.14f, .62f, .2f), boot); m.Box(new Vector3(.36f, 1.5f, .05f), new Vector3(.14f, .62f, .2f), boot); }
            else
            {
                m.Box(new Vector3(-.12f, .42f, .18f), new Vector3(.17f, .84f, .2f), boot);
                m.Box(new Vector3(.12f, .42f, -.2f), new Vector3(.17f, .84f, .2f), boot);
                m.Box(new Vector3(0, .78f, 0), new Vector3(.5f, .34f, .34f), under);
            }
            m.Box(new Vector3(0, y0 + 1.17f, 0), new Vector3(.46f, .56f, .28f), body);
            m.Box(new Vector3(0, y0 + 1.08f, .02f), new Vector3(.48f, .08f, .3f), trimC);      // 腰带
            m.Box(new Vector3(0, y0 + 1.28f, .02f), new Vector3(.5f, .3f, .3f), trimC);       // 胸甲(札甲 / 皮甲)
            m.Box(new Vector3(0, y0 + 1.57f, 0), new Vector3(.22f, .25f, .23f), skin);
            if (imp2) { m.Box(new Vector3(0, y0 + 1.73f, 0), new Vector3(.27f, .12f, .27f), archer ? leather : head); if (!archer) m.Box(new Vector3(0, y0 + 1.84f, 0), new Vector3(.05f, .14f, .05f), J(.8f, .1f, .08f)); }      // 铁盔 + 红缨 / 弓手皮帽
            else m.Box(new Vector3(0, 1.66f, -.03f), new Vector3(.28f, .3f, .3f), head);      // 黑巾
            var piv = new Vector3(0, 1.36f, 0);
            if (archer)
            {
                // 弓手: 左臂前伸持弓, 右手拉弦到腮边; 左腰挎短剑, 背后箭壶
                m.Box(new Vector3(-.2f, 1.42f, .32f), new Vector3(.1f, .11f, .62f), body);
                m.Box(new Vector3(-.2f, 1.42f, .66f), new Vector3(.1f, .1f, .1f), skin);
                m.Box(new Vector3(-.2f, 1.42f, .7f), new Vector3(.04f, 1.35f, .05f), wood, 0, 0, -8, new Vector3(-.2f, 1.42f, .7f));      // 弓臂
                m.Box(new Vector3(-.12f, 1.42f, .42f), new Vector3(.01f, 1.2f, .01f), J(.85f, .82f, .7f), 0, 0, -8, new Vector3(-.12f, 1.42f, .42f));      // 弓弦(拉满)
                m.Box(new Vector3(.16f, 1.46f, .12f), new Vector3(.1f, .11f, .36f), body);
                m.Box(new Vector3(-.04f, 1.44f, .5f), new Vector3(.02f, .02f, .9f), wood);      // 搭在弦上的箭
                m.Box(new Vector3(-.3f, .92f, .08f), new Vector3(.05f, .07f, .55f), steel, 0, 0, 55, new Vector3(-.3f, 1f, .05f));      // 腰间短剑
                m.Box(new Vector3(.12f, 1.3f, -.22f), new Vector3(.14f, .55f, .14f), leather, 0, 0, -15, new Vector3(.12f, 1.3f, -.22f));      // 箭壶
                return m.Make("crowd_" + kind);
            }
            if (cav)
            {
                // 骑兵: 左手控缰, 右手平端长枪冲阵(不做劈砍, 随进退整体前冲)
                m.Box(new Vector3(-.26f, y0 + 1.12f, .25f), new Vector3(.1f, .1f, .45f), body);
                m.Box(new Vector3(.3f, y0 + 1.22f, .25f), new Vector3(.1f, .11f, .45f), body);
                m.Box(new Vector3(.3f, y0 + 1.2f, .6f), new Vector3(.05f, .05f, 3.2f), wood);
                m.Box(new Vector3(.3f, y0 + 1.2f, 2.3f), new Vector3(.04f, .1f, .32f), steel);
                return m.Make("crowd_" + kind);
            }
            // 副手: 剑盾兵 / 刀盾手持盾, 枪兵与长柄刀手双手持兵(左臂也搭在杆上)
            bool shield = kind == 1 || kind == 4, pole2 = kind == 0 || kind == 5;
            if (shield)
            {
                Color sc = imp2 ? J(.55f, .12f, .08f) : J(.2f, .15f, .12f), boss = imp2 ? J(.85f, .68f, .25f) : J(.5f, .48f, .45f);
                m.Box(new Vector3(-.3f, 1.12f, .12f), new Vector3(.1f, .5f, .12f), body);
                if (imp2) { m.Box(new Vector3(-.36f, 1.0f, .32f), new Vector3(.08f, 1.0f, .6f), sc); m.Box(new Vector3(-.41f, 1.05f, .32f), new Vector3(.03f, .2f, .2f), boss); }      // 禁军长方大盾
                else { m.Box(new Vector3(-.36f, 1.1f, .3f), new Vector3(.08f, .62f, .62f), sc); m.Box(new Vector3(-.41f, 1.1f, .3f), new Vector3(.03f, .16f, .16f), boss); }      // 魔教圆藤牌
            }
            else m.Box(new Vector3(-.2f, 1.3f, .3f), new Vector3(.1f, .11f, .5f), body, .6f, 0, 25, piv);
            // 持兵手臂(绕肩 y=1.36 劈砍 / 刺击) + 兵器
            const float sw = 1f;
            m.Box(new Vector3(.3f, 1.36f, .25f), new Vector3(.11f, .12f, .5f), body, sw, 0, 25, piv);
            m.Box(new Vector3(.3f, 1.36f, .52f), new Vector3(.1f, .1f, .1f), skin, sw, 0, 25, piv);
            if (pole2)
            {
                m.Box(new Vector3(.3f, 1.36f, .9f), new Vector3(.05f, .05f, 2.6f), wood, sw, 0, 25, piv);      // 杆
                if (kind == 0) m.Box(new Vector3(.3f, 1.36f, 2.3f), new Vector3(.04f, .1f, .3f), steel, sw, 0, 25, piv);      // 枪头
                else m.Box(new Vector3(.3f, 1.42f, 2.3f), new Vector3(.03f, .24f, .5f), steel, sw, 0, 25, piv);      // 长柄大刀
            }
            else
            {
                float len = kind == 4 ? .85f : .8f, w = kind == 4 ? .1f : .05f;      // 魔教单刀宽, 禁军直剑窄
                m.Box(new Vector3(.3f, 1.36f, .52f + len * .5f + .05f), new Vector3(.03f, w, len), steel, sw, 0, 25, piv);
                m.Box(new Vector3(.3f, 1.36f, .6f), new Vector3(.06f, .14f, .03f), J(.6f, .5f, .3f), sw, 0, 25, piv);      // 护手
            }
            return m.Make("crowd_" + kind);
        }
    }
}
