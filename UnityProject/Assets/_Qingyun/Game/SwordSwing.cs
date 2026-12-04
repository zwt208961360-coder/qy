using UnityEngine;

namespace Qingyun.Game
{
    /// <summary>
    /// 单手持剑/刀的右手斜斩(右上 → 左下, 平中带劈), 主角随身剑近身斩与凡人剑兵/刀盾手/弓手拔剑共用同一条相位曲线。
    /// 坐标: 身体局部(脚底原点, +z 前, +x 右, +y 上, 米)。u ∈ [0,1] 是出手相位:
    ///   0 → PrepEnd  引剑: 腰先右转, 右手把剑提到右肩后, 剑尖指向后上方, 刃口朝前;
    ///   PrepEnd → HitU 挥弧: 腰先回转(腰带肩), 肘领着前臂向前(肩带肘), 手腕最后甩出(肘带腕), 剑在 HitU 时刚好指向正前方 = 刀过目标;
    ///   HitU → 1  顺势带过: 剑划到身体左下方, 腰转到左侧;
    ///   之后 Recover(r) 收招回到持剑待机。
    /// 主角: u = 1 - SlashT/SlashMax, Core 在挥到 40% 时结算伤害(Sim.Movement.cs: SlashMax - SlashT >= SlashMax * .4f) → HitU = .4。
    /// 凡人: 前摇(GxAct.Wind)走完时结算(StrikeT), 所以前摇 ActT/wind 映射到 [0, HitU], 结算之后 [HitU, 1] 用 FollowT 秒。
    /// </summary>
    public static class SwordSwing
    {
        public const float HitU = .4f, PrepEnd = .24f;
        /// <summary>凡人: 结算后顺势带过所需秒数; 收招秒数。</summary>
        public const float MortalFollowT = .32f, MortalRecoverT = .45f, PlayerRecoverT = .26f;

        public struct Pose
        {
            /// <summary>剑柄中点(握拳中心)。</summary>
            public Vector3 Grip;
            /// <summary>剑身方向(柄 → 尖), 刃口朝向(⊥剑身, 指向剑刃运动的方向 = 握拳时指节朝向)。</summary>
            public Vector3 Blade, Edge;
            /// <summary>肘的方向提示点。</summary>
            public Vector3 Pole;
            /// <summary>左手(空手)位置: 与右手反向, 引剑时前伸, 斩出时后拉。</summary>
            public Vector3 Off;
            /// <summary>上身扭转(度, + = 向右转)、前俯(度)。</summary>
            public float Yaw, Pitch;
        }

        struct Key { public float U; public Vector3 G, B, E, P, O; public float Yaw, Pitch; }
        static Key K(float u, Vector3 g, Vector3 b, Vector3 e, Vector3 p, Vector3 o, float yaw, float pitch) { return new Key { U = u, G = g, B = b, E = e, P = p, O = o, Yaw = yaw, Pitch = pitch }; }

        // 关键帧: 引剑 / 挥弧 / 命中 / 带过。刃口方向 = 下一刻剑刃要去的方向。
        static readonly Key[] Keys =
        {
            K(0f,   new Vector3(.22f, 1.04f, .34f),  new Vector3(.05f, .5f, .86f),   new Vector3(0f, -.35f, .9f),  new Vector3(.55f, .9f, -.1f),  new Vector3(-.26f, .98f, .2f),  0f,  2f),     // 持剑中段
            K(PrepEnd, new Vector3(.38f, 1.5f, -.04f), new Vector3(.3f, .48f, -.82f), new Vector3(-.35f, -.15f, .9f), new Vector3(.75f, .95f, -.3f), new Vector3(-.16f, 1.2f, .4f), 38f, -3f),  // 引剑: 剑扛到右肩后, 左手前伸
            K(.33f, new Vector3(.46f, 1.42f, .28f),  new Vector3(.94f, .22f, -.26f), new Vector3(-.1f, -.15f, 1f),  new Vector3(.8f, .9f, .05f),  new Vector3(-.22f, 1.12f, .25f), 18f, 2f),     // 肘领前, 腕后坠: 剑仍指向右后
            K(HitU, new Vector3(.17f, 1.27f, .58f),  new Vector3(-.16f, -.08f, 1f),  new Vector3(-1f, -.22f, -.1f), new Vector3(.65f, .85f, .25f), new Vector3(-.3f, 1.04f, -.02f), -6f, 8f),    // 命中: 剑过正前方, 臂伸直
            K(.5f,  new Vector3(-.16f, 1.12f, .5f),  new Vector3(-.9f, -.22f, .36f), new Vector3(-.3f, -.3f, -.9f), new Vector3(.35f, .7f, .35f), new Vector3(-.34f, 1f, -.1f),   -30f, 10f),
            K(.66f, new Vector3(-.3f, 1f, .32f),     new Vector3(-.58f, -.46f, -.66f), new Vector3(.2f, -.9f, -.3f), new Vector3(.25f, .6f, .3f),  new Vector3(-.34f, .98f, -.12f), -42f, 9f),  // 带过: 剑尖落到左后下方
            K(1f,   new Vector3(-.24f, 1.0f, .36f),  new Vector3(-.55f, -.5f, -.6f), new Vector3(.25f, -.9f, -.3f), new Vector3(.3f, .62f, .3f),  new Vector3(-.32f, .98f, -.1f), -36f, 6f),
        };

        static Vector3 CR(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return .5f * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3);
        }
        static Quaternion Frame(Vector3 b, Vector3 e) { b.Normalize(); e = Vector3.ProjectOnPlane(e, b).normalized; return Quaternion.LookRotation(b, Vector3.Cross(b, e)); }

        /// <summary>出手相位 u ∈ [0,1] 的姿势(身体局部)。</summary>
        public static Pose Sample(float u)
        {
            u = Mathf.Clamp01(u);
            int i = 0; while (i < Keys.Length - 2 && u > Keys[i + 1].U) i++;
            var a = Keys[i]; var b = Keys[i + 1];
            float t = Mathf.Clamp01((u - a.U) / Mathf.Max(1e-4f, b.U - a.U));
            if (i == 0) t = t * t * (3 - 2 * t);      // 引剑缓起缓停(蓄势), 挥弧段保持线性(速度峰值落在命中附近)
            var p0 = Keys[Mathf.Max(0, i - 1)].G; var p3 = Keys[Mathf.Min(Keys.Length - 1, i + 2)].G;
            var q = Quaternion.Slerp(Frame(a.B, a.E), Frame(b.B, b.E), t);
            var s = new Pose
            {
                Grip = CR(p0, a.G, b.G, p3, t),
                Blade = q * Vector3.forward, Edge = q * Vector3.right,
                Pole = Vector3.Lerp(a.P, b.P, t), Off = Vector3.Lerp(a.O, b.O, t),
                Yaw = Mathf.Lerp(a.Yaw, b.Yaw, t), Pitch = Mathf.Lerp(a.Pitch, b.Pitch, t),
            };
            return s;
        }

        /// <summary>收招: r ∈ [0,1] 从带过(u = 1)回到持剑中段(u = 0)。</summary>
        public static Pose Recover(float r)
        {
            r = Mathf.Clamp01(r); r = r * r * (3 - 2 * r);
            var a = Sample(1f); var b = Sample(0f);
            var q = Quaternion.Slerp(Frame(a.Blade, a.Edge), Frame(b.Blade, b.Edge), r);
            return new Pose
            {
                Grip = Vector3.Lerp(a.Grip, b.Grip, r) + Vector3.up * (.08f * Mathf.Sin(r * Mathf.PI)),      // 收剑时手略上提再落回
                Blade = q * Vector3.forward, Edge = q * Vector3.right, Pole = Vector3.Lerp(a.Pole, b.Pole, r), Off = Vector3.Lerp(a.Off, b.Off, r),
                Yaw = Mathf.Lerp(a.Yaw, b.Yaw, r), Pitch = Mathf.Lerp(a.Pitch, b.Pitch, r),
            };
        }

        /// <summary>左右镜像(左手持剑: 由左向右斩)。</summary>
        public static Pose Mirror(Pose p)
        {
            p.Grip.x = -p.Grip.x; p.Blade.x = -p.Blade.x; p.Edge.x = -p.Edge.x; p.Pole.x = -p.Pole.x; p.Off.x = -p.Off.x; p.Yaw = -p.Yaw;
            return p;
        }

        /// <summary>
        /// 握剑手的 IK 朝向: 指节(VrmPose.WantFinger)朝刃口, 掌心(WantPalm)使「掌心 × 指节」= 剑身方向(右手); 左手反过来。
        /// 拳心(剑柄中点)到腕骨的偏移由调用方按手的大小给出。
        /// </summary>
        public static void HandFrame(Vector3 blade, Vector3 edge, bool right, out Vector3 finger, out Vector3 palm)
        {
            blade.Normalize(); finger = Vector3.ProjectOnPlane(edge, blade).normalized;
            palm = right ? Vector3.Cross(finger, blade) : Vector3.Cross(blade, finger);
        }

        /// <summary>凡人(观星楼): 由前摇进度 / 结算后时间得出相位。wind01 = ActT/前摇时长(前摇中), sinceStrike = 距结算秒数(结算后, 否则 &lt; 0)。返回 &lt; 0 表示不在出手中; 1..2 表示收招(1 + r)。</summary>
        public static float MortalPhase(float wind01, float sinceStrike)
        {
            if (wind01 >= 0) return Mathf.Clamp01(wind01) * HitU;
            if (sinceStrike < 0) return -1;
            if (sinceStrike < MortalFollowT) return HitU + (1 - HitU) * sinceStrike / MortalFollowT;
            float r = (sinceStrike - MortalFollowT) / MortalRecoverT; return r < 1 ? 1 + r : -1;
        }
    }
}
