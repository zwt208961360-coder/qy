using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>邪道第二章·夜袭灵光寺 HUD: 目标行、心灯 / 金刚护寺阵(三座护法灯塔)状态、元婴驰援倒计时、逃离距离(Sim.EvilTemple.cs)。</summary>
    public partial class Hud
    {
        static string TempleGoal(Sim sim, Actor P)
        {
            if (sim.TempleElderPhase > 0)
                return "目标：逃出灵光寺 " + Mathf.RoundToInt(TempleTune.EscapeR) + " 米外 · 已离 " + Mathf.RoundToInt(Sim.FlatDist(P.Pos, Sim.TempleEscapeC)) + " 米";
            if (sim.WardOn) return "目标：先毁三座护法灯塔，再诛尽守敌";
            var L = sim.EvilLamp; bool lamp = L != null && L.State != StructState.Destroyed;
            return lamp ? "目标：打碎大殿心灯，诛尽守敌" : "目标：援军到前诛尽守敌";
        }

        void DrawTempleStatus(Sim sim, Actor P, Rect r, float y, float lh, float s)
        {
            TempleWardFx.Get();      // 确保护寺阵特效层已建立
            // —— 心灯 + 护寺阵 ——
            var L = sim.EvilLamp; bool broken = L == null || L.State == StructState.Destroyed;
            string lamp = "心灯 " + (broken ? "[已灭]" : "[常明 " + Mathf.RoundToInt(L.MaxHp > 0 ? L.Hp / L.MaxHp * 100 : 0) + "%]");
            var W = sim.Ward; string ward = "";
            if (W != null)
            {
                if (!W.On) ward = "    金刚护寺阵 [已破]";
                else
                {
                    ward = "    护法灯塔";
                    foreach (var n in W.Nodes)
                    {
                        string nm = n.Name.Length > 0 ? n.Name.Substring(n.Name.Length - 1) : "";
                        ward += "  " + nm + (n.State == StructState.Destroyed ? "[毁]" : "[" + Mathf.RoundToInt(n.MaxHp > 0 ? n.Hp / n.MaxHp * 100 : 0) + "%]");
                    }
                    if (W.PulseWarn) ward += "   金光蓄势！";
                }
            }
            Color lc = broken && (W == null || !W.On) ? new Color(.7f, .68f, .62f) : new Color(1f, .88f, .5f);
            if (W != null && W.On && W.PulseWarn) lc = Color.Lerp(lc, new Color(1f, 1f, .85f), .5f + .5f * Mathf.Sin(Time.unscaledTime * 18f));
            Text(new Rect(r.x, y, r.width, lh), lamp + ward, _lbl, lc, TextAnchor.MiddleCenter); y += lh;

            // —— 元婴驰援倒计时 / 逃离倒计时 ——
            string tl; Color tc;
            if (sim.TempleElderPhase > 0)
            {
                float e = Mathf.Max(0, sim.TempleEscapeLeft);
                tl = (sim.TempleElderPhase == 1 ? "金光破云，元婴将至" : "照夜尊者（元婴）追杀中") + "   逃离时限 " + Mathf.CeilToInt(e) + " 秒";
                tc = new Color(1f, .3f + .2f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)), .25f);
            }
            else
            {
                float t = Mathf.Max(0, sim.TempleTimeLeft); int m = Mathf.FloorToInt(t / 60f), sec = Mathf.FloorToInt(t % 60f);
                tl = "正道元婴驰援   " + m + ":" + sec.ToString("00");
                tc = t > 120 ? new Color(.92f, .9f, .85f) : t > 60 ? new Color(1f, .8f, .4f) : new Color(1f, .35f, .25f, t > 30 ? 1f : .65f + .35f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)));
            }
            Text(new Rect(r.x, y, r.width, lh), tl, _lbl, tc, TextAnchor.MiddleCenter);
        }
    }
}
