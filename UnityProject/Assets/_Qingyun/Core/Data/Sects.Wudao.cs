using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 武道两派(以武入道, 见 Docs/SETTINGS_门派谱.md 第六节、Docs/DESIGN_武道.md): 正道「玄岳」、魔道「修罗场」。
    /// 只出现在关卡阵容里(NPC), 暂不进联机房间 / 试剑塔的门派表(Sects.Ids 不动, 免得改联机协议与塔的门派表)。
    /// 武者不带飞行法宝: 攻击法宝位是「拳罡」(Sim.Wudao.cs), 防御是「拳架」(规则同法力团, 有精防); 一切本事都落在真气(法力条)上。
    /// </summary>
    public static partial class Sects
    {
        public static readonly string[] WudaoIds = { "xuanyue", "xiuluo" };
        public static readonly string[] WudaoNames = { "玄岳", "修罗场" };
        public static bool IsWudao(string id) => id == "xuanyue" || id == "xiuluo";
        static string WudaoName(string id) => id == "xiuluo" ? "修罗场" : "玄岳";

        /// <summary>门派默认配置: 拳架(防御) + 拳罡(攻击位); 玄岳 护体罡气 / 点穴 / 传功, 修罗场 燃血 / 催功。</summary>
        static Loadout WudaoDefault(string id)
        {
            var L = Gear.Empty(); L.Guard = true; L.Quan = true;
            if (id == "xiuluo") { L.Ranxue = true; L.Cuigong = true; }
            else { L.Gang = true; L.Dianxue = true; L.Chuangong = true; }
            L.Pool = id; return L;
        }

        /// <summary>门派功法: 只有一门主修心法(抱元功 / 沸血经)。</summary>
        static List<GongfaLv> WudaoGongfa(string id, int lv) => new List<GongfaLv> { new GongfaLv(id == "xiuluo" ? "xiuluo" : "xuanyue", lv) };

        /// <summary>
        /// 武道配置模板(同 Templates 的用法: 非具名修士按座次轮流取一套; 只在本门默认配置里取舍, 不加件, 都过 Gear.SlotErrors)。
        /// 拳罡人人都带: 不带就打不到飞着的人、也拆不动东西。
        /// </summary>
        public static readonly Dictionary<string, (string Name, System.Action<Loadout> Edit)[]> WudaoTemplates = new Dictionary<string, (string, System.Action<Loadout>)[]>
        {
            ["xuanyue"] = new (string, System.Action<Loadout>)[]
            {
                ("罡气点穴", L => { }),                                   // 默认: 拳架 + 拳罡 + 护体罡气 + 点穴 + 传功
                ("传功护持", L => { L.Dianxue = false; }),               // 不点穴: 跟着队友, 护体、传功
                ("罡气硬桥", L => { L.Chuangong = false; }),             // 不传功: 顶在前面点穴
            },
            ["xiuluo"] = new (string, System.Action<Loadout>)[]
            {
                ("燃血催功", L => { }),                                   // 默认: 拳架 + 拳罡 + 燃血 + 催功
                ("拳罡远打", L => { L.Cuigong = false; }),               // 不催功(不会走火): 拳罡为主
                ("沸血硬拼", L => { L.Ranxue = false; }),                // 不燃血: 只靠沸血经越伤越旺
            },
        };

        static Loadout WudaoTemplate(string id, int i, out string name)
        {
            var L = WudaoDefault(id); var ts = WudaoTemplates[id];
            var t = ts[((i % ts.Length) + ts.Length) % ts.Length]; t.Edit(L); L.Pool = id; name = t.Name; return L;
        }

        /// <summary>配色: 玄岳 素白镶玄黑, 修罗场 古铜镶暗红(Docs/DESIGN_人物与法宝外观差异化.md)。</summary>
        static int WudaoRobe(string id) => id == "xiuluo" ? 0x8a5a2a : 0xe6e2d6;
        static int WudaoTrim(string id) => id == "xiuluo" ? 0x8a1e14 : 0x22262e;
    }
}
