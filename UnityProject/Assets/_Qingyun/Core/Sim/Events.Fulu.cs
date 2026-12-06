namespace Qingyun.Core
{
    /// <summary>符箓两派的表现事件(默认空实现; Game/GameEvents.Fulu.cs 转给 FuluFx)。兵马本身是普通 Actor, 由 ActorView 按 Tag(fl_shield 护坛兵 / fl_thunder 雷兵 / fl_general 神将 / fl_bone / fl_shade / fl_heaven 上坛天将)画。</summary>
    public partial class SimEvents
    {
        /// <summary>起手: kind 0 = 都功印·立坛(读条), 1 = 黄铜瓶·立契, 2 = 五雷符, 3 = 勾魂符。</summary>
        public virtual void FuluCast(Actor a, int kind) { }
        /// <summary>坛立起 / 收起(坛的位置在 a.FlAltar)。</summary>
        public virtual void FuluAltar(Actor a, bool on) { }
        /// <summary>固定坛(法坛 / 契坛, Sim.Fulu.Site.cs)摆好 / 没了(被打坏、被拆、换场景)。有没有人在用看 s.User, 耐久看 s.S。</summary>
        public virtual void FuluSite(FlSite s, bool on) { }
        /// <summary>上坛天将请下来(on = true) / 回天、被打散、随坛散(on = false)。画面给它加金光(FuluFx)。</summary>
        public virtual void FuluHeaven(Actor a, bool on) { }
        /// <summary>落雷预警圈: kind 0 = 五雷符, 1 = 雷兵掌心雷; warn 秒后落下。</summary>
        public virtual void FuluWarn(Vec3 at, float r, float warn, int kind) { }
        /// <summary>落雷 / 勾魂符命中: kind 0 = 五雷符, 1 = 掌心雷, 2 = 勾魂符。</summary>
        public virtual void FuluStrike(Vec3 at, float r, int kind) { }
    }
}
