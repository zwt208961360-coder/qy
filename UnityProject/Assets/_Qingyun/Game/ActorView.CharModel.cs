using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>宽袖垂坠: 袖口一半权重挂在 slvL/slvR 上, 这两根骨每帧(在 VrmPose 的 IK 之后)摆回身体朝向 → 抬手时袖口自然下垂而不是跟着前臂竖起。</summary>
    [DefaultExecutionOrder(50)]
    public class SleeveDrape : MonoBehaviour
    {
        public Transform L, R, Root;
        void LateUpdate()
        {
            if (Root == null) return;
            var q = Root.rotation;
            if (L != null) L.rotation = q; if (R != null) R.rotation = q;
        }
    }

    /// <summary>
    /// 精致人物(CharModels)挂到 ActorView: 拆掉 LP.Humanoid 的低模部件, 保留它的枢轴(_armL/_legL...)当动画源,
    /// 每帧把枢轴角度拷到蒙皮骨骼, 再加肘/膝自然弯曲; 待机时复用 VrmPose 的双骨 IK(右手剑指掐胸前、左手拄剑)。
    /// </summary>
    public partial class ActorView
    {
        GameObject _cm; Transform[] _cmB; CharModels.Palette _cmPal; GameObject _cmFpFor; Transform _cbArmL, _cbArmR, _cbForeL, _cbForeR, _cbLegL, _cbLegR, _cbShinL, _cbShinR, _cbChest, _cbHemF, _cbHemB; string _cmId;
        float _hemF, _hemB, _runK;
        public string CharModelId { get { return _cmId; } }
        /// <summary>精致人物的骨骼(按名字, 如 handR); 没有精致人物时 null。供 AutoShot handcam 近拍。</summary>
        public Transform CharBone(string n) { if (_cmB == null) return null; foreach (var t in _cmB) if (t != null && t.name == n) return t; return null; }

        bool CharModelSetup(Actor a, Look L)
        {
            if (!CharModels.Enabled) return false;
            bool recolor; string id = CharModels.PickId(a, L, out recolor); if (id == null) return false;
            var d = CharModels.Get(id); if (d == null) return false;
            var mesh = CharModels.MeshFor(id, recolor ? CharModels.PaletteOf(L) : null); var mat = CharModels.NewMaterial(id);
            if (mesh == null || mat == null) { if (mat != null) Object.Destroy(mat); return false; }
            // 拆低模部件(枢轴是空节点, 保留)
            foreach (var r in _body.GetComponentsInChildren<MeshRenderer>(true)) { var m = r.sharedMaterial; Object.DestroyImmediate(r.gameObject); if (m != null && m != _bodyMat) Object.Destroy(m); }
            _cm = new GameObject("charModel"); _cm.transform.SetParent(_body.transform, false);
            _cmB = new Transform[d.Bones.Length];
            for (int i = 0; i < _cmB.Length; i++)
            {
                var t = new GameObject(d.Bones[i]).transform; int p = d.Parent[i];
                t.SetParent(p < 0 ? _cm.transform : _cmB[p], false);
                t.localPosition = d.BonePos[i] - (p < 0 ? Vector3.zero : d.BonePos[p]); _cmB[i] = t;
            }
            System.Func<string, Transform> B = n => { int k = d.Bone(n); return k >= 0 ? _cmB[k] : null; };
            _cbArmL = B("armL"); _cbArmR = B("armR"); _cbForeL = B("foreL"); _cbForeR = B("foreR"); _cbLegL = B("legL"); _cbLegR = B("legR"); _cbShinL = B("shinL"); _cbShinR = B("shinR"); _cbChest = B("chest"); _cbHemF = B("hemF"); _cbHemB = B("hemB");
            var smr = _cm.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh; smr.bones = _cmB; smr.rootBone = _cmB[0]; smr.sharedMaterial = mat;
            smr.localBounds = new Bounds(new Vector3(0, 1f, 0), new Vector3(1.8f, 2.4f, 1.8f));
            smr.shadowCastingMode = ShadowCastingMode.On; smr.receiveShadows = true; smr.quality = SkinQuality.Bone2;
            _origMats[smr] = smr.sharedMaterials;
            _cmId = id; _cmPal = recolor ? CharModels.PaletteOf(L) : null;
            if (B("slvL") != null || B("slvR") != null) { var sd = _cm.AddComponent<SleeveDrape>(); sd.L = B("slvL"); sd.R = B("slvR"); sd.Root = _cm.transform; }
            // 待机姿势: 复用 VrmPose(双骨 IK)
            var hR = B("handR"); var hL = B("handL");
            if (_cbArmR != null && _cbForeR != null && hR != null && _cbArmL != null && _cbForeL != null && hL != null)
            {
                _pose = _cm.AddComponent<VrmPose>();
                ArmRig(_pose.R, _cbArmR, _cbForeR, hR, -1f);
                ArmRig(_pose.L, _cbArmL, _cbForeL, hL, 1f);
            }
            return true;
        }

        /// <summary>
        /// 随身剑不出招时的位置: 站立 = 左前方拄剑; 奔跑(_runK) = 斜悬在背后(柄在右肩后上方、剑尖朝左下, 离背/发约一掌),
        /// 避开前后摆动的大腿和两侧摆臂。过渡时从身体左侧绕过去, 不从躯干中间穿过。
        /// </summary>
        /// <summary>后片要扬起的角度: 盖住这条腿的大腿(θ)和后踢的脚跟(髋→脚跟连线的角度减去袍面自身约 10° 的外张)。θ/κ 为大腿后摆/屈膝角(度)。</summary>
        static float HemBack(float th, float kn)
        {
            float a = th * Mathf.Deg2Rad, b = (th + kn) * Mathf.Deg2Rad;
            float bx = .43f * Mathf.Sin(a) + .42f * Mathf.Sin(b), dz = .43f * Mathf.Cos(a) + .42f * Mathf.Cos(b);
            return Mathf.Max(th + 2f, Mathf.Atan2(bx, dz) * Mathf.Rad2Deg - 10f);
        }

        void SwordRest(out Vector3 pos, out Quaternion rot)
        {
            var p0 = BodyPt(new Vector3(-.27f, .90f, .34f)); var r0 = BodyRot() * Quaternion.Euler(93f, 0f, 0f);
            if (_runK <= 0f) { pos = p0; rot = r0; return; }
            var p1 = BodyPt(new Vector3(.11f, 1.34f, -.25f)); var r1 = BodyRot() * Quaternion.LookRotation(new Vector3(-.3f, -.95f, -.04f).normalized, Vector3.back);
            float k = _runK * _runK * (3f - 2f * _runK);
            pos = Vector3.Lerp(p0, p1, k) + BodyDir(new Vector3(-.38f, .05f, 0f)) * Mathf.Sin(k * Mathf.PI);
            rot = Quaternion.Slerp(r0, r1, k);
        }

        void ArmRig(VrmPose.Arm a, Transform up, Transform lo, Transform hand, float palmX)
        {
            a.Upper = up; a.Lower = lo; a.Hand = hand; a.RestUpper = up.localRotation; a.RestLower = lo.localRotation;
            a.DirUpper = up.InverseTransformDirection((lo.position - up.position).normalized);
            a.DirLower = lo.InverseTransformDirection((hand.position - lo.position).normalized);
            a.L1 = (lo.position - up.position).magnitude; a.L2 = (hand.position - lo.position).magnitude;
            var fdir = (hand.position - lo.position).normalized;
            var mid = new GameObject("mid").transform; mid.SetParent(hand, false); mid.position = hand.position + fdir * .09f; a.Mid = mid;
            a.LF = hand.InverseTransformDirection(fdir);
            a.LP = hand.InverseTransformDirection(_cm.transform.TransformDirection(new Vector3(palmX, 0, 0)));
            a.Curl = null; a.Straight = new Transform[0];
        }

        /// <summary>第一人称: 把 LP.Hand + 圆柱袖换成同一人物的精致剑指手臂(&lt;id&gt;_fp.bytes), 位置/动作仍由原代码驱动 _fpPose。</summary>
        void CharModelFpArm()
        {
            if (_fpPose == null || _cmFpFor == _fpPose || !_fpPose.activeInHierarchy) return;
            _cmFpFor = _fpPose;
            var fid = _cmId + "_fp"; var mesh = CharModels.MeshFor(fid, _cmPal); var mat = CharModels.NewMaterial(fid);
            if (mesh == null || mat == null) { if (mat != null) Object.Destroy(mat); return; }
            var kids = new System.Collections.Generic.List<GameObject>();
            foreach (Transform t in _fpPose.transform) kids.Add(t.gameObject);
            foreach (var k in kids) Object.Destroy(k);
            var g = new GameObject("fpArm"); g.transform.SetParent(_fpPose.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }

        void CharModelUpdate(Actor a)
        {
            if (_cm == null) return;
            CharModelFpArm();
            float sw = a.OnGround && !a.Fly ? Mathf.Clamp01(a.Hspeed / 5f) : 0f;
            _cbLegL.localRotation = _legL.localRotation; _cbLegR.localRotation = _legR.localRotation;
            _cbArmL.localRotation = _armL.localRotation; _cbArmR.localRotation = _armR.localRotation;
            // 膝: 迈步时后腿屈膝; 飞行时双腿微屈后收
            float fly = a.Fly && !a.Dead ? 1f : 0f;
            float kL = Mathf.Max(0f, Mathf.Sin(_phase + 1.1f)) * 42f * sw + fly * 18f + 3f;
            float kR = Mathf.Max(0f, Mathf.Sin(_phase + 1.1f + Mathf.PI)) * 42f * sw + fly * 24f + 3f;
            if (_cbShinL != null) _cbShinL.localRotation = Quaternion.Euler(kL, 0, 0);
            if (_cbShinR != null) _cbShinR.localRotation = Quaternion.Euler(kR, 0, 0);
            // 袍摆(hemF/hemB, 模型生成时前/后片挂在这两根骨上): 前片被最靠前的大腿顶起, 后片被最靠后的「大腿 + 小腿后踢」带起并受风后扬。
            // 腿顶布时立刻跟上(否则膝/脚跟会穿出袍面), 腿收回时布料慢一点落下(惯性)。角度 + = 向后。
            if (_cbHemF != null && _cbHemB != null)
            {
                float aL = Signed(_legL.localEulerAngles.x), aR = Signed(_legR.localEulerAngles.x);
                float tF = Mathf.Min(0f, Mathf.Min(aL, aR)) - 2f;
                float tB = Mathf.Max(0f, Mathf.Max(HemBack(aL, kL), HemBack(aR, kR))) + sw * 3f;
                float lag = 1f - Mathf.Exp(-Time.deltaTime * 9f);
                _hemF = tF < _hemF ? tF : Mathf.Lerp(_hemF, tF, lag); _hemB = tB > _hemB ? tB : Mathf.Lerp(_hemB, tB, lag);
                _cbHemF.localRotation = Quaternion.Euler(_hemF, 0, 0); _cbHemB.localRotation = Quaternion.Euler(_hemB, 0, 0);
            }
            // 肘: 自然微屈, 摆臂向前时多屈一些; 抬臂出招时伸直
            float axL = Signed(_armL.localEulerAngles.x), axR = Signed(_armR.localEulerAngles.x);
            if (_cbForeL != null) _cbForeL.localRotation = Quaternion.Euler(-(10f + Mathf.Max(0, -axL) * .45f) * (axL < -60 ? .2f : 1f), 0, 0);
            if (_cbForeR != null) _cbForeR.localRotation = Quaternion.Euler(-(10f + Mathf.Max(0, -axR) * .45f) * (axR < -60 ? .2f : 1f), 0, 0);
            // 呼吸
            if (_cbChest != null) _cbChest.localScale = new Vector3(1f, 1f + Mathf.Sin(Time.time * 1.7f + _phase * .05f) * .006f, 1f);
            if (_pose != null)
            {
                bool sword = Sects.UsesGuardSword(a);
                if (!sword && _pose.L != null) _pose.L.Weight = 0f;                    // 不拄剑的门派: 左手自然下垂
                if (a.Evil && _pose.R != null && _cmId != "monk") _pose.R.Weight = 0f;  // 邪修: 不掐剑指
                if (_cmId == "monk" && _pose.R != null)
                {   // 僧: 单掌立于胸前
                    _pose.R.Target = BodyPt(new Vector3(.02f, 1.28f, .26f)); _pose.R.Pole = BodyPt(new Vector3(.45f, .95f, 0f));
                    _pose.R.WantFinger = BodyDir(new Vector3(0f, .97f, .2f)).normalized; _pose.R.WantPalm = BodyDir(Vector3.left);
                }
            }
        }
    }
}
