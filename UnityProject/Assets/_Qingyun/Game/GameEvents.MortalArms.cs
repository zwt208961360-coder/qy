using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>凡人兵器用坏了(盾碎 / 刀断 / 枪折 / 弓断, Core/Sim/Sim.MortalArms.cs) → MortalArmFx 碎片; 飘字、音效、粒子由 Sim 另发。联机房主静默时不重复呈现。</summary>
    public partial class GameEvents
    {
        public override void ArmBroken(Actor holder, MortalArm arm, Vec3 at)
        {
            if (Silent || arm == null) return;
            MortalArmFx.Get().Break(arm.Kind, at, holder);
        }
    }
}
