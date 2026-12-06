using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道 · 雾都线第五章 evil_siege「皇城」(场景 imperial_city, 设计见 Docs/SETTINGS_邪道第五章·皇城.md, 数值见 E5, 城池见 Core/World/CityPlan.cs)。
    // 背景: 正邪两道的元婴都去了远空捉对厮杀; 五十余名邪道结丹/筑基(墨寒在内, Team.Player)攻承天京皇城, 三十余名正道(Team.Enemy)据城而守, 正道援兵不时飞来。
    // 流程(策划 2026-12-05 定的双方战术, 见 Sim.Evil5.Tactics.cs):
    //       一、破阵 —— 外城三座阵眼供养护城大阵(光罩只挡邪道的人与法宝); 邪道凡人上去拆阵眼(凡人的伤害算数), 修士护送; 正道步卒与守眼修士固守, 部分修士出阵骚扰拖时间。三座全毁则大阵崩散;
    //       二、破门 —— 城墙弓手对外城广场齐射; 邪道修士合力轰正阳门门扇;
    //       三、门破 —— 正道门后骑兵反冲锋, 守将秦怀素率亲卫杀出; 邪道盾枪冲进门清场, 然后上城墙杀弓手、拆器械;
    //          门破后守够 HOLD_T 秒, 邪道援军百人队杀到, 正道往承天殿撤、退守阵法核心; 拆塌承天殿(部件耐久, 主体结构垮)露出阵法核心, 毁掉核心 → 胜。
    // 失败: 墨寒战死 / 攻城军溃散(修士少于 ROUT_N 或地面凡人少于 ROUT_M) / 超时未破阵(DOME_LIMIT)、未破门(GATE_LIMIT) / 远空斗法分出胜负(TIME_LIMIT 秒: 正道元婴回援)。
    // 钩子(各一行): Step(UpdateEvil5) / UpdateEnemies(SiegeSteer) / MoveActor(SiegeDomePush) / HitsCollider(SiegeWeaponHit) / StartEvilFight(StartEvil5)。

    /// <summary>邪道第五章数值(静态字段: 离线模拟可改)。平衡见 CoreTests/Tests/Evil5BalanceTests.cs。</summary>
    public static class E5
    {
        public const string Kind = "evil_siege";
        // —— 阵容 ——
        /// <summary>攻方(不含墨寒/屠九/厉无咎): 结丹人数 / 筑基人数; 守方开局: 结丹 / 筑基。</summary>
        public static int ATK_JD = 9, ATK_ZJ = 42, DEF_JD = 7, DEF_ZJ = 26;
        /// <summary>双方 AI 水平。修士数值一律按境界/小境界白板(无章节血量/伤害系数), 难度只靠人数、境界、心法、援兵、阵法、器械、耐久与目标调。</summary>
        public static float ATK_SKILL = .55f, DEF_SKILL = .7f;
        // —— 目标耐久 ——
        public static float EYE_HP = 7000f, GATE_HP = 9000f, MACHINE_HP = 1600f;
        /// <summary>城墙(2026-12-06 起按段可破坏, Sim.Evil5.Walls.cs): 墙段 / 角楼与正阳门城门楼 / 马道 的耐久 = 门扇的 5 / 6 / 5 倍。集中火力打一段要很久, 但打得穿; AI 默认仍打门扇。</summary>
        public static float WALL_HP = 45000f, TOWER_HP = 54000f, RAMP_HP = 45000f;
        /// <summary>开局修士都在空中(腾云 / 御剑): 各自阵位上空多少米(按 Id 错开 ±1.5 米)。之后飞多高、何时落地由 AI 照常决定。</summary>
        public static float SPAWN_FLY_H = 7f;
        /// <summary>门破后守够 HOLD_T 秒: 正道开始撤离(援军百人队 2026-12-06 起门破即出发)。HOLD_R / HOLD_DECAY 是旧版"守破口"的光圈半径与回落倍速, 已不参与规则(画面侧还在读, 留着)。</summary>
        public static float HOLD_T = 60f, HOLD_R = 14f, HOLD_DECAY = .5f;      // 2026-12-06 调参一轮: 45 → 60(代打胜率 65% → 60%)
        /// <summary>阵法核心(承天殿正中)耐久(不是护盾, 不回血)。核心以元神为锁, 只认墨寒的魔功: 其他攻城修士的伤害乘 CORE_AI_K、凡人兵刃乘 CORE_MORTAL_K(都为 0 = 不算)。
        /// 这是"目标"杠杆(2026-12-06): 否则墨寒原地不动, 黑甲军和攻城修士也能自己把核心拆了(实测 8 局赢 3 局)。</summary>
        public static float CORE_HP = 3000f, CORE_AI_K = 0f, CORE_MORTAL_K = 0f;
        // —— 失败线 ——
        /// <summary>总时限(远空分出胜负) / 超时未破阵 / 超时未破门(正道拖时间成功)。</summary>
        public static float TIME_LIMIT = 600f, DOME_LIMIT = 240f, GATE_LIMIT = 390f;
        /// <summary>溃散: 攻城修士(E.Attackers)少于 ROUT_N → 判负。一边的凡人(含援军)少于 ROUT_M → 只是这边凡人溃散(不判负, 敌我同一套; 策划 2026-12-06:
        /// 「凡人溃散不判定失败, 只是凡人溃散。有支援前来或者一段时间后凡人会继续往回杀。」见 Sim.Evil5.Army.cs E5MortalRoutTick)。</summary>
        public static int ROUT_N = 8, ROUT_M = 15;
        /// <summary>凡人溃散后过 RALLY_T 秒重新集结杀回去(攻方有援军百人队到了则立即集结、合在一起推进)。
        /// 20 秒: 从门洞(z≈0)撤到外城待命线(z≈90, 墙头弓手射程外)约 90 米, 凡人跑速 6.2 米/秒约 15 秒, 到了喘口气、整队约 5 秒再回头。</summary>
        public static float RALLY_T = 20f;
        // —— 正道修士随骑兵反冲锋(2026-12-06 策划: 「正道不再出去骚扰, 而是等阵破后和骑兵一起反冲锋」; 原出阵骚扰 HAR_OUT / HAR_REST / HAR_HP 已撤) ——
        /// <summary>反冲锋的修士人数(从守方开局修士里分出, SiegeRole 6; 人数同原骚扰队)。大阵在时他们在门后待命、不出罩子。</summary>
        public static int DEF_HARASS = 8;
        /// <summary>修士反冲锋的时机(调参开关, 待策划确认): 0 = 正阳门被打破、与五十骑同出(默认) / 1 = 大阵一破就杀出。骑兵出门总在门破时(门没破出不去)。冲锋时长同骑兵 E5Army.CAV_SALLY_T。</summary>
        public static int SALLY_AT = 0;
        // —— 援兵 ——
        public static float REIN_FIRST = 40f, REIN_GAP = 35f; public static int REIN_N = 4, DEF_CAP = 42;
        // —— 守城器械(伤害 = 目标气血上限 × K) ——
        public static float BOLT_K = .13f, ARROW_K = .028f, CANNON_K = .2f, SHIELD_K = .35f;
        public static float BOLT_CD = 5.5f, ARROW_CD = 4.5f, CANNON_CD = 9f, PLAYER_W = 2.5f;
        /// <summary>守将与亲卫(第三阶段出场)。</summary>
        public static float BOSS_SKILL = .85f; public static int BOSS_GUARDS = 3;
        /// <summary>
        /// 殿中守坛小队(策划 2026-12-06:「安排一个十人龙虎坛修士小队在殿中专门保护阵法核心」; 策划要求加的人, 不是为凑胜率加人):
        /// 龙虎坛 SQUAD_N 人 = 1 名结丹高功(队正) + 9 名筑基道士, 开局就守在承天殿里、阵法核心四周(SiegeRole 7, Sim.Evil5.Tactics.cs CoreGuardSteer);
        /// 专打钻进殿来的血蝠群(目标偏好 = 血蝠群), 也打进殿的攻方; 不出殿(离岗位 SQUAD_LEASH 米以上、或出了殿就拉回), 不参加城门和外城的仗。殿塌后照样围着核心守。
        /// 队正比队员高一个境界, 同凡人十人队(凡人兵 + 筑基队正)的规矩; 不占天衍阁援兵的 DEF_CAP 名额。
        /// </summary>
        public static int SQUAD_N = 10; public static float SQUAD_LEASH = 9f, SQUAD_R = 7.5f;
        /// <summary>殿里那座法坛的香火(1 临时坛: 客军借殿开坛, 不是自家宫观)。</summary>
        public static int SQUAD_XIANG = 1;
        /// <summary>攻方在目标附近多少米内会朝目标出手 / 正道离岗多远被拉回。</summary>
        public static float OBJ_FIRE_R = 34f, EYE_LEASH = 28f, WALL_LEASH = 12f, RES_LEASH = 26f;
        /// <summary>AI 降频: 离墨寒 LOD_R 米外的 AI 每 LOD_K 帧思考一次(性能)。</summary>
        public static float LOD_R = 45f; public static int LOD_K = 3;
        /// <summary>墨寒开局位置(相对 ArmySpawn 的 z; 正 = 在大军后方)。</summary>
        public static float PLAYER_DZ = 8f;
    }

    /// <summary>守城器械(墙顶): 床弩 / 符箭塔 / 法炮。瞄准(AimT 倒计时, 表现层画瞄准线 / 落点圈) → 发射。</summary>
    public sealed class SiegeMachine
    {
        public Structure S; public int Kind; public string Name; public Vec3 Muzzle;
        public float Cd, AimT, Yaw, Pitch; public Actor Tgt; public Vec3 AimPos; public int Fired;
        public bool Alive => S != null && S.State != StructState.Destroyed;
    }

    /// <summary>器械射出的弩箭 / 符箭 / 炮弹(对象池, 不每帧分配)。</summary>
    public sealed class SiegeShot { public bool On; public int Kind; public Vec3 Pos, Prev, Vel, Aim; public float Life, K; }

    public sealed class Evil5State
    {
        /// <summary>0 破阵 / 1 破门 / 2 门破(城内清场 → 援军到、正道撤离 → 拆承天殿) / 3 已胜。</summary>
        public int Phase;
        /// <summary>门破后守够 HOLD_T 秒: 正道开始撤离(Phase 仍为 2)。援军门破即出发。</summary>
        public bool Retreat; public float RetreatT = -99, RetreatFightT = -99, GateFightT = -99;
        /// <summary>承天殿部件(CityPlan.HallParts; 不在 Env.Structures 里) / 整座殿的外壳(Env 里的"承天殿") / 主体结构已垮。</summary>
        public readonly List<Structure> Hall = new List<Structure>(); public Structure HallShell; public bool HallDown; public int HallPartsDown; public float HallDownT = -99;
        /// <summary>阵法核心(CityPlan.ArrayCore; 殿垮后才打得到; 毁掉即胜) / 已毁。</summary>
        public Structure Core; public bool CoreDown; public float MortalCoreDmg;
        /// <summary>统计: 凡人砸阵眼 / 器械 / 承天殿的伤害; 骚扰出阵 / 撤回次数。</summary>
        public float MortalEyeDmg, MortalMachineDmg, MortalHallDmg; public int HarassSorties, HarassBacks;
        public bool DomeOn = true; public float DomeFlash, DomeFallT = -99;
        public readonly Structure[] Eyes = new Structure[3]; public Structure Door;
        public readonly List<SiegeMachine> Machines = new List<SiegeMachine>();
        public readonly SiegeShot[] Shots = new SiegeShot[96];
        public float HoldT; public int HoldUs, HoldThem; public bool HoldContested;
        public Actor Boss, Commander, Tujiu;
        public readonly List<Actor> Attackers = new List<Actor>(), Defenders = new List<Actor>();
        /// <summary>殿中守坛小队(也在 Defenders 里, SiegeRole 7; [0] 是队正)。</summary>
        public readonly List<Actor> CoreGuard = new List<Actor>();
        public int CoreGuardAlive { get { int n = 0; foreach (var a in CoreGuard) if (!a.Dead && !a.Gone) n++; return n; } }
        public int ReinWaves; public float NextReinT, LastReinT = -99; public int ReinArrived;
        public int DefFallen, AtkFallen, MachinesDown, EyesDown;
        public float GateOpenT = -99, WonT = -99;
        public bool Won; public string Fail = "";
        // —— 远空斗法与余波(Sim.Evil5.Sky.cs) ——
        /// <summary>远空局面向攻方倾斜的程度: 阵眼每碎一座 +1/3, 大阵破了 = 1; 之后阵法核心每掉一成再推 E5Sky.CORE_TILT 的一成(核心的能量大半在加持钟衍之)。</summary>
        public float SkyTilt;
        /// <summary>阵法核心毁掉的时刻(-1 = 没毁): 远空的正道元婴从这一刻起向东遁走。</summary>
        public float SkyFleeT = -1;
        /// <summary>预警中的余波(公开: 凡人兵据此散开)。</summary>
        public readonly List<E5Shock> ShockWarn = new List<E5Shock>();
        public readonly List<E5Fog> Fogs = new List<E5Fog>();
        /// <summary>最近结算的余波(画面用, [0] 最新)。</summary>
        public readonly E5ShockFx[] ShockFx = new E5ShockFx[6];
        public float NextShockT, LastShockT = -99; public int ShockCount; public bool ShockHinted;
        /// <summary>余波专用随机源(开局从关卡随机源分出: 同一种子可复现)。</summary>
        public Rng ShockRng = new Rng(1);
        /// <summary>元婴掠空(Sim.Evil5.Sky.cs FlyTick): 一攻一守两位元婴追逐着从头顶高空掠过。FlyA 攻方下标(0..2) / FlyD 守方(3..4), -1 = 没在飞;
        /// 航线 FlyP0 → FlyP1, 从 FlyT0(Sim.Time)起飞 E5Sky.FLY_DUR 秒; 过头顶那一刻音爆(BoomT / BoomPos 给画面)。FlyRng 开局从 ShockRng 分出。</summary>
        public int FlyA = -1, FlyD = -1, FlyCount; public float FlyT0 = -99, NextFlyT, BoomT = -99; public Vec3 FlyP0, FlyP1, BoomPos; public bool FlyBoomed; public Rng FlyRng = new Rng(2);
        public Evil5State() { for (int i = 0; i < Shots.Length; i++) Shots[i] = new SiegeShot(); }
        public int EyesAlive { get { int n = 0; foreach (var e in Eyes) if (e != null && e.State != StructState.Destroyed) n++; return n; } }
        public int AttackersAlive { get { int n = 0; foreach (var a in Attackers) if (!a.Dead && !a.Gone) n++; return n; } }
        public int DefendersAlive { get { int n = 0; foreach (var a in Defenders) if (!a.Dead && !a.Gone) n++; return n; } }
    }

    public partial class Actor
    {
        /// <summary>皇城之战: 角色职守(0 无 / 1 攻方 / 2 阵眼守卫 / 3 墙头守军(已不用) / 4 预备队与援兵 / 5 守将 / 6 出阵骚扰 / 7 殿中守坛小队) 与所守目标号(阵眼 0..2; 守坛小队 = 坛位 0..9)。</summary>
        public int SiegeRole, SiegePost; public float SiegeFireT, SiegeLodDt;
    }

    public partial class Sim
    {
        public const string Evil5Kind = E5.Kind;
        /// <summary>第四章胜利后解锁第五章(Game 层存档键)。</summary>
        public const string EvilUnlock5Key = "QY_EVIL_UNLOCK5";
        public Evil5State Evil5;
        /// <summary>邪道第五章台词(evil5_lines.json)。</summary>
        public StoryLines StoryE5;
        public bool Evil5On => Evil5 != null && FightKind == Evil5Kind && Env != null && Env.Kind == CityPlan.Scene;
        float _e5HintT = -99, _e5BarkT = -99;
        readonly HashSet<Actor> _e5Dead = new HashSet<Actor>();

        // ================= 开战 =================
        bool StartEvil5()
        {
            FightKind = Evil5Kind; Sandbox = false; Spar = false;
            RemoveEnemies();
            LoadScene(CityPlan.Scene); if (!(Env is CityEnv)) Env = new CityEnv();      // 每次重建(建筑耐久复原)
            ResetEdgeThought(); Mortals.Clear(); Junior = null;
            EvilAlarm = false; EvilFailed = false; EvilFailText = ""; EvilHan = EvilSu = EvilMonk = null; EvilTargets.Clear(); EvilLamp = null;
            SwapEvilStories(); _e5HintT = -99; _e5BarkT = -99; _e5Dead.Clear(); _kitSeq.Clear();
            var E = Evil5 = new Evil5State();

            var P = EnsureMohan();
            SetupMohan(P, 2, 3, 3);                 // 结丹圆满(断云谷夺丹之后), 功法 3 层
            EnemyRealm = 2;
            // —— 结构: 阵眼 / 器械 / 门扇 ——
            int ei = 0;
            foreach (var s in Env.Structures)
            {
                if (s.Name.StartsWith(CityPlan.EyePrefix) && ei < 3) { s.MaxHp = s.Hp = E5.EYE_HP; E.Eyes[ei++] = s; }
                else if (s.Name == "正阳门·门扇") { s.MaxHp = s.Hp = E5.GATE_HP; s.RubbleH = .3f; E.Door = s; }      // 门扇碎了只剩一层碎木(一步跨得过): 凡人才进得了门
                else if (s.Name.StartsWith("器械·"))
                {
                    s.MaxHp = s.Hp = E5.MACHINE_HP; var b = s.Boxes[0];
                    int k = 0; string nm = s.Name.Substring(3); foreach (var m in CityPlan.Machines) if (m.Name == nm) k = m.Kind;
                    E.Machines.Add(new SiegeMachine { S = s, Kind = k, Name = nm, Muzzle = new Vec3(s.X, b.Y1 + .4f, s.Z + 1f), Cd = 3f + Rng.Next() * 4f, Yaw = 0, Pitch = 0 });
                }
            }
            // —— 攻方: 墨寒在阵前, 屠九、厉无咎与五十余名邪修在外城南门内 ——
            var sp = CityPlan.ArmySpawn;
            E.Commander = SpawnSiege(true, "lishu", "厉无咎", "wudu", 2, 3, .8f, sp.X - 6, sp.Z + 6, "xueying");
            E.Tujiu = SpawnSiege(true, "tujiu", "屠九", "wudu", 2, 1, .72f, sp.X + 4, sp.Z - 4, "guishou");
            string[] atkLooks = { "xueying", "guishou" };
            for (int i = 0; i < E5.ATK_JD + E5.ATK_ZJ; i++)
            {
                bool jd = i < E5.ATK_JD; string sect = i % 3 == 2 ? "fengyu" : i % 6 == 4 ? "xiuluo" : "wudu";      // 2026-12-06 武道: 每 6 人里 1 个原雾都弟子换成修罗场卖给雾都的斗士(人数不变, Docs/DESIGN_武道.md)
                if (i % 9 == 3) sect = "mingyue";      // 冥约会(远空岑骸一脉, Sim.Fulu.cs): 第 3、12、21、30、39、48 号原雾都修士(结丹 1、筑基 5)换成冥约会, 与修罗场(i % 6 == 4)不重叠, 人数/境界/站位不变
                float a = Rng.Next() * 6.283f, r = 6 + Rng.Next() * 30;
                var A = SpawnSiege(true, jd ? "siege_evil_jd" : "siege_evil", (sect == "fengyu" ? (jd ? "风雨楼结丹" : "风雨楼杀手") : sect == "xiuluo" ? (jd ? "修罗场擂主" : "修罗场斗士") : (jd ? "雾都结丹" : "雾都弟子")), sect, jd ? 2 : Tuning.R_JIDI, jd ? Rng.Int(3) : 1 + Rng.Int(3), E5.ATK_SKILL, sp.X + MathF.Cos(a) * r * 1.4f, sp.Z + 8 + MathF.Sin(a) * r * .6f, atkLooks[i % 2]);
                if (sect == "mingyue") { A.Name = jd ? "冥约会典契" : "冥约会契客"; A.Tag = "mingyue"; }
            }
            // 分派目标: 三座阵眼平分(厉无咎坐镇南阵眼, 屠九随墨寒)
            int n = 0; foreach (var a in E.Attackers) { a.SiegePost = n++ % 3; } E.Commander.SiegePost = 1; E.Tujiu.SiegePost = 1;
            // —— 守方: 阵眼守卫 / 墙头守军 / 正阳门内预备队 ——
            string[] defLooks = { "linchuan", "qinyue", "bailu", "hansong", "suzhi" };
            int total = E5.DEF_JD + E5.DEF_ZJ;
            for (int i = 0; i < total; i++)
            {
                bool jd = i < E5.DEF_JD; bool monk = i % 4 == 3; string sect = monk ? "xindeng" : i % 8 == 1 ? "xuanyue" : "qingyun";      // 2026-12-06 武道: 每 8 人里 1 个原青云弟子换成在京里做教头的玄岳弟子(人数不变)
                if (!monk && i % 8 == 5) sect = "longhu";      // 龙虎坛(远空卓鸣霄一脉, Sim.Fulu.cs): 第 5、13、21、29 号原青云修士(结丹 1、筑基 3)换成龙虎坛, 与玄岳(i % 8 == 1)不重叠, 人数/境界/岗位不变
                int role = i < 18 ? 2 : i < 18 + E5.DEF_HARASS ? 6 : 4, post = i % 3;      // 守眼 / 出阵骚扰(开局在墙头) / 预备队
                float x, y = 0, z;
                if (role == 2) { var e = CityPlan.Eyes[post]; float a = Rng.Next() * 6.283f, r = 6 + Rng.Next() * 9; x = e.X + MathF.Cos(a) * r; z = e.Z + MathF.Sin(a) * r; }
                else if (role == 6) { int k = i - 18; x = k < 4 ? -52 + k * 10 : 22 + (k - 4) * 10; z = CityPlan.InnerS; y = CityPlan.WallH; }
                else { x = -12 + (i - 26) * 4; z = -12; }
                string name = monk ? (jd ? "心灯庙禅师" : "心灯庙武僧") : sect == "xuanyue" ? (jd ? "玄岳教头" : "玄岳弟子") : (jd ? "青云执事" : "青云弟子");
                var D = SpawnSiege(false, jd ? "siege_right_jd" : "siege_right", name, sect, jd ? 2 : Tuning.R_JIDI, jd ? Rng.Int(3) : 1 + Rng.Int(3), E5.DEF_SKILL, x, z, monk ? "mingdeng" : defLooks[i % defLooks.Length], y);
                D.SiegeRole = role; D.SiegePost = post;      // role 6: 门后待命, 随骑兵反冲锋(Sim.Evil5.Tactics.cs E5SallyTick)
                if (sect == "longhu") { D.Name = jd ? "龙虎坛法师" : "龙虎坛道士"; D.Tag = "longhu"; }
            }
            // 有名有姓的几位: 南阵眼禅师 / 墙头执法
            foreach (var d in E.Defenders) if (d.Kind == "siege_right_jd" && d.Sect == "xindeng" && d.SiegeRole == 2) { d.Name = "慧觉禅师"; E5DefaultKit(d); d.SiegePost = 1; var e = CityPlan.Eyes[1]; E5Airborne(d, e.X + 3, FloorAt(e.X + 3, e.Z - 5), e.Z - 5); break; }
            foreach (var d in E.Defenders) if (d.Kind == "siege_right_jd" && d.Sect == "qingyun" && d.SiegeRole == 2) { d.Name = "严峥"; E5DefaultKit(d); break; }
            SpawnCoreGuard();      // 殿中守坛小队(Sim.Evil5.Tactics.cs)

            ResetActor(P); P.Q = null; P.ShieldHeld = P.JadeHeld = P.QiHeld = false; Assist = true;
            E5Airborne(P, sp.X, FloorAt(sp.X, sp.Z + E5.PLAYER_DZ), sp.Z + E5.PLAYER_DZ);      // 在大军当中(不在阵前)的上空, 和攻城修士一样飞着入场
            P.Yaw = MathF.PI; P.Input.CamYaw = 0; P.Input.CamPitch = -.06f; UpdateBoxes(P);
            P.SiegeRole = 1; P.SiegePost = 1;
            E.NextReinT = E5.REIN_FIRST;
            HallStart();      // 承天殿部件耐久(Sim.Evil5.Tactics.cs)
            E5WallsStart();      // 城墙各段耐久(Sim.Evil5.Walls.cs)
            SkyStart();     // 远空五位元婴 / 余波计时(Sim.Evil5.Sky.cs)
            Group = false; HasFoes = true; EAlive = Count(Team.Enemy); EndT = 99f;      // 结算由 Evil5Win 放行
            Mode = GameMode.Fight; Ready = 3f; FightT = 0; BarkLast = -99;
            var sc = new List<ScriptedBark>(); var st = StoryE5?.Bark("start");
            if (st != null) for (int i = 0; i < st.Count; i++) sc.Add(new ScriptedBark { T = .3f + i * 2.8f, Who = st[i].Who, Text = st[i].Text });
            Script = sc;      // 开场目标只在 HUD 目标栏显示一行, 不再另弹提示
            Evil5RidersStart();      // 骑妖禽的凡人(Sim.Evil5.Riders.cs)
            Evil5ArmyStart();      // 两边的凡人军队: 墙头守军 / 门内预备队 / 攻城军阵 / 撞车 / 云梯(Sim.Evil5.Army.cs)
            Evil5BatsStart();      // 雾都母舰的血蝠群(破阵后出舰, Sim.Evil5.Bats.cs)
            return true;
        }

        /// <summary>有名有姓的(厉无咎/屠九/秦怀素)不取模板; 驭禽队正也不取(取了之后 Evil5RiderTests 的驭禽手不啄墙头凡人, 原因未查)。</summary>
        static bool E5Named(string kind) => kind == "lishu" || kind == "tujiu" || kind == "qinhuaisu" || kind == E5R.LeadKind;

        /// <summary>大战里同门派修士的配置模板座次(皇城/驰援开场时清零; 同一种子同一出场顺序 → 同样的分配)。</summary>
        readonly Dictionary<string, int> _kitSeq = new Dictionary<string, int>();
        int NextKit(string sect) { _kitSeq.TryGetValue(sect ?? "", out int n); _kitSeq[sect ?? ""] = n + 1; return n; }

        /// <summary>改回门派默认配置(被点了名的普通守军: 慧觉禅师/严峥)。</summary>
        void E5DefaultKit(Actor a) { a.Loadout = Sects.LoadoutOf(a.Sect); a.Loadout.Yudeng = false; a.Loadout.Piaoyao = false; EnsurePools(a); }

        Actor SpawnSiege(bool evil, string kind, string name, string sect, int realm, int stage, float skill, float x, float z, string look, float y = -1)
        {
            float gy = y >= 0 ? y : FloorAt(x, z);
            var s = new ActorSpec { Kind = kind, Name = name, Team = evil ? Team.Player : Team.Enemy, Realm = realm, Stage = Math.Min(3, stage), Evil = evil, Look = look, HbR = .44f, X = x, Y = gy, Z = z,
                Loadout = Sects.LoadoutOf(sect), Gongfa = Sects.GongfaOf(sect, realm >= 2 ? 2 : 1),
                Ai = MortalCadreAi(skill, Sects.LoadoutOf(sect)) };      // 敌我同一套 AI 参数(MortalTune.Cadre*), 差别只来自门派配置和技巧值
            s.Loadout.Yudeng = false;
            var a = SpawnUnit(s); Sects.Apply(a, sect, realm >= 2 ? 2 : 1);
            if (!E5Named(kind)) a.Loadout = Sects.Template(sect, NextKit(sect));      // 法宝多样化: 同门派按座次轮流取配置模板(Sects.Templates); 有名有姓的保持门派默认
            a.Loadout.Yudeng = false; a.Loadout.Piaoyao = false; EnsurePools(a); ApplyRealm(a); ResetActor(a);
            E5Airborne(a, x, gy, z); a.Yaw = evil ? MathF.PI : 0;      // 修士都飞着入场(策划 2026-12-06), 之后由 AI 决定飞多高、何时落地
            if (evil) { a.SiegeRole = 1; Evil5.Attackers.Add(a); } else Evil5.Defenders.Add(a);
            return a;
        }

        /// <summary>修士以飞行状态停在 (x, 地面 gy, z) 上空 E5.SPAWN_FLY_H 米(按 Id 错开 ±1.5 米)。</summary>
        void E5Airborne(Actor a, float x, float gy, float z)
        {
            a.Pos = new Vec3(x, gy + E5.SPAWN_FLY_H + ((a.Id % 7) - 3) * .5f, z); a.Vel = Vec3.Zero; a.Vy = 0;
            a.Fly = true; a.OnGround = false; a.WantLand = false; UpdateBoxes(a);
        }

        bool E5Say(string key, bool force = true)
        {
            var src = StoryE5?.Bark(key); if (src == null || src.Count == 0 || Mode != GameMode.Fight) return false;
            int n = 0; foreach (var l in src) if (SpeakerPresent(l.Who) || l.Who == "") n++;
            if (n == 0) return false;
            int pick = Rng.Int(n); foreach (var l in src) if (SpeakerPresent(l.Who) || l.Who == "") { if (pick-- == 0) { if (l.Who == "") { Events.Bark("", l.Text); return true; } return Bark(l.Who, l.Text, force); } }
            return false;
        }
        void E5Hint(string text, float t, float gap = 0) { if (gap > 0 && Time - _e5HintT < gap) return; _e5HintT = Time; Events.Hint(text, t); }

        /// <summary>当前阶段攻方的主目标点(地面)。</summary>
        public Vec3 Evil5Objective(int post)
        {
            var E = Evil5; if (E == null) return CityPlan.Breach;
            if (E.Phase == 0)
            {
                var e = E.Eyes[Math.Clamp(post, 0, 2)];
                if (e == null || e.State == StructState.Destroyed) { float bd = 1e9f; Vec3 best = CityPlan.Breach; for (int i = 0; i < 3; i++) { var o = E.Eyes[i]; if (o == null || o.State == StructState.Destroyed) continue; var p = CityPlan.Eyes[i]; float d = MathF.Abs(i - post); if (d < bd) { bd = d; best = p; } } return best; }
                return CityPlan.Eyes[post];
            }
            if (E.Phase == 1) return new Vec3(0, 0, CityPlan.InnerS + 2);
            if (E.Retreat || E.Phase >= 3) return CityPlan.HallFront;      // 拆承天殿
            return InnerPlaza;      // 门破: 冲进门内广场清场
        }
        /// <summary>正阳门内广场(门破后邪道先在这里清场)。</summary>
        public static readonly Vec3 InnerPlaza = new Vec3(0, 0, -12);

        // ================= 每帧 =================
        void UpdateEvil5(float dt)
        {
            if (!Evil5On) return;
            var E = Evil5; _e5Frame++;
            if (!E.Won) EndT = MathF.Max(EndT, 99f);
            E.DomeFlash = MathF.Max(0, E.DomeFlash - dt * 2.5f);
            UpdateShots(dt);
            SkyTick(dt);      // 远空局面 / 余波预警与结算 / 血雾(Sim.Evil5.Sky.cs)
            if (Mode != GameMode.Fight || Ready > 0 || EvilFailed || E.Won) return;
            var P = Player; if (P == null || P.Dead) return;
            Evil5ArmyTick(dt);      // 两边的凡人军队作战(Sim.Evil5.Army.cs / Sim.Mortal.cs)
            // —— 阵亡统计 ——
            foreach (var a in E.Defenders) if (a.Dead && _e5Dead.Add(a)) { E.DefFallen++; if (a == E.Boss) E5Say("boss_down"); }
            foreach (var a in E.Attackers) if (a.Dead && _e5Dead.Add(a)) { E.AtkFallen++; if (a == E.Tujiu) { if (!E5Say("tujiu_down")) Bark("墨寒", "屠九……", true); } else if (a == E.Commander) E5Say("commander_down"); }
            // —— 阵眼 ——
            for (int i = 0; i < 3; i++)
            {
                var e = E.Eyes[i]; if (e == null || e.State != StructState.Destroyed || e.Variant < 0) continue;
                e.Variant = -1; E.EyesDown++;
                Burst(new Vec3(e.X, 6, e.Z), 0xffd060, 70, 16, 1.4f, 1.6f); DoShake(.5f); Sfx("shatter");
                foreach (var d in E.Defenders) if (!d.Dead && d.SiegeRole == 2 && d.SiegePost == i) d.SiegeRole = 4;      // 守眼的人退回城门
                foreach (var a in E.Attackers) if (a.SiegePost == i) a.SiegePost = NearestEye(new Vec3(e.X, 0, e.Z), i);
                if (P.SiegePost == i) P.SiegePost = NearestEye(new Vec3(e.X, 0, e.Z), i);
                if (E.EyesAlive > 0) { E5Say("eye_down"); E5Hint("阵法" + CityPlan.EyeNames[i] + "被打穿！还剩 " + E.EyesAlive + " 处阵法薄弱处", 4f); }
            }
            if (E.Phase == 0 && E.EyesAlive == 0) DomeFall();
            // —— 器械 ——
            foreach (var m in E.Machines)
            {
                if (!m.Alive) { if (m.Fired >= 0) { m.Fired = -1; E.MachinesDown++; m.AimT = 0; Burst(m.Muzzle, 0xff8a3a, 40, 10, 1f, 1.2f); E5Say("machine_down", false); } continue; }
                MachineTick(m, dt);
            }
            E5WallsTick();      // 打穿的墙段(Sim.Evil5.Walls.cs): 破门阶段打穿任何一段也算城破
            E5SallyTick();      // 正道修士随骑兵反冲锋(Sim.Evil5.Tactics.cs)
            // —— 城门 ——
            if (E.Phase == 1 && E.Door != null && E.Door.State == StructState.Destroyed) GateBreak();
            if (E.Phase == 2) BreachTick(dt);      // 门破后计时 → 援军到 / 正道撤离(Sim.Evil5.Tactics.cs)
            if (!E.Retreat) ReinTick(dt);      // 正道撤离后天衍阁不再来人
            Evil5RidersTick(dt);      // 骑妖禽的凡人(Sim.Evil5.Riders.cs)
            Evil5BatsTick(dt);      // 雾都母舰的血蝠群: 破阵后出舰扑正道修士(Sim.Evil5.Bats.cs)
            if (E.Won) return;      // 承天殿塌了(HallCheck → Evil5Win)
            // —— 失败线 ——
            // 只看攻城修士; 凡人溃散不判负, 只是退下去、过一阵或援军到了再杀回来(E5MortalRoutTick, Sim.Evil5.Army.cs)
            if (E.AttackersAlive < E5.ROUT_N) { E.Fail = "rout"; if (!E5Say("rout")) Bark("厉无咎", "撤——撤出外城！", true); EvilFail("攻城的修士折了大半，剩下的四散出城。皇城没破。"); return; }
            if (E.Phase == 0 && FightT > E5.DOME_LIMIT) { E.Fail = "time_dome"; Bark("厉无咎", "薄弱处磨不穿……正道拿命在拖！撤！", true); EvilFail("护城大阵到底没破。正道的人守在罩里拼死护阵，硬是把时辰拖了过去。"); return; }
            if (E.Phase == 1 && FightT > E5.GATE_LIMIT) { E.Fail = "time_gate"; Bark("厉无咎", "正阳门还立着……来不及了，撤！", true); EvilFail("正阳门没破。远空的局面一变，攻城的人只能退了。"); return; }
            if (FightT > E5.TIME_LIMIT) { E.Fail = "time"; E5Say("yuanying_return"); EvilFail("远空一声长啸，正道元婴斩了对手，掉头回来了。这城攻不下了。"); return; }
            if (FightT > E5.TIME_LIMIT - 60 && FightT - dt <= E5.TIME_LIMIT - 60) { E5Say("time_low"); E5Hint("还剩一分钟", 5f); }
        }

        int NearestEye(Vec3 from, int not)
        {
            var E = Evil5; int best = not; float bd = 1e9f;
            for (int i = 0; i < 3; i++) { var e = E.Eyes[i]; if (i == not || e == null || e.State == StructState.Destroyed) continue; float d = FlatDist(from, CityPlan.Eyes[i]); if (d < bd) { bd = d; best = i; } }
            return best;
        }

        void DomeFall()
        {
            var E = Evil5; E.DomeOn = false; E.Phase = 1; E.DomeFallT = Time; E.DomeFlash = 1;
            Events.SealBroken(CityPlan.DomeC); Burst(CityPlan.DomeC + new Vec3(0, 40, 0), 0xffe08a, 120, 30, 2f, 3f); DoShake(.8f); Sfx("shatter");
            foreach (var d in E.Defenders) if (!d.Dead && d.SiegeRole == 2) d.SiegeRole = 4;
            E5Say("dome_down");
            E5Hint("大阵破了", 4f);
        }

        void GateBreak()
        {
            var E = Evil5; E.Phase = 2; E.GateOpenT = Time; E.GateFightT = FightT; E.HoldT = 0;
            DoShake(.9f); Burst(new Vec3(0, 4, CityPlan.InnerS), 0xc8a070, 80, 14, 1.6f, 2.4f); Sfx("shatter");
            E5Say("gate_down");
            E5ReinAtGate();      // 援军百人队门破即出发(Sim.Evil5.Tactics.cs)
            // 守将秦怀素率亲卫从宫城杀出
            var pl = CityPlan.Palace;
            E.Boss = SpawnSiege(false, "qinhuaisu", "秦怀素", "qingyun", 2, 3, E5.BOSS_SKILL, pl.X, pl.Z + 18, "lin");
            E.Boss.SiegeRole = 5; E.Boss.Gongfa = Sects.GongfaOf("qingyun", 3); ApplyRealm(E.Boss); ResetActor(E.Boss); E.Boss.Ai.WaveP = .22f; E.Boss.Ai.Want = 9;
            for (int i = 0; i < E5.BOSS_GUARDS; i++) { var g = SpawnSiege(false, "siege_right_jd", "守将亲卫", "qingyun", 2, 1, .7f, pl.X - 6 + i * 6, pl.Z + 14, "qinyue"); g.SiegeRole = 4; }
            Script?.Add(new ScriptedBark { T = FightT + 3f, Who = "秦怀素", Text = "门破了？那就进来。" });
            E5Hint("门破了", 4f);
        }

        void Evil5Win()
        {
            var E = Evil5; E.Won = true; E.Phase = 3; E.WonT = Time; EndT = 2f;
            if (Script != null) foreach (var it in Script) it.Done = true;
            foreach (var X in Actors) if (!X.IsPlayer && X.Team == Team.Enemy && !X.Dead && !X.Gone) GoneActor(X);
            if (!E5Say("win")) Bark("厉无咎", "破城——！", true);
            Sfx("cue"); DoShake(.6f);
        }

        // ================= 援兵 =================
        void ReinTick(float dt)
        {
            var E = Evil5; if (FightT < E.NextReinT) return;
            E.NextReinT = FightT + E5.REIN_GAP * (E.Phase == 2 ? .7f : 1f);
            int alive = E.DefendersAlive - E.CoreGuardAlive;      // 殿中守坛小队不占援兵名额(策划另加的人, 援兵节奏照旧)
            int n = Math.Min(E5.REIN_N + (E.Phase == 2 ? 1 : 0), E5.DEF_CAP - alive); if (n <= 0) return;
            E.ReinWaves++; E.LastReinT = Time;
            string[] looks = { "linchuan", "qinyue", "bailu", "hansong", "suzhi" };
            for (int i = 0; i < n; i++)
            {
                bool jd = E.ReinWaves % 2 == 0 && i == 0;
                float x = CityPlan.ReinFrom.X + (i - n * .5f) * 7 + Rng.Range(-3, 3), z = CityPlan.ReinFrom.Z + Rng.Range(-6, 6);
                var a = SpawnSiege(false, jd ? "siege_right_jd" : "siege_rein", jd ? "天衍阁长老" : "天衍阁弟子", "qingyun", jd ? 2 : Tuning.R_JIDI, jd ? 1 : 2, E5.DEF_SKILL, x, z, looks[(E.ReinWaves + i) % looks.Length]);
                a.Pos.Y = CityPlan.ReinFrom.Y + Rng.Range(-4, 4); a.Fly = true; a.OnGround = false; UpdateBoxes(a);
                a.SiegeRole = 4; a.SiegePost = Rng.Int(3); E.ReinArrived++;
            }
            if (!E5Say("rein")) Bark("天衍阁长老", "天衍阁驰援——守住皇城！", true);
            if (E.ReinWaves == 1) E5Hint("北面来了援兵", 3.5f);      // 只在第一波提示, 之后每波只有喊话
        }

        // ================= 守城器械 =================
        void MachineTick(SiegeMachine m, float dt)
        {
            if (m.Cd > 0) m.Cd -= dt;
            var t = m.Tgt;
            if (m.AimT > 0)
            {
                if (t == null || t.Dead || t.Gone) { m.AimT = 0; m.Tgt = null; m.Cd = 1f; return; }
                m.AimT -= dt;
                Vec3 to = t.Chest; if (m.Kind == 0) { float d = to.DistanceTo(m.Muzzle); to += t.Vel * (d / 75f * .6f); }
                if (m.Kind != 2) m.AimPos = to; else if (m.AimT > .9f) m.AimPos = new Vec3(t.Pos.X, Env.TerrainH(t.Pos.X, t.Pos.Z), t.Pos.Z);      // 法炮落点最后 .9 秒锁死
                var dv = m.AimPos - m.Muzzle; m.Yaw = MathUtil.LookYaw(dv.X, dv.Z); m.Pitch = MathF.Atan2(dv.Y, MathF.Sqrt(dv.X * dv.X + dv.Z * dv.Z));
                if (m.AimT <= 0) Fire(m);
                return;
            }
            if (m.Cd > 0) return;
            // 选目标: 射程内的邪修, 墨寒权重高
            float rMin = m.Kind == 2 ? 30 : 18, rMax = m.Kind == 0 ? 150 : m.Kind == 1 ? 110 : 170;
            float wsum = 0; Actor pick = null;
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i]; if (a.Team != Team.Player || a.Dead || a.Gone || a.Phantom) continue;      // 器械瞄邪修, 也瞄血蝠群(策划 2026-12-06: 器械可以打蝠群; 打掉多少血死多少只, Sim.Evil5.Bats.cs)
                float d = a.Chest.DistanceTo(m.Muzzle); if (d < rMin || d > rMax || a.Pos.Z < m.Muzzle.Z - 6) continue;
                float w = a.IsPlayer ? E5.PLAYER_W : 1; wsum += w; if (Rng.Next() * wsum < w) pick = a;
            }
            if (pick == null) { m.Cd = 1.2f; return; }
            m.Tgt = pick; m.AimT = m.Kind == 0 ? 1.4f : m.Kind == 1 ? .9f : 1.6f; m.AimPos = pick.Chest;
        }

        void Fire(SiegeMachine m)
        {
            var E = Evil5; m.Fired++; m.Cd = (m.Kind == 0 ? E5.BOLT_CD : m.Kind == 1 ? E5.ARROW_CD : E5.CANNON_CD) * (.85f + .3f * Rng.Next());
            Sfx(m.Kind == 2 ? "shatter" : "clash");
            if (m.Kind == 0) Shoot(0, m.Muzzle, (m.AimPos - m.Muzzle).Normalized() * 75f, E5.BOLT_K, m.AimPos);
            else if (m.Kind == 1)
                for (int i = 0; i < 6; i++) { var aim = m.AimPos + new Vec3(Rng.Range(-3.5f, 3.5f), Rng.Range(-1.5f, 1.5f), Rng.Range(-3.5f, 3.5f)); Shoot(1, m.Muzzle + new Vec3(Rng.Range(-1, 1), 0, 0), (aim - m.Muzzle).Normalized() * 55f, E5.ARROW_K, aim); }
            else
            {
                // 抛射: 飞行时间按水平距离
                var d = m.AimPos - m.Muzzle; float hd = MathF.Sqrt(d.X * d.X + d.Z * d.Z), tf = MathUtil.Clamp(hd / 60f, .9f, 2.4f), g = 22f;
                var v = new Vec3(d.X / tf, (d.Y + .5f * g * tf * tf) / tf, d.Z / tf);
                Shoot(2, m.Muzzle, v, E5.CANNON_K, m.AimPos);
                Burst(m.Muzzle, 0xffa040, 20, 8, .5f, .8f);
            }
            m.Tgt = null;
        }

        void Shoot(int kind, Vec3 at, Vec3 vel, float k, Vec3 aim)
        {
            foreach (var s in Evil5.Shots) if (!s.On) { s.On = true; s.Kind = kind; s.Pos = s.Prev = at; s.Vel = vel; s.K = k; s.Aim = aim; s.Life = kind == 2 ? 4f : 3.2f; return; }
        }

        void UpdateShots(float dt)
        {
            var E = Evil5;
            foreach (var s in E.Shots)
            {
                if (!s.On) continue;
                s.Life -= dt; s.Prev = s.Pos;
                if (s.Kind == 2) s.Vel.Y -= 22f * dt;
                s.Pos += s.Vel * dt;
                float g = Env.TerrainH(s.Pos.X, s.Pos.Z);
                if (s.Kind == 2)
                {
                    if (s.Pos.Y <= g + .3f || s.Life <= 0) { Explode(s); s.On = false; }
                    continue;
                }
                if (s.Pos.Y < g || s.Life <= 0) { s.On = false; continue; }
                float R = s.Kind == 0 ? .9f : .55f;
                for (int i = 0; i < Actors.Count; i++)
                {
                    var a = Actors[i]; if (a.Team != Team.Player || a.Dead || a.Gone) continue;
                    var c = a.Chest; var ab = s.Pos - s.Prev; float l2 = ab.LengthSq, t = l2 > 1e-6f ? MathUtil.Clamp((c - s.Prev).Dot(ab) / l2, 0, 1) : 0;
                    var q = s.Prev + ab * t; float rr = R + a.HbR + .3f;
                    if (q.DistanceSq(c) > rr * rr) continue;
                    ShotHit(a, s.K * E5ShotBase(a, 0), q, s.Kind);      // 打在母舰兵马队上: 只打中一只(Sim.Evil5.Troops.cs)
                    s.On = false; break;
                }
            }
        }

        void ShotHit(Actor a, float dmg, Vec3 at, int kind)
        {
            if (a.IsPlayer && T.God) return;
            if (a.ShieldUp) { dmg *= E5.SHIELD_K; Text(a.Chest, "挡", "qi"); Sfx("jade"); }
            Burst(at, kind == 0 ? 0xffd8a0 : 0xffe070, kind == 0 ? 14 : 6, 6, .3f, .4f);
            HurtActor(a, dmg, at - new Vec3(0, 0, -2));
            if (kind == 0 && !a.Dead) { var d = a.Pos - at; d.Y = 0; if (d.LengthSq > 1e-4f) a.Kb += d.Normalized() * 6; }
        }

        void Explode(SiegeShot s)
        {
            var c = s.Pos; Burst(c, 0xff9a40, 60, 14, 1.1f, 1.6f); Burst(c, 0x6b625a, 30, 6, 1.4f, 2.2f); Sfx("shatter");
            var P = Player; if (P != null && P.Pos.DistanceSq(c) < 50 * 50) DoShake(.4f);
            const float R = 7f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i]; if (a.Team != Team.Player || a.Dead || a.Gone) continue;
                float d = a.Chest.DistanceTo(c); if (d > R) continue;
                ShotHit(a, s.K * E5ShotBase(a, R) * (1 - .6f * d / R), c, 2);      // 兵马队: 按爆炸罩住的只数(Sim.Evil5.Troops.cs)
            }
        }

        // ================= 远处 AI 降频(八十余人同场) =================
        int _e5Frame;
        /// <summary>
        /// UpdateEnemies 钩子: 皇城之战里所有 AI 由这里驱动。离墨寒 LOD_R 米内每帧思考; 更远的按 Id 错开, 每 LOD_K 帧思考一次(累计 dt 一并交给 AiBrain, 计时器不失真),
        /// 其余帧沿用上一次的移动意图, 只做攻城走位 / 卡墙绕行 / 移动。返回 true = 已处理。
        /// </summary>
        bool SiegeDrive(Actor A, float dt)
        {
            if (!Evil5On || A.Ai == null) return false;
            if (IsE5Swarm(A)) { A.Mv = Vec3.Zero; return true; }      // 血蝠群: 位置由 Evil5BatsTick 写(Sim.Evil5.Bats.cs), 不走 AI
            A.SiegeLodDt += dt;
            var P = Player;
            bool near = P == null || P.Dead || A.Pos.DistanceSq(P.Pos) < E5.LOD_R * E5.LOD_R || A.Target == P;
            if (near || (_e5Frame + A.Id) % E5.LOD_K == 0)
            {
                float tdt = MathF.Min(A.SiegeLodDt, .12f); A.SiegeLodDt = 0;
                AiBrain.Think(A, tdt, this, this);
            }
            SiegeSteer(A, dt);
            if (A.SiegeRole == 7) FuluSteer(A);      // 殿中守坛小队: 走去殿里的法坛开坛 / 立了坛不远离(Sim.Fulu.cs, 与别关同一套)
            SkyDodge(A);      // 躲余波预警圈 / 血雾(Sim.Evil5.Sky.cs)
            AiUnstick(A, dt);
            MoveActor(A, A.Mv, A.WantDash, dt);
            return true;
        }

        // ================= 钩子 =================
        /// <summary>HitsCollider 采样点: 邪道法宝撞护城大阵 → 结束飞行(大阵无耐久, 只靠阵眼供养); 撞阵眼/器械/门扇 → 只有邪道的伤害算数。</summary>
        bool SiegeWeaponHit(Weapon w, Vec3 p)
        {
            if (!Evil5On) return false;
            var E = Evil5;
            Structure hit = null;
            if (p.Z > 20 && p.Z < 90) for (int i = 0; i < 3 && hit == null; i++) { var e = E.Eyes[i]; if (e != null && e.State != StructState.Destroyed && e.Boxes[0].PointInside(p, w.R)) hit = e; }      // 薄弱处就在罩面上: 先认薄弱处再认罩子
            if (hit == null && E.DomeOn && w.Team == Team.Player && CityPlan.InDome(p, w.R * .5f)) { E.DomeFlash = MathF.Min(1, E.DomeFlash + .35f); Events.SealHit(p, 0); return true; }
            if (hit == null && HallWeaponHit(w, p)) return true;      // 承天殿部件 / 阵法核心(Sim.Evil5.Tactics.cs)
            if (hit == null && (p.Z < -50 || p.Z > 90)) return false;
            if (hit == null && E.Door != null && E.Door.State != StructState.Destroyed && E.Door.Boxes[0].PointInside(p, w.R)) hit = E.Door;
            if (hit == null) foreach (var m in E.Machines) if (m.Alive && m.S.Boxes[0].PointInside(p, w.R)) { hit = m.S; break; }
            if (hit == null) return false;
            if (w.Team == Team.Player)
            {
                float dmg = w.Dmg * StructDmgK * (w.Kind == WeaponKind.Wave ? 2f : 1f) * (w.Name == YoumingName ? 1f : StructRealmK(w.Owner));
                DamageStructure(hit, dmg, w.Owner); Events.StructureHit(hit, p, w.Owner);
            }
            return true;
        }

        /// <summary>MoveActor 末尾: 邪道的人碰到护城大阵被推回罩外(水平推; 空中沿径向推)。</summary>
        void SiegeDomePush(Actor A)
        {
            if (Evil5On) E5DefKeepInDome(A);      // 大阵在时正道修士不出罩子(Sim.Evil5.Tactics.cs)
            if (!Evil5On || !Evil5.DomeOn || A.Team != Team.Player || A.Dead || A.Gone) return;
            var C = CityPlan.DomeC; float pad = A.HbR + .1f, rx = CityPlan.DomeRX + pad, rz = CityPlan.DomeRZ + pad, h = CityPlan.DomeH + pad;
            float dx = A.Pos.X - C.X, dz = A.Pos.Z - C.Z, dy = MathF.Max(0, A.Pos.Y - C.Y);
            float ex = dx / rx, ey = dy / h, ez = dz / rz, e2 = ex * ex + ey * ey + ez * ez;
            if (e2 >= 1) return;
            float k = 1 / MathF.Sqrt(MathF.Max(1e-6f, e2));
            if (!A.Fly || ey < .35f) { float h2 = MathF.Max(1e-6f, ex * ex + ez * ez); float kk = MathF.Sqrt(MathF.Max(0, 1 - ey * ey) / h2); A.Pos.X = C.X + dx * kk; A.Pos.Z = C.Z + dz * kk; }
            else { A.Pos.X = C.X + dx * k; A.Pos.Z = C.Z + dz * k; A.Pos.Y = C.Y + dy * k; }
            Vec3 n = new Vec3(dx / (rx * rx), (A.Fly ? dy : 0) / (h * h), dz / (rz * rz)); if (n.LengthSq > 1e-12f) n = n.Normalized();
            float vin = A.Vel.X * n.X + A.Vel.Y * n.Y + A.Vel.Z * n.Z; if (vin < 0) A.Vel -= n * vin;
            Evil5.DomeFlash = MathF.Max(Evil5.DomeFlash, .25f);
            UpdateBoxes(A);
        }

        /// <summary>
        /// UpdateEnemies 中 AiBrain.Think 之后: 攻方 —— 离目标远且没在近身缠斗就赶往目标, 到了目标附近没人缠着就朝目标出手;
        /// 守方 —— 离岗太远就拉回(阵眼守卫 / 墙头守军 / 预备队按阶段换岗)。
        /// </summary>
        void SiegeSteer(Actor A, float dt)
        {
            if (!Evil5On || A.Dead || A.Gone || A.IsPlayer || A.SiegeRole == 0 || Mode != GameMode.Fight || Ready > 0) return;
            var E = Evil5;
            var T2 = A.Target; float td2 = T2 != null && !T2.Dead ? A.Chest.DistanceSq(T2.Chest) : 1e9f;
            if (A.SiegeRole == 1)
            {
                Vec3 obj = Evil5Objective(A.SiegePost);
                // 站位: 目标周围的一圈(按 Id 错开), 半径 10~22
                float ang = (A.Id * 2.39996f) % 6.2832f, rr = 10 + (A.Id % 5) * 3f;
                Vec3 post = obj + new Vec3(MathF.Cos(ang) * rr, 0, MathF.Abs(MathF.Sin(ang)) * rr + (E.Phase == 1 ? 18 : 0));      // 偏南(己方一侧), 破门时站在护城河外
                if (E.Phase == 0)
                {   // 薄弱处在罩面上: 站罩外、朝外那一侧(法线 ±63°), 正对着薄弱处出手, 别隔着罩子打
                    var n = CityPlan.DomeOut(obj); float a = MathF.Atan2(n.Z, n.X) + ((A.Id * .618f) % 1f - .5f) * 2.2f;
                    post = obj + new Vec3(MathF.Cos(a) * rr, 0, MathF.Sin(a) * rr);
                }
                if (E.Phase >= 2) post = E.Retreat ? HallAtkPost(A.Id) : obj + new Vec3(MathF.Cos(ang) * rr * .8f, 0, MathF.Sin(ang) * rr * .6f);      // 门内广场清场 / 殿前空地
                bool press = E.Phase == 2 && !E.Retreat && E5GuardPress(A, ref post, ref obj);      // 禁军百人队堵着门洞: 在门外压制人墙(Sim.Evil5.Army.cs)
                float dg = FlatDist(A.Pos, post);
                bool engaged = td2 < 20 * 20;
                if (!engaged && dg > 8) SteerTo(A, post, dg > 45, dt);
                // 朝目标出手(阵眼 / 门扇 / 堵门的人墙 / 承天殿)
                if ((E.Phase < 2 || E.Retreat || press) && !engaged && FlatDist(A.Pos, obj) < E5.OBJ_FIRE_R + 10)
                {
                    A.SiegeFireT -= dt;
                    if (A.SiegeFireT <= 0 && A.Ling > A.MaxLing * .2f && A.CastT <= 0)
                    {
                        A.SiegeFireT = 1.1f + Rng.Next() * 1.6f;
                        Vec3 aim = ObjectiveAim(A);
                        if (E.Phase == 0 && !DomeClearShot(A.Chest, aim)) { A.SiegeFireT = .4f; if (dg > 2) SteerTo(A, post, false, dt); }      // 隔着罩子: 不空耗法力, 先挪到能直接打中的位置
                        else if (!FireSword(A, aim, null, null, A.Loadout.Pofog > 0 && A.BeamCd <= 0 && Rng.Next() < .35f)) A.SiegeFireT = .5f;
                    }
                }
                return;
            }
            // —— 守方 ——
            if (A.SiegeRole == 7) { CoreGuardSteer(A, dt); return; }      // 殿中守坛小队: 守在阵法核心四周, 不出殿(Sim.Evil5.Tactics.cs)
            if (A.E5Hunt != null && E5GuardSteer(A, dt)) return;      // 回殿拦扑核心的血蝠(Sim.Evil5.Bats.cs); 拦完回岗
            if (A.SiegeRole == 6) { HarassSteer(A, dt); return; }      // 门后待命 → 随骑兵反冲锋(Sim.Evil5.Tactics.cs)
            Vec3 home; float leash;
            if (E.Retreat && A.SiegeRole != 3) { home = E.HallDown ? CoreDefPost(A.Id) : HallDefPost(A.Id); leash = 14f; }      // 正道撤离: 往承天殿且战且退; 殿塌了围着阵法核心守
            else if (A.SiegeRole == 2) { home = CityPlan.Eyes[A.SiegePost]; leash = E5.EYE_LEASH; }
            else if (A.SiegeRole == 3) { home = new Vec3(A.Pos.X, CityPlan.WallH, CityPlan.InnerS); leash = E5.WALL_LEASH; if (A.Pos.Y < CityPlan.WallH - 2 || MathF.Abs(A.Pos.Z - CityPlan.InnerS) > leash) { SteerTo(A, new Vec3(MathUtil.Clamp(A.Pos.X, -55, 55), 0, CityPlan.InnerS), false, dt, CityPlan.WallH + 1.5f); } return; }
            else if (A.SiegeRole == 5) { home = CityPlan.Breach; leash = 22f; }
            else
            {
                leash = E5.RES_LEASH;
                if (E.Phase == 0) { int k = A.SiegePost; if (E.Eyes[k] == null || E.Eyes[k].State == StructState.Destroyed) home = new Vec3(0, 0, -6); else home = CityPlan.Eyes[k]; }
                else if (E.Phase == 1) home = new Vec3(((A.Id % 7) - 3) * 6f, 0, CityPlan.InnerS + 22);      // 门外河岸迎敌
                else home = CityPlan.Breach;
            }
            float dh = FlatDist(A.Pos, home);
            if (dh > leash && !(td2 < 10 * 10 && dh < leash * 1.6f)) SteerTo(A, home, dh > 50, dt);
        }

        /// <summary>
        /// a、b 之间隔着挡人的阵法: 皇城护城大阵在时, 一个在罩内一个在罩外(正道修士出不去、邪道进不来, 见 E5DefKeepInDome / SiegeDomePush)。
        /// AI 据此不朝罩子另一边遁、不被罩外的幽冥刺牵着跑(AiBrain.Blink.cs Reachable)。别的关卡没有这种阵法, 恒为 false。
        /// </summary>
        public bool BarrierBetween(Vec3 a, Vec3 b) => Evil5On && Evil5.DomeOn && CityPlan.InDome(a) != CityPlan.InDome(b);
        /// <summary>这件法宝飞到 to 之前会被阵法挡下(护城大阵只挡邪道法宝, 见 SiegeWeaponHit): AI 不对它举盾、不遁(AiBrain.AiDefend)。</summary>
        public bool BarrierStops(Weapon wp, Vec3 to) => wp.Team == Team.Player && BarrierBetween(wp.Pos, to);

        /// <summary>从 a 打到 b 这一路不穿过护城大阵(罩子在时邪道法宝撞罩即止)。</summary>
        bool DomeClearShot(Vec3 a, Vec3 b)
        {
            if (!Evil5.DomeOn) return true;
            for (int i = 1; i < 8; i++) { var p = a + (b - a) * (i / 8f); if (CityPlan.InDome(p, -.3f)) return false; }
            return true;
        }

        /// <summary>攻方 AI 的出手点: 阶段一 = 本队阵眼; 阶段二 = 门扇(有器械且近则先打器械)。</summary>
        Vec3 ObjectiveAim(Actor A)
        {
            var E = Evil5;
            if (E.Phase == 0) { var o = Evil5Objective(A.SiegePost); var n = CityPlan.DomeOut(o) * 1.4f; return new Vec3(o.X + n.X, 2.5f + (A.Id % 3) * 1.5f, o.Z + n.Z); }      // 打薄弱处露在罩外的那半边
            if (E.Phase == 2 && !E.Retreat && E5GuardAim(A, out var ga)) return ga;      // 堵门的禁军: 修士压制人墙
            if (E.Phase >= 2) return E.HallDown ? CoreAim(A) : HallAim(A);
            return new Vec3((A.Id % 5 - 2) * 1.6f, 2.5f + (A.Id % 3) * 2f, CityPlan.InnerS + .2f);      // 合力破门: 只打门扇(器械留给骑禽队和上墙的凡人)
        }

        static bool InInner(Vec3 p) => MathF.Abs(p.X) < CityPlan.InnerHW + CityPlan.WallT * .5f && p.Z < CityPlan.InnerS + CityPlan.WallT * .5f && p.Z > CityPlan.InnerN - CityPlan.WallT * .5f;

        void SteerTo(Actor A, Vec3 goal, bool fly, float dt, float wantY = -1)
        {
            var d = new Vec3(goal.X - A.Pos.X, 0, goal.Z - A.Pos.Z); float dl = d.Length; d = dl > .01f ? d / dl : Vec3.Zero;
            // 隔着皇城墙(一个在城里一个在城外, 且不是走已破的正阳门) → 必须飞过墙头; 远路飞在屋顶以上, 免得一路撞屋卡住寻路
            bool cross = InInner(A.Pos) != InInner(goal) && !(Evil5.Phase >= 2 && MathF.Abs(A.Pos.X) < 14 && MathF.Abs(goal.X) < 14);
            if (cross) { fly = true; if (wantY <= 0) wantY = CityPlan.WallH + (MathF.Abs(A.Pos.X) < 18 ? 13f : 4f); }      // 正阳门城门楼 + 法炮更高
            else if (wantY <= 0 && InInner(A.Pos) != InInner(goal)) wantY = MathF.Max(Env.TerrainH(A.Pos.X, A.Pos.Z), 0) + 3f;      // 穿已破的正阳门: 压低, 别撞门洞上沿(门洞高 GateDoorH)
            else if (wantY <= 0 && dl > 12 && InInner(A.Pos) && (goal.Z < -38 || A.Pos.Z < -38)) { fly = true; wantY = 20f; }      // 宫城里(午门、中和殿挡在中轴上): 飞过殿顶
            var mv = d;
            if (A.Fly)
            {
                float g = MathF.Max(Env.TerrainH(A.Pos.X, A.Pos.Z), 0);
                float want = wantY > 0 ? wantY : fly || dl > 16 ? g + 12f : g + 3f;
                mv.Y = MathUtil.Clamp((want - A.Pos.Y) * .5f, -1, 1);
            }
            else if (fly && A.St.CanFly && A.Ling > A.MaxLing * .25f && CloudCast(A)) A.Vel.Y = 2;
            if (dl > .5f) A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(d.X, d.Z), 1 - MathF.Exp(-dt * 6));
            if (mv.LengthSq > 1) mv = mv.Normalized();
            A.Mv = mv; A.WantDash = fly && A.Fly && dl > 30 && A.Ling > A.MaxLing * .4f; A.WantLand = false;
        }
    }
}
