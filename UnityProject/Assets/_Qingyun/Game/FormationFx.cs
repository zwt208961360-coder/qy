using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 血池大阵特效层: 罩在城中血池上的半透明血色穹顶(逐顶点菲涅尔边缘光 + 缓慢上行的光带)、地面两圈反向旋转的符文环、
    /// 受击时穹顶变亮 + 命中点涟漪, 阵破时穹顶急速外扩淡出、血色碎屑四溅、符文环消散。
    /// 持续性表现每帧读 Sim.Formation; 瞬时特效由 GameEvents(FormationHit / FormationBroken) 触发。
    /// 懒创建, 挂在 GameApp 下; Sim 更换(换场景/重来)或 Formation 为空时隐藏并复位。每个元素一份共享材质, 无阴影, 无逐帧分配。
    /// </summary>
    public class FormationFx : MonoBehaviour
    {
        static FormationFx _i;
        public static FormationFx Get()
        {
            if (_i != null) return _i;
            var g = new GameObject("QY_FormationFx");
            if (GameApp.I != null) g.transform.SetParent(GameApp.I.transform, false);
            _i = g.AddComponent<FormationFx>(); _i.Build(); return _i;
        }

        static readonly Color Blood = new Color(1f, .08f, .1f), BloodHot = new Color(1f, .3f, .22f);
        const int Lon = 40, Lat = 14, RipN = 10;
        const float ShatterLife = 1.1f;

        class Rip { public LineRenderer Lr; public float T = -1, Life, S0, S1, A; }

        GameObject _root, _dome; Mesh _domeMesh; Material _domeM, _runeM, _ripM;
        Vector3[] _unit; Color[] _cols;            // 单位半球顶点 / 逐帧顶点色(复用)
        Transform _ringOut, _ringIn; Mesh _ringOutMesh, _ringInMesh; LineRenderer _edge;
        readonly Rip[] _rips = new Rip[RipN]; int _ripNext;
        Sim _sim; bool _wasOn; float _shT = -1, _meshR = -1;
        Vector3 _c; float _r = 1, _h = 1;

        static BloodFormation CurFormation { get { var a = GameApp.I; return a != null && a.Sim != null ? a.Sim.Formation : null; } }
        Camera Cam { get { return Fx.Instance != null && Fx.Instance.Cam != null ? Fx.Instance.Cam : Camera.main; } }

        static void SetCol(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }
        static Color Hdr(Color c, float k, float a) { return new Color(c.r * k, c.g * k, c.b * k, a); }

        // ================= 构建 =================
        void Build()
        {
            _root = new GameObject("formation"); _root.transform.SetParent(transform, false);
            // 穹顶: 单位半球网格(Glow shader 为 Cull Off + 加色, 内外皆可见), 用 transform 缩放成 (R, H, R) 的椭球
            _domeM = Mats.Glow(Blood, 1f, false);
            _dome = new GameObject("dome"); _dome.transform.SetParent(_root.transform, false);
            _domeMesh = BuildDome(); _dome.AddComponent<MeshFilter>().sharedMesh = _domeMesh;
            var mr = _dome.AddComponent<MeshRenderer>(); mr.sharedMaterial = _domeM; NoShadow(mr);
            // 地面符文环(内外两圈共用一份材质)
            _runeM = Mats.Glow(Color.white, 1f, false); _runeM.mainTexture = RuneTex;
            _ringOut = RingObj("runeOuter", out _ringOutMesh); _ringIn = RingObj("runeInner", out _ringInMesh);
            // 阵界细线
            var eg = new GameObject("edge"); eg.transform.SetParent(_root.transform, false);
            _edge = eg.AddComponent<LineRenderer>(); _ripM = Mats.Glow(Color.white, 1.6f, false);
            InitCircle(_edge, 96, .12f); _edge.sharedMaterial = _ripM;
            // 命中涟漪池
            for (int i = 0; i < RipN; i++)
            {
                var g = new GameObject("ripple"); g.transform.SetParent(transform, false);
                var lr = g.AddComponent<LineRenderer>(); InitCircle(lr, 40, .18f); lr.sharedMaterial = _ripM;
                g.SetActive(false); _rips[i] = new Rip { Lr = lr };
            }
            _root.SetActive(false);
        }

        static void NoShadow(Renderer r) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }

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
            var m = new Mesh { name = "formationDome" }; m.vertices = _unit; m.uv = uv; m.colors = _cols; m.triangles = tri; m.RecalculateNormals();
            m.bounds = new Bounds(new Vector3(0, .5f, 0), new Vector3(2.2f, 1.2f, 2.2f)); m.MarkDynamic(); return m;
        }

        Transform RingObj(string name, out Mesh mesh)
        {
            var g = new GameObject(name); g.transform.SetParent(_root.transform, false);
            mesh = new Mesh { name = name }; g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = _runeM; NoShadow(r); return g.transform;
        }

        /// <summary>平铺在地上的环带(内半径 r0, 外半径 r1), U 沿圆周平铺符文贴图。</summary>
        static void FillRing(Mesh m, float r0, float r1)
        {
            int n = 96; var v = new Vector3[(n + 1) * 2]; var uv = new Vector2[v.Length]; var col = new Color[v.Length]; var tri = new int[n * 6];
            float tiles = Mathf.Max(2, Mathf.Round(2 * Mathf.PI * r1 / ((r1 - r0) * 8f)));
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2 / n, c = Mathf.Cos(a), s = Mathf.Sin(a), u = tiles * i / n;
                v[i * 2] = new Vector3(c * r0, 0, s * r0); v[i * 2 + 1] = new Vector3(c * r1, 0, s * r1);
                uv[i * 2] = new Vector2(u, 0); uv[i * 2 + 1] = new Vector2(u, 1); col[i * 2] = col[i * 2 + 1] = Color.white;
                if (i < n) { int b = i * 2, t = i * 6; tri[t] = b; tri[t + 1] = b + 1; tri[t + 2] = b + 2; tri[t + 3] = b + 2; tri[t + 4] = b + 1; tri[t + 5] = b + 3; }
            }
            m.Clear(); m.vertices = v; m.uv = uv; m.colors = col; m.triangles = tri; m.RecalculateBounds();
        }

        static Texture2D _rune;
        /// <summary>程序生成的符文带贴图: 上下两道边线 + 8 个伪随机笔画组成的"符字"。</summary>
        internal static Texture2D RuneTex
        {
            get
            {
                if (_rune != null) return _rune;
                const int W = 512, H = 64; var px = new Color32[W * H];
                var rnd = new System.Random(4242);
                System.Action<int, int, float> dot = (x, y, a) =>
                {
                    if (x < 0 || y < 0 || x >= W || y >= H) return; int k = y * W + x; byte b = (byte)Mathf.Clamp(a * 255, 0, 255);
                    if (b > px[k].a) px[k] = new Color32(255, 255, 255, b);
                };
                System.Action<float, float, float, float> line = (x0, y0, x1, y1) =>
                {
                    int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0))) * 2 + 1;
                    for (int i = 0; i <= steps; i++)
                    {
                        float u = (float)i / steps, x = Mathf.Lerp(x0, x1, u), y = Mathf.Lerp(y0, y1, u);
                        for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) dot(Mathf.RoundToInt(x) + dx, Mathf.RoundToInt(y) + dy, 1f - (dx * dx + dy * dy) / 9f);
                    }
                };
                for (int x = 0; x < W; x++) { for (int y = 2; y <= 5; y++) dot(x, y, 1); for (int y = H - 6; y <= H - 3; y++) dot(x, y, 1); dot(x, 1, .4f); dot(x, 6, .4f); dot(x, H - 2, .4f); dot(x, H - 7, .4f); }
                for (int g = 0; g < 8; g++)
                {
                    float cx = g * 64 + 32, top = 14, bot = H - 14;
                    line(cx - 4, top, cx + 4, top);                       // 起笔横
                    int strokes = 3 + rnd.Next(3);
                    for (int s = 0; s < strokes; s++)
                    {
                        float x0 = cx + rnd.Next(-16, 17), y0 = rnd.Next((int)top, (int)bot), kind = rnd.Next(4);
                        if (kind == 0) line(x0 - 12, y0, x0 + 12, y0);
                        else if (kind == 1) line(x0, top, x0, bot);
                        else if (kind == 2) line(x0 - 10, y0 - 10, x0 + 10, y0 + 10);
                        else { line(x0 - 9, y0, x0, y0 - 9); line(x0, y0 - 9, x0 + 9, y0); }
                    }
                    for (int d = -1; d <= 1; d++) dot((g + 1) * 64 + d, H / 2, 1); // 字间小点
                }
                _rune = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "formationRunes", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                _rune.wrapModeV = TextureWrapMode.Clamp; _rune.SetPixels32(px); _rune.Apply(true, true);
                return _rune;
            }
        }

        // ================= 每帧 =================
        void LateUpdate()
        {
            var app = GameApp.I; var sim = app != null ? app.Sim : null;
            if (sim != _sim) { ResetAll(); _sim = sim; }
            float dt = Time.deltaTime, t = Time.time;
            UpdateRipples(dt);
            var F = sim != null ? sim.Formation : null;
            if (F == null) { if (_root.activeSelf) _root.SetActive(false); _wasOn = false; _shT = -1; return; }

            _c = U.V(F.C); _r = Mathf.Max(1f, F.R); _h = Mathf.Max(1f, F.H > 0 ? F.H : F.R * .75f);
            if (_wasOn && !F.On) Shatter(F.C);     // 网络客人等收不到事件时, 用状态跳变兜底
            _wasOn = F.On;
            bool shattering = _shT >= 0;
            if (!F.On && !shattering) { if (_root.activeSelf) _root.SetActive(false); return; }
            if (!_root.activeSelf) _root.SetActive(true);
            if (_meshR != _r) { FillRing(_ringOutMesh, _r - 2.4f, _r); FillRing(_ringInMesh, _r * .55f - 1.1f, _r * .55f); _meshR = _r; }

            float flash = Mathf.Clamp01(F.HitFlash), pulse = 1 + .12f * Mathf.Sin(t * 1.6f), fade = 1, grow = 1;
            if (shattering)
            {
                _shT += dt; float u = Mathf.Clamp01(_shT / ShatterLife);
                fade = (1 - u) * (1 - u); grow = 1 + .35f * (1 - (1 - u) * (1 - u)); flash = Mathf.Max(flash, 1 - u * 3);
                if (u >= 1) { _shT = -1; _root.SetActive(false); return; }
            }

            // —— 穹顶 ——
            _dome.transform.position = _c; _dome.transform.localScale = new Vector3(_r * grow, _h * grow, _r * grow);
            SetCol(_domeM, Hdr(Color.Lerp(Blood, BloodHot, flash), (1.1f + 1.8f * flash) * pulse, 1));
            UpdateDomeColors(t, fade, flash, grow);

            // —— 符文环 + 阵界 ——
            float gy = .24f, ringA = fade * (.75f + .25f * Mathf.Sin(t * 2.3f)) + .6f * flash;
            _ringOut.position = _c + new Vector3(0, gy, 0); _ringOut.rotation = Quaternion.Euler(0, t * 9f, 0); _ringOut.localScale = Vector3.one * (shattering ? grow : 1);
            _ringIn.position = _c + new Vector3(0, .64f, 0);      // 内环压在血池池面(≈.58)之上 _ringIn.rotation = Quaternion.Euler(0, -t * 15f, 0); _ringIn.localScale = _ringOut.localScale;
            SetCol(_runeM, Hdr(Color.Lerp(Blood, BloodHot, .35f + .5f * flash), 1.6f * pulse, Mathf.Clamp01(ringA)));
            _edge.transform.position = _c + new Vector3(0, gy + .04f, 0); _edge.transform.localScale = new Vector3(_r * grow, 1, _r * grow);
            _edge.startColor = _edge.endColor = new Color(1f, .2f, .18f, .7f * fade + .3f * flash);

            // —— 阵内缓缓上浮的血色微光(稀疏, 走共享粒子池) ——
            if (F.On && Fx.Instance != null && Random.value < dt * 6)
            {
                var p = Random.insideUnitCircle * _r * .9f;
                Fx.Instance.Burst(F.C + new Vec3(p.x, .5f + Random.value * _h * .4f, p.y), 0xc0101a, 1, .6f, 1.6f, .5f);
            }
        }

        /// <summary>逐顶点菲涅尔: 视线掠过的边缘亮、正对处几乎透明; 叠加底部光晕与缓慢上行的光带。</summary>
        void UpdateDomeColors(float t, float fade, float flash, float grow)
        {
            var cam = Cam; Vector3 cp = cam != null ? cam.transform.position : _c + new Vector3(0, _h, -_r * 3);
            float rs = _r * grow, hs = _h * grow, band = Mathf.Repeat(t * .12f, 1.3f) - .15f;
            for (int k = 0; k < _unit.Length; k++)
            {
                var u = _unit[k]; var p = _c + new Vector3(u.x * rs, u.y * hs, u.z * rs);
                var n = new Vector3(u.x / rs, u.y / hs, u.z / rs); float nl = n.magnitude; if (nl > 1e-6f) n /= nl;
                var v = cp - p; float vl = v.magnitude; if (vl > 1e-6f) v /= vl;
                float f = 1 - Mathf.Abs(Vector3.Dot(n, v)); f = f * f * f;
                float b = Mathf.Max(0, 1 - Mathf.Abs(u.y - band) * 9f), baseGlow = Mathf.Max(0, 1 - u.y * 5f);
                float a = (.035f + .42f * f + .16f * b + .22f * baseGlow) * fade * (1 + 1.2f * flash);
                _cols[k] = new Color(1, 1, 1, Mathf.Clamp01(a));
            }
            _domeMesh.colors = _cols;
        }

        // ================= 瞬时 =================
        /// <summary>大阵受击: 命中点一圈贴着穹面外扩的涟漪 + 血色火星。</summary>
        public void Hit(Vec3 at, float dmg)
        {
            var p = U.V(at); Vector3 nrm = Vector3.up;
            var F = CurFormation;
            if (F != null)
            {
                var c = U.V(F.C); float r = Mathf.Max(1f, F.R), h = Mathf.Max(1f, F.H > 0 ? F.H : F.R * .75f);
                var d = p - c; var g = new Vector3(d.x / (r * r), d.y / (h * h), d.z / (r * r)); if (g.sqrMagnitude > 1e-10f) nrm = g.normalized;
            }
            float k = Mathf.Clamp(dmg / 40f, .5f, 2.5f);
            Ripple(p, nrm, .4f, 2.2f + 1.6f * k, .45f, .95f);
            if (Fx.Instance != null) Fx.Instance.Burst(at, 0xff3040, Mathf.Clamp(Mathf.RoundToInt(6 + dmg * .25f), 6, 30), 5f, .5f, .5f);
        }

        /// <summary>阵破: 穹顶急速外扩淡出、血色碎屑四溅、地面冲击环。可重复调用(只生效一次)。</summary>
        public void Shatter(Vec3 c)
        {
            if (_shT >= 0) return;
            var F = CurFormation;
            float r = F != null ? Mathf.Max(1f, F.R) : _r, h = F != null ? Mathf.Max(1f, F.H > 0 ? F.H : F.R * .75f) : _h;
            _shT = 0; if (_root != null && !_root.activeSelf) _root.SetActive(true);
            var cu = U.V(c);
            Ripple(cu + new Vector3(0, .3f, 0), Vector3.up, r * .3f, r * 1.7f, .9f, 1f);
            Ripple(cu + new Vector3(0, .6f, 0), Vector3.up, r * .2f, r * 1.25f, .7f, .7f);
            var fx = Fx.Instance; if (fx == null) return;
            for (int i = 0; i < 14; i++)
            {
                float az = Random.value * Mathf.PI * 2, el = Random.value * Mathf.PI * .45f;
                var q = new Vec3(c.X + Mathf.Cos(az) * Mathf.Cos(el) * r, c.Y + Mathf.Sin(el) * h, c.Z + Mathf.Sin(az) * Mathf.Cos(el) * r);
                fx.Burst(q, i % 3 == 0 ? 0x5a0010 : 0xff2a38, 40, 9f, 1.1f, 1.4f);
            }
            fx.Burst(new Vec3(c.X, c.Y + h * .9f, c.Z), 0xff6050, 60, 14f, 1.2f, 1.6f);
        }

        void Ripple(Vector3 pos, Vector3 normal, float s0, float s1, float life, float alpha)
        {
            var x = _rips[_ripNext]; _ripNext = (_ripNext + 1) % RipN; if (x == null || x.Lr == null) return;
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
                x.Lr.startColor = x.Lr.endColor = new Color(1f, .22f, .2f, x.A * (1 - u));
            }
        }

        void ResetAll()
        {
            _wasOn = false; _shT = -1; _meshR = -1;
            if (_root != null) _root.SetActive(false);
            for (int i = 0; i < RipN; i++) if (_rips[i] != null) { _rips[i].T = -1; _rips[i].Lr.gameObject.SetActive(false); }
        }

        void OnDestroy()
        {
            if (_i == this) _i = null;
            if (_domeMesh != null) Destroy(_domeMesh); if (_ringOutMesh != null) Destroy(_ringOutMesh); if (_ringInMesh != null) Destroy(_ringInMesh);
            if (_domeM != null) Destroy(_domeM); if (_runeM != null) Destroy(_runeM); if (_ripM != null) Destroy(_ripM);
        }
    }
}
