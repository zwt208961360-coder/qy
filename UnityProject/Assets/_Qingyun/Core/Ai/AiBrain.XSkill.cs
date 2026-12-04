using System;

namespace Qingyun.Core
{
    public static partial class AiBrain
    {
        /// <summary>
        /// 禅定 / 蛰伏(Sim.XSkill.cs)的 AI。在 HookThink 之前调用(心灯庙/风雨楼 AI 会在 HookThink 里提前返回)。
        /// 禅定: 自己或 ChandingR 内友军有来招将至(Eta &lt; 1.2), 或气血 &lt;60% 且附近有敌 → 撑罩。
        /// 蛰伏: 被敌人锁定 / 与目标相距 20–60 米准备逼近 / 低血(或逃跑战术)脱身时 → 蛰伏。
        /// </summary>
        static void AiXSkill(Actor A, AiState ai, Actor T2, IWorldView w, IActorActions act, ref InputFrame fr)
        {
            if (A.IsPlayer || A.Dead || !A.Loadout.Mist || A.MistCd > 0 || A.Stagger > 0 || A.Phantom || A.Kind == "puppet" || A.Kind.EndsWith("_bird") || w.Mode != GameMode.Fight) return;
            int k = w.XSkill(A);
            if (k == 2)
            {
                bool go = false; float r2 = Sim.ChandingR * Sim.ChandingR;
                for (int i = 0; i < w.Actors.Count && !go; i++)
                {
                    var B = w.Actors[i]; if (B.Dead || B.Gone || B.Team != A.Team || B.Phantom) continue;
                    if (B != A && B.Chest.DistanceSq(A.Chest) > r2 * .8f) continue;      // 罩子跟着我走: 友军要贴得够近才护得住
                    for (int j = 0; j < B.NThr; j++) if (B.Threats[j].Eta < 1.2f && !B.Threats[j].Blind) { go = true; break; }
                }
                if (!go && ai.Sty == StyXindeng)      // 门派风格(佛门辅助): 罩子范围内的队友残血(<50%)且有敌人逼近 → 也撑罩
                    for (int i = 0; i < w.Actors.Count && !go; i++)
                    {
                        var B = w.Actors[i]; if (B == A || B.Dead || B.Gone || B.Team != A.Team || B.Phantom || B.Hp >= B.MaxHp * .5f || B.Chest.DistanceSq(A.Chest) > r2 * .8f) continue;
                        for (int j = 0; j < w.Actors.Count; j++) { var E = w.Actors[j]; if (!E.Dead && !E.Gone && E.Team != A.Team && !E.Phantom && E.Chest.DistanceSq(B.Chest) < 18f * 18f) { go = true; break; } }
                    }
                if (!go && A.Hp < A.MaxHp * .6f)
                    for (int i = 0; i < w.Actors.Count; i++) { var B = w.Actors[i]; if (!B.Dead && !B.Gone && B.Team != A.Team && !B.Phantom && B.Chest.DistanceSq(A.Chest) < 18f * 18f) { go = true; break; } }
                if (go && act.CastMist(A, null)) fr.Mist = true;
            }
            else if (k == 3)
            {
                if (A.ZhefuT > 0) return;
                bool locked = false;
                for (int i = 0; i < w.Actors.Count; i++) { var B = w.Actors[i]; if (B.Lock == A && !B.Dead && B.Team != A.Team && B.Realm <= A.Realm + 1) { locked = true; break; } }      // 只有甩得掉的锁定才值得蛰伏
                float d = T2 != null && !T2.Dead ? A.Chest.DistanceTo(T2.Chest) : 999;
                bool approach = d >= 20 && d <= 60 && ai.Tactic != 2 && ai.Tactic != 3;
                bool flee = (ai.Flee || ai.Tactic == 2 || ai.Tactic == 3 || A.Hp < A.MaxHp * .3f || ai.StyRunT > 0) && d < 40;      // StyRunT: 门派风格, 幽冥刺出手后脱身(AiBrain.Style.cs)
                if ((locked || approach || flee) && act.CastMist(A, null)) fr.Mist = true;
            }
        }
    }
}
