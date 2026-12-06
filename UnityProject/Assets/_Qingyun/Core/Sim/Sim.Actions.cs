using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>角色动作(玩家与 AI 共用, IActorActions 实现)</summary>
    public partial class Sim
    {
        /// <summary>当前攻击法宝池(飞剑 / 控水珠)</summary>
        public List<Weapon> AtkList(Actor A) => A.Loadout.Swords > 0 ? A.Swords : A.Orbs;
        public FabaoDef SwordF(Actor A) => A.Loadout.Swords > 0 ? (A.Loadout.Pestle ? T.Pestle : T.Sword) : T.Orb;

        /// <summary>挑选袖中耐久最高且未损毁的一把</summary>
        Weapon PickOrbit(List<Weapon> list)
        {
            Weapon w = null;
            for (int i = 0; i < list.Count; i++) { var s = list[i]; if (s.State == WState.Orbit && !s.Broken && (w == null || s.Dur > w.Dur)) w = s; }
            return w;
        }

        void NoMana(Actor A) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "法力不足", "hurt"); A.NoManaT = Time; } }

        /// <summary>神识辅助瞄准(S.assist 且未被扰乱): 追踪更久更灵。</summary>
        public bool SenseAim(Actor A) => Assist && !A.Dis;

        // ---------- 聚云腾空 ----------
        public bool CloudCast(Actor A)
        {
            float c = T.CloudRide.Cost;
            if (A.Ling < c) { NoMana(A); return false; }
            A.Ling -= c; A.Fly = true; A.CloudBroken = false; A.OnGround = false; return true;
        }

        /// <summary>腾云被打散: 失去飞行, 需重新聚云(AI 延迟 regather 秒后重聚)</summary>
        public void BreakCloud(Actor A)
        {
            A.Fly = false; A.CloudBroken = true; A.OnGround = false; A.Vy = MathF.Min(A.Vy, 0);
            if (A.Ai != null) A.Ai.CloudT = T.CloudRide.Regather;
            Text(A.Chest, "云散", "stun"); Burst(A.Chest, 0xffffff, 16, 5, .7f, 1);
        }

        // ---------- 飞剑 / 云雾束 / 控水珠 ----------
        /// <summary>
        /// 发射一把袖中法宝(beam=true: 神通·破雾; 否则主攻击法宝: 飞剑/控水珠)。
        /// 耐久越低耗法力越多、速度/威力越低。无神识辅助: 追踪缩短到 .3 秒、转向更弱。
        /// </summary>
        public bool FireSword(Actor A, Vec3? point, Actor tgtAct, Weapon interceptW, bool beam = false)
        {
            if (A.Dead || A.Stagger > 0 || (beam ? (A.BeamCd > 0 || (A.Loadout.Pofog == 0 && !A.Loadout.Nianhua) || (!A.Loadout.Nianhua && !WxSkillOk(A))) : A.SwordCd > 0)) return false;      // 五行妙诀要修了五行心法(Sim.Wuxing.cs WxSkillOk)
            var list = beam ? A.Beams : AtkList(A);
            var w = PickOrbit(list); if (w == null) return !beam && A.Loadout.Quan && FireQuan(A, point, tgtAct, interceptW);      // 武者没有飞行法宝: 打拳罡(Sim.Wudao.cs)
            var F = WeaponF(w); float q = w.Q, cost = F.Cost * CostK(q);
            if (A.Ling < cost) { NoMana(A); return false; }
            A.Ling -= cost;
            SlotPos(w, out var sp, out _); w.Pos = sp; w.Age = 0; w.Hit.Clear(); w.DetourT = 0; w.State = WState.Fly; w.Team = A.Team; w.Life = T.MISC.SWORD_RANGE; w.Reflected = false; w.Passed = false; w.SlowR = false;
            w.Speed = F.Speed * A.St.Wspd * SpdK(q); w.Dmg = F.Dmg * A.St.Pow * A.St.SwordK * (w.IsOrb ? A.St.WaterK : 1) * DmgK(q); w.AtkPow = A.St.Pow * A.St.SwordK;
            bool assistOff = (A.IsPlayer ? !SenseAim(A) : (A.Ai != null && A.Lock == null)) && interceptW == null;
            w.Steer = assistOff ? .4f : 1;
            w.Smart = interceptW == null && tgtAct != null && A.Lock == tgtAct; w.Target = interceptW; w.TgtAct = interceptW != null ? null : tgtAct; w.HomeT = (interceptW != null || tgtAct != null) ? (assistOff ? .3f : .9f) * F.HomeK * T.MISC.HOME_T_K : 0; w.Aimed = false;
            w.HasTgtPos = point.HasValue; if (point.HasValue) w.TgtPos = point.Value;
            Vec3 tp = (interceptW != null ? interceptW.Pos : (point ?? A.Chest)) - w.Pos;
            if (tp.LengthSq < 1e-4f) tp = new Vec3(0, 0, 1); w.Dir = tp.Normalized();
            if (beam && !A.Loadout.Nianhua)      // 高级雾都心法: 破雾命中范围/射程/威力大增(每次发射重置, 功法变化即时生效)
            {
                bool adv = GongfaAdv(A, "wudu"); w.R = F.R * (adv ? AdvK(T.Pofog.AdvR) : 1);
                if (adv) { w.Life *= AdvK(T.Pofog.AdvRange); w.Dmg *= AdvK(T.Pofog.AdvDmg); }
            }
            if (beam) { A.BeamCd = F.Cd; if (A.IsPlayer) Events.Banner(A.Loadout.Nianhua ? "拈花指" : "五行妙诀", 1); } else A.SwordCd = F.Cd;
            if (beam && !A.Loadout.Nianhua) WxSkillFire(A, w, true);      // 五行妙诀: 出体内五行这一行; 身前悬着同一行的元素时加一档(Sim.Wuxing.Cast.cs)
            WxOnFire(A, w);      // 五行诀: 附着的一团附到这一件上(Sim.Wuxing.Cast.cs)
            A.CastT = .35f; Sfx("xiu"); return true;
        }

        static float AdvK(float k) => k > 0 ? k : 1;

        // ---------- 剑气 / 破雾掌 ----------
        public bool FireWave(Actor A, Vec3 point, Actor tgtAct, bool palm) => FireWave(A, point, tgtAct, palm, 1f);

        public bool FireWave(Actor A, Vec3 point, Actor tgtAct, bool palm, float chargeScale)
        {
            var F = palm ? T.Palm : T.Wave; var list = palm ? A.Palms : A.Waves;
            if (!(palm ? A.Loadout.Palm : A.Loadout.Wave) || (palm ? A.PalmCd : A.WaveCd) > 0 || A.Ling < F.Cost || A.Dead || A.Stagger > 0) return false;
            if (palm && !WxSkillOk(A)) return false;      // 五行掌诀要修了五行心法
            Weapon w = null; for (int i = 0; i < list.Count; i++) if (list[i].State == WState.Idle) { w = list[i]; break; }
            if (w == null) return false;
            float scale = MathF.Max(1f, MathF.Min(2.2f, chargeScale));
            A.Ling -= F.Cost; if (palm) A.PalmCd = F.Cd; else A.WaveCd = F.Cd; A.CastT = .45f; if (A.IsPlayer) Events.Banner(palm ? "五行掌诀" : "剑气", 1);
            Vec3 tp = point - A.Chest; if (tp.LengthSq < 1e-4f) tp = new Vec3(0, 0, 1); tp = tp.Normalized();
            w.Pos = A.Chest + tp * (palm ? 2.8f : 1.4f); w.Dir = tp; w.State = WState.Fly; w.Team = A.Team; w.Speed = F.Speed * A.St.Wspd; w.Life = T.MISC.WAVE_RANGE; w.VisualScale = scale;
            w.R = (palm ? T.Palm.R : MathF.Max(1.3f, T.Wave.R)) * scale;
            w.Dmg = F.Dmg * scale * A.St.Pow * A.St.SwordK * (palm && GongfaLv(A, "chuandeng") > 0 ? XD.PALM_K : 1); w.AtkPow = A.St.Pow * A.St.SwordK; w.Smart = tgtAct != null && A.Lock == tgtAct; w.TgtAct = tgtAct; w.Steer = A.IsPlayer && !SenseAim(A) ? .4f : 1; w.HomeT = (A.IsPlayer && !SenseAim(A) ? .12f : .25f) * T.MISC.HOME_T_K; w.Hit.Clear(); w.Age = 0; w.DetourT = 0; w.Aimed = false;
            if (palm)      // 高级雾都心法: 破雾掌掌风范围(命中半径/宽度/散雾)与威力大增
            {
                bool adv = GongfaAdv(A, "wudu"); float k = adv ? AdvK(T.Palm.AdvR) : 1;
                w.R *= k; w.Hl = T.Palm.Hl * k; if (adv) w.Dmg *= AdvK(T.Palm.AdvDmg);
            }
            if (palm) WxSkillFire(A, w, false);      // 五行掌诀: 同上, 带「附」的性质
            WxOnFire(A, w);      // 五行诀: 附着(Sim.Wuxing.Cast.cs)
            Sfx("wave"); if (A.IsPlayer) DoShake(palm ? .4f : .25f); Burst(w.Pos, 0xbff4ff, 14, 8, .4f, .6f); return true;
        }

        // ---------- 防御 ----------
        public bool RaiseGuard(Actor A, DefKind kind)
        {
            if (!A.Loadout.HasDef(kind)) return false;
            if (A.ShieldCd > 0 || A.Dead || A.Stagger > 0 || A.Ling <= 2 || A.ShieldUp || A.Def.Get(kind).Broken) return false;
            A.ShieldUp = true; A.ShieldT = 0; A.DefKind = kind; return true;
        }

        public void LowerGuard(Actor A) { A.ShieldUp = false; A.ShieldCd = T.MISC.GUARD_CD; }

        // ---------- 以身合剑 / 邪修血遁 ----------
        /// <summary>通用战术位移：邪修血遁、玩家以身合剑(最多 dist×√遁速 米, 步进 1 米检测地形/碰撞), 腾空时可沿任意方向; 带短暂无敌。</summary>
        public bool Blink(Actor A, Vec3 dir)
        {
            if (A.Evil) return BloodEscape(A, dir);
            // 乾坤梭已统一换成人剑合一(玩家与 AI 同一套); 邪修仍走血遁
            if (A.BlinkCd > 0) return false;
            if (!A.IsPlayer && dir.LengthSq > .01f) A.AimDir = dir.Normalized();
            bool ok = StartSwordMerge(A); return ok;
        }

        public const float MergeCost = 22f, MergeDrain = 9f, MergeCd = 5f;      // 冷却各境界相同; 速度 = 同境界飞剑速度
        /// <summary>人剑合一: 化身飞剑沿镜头方向高速飞行; 持续随境界增长, 耗法力; 随时可退出(再按 E / 右键)。</summary>
        public bool StartSwordMerge(Actor A)
        {
            if (!A.Loadout.Blink || A.Dead || A.Stagger > 0 || A.MergeT > 0 || A.Realm <= 0) return false;
            if (A.MoveLockT > 0) { if (A.IsPlayer) MoveLockedText(A); return false; }      // 镇心印: 身法被禁
            if (A.BlinkCd > 0) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "人剑合一冷却 " + MathF.Ceiling(A.BlinkCd) + "秒", "hurt"); A.NoManaT = Time; } return false; }
            if (A.Ling < MergeCost) { NoMana(A); return false; }
            A.Ling -= MergeCost; A.MergeK = 1f;
            A.MergeMax = A.IsPlayer ? 3f + 1.5f * MathF.Max(0, A.Realm - 1) : 1.3f;
            A.MergeT = A.MergeMax; A.MergeDir = A.AimDir.LengthSq > .01f ? A.AimDir.Normalized() : new Vec3(0, 0, -1); A.MergeHit.Clear();
            A.Fly = true; A.CloudBroken = false; A.OnGround = false; A.WantLand = false;
            A.ShieldUp = false; A.ShieldHeld = A.JadeHeld = A.QiHeld = false;
            A.Vel = A.MergeDir * (T.Sword.Speed * A.St.Wspd); A.Vy = 0; A.CastT = .25f;      // 人剑合一速度 = 同境界飞剑(法宝)速度(2026-12-02 起后两句被并进注释没执行, 2026-12-06 拆回)
            if (A.IsPlayer) { Events.Banner("人剑合一", 1); DoShake(.22f); }
            Burst(A.Chest, 0x9feaff, 24, 10, .5f, .9f); Sfx("blink");
            if (GongfaAdv(A, "qingyun")) MergeVolley(A);      // 高级青云心法: 合剑同时三剑齐发
            return true;
        }

        /// <summary>高级青云心法: 以身合剑起手时, 袖中闲置飞剑全部射向神识锁定目标(无锁定则 AI 当前目标)。走正常 FireSword(追踪/耗法力)。返回发出把数。</summary>
        public int MergeVolley(Actor A)
        {
            var tg = A.Lock != null && !A.Lock.Dead && !A.Lock.Gone ? A.Lock : A.Target;
            if (tg == null || tg.Dead || tg.Gone || A.Loadout.Swords <= 0) return 0;
            float cd0 = A.SwordCd, cast0 = A.CastT; int n = 0;
            for (int i = 0; i < QingyunVolleyN; i++)
            {
                A.SwordCd = 0;      // 齐射: 绕过单把飞剑冷却
                if (!FireSword(A, tg.Chest, tg, null, false)) break;
                n++;
            }
            if (n == 0) A.SwordCd = cd0; else A.SwordCd = MathF.Max(cd0, A.SwordCd);
            A.CastT = cast0;      // 不打断合剑飞行姿态
            return n;
        }

        public const int QingyunVolleyN = 3;
        /// <summary>随身剑近身斩门派系数: 青云剑修最高。</summary>
        public const float QingyunMeleeK = 1.5f;
        public static float MeleeSectK(Actor A) => Sects.UsesGuardSword(A) ? QingyunMeleeK : Sects.IsWudao(A.Sect) ? WudaoMeleeK(A) : 1f;      // 武者的拳(Sim.Wudao.cs)      // 青云(含未设门派的老剧情青云 NPC)

        /// <summary>退出人剑合一(保留当前速度, 自然滑落)</summary>
        public void EndSwordMerge(Actor A)
        {
            if (A.MergeT <= 0) return;
            A.MergeT = 0; A.CastT = .15f; A.Vel *= .5f; A.BlinkCd = MathF.Max(A.BlinkCd, MergeCd);
            Burst(A.Chest, 0x9feaff, 12, 6, .4f, .6f);
        }

        public bool BloodEscape(Actor A, Vec3 dir)
        {
            float bloodCost = A.MaxHp * .08f;      // 血遁: 消耗最大气血的 8%, 不耗法力, 冷却 5 秒
            if (!A.Loadout.Blink || A.Dead || A.Stagger > 0 || A.BloodDashT > 0 || A.BlinkCd > 0 || A.Hp <= bloodCost) return false;
            if (A.MoveLockT > 0) { if (A.IsPlayer) MoveLockedText(A); return false; }      // 镇心印: 身法被禁
            if (dir.LengthSq < .001f) return false;
            if (!A.IsPlayer && A.Ai != null) dir = AiBrain.SafeBlinkDir(A, dir, this);      // AI 血遁: 不一头撞进墙/建筑/断崖(AiBrain.Avoid.cs)
            A.Hp -= bloodCost; A.BlinkCd = 5f; A.BloodDashT = 2f; A.BloodDashDir = dir.Normalized();
            A.Invuln = MathF.Max(A.Invuln, .12f); A.Vel = A.BloodDashDir * (T.MISC.BASE_RUN * A.St.Spd * 2.4f);
            if (A.IsPlayer) Events.Banner("血遁", 1);
            Text(A.Chest, "血遁", "hurt"); Sfx("blink");
            Vec3 bloom = A.Pos + new Vec3(0, .95f, 0);
            Burst(bloom, 0xa90824, 56, 12, .8f, 1.25f); Burst(bloom, 0xe63243, 30, 6, .55f, .8f);
            return true;
        }

    }
}
