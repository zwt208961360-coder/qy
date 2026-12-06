using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 武道数值(玄岳 / 修罗场, Sim.Wudao.cs)。静态字段, 测试与离线测量可直接改。设定与取值理由见 Docs/DESIGN_武道.md。
    /// 「法力条就是真气」: 武者的法力(Ling)即真气; 凡是按比例算的(罡气、燃血、传功)都按「最大气血的几成 ↔ 最大真气的几成」换算, 各境界一致。
    /// </summary>
    public static class WudaoTune
    {
        // ---- 拳 ----
        /// <summary>武者近身的拳: 伤害系数(同青云随身剑近身斩 1.5, 武者以拳为本)。</summary>
        public static float FistMeleeK = 1.5f;
        // ---- 抱元功(玄岳主修) ----
        /// <summary>每层真气上限 +12% / 每层回气 +10% / 拳架精防窗口倍率(借力卸力) / 借力一次耗真气 / 借回去的法宝保留原威力的比例。</summary>
        public static float BaoyuanLing = .12f, BaoyuanRegen = .1f, JieliWin = 1.8f, JieliCost = 6, JieliK = .8f;
        // ---- 沸血经(修罗场主修) ----
        /// <summary>真气上限倍率(总量小) / 以伤换伤: 拳与拳罡伤害 ×(1 + RageDmg × 已损气血比例) / 回气 ×(1 + RageRegen × 已损气血比例)。</summary>
        public static float FeixueLing = .8f, RageDmg = .5f, RageRegen = 2f;
        // ---- 护体罡气(玄岳) ----
        /// <summary>挡下最大气血 1% 的伤害耗最大真气 GangK%(转护体真气是 1.2%) / 开着每秒耗最大真气的比例 / 开着时回气倍率 / 真气低于这一成自动散 / 关掉后再开的冷却。</summary>
        public static float GangK = .9f, GangHold = .015f, GangRegen = .5f, GangMin = .05f, GangCd = 1f;
        // ---- 点穴封脉(玄岳) ----
        /// <summary>够得着的距离(到对方身体表面) / 封脉秒数 / 点中伤害(× 施术者 pow ÷ 目标 pow × 境界倍率) / 点中的硬直。耗真气与冷却在 FABAO.dianxue。</summary>
        public static float DxReach = 3.2f, DxSeal = 3f, DxDmg = 6f, DxStagger = .3f;
        // ---- 传功疗伤(玄岳) ----
        /// <summary>够得着的队友距离 / 耗自己最大真气的比例 / 回队友最大气血的比例 / 回队友最大真气的比例。</summary>
        public static float CgReach = 5f, CgCost = .3f, CgHeal = .22f, CgLing = .15f;
        // ---- 内伤(修罗场: 沸血经者的拳打实了) ----
        /// <summary>持续秒数 / 回气倍率 / 法宝与神通冷却变慢(冷却每秒多加这么多秒)。</summary>
        public static float NeishangT = 4f, NeishangRegen = .5f, NeishangCd = .5f;
        // ---- 燃血(修罗场) ----
        /// <summary>烧掉最大气血的比例 / 换回最大真气的比例 / 烧完至少还剩的气血比例。冷却在 FABAO.ranxue。</summary>
        public static float RxPay = .12f, RxGain = .3f, RxKeep = .25f;
        // ---- 催功 · 走火入魔(修罗场) ----
        /// <summary>催功秒数 / 拳与拳罡伤害倍率 / 拳与拳罡冷却加速倍率 / 拳罡耗真气倍率 / 走火入魔秒数(回气停摆) / 走火时每秒倒流最大真气的比例。耗真气与冷却在 FABAO.cuigong。</summary>
        public static float CuiT = 6f, CuiDmg = 1.35f, CuiSpd = 1.6f, CuiQuan = .5f, ZouhuoT = 4f, ZouhuoDrain = .04f;
    }

    public partial class Loadout
    {
        /// <summary>武道(Sim.Wudao.cs): 拳罡(攻击位) / 护体罡气(防御位) / 点穴(神通) / 传功(不占位) / 燃血(不占位) / 催功(神通)。</summary>
        public bool Quan, Gang, Dianxue, Chuangong, Ranxue, Cuigong;
    }

    public partial class Actor
    {
        // ---- 武道(只由 Sim.Wudao.cs 读写) ----
        /// <summary>修了武道心法(抱元功 / 沸血经; CalcStats 时刷新), 用来让无关的人走快路。</summary>
        public bool WdArt;
        public bool GangOn; public float GangCd;
        public float QuanCd, DxCd, CgCd, RxCd, CuiCd;
        /// <summary>被点穴封脉 / 内伤 / 催功中 / 走火入魔 的剩余秒数。</summary>
        public float VeinT, NeishangT, CuiT, ZouhuoT;
        public float WdFxT;
        public readonly List<Weapon> Fists = new List<Weapon>();
    }

    public partial class AiState
    {
        /// <summary>武道 AI: 已按武者调过想保持的距离 / 决策节流 / 罡气: 安全了多久。</summary>
        public bool WdInit; public float WdChk, WdCalmT;
    }

    public partial class Tuning
    {
        /// <summary>武道的法宝表项(名字 / 说明 / 耗真气 / 冷却; 拳罡另有伤害、飞行)。构造函数末尾调用。</summary>
        void AddWudao()
        {
            GONGFA["xuanyue"] = new GongfaDef
            {
                Id = "xuanyue", Name = "抱元功", Kind = "主修·内功(玄岳)", Desc = "真气总量大、回得稳；拳架借力卸力", Hp = new Coef(.06f, .06f), Sword = new Coef(.05f, .05f),
                Note = "每层真气上限 +12%、回气 +10%、气血 +6%、拳 +5%。拳架精准防御的时机放宽到 1.8 倍；精防有形法宝时耗 6 真气把它原样打回(借力，威力八成)，精防剑气/掌风时把它卸散(卸力)",
                Perf = "精防·借力卸力",
            };
            GONGFA["xiuluo"] = new GongfaDef
            {
                Id = "xiuluo", Name = "沸血经", Kind = "主修·内功(修罗场)", Desc = "真气总量小、出手重；越伤越凶；拳打实了留内伤", Hp = new Coef(.06f, .06f), Sword = new Coef(.15f, .1f),
                Note = "真气上限 ×0.8；拳与拳罡威力 +15%(每层再 +10%)。以伤换伤：已损气血每一成，拳与拳罡 +5%、回气 +20%。拳打实了留内伤 4 秒：对方回气减半、法宝与神通冷却变慢",
            };
            FABAO["quan"] = new FabaoDef { Name = "拳罡", Tag = "武者的攻击法宝位: 拳上带罡隔空打出, 射程 26 米, 无形不损; 可被格挡、斩落、借力打回", Cost = 7, Dmg = 14, Speed = 44, Cd = .7f, Hl = .35f, R = .5f, Home = .5f, Dist = 26 };
            FABAO["gang"] = new FabaoDef { Name = "护体罡气", Tag = "开关: 挨打先掉真气不掉气血(1% 气血 ≈ 0.9% 真气); 开着每秒耗 1.5% 真气、回气减半; 真气见底自散", Cd = 1 };
            FABAO["dianxue"] = new FabaoDef { Name = "点穴", Tag = "贴身(3.2 米)点中: 封脉 3 秒, 对方发不出攻击法宝和妙诀/掌诀/剑气/拳罡; 被拳架/盾正面挡住则落空", Cost = 14, Cd = 9 };
            FABAO["chuangong"] = new FabaoDef { Name = "传功", Tag = "把真气渡给 5 米内最伤的队友: 耗自己 30% 真气, 回他 22% 气血、15% 真气", Cd = 15 };
            FABAO["ranxue"] = new FabaoDef { Name = "燃血", Tag = "烧掉 12% 气血, 换回 30% 真气(至少留 25% 气血)", Cd = 12 };
            FABAO["cuigong"] = new FabaoDef { Name = "催功", Tag = "强行催功 6 秒: 拳与拳罡威力 ×1.35、出手更快、拳罡省一半真气; 之后走火入魔 4 秒: 回气停摆、真气倒流", Cost = 15, Cd = 22 };
        }
    }

    /// <summary>
    /// 武道两派的招式与心法(玄岳 / 修罗场)。玩家与 AI 同一套函数; 不带这些件、不修这两门心法的人所有分支都不进入。
    /// 挂钩: CalcStats(WudaoStats) / 回气(WudaoLingK) / HookTick / HookIncomingDamage(罡气) / HookGuardHit(借力卸力) / 近身拳命中(WudaoMeleeHit 内伤) /
    /// FireSword(武者无飞行法宝时改打拳罡) / WinOf(拳架精防窗口) / ResetActor。
    /// </summary>
    public partial class Sim
    {
        public const string QuanName = "拳罡";
        /// <summary>武道的按键动作(KeyBindTable 的 id)。画面层(Control.cs)单机时逐个查按下没有, 调 KeyWudao。</summary>
        public static readonly string[] WudaoKeys = { "gang", "dianxue", "chuangong", "ranxue", "cuigong" };
        public void KeyWudao(Actor P, string act)
        {
            if (P == null) return;
            switch (act)
            {
                case "gang": KeyGang(P); break;
                case "dianxue": KeyDianxue(P); break;
                case "chuangong": KeyChuangong(P); break;
                case "ranxue": KeyRanxue(P); break;
                case "cuigong": KeyCuigong(P); break;
            }
        }
        FabaoDef FbQuan => T.FABAO["quan"];

        static int GfLv(Actor A, string id) { if (A.Gongfa == null) return 0; for (int i = 0; i < A.Gongfa.Count; i++) if (A.Gongfa[i].Id == id) return A.Gongfa[i].Lv; return 0; }

        /// <summary>以伤换伤 × 催功: 拳与拳罡的威力倍率(沸血经者越伤越凶; 催功中再乘)。</summary>
        public static float FistRageK(Actor A)
        {
            float k = 1;
            if (A.WdArt && GfLv(A, "xiuluo") > 0) k *= 1 + WudaoTune.RageDmg * MathUtil.Clamp(1 - A.Hp / MathF.Max(1, A.MaxHp), 0, 1);
            if (A.CuiT > 0) k *= WudaoTune.CuiDmg;
            return k;
        }

        /// <summary>近身拳的门派系数(MeleeSectK 调用): 武者 FistMeleeK × 以伤换伤 × 催功; 不是武者返回 0(交回原规则)。</summary>
        public static float WudaoMeleeK(Actor A) => Sects.IsWudao(A.Sect) ? WudaoTune.FistMeleeK * FistRageK(A) : 0;

        /// <summary>CalcStats 末尾: 抱元功真气上限 +12%/层; 沸血经真气上限 ×0.8。</summary>
        void WudaoStats(Actor A)
        {
            int by = GfLv(A, "xuanyue"), fx = GfLv(A, "xiuluo");
            A.WdArt = by > 0 || fx > 0; if (!A.WdArt) return;
            if (by > 0) A.MaxLing *= 1 + WudaoTune.BaoyuanLing * by;
            if (fx > 0) A.MaxLing *= WudaoTune.FeixueLing;
        }

        /// <summary>回气倍率(UpdateActorCommon 的回法力一行乘上): 抱元功 / 以伤换伤 / 罡气开着 / 内伤 / 走火入魔(停摆)。</summary>
        public float WudaoLingK(Actor A)
        {
            if (!A.WdArt && A.NeishangT <= 0 && A.ZouhuoT <= 0 && !A.GangOn) return 1;
            if (A.ZouhuoT > 0) return 0;
            float k = 1; int by = GfLv(A, "xuanyue");
            if (by > 0) k *= 1 + WudaoTune.BaoyuanRegen * by;
            if (GfLv(A, "xiuluo") > 0) k *= 1 + WudaoTune.RageRegen * MathUtil.Clamp(1 - A.Hp / MathF.Max(1, A.MaxHp), 0, 1);
            if (A.GangOn) k *= WudaoTune.GangRegen;
            if (A.NeishangT > 0) k *= WudaoTune.NeishangRegen;
            return k;
        }

        /// <summary>修了抱元功(拳架能借力卸力)。AI 估精防窗口也用它。</summary>
        public static bool WudaoJieli(Actor A) => A.WdArt && GfLv(A, "xuanyue") > 0;
        /// <summary>拳架精防窗口倍率(WinOf / WinOfK): 抱元功者的拳架 ×JieliWin。</summary>
        public float WudaoWinK(Actor A, DefKind kind) => kind == DefKind.Sword && WudaoJieli(A) ? WudaoTune.JieliWin : 1;

        void ResetWudao(Actor A)
        {
            A.GangOn = false; A.GangCd = 0; A.QuanCd = A.DxCd = A.CgCd = A.RxCd = A.CuiCd = 0; A.VeinT = A.NeishangT = A.CuiT = A.ZouhuoT = 0;
            for (int i = A.Fists.Count - 1; i >= 0; i--) Weapons.Remove(A.Fists[i]); A.Fists.Clear();
        }

        bool WdCanAct(Actor P) => P != null && !P.Dead && !P.Gone && Mode == GameMode.Fight && Ready <= 0;
        void WdCdText(Actor P, string name, float cd) { if (P.IsPlayer && Time - P.NoManaT > 1) { Text(P.Chest, name + "冷却 " + MathF.Ceiling(cd) + "秒", "hurt"); P.NoManaT = Time; } }

        // ======================= 拳罡(外放) =======================
        /// <summary>
        /// 拳罡: 拳上带罡隔空打出。武者没有飞行法宝, FireSword(非妙诀)改走这里, 所以 AI 的通用出手、皇城攻城、掩护拦截都会用它。
        /// 每次新生成一件无形的飞行物(不损耗), 离开飞行就消散(同血蝠)。被封脉时打不出。AI 不朝射程外的目标白放。
        /// </summary>
        public bool FireQuan(Actor A, Vec3? point, Actor tgt, Weapon intercept = null)
        {
            var F = FbQuan;
            if (!A.Loadout.Quan || A.Dead || A.Gone || A.Stagger > 0 || A.CtlW != null || A.QuanCd > 0) return false;
            if (A.VeinT > 0) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "经脉被封", "hurt"); A.NoManaT = Time; } return false; }
            Vec3 aim = intercept != null ? intercept.Pos : point ?? (tgt != null ? tgt.Chest : A.Chest + FacingOf(A) * 10);
            if (!A.IsPlayer && aim.DistanceTo(A.Chest) > F.Dist + 2) return false;      // AI: 够不着不打(省真气)
            float cost = F.Cost * (A.CuiT > 0 ? WudaoTune.CuiQuan : 1);
            if (A.Ling < cost) { NoMana(A); return false; }
            A.Ling -= cost; A.QuanCd = F.Cd; A.CastT = MathF.Max(A.CastT, .25f);
            Vec3 from = A.Chest + FacingOf(A) * .6f, dir = aim - from; if (dir.LengthSq < 1e-4f) dir = FacingOf(A); dir = dir.Normalized(); from = A.Chest + dir * .7f;
            var w = NewWeapon(A, WeaponKind.Sword, 40 + A.Fists.Count, WStyle.None);
            w.Name = QuanName; w.MaxDur = float.PositiveInfinity; w.Dur = 1; w.R = F.R; w.Hl = F.Hl; w.VisualScale = A.CuiT > 0 ? 1.3f : 1;
            w.Pos = from; w.Dir = dir; w.State = WState.Fly; w.Team = A.Team; w.Speed = F.Speed * A.St.Wspd; w.Life = F.Dist; w.Age = 0;
            w.Dmg = F.Dmg * A.St.Pow * A.St.SwordK * FistRageK(A); w.AtkPow = A.St.Pow * A.St.SwordK; w.Hit.Clear(); w.Reflected = false; w.Passed = false; w.SlowR = false; w.DetourT = 0; w.Aimed = false;
            w.Target = intercept; w.TgtAct = intercept != null ? null : tgt; w.Smart = intercept == null && tgt != null && A.Lock == tgt; w.Steer = 1;
            w.HomeT = intercept != null || tgt != null ? .4f * F.HomeK * T.MISC.HOME_T_K : 0; w.HasTgtPos = point.HasValue; if (point.HasValue) w.TgtPos = point.Value;
            A.Fists.Add(w);
            Sfx("wave"); Burst(from, A.Sect == "xiuluo" ? 0xff8a30 : 0xffe2a0, 10, 6, .3f, .5f);
            return true;
        }

        void TickFists(Actor A)
        {
            for (int i = A.Fists.Count - 1; i >= 0; i--)
            {
                var w = A.Fists[i];
                if (w.State == WState.Fly && Mode == GameMode.Fight) continue;
                if (w.State != WState.Idle) Burst(w.Pos, 0xffd090, 6, 3, .25f, .4f);      // 打中 / 被挡 / 相撞 / 飞尽: 罡劲散开
                Weapons.Remove(w); A.Fists.RemoveAt(i);
            }
        }

        // ======================= 护体罡气 =======================
        public bool SetGang(Actor A, bool on)
        {
            if (on == A.GangOn) return true;
            if (on)
            {
                if (!A.Loadout.Gang || !WdCanAct(A)) return false;
                if (A.GangCd > 0) { WdCdText(A, "罡气", A.GangCd); return false; }
                if (A.Ling < A.MaxLing * WudaoTune.GangMin * 2) { NoMana(A); return false; }
                A.GangOn = true; Text(A.Chest, "罡气", "qi"); Burst(A.Chest, 0xffe2a0, 22, 5, .5f, .8f); Sfx("jade");
                if (A.IsPlayer) Events.Banner("护体罡气", 1);
            }
            else { A.GangOn = false; A.GangCd = FbGangCd; }
            return true;
        }
        float FbGangCd => T.FABAO.TryGetValue("gang", out var f) && f.Cd > 0 ? f.Cd : WudaoTune.GangCd;
        public void KeyGang(Actor P) { if (Mode != GameMode.Fight || P.Dead) return; if (!P.Loadout.Gang) { Text(P.Chest, "未修护体罡气", "hurt"); return; } SetGang(P, !P.GangOn); }

        /// <summary>伤害挂钩: 罡气开着 → 伤害先由真气来扛(按「气血的几成 ↔ 真气的几成」换算); 真气不够扛的部分照常落下, 罡气散。</summary>
        float WudaoDamage(Actor B, float dmg, Vec3 from)
        {
            if (!B.GangOn || dmg <= 0) return dmg;
            float need = dmg / MathF.Max(1, B.MaxHp) * B.MaxLing * WudaoTune.GangK;
            if (B.Ling >= need)
            {
                B.Ling -= need; B.Invuln = MathF.Max(B.Invuln, B.IsPlayer ? .5f : .35f);      // 罡气挡实一下也有短暂的受击间隔(同护体真气)
                Text(B.Chest, "罡", "qi"); Burst(B.Chest, 0xffe2a0, 8, 5, .3f, .5f); Sfx("ting");
                if (B.Ling < B.MaxLing * WudaoTune.GangMin) { SetGang(B, false); Text(B.Chest + new Vec3(0, .3f, 0), "罡气散", "stun"); }
                return 0;
            }
            float frac = need > 0 ? B.Ling / need : 0; B.Ling = 0; SetGang(B, false);
            Text(B.Chest, "罡气破", "stun"); Sfx("shatter"); Burst(B.Chest, 0xffe2a0, 18, 8, .5f, .6f);
            return dmg * (1 - frac);
        }

        // ======================= 借力卸力(抱元功的拳架精防) =======================
        /// <summary>抱元功者用拳架精准防御: 有形法宝原样打回(威力 JieliK, 耗 JieliCost 真气), 剑气/掌风之类卸散(不破拳架)。真气不够就走普通精防。</summary>
        bool WudaoGuardHit(Actor B, Weapon w)
        {
            if (!B.WdArt || B.DefKind != DefKind.Sword || GfLv(B, "xuanyue") <= 0 || B.Ling < WudaoTune.JieliCost) return false;
            var F = FabOf(B); bool perfect = F.Perfect && (B.ShieldT <= WinOf(B) || B.Grace > 0);
            if (!perfect) return false;
            B.Ling -= WudaoTune.JieliCost; B.NBlock++;
            if (w.Kind == WeaponKind.Wave) { ParryOK(B, w.Pos, "卸力"); Burst(w.Pos, 0xffe2a0, 20, 8, .5f, .7f); EndFly(w); return true; }
            ParryOK(B, w.Pos, "借力");
            var O = w.Owner; if (w.Ctl != null) CtlClear(w);
            if (O == null || O.Dead || O.Gone || w.Bat) { KnockDown(w); return true; }
            w.Team = B.Team; w.Reflected = true; w.State = WState.Fly; w.Life = 40; w.Hit.Clear(); w.Age = 0; w.DetourT = 0;
            w.Speed = MathF.Max(w.Speed, 32 * B.St.Wspd); w.Dmg *= WudaoTune.JieliK; w.AtkPow = B.St.Pow;
            w.Target = null; w.TgtAct = O; w.HomeT = 2f; w.Aimed = false; w.Steer = 1.4f; w.Smart = false; w.HasTgtPos = false;
            w.Dir = (O.Chest - w.Pos).Normalized(); w.Tint = true;
            Text(w.Pos + new Vec3(0, .5f, 0), "还", "parry"); Burst(w.Pos, 0xffe2a0, 24, 8, .6f, .8f);
            return true;
        }

        // ======================= 点穴封脉 =======================
        /// <summary>点穴: 贴身(到对方身体表面 DxReach 米内)点中 → 封脉 DxSeal 秒(发不出攻击法宝和妙诀/掌诀/剑气/拳罡) + 小伤 + 硬直。对方拳架/法宝正面罩着则落空(仍耗真气、进冷却)。</summary>
        public bool KeyDianxue(Actor P)
        {
            var F = T.FABAO["dianxue"];
            if (!WdCanAct(P) || P.CtlW != null || P.Stagger > 0) return false;
            if (!P.Loadout.Dianxue) { if (P.IsPlayer) Text(P.Chest, "未修点穴", "hurt"); return false; }
            if (P.DxCd > 0) { WdCdText(P, "点穴", P.DxCd); return false; }
            var B = MeleeTarget(P, WudaoTune.DxReach);
            if (B == null) { if (P.IsPlayer) Events.Hint("点穴要贴身(3 米内)", 1.2f); return false; }
            if (P.Ling < F.Cost) { NoMana(P); return false; }
            P.Ling -= F.Cost; P.DxCd = F.Cd; P.CastT = MathF.Max(P.CastT, .3f);
            Vec3 d = B.Pos - P.Pos; d.Y = 0; if (d.LengthSq > 1e-4f) P.Yaw = MathUtil.LookYaw(d.X, d.Z);
            if (P.IsPlayer) Events.Banner("点穴", 1);
            if (B.ShieldUp && GuardCovers(B, P)) { Text((P.Chest + B.Chest) * .5f, "点空", "clash"); BlockSfx(B); return true; }
            B.VeinT = MathF.Max(B.VeinT, WudaoTune.DxSeal); B.Stagger = MathF.Max(B.Stagger, WudaoTune.DxStagger);
            if (B.CtlW != null) CtlStop(B.CtlW, false);
            Text(B.Chest + new Vec3(0, .4f, 0), "封脉", "stun"); Sfx("stun"); Burst(B.Chest, 0xffe2a0, 26, 6, .5f, .7f);
            if (WudaoTune.DxDmg > 0) HurtActor(B, XdSkillDmg(WudaoTune.DxDmg, P, B), P.Chest);
            if (B.IsPlayer || P.IsPlayer) { DoShake(.25f); Hitstop(.05f); }
            return true;
        }

        // ======================= 传功疗伤 =======================
        /// <summary>传功: 把真气渡给 CgReach 米内气血比例最低的队友(不含自己): 耗自己 CgCost 最大真气, 回他 CgHeal 最大气血 + CgLing 最大真气。</summary>
        public bool KeyChuangong(Actor P)
        {
            var F = T.FABAO["chuangong"];
            if (!WdCanAct(P) || P.CtlW != null || P.Stagger > 0) return false;
            if (!P.Loadout.Chuangong) { if (P.IsPlayer) Text(P.Chest, "未修传功", "hurt"); return false; }
            if (P.CgCd > 0) { WdCdText(P, "传功", P.CgCd); return false; }
            var B = ChuangongPick(P);
            if (B == null) { if (P.IsPlayer) Events.Hint("身边没有要疗伤的同伴", 1.2f); return false; }
            float cost = P.MaxLing * WudaoTune.CgCost; if (P.Ling < cost) { NoMana(P); return false; }
            P.Ling -= cost; P.CgCd = F.Cd; P.CastT = MathF.Max(P.CastT, .6f);
            B.Hp = MathF.Min(B.MaxHp, B.Hp + B.MaxHp * WudaoTune.CgHeal * OtherHealK(B)); B.Ling = MathF.Min(B.MaxLing, B.Ling + B.MaxLing * WudaoTune.CgLing);
            if (B.Dry && B.Ling > 0) { B.Dry = false; B.ManaLock = 0; }
            if (P.IsPlayer) Events.Banner("传功", 1);
            Text(B.Chest, "传功", "qi"); Burst(B.Chest, 0xfff0c0, 30, 4, .7f, .9f); Burst(P.Chest, 0xffe2a0, 16, 4, .5f, .6f); Sfx("jade");
            return true;
        }

        public Actor ChuangongPick(Actor P)
        {
            Actor best = null; float bs = 2;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B == P || B.Dead || B.Gone || B.Team != P.Team || B.Phantom || B.DecoyOf != null || B.Realm <= 0 || B.MaxHp <= 0) continue;
                if (B.Chest.DistanceTo(P.Chest) > WudaoTune.CgReach) continue;
                float r = B.Hp / B.MaxHp; if (r < .98f && r < bs) { bs = r; best = B; }
            }
            return best;
        }

        // ======================= 燃血 =======================
        /// <summary>燃血: 烧掉 RxPay 最大气血(不经护体真气), 换回 RxGain 最大真气; 烧完至少要剩 RxKeep。</summary>
        public bool KeyRanxue(Actor P)
        {
            var F = T.FABAO["ranxue"];
            if (!WdCanAct(P)) return false;
            if (!P.Loadout.Ranxue) { if (P.IsPlayer) Text(P.Chest, "未修燃血", "hurt"); return false; }
            if (P.RxCd > 0) { WdCdText(P, "燃血", P.RxCd); return false; }
            float pay = P.MaxHp * WudaoTune.RxPay;
            if (P.Hp - pay < P.MaxHp * WudaoTune.RxKeep) { if (P.IsPlayer) Events.Hint("气血太少, 烧不起了", 1.2f); return false; }
            if (P.ZouhuoT > 0) { if (P.IsPlayer) Events.Hint("走火入魔中, 真气倒流", 1.2f); return false; }
            P.Hp -= pay; P.Ling = MathF.Min(P.MaxLing, P.Ling + P.MaxLing * WudaoTune.RxGain); P.RxCd = F.Cd;
            if (P.Dry) { P.Dry = false; P.ManaLock = 0; }
            if (P.IsPlayer) Events.Banner("燃血", 1);
            Text(P.Chest, "燃血", "hurt"); Burst(P.Chest, 0xc01810, 28, 6, .6f, .8f); Sfx("blink");
            return true;
        }

        // ======================= 催功 · 走火入魔 =======================
        /// <summary>催功: CuiT 秒内拳与拳罡威力 ×CuiDmg、冷却加速 ×CuiSpd、拳罡省一半真气; 结束即走火入魔 ZouhuoT 秒(回气停摆、真气每秒倒流 ZouhuoDrain)。</summary>
        public bool KeyCuigong(Actor P)
        {
            var F = T.FABAO["cuigong"];
            if (!WdCanAct(P)) return false;
            if (!P.Loadout.Cuigong) { if (P.IsPlayer) Text(P.Chest, "未修催功", "hurt"); return false; }
            if (P.CuiT > 0 || P.ZouhuoT > 0) return false;
            if (P.CuiCd > 0) { WdCdText(P, "催功", P.CuiCd); return false; }
            if (P.Ling < F.Cost) { NoMana(P); return false; }
            P.Ling -= F.Cost; P.CuiCd = F.Cd; P.CuiT = WudaoTune.CuiT;
            if (P.IsPlayer) Events.Banner("催功", 1);
            Text(P.Chest + new Vec3(0, .4f, 0), "催功", "parry"); Burst(P.Chest, 0xff7a20, 36, 7, .6f, 1f); Sfx("shatter"); if (P.IsPlayer) DoShake(.3f);
            return true;
        }

        // ======================= 内伤 =======================
        /// <summary>近身拳打实了(MeleeHitActor 里 HurtActor 成功之后): 沸血经者留内伤。</summary>
        void WudaoMeleeHit(Actor A, Actor B)
        {
            if (!A.WdArt || B.Dead || GfLv(A, "xiuluo") <= 0) return;
            bool fresh = B.NeishangT <= 0; B.NeishangT = MathF.Max(B.NeishangT, WudaoTune.NeishangT);
            if (fresh) { Text(B.Chest + new Vec3(0, .45f, 0), "内伤", "hurt"); Burst(B.Chest, 0x601010, 14, 3, .5f, .6f); }
        }

        // ======================= 每帧 =======================
        void WudaoTick(Actor A, float dt)
        {
            if (A.Fists.Count > 0) TickFists(A);
            if (!A.WdArt && !A.GangOn && A.VeinT <= 0 && A.NeishangT <= 0 && A.CuiT <= 0 && A.ZouhuoT <= 0 && A.QuanCd <= 0 && A.DxCd <= 0 && A.CgCd <= 0 && A.RxCd <= 0 && A.CuiCd <= 0 && A.GangCd <= 0) return;
            if (A.QuanCd > 0) A.QuanCd = MathF.Max(0, A.QuanCd - dt * (A.CuiT > 0 ? WudaoTune.CuiSpd : 1));
            if (A.DxCd > 0) A.DxCd = MathF.Max(0, A.DxCd - dt); if (A.CgCd > 0) A.CgCd = MathF.Max(0, A.CgCd - dt);
            if (A.RxCd > 0) A.RxCd = MathF.Max(0, A.RxCd - dt); if (A.CuiCd > 0) A.CuiCd = MathF.Max(0, A.CuiCd - dt); if (A.GangCd > 0) A.GangCd = MathF.Max(0, A.GangCd - dt);
            A.WdFxT -= dt; bool fx = A.WdFxT <= 0; if (fx) A.WdFxT = .3f;
            // 罡气: 开着每秒耗真气; 见底自散
            if (A.GangOn)
            {
                if (A.Dead || A.Gone || Mode != GameMode.Fight || !A.Loadout.Gang) A.GangOn = false;
                else
                {
                    A.Ling -= A.MaxLing * WudaoTune.GangHold * dt;
                    if (A.Ling < A.MaxLing * WudaoTune.GangMin) { A.Ling = MathF.Max(0, A.Ling); SetGang(A, false); Text(A.Chest, "罡气散", "stun"); }
                    else if (fx) Burst(A.Chest, 0xffe8b0, 3, 2.5f, .35f, .55f);      // 周身一层淡金罡气
                }
            }
            // 封脉: 攻击法宝与神通发不出(冷却按住不走)
            if (A.VeinT > 0)
            {
                A.VeinT = MathF.Max(0, A.VeinT - dt); float hold = dt * 2;
                A.SwordCd = MathF.Max(A.SwordCd, hold); A.BeamCd = MathF.Max(A.BeamCd, hold); A.PalmCd = MathF.Max(A.PalmCd, hold); A.WaveCd = MathF.Max(A.WaveCd, hold); A.QuanCd = MathF.Max(A.QuanCd, hold);
                if (fx) Burst(A.Chest, 0xfff0c0, 2, 1.5f, .3f, .4f);
            }
            // 内伤: 法宝与神通冷却走得慢
            if (A.NeishangT > 0)
            {
                A.NeishangT = MathF.Max(0, A.NeishangT - dt); float k = WudaoTune.NeishangCd * dt;
                if (A.SwordCd > 0) A.SwordCd += k; if (A.BeamCd > 0) A.BeamCd += k; if (A.PalmCd > 0) A.PalmCd += k; if (A.WaveCd > 0) A.WaveCd += k; if (A.QuanCd > 0) A.QuanCd += k;
                if (fx) Burst(A.Chest, 0x501010, 2, 1.5f, .4f, .4f);
            }
            // 催功 → 走火入魔
            if (A.CuiT > 0)
            {
                if (A.MeleeCd > 0) A.MeleeCd = MathF.Max(0, A.MeleeCd - dt * (WudaoTune.CuiSpd - 1));
                if (fx) Burst(A.Chest, 0xff7a20, 4, 3, .35f, .6f);
                A.CuiT -= dt;
                if (A.CuiT <= 0 || A.Dead) { A.CuiT = 0; if (!A.Dead) { A.ZouhuoT = WudaoTune.ZouhuoT; Text(A.Chest + new Vec3(0, .4f, 0), "走火入魔", "hurt"); Burst(A.Chest, 0x8a0a0a, 24, 5, .6f, .8f); if (A.IsPlayer) Events.Hint("走火入魔: 真气倒流, 回气停摆", 1.6f); } }
            }
            else if (A.ZouhuoT > 0)
            {
                A.ZouhuoT = MathF.Max(0, A.ZouhuoT - dt);
                A.Ling = MathF.Max(0, A.Ling - A.MaxLing * WudaoTune.ZouhuoDrain * dt);
                if (fx) Burst(A.Chest, 0x6a0a0a, 3, 2, .4f, .5f);
            }
        }
    }
}
