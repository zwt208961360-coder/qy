using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 凡人兵器(策划 2026-12-06: 「盾兵的盾写个耐久吧。凡人的武器也都写一套耐久。这样武道修士以后也可以拿凡人的兵器」)。规则与数值表见 Docs/DESIGN_凡人兵器.md。
    // · 每件兵器是独立的物件 MortalArm(种类 ArmDef + 自己的耐久 + 持有者 Holder), 挂在持有者的三个槽上: Actor.MainArm(手里的) / OffArm(盾) / SideArm(腰间备用)。
    //   人倒下, 身上的兵器掉在原地(Holder = null, 留在 Sim.Arms 里); 坏了的(Broken)也留着当残件。ArmPickUp 是以后武道修士捡兵器的入口, 这次只做数据, 不做玩法。
    // · 数值只有一张表 MortalArms(同一种兵器各关一致); GxTune 里旧的 ArrowDmg / ShieldGuard 等名字转到这张表上。
    // · 掉耐久: 盾按挡下的那一击掉(一击 ≥ BreakDmg 直接碎); 刀枪按命中次数(砍中人 WearHit, 砍在盾上 WearPlate); 弓按射出的箭数。
    //   用坏了: 盾碎 → 盾兵成了只拿腰刀的步卒; 刀断 / 枪折 → 拔腰间备用兵器, 没有就拳脚; 弓断 → 拔短刀近战。
    // · 盾挡修士的飞剑 / 剑气 / 近身斩各关都生效(HookIncomingDamage 的 MortalShieldDamage; 原观星楼专用的 GuanxingDamage 并进来, 规则不变)。
    // · 修士的飞剑把盾当障碍(Sim.Weapons.cs 的 Home 调 ShieldDetour, CollideFly 调 FlyPlateHit): 追踪的剑绕开盾面去打侧面 / 背面, 绕不过去(太近 / 密集盾阵)才撞在盾上扣耐久。
    //   敌我同一套; 玩家手动御剑(Weapon.Ctl)不走追踪, 撞上就撞上。

    public enum ArmKind { Shield, Saber, Knife, Spear, Lance, Bow }

    /// <summary>一种凡人兵器的数值(各关共用 MortalArms 里的同一个对象)。</summary>
    public sealed class ArmDef
    {
        public ArmKind Kind; public string Id, Name;
        /// <summary>耐久上限: 盾 = 能挡的伤害总量; 刀枪 = 命中次数; 弓 = 箭数。</summary>
        public float Dur;
        /// <summary>一击伤害(弓 = 每箭; 骑枪 = 冲撞; 盾 = 0)。</summary>
        public float Dmg;
        /// <summary>近战出手距离(米; 走到这么近才出手)与旧距离判定的够得着距离(关掉武器的体 / 纵跳时用)。</summary>
        public float Reach, HitReach;
        /// <summary>掉耐久: 砍中人(或修士的防御法宝) / 砍在凡人的盾上 / 每用一次(放一箭)。</summary>
        public float WearHit, WearPlate, WearUse;
        /// <summary>盾: 正面挡下后只吃的比例 / 正面锥(cos) / 一击超过此值直接破盾。</summary>
        public float BlockK, Cone, BreakDmg;
        /// <summary>坏了时飘的字。</summary>
        public string BreakText;
        public bool Melee => Kind == ArmKind.Saber || Kind == ArmKind.Knife || Kind == ArmKind.Spear || Kind == ArmKind.Lance;
    }

    /// <summary>
    /// 凡人兵器数值表(建议值, 2026-12-06; 同一种兵器各关一致)。伤害沿用原 GxTune(箭 2.5 / 短刀 4 / 腰刀 5 / 枪 6 / 骑枪冲撞 10)与原盾(55 / 15% / ±55° / 一击 38 破盾)。
    /// </summary>
    public static class MortalArms
    {
        public static readonly ArmDef Shield = new ArmDef { Kind = ArmKind.Shield, Id = "shield", Name = "盾", Dur = 55, Dmg = 0, BlockK = .15f, Cone = .57f, BreakDmg = 38, BreakText = "盾碎" };
        public static readonly ArmDef Saber = new ArmDef { Kind = ArmKind.Saber, Id = "saber", Name = "腰刀", Dur = 60, Dmg = 5, Reach = 1.9f, HitReach = 2.5f, WearHit = 1, WearPlate = 2, BreakText = "刀断" };
        public static readonly ArmDef Knife = new ArmDef { Kind = ArmKind.Knife, Id = "knife", Name = "短刀", Dur = 45, Dmg = 4, Reach = 1.9f, HitReach = 2.5f, WearHit = 1, WearPlate = 2, BreakText = "刀断" };
        public static readonly ArmDef Spear = new ArmDef { Kind = ArmKind.Spear, Id = "spear", Name = "长枪", Dur = 40, Dmg = 6, Reach = 3.0f, HitReach = 3.5f, WearHit = 1, WearPlate = 2, BreakText = "枪折" };
        public static readonly ArmDef Lance = new ArmDef { Kind = ArmKind.Lance, Id = "lance", Name = "骑枪", Dur = 12, Dmg = 10, Reach = 2.1f, HitReach = 2.1f, WearHit = 1, WearPlate = 2, BreakText = "枪折" };
        public static readonly ArmDef Bow = new ArmDef { Kind = ArmKind.Bow, Id = "bow", Name = "弓", Dur = 90, Dmg = 2.5f, WearUse = 1, BreakText = "弓断" };
        /// <summary>兵器全坏了: 拳脚(伤害 / 出手距离 / 旧判定够得着)。</summary>
        public static float FistDmg = 2, FistReach = 1.2f, FistHitReach = 1.6f;
        public static IEnumerable<ArmDef> All { get { yield return Shield; yield return Saber; yield return Knife; yield return Spear; yield return Lance; yield return Bow; } }
        public static ArmDef Of(ArmKind k) { foreach (var d in All) if (d.Kind == k) return d; return null; }

        /// <summary>
        /// 飞剑绕盾: 离目标(水平)这么近就不再绕(转不过来, 照直打: 正面就撞在盾上); 绕到目标侧面时瞄的点离他多远(最多 FlankR, 且不超过剑离目标的 FlankK 倍)、比盾的正面锥再偏多少度;
        /// 已在绕的剑, 正面锥放宽 FlankHys 才算"绕过来了"(防来回切); 只看目标前方 Corridor 米内的盾; 绕行点离直线超过 MaxSide 米 = 密集盾阵, 绕不过去。
        /// PlatePad = 判挡时盾板再加宽的余量(米)。
        /// </summary>
        public static float CommitR = 5f, FlankR = 12f, FlankK = .7f, FlankLead = 4f, AlignCos = .85f, FlankDeg = 25f, FlankHys = .15f, Corridor = 15f, MaxSide = 3.2f, PlatePad = .3f;
    }

    /// <summary>一件凡人兵器(独立物件): 种类、耐久、持有者; 掉在地上时 Holder = null、Pos = 掉落处。</summary>
    public sealed class MortalArm
    {
        public int Id; public ArmDef Def; public float Dur; public Actor Holder; public Vec3 Pos; public bool Broken;
        public ArmKind Kind => Def.Kind;
        /// <summary>剩余耐久比例 0..1。</summary>
        public float Q => Def.Dur > 0 ? MathF.Max(0, Dur) / Def.Dur : 0;
        /// <summary>破损程度(画面用): 0 完好(≥ 60%) / 1 有裂纹缺口(30%~60%) / 2 残破(&lt; 30%)。</summary>
        public int WearLv => Q >= .6f ? 0 : Q >= .3f ? 1 : 2;
        /// <summary>掉在地上、还能用(以后武道修士可以捡)。</summary>
        public bool OnGround => Holder == null && !Broken;
    }

    public partial class Actor
    {
        /// <summary>凡人兵器槽(Sim.MortalArms.cs): 手里的 / 盾 / 腰间备用。修士一般都是 null(以后武道修士捡了兵器就挂在这里)。</summary>
        public MortalArm MainArm, OffArm, SideArm;
    }

    public partial class SimEvents
    {
        /// <summary>凡人兵器用坏了(盾碎 / 刀断 / 枪折 / 弓断): holder = 原持有者, at = 碎的位置。画面层出碎片。</summary>
        public virtual void ArmBroken(Actor holder, MortalArm arm, Vec3 at) { }
    }

    public partial class Sim
    {
        /// <summary>本关所有凡人兵器(手里的、掉在地上的、坏了的)。</summary>
        public readonly List<MortalArm> Arms = new List<MortalArm>();
        int _armSeq;
        /// <summary>统计: 坏掉的兵器数(按种类) / 飞剑撞在盾上 / 飞剑为绕盾改道的次数(每把剑每次追踪最多记一次)。</summary>
        public readonly int[] ArmsBroken = new int[6]; public int FlyPlateBlocks, ShieldDetours;
        bool _armPlate;      // MortalShieldBlock 刚挡下了一击(出手者按"砍在盾上"掉耐久)

        void ArmsReset() { Arms.Clear(); _armSeq = 0; Array.Clear(ArmsBroken, 0, ArmsBroken.Length); FlyPlateBlocks = ShieldDetours = 0; _platesDirty = true; }

        public MortalArm NewArm(ArmDef d, Actor holder) { var a = new MortalArm { Id = ++_armSeq, Def = d, Dur = d.Dur, Holder = holder, Pos = holder != null ? holder.Pos : Vec3.Zero }; Arms.Add(a); return a; }

        /// <summary>按兵种发兵器: 弓手 / 校尉 / 床弩手 = 弓 + 腰间短刀; 剑盾兵 = 腰刀 + 盾; 枪兵 = 长枪 + 腰间短刀; 骑兵 = 骑枪 + 腰间马刀(腰刀)。</summary>
        void ArmEquip(Actor A, GuanxingPlan.Role r)
        {
            A.MainArm = A.OffArm = A.SideArm = null;
            switch (r)
            {
                case GuanxingPlan.Role.Shield: A.MainArm = NewArm(MortalArms.Saber, A); A.OffArm = NewArm(MortalArms.Shield, A); break;
                case GuanxingPlan.Role.Spear: A.MainArm = NewArm(MortalArms.Spear, A); A.SideArm = NewArm(MortalArms.Knife, A); break;
                case GuanxingPlan.Role.Cavalry: A.MainArm = NewArm(MortalArms.Lance, A); A.SideArm = NewArm(MortalArms.Saber, A); break;
                default: A.MainArm = NewArm(MortalArms.Bow, A); A.SideArm = NewArm(MortalArms.Knife, A); break;      // 弓手 / 校尉 / 床弩手
            }
            _platesDirty = true;
        }

        /// <summary>手里有能用的弓(弓手放箭; 弓断了改近战)。</summary>
        public static bool ArmShoots(Actor A) => A.MainArm != null && A.MainArm.Kind == ArmKind.Bow && !A.MainArm.Broken;
        /// <summary>近身用的兵器: 手里的是刀枪就用它, 手里是弓就拔腰间的; 都没有 = 拳脚(null)。</summary>
        public static MortalArm ArmMelee(Actor A)
        {
            var m = A.MainArm; if (m != null && !m.Broken && m.Def.Melee) return m;
            var s = A.SideArm; return s != null && !s.Broken && s.Def.Melee ? s : null;
        }
        public static float ArmDmg(MortalArm a) => a != null ? a.Def.Dmg : MortalArms.FistDmg;
        public static float ArmReach(MortalArm a) => a != null ? a.Def.Reach : MortalArms.FistReach;
        public static float ArmHitReach(MortalArm a) => a != null ? a.Def.HitReach : MortalArms.FistHitReach;

        /// <summary>用了一次(命中 / 放箭): 掉 wear 点耐久, 掉光就坏(ArmBreak)。</summary>
        void ArmWear(Actor holder, MortalArm a, float wear, bool quiet)
        {
            if (a == null || a.Broken || wear <= 0) return;
            a.Dur -= wear; if (a.Dur <= 0) ArmBreak(holder, a, holder.Chest, quiet);
        }

        /// <summary>
        /// 兵器坏了: 从持有者身上卸下(留在 Arms 里当残件), 手里的坏了就换腰间备用的(没有就空手 → 拳脚)。
        /// 盾碎同时给硬直由调用方定(MortalShieldBlock)。飘字 / 音效在 quiet(凡人对砍)时省掉, 碎片事件照发。
        /// </summary>
        public void ArmBreak(Actor holder, MortalArm a, Vec3 at, bool quiet)
        {
            if (a == null || a.Broken) return;
            a.Broken = true; a.Dur = 0; a.Holder = null; a.Pos = at; ArmsBroken[(int)a.Kind]++;
            if (holder != null)
            {
                if (holder.OffArm == a) { holder.OffArm = null; _platesDirty = true; }
                if (holder.SideArm == a) holder.SideArm = null;
                if (holder.MainArm == a) { holder.MainArm = holder.SideArm; holder.SideArm = null; }
            }
            if (!quiet) { Text(at + new Vec3(0, .4f, 0), a.Def.BreakText, "stun"); Sfx("shatter"); }
            Burst(at, a.Kind == ArmKind.Shield ? 0x8a6a48 : 0xc8ccd4, a.Kind == ArmKind.Shield ? 12 : 6, 5, .4f, .35f);
            Events.ArmBroken(holder, a, at);
        }

        /// <summary>人倒下: 身上的兵器掉在原地(还能用的以后可以捡)。</summary>
        public void ArmDropAll(Actor A)
        {
            void Drop(MortalArm a, float dx, float dz) { if (a == null) return; a.Holder = null; a.Pos = new Vec3(A.Pos.X + dx, A.Pos.Y, A.Pos.Z + dz); }
            Drop(A.MainArm, .35f, .2f); Drop(A.OffArm, -.3f, .3f); Drop(A.SideArm, .1f, -.3f);
            if (A.OffArm != null) _platesDirty = true;
            A.MainArm = A.OffArm = A.SideArm = null;
        }

        /// <summary>
        /// 捡起地上一件还能用的兵器(以后武道修士用; 这次没有玩法调用它): 盾进 OffArm, 刀枪弓进 MainArm(手里原有的挪到 SideArm)。
        /// 离太远(&gt; 2 米)、已被人拿着、已坏的捡不起来。返回 true = 捡到了。
        /// </summary>
        public bool ArmPickUp(Actor A, MortalArm a)
        {
            if (A == null || a == null || !a.OnGround || A.Dead || FlatDist(A.Pos, a.Pos) > 2f) return false;
            a.Holder = A;
            if (a.Kind == ArmKind.Shield) { if (A.OffArm != null) ArmDropOne(A, A.OffArm); A.OffArm = a; _platesDirty = true; }
            else { if (A.SideArm != null) ArmDropOne(A, A.SideArm); A.SideArm = A.MainArm; A.MainArm = a; }
            return true;
        }
        void ArmDropOne(Actor A, MortalArm a) { a.Holder = null; a.Pos = A.Pos; }

        /// <summary>某人周围 r 米内掉在地上、还能用的兵器(以后拾取的提示 / AI 用)。</summary>
        public MortalArm ArmNear(Vec3 p, float r)
        {
            MortalArm best = null; float bd = r * r;
            foreach (var a in Arms) if (a.OnGround) { float dx = a.Pos.X - p.X, dz = a.Pos.Z - p.Z, d = dx * dx + dz * dz; if (d < bd && MathF.Abs(a.Pos.Y - p.Y) < 2f) { bd = d; best = a; } }
            return best;
        }

        // ================= 盾挡(各关通用) =================
        /// <summary>
        /// HookIncomingDamage 钩子(各关): 修士的飞剑 / 剑气 / 器械 / 余波打在举着盾的凡人身上 → 正面锥内按盾的规则挡(MortalShieldBlock)。
        /// 原观星楼专用的 GuanxingDamage 与死代码 MortalDamage 并成这一个; 武器的体已经判过盾板的(_wsDecided: 随身剑近身斩、飞剑撞盾)不再挡第二次。
        /// </summary>
        float MortalShieldDamage(Actor B, float dmg, Vec3 from)
        {
            if (_wsDecided || B.OffArm == null) return dmg;
            return MortalShieldBlock(B, dmg, from, false);
        }

        // ================= 修士飞剑把盾当障碍 =================
        readonly List<Actor> _plates = new List<Actor>(); float _platesT = -1; bool _platesDirty = true;
        readonly List<Actor> _sdSet = new List<Actor>(8);

        /// <summary>此刻举着盾的人(每帧最多重建一次; 盾碎 / 捡盾 / 发兵器时作废)。</summary>
        List<Actor> PlateHolders()
        {
            if (!_platesDirty && _platesT == Time) return _plates;
            _plates.Clear(); _platesT = Time; _platesDirty = false;
            for (int i = 0; i < Actors.Count; i++) { var a = Actors[i]; if (a.OffArm != null && !a.OffArm.Broken && !a.Dead && !a.Gone) _plates.Add(a); }      // 不只凡人兵: 以后捡了盾的武道修士也算
            return _plates;
        }

        /// <summary>
        /// CollideFly 里(打人之前): 在飞的剑(不含剑气、血蝠)从正面撞上敌方凡人的盾板 → 这一下打在盾上:
        /// 按盾的规则扣耐久(武器的体已判, 不看锥角), 漏过去的一点落到持盾者身上, 剑像打中人一样掉耐久、收回。返回 true = 剑已停。
        /// </summary>
        bool FlyPlateHit(Weapon w)
        {
            if (w.Kind != WeaponKind.Sword || w.Bat) return false;
            var L = PlateHolders(); if (L.Count == 0) return false;
            for (int i = 0; i < L.Count; i++)
            {
                var H = L[i]; if (H.Team == w.Team || H.Dead || H.Gone || H.Invuln > 0 || w.Hit.Contains(H)) continue;
                float dx = H.Pos.X - w.Pos.X, dz = H.Pos.Z - w.Pos.Z; if (dx * dx + dz * dz > 3.2f * 3.2f || w.Pos.Y < H.Pos.Y - 1.5f || w.Pos.Y > H.Pos.Y + 3.5f) continue;
                if (!ShieldPlateOf(H, out var c, out var n, out var rt) || w.Dir.Dot(n) >= 0) continue;      // 从背后来的先碰到人(打人那一段照常结算)
                if (WsSegPlate(w.A, w.B, w.R, c, n, rt) < 0) continue;
                w.Hit.Add(H); FlyPlateBlocks++; WsPlateBlocks++; Events.WeaponBlocked(H, w.Owner, "flying_sword", w.Pos);
                float full = w.Dmg * RealmDmgK(w.Owner, H) / MathF.Max(.1f, H.St.Pow);
                float rem = MortalShieldBlock(H, full, w.Owner != null ? w.Owner.Chest : w.Pos, false, false);
                Burst(w.Pos, 0xdff4ff, 8, 6, .3f, .4f);
                if (rem > 1e-3f) { _wsDecided = true; try { HurtActor(H, rem, w.Pos); } finally { _wsDecided = false; } }
                if (w.Kind == WeaponKind.Sword) { HitDur(w, T.MISC.DUR_BODY, H.St.Pow); EndFly(w); }
                return true;
            }
            return false;
        }

        /// <summary>
        /// Home 里(追踪敌人时): 目标前面隔着盾面 → 改朝绕行点飞(每 ~.08 秒重算一次, 同 DetourCached)。
        /// ① 目标自己举着盾、剑在他盾的正面锥里 → 绕到他侧面 FlankR 米处再打; ② 中间隔着别人的盾(一面或连成一片的盾墙)→ 从短的一端绕过去。
        /// 绕不过去: 离目标不到 CommitR 米(转不过来) / 盾墙宽到绕行点离直线超过 MaxSide 米(密集盾阵) → 照直飞, 撞上盾就扣盾的耐久(FlyPlateHit / MortalShieldDamage)。
        /// </summary>
        Vec3 ShieldDetour(Weapon w, Actor B, Vec3 to, float h, out bool blocked)
        {
            blocked = false;
            if (w.Age <= 0) { w.ShT = 0; w.ShBl = false; w.ShSide = 0; w.ShFlank = false; w.ShCounted = false; }      // 刚出手: 清掉上一次追踪的缓存
            if (w.Kind != WeaponKind.Sword || w.Bat || Arms.Count == 0) return to;
            w.ShT -= h;
            if (w.ShBl && (w.ShP - w.Pos).Dot(w.Dir) < 0) w.ShT = 0;      // 已飞过绕行点: 立即重算
            if (w.ShT <= 0) { w.ShT = .08f; w.ShP = ShieldWay(w, B, to, w.ShBl, out bool nb); w.ShBl = nb; if (!w.ShBl) { w.ShSide = 0; w.ShFlank = false; } else if (!w.ShCounted) { w.ShCounted = true; ShieldDetours++; } }
            blocked = w.ShBl; return blocked ? w.ShP : to;
        }

        static float HeadingCos(Weapon w, float ux, float uz) { float hx = w.Dir.X, hz = w.Dir.Z, hl = MathF.Sqrt(hx * hx + hz * hz); return hl < 1e-4f ? 1 : (hx * ux + hz * uz) / hl; }

        /// <param name="was">上一次算的时候是不是在绕(防来回切的依据)。</param>
        Vec3 ShieldWay(Weapon w, Actor B, Vec3 to, bool was, out bool bl)
        {
            bl = false; var from = w.Pos;
            float dx = to.X - from.X, dz = to.Z - from.Z, L = MathF.Sqrt(dx * dx + dz * dz);
            if (L < MortalArms.CommitR) return to;
            var hs = PlateHolders(); if (hs.Count == 0) return to;
            // ① 目标自己的盾
            if (B.OffArm != null && B.Team != w.Team && ShieldPlateOf(B, out _, out var n0, out var r0))
            {
                float rx = from.X - B.Pos.X, rz = from.Z - B.Pos.Z, rl = MathF.Sqrt(rx * rx + rz * rz);
                bool flank = was && w.ShFlank;
                float cone = MortalArms.Shield.Cone - (flank ? MortalArms.FlankHys : 0);
                bool inCone = rl > .1f && (n0.X * rx + n0.Z * rz) / rl >= cone;
                // 已绕到锥外, 但剑头还没对准他(剑的转弯半径约 4 米, 斜着冲过去会擦身而过): 继续顺着侧面来路摆正再放手
                bool swing = !inCone && flank && rl > .1f && HeadingCos(w, -rx / rl, -rz / rl) < MortalArms.AlignCos;
                if (inCone || swing)
                {
                    int sd = flank && w.ShSide != 0 ? w.ShSide : (r0.X * rx + r0.Z * rz >= 0 ? 1 : -1);      // 从剑已经偏着的那一侧绕
                    float a = MathF.Acos(MathUtil.Clamp(MortalArms.Shield.Cone, -1, 1)) + MortalArms.FlankDeg * MathF.PI / 180f;
                    float cx = n0.X * MathF.Cos(a) + r0.X * MathF.Sin(a) * sd, cz = n0.Z * MathF.Cos(a) + r0.Z * MathF.Sin(a) * sd;
                    if (!flank) w.ShR = MathUtil.Clamp(rl * MortalArms.FlankK, MortalArms.CommitR + 3, MortalArms.FlankR);      // 开始绕: 定下"侧面来路"上的入口离他多远
                    w.ShSide = sd; w.ShFlank = true; bl = true;
                    // 还在锥里: 飞向入口; 已出锥没摆正: 瞄来路上比剑离他近 FlankLead 米的点, 甩上来路再顺着扎进去(不会斜着擦身而过 / 绕着他打转)
                    float fr = inCone ? w.ShR : MathUtil.Clamp(rl - MortalArms.FlankLead, MortalArms.CommitR + 1, w.ShR);
                    return new Vec3(B.Pos.X + cx * fr, to.Y, B.Pos.Z + cz * fr);
                }
            }
            w.ShFlank = false;
            // ② 中间隔着别人的盾: 只看目标前方 Corridor 米内、离直线 2 米内、盾面朝着剑的
            float ux = dx / L, uz = dz / L, span = MathF.Min(L, MortalArms.Corridor), pad = w.R + MortalArms.PlatePad;
            _sdSet.Clear();
            for (int i = 0; i < hs.Count; i++)
            {
                var H = hs[i]; if (H == B || H.Team == w.Team || H.Dead || H.Gone) continue;
                float px = H.Pos.X - from.X, pz = H.Pos.Z - from.Z, t = px * ux + pz * uz;
                if (t < L - span - 1 || t > L + .5f || MathF.Abs(px * uz - pz * ux) > 2f) continue;
                if (!ShieldPlateOf(H, out var c, out var n, out var rt) || n.X * ux + n.Z * uz >= 0) continue;
                if (WsSegPlate(from, to, pad, c, n, rt) >= 0) _sdSet.Add(H);
            }
            if (_sdSet.Count == 0) return to;
            Vec3 wp = to; int side = w.ShSide;
            for (int it = 0; it < 4; it++)
            {
                float aL = -9, aR = 9; Vec3 pL = to, pR = to;
                foreach (var H in _sdSet)
                {
                    if (!ShieldPlateOf(H, out var c, out var n, out var rt)) continue;
                    for (int j = -1; j <= 1; j += 2)
                    {
                        var p = c + rt * (j * (WeaponShapes.Shield.Width * .5f + pad + .25f)) + n * .3f; float vx = p.X - from.X, vz = p.Z - from.Z;
                        float a = MathF.Atan2(ux * vz - uz * vx, ux * vx + uz * vz);
                        if (a > aL) { aL = a; pL = p; }
                        if (a < aR) { aR = a; pR = p; }
                    }
                }
                float lenL = Xz(from, pL) + Xz(pL, to), lenR = Xz(from, pR) + Xz(pR, to);
                int sd = side > 0 && lenL <= lenR * 1.3f ? 1 : side < 0 && lenR <= lenL * 1.3f ? -1 : lenL <= lenR ? 1 : -1;
                wp = sd > 0 ? pL : pR; side = sd;
                int added = 0;
                for (int i = 0; i < hs.Count; i++)
                {
                    var H = hs[i]; if (H == B || H.Team == w.Team || H.Dead || H.Gone || _sdSet.Contains(H)) continue;
                    if (FlatDist(H.Pos, wp) > 6f && FlatDist(H.Pos, to) > 6f) continue;
                    if (!ShieldPlateOf(H, out var c, out var n, out var rt) || n.X * ux + n.Z * uz >= 0) continue;
                    if (WsSegPlate(from, wp, pad, c, n, rt) >= 0 || WsSegPlate(wp, to, pad, c, n, rt) >= 0) { _sdSet.Add(H); added++; }
                }
                if (added == 0) break;
            }
            float lat = MathF.Abs((wp.X - from.X) * uz - (wp.Z - from.Z) * ux);
            if (lat > MortalArms.MaxSide) return to;      // 密集盾阵: 绕不过去, 照直撞上
            float tp = MathUtil.Clamp(((wp.X - from.X) * dx + (wp.Z - from.Z) * dz) / (L * L), 0, 1);
            wp.Y = from.Y + (to.Y - from.Y) * tp; w.ShSide = side; bl = true; return wp;
        }
    }
}
