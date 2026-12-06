using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>五行诀的运行时字段(只由 Sim.Wuxing*.cs 读写; 画面层只读, 见 Docs/DESIGN_五行法术.md「给画面侧的接口」)。</summary>
    public partial class Actor
    {
        // ---- 身前悬着的一团 ----
        /// <summary>悬着的元素(None = 没有)。WxForm = 被心法化成的样子; WxN = 还能用几次; WxHoldT = 再过几秒不出手就散。</summary>
        public Wx WxEl; public WxForm WxForm; public int WxN; public float WxHoldT;
        /// <summary>这一团的能量量(满一团 = 1, 空气 0.25; 见 WuxingTune.Amt*)。</summary>
        public float WxAmt; public int WxSkillFires;
        // ---- 体内五行(心法修成, 五行妙诀/掌诀出这一行) ----
        /// <summary>当前用的是第几套体内五行(按 Sim.WxInnerAt 的顺序; 只有一套时恒为 0)。切换: Sim.WxCycleInner / KeyWxCycle。</summary>
        public int WxInnerIdx;
        /// <summary>当前体内五行(每帧由 Sim 刷新; None = 没修五行心法, 没有妙诀/掌诀)。WxInnerN = 一共几套(≥2 时可切换)。</summary>
        public Wx WxInnerEl; public WxForm WxInnerForm; public int WxInnerN;
        /// <summary>统计: 妙诀/掌诀吃到同一行加成的次数、切换次数。</summary>
        public int WxSkillBoosts, WxInnerSwitches;
        // ---- 摄取中 ----
        /// <summary>&gt;0 = 正在摄取, 剩余秒数; WxDrawMax = 这次摄取总时长(进度 = 1 − WxDrawT/WxDrawMax)。WxSrc = 正在摄的来源(含元素与位置)。</summary>
        public float WxDrawT, WxDrawMax; public WxSrc WxSrc;
        // ---- 附着待发(下一次出手的法宝/神通) ----
        public Wx WxPend; public WxForm WxPendForm; public float WxPendT;
        // ---- 身上的五行状态 ----
        /// <summary>湿(润/雨): 不能被点燃, 挨金更疼。</summary>
        public float WxWetT;
        /// <summary>雨·附: 锁定距离缩短。</summary>
        public float WxRainT;
        /// <summary>灯火: 被照见(不能匿踪, 雾里也看得见)。</summary>
        public float WxLitT;
        /// <summary>着火: 剩余秒数 / 每秒伤害(已按境界算好) / 谁点的。</summary>
        public float WxBurnT, WxBurnDps; public Actor WxBurnBy;
        /// <summary>水团: 剩余秒数 / 每秒回的气血。</summary>
        public float WxHealT, WxHealRate;
        /// <summary>风裹身: 移动加快。</summary>
        public float WxWindT;
        // ---- 统计(测试/平衡用) ----
        public int WxDraws, WxCasts, WxImbues, WxImbueHits; public float WxBurnDealt, WxHealed;
        internal float WxAiT, WxEmptyT = -99;
    }

    /// <summary>一次摄取的来源: 部件 / 雾 / 地上被击落的法宝 / 石柱 / 地面 / 云海。</summary>
    public sealed class WxSrc
    {
        public WxSrcKind Kind; public Wx El; public Vec3 Point; public bool Slow;
        public Structure Part; public Mist Mist; public Weapon Relic; public int Pillar = -1;
        public float Dist;
    }

    /// <summary>附在一件法宝上(或五行诀自己放出去的金针/藤蔓/火)的五行。Shot = 五行诀放出的飞行物; Pierce = 还能再穿几人。
    /// Skill =五行妙诀/掌诀(Beam 区分; El/Form = 出手时的体内五行); Boost = 吃到了身前同一行的加成; Amt 恒为 1(旧字段, 画面按它画包裹大小)。</summary>
    public sealed class WxTag { public Wx El; public WxForm Form; public bool Shot; public int Pierce; public bool Skill, Beam, Boost; public float Amt, LastK = 1; }

    /// <summary>雨幕 / 灯火这类留在场上一段时间的五行区域。</summary>
    public sealed class WxZone { public WxForm Kind; public Vec3 C; public float R, Life, Max; public Team Team; public Actor Owner; }

    /// <summary>
    /// 基础五行诀(第一步): 摄取 → 身前悬一团 → 放 / 附。人人都有、不占法宝槽, 凡人不会。玩家与 AI 同一套函数。
    /// 数值全在 Tuning.WX(Data/Wuxing.cs); 部件归属、门派「化」也在那里。放/附/命中/区域/土墙在 Sim.Wuxing.Cast.cs。
    /// </summary>
    public partial class Sim
    {
        WuxingTune WX => T.WX;
        float _wxStamp = -1;

        /// <summary>能不能用五行诀: 总开关开、修士(凡人不会)、不是影子/幻影/妖兽部件。符箓的中坛兵马(神将)例外: 会五行神通(Sim.Fulu.cs FlTroopWxOk / FlTroopWx)。</summary>
        public bool WxCanUse(Actor A) => WX.On && A != null && !A.Dead && !A.Gone && A.Realm > 0 && A.DecoyOf == null && (!A.Phantom || FlTroopWxOk(A))
            && !(A.Kind != null && (A.Kind == "hunt_beast" || A.Kind == "puppet" || A.Kind.StartsWith("beast_plate", StringComparison.Ordinal)))      // 试炼木傀儡只会放一把飞剑
            && A != TowerWard;      // 试剑塔护法层冲关中的周牧: 全副心神在冲关, 不摄不放

        // ---------------- 功法属性加成 ----------------
        /// <summary>A 修的心法里有没有占这一行的(取功法列表里第一门)。</summary>
        public bool WxAffinityOf(Actor A, Wx el, out WxAffinity aff)
        {
            aff = default; if (A?.Gongfa == null || el == Wx.None) return false;
            foreach (var g in A.Gongfa)
            {
                if (g.Lv <= 0 || !Wuxing.Gongfa.TryGetValue(g.Id, out var arr)) continue;
                foreach (var a in arr) if (a.El == el) { aff = a; return true; }
            }
            return false;
        }
        public WxForm WxFormOf(Actor A, Wx el) => WxAffinityOf(A, el, out var a) ? a.Form : WxForm.Plain;

        // ---------------- 体内五行(五行妙诀/掌诀随心法修成) ----------------
        /// <summary>
        /// A 的第 i 套体内五行: 按功法列表顺序数心法占的格子, 同一行只算第一门(同 WxAffinityOf)。
        /// 例: 风雨楼(听雨诀 + 雾都诀)= 风(阴木)、雨(阴水)两套, 雾都诀的水已被听雨诀占了不另算。
        /// </summary>
        public bool WxInnerAt(Actor A, int i, out WxAffinity aff)
        {
            aff = default; if (A?.Gongfa == null || i < 0) return false;
            int n = 0;
            foreach (var g in A.Gongfa)
            {
                if (g.Lv <= 0 || !Wuxing.Gongfa.TryGetValue(g.Id, out var arr)) continue;
                foreach (var a in arr)
                {
                    if (!WxAffinityOf(A, a.El, out var first) || first.Form != a.Form || first.Yang != a.Yang) continue;      // 这一行前面已有别的心法占了
                    if (n++ == i) { aff = a; return true; }
                }
            }
            return false;
        }
        /// <summary>A 一共有几套体内五行(0 = 没修五行心法)。</summary>
        public int WxInnerCount(Actor A) { int n = 0; while (WxInnerAt(A, n, out _)) n++; return n; }

        /// <summary>
        /// 能不能出五行妙诀/掌诀: 要能用五行(修士、不是冲关中的周牧这类)且修了五行心法。凡人、没有五行心法的人没有这两招。
        /// 不开五行(WX.On = false, 平衡对照)时按旧规矩: 装备了就能出, 不带五行效果。
        /// </summary>
        public bool WxSkillOk(Actor A) => !WX.On || (WxCanUse(A) && WxInnerAt(A, 0, out _));

        /// <summary>当前体内五行(妙诀/掌诀出这一行)。没有返回 false。</summary>
        public bool WxInnerCur(Actor A, out WxAffinity aff)
        {
            aff = default; if (A == null || !WX.On || !WxCanUse(A)) return false;
            int n = WxInnerCount(A); if (n == 0) return false;
            if (A.WxInnerIdx < 0 || A.WxInnerIdx >= n) A.WxInnerIdx = 0;
            return WxInnerAt(A, A.WxInnerIdx, out aff);
        }

        /// <summary>刷新 Actor.WxInnerEl / WxInnerForm / WxInnerN(给画面读; 心法变了也跟着变)。</summary>
        void WxInnerRefresh(Actor A)
        {
            if (WxInnerCur(A, out var a)) { A.WxInnerEl = a.El; A.WxInnerForm = a.Form; A.WxInnerN = WxInnerCount(A); }
            else { A.WxInnerEl = Wx.None; A.WxInnerForm = WxForm.Plain; A.WxInnerN = 0; }
        }

        /// <summary>切到下一套体内五行(玩家与 AI 同一入口)。只有一套或没有时返回 false。不耗法力、不占出手。</summary>
        public bool WxCycleInner(Actor A)
        {
            if (A == null || A.Dead || !WX.On || !WxCanUse(A)) return false;
            int n = WxInnerCount(A); if (n < 2) return false;
            A.WxInnerIdx = (A.WxInnerIdx + 1) % n; A.WxInnerSwitches++;
            WxInnerRefresh(A);
            Events.WxInnerSwitch(A, A.WxInnerEl, A.WxInnerForm);
            if (A.IsPlayer) Events.Hint("体内五行·" + Wuxing.Label(A.WxInnerEl, A.WxInnerForm), 1.2f);
            return true;
        }

        /// <summary>切到指定的一行(AI 用; 已经是或没有这一行返回 false)。</summary>
        public bool WxSetInner(Actor A, Wx el)
        {
            if (A == null || !WX.On || !WxCanUse(A) || A.WxInnerEl == el) return false;
            int n = WxInnerCount(A);
            for (int i = 0; i < n; i++) if (WxInnerAt(A, i, out var a) && a.El == el) { A.WxInnerIdx = (i + n - 1) % n; return WxCycleInner(A); }
            return false;
        }
        public int WxUsesOf(Actor A, Wx el) => (WX.Uses.TryGetValue(el, out var n) ? n : 1) + (WxAffinityOf(A, el, out _) ? WX.AffinityUses : 0);
        public float WxDrawTimeOf(Actor A, WxSrc s) => WX.DrawT * (s.Slow ? WX.SlowK : 1) * (WxAffinityOf(A, s.El, out _) ? WX.AffinityDrawK : 1);

        // ---------------- 来源 ----------------
        static Vec3 BoxNearest(BoxCol b, Vec3 p)
        {
            float c = MathF.Cos(b.Yaw), s = MathF.Sin(b.Yaw), dx = p.X - b.X, dz = p.Z - b.Z;
            float lx = MathUtil.Clamp(dx * c - dz * s, -b.HW, b.HW), lz = MathUtil.Clamp(dx * s + dz * c, -b.HD, b.HD);
            return new Vec3(b.X + lx * c + lz * s, MathUtil.Clamp(p.Y, b.Y0, b.Y1), b.Z - lx * s + lz * c);
        }

        bool WxIsWall(Structure s) { if (s == null || s.Name != Wuxing.WallName) return false; foreach (var w in _wxWalls) if (w.S == s) return true; return false; }

        /// <summary>这个部件摄取时掉不掉耐久: 场景可破坏、部件不是打不坏的、也不是大体量承重件(Structure.Massive: 城墙、梁架…)才掉; 其余照样能摄, 但慢一倍(AI 只摄这类)。五行诀的土墙总是掉。</summary>
        bool WxPartDamageable(Structure s) => WxIsWall(s) || (Env.Destructible && !s.Indestructible && !s.Massive);

        WxSrc WxPartSrc(Structure s, Vec3 pt, Vec3 from)
        {
            if (s == null || s.State == StructState.Destroyed) return null;
            var e = Wuxing.OfPart(s); if (e == Wx.None) return null;
            return new WxSrc { Kind = WxSrcKind.Part, El = e, Part = s, Point = pt, Slow = !WxPartDamageable(s), Dist = pt.DistanceTo(from) };
        }

        bool WxGroundIsWater => Env != null && Env.Kind == "cloud";

        /// <summary>A 身边 Range 米内所有可摄的来源(AI 选用; 也用来校验摄取中的来源还在不在)。</summary>
        public List<WxSrc> WxSources(Actor A)
        {
            var L = new List<WxSrc>(); var c = A.Chest; float R = WX.Range;
            if (Env.Structures != null && Env.Structures.Count > 0)
            {
                var ids = Nearby(c.X, c.Z, R);
                for (int i = 0; i < ids.Count; i++)
                {
                    var s = Grid.Owner[ids[i]]; if (s == null || s.State == StructState.Destroyed) continue;
                    var p = BoxNearest(Grid.Box[ids[i]], c); float d = p.DistanceTo(c); if (d > R) continue;
                    int k = L.FindIndex(x => x.Part == s);
                    if (k >= 0) { if (d < L[k].Dist) { L[k].Point = p; L[k].Dist = d; } continue; }
                    var src = WxPartSrc(s, p, c); if (src != null) L.Add(src);
                }
            }
            foreach (var m in Mists)
            {
                if (!m.On || !m.Live) continue; float d = c.DistanceTo(m.C);
                if (d - m.R > R) continue;
                Vec3 p = d <= m.R ? c : m.C + (c - m.C) * (m.R / d);
                L.Add(new WxSrc { Kind = WxSrcKind.Mist, El = Wx.Water, Mist = m, Point = p, Dist = MathF.Max(0, d - m.R) });
            }
            foreach (var w in Weapons)
            {
                if (!WxIsRelic(w)) continue; float d = c.DistanceTo(w.Pos); if (d > R) continue;
                L.Add(new WxSrc { Kind = WxSrcKind.Relic, El = Wx.Metal, Relic = w, Point = w.Pos, Dist = d });
            }
            for (int i = 0; i < Env.Colliders.Count; i++)
            {
                var k = Env.Colliders[i]; float dx = c.X - k.X, dz = c.Z - k.Z, hd = MathF.Sqrt(dx * dx + dz * dz) - k.R, y = MathUtil.Clamp(c.Y, k.Y0, k.Y1), dy = c.Y - y;
                float d = MathF.Sqrt(MathF.Max(0, hd) * MathF.Max(0, hd) + dy * dy); if (d > R) continue;
                Vec3 p = hd > 0 ? new Vec3(k.X + dx * k.R / (hd + k.R), y, k.Z + dz * k.R / (hd + k.R)) : new Vec3(c.X, y, c.Z);
                L.Add(new WxSrc { Kind = WxSrcKind.Pillar, El = Wx.Earth, Pillar = i, Point = p, Slow = true, Dist = d });
            }
            float g = Env.TerrainH(A.Pos.X, A.Pos.Z), dg = A.Pos.Y - g;
            if (dg <= R && dg > -2)
            {
                if (WxGroundIsWater) L.Add(new WxSrc { Kind = WxSrcKind.CloudSea, El = Wx.Water, Point = new Vec3(A.Pos.X, g, A.Pos.Z), Slow = true, Dist = MathF.Max(0, dg) });
                else if (Env.Walkable(A.Pos.X, A.Pos.Z)) L.Add(new WxSrc { Kind = WxSrcKind.Ground, El = Wx.Earth, Point = new Vec3(A.Pos.X, g, A.Pos.Z), Slow = true, Dist = MathF.Max(0, dg) });
            }
            if (L.Count == 0) L.Add(WxAirSrc(A));      // 什么来源都没有: 只能摄空气里的一点
            return L;
        }

        /// <summary>空气里的些微五行: 哪里都能摄, 量只有 AirAmt。得本门心法那一行(第一门), 没有五行心法得 WX.AirEl。</summary>
        public Wx WxAirElOf(Actor A)
        {
            if (A?.Gongfa != null) foreach (var g in A.Gongfa) if (g.Lv > 0 && Wuxing.Gongfa.TryGetValue(g.Id, out var arr) && arr.Length > 0) return arr[0].El;
            return WX.AirEl;
        }
        WxSrc WxAirSrc(Actor A) => new WxSrc { Kind = WxSrcKind.Air, El = WxAirElOf(A), Point = A.Chest + FacingOf(A) * 1.2f, Dist = 0 };

        /// <summary>这处来源一次摄得多少(满一团 = 1)。</summary>
        public float WxAmtOf(WxSrc s) => s.Kind == WxSrcKind.Air ? WX.AirAmt : s.Slow ? WX.AmtSlow : s.Kind == WxSrcKind.Mist ? WX.AmtMist : s.Kind == WxSrcKind.Relic ? WX.AmtRelic : WX.AmtPart;

        /// <summary>地上被击落的有形法宝(飞剑/控水珠/金刚杵…): 算金, 摄它会磨它的耐久。</summary>
        bool WxIsRelic(Weapon w) => w != null && w.State == WState.Down && w.Kind == WeaponKind.Sword && !w.Bat && !w.Broken && !float.IsInfinity(w.MaxDur) && !_wxW.ContainsKey(w);

        /// <summary>准星对着的来源(玩家): 沿视线找第一个实物(部件 / 石柱 / 击落的法宝 / 地面·云海), 离自己 Range 米以内; 视线上只有雾就摄雾; 什么都没对上就摄脚下的地面(或云海)。</summary>
        public WxSrc WxAimSource(Actor P)
        {
            Vec3 o, f;
            if (P.Input != null && (P.Input.CamPos.LengthSq > 1e-4f || P.CtlW != null)) AimView(P, out o, out f); else { o = P.Chest; f = P.AimDir; }
            if (f.LengthSq < 1e-6f) f = FacingOf(P); f = f.Normalized();
            float R = WX.Range, len = o.DistanceTo(P.Chest) + R + 1; WxSrc mist = null; var c = P.Chest;
            for (float t = 0; t <= len; t += .4f)
            {
                var p = o + f * t; float dc = p.DistanceTo(c); if (dc > R) { if (t > 2 && dc > R + 1 && (p - c).Dot(f) > 0) break; continue; }
                var s = StructureAt(p, .15f); if (s != null) { var src = WxPartSrc(s, p, c); if (src != null) return src; }
                for (int i = 0; i < Env.Colliders.Count; i++)
                {
                    var k = Env.Colliders[i]; if (p.Y < k.Y0 || p.Y > k.Y1) continue; float dx = p.X - k.X, dz = p.Z - k.Z;
                    if (dx * dx + dz * dz <= k.R * k.R) return new WxSrc { Kind = WxSrcKind.Pillar, El = Wx.Earth, Pillar = i, Point = p, Slow = true, Dist = dc };
                }
                foreach (var w in Weapons) if (WxIsRelic(w) && w.Pos.DistanceSq(p) < 1.2f * 1.2f) return new WxSrc { Kind = WxSrcKind.Relic, El = Wx.Metal, Relic = w, Point = w.Pos, Dist = dc };
                float g = Env.TerrainH(p.X, p.Z);
                if (p.Y <= g + .05f)
                {
                    if (WxGroundIsWater) return new WxSrc { Kind = WxSrcKind.CloudSea, El = Wx.Water, Point = p, Slow = true, Dist = dc };
                    if (Env.Walkable(p.X, p.Z)) return new WxSrc { Kind = WxSrcKind.Ground, El = Wx.Earth, Point = p, Slow = true, Dist = dc };
                }
                if (mist == null) foreach (var m in Mists) if (m.On && m.Live && p.DistanceSq(m.C) < m.R2) { mist = new WxSrc { Kind = WxSrcKind.Mist, El = Wx.Water, Mist = m, Point = p, Dist = dc }; break; }
            }
            if (mist != null) return mist;
            foreach (var s in WxSources(P)) if (s.Kind == WxSrcKind.Ground || s.Kind == WxSrcKind.CloudSea || s.Kind == WxSrcKind.Air) return s;
            return WxAirSrc(P);
        }

        /// <summary>来源还在不在、够不够得着(摄取途中每帧查)。</summary>
        bool WxSrcValid(Actor A, WxSrc s)
        {
            float R = WX.Range + 2;
            switch (s.Kind)
            {
                case WxSrcKind.Part: return s.Part.State != StructState.Destroyed && (Env.Structures?.Contains(s.Part) ?? false) && A.Chest.DistanceTo(s.Point) <= R;
                case WxSrcKind.Mist: return s.Mist.On && s.Mist.Life > .5f && A.Chest.DistanceTo(s.Mist.C) - s.Mist.R <= R;
                case WxSrcKind.Relic: return s.Relic.State == WState.Down && !s.Relic.Broken && Weapons.Contains(s.Relic) && A.Chest.DistanceTo(s.Relic.Pos) <= R;
                case WxSrcKind.Pillar: return s.Pillar < Env.Colliders.Count && A.Chest.DistanceTo(s.Point) <= R;
                case WxSrcKind.Air: return true;
                default: { float g = Env.TerrainH(A.Pos.X, A.Pos.Z); return A.Pos.Y - g <= R; }
            }
        }

        // ---------------- 摄取 ----------------
        /// <summary>开始摄取(玩家与 AI 同一入口): 付法力, WxDrawTimeOf 秒后成一团。摄取中能动, 不能出飞剑/剑气/破雾/掌(冷却被顶住)。</summary>
        public bool WxStartDraw(Actor A, WxSrc s)
        {
            if (!WxCanUse(A) || Mode != GameMode.Fight || Ready > 0) return false;
            if (s == null || s.El == Wx.None) { if (A.IsPlayer) Events.Hint("这里没有可摄的五行", 1.2f); return false; }
            if (A.WxDrawT > 0 || A.Stagger > 0 || A.CtlW != null) return false;
            if (!WxSrcValid(A, s)) return false;
            if (A.Ling < WX.DrawCost) { NoMana(A); return false; }
            A.Ling -= WX.DrawCost; A.WxSrc = s; A.WxDrawMax = WxDrawTimeOf(A, s); A.WxDrawT = A.WxDrawMax;
            Events.WxDrawStart(A, s);
            if (A.IsPlayer) Events.Hint("摄" + Wuxing.Name(s.El), .8f);
            return true;
        }

        public void WxCancelDraw(Actor A) { if (A.WxDrawT <= 0) return; A.WxDrawT = 0; A.WxSrc = null; Events.WxDrawFail(A); }

        void WxFinishDraw(Actor A)
        {
            var s = A.WxSrc; A.WxDrawT = 0; A.WxSrc = null; if (s == null) return;
            switch (s.Kind)
            {
                case WxSrcKind.Part:
                    if (!s.Slow) { DamageStructure(s.Part, WX.PartDmg * StructRealmK(A), A); Events.StructureHit(s.Part, s.Point, A); }
                    break;
                case WxSrcKind.Mist: s.Mist.Life = MathF.Min(s.Mist.Life, MathF.Max(.5f, s.Mist.Life - WX.MistDrain)); break;
                case WxSrcKind.Relic: HitDur(s.Relic, WX.RelicDur, A.St.Pow); break;
            }
            var el = s.El;
            if (A.WxEl != Wx.None && A.WxEl != el) Events.WxDisperse(A, A.WxEl, A.WxForm);      // 一次只悬一种: 换元素, 旧的散掉
            float amt = WxAmtOf(s); A.WxAmt = A.WxEl == el ? MathF.Min(WX.AmtMax, A.WxAmt + amt) : MathF.Min(WX.AmtMax, amt);      // 同一行再摄往上加
            A.WxEl = el; A.WxForm = WxFormOf(A, el); A.WxN = WxUsesOf(A, el); A.WxHoldT = WX.HoldT; A.WxDraws++;
            Events.WxDrawn(A, el, A.WxForm, s.Point);
            if (A.IsPlayer) Events.Hint("身前悬着一团" + Wuxing.Label(el, A.WxForm) + " ×" + A.WxN, 1.2f);
        }

        void WxDisperse(Actor A)
        {
            if (A.WxEl == Wx.None) return;
            Events.WxDisperse(A, A.WxEl, A.WxForm); A.WxEl = Wx.None; A.WxForm = WxForm.Plain; A.WxN = 0; A.WxHoldT = 0; A.WxAmt = 0;
        }

        // ---------------- 每帧 ----------------
        void WuxingTick(Actor A, float dt)
        {
            if (_wxStamp != Time) { _wxStamp = Time; WxGlobal(dt); }
            if (A.Dead || A.Gone || Mode != GameMode.Fight)
            {
                if (A.WxDrawT > 0) WxCancelDraw(A);
                if (A.WxEl != Wx.None) WxDisperse(A);
                A.WxPend = Wx.None; A.WxBurnT = 0; A.WxHealT = 0;
                if (A.Dead || A.Gone) return;
            }
            WxStatusTick(A, dt);
            WxInnerRefresh(A);
            if (Mode != GameMode.Fight) return;
            // 摄取
            if (A.WxDrawT > 0)
            {
                if (A.Stagger > 0 || A.CtlW != null || !WX.On || !WxSrcValid(A, A.WxSrc)) WxCancelDraw(A);
                else
                {
                    A.WxDrawT -= dt;
                    float hold = MathF.Max(0, A.WxDrawT);      // 摄取中不能出别的招: 攻击法宝/剑气/破雾/掌的冷却顶到摄完
                    A.SwordCd = MathF.Max(A.SwordCd, hold); A.WaveCd = MathF.Max(A.WaveCd, hold); A.BeamCd = MathF.Max(A.BeamCd, hold); A.PalmCd = MathF.Max(A.PalmCd, hold);
                    if (A.WxDrawT <= 0) WxFinishDraw(A);
                }
            }
            // 悬着
            if (A.WxEl != Wx.None)
            {
                A.WxHoldT -= dt;
                if (A.WxEl == Wx.Fire) { A.Ling -= WX.FireDrain * dt; if (A.Ling <= 0) { A.Ling = 0; WxDisperse(A); } }      // 火的代价: 悬着就耗法力
                if (A.WxHoldT <= 0 || A.WxN <= 0) WxDisperse(A);
            }
            if (A.WxPend != Wx.None) { A.WxPendT -= dt; if (A.WxPendT <= 0) A.WxPend = Wx.None; }
        }

        // ================= 玩家按键(默认键见 KeyBindTable: wx_draw 摄取 T / wx_cast 放 N·侧键1 / wx_imbue 附 M·侧键2 / wx_cycle 切换体内五行 O) =================
        /// <summary>切换体内五行(一门心法对应几行的, 如风雨楼 风 ↔ 雨): 五行妙诀/掌诀出哪一行。</summary>
        public void KeyWxCycle(Actor P)
        {
            if (P == null || P.Dead) return;
            if (!WxCycleInner(P) && P.IsPlayer) Events.Hint(P.WxInnerN == 0 ? "未修五行心法" : "体内只有一行五行", 1.2f);
        }
        /// <summary>摄取: 对准什么摄什么; 摄取中再按 = 取消。</summary>
        public void KeyWxDraw(Actor P)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P == null || P.Dead) return;
            if (!WxCanUse(P)) return;
            if (P.WxDrawT > 0) { WxCancelDraw(P); return; }
            var s = WxAimSource(P);
            if (s == null) { Events.Hint("够得着的地方没有可摄的五行", 1.2f); return; }
            WxStartDraw(P, s);
        }
        /// <summary>放: 攻击类打向锁定/准星的敌人(没有就打向准星); 水·风打给准星对着的队友(没有就给自己)。</summary>
        public void KeyWxCast(Actor P)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P == null || P.Dead || P.WxEl == Wx.None) return;
            if (WxSupport(P.WxEl, P.WxForm)) { var B = WxAimAlly(P, WX.HealRange); WxCast(P, B, B.Chest); return; }
            var ap = AimPoint(P); Actor t = P.Lock != null && !P.Lock.Dead ? P.Lock : ap.Act;
            WxCast(P, t, t != null ? t.Chest : ap.P);
        }
        /// <summary>附: 附在下一次出手的法宝或神通上。</summary>
        public void KeyWxImbue(Actor P)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P == null || P.Dead) return;
            WxImbue(P);
        }

        Actor WxAimAlly(Actor P, float range)
        {
            Vec3 o, f;
            if (P.Input != null && P.Input.CamPos.LengthSq > 1e-4f) AimView(P, out o, out f); else { o = P.Chest; f = P.AimDir; }
            Actor best = null; float ba = .2f;
            foreach (var B in Actors)
            {
                if (B == P || B.Dead || B.Gone || B.Team != P.Team || B.Phantom || B.DecoyOf != null || B.Realm <= 0 || B.Chest.DistanceTo(P.Chest) > range) continue;
                float a = (B.Chest - o).Normalized().AngleTo(f); if (a < ba) { ba = a; best = B; }
            }
            return best ?? P;
        }
    }

    public static partial class AiBrain
    {
        /// <summary>五行诀 AI(与玩家同一套 WxStartDraw/WxCast/WxImbue, 只能从身边真有的来源摄): 只做决定, 不接管走位与出手(返回 false)。</summary>
        static bool AiWuxing(Actor A, float dt, IWorldView w, IActorActions act, ref InputFrame fr)
        {
            var S = w as Sim; if (S == null || A.Ai == null || !S.WxCanUse(A)) return false;
            A.WxAiT -= dt; if (A.WxAiT > 0) return false;
            A.WxAiT = S.T.WX.AiThink * (.8f + .4f * S.WxRng.Next());      // 五行诀用自己的随机数流: 不打乱原有 AI 的随机序列
            S.WxAiStep(A, A.Target);
            return false;
        }
    }
}
