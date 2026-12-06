using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>耐久 / 防御法宝 / 云雾可见性 / 威胁(computeThreats) 规则</summary>
    public partial class Sim
    {
        // ================= 耐久 =================
        /// <summary>
        /// 飞行法宝受损: 耐久损耗按"攻方威力 ÷ 被损法宝主人威力"缩放。耐久归零 → 损毁(REPAIR_T 秒后以 REPAIR_Q 修复)并被击落。
        /// 剑气(MaxDur=∞)不受损。
        /// </summary>
        public void HitDur(Weapon w, float amt, float byPow)
        {
            if (float.IsInfinity(w.MaxDur) || w.Broken) return;
            w.Dur = MathF.Max(0, w.Dur - amt * byPow / w.Owner.St.Pow); w.HitT = Time;
            if (w.Dur <= 0)
            {
                w.Broken = true; w.RepairT = T.MISC.REPAIR_T; Text(w.Pos, "法宝损毁", "stun"); Sfx("stun");
                if (w.State != WState.Down) KnockDown(w, 9);
            }
        }

        public DefObj DefObjOf(Actor A) => A.Def.Get(A.DefKind);
        public FabaoDef FabOf(Actor A) => T.FabOf(A.DefKind);

        /// <summary>
        /// 防御法宝受损(随身剑/玉盾/黑煞真气)。耐久归零 → 破损, 正在举着则放下并冷却 1 秒。
        /// 返回"破防穿透比例": 这一击把法宝打碎时 = 1 − 打碎前剩余耐久 ÷ 这一击的耐久损耗(法宝只挡下了它还扛得住的那部分); 没打碎 = 0。
        /// 调用方拿它乘以这一击的伤害交给 BreakThrough。
        /// </summary>
        public float DefHit(Actor A, DefObj o, float amt, float byPow)
        {
            float before = o.Dur, cost = amt * byPow / A.St.Pow;
            o.Dur = MathF.Max(0, o.Dur - cost); o.HitT = Time;
            if (o.Dur <= 0 && !o.Broken)
            {
                o.Broken = true; o.RepairT = T.MISC.REPAIR_T;
                if (A.IsPlayer) { Text(A.Chest, o.Name + "碎裂", "hurt"); Sfx("hurt"); }
                if (A.ShieldUp && DefObjOf(A) == o) { A.ShieldUp = false; A.ShieldCd = 1; }
                return cost > 1e-6f ? MathUtil.Clamp(1 - MathF.Max(0, before) / cost, 0, 1) : 0;
            }
            return 0;
        }

        /// <summary>
        /// 破防: 法宝/神通打碎防御法宝后, 余势照样伤人。dmg 为这一击"未被格挡时"交给 HurtActor 的伤害(已除过 B 的 pow),
        /// 乘以穿透比例 frac 后经 HurtActor 结算(护体真气照常先吸收)。frac&lt;=0(普通格挡)什么都不做。返回是否造成了伤害。
        /// </summary>
        public bool BreakThrough(Actor B, float dmg, float frac, Vec3 at)
        {
            if (B == null || frac <= 0 || dmg <= 0 || B.Dead) return false;
            Text(B.Chest + new Vec3(0, .35f, 0), "破防", "hurt");
            return HurtActor(B, dmg * frac, at);
        }
        /// <summary>飞行法宝/剑气/控水珠/破雾掌等被挡下但打碎了防御法宝: 按来袭伤害 × 穿透比例伤人。</summary>
        public bool BreakThrough(Actor B, Weapon w, float frac, Vec3 at) => w != null && BreakThrough(B, w.Dmg * RealmDmgK(w.Owner, B) / MathF.Max(.1f, B.St.Pow), frac, at);

        /// <summary>精防窗口(秒): 只有随身剑有; 耐久低则更窄。</summary>
        public float WinOfK(Actor A, DefKind kind) => T.FabOf(kind).Win * (.6f + .4f * A.Def.Get(kind).Q) * WudaoWinK(A, kind);
        public float WinOf(Actor A) => FabOf(A).Win * (.6f + .4f * DefObjOf(A).Q) * WudaoWinK(A, A.DefKind);      // 抱元功: 拳架借力卸力(Sim.Wudao.cs)

        /// <summary>
        /// 耐久自愈(法宝/防御法宝通用, 玩家与 AI 相同): 损毁者 REPAIR_T 秒后以 REPAIR_Q 耐久恢复;
        /// 未损毁者 REGEN_DELAY 秒没被打后每秒回 REGEN×maxDur。
        /// </summary>
        public void DurTick(Durable o, float dt)
        {
            if (float.IsInfinity(o.MaxDur)) return;
            if (o.Broken) { o.RepairT -= dt; if (o.RepairT <= 0) { o.Broken = false; o.Dur = o.MaxDur * T.MISC.REPAIR_Q; o.RepairT = 0; } }
            else if (o.Dur < o.MaxDur && Time - o.HitT > T.MISC.REGEN_DELAY) o.Dur = MathF.Min(o.MaxDur, o.Dur + o.MaxDur * T.MISC.REGEN * dt);
        }

        // ================= 云雾 =================
        public void ClearMists()
        {
            foreach (var m in Mists) { m.On = false; m.Live = false; }
            MistN = 0; ClearBubbles();      // 禅定罩(Sim.XSkill.cs)随场景复位
            foreach (var A in Actors) { A.InMist = null; A.Dis = false; A.Hid = false; }
        }

        /// <summary>
        /// 聚云: 无消耗, 冷却 10 秒, 持续 13+聚云诀秒, 半径 16×mistK。需装备聚云且习得(聚云诀/雾都心法/AI 的九幽雾诀)。
        /// </summary>
        public bool CastMist(Actor A, Vec3? at = null)
        {
            var F = T.MistF;
            switch (XSkill(A)) { case 1: return CastTiaoxi(A); case 2: return CastChanding(A); case 3: return CastZhefu(A); }      // 青云: 调息(Sim.Tiaoxi.cs) | 心灯庙: 禅定 | 风雨楼: 蛰伏(Sim.XSkill.cs)
            if (A.IsPlayer && !CanMistCast(A)) { if (Time - A.NoManaT > 1) { Text(A.Chest, "尚未习得聚云诀", "hurt"); A.NoManaT = Time; } return false; }
            if (!A.Loadout.Mist || !CanMistCast(A) || A.Dead || A.MistCd > 0 || A.Ling < F.Cost || A.Stagger > 0) return false;
            Mist m = null;
            foreach (var x in Mists) if (!x.On) { m = x; break; }
            if (m == null) { m = Mists[0]; for (int i = 1; i < Mists.Length; i++) if (Mists[i].Life < m.Life) m = Mists[i]; }
            A.Ling -= F.Cost; A.MistCd = F.Cd; A.CastT = .5f; if (A.IsPlayer) Events.Banner("聚云", 1);
            m.On = true; m.Live = true; m.Age = 0; m.C = at ?? A.Chest; m.R = F.R * A.St.MistK; m.R2 = m.R * m.R; m.Life = m.Max = F.Dur + A.St.MistDur;
            m.Owner = A; m.Tier = A.Realm; m.Team = A.Team; m.Wd = GongfaLv(A, "wudu") > 0;
            MistN = 0; foreach (var x in Mists) if (x.On) MistN++;
            Sfx("blink"); Text(A.Chest, "聚云", "stun"); Burst(A.Chest, 0xffffff, 18, 5, .8f, 1.2f);
            if (A.Team == Team.Enemy && A.Kind == "yanwu") { if (!BarkKey("boss_mist_taunt", false)) BarkKey("mist", false); }
            return true;
        }

        void UpdateMists(float dt)
        {
            int n = 0;
            for (int i = 0; i < Mists.Length; i++)
            {
                var m = Mists[i]; if (!m.On) continue;
                m.Life -= dt; m.Age += dt;
                if (m.Life <= 0) { m.On = false; m.Live = false; continue; }
                n++; m.Live = m.Age > .4f && m.Life > .5f;        // 淡入/淡出期间不生效
            }
            MistN = n;
            for (int i = 0; i < Actors.Count; i++)
            {
                var A = Actors[i]; A.InMist = null; A.Dis = false; A.Mslow = false; A.Mheal = false; A.MFog = false; if (n == 0) continue;
                for (int k = 0; k < Mists.Length; k++)
                {
                    var m = Mists[k]; if (!m.On || !m.Live || A.Chest.DistanceSq(m.C) >= m.R2) continue;
                    if (A.InMist == null || m.Tier > A.InMist.Tier) A.InMist = m;
                    if (m.Wd && m.Team != A.Team) A.Mslow = true;
                    if (m.Team == A.Team && GongfaLv(A, "wudu") > 0) { A.MFog = true; A.Mheal = true; }      // 化雾: 雾都心法者身处己方云里 → 伤害减免 + 回血      // 雾都心法·控水: 云内敌人减速 / 施云者自己回血
                }
            }
            var P = Player;
            if (P != null) for (int i = 0; i < Actors.Count; i++) { var A = Actors[i]; if (A.IsPlayer) continue; A.Hid = !A.Dead && !CanSee(P, A); }
        }

        /// <summary>遮蔽视线: 云内角色对云外(或另一团云)且距离&gt;6米的敌方"不可见"; 友军永远可见。</summary>
        public bool CanSee(Actor obs, Actor tgt)
        {
            if (Evil4Masked(obs, tgt)) return false;      // 邪道第四章: 墨寒一行未暴露前, 正道看不见他们(Sim.Evil4.cs)
            if (GxWalled(obs, tgt)) return false;         // 正道第六章观星楼: AI 不隔着楼板/外墙瞄人(Sim.Guanxing.cs)
            if (MistN == 0 || obs.Team == tgt.Team || tgt.InMist == null || tgt.InMist == obs.InMist) return true;
            if (MirrorSees(obs)) return true;      // 明镜台: 雾中的人对他不隐身(Sim.Xindeng.cs)
            return obs.Chest.DistanceSq(tgt.Chest) <= 36;
        }

        public bool HigherMistAt(Vec3 pos, int realm)
        {
            if (MistN == 0) return false;
            foreach (var m in Mists) if (m.On && m.Live && m.Tier > realm && pos.DistanceSq(m.C) < m.R2) return true;
            return false;
        }

        /// <summary>神识能否感知目标: 观察者未被扰乱, 且目标不在更高境界的云里。</summary>
        public bool SenseOK(Actor obs, Actor tgt)
        {
            if (obs.Dis) return false;      // 雾气不再屏蔽神识(只看距离/神识是否开启)
            float r = SenseRange(obs); return obs.Chest.DistanceSq(tgt.Chest) <= r * r;
        }
        /// <summary>神识范围(米): 境界决定, 观微诀每层再 +10%。凡人几乎无神识。</summary>
        public float SenseRange(Actor A) { float r = T.REALMS[A.Realm].Sense; int lv = GongfaLv(A, "guanwei"); return r * (1 + .1f * lv + MirrorSenseK(A)); }      // 明镜台每层 +20%(Sim.Xindeng.cs)
        /// <summary>神识是否开启(玩家 G 开关; AI 看 ai.Sense)</summary>
        public bool SenseOn(Actor A) => A.IsPlayer ? Assist && HasSenseArt(A) : A.Ai != null && A.Ai.SenseLive;
        /// <summary>神识"看见"目标: 开启、范围内、未被更高境界的云遮断; 不受墙体/云雾视线影响(云内的人也只是看不清, 神识仍可见其身影与气血)。</summary>
        public bool SenseSees(Actor obs, Actor tgt) => obs != tgt && !tgt.Dead && !tgt.Gone && SenseOn(obs) && SenseOK(obs, tgt);
        /// <summary>神识看不见这把来剑(被扰乱, 或剑/其主人处于更高境界的云里)</summary>
        public bool BlindTo(Actor obs, Weapon w) => obs.Dis;
        /// <summary>云里的东西, 云外 &gt;6 米看不见</summary>
        public bool PosHidden(Vec3 pos, Actor obs)
        {
            if (MistN == 0) return false;
            foreach (var m in Mists) if (m.On && m.Live && m != obs.InMist && pos.DistanceSq(m.C) < m.R2 && obs.Chest.DistanceSq(pos) > 36) return true;
            return false;
        }

        /// <summary>破雾掌: 触到(或落点附近)的云团寿命削到 &lt;=.9 秒; 附近敌方腾云者云散。</summary>
        public void Disperse(Vec3 pos, float rad, Team team)
        {
            for (int i = 0; i < Actors.Count; i++)
            {
                var A = Actors[i];
                if (A.Fly && !A.Dead && A.Team != team && A.Chest.DistanceSq(pos) < (rad + 1.2f) * (rad + 1.2f)) BreakCloud(A);
            }
            if (MistN == 0) return;
            foreach (var m in Mists)
                if (m.On && m.Life > .9f && pos.DistanceSq(m.C) < (m.R + rad) * (m.R + rad))
                { m.Life = .9f; Text(m.C, "云散", "stun"); Burst(m.C, 0xffffff, 10, 6, .6f, 1); }
        }

        // ================= 威胁 =================
        sealed class ThreatByEta : IComparer<Threat> { public static readonly ThreatByEta I = new ThreatByEta(); public int Compare(Threat x, Threat y) => x.Eta.CompareTo(y.Eta); }

        /// <summary>正朝角色 A 飞来的敌方飞剑/剑气, 按到达时间升序。AI 还会预判刚发射、仍在追踪的飞剑。</summary>
        public void ComputeThreats(Actor A)
        {
            A.NThr = 0; A.Threats.Clear(); if (A.Dead) return;
            for (int i = 0; i < Weapons.Count; i++)
            {
                var w = Weapons[i];
                if (w.State != WState.Fly || w.Team == A.Team) continue;
                Vec3 rel = A.Chest - w.Pos; float along = rel.Dot(w.Dir);
                if (along < .3f) { if (A.IsPlayer) w.Warned = false; continue; }
                Vec3 cl = w.Pos + w.Dir * along; float miss = cl.DistanceTo(A.Chest);
                if (miss > (w.Kind == WeaponKind.Wave ? w.Hl + 1.25f : !A.IsPlayer && w.HomeT > 0 ? 2.4f : 1.5f)) continue;
                int k = A.Threats.Count; if (k == A.ThreatPool.Count) A.ThreatPool.Add(new Threat());      // 对象池: 不再每帧 new
                var th = A.ThreatPool[k]; th.W = w; th.Eta = MathF.Max(0, (along - .6f) / w.Speed); th.Dist = along; th.Pos = w.Pos; th.Blind = BlindTo(A, w); A.Threats.Add(th);
            }
            if (A.Threats.Count > 1) A.Threats.Sort(ThreatByEta.I);
            A.NThr = A.Threats.Count;
        }
    }
}
