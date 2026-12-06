using System;

namespace Qingyun.Core
{
    public static partial class AiBrain
    {
        /// <summary>武者想保持的距离: 修罗场贴身打, 玄岳略留半步(后发制人)。</summary>
        public const float WdWantXiuluo = 3.5f, WdWantXuanyue = 5f;

        /// <summary>
        /// 武道 AI(带武道件的人; 永远返回 false, 走位 / 拳 / 拳罡 / 拳架格挡交回通用 AI —— 拳罡走 FireSword, 通用出手就会打)。
        /// 罡气: 有来招或 30 米内有敌就开(真气 &gt;35%), 真气 &lt;12% 或安全 3 秒就关;
        /// 点穴: 贴身且对方没正面举着防御、没被封着(对方手上有攻击法宝/神通可封时更想点);
        /// 传功: 5 米内有队友气血 &lt;45% 且自己真气够(用完还剩一成);
        /// 燃血: 真气 &lt;30%、气血 &gt;50%、30 米内有敌;
        /// 催功: 目标 7 米内、真气 &gt;40%、气血 &gt;30%(走火时不会再催)。
        /// </summary>
        static bool AiWudao(Actor A, float dt, IWorldView w, IActorActions act, ref InputFrame fr)
        {
            var ai = A.Ai; if (ai == null || A.Dead || A.Gone || w.Mode != GameMode.Fight) return false;
            var L = A.Loadout; if (!(L.Quan || L.Gang || L.Dianxue || L.Chuangong || L.Ranxue || L.Cuigong)) return false;
            var S = w as Sim; if (S == null || S.Ready > 0) return false;
            if (!ai.WdInit) { ai.WdInit = true; if (Sects.IsWudao(A.Sect)) ai.Want = MathF.Min(ai.Want, A.Sect == "xiuluo" ? WdWantXiuluo : WdWantXuanyue); }
            var T2 = A.Target; float dT = T2 != null && !T2.Dead ? T2.Chest.DistanceTo(A.Chest) : 1e9f;
            // 罡气(每帧看: 来招要及时开)
            if (L.Gang)
            {
                bool danger = A.NThr > 0 || dT < 30;
                ai.WdCalmT = danger ? 0 : ai.WdCalmT + dt;
                if (A.GangOn && (A.Ling < A.MaxLing * .12f || ai.WdCalmT > 3)) S.SetGang(A, false);
                else if (!A.GangOn && danger && A.GangCd <= 0 && A.Ling > A.MaxLing * .35f) S.SetGang(A, true);
            }
            ai.WdChk -= dt; if (ai.WdChk > 0) return false;
            var rng = w.Rng; float sk = ai.Skill; ai.WdChk = .2f + (1 - sk) * .3f;
            // 传功: 救队友
            if (L.Chuangong && A.CgCd <= 0 && A.Stagger <= 0 && A.Ling >= A.MaxLing * (WudaoTune.CgCost + .1f))
            {
                var B = S.ChuangongPick(A);
                if (B != null && B.Hp < B.MaxHp * .45f && rng.Next() < .5f + .4f * sk && S.KeyChuangong(A)) return false;
            }
            // 燃血: 真气见底、血还厚
            if (L.Ranxue && A.RxCd <= 0 && A.ZouhuoT <= 0 && A.Ling < A.MaxLing * .3f && A.Hp > A.MaxHp * .5f && dT < 30 && S.KeyRanxue(A)) return false;
            if (T2 == null || T2.Dead || T2.Phantom) return false;
            // 催功: 贴上去了再催
            if (L.Cuigong && A.CuiCd <= 0 && A.CuiT <= 0 && A.ZouhuoT <= 0 && dT < 7 && A.Ling > A.MaxLing * .4f && A.Hp > A.MaxHp * .3f && rng.Next() < .45f + .4f * sk && S.KeyCuigong(A)) return false;
            // 点穴: 贴身、对方没正面挡着、没被封着
            if (L.Dianxue && A.DxCd <= 0 && A.Stagger <= 0 && T2.VeinT <= 0 && A.Ling >= w.T.FABAO["dianxue"].Cost + 4 && S.HbDist(A, T2) <= WudaoTune.DxReach && !(T2.ShieldUp && S.GuardCovers(T2, A)))
            {
                bool worth = T2.Loadout.Swords > 0 || T2.Loadout.Orb > 0 || T2.Loadout.Pofog > 0 || T2.Loadout.Palm || T2.Loadout.Wave || T2.Loadout.Quan || T2.Loadout.Nianhua;
                if (worth && rng.Next() < .5f + .4f * sk) S.KeyDianxue(A);
            }
            return false;
        }
    }
}
