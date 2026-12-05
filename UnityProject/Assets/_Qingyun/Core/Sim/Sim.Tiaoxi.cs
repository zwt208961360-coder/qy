using System;

namespace Qingyun.Core
{
    public partial class Actor
    {
        /// <summary>青云 · 调息剩余秒数(>0 = 原地调息: 走不动, 法力/真气回复加快, 缓慢回血)。</summary>
        public float TiaoxiT;
    }

    /// <summary>
    /// 青云 · 调息(X, 取代青云弟子的聚云): 原地站定 TiaoxiDur 秒, 期间不能移动;
    /// 法力回复 ×TiaoxiLingK、真气回复 ×TiaoxiQiK(且不受挨打后的回复延迟)、每秒回 TiaoxiHp 气血。冷却沿用聚云冷却槽。
    /// 再按 X 可提前收功。
    /// </summary>
    public partial class Sim
    {
        public const float TiaoxiDur = 5f, TiaoxiCd = 12f, TiaoxiLingK = 3f, TiaoxiQiK = 3f, TiaoxiHp = .02f;

        /// <summary>青云弟子(含未设门派的正道)的 X 是调息, 其余门派仍是聚云。</summary>
        public bool UsesTiaoxi(Actor A) => A != null && (A.Sect == "qingyun" || (string.IsNullOrEmpty(A.Sect) && !A.Evil && A.Team == Team.Player));      // 未设门派的通用敌人仍是聚云

        public bool CastTiaoxi(Actor A)
        {
            if (!A.Loadout.Mist || A.Dead || A.MistCd > 0 || A.TiaoxiT > 0 || A.Stagger > 0) return false;
            A.TiaoxiT = TiaoxiDur; A.MistCd = TiaoxiCd; A.CastT = .5f;
            A.WantDash = false; A.Dashing = false;
            if (A.IsPlayer) Events.Banner("调息", 1);
            Sfx("blink"); Text(A.Chest, "调息", "stun"); Burst(A.Chest, 0x9fe8ff, 14, 3, .6f, 1f);
            return true;
        }

        public void EndTiaoxi(Actor A) { if (A.TiaoxiT > 0) A.TiaoxiT = 0; }

        /// <summary>每帧(UpdateDefense 末尾): 计时、额外真气、回血。法力倍率在主回蓝式里乘。</summary>
        void TickTiaoxi(Actor A, float dt)
        {
            if (A.TiaoxiT <= 0) return;
            if (A.Dead || Mode != GameMode.Fight) { A.TiaoxiT = 0; return; }
            A.TiaoxiT = MathF.Max(0, A.TiaoxiT - dt);
            A.WantDash = false;
            if (A.Hp < A.MaxHp) A.Hp = MathF.Min(A.MaxHp, A.Hp + A.MaxHp * TiaoxiHp * OtherHealK(A) * dt);
            // 普通真气回复要挨打后静候 QI_DELAY 才开始; 调息时不等, 并额外补上 (K-1) 倍
            if (A.Qi < A.MaxQi)
            {
                float k = Time - A.QiHitT > T.MISC.QI_DELAY ? TiaoxiQiK - 1 : TiaoxiQiK;
                A.Qi = MathF.Min(A.MaxQi, A.Qi + A.MaxQi * T.MISC.QI_REGEN * k * dt);
            }
        }
    }
}
