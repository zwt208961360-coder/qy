namespace Qingyun.Core
{
    /// <summary>
    /// 人物身体互挡的数值(策划 2026-12-06 定: 人和人不能互相穿过; 队友软推、敌我硬挡; 修士挤得开凡人, 凡人挤不动修士)。
    /// 规则在 Sim.Bodies.cs; 身体 = 竖直胶囊, 半径就是各人的 Actor.HbR(修士 .38~.5、凡人兵 .42、骑兵 .85、血羽鸦 .72), 高 Height 米。
    /// 敌我、AI、玩家同一套, 只按"是不是修士 / 凡人 / 骑兵"分质量, 没有按阵营或关卡的系数。
    /// </summary>
    public sealed class BodyDef
    {
        /// <summary>总开关(false = 回到人可以互相穿过)。</summary>
        public bool On = true;
        /// <summary>身体胶囊的高(米, 从脚底算)。两人脚底高差 ≥ 这个数就不挡(一个在天上飞)。</summary>
        public float Height = 1.75f;
        /// <summary>
        /// 质量(只用来分推开的比例: A 被推开的份额 = mB / (mA + mB))。修士 : 凡人 = 8 : 1 —— 凡人顶修士, 修士只让出 1/9, 等于挤不动;
        /// 骑兵(人 + 马)3。阵眼一类固定物当无穷大(不被推)。
        /// </summary>
        public float MassCult = 1f, MassMortal = 1f, MassCav = 3f;      // 策划 12-06 改: 修士不能直接撞开凡人 → 修士与凡人同质量(各让一半); 原 8 : 1
        /// <summary>
        /// 队友软推: 每秒把重叠量消掉的速率(1/秒; 60 帧下每帧消掉约 15%)。软 = 挤着走得过去、不会自己人卡死自己人; 敌我硬挡 = 每帧把重叠全部推开。
        /// </summary>
        public float AllyRate = 10f;
        /// <summary>敌我硬挡: 每帧消掉重叠的比例(1 = 全部)。</summary>
        public float FoeK = 1f;
        /// <summary>策划 12-06 改: 所有人之间都软推(敌我也按 AllyRate 软推, 不再每帧全推开)。false = 回到敌我硬挡。</summary>
        public bool AllSoft = true;
        /// <summary>
        /// 软推的底线: 重叠最多容许到两人半径和的这个比例(.3 → 两个凡人最多叠进 .25 米), 再深的部分当帧全部推开。
        /// 软推只管"挤着擦肩"; 相向冲来时软推的速率跟不上两人的速度, 没有这条就会直接穿心而过。
        /// </summary>
        public float SoftMaxOverlap = .3f;
        /// <summary>击退撞到敌方的身体: 两人沿接触方向的击退速度按质量做一次完全非弹性的分摊(被撞的人跟着退, 撞人的停下)。</summary>
        public bool KbTransfer = true;
        /// <summary>人用的空间网格格子边长(米; 大于两人半径之和的最大值 .85 + .85)。</summary>
        public float Cell = 2f;
        /// <summary>
        /// 盾兵列阵时相邻两人的间距(米, 中心到中心)。盾板宽 WeaponShapes.Shield.Width(.8 米) → 默认 1.0 米时板与板之间留 .2 米的缝:
        /// 正面刺来的枪多数扎在盾上, 少数从缝里穿过去(实测见 Docs/DESIGN_碰撞体积.md「第一、二步实现记录」)。
        /// 皇城黑甲盾兵的横队、观星楼禁军门前列阵用这个数; 散开站岗的盾兵不受影响。
        /// </summary>
        public float ShieldRowSp = 1.2f;      // 策划 12-06: 1.0 → 1.2, 让枪更常从缝里刺到后排
    }

    public partial class Tuning
    {
        /// <summary>人物身体互挡(Sim.Bodies.cs)。</summary>
        public BodyDef BODY = new BodyDef();
    }
}
