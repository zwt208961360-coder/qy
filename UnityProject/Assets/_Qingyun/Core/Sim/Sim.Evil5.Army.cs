using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道第五章「皇城」的凡人军队(用户要求加的军队; 设计见 Docs/SETTINGS_邪道第五章·皇城.md「凡人军队」, 作战逻辑见 Sim.Mortal.cs, 兵种数值同观星楼 GxTune)。
    // 守城 · 禁军(Team.Enemy, 禁军配色): 南墙垛口后的弓手、墙头刀盾与长枪(堵登城的)、器械旁的床弩手/符箭手、正阳门两侧的校尉与旗手、东西墙南段弓手、门内预备队(盾/枪/弓)。
    // 攻城 · 黑甲军(Team.Player, 黑甲配色): 盾阵在前、长枪居中、弓手在后压制墙头, 两翼骑兵, 一架撞车(撞正阳门门扇), 两架云梯。
    // 阶段: 0 大阵未破 —— 黑甲军在御街横街口列阵(墙头弓箭够不着), 只协助附近阵眼的修士; 1 大阵破 —— 推进到护城河外, 撞车上桥撞门, 云梯靠墙登城;
    //       2 门破 —— 黑甲军经门洞涌入, 门内预备队堵口。修士编成不变(E5 不动)。
    // 钩子(各一行, 在 Sim.Evil5.cs): StartEvil5 末尾 Evil5ArmyStart() / UpdateEvil5 每帧 Evil5ArmyTick(dt)。

    /// <summary>皇城凡人军队数值(静态字段: 离线可改)。兵种伤害/气血/射程等不在这里, 一律是 GxTune(观星楼同一张表)。</summary>
    public static class E5Army
    {
        /// <summary>总开关(false = 不出凡人军队, 回到只有修士的皇城)。</summary>
        /// <summary>按编制配带队修士(MortalCadre)。</summary>
        public static bool Squads = true;
        public static bool On = true;
        // —— 守城 · 禁军 ——
        /// <summary>南墙弓手(两段各半) / 墙头刀盾 / 墙头长枪 / 每座南墙器械旁的床弩手 / 东西墙南段弓手(每面) / 门内预备队 盾 · 枪 · 弓。</summary>
        public static int WALL_ARCHERS = 44, WALL_SHIELDS = 8, WALL_SPEARS = 8, CREW_PER = 2, SIDE_ARCHERS = 6, RES_SHIELDS = 12, RES_SPEARS = 12, RES_ARCHERS = 8;
        // —— 攻城 · 黑甲军 ——
        /// <summary>盾 / 枪 / 弓 / 骑 / 撞车手 / 每架云梯的登城手。另有都尉 2、旗手 2(双方各一对)。</summary>
        public static int ATK_SHIELDS = 24, ATK_SPEARS = 18, ATK_ARCHERS = 28, ATK_CAV = 8, RAM_CREW = 8, LADDER_TEAM = 6;
        /// <summary>
        /// 撞车: 至少 RAM_MIN 人在位才推得动(速度 = 凡人跑速 × RAM_SPEED), 抵门后每 RAM_CD 秒撞一下, 一下 RAM_DMG 点门扇耐久;
        /// 门扇耐久降到 RAM_FLOOR(占上限比例)以下, 凡人就撞不动了 —— 剩下的归修士(墨寒)。门 9000: 凡人最多撞掉 40% = 3600, 一架撞车单干要 320 秒。
        /// </summary>
        public static float RAM_DMG = 45f, RAM_CD = 4f, RAM_SPEED = .4f, RAM_FLOOR = .6f; public static int RAM_MIN = 4;
        /// <summary>云梯: 一人爬上墙顶的秒数、前后两人的间隔(秒)。</summary>
        public static float LADDER_T = 6f, LADDER_GAP = 1.2f;
        /// <summary>云梯的 x(±); 撞车的出发点 z。</summary>
        public static float LADDER_X = 26f, RAM_Z = 156f;
    }

    /// <summary>撞车: 位置、朝向、推车的人、撞门计时与统计。</summary>
    public sealed class SiegeRam
    {
        public Vec3 Pos; public float Yaw = MathF.PI, HitT = -99, RecruitT; public int Wp, Hits; public float Dealt; public bool AtDoor, Done;
        public readonly List<MortalUnit> Crew = new List<MortalUnit>();
    }

    /// <summary>云梯: 靠墙与否、正在爬的人、下一个人可以上的时刻、已登城人数。</summary>
    public sealed class SiegeLadder
    {
        public float X; public bool Up; public float NextT; public int Climbed; public MortalUnit Climber;
        public readonly List<MortalUnit> Team = new List<MortalUnit>();
    }

    /// <summary>皇城两边的凡人军队。</summary>
    public sealed class Evil5Army
    {
        /// <summary>带队修士(什长 + 百夫长)。</summary>
        public readonly List<Actor> Leaders = new List<Actor>();
        public readonly MortalArmy M = new MortalArmy();
        public readonly SiegeRam Ram = new SiegeRam();
        public readonly SiegeLadder[] Ladders = { new SiegeLadder(), new SiegeLadder() };
        public int Phase = -1, DefN, AtkN;
    }

    public partial class Sim
    {
        /// <summary>皇城凡人军队(没开 / E5Army.On = false 为 null)。表现层 CityCrowd 读它。</summary>
        public Evil5Army Evil5Mortals;

        // 编组号: 攻 0 盾 1 枪 2 弓 3 骑 4 都尉/旗手 5 撞车手 6 云梯手; 守 10 南墙弓 11 墙头刀盾/长枪 12 床弩手 13 校尉/旗手 14 东西墙弓 15 预备盾 16 预备枪 17 预备弓
        static readonly Vec3[] RamPath = { new Vec3(12, 0, 88), new Vec3(12, 0, 52), new Vec3(0, 0, 36), new Vec3(0, 0, 13.3f) };

        // ================= 开局 =================
        void Evil5ArmyStart()
        {
            MortalReset(); Evil5Mortals = null;
            if (!E5Army.On || Evil5 == null) return;
            var X = Evil5Mortals = new Evil5Army(); var M = X.M;
            M.Apart = E5Apart; M.Route = E5Route; M.Danger = E5Danger;
            M.Rear = u => u.A.Pos + new Vec3(((u.Slot % 5) - 2) * 3f, 0, u.Def ? -12f : 12f);      // 什长阵亡: 攻方往城外退, 守方往城里退(墙头的被 KeepIn 夹在墙上)
            M.Blocked = (p, team) => team == Team.Player && Evil5 != null && Evil5.DomeOn && CityPlan.InDome(p);
            float H = CityPlan.WallH, ws = CityPlan.InnerS;
            const float N = MathF.PI;      // 黑甲军面朝北(城); 禁军面朝南(城外) = 0
            MortalUnit U(GuanxingPlan.Role r, bool def, string name, float x, float z, float y, float yaw, int g, int slot, int task)
            {
                var u = MortalSpawn(M, r, def, def ? Team.Enemy : Team.Player, name, x, y, z, yaw);
                u.Group = g; u.Slot = slot; u.Task = task; u.Leash = def ? 14f : MortalTune.ChargeMortal;
                if (def) X.DefN++; else X.AtkN++;
                return u;
            }
            void OnWall(MortalUnit u, float sg)
            {   // 南墙一段(正阳门 ±14 到角楼 ±54): 不掉下墙
                u.Wall = true; u.Leash = 50; u.X0 = sg > 0 ? 14.6f : -54.4f; u.X1 = sg > 0 ? 54.4f : -14.6f; u.Z0 = ws - 3.4f; u.Z1 = ws + 3.4f;
            }
            // —— 守城 · 南墙垛口后的弓手(墙外沿一排, 让开器械) ——
            int half = E5Army.WALL_ARCHERS / 2;
            for (int i = 0; i < E5Army.WALL_ARCHERS; i++)
            {
                float sg = i < half ? -1 : 1; int k = i % half; float x = sg * (15.5f + 38f * k / Math.Max(1, half - 1));
                OnWall(U(GuanxingPlan.Role.Archer, true, "禁军弓手", x, ws + 3.1f, H, 0, 10, i, 1), sg);
            }
            // —— 墙头刀盾 / 长枪(墙内沿一排, 堵登城的) ——
            float[] mx = { 22, 26, 38, 42, 24, 28, 40, 44 };
            for (int i = 0; i < E5Army.WALL_SHIELDS + E5Army.WALL_SPEARS; i++)
            {
                bool sh = i < E5Army.WALL_SHIELDS; int k = sh ? i : i - E5Army.WALL_SHIELDS; float sg = k % 2 == 0 ? -1 : 1; float x = sg * mx[((sh ? 0 : 4) + (k / 2) % 4) % mx.Length];
                OnWall(U(sh ? GuanxingPlan.Role.Shield : GuanxingPlan.Role.Spear, true, sh ? "禁军盾兵" : "禁军枪兵", x, ws - 3f, H, 0, 11, i, 1), sg);
            }
            // —— 器械旁的床弩手 / 符箭手(南墙六座) ——
            int ci = 0;
            foreach (var m in CityPlan.Machines)
            {
                if (m.Kind == 2 || MathF.Abs(m.Z - ws) > 1) continue;      // 法炮在城门楼屋脊上; 东西墙的另算
                float off = m.Kind == 1 ? 3.1f : 2.4f;
                for (int j = 0; j < E5Army.CREW_PER; j++)
                {
                    float x = m.X + (j % 2 == 0 ? -off : off); float sg = MathF.Sign(m.X);
                    OnWall(U(GuanxingPlan.Role.Ballista, true, m.Kind == 1 ? "符箭手" : "床弩手", x, ws, H, 0, 12, ci++, 1), sg);
                }
            }
            // —— 正阳门两侧: 校尉与旗手 ——
            for (int i = 0; i < 4; i++)
            {
                float sg = i % 2 == 0 ? -1 : 1; bool flag = i >= 2;
                var u = U(GuanxingPlan.Role.Officer, true, flag ? "禁军旗手" : "禁军校尉", sg * 12.5f, flag ? ws - 2f : ws + 2.6f, H, 0, 13, i, 1);
                u.Flag = flag; u.Wall = true; u.Leash = 4; u.X0 = sg > 0 ? 11.6f : -14f; u.X1 = sg > 0 ? 14f : -11.6f; u.Z0 = ws - 3.4f; u.Z1 = ws + 3.4f;
            }
            // —— 东西墙南段弓手(面朝东 / 西) ——
            for (int i = 0; i < E5Army.SIDE_ARCHERS * 2; i++)
            {
                float sg = i < E5Army.SIDE_ARCHERS ? -1 : 1; int k = i % E5Army.SIDE_ARCHERS; float x = sg * (CityPlan.InnerHW + 2.9f), z = -28f + 5f * k;
                var u = U(GuanxingPlan.Role.Archer, true, "禁军弓手", x, z, H, sg > 0 ? MathF.PI * .5f : -MathF.PI * .5f, 14, i, 1);
                u.Wall = true; u.Leash = 6; u.X0 = MathF.Min(sg * (CityPlan.InnerHW - 3.4f), sg * (CityPlan.InnerHW + 3.4f)); u.X1 = MathF.Max(sg * (CityPlan.InnerHW - 3.4f), sg * (CityPlan.InnerHW + 3.4f)); u.Z0 = -30; u.Z1 = 3;
            }
            // —— 门内预备队 ——
            for (int i = 0; i < E5Army.RES_SHIELDS; i++) U(GuanxingPlan.Role.Shield, true, "禁军盾兵", 0, 0, 0, 0, 15, i, 4);
            for (int i = 0; i < E5Army.RES_SPEARS; i++) U(GuanxingPlan.Role.Spear, true, "禁军枪兵", 0, 0, 0, 0, 16, i, 4);
            for (int i = 0; i < E5Army.RES_ARCHERS; i++) U(GuanxingPlan.Role.Archer, true, "禁军弓手", 0, 0, 0, 0, 17, i, 4);

            // —— 攻城 · 黑甲军(先按阶段 0 的阵位生成) ——
            for (int i = 0; i < E5Army.ATK_SHIELDS; i++) U(GuanxingPlan.Role.Shield, false, "黑甲盾兵", 0, 0, 0, N, 0, i, 0);
            for (int i = 0; i < E5Army.ATK_SPEARS; i++) U(GuanxingPlan.Role.Spear, false, "黑甲枪兵", 0, 0, 0, N, 1, i, 0);
            for (int i = 0; i < E5Army.ATK_ARCHERS; i++) U(GuanxingPlan.Role.Archer, false, "黑甲弓手", 0, 0, 0, N, 2, i, 0);
            for (int i = 0; i < E5Army.ATK_CAV; i++) U(GuanxingPlan.Role.Cavalry, false, "黑甲骑兵", 0, 0, 0, N, 3, i, 0);
            for (int i = 0; i < 4; i++) { var u = U(GuanxingPlan.Role.Officer, false, i < 2 ? "黑甲都尉" : "黑甲旗手", 0, 0, 0, N, 4, i, 0); u.Flag = i >= 2; }
            X.Ram.Pos = new Vec3(0, 0, E5Army.RAM_Z); X.Ram.Yaw = N;
            for (int i = 0; i < E5Army.RAM_CREW; i++) { var u = U(GuanxingPlan.Role.Spear, false, "撞车手", 0, 0, 0, N, 5, i, 2); u.Busy = true; X.Ram.Crew.Add(u); }
            for (int L = 0; L < 2; L++)
            {
                X.Ladders[L].X = (L == 0 ? -1 : 1) * E5Army.LADDER_X;
                for (int i = 0; i < E5Army.LADDER_TEAM; i++) { var u = U(GuanxingPlan.Role.Shield, false, "云梯手", 0, 0, 0, N, 6, L * E5Army.LADDER_TEAM + i, 3); u.Ladder = L; X.Ladders[L].Team.Add(u); }
            }
            X.Phase = Evil5.Phase; E5ArmyPosts(X, true);
            foreach (var u in M.Units) if (u.Group < 10 && u.Group != 5) Snap(u);
            for (int i = 0; i < X.Ram.Crew.Count; i++) { var c = X.Ram.Crew[i]; c.A.Pos = RamSlot(X.Ram, i); c.A.Yaw = X.Ram.Yaw; Snap(c, false); }
            foreach (var u in M.Units) if (u.Group >= 15) Snap(u);
            void Snap(MortalUnit u, bool post = true)
            {
                var A = u.A; if (post) { A.Pos = u.Post; A.Yaw = u.PostYaw; }
                A.Pos.Y = FloorAt(A.Pos.X, A.Pos.Z); A.OnGround = true; A.Vel = Vec3.Zero; u.S.Home = A.Pos; UpdateBoxes(A);
            }
            // —— 编制: 十人队一名筑基什长, 每满百人一名结丹百夫长(MortalCadre); 元婴 = 天上那五位, 不另加 ——
            if (E5Army.Squads) { E5Cadre(X, true); E5Cadre(X, false); }
        }

        /// <summary>一边的带队修士: 普通修士 AI(SiegeRole 0, 不进 Evil5.Attackers/Defenders, 不算攻城修士名额), 由 MortalLeadTick 管回队护队。</summary>
        void E5Cadre(Evil5Army X, bool def)
        {
            var M = X.M; int n = 0; foreach (var u in M.Units) if (u.Def == def) n++;
            MortalCadre(n, out int zj, out int jd, out _);
            var leaders = new List<Actor>();
            for (int i = 0; i < zj; i++)
            {
                string sect = def ? (i % 4 == 3 ? "xindeng" : "qingyun") : (i % 3 == 2 ? "fengyu" : "wudu");
                string name = def ? (sect == "xindeng" ? "心灯庙什长" : "青云什长") : (sect == "fengyu" ? "风雨楼什长" : "雾都什长");
                string look = def ? (sect == "xindeng" ? "mingdeng" : (i % 2 == 0 ? "bailu" : "hansong")) : (i % 2 == 0 ? "xueying" : "guishou");
                var L = SpawnSiege(!def, def ? "siege_right" : "siege_evil", name, sect, Tuning.R_JIDI, 1 + Rng.Int(3), def ? E5.DEF_SKILL : E5.ATK_SKILL, 0, def ? -20 : 150, look);
                leaders.Add(L);
            }
            Actor cap = null;
            if (jd > 0)
                cap = SpawnSiege(!def, def ? "siege_right_jd" : "siege_evil_jd", def ? "禁军百夫长·青云执事" : "黑甲百夫长·雾都结丹", def ? "qingyun" : "wudu", 2, Rng.Int(3), def ? E5.DEF_SKILL : E5.ATK_SKILL, 0, def ? -16 : 156, def ? "linchuan" : "xueying");
            var made = MortalOrganize(M, u => u.Def == def, leaders, cap);
            foreach (var sq in made)
            {
                var L = sq.Leader; if (L == null) continue; var c = sq.Center;
                L.Pos = new Vec3(c.X + 1.5f, FloorAt(c.X + 1.5f, c.Z + (def ? -2 : 2)), c.Z + (def ? -2 : 2)); UpdateBoxes(L);
            }
            if (cap != null) { var c = Vec3.Zero; int k = 0; foreach (var sq in made) { c += sq.Center; k++; } if (k > 0) c /= k; cap.Pos = new Vec3(c.X, FloorAt(c.X, c.Z), c.Z + (def ? -4 : 4)); UpdateBoxes(cap); }
            foreach (var L in leaders) if (L != null) Fix(L);
            if (cap != null) Fix(cap);
            void Fix(Actor L)
            {
                if (def) Evil5.Defenders.Remove(L); else Evil5.Attackers.Remove(L);
                L.SiegeRole = 0; L.Ai.Leader = null; X.Leaders.Add(L);
            }
        }

        // ================= 阵位(按阶段) =================
        static Vec3 RowAt(int i, int per, float sp, float x0, float z0, float dz) { int c = i % per, r = i / per; return new Vec3(x0 + (c - (per - 1) * .5f) * sp, 0, z0 + r * dz); }

        void E5ArmyPosts(Evil5Army X, bool start = false)
        {
            int ph = X.Phase; const float N = MathF.PI;
            foreach (var u in X.M.Units)
            {
                if (u.Wall && u.Group >= 10) continue;      // 墙头的守军不挪岗
                if (u.Wall) continue;                       // 登上墙的黑甲兵: 在墙上打
                int i = u.Slot; Vec3 p; float yaw = u.Def ? 0 : N;
                switch (u.Group)
                {
                    case 0: p = ph == 0 ? RowAt(i, 12, 1.7f, 0, 140, 1.6f) : ph == 1 ? RowAt(i, 12, 2.4f, 0, 29.5f, 1.6f) : RowAt(i, 8, 2.4f, 0, -3, -1.6f); break;
                    case 1: p = ph == 0 ? RowAt(i, 9, 2f, 0, 143.6f, 1.6f) : ph == 1 ? RowAt(i, 9, 2.8f, 0, 33.4f, 1.6f) : RowAt(i, 9, 2.4f, 0, -7, -1.6f); break;
                    case 2: p = ph == 0 ? RowAt(i, 14, 1.8f, 0, 148.4f, 1.8f) : ph == 1 ? RowAt(i, 14, 2f, 0, 38f, 2f) : RowAt(i, 14, 1.8f, 0, -12, -1.8f); break;
                    case 3: { float sg = i % 2 == 0 ? -1 : 1; int k = i / 2; p = ph == 0 ? new Vec3(sg * (8 + (k % 2) * 3), 0, 158f + (k / 2) * 3f) : ph == 1 ? new Vec3(sg * (24 + (k % 2) * 3.5f), 0, 29.5f + (k / 2) * 2f) : new Vec3(sg * (16 + (k % 2) * 3), 0, -8 - (k / 2) * 4); break; }
                    case 4: { float sg = i % 2 == 0 ? -1 : 1; float x = sg * (i < 2 ? 8f : 9.6f); p = ph == 0 ? new Vec3(x, 0, 142.6f) : ph == 1 ? new Vec3(x * .8f, 0, 36f) : new Vec3(x, 0, -10); break; }
                    case 5: continue;      // 撞车手: 跟着撞车
                    case 6: { int L = u.Ladder, k = i % E5Army.LADDER_TEAM; float lx = (L == 0 ? -1 : 1) * 10.5f; p = new Vec3(lx + (k % 3 - 1) * 1.4f, 0, 152.6f + (k / 3) * 1.5f); if (ph >= 2) p = RowAt(i, 6, 2f, 0, -16, -1.6f); break; }
                    case 15: p = ph < 2 ? RowAt(i, 6, 2.2f, 0, 2.6f, -1.5f) : RowAt(i, 6, 1.6f, 0, 4.2f, -1.4f); break;
                    case 16: p = ph < 2 ? RowAt(i, 6, 2.2f, 0, -.8f, -1.5f) : RowAt(i, 6, 1.6f, 0, 1.2f, -1.4f); break;
                    case 17: p = ph < 2 ? RowAt(i, 8, 2f, 0, -6f, -1.6f) : RowAt(i, 8, 2f, 0, -5f, -1.6f); break;
                    default: continue;
                }
                u.Post = p; u.PostYaw = yaw;
                if (u.Group >= 15) u.Leash = ph < 2 ? 10f : 16f;
                if (u.Group == 3) u.Leash = ph == 0 ? 30f : 45f;
            }
        }

        // ================= 地形判断(给 Sim.Mortal) =================
        /// <summary>城门没破时, 地面上的城内外互相够不着也看不见(墙头上的不算)。</summary>
        bool E5Apart(Vec3 a, Vec3 b)
        {
            var E = Evil5; if (E == null) return false;
            float hy = CityPlan.WallH - 2.5f; if (a.Y > hy || b.Y > hy) return false;
            if (InInner(a) == InInner(b)) return false;
            return E.Door != null && E.Door.State != StructState.Destroyed;
        }

        /// <summary>地面上城内外之间走正阳门洞。</summary>
        Vec3 E5Route(Vec3 a, Vec3 b)
        {
            float hy = CityPlan.WallH - 2.5f; if (a.Y > hy || b.Y > hy) return b;
            bool ia = InInner(a), ib = InInner(b); if (ia == ib) return b;
            float gx = MathUtil.Clamp(a.X, -3, 3);
            if (!ia) return MathF.Abs(a.X) < 4 && a.Z < 17 ? new Vec3(gx, 0, -4) : new Vec3(gx * .5f, 0, 18);
            return MathF.Abs(a.X) < 4 && a.Z > 1 ? new Vec3(gx, 0, 20) : new Vec3(gx * .5f, 0, 0);
        }

        /// <summary>危险圈: 余波预警 / 血雾(Sim.Evil5.Sky 的 Evil5ShockFlee); 黑甲军另躲法炮落点(法炮只打邪道一方)。</summary>
        bool E5Danger(Actor A, out Vec3 away)
        {
            if (Evil5ShockFlee(A.Pos, A.HbR + 1f, .3f, out away)) return true;
            if (A.Team == Team.Player && Evil5 != null)
                foreach (var sh in Evil5.Shots)
                {
                    if (!sh.On || sh.Kind != 2) continue;
                    var d = A.Pos - sh.Aim; d.Y = 0; float l = d.Length;
                    if (l < 8.5f) { away = l > .05f ? d / l : new Vec3(1, 0, 0); return true; }
                }
            away = Vec3.Zero; return false;
        }

        // ================= 每帧 =================
        void Evil5ArmyTick(float dt)
        {
            var X = Evil5Mortals; var E = Evil5; if (X == null || E == null) return;
            if (X.Phase != E.Phase)
            {
                X.Phase = E.Phase; E5ArmyPosts(X);
                if (E.Phase == 1) E5Say("army_wall", false);
            }
            foreach (var u in X.M.Units)      // 被打下墙的: 就地成了地面上的兵
                if (u.Wall && !u.Climbing && !u.A.Dead && u.A.Pos.Y < CityPlan.WallH - 3f) { u.Wall = false; u.X0 = u.Z0 = -1e9f; u.X1 = u.Z1 = 1e9f; u.Post = u.A.Pos; u.Leash = 30; u.Task = 0; }
            MortalStep(X.M, dt);
            E5RamTick(X, dt);
            for (int L = 0; L < X.Ladders.Length; L++) E5LadderTick(X, X.Ladders[L], dt);
        }

        // ================= 撞车 =================
        static Vec3 RamSlot(SiegeRam R, int i)
        {
            float side = i % 2 == 0 ? -1.3f : 1.3f, along = 1.5f - (i / 2) * 1f;      // 两边各四人, 前后间隔 1 米
            float fx = MathF.Sin(R.Yaw), fz = MathF.Cos(R.Yaw);
            return new Vec3(R.Pos.X + fx * along + fz * side, R.Pos.Y, R.Pos.Z + fz * along - fx * side);
        }

        void E5RamTick(Evil5Army X, float dt)
        {
            var R = X.Ram; var E = Evil5; if (R.Done) return;
            R.Crew.RemoveAll(c => c.A.Dead || c.A.Gone);
            if (E.Phase >= 2 || E.Door == null || E.Door.State == StructState.Destroyed)
            {   // 门破了: 撞车手扔下撞车, 拔刀跟着涌进去
                foreach (var c in R.Crew) { c.Busy = false; c.Task = 0; c.Group = 1; c.Slot = 9 + c.Slot; }
                R.Crew.Clear(); R.Done = true; E5ArmyPosts(X); return;
            }
            // 补人: 推车的不够 → 叫最近的空闲枪/盾兵来推
            if (E.Phase == 1 && R.Crew.Count < E5Army.RAM_CREW && Time >= R.RecruitT)
            {
                R.RecruitT = Time + 1.5f; MortalUnit pick = null; float bd = 40f;
                foreach (var u in X.M.Units)
                {
                    if (u.Def || u.Busy || u.Wall || u.A.Dead || u.A.Gone || (u.Group != 0 && u.Group != 1)) continue;
                    float d = FlatDist(u.A.Pos, R.Pos); if (d < bd) { bd = d; pick = u; }
                }
                if (pick != null) { pick.Busy = true; pick.Task = 2; pick.S.Act = GxAct.Idle; pick.S.Tgt = null; R.Crew.Add(pick); }
            }
            int near = 0;
            for (int i = 0; i < R.Crew.Count; i++) if (FlatDist(R.Crew[i].A.Pos, RamSlot(R, i)) < 2.5f) near++;
            Vec3 goal = E.Phase == 0 ? new Vec3(0, 0, E5Army.RAM_Z) : RamPath[Math.Min(R.Wp, RamPath.Length - 1)];
            var gd = goal - R.Pos; gd.Y = 0; float gl = gd.Length;
            R.AtDoor = E.Phase == 1 && R.Wp >= RamPath.Length - 1 && gl < .3f;
            if (gl > .3f && near >= E5Army.RAM_MIN)
            {
                float step = MathF.Min(gl, E5Army.RAM_SPEED * T.MISC.BASE_RUN * dt); R.Pos += gd / gl * step;
                R.Yaw = MathUtil.AngLerp(R.Yaw, MathUtil.LookYaw(gd.X, gd.Z), 1 - MathF.Exp(-dt * 2));
            }
            else if (gl <= .3f && E.Phase == 1 && R.Wp < RamPath.Length - 1) R.Wp++;
            R.Pos.Y = FloorAt(R.Pos.X, R.Pos.Z);
            if (R.AtDoor && near >= E5Army.RAM_MIN && Time - R.HitT >= E5Army.RAM_CD) Evil5RamStrike();
            for (int i = 0; i < R.Crew.Count; i++)
            {
                var c = R.Crew[i]; var A = c.A; if (A.Stagger > 0) { MortalDrive(A, Vec3.Zero, dt); continue; }
                var d = RamSlot(R, i) - A.Pos; d.Y = 0; float l = d.Length;
                Vec3 mv = l > .35f ? d / l * MathF.Min(1f, l * .8f) : Vec3.Zero;
                A.Yaw = MathUtil.AngLerp(A.Yaw, R.Yaw, 1 - MathF.Exp(-dt * 6)); c.S.Act = GxAct.Idle; MortalDrive(A, mv, dt);
            }
        }

        /// <summary>撞车撞一下门扇(凡人出力: 只撞到门扇耐久上限的 RAM_FLOOR 为止)。返回 true = 门扇掉了耐久。</summary>
        public bool Evil5RamStrike()
        {
            var X = Evil5Mortals; var E = Evil5; var door = E?.Door;
            if (X == null || door == null || door.State == StructState.Destroyed || E.Phase != 1) return false;
            var R = X.Ram; R.HitT = Time; R.Hits++;
            float dmg = MathF.Min(E5Army.RAM_DMG, door.Hp - door.MaxHp * E5Army.RAM_FLOOR);
            var at = new Vec3(0, 2.2f, CityPlan.InnerS + 1f);
            Burst(at, 0xc8a070, 10, 6, .5f, .6f); Sfx("clash");
            if (R.Hits == 1) E5Say("army_ram", false);
            if (dmg <= 0) return false;      // 撞不动了: 剩下的归修士
            DamageStructure(door, dmg, null); R.Dealt += dmg; Events.StructureHit(door, at, null);
            return true;
        }

        // ================= 云梯 =================
        void E5LadderTick(Evil5Army X, SiegeLadder L, float dt)
        {
            var E = Evil5; L.Team.RemoveAll(c => (c.A.Dead || c.A.Gone) && c != L.Climber);
            if (L.Climber != null && (L.Climber.A.Dead || L.Climber.A.Gone)) { L.Climber.Climbing = false; L.Climber.Busy = false; L.Team.Remove(L.Climber); L.Climber = null; L.NextT = Time + E5Army.LADDER_GAP; }
            if (E.Phase != 1)
            {
                foreach (var c in L.Team) if (c.Busy && !c.Climbing) { c.Busy = false; if (E.Phase >= 2) { c.Task = 0; c.Group = 6; } }
                if (E.Phase >= 2 && L.Climber == null) L.Team.Clear();
                if (L.Climber == null) return;
            }
            float H = CityPlan.WallH, wz = CityPlan.InnerS + CityPlan.WallT * .5f;
            var foot = new Vec3(L.X, 0, wz + 1.6f);
            // 爬梯的人: 贴着墙面往上(腾空状态只用来不受重力; 凡人自己不会飞)
            if (L.Climber != null)
            {
                var c = L.Climber; var A = c.A;
                A.Pos.X = L.X; A.Pos.Z = wz + .62f; A.Fly = true; A.OnGround = false; A.WantLand = false; A.Vel.X = A.Vel.Z = 0; A.Kb = Vec3.Zero;
                float k = 1 - MathF.Exp(-dt * 3.6f); A.Vel.Y = (H + .3f) / E5Army.LADDER_T / MathF.Max(.05f, 1 - k); A.Yaw = MathF.PI;
                if (A.Pos.Y >= H + .05f)
                {
                    A.Pos = new Vec3(L.X, H, CityPlan.InnerS + 2.6f); A.Fly = false; A.OnGround = true; A.Vel = Vec3.Zero; A.Vy = 0; UpdateBoxes(A);
                    float sg = MathF.Sign(L.X);
                    c.Climbing = false; c.Busy = false; c.Wall = true; c.Task = 0; c.Leash = 50; c.Post = new Vec3(L.X + Rng.Range(-2.5f, 2.5f), H, CityPlan.InnerS + Rng.Range(-1.5f, 1.5f)); c.PostYaw = MathF.PI;
                    c.X0 = sg > 0 ? 14.6f : -54.4f; c.X1 = sg > 0 ? 54.4f : -14.6f; c.Z0 = CityPlan.InnerS - 3.4f; c.Z1 = CityPlan.InnerS + 3.4f;
                    L.Team.Remove(c); L.Climber = null; L.NextT = Time + E5Army.LADDER_GAP; L.Climbed++;
                }
            }
            if (E.Phase != 1) return;
            // 扛梯 / 候梯: 走到墙脚(过护城河), 第一个人到了就把梯子搭上
            for (int i = 0; i < L.Team.Count; i++)
            {
                var c = L.Team[i]; if (c == L.Climber) continue; var A = c.A;
                c.Busy = true; if (A.Stagger > 0) { MortalDrive(A, Vec3.Zero, dt); continue; }
                var spot = foot + new Vec3(((i % 3) - 1) * 1.1f, 0, 1.2f + (i / 3) * 1.1f);
                var d = spot - A.Pos; d.Y = 0; float l = d.Length; Vec3 mv = l > .4f ? d / l * MathF.Min(1f, l * .8f) : Vec3.Zero;
                A.Yaw = MathUtil.AngLerp(A.Yaw, l > 1.5f ? MathUtil.LookYaw(d.X, d.Z) : MathF.PI, 1 - MathF.Exp(-dt * 6)); c.S.Act = GxAct.Idle; MortalDrive(A, mv, dt);
                if (!L.Up && FlatDist(A.Pos, foot) < 3.5f) { L.Up = true; L.NextT = Time + 1.5f; Sfx("clash"); }
            }
            if (L.Up && L.Climber == null && Time >= L.NextT)
            {
                MortalUnit pick = null; float bd = 4f;
                foreach (var c in L.Team) { float d = FlatDist(c.A.Pos, foot); if (d < bd && c.A.Stagger <= 0) { bd = d; pick = c; } }
                if (pick != null) { L.Climber = pick; pick.Climbing = true; pick.Busy = true; pick.S.Act = GxAct.Idle; pick.S.Tgt = null; pick.A.Pos.X = L.X; pick.A.Pos.Z = wz + .62f; }
            }
        }
    }
}
