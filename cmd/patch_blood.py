import io
A = 'C:/QingyunUnity/UnityProject/Assets/_Qingyun/'
def rd(p): return io.open(A + p, encoding='utf8').read()
def wr(p, s): io.open(A + p, 'w', encoding='utf8', newline='').write(s)
def rep(s, old, new, cnt=1):
    assert old in s, old[:80]
    return s.replace(old, new, cnt)

# ---------------- Core model
s = rd('Core/Sim/Model.cs')
s = rep(s, 'public bool Guard = true, Jade = true, Blink = true, Wave = true, Mist, Qi, Palm;', 'public bool Guard = true, Jade = true, Blink = true, Wave = true, Mist, Qi, Palm, Blood;      // Blood: 汲血(邪修专属神通)')
s = rep(s, 'public float MergeT, MergeMax, MergeK = 1f;', 'public float BloodT, BloodCd, BloodVictimT, BloodFxT; public Actor BloodTgt;      // 汲血: 施术剩余/冷却/被汲血剩余/特效计时/目标\n        public float MergeT, MergeMax, MergeK = 1f;')
wr('Core/Sim/Model.cs', s)

# ---------------- Sim.Blood.cs
wr('Core/Sim/Sim.Blood.cs', '''using System;

namespace Qingyun.Core
{
    /// <summary>
    /// 汲血(邪修专属神通, 雾都成名绝技): 耗法力远程锁定敌人, 持续吸取其血液——敌人身上爆出血雾, 施术者按比例回血。
    /// 施术中法力持续消耗; 目标跑出射程、施术者硬直/法力枯竭/死亡、目标死亡则中断。不被护体真气/防御法宝格挡。
    /// </summary>
    public partial class Sim
    {
        public const float BloodCost = 26f, BloodUpkeep = 3f, BloodCooldown = 8f, BloodRange = 32f, BloodDuration = 3.4f, BloodRate = .05f, BloodHeal = .6f;

        public bool CanBlood(Actor A) => A.Evil && A.Loadout.Blood;

        /// <summary>开始汲血。tgt=锁定的敌人(远程, 射程 BloodRange); 成功返回 true。</summary>
        public bool StartBlood(Actor A, Actor tgt)
        {
            if (A.Dead || A.Stagger > 0 || A.CtlW != null || A.BloodT > 0) return false;
            if (!A.Evil) { if (A.IsPlayer) Events.Hint("汲血是邪修专属神通", 2f); return false; }
            if (!A.Loadout.Blood) { if (A.IsPlayer) Events.Hint("未装备汲血", 2f); return false; }
            if (A.BloodCd > 0) return false;
            if (tgt == null || tgt.Dead || tgt.Gone || tgt.Team == A.Team) { if (A.IsPlayer) Events.Hint("汲血需先锁定敌人(中键锁定, 或准星对准)", 2.5f); return false; }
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
            float amt = B.MaxHp * BloodRate * A.St.Pow * dt;
            float before = B.Hp; BloodHit(B, amt); float got = MathF.Max(0, before - MathF.Max(B.Hp, 0));
            A.Hp = MathF.Min(A.MaxHp, A.Hp + got * BloodHeal);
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
''')

# tick hook
s = rd('Core/Sim/Sim.Movement.cs')
s = rep(s, '            if (A.Bind > 0) A.Bind -= dt;', '            TickBlood(A, dt);\n            if (A.Bind > 0) A.Bind -= dt;')
wr('Core/Sim/Sim.Movement.cs', s)

# interface
s = rd('Core/Sim/Interfaces.cs')
s = rep(s, '        bool CastMist(Actor a, Vec3? at);', '        bool CastMist(Actor a, Vec3? at);\n        /// <summary>汲血(邪修专属): 远程锁定 tgt 吸取其血液</summary>\n        bool StartBlood(Actor a, Actor tgt);')
wr('Core/Sim/Interfaces.cs', s)

# ---------------- AI: 汲血常用 + 缠斗
s = rd('Core/Ai/AiBrain.cs')
s = rep(s, '            var T2 = PickTarget(A, w); A.Target = T2;\n', '''            var T2 = PickTarget(A, w); A.Target = T2;
            // —— 缠斗: 看见有人法力被打空(枯竭/近乎空), 提着随身剑欺身近战 ——
            bool brawl = T2 != null && A.Loadout.Guard && !T2.Dead && !T2.Hid && (T2.Dry || T2.Ling <= T2.MaxLing * .04f) && A.Hp > A.MaxHp * .25f && ai.Tactic != 2 && ai.Tactic != 3;
            if (brawl) { want = 2.8f; aggression *= 1.5f; }
''')
s = rep(s, '            if (T2 == null) return fr;\n            // —— 近身斩', '''            if (T2 == null) return fr;
            // —— 汲血(雾都成名绝技, 邪修专属): 冷却一好就用, 射程内、法力够即发 ——
            if (A.Evil && A.Loadout.Blood && A.BloodT <= 0 && A.BloodCd <= 0 && A.Stagger <= 0 && !T2.Hid && !T2.Dead && A.Ling > A.MaxLing * .2f)
            {
                ai.BloodChk -= dt;
                if (ai.BloodChk <= 0)
                {
                    ai.BloodChk = .35f;
                    float bd = A.Chest.DistanceTo(T2.Chest);
                    if (bd <= 30f && (A.Lock == T2 || !ai.Sense || bd <= 20f) && rng.Next() < .9f) { if (act.StartBlood(A, T2)) fr.Blood = true; }
                }
            }
            // —— 近身斩''')
s = rep(s, '''                    if (rng.Next() < T.MISC.MELEE_AI_P * (.3f + sk * .7f) && w.MeleeTarget(A, T.MISC.MELEE_RANGE) != null)''', '''                    float mp = T.MISC.MELEE_AI_P * (.3f + sk * .7f); if (brawl) { mp = MathF.Max(mp, .95f); ai.MeleeT = .1f; }
                    if (rng.Next() < mp && w.MeleeTarget(A, T.MISC.MELEE_RANGE) != null)''')
wr('Core/Ai/AiBrain.cs', s)
s = rd('Core/Sim/Model.cs')
s = rep(s, 'public float Skill = .7f; public bool Sense, CanFly;', 'public float BloodChk; public float Skill = .7f; public bool Sense, CanFly;')
wr('Core/Sim/Model.cs', s)
print('core ok')
