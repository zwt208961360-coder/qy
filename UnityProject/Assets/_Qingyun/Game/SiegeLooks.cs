using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 邪道第五章「皇城」里按 Actor.Kind 区分的外观(Core 给的 Look/Tag 沿用旧角色: 秦怀素借了 "lin"(林霜的女模), 厉无咎借 "xueying")。
    /// 这里按 Kind 覆盖成各自的样子; 其余攻守双方的小兵仍按 Tag(xueying / guishou / linchuan / qinyue / bailu / hansong / suzhi / mingdeng)走原映射。
    /// </summary>
    public static class SiegeLooks
    {
        public static bool TryLook(Actor a, out Look L)
        {
            switch (a.Kind)
            {
                case "qinhuaisu": L = new Look { Robe = 0xe6ebf2, Trim = 0x2f5f9a, Hair = 0x1a1a20, Belt = 0x8a6a2a, Outer = 0x284f86, Heavy = true, Scale = 1.08f }; return true;      // 守将秦怀素: 白甲青披
                case "lishu": L = new Look { Robe = 0x1a1014, Trim = 0xc0902a, Hair = 0x100c0c, Belt = 0x6a1a1c, Outer = 0x3a0e14, Heavy = true, Scale = 1.07f }; return true;      // 厉无咎: 黑袍金绣
                case "tujiu": L = new Look { Robe = 0x30303e, Trim = 0x8a8aa8, Hair = 0x2a2420, Beard = true, Scale = 1.03f }; return true;      // 屠九: 灰袍, 胡子
            }
            L = default(Look); return false;
        }

        public static bool TryModel(Actor a, out string id, out bool recolor)
        {
            recolor = true;
            switch (a.Kind)
            {
                case "qinhuaisu": id = "disciple_m"; return true;
                case "lishu": id = "evil_m"; return true;
                case "tujiu": id = "wudu"; return true;
            }
            id = null; recolor = false; return false;
        }
    }
}
