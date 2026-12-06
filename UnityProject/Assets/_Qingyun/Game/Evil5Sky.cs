using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 皇城 · 远空斗法与余波的画面(只读 Core: Sim.Evil5SkyPos / Evil5.ShockWarn / ShockFx / Fogs, 见 Core/Sim/Sim.Evil5.Sky.cs)。
    /// 远空五团光: 攻方 —— 雾都裴夜阑(血光 + 周身血雾)、冥约会岑骸(灰绿光 + 一股股涌向对手的骨影)、修罗场伍烈(橙光 + 出拳时的罡环);
    /// 守方 —— 天衍阁钟衍之(金光 + 挡在三家前面的光幕, 一道金线连着皇城的护国大阵: 阵眼越少线越细)、龙虎坛卓鸣霄(青白光 + 时不时劈出的折线雷光)。
    /// 攻守捉对交击时闪白, 隔三秒传来闷雷。余波: 预警时出处那团光猛地一亮、落点地面亮圈(雷光是一条长带), 最后 .4 秒一道光从天上砸下; 落地后冲击环 / 雷带 / 血雾。
    /// 全部是程序生成的面片 + 现有的发光材质, 不引入新资源。
    /// </summary>
    public sealed class Evil5Sky : MonoBehaviour
    {
        static Mesh _quad, _cyl;
        Evil5State _for; Transform _root; bool _on;
        // 远空
        readonly Transform[] _orb = new Transform[5], _core = new Transform[5]; readonly Material[] _orbM = new Material[5];
        readonly Transform[,] _trail = new Transform[5, 8]; readonly Vector3[,] _hist = new Vector3[5, 8]; float _histT;
        readonly Transform[] _fogPuff = new Transform[6]; Material _fogPuffM;
        readonly Transform[] _bone = new Transform[16]; Material _boneM;
        Transform _fistRing; Material _fistRingM; float _fistT = -99;
        Transform _screen; Material _screenM; Transform _tether; Material _tetherM;
        readonly Transform[] _bolt = new Transform[4]; Material _boltM; float _boltT = -99; int _boltTo;
        Transform _clash, _skyGlow; Material _clashM, _skyM; float _clashT = -99, _rumbleT = -1; int _pair = -1, _pairA, _pairD; float _deadT = -1;
        // 余波
        sealed class Mark { public Transform Root, Ring, Fill, Band, Streak, SrcFlash; public Material RingM, FillM, BandM, StreakM, FlashM; }
        readonly Mark[] _mark = new Mark[3];
        sealed class Hit { public Transform Ring, Flash, Band; public Material RingM, FlashM, BandM; }
        readonly Hit[] _hit = new Hit[6];
        readonly Transform[,] _fog = new Transform[3, 5]; readonly Material[] _fogM = new Material[3];
        // 元婴掠空(Sim.Evil5FlyPos / Evil5.BoomT): 两团光一追一逃从头顶高空掠过, 拖长尾; 过顶时音爆: 白闪 + 一圈往外扩的激波环
        readonly Transform[] _fly = new Transform[2]; readonly Material[] _flyM = new Material[2]; readonly Transform[,] _flyTr = new Transform[2, 10]; readonly Vector3[,] _flyHist = new Vector3[2, 10];
        bool _flyOn; float _flyHistT; Transform _boomRing, _boomFlash; Material _boomRingM, _boomFlashM; float _boomSeen = -99, _boomAt = -99;

        static readonly Color[] Col =
        {
            new Color(1f, .1f, .12f), new Color(.72f, .82f, .6f), new Color(1f, .5f, .14f), new Color(1f, .82f, .36f), new Color(.6f, .85f, 1f),
        };
        static readonly Color[] ShockCol = { new Color(1f, .12f, .14f), new Color(1f, .55f, .18f), new Color(.6f, .86f, 1f) };

        static void Res()
        {
            if (_quad != null) return;
            var p = GameObject.CreatePrimitive(PrimitiveType.Quad); _quad = p.GetComponent<MeshFilter>().sharedMesh; Destroy(p);
            p = GameObject.CreatePrimitive(PrimitiveType.Cylinder); _cyl = p.GetComponent<MeshFilter>().sharedMesh; Destroy(p);
        }
        static Transform Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 s)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localScale = s;
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return g.transform;
        }
        static void SetC(Material m, Color c) { if (m == null) return; if (m.HasProperty("_Color")) m.SetColor("_Color", c); else m.color = c; }
        static Color Hdr(Color c, float k, float a) { return new Color(c.r * k, c.g * k, c.b * k, a); }
        static void Stretch(Transform t, Vector3 a, Vector3 b, float w)
        {
            var d = b - a; float l = d.magnitude; if (l < .01f) { t.localScale = Vector3.zero; return; }
            t.position = (a + b) * .5f; t.rotation = Quaternion.FromToRotation(Vector3.up, d / l); t.localScale = new Vector3(w, l * .5f, w);
        }
        static Quaternion Flat => Quaternion.Euler(90, 0, 0);

        void Build()
        {
            Res();
            if (_root != null) Destroy(_root.gameObject);
            _root = new GameObject("evil5Sky").transform; _root.SetParent(transform, false);
            var sky = new GameObject("sky").transform; sky.SetParent(_root, false);
            _skyM = Mats.Glow(new Color(1f, .7f, .5f, .1f), 1.2f); _skyGlow = Part("skyGlow", sky, _quad, _skyM, Vector3.one * 260);
            _clashM = Mats.Glow(new Color(1f, .95f, .85f), 4f); _clash = Part("clash", sky, _quad, _clashM, Vector3.zero);
            for (int i = 0; i < 5; i++)
            {
                _orbM[i] = Mats.Glow(Col[i], 3f); _orb[i] = Part("yuan" + i, sky, _quad, _orbM[i], Vector3.one * 15);
                _core[i] = Part("core" + i, _orb[i], _quad, Mats.Glow(Color.white, 2.5f), Vector3.one * .35f); _core[i].localPosition = new Vector3(0, 0, -.01f);
                for (int k = 0; k < 8; k++) { _trail[i, k] = Part("tr", sky, _quad, _orbM[i], Vector3.one * 20 * (1 - k / 8f)); }
            }
            // 雾都: 周身血雾
            _fogPuffM = Mats.Glow(new Color(.8f, .05f, .06f, .22f), 1.4f);
            for (int i = 0; i < _fogPuff.Length; i++) _fogPuff[i] = Part("xuewu", sky, _quad, _fogPuffM, Vector3.one * 34);
            // 冥约会: 骨影洪流
            _boneM = Mats.Glow(new Color(.75f, .85f, .62f, .8f), 1.8f);
            for (int i = 0; i < _bone.Length; i++) _bone[i] = Part("gu", sky, _quad, _boneM, Vector3.one * 4);
            // 修罗场: 罡环
            _fistRingM = Art.GlowTex(Art.RingTex, Hdr(Col[2], 3f, 1)); _fistRing = Part("gang", sky, _quad, _fistRingM, Vector3.zero);
            // 天衍阁: 光幕 + 连着护国大阵的金线
            _screenM = Mats.Glow(new Color(1f, .82f, .4f, .16f), 1.6f); _screen = Part("guangmu", sky, _quad, _screenM, new Vector3(70, 90, 1));
            _tetherM = Mats.Glow(new Color(1f, .8f, .35f, .5f), 2f); _tether = Part("jinxian", sky, _cyl, _tetherM, Vector3.zero);
            // 龙虎坛: 折线雷光
            _boltM = Mats.Glow(new Color(.75f, .9f, 1f), 4f); for (int i = 0; i < _bolt.Length; i++) _bolt[i] = Part("lei", sky, _cyl, _boltM, Vector3.zero);
            // 余波预警
            var gr = new GameObject("shock").transform; gr.SetParent(_root, false);
            for (int i = 0; i < _mark.Length; i++)
            {
                var m = _mark[i] = new Mark(); m.Root = new GameObject("warn" + i).transform; m.Root.SetParent(gr, false);
                m.RingM = Art.GlowTex(Art.RingTex, Color.white); m.Ring = Part("ring", m.Root, _quad, m.RingM, Vector3.one); m.Ring.localRotation = Flat;
                m.FillM = Mats.Glow(Color.white, 1.5f); m.Fill = Part("fill", m.Root, _quad, m.FillM, Vector3.one); m.Fill.localRotation = Flat;
                m.BandM = Mats.Glow(Color.white, 1.5f, false); m.Band = Part("band", m.Root, _quad, m.BandM, Vector3.one); m.Band.localRotation = Flat;
                m.StreakM = Mats.Glow(Color.white, 3f); m.Streak = Part("streak", gr, _cyl, m.StreakM, Vector3.zero);
                m.FlashM = Mats.Glow(Color.white, 4f); m.SrcFlash = Part("srcFlash", gr, _quad, m.FlashM, Vector3.zero);
                m.Root.gameObject.SetActive(false); m.Streak.gameObject.SetActive(false); m.SrcFlash.gameObject.SetActive(false);
            }
            for (int i = 0; i < _hit.Length; i++)
            {
                var h = _hit[i] = new Hit();
                h.RingM = Art.GlowTex(Art.RingTex, Color.white); h.Ring = Part("hitRing", gr, _quad, h.RingM, Vector3.zero);
                h.FlashM = Mats.Glow(Color.white, 4f); h.Flash = Part("hitFlash", gr, _quad, h.FlashM, Vector3.zero);
                h.BandM = Mats.Glow(Color.white, 3f, false); h.Band = Part("hitBand", gr, _quad, h.BandM, Vector3.zero);
            }
            for (int i = 0; i < 3; i++) { _fogM[i] = Mats.Glow(new Color(.7f, .04f, .06f, .3f), 1.3f); for (int k = 0; k < 5; k++) { _fog[i, k] = Part("fog", gr, _quad, _fogM[i], Vector3.zero); } }
            // 元婴掠空
            var fl = new GameObject("flyover").transform; fl.SetParent(_root, false);
            for (int i = 0; i < 2; i++)
            {
                _flyM[i] = Mats.Glow(Color.white, 3f); _fly[i] = Part("flyYuan" + i, fl, _quad, _flyM[i], Vector3.zero);
                for (int k = 0; k < 10; k++) _flyTr[i, k] = Part("flyTr", fl, _quad, _flyM[i], Vector3.zero);
            }
            _boomRingM = Art.GlowTex(Art.RingTex, Color.white); _boomRing = Part("boomRing", fl, _quad, _boomRingM, Vector3.zero);
            _boomFlashM = Mats.Glow(Color.white, 5f); _boomFlash = Part("boomFlash", fl, _quad, _boomFlashM, Vector3.zero);
            _flyOn = false; _boomSeen = sim0BoomT; _boomAt = -99;
        }
        float sim0BoomT = -99;

        void LateUpdate()
        {
            var app = GameApp.I; if (app == null || app.Sim == null) return;
            var sim = app.Sim; bool on = sim.Evil5On && sim.Evil5 != null;
            if (!on) { if (_on && _root != null) { _root.gameObject.SetActive(false); _on = false; } return; }
            if (_for != sim.Evil5 || _root == null) { _for = sim.Evil5; sim0BoomT = sim.Evil5.BoomT; Build(); _clashT = -99; _deadT = -1; _pair = -1; for (int i = 0; i < 5; i++) for (int k = 0; k < 8; k++) _hist[i, k] = U.V(sim.Evil5SkyPos(i, sim.Time)); }
            if (!_on) { _root.gameObject.SetActive(true); _on = true; }
            var cam = Camera.main; var camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            Duel(sim, sim.Evil5, Time.time, camRot);
            Shocks(sim, sim.Evil5, camRot);
            Flyover(sim, sim.Evil5, camRot);
        }

        // ================================================================ 元婴掠空
        void Flyover(Sim sim, Evil5State E, Quaternion camRot)
        {
            float t = Time.time;
            for (int i = 0; i < 2; i++)
            {
                if (!sim.Evil5FlyPos(i, out var cp)) { _fly[i].localScale = Vector3.zero; for (int k = 0; k < 10; k++) _flyTr[i, k].localScale = Vector3.zero; continue; }
                var p = U.V(cp); int who = i == 0 ? E.FlyA : E.FlyD; var c = Col[Mathf.Clamp(who, 0, 4)];
                if (!_flyOn) for (int k = 0; k < 10; k++) _flyHist[i, k] = p;
                _fly[i].position = p; _fly[i].rotation = camRot; _fly[i].localScale = Vector3.one * (16f + 3f * Mathf.Sin(t * 17f + i)); SetC(_flyM[i], Hdr(c, 4f, 1));
                for (int k = 0; k < 10; k++) { _flyTr[i, k].position = _flyHist[i, k]; _flyTr[i, k].rotation = camRot; _flyTr[i, k].localScale = Vector3.one * 14f * (1 - k / 10f); }
            }
            bool flying = E.FlyA >= 0;
            if (flying && t - _flyHistT > .03f)
            {
                _flyHistT = t;
                for (int i = 0; i < 2; i++) { if (!sim.Evil5FlyPos(i, out var cp)) continue; for (int k = 9; k > 0; k--) _flyHist[i, k] = _flyHist[i, k - 1]; _flyHist[i, 0] = U.V(cp); }
            }
            _flyOn = flying;
            // 音爆: 过顶那一刻白闪 + 激波环(1.4 秒扩到 600 米宽、淡掉)
            if (E.BoomT > _boomSeen) { _boomSeen = E.BoomT; _boomAt = t; if (GameAudio.Instance != null) GameAudio.Instance.Play("shatter", .6f); }
            float bu = (t - _boomAt) / 1.4f;
            if (bu >= 0 && bu < 1)
            {
                var bp = U.V(E.BoomPos);
                _boomRing.position = bp; _boomRing.rotation = camRot; _boomRing.localScale = Vector3.one * (40f + 560f * bu); SetC(_boomRingM, new Color(1.6f, 1.6f, 1.7f, (1 - bu) * .8f));
                float fk = Mathf.Clamp01(1 - bu * 4f); _boomFlash.position = bp; _boomFlash.rotation = camRot; _boomFlash.localScale = Vector3.one * 90f * fk; SetC(_boomFlashM, Hdr(Color.white, 5f, fk));
            }
            else { _boomRing.localScale = Vector3.zero; _boomFlash.localScale = Vector3.zero; }
        }

        // ================================================================ 远空
        void Duel(Sim sim, Evil5State E, float t, Quaternion camRot)
        {
            float st = sim.Time; var p = new Vector3[5];
            for (int i = 0; i < 5; i++) p[i] = U.V(sim.Evil5SkyPos(i, st));
            bool over = E.Fail == "time"; float left = E5.TIME_LIMIT - sim.FightT;
            if (over)
            {   // 时限到: 攻方三团黯下去, 龙虎坛那道青白光掉头扑向皇城
                if (_deadT < 0) _deadT = t; float k = Mathf.Clamp01((t - _deadT) / 3.5f);
                p[4] = Vector3.Lerp(p[4], U.V(new Vec3(0, 70, -90)), k * k);
            }
            var C = U.V(E5Sky.C);
            _skyGlow.position = C; _skyGlow.rotation = camRot;
            if (t - _histT > .07f) { _histT = t; for (int i = 0; i < 5; i++) { for (int k = 7; k > 0; k--) _hist[i, k] = _hist[i, k - 1]; _hist[i, 0] = p[i]; } }
            for (int i = 0; i < 5; i++)
            {
                bool atk = i < 3; float dim = atk && left < 60 && !over ? .45f + .55f * Mathf.Abs(Mathf.Sin(t * 5f + i)) : atk && over ? .2f : 1f;
                float flare = 0; foreach (var w in E.ShockWarn) if (w.Src == i) flare = Mathf.Max(flare, 1 - w.WarnT / w.WarnMax);
                _orb[i].position = p[i]; _orb[i].rotation = camRot;
                float s = (atk ? 28f : 24f + 8f * (1 - E.SkyTilt)) + 4f * Mathf.Sin(t * (5.7f + i)) + flare * 30f;
                _orb[i].localScale = Vector3.one * s; SetC(_orbM[i], Hdr(Col[i], 3f * dim + flare * 4f, 1));
                for (int k = 0; k < 8; k++) { _trail[i, k].position = _hist[i, k]; _trail[i, k].rotation = camRot; }
            }
            // 雾都: 血雾团绕着裴夜阑转
            for (int j = 0; j < _fogPuff.Length; j++)
            {
                float a = t * .3f + j * 1.05f; _fogPuff[j].position = p[0] + new Vector3(Mathf.Cos(a) * 24, Mathf.Sin(a * 1.3f) * 12, Mathf.Sin(a) * 16); _fogPuff[j].rotation = camRot;
                _fogPuff[j].localScale = Vector3.one * (55 + 12 * Mathf.Sin(t * .7f + j));
            }
            // 冥约会: 骨影一股股涌向钟衍之的光幕
            var tgtB = p[3] + (p[1] - p[3]).normalized * 14f;
            for (int j = 0; j < _bone.Length; j++)
            {
                float u = Mathf.Repeat(t * .45f + j / (float)_bone.Length, 1f);
                var q = Vector3.Lerp(p[1], tgtB, u) + new Vector3(Mathf.Sin(u * 9 + j) * 6, Mathf.Sin(u * 5 + j * 2) * 8 - u * 6, Mathf.Cos(u * 7 + j) * 5);
                _bone[j].position = q; _bone[j].rotation = camRot; _bone[j].localScale = Vector3.one * (over ? 0 : 7f + 4f * Mathf.Sin(u * 3.14f));
            }
            // 修罗场: 每 2.6 秒一拳, 罡环炸开
            if (Mathf.Repeat(t, 2.6f) < Mathf.Repeat(t - Time.deltaTime, 2.6f)) _fistT = t;
            float fu = (t - _fistT) / .8f; var toD = (p[4] - p[2]).normalized;
            _fistRing.position = p[2] + toD * (8 + fu * 20); _fistRing.rotation = camRot; _fistRing.localScale = fu < 1 && !over ? Vector3.one * (12 + fu * 70) : Vector3.zero; SetC(_fistRingM, Hdr(Col[2], 3f * (1 - fu), 1 - fu));
            // 天衍阁: 光幕立在攻方一侧; 金线连着皇城的护国大阵(阵眼越少越细, 大阵破了就断)
            var dirA = ((p[0] + p[1] + p[2]) / 3f - p[3]).normalized;
            _screen.position = p[3] + dirA * 18f; _screen.rotation = Quaternion.LookRotation(dirA, Vector3.up);
            float eyesK = E.DomeOn ? E.EyesAlive / 3f : 0f;
            _screen.localScale = new Vector3(70 + 70 * eyesK, 90 + 90 * eyesK, 1); SetC(_screenM, new Color(1f * 1.6f, .82f * 1.6f, .4f * 1.6f, (.05f + .18f * eyesK) * (1 + .3f * Mathf.Sin(t * 3))));
            if (eyesK > 0) Stretch(_tether, U.V(new Vec3(CityPlan.DomeC.X, CityPlan.DomeH, CityPlan.DomeC.Z)), p[3], .6f + 2.2f * eyesK); else _tether.localScale = Vector3.zero;
            // 龙虎坛: 每 3.1 秒劈一道折线雷光
            if (Mathf.Repeat(t + 1.1f, 3.1f) < Mathf.Repeat(t + 1.1f - Time.deltaTime, 3.1f)) { _boltT = t; _boltTo = Random.Range(0, 3); }
            float bu = (t - _boltT) / .35f;
            if (bu < 1 && !over)
            {
                var a0 = p[4]; var a1 = p[_boltTo]; var prev = a0;
                for (int k = 0; k < _bolt.Length; k++)
                {
                    float f = (k + 1) / (float)_bolt.Length; var nx = Vector3.Lerp(a0, a1, f) + (k < _bolt.Length - 1 ? new Vector3(Mathf.Sin(_boltT * 17 + k) * 9, Mathf.Cos(_boltT * 13 + k) * 9, 0) : Vector3.zero);
                    Stretch(_bolt[k], prev, nx, 2.6f * (1 - bu)); prev = nx;
                }
            }
            else foreach (var b in _bolt) b.localScale = Vector3.zero;
            // 捉对交击: 每 2.3 秒换一对(攻方轮流对上守方), 闪白, 三秒后闷雷
            int pair = Mathf.FloorToInt(t / 2.3f);
            if (pair != _pair && !over) { _pair = pair; _pairA = pair % 3; _pairD = 3 + (pair / 3) % 2; _clashT = t; _rumbleT = t + 3f; }
            float cf = Mathf.Clamp01(1 - (t - _clashT) / .6f);
            _clash.position = Vector3.Lerp(p[_pairA], p[_pairD], .5f); _clash.rotation = camRot; _clash.localScale = Vector3.one * (cf * cf * 110f);
            SetC(_skyM, new Color(1f, .75f, .55f, .06f + cf * .25f));
            if (_rumbleT > 0 && t >= _rumbleT) { _rumbleT = -1; if (GameAudio.Instance != null) GameAudio.Instance.Play("wave", .18f); }
        }

        // ================================================================ 余波
        void Shocks(Sim sim, Evil5State E, Quaternion camRot)
        {
            float st = sim.Time;
            for (int i = 0; i < _mark.Length; i++)
            {
                var m = _mark[i]; bool show = i < E.ShockWarn.Count;
                m.Root.gameObject.SetActive(show); m.SrcFlash.gameObject.SetActive(show); m.Streak.gameObject.SetActive(false);
                if (!show) continue;
                var s = E.ShockWarn[i]; float u = Mathf.Clamp01(1 - s.WarnT / s.WarnMax); var c = ShockCol[s.Kind];
                var g = U.V(s.Pos) + Vector3.up * .25f; m.Root.position = g;
                float pulse = .6f + .4f * Mathf.Abs(Mathf.Sin(Time.time * (6 + u * 10)));
                bool line = s.Kind == 2;
                m.Ring.gameObject.SetActive(!line); m.Fill.gameObject.SetActive(!line); m.Band.gameObject.SetActive(line);
                if (!line)
                {
                    m.Ring.localScale = Vector3.one * s.R * 2.1f; SetC(m.RingM, Hdr(c, 3f * pulse, 1));
                    m.Fill.localScale = Vector3.one * s.R * 2f * u; SetC(m.FillM, Hdr(c, 1.6f, .25f + .35f * u));
                }
                else
                {
                    m.Root.rotation = Quaternion.LookRotation(U.V(s.Dir), Vector3.up);
                    m.Band.localRotation = Flat; m.Band.localScale = new Vector3(s.R * 2f, s.Len, 1); SetC(m.BandM, Hdr(c, .5f + .7f * pulse + .6f * u, .25f + .45f * u));
                }
                if (s.Absorbed) SetC(m.RingM, Hdr(new Color(1f, .85f, .4f), 2f * pulse, .6f));
                // 天上出处一亮
                var src = U.V(sim.Evil5SkyPos(s.Src, st)); var cam = Camera.main;
                m.SrcFlash.position = src; m.SrcFlash.rotation = camRot; m.SrcFlash.localScale = Vector3.one * (40 + 60 * u * pulse); SetC(m.FlashM, Hdr(c, 4f, .9f));
                // 最后 .4 秒: 一道光从远空砸下来(从出处方向的高空斜插到落点)
                if (s.WarnT < .4f)
                {
                    float k = 1 - s.WarnT / .4f; var top = g + (src - g).normalized * 160f; var head = Vector3.Lerp(top, g, k);
                    m.Streak.gameObject.SetActive(true); Stretch(m.Streak, top, head, s.Kind == 1 ? 2.4f : 1.4f); SetC(m.StreakM, Hdr(c, 4f, 1));
                }
            }
            // 落地: 冲击环 / 雷带 / 闪光
            for (int i = 0; i < _hit.Length; i++)
            {
                var h = _hit[i]; var f = E.ShockFx[i]; float age = st - f.T;
                if (f.T <= 0 || age > 1.2f || age < 0) { h.Ring.localScale = h.Flash.localScale = h.Band.localScale = Vector3.zero; continue; }
                var c = f.Absorbed ? new Color(1f, .85f, .4f) : ShockCol[f.Kind]; float u = age / 1.2f; var g = U.V(f.Pos) + Vector3.up * .4f;
                h.Flash.position = g + Vector3.up * 3f; h.Flash.rotation = camRot; h.Flash.localScale = Vector3.one * (f.Kind == 1 ? 26f : 16f) * (1 - u) * (1 - u); SetC(h.FlashM, Hdr(c, 5f, 1));
                if (f.Kind == 2 && !f.Absorbed)
                {
                    h.Ring.localScale = Vector3.zero; h.Band.position = g; h.Band.rotation = Quaternion.LookRotation(U.V(f.Dir), Vector3.up) * Flat;
                    h.Band.localScale = new Vector3(f.R * 2f * (1 + u), f.Len, 1); SetC(h.BandM, Hdr(c, 5f * (1 - u), 1 - u));
                }
                else
                {
                    h.Band.localScale = Vector3.zero; h.Ring.position = g; h.Ring.rotation = Flat; h.Ring.localScale = Vector3.one * f.R * 2f * (1 + u * 1.6f); SetC(h.RingM, Hdr(c, 4f * (1 - u), 1 - u));
                }
            }
            // 血雾
            for (int i = 0; i < 3; i++)
            {
                bool show = i < E.Fogs.Count;
                for (int k = 0; k < 5; k++)
                {
                    var q = _fog[i, k]; if (!show) { q.localScale = Vector3.zero; continue; }
                    var f = E.Fogs[i]; float a = Time.time * .4f + k * 1.26f; float life = Mathf.Clamp01(f.T / 1.2f) * Mathf.Clamp01((E5Sky.FOG_T - f.T) / .4f);
                    q.position = U.V(f.Pos) + new Vector3(Mathf.Cos(a) * f.R * .4f, 1.6f + k * .5f, Mathf.Sin(a) * f.R * .4f); q.rotation = camRot;
                    q.localScale = Vector3.one * f.R * (1.6f + .2f * Mathf.Sin(Time.time + k));
                    SetC(_fogM[i], new Color(.9f, .05f, .08f, .32f * life));
                }
            }
        }
    }
}
