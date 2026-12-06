using System;

namespace Qingyun.Core
{
    // 法宝多样化(策划 2026-12-06: 「各个关卡修士的法宝都得有多样性一些。现在身后都飘着控水珠像复制人」):
    // 各关生成非具名修士时按门派模板(Sects.Templates)轮流取一套; 座次在开战时清零(StartFight / 皇城 / 驰援), 同一种子同一出场顺序 → 同样的分配。
    // 具名角色 / Boss 保持原配置。不改人数、境界、站位, 也不改任何数值。

    public partial class Sim
    {
        /// <summary>门派第 n 套模板(n = 本门派在这一关的出场座次); ban: 本关原本就不带的件(例如不带羽灯)取模板后再关掉。</summary>
        public Loadout KitFor(string sect, Action<Loadout> ban = null)
        {
            var L = Sects.Template(sect, NextKit(sect)); ban?.Invoke(L); return L;
        }

        /// <summary>把模板配置套到刚生成的修士身上(重建法宝池)。</summary>
        public void ApplyKit(Actor a, string sect, Action<Loadout> ban = null)
        {
            if (a == null || string.IsNullOrEmpty(sect)) return;
            a.Loadout = KitFor(sect, ban); EnsurePools(a);
        }

        /// <summary>座次清零(开战时)。</summary>
        public void ResetKits() => _kitSeq.Clear();
    }
}
