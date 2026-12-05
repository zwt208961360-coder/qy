using System;

namespace Qingyun.Core
{
    /// <summary>
    /// 汲血(邪修专属神通, 雾都成名绝技): 耗法力远程锁定敌人, 持续吸取其血液——敌人身上爆出血雾, 施术者按比例回血。
    /// 施术中法力持续消耗; 目标跑出射程、施术者硬直/法力枯竭/死亡、目标死亡则中断。不被护体真气/防御法宝格挡。
    /// </summary>
    public partial class Sim
    {
        public const float BloodCost = 26f, BloodUpkeep = 3f, BloodCooldown = 10f, BloodRange = 32f, BloodDuration = 3.4f, BloodRate = .05f, BloodHeal = .6f;

        public bool CanBlood(Actor A) => A.Evil && A.Loadout.Blood;

        /// <summary>汲血吸到的气血有多少回到施术者身上: 带血蝠契时 FABAO["xuefu"].Heal(蝙蝠替你把血带回来), 否则 BloodHeal。只改回血, 不改对目标的伤害。</summary>
        public float BloodHealOf(Actor A) => A.Loadout != null && A.Loadout.Xuefu ? T.FABAO["xuefu"].Heal : BloodHeal;

        /// <summary>血蝠契献祭后 Lock 秒内, 汲血以外的回血(调息/化雾/心灯灵光)乘 Cut: 献出去的血要靠汲血吸回来。</summary>
        public float OtherHealK(Actor A) => A.XuefuNoHealT > 0 ? T.FABAO["xuefu"].Cut : 1f;

        /// <summary>开始汲血。tgt=锁定的敌人(远程, 射程 BloodRange); 成功返回 true。</summary>
        public bool StartBlood(Actor A, Actor tgt)
        {
            if (A.Dead || A.Stagger > 0 || A.CtlW != null || A.BloodT > 0) return false;
            if (!A.Evil) { if (A.IsPlayer) Events.Hint("汲血是邪修专属神通", 2f); return false; }
            if (!A.Loadout.Blood) { if (A.IsPlayer) Events.Hint("未装备汲血", 2f); return false; }
            if (A.BloodCd > 0) return false;
            if (tgt == null || tgt.Dead || tgt.Gone || tgt.Team == A.Team) { if (A.IsPlayer) Events.Hint("汲血需先锁定敌人(中键锁定, 或准星对准)", 2.5f); return false; }
            if (tgt.Phantom) { if (A.IsPlayer) Events.Hint("幻影无血可汲", 1.5f); return false; }      // 羽灯鸟妖不能被汲血
            if (tgt.DecoyOf != null) { DispelDecoy(tgt, true); A.BloodCd = MathF.Max(A.BloodCd, .5f); return false; }      // 匿众纱影子: 血线一碰就散
            if (A.Chest.DistanceTo(tgt.Chest) > BloodRange) { if (A.IsPlayer) Events.Hint("目标太远", 1.5f); return false; }
            if (A.Ling < BloodCost) { NoMana(A); return false; }
            A.Ling -= BloodCost; A.BloodT = BloodDuration; A.BloodTgt = tgt; A.BloodCd = BloodCooldown; A.CastT = .5f; A.BloodFxT = 0;
            if (A.IsPlayer) { Events.Banner("汲血", 1); DoShake(.2f); }
            Text(A.Chest, "汲血", "stun"); Sfx("blink");
            Burst(A.Chest, 0xa90824, 16, 5, .6f, .9f);
            return true;
        }

        /// <summary>玩家按 4: 汲血锁定的敌人; 未锁定则取准星对准的敌人。</summary>
        public void KeyBlood(Actor P)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P.Dead) return;
            Actor t = P.Lock != null && !P.Lock.Dead ? P.Lock : AimPoint(P).Act;
            StartBlood(P, t);
        }

        void EndBlood(Actor A) { A.BloodT = 0; A.BloodTgt = null; }

        void BloodHit(Actor B, float amt)
        {
            if (B.Dead || amt <= 0) return;
            B.Hp -= amt;
            if (B.Hp <= 0)
            {
                if (B.IsPlayer) { B.Hp = 0; B.Dead = true; Mode = GameMode.Dead; Events.PlayerDefeated(); }
                else KillActor(B);
            }
        }

        /// <summary>每帧(UpdateActorCommon 内): 汲血推进 + 冷却 + 特效。</summary>
        void TickBlood(Actor A, float dt)
        {
            A.BloodCd = MathF.Max(0, A.BloodCd - dt); A.BloodVictimT = MathF.Max(0, A.BloodVictimT - dt);
            if (A.BloodT <= 0) return;
            var B = A.BloodTgt;
            if (A.Dead || A.Stagger > 0 || A.Ling <= 0 || B == null || B.Dead || B.Gone || A.Chest.DistanceTo(B.Chest) > BloodRange * 1.25f) { EndBlood(A); return; }
            A.BloodT -= dt; A.Ling -= BloodUpkeep * dt;
            float amt = B.MaxHp * BloodRate * A.St.Pow * dt * (B.MFog ? .65f : 1f);
            float before = B.Hp; BloodHit(B, amt); float got = MathF.Max(0, before - MathF.Max(B.Hp, 0));
            A.Hp = MathF.Min(A.MaxHp, A.Hp + got * BloodHealOf(A));      // 带血蝠契: 回的比吸的还多(伤害不变)
            B.BloodVictimT = .35f;
            // 特效: 受害者身上持续爆血雾 + 一条血线流向施术者
            A.BloodFxT -= dt;
            if (A.BloodFxT <= 0)
            {
                A.BloodFxT = .12f;
                Burst(B.Chest, 0x7a0010, 7, 3.2f, 1.1f, 1.7f);       // 血雾
                Burst(B.Chest, 0xe63243, 4, 6f, .5f, .8f);
                float f = (Time * 2.3f) % 1f; Vec3 p = B.Chest + (A.Chest - B.Chest) * f;
                Burst(p, 0xc4122a, 3, 1.5f, .45f, .7f);
                if (B.IsPlayer || B.Team == Team.Enemy) Text(B.Chest, "-" + ((int)MathF.Max(1, MathF.Round(got / MathF.Max(dt, .001f) * .12f))).ToString(), "hurt");
            }
            if (B.Dead) EndBlood(A);
            if (A.BloodT <= 0) EndBlood(A);
        }
    }
}
