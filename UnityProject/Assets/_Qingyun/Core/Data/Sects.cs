using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>门派配置(联机选门派 / 单人关卡共用): 法宝(Loadout)、功法、配色。见 Docs/SETTINGS_邪道线·风雨楼·心灯庙.md 第 6 节。</summary>
    public static partial class Sects
    {
        public static readonly string[] Ids = { "qingyun", "xindeng", "wudu", "fengyu" };
        public static readonly string[] Names = { "青云", "心灯庙", "雾都", "风雨楼" };
        public static int Index(string id) { for (int i = 0; i < Ids.Length; i++) if (Ids[i] == id) return i; return 0; }
        public static string Name(string id) => IsWudao(id) ? WudaoName(id) : Names[Index(id)];
        public static bool IsEvil(string id) => id == "wudu" || id == "fengyu" || id == "xiuluo";

        public static Loadout LoadoutOf(string id) { if (IsWudao(id)) return WudaoDefault(id); var L = DefaultOf(id); L.Pool = id == "xindeng" || id == "wudu" || id == "fengyu" ? id : "qingyun"; return L; }

        /// <summary>
        /// 门派可用法宝: 不在门派默认配置里(避免一下改变所有关卡的平衡), 但同门派的玩家在背包里都算「已有」, 可以自己装上(Gear.Owned 经 Loadout.Pool 读取)。
        /// 青云: 梯云纵(身法, 替以身合剑)、护体剑罡(防御); 雾都: 血蝠契(神通); 风雨楼: 判书、匿众纱(不占位神通)、蝉蜕衣(防御)。心灯庙这一批没有。
        /// </summary>
        public static Loadout PoolOf(string id)
        {
            var L = Gear.Empty();
            if (id == "qingyun") { L.Tiyun = true; L.Jiangang = true; }
            else if (id == "wudu") L.Xuefu = true;
            else if (id == "fengyu") { L.Panshu = true; L.Nizhong = true; L.Chantui = true; }
            return L;
        }

        /// <summary>「带上新法宝」的一套(平衡测量 QY_WHATIF=newfb 与测试用): 青云 梯云纵替以身合剑、护体剑罡替玉盾; 雾都 加血蝠; 风雨楼 加判书、匿众纱替羽灯、蝉蜕衣替黑煞真气。</summary>
        public static Loadout WithNewFabao(string id)
        {
            var L = LoadoutOf(id);
            if (id == "qingyun") { L.Blink = false; L.Tiyun = true; L.Jade = false; L.Jiangang = true; }
            else if (id == "wudu") L.Xuefu = true;
            else if (id == "fengyu") { L.Panshu = true; L.Yudeng = false; L.Nizhong = true; L.Qi = false; L.Chantui = true; }
            return L;
        }

        /// <summary>
        /// 门派配置模板(2026-12-06 扩充: 策划「各个关卡修士的法宝都得有多样性一些。现在身后都飘着控水珠像复制人」):
        /// 所有关卡里同门派的非具名修士按出场座次轮流取一套(Sim.ApplyKit; 开战时座次清零, 同一种子同一出场顺序 → 同样的分配), 不改人数、境界、站位。
        /// 每套都只用本门默认配置 + 本门可用法宝(PoolOf)里的件, 都通过 Gear.SlotErrors(不超槽位)。只决定带什么, 不改数值。
        /// 外观靠常驻悬浮物区分(见 Docs/DESIGN_人物与法宝外观差异化.md 末尾): 飞剑 1/2/3 把、控水珠 0/1/2/3 颗、玉盾、护体剑罡、黑煞、金刚杵等。
        /// 排序有讲究: 雾都、风雨楼「主武器是控水珠」(两颗以上)的放在奇数位, 任意前 n 个里都不超过一半(FabaoVarietyTests 验)。
        /// 心灯庙没有新法宝, 四套是在默认配置里取舍侧重(少带的件换不来别的, 所以略弱于默认)。
        /// </summary>
        public static readonly Dictionary<string, (string Name, System.Action<Loadout> Edit)[]> Templates = new Dictionary<string, (string, System.Action<Loadout>)[]>
        {
            ["qingyun"] = new (string, System.Action<Loadout>)[]
            {
                ("三剑齐发", L => { }),                                                                         // 默认: 飞剑×3 + 随身剑/玉盾 + 以身合剑 + 剑气/调息/破雾掌/破雾
                ("双剑重防", L => { L.Swords = 2; L.Guard = false; L.Jiangang = true; }),                        // 飞剑×2 + 玉盾 + 护体剑罡(卸随身剑): 顶在前面
                ("单剑梯云", L => { L.Swords = 1; L.Blink = false; L.Tiyun = true; L.Wave = false; }),           // 飞剑×1 + 梯云纵, 不带剑气: 绕着走、靠破雾与掌
                ("双剑剑罡", L => { L.Swords = 2; L.Jade = false; L.Jiangang = true; L.Blink = false; L.Tiyun = true; }),      // 飞剑×2 + 随身剑 + 护体剑罡 + 梯云纵 + 剑气: 贴身游斗
                ("三剑无盾", L => { L.Jade = false; L.Jiangang = true; L.Wave = false; }),                       // 飞剑×3 + 随身剑 + 护体剑罡, 不带玉盾与剑气: 全力放剑
            },
            ["wudu"] = new (string, System.Action<Loadout>)[]
            {
                ("血蝠无珠", L => { L.Orb = 0; L.Xuefu = true; }),                                              // 不带控水珠: 血蝠契 + 破雾 / 破雾掌为主力, 聚云 + 汲血
                ("雾阵汲血", L => { }),                                                                         // 默认: 控水珠×2 + 聚云/破雾掌/破雾 + 汲血
                ("单珠血蝠", L => { L.Orb = 1; L.Xuefu = true; }),                                              // 控水珠×1 + 血蝠契: 放蝙蝠 → 汲血吸回来
                ("三珠远射", L => { L.Mist = false; L.Orb = 3; }),                                              // 不聚云, 控水珠×3
            },
            ["fengyu"] = new (string, System.Action<Loadout>)[]
            {
                ("幽冥判书", L => { L.Orb = 0; L.Panshu = true; }),                                             // 不带控水珠: 幽冥刺 + 判书为主力, 飘摇 + 黑煞
                ("飘摇羽灯", L => { }),                                                                         // 默认: 控水珠×2 + 飘摇 + 羽灯 + 幽冥刺
                ("匿众蝉蜕", L => { L.Orb = 1; L.Yudeng = false; L.Nizhong = true; L.Qi = false; L.Chantui = true; }),      // 控水珠×1, 匿众纱替羽灯, 蝉蜕衣替黑煞真气: 游斗
                ("三珠飘摇", L => { L.Mist = false; L.Orb = 3; }),                                              // 不聚云, 控水珠×3
            },
            ["xindeng"] = new (string, System.Action<Loadout>)[]
            {
                ("金刚杵控场", L => { }),                                                         // 默认: 金刚杵 + 玉盾 + 拈花指/传灯手 + 镇心印/狮子吼/金刚定
                ("拈花指贴身", L => { L.Mist = false; L.Seal = false; }),                          // 不聚云不镇心, 贴上去点指、吼、金刚定
                ("心灯辅助", L => { L.Nianhua = false; L.Roar = false; }),                          // 聚云 + 传灯手 + 镇心印, 远处护持
                ("无盾金刚", L => { L.Jade = false; L.Palm = false; }),                             // 不带玉盾与传灯手: 金刚杵 + 拈花指 + 狮子吼/金刚定硬碰
            },
        };

        /// <summary>「主武器是控水珠」: 带两颗以上控水珠(单颗的是副手, 主力是别的法宝)。FabaoVarietyTests 用。</summary>
        public static bool OrbMain(Loadout L) => L != null && L.Orb >= 2;

        /// <summary>门派第 i 套模板(按套数取模); 没有模板的门派返回默认配置。</summary>
        public static Loadout Template(string id, int i, out string name)
        {
            if (IsWudao(id)) return WudaoTemplate(id, i, out name);      // 武道两派(Sects.Wudao.cs)
            var L = LoadoutOf(id); name = "默认";
            if (id == null || !Templates.TryGetValue(id, out var ts) || ts.Length == 0) return L;
            var t = ts[((i % ts.Length) + ts.Length) % ts.Length]; t.Edit(L); L.Pool = id == "xindeng" || id == "wudu" || id == "fengyu" ? id : "qingyun"; name = t.Name; return L;
        }
        public static Loadout Template(string id, int i) => Template(id, i, out _);

        static Loadout DefaultOf(string id)
        {
            switch (id)
            {
                case "xindeng": return new Loadout { Swords = 1, Pestle = true, Guard = true, Jade = true, Qi = false, Blink = false, Wave = false, Mist = true, Palm = true, Pofog = 0, Nianhua = true, Seal = true, Roar = true, Vajra = true };      // 金刚杵(一件) + 拈花指
                case "wudu": return new Loadout { Swords = 0, Orb = 2, Pofog = 2, Guard = true, Jade = false, Qi = true, Blink = true, Wave = false, Mist = true, Palm = true, Blood = true, Yudeng = true };
                case "fengyu": return new Loadout { Swords = 0, Orb = 2, Pofog = 2, Guard = true, Jade = false, Qi = true, Blink = true, Wave = false, Mist = true, Palm = true, Blood = true, Yudeng = true, Piaoyao = true, Youming = true };
                default: return new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Mist = true, Palm = true, Pofog = 2 };      // 青云: Mist 位 = 调息(Sim.Tiaoxi.cs)
            }
        }

        /// <summary>门派功法(lv 为层数, 关卡/房间可再按境界调)。</summary>
        public static List<GongfaLv> GongfaOf(string id, int lv = 2)
        {
            if (IsWudao(id)) return WudaoGongfa(id, lv);      // 武道两派(Sects.Wudao.cs)
            switch (id)
            {
                case "xindeng": return new List<GongfaLv> { new GongfaLv("xindeng", lv), new GongfaLv("chuandeng", lv), new GongfaLv("mingjing", lv) };
                case "wudu": return new List<GongfaLv> { new GongfaLv("wudu", lv), new GongfaLv("jiuyou", lv), new GongfaLv("xuesha", 1) };
                case "fengyu": return new List<GongfaLv> { new GongfaLv("tingyu", lv), new GongfaLv("wudu", lv), new GongfaLv("xuesha", lv) };      // 听雨诀: 风雨楼心法
                default: return new List<GongfaLv> { new GongfaLv("qingyun", lv), new GongfaLv("guanwei", lv) };
            }
        }

        /// <summary>配色(0xRRGGBB): 袍色 / 镶边。</summary>
        public static int Robe(string id) => IsWudao(id) ? WudaoRobe(id) : id == "xindeng" ? 0xb8742a : id == "wudu" ? 0x4a2a6e : id == "fengyu" ? 0x2a1418 : 0x2f5f9a;
        public static int Trim(string id) => IsWudao(id) ? WudaoTrim(id) : id == "xindeng" ? 0xe8c060 : id == "wudu" ? 0xa070d0 : id == "fengyu" ? 0xb02a30 : 0xe8efff;

        /// <summary>随身剑为青云独有: 门派为青云, 或未设门派的非邪修(老剧情里的青云 NPC)。其余门派的同定位防御是"法力团"。</summary>
        public static bool UsesGuardSword(Actor a) => a.Sect == "qingyun" || (string.IsNullOrEmpty(a.Sect) && !a.Evil);
        public static string GuardName(Actor a) => UsesGuardSword(a) ? "随身剑" : IsWudao(a.Sect) ? "拳架" : "法力团";      // 武道: 拳架(规则同法力团)
        public static string MeleeName(Actor a) => UsesGuardSword(a) ? "近身斩" : IsWudao(a.Sect) ? "拳" : "法力震";
        /// <summary>法力团颜色: 心灯庙金、风雨楼暗红、雾都/其他邪修紫。</summary>
        public static int OrbColor(Actor a) => a.Sect == "xindeng" ? 0xffd070 : a.Sect == "fengyu" ? 0xc0303a : 0xa060ff;

        /// <summary>把门派配置套到一个修士身上(不改境界)。</summary>
        public static void Apply(Actor a, string id, int gongfaLv = 2)
        {
            a.Sect = id; a.Loadout = LoadoutOf(id); a.Gongfa = GongfaOf(id, gongfaLv); a.Evil = IsEvil(id);
            if (a.Ai != null) a.Ai.Monk = id == "xindeng";
            if (a.Def != null && a.Def.Shield != null) a.Def.Shield.Name = GuardName(a);
        }
    }
}
