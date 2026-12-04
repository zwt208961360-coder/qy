using System;

namespace Qingyun.Core
{
    /// <summary>
    /// 古修洞府·太虚正殿禁制(邪道第三章 evil_palace): 罩住整座正殿的金色半椭球光罩(水平半轴 RX/RZ, 高 H)。
    /// 双向屏障: 敌我双方的人都进不去, 双方法宝撞上禁制 = 伤禁制并结束飞行。耐久归零 = 禁制破, 此后谁都能入殿夺宝。
    /// </summary>
    public class PalaceSeal
    {
        public bool On; public Vec3 C; public float RX, RZ, H, Hp, MaxHp, HitFlash;
        /// <summary>点是否在禁制罩内(pad: 各半轴向外扩)。</summary>
        public bool Inside(Vec3 p, float pad = 0)
        {
            float ex = (p.X - C.X) / (RX + pad), ey = MathF.Max(0, p.Y - C.Y) / (H + pad), ez = (p.Z - C.Z) / (RZ + pad);
            return ex * ex + ey * ey + ez * ez < 1;
        }
        /// <summary>点到罩面的近似距离(罩外为正)。</summary>
        public float SurfaceDist(Vec3 p)
        {
            float ex = (p.X - C.X) / RX, ey = MathF.Max(0, p.Y - C.Y) / H, ez = (p.Z - C.Z) / RZ, e = MathF.Sqrt(ex * ex + ey * ey + ez * ez);
            float d = MathF.Sqrt((p.X - C.X) * (p.X - C.X) + MathF.Max(0, p.Y - C.Y) * MathF.Max(0, p.Y - C.Y) + (p.Z - C.Z) * (p.Z - C.Z));
            return e > 1e-4f ? d * (1 - 1 / e) : -MathF.Min(RX, RZ);
        }
    }

    /// <summary>
    /// 正殿禁制: 挡人(PalaceSealPush, MoveActor 末尾) / 挡法宝掉耐久(PalaceSealWeaponHit, HitsCollider) / 破禁(BreakPalaceSeal)。
    /// 伤害公式与血池大阵相同: 法宝伤害 × StructDmgK(剑气 ×2) × 境界倍率; 以身合剑撞上 ×2。
    /// </summary>
    public partial class Sim
    {
        public PalaceSeal Seal;
        float _sealMergeT = -99;

        public bool PalaceSealActive => Seal != null && Seal.On && FightKind == "evil_palace";

        void SetupPalaceSeal()
        {
            Seal = new PalaceSeal { On = true, C = PalacePlan.SealC, RX = PalacePlan.SealRX, RZ = PalacePlan.SealRZ, H = PalacePlan.SealH, MaxHp = PalacePlan.SealMaxHp * StoryTune.PalaceSealHpK, Hp = PalacePlan.SealMaxHp * StoryTune.PalaceSealHpK };
            _sealMergeT = -99;
        }

        /// <summary>MoveActor 末尾: 任何一方的修士碰到禁制被推回罩外(地面水平推, 空中沿径向推); 以身合剑撞上 = 伤禁制并结束合剑。</summary>
        void PalaceSealPush(Actor A, bool merging)
        {
            if (!PalaceSealActive || A.Dead || A.Gone) return;
            var S = Seal; float pad = A.HbR + .05f, rx = S.RX + pad, rz = S.RZ + pad, h = S.H + pad;
            float dx = A.Pos.X - S.C.X, dz = A.Pos.Z - S.C.Z, dyRaw = A.Pos.Y - S.C.Y, dy = MathF.Max(0, dyRaw);
            float ex = dx / rx, ey = dy / h, ez = dz / rz, e2 = ex * ex + ey * ey + ez * ez;
            if (e2 >= 1) return;
            Vec3 hit = A.Chest;
            float h2 = ex * ex + ez * ez;
            if (h2 < 1e-6f) { dx = 0; dz = rz * .5f; ex = 0; ez = .5f; h2 = .25f; }      // 正好在殿心: 往殿门(+z)推
            if (!A.Fly || ey < .35f)
            {
                float k = MathF.Sqrt(MathF.Max(0, 1 - ey * ey) / h2);
                A.Pos.X = S.C.X + dx * k; A.Pos.Z = S.C.Z + dz * k;
            }
            else
            {
                float k = 1 / MathF.Sqrt(e2);
                A.Pos.X = S.C.X + dx * k; A.Pos.Z = S.C.Z + dz * k; A.Pos.Y = S.C.Y + dy * k;
            }
            // 去掉朝罩内的速度分量(法线 = 椭球梯度)
            Vec3 n = new Vec3(dx / (rx * rx), (A.Fly ? dy : 0) / (h * h), dz / (rz * rz)); if (n.LengthSq > 1e-12f) n = n.Normalized();
            float vin = A.Vel.X * n.X + A.Vel.Y * n.Y + A.Vel.Z * n.Z; if (vin < 0) A.Vel -= n * vin;
            float kin = A.Kb.X * n.X + A.Kb.Z * n.Z; if (kin < 0) { A.Kb.X -= n.X * kin; A.Kb.Z -= n.Z * kin; }
            UpdateBoxes(A);
            if (merging && Time - _sealMergeT > .5f)
            {
                _sealMergeT = Time;
                DamagePalaceSeal(T.Sword.Dmg * 2f * A.St.Pow * A.St.SwordK * StructDmgK * 2f * StructRealmK(A), hit, A);
                A.MergeT = 0; A.BlinkCd = MathF.Max(A.BlinkCd, MergeCd);
                if (A.IsPlayer) { DoShake(.5f); Hitstop(.08f); }
            }
        }

        /// <summary>HitsCollider 采样点: 任一方法宝撞上禁制 → 伤禁制、返回 true(结束飞行)。</summary>
        bool PalaceSealWeaponHit(Weapon w, Vec3 p)
        {
            if (!PalaceSealActive || !Seal.Inside(p, w.R * .5f)) return false;
            float dmg = w.Dmg * StructDmgK * (w.Kind == WeaponKind.Wave ? 2f : 1f) * (w.Name == YoumingName ? 1f : StructRealmK(w.Owner));
            DamagePalaceSeal(dmg, p, w.Owner);
            return true;
        }

        /// <summary>对正殿禁制造成伤害。耐久归零 = 禁制破。</summary>
        public void DamagePalaceSeal(float dmg, Vec3 at, Actor by = null)
        {
            var S = Seal; if (S == null || !S.On || dmg <= 0) return;
            S.Hp -= dmg; S.HitFlash = 1;
            Events.SealHit(at, dmg);
            Burst(at, 0xffd060, 6, 5, .35f, .5f);
            if (S.Hp <= 0) BreakPalaceSeal(by);
        }

        void BreakPalaceSeal(Actor by)
        {
            var S = Seal; if (S == null || !S.On) return;
            S.Hp = 0; S.On = false; S.HitFlash = 1;
            Events.SealBroken(S.C);
            Burst(S.C + new Vec3(0, 4, 0), 0xffe08a, 60, 18, 1.2f, 1.6f); DoShake(.7f); Sfx("shatter");
            var B = PalaceBoss; bool bossUp = B != null && !B.Dead && !B.Gone;
            if (by != null && by.IsPlayer)
            {
                Bark("墨寒", "禁制破了——遗宝是我的。", true);
                if (bossUp) Bark("顾长风", "替我破了禁制？多谢！", true);
                Events.Hint("正殿禁制已破！抢在顾长风之前夺取遗宝", 4);
            }
            else
            {
                if (bossUp) Bark("顾长风", "太虚禁制……破了！", true);
                Events.Hint(bossUp ? "正殿禁制已破！顾长风要入殿夺宝了——拦住他" : "正殿禁制已破！", 4);
            }
        }
    }
}
