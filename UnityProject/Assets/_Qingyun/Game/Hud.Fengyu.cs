using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>风雨楼 HUD: 准星外圈的幽冥刺蓄力环 / 悬浮提示"再按 R 发射"; 右下角 飘摇冷却、幽冥刺状态、羽灯开关与法力消耗、听雨诀蓄势百分比。</summary>
    public partial class Hud
    {
        static readonly Color FyViolet = new Color(.72f, .45f, 1f), FyBlue = new Color(.55f, .85f, 1f);

        void DrawFengyu(Actor P, float W0, float H0, float s)
        {
            var L = P.Loadout; int ty = Sim.GongfaLv(P, "tingyu");
            if (L.Piaoyao || L.Youming || L.Yudeng || ty > 0) FengyuFx.Ensure();
            else return;
            // —— 准星外圈: 幽冥刺 ——
            if (L.Youming && P.YoumingSt > 0 && !P.Dead)
            {
                float cx = W0 * .5f, cy = H0 * .5f, R = 46 * s;
                if (P.YoumingSt == 1)
                {
                    float pr = Mathf.Clamp01(P.YoumingT / Sim.YoumingChargeT);
                    Ring(cx, cy, R, 1, new Color(.2f, .1f, .3f, .55f), 3 * s); Ring(cx, cy, R, pr, FyViolet, 4 * s);
                    Text(new Rect(0, cy + R + 8 * s, W0, 24), "幽冥刺 " + Mathf.RoundToInt(pr * 100) + "%  · 松手作废", _small, FyViolet, TextAnchor.MiddleCenter);
                }
                else
                {
                    float left = Mathf.Max(0, Sim.YoumingHoverT - P.YoumingT), pulse = .65f + .35f * Mathf.Sin(Time.time * 9f);
                    var c = new Color(FyViolet.r, FyViolet.g, FyViolet.b, pulse);
                    Ring(cx, cy, R, 1, c, 4 * s); Ring(cx, cy, R * .82f, left / Sim.YoumingHoverT, new Color(.9f, .75f, 1f, .8f), 2 * s);
                    Text(new Rect(0, cy + R + 8 * s, W0, 28), "再按 " + KeyBinds.Label("wave") + " 发射  " + left.ToString("0.0") + "秒" + (P.Lock != null && !P.Lock.Dead ? " · 追踪锁定" : ""), _title, new Color(.92f, .8f, 1f, .6f + .4f * pulse), TextAnchor.MiddleCenter);
                }
            }
            // —— 听雨诀: 准星下方的蓄势百分比 ——
            float tb = ty > 0 ? Sim.TingyuBonus(P) : 0;
            if (tb > 0 && P.YoumingSt == 0) Text(new Rect(0, H0 * .5f + 30 * s, W0, 20), "听雨 蓄势 +" + Mathf.RoundToInt(tb * 100) + "%", _small, new Color(.7f, .87f, 1f, .9f), TextAnchor.MiddleCenter);
            // —— 右下角面板 ——
            int rows = (L.Piaoyao ? 1 : 0) + (L.Youming ? 1 : 0) + (L.Yudeng ? 1 : 0) + (ty > 0 ? 1 : 0);
            float rh = 22 * s, w = 230 * s, x = W0 - w - 20 * s, y = H0 - 70 * s - rows * rh - 10 * s;
            var r = new Rect(x - 6, y - 6, w + 12, rows * rh + 12); Box(r, new Color(.04f, .03f, .07f, .72f)); Frame(r, new Color(.55f, .38f, .8f, .9f), 1.2f);
            if (L.Piaoyao)
            {
                string st = P.PiaoT > 0 ? "漂移中" : P.MoveLockT > 0 ? "身法被镇" : P.PiaoCd > 0 ? P.PiaoCd.ToString("0.0") + "秒" : "可用 · 法力 " + (int)Sim.PiaoCost;
                Row(x, ref y, w, rh, KeyBinds.Label("blink") + " 飘摇", st, P.PiaoCd / Sim.PiaoCooldown, P.PiaoT > 0 ? FyBlue : P.MoveLockT > 0 ? new Color(1f, .5f, .4f) : new Color(.85f, .8f, 1f));
            }
            if (L.Youming)
            {
                string st = P.YoumingSt == 1 ? "蓄力 " + Mathf.RoundToInt(Mathf.Clamp01(P.YoumingT / Sim.YoumingChargeT) * 100) + "%" : P.YoumingSt == 2 ? "悬浮待发 · 再按 " + KeyBinds.Label("wave") : P.YoumingCd > 0 ? "冷却 " + Mathf.CeilToInt(P.YoumingCd) + "秒" : "按住 " + KeyBinds.Label("wave") + " 蓄力 · 耗 " + Mathf.RoundToInt(Sim.YoumingCostK * 100) + "%";
                Row(x, ref y, w, rh, KeyBinds.Label("wave") + " 幽冥刺", st, P.YoumingCd / Sim.YoumingCooldown, P.YoumingSt > 0 ? FyViolet : new Color(.85f, .8f, 1f));
            }
            if (L.Yudeng)
            {
                int n = P.Phantoms.Count;
                string st = P.YudengOn ? "开 · 鸟妖 " + n + "/2 · -" + (P.MaxLing * Sim.YudengUpkeep * n).ToString("0.0") + " 法力/秒" : P.YudengCd > 0 ? "冷却 " + Mathf.CeilToInt(P.YudengCd) + "秒" : "关";
                Row(x, ref y, w, rh, KeyBinds.Label("yudeng") + " 羽灯", st, P.YudengOn ? 0 : P.YudengCd / Sim.YudengBreakCd, P.YudengOn ? FyBlue : new Color(.85f, .8f, 1f));
            }
            if (ty > 0)
            {
                string st = tb > 0 ? "蓄势 +" + Mathf.RoundToInt(tb * 100) + "%" : "蛰伏 " + Mathf.Min(P.FyStill, Sim.TingyuStill).ToString("0.0") + "/" + Sim.TingyuStill.ToString("0") + "秒";
                Row(x, ref y, w, rh, "听雨诀", st, 0, tb > 0 ? new Color(.7f, .87f, 1f) : new Color(.7f, .7f, .78f));
            }
        }

        void Row(float x, ref float y, float w, float h, string key, string state, float cdFrac, Color c)
        {
            Text(new Rect(x, y, 80, h), key, _small, new Color(.8f, .7f, 1f), TextAnchor.MiddleLeft);
            Text(new Rect(x + 72, y, w - 72, h), state, _small, c, TextAnchor.MiddleLeft);
            if (cdFrac > 0) { Box(new Rect(x, y + h - 3, w, 2), new Color(0, 0, 0, .5f)); Box(new Rect(x, y + h - 3, w * Mathf.Clamp01(cdFrac), 2), new Color(.6f, .4f, .9f, .9f)); }
            y += h;
        }

        /// <summary>IMGUI 画圆环: 用一圈小方块(frac = 填充比例, 从 12 点顺时针)。</summary>
        static void Ring(float cx, float cy, float R, float frac, Color c, float dot)
        {
            const int N = 48; int n = Mathf.RoundToInt(N * Mathf.Clamp01(frac));
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)N * Mathf.PI * 2f; float px = cx + Mathf.Sin(a) * R, py = cy - Mathf.Cos(a) * R;
                Box(new Rect(px - dot * .5f, py - dot * .5f, dot, dot), c);
            }
        }
    }
}
