using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>角色动作(玩家与 AI 共用, IActorActions 实现)</summary>
    public partial class Sim
    {
        /// <summary>当前攻击法宝池(飞剑 / 控水珠)</summary>
        public List<Weapon> AtkList(Actor A) => A.Loadout.Swords > 0 ? A.Swords : A.Orbs;
        public FabaoDef SwordF(Actor A) => A.Loadout.Swords > 0 ? T.Sword : T.Orb;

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
            if (A.Dead || A.Stagger > 0 || (beam ? (A.BeamCd > 0 || A.Loadout.Pofog == 0) : A.SwordCd > 0)) return false;
            var list = beam ? A.Beams : AtkList(A);
            var w = PickOrbit(list); if (w == null) return false;
            var F = w.IsBeam ? T.Pofog : w.IsOrb ? T.Orb : T.Sword; float q = w.Q, cost = F.Cost * CostK(q);
            if (A.Ling < cost) { NoMana(A); return false; }
            A.Ling -= cost;
            SlotPos(w, out var sp, out _); w.Pos = sp; w.Age = 0; w.Hit.Clear(); w.State = WState.Fly; w.Team = A.Team; w.Life = 30; w.Reflected = false; w.Passed = false; w.SlowR = false;
            w.Speed = F.Speed * A.St.Wspd * SpdK(q); w.Dmg = F.Dmg * A.St.Pow * A.St.SwordK * (w.IsOrb ? A.St.WaterK : 1) * DmgK(q); w.AtkPow = A.St.Pow * A.St.SwordK;
            bool assistOff = (A.IsPlayer ? !SenseAim(A) : (A.Ai != null && A.Lock == null)) && interceptW == null;
            w.Steer = assistOff ? .4f : 1;
            w.Smart = interceptW == null && tgtAct != null && A.Lock == tgtAct; w.Target = interceptW; w.TgtAct = interceptW != null ? null : tgtAct; w.HomeT = (interceptW != null || tgtAct != null) ? (assistOff ? .3f : .9f) * F.HomeK : 0;
            w.HasTgtPos = point.HasValue; if (point.HasValue) w.TgtPos = point.Value;
            Vec3 tp = (interceptW != null ? interceptW.Pos : (point ?? A.Chest)) - w.Pos;
            if (tp.LengthSq < 1e-4f) tp = new Vec3(0, 0, 1); w.Dir = tp.Normalized();
            if (beam) { A.BeamCd = F.Cd; if (A.IsPlayer) Events.Banner("破雾", 1); } else A.SwordCd = F.Cd;
            A.CastT = .35f; Sfx("xiu"); return true;
        }

        // ---------- 剑气 / 破雾掌 ----------
        public bool FireWave(Actor A, Vec3 point, Actor tgtAct, bool palm) => FireWave(A, point, tgtAct, palm, 1f);

        public bool FireWave(Actor A, Vec3 point, Actor tgtAct, bool palm, float chargeScale)
        {
            var F = palm ? T.Palm : T.Wave; var list = palm ? A.Palms : A.Waves;
            if (!(palm ? A.Loadout.Palm : A.Loadout.Wave) || (palm ? A.PalmCd : A.WaveCd) > 0 || A.Ling < F.Cost || A.Dead || A.Stagger > 0) return false;
            Weapon w = null; for (int i = 0; i < list.Count; i++) if (list[i].State == WState.Idle) { w = list[i]; break; }
            if (w == null) return false;
            float scale = MathF.Max(1f, MathF.Min(2.2f, chargeScale));
            A.Ling -= F.Cost; if (palm) A.PalmCd = F.Cd; else A.WaveCd = F.Cd; A.CastT = .45f; if (A.IsPlayer) Events.Banner(palm ? "破雾掌" : "剑气", 1);
            Vec3 tp = point - A.Chest; if (tp.LengthSq < 1e-4f) tp = new Vec3(0, 0, 1); tp = tp.Normalized();
            w.Pos = A.Chest + tp * (palm ? 2.8f : 1.4f); w.Dir = tp; w.State = WState.Fly; w.Team = A.Team; w.Speed = F.Speed * A.St.Wspd; w.Life = 40; w.VisualScale = scale;
            w.R = (palm ? T.Palm.R : MathF.Max(.2f, T.Wave.R)) * scale;
            w.Dmg = F.Dmg * scale * A.St.Pow * A.St.SwordK; w.AtkPow = A.St.Pow * A.St.SwordK; w.Smart = tgtAct != null && A.Lock == tgtAct; w.TgtAct = tgtAct; w.Steer = A.IsPlayer && !SenseAim(A) ? .4f : 1; w.HomeT = A.IsPlayer && !SenseAim(A) ? .12f : .25f; w.Hit.Clear(); w.Age = 0;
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
            if (A.IsPlayer) return StartSwordMerge(A);
            if (!A.Loadout.Blink || A.BlinkCd > 0 || A.Ling < T.Blink.Cost || A.Dead || A.Stagger > 0) return false;
            float maxD = T.Blink.Dist * MathF.Sqrt(A.St.Spd); float d = 0; Vec3 from = A.Pos;
            for (int s = 1; s <= maxD; s++)
            {
                Vec3 test = from + dir * s; float g = Env.TerrainH(test.X, test.Z);
                if (A.Fly) { if (test.Y < MathF.Max(g, -6) + .25f || test.Y > 90) break; }
                else { if (!Env.Walkable(test.X, test.Z)) break; if (g - from.Y > 3.2f) break; }
                bool blocked = false;
                foreach (var c in Env.Colliders) if (MathF.Sqrt((test.X - c.X) * (test.X - c.X) + (test.Z - c.Z) * (test.Z - c.Z)) < c.R + .45f && test.Y < c.Y1 && test.Y + 1.7f > c.Y0) { blocked = true; break; }
                if (blocked) break; d = s;
            }
            if (d < 1.5f) return false;
            A.Ling -= T.Blink.Cost; A.BlinkCd = T.Blink.Cd; A.Invuln = MathF.Max(A.Invuln, T.Blink.Inv);
            A.Pos = from + dir * d; A.Pos.Y = MathF.Max(A.Pos.Y, Env.TerrainH(A.Pos.X, A.Pos.Z)); A.Vy = MathF.Max(A.Vy, 0);
            if (A.Fly) A.Vel = new Vec3(dir.X * 6, dir.Y * 6, dir.Z * 6); else { A.Vel.X = dir.X * 6; A.Vel.Z = dir.Z * 6; }
            UpdateBoxes(A);
            Sfx("blink"); if (A.IsPlayer) DoShake(.15f); Burst(A.Chest, 0xbfe8ff, 16, 6, .4f, .7f); return true;
        }

        public bool StartSwordMerge(Actor A)
        {
            if (!A.Loadout.Blink || A.Dead || A.Stagger > 0 || A.MergeT > 0 || A.Realm <= 0) return false;
            A.MergeMax = .5f + .5f * MathF.Max(0, A.Realm - 1);
            A.MergeT = A.MergeMax; A.MergeDir = A.AimDir.LengthSq > .01f ? A.AimDir.Normalized() : new Vec3(0, 0, -1); A.MergeHit.Clear();
            A.Fly = true; A.CloudBroken = false; A.OnGround = false; A.WantLand = false;
            A.ShieldUp = false; A.ShieldHeld = A.JadeHeld = A.QiHeld = false;
            A.Vel = A.MergeDir * (T.Ctrl.Speed * A.St.Wspd); A.Vy = 0; A.CastT = .25f;
            if (A.IsPlayer) { Events.Banner("以身合剑", 1); DoShake(.22f); }
            Burst(A.Chest, 0x9feaff, 24, 10, .5f, .9f); Sfx("blink"); return true;
        }

        public bool BloodEscape(Actor A, Vec3 dir)
        {
            float bloodCost = A.MaxHp * .03f, manaCost = A.MaxLing * .03f;
            if (!A.Loadout.Blink || A.Dead || A.Stagger > 0 || A.BloodDashT > 0 || A.Hp <= bloodCost || A.Ling < manaCost) return false;
            if (dir.LengthSq < .001f) return false;
            A.Hp -= bloodCost; A.Ling -= manaCost; A.BloodDashT = 2f; A.BloodDashDir = dir.Normalized();
            A.Invuln = MathF.Max(A.Invuln, .12f); A.Vel = A.BloodDashDir * (T.MISC.BASE_RUN * A.St.Spd * 2.4f);
            if (A.IsPlayer) Events.Banner("血遁", 1);
            Text(A.Chest, "血遁", "hurt"); Sfx("blink");
            Vec3 bloom = A.Pos + new Vec3(0, .95f, 0);
            Burst(bloom, 0xa90824, 56, 12, .8f, 1.25f); Burst(bloom, 0xe63243, 30, 6, .55f, .8f);
            return true;
        }

    }
}
