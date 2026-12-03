using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 血池大阵 HUD: 顶部居中"血池大阵"耐久条(破后灰色"已破")+ 其下"邪道元婴将至 mm:ss"倒计时(&lt;120 秒转橙, &lt;30 秒红色闪烁),
    /// 元婴到达后"邪道元婴已至！"; 以及元婴降临时的血色大横幅。面板放在 TopText / 提示行之下, 不与其相叠。
    /// </summary>
    public partial class Hud
    {
        static readonly Color FmRed = new Color(.85f, .12f, .14f), FmFrame = new Color(.7f, .16f, .16f, .95f);
        int _fmSec = int.MinValue, _btSec = int.MinValue; string _fmEta = "", _btEta = ""; int _fmHp = -1, _fmMax = -1; string _fmHpTxt = "";
        string _yyBanner = "", _yySub = ""; float _yyUntil = -1;

        /// <summary>元婴降临横幅(血色大字, 约 3.5 秒)。</summary>
        public void ShowYuanyingBanner(string name)
        {
            _yyBanner = (string.IsNullOrEmpty(name) ? "邪道元婴" : name) + " 降临"; _yySub = "元婴老怪亲至 · 速破大阵或避其锋芒";
            _yyUntil = Time.unscaledTime + 3.5f;
        }

        void DrawFormation(bool fighting, float W0, float H0, float s)
        {
            if (Sim == null) return;
            var F = Sim.Formation;
            if (F != null) FormationFx.Get();      // 确保大阵特效层已建立
            if (!Visible) return;
            DrawYuanyingBanner(W0, H0);
            if (F == null || !fighting) return;

            // 位置: TopText(y≈10..40) 与提示行(70*s, 高 30) 之下
            float pw = 380 * s, x = (W0 - pw) * .5f, y = Mathf.Max(104 * s, 70 * s + 34);
            bool eta = Sim.YuanyingETA > 0 && !Sim.YuanyingCome, come = Sim.YuanyingCome, bt = F.On && Sim.BreakthroughETA > 0 && !Sim.BrokeThrough;
            float lh = 22 * s, bh = 18 * s, ph = 8 * s + lh + bh + 6 * s + (bt ? lh + 2 * s : 0) + (eta || come ? lh + 2 * s : 0) + 4 * s;
            var r = new Rect(x, y, pw, ph);
            Box(r, new Color(.06f, .02f, .03f, .66f)); Frame(r, FmFrame, 1.2f);
            float cy = y + 4 * s;
            Text(new Rect(x, cy, pw, lh), "血池大阵", Sized(_lbl, Mathf.RoundToInt(17 * s), false), F.On ? new Color(1f, .6f, .55f) : new Color(.65f, .62f, .62f), TextAnchor.MiddleCenter); cy += lh + 2 * s;

            // 耐久条
            var br = new Rect(x + 14 * s, cy, pw - 28 * s, bh);
            Box(br, new Color(0, 0, 0, .6f));
            if (F.On)
            {
                float k = F.MaxHp > 0 ? Mathf.Clamp01(F.Hp / F.MaxHp) : 0;
                var fill = Color.Lerp(FmRed, new Color(1f, .45f, .4f), Mathf.Clamp01(F.HitFlash));
                Box(new Rect(br.x + 2, br.y + 2, (br.width - 4) * k, br.height - 4), fill);
                int hp = Mathf.CeilToInt(F.Hp), mx = Mathf.CeilToInt(F.MaxHp);
                if (hp != _fmHp || mx != _fmMax) { _fmHp = hp; _fmMax = mx; _fmHpTxt = "阵力 " + hp + " / " + mx + "  (" + Mathf.RoundToInt(k * 100) + "%)"; }
                Frame(br, FmFrame, 1);
                Text(br, _fmHpTxt, _small, Color.white, TextAnchor.MiddleCenter);
            }
            else
            {
                Box(new Rect(br.x + 2, br.y + 2, br.width - 4, br.height - 4), new Color(.32f, .32f, .32f, .8f)); Frame(br, new Color(.5f, .5f, .5f), 1);
                Text(br, "已破", _small, new Color(.85f, .85f, .85f), TextAnchor.MiddleCenter);
            }
            cy += bh + 6 * s;

            // 邪修突破结丹倒计时(阵破或已突破后隐藏; <30 秒转橙)
            if (bt)
            {
                int bs = Mathf.CeilToInt(Sim.BreakthroughETA);
                if (bs != _btSec) { _btSec = bs; _btEta = "邪修突破  " + (bs / 60).ToString("00") + ":" + (bs % 60).ToString("00"); }
                Text(new Rect(x, cy, pw, lh), _btEta, Sized(_lbl, Mathf.RoundToInt(17 * s), false), bs < 30 ? new Color(1f, .62f, .2f) : new Color(.95f, .78f, .78f), TextAnchor.MiddleCenter);
                cy += lh + 2 * s;
            }

            // 元婴倒计时 / 已至
            if (come)
            {
                float a = .65f + .35f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f));
                Text(new Rect(x, cy, pw, lh), "邪道元婴已至！", Sized(_lbl, Mathf.RoundToInt(18 * s), false), new Color(1f, .22f, .18f, a), TextAnchor.MiddleCenter);
            }
            else if (eta)
            {
                int sec = Mathf.CeilToInt(Sim.YuanyingETA);
                if (sec != _fmSec) { _fmSec = sec; _fmEta = "邪道元婴将至  " + (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00"); }
                Color c;
                if (sec < 30) c = new Color(1f, .2f, .16f, Mathf.Repeat(Time.unscaledTime * 2f, 1f) < .5f ? 1f : .35f);
                else if (sec < 120) c = new Color(1f, .62f, .2f);
                else c = new Color(.95f, .86f, .75f);
                Text(new Rect(x, cy, pw, lh), _fmEta, Sized(_lbl, Mathf.RoundToInt(17 * s), false), c, TextAnchor.MiddleCenter);
            }
        }

        void DrawYuanyingBanner(float W0, float H0)
        {
            float left = _yyUntil - Time.unscaledTime; if (left <= 0 || _yyBanner.Length == 0) return;
            float a = Mathf.Clamp01(left / .6f) * Mathf.Clamp01((3.5f - left) / .2f);
            Box(new Rect(0, H0 * .22f - 10, W0, 130), new Color(.25f, 0, .02f, .35f * a));
            Text(new Rect(0, H0 * .22f, W0, 90), _yyBanner, _big, new Color(1f, .18f, .15f, a), TextAnchor.MiddleCenter);
            Text(new Rect(0, H0 * .22f + 84, W0, 30), _yySub, _title, new Color(1f, .8f, .7f, a), TextAnchor.MiddleCenter);
        }
    }
}
