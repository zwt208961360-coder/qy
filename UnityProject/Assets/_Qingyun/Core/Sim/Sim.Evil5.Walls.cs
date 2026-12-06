using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道第五章「皇城」: 城墙各段可破坏(策划 2026-12-06: 「皇城城墙各段耐久高但是也能破坏。不要出现不可破坏的敌方」)。
    // 墙段 / 角楼 / 正阳门(门墩 + 城门楼) / 马道 都是 CityPlan 里的大体量部件(Structure.Massive), 这里开局给真实耐久(E5.WALL_HP / TOWER_HP / RAMP_HP), 只认邪道的伤害。
    // 打穿一段 → 0.3 米高的瓦砾(凡人走得过), 墙头那一段的凡人摔下城、器械砸碎; 正阳门城楼塌了门扇跟着碎; 破门阶段打穿任何一段都算城破(GateBreak)。
    // 凡人走缺口: E5BreachRoute(由 Sim.Evil5.Army.cs 的 E5Route 调用); AI 默认仍打门扇(墙太硬不划算), 玩家可以选择打墙。
    // 钩子(各一行): StartEvil5 → E5WallsStart() / UpdateEvil5 → E5WallsTick() / DamageStructure → E5StructHook()。

    /// <summary>皇城的一段城防(画面侧读 Sim.Evil5Walls: 结构、种类、朝外方向、是否已打穿)。</summary>
    public sealed class E5WallSeg
    {
        /// <summary>种类: 0 墙段 / 1 角楼 / 2 正阳门(门墩 + 城门楼) / 3 马道。</summary>
        public int Kind;
        /// <summary>墙段所在的面: 0 南 / 1 北 / 2 西 / 3 东(角楼、城门楼按所在的面; 马道 = 0)。</summary>
        public int Side;
        public Structure S;
        /// <summary>朝城外的水平方向(缺口的"外侧")。</summary>
        public Vec3 Out;
        public bool Breached; public float BreachT = -99;
        public bool Alive => S != null && S.State != StructState.Destroyed;
    }

    public partial class Sim
    {
        /// <summary>皇城的墙段 / 角楼 / 城门楼 / 马道(开局按 Env.Structures 的顺序)。</summary>
        public readonly List<E5WallSeg> Evil5Walls = new List<E5WallSeg>();
        /// <summary>已打穿的墙段 / 角楼 / 城门楼数(不含马道)。</summary>
        public int Evil5Breaches;

        void E5WallsStart()
        {
            Evil5Walls.Clear(); Evil5Breaches = 0;
            E5SallyT = E5SallyEndT = -99; _e5SallyDone = false;      // 正道修士反冲锋的计时也在开局清零(Sim.Evil5.Tactics.cs)
            foreach (var s in Env.Structures)
            {
                int kind; string n = s.Name;
                if (n.StartsWith("皇城", StringComparison.Ordinal) && n.EndsWith("墙", StringComparison.Ordinal)) kind = 0;
                else if (n.EndsWith("角楼", StringComparison.Ordinal)) kind = 1;
                else if (n == "正阳门") kind = 2;
                else if (n == "马道") kind = 3;
                else continue;
                float hp = kind == 0 ? E5.WALL_HP : kind == 3 ? E5.RAMP_HP : E5.TOWER_HP;
                s.Indestructible = false; s.Massive = true; s.MaxHp = s.Hp = hp; s.RubbleH = .3f;
                int side; Vec3 o;
                if (kind == 3) { side = 0; o = new Vec3(0, 0, 1); }
                else if (kind == 1) { side = s.Z < 0 ? 1 : 0; o = new Vec3(MathF.Sign(s.X), 0, MathF.Sign(s.Z - CityPlan.DomeC.Z)).Normalized(); }
                else if (MathF.Abs(s.Z - CityPlan.InnerS) < 1.5f) { side = 0; o = new Vec3(0, 0, 1); }
                else if (MathF.Abs(s.Z - CityPlan.InnerN) < 1.5f) { side = 1; o = new Vec3(0, 0, -1); }
                else if (s.X < 0) { side = 2; o = new Vec3(-1, 0, 0); }
                else { side = 3; o = new Vec3(1, 0, 0); }
                Evil5Walls.Add(new E5WallSeg { Kind = kind, Side = side, S = s, Out = o });
            }
        }

        E5WallSeg E5WallOf(Structure s) { foreach (var w in Evil5Walls) if (w.S == s) return w; return null; }

        /// <summary>
        /// DamageStructure 开头: 城墙段 / 角楼 / 城门楼 / 马道只认邪道(Team.Player)的伤害(守军不拆自家城墙; 与门扇、阵眼同一规矩);
        /// 承天殿外壳(殿没塌时)不单独掉耐久, 打在外壳上的邪道伤害转给离出手的人最近的部件。返回 true = 已处理(DamageStructure 不再往下走)。
        /// </summary>
        bool E5StructHook(Structure s, float dmg, Actor by)
        {
            var E = Evil5; if (E == null || s == null || !s.Massive || !Evil5On) return false;
            if (s == E.HallShell)
            {
                if (E.HallDown) return false;      // 殿塌: 外壳照常塌成瓦砾
                if (by != null && by.Team == Team.Player)
                {
                    Structure best = null; float bd = 1e9f;
                    foreach (var p in E.Hall) { if (p.State == StructState.Destroyed) continue; float d = FlatDist(by.Pos, new Vec3(p.X, 0, p.Z)); if (d < bd) { bd = d; best = p; } }
                    if (best != null) HallDamage(best, dmg, by, new Vec3(best.X, (best.Boxes[0].Y0 + best.Boxes[0].Y1) * .5f, best.Z));
                }
                return true;
            }
            if (E5WallOf(s) == null) return false;
            return by == null || by.Team != Team.Player;
        }

        /// <summary>每帧: 刚被打穿的墙段 —— 墙头的凡人摔下城、器械砸碎、相邻墙段上的兵不往缺口走; 城门楼塌了门扇跟着碎; 破门阶段打穿任何一段 = 城破。</summary>
        void E5WallsTick()
        {
            var E = Evil5; var X = Evil5Mortals;
            foreach (var w in Evil5Walls)
            {
                if (w.Breached || w.S.State != StructState.Destroyed) continue;
                w.Breached = true; w.BreachT = Time; var s = w.S;
                if (X != null)
                {
                    float x0 = s.X - s.W * .5f, x1 = s.X + s.W * .5f;
                    foreach (var u in X.M.Units)
                    {
                        var A = u.A; if (A.Dead || A.Gone) continue;
                        bool onIt = A.Pos.Y > 3f && InStructFoot(s, A.Pos, .4f);
                        bool climbing = w.Kind == 3 && u.Climbing && MathF.Sign(A.Pos.X) == MathF.Sign(s.X);
                        if (onIt || climbing) { Text(A.Chest, "坠城", "hurt"); KillActor(A); continue; }      // 凡人从十四米高的墙头摔下去
                        if (w.Kind != 3 && w.Side == 0 && u.Wall && MathF.Abs(A.Pos.Z - CityPlan.InnerS) < 6f && u.X1 > x0 && u.X0 < x1)
                        {   // 南墙上还站着的兵: 活动范围收到缺口这一边(别走进缺口掉下去)
                            if (A.Pos.X >= s.X) u.X0 = MathF.Max(u.X0, x1 + .6f); else u.X1 = MathF.Min(u.X1, x0 - .6f);
                        }
                    }
                    if (w.Kind == 3)
                    {   // 马道塌了: 这一侧还没上墙的改走另一侧马道; 两条都塌了就不上墙了
                        bool other = false; foreach (var o in Evil5Walls) if (o.Kind == 3 && o != w && o.Alive) other = true;
                        foreach (var u in X.M.Units)
                        {
                            if (u.Task != 6 || u.A.Dead || MathF.Sign(u.Post.X) != MathF.Sign(s.X)) continue;
                            if (other) u.Post = StairFoot(-MathF.Sign(s.X)); else { u.Task = 0; u.Post = u.A.Pos; }
                        }
                    }
                }
                foreach (var m in E.Machines) if (m.Alive && InStructFoot(s, new Vec3(m.S.X, 0, m.S.Z), .5f)) DamageStructure(m.S, m.S.Hp + 1, null);      // 墙头的器械跟着砸碎
                if (w.Kind == 3) continue;
                Evil5Breaches++;
                if (w.Kind == 2 && E.Door != null && E.Door.State != StructState.Destroyed) DamageStructure(E.Door, E.Door.Hp + 1, null);      // 城门楼塌了, 门扇跟着碎
                Burst(new Vec3(s.X, 7, s.Z), 0x9a9184, 70, 12, 1.6f, 2.6f); DoShake(.7f);
                E5Hint(w.Kind == 2 ? "正阳门城楼塌了" : w.Kind == 1 ? "角楼塌了——城墙破了一个口子" : "城墙被打穿了一段", 4f);
                if (E.Phase == 1) GateBreak();      // 破门阶段打穿任何一段都算城破: 骑兵反冲锋、守将杀出, 后面照常
            }
        }

        /// <summary>
        /// 地面上城内外之间(a、b 一里一外): 有打穿的缺口时走缺口 —— 门扇还在就只能走缺口; 门扇也破了, 走总路程短的(相同时走门)。
        /// 返回 false = 照旧走正阳门。先到缺口外侧(或内侧)的路点, 到了或已经在缺口里就穿过去。
        /// </summary>
        bool E5BreachRoute(Vec3 a, Vec3 b, bool ia, bool ib, out Vec3 wp)
        {
            wp = b; if (Evil5Breaches == 0 || ia == ib || Evil5 == null) return false;
            var D = Evil5.Door; bool gate = D != null && D.State == StructState.Destroyed;
            var gp = new Vec3(0, 0, CityPlan.InnerS);
            float best = gate ? FlatDist(a, gp) + FlatDist(gp, b) - 2f : 1e9f; E5WallSeg pick = null;
            foreach (var w in Evil5Walls)
            {
                if (!w.Breached || w.Kind == 3 || w.Kind == 2) continue;      // 城门楼塌了等于门洞变宽, 照旧走门
                var c = new Vec3(w.S.X, 0, w.S.Z); float cost = FlatDist(a, c) + FlatDist(c, b);
                if (cost < best) { best = cost; pick = w; }
            }
            if (pick == null) return false;
            var cc = new Vec3(pick.S.X, 0, pick.S.Z); float off = CityPlan.WallT * .5f + 3.5f;
            Vec3 near = ia ? cc - pick.Out * off : cc + pick.Out * off, far = ia ? cc + pick.Out * off : cc - pick.Out * off;
            wp = InStructFoot(pick.S, a, .3f) || FlatDist(a, near) < 2f ? far : near;
            return true;
        }
    }
}
