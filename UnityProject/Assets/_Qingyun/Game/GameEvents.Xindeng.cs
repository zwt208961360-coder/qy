using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>心灯庙事件 → XindengFx(瞬时特效)。持续性表现(佛光/金身/卍印飞行/金光锁链)由 XindengFx 每帧读 Sim 状态绘制。</summary>
    public partial class GameEvents
    {
        XindengFx XdFx => Silent ? null : XindengFx.Get();

        public override void XdSealCast(Actor a, Actor tgt) { var f = XdFx; if (f != null && tgt != null) f.Flash(a.Chest, new UnityEngine.Color(1f, .82f, .3f), 1.6f, .45f); }
        public override void XdSealFire(Actor a, SealShot s) { var f = XdFx; if (f != null) f.Flash(s.Pos, new UnityEngine.Color(1f, .85f, .35f), 2.2f, .3f); }
        public override void XdSealEnd(SealShot s, Actor hitActor, bool hit)
        {
            var f = XdFx; if (f == null) return;
            if (hit && hitActor != null) { f.Flash(hitActor.Chest, new UnityEngine.Color(1f, .8f, .25f), 3.2f, .5f); f.ChainBurst(hitActor); }
            else f.Flash(s.Pos, new UnityEngine.Color(1f, .85f, .45f), 1.4f, .3f);
        }
        public override void XdRoar(Actor a, float r, float mistR) { var f = XdFx; if (f != null) f.Roar(a, r, mistR); }
        public override void XdVajra(Actor a, bool on) { var f = XdFx; if (f != null && on) f.Flash(a.Chest, new UnityEngine.Color(1f, .75f, .25f), 3f, .5f); }
        public override void XdLampReflect(Actor a, Weapon w) { var f = XdFx; if (f != null) f.Flash(w.Pos, new UnityEngine.Color(1f, .6f, .15f), 2.6f, .45f); }
        public override void XdBurn(Actor tgt, Actor by) { var f = XdFx; if (f != null) f.Flash(tgt.Chest, new UnityEngine.Color(1f, .5f, .1f), 2f, .6f); }
        public override void XdLampOut(Actor a, bool broken) { var f = XdFx; if (f != null && broken) f.Flash(a.Chest + new Vec3(0, .8f, 0), new UnityEngine.Color(.5f, .35f, .2f), 2.5f, .8f); }
    }
}
