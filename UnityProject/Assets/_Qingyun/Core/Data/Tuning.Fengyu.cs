namespace Qingyun.Core
{
    public partial class Tuning
    {
        /// <summary>
        /// 风雨楼功法 · 听雨诀(主修心法)。蓄势与加伤的规则在 Sim.Fengyu.cs(TingyuTick / FengyuDamage);
        /// 法力 +6%/层 也在 Sim.Fengyu.cs 里按层数修正 MaxLing(GongfaDef 没有法力系数)。
        /// </summary>
        void AddFengyuGongfa()
        {
            GONGFA["tingyu"] = new GongfaDef
            {
                Id = "tingyu", Name = "听雨诀", Kind = "主修·风雨楼",
                Desc = "蛰伏蓄势：3 秒不出手后下一击 +40%，每多 1 秒 +10%（上限 80%，每层再 +10%）；法力每层 +6%",
                Note = "飞剑、控水珠、剑气、破雾掌、幽冥刺、近身斩、御剑都算出手；蓄势作用于下一次命中，出手即清零",
            };
        }
    }
}
