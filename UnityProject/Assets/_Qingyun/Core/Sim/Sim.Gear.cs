using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>背包换装: 把一套(已过 Gear 校验的)配置套到角色身上, 并让法宝池与配置一致。只改带了什么, 数值仍走 CalcStats/FABAO。</summary>
    public partial class Sim
    {
        /// <summary>换装(非战斗或备战时调用)。gongfa 为 null 则不动心法。</summary>
        public void ApplyGear(Actor A, Loadout L, List<GongfaLv> gongfa)
        {
            A.Loadout = L.Clone();
            if (gongfa != null) A.Gongfa = new List<GongfaLv>(gongfa);
            var l = A.Loadout;
            Resize(A, A.Swords, l.Swords, WeaponKind.Sword, WStyle.None);
            Resize(A, A.Orbs, l.Orb, WeaponKind.Sword, WStyle.Orb);
            Resize(A, A.Beams, l.Pofog > 0 || l.Nianhua ? 2 : 0, WeaponKind.Sword, WStyle.Beam);
            Resize(A, A.Palms, l.Palm ? 1 : 0, WeaponKind.Wave, WStyle.Palm);
            Resize(A, A.Waves, l.Wave ? 2 : 0, WeaponKind.Wave, WStyle.None);
            EnsurePools(A);      // 金刚杵/拈花指的样式转换
            bool mist = l.Mist; ApplyRealm(A); if (!mist) A.Loadout.Mist = false;      // ApplyRealm 会按功法开 X 位, 玩家卸下了就保持卸下
        }

        void Resize(Actor A, List<Weapon> pool, int n, WeaponKind kind, WStyle style)
        {
            for (int i = pool.Count - 1; i >= n; i--) { Weapons.Remove(pool[i]); pool.RemoveAt(i); }
            for (int i = pool.Count; i < n; i++) pool.Add(NewWeapon(A, kind, i, style));
        }
    }
}
