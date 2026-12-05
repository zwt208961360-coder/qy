using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>心灯庙 HUD: 玩家的三神通(镇心印/狮子吼/金刚定)冷却栏、"身法被镇"倒计时图标、心灯熄灭提示。</summary>
    public partial class Hud
    {
        static readonly Color XdGold = new Color(1f, .82f, .35f);

        void DrawXindeng(Actor P, float W0, float H0, float s)
        {
            XindengFx.Get();      // 确保心灯庙特效层已建立
            var L = P.Loadout; var X = Sim.T.XINDENG;
            // —— 三神通栏(法宝栏上方居中) ——
            if (L.Seal || L.Roar || L.Vajra)
            {
                float sw = 70 * s, sh = 46 * s, gap = 6 * s, total = 3 * sw + 2 * gap, x = (W0 - total) * .5f, y = H0 - 90 * s - sh - 10 * s;
                XdSlot(new Rect(x, y, sw, sh), KeyBinds.Label("seal"), "镇心印", L.Seal, P.SealCastT > 0, P.SealCastT > 0 ? "结印" : "", P.SealCd, X.SEAL_CD, s); x += sw + gap;
                XdSlot(new Rect(x, y, sw, sh), KeyBinds.Label("roar"), "狮子吼", L.Roar, false, "", P.RoarCd, X.ROAR_CD, s); x += sw + gap;
                XdSlot(new Rect(x, y, sw, sh), KeyBinds.Label("vajra"), "金刚定", L.Vajra, P.VajraT > 0, P.VajraT > 0 ? P.VajraT.ToString("0.0") + "秒" : "", P.VajraCd, X.VAJRA_CD, s);
            }
            // —— 玩家自身: 身法被镇 / 心灯熄灭 ——
            float cy = 172 * s;
            if (P.RootT > 0) { Text(new Rect(20 * s, cy, 320 * s, 22), "定身  " + P.RootT.ToString("0.0") + " 秒", _lbl, new Color(1f, .65f, .3f)); cy += 22; }
            else if (P.MoveLockT > 0) { Text(new Rect(20 * s, cy, 320 * s, 22), "卍 身法被镇  " + P.MoveLockT.ToString("0.0") + " 秒（不能遁）", _lbl, new Color(1f, .75f, .35f)); cy += 22; }
            if (P.LampBroken && Sim.GongfaLv(P, "xindeng") > 0) Text(new Rect(20 * s, cy, 320 * s, 22), "心灯已熄：心灯录加成尽失", _small, new Color(.8f, .6f, .5f));
            // —— 其他人头顶: 身法被镇倒计时 / 结印 / 金身 ——
            if (Cam == null) return;
            for (int i = 0; i < Sim.Actors.Count; i++)
            {
                var B = Sim.Actors[i]; if (B == P || B.Dead || B.Gone || (B.Hid && !Sim.SenseSees(P, B))) continue;
                if (B.MoveLockT <= 0 && B.SealCastT <= 0 && B.VajraT <= 0) continue;
                bool f; var sp = ToScreen(B.Chest + new Vec3(0, 1.9f, 0), out f); if (!f) continue;
                float dist = B.Chest.DistanceTo(P.Chest); if (dist > 90) continue;
                float bx = sp.x - 46 * s, by = sp.y - 62 * s;
                if (B.MoveLockT > 0)
                {
                    var r = new Rect(bx, by, 26 * s, 26 * s); Box(r, new Color(.25f, .16f, .02f, .9f)); Frame(r, XdGold, 1.5f);
                    Text(r, "卍", _lbl, XdGold, TextAnchor.MiddleCenter);
                    Text(new Rect(r.xMax + 3, r.y, 70 * s, r.height), (B.RootT > 0 ? "定 " + B.RootT.ToString("0.0") : "镇 " + B.MoveLockT.ToString("0.0")), _small, XdGold, TextAnchor.MiddleLeft);
                    var bar = new Rect(bx, r.yMax + 2, 64 * s, 3 * s); Box(bar, new Color(0, 0, 0, .6f)); Box(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(B.MoveLockT / X.SEAL_LOCK), bar.height), XdGold);
                    by -= 30 * s;
                }
                if (B.SealCastT > 0) { Text(new Rect(bx, by, 120 * s, 20), "结印… " + B.SealCastT.ToString("0.0"), _small, new Color(1f, .9f, .5f)); by -= 18 * s; }
                if (B.VajraT > 0) Text(new Rect(bx, by, 120 * s, 20), "金刚定 " + B.VajraT.ToString("0.0"), _small, new Color(1f, .8f, .3f));
            }
        }

        void XdSlot(Rect r, string key, string name, bool has, bool active, string sub, float cd, float cdMax, float s)
        {
            Box(r, has ? new Color(.12f, .08f, .02f, .82f) : new Color(.05f, .05f, .05f, .4f));
            Frame(r, active ? new Color(1f, .95f, .5f) : has ? XdGold : new Color(.4f, .4f, .4f), active ? 3 : 1.2f);
            Text(new Rect(r.x + 3, r.y + 1, r.width, 14), key, _small, new Color(.7f, .85f, 1f));
            Text(new Rect(r.x, r.y + 12 * s, r.width, 20), name, _small, has ? new Color(1f, .93f, .7f) : new Color(.5f, .5f, .5f), TextAnchor.MiddleCenter);
            string t = sub.Length > 0 ? sub : has && cd > 0 ? Mathf.CeilToInt(cd) + "秒" : "";
            if (t.Length > 0) Text(new Rect(r.x, r.y + 28 * s, r.width, 16), t, _small, new Color(.9f, .85f, .7f), TextAnchor.MiddleCenter);
            if (has && cd > 0 && cdMax > 0) { float k = Mathf.Clamp01(cd / cdMax); Box(new Rect(r.x, r.y + r.height * (1 - k), r.width, r.height * k), new Color(0, 0, 0, .55f)); }
        }
    }
}
