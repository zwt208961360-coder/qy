using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 古修洞府·太虚正殿禁制特效(邪道第三章): 罩住正殿的金色半椭球光罩(逐顶点菲涅尔 + 缓慢上行的光带 + 经纬金纹)、
    /// 地面一圈缓转的金色符文环; 受击变亮 + 命中点涟漪, 破禁时光罩外扩淡出、金屑四溅。
    /// 另: 顾长风夺走遗宝后, 把场景里的「古修遗宝」挪到他头顶(死后落在尸身上方), 作为携宝提示。
    /// 持续性表现每帧读 Sim.Seal; 瞬时特效由 GameEvents(SealHit / SealBroken) 触发。懒创建, 挂在 GameApp 下。
    /// </summary>
    public class PalaceSealFx : MonoBehaviour
    {
        static PalaceSealFx _i;
        public static PalaceSealFx Get()
        {
            if (_i != null) return _i;
            var g = new GameObject("QY_PalaceSealFx");
            if (GameApp.I != null) g.transform.SetParent(GameApp.I.transform, false);
            _i = g.AddComponent<PalaceSealFx>(); _i.Build(); return _i;
        }

        static readonly Color Gold = new Color(1f, .72f, .22f), GoldHot = new Color(1f, .95f, .7f);
        const int Lon = 48, Lat = 16, RipN = 8;
        const float ShatterLife = 1.2f;

        class Rip { public LineRenderer Lr; public float T = -1, Life, S0, S1, A; }

        GameObject _root, _dome; Mesh _domeMesh; Material _domeM, _runeM, _ripM;
        Vector3[] _unit; Color[] _cols;
        Transform _ring; Mesh _ringMesh; LineRenderer _edge;
        readonly Rip[] _rips = new Rip[RipN]; int _ripNext;
        Sim _sim; bool _wasOn, _ringBuilt; float _shT = -1;
        Vector3 _c; float _rx = 1, _rz = 1, _h = 1;

        static PalaceSeal CurSeal { get { var a = GameApp.I; return a != null && a.Sim != null && a.Sim.FightKind == "evil_palace" ? a.Sim.Seal : null; } }
        Camera Cam { get { return Fx.Instance != null && Fx.Instance.Cam != null ? Fx.Instance.Cam : Camera.main; } }

        static void SetCol(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }
        static Color Hdr(Color c, float k, float a) { return new Color(c.r * k, c.g * k, c.b * k, a); }
        static void NoShadow(Renderer r) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }

        void Build()
        {
            _root = new GameObject("palaceSeal"); _root.transform.SetParent(transform, false);
            _domeM = Mats.Glow(Gold, 1f, false);
            _dome = new GameObject("dome"); _dome.transform.SetParent(_root.transform, false);
            _domeMesh = BuildDome(); _dome.AddComponent<MeshFilter>().sharedMesh = _domeMesh;
            var mr = _dome.AddComponent<MeshRenderer>(); mr.sharedMaterial = _domeM; NoShadow(mr);
            _runeM = Mats.Glow(Color.white, 1f, false); _runeM.mainTexture = FormationFx.RuneTex;
            var rg = new GameObject("runeRing"); rg.transform.SetParent(_root.transform, false); _ring = rg.transform;
            _ringMesh = new Mesh { name = "sealRing" }; rg.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
            var rr = rg.AddComponent<MeshRenderer>(); rr.sharedMaterial = _runeM; NoShadow(rr);
            var eg = new GameObject("edge"); eg.transform.SetParent(_root.transform, false);
            _edge = eg.AddComponent<LineRenderer>(); _ripM = Mats.Glow(Color.white, 1.6f, false);
            InitCircle(_edge, 120, .14f); _edge.sharedMaterial = _ripM;
            for (int i = 0; i < RipN; i++)
            {
                var g = new GameObject("ripple"); g.transform.SetParent(transform, false);
                var lr = g.AddComponent<LineRenderer>(); InitCircle(lr, 40, .18f); lr.sharedMaterial = _ripM;
                g.SetActive(false); _rips[i] = new Rip { Lr = lr };
            }
            _root.SetActive(false);
        }

        static void InitCircle(LineRenderer lr, int n, float w)
        {
            lr.useWorldSpace = false; lr.loop = true; lr.positionCount = n; lr.widthMultiplier = w; NoShadow(lr);
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; lr.SetPosition(i, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))); }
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
            var m = new Mesh { name = "sealDome" }; m.vertices = _unit; m.uv = uv; m.colors = _cols; m.triangles = tri; m.RecalculateNormals();
            m.bounds = new Bounds(new Vector3(0, .5f, 0), new Vector3(2.2f, 1.2f, 2.2f)); m.MarkDynamic(); return m;
        }

        /// <summary>单位环带(内半径 r0, 外半径 1), 用 transform 缩放成椭圆。</summary>
        static void FillRing(Mesh m, float r0)
        {
            int n = 120; var v = new Vector3[(n + 1) * 2]; var uv = new Vector2[v.Length]; var col = new Color[v.Length]; var tri = new int[n * 6];
            float tiles = 18;
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2 / n, c = Mathf.Cos(a), s = Mathf.Sin(a), u = tiles * i / n;
                v[i * 2] = new Vector3(c * r0, 0, s * r0); v[i * 2 + 1] = new Vector3(c, 0, s);
                uv[i * 2] = new Vector2(u, 0); uv[i * 2 + 1] = new Vector2(u, 1); col[i * 2] = col[i * 2 + 1] = Color.white;
                if (i < n) { int b = i * 2, t = i * 6; tri[t] = b; tri[t + 1] = b + 1; tri[t + 2] = b + 2; tri[t + 3] = b + 2; tri[t + 4] = b + 1; tri[t + 5] = b + 3; }
            }
            m.Clear(); m.vertices = v; m.uv = uv; m.colors = col; m.triangles = tri; m.RecalculateBounds();
        }

        // ================= 每帧 =================
        void LateUpdate()
        {
            var app = GameApp.I; var sim = app != null ? app.Sim : null;
            if (sim != _sim) { ResetAll(); _sim = sim; }
            float dt = Time.deltaTime, t = Time.time;
            UpdateRipples(dt);
            UpdateCarriedTreasure(sim);
            var S = CurSeal;
            if (S == null) { if (_root.activeSelf) _root.SetActive(false); _wasOn = false; _shT = -1; return; }

            _c = U.V(S.C); _rx = Mathf.Max(1f, S.RX); _rz = Mathf.Max(1f, S.RZ); _h = Mathf.Max(1f, S.H);
            if (_wasOn && !S.On) Shatter(S.C);      // 收不到事件时(网络客人等)用状态跳变兜底
            _wasOn = S.On;
            bool shattering = _shT >= 0;
            if (!S.On && !shattering) { if (_root.activeSelf) _root.SetActive(false); return; }
            if (!_root.activeSelf) _root.SetActive(true);
            if (!_ringBuilt) { FillRing(_ringMesh, .9f); _ringBuilt = true; }

            float flash = Mathf.Clamp01(S.HitFlash), pulse = 1 + .1f * Mathf.Sin(t * 1.3f), fade = 1, grow = 1;
            float hpK = S.MaxHp > 0 ? Mathf.Clamp01(S.Hp / S.MaxHp) : 1;
            if (shattering)
            {
                _shT += dt; float u = Mathf.Clamp01(_shT / ShatterLife);
                fade = (1 - u) * (1 - u); grow = 1 + .3f * (1 - (1 - u) * (1 - u)); flash = Mathf.Max(flash, 1 - u * 3);
                if (u >= 1) { _shT = -1; _root.SetActive(false); return; }
            }
            else fade = .55f + .45f * hpK;      // 耐久越低光罩越淡(并闪烁)
            if (!shattering && hpK < .3f) fade *= .75f + .25f * Mathf.Sin(t * 11f);

            // Z 轴翻转(Core +z → Unity -z)不影响对称的椭球
            _dome.transform.position = _c; _dome.transform.localScale = new Vector3(_rx * grow, _h * grow, _rz * grow);
            SetCol(_domeM, Hdr(Color.Lerp(Gold, GoldHot, flash), (1.0f + 1.6f * flash) * pulse, 1));
            UpdateDomeColors(t, fade, flash, grow);

            float gy = .22f, ringA = fade * (.7f + .3f * Mathf.Sin(t * 2f)) + .5f * flash;
            _ring.position = _c + new Vector3(0, gy, 0);
            float rs = shattering ? grow : 1; _ring.localScale = new Vector3((_rx + .2f) * rs, 1, (_rz + .2f) * rs);
            // 椭圆环旋转会变形: 只转贴图(UV 平移), 几何保持对齐
            _ring.rotation = Quaternion.identity; _runeM.mainTextureOffset = new Vector2(t * .05f, 0);
            SetCol(_runeM, Hdr(Color.Lerp(Gold, GoldHot, .3f + .5f * flash), 1.5f * pulse, Mathf.Clamp01(ringA)));
            _edge.transform.position = _c + new Vector3(0, gy + .04f, 0); _edge.transform.localScale = new Vector3(_rx * grow, 1, _rz * grow);
            _edge.startColor = _edge.endColor = new Color(1f, .85f, .4f, .75f * fade + .25f * flash);

            if (S.On && Fx.Instance != null && Random.value < dt * 5)
            {
                float a = Random.value * Mathf.PI * 2, el = Random.value * 1.2f;
                var q = new Vec3(S.C.X + Mathf.Cos(a) * Mathf.Cos(el) * S.RX, S.C.Y + Mathf.Sin(el) * S.H, S.C.Z + Mathf.Sin(a) * Mathf.Cos(el) * S.RZ);
                Fx.Instance.Burst(q, 0xffd060, 1, .5f, 1.4f, .45f);
            }
        }

        void UpdateDomeColors(float t, float fade, float flash, float grow)
        {
            var cam = Cam; Vector3 cp = cam != null ? cam.transform.position : _c + new Vector3(0, _h, -_rz * 3);
            float rx = _rx * grow, rz = _rz * grow, hs = _h * grow, band = Mathf.Repeat(t * .1f, 1.3f) - .15f;
            for (int k = 0; k < _unit.Length; k++)
            {
                var u = _unit[k]; var p = _c + new Vector3(u.x * rx, u.y * hs, u.z * rz);
                var n = new Vector3(u.x / rx, u.y / hs, u.z / rz); float nl = n.magnitude; if (nl > 1e-6f) n /= nl;
                var v = cp - p; float vl = v.magnitude; if (vl > 1e-6f) v /= vl;
                float f = 1 - Mathf.Abs(Vector3.Dot(n, v)); f = f * f * f;
                float b = Mathf.Max(0, 1 - Mathf.Abs(u.y - band) * 9f), baseGlow = Mathf.Max(0, 1 - u.y * 5f);
                // 经纬金纹: 每 6 条经线 / 每 4 条纬线一道亮线
                int i = k % (Lon + 1), j = k / (Lon + 1);
                float grid = (i % 6 == 0 ? .16f : 0) + (j % 4 == 0 && j > 0 ? .12f : 0);
                float a = (.04f + .4f * f + .15f * b + .2f * baseGlow + grid) * fade * (1 + 1.2f * flash);
                _cols[k] = new Color(1, 1, 1, Mathf.Clamp01(a));
            }
            _domeMesh.colors = _cols;
        }

        /// <summary>顾长风携宝: 遗宝悬在他头顶(死后悬在尸身上方)。未携宝时 PalaceDrift 每帧复位到祭台上方, 不必还原。</summary>
        void UpdateCarriedTreasure(Sim sim)
        {
            var tr = PalaceScene.Treasure; if (tr == null || sim == null || sim.FightKind != "evil_palace") return;
            var B = sim.PalaceBoss;
            if (!sim.PalaceBossHolds || B == null) return;
            if (B.Gone || sim.PalaceSeized) { if (tr.activeSelf) tr.SetActive(false); return; }
            if (!tr.activeSelf) tr.SetActive(true);
            tr.transform.position = U.V(B.Pos) + new Vector3(0, B.Dead ? 1.4f : 2.8f, 0) + new Vector3(0, Mathf.Sin(Time.time * 3f) * .12f, 0);
        }

        // ================= 瞬时 =================
        public void Hit(Vec3 at, float dmg)
        {
            var p = U.V(at); Vector3 nrm = Vector3.up;
            var S = CurSeal;
            if (S != null)
            {
                var c = U.V(S.C); float rx = Mathf.Max(1f, S.RX), rz = Mathf.Max(1f, S.RZ), h = Mathf.Max(1f, S.H);
                var d = p - c; var g = new Vector3(d.x / (rx * rx), d.y / (h * h), d.z / (rz * rz)); if (g.sqrMagnitude > 1e-10f) nrm = g.normalized;
            }
            float k = Mathf.Clamp(dmg / 120f, .5f, 2.5f);
            Ripple(p, nrm, .4f, 2.4f + 1.6f * k, .5f, .95f);
            if (Fx.Instance != null) Fx.Instance.Burst(at, 0xffd870, Mathf.Clamp(Mathf.RoundToInt(6 + dmg * .08f), 6, 30), 5f, .5f, .5f);
        }

        public void Shatter(Vec3 c)
        {
            if (_shT >= 0) return;
            var S = CurSeal;
            float rx = S != null ? Mathf.Max(1f, S.RX) : _rx, rz = S != null ? Mathf.Max(1f, S.RZ) : _rz, h = S != null ? Mathf.Max(1f, S.H) : _h;
            _shT = 0; if (_root != null && !_root.activeSelf) _root.SetActive(true);
            var cu = U.V(c); float r = Mathf.Max(rx, rz);
            Ripple(cu + new Vector3(0, .3f, 0), Vector3.up, r * .3f, r * 1.6f, .9f, 1f);
            Ripple(cu + new Vector3(0, .6f, 0), Vector3.up, r * .2f, r * 1.2f, .7f, .7f);
            var fx = Fx.Instance; if (fx == null) return;
            for (int i = 0; i < 16; i++)
            {
                float az = Random.value * Mathf.PI * 2, el = Random.value * Mathf.PI * .45f;
                var q = new Vec3(c.X + Mathf.Cos(az) * Mathf.Cos(el) * rx, c.Y + Mathf.Sin(el) * h, c.Z + Mathf.Sin(az) * Mathf.Cos(el) * rz);
                fx.Burst(q, i % 3 == 0 ? 0xfff0c0 : 0xffc040, 36, 9f, 1.1f, 1.3f);
            }
            fx.Burst(new Vec3(c.X, c.Y + h * .9f, c.Z), 0xffe8a0, 60, 14f, 1.2f, 1.6f);
        }

        void Ripple(Vector3 pos, Vector3 normal, float s0, float s1, float life, float alpha)
        {
            var x = _rips[_ripNext]; _ripNext = (_ripNext + 1) % RipN;
            if (x == null || x.Lr == null) return;
            x.T = 0; x.Life = life; x.S0 = s0; x.S1 = s1; x.A = alpha;
            var tr = x.Lr.transform; tr.position = pos; tr.rotation = Quaternion.FromToRotation(Vector3.up, normal); tr.localScale = new Vector3(s0, 1, s0);
            x.Lr.widthMultiplier = Mathf.Clamp(s1 * .05f, .15f, 1.2f);
            x.Lr.gameObject.SetActive(true);
        }

        void UpdateRipples(float dt)
        {
            for (int i = 0; i < RipN; i++)
            {
                var x = _rips[i]; if (x == null || x.Lr == null || x.T < 0) continue;      // 编辑器热重载后 Rip(非序列化)为空
                x.T += dt; if (x.T >= x.Life) { x.T = -1; x.Lr.gameObject.SetActive(false); continue; }
                float u = x.T / x.Life, e = 1 - (1 - u) * (1 - u), s = Mathf.Lerp(x.S0, x.S1, e);
                x.Lr.transform.localScale = new Vector3(s, 1, s);
                x.Lr.startColor = x.Lr.endColor = new Color(1f, .85f, .4f, x.A * (1 - u));
            }
        }

        void ResetAll()
        {
            _wasOn = false; _shT = -1;
            if (_root != null) _root.SetActive(false);
            for (int i = 0; i < RipN; i++) if (_rips[i] != null) { _rips[i].T = -1; _rips[i].Lr.gameObject.SetActive(false); }
        }

        void OnDestroy()
        {
            if (_i == this) _i = null;
            if (_domeMesh != null) Destroy(_domeMesh); if (_ringMesh != null) Destroy(_ringMesh);
            if (_domeM != null) Destroy(_domeM); if (_runeM != null) Destroy(_runeM); if (_ripM != null) Destroy(_ripM);
        }
    }
}
