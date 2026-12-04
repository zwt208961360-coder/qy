using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 正道第五章 锁龙涧的动态外观(挂在场景根上): 飞舟青鸾号(过涧 / 被拽落 / 迫降)、锁龙阵罩(菲涅尔半球, 阵力明暗, 阵震前摇变红)、
    /// 五处阵眼(五行色阵柱 + 阵珠 + 光柱 + 地面阵纹, 受击闪光, 碎后崩塌)、阵链(未碎阵眼 → 船底)、过场镜头。
    /// 只读 Sim.Rescue, 不改模拟; 阵眼在 Sim 里是 Actor, 这里把它们的默认人形外观藏掉。
    /// </summary>
    public class RescueView : MonoBehaviour
    {
        RescueScene.Boat _boat;
        GameObject _domeGo; Mesh _domeMesh; Material _domeMat; Vector3[] _unit; Color[] _cols;
        const int Lon = 48, Lat = 16;
        sealed class EyeVis { public GameObject Pillar, Ruin, Beam, Ring; public Transform Orb; public Material Mat, BeamMat, RingMat, OrbMat; public Color C; public LineRenderer Chain; public bool WasBroken; public float BreakT = -99; }
        readonly EyeVis[] _eyes = new EyeVis[5];
        Transform _pulseRing; Material _pulseMat; float _pulseAt = -99, _lastPulse = -99;
        RescueState _lastR;

        void Start()
        {
            _boat = RescueScene.BuildBoat(transform);
            BuildDome();
            for (int i = 0; i < _eyes.Length; i++) _eyes[i] = BuildEye(i);
            _pulseMat = Mats.Glow(new Color(1f, .3f, .35f), 2f, false); _pulseMat.mainTexture = FormationFx.RuneTex;
            _pulseRing = RingObj("pulseRing", _pulseMat, 0, 1).transform; _pulseRing.gameObject.SetActive(false);
        }

        // ============================================================ 构建
        void BuildDome()
        {
            int nv = (Lon + 1) * (Lat + 1); _unit = new Vector3[nv]; _cols = new Color[nv]; var uv = new Vector2[nv];
            for (int j = 0; j <= Lat; j++)
            {
                float el = j * Mathf.PI * .5f / Lat, cy = Mathf.Cos(el), sy = Mathf.Sin(el);
                for (int i = 0; i <= Lon; i++) { float az = i * Mathf.PI * 2 / Lon; int k = j * (Lon + 1) + i; _unit[k] = new Vector3(Mathf.Cos(az) * cy, sy, Mathf.Sin(az) * cy); uv[k] = new Vector2(i * 6f / Lon, j * 2f / Lat); _cols[k] = Color.clear; }
            }
            var tri = new int[Lon * Lat * 6]; int t = 0;
            for (int j = 0; j < Lat; j++) for (int i = 0; i < Lon; i++) { int a = j * (Lon + 1) + i, b = a + 1, c = a + Lon + 1, d = c + 1; tri[t++] = a; tri[t++] = c; tri[t++] = b; tri[t++] = b; tri[t++] = c; tri[t++] = d; }
            _domeMesh = new Mesh { name = "lockDome" }; _domeMesh.vertices = _unit; _domeMesh.uv = uv; _domeMesh.colors = _cols; _domeMesh.triangles = tri; _domeMesh.RecalculateNormals();
            _domeMesh.bounds = new Bounds(new Vector3(0, .5f, 0), new Vector3(2.2f, 1.2f, 2.2f)); _domeMesh.MarkDynamic();
            _domeMat = Mats.Glow(new Color(.55f, .85f, 1f), 1f, false); _domeMat.mainTexture = FormationFx.RuneTex;
            _domeGo = new GameObject("lockDome"); _domeGo.transform.SetParent(transform, false); _domeGo.AddComponent<MeshFilter>().sharedMesh = _domeMesh;
            var r = _domeGo.AddComponent<MeshRenderer>(); r.sharedMaterial = _domeMat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            _domeGo.transform.localScale = Vector3.one * RT.DOME_R; _domeGo.SetActive(false);
        }

        static Mesh _pillarMesh, _ruinMesh;
        EyeVis BuildEye(int i)
        {
            var v = new EyeVis(); var e = SuolongGorge.EyePos[i]; float h = SuolongGorge.Height(e.X, e.Z); var at = U.V(new Vec3(e.X, h, e.Z));
            var c = U.Col(SuolongGorge.EyeColors[i]); v.C = c;
            var root = Prim.Empty("eye_" + SuolongGorge.EyeElems[i], transform).transform; root.position = at;
            if (_pillarMesh == null)
            {
                var k = new KitMesh();
                k.Prism(new Vector3(0, .5f, 0), 1.25f, 1.0f, 1f, 8, new Color(.3f, .29f, .3f));
                k.Prism(new Vector3(0, 1.5f, 0), .9f, .62f, 3.6f, 8, new Color(.52f, .5f, .5f));
                k.Prism(new Vector3(0, 5.1f, 0), .95f, 1.1f, .35f, 8, new Color(.3f, .29f, .3f));
                for (int s = 0; s < 4; s++) { float a = s * Mathf.PI / 2; k.Beam(new Vector3(Mathf.Cos(a) * .95f, 1.4f, Mathf.Sin(a) * .95f), new Vector3(Mathf.Cos(a) * .66f, 5.1f, Mathf.Sin(a) * .66f), .14f, .14f, new Color(.2f, .19f, .2f)); }
                var g0 = k.Build("pillarMesh", transform, TownKit.Body, TownKit.Warm); _pillarMesh = g0.GetComponent<MeshFilter>().sharedMesh; Destroy(g0);
                var k2 = new KitMesh(); var rnd = new System.Random(5);
                k2.Prism(new Vector3(0, .5f, 0), 1.25f, 1.0f, 1f, 8, new Color(.3f, .29f, .3f));
                k2.Prism(new Vector3(0, 1.5f, 0), .9f, .7f, 1.1f, 8, new Color(.45f, .43f, .43f));
                for (int s = 0; s < 7; s++) k2.Box(new Vector3((float)rnd.NextDouble() * 5 - 2.5f, .3f, (float)rnd.NextDouble() * 5 - 2.5f), new Vector3(.8f, .6f, 1.4f), new Color(.45f, .43f, .43f), Quaternion.Euler((float)rnd.NextDouble() * 30, (float)rnd.NextDouble() * 180, (float)rnd.NextDouble() * 30));
                var g1 = k2.Build("ruinMesh", transform, TownKit.Body, TownKit.Warm); _ruinMesh = g1.GetComponent<MeshFilter>().sharedMesh; Destroy(g1);
            }
            v.Mat = TownKit.Body;
            v.Pillar = Art.MeshObj("pillar", root, _pillarMesh, TownKit.Body, Vector3.zero, Vector3.one);
            v.Ruin = Art.MeshObj("ruin", root, _ruinMesh, TownKit.Body, Vector3.zero, Vector3.one); v.Ruin.SetActive(false);
            // 符纹带(阵柱上的五行色光纹)
            v.OrbMat = Mats.Glow(c, 2.2f);
            var band = Prim.Make(PrimitiveType.Cylinder, v.Pillar.transform, Mats.Glow(c, 1.3f, false), new Vector3(0, 3.2f, 0), new Vector3(1.62f, 1.1f, 1.62f), "runeBand");
            v.Orb = Prim.Make(PrimitiveType.Sphere, v.Pillar.transform, Mats.Toon(c, 0f, c * 1.6f, .8f), new Vector3(0, 6.4f, 0), Vector3.one * 1.3f, "orb").transform;
            var halo = Prim.Make(PrimitiveType.Quad, v.Orb, v.OrbMat, Vector3.zero, Vector3.one * 4.5f, "halo"); halo.AddComponent<Billboard>();
            // 光柱(冲上阵罩)
            v.BeamMat = Mats.Glow(c, 1.1f);
            v.Beam = Prim.Make(PrimitiveType.Cylinder, root, v.BeamMat, new Vector3(0, 40, 0), new Vector3(2.2f, 40, 2.2f), "beam");
            // 地面阵纹
            v.RingMat = Mats.Glow(c, 1.4f, false); v.RingMat.mainTexture = FormationFx.RuneTex;
            v.Ring = RingObj("rune", v.RingMat, 6.6f, 9.4f); v.Ring.transform.SetParent(root, false); v.Ring.transform.localPosition = new Vector3(0, .35f, 0);
            // 阵链(阵珠 → 船底)
            var cg = new GameObject("chain"); cg.transform.SetParent(transform, false);
            var lr = cg.AddComponent<LineRenderer>(); lr.positionCount = 12; lr.widthMultiplier = .35f; lr.useWorldSpace = true; lr.sharedMaterial = Mats.Glow(c, 2f, false); lr.textureMode = LineTextureMode.Tile;
            lr.shadowCastingMode = ShadowCastingMode.Off; lr.numCapVertices = 2; v.Chain = lr; cg.SetActive(false);
            return v;
        }

        GameObject RingObj(string name, Material m, float r0, float r1)
        {
            var g = new GameObject(name); g.transform.SetParent(transform, false);
            var mesh = new Mesh { name = name }; const int n = 64; var vs = new Vector3[(n + 1) * 2]; var uv = new Vector2[vs.Length]; var cs = new Color[vs.Length]; var tri = new int[n * 6];
            if (r1 <= 0) { r0 = .92f; r1 = 1f; }
            for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2 / n; vs[i * 2] = new Vector3(Mathf.Cos(a) * r0, 0, Mathf.Sin(a) * r0); vs[i * 2 + 1] = new Vector3(Mathf.Cos(a) * r1, 0, Mathf.Sin(a) * r1); uv[i * 2] = new Vector2(i * 8f / n, 0); uv[i * 2 + 1] = new Vector2(i * 8f / n, 1); cs[i * 2] = cs[i * 2 + 1] = Color.white; }
            for (int i = 0; i < n; i++) { int a = i * 2; tri[i * 6] = a; tri[i * 6 + 1] = a + 1; tri[i * 6 + 2] = a + 2; tri[i * 6 + 3] = a + 1; tri[i * 6 + 4] = a + 3; tri[i * 6 + 5] = a + 2; }
            mesh.vertices = vs; mesh.uv = uv; mesh.colors = cs; mesh.triangles = tri; mesh.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            return g;
        }

        static void SetCol(Material m, Color c) { if (m == null) return; if (m.HasProperty("_Color")) m.SetColor("_Color", c); if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); }
        static Color Hdr(Color c, float k, float a = 1) => new Color(c.r * k, c.g * k, c.b * k, a);

        // ============================================================ 每帧
        void LateUpdate()
        {
            var app = GameApp.I; if (app == null || app.Sim == null || _boat == null) return;
            var sim = app.Sim; var R = sim.Rescue; bool on = sim.Env is GorgeEnv;
            if (!on) return;
            if (R != _lastR) { _lastR = R; foreach (var v in _eyes) { v.WasBroken = false; v.BreakT = -99; } }
            if (R != null && app.World != null) foreach (var kv in app.World.Actors) if (sim.IsRescueEye(kv.Key) && kv.Value.Root != null && kv.Value.Root.activeSelf) kv.Value.Root.SetActive(false);
            float t = Time.time, dt = Mathf.Min(Time.deltaTime, .1f);
            float u = R != null ? R.BoatU : 2f;
            Boat(u, t);
            bool fight = R != null && !R.Voyage;
            float power = R != null && !R.Voyage ? R.Power : (u > 1 ? 1 : 0);
            Dome(app, sim, R, u, power, t);
            Eyes(sim, R, u, t);
            Pulse(R, t);
            Cine(app, sim, R, u, t);
        }

        void Boat(float u, float t)
        {
            SuolongGorge.BoatPose(u, out var p, out float yaw, out float pitch, out float roll);
            bool flying = u < 1.98f;
            float bob = flying ? Mathf.Sin(t * .9f) * .25f : 0;
            _boat.Root.position = U.V(p) + Vector3.up * bob;
            _boat.Root.rotation = U.YawRot(yaw) * Quaternion.Euler(-pitch * Mathf.Rad2Deg + (flying ? Mathf.Sin(t * .6f) * .8f : 0), 0, -roll * Mathf.Rad2Deg + (flying ? Mathf.Sin(t * .45f) * 1.2f : 0));
            float billow = flying ? 1f + .12f * Mathf.Sin(t * 1.7f) : .25f;
            _boat.SailMain.localScale = new Vector3(1, flying ? 1 : .92f, billow); _boat.SailFore.localScale = new Vector3(1, flying ? 1 : .9f, billow * .9f);
            float g = flying ? (u < 1 ? 1.8f : 1.8f * (2 - u) + .3f) : .25f + .1f * Mathf.Sin(t * 3f);
            SetCol(_boat.Glow, Hdr(new Color(.35f, .95f, 1f), g));
            SetCol(_boat.LampMat, Hdr(new Color(1f, .72f, .35f), (flying ? 2.4f : 1.4f) * (.85f + .15f * Mathf.Sin(t * 7.3f))));
        }

        void Dome(GameApp app, Sim sim, RescueState R, float u, float power, float t)
        {
            float grow = R == null ? 0 : R.Voyage ? Mathf.Clamp01((u - 1.15f) / .7f) : 1f;
            float fade = R != null && R.Won ? 0 : 1;
            bool show = grow > .01f && fade > 0;
            if (_domeGo.activeSelf != show) _domeGo.SetActive(show);
            if (!show) return;
            _domeGo.transform.localScale = new Vector3(RT.DOME_R, RT.DOME_R * grow, RT.DOME_R);
            bool warn = R != null && R.PulseWarn; float since = R != null ? sim.Time - R.LastPulseT : 99;
            Color baseC = Color.Lerp(new Color(.45f, .75f, 1f), new Color(.95f, .8f, .45f), .3f + .2f * Mathf.Sin(t * .3f));
            if (warn) baseC = Color.Lerp(baseC, new Color(1f, .2f, .25f), .5f + .5f * Mathf.Sin(t * 12f));
            float flash = since < .6f ? (1 - since / .6f) * 2f : 0;
            SetCol(_domeMat, Hdr(baseC, (.55f + .6f * power + flash) * grow));
            var cam = app.Cam != null ? app.Cam.transform.position : Vector3.zero;
            var c0 = _domeGo.transform.position; float ty = t * .03f;
            for (int k = 0; k < _unit.Length; k++)
            {
                var w = c0 + new Vector3(_unit[k].x * RT.DOME_R, _unit[k].y * RT.DOME_R * grow, _unit[k].z * RT.DOME_R);
                var view = (w - cam).normalized; float ndv = Mathf.Abs(Vector3.Dot(view, _unit[k]));
                float rim = Mathf.Pow(1 - ndv, 2.2f), lat = _unit[k].y;
                float band = .5f + .5f * Mathf.Sin((lat * 9f - t * .6f) * Mathf.PI);
                float a = (.05f + rim * .5f + band * .06f) * (1 - lat * .35f);
                _cols[k] = new Color(1, 1, 1, Mathf.Clamp01(a));
            }
            _domeMesh.colors = _cols;
            _domeMat.mainTextureOffset = new Vector2(ty, 0);
        }

        void Eyes(Sim sim, RescueState R, float u, float t)
        {
            SuolongGorge.BoatPose(u, out var bp, out float byaw, out _, out _);
            for (int i = 0; i < _eyes.Length; i++)
            {
                var v = _eyes[i]; RescueEye e = R != null && !R.Voyage && i < R.Eyes.Count ? R.Eyes[i] : null;
                bool broken = e != null && e.Broken;
                bool lit = R != null && (!R.Voyage || u > 1.05f) && !broken;
                if (broken && !v.WasBroken) { v.WasBroken = true; v.BreakT = t; }
                if (v.Pillar.activeSelf == broken) v.Pillar.SetActive(!broken);
                if (v.Ruin.activeSelf != broken) v.Ruin.SetActive(broken);
                float since = e != null ? sim.Time - e.HitT : 99;
                float hp = e != null ? e.HpK : 1;
                float glow = lit ? 1.1f + .4f * Mathf.Sin(t * 3f + i) + (since < .25f ? 2f : 0) + (1 - hp) * 1.2f : 0;
                SetCol(v.OrbMat, Hdr(v.C, lit ? 2.2f + (since < .25f ? 2 : 0) : .2f));
                if (v.Orb != null) v.Orb.localPosition = new Vector3(0, 6.4f + Mathf.Sin(t * 1.3f + i) * .3f, 0);
                bool beam = lit || t - v.BreakT < 1.2f;
                if (v.Beam.activeSelf != beam) v.Beam.SetActive(beam);
                if (beam) { float k = lit ? 1 : 1 - (t - v.BreakT) / 1.2f; SetCol(v.BeamMat, Hdr(v.C, (lit ? .25f + .1f * Mathf.Sin(t * 2 + i) + (e != null && e.Guarded ? .1f : .3f) : 1.5f) * k, .55f * k)); v.Beam.transform.localScale = new Vector3(lit ? 2.2f : 2.2f + (1 - k) * 8, 40, lit ? 2.2f : 2.2f + (1 - k) * 8); }
                if (v.Ring.activeSelf != lit) v.Ring.SetActive(lit);
                if (lit) { SetCol(v.RingMat, Hdr(v.C, glow * .8f)); v.Ring.transform.localRotation = Quaternion.Euler(0, t * (i % 2 == 0 ? 12 : -12), 0); }
                // 阵链: 未碎阵眼 → 船底(拽落 / 迫降后一直锁着)
                bool chain = lit && u > 1.02f;
                if (v.Chain.gameObject.activeSelf != chain) v.Chain.gameObject.SetActive(chain);
                if (chain)
                {
                    var from = v.Orb.position; var to = U.V(SuolongGorge.BoatLocal(bp, byaw, new Vec3((i - 2) * .9f, .8f, -10f + i * 5f)));
                    float sag = u < 2 ? 2f : 6f;
                    for (int s = 0; s < 12; s++) { float k = s / 11f; var p = Vector3.Lerp(from, to, k); p.y -= Mathf.Sin(k * Mathf.PI) * sag; p += new Vector3(0, Mathf.Sin(t * 8 + s + i) * .08f, 0); v.Chain.SetPosition(s, p); }
                    v.Chain.sharedMaterial.mainTextureOffset = new Vector2(-t * 1.5f, 0);
                    v.Chain.widthMultiplier = .3f + .1f * Mathf.Sin(t * 5 + i);
                }
            }
        }

        void Pulse(RescueState R, float t)
        {
            if (R != null && !R.Voyage && R.LastPulseT != _lastPulse) { if (_lastPulse > -50) _pulseAt = t; _lastPulse = R.LastPulseT; }
            float k = (t - _pulseAt) / 1.4f; bool on = k >= 0 && k < 1;
            if (_pulseRing.gameObject.activeSelf != on) _pulseRing.gameObject.SetActive(on);
            if (!on) return;
            float r = Mathf.Lerp(8f, RT.DOME_R, k * k * (3 - 2 * k));
            _pulseRing.position = new Vector3(0, SuolongGorge.Height(0, 0) + 1.2f, 0); _pulseRing.localScale = new Vector3(r, 1, r);
            SetCol(_pulseMat, Hdr(new Color(1f, .3f, .35f), 3f * (1 - k), 1 - k));
        }

        // ============================================================ 过场镜头
        void Cine(GameApp app, Sim sim, RescueState R, float u, float t)
        {
            int mode = app.RescueCam; if (mode == 0) return;
            bool cine = sim.Mode == GameMode.Dialogue || sim.Mode == GameMode.Wait || sim.Mode == GameMode.End;
            if (!cine) return;
            var cam = app.Cam; if (cam == null) return;
            SuolongGorge.BoatPose(u, out var bp, out float yaw, out _, out _);
            var boat = U.V(bp) + Vector3.up * 3f; var fwd = U.V(new Vec3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw))); var right = new Vector3(fwd.z, 0, -fwd.x);
            Vector3 pos, look;
            if (mode == 1)
            {   // 过涧: 船侧后方跟拍, 缓慢摇向船首
                float sw = Mathf.Sin(t * .12f);
                pos = boat - fwd * (22f - 6f * sw) + right * (14f + 4f * sw) + Vector3.up * (6f + 2f * Mathf.Sin(t * .2f));
                look = boat + fwd * 10f + Vector3.up * 1f;
            }
            else if (mode == 2)
            {   // 遭伏: 涧东壁半腰的大远景, 看飞舟被拽落、五道光柱
                var c = U.V(new Vec3(4, 0, 10)); pos = c + new Vector3(70f, 46f, -36f); look = Vector3.Lerp(c, boat, .6f) + Vector3.up * 6f;
            }
            else
            {   // 尾声: 飞舟上方缓慢环绕
                float a = t * .08f; pos = boat + new Vector3(Mathf.Sin(a) * 30f, 16f, Mathf.Cos(a) * 30f); look = boat;
            }
            float gy = SuolongGorge.Height(pos.x, -pos.z) + 2f; if (pos.y < gy) pos.y = gy;      // Unity z = -Core z
            cam.transform.position = Vector3.Lerp(cam.transform.position, pos, _camSnap ? 1 : 1 - Mathf.Exp(-Time.deltaTime * 2.5f));
            var q = Quaternion.LookRotation(look - cam.transform.position, Vector3.up);
            cam.transform.rotation = _camSnap ? q : Quaternion.Slerp(cam.transform.rotation, q, 1 - Mathf.Exp(-Time.deltaTime * 3f));
            _camSnap = false;
        }
        bool _camSnap = true;
        public void SnapCam() { _camSnap = true; }
    }
}
