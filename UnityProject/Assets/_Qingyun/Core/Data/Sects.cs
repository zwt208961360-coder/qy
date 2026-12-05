using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>门派配置(联机选门派 / 单人关卡共用): 法宝(Loadout)、功法、配色。见 Docs/SETTINGS_邪道线·风雨楼·心灯庙.md 第 6 节。</summary>
    public static class Sects
    {
        public static readonly string[] Ids = { "qingyun", "xindeng", "wudu", "fengyu" };
        public static readonly string[] Names = { "青云", "心灯庙", "雾都", "风雨楼" };
        public static int Index(string id) { for (int i = 0; i < Ids.Length; i++) if (Ids[i] == id) return i; return 0; }
        public static string Name(string id) => Names[Index(id)];
        public static bool IsEvil(string id) => id == "wudu" || id == "fengyu";

        public static Loadout LoadoutOf(string id) { var L = DefaultOf(id); L.Pool = id == "xindeng" || id == "wudu" || id == "fengyu" ? id : "qingyun"; return L; }

        /// <summary>
        /// 门派可用法宝: 不在门派默认配置里(避免一下改变所有关卡的平衡), 但同门派的玩家在背包里都算「已有」, 可以自己装上(Gear.Owned 经 Loadout.Pool 读取)。
        /// 青云: 梯云纵(身法, 替以身合剑)、护体剑罡(防御); 雾都: 血蝠(神通); 风雨楼: 判书、匿众纱(不占位神通)、蝉蜕衣(防御)。心灯庙这一批没有。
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
            switch (id)
            {
                case "xindeng": return new List<GongfaLv> { new GongfaLv("xindeng", lv), new GongfaLv("chuandeng", lv), new GongfaLv("mingjing", lv) };
                case "wudu": return new List<GongfaLv> { new GongfaLv("wudu", lv), new GongfaLv("jiuyou", lv), new GongfaLv("xuesha", 1) };
                case "fengyu": return new List<GongfaLv> { new GongfaLv("tingyu", lv), new GongfaLv("wudu", lv), new GongfaLv("xuesha", lv) };      // 听雨诀: 风雨楼心法
                default: return new List<GongfaLv> { new GongfaLv("qingyun", lv), new GongfaLv("guanwei", lv) };
            }
        }

        /// <summary>配色(0xRRGGBB): 袍色 / 镶边。</summary>
        public static int Robe(string id) => id == "xindeng" ? 0xb8742a : id == "wudu" ? 0x4a2a6e : id == "fengyu" ? 0x2a1418 : 0x2f5f9a;
        public static int Trim(string id) => id == "xindeng" ? 0xe8c060 : id == "wudu" ? 0xa070d0 : id == "fengyu" ? 0xb02a30 : 0xe8efff;

        /// <summary>随身剑为青云独有: 门派为青云, 或未设门派的非邪修(老剧情里的青云 NPC)。其余门派的同定位防御是"法力团"。</summary>
        public static bool UsesGuardSword(Actor a) => a.Sect == "qingyun" || (string.IsNullOrEmpty(a.Sect) && !a.Evil);
        public static string GuardName(Actor a) => UsesGuardSword(a) ? "随身剑" : "法力团";
        public static string MeleeName(Actor a) => UsesGuardSword(a) ? "近身斩" : "法力震";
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
