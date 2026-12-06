using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 正道第六章「酣战」: 陆沉(结丹圆满, 高级青云心法)率一队禁军攻打被魔道占领的观星楼。设计见 Docs/SETTINGS_正道第六章·酣战.md, 地图见 Core/World/GuanxingPlan.cs。
    // 钩子: StartFight(StartGuanxingFight) / Sim.Step(UpdateGuanxing) / UpdateEnemies(GxDrive: 凡人兵不走 AiBrain)。剑盾兵正面挡已并入各关通用的 MortalShieldDamage(Sim.MortalArms.cs)。
    // 黑甲军(魔道收编的凡人叛军)与禁军(陆沉带来的凡人军队)都是凡人(Realm 0, 无护体真气, 不会飞, 会高跳), 是 Actor(Kind = gx_soldier),
    // 作战由通用凡人逻辑 Sim.Mortal(MortalStep: 先打敌方凡人、再帮己方修士、躲范围招)驱动, 本文件只按任务派岗位(GxTask: 警报、上撤、断后、守高层、突击、骑兵守地面、走楼梯)。
    // 箭/床弩是 MortalArmy 的轻量投射物(GxShot), 血星是关卡自带的。外面一开打(警报)楼里所有人立刻行动: 黑甲兵沿木梯往高处撤、各层梯口留人断后; 禁军有路就往上打。
    // 没有禁制: 楼外空域、天井都是通的, 主角可以直接飞上观星台; 楼体各部件(墙段/窗/柱/门)各自有耐久, 打坏哪块哪块通(GuanxingPlan)。
    // 离线模拟可把主角交给 AI(PlayerProxy), 胜负以 Gx.Won / 主角死亡判定。

    /// <summary>第六章数值(开发/离线调参用 public static)。</summary>
    public static class GxTune
    {
        /// <summary>小队技能(AiState.Skill): 筑基 / 结丹(霍蚀、宁无归)。原值; 魔道小队的气血、伤害一律不打折。</summary>
        public static float SquadSkill = .7f, LeaderSkill = .8f;
        /// <summary>小队: 防御法宝使用率 / 光束使用率(原值)。</summary>
        public static float SquadDefP = .8f, SquadBeamP = .9f;
        /// <summary>禁军编制: 弓手 / 剑盾 / 枪 / 骑兵(骑兵只在外院, 进不了楼)。</summary>
        public static int AllyArchers = 10, AllyShields = 10, AllySpears = 10, AllyCavalry = 10;      // 十人一队(用户定): 盾、枪、弓、骑各一队, 共 40 人 4 队
        /// <summary>禁军爬一层木梯的秒数(±20%)、走到楼门/梯口的超时(超时直接算走到)。</summary>
        public static float AllyClimbT = 6f, AllyWalkMax = 20f;
        /// <summary>
        /// 实体木梯: 梯上的步速倍率(相对平地跑速 4.3 米/秒; .6 ≈ 一架梯走 5~6 秒, 与原先抽象爬梯的 6 秒相当)、放人上梯的间隔(秒; 两路并行, 同一路前后约 1 米)、
        /// 在梯上一跑走不完的超时(秒, 超时直接算走到下一个路点 —— 兜底, 正常用不到)。AllyClimbT 现在只用于木梯被毁后的攀索。
        /// </summary>
        public static float AllyStairSpd = .6f, AllyStairGap = .2f, AllyStairMax = 12f;
        /// <summary>
        /// 禁军自己破门: 主角已经过了观星门(翻墙进院 / 上了楼)、门还没破 → 禁军围到门前用刀斧枪杆劈门, 每人每秒对门造成 AllyBreachDps 点耐久伤害。
        /// 门 2600: 三十多人约 35~45 秒劈开一道门(主角十几剑、几秒钟)。凡人打不动石墙, 只打门。
        /// </summary>
        public static float AllyBreachDps = 2.5f;
        /// <summary>
        /// 禁军突击(开打之后): 不等任何楼层状态, 有路就往上打; 本层 AllyEngageR 米内有黑甲兵 → 就地接战(梯口断后的那一小队就是这样被吃掉的), 否则直奔木梯上楼。
        /// </summary>
        public static float AllyEngageR = 25f;
        /// <summary>筑基队正(两边)护着本队打: 只看得见本队脚下高度上下 LeadUpR 米以内的敌人(不飞去追头顶的修士、把灵力耗在半空)。</summary>
        public static float LeadUpR = 8f;
        /// <summary>禁军登观星台要等陆沉到了四层(AllyRally = true; 不然几十个凡人先上台, 被守台的三名修士白白屠掉)。四层以下不等。</summary>
        public static bool AllyRally = true;
        /// <summary>警报后楼内一~三层每层留在本层梯脚断后的黑甲兵人数(刀盾、长枪、弓手轮着挑离梯脚最近的); 一层的两名骑兵上不了楼, 二层床弩手守床弩, 也留下。</summary>
        public static int RearGuard = 3;
        /// <summary>魔道修士盯死陆沉(AiState.Prefer = "player")。false = 谁近打谁, 贴身的禁军也会挨剑。</summary>
        public static bool SquadPreferHero = true;
        /// <summary>小队与主角不在同一层多少秒后, 改为经天井/楼门追过去。</summary>
        public static float SquadApartT = 4f;
        /// <summary>
        /// 观星台三人开场就守在台上; 楼下 SummitHoldT 秒没有进展(破门、登上新的一层、有黑甲兵阵亡)就下楼找主角(三层那三名掩护上撤的邪修同时出击)。
        /// 主角登台或打伤他们则立刻开打。这是"主角站桩必输"的来源: 没人往上打, 楼顶的人自己下来。
        /// </summary>
        public static float SummitHoldT = 75f;
        /// <summary>
        /// 霍蚀转仪: 主角进入此距离(米)或他气血跌破此比例, 才撒手迎战(一旦迎战不再回去转仪)。
        /// 现值 12 米 / 60%: 陆沉近身或把他打到六成血, 霍蚀就撒手迎战("先杀霍蚀, 可止血星"仍成立)。曾为凑胜率改成 0/0(到死不出手), 已撤销。
        /// </summary>
        public static float ChannelR = 12f, ChannelHpK = .6f;
        /// <summary>
        /// 凡人兵器的伤害: 箭 / 短刀 / 腰刀(剑盾兵) / 枪 / 骑枪冲撞 —— 2026-12-06 起兵器是独立物件, 数值只在兵器表 MortalArms(Sim.MortalArms.cs)里,
        /// 这几个旧名字读写都转到那张表上(同一种兵器各关一致)。床弩是守城器械、血星是法术, 仍在这里。
        /// </summary>
        public static float ArrowDmg { get => MortalArms.Bow.Dmg; set => MortalArms.Bow.Dmg = value; }
        public static float SwordDmg { get => MortalArms.Knife.Dmg; set => MortalArms.Knife.Dmg = value; }
        public static float ShieldDmg { get => MortalArms.Saber.Dmg; set => MortalArms.Saber.Dmg = value; }
        public static float SpearDmg { get => MortalArms.Spear.Dmg; set => MortalArms.Spear.Dmg = value; }
        public static float CavDmg { get => MortalArms.Lance.Dmg; set => MortalArms.Lance.Dmg = value; }
        public static float BallistaDmg = 18, StarDmg = 30;
        /// <summary>弓箭冷却(秒, ±20% 随机)、射程、箭速、散布(每 30 米偏差米数)。</summary>
        public static float ArrowCd = 3.6f, ArcherRange = 55, ArrowSpeed = 46, ArrowSpread = 1.6f;
        /// <summary>全体凡人出手间隔倍率(&gt;1 更慢)。</summary>
        public static float FireK = 1f;
        public static float BallistaCd = 7f, BallistaAim = 1.6f, BallistaSpeed = 72;
        /// <summary>凡人气血倍率(凡人基础 30; 结丹一剑约 17): 弓手 / 剑盾 / 枪 / 骑兵 / 校尉 / 床弩手。弓手、枪兵一剑倒, 盾兵靠盾, 骑兵两剑。</summary>
        public static float ArcherHpK = .5f, ShieldHpK = 1f, SpearHpK = .55f, CavHpK = 1.1f, OfficerHpK = 1.5f, CrewHpK = .5f;
        /// <summary>盾: 耐久(可挡的伤害总量)、正面挡下后只吃的比例、正面锥(cos)、一击超过此值直接破盾(剑气/重斩)。旧名字, 转到兵器表 MortalArms.Shield。</summary>
        public static float ShieldGuard { get => MortalArms.Shield.Dur; set => MortalArms.Shield.Dur = value; }
        public static float ShieldBlockK { get => MortalArms.Shield.BlockK; set => MortalArms.Shield.BlockK = value; }
        public static float ShieldCone { get => MortalArms.Shield.Cone; set => MortalArms.Shield.Cone = value; }
        public static float ShieldBreakDmg { get => MortalArms.Shield.BreakDmg; set => MortalArms.Shield.BreakDmg = value; }
        /// <summary>凡人武者纵跳初速(约 4.8 米高)。</summary>
        public static float JumpV = 14.5f;
        /// <summary>骑兵冲锋速度倍率(相对凡人跑速 4.3 米/秒)。</summary>
        public static float CavChargeK = 3.6f;
        /// <summary>血星引: 间隔 / 预警 / 半径。</summary>
        public static float StarT = 15f, StarWarn = 2.2f, StarR = 4.5f;
        /// <summary>
        /// 开局破损(魔道先前强攻过一轮; 用关卡种子随机, 同一种子可复现, GxWreck): 各类部件直接塌掉的比例 —— 院墙段 / 楼墙段(含窗间槛墙) / 木窗棂 / 大柱 / 楼板(只在 GuanxingPlan.WreckableSlab 允许的格子里抽);
        /// 没塌的部件有 WreckHurt 的比例带伤, 剩 WreckHpMin~WreckHpMax 的耐久。观星门、楼门只带伤(剩 WreckGateMin~WreckGateMax), 不塌(禁军要劈门)。
        /// 不碰: 木梯、拒马、床弩、观星台台面、南院墙(墙头有弓手)、三层南窗(理想打法的入口)、浑天仪机关柱。
        /// </summary>
        public static float WreckWall = .12f, WreckWindow = .35f, WreckPillar = .12f, WreckSlab = .3f, WreckHurt = .5f, WreckHpMin = .35f, WreckHpMax = .85f, WreckGateMin = .5f, WreckGateMax = .8f;
        /// <summary>浑天仪机关(打坏四层标记大柱 → 浑天仪炸开): 观星台上所有敌人震荡秒数(不能行动, 只触发一次)。</summary>
        public static float ArmillaryStunT = 5f;
    }

    public enum GxAct { Idle, Move, Aim, Wind, Jump, Charge, Wheel }

    /// <summary>一名凡人兵(黑甲军或禁军; Actor 之外的关卡状态, 外观层按它摆姿势)。</summary>
    public sealed class GxSoldier
    {
        public Actor A; public GuanxingPlan.Role Role; public int Floor; public Vec3 Home; public float HomeYaw;
        public float Cd, MeleeCd, ActT, ChargeT; public GxAct Act; public bool Active, Routed, Fixed, Struck, ChargeHit; public int Mount = -1;
        /// <summary>
        /// 盾的剩余耐久(旧字段名; 盾现在是独立的兵器物件 A.OffArm, 见 Sim.MortalArms.cs)。没盾 / 盾碎了 = 0。
        /// 设 &gt; 0 = 修好 / 换一面新盾(测试复位用), 设 0 = 盾直接没了(不发碎片事件)。
        /// </summary>
        public float Guard
        {
            get { var a = A?.OffArm; return a != null && !a.Broken && a.Kind == ArmKind.Shield ? a.Dur : 0; }
            set
            {
                if (A == null) return; var a = A.OffArm;
                if (value > 0) { if (a == null || a.Broken) a = A.OffArm = new MortalArm { Def = MortalArms.Shield, Holder = A, Pos = A.Pos }; a.Dur = value; }
                else if (a != null) { a.Dur = 0; a.Broken = true; a.Holder = null; A.OffArm = null; }
            }
        }
        public Vec3 Aim, ChargeDir; public float ShotT = -99, StrikeT = -99;
        /// <summary>禁军(陆沉一方)。Tgt = 当前对手(每半秒重选); Off = 跟随陆沉时的站位偏移; Climbing = 正赶往楼门/木梯或正在梯上。
        /// StairI = 上楼路点序号(0 梯脚旁候场 → 1 梯脚 → 2 转角平台 → 3 上层梯口, 见 GuanxingPlan.StairPath); Lane = 梯上靠哪一侧(±1, 两人并行);
        /// ClimbT &gt; 0 = 木梯被打坏, 正沿梯井的绳索攀上去(ClimbDur 秒, 人看得见、打得着); SpreadT &gt; 0 = 刚上到新的一层, 正从梯口散开到 Home。</summary>
        public bool Ally, Climbing; public Actor Tgt; public float PickT, ClimbT, ClimbDur, WalkT, SpreadT; public Vec3 Off; public int StairI, Lane = 1;
        /// <summary>禁军正在劈的门(观星门 / 楼门), 没有为 null。</summary>
        public Structure Breach;
        /// <summary>
        /// 任务(Sim.Guanxing 的 GxTask 每帧据此给通用凡人逻辑 Sim.Mortal 派岗位): 黑甲 0 外院守岗 / 1 梯口断后 / 2 上撤 / 3 守高层(四层、观星台);
        /// 禁军 0 突击(开打前跟着陆沉) / 5 骑兵守地面(观星门、楼门、一层梯口)。Want = 要去的层; Company = 开场所在层(编队、士气按它算)。
        /// </summary>
        public int Duty, Want, Company;
        /// <summary>就地接战的对手(每 .5 秒重挑; 禁军用)、重挑倒计时。</summary>
        public Actor Foe; public float TaskT;
    }

    /// <summary>箭 / 床弩矢(Kind 0 箭, 1 床弩)。Team = 射手阵营(只伤对面)。</summary>
    public sealed class GxShot { public int Kind; public Vec3 Pos, Vel; public float Age, Dmg; public Actor Src; public Team Team; }

    public sealed class GuanxingState
    {
        public Actor Hero; public int Stage, HeroFloor, MaxFloor; public bool Won, SummitSpawned;
        /// <summary>
        /// 警报: 外面一开打(陆沉越过院墙 / 观星门挨打 / 黑甲兵放箭或挨打 / 魔道修士出手)就拉响, 楼里所有人立刻行动 —— 一~三层的黑甲兵留一小队守梯口, 其余沿木梯往四层、观星台撤; 禁军开始突击。
        /// Sortie: 楼下长时间没有进展, 楼顶三人与三层三人出击(SummitHoldT)。
        /// </summary>
        public bool Alarm, Sortie; public float AlarmT = -1;
        /// <summary>两边的凡人兵都由通用凡人逻辑(Sim.Mortal)驱动; 箭矢也在这里。</summary>
        public readonly MortalArmy M = new MortalArmy();
        /// <summary>带队修士(编制: 十人队一名筑基什长, 百人一名结丹; 两边都有, 不计入魔道小队、不算胜负)。</summary>
        public readonly List<Actor> Cadre = new List<Actor>();
        /// <summary>黑甲军(敌)。</summary>
        public readonly List<GxSoldier> Soldiers = new List<GxSoldier>();
        /// <summary>禁军(陆沉带来的凡人军队)。</summary>
        public readonly List<GxSoldier> Allies = new List<GxSoldier>();
        public int AlliesAlive(int floor = -1) { int n = 0; foreach (var s in Allies) if (!s.A.Dead && (floor < 0 || s.Floor == floor)) n++; return n; }
        /// <summary>统计: 禁军射中/砍中魔道修士的次数、禁军杀敌数。</summary>
        public int AllyHitsOnSquad, AllyKills;
        public List<GxShot> Shots => M.Shots;
        public readonly List<Actor> Squad = new List<Actor>();
        public Structure Gate, Door; public readonly Structure[] Ballistae = new Structure[3];
        /// <summary>开局破损: 观星门开场剩的耐久(挨打判警报用)、开局塌掉 / 带伤的部件数。</summary>
        public float GateHp0 = -1; public int Wrecked, Hurt;
        /// <summary>浑天仪机关: 标记柱、已炸(只一次)、炸开的时刻、被震荡的人与剩余秒数、开场提示已给。</summary>
        public Structure Marked; public bool Blasted, SwitchTold; public float BlastT = -1, ShockLeft; public readonly List<Actor> Shocked = new List<Actor>();
        /// <summary>各层木梯(下标 1..4 = 从该层往上的那架)。StairGateT = 该梯最近一次放人上梯的时刻(梯上两人并行、前后隔开, 不挤成一团); StairUsed = 累计从该梯走上去的人数。</summary>
        public readonly Structure[] Stairs = new Structure[6]; public readonly float[] StairGateT = new float[6]; public readonly int[] StairUsed = new int[6], StairEntered = new int[6], RopeUsed = new int[6];
        /// <summary>主角到过的层(只为第一次到时喊一句); 各层校尉(按开场所在层)。</summary>
        public readonly bool[] Seen = new bool[6]; public readonly GxSoldier[] Officers = new GxSoldier[6];
        /// <summary>各层(1..4)已肃清: 警报后本层没有活着的黑甲兵(三层还要那三名邪修倒下或离层)。只给 HUD 打勾, 禁军不看它。</summary>
        public readonly bool[] Cleared = new bool[6];
        /// <summary>三层掩护上撤的三人(开场就在三层梁上)。</summary>
        public readonly List<Actor> Ambush = new List<Actor>();
        public bool GateBarked, SummitBarked, DoorDown; public int LastAlive = -1;
        /// <summary>血星: 进行中 / 落点 / 剩余预警秒 / 下一颗倒计时。</summary>
        public bool StarOn; public Vec3 StarPos; public float StarWarnT, StarT = 8f; public int StarN, StarHits;
        /// <summary>Elapsed: 开战秒数; SummitT: 楼下最近一次有进展的时刻(守台三人据此判断"拖过 SummitHoldT")。</summary>
        public float Elapsed, SummitT; public int ArrowHits, MeleeHits, Blocks;
        public Actor Deputy, Leader;
        public int SoldiersAlive(int floor = -1) { int n = 0; foreach (var s in Soldiers) if (!s.A.Dead && !s.Routed && (floor < 0 || s.Floor == floor)) n++; return n; }
        public int SquadAlive { get { int n = 0; foreach (var a in Squad) if (!a.Dead) n++; return n; } }
    }

    public partial class Sim
    {
        public const string GxKind = "guanxing", GxSoldierKind = "gx_soldier";
        public GuanxingState Gx;
        /// <summary>第六章台词(story6_lines.json), 由 Game 层或测试注入。</summary>
        public StoryLines Story6;
        public bool GxOn => Gx != null && FightKind == GxKind;
        readonly Dictionary<Actor, GxSoldier> _gxOf = new Dictionary<Actor, GxSoldier>();
        StoryLines _gxS1, _gxS2, _gxS3; bool _gxStories;

        public static readonly string[] GxStageText =
        {
            "破开观星门（禁军要走门；你可以御剑翻墙）",
            "冲过外院，破开楼门",
            "一层承露堂：守军正沿楼梯往上撤，追上去",
            "二层列宿廊：截住上撤的守军",
            "三层璇玑阁：击败掩护上撤的邪修，截住上撤的守军",
            "四层司天监：守军集结于此，会同禁军攻破，登观星台",
            "观星台：击败魔道小队（先杀霍蚀，可止血星）",
        };

        // ================= 开战 / 离开 =================
        bool StartGuanxingFight(string kind)
        {
            if (kind != GxKind) { if (Gx != null || _gxStories) ExitGuanxing(); return false; }
            FightKind = kind; Sandbox = false; Spar = false;
            RemoveEnemies();
            if (Env is GuanxingEnv) GxResetStructures(); else { LoadScene(GuanxingPlan.Scene); if (!(Env is GuanxingEnv)) Env = new GuanxingEnv(); }
            ResetEdgeThought(); SetupTownFight(false); Mortals.Clear(); Junior = null; Seal = null;
            EvilFailed = false; EvilFailText = ""; EvilTargets.Clear(); EvilLamp = null; PalaceBoss = null;
            if (!_gxStories) { _gxS1 = Story1; _gxS2 = Story2; _gxS3 = Story3; _gxStories = true; }
            Story1 = Story6 ?? new StoryLines(); Story2 = null; Story3 = null;      // 战斗喊话只取本章(否则第一章沈长老的话会冒出来)

            var G = Gx = new GuanxingState(); _gxOf.Clear(); _gxApart.Clear(); _gxNavStuck.Clear(); _gxNavSide.Clear(); _gxHold.Clear(); _gxHome.Clear(); _gxCover.Clear(); _gxLeadOf.Clear(); _gxJam.Clear();
            MortalReset(); GxArmyHooks(G.M);
            foreach (var s in Env.Structures)
            {
                string n = s.Name;
                if (n == "观星门") G.Gate = s; else if (n == "楼门") G.Door = s;
                else if (n.StartsWith("床弩", StringComparison.Ordinal)) G.Ballistae[n[n.Length - 1] - '1'] = s;
                else if (n.StartsWith("木梯·", StringComparison.Ordinal)) G.Stairs[n[3] - '0'] = s;
                else if (GuanxingPlan.IsMarked(s)) G.Marked = s;
            }
            GxWreck();      // 开局已破损: 魔道先前强攻过一轮
            _gxIndoor.Clear(); _gxAiFly.Clear();

            var P = Player; G.Hero = P;
            GxSetupHero(P);
            var sp = GuanxingPlan.Spawn; P.Pos = new Vec3(sp.X, FloorAt(sp.X, sp.Z), sp.Z); P.Vel = Vec3.Zero; P.Fly = false; P.OnGround = true;
            P.Yaw = MathF.PI; P.Input.CamYaw = 0; P.Input.CamPitch = -.08f; UpdateBoxes(P);

            foreach (var post in GuanxingPlan.Posts()) GxSpawnSoldier(post);
            foreach (var post in GuanxingPlan.AllyPosts(GxTune.AllyArchers, GxTune.AllyShields, GxTune.AllySpears, GxTune.AllyCavalry, T.BODY.ShieldRowSp)) GxSpawnSoldier(post, true);
            G.Seen[0] = true;
            G.SummitSpawned = true; G.SummitT = 0; GxSpawnSquad(5);      // 宁无归、霍蚀、鸦七开场就守在观星台(守台规则见 GxSquadNav)
            GxSpawnSquad(3);      // 血鹞、阴九、卜三娘开场就在三层梁上: 警报后掩护楼下的人上撤(不再靠踏入触发)
            GxCadre();            // 编制: 十人队一名筑基什长(两边都配)

            Group = false; HasFoes = true; EAlive = Count(Team.Enemy); EndT = 99f;
            Mode = GameMode.Fight; Ready = 2.0f; FightT = 0; BarkLast = -99;
            var sc = new List<ScriptedBark>(); var st = Story6?.Bark("gx_start");
            if (st != null) for (int i = 0; i < st.Count; i++) sc.Add(new ScriptedBark { T = .5f + i * 3f, Who = st[i].Who, Text = st[i].Text });
            Script = sc;
            Events.Hint(GxStageText[0], 8);
            return true;
        }

        /// <summary>开场提示(主角开局就被告知的浑天仪机关; 开打 8 秒后给, 主角第一次到四层再提一次)。</summary>
        public const string GxSwitchHint = "钦天监密报：四层司天监有一根做了记号的大柱，打断它，楼顶浑天仪会炸开，震住台上所有敌人五秒";

        /// <summary>
        /// 开局破损(魔道先前强攻过一轮): 用关卡种子(由本局随机数派生, 同一种子可复现)按 GxTune.Wreck* 给部件扣耐久、一部分直接塌掉(沿用部件的 Destroyed 状态, 外观层照常读)。
        /// 不碰木梯、拒马、床弩、观星台台面、南院墙、三层南窗、机关柱; 楼板只塌 GuanxingPlan.WreckableSlab 允许的格子(路线走得通)。直接改状态, 不走 DamageStructure(不砸人、不触发警报)。
        /// </summary>
        void GxWreck()
        {
            var G = Gx; var r = new Rng(1 + (int)(Rng.Next() * 999983)); bool any = false;
            foreach (var s in Env.Structures)
            {
                if (s.Indestructible || s.Massive || s.State == StructState.Destroyed) continue;      // 门楼 / 梁架 / 台沿 / 浑天仪(大体量, 2026-12-06 起可破坏)不碰
                string n = s.Name; bool gate = s == G.Gate || s == G.Door; float pBreak;
                if (gate) pBreak = 0;
                else if (n.StartsWith("院墙·南", StringComparison.Ordinal)) pBreak = 0;      // 墙头有弓手: 只伤不塌
                else if (n.StartsWith("院墙", StringComparison.Ordinal) || n.StartsWith("楼墙", StringComparison.Ordinal)) pBreak = n == "楼墙·3层南·窗2" ? -1 : GxTune.WreckWall;
                else if (n.StartsWith("窗·", StringComparison.Ordinal)) pBreak = n == "窗·3层南·2" ? -1 : GxTune.WreckWindow;
                else if (n.StartsWith("大柱·", StringComparison.Ordinal)) pBreak = GuanxingPlan.IsMarked(s) ? -1 : GxTune.WreckPillar;
                else if (n.StartsWith("楼面·", StringComparison.Ordinal)) pBreak = GuanxingPlan.WreckableSlab(s) ? GxTune.WreckSlab : -1;
                else continue;
                if (pBreak < 0) continue;      // 不碰
                float a = r.Next(), b = r.Next(), c = r.Next();
                if (a < pBreak) { s.Hp = 0; s.State = StructState.Destroyed; s.SetDestroyedBox(); G.Wrecked++; any = true; Events.StructureChanged(s); continue; }
                if (gate || b < GxTune.WreckHurt)
                {
                    float k = gate ? GxTune.WreckGateMin + (GxTune.WreckGateMax - GxTune.WreckGateMin) * c : GxTune.WreckHpMin + (GxTune.WreckHpMax - GxTune.WreckHpMin) * c;
                    s.Hp = s.MaxHp * k; var st = s.Hp < s.MaxHp * .6f ? StructState.Damaged : StructState.Intact;
                    if (st != s.State) { s.State = st; Events.StructureChanged(s); }
                    G.Hurt++; any = true;
                }
            }
            if (any) { _sBound.Clear(); Grid.Rebuild(Env); }
            G.GateHp0 = G.Gate != null ? G.Gate.Hp : -1;
        }

        // ================= 阁内不能飞(策划定; 敌我同规则) =================
        readonly Dictionary<Actor, bool> _gxIndoor = new Dictionary<Actor, bool>(), _gxAiFly = new Dictionary<Actor, bool>();

        /// <summary>把楼体部件恢复成完好(测试 / 开发指令用: 量"几剑打穿"这类数值时去掉开局破损)。</summary>
        public void GxRestoreParts() { if (Gx == null) return; GxResetStructures(); Gx.GateHp0 = Gx.Gate != null ? Gx.Gate.Hp : -1; Gx.Wrecked = Gx.Hurt = 0; }
        float _gxNoFlyHintT = -99;
        /// <summary>某处是否阁内(各层室内; 天井、观星台、楼外不算)。</summary>
        public bool GxNoFly(Vec3 p) => GxOn && GuanxingPlan.Indoor(p);

        /// <summary>
        /// 阁内不能飞: 会飞的人(主角、队友、敌方修士一律)在室内 → 驾云/御剑飞行压下来落地、以身合剑收招、梯云纵停住; AI 的驾云意愿在室内关掉(出了室内恢复)。
        /// 在室内起飞(上一帧已在室内、这一帧又飞起来) → 退还驾云的法力(按不出来)。从窗外飞进来那一下照常, 进屋后落地。
        /// </summary>
        void GxIndoorRule()
        {
            for (int i = 0; i < Actors.Count; i++)
            {
                var A = Actors[i]; if (A.Dead || A.Gone || A.Kind == GxSoldierKind) continue;
                bool inn = GuanxingPlan.Indoor(A.Pos); _gxIndoor.TryGetValue(A, out bool was); _gxIndoor[A] = inn;
                if (A.Ai != null)
                {
                    if (inn) { if (!_gxAiFly.ContainsKey(A)) _gxAiFly[A] = A.Ai.CanFly; A.Ai.CanFly = false; }
                    else if (_gxAiFly.TryGetValue(A, out bool cf)) { A.Ai.CanFly = cf; _gxAiFly.Remove(A); }
                }
                if (!inn) continue;
                bool flew = A.Fly || A.MergeT > 0 || A.TiyunT > 0;
                if (A.Fly && was && !A.CloudBroken) A.Ling = MathF.Min(A.MaxLing, A.Ling + T.CloudRide.Cost);      // 室内按了驾云: 按不出来, 法力退还
                if (A.MergeT > 0) { A.MergeT = 0; A.BlinkCd = MathF.Max(A.BlinkCd, MergeCd); }
                A.TiyunT = 0;
                if (A.Fly) { A.Fly = false; A.OnGround = false; A.WantLand = true; if (A.Vel.Y > 0) A.Vel.Y = 0; if (A.Vy > 0) A.Vy = 0; }
                if (flew && was && A.IsPlayer && Time - _gxNoFlyHintT > 4) { _gxNoFlyHintT = Time; Events.Hint("阁内无法飞行", 2); }
            }
        }

        // ================= 浑天仪机关 =================
        /// <summary>标记柱塌了: 观星台的浑天仪炸开, 台上(含台上空)所有敌人震荡 ArmillaryStunT 秒(不能行动)。只触发一次; 谁打的都算。</summary>
        void GxArmillaryBlast()
        {
            var G = Gx; if (G == null || G.Blasted) return;
            G.Blasted = true; G.BlastT = G.Elapsed; G.ShockLeft = GxTune.ArmillaryStunT; G.Shocked.Clear();
            foreach (var A in Actors) if (!A.Dead && !A.Gone && A.Team == Team.Enemy && GuanxingPlan.FloorOf(A.Pos) == 5) { G.Shocked.Add(A); Text(A.Chest, "震荡", "stun"); }
            var c = GuanxingPlan.Armillary + new Vec3(0, 3, 0); Burst(c, 0xffd27a, 60, 16, 1.4f, 2.6f); Burst(c, 0x9a7a40, 30, 9, 1.8f, 3.2f); Sfx("shatter"); DoShake(.6f);
            Events.Hint("浑天仪炸开了！观星台上的敌人被震住了", 4);
            GxShockTick(0);
        }

        /// <summary>震荡: 不能行动(硬直 + 定身 + 禁身法), 每帧按剩余秒数设, 到时清零(凡人兵站定时不走 MoveActor, 硬直不会自己衰减)。</summary>
        void GxShockTick(float dt)
        {
            var G = Gx; if (G.Shocked.Count == 0) return;
            G.ShockLeft -= dt; float left = MathF.Max(0, G.ShockLeft);
            foreach (var A in G.Shocked)
            {
                if (A.Dead) continue;
                A.Stagger = left; A.RootT = left; A.MoveLockT = left;
                if (left > 0) { A.Mv = Vec3.Zero; A.WantDash = false; A.MergeT = 0; A.CastT = MathF.Max(A.CastT, MathF.Min(left, .2f)); }
            }
            if (left <= 0) G.Shocked.Clear();
        }

        /// <summary>主角: 结丹圆满 + 青云心法 4 层(高级) + 观微诀 2 层, 全套法宝。</summary>
        public void GxSetupHero(Actor P)
        {
            P.Realm = 2; P.Stage = 3;
            int q = P.Gongfa.FindIndex(x => x.Id == "qingyun"); if (q < 0) P.Gongfa.Add(new GongfaLv("qingyun", 4)); else if (P.Gongfa[q].Lv < 4) P.Gongfa[q] = new GongfaLv("qingyun", 4);
            int g = P.Gongfa.FindIndex(x => x.Id == "guanwei"); if (g < 0) P.Gongfa.Add(new GongfaLv("guanwei", 2)); else if (P.Gongfa[g].Lv < 2) P.Gongfa[g] = new GongfaLv("guanwei", 2);
            P.Loadout = new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Pofog = 2, Palm = true };
            EnsurePools(P); ResetActor(P); ApplyRealm(P); P.Hp = P.MaxHp; P.Ling = P.MaxLing; P.Qi = P.MaxQi;
            P.Q = null; P.ShieldHeld = P.JadeHeld = P.QiHeld = false; Assist = true;
        }

        /// <summary>离开第六章: 恢复台词库, 清状态。</summary>
        public void ExitGuanxing()
        {
            if (_gxStories) { Story1 = _gxS1; Story2 = _gxS2; Story3 = _gxS3; _gxStories = false; }
            foreach (var kv in _gxAiFly) if (kv.Key.Ai != null) kv.Key.Ai.CanFly = kv.Value;
            Gx = null; _gxOf.Clear(); _gxLeadOf.Clear(); _gxJam.Clear(); _gxIndoor.Clear(); _gxAiFly.Clear(); MortalReset();
        }

        /// <summary>重来: 不重建场景, 按 id 把结构耐久/状态/盒子复原(外观层按状态刷新)。</summary>
        void GxResetStructures()
        {
            var fresh = GuanxingPlan.Build(); var byId = new Dictionary<int, Structure>(); foreach (var f in fresh) byId[f.Id] = f;
            foreach (var s in Env.Structures)
            {
                if (!byId.TryGetValue(s.Id, out var f)) continue;
                bool changed = s.State != f.State || MathF.Abs(s.Hp - f.Hp) > .01f;
                s.Hp = f.Hp; s.MaxHp = f.MaxHp; s.State = f.State; s.Boxes = f.Boxes;
                if (changed) Events.StructureChanged(s);
            }
            _sBound.Clear(); Grid.Rebuild(Env);
        }

        static string GxSoldierName(GuanxingPlan.Role r, bool ally)
        {
            string pre = ally ? "禁军" : "黑甲";
            return r == GuanxingPlan.Role.Archer ? pre + "弓手" : r == GuanxingPlan.Role.Shield ? pre + "盾兵" : r == GuanxingPlan.Role.Spear ? pre + "枪兵"
                : r == GuanxingPlan.Role.Cavalry ? pre + "骑兵" : r == GuanxingPlan.Role.Ballista ? "床弩手" : pre + "校尉";
        }

        void GxSpawnSoldier(GuanxingPlan.Post p, bool ally = false)
        {
            float y = p.Floor == 0 ? (!ally && MathF.Abs(p.Z - GuanxingPlan.CZ1) < 2 ? GuanxingPlan.CWallH : 0) : p.Floor >= 5 ? GuanxingPlan.SummitY : GuanxingPlan.FloorY(p.Floor);
            bool cav = p.R == GuanxingPlan.Role.Cavalry;
            // 与皇城同一个生成函数(Realm 0、无法宝、无护体真气、气血 = 凡人基础 × 兵种倍率): 同一兵种在各处一致
            var u = MortalSpawn(Gx.M, p.R, ally, ally ? Team.Player : Team.Enemy, GxSoldierName(p.R, ally), p.X, y, p.Z, p.Yaw);
            var s = u.S; var A = s.A;
            s.Floor = s.Company = s.Want = p.Floor; s.Mount = p.Mount; s.Cd = Rng.Range(.5f, 2.5f);
            s.Fixed = !ally && p.Floor == 0 && y > 4;      // 墙头弓手: 不下墙
            u.Group = p.Floor; u.Slot = ally ? Gx.Allies.Count : Gx.Soldiers.Count;
            if (s.Fixed) { u.Wall = true; u.X0 = A.Pos.X - .6f; u.X1 = A.Pos.X + .6f; u.Z0 = A.Pos.Z - .6f; u.Z1 = A.Pos.Z + .6f; }
            u.Leash = cav ? 70 : p.R == GuanxingPlan.Role.Shield ? 20 : 12;
            // 站位偏移(禁军跟着陆沉时: 盾/枪在身边 3~6 米, 弓手 7~11 米, 骑兵 10~16 米; 两边在梯脚候场、攀索时也按它散开)
            float r = p.R == GuanxingPlan.Role.Archer ? Rng.Range(7f, 11f) : cav ? Rng.Range(10f, 16f) : Rng.Range(3f, 6f), a = Rng.Range(0f, MathF.PI * 2);
            s.Off = new Vec3(MathF.Sin(a) * r, 0, MathF.Cos(a) * r);
            if (ally)
            {
                u.Group = cav ? 3 : p.R == GuanxingPlan.Role.Shield ? 0 : p.R == GuanxingPlan.Role.Spear ? 1 : 2;
                if (cav) s.Duty = 5;
                Gx.Allies.Add(s);
            }
            else Gx.Soldiers.Add(s);
            _gxOf[A] = s;
            if (!ally && p.R == GuanxingPlan.Role.Officer) Gx.Officers[p.Floor] = s;
        }

        // ================= 编制(用户定的全局规则, 与皇城同一套 MortalCadre / MortalOrganize) =================
        readonly Dictionary<Actor, MortalSquad> _gxLeadOf = new Dictionary<Actor, MortalSquad>();
        /// <summary>
        /// 两边都按人数配带队修士: 十人一队一名筑基什长(每满百人一名结丹百夫长; 本章两边都不满百, 没有)。
        /// 人数都取整十, 每队正好十人: 黑甲军 70 人按开场所在层编队(外院 20 人两队, 一~四层、观星台各 10 人一队: 7 名筑基);
        /// 禁军 40 人按兵种编队(盾、枪、弓、骑各一队: 4 名筑基; 骑兵那一队守地面)。队正阵亡: 沿用 Sim.Mortal 的规则(本队受挫后撤, 再并入邻队)。
        /// 什长是普通修士 AI(AiBrain), 护着本队(MortalLeadTick); 队伍换了层, 什长经天井/楼门飞过去(GxLeaderNav)。不计入魔道小队、不算胜负。
        /// </summary>
        void GxCadre()
        {
            var G = Gx; var M = G.M; int li = 0;
            void Org(Func<MortalUnit, bool> pick, bool ally)
            {
                int n = 0; foreach (var u in M.Units) if (pick(u)) n++;
                if (n == 0) return;
                MortalCadre(n, out int zj, out _, out _);
                var leaders = new List<Actor>(); Vec3 c = Vec3.Zero; int k = 0; foreach (var u in M.Units) if (pick(u)) { c += u.A.Pos; k++; } c /= k;
                for (int i = 0; i < zj; i++, li++)
                {
                    string sect = ally ? "qingyun" : (li % 2 == 0 ? "fengyu" : "wudu");
                    string name = ally ? "青云什长" : sect == "fengyu" ? "风雨楼什长" : "雾都什长";
                    string look = ally ? (i % 2 == 0 ? "bailu" : "hansong") : (i % 2 == 0 ? "xueying" : "guishou");
                    if (ally ? li % 2 == 1 : li % 3 == 2) { sect = ally ? "longhu" : "mingyue"; name = ally ? "龙虎坛什长" : "冥约会什长"; look = sect; }      // 符箓两派(Sim.Fulu.cs): 禁军随军的龙虎坛道士 2 名 / 黑甲军里的冥约会契客 2 名, 人数境界不变
                    leaders.Add(GxSpawnLeader(ally, name, sect, look, c));
                }
                foreach (var sq in MortalOrganize(M, pick, leaders, null))
                {
                    var L = sq.Leader; if (L == null) continue; _gxLeadOf[L] = sq;
                    var sc = sq.Center; float ly = sc.Y + .1f; L.Pos = new Vec3(sc.X + 1.5f, GroundAt(sc.X + 1.5f, ly + .3f, sc.Z + 2), sc.Z + 2); UpdateBoxes(L);
                    if (GuanxingPlan.InTower(L.Pos.X, L.Pos.Z, -.5f) && L.Pos.Y < ly - 2) { L.Pos.Y = ly; L.Fly = true; L.OnGround = false; }      // 脚下是天井: 悬在本层高度
                }
            }
            for (int f = 0; f <= 5; f++) { int ff = f; Org(u => !u.Def && u.S.Company == ff, false); }
            Org(u => u.Def && u.S.Role != GuanxingPlan.Role.Cavalry, true);
            Org(u => u.Def && u.S.Role == GuanxingPlan.Role.Cavalry, true);
            EAlive = Count(Team.Enemy);
        }

        Actor GxSpawnLeader(bool ally, string name, string sect, string look, Vec3 at)
        {
            var spec = new ActorSpec
            {
                Kind = "fighter", Name = name, Team = ally ? Team.Player : Team.Enemy, Realm = 1, Stage = Rng.Int(3), Evil = !ally, Fly = false, HbR = .44f, Look = look,
                Loadout = Sects.LoadoutOf(sect), Gongfa = Sects.GongfaOf(sect, 1), X = at.X, Y = at.Y, Z = at.Z,
            };
            spec.Ai = MortalCadreAi(GxTune.SquadSkill, spec.Loadout);
            spec.Loadout.Yudeng = false;
            var A = SpawnUnit(spec); A.Sect = sect; A.Def.Shield.Name = Sects.GuardName(A); if (A.Ai != null) A.Ai.Monk = false;
            ApplyKit(A, sect, L => { L.Yudeng = false; L.Piaoyao = false; });      // 法宝多样化: 带队修士按门派模板轮流取(Sim.Kits.cs); 本关仍不带羽灯、飘摇
            Gx.Cadre.Add(A); return A;
        }

        void GxSpawnSquad(int floor)
        {
            foreach (var d in GuanxingPlan.Squad)
            {
                if (d.Floor != floor) continue;
                float y0 = floor >= 5 ? GuanxingPlan.SummitY : GuanxingPlan.FloorY(floor);
                bool lead = d.Realm >= 2;
                var spec = new ActorSpec
                {
                    Kind = "fighter", Name = d.Name, Team = Team.Enemy, Realm = d.Realm, Stage = d.Stage, Evil = true, Fly = true, HbR = .46f, Look = d.Sect,
                    Loadout = Sects.LoadoutOf(d.Sect), Gongfa = Sects.GongfaOf(d.Sect, d.Gf), X = d.X, Y = y0 + (floor >= 5 ? 1.5f : 4.5f), Z = d.Z,
                    Ai = new AiState { Skill = lead ? GxTune.LeaderSkill : GxTune.SquadSkill, Sense = true, CanFly = true, WantFly = true, Want = 9, AtkMin = 1.6f, AtkMax = 2.9f, Aggr = 1f, WaveP = 0, BeamP = GxTune.SquadBeamP, PalmP = .3f, DefP = GxTune.SquadDefP, MistUse = true, Prefer = GxTune.SquadPreferHero ? "player" : null, YudengP = .5f },
                };
                var A = SpawnUnit(spec); A.Sect = d.Sect; A.Def.Shield.Name = Sects.GuardName(A); if (A.Ai != null) A.Ai.Monk = false;
                var H = Gx.Hero; if (H != null) A.Yaw = MathUtil.LookYaw(H.Pos.X - A.Pos.X, H.Pos.Z - A.Pos.Z);
                Gx.Squad.Add(A); _gxHome[A] = A.Pos; if (floor >= 5) _gxHold.Add(A); else { Gx.Ambush.Add(A); _gxCover.Add(A); }
                if (d.Name == GuanxingPlan.DeputyName) Gx.Deputy = A; if (d.Name == GuanxingPlan.LeaderName) Gx.Leader = A;
            }
            EAlive = Count(Team.Enemy);
        }

        // ================= 每帧 =================
        void UpdateGuanxing(float dt)
        {
            var G = Gx; if (G == null || FightKind != GxKind || Mode != GameMode.Fight) return;
            var H = G.Hero;
            if (!G.Won) EndT = MathF.Max(EndT, 99f);      // 楼上还有人: 别让"当前在场敌人全灭"的结算抢先
            if (Ready > 0 || H == null) return;
            G.Elapsed += dt;
            int hf = GuanxingPlan.FloorOf(H.Pos); G.HeroFloor = hf; if (hf > G.MaxFloor) G.MaxFloor = hf;
            // —— 进程(只进不退): 0 门外 / 1 外院 / 2..5 到过一~四层 / 6 到过观星台 ——
            bool gateOpen = G.Gate == null || G.Gate.State == StructState.Destroyed;
            int stg = G.MaxFloor >= 5 ? 6 : G.MaxFloor >= 1 ? 1 + G.MaxFloor : gateOpen || H.Pos.Z < GuanxingPlan.CZ1 - 1 ? 1 : 0;
            if (stg > G.Stage)
            {
                G.Stage = stg; G.SummitT = G.Elapsed; Events.Hint(GxStageText[stg], 7); Sfx("cue");
                if (stg == 2) GxSay("gx_door", true);
            }
            if (gateOpen && !G.GateBarked) { G.GateBarked = true; G.SummitT = G.Elapsed; GxSay("gx_gate", true); }
            if (G.Door != null && G.Door.State == StructState.Destroyed && !G.DoorDown) { G.DoorDown = true; G.SummitT = G.Elapsed; }      // 楼门被打破只算一次进展(原先门破而主角没进楼时每帧都算, 禁军替站桩的主角破了门, 守台的人就永远不下楼)
            // —— 主角第一次到某层: 喊一句(只是台词, 不触发任何东西) ——
            for (int f = 1; f <= 5; f++)
            {
                if (G.Seen[f] || hf != f) continue;
                G.Seen[f] = true;
                if (f <= 4) GxSay("gx_floor" + f, true);
                if (f == 4 && G.Marked != null && G.Marked.State != StructState.Destroyed) Events.Hint("标了记号的大柱就在这一层：打断它，震住楼顶的人", 6);
                if (f == 3 && G.Ambush.Exists(a => !a.Dead && !a.Gone)) GxSay("gx_ambush", true);
            }
            // —— 警报: 外面一开打, 楼里所有人立刻行动(不看主角到了哪一层) ——
            if (!G.Alarm && GxAlarmNow(H, hf)) GxRaiseAlarm();
            // —— 黑甲兵、黑甲军的筑基队正、魔道小队有人阵亡也算楼下有进展 ——
            int alive = G.SoldiersAlive() + G.SquadAlive; foreach (var c in G.Cadre) if (c.Team == Team.Enemy && !c.Dead) alive++;
            if (alive < G.LastAlive) G.SummitT = G.Elapsed; G.LastAlive = alive;
            if (!G.SummitBarked && G.MaxFloor >= 5) { G.SummitBarked = true; GxSay("gx_summit", true); }
            // —— 楼下久无进展: 楼顶三人、三层三人出击(站桩必输) ——
            if (!G.Sortie && !G.Won && G.Elapsed - G.SummitT > GxTune.SummitHoldT) { G.Sortie = true; if (!G.Alarm) GxRaiseAlarm(); }
            // —— 各层肃清(只给 HUD 打勾; 禁军不等它) ——
            for (int f = 1; f <= 4; f++)
            {
                if (G.Cleared[f] || !G.Alarm || G.SoldiersAlive(f) > 0) continue;
                if (f == 3 && G.Ambush.Exists(a => !a.Dead && !a.Gone && GuanxingPlan.FloorOf(a.Pos) == 3 && GuanxingPlan.InTower(a.Pos.X, a.Pos.Z))) continue;
                G.Cleared[f] = true;
                if (hf == f) GxSay(f == 4 ? "gx_heaven" : "gx_grille", true);
            }
            // —— 活动范围(只限水平: 外院 + 门前广场; 没有高度限制) / 凡人不出楼身(台沿当栏杆) ——
            for (int i = 0; i < Actors.Count; i++)
            {
                var A = Actors[i]; if (A.Dead || A.Gone || A.Kind == GxSoldierKind) continue;
                GxConfine(A);
            }
            GxRail();
            GxIndoorRule();      // 阁内不能飞(敌我同规则)
            GxShockTick(dt);     // 浑天仪机关的震荡
            if (!G.SwitchTold && G.Elapsed > 8f) { G.SwitchTold = true; Events.Hint(GxSwitchHint, 9); }
            // —— 凡人: 按任务派岗位(上撤/断后/守高层/突击/守地面/走楼梯/劈门), 再交给通用凡人逻辑打仗 ——
            if (!H.Dead) { GxTasks(dt); MortalStep(G.M, dt); }      // 胜后黑甲兵已 Gone, 禁军照常走(收尾 / 测试里接着上楼)
            // —— 血星引 ——
            GxStar(dt);
            // —— 胜负 ——
            if (!G.Won && G.SummitSpawned && G.SquadAlive == 0)
            {
                G.Won = true; G.Shots.Clear(); G.StarOn = false;
                foreach (var s in G.Soldiers) if (!s.A.Dead) { s.Routed = true; s.A.Gone = true; }
                foreach (var c in G.Cadre) if (!c.Dead && c.Team == Team.Enemy) c.Gone = true;      // 黑甲军的什长随残兵一起降了
                GxSay("gx_win", true); EAlive = Count(Team.Enemy); EndT = MathF.Min(EndT, 2.2f); SlowK = .3f; SlowT = 1.2f; DoShake(.6f);
            }
            if (G.Deputy != null && G.Deputy.Dead && !G.Deputy.LowBark) { G.Deputy.LowBark = true; GxSay("gx_deputy_down", true); }
        }

        /// <summary>会飞的人在楼外: 只把水平位置夹回地图(外院 + 门前广场), 高度不限。</summary>
        void GxConfine(Actor A)
        {
            if (GuanxingPlan.InTower(A.Pos.X, A.Pos.Z, .9f) || !(A.Fly || !A.OnGround)) return;
            float cx = A.Pos.X, cz = A.Pos.Z; GuanxingPlan.ClampArea(ref cx, ref cz); A.Pos.X = cx; A.Pos.Z = cz;
        }

        /// <summary>楼里的凡人(黑甲/禁军, 不会飞)不出楼身: 台沿当栏杆, 墙被打穿了也不从洞口走出去、不被击退出楼(否则跳一下就摔下观星台)。</summary>
        void GxRail()
        {
            var G = Gx; float lim0 = GuanxingPlan.TH - .9f;
            for (int pass = 0; pass < 2; pass++)
                foreach (var s in pass == 0 ? G.Soldiers : G.Allies)
                {
                    var A = s.A; if (s.Floor < 1 || A.Dead || A.Gone) continue;
                    float lim = lim0 - A.HbR, dx = A.Pos.X - GuanxingPlan.TC.X, dz = A.Pos.Z - GuanxingPlan.TC.Z;
                    if (MathF.Abs(dx) > lim || MathF.Abs(dz) > lim)
                    {
                        A.Pos.X = GuanxingPlan.TC.X + MathUtil.Clamp(dx, -lim, lim); A.Pos.Z = GuanxingPlan.TC.Z + MathUtil.Clamp(dz, -lim, lim);
                        A.Vel.X = 0; A.Vel.Z = 0; A.Kb = Vec3.Zero; UpdateBoxes(A);
                    }
                    // 梯井口(二层起每层楼面西南角的洞)围着栏杆: 站在本层楼面上的凡人不会从井口掉下去(正在梯上的不算)
                    if (s.Floor < 2 || (s.Climbing && s.StairI >= 2) || s.ClimbT > 0) continue;
                    float fy = s.Floor >= 5 ? GuanxingPlan.SummitY : GuanxingPlan.FloorY(s.Floor);
                    if (MathF.Abs(A.Pos.Y - fy) > .8f || !GuanxingPlan.InWell(A.Pos.X, A.Pos.Z, A.HbR)) continue;
                    float dn = A.Pos.Z - (GuanxingPlan.WellZ0 - A.HbR), de = GuanxingPlan.WellX1 + A.HbR - A.Pos.X, ds = GuanxingPlan.WellZ1 + A.HbR - A.Pos.Z;      // 井口西边是墙: 往北(梯口)、往东、往南(平台上方的楼面)推
                    if (dn <= de && dn <= ds) A.Pos.Z = GuanxingPlan.WellZ0 - A.HbR; else if (de <= ds) A.Pos.X = GuanxingPlan.WellX1 + A.HbR; else A.Pos.Z = GuanxingPlan.WellZ1 + A.HbR;
                    A.Vel.X = 0; A.Vel.Z = 0; A.Kb = Vec3.Zero; UpdateBoxes(A);
                }
        }

        /// <summary>DamageStructure 钩子: 楼体某部件被打坏 → 站在它上面的人往下掉(墙头弓手不再钉在原地), 在部件实际高度炸开碎砖。</summary>
        void GxStructureFell(Structure st)
        {
            if (Gx == null || FightKind != GxKind || st.Boxes.Count == 0) return;
            if (GuanxingPlan.IsMarked(st) || st.Name == "浑天仪") GxArmillaryBlast();      // 浑天仪机关柱塌了(浑天仪本身被打碎: 机关同样炸开, 只一次)
            float y0 = float.MaxValue, y1 = 0; foreach (var b in st.Boxes) { y0 = MathF.Min(y0, b.Y0); y1 = MathF.Max(y1, b.Y1); }
            for (int pass = 0; pass < 2; pass++)
                foreach (var s in pass == 0 ? Gx.Soldiers : Gx.Allies)
                {
                    var A = s.A; if (A.Dead || A.Gone) continue;      // 逐个盒子比高度: 木梯的踏板一级一个高度, 站在哪一级都得掉
                    foreach (var b in st.Boxes) if (MathF.Abs(A.Pos.Y - b.Y1) <= .8f && b.PointInside(new Vec3(A.Pos.X, b.Y1, A.Pos.Z), A.HbR))
                    {
                        A.OnGround = false; s.Fixed = false;
                        var u = MortalOf(A); if (u != null && u.Wall) { u.Wall = false; u.X0 = u.Z0 = -1e9f; u.X1 = u.Z1 = 1e9f; }      // 墙头弓手脚下的墙段塌了: 落地接着打
                        break;
                    }
                }
            var c = new Vec3(st.X, (y0 + y1) * .5f, st.Z); Burst(c, 0x8a5a48, 26, 7, 1.1f, 1.8f); Burst(c, 0x5a4a40, 14, 4, 1.4f, 2.4f);
        }

        // ================= 黑甲军 =================
        GxSoldier GxSoldierOf(Actor A) => A != null && _gxOf.TryGetValue(A, out var s) ? s : null;

        /// <summary>
        /// UpdateEnemies 钩子(返回 true = 已处理): 凡人兵不交给 AiBrain —— 决策在 UpdateGuanxing 里由 MortalStep 做完(想走的速度已预写进 Vel),
        /// 这里只做一次零输入 MoveActor(重力/碰撞/击退/惯性; 皇城同一做法)。站定不动的跳过整套碰撞(数十兵同屏时的主要开销)。
        /// 修士: 魔道小队跨层追人 / 守台 / 掩护(GxSquadNav), 带队修士跟着本队换层(GxLeaderNav)。
        /// </summary>
        bool GxDrive(Actor A, float dt)
        {
            if (A.Kind != GxSoldierKind)
            {
                if (Gx != null && FightKind == GxKind && Gx.ShockLeft > 0 && Gx.Shocked.Contains(A)) { A.Mv = Vec3.Zero; MoveActor(A, Vec3.Zero, false, dt); return true; }      // 浑天仪震荡: 不能行动
                return GxSquadNav(A, dt) || GxLeaderNav(A, dt);
            }
            if (Gx != null && FightKind == GxKind && A.Mv.LengthSq < 1e-4f && A.OnGround && !A.Fly && A.Kb.LengthSq < .0025f && A.Vel.X * A.Vel.X + A.Vel.Z * A.Vel.Z < .0025f && MathF.Abs(A.Vel.Y) < .05f && MathF.Abs(A.Vy) < .05f)
            { A.Vel.X = 0; A.Vel.Z = 0; A.Hspeed = 0; return true; }
            MoveActor(A, Vec3.Zero, false, dt); return true;
        }

        readonly Dictionary<Actor, float> _gxApart = new Dictionary<Actor, float>();
        readonly Dictionary<Actor, Vec3> _gxNavStuck = new Dictionary<Actor, Vec3>();
        readonly Dictionary<Actor, float> _gxNavSide = new Dictionary<Actor, float>();
        readonly HashSet<Actor> _gxHold = new HashSet<Actor>(), _gxCover = new HashSet<Actor>(); readonly Dictionary<Actor, Vec3> _gxHome = new Dictionary<Actor, Vec3>();
        /// <summary>
        /// 魔道小队跨层追人: 与主角不在同一层超过 GxTune.SquadApartT 秒 → 接管移动, 经天井(楼内) / 楼门(进出楼)飞到主角那层再交回 AiBrain。
        /// AiBrain 不懂楼层, 否则会隔着楼板干耗(或卡在楼门上方的墙角)。返回 true = 本帧已处理。
        /// </summary>
        bool GxSquadNav(Actor A, float dt)
        {
            var G = Gx; if (G == null || FightKind != GxKind || G.Won || A.Dead || A.Gone || !G.Squad.Contains(A) || G.Hero == null || G.Hero.Dead) return false;
            // 观星台三人守着浑天仪: 主角登台(或在台下打伤他们)前不下楼, 悬在原位盯着天井
            if (_gxHold.Contains(A))
            {
                // 霍蚀转浑天仪施血星引: 主角不近身(ChannelR 米)、他没掉到半血以下, 就守在仪旁不出手
                bool channel = A == G.Deputy && A.Hp > A.MaxHp * GxTune.ChannelHpK && A.Pos.DistanceTo(G.Hero.Pos) > GxTune.ChannelR;
                if (!channel && (G.MaxFloor >= 5 || A.Hp < A.MaxHp - .5f || G.Sortie)) _gxHold.Remove(A);
                else { GxHover(A, dt); return true; }
            }
            // 三层三人掩护上撤: 陆沉进了二~四层(楼内)、或打伤他们、或楼下久无进展(出击) → 放开手脚(之后照常跨层追陆沉);
            // 否则守在三层: 有禁军上到三层就迎上去打(交给 AiBrain), 被引离三层就飞回来, 没人来就悬在梁上
            if (_gxCover.Contains(A))
            {
                int hc = G.HeroFloor;
                if (G.Sortie || A.Hp < A.MaxHp - .5f || (hc >= 2 && hc <= 4)) _gxCover.Remove(A);
                else
                {
                    if (GxInFloor(A.Pos) != 3) return GxFlyRoute(A, dt, 3, _gxHome[A], 0f);
                    foreach (var s in G.Allies) if (!s.A.Dead && s.Floor == 3 && s.A.Pos.DistanceTo(A.Pos) < 30) return false;
                    GxHover(A, dt); return true;
                }
            }
            return GxFlyRoute(A, dt, G.HeroFloor, G.Hero.Pos, GxTune.SquadApartT);
        }

        /// <summary>某处所在层(贴着外墙算楼外 0; 楼内 1..4; 观星台 5)。</summary>
        static int GxInFloor(Vec3 p) => GuanxingPlan.InTower(p.X, p.Z, .9f) ? Math.Max(1, GuanxingPlan.FloorOf(p)) : 0;

        /// <summary>守位的修士: 悬在原位(开场位置), 面朝陆沉。</summary>
        void GxHover(Actor A, float dt)
        {
            var home = _gxHome.TryGetValue(A, out var hp0) ? hp0 : A.Pos; var d = home - A.Pos; var hmv = d.Length > .6f ? d.Normalized() * .6f : Vec3.Zero;
            var H0 = Gx.Hero; A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(H0.Pos.X - A.Pos.X, H0.Pos.Z - A.Pos.Z), 1 - MathF.Exp(-dt * 4));
            A.WantDash = false; A.Mv = hmv; MoveActor(A, hmv, false, dt);
        }

        /// <summary>带队修士: 本队换了层(上撤 / 突击上楼 / 进楼), 什长离开本队所在层超过 1.5 秒就经天井/楼门飞过去; 同层时交回 AiBrain(MortalLeadTick 管护队、回队)。</summary>
        bool GxLeaderNav(Actor A, float dt)
        {
            var G = Gx; if (G == null || FightKind != GxKind || G.Won || A.Dead || A.Gone || !_gxLeadOf.TryGetValue(A, out var sq) || sq.Alive == 0) return false;
            var at = GxAnchor(sq); return GxFlyRoute(A, dt, GxInFloor(at), at, 1.5f);
        }

        /// <summary>本队的位置: 人最多的那一层上的人的重心(梯上走着的不算拖后腿)。</summary>
        Vec3 GxAnchor(MortalSquad sq)
        {
            Span<int> n = stackalloc int[6]; foreach (var u in sq.Men) if (!u.A.Dead && !u.A.Gone) n[Math.Min(5, Math.Max(0, u.S.Floor))]++;
            int best = 0; for (int f = 1; f < 6; f++) if (n[f] > n[best]) best = f;
            Vec3 c = Vec3.Zero; int k = 0; foreach (var u in sq.Men) if (!u.A.Dead && !u.A.Gone && u.S.Floor == best) { c += u.A.Pos; k++; }
            return k > 0 ? c / k : sq.Center;
        }

        /// <summary>
        /// 会飞的人换层: 与目标(层 hf、位置 tpos)不在同一层超过 wait 秒 → 接管移动, 经天井(楼内) / 楼门(进出楼)飞过去再交回 AiBrain。
        /// AiBrain 不懂楼层, 否则会隔着楼板干耗(或卡在楼门上方的墙角)。返回 true = 本帧已处理。
        /// </summary>
        bool GxFlyRoute(Actor A, float dt, int hf, Vec3 tpos, float wait)
        {
            var G = Gx; int af = GxInFloor(A.Pos);
            _gxApart.TryGetValue(A, out float apart);
            bool sky(int f) => f == 0 || f == 5;      // 楼外 / 观星台: 露天, 彼此之间直接飞
            bool below = af == 0 && hf == 5 && A.Pos.Y < GuanxingPlan.SummitY + 1;      // 楼外低处 → 观星台: 先贴着楼身拔高, 免得一头撞在外墙上
            bool above = af == 5 && hf == 0;      // 观星台 → 楼外: 先越过台沿飞出楼身范围(AiBrain 会贴着台沿走、或一头扎进天井)
            if (af == hf || (sky(af) && sky(hf) && !below && !above)) { if (apart > 0) _gxApart[A] = 0; return false; }
            apart += dt; _gxApart[A] = apart; if (apart < wait) return false;
            var c = GuanxingPlan.TC; float doorZ = c.Z + GuanxingPlan.TH, topY = GuanxingPlan.SummitY + 3; Vec3 mv;
            bool doorOpen = G.Door != null && G.Door.State == StructState.Destroyed;
            Vec3 Toward(float x, float y, float z) { var d = new Vec3(x - A.Pos.X, (y - A.Pos.Y) * .5f, z - A.Pos.Z); float l = d.Length; return l > .01f ? d / MathF.Max(1f, l) : Vec3.Zero; }
            Vec3 Atrium(float ty) => GuanxingPlan.InAtrium(A.Pos.X, A.Pos.Z, 2f) ? new Vec3((c.X - A.Pos.X) * .1f, MathUtil.Clamp((ty - A.Pos.Y) * .5f, -1, 1), (c.Z - A.Pos.Z) * .1f) : Toward(c.X, A.Pos.Y, c.Z);
            if (af >= 1 && af <= 4 && hf == 0)
            {   // 出楼: 一层且楼门已破 → 从楼门出去; 否则顺天井升到楼顶, 再从露天飞下去(交回 AiBrain)
                if (af > 1 || !doorOpen) mv = Atrium(topY);
                else if (A.Pos.Z < doorZ - 6 || MathF.Abs(A.Pos.X) > 2.5f) mv = Toward(0, 2.5f, doorZ - 4);
                else mv = A.Pos.Y > 4f ? new Vec3(-A.Pos.X * .2f, -1, 0) : Toward(0, 2.5f, doorZ + 8);      // 门洞只有 7 米高: 先落低再穿
            }
            else if (af == 0 && hf >= 1)
            {   // 进楼: 主角在一层且楼门已破 → 走楼门; 否则先在楼外拔高到观星台上空, 再从天井降下去
                if (hf == 1 && doorOpen)
                {
                    float ox = MathF.Abs(A.Pos.X) < 1 ? 1 : MathF.Sign(A.Pos.X), wx = GuanxingPlan.TH + 7;
                    if (A.Pos.Z < doorZ - .5f) mv = MathF.Abs(A.Pos.X) < wx - 2 ? Toward(ox * wx, 2.5f, A.Pos.Z) : Toward(ox * wx, 2.5f, doorZ + 8);      // 在楼侧/楼后: 先绕到楼前
                    else if (MathF.Abs(A.Pos.X) > 2.5f || A.Pos.Z > doorZ + 7) mv = Toward(0, 2.5f, doorZ + 5);
                    else mv = A.Pos.Y > 4f ? new Vec3(-A.Pos.X * .2f, -1, 0) : Toward(0, 2.5f, doorZ - 8);
                }
                else mv = A.Pos.Y < topY - 1 ? new Vec3(0, 1, 0) : Toward(c.X, topY, c.Z);
            }
            else if (below) mv = new Vec3(0, 1, 0);
            else if (above) { var H1 = tpos; mv = Toward(H1.X, GuanxingPlan.SummitY + 4, H1.Z); mv.Y = MathUtil.Clamp((GuanxingPlan.SummitY + 4 - A.Pos.Y) * .5f, -1, 1); }
            else mv = Atrium(hf >= 5 ? GuanxingPlan.SummitY + 2 : GuanxingPlan.FloorY(hf) + 2.5f);      // 楼内换层(含观星台 ↔ 楼内): 先到天井, 再升降
            // 卡住(柱子挡在直线上): 1 秒内几乎没动 → 侧移 1.2 秒
            if (!_gxNavStuck.TryGetValue(A, out var ns)) ns = new Vec3(A.Pos.X, 0, A.Pos.Z);
            float side = 0; _gxNavSide.TryGetValue(A, out side);
            if (MathF.Abs(side) > .01f) { side -= MathF.Sign(side) * dt; if (MathF.Abs(side) < .02f) side = 0; float sg = MathF.Sign(side); mv = new Vec3(-mv.Z * sg, mv.Y, mv.X * sg) * .9f + mv * .3f; }
            else if (apart - wait > 1f && ((int)(apart * 1f) != (int)((apart - dt) * 1f)))
            {
                float moved = MathF.Sqrt((A.Pos.X - ns.X) * (A.Pos.X - ns.X) + (A.Pos.Z - ns.Z) * (A.Pos.Z - ns.Z)) + MathF.Abs(A.Pos.Y - ns.Y);
                if (moved < .6f) side = Rng.Next() < .5f ? 1.2f : -1.2f;
                _gxNavStuck[A] = A.Pos;
            }
            _gxNavSide[A] = side;
            bool inn = GuanxingPlan.Indoor(A.Pos);      // 阁内不能飞: 走到天井再起飞
            if (!A.Fly && A.St.CanFly && !inn) { A.Fly = true; A.OnGround = false; }
            if (inn) mv.Y = 0;
            A.WantLand = inn; A.WantDash = false;
            if (mv.X * mv.X + mv.Z * mv.Z > .01f) A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(mv.X, mv.Z), 1 - MathF.Exp(-dt * 6));
            A.Mv = mv; MoveActor(A, mv, false, dt);
            return true;
        }

        // ================= 凡人: 给通用凡人逻辑(Sim.Mortal)的地形与关卡钩子 =================
        void GxArmyHooks(MortalArmy M)
        {
            M.Apart = GxApart; M.Keep = GxKeepIn; M.Anchor = GxAnchor; M.Route = GxRoute;
            M.Rear = u => u.S.Home;      // 什长阵亡: 往自己的岗位退
            // 床弩手: 床弩还在就操弩, 毁了改用弓
            M.Mounted = u => { var s = u.S; if (s.Role != GuanxingPlan.Role.Ballista || s.Mount < 0) return false; var b = Gx?.Ballistae[s.Mount]; if (b == null || b.State == StructState.Destroyed) { s.Mount = -1; return false; } return true; };
            // 士气: 本队(开场所在层)的校尉活着出手快(×1.25), 阵亡了慢(×.77); 禁军没有校尉
            M.Morale = u => { var s = u.S; var o = !s.Ally && s.Company >= 0 && s.Company < 6 ? Gx?.Officers[s.Company] : null; return o == null ? 1f : o.A.Dead ? 1f / 1.3f : 1f / .8f; };
            M.OnHit = (H, src, kind) =>
            {
                var G = Gx; if (G == null) return;
                if (H == G.Hero) { if (kind == 0) G.ArrowHits++; else if (kind == 1) G.MeleeHits++; else G.Blocks++; return; }
                if (kind == 2 || src == null || src.Team != Team.Player || !IsMortalSoldier(src)) return;
                if (!IsMortalSoldier(H)) G.AllyHitsOnSquad++;
                if (H.Dead) G.AllyKills++;
            };
        }

        /// <summary>CanSee 钩子: 观星楼里 AI 修士(两边的什长、魔道小队)不隔着楼板/外墙选目标(6 米内照样看得见); 换层追人由 GxFlyRoute 负责。玩家本人不受限。</summary>
        bool GxWalled(Actor obs, Actor tgt) => Gx != null && FightKind == GxKind && !obs.IsPlayer && obs.Chest.DistanceSq(tgt.Chest) > 36
            && (GxApart(obs.Pos, tgt.Pos) || (_gxLeadOf.ContainsKey(obs) && MathF.Abs(tgt.Pos.Y - GxSquadY(obs)) > GxTune.LeadUpR));      // 队正护着本队打: 不去追本队头顶 / 脚下 LeadUpR 米外的人

        /// <summary>队正所带那一队(人最多那一层)的脚下高度。</summary>
        float GxSquadY(Actor L) => _gxLeadOf.TryGetValue(L, out var sq) && sq.Alive > 0 ? GxAnchor(sq).Y : L.Pos.Y;

        /// <summary>两点之间隔着走不过去、也看不穿的东西: 楼内不同层(楼板); 楼内(观星台除外)与楼外(墙); 观星门没破时院内外(墙头上的不算)。</summary>
        bool GxApart(Vec3 a, Vec3 b)
        {
            bool ia = GuanxingPlan.InTower(a.X, a.Z, -.5f), ib = GuanxingPlan.InTower(b.X, b.Z, -.5f);
            if (ia && ib) return GuanxingPlan.FloorOf(a) != GuanxingPlan.FloorOf(b);
            if (!ia && !ib) return a.Y < GuanxingPlan.CWallH - 1.5f && b.Y < GuanxingPlan.CWallH - 1.5f && !GxSameSide(a, b);
            return GuanxingPlan.FloorOf(ia ? a : b) != 5;
        }

        // ================= 警报 =================
        /// <summary>外面开打了没有: 陆沉越过院墙(或进了楼) / 观星门挨打 / 有黑甲兵放过箭、挨过打 / 魔道修士出手。</summary>
        bool GxAlarmNow(Actor H, int hf)
        {
            var G = Gx;
            if (hf >= 1 || H.Pos.Z < GuanxingPlan.CZ1 - 1) return true;
            if (G.Gate != null && G.Gate.Hp < (G.GateHp0 >= 0 ? G.GateHp0 : G.Gate.MaxHp) - .5f) return true;      // 开局带伤的门: 比开场时再少才算挨打
            foreach (var s in G.Soldiers) if (s.A.Dead || s.A.Hp < s.A.MaxHp - .01f || s.ShotT > -50f) return true;
            foreach (var q in G.Squad) if (!q.Dead && !_gxHold.Contains(q) && !_gxCover.Contains(q)) return true;
            return false;
        }

        /// <summary>
        /// 拉响警报: 楼里所有人立刻行动(不等主角上到哪一层)。一~三层: 每层留 GxTune.RearGuard 人(刀盾、长枪、弓手轮着挑离梯脚最近的)在本层梯脚断后,
        /// 一层的骑兵(上不了楼梯)、二层守床弩的也留下; 其余沿实体木梯往上撤 —— 刀盾长枪撤到四层守梯口, 弓手、校尉撤上观星台。四层、观星台原地固守(刀盾长枪挪到梯口)。外院照常守。
        /// </summary>
        void GxRaiseAlarm()
        {
            var G = Gx; if (G.Alarm) return; G.Alarm = true; G.AlarmT = G.Elapsed;
            Events.Hint("楼里的守军闻警，正沿楼梯往高处撤——趁他们走在半路，截住！", 7);
            var men = new List<GxSoldier>();
            for (int f = 1; f <= 5; f++)
            {
                men.Clear(); foreach (var s in G.Soldiers) if (s.Floor == f && !s.A.Dead) men.Add(s);
                if (f >= 4) { foreach (var s in men) { s.Duty = 3; s.Want = f; if (!MortalRanged(s.Role)) s.Home = GxHoldPost(s); } continue; }
                foreach (var s in men) if (s.Role == GuanxingPlan.Role.Cavalry || (s.Role == GuanxingPlan.Role.Ballista && s.Mount >= 0)) { s.Duty = 1; s.Want = f; }
                var foot = GuanxingPlan.StairFoot(f); int need = GxTune.RearGuard, k = 0;
                var order = new[] { GuanxingPlan.Role.Shield, GuanxingPlan.Role.Spear, GuanxingPlan.Role.Shield, GuanxingPlan.Role.Spear, GuanxingPlan.Role.Shield, GuanxingPlan.Role.Spear };      // 刀盾、长枪先上, 不够再挑弓手
                for (int pass = 0; need > 0 && pass < 12; pass++)
                {
                    bool melee = pass < order.Length; var role = melee ? order[pass] : GuanxingPlan.Role.Archer; GxSoldier best = null; float bd = melee ? 25f : 1e9f;      // 先挑梯脚 25 米内的刀盾长枪, 不够再挑离梯脚最近的(弓手也行)
                    foreach (var s in men) if (s.Duty == 0 && s.Mount < 0 && (melee ? s.Role == role : s.Role != GuanxingPlan.Role.Cavalry)) { float d = FlatDist(s.A.Pos, foot); if (d < bd) { bd = d; best = s; } }
                    if (best == null) continue;
                    best.Duty = 1; best.Want = f; best.Home = GxRearPost(f, k++, out best.HomeYaw); need--;
                }
                foreach (var s in men) if (s.Duty == 0) { s.Duty = 2; s.Want = MortalRanged(s.Role) ? 5 : 4; }
            }
        }

        static float GxFloorY(int f) => f >= 5 ? GuanxingPlan.SummitY : GuanxingPlan.FloorY(f);

        /// <summary>断后的岗位: 本层梯脚东侧(上楼的人都要从这里过), 面朝来路(一层朝楼门, 楼上朝下层上来的梯口)。</summary>
        static Vec3 GxRearPost(int f, int k, out float yaw)
        {
            var p0 = GuanxingPlan.StairPath(f)[0]; var p = new Vec3(p0.X - 1f + k * 1.8f, p0.Y, p0.Z - 1.5f - (k % 2) * 1.4f);
            var from = f <= 1 ? GuanxingPlan.DoorIn : GuanxingPlan.StairTop(f); yaw = MathUtil.LookYaw(from.X - p.X, from.Z - p.Z);
            return p;
        }

        /// <summary>守高层的岗位: 本层(四层 / 观星台)上楼梯口北、东两侧的扇形里(梯井西边是墙), 刀盾长枪 3~9 米, 弓手再远 6 米; 面朝梯口。</summary>
        Vec3 GxHoldPost(GxSoldier s)
        {
            int f = Math.Max(2, Math.Min(5, s.Floor)); var top = GuanxingPlan.StairTop(f);
            float ang = Rng.Range(0f, MathF.PI * .5f), r = Rng.Range(3f, 9f) + (MortalRanged(s.Role) ? 6f : 0f);
            var p = new Vec3(top.X + .9f + MathF.Sin(ang) * r, GxFloorY(f), top.Z - 1f - MathF.Cos(ang) * r);
            float lim = GuanxingPlan.TH - 2f; p.X = MathUtil.Clamp(p.X, GuanxingPlan.TC.X - lim, GuanxingPlan.TC.X + lim); p.Z = MathUtil.Clamp(p.Z, GuanxingPlan.TC.Z - lim, GuanxingPlan.TC.Z + lim);
            if (GuanxingPlan.InAtrium(p.X, p.Z, -2f)) p.X = GuanxingPlan.TC.X - GuanxingPlan.AH - 2.5f;
            s.HomeYaw = MathUtil.LookYaw(top.X - p.X, top.Z - p.Z);
            return p;
        }

        // ================= 任务: 每帧给每个凡人派岗位(Post), 打仗交给 MortalStep =================
        void GxTasks(float dt)
        {
            var G = Gx;
            for (int i = 0; i < G.Soldiers.Count; i++) GxTask(G.Soldiers[i], dt);
            for (int i = 0; i < G.Allies.Count; i++) GxTask(G.Allies[i], dt);
        }

        void GxTask(GxSoldier s, float dt)
        {
            var A = s.A; var u = MortalOf(A); if (u == null) return;
            if (A.Dead || A.Gone) { s.Climbing = false; s.ClimbT = 0; return; }
            if (s.SpreadT > 0) s.SpreadT -= dt;
            u.Busy = false; u.Run = 1f; u.Near = 1.2f; s.Breach = null;
            // 脚下的楼板被打穿, 掉到了下面: 按实际高度重新登记楼层(要去的层不变 → 再沿木梯走上来; 黑甲兵就地接着打)
            if (s.Floor >= 2 && s.ClimbT <= 0 && A.OnGround && A.Pos.Y < GxFloorY(s.Floor) - 3f)
            { s.Floor = Math.Max(1, GuanxingPlan.FloorOf(A.Pos)); s.Climbing = false; s.StairI = 0; s.WalkT = 0; s.Tgt = null; if (!s.Ally && s.Duty != 2) s.Want = s.Floor; }
            if (s.ClimbT > 0) { u.Busy = true; GxRope(s, dt); return; }
            if (s.Ally) GxAllyTask(s, u, dt); else GxFoeTask(s, u, dt);
            GxUnjam(s, u, dt);
        }

        readonly Dictionary<GxSoldier, (Vec3 P, float T, float Side, Vec3 Step)> _gxJam = new Dictionary<GxSoldier, (Vec3, float, float, Vec3)>();
        /// <summary>挤死防呆: 要去的岗位还远、却 1.5 秒没挪过 0.3 米(两人叠在一个拐角、互相顶住) → 往侧面让一步(0.8 秒)再走。</summary>
        void GxUnjam(GxSoldier s, MortalUnit u, float dt)
        {
            var A = s.A; if (u.Busy || s.Fixed || (s.Climbing && s.StairI >= 2) || s.Tgt != null) { _gxJam.Remove(s); return; }
            _gxJam.TryGetValue(s, out var j);
            if (j.Side > 0) { j.Side -= dt; u.Post = A.Pos + j.Step; u.Near = .3f; _gxJam[s] = j; return; }
            var far = u.Post - A.Pos; far.Y = 0;
            if (far.Length < 2f) { _gxJam.Remove(s); return; }
            if (j.T <= 0 || FlatDist(A.Pos, j.P) > .3f) { _gxJam[s] = (A.Pos, 1.5f, 0, Vec3.Zero); return; }
            j.T -= dt;
            if (j.T <= 0) { var n = far.Normalized(); float sg = Rng.Range(0f, 1f) < .5f ? -1 : 1; j = (A.Pos, 1.5f, .8f, new Vec3(-n.Z * sg * 2f + n.X * -.5f, 0, n.X * sg * 2f + n.Z * -.5f)); }
            _gxJam[s] = j;
        }

        /// <summary>黑甲兵: 警报前守岗; 警报后 断后(守本层梯脚) / 上撤(沿木梯走到要去的层, 只顾身边 3 米的敌人) / 守高层; 外院照常守岗。</summary>
        void GxFoeTask(GxSoldier s, MortalUnit u, float dt)
        {
            var R = s.Role; u.Leash = R == GuanxingPlan.Role.Cavalry ? 70 : R == GuanxingPlan.Role.Shield ? 20 : 12;
            if (Gx.Alarm && s.Want > s.Floor && s.Floor >= 1 && GxClimb(s, u, dt)) { u.Leash = 3; return; }
            if (Gx.Alarm && s.Duty == 2 && s.Floor >= s.Want) { s.Duty = 3; s.Home = GxHoldPost(s); }
            if (Gx.Alarm && s.Duty == 1) u.Leash = R == GuanxingPlan.Role.Cavalry ? 30 : 14;
            if (Gx.Alarm && s.Duty == 3) u.Leash = 16;
            if (Gx.Alarm && s.Floor == 0 && R != GuanxingPlan.Role.Cavalry) u.Leash = 26;      // 外院开阔: 闻警后放开了打(不在岗位边上干站着)
            u.Post = s.Home; u.PostYaw = s.HomeYaw;
        }

        /// <summary>
        /// 禁军: 开打前跟着陆沉; 开打后突击 —— 劈观星门 → 本层 AllyEngageR 米内有敌兵就地接战 → 劈楼门 → 进楼 → 沿木梯一层层往上(不等任何楼层状态; 登观星台等陆沉到四层)。
        /// 骑兵不上楼: 地面层打下来后守住观星门、楼门、一层梯口(各两骑)。
        /// </summary>
        void GxAllyTask(GxSoldier s, MortalUnit u, float dt)
        {
            var G = Gx; var A = s.A; bool cav = s.Role == GuanxingPlan.Role.Cavalry;
            if (!G.Alarm)
            {   // 开打前: 跟着陆沉(陆沉在别处就原地待命)
                var fg = GxFollowGoal(s); u.Post = fg ?? A.Pos; u.Near = 3.5f; u.Leash = 12; u.Run = 1f; return;
            }
            u.Leash = 40;
            if (s.Floor == 0)
            {   // 劈门: 观星门没破 → 门外的人都去劈; 楼门没破、身边没有敌兵 → 步卒去劈(骑兵不劈楼门)
                bool gateUp = G.Gate != null && G.Gate.State != StructState.Destroyed, doorUp = G.Door != null && G.Door.State != StructState.Destroyed;
                if (gateUp && A.Pos.Z > GuanxingPlan.CZ1) s.Breach = G.Gate;
                else if (doorUp && !gateUp && !cav && GxNearFoe(s, dt) == null) s.Breach = G.Door;
                if (s.Breach != null)
                {
                    var b = s.Breach; bool gate = b == G.Gate;
                    u.Post = new Vec3(b.X + MathUtil.Clamp(s.Off.X * .7f, -b.W * .5f + .6f, b.W * .5f - .6f), 0, b.Z + (gate ? 3.1f : 2.6f) + MathF.Abs(s.Off.Z) * .15f);
                    u.Near = .8f; u.Leash = 4;
                    if (MathF.Abs(A.Pos.Z - b.Z) < 5.5f && MathF.Abs(A.Pos.X - b.X) < b.W * .5f + 2.5f) DamageStructure(b, GxTune.AllyBreachDps * dt, A);
                    return;
                }
            }
            if (cav)
            {   // 骑兵守地面: 一号位观星门内、二号位楼门外、三号位一层梯脚旁(楼门破了才进楼); 岗位 45 米内有敌就冲
                int k = u.Slot % 3; float sx = (u.Slot / 3) % 2 == 0 ? -1 : 1; u.Leash = 45;
                if (k == 2 && s.Floor == 0 && (G.Gate == null || G.Gate.State == StructState.Destroyed)) { s.Want = 1; if (GxClimb(s, u, dt)) return; }
                u.Post = k == 0 ? new Vec3(sx * 5, 0, GuanxingPlan.CZ1 - 10) : k == 1 ? GuanxingPlan.DoorOut + new Vec3(sx * 6, 0, 6) : s.Floor >= 1 ? GuanxingPlan.StairPath(1)[0] + new Vec3(4 + sx * 2, 0, -5) : GuanxingPlan.DoorOut + new Vec3(sx * 3, 0, 9);
                s.Home = u.Post; return;
            }
            // 正在梯上(过了梯脚): 先走完这一跑
            if (!(s.Climbing && s.StairI >= 2))
            {
                var foe = GxNearFoe(s, dt);
                if (foe != null)
                {   // 就地接战: 刀盾长枪压上去, 弓手 35 米内站定放箭
                    s.Climbing = false; s.StairI = 0; s.WalkT = 0;
                    u.Post = MortalRanged(s.Role) && FlatDist(A.Pos, foe.Pos) < 35 ? A.Pos : foe.Pos; return;
                }
            }
            // 往上打: 有路就上(登观星台等陆沉到了四层)
            s.Want = GxTune.AllyRally && G.MaxFloor < 4 ? 4 : 5;
            if (s.Floor < s.Want && GxClimb(s, u, dt)) { if (s.StairI >= 2) u.Leash = 3; return; }
            // 到顶 / 等陆沉: 陆沉在本层就跟着他, 否则在梯口散开处待命
            var g = s.Floor >= 1 && G.HeroFloor == s.Floor ? GxFollowGoal(s) : null;
            u.Post = g ?? s.Home; u.Near = g != null ? 3.5f : 1.2f;
        }

        /// <summary>禁军: 本层 AllyEngageR 米内最近的黑甲兵(隔着墙/楼板的不算; 刀盾长枪不挑墙头上够不着的), 每 .5 秒重挑。</summary>
        Actor GxNearFoe(GxSoldier s, float dt)
        {
            s.TaskT -= dt; if (s.TaskT > 0 && (s.Foe == null || !s.Foe.Dead)) return s.Foe;
            s.TaskT = .5f; s.Foe = null; var A = s.A; bool ranged = MortalRanged(s.Role); float bd = GxTune.AllyEngageR;
            foreach (var e in Gx.Soldiers)
            {
                var B = e.A; if (B.Dead || B.Gone || e.Routed || (!ranged && e.Fixed)) continue;
                if (MathF.Abs(B.Pos.Y - A.Pos.Y) > 4f || GxApart(A.Pos, B.Pos)) continue;
                float d = FlatDist(A.Pos, B.Pos); if (d < bd) { bd = d; s.Foe = B; }
            }
            return s.Foe;
        }

        /// <summary>禁军开打前跟着陆沉的站位(盾/枪 3~6 米, 弓 7~11 米, 骑 10~16 米); 陆沉不在本层(或隔着院墙)返回 null。</summary>
        Vec3? GxFollowGoal(GxSoldier s)
        {
            var A = s.A; var H = Gx.Hero;
            if (!(GxFloor(H) == s.Floor && (s.Floor >= 1 || GxSameSide(A.Pos, H.Pos) || A.Pos.Z > GuanxingPlan.CZ1))) return null;
            var goal = H.Pos + s.Off;
            if (s.Floor == 0 && !GxSameSide(A.Pos, H.Pos)) goal = new Vec3(MathUtil.Clamp(goal.X, -GuanxingPlan.PlazaHX + 2, GuanxingPlan.PlazaHX - 2), 0, MathF.Max(goal.Z, GuanxingPlan.CZ1 + 4));      // 门未破: 在广场上贴近
            if (s.Floor >= 1 && GuanxingPlan.InAtrium(goal.X, goal.Z, -1.5f)) { var o = goal - GuanxingPlan.TC; o.Y = 0; goal = GuanxingPlan.TC + o.Normalized() * (GuanxingPlan.AH + 2.5f); }      // 陆沉悬在天井上: 站到井边
            if (s.Floor >= 1) { float lim = GuanxingPlan.TH - 1.6f; goal.X = MathUtil.Clamp(goal.X, GuanxingPlan.TC.X - lim, GuanxingPlan.TC.X + lim); goal.Z = MathUtil.Clamp(goal.Z, GuanxingPlan.TC.Z - lim, GuanxingPlan.TC.Z + lim); }
            return goal;
        }

        // ================= 敌我识别 / 禁军跟随与进楼 =================
        /// <summary>某人所在层: 凡人兵按其登记层, 主角按 HeroFloor, 修士按高度。</summary>
        int GxFloor(Actor B) { var so = GxSoldierOf(B); if (so != null) return so.Floor; if (Gx != null && B == Gx.Hero) return Gx.HeroFloor; return GuanxingPlan.FloorOf(B.Pos); }

        /// <summary>外院与门前广场被南墙隔开: 观星门未破时两边算"不同侧"(只能隔墙放箭)。</summary>
        bool GxSameSide(Vec3 a, Vec3 b)
        {
            if (Gx.Gate == null || Gx.Gate.State == StructState.Destroyed) return true;
            return (a.Z > GuanxingPlan.CZ1) == (b.Z > GuanxingPlan.CZ1);
        }

        /// <summary>M.Keep: 别掉进天井(楼内); 前面楼板有洞就贴着洞边绕; 别往梯井口里走; 黑甲军别走出外院; 观星门没破时禁军别贴到门上。</summary>
        Vec3 GxKeepIn(MortalUnit u, Vec3 mv)
        {
            var s = u.S; var A = s.A; if (mv.LengthSq < .01f) return mv;
            if (s.Floor >= 1 && GuanxingPlan.InAtrium(A.Pos.X + mv.X * 1.6f, A.Pos.Z + mv.Z * 1.6f, -1.4f)) return Vec3.Zero;
            if (s.Floor >= 2 && !(s.Climbing && s.StairI >= 2) && A.OnGround)
            {   // 前面的楼板被打穿了(脚下有、两步外没有): 不往洞里走, 贴着洞边绕
                float px = A.Pos.X + mv.X * 1.4f, pz = A.Pos.Z + mv.Z * 1.4f;
                if (!GuanxingPlan.InAtrium(px, pz) && GuanxingPlan.InTower(px, pz, 1.7f) && GroundAt(px, A.Pos.Y + .3f, pz, .1f) < A.Pos.Y - 2f)
                {
                    var side = new Vec3(-mv.Z, 0, mv.X); float qx = A.Pos.X + side.X * 1.4f, qz = A.Pos.Z + side.Z * 1.4f;
                    return GroundAt(qx, A.Pos.Y + .3f, qz, .1f) < A.Pos.Y - 2f ? side * -1f : side;
                }
            }
            if (s.Floor >= 2 && !(s.Climbing && s.StairI >= 2) && GuanxingPlan.InWell(A.Pos.X + mv.X * 1.2f, A.Pos.Z + mv.Z * 1.2f, A.HbR + .1f) && !GuanxingPlan.InWell(A.Pos.X, A.Pos.Z, A.HbR + .1f)) return Vec3.Zero;      // 别往梯井口里走(井口有栏杆)
            if (s.Floor == 0)
            {
                if (!s.Ally && A.Pos.Z + mv.Z * 1.6f > GuanxingPlan.CZ1 - 2.5f) mv.Z = MathF.Min(0, mv.Z);
                else if (s.Ally && A.Pos.Z > GuanxingPlan.CZ1 && !GxSameSide(A.Pos, new Vec3(0, 0, 0)) && A.Pos.Z + mv.Z * 1.6f < GuanxingPlan.CZ1 + 2.5f) mv.Z = MathF.Max(0, mv.Z);
                else if (s.Ally && mv.Z < -.15f && A.Pos.Z > GuanxingPlan.CZ1 - 1 && A.Pos.Z < GuanxingPlan.CZ1 + 12 && MathF.Abs(A.Pos.X) > GuanxingPlan.GateW * .5f - 1.3f)
                {   // 门已破、要进外院: 先贴着南墙挤到门洞
                    float k = mv.Length; mv = new Vec3(-MathF.Sign(A.Pos.X), 0, A.Pos.Z > GuanxingPlan.CZ1 + 3.5f ? -.35f : .35f).Normalized() * k;
                }
            }
            return mv;
        }

        /// <summary>木梯是否还能走(没被打坏, 梯脚也还有楼板可站)。</summary>
        bool GxStairOk(int floor)
        {
            var st = floor >= 1 && floor <= 4 ? Gx.Stairs[floor] : null; if (st == null || st.State == StructState.Destroyed) return false;
            var f = GuanxingPlan.StairFoot(floor); return GroundAt(f.X, f.Y + .3f, f.Z) > f.Y - 1f;      // 梯脚下那块楼板被打穿了: 也算走不了, 改攀索
        }

        /// <summary>
        /// 上楼途中当前要去的点: 木梯完好 → GuanxingPlan.StairPath 的第 StairI 个路点(0 = 梯脚旁候场, 各人散开站, 不叠在一起; 1.. = 梯上, 按 Lane 分两路并行);
        /// 木梯被毁 → 梯井口正下方的起攀点。
        /// </summary>
        Vec3 GxStairGoal(GxSoldier s)
        {
            if (!GxStairOk(s.Floor)) { var r = GuanxingPlan.StairRope(s.Floor).From; return new Vec3(r.X + 1.2f + MathF.Min(2f, MathF.Abs(s.Off.Z) * .3f), r.Y, r.Z + MathUtil.Clamp(s.Off.X * .5f, -2.5f, 2.5f)); }
            var p = GuanxingPlan.StairPath(s.Floor); int i = Math.Min(s.StairI, p.Length - 1); var g = p[i];
            if (i == 0) return new Vec3(g.X + MathF.Min(4.5f, MathF.Abs(s.Off.X) * .45f), g.Y, g.Z - MathF.Min(.5f, MathF.Abs(s.Off.Z) * .06f) + .3f);      // 候场: 梯脚东侧沿南墙排开
            if (i == 1) return new Vec3(g.X, g.Y, g.Z + s.Lane * .4f);
            return new Vec3(g.X - s.Lane * .6f, g.Y, i == 2 ? g.Z + s.Lane * .4f : g.Z);      // 靠南的一路转过平台走靠西的一侧(外圈走外圈)
        }

        /// <summary>凡人(禁军或黑甲)上到新的一层(走木梯或攀索上来的): 登记楼层, 从梯口散开几步; 黑甲兵到了要去的层就改守高层。</summary>
        void GxArrive(GxSoldier s)
        {
            var A = s.A; s.Floor++; s.Climbing = false; s.StairI = 0; s.WalkT = 0; s.ClimbT = 0; s.Tgt = null; s.Act = GxAct.Idle;
            float r1 = MathF.Abs(s.Off.X) * .37f, r2 = MathF.Abs(s.Off.Z) * .37f; r1 -= MathF.Floor(r1); r2 -= MathF.Floor(r2);
            s.Home = new Vec3(A.Pos.X + 2.2f + r1 * 5f, A.Pos.Y, A.Pos.Z + (r2 - .6f) * 3f); s.SpreadT = 3f;
            if (!s.Ally && s.Floor >= s.Want) { if (s.Duty == 2) s.Duty = 3; if (s.Duty == 3) s.Home = GxHoldPost(s); }
        }

        /// <summary>M.Route: 楼内直线穿过天井的, 先绕到天井的一个角(井沿外 5.2 米, 在大柱圈外)。</summary>
        Vec3 GxRoute(Vec3 a, Vec3 b)
        {
            if (!GuanxingPlan.InTower(a.X, a.Z) || GuanxingPlan.FloorOf(a) == 0) return b;
            var c = GuanxingPlan.TC; float h = GuanxingPlan.AH + 1.7f;      // 比 GxKeepIn 挡人的井沿(外扩 1.4 米)再宽一点: 否则直线擦着井沿走会被挡住原地不动
            if (!GxSegHitsSquare(a.X - c.X, a.Z - c.Z, b.X - c.X, b.Z - c.Z, h)) return b;
            float k = GuanxingPlan.AH + 5.2f; Vec3 best = b; float bd = 1e9f;      // 天井四角外 10.5 米处立着大柱: 拐点放在柱圈外
            for (int i = 0; i < 4; i++)
            {
                float cx = (i & 1) == 0 ? -k : k, cz = (i & 2) == 0 ? -k : k;
                if (GxSegHitsSquare(a.X - c.X, a.Z - c.Z, cx, cz, h)) continue;
                if (MathF.Abs(a.X - c.X - cx) < 1.5f && MathF.Abs(a.Z - c.Z - cz) < 1.5f) continue;      // 已站在这个角上: 去下一个角(不然原地打转)
                float d = MathF.Sqrt((a.X - c.X - cx) * (a.X - c.X - cx) + (a.Z - c.Z - cz) * (a.Z - c.Z - cz)) + MathF.Sqrt((b.X - c.X - cx) * (b.X - c.X - cx) + (b.Z - c.Z - cz) * (b.Z - c.Z - cz));
                if (d < bd) { bd = d; best = new Vec3(c.X + cx, a.Y, c.Z + cz); }
            }
            return best;
        }

        /// <summary>线段 (x0,z0)-(x1,z1) 是否穿过以原点为心、半边长 h 的正方形。</summary>
        static bool GxSegHitsSquare(float x0, float z0, float x1, float z1, float h)
        {
            float t0 = 0, t1 = 1, dx = x1 - x0, dz = z1 - z0;
            bool Clip(float p, float q) { if (MathF.Abs(p) < 1e-6f) return q >= 0; float r = q / p; if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; } else { if (r < t0) return false; if (r < t1) t1 = r; } return true; }
            return Clip(-dx, x0 + h) && Clip(dx, h - x0) && Clip(-dz, z0 + h) && Clip(dz, h - z0) && t0 <= t1;
        }

        /// <summary>攀索(木梯被毁后): 沿梯井口东沿的绳子匀速上升, 人看得见、打得着(Busy: 不接战)。</summary>
        void GxRope(GxSoldier s, float dt)
        {
            var A = s.A; var rope = GuanxingPlan.StairRope(s.Floor); s.ClimbT -= dt; float k = 1 - MathF.Max(0, s.ClimbT) / MathF.Max(.1f, s.ClimbDur);
            A.Vel = Vec3.Zero; A.Vy = 0; A.Kb = Vec3.Zero; A.OnGround = true; A.Mv = Vec3.Zero; s.Act = GxAct.Idle;
            float rz = rope.From.Z + MathUtil.Clamp(s.Off.X * .5f, -2.5f, 2.5f);      // 几根绳子沿井口东沿并排, 各人各攀一根
            if (s.ClimbT > 0) { A.Pos = new Vec3(rope.From.X, rope.From.Y + k * GuanxingPlan.SH, rz); A.Yaw = MathF.PI * .5f; UpdateBoxes(A); return; }
            A.Pos = new Vec3(rope.To.X, GroundAt(rope.To.X, rope.To.Y + .5f, rz), rz); UpdateBoxes(A);
            Gx.RopeUsed[s.Floor]++; GxArrive(s);
        }

        /// <summary>
        /// 上一层(两边共用; 要去的层 s.Want 高于所在层时每帧调用, 返回 true = 正在路上, 岗位 u.Post 已设成下一个路点):
        /// 楼外 → 一层走楼门(破了才进得去, 凡人不会飞)。楼内走实体木梯(GuanxingPlan.StairBoxes): 梯脚旁候场 → 梯脚 → 第一跑 → 转角平台 → 第二跑 → 上一层梯口,
        /// 全程在场、看得见、打得着; 梯上两路并行, 每隔 AllyStairGap 秒放一个人上梯, 步速是平地的 AllyStairSpd 倍(一架约 7 秒)。
        /// 掉下梯就回梯脚重走; 一段路超时(AllyWalkMax / AllyStairMax)直接算走到(兜底, 保证不卡死)。木梯被打坏: 改从梯井口抛索攀上去(AllyClimbT 秒)。
        /// </summary>
        bool GxClimb(GxSoldier s, MortalUnit u, float dt)
        {
            var G = Gx; var A = s.A;
            if (s.Floor >= 5) { s.Climbing = false; return false; }
            if (s.Floor == 0)
            {
                if (G.Door != null && G.Door.State != StructState.Destroyed) { s.Climbing = false; s.WalkT = 0; return false; }
                s.Climbing = true; s.WalkT += dt;
                if (GuanxingPlan.InTower(A.Pos.X, A.Pos.Z, 1f) || s.WalkT > GxTune.AllyWalkMax)
                {
                    if (!GuanxingPlan.InTower(A.Pos.X, A.Pos.Z, 1f)) { var q = GuanxingPlan.DoorIn; A.Pos = new Vec3(q.X + Rng.Range(-2f, 2f), GroundAt(q.X, .5f, q.Z), q.Z); A.Vel = Vec3.Zero; UpdateBoxes(A); }
                    s.Floor = 1; s.Climbing = false; s.WalkT = 0; s.Tgt = null; s.Home = A.Pos;
                }
                u.Post = A.Pos.Z > GuanxingPlan.DoorOut.Z - 1 || MathF.Abs(A.Pos.X) > 2.6f ? GuanxingPlan.DoorOut : GuanxingPlan.DoorIn; u.Near = .8f;
                return true;
            }
            s.Climbing = true; s.WalkT += dt;
            var g = GxStairGoal(s); float dx = A.Pos.X - g.X, dz = A.Pos.Z - g.Z, d2 = dx * dx + dz * dz;
            u.Post = g; u.Near = .25f; if (s.StairI >= 2) u.Run = GxTune.AllyStairSpd;
            if (!GxStairOk(s.Floor))
            {   // 木梯已毁: 走到梯井口下面, 抛索攀上去
                s.StairI = 0; u.Near = .8f;
                if (d2 < 1.2f * 1.2f || s.WalkT > GxTune.AllyWalkMax) { s.ClimbDur = s.ClimbT = GxTune.AllyClimbT * Rng.Range(.8f, 1.2f); s.WalkT = 0; s.Act = GxAct.Idle; s.Tgt = null; }
                return true;
            }
            float y0 = GuanxingPlan.FloorY(s.Floor);
            if (s.StairI >= 2 && A.OnGround)
            {   // 在梯上被挤下去 / 击退掉下去(脚下不是踏板, 或比该处踏面低了一大截) → 回梯脚重走
                float h = GuanxingPlan.StairHeightAt(A.Pos.X, A.Pos.Z);
                if (h < 0 && A.Pos.Y - y0 > GuanxingPlan.SH - .6f) { G.StairUsed[s.Floor]++; GxArrive(s); return false; }      // 已从梯口挤上了上一层楼面(不在最后一个路点上): 算走到
                if (h < 0 || A.Pos.Y - y0 < h - 1.2f) { s.StairI = 0; s.WalkT = 0; u.Post = GxStairGoal(s); u.Run = 1f; return true; }
            }
            bool at = d2 < .6f * .6f && MathF.Abs(A.Pos.Y - g.Y) < 1f;
            if (!at && s.WalkT > (s.StairI < 2 ? GxTune.AllyWalkMax : GxTune.AllyStairMax))
            {   // 兜底: 这段路走不通(被挤住、被什么挡了) → 直接算走到
                A.Pos = new Vec3(g.X, GroundAt(g.X, g.Y + .5f, g.Z), g.Z); A.Vel = Vec3.Zero; A.Vy = 0; A.Kb = Vec3.Zero; A.OnGround = true; UpdateBoxes(A); at = true;
            }
            if (!at) return true;
            if (s.StairI == 0)
            {   // 候场: 轮到了才上梯(两路并行, 前后隔开)
                if (G.Elapsed - G.StairGateT[s.Floor] < GxTune.AllyStairGap) { s.WalkT = 0; return true; }
                G.StairGateT[s.Floor] = G.Elapsed; s.Lane = (G.StairEntered[s.Floor]++ & 1) == 0 ? -1 : 1;
            }
            s.WalkT = 0; s.StairI++;
            if (s.StairI >= GuanxingPlan.StairPath(s.Floor).Length) { G.StairUsed[s.Floor]++; GxArrive(s); return false; }
            u.Post = GxStairGoal(s); if (s.StairI >= 2) u.Run = GxTune.AllyStairSpd;
            return true;
        }

        bool GxLos(Vec3 a, Vec3 b)
        {
            var d = b - a; float L = d.Length; if (L < 1.5f) return true; d = d / L;
            for (float t = 1.2f; t < L - 1f; t += 1.5f) if (StructureAt(a + d * t, .05f) != null) return false;
            return true;
        }

        /// <summary>
        /// 血星砸人(凡人的刀箭走 Sim.Mortal 的 MortalStrike)。返回 true = 打中了。
        /// 走通用伤害结算的轻量版 HurtActorLight(钩子 / 化雾 / 护体真气照常, 不给受击无敌; 原 GxHurt 直接扣血已删)。
        /// 剑盾兵的正面挡原是本文件的 GuanxingDamage, 现并入各关通用的 MortalShieldDamage(Sim.MortalArms.cs), 规则不变。
        /// </summary>
        bool GxStrike(Actor H, float dmg, Actor src, Vec3 from, bool blockable)
        {
            if (H.Dead || H.Invuln > 0 || (H.IsPlayer && T.God) || H.MergeT > 0) return false;
            if (blockable && H.ShieldUp && src != null && GuardCovers(H, src) && H.Ling > dmg * .5f)
            {
                H.Ling -= dmg * .5f; if (H == Gx.Hero) Gx.Blocks++; Text((H.Chest + from) * .5f, "挡", "clash"); Burst(H.Chest, 0xdff4ff, 6, 5, .25f, .35f); Sfx("ting"); return false;
            }
            return HurtActorLight(H, dmg, from);
        }

        // ================= 血星引 =================
        void GxStar(float dt)
        {
            var G = Gx; var H = G.Hero; var D = G.Deputy;
            bool can = G.SummitSpawned && D != null && !D.Dead && !G.Won && G.HeroFloor == 5;
            if (G.StarOn)
            {
                G.StarWarnT -= dt;
                if (G.StarWarnT <= 0)
                {
                    G.StarOn = false; var c = G.StarPos;
                    Burst(c + new Vec3(0, 1, 0), 0xff3020, 40, 12, .8f, 1.6f); Burst(c, 0xffc080, 20, 8, .5f, 1f); Sfx("shatter"); DoShake(.5f);
                    float dx = H.Pos.X - c.X, dz = H.Pos.Z - c.Z;
                    if (dx * dx + dz * dz < GxTune.StarR * GxTune.StarR && H.Pos.Y - c.Y < 6f && GxStrike(H, GxTune.StarDmg, null, c, false)) G.StarHits++;
                }
                return;
            }
            if (!can) return;
            G.StarT -= dt;
            if (G.StarT <= 0)
            {
                G.StarT = GxTune.StarT; G.StarOn = true; G.StarWarnT = GxTune.StarWarn; G.StarN++;
                G.StarPos = new Vec3(H.Pos.X, GroundAt(H.Pos.X, H.Pos.Y + .3f, H.Pos.Z), H.Pos.Z);
                if (G.StarN == 1) GxSay("gx_star", true); else Text(H.Chest + new Vec3(0, 1, 0), "血星将坠", "hurt");
            }
        }

        void GxSay(string key, bool force)
        {
            var arr = Story6?.Bark(key); if (arr == null || arr.Count == 0) return;
            if (Script == null) Script = new List<ScriptedBark>();
            float t0 = FightT; foreach (var it in Script) if (!it.Done) t0 = MathF.Max(t0, it.T);      // 排在未说完的台词之后, 一句接一句
            for (int i = 0; i < arr.Count; i++) Script.Add(new ScriptedBark { T = t0 + .2f + i * 2.8f, Who = arr[i].Who, Text = arr[i].Text });
        }
    }
}
