using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>风雨楼/羽灯事件 → FengyuFx(联机房主静默时不重复呈现; 粒子部分 Sim 已经另发 Burst, 客人也能看到)。</summary>
    public partial class GameEvents
    {
        FengyuFx FyFx { get { return Silent ? null : FengyuFx.Ensure(); } }
        public override void PiaoyaoStart(Actor a) { var f = FyFx; if (f != null) f.OnPiaoyao(a); }
        public override void YoumingCharge(Actor a) { var f = FyFx; if (f != null) f.OnCharge(a); }
        public override void YoumingReady(Actor a) { var f = FyFx; if (f != null) f.OnReady(a); }
        public override void YoumingFire(Actor a, Weapon w) { var f = FyFx; if (f != null) f.OnFire(a, w); }
        public override void YoumingBurst(Vec3 pos, int kind) { var f = FyFx; if (f != null) f.OnBurst(pos, kind); }
        public override void FabaoShatter(Vec3 pos, int kind) { var f = FyFx; if (f != null) f.OnShatter(pos, kind); }
        public override void PhantomSpawn(Actor ph) { var f = FyFx; if (f != null) f.OnFeathers(ph.Chest, true); }
        public override void PhantomFade(Vec3 pos, bool shattered) { var f = FyFx; if (f != null) f.OnFeathers(pos, false, shattered); }
    }
}
