using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 观星楼 · 远天元婴斗法的画面(只读 Core: Sim.GxSkyPos / GxSkyS, 见 Core/Sim/Sim.Guanxing.Sky.cs)。皇城远空(Evil5Sky)的简化版, 不共用代码。
    /// 北面远天五团光(攻方 血光 / 灰绿 / 橙, 守方 金 / 青白), 拖着短尾; 攻守捉对交击时闪白, 隔三秒闷雷; 交锋处一道竖着的光带随 Edge 横移(偏邪道时染红)。
    /// 掠空: 两团光离开原位、一追一逃从楼顶高空掠过再飞回原位(位置全由 Core 给, 连续); 过顶那一刻白闪 + 一圈圈往外扩的烈风环。不伤人(Core 不结算任何东西)。
    /// 全部是程序生成的面片 + 现有的发光材质, 不引入新资源。
    /// </summary>
    public sealed class GxSky : MonoBehaviour
    {
        static Mesh _quad;
        GxSkyState _for; Transform _root; bool _on;
        readonly Transform[] _orb = new Transform[5], _core = new Transform[5]; readonly Material[] _orbM = new Material[5];
        readonly Transform[,] _trail = new Transform[5, 10]; readonly Vector3[,] _hist = new Vector3[5, 10]; float _histT;
        Transform _clash, _front; Material _clashM, _frontM; float _clashT = -99, _rumbleT = -1; int _pair = -1, _pairA, _pairD;
        Transform _boomFlash; Material _boomFlashM; readonly Transform[] _wind = new Transform[4]; readonly Material[] _windM = new Material[4]; float _boomSeen = -99, _boomAt = -99; Vector3 _boomP;

        static readonly Color[] Col = { new Color(1f, .1f, .12f), new Color(.72f, .82f, .6f), new Color(1f, .5f, .14f), new Color(1f, .82f, .36f), new Color(.6f, .85f, 1f) };

        static void Res() { if (_quad != null) return; var p = GameObject.CreatePrimitive(PrimitiveType.Quad); _quad = p.GetComponent<MeshFilter>().sharedMesh; Destroy(p); }
        static Transform Part(string name, Transform parent, Material mat, Vector3 s)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localScale = s;
            g.AddComponent<MeshFilter>().sharedMesh = _quad; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return g.transform;
        }
        static void SetC(Material m, Color c) { if (m == null) return; if (m.HasProperty("_Color")) m.SetColor("_Color", c); else m.color = c; }
        static Color Hdr(Color c, float k, float a) => new Color(c.r * k, c.g * k, c.b * k, a);

        void Build(Sim sim)
        {
            Res();
            if (_root != null) Destroy(_root.gameObject);
            _root = new GameObject("gxSky").transform; _root.SetParent(transform, false);
            _clashM = Mats.Glow(new Color(1f, .95f, .85f), 4f); _clash = Part("clash", _root, _clashM, Vector3.zero);
            _frontM = Mats.Glow(new Color(1f, .8f, .6f, .12f), 1.4f); _front = Part("front", _root, _frontM, new Vector3(16, 150, 1));
            for (int i = 0; i < 5; i++)
            {
                _orbM[i] = Mats.Glow(Col[i], 3f); _orb[i] = Part("yuan" + i, _root, _orbM[i], Vector3.one * 24);
                _core[i] = Part("core" + i, _orb[i], Mats.Glow(Color.white, 2.5f), Vector3.one * .35f); _core[i].localPosition = new Vector3(0, 0, -.01f);
                for (int k = 0; k < 10; k++) { _trail[i, k] = Part("tr", _root, _orbM[i], Vector3.one * 18 * (1 - k / 10f)); _hist[i, k] = U.V(sim.GxSkyPos(i, sim.Time)); }
            }
            _boomFlashM = Mats.Glow(Color.white, 5f); _boomFlash = Part("boomFlash", _root, _boomFlashM, Vector3.zero);
            for (int i = 0; i < _wind.Length; i++) { _windM[i] = Art.GlowTex(Art.RingTex, Color.white); _wind[i] = Part("wind" + i, _root, _windM[i], Vector3.zero); }
            _boomSeen = sim.GxSkyS.BoomT; _boomAt = -99; _clashT = -99; _pair = -1;
        }

        void LateUpdate()
        {
            var app = GameApp.I; if (app == null || app.Sim == null) return;
            var sim = app.Sim; bool on = sim.GxOn && sim.GxSkyS != null;
            if (!on) { if (_on && _root != null) { _root.gameObject.SetActive(false); _on = false; } return; }
            if (_for != sim.GxSkyS || _root == null) { _for = sim.GxSkyS; Build(sim); }
            if (!_on) { _root.gameObject.SetActive(true); _on = true; }
            var cam = Camera.main; var camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            Duel(sim, sim.GxSkyS, Time.time, camRot);
            Boom(sim.GxSkyS, Time.time, camRot);
        }

        void Duel(Sim sim, GxSkyState S, float t, Quaternion camRot)
        {
            float st = sim.Time; var p = new Vector3[5];
            for (int i = 0; i < 5; i++) p[i] = U.V(sim.GxSkyPos(i, st));
            bool trail = t - _histT > .05f; if (trail) _histT = t;
            for (int i = 0; i < 5; i++)
            {
                bool fly = i == S.FlyA || i == S.FlyD; bool evil = GxSkyTune.Evil(i);
                float lead = evil ? Mathf.Max(0, S.Edge) : Mathf.Max(0, -S.Edge);      // 占上风的一方光团更盛
                _orb[i].position = p[i]; _orb[i].rotation = camRot;
                _orb[i].localScale = Vector3.one * ((fly ? 20f : 26f) + 8f * lead + 4f * Mathf.Sin(t * (5.7f + i)));
                SetC(_orbM[i], Hdr(Col[i], (fly ? 4.5f : 3f) + 1.5f * lead, 1));
                if (trail) { for (int k = 9; k > 0; k--) _hist[i, k] = _hist[i, k - 1]; _hist[i, 0] = p[i]; }
                for (int k = 0; k < 10; k++) { _trail[i, k].position = _hist[i, k]; _trail[i, k].rotation = camRot; _trail[i, k].localScale = Vector3.one * (fly ? 14f : 10f) * (1 - k / 10f); }
            }
            // 交锋处: 攻守两团中间一道竖光带, 随 Edge 横移; 偏邪道染红、偏正道染金
            var mid = (p[0] + p[1] + p[2] + p[3] + p[4]) / 5f; var fc = S.Edge >= 0 ? Color.Lerp(new Color(1f, .8f, .6f), new Color(1f, .2f, .15f), S.Edge) : Color.Lerp(new Color(1f, .8f, .6f), new Color(1f, .85f, .35f), -S.Edge);
            _front.position = U.V(GxSkyTune.C + new Vec3(GxSkyTune.Front * S.Edge, 0, 0)) + Vector3.up * (mid.y - U.V(GxSkyTune.C).y); _front.rotation = Quaternion.Euler(0, camRot.eulerAngles.y, 0);
            SetC(_frontM, Hdr(fc, 1.6f, .1f + .08f * Mathf.Abs(Mathf.Sin(t * 2.3f))));
            // 捉对交击(不在掠空的两位里挑): 每 2.3 秒一对, 闪白, 三秒后闷雷
            int pair = Mathf.FloorToInt(t / 2.3f);
            if (pair != _pair)
            {
                _pair = pair; _pairA = pair % 3; _pairD = 3 + (pair / 3) % 2;
                if (_pairA == S.FlyA || _pairD == S.FlyD) _clashT = -99; else { _clashT = t; _rumbleT = t + 3f; }
            }
            float cf = Mathf.Clamp01(1 - (t - _clashT) / .6f);
            _clash.position = Vector3.Lerp(p[_pairA], p[_pairD], .5f); _clash.rotation = camRot; _clash.localScale = Vector3.one * (cf * cf * 90f);
            if (_rumbleT > 0 && t >= _rumbleT) { _rumbleT = -1; if (GameAudio.Instance != null) GameAudio.Instance.Play("wave", .15f); }
        }

        /// <summary>音爆: 过顶那一刻白闪, 随后一圈圈烈风环往外扩(GxSkyTune.WIND_RINGS 圈, 每圈隔 WIND_GAP 秒, 各 1.6 秒扩到四百多米、淡掉)。</summary>
        void Boom(GxSkyState S, float t, Quaternion camRot)
        {
            if (S.BoomT > _boomSeen) { _boomSeen = S.BoomT; _boomAt = t; _boomP = U.V(S.BoomPos); }
            float fu = (t - _boomAt) / .5f;
            if (fu >= 0 && fu < 1) { _boomFlash.position = _boomP; _boomFlash.rotation = camRot; _boomFlash.localScale = Vector3.one * 110f * (1 - fu); SetC(_boomFlashM, Hdr(Color.white, 5f, 1 - fu)); }
            else _boomFlash.localScale = Vector3.zero;
            int n = Mathf.Min(_wind.Length, GxSkyTune.WIND_RINGS);
            for (int i = 0; i < _wind.Length; i++)
            {
                float u = (t - _boomAt - i * GxSkyTune.WIND_GAP) / 1.6f;
                if (i >= n || u < 0 || u >= 1) { _wind[i].localScale = Vector3.zero; continue; }
                _wind[i].position = _boomP - Vector3.up * (i * 6f); _wind[i].rotation = Quaternion.Euler(90, 0, 0);      // 平躺的环: 烈风往四面刮开
                _wind[i].localScale = Vector3.one * (30f + 420f * u); SetC(_windM[i], new Color(1.4f, 1.35f, 1.3f, (1 - u) * .7f));
            }
        }
    }
}
