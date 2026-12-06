using UnityEngine;

namespace Qingyun.Game
{
    /// <summary>
    /// 给 VRM 角色用的简易双骨 IK + 手指姿势: 平时「右手剑指掐于胸前, 左手拄着随身剑」。
    /// ActorView 每帧设好目标与权重, 本组件在 LateUpdate(骨骼动画之后)覆盖手臂/手指。
    /// </summary>
    public class VrmPose : MonoBehaviour
    {
        public class Arm
        {
            public Transform Upper, Lower, Hand; public Quaternion RestUpper, RestLower; public Vector3 DirUpper, DirLower; public float L1, L2;
            public Vector3 Target, Pole; public float Weight, Roll; public int Side;
            public Transform Mid; public Vector3 LF, LP; public bool OrientHand; public Vector3 WantFinger, WantPalm;      // 手掌朝向: 指尖方向/掌心方向
            public Transform[] Curl; public Quaternion[] CurlRest;          // 要弯曲的指骨(近/中/远节)及其初始旋转
            public float[] CurlDeg; public float CurlK;
            public Transform[] Straight;
        }
        public Arm R = new Arm { Side = 1 }, L = new Arm { Side = -1 };

        public static Arm Setup(Arm a, Animator an, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand)
        {
            a.Upper = an.GetBoneTransform(upper); a.Lower = an.GetBoneTransform(lower); a.Hand = an.GetBoneTransform(hand);
            if (a.Upper == null || a.Lower == null || a.Hand == null) return null;
            a.RestUpper = a.Upper.localRotation; a.RestLower = a.Lower.localRotation;
            a.DirUpper = a.Upper.InverseTransformDirection((a.Lower.position - a.Upper.position).normalized);
            a.DirLower = a.Lower.InverseTransformDirection((a.Hand.position - a.Lower.position).normalized);
            a.L1 = (a.Lower.position - a.Upper.position).magnitude; a.L2 = (a.Hand.position - a.Lower.position).magnitude;
            return a;
        }

        /// <summary>指骨: 食指/中指保持伸直, 无名指/小指/拇指弯曲 → 剑指。</summary>
        public static void SetupFingers(Arm a, Animator an, bool right)
        {
            HumanBodyBones[] curl = right
                ? new[] { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal, HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal, HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate }
                : new[] { HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal, HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal, HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate };
            a.Mid = an.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            if (a.Mid != null && a.Hand != null) { a.LF = a.Hand.InverseTransformDirection((a.Mid.position - a.Hand.position).normalized); a.LP = a.Hand.InverseTransformDirection(Vector3.down); }
            float[] deg = { 85, 90, 55, 85, 90, 55, 50, 55 };
            a.Curl = new Transform[curl.Length]; a.CurlDeg = deg;
            a.CurlRest = new Quaternion[curl.Length];
            for (int i = 0; i < curl.Length; i++) { a.Curl[i] = an.GetBoneTransform(curl[i]); if (a.Curl[i] != null) a.CurlRest[i] = a.Curl[i].localRotation; }
            a.Straight = new Transform[0];
        }

        static void Aim(Transform t, Quaternion restLocal, Vector3 restLocalDir, Vector3 worldDir)
        {
            t.localRotation = restLocal;
            t.rotation = Quaternion.FromToRotation(t.TransformDirection(restLocalDir), worldDir) * t.rotation;
        }

        void Solve(Arm a)
        {
            if (a == null || a.Upper == null || a.Weight <= .001f) return;
            // 以当前肩点为基准(身体可能在倾斜/移动)
            Vector3 S = a.Upper.position; Vector3 to = a.Target - S; float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a.L1 - a.L2) + .02f, a.L1 + a.L2 - .005f);
            Vector3 dir = to.sqrMagnitude > 1e-6f ? to.normalized : Vector3.forward;
            float cosA = Mathf.Clamp((a.L1 * a.L1 + d * d - a.L2 * a.L2) / (2f * a.L1 * d), -1f, 1f); float sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 pole = a.Pole - S; pole -= dir * Vector3.Dot(pole, dir); if (pole.sqrMagnitude < 1e-6f) pole = Vector3.down; pole.Normalize();
            Vector3 E = S + dir * (a.L1 * cosA) + pole * (a.L1 * sinA);
            Quaternion keepU = a.Upper.localRotation, keepL = a.Lower.localRotation;
            Aim(a.Upper, a.RestUpper, a.DirUpper, (E - S).normalized);
            Aim(a.Lower, a.RestLower, a.DirLower, (S + dir * d - E).normalized);
            if (Mathf.Abs(a.Roll) > .1f) a.Lower.rotation = Quaternion.AngleAxis(a.Roll, (S + dir * d - E).normalized) * a.Lower.rotation;
            if (a.Weight < .999f) { a.Upper.localRotation = Quaternion.Slerp(keepU, a.Upper.localRotation, a.Weight); a.Lower.localRotation = Quaternion.Slerp(keepL, a.Lower.localRotation, a.Weight); }
            if (a.OrientHand && a.Mid != null && a.WantFinger.sqrMagnitude > .01f)
            {
                Quaternion want = Quaternion.LookRotation(a.WantFinger, a.WantPalm) * Quaternion.Inverse(Quaternion.LookRotation(a.LF, a.LP));
                a.Hand.rotation = Quaternion.Slerp(a.Hand.rotation, want, a.Weight);
            }
            // 手指
            if (a.Curl != null)
                for (int i = 0; i < a.Curl.Length; i++)
                {
                    var f = a.Curl[i]; if (f == null) continue;
                    f.localRotation = Quaternion.Slerp(a.CurlRest[i], a.CurlRest[i] * Quaternion.Euler(0, 0, -a.Side * a.CurlDeg[i]), a.CurlK * a.Weight);
                }
        }

        void LateUpdate() { Pm.Begin(); Solve(R); Solve(L); Pm.End(); }
        static readonly Unity.Profiling.ProfilerMarker Pm = new Unity.Profiling.ProfilerMarker("QY.VrmPose");      // 帧时间分项(AutoShot perf)
        /// <summary>立即解一次(凡人群众烘动画贴图时用: MortalCrowd.cs)。</summary>
        public void SolveNow() { Solve(R); Solve(L); }
    }
}
