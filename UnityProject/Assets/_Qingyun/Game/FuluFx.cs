using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 符箓两派的基础画面(GameEvents.Fulu): 落雷预警圈(地上一圈渐亮) → 一道折线雷从天上劈下; 立坛读条的金圈; 坛立着时脚下一圈金线;
    /// 法坛 / 契坛 / 令旗 / 铜瓶的实体模型(按香火分档, 见 OnSite);
    /// 勾魂符命中的一圈骨白光。都是 LineRenderer, 预警/雷光对象池 12 个, 坛按施法者各一个(收坛即隐藏)。兵马本身由 ActorView 按 Tag 画。
    /// </summary>
    public class FuluFx : MonoBehaviour
    {
        public static FuluFx Instance;
        public static FuluFx Ensure()
        {
            if (Instance != null) return Instance;
            var g = new GameObject("QY_FuluFx");
            if (GameApp.I != null) g.transform.SetParent(GameApp.I.transform, false);
            Instance = g.AddComponent<FuluFx>(); return Instance;
        }

        const int PoolN = 12, RingN = 40;
        static readonly Color Gold = new Color(1f, .84f, .38f, 1), Thunder = new Color(.75f, .9f, 1f, 1), Bone = new Color(.85f, .88f, .7f, 1);
        class Piece { public GameObject Go; public LineRenderer Lr; public Material M; public float T, Life; public int Mode; public Color C; public Vector3 At; public float R; }
        readonly Piece[] _pool = new Piece[PoolN]; int _next;
        readonly Dictionary<Actor, Piece> _altars = new Dictionary<Actor, Piece>();
        readonly Dictionary<Actor, Piece> _casts = new Dictionary<Actor, Piece>();

        static void NoShadow(Renderer r) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }

        Piece Make(string name, int n)
        {
            var p = new Piece { Go = new GameObject(name) }; p.Go.transform.SetParent(transform, false);
            p.Lr = p.Go.AddComponent<LineRenderer>(); p.Lr.useWorldSpace = true; p.Lr.positionCount = n; NoShadow(p.Lr);
            p.M = Mats.Glow(Color.white, 1.8f, false); p.Lr.sharedMaterial = p.M; p.Go.SetActive(false);
            return p;
        }
        Piece Take() { var p = _pool[_next]; if (p == null) p = _pool[_next] = Make("fulu_fx", RingN); _next = (_next + 1) % PoolN; return p; }

        static void SetCol(Piece p, Color c, float a)
        {
            var k = new Color(c.r, c.g, c.b, a); p.Lr.startColor = p.Lr.endColor = k;
            if (p.M != null && p.M.HasProperty("_Color")) p.M.SetColor("_Color", new Color(c.r * 1.8f, c.g * 1.8f, c.b * 1.8f, a));
        }

        static void Ring(LineRenderer lr, Vector3 c, float r)
        {
            lr.loop = true; lr.positionCount = RingN;
            for (int i = 0; i < RingN; i++) { float a = i * Mathf.PI * 2 / RingN; lr.SetPosition(i, c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r)); }
        }

        /// <summary>预警圈: 画在落点(胸口)下方 1.1 米(脚下), warn 秒内由暗到亮。</summary>
        public void OnWarn(Vec3 at, float r, float warn, int kind)
        {
            var p = Take(); p.Mode = 0; p.T = 0; p.Life = Mathf.Max(.1f, warn); p.C = Thunder; p.R = r;
            p.At = U.V(at) + Vector3.down * 1.05f; p.Lr.widthMultiplier = kind == 0 ? .12f : .08f; Ring(p.Lr, p.At, r); SetCol(p, p.C, .25f); p.Go.SetActive(true);
        }

        /// <summary>落雷: 从 22 米高处一道折线劈到落点; 勾魂符命中: 一圈骨白光。</summary>
        public void OnStrike(Vec3 at, float r, int kind)
        {
            var p = Take(); p.T = 0; p.At = U.V(at);
            if (kind == 2) { p.Mode = 2; p.Life = .35f; p.C = Bone; p.R = r; p.Lr.widthMultiplier = .1f; Ring(p.Lr, p.At, r); SetCol(p, p.C, .9f); p.Go.SetActive(true); return; }
            p.Mode = 1; p.Life = .28f; p.C = Thunder; p.Lr.loop = false; p.Lr.widthMultiplier = kind == 0 ? .45f : .28f;
            int n = 9; p.Lr.positionCount = n; Vector3 top = p.At + Vector3.up * 22f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1); var q = Vector3.Lerp(top, p.At, u);
                if (i > 0 && i < n - 1) q += new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)) * (1.2f * (1 - u * .5f));
                p.Lr.SetPosition(i, q);
            }
            SetCol(p, p.C, 1f); p.Go.SetActive(true);
        }

        /// <summary>立坛读条: 施法者脚下金圈从小到大(立契只有粒子, 不画)。</summary>
        public void OnCast(Actor a, int kind)
        {
            if (kind != 0 || a == null) return;
            if (!_casts.TryGetValue(a, out var p)) p = _casts[a] = Make("fulu_cast", RingN);
            p.Mode = 3; p.T = 0; p.Life = Mathf.Max(.1f, a.FlCastT);      // 法扇 1.2 秒 / 法坛开坛 2 秒
            p.C = Gold; p.Lr.widthMultiplier = .08f; SetCol(p, p.C, .8f); p.Go.SetActive(true);
        }

        public void OnAltar(Actor a, bool on)
        {
            if (a == null) return;
            if (!_altars.TryGetValue(a, out var p)) { if (!on) return; p = _altars[a] = Make("fulu_altar", RingN); }
            if (!on) { p.Go.SetActive(false); return; }
            p.Mode = 4; p.At = U.V(a.FlAltar) + Vector3.up * .05f; p.R = 2.6f; p.C = Gold; p.Lr.widthMultiplier = .1f; Ring(p.Lr, p.At, p.R); SetCol(p, p.C, .7f); p.Go.SetActive(true);
        }

        // ---------------- 坛的实体(Sim.Fulu.Site.cs) ----------------
        // 固定法坛: 朱漆神案 + 铜香炉; 香火 2 加一对红烛; 香火 3 香炉换大、案后立牌位、两侧插一对令旗。
        // 固定契坛: 青石案 + 铜香炉(骨白火); 香火 2 加一对骨灯; 香火 3 香炉换大、案后一摞白骨、两侧挂一对黑招魂幡。
        // 随身临时坛: 法扇 = 地上一面令旗(石座 + 旗杆 + 黄旗, 杆头一点金光); 黄铜瓶 = 地上一只铜瓶(瓶口一缕骨白火)。不画站位圈。
        // 固定坛坛前一圈站位线; 有人在用时圈亮、火苗跳、冒烟; 打到残破时整体歪一下。
        class SiteV { public FlSite S; public Transform Root; public Piece Ring; public Renderer Glow; public float GlowK; public List<Renderer> Flames = new List<Renderer>(); public StructState St; }
        readonly Dictionary<FlSite, SiteV> _sites = new Dictionary<FlSite, SiteV>();
        static Material _mLacquer, _mStone, _mBronze, _mFlagY, _mFlagR, _mWood, _mBoneM, _mBlack, _mCandle;

        static void SiteMats()
        {
            if (_mLacquer != null) return;
            _mLacquer = Mats.Toon(new Color(.52f, .14f, .1f), 0f, null, .3f); _mStone = Mats.Toon(new Color(.24f, .25f, .22f), 0f, null, .3f); _mBronze = Mats.Toon(new Color(.62f, .48f, .22f), 0f, null, .4f);
            _mFlagY = Mats.Toon(new Color(.92f, .74f, .2f), 0f, null, .3f); _mFlagR = Mats.Toon(new Color(.7f, .12f, .08f), 0f, null, .3f); _mWood = Mats.Toon(new Color(.3f, .2f, .12f), 0f, null, .25f);
            _mBoneM = Mats.Toon(new Color(.86f, .84f, .74f), 0f, null, .35f); _mBlack = Mats.Toon(new Color(.1f, .1f, .12f), 0f, null, .3f); _mCandle = Mats.Toon(new Color(.75f, .1f, .08f), 0f, null, .3f);
        }

        Renderer Flame(SiteV v, Vector3 at, float size, Color c)
        {
            var r = Prim.Make(PrimitiveType.Sphere, v.Root, Mats.Glow(c, 2f, false), at, Vector3.one * size, "flame").GetComponent<Renderer>(); NoShadow(r);
            v.Flames.Add(r); return r;
        }

        /// <summary>一面令旗(旗杆底在 at): 杆高 ph, 旗面 fw × fh 挂在杆顶一侧(side = ±1)。</summary>
        void Banner(Transform root, Vector3 at, float ph, float fw, float fh, int side, Material cloth, Material edge)
        {
            Prim.Make(PrimitiveType.Cylinder, root, _mWood, at + new Vector3(0, ph * .5f, 0), new Vector3(.06f, ph * .5f, .06f), "pole");
            Prim.Make(PrimitiveType.Cube, root, cloth, at + new Vector3(side * (fw * .5f + .03f), ph - fh * .5f - .06f, 0), new Vector3(fw, fh, .03f), "flag");
            if (edge != null) Prim.Make(PrimitiveType.Cube, root, edge, at + new Vector3(side * (fw * .5f + .03f), ph - fh - .06f, 0), new Vector3(fw, .06f, .035f), "flag_edge");
        }

        public void OnSite(FlSite s, bool on)
        {
            if (s == null) return;
            if (_sites.TryGetValue(s, out var v))
            {
                if (on) return;
                if (v.Root != null) Destroy(v.Root.gameObject); if (v.Ring != null) Destroy(v.Ring.Go); _sites.Remove(s); return;
            }
            if (!on || s.S == null) return;
            SiteMats();
            v = new SiteV { S = s, St = s.S.State };
            var b = s.S.Boxes[0]; float w = b.HW * 2, d = b.HD * 2, h = b.Y1 - b.Y0;
            v.Root = Prim.Empty(s.Temp ? (s.Yin ? "fulu_bottle" : "fulu_flag") : s.Yin ? "fulu_qitan" : "fulu_fatan", transform).transform;
            v.Root.position = U.V(new Vec3(b.X, b.Y0, b.Z)); v.Root.rotation = U.YawRot(b.Yaw);
            if (s.Temp && !s.Yin)
            {
                Prim.Make(PrimitiveType.Cube, v.Root, _mStone, new Vector3(0, .06f, 0), new Vector3(w * .8f, .12f, w * .8f), "base");
                Banner(v.Root, new Vector3(0, .12f, 0), h - .12f, .42f, .62f, 1, _mFlagY, _mFlagR);
                v.GlowK = .1f; v.Glow = Flame(v, new Vector3(0, h + .04f, 0), v.GlowK, Gold);
            }
            else if (s.Temp)
            {
                Prim.Make(PrimitiveType.Sphere, v.Root, _mBronze, new Vector3(0, h * .36f, 0), new Vector3(w, h * .7f, w), "belly");
                Prim.Make(PrimitiveType.Cylinder, v.Root, _mBronze, new Vector3(0, h * .78f, 0), new Vector3(w * .36f, h * .14f, w * .36f), "neck");
                Prim.Make(PrimitiveType.Cylinder, v.Root, _mBronze, new Vector3(0, h * .95f, 0), new Vector3(w * .52f, .03f, w * .52f), "lip");
                v.GlowK = .1f; v.Glow = Flame(v, new Vector3(0, h + .1f, 0), v.GlowK, Bone);
            }
            else
            {
                var top = s.Yin ? _mStone : _mLacquer;
                Prim.Make(PrimitiveType.Cube, v.Root, top, new Vector3(0, h - .06f, 0), new Vector3(w, .12f, d), "top");
                for (int i = 0; i < 4; i++) Prim.Make(PrimitiveType.Cube, v.Root, top, new Vector3((i % 2 == 0 ? -1 : 1) * (w * .5f - .12f), (h - .12f) * .5f, (i < 2 ? -1 : 1) * (d * .5f - .1f)), new Vector3(.14f, h - .12f, .14f), "leg");
                float bk = s.Xiang >= 3 ? 1.4f : 1f;      // 香火 3: 大香炉
                Prim.Make(PrimitiveType.Cylinder, v.Root, _mBronze, new Vector3(0, h + .14f * bk, 0), new Vector3(.36f * bk, .14f * bk, .36f * bk), "burner");
                v.GlowK = .12f + .05f * s.Xiang; v.Glow = Flame(v, new Vector3(0, h + .14f + .24f * bk, 0), v.GlowK, s.Yin ? Bone : Gold);
                if (s.Xiang >= 2)      // 一对红烛 / 骨灯, 摆在案面两头
                    for (int k = -1; k <= 1; k += 2)
                    {
                        var at = new Vector3(k * (w * .5f - .25f), h, d * .15f);
                        if (s.Yin) { Prim.Make(PrimitiveType.Sphere, v.Root, _mBoneM, at + new Vector3(0, .1f, 0), new Vector3(.2f, .18f, .2f), "bone_lamp"); Flame(v, at + new Vector3(0, .26f, 0), .08f, Bone); }
                        else { Prim.Make(PrimitiveType.Cylinder, v.Root, _mCandle, at + new Vector3(0, .16f, 0), new Vector3(.08f, .16f, .08f), "candle"); Flame(v, at + new Vector3(0, .38f, 0), .07f, Gold); }
                    }
                if (s.Xiang >= 3)
                {
                    if (s.Yin) for (int k = 0; k < 4; k++) Prim.Make(PrimitiveType.Sphere, v.Root, _mBoneM, new Vector3((k - 1.5f) * .16f, h + .1f + (k % 2) * .1f, -d * .32f), Vector3.one * .18f, "skull");      // 案后一摞白骨
                    else Prim.Make(PrimitiveType.Cube, v.Root, _mWood, new Vector3(0, h + .3f, -d * .32f), new Vector3(.22f, .6f, .06f), "tablet");      // 案后牌位
                    for (int k = -1; k <= 1; k += 2) Banner(v.Root, new Vector3(k * (w * .5f + .25f), 0, -d * .3f), 2.4f, .45f, s.Yin ? 1f : .7f, -k, s.Yin ? _mBlack : _mFlagY, s.Yin ? null : _mFlagR);
                }
                v.Ring = Make("fulu_site_ring", RingN); v.Ring.Mode = 5; v.Ring.C = s.Yin ? Bone : Gold; v.Ring.Lr.widthMultiplier = .06f;
                Ring(v.Ring.Lr, U.V(s.Pos) + Vector3.up * .05f, FuluTune.AltarNear); SetCol(v.Ring, v.Ring.C, .2f); v.Ring.Go.SetActive(true);
            }
            _sites[s] = v;
        }

        void SitesUpdate()
        {
            foreach (var kv in _sites)
            {
                var s = kv.Key; var v = kv.Value; if (v.Root == null) continue;
                bool use = s.User != null;
                if (v.Ring != null) SetCol(v.Ring, v.Ring.C, use ? .55f + .2f * Mathf.Sin(Time.time * 3f) : .18f);
                if (v.Glow != null) v.Glow.transform.localScale = Vector3.one * (v.GlowK * (use ? 1.5f + .2f * Mathf.Sin(Time.time * 6f) : 1f));
                if (use && v.Glow != null && Random.value < .15f) { var u = v.Glow.transform.position; Burst(u + Vector3.up * .3f); }
                if (s.S.State != v.St) { v.St = s.S.State; if (v.St == StructState.Damaged) v.Root.localRotation = v.Root.localRotation * Quaternion.Euler(s.Temp ? 12f : 4f, 0, s.Temp ? -8f : -3f); }
            }
        }

        // ---------------- 上坛天将的光(Sim.Fulu.cs SpawnHeaven): 背后一圈竖着的金色背光 + 脚下一圈金光, 跟着人走; 回天 / 打散就收 ----------------
        class HeavenV { public Piece Back, Foot; }
        readonly Dictionary<Actor, HeavenV> _heaven = new Dictionary<Actor, HeavenV>();
        static readonly Color HeavenGold = new Color(1f, .9f, .5f, 1);

        public void OnHeaven(Actor a, bool on)
        {
            if (a == null) return;
            if (!on) { if (_heaven.TryGetValue(a, out var o)) { Destroy(o.Back.Go); Destroy(o.Foot.Go); _heaven.Remove(a); } return; }
            if (_heaven.ContainsKey(a)) return;
            var v = new HeavenV { Back = Make("fulu_heaven_halo", RingN), Foot = Make("fulu_heaven_foot", RingN) };
            v.Back.Lr.loop = true; v.Back.Lr.widthMultiplier = .07f; v.Foot.Lr.widthMultiplier = .09f;
            SetCol(v.Back, HeavenGold, .9f); SetCol(v.Foot, HeavenGold, .6f);
            v.Back.Go.SetActive(true); v.Foot.Go.SetActive(true);
            _heaven[a] = v;
        }

        void HeavenUpdate()
        {
            if (_heaven.Count == 0) return;
            List<Actor> gone = null;
            foreach (var kv in _heaven)
            {
                var a = kv.Key; var v = kv.Value;
                if (a.Gone || a.Dead) { if (gone == null) gone = new List<Actor>(); gone.Add(a); continue; }
                Vector3 chest = U.V(a.Chest), fwd = new Vector3(Mathf.Sin(a.Yaw), 0, Mathf.Cos(a.Yaw)), right = new Vector3(fwd.z, 0, -fwd.x);
                Vector3 c = chest + Vector3.up * .75f - fwd * .35f; float r = .62f + .04f * Mathf.Sin(Time.time * 4f);
                for (int i = 0; i < RingN; i++) { float t = i * Mathf.PI * 2 / RingN; v.Back.Lr.SetPosition(i, c + (right * Mathf.Cos(t) + Vector3.up * Mathf.Sin(t)) * r); }
                Ring(v.Foot.Lr, U.V(a.Pos) + Vector3.up * .06f, 1.1f + .1f * Mathf.Sin(Time.time * 3f));
                SetCol(v.Back, HeavenGold, .75f + .2f * Mathf.Sin(Time.time * 5f)); SetCol(v.Foot, HeavenGold, .4f + .15f * Mathf.Sin(Time.time * 3f));
                if (Random.value < .08f) Burst(chest + new Vector3(Random.Range(-.5f, .5f), Random.Range(-.6f, .9f), Random.Range(-.5f, .5f)));
            }
            if (gone != null) foreach (var a in gone) OnHeaven(a, false);
        }

        void Burst(Vector3 at)
        {
            var p = Take(); p.Mode = 2; p.T = 0; p.Life = .6f; p.C = new Color(.8f, .8f, .75f, 1); p.R = .15f; p.At = at; p.Lr.widthMultiplier = .03f; Ring(p.Lr, at + Vector3.up * Random.Range(0f, .6f), .12f + Random.value * .1f); SetCol(p, p.C, .5f); p.Go.SetActive(true);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            SitesUpdate();
            HeavenUpdate();
            for (int i = 0; i < PoolN; i++)
            {
                var p = _pool[i]; if (p == null || !p.Go.activeSelf) continue;
                p.T += dt; float u = p.T / p.Life;
                if (u >= 1) { p.Go.SetActive(false); continue; }
                if (p.Mode == 0) SetCol(p, p.C, .25f + .7f * u * (.75f + .25f * Mathf.Sin(p.T * 30f)));
                else SetCol(p, p.C, 1 - u);
            }
            foreach (var kv in _casts)
            {
                var p = kv.Value; if (!p.Go.activeSelf) continue;
                p.T += dt; float u = p.T / p.Life; if (u >= 1 || kv.Key.Dead || kv.Key.FlCastT <= 0) { p.Go.SetActive(false); continue; }
                Ring(p.Lr, U.V(kv.Key.Pos) + Vector3.up * .05f, .4f + 2.2f * u);
            }
            foreach (var kv in _altars)
            {
                var p = kv.Value; if (!p.Go.activeSelf) continue;
                if (!kv.Key.FlAltarOn) { p.Go.SetActive(false); continue; }
                SetCol(p, p.C, .45f + .25f * Mathf.Sin(Time.time * 3f) + (kv.Key.FlLeaveT > 0 ? .3f * Mathf.Sin(Time.time * 20f) : 0));
            }
        }
    }
}
