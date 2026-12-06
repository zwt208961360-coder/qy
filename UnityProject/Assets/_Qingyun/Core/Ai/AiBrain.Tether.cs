using System;

namespace Qingyun.Core
{
    public partial class AiState
    {
        /// <summary>
        /// 跟随锚点(带队修士跟着本队, Sim.MortalGuard 每帧写): 锚点(本队所在处) / 跟随圈半径 / 本队的水平速度(米/秒) / 剩余秒数(关卡不再写就自动失效)。
        /// 生效时 AiBrain 的走位改为"在本队周围作战": 圈里照常游斗、躲招, 往圈外走的分量去掉; 出了圈就往回走; 部下推进 / 冲锋时随队速度一起走;
        /// 看不见敌人时回队里待着(不再朝最近的敌人摸过去); 进攻性遁术只冲圈里的人去; 腾空不高出锚点 TetherUp 米。
        /// </summary>
        public Vec3 TetherC, TetherV; public float TetherR, TetherT;
        /// <summary>出了圈往回走的下一个路点(关卡给的绕行, 例如城门没破时经门洞; 默认 = 锚点)。</summary>
        public Vec3 TetherGo;
    }

    public static partial class AiBrain
    {
        /// <summary>跟随锚点生效时最多高出锚点这么多米(在本队头顶低空作战, 不飞到高空去和敌修对耗)。</summary>
        public const float TetherUp = 6f;

        static bool Tethered(AiState ai) => ai != null && ai.TetherT > 0;

        /// <summary>跟着本队的人此刻不该停下(调息 / 退开回蓝): 人在圈外, 或本队正在推进。</summary>
        static bool TetherBusy(Actor A, AiState ai)
        {
            if (!Tethered(ai)) return false;
            float dx = A.Pos.X - ai.TetherC.X, dz = A.Pos.Z - ai.TetherC.Z;
            return dx * dx + dz * dz > ai.TetherR * ai.TetherR || ai.TetherV.X * ai.TetherV.X + ai.TetherV.Z * ai.TetherV.Z > 1.5f * 1.5f;
        }

        /// <summary>目标在跟随圈里(进攻性遁术只冲圈里的人去; 没有跟随锚点 = 不限)。</summary>
        static bool InTether(AiState ai, Actor B)
        {
            if (!Tethered(ai) || B == null) return true;
            float dx = B.Pos.X - ai.TetherC.X, dz = B.Pos.Z - ai.TetherC.Z;
            return dx * dx + dz * dz <= ai.TetherR * ai.TetherR;
        }

        /// <summary>
        /// 跟随锚点(Think 末尾, 算完通用 / 门派 / 回蓝走位之后): 把想走的方向改成"在本队周围作战"。
        /// 余波预警圈等保命的躲闪在 Think 之后由关卡另做(SkyDodge 等), 不受此限。
        /// </summary>
        static void AiTether(Actor A, AiState ai, Actor T2, IWorldView w, float dt, ref Vec3 mv)
        {
            if (!Tethered(ai)) return;
            ai.TetherT = MathF.Max(0, ai.TetherT - dt);
            float R = MathF.Max(1f, ai.TetherR), spd = MathF.Max(.1f, w.T.MISC.BASE_RUN * MathF.Max(.1f, A.St.Spd));
            var off = new Vec3(A.Pos.X - ai.TetherC.X, 0, A.Pos.Z - ai.TetherC.Z); float d = off.Length;
            var n = d > 1e-3f ? off / d : Vec3.Zero;
            var v = new Vec3(ai.TetherV.X, 0, ai.TetherV.Z) / spd;      // 随队速度(换成走位输入的单位)
            var m = new Vec3(mv.X, 0, mv.Z);
            if (T2 == null) m = d > 2f ? -n * MathF.Min(1f, d / 6f) : Vec3.Zero;      // 看不见敌人: 回队里待着, 不朝最近的敌人摸过去
            if (d > R)
            {   // 出了圈: 往回走(越远越急; 隔着墙就按关卡给的路点绕), 远了开遁追上本队
                var g = new Vec3(ai.TetherGo.X - A.Pos.X, 0, ai.TetherGo.Z - A.Pos.Z); float gl = g.Length;
                m = (gl > .5f ? g / gl : -n) * MathUtil.Clamp((d - R) / 4f + .4f, .4f, 1f);
                A.WantDash = d > R + 12f && A.Ling > A.MaxLing * .35f;
            }
            else
            {   // 圈里: 照常游斗、躲招, 只是越靠圈边, 往外走的分量去得越多
                float o = m.X * n.X + m.Z * n.Z, k = MathUtil.Clamp((d - R * .5f) / (R * .5f), 0, 1);
                if (o > 0) m -= n * (o * k);
            }
            m += v;
            if (m.LengthSq > 1) m = m.Normalized();
            mv.X = m.X; mv.Z = m.Z;
            if (A.Fly && d <= R + 4f) { float top = ai.TetherC.Y + TetherUp; if (A.Pos.Y > top) mv.Y = MathF.Min(mv.Y, MathUtil.Clamp((top - A.Pos.Y) * .5f, -1, 0)); }      // 圈外赶路不压高度(要越墙)
        }
    }
}
