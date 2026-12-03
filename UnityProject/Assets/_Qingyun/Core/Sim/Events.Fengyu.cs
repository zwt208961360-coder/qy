namespace Qingyun.Core
{
    /// <summary>风雨楼/羽灯的表现事件(默认空实现; Game/GameEvents.Fengyu.cs 转给 FengyuFx)。持续状态(飘摇残影、蓄力光、悬浮的刺、雨丝)由 FengyuFx 直接读 Actor 字段绘制。</summary>
    public partial class SimEvents
    {
        /// <summary>飘摇起手(折点在 a.PiaoP0..P3)。</summary>
        public virtual void PiaoyaoStart(Actor a) { }
        /// <summary>幽冥刺开始蓄力。</summary>
        public virtual void YoumingCharge(Actor a) { }
        /// <summary>幽冥刺蓄满, 悬浮待发。</summary>
        public virtual void YoumingReady(Actor a) { }
        /// <summary>幽冥刺射出。</summary>
        public virtual void YoumingFire(Actor a, Weapon w) { }
        /// <summary>幽冥刺爆裂: kind 0 = 命中身体, 1 = 毁法宝, 2 = 消散。</summary>
        public virtual void YoumingBurst(Vec3 pos, int kind) { }
        /// <summary>法宝被毁碎裂: kind 0 = 随身剑/飞剑, 1 = 玉盾, 2 = 黑煞真气, 3 = 控水珠。</summary>
        public virtual void FabaoShatter(Vec3 pos, int kind) { }
        /// <summary>羽灯幻化出一只鸟妖。</summary>
        public virtual void PhantomSpawn(Actor ph) { }
        /// <summary>鸟妖消散(shattered = 被打散)。</summary>
        public virtual void PhantomFade(Vec3 pos, bool shattered) { }
    }
}
