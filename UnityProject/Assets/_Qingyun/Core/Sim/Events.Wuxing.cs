namespace Qingyun.Core
{
    /// <summary>
    /// 五行诀的表现事件(默认空实现; 画面层接)。持续状态(身前悬着的一团、摄取进度、身上的湿/火/风/照见、雨幕/灯火区域、飞行法宝的附着)
    /// 由画面层直接读 Actor.Wx* 字段、Sim.WxZones、Sim.WxTagOf(weapon) 绘制。
    /// </summary>
    public partial class SimEvents
    {
        /// <summary>开始摄取: 从 src.Point 往 a 身前拉一道流线(src.El 的颜色), 持续 a.WxDrawMax 秒。</summary>
        public virtual void WxDrawStart(Actor a, WxSrc src) { }
        /// <summary>摄取被打断/取消(流线断掉)。</summary>
        public virtual void WxDrawFail(Actor a) { }
        /// <summary>摄成一团, 悬在身前(化过的看 form)。</summary>
        public virtual void WxDrawn(Actor a, Wx el, WxForm form, Vec3 from) { }
        /// <summary>悬着的一团散掉(换元素 / 太久没用 / 火耗尽法力 / 倒下)。</summary>
        public virtual void WxDisperse(Actor a, Wx el, WxForm form) { }
        /// <summary>放: at = 落点(金针/藤蔓/火/剑芒由飞行法宝自己画; 水团/风在受益人身上; 雨幕/灯火见 WxZoneStart; 土墙见 WxWallRaised)。</summary>
        public virtual void WxCast(Actor a, Wx el, WxForm form, Vec3 at) { }
        /// <summary>附: 一团从身前挪到法宝上(待发)。</summary>
        public virtual void WxImbue(Actor a, Wx el, WxForm form) { }
        /// <summary>附着的这一件出手了(法宝带上元素光, 之后 Sim.WxTagOf(w) 非空直到它不再飞行)。</summary>
        public virtual void WxImbueFired(Actor a, Weapon w, Wx el, WxForm form) { }
        /// <summary>五行命中(金针/藤蔓/火命中, 或附着的法宝命中)。</summary>
        public virtual void WxHit(Actor b, Wx el, WxForm form, Vec3 at) { }
        /// <summary>被点燃(之后 b.WxBurnT &gt; 0 期间身上有火)。</summary>
        public virtual void WxIgnite(Actor b) { }
        /// <summary>雨幕 / 灯火出现(之后在 Sim.WxZones 里, Life 归零消失)。</summary>
        public virtual void WxZoneStart(WxZone z) { }
        /// <summary>土墙立起(动态部件, 不在场景原有的部件表里: 画面层要自己按 s 的盒子画一道墙)。</summary>
        public virtual void WxWallRaised(Structure s, Actor by) { }
        /// <summary>土墙没了(broken = 被打穿; 否则到时自己塌)。</summary>
        public virtual void WxWallGone(Structure s, bool broken) { }
        /// <summary>切换了体内五行(五行妙诀/掌诀之后出 el/form 这一行; 当前值也在 a.WxInnerEl / WxInnerForm)。</summary>
        public virtual void WxInnerSwitch(Actor a, Wx el, WxForm form) { }
    }
}
