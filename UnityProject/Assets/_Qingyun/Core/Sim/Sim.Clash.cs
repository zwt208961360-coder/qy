using System;

namespace Qingyun.Core
{
    /// <summary>
    /// 飞行法宝相撞 = 按威力抵消(用户设定): 威力取本次飞行的伤害 Dmg。
    /// 两者威力相差 15% 以内 → 同时被击落/打散; 否则弱者被击落/打散, 强者扣掉弱者的威力继续飞。
    /// 剑气/破雾掌等掌风类(Wave)被抵消时直接散去; 飞剑/控水珠被击落(KnockDown)并掉耐久。
    /// </summary>
    public partial class Sim
    {
        public const float ClashTie = .15f;

        public static float ClashPower(Weapon w) => MathF.Max(0, w.Dmg);

        /// <summary>按威力结算两件相撞的飞行法宝。destroyWeak=true 时弱者直接损毁(幽冥刺用)。返回强者(平局返回 null)。</summary>
        public Weapon PowerClash(Weapon a, Weapon b, bool destroyWeak = false)
        {
            float pa = ClashPower(a), pb = ClashPower(b); Vec3 c = (a.Pos + b.Pos) * .5f;
            if (MathF.Abs(pa - pb) <= ClashTie * MathF.Max(pa, pb))
            {
                ClashDrop(a, b, c, destroyWeak); ClashDrop(b, a, c, destroyWeak);
                Text(c, "相抵", "clash"); Sfx("clash"); if ((a.Owner != null && a.Owner.IsPlayer) || (b.Owner != null && b.Owner.IsPlayer)) Hitstop(.03f);      // 只有玩家自己的法宝相撞才顿帧, 旁人对拼不卡
                return null;
            }
            var S = pa > pb ? a : b; var W = pa > pb ? b : a; float pw = MathF.Min(pa, pb);
            ClashDrop(W, S, c, destroyWeak);
            S.Dmg = MathF.Max(0, S.Dmg - pw);
            if (S.Kind == WeaponKind.Sword && !float.IsInfinity(S.MaxDur)) HitDur(S, T.MISC.DUR_CLASH_Y, W.AtkPow);
            Text(c, "抵消 -" + MathF.Round(pw), "clash"); Sfx("clash"); if ((a.Owner != null && a.Owner.IsPlayer) || (b.Owner != null && b.Owner.IsPlayer)) Hitstop(.03f);      // 只有玩家自己的法宝相撞才顿帧, 旁人对拼不卡
            return S;
        }

        void ClashDrop(Weapon w, Weapon by, Vec3 at, bool destroy)
        {
            if (w.Kind == WeaponKind.Wave) { Burst(at, 0xbff4ff, 10, 6, .3f, .4f); EndFly(w); return; }
            if (destroy && !float.IsInfinity(w.MaxDur)) { w.Dur = 0; w.HitT = Time; if (!w.Broken) { w.Broken = true; w.RepairT = T.MISC.REPAIR_T; } Text(at, w.Name + "被毁", "stun"); Sfx("shatter"); KnockDown(w, 9); return; }
            KnockDown(w); if (!float.IsInfinity(w.MaxDur)) HitDur(w, T.MISC.DUR_CLASH_KO, by.AtkPow);
        }
    }
}
