using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    public static class MeshLib
    {
        static Mesh _cone;
        public static Mesh Cone()
        {
            if (_cone != null) return _cone;
            const int N = 16; var v = new Vector3[N + 2]; var tri = new List<int>();
            v[0] = new Vector3(0, 1, 0); v[1] = Vector3.zero;
            for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2 / N; v[i + 2] = new Vector3(Mathf.Cos(a) * .5f, 0, Mathf.Sin(a) * .5f); }
            for (int i = 0; i < N; i++) { int a = i + 2, b = (i + 1) % N + 2; tri.Add(0); tri.Add(b); tri.Add(a); tri.Add(1); tri.Add(a); tri.Add(b); }
            _cone = new Mesh { name = "cone", vertices = v, triangles = tri.ToArray() }; _cone.RecalculateNormals(); _cone.RecalculateBounds(); return _cone;
        }
        public static GameObject MakeCone(Transform parent, Material m, Vector3 pos, Vector3 scale)
        {
            var g = new GameObject("cone"); g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = Cone(); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g;
        }
    }

    public struct Look { public int Robe, Trim, Hair, Headband, Outer, Belt; public bool Female, LongHair, Beard, Heavy, Elder, Hunch; public float Scale; public string HairStyle; }

    /// <summary>统一的三尺青锋: 收锋剑身 + 剑脊 + 护手 + 缠柄 + 剑首 + 剑穗。原点在握柄, 剑尖朝 +z。</summary>
    public static class SwordArt
    {
        public static GameObject Build(Transform parent, string name, Color blade, Color metal, float len = 1f, bool glow = true, Material bladeMat = null, Material metalMat = null)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            var bm = bladeMat != null ? bladeMat : Mats.Toon(Color.white, .6f, glow ? new Color(blade.r * .4f, blade.g * .5f, blade.b * .62f) : new Color(0f, 0f, 0f), .95f);
            var hm = metalMat != null ? metalMat : Mats.Toon(Color.white, .45f, new Color(.05f, .04f, .015f));
            float L = len; float z = 0f;
            float[] segLen = { .40f, .34f, .30f };
            float[] segW = { .082f, .07f, .052f };
            for (int i = 0; i < 3; i++)
            {
                float sl = segLen[i] * L;
                var m = LP.Block(new Vector3(segW[i] * L, .03f * L, sl), i == 2 ? .16f : .84f, blade);
                LP.Part("blade" + i, g.transform, m, bm, new Vector3(0, 0, z + sl * .5f));
                z += sl;
            }
            LP.Part("ridge", g.transform, LP.Block(new Vector3(.013f * L, .014f * L, z - .1f * L), 1f, new Color(blade.r * .82f, blade.g * .88f, Mathf.Min(1f, blade.b * 1.05f))), bm, new Vector3(0, .018f * L, z * .48f));
            LP.Part("guard", g.transform, LP.Block(new Vector3(.21f * L, .034f * L, .05f * L), .92f, metal), hm, new Vector3(0, 0, -.01f * L));
            LP.Part("grip", g.transform, LP.Block(new Vector3(.04f * L, .044f * L, .185f * L), .95f, new Color(.16f, .09f, .07f)), hm, new Vector3(0, 0, -.13f * L));
            for (int i = 0; i < 3; i++)
                LP.Part("wrap" + i, g.transform, LP.Block(new Vector3(.046f * L, .048f * L, .015f * L), 1f, new Color(.6f, .5f, .32f)), hm, new Vector3(0, 0, (-.065f - i * .052f) * L));
            Prim.Make(PrimitiveType.Sphere, g.transform, hm, new Vector3(0, 0, -.245f * L), Vector3.one * (.058f * L), "pommel");
            var tas = Prim.Make(PrimitiveType.Cylinder, g.transform, Mats.Toon(new Color(.62f, .16f, .18f), .3f, new Color(.1f, .02f, .02f)), new Vector3(0, -.075f * L, -.25f * L), new Vector3(.012f * L, .07f * L, .012f * L), "tassel");
            tas.transform.localRotation = Quaternion.Euler(0, 0, 6f);
            return g;
        }
    }

    public partial class ActorView
    {
        public GameObject Root; public Actor A;
        GameObject _body; Transform _armL, _armR, _legL, _legR, _head, _torso;
        GameObject _sword, _jade, _qiShell, _puff, _bind, _fpHands, _fpPose, _rideSword;
        LineRenderer[] _bindLines; Camera _fpCamera;
        TextMesh _name; Transform _nameT, _hpBg, _hpFg;
        Material _qiMat, _jadeMat, _swordMat, _puffMat, _bodyMat, _ghostMat; bool _ghost, _hl;
        static MaterialPropertyBlock _hlBlock;
        static readonly int IdOutlineColor = Shader.PropertyToID("_OutlineColor"), IdOutlineWidth = Shader.PropertyToID("_OutlineWidth"), IdRimColor = Shader.PropertyToID("_RimColor"), IdRimAmt = Shader.PropertyToID("_RimAmt");
        /// <summary>神识高亮敌方轮廓: 身体各渲染器挂一个共用 MaterialPropertyBlock(红描边加粗 + 红边缘光); 取消时清掉。只在状态变化时写。</summary>
        void SenseOutline(bool on)
        {
            if (on && _hlBlock == null)
            {
                _hlBlock = new MaterialPropertyBlock();
                _hlBlock.SetColor(IdOutlineColor, new Color(1f, .22f, .16f, 1f)); _hlBlock.SetFloat(IdOutlineWidth, 1.4f);
                _hlBlock.SetColor(IdRimColor, new Color(1.4f, .25f, .18f, 1f)); _hlBlock.SetFloat(IdRimAmt, 1.1f);
            }
            foreach (var r in _bodyRenders) if (r != null) r.SetPropertyBlock(on ? _hlBlock : null);
        }
        // 每帧状态缓存: 只在变化时才写 GameObject/Renderer/材质(省掉大量原生调用)
        int _rState = -1; Color _puffC = new Color(-1, 0, 0), _swordC = new Color(-1, 0, 0), _jadeC = new Color(-1, 0, 0), _qiC = new Color(-1, 0, 0), _ghostC = new Color(-1, 0, 0);
        static readonly Vector3[] _coil = new Vector3[49];
        static Shader _ghostSh; static bool _ghostShLoaded; static Material _bindLineMat;
        static Material BindLineMat() { if (_bindLineMat == null) _bindLineMat = new Material(Shader.Find("Sprites/Default")); return _bindLineMat; }      // 束缚灵索共用一份(颜色走顶点色)
        static void Act(GameObject g, bool on) { if (g.activeSelf != on) g.SetActive(on); }
        // VRM 真人比例模型(替换程序低模身体): 沿用程序骨架的摆动角度驱动 VRM 骨骼
        GameObject _vrm; readonly List<Renderer> _fpHandSmrs = new List<Renderer>(); VrmPose _pose; Transform _vHead; Vector3 _headScale = Vector3.one; float _poseW; Transform _vArmL, _vArmR, _vLegL, _vLegR; Quaternion _rArmL, _rArmR, _rLegL, _rLegR; readonly Dictionary<Renderer, Material[]> _origMats = new Dictionary<Renderer, Material[]>();
        List<Renderer> _bodyRenders = new List<Renderer>();
        float _phase, _deadK, _qiFlash, _puffK; bool _hunched;
        public float QiFlash { set { _qiFlash = Mathf.Max(_qiFlash, value); } }

        public static Look LookOf(Actor a)
        {
            if (a.DecoyOf != null) a = a.DecoyOf;      // 匿众纱影子: 按本人的外观画
            Look sl; if (SiegeLooks.TryLook(a, out sl)) return sl;      // 邪道第五章 皇城的有名角色(SiegeLooks.cs)
            switch (a.Tag)      // 邪道线角色(campaign): 按 ActorSpec.Look 取外观
            {
                case "mohan": return new Look { Robe = 0x1e1014, Trim = 0xa8242c, Hair = 0x0c0a0c, Headband = 0x8a1c22, Belt = 0x5a1418, Outer = 0x180c10 };      // 墨寒: 黑红劲装
                case "hansong": return new Look { Robe = 0x2f5f9a, Trim = 0xe8efff, Hair = 0x1a1a22, Belt = 0x22446e };
                case "suzhi": return new Look { Robe = 0x3a6aa8, Trim = 0xf2f6ff, Hair = 0x16161e, Female = true, LongHair = true, HairStyle = "long", Scale = .96f };
                case "mingdeng": return new Look { Robe = 0xb8742a, Trim = 0xe8c060, Hair = 0xefc9ab, Outer = 0x9a3a1c, Belt = 0x6a3a1a, HairStyle = "bald", Scale = 1.04f };      // 光头 + 赭黄袈裟(念珠见 EvilLooks)
                case "linchuan": return new Look { Robe = 0x2f5f9a, Trim = 0xe8efff, Hair = 0x201812, Headband = 0xe8efff };
                case "qinyue": return new Look { Robe = 0x284f86, Trim = 0xdfe8ff, Hair = 0x121218, Heavy = true, Scale = 1.05f };
                case "bailu": return new Look { Robe = 0xdfe8f6, Trim = 0x2f5f9a, Hair = 0x14141c, Female = true, LongHair = true, HairStyle = "long", Scale = .95f };
                case "blood_crow": return new Look { Robe = 0x241619, Trim = 0x8f252d, Hair = 0x120b0b };
                // 符箓两派(Sim.Fulu.cs): 龙虎坛黄袍红边, 冥约会墨绿袍骨白边; 兵马: 护坛兵土金甲、雷兵青白甲、骨卒骨白; 上坛天将亮金甲、高大、带光(光在 FuluFx.OnHeaven)
                case "longhu": return new Look { Robe = Sects.Robe("longhu"), Trim = Sects.Trim("longhu"), Hair = 0x16161a, Headband = 0x2a2a30, Belt = 0x8a2020 };
                case "mingyue": return new Look { Robe = Sects.Robe("mingyue"), Trim = Sects.Trim("mingyue"), Hair = 0x0c0e0c, Outer = 0x151a16, Belt = 0x6a705a };
                case "fl_shield": return new Look { Robe = 0xc8a040, Trim = 0xfff0b0, Hair = 0x3a2a10, Heavy = true, Scale = 1.08f };
                case "fl_thunder": return new Look { Robe = 0x5a8ac0, Trim = 0xd8f0ff, Hair = 0x1a2230, Heavy = true, Outer = 0x2a4a70, Scale = 1.04f };
                case "fl_bone": return new Look { Robe = 0xd8d4c0, Trim = 0x8a8a70, Hair = 0xc8c4b0, Scale = .86f };
                case "fl_general": return new Look { Robe = 0xa02a1a, Trim = 0xffd860, Hair = 0x1a1008, Heavy = true, Outer = 0x6a4a10, Scale = 1.2f };      // 神将(只出自法坛): 红袍金甲, 比护坛兵高一头
                case "fl_heaven": return new Look { Robe = 0xf2c838, Trim = 0xfff6d0, Hair = 0x1a1206, Headband = 0xffe070, Heavy = true, Outer = 0xd89a20, Belt = 0xb02018, Scale = 1.4f };      // 上坛天将(只出自能请上坛的法坛): 通身亮金甲、白金镶边, 比神将还高半头; 背后金光圈见 FuluFx
                case "fl_shade": return new Look { Robe = 0x1a1c1a, Trim = 0x4a4e44, Hair = 0x0a0a0a, Scale = .96f };      // 影卒(只出自契坛): 没有脸的黑影
            }
            if (!string.IsNullOrEmpty(a.Sect) && (a.Kind == "player" || a.Kind == "fighter")) return new Look { Robe = Sects.Robe(a.Sect), Trim = Sects.Trim(a.Sect), Hair = 0x1a1a22 };   // net: 按门派配色(联机房间选门派)
            switch (a.Kind)
            {
                case "player": return new Look { Robe = 0x2f5f9a, Trim = 0xe8efff, Hair = 0x1a1a22 };
                case "junior": return new Look { Robe = 0x2f5f9a, Trim = 0xe8efff, Hair = 0x1a1a22, Scale = .95f };
                case "zhaoling": return new Look { Robe = 0x9a2e2e, Trim = 0xe0b050, Hair = 0x22160f };
                case "puppet": return new Look { Robe = 0x8a6a3c, Trim = 0x5a4020, Hair = 0x6a4a28 };
                case "lin": return new Look { Robe = 0x3aa093, Trim = 0xf4fff8, Hair = 0x16202a, Female = true, LongHair = true, HairStyle = "long", Scale = .97f };
                case "yanwu": return new Look { Robe = 0x4a2a6e, Trim = 0xa070d0, Hair = 0x101018 };
                case "xueying": return new Look { Robe = 0x7a1a28, Trim = 0xd04050, Hair = 0x180808 };
                case "guishou": return new Look { Robe = 0x30303e, Trim = 0x8a8aa8, Hair = 0x0c0c10 };
                case "blood_bird": return new Look { Robe = 0x241619, Trim = 0x8f252d, Hair = 0x120b0b };
                case "phantom_bird": return new Look { Robe = 0x2a5a8a, Trim = 0x8fd0ff, Hair = 0x1a3050 };      // 羽灯幻化的鸟妖(fengyu): 半透明幽蓝, 材质见 ActorView.Fengyu.cs
            }
            return a.Team == Team.Player ? new Look { Robe = 0x2f5f9a, Trim = 0xe8efff, Hair = 0x1a1a22 } : new Look { Robe = 0x553377, Trim = 0xb090d0, Hair = 0x14101a };
        }

        void AddBloodBird(Transform p)
        {
            var feather = Mats.Toon(new Color(.16f, .1f, .12f), .7f, new Color(.12f, .015f, .02f), .5f);
            var red = Mats.Glow(new Color(.48f, .035f, .045f), .55f);
            Prim.Make(PrimitiveType.Sphere, p, feather, new Vector3(0, 1.2f, 0), new Vector3(.7f, 1f, .58f), "avian torso");
            Prim.Make(PrimitiveType.Sphere, p, feather, new Vector3(0, 2.12f, .04f), new Vector3(.48f, .5f, .48f), "avian head");
            var beak = MeshLib.MakeCone(p, Mats.Solid(new Color(.84f, .48f, .12f)), new Vector3(0, 2.04f, .42f), new Vector3(.2f, .38f, .2f));
            beak.transform.localRotation = Quaternion.Euler(90, 0, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                var wing = Prim.Make(PrimitiveType.Cube, p, feather, new Vector3(side * .72f, 1.48f, -.02f), new Vector3(.34f, .16f, 1.15f), "wing");
                wing.transform.localRotation = Quaternion.Euler(0, side * -12, side * -27);
                for (int f = 0; f < 4; f++)
                {
                    var plume = Prim.Make(PrimitiveType.Cube, p, f % 2 == 0 ? red : feather,
                        new Vector3(side * (1.0f + f * .16f), 1.3f - f * .08f, -.22f - f * .2f),
                        new Vector3(.2f, .1f, .82f), "flight feather");
                    plume.transform.localRotation = Quaternion.Euler(0, side * -16, side * -36);
                }
                Prim.Make(PrimitiveType.Cube, p, Mats.Solid(new Color(.62f, .32f, .12f)), new Vector3(side * .2f, .32f, .13f), new Vector3(.11f, .38f, .12f), "leg");
                for (int c = 0; c < 3; c++) Prim.Make(PrimitiveType.Cube, p, Mats.Solid(new Color(.8f, .55f, .2f)),
                    new Vector3(side * (.08f + c * .12f), .12f, .3f + (c == 1 ? .12f : 0)), new Vector3(.06f, .07f, .34f), "talon");
            }
            Prim.Make(PrimitiveType.Sphere, p, Mats.Solid(new Color(1f, .58f, .08f)), new Vector3(0, 2.17f, .27f), Vector3.one * .09f, "eye");
        }

        static Mesh _puffM;
        public static Mesh PuffMesh() { return _puffM ?? (_puffM = LP.CloudField(77, 1, 0f, 1.1f, 1.1f, .6f, new Color(.9f, .97f, 1f), new Color(.35f, .5f, .58f), 0f)); }
        public bool ShowHp = true; public float DebugPhase = -1f;
        public ActorView(Actor a, Transform parent, Look? lk = null)
        {
            A = a; var L = lk.HasValue ? lk.Value : LookOf(a); float sc = a.Kind == "puppet" ? 1.1f : L.Scale > .1f ? Mathf.Clamp(L.Scale, .75f, 1.25f) : 1f;
            Root = new GameObject("Actor_" + a.Name); Root.transform.SetParent(parent, false);
            _body = Prim.Empty("body", Root.transform); _body.transform.localScale = Vector3.one * sc;
            var bodyMat = _bodyMat = Mats.Toon(Color.white, .38f, null, .42f);
            if (!_ghostShLoaded) { _ghostShLoaded = true; _ghostSh = Shader.Find("Qingyun/Ghost"); } _ghostMat = _ghostSh != null ? new Material(_ghostSh) : null;
            _hunched = L.Hunch;
            if (a.Kind == "blood_bird" || a.Kind == Sim.PhantomKind)
            {
                // 妖禽不是人形: 不搭人体, 用专门的低模禽类; 肢体变量指向占位节点以免动画空引用
                Transform wl, wr; BirdArt.Build(_body.transform, bodyMat, out wl, out wr);
                _torso = Prim.Empty("torso", _body.transform).transform; _head = Prim.Empty("head", _body.transform).transform; _armL = Prim.Empty("armL", _body.transform).transform; _armR = Prim.Empty("armR", _body.transform).transform; _legL = Prim.Empty("legL", _body.transform).transform; _legR = Prim.Empty("legR", _body.transform).transform;
            }
            else
            {
                var rig = LP.Humanoid(_body.transform, U.Col(L.Robe), U.Col(L.Trim), U.Col(L.Hair), bodyMat, 1f, L.Female, L.LongHair, L.Beard || L.Elder, L.Heavy, L.HairStyle, L.Hunch,
                    L.Headband == 0 ? (Color?)null : U.Col(L.Headband), L.Outer == 0 ? (Color?)null : U.Col(L.Outer), L.Belt == 0 ? (Color?)null : U.Col(L.Belt));
                _torso = rig.Torso; _head = rig.Head; _armL = rig.ArmL; _armR = rig.ArmR; _legL = rig.LegL; _legR = rig.LegR;
                if (L.HairStyle == "bald") EvilLooks.Monk(_body.transform, rig.Head, bodyMat);      // 光头 + 念珠(campaign)
                CharModelSetup(a, L);      // 精致人物(ActorView.CharModel.cs): 有模型就替换低模, 否则保留
            }
            foreach (var r in _body.GetComponentsInChildren<Renderer>()) _bodyRenders.Add(r);
            FengyuSetup();      // fengyu: 羽灯鸟妖换半透明幽蓝材质(ActorView.Fengyu.cs)
            if (_cm == null && a.Kind == "player" && a.Tag != "mohan" && GameApp.I != null && System.IO.File.Exists(VrmLoader.DefaultPath)) GameApp.I.StartCoroutine(AttachVrm());

            _swordMat = Mats.Toon(new Color(.82f, .9f, 1f), .8f, new Color(.25f, .5f, .6f), 1f);
            _sword = Prim.Empty("carrySword", Root.transform);
            if (FabaoModels.Attach("sword_guard", _sword.transform, _swordMat, 1.3f) == null) SwordArt.Build(_sword.transform, "jian", Color.white, new Color(.82f, .66f, .28f), 1.3f, true, _swordMat);      // 法宝精模(FabaoModels.cs), 缺失时用旧程序网格

            _jadeMat = Mats.Glass(new Color(.4f, 1f, .75f, .45f));
            _jade = Prim.Make(PrimitiveType.Cylinder, Root.transform, _jadeMat, Vector3.zero, new Vector3(1.6f, .03f, 1.6f), "jade");
            _jade.transform.SetParent(Root.transform, false); FabaoModels.Replace(_jade, "jade_shield", _jadeMat, FabaoSkin.Follow.Jade, new Vector3(1.7f, .04f, 1.7f));
            _qiMat = Mats.Glass(new Color(.12f, .05f, .2f, .4f));
            _qiShell = Prim.Make(PrimitiveType.Sphere, Root.transform, _qiMat, Vector3.zero, Vector3.one, "qiShell"); FabaoModels.Replace(_qiShell, "qi_shell", _qiMat, FabaoSkin.Follow.Qi, Vector3.one);
            _puffMat = Scenery.Night ? Mats.ToonAlpha(new Color(1, 1, 1, .6f), .2f) : Mats.Glass(new Color(1, 1, 1, .6f), true);
            if (Scenery.Night) _puffMat.SetColor("_Emission", new Color(.3f, .4f, .45f));
            _puff = Prim.Empty("puff", Root.transform);
            if (Scenery.Night) { LP.Part("cloud", _puff.transform, PuffMesh(), _puffMat, new Vector3(0, .1f, 0), null, new Vector3(1.3f, .8f, 1.3f)); }
            else for (int i = 0; i < 5; i++) { float pa = i * 1.26f; var q = Prim.Make(PrimitiveType.Quad, _puff.transform, _puffMat, new Vector3(Mathf.Cos(pa) * .35f, 0, Mathf.Sin(pa) * .35f), Vector3.one * (1.1f + .2f * (i % 2)), "p"); q.transform.rotation = Quaternion.Euler(90, 0, 0); }
            _bind = Prim.Empty("bind", Root.transform);
            _bindLines = new LineRenderer[3];
            for (int i = 0; i < _bindLines.Length; i++)
            {
                var lineObj = new GameObject("bindingCoil" + i); lineObj.transform.SetParent(_bind.transform, false);
                var lr = lineObj.AddComponent<LineRenderer>(); lr.useWorldSpace = true; lr.loop = false; lr.positionCount = _coil.Length;
                lr.startWidth = .055f; lr.endWidth = .025f; lr.numCapVertices = 3; lr.numCornerVertices = 2;
                lr.sharedMaterial = BindLineMat();
                Color bc = i == 1 ? new Color(.8f, .55f, 1f, .8f) : new Color(.35f, .8f, 1f, .82f);
                lr.startColor = bc; lr.endColor = new Color(bc.r, bc.g, bc.b, .12f); _bindLines[i] = lr;
            }

            var ng = new GameObject("name"); ng.transform.SetParent(Root.transform, false); _nameT = ng.transform;
            _name = ng.AddComponent<TextMesh>(); _name.font = Fonts.Cjk; _name.anchor = TextAnchor.MiddleCenter; _name.alignment = TextAlignment.Center; _name.fontSize = 48; _name.characterSize = .04f; _name.text = a.Name;
            var nr = ng.GetComponent<MeshRenderer>(); if (_name.font != null) nr.sharedMaterial = _name.font.material;
            var bg = Mats.Glass(new Color(0, 0, 0, .6f)); var fg = Mats.Glass(a.Team == Team.Player ? new Color(.4f, 1f, .6f) : new Color(1f, .35f, .3f));
            _hpBg = Prim.Make(PrimitiveType.Quad, ng.transform, bg, new Vector3(0, -.3f, .01f), new Vector3(1.2f, .1f, 1)).transform;
            _hpFg = Prim.Make(PrimitiveType.Quad, ng.transform, fg, new Vector3(0, -.3f, 0), new Vector3(1.16f, .07f, 1)).transform;
        }

        public void Update(Sim sim, float dt, Camera cam, Actor observer, bool hideBody)
        {
            var a = A;
            bool sensed = observer != null && a != observer && SenseView.Shows(a) && sim.SenseSees(observer, a);      // 凡人默认不进神识显示(SenseView)
            bool ghost = sensed && a.Hid && _ghostMat != null;      // 神识: 云雾里的人只显示发光身影
            bool vis = !a.Gone && (!(a.Hid && a != observer) || ghost);
            Act(Root, vis); if (!vis) return;
            if (ghost != _ghost)
            {
                _ghost = ghost;
                foreach (var r in _bodyRenders) { if (r == null) continue; Material[] orig; if (_origMats.TryGetValue(r, out orig)) { if (ghost) { var gm = new Material[orig.Length]; for (int gi = 0; gi < gm.Length; gi++) gm[gi] = _ghostMat; r.sharedMaterials = gm; } else r.sharedMaterials = orig; } else r.sharedMaterial = ghost ? _ghostMat : _bodyMat; }
            }
            bool hl = sensed && !ghost && !a.Dead && a.Team != observer.Team;      // 神识: 范围内敌方高亮轮廓(描边 + 边缘光转红)
            if (hl != _hl) { _hl = hl; SenseOutline(hl); }
            if (ghost) { var gc = a.Team == observer.Team ? new Color(.35f, 1.3f, .6f, 1f) : new Color(1.5f, .35f, .3f, 1f); if (gc != _ghostC) { _ghostC = gc; _ghostMat.SetColor(IdColor, gc); } }
            Root.transform.position = U.V(a.Pos); Root.transform.rotation = U.YawRot(a.Yaw);
            // 倾斜回填
            Vec3 fwd = new Vec3(Mathf.Sin(a.Yaw), 0, Mathf.Cos(a.Yaw)), rg = new Vec3(Mathf.Cos(a.Yaw), 0, -Mathf.Sin(a.Yaw));
            float vf = a.Vel.Dot(fwd), vr = a.Vel.Dot(rg);
            if (AutoShot.ForceLean && a.IsPlayer) { vf = AutoShot.ForceVf; vr = AutoShot.ForceVr; }      // 截图: 固定飞行前冲/转弯姿势
            float tx = 0, tz = 0;
            if (a.Fly && !a.Dead) { tx = Mathf.Clamp(vf * .05f, -.45f, .75f) + .1f; tz = -Mathf.Clamp(vr * .04f, -.5f, .5f); }
            else if (!a.Dead) { tx = Mathf.Clamp(vf * .02f, -.15f, .25f); tz = -Mathf.Clamp(vr * .02f, -.15f, .15f); }
            float k = 1 - Mathf.Exp(-dt * 8);
            a.LeanX = Mathf.Lerp(a.LeanX, tx, k); a.LeanZ = Mathf.Lerp(a.LeanZ, tz, k);
            _deadK = Mathf.MoveTowards(_deadK, a.Dead ? 1 : 0, dt * 2.5f);
            _body.transform.localRotation = Quaternion.Euler(a.LeanX * Mathf.Rad2Deg + (_hunched ? 9f : 0f) + _deadK * 80f, 0, a.LeanZ * Mathf.Rad2Deg);
            _body.transform.localPosition = new Vector3(0, a.Fly && !a.Dead ? .1f : 0, _hunched ? -.045f : 0) + new Vector3(0, 0, -_deadK * .5f);
            // 肢体摆动
            float sp = a.Hspeed; _phase += dt * (3 + sp * 1.2f);
            if (DebugPhase >= 0) _phase = DebugPhase;      // 截图: 定格在步态某一相位(CharLineup charrun)
            float sw = a.OnGround && !a.Fly ? Mathf.Clamp01(sp / 5f) * 40f : 0f;
            _runK = Mathf.MoveTowards(_runK, a.OnGround && !a.Fly && !a.Dead && sp > 1.8f ? 1f : 0f, dt * 4f);      // 奔跑: 放开拄剑/剑指, 随身剑转到背后(SwordRest)
            _legL.localRotation = Quaternion.Euler(Mathf.Sin(_phase) * sw, 0, 0); _legR.localRotation = Quaternion.Euler(-Mathf.Sin(_phase) * sw, 0, 0);
            float armSw = Mathf.Sin(_phase) * sw * .8f; float armUp = 0;
            if (a.SlashT > 0) armUp = -90; else if (a.ShieldUp || a.CastT > 0 || a.CtlW != null) armUp = -70;
            _armR.localRotation = Quaternion.Euler(armUp != 0 ? armUp : -armSw, 0, 0); _armL.localRotation = Quaternion.Euler(a.ShieldUp && a.DefKind == DefKind.Jade ? -70 : armSw, 0, 0);
            bool riding0 = a.MergeT > 0;
            if (_vrm != null)
            {
                bool fp = hideBody && !riding0, on = !hideBody && !riding0;      // 第一人称: 隐藏整个身体, 只露出右手(剑指)
                int st = 4 | (on ? 1 : 0) | (fp ? 2 : 0) | (_fpHandSmrs.Count << 3);
                if (st != _rState) { _rState = st; foreach (var r in _bodyRenders) if (r != null) r.enabled = on; foreach (var r in _fpHandSmrs) if (r != null) r.enabled = fp; }
                if (_vHead != null) _vHead.localScale = _headScale;
            }
            else { int st = hideBody ? 0 : 1; if (st != _rState) { _rState = st; foreach (var r in _bodyRenders) if (r != null) r.enabled = !hideBody; } }
            MirrorVrm();
            UpdatePose(cam, hideBody, a);
            UpdateFirstPersonHands(cam, hideBody, a);
            CharModelUpdate(a);
            // 云
            _puffK = Mathf.MoveTowards(_puffK, a.Fly && !a.Dead ? 1 : 0, dt * 4);
            Act(_puff, _puffK > .02f && !ghost); _puff.transform.localPosition = new Vector3(0, .05f, 0); _puff.transform.localScale = Vector3.one * (.4f + .6f * _puffK);
            SetMat(_puffMat, new Color(1, 1, 1, a.CloudBroken ? .15f : .75f * _puffK), ref _puffC);
            _puff.transform.rotation = Quaternion.Euler(0, Time.time * 20f, 0);
            // 随身剑
            var sh = a.Def.Shield; bool showSword = a.Loadout.Guard && !a.Dead && Sects.UsesGuardSword(a);      // 随身剑青云独有, 其他门派画法力团
            ManaOrbUpdate(a, a.Loadout.Guard && !a.Dead && !showSword, dt);
            Act(_sword, showSword && !ghost);
            if (showSword)
            {
                if (a.ShieldUp && !sh.Broken)
                {
                    _sword.transform.position = U.V(sh.C); var dd = U.V(sh.Dir);
                    if (dd.sqrMagnitude > 1e-4f) _sword.transform.rotation = Quaternion.LookRotation(dd.normalized, Vector3.up);
                    _sword.transform.localScale = Vector3.one * .62f;
                }
                else if (Swinging) { }      // 近身斩挥剑中: 剑已握在左手(SwingPose)
                else if (_pose != null)
                {
                    // 拄剑: 剑尖朝下立在身体左前方, 柄端约及腰腹, 左手握柄(跟着身体倾斜, 否则左手够不着); 奔跑时转到背后斜挂
                    Vector3 rp; Quaternion rq; SwordRest(out rp, out rq);
                    _sword.transform.SetPositionAndRotation(rp, rq);
                    _sword.transform.localScale = Vector3.one * .62f;
                }
                else
                {
                    _sword.transform.position = Root.transform.TransformPoint(new Vector3(.34f, .83f, .04f));
                    _sword.transform.rotation = Root.transform.rotation * Quaternion.Euler(66f, 0f, -28f);
                    _sword.transform.localScale = Vector3.one * .48f;
                }
                var sc = sh.Broken ? new Color(.35f, .35f, .38f) : Color.Lerp(new Color(.82f, .88f, .95f), new Color(1f, .9f, .5f), sh.K * .5f); SetMat(_swordMat, sc, ref _swordC);
            }
            // 玉盾
            var jd = a.Def.Jade; bool showJade = a.Loadout.Jade && jd.K > .03f && !a.Dead;
            Act(_jade, showJade && !ghost);
            if (showJade)
            {
                _jade.transform.position = U.V(jd.C); _jade.transform.rotation = Quaternion.LookRotation(U.V(jd.F), U.V(jd.Up2)) * Quaternion.Euler(90, 0, 0);
                _jade.transform.localScale = new Vector3(1.7f, .04f, 1.7f) * jd.K; var c = new Color(.4f, Mathf.Lerp(.5f, 1f, jd.Q), .75f, jd.Broken ? .15f : .45f); if (c != _jadeC) { _jadeC = c; _jadeMat.color = c; }
            }
            // 黑煞真气罩 / 真气闪
            var qd = a.Def.Qi; _qiFlash = Mathf.Max(0, _qiFlash - dt);
            float qa = (a.Loadout.Qi ? qd.K * .4f : 0) + _qiFlash * 1.2f + qd.Pulse * 1.2f;
            bool showQi = qa > .02f && !a.Dead; Act(_qiShell, showQi && !ghost);
            if (showQi)
            {
                float R = Mathf.Max(1.0f, a.Loadout.Qi && qd.K > .05f ? sim.T.QiShield.R : 1.1f);
                _qiShell.transform.position = U.V(a.Chest); _qiShell.transform.localScale = Vector3.one * R * 2f;
                var qc = (qd.Pulse > 0 || _qiFlash > 0) ? new Color(.5f, .85f, 1f, Mathf.Clamp01(qa) * .6f) : new Color(.12f, .05f, .2f, Mathf.Clamp01(qa)); if (qc != _qiC) { _qiC = qc; _qiMat.color = qc; }
            }
            // 束缚: 三股灵索交错缠绕，随束缚剩余时间收紧并微微脉动。
            bool bound = a.Bind > 0 && !a.Dead; Act(_bind, bound && !ghost);
            if (bound && !ghost)
            {
                Vector3 center = U.V(a.Pos) + Vector3.up * .98f; float tight = Mathf.Lerp(.25f, .55f, Mathf.Clamp01(a.Bind / 2f));
                for (int j = 0; j < _bindLines.Length; j++)
                {
                    var lr = _bindLines[j]; float phase = Time.time * (2.2f + j * .3f) + j * Mathf.PI * 2f / 3f;
                    for (int n = 0; n < _coil.Length; n++)
                    {
                        float t = n / (float)(_coil.Length - 1); float ang = t * Mathf.PI * 5.5f + phase;
                        float radius = tight + .12f * Mathf.Sin(t * Mathf.PI * 2f + phase);
                        _coil[n] = center + new Vector3(Mathf.Cos(ang) * radius, -.82f + t * 1.72f, Mathf.Sin(ang) * radius);
                    }
                    lr.SetPositions(_coil);
                }
            }
            // 名牌
            bool showName = a != observer && !a.Dead && cam != null && !sensed      // 神识开启时由 HUD 画姓名
                && (a.Realm > 0 || SenseView.Mortals || observer == null || (cam.transform.position - U.V(a.Pos)).sqrMagnitude < 20f * 20f);      // 凡人的名牌只在 20 米内显示(人多时满屏名字, 2026-12-06)
            Act(_nameT.gameObject, showName);
            bool hpOn = ShowHp && SenseView.Bars;      // 头顶血条只在开发者视角(F2)显示(策划 2026-12-06: 不显示对方血条)
            Act(_hpBg.gameObject, hpOn); Act(_hpFg.gameObject, hpOn);
            if (showName)
            {
                _nameT.position = U.V(a.Pos) + Vector3.up * (a.Fly ? 2.35f : 2.25f); _nameT.rotation = cam.transform.rotation;
                float d = Vector3.Distance(cam.transform.position, _nameT.position); _nameT.localScale = Vector3.one * Mathf.Clamp(d * .06f, .6f, 4f);
                float f = a.MaxHp > 0 ? Mathf.Clamp01(a.Hp / a.MaxHp) : 0; _hpFg.localScale = new Vector3(1.16f * f, .07f, 1); _hpFg.localPosition = new Vector3(-(1.16f - 1.16f * f) * .5f, -.3f, 0);
            }
        }

        static void AddFinger(Transform parent, Material skin, string name, Vector3 start, Vector3 direction, float length, float width)
        {
            direction.Normalize();
            var finger = Prim.Make(PrimitiveType.Capsule, parent, skin, start + direction * (length * .5f), new Vector3(width, length * .5f, width), name);
            finger.transform.localRotation = Quaternion.FromToRotation(Vector3.up, direction);
        }

        /// <summary>从 VRM 蒙皮网格里拆出只受右手(含手指)骨骼影响的三角面, 做成独立网格, 第一人称只显示它。</summary>
        void BuildFpHand(GameObject go, Transform hand)
        {
            if (hand == null) return;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var src = smr.sharedMesh; if (src == null || src.bindposes.Length == 0) continue;
                var bones = smr.bones; var bw = src.boneWeights; bool[] isHand = new bool[bones.Length];
                for (int i = 0; i < bones.Length; i++) isHand[i] = bones[i] != null && (bones[i] == hand || bones[i].IsChildOf(hand));
                bool[] vh = new bool[bw.Length];
                for (int v = 0; v < bw.Length; v++)
                {
                    float w = 0; var b = bw[v];
                    if (b.boneIndex0 < isHand.Length && isHand[b.boneIndex0]) w += b.weight0; if (b.boneIndex1 < isHand.Length && isHand[b.boneIndex1]) w += b.weight1;
                    if (b.boneIndex2 < isHand.Length && isHand[b.boneIndex2]) w += b.weight2; if (b.boneIndex3 < isHand.Length && isHand[b.boneIndex3]) w += b.weight3;
                    vh[v] = w > .6f;
                }
                var m = new Mesh { name = "fpHand" }; m.indexFormat = src.indexFormat;
                m.vertices = src.vertices; m.normals = src.normals; m.uv = src.uv; m.boneWeights = bw; m.bindposes = src.bindposes; m.subMeshCount = src.subMeshCount;
                int kept = 0;
                for (int sm = 0; sm < src.subMeshCount; sm++)
                {
                    var tris = src.GetTriangles(sm); var keep = new List<int>();
                    bool skin = sm < smr.sharedMaterials.Length && smr.sharedMaterials[sm] != null && smr.sharedMaterials[sm].name.Contains("SKIN");      // 只留皮肤(去掉袖口布料碎片)
                    if (!skin) tris = new int[0];
                    for (int t = 0; t + 2 < tris.Length; t += 3) if (vh[tris[t]] && vh[tris[t + 1]] && vh[tris[t + 2]]) { keep.Add(tris[t]); keep.Add(tris[t + 1]); keep.Add(tris[t + 2]); }
                    m.SetTriangles(keep, sm); kept += keep.Count;
                }
                if (kept == 0) { UnityEngine.Object.Destroy(m); continue; }
                m.RecalculateBounds();
                var g2 = new GameObject("fpHand_" + smr.name); g2.transform.SetParent(smr.transform.parent, false);
                g2.transform.localPosition = smr.transform.localPosition; g2.transform.localRotation = smr.transform.localRotation; g2.transform.localScale = smr.transform.localScale;
                var n = g2.AddComponent<SkinnedMeshRenderer>(); n.sharedMesh = m; n.bones = bones; n.rootBone = smr.rootBone; n.sharedMaterials = smr.sharedMaterials; n.updateWhenOffscreen = true; n.enabled = false;
                _fpHandSmrs.Add(n);
            }
        }

        /// <summary>平时: 右手剑指掐胸前、左手拄剑; 出招/举盾/御剑/合体时放开由原动画接管。第一人称: 头部隐藏, 手臂用模型自己的手。</summary>
        void UpdatePose(Camera cam, bool firstPerson, Actor a)
        {
            if (_pose == null) return;
            bool idle = !a.Dead && a.CastT <= 0 && !a.ShieldUp && a.SlashT <= 0 && a.CtlW == null && a.MergeT <= 0 && a.Bind <= 0 && a.Loadout.Guard;
            _poseW = Mathf.MoveTowards(_poseW, idle ? 1f : 0f, Time.deltaTime * 6f);
            if (_pose.R != null)
            {
                _pose.R.Weight = _poseW * (1f - _runK);
                if (firstPerson && cam != null) { _pose.R.Target = cam.transform.TransformPoint(new Vector3(.05f, -.15f, .55f)); _pose.R.Pole = cam.transform.TransformPoint(new Vector3(.4f, -.6f, .1f)); }
                else { _pose.R.Target = BodyPt(new Vector3(.05f, 1.30f, .21f)); _pose.R.Pole = BodyPt(new Vector3(.42f, .95f, .05f)); }
                // 剑指: 指尖朝上(略前倾), 掌心朝向胸口/内侧, 拇指扣向内。目标与朝向都取「倾斜后的身体」坐标系:
                // 以前取 Root(不随身体倾斜), 飞行前冲时身体前倾约 50°, 手却留在原地 → 手臂向后穿过肩颈/头发, 剑指插进脑后。
                _pose.R.Roll = 0f; _pose.R.OrientHand = true;
                _pose.R.WantFinger = BodyDir(new Vector3(0f, .95f, .25f)).normalized; _pose.R.WantPalm = BodyDir(new Vector3(-.55f, 0f, -.8f)).normalized;
            }
            if (_pose.L != null)
            {
                _pose.L.Weight = _poseW * (1f - _runK);
                _pose.L.Pole = BodyPt(new Vector3(-.5f, .85f, -.1f));
                if (_cm != null)
                {   // 精致人物: 左手握拳(模型做成握剑手形)环握剑柄 —— 指尖朝前偏内、掌心朝内、拇指朝上, 腕部退到柄后, 让剑柄落在四指弯里
                    var gf = BodyDir(new Vector3(.32f, -.22f, .92f)).normalized; var gp = BodyDir(new Vector3(1f, 0f, -.3f)).normalized;
                    var grip = _sword != null ? _sword.transform.TransformPoint(new Vector3(0, 0, -.10f)) : BodyPt(new Vector3(-.27f, .92f, .34f));
                    _pose.L.OrientHand = true; _pose.L.WantFinger = gf; _pose.L.WantPalm = gp;
                    _pose.L.Target = grip - gf * .072f - Vector3.ProjectOnPlane(gp, gf).normalized * .024f;
                }
                else _pose.L.Target = _sword != null ? _sword.transform.TransformPoint(new Vector3(0, 0, -.10f)) : BodyPt(new Vector3(-.27f, .92f, .34f));
            }
            SwingPose(firstPerson, a);      // 随身剑近身斩: 引剑 → 挥弧 → 收招(ActorView.Swing.cs), 覆盖上面的待机目标
        }

        /// <summary>身体(含飞行/转弯倾斜, 不含缩放)局部点 → 世界。待机姿势(剑指、拄剑)都要跟着倾斜的身体走。</summary>
        Vector3 BodyPt(Vector3 p) { return Root.transform.TransformPoint(_body.transform.localPosition + _body.transform.localRotation * p); }
        Vector3 BodyDir(Vector3 d) { return BodyRot() * d; }
        Quaternion BodyRot() { return Root.transform.rotation * _body.transform.localRotation; }

        /// <summary>加载 VRM 并替换程序低模身体; 失败则保留低模。</summary>
        System.Collections.IEnumerator AttachVrm()
        {
            GameObject go = null; yield return VrmLoader.Load(VrmLoader.DefaultPath, g => go = g);
            if (go == null || Root == null) { if (go != null) UnityEngine.Object.Destroy(go); yield break; }
            var an = go.GetComponent<Animator>(); if (an == null) { UnityEngine.Object.Destroy(go); yield break; }
            go.name = "vrmBody"; go.transform.SetParent(_body.transform, false); go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one * 1.04f;
            VrmStyle.Apply(go, VrmStyle.Daoist);
            // A 姿势: 手臂垂下(模型默认为 T 字姿势)
            _vArmL = an.GetBoneTransform(HumanBodyBones.LeftUpperArm); _vArmR = an.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _vLegL = an.GetBoneTransform(HumanBodyBones.LeftUpperLeg); _vLegR = an.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            if (_vArmL != null) _rArmL = _vArmL.localRotation * Quaternion.Euler(0, 0, 64); if (_vArmR != null) _rArmR = _vArmR.localRotation * Quaternion.Euler(0, 0, -64);
            if (_vLegL != null) _rLegL = _vLegL.localRotation; if (_vLegR != null) _rLegR = _vLegR.localRotation;
            foreach (var r in _bodyRenders) if (r != null) r.enabled = false;      // 隐藏低模
            _bodyRenders.Clear(); _origMats.Clear();
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { _bodyRenders.Add(r); _origMats[r] = r.sharedMaterials; r.shadowCastingMode = ShadowCastingMode.On; }
            BuildFpHand(go, an.GetBoneTransform(HumanBodyBones.RightHand));
            _vrm = go; _vHead = an.GetBoneTransform(HumanBodyBones.Head); if (_vHead != null) _headScale = _vHead.localScale;
            _pose = go.AddComponent<VrmPose>();
            if (VrmPose.Setup(_pose.R, an, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand) == null) _pose.R = null; else { VrmPose.SetupFingers(_pose.R, an, true); _pose.R.CurlK = 1f; }
            if (VrmPose.Setup(_pose.L, an, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand) == null) _pose.L = null;
            _head = an.GetBoneTransform(HumanBodyBones.Head) ?? _head;
        }

        static float Signed(float deg) { return deg > 180f ? deg - 360f : deg; }
        void MirrorVrm()
        {
            if (_vrm == null) return;
            if (_vArmL != null) _vArmL.localRotation = Quaternion.Euler(Signed(_armL.localEulerAngles.x), 0, 0) * _rArmL;
            if (_vArmR != null) _vArmR.localRotation = Quaternion.Euler(Signed(_armR.localEulerAngles.x), 0, 0) * _rArmR;
            if (_vLegL != null) _vLegL.localRotation = Quaternion.Euler(Signed(_legL.localEulerAngles.x), 0, 0) * _rLegL;
            if (_vLegR != null) _vLegR.localRotation = Quaternion.Euler(Signed(_legR.localEulerAngles.x), 0, 0) * _rLegR;
        }

        void UpdateFirstPersonHands(Camera cam, bool visible, Actor actor)
        {
            if (cam == null) return;
            // 镜头前的剑指/脚下飞剑只属于本机视角的角色(visible = 隐藏身体的观察者)。以前 riding 只看 MergeT,
            // 任何 NPC 人剑合一(AI 闪避/追击)都会把挂在主镜头下的飞剑点亮 → 第三人称时玩家背后莫名冒出一把剑。
            bool riding = actor.MergeT > 0 && visible; if (actor.CtlW != null) visible = false;      // 御剑视角不显示人物的手
            if (!visible && !riding) { if (_fpHands != null && _fpHands.activeSelf) _fpHands.SetActive(false); return; }      // 非本机角色不必在镜头下建这套节点
            if (_fpHands == null || _fpCamera != cam)
            {
                if (_fpHands != null) { var hm = new HashSet<Material>(); ViewMats.Collect(_fpHands, hm); ViewMats.DestroyAll(hm); UnityEngine.Object.Destroy(_fpHands); }
                _fpCamera = cam; _fpHands = new GameObject("FirstPersonSwordGestureAndRide"); _fpHands.transform.SetParent(cam.transform, false);
                // 剑指: 用 LP.Hand 生成的真人比例手, 侧对着玩家(手背朝左, 拇指朝镜头)
                _fpPose = LP.Hand(_fpHands.transform, new Color(.95f, .79f, .68f));
                _fpPose.name = "SwordFingerMudra";
                var sleeveMat = Mats.Toon(new Color(.085f, .15f, .31f), .8f, new Color(.025f, .05f, .14f), .4f);
                var sleeveLight = Mats.Toon(new Color(.12f, .2f, .38f), .7f, new Color(.03f, .07f, .18f), .5f);
                var trimMat = Mats.Toon(new Color(.82f, .69f, .35f), .5f, new Color(.18f, .12f, .03f));
                _fpPose.transform.localPosition = new Vector3(.095f, -.155f, .47f);
                _fpPose.transform.localRotation = Quaternion.Euler(-88f, -98f, 6f);
                _fpPose.transform.localScale = Vector3.one * .8f;
                var fore = Prim.Make(PrimitiveType.Cylinder, _fpPose.transform, sleeveMat, new Vector3(0, 0, -.235f), new Vector3(.055f, .215f, .055f), "forearm");
                fore.transform.localRotation = Quaternion.Euler(90, 0, 0);
                var cuff = Prim.Make(PrimitiveType.Cylinder, _fpPose.transform, sleeveLight, new Vector3(0, 0, -.075f), new Vector3(.078f, .05f, .078f), "cuff");
                cuff.transform.localRotation = Quaternion.Euler(90, 0, 0);
                var cuffTrim = Prim.Make(PrimitiveType.Cylinder, _fpPose.transform, trimMat, new Vector3(0, 0, -.026f), new Vector3(.084f, .011f, .084f), "cuffTrim");
                cuffTrim.transform.localRotation = Quaternion.Euler(90, 0, 0);

                _rideSword = Prim.Empty("MergedSwordRide", _fpHands.transform);
                if (FabaoModels.Attach("sword_qingyun", _rideSword.transform, null, 1.7f) == null) SwordArt.Build(_rideSword.transform, "footBlade", new Color(.72f, .9f, 1f), new Color(.84f, .7f, .34f), 1.7f, true);
            }
            _fpHands.SetActive((visible && _vrm == null) || riding); _fpPose.SetActive(visible && !riding && _vrm == null); _rideSword.SetActive(riding);
            if (visible || riding)
            {
                _fpHands.transform.localPosition = new Vector3(.012f * Mathf.Sin(Time.time * 7f), riding ? -.02f : 0f, 0);
                _fpHands.transform.localRotation = Quaternion.identity;
                if (visible)
                {
                    // 站姿: 剑指竖在胸前; 出招(飞剑/剑气/破雾掌)时前推成指剑; 举防御法宝时横在身前
                    float atk = Mathf.Clamp01(actor.CastT / .26f);
                    float gd = actor.ShieldUp ? 1f : 0f;
                    var bp = new Vector3(.095f, -.155f, .47f); var br = Quaternion.Euler(-88f, -98f, 6f);
                    var ap = new Vector3(.045f, -.105f, .4f); var ar = Quaternion.Euler(-16f, 6f, -6f);
                    var gp = new Vector3(-.005f, -.13f, .43f); var gr = Quaternion.Euler(-96f, 46f, -26f);
                    var wp = Vector3.Lerp(bp, ap, atk * atk);
                    var wr = Quaternion.Slerp(br, ar, atk);
                    wp = Vector3.Lerp(wp, gp, gd); wr = Quaternion.Slerp(wr, gr, gd);
                    wp = Vector3.Lerp(wp, new Vector3(.2f, -.26f, .44f), _spW);      // 随身剑近身斩: 剑指退到右下角让出准星(挥弧走画面中下部)
                    float k = 1f - Mathf.Exp(-Time.deltaTime * 18f);
                    _fpPose.transform.localPosition = Vector3.Lerp(_fpPose.transform.localPosition, wp, k);
                    _fpPose.transform.localRotation = Quaternion.Slerp(_fpPose.transform.localRotation, wr, k);
                }
                _rideSword.transform.localPosition = new Vector3(0, -.28f, .78f); _rideSword.transform.localRotation = Quaternion.identity;
            }
        }
        static readonly int IdColor = Shader.PropertyToID("_Color"), IdBase = Shader.PropertyToID("_BaseColor");
        static void SetMat(Material m, Color c, ref Color last) { if (c == last) return; last = c; m.color = c; if (m.HasProperty(IdBase)) m.SetColor(IdBase, c); }
        /// <summary>销毁根节点并释放本视图自建的材质(不含字体材质、VRM 自带材质与共用材质)。</summary>
        public void Destroy()
        {
            var ms = new HashSet<Material> { _qiMat, _jadeMat, _swordMat, _puffMat, _bodyMat, _ghostMat, _orbMat, _orbCoreMat };
            if (_vrm == null) foreach (var arr in _origMats.Values) foreach (var m in arr) ms.Add(m);
            ViewMats.Collect(Root, ms, _vrm != null ? _vrm.transform : null); ViewMats.Collect(_fpHands, ms); ms.Remove(_bindLineMat);
            ManaOrbDestroy(); if (Root != null) UnityEngine.Object.Destroy(Root); if (_fpHands != null) UnityEngine.Object.Destroy(_fpHands);
            ViewMats.DestroyAll(ms); _orbMat = _orbCoreMat = null;
        }
    }

    /// <summary>视图材质回收: 收集某节点下渲染器用到的材质(跳过 TextMesh 的字体材质与 skip 子树), 统一销毁。</summary>
    static class ViewMats
    {
        static readonly List<Renderer> _rs = new List<Renderer>(); static readonly List<Material> _ms = new List<Material>();
        public static void Collect(GameObject g, HashSet<Material> into, Transform skip = null)
        {
            if (g == null) return; g.GetComponentsInChildren(true, _rs);
            foreach (var r in _rs)
            {
                if (r == null || (skip != null && r.transform.IsChildOf(skip)) || r.GetComponent<TextMesh>() != null) continue;
                r.GetSharedMaterials(_ms); foreach (var m in _ms) if (m != null && !FabaoModels.IsShared(m)) into.Add(m);      // 法宝精模共享材质不随视图销毁
            }
            _rs.Clear(); _ms.Clear();
        }
        public static void DestroyAll(HashSet<Material> ms) { foreach (var m in ms) if (m != null) UnityEngine.Object.Destroy(m); }
    }

    public class WeaponView
    {
        public GameObject Root; public Weapon W; Renderer[] _rs; TrailRenderer _trail; Material _m; Material _trailM; Color _lastC = new Color(-1, 0, 0);
        static readonly int IdBase = Shader.PropertyToID("_BaseColor");
        Transform _core; Transform[] _rip; Transform _batL, _batR;
        public WeaponView(Weapon w, Transform parent)
        {
            W = w; Root = new GameObject("W_" + w.Name); Root.transform.SetParent(parent, false);
            bool ours = w.Team == Team.Player;
            Color tint = ours ? new Color(.7f, .9f, 1f) : new Color(.85f, .6f, 1f);
            _wxShot = w.Kind == WeaponKind.Sword && (w.Name == "金针" || w.Name == "剑芒" || w.Name == "藤蔓" || w.Name == "火" || w.Name == Sim.QuanName);      // 拳罡: 武者隔空打出的罡劲(Sim.Wudao.cs)
            if (w.Bat) { _batK = _batSeq++; }
            if (_wxShot) { tint = BuildWxShot(w); }
            else if (w.Bat)
            {
                // 血蝠: 暗红小蝙蝠(BatArt, NewFabaoFx.cs), 翼在 Update 里扑动
                var root = Prim.Empty("bat", Root.transform); _core = root.transform; BatArt.Build(root.transform, out _batL, out _batR); _m = Mats.Glow(new Color(.5f, .03f, .06f), .8f, false);
            }
            else if (w.IsPalm)
            {
                // 破雾掌: 白青色灵光手掌 + 向前扩散的水纹环 + 柔光晕
                var hand = Mats.Glow(new Color(.35f, .85f, 1f, .5f), 1.15f, false);
                var root = Prim.Empty("palm", Root.transform); _core = root.transform; root.transform.localScale = Vector3.one * 2.6f; root.transform.localRotation = Quaternion.Euler(-90, 0, 0);
                Prim.Make(PrimitiveType.Cube, root.transform, hand, new Vector3(0, 0, 0), new Vector3(.95f, .14f, .9f), "pm");
                for (int i = 0; i < 4; i++) { float x = -.36f + i * .24f; float len = i == 0 || i == 3 ? .62f : .8f; var f = Prim.Make(PrimitiveType.Cube, root.transform, hand, new Vector3(x * 1.1f, 0, .45f + len * .5f), new Vector3(.17f, .11f, len), "fg" + i); f.transform.localRotation = Quaternion.Euler(0, (i - 1.5f) * 7f, 0); }
                var th = Prim.Make(PrimitiveType.Cube, root.transform, hand, new Vector3(.62f, 0, .12f), new Vector3(.18f, .11f, .6f), "thumb"); th.transform.localRotation = Quaternion.Euler(0, 52, 0);
                _rip = new Transform[3];
                for (int i = 0; i < 3; i++)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.Destroy(q.GetComponent<UnityEngine.Collider>()); q.transform.SetParent(Root.transform, false);
                    q.GetComponent<Renderer>().sharedMaterial = Art.GlowTex(Art.RingTex, new Color(.5f, 1.1f, 1.3f, .45f)); q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _rip[i] = q.transform;
                }
                var halo = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.Destroy(halo.GetComponent<UnityEngine.Collider>()); halo.transform.SetParent(Root.transform, false);
                halo.transform.localScale = Vector3.one * 2.4f; halo.GetComponent<Renderer>().sharedMaterial = Art.GlowTex(Art.SoftPuffTex, new Color(.35f, .9f, 1.1f, .3f)); halo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; halo.AddComponent<Billboard>();
                _m = hand;
            }
            else if (w.IsBeam)
            {
                _m = Mats.Glass(new Color(.85f, .95f, 1f, .75f), true);
                _core = Prim.Make(PrimitiveType.Cylinder, Root.transform, _m, Vector3.zero, new Vector3(.3f, 1f, .3f), "beam").transform; _core.localRotation = Quaternion.Euler(90, 0, 0);
            }
            else if (w.IsPestle)
            {
                // 金刚杵: 金色杵身 + 两端三股杵头(锥) + 中段握环
                _m = Mats.Solid(new Color(.95f, .76f, .3f), .85f);
                var core = Prim.Empty("pestle", Root.transform); _core = core.transform;
                if (FabaoModels.Attach("pestle", _core, _m, 1.45f) == null) {      // 精模放大 1.45 倍只为战斗中看得清(纯视觉, 判定不变)
                var shaft = Prim.Make(PrimitiveType.Cylinder, _core, _m, Vector3.zero, new Vector3(.12f, .55f, .12f), "shaft"); shaft.transform.localRotation = Quaternion.Euler(90, 0, 0);
                var grip = Prim.Make(PrimitiveType.Sphere, _core, Mats.Glow(new Color(1f, .85f, .4f), .9f), Vector3.zero, new Vector3(.24f, .24f, .3f), "grip");
                for (int e = -1; e <= 1; e += 2)
                {
                    Prim.Make(PrimitiveType.Sphere, _core, _m, new Vector3(0, 0, e * .58f), Vector3.one * .2f, "knob");
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k * 120f * Mathf.Deg2Rad; Vector3 off = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .07f;
                        var prong = MeshLib.MakeCone(_core, _m, off + new Vector3(0, 0, e * .82f), new Vector3(.07f, .2f, .07f));
                        prong.transform.localRotation = Quaternion.Euler(e * 90, 0, 0);
                    }
                }
                }
            }
            else if (w.IsFinger)
            {
                // 拈花指: 一点金光 + 莲瓣光晕
                _m = Mats.Glow(new Color(1f, .86f, .45f), 1.2f);
                var lotus = FabaoModels.Attach("finger_lotus", Root.transform, null, 1.4f);
                if (lotus != null) { _core = lotus.transform; lotus.GetComponent<FabaoSkin>().Spin = new Vector3(0, 0, 140); }
                else {
                _core = Prim.Make(PrimitiveType.Sphere, Root.transform, _m, Vector3.zero, Vector3.one * .22f, "finger").transform;
                var petals = Prim.Empty("petals", Root.transform);
                for (int k = 0; k < 5; k++)
                {
                    var p = Prim.Make(PrimitiveType.Sphere, petals.transform, Mats.Glass(new Color(1f, .8f, .55f, .55f), true), Vector3.zero, new Vector3(.1f, .03f, .3f), "petal");
                    p.transform.localRotation = Quaternion.Euler(0, 0, k * 72f) * Quaternion.Euler(0, 0, 0); p.transform.localPosition = Quaternion.Euler(0, 0, k * 72f) * new Vector3(0, .14f, -.05f);
                }
                }
            }
            else if (w.IsOrb && w.Owner != null && w.Owner.Kind == "blood_bird")
            {
                _m = Mats.Glow(new Color(.7f, .16f, .13f), .8f);
                var shaft = Prim.Make(PrimitiveType.Cube, Root.transform, Mats.Solid(new Color(.22f, .12f, .11f)), Vector3.zero, new Vector3(.07f, .045f, .75f), "feather shaft");
                shaft.transform.localPosition = new Vector3(0, 0, -.02f);
                var point = MeshLib.MakeCone(Root.transform, Mats.Glow(new Color(.9f, .26f, .12f), 1f), new Vector3(0, 0, .48f), new Vector3(.09f, .22f, .09f));
                point.transform.localRotation = Quaternion.Euler(90, 0, 0);
                for (int side = -1; side <= 1; side += 2)
                {
                    var vane = Prim.Make(PrimitiveType.Cube, Root.transform, _m, new Vector3(side * .075f, 0, -.13f), new Vector3(.13f, .035f, .34f), "feather vane");
                    vane.transform.localRotation = Quaternion.Euler(0, side * -24, 0);
                }
                _core = shaft.transform;
            }
            else if (w.IsOrb)
            {
                _m = Mats.Glass(new Color(.35f, .7f, 1f, .85f), true);
                var orb = FabaoModels.Attach("water_orb", Root.transform, null);
                if (orb != null) { _core = orb.transform; orb.GetComponent<FabaoSkin>().Spin = new Vector3(40, 160, 0); }
                else {
                _core = Prim.Make(PrimitiveType.Sphere, Root.transform, _m, Vector3.zero, Vector3.one * .55f, "orb").transform;
                Prim.Make(PrimitiveType.Sphere, Root.transform, Mats.Glass(new Color(.7f, .9f, 1f, .35f), true), Vector3.zero, Vector3.one * .85f, "halo"); }
            }
            else if (w.Kind == WeaponKind.Wave)
            {
                _m = Mats.Glass(ours ? new Color(.7f, .95f, 1f, .8f) : new Color(.85f, .6f, 1f, .8f), true);
                _core = Prim.Make(PrimitiveType.Sphere, Root.transform, _m, Vector3.zero, new Vector3(2.8f, .07f, .7f), "wave").transform;
            }
            else
            {
                _m = Mats.Solid(new Color(.85f, .9f, 1f), .8f);
                var core = Prim.Empty("sword", Root.transform); _core = core.transform;
                if (FabaoModels.Attach("sword_qingyun", _core, _m) == null) SwordArt.Build(_core, "jian", Color.white, new Color(.8f, .66f, .3f), 1f, false, _m);
            }
            _rs = Root.GetComponentsInChildren<Renderer>();
            if (w.Kind == WeaponKind.Sword && !w.IsBeam && !w.IsPalm)
            {
                _trail = Root.AddComponent<TrailRenderer>(); _trail.time = .22f; _trail.startWidth = w.Bat ? .06f * w.VisualScale : w.IsOrb ? .22f : .1f; _trail.endWidth = 0; _trail.minVertexDistance = .1f; _trail.emitting = false;
                if (w.Bat) tint = new Color(.8f, .05f, .08f);      // 血蝠拖细细的血丝
                _trailM = Mats.Glass(new Color(tint.r, tint.g, tint.b, .6f)); _trail.sharedMaterial = _trailM;
                if (_wxShot) { _trailM = Mats.Glow(new Color(tint.r, tint.g, tint.b, .8f), 1.8f, false); _trail.sharedMaterial = _trailM; _trail.time = w.Name == "剑芒" ? .3f : w.Name == "火" ? .35f : .25f; _trail.startWidth = w.Name == "火" ? .45f : w.Name == Sim.QuanName ? .32f : w.Name == "藤蔓" ? .16f : w.Name == "剑芒" ? .14f : .06f; }
                else if (!w.Bat && FabaoModels.Has("sword_qingyun")) FabaoModels.StyleTrail(_trail, w.IsPestle || w.IsFinger ? new Color(1f, .8f, .45f) : w.IsOrb ? new Color(.45f, .8f, 1f) : tint, w.IsOrb || w.IsPestle);      // 精模在用时: 加色发光拖尾(金刚杵用宽拖尾)
            }
            if (_m != null) _m0 = _m.HasProperty("_Color") ? _m.GetColor("_Color") : _m.HasProperty(IdBase) ? _m.GetColor(IdBase) : Color.white;
            if (_trailM != null) _trail0 = _trailM.HasProperty("_Color") ? _trailM.GetColor("_Color") : Color.white;
        }

        // ---- 基础五行诀(WuxingFx.cs 画包裹与碎光; 这里画飞行物本体、拖尾颜色, 附了五行的法宝/妙诀/掌诀换色) ----
        bool _wxShot; WxTag _wxTag; Color _m0 = Color.white, _trail0 = Color.white; int _batK; static int _batSeq; Material _wxTrailM, _trailShared0;
        /// <summary>金针(白金细针) / 剑芒(亮白细长光刃) / 藤蔓(青绿藤条带叶) / 火(橙红火团)。返回拖尾颜色。</summary>
        Color BuildWxShot(Weapon w)
        {
            var root = Prim.Empty("wxShot", Root.transform); _core = root.transform;
            if (w.Name == "金针")
            {
                var c = WuxingFx.Col(Wx.Metal); _m = Mats.Glow(c, 2.4f, false);
                var n = Prim.Make(PrimitiveType.Cylinder, _core, _m, Vector3.zero, new Vector3(.05f, .4f, .05f), "needle"); n.transform.localRotation = Quaternion.Euler(90, 0, 0);
                var tip = MeshLib.MakeCone(_core, _m, new Vector3(0, 0, .45f), new Vector3(.05f, .12f, .05f)); tip.transform.localRotation = Quaternion.Euler(90, 0, 0);
                return c;
            }
            if (w.Name == "剑芒")
            {
                var c = WuxingFx.Col(Wx.Metal, WxForm.Jianmang); _m = Mats.Glow(c, 3.2f, false);
                Prim.Make(PrimitiveType.Cube, _core, _m, Vector3.zero, new Vector3(.12f, .03f, 1.7f), "blade");
                var tip = MeshLib.MakeCone(_core, _m, new Vector3(0, 0, .95f), new Vector3(.12f, .25f, .03f)); tip.transform.localRotation = Quaternion.Euler(90, 0, 0);
                var halo = Prim.Make(PrimitiveType.Cube, _core, Mats.Glow(c, 1.2f, true), Vector3.zero, new Vector3(.4f, .12f, 2.2f), "halo");
                return c;
            }
            if (w.Name == "藤蔓")
            {
                var c = WuxingFx.Col(Wx.Wood); _m = Mats.Toon(new Color(.2f, .55f, .25f), 0f, new Color(.05f, .3f, .12f), .4f); var leaf = Mats.Glow(c, 1.4f, false);
                for (int i = 0; i < 4; i++)
                {   // 一截扭着的藤条: 四段错开的细柱 + 两侧小叶
                    float z = .3f - i * .28f, a = i * 1.6f;
                    var seg = Prim.Make(PrimitiveType.Cylinder, _core, _m, new Vector3(Mathf.Cos(a) * .05f, Mathf.Sin(a) * .05f, z), new Vector3(.08f - i * .01f, .16f, .08f - i * .01f), "vine"); seg.transform.localRotation = Quaternion.Euler(90 + Mathf.Sin(a) * 15f, Mathf.Cos(a) * 15f, 0);
                    var lf = Prim.Make(PrimitiveType.Cube, _core, leaf, new Vector3((i % 2 == 0 ? 1 : -1) * .1f, 0, z), new Vector3(.14f, .015f, .08f), "leaf"); lf.transform.localRotation = Quaternion.Euler(0, (i % 2 == 0 ? 35 : -35), 20);
                }
                return c;
            }
            if (w.Name == Sim.QuanName)
            {   // 拳罡: 一团发亮的罡劲 + 外圈光晕; 修罗场 橙红, 玄岳 淡金
                bool xl = w.Owner != null && w.Owner.Sect == "xiuluo";
                var c = xl ? new Color(1f, .45f, .15f) : new Color(1f, .85f, .5f); _m = Mats.Glow(c, 2.4f, false);
                Prim.Make(PrimitiveType.Sphere, _core, _m, Vector3.zero, Vector3.one * .38f, "quan core");
                var halo = Prim.Make(PrimitiveType.Quad, _core, Art.GlowTex(Art.SoftPuffTex, new Color(c.r * 1.6f, c.g * 1.6f, c.b * 1.6f, .7f)), Vector3.zero, Vector3.one * 1.1f, "quan halo"); halo.AddComponent<Billboard>();
                return c;
            }
            {
                var c = WuxingFx.Col(Wx.Fire); _m = Mats.Glow(new Color(1f, .75f, .35f), 2.6f, false);
                Prim.Make(PrimitiveType.Sphere, _core, _m, Vector3.zero, Vector3.one * .32f, "fire core");
                var halo = Prim.Make(PrimitiveType.Quad, _core, Art.GlowTex(Art.SoftPuffTex, new Color(c.r * 2f, c.g * 2f, c.b * 2f, .85f)), Vector3.zero, Vector3.one * 1.3f, "fire halo"); halo.AddComponent<Billboard>();
                return c;
            }
        }

        /// <summary>附了五行的法宝: 拖尾换成该行颜色、加粗; 五行妙诀(光束)/掌诀(掌)本体染成所耗元素的颜色。没附时还原。</summary>
        void WxTintTag(Sim sim)
        {
            if (_wxShot) return;
            var tg = W.State == WState.Fly ? sim.WxTagOf(W) : null; if (tg == _wxTag) return; _wxTag = tg;
            if (tg != null)
            {
                var c = WuxingFx.Col(tg.El, tg.Form);
                if (_trail != null)
                {
                    if (_trailShared0 == null) _trailShared0 = _trail.sharedMaterial;
                    if (_wxTrailM == null) { _wxTrailM = Mats.Glow(Color.white, 1f, true); }
                    _wxTrailM.color = new Color(c.r * 1.8f, c.g * 1.8f, c.b * 1.8f, 1f); _trail.sharedMaterial = _wxTrailM; _trail.widthMultiplier = 1.8f;
                }
                if (tg.Skill && _m != null && (W.IsBeam || W.IsPalm)) { var k = W.IsPalm ? 1.3f : 1.6f; var tc = new Color(c.r * k, c.g * k, c.b * k, _m0.a); _m.color = tc; if (_m.HasProperty(IdBase)) _m.SetColor(IdBase, tc); }
            }
            else
            {
                if (_trail != null && _trailShared0 != null) { _trail.sharedMaterial = _trailShared0; _trail.widthMultiplier = 1f; }
                if (_m != null && (W.IsBeam || W.IsPalm)) { _m.color = _m0; if (_m.HasProperty(IdBase)) _m.SetColor(IdBase, _m0); }
            }
        }

        public void Update(Sim sim, Actor observer)
        {
            var w = W; var o = w.Owner;
            bool hid = o != null && o.Hid && o != observer;
            bool show = !hid && w.State != WState.Idle && !(o != null && o.Gone) && !(o != null && o.Dead && w.State == WState.Orbit);
            if (w.Kind == WeaponKind.Wave && w.State != WState.Fly) show = false;
            if (FengyuFx.HidesWeapon(w)) show = false;      // fengyu: 幽冥刺由 FengyuFx 画
            if ((w.IsBeam || w.IsFinger) && w.State != WState.Fly) show = false;
            if (w.IsPalm && w.State != WState.Fly) show = false;
            if (show != Root.activeSelf) Root.SetActive(show);
            if (!show) { if (_trail != null && _trailOn) { _trailOn = false; _trail.emitting = false; _trail.Clear(); } return; }      // 只在收起那一刻清拖尾(几百件收在袖里的法宝每帧两次原生调用)
            Root.transform.position = U.V(w.Pos);
            var d = U.V(w.Dir);
            if (w.State == WState.Orbit)
            {
                var flat = new Vector3(d.x, 0, d.z); if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
                Root.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up) * Quaternion.Euler(90, 0, 0) * Quaternion.Euler(0, 0, 0);
            }
            else if (d.sqrMagnitude > 1e-4f) Root.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            if (w.IsBeam) { float bw = .22f * Mathf.Max(1f, w.R / .45f); _core.localScale = new Vector3(bw, Mathf.Max(.5f, w.Hl), bw); }      // 高级雾都心法: 命中半径放大, 光束同比变粗(.45 = 破雾基础半径)
            else if (w.IsPalm)
            {
                Root.transform.localScale = Vector3.one * Mathf.Max(.8f, w.R * 1.4f);
                if (_rip != null) for (int i = 0; i < _rip.Length; i++) { float ph = Mathf.Repeat(Time.time * 1.6f + i / (float)_rip.Length, 1f); _rip[i].localPosition = new Vector3(0, 0, 1.6f + ph * 1.6f); _rip[i].localScale = Vector3.one * (1.0f + ph * 2.4f); }
                if (_core != null) _core.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 9f) * 4f) * Quaternion.Euler(-90, 0, 0);
            }
            else if (w.Kind == WeaponKind.Wave && !w.IsPalm) _core.localScale = new Vector3(2.8f, .07f, .7f) * w.VisualScale;
            if (w.Bat)
            {
                float vs = Mathf.Max(.5f, w.VisualScale); Root.transform.localScale = Vector3.one * vs * 1.1f; BatArt.Flap(_batL, _batR, Time.time, _batK * 1.3f);
                // 几只同追一个目标时会叠成一团: 每只绕飞行方向画一个小圈(纯外观, 判定点不变), 相位按生成顺序错开, 扑翼相位也错开
                if (w.State == WState.Fly && d.sqrMagnitude > 1e-4f)
                {
                    var fw = d.normalized; var sd = Vector3.Cross(fw, Vector3.up); if (sd.sqrMagnitude < 1e-4f) sd = Vector3.right; sd.Normalize(); var up = Vector3.Cross(sd, fw);
                    float ph = _batK * 2.39996f + Time.time * 4.2f, rad = .8f + .3f * vs, ramp = Mathf.Clamp01(w.Age * 4f);
                    Root.transform.position += (sd * Mathf.Cos(ph) + up * Mathf.Sin(ph) * .7f) * rad * ramp;
                }
            }
            else if (_wxShot) { if (w.Name == "火") _core.localRotation = Quaternion.Euler(0, 0, Time.time * 400f); else if (w.Name == "藤蔓") _core.localRotation = Quaternion.Euler(0, 0, Time.time * 240f); }
            else if (w.Kind == WeaponKind.Sword && !w.IsOrb && !w.IsBeam && !w.IsFinger) Root.transform.localScale = Vector3.one * (w.State == WState.Orbit ? .32f : .67f);
            WxTintTag(sim);
            if (w.Broken || w.State == WState.Down || w.Tint)
            {
                Color c = w.Broken || w.State == WState.Down ? new Color(.35f, .35f, .4f, .9f) : new Color(1f, .8f, .4f, 1f);
                if (c != _lastC) { _lastC = c; _m.color = c; if (_m.HasProperty(IdBase)) _m.SetColor(IdBase, c); }
            }
            if (_trail != null) { bool em = w.State == WState.Fly; if (em != _trailOn) { if (!em) _trail.Clear(); _trail.emitting = em; _trailOn = em; } }      // 状态变了才写(与原来每帧读写等价)
        }
        bool _trailOn;      // 拖尾当前是否在发射(镜像 _trail.emitting, 省每帧原生读写)
        public void Destroy() { var ms = new HashSet<Material> { _m, _trailM }; if (_wxTrailM != null) ms.Add(_wxTrailM); if (_trail != null && _trailShared0 != null) _trail.sharedMaterial = _trailShared0; ViewMats.Collect(Root, ms); if (Root != null) UnityEngine.Object.Destroy(Root); ViewMats.DestroyAll(ms); }
    }

    /// <summary>聚云: 邪道功法, 以血红雾区分。多团柔云公告牌 + 暗红内核, 缓慢翻涌。</summary>
    public class MistView
    {
        public GameObject Root; Material _m, _core; Transform[] _puffs = new Transform[16]; Vector3[] _seed = new Vector3[16]; bool _fog;
        public MistView(Transform parent)
        {
            Root = new GameObject("Mist"); Root.transform.SetParent(parent, false);
            _fog = Shader.Find("Qingyun/Fog") != null && Scenery.Night;
            if (_fog)
            {
                _m = Art.FogMat(Art.SoftPuffTex, new Color(.8f, .1f, .12f, .3f), false, 1, null, 4f, 400f, 700f, new Color(.06f, 0f, 0f, 0));
                var rnd = new System.Random(7);
                for (int i = 0; i < _puffs.Length; i++)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.Destroy(q.GetComponent<UnityEngine.Collider>()); q.transform.SetParent(Root.transform, false);
                    var r = q.GetComponent<Renderer>(); r.sharedMaterial = _m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; q.AddComponent<Billboard>(); _puffs[i] = q.transform;
                    _seed[i] = new Vector3((float)rnd.NextDouble() * 6.28f, (float)rnd.NextDouble() * 6.28f, .6f + (float)rnd.NextDouble() * .7f);
                }
            }
            else
            {
                _m = Mats.Glass(new Color(.9f, .15f, .15f, .2f), true);
                Prim.Make(PrimitiveType.Sphere, Root.transform, _m, Vector3.zero, Vector3.one, "core");
                for (int i = 0; i < _puffs.Length; i++) { var q = Prim.Make(PrimitiveType.Sphere, Root.transform, _m, Vector3.zero, Vector3.one, "p" + i); _puffs[i] = q.transform; _seed[i] = new Vector3(i * .9f, i * 1.3f, 1f); }
            }
            Root.SetActive(false);
        }
        static void SetMat(Material m, Color c) { if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); m.color = c; }
        public void Update(Mist m)
        {
            bool show = m.On; if (show != Root.activeSelf) Root.SetActive(show); if (!show) return;
            float fin = Mathf.Clamp01(m.Age / .4f), fout = Mathf.Clamp01(m.Life / .6f); float k = Mathf.Min(fin, fout);
            Root.transform.position = U.V(m.C);
            // 血红: 己方鲜红, 敌方暗红, 雾都一脉更深
            Color c = m.Wd ? new Color(.5f, .05f, .12f) : m.Team == Team.Player ? new Color(.85f, .1f, .12f) : new Color(.62f, .05f, .1f);
            if (_fog)
            {
                c.a = .22f * k; _m.SetColor("_Color", c);
                for (int i = 0; i < _puffs.Length; i++)
                {
                    var sd = _seed[i]; float t = Time.time * .08f;
                    var dir = new Vector3(Mathf.Sin(sd.x + t) * Mathf.Cos(sd.y), Mathf.Sin(sd.y + t * .7f) * .6f, Mathf.Cos(sd.x + t) * Mathf.Cos(sd.y)).normalized * (.1f + .42f * Mathf.Abs(Mathf.Sin(sd.x * 3.1f + sd.y)));
                    _puffs[i].localPosition = dir * m.R * 2f * (.7f + .3f * k) * .5f * 1.8f;
                    float sz = m.R * (1.15f + .45f * sd.z) * (.75f + .25f * k); _puffs[i].localScale = new Vector3(sz, sz, 1);
                }
            }
            else
            {
                Root.transform.localScale = Vector3.one * m.R * 2f * (.7f + .3f * k); c.a = .2f * k; SetMat(_m, c);
                for (int i = 0; i < _puffs.Length; i++) { float a = i * 0.9f + Time.time * .05f * (i % 2 == 0 ? 1 : -1); _puffs[i].localPosition = new Vector3(Mathf.Cos(a) * .3f, Mathf.Sin(a * 1.7f) * .2f, Mathf.Sin(a) * .3f); _puffs[i].localScale = Vector3.one * (.45f + .1f * (i % 3)); }
            }
        }
    }

    /// <summary>把一个 Sim(真实或客人镜像)的 Actors/Weapons/Mists 渲染成场景对象。</summary>
    public class WorldView
    {
        readonly Transform _root;
        public readonly Dictionary<Actor, ActorView> Actors = new Dictionary<Actor, ActorView>();
        readonly Dictionary<Weapon, WeaponView> _weapons = new Dictionary<Weapon, WeaponView>();
        readonly List<MistView> _mists = new List<MistView>();
        readonly Dictionary<Mortal,GameObject> _mortals=new Dictionary<Mortal,GameObject>();
        readonly List<Mortal> _tmpM=new List<Mortal>();
        readonly List<Actor> _tmpA = new List<Actor>(); readonly List<Weapon> _tmpW = new List<Weapon>();
        readonly HashSet<Actor> _liveA = new HashSet<Actor>(); readonly HashSet<Weapon> _liveW = new HashSet<Weapon>(); readonly HashSet<Mortal> _liveM = new HashSet<Mortal>();
        static Material _mortalMat;      // 凡人共用一份材质(同色)
        public bool HideLocalBody;
        /// <summary>不建 ActorView 的角色(由关卡自己的视图批量画, 如第六章黑甲军 GuanxingView)。</summary>
        public static System.Func<Actor, bool> Skip;
        public WorldView(Transform root) { _root = root; }
        static readonly Unity.Profiling.ProfilerMarker PmActors = new Unity.Profiling.ProfilerMarker("QY.ActorViews"), PmWeapons = new Unity.Profiling.ProfilerMarker("QY.WeaponViews");      // 帧时间分项(AutoShot perf)

        public void Sync(Sim sim, float dt, Camera cam, Actor observer)
        {
            // 创建
            for (int i = 0; i < sim.Actors.Count; i++) { var a = sim.Actors[i]; if (!Actors.ContainsKey(a) && (Skip == null || !Skip(a))) Actors[a] = new ActorView(a, _root); }
            for (int i = 0; i < sim.Weapons.Count; i++) { var w = sim.Weapons[i]; if (!_weapons.ContainsKey(w)) _weapons[w] = new WeaponView(w, _root); }
            for (int i = 0; i < sim.Mortals.Count; i++) { var m = sim.Mortals[i]; if (_mortals.ContainsKey(m)) continue; if (_mortalMat == null) _mortalMat = Mats.Solid(new Color(.43f, .32f, .25f));
                var g = Prim.Make(PrimitiveType.Capsule, _root, _mortalMat, Vector3.zero, new Vector3(m.Child ? .7f : .42f, m.Child ? .7f : .85f, .42f), "Mortal_" + m.Id); g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On; _mortals[m] = g; }      // Prim.Make 去掉碰撞体
            // 清理: 创建后字典 ⊇ 当前列表, 数量相等即无需删除; 否则用 HashSet 一次性比对(避免 List.Contains 的 O(n²))
            if (_mortals.Count != sim.Mortals.Count) { _liveM.Clear(); foreach (var m in sim.Mortals) _liveM.Add(m); _tmpM.Clear(); foreach (var m in _mortals.Keys) if (!_liveM.Contains(m)) _tmpM.Add(m); foreach (var m in _tmpM) { UnityEngine.Object.Destroy(_mortals[m]); _mortals.Remove(m); } }
            if (Actors.Count != sim.Actors.Count)
            {
                _liveA.Clear(); for (int i = 0; i < sim.Actors.Count; i++) _liveA.Add(sim.Actors[i]);
                _tmpA.Clear(); foreach (var kv in Actors) if (!_liveA.Contains(kv.Key)) _tmpA.Add(kv.Key);
                foreach (var a in _tmpA) { Actors[a].Destroy(); Actors.Remove(a); }
            }
            if (_weapons.Count != sim.Weapons.Count)
            {
                _liveW.Clear(); for (int i = 0; i < sim.Weapons.Count; i++) _liveW.Add(sim.Weapons[i]);
                _tmpW.Clear(); foreach (var kv in _weapons) if (!_liveW.Contains(kv.Key)) _tmpW.Add(kv.Key);
                foreach (var w in _tmpW) { _weapons[w].Destroy(); _weapons.Remove(w); }
            }
            PmActors.Begin(); foreach (var kv in Actors) kv.Value.Update(sim, dt, cam, observer, HideLocalBody && kv.Key == observer); PmActors.End();
            PmWeapons.Begin(); foreach (var kv in _weapons) kv.Value.Update(sim, observer); PmWeapons.End();
            foreach(var kv in _mortals) { var m=kv.Key; var g=kv.Value; bool visible=m.State!=MortalState.Hide&&m.State!=MortalState.Rescued; if(g.activeSelf!=visible) g.SetActive(visible); if(visible){g.transform.position=U.V(m.Pos+new Vec3(0,m.State==MortalState.Dead?.15f:.82f,0));g.transform.rotation=Quaternion.Euler(m.State==MortalState.Dead?90:0,0,0);} }
            if (sim.T.WX.On) WuxingFx.Ensure();      // 基础五行诀的画面(WuxingFx.cs, 自己每帧读 Sim)
            while (_mists.Count < sim.Mists.Length) _mists.Add(new MistView(_root));
            for (int i = 0; i < sim.Mists.Length; i++) _mists[i].Update(sim.Mists[i]);
        }

        public void Flash(Actor a, float t) { ActorView v; if (Actors.TryGetValue(a, out v)) v.QiFlash = t; }
        public void Clear() { foreach (var kv in Actors) kv.Value.Destroy(); Actors.Clear(); foreach (var kv in _weapons) kv.Value.Destroy(); _weapons.Clear(); foreach(var kv in _mortals) UnityEngine.Object.Destroy(kv.Value); _mortals.Clear(); }
    }
}
