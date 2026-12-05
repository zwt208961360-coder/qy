namespace Qingyun.Core
{
    /// <summary>
    /// 武器的体(Sim.WeaponShapes.cs)的表现事件(默认空实现; 画面层接)。盾板的位置与朝向每帧由画面层调 Sim.ShieldPlateOf(actor, ...) 读,
    /// 武器尺寸读 WeaponShapes.All(与 Core 判定同一张表)。
    /// </summary>
    public partial class SimEvents
    {
        /// <summary>武器扎在盾板上被挡下: holder = 持盾者, by = 出手的人(箭矢为射手, 可能已死), shape = WeaponShape.Id, at = 碰到盾板的点。</summary>
        public virtual void WeaponBlocked(Actor holder, Actor by, string shape, Vec3 at) { }
        /// <summary>武器从盾与盾之间的缝(或盾的边上)穿过去刺中了人: victim = 被刺中的人, beside = 擦过的那面盾的主人, at = 刺中的点。</summary>
        public virtual void WeaponSlipped(Actor victim, Actor by, string shape, Vec3 at, Actor beside) { }
    }
}
