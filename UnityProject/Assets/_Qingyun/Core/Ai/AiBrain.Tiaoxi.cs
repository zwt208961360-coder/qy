using System;

namespace Qingyun.Core
{
    public static partial class AiBrain
    {
        /// <summary>调息: 最近敌人须在此距离外才开始; 调息中敌人逼近到 TiaoxiBreakR 内或有来招即收功。</summary>
        public const float TiaoxiSafeR = 24f, TiaoxiBreakR = 11f;

        /// <summary>
        /// 青云 AI 调息(Sim.Tiaoxi.cs): 法力 &lt;50% / 气血 &lt;60% / 真气 &lt;40%, 附近无敌、无来招、没在执行命令/缠斗 → 原地调息;
        /// 调息中站定不动, 敌人贴近或来剑将至则提前收功。
        /// </summary>
        static void AiTiaoxi(Actor A, AiState ai, IWorldView w, IActorActions act, bool busy, ref Vec3 mv, ref InputFrame fr)
        {
            if (!w.UsesTiaoxi(A) || !A.Loadout.Mist || A.Phantom || A.Kind == "puppet" || A.Kind.EndsWith("_bird")) return;
            bool threat = false; for (int i = 0; i < A.NThr; i++) if (A.Threats[i].Eta < 1.5f && !A.Threats[i].Blind) { threat = true; break; }
            if (A.TiaoxiT > 0)
            {
                if ((threat || busy || FoeWithin(A, w, TiaoxiBreakR * TiaoxiBreakR, false)) && w is Sim sim) { sim.EndTiaoxi(A); return; }
                mv = Vec3.Zero; A.WantDash = false;
                return;
            }
            if (busy || threat || A.MistCd > 0 || FoeWithin(A, w, TiaoxiSafeR * TiaoxiSafeR, false)) return;      // 最近敌人的距离只跟半径比: 放到最后、找到一个就停(AiBrain.Rest.cs FoeWithin)
            bool need = A.Ling < A.MaxLing * .5f || A.Hp < A.MaxHp * .6f || (A.MaxQi > 0 && A.Qi < A.MaxQi * .4f);
            if (need && act.CastMist(A, null)) { fr.Mist = true; mv = Vec3.Zero; }
        }
    }
}
