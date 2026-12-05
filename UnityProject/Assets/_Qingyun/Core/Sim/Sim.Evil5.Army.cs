using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道第五章「皇城」的凡人军队(设计见 Docs/SETTINGS_邪道第五章·皇城.md「三、编制」「四、流程、战术与胜负」, 作战逻辑见 Sim.Mortal.cs, 兵种数值同观星楼 GxTune)。
    // 编制(策划定): 双方各一个百人队 = 十个十人队(各一名筑基队正) + 一名结丹百夫长(MortalCadre / MortalOrganize); 门破后守够 E5.HOLD_T 秒, 邪道另一个百人队援军杀到。
    // 守城 · 禁军(Team.Enemy): 南墙弓手、器械手、校尉旗手(墙头), 三座阵眼的守眼步卒(盾 / 枪), 正阳门后的骑兵。
    // 攻城 · 黑甲军(Team.Player): 盾 / 枪步卒、破阵手(拆阵眼的凡人)、都尉旗手; 骑妖禽的凡人另见 Sim.Evil5.Riders.cs。
    // 阶段: 0 破阵 —— 破阵手围着阵眼砸, 盾枪护在外圈, 守眼步卒迎上来; 1 破门 —— 黑甲军退到墙头弓箭射程外待命(修士轰门), 墙头弓手对外城广场齐射;
    //       2 门破 —— 禁军骑兵出门反冲锋; 黑甲盾枪冲进门内广场清场, 清完(或满 CLEAR_T 秒)枪兵与破阵手从马道上城墙杀弓手、拆器械;
    //          援军到后(E.Retreat): 正道地面的人往承天殿撤, 黑甲军与援军围着承天殿砸。
    // 钩子(各一行, 在 Sim.Evil5.cs / Sim.Evil5.Tactics.cs): StartEvil5 末尾 Evil5ArmyStart() / UpdateEvil5 每帧 Evil5ArmyTick(dt) / StartRetreat → Evil5ArmyRein()。

    /// <summary>皇城凡人军队数值(静态字段: 离线可改)。兵种伤害/气血/射程等不在这里, 一律是 GxTune(观星楼同一张表)。</summary>
    public static class E5Army
    {
        /// <summary>按编制配带队修士(MortalCadre)。</summary>
        public static bool Squads = true;
        /// <summary>总开关(false = 不出凡人军队, 回到只有修士的皇城)。</summary>
        public static bool On = true;
        // —— 守城 · 禁军(一个百人队) ——
        /// <summary>南墙弓手(门东西各半) / 每座南墙器械旁的器械手 / 每座阵眼的守眼步卒(盾、枪各半) / 正阳门后骑兵。另有校尉 2、旗手 2。共 36 + 12 + 30 + 18 + 4 = 100。</summary>
        public static int WALL_ARCHERS = 36, CREW_PER = 2, EYE_GUARD = 10, GATE_CAV = 18;
        // —— 攻城 · 黑甲军(一个百人队) ——
        /// <summary>盾 / 枪 / 破阵手。另有都尉 2、旗手 2。共 33 + 33 + 30 + 4 = 100。</summary>
        public static int ATK_SHIELDS = 33, ATK_SPEARS = 33, WRECKERS = 30;
        // —— 邪道援军(一个百人队, 门破后 E5.HOLD_T 秒杀到) ——
        /// <summary>盾 / 枪 / 弓。另有都尉 2、旗手 2。共 40 + 40 + 16 + 4 = 100。</summary>
        public static int REIN_SHIELDS = 40, REIN_SPEARS = 40, REIN_ARCHERS = 16;
        /// <summary>援军出现的位置(外城南, 墙头弓箭射程外)。</summary>
        public static float REIN_Z = 100f;
        /// <summary>凡人拆东西(阵眼 / 墙头器械 / 承天殿部件): 离外壳 WRECK_R 米内、身边没有对手时, 每 WRECK_CD 秒砸一下, 一下 WRECK_DMG 点耐久。</summary>
        public static float WRECK_DMG = 30f, WRECK_R = 2.2f, WRECK_CD = 1.6f;
        /// <summary>大阵破后墙头弓手每 VOLLEY_GAP 秒一齐放箭(对着射程里的黑甲军)。</summary>
        public static float VOLLEY_GAP = 5f;
        /// <summary>门破: 骑兵出门反冲锋 CAV_SALLY_T 秒, 再退回门内广场。</summary>
        public static float CAV_SALLY_T = 22f;
        /// <summary>清场: 门内广场 CLEAR_R 米内没有守方地面凡人, 或门破满 CLEAR_T 秒 → 枪兵与破阵手上城墙; 走马道上墙要 STAIR_T 秒, 前后两人隔 STAIR_GAP 秒。</summary>
        public static float CLEAR_R = 30f, CLEAR_T = 30f, STAIR_T = 5f, STAIR_GAP = .7f;
        /// <summary>撞车与云梯已退役(破门归修士), 撞车停在出发点 RAM_Z 不动(画面侧还在读 Ram / Ladders)。</summary>
        public static float RAM_Z = 156f;
    }

    /// <summary>撞车(已退役: 不再有人推, 停在出发点; 画面侧还在读)。</summary>
    public sealed class SiegeRam
    {
        public Vec3 Pos; public float Yaw = MathF.PI, HitT = -99, RecruitT; public int Wp, Hits; public float Dealt; public bool AtDoor, Done;
        public readonly List<MortalUnit> Crew = new List<MortalUnit>();
    }

    /// <summary>云梯(已退役: 不再有人扛, 画面侧还在读)。</summary>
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
        /// <summary>阵位版本(阶段 / 清场 / 骑兵回撤 / 撤离 任一变化就重排阵位)。</summary>
        public int PostKey = -1;
        /// <summary>门内广场已清场(枪兵与破阵手上城墙) / 骑兵反冲锋结束的时刻。</summary>
        public bool Cleared; public float ClearT = -99, SallyEndT = -99;
        /// <summary>统计: 齐射次数 / 骑兵冲锋次数(门破前、门破后) / 上了城墙的人 / 凡人砸东西的次数。</summary>
        public int Volleys, CavChargesBefore, CavChargesAfter, Climbed, Wrecks; public float NextVolleyT = 1e9f, FirstCavChargeT = -99;
        /// <summary>正在走马道上城墙的人(进度秒 / 哪一侧)。</summary>
        public readonly List<E5Climb> Climbers = new List<E5Climb>();
        public readonly float[] StairNextT = new float[2];
        /// <summary>邪道援军百人队: 兵 / 百夫长(百夫长不占 M.Captain, 自己护队)。</summary>
        public readonly List<MortalUnit> Rein = new List<MortalUnit>(); public Actor ReinCaptain; public float ReinT = -99;
    }

    /// <summary>走马道上墙的人: 进度(秒) / 南墙哪一侧(−1 西 / +1 东)。</summary>
    public sealed class E5Climb { public MortalUnit U; public float T; public float Sg; }

    public partial class Sim
    {
        /// <summary>皇城凡人军队(没开 / E5Army.On = false 为 null)。表现层 CityCrowd 读它。</summary>
        public Evil5Army Evil5Mortals;

        // 编组号: 攻 0 盾 1 枪 4 都尉/旗手 7 破阵手; 援军 20 盾 21 枪 22 弓 23 都尉/旗手; 守 10 南墙弓 12 器械手 13 校尉/旗手 18 守眼步卒 19 门后骑兵
        // (旧编组 2 弓 3 骑 5 撞车手 6 云梯手 11 墙头刀盾/长枪 14 东西墙弓 15–17 门内预备队 已按双方战术撤掉)
        // 关卡任务 Task: 0 野战 / 1 墙头 / 4 门后待命 / 5 守阵眼 / 6 去马道上墙 / 7 墙头清剿(上了墙的黑甲兵)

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
            // —— 三座阵眼的守眼步卒(盾、枪各半) ——
            for (int i = 0; i < E5Army.EYE_GUARD * 3; i++) { bool sh = (i / 3) % 2 == 0; U(sh ? GuanxingPlan.Role.Shield : GuanxingPlan.Role.Spear, true, sh ? "禁军盾兵" : "禁军枪兵", 0, 0, 0, 0, 18, i, 5); }
            // —— 正阳门后的骑兵(待命, 门破反冲锋) ——
            for (int i = 0; i < E5Army.GATE_CAV; i++) U(GuanxingPlan.Role.Cavalry, true, "禁军骑兵", 0, 0, 0, 0, 19, i, 4);

            // —— 攻城 · 黑甲军(先在外城南门内集结, 开战后开拔去阵眼) ——
            for (int i = 0; i < E5Army.ATK_SHIELDS; i++) U(GuanxingPlan.Role.Shield, false, "黑甲盾兵", 0, 0, 0, N, 0, i, 0);
            for (int i = 0; i < E5Army.ATK_SPEARS; i++) U(GuanxingPlan.Role.Spear, false, "黑甲枪兵", 0, 0, 0, N, 1, i, 0);
            for (int i = 0; i < E5Army.WRECKERS; i++) U(GuanxingPlan.Role.Shield, false, "破阵手", 0, 0, 0, N, 7, i, 0);
            for (int i = 0; i < 4; i++) { var u = U(GuanxingPlan.Role.Officer, false, i < 2 ? "黑甲都尉" : "黑甲旗手", 0, 0, 0, N, 4, i, 0); u.Flag = i >= 2; }
            X.Ram.Pos = new Vec3(0, FloorAt(0, E5Army.RAM_Z), E5Army.RAM_Z); X.Ram.Yaw = N; X.Ram.Done = true;      // 撞车已退役(破门归修士)
            for (int L = 0; L < 2; L++) X.Ladders[L].X = (L == 0 ? -1 : 1) * 26f;      // 云梯已退役(上墙走马道)
            X.Phase = Evil5.Phase; E5ArmyPosts(X, true);
            foreach (var u in M.Units) if (!u.Wall) E5Snap(u);
            X.PostKey = -1;      // 下一帧按阶段 0 重排: 黑甲军开拔去阵眼
            // —— 编制: 十人队一名筑基队正, 每满百人一名结丹百夫长(MortalCadre); 元婴 = 天上那五位, 不另加 ——
            if (E5Army.Squads) { E5Cadre(X, true, u => u.Def, false); E5Cadre(X, false, u => !u.Def, false); }
        }

        void E5Snap(MortalUnit u)
        {
            var A = u.A; A.Pos = u.Post; A.Yaw = u.PostYaw;
            A.Pos.Y = FloorAt(A.Pos.X, A.Pos.Z); A.OnGround = true; A.Vel = Vec3.Zero; u.S.Home = A.Pos; UpdateBoxes(A);
        }

        /// <summary>邪道援军百人队(门破后守够 E5.HOLD_T 秒; Sim.Evil5.Tactics.cs 的 StartRetreat 调用): 在外城南出现, 经正阳门、宫城甬道直奔承天殿。</summary>
        public void Evil5ArmyRein()
        {
            var X = Evil5Mortals; if (X == null || X.Rein.Count > 0) return;
            var M = X.M; const float N = MathF.PI;
            void R(GuanxingPlan.Role r, string name, int g, int i)
            {
                var u = MortalSpawn(M, r, false, Team.Player, name, 0, 0, E5Army.REIN_Z, N);
                u.Group = g; u.Slot = i; u.Task = 0; u.Leash = 25; u.Run = 1; X.Rein.Add(u); X.AtkN++;
            }
            for (int i = 0; i < E5Army.REIN_SHIELDS; i++) R(GuanxingPlan.Role.Shield, "援军盾兵", 20, i);
            for (int i = 0; i < E5Army.REIN_SPEARS; i++) R(GuanxingPlan.Role.Spear, "援军枪兵", 21, i);
            for (int i = 0; i < E5Army.REIN_ARCHERS; i++) R(GuanxingPlan.Role.Archer, "援军弓手", 22, i);
            for (int i = 0; i < 4; i++) { R(GuanxingPlan.Role.Officer, i < 2 ? "援军都尉" : "援军旗手", 23, i); X.Rein[X.Rein.Count - 1].Flag = i >= 2; }
            for (int i = 0; i < X.Rein.Count; i++) { var u = X.Rein[i]; u.Post = RowAt(i, 10, 2.2f, 0, E5Army.REIN_Z, 1.7f); u.PostYaw = N; E5Snap(u); }
            if (E5Army.Squads) E5Cadre(X, false, u => !u.Def && u.Group >= 20, true);
            X.ReinT = Time; X.PostKey = -1;
        }

        /// <summary>一边的带队修士: 普通修士 AI(SiegeRole 0, 不进 Evil5.Attackers/Defenders, 不算攻城修士名额), 由 MortalLeadTick 管回队护队; 援军的百夫长不占 M.Captain, 由 E5ReinLead 护队。</summary>
        void E5Cadre(Evil5Army X, bool def, Func<MortalUnit, bool> pick, bool rein)
        {
            var M = X.M; int n = 0; foreach (var u in M.Units) if (pick(u)) n++;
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
                cap = SpawnSiege(!def, def ? "siege_right_jd" : "siege_evil_jd", def ? "禁军百夫长·青云执事" : rein ? "援军百夫长·雾都结丹" : "黑甲百夫长·雾都结丹", def ? "qingyun" : "wudu", 2, Rng.Int(3), def ? E5.DEF_SKILL : E5.ATK_SKILL, 0, def ? -16 : 156, def ? "linchuan" : "xueying");
            var made = MortalOrganize(M, pick, leaders, rein ? null : cap);
            if (rein) X.ReinCaptain = cap;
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

        /// <summary>
        /// 按阶段排阵位(双方战术): start = 开局集结; 阶段 0 破阵眼; 阶段 1 黑甲军退出墙头射程待命; 阶段 2 门破(骑兵出门反冲锋 → 回门内; 黑甲盾枪进门清场);
        /// 撤离(E.Retreat) —— 正道地面的人退到承天殿前, 黑甲军与援军围殿砸。墙头的、正在上墙的、去马道的(撤离前)不在这里排。
        /// </summary>
        void E5ArmyPosts(Evil5Army X, bool start = false)
        {
            var E = Evil5; int ph = E.Phase; bool ret = E.Retreat, sally = ph >= 2 && Time < X.SallyEndT; const float N = MathF.PI;
            int hallK = 0, defK = 0, coreK = 0, guardK = 0; bool down = E.HallDown;
            foreach (var u in X.M.Units)
            {
                if (u.Wall || u.Busy) continue;
                if (u.Task == 6) { if (!ret) continue; u.Task = 0; }      // 还没上墙的: 撤离时改去围殿
                int i = u.Slot; Vec3 p; float yaw = u.Def ? 0 : N, leash = u.Leash, run = .8f;
                switch (u.Group)
                {
                    // —— 黑甲军 ——
                    case 0:      // 盾
                        float ssp = T.BODY.ShieldRowSp;      // 盾兵横队的间距(盾板之间留多大的缝, Tuning.Bodies.cs)
                        if (start) p = RowAt(i, 11, ssp, 0, 140, 1.6f);
                        else if (ph == 0) { p = EyeRing(i, 11, 9f, .25f, out yaw, true); leash = 22; }
                        else if (ph == 1) { p = RowAt(i, 11, ssp, 0, 84, 1.6f); leash = 6; }
                        else if (!ret) { p = RowAt(i, 11, ssp, 0, -5, -1.7f); leash = 30; run = 1; }
                        else if (down) { p = CoreSpot(guardK++, 9.5f); leash = 10; run = 1; }
                        else { p = new Vec3(((i % 11) - 5) * 4f, 0, CityPlan.HallZ + CityPlan.HallHD + 11f - (i / 11) * 2.2f); leash = 25; run = 1; }
                        break;
                    case 1: case 7: case 21:      // 枪 / 破阵手 / 援军枪
                        bool wr = u.Group == 7;
                        if (u.Group == 21 && down) { p = CoreSpot(coreK, coreK++ < 34 ? 3.4f : 6.6f); leash = 10; run = 1; break; }
                        if (u.Group == 21) { p = hallK < 76 ? HallWreckSpot(hallK++, out yaw) : RowAt(i, 10, 3.6f, 0, CityPlan.HallZ + CityPlan.HallHD + 8f, -1.5f); leash = 10; run = 1; break; }
                        if (start) p = RowAt(i, wr ? 10 : 11, 1.8f, 0, wr ? 152 : 146, 1.6f);
                        else if (ph == 0) { p = wr ? EyeRing(i, 10, CityPlan.EyeW * .5f + 1.1f, 0, out yaw, true) : EyeRing(i, 11, 6.5f, .75f, out yaw, true); if (wr) yaw += N; leash = wr ? 6 : 22; }
                        else if (ph == 1) { p = RowAt(i, wr ? 10 : 11, 2.2f, 0, wr ? 96 : 90, 1.6f); leash = 6; }
                        else if (!ret) { p = wr ? RowAt(i, 10, 2f, 0, 1, -1.5f) : RowAt(i, 11, 2.2f, 0, -11, -1.7f); leash = wr ? 20 : 30; run = 1; }
                        else if (down) { p = CoreSpot(coreK, coreK++ < 34 ? 3.4f : 6.6f); leash = 10; run = 1; }
                        else { p = hallK < 76 ? HallWreckSpot(hallK++, out yaw) : RowAt(i, 10, 3.6f, 0, CityPlan.HallZ + CityPlan.HallHD + 8f, -1.5f); leash = 10; run = 1; }
                        break;
                    case 4: case 23:      // 都尉 / 旗手
                    {
                        float sg = i % 2 == 0 ? -1 : 1;
                        if (u.Group == 23 || ret) { p = new Vec3(sg * (16 + (i / 2) * 2.5f), 0, CityPlan.HallZ + CityPlan.HallHD + 12f); leash = 15; break; }
                        if (start) p = new Vec3(sg * (i < 2 ? 8f : 9.6f), 0, 142.6f);
                        else if (ph == 0) { var e = CityPlan.Eyes[i % 3]; p = new Vec3(e.X + (i < 3 ? 0 : 4), 0, e.Z + 15); leash = 15; }
                        else if (ph == 1) { p = new Vec3(sg * 8, 0, 98); leash = 6; }
                        else { p = new Vec3(sg * 6, 0, 3); leash = 20; }
                        break;
                    }
                    case 20:      // 援军盾: 宫城两侧甬道压上去
                    { float sg = i % 2 == 0 ? -1 : 1; int j = i / 2; p = new Vec3(sg * (17 + (j % 3) * 3), 0, -58 - (j / 3) * 4.5f); leash = 25; run = 1; break; }
                    case 22:      // 援军弓: 甬道后段
                    { float sg = i % 2 == 0 ? -1 : 1; int j = i / 2; p = new Vec3(sg * (18 + (j % 2) * 3), 0, -46 - (j / 2) * 3); leash = 12; run = 1; break; }
                    // —— 禁军 ——
                    case 18:      // 守眼步卒
                        if (ret) { p = down ? CoreDefPost(1000 + defK++) : DefHallSpot(defK++); leash = 14; run = 1; }
                        else if (ph == 0) { p = EyeRing(i, 10, 6f + ((i / 3) % 2) * 2f, .5f, out yaw, true); leash = 22; }      // 守眼步卒也站罩外那半圈, 迎着黑甲军
                        else { p = RowAt(i, 10, 2.4f, 0, 31, 1.6f); yaw = 0; leash = 16; }      // 大阵破: 退到护城河边(墙头弓手掩护)
                        break;
                    case 19:      // 门后骑兵
                        if (ret) { p = down ? CoreDefPost(1000 + defK++) : DefHallSpot(defK++); leash = 14; run = 1; }
                        else if (ph < 2) { p = RowAt(i, 6, 3f, 0, -14, -3.5f); leash = 8; }
                        else if (sally) { p = RowAt(i, 6, 3.5f, 0, 30, 3.5f); leash = 45; run = 1; }      // 门破: 出门反冲锋
                        else { p = RowAt(i, 6, 3f, 0, -18, -3.5f); leash = 30; }
                        break;
                    default: continue;
                }
                u.Post = p; u.PostYaw = yaw; u.Leash = leash; u.Run = run;
            }
            Vec3 EyeRing(int i, int per, float r, float off, out float face, bool outside = false)
            {   // outside: 只排罩外那半圈(薄弱处在罩面上, 黑甲军进不了罩)
                var e = CityPlan.Eyes[i % 3]; int j = i / 3; float a = 6.2832f * (j + off) / per;
                if (outside) { var n = CityPlan.DomeOut(e); a = MathF.Atan2(n.Z, n.X) + MathF.PI * .85f * (((j + off) % per) / per - .5f); }
                float cx = MathF.Cos(a), sz = MathF.Sin(a); face = MathUtil.LookYaw(cx, sz);
                return new Vec3(e.X + cx * r, 0, e.Z + sz * r);
            }
        }

        /// <summary>撤到殿前的禁军站位(贴着殿前檐, 挡在黑甲军和殿之间)。</summary>
        static Vec3 DefHallSpot(int k) => new Vec3(((k % 12) - 5.5f) * 3.6f, 0, CityPlan.HallZ + CityPlan.HallHD + 3.5f + (k / 12) * 2f);

        // ================= 地形判断(给 Sim.Mortal) =================
        /// <summary>城门没破时, 地面上的城内外互相够不着也看不见(墙头上的不算)。</summary>
        bool E5Apart(Vec3 a, Vec3 b)
        {
            var E = Evil5; if (E == null) return false;
            float hy = CityPlan.WallH - 2.5f; if (a.Y > hy || b.Y > hy) return false;
            if (InInner(a) == InInner(b)) return false;
            return E.Door != null && E.Door.State != StructState.Destroyed;
        }

        /// <summary>地面上城内外之间走正阳门洞; 城里进出宫城走两侧甬道(E5PalaceRoute, Sim.Evil5.Tactics.cs)。</summary>
        Vec3 E5Route(Vec3 a, Vec3 b)
        {
            float hy = CityPlan.WallH - 2.5f; if (a.Y > hy || b.Y > hy) return b;
            bool ia = InInner(a), ib = InInner(b); if (ia == ib) return ia ? E5PalaceRoute(a, b) : b;
            float gx = MathUtil.Clamp(a.X, -3, 3);
            if (!ia) return MathF.Abs(a.X) < 4 && a.Z < 19.2f ? new Vec3(gx, 0, -4) : new Vec3(gx * .5f, 0, 18);      // 先到门洞口(z 18), 到了就穿门(旧版判定线 17 与路点 18 对不上, 人会停在门口)
            return MathF.Abs(a.X) < 4 && a.Z > -1.2f ? new Vec3(gx, 0, 20) : new Vec3(gx * .5f, 0, 0);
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
                if (E.Phase == 1) { E5Say("army_wall", false); X.NextVolleyT = Time + .3f; }      // 大阵破: 墙头弓手对外城广场齐射
                if (E.Phase == 2) { X.SallyEndT = Time + E5Army.CAV_SALLY_T; X.ClearT = Time + E5Army.CLEAR_T; }      // 门破: 骑兵出门反冲锋
                X.Phase = E.Phase;
            }
            if (E.Phase == 2 && !X.Cleared && !E.Retreat && E5PlazaClear(X, Time >= X.ClearT)) { X.Cleared = true; E5SendUpWall(X); }
            int key = E.Phase * 16 + (X.Cleared ? 1 : 0) + (E.Retreat ? 2 : 0) + (E.Phase >= 2 && Time >= X.SallyEndT ? 4 : 0) + (X.Rein.Count > 0 ? 8 : 0) + (E.HallDown ? 64 : 0);
            if (key != X.PostKey) { X.PostKey = key; E5ArmyPosts(X); }
            foreach (var u in X.M.Units)      // 被打下墙的: 就地成了地面上的兵
                if (u.Wall && !u.Climbing && !u.A.Dead && u.A.Pos.Y < CityPlan.WallH - 3f) { u.Wall = false; u.X0 = u.Z0 = -1e9f; u.X1 = u.Z1 = 1e9f; u.Post = u.A.Pos; u.Leash = 30; u.Task = 0; }
            MortalStep(X.M, dt);
            E5ReinLead(X);
            E5Volley(X);
            E5ClimbTick(X, dt);
            E5Wreck(X);      // 凡人拆阵眼 / 器械 / 承天殿(Sim.Evil5.Tactics.cs)
            E5CavWatch(X);
        }

        /// <summary>门内广场清完了: 黑甲军进来了(CLEAR_R 内至少 10 人), 守方地面的人一个不剩。</summary>
        bool E5PlazaClear(Evil5Army X, bool late = false)
        {
            int us = 0; var c = InnerPlaza; float r = E5Army.CLEAR_R;
            foreach (var u in X.M.Units)
            {
                var A = u.A; if (A.Dead || A.Gone || u.Wall || A.Pos.Y > CityPlan.WallH - 3f || FlatDist(A.Pos, c) > r || !InInner(A.Pos)) continue;
                if (u.Def) { if (!late) return false; continue; } us++;      // 超过 CLEAR_T 就不等守军死绝, 但自己人得先进门
            }
            return us >= 10;
        }

        /// <summary>马道口(南墙内侧, sg = −1 西 / +1 东)与马道顶。</summary>
        static Vec3 StairFoot(float sg) => new Vec3(sg * 19.2f, 0, CityPlan.InnerS - CityPlan.WallT * .5f - 1.6f);

        /// <summary>清场后: 枪兵与破阵手去马道口, 排队上城墙(墙头杀弓手、拆器械)。</summary>
        void E5SendUpWall(Evil5Army X)
        {
            foreach (var u in X.M.Units)
            {
                if (u.Def || u.Wall || u.Busy || u.A.Dead || u.A.Gone || (u.Group != 1 && u.Group != 7)) continue;
                float sg = u.Slot % 2 == 0 ? -1 : 1;
                u.Task = 6; u.Post = StairFoot(sg); u.PostYaw = sg > 0 ? MathF.PI * .5f : -MathF.PI * .5f; u.Leash = 10; u.Run = 1;
            }
        }

        /// <summary>墙头黑甲兵的岗位: 本侧还立着的器械旁(墙内沿), 都毁了就在本侧墙段中间。</summary>
        Vec3 E5WallPost(float sg, int slot)
        {
            SiegeMachine best = null; float bd = 1e9f;
            foreach (var m in Evil5.Machines)
            {
                if (!m.Alive || m.Kind == 2 || MathF.Abs(m.S.Z - CityPlan.InnerS) > 1 || MathF.Sign(m.S.X) != sg) continue;
                float d = MathF.Abs(m.S.X - sg * 44f) + (slot % 3) * 9f; if (d < bd) { bd = d; best = m; }
            }
            float x = best != null ? best.S.X + ((slot % 5) - 2) * 1.2f : sg * 34f;
            return new Vec3(x, CityPlan.WallH, CityPlan.InnerS - 3.2f);
        }

        void E5ClimbTick(Evil5Army X, float dt)
        {
            if (Evil5.Phase < 2) return;
            float H = CityPlan.WallH;
            // 到了马道口、这一侧马道空着 → 上
            foreach (var u in X.M.Units)
            {
                if (u.Def || u.Task != 6 || u.Busy || u.A.Dead || u.A.Gone || u.RoutT > 0 || u.A.Stagger > 0) continue;
                float sg = u.Post.X < 0 ? -1 : 1; int side = sg < 0 ? 0 : 1;
                if (FlatDist(u.A.Pos, StairFoot(sg)) > 2.4f || Time < X.StairNextT[side]) continue;
                X.StairNextT[side] = Time + E5Army.STAIR_GAP; u.Busy = true; u.Climbing = true; u.S.Act = GxAct.Idle; u.S.Tgt = null;
                X.Climbers.Add(new E5Climb { U = u, Sg = sg });
            }
            // 走马道(位置由这里给: 沿台阶斜着上去)
            for (int i = X.Climbers.Count - 1; i >= 0; i--)
            {
                var c = X.Climbers[i]; var u = c.U; var A = u.A;
                if (A.Dead || A.Gone) { u.Climbing = false; u.Busy = false; X.Climbers.RemoveAt(i); continue; }
                c.T += dt; float k = MathUtil.Clamp(c.T / E5Army.STAIR_T, 0, 1);
                float x0 = c.Sg * 19.6f, x1 = c.Sg * 44.6f, z = StairFoot(c.Sg).Z;
                A.Pos = new Vec3(x0 + (x1 - x0) * k, H * k + .05f, z); A.Vel = Vec3.Zero; A.Vy = 0; A.Kb = Vec3.Zero; A.Fly = true; A.OnGround = false; A.WantLand = false;
                A.Yaw = c.Sg > 0 ? MathF.PI * .5f : -MathF.PI * .5f; UpdateBoxes(A);
                if (k < 1) continue;
                A.Pos = new Vec3(c.Sg * 44.5f, H, CityPlan.InnerS - 2.6f); A.Fly = false; A.OnGround = true; UpdateBoxes(A);
                u.Climbing = false; u.Busy = false; u.Wall = true; u.Task = 7; u.Leash = 50; u.Run = 1;
                u.X0 = c.Sg > 0 ? 14.6f : -54.4f; u.X1 = c.Sg > 0 ? 54.4f : -14.6f; u.Z0 = CityPlan.InnerS - 3.4f; u.Z1 = CityPlan.InnerS + 3.4f;
                u.Post = E5WallPost(c.Sg, u.Slot); u.PostYaw = 0; u.S.Home = u.Post;
                X.Climbed++; X.Climbers.RemoveAt(i);
            }
            // 墙头的黑甲兵: 本侧器械拆完一座就换下一座
            if (X.M.Frame % 30 == 0)
                foreach (var u in X.M.Units) if (!u.Def && u.Wall && u.Task == 7 && !u.A.Dead) u.Post = E5WallPost(u.A.Pos.X < 0 ? -1 : 1, u.Slot);
        }

        /// <summary>大阵破后墙头弓手齐射: 每 VOLLEY_GAP 秒, 手上有黑甲兵目标、正闲着的南墙弓手一齐搭箭。</summary>
        void E5Volley(Evil5Army X)
        {
            if (Evil5.Phase < 1 || Time < X.NextVolleyT) return;
            X.NextVolleyT = Time + E5Army.VOLLEY_GAP; int n = 0;
            foreach (var u in X.M.Units)
            {
                if (!u.Def || u.Group != 10 || !u.Wall || u.A.Dead || u.A.Gone) continue;
                var s = u.S; if (s.Tgt == null || s.Tgt.Dead || u.Why != 1) continue;
                n++; if (s.Act == GxAct.Idle) s.Cd = 0;      // 正在拉弓的照常放; 闲着的一齐搭箭
            }
            if (n >= 3) X.Volleys++;
        }

        /// <summary>统计禁军骑兵冲锋(冲向黑甲兵的): 门破前 / 门破后。</summary>
        void E5CavWatch(Evil5Army X)
        {
            foreach (var u in X.M.Units)
            {
                if (!u.Def || u.Group != 19 || u.A.Dead) continue;
                var s = u.S; if (s.Act != GxAct.Charge || s.ChargeT > 0 || !IsMortalSoldier(s.Tgt)) continue;
                if (Evil5.Phase < 2) X.CavChargesBefore++;
                else { X.CavChargesAfter++; if (X.FirstCavChargeT < 0) X.FirstCavChargeT = Time; }
            }
        }

        /// <summary>援军百夫长护队(不占 M.Captain): 跟着援军的重心。</summary>
        void E5ReinLead(Evil5Army X)
        {
            var C = X.ReinCaptain; if (C == null || C.Dead || C.Gone || C.Ai == null || X.Rein.Count == 0) return;
            Vec3 c = Vec3.Zero; int n = 0; foreach (var u in X.Rein) if (!u.A.Dead && !u.A.Gone) { c += u.A.Pos; n++; }
            if (n == 0) { if (C.Ai.Leader != null && MortalOf(C.Ai.Leader) != null) C.Ai.Leader = null; return; }
            c /= n; MortalGuard(C, c, c, MortalTune.GuardR + 15, MortalTune.CaptainR, X.Rein);
        }
    }
}
