using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>符箓两派 HUD 技能栏: 召将(坛剩余秒数 / 兵马数) 或 立契(契期 / 欠债), 五雷符 或 勾魂符。</summary>
    public partial class Hud
    {
        void AddFuluSlots(Actor P, Loadout L)
        {
            var slots = _slots;
            if (L.Zhaojiang)
            {
                var site = Sim != null && !P.FlAltarOn && P.FlCastT <= 0 ? Sim.FuluSiteFor(P, FuluTune.AltarNear) : null;      // 站在法坛前: 按键 = 都功印开坛(Sim.Fulu.Site.cs)
                string sub = P.FlCastT > 0 ? (P.FlCastSite != null ? "开坛中" : "立坛中") : P.FlAltarOn ? "兵马 " + P.FlTroops.Count + " · " + Mathf.CeilToInt(P.FlAltarT) + "秒" + (P.FlLeaveT > 0 ? " 离坛!" : "") : site != null ? "开坛·" + site.Tier.Name + (Sim.ShangtanReady(site) ? "·可请天将" : "") : "法扇立坛";      // 能请上坛的坛(FlSite.Shangtan)冷却好了才显示
                slots.Add(new Slot { Key = KeyBinds.Label("fulu_summon"), Name = Sim.FixedSiteOf(P) != null || site != null ? "开坛" : "召将", Has = true, Active = P.FlAltarOn, Cd = P.FlAltarOn ? 0 : P.FlSummonCd, CdMax = Mathf.Max(1, P.FlCdMax), Dur = P.FlAltarOn ? P.FlAltarT / Mathf.Max(1, P.FlDurMax) : 1, Sub = sub });
            }
            else if (L.Liqi)
            {
                var site = Sim != null && P.FlPactT <= 0 && P.FlCastT <= 0 ? Sim.FuluSiteFor(P, FuluTune.AltarNear) : null;      // 站在契坛前: 按键 = 签契
                string sub = P.FlPactT > 0 ? "欠 " + Mathf.CeilToInt(P.FlDebt) + " · " + Mathf.CeilToInt(P.FlPactT) + "秒 · 再按收兵" : (site != null ? site.Tier.Name + " · " : "") + "欠 " + Mathf.RoundToInt(P.MaxLing * FuluTune.PactDebtK);
                slots.Add(new Slot { Key = KeyBinds.Label("fulu_summon"), Name = Sim.FixedSiteOf(P) != null || site != null ? "签契" : "立契", Has = true, Active = P.FlPactT > 0, Cd = P.FlPactT > 0 ? 0 : P.FlSummonCd, CdMax = Mathf.Max(1, P.FlCdMax), Dur = P.FlPactT > 0 ? P.FlPactT / Mathf.Max(1, P.FlDurMax) : 1, Sub = sub });
            }
            if (L.Wulei) slots.Add(new Slot { Key = KeyBinds.Label("fulu_tal"), Name = "五雷符", Has = true, Cd = P.FlTalCd, CdMax = FuluTune.WuleiCd, Dur = 1, Sub = P.FlOrderT > 0 ? "令" : "" });
            else if (L.Gouhun) slots.Add(new Slot { Key = KeyBinds.Label("fulu_tal"), Name = "勾魂符", Has = true, Cd = P.FlTalCd, CdMax = FuluTune.GouhunCd, Dur = 1, Sub = P.FlMark != null ? "勾魂 " + Mathf.CeilToInt(P.FlMarkT) + "秒" : "" });
        }
    }
}
