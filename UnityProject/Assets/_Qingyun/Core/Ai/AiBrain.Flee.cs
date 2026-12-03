using System;

namespace Qingyun.Core
{
    public static partial class AiBrain
    {
        /// <summary>
        /// 逃跑 AI(山道截杀): 未察觉时沿山道边走边聊; 察觉后各自沿航点飞遁(腾云 + 遁)。
        /// 墨寒追到 12 米内 → 回身缠斗 2~3 秒(交回原 AI), FleeBackCd 防抖; 被束缚时原地硬拼(交回原 AI)。
        /// </summary>
        static bool AiFlee(Actor A, float dt, IWorldView w, IActorActions act, ref InputFrame fr)
        {
            if (AiEvil4(A, dt, w, act, ref fr)) return true;      // 邪道第四章: 同伴潜伏随行 / 林霜取丹(AiBrain.Evil4.cs)
            var sim = w as Sim; if (sim == null || !sim.EvilFight) return false;
            if (sim.EvilThink(A, dt, act, ref fr))
            {
                // 古修洞府: 顾长风一心破禁 / 夺宝 / 遁走时仍会格挡来剑
                if (sim.FightKind == "evil_palace" && A == sim.PalaceBoss && !A.Dead && !A.Gone && A.Ai != null)
                {
                    w.ComputeThreats(A); AiDefend(A, A.Ai, A.Ai.Skill, w, act, ref fr);
                    if (A.ShieldUp && w.Time > A.Ai.GuardUntil) act.LowerGuard(A);
                }
                return true;
            }
            var ai = A.Ai; if (ai == null || !ai.Flee || A.Dead || A.Escaped || A.FleePath == null) return false;
            var P = w.Player; var rng = w.Rng; float now = w.Time;
            var env = w.Env;
            if (ai.FleeStage == 0)
            {
                // 行走: 沿路慢行
                Vec3 mv0 = PathDir(A, 5f);
                A.Mv = mv0 * .42f; A.WantDash = false; A.WantLand = true; fr.Move = A.Mv; fr.WantLand = true;
                if (mv0.LengthSq > .01f) A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(mv0.X, mv0.Z), 1 - MathF.Exp(-dt * 5));
                return true;
            }
            // —— 回身缠斗 / 被束缚: 交回原 AI ——
            if (ai.FleeBackCd > 0) ai.FleeBackCd -= dt;
            if (A.Bind > 0) return false;
            if (ai.FleeBackT > 0) { ai.FleeBackT -= dt; if (ai.FleeBackT <= 0) ai.FleeBackCd = 3.5f; return false; }
            if (P != null && !P.Dead && Sim.FlatDist(A.Pos, P.Pos) < 12 && ai.FleeBackCd <= 0)
            {
                ai.FleeBackT = rng.Range(2f, 3f); return false;
            }
            // —— 飞遁 ——
            if (!A.Fly && A.St.CanFly)
            {
                bool blocked = false; if (A.CloudBroken) { ai.CloudT -= dt; blocked = ai.CloudT > 0; }
                if (!blocked && act.CloudCast(A)) { A.Vel.Y = 2; fr.CloudCast = true; }
            }
            Vec3 dir = PathDir(A, 7f);
            Vec3 mv = dir;
            if (A.Fly)
            {
                float g = MathF.Max(env.TerrainH(A.Pos.X, A.Pos.Z), env.TerrainH(A.Pos.X + dir.X * 10, A.Pos.Z + dir.Z * 10));
                float wantY = MathF.Max(g, -6) + 3.5f; mv.Y = MathUtil.Clamp((wantY - A.Pos.Y) * .5f, -1, 1);
            }
            A.WantDash = A.Ling > A.MaxLing * .12f; A.WantLand = false;
            if (dir.LengthSq > .01f) A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(dir.X, dir.Z), 1 - MathF.Exp(-dt * 8));
            if (mv.LengthSq > 1) mv = mv.Normalized();
            A.Mv = mv; fr.Move = mv; fr.Dash = A.WantDash; fr.WantLand = false;
            // 逃跑途中仍会格挡来剑
            w.ComputeThreats(A); AiDefend(A, ai, ai.Skill, w, act, ref fr);
            if (A.ShieldUp && now > ai.GuardUntil) act.LowerGuard(A);
            return true;
        }

        /// <summary>朝当前航点的水平单位方向; 到达(水平 &lt; reach 米)则推进到下一个航点。</summary>
        static Vec3 PathDir(Actor A, float reach)
        {
            var path = A.FleePath; var ai = A.Ai;
            while (ai.FleeWp < path.Count - 1 && Sim.FlatDist(A.Pos, path[ai.FleeWp]) < reach) ai.FleeWp++;
            if (ai.FleeWp >= path.Count) return Vec3.Zero;
            var t = path[ai.FleeWp]; var d = new Vec3(t.X - A.Pos.X, 0, t.Z - A.Pos.Z);
            return d.LengthSq > .01f ? d.Normalized() : Vec3.Zero;
        }
    }
}
