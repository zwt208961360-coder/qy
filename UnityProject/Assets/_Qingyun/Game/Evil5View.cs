using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 邪道第五章「皇城」的动态外观(只读 Sim.Evil5): 护城大阵罩(受击闪光 / 崩碎)、罩面上三处阵法薄弱处(发暗带裂纹的一块罩面, 受击闪, 越打裂纹越大, 打穿碎开)、
    /// 守城器械(床弩 / 符箭塔 / 法炮: 转向瞄准, 红色瞄准线 / 落点红圈, 拆毁后焦黑歪倒冒烟)、器械射出的弩箭 / 符箭 / 炮弹(对象池)、
    /// 正阳门门扇(受击震动, 破门时向城内倒下)、承天殿 16 个部件的破损(裂纹 / 破洞 / 瓦砾)、殿中阵法核心(阵盘 + 晶核, 殿塌后露出, 受击闪, 毁时炸开)、
    /// 北面天际飞来的援兵剑光。远空五位元婴斗法与余波见 Evil5Sky.cs。
    /// 挂在 GameApp 下常驻; 每局(Sim.Evil5 换了实例)重建一次。玩法见 Core/Sim/Sim.Evil5.cs。
    /// </summary>
    public sealed class Evil5View : MonoBehaviour
    {
        Evil5State _for; Transform _root; bool _on;
        static Vector3 W(float x, float y, float z) => U.V(new Vec3(x, y, z));
        static Mesh _quad, _cube, _cyl, _sphere;
        static Material _gold, _goldBeam, _red, _cyan, _blood, _white, _fireM, _stone, _jade, _wood, _bronze, _char, _iron, _talisman;
        static Texture2D _hex;

        // 阵罩
        Transform _dome; Material _domeMat; bool _domeWas = true; float _domeFallT = -1; ParticleSystem _shards;
        // 阵法薄弱处(罩面上的一块)
        sealed class Eye { public Structure S; public Transform Root, Patch, Cracks, GroundRing; public Material PatchMat, CrackMat, GroundMat; public ParticleSystem Burst; public bool Down; public float DownT, LastHp, HitT; public Vector3 Base; }
        readonly Eye[] _eyes = new Eye[3];
        // 器械
        sealed class Mach { public SiegeMachine M; public Transform Root, Head, Flash, Danger; public LineRenderer Aim; public Material DangerMat; public bool Wreck; public int Fired; public float FireT = -9, LastHp; public Quaternion Rest; }
        readonly List<Mach> _mach = new List<Mach>();
        // 飞矢
        sealed class Shot { public Transform Root; public GameObject Bolt, Arrow, Ball; }
        Shot[] _shots;
        // 门扇
        Transform _leafL, _leafR, _leafRootL, _leafRootR; Material _leafMat; float _doorFallT = -1, _doorLastHp, _doorHitT = -9;
        // 阵法核心
        Transform _core, _coreGem, _coreRingA, _coreRingB; Material _coreMat, _coreRingMat; ParticleSystem _coreBurst; float _coreLastHp, _coreHitT = -9; bool _coreDown;
        // 承天殿部件
        sealed class HallPart { public Structure S; public Transform Root, Cracks, Hole, Rubble; public StructState Shown; public float LastHp, HitT = -9; }
        readonly List<HallPart> _hall = new List<HallPart>(); bool _hallDown;
        // 援兵剑光
        readonly Transform[] _rein = new Transform[8]; readonly Vector3[] _reinA = new Vector3[8], _reinB = new Vector3[8]; float _reinSeen = -99, _reinT0 = -99;


        // ================================================================ 资源
        static void Res()
        {
            if (_quad != null) return;
            GameObject p;
            p = GameObject.CreatePrimitive(PrimitiveType.Quad); _quad = p.GetComponent<MeshFilter>().sharedMesh; Destroy(p);
            p = GameObject.CreatePrimitive(PrimitiveType.Cube); _cube = p.GetComponent<MeshFilter>().sharedMesh; Destroy(p);
            p = GameObject.CreatePrimitive(PrimitiveType.Cylinder); _cyl = p.GetComponent<MeshFilter>().sharedMesh; Destroy(p);
            p = GameObject.CreatePrimitive(PrimitiveType.Sphere); _sphere = p.GetComponent<MeshFilter>().sharedMesh; Destroy(p);
            _gold = Mats.Glow(new Color(1f, .78f, .32f), 2.2f); _goldBeam = Mats.Glow(new Color(1f, .8f, .4f, .55f), 1.6f);
            _red = Mats.Glow(new Color(1f, .12f, .08f, .9f), 2.4f); _cyan = Mats.Glow(new Color(.45f, 1f, .85f), 3f); _blood = Mats.Glow(new Color(1f, .16f, .1f), 3f);
            _white = Mats.Glow(new Color(1f, .95f, .85f), 3.5f); _fireM = Mats.Glow(new Color(1f, .5f, .15f), 3f); _talisman = Mats.Glow(new Color(1f, .85f, .3f), 2.6f);
            _stone = Mats.Toon(new Color(.4f, .38f, .36f), .2f); _jade = Mats.Toon(new Color(.16f, .26f, .24f), .25f, new Color(.02f, .05f, .04f));
            _wood = Mats.Toon(new Color(.38f, .24f, .14f), .2f); _bronze = Mats.Toon(new Color(.5f, .36f, .16f), .2f, null, .4f); _char = Mats.Toon(new Color(.09f, .08f, .08f), .15f); _iron = Mats.Toon(new Color(.22f, .22f, .24f), .15f);
        }

        internal static Texture2D HexTex      // 母舰的血色护罩也用(Evil5Ship)
        {
            get
            {
                if (_hex != null) return _hex;
                const int N = 128; var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat }; var px = new Color[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                    {
                        // 六边形网格的边(距六边形中心的"六边形距离"接近 1 处亮)
                        float u = x / (float)N * 2f, v = y / (float)N * 2f * .866f;
                        float best = 9; for (int j = -1; j <= 2; j++) for (int i = -1; i <= 2; i++) { float cx = i + (j & 1) * .5f, cy = j * .866f; float dx = u - cx, dy = v - cy; float d = Mathf.Sqrt(dx * dx + dy * dy); if (d < best) best = d; }
                        float a = Mathf.Clamp01(1f - Mathf.Abs(best - .5f) / .06f); a = a * a; px[y * N + x] = new Color(1, 1, 1, .14f + .86f * a);
                    }
                t.SetPixels(px); t.Apply(); _hex = t; return t;
            }
        }

        static Transform Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 lp, Vector3 ls, Quaternion? lr = null)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = lp; g.transform.localScale = ls; if (lr.HasValue) g.transform.localRotation = lr.Value;
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return g.transform;
        }
        static Transform FlatRing(string name, Transform parent, out Material mat, Color c)
        {
            mat = Art.GlowTex(Art.RingTex, c); return Part(name, parent, _quad, mat, Vector3.zero, Vector3.one, Quaternion.Euler(90, 0, 0));
        }
        static void SetC(Material m, Color c) { if (m == null) return; if (m.HasProperty("_Color")) m.SetColor("_Color", c); else m.color = c; }
        /// <summary>把细圆柱拉成 a→b 的光束。</summary>
        static void Stretch(Transform t, Vector3 a, Vector3 b, float w)
        {
            var d = b - a; float l = d.magnitude; if (l < .01f) { t.localScale = Vector3.zero; return; }
            t.position = (a + b) * .5f; t.rotation = Quaternion.FromToRotation(Vector3.up, d / l); t.localScale = new Vector3(w, l * .5f, w);
        }

        // ================================================================ 构建
        void Build(Sim sim)
        {
            Res();
            if (_root != null) Destroy(_root.gameObject);
            _root = Prim.Empty("e5_view", transform).transform; var t = _root;
            var E = sim.Evil5; _for = E; _mach.Clear(); _domeWas = true; _domeFallT = -1; _doorFallT = -1; _reinSeen = E.LastReinT; _reinT0 = -99;

            // —— 护城大阵罩 ——
            _domeMat = Art.GlowTex(HexTex, new Color(1f, .78f, .38f, .12f)); _domeMat.mainTextureScale = new Vector2(20, 9);
            _dome = Part("dome", t, _sphere, _domeMat, U.V(CityPlan.DomeC), new Vector3(CityPlan.DomeRX * 2, CityPlan.DomeH * 2, CityPlan.DomeRZ * 2));
            _shards = MakeShards(t);

            // —— 阵法薄弱处: 罩面上发暗、带裂纹的一块(不再是石碑) ——
            for (int i = 0; i < 3; i++)
            {
                var s = E.Eyes[i]; if (s == null) { _eyes[i] = null; continue; }
                var e = _eyes[i] = new Eye { S = s, LastHp = s.Hp };
                var b = W(s.X, 0, s.Z); e.Base = b;
                var nU = U.V(CityPlan.DomeOut(new Vec3(s.X, 0, s.Z))) - U.V(Vec3.Zero); nU.y = 0; nU.Normalize();
                e.Root = Prim.Empty("weak" + i, t).transform; e.Root.position = b + nU * .3f + new Vector3(0, CityPlan.EyeH * .55f, 0); e.Root.rotation = Quaternion.LookRotation(nU);
                e.PatchMat = Mats.Glass(new Color(.1f, .05f, .03f, .6f));      // 暗斑要真的压暗罩面: 用透明混合(加色发光只会更亮, 截图里看不出来)
                e.Patch = Part("patch", e.Root, _sphere, e.PatchMat, Vector3.zero, new Vector3(12f, 11f, 1.2f));
                e.CrackMat = Mats.Glow(new Color(1f, .75f, .3f), 2.6f);
                e.Cracks = Prim.Empty("cracks", e.Root).transform; e.Cracks.localPosition = new Vector3(0, 0, .64f);
                var rnd = new System.Random(i * 17 + 3);
                for (int k = 0; k < 9; k++)
                {
                    float a = k * 40f + (float)rnd.NextDouble() * 22f; Vector3 p0 = Vector3.zero; float len = 2.2f + (float)rnd.NextDouble() * 2.6f;
                    for (int g = 0; g < 3; g++)
                    {
                        float ag = (a + ((float)rnd.NextDouble() - .5f) * 50f) * Mathf.Deg2Rad, l = len / 3f * (1.2f - g * .2f);
                        var p1 = p0 + new Vector3(Mathf.Cos(ag), Mathf.Sin(ag), 0) * l;
                        Part("crack", e.Cracks, _cube, e.CrackMat, (p0 + p1) * .5f, new Vector3(l, .16f - g * .04f, .08f), Quaternion.Euler(0, 0, ag * Mathf.Rad2Deg));
                        p0 = p1;
                    }
                }
                e.GroundRing = FlatRing("groundRing", t, out e.GroundMat, new Color(1f, .6f, .3f, .3f)); e.GroundRing.position = b + new Vector3(0, .12f, 0); e.GroundRing.localScale = new Vector3(22, 22, 1);
                e.Burst = MakeBurst(t, e.Root.position, 5f, 220, new Color(1f, .8f, .4f));
            }

            // —— 器械 ——
            foreach (var m in E.Machines) _mach.Add(BuildMachine(t, m));

            // —— 门扇 ——
            _leafMat = Mats.Toon(Color.white, .2f, null, .3f);
            if (E.Door != null)
            {
                var d = E.Door; var c = W(d.X, 0, d.Z); float hw = CityPlan.GateW * .5f;
                _leafRootL = Prim.Empty("leafL", t).transform; _leafRootL.position = c + new Vector3(-hw, 0, -.05f);
                _leafRootR = Prim.Empty("leafR", t).transform; _leafRootR.position = c + new Vector3(hw, 0, -.05f);
                _leafL = BuildLeaf(_leafRootL, 1); _leafR = BuildLeaf(_leafRootR, -1);
                _doorLastHp = d.Hp;
            }

            // —— 阵法核心: 殿正中台基上的阵盘 + 晶核(殿立着时被殿身挡着, 殿塌后露出) ——
            _coreDown = false; _coreHitT = -9; _coreLastHp = E.Core != null ? E.Core.Hp : 0;
            _core = Prim.Empty("arrayCore", t).transform; _core.position = U.V(CityPlan.CorePos);
            Part("dais", _core, _cyl, _stone, new Vector3(0, CityPlan.CoreY0 * .5f, 0), new Vector3(5.4f, CityPlan.CoreY0 * .5f, 5.4f));
            _coreRingA = FlatRing("disc", _core, out _coreRingMat, new Color(1f, .78f, .35f, .85f)); _coreRingA.localPosition = new Vector3(0, CityPlan.CoreY0 + .05f, 0); _coreRingA.localScale = new Vector3(8, 8, 1);
            _coreMat = Mats.Glow(new Color(1f, .82f, .42f), 3f);
            float gy = CityPlan.CoreY0 + CityPlan.CoreH * .5f;
            _coreGem = Part("gem", _core, _cube, _coreMat, new Vector3(0, gy, 0), new Vector3(1.7f, 1.7f, 1.7f), Quaternion.Euler(45, 0, 35.3f));
            Part("glow", _coreGem, _sphere, _goldBeam, Vector3.zero, Vector3.one * 1.9f);
            Material rb; _coreRingB = FlatRing("orbit", _core, out rb, new Color(1f, .85f, .5f, .7f)); _coreRingB.localPosition = new Vector3(0, gy, 0); _coreRingB.localScale = new Vector3(4.2f, 4.2f, 1);
            _coreBurst = MakeBurst(t, _core.position + new Vector3(0, gy, 0), 2f, 260, new Color(1f, .85f, .45f));

            // —— 承天殿 16 个部件的破损(裂纹 / 破洞 / 瓦砾); 殿身本体仍是 CityScene 画的整座殿, 殿塌时它自己倒 ——
            _hall.Clear(); _hallDown = false;
            foreach (var hs in E.Hall) _hall.Add(BuildHallPart(t, hs));

            // —— 援兵剑光 ——
            for (int i = 0; i < _rein.Length; i++) { _rein[i] = Part("rein" + i, t, _cyl, _cyan, Vector3.zero, Vector3.zero); _rein[i].gameObject.SetActive(false); }

            // —— 远空斗法: 五位元婴与余波改由 Evil5Sky.cs 画 ——

            // —— 飞矢对象池 ——
            _shots = new Shot[E.Shots.Length];
            var sp = Prim.Empty("shots", t).transform;
            for (int i = 0; i < _shots.Length; i++)
            {
                var r = Prim.Empty("shot", sp).transform; var s = _shots[i] = new Shot { Root = r };
                var bolt = Prim.Empty("bolt", r).transform; Part("shaft", bolt, _cube, _iron, Vector3.zero, new Vector3(.14f, .14f, 2.8f)); Part("tip", bolt, _cube, _red, new Vector3(0, 0, 1.4f), new Vector3(.3f, .3f, .7f)); Part("trail", bolt, _cube, _goldBeam, new Vector3(0, 0, -3f), new Vector3(.08f, .08f, 4.5f));
                s.Bolt = bolt.gameObject;
                var arrow = Prim.Empty("arrow", r).transform; Part("streak", arrow, _cube, _talisman, Vector3.zero, new Vector3(.12f, .12f, 2.6f)); Part("fu", arrow, _cube, _talisman, new Vector3(0, 0, -.6f), new Vector3(.32f, .02f, .5f));
                s.Arrow = arrow.gameObject;
                var ball = Prim.Empty("ball", r).transform; Part("core", ball, _sphere, _white, Vector3.zero, Vector3.one * 1.1f); Part("fire", ball, _sphere, _fireM, Vector3.zero, Vector3.one * 2.2f); Part("tail", ball, _cube, _fireM, new Vector3(0, 0, -2.4f), new Vector3(.9f, .9f, 4f));
                s.Ball = ball.gameObject;
                r.gameObject.SetActive(false);
            }
        }

        /// <summary>一次性碎光(薄弱处打穿 / 核心炸开)。</summary>
        static ParticleSystem MakeBurst(Transform t, Vector3 pos, float r, int n, Color c)
        {
            var g = new GameObject("burst"); g.transform.SetParent(t, false); g.transform.position = pos;
            var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.duration = .5f; main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.6f); main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 14f);
            main.startSize = new ParticleSystem.MinMaxCurve(.3f, 1.2f); main.startColor = c; main.gravityModifier = .5f; main.maxParticles = n + 20; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, n) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = r;
            var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(c, .4f) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) }); col.color = gr;
            var rr = g.GetComponent<ParticleSystemRenderer>(); rr.sharedMaterial = Mats.Glow(c, 2.4f, false); rr.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        /// <summary>承天殿一个部件的破损表现: 朝外那面的裂纹(半毁) / 黑洞(毁) / 脚下瓦砾(毁)。</summary>
        HallPart BuildHallPart(Transform t, Structure s)
        {
            var b = s.Boxes[0]; var H = new HallPart { S = s, LastHp = s.Hp, Shown = StructState.Intact };
            H.Root = Prim.Empty("hall_" + s.Name, t).transform; H.Root.position = W(b.X, b.Y0, b.Z);
            // 朝外的面: 殿前 / 殿后 / 山墙 / 屋架与台基朝上
            bool front = s.Z > CityPlan.HallZ + CityPlan.HallHD - 1.5f, back = s.Z < CityPlan.HallZ - CityPlan.HallHD + 1.5f, side = Mathf.Abs(s.X) > CityPlan.HallHW - 1.5f && !front && !back;
            bool up = s.Name.EndsWith("屋架") || s.Name.EndsWith("台基");
            float h = b.Y1 - b.Y0; Vector3 n; float fw;
            if (up) { n = Vector3.up; fw = b.HW * 2; }
            else if (front || (!back && !side)) { n = Vector3.back; fw = b.HW * 2; }      // Core +z(南) = Unity −z
            else if (back) { n = Vector3.forward; fw = b.HW * 2; }
            else { n = new Vector3(Mathf.Sign(s.X), 0, 0); fw = b.HD * 2; }
            var face = Quaternion.LookRotation(n == Vector3.up ? Vector3.up : n, n == Vector3.up ? Vector3.forward : Vector3.up);
            float off = up ? h + .05f : (n.x != 0 ? b.HW : b.HD) + .06f; var c0 = (up ? Vector3.zero : new Vector3(0, h * .5f, 0)) + n * off;
            float fh = up ? (b.HD * 2) : h;
            H.Cracks = Prim.Empty("cracks", H.Root).transform; H.Cracks.localPosition = c0; H.Cracks.localRotation = face;
            var rnd = new System.Random(s.Id);
            for (int k = 0; k < 5; k++)
            {
                float a = (float)rnd.NextDouble() * 180f, l = Mathf.Min(fw, fh) * (.25f + .3f * (float)rnd.NextDouble());
                Part("crack", H.Cracks, _cube, _char, new Vector3(((float)rnd.NextDouble() - .5f) * fw * .6f, ((float)rnd.NextDouble() - .5f) * fh * .6f, 0), new Vector3(l, .14f, .06f), Quaternion.Euler(0, 0, a));
            }
            H.Hole = Part("hole", H.Root, _cube, _char, c0, Vector3.one, face); H.Hole.localScale = Vector3.Scale(new Vector3(fw * .72f, fh * .72f, .12f), Vector3.one);
            H.Rubble = Prim.Empty("rubble", H.Root).transform; H.Rubble.localPosition = Vector3.zero;
            for (int k = 0; k < 7; k++)
            {
                var sz = new Vector3(.5f + (float)rnd.NextDouble() * 1.3f, .3f + (float)rnd.NextDouble() * .6f, .5f + (float)rnd.NextDouble() * 1.1f);
                var lp = new Vector3(((float)rnd.NextDouble() - .5f) * b.HW * 1.6f, sz.y * .5f - b.Y0, ((float)rnd.NextDouble() - .5f) * b.HD * 1.6f) + new Vector3(n.x, 0, n.z) * 1.2f;
                Part("chunk", H.Rubble, _cube, k % 2 == 0 ? _stone : _char, lp, sz, Quaternion.Euler((float)rnd.NextDouble() * 40, (float)rnd.NextDouble() * 360, (float)rnd.NextDouble() * 40));
            }
            H.Cracks.gameObject.SetActive(false); H.Hole.gameObject.SetActive(false); H.Rubble.gameObject.SetActive(false);
            return H;
        }

        ParticleSystem MakeShards(Transform t)
        {
            var g = new GameObject("domeShards"); g.transform.SetParent(t, false); g.transform.position = U.V(CityPlan.DomeC);
            var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.duration = 1f; main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 5f); main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(.8f, 2.6f); main.startColor = new Color(1f, .82f, .4f, 1f); main.gravityModifier = .35f; main.maxParticles = 900; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, 700) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = CityPlan.DomeRX; sh.radiusThickness = 0; sh.scale = new Vector3(1, CityPlan.DomeRZ / CityPlan.DomeRX, CityPlan.DomeH / CityPlan.DomeRX); sh.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1f, .6f, .25f), 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .6f), new GradientAlphaKey(0, 1) }); col.color = gr;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Mats.Glow(new Color(1f, .85f, .45f), 2.2f, false); r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        Mach BuildMachine(Transform t, SiegeMachine m)
        {
            var s = m.S; float y0 = s.Boxes != null && s.Boxes.Count > 0 ? s.Boxes[0].Y0 : CityPlan.WallH;
            var M = new Mach { M = m, Fired = m.Fired, LastHp = s.Hp };
            M.Root = Prim.Empty("mach_" + m.Name, t).transform; M.Root.position = W(s.X, y0, s.Z);
            M.Head = Prim.Empty("head", M.Root).transform;
            if (m.Kind == 0)
            {
                // 床弩: 木架 + 可转的弩身(三弓) + 弩箭
                Part("frame", M.Root, _cube, _wood, new Vector3(0, .35f, 0), new Vector3(2.6f, .5f, 2.8f));
                Part("post", M.Root, _cube, _wood, new Vector3(0, .9f, 0), new Vector3(.5f, 1.1f, .5f));
                M.Head.localPosition = new Vector3(0, 1.55f, 0);
                Part("stock", M.Head, _cube, _wood, new Vector3(0, 0, .2f), new Vector3(.45f, .35f, 3.6f));
                for (int k = 0; k < 3; k++) { float z = 1.4f - k * .35f; Part("bowL", M.Head, _cube, _wood, new Vector3(-1f, 0, z - .25f), new Vector3(2f, .14f, .16f), Quaternion.Euler(0, -18, 0)); Part("bowR", M.Head, _cube, _wood, new Vector3(1f, 0, z - .25f), new Vector3(2f, .14f, .16f), Quaternion.Euler(0, 18, 0)); }
                Part("string", M.Head, _cube, _iron, new Vector3(0, 0, .55f), new Vector3(3.6f, .04f, .04f));
                Part("bolt", M.Head, _cube, _iron, new Vector3(0, .25f, .9f), new Vector3(.12f, .12f, 3f)); Part("boltTip", M.Head, _cube, _red, new Vector3(0, .25f, 2.45f), new Vector3(.22f, .22f, .4f));
            }
            else if (m.Kind == 1)
            {
                // 符箭塔: 朱漆箭楼 + 可转的箭匣(六管, 符纸发光)
                Part("base", M.Root, _cube, _wood, new Vector3(0, .5f, 0), new Vector3(4.6f, 1f, 4.6f));
                Part("body", M.Root, _cube, Mats.Toon(new Color(.55f, .14f, .1f), .2f), new Vector3(0, 2.8f, 0), new Vector3(3.4f, 3.6f, 3.4f));
                Part("roof", M.Root, _cube, _iron, new Vector3(0, 4.8f, 0), new Vector3(4.2f, .4f, 4.2f));
                M.Head.localPosition = new Vector3(0, 3.4f, 0);
                Part("box", M.Head, _cube, _wood, new Vector3(0, 0, .6f), new Vector3(2.6f, 1.3f, 1.8f));
                for (int k = 0; k < 6; k++) { float x = -.8f + (k % 3) * .8f, y = k < 3 ? .3f : -.3f; Part("tube", M.Head, _cyl, _iron, new Vector3(x, y, 1.6f), new Vector3(.32f, .5f, .32f), Quaternion.Euler(90, 0, 0)); Part("fu", M.Head, _cube, _talisman, new Vector3(x, y, 2.12f), new Vector3(.2f, .2f, .04f)); }
            }
            else
            {
                // 法炮: 炮车 + 青铜炮管(符环)
                Part("carriage", M.Root, _cube, _wood, new Vector3(0, .5f, 0), new Vector3(2.6f, .8f, 3.4f));
                for (int sd = -1; sd <= 1; sd += 2) Part("wheel", M.Root, _cyl, _iron, new Vector3(sd * 1.45f, .7f, -.4f), new Vector3(1.4f, .12f, 1.4f), Quaternion.Euler(0, 0, 90));
                M.Head.localPosition = new Vector3(0, 1.3f, 0);
                Part("barrel", M.Head, _cyl, _bronze, new Vector3(0, 0, .9f), new Vector3(1.15f, 1.9f, 1.15f), Quaternion.Euler(90, 0, 0));
                Part("muzzle", M.Head, _cyl, _bronze, new Vector3(0, 0, 2.75f), new Vector3(1.45f, .2f, 1.45f), Quaternion.Euler(90, 0, 0));
                Part("rune", M.Head, _cyl, _fireM, new Vector3(0, 0, .2f), new Vector3(1.25f, .08f, 1.25f), Quaternion.Euler(90, 0, 0));
                Part("breech", M.Head, _sphere, _bronze, new Vector3(0, 0, -1f), Vector3.one * 1.3f);
            }
            M.Rest = Quaternion.Euler(m.Kind == 2 ? -28 : 6, 180, 0);      // 闲时朝南(城外)
            M.Head.localRotation = M.Rest;
            M.Flash = Part("flash", M.Head, _quad, _fireM, new Vector3(0, 0, m.Kind == 2 ? 3.4f : 2.6f), Vector3.zero);
            // 瞄准线 / 落点圈
            var lg = new GameObject("aim"); lg.transform.SetParent(M.Root, false);
            var lr = lg.AddComponent<LineRenderer>(); lr.useWorldSpace = true; lr.positionCount = 2; lr.sharedMaterial = _red; lr.widthMultiplier = .12f; lr.shadowCastingMode = ShadowCastingMode.Off; lr.receiveShadows = false; lr.numCapVertices = 0; lr.enabled = false;
            M.Aim = lr;
            if (m.Kind == 2) { M.Danger = FlatRing("danger", t, out M.DangerMat, new Color(1f, .15f, .1f, .8f)); M.Danger.gameObject.SetActive(false); }
            return M;
        }

        Transform BuildLeaf(Transform hinge, int dir)
        {
            // 朱漆门扇 + 九路门钉 + 铁箍; 合页在外沿, 门板朝门中线(dir: +1 向 +x)
            var k = new KitMesh(); float w = CityPlan.GateW * .5f - .08f, h = CityPlan.GateDoorH;
            Color lac = new Color(.55f, .1f, .07f), gold = new Color(.92f, .72f, .3f), iron = new Color(.2f, .19f, .2f);
            k.Box(new Vector3(dir * w * .5f, h * .5f, 0), new Vector3(w, h, .6f), lac);
            for (int r = 0; r < 9; r++) for (int c = 0; c < 5; c++) k.Box(new Vector3(dir * (.6f + c * (w - 1.2f) / 4f), 1f + r * (h - 2f) / 8f, -.36f), new Vector3(.22f, .22f, .14f), gold);
            for (int b = 0; b < 3; b++) k.Box(new Vector3(dir * w * .5f, 1.2f + b * (h - 2.4f) / 2f, -.32f), new Vector3(w, .16f, .08f), iron);
            k.Box(new Vector3(dir * (w - .7f), h * .45f, -.42f), new Vector3(.5f, .5f, .1f), gold);      // 铺首
            var g = k.Build("leaf", hinge, _leafMat, _leafMat); return g.transform;
        }

        // ================================================================ 每帧
        void LateUpdate()
        {
            var app = GameApp.I; if (app == null || app.Sim == null) return;
            var sim = app.Sim; bool on = sim.Evil5On && sim.Evil5 != null;
            if (!on) { if (_on && _root != null) { _root.gameObject.SetActive(false); _on = false; } return; }
            if (_for != sim.Evil5 || _root == null) Build(sim);
            if (!_on) { _root.gameObject.SetActive(true); _on = true; }
            var E = sim.Evil5; float t = Time.time, st = sim.Time; var cam = Camera.main; var camRot = cam != null ? cam.transform.rotation : Quaternion.identity;

            Dome(E, t);
            for (int i = 0; i < 3; i++) EyeTick(_eyes[i], E, t);
            foreach (var m in _mach) MachTick(m, t);
            Shots(E);
            Door(E, t);
            Hall(E, t);
            Core(E, t);
            Rein(E, st, t);
        }

        void Dome(Evil5State E, float t)
        {
            if (E.DomeOn)
            {
                _dome.gameObject.SetActive(true);
                float f = E.DomeFlash; float a = .1f + .05f * Mathf.Sin(t * 1.3f) + f * .55f;
                SetC(_domeMat, new Color(1f, .78f + f * .15f, .38f + f * .3f, a));
                _domeMat.mainTextureOffset = new Vector2(t * .004f, t * .002f);
                _domeWas = true; return;
            }
            if (_domeWas) { _domeWas = false; _domeFallT = t; if (_shards != null) _shards.Play(); }
            float k = _domeFallT < 0 ? 9 : t - _domeFallT;
            if (k > 2.2f) { _dome.gameObject.SetActive(false); return; }
            _dome.gameObject.SetActive(true);
            float a2 = k < .25f ? Mathf.Lerp(.6f, 1f, k / .25f) : Mathf.Lerp(1f, 0f, (k - .25f) / 1.95f);
            SetC(_domeMat, new Color(1f, .9f, .6f, a2 * .7f));
            _dome.localScale = new Vector3(CityPlan.DomeRX * 2, CityPlan.DomeH * 2, CityPlan.DomeRZ * 2) * (1f + k * .03f);
        }

        void EyeTick(Eye e, Evil5State E, float t)
        {
            if (e == null) return;
            var s = e.S; bool down = s.State == StructState.Destroyed;
            if (s.Hp < e.LastHp - .5f) e.HitT = t; e.LastHp = s.Hp;
            if (down && !e.Down) { e.Down = true; e.DownT = t; e.Patch.gameObject.SetActive(false); e.Cracks.gameObject.SetActive(false); if (e.Burst != null) e.Burst.Play(); }
            if (e.Down) { SetC(e.GroundMat, new Color(.5f, .15f, .1f, .25f * Mathf.Clamp01(1 - (t - e.DownT) / 4f))); return; }
            float hp = Mathf.Clamp01(s.Hp / Mathf.Max(1, s.MaxHp)), hit = Mathf.Clamp01(1 - (t - e.HitT) / .25f);
            bool on = E.DomeOn; e.Patch.gameObject.SetActive(on); e.Cracks.gameObject.SetActive(on); if (!on) return;
            // 罩面发暗(比别处的金光弱), 越打越暗、裂纹越大越亮; 受击白闪
            SetC(e.PatchMat, Color.Lerp(new Color(.09f, .045f, .03f, .5f + .25f * (1 - hp) + .06f * Mathf.Sin(t * 2.3f + e.Base.x)), new Color(1f, .85f, .6f, .7f), hit));
            float fl = .5f + .5f * Mathf.Sin(t * 7f + e.Base.x * .3f) * Mathf.Sin(t * 2.1f);
            SetC(e.CrackMat, Color.Lerp(new Color(1f, .75f, .3f), new Color(1f, .3f, .12f), 1 - hp) * (1.4f + .8f * fl * (1 - hp)) + Color.white * hit * 2f);
            e.Cracks.localScale = Vector3.one * (.55f + .75f * (1 - hp));
            e.Root.localPosition = e.Root.localPosition;      // 位置固定在罩面上
        }

        void MachTick(Mach M, float t)
        {
            var m = M.M;
            if (!m.Alive)
            {
                if (!M.Wreck)
                {
                    M.Wreck = true; M.Aim.enabled = false; if (M.Danger != null) M.Danger.gameObject.SetActive(false);
                    foreach (var r in M.Root.GetComponentsInChildren<MeshRenderer>()) if (r.sharedMaterial != _red && r.sharedMaterial != _fireM && r.sharedMaterial != _talisman) r.sharedMaterial = _char; else r.enabled = false;
                    M.Root.localRotation = Quaternion.Euler(14, 25, -18); M.Root.position += new Vector3(0, -.4f, 0);
                    M.Head.localRotation = Quaternion.Euler(-35, 140, 30);
                    TownKit.Smoke(M.Root, new Vector3(0, 1.2f, 0), 2.6f, false);
                }
                return;
            }
            Quaternion want = M.Rest;
            var mz = U.V(m.Muzzle);
            if (m.AimT > 0)
            {
                var d = U.V(m.AimPos) - mz;
                if (m.Kind == 2) { var flat = new Vector3(d.x, 0, d.z); if (flat.sqrMagnitude > .01f) want = Quaternion.LookRotation(flat) * Quaternion.Euler(-32, 0, 0); }
                else if (d.sqrMagnitude > .01f) want = Quaternion.LookRotation(d);
                want = Quaternion.Inverse(M.Root.rotation) * want;
            }
            M.Head.localRotation = Quaternion.Slerp(M.Head.localRotation, want, 1f - Mathf.Exp(-Time.deltaTime * 6f));
            // 瞄准线(床弩 / 符箭塔) / 落点红圈(法炮)
            bool aim = m.AimT > 0;
            if (m.Kind != 2)
            {
                M.Aim.enabled = aim;
                if (aim)
                {
                    var tip = M.Head.position + M.Head.forward * 2.4f;
                    M.Aim.SetPosition(0, tip); M.Aim.SetPosition(1, U.V(m.AimPos));
                    float lock_ = m.Kind == 0 ? 1.4f : .9f, k = 1f - Mathf.Clamp01(m.AimT / lock_);
                    M.Aim.widthMultiplier = .06f + .12f * k + .03f * Mathf.Sin(t * 30);
                }
            }
            else if (M.Danger != null)
            {
                M.Danger.gameObject.SetActive(aim);
                if (aim)
                {
                    var p = U.V(m.AimPos); M.Danger.position = new Vector3(p.x, CityPlan.Height(m.AimPos.X, m.AimPos.Z) + .2f, p.z);
                    float k = 1f - Mathf.Clamp01(m.AimT / 1.6f); float R = 7f * (1.5f - .5f * k);
                    M.Danger.localScale = new Vector3(R * 2, R * 2, 1);
                    SetC(M.DangerMat, new Color(1f, .15f, .1f, .45f + .45f * k + .1f * Mathf.Sin(t * 25)));
                }
            }
            // 开火: 炮口闪光 + 后坐
            if (m.Fired > M.Fired) { M.Fired = m.Fired; M.FireT = t; }
            float f = Mathf.Clamp01(1 - (t - M.FireT) / .18f);
            M.Flash.localScale = Vector3.one * f * (m.Kind == 2 ? 5f : 2.4f); M.Flash.rotation = Camera.main != null ? Camera.main.transform.rotation : M.Flash.rotation;
            M.Head.localPosition = new Vector3(M.Head.localPosition.x, M.Head.localPosition.y, -f * (m.Kind == 2 ? .7f : .3f));
        }

        void Shots(Evil5State E)
        {
            if (_shots == null) return;
            for (int i = 0; i < _shots.Length && i < E.Shots.Length; i++)
            {
                var s = E.Shots[i]; var v = _shots[i];
                if (!s.On) { if (v.Root.gameObject.activeSelf) v.Root.gameObject.SetActive(false); continue; }
                if (!v.Root.gameObject.activeSelf) v.Root.gameObject.SetActive(true);
                v.Bolt.SetActive(s.Kind == 0); v.Arrow.SetActive(s.Kind == 1); v.Ball.SetActive(s.Kind == 2);
                v.Root.position = U.V(s.Pos); var vel = U.V(s.Vel); if (vel.sqrMagnitude > .01f) v.Root.rotation = Quaternion.LookRotation(vel);
            }
        }

        void Door(Evil5State E, float t)
        {
            if (_leafRootL == null || E.Door == null) return;
            var d = E.Door;
            if (d.Hp < _doorLastHp - .5f) _doorHitT = t; _doorLastHp = d.Hp;
            float hp = Mathf.Clamp01(d.Hp / Mathf.Max(1, d.MaxHp));
            _leafMat.SetColor(_leafMat.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", Color.Lerp(new Color(.35f, .28f, .26f), Color.white, .35f + .65f * hp));
            if (d.State == StructState.Destroyed)
            {
                if (_doorFallT < 0) { _doorFallT = t; TownKit.Smoke(_root, W(d.X, 1, d.Z - 4), 5f, false); }
                float k = Mathf.Clamp01((t - _doorFallT) / 1.1f); k = k * k * (3 - 2 * k);
                _leafRootL.localRotation = Quaternion.Euler(86f * k - 0f, -6f * k, 4f * k); _leafRootR.localRotation = Quaternion.Euler(84f * k, 8f * k, -5f * k);
                return;
            }
            float hit = Mathf.Clamp01(1 - (t - _doorHitT) / .2f);
            float lean = (1 - hp) * 2.5f;      // 越打越往里凹
            _leafRootL.localRotation = Quaternion.Euler(lean + hit * 1.5f * Mathf.Sin(t * 70), -(1 - hp) * 4f, 0);
            _leafRootR.localRotation = Quaternion.Euler(lean + hit * 1.5f * Mathf.Sin(t * 70 + 1), (1 - hp) * 4f, 0);
        }

        void Hall(Evil5State E, float t)
        {
            if (E.HallDown && !_hallDown) _hallDown = true;
            foreach (var H in _hall)
            {
                var s = H.S;
                if (s.Hp < H.LastHp - .5f && t - H.HitT > .15f) { H.HitT = t; var b = s.Boxes[0]; TownKit.Hit(s, new Vec3(s.X, (b.Y0 + b.Y1) * .5f, s.Z)); }
                H.LastHp = s.Hp;
                if (s.State != H.Shown)
                {
                    if (s.State == StructState.Destroyed) { H.Rubble.gameObject.SetActive(true); TownKit.Collapse(s, H.Root.gameObject, true); }
                    H.Shown = s.State;
                }
                // 殿塌后殿身整座倒了: 只留瓦砾, 不再画浮在半空的裂纹 / 破洞
                H.Cracks.gameObject.SetActive(!_hallDown && s.State == StructState.Damaged);
                H.Hole.gameObject.SetActive(!_hallDown && s.State == StructState.Destroyed && !s.Name.EndsWith("台基"));
            }
        }

        void Core(Evil5State E, float t)
        {
            var c = E.Core; if (_core == null || c == null) return;
            if (c.Hp < _coreLastHp - .5f) _coreHitT = t; _coreLastHp = c.Hp;
            if (E.CoreDown)
            {
                if (!_coreDown) { _coreDown = true; _coreGem.gameObject.SetActive(false); _coreRingB.gameObject.SetActive(false); if (_coreBurst != null) _coreBurst.Play(); TownKit.Smoke(_core, new Vector3(0, 1.5f, 0), 3f, false); }
                SetC(_coreRingMat, new Color(.25f, .1f, .06f, .5f)); return;
            }
            float k = Mathf.Clamp01(c.Hp / Mathf.Max(1, c.MaxHp)), hit = Mathf.Clamp01(1 - (t - _coreHitT) / .2f);
            _coreGem.localRotation = Quaternion.Euler(45, t * 50f, 35.3f);
            _coreGem.localPosition = new Vector3(hit * .15f * Mathf.Sin(t * 80), CityPlan.CoreY0 + CityPlan.CoreH * .5f + .25f * Mathf.Sin(t * 1.4f), 0);
            SetC(_coreMat, Color.Lerp(new Color(1f, .3f, .15f), new Color(1f, .82f, .42f), k) * (1.6f + .5f * Mathf.Sin(t * 3f)) + Color.white * hit * 2.5f);
            _coreRingA.localRotation = Quaternion.Euler(90, -t * 25f, 0);
            _coreRingB.localRotation = Quaternion.Euler(20 + 15 * Mathf.Sin(t * .7f), t * 90f, 0) * Quaternion.Euler(90, 0, 0);
            SetC(_coreRingMat, new Color(1f, .78f, .35f, (.55f + .3f * Mathf.Sin(t * 2f)) * (.4f + .6f * k) + hit * .4f));
        }

        void Rein(Evil5State E, float st, float t)
        {
            if (E.LastReinT > _reinSeen + .01f)
            {
                _reinSeen = E.LastReinT; _reinT0 = t; var rnd = new System.Random((int)(E.LastReinT * 10));
                for (int i = 0; i < _rein.Length; i++)
                {
                    var to = CityPlan.ReinFrom + new Vec3((i - _rein.Length * .5f) * 8 + (float)(rnd.NextDouble() - .5) * 6, (float)(rnd.NextDouble() - .5) * 8, (float)(rnd.NextDouble() - .5) * 10);
                    _reinA[i] = U.V(to + new Vec3((float)(rnd.NextDouble() - .5) * 60, 90 + (float)rnd.NextDouble() * 40, -300 - (float)rnd.NextDouble() * 120)); _reinB[i] = U.V(to);
                }
            }
            float k = (t - _reinT0) / 2.4f;
            for (int i = 0; i < _rein.Length; i++)
            {
                float ki = k - i * .04f; bool on = ki > 0 && ki < 1.15f;
                if (_rein[i].gameObject.activeSelf != on) _rein[i].gameObject.SetActive(on);
                if (!on) continue;
                float a = Mathf.Clamp01(ki), b = Mathf.Clamp01(ki - .22f);
                var pa = Vector3.Lerp(_reinA[i], _reinB[i], a * (2 - a)); var pb = Vector3.Lerp(_reinA[i], _reinB[i], b * (2 - b));
                Stretch(_rein[i], pb, pa, ki > 1 ? .5f * (1.15f - ki) / .15f : .5f);
            }
        }
    }
}
