using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 心灯庙特效层: 佛光(心灯录修士脑后光轮)、镇心印结印与飞行的金色"卍"印、命中后的金光锁链、狮子吼冲击波环、
    /// 金刚定金身、灯焰反照与传灯手灼心的闪光、传灯手的灯焰掌(破雾掌外裹一团灯焰)。
    /// 持续性表现每帧读 Sim 状态; 瞬时特效由 GameEvents.Xindeng 触发。懒创建, 挂在 GameApp 下。
    /// </summary>
    public class XindengFx : MonoBehaviour
    {
        static XindengFx _i;
        public static XindengFx Get()
        {
            if (_i != null) return _i;
            var g = new GameObject("QY_XindengFx");
            if (GameApp.I != null) g.transform.SetParent(GameApp.I.transform, false);
            _i = g.AddComponent<XindengFx>(); return _i;
        }

        static readonly Color Gold = new Color(1f, .8f, .3f), Flame = new Color(1f, .55f, .15f);

        class ActorFx
        {
            public GameObject Halo, Body, Seal, Chain; public TextMesh SealTm; public LineRenderer Lotus, ChainRing; public Transform[] Links;
            public Material HaloM, BodyM; public bool Used;
        }
        class ShotFx { public GameObject Go; public TextMesh Tm; public GameObject Glow; public bool Used; }
        class Transient { public GameObject Go; public Material M; public LineRenderer Lr; public float T, Life, Size, Size1; public Color C; public Vector3 Pos; }

        readonly Dictionary<Actor, ActorFx> _actors = new Dictionary<Actor, ActorFx>();
        readonly Dictionary<SealShot, ShotFx> _shots = new Dictionary<SealShot, ShotFx>();
        readonly Dictionary<Weapon, GameObject> _palms = new Dictionary<Weapon, GameObject>();
        readonly List<Transient> _tr = new List<Transient>();
        readonly List<Actor> _rmA = new List<Actor>(); readonly List<SealShot> _rmS = new List<SealShot>(); readonly List<Weapon> _rmW = new List<Weapon>();
        readonly HashSet<Weapon> _liveW = new HashSet<Weapon>();
        Sim _sim;

        Camera Cam { get { return Fx.Instance != null && Fx.Instance.Cam != null ? Fx.Instance.Cam : Camera.main; } }

        static void SetCol(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }
        static Color Hdr(Color c, float k, float a) { return new Color(c.r * k, c.g * k, c.b * k, a); }

        GameObject Quad(Transform parent, Material m, float size, string name)
        {
            return Prim.Make(PrimitiveType.Quad, parent, m, Vector3.zero, Vector3.one * size, name);
        }

        LineRenderer Ring(Transform parent, Color c, float width, int n = 48)
        {
            var g = new GameObject("ring"); g.transform.SetParent(parent, false);
            var lr = g.AddComponent<LineRenderer>(); lr.useWorldSpace = false; lr.loop = true; lr.positionCount = n; lr.widthMultiplier = width;
            lr.sharedMaterial = Mats.Glass(Color.white, true); lr.startColor = lr.endColor = c; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; lr.SetPosition(i, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))); }
            return lr;
        }

        TextMesh Manji(Transform parent, float size)
        {
            var g = new GameObject("manji"); g.transform.SetParent(parent, false);
            var tm = g.AddComponent<TextMesh>(); tm.font = Fonts.Cjk; tm.text = "卍"; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.fontSize = 96; tm.characterSize = .03f * size; tm.color = Gold;
            var r = g.GetComponent<MeshRenderer>(); if (tm.font != null) r.sharedMaterial = tm.font.material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return tm;
        }

        ActorFx MakeActor(Actor a)
        {
            var f = new ActorFx();
            var root = new GameObject("xd_" + a.Name); root.transform.SetParent(transform, false);
            f.HaloM = Mats.Glow(Gold, 1.2f); f.Halo = Quad(root.transform, f.HaloM, 1.1f, "halo");
            f.BodyM = Mats.Glow(new Color(1f, .75f, .25f, .5f), 1f);
            f.Body = Prim.Make(PrimitiveType.Sphere, root.transform, f.BodyM, Vector3.zero, new Vector3(1.5f, 2.3f, 1.5f), "vajra");
            f.Lotus = Ring(f.Body.transform.parent, new Color(1f, .8f, .3f, .9f), .06f); f.Lotus.name = "lotus";
            f.Seal = new GameObject("sealcast"); f.Seal.transform.SetParent(root.transform, false); f.SealTm = Manji(f.Seal.transform, 1f);
            f.Chain = new GameObject("chain"); f.Chain.transform.SetParent(root.transform, false);
            f.ChainRing = Ring(f.Chain.transform, new Color(1f, .82f, .3f, .9f), .05f);
            var lm = Mats.Glow(Gold, 1.6f, false); f.Links = new Transform[8];
            for (int i = 0; i < f.Links.Length; i++) f.Links[i] = Prim.Make(PrimitiveType.Cube, f.Chain.transform, lm, Vector3.zero, new Vector3(.12f, .06f, .2f), "link").transform;
            f.Halo.SetActive(false); f.Body.SetActive(false); f.Lotus.gameObject.SetActive(false); f.Seal.SetActive(false); f.Chain.SetActive(false);
            return f;
        }

        void LateUpdate()
        {
            var app = GameApp.I; var sim = app != null ? app.Sim : null;
            if (sim != _sim) { ClearAll(); _sim = sim; }
            float dt = Time.deltaTime, t = Time.time; var cam = Cam;
            Quaternion face = cam != null ? cam.transform.rotation : Quaternion.identity;
            UpdateTransients(dt, face);
            if (sim == null) return;
            bool fight = sim.Mode == GameMode.Fight || sim.Mode == GameMode.Dead;
            var local = app.Local;

            // —— 角色: 佛光 / 金身 / 结印 / 锁链 ——
            foreach (var kv in _actors) kv.Value.Used = false;
            for (int i = 0; i < sim.Actors.Count; i++)
            {
                var a = sim.Actors[i];
                bool vis = !a.Dead && !a.Gone && !(a.Hid && a != local);
                bool halo = vis && sim.LampLv(a) > 0, body = vis && fight && a.VajraT > 0, seal = vis && fight && a.SealCastT > 0, chain = vis && fight && a.MoveLockT > 0;
                ActorFx f; _actors.TryGetValue(a, out f);
                if (f == null) { if (!(halo || body || seal || chain)) continue; f = MakeActor(a); _actors[a] = f; }
                f.Used = true;
                Vector3 chest = U.V(a.Chest), feet = U.V(a.Pos);
                // 佛光: 脑后一轮柔光, 微微呼吸
                f.Halo.SetActive(halo);
                if (halo)
                {
                    Vector3 back = U.YawRot(a.Yaw) * Vector3.back;
                    f.Halo.transform.position = chest + new Vector3(0, .62f, 0) + back * .22f; f.Halo.transform.rotation = face;
                    float br = .28f + .08f * Mathf.Sin(t * 2.1f + a.Id) + (a.InMist != null ? .15f : 0);
                    SetCol(f.HaloM, Hdr(Gold, 1.3f, br)); f.Halo.transform.localScale = Vector3.one * (1.05f + .06f * Mathf.Sin(t * 1.3f));
                }
                // 金刚定: 金身罩 + 脚下莲环
                f.Body.SetActive(body); f.Lotus.gameObject.SetActive(body);
                if (body)
                {
                    float k = Mathf.Clamp01(a.VajraT / .3f), pulse = 1 + .05f * Mathf.Sin(t * 9);
                    f.Body.transform.position = chest - new Vector3(0, .2f, 0); f.Body.transform.localScale = new Vector3(1.5f, 2.3f, 1.5f) * pulse;
                    SetCol(f.BodyM, Hdr(new Color(1f, .72f, .22f), 1.1f, .28f * k + .06f * Mathf.Sin(t * 14)));
                    f.Lotus.transform.position = feet + new Vector3(0, .06f, 0); f.Lotus.transform.localScale = Vector3.one * (1.2f + .15f * Mathf.Sin(t * 4));
                    f.Lotus.transform.rotation = Quaternion.Euler(0, t * 40, 0);
                }
                // 镇心印结印: 头顶金卍由小到大旋转
                f.Seal.SetActive(seal);
                if (seal)
                {
                    float p = 1 - Mathf.Clamp01(a.SealCastT / Mathf.Max(.01f, sim.T.XINDENG.SEAL_CAST));
                    f.Seal.transform.position = chest + new Vector3(0, 1.1f + .2f * p, 0);
                    f.Seal.transform.rotation = face * Quaternion.Euler(0, 0, t * 220); f.Seal.transform.localScale = Vector3.one * (.4f + .9f * p);
                    f.SealTm.color = new Color(1f, .85f, .35f, .5f + .5f * p);
                }
                // 身法被镇: 胸前一圈金光锁链, 慢转; 剩余时间越少越淡
                f.Chain.SetActive(chain);
                if (chain)
                {
                    float left = Mathf.Clamp01(a.MoveLockT / Mathf.Max(.01f, sim.T.XINDENG.SEAL_LOCK));
                    f.Chain.transform.position = chest - new Vector3(0, .25f, 0); f.Chain.transform.rotation = Quaternion.Euler(8 * Mathf.Sin(t * 2), t * 70, 6 * Mathf.Cos(t * 1.7f));
                    f.Chain.transform.localScale = Vector3.one * .75f;
                    f.ChainRing.startColor = f.ChainRing.endColor = new Color(1f, .82f, .3f, .35f + .55f * left);
                    for (int j = 0; j < f.Links.Length; j++)
                    {
                        float ang = j * Mathf.PI * 2 / f.Links.Length; var lp = new Vector3(Mathf.Cos(ang), .05f * Mathf.Sin(t * 6 + j), Mathf.Sin(ang));
                        f.Links[j].localPosition = lp; f.Links[j].localRotation = Quaternion.Euler(j % 2 == 0 ? 0 : 90, -ang * Mathf.Rad2Deg, 0);
                    }
                }
            }
            _rmA.Clear(); foreach (var kv in _actors) if (!kv.Value.Used) _rmA.Add(kv.Key);
            foreach (var a in _rmA) { var f = _actors[a]; if (f.Halo != null) Destroy(f.Halo.transform.parent.gameObject); _actors.Remove(a); }

            // —— 飞行中的卍印 ——
            foreach (var kv in _shots) kv.Value.Used = false;
            for (int i = 0; i < sim.Seals.Count; i++)
            {
                var s = sim.Seals[i]; if (s.Done) continue;
                ShotFx f; if (!_shots.TryGetValue(s, out f))
                {
                    f = new ShotFx(); f.Go = new GameObject("seal"); f.Go.transform.SetParent(transform, false);
                    f.Tm = Manji(f.Go.transform, 1.6f); f.Glow = Quad(f.Go.transform, Mats.Glow(Gold, 1.8f), 1.6f, "glow");
                    var tr = f.Go.AddComponent<TrailRenderer>(); tr.time = .25f; tr.startWidth = .5f; tr.endWidth = 0; tr.sharedMaterial = Mats.Glass(new Color(1f, .82f, .3f, .7f), true); tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _shots[s] = f;
                }
                f.Used = true;
                f.Go.transform.position = U.V(s.Pos);
                f.Tm.transform.rotation = face * Quaternion.Euler(0, 0, -t * 400); f.Glow.transform.rotation = face;
                f.Glow.transform.localScale = Vector3.one * (1.5f + .25f * Mathf.Sin(t * 30));
            }
            _rmS.Clear(); foreach (var kv in _shots) if (!kv.Value.Used) _rmS.Add(kv.Key);
            foreach (var s in _rmS) { Destroy(_shots[s].Go); _shots.Remove(s); }

            // —— 传灯手: 灯焰掌 ——
            for (int i = 0; i < sim.Weapons.Count; i++)
            {
                var w = sim.Weapons[i];
                bool on = w.IsPalm && w.State == WState.Fly && w.Owner != null && sim.GongfaLv(w.Owner, "chuandeng") > 0;
                GameObject g; _palms.TryGetValue(w, out g);
                if (!on) { if (g != null) g.SetActive(false); continue; }
                if (g == null)
                {
                    g = new GameObject("lampPalm"); g.transform.SetParent(transform, false);
                    Quad(g.transform, Mats.Glow(Flame, 2f), 3.2f, "flame"); Quad(g.transform, Mats.Glow(new Color(1f, .9f, .5f), 2.4f), 1.4f, "core");
                    _palms[w] = g;
                }
                g.SetActive(true); g.transform.position = U.V(w.Pos);
                float fl = 1 + .12f * Mathf.Sin(t * 37 + w.I) + .08f * Mathf.Sin(t * 23);
                g.transform.localScale = Vector3.one * fl * Mathf.Max(1, w.VisualScale);
                var gt = g.transform; var cr = face * Quaternion.Euler(0, 0, t * 90); for (int ci = 0; ci < gt.childCount; ci++) gt.GetChild(ci).rotation = cr;
                if (Random.value < dt * 30 && Fx.Instance != null) Fx.Instance.Burst(w.Pos, 0xffa040, 2, 2, .4f, .5f);
            }
            if (_palms.Count > 0)
            {
                _liveW.Clear(); for (int i = 0; i < sim.Weapons.Count; i++) _liveW.Add(sim.Weapons[i]);
                _rmW.Clear(); foreach (var kv in _palms) if (!_liveW.Contains(kv.Key)) _rmW.Add(kv.Key);
                foreach (var w in _rmW) { if (_palms[w] != null) Destroy(_palms[w]); _palms.Remove(w); }
            }
        }

        void ClearAll()
        {
            foreach (var kv in _actors) if (kv.Value.Halo != null) Destroy(kv.Value.Halo.transform.parent.gameObject);
            foreach (var kv in _shots) if (kv.Value.Go != null) Destroy(kv.Value.Go);
            foreach (var kv in _palms) if (kv.Value != null) Destroy(kv.Value);
            _actors.Clear(); _shots.Clear(); _palms.Clear();
        }

        // ================= 瞬时特效 =================
        /// <summary>一团由小到大、渐隐的光(结印 / 印命中 / 灯焰反照 / 灼心 / 金刚定 / 心灯熄灭)。</summary>
        public void Flash(Vec3 at, Color c, float size, float life)
        {
            var m = Mats.Glow(c, 2f); var g = Quad(transform, m, size * .3f, "xdflash"); g.transform.position = U.V(at);
            _tr.Add(new Transient { Go = g, M = m, T = 0, Life = life, Size = size * .3f, Size1 = size, C = c });
        }

        /// <summary>镇心印命中: 一圈金光锁链从外向内收紧。</summary>
        public void ChainBurst(Actor a)
        {
            var g = new GameObject("xdchain"); g.transform.SetParent(transform, false); g.transform.position = U.V(a.Chest);
            var lr = Ring(g.transform, new Color(1f, .82f, .3f, 1f), .12f);
            _tr.Add(new Transient { Go = g, Lr = lr, T = 0, Life = .45f, Size = 3.2f, Size1 = .75f, C = new Color(1f, .82f, .3f) });
            if (Fx.Instance != null) Fx.Instance.Burst(a.Chest, 0xffd76a, 30, 7, .6f, .8f);
        }

        /// <summary>狮子吼: 地面冲击波环(到 r) + 一道更淡的驱云环(到 mistR) + 声浪球。</summary>
        public void Roar(Actor a, float r, float mistR)
        {
            Vector3 p = U.V(a.Pos) + new Vector3(0, .3f, 0);
            for (int i = 0; i < 3; i++)
            {
                var g = new GameObject("xdroar"); g.transform.SetParent(transform, false); g.transform.position = p + new Vector3(0, i * .6f, 0);
                var lr = Ring(g.transform, new Color(1f, .9f, .6f, 1f), i == 0 ? .35f : .18f, 64);
                _tr.Add(new Transient { Go = g, Lr = lr, T = -i * .06f, Life = .5f, Size = .8f, Size1 = r, C = new Color(1f, .9f, .6f) });
            }
            var g2 = new GameObject("xdroar2"); g2.transform.SetParent(transform, false); g2.transform.position = p;
            var lr2 = Ring(g2.transform, new Color(.9f, .95f, 1f, .6f), .25f, 72);
            _tr.Add(new Transient { Go = g2, Lr = lr2, T = 0, Life = .8f, Size = 2, Size1 = mistR, C = new Color(.9f, .95f, 1f) });
            var m = Mats.Glow(new Color(1f, .85f, .5f), 1.2f); var sph = Prim.Make(PrimitiveType.Sphere, transform, m, Vector3.zero, Vector3.one, "xdroarball"); sph.transform.position = U.V(a.Chest);
            _tr.Add(new Transient { Go = sph, M = m, T = 0, Life = .4f, Size = 1, Size1 = r * 1.6f, C = new Color(1f, .85f, .5f) });
            if (Fx.Instance != null) Fx.Instance.Burst(a.Chest, 0xfff0c0, 40, 14, .5f, .9f);
        }

        void UpdateTransients(float dt, Quaternion face)
        {
            for (int i = _tr.Count - 1; i >= 0; i--)
            {
                var x = _tr[i]; x.T += dt;
                if (x.T >= x.Life || x.Go == null) { if (x.Go != null) Destroy(x.Go); if (x.M != null) Destroy(x.M); _tr.RemoveAt(i); continue; }
                if (x.T < 0) { x.Go.SetActive(false); continue; }
                x.Go.SetActive(true);
                float u = x.T / x.Life, e = 1 - (1 - u) * (1 - u), sz = Mathf.Lerp(x.Size, x.Size1, e), a = 1 - u;
                if (x.Lr != null) { x.Go.transform.localScale = new Vector3(sz, 1, sz); x.Lr.startColor = x.Lr.endColor = new Color(x.C.r, x.C.g, x.C.b, a); }
                else
                {
                    x.Go.transform.localScale = Vector3.one * sz;
                    if (x.Go.name == "xdflash") x.Go.transform.rotation = face;
                    SetCol(x.M, Hdr(x.C, 2f, a * (x.Go.name == "xdroarball" ? .25f : .9f)));
                }
            }
        }

        void OnDestroy() { if (_i == this) _i = null; }
    }
}
