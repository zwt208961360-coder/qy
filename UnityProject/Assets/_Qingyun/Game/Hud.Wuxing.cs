using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 基础五行诀 HUD: 技能栏「五行」格(悬着哪一行 / 化后的名字、能量量填充条、可用次数、快散时闪)与准星旁「土/木/金/水/火」;
    /// 观星楼: 阁内禁飞提示、四层机关柱靠近提示、浑天仪炸开后的震荡计时。
    /// </summary>
    public partial class Hud
    {
        void AddWuxingSlot(Actor P)
        {
            if (!Sim.T.WX.On || P.Realm <= 0) return;
            var sl = new Slot { Key = KeyBinds.Label("wx_draw"), Has = true, Name = "五行", Sub = "放" + KeyBinds.Label("wx_cast") + " 附" + KeyBinds.Label("wx_imbue"), Dur = 0 };
            if (P.WxDrawT > 0 && P.WxSrc != null)
            {
                sl.Name = "摄" + Wuxing.Name(P.WxSrc.El); sl.Tint = WuxingFx.Col(P.WxSrc.El); sl.Dur = P.WxDrawMax > 0 ? 1f - P.WxDrawT / P.WxDrawMax : 0; sl.Sub = "摄取中";
            }
            else if (P.WxEl != Wx.None)
            {
                var c = WuxingFx.Col(P.WxEl, P.WxForm); if (P.WxHoldT < 3f) { float k = .45f + .55f * Mathf.Abs(Mathf.Sin(Time.time * 9f)); c = new Color(c.r * k, c.g * k, c.b * k, 1); }
                sl.Name = Wuxing.Label(P.WxEl, P.WxForm); sl.Tint = c; sl.Dur = Mathf.Clamp01(P.WxAmt); sl.Sub = "×" + P.WxN + "  " + Mathf.CeilToInt(P.WxHoldT) + "秒";
                sl.Active = P.WxPend != Wx.None;
            }
            else if (P.WxPend != Wx.None)
            {
                sl.Name = "附" + Wuxing.Label(P.WxPend, P.WxPendForm); sl.Tint = WuxingFx.Col(P.WxPend, P.WxPendForm); sl.Active = true; sl.Dur = Mathf.Clamp01(P.WxPendT / 10f); sl.Sub = "下一击";
            }
            _slots.Add(sl);
        }

        // 准星对着的来源(WxAimSource 要沿视线逐点查部件, 不每次 OnGUI 都算: 0.1 秒一次)
        WxSrc _wxAim; float _wxAimT = -9; Actor _wxAimFor;
        bool GxNoFly(Actor P) => Sim != null && Sim.Env is GuanxingEnv && !P.Dead && GuanxingPlan.Indoor(P.Pos);

        void DrawWuxing(Actor P, float W0, float H0, float s)
        {
            float cx = W0 * .5f, cy = H0 * .5f;
            // —— 准星旁: 对准可摄取的东西时显示它属哪一行 ——
            if (Sim.T.WX.On && P.Realm > 0 && !P.Dead && Cam != null && P.CtlW == null && Sim.Mode == GameMode.Fight)
            {
                if (Time.unscaledTime - _wxAimT > .1f || _wxAimFor != P) { _wxAimT = Time.unscaledTime; _wxAimFor = P; _wxAim = Sim.WxCanUse(P) ? Sim.WxAimSource(P) : null; }
                var src = _wxAim;
                if (src != null && src.Kind != WxSrcKind.Air && src.El != Wx.None)
                {
                    // 只在真对准时显示(没对上任何东西时 Core 会退回脚下的地面, 那不算「对准」)
                    var o = Cam.transform.position; var f = Cam.transform.forward; var p = U.V(src.Point);
                    bool onRay = Vector3.Cross(p - o, f).magnitude < 1.6f && Vector3.Dot(p - o, f) > 0;
                    if (onRay)
                    {
                        var c = WuxingFx.Col(src.El); float a = P.WxDrawT > 0 ? .5f : 1f;
                        Box(new Rect(cx + 18 * s, cy - 30 * s, 30 * s, 30 * s), new Color(0, 0, 0, .45f * a)); Frame(new Rect(cx + 18 * s, cy - 30 * s, 30 * s, 30 * s), new Color(c.r, c.g, c.b, .9f * a), 1.5f);
                        Text(new Rect(cx + 18 * s, cy - 30 * s, 30 * s, 30 * s), Wuxing.Name(src.El), _title, new Color(c.r, c.g, c.b, a), TextAnchor.MiddleCenter);
                    }
                }
            }
            // —— 观星楼 ——
            if (!(Sim.Env is GuanxingEnv) || Sim.Gx == null) return;
            var G = Sim.Gx;
            if (GxNoFly(P)) Text(new Rect(W0 - 220 * s, H0 - 84 * s, 200 * s, 22), "阁内 · 不能飞行", _small, new Color(1f, .75f, .45f), TextAnchor.MiddleRight);
            var m = G.Marked;
            if (m != null && m.State != StructState.Destroyed && !G.Blasted && !P.Dead && m.Boxes.Count > 0)
            {
                var b = m.Boxes[0]; var mid = new Vec3(b.X, (b.Y0 + b.Y1) * .5f, b.Z); float dist = mid.DistanceTo(P.Chest);
                if (dist < 18f)
                {
                    bool front; var sp = ToScreen(mid, out front);
                    float pulse = .65f + .35f * Mathf.Sin(Time.time * 5f); var gc = new Color(1f, .82f, .4f, pulse);
                    if (front) { Frame(new Rect(sp.x - 26 * s, sp.y - 40 * s, 52 * s, 80 * s), gc, 2f); Text(new Rect(sp.x - 120 * s, sp.y - 62 * s, 240 * s, 20 * s), "机关柱 " + Mathf.RoundToInt(dist) + "m", _small, gc, TextAnchor.MiddleCenter); }
                    Text(new Rect(0, H0 * .22f, W0, 24), "四层机关柱：打断它，观星台的浑天仪就会炸开，台上敌人震荡 " + Mathf.RoundToInt(GxTune.ArmillaryStunT) + " 秒", _lbl, new Color(1f, .85f, .5f, .9f), TextAnchor.MiddleCenter);
                }
            }
            if (G.Blasted && G.ShockLeft > 0) Text(new Rect(0, H0 * .22f, W0, 24), "浑天仪炸开 · 台上敌人震荡 " + G.ShockLeft.ToString("0.0") + " 秒", _lbl, new Color(1f, .8f, .4f), TextAnchor.MiddleCenter);
        }
    }
}
