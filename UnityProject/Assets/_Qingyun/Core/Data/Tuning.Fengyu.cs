namespace Qingyun.Core
{
    public partial class Tuning
    {
        /// <summary>
        /// 风雨楼功法 · 听雨诀(主修心法)。蓄势与加伤的规则在 Sim.Fengyu.cs(TingyuTick / FengyuDamage);
        /// 法力 +12%/层 也在 Sim.Fengyu.cs 里按层数修正 MaxLing(GongfaDef 没有法力系数)。
        /// </summary>
        void AddFengyuGongfa()
        {
            GONGFA["tingyu"] = new GongfaDef
            {
                Id = "tingyu", Name = "听雨诀", Kind = "主修·风雨楼",
                Desc = "蛰伏蓄势：3 秒不出手后下一击 +40%，每多 1 秒 +10%（上限 80%，每层再 +10%）；法力每层 +12%；代价：最大气血 -50%；高级（4 层）：幽冥刺射出时自身护体真气随刺而出（真气清零），命中时追加等量伤害，被挡下或相撞消散则一并散去",
                Note = "飞剑、控水珠、剑气、五行掌诀、幽冥刺、近身斩、御剑都算出手；蓄势作用于下一次命中，出手即清零。幽冥刺会限速转向追踪神识锁定的目标，急转侧移或遁法仍可躲开",
            };
        }
    }
}
