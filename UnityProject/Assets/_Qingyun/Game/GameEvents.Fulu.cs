using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>符箓两派事件 → FuluFx(联机房主静默时不重复呈现; 粒子部分 Sim 已经另发 Burst)。</summary>
    public partial class GameEvents
    {
        FuluFx FlFx { get { return Silent ? null : FuluFx.Ensure(); } }
        public override void FuluCast(Actor a, int kind) { var f = FlFx; if (f != null) f.OnCast(a, kind); }
        public override void FuluAltar(Actor a, bool on) { var f = FlFx; if (f != null) f.OnAltar(a, on); }
        public override void FuluSite(FlSite s, bool on) { var f = FlFx; if (f != null) f.OnSite(s, on); }
        public override void FuluHeaven(Actor a, bool on) { var f = FlFx; if (f != null) f.OnHeaven(a, on); }
        public override void FuluWarn(Vec3 at, float r, float warn, int kind) { var f = FlFx; if (f != null) f.OnWarn(at, r, warn, kind); }
        public override void FuluStrike(Vec3 at, float r, int kind) { var f = FlFx; if (f != null) f.OnStrike(at, r, kind); }
    }
}
