using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>五行(《基础五行诀》): 金木水火土。None = 身前没有悬着元素。</summary>
    public enum Wx { None, Metal, Wood, Water, Fire, Earth }

    /// <summary>
    /// 元素被门派心法「化」成的样子(Docs/DESIGN_五行法术.md「功法属性加成」)。Plain = 没化, 按白板效果用。
    /// 第一步只有游戏里已有的四派: 剑芒(青云·阳金) / 风(风雨楼·阴木) / 雨(风雨楼·阴水) / 雾(雾都·阴水) / 灯火(心灯庙·阴火)。
    /// </summary>
    public enum WxForm { Plain, Jianmang, Wind, Rain, Fog, Lamp }

    /// <summary>摄取来源的种类。</summary>
    public enum WxSrcKind { None, Part, Mist, Relic, Pillar, Ground, CloudSea, Air }

    /// <summary>
    /// 一门心法在五行里占的一格: 哪一行、阴还是阳、化成什么。同一格也是这门心法修出来的「体内五行」:
    /// 修了它, 这一行养在体内, 五行妙诀/五行掌诀就出这一行(Miao / Zhang 是给 HUD 读的说明)。
    /// </summary>
    public struct WxAffinity
    {
        public Wx El; public bool Yang; public WxForm Form;
        /// <summary>五行妙诀(远程一束, 带这一行「放」的性质)/ 五行掌诀(近身一掌, 带「附」的性质)在这一行的效果说明。</summary>
        public string Miao, Zhang;
        public WxAffinity(Wx el, bool yang, WxForm form, string miao = null, string zhang = null) { El = el; Yang = yang; Form = form; Miao = miao; Zhang = zhang; }
    }

    /// <summary>
    /// 五行的数据表(规则在 Sim.Wuxing*.cs)。都是写明的规则, 敌我/AI 同一张表, 不是隐藏倍率。
    /// </summary>
    public static class Wuxing
    {
        public static readonly Wx[] All = { Wx.Metal, Wx.Wood, Wx.Water, Wx.Fire, Wx.Earth };

        public static string Name(Wx e) => e == Wx.Metal ? "金" : e == Wx.Wood ? "木" : e == Wx.Water ? "水" : e == Wx.Fire ? "火" : e == Wx.Earth ? "土" : "";

        public static string FormName(WxForm f) => f == WxForm.Jianmang ? "剑芒" : f == WxForm.Wind ? "风" : f == WxForm.Rain ? "雨" : f == WxForm.Fog ? "雾" : f == WxForm.Lamp ? "灯火" : "";

        /// <summary>悬着的元素的显示名(化过的显示化后的名字)。</summary>
        public static string Label(Wx e, WxForm f) => f != WxForm.Plain ? FormName(f) : Name(e);

        /// <summary>表现层用的颜色(0xRRGGBB)。</summary>
        public static int Color(Wx e, WxForm f = WxForm.Plain)
        {
            switch (f)
            {
                case WxForm.Jianmang: return 0xe8f4ff; case WxForm.Wind: return 0xb8f0d0; case WxForm.Rain: return 0x7fb0e0;
                case WxForm.Fog: return 0xb090e0; case WxForm.Lamp: return 0xffd070;
            }
            return e == Wx.Metal ? 0xf0d878 : e == Wx.Wood ? 0x4fb04a : e == Wx.Water ? 0x4aa8ff : e == Wx.Fire ? 0xff6a20 : e == Wx.Earth ? 0xa07a48 : 0xffffff;
        }

        // ---------------- 部件归哪一行(集中在这一张表) ----------------
        /// <summary>按名字前缀先认(观星楼的部件都是 Wall/Pavilion 这类大类, 名字才分得清木石): 前缀 → 五行。</summary>
        public static readonly (string Prefix, Wx El)[] PartByName =
        {
            ("窗", Wx.Wood), ("大柱", Wx.Wood), ("木梯", Wx.Wood), ("楼面", Wx.Wood), ("拒马", Wx.Wood), ("观星门", Wx.Wood), ("楼门", Wx.Wood),
            ("台面", Wx.Earth), ("台沿", Wx.Earth), ("院墙", Wx.Earth), ("楼墙", Wx.Earth), ("门楼", Wx.Earth),
            ("床弩", Wx.Metal), ("浑天仪", Wx.Metal), ("铜", Wx.Metal), ("铁", Wx.Metal),
            ("灯", Wx.Fire), ("火盆", Wx.Fire),
            ("井", Wx.Water),
            (WallName, Wx.Earth),
        };

        /// <summary>名字认不出时按部件大类: 砖石 = 土, 木构 = 木, 器械/金属 = 金, 灯 = 火, 井 = 水。</summary>
        public static Wx PartByKind(StructureKind k)
        {
            switch (k)
            {
                case StructureKind.Wall: case StructureKind.CornerTower: case StructureKind.Archway: case StructureKind.Bridge:
                case StructureKind.Statue: case StructureKind.Pagoda: case StructureKind.Rubble: return Wx.Earth;
                case StructureKind.Smithy: return Wx.Metal;
                case StructureKind.Lamp: return Wx.Fire;
                case StructureKind.Well: return Wx.Water;
                default: return Wx.Wood;      // 民居/商铺/酒楼/客栈/衙门/寺庙/仓/厩/作坊/祠/亭/门/摊/树/楼梯: 木构
            }
        }

        public static Wx OfPart(Structure s)
        {
            if (s == null) return Wx.None;
            if (!string.IsNullOrEmpty(s.Name)) foreach (var (p, e) in PartByName) if (s.Name.StartsWith(p, StringComparison.Ordinal)) return e;
            return PartByKind(s.Kind);
        }

        /// <summary>五行诀立起来的土墙的名字(也是它在 Env.Structures 里的识别)。</summary>
        public const string WallName = "土墙";

        // ---------------- 门派心法的五行归属(第一步只接已有四派) ----------------
        /// <summary>
        /// 心法 id → 占的格子。一门心法可以占一到两格(风雨楼 = 阴木 + 阴水)。
        /// 一个人修了几门心法都占同一行时, 取功法列表里排在前面的那门(风雨楼的听雨诀排在雾都诀前面, 所以风雨楼摄水化雨不化雾)。
        /// 同一张表也是「心法 → 体内五行」: 修了哪门心法(层数 &gt; 0), 就有它每一格的五行妙诀/掌诀; 一门心法占两格的(风雨楼)可以切换(Sim.WxCycleInner)。
        /// 日后的进阶心法在这里追加一项(或给已有心法的数组追加一格)即可带来别的行。
        /// </summary>
        public static readonly Dictionary<string, WxAffinity[]> Gongfa = new Dictionary<string, WxAffinity[]>
        {
            ["qingyun"] = new[] { new WxAffinity(Wx.Metal, true, WxForm.Jianmang,      // 青云剑诀: 阳金(乾、庚)
                "剑芒一束, 命中多穿两人", "掌风带锋锐: 伤害更高、更磨对方法宝, 多穿一人") },
            ["wudu"] = new[] { new WxAffinity(Wx.Water, false, WxForm.Fog,      // 雾都诀: 阴水(癸)
                "命中处留下一小团雾", "命中处炸出一小团雾") },
            ["tingyu"] = new[] {      // 风雨楼听雨诀: 阴木(巽) + 阴水
                new WxAffinity(Wx.Wood, false, WxForm.Wind, "命中后风裹自身: 移动加快", "掌风更快、转向更灵、追得更久"),
                new WxAffinity(Wx.Water, false, WxForm.Rain, "命中处落一片雨幕(幕里的敌人锁不住幕外的人), 目标锁定距离变短", "命中挂「湿」, 目标锁定距离变短") },
            ["xindeng"] = new[] { new WxAffinity(Wx.Fire, false, WxForm.Lamp,      // 心灯录: 阴火(丁)
                "身边悬一盏灯: 照出匿踪与雾里的敌人, 灯下队友回气血", "命中后目标被「照见」") },
            ["mengwei"] = new[] { new WxAffinity(Wx.Wood, true, WxForm.Plain) },      // 龙虎坛盟威箓: 阳木(震·雷); 雷形态暂未做, 按白板阳木(Sim.Fulu.cs)
            ["mingqi"] = new[] { new WxAffinity(Wx.Metal, false, WxForm.Plain) },      // 冥约会冥契: 阴金(兑·辛, 兑为口舌交易、骨属金); 按白板阴金
        };

        /// <summary>体内五行的显示名: 「体内五行·剑芒」。</summary>
        public static string InnerLabel(WxAffinity a) => a.El == Wx.None ? "" : "体内五行·" + Label(a.El, a.Form);

        /// <summary>
        /// 五行妙诀(beam)/ 五行掌诀的技能说明(HUD 技能栏、背包读): 「体内五行·X」+ 本行效果 + 阴阳 + 同一行加成。
        /// </summary>
        public static string SkillText(WxAffinity a, bool beam)
        {
            if (a.El == Wx.None) return "未修五行心法: 用不了";
            string fx = beam ? a.Miao : a.Zhang;
            if (string.IsNullOrEmpty(fx)) fx = beam ? "带" + Name(a.El) + "「放」的性质" : "带" + Name(a.El) + "「附」的性质";
            return InnerLabel(a) + "(" + (a.Yang ? "阳" : "阴") + Name(a.El) + "): " + fx + "。"
                + (a.Yang ? "阳偏爆发, 威力更足。" : "阴偏持续, 带出的状态更久。")
                + "五行养在体内, 出手不需摄取, 只耗法力; 身前悬着同一行的元素时提高一档(用掉它一次)。";
        }

        // ---------------- 第二步占位: 相克 / 相生 ----------------
        /// <summary>相克: 金克木、木克土、土克水、水克火、火克金(第二步的对撞用; 第一步不生效)。</summary>
        public static Wx Overcomes(Wx e) => e == Wx.Metal ? Wx.Wood : e == Wx.Wood ? Wx.Earth : e == Wx.Earth ? Wx.Water : e == Wx.Water ? Wx.Fire : e == Wx.Fire ? Wx.Metal : Wx.None;
        /// <summary>相生: 木生火、火生土、土生金、金生水、水生木(第二步的场景变化用; 第一步不生效)。</summary>
        public static Wx Generates(Wx e) => e == Wx.Wood ? Wx.Fire : e == Wx.Fire ? Wx.Earth : e == Wx.Earth ? Wx.Metal : e == Wx.Metal ? Wx.Water : e == Wx.Water ? Wx.Wood : Wx.None;
    }

    /// <summary>
    /// 五行诀数值(第一步)。量级参照现有法宝: 飞剑 4 法力 12 伤; 控水珠束缚 3.5 秒; 金刚杵定身; 剑气 30 伤; 调息每秒 2% 气血。
    /// 伤害类数值是筑基同境界的值, 命中时照常乘境界伤害系数(RealmDmgK)、除以对方 Pow; 回血按目标最大气血的比例。
    /// </summary>
    public sealed class WuxingTune
    {
        /// <summary>总开关(测试/平衡对照用)。关掉时谁都不会摄取。</summary>
        public bool On = true;

        // —— 摄取 ——
        public float Range = 12;          // 摄取距离(米, 量到来源上最近的一点)
        public float DrawT = .8f;         // 摄取时间(秒)
        public float SlowK = 2f;          // 地面/云海/石柱/打不坏的部件: 摄得慢一倍, 也不掉耐久
        public float DrawCost = 5;        // 摄取耗法力(开始时付)
        public float PartDmg = 100;       // 每摄一次, 部件掉的耐久(再乘施术者境界的拆建筑倍率 StructRealmK, 同飞剑拆墙)
        public float MistDrain = 1.5f;    // 每摄一次, 雾少掉的秒数
        public float RelicDur = 15;       // 每摄一次, 地上被击落的法宝掉的耐久(满 75)
        public float HoldT = 15;          // 悬着不出手多久就散
        public float FireDrain = 3f;      // 火悬着时每秒耗的法力(火的代价: 地面回蓝每秒 4%, 腾空 2%); 法力耗尽就散

        /// <summary>一团能用几次(放或附各算一次)。修了本行心法的再 +AffinityUses。</summary>
        public Dictionary<Wx, int> Uses = new Dictionary<Wx, int> { [Wx.Metal] = 2, [Wx.Wood] = 2, [Wx.Water] = 1, [Wx.Fire] = 1, [Wx.Earth] = 1 };
        /// <summary>「放」耗的法力(附不另耗)。</summary>
        public Dictionary<Wx, float> CastCost = new Dictionary<Wx, float> { [Wx.Metal] = 4, [Wx.Wood] = 5, [Wx.Water] = 6, [Wx.Fire] = 5, [Wx.Earth] = 6 };

        // —— 功法属性加成 ——
        public float AffinityDrawK = .6f; // 本行心法: 摄取时间 ×.6
        public int AffinityUses = 1;      // 本行心法: 一团多用一次

        // —— 附: 只管下一次出手; 附上之后多久没出手就散 ——
        public float ImbueT = 10;

        // —— 金 ——
        public float NeedleDmg = 13, NeedleSpeed = 60, NeedleRange = 34, NeedleR = .35f; public int NeedlePierce = 3;      // 一蓬金针: 直线, 最多穿 3 人
        public float SharpDmgK = 1.25f, SharpWearK = 1.6f;     // 锋锐: 伤害 ×1.25; 打对方法宝(相撞/挡下)的耐久损耗 ×1.6
        public float WetMetalK = 1.3f;                          // 身上「湿」的人挨金(金针/锋锐/剑芒): 伤害 ×1.3
        // —— 木 ——
        public float VineDmg = 4, VineSpeed = 36, VineRange = 30, VineR = .5f, VineHome = .9f, VineRoot = 1.1f;      // 藤蔓: 追踪, 定身 1.1 秒(金刚杵同一套定身)
        public float TangleBind = 2f, TangleHomeK = 1.3f;       // 缠: 命中束缚(控水珠同一套减速) 2 秒; 追踪时间 ×1.3
        // —— 水 ——
        public float HealFrac = .12f, HealT = 4, HealRange = 25; // 水团: 4 秒回目标最大气血的 12%(自己或准星对着的队友)
        public float WetT = 6;                                  // 润: 命中挂「湿」6 秒: 不能被点燃(身上的火也灭了), 挨金更疼
        // —— 火 ——
        public float FireDmg = 6, FireSpeed = 30, FireRange = 28, FireR = .55f, FireSplash = 3f;      // 一道火: 命中或落地处 3 米内点燃
        public float BurnT = 4, BurnDps = 2.5f;                 // 点燃: 4 秒, 每秒 2.5(先烧护体真气); 不给受击无敌
        public float ScorchT = 3, ScorchDps = 2f;               // 灼: 命中持续灼烧 3 秒
        public float ScorchStructK = 3f;                        // 灼(及火本身)打木构和器械(金)部件: 耐久伤害 ×3
        // —— 土 ——
        public float WallHp = 300, WallLife = 10, WallW = 4.4f, WallT = .7f, WallH = 2.8f, WallDist = 2.6f;      // 土墙: 耐久 300 × 施术者境界拆建筑倍率(飞剑约 6 下、剑气 1~2 下打穿), 10 秒后自己塌
        public float HeavyKb = 10, HeavyWearK = 1.8f, HeavySpeedK = .85f;      // 重: 额外击退; 磨对方防御法宝 ×1.8(破盾更快); 飞得慢 15%

        // —— 化(四派) ——
        public float MangDmg = 15, MangSpeed = 80, MangRangeK = 1.5f, MangR = .3f, MangHome = .9f; public int MangPierce = 1;      // 剑芒: 一道, 更远(×1.5)更准(追锁定), 不散射; 附: 锋锐之外多穿 1 人
        public float WindT = 5, WindMoveK = 1.3f;               // 风·放: 自己或队友 5 秒移动 ×1.3
        public float WindSpeedK = 1.35f, WindSteerK = 1.5f;     // 风·附: 法宝飞得 ×1.35, 转向 ×1.5、追踪时间 ×1.5; 不再有缠
        public float RainR = 7, RainLife = 6, RainRange = 25;   // 雨·放: 准星处 7 米雨幕 6 秒: 幕里的敌人神识被扰、锁不住幕外的人
        public float RainLockT = 5, RainLockR = 15;             // 雨·附: 命中挂湿 + 5 秒内锁定距离缩到 15 米
        public float FogR = 7, FogLife = 6;                     // 雾·放: 就地一小团雾(聚云同规则: 遮视线; 雾都心法者在里面化雾)
        public float FogHitR = 4, FogHitLife = 3.5f;            // 雾·附: 命中处炸出一小团雾
        public float LampR = 9, LampLife = 8, LampHeal = .015f; // 灯火·放: 悬一盏灯 8 秒: 9 米内队友每秒回 1.5% 气血; 照出范围内匿踪/雾里的敌人; 不烧人
        public float LitT = 6;                                  // 灯火·附: 命中后 6 秒被「照见」(不能匿踪, 雾里也看得见)

        // —— AI ——
        public float AiThink = .5f;       // AI 每隔多久想一次五行
        public float AiReserve = .5f, AiCastReserve = .3f;       // AI 法力高于最大法力的一半才摄(摄取是余力的事, 法力先紧着本门的招), 放之后至少留三成(留给本门大招), 不够就改附(附不耗法力)
        public float AiGap = 4.5f;        // AI 用完一团后隔多久才再摄(玩家没有这条限制, 只是 AI 的节奏)。3 → 4.5(2026-12-06): 摄得太勤, 观星楼守军修士在楼门口把禁军整队清掉, 站桩必输不成立
        public float AiSafeR = 8;         // AI 只在安全时摄: 这么近有敌, 或两倍距离内有两个敌, 就不停下来摄

        // —— 能量量(一团有多足) ——
        // 一团 = 1。部件 1, 击落的法宝 / 雾 0.8, 慢来源(地面/云海/石柱/打不坏的部件) 0.6, 空气 0.25。同一行再摄一次往上加, 封顶 AmtMax。
        public float AmtPart = 1f, AmtRelic = .8f, AmtMist = .8f, AmtSlow = .6f, AirAmt = .25f, AmtMax = 1f;
        public Wx AirEl = Wx.Earth;       // 空气里五行都有: 摄空气得本门心法那一行(第一门); 没有五行心法的得土(空气配比先做均匀, 场景配比留到以后)

        // —— 五行妙诀(原破雾) / 五行掌诀(原破雾掌): 随心法修成, 五行养在体内(2026-12-06 再定) ——
        // 出手不吃身前那一团、不抽空气, 只耗法力(法力/冷却/基础威力同原来的破雾、破雾掌)。哪一行、什么效果由心法定(Wuxing.Gongfa, 当前用哪一行见 Actor.WxInnerIdx)。
        // 妙诀带这一行「放」的性质, 掌诀带这一行「附」的性质(化过的用化后的)。阳的心法(青云阳金)偏爆发: 威力 ×YangPowK; 阴的偏持续: 带出的状态/区域时长 ×YinLastK。
        // 同一行加成: 出手时身前悬着与当前体内五行同一行的元素(化后同名也算), 提高一档——阳: 威力再 ×BoostPowK; 阴: 时长再 ×BoostLastK; 用掉那一团一次(WxN − 1, 用完就散)。不同行不加成也不消耗。
        public float YangPowK = 1.1f, YinLastK = 1.3f;
        public float BoostPowK = 1.15f, BoostLastK = 1.3f;
    }

    public partial class Tuning
    {
        /// <summary>基础五行诀(人人都有, 不占法宝槽; 规则在 Sim.Wuxing*.cs, 方案见 Docs/DESIGN_五行法术.md)。</summary>
        public WuxingTune WX = new WuxingTune();
    }
}
