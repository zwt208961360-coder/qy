using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道第五章「皇城」的凡人军队(设计见 Docs/SETTINGS_邪道第五章·皇城.md「三、编制」「四、流程、战术与胜负」, 作战逻辑见 Sim.Mortal.cs, 兵种数值同观星楼 GxTune)。
    // 编制(策划定): 双方各一个百人队 = 十个十人队(各一名筑基队正) + 一名结丹百夫长(MortalCadre / MortalOrganize); 门破后守够 E5.HOLD_T 秒, 邪道另一个百人队援军杀到。
    // 守城 · 禁军(Team.Enemy): 南墙弓手、器械手、校尉旗手(墙头), 三座阵眼的守眼步卒(盾 / 枪), 正阳门后的骑兵。
    // 攻城 · 黑甲军(Team.Player): 盾 / 枪步卒、破阵手(拆阵眼的凡人)、都尉旗手; 骑妖禽的凡人另见 Sim.Evil5.Riders.cs。
    // 阶段: 0 破阵 —— 破阵手围着阵眼砸, 盾枪护在外圈, 守眼步卒迎上来; 1 破门 —— 黑甲军退到墙头弓箭射程外待命(修士轰门), 墙头弓手对外城广场齐射;
    //       2 门破 —— 禁军骑兵出门反冲锋, 门外的黑甲军就地结阵挡骑兵(E5BraceTick: 盾排在前、枪在盾后、弓在阵后, 不追不散), 冲锋结束解阵; 黑甲盾枪冲进门内广场清场, 清完(或满 CLEAR_T 秒)枪兵与破阵手从马道上城墙杀弓手、拆器械;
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
        /// <summary>南墙弓手(门东西各半) / 每座南墙器械旁的器械手 / 每座阵眼的守眼步卒(盾、枪各半) / 正阳门后骑兵。另有校尉 2、旗手 2。共 36 + 12 + 30 + 50 + 4 = 132。
        /// 骑兵 2026-12-06 策划定为 50(原 18): 五个十人队, 各一名筑基队正, 门后列队待命, 门破即冲出。</summary>
        public static int WALL_ARCHERS = 36, CREW_PER = 2, EYE_GUARD = 10, GATE_CAV = 50;
        // —— 守城 · 守门禁军百人队(2026-12-06 策划点名的增兵: 「骑兵冲出去以后一个禁军百人队盾兵枪兵会死命堵住门口」) ——
        /// <summary>盾 / 枪(另有校尉 2、旗手 2; 共 40 + 56 + 4 = 100; 十个十人队各一名筑基队正 + 一名结丹百夫长)。</summary>
        public static int GUARD_SHIELDS = 40, GUARD_SPEARS = 56;
        /// <summary>门破后骑兵先冲出去, 过 GUARD_DELAY 秒守门百人队开上门洞; 前排(盾墙 + 两排枪)离岗不超过 GUARD_LEASH 米(不追击、不后退); 盾枪活着的少于 GUARD_HOLD_MIN 人算人墙被打穿。</summary>
        public static float GUARD_DELAY = 5f, GUARD_LEASH = 1.2f; public static int GUARD_HOLD_MIN = 15;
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
        /// <summary>黑甲军见骑兵出城就地结阵(策划 2026-12-06「黑甲军结阵挡骑兵」): 盾排最多 BRACE_W 面(御街宽 30 米, 21 × ShieldRowSp 1.2 ≈ 24 米), 阵线上的人离岗不超过 BRACE_LEASH 米(不追骑兵)。
        /// 只是站位, 不改任何数值; 骑兵撞阵按身体碰撞(MassCav)与兵器的体照常结算。</summary>
        public static int BRACE_W = 21; public static float BRACE_LEASH = 1.2f;
        /// <summary>开关(false = 回到不结阵、门破就往门洞冲的旧战术; 对照用)。</summary>
        public static bool Brace = true;
        /// <summary>清场: 门内广场 CLEAR_R 米内没有守方地面凡人, 或门破满 CLEAR_T 秒 → 枪兵与破阵手上城墙; 走马道上墙要 STAIR_T 秒, 前后两人隔 STAIR_GAP 秒。</summary>
        public static float CLEAR_R = 30f, CLEAR_T = 30f, STAIR_T = 5f, STAIR_GAP = .7f;
        /// <summary>正道撤离后, 墙头的禁军弓手 / 校尉旗手这么多秒没射出一箭、没出过手 = 墙头没仗可打, 走马道下墙退往殿前(攻方上墙的黑甲兵另按「本侧墙头打完」下墙, 不看时间)。</summary>
        public static float WALL_IDLE_T = 4f;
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
        public int PostKey = -1, JoinsSeen;
        /// <summary>门内广场已清场(枪兵与破阵手上城墙) / 骑兵反冲锋结束的时刻。</summary>
        public bool Cleared; public float ClearT = -99, SallyEndT = -99;
        /// <summary>统计: 齐射次数 / 骑兵冲锋次数(门破前、门破后) / 上了城墙的人 / 凡人砸东西的次数。</summary>
        public int Volleys, CavChargesBefore, CavChargesAfter, Climbed, Wrecks; public float NextVolleyT = 1e9f, FirstCavChargeT = -99;
        /// <summary>正在走马道上城墙的人(进度秒 / 哪一侧)。</summary>
        public readonly List<E5Climb> Climbers = new List<E5Climb>();
        public readonly float[] StairNextT = new float[2];
        /// <summary>南墙西 / 东半边的墙头已经打完(守方墙头的人死光、器械拆光): 那半边上了墙的黑甲兵走马道下墙, 回地面照战术走; 不再往那半边派人上墙。 / 下墙的人数(统计)。</summary>
        public readonly bool[] WallDone = new bool[2]; public int Descended;
        /// <summary>邪道援军百人队: 兵 / 百夫长(百夫长不占 M.Captain, 自己护队)。</summary>
        public readonly List<MortalUnit> Rein = new List<MortalUnit>(); public Actor ReinCaptain; public float ReinT = -99;
        /// <summary>守门禁军百人队(编组 24 盾 / 25 枪 / 26 校尉旗手) / 百夫长(不占 M.Captain, 自己护队) / 已开上门洞 / 人墙还立着 / 被打穿的时刻 / 前排补位次数。</summary>
        public readonly List<MortalUnit> Guard = new List<MortalUnit>(); public Actor GuardCaptain; public bool GuardUp, Held; public float GuardBrokeT = -99; public int GuardFills;
        /// <summary>门洞前排: [0..8] 盾墙, [9..24] 盾后两排枪(对着盾缝); 死一个就从后排挑最近的同兵种补上。</summary>
        public readonly MortalUnit[] GateFront = new MortalUnit[Sim.GateFrontN];
        /// <summary>黑甲军结阵挡骑兵: 正在结阵 / 结阵、解阵的时刻 / 盾排中点 / 阵的朝向(水平单位向量, 指向骑兵来处) / 盾排位数。</summary>
        public bool Braced; public float BraceT = -99, BraceEndT = -99; public Vec3 BraceC, BraceF; public int BraceN;
        /// <summary>阵里的岗位(盾排 / 枪排 / 后备 / 都尉旗手); 盾排、枪排死一个从后备挑最近的同兵种补上。</summary>
        public readonly List<E5BraceSlot> Brace = new List<E5BraceSlot>();
        /// <summary>统计: 结阵时阵里的人数 / 补位次数。</summary>
        public int BraceMen, BraceFills;
        /// <summary>凡人溃散(下标 0 攻 / 1 守, 同 MortalArmy.Captain; 敌我同一套, E5MortalRoutTick): 正在溃散 / 溃散的时刻 / 上次集结时的人数(再溃散的线 = min(ROUT_M, 它的一半)) / 溃散次数 / 集结次数。</summary>
        public readonly bool[] Routed = new bool[2]; public readonly float[] RoutAt = { -99, -99 }; public readonly int[] RallyN = { int.MaxValue, int.MaxValue }, Routs = new int[2], Rallies = new int[2];
    }

    /// <summary>黑甲军阵里的一个岗位: 位置 / 种类(0 盾排 · 1 枪排 · 2 后备 · 3 都尉旗手) / 站在这儿的人。</summary>
    public sealed class E5BraceSlot { public Vec3 P; public int Kind; public MortalUnit U; }

    /// <summary>走马道上墙的人: 进度(秒) / 南墙哪一侧(−1 西 / +1 东)。</summary>
    public sealed class E5Climb { public MortalUnit U; public float T; public float Sg; public bool Down; }

    public partial class Sim
    {
        /// <summary>皇城凡人军队(没开 / E5Army.On = false 为 null)。表现层 CityCrowd 读它。</summary>
        public Evil5Army Evil5Mortals;

        // 编组号: 攻 0 盾 1 枪 4 都尉/旗手 7 破阵手; 援军 20 盾 21 枪 22 弓 23 都尉/旗手; 守 10 南墙弓 12 器械手 13 校尉/旗手 18 守眼步卒 19 门后骑兵
        // (旧编组 2 弓 3 骑 5 撞车手 6 云梯手 11 墙头刀盾/长枪 14 东西墙弓 15–17 门内预备队 已按双方战术撤掉)
        // 关卡任务 Task: 0 野战 / 1 墙头 / 4 门后待命 / 5 守阵眼 / 6 去马道上墙 / 7 墙头清剿(上了墙的黑甲兵) / 8 本侧墙头打完了, 走去马道顶下墙

        // ================= 开局 =================
        void Evil5ArmyStart()
        {
            MortalReset(); Evil5Mortals = null;
            if (!E5Army.On || Evil5 == null) return;
            var X = Evil5Mortals = new Evil5Army(); var M = X.M;
            M.Apart = E5Apart; M.Route = E5Route; M.Danger = E5Danger;
            M.Rear = u => u.Group >= 24 ? u.Post : u.A.Pos + new Vec3(((u.Slot % 5) - 2) * 3f, 0, u.Def ? -12f : 12f);      // 什长阵亡: 攻方往城外退, 守方往城里退(墙头的被 KeepIn 夹在墙上); 守门的不退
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
            // —— 守门禁军百人队(门后两侧待命; 骑兵冲出去后开上门洞死守) ——
            for (int i = 0; i < E5Army.GUARD_SHIELDS; i++) X.Guard.Add(U(GuanxingPlan.Role.Shield, true, "守门盾兵", 0, 0, 0, 0, 24, i, 4));
            for (int i = 0; i < E5Army.GUARD_SPEARS; i++) X.Guard.Add(U(GuanxingPlan.Role.Spear, true, "守门枪兵", 0, 0, 0, 0, 25, i, 4));
            for (int i = 0; i < 4; i++) { var u = U(GuanxingPlan.Role.Officer, true, i < 2 ? "守门校尉" : "守门旗手", 0, 0, 0, 0, 26, i, 4); u.Flag = i >= 2; X.Guard.Add(u); }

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
            if (E5Army.Squads)
            {   // 守城禁军: 墙头 + 守薄弱处(8 队)与门后骑兵(5 队)合一个百夫长(132 人); 守门百人队自成一队(10 队 + 自己的百夫长)
                int main = 0; foreach (var u in M.Units) if (u.Def && u.Group <= 19) main++;
                E5Cadre(X, true, u => u.Def && u.Group < 19, false, main);
                E5Cadre(X, true, u => u.Def && u.Group == 19, false, 0);
                E5Cadre(X, true, u => u.Def && u.Group >= 24, false, -1, true);
                E5Cadre(X, false, u => !u.Def, false);
                // 编好队再排一次开局阵位(守眼步卒按队分到各座薄弱处), 队正重新落在本队上空
                E5ArmyPosts(X, true); foreach (var u in M.Units) if (!u.Wall) E5Snap(u);
                foreach (var sq in M.Squads) { var L = sq.Leader; if (L == null) continue; var c = sq.Center; float lz = c.Z + (sq.Def ? -2 : 2); E5Airborne(L, c.X + 1.5f, FloorAt(c.X + 1.5f, lz), lz); }
                X.PostKey = -1;
            }
        }

        void E5Snap(MortalUnit u)
        {
            var A = u.A; A.Pos = u.Post; A.Yaw = u.PostYaw;
            A.Pos.Y = FloorAt(A.Pos.X, A.Pos.Z); A.OnGround = true; A.Vel = Vec3.Zero; u.S.Home = A.Pos; UpdateBoxes(A);
        }

        /// <summary>邪道援军百人队(正阳门一破就派出, Sim.Evil5.Tactics.cs 的 E5ReinAtGate 调用; StartRetreat 兜底): 在外城南出现, 经正阳门、宫城甬道直奔承天殿。</summary>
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
        /// <param name="capN">按多少人算百夫长(−1 = 按挑中的人数; 例如墙头和骑兵分开编队、合一个百夫长)。</param>
        /// <param name="ownCap">百夫长自己护本队(守门百人队), 不占 M.Captain。</param>
        void E5Cadre(Evil5Army X, bool def, Func<MortalUnit, bool> pick, bool rein, int capN = -1, bool ownCap = false)
        {
            var M = X.M; int n = 0; foreach (var u in M.Units) if (pick(u)) n++;
            MortalCadre(n, out int zj, out int jd, out _);
            if (capN >= 0) jd = capN / MortalTune.CaptainPer;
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
                cap = SpawnSiege(!def, def ? "siege_right_jd" : "siege_evil_jd", def ? (ownCap ? "守门百夫长·青云执事" : "禁军百夫长·青云执事") : rein ? "援军百夫长·雾都结丹" : "黑甲百夫长·雾都结丹", def ? "qingyun" : "wudu", 2, Rng.Int(3), def ? E5.DEF_SKILL : E5.ATK_SKILL, 0, def ? -16 : 156, def ? "linchuan" : "xueying");
            var made = MortalOrganize(M, pick, leaders, rein || ownCap ? null : cap);
            if (rein) X.ReinCaptain = cap;
            if (ownCap) X.GuardCaptain = cap;
            foreach (var sq in made)
            {   // 带队修士在本队上空(飞着入场)
                var L = sq.Leader; if (L == null) continue; var c = sq.Center; float lz = c.Z + (def ? -2 : 2);
                E5Airborne(L, c.X + 1.5f, FloorAt(c.X + 1.5f, lz), lz);
            }
            if (cap != null) { var c = Vec3.Zero; int k = 0; foreach (var sq in made) { c += sq.Center; k++; } if (k > 0) c /= k; float cz = c.Z + (def ? -4 : 4); E5Airborne(cap, c.X, FloorAt(c.X, cz), cz); }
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
            bool press = ph == 2 && !ret && X.Held && X.GuardUp;      // 守门百人队堵着门洞: 黑甲盾枪顶上去
            // 阶段 0 去薄弱处: 一个十人队整队去同一座(按队号轮流分到三座), 不把一队人拆到三处 —— 队正跟着本队(MortalTune.LeadR)才跟得住
            var eyeN = new int[4, 3]; var eyeK = new int[4, 3];
            static int EyeG(int g) => g == 0 ? 0 : g == 1 ? 1 : g == 7 ? 2 : g == 18 ? 3 : -1;
            static int SqEye(MortalUnit u) => u.Squad != null ? u.Squad.Id % 3 : u.Slot % 3;
            if (ph == 0 && !start) foreach (var u in X.M.Units) { int g = EyeG(u.Group); if (g >= 0 && !u.Wall && !u.Busy) eyeN[g, SqEye(u)]++; }
            int EyeSlot(MortalUnit u, ref int per) { int g = EyeG(u.Group), e = SqEye(u); per = Math.Max(per, eyeN[g, e]); return e + 3 * eyeK[g, e]++; }
            foreach (var u in X.M.Units)
            {
                if (u.Wall || u.Busy) continue;
                if (X.Braced && u.Task == 10) continue;      // 结阵挡骑兵中: 岗位由 E5BraceTick 管
                int i = u.Slot; Vec3 p; float yaw = u.Def ? 0 : N, leash = u.Leash, run = .8f;
                if (X.Routed[u.Def ? 1 : 0])
                {   // 这一边的凡人溃散了(不判负): 撤到安全处 —— 黑甲军退回外城待命线(墙头弓手射程外), 禁军退到承天殿前(殿塌了退到核心旁); 不追人
                    if (u.Task == 6) u.Task = 0;
                    if (u.Def) p = down ? CoreDefPost(1000 + defK++) : DefHallSpot(defK++);
                    else p = RowAt(hallK++, 10, 2.4f, 0, 90, 1.8f);
                    u.Post = p; u.PostYaw = yaw; u.Leash = 4f; u.Run = 1; continue;
                }
                if (u.Task == 6) { if (!ret) continue; u.Task = 0; }      // 还没上墙的: 撤离时改去围殿
                if (press && !u.Def && u.Group <= 7 && !X.Cleared)
                {   // 盾兵贴着人墙排成横队(门洞宽 10 米), 枪兵跟在盾后往缝里捅, 破阵手与都尉在桥头等
                    if (u.Group == 0) { p = RowAt(i, 9, T.BODY.ShieldRowSp, 0, 9.9f, 1.5f); leash = 30; run = 1; }
                    else if (u.Group == 1) { p = RowAt(i, 9, 1.1f, 0, 16.5f, 1.5f); leash = 30; run = 1; }
                    else if (u.Group == 7) { p = RowAt(i, 10, 2f, 0, 25f, 1.5f); leash = 12; }
                    else { p = new Vec3((i % 2 == 0 ? -1 : 1) * (6 + i), 0, 23f); leash = 10; }
                    u.Post = p; u.PostYaw = N; u.Leash = leash; u.Run = run; continue;
                }
                switch (u.Group)
                {
                    // —— 黑甲军 ——
                    case 0:      // 盾
                        float ssp = T.BODY.ShieldRowSp;      // 盾兵横队的间距(盾板之间留多大的缝, Tuning.Bodies.cs)
                        if (start) p = RowAt(i, 11, ssp, 0, 140, 1.6f);
                        else if (ph == 0) { int per = 11, k = EyeSlot(u, ref per); p = EyeRing(k, per, 9f, .25f, out yaw, true); leash = 22; }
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
                        else if (ph == 0) { int per = wr ? 10 : 11, k = EyeSlot(u, ref per); p = wr ? EyeRing(k, per, CityPlan.EyeW * .5f + 1.1f, 0, out yaw, true) : EyeRing(k, per, 6.5f, .75f, out yaw, true); if (wr) yaw += N; leash = wr ? 6 : 22; }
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
                    case 10: case 13:      // 墙头弓手 / 校尉旗手: 平时在墙上(上面 u.Wall 已跳过); 正道撤离后没仗可打、走马道下了墙的, 同地面禁军退到殿前
                        if (!ret) continue;
                        p = down ? CoreDefPost(1000 + defK++) : DefHallSpot(defK++); leash = 14; run = 1; break;
                    case 18:      // 守眼步卒
                        if (ret) { p = down ? CoreDefPost(1000 + defK++) : DefHallSpot(defK++); leash = 14; run = 1; }
                        else if (ph == 0) { int per = 10, k = EyeSlot(u, ref per); p = EyeRing(k, per, 6f + ((k / 3) % 2) * 2f, .5f, out yaw, true); leash = 22; }      // 守眼步卒也站罩外那半圈, 迎着黑甲军
                        else { p = RowAt(i, 10, 2.4f, 0, 31, 1.6f); yaw = 0; leash = 16; }      // 大阵破: 退到护城河边(墙头弓手掩护)
                        break;
                    case 19:      // 门后骑兵
                        if (ret) { p = down ? CoreDefPost(1000 + defK++) : DefHallSpot(defK++); leash = 14; run = 1; }
                        else if (ph < 2) { p = RowAt(i, 10, 2.6f, 0, -12, -3.5f); leash = 8; }      // 门后五个十人队, 一队一排
                        else if (sally) { p = RowAt(i, 10, 3.5f, 0, 30, 3.5f); leash = 45; run = 1; }      // 门破: 出门反冲锋
                        else { p = RowAt(i, 10, 3.2f, 0, 34, 3f); leash = 35; }      // 冲完: 门洞已被守门百人队堵上, 留在门外接着打
                        break;
                    case 24: case 25: case 26:      // 守门百人队: 门破前在门后两侧待命; 开上门洞后由 E5GuardTick 排前排 / 后备
                    {
                        if (ret) { p = down ? CoreDefPost(1000 + defK++) : GuardHallSpot(X.Guard.IndexOf(u)); leash = 14; run = 1; break; }      // 撤: 守殿的两侧(殿前已站满原来的禁军)
                        if (X.GuardUp) continue;
                        int k = X.Guard.IndexOf(u); float sg = k % 2 == 0 ? -1 : 1; int j = k / 2;
                        p = new Vec3(sg * (14 + (j % 7) * 1.5f), 0, -4 - (j / 7) * 1.6f); leash = 6;
                        break;
                    }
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
        /// <summary>守门百人队撤回承天殿后的位置: 殿的东西两侧, 每侧五列。</summary>
        static Vec3 GuardHallSpot(int k) { float sg = k % 2 == 0 ? -1 : 1; int j = Math.Max(0, k) / 2; return new Vec3(sg * (CityPlan.HallHW + 3f + (j % 5) * 1.8f), 0, CityPlan.HallZ - CityPlan.HallHD + 1f + (j / 5) * 2.3f); }
        static Vec3 DefHallSpot(int k) => new Vec3(((k % 12) - 5.5f) * 3.6f, 0, CityPlan.HallZ + CityPlan.HallHD + 3.5f + (k / 12) * 2f);

        // ================= 地形判断(给 Sim.Mortal) =================
        /// <summary>城门没破时, 地面上的城内外互相够不着也看不见(墙头上的不算)。</summary>
        bool E5Apart(Vec3 a, Vec3 b)
        {
            var E = Evil5; if (E == null) return false;
            float hy = CityPlan.WallH - 2.5f; if (a.Y > hy || b.Y > hy) return false;
            if (InInner(a) == InInner(b)) return false;
            return E.Door != null && E.Door.State != StructState.Destroyed && Evil5Breaches == 0;      // 城墙打穿了一段: 内外连通(Sim.Evil5.Walls.cs)
        }

        /// <summary>地面上城内外之间走正阳门洞; 城里进出宫城走两侧甬道(E5PalaceRoute, Sim.Evil5.Tactics.cs)。</summary>
        Vec3 E5Route(Vec3 a, Vec3 b)
        {
            float hy = CityPlan.WallH - 2.5f; if (a.Y > hy || b.Y > hy) return b;
            bool ia = InInner(a), ib = InInner(b); if (ia == ib) return ia ? E5PalaceRoute(a, b) : b;
            if (E5BreachRoute(a, b, ia, ib, out var wp)) return wp;      // 城墙打穿的缺口(Sim.Evil5.Walls.cs)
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
            E5MortalRoutTick(X);      // 凡人溃散(不判负): 退到安全处, 过 RALLY_T 秒或援军到了再杀回去
            E5GuardTick(X);      // 守门百人队: 开上门洞 / 前排补位 / 人墙还立不立着
            E5BraceTick(X);      // 黑甲军见骑兵出城就地结阵, 骑兵冲锋结束后解阵
            if (E.Phase == 2 && !X.Cleared && !E.Retreat && E5PlazaClear(X, Time >= X.ClearT)) { X.Cleared = true; E5SendUpWall(X); }
            if (X.M.Joins != X.JoinsSeen) { X.JoinsSeen = X.M.Joins; X.PostKey = -1; }      // 有人并队: 按当时的战术重排一次(否则并进来的兵守着并队那一刻的队伍重心, 例如溃散集结后还站在外城待命线)
            if (E.Retreat && X.M.Frame % 30 == 0)
                foreach (var u in X.M.Units)      // 撤离后什长阵亡、并入邻队的禁军: 并队时岗位被改成那一队当时的重心(半路上), 重排一次回到殿前 / 核心的岗位
                    if (u.Def && !u.Wall && !u.Busy && !u.A.Dead && u.RoutT <= 0 && u.Post.Z > -80f && u.Group != 10 && u.Group != 12 && u.Group != 13) { X.PostKey = -1; break; }
            int key = E.Phase * 16 + (X.Cleared ? 1 : 0) + (E.Retreat ? 2 : 0) + (E.Phase >= 2 && Time >= X.SallyEndT ? 4 : 0) + (X.Rein.Count > 0 ? 8 : 0) + (E.HallDown ? 64 : 0) + (X.GuardUp ? 128 : 0) + (X.Held ? 256 : 0) + (X.Braced ? 512 : 0) + (X.Routed[0] ? 1024 : 0) + (X.Routed[1] ? 2048 : 0);
            if (key != X.PostKey) { X.PostKey = key; E5ArmyPosts(X); }
            foreach (var u in X.M.Units)      // 被打下墙的: 就地成了地面上的兵
                if (u.Wall && !u.Climbing && !u.A.Dead && u.A.Pos.Y < CityPlan.WallH - 3f) { u.Wall = false; u.X0 = u.Z0 = -1e9f; u.X1 = u.Z1 = 1e9f; u.Post = u.A.Pos; u.Leash = 30; u.Task = 0; }
            if (!E.Retreat) foreach (var u in X.Guard) u.RoutT = 0;      // 守门的死守: 队正战死也不散
            if (X.Braced) foreach (var b in X.Brace) if (b.U != null) b.U.RoutT = 0;      // 结着阵: 队正战死也不散(同守门的)
            MortalStep(X.M, dt);
            E5ReinLead(X, dt);
            E5CaptainLead(X.GuardCaptain, X.Guard, dt);
            E5Volley(X);
            E5ClimbTick(X, dt);
            E5Wreck(X);      // 凡人拆阵眼 / 器械 / 承天殿(Sim.Evil5.Tactics.cs)
            E5CavWatch(X);
        }

        /// <summary>门内广场清完了: 守门的人墙已被打穿(X.Held = false), 黑甲军进来了(CLEAR_R 内至少 10 人), 守方地面的人一个不剩(人墙打穿后满 CLEAR_T / 2 秒就不等死绝)。</summary>
        bool E5PlazaClear(Evil5Army X, bool late = false)
        {
            if (X.Held) return false;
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
                if (X.WallDone[sg < 0 ? 0 : 1]) sg = -sg;      // 这半边的墙头已经打完: 去另一半边
                if (X.WallDone[sg < 0 ? 0 : 1]) continue;      // 两半边都打完了: 不上墙, 照地面战术走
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

        /// <summary>马道顶(墙头上, 上墙的人到这里、下墙的人从这里走)。</summary>
        static Vec3 E5WallTop(float sg) => new Vec3(sg * 44.5f, CityPlan.WallH, CityPlan.InnerS - 2.6f);

        /// <summary>南墙这半边(sg)的墙头打完了: 守方站在这半边墙头的人(弓手、器械手、校尉旗手)都死了, 这半边的器械(法炮在城楼上, 不算)也都拆了。</summary>
        bool E5WallSideDone(Evil5Army X, float sg)
        {
            foreach (var m in Evil5.Machines) if (m.Alive && m.Kind != 2 && MathF.Abs(m.S.Z - CityPlan.InnerS) <= 1 && MathF.Sign(m.S.X) == sg && MathF.Abs(m.S.X) > 14.6f) return false;
            foreach (var u in X.M.Units)
            {
                if (!u.Def || !u.Wall || u.A.Dead || u.A.Gone) continue;
                var p = u.A.Pos; if (MathF.Sign(p.X) == sg && MathF.Abs(p.X) > 14.6f && MathF.Abs(p.Z - CityPlan.InnerS) < CityPlan.WallT * .5f + 1f) return false;
            }
            return true;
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
                if (c.Down)
                {   // 下墙: 沿马道从墙头斜着走下来(同上墙, 倒过来)
                    A.Pos = new Vec3(x1 + (x0 - x1) * k, H * (1 - k) + .05f, z); A.Vel = Vec3.Zero; A.Vy = 0; A.Kb = Vec3.Zero; A.Fly = true; A.OnGround = false; A.WantLand = false;
                    A.Yaw = c.Sg > 0 ? -MathF.PI * .5f : MathF.PI * .5f; UpdateBoxes(A);
                    if (k < 1) continue;
                    var foot = StairFoot(c.Sg); A.Pos = new Vec3(foot.X, FloorAt(foot.X, foot.Z), foot.Z); A.Fly = false; A.OnGround = true; UpdateBoxes(A);
                    u.Climbing = false; u.Busy = false; u.Wall = false; u.Task = 0; u.X0 = u.Z0 = -1e9f; u.X1 = u.Z1 = 1e9f; u.Post = A.Pos; u.Leash = 30; u.S.Home = A.Pos;
                    X.Descended++; X.PostKey = -1; X.Climbers.RemoveAt(i);      // 回到地面: 按当时的战术重排岗位(门内清场 / 围殿砸 / 护核心)
                    continue;
                }
                A.Pos = new Vec3(x0 + (x1 - x0) * k, H * k + .05f, z); A.Vel = Vec3.Zero; A.Vy = 0; A.Kb = Vec3.Zero; A.Fly = true; A.OnGround = false; A.WantLand = false;
                A.Yaw = c.Sg > 0 ? MathF.PI * .5f : -MathF.PI * .5f; UpdateBoxes(A);
                if (k < 1) continue;
                A.Pos = new Vec3(c.Sg * 44.5f, H, CityPlan.InnerS - 2.6f); A.Fly = false; A.OnGround = true; UpdateBoxes(A);
                u.Climbing = false; u.Busy = false; u.Wall = true; u.Task = 7; u.Leash = 50; u.Run = 1;
                u.X0 = c.Sg > 0 ? 14.6f : -54.4f; u.X1 = c.Sg > 0 ? 54.4f : -14.6f; u.Z0 = CityPlan.InnerS - 3.4f; u.Z1 = CityPlan.InnerS + 3.4f;
                u.Post = E5WallPost(c.Sg, u.Slot); u.PostYaw = 0; u.S.Home = u.Post;
                X.Climbed++; X.Climbers.RemoveAt(i);
            }
            // 墙头的黑甲兵: 本侧器械拆完一座就换下一座; 本侧墙头打完了(守方墙头的人死光、器械拆光)就走回马道口下墙
            if (X.M.Frame % 30 == 0)
            {
                for (int side = 0; side < 2; side++) if (!X.WallDone[side] && X.Climbed > 0 && E5WallSideDone(X, side == 0 ? -1 : 1)) X.WallDone[side] = true;
                foreach (var u in X.M.Units)
                {
                    if (u.Def && u.Wall && u.Task != 8 && !u.Busy && !u.A.Dead && Evil5.Retreat && (u.Group == 10 || u.Group == 13) && u.RoutT <= 0 && Time - MathF.Max(u.S.ShotT, u.S.StrikeT) > E5Army.WALL_IDLE_T && MathF.Abs(u.A.Pos.Z - CityPlan.InnerS) < CityPlan.WallT && (u.X0 <= -44.5f || u.X1 >= 44.5f))      // 城楼上的(活动范围够不着马道)不下
                    {   // 守方一样: 正道撤离后(地面的人都退往承天殿), 墙头弓手 / 校尉旗手 WALL_IDLE_T 秒没射出一箭、没出过手(底下没有够得着的人)就走马道下墙, 跟着退到殿前(器械手守着器械不走)
                        float dsg = u.X0 + u.X1 < 0 ? -1 : 1; u.Task = 8; u.Post = E5WallTop(dsg); u.PostYaw = dsg > 0 ? -MathF.PI * .5f : MathF.PI * .5f; u.S.Home = u.Post; u.Leash = 60;      // 本侧那条马道(活动范围在哪半边墙就走哪边)
                        continue;
                    }
                    if (u.Def || !u.Wall || u.Task != 7 || u.A.Dead) continue;
                    float sg = u.A.Pos.X < 0 ? -1 : 1;
                    if (X.WallDone[sg < 0 ? 0 : 1]) { u.Task = 8; u.Post = E5WallTop(sg); u.PostYaw = sg > 0 ? -MathF.PI * .5f : MathF.PI * .5f; u.S.Home = u.Post; u.Leash = 50; }
                    else u.Post = E5WallPost(sg, u.Slot);
                }
            }
            // 走到马道顶、这一侧马道空着 → 下(Task 8 = 下墙途中)
            foreach (var u in X.M.Units)
            {
                if (u.Task != 8 || !u.Wall || u.Busy || u.A.Dead || u.A.Gone || u.A.Stagger > 0) continue;
                float sg = u.Post.X < 0 ? -1 : 1; int side = sg < 0 ? 0 : 1;
                if (FlatDist(u.A.Pos, E5WallTop(sg)) > 2.4f || Time < X.StairNextT[side]) continue;
                X.StairNextT[side] = Time + E5Army.STAIR_GAP; u.Busy = true; u.Climbing = true; u.S.Act = GxAct.Idle; u.S.Tgt = null;
                X.Climbers.Add(new E5Climb { U = u, Sg = sg, Down = true });
            }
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
        void E5ReinLead(Evil5Army X, float dt) => E5CaptainLead(X.ReinCaptain, X.Rein, dt);

        /// <summary>自己护队的百夫长(援军 / 守门百人队; 不占 M.Captain): 跟着本队人最密的那一团(MortalGuard, 同什长一套)。</summary>
        void E5CaptainLead(Actor C, List<MortalUnit> men, float dt)
        {
            if (C == null || C.Dead || C.Gone || C.Ai == null || men.Count == 0) return;
            int n = 0; foreach (var u in men) if (!u.A.Dead && !u.A.Gone) n++;
            if (n == 0) { if (C.Ai.Leader != null && MortalOf(C.Ai.Leader) != null) C.Ai.Leader = null; C.Ai.TetherT = 0; return; }
            MortalGuard(C, null, MortalTune.GuardR + 15, MortalTune.CaptainR, men, dt, Evil5Mortals?.M.Route);
        }

        // ================= 守门禁军百人队(策划 2026-12-06) =================
        /// <summary>门洞前排的位数: 盾墙 9 + 盾后两排枪各 8(对着盾缝)。</summary>
        public const int GateFrontN = 25;

        /// <summary>前排第 k 位(门洞宽 10 米, 门扇在 z 10; 盾墙在门扇线里侧 z 8.2, 枪在 6.8 / 5.4)。盾间距读 T.BODY.ShieldRowSp。</summary>
        Vec3 GateFrontPos(int k)
        {
            float sp = T.BODY.ShieldRowSp;
            if (k < 9) return new Vec3(MathUtil.Clamp((k - 4) * sp, -4.3f, 4.3f), 0, 8.2f);
            int j = k - 9, row = j / 8, col = j % 8;
            return new Vec3(MathUtil.Clamp((col - 3.5f) * sp, -4.3f, 4.3f), 0, 6.8f - row * 1.4f);
        }

        /// <summary>
        /// 每帧: 门破后过 GUARD_DELAY 秒(骑兵已冲出去), 守门百人队开上门洞 —— 盾在前排成盾墙、枪在后从盾缝里刺, 其余在门内广场排成后备; 前排不追击、不后退(GUARD_LEASH),
        /// 死一个就从后备里挑最近的同兵种补上(盾没了用枪顶)。盾枪活着的少于 GUARD_HOLD_MIN 人 = 人墙被打穿(X.Held = false), 门内清场才开始算。撤离令下来后随全军退往承天殿。
        /// </summary>
        void E5GuardTick(Evil5Army X)
        {
            var E = Evil5; if (X.Guard.Count == 0) { X.Held = false; return; }
            int alive = 0; foreach (var u in X.Guard) if (u.Group != 26 && !u.A.Dead && !u.A.Gone) alive++;
            bool held = !E.Retreat && E.Phase <= 2 && alive >= E5Army.GUARD_HOLD_MIN;
            if (X.Held && !held && E.Phase == 2 && !E.Retreat) { X.GuardBrokeT = Time; X.ClearT = MathF.Max(X.ClearT, Time + E5Army.CLEAR_T * .5f); E5Hint("守门的禁军被打穿了", 3f); }
            X.Held = held;
            if (E.Phase != 2 || E.Retreat || X.Routed[1]) return;      // 禁军溃散时不补门洞(人都退去殿前了; 集结后 E5MortalRoutTick 重开门洞)
            if (!X.GuardUp)
            {
                if (Time < E.GateOpenT + E5Army.GUARD_DELAY) return;
                X.GuardUp = true; E5GuardForm(X); return;
            }
            if (X.M.Frame % 6 != 0) return;
            for (int k = 0; k < GateFrontN; k++)
            {
                var h = X.GateFront[k]; if (h != null && !h.A.Dead && !h.A.Gone) continue;
                var pos = GateFrontPos(k); int want = k < 9 ? 24 : 25; MortalUnit best = null; float bd = 1e9f;
                foreach (var u in X.Guard)
                {
                    if (u.Task != 9 || u.A.Dead || u.A.Gone || u.Group == 26) continue;
                    float d = FlatDist(u.A.Pos, pos) + (u.Group == want ? 0 : 50);
                    if (d < bd) { bd = d; best = u; }
                }
                X.GateFront[k] = best; if (best == null) continue;
                E5GuardTake(best, k); X.GuardFills++;
            }
        }

        void E5GuardTake(MortalUnit u, int k) { u.Task = 8; u.Post = GateFrontPos(k); u.PostYaw = 0; u.Leash = E5Army.GUARD_LEASH; u.Run = 1; u.Near = .5f; }

        /// <summary>开上门洞: 盾按序号填盾墙(不够用枪), 枪填盾后两排, 其余在门洞后的广场排成后备(每排 9 人, 盾在前、枪在后, 校尉旗手最后)。</summary>
        void E5GuardForm(Evil5Army X)
        {
            var sh = new List<MortalUnit>(); var sp = new List<MortalUnit>(); var of = new List<MortalUnit>();
            foreach (var u in X.Guard) { if (u.A.Dead || u.A.Gone) continue; (u.Group == 24 ? sh : u.Group == 25 ? sp : of).Add(u); }
            Array.Clear(X.GateFront, 0, X.GateFront.Length);
            for (int k = 0; k < GateFrontN; k++)
            {
                var src = k < 9 ? (sh.Count > 0 ? sh : sp) : (sp.Count > 0 ? sp : sh); if (src.Count == 0) break;
                var u = src[0]; src.RemoveAt(0); X.GateFront[k] = u; E5GuardTake(u, k);
            }
            var rest = new List<MortalUnit>(sh); rest.AddRange(sp); rest.AddRange(of);
            for (int i = 0; i < rest.Count; i++)
            {
                var u = rest[i]; u.Task = 9; u.Post = new Vec3(((i % 9) - 4) * 1.1f, 0, 3.6f - (i / 9) * 1.4f); u.PostYaw = 0; u.Leash = 3f; u.Run = 1; u.Near = .8f;
            }
        }

        /// <summary>攻城修士(SiegeSteer): 人墙还立着时在门外压制 —— 站位在护城河桥头一带(z 24~33), 朝门洞里的人墙出手。返回 false = 不用压制。</summary>
        bool E5GuardPress(Actor A, ref Vec3 post, ref Vec3 obj)
        {
            var X = Evil5Mortals; if (X == null || !X.Held || !X.GuardUp) return false;
            float sg = A.Id % 2 == 0 ? -1 : 1;
            post = new Vec3(sg * (3 + (A.Id % 5) * 3f), 0, 24 + (A.Id % 4) * 3f); obj = new Vec3(0, 0, CityPlan.InnerS);
            return true;
        }

        /// <summary>压制人墙的出手点: 按 Id 轮到前排还活着的一人(没有就后备里的)。</summary>
        bool E5GuardAim(Actor A, out Vec3 aim)
        {
            aim = Vec3.Zero; var X = Evil5Mortals; if (X == null || !X.Held || !X.GuardUp) return false;
            int k0 = A.Id % GateFrontN;
            for (int j = 0; j < GateFrontN; j++) { var h = X.GateFront[(k0 + j) % GateFrontN]; if (h != null && !h.A.Dead && !h.A.Gone) { aim = h.A.Chest; return true; } }
            foreach (var u in X.Guard) if (!u.A.Dead && !u.A.Gone) { aim = u.A.Chest; return true; }
            return false;
        }

        // ================= 凡人溃散与重新集结(策划 2026-12-06: 「凡人溃散不判定失败, 只是凡人溃散。有支援前来或者一段时间后凡人会继续往回杀。」) =================
        /// <summary>
        /// 每帧, 两边同一套: 一边活着的凡人(含墙头、援军)少于 ROUT_M(集结过一次后改为 min(ROUT_M, 集结时人数的一半)) → 这边凡人溃散: 地面的人撤到安全处(E5ArmyPosts), 墙头的留在墙上; 不判负。
        /// 过 E5.RALLY_T 秒, 或(攻方)溃散后援军百人队到了 → 重新集结, 按当时的战术杀回去(援军到了就和残兵合在一起推进)。
        /// </summary>
        void E5MortalRoutTick(Evil5Army X)
        {
            var E = Evil5;
            for (int s = 0; s < 2; s++)
            {
                bool def = s == 1; int n = X.M.Alive(def);
                if (!X.Routed[s])
                {
                    if (n <= 0 || E.Phase >= 3 || n >= Math.Min(E5.ROUT_M, X.RallyN[s] / 2)) continue;
                    X.Routed[s] = true; X.RoutAt[s] = Time; X.Routs[s]++;
                    E5Hint(def ? "守城禁军溃散了，退往承天殿" : "黑甲军溃散了，退回外城整队", 4f);
                    continue;
                }
                bool rein = !def && X.Rein.Count > 0 && X.ReinT >= X.RoutAt[s];      // 溃散后援军百人队到了
                if (!rein && Time < X.RoutAt[s] + E5.RALLY_T) continue;
                X.Routed[s] = false; X.RallyN[s] = n; X.Rallies[s]++;
                E5Hint(def ? "禁军重新集结，又压上来了" : rein ? "援军到了——黑甲军跟着援军杀回去" : "黑甲军重新整队，又杀回去了", 3f);
                if (def && X.GuardUp && E.Phase == 2 && !E.Retreat) E5GuardForm(X);      // 守门的重开门洞(GuardTick 只补缺, 不会把人从殿前叫回来)
                if (!def && X.Cleared && !E.Retreat) E5SendUpWall(X);      // 清过场的: 枪兵与破阵手照旧去马道上墙
            }
        }

        // ================= 黑甲军结阵挡骑兵(策划 2026-12-06) =================
        /// <summary>外城地面上、能结阵的黑甲兵(盾 / 枪 / 破阵手 / 都尉旗手; 不含墙头、马道上、已进城的、援军)。</summary>
        static bool E5BraceMan(MortalUnit u) => !u.Def && !u.Wall && !u.Busy && !u.A.Dead && !u.A.Gone && (u.Group <= 1 || u.Group == 4 || u.Group == 7) && !InInner(u.A.Pos) && u.A.Pos.Y < CityPlan.WallH - 3f;

        static bool E5ShieldRole(MortalUnit u) => u.S.Role == GuanxingPlan.Role.Shield;

        /// <summary>
        /// 每帧: 门破、禁军骑兵出城反冲锋(CAV_SALLY_T 秒)期间, 门外的黑甲军就地结阵 —— 盾兵横成一排朝着骑兵来处(间距 T.BODY.ShieldRowSp), 枪兵两排在盾后对着盾缝,
        /// 其余盾兵与破阵手排在枪后做后备, 都尉旗手(弓)在阵后放箭; 阵线上的人离岗不超过 BRACE_LEASH(不追骑兵、不散开), 盾排 / 枪排死一个从后备补。
        /// 骑兵冲锋结束(或骑兵死光)解阵, 交还 E5ArmyPosts 按原战术压上去。每局只结一次。
        /// </summary>
        void E5BraceTick(Evil5Army X)
        {
            var E = Evil5;
            if (!X.Braced)
            {
                if (!E5Army.Brace || X.BraceT >= 0 || E.Phase != 2 || E.Retreat || X.Routed[0] || Time >= X.SallyEndT || !E5CavAlive(X)) return;
                E5BraceForm(X); return;
            }
            if (E.Phase != 2 || E.Retreat || X.Routed[0] || Time >= X.SallyEndT || !E5CavAlive(X))
            {   // 解阵: 骑兵冲锋结束了, 按原战术压上去(下一次 E5ArmyPosts 重排)
                X.Braced = false; X.BraceEndT = Time;
                foreach (var b in X.Brace) if (b.U != null) { b.U.Task = 0; b.U.Near = 1.2f; }
                return;
            }
            if (X.M.Frame % 6 != 0) return;
            float yaw = MathUtil.LookYaw(X.BraceF.X, X.BraceF.Z);
            foreach (var b in X.Brace)
            {
                if (b.U != null && (b.U.A.Dead || b.U.A.Gone)) { b.U.Task = 0; b.U = null; }      // 2026-12-06 结阵中阵亡的人也要清掉结阵任务(原来留着 Task 10, 解阵后还挂着)
                if (b.U == null && b.Kind <= 1)
                {   // 盾排 / 枪排空了: 从后备挑最近的同兵种(盾排没盾了用枪顶)
                    E5BraceSlot best = null; float bd = 1e9f;
                    foreach (var r in X.Brace)
                    {
                        if (r.Kind != 2 || r.U == null || r.U.A.Dead || r.U.A.Gone) continue;
                        bool sh = E5ShieldRole(r.U); if (b.Kind == 1 && sh) continue;      // 枪排只补枪
                        float d = FlatDist(r.U.A.Pos, b.P) + (b.Kind == 0 && !sh ? 50 : 0);
                        if (d < bd) { bd = d; best = r; }
                    }
                    if (best != null) { b.U = best.U; best.U = null; X.BraceFills++; }
                }
                var u = b.U; if (u == null) continue;
                u.Post = b.P; u.PostYaw = yaw; u.Leash = b.Kind <= 1 ? E5Army.BRACE_LEASH : 3f; u.Run = 1; u.Near = b.Kind <= 1 ? .5f : .8f;      // 什长阵亡并队(MortalJoinSquad)会改 Post: 这里每次重申
            }
        }

        bool E5CavAlive(Evil5Army X) { foreach (var u in X.M.Units) if (u.Def && u.Group == 19 && !u.A.Dead && !u.A.Gone) return true; return false; }

        /// <summary>
        /// 结阵: 阵心 = 门外黑甲兵的重心, 朝向 = 指向正阳门门洞口(骑兵从那里出来)。在御街上时把阵摆在街面里(街宽 30 米), 不下护城河。
        /// 盾排(按横向位置从左到右排, 少走路) → 盾后 1.4 / 2.8 米两排枪对着盾缝 → 后备(4.4 米起) → 都尉旗手(阵后 7.5 米)。
        /// </summary>
        void E5BraceForm(Evil5Army X)
        {
            var men = new List<MortalUnit>(); Vec3 c = Vec3.Zero;
            foreach (var u in X.M.Units) if (E5BraceMan(u)) { men.Add(u); c += u.A.Pos; }
            X.BraceT = Time; X.Brace.Clear(); if (men.Count == 0) return;
            c /= men.Count; c.Y = 0;
            var mouth = new Vec3(0, 0, CityPlan.MoatOut - 6f); var f = mouth - c; f.Y = 0; float fl = f.Length;
            f = fl > 1f ? f / fl : new Vec3(0, 0, -1);
            var rt = new Vec3(-f.Z, 0, f.X);      // 阵的横向
            float sp = T.BODY.ShieldRowSp;
            var sh = new List<MortalUnit>(); var spr = new List<MortalUnit>(); var off = new List<MortalUnit>();
            foreach (var u in men) (u.Group == 4 ? off : u.S.Role == GuanxingPlan.Role.Spear ? spr : sh).Add(u);
            var F0 = c + f * 2f;
            int nF = Math.Min(E5Army.BRACE_W, sh.Count > 0 ? sh.Count : spr.Count);
            float halfW = (nF - 1) * sp * .5f + 1f;
            if (MathF.Abs(c.X) < 24f)
            {   // 御街上: 横排不顶进两边的排屋, 也不下护城河
                float lim = MathF.Max(0, 14f - halfW * MathF.Abs(rt.X));
                F0.X = MathUtil.Clamp(F0.X, -lim, lim); F0.Z = MathF.Max(F0.Z, CityPlan.MoatOut + 8f);
            }
            X.Braced = true; X.BraceC = F0; X.BraceF = f; X.BraceN = nF; X.BraceMen = men.Count;
            Vec3 At(float lat, float depth) { var p = F0 + rt * lat - f * depth; p.Y = 0; return p; }
            float Lat(MortalUnit u) => (u.A.Pos - F0).Dot(rt);
            // 盾排: 盾兵(编组 0)先上, 不够用破阵手(也是盾); 没有盾就用枪顶
            var front = sh.Count > 0 ? sh : spr;
            front.Sort((a, b) => (a.Group != b.Group ? (a.Group == 0 ? -1 : 1) : FlatDist(a.A.Pos, F0).CompareTo(FlatDist(b.A.Pos, F0))));
            var line = front.GetRange(0, nF); front.RemoveRange(0, nF);
            line.Sort((a, b) => Lat(a).CompareTo(Lat(b)));
            for (int k = 0; k < nF; k++) Add(0, At((k - (nF - 1) * .5f) * sp, 0), line[k]);
            // 枪排: 盾后两排, 各对着盾缝(nF − 1 个缝), 人少就居中
            spr.Sort((a, b) => FlatDist(a.A.Pos, F0).CompareTo(FlatDist(b.A.Pos, F0)));
            for (int row = 0; row < 2 && nF > 1; row++)
            {
                int m = Math.Min(nF - 1, spr.Count); if (m == 0) break;
                var rowMen = spr.GetRange(0, m); spr.RemoveRange(0, m); rowMen.Sort((a, b) => Lat(a).CompareTo(Lat(b)));
                int j0 = (nF - 1 - m) / 2;
                for (int j = 0; j < m; j++) Add(1, At((j0 + j + .5f - (nF - 1) * .5f) * sp, 1.4f + row * 1.4f), rowMen[j]);
            }
            // 后备: 剩下的盾、破阵手、枪, 枪排后面每排 nF 人
            var rest = new List<MortalUnit>(front); rest.AddRange(spr); rest.Sort((a, b) => Lat(a).CompareTo(Lat(b)));
            int per = Math.Max(4, nF), rows = (rest.Count + per - 1) / per;
            for (int r = 0, i = 0; r < rows; r++)
            {
                int m = Math.Min(per, rest.Count - i);
                for (int j = 0; j < m; j++, i++) Add(2, At((j - (m - 1) * .5f) * sp * 1.1f, 4.4f + r * 1.4f), rest[i]);
            }
            // 都尉旗手(弓): 阵后放箭
            float dz = 4.4f + rows * 1.4f + 2f;
            for (int i = 0; i < off.Count; i++) Add(3, At((i - (off.Count - 1) * .5f) * 3f, dz), off[i]);
            void Add(int kind, Vec3 p, MortalUnit u) { X.Brace.Add(new E5BraceSlot { P = p, Kind = kind, U = u }); u.Task = 10; u.S.Tgt = null; u.S.PickT = 0; }
            float yaw = MathUtil.LookYaw(f.X, f.Z);
            foreach (var b in X.Brace) { var u = b.U; u.Post = b.P; u.PostYaw = yaw; u.Leash = b.Kind <= 1 ? E5Army.BRACE_LEASH : 3f; u.Run = 1; u.Near = b.Kind <= 1 ? .5f : .8f; u.RoutT = 0; }
        }
    }
}
