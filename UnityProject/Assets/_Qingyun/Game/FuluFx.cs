using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 符箓两派的基础画面(GameEvents.Fulu): 落雷预警圈(地上一圈渐亮) → 一道折线雷从天上劈下; 立坛读条的金圈; 坛立着时脚下一圈金线 + 一根令旗;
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
            p.Mode = 3; p.T = 0; p.Life = FuluTune.SummonCast; p.C = Gold; p.Lr.widthMultiplier = .08f; SetCol(p, p.C, .8f); p.Go.SetActive(true);
        }

        public void OnAltar(Actor a, bool on)
        {
            if (a == null) return;
            if (!_altars.TryGetValue(a, out var p)) { if (!on) return; p = _altars[a] = Make("fulu_altar", RingN); }
            if (!on) { p.Go.SetActive(false); return; }
            p.Mode = 4; p.At = U.V(a.FlAltar) + Vector3.up * .05f; p.R = 2.6f; p.C = Gold; p.Lr.widthMultiplier = .1f; Ring(p.Lr, p.At, p.R); SetCol(p, p.C, .7f); p.Go.SetActive(true);
        }

        void Update()
        {
            float dt = Time.deltaTime;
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
