using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>新法宝的运行时字段(只由 Sim.NewFabao.cs 读写)。</summary>
    public partial class Actor
    {
        // ---- 血蝠(雾都) ----
        /// <summary>分化数 1–9(画面层用鼠标滚轮调 Sim.KeyXuefuCount); 总伤害不变。</summary>
        public int XuefuN = 5;
        /// <summary>XuefuNoHealT: 献祭后剩余秒数, 期间汲血以外的回血 ×FABAO["xuefu"].Cut(见 Sim.OtherHealK); 汲血不受限。</summary>
        public float XuefuCd, XuefuNoHealT;
        /// <summary>累计献祭掉的气血(统计/平衡测量用: 自损, 不算敌方伤害)。</summary>
        public float XuefuPaid;
        public readonly List<Weapon> Bats = new List<Weapon>();
        /// <summary>血蝠造成的受击无敌到期时刻(同一群蝙蝠不吃彼此造成的无敌, 见 Sim.BatPierce)。</summary>
        public float BatInvEnd = -99;
        // ---- 判书(风雨楼) ----
        public Actor PanshuTgt; public float PanshuT, PanshuCd;
        // ---- 梯云纵(青云) ----
        public float TiyunT, TiyunV, TiyunCd;
        // ---- 护体剑罡(青云) ----
        public bool JgOn; public float JgCap = -1, JgBrokenT, JgCd, JgPulse;
        public readonly HashSet<Weapon> JgSeen = new HashSet<Weapon>();
        // ---- 蝉蜕衣(风雨楼) ----
        /// <summary>&gt;0 = 已破, 修复剩余秒数。</summary>
        public float ChantuiT;
        // ---- 匿众纱(风雨楼) ----
        /// <summary>非空 = 我是 DecoyOf 的影子。</summary>
        public Actor DecoyOf;
        public readonly List<Actor> Decoys = new List<Actor>();
        public float NizhongT, NizhongCd; public int DecoySide;
        internal float _nzSword, _nzBeam, _nzWave, _nzPalm, _nzMelee, _nzYou, _nzBlood, _nzBat;
        // ---- AI 计时 ----
        public float NfAiBatT, NfAiPanT, NfAiTiyunT, NfAiJgT, NfAiJgQuietT, NfAiNzT;
    }

    /// <summary>
    /// 新法宝(2026-12-05 策划审阅后的六件): 血蝠 / 判书 / 梯云纵 / 护体剑罡 / 蝉蜕衣 / 匿众纱。
    /// 数值全部在 Tuning.FABAO(xuefu/panshu/tiyun/jiangang/chantui/nizhong); 玩家与 AI 同一套函数。设定见 Docs/DESIGN_新法宝方案.md。
    /// 不带这些法宝时所有分支都不进入, 行为与原来一致。
    /// </summary>
    public partial class Sim
    {
        public const string XuefuName = "血蝠契", DecoyKind = "decoy";
        public const int XuefuMinN = 1, XuefuMaxN = 9;
        FabaoDef FbXuefu => T.FABAO["xuefu"];
        FabaoDef FbPanshu => T.FABAO["panshu"];
        FabaoDef FbTiyun => T.FABAO["tiyun"];
        FabaoDef FbJg => T.FABAO["jiangang"];
        FabaoDef FbChantui => T.FABAO["chantui"];
        FabaoDef FbNizhong => T.FABAO["nizhong"];

        readonly List<Actor> _nfRemove = new List<Actor>();

        void NewFabaoTick(Actor A, float dt)
        {
            if (_nfRemove.Count > 0) { var tmp = _nfRemove.ToArray(); _nfRemove.Clear(); foreach (var d in tmp) if (Actors.Contains(d)) RemoveActor(d); }
            if (A.DecoyOf != null) return;      // 影子由主人的 tick 驱动
            TickXuefu(A, dt);
            if (A.PanshuCd > 0) A.PanshuCd = MathF.Max(0, A.PanshuCd - dt);
            if (A.PanshuT > 0) { A.PanshuT -= dt; var B = A.PanshuTgt; if (A.PanshuT <= 0 || B == null || B.Dead || B.Gone || A.Dead) { A.PanshuT = 0; A.PanshuTgt = null; } }
            if (A.TiyunCd > 0) A.TiyunCd = MathF.Max(0, A.TiyunCd - dt);
            if (A.TiyunT > 0) A.TiyunT = MathF.Max(0, A.TiyunT - dt);
            TickJiangang(A, dt);
            if (A.ChantuiT > 0) { A.ChantuiT -= dt; if (A.ChantuiT <= 0) { A.ChantuiT = 0; if (A.IsPlayer) Events.Hint("蝉蜕衣已修好", 1.5f); } }
            TickNizhong(A, dt);
        }

        // ================= 血蝠 =================
        public bool IsBat(Weapon w) => w != null && w.Bat;

        /// <summary>每只蝙蝠的体型系数: 5 只为 1; 只数越少越大(判定半径大、单只威力高、相撞不易被抵消), 越多越小越散。</summary>
        public static float BatSize(int n) => MathF.Sqrt(5f / Math.Max(1, n));

        /// <summary>设定分化数(1–9), 返回实际值。</summary>
        public int SetXuefuCount(Actor A, int n) { A.XuefuN = Math.Max(XuefuMinN, Math.Min(XuefuMaxN, n)); return A.XuefuN; }

        /// <summary>这次能献祭多少气血(0 = 不能): min(最大气血×Pay, 当前气血 − 最大气血×Keep), 低于 最大气血×PayMin 不能放。</summary>
        public float XuefuPayable(Actor A)
        {
            var F = FbXuefu; float pay = MathF.Min(A.MaxHp * F.Pay, A.Hp - A.MaxHp * F.Keep);
            return pay >= A.MaxHp * F.PayMin ? pay : 0;
        }

        /// <summary>
        /// 献祭气血化蝠: 付 pay 气血 + Cost 法力, 放出 XuefuN 只蝙蝠, 每只威力 = pay / N / 本境界伤害系数(命中时照常乘 RealmDmgK, 同境界总和恰好 = pay)。
        /// tgt 非空则追踪(现有飞剑追踪规则; 神识锁定着他时会绕障), 否则飞向 aim。
        /// </summary>
        public bool StartXuefu(Actor A, Actor tgt, Vec3 aim)
        {
            var F = FbXuefu;
            if (!A.Loadout.Xuefu || A.Dead || A.Gone || A.Stagger > 0 || A.CtlW != null || Mode != GameMode.Fight || Ready > 0) return false;
            if (A.XuefuCd > 0) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "血蝠契冷却 " + MathF.Ceiling(A.XuefuCd) + "秒", "hurt"); A.NoManaT = Time; } return false; }
            float pay = XuefuPayable(A);
            if (pay <= 0) { if (A.IsPlayer) Events.Hint("气血太少, 不能再献祭", 1.5f); return false; }
            if (A.Ling < F.Cost) { NoMana(A); return false; }
            if (tgt != null && (tgt.Dead || tgt.Gone || tgt.Team == A.Team)) tgt = null;
            A.Ling -= F.Cost; A.Hp -= pay; A.XuefuPaid += pay; A.XuefuCd = F.Cd; A.XuefuNoHealT = F.Lock; A.CastT = MathF.Max(A.CastT, .4f);
            int n = Math.Max(XuefuMinN, Math.Min(XuefuMaxN, A.XuefuN)); float sz = BatSize(n);
            float dk = A.Realm >= 0 && A.Realm < T.REALMS.Count ? MathF.Max(.01f, T.REALMS[A.Realm].Dk) : 1;
            float each = pay * F.Dmg / n / dk;      // Dmg: 每点献祭气血化成的伤害(策划 12-05: 伤害加一点, 1 → 1.3)
            Vec3 fwd = FacingOf(A), from = A.Chest + fwd * .6f + new Vec3(0, .3f, 0), dir0 = aim - from;
            if (dir0.LengthSq < 1e-4f) dir0 = fwd; dir0 = dir0.Normalized();
            LaunchBats(A, n, from, dir0, each, sz, tgt, aim);
            if (A.IsPlayer) { Events.Banner("血蝠契", 1); DoShake(.2f); }
            Text(A.Chest, "血蝠 ×" + n, "stun"); Sfx("blink"); Burst(A.Chest, 0x8a0a1e, 22, 6, .6f, .8f);
            return true;
        }

        /// <summary>
        /// 放出 n 只血蝠(单只规格 = FABAO["xuefu"]: 判定半径 R×sz、长 Hl×sz、速度 Speed×施放者 Wspd、追踪 HomeK; 每只威力 each)。扇形散开(每只约 8°), 记进 A.Bats。
        /// 血蝠契(StartXuefu)与皇城雾都母舰的血蝠群(Sim.Evil5.Bats.cs)共用这一份, 同一种蝙蝠各处数值一致。
        /// </summary>
        void LaunchBats(Actor A, int n, Vec3 from, Vec3 dir0, float each, float sz, Actor tgt, Vec3 aim)
        {
            var F = FbXuefu;
            for (int i = 0; i < n; i++)
            {
                float off = (i - (n - 1) * .5f) * .14f;      // 扇形散开, 每只约 8°
                Vec3 dir = dir0.RotatedAxis(Vec3.Up, off); dir.Y += (i % 2 == 0 ? 1 : -1) * (n > 1 ? .05f : 0); dir = dir.Normalized();
                var w = NewWeapon(A, WeaponKind.Sword, 20 + i, WStyle.None);
                w.Bat = true; w.Name = XuefuName; w.MaxDur = float.PositiveInfinity; w.Dur = 1; w.R = F.R * sz; w.Hl = F.Hl * sz; w.VisualScale = sz;
                w.Pos = from + dir * .3f; w.Dir = dir; w.State = WState.Fly; w.Team = A.Team; w.Speed = F.Speed * A.St.Wspd; w.Life = T.MISC.SWORD_RANGE; w.Age = 0;
                w.Dmg = each; w.AtkPow = A.St.Pow; w.Hit.Clear(); w.Reflected = false; w.Passed = false; w.SlowR = false; w.DetourT = 0; w.Aimed = false;
                w.Target = null; w.TgtAct = tgt; w.Smart = tgt != null && A.Lock == tgt; w.Steer = 1;
                w.HomeT = tgt != null ? .9f * F.HomeK * T.MISC.HOME_T_K : 0; w.HasTgtPos = tgt == null; w.TgtPos = aim;
                A.Bats.Add(w);
            }
        }

        void TickXuefu(Actor A, float dt)
        {
            if (A.XuefuCd > 0) A.XuefuCd = MathF.Max(0, A.XuefuCd - dt);
            if (A.XuefuNoHealT > 0) A.XuefuNoHealT = MathF.Max(0, A.XuefuNoHealT - dt);
            for (int i = A.Bats.Count - 1; i >= 0; i--)
            {
                var w = A.Bats[i];
                if (w.State == WState.Fly && Mode == GameMode.Fight) continue;
                if (w.State != WState.Idle) Burst(w.Pos, 0x7a0010, 8, 3, .35f, .5f);      // 被挡/相撞/命中/飞尽: 散成血雾
                Weapons.Remove(w); A.Bats.RemoveAt(i);
            }
        }

        void BatEnd(Weapon w) { if (w.State == WState.Fly) { w.State = WState.Idle; w.Hit.Clear(); } Burst(w.Pos, 0x7a0010, 10, 4, .35f, .5f); }

        /// <summary>同一群蝙蝠: 目标身上的无敌正是蝙蝠命中造成的(没被别的东西刷新过) → 不挡后面的蝙蝠。其他来源的无敌(以身合剑/精防/蝉蜕衣等)照常有效。</summary>
        bool BatPierce(Actor B, Weapon w) => w.Bat && B.BatInvEnd > Time && MathF.Abs(B.BatInvEnd - Time - B.Invuln) < .05f;

        /// <summary>血蝠撞上防御法宝: 普通挡 = 照常耗法力、磨损、破防余势; 精防 = 斩碎(第一只算一次精准防御, 不反震 —— 一群小蝙蝠不能变成一群 22 伤的反震剑)。</summary>
        bool BatGuardHit(Actor B, Weapon w)
        {
            if (!w.Bat) return false;
            var F = FabOf(B); var d = DefObjOf(B); bool perfect = F.Perfect && (B.ShieldT <= WinOf(B) || B.Grace > 0);
            B.NBlock++; if (B.DefKind == DefKind.Qi) B.Def.Qi.Pulse = .2f;
            if (perfect) { if (B.Grace <= 0) ParryOK(B, w.Pos, "精防·斩蝠"); }
            else
            {
                float pk = MathUtil.Clamp(w.Dmg / T.Sword.Dmg, .4f, 6);
                Text(w.Pos, "挡", "clash"); BlockSfx(B); B.Ling -= w.Dmg * F.BlockK * CostK(d.Q);
                BreakThrough(B, w, DefHit(B, d, F.WearN * pk, w.AtkPow), w.Pos);
                if (B.Ling < 0) { B.Ling = 0; ShieldBreak(B); }
            }
            BatEnd(w); return true;
        }

        /// <summary>血蝠咬中: 走正常伤害(护体真气/化雾/境界系数/蝉蜕衣照常), 只是不被同群蝙蝠刚造成的受击无敌挡住。</summary>
        bool BatBodyHit(Actor B, Weapon w)
        {
            if (!w.Bat) return false;
            w.Hit.Add(B);
            float inv = B.Invuln; bool pierce = BatPierce(B, w); if (pierce) B.Invuln = 0;
            bool hurt = HurtActor(B, w.Dmg * RealmDmgK(w.Owner, B) / MathF.Max(.1f, B.St.Pow), w.Pos);
            if (hurt) B.BatInvEnd = Time + B.Invuln; else if (pierce) B.Invuln = MathF.Max(B.Invuln, inv);
            Burst(B.Chest, 0xc4122a, 6, 5, .3f, .4f);
            BatEnd(w); return true;
        }

        // ================= 判书 =================
        public bool PanshuOn(Actor A, Actor B) => A != null && B != null && A.PanshuTgt == B && A.PanshuT > 0 && !B.Dead && !B.Gone;

        /// <summary>对神识范围内一名敌人下判书(蛰伏中不能下)。被标记者此后看得见下判书的人(AI 选目标、玩家 HUD 指向)。</summary>
        public bool StartPanshu(Actor A, Actor tgt)
        {
            var F = FbPanshu;
            if (!A.Loadout.Panshu || A.Dead || A.Gone || A.Stagger > 0 || Mode != GameMode.Fight || Ready > 0) return false;
            if (A.ZhefuT > 0) { if (A.IsPlayer) Events.Hint("蛰伏中下不了判书", 1.5f); return false; }
            if (A.PanshuCd > 0) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "判书冷却 " + MathF.Ceiling(A.PanshuCd) + "秒", "hurt"); A.NoManaT = Time; } return false; }
            if (tgt == null || tgt.Dead || tgt.Gone || tgt.Team == A.Team || tgt.Phantom) { if (A.IsPlayer) Events.Hint("判书需先锁定敌人", 1.5f); return false; }
            if (A.Chest.DistanceTo(tgt.Chest) > SenseRange(A)) { if (A.IsPlayer) Events.Hint("目标在神识之外", 1.5f); return false; }
            if (A.Ling < F.Cost) { NoMana(A); return false; }
            A.Ling -= F.Cost; A.PanshuCd = F.Cd; A.PanshuT = F.Dur; A.PanshuTgt = tgt; A.CastT = MathF.Max(A.CastT, .3f);
            if (tgt.DecoyOf != null) { DispelDecoy(tgt, true); A.PanshuT = 0; A.PanshuTgt = null; return true; }      // 判书落在影子上: 影子散, 判书作废(法力冷却照扣)
            Text(tgt.Chest + new Vec3(0, .6f, 0), "判书", "crit"); Burst(tgt.Chest, 0x6a0a1a, 18, 4, .6f, .9f); Sfx("stun");
            if (A.IsPlayer) Events.Banner("判书", 1);
            if (tgt.IsPlayer) Events.Hint("被下了判书: " + A.Name + " 的方位已现", 2.5f);
            return true;
        }

        // ================= 梯云纵 =================
        /// <summary>dir = +1 上 / −1 下。地面上只能向上(先聚云腾空); 被镇心印/定身时不能用。</summary>
        public bool StartTiyun(Actor A, int dir)
        {
            var F = FbTiyun;
            if (!A.Loadout.Tiyun || A.Dead || A.Gone || A.Stagger > 0 || A.CtlW != null || Mode != GameMode.Fight || Ready > 0 || A.TiyunT > 0) return false;
            if (A.MoveLockT > 0 || A.RootT > 0) { if (A.IsPlayer) MoveLockedText(A); return false; }
            if (A.TiyunCd > 0) return false;
            if (A.Ling < F.Cost) { NoMana(A); return false; }
            if (!A.Fly)
            {
                if (dir < 0 || !A.St.CanFly) return false;
                if (!CloudCast(A)) return false;
            }
            A.Ling -= F.Cost; A.TiyunCd = F.Cd; A.TiyunT = F.Dur; A.TiyunV = (dir < 0 ? -1 : 1) * F.Speed * A.St.Spd; A.Vel.Y = A.TiyunV;
            Text(A.Chest, dir < 0 ? "梯云纵·降" : "梯云纵", "stun"); Sfx("blink"); Burst(A.Pos, 0xcfe8ff, 16, 6, .5f, .6f);
            return true;
        }

        // ================= 护体剑罡 =================
        public bool JiangangReady(Actor A) => A.Loadout.Jiangang && A.JgBrokenT <= 0 && A.JgCd <= 0 && !A.Dead;

        public bool SetJiangang(Actor A, bool on)
        {
            if (!on) { if (A.JgOn) { A.JgOn = false; A.JgCd = FbJg.Cd; A.JgSeen.Clear(); } return true; }
            if (A.JgOn) return true;
            if (!JiangangReady(A) || Mode != GameMode.Fight || Ready > 0) { if (A.IsPlayer && A.JgBrokenT > 0) Events.Hint("剑罡修复中 " + MathF.Ceiling(A.JgBrokenT) + " 秒", 1.5f); return false; }
            if (A.Ling < FbJg.Cost + 2) { NoMana(A); return false; }
            A.Ling -= FbJg.Cost; A.JgOn = true; if (A.JgCap < 0) A.JgCap = FbJg.Cap;
            Text(A.Chest, "护体剑罡", "stun"); Sfx("blink"); Burst(A.Chest, 0xdff4ff, 18, 5, .6f, .7f);
            return true;
        }

        void TickJiangang(Actor A, float dt)
        {
            if (!A.Loadout.Jiangang) { if (A.JgOn) A.JgOn = false; return; }
            var F = FbJg; if (A.JgCap < 0) A.JgCap = F.Cap;
            if (A.JgCd > 0) A.JgCd = MathF.Max(0, A.JgCd - dt);
            if (A.JgPulse > 0) A.JgPulse = MathF.Max(0, A.JgPulse - dt);
            if (A.JgBrokenT > 0) { A.JgBrokenT -= dt; if (A.JgBrokenT <= 0) { A.JgBrokenT = 0; A.JgCap = F.Cap; } return; }
            if (!A.JgOn) { A.JgCap = MathF.Min(F.Cap, A.JgCap + F.Cap * .1f * dt); return; }      // 收着时每秒回 10% 承受量
            if (A.Dead || Mode != GameMode.Fight) { A.JgOn = false; return; }
            A.Ling -= F.Hold * dt;
            if (A.Ling <= 0) { A.Ling = 0; A.JgOn = false; A.JgCd = F.Cd; if (A.IsPlayer) Text(A.Chest, "剑罡散", "hurt"); }
        }

        /// <summary>
        /// 护体剑罡碰撞(在防御法宝之前判): 有形的来袭法宝(飞剑/控水珠/破雾束/金刚杵/拈花指/血蝠)撞上 → 掉 Wear 耐久并被弹开(击落);
        /// 剑气/破雾掌/幽冥刺(没有耐久) → 威力削弱 Cut 后照常飞过(每件只削一次)。每挡一下扣承受量(= 来袭威力)和法力(威力 × BlockK); 承受量打光则剑罡破, 修 Dur 秒。
        /// </summary>
        bool JiangangHit(Weapon w)
        {
            bool any = false;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (!B.JgOn || B.Dead || B.Team == w.Team || B.JgSeen.Contains(w)) continue;
                var F = FbJg; Vec3 c = w.B - w.A; float l2 = c.LengthSq, t = l2 > 1e-8f ? MathUtil.Clamp((B.Chest - w.A).Dot(c) / l2, 0, 1) : 0;
                Vec3 p = w.A + c * t; float R = F.R + w.R; if (p.DistanceSq(B.Chest) >= R * R) continue;
                any = true; B.JgPulse = .2f; B.NBlock++;
                float pw = MathF.Max(0, w.Dmg);
                bool soft = w.Kind == WeaponKind.Wave || IsYouming(w);
                if (soft)
                {
                    B.JgSeen.Add(w); float cut = pw * F.Cut; w.Dmg = pw - cut; pw = cut;
                    Text(w.Pos, "剑罡 -" + MathF.Round(cut), "clash");
                }
                else
                {
                    if (!float.IsInfinity(w.MaxDur)) HitDur(w, F.Wear, B.St.Pow);
                    Text(w.Pos, "剑罡", "clash"); Sfx("clash"); Burst(w.Pos, 0xdff4ff, 10, 7, .35f, .45f);
                    if (w.Bat) BatEnd(w); else KnockDown(w);
                }
                B.Ling -= pw * F.BlockK; B.JgCap -= pw;
                if (B.Ling < 0) { B.Ling = 0; B.JgOn = false; B.JgCd = F.Cd; }
                if (B.JgCap <= 0) { B.JgCap = 0; B.JgOn = false; B.JgBrokenT = F.Dur; B.JgSeen.Clear(); Text(B.Chest, "剑罡破", "hurt"); Sfx("shatter"); Burst(B.Chest, 0xdff4ff, 26, 9, .6f, .7f); if (B.IsPlayer) DoShake(.4f); }
                if (w.State != WState.Fly) return true;
            }
            return any;
        }

        // ================= 蝉蜕衣 =================
        /// <summary>一下要打掉 ≥ Trig×最大气血(扣过护体真气、化雾之后)时: 衣服代受(这一下作废), 人向后滑开 Dist 米, Inv 秒无敌; 衣服修 Dur 秒; 听雨诀蓄势清零。汲血(血线)不经过这里, 挡不住。</summary>
        float ChantuiDamage(Actor B, float dmg, Vec3 from)
        {
            if (dmg <= 0 || !B.Loadout.Chantui || B.ChantuiT > 0 || B.Dead || B.Invuln > 0) return dmg;
            float eff = dmg * (B.MFog ? .65f : 1f) - MathF.Max(0, B.Qi);
            if (eff < B.MaxHp * FbChantui.Trig) return dmg;
            var F = FbChantui;
            Vec3 d = B.Pos - from; d.Y = 0; if (d.LengthSq < 1e-4f) d = FacingOf(B) * -1; d = d.Normalized();
            B.Kb = d * (F.Dist * 8);      // Kb 每秒衰减 e^-8: 总位移 ≈ Kb/8 = Dist 米
            B.Invuln = MathF.Max(B.Invuln, F.Inv); B.ChantuiT = F.Dur; B.FyStill = 0; B.FyArmed = 0; B.FyArmedT = 0;
            Text(B.Chest, "金蝉脱壳", "stun"); Sfx("shatter"); Burst(B.Chest, 0x2a1418, 26, 4, .9f, 1.2f);
            if (B.IsPlayer) { DoShake(.3f); Events.Hint("蝉蜕衣代受一击 · 修复 " + (int)F.Dur + " 秒", 2f); }
            return 0;
        }

        // ================= 匿众纱 =================
        /// <summary>放出 Count 个影子(左右各 Dist 米), 持续 Dur 秒; 影子与本人同名同样子, 能被锁定, 一碰就散; 本人一出手影子全散。</summary>
        public bool StartNizhong(Actor A)
        {
            var F = FbNizhong;
            if (!A.Loadout.Nizhong || A.Dead || A.Gone || A.DecoyOf != null || A.Phantom || A.NizhongT > 0 || Mode != GameMode.Fight || Ready > 0) return false;
            if (A.NizhongCd > 0) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "匿众纱冷却 " + MathF.Ceiling(A.NizhongCd) + "秒", "hurt"); A.NoManaT = Time; } return false; }
            if (A.Ling < F.Cost) { NoMana(A); return false; }
            A.Ling -= F.Cost; A.NizhongCd = F.Cd; A.NizhongT = F.Dur; NzSnap(A);
            int n = Math.Max(1, (int)F.Count);
            for (int i = 0; i < n; i++) SpawnDecoy(A, i);
            Sfx("blink"); Burst(A.Chest, 0x4a3a40, 24, 4, .9f, 1f);
            if (A.IsPlayer) Events.Banner("匿众纱", 1);
            return true;
        }

        Vec3 DecoySlot(Actor A, int i)
        {
            Vec3 fwd = FacingOf(A), side = new Vec3(fwd.Z, 0, -fwd.X); float s = (i % 2 == 0 ? 1 : -1) * FbNizhong.Dist * (1 + i / 2);
            return A.Pos + side * s;
        }

        Actor SpawnDecoy(Actor A, int i)
        {
            Vec3 p = DecoySlot(A, i);
            var spec = new ActorSpec
            {
                Kind = DecoyKind, Name = A.Name, Look = A.Tag, Team = A.Team, Realm = A.Realm, Stage = A.Stage, Evil = A.Evil, Fly = A.Fly, HbR = A.HbR, X = p.X, Y = A.Fly ? A.Pos.Y : FloorAt(p.X, p.Z), Z = p.Z,
                Loadout = Gear.Empty(),
                Ai = new AiState { Skill = .7f, Sense = true, CanFly = true, Want = 1, AtkMin = 99, AtkMax = 99, WaveP = 0, BeamP = 0, PalmP = 0, DefP = 0, YudengP = 0 },
            };
            var d = SpawnUnit(spec);
            d.DecoyOf = A; d.DecoySide = i; d.Sect = A.Sect; d.Yaw = A.Yaw; d.Def.Shield.Name = A.Def.Shield.Name;
            DecoyMirror(A, d);
            A.Decoys.Add(d);
            Burst(d.Chest, 0x4a3a40, 18, 3, .8f, .9f);
            return d;
        }

        static void DecoyMirror(Actor A, Actor d)
        {
            d.MaxHp = A.MaxHp; d.Hp = MathF.Max(1, A.Hp); d.MaxQi = A.MaxQi; d.Qi = A.Qi; d.MaxLing = A.MaxLing; d.Ling = A.Ling; d.Yaw = A.Yaw;
            if (A.Fly && !d.Fly) { d.Fly = true; d.OnGround = false; } else if (!A.Fly && d.Fly) d.Fly = false;
            d.ShieldUp = false;
        }

        /// <summary>影子散去(被碰到 / 主人出手 / 到时 / 主人倒下)。</summary>
        public void DispelDecoy(Actor d, bool touched)
        {
            if (d == null || d.DecoyOf == null || _nfRemove.Contains(d)) return;
            d.Dead = true; d.Gone = true; d.Hp = 0;
            if (touched) { Text(d.Chest, "影散", "stun"); Sfx("swish"); }
            Burst(d.Chest, 0x4a3a40, touched ? 26 : 14, touched ? 6 : 3, .9f, .8f);
            _nfRemove.Add(d); d.DecoyOf.Decoys.Remove(d);
        }

        void DispelAllDecoys(Actor A, bool touched) { foreach (var d in A.Decoys.ToArray()) DispelDecoy(d, touched); A.Decoys.Clear(); A.NizhongT = 0; }

        /// <summary>影子挨任何伤害都直接散(不扣主人的血, 不计击杀)。</summary>
        float DecoyDamage(Actor B, float dmg)
        {
            if (B.DecoyOf == null || dmg <= 0) return dmg;
            DispelDecoy(B, true); return 0;
        }

        void NzSnap(Actor A) { A._nzSword = A.SwordCd; A._nzBeam = A.BeamCd; A._nzWave = A.WaveCd; A._nzPalm = A.PalmCd; A._nzMelee = A.MeleeCd; A._nzYou = A.YoumingCd; A._nzBlood = A.BloodCd; A._nzBat = A.XuefuCd; }
        static bool NzUp(float now, float prev) => now > prev + 1e-4f;

        /// <summary>本人这一帧出手了吗: 任一攻击冷却被重新拉起、开始蓄幽冥刺、御剑、以身合剑撞人、汲血。</summary>
        bool NzAttacked(Actor A)
            => NzUp(A.SwordCd, A._nzSword) || NzUp(A.BeamCd, A._nzBeam) || NzUp(A.WaveCd, A._nzWave) || NzUp(A.PalmCd, A._nzPalm) || NzUp(A.MeleeCd, A._nzMelee)
            || NzUp(A.YoumingCd, A._nzYou) || NzUp(A.BloodCd, A._nzBlood) || NzUp(A.XuefuCd, A._nzBat) || A.YoumingSt != 0 || A.CtlW != null || A.MergeT > 0 || A.BloodT > 0 || A.SkillChargeHeld;

        void TickNizhong(Actor A, float dt)
        {
            if (A.NizhongCd > 0) A.NizhongCd = MathF.Max(0, A.NizhongCd - dt);
            if (A.Decoys.Count == 0) { A.NizhongT = 0; return; }
            A.NizhongT -= dt;
            if (A.Dead || A.Gone || Mode != GameMode.Fight || A.NizhongT <= 0) { DispelAllDecoys(A, false); return; }
            if (NzAttacked(A)) { DispelAllDecoys(A, false); if (A.IsPlayer) Text(A.Chest, "出手·影散", "stun"); return; }
            NzSnap(A);
            for (int i = A.Decoys.Count - 1; i >= 0; i--)
            {
                var d = A.Decoys[i];
                if (!Actors.Contains(d)) { A.Decoys.RemoveAt(i); continue; }
                if (d.Dead) { DispelDecoy(d, true); continue; }
                DecoyMirror(A, d);
                Vec3 slot = DecoySlot(A, d.DecoySide);
                if (d.Pos.DistanceSq(slot) > 3f * 3f) { d.Pos = slot; if (!d.Fly) d.Pos.Y = FloorAt(slot.X, slot.Z); UpdateBoxes(d); }      // 跟丢了(撞墙/地形): 直接贴回去
            }
        }
    }

    public static partial class AiBrain
    {
        /// <summary>新法宝 AI(与玩家同一套 Start* 函数): 影子完全接管; 其余只在带了对应法宝时出手, 之后照常走原 AI(返回 false)。</summary>
        static bool AiNewFabao(Actor A, float dt, IWorldView w, IActorActions act, ref InputFrame fr)
        {
            var S = w as Sim; if (S == null) return false;
            if (A.DecoyOf != null) { DecoyThink(A, S, ref fr); return true; }
            var L = A.Loadout; if (!(L.Xuefu || L.Panshu || L.Tiyun || L.Jiangang || L.Nizhong)) return false;
            var ai = A.Ai; var rng = w.Rng; var T2 = A.Target; float sk = ai.Skill;
            bool tOk = T2 != null && !T2.Dead && !T2.Gone && !T2.Phantom; float dT = tOk ? A.Chest.DistanceTo(T2.Chest) : 999;

            // —— 血蝠契: 气血充足、不在汲血、目标 35 米内、目标没开剑罡 → 献祭; 目标举着防御/带随身剑时多分化(散开绕盾), 否则少而大 ——
            // 连招: 汲血快好了(冷却 ≤4 秒)时, 法力要够献祭之后紧接一次汲血, 把血吸回来
            bool batCombo = !(A.Evil && L.Blood) || A.BloodCd > 4 || A.Ling > S.T.FABAO["xuefu"].Cost + Sim.BloodCost + 2;
            if (L.Xuefu && tOk && batCombo && A.XuefuCd <= 0 && A.BloodT <= 0 && A.Stagger <= 0 && A.CtlW == null && !T2.JgOn && !T2.ShieldUp && dT < 30 && A.Hp > A.MaxHp * .7f && S.XuefuPayable(A) > 0 && A.Ling > S.T.FABAO["xuefu"].Cost + 8)
            {
                A.NfAiBatT -= dt;
                if (A.NfAiBatT <= 0)
                {
                    A.NfAiBatT = .8f;
                    if (rng.Next() < .25f + .25f * sk)
                    {
                        S.SetXuefuCount(A, T2.CastT > 0 || T2.Stagger > 0 || T2.Bind > 0 ? 2 + rng.Int(2) : 4 + rng.Int(3));      // 对方正出手/被定住: 少而大; 否则中等散开
                        if (S.StartXuefu(A, T2, T2.Chest)) fr.Sword = true;
                    }
                }
            }
            // —— 判书: 幽冥刺在蓄/已悬浮(或快好了)、目标在神识内且血量高 → 先下判书, 法力要留够把幽冥刺蓄完 ——
            // (还没起蓄时只要留够一发幽冥刺的本钱, 不再多要幽冥刺 AI 起蓄那 12% 余量: 否则判书的门槛比幽冥刺高, 法力一到就先被幽冥刺吃掉, 判书几乎出不了手。2026-12-06)
            float panNeed = S.T.FABAO["panshu"].Cost + (A.YoumingSt == 2 ? 0 : A.MaxLing * Sim.YoumingCostK);
            if (L.Panshu && L.Youming && tOk && A.PanshuCd <= 0 && A.PanshuT <= 0 && (A.YoumingSt != 0 || A.YoumingCd <= 2) && A.ZhefuT <= 0 && A.Stagger <= 0
                && T2.Hp >= T2.MaxHp * .4f && dT <= S.SenseRange(A) && A.Ling >= panNeed)
            {
                A.NfAiPanT -= dt;
                if (A.NfAiPanT <= 0) { A.NfAiPanT = .7f; if (rng.Next() < .5f + .3f * sk) S.StartPanshu(A, T2); }
            }
            // —— 匿众纱: 有来袭法宝或被两人以上盯着时放; 放完 1.5 秒内不主动出手(出手影子就散) ——
            if (L.Nizhong && A.NizhongCd <= 0 && A.NizhongT <= 0 && A.YoumingSt == 0 && tOk && dT < 45 && A.Ling > S.T.FABAO["nizhong"].Cost + A.MaxLing * .2f)
            {
                A.NfAiNzT -= dt;
                if (A.NfAiNzT <= 0)
                {
                    A.NfAiNzT = .5f; int focus = 0; bool inc = false;
                    for (int i = 0; i < w.Actors.Count; i++) { var B = w.Actors[i]; if (!B.Dead && !B.Gone && B.Team != A.Team && B.Target == A) focus++; }
                    for (int i = 0; i < A.NThr && i < A.Threats.Count; i++) if (!A.Threats[i].Blind && A.Threats[i].Eta < 1.2f) { inc = true; break; }
                    if ((inc || focus >= 2) && rng.Next() < .4f + .4f * sk && S.StartNizhong(A)) ai.AtkT = MathF.Max(ai.AtkT, 1.5f);
                }
            }
            if (A.NizhongT > 0 && A.Decoys.Count > 0) { ai.AtkT = MathF.Max(ai.AtkT, .2f); ai.BurstN = 0; }
            // —— 护体剑罡: 有来袭法宝且法力够 → 开; 1.5 秒没来袭或法力 < 20% → 收 ——
            if (L.Jiangang)
            {
                bool inc = false; for (int i = 0; i < A.NThr && i < A.Threats.Count; i++) if (!A.Threats[i].Blind && A.Threats[i].Eta < .9f) { inc = true; break; }
                if (inc) A.NfAiJgQuietT = 0; else A.NfAiJgQuietT += dt;
                if (A.JgOn && (A.NfAiJgQuietT > 1.5f || A.Ling < A.MaxLing * .2f)) S.SetJiangang(A, false);
                else if (!A.JgOn && inc && A.Ling > A.MaxLing * .35f && S.JiangangReady(A))
                {
                    A.NfAiJgT -= dt; if (A.NfAiJgT <= 0) { A.NfAiJgT = .25f; if (rng.Next() < .3f + .6f * sk) S.SetJiangang(A, true); }
                }
            }
            // —— 梯云纵: 来袭法宝快到且没举盾 → 上下闪开; 目标在上下 10 米外 → 追高/追低 ——
            if (L.Tiyun && A.TiyunCd <= 0 && A.TiyunT <= 0 && A.MoveLockT <= 0 && A.RootT <= 0 && A.Stagger <= 0 && A.Ling > S.T.FABAO["tiyun"].Cost + 10)
            {
                A.NfAiTiyunT -= dt;
                if (A.NfAiTiyunT <= 0)
                {
                    A.NfAiTiyunT = .2f; Threat th = null;
                    for (int i = 0; i < A.NThr && i < A.Threats.Count; i++) { var t = A.Threats[i]; if (!t.Blind && t.Eta < .45f && t.Eta > .05f) { th = t; break; } }
                    float ground = A.Pos.Y - w.Env.TerrainH(A.Pos.X, A.Pos.Z);
                    if (th != null && !A.ShieldUp && !A.JgOn && rng.Next() < .25f + .4f * sk) { int dir = A.Fly && ground > 12 && rng.Next() < .5f ? -1 : 1; S.StartTiyun(A, dir); }
                    else if (tOk && A.Fly && MathF.Abs(T2.Pos.Y - A.Pos.Y) > 10 && rng.Next() < .25f) S.StartTiyun(A, T2.Pos.Y > A.Pos.Y ? 1 : -1);
                }
            }
            return false;
        }

        /// <summary>影子: 跟着主人的走位(左右各 Dist 米), 不出手、不格挡、不躲。</summary>
        static void DecoyThink(Actor A, Sim S, ref InputFrame fr)
        {
            var M = A.DecoyOf; A.ShieldUp = false; A.WantLand = false;
            Vec3 fwd = new Vec3(MathF.Sin(M.Yaw), 0, MathF.Cos(M.Yaw)), side = new Vec3(fwd.Z, 0, -fwd.X);
            float s = (A.DecoySide % 2 == 0 ? 1 : -1) * S.T.FABAO["nizhong"].Dist * (1 + A.DecoySide / 2);
            Vec3 slot = M.Pos + side * s;
            float sp = MathF.Max(1, S.T.MISC.BASE_RUN * M.St.Spd * (M.Dashing ? 1.7f : 1));
            Vec3 mv = M.Vel / sp + (slot - A.Pos) * .6f; if (!A.Fly) mv.Y = 0;
            if (mv.LengthSq > 1) mv = mv.Normalized();
            A.Yaw = M.Yaw; A.Mv = mv; A.WantDash = M.Dashing;
            fr.Move = mv; fr.Dash = M.Dashing; fr.WantLand = false; fr.Yaw = M.Yaw;
        }
    }
}
