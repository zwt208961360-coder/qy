namespace Qingyun.Core
{
    /// <summary>符箓两派的心法(规则与数值在 Sim.Fulu.cs 的 FuluTune; 说明见 Docs/SETTINGS_符箓门派.md)。</summary>
    public partial class Tuning
    {
        void AddFuluGongfa()
        {
            GONGFA["mengwei"] = new GongfaDef
            {
                Id = "mengwei", Name = "盟威箓", Kind = "主修·龙虎坛", Hp = new Coef(.08f, .06f),
                Desc = "气血；召将的兵马数：1~2 层 2 盾 1 雷，3 层 2 盾 2 雷，4 层起 3 盾 2 雷；体内五行·阳木（雷）",
                Note = "都功印·召将：站定 1.2 秒盖印立坛（30 法力，冷却 26 秒），兵马在坛前成阵 24 秒，只在坛周 18 米内接敌、不追逃兵；施法者离坛 22 米以外累计 2 秒 = 犯戒，兵马当场散去、冷却再加 12 秒。五雷符打谁，兵马就集火谁",
            };
            GONGFA["mingqi"] = new GongfaDef
            {
                Id = "mingqi", Name = "冥契", Kind = "主修·冥约会", Hp = new Coef(.06f, .04f), Spd = new Coef(.08f, .04f),
                Desc = "气血、身法；立契的骨卒数：1~2 层 4 只，3 层 5 只，4 层起 6 只；体内五行·阴金",
                Note = "黄铜瓶·立契：付 10 法力定金立契（冷却 24 秒），骨卒跟 15 秒，专咬气血比例最低的人。欠债 = 最大法力 30%，骨卒每咬出 1 点伤害抵 1 点债，咬死修士或勾魂得手则债清；契满/收兵时剩下的债先扣法力，不够的骨军反咬主人扣气血（不致死）。主人倒下，骨卒乱咬 4 秒后散去",
            };
        }
    }
}
