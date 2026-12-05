using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 随身剑近身斩的挥剑动作(SwordSwing 相位曲线, 与凡人剑兵共用):
    /// 青云弟子平时左手拄剑(模型左手就是握剑拳形)、右手掐剑指, 所以近身斩由左手执剑正手从左向右横斩 —— 与 Core 里随身剑扫过的方向一致
    /// (Sim.Movement.cs: SlashYaw + MELEE_CONE/2 → -MELEE_CONE/2, 画面上是由左到右); 右手剑指反向后拉配重。
    /// 相位 u = 1 - SlashT/SlashMax, Core 在 u = .4 结算伤害, 曲线在 u = .4 时剑刚好扫过正前方(刀过目标)。SlashT 结束后再收招 PlayerRecoverT 秒回到拄剑。
    /// 上身扭转写在 chest 骨上(头反向转回, 眼睛盯着目标); 手的目标点/朝向都取「倾斜后的身体」坐标系(BodyPt/BodyDir), 飞行前冲时也跟得上。
    /// 第一人称: 身体整体隐藏, 挥剑期间单独显示左前臂 + 手(同一套骨骼蒙皮的子网格), 弧线整体略抬高, 剑在视野下半部扫过。
    /// </summary>
    public partial class ActorView
    {
        float _spW, _swRec; bool _swOn; Transform _cbHead; SkinnedMeshRenderer _fpArmL; bool _fpArmLTried;
        /// <summary>剑柄中点在剑模型局部的 z(剑尖 +z, 护手在原点)。</summary>
        const float GripZ = -.14f, SwordScale = .62f;
        /// <summary>第一人称挥剑时整套(隐藏的)骨架相对身体的平移(身体局部: 右/上/前)。</summary>
        static readonly Vector3 FpShift = new Vector3(.06f, -.16f, .45f);

        /// <summary>挥剑中(含收招)时 &gt; 0: 这一帧的剑已由 SwingPose 摆好。</summary>
        bool Swinging { get { return _spW > 0; } }

        void SwingPose(bool firstPerson, Actor a)
        {
            bool can = _pose != null && _sword != null && a.Loadout.Guard && !a.Dead && !a.ShieldUp && a.CtlW == null && a.MergeT <= 0 && a.Bind <= 0 && Sects.UsesGuardSword(a);
            SwordSwing.Pose p = default(SwordSwing.Pose); float w = 0;
            if (can && a.SlashT > 0 && a.SlashMax > 0) { _swOn = true; _swRec = 0; p = SwordSwing.Mirror(SwordSwing.Sample(1 - a.SlashT / a.SlashMax)); w = 1; }
            else if (can && _swOn)
            {
                _swRec += Time.deltaTime; float r = _swRec / SwordSwing.PlayerRecoverT;
                if (r >= 1) _swOn = false;
                else { p = SwordSwing.Mirror(SwordSwing.Recover(r)); float k = Mathf.Clamp01((r - .5f) / .5f); w = 1 - k * k * (3 - 2 * k); }
            }
            else _swOn = false;
            _spW = w;
            if (_cbHead == null && _cm != null) _cbHead = CharBone("head");
            if (_cbChest != null) _cbChest.localRotation = w > 0 ? Quaternion.Euler(p.Pitch * w, p.Yaw * w, 0) : Quaternion.identity;
            if (_cbHead != null) _cbHead.localRotation = w > 0 ? Quaternion.Euler(-p.Pitch * .6f * w, -p.Yaw * .75f * w, 0) : Quaternion.identity;      // 头转回来盯住目标
            FpArmL(firstPerson && w > 0);
            // 第一人称: 身体整体是隐藏的, 只露左前臂和剑。把整套骨架(连同挥弧)往前推、往下压 FpShift → 手臂离镜头远一倍、显得小,
            // 挥弧落在画面下半部, 不再贴脸/占半屏/从屏幕边缘进出; 随挥剑权重 w 渐入渐出, 不会硬切。
            var fpOff = firstPerson ? FpShift * w : Vector3.zero;
            if (_cm != null) _cm.transform.localPosition = fpOff;
            if (w <= 0) return;

            // 斩击方向: 身体朝向 → 起手时锁定的 SlashYaw(最多偏 60°)
            float dy = Mathf.Clamp(Mathf.DeltaAngle(0, (Quaternion.Inverse(U.YawRot(a.Yaw)) * U.YawRot(a.SlashYaw)).eulerAngles.y), -60f, 60f);
            var dq = Quaternion.Euler(0, dy, 0);
            System.Func<Vector3, Vector3> Pt = v => BodyPt(dq * v + fpOff);
            System.Func<Vector3, Vector3> Dir = d => BodyDir(dq * d).normalized;

            // 剑: 握在左拳里, 与拄剑姿势按权重混合(收招时回到左前方剑尖朝下)
            var blade = Dir(p.Blade); var edge = Dir(p.Edge);
            if (firstPerson) blade = Vector3.Slerp(blade, Dir(new Vector3(0f, .3f, 1f)), .45f).normalized;      // 第一人称: 剑身偏向前方, 引剑时剑不再从镜头旁边竖着戳出画面
            var grip = Pt(p.Grip);
            var swRot = Quaternion.LookRotation(blade, Vector3.Cross(blade, edge));
            var swPos = grip - swRot * new Vector3(0, 0, GripZ * SwordScale);
            Vector3 idlePos; Quaternion idleRot; SwordRest(out idlePos, out idleRot);      // 收招回到拄剑(奔跑中则回到背后)
            _sword.transform.SetPositionAndRotation(Vector3.Lerp(idlePos, swPos, w), Quaternion.Slerp(idleRot, swRot, w));
            _sword.transform.localScale = Vector3.one * SwordScale;

            if (_pose.L != null)
            {
                var st = _sword.transform; var g = st.TransformPoint(new Vector3(0, 0, GripZ));
                Vector3 f, pl; SwordSwing.HandFrame(st.forward, st.right, false, out f, out pl);
                if (w < 1)
                {   // 拄剑的握法(拇指朝剑首)与挥剑的握法(拇指朝剑身)之间转腕
                    var gf = BodyDir(new Vector3(.32f, -.22f, .92f)).normalized; var gp = BodyDir(new Vector3(1f, 0f, -.3f)).normalized;
                    var hq = Quaternion.Slerp(Quaternion.LookRotation(gf, gp), Quaternion.LookRotation(f, pl), w);
                    f = hq * Vector3.forward; pl = hq * Vector3.up;
                }
                _pose.L.Weight = Mathf.Max(_pose.L.Weight, w); _pose.L.OrientHand = true; _pose.L.WantFinger = f; _pose.L.WantPalm = pl;
                _pose.L.Target = _cm != null ? g - f * .072f - Vector3.ProjectOnPlane(pl, f).normalized * .024f : g;
                _pose.L.Pole = Vector3.Lerp(BodyPt(new Vector3(-.5f, .85f, -.1f)), Pt(p.Pole), w);
            }
            if (_pose.R != null && !firstPerson)
            {   // 剑指: 引剑时前指, 斩出时后拉配重
                _pose.R.Weight = Mathf.Max(_pose.R.Weight, w);
                _pose.R.Target = Vector3.Lerp(_pose.R.Target, Pt(p.Off), w);
                _pose.R.Pole = Vector3.Lerp(_pose.R.Pole, Pt(new Vector3(.55f, .9f, -.25f)), w);
            }
        }

        /// <summary>第一人称挥剑时显示的左前臂 + 手(从精致人物的蒙皮数据里挑出只受 foreL/handL/slvL 影响的三角面, 共用骨骼)。</summary>
        void FpArmL(bool on)
        {
            if (!on) { if (_fpArmL != null && _fpArmL.enabled) _fpArmL.enabled = false; return; }
            if (_fpArmL == null && !_fpArmLTried && _cm != null && _cmB != null)
            {
                _fpArmLTried = true;
                var mesh = CharModels.SubMesh(_cmId, _cmPal, new[] { "foreL", "handL", "slvL" }, .5f);
                var src = _cm.GetComponent<SkinnedMeshRenderer>();
                if (mesh != null && src != null)
                {
                    var g = new GameObject("fpArmL"); g.transform.SetParent(_cm.transform, false);
                    _fpArmL = g.AddComponent<SkinnedMeshRenderer>(); _fpArmL.sharedMesh = mesh; _fpArmL.bones = src.bones; _fpArmL.rootBone = src.rootBone;
                    _fpArmL.sharedMaterial = src.sharedMaterial; _fpArmL.localBounds = src.localBounds; _fpArmL.updateWhenOffscreen = true;
                    _fpArmL.shadowCastingMode = ShadowCastingMode.Off; _fpArmL.receiveShadows = false; _fpArmL.enabled = false;
                }
            }
            if (_fpArmL != null && !_fpArmL.enabled) _fpArmL.enabled = true;
        }
    }
}
