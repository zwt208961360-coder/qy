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
        /// <summary>带队修士截短的防御遁法: 在遁 / 到点收遁的时刻; 截短后躲不开改侧移: 剩余秒数 / 方向(XZ)。</summary>
        public bool TetherBlinkOn; public float TetherBlinkEnd, TetherSideT; public Vec3 TetherSide;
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

        /// <summary>带队修士防御遁法的落点最多出跟随圈这么多米(超了截短飞行); 截短后飞不出 TetherBlinkMin 米就算躲不开(改举防御法宝 / 侧移)。</summary>
        public const float TetherBlinkPad = 6f, TetherBlinkMin = 3f, TetherSideDur = .45f;

        /// <summary>遁法水平速度 / 不截短时的飞行秒数(与 Sim.BloodEscape 血遁 2 秒、Sim.StartSwordMerge AI 人剑合一 1.3 秒一致)。</summary>
        static float BlinkSpeed(Actor A, Tuning T) => A.Evil ? T.MISC.BASE_RUN * A.St.Spd * 2.4f : T.Sword.Speed * A.St.Wspd;
        static float BlinkFullT(Actor A) => A.Evil ? 2f : 1.3f;

        /// <summary>从 P 沿 d(XZ 单位向量)走多远落点还在以 C 为心、半径 R 的圈里(P 在圈外时: 朝圈里飞到穿出点为止, 不朝圈里就是 0 / 最近点)。</summary>
        static float RayInCircle(Vec3 P, Vec3 d, Vec3 C, float R)
        {
            float px = P.X - C.X, pz = P.Z - C.Z, b = px * d.X + pz * d.Z, c = px * px + pz * pz - R * R, disc = b * b - c;
            if (disc < 0) return MathF.Max(0, -b);      // 射线碰不到圈: 最多飞到离锚点最近处
            float s2 = -b + MathF.Sqrt(disc); return MathF.Max(0, s2);
        }

        /// <summary>
        /// 带队修士(有跟随圈)的防御遁法(保命照放, 敌我同一套; 没带队的不走这里): 在躲得开来招的方向里(左右侧闪; 重招另有带后撤的两个斜向, 排在侧闪之后)
        /// 挑落点离本队锚点最近的; 落点不出跟随圈外 TetherBlinkPad 米, 超了就截短飞行时间(hold 秒, &lt;0 = 不截短)。
        /// 每个方向截短后都飞不出 TetherBlinkMin 米 = 躲不开, 返回 false(调用方改举防御法宝 / 侧移)。
        /// </summary>
        static bool TetherDodge(Actor A, AiState ai, Vec3 side, Vec3 away, bool heavy, Tuning T, out Vec3 dir, out float hold)
        {
            dir = side; hold = -1;
            float v = MathF.Max(.1f, BlinkSpeed(A, T)), full = v * BlinkFullT(A), lim = MathF.Max(1f, ai.TetherR) + TetherBlinkPad;
            side.Y = 0; if (side.LengthSq < 1e-6f) return false; side = side.Normalized();
            away.Y = 0;
            float best = float.MaxValue, bs = 0; Vec3 bd = side;
            for (int k = 0; k < 4; k++)
            {
                if (k >= 2 && (!heavy || away.LengthSq < 1e-4f)) break;
                Vec3 d = k < 2 ? side * (k == 0 ? 1 : -1) : (side * (k == 2 ? 1 : -1) + away.Normalized() * .8f).Normalized();
                float s = MathF.Min(full, RayInCircle(A.Pos, d, ai.TetherC, lim)); if (s < TetherBlinkMin) continue;
                float lx = A.Pos.X + d.X * s - ai.TetherC.X, lz = A.Pos.Z + d.Z * s - ai.TetherC.Z;
                float sc = MathF.Sqrt(lx * lx + lz * lz) + (k >= 2 ? 3f : 0);      // 侧闪优先
                if (sc < best) { best = sc; bd = d; bs = s; }
            }
            if (best == float.MaxValue) return false;
            dir = bd; hold = bs < full - .05f ? bs / v : -1; return true;
        }

        /// <summary>截短的防御遁法开始: 记下收遁时刻(hold &lt; 0 = 不截短, 但飞出圈外 TetherBlinkPad 米仍收)。</summary>
        static void TetherBlinkHold(AiState ai, float now, float hold) { ai.TetherBlinkOn = true; ai.TetherBlinkEnd = hold >= 0 ? now + hold : float.MaxValue; }

        /// <summary>AiDefend 开头: 截短的防御遁法到点, 或已飞出跟随圈外 TetherBlinkPad 米还在往外飞, 就收遁。</summary>
        static void TetherBlinkTick(Actor A, AiState ai, float now)
        {
            if (!ai.TetherBlinkOn) return;
            bool flying = A.MergeT > 0 || (A.Evil && A.BloodDashT > 0);
            if (!flying) { ai.TetherBlinkOn = false; return; }
            float dx = A.Pos.X - ai.TetherC.X, dz = A.Pos.Z - ai.TetherC.Z, lim = MathF.Max(1f, ai.TetherR) + TetherBlinkPad;
            bool outward = dx * A.Vel.X + dz * A.Vel.Z > 0;
            if (now >= ai.TetherBlinkEnd || (outward && dx * dx + dz * dz > lim * lim)) { EndTb(A); ai.TetherBlinkOn = false; }
        }

        static int NCloseOf(Actor A, Threat th) { int n = 0; for (int j = 0; j < A.NThr; j++) if (!A.Threats[j].Blind && MathF.Abs(A.Threats[j].Eta - th.Eta) < .6f) n++; return n; }

        /// <summary>截短后躲不开: 改举防御法宝(按来招挑, 同 PickDefense); 没有可举的就往本队那边侧移(TetherSideDur 秒, AiTether 里执行)。</summary>
        static void TetherDodgeFallback(Actor A, AiState ai, Threat th, Vec3 side, Tuning T, IActorActions act, float now, ref InputFrame fr)
        {
            var kind = PickDefense(A, th, NCloseOf(A, th), true, T);
            if (kind.HasValue && (A.ShieldUp || act.RaiseGuard(A, kind.Value))) { ai.GuardUntil = MathF.Max(ai.GuardUntil, now + .3f); fr.Guard = kind; return; }
            TetherSidestep(A, ai, side);
        }

        /// <summary>往本队那边侧移一小段(左右两个侧向里挑朝锚点的那个)。</summary>
        static void TetherSidestep(Actor A, AiState ai, Vec3 side)
        {
            side.Y = 0; if (side.LengthSq < 1e-6f) return; side = side.Normalized();
            float tx = ai.TetherC.X - A.Pos.X, tz = ai.TetherC.Z - A.Pos.Z;
            if (side.X * tx + side.Z * tz < 0) side = side * -1;
            ai.TetherSide = side; ai.TetherSideT = TetherSideDur;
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
            if (ai.TetherSideT > 0) { ai.TetherSideT -= dt; m = ai.TetherSide; A.WantDash = true; }      // 防御遁法截短后躲不开: 往本队那边侧移(TetherSidestep)
            if (m.LengthSq > 1) m = m.Normalized();
            mv.X = m.X; mv.Z = m.Z;
            if (A.Fly && d <= R + 4f) { float top = ai.TetherC.Y + TetherUp; if (A.Pos.Y > top) mv.Y = MathF.Min(mv.Y, MathUtil.Clamp((top - A.Pos.Y) * .5f, -1, 0)); }      // 圈外赶路不压高度(要越墙)
        }
    }
}
