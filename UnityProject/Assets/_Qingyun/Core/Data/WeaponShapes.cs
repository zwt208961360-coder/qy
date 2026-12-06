using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>武器的体是什么形状: 线段(带半径 = 胶囊) / 薄板(有宽有高有厚的长方体)。</summary>
    public enum WeaponShapeKind { Segment, Plate }

    /// <summary>
    /// 一件武器的体(米)。Core 的命中判定与画面侧的模型尺寸读同一张表(WeaponShapes.All, 日后导出)。
    /// 线段类: 握持点在胸口(Actor.Chest)前 HandFwd、右 HandSide 处; 出手时整件沿出手方向再前送 Thrust;
    ///   刃/杆从握持点往前 Len − Grip 米(Grip = 握在手后面的那一截); 判定线段从胸口前 Start 米一直到尖端(手臂和握持段也算挡路)。
    ///   挥砍类(SweepDeg &gt; 0): 以出手方向为中线、从右往左扫过 SweepDeg 度, 用 SweepN 条线段近似扫过的扇面。
    /// 板类(盾): 板心在脚底上方 CenterUp、身前 Fwd 处, 板面法线 = 持盾者的朝向(Actor.Yaw), 宽 Width、高 Height、厚 Thick。
    /// </summary>
    public sealed class WeaponShape
    {
        public string Id, Name; public WeaponShapeKind Kind;
        /// <summary>线段: 全长 / 半径 / 握在手后面的长度 / 握持点相对胸口(前、右) / 出手前送 / 判定线段起点(胸口前) / 挥砍扇面(度)与线段数。</summary>
        public float Len, Radius, Grip, HandFwd, HandSide, Thrust, Start, SweepDeg; public int SweepN = 1;
        /// <summary>板: 宽 / 高 / 厚 / 板心离脚底的高度 / 板心在身前多远。</summary>
        public float Width, Height, Thick, CenterUp, Fwd;
        /// <summary>尖端离胸口多远(线段类; 握持点 + 前送 + 手前那一截)。</summary>
        public float Tip => HandFwd + Thrust + Len - Grip;
    }

    /// <summary>
    /// 武器体表(第二步: 凡人的枪、盾、刀、弓箭, 修士随身剑的近身斩)。飞剑、剑气等法宝的体第三步再做, 这里先不列。
    /// 静态字段, 离线可改; 改了尺寸画面侧要跟着改模型(同一张表)。
    /// </summary>
    public static class WeaponShapes
    {
        /// <summary>总开关(false = 回到旧的"距离 + 锥角"判定)。</summary>
        public static bool On = true;

        /// <summary>长枪: 2.6 米的杆, 半径 3.5 厘米; 握在离尾端 .6 米处, 刺出时前送 .75 米 → 尖端离胸口 3.1 米。</summary>
        public static readonly WeaponShape Spear = new WeaponShape
        { Id = "spear", Name = "长枪", Kind = WeaponShapeKind.Segment, Len = 2.6f, Radius = .035f, Grip = .6f, HandFwd = .35f, HandSide = 0f, Thrust = .75f, Start = .3f };

        /// <summary>刀(剑盾兵的佩刀、弓手的短刀): .95 米的刃, 半径 6 厘米; 手臂 .7 米; 从右往左挥过 100 度, 7 条线段 → 刃尖离肩 1.65 米。</summary>
        public static readonly WeaponShape Blade = new WeaponShape
        { Id = "blade", Name = "刀", Kind = WeaponShapeKind.Segment, Len = .95f, Radius = .06f, Grip = 0f, HandFwd = .7f, HandSide = .15f, Thrust = 0f, Start = .25f, SweepDeg = 100f, SweepN = 7 };

        /// <summary>
        /// 修士随身剑的近身斩: 剑身 1.1 米、半径 .1 米(比刀略宽: 剑上带剑芒); 斩击够得着的距离沿用 MISC.MELEE_REACH(3.6 米, 含前冲与剑芒),
        /// 扫过 MISC.MELEE_CONE(110 度), 13 条线段(3.6 米处两线相距约 .6 米, 小于一个人的身宽)。Tip 不用于判定(见 Sim.MeleeSweep)。
        /// </summary>
        public static readonly WeaponShape SuishenSword = new WeaponShape
        { Id = "suishen_sword", Name = "随身剑", Kind = WeaponShapeKind.Segment, Len = 1.1f, Radius = .1f, Grip = .18f, HandFwd = .5f, HandSide = .15f, Thrust = 0f, Start = .3f, SweepDeg = 110f, SweepN = 13 };

        /// <summary>拳脚(凡人兵器全坏了; Sim.MortalArms.cs): .3 米、半径 6 厘米, 直拳前送 .3 米 → 拳头离胸口 1.2 米。</summary>
        public static readonly WeaponShape Fist = new WeaponShape
        { Id = "fist", Name = "拳脚", Kind = WeaponShapeKind.Segment, Len = .3f, Radius = .06f, Grip = 0f, HandFwd = .6f, HandSide = .1f, Thrust = .3f, Start = .25f };

        /// <summary>箭: 很细的短线段(.75 米, 半径 1.5 厘米), 沿弹道扫过(每帧从上一位置到这一位置)。</summary>
        public static readonly WeaponShape Arrow = new WeaponShape
        { Id = "arrow", Name = "箭", Kind = WeaponShapeKind.Segment, Len = .75f, Radius = .015f };

        /// <summary>床弩矢: 1.4 米、半径 4 厘米。</summary>
        public static readonly WeaponShape Bolt = new WeaponShape
        { Id = "bolt", Name = "床弩矢", Kind = WeaponShapeKind.Segment, Len = 1.4f, Radius = .04f };

        /// <summary>盾(剑盾兵、破阵手): 宽 .8、高 1.0、厚 .05 米的板, 板心离脚底 1.0 米(盖住膝到肩, 头露在上面)、在身前 .45 米。</summary>
        public static readonly WeaponShape Shield = new WeaponShape
        { Id = "shield", Name = "盾", Kind = WeaponShapeKind.Plate, Width = .8f, Height = 1.0f, Thick = .05f, CenterUp = 1.0f, Fwd = .45f };

        /// <summary>全部(画面侧按 Id 对模型)。</summary>
        public static IEnumerable<WeaponShape> All { get { yield return Spear; yield return Blade; yield return SuishenSword; yield return Fist; yield return Arrow; yield return Bolt; yield return Shield; } }
    }
}
