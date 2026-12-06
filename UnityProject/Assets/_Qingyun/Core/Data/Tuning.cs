using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Newtonsoft.Json.Linq;

namespace Qingyun.Core
{
    /// <summary>境界定义。pow 恒为 1: 境界差距体现在气血/法力/遁速上。</summary>
    public class RealmDef { public string Name; public float Dk = 1, Pow = 1, Spd, Ling, Hp, Qi, Sense; public bool Fly; }
    /// <summary>小境界(初/中/后/圆满): 差距很小。</summary>
    public class StageDef { public string Name; public float K = 1; }

    /// <summary>功法加成系数: value(lv) = Base + Per*(lv-1), 若 Cap&gt;0 再取 min(Cap)。lv=0 恒为 0。</summary>
    public class Coef
    {
        public float Base, Per, Cap;
        public Coef() { }
        public Coef(float b, float p, float cap = 0) { Base = b; Per = p; Cap = cap; }
        public float At(int lv)
        {
            if (lv <= 0 || (Base == 0 && Per == 0)) return 0;
            float v = Base + Per * (lv - 1);
            return Cap > 0 && v > Cap ? Cap : v;
        }
    }

    public class GongfaDef
    {
        public string Id, Name, Kind, Desc, Perf, Note;
        public Coef Sword = new Coef(), Hp = new Coef(), Mist = new Coef(), MDur = new Coef(), Spd = new Coef(), Water = new Coef(), Aim = new Coef();
    }

    public class SlotsDef { public int Sword = 3, Defense = 2, Func = 1, Spell = 4, Gongfa = 4; }

    /// <summary>法宝/神通数值表项(各字段按需使用, 未使用为 0)。字段名与网页 FABAO 一致(首字母大写)。</summary>
    public class FabaoDef
    {
        public string Name, Tag;
        public float Cost, Dmg, Speed, Cd;
        public float Win, BlockK, WearP, WearN, Hold, Slow, Pre, R;
        public bool Perfect, HurtAtk;
        public float Dist, Inv;                       // 位移技能兼容参数 / AI 血遁距离
        public float Hl, Home, Bind, Disperse;        // 控水珠/破雾/破雾掌
        public float AdvR, AdvDmg, AdvRange;          // 高级雾都心法(第4层起): 破雾/破雾掌 范围(半径/宽度/散雾)、威力、射程倍率(0 = 不变)
        public float Drain, Regather;                 // 腾云
        public float Dur, Start, WheelMin, WheelMax, WheelStep, Turn, Fast, Boost, BoostCost, CamBack, CamUp, Fov, AiGap, AiSkill;   // 御剑 / 聚云(Dur)
        /// <summary>新法宝(Sim.NewFabao.cs): 献祭比例/下限/献祭后至少留的气血 / 献祭后回血减弱秒数 / 承受量 / 触发线 / 件数(分化数、影子数) / 对来剑的耐久伤害 / 削弱比例(血蝠契: 减弱期间其他回血的倍率) / 血蝠契: 汲血转化为自身回血的比例。</summary>
        public float Pay, PayMin, Keep, Lock, Cap, Trig, Count, Wear, Cut, Heal;
        /// <summary>追踪时长倍率: 网页 F.home || 1</summary>
        public float HomeK => Home > 0 ? Home : 1;
    }

    /// <summary>开发面板(F2)可调的杂项常量, 名称与网页 MISC 一致。</summary>
    public class MiscDef
    {
        public float REFLECT_DMG = 22, BASE_RUN = 6.2f, SWORD_SC = .5f;
        public float DUR_PARRY = 11, DUR_BLOCK = 5, DUR_BODY = 1.2f, DUR_CLASH_PARRY = 11, DUR_CLASH_KO = 6, DUR_CLASH_Y = 2, DOWN_T = 3;
        public float REGEN = .015f, REGEN_DELAY = 3, REPAIR_T = 12, REPAIR_Q = .4f;
        public float MELEE_RANGE = 4.5f, MELEE_REACH = 3.6f, MELEE_CONE = 110, MELEE_DMG = 1.2f, MELEE_COST = 0, MELEE_CD = .55f, MELEE_LUNGE = 9, MELEE_T = .26f, MELEE_WEAR = 9, MELEE_CUT = 14, MELEE_AI_P = .6f;
        public float QI_RATIO = 2, QI_RATE = 6, QI_REGEN = .02f, QI_DELAY = 6, QI_MOVE = .8f;
        public float RIDER_SLOW_K = 3, RIDER_SLOW_T = 4, RIDER_REFLECT_LV = .06f, RIDER_STAGGER = .8f, AI_PERF_ERR = .9f;
        /// <summary>放下防御法宝后的冷却(玩家与 AI 统一)</summary>
        public float GUARD_CD = .3f;
        /// <summary>中键锁定最大距离(米)</summary>
        public float LOCK_R = 60;
        /// <summary>法宝自行锁定(2026-12-05 整体翻倍, 用户: 「不然打的不爽」): 准星自动选目标的最远距离 / 无目标时的瞄点距离 / 飞剑·控水珠·破雾的飞行距离 / 剑气·破雾掌的飞行距离 / 追踪时长倍率。</summary>
        public float AIM_R = 100, AIM_FAR = 80, SWORD_RANGE = 60, WAVE_RANGE = 80, HOME_T_K = 2;
        /// <summary>御剑(长按左键的第一人称剑视角): 射程与普通飞剑相同(不再无视距离), 改为伤害更高。</summary>
        public float CTRL_DMG_K = 1.5f;
        /// <summary>AI 攻击射程(米): 目标更远时不发起投射物攻击, 省法力</summary>
        public float AI_ATK_RANGE = 40;
    }

    public class CloudLayer { public string Name; public float Y0, Y1, Op, Scale; }

    /// <summary>云层与高空罡风(skylayers.js): rate = BASE*(1+(y-WIND_Y)/40*2.2)。</summary>
    public class SkyDef
    {
        public float CEIL = 260, WARN_Y = 128, WIND_Y = 150, BASE = .006f;
        public bool On = true;
        public List<CloudLayer> Layers = new List<CloudLayer>
        {
            new CloudLayer { Name = "低云层", Y0 = 40, Y1 = 58, Op = .85f, Scale = 1.0f },
            new CloudLayer { Name = "中云层", Y0 = 100, Y1 = 118, Op = .7f, Scale = 1.6f },
            new CloudLayer { Name = "高云层", Y0 = 165, Y1 = 182, Op = .5f, Scale = 2.4f },
        };
        /// <summary>每秒损失气血占上限的比例</summary>
        public float WindRate(float y)
        {
            if (!On || y < WIND_Y) return 0;
            float h = (y - WIND_Y) / 40f; return BASE * (1 + h * 2.2f);
        }
        public CloudLayer LayerAt(float y) { foreach (var L in Layers) if (y >= L.Y0 && y <= L.Y1) return L; return null; }
        public string Zone(float y) => y >= WIND_Y ? "wind" : y >= WARN_Y ? "warn" : "";
    }

    /// <summary>
    /// 全部数值表(对应 game.js 的 REALMS/STAGES/GONGFA/SLOTS/FABAO/MISC + skylayers.js 的 SKY)。
    /// 默认值与网页一致; 可用 ApplyJson / Set(path, value) 覆盖(开发面板)。
    /// 路径格式: "MISC.DUR_PARRY"、"FABAO.sword.dmg"、"REALMS.1.hp"、"STAGES.2.k"、"SLOTS.sword"、"SKY.BASE"、
    /// "GONGFA.qingyun.sword.per"; 大小写不敏感。
    /// </summary>
    public partial class Tuning
    {
        public const int R_JIDI = 1;      // 筑基的下标(主线起点)
        public List<RealmDef> REALMS;
        public List<StageDef> STAGES;
        public Dictionary<string, GongfaDef> GONGFA;
        public SlotsDef SLOTS = new SlotsDef();
        public Dictionary<string, FabaoDef> FABAO;
        public MiscDef MISC = new MiscDef();
        public SkyDef SKY = new SkyDef();
        /// <summary>开发调试: 玩家无敌(QY.tune.god)</summary>
        public bool God;

        public static Tuning Default() => new Tuning();

        public Tuning()
        {
            REALMS = new List<RealmDef>
            {
                new RealmDef { Name = "凡人", Sense = 6, Pow = 1, Spd = .7f, Ling = 12, Hp = 30, Qi = 6, Fly = false },
                new RealmDef { Name = "筑基", Sense = 45, Pow = 1, Spd = 1, Ling = 100, Hp = 60, Qi = 30, Fly = true },
                new RealmDef { Name = "结丹", Dk = 2.5f, Sense = 90, Pow = 1, Spd = 1.5f, Ling = 200, Hp = 180, Qi = 90, Fly = true },
                new RealmDef { Name = "元婴", Dk = 6, Sense = 160, Pow = 1, Spd = 2.2f, Ling = 400, Hp = 540, Qi = 270, Fly = true },
                new RealmDef { Name = "阳神", Dk = 15, Sense = 280, Pow = 1, Spd = 3.2f, Ling = 800, Hp = 1620, Qi = 810, Fly = true },
            };
            STAGES = new List<StageDef>
            {
                new StageDef { Name = "初期", K = 1 }, new StageDef { Name = "中期", K = 1.04f },
                new StageDef { Name = "后期", K = 1.08f }, new StageDef { Name = "圆满", K = 1.12f },
            };
            GONGFA = new Dictionary<string, GongfaDef>(StringComparer.OrdinalIgnoreCase)
            {
                ["qingyun"] = new GongfaDef { Id = "qingyun", Name = "青云心法", Kind = "主修·剑法", Desc = "飞剑威力、气血；随身剑近身斩威力×1.5(四门之首)；第4层起(高级)：以身合剑时三把飞剑齐射神识锁定之敌", Sword = new Coef(.10f, .05f), Hp = new Coef(.10f, .06f), Perf = "精防·弹刀灌注：精准防御时反震来剑并灌注剑气，反震威力随层数略增" },
                ["duanti"] = new GongfaDef { Id = "duanti", Name = "青云锻体诀", Kind = "辅修·体术", Desc = "气血（体术）", Hp = new Coef(.12f, .08f) },
                ["guanwei"] = new GongfaDef { Id = "guanwei", Name = "观微诀", Kind = "神识", Desc = "神识（G）、辅助瞄准", Aim = new Coef(.24f, .02f, .32f) },
                ["juyun"] = new GongfaDef { Id = "juyun", Name = "聚云诀", Kind = "术法", Desc = "聚云（X）、半径、持续", Mist = new Coef(0, .15f), MDur = new Coef(0, 1f) },
                ["jiuyou"] = new GongfaDef { Id = "jiuyou", Name = "九幽雾诀", Kind = "邪功", Desc = "聚云半径、气血", Hp = new Coef(.08f, .08f), Mist = new Coef(.25f, .25f) },
                ["xuesha"] = new GongfaDef { Id = "xuesha", Name = "血煞诀", Kind = "邪功", Desc = "飞剑威力", Sword = new Coef(.15f, .15f) },
                ["wudu"] = new GongfaDef { Id = "wudu", Name = "雾都心法", Kind = "邪功·雾都", Desc = "聚云、腾云更快、控水妙用；第4层起(高级)：五行掌诀范围×2.75、五行妙诀命中范围×3/射程×1.5，二者威力×1.8", Hp = new Coef(.08f, .08f), Mist = new Coef(.25f, .25f), Spd = new Coef(.2f, .1f), Water = new Coef(.15f, .15f),
                    Note = "控水：控水珠束缚更久、威力更高；自己的云内每秒回复 2% 气血，云内敌人移速 -15%", Perf = "精防·召回迟滞：精准防御时，来剑被击落，其主人所有法宝召回大幅迟滞（约 4 秒、慢 3 倍）" },
            };
            AddExtraGongfa();      // 心灯庙功法(Sim.Xindeng.cs)
            AddFengyuGongfa();     // 风雨楼功法(Tuning.Fengyu.cs)
            AddFuluGongfa();       // 符箓两派心法: 盟威箓 / 冥契(Tuning.Fulu.cs)
            FABAO = new Dictionary<string, FabaoDef>(StringComparer.OrdinalIgnoreCase)
            {
                ["sword"] = new FabaoDef { Name = "飞剑", Cost = 4, Dmg = 12, Speed = 40, Cd = .16f },
                ["guard"] = new FabaoDef { Name = "随身剑", Win = .3f, BlockK = .8f, WearP = 1.1f, WearN = 5.5f, Hold = .6f, Slow = .8f, Perfect = true, HurtAtk = true, Tag = "精防(附加效果由功法决定: 青云心法=弹刀灌注, 雾都心法=召回迟滞, 无功法=击落+僵直), 挡剑损敌法宝" },
                ["jade"] = new FabaoDef { Name = "玉盾", Win = 0, BlockK = .5f, WearP = 0, WearN = 3.6f, Hold = .6f, Slow = .7f, Perfect = false, HurtAtk = false, Pre = .25f, Tag = "稳挡, 无精防" },
                ["qi"] = new FabaoDef { Name = "黑煞真气", Win = 0, BlockK = .6f, WearP = 0, WearN = 4.3f, Hold = .9f, Slow = .85f, R = 1.7f, Perfect = false, HurtAtk = false, Pre = .22f, Tag = "全向稳挡, 无精防" },
                ["blink"] = new FabaoDef { Name = "以身合剑", Cost = 12, Cd = 1.6f, Dist = 9, Inv = .4f },
                ["wave"] = new FabaoDef { Name = "剑气", Cost = 30, Cd = 2.2f, Dmg = 30, Speed = 34 },
                ["orb"] = new FabaoDef { Name = "控水珠", Cost = 6, Dmg = 4, Speed = 34, Cd = .45f, Hl = .25f, R = .6f, Home = 1.3f, Bind = 3.5f, Slow = .5f },
                ["pofog"] = new FabaoDef { Name = "五行妙诀", Cost = 10, Cd = 1.4f, Dmg = 22, Speed = 66, Hl = 1, R = .45f, Home = .6f, Bind = 1.2f, AdvR = 3, AdvDmg = 1.8f, AdvRange = 1.5f },      // 平衡测试(Docs/BALANCE_REPORT.md): 原 14 法力/16 伤, 邪道主力输出每点法力只有飞剑的 1/3
                ["palm"] = new FabaoDef { Name = "五行掌诀", Cost = 34, Cd = 5, Dmg = 34, Speed = 24, Hl = 1.7f, R = 1.4f, Disperse = 3, AdvR = 2.75f, AdvDmg = 1.8f },
                ["pestle"] = new FabaoDef { Name = "金刚杵", Cost = 9, Dmg = 24, Speed = 62, Cd = .6f, Hl = .5f, R = .55f, Home = 1.2f },      // 心灯庙法宝: 只有一件, 全速飞行, 命中定身
                ["nianhua"] = new FabaoDef { Name = "拈花指", Cost = 8, Cd = 1.1f, Dmg = 7, Speed = 70, Hl = .35f, R = .45f, Home = .8f },      // 心灯庙神通(占破雾位): 远处伤害低, 贴身命中夺法力
                ["cloudride"] = new FabaoDef { Name = "腾云", Cost = 5, Drain = 0, Regather = .8f },
                ["ctrl"] = new FabaoDef { Name = "御剑", Hold = .7f, Start = 4, Cost = 3.5f, Dur = 5, Speed = 15, WheelMin = .3f, WheelMax = 1.7f, WheelStep = 1.12f, Turn = 3.5f, Fast = 1.4f, Slow = .6f, Boost = 1.7f, BoostCost = 4, CamBack = 1.25f, CamUp = .42f, Fov = 74, AiGap = 12, AiSkill = .6f },
                ["mist"] = new FabaoDef { Name = "聚云", Cost = 0, Cd = 10, Dur = 13, R = 16 },
                // ---- 新法宝(2026-12-05 策划审阅后的六件, 规则在 Sim.NewFabao.cs, 说明见 Docs/DESIGN_新法宝方案.md) ----
                // 血蝠契(雾都·神通): 献祭最大气血 20%(至少 6%, 献祭后至少留 25%), 化成 Count 只蝙蝠追杀; 总伤害 = 献祭量(同境界, 照常吃护体真气/格挡)。
                // 参照破雾(10 法力 / 22 伤 / 冷却 1.4): 筑基雾都献祭约 14 气血换 14 伤, 法力只要 6, 但付的是血。飞行速度 40(同飞剑), 追踪 ×1.4(控水珠 1.3)。
                // 契约: 带着血蝠契时, 汲血吸到的气血按 Heal(150%)回到自己身上(不带时 Sim.BloodHeal = 60%); 汲血对目标的伤害不变。
                // 代价: 献祭后 Lock 秒内, 汲血以外的回血(调息/化雾/心灯灵光)只有 Cut(一半)——献出去的血要靠汲血吸回来, 「放蝙蝠 → 汲血」是一套连招。
                ["xuefu"] = new FabaoDef { Name = "血蝠契", Tag = "似乎是某种古老种族的法术……亦或者，就是他们本身？", Cost = 6, Dmg = 1.3f, Cd = 9, Speed = 40, R = .3f, Hl = .3f, Home = 1.4f, Pay = .2f, PayMin = .06f, Keep = .25f, Lock = 4, Cut = .5f, Heal = 1.5f, Count = 5 },
                // 判书(风雨楼·神通, 不占位): 标记神识范围内一名敌人 12 秒, 期间自己的幽冥刺认准他(不看锁定、不限射程, 转向 2.4 弧度/秒); 被标记者看得见下判书的人。参照幽冥刺冷却 14 秒、镇心印 25 法力 / 11 秒。
                ["panshu"] = new FabaoDef { Name = "判书", Tag = "标记神识内一名敌人 12 秒: 幽冥刺对他无视射程与锁定追踪(仍可被挡/躲/建筑挡); 被标记者看得见你的方位", Cost = 15, Cd = 20, Dur = 12, Turn = 2.4f },
                // 梯云纵(青云·身法, 替以身合剑): 竖直速度 40 米/秒持续 0.45 秒(约 18 米), 按住下降键 = 向下。参照以身合剑(12 法力 / 冷却 1.6 / 9 米 / 无敌 0.4 秒): 走得更远, 但只能上下、没有无敌、不伤人。
                ["tiyun"] = new FabaoDef { Name = "梯云纵", Tag = "瞬间极快地攀升(按住下降键=急降), 约 18 米; 不是无敌、不伤人", Cost = 10, Cd = 3, Speed = 40, Dur = .45f },
                // 护体剑罡(青云·防御, 替玉盾): 开关; 开着每秒耗 2.5 法力(玉盾举着 0.6)。半径 1.9 米的球, 有形的来袭法宝(飞剑/控水珠/破雾束/金刚杵/拈花指/血蝠)撞上: 掉 9 耐久(精防 11、普通挡 5)并被弹开;
                // 剑气/破雾掌/幽冥刺(没有耐久)只削弱 25% 照常飞过。每挡一下扣承受量(= 来袭伤害)与法力(来袭伤害 ×0.3, 玉盾 0.5); 承受量 50 打光就破, 修 10 秒。
                ["jiangang"] = new FabaoDef { Name = "护体剑罡", Tag = "环身剑罡(开关, 每秒耗法力): 有形来袭法宝撞上掉耐久并被弹开; 剑气/五行掌诀/幽冥刺只削弱 25%; 承受量 50, 破了修 10 秒", Cost = 6, Cd = 1, Hold = 2.5f, R = 1.9f, Cap = 50, Wear = 9, Cut = .25f, BlockK = .3f, Dur = 10 },
                // 蝉蜕衣(风雨楼·防御, 替黑煞真气): 被动。一下要打掉 ≥15% 最大气血(扣过护体真气之后)时衣服代受, 人向后滑开约 4 米、0.3 秒无敌; 一次性, 修 30 秒; 听雨诀蓄势清零。参照 REPAIR_T 12 秒、血遁 8% 气血。
                ["chantui"] = new FabaoDef { Name = "蝉蜕衣", Tag = "被动: 一下打掉 ≥15% 最大气血时由衣服代受, 人滑开 4 米; 一次性, 破了修 30 秒; 蓄势清零", Trig = .15f, Dist = 4, Dur = 30, Inv = .3f },
                // 匿众纱(风雨楼·神通, 不占位, 替羽灯): 分出 2 个与自己一样的影子(左右各 3 米, 6 秒), 一碰就散; 自己一出手影子全散。参照羽灯(两只鸟妖, 每只每秒耗最大法力 1.5%)。
                ["nizhong"] = new FabaoDef { Name = "匿众纱", Tag = "分出两个一样的影子(左右各 3 米, 6 秒), 一碰就散; 自己一出手影子全散", Cost = 18, Cd = 14, Dur = 6, Count = 2, Dist = 3 },
            };
            AddWudao();      // 武道(玄岳 / 修罗场)的心法与招式(Sim.Wudao.cs)
        }

        // 便捷访问
        public FabaoDef Sword => FABAO["sword"];
        public FabaoDef Guard => FABAO["guard"];
        public FabaoDef Jade => FABAO["jade"];
        public FabaoDef QiShield => FABAO["qi"];
        public FabaoDef Blink => FABAO["blink"];
        public FabaoDef Wave => FABAO["wave"];
        public FabaoDef Orb => FABAO["orb"];
        public FabaoDef Pofog => FABAO["pofog"];
        public FabaoDef Palm => FABAO["palm"];
        public FabaoDef Pestle => FABAO["pestle"];
        public FabaoDef Finger => FABAO["nianhua"];
        public FabaoDef CloudRide => FABAO["cloudride"];
        public FabaoDef Ctrl => FABAO["ctrl"];
        public FabaoDef MistF => FABAO["mist"];

        /// <summary>防御法宝的 FABAO 表项(DefKind→guard/jade/qi)</summary>
        public FabaoDef FabOf(DefKind k) => k == DefKind.Sword ? Guard : k == DefKind.Jade ? Jade : QiShield;

        // ---------------- JSON 覆盖 ----------------
        public readonly List<string> Unknown = new List<string>();

        /// <summary>
        /// 应用覆盖 JSON。两种写法均可:
        ///  1) 扁平路径(开发面板 qy_dev_tune 格式): {"MISC.DUR_PARRY": 12, "FABAO.sword.dmg": 14}
        ///  2) 嵌套对象: {"MISC": {"DUR_PARRY": 12}, "FABAO": {"sword": {"dmg": 14}}, "REALMS": [{"hp": 70}]}
        /// 返回成功应用的条数; 未知路径写入 Unknown 列表(不抛异常)。
        /// </summary>
        public int ApplyJson(string json)
        {
            var root = JToken.Parse(json);
            int n = 0;
            Flatten(root, "", (path, tok) => { if (Set(path, tok)) n++; else Unknown.Add(path); });
            return n;
        }

        static void Flatten(JToken t, string prefix, Action<string, JToken> sink)
        {
            if (t is JObject o) { foreach (var p in o.Properties()) Flatten(p.Value, prefix.Length == 0 ? p.Name : prefix + "." + p.Name, sink); }
            else if (t is JArray a) { for (int i = 0; i < a.Count; i++) Flatten(a[i], prefix.Length == 0 ? i.ToString() : prefix + "." + i, sink); }
            else sink(prefix, t);
        }

        public bool Set(string path, double value) => Set(path, new JValue(value));

        public bool Set(string path, JToken value)
        {
            var seg = path.Split('.');
            object cur = this;
            for (int i = 0; i < seg.Length; i++)
            {
                bool last = i == seg.Length - 1;
                string s = seg[i];
                if (cur is IList list)
                {
                    if (!int.TryParse(s, out int idx) || idx < 0 || idx >= list.Count) return false;
                    cur = list[idx]; if (last) return false; continue;
                }
                if (cur is IDictionary dict)
                {
                    object key = null;
                    foreach (var k in dict.Keys) if (string.Equals((string)k, s, StringComparison.OrdinalIgnoreCase)) { key = k; break; }
                    if (key == null) return false;
                    cur = dict[key]; if (last) return false; continue;
                }
                var f = FindField(cur.GetType(), s);
                if (f == null) return false;
                if (last) return Assign(cur, f, value);
                var next = f.GetValue(cur);
                if (next == null) return false;
                cur = next;
            }
            return false;
        }

        static FieldInfo FindField(Type t, string name)
        {
            foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
                if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return f;
            return null;
        }

        static bool Assign(object o, FieldInfo f, JToken v)
        {
            try
            {
                var raw = (v as JValue)?.Value;
                if (raw == null) return false;
                if (f.FieldType == typeof(float)) { f.SetValue(o, (float)Convert.ToDouble(raw, CultureInfo.InvariantCulture)); return true; }
                if (f.FieldType == typeof(int)) { f.SetValue(o, (int)Math.Round(Convert.ToDouble(raw, CultureInfo.InvariantCulture))); return true; }
                if (f.FieldType == typeof(bool)) { f.SetValue(o, raw is bool b ? b : Convert.ToDouble(raw, CultureInfo.InvariantCulture) != 0); return true; }
                if (f.FieldType == typeof(string)) { f.SetValue(o, v.ToString()); return true; }
            }
            catch (Exception) { }
            return false;
        }

        /// <summary>读取数值(同 Set 的路径语法), 找不到返回 null; 用于面板显示/测试。</summary>
        public float? Get(string path)
        {
            var seg = path.Split('.'); object cur = this;
            foreach (var s in seg)
            {
                if (cur == null) return null;
                if (cur is IList list) { if (!int.TryParse(s, out int i) || i < 0 || i >= list.Count) return null; cur = list[i]; continue; }
                if (cur is IDictionary dict) { object key = null; foreach (var k in dict.Keys) if (string.Equals((string)k, s, StringComparison.OrdinalIgnoreCase)) { key = k; break; } if (key == null) return null; cur = dict[key]; continue; }
                var f = FindField(cur.GetType(), s); if (f == null) return null; cur = f.GetValue(cur);
            }
            if (cur is float fl) return fl; if (cur is int it) return it; if (cur is bool b) return b ? 1 : 0; return null;
        }
    }
}
