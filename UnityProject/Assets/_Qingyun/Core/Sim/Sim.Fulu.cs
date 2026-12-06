using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 符箓门派召来的兵马种类(None = 不是兵马)。神将 / 影卒只在固定的法坛 / 契坛召得出(香火 / 祭品够了才有)。
    /// 按三坛分(Docs/SETTINGS_符箓门派.md 2.1): Shield 护坛兵、Thunder 雷兵、General 神将 = 中坛; Bone 骨卒、Shade 影卒 = 下坛阴兵。
    /// 内部名沿用旧的(Shield / Thunder 原叫天兵 / 雷将, 2026-12-07 改名只改显示名)。上坛的天将不在这里: 它是一名修士(Sim.SpawnHeaven, Actor.FlHeavenOf)。
    /// </summary>
    public enum FlTroop : byte { None, Shield, Thunder, Bone, General, Shade }

    /// <summary>
    /// 符箓两派(龙虎坛 / 冥约会)的数值表。规则在 Sim.Fulu.cs, AI 在 AiBrain.Fulu.cs, 说明见 Docs/SETTINGS_符箓门派.md。
    /// 兵马不是修士: 气血 = 召唤者境界的基础气血 × HpK(同境界同样多, 不吃心法/小境界), 伤害 = 飞剑基础伤害 × DmgK × 境界伤害倍率(与修士同一条公式),
    /// 没有护体真气、不能格挡、不算胜负、不能被锁定; 修士 AI 只在兵马扑到 6 米内时才拿它当目标(同羽灯鸟妖)。兵马只和修士、敌方兵马交手, 不碰凡人兵。
    /// </summary>
    public static class FuluTune
    {
        // —— 龙虎坛 · 法扇·召将(随身): 站定 1.2 秒, 就地画一处临时坛场, 兵马在坛前成阵(箓上拨给自己的兵马, 少、留得短) ——
        public const float SummonCost = 30, SummonCast = 1.2f, SummonCd = 26, SummonDur = 16;
        // —— 法坛 / 契坛(关卡里摆好的建筑, Sim.Fulu.Site.cs): 站在坛前 AltarNear 米内开坛, 兵马按坛的香火 / 祭品出(SiteTier) ——
        /// <summary>坛前(水平距坛前站位点) / 龙虎坛开坛读条 / 开坛冷却 / 冥约会在契坛签契读条 / 契坛冷却 / AI 找坛的半径。</summary>
        public const float AltarNear = 3.5f, AltarCast = 2f, AltarCd = 40, SitePactCast = 1f, SitePactCd = 36, SiteSeek = 40;
        /// <summary>守坛之戒: 施法者离坛(水平)超过 AltarLeash 米累计 AltarLeaveT 秒 = 犯戒, 兵马当场散去, 召将冷却再加 BreachCd 秒(法扇的临时坛场与固定法坛同一条)。</summary>
        public const float AltarLeash = 22, AltarLeaveT = 2f, BreachCd = 12;
        /// <summary>护坛兵/雷兵/神将(及上坛的天将)只在坛周 TroopLeash 米(固定法坛 SiteTroopLeash 米)内接敌, 不追逃兵。契坛的骨卒 / 影卒只在契坛周 SiteBoneR 米内咬人。</summary>
        public const float TroopLeash = 18, SiteTroopLeash = 22, SiteBoneR = 28;
        // —— 冥约会 · 黄铜瓶·立契(随身): 先付定金, 契满结账 ——
        /// <summary>定金(法力) / 开瓶读条 / 冷却 / 契期 / 欠债 = 最大法力 × PactDebtK / 主人死后骨卒乱咬秒数 / 勾魂得手回的法力。契坛同一套定金与欠债, 只是兵马多、契期长。</summary>
        public const float PactDown = 10, PactCast = .3f, PactCd = 24, PactDur = 12, PactDebtK = .3f, RiotT = 4, MarkGain = 15;
        // —— 五雷符(龙虎坛): 指定一名敌人, 预警 .6 秒后落雷; 同时是「令」: 兵马集火此人 ——
        public const float WuleiCost = 16, WuleiCd = 4.5f, WuleiRange = 40, WuleiWarn = .6f, WuleiR = 2.2f, WuleiDmgK = 2f, OrderT = 6;
        // —— 勾魂符(冥约会): 追踪符纸, 命中挂「勾魂」 ——
        public const float GouhunCost = 10, GouhunCd = 7, GouhunRange = 35, GouhunSpeed = 45, GouhunTurn = 3f, GouhunLife = 1.4f, GouhunDmgK = .7f, MarkT = 8, MarkBiteK = 1.3f;
        /// <summary>阳雷克阴兵: 雷(五雷符、掌心雷)打骨卒 ×1.5。</summary>
        public const float YangVsYinK = 1.5f;
        /// <summary>一个施法者同时在场的兵马上限(法扇 / 黄铜瓶 2~4, 法坛 / 契坛 5~9)。上坛请下的天将(HeavenN)另算, 不占这个数。</summary>
        public const int MaxTroops = 9;

        /// <summary>
        /// 一种兵马的数(同一种兵马各处一样, 只随召唤者境界变)。WxOk = 会五行神通(中坛兵马, 用基础五行诀的「放」, 哪一行按召唤者门派查 SectWx);
        /// LingK = 法力 = 召唤者境界的基础法力 × LingK(只有会五行的兵马有法力, 放五行要付; 回蓝同修士)。
        /// </summary>
        public struct TroopSpec { public string Name, Look; public float HpK, DmgK, Cd, Reach, SpdK, HbR, FrontK, Range, Warn, R, LingK; public bool WxOk; }
        /// <summary>护坛兵(中坛, 原名天兵): 前排举盾, 正面(±70°)受伤 ×FrontK; 戟 1.8 米。</summary>
        public static readonly TroopSpec Shield = new TroopSpec { Name = "护坛兵", Look = "fl_shield", HpK = .4f, DmgK = .7f, Cd = 1.4f, Reach = 1.8f, SpdK = .7f, HbR = .45f, FrontK = .4f };
        /// <summary>雷兵(中坛, 原名雷将): 后排放掌心雷(预警 .8 秒, 半径 1.6, 射程 24)。</summary>
        public static readonly TroopSpec Thunder = new TroopSpec { Name = "雷兵", Look = "fl_thunder", HpK = .3f, DmgK = .8f, Cd = 3.5f, Range = 24, SpdK = .7f, HbR = .42f, FrontK = 1, Warn = .8f, R = 1.6f };
        /// <summary>骨卒: 快, 一碰就散, 专咬气血比例最低的人。</summary>
        public static readonly TroopSpec Bone = new TroopSpec { Name = "骨卒", Look = "fl_bone", HpK = .2f, DmgK = .5f, Cd = 1.0f, Reach = 1.4f, SpdK = 1.25f, HbR = .38f, FrontK = 1 };
        /// <summary>神将(中坛, 只出自法坛, 香火够了才有): 重甲持鞭, 站在护坛兵中间顶在最前, 正面(±70°)受伤 ×FrontK; 鞭 2 米; 会五行神通(WxOk)。</summary>
        public static readonly TroopSpec General = new TroopSpec { Name = "神将", Look = "fl_general", HpK = .8f, DmgK = 1.2f, Cd = 1.6f, Reach = 2f, SpdK = .8f, HbR = .5f, FrontK = .6f, WxOk = true, LingK = .3f };
        /// <summary>影卒(只出自契坛, 祭品够了才有): 没有脸的影子, 比骨卒耐打、咬得狠, 同样专咬气血比例最低的人, 同样怕雷。</summary>
        public static readonly TroopSpec Shade = new TroopSpec { Name = "影卒", Look = "fl_shade", HpK = .45f, DmgK = .8f, Cd = 1.1f, Reach = 1.6f, SpdK = 1.1f, HbR = .4f, FrontK = 1 };
        public static TroopSpec Of(FlTroop k) => k == FlTroop.Shield ? Shield : k == FlTroop.Thunder ? Thunder : k == FlTroop.General ? General : k == FlTroop.Shade ? Shade : Bone;
        /// <summary>阴兵(冥约会的骨卒 / 影卒): 跟着契走、专咬弱的、咬出的伤害抵债、挨雷 ×YangVsYinK。</summary>
        public static bool IsYin(FlTroop k) => k == FlTroop.Bone || k == FlTroop.Shade;

        /// <summary>
        /// 中坛兵马的五行: 门派 → 五行(按召唤者的门派查; 表里没有的门派, 兵马不会五行)。以后加门派、加城隍兵马, 在这里填一行。
        /// 冥约会不填: 它的兵马(骨卒 / 影卒)是下坛阴兵, 不会五行。
        /// 龙虎坛 = 木(建议, 2026-12-07): 本门心法盟威箓在五行里占阳木(震·雷, Data/Wuxing.cs Wuxing.Gongfa["mengwei"]), 雷部属震木;
        /// 白板木的「放」是藤蔓(追人、定身 1.1 秒, 只定得住脚踏实地的), 正合神将顶在坛前把冲坛的人钉住、让护坛兵和雷兵围上去。
        /// </summary>
        public static readonly Dictionary<string, Wx> SectWx = new Dictionary<string, Wx>
        {
            ["longhu"] = Wx.Wood,
        };
        public static Wx WxOf(string sect) => sect != null && SectWx.TryGetValue(sect, out var e) ? e : Wx.None;
        /// <summary>中坛兵马放五行的冷却(秒, 建议): 一次「放」之后隔这么久再放; 开坛后第一次要等 TroopWxFirst 秒(刚落地先站阵)。</summary>
        public const float TroopWxCd = 6f, TroopWxFirst = 1.5f;

        // —— 上坛 · 天兵天将(Docs/SETTINGS_符箓门派.md 2.1; 2026-12-07 策划: 皇城的最高档法坛可以请下天兵天将, 这是皇朝的底蕴) ——
        /// <summary>
        /// 只有关卡明确设了「能请上坛」的固定法坛(FlSite.Shangtan / PlaceFuluAltar 的 shangtan 参数)才请得下, 和香火几档无关(城隍庙香火 3 也只出中坛)。
        /// 天将与修士无差别: 按修士白板建一名修士(召唤者的境界与小境界, 不带心法 → 气血 / 法力 / 护体真气 / 速度 / 伤害全是 Sim.CalcStats 的白板), 由 AiBrain 驱动, 不挂任何系数。
        /// 数量 HeavenN / 留坛 HeavenDur 秒(到时回天, 坛期先完就随坛散) / 这座坛再请一次要隔 HeavenCd 秒(从请下起算, 按坛记, 换人开坛也一样)。都是建议值。
        /// </summary>
        public const int HeavenN = 1;
        public const float HeavenDur = 30, HeavenCd = 120;
        /// <summary>天将的 AI 技巧(建议: 同各关平衡测量的默认 .7)。天将在坛周 SiteTroopLeash 米内作战(AiState 的跟随圈, 锚点 = 坛前站位点)。</summary>
        public const float HeavenSkill = .7f;
        public const string HeavenName = "天将", HeavenLook = "fl_heaven", HeavenKind = "fulu_heaven";
        /// <summary>天将带的法宝(建议): 飞剑 ×2、随身剑、玉盾、剑气; 不带身法、聚云, 没有五行心法所以没有妙诀 / 掌诀。</summary>
        public static Loadout HeavenLoadout() { var L = Gear.Empty(); L.Swords = 2; L.Guard = true; L.Jade = true; L.Wave = true; return L; }

        /// <summary>法扇召的兵马数按盟威箓层数(箓上拨给自己的兵马): 1~2 层 1 盾 1 雷, 3 层 2 盾 1 雷, 4 层起 2 盾 2 雷(没修盟威箓的按 1 层)。</summary>
        public static void LonghuCount(int lv, out int shields, out int thunders) { shields = lv >= 3 ? 2 : 1; thunders = lv >= 4 ? 2 : 1; }
        /// <summary>黄铜瓶立契的骨卒数按冥契层数: 1~2 层 3 只, 3 层 3 只, 4 层起 4 只。</summary>
        public static int BoneCount(int lv) => lv >= 4 ? 4 : 3;

        /// <summary>
        /// 固定坛的档次(下标 = 香火 / 祭品, 1~3; 由地方决定, 关卡摆坛时填): 兵马数、坛期 / 契期、坛的耐久。
        /// 龙虎坛: 1 临时坛 / 2 宫观坛 / 3 城隍庙; 冥约会: 1 野契坛 / 2 会馆契坛 / 3 骨堂。兵马是地方养的, 不看召唤者的心法层数。
        /// </summary>
        public struct SiteTier { public string Name; public int Shield, Thunder, General, Bone, Shade; public float Dur, Hp; }
        public const int XiangMin = 1, XiangMax = 3;
        public static readonly SiteTier[] LonghuSite =
        {
            default,
            new SiteTier { Name = "临时坛", Shield = 3, Thunder = 2, General = 0, Dur = 36, Hp = 240 },
            new SiteTier { Name = "宫观坛", Shield = 3, Thunder = 2, General = 1, Dur = 48, Hp = 360 },
            new SiteTier { Name = "城隍庙", Shield = 4, Thunder = 3, General = 2, Dur = 60, Hp = 480 },
        };
        public static readonly SiteTier[] MingyueSite =
        {
            default,
            new SiteTier { Name = "野契坛", Bone = 5, Shade = 0, Dur = 20, Hp = 240 },
            new SiteTier { Name = "会馆契坛", Bone = 5, Shade = 2, Dur = 25, Hp = 360 },
            new SiteTier { Name = "骨堂", Bone = 6, Shade = 3, Dur = 30, Hp = 480 },
        };
        /// <summary>
        /// 随身临时坛的实体(Sim.Fulu.Site.cs PlaceTempAltar): 法扇召将 = 身后 TempBack 米插一面令旗(底座见方 FlagW、高 FlagH、耐久 FlagHp);
        /// 黄铜瓶立契 = 瓶子立在身后 TempBack 米(见方 BottleW、高 BottleH、耐久 BottleHp)。挡人挡剑, 敌方打坏了 = 兵马散 / 契断照常结账。耐久都低于香火 1 的固定坛(240)。
        /// 身后 2 米同固定坛的摆法(神案中心在坛前站位点后 1.7 米): 雷部(阵形里排在站位点后 1.4 米)站在人和令旗之间。
        /// </summary>
        public const float TempBack = 2f, FlagW = .5f, FlagH = 1.8f, FlagHp = 120, BottleW = .45f, BottleH = .6f, BottleHp = 90;
        public static SiteTier Tier(bool yin, int xiang) { int i = Math.Max(XiangMin, Math.Min(XiangMax, xiang)); return yin ? MingyueSite[i] : LonghuSite[i]; }
    }

    public partial class Loadout
    {
        /// <summary>龙虎坛: 都功印·召将(不占位) / 五雷符(神通)。冥约会: 黄铜瓶·立契(不占位) / 勾魂符(神通)。</summary>
        public bool Zhaojiang, Wulei, Liqi, Gouhun;
    }

    public partial class Actor
    {
        // ---- 兵马自己 ----
        /// <summary>非 None = 我是符箓召来的兵马(Summoner = 施法者)。</summary>
        public FlTroop FlKind;
        public float FlAtkCd, FlPickT, FlRiotT, FlAng; public int FlSlot, FlSlotN;
        /// <summary>中坛兵马的五行(None = 不会; 按召唤者门派查 FuluTune.SectWx) / 放五行的冷却。</summary>
        public Wx FlWx; public float FlWxCd;
        /// <summary>非空 = 我是这个人请下来的上坛天将(一名修士, 由 AiBrain 驱动; 不是兵马, FlKind = None)。FlLifeT = 还能留几秒(到时回天)。</summary>
        public Actor FlHeavenOf; public float FlLifeT;
        // ---- 施法者 ----
        public readonly List<Actor> FlTroops = new List<Actor>();
        public float FlSummonCd, FlCastT, FlTalCd, FlLeaveT, FlAltarT, FlPactT, FlDebt, FlOrderT, FlMarkT, FlAiT, FlChkT, FlHitT;
        /// <summary>这一次坛期 / 契期的总长、召将 / 立契冷却的总长(HUD 画进度用; 法扇与法坛不一样长)。</summary>
        public float FlDurMax, FlCdMax;
        public bool FlAltarOn; public Vec3 FlAltar; public Actor FlOrder, FlMark;
        /// <summary>正在用的固定坛(法坛 / 契坛; null = 法扇 / 黄铜瓶) / 读条中要开的坛 / AI 正走去的坛。</summary>
        public FlSite FlSite, FlCastSite, FlGoSite;
    }

    public partial class Sim
    {
        public const string FlTroopKind = "fulu_troop";
        public static bool IsFuluTroop(Actor a) => a != null && a.FlKind != FlTroop.None;
        /// <summary>符箓的目标: 活着的修士(不是幻影/兵马/凡人兵)。</summary>
        public static bool FuluFoe(Actor B) => B != null && !B.Dead && !B.Gone && !B.Phantom && B.Realm > 0 && !IsMortalSoldier(B);

        class FlShot { public byte Kind; public Vec3 P, V; public float T, R, Dmg, TrailT; public Actor Owner, Caster, Tgt; public Team Team; }
        readonly List<Actor> _flCasters = new List<Actor>(), _flRemove = new List<Actor>();
        readonly List<FlShot> _flShots = new List<FlShot>();
        /// <summary>测试/HUD 用: 当前飞着或在预警的符/雷数。</summary>
        public int FuluShotCount => _flShots.Count;

        void FlTrack(Actor A) { if (!_flCasters.Contains(A)) _flCasters.Add(A); }

        // ================= 按键(玩家与 AI 同一套) =================
        /// <summary>「[」: 龙虎坛 召将 / 冥约会 立契(契期内再按 = 收兵结账)。</summary>
        public void KeyFuluSummon(Actor P)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P.Dead) return;
            var L = P.Loadout;
            if (L.Liqi) { if (P.FlPactT > 0) FuluSettle(P, "收兵"); else StartPact(P); }
            else if (L.Zhaojiang) StartSummon(P);
            else Text(P.Chest, "未装备召兵之符", "hurt");
        }

        /// <summary>「]」: 五雷符 / 勾魂符, 打锁定目标; 没锁定时打准星前方最近的敌方修士。</summary>
        public void KeyFuluTalisman(Actor P)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P.Dead) return;
            var L = P.Loadout; if (!L.Wulei && !L.Gouhun) { Text(P.Chest, "未装备符", "hurt"); return; }
            var t = TalismanTarget(P, L.Wulei ? FuluTune.WuleiRange : FuluTune.GouhunRange);
            if (L.Wulei) CastWulei(P, t); else CastGouhun(P, t);
        }

        Actor TalismanTarget(Actor P, float range)
        {
            if (P.Lock != null && LockValid(P, P.Lock) && FuluFoe(P.Lock)) return P.Lock;
            Vec3 aim = P.AimDir; Actor best = null; float bs = 1e9f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Team == P.Team || B.Hid || !FuluFoe(B)) continue;
                Vec3 d = B.Chest - P.Chest; float l = d.Length; if (l > range || l < .1f) continue;
                float c = d.Dot(aim) / l; if (c < .9f) continue;
                float sc = l * (2 - c); if (sc < bs) { bs = sc; best = B; }
            }
            return best;
        }

        bool FlCdText(Actor A, float cd, string what)
        {
            if (cd <= 0) return false;
            if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, what + "冷却 " + MathF.Ceiling(cd) + "秒", "hurt"); A.NoManaT = Time; }
            return true;
        }

        // ================= 龙虎坛 · 召将(站在法坛前 = 都功印开坛; 否则 = 法扇就地立临时坛场) =================
        public bool StartSummon(Actor A)
        {
            if (!A.Loadout.Zhaojiang || A.Dead || A.Gone || A.Phantom || Mode != GameMode.Fight || A.FlCastT > 0) return false;
            if (A.FlAltarOn) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "坛已立", "hurt"); A.NoManaT = Time; } return false; }
            if (FlCdText(A, A.FlSummonCd, "召将")) return false;
            if (A.Stagger > 0 || A.CtlW != null) return false;
            if (A.Ling < FuluTune.SummonCost) { NoMana(A); return false; }
            var site = FuluSiteAt(A, FuluTune.AltarNear);
            float cast = site != null ? FuluTune.AltarCast : FuluTune.SummonCast;
            A.Ling -= FuluTune.SummonCost; A.FlCastT = cast; A.RootT = MathF.Max(A.RootT, cast);
            A.FlCastSite = site; if (site != null) site.User = A;      // 读条时就占住这座坛(别人不能同时开)
            FlTrack(A); Text(A.Chest, site != null ? "都功印·开坛" : "法扇·立坛", "stun"); Sfx("cue"); Events.FuluCast(A, 0);
            return true;
        }

        void PlantAltar(Actor A)
        {
            var site = A.FlCastSite; A.FlCastSite = null;
            if (site != null && (site.Down || site.User != A)) site = null;      // 读条时坛被打坏了: 按法扇出(法力已付)
            A.FlAltarOn = true; A.FlLeaveT = 0; A.FlSite = site;
            int ns, nt, ng = 0;
            if (site != null)
            {
                var tr = FuluTune.Tier(false, site.Xiang);
                ns = tr.Shield; nt = tr.Thunder; ng = tr.General;
                A.FlAltar = site.Pos; A.FlAltarT = A.FlDurMax = tr.Dur; A.FlSummonCd = A.FlCdMax = FuluTune.AltarCd;
            }
            else
            {
                FuluTune.LonghuCount(GongfaLv(A, "mengwei"), out ns, out nt);
                A.FlSite = PlaceTempAltar(A);      // 法扇: 身后插一面令旗(实体; 阵形 / 守坛之戒以旗前站位点为中心, 同固定坛; 打折了兵马散; Sim.Fulu.Site.cs)
                A.FlAltar = A.FlSite.Pos; A.FlAltarT = A.FlDurMax = FuluTune.SummonDur; A.FlSummonCd = A.FlCdMax = FuluTune.SummonCd;
            }
            for (int i = 0; i < ns; i++) SpawnTroop(A, FlTroop.Shield, i, ns);
            for (int i = 0; i < ng; i++) SpawnTroop(A, FlTroop.General, i, ng);
            for (int i = 0; i < nt; i++) SpawnTroop(A, FlTroop.Thunder, i, nt);
            int nh = site != null && ShangtanReady(site) ? FuluTune.HeavenN : 0;      // 上坛: 只有设了「能请上坛」的坛, 且这座坛的上坛冷却好了
            if (nh > 0) { site.ShangReadyT = Time + FuluTune.HeavenCd; for (int i = 0; i < nh; i++) SpawnHeaven(A, i, nh); }
            Burst(A.FlAltar + new Vec3(0, .3f, 0), 0xffd860, site != null ? 50 : 30, 6, .8f, .9f); Sfx("blink");
            Events.FuluAltar(A, true);
            if (A.IsPlayer) Events.Banner(site != null ? "五营兵马 · " + FuluTune.Tier(false, site.Xiang).Name + (nh > 0 ? " · 天将临坛" : "") : "五营兵马", 1);
        }

        /// <summary>这座坛现在请不请得下天将: 设了能请上坛(Shangtan), 上坛冷却已过。</summary>
        public bool ShangtanReady(FlSite s) => s != null && s.Shangtan && !s.Yin && !s.Temp && Time >= s.ShangReadyT;

        /// <summary>
        /// 上坛 · 请下一位天将: 一名修士(按修士白板: 召唤者的境界与小境界、不带心法; 带 FuluTune.HeavenLoadout 的法宝), 由 AiBrain 驱动,
        /// 在坛周 SiteTroopLeash 米内作战(跟随圈, FlCasterTick 每帧刷新锚点)。和兵马一样随坛散、坛毁散、施法者倒下散; 另有 HeavenDur 秒的留坛时限。
        /// 不是兵马(FlKind = None, 不是幻影): 能被锁定、能格挡、有护体真气、算在场的修士(同修士一样被打死); 不计入 FuluTune.MaxTroops。
        /// </summary>
        Actor SpawnHeaven(Actor A, int i, int n)
        {
            Vec3 fwd = FacingOf(A), side = new Vec3(fwd.Z, 0, -fwd.X); float off = (i - (n - 1) * .5f) * 2.2f;
            Vec3 p = A.FlAltar + fwd * 3.4f + side * off + new Vec3(0, .4f, 0);
            int r = Math.Max(1, Math.Min(T.REALMS.Count - 1, A.Realm)), st = Math.Max(0, Math.Min(T.STAGES.Count - 1, A.Stage));
            var spec = new ActorSpec
            {
                Kind = FuluTune.HeavenKind, Name = FuluTune.HeavenName, Look = FuluTune.HeavenLook, Team = A.Team, Realm = r, Stage = st, Evil = false, Fly = true, HbR = .5f,
                X = p.X, Y = p.Y, Z = p.Z, Loadout = FuluTune.HeavenLoadout(),
                Ai = new AiState { Skill = FuluTune.HeavenSkill, Sense = true, CanFly = true, Want = 9, AtkMin = 1.4f, AtkMax = 2.8f, WaveP = .2f, DefP = 1 },
            };
            var h = SpawnUnit(spec);      // CreateActor → CalcStats: 气血 / 法力 / 护体真气 / 速度都是这一境界小境界的白板
            h.FlHeavenOf = A; h.FlLifeT = FuluTune.HeavenDur; h.Yaw = A.Yaw;
            FlHeavenTether(h, A);
            A.FlTroops.Add(h);
            Burst(h.Chest, 0xfff0a0, 40, 9, .9f, 1.2f); Text(h.Chest + new Vec3(0, .6f, 0), "天将临坛", "stun");
            Events.FuluHeaven(h, true);
            return h;
        }

        /// <summary>天将的跟随圈: 锚点 = 坛前站位点, 半径 = 法坛接敌范围(同兵马只在坛周接敌, 不追逃兵)。</summary>
        void FlHeavenTether(Actor h, Actor M)
        {
            var ai = h.Ai; if (ai == null || M == null) return;
            ai.TetherC = M.FlAltar; ai.TetherGo = M.FlAltar; ai.TetherV = Vec3.Zero; ai.TetherR = FuluTune.SiteTroopLeash; ai.TetherT = .5f;
        }

        /// <summary>收坛: breach = 犯戒(冷却加罚)。</summary>
        void EndAltar(Actor A, bool breach)
        {
            if (!A.FlAltarOn) return;
            A.FlAltarOn = false; A.FlAltarT = 0; A.FlOrder = null; A.FlOrderT = 0;
            FlReleaseSite(A);
            for (int i = A.FlTroops.Count - 1; i >= 0; i--) FlDisperse(A.FlTroops[i], false);
            if (breach) { A.FlSummonCd += FuluTune.BreachCd; A.FlCdMax += FuluTune.BreachCd; Text(A.Chest, "离坛犯戒·兵马散", "hurt"); if (A.IsPlayer) Events.Hint("离坛太远, 兵马散了 · 召将冷却 +" + (int)FuluTune.BreachCd + " 秒", 2f); }
            Events.FuluAltar(A, false);
        }

        // ================= 冥约会 · 立契 =================
        public bool StartPact(Actor A)
        {
            if (!A.Loadout.Liqi || A.Dead || A.Gone || A.Phantom || Mode != GameMode.Fight || A.FlCastT > 0 || A.FlPactT > 0) return false;
            if (FlCdText(A, A.FlSummonCd, "立契")) return false;
            if (A.Stagger > 0 || A.CtlW != null) return false;
            if (A.Ling < FuluTune.PactDown) { NoMana(A); return false; }
            var site = FuluSiteAt(A, FuluTune.AltarNear);
            A.Ling -= FuluTune.PactDown; A.FlCastT = site != null ? FuluTune.SitePactCast : FuluTune.PactCast;
            if (site != null) { A.RootT = MathF.Max(A.RootT, A.FlCastT); A.FlCastSite = site; site.User = A; Text(A.Chest, "契坛·签契", "stun"); }      // 在契坛签契要站定 1 秒
            FlTrack(A); Sfx("cue"); Events.FuluCast(A, 1);
            return true;
        }

        void OpenPact(Actor A)
        {
            var site = A.FlCastSite; A.FlCastSite = null;
            if (site != null && (site.Down || site.User != A)) site = null;
            A.FlSite = site; A.FlDebt = MathF.Round(A.MaxLing * FuluTune.PactDebtK);      // 欠债规矩坛瓶一样: 最大法力 × 30%
            int n, ns = 0;
            if (site != null) { var tr = FuluTune.Tier(true, site.Xiang); n = tr.Bone; ns = tr.Shade; A.FlPactT = A.FlDurMax = tr.Dur; A.FlSummonCd = A.FlCdMax = FuluTune.SitePactCd; }
            else { n = FuluTune.BoneCount(GongfaLv(A, "mingqi")); A.FlSite = PlaceTempAltar(A); A.FlPactT = A.FlDurMax = FuluTune.PactDur; A.FlSummonCd = A.FlCdMax = FuluTune.PactCd; }
            for (int i = 0; i < n; i++) SpawnTroop(A, FlTroop.Bone, i, n + ns);
            for (int i = 0; i < ns; i++) SpawnTroop(A, FlTroop.Shade, n + i, n + ns);
            Text(A.Chest, "立契 · 欠 " + (int)A.FlDebt, "stun"); Burst(site != null ? site.Pos + new Vec3(0, 1, 0) : A.Chest, 0xb8c8a0, site != null ? 45 : 30, 7, .8f, .8f); Sfx("blink");
            if (A.IsPlayer) Events.Banner(site != null ? "骨军 · " + FuluTune.Tier(true, site.Xiang).Name : "骨军", 1);
        }

        /// <summary>契满 / 收兵 / 骨卒尽散 / 契坛被毁: 结账。欠的先从法力里扣, 法力不够的骨军反咬主人(扣气血, 不致死: 至少留 1 点)。</summary>
        public void FuluSettle(Actor A, string why)
        {
            if (A.FlPactT <= 0 && A.FlDebt <= 0) return;
            float d = MathF.Max(0, A.FlDebt); A.FlDebt = 0; A.FlPactT = 0;
            FlReleaseSite(A);
            for (int i = A.FlTroops.Count - 1; i >= 0; i--) FlDisperse(A.FlTroops[i], false);
            if (A.Dead) return;
            if (d <= 0) { Text(A.Chest, why + " · 契清", "stun"); return; }
            float pay = MathF.Min(MathF.Max(0, A.Ling), d); A.Ling -= pay; d -= pay;
            if (d > 0)
            {
                float hp = MathF.Min(d, A.Hp - 1);
                if (hp > 0) { A.Hp -= hp; Text(A.Chest, "骨军收债 -" + (int)MathUtil.JsRound(hp), "hurt"); Burst(A.Chest, 0xb8c8a0, 24, 6, .5f, .6f); Sfx("hurt"); if (A.IsPlayer) DoShake(.35f); }
            }
            else Text(A.Chest, why + " · 付契 " + (int)MathUtil.JsRound(pay) + " 法力", "qi");
        }

        // ================= 兵马 =================
        Actor SpawnTroop(Actor A, FlTroop kind, int i, int n)
        {
            var sp = FuluTune.Of(kind); bool yin = FuluTune.IsYin(kind);
            Vec3 fwd = FacingOf(A), side = new Vec3(fwd.Z, 0, -fwd.X); float off = (i - (n - 1) * .5f) * 1.7f;
            Vec3 c0 = yin ? (FixedSiteOf(A) != null ? A.FlSite.Pos : A.Pos) : A.FlAltar;      // 阴兵从主人身边 / 契坛前爬出来; 护坛兵、雷兵在坛前成阵
            Vec3 p = yin ? c0 + new Vec3(MathF.Cos(i * 6.283f / n) * 1.6f, 1.2f, MathF.Sin(i * 6.283f / n) * 1.6f)
                : c0 + fwd * FlRow(kind) + side * off + new Vec3(0, .2f, 0);
            var spec = new ActorSpec
            {
                Kind = FlTroopKind, Name = sp.Name, Look = sp.Look, Team = A.Team, Realm = A.Realm, Stage = 0, Evil = A.Evil, Fly = true, HbR = sp.HbR,
                X = p.X, Y = p.Y, Z = p.Z, Loadout = Gear.Empty(),
            };
            var t = SpawnUnit(spec); t.Ai = null;      // 不走 AiBrain: 由 FuluDrive 驱动
            t.Summoner = A; t.FlKind = kind; t.Sect = A.Sect; t.FlSlot = i; t.FlSlotN = n; t.FlAng = i * 6.283f / n;
            int r = Math.Max(0, Math.Min(T.REALMS.Count - 1, A.Realm));
            t.MaxHp = MathF.Max(1, MathUtil.JsRound(T.REALMS[r].Hp * sp.HpK)); t.Hp = t.MaxHp; t.MaxQi = 0; t.Qi = 0; t.MaxLing = 0; t.Ling = 0;
            t.FlWx = sp.WxOk ? FuluTune.WxOf(A.Sect) : Wx.None;      // 中坛兵马的五行按召唤者门派(FuluTune.SectWx); 表里没有的门派不会
            if (t.FlWx != Wx.None) { t.MaxLing = MathUtil.JsRound(T.REALMS[r].Ling * sp.LingK); t.Ling = t.MaxLing; t.FlWxCd = FuluTune.TroopWxFirst; }
            t.Yaw = A.Yaw; t.FlAtkCd = .4f + Rng.Next() * .6f;
            A.FlTroops.Add(t);
            Burst(t.Chest, yin ? 0xb8c8a0 : 0xffd860, 14, 4, .6f, .7f);
            return t;
        }

        /// <summary>坛前成阵的排: 护坛兵在前 2.4 米, 神将在护坛兵身后半步(顶上去时比护坛兵快), 雷兵在坛后 1.4 米。</summary>
        static float FlRow(FlTroop k) => k == FlTroop.Shield ? 2.4f : k == FlTroop.General ? 1.2f : -1.4f;

        /// <summary>兵马散去(被打散 / 收兵 / 犯戒): 当场标死, 下一帧从场上清掉。</summary>
        void FlDisperse(Actor t, bool shattered)
        {
            if (t == null || _flRemove.Contains(t)) return;
            t.Dead = true; t.Gone = true; t.Hp = 0; t.ShieldUp = false; t.Target = null;
            Burst(t.Chest, FuluTune.IsYin(t.FlKind) ? 0xb8c8a0 : 0xffd860, shattered ? 18 : 10, shattered ? 6 : 3, .6f, .6f);
            if (shattered) Sfx("shatter");
            _flRemove.Add(t);
            t.Summoner?.FlTroops.Remove(t);
            if (t.FlHeavenOf != null) { t.FlHeavenOf.FlTroops.Remove(t); Events.FuluHeaven(t, false); }      // 上坛天将(不是幻影, 没有 Summoner)
        }

        /// <summary>伤害钩子(Sim.Hooks.cs, 在 FengyuDamage 之后): 护坛兵 / 神将正面举盾减伤; 兵马致命一击直接散去(不走 KillActor, 不算击杀)。上坛天将是修士, 不走这里。</summary>
        float FuluDamage(Actor B, float dmg, Vec3 from)
        {
            if (dmg <= 0 || B.FlKind == FlTroop.None) return dmg;
            if (B.FlKind == FlTroop.Shield || B.FlKind == FlTroop.General)
            {
                Vec3 to = from - B.Chest; to.Y = 0; float l = to.Length;
                if (l > .05f && FacingOf(B).Dot(to / l) > .34f) dmg *= FuluTune.Of(B.FlKind).FrontK;
            }
            if (dmg >= B.Hp) { Text(B.Chest, B.FlKind == FlTroop.Bone ? "骨散" : B.FlKind == FlTroop.Shade ? "影散" : "兵散", "stun"); FlDisperse(B, true); return 0; }
            return dmg;
        }

        /// <summary>UpdateEnemies 钩子: 兵马不走 AiBrain, 在这里决策并移动。返回 true = 已处理。</summary>
        bool FuluDrive(Actor A, float dt)
        {
            if (A.FlKind == FlTroop.None) return false;
            FlTroopStep(A, dt);
            MoveActor(A, A.Mv, false, dt);
            return true;
        }

        /// <summary>UpdateEnemies 钩子(AiBrain.Think 之后): 立了坛的 AI 不离坛太远(守坛之戒, 规则与玩家相同, 这里只是 AI 的走位)。</summary>
        void FuluSteer(Actor A)
        {
            if (A.Ai == null || A.IsPlayer) return;
            if (FlSiteSteer(A)) return;      // AI 正走去坛前开坛(Sim.Fulu.Site.cs)
            if (!A.FlAltarOn) return;
            Vec3 d = A.FlAltar - A.Pos; d.Y = 0; float l = d.Length, keep = FuluTune.AltarLeash * .6f;
            if (l <= keep) return;
            float k = MathUtil.Clamp((l - keep) / 5f, 0, 1); Vec3 back = d / l;
            A.Mv = new Vec3(MathUtil.Lerp(A.Mv.X, back.X, k), A.Mv.Y, MathUtil.Lerp(A.Mv.Z, back.Z, k));
            if (k > .5f) A.WantDash = false;
        }

        static Vec3 Flat(Vec3 v) { v.Y = 0; float l = v.Length; return l > 1e-4f ? v / l : Vec3.Zero; }

        /// <summary>坛的朝向: 坛 → 令所指 / 施法者的目标; 都没有就用施法者朝向。</summary>
        Vec3 AltarFront(Actor M)
        {
            Actor f = M.FlOrderT > 0 && M.FlOrder != null && !M.FlOrder.Dead ? M.FlOrder : M.IsPlayer ? M.Lock : M.Target;
            Vec3 d = f != null && !f.Dead ? Flat(f.Pos - M.FlAltar) : Vec3.Zero;
            return d.LengthSq > .5f ? d : FacingOf(M);
        }

        void FlTroopStep(Actor A, float dt)
        {
            var M = A.Summoner; var sp = FuluTune.Of(A.FlKind); A.ShieldUp = false; A.WantLand = false; A.WantDash = false;
            if (!A.Fly) { A.Fly = true; A.OnGround = false; }
            if (A.FlAtkCd > 0) A.FlAtkCd -= dt;
            if (A.FlWxCd > 0) A.FlWxCd -= dt;
            bool riot = A.FlRiotT > 0;
            if (riot) { A.FlRiotT -= dt; if (A.FlRiotT <= 0) { FlDisperse(A, true); A.Mv = Vec3.Zero; return; } }
            bool yin = FuluTune.IsYin(A.FlKind);
            bool bound = riot || (M != null && (yin ? M.FlPactT > 0 : M.FlAltarOn));      // 契还在 / 坛还在
            if (!bound) { FlDisperse(A, false); A.Mv = Vec3.Zero; return; }
            A.FlPickT -= dt;
            if (A.FlPickT <= 0 || A.Target == null || A.Target.Dead || A.Target.Gone) { A.FlPickT = .4f + Rng.Next() * .25f; A.Target = FlPick(A, M, riot); }
            var T2 = A.Target; Vec3 goal; Vec3 mv = Vec3.Zero;
            if (yin)
            {
                if (T2 != null)
                {
                    A.FlAng += dt * 2.2f;
                    goal = T2.Pos + new Vec3(MathF.Cos(A.FlAng) * 1.1f, .9f, MathF.Sin(A.FlAng) * 1.1f);
                    if (A.FlAtkCd <= 0 && A.Stagger <= 0 && HbDist(A, T2) < sp.Reach) { FlMelee(A, T2, sp); A.FlAtkCd = sp.Cd * Rng.Range(.85f, 1.15f); }
                }
                else if (!riot && FixedSiteOf(M) != null) { A.FlAng += dt * .9f; goal = M.FlSite.Pos + new Vec3(MathF.Cos(A.FlAng) * 2.6f, 1.6f, MathF.Sin(A.FlAng) * 2.6f); }      // 契坛的阴兵守在坛边
                else if (!M.Dead) { A.FlAng += dt * .9f; goal = M.Pos + new Vec3(MathF.Cos(A.FlAng) * 2.2f, 1.6f, MathF.Sin(A.FlAng) * 2.2f); }
                else goal = A.Pos;
            }
            else
            {
                Vec3 C = M.FlAltar, fwd = AltarFront(M), side = new Vec3(fwd.Z, 0, -fwd.X);
                float off = (A.FlSlot - (A.FlSlotN - 1) * .5f) * 1.7f, leash = FixedSiteOf(M) != null ? FuluTune.SiteTroopLeash : FuluTune.TroopLeash;
                Vec3 slot = C + fwd * FlRow(A.FlKind) + side * off;
                if (A.FlKind == FlTroop.Shield || A.FlKind == FlTroop.General)
                {
                    if (T2 != null)
                    {
                        Vec3 dir = Flat(T2.Pos - A.Pos); goal = T2.Pos - dir * 1.3f + side * (off * .4f); goal.Y = T2.Pos.Y;
                        Vec3 rel = goal - C; rel.Y = 0; float rl = rel.Length; if (rl > leash) { goal.X = C.X + rel.X / rl * leash; goal.Z = C.Z + rel.Z / rl * leash; }
                        if (A.FlAtkCd <= 0 && A.Stagger <= 0 && HbDist(A, T2) < sp.Reach) { FlMelee(A, T2, sp); A.FlAtkCd = sp.Cd * Rng.Range(.9f, 1.1f); }
                    }
                    else goal = slot;
                    if (A.FlWx != Wx.None && A.FlWxCd <= 0) FlTroopWx(A, M, T2);      // 中坛神将: 五行神通(基础五行诀的「放」)
                }
                else
                {
                    goal = slot;
                    if (T2 != null)
                    {
                        float d = A.Chest.DistanceTo(T2.Chest);
                        goal.Y = MathF.Max(C.Y, T2.Pos.Y - 2f);
                        if (A.FlAtkCd <= 0 && A.Stagger <= 0 && d <= sp.Range) { FlBolt(A, M, T2, 1, sp.Warn, sp.R, T.Sword.Dmg * sp.DmgK); A.FlAtkCd = sp.Cd * Rng.Range(.9f, 1.15f); }
                    }
                }
            }
            Vec3 g = goal - A.Pos; float gl = g.Length;
            if (gl > .05f) mv = g / gl * (MathUtil.Clamp(gl / 1.5f, .2f, 1f) * sp.SpdK);
            A.Mv = mv;
            Vec3 face = T2 != null ? T2.Pos - A.Pos : yin || M == null ? g : AltarFront(M);
            if (face.X * face.X + face.Z * face.Z > .01f) A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(face.X, face.Z), 1 - MathF.Exp(-dt * 8));
        }

        /// <summary>
        /// 兵马的目标(每 .4~.65 秒重选): 令(五雷符所指) / 勾魂所指优先; 护坛兵、雷兵、神将只认坛周的、近的先打(修士优先于兵马);
        /// 骨卒专咬气血比例最低的(主人 30 米内)。乱咬(主人死后): 身边 12 米内谁都咬, 不分敌我。
        /// </summary>
        Actor FlPick(Actor A, Actor M, bool riot)
        {
            bool bone = FuluTune.IsYin(A.FlKind), site = !riot && M != null && FixedSiteOf(M) != null;
            Vec3 C = bone ? (site ? M.FlSite.Pos + new Vec3(0, 1, 0) : M != null && !M.Dead && !riot ? M.Chest : A.Chest) : M.FlAltar;
            float leash = site ? FuluTune.SiteTroopLeash : FuluTune.TroopLeash;
            float R = riot ? 12f : bone ? (site ? FuluTune.SiteBoneR : 30f) : A.FlKind == FlTroop.Thunder ? leash + FuluTune.Thunder.Range * .5f : leash + 3;
            if (!riot && M != null)
            {
                Actor f = !bone && M.FlOrderT > 0 ? M.FlOrder : bone && M.FlMarkT > 0 ? M.FlMark : null;
                if (f != null && f.Team != A.Team && FuluFoe(f) && !f.Hid && (f.Chest - C).LengthSq < R * R) return f;
            }
            Actor best = null; float bs = 1e9f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B == A || B.Dead || B.Gone || B.Hid) continue;
                bool troop = B.FlKind != FlTroop.None;
                if (riot) { if (B == M || (troop && B.Summoner == M)) continue; }
                else if (B.Team == A.Team) continue;
                if (!troop && !FuluFoe(B)) continue;
                float d2 = (B.Chest - C).LengthSq; if (d2 > R * R) continue;
                float sc = bone ? (troop ? 1.5f : B.Hp / MathF.Max(1, B.MaxHp)) + MathF.Sqrt(d2) * .01f
                    : (B.Chest - A.Chest).Length + (troop ? 3 : 0);
                if (sc < bs) { bs = sc; best = B; }
            }
            return best;
        }

        /// <summary>防御法宝挡符箓/兵马: facing = 要朝向来源(戟/咬/勾魂符); 雷从头顶落, 举着就挡。返回 true = 挡下(余势照常破防)。</summary>
        bool FlBlocked(Actor B, Actor src, float baseDmg, float raw, Vec3 at, bool facing, bool canPerfect)
        {
            if (!B.ShieldUp || B.Dead || B.FlKind != FlTroop.None) return false;
            if (facing && src != null && !GuardCovers(B, src)) return false;
            var F = FabOf(B); var d = DefObjOf(B); B.NBlock++; if (B.DefKind == DefKind.Qi) B.Def.Qi.Pulse = .2f;
            if (canPerfect && F.Perfect && (B.ShieldT <= WinOf(B) || B.Grace > 0))
            {
                ParryOK(B, at, "精防");
                if (src != null && src.FlKind == FlTroop.Bone) FlDisperse(src, true); else if (src != null && src.FlKind != FlTroop.None) { src.Stagger = MathF.Max(src.Stagger, .8f); src.FlAtkCd += 1f; }      // 精防: 骨卒一碰就散, 其余兵马(含神将、影卒)被震住
                return true;
            }
            Text(at, "挡", "clash"); BlockSfx(B); B.Ling -= baseDmg * F.BlockK * CostK(d.Q) * .6f;
            BreakThrough(B, raw, DefHit(B, d, F.WearN * .5f, src != null ? MathF.Max(.1f, src.St.Pow) : 1), at);
            if (B.Ling < 0) { B.Ling = 0; ShieldBreak(B); }
            return true;
        }

        /// <summary>护坛兵出戟 / 神将挥鞭 / 骨卒扑咬(贴身一下, 不是飞行法宝)。骨卒造成的伤害抵欠债; 咬死修士 = 契成, 欠债清零。</summary>
        void FlMelee(Actor A, Actor B, FuluTune.TroopSpec sp)
        {
            var M = A.Summoner; float k = sp.DmgK; bool yin = FuluTune.IsYin(A.FlKind);
            if (yin && M != null && M.FlMark == B && M.FlMarkT > 0) k *= FuluTune.MarkBiteK;
            float baseD = T.Sword.Dmg * k, raw = baseD * RealmDmgK(A, B) / MathF.Max(.1f, B.St.Pow); Vec3 mp = (A.Chest + B.Chest) * .5f;
            A.Yaw = MathUtil.LookYaw(B.Pos.X - A.Pos.X, B.Pos.Z - A.Pos.Z);
            Sfx(yin ? "swish" : "slash");
            if (FlBlocked(B, A, baseD, raw, mp, true, true)) return;
            bool cult = !IsFuluTroop(B);
            if (!HurtActor(B, raw, A.Chest)) return;
            Burst(B.Chest, yin ? 0xb8c8a0 : 0xffd860, 8, 5, .3f, .4f);
            if (yin && M != null && M.FlPactT > 0 && A.FlRiotT <= 0)
            {
                M.FlDebt = MathF.Max(0, M.FlDebt - raw);
                if (cult && B.Dead && M.FlDebt > 0) { M.FlDebt = 0; Text(M.Chest, "契成 · 债清", "stun"); }
            }
        }

        /// <summary>中坛兵马会五行(WxCanUse 放行它们, Sim.Wuxing.cs): 有五行、不是乱咬中的阴兵。</summary>
        public static bool FlTroopWxOk(Actor A) => A != null && A.FlKind != FlTroop.None && A.FlWx != Wx.None && A.FlRiotT <= 0;

        /// <summary>
        /// 中坛兵马的五行神通: 用基础五行诀的「放」(Sim.Wuxing.Cast.cs WxCast), 敌我同一套规则——付同样的法力、走同样的飞行 / 命中 / 定身 / 点燃 / 土墙 / 回血。
        /// 这一行养在体内(FlWx, 按召唤者门派), 不摄取: 出手那一刻把它当作身前的一团放出去(白板, 不化)。放完冷却 FuluTune.TroopWxCd 秒。
        /// 怎么用(兵马的本能, 不是规则): 金 / 木 / 火打当前目标(要是修士; 木的定身只定得住脚踏实地的, 目标腾空就不放), 在这一行射程的 85% 内;
        /// 水给 60% 气血以下的自己人(施法者、同坛兵马、自己)回血; 土在目标 5~25 米时朝它立墙。
        /// </summary>
        void FlTroopWx(Actor A, Actor M, Actor T2)
        {
            var el = A.FlWx; if (A.Stagger > 0 || A.WxEl != Wx.None) return;
            float cost = WX.CastCost.TryGetValue(el, out var c) ? c : 5;
            if (A.Ling < cost) { A.FlWxCd = .5f; return; }
            Actor tgt = null; Vec3 aim = A.Chest;
            bool foe = T2 != null && FuluFoe(T2) && T2.Team != A.Team && !T2.Hid;
            float d = foe ? A.Chest.DistanceTo(T2.Chest) : 999;
            switch (el)
            {
                case Wx.Water:
                    {
                        float best = .6f;
                        void Try(Actor B) { if (B == null || B.Dead || B.Gone || B.MaxHp <= 0 || B.Chest.DistanceTo(A.Chest) > WX.HealRange || B.WxHealT > 0) return; float f = B.Hp / B.MaxHp; if (f < best) { best = f; tgt = B; } }
                        Try(A); if (M != null) { Try(M); foreach (var t in M.FlTroops) Try(t); }
                        if (tgt == null) return;
                        aim = tgt.Chest; break;
                    }
                case Wx.Earth: if (!foe || d < 5 || d > 25) return; tgt = T2; aim = T2.Chest; break;
                default:
                    {
                        float range = el == Wx.Metal ? WX.NeedleRange : el == Wx.Wood ? WX.VineRange : WX.FireRange;
                        if (!foe || d > range * .85f || (el == Wx.Wood && T2.Fly)) return;
                        tgt = T2; aim = T2.Chest; break;
                    }
            }
            A.WxEl = el; A.WxForm = WxForm.Plain; A.WxN = 1; A.WxAmt = 1; A.WxHoldT = WX.HoldT;      // 体内的一团, 当场放
            bool ok = WxCast(A, tgt, aim);
            if (!ok) { A.WxEl = Wx.None; A.WxN = 0; A.WxAmt = 0; A.WxHoldT = 0; }
            A.FlWxCd = ok ? FuluTune.TroopWxCd : .5f;
        }

        // ================= 符 =================
        public bool CastWulei(Actor A, Actor tgt)
        {
            if (!A.Loadout.Wulei || A.Dead || A.Gone || A.Phantom || Mode != GameMode.Fight || A.FlCastT > 0) return false;
            if (FlCdText(A, A.FlTalCd, "五雷符")) return false;
            if (!FuluFoe(tgt) || tgt.Team == A.Team) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "无目标", "hurt"); A.NoManaT = Time; } return false; }
            if (tgt.Chest.DistanceSq(A.Chest) > FuluTune.WuleiRange * FuluTune.WuleiRange) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "太远", "hurt"); A.NoManaT = Time; } return false; }
            if (A.Ling < FuluTune.WuleiCost) { NoMana(A); return false; }
            A.Ling -= FuluTune.WuleiCost; A.FlTalCd = FuluTune.WuleiCd; FlTrack(A);
            FlBolt(A, A, tgt, 0, FuluTune.WuleiWarn, FuluTune.WuleiR, T.Sword.Dmg * FuluTune.WuleiDmgK);
            A.FlOrder = tgt; A.FlOrderT = FuluTune.OrderT;
            Text(A.Chest, "五雷符", "stun"); Sfx("xiu"); Events.FuluCast(A, 2);
            return true;
        }

        public bool CastGouhun(Actor A, Actor tgt)
        {
            if (!A.Loadout.Gouhun || A.Dead || A.Gone || A.Phantom || Mode != GameMode.Fight || A.FlCastT > 0) return false;
            if (FlCdText(A, A.FlTalCd, "勾魂符")) return false;
            if (!FuluFoe(tgt) || tgt.Team == A.Team) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "无目标", "hurt"); A.NoManaT = Time; } return false; }
            if (tgt.Chest.DistanceSq(A.Chest) > FuluTune.GouhunRange * FuluTune.GouhunRange) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "太远", "hurt"); A.NoManaT = Time; } return false; }
            if (A.Ling < FuluTune.GouhunCost) { NoMana(A); return false; }
            A.Ling -= FuluTune.GouhunCost; A.FlTalCd = FuluTune.GouhunCd; FlTrack(A);
            Vec3 d = (tgt.Chest - A.Chest).Normalized();
            _flShots.Add(new FlShot { Kind = 2, Owner = A, Caster = A, Tgt = tgt, Team = A.Team, P = A.Chest + d * .8f, V = d * FuluTune.GouhunSpeed, T = FuluTune.GouhunLife, Dmg = T.Sword.Dmg * FuluTune.GouhunDmgK });
            Text(A.Chest, "勾魂符", "stun"); Sfx("xiu"); Events.FuluCast(A, 3);
            return true;
        }

        /// <summary>落雷预警: kind 0 = 五雷符, 1 = 雷兵掌心雷。落点 = 起手时目标的胸口(走开就躲得掉)。</summary>
        void FlBolt(Actor owner, Actor caster, Actor tgt, byte kind, float warn, float r, float dmg)
        {
            var s = new FlShot { Kind = kind, Owner = owner, Caster = caster, Tgt = tgt, Team = owner.Team, P = tgt.Chest, T = warn, R = r, Dmg = dmg };
            _flShots.Add(s); Events.FuluWarn(s.P, r, warn, kind);
        }

        void FlStrike(FlShot s)
        {
            Events.FuluStrike(s.P, s.R, s.Kind); Sfx("wave"); Burst(s.P, 0xcfe8ff, s.Kind == 0 ? 26 : 14, 9, .45f, .6f);
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Team == s.Team || B.Dead || B.Gone) continue;
                if (!IsFuluTroop(B) && !FuluFoe(B)) continue;      // 凡人兵不在契内: 符箓与兵马不伤凡人
                float dx = B.Chest.X - s.P.X, dz = B.Chest.Z - s.P.Z, rr = s.R + B.HbR, dy = B.Chest.Y - s.P.Y;
                if (dx * dx + dz * dz > rr * rr || dy < -2f || dy > 2.5f) continue;
                float baseD = s.Dmg * (FuluTune.IsYin(B.FlKind) || E5TroopYin(B) ? FuluTune.YangVsYinK : 1), raw = baseD * RealmDmgK(s.Owner, B) / MathF.Max(.1f, B.St.Pow);
                raw *= E5AreaUnits(B, s.R);      // 皇城母舰的兵马队(一个实体几十只): 雷圈罩住几只就每只各吃一份(Sim.Evil5.Troops.cs)
                if (FlBlocked(B, s.Owner, baseD, raw, B.Chest, false, false)) continue;
                if (HurtActor(B, raw, s.P + new Vec3(0, 3, 0)) && B.IsPlayer) DoShake(.3f);
            }
        }

        void FlShotStep(FlShot s, float dt)
        {
            var B = s.Tgt;
            if (B != null && !B.Dead && !B.Gone)
            {
                Vec3 want = (B.Chest - s.P).Normalized(), cur = s.V.Normalized(); float ang = MathF.Acos(MathUtil.Clamp(cur.Dot(want), -1, 1)), mx = FuluTune.GouhunTurn * dt;
                if (ang > 1e-3f) { float k = MathF.Min(1, mx / ang); s.V = Vec3.Lerp(cur, want, k).Normalized() * FuluTune.GouhunSpeed; }
            }
            s.P = s.P + s.V * dt;
            s.TrailT -= dt; if (s.TrailT <= 0) { s.TrailT = .05f; Burst(s.P, 0xd8e0b0, 2, 1, .35f, .35f); }
            if (B == null || B.Dead || B.Gone) return;
            float rr = B.HbR + .5f; if ((B.Chest - s.P).LengthSq > rr * rr) return;
            s.T = -1;      // 命中, 本帧结束
            float baseD = s.Dmg, raw = baseD * RealmDmgK(s.Owner, B) / MathF.Max(.1f, B.St.Pow);
            if (FlBlocked(B, s.Owner, baseD, raw, s.P, true, true)) { Events.FuluStrike(s.P, .6f, 2); return; }
            HurtActor(B, raw, s.Owner.Chest);
            var C = s.Caster; C.FlMark = B; C.FlMarkT = FuluTune.MarkT;
            Text(B.Chest + new Vec3(0, .4f, 0), "勾魂", "stun"); Burst(B.Chest, 0xb8c8a0, 16, 4, .6f, .6f); Events.FuluStrike(s.P, .8f, 2);
        }

        // ================= 每帧(Step 在 UpdateEnemies 之后调) =================
        void UpdateFulu(float dt)
        {
            if (_flRemove.Count > 0) { for (int i = 0; i < _flRemove.Count; i++) RemoveActor(_flRemove[i]); _flRemove.Clear(); }
            if (_flSites.Count > 0) FlSitesTick();      // 换了场景的坛清掉; 坛上的人倒了 / 走了就让出来(Sim.Fulu.Site.cs)
            if (_flCasters.Count == 0 && _flShots.Count == 0) return;
            bool fight = Mode == GameMode.Fight;
            for (int i = _flCasters.Count - 1; i >= 0; i--) if (!FlCasterTick(_flCasters[i], dt, fight)) _flCasters.RemoveAt(i);
            for (int i = _flShots.Count - 1; i >= 0; i--)
            {
                var s = _flShots[i];
                if (!fight || s.Owner == null) { _flShots.RemoveAt(i); continue; }
                if (s.Kind == 2) { FlShotStep(s, dt); s.T -= dt; if (s.T <= 0) _flShots.RemoveAt(i); continue; }
                s.T -= dt; if (s.T <= 0) { _flShots.RemoveAt(i); FlStrike(s); }
            }
        }

        /// <summary>施法者每帧: 冷却、读条、坛/契计时、守坛之戒、勾魂。返回 false = 已无任何状态, 移出名单。</summary>
        bool FlCasterTick(Actor A, float dt, bool fight)
        {
            A.FlChkT -= dt;
            if (A.FlChkT <= 0)
            {
                A.FlChkT = .5f;      // 被外部清场(换关 RemoveEnemies 等): 兵马已不在场上, 不结账直接收摊
                if (!Actors.Contains(A)) { FlReset(A); return false; }
                bool lost = false; for (int i = A.FlTroops.Count - 1; i >= 0; i--) if (!Actors.Contains(A.FlTroops[i])) { A.FlTroops.RemoveAt(i); lost = true; }
                if (lost && A.FlTroops.Count == 0) { FlReset(A); return false; }
            }
            if (!fight) { FlReset(A); return false; }
            if (A.FlSummonCd > 0) A.FlSummonCd = MathF.Max(0, A.FlSummonCd - dt);
            if (A.FlTalCd > 0) A.FlTalCd = MathF.Max(0, A.FlTalCd - dt);
            if (A.FlOrderT > 0) { A.FlOrderT -= dt; if (A.FlOrderT <= 0) A.FlOrder = null; }
            for (int i = A.FlTroops.Count - 1; i >= 0; i--) { var t = A.FlTroops[i]; if (t.Dead && !_flRemove.Contains(t)) FlDisperse(t, true); }      // 罡风/倒塌等直接 KillActor 的(上坛天将被打死也走这里)
            for (int i = A.FlTroops.Count - 1; i >= 0; i--)
            {   // 上坛天将: 留坛时限到了就回天; 否则刷新跟随圈(只在坛周作战)
                var h = A.FlTroops[i]; if (h.FlHeavenOf != A || h.Dead) continue;
                h.FlLifeT -= dt;
                if (h.FlLifeT <= 0) { Text(h.Chest, "天将回天", "stun"); FlDisperse(h, false); }
                else FlHeavenTether(h, A);
            }
            bool down = A.Dead || A.Gone;
            if (A.FlCastT > 0)
            {
                if (down || A.Stagger > 0 || (A.FlCastSite != null && A.FlCastSite.Down))
                {
                    A.FlCastT = 0; if (A.FlCastSite != null && A.FlCastSite.User == A) A.FlCastSite.User = null; A.FlCastSite = null;
                    if (!down) { Text(A.Chest, "符被打断", "hurt"); A.FlSummonCd = MathF.Max(A.FlSummonCd, 3f); A.FlCdMax = MathF.Max(A.FlCdMax, 3f); }
                }
                else { A.FlCastT -= dt; if (A.FlCastT <= 0) { A.FlCastT = 0; if (A.Loadout.Liqi) OpenPact(A); else PlantAltar(A); } }
            }
            if (A.FlAltarOn)
            {
                A.FlAltarT -= dt;
                if (down || A.FlAltarT <= 0 || A.FlTroops.Count == 0) EndAltar(A, false);
                else
                {
                    float dx = A.Pos.X - A.FlAltar.X, dz = A.Pos.Z - A.FlAltar.Z;
                    if (dx * dx + dz * dz > FuluTune.AltarLeash * FuluTune.AltarLeash) { A.FlLeaveT += dt; if (A.FlLeaveT >= FuluTune.AltarLeaveT) EndAltar(A, true); }
                    else A.FlLeaveT = MathF.Max(0, A.FlLeaveT - dt);
                }
            }
            if (A.FlPactT > 0)
            {
                if (down)
                {   // 主人倒了: 契约作废(死人不还债), 骨卒乱咬一阵后散去
                    A.FlPactT = 0; A.FlDebt = 0; FlReleaseSite(A);
                    foreach (var t in A.FlTroops) { t.FlRiotT = FuluTune.RiotT; t.FlPickT = 0; }
                }
                else
                {
                    A.FlPactT -= dt;
                    if (A.FlPactT <= 0) FuluSettle(A, "契满");
                    else if (A.FlTroops.Count == 0) FuluSettle(A, "骨军尽散");
                }
            }
            if (A.FlMark != null)
            {
                A.FlMarkT -= dt;
                if (A.FlMark.Dead)
                {
                    if (!down) { if (A.FlPactT > 0 && A.FlDebt > 0) { A.FlDebt = 0; Text(A.Chest, "勾魂 · 债清", "stun"); } A.Ling = MathF.Min(A.MaxLing, A.Ling + FuluTune.MarkGain); }
                    A.FlMark = null; A.FlMarkT = 0;
                }
                else if (A.FlMarkT <= 0) { A.FlMark = null; A.FlMarkT = 0; }
            }
            return A.FlTroops.Count > 0 || A.FlAltarOn || A.FlPactT > 0 || A.FlCastT > 0 || A.FlSummonCd > 0 || A.FlTalCd > 0 || A.FlMark != null || A.FlOrderT > 0;
        }

        /// <summary>收摊: 兵马散去, 坛/契/勾魂/冷却全部清零(换关或离开战斗)。</summary>
        void FlReset(Actor A)
        {
            for (int i = A.FlTroops.Count - 1; i >= 0; i--) FlDisperse(A.FlTroops[i], false);
            A.FlTroops.Clear();
            if (A.FlAltarOn) Events.FuluAltar(A, false);
            FlReleaseSite(A); if (A.FlCastSite != null && A.FlCastSite.User == A) A.FlCastSite.User = null; A.FlCastSite = null; A.FlGoSite = null;
            A.FlAltarOn = false; A.FlAltarT = 0; A.FlPactT = 0; A.FlDebt = 0; A.FlCastT = 0; A.FlMark = null; A.FlMarkT = 0; A.FlOrder = null; A.FlOrderT = 0;
            A.FlSummonCd = 0; A.FlTalCd = 0; A.FlLeaveT = 0;
        }
    }
}
