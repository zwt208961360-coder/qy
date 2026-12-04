using System;

namespace Qingyun.Core
{
    public partial class AiState
    {
        /// <summary>战术遁法: 下次允许的时间 / 反应倒计时(-1 = 未起) / 当前遁法用途(0 无 1 截击 2 欺身 3 闪避) / 追的人 / 闪避剩余秒数。</summary>
        public float TbNext, TbReact = -1, TbHold; public int TbMode; public Actor TbTgt;
    }

    public static partial class AiBrain
    {
        public const float TbGap = 4f, TbLead = .6f, TbFastSpd = 6f, TbNear = 14f, TbFar = 60f, TbDryDist = 9f, TbDodgeR = 30f, TbDodgeHold = .45f;

        /// <summary>
        /// 战术遁法(正道人剑合一 / 邪修血遁): 截击快速远离或逃跑的敌人、扑向法力枯竭的敌人、横向躲开瞄着自己蓄力的重招。
        /// 反应延迟随技能, 每人至少间隔 TbGap 秒; 玩家下令脱离/恢复(Tactic 2/3)时不用。幽冥刺由 AntiYouming 处理。
        /// </summary>
        static void AiTacticalBlink(Actor A, Actor T2, bool brawl, bool skip, IWorldView w, IActorActions act, AiState ai, float dt, ref InputFrame fr)
        {
            // —— 已在遁中: 截击/欺身一路咬住提前量点, 贴身收; 闪避飞一小段就收 ——
            if (ai.TacticT > 0 && (ai.Tactic == 2 || ai.Tactic == 3)) skip = true;
            if (ai.TbMode != 0 && skip) { ai.TbMode = 0; ai.TbTgt = null; }      // 破幽冥刺/林霜追击/玩家指令接管遁法方向
            if (ai.TbMode != 0)
            {
                bool merging = A.MergeT > 0, dashing = A.Evil && A.BloodDashT > 0;
                var t = ai.TbTgt;
                if (!merging && !dashing) { ai.TbMode = 0; ai.TbTgt = null; }
                else if (ai.TbMode == 3) { ai.TbHold -= dt; if (ai.TbHold <= 0) { EndTb(A); ai.TbMode = 0; } }
                else if (t == null || t.Dead || t.Gone || t.Hid) { EndTb(A); ai.TbMode = 0; ai.TbTgt = null; }
                else
                {
                    Vec3 lp = t.Chest + t.Vel * (ai.TbMode == 1 ? TbLead * .5f : 0);
                    Vec3 d = lp - A.Chest; if (d.LengthSq > 1e-4f) d = d.Normalized();
                    if (merging) A.MergeDir = d; else { d.Y = 0; if (d.LengthSq > 1e-4f) A.BloodDashDir = d.Normalized(); }
                    if (A.Chest.DistanceSq(t.Chest) < 9f) { EndTb(A); ai.TbMode = 0; ai.TbTgt = null; }
                }
                return;
            }
            if (skip || !A.Loadout.Blink || A.IsPlayer || A.Phantom || ai.Flee || A.Dead || A.Stagger > 0) { ai.TbReact = -1; return; }
            if (ai.TacticT > 0 && (ai.Tactic == 2 || ai.Tactic == 3)) { ai.TbReact = -1; return; }
            float now = w.Time;
            if (now < ai.TbNext || A.MoveLockT > 0 || A.BlinkCd > 0 || A.MergeT > 0 || A.BloodDashT > 0) return;
            if (A.Evil ? A.Hp <= A.MaxHp * .35f : A.Ling <= Sim.MergeCost + A.MaxLing * .15f) { ai.TbReact = -1; return; }

            // —— 选用途: 闪避优先(保命), 其次截击, 再次欺身 ——
            int mode = 0; Vec3 dir = Vec3.Zero; Actor tgt = null;
            var list = w.Actors;
            for (int i = 0; i < list.Count; i++)
            {
                var B = list[i]; if (B.Team == A.Team || B.Dead || B.Gone || B.Phantom) continue;
                Vec3 ba = A.Chest - B.Chest; float d2 = ba.LengthSq; if (d2 > TbDodgeR * TbDodgeR || d2 < 1f) continue;
                if (!ChargingAt(B, A, ba, d2)) continue;
                if (d2 > 25f * 25f && !w.CanSee(A, B)) continue;
                float side = ai.Strafe != 0 ? ai.Strafe : 1;
                dir = new Vec3(-ba.Z * side, 0, ba.X * side); mode = 3; break;
            }
            if (mode == 0 && T2 != null && !T2.Dead && !T2.Gone && !T2.Hid && !(A.Evil && A.InMist != null && A.InMist.Team == A.Team))
            {
                Vec3 at = new Vec3(T2.Pos.X - A.Pos.X, 0, T2.Pos.Z - A.Pos.Z); float dist = at.Length;
                if (dist > 1e-3f)
                {
                    Vec3 ad = at / dist; Vec3 tv = new Vec3(T2.Vel.X, 0, T2.Vel.Z); float sp = tv.Length;
                    bool away = sp > TbFastSpd && tv.Dot(ad) > sp * .5f;
                    bool fleeing = (T2.Ai != null && T2.Ai.Flee) || T2.BloodDashT > 0 || (T2.IsPlayer && w is Sim s && s.PalaceSeized);
                    if ((away || fleeing) && dist >= TbNear && dist <= TbFar && ai.Sty != StyWudu) { mode = 1; tgt = T2; }      // 雾都(阵地战风格, AiBrain.Style.cs)不遁出去截击
                    else if (brawl && dist > TbDryDist && (T2.Dry || T2.Ling < T2.MaxLing * .08f) && A.Hp > A.MaxHp * .2f) { mode = 2; tgt = T2; }
                    if (mode != 0)
                    {
                        Vec3 lp = T2.Chest + (mode == 1 ? T2.Vel * TbLead : Vec3.Zero);
                        dir = lp - A.Chest; if (A.Evil) dir.Y = 0;
                    }
                }
            }
            if (mode == 0 || dir.LengthSq < 1e-4f) { ai.TbReact = -1; return; }
            // —— 反应延迟: 条件持续成立满 TbReact 秒才动 ——
            if (ai.TbReact < 0) { ai.TbReact = .12f + (1 - ai.Skill) * .55f + w.Rng.Range(0, .15f); return; }
            ai.TbReact -= dt; if (ai.TbReact > 0) return;
            ai.TbReact = -1;
            if (A.Fly && mode == 3) dir.Y = 0;
            if (mode == 3) dir = SafeDodgeDir(A, dir.Normalized(), w);      // 闪避: 不往墙/建筑/断崖里遁(AiBrain.Avoid.cs)
            if (!act.Blink(A, dir.Normalized())) return;
            fr.Blink = true; ai.TbMode = mode; ai.TbTgt = tgt; ai.TbHold = TbDodgeHold; ai.TbNext = now + TbGap + w.Rng.Range(0, 1.5f);
        }

        /// <summary>B 是否正对着 A 蓄重招: 剑气/破雾掌蓄力已成(瞄准 A 附近或锁定 A), 或对 A 结镇心印。</summary>
        static bool ChargingAt(Actor B, Actor A, Vec3 ba, float d2)
        {
            if (B.SealCastT > 0 && B.SealTarget == A) return true;
            if (!(B.SkillChargeHeld && B.SkillChargePaid && B.SkillChargeT >= Sim.ChargeHold)) return false;
            if (B.Lock == A) return true;
            float dot = B.AimDir.Dot(ba);
            return dot > 0 && dot * dot > d2 * .85f * B.AimDir.LengthSq;      // 夹角 < ~23°
        }

        static void EndTb(Actor A)
        {
            if (A.MergeT > 0) { A.MergeT = 0; A.BlinkCd = MathF.Max(A.BlinkCd, Sim.MergeCd); }
            if (A.Evil && A.BloodDashT > 0) A.BloodDashT = 0;
        }
    }
}
