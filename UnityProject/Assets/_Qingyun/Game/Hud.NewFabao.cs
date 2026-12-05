using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>新法宝 HUD: 技能栏六格(血蝠 ×N / 判书 / 梯云纵 / 护体剑罡 承受量 / 蝉蜕衣 / 匿众纱)与「被判书指向」的屏幕边缘箭头。</summary>
    public partial class Hud
    {
        void AddNewFabaoSlots(Actor P, Loadout L, Tuning T)
        {
            var slots = _slots;
            if (L.Xuefu)
            {
                var F = T.FABAO["xuefu"];
                slots.Add(new Slot { Key = KeyBinds.Label("xuefu"), Name = "血蝠契 ×" + P.XuefuN, Has = true, Cd = P.XuefuCd, CdMax = F.Cd, Dur = 1, Sub = P.XuefuNoHealT > 0 ? "回血减半" + Mathf.CeilToInt(P.XuefuNoHealT) : "滚轮调数" });
            }
            if (L.Panshu) slots.Add(new Slot { Key = KeyBinds.Label("panshu"), Name = "判书", Has = true, Active = P.PanshuT > 0, Cd = P.PanshuT > 0 ? 0 : P.PanshuCd, CdMax = T.FABAO["panshu"].Cd, Dur = P.PanshuT > 0 ? P.PanshuT / T.FABAO["panshu"].Dur : 1, Sub = P.PanshuT > 0 ? Mathf.CeilToInt(P.PanshuT) + "秒" : "" });
            if (L.Tiyun) slots.Add(new Slot { Key = KeyBinds.Label("tiyun"), Name = "梯云纵", Has = true, Active = P.TiyunT > 0, Cd = P.TiyunCd, CdMax = T.FABAO["tiyun"].Cd, Dur = 1, Sub = "按" + KeyBinds.Label("down") + "向下" });
            if (L.Jiangang)
            {
                var F = T.FABAO["jiangang"]; float cap = P.JgCap < 0 ? F.Cap : P.JgCap;
                string sub = P.JgBrokenT > 0 ? "修" + Mathf.CeilToInt(P.JgBrokenT) + "秒" : Mathf.CeilToInt(cap) + "/" + (int)F.Cap;
                slots.Add(new Slot { Key = KeyBinds.Label("jiangang"), Name = P.JgOn ? "剑罡·开" : "剑罡", Has = true, Active = P.JgOn, Cd = P.JgBrokenT > 0 ? P.JgBrokenT : P.JgCd, CdMax = P.JgBrokenT > 0 ? F.Dur : F.Cd, Dur = P.JgBrokenT > 0 ? 0 : Mathf.Clamp01(cap / F.Cap), Sub = sub });
            }
            if (L.Chantui)
            {
                var F = T.FABAO["chantui"]; bool broken = P.ChantuiT > 0;
                slots.Add(new Slot { Key = "被动", Name = "蝉蜕衣", Has = true, Cd = broken ? P.ChantuiT : 0, CdMax = F.Dur, Dur = broken ? 0 : 1, Sub = broken ? "修" + Mathf.CeilToInt(P.ChantuiT) + "秒" : "完好" });
            }
            if (L.Nizhong) slots.Add(new Slot { Key = KeyBinds.Label("nizhong"), Name = "匿众纱", Has = true, Active = P.NizhongT > 0, Cd = P.NizhongT > 0 ? 0 : P.NizhongCd, CdMax = T.FABAO["nizhong"].Cd, Dur = P.NizhongT > 0 ? P.NizhongT / T.FABAO["nizhong"].Dur : 1, Sub = P.NizhongT > 0 ? Mathf.CeilToInt(P.NizhongT) + "秒" : "" });
        }

        /// <summary>被判书标记时: 屏幕边缘一个箭头指向下判书的人(在雾里也指), 顶部一行提示。</summary>
        void DrawNewFabao(Actor P, float W0, float H0, float s)
        {
            NewFabaoFx.Ensure();
            if (Cam == null || P.Dead) return;
            for (int i = 0; i < Sim.Actors.Count; i++)
            {
                var E = Sim.Actors[i]; if (E.PanshuTgt != P || E.PanshuT <= 0 || E.Dead || E.Gone || E.Team == P.Team) continue;
                Text(new Rect(0, 78 * s, W0, 24), "被「" + E.Name + "」下了判书 · " + Mathf.CeilToInt(E.PanshuT) + " 秒 · 幽冥刺追着你", _title, new Color(1f, .35f, .35f, .9f), TextAnchor.MiddleCenter);
                bool front; var sp = ToScreen(E.Chest, out front); var c = new Vector2(W0 * .5f, H0 * .5f);
                var d = sp - c; if (!front) d = -d; if (d.sqrMagnitude < 1) d = Vector2.up;
                float mx = W0 * .5f - 60 * s, my = H0 * .5f - 60 * s, k = Mathf.Min(mx / Mathf.Max(.01f, Mathf.Abs(d.x)), my / Mathf.Max(.01f, Mathf.Abs(d.y)));
                bool inside = front && Mathf.Abs(d.x) < mx && Mathf.Abs(d.y) < my;
                var p = inside ? sp : c + d * Mathf.Min(1f, k);
                float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, pulse = .7f + .3f * Mathf.Sin(Time.time * 8f);
                var old = GUI.matrix; GUIUtility.RotateAroundPivot(ang, p);
                Text(new Rect(p.x - 20 * s, p.y - 16 * s, 40 * s, 32 * s), "▶", _big, new Color(1f, .2f, .22f, pulse), TextAnchor.MiddleCenter);
                GUI.matrix = old;
                Text(new Rect(p.x - 40 * s, p.y + 16 * s, 80 * s, 18), "判 " + Mathf.RoundToInt(E.Chest.DistanceTo(P.Chest)) + "m", _small, new Color(1f, .5f, .5f, pulse), TextAnchor.MiddleCenter);
                break;
            }
        }
    }
}
