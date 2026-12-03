using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 风雨楼/羽灯表现: 飘摇残影与 Z 字轨迹、幽冥刺蓄力黑紫光 / 悬浮的刺 / 飞行的刺 / 爆裂、法宝被毁碎片、鸟妖幻化与消散的羽毛光点、听雨诀蓄势雨丝。
    /// 持续状态每帧直接读 GameApp.I.Sim 的 Actor 字段; 一次性效果由 GameEvents.Fengyu 转来。首次使用时自动创建(无需在 GameApp 里挂)。
    /// </summary>
    public class FengyuFx : MonoBehaviour
    {
        public static FengyuFx Instance;

        public static FengyuFx Ensure()
        {
            if (Instance != null) return Instance;
            var g = new GameObject("QY_FengyuFx");
            if (GameApp.I != null) g.transform.SetParent(GameApp.I.transform, false);
            Instance = g.AddComponent<FengyuFx>(); return Instance;
        }

        /// <summary>WeaponView 用: 幽冥刺不画成普通飞剑(由本类自己画)。</summary>
        public static bool HidesWeapon(Weapon w) => Sim.HidesWeaponView(w);

        static readonly Color Violet = new Color(.42f, .16f, .7f), DeepViolet = new Color(.16f, .03f, .28f), PhantomBlue = new Color(.45f, .78f, 1f);

        // ---------------- 短命小件(残影/碎片/羽毛/雨丝/光环) ----------------
        class Piece { public GameObject Go; public Material M; public float T, Life; public Vector3 Vel, Spin; public float Grav, Grow; public Color C; public Vector3 S0; public LineRenderer Lr; public PKey Key; public bool Bb; }
        readonly List<Piece> _pieces = new List<Piece>();
        // 小件对象池: 按(图元, 材质原型)回收 GameObject + 自己的材质实例(颜色每帧都会被 SetC 覆盖, 所以材质只取决于 shader/贴图)
        struct PKey : System.IEquatable<PKey> { public PrimitiveType T; public Material Proto; public bool Equals(PKey o) { return T == o.T && ReferenceEquals(Proto, o.Proto); } public override int GetHashCode() { return (int)T * 397 ^ System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Proto); } }
        readonly Dictionary<PKey, Stack<Piece>> _pool = new Dictionary<PKey, Stack<Piece>>();
        const int PoolCap = 160;
        static Material _pGlass, _pGlowSolid; static readonly Dictionary<Texture2D, Material> _pTex = new Dictionary<Texture2D, Material>();      // 材质原型(只用来 new Material(proto) 复制 shader/贴图)
        static Material PGlass { get { return _pGlass != null ? _pGlass : (_pGlass = Mats.Glass(Color.white)); } }
        static Material PGlowSolid { get { return _pGlowSolid != null ? _pGlowSolid : (_pGlowSolid = Mats.Glow(Color.white, 1f, false)); } }
        static Material PTex(Texture2D tex) { Material m; if (!_pTex.TryGetValue(tex, out m) || m == null) _pTex[tex] = m = Art.GlowTex(tex, Color.white); return m; }
        static readonly int IdBase = Shader.PropertyToID("_BaseColor"), IdColor = Shader.PropertyToID("_Color");

        static void SetC(Material m, Color c) { if (m == null) return; if (m.HasProperty(IdBase)) m.SetColor(IdBase, c); if (m.HasProperty(IdColor)) m.SetColor(IdColor, c); }

        Piece Add(PrimitiveType t, Vector3 pos, Vector3 scale, Material proto, Color c, float life)
        {
            var key = new PKey { T = t, Proto = proto }; Stack<Piece> st; Piece p;
            p = null; if (_pool.TryGetValue(key, out st)) while (st.Count > 0) { p = st.Pop(); if (p.Go != null) break; if (p.M != null) Destroy(p.M); p = null; }
            if (p != null)
            {
                p.Go.SetActive(true); var tr = p.Go.transform; tr.position = pos; tr.localRotation = Quaternion.identity; tr.localScale = scale;
                p.T = 0; p.Vel = p.Spin = Vector3.zero; p.Grav = p.Grow = 0;
            }
            else
            {
                var m = new Material(proto); var g = Prim.Make(t, transform, m, Vector3.zero, scale, "fy"); g.transform.position = pos;
                p = new Piece { Go = g, M = m, Key = key };
            }
            p.Life = life; p.C = c; p.S0 = scale; SetC(p.M, c); _pieces.Add(p); return p;
        }
        Piece Glow(Texture2D tex, Vector3 pos, float size, Color c, float life, float grow)
        {
            var p = Add(PrimitiveType.Quad, pos, Vector3.one * size, PTex(tex), c, life); p.Grow = grow; if (!p.Bb) { p.Bb = true; p.Go.AddComponent<Billboard>(); } return p;
        }
        void Release(Piece p)
        {
            if (p.Go != null && p.Lr == null && p.Key.Proto != null)
            {
                Stack<Piece> st; if (!_pool.TryGetValue(p.Key, out st)) _pool[p.Key] = st = new Stack<Piece>();
                if (st.Count < PoolCap) { p.Go.SetActive(false); st.Push(p); return; }
            }
            if (p.Go != null) Destroy(p.Go); if (p.M != null) Destroy(p.M);
        }
        void OnDestroy()
        {
            foreach (var p in _pieces) if (p.M != null) Destroy(p.M);
            foreach (var kv in _pool) foreach (var p in kv.Value) if (p.M != null) Destroy(p.M);
            foreach (var kv in _charge) DestroyMats(kv.Value.Mats);
            foreach (var kv in _fly) DestroyMats(kv.Value.Mats);
            if (Instance == this) Instance = null;
        }
        static void DestroyMats(List<Material> ms, float delay = 0) { foreach (var m in ms) if (m != null) Destroy(m, delay); }

        // ---------------- 蓄力/悬浮的刺(按施术者) ----------------
        class ChargeVis { public GameObject Root, Orb, Spike, Halo; public Material OrbM, SpikeM, HaloM; public float MoteT; public readonly List<Material> Mats = new List<Material>(); }
        readonly Dictionary<Actor, ChargeVis> _charge = new Dictionary<Actor, ChargeVis>();
        // ---------------- 飞行中的刺 ----------------
        class FlyVis { public GameObject Root; public TrailRenderer Trail; public readonly List<Material> Mats = new List<Material>(); }
        readonly Dictionary<Weapon, FlyVis> _fly = new Dictionary<Weapon, FlyVis>();
        readonly Dictionary<Actor, float> _ghostT = new Dictionary<Actor, float>(), _rainT = new Dictionary<Actor, float>();
        readonly List<Actor> _tmpA = new List<Actor>(); readonly List<Weapon> _tmpW = new List<Weapon>();
        readonly HashSet<Actor> _liveA = new HashSet<Actor>(); readonly HashSet<Weapon> _liveW = new HashSet<Weapon>();

        static GameObject BuildSpike(Transform parent, out Material spikeM, float len, List<Material> owned)
        {
            var root = new GameObject("youming"); root.transform.SetParent(parent, false);
            spikeM = Mats.Glow(new Color(.3f, .08f, .5f), 1.6f, false); var coreM = Mats.Glow(new Color(.75f, .45f, 1f), 1.8f, false); owned.Add(spikeM); owned.Add(coreM);
            var tip = MeshLib.MakeCone(root.transform, spikeM, new Vector3(0, 0, len * .1f), new Vector3(.13f, len * .55f, .13f)); tip.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var tail = MeshLib.MakeCone(root.transform, spikeM, new Vector3(0, 0, len * .1f), new Vector3(.11f, len * .5f, .11f)); tail.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var core = Prim.Make(PrimitiveType.Capsule, root.transform, coreM, new Vector3(0, 0, len * .1f), new Vector3(.05f, len * .35f, .05f), "core");
            core.transform.localRotation = Quaternion.Euler(90, 0, 0);
            return root;
        }

        ChargeVis GetCharge(Actor a)
        {
            ChargeVis v; if (_charge.TryGetValue(a, out v)) return v;
            v = new ChargeVis(); v.Root = new GameObject("youming_charge"); v.Root.transform.SetParent(transform, false);
            v.OrbM = Art.GlowTex(Art.SoftPuffTex, new Color(.35f, .08f, .6f, .9f));
            v.Orb = Prim.Make(PrimitiveType.Quad, v.Root.transform, v.OrbM, Vector3.zero, Vector3.one, "orb"); v.Orb.AddComponent<Billboard>();
            v.HaloM = Art.GlowTex(Art.RingTex, new Color(.55f, .2f, .9f, .6f));
            v.Halo = Prim.Make(PrimitiveType.Quad, v.Root.transform, v.HaloM, Vector3.zero, Vector3.one, "halo"); v.Halo.AddComponent<Billboard>();
            v.Spike = BuildSpike(v.Root.transform, out v.SpikeM, 1.5f, v.Mats); v.Mats.Add(v.OrbM); v.Mats.Add(v.HaloM);
            _charge[a] = v; return v;
        }

        // ================= 事件 =================
        public void OnPiaoyao(Actor a)
        {
            var go = new GameObject("piao_z"); go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>(); lr.useWorldSpace = true; lr.positionCount = 4; lr.numCornerVertices = 2;
            lr.startWidth = .16f; lr.endWidth = .05f; var m = Mats.Glass(new Color(.55f, .35f, .95f, .55f), true); lr.material = m;
            var up = Vector3.up * .95f;
            lr.SetPosition(0, U.V(a.PiaoP0) + up); lr.SetPosition(1, U.V(a.PiaoP1) + up); lr.SetPosition(2, U.V(a.PiaoP2) + up); lr.SetPosition(3, U.V(a.PiaoP3) + up);
            lr.startColor = lr.endColor = Color.white;
            _pieces.Add(new Piece { Go = go, M = m, Life = .55f, C = new Color(.55f, .35f, .95f, .55f), Lr = lr });
        }

        public void OnCharge(Actor a) { GetCharge(a); }

        public void OnReady(Actor a)
        {
            var sim = GameApp.I != null ? GameApp.I.Sim : null; if (sim == null) return;
            var p = U.V(sim.YoumingHoverPos(a));
            Glow(Art.RingTex, p, .6f, new Color(.7f, .3f, 1f, .9f), .45f, 5f);
        }

        public void OnFire(Actor a, Weapon w)
        {
            var p = U.V(w.Pos);
            Glow(Art.RingTex, p, .5f, new Color(.6f, .25f, 1f, .9f), .3f, 6f);
            Glow(Art.SoftPuffTex, p, 1.2f, new Color(.25f, .05f, .4f, .8f), .35f, 1.5f);
        }

        public void OnBurst(Vec3 at, int kind)
        {
            var p = U.V(at);
            if (kind == 2) { Glow(Art.SoftPuffTex, p, 1f, new Color(.3f, .1f, .5f, .6f), .5f, 1.2f); Motes(p, 8, 2.5f, new Color(.5f, .25f, .85f, .8f), .6f); return; }
            Glow(Art.RingTex, p, .8f, new Color(.75f, .3f, 1f, 1f), .45f, kind == 0 ? 9f : 7f);
            Glow(Art.SoftPuffTex, p, 2.2f, new Color(.18f, .02f, .3f, .9f), .6f, 2f);
            for (int i = 0; i < 9; i++)      // 黑紫棘刺向外迸裂
            {
                var d = Random.onUnitSphere; var sp = Add(PrimitiveType.Cube, p, new Vector3(.05f, .05f, .55f), PGlowSolid, new Color(.4f, .1f, .7f, 1f), .45f);
                sp.Go.transform.rotation = Quaternion.LookRotation(d); sp.Vel = d * Random.Range(7f, 13f);
            }
            Motes(p, 14, 5f, new Color(.6f, .3f, 1f, .9f), .7f);
        }

        public void OnShatter(Vec3 at, int kind)
        {
            var p = U.V(at);
            Color c = kind == 1 ? new Color(.65f, 1f, .85f, .9f) : kind == 2 ? new Color(.45f, .25f, .7f, .9f) : kind == 3 ? new Color(.4f, .75f, 1f, .9f) : new Color(.85f, .9f, 1f, 1f);
            Glow(Art.RingTex, p, .5f, new Color(c.r, c.g, c.b, .8f), .35f, 5f);
            for (int i = 0; i < 14; i++)
            {
                var s = Add(PrimitiveType.Cube, p + Random.insideUnitSphere * .3f, new Vector3(Random.Range(.05f, .16f), Random.Range(.02f, .05f), Random.Range(.08f, .3f)), PGlass, c, Random.Range(.7f, 1.1f));
                s.Vel = Random.onUnitSphere * Random.Range(3f, 7f) + Vector3.up * 2f; s.Grav = 12f; s.Spin = Random.insideUnitSphere * 720f;
            }
        }

        /// <summary>鸟妖幻化(spawn: 羽毛光点向内汇聚) / 消散(向外飘散, 打散时更急)。</summary>
        public void OnFeathers(Vec3 at, bool spawn, bool shattered = false)
        {
            var p = U.V(at); int n = shattered ? 18 : 12;
            Glow(Art.SoftPuffTex, p, spawn ? 2.4f : 1.6f, new Color(.35f, .7f, 1f, .7f), .6f, spawn ? -.8f : 1.5f);
            for (int i = 0; i < n; i++)
            {
                Vector3 off = Random.onUnitSphere * (spawn ? 1.6f : .3f);
                var f = Add(PrimitiveType.Cube, p + off, new Vector3(.09f, .015f, .32f), PGlowSolid, new Color(.5f, .85f, 1f, .9f), spawn ? .45f : Random.Range(.8f, 1.3f));
                f.Go.transform.rotation = Random.rotation; f.Spin = Random.insideUnitSphere * 160f;
                if (spawn) f.Vel = -off / .45f; else { f.Vel = Random.onUnitSphere * (shattered ? 5f : 1.6f) + Vector3.up * .6f; f.Grav = -.6f; }
            }
            Motes(p, 10, spawn ? 1.5f : 3f, new Color(.6f, .9f, 1f, .9f), .7f);
        }

        void Motes(Vector3 p, int n, float speed, Color c, float life)
        {
            for (int i = 0; i < n; i++) { var g = Glow(Art.SoftPuffTex, p, .18f, c, life * Random.Range(.6f, 1.1f), -.5f); g.Vel = Random.onUnitSphere * speed * Random.Range(.4f, 1f); }
        }

        // ================= 每帧 =================
        void LateUpdate()
        {
            float dt = Time.deltaTime; var sim = GameApp.I != null ? GameApp.I.Sim : null;
            if (sim != null) { UpdateActors(sim, dt); UpdateFlying(sim); }
            for (int i = _pieces.Count - 1; i >= 0; i--)
            {
                var p = _pieces[i]; p.T += dt;
                if (p.T >= p.Life || p.Go == null) { Release(p); _pieces.RemoveAt(i); continue; }
                float k = 1 - p.T / p.Life; var tr = p.Go.transform;
                p.Vel.y -= p.Grav * dt; tr.position += p.Vel * dt; p.Vel *= Mathf.Exp(-dt * 1.5f);
                if (p.Spin != Vector3.zero) tr.Rotate(p.Spin * dt, Space.Self);
                if (p.Grow != 0) tr.localScale = p.S0 * Mathf.Max(.05f, 1 + p.Grow * p.T);
                var c = p.C; c.a *= k; if (p.Lr != null) { p.Lr.startColor = new Color(1, 1, 1, k); p.Lr.endColor = new Color(1, 1, 1, k * .3f); }
                SetC(p.M, c);
            }
        }

        void UpdateActors(Sim sim, float dt)
        {
            var obs = GameApp.I != null && GameApp.I.Hud != null && GameApp.I.Hud.Local != null ? GameApp.I.Hud.Local() : sim.Player;
            for (int i = 0; i < sim.Actors.Count; i++)
            {
                var a = sim.Actors[i]; bool hidden = a.Gone || (a.Hid && a != obs);
                // 飘摇残影: 每 .035 秒留一个淡紫身影
                if (a.PiaoT > 0 && !hidden)
                {
                    float t; _ghostT.TryGetValue(a, out t); t -= dt;
                    if (t <= 0)
                    {
                        t = .035f;
                        var g = Add(PrimitiveType.Capsule, U.V(a.Pos) + Vector3.up * .9f, new Vector3(.55f, .85f, .55f), PGlass, new Color(.5f, .35f, .9f, .38f), .3f);
                        g.Go.transform.rotation = U.YawRot(a.Yaw); g.Grow = -.8f;
                    }
                    _ghostT[a] = t;
                }
                // 听雨诀: 蓄势中身上落淡淡雨丝(加成越高越密)
                float tb = a.Dead || hidden ? 0 : sim.TingyuBonus(a);
                if (tb > 0)
                {
                    float t; _rainT.TryGetValue(a, out t); t -= dt;
                    while (t <= 0)
                    {
                        t += Mathf.Lerp(.09f, .03f, Mathf.Clamp01(tb / 1.2f));
                        var off = Random.insideUnitCircle * .75f; var pos = U.V(a.Pos) + new Vector3(off.x, 2.4f + Random.value * .4f, off.y);
                        var r = Add(PrimitiveType.Cube, pos, new Vector3(.012f, .32f, .012f), PGlass, new Color(.7f, .85f, 1f, .3f + .25f * Mathf.Clamp01(tb)), .32f);
                        r.Vel = new Vector3(.4f, -7.5f, 0);
                    }
                    _rainT[a] = t;
                }
                // 幽冥刺: 蓄力黑紫光 / 悬浮的刺
                if (a.YoumingSt > 0 && !hidden && !a.Dead)
                {
                    var v = GetCharge(a); v.Root.SetActive(true);
                    var hp = U.V(sim.YoumingHoverPos(a)); v.Root.transform.position = hp;
                    float pulse = 1 + .12f * Mathf.Sin(Time.time * 18f);
                    if (a.YoumingSt == 1)
                    {
                        float pr = Mathf.Clamp01(a.YoumingT / Sim.YoumingChargeT);
                        v.Orb.SetActive(true); v.Orb.transform.localScale = Vector3.one * (.25f + .9f * pr) * pulse; SetC(v.OrbM, new Color(.35f, .08f, .6f, .5f + .45f * pr));
                        v.Halo.SetActive(true); v.Halo.transform.localScale = Vector3.one * (1.6f - pr) ; SetC(v.HaloM, new Color(.6f, .25f, 1f, .25f + .5f * pr));
                        v.Spike.SetActive(pr > .35f); v.Spike.transform.localScale = Vector3.one * Mathf.Max(.05f, (pr - .35f) / .65f);
                        v.MoteT -= dt; if (v.MoteT <= 0) { v.MoteT = .05f; var off = Random.onUnitSphere * 1.3f; var m = Glow(Art.SoftPuffTex, hp + off, .16f, new Color(.55f, .2f, .95f, .9f), .28f, -.6f); m.Vel = -off / .28f; }      // 黑紫光点向内汇聚
                    }
                    else
                    {
                        float left = Mathf.Clamp01(1 - a.YoumingT / Sim.YoumingHoverT);
                        v.Orb.SetActive(true); v.Orb.transform.localScale = Vector3.one * .9f * pulse; SetC(v.OrbM, new Color(.25f, .05f, .45f, .55f));
                        v.Halo.SetActive(left < .3f && Mathf.Repeat(Time.time * 6f, 1f) < .5f); v.Halo.transform.localScale = Vector3.one * .8f;      // 快消散时闪烁
                        v.Spike.SetActive(true); v.Spike.transform.localScale = Vector3.one;
                    }
                    // 刺尖朝向: 玩家 = 准星; AI = 目标
                    Vec3 aim = a.IsPlayer ? a.AimDir : a.Target != null ? (a.Target.Chest - sim.YoumingHoverPos(a)) : new Vec3(Mathf.Sin(a.Yaw), 0, Mathf.Cos(a.Yaw));
                    var d = U.V(aim); if (d.sqrMagnitude > 1e-4f) v.Spike.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up) * Quaternion.Euler(0, 0, Time.time * 90f);
                }
                else { ChargeVis v; if (_charge.TryGetValue(a, out v)) v.Root.SetActive(false); }
            }
            if (_charge.Count == 0) return;
            _liveA.Clear(); for (int i = 0; i < sim.Actors.Count; i++) _liveA.Add(sim.Actors[i]);
            _tmpA.Clear(); foreach (var kv in _charge) if (!_liveA.Contains(kv.Key)) _tmpA.Add(kv.Key);
            foreach (var a in _tmpA) { var v = _charge[a]; Destroy(v.Root); DestroyMats(v.Mats); _charge.Remove(a); _ghostT.Remove(a); _rainT.Remove(a); }
        }

        void UpdateFlying(Sim sim)
        {
            for (int i = 0; i < sim.Weapons.Count; i++)
            {
                var w = sim.Weapons[i]; if (!HidesWeapon(w) || w.State != WState.Fly) continue;
                FlyVis v;
                if (!_fly.TryGetValue(w, out v))
                {
                    v = new FlyVis(); v.Root = new GameObject("youming_fly"); v.Root.transform.SetParent(transform, false); v.Root.transform.position = U.V(w.Pos);
                    Material sm; var sp = BuildSpike(v.Root.transform, out sm, 1.7f, v.Mats); sp.transform.localPosition = Vector3.zero;
                    var hm = Art.GlowTex(Art.SoftPuffTex, new Color(.35f, .08f, .6f, .7f)); v.Mats.Add(hm);
                    var halo = Prim.Make(PrimitiveType.Quad, v.Root.transform, hm, Vector3.zero, Vector3.one * 1.1f, "halo"); halo.AddComponent<Billboard>();
                    bool qi = w.Owner != null && w.Owner.FyYoumingQi > 0;      // 高级听雨诀: 护体真气随刺射出 → 更粗更亮的青紫尾迹
                    v.Trail = v.Root.AddComponent<TrailRenderer>(); v.Trail.time = qi ? .55f : .35f; v.Trail.startWidth = qi ? .62f : .32f; v.Trail.endWidth = 0; v.Trail.minVertexDistance = .15f;
                    var tm = Mats.Glass(qi ? new Color(.55f, .4f, .95f, .85f) : new Color(.3f, .06f, .5f, .75f), true); v.Mats.Add(tm); v.Trail.sharedMaterial = tm;
                    if (qi) halo.transform.localScale = Vector3.one * 1.6f;
                    _fly[w] = v;
                }
                v.Root.transform.position = U.V(w.Pos);
                var d = U.V(w.Dir); if (d.sqrMagnitude > 1e-4f) v.Root.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up) * Quaternion.Euler(0, 0, Time.time * 720f);
            }
            if (_fly.Count == 0) return;
            _liveW.Clear(); for (int i = 0; i < sim.Weapons.Count; i++) _liveW.Add(sim.Weapons[i]);
            _tmpW.Clear(); foreach (var kv in _fly) if (kv.Key.State != WState.Fly || !_liveW.Contains(kv.Key)) _tmpW.Add(kv.Key);
            foreach (var w in _tmpW) { var v = _fly[w]; if (v.Trail != null) { v.Trail.transform.SetParent(transform, true); v.Trail.emitting = false; } Destroy(v.Root, .4f); DestroyMats(v.Mats, .5f); _fly.Remove(w); }
        }
    }
}
