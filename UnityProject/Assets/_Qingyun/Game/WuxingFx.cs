using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 基础五行诀的画面(只读 Sim, 不改模拟; 接口见 Docs/DESIGN_五行法术.md「给画面侧的接口清单」):
    /// 摄取流线、身前悬着的一团(大小随 WxAmt, 小点 = 还能用几次)、附着待发的光环、
    /// 附在法宝上/五行妙诀·掌诀的包裹与沿途碎光、命中碎光、土墙(随耐久裂损)、雨幕/灯火区域、
    /// 身上的状态(着火 / 湿 / 藤蔓定身·缠 / 照见 / 风裹身 / 水团 / 雨·锁定变短)。
    /// 金针/剑芒/藤蔓/火 的本体形状在 WeaponView(Views.cs)里按名字画, 拖尾颜色也在那里。
    /// 颜色统一: 金 白金、木 青绿、水 蓝、火 橙红、土 赭黄; 化后 风 淡青、雨 蓝灰、雾 灰白、剑芒 亮白、灯火 暖黄。
    /// </summary>
    public class WuxingFx : MonoBehaviour
    {
        public static WuxingFx Instance;
        public static WuxingFx Ensure()
        {
            if (Instance != null) return Instance;
            var g = new GameObject("QY_WuxingFx"); if (GameApp.I != null) g.transform.SetParent(GameApp.I.transform, false);
            Instance = g.AddComponent<WuxingFx>(); return Instance;
        }

        /// <summary>五行/化后的统一颜色(画面层用; Core 的 Wuxing.Color 是旧的占位色)。</summary>
        public static Color Col(Wx e, WxForm f = WxForm.Plain)
        {
            switch (f)
            {
                case WxForm.Jianmang: return new Color(.97f, .99f, 1f);
                case WxForm.Wind: return new Color(.62f, .96f, .9f);
                case WxForm.Rain: return new Color(.5f, .68f, .95f);
                case WxForm.Fog: return new Color(.8f, .82f, .88f);
                case WxForm.Lamp: return new Color(1f, .82f, .38f);
            }
            switch (e)
            {
                case Wx.Metal: return new Color(.96f, .93f, .8f);
                case Wx.Wood: return new Color(.22f, .86f, .55f);
                case Wx.Water: return new Color(.22f, .52f, 1f);
                case Wx.Fire: return new Color(1f, .38f, .12f);
                case Wx.Earth: return new Color(.84f, .62f, .24f);
            }
            return Color.white;
        }

        // ---------------------------------------------------------------- 材质(共用, 颜色走 MaterialPropertyBlock)
        static readonly int IdColor = Shader.PropertyToID("_Color"), IdBase = Shader.PropertyToID("_BaseColor");
        static MaterialPropertyBlock _mpb;
        static void Tint(Renderer r, Color c, float k = 1f)
        {
            if (r == null) return; if (_mpb == null) _mpb = new MaterialPropertyBlock();
            var h = new Color(c.r * k, c.g * k, c.b * k, c.a); _mpb.SetColor(IdColor, h); _mpb.SetColor(IdBase, h); r.SetPropertyBlock(_mpb);
        }
        static Material _mGlow, _mPuff, _mRing, _mGlass, _mEarth, _mCrack, _mLayer;
        static Material MGlow => _mGlow != null ? _mGlow : (_mGlow = Mats.Glow(Color.white, 1f, false));
        static Material MPuff => _mPuff != null ? _mPuff : (_mPuff = Art.GlowTex(Art.SoftPuffTex, Color.white));
        static Material MRing => _mRing != null ? _mRing : (_mRing = Art.GlowTex(Art.RingTex, Color.white));
        static Material MGlass => _mGlass != null ? _mGlass : (_mGlass = Mats.Glass(Color.white, true));
        static Material MEarth => _mEarth != null ? _mEarth : (_mEarth = Mats.Toon(new Color(.46f, .34f, .2f), 0f, null, .2f));
        static Material MCrack => _mCrack != null ? _mCrack : (_mCrack = Mats.Solid(new Color(.12f, .08f, .05f)));

        // ---------------------------------------------------------------- 短命小件(对象池)
        enum PK { Mote, Chip, Puff, Ring, Rock, Count }
        class Piece { public PK K; public GameObject Go; public Transform T; public Renderer R; public float Age, Life, Grow, Grav, Drag; public Vector3 Vel, S0; public Color C; public float Hdr = 1; public bool Flat; }
        readonly List<Piece> _live = new List<Piece>(256);
        readonly Stack<Piece>[] _pool = { new Stack<Piece>(), new Stack<Piece>(), new Stack<Piece>(), new Stack<Piece>(), new Stack<Piece>() };
        const int MaxPieces = 600;

        Piece Spawn(PK k, Vector3 pos, Vector3 scale, Color c, float life, float hdr = 1.4f)
        {
            if (_live.Count >= MaxPieces) return null;
            Piece p = _pool[(int)k].Count > 0 ? _pool[(int)k].Pop() : null;
            if (p == null)
            {
                p = new Piece { K = k };
                switch (k)
                {
                    case PK.Mote: p.Go = Prim.Make(PrimitiveType.Sphere, transform, MGlow, Vector3.zero, Vector3.one, "wxm"); break;
                    case PK.Chip: p.Go = Prim.Make(PrimitiveType.Cube, transform, MGlow, Vector3.zero, Vector3.one, "wxc"); break;
                    case PK.Puff: p.Go = Prim.Make(PrimitiveType.Quad, transform, MPuff, Vector3.zero, Vector3.one, "wxp"); p.Go.AddComponent<Billboard>(); break;
                    case PK.Ring: p.Go = Prim.Make(PrimitiveType.Quad, transform, MRing, Vector3.zero, Vector3.one, "wxr"); break;
                    default: p.Go = Prim.Make(PrimitiveType.Cube, transform, MEarth, Vector3.zero, Vector3.one, "wxk"); break;
                }
                p.T = p.Go.transform; p.R = p.Go.GetComponent<Renderer>();
            }
            p.Go.SetActive(true); p.T.position = pos; p.T.localScale = scale; p.T.rotation = k == PK.Ring ? Quaternion.Euler(90, 0, 0) : Random.rotation;
            p.S0 = scale; p.C = c; p.Life = life; p.Age = 0; p.Grow = 0; p.Grav = 0; p.Drag = 0; p.Vel = Vector3.zero; p.Hdr = hdr;
            if (k != PK.Rock) Tint(p.R, c, hdr); _live.Add(p); return p;
        }

        void TickPieces(float dt)
        {
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                var p = _live[i]; p.Age += dt;
                if (p.Age >= p.Life || p.Go == null) { if (p.Go != null) { p.Go.SetActive(false); _pool[(int)p.K].Push(p); } _live.RemoveAt(i); continue; }
                float u = p.Age / p.Life;
                p.Vel.y -= p.Grav * dt; if (p.Drag > 0) p.Vel *= Mathf.Exp(-p.Drag * dt);
                p.T.position += p.Vel * dt;
                if (p.K == PK.Rock) { p.T.localScale = p.S0 * (u < .8f ? 1f : (1 - u) * 5f); if (p.T.position.y < p.Grow) { var q = p.T.position; q.y = p.Grow; p.T.position = q; p.Vel = Vector3.zero; } continue; }
                p.T.localScale = p.S0 * Mathf.Max(.05f, 1f + p.Grow * u);
                var c = p.C; c.a *= 1f - u * u; Tint(p.R, c, p.Hdr);
            }
        }

        // ---------------------------------------------------------------- 每个角色一份
        class AV
        {
            public Transform Orb; public Renderer OrbCore, OrbHalo; public Transform[] Dots; public Renderer[] DotR;
            public LineRenderer Stream;
            public Transform Pend; public Renderer PendR;
            public Transform Vines; public Renderer[] VineR;
            public Transform Bubble; public Renderer BubbleR;
            public Transform Halo; public Renderer HaloR;
            public Transform Wind; public Renderer[] WindR;
            public float EBurn, EWet, EDraw, EPend, ERain;
            public Wx PrevEl; public WxForm PrevForm; public int PrevN, PrevCasts, PrevImbues; public float PrevDrawT; public Vector3 PrevOrb;
            public bool Init;
        }
        readonly Dictionary<Actor, AV> _av = new Dictionary<Actor, AV>();
        readonly List<Actor> _tmpA = new List<Actor>();

        // 附了五行的飞行法宝 / 五行诀放出的飞行物
        class TV { public WxTag Tag; public Transform Wrap; public Renderer WrapR; public Vector3 Last; public float Emit; public Color C; }
        readonly Dictionary<Weapon, TV> _tv = new Dictionary<Weapon, TV>();
        readonly List<Weapon> _tmpW = new List<Weapon>();

        // 雨幕 / 灯火
        class ZV { public Transform Ring; public Renderer RingR; public Transform Lamp; public Renderer LampR, LampHalo; public Transform[] Cloud; public Renderer[] CloudR; public float Emit; }
        readonly Dictionary<WxZone, ZV> _zv = new Dictionary<WxZone, ZV>();
        readonly List<WxZone> _tmpZ = new List<WxZone>();

        // 土墙
        class WV { public Transform Root, Body; public Transform[] Cracks; public float Age; public Vector3 C; public float W, H, D, Y0; public Quaternion Q; }
        readonly Dictionary<Structure, WV> _wv = new Dictionary<Structure, WV>();
        readonly List<Structure> _tmpS = new List<Structure>();
        Sim _sim;

        void OnDestroy() { if (Instance == this) Instance = null; }

        void LateUpdate()
        {
            var app = GameApp.I; var sim = app != null ? app.Sim : null; if (sim == null) return;
            if (sim != _sim) { ClearAll(); _sim = sim; }
            float dt = Time.deltaTime; var me = app.Local;
            Actors(sim, me, dt);
            Weapons(sim, me, dt);
            Zones(sim, dt);
            Walls(sim, dt);
            TickPieces(dt);
        }

        void ClearAll()
        {
            foreach (var kv in _av) KillAV(kv.Value); _av.Clear();
            foreach (var kv in _tv) if (kv.Value.Wrap != null) Destroy(kv.Value.Wrap.gameObject); _tv.Clear();
            foreach (var kv in _zv) KillZV(kv.Value); _zv.Clear();
            foreach (var kv in _wv) if (kv.Value.Root != null) Destroy(kv.Value.Root.gameObject); _wv.Clear();
        }

        // ================================================================ 角色: 一团 / 摄取 / 附着待发 / 状态
        static Vector3 Facing(Actor A) => U.YawRot(A.Yaw) * Vector3.forward;
        static Vector3 OrbPos(Actor A, float t) => U.V(A.Chest) + Facing(A) * .85f + Vector3.up * (.12f + .05f * Mathf.Sin(t * 2.3f));

        void Actors(Sim sim, Actor me, float dt)
        {
            _tmpA.Clear(); foreach (var kv in _av) if (kv.Key == null || kv.Key.Gone || !sim.Actors.Contains(kv.Key)) _tmpA.Add(kv.Key);
            foreach (var a in _tmpA) { KillAV(_av[a]); _av.Remove(a); }
            float t = Time.time; var G = sim.Gx;
            for (int i = 0; i < sim.Actors.Count; i++)
            {
                var A = sim.Actors[i]; if (A.Gone) continue;
                bool busy = A.WxEl != Wx.None || A.WxDrawT > 0 || A.WxPend != Wx.None || A.WxBurnT > 0 || A.WxWetT > 0 || A.WxLitT > 0 || A.WxWindT > 0 || A.WxHealT > 0 || A.WxRainT > 0 || A.RootT > 0 || A.Bind > 0;
                AV v; _av.TryGetValue(A, out v);
                if (v == null) { if (!busy) continue; v = new AV(); _av[A] = v; }
                bool vis = !A.Dead && !(A.Hid && A != me);
                var chest = U.V(A.Chest); var feet = U.V(A.Pos); var orb = OrbPos(A, t + A.Id);
                if (!v.Init) { v.Init = true; v.PrevEl = A.WxEl; v.PrevN = A.WxN; v.PrevCasts = A.WxCasts; v.PrevImbues = A.WxImbues; v.PrevOrb = orb; }

                // —— 一团: 身前悬着 ——
                bool hold = vis && A.WxEl != Wx.None;
                if (hold && v.Orb == null) BuildOrb(v);
                if (v.Orb != null)
                {
                    if (v.Orb.gameObject.activeSelf != hold) v.Orb.gameObject.SetActive(hold);
                    if (hold)
                    {
                        var c = Col(A.WxEl, A.WxForm); float amt = Mathf.Clamp01(A.WxAmt <= 0 ? .25f : A.WxAmt), r = .12f + .2f * amt;
                        float blink = A.WxHoldT < 3f ? .45f + .55f * Mathf.Abs(Mathf.Sin(t * 9f)) : 1f;
                        float flick = A.WxEl == Wx.Fire && A.WxForm == WxForm.Plain ? 1f + .18f * Mathf.Sin(t * 23f) * Mathf.Sin(t * 7f) : 1f;
                        v.Orb.position = orb; v.Orb.localScale = Vector3.one * r * flick; v.Orb.rotation = Quaternion.Euler(t * 40f, t * 90f, 0);
                        Tint(v.OrbCore, new Color(c.r, c.g, c.b, .85f * blink), .95f); Tint(v.OrbHalo, new Color(c.r, c.g, c.b, .4f * blink), .8f);
                        for (int k = 0; k < v.Dots.Length; k++)
                        {
                            bool on = k < A.WxN; if (v.Dots[k].gameObject.activeSelf != on) v.Dots[k].gameObject.SetActive(on); if (!on) continue;
                            float ang = t * 3f + k * Mathf.PI * 2f / Mathf.Max(1, A.WxN);
                            v.Dots[k].position = orb + new Vector3(Mathf.Cos(ang), Mathf.Sin(ang * .5f) * .3f, Mathf.Sin(ang)) * (r * 1.7f + .12f); v.Dots[k].localScale = Vector3.one * (.08f / Mathf.Max(.05f, r * flick));
                            Tint(v.DotR[k], new Color(c.r, c.g, c.b, blink), 2.2f);
                        }
                        // 化后的小表现: 风 = 绕团的淡青流线, 雨 = 往下滴, 灯火 = 往上飘的火星, 剑芒 = 偶尔一道白光
                        v.EDraw += dt;
                        if (v.EDraw > .09f)
                        {
                            v.EDraw = 0; var pc = new Color(c.r, c.g, c.b, .8f);
                            if (A.WxForm == WxForm.Rain || A.WxEl == Wx.Water && A.WxForm == WxForm.Plain) { var p = Spawn(PK.Mote, orb + Random.insideUnitSphere * r * .6f, Vector3.one * .05f, pc, .5f); if (p != null) p.Grav = 6f; }
                            else if (A.WxForm == WxForm.Lamp || A.WxEl == Wx.Fire) { var p = Spawn(PK.Mote, orb + Random.insideUnitSphere * r * .5f, Vector3.one * .05f, pc, .6f, 2.2f); if (p != null) p.Vel = new Vector3(0, 1.2f, 0) + Random.insideUnitSphere * .3f; }
                            else if (A.WxForm == WxForm.Wind) { var p = Spawn(PK.Chip, orb + Random.onUnitSphere * r * 1.4f, new Vector3(.02f, .02f, .45f), pc, .35f); if (p != null) { p.T.rotation = Quaternion.LookRotation(Vector3.Cross(p.T.position - orb, Vector3.up).normalized + Vector3.up * .1f); p.Vel = p.T.forward * 3f; } }
                            else if (A.WxEl == Wx.Earth) { var p = Spawn(PK.Rock, orb + Random.insideUnitSphere * r * .7f, Vector3.one * .07f, pc, .7f); if (p != null) { p.Grav = 5f; p.Grow = -999; } }
                            else if (A.WxEl == Wx.Wood) { var p = Spawn(PK.Chip, orb + Random.insideUnitSphere * r * .8f, new Vector3(.09f, .01f, .05f), pc, .7f); if (p != null) { p.Vel = Random.insideUnitSphere * .4f + Vector3.down * .3f; } }
                            else { var p = Spawn(PK.Chip, orb + Random.onUnitSphere * r * 1.1f, new Vector3(.015f, .015f, .2f), pc, .25f, 2.5f); }
                        }
                    }
                }

                // —— 摄取中: 来源 → 身前的流线 + 顺流而来的光点 ——
                bool draw = vis && A.WxDrawT > 0 && A.WxSrc != null;
                if (draw && v.Stream == null) BuildStream(v);
                if (v.Stream != null)
                {
                    if (v.Stream.gameObject.activeSelf != draw) v.Stream.gameObject.SetActive(draw);
                    if (draw)
                    {
                        var s = A.WxSrc; var c = Col(s.El); bool air = s.Kind == WxSrcKind.Air;
                        Vector3 from = air ? orb + (Quaternion.Euler(0, 60f * Mathf.Sin(t * 1.3f), 0) * Facing(A)) * 1.4f + Vector3.up * .3f : U.V(s.Point);
                        float prog = A.WxDrawMax > 0 ? 1f - A.WxDrawT / A.WxDrawMax : 0;
                        int n = v.Stream.positionCount; var d = orb - from; var side = Vector3.Cross(d, Vector3.up); if (side.sqrMagnitude < 1e-4f) side = Vector3.right; side.Normalize();
                        for (int k = 0; k < n; k++)
                        {
                            float u = k / (float)(n - 1), w = Mathf.Sin(u * Mathf.PI);
                            v.Stream.SetPosition(k, from + d * u + (side * Mathf.Sin(u * 9f - t * 12f) * .18f + Vector3.up * Mathf.Cos(u * 7f - t * 10f) * .12f) * w * (air ? .5f : 1f));
                        }
                        float al = air ? .35f : .75f; v.Stream.startColor = new Color(c.r, c.g, c.b, al * .4f); v.Stream.endColor = new Color(c.r * 1.6f, c.g * 1.6f, c.b * 1.6f, al);
                        v.Stream.widthMultiplier = (air ? .06f : .12f) * (.6f + .8f * prog);
                        v.EDraw += dt;
                        while (v.EDraw > (air ? .06f : .035f))
                        {
                            v.EDraw -= air ? .06f : .035f;
                            var p = Spawn(PK.Mote, from + Random.insideUnitSphere * (air ? .5f : .35f), Vector3.one * (air ? .05f : .08f), new Color(c.r, c.g, c.b, .9f), .4f, 2f);
                            if (p != null) p.Vel = (orb - p.T.position) / .4f;
                        }
                        // 来源处一圈光晕(部件/地面被「抽」的感觉)
                        if (!air && Random.value < dt * 8f) { var p = Spawn(PK.Ring, from + Vector3.up * .05f, Vector3.one * .4f, new Color(c.r, c.g, c.b, .6f), .45f); if (p != null) { p.Grow = 2.5f; p.T.rotation = Quaternion.LookRotation(Vector3.up) * Quaternion.Euler(0, 0, Random.value * 360f); } }
                    }
                }

                // —— 一团刚成形 / 散掉 / 放出 / 附上(按状态变化认) ——
                if (vis)
                {
                    if (A.WxEl != Wx.None && (v.PrevEl != A.WxEl || A.WxN > v.PrevN || (v.PrevDrawT > 0 && A.WxDrawT <= 0)))
                        Burst(orb, Col(A.WxEl, A.WxForm), 10, 1.6f, .35f);
                    if (A.WxCasts > v.PrevCasts) CastFx(A, v, Col(v.PrevEl, v.PrevForm), v.PrevOrb);
                    else if (A.WxImbues > v.PrevImbues) ImbueFx(A, Col(v.PrevEl, v.PrevForm), v.PrevOrb);
                    else if (A.WxEl == Wx.None && v.PrevEl != Wx.None)      // 散了(或被妙诀/掌诀吃掉, 那边另有画法)
                    { var c = Col(v.PrevEl, v.PrevForm); var p = Spawn(PK.Puff, v.PrevOrb, Vector3.one * .6f, new Color(c.r, c.g, c.b, .5f), .6f); if (p != null) p.Grow = 1.5f; }
                }
                v.PrevEl = A.WxEl; v.PrevForm = A.WxForm; v.PrevN = A.WxN; v.PrevCasts = A.WxCasts; v.PrevImbues = A.WxImbues; v.PrevDrawT = A.WxDrawT; v.PrevOrb = orb;

                // —— 附着待发: 胸前一圈该色的光环 + 绕身法宝上冒光点 ——
                bool pend = vis && A.WxPend != Wx.None;
                if (pend && v.Pend == null) { v.Pend = Prim.Make(PrimitiveType.Quad, transform, MRing, Vector3.zero, Vector3.one, "wxPend").transform; v.PendR = v.Pend.GetComponent<Renderer>(); }
                if (v.Pend != null)
                {
                    if (v.Pend.gameObject.activeSelf != pend) v.Pend.gameObject.SetActive(pend);
                    if (pend)
                    {
                        var c = Col(A.WxPend, A.WxPendForm); v.Pend.position = chest + Vector3.down * .1f; v.Pend.rotation = Quaternion.Euler(90, t * 120f, 0); v.Pend.localScale = Vector3.one * (1.5f + .1f * Mathf.Sin(t * 6f));
                        Tint(v.PendR, new Color(c.r, c.g, c.b, .7f), 1.6f);
                        v.EPend += dt;
                        if (v.EPend > .12f)
                        {
                            v.EPend = 0;
                            for (int k = 0; k < sim.Weapons.Count; k++)
                            {
                                var w = sim.Weapons[k]; if (w.Owner != A || w.State != WState.Orbit || w.Kind != WeaponKind.Sword) continue;
                                var p = Spawn(PK.Mote, U.V(w.Pos) + Random.insideUnitSphere * .25f, Vector3.one * .07f, new Color(c.r, c.g, c.b, .9f), .45f, 2f); if (p != null) p.Vel = Vector3.up * .5f;
                            }
                            var h = Spawn(PK.Mote, chest + Random.insideUnitSphere * .5f, Vector3.one * .06f, new Color(c.r, c.g, c.b, .9f), .5f, 2f); if (h != null) h.Vel = Vector3.up * .8f;
                        }
                    }
                }

                // —— 着火: 身上窜橙红火苗 ——
                if (vis && A.WxBurnT > 0)
                {
                    v.EBurn += dt;
                    while (v.EBurn > .035f)
                    {
                        v.EBurn -= .035f;
                        var o = new Vector3(Random.Range(-.3f, .3f), Random.Range(.2f, 1.6f), Random.Range(-.3f, .3f));
                        var p = Spawn(PK.Puff, feet + o, Vector3.one * Random.Range(.5f, .85f), new Color(1f, Random.Range(.25f, .45f), .06f, .9f), .5f, 1.5f); if (p != null) { p.Vel = new Vector3(0, 2.2f, 0); p.Grow = -.6f; }
                        if (Random.value < .3f) { var e = Spawn(PK.Mote, feet + o, Vector3.one * .04f, new Color(1f, .7f, .2f, 1f), .7f, 3f); if (e != null) e.Vel = new Vector3(Random.Range(-.4f, .4f), 2.8f, Random.Range(-.4f, .4f)); }
                    }
                }
                // —— 湿: 身上往下滴蓝色水珠 ——
                if (vis && A.WxWetT > 0)
                {
                    v.EWet += dt;
                    while (v.EWet > .05f)
                    {
                        v.EWet -= .05f;
                        var p = Spawn(PK.Mote, feet + new Vector3(Random.Range(-.32f, .32f), Random.Range(.6f, 1.7f), Random.Range(-.32f, .32f)), new Vector3(.07f, .13f, .07f), new Color(.25f, .55f, 1f, 1f), .55f, 1.2f);
                        if (p != null) { p.Grav = 9f; p.T.rotation = Quaternion.identity; }
                    }
                }
                // —— 雨·锁定变短: 头顶一小片雨丝 ——
                if (vis && A.WxRainT > 0)
                {
                    v.ERain += dt;
                    while (v.ERain > .05f)
                    {
                        v.ERain -= .05f;
                        var p = Spawn(PK.Chip, chest + new Vector3(Random.Range(-.6f, .6f), 1.6f, Random.Range(-.6f, .6f)), new Vector3(.02f, .35f, .02f), new Color(.6f, .75f, 1f, .7f), .3f);
                        if (p != null) { p.T.rotation = Quaternion.Euler(0, 0, 18f); p.Vel = new Vector3(-2.2f, -7f, 0); }
                    }
                }
                // —— 藤蔓定身 / 缠: 脚下(定身)或腰间(缠)几圈青绿藤环 ——
                bool shocked = G != null && G.Shocked.Contains(A);
                bool vine = vis && !shocked && (A.RootT > 0 || A.Bind > 0);
                if (vine && v.Vines == null) BuildVines(v);
                if (v.Vines != null)
                {
                    if (v.Vines.gameObject.activeSelf != vine) v.Vines.gameObject.SetActive(vine);
                    if (vine)
                    {
                        bool root = A.RootT > 0; v.Vines.position = feet + Vector3.up * (root ? 0f : .7f); v.Vines.rotation = Quaternion.Euler(0, t * 40f, 0);
                        for (int k = 0; k < v.VineR.Length; k++)
                        {
                            var tr = v.VineR[k].transform; tr.localPosition = new Vector3(0, .18f + k * (root ? .28f : .22f), 0); tr.localRotation = Quaternion.Euler(90 + 10f * Mathf.Sin(t * 2f + k), k * 50f, 0);
                            tr.localScale = Vector3.one * ((root ? 1.05f : .95f) - k * .1f + .04f * Mathf.Sin(t * 5f + k));
                            Tint(v.VineR[k], new Color(.2f, .8f, .35f, root ? .9f : .6f), 1.5f);
                        }
                    }
                }
                // —— 水团: 胸前一层淡蓝水壳 ——
                bool bub = vis && A.WxHealT > 0;
                if (bub && v.Bubble == null) { v.Bubble = Prim.Make(PrimitiveType.Sphere, transform, MGlass, Vector3.zero, Vector3.one, "wxHeal").transform; v.BubbleR = v.Bubble.GetComponent<Renderer>(); }
                if (v.Bubble != null)
                {
                    if (v.Bubble.gameObject.activeSelf != bub) v.Bubble.gameObject.SetActive(bub);
                    if (bub)
                    {
                        v.Bubble.position = chest; float k = 1.7f + .06f * Mathf.Sin(t * 4f); v.Bubble.localScale = new Vector3(k, k * 1.25f, k);
                        Tint(v.BubbleR, new Color(.3f, .6f, 1f, .16f + .05f * Mathf.Sin(t * 3f)));
                        if (Random.value < dt * 6f) { var p = Spawn(PK.Mote, chest + Random.insideUnitSphere * .7f, Vector3.one * .07f, new Color(.5f, .8f, 1f, .9f), .7f, 1.8f); if (p != null) p.Vel = Vector3.up * .6f; }
                    }
                }
                // —— 照见: 头顶一圈暖黄光 ——
                bool lit = vis && A.WxLitT > 0;
                if (lit && v.Halo == null) { v.Halo = Prim.Make(PrimitiveType.Quad, transform, MRing, Vector3.zero, Vector3.one, "wxLit").transform; v.HaloR = v.Halo.GetComponent<Renderer>(); }
                if (v.Halo != null)
                {
                    if (v.Halo.gameObject.activeSelf != lit) v.Halo.gameObject.SetActive(lit);
                    if (lit) { v.Halo.position = chest + Vector3.up * 1.05f; v.Halo.rotation = Quaternion.Euler(90, t * 60f, 0); v.Halo.localScale = Vector3.one * (.75f + .06f * Mathf.Sin(t * 5f)); Tint(v.HaloR, new Color(1f, .82f, .38f, .95f), 2.2f); }
                }
                // —— 风裹身: 身周几道淡青流线 ——
                bool wind = vis && A.WxWindT > 0;
                if (wind && v.Wind == null) BuildWind(v);
                if (v.Wind != null)
                {
                    if (v.Wind.gameObject.activeSelf != wind) v.Wind.gameObject.SetActive(wind);
                    if (wind) { v.Wind.position = feet; v.Wind.rotation = Quaternion.Euler(0, t * 420f, 0); for (int k = 0; k < v.WindR.Length; k++) Tint(v.WindR[k], new Color(.5f, .95f, .85f, .6f + .25f * Mathf.Sin(t * 8f + k)), 1.1f); }
                }
            }
        }

        void BuildOrb(AV v)
        {
            v.Orb = Prim.Empty("wxOrb", transform).transform;
            v.OrbCore = Prim.Make(PrimitiveType.Sphere, v.Orb, MGlow, Vector3.zero, Vector3.one, "core").GetComponent<Renderer>();
            var h = Prim.Make(PrimitiveType.Quad, v.Orb, MPuff, Vector3.zero, Vector3.one * 4f, "halo"); h.AddComponent<Billboard>(); v.OrbHalo = h.GetComponent<Renderer>();
            v.Dots = new Transform[4]; v.DotR = new Renderer[4];
            for (int k = 0; k < 4; k++) { var d = Prim.Make(PrimitiveType.Sphere, transform, MGlow, Vector3.zero, Vector3.one * .07f, "dot"); v.Dots[k] = d.transform; v.DotR[k] = d.GetComponent<Renderer>(); d.transform.SetParent(v.Orb, true); }
        }
        void BuildStream(AV v)
        {
            var g = new GameObject("wxStream"); g.transform.SetParent(transform, false);
            var lr = g.AddComponent<LineRenderer>(); lr.positionCount = 14; lr.useWorldSpace = true; lr.sharedMaterial = MGlow; lr.numCapVertices = 2;
            lr.widthCurve = new AnimationCurve(new Keyframe(0, .5f), new Keyframe(.5f, 1f), new Keyframe(1, .7f));
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false; v.Stream = lr;
        }
        void BuildVines(AV v)
        {
            v.Vines = Prim.Empty("wxVines", transform).transform; v.VineR = new Renderer[3];
            for (int k = 0; k < 3; k++) v.VineR[k] = Prim.Make(PrimitiveType.Quad, v.Vines, MRing, Vector3.zero, Vector3.one, "vine").GetComponent<Renderer>();
            for (int k = 0; k < 6; k++)
            {   // 几片叶子挂在藤环上
                var lf = Prim.Make(PrimitiveType.Cube, v.Vines, MGlow, new Vector3(Mathf.Cos(k * 1.05f) * .48f, .25f + (k % 3) * .26f, Mathf.Sin(k * 1.05f) * .48f), new Vector3(.16f, .015f, .08f), "leaf");
                lf.transform.localRotation = Quaternion.Euler(20, k * 60f, 30); Tint(lf.GetComponent<Renderer>(), new Color(.25f, .85f, .4f, .9f), 1.3f);
            }
        }
        void BuildWind(AV v)
        {
            v.Wind = Prim.Empty("wxWind", transform).transform; v.WindR = new Renderer[4];
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * .5f, h = .4f + k * .35f;
                var s = Prim.Make(PrimitiveType.Cube, v.Wind, MGlow, new Vector3(Mathf.Cos(a) * .75f, h, Mathf.Sin(a) * .75f), new Vector3(.025f, .025f, .9f), "wind");
                s.transform.localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), .12f, Mathf.Cos(a))); v.WindR[k] = s.GetComponent<Renderer>();
            }
        }
        void KillAV(AV v)
        {
            if (v.Orb != null) Destroy(v.Orb.gameObject); if (v.Stream != null) Destroy(v.Stream.gameObject); if (v.Pend != null) Destroy(v.Pend.gameObject);
            if (v.Vines != null) Destroy(v.Vines.gameObject); if (v.Bubble != null) Destroy(v.Bubble.gameObject); if (v.Halo != null) Destroy(v.Halo.gameObject); if (v.Wind != null) Destroy(v.Wind.gameObject);
        }

        void Burst(Vector3 at, Color c, int n, float speed, float life)
        {
            for (int k = 0; k < n; k++) { var p = Spawn(PK.Mote, at, Vector3.one * Random.Range(.05f, .1f), new Color(c.r, c.g, c.b, 1f), life * Random.Range(.7f, 1.2f), 2.2f); if (p != null) { p.Vel = Random.onUnitSphere * speed; p.Drag = 2f; } }
            var h = Spawn(PK.Puff, at, Vector3.one * .9f, new Color(c.r, c.g, c.b, .6f), life); if (h != null) h.Grow = 1.2f;
        }

        /// <summary>放: 身前一团化开(一圈光 + 往前冲的碎光)。具体效果另有画法: 金针/剑芒/藤蔓/火是飞行物, 土墙、雨幕、灯火、雾、水团、风各自画。</summary>
        void CastFx(Actor A, AV v, Color c, Vector3 at)
        {
            var f = Facing(A);
            var r = Spawn(PK.Ring, at, Vector3.one * .5f, new Color(c.r, c.g, c.b, .9f), .35f, 2f); if (r != null) { r.Grow = 3f; r.T.rotation = Quaternion.LookRotation(f); }
            for (int k = 0; k < 14; k++) { var p = Spawn(PK.Mote, at, Vector3.one * .08f, new Color(c.r, c.g, c.b, 1f), .35f, 2.4f); if (p != null) { p.Vel = (f * 6f + Random.insideUnitSphere * 2.5f); p.Drag = 3f; } }
        }
        /// <summary>附: 一团散成光点, 流进身侧的法宝(胸前光环由「附着待发」接着画)。</summary>
        void ImbueFx(Actor A, Color c, Vector3 at)
        {
            var chest = U.V(A.Chest);
            for (int k = 0; k < 16; k++) { var p = Spawn(PK.Mote, at + Random.insideUnitSphere * .3f, Vector3.one * .07f, new Color(c.r, c.g, c.b, 1f), .4f, 2.2f); if (p != null) p.Vel = (chest + Random.insideUnitSphere * .8f - at) / .4f; }
        }

        // ================================================================ 附了五行的法宝 / 五行诀的飞行物 / 五行妙诀·掌诀
        void Weapons(Sim sim, Actor me, float dt)
        {
            float t = Time.time;
            for (int i = 0; i < sim.Weapons.Count; i++)
            {
                var w = sim.Weapons[i]; if (w.State != WState.Fly) continue;
                var tag = sim.WxTagOf(w); if (tag == null || _tv.ContainsKey(w)) continue;
                if (w.Owner != null && w.Owner.Hid && w.Owner != me) continue;
                var c = Col(tag.El, tag.Form); var tv = new TV { Tag = tag, C = c, Last = U.V(w.Pos) };
                var g = Prim.Make(PrimitiveType.Quad, transform, MPuff, U.V(w.Pos), Vector3.one, "wxWrap"); g.AddComponent<Billboard>(); tv.Wrap = g.transform; tv.WrapR = g.GetComponent<Renderer>();
                _tv[w] = tv;
                if (!tag.Shot) { var r = Spawn(PK.Ring, U.V(w.Pos), Vector3.one * .4f, new Color(c.r, c.g, c.b, .9f), .3f, 2f); if (r != null) { r.Grow = 2.5f; r.T.rotation = Quaternion.LookRotation(U.V(w.Dir)); } }
            }
            _tmpW.Clear();
            foreach (var kv in _tv)
            {
                var w = kv.Key; var tv = kv.Value;
                bool alive = w.State == WState.Fly && sim.Weapons.Contains(w) && sim.WxTagOf(w) == tv.Tag;
                if (!alive) { _tmpW.Add(w); Impact(tv); continue; }
                var p = U.V(w.Pos); var dir = U.V(w.Dir); tv.Last = p;
                var tag = tv.Tag; var c = tv.C; bool skill = tag.Skill, palm = skill && !tag.Beam;
                float amt = skill ? Mathf.Clamp01(tag.Amt) : 1f;
                float size = palm ? 3.4f + 1.6f * amt : skill ? 1.4f + .8f * amt : tag.Shot ? (tag.El == Wx.Fire && tag.Form == WxForm.Plain ? 1.6f : .9f) : 1.2f;
                tv.Wrap.position = p; tv.Wrap.localScale = Vector3.one * size * (1f + .08f * Mathf.Sin(t * 20f));
                Tint(tv.WrapR, new Color(c.r, c.g, c.b, skill ? .75f : .55f), skill ? 1.8f : 1.4f);
                // 沿途碎光: 每行不同
                tv.Emit += dt; float rate = skill ? .02f : .04f;
                while (tv.Emit > rate)
                {
                    tv.Emit -= rate; var o = p + Random.insideUnitSphere * (palm ? 1.2f : skill ? .4f : .2f);
                    var e = tag.Form != WxForm.Plain ? FormTrail(tag.Form, o, dir, c) : ElTrail(tag.El, o, dir, c);
                }
            }
            foreach (var w in _tmpW) { var tv = _tv[w]; if (tv.Wrap != null) Destroy(tv.Wrap.gameObject); _tv.Remove(w); }
        }

        Piece ElTrail(Wx el, Vector3 o, Vector3 dir, Color c)
        {
            Piece p;
            switch (el)
            {
                case Wx.Metal: p = Spawn(PK.Chip, o, new Vector3(.02f, .02f, .25f), new Color(c.r, c.g, c.b, 1f), .25f, 2.6f); if (p != null) p.T.rotation = Quaternion.LookRotation(dir + Random.insideUnitSphere * .3f); return p;
                case Wx.Wood: p = Spawn(PK.Chip, o, new Vector3(.12f, .012f, .07f), new Color(c.r, c.g, c.b, .95f), .8f, 1.4f); if (p != null) { p.Vel = Random.insideUnitSphere * .6f; p.Grav = .8f; } return p;
                case Wx.Water: p = Spawn(PK.Mote, o, Vector3.one * .08f, new Color(c.r, c.g, c.b, .9f), .5f, 1.6f); if (p != null) p.Grav = 7f; return p;
                case Wx.Fire: p = Spawn(PK.Puff, o, Vector3.one * .45f, new Color(1f, Random.Range(.3f, .55f), .1f, .8f), .35f, 2.2f); if (p != null) { p.Vel = Vector3.up * 1.2f; p.Grow = -.5f; } return p;
                case Wx.Earth: p = Spawn(PK.Rock, o, Vector3.one * .1f, c, .8f); if (p != null) { p.Grav = 9f; p.Grow = -999; p.Vel = Random.insideUnitSphere; } return p;
            }
            return null;
        }
        Piece FormTrail(WxForm f, Vector3 o, Vector3 dir, Color c)
        {
            Piece p;
            switch (f)
            {
                case WxForm.Jianmang: p = Spawn(PK.Chip, o, new Vector3(.03f, .03f, .5f), new Color(1f, 1f, 1f, 1f), .2f, 3f); if (p != null) p.T.rotation = Quaternion.LookRotation(dir); return p;
                case WxForm.Wind: p = Spawn(PK.Chip, o, new Vector3(.02f, .02f, .6f), new Color(c.r, c.g, c.b, .7f), .3f, 1.6f); if (p != null) { var sd = Vector3.Cross(dir, Vector3.up).normalized; p.T.rotation = Quaternion.LookRotation(dir + sd * Random.Range(-.6f, .6f)); p.Vel = sd * Random.Range(-2f, 2f); } return p;
                case WxForm.Rain: p = Spawn(PK.Chip, o, new Vector3(.02f, .35f, .02f), new Color(c.r, c.g, c.b, .8f), .35f, 1.6f); if (p != null) { p.T.rotation = Quaternion.Euler(0, 0, 20f); p.Vel = new Vector3(-1.5f, -6f, 0); } return p;
                case WxForm.Fog: p = Spawn(PK.Puff, o, Vector3.one * .8f, new Color(c.r, c.g, c.b, .35f), .7f, 1f); if (p != null) p.Grow = 1f; return p;
                case WxForm.Lamp: p = Spawn(PK.Mote, o, Vector3.one * .06f, new Color(c.r, c.g, c.b, 1f), .6f, 2.6f); if (p != null) p.Vel = Vector3.up * 1f; return p;
            }
            return null;
        }

        /// <summary>飞行物停下(命中/被挡/到头): 按五行迸一下。</summary>
        void Impact(TV tv)
        {
            var at = tv.Last; var c = tv.C; var tag = tv.Tag;
            if (tag.Form != WxForm.Plain) { Burst(at, c, tag.Form == WxForm.Jianmang ? 16 : 10, 3f, .4f); return; }
            switch (tag.El)
            {
                case Wx.Metal: for (int k = 0; k < 14; k++) { var p = Spawn(PK.Chip, at, new Vector3(.02f, .02f, .3f), new Color(c.r, c.g, c.b, 1f), .3f, 2.8f); if (p != null) { p.Vel = Random.onUnitSphere * 7f; p.T.rotation = Quaternion.LookRotation(p.Vel); p.Drag = 4f; } } break;
                case Wx.Wood: for (int k = 0; k < 12; k++) { var p = Spawn(PK.Chip, at, new Vector3(.14f, .012f, .08f), new Color(c.r, c.g, c.b, 1f), 1f, 1.4f); if (p != null) { p.Vel = Random.onUnitSphere * 2.5f; p.Grav = 1.5f; p.Drag = 2f; } } break;
                case Wx.Water: for (int k = 0; k < 16; k++) { var p = Spawn(PK.Mote, at, Vector3.one * .1f, new Color(c.r, c.g, c.b, 1f), .6f, 1.8f); if (p != null) { p.Vel = Random.onUnitSphere * 3.5f + Vector3.up * 2f; p.Grav = 9f; } } break;
                case Wx.Fire:
                    for (int k = 0; k < 14; k++) { var p = Spawn(PK.Puff, at + Random.insideUnitSphere * .5f, Vector3.one * Random.Range(.6f, 1.1f), new Color(1f, Random.Range(.25f, .55f), .08f, .9f), .55f, 2.4f); if (p != null) { p.Vel = Random.onUnitSphere * 2f + Vector3.up * 1.5f; p.Grow = .4f; } }
                    { var r = Spawn(PK.Ring, at, Vector3.one * 1f, new Color(1f, .45f, .1f, .8f), .45f, 2f); if (r != null) r.Grow = 5f; }      // 3 米内溅开点燃
                    break;
                case Wx.Earth: for (int k = 0; k < 12; k++) { var p = Spawn(PK.Rock, at, Vector3.one * Random.Range(.08f, .18f), c, 1f); if (p != null) { p.Vel = Random.onUnitSphere * 4f + Vector3.up * 2f; p.Grav = 12f; p.Grow = -999; } } break;
            }
            var h = Spawn(PK.Puff, at, Vector3.one * 1.2f, new Color(c.r, c.g, c.b, .6f), .35f, 1.8f); if (h != null) h.Grow = 1.5f;
        }

        // ================================================================ 雨幕 / 灯火
        void Zones(Sim sim, float dt)
        {
            float t = Time.time;
            for (int i = 0; i < sim.WxZones.Count; i++) { var z = sim.WxZones[i]; if (!_zv.ContainsKey(z)) _zv[z] = BuildZone(z); }
            _tmpZ.Clear();
            foreach (var kv in _zv)
            {
                var z = kv.Key; var v = kv.Value;
                if (!sim.WxZones.Contains(z) || z.Life <= 0) { _tmpZ.Add(z); continue; }
                float fade = Mathf.Clamp01(z.Life / .8f) * Mathf.Clamp01((z.Max - z.Life) / .4f); var c0 = U.V(z.C);
                float gy = sim.Env != null ? sim.Env.TerrainH(z.C.X, z.C.Z) : z.C.Y; var ground = new Vector3(c0.x, Mathf.Max(gy, c0.y - 6f) + .08f, c0.z);
                v.Ring.position = ground; v.Ring.localScale = Vector3.one * z.R * 2f; v.Ring.rotation = Quaternion.Euler(90, t * 8f, 0);
                if (z.Kind == WxForm.Rain)
                {
                    Tint(v.RingR, new Color(.5f, .68f, .95f, .45f * fade), 1.2f);
                    float top = ground.y + 7f;
                    for (int k = 0; k < v.Cloud.Length; k++) { float a = k * 2.1f + t * .1f; v.Cloud[k].position = new Vector3(c0.x + Mathf.Cos(a) * z.R * .5f, top + .4f * Mathf.Sin(t + k), c0.z + Mathf.Sin(a) * z.R * .5f); v.Cloud[k].localScale = Vector3.one * z.R * 1.1f; Tint(v.CloudR[k], new Color(.42f, .48f, .6f, .38f * fade), 1f); }
                    v.Emit += dt;
                    while (v.Emit > .012f)
                    {
                        v.Emit -= .012f; var d = Random.insideUnitCircle * z.R;
                        var p = Spawn(PK.Chip, new Vector3(c0.x + d.x + 1.5f, top, c0.z + d.y), new Vector3(.018f, .6f, .018f), new Color(.45f, .62f, 1f, .6f * fade), .55f, .85f);
                        if (p != null) { p.T.rotation = Quaternion.Euler(0, 0, 14f); p.Vel = new Vector3(-3f, -12f, 0); }
                    }
                }
                else if (z.Kind == WxForm.Lamp)
                {
                    Tint(v.RingR, new Color(1f, .8f, .4f, .35f * fade), 1.3f);
                    v.Lamp.position = c0 + Vector3.up * (2.2f + .15f * Mathf.Sin(t * 1.5f)); v.Lamp.rotation = Quaternion.Euler(0, t * 30f, 0);
                    float fl = 1f + .1f * Mathf.Sin(t * 13f) * Mathf.Sin(t * 5f);
                    Tint(v.LampR, new Color(1f, .82f, .38f, fade), 2.6f * fl); Tint(v.LampHalo, new Color(1f, .78f, .35f, .5f * fade), 1.4f * fl);
                    v.Emit += dt; if (v.Emit > .1f) { v.Emit = 0; var p = Spawn(PK.Mote, v.Lamp.position + Random.insideUnitSphere * .3f, Vector3.one * .05f, new Color(1f, .8f, .4f, fade), 1f, 2.5f); if (p != null) p.Vel = Vector3.up * .7f + Random.insideUnitSphere * .2f; }
                }
            }
            foreach (var z in _tmpZ) { KillZV(_zv[z]); _zv.Remove(z); }
        }

        ZV BuildZone(WxZone z)
        {
            var v = new ZV();
            v.Ring = Prim.Make(PrimitiveType.Quad, transform, MRing, Vector3.zero, Vector3.one, "wxZone").transform; v.RingR = v.Ring.GetComponent<Renderer>();
            if (z.Kind == WxForm.Rain)
            {
                v.Cloud = new Transform[3]; v.CloudR = new Renderer[3];
                for (int k = 0; k < 3; k++) { var g = Prim.Make(PrimitiveType.Quad, transform, MPuff, Vector3.zero, Vector3.one, "rainCloud"); g.AddComponent<Billboard>(); v.Cloud[k] = g.transform; v.CloudR[k] = g.GetComponent<Renderer>(); }
            }
            else
            {
                v.Lamp = Prim.Empty("wxLamp", transform).transform; v.Cloud = new Transform[0];
                v.LampR = Prim.Make(PrimitiveType.Sphere, v.Lamp, MGlow, Vector3.zero, new Vector3(.32f, .45f, .32f), "flame").GetComponent<Renderer>();
                var h = Prim.Make(PrimitiveType.Quad, v.Lamp, MPuff, Vector3.zero, Vector3.one * 3.2f, "halo"); h.AddComponent<Billboard>(); v.LampHalo = h.GetComponent<Renderer>();
                var cup = Prim.Make(PrimitiveType.Cylinder, v.Lamp, MEarth, new Vector3(0, -.3f, 0), new Vector3(.36f, .07f, .36f), "cup");
            }
            return v;
        }
        void KillZV(ZV v)
        {
            if (v.Ring != null) Destroy(v.Ring.gameObject); if (v.Lamp != null) Destroy(v.Lamp.gameObject);
            if (v.Cloud != null) foreach (var c in v.Cloud) if (c != null) Destroy(c.gameObject);
        }

        // ================================================================ 土墙(随耐久裂损)
        void Walls(Sim sim, float dt)
        {
            var env = sim.Env; if (env == null) return;
            for (int i = 0; i < env.Structures.Count; i++)
            {
                var s = env.Structures[i]; if (s.Name != Wuxing.WallName || s.State == StructState.Destroyed || _wv.ContainsKey(s) || s.Boxes.Count == 0) continue;
                _wv[s] = BuildWall(s);
            }
            _tmpS.Clear();
            foreach (var kv in _wv)
            {
                var s = kv.Key; var v = kv.Value;
                if (s.State == StructState.Destroyed || !env.Structures.Contains(s)) { _tmpS.Add(s); continue; }
                v.Age += dt; float rise = Mathf.Clamp01(v.Age / .25f); rise = 1f - (1f - rise) * (1f - rise);
                v.Body.localScale = new Vector3(v.W, v.H * rise, v.D); v.Body.localPosition = new Vector3(0, v.H * rise * .5f, 0);
                float dmg = s.MaxHp > 0 ? 1f - Mathf.Clamp01(s.Hp / s.MaxHp) : 0; int show = Mathf.Clamp(Mathf.CeilToInt(dmg * v.Cracks.Length * 1.15f), 0, v.Cracks.Length);
                for (int k = 0; k < v.Cracks.Length; k++) { bool on = k < show && rise >= 1; if (v.Cracks[k].gameObject.activeSelf != on) v.Cracks[k].gameObject.SetActive(on); }
                if (v.Age < .3f && Random.value < .6f) { var p = Spawn(PK.Rock, v.C + v.Q * new Vector3(Random.Range(-v.W, v.W) * .5f, 0, 0) + Vector3.up * .1f, Vector3.one * .15f, new Color(.6f, .44f, .24f), .6f); if (p != null) { p.Vel = Random.insideUnitSphere * 2f + Vector3.up * 3f; p.Grav = 10f; p.Grow = v.Y0; } }
            }
            foreach (var s in _tmpS)
            {
                var v = _wv[s];
                for (int k = 0; k < 22; k++)
                {   // 塌: 崩成土块落下
                    var o = v.Q * new Vector3(Random.Range(-.5f, .5f) * v.W, Random.Range(.1f, 1f) * v.H, Random.Range(-.5f, .5f) * v.D);
                    var p = Spawn(PK.Rock, v.C + o, Vector3.one * Random.Range(.2f, .45f), new Color(.6f, .44f, .24f), 1.4f); if (p != null) { p.Vel = Random.insideUnitSphere * 2.5f; p.Grav = 12f; p.Grow = v.Y0 + .1f; }
                }
                var h = Spawn(PK.Puff, v.C + Vector3.up * 1.2f, Vector3.one * 3.5f, new Color(.7f, .55f, .35f, .5f), .9f, 1f); if (h != null) h.Grow = .8f;
                if (v.Root != null) Destroy(v.Root.gameObject); _wv.Remove(s);
            }
        }

        WV BuildWall(Structure s)
        {
            var b = s.Boxes[0]; var v = new WV { W = b.HW * 2f, D = b.HD * 2f, H = b.Y1 - b.Y0, Y0 = b.Y0 };
            v.C = U.V(new Vec3(b.X, b.Y0, b.Z)); v.Q = U.YawRot(b.Yaw);
            v.Root = Prim.Empty("wxWall", transform).transform; v.Root.position = v.C; v.Root.rotation = v.Q;
            v.Body = Prim.Make(PrimitiveType.Cube, v.Root, MEarth, Vector3.zero, Vector3.one, "body").transform;
            v.Body.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            // 墙头几块不齐的土石(跟着墙身一起升)
            var rnd = new System.Random(s.Id);
            for (int k = 0; k < 7; k++)
            {
                float x = (k / 6f - .5f) * .9f;
                var st = Prim.Make(PrimitiveType.Cube, v.Body, MEarth, new Vector3(x, .5f + .01f, ((float)rnd.NextDouble() - .5f) * .2f), new Vector3(.08f + (float)rnd.NextDouble() * .06f, .03f + (float)rnd.NextDouble() * .03f, .7f), "cap");
                st.transform.localRotation = Quaternion.Euler(((float)rnd.NextDouble() - .5f) * 20f, ((float)rnd.NextDouble() - .5f) * 30f, ((float)rnd.NextDouble() - .5f) * 25f);
            }
            for (int k = 1; k < 5; k++)
            {   // 夯土分层的缝(随墙身一起升)
                if (_mLayer == null) _mLayer = Mats.Toon(new Color(.41f, .3f, .18f), 0f, null, .2f);
                var ly = Prim.Make(PrimitiveType.Cube, v.Body, _mLayer, new Vector3(0, k / 5f - .5f, 0), new Vector3(1.004f, .012f, 1.02f), "layer");
                ly.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // 裂纹: 两面各一组折线, 耐久越低露出越多(先出短的, 后出贯穿的)
            var cr = new List<Transform>();
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < 4; k++)
                {
                    var g = Prim.Empty("crack", v.Root).transform; cr.Add(g);
                    float x0 = ((float)rnd.NextDouble() - .5f) * v.W * .8f, y0 = v.H * (.25f + (float)rnd.NextDouble() * .6f), z = side * (v.D * .5f + .015f);
                    var p0 = new Vector3(x0, y0, z); float len = .5f + k * .35f;
                    for (int q = 0; q < 3; q++)
                    {
                        float ang = ((float)rnd.NextDouble() * 360f) * Mathf.Deg2Rad; var p1 = p0 + new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0) * len / 3f * (1.3f - q * .2f);
                        var seg = Prim.Make(PrimitiveType.Cube, g, MCrack, (p0 + p1) * .5f, new Vector3((p1 - p0).magnitude, .05f - q * .01f, .02f), "seg");
                        seg.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg); p0 = p1;
                    }
                    g.gameObject.SetActive(false);
                }
            // 交错排序: 两面轮流出现
            var ord = new Transform[cr.Count]; for (int k = 0; k < 4; k++) { ord[k * 2] = cr[k]; ord[k * 2 + 1] = cr[4 + k]; }
            v.Cracks = ord; return v;
        }
    }
}
