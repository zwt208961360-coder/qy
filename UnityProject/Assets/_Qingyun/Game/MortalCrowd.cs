using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Qingyun.Game
{
    /// <summary>
    /// 凡人军队(观星楼黑甲军/禁军、皇城战团)的实例化画法: Blender 管线的 m_*(人/马) + w_*(兵器/盾/弓) 模型, 拼成「一个兵种一张网格」,
    /// 动作烘成骨骼矩阵贴图(Qingyun/CrowdSkin 在顶点着色器里蒙皮), 每个实例只带一个帧号 → 上百人仍是每兵种一次 DrawMeshInstanced。
    /// · 姿势用 VrmPose 的双骨 IK 摆: 每帧给出手的位置和朝向(握拳指节 = 刃口, 拳心轴 = 剑身/枪杆/盾把), 兵器跟着手走, 不会"手脱兵器"。
    /// · 剑/刀的挥砍用 SwordSwing(与主角随身剑近身斩同一条相位曲线, 右手版)。
    /// · 剑盾兵: 右手剑、左手盾(禁军长方旁牌, 黑甲圆盾); 枪兵: 右手在后、左手在前托杆; 弓手: 左手持弓、右手拉弦到腮边, 近身拔腰间短剑;
    ///   骑兵: 人跨坐鞍上(与马同一个实例矩阵, 随马的起伏), 冲锋时枪夹在右腋下平端; 校尉: 披风, 持剑指挥, 也会取背上的弓。
    /// · 敌我两色: 黑甲(黑漆札甲、暗红衬袍与缨)/ 禁军(铜金明光甲、朱红战袍、金色甲绦)。
    /// 材质从 Resources/Crowd/QYCrowdSkin.mat(勾了 GPU Instancing 的材质资产)复制: 运行时 new Material(shader) 的话, 打包会把实例化变体剔掉(exe 里看不到凡人)。
    /// </summary>
    public static class MortalCrowd
    {
        public enum Kind { Sword, Dao, Spear, Glaive, Archer, Officer, Crew, Rider, Horse }
        public enum C { Idle, Walk, Swing, Recover, Thrust, Draw, Release, Crank, Dead, Stand, HWalk, Gallop, Charge, Count }
        static readonly int[] Frames = { 9, 13, 21, 9, 17, 17, 9, 13, 11, 9, 13, 13, 13 };
        static readonly bool[] Loops = { true, true, false, false, false, false, false, true, false, true, true, true, true };

        public sealed class Kit
        {
            public Mesh Mesh; public Material Mat; public string Key;
            public readonly int[] Start = new int[(int)C.Count], Count = new int[(int)C.Count];
            const int Max = 1023;
            readonly Matrix4x4[] _m = new Matrix4x4[Max]; readonly float[] _f = new float[Max]; int _n; MaterialPropertyBlock _b;
            public bool Has(C c) { return Count[(int)c] > 0; }
            /// <summary>帧号(贴图行, 带小数): 循环动作 u 取模, 单次动作 u 夹在 [0,1]。没有这个动作时退回 Idle / Stand。</summary>
            public float Row(C c, float u)
            {
                int i = (int)c; if (Count[i] == 0) i = Count[(int)C.Idle] > 0 ? (int)C.Idle : (int)C.Stand;
                int n = Count[i]; u = Loops[i] ? u - Mathf.Floor(u) : Mathf.Clamp01(u);
                return Start[i] + Mathf.Min(u * (n - 1), n - 1.001f);
            }
            public void Add(Matrix4x4 m, C c, float u) { Add(m, Row(c, u)); }
            public void Add(Matrix4x4 m, float row) { if (_n < Max) { _m[_n] = m; _f[_n] = row; _n++; } }
            public int Pending { get { return _n; } }
            public void Flush(int layer)
            {
                if (_n == 0) return;
                if (_b == null) _b = new MaterialPropertyBlock();
                _b.SetFloatArray(IdFrame, _f);
                Graphics.DrawMeshInstanced(Mesh, 0, Mat, _m, _n, _b, ShadowCastingMode.Off, false, layer);
                _n = 0;
            }
        }
        static readonly int IdFrame = Shader.PropertyToID("_Frame");

        static Material _base; static bool _baseTried;
        /// <summary>着色器 + 材质资产可用(且显卡支持 instancing)。</summary>
        public static bool Supported
        {
            get
            {
                if (!_baseTried)
                {
                    _baseTried = true; _base = Resources.Load<Material>("Crowd/QYCrowdSkin");
                    if (_base == null || _base.shader == null || !_base.shader.isSupported || !SystemInfo.supportsInstancing) { Debug.LogWarning("[Qingyun] MortalCrowd: Crowd/QYCrowdSkin material unavailable — mortals use fallback"); _base = null; }
                }
                return _base != null && CharModels.Get("m_soldier") != null;
            }
        }
        static Material _old; static bool _oldTried;
        /// <summary>旧的 Qingyun/Crowd(箭矢、旗、交击星芒)材质: 从 Resources/Crowd/QYCrowd.mat 复制, 保住打包时的实例化变体。</summary>
        public static Material OldCrowdMat(float anim)
        {
            if (!_oldTried) { _oldTried = true; _old = Resources.Load<Material>("Crowd/QYCrowd"); }
            if (_old == null || !SystemInfo.supportsInstancing) return null;
            var m = new Material(_old) { enableInstancing = true }; m.SetFloat("_Anim", anim); m.SetFloat("_Speed", 1); return m;
        }

        static readonly Dictionary<string, Kit> _kits = new Dictionary<string, Kit>();
        /// <summary>取(必要时烘)一个兵种: imperial = 禁军配色(否则黑甲), shield = 是否带盾(剑/刀兵)。</summary>
        public static Kit Get(Kind k, bool imperial, bool shield = true)
        {
            if (k != Kind.Sword && k != Kind.Dao) shield = false;
            string key = k + (imperial ? "_imp" : "_blk") + (shield ? "_sh" : "");
            Kit kit; if (_kits.TryGetValue(key, out kit)) return kit;
            kit = null;
            if (Supported) { try { kit = Bake(k, imperial, shield, key); } catch (System.Exception e) { Debug.LogWarning("[Qingyun] MortalCrowd bake " + key + ": " + e); kit = null; } }
            _kits[key] = kit; return kit;
        }

        // ================================================================ 配色
        static CharModels.Palette Pal(bool imperial)
        {
            if (imperial) return new CharModels.Palette { Outer = new Color(.66f, .55f, .34f), Robe = new Color(.7f, .13f, .08f), Trim = new Color(.88f, .7f, .26f), Belt = new Color(.36f, .2f, .1f), Key = "imp" };
            return new CharModels.Palette { Outer = new Color(.085f, .08f, .085f), Robe = new Color(.3f, .065f, .06f), Trim = new Color(.46f, .07f, .06f), Belt = new Color(.16f, .1f, .07f), Key = "blk" };
        }
        static CharModels.Palette WeaponPal(bool imperial)
        {
            return imperial ? new CharModels.Palette { Trim = new Color(.78f, .12f, .08f), Robe = new Color(.66f, .13f, .08f), Key = "wimp" }
                            : new CharModels.Palette { Trim = new Color(.4f, .06f, .05f), Robe = new Color(.12f, .07f, .07f), Key = "wblk" };
        }
        static CharModels.Palette HorsePal(bool imperial)
        {
            return imperial ? new CharModels.Palette { Trim = new Color(.7f, .12f, .08f), Belt = new Color(.85f, .66f, .25f), Key = "himp" }
                            : new CharModels.Palette { Trim = new Color(.12f, .08f, .08f), Belt = new Color(.42f, .07f, .06f), Key = "hblk" };
        }

        // ================================================================ 骨架(烘焙用的临时 Transform)
        const float FistD = .045f;      // 腕骨 → 拳心
        sealed class Rig
        {
            public CharModels.Data D; public GameObject Go; public Transform[] B; public VrmPose Ik; public bool Human;
            public Transform Body, Chest, Head, LegL, ShinL, LegR, ShinR, ArmL, ForeL, HandL, ArmR, ForeR, HandR, SlvL, SlvR;
            public Transform Neck, HHead, Tail, LFL, SFL, LFR, SFR, LBL, SBL, LBR, SBR;
            public Rig(CharModels.Data d, bool human)
            {
                D = d; Human = human; Go = new GameObject("crowdRig"); Go.SetActive(false); Go.hideFlags = HideFlags.HideAndDontSave;
                B = new Transform[d.Bones.Length];
                for (int i = 0; i < B.Length; i++)
                {
                    var t = new GameObject(d.Bones[i]).transform; int p = d.Parent[i];
                    t.SetParent(p < 0 ? Go.transform : B[p], false); t.localPosition = d.BonePos[i] - (p < 0 ? Vector3.zero : d.BonePos[p]); B[i] = t;
                }
                Body = T("body");
                if (human)
                {
                    Chest = T("chest"); Head = T("head"); LegL = T("legL"); ShinL = T("shinL"); LegR = T("legR"); ShinR = T("shinR");
                    ArmL = T("armL"); ForeL = T("foreL"); HandL = T("handL"); ArmR = T("armR"); ForeR = T("foreR"); HandR = T("handR"); SlvL = T("slvL"); SlvR = T("slvR");
                    Ik = Go.AddComponent<VrmPose>(); Arm(Ik.R, ArmR, ForeR, HandR, -1f); Arm(Ik.L, ArmL, ForeL, HandL, 1f);
                }
                else
                {
                    Neck = T("neck"); HHead = T("head"); Tail = T("tail");
                    LFL = T("legFL"); SFL = T("shinFL"); LFR = T("legFR"); SFR = T("shinFR"); LBL = T("legBL"); SBL = T("shinBL"); LBR = T("legBR"); SBR = T("shinBR");
                }
            }
            Transform T(string n) { int k = D.Bone(n); return k >= 0 ? B[k] : null; }
            void Arm(VrmPose.Arm a, Transform up, Transform lo, Transform hand, float palmX)
            {
                a.Upper = up; a.Lower = lo; a.Hand = hand; a.RestUpper = up.localRotation; a.RestLower = lo.localRotation;
                a.DirUpper = up.InverseTransformDirection((lo.position - up.position).normalized);
                a.DirLower = lo.InverseTransformDirection((hand.position - lo.position).normalized);
                a.L1 = (lo.position - up.position).magnitude; a.L2 = (hand.position - lo.position).magnitude;
                var fdir = (hand.position - lo.position).normalized;
                var mid = new GameObject("mid").transform; mid.SetParent(hand, false); mid.position = hand.position + fdir * .09f; a.Mid = mid;
                a.LF = hand.InverseTransformDirection(fdir); a.LP = hand.InverseTransformDirection(new Vector3(palmX, 0, 0));
                a.Curl = null; a.Straight = new Transform[0];
            }
            public void Reset()
            {
                for (int i = 0; i < B.Length; i++) { int p = D.Parent[i]; B[i].localRotation = Quaternion.identity; B[i].localPosition = D.BonePos[i] - (p < 0 ? Vector3.zero : D.BonePos[p]); }
                if (Ik != null) { Ik.R.Weight = 0; Ik.L.Weight = 0; Ik.R.OrientHand = Ik.L.OrientHand = false; Ik.R.Roll = Ik.L.Roll = 0; }
            }
            // —— 人 ——
            public void Pelvis(Vector3 off, Vector3 euler) { Body.localPosition = off; Body.localRotation = Quaternion.Euler(euler); }
            public void Torso(float pitch, float yaw, float roll = 0) { Chest.localRotation = Quaternion.Euler(pitch, yaw, roll); Head.localRotation = Quaternion.Euler(-pitch * .5f, -yaw * .7f, -roll * .5f); }
            public void Legs(float l, float r, float kl, float kr, float splay = 0)
            {
                LegL.localRotation = Quaternion.Euler(l, 0, -splay); LegR.localRotation = Quaternion.Euler(r, 0, splay);
                ShinL.localRotation = Quaternion.Euler(kl, 0, 0); ShinR.localRotation = Quaternion.Euler(kr, 0, 0);
            }
            /// <summary>手握兵器: 拳心在 g, 拳心轴(剑身/杆/盾把)= axis, 指节朝 edge。目标点都在模型(=根)坐标系。</summary>
            public void Grip(bool right, Vector3 g, Vector3 axis, Vector3 edge, Vector3? pole = null)
            {
                Vector3 f, p; SwordSwing.HandFrame(axis, edge, right, out f, out p);
                var a = right ? Ik.R : Ik.L; a.Weight = 1; a.OrientHand = true; a.WantFinger = f; a.WantPalm = p; a.Target = g - f * FistD;
                a.Pole = pole ?? new Vector3(right ? .7f : -.7f, .7f, -.5f);
            }
            /// <summary>空手自然下垂(可前后摆, 向外张)。</summary>
            public void Hang(bool right, float swing, float spread = 8f, float elbow = 14f)
            {
                var a = right ? Ik.R : Ik.L; a.Weight = 0;
                (right ? ArmR : ArmL).localRotation = Quaternion.Euler(swing, 0, right ? spread : -spread);
                (right ? ForeR : ForeL).localRotation = Quaternion.Euler(-elbow, 0, 0);
            }
            public void Solve()
            {
                Ik.SolveNow();
                if (SlvL != null) SlvL.rotation = Go.transform.rotation; if (SlvR != null) SlvR.rotation = Go.transform.rotation;
            }
            /// <summary>手里的兵器: 拳心位置与坐标系(axis = 拳心轴, f = 指节方向)。</summary>
            public void Fist(bool right, out Vector3 c, out Vector3 axis, out Vector3 f)
            {
                var h = right ? HandR : HandL; var a = right ? Ik.R : Ik.L;
                f = (h.rotation * a.LF).normalized; var p = (h.rotation * a.LP).normalized;
                axis = (right ? Vector3.Cross(p, f) : Vector3.Cross(f, p)).normalized; f = Vector3.ProjectOnPlane(f, axis).normalized;
                c = h.position + f * FistD;
            }
            public Matrix4x4 Blade(bool right) { Vector3 c, ax, f; Fist(right, out c, out ax, out f); return Matrix4x4.TRS(c, Quaternion.LookRotation(ax, Vector3.Cross(ax, f)), Vector3.one); }
            public Matrix4x4 RoundShield(bool right) { Vector3 c, ax, f; Fist(right, out c, out ax, out f); return Matrix4x4.TRS(c, Quaternion.LookRotation(f, Vector3.Cross(f, ax)), Vector3.one); }
            /// <summary>竖把(长牌、弓): 盾面/弓背朝指节方向, 竖把 = +y。</summary>
            public Matrix4x4 Upright(bool right) { Vector3 c, ax, f; Fist(right, out c, out ax, out f); return Matrix4x4.TRS(c, Quaternion.LookRotation(f, ax), Vector3.one); }
            public Vector3 FistC(bool right) { Vector3 c, ax, f; Fist(right, out c, out ax, out f); return c; }
        }

        // ================================================================ 网格拼装
        sealed class MB
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public readonly List<Color> Col = new List<Color>();
            public readonly List<Vector2> UV = new List<Vector2>(); public readonly List<Vector4> BW = new List<Vector4>(); public readonly List<int> T = new List<int>();
            /// <summary>蒙皮模型(取最强的两根骨)。boneOf: 模型骨 → 本网格骨(-1 = 用 fixedBone)。mask: 跳过的部位名。</summary>
            public void Add(CharModels.Data d, CharModels.Palette pal, int fixedBone, System.Func<string, bool> skipRole = null)
            {
                var cols = CharModels.VertexColors(d, pal); int b0 = V.Count;
                var keep = new int[d.P.Length];
                for (int i = 0; i < d.P.Length; i++)
                {
                    if (skipRole != null && skipRole(d.RoleName[d.Role[i]])) { keep[i] = -1; continue; }
                    keep[i] = V.Count; V.Add(d.P[i]); N.Add(d.N[i]); Col.Add(cols[i]); UV.Add(d.UV[i]);
                    if (fixedBone >= 0) { BW.Add(new Vector4(fixedBone, fixedBone, 1, 0)); continue; }
                    var w = d.BW[i];
                    int[] bi = { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 }; float[] ww = { w.weight0, w.weight1, w.weight2, w.weight3 };
                    int a = 0; for (int k = 1; k < 4; k++) if (ww[k] > ww[a]) a = k;
                    int b = a == 0 ? 1 : 0; for (int k = 0; k < 4; k++) if (k != a && ww[k] > ww[b]) b = k;
                    float s = ww[a] + ww[b]; BW.Add(new Vector4(bi[a], bi[b], s > 1e-5f ? ww[a] / s : 1, 0));
                }
                for (int t = 0; t + 2 < d.Idx.Length; t += 3)
                {
                    int x = keep[d.Idx[t]], y = keep[d.Idx[t + 1]], z = keep[d.Idx[t + 2]];
                    if (x < 0 || y < 0 || z < 0) continue; T.Add(x); T.Add(y); T.Add(z);
                }
            }
            /// <summary>只取指定部位的顶点(弓弦)。</summary>
            public void AddOnly(CharModels.Data d, CharModels.Palette pal, int bone, string role) { Add(d, pal, bone, r => r != role); }
            /// <summary>方盒(局部坐标, 挂在 bone 上)。</summary>
            public void Box(Vector3 c, Vector3 s, Color col, float mtype, int bone)
            {
                col = col.linear; col.a = mtype; var h = s * .5f;
                Vector3[] fn = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                for (int f = 0; f < 6; f++)
                {
                    var n = fn[f]; Vector3 u, v;
                    if (f < 2) { u = Vector3.forward; v = Vector3.up; } else if (f < 4) { u = Vector3.right; v = Vector3.forward; } else { u = Vector3.right; v = Vector3.up; }
                    int b = V.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        float a = (k == 0 || k == 3) ? -1 : 1, bb = k < 2 ? -1 : 1;
                        V.Add(c + Vector3.Scale(n + u * a + v * bb, h)); N.Add(n); Col.Add(col); UV.Add(new Vector2(.8f, .8f)); BW.Add(new Vector4(bone, bone, 1, 0));
                    }
                    T.Add(b); T.Add(b + 1); T.Add(b + 2); T.Add(b); T.Add(b + 2); T.Add(b + 3);
                }
            }
            public Mesh Make(string name, Bounds bounds)
            {
                var m = new Mesh { name = name };
                if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(V); m.SetNormals(N); m.SetColors(Col); m.SetUVs(0, UV); m.SetUVs(1, BW); m.SetTriangles(T, 0);
                m.bounds = bounds; m.UploadMeshData(true); return m;
            }
        }

        // ================================================================ 烘焙
        // 部件(虚拟骨)编号: 人体骨之后依次排列
        const int PWeapon = 0, PShield = 1, PBow = 2, PString = 3, PStrA = 4, PStrB = 5, PArrow = 6, PScab = 7, PSide = 8, PNum = 9;
        static float _saddleY = 1.42f;

        static Kit Bake(Kind k, bool imp, bool shield, string key)
        {
            bool horse = k == Kind.Horse;
            var d = CharModels.Get(horse ? "m_horse" : k == Kind.Archer ? "m_archer" : k == Kind.Officer ? "m_officer" : "m_soldier");
            if (d == null) return null;
            var hd = CharModels.Get("m_horse");
            if (hd != null) { float sy = 0; for (int i = 0; i < hd.P.Length; i++) if (hd.RoleName[hd.Role[i]] == "saddle") sy = Mathf.Max(sy, hd.P[i].y); if (sy > .5f) _saddleY = sy; }
            var rig = new Rig(d, !horse);
            int nb = d.Bones.Length, nbt = horse ? nb : nb + PNum;
            var mb = new MB();
            if (horse) mb.Add(d, HorsePal(imp), -1);
            else
            {
                mb.Add(d, Pal(imp), -1);
                var wp = WeaponPal(imp);
                System.Action<string, int> W = (id, slot) => { var wd = CharModels.Get(id); if (wd != null) mb.Add(wd, wp, nb + slot); };
                switch (k)
                {
                    case Kind.Sword: W("w_jian", PWeapon); if (shield) W(imp ? "w_shield_tower" : "w_shield_round", PShield); break;
                    case Kind.Dao: W("w_dao", PWeapon); if (shield) W(imp ? "w_shield_tower" : "w_shield_round", PShield); break;
                    case Kind.Spear: case Kind.Rider: W("w_spear", PWeapon); break;
                    case Kind.Glaive: W("w_glaive", PWeapon); break;
                    case Kind.Crew: break;
                    case Kind.Archer: case Kind.Officer:
                        W("w_jian", PWeapon); W("w_arrow", PArrow);
                        var bw = CharModels.Get("w_bow");
                        if (bw != null) { mb.Add(bw, wp, nb + PBow, r => r == "string"); mb.AddOnly(bw, wp, nb + PString, "string"); }
                        var sc = new Color(.8f, .78f, .7f);
                        mb.Box(new Vector3(0, 0, .5f), new Vector3(.005f, .005f, 1f), sc, 1f, nb + PStrA); mb.Box(new Vector3(0, 0, .5f), new Vector3(.005f, .005f, 1f), sc, 1f, nb + PStrB);
                        break;
                }
                if (k == Kind.Archer || k == Kind.Officer || k == Kind.Crew)
                {   // 剑鞘(黑漆, 铜饰): 挂在左胯, 剑不用时插在里面只露剑柄
                    var lac = imp ? new Color(.3f, .08f, .05f) : new Color(.07f, .06f, .06f); var brass = new Color(.62f, .5f, .28f);
                    mb.Box(new Vector3(0, 0, .42f), new Vector3(.05f, .03f, .7f), lac, .9f, nb + PScab);
                    mb.Box(new Vector3(0, 0, .1f), new Vector3(.058f, .038f, .04f), brass, .75f, nb + PScab); mb.Box(new Vector3(0, 0, .76f), new Vector3(.056f, .036f, .05f), brass, .75f, nb + PScab);
                }
            }
            var bounds = horse ? new Bounds(new Vector3(0, 1.2f, 0), new Vector3(4f, 3.4f, 5f)) : new Bounds(new Vector3(0, 1.4f, .6f), new Vector3(7f, 4.6f, 8f));
            var kit = new Kit { Key = key, Mesh = mb.Make("crowd_" + key, bounds) };

            // 动作表
            var clips = new List<C>();
            if (horse) clips.AddRange(new[] { C.Stand, C.HWalk, C.Gallop, C.Charge, C.Dead });
            else switch (k)
            {
                case Kind.Sword: case Kind.Dao: clips.AddRange(new[] { C.Idle, C.Walk, C.Swing, C.Recover, C.Dead }); break;
                case Kind.Spear: case Kind.Glaive: clips.AddRange(new[] { C.Idle, C.Walk, C.Thrust, C.Dead }); break;
                case Kind.Archer: case Kind.Officer: clips.AddRange(new[] { C.Idle, C.Walk, C.Draw, C.Release, C.Swing, C.Recover, C.Dead }); break;
                case Kind.Crew: clips.AddRange(new[] { C.Idle, C.Walk, C.Crank, C.Dead }); break;
                case Kind.Rider: clips.AddRange(new[] { C.Stand, C.HWalk, C.Gallop, C.Charge, C.Dead }); break;
            }
            int rows = 0; foreach (var c in clips) { kit.Start[(int)c] = rows; kit.Count[(int)c] = Frames[(int)c]; rows += Frames[(int)c]; }
            var px = new Color[nbt * 3 * rows];
            var props = new Matrix4x4[PNum];
            foreach (var c in clips)
            {
                int n = Frames[(int)c];
                for (int f = 0; f < n; f++)
                {
                    float u = f / (float)(n - 1);
                    rig.Reset(); for (int q = 0; q < PNum; q++) props[q] = Matrix4x4.zero;
                    if (horse) PoseHorse(rig, c, u); else PoseHuman(rig, k, shield, imp, c, u, props);
                    int row = kit.Start[(int)c] + f;
                    for (int b = 0; b < nbt; b++)
                    {
                        Matrix4x4 m = b < nb ? rig.B[b].localToWorldMatrix * Matrix4x4.Translate(-d.BonePos[b]) : props[b - nb];
                        int o = (row * nbt + b) * 3;
                        px[o] = new Color(m.m00, m.m01, m.m02, m.m03); px[o + 1] = new Color(m.m10, m.m11, m.m12, m.m13); px[o + 2] = new Color(m.m20, m.m21, m.m22, m.m23);
                    }
                }
            }
            Object.DestroyImmediate(rig.Go);
            var bt = new Texture2D(nbt * 3, rows, TextureFormat.RGBAFloat, false, true) { name = "crowdBones_" + key, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            bt.SetPixels(px); bt.Apply(false, true);
            var mat = new Material(_base) { name = "crowd_" + key, enableInstancing = true };
            var tex = Resources.Load<Texture2D>("CharModels/" + d.Tex + "_tex"); if (tex != null) mat.SetTexture("_MainTex", tex);
            mat.SetTexture("_BoneTex", bt);
            kit.Mat = mat; return kit;
        }

        static float S(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }
        static Vector3 L3(Vector3 a, Vector3 b, float t) { return Vector3.Lerp(a, b, t); }
        const float TAU = Mathf.PI * 2;

        // ---------------------------------------------------------------- 人
        static void PoseHuman(Rig r, Kind k, bool shield, bool imp, C c, float u, Matrix4x4[] P)
        {
            bool sword = k == Kind.Sword || k == Kind.Dao, pole = k == Kind.Spear || k == Kind.Glaive, bowman = k == Kind.Archer || k == Kind.Officer;
            // 下盘: 站姿(左脚在前的丁字步) / 行进 / 倒地
            float bob = 0;
            if (c == C.Walk)
            {
                float a = Mathf.Sin(u * TAU); bob = -.035f + .03f * Mathf.Abs(Mathf.Cos(u * TAU));
                r.Legs(-a * 26f, a * 26f, 8 + Mathf.Max(0, Mathf.Sin(u * TAU + 1.2f)) * 40f, 8 + Mathf.Max(0, -Mathf.Sin(u * TAU + 1.2f)) * 40f);
            }
            else if (c == C.Crank) r.Legs(-16f, 14f, 22f, 12f);
            else if (k == Kind.Rider) { }
            else r.Legs(-11f, 9f, 13f, 16f);
            if (c == C.Idle) bob = -.025f + .006f * Mathf.Sin(u * TAU);
            r.Pelvis(new Vector3(0, bob, 0), Vector3.zero);

            if (c == C.Dead) { DeadPose(r, u); r.Solve(); HeldProps(r, k, shield, imp, c, u, P, true); return; }
            if (k == Kind.Rider) { RidePose(r, c, u); r.Solve(); P[PWeapon] = r.Blade(true); return; }

            var idleSword = SwordSwing.Sample(0f);
            // 上身与双手
            if (sword || ((c == C.Swing || c == C.Recover) && bowman))
            {
                SwordSwing.Pose s = c == C.Swing ? SwordSwing.Sample(u) : c == C.Recover ? SwordSwing.Recover(u) : idleSword;
                if (c == C.Walk) s.Grip += new Vector3(0, .015f * Mathf.Sin(u * TAU * 2), 0);
                r.Torso(s.Pitch, s.Yaw);
                r.Grip(true, s.Grip, s.Blade, s.Edge, s.Pole);
                if (sword && shield)
                {   // 盾: 左臂平端在身前, 盾面朝前(长牌竖把, 圆盾横把); 挥砍时盾随腰略转但不离开中线
                    var sp = new Vector3(-.13f, 1.13f, .4f); if (c == C.Walk) sp.y += .012f * Mathf.Sin(u * TAU * 2);
                    if (c == C.Swing) sp += new Vector3(.04f, 0, -.05f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u / .7f));
                    if (imp) r.Grip(false, sp, Vector3.up, Vector3.forward, new Vector3(-.8f, .9f, -.2f)); else r.Grip(false, sp, Vector3.right, Vector3.forward, new Vector3(-.8f, .7f, -.1f));
                }
                else if (k == Kind.Archer) BowLow(r);
                else if (c == C.Swing || c == C.Recover) { var ip = r.Ik.L; ip.Weight = 1; ip.OrientHand = false; ip.Target = s.Off; ip.Pole = new Vector3(-.7f, .7f, -.4f); }
                else r.Hang(false, -6f, 10f, 30f);
            }
            else if (pole)
            {   // 枪: 右手在后(枪杆根部 .45m 处), 左手在前托杆; 刺: 前摇后撤蓄力 → HitU 时弓步送出 → 收回
                float push = 0, lean = 0, step = 0;
                if (c == C.Thrust)
                {
                    float h = SwordSwing.HitU;
                    if (u < h * .7f) { float t = S(u / (h * .7f)); push = -.3f * t; lean = -4f * t; }
                    else if (u < h) { float t = (u - h * .7f) / (h * .3f); push = Mathf.Lerp(-.3f, .5f, t * t); lean = Mathf.Lerp(-4f, 16f, t); step = t; }
                    else if (u < .62f) { push = .5f; lean = 16f; step = 1; }
                    else { float t = S((u - .62f) / .38f); push = Mathf.Lerp(.5f, 0, t); lean = Mathf.Lerp(16f, 0, t); step = 1 - t; }
                    r.Legs(-11f - 22f * step, 9f + 16f * step, 13f + 28f * step, 16f - 8f * step);
                    r.Pelvis(new Vector3(0, -.07f * step, .18f * step), Vector3.zero);
                }
                // 左肩在前(上身右转 ~25°), 枪杆斜过身前: 右手握在右胯后, 左手在身前约半米托杆
                r.Torso(lean + 6f, 24f);
                var ax = new Vector3(-.2f, .07f, 1f).normalized;
                var rg = new Vector3(.19f, .99f, -.02f + push); if (c == C.Walk) rg.y += .015f * Mathf.Sin(u * TAU * 2);
                r.Grip(true, rg, ax, Vector3.down, new Vector3(.8f, .9f, -.5f));
                r.Grip(false, rg + ax * .5f, ax, Vector3.right, new Vector3(-.7f, .5f, .2f));
            }
            else if (bowman)
            {
                if (c == C.Draw || c == C.Release) DrawPose(r, c, u, P);
                else
                {
                    float sw = c == C.Walk ? Mathf.Sin(u * TAU) * 16f : -3f;
                    if (k == Kind.Archer) BowLow(r); else r.Hang(false, -sw, 9f, 18f);
                    r.Hang(true, sw, 9f, 18f); if (k == Kind.Officer && c != C.Walk) OfficerCommand(r);
                }
            }
            else if (k == Kind.Crew)
            {   // 床弩手: 弓身绞动绞盘(双手在身前画圈)
                float a = (c == C.Crank ? u : 0) * TAU; var ctr = new Vector3(0, 1.02f, .5f);
                r.Torso(c == C.Crank ? 18f : 4f, 0);
                if (c == C.Crank || c == C.Idle)
                {
                    var o1 = new Vector3(0, Mathf.Cos(a) * .14f, Mathf.Sin(a) * .14f);
                    r.Grip(true, ctr + new Vector3(.16f, 0, 0) + o1, Vector3.right, Vector3.forward, new Vector3(.8f, .6f, -.3f));
                    r.Grip(false, ctr + new Vector3(-.16f, 0, 0) - o1, Vector3.right, Vector3.forward, new Vector3(-.8f, .6f, -.3f));
                }
                else { r.Hang(true, Mathf.Sin(u * TAU) * 18f); r.Hang(false, -Mathf.Sin(u * TAU) * 18f); }
            }
            r.Solve();
            HeldProps(r, k, shield, imp, c, u, P, false);
        }

        static void OfficerCommand(Rig r)
        {   // 校尉: 右手持剑竖于肩前(剑尖朝天), 指挥
            r.Grip(true, new Vector3(.3f, 1.32f, .26f), new Vector3(.08f, .97f, .2f), Vector3.forward, new Vector3(.8f, .7f, -.3f));
        }
        static void BowLow(Rig r)
        {   // 弓垂在左侧, 弓背朝前
            r.Grip(false, new Vector3(-.27f, .93f, .14f), new Vector3(0, 1f, .22f), new Vector3(0, -.2f, 1f), new Vector3(-.8f, .9f, -.3f));
        }

        /// <summary>拉弓: u 0→.22 举弓、右手从箭壶取箭搭弦; .22→.82 开弓到腮边; 之后满弓瞄准。Release: 撒放后右手向后甩开, 再放下弓。</summary>
        static void DrawPose(Rig r, C c, float u, Matrix4x4[] P)
        {
            float raise, draw; Vector3 rh;
            var grip = new Vector3(-.06f, 1.43f, .62f); var anchor = new Vector3(.03f, 1.5f, -.06f); var quiver = new Vector3(.16f, 1.5f, -.2f);
            var low = new Vector3(-.27f, .93f, .14f);
            if (c == C.Draw)
            {
                raise = S(u / .22f); draw = S((u - .22f) / .6f);
                rh = u < .22f ? L3(quiver, grip - new Vector3(0, 0, .14f), S(u / .22f)) : L3(grip - new Vector3(0, 0, .14f), anchor, draw);
            }
            else { raise = 1 - S((u - .45f) / .55f); draw = 0; float t = S(u / .35f); rh = L3(anchor, anchor + new Vector3(.2f, .02f, -.22f), t); rh = L3(rh, new Vector3(.3f, .95f, .1f), S((u - .5f) / .5f)); }
            r.Pelvis(r.Body.localPosition, new Vector3(0, 28f * raise, 0));
            r.Torso(-2f * raise, 18f * raise);
            r.Grip(false, L3(low, grip, raise), L3(new Vector3(0, 1f, .22f), new Vector3(-.12f, 1f, 0), raise), L3(new Vector3(0, -.2f, 1f), Vector3.forward, raise), new Vector3(-.6f, .4f, -.6f));
            if (c == C.Draw) r.Grip(true, rh, new Vector3(0, .25f, 1f), new Vector3(-.4f, 0, .3f), new Vector3(.8f, 1.3f, -.6f));
            else { var a = r.Ik.R; a.Weight = 1; a.OrientHand = false; a.Target = rh; a.Pole = new Vector3(.8f, 1f, -.6f); }
            r.Solve();
            // 弓、弦、箭
            var bm = r.Upright(false); P[PBow] = bm;
            var tipU = bm.MultiplyPoint3x4(new Vector3(0, .65f, -.073f)); var tipD = bm.MultiplyPoint3x4(new Vector3(0, -.65f, -.073f));
            if (c == C.Draw && u > .22f)
            {
                var nock = r.FistC(true) + Vector3.up * .01f;
                P[PString] = Matrix4x4.zero; P[PStrA] = Seg(tipU, nock); P[PStrB] = Seg(tipD, nock);
                var dir = (bm.MultiplyPoint3x4(Vector3.zero) - nock).normalized; P[PArrow] = Matrix4x4.TRS(nock, Quaternion.LookRotation(dir, Vector3.up), Vector3.one);
            }
            else
            {
                P[PString] = bm;
                if (c == C.Draw && u > .06f) { var hc = r.FistC(true); P[PArrow] = Matrix4x4.TRS(hc - new Vector3(0, .1f, 0), Quaternion.LookRotation(new Vector3(0, .9f, .4f)), Vector3.one); }
            }
        }
        static Matrix4x4 Seg(Vector3 a, Vector3 b) { var d = b - a; float l = d.magnitude; return l < 1e-4f ? Matrix4x4.zero : Matrix4x4.TRS(a, Quaternion.LookRotation(d / l, Vector3.up), new Vector3(1, 1, l)); }

        /// <summary>手里/身上的兵器(拉弓的帧在 DrawPose 里已经摆好弓弦箭)。</summary>
        static void HeldProps(Rig r, Kind k, bool shield, bool imp, C c, float u, Matrix4x4[] P, bool dead)
        {
            bool bowman = k == Kind.Archer || k == Kind.Officer;
            if (k == Kind.Sword || k == Kind.Dao || k == Kind.Spear || k == Kind.Glaive) P[PWeapon] = r.Blade(true);
            if (shield) P[PShield] = imp ? r.Upright(false) : r.RoundShield(false);
            if (bowman || k == Kind.Crew)
            {
                // 剑鞘斜挂左胯(鞘口在前上, 鞘尾向后下), 剑不用时插在鞘里只露剑柄(右手越身拔剑)
                var hip = r.Body.localToWorldMatrix; var sq = Quaternion.LookRotation(new Vector3(-.25f, -.42f, -.87f), Vector3.up);
                var sm = hip * Matrix4x4.TRS(new Vector3(-.2f, .98f, .12f), sq, Vector3.one); P[PScab] = sm;
                bool drawn = !dead && (c == C.Swing || c == C.Recover || (k == Kind.Officer && c == C.Idle));
                if (k != Kind.Crew) P[PWeapon] = drawn ? r.Blade(true) : sm * Matrix4x4.Translate(new Vector3(0, 0, -.02f));
            }
            if (bowman && c != C.Draw && c != C.Release)
            {
                bool inHand = k == Kind.Archer && !dead;
                if (inHand) { var bm = r.Upright(false); P[PBow] = bm; P[PString] = bm; }
                else
                {   // 弓斜背在背后
                    var ch = r.Chest.localToWorldMatrix; var bm = ch * Matrix4x4.TRS(new Vector3(0, .12f, -.2f), Quaternion.LookRotation(Vector3.back, new Vector3(.55f, .83f, 0)), Vector3.one);
                    P[PBow] = bm; P[PString] = bm;
                }
            }
        }
        static void DeadPose(Rig r, float u)
        {   // 先屈膝下坠, 再向后仰倒在地(身体从脚跟处转); 手臂摊开
            float buckle = S(u / .35f), fall = S((u - .2f) / .8f);
            r.Pelvis(new Vector3(0, -.18f * buckle * (1 - fall) + .13f * fall, -.1f * fall), new Vector3(-86f * fall, 0, 6f * fall));
            r.Legs(-30f * buckle * (1 - fall) - 8f * fall, -10f * buckle * (1 - fall) + 4f * fall, 60f * buckle * (1 - fall) + 10f * fall, 45f * buckle * (1 - fall) + 18f * fall);
            r.Torso(-10f * fall, 12f * fall, 0);
            r.Hang(true, -40f * fall, 20f + 45f * fall, 20f); r.Hang(false, -60f * fall, 15f + 30f * fall, 35f);
        }

        // ---------------------------------------------------------------- 骑兵 / 马
        static float HorseBob(C c, float u) { return c == C.Gallop || c == C.Charge ? .07f * Mathf.Sin(u * TAU) : c == C.HWalk ? .025f * Mathf.Sin(u * TAU * 2) : .004f * Mathf.Sin(u * TAU); }
        static float HorsePitch(C c, float u) { return c == C.Gallop || c == C.Charge ? 4f * Mathf.Sin(u * TAU + 1.4f) : 0; }

        static void RidePose(Rig r, C c, float u)
        {
            float bob = HorseBob(c, u), lag = c == C.Gallop || c == C.Charge ? .035f * Mathf.Sin(u * TAU - .9f) : 0;
            bool ch = c == C.Charge;
            // 骨盆坐在鞍上(髋关节 .93 → 鞍面), 大腿向前下张开夹马腹, 小腿垂下踩镫
            r.Pelvis(new Vector3(0, _saddleY - .9f + bob + lag, -.05f), new Vector3(HorsePitch(c, u) * .6f, 0, 0));
            r.Legs(-62f, -62f, 70f, 70f, 24f);
            r.Torso(ch ? 16f : 3f + 3f * Mathf.Sin(u * TAU), ch ? -6f : 0);
            float y0 = _saddleY - .9f + bob;
            r.Grip(false, new Vector3(-.06f, y0 + 1.12f, .42f), Vector3.right, new Vector3(0, -.3f, 1f), new Vector3(-.8f, .6f, -.2f));      // 左手控缰
            if (ch) r.Grip(true, new Vector3(.24f, y0 + 1.16f, .06f), new Vector3(-.1f, -.03f, 1f).normalized, Vector3.down, new Vector3(.8f, .9f, -.5f));      // 枪夹右腋下平端
            else r.Grip(true, new Vector3(.3f, y0 + 1.12f, .14f), new Vector3(.02f, .96f, .28f).normalized, Vector3.forward, new Vector3(.8f, .7f, -.3f));      // 枪竖持
        }

        static void PoseHorse(Rig r, C c, float u)
        {
            if (c == C.Dead)
            {   // 侧卧
                float t = S(u / .7f);
                r.Body.localRotation = Quaternion.Euler(0, 0, 86f * t); r.Body.localPosition = new Vector3(0, .34f * t, 0);
                float st = 8f * t; r.LFL.localRotation = Quaternion.Euler(-st, 0, 0); r.LFR.localRotation = Quaternion.Euler(st * 2, 0, 0); r.LBL.localRotation = Quaternion.Euler(st, 0, 0); r.LBR.localRotation = Quaternion.Euler(-st * 2, 0, 0);
                r.Neck.localRotation = Quaternion.Euler(-20f * t, 0, 0); return;
            }
            r.Body.localPosition = new Vector3(0, HorseBob(c, u), 0); r.Body.localRotation = Quaternion.Euler(HorsePitch(c, u), 0, 0);
            float amp, kn; float[] ph;
            if (c == C.Gallop || c == C.Charge) { amp = c == C.Charge ? 38f : 32f; kn = 55f; ph = new[] { 0f, .12f, .52f, .62f }; }
            else if (c == C.HWalk) { amp = 16f; kn = 35f; ph = new[] { 0f, .5f, .75f, .25f }; }
            else { amp = 0; kn = 0; ph = new[] { 0f, 0, 0, 0 }; }
            // 前腿: 前伸为负(绕 x), 腕关节(shin)收腿时向后屈; 后腿: 飞节向前屈
            System.Action<Transform, Transform, float, bool> Leg = (up, lo, p, front) =>
            {
                float a = Mathf.Sin((u + p) * TAU); up.localRotation = Quaternion.Euler(-a * amp, 0, 0);
                float lift = Mathf.Max(0, Mathf.Cos((u + p) * TAU)) * kn; lo.localRotation = Quaternion.Euler(front ? lift : -lift * .8f, 0, 0);
            };
            Leg(r.LFL, r.SFL, ph[0], true); Leg(r.LFR, r.SFR, ph[1], true); Leg(r.LBL, r.SBL, ph[2], false); Leg(r.LBR, r.SBR, ph[3], false);
            float nk = c == C.Gallop || c == C.Charge ? -6f * Mathf.Sin(u * TAU + 1.4f) - (c == C.Charge ? 12f : 4f) : c == C.HWalk ? 4f * Mathf.Sin(u * TAU * 2) : 2f * Mathf.Sin(u * TAU);
            r.Neck.localRotation = Quaternion.Euler(nk, 0, 0);
            if (r.Tail != null) r.Tail.localRotation = Quaternion.Euler(c == C.Gallop || c == C.Charge ? -25f : 0, 6f * Mathf.Sin(u * TAU), 0);
        }
    }
}
