using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 邪道第四章「断云谷夺丹」的场景外观(只读 Sim.Evil4 / Sim.Hunt, 不改模拟):
    /// 谷中几处可藏身的岚气(E4.Fog, 公告牌柔云)、出体的妖丹(金光球 + 取丹圈)、被血煞印污掉的旗座(红光 + 读条圈)、
    /// 西岭垭口的雾都接应光柱(夺丹后变亮)。GameApp.EnsureEvil4View 惰性创建一次, 只在 Sim.Evil4On 时显示。
    /// </summary>
    public class Evil4View : MonoBehaviour
    {
        Transform _fog, _dan, _danCore, _danHalo, _danRing, _exit, _exitRing;
        Material _danHaloMat, _danRingMat, _exitMat, _exitRingMat;
        readonly Transform[] _taint = new Transform[4], _taintRing = new Transform[4]; readonly Material[] _taintMat = new Material[4], _taintRingMat = new Material[4];
        readonly List<Material> _fogMats = new List<Material>();
        bool _built, _on;

        static Vector3 W(float x, float y, float z) => U.V(new Vec3(x, y, z));

        void Build()
        {
            _built = true; var t = transform;
            // —— 岚气: 每处 E4.Fog 一团公告牌柔云(贴地, 高不过 E4.FOG_H) ——
            _fog = Prim.Empty("e4_fog", t).transform; var rnd = new System.Random(41);
            foreach (var f in E4.Fog)
            {
                int n = Mathf.Clamp(Mathf.RoundToInt(f.R / 3.2f), 4, 7);
                for (int i = 0; i < n; i++)
                {
                    float a = (float)rnd.NextDouble() * 6.283f, d = Mathf.Sqrt((float)rnd.NextDouble()) * f.R * .65f;
                    float x = f.X + Mathf.Cos(a) * d, z = f.Z + Mathf.Sin(a) * d, h = BeastValley.Height(x, z) + 2.5f + (float)rnd.NextDouble() * 4.5f;
                    float sz = f.R * (.9f + (float)rnd.NextDouble() * .5f);
                    var c = Color.Lerp(new Color(.62f, .7f, .74f), new Color(.86f, .9f, .92f), (float)rnd.NextDouble()); c.a = .42f;
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<UnityEngine.Collider>()); q.name = "puff"; q.transform.SetParent(_fog, false);
                    q.transform.position = W(x, h, z); q.transform.localScale = new Vector3(sz, sz * .5f, 1);
                    var r = q.GetComponent<Renderer>(); var m = Art.FogMat(Art.SoftPuffTex, c, false, 1, null, 4f, 160f, 300f); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                    _fogMats.Add(m); q.AddComponent<Billboard>();
                }
            }
            // —— 妖丹 ——
            _dan = Prim.Empty("e4_dan", t).transform;
            _danCore = Prim.Make(PrimitiveType.Sphere, _dan, Mats.Toon(new Color(1f, .78f, .3f), 0f, new Color(2.4f, 1.5f, .45f)), Vector3.zero, Vector3.one * .9f, "core").transform;
            var halo = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(halo.GetComponent<UnityEngine.Collider>()); halo.transform.SetParent(_dan, false); halo.transform.localScale = Vector3.one * 4.2f; halo.AddComponent<Billboard>();
            _danHaloMat = Art.GlowTex(Art.SoftPuffTex, new Color(1f, .75f, .3f, .9f)); var hr = halo.GetComponent<Renderer>(); hr.sharedMaterial = _danHaloMat; hr.shadowCastingMode = ShadowCastingMode.Off; _danHalo = halo.transform;
            _danRing = FlatRing("ring", t, out _danRingMat, new Color(1f, .8f, .35f, .6f));
            // —— 污旗 ——
            for (int i = 0; i < 4; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(g.GetComponent<UnityEngine.Collider>()); g.name = "taint" + i; g.transform.SetParent(t, false); g.transform.localScale = new Vector3(5f, 9f, 1f); g.AddComponent<Billboard>();
                _taintMat[i] = Art.GlowTex(Art.SoftPuffTex, new Color(.9f, .12f, .12f, .85f)); var r = g.GetComponent<Renderer>(); r.sharedMaterial = _taintMat[i]; r.shadowCastingMode = ShadowCastingMode.Off; _taint[i] = g.transform;
                _taintRing[i] = FlatRing("taintRing" + i, t, out _taintRingMat[i], new Color(.95f, .15f, .15f, .7f));
            }
            // —— 西岭垭口: 雾都接应光柱 ——
            float eh = BeastValley.Height(E4.Exit.X, E4.Exit.Z);
            _exit = Prim.Empty("e4_exit", t).transform; _exit.position = W(E4.Exit.X, eh, E4.Exit.Z);
            _exitMat = Art.GlowTex(Art.StreakTex, new Color(.95f, .2f, .22f, .5f));
            for (int k = 0; k < 2; k++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<UnityEngine.Collider>()); q.transform.SetParent(_exit, false);
                q.transform.localPosition = new Vector3(0, 30, 0); q.transform.localScale = new Vector3(6f, 60f, 1f); q.transform.localRotation = Quaternion.Euler(0, k * 90, 0);
                var r = q.GetComponent<Renderer>(); r.sharedMaterial = _exitMat; r.shadowCastingMode = ShadowCastingMode.Off;
            }
            _exitRing = FlatRing("exitRing", _exit, out _exitRingMat, new Color(.95f, .25f, .25f, .45f)); _exitRing.localPosition = new Vector3(0, 1.2f, 0); _exitRing.localScale = new Vector3(E4.EXIT_R * 2, E4.EXIT_R * 2, 1);
        }

        static Transform FlatRing(string name, Transform parent, out Material mat, Color c)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<UnityEngine.Collider>()); q.name = name; q.transform.SetParent(parent, false);
            q.transform.localRotation = Quaternion.Euler(90, 0, 0);
            mat = Art.GlowTex(Art.RingTex, c); var r = q.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
            return q.transform;
        }

        static void SetC(Material m, Color c) { if (m == null) return; if (m.HasProperty("_Color")) m.SetColor("_Color", c); else m.color = c; }

        void LateUpdate()
        {
            var app = GameApp.I; if (app == null || app.Sim == null) return;
            var sim = app.Sim; bool on = sim.Evil4On && sim.Env is ValleyEnv;
            if (!on) { if (_on) { for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.SetActive(false); _on = false; } return; }
            if (!_built) Build();
            if (!_on) { for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.SetActive(true); _on = true; }
            var E = sim.Evil4; var H = sim.Hunt; float t = Time.time;

            // 妖丹: 出体后悬在兽尸旁, 金光随取丹进度变亮; 取丹圈 = 取丹距离
            bool dan = E.DanOut && !E.DanTaken && !E.DanLost;
            _dan.gameObject.SetActive(dan); _danRing.gameObject.SetActive(dan);
            if (dan)
            {
                var p = U.V(E.DanPos); _dan.position = p + new Vector3(0, Mathf.Sin(t * 2.2f) * .25f, 0);
                _danCore.localRotation = Quaternion.Euler(0, t * 90f, t * 37f);
                float pulse = 1f + .15f * Mathf.Sin(t * 6f) + E.PlayerChan * .6f; _danHalo.localScale = Vector3.one * 4.2f * pulse;
                _danRing.position = new Vector3(p.x, BeastValley.Height(E.DanPos.X, E.DanPos.Z) + .25f, p.z); _danRing.localScale = new Vector3(E4.DAN_REACH * 2, E4.DAN_REACH * 2, 1);
                float rc = E.RightChan > E.PlayerChan ? 1 : 0;
                SetC(_danRingMat, Color.Lerp(new Color(1f, .8f, .35f, .55f + .4f * E.PlayerChan), new Color(.6f, .85f, 1f, .55f + .4f * E.RightChan), rc));
            }

            // 污旗: 读条中红圈渐亮; 已污 = 旗座上一团血光
            for (int i = 0; i < 4; i++)
            {
                bool has = H != null && i < H.Flags.Count; var f = has ? H.Flags[i] : null;
                bool tainted = f != null && f.Tainted, prog = f != null && !f.Tainted && f.TaintProgress > .01f;
                _taint[i].gameObject.SetActive(tainted); _taintRing[i].gameObject.SetActive(prog);
                if (f == null) continue;
                var fp = U.V(f.Pos);
                if (tainted) { _taint[i].position = fp + new Vector3(0, 3.2f + Mathf.Sin(t * 1.7f + i) * .2f, 0); SetC(_taintMat[i], new Color(.9f, .12f, .12f, .55f + .25f * Mathf.Sin(t * 3f + i))); }
                if (prog) { _taintRing[i].position = fp + new Vector3(0, .3f, 0); float s = E4.TAINT_REACH * 2 * (1.25f - .25f * f.TaintProgress); _taintRing[i].localScale = new Vector3(s, s, 1); SetC(_taintRingMat[i], new Color(.95f, .15f, .15f, .3f + .6f * f.TaintProgress)); }
            }

            // 垭口光柱: 夺丹前淡, 夺丹后亮且脉动
            // 等接应时: 光圈随雾门进度变亮、收紧脉动
            float hk = E4.EXIT_HOLD > 0 ? Mathf.Clamp01(E.HoldT / E4.EXIT_HOLD) : 0;
            float ea = E.DanTaken ? .55f + .25f * Mathf.Sin(t * (4f + hk * 8f)) + hk * .2f : .16f;
            SetC(_exitMat, new Color(.95f, .2f, .22f, Mathf.Clamp01(ea))); SetC(_exitRingMat, new Color(.95f, .25f + hk * .3f, .25f, E.DanTaken ? .5f + hk * .45f : .12f));

            // 岚气: 玩家身在其中时淡一些, 免得挡住视线
            var P = sim.Player; bool inFog = P != null && Sim.InValleyFog(P.Pos, BeastValley.Height(P.Pos.X, P.Pos.Z));
            float fa = inFog ? .22f : .42f;
            if (_fogMats.Count > 0 && Mathf.Abs(_fogA - fa) > .005f) { _fogA = Mathf.MoveTowards(_fogA, fa, Time.deltaTime * .5f); foreach (var m in _fogMats) { if (m == null || !m.HasProperty("_Color")) continue; var c = m.GetColor("_Color"); c.a = _fogA; m.SetColor("_Color", c); } }
        }
        float _fogA = .42f;
    }
}
