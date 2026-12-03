using System;

namespace Qingyun.Core
{
    public partial class Actor
    {
        /// <summary>风雨楼 · 蛰伏剩余秒数(>0 = 隐匿气机: 不可被高一阶及以下的神识锁定, 移动加快)。</summary>
        public float ZhefuT;
    }

    /// <summary>佛门 · 禅定罩: 跟随施法者的小型金色护罩, 罩内本方(含施法者)受到的伤害先由护罩吸收。</summary>
    public class ChandingBubble
    {
        public bool On; public Actor Owner; public Team Team;
        public Vec3 C; public float R = 1, Hp, MaxHp = 1, Life, Max = 1;
        /// <summary>最近一次吸收伤害的时间(Sim.Time), 视图做受击闪光用</summary>
        public float HitT = -99;
        public float TextT = -99;
    }

    /// <summary>
    /// X 键按门派分流(取代聚云): 0 聚云(雾都等) / 1 调息(青云, Sim.Tiaoxi.cs) / 2 禅定(心灯庙) / 3 蛰伏(风雨楼)。
    /// 禅定: 不耗法力, 冷却 ChandingCd; 以自身为心撑起半径 ChandingR 的护罩, 跟随施法者 ChandingDur 秒,
    ///       护罩耐久 = 施法者气血上限 × ChandingHpK, 罩内友军(含自己)受到的伤害先扣护罩, 打穿后余伤照常结算。
    /// 蛰伏: 不耗法力, 冷却 ZhefuCd; ZhefuDur 秒内移速 ×ZhefuSpd, 且境界 ≤ 自身+1 的神识无法锁定(已有的锁定立即脱落、追踪中的飞剑失去锁定追踪)。
    /// </summary>
    public partial class Sim
    {
        public const float ChandingCd = 10f, ChandingDur = 6f, ChandingR = 6f, ChandingHpK = .3f;      // 平衡测试: .6 时心灯 3v3 对青云胜率 80%+, 降为小型护罩
        public const float ZhefuCd = 12f, ZhefuDur = 5f, ZhefuSpd = 1.4f;

        public readonly ChandingBubble[] Bubbles = NewBubbles();
        static ChandingBubble[] NewBubbles() { var b = new ChandingBubble[8]; for (int i = 0; i < b.Length; i++) b[i] = new ChandingBubble(); return b; }

        /// <summary>X 键是什么: 0 聚云 / 1 调息 / 2 禅定 / 3 蛰伏。</summary>
        public int XSkill(Actor A)
        {
            if (A == null) return 0;
            if (UsesTiaoxi(A)) return 1;
            if (A.Sect == "xindeng") return 2;
            if (A.Sect == "fengyu") return 3;
            return 0;
        }
        public static string XSkillName(int k) => k == 1 ? "调息" : k == 2 ? "禅定" : k == 3 ? "蛰伏" : "聚云";

        /// <summary>蛰伏中的 tgt 能否躲过 obs 的神识锁定: 观察者境界不超过 tgt 高一阶。</summary>
        public static bool ZhefuHides(Actor obs, Actor tgt) => tgt != null && obs != null && tgt.ZhefuT > 0 && !tgt.Dead && obs.Realm <= tgt.Realm + 1;

        // ================= 禅定 =================
        public bool CastChanding(Actor A)
        {
            if (!A.Loadout.Mist || A.Dead || A.MistCd > 0 || A.Stagger > 0) return false;
            ChandingBubble b = null;
            foreach (var x in Bubbles) if (x.On && x.Owner == A) { b = x; break; }
            if (b == null) foreach (var x in Bubbles) if (!x.On) { b = x; break; }
            if (b == null) { b = Bubbles[0]; for (int i = 1; i < Bubbles.Length; i++) if (Bubbles[i].Life < b.Life) b = Bubbles[i]; }
            b.On = true; b.Owner = A; b.Team = A.Team; b.C = A.Chest; b.R = ChandingR; b.MaxHp = b.Hp = MathF.Max(1, A.MaxHp * ChandingHpK);
            b.Life = b.Max = ChandingDur; b.HitT = -99; b.TextT = -99;
            A.MistCd = ChandingCd; A.CastT = .4f;
            if (A.IsPlayer) Events.Banner("禅定", 1);
            Sfx("blink"); Text(A.Chest, "禅定", "stun"); Burst(A.Chest, 0xffd070, 20, 4, .8f, 1.2f);
            return true;
        }

        public void ClearBubbles() { foreach (var b in Bubbles) { b.On = false; b.Owner = null; } }

        /// <summary>HurtActor 开头(经 HookIncomingDamage): 罩内本方先由禅定罩吸收。</summary>
        float ChandingAbsorb(Actor B, float dmg, Vec3 from)
        {
            if (dmg <= 0) return dmg;
            for (int i = 0; i < Bubbles.Length && dmg > 0; i++)
            {
                var b = Bubbles[i]; if (!b.On) continue;
                if (b.Owner == null || b.Owner.Dead || b.Owner.Gone) { b.On = false; continue; }
                if (b.Team != B.Team || B.Chest.DistanceSq(b.C) > b.R * b.R) continue;
                float ab = MathF.Min(b.Hp, dmg); b.Hp -= ab; dmg -= ab; b.HitT = Time;
                if (b.Hp <= .001f)
                {
                    b.On = false; b.Hp = 0;
                    Text(b.C, "禅定破", "stun"); Sfx("shatter"); Burst(b.C, 0xffd070, 26, 9, .6f, 1f);
                }
                else if (Time - b.TextT > .5f)
                {
                    b.TextT = Time; Sfx("ting");
                    Text(B.Chest, ab >= 1 ? "禅定 " + ((int)MathUtil.JsRound(ab)) : "禅定", "qi"); Burst(B.Chest, 0xffe090, 8, 3, .35f, .5f);
                }
                break;      // 护罩不叠加: 一次伤害只由一个罩子承受, 打穿后余伤直接落到人身上
            }
            return dmg;
        }

        // ================= 蛰伏 =================
        public bool CastZhefu(Actor A)
        {
            if (!A.Loadout.Mist || A.Dead || A.MistCd > 0 || A.ZhefuT > 0 || A.Stagger > 0) return false;
            A.ZhefuT = ZhefuDur; A.MistCd = ZhefuCd; A.CastT = .2f;
            if (A.IsPlayer) Events.Banner("蛰伏", 1);
            Sfx("blink"); Text(A.Chest, "蛰伏", "stun"); Burst(A.Chest, 0x301820, 18, 4, .7f, 1.1f);
            ZhefuShake(A);
            return true;
        }

        /// <summary>甩脱锁定: 符合条件的观察者丢失锁定, 他们追着我飞的智能追踪法宝失去锁定追踪。</summary>
        void ZhefuShake(Actor A)
        {
            for (int i = 0; i < Actors.Count; i++)
            {
                var X = Actors[i]; if (X.Lock != A || !ZhefuHides(X, A)) continue;
                if (X.IsPlayer) LockDrop(X, true); else X.Lock = null;
            }
            foreach (var w in Weapons)
                if (w.TgtAct == A && w.Smart && w.Owner != null && ZhefuHides(w.Owner, A)) { w.Smart = false; w.HomeT = 0; }
        }

        /// <summary>每帧(UpdateActorCommon 末尾): 蛰伏计时、禅定罩跟随与计时。</summary>
        void TickXSkill(Actor A, float dt)
        {
            if (A.ZhefuT > 0)
            {
                if (A.Dead || Mode != GameMode.Fight) A.ZhefuT = 0;
                else
                {
                    float t0 = A.ZhefuT; A.ZhefuT = MathF.Max(0, A.ZhefuT - dt); ZhefuShake(A);
                    if ((int)(t0 / .3f) != (int)(A.ZhefuT / .3f)) Burst(A.Chest, 0x2a1020, 4, 1.2f, .6f, .9f);      // 身周黑烟(视图不改模型)
                    if (A.ZhefuT <= 0) Text(A.Chest, "气机复现", "hurt");
                }
            }
            for (int i = 0; i < Bubbles.Length; i++)
            {
                var b = Bubbles[i]; if (!b.On || b.Owner != A) continue;
                b.Life -= dt; b.C = A.Chest;
                if (b.Life <= 0 || A.Dead || A.Gone || Mode != GameMode.Fight) b.On = false;
            }
        }

        void ResetXSkill(Actor A)
        {
            A.ZhefuT = 0;
            foreach (var b in Bubbles) if (b.Owner == A) { b.On = false; b.Owner = null; }
        }
    }
}
