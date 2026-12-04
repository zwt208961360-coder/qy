using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 邪道第二章·灵光寺「金刚护寺阵」特效(Sim.EvilTemple.cs): 罩住大雄宝殿的金色半球(逐顶点菲涅尔 + 上行光带 + 经纬金纹, 亮度随剩余灯塔),
    /// 三座护法灯塔塔顶的灯焰与连向阵顶的金色灯链、地面金光震范围圈(蓄势时收紧变亮, 震时一圈金浪外扩)、挡下法宝的涟漪、阵破时外扩淡出 + 金屑;
    /// 五分钟到点: 北面天上一道金色光柱落向大殿(照夜尊者降临), 地上亮起一圈红色"逃离界"(离寺 EscapeR 米)。
    /// 全部每帧读 Sim 状态(无事件), 懒创建, 挂在 GameApp 下。
    /// </summary>
    public class TempleWardFx : MonoBehaviour
    {
        static TempleWardFx _i;
        public static TempleWardFx Get()
        {
            if (_i != null) return _i;
            var g = new GameObject("QY_TempleWardFx");
            if (GameApp.I != null) g.transform.SetParent(GameApp.I.transform, false);
            _i = g.AddComponent<TempleWardFx>(); _i.Build(); return _i;
        }

        static readonly Color Gold = new Color(1f, .74f, .28f), GoldHot = new Color(1f, .96f, .75f), EscRed = new Color(1f, .25f, .2f);
        const int Lon = 48, Lat = 14, RipN = 8, NodeN = 3;
        const float ShatterLife = 1.3f;

        class Rip { public LineRenderer Lr; public float T = -1, Life, S0, S1, A; }
        class Node { public Transform Flame; public Material FlameM; public LineRenderer Chain; public bool Down; }

        GameObject _root, _dome; Mesh _domeMesh; Material _domeM, _lineM, _flameM, _pillarM;
        Vector3[] _unit; Color[] _cols;
        LineRenderer _edge, _pulseRing, _wave, _escRing;
        Transform _pillar;
        readonly Rip[] _rips = new Rip[RipN]; int _ripNext;
        readonly Node[] _nodes = new Node[NodeN];
        Sim _sim; TempleWard _ward; bool _wasOn; float _shT = -1, _waveT = -1, _lastPulseT = -99, _pillarT = -1; int _hitSeq;

        static Sim CurSim { get { var a = GameApp.I; return a != null && a.Sim != null && a.Sim.FightKind == "evil_temple" ? a.Sim : null; } }
        Camera Cam { get { return Fx.Instance != null && Fx.Instance.Cam != null ? Fx.Instance.Cam : Camera.main; } }

        static void SetCol(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }
        static Color Hdr(Color c, float k, float a) { return new Color(c.r * k, c.g * k, c.b * k, a); }
        static void NoShadow(Renderer r) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }

        LineRenderer NewLine(string name, Transform parent, int n, float w, bool loop)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            var lr = g.AddComponent<LineRenderer>(); lr.sharedMaterial = _lineM; NoShadow(lr);
            lr.positionCount = n; lr.widthMultiplier = w; lr.loop = loop; lr.useWorldSpace = !loop;
            if (loop) for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; lr.SetPosition(i, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))); }
            return lr;
        }

        void Build()
        {
            _root = new GameObject("templeWard"); _root.transform.SetParent(transform, false);
            _domeM = Mats.Glow(Gold, 1f, false); _lineM = Mats.Glow(Color.white, 1.6f, false); _flameM = Mats.Glow(new Color(1f, .7f, .3f), 2.2f, true); _pillarM = Mats.Glow(GoldHot, 1.6f, true);
            _dome = new GameObject("dome"); _dome.transform.SetParent(_root.transform, false);
            _domeMesh = BuildDome(); _dome.AddComponent<MeshFilter>().sharedMesh = _domeMesh;
            var mr = _dome.AddComponent<MeshRenderer>(); mr.sharedMaterial = _domeM; NoShadow(mr);
            _edge = NewLine("edge", _root.transform, 120, .16f, true);
            _pulseRing = NewLine("pulseRing", _root.transform, 140, .22f, true);
            _wave = NewLine("pulseWave", transform, 140, .6f, true); _wave.gameObject.SetActive(false);
            _escRing = NewLine("escapeRing", transform, 200, .9f, true); _escRing.gameObject.SetActive(false);
            for (int i = 0; i < NodeN; i++)
            {
                var n = new Node();
                var f = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(f.GetComponent<UnityEngine.Collider>()); f.name = "nodeFlame"; f.transform.SetParent(_root.transform, false);
                n.FlameM = new Material(_flameM); var fr = f.GetComponent<MeshRenderer>(); fr.sharedMaterial = n.FlameM; NoShadow(fr); n.Flame = f.transform;
                n.Chain = NewLine("nodeChain", _root.transform, 12, .12f, false);
                _nodes[i] = n;
            }
            var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(p.GetComponent<UnityEngine.Collider>()); p.name = "elderPillar"; p.transform.SetParent(transform, false);
            var pr = p.GetComponent<MeshRenderer>(); pr.sharedMaterial = _pillarM; NoShadow(pr); _pillar = p.transform; p.SetActive(false);
            for (int i = 0; i < RipN; i++)
            {
                var lr = NewLine("ripple", transform, 40, .18f, true); lr.gameObject.SetActive(false); _rips[i] = new Rip { Lr = lr };
            }
            _root.SetActive(false);
        }

        Mesh BuildDome()
        {
            int nv = (Lon + 1) * (Lat + 1); _unit = new Vector3[nv]; _cols = new Color[nv]; var uv = new Vector2[nv];
            for (int j = 0; j <= Lat; j++)
            {
                float el = j * Mathf.PI * .5f / Lat, cy = Mathf.Cos(el), sy = Mathf.Sin(el);
                for (int i = 0; i <= Lon; i++)
                {
                    float az = i * Mathf.PI * 2 / Lon; int k = j * (Lon + 1) + i;
                    _unit[k] = new Vector3(Mathf.Cos(az) * cy, sy, Mathf.Sin(az) * cy); uv[k] = new Vector2((float)i / Lon, (float)j / Lat); _cols[k] = Color.clear;
                }
            }
            var tri = new int[Lon * Lat * 6]; int t = 0;
            for (int j = 0; j < Lat; j++) for (int i = 0; i < Lon; i++)
                {
                    int a = j * (Lon + 1) + i, b = a + 1, c = a + Lon + 1, d = c + 1;
                    tri[t++] = a; tri[t++] = c; tri[t++] = b; tri[t++] = b; tri[t++] = c; tri[t++] = d;
                }
            var m = new Mesh { name = "templeWardDome" }; m.vertices = _unit; m.uv = uv; m.colors = _cols; m.triangles = tri; m.RecalculateNormals();
            m.bounds = new Bounds(new Vector3(0, .5f, 0), new Vector3(2.2f, 1.2f, 2.2f)); m.MarkDynamic(); return m;
        }

        // ================= 每帧 =================
        void LateUpdate()
        {
            var app = GameApp.I; var any = app != null ? app.Sim : null;
            if (any != _sim) { ResetAll(); _sim = any; }
            float dt = Time.deltaTime, t = Time.time;
            UpdateRipples(dt);
            var sim = CurSim;
            UpdateElder(sim, dt, t);
            var W = sim != null ? sim.Ward : null;
            if (W != _ward)      // 重开一局: 新阵
            {
                _ward = W; _shT = -1; _waveT = -1; _wasOn = W != null && W.On; _hitSeq = W != null ? W.HitSeq : 0; _lastPulseT = W != null ? W.LastPulseT : -99;
                for (int i = 0; i < NodeN; i++) if (_nodes[i] != null) _nodes[i].Down = false;
            }
            if (W == null) { if (_root.activeSelf) _root.SetActive(false); _wasOn = false; _shT = -1; _wave.gameObject.SetActive(false); return; }

            if (_wasOn && !W.On) Shatter(W);
            _wasOn = W.On;
            if (W.HitSeq != _hitSeq) { _hitSeq = W.HitSeq; Hit(W, W.LastHit); }
            if (W.LastPulseT != _lastPulseT) { if (W.On) _waveT = 0; _lastPulseT = W.LastPulseT; }
            UpdateWave(W, dt);

            bool shattering = _shT >= 0;
            if (!W.On && !shattering) { if (_root.activeSelf) _root.SetActive(false); return; }
            if (!_root.activeSelf) _root.SetActive(true);

            var c = U.V(W.C); float R = Mathf.Max(1, W.R), H = Mathf.Max(1, W.H);
            float flash = Mathf.Clamp01(W.HitFlash), power = W.Power, pulse = 1 + .1f * Mathf.Sin(t * 1.3f), fade = 1, grow = 1;
            float charge = W.On && W.PulseWarn ? Mathf.Clamp01(1 - W.PulseIn / Mathf.Max(.1f, TempleTune.PulseWarn)) : 0;
            if (shattering)
            {
                _shT += dt; float u = Mathf.Clamp01(_shT / ShatterLife);
                fade = (1 - u) * (1 - u); grow = 1 + .35f * (1 - (1 - u) * (1 - u)); flash = Mathf.Max(flash, 1 - u * 3);
                if (u >= 1) { _shT = -1; _root.SetActive(false); return; }
            }
            else fade = .45f + .55f * power;      // 灯塔越少金光越淡
            if (!shattering && power < .4f) fade *= .8f + .2f * Mathf.Sin(t * 9f);
            flash = Mathf.Max(flash, charge * (.6f + .4f * Mathf.Sin(t * 30f)));

            _dome.transform.position = c; _dome.transform.localScale = new Vector3(R * grow, H * grow, R * grow);
            SetCol(_domeM, Hdr(Color.Lerp(Gold, GoldHot, flash), (1f + 1.4f * flash) * pulse, 1));
            UpdateDomeColors(c, R * grow, H * grow, t, fade, flash);

            _edge.transform.position = c + new Vector3(0, .25f, 0); _edge.transform.localScale = new Vector3(R * grow, 1, R * grow);
            _edge.startColor = _edge.endColor = new Color(1f, .85f, .45f, .7f * fade + .3f * flash);
            // 金光震范围圈: 平时淡淡一圈, 蓄势时由外向内收紧变亮
            float pr = W.R + TempleTune.PulsePad;
            bool showRing = W.On && !shattering;
            _pulseRing.gameObject.SetActive(showRing);
            if (showRing)
            {
                float rr = Mathf.Lerp(pr, pr - 2.5f, charge);
                _pulseRing.transform.position = c + new Vector3(0, .3f, 0); _pulseRing.transform.localScale = new Vector3(rr, 1, rr);
                _pulseRing.widthMultiplier = .18f + .4f * charge;
                _pulseRing.startColor = _pulseRing.endColor = new Color(1f, .8f, .35f, .18f + .6f * charge * (.6f + .4f * Mathf.Sin(t * 24f)));
            }
            UpdateNodes(W, c, H, t, shattering);

            if (W.On && Fx.Instance != null && Random.value < dt * 4)
            {
                float a = Random.value * Mathf.PI * 2, el = Random.value * 1.2f;
                var q = new Vec3(W.C.X + Mathf.Cos(a) * Mathf.Cos(el) * W.R, W.C.Y + Mathf.Sin(el) * W.H, W.C.Z + Mathf.Sin(a) * Mathf.Cos(el) * W.R);
                Fx.Instance.Burst(q, 0xffd060, 1, .5f, 1.4f, .45f);
            }
        }

        void UpdateDomeColors(Vector3 c, float rx, float hs, float t, float fade, float flash)
        {
            var cam = Cam; Vector3 cp = cam != null ? cam.transform.position : c + new Vector3(0, hs, -rx * 3);
            float band = Mathf.Repeat(t * .12f, 1.3f) - .15f;
            for (int k = 0; k < _unit.Length; k++)
            {
                var u = _unit[k]; var p = c + new Vector3(u.x * rx, u.y * hs, u.z * rx);
                var n = new Vector3(u.x / rx, u.y / hs, u.z / rx); float nl = n.magnitude; if (nl > 1e-6f) n /= nl;
                var v = cp - p; float vl = v.magnitude; if (vl > 1e-6f) v /= vl;
                float f = 1 - Mathf.Abs(Vector3.Dot(n, v)); f = f * f * f;
                float b = Mathf.Max(0, 1 - Mathf.Abs(u.y - band) * 9f), baseGlow = Mathf.Max(0, 1 - u.y * 5f);
                int i = k % (Lon + 1), j = k / (Lon + 1);
                float grid = (i % 4 == 0 ? .14f : 0) + (j % 3 == 0 && j > 0 ? .1f : 0);      // 卍字格般的金纹
                float a = (.035f + .4f * f + .15f * b + .22f * baseGlow + grid) * fade * (1 + 1.2f * flash);
                _cols[k] = new Color(1, 1, 1, Mathf.Clamp01(a));
            }
            _domeMesh.colors = _cols;
        }

        /// <summary>护法灯塔: 塔顶一团灯焰(朝镜头的光片) + 一条从塔顶弯向阵顶的金色灯链; 塔毁则熄。</summary>
        void UpdateNodes(TempleWard W, Vector3 c, float H, float t, bool shattering)
        {
            var cam = Cam; var apex = c + new Vector3(0, H, 0);
            for (int i = 0; i < NodeN; i++)
            {
                var n = _nodes[i]; if (n == null) continue;
                bool alive = i < W.Nodes.Count && W.Nodes[i].State != StructState.Destroyed && W.On && !shattering;
                if (i < W.Nodes.Count && !n.Down && W.Nodes[i].State == StructState.Destroyed)
                {
                    n.Down = true; var s0 = W.Nodes[i];
                    if (Fx.Instance != null) Fx.Instance.Burst(new Vec3(s0.X, s0.H + .5f, s0.Z), 0xffd060, 50, 9f, 1.1f, 1.2f);
                }
                n.Flame.gameObject.SetActive(alive); n.Chain.gameObject.SetActive(alive);
                if (!alive) continue;
                var s = W.Nodes[i]; var top = U.V(new Vec3(s.X, s.H + .7f, s.Z));
                float hpK = s.MaxHp > 0 ? Mathf.Clamp01(s.Hp / s.MaxHp) : 1, fl = .8f + .2f * Mathf.Sin(t * 13f + i * 2f) + .1f * Mathf.Sin(t * 31f + i);
                n.Flame.position = top; if (cam != null) n.Flame.rotation = Quaternion.LookRotation(n.Flame.position - cam.transform.position);
                float sz = (1.6f + .8f * hpK) * fl; n.Flame.localScale = new Vector3(sz, sz * 1.3f, 1);
                SetCol(n.FlameM, Hdr(Color.Lerp(new Color(1f, .45f, .2f), new Color(1f, .8f, .4f), hpK), 2f * fl, 1));
                // 灯链: 塔顶 → 阵顶的弧线, 光点沿链上行
                int m = n.Chain.positionCount;
                for (int k = 0; k < m; k++)
                {
                    float u = k / (float)(m - 1); var p = Vector3.Lerp(top, apex, u); p.y += Mathf.Sin(u * Mathf.PI) * 4f;
                    n.Chain.SetPosition(k, p);
                }
                float flow = Mathf.Repeat(t * .8f + i * .33f, 1f);
                var grad = new Gradient();
                grad.SetKeys(new[] { new GradientColorKey(new Color(1f, .7f, .3f), 0), new GradientColorKey(GoldHot, Mathf.Clamp01(flow)), new GradientColorKey(new Color(1f, .8f, .4f), 1) },
                    new[] { new GradientAlphaKey(.75f * hpK + .2f, 0), new GradientAlphaKey(.95f, Mathf.Clamp01(flow)), new GradientAlphaKey(.35f, 1) });
                n.Chain.colorGradient = grad; n.Chain.widthMultiplier = .08f + .1f * hpK;
            }
        }

        void UpdateWave(TempleWard W, float dt)
        {
            if (_waveT < 0) { if (_wave.gameObject.activeSelf) _wave.gameObject.SetActive(false); return; }
            _waveT += dt; const float life = .7f; float u = Mathf.Clamp01(_waveT / life);
            if (u >= 1) { _waveT = -1; _wave.gameObject.SetActive(false); return; }
            if (!_wave.gameObject.activeSelf) _wave.gameObject.SetActive(true);
            float r0 = W.R * .9f, r1 = W.R + TempleTune.PulsePad + 1.5f, r = Mathf.Lerp(r0, r1, 1 - (1 - u) * (1 - u));
            _wave.transform.position = U.V(W.C) + new Vector3(0, .5f + u * 1.2f, 0); _wave.transform.localScale = new Vector3(r, 1, r);
            _wave.widthMultiplier = Mathf.Lerp(1.4f, .3f, u);
            _wave.startColor = _wave.endColor = new Color(1f, .9f, .55f, .95f * (1 - u));
        }

        /// <summary>五分钟到点: 北面天上落下一道金色光柱(照夜尊者降临), 地上一圈红色逃离界。</summary>
        void UpdateElder(Sim sim, float dt, float t)
        {
            int ph = sim != null ? sim.TempleElderPhase : 0;
            bool esc = ph > 0 && !sim.EvilFailed && sim.Mode == GameMode.Fight;
            _escRing.gameObject.SetActive(esc);
            if (esc)
            {
                float r = TempleTune.EscapeR; _escRing.transform.position = U.V(Sim.TempleEscapeC) + new Vector3(0, .4f, 0); _escRing.transform.localScale = new Vector3(r, 1, r);
                _escRing.startColor = _escRing.endColor = new Color(EscRed.r, EscRed.g, EscRed.b, .45f + .35f * Mathf.Abs(Mathf.Sin(t * 4f)));
            }
            if (ph == 1 && _pillarT < 0) _pillarT = 0;
            if (ph == 0) { _pillarT = -1; if (_pillar.gameObject.activeSelf) _pillar.gameObject.SetActive(false); return; }
            if (_pillarT < 0) return;
            _pillarT += dt;
            float inT = Mathf.Max(.5f, TempleTune.ElderInT), total = inT + 2f;
            if (_pillarT > total) { _pillarT = float.MaxValue; _pillar.gameObject.SetActive(false); return; }
            if (!_pillar.gameObject.activeSelf) _pillar.gameObject.SetActive(true);
            float grow = Mathf.Clamp01(_pillarT / inT), fadeOut = _pillarT > inT ? 1 - (_pillarT - inT) / 2f : 1;
            float h = 90f, w = Mathf.Lerp(.6f, 5f, grow) * (1 + .08f * Mathf.Sin(t * 20f));
            var foot = U.V(new Vec3(0, 0, -30));
            _pillar.position = foot + new Vector3(0, h * .5f + (1 - grow) * h * .6f, 0); _pillar.localScale = new Vector3(w, h * .5f, w);
            SetCol(_pillarM, Hdr(GoldHot, 1.4f + 1.6f * grow, .55f * fadeOut));
            if (Fx.Instance != null && Random.value < dt * 20 * fadeOut) Fx.Instance.Burst(new Vec3(Random.Range(-3f, 3f), Random.Range(2f, 30f), -30 + Random.Range(-3f, 3f)), 0xffe8a0, 2, 3f, 1f, .6f);
        }

        // ================= 瞬时 =================
        void Hit(TempleWard W, Vec3 at)
        {
            var p = U.V(at); var c = U.V(W.C); float k = W.R / Mathf.Max(1f, W.H);
            var d = p - c; var g = new Vector3(d.x, d.y * k * k, d.z); var nrm = g.sqrMagnitude > 1e-8f ? g.normalized : Vector3.up;
            Ripple(p, nrm, .4f, 3.2f, .55f, .95f);
            if (Fx.Instance != null) Fx.Instance.Burst(at, 0xffd870, 10, 5f, .5f, .5f);
        }

        void Shatter(TempleWard W)
        {
            if (_shT >= 0) return;
            _shT = 0; if (_root != null && !_root.activeSelf) _root.SetActive(true);
            var cu = U.V(W.C); float r = W.R;
            Ripple(cu + new Vector3(0, .3f, 0), Vector3.up, r * .3f, r * 1.7f, 1f, 1f);
            Ripple(cu + new Vector3(0, .6f, 0), Vector3.up, r * .2f, r * 1.3f, .8f, .7f);
            var fx = Fx.Instance; if (fx == null) return;
            for (int i = 0; i < 18; i++)
            {
                float az = Random.value * Mathf.PI * 2, el = Random.value * Mathf.PI * .45f;
                var q = new Vec3(W.C.X + Mathf.Cos(az) * Mathf.Cos(el) * W.R, W.C.Y + Mathf.Sin(el) * W.H, W.C.Z + Mathf.Sin(az) * Mathf.Cos(el) * W.R);
                fx.Burst(q, i % 3 == 0 ? 0xfff0c0 : 0xffc040, 36, 9f, 1.1f, 1.3f);
            }
            fx.Burst(new Vec3(W.C.X, W.C.Y + W.H * .9f, W.C.Z), 0xffe8a0, 70, 14f, 1.2f, 1.6f);
        }

        void Ripple(Vector3 pos, Vector3 normal, float s0, float s1, float life, float alpha)
        {
            var x = _rips[_ripNext]; _ripNext = (_ripNext + 1) % RipN;
            if (x == null || x.Lr == null) return;
            x.T = 0; x.Life = life; x.S0 = s0; x.S1 = s1; x.A = alpha;
            var tr = x.Lr.transform; tr.position = pos; tr.rotation = Quaternion.FromToRotation(Vector3.up, normal); tr.localScale = new Vector3(s0, 1, s0);
            x.Lr.widthMultiplier = Mathf.Clamp(s1 * .05f, .15f, 1.4f);
            x.Lr.gameObject.SetActive(true);
        }

        void UpdateRipples(float dt)
        {
            for (int i = 0; i < RipN; i++)
            {
                var x = _rips[i]; if (x == null || x.Lr == null || x.T < 0) continue;
                x.T += dt; if (x.T >= x.Life) { x.T = -1; x.Lr.gameObject.SetActive(false); continue; }
                float u = x.T / x.Life, e = 1 - (1 - u) * (1 - u), s = Mathf.Lerp(x.S0, x.S1, e);
                x.Lr.transform.localScale = new Vector3(s, 1, s);
                x.Lr.startColor = x.Lr.endColor = new Color(1f, .85f, .4f, x.A * (1 - u));
            }
        }

        void ResetAll()
        {
            _wasOn = false; _shT = -1; _waveT = -1; _lastPulseT = -99; _pillarT = -1; _hitSeq = 0;
            if (_root != null) _root.SetActive(false);
            if (_wave != null) _wave.gameObject.SetActive(false);
            if (_escRing != null) _escRing.gameObject.SetActive(false);
            if (_pillar != null) _pillar.gameObject.SetActive(false);
            for (int i = 0; i < NodeN; i++) if (_nodes[i] != null) _nodes[i].Down = false;
            for (int i = 0; i < RipN; i++) if (_rips[i] != null && _rips[i].Lr != null) { _rips[i].T = -1; _rips[i].Lr.gameObject.SetActive(false); }
        }

        void OnDestroy()
        {
            if (_i == this) _i = null;
            if (_domeMesh != null) Destroy(_domeMesh);
            foreach (var m in new[] { _domeM, _lineM, _flameM, _pillarM }) if (m != null) Destroy(m);
            foreach (var n in _nodes) if (n != null && n.FlameM != null) Destroy(n.FlameM);
        }
    }
}
