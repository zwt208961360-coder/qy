using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 邪道第五章皇城的凡人军队(Sim.Evil5Mortals, 见 Core/Sim/Sim.Evil5.Army.cs)的画法: 每个兵都是普通 Actor, 不建 ActorView(WorldView.Skip),
    /// 像观星楼一样交给 GuanxingCrowd → MortalCrowd 按兵种 × 动作帧批量画(守城 = 禁军配色, 攻城 = 黑甲配色; GxSoldier.Ally 只用来挑配色)。
    /// 另画: 旗手的旗、箭、撞车(撞门时撞木前后荡)、云梯(扛着走 / 搭在墙上)。墙头的人站在墙顶高度(Core 里就在墙顶上)、面朝城外。
    /// </summary>
    public sealed class CityCrowd : MonoBehaviour
    {
        static CityCrowd _i; static System.Func<Actor, bool> _mine; static readonly Actor _probe = new Actor { Kind = Sim.GxSoldierKind };
        GuanxingCrowd _crowd; WorldEnv _env;
        static Mesh _arrow, _ram, _log, _ladder, _flagImp, _flagBlk; static Material _mat; static bool _tried;
        readonly List<Matrix4x4> _arrows = new List<Matrix4x4>(), _flagsI = new List<Matrix4x4>(), _flagsB = new List<Matrix4x4>(), _props = new List<Matrix4x4>(), _logs = new List<Matrix4x4>(), _ladders = new List<Matrix4x4>();
        readonly Matrix4x4[] _buf = new Matrix4x4[1023];
        /// <summary>上一帧画了多少个兵 / 箭(AutoShot ev5perf 用)。</summary>
        public static int Drawn, DrawnArrows;

        /// <summary>GameApp.BeginEvil5Fight 调用(在 Sim.StartFight 之前): 挂上常驻组件, 并让 WorldView 不给凡人兵建 ActorView。</summary>
        public static void Ensure(Transform parent)
        {
            if (_i == null) { var g = new GameObject("QY_CityCrowd"); g.transform.SetParent(parent, false); _i = g.AddComponent<CityCrowd>(); }
            InstallSkip();
        }

        /// <summary>WorldView.Skip 是单个委托(骑手、观星楼也会设): 包在已有的外面; 已经能跳过凡人兵就不再包。</summary>
        static void InstallSkip()
        {
            if (!GuanxingCrowd.Ok) return;      // 精模不可用: 退回 ActorView 的人形
            var cur = WorldView.Skip; if (cur != null && cur(_probe)) return;
            _mine = a => a.Kind == Sim.GxSoldierKind || (cur != null && cur(a)); WorldView.Skip = _mine;
        }

        // ============================================================ 网格
        sealed class Mb
        {
            readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); readonly List<Color> C = new List<Color>(); readonly List<Vector2> UV = new List<Vector2>(); readonly List<int> T = new List<int>();
            static readonly Vector3[] Fn = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            public void Box(Vector3 c, Vector3 s, Color col, Quaternion? rot = null)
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
                        V.Add(c + r * Vector3.Scale(n + u * a + v * bb, h)); N.Add(r * n); C.Add(col); UV.Add(Vector2.zero);
                    }
                    T.Add(b); T.Add(b + 1); T.Add(b + 2); T.Add(b); T.Add(b + 2); T.Add(b + 3);
                }
            }
            public void Rod(Vector3 a, Vector3 b, float w, Color col)
            {
                var d = b - a; float l = d.magnitude; if (l < 1e-4f) return;
                Box((a + b) * .5f, new Vector3(w, w, l), col, Quaternion.LookRotation(d / l, Mathf.Abs(d.y / l) > .98f ? Vector3.forward : Vector3.up));
            }
            public Mesh Make(string name)
            {
                var m = new Mesh { name = name }; m.SetVertices(V); m.SetNormals(N); m.SetColors(C); m.SetUVs(0, UV); m.SetTriangles(T, 0);
                m.RecalculateBounds(); var bb = m.bounds; bb.Expand(1f); m.bounds = bb; return m;
            }
        }

        static readonly Color Wood = new Color(.36f, .25f, .14f), Dark = new Color(.18f, .12f, .08f), Iron = new Color(.3f, .3f, .32f), Hide = new Color(.32f, .24f, .17f);

        static void Init()
        {
            if (_tried) return; _tried = true;
            var sh = Shader.Find("Qingyun/Crowd");
            if (sh == null || !sh.isSupported || !SystemInfo.supportsInstancing) { Debug.LogWarning("[Qingyun] CityCrowd: Qingyun/Crowd unavailable — arrows/ram/ladders not drawn"); return; }
            _mat = MortalCrowd.OldCrowdMat(0) ?? new Material(sh) { enableInstancing = true, name = "city_props" }; _mat.SetFloat("_Anim", 0);
            var m = new Mb(); m.Box(new Vector3(0, 0, 0), new Vector3(.035f, .035f, .8f), Wood); m.Box(new Vector3(0, 0, .44f), new Vector3(.06f, .06f, .12f), Iron); m.Box(new Vector3(0, 0, -.38f), new Vector3(.01f, .09f, .12f), new Color(.85f, .82f, .75f)); _arrow = m.Make("e5_arrow");
            // 撞车: 四轮木架 + 生牛皮人字顶棚(局部 +z = 车头)
            m = new Mb();
            for (int s = -1; s <= 1; s += 2) { m.Box(new Vector3(s * .95f, .75f, 0), new Vector3(.18f, .18f, 4.6f), Wood); for (int k = -1; k <= 1; k += 2) { m.Box(new Vector3(s * .95f, 1.4f, k * 2f), new Vector3(.16f, 1.6f, .16f), Wood); m.Box(new Vector3(s * 1.08f, .5f, k * 1.6f), new Vector3(.12f, 1f, 1f), Dark); } }
            m.Box(new Vector3(0, 2.25f, 0), new Vector3(.2f, .2f, 4.6f), Wood);
            for (int s = -1; s <= 1; s += 2) m.Box(new Vector3(s * .62f, 2.05f, 0), new Vector3(1.4f, .08f, 4.9f), Hide, Quaternion.Euler(0, 0, s * 32f));
            _ram = m.Make("e5_ram");
            m = new Mb(); m.Box(new Vector3(0, 0, 0), new Vector3(.46f, .46f, 5.8f), Wood); m.Box(new Vector3(0, 0, 3f), new Vector3(.58f, .58f, .5f), Iron); _log = m.Make("e5_ram_log");
            // 云梯: 两根梯帮 + 横档(局部: 脚在原点, 顶端在 (0, 14.4, 1.5) —— Unity +z = Core 北, 靠向城墙)
            m = new Mb(); var top = new Vector3(0, 14.6f, 1.5f);
            for (int s = -1; s <= 1; s += 2) m.Rod(new Vector3(s * .38f, 0, 0), top + new Vector3(s * .32f, 0, 0), .12f, Wood);
            for (int k = 1; k < 24; k++) { float u = k / 24f; var c = Vector3.Lerp(Vector3.zero, top, u); m.Box(c, new Vector3(.7f - .06f * u, .06f, .06f), Wood); }
            m.Box(top + new Vector3(0, .1f, .15f), new Vector3(.9f, .12f, .22f), Iron);      // 顶端铁钩
            _ladder = m.Make("e5_ladder");
            _flagImp = Flag(new Color(.72f, .12f, .08f), new Color(.92f, .76f, .3f));      // 禁军: 朱旗金边
            _flagBlk = Flag(new Color(.1f, .09f, .1f), new Color(.62f, .1f, .07f));      // 黑甲: 黑旗赤边
        }

        static Mesh Flag(Color cloth, Color trim)
        {
            var m = new Mb(); m.Box(new Vector3(0, 2.4f, 0), new Vector3(.07f, 4.8f, .07f), Dark);
            m.Box(new Vector3(0, 3.9f, -.62f), new Vector3(.03f, 1.5f, 1.2f), cloth); m.Box(new Vector3(0, 3.15f, -.62f), new Vector3(.035f, .12f, 1.24f), trim); m.Box(new Vector3(0, 4.65f, -.62f), new Vector3(.035f, .12f, 1.24f), trim);
            m.Box(new Vector3(0, 4.85f, 0), new Vector3(.14f, .14f, .14f), trim);
            return m.Make("e5_flag");
        }

        // ============================================================ 每帧
        void LateUpdate()
        {
            Drawn = 0; DrawnArrows = 0;
            var app = GameApp.I; if (app == null || app.Sim == null) return;
            var sim = app.Sim; var X = sim.Evil5Mortals; if (!sim.Evil5On || X == null) return;
            if (WorldView.Skip == null) InstallSkip();
            Init();
            if (_crowd == null && GuanxingCrowd.Ok) _crowd = new GuanxingCrowd();
            if (sim.Env != _env) { _env = sim.Env; if (_crowd != null) _crowd.Clear(); }
            float now = sim.Time; _arrows.Clear(); _flagsI.Clear(); _flagsB.Clear(); _props.Clear(); _logs.Clear(); _ladders.Clear();
            foreach (var u in X.M.Units)
            {
                var A = u.A; if (A.Gone && !A.Dead) continue;
                if (_crowd != null) { _crowd.Add(u.S, now); Drawn++; }
                if (u.Flag && !A.Dead)
                {
                    var rot = U.YawRot(A.Yaw); var p = new Vector3(A.Pos.X, A.Pos.Y, -A.Pos.Z) + rot * new Vector3(.34f, 0, .12f);
                    float sway = Mathf.Sin(now * 1.7f + A.Id) * 6f;
                    (u.Def ? _flagsI : _flagsB).Add(Matrix4x4.TRS(p, rot * Quaternion.Euler(0, 90 + sway, 0), Vector3.one));
                }
            }
            foreach (var sh in X.M.Shots)
            {
                var v = new Vector3(sh.Vel.X, sh.Vel.Y, -sh.Vel.Z); if (v.sqrMagnitude < 1e-4f) continue;
                _arrows.Add(Matrix4x4.TRS(new Vector3(sh.Pos.X, sh.Pos.Y, -sh.Pos.Z), Quaternion.LookRotation(v), Vector3.one));
            }
            DrawnArrows = _arrows.Count;
            // 撞车(门破后扔在门洞外)
            {
                var R = X.Ram; var rot = U.YawRot(R.Yaw); var p = new Vector3(R.Pos.X, R.Pos.Y, -R.Pos.Z);
                _props.Add(Matrix4x4.TRS(p, rot, Vector3.one));
                float since = now - R.HitT, swing = since >= 0 && since < 1.2f ? Mathf.Sin(Mathf.Clamp01(since / 1.2f) * Mathf.PI * 2f) * .9f : 0;      // 撞一下: 先前冲(撞上门)再荡回
                _logs.Add(Matrix4x4.TRS(p + rot * new Vector3(0, 1.75f, .6f + swing), rot, Vector3.one));
            }
            // 云梯: 搭在墙上 / 由扛梯的人扛着走
            float wz = CityPlan.InnerS + CityPlan.WallT * .5f;
            foreach (var L in X.Ladders)
            {
                if (L.Up) { _ladders.Add(Matrix4x4.TRS(new Vector3(L.X, 0, -(wz + 1.55f)), Quaternion.identity, Vector3.one)); continue; }
                Vector3 c = Vector3.zero; int n = 0; foreach (var c0 in L.Team) if (!c0.A.Dead) { c += new Vector3(c0.A.Pos.X, c0.A.Pos.Y, -c0.A.Pos.Z); n++; }
                if (n == 0) continue; c /= n;
                _ladders.Add(Matrix4x4.TRS(c + new Vector3(0, 1.55f, -7.34f), Quaternion.Euler(84.1f, 0, 0), Vector3.one));      // 平扛在肩上(梯身沿南北, 梯头朝城)
            }
            int layer = gameObject.layer;
            if (_crowd != null) _crowd.Flush(layer);
            if (_mat == null) return;
            Draw(_arrow, _arrows, layer, false); Draw(_flagImp, _flagsI, layer, true); Draw(_flagBlk, _flagsB, layer, true);
            Draw(_ram, _props, layer, true); Draw(_log, _logs, layer, true); Draw(_ladder, _ladders, layer, true);
        }

        void Draw(Mesh m, List<Matrix4x4> list, int layer, bool shadow)
        {
            if (m == null || list.Count == 0) return;
            for (int i = 0; i < list.Count; i += _buf.Length)
            {
                int n = Mathf.Min(_buf.Length, list.Count - i); list.CopyTo(i, _buf, 0, n);
                Graphics.DrawMeshInstanced(m, 0, _mat, _buf, n, null, shadow ? ShadowCastingMode.On : ShadowCastingMode.Off, true, layer);
            }
        }
    }
}
