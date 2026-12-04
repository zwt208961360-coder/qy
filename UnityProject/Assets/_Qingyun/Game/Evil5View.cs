using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 邪道第五章「皇城」的动态外观(只读 Sim.Evil5): 护城大阵罩(受击闪光 / 崩碎)、三座阵眼(光柱连阵罩, 碎了倾倒下沉)、
    /// 守城器械(床弩 / 符箭塔 / 法炮: 转向瞄准, 红色瞄准线 / 落点红圈, 拆毁后焦黑歪倒冒烟)、器械射出的弩箭 / 符箭 / 炮弹(对象池)、
    /// 正阳门门扇(受击震动, 破门时向城内倒下)、破口光圈(守住进度)、北面天际飞来的援兵剑光、远空两位元婴斗法(青光 vs 血光, 交击闪光后隔几息才传来闷雷)。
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
        // 阵眼
        sealed class Eye { public Structure S; public Transform Root, Stele, Beam, Ring, GroundRing; public Material Glyph, BeamMat, RingMat; public bool Down; public float DownT, LastHp, HitT; public Vector3 Base; }
        readonly Eye[] _eyes = new Eye[3];
        // 器械
        sealed class Mach { public SiegeMachine M; public Transform Root, Head, Flash, Danger; public LineRenderer Aim; public Material DangerMat; public bool Wreck; public int Fired; public float FireT = -9, LastHp; public Quaternion Rest; }
        readonly List<Mach> _mach = new List<Mach>();
        // 飞矢
        sealed class Shot { public Transform Root; public GameObject Bolt, Arrow, Ball; }
        Shot[] _shots;
        // 门扇
        Transform _leafL, _leafR, _leafRootL, _leafRootR; Material _leafMat; float _doorFallT = -1, _doorLastHp, _doorHitT = -9;
        // 破口
        Transform _hold, _holdPillar; Material _holdMat, _pillarMat;
        // 援兵剑光
        readonly Transform[] _rein = new Transform[8]; readonly Vector3[] _reinA = new Vector3[8], _reinB = new Vector3[8]; float _reinSeen = -99, _reinT0 = -99;
        // 远空斗法
        Transform _orbG, _orbR, _clash, _skyGlow; Material _orbRMat, _clashMat, _skyMat;
        readonly Transform[] _trailG = new Transform[10], _trailR = new Transform[10]; readonly Vector3[] _histG = new Vector3[10], _histR = new Vector3[10];
        float _histT, _clashT = -99, _rumbleT = -1; int _cycle = -1; float _deadRT = -1;

        static Vector3 DuelCenter => W(0, 215, -560);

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

        static Texture2D HexTex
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
            var E = sim.Evil5; _for = E; _mach.Clear(); _domeWas = true; _domeFallT = -1; _doorFallT = -1; _reinSeen = E.LastReinT; _reinT0 = -99; _cycle = -1; _deadRT = -1; _rumbleT = -1;

            // —— 护城大阵罩 ——
            _domeMat = Art.GlowTex(HexTex, new Color(1f, .78f, .38f, .12f)); _domeMat.mainTextureScale = new Vector2(20, 9);
            _dome = Part("dome", t, _sphere, _domeMat, U.V(CityPlan.DomeC), new Vector3(CityPlan.DomeRX * 2, CityPlan.DomeH * 2, CityPlan.DomeRZ * 2));
            _shards = MakeShards(t);

            // —— 阵眼 ——
            for (int i = 0; i < 3; i++)
            {
                var s = E.Eyes[i]; if (s == null) { _eyes[i] = null; continue; }
                var e = _eyes[i] = new Eye { S = s, LastHp = s.Hp };
                var b = W(s.X, 0, s.Z); e.Base = b;
                e.Root = Prim.Empty("eye" + i, t).transform; e.Root.position = b;
                Part("plinth", e.Root, _cube, _stone, new Vector3(0, .3f, 0), new Vector3(8.5f, .6f, 8.5f));
                Part("plinth2", e.Root, _cube, _stone, new Vector3(0, .8f, 0), new Vector3(6f, .5f, 6f));
                e.Stele = Prim.Empty("stele", e.Root).transform; e.Stele.localPosition = new Vector3(0, 1.05f, 0);
                Part("body", e.Stele, _cube, _jade, new Vector3(0, 3.9f, 0), new Vector3(2.8f, 7.8f, 2.8f));
                Part("cap", e.Stele, _cube, _jade, new Vector3(0, 8.1f, 0), new Vector3(2.1f, 2.1f, 2.1f), Quaternion.Euler(45, 45, 0));
                e.Glyph = Mats.Glow(new Color(1f, .8f, .35f), 2.4f);
                for (int f = 0; f < 4; f++)
                {
                    var r = Quaternion.Euler(0, f * 90, 0);
                    Part("glyph", e.Stele, _cube, e.Glyph, r * new Vector3(0, 4.2f, 1.42f), new Vector3(.5f, 5.6f, .06f), r);
                    for (int k = 0; k < 4; k++) Part("rune", e.Stele, _cube, e.Glyph, r * new Vector3(0, 1.8f + k * 1.6f, 1.43f), new Vector3(1.3f, .14f, .05f), r);
                }
                e.Ring = FlatRing("halo", e.Root, out e.RingMat, new Color(1f, .78f, .35f, .7f)); e.Ring.localPosition = new Vector3(0, 11f, 0); e.Ring.localScale = new Vector3(7, 7, 1);
                Material gm; e.GroundRing = FlatRing("groundRing", e.Root, out gm, new Color(1f, .7f, .3f, .35f)); e.GroundRing.localPosition = new Vector3(0, .12f, 0); e.GroundRing.localScale = new Vector3(26, 26, 1);
                e.BeamMat = Mats.Glow(new Color(1f, .8f, .4f, .5f), 1.8f);
                e.Beam = Part("beam", t, _cyl, e.BeamMat, Vector3.zero, Vector3.one);
                var top = b + new Vector3(0, 10.5f, 0); var dc = U.V(CityPlan.DomeC);
                var hd = new Vector3(top.x - dc.x, 0, top.z - dc.z).normalized; const float el = .55f;
                var hitP = dc + new Vector3(hd.x * CityPlan.DomeRX * Mathf.Cos(el), CityPlan.DomeH * Mathf.Sin(el), hd.z * CityPlan.DomeRZ * Mathf.Cos(el));
                Stretch(e.Beam, top, hitP, 1.1f);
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

            // —— 破口光圈 ——
            _hold = FlatRing("holdRing", t, out _holdMat, new Color(1f, .3f, .25f, .6f)); _hold.position = U.V(CityPlan.Breach) + new Vector3(0, .15f, 0); _hold.localScale = new Vector3(E5.HOLD_R * 2, E5.HOLD_R * 2, 1);
            _pillarMat = Mats.Glow(new Color(1f, .3f, .2f, .3f), 1.6f);
            _holdPillar = Part("holdPillar", t, _cyl, _pillarMat, U.V(CityPlan.Breach) + new Vector3(0, 20, 0), new Vector3(3f, 20, 3f));

            // —— 援兵剑光 ——
            for (int i = 0; i < _rein.Length; i++) { _rein[i] = Part("rein" + i, t, _cyl, _cyan, Vector3.zero, Vector3.zero); _rein[i].gameObject.SetActive(false); }

            // —— 远空斗法 ——
            var duel = Prim.Empty("duel", t).transform;
            _skyMat = Mats.Glow(new Color(1f, .7f, .5f, .12f), 1.2f); _skyGlow = Part("skyGlow", duel, _quad, _skyMat, DuelCenter, Vector3.one * 220);
            _orbG = Part("qing", duel, _quad, _cyan, DuelCenter, Vector3.one * 16);
            _orbRMat = Mats.Glow(new Color(1f, .16f, .1f), 3f); _orbR = Part("xue", duel, _quad, _orbRMat, DuelCenter, Vector3.one * 16);
            _clashMat = Mats.Glow(new Color(1f, .95f, .8f), 4f); _clash = Part("clash", duel, _quad, _clashMat, DuelCenter, Vector3.zero);
            for (int i = 0; i < _trailG.Length; i++)
            {
                float k = 1f - i / (float)_trailG.Length;
                _trailG[i] = Part("tq", duel, _quad, _cyan, DuelCenter, Vector3.one * 11 * k); _trailR[i] = Part("tr", duel, _quad, _orbRMat, DuelCenter, Vector3.one * 11 * k);
                _histG[i] = _histR[i] = DuelCenter;
            }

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
            Hold(E, t);
            Rein(E, st, t);
            Duel(sim, E, t, camRot);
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
            if (down && !e.Down) { e.Down = true; e.DownT = t; e.Beam.gameObject.SetActive(false); e.Ring.gameObject.SetActive(false); e.GroundRing.gameObject.SetActive(false); TownKit.Smoke(e.Root, new Vector3(0, 1.5f, 0), 3.5f, false); }
            if (e.Down)
            {
                float k = Mathf.Clamp01((t - e.DownT) / 1.6f); k = k * k;
                e.Stele.localRotation = Quaternion.Euler(k * 24f, 0, k * 9f); e.Stele.localPosition = new Vector3(k * .8f, 1.05f - k * 3.4f, 0);
                SetC(e.Glyph, new Color(.15f, .1f, .08f) * (1 - k));
                return;
            }
            float hp = Mathf.Clamp01(s.Hp / Mathf.Max(1, s.MaxHp)), hit = Mathf.Clamp01(1 - (t - e.HitT) / .25f);
            var c = Color.Lerp(new Color(1f, .25f, .15f), new Color(1f, .8f, .35f), hp) * (1.6f + .4f * Mathf.Sin(t * 3 + e.Base.x)) + Color.white * hit * 2f;
            SetC(e.Glyph, c);
            e.Stele.localPosition = new Vector3(hit * .12f * Mathf.Sin(t * 90), 1.05f, 0);
            e.Ring.localRotation = Quaternion.Euler(90, t * 40f, 0); e.Ring.localPosition = new Vector3(0, 11f + Mathf.Sin(t * 1.5f) * .4f, 0);
            bool feed = E.DomeOn; e.Beam.gameObject.SetActive(feed);
            if (feed) SetC(e.BeamMat, new Color(1f, .8f, .4f, (.35f + .15f * Mathf.Sin(t * 4 + e.Base.x)) * (.5f + .5f * hp) + E.DomeFlash * .3f));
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

        void Hold(Evil5State E, float t)
        {
            bool on = E.Phase >= 2;
            _hold.gameObject.SetActive(on); _holdPillar.gameObject.SetActive(on);
            if (!on) return;
            float k = Mathf.Clamp01(E.HoldT / Mathf.Max(.1f, E5.HOLD_T));
            Color c = E.HoldContested ? new Color(.5f, .75f, 1f) : new Color(1f, .3f, .22f);
            if (E.Won) c = new Color(1f, .75f, .35f);
            SetC(_holdMat, new Color(c.r, c.g, c.b, .45f + .3f * k + .15f * Mathf.Sin(t * (E.HoldContested ? 12 : 4))));
            _hold.localRotation = Quaternion.Euler(90, t * 20, 0);
            SetC(_pillarMat, new Color(c.r, c.g * .8f, c.b * .8f, .08f + .3f * k));
            _holdPillar.localScale = new Vector3(2f + 4f * k, 20f, 2f + 4f * k);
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

        void Duel(Sim sim, Evil5State E, float t, Quaternion camRot)
        {
            var C = DuelCenter;
            const float cyc = 6.8f; int cycle = Mathf.FloorToInt(t / cyc); float u = t / cyc - cycle;
            float sep = 1f; if (u > .78f && u < .92f) sep = 1f - Mathf.SmoothStep(0, 1, (u - .78f) / .1f); else if (u >= .92f) sep = Mathf.SmoothStep(0, 1, (u - .92f) / .08f);
            float a = t * .55f;
            var off = new Vector3(Mathf.Cos(a) * 70, Mathf.Sin(t * 1.1f) * 22, Mathf.Sin(a) * 24) * sep;
            var g = C + off + new Vector3(0, Mathf.Sin(t * 2.3f) * 6, 0); var r = C - off + new Vector3(0, Mathf.Cos(t * 2.1f) * 6, 0);
            bool redDead = E.Fail == "time";
            if (redDead) { if (_deadRT < 0) _deadRT = t; float k = Mathf.Clamp01((t - _deadRT) / 3.5f); g = Vector3.Lerp(C, U.V(new Vec3(0, 70, -90)), k * k); }
            _orbG.position = g; _orbR.position = r;
            _orbG.rotation = _orbR.rotation = _clash.rotation = _skyGlow.rotation = camRot;
            // 尾迹
            if (t - _histT > .06f)
            {
                _histT = t;
                for (int i = _histG.Length - 1; i > 0; i--) { _histG[i] = _histG[i - 1]; _histR[i] = _histR[i - 1]; }
                _histG[0] = g; _histR[0] = r;
            }
            for (int i = 0; i < _trailG.Length; i++) { _trailG[i].position = _histG[i]; _trailR[i].position = _histR[i]; _trailG[i].rotation = _trailR[i].rotation = camRot; _trailR[i].gameObject.SetActive(!redDead); }
            // 时限将至: 血光忽明忽暗; 超时: 血光熄灭
            float left = E5.TIME_LIMIT - sim.FightT;
            if (redDead) _orbR.gameObject.SetActive(false);
            else { _orbR.gameObject.SetActive(true); float dim = left < 60 ? .45f + .55f * Mathf.Abs(Mathf.Sin(t * 5f)) : 1f; SetC(_orbRMat, new Color(1f, .16f, .1f) * 3f * dim); _orbR.localScale = Vector3.one * (14f + 3f * Mathf.Sin(t * 7)) * (left < 60 ? .8f : 1f); }
            _orbG.localScale = Vector3.one * (14f + 3f * Mathf.Sin(t * 6.3f));
            // 交击: 闪光 + 天幕泛白, 几息后闷雷
            if (!redDead && cycle != _cycle && u > .86f) { _cycle = cycle; _clashT = t; _rumbleT = t + 3.2f; }
            float f = Mathf.Clamp01(1 - (t - _clashT) / .7f);
            _clash.position = (g + r) * .5f; _clash.localScale = Vector3.one * (f * f * 75f);
            SetC(_skyMat, new Color(1f, .75f, .55f, .07f + f * .35f));
            if (_rumbleT > 0 && t >= _rumbleT) { _rumbleT = -1; if (GameAudio.Instance != null) GameAudio.Instance.Play("wave", .22f); }
        }
    }
}
