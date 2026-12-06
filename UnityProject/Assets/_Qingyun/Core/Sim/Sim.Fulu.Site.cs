using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 固定坛(龙虎坛的法坛 / 冥约会的契坛): 关卡里摆好的建筑(Structure, 进 Env.Structures, 挡人挡剑, 敌方打得坏)。
    /// 香火(冥约会叫祭品) = Xiang, 1~3, 由地方决定, 摆坛时填; 一场仗里不增不减(理由见 Docs/SETTINGS_符箓门派.md)。
    /// 一座坛同一时间只给一个人用(读条起就占住); 坛被打坏 = 坛上的兵马当场散去(冥约会照常结账)。
    /// 随身临时坛(Temp): 法扇召将时插在身后的一面令旗 / 黄铜瓶立契时落在身后的瓶子, 也是 Structure(挡人挡剑、敌方打得坏), 只给立它的人用, 坛期 / 契期一完就收走。
    /// </summary>
    public class FlSite
    {
        public Structure S; public Team Team; public bool Yin; public int Xiang; public WorldEnv Env;
        /// <summary>随身临时坛(法扇的令旗 / 黄铜瓶); false = 关卡里摆的固定坛。</summary>
        public bool Temp;
        /// <summary>坛前站位点(地面): 站在这里 FuluTune.AltarNear 米内按召兵键 = 开坛 / 签契。</summary>
        public Vec3 Pos;
        /// <summary>坛身中心(打坛的瞄准点)。</summary>
        public Vec3 Center;
        /// <summary>正在用这座坛的人(读条中 / 坛期内 / 契期内); null = 空着。</summary>
        public Actor User;
        /// <summary>
        /// 能请上坛(只对龙虎坛的固定法坛有效): 开坛时除了按香火出的中坛兵马, 还请下 FuluTune.HeavenN 位天将(与修士无差别)。
        /// 和香火几档无关, 只有关卡明确设了的坛才有(皇朝的承天殿这类); 摆坛时传 PlaceFuluAltar(..., shangtan: true), 或摆完直接设这个字段。
        /// </summary>
        public bool Shangtan;
        /// <summary>这座坛下一次能请上坛的时刻(Sim.Time; 请下一次后 + FuluTune.HeavenCd)。</summary>
        public float ShangReadyT;
        public bool Down => S == null || S.State == StructState.Destroyed;
        public FuluTune.SiteTier Tier => FuluTune.Tier(Yin, Xiang);
    }

    public partial class Sim
    {
        /// <summary>固定坛的结构 Id 从这里起(避开各关手填的 Id 与五行诀土墙 900000+)。</summary>
        public const int FlSiteIdBase = 910000;
        /// <summary>坛身: 宽 / 深 / 高(一张神案大小)。</summary>
        public const float FlSiteW = 2f, FlSiteD = 1f, FlSiteH = 1.1f;
        readonly List<FlSite> _flSites = new List<FlSite>(); int _flSiteN;
        /// <summary>当前场景里的固定坛(含已毁的; 测试 / HUD / 画面用)。</summary>
        public IReadOnlyList<FlSite> FuluSites => _flSites;

        /// <summary>
        /// 关卡摆坛: at = 坛身中心(地面高度取 at.Y 附近的地面), yaw = 坛朝向(站坛的人站在坛的这一面), team = 哪一方的坛,
        /// yin = false 龙虎坛法坛 / true 冥约会契坛, xiang = 香火 / 祭品(1 临时坛·野契坛, 2 宫观坛·会馆契坛, 3 城隍庙·骨堂), name = 显示名(缺省按档次取; 自动加「法坛·」/「契坛·」前缀)。
        /// 同一场景同一位置(1 米内)再摆一次 = 先拆掉旧的再摆(关卡重开时可以直接重摆)。
        /// shangtan = 能请上坛(开坛时另请天将, 见 FlSite.Shangtan; 只对法坛有效, 契坛忽略), 缺省 false: 现有的调用不用改。
        /// </summary>
        public FlSite PlaceFuluAltar(Vec3 at, float yaw, Team team, bool yin, int xiang, string name = null, bool shangtan = false)
        {
            xiang = Math.Max(FuluTune.XiangMin, Math.Min(FuluTune.XiangMax, xiang));
            for (int i = _flSites.Count - 1; i >= 0; i--)
            {
                var o = _flSites[i]; float dx = o.S.X - at.X, dz = o.S.Z - at.Z;
                if (o.Env == Env && dx * dx + dz * dz < 1) RemoveSite(i);
            }
            var tr = FuluTune.Tier(yin, xiang); string pre = yin ? "契坛·" : "法坛·";
            name = string.IsNullOrEmpty(name) ? pre + tr.Name : name.StartsWith(pre) ? name : pre + name;
            float y0 = GroundAt(at.X, at.Y + .5f, at.Z);
            var s = new Structure { Id = FlSiteIdBase + _flSiteN++, Kind = StructureKind.Shrine, Name = name, X = at.X, Z = at.Z, Yaw = yaw, W = FlSiteW, D = FlSiteD, H = FlSiteH, Hp = tr.Hp, MaxHp = tr.Hp, State = StructState.Intact, RoofH = 0, RubbleY = y0, RubbleH = .35f };
            s.Boxes.Add(new BoxCol(at.X, at.Z, FlSiteW * .5f, FlSiteD * .5f, yaw, y0, y0 + FlSiteH));
            Env.Structures.Add(s); GridUpdate(s);
            Vec3 fwd = new Vec3(MathF.Sin(yaw), 0, MathF.Cos(yaw));
            var site = new FlSite { S = s, Team = team, Yin = yin, Xiang = xiang, Shangtan = shangtan && !yin, Env = Env, Pos =new Vec3(at.X, y0, at.Z) + fwd * (FlSiteD * .5f + 1.2f), Center = new Vec3(at.X, y0 + FlSiteH * .5f, at.Z) };
            _flSites.Add(site); Events.FuluSite(site, true);
            return site;
        }

        /// <summary>
        /// 随身临时坛落地(法扇插令旗 / 黄铜瓶立在地上): 施法者身后 FuluTune.TempBack 米, 地面上; 立它的人当场占着。
        /// 摆法照固定坛: 坛在身后, 人站坛前; 坛前站位点(Pos)就是立坛时人站的地方, 兵马阵形 / 守坛之戒都以它为中心(固定坛也是坛前站位点)。
        /// 实体尺寸 / 耐久见 FuluTune.Flag* / Bottle*(各处一样, 不随境界变)。
        /// </summary>
        FlSite PlaceTempAltar(Actor A)
        {
            bool yin = A.Loadout.Liqi; Vec3 fwd = FacingOf(A); fwd.Y = 0; if (fwd.LengthSq < 1e-4f) fwd = new Vec3(0, 0, 1); fwd = fwd.Normalized();
            Vec3 at = A.Pos - fwd * FuluTune.TempBack; float yaw = MathF.Atan2(fwd.X, fwd.Z);
            float w = yin ? FuluTune.BottleW : FuluTune.FlagW, h = yin ? FuluTune.BottleH : FuluTune.FlagH, hp = yin ? FuluTune.BottleHp : FuluTune.FlagHp;
            float y0 = GroundAt(at.X, A.Pos.Y + .5f, at.Z);
            var s = new Structure { Id = FlSiteIdBase + _flSiteN++, Kind = StructureKind.Shrine, Name = yin ? "契坛·黄铜瓶" : "法坛·令旗", X = at.X, Z = at.Z, Yaw = yaw, W = w, D = w, H = h, Hp = hp, MaxHp = hp, State = StructState.Intact, RoofH = 0, RubbleY = y0, RubbleH = .1f };
            s.Boxes.Add(new BoxCol(at.X, at.Z, w * .5f, w * .5f, yaw, y0, y0 + h));
            Env.Structures.Add(s); GridUpdate(s);
            var site = new FlSite { S = s, Team = A.Team, Yin = yin, Xiang = 0, Temp = true, Env = Env, User = A, Pos = new Vec3(A.Pos.X, y0, A.Pos.Z), Center = new Vec3(at.X, y0 + h * .5f, at.Z) };      // 站位点 = 立旗 / 立瓶时人站的地方(同固定坛: 坛在身后, 人在坛前)
            _flSites.Add(site); Events.FuluSite(site, true);
            return site;
        }

        /// <summary>A 正在用的固定坛(随身临时坛不算): 兵马的接敌范围 / 契坛的阴兵守坛 / HUD 看这个。</summary>
        public static FlSite FixedSiteOf(Actor A) => A.FlSite != null && !A.FlSite.Temp ? A.FlSite : null;

        /// <summary>拆掉当前场景所有固定坛(关卡开局摆坛前可先调; 坛上的兵马随之散去)。</summary>
        public void ClearFuluAltars() { for (int i = _flSites.Count - 1; i >= 0; i--) RemoveSite(i); }

        void RemoveSite(FlSite s) { int i = _flSites.IndexOf(s); if (i >= 0) RemoveSite(i); else if (s.Env == Env && Env.Structures.Remove(s.S)) { GridUpdate(s.S); Events.FuluSite(s, false); } }

        void RemoveSite(int i)
        {
            var o = _flSites[i]; _flSites.RemoveAt(i);
            if (o.User != null) FlSiteLost(o, null);
            if (o.Env == Env && Env.Structures.Remove(o.S)) GridUpdate(o.S);
            Events.FuluSite(o, false);
        }

        /// <summary>A 能用的固定坛: 己方、对门派(龙虎坛用法坛, 冥约会用契坛)、没毁、空着(或就是自己占着), 坛前站位点水平 r 米内、高差 3.5 米内; 取最近的。</summary>
        public FlSite FuluSiteFor(Actor A, float r)
        {
            if (_flSites.Count == 0 || A == null) return null;
            var L = A.Loadout; if (L == null || !(L.Zhaojiang || L.Liqi)) return null;
            FlSite best = null; float bd = r * r;
            for (int i = 0; i < _flSites.Count; i++)
            {
                var s = _flSites[i];
                if (s.Temp || s.Env != Env || s.Down || s.Team != A.Team || s.Yin != L.Liqi || (s.User != null && s.User != A)) continue;
                float dx = s.Pos.X - A.Pos.X, dz = s.Pos.Z - A.Pos.Z, d2 = dx * dx + dz * dz;
                if (d2 > bd || MathF.Abs(A.Pos.Y - s.Pos.Y) > 3.5f) continue;
                bd = d2; best = s;
            }
            return best;
        }
        FlSite FuluSiteAt(Actor A, float r) => FuluSiteFor(A, r);

        /// <summary>A 的敌方、正在用着(有人开坛 / 签契)的固定坛, 坛身 r 米内最近的一座(AI 顺手拆坛用)。</summary>
        public FlSite EnemySiteInUse(Actor A, float r)
        {
            FlSite best = null; float bd = r * r;
            for (int i = 0; i < _flSites.Count; i++)
            {
                var s = _flSites[i]; if (s.Env != Env || s.Down || s.Team == A.Team || s.User == null) continue;
                float d2 = s.Center.DistanceSq(A.Chest); if (d2 < bd) { bd = d2; best = s; }
            }
            return best;
        }

        /// <summary>施法者收坛 / 结账 / 倒下: 让出坛; 随身临时坛(令旗 / 铜瓶)直接收走。</summary>
        void FlReleaseSite(Actor A)
        {
            var s = A.FlSite; A.FlSite = null;
            if (s != null && s.User == A) s.User = null;
            if (s != null && s.Temp) RemoveSite(s);
        }

        /// <summary>坛没了(被打坏 / 被拆): 坛上的兵马当场散去。龙虎坛收坛(不算犯戒); 冥约会照常结账(契坛毁了契也就断了, 剩下的债照还)。读条中的打断。</summary>
        void FlSiteLost(FlSite s, string why)
        {
            var A = s.User; s.User = null; if (A == null) return;
            if (A.FlCastSite == s) { A.FlCastSite = null; if (A.FlCastT > 0) { A.FlCastT = 0; A.FlSummonCd = MathF.Max(A.FlSummonCd, 3f); } }
            if (A.FlSite != s) return;
            if (s.Yin) FuluSettle(A, why ?? (s.Temp ? "铜瓶碎" : "契坛毁"));
            else EndAltar(A, false);
            if (why != null && !A.Dead) { Text(A.Chest, why, "hurt"); if (A.IsPlayer) Events.Hint(s.Temp ? (s.Yin ? "铜瓶被砸, 契断了, 照样结账" : "令旗被打折, 兵马散了") : s.Yin ? "契坛被毁, 骨军散了, 契照样结账" : "法坛被毁, 兵马散了", 2f); }
        }

        /// <summary>挂在 DamageStructure 开头: 固定坛自己结算耐久(场景不可破坏时也打得坏; 自己一方打不坏自己的坛)。返回 true = 是坛, 已处理。</summary>
        bool FlSiteDamage(Structure st, float dmg, Actor by)
        {
            if (_flSites.Count == 0 || st == null || st.Id < FlSiteIdBase || st.Id >= FlSiteIdBase + 100000) return false;
            FlSite s = null; foreach (var x in _flSites) if (x.S == st) { s = x; break; }
            if (s == null) return false;
            if (s.Down || dmg <= 0 || (by != null && by.Team == s.Team)) return true;
            st.Hp -= dmg;
            if (st.Hp <= 0)
            {
                st.Hp = 0; st.State = StructState.Destroyed;
                if (s.Env == Env && Env.Structures.Remove(st)) GridUpdate(st);
                Burst(s.Center, s.Yin ? 0xb8c8a0 : 0xffd860, 30, 7, .7f, 1f); Sfx("shatter");
                FlSiteLost(s, s.Temp ? (s.Yin ? "铜瓶碎·契断" : "令旗折·兵马散") : s.Yin ? "契坛毁·骨军散" : "法坛毁·兵马散");
                Events.StructureChanged(st); Events.FuluSite(s, false);
                if (s.Temp) { int i = _flSites.IndexOf(s); if (i >= 0) _flSites.RemoveAt(i); }      // 碎了的令旗 / 铜瓶不留
            }
            else if (st.State == StructState.Intact && st.Hp < st.MaxHp * .6f) { st.State = StructState.Damaged; Events.StructureChanged(st); }
            return true;
        }

        /// <summary>HitsCollider: 己方的飞行法宝穿过自己的坛(不挡自己人的剑)。</summary>
        bool FlSiteFriendly(Structure st, Weapon w)
        {
            if (_flSites.Count == 0 || st == null || st.Id < FlSiteIdBase || st.Id >= FlSiteIdBase + 100000) return false;
            foreach (var x in _flSites) if (x.S == st) return x.Team == w.Team;
            return false;
        }

        /// <summary>每帧: 换了场景的坛丢掉; 坛上的人倒了 / 已不在用就让出来。</summary>
        void FlSitesTick()
        {
            for (int i = _flSites.Count - 1; i >= 0; i--)
            {
                var s = _flSites[i];
                if (s.Env != Env) { _flSites.RemoveAt(i); Events.FuluSite(s, false); continue; }
                var U = s.User;
                if (U != null && (U.Gone || !Actors.Contains(U) || (U.FlSite != s && U.FlCastSite != s))) s.User = null;
                if (s.Temp && s.User == null) RemoveSite(i);      // 随身临时坛没人用了就收走
            }
        }

        /// <summary>AI 走去坛前(AiBrain.Fulu 定了 FlGoSite): 直奔坛前站位点, 到了就站住(由 AI 按召兵键)。返回 true = 本帧移动已由这里接管。</summary>
        bool FlSiteSteer(Actor A)
        {
            var s = A.FlGoSite; if (s == null) return false;
            if (s.Down || s.Env != Env || (s.User != null && s.User != A) || A.FlAltarOn || A.FlPactT > 0 || A.FlCastT > 0) { A.FlGoSite = null; return false; }
            Vec3 d = s.Pos - A.Pos; d.Y = 0; float l = d.Length;
            if (l < 10f && A.Fly) A.WantLand = true;
            if (l <= FuluTune.AltarNear * .5f) { A.Mv = new Vec3(0, A.Mv.Y, 0); A.WantDash = false; return true; }
            Vec3 dir = d / l; A.Mv = new Vec3(dir.X, A.Mv.Y, dir.Z); A.WantDash = l > 12f && A.WantDash;
            return true;
        }
    }
}
