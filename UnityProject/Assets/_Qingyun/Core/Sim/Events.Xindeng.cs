namespace Qingyun.Core
{
    /// <summary>心灯庙事件(表现层覆写: Game/GameEvents.Xindeng.cs)。默认空实现。</summary>
    public partial class SimEvents
    {
        /// <summary>镇心印开始结印(tgt=null: 结印被打断/印散)。</summary>
        public virtual void XdSealCast(Actor a, Actor tgt) { }
        /// <summary>卍印离手开始飞行。</summary>
        public virtual void XdSealFire(Actor a, SealShot s) { }
        /// <summary>卍印结束: hitActor 非空且 hit=true → 命中镇身; hit=false 且 hitActor 非空 → 被格挡; 都为空 → 撞墙/飞尽。</summary>
        public virtual void XdSealEnd(SealShot s, Actor hitActor, bool hit) { }
        /// <summary>狮子吼(半径 / 驱散云团半径)。</summary>
        public virtual void XdRoar(Actor a, float r, float mistR) { }
        /// <summary>金刚定开始(on=true) / 结束。</summary>
        public virtual void XdVajra(Actor a, bool on) { }
        /// <summary>精防·灯焰反照: a 把来剑 w 反弹回其主人。</summary>
        public virtual void XdLampReflect(Actor a, Weapon w) { }
        /// <summary>传灯手灼心: tgt 被 by 的灯焰掌命中。</summary>
        public virtual void XdBurn(Actor tgt, Actor by) { }
        /// <summary>心灯被毁(broken=true) / 复燃。</summary>
        public virtual void XdLampOut(Actor a, bool broken) { }
    }
}
