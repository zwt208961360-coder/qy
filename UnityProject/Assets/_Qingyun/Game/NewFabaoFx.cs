using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>血蝠的低模: 暗红蝙蝠(身体 + 两片三角翼, 翼可绕身体扑动)。朝向 +Z, 翼展约 1.2 米(再乘 VisualScale)。</summary>
    public static class BatArt
    {
        static Mesh _wingR, _wingL;
        static Mesh Wing(int side)
        {
            var v = new[] { new Vector3(0, 0, .12f), new Vector3(side * .62f, .05f, .12f), new Vector3(side * .5f, .03f, -.12f), new Vector3(side * .28f, 0, -.18f), new Vector3(0, 0, -.22f) };
            var t = new List<int>();
            for (int i = 1; i <= 3; i++) { t.Add(0); t.Add(i); t.Add(i + 1); t.Add(0); t.Add(i + 1); t.Add(i); }      // 双面
            var m = new Mesh { name = "bat wing" }; m.vertices = v; m.triangles = t.ToArray(); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        public static void Build(Transform p, out Transform wl, out Transform wr)
        {
            if (_wingR == null) { _wingR = Wing(1); _wingL = Wing(-1); }
            var wing = Mats.Glow(new Color(.42f, .03f, .06f), .8f, false);
            var body = Mats.Toon(new Color(.16f, .02f, .04f), .4f, new Color(.2f, .01f, .02f), .5f);
            var eye = Mats.Glow(new Color(1f, .3f, .2f), 2f, false);
            Prim.Make(PrimitiveType.Sphere, p, body, Vector3.zero, new Vector3(.17f, .15f, .34f), "bat body");
            Prim.Make(PrimitiveType.Sphere, p, body, new Vector3(0, .03f, .2f), Vector3.one * .15f, "bat head");
            for (int s = -1; s <= 1; s += 2)
            {
                Prim.Make(PrimitiveType.Sphere, p, eye, new Vector3(s * .045f, .06f, .29f), Vector3.one * .035f, "bat eye");
                var ear = MeshLib.MakeCone(p, body, new Vector3(s * .05f, .13f, .2f), new Vector3(.05f, .1f, .05f)); ear.name = "bat ear";
            }
            wl = Prim.Empty("wingL", p).transform; wr = Prim.Empty("wingR", p).transform;
            var gl = new GameObject("w"); gl.transform.SetParent(wl, false); gl.AddComponent<MeshFilter>().sharedMesh = _wingL; var rl = gl.AddComponent<MeshRenderer>(); rl.sharedMaterial = wing; rl.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var gr = new GameObject("w"); gr.transform.SetParent(wr, false); gr.AddComponent<MeshFilter>().sharedMesh = _wingR; var rr = gr.AddComponent<MeshRenderer>(); rr.sharedMaterial = wing; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        /// <summary>翼扑动: 绕身体前后轴(z)上下摆。</summary>
        public static void Flap(Transform wl, Transform wr, float t, float seed)
        {
            float a = Mathf.Sin(t * 22f + seed) * 38f + 8f;
            if (wl != null) wl.localRotation = Quaternion.Euler(0, 0, -a);
            if (wr != null) wr.localRotation = Quaternion.Euler(0, 0, a);
        }
    }

    /// <summary>
    /// 新法宝画面(判书印记与细线 / 梯云纵气浪与残影 / 护体剑罡剑影球 / 蝉蜕衣衣影 / 匿众纱灰纱)。
    /// 持续状态每帧直接读 GameApp.I.Sim 的 Actor 字段; 首次使用时自动创建(Hud 里 Ensure)。血蝠本体在 WeaponView(Views.cs)里画。
    /// </summary>
    public class NewFabaoFx : MonoBehaviour
    {
        public static NewFabaoFx Instance;
        public static NewFabaoFx Ensure()
        {
            if (Instance != null) return Instance;
            var g = new GameObject("QY_NewFabaoFx"); if (GameApp.I != null) g.transform.SetParent(GameApp.I.transform, false);
            Instance = g.AddComponent<NewFabaoFx>(); return Instance;
        }

        static readonly int IdBase = Shader.PropertyToID("_BaseColor"), IdColor = Shader.PropertyToID("_Color");
        static void SetC(Material m, Color c) { if (m == null) return; if (m.HasProperty(IdBase)) m.SetColor(IdBase, c); if (m.HasProperty(IdColor)) m.SetColor(IdColor, c); }
        static Material _gGlass, _gGlow, _gPuff, _gRing, _gLine;
        static Material PGlass { get { return _gGlass != null ? _gGlass : (_gGlass = Mats.Glass(Color.white, true)); } }
        static Material PGlow { get { return _gGlow != null ? _gGlow : (_gGlow = Mats.Glow(Color.white, 1f, false)); } }
        static Material PPuff { get { return _gPuff != null ? _gPuff : (_gPuff = Art.GlowTex(Art.SoftPuffTex, Color.white)); } }
        static Material PRing { get { return _gRing != null ? _gRing : (_gRing = Art.GlowTex(Art.RingTex, Color.white)); } }

        // ---------- 短命小件 ----------
        class Piece { public GameObject Go; public Material M; public float T, Life, Grow, Grav; public Vector3 Vel, S0; public Color C; }
        readonly List<Piece> _pieces = new List<Piece>();
        Piece Add(PrimitiveType t, Material proto, Vector3 pos, Vector3 scale, Color c, float life, bool billboard)
        {
            var m = new Material(proto); var g = Prim.Make(t, transform, m, Vector3.zero, scale, "nf"); g.transform.position = pos;
            if (billboard) g.AddComponent<Billboard>();
            var p = new Piece { Go = g, M = m, Life = life, C = c, S0 = scale }; SetC(m, c); _pieces.Add(p); return p;
        }

        // ---------- 每个角色一份的持续件 ----------
        class AV
        {
            public GameObject Shell; public Material ShellM; public Transform[] Blades; public Transform BladeRoot;
            public GameObject Mark; public LineRenderer Line; public GameObject Veil; public Material VeilM;
            public float PrevTiyun, PrevChantui;
        }
        readonly Dictionary<Actor, AV> _av = new Dictionary<Actor, AV>();
        readonly List<Actor> _gone = new List<Actor>();
        readonly HashSet<Actor> _marked = new HashSet<Actor>(); readonly Dictionary<Actor, Actor> _markBy = new Dictionary<Actor, Actor>();

        void OnDestroy() { foreach (var p in _pieces) if (p.M != null) Destroy(p.M); if (Instance == this) Instance = null; }

        void Update()
        {
            var app = GameApp.I; var sim = app != null ? app.Sim : null; if (sim == null) return;
            float dt = Time.deltaTime, now = Time.time; var me = app.Local;
            // 清理已不在场的角色
            _gone.Clear(); foreach (var kv in _av) if (kv.Key == null || kv.Key.Gone || !sim.Actors.Contains(kv.Key)) _gone.Add(kv.Key);
            foreach (var a in _gone) { Kill(_av[a]); _av.Remove(a); }
            // 判书: 谁被标记(只显示给下判书者自己和他的队友)
            _marked.Clear(); _markBy.Clear();
            for (int i = 0; i < sim.Actors.Count; i++)
            {
                var A = sim.Actors[i]; if (A.PanshuT > 0 && A.PanshuTgt != null && !A.Dead && !A.Gone && (me == null || A == me || A.Team == me.Team)) { _marked.Add(A.PanshuTgt); _markBy[A.PanshuTgt] = A; }
            }
            for (int i = 0; i < sim.Actors.Count; i++)
            {
                var A = sim.Actors[i]; if (A.Gone) continue;
                AV v; if (!_av.TryGetValue(A, out v)) { v = new AV(); _av[A] = v; }
                var chest = U.V(A.Chest);
                // —— 护体剑罡 ——
                bool jg = A.JgOn && !A.Dead && !A.Hid || (A.JgOn && A == me);
                if (jg && v.Shell == null) BuildShell(v);
                if (v.Shell != null)
                {
                    if (v.Shell.activeSelf != jg) v.Shell.SetActive(jg);
                    if (jg)
                    {
                        float pulse = Mathf.Clamp01(A.JgPulse / .2f), cap = Mathf.Clamp01(A.JgCap / 50f);
                        v.Shell.transform.position = chest; float r = 3.8f * (1f + .08f * pulse + .015f * Mathf.Sin(now * 6f)); v.Shell.transform.localScale = Vector3.one * r;
                        SetC(v.ShellM, Color.Lerp(new Color(.75f, .88f, 1f, .10f + .05f * cap), new Color(1f, .95f, .7f, .55f), pulse));
                        v.BladeRoot.position = chest; v.BladeRoot.rotation = Quaternion.Euler(0, now * 70f, 0);
                        for (int b = 0; b < v.Blades.Length; b++) { float lat = (b % 3 - 1) * .55f; float ang = b / (float)v.Blades.Length * Mathf.PI * 2f; var dir = new Vector3(Mathf.Cos(ang) * Mathf.Cos(lat), Mathf.Sin(lat), Mathf.Sin(ang) * Mathf.Cos(lat));
                            v.Blades[b].localPosition = dir * 1.9f * (1f + .08f * pulse); v.Blades[b].localRotation = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up).sqrMagnitude > .01f ? Vector3.Cross(dir, Vector3.up) : Vector3.forward, dir) * Quaternion.Euler(0, 0, 0); }
                    }
                }
                // —— 梯云纵: 起手一圈气浪, 持续时拖竖直残影 ——
                if (A.TiyunT > 0)
                {
                    if (v.PrevTiyun <= 0)
                    {
                        var ring = Add(PrimitiveType.Quad, PRing, U.V(A.Pos) + Vector3.up * .15f, Vector3.one * 1.2f, new Color(.55f, 1f, .95f, .8f), .5f, false); ring.Grow = 3.2f; ring.Go.transform.rotation = Quaternion.Euler(90, 0, 0);
                    }
                    for (int k = 0; k < 2; k++)
                    {
                        var o = new Vector3(Random.Range(-.45f, .45f), Random.Range(-1f, 1f), Random.Range(-.45f, .45f));
                        var s = Add(PrimitiveType.Cube, PGlow, chest + o, new Vector3(.05f, 2.4f, .05f), new Color(.6f, 1f, .95f, .55f), .35f, false); s.Vel = new Vector3(0, -Mathf.Sign(A.TiyunV) * 2f, 0);
                    }
                }
                v.PrevTiyun = A.TiyunT;
                // —— 蝉蜕衣: 触发瞬间原地留一件淡出的衣影 ——
                if (A.ChantuiT > 0 && v.PrevChantui <= 0)
                {
                    var c = Add(PrimitiveType.Quad, PGlass, chest, new Vector3(1.2f, 1.7f, 1f), new Color(.32f, .03f, .06f, .85f), 2.2f, true); c.Grow = -.55f; c.Grav = .5f;
                    var ash = Add(PrimitiveType.Quad, PPuff, chest, Vector3.one * 2.2f, new Color(.5f, .5f, .52f, .4f), 1.6f, true); ash.Grow = .6f;
                }
                v.PrevChantui = A.ChantuiT;
                // —— 判书: 被标记者头顶印记 + 施术者身后一道细线 ——
                bool mk = _marked.Contains(A) && !A.Dead;
                if (mk && v.Mark == null) BuildMark(v);
                if (v.Mark != null)
                {
                    if (v.Mark.activeSelf != mk) v.Mark.SetActive(mk);
                    if (mk)
                    {
                        v.Mark.transform.position = chest + Vector3.up * 1.7f; v.Mark.transform.rotation = Quaternion.Euler(0, now * 120f, 0);
                        float k = 1f + .12f * Mathf.Sin(now * 7f); v.Mark.transform.localScale = Vector3.one * k;
                        var by = _markBy[A]; var from = U.V(by.Chest); var to = chest; var dirv = to - from; float len = dirv.magnitude;
                        v.Line.gameObject.SetActive(len > 3f); if (len > 3f) { v.Line.SetPosition(0, from + dirv / len * 1.2f); v.Line.SetPosition(1, from + dirv / len * Mathf.Min(len - 1f, 6f)); }
                    }
                    else if (v.Line != null) v.Line.gameObject.SetActive(false);
                }
                // —— 匿众纱影子: 周身一层飘动的灰纱(外观/名字沿用本人, 不标注"影子") ——
                if (A.DecoyOf != null && !A.Dead)
                {
                    if (v.Veil == null) { v.VeilM = new Material(PPuff); v.Veil = Prim.Make(PrimitiveType.Quad, transform, v.VeilM, Vector3.zero, new Vector3(2.4f, 3.2f, 1f), "veil"); v.Veil.AddComponent<Billboard>(); }
                    v.Veil.transform.position = U.V(A.Pos) + Vector3.up * 1.0f + new Vector3(Mathf.Sin(now * 1.7f + A.DecoySide) * .1f, 0, 0);
                    SetC(v.VeilM, new Color(.62f, .62f, .66f, .16f + .05f * Mathf.Sin(now * 3f + A.DecoySide)));
                }
                else if (v.Veil != null) { Destroy(v.VeilM); Destroy(v.Veil); v.Veil = null; v.VeilM = null; }
            }
            // 小件
            for (int i = _pieces.Count - 1; i >= 0; i--)
            {
                var p = _pieces[i]; p.T += dt; if (p.Go == null || p.T >= p.Life) { if (p.Go != null) Destroy(p.Go); if (p.M != null) Destroy(p.M); _pieces.RemoveAt(i); continue; }
                float u = p.T / p.Life; var c = p.C; c.a *= 1f - u; SetC(p.M, c);
                p.Vel.y -= p.Grav * dt; p.Go.transform.position += p.Vel * dt; p.Go.transform.localScale = p.S0 * Mathf.Max(.05f, 1f + p.Grow * u);
            }
        }

        void BuildShell(AV v)
        {
            v.ShellM = new Material(PGlass); v.Shell = Prim.Make(PrimitiveType.Sphere, transform, v.ShellM, Vector3.zero, Vector3.one * 3.8f, "jg shell"); v.Shell.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            v.BladeRoot = Prim.Empty("jg blades", transform).transform; v.Blades = new Transform[12];
            var gm = Mats.Glow(new Color(.95f, .97f, 1f), 1.4f, false);
            for (int i = 0; i < v.Blades.Length; i++)
            {
                var b = Prim.Empty("blade", v.BladeRoot).transform; v.Blades[i] = b;
                Prim.Make(PrimitiveType.Cube, b, gm, Vector3.zero, new Vector3(.07f, .02f, .8f), "b");
                var tip = MeshLib.MakeCone(b, gm, new Vector3(0, 0, .5f), new Vector3(.07f, .2f, .02f)); tip.transform.localRotation = Quaternion.Euler(90, 0, 0);
            }
            v.Shell.AddComponent<JgLink>().Root = v.BladeRoot.gameObject;
        }
        /// <summary>剑罡球隐藏/销毁时, 剑影一起跟着。</summary>
        class JgLink : MonoBehaviour { public GameObject Root; void OnEnable() { if (Root != null) Root.SetActive(true); } void OnDisable() { if (Root != null) Root.SetActive(false); } void OnDestroy() { if (Root != null) Destroy(Root); } }

        void BuildMark(AV v)
        {
            v.Mark = Prim.Empty("pan mark", transform);
            var red = Mats.Glow(new Color(.75f, .05f, .1f), 1.6f, false); var dark = Mats.Solid(new Color(.1f, .02f, .03f));
            for (int i = 0; i < 2; i++) { var b = Prim.Make(PrimitiveType.Cube, v.Mark.transform, i == 0 ? red : dark, Vector3.zero, new Vector3(.62f, .09f, .09f), "knot"); b.transform.localRotation = Quaternion.Euler(0, 0, i == 0 ? 45 : -45); }
            var ring = Prim.Make(PrimitiveType.Quad, v.Mark.transform, new Material(PRing), Vector3.zero, Vector3.one * .95f, "ring"); ring.AddComponent<Billboard>(); SetC(ring.GetComponent<Renderer>().sharedMaterial, new Color(.9f, .1f, .15f, .9f));
            var lg = new GameObject("pan line"); lg.transform.SetParent(transform, false); v.Line = lg.AddComponent<LineRenderer>(); v.Line.positionCount = 2; v.Line.startWidth = .05f; v.Line.endWidth = .01f;
            if (_gLine == null) _gLine = new Material(Shader.Find("Sprites/Default")); v.Line.sharedMaterial = _gLine; v.Line.startColor = new Color(.9f, .1f, .15f, .8f); v.Line.endColor = new Color(.9f, .1f, .15f, .1f); v.Line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Kill(AV v)
        {
            if (v.Shell != null) Destroy(v.Shell); if (v.ShellM != null) Destroy(v.ShellM);
            if (v.Mark != null) Destroy(v.Mark); if (v.Line != null) Destroy(v.Line.gameObject);
            if (v.Veil != null) Destroy(v.Veil); if (v.VeilM != null) Destroy(v.VeilM);
        }
    }
}
