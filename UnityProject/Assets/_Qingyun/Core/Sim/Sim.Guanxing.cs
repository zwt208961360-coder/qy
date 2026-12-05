using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 正道第六章「酣战」: 陆沉(结丹圆满, 高级青云心法)率一队禁军攻打被魔道占领的观星楼。设计见 Docs/SETTINGS_正道第六章·酣战.md, 地图见 Core/World/GuanxingPlan.cs。
    // 钩子: StartFight(StartGuanxingFight) / Sim.Step(UpdateGuanxing) / UpdateEnemies(GxDrive: 凡人兵不走 AiBrain) / HookIncomingDamage(GuanxingDamage: 剑盾兵正面挡)。
    // 黑甲军(魔道收编的凡人叛军)与禁军(陆沉带来的凡人军队)都是凡人(Realm 0, 无护体真气, 不会飞, 会高跳), 是 Actor(Kind = gx_soldier), 由 GxSoldierTick 驱动;
    // 箭/床弩/血星是关卡自带的轻量投射物(GxShot), 打对面阵营的任何人。禁军经楼门 / 楼内木梯一层层跟上(本层敌兵清光才上)。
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
        public static int AllyArchers = 14, AllyShields = 10, AllySpears = 10, AllyCavalry = 6;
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
        /// <summary>主角已在上层、本层却迟迟清不完(敌兵躲在够不着的地方)超过此秒数, 禁军也不再等, 直接上楼。</summary>
        public static float AllyPushT = 60f;
        /// <summary>禁军抢登: 陆沉在四层、四层敌兵已清, 四层的禁军不等陆沉, 先从木梯登上观星台在梯口结阵; 陆沉登台前不放箭(不惊动守台的三人)。</summary>
        public static bool AllyRally = true;
        /// <summary>禁军选靶时转仪中的霍蚀的距离权重(越小越优先)。</summary>
        public static float AllyDeputyK = .5f;
        /// <summary>魔道修士盯死陆沉(AiState.Prefer = "player")。false = 谁近打谁, 贴身的禁军也会挨剑。</summary>
        public static bool SquadPreferHero = true;
        /// <summary>小队与主角不在同一层多少秒后, 改为经天井/楼门追过去。</summary>
        public static float SquadApartT = 4f;
        /// <summary>
        /// 观星台三人开场就守在台上; 楼下 SummitHoldT 秒没有进展(破门、登上新的一层、有黑甲兵阵亡)就下楼找主角。
        /// 主角登台或打伤他们则立刻开打。这是"主角站桩必输"的来源: 没人往上打, 楼顶的人自己下来。
        /// </summary>
        public static float SummitHoldT = 75f;
        /// <summary>
        /// 霍蚀转仪: 主角进入此距离(米)或他气血跌破此比例, 才撒手迎战(一旦迎战不再回去转仪)。
        /// 现值 12 米 / 60%: 陆沉近身或把他打到六成血, 霍蚀就撒手迎战("先杀霍蚀, 可止血星"仍成立)。曾为凑胜率改成 0/0(到死不出手), 已撤销。
        /// </summary>
        public static float ChannelR = 12f, ChannelHpK = .6f;
        /// <summary>凡人伤害: 箭 / 短剑 / 剑盾 / 枪 / 骑兵冲撞 / 床弩; 血星。</summary>
        public static float ArrowDmg = 2.5f, SwordDmg = 4, ShieldDmg = 5, SpearDmg = 6, CavDmg = 10, BallistaDmg = 18, StarDmg = 30;
        /// <summary>弓箭冷却(秒, ±20% 随机)、射程、箭速、散布(每 30 米偏差米数)。</summary>
        public static float ArrowCd = 3.6f, ArcherRange = 55, ArrowSpeed = 46, ArrowSpread = 1.6f;
        /// <summary>全体凡人出手间隔倍率(&gt;1 更慢)。</summary>
        public static float FireK = 1f;
        public static float BallistaCd = 7f, BallistaAim = 1.6f, BallistaSpeed = 72;
        /// <summary>凡人气血倍率(凡人基础 30; 结丹一剑约 17): 弓手 / 剑盾 / 枪 / 骑兵 / 校尉 / 床弩手。弓手、枪兵一剑倒, 盾兵靠盾, 骑兵两剑。</summary>
        public static float ArcherHpK = .5f, ShieldHpK = 1f, SpearHpK = .55f, CavHpK = 1.1f, OfficerHpK = 1.5f, CrewHpK = .5f;
        /// <summary>盾: 可挡的伤害总量、正面挡下后只吃的比例、正面锥(cos)、一击超过此值直接破盾(剑气/重斩)。</summary>
        public static float ShieldGuard = 55, ShieldBlockK = .15f, ShieldCone = .57f, ShieldBreakDmg = 38;
        /// <summary>凡人武者纵跳初速(约 4.8 米高)。</summary>
        public static float JumpV = 14.5f;
        /// <summary>骑兵冲锋速度倍率(相对凡人跑速 4.3 米/秒)。</summary>
        public static float CavChargeK = 3.6f;
        /// <summary>血星引: 间隔 / 预警 / 半径。</summary>
        public static float StarT = 15f, StarWarn = 2.2f, StarR = 4.5f;
    }

    public enum GxAct { Idle, Move, Aim, Wind, Jump, Charge, Wheel }

    /// <summary>一名凡人兵(黑甲军或禁军; Actor 之外的关卡状态, 外观层按它摆姿势)。</summary>
    public sealed class GxSoldier
    {
        public Actor A; public GuanxingPlan.Role Role; public int Floor; public Vec3 Home; public float HomeYaw;
        public float Cd, MeleeCd, ActT, ChargeT, Guard; public GxAct Act; public bool Active, Routed, Fixed, Struck, ChargeHit; public int Mount = -1;
        public Vec3 Aim, ChargeDir; public float ShotT = -99, StrikeT = -99;
        /// <summary>禁军(陆沉一方)。Tgt = 当前对手(每半秒重选); Off = 跟随陆沉时的站位偏移; Climbing = 正赶往楼门/木梯或正在梯上。
        /// StairI = 上楼路点序号(0 梯脚旁候场 → 1 梯脚 → 2 转角平台 → 3 上层梯口, 见 GuanxingPlan.StairPath); Lane = 梯上靠哪一侧(±1, 两人并行);
        /// ClimbT &gt; 0 = 木梯被打坏, 正沿梯井的绳索攀上去(ClimbDur 秒, 人看得见、打得着); SpreadT &gt; 0 = 刚上到新的一层, 正从梯口散开到 Home。</summary>
        public bool Ally, Climbing; public Actor Tgt; public float PickT, ClimbT, ClimbDur, WalkT, SpreadT; public Vec3 Off; public int StairI, Lane = 1;
        /// <summary>禁军正在劈的门(观星门 / 楼门), 没有为 null。</summary>
        public Structure Breach;
    }

    /// <summary>箭 / 床弩矢(Kind 0 箭, 1 床弩)。Team = 射手阵营(只伤对面)。</summary>
    public sealed class GxShot { public int Kind; public Vec3 Pos, Vel; public float Age, Dmg; public Actor Src; public Team Team; }

    public sealed class GuanxingState
    {
        public Actor Hero; public int Stage, HeroFloor, MaxFloor; public bool Won, AmbushSpawned, SummitSpawned;
        /// <summary>黑甲军(敌)。</summary>
        public readonly List<GxSoldier> Soldiers = new List<GxSoldier>();
        /// <summary>禁军(陆沉带来的凡人军队)。</summary>
        public readonly List<GxSoldier> Allies = new List<GxSoldier>();
        public int AlliesAlive(int floor = -1) { int n = 0; foreach (var s in Allies) if (!s.A.Dead && (floor < 0 || s.Floor == floor)) n++; return n; }
        /// <summary>统计: 禁军射中/砍中魔道修士的次数、禁军杀敌数。</summary>
        public int AllyHitsOnSquad, AllyKills;
        public readonly List<GxShot> Shots = new List<GxShot>();
        public readonly List<Actor> Squad = new List<Actor>();
        public Structure Gate, Door; public readonly Structure[] Ballistae = new Structure[3];
        /// <summary>各层木梯(下标 1..4 = 从该层往上的那架)。StairGateT = 该梯最近一次放人上梯的时刻(梯上两人并行、前后隔开, 不挤成一团); StairUsed = 累计从该梯走上去的人数。</summary>
        public readonly Structure[] Stairs = new Structure[6]; public readonly float[] StairGateT = new float[6]; public readonly int[] StairUsed = new int[6], StairEntered = new int[6], RopeUsed = new int[6];
        public readonly bool[] Awake = new bool[6]; public readonly GxSoldier[] Officers = new GxSoldier[6];
        /// <summary>各层(1..4)已肃清: 醒着且黑甲兵死光(三层还要埋伏的三人倒下)。禁军据此上楼, HUD 打勾。</summary>
        public readonly bool[] Cleared = new bool[6];
        /// <summary>主角在上层、本层未肃清的累计秒数(超过 GxTune.AllyPushT 禁军不再等)。</summary>
        public readonly float[] PushT = new float[6];
        /// <summary>三层埋伏的三人。</summary>
        public readonly List<Actor> Ambush = new List<Actor>();
        public bool GateBarked, SummitBarked; public int LastAlive = -1;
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
            "一层承露堂：肃清守军，上楼",
            "二层列宿廊：肃清守军，上楼",
            "三层璇玑阁：肃清守军，上楼",
            "四层司天监：肃清守军，登观星台",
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

            var G = Gx = new GuanxingState(); _gxOf.Clear(); _gxApart.Clear(); _gxNavStuck.Clear(); _gxNavSide.Clear(); _gxHold.Clear(); _gxHome.Clear();
            foreach (var s in Env.Structures)
            {
                string n = s.Name;
                if (n == "观星门") G.Gate = s; else if (n == "楼门") G.Door = s;
                else if (n.StartsWith("床弩", StringComparison.Ordinal)) G.Ballistae[n[n.Length - 1] - '1'] = s;
                else if (n.StartsWith("木梯·", StringComparison.Ordinal)) G.Stairs[n[3] - '0'] = s;
            }

            var P = Player; G.Hero = P;
            GxSetupHero(P);
            var sp = GuanxingPlan.Spawn; P.Pos = new Vec3(sp.X, FloorAt(sp.X, sp.Z), sp.Z); P.Vel = Vec3.Zero; P.Fly = false; P.OnGround = true;
            P.Yaw = MathF.PI; P.Input.CamYaw = 0; P.Input.CamPitch = -.08f; UpdateBoxes(P);

            foreach (var post in GuanxingPlan.Posts()) GxSpawnSoldier(post);
            foreach (var post in GuanxingPlan.AllyPosts(GxTune.AllyArchers, GxTune.AllyShields, GxTune.AllySpears, GxTune.AllyCavalry)) GxSpawnSoldier(post, true);
            G.Awake[0] = true;
            G.SummitSpawned = true; G.SummitT = 0; GxSpawnSquad(5);      // 宁无归、霍蚀、鸦七开场就守在观星台(守台规则见 GxSquadNav)

            Group = false; HasFoes = true; EAlive = Count(Team.Enemy); EndT = 99f;
            Mode = GameMode.Fight; Ready = 2.0f; FightT = 0; BarkLast = -99;
            var sc = new List<ScriptedBark>(); var st = Story6?.Bark("gx_start");
            if (st != null) for (int i = 0; i < st.Count; i++) sc.Add(new ScriptedBark { T = .5f + i * 3f, Who = st[i].Who, Text = st[i].Text });
            Script = sc;
            Events.Hint(GxStageText[0], 8);
            return true;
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
            Gx = null; _gxOf.Clear();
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
            var spec = new ActorSpec
            {
                Kind = GxSoldierKind, Name = GxSoldierName(p.R, ally), Team = ally ? Team.Player : Team.Enemy, Realm = 0, Stage = 0, HbR = cav ? .85f : .42f, Look = (ally ? "gx_ally_" : "gx_") + p.R.ToString().ToLowerInvariant(),
                Loadout = new Loadout { Swords = 0, Guard = false, Jade = false, Blink = false, Wave = false, Mist = false, Palm = false, Pofog = 0 },
                Ai = new AiState { Skill = .5f, Sense = false, CanFly = false }, X = p.X, Y = y, Z = p.Z,
            };
            var A = CreateActor(spec); A.Pos = new Vec3(p.X, GroundAt(p.X, y + .3f, p.Z), p.Z); A.Yaw = p.Yaw; A.MaxQi = 0; A.Qi = 0; A.OnGround = true; UpdateBoxes(A);
            float k = p.R == GuanxingPlan.Role.Shield ? GxTune.ShieldHpK : p.R == GuanxingPlan.Role.Spear ? GxTune.SpearHpK : cav ? GxTune.CavHpK : p.R == GuanxingPlan.Role.Officer ? GxTune.OfficerHpK : p.R == GuanxingPlan.Role.Ballista ? GxTune.CrewHpK : GxTune.ArcherHpK;
            StoryScaleHp(A, k);
            A.Gone = p.Floor != 0;      // 其余楼层的兵: 主角(或禁军)上到该层前不在场
            var s = new GxSoldier { A = A, Role = p.R, Floor = p.Floor, Home = A.Pos, HomeYaw = p.Yaw, Mount = p.Mount, Guard = p.R == GuanxingPlan.Role.Shield ? GxTune.ShieldGuard : 0, Active = p.Floor == 0, Cd = Rng.Range(.5f, 2.5f), Ally = ally };
            s.Fixed = !ally && p.Floor == 0 && y > 4;      // 墙头弓手: 不下墙
            if (ally)
            {   // 跟着陆沉时的站位: 盾/枪在身边 3~6 米, 弓手 7~11 米, 骑兵 10~16 米
                float r = p.R == GuanxingPlan.Role.Archer ? Rng.Range(7f, 11f) : cav ? Rng.Range(10f, 16f) : Rng.Range(3f, 6f), a = Rng.Range(0f, MathF.PI * 2);
                s.Off = new Vec3(MathF.Sin(a) * r, 0, MathF.Cos(a) * r); s.PickT = Rng.Range(0f, .5f);
                Gx.Allies.Add(s);
            }
            else Gx.Soldiers.Add(s);
            _gxOf[A] = s;
            if (!ally && p.R == GuanxingPlan.Role.Officer) Gx.Officers[p.Floor] = s;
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
                Gx.Squad.Add(A); if (floor >= 5) { _gxHold.Add(A); _gxHome[A] = A.Pos; } else Gx.Ambush.Add(A);
                if (d.Name == GuanxingPlan.DeputyName) Gx.Deputy = A; if (d.Name == GuanxingPlan.LeaderName) Gx.Leader = A;
                Burst(A.Chest, 0x401020, 20, 6, .6f, 1f);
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
            if (G.Door != null && G.Door.State == StructState.Destroyed && G.Stage < 2) G.SummitT = G.Elapsed;
            // —— 楼层唤醒(主角或禁军到了该层) ——
            for (int f = 1; f <= 5; f++)
            {
                if (G.Awake[f]) continue;
                bool allyUp = false; if (f <= 4) foreach (var a in G.Allies) if (a.Floor >= f && !a.A.Dead) { allyUp = true; break; }
                bool wake = hf >= f || allyUp
                    ||(f == 1 && G.Door != null && G.Door.State == StructState.Destroyed && H.Pos.DistanceTo(new Vec3(0, 0, GuanxingPlan.TC.Z + GuanxingPlan.TH)) < 30);
                if (!wake) continue;
                G.Awake[f] = true;
                foreach (var s in G.Soldiers) if (s.Floor == f && !s.A.Dead) { s.Active = true; s.A.Gone = false; s.Cd = MathF.Max(s.Cd, Rng.Range(.8f, 2f)); }
                if (f <= 4 && hf == f) GxSay("gx_floor" + f, true);
            }
            // —— 黑甲兵阵亡也算楼下有进展 ——
            int alive = G.SoldiersAlive(); if (alive < G.LastAlive) G.SummitT = G.Elapsed; G.LastAlive = alive;
            // —— 埋伏 / 登台 ——
            if (!G.AmbushSpawned && hf >= 3) { G.AmbushSpawned = true; GxSpawnSquad(3); GxSay("gx_ambush", true); DoShake(.4f); }
            if (!G.SummitBarked && G.MaxFloor >= 5) { G.SummitBarked = true; GxSay("gx_summit", true); }
            // —— 各层肃清(禁军据此上楼) ——
            for (int f = 1; f <= 4; f++)
            {
                if (G.Cleared[f]) continue;
                if (hf > f) G.PushT[f] += dt;
                if (!G.Awake[f] || G.SoldiersAlive(f) > 0) continue;
                if (f == 3 && (!G.AmbushSpawned || G.Ambush.Exists(a => !a.Dead && !a.Gone && GuanxingPlan.FloorOf(a.Pos) == 3 && GuanxingPlan.InTower(a.Pos.X, a.Pos.Z)))) continue;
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
            // —— 禁军进楼 / 爬梯 ——
            GxAllyClimb(dt);
            // —— 箭 ——
            GxShots(dt);
            // —— 血星引 ——
            GxStar(dt);
            // —— 胜负 ——
            if (!G.Won && G.AmbushSpawned && G.SummitSpawned && G.SquadAlive == 0)
            {
                G.Won = true; G.Shots.Clear(); G.StarOn = false;
                foreach (var s in G.Soldiers) if (!s.A.Dead) { s.Routed = true; s.A.Gone = true; }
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
                    if (!s.Ally && s.Floor >= 2 && A.OnGround && A.Pos.Y < (s.Floor >= 5 ? GuanxingPlan.SummitY : GuanxingPlan.FloorY(s.Floor)) - 3f) { s.Floor = Math.Max(1, GuanxingPlan.FloorOf(A.Pos)); s.Home = A.Pos; }      // 黑甲兵脚下的楼板被打穿掉了下去: 就地在那一层接着打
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
            float y0 = float.MaxValue, y1 = 0; foreach (var b in st.Boxes) { y0 = MathF.Min(y0, b.Y0); y1 = MathF.Max(y1, b.Y1); }
            for (int pass = 0; pass < 2; pass++)
                foreach (var s in pass == 0 ? Gx.Soldiers : Gx.Allies)
                {
                    var A = s.A; if (A.Dead || A.Gone) continue;      // 逐个盒子比高度: 木梯的踏板一级一个高度, 站在哪一级都得掉
                    foreach (var b in st.Boxes) if (MathF.Abs(A.Pos.Y - b.Y1) <= .8f && b.PointInside(new Vec3(A.Pos.X, b.Y1, A.Pos.Z), A.HbR)) { A.OnGround = false; s.Fixed = false; break; }
                }
            var c = new Vec3(st.X, (y0 + y1) * .5f, st.Z); Burst(c, 0x8a5a48, 26, 7, 1.1f, 1.8f); Burst(c, 0x5a4a40, 14, 4, 1.4f, 2.4f);
        }

        // ================= 黑甲军 =================
        GxSoldier GxSoldierOf(Actor A) => A != null && _gxOf.TryGetValue(A, out var s) ? s : null;

        /// <summary>UpdateEnemies 钩子: 黑甲军不交给 AiBrain(返回 true = 已处理)。</summary>
        bool GxDrive(Actor A, float dt)
        {
            if (A.Kind != GxSoldierKind) return GxSquadNav(A, dt);
            var s = GxSoldierOf(A); if (s == null || Gx == null || FightKind != GxKind) { MoveActor(A, Vec3.Zero, false, dt); return true; }
            GxSoldierTick(s, dt); return true;
        }

        readonly Dictionary<Actor, float> _gxApart = new Dictionary<Actor, float>();
        readonly Dictionary<Actor, Vec3> _gxNavStuck = new Dictionary<Actor, Vec3>();
        readonly Dictionary<Actor, float> _gxNavSide = new Dictionary<Actor, float>();
        readonly HashSet<Actor> _gxHold = new HashSet<Actor>(); readonly Dictionary<Actor, Vec3> _gxHome = new Dictionary<Actor, Vec3>();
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
                if (!channel && (G.MaxFloor >= 5 || A.Hp < A.MaxHp - .5f || G.Elapsed - G.SummitT > GxTune.SummitHoldT)) _gxHold.Remove(A);
                else
                {
                    var home = _gxHome.TryGetValue(A, out var hp0) ? hp0 : A.Pos; var d = home - A.Pos; var hmv = d.Length > .6f ? d.Normalized() * .6f : Vec3.Zero;
                    var H0 = G.Hero; A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(H0.Pos.X - A.Pos.X, H0.Pos.Z - A.Pos.Z), 1 - MathF.Exp(-dt * 4));
                    A.WantDash = false; A.Mv = hmv; MoveActor(A, hmv, false, dt); return true;
                }
            }
            int hf = G.HeroFloor, af = GuanxingPlan.InTower(A.Pos.X, A.Pos.Z, .9f) ? Math.Max(1, GuanxingPlan.FloorOf(A.Pos)) : 0;      // 贴着外墙算楼外
            _gxApart.TryGetValue(A, out float apart);
            bool sky(int f) => f == 0 || f == 5;      // 楼外 / 观星台: 露天, 彼此之间直接飞
            bool below = af == 0 && hf == 5 && A.Pos.Y < GuanxingPlan.SummitY + 1;      // 楼外低处 → 观星台: 先贴着楼身拔高, 免得一头撞在外墙上
            bool above = af == 5 && hf == 0;      // 观星台 → 楼外: 先越过台沿飞出楼身范围(AiBrain 会贴着台沿走、或一头扎进天井)
            if (af == hf || (sky(af) && sky(hf) && !below && !above)) { if (apart > 0) _gxApart[A] = 0; return false; }
            apart += dt; _gxApart[A] = apart; if (apart < GxTune.SquadApartT) return false;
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
            else if (above) { var H1 = G.Hero.Pos; mv = Toward(H1.X, GuanxingPlan.SummitY + 4, H1.Z); mv.Y = MathUtil.Clamp((GuanxingPlan.SummitY + 4 - A.Pos.Y) * .5f, -1, 1); }
            else mv = Atrium(hf >= 5 ? GuanxingPlan.SummitY + 2 : GuanxingPlan.FloorY(hf) + 2.5f);      // 楼内换层(含观星台 ↔ 楼内): 先到天井, 再升降
            // 卡住(柱子挡在直线上): 1 秒内几乎没动 → 侧移 1.2 秒
            if (!_gxNavStuck.TryGetValue(A, out var ns)) ns = new Vec3(A.Pos.X, 0, A.Pos.Z);
            float side = 0; _gxNavSide.TryGetValue(A, out side);
            if (MathF.Abs(side) > .01f) { side -= MathF.Sign(side) * dt; if (MathF.Abs(side) < .02f) side = 0; float sg = MathF.Sign(side); mv = new Vec3(-mv.Z * sg, mv.Y, mv.X * sg) * .9f + mv * .3f; }
            else if (apart - GxTune.SquadApartT > 1f && ((int)(apart * 1f) != (int)((apart - dt) * 1f)))
            {
                float moved = MathF.Sqrt((A.Pos.X - ns.X) * (A.Pos.X - ns.X) + (A.Pos.Z - ns.Z) * (A.Pos.Z - ns.Z)) + MathF.Abs(A.Pos.Y - ns.Y);
                if (moved < .6f) side = Rng.Next() < .5f ? 1.2f : -1.2f;
                _gxNavStuck[A] = A.Pos;
            }
            _gxNavSide[A] = side;
            if (!A.Fly && A.St.CanFly) { A.Fly = true; A.OnGround = false; }
            A.WantLand = false; A.WantDash = false;
            if (mv.X * mv.X + mv.Z * mv.Z > .01f) A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(mv.X, mv.Z), 1 - MathF.Exp(-dt * 6));
            A.Mv = mv; MoveActor(A, mv, false, dt);
            return true;
        }

        float GxMorale(int floor)
        {
            var o = floor >= 0 && floor < Gx.Officers.Length ? Gx.Officers[floor] : null; if (o == null) return 1f;
            return o.A.Dead ? 1f / 1.3f : 1f / .8f;
        }

        void GxSoldierTick(GxSoldier s, float dt)
        {
            var A = s.A; var R = s.Role; var Hero = Gx.Hero;
            if (R == GuanxingPlan.Role.Ballista && s.Mount >= 0 && (Gx.Ballistae[s.Mount] == null || Gx.Ballistae[s.Mount].State == StructState.Destroyed)) { s.Mount = -1; s.Act = GxAct.Idle; }      // 床弩毁了: 改用弓
            if (s.ClimbT > 0) { s.Act = GxAct.Idle; return; }      // 攀索中: 位置由 GxAllyClimb 摆
            if (Hero == null || Hero.Dead || Gx.Won) { GxMove(A, Vec3.Zero, dt); return; }
            float mk = (s.Ally ? 1f : GxMorale(s.Floor)) / GxTune.FireK;
            s.ActT += dt; s.Cd -= dt * mk; s.MeleeCd -= dt; s.PickT -= dt;
            if (A.Stagger > 0) { GxMove(A, Vec3.Zero, dt); return; }
            // —— 选对手(每半秒; 出手动作中不换人) ——
            if (s.Tgt != null && (s.Tgt.Dead || s.Tgt.Gone)) { s.Tgt = null; if (s.Act == GxAct.Aim || s.Act == GxAct.Wind) s.Act = GxAct.Idle; }
            if (s.PickT <= 0 && (s.Act == GxAct.Idle || s.Tgt == null)) { s.PickT = .5f; s.Tgt = GxPick(s); }
            var H = s.Tgt;
            if (H == null)
            {   // 没有对手: 黑甲军回岗; 禁军跟着陆沉(或赶往楼门/梯口)
                Vec3 mv0 = Vec3.Zero; float face0 = A.Yaw;
                if (s.Ally) mv0 = GxAllyFollow(s, ref face0);
                else if (!s.Fixed && !(R == GuanxingPlan.Role.Ballista && s.Mount >= 0)) { var hd0 = s.Home - A.Pos; hd0.Y = 0; float hl0 = hd0.Length; if (hl0 > 1.2f) { mv0 = hd0 / hl0 * .8f; face0 = MathUtil.LookYaw(mv0.X, mv0.Z); } else face0 = s.HomeYaw; }
                if (s.Act != GxAct.Jump) s.Act = GxAct.Idle;
                mv0 = GxKeepIn(s, mv0);
                A.Yaw = MathUtil.AngLerp(A.Yaw, face0, 1 - MathF.Exp(-dt * 6)); GxMove(A, mv0, dt); return;
            }
            Vec3 to = H.Pos - A.Pos; float dxz = MathF.Sqrt(to.X * to.X + to.Z * to.Z), dy = H.Pos.Y - A.Pos.Y;
            Vec3 dir = dxz > .01f ? new Vec3(to.X / dxz, 0, to.Z / dxz) : new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw));
            bool sameFloor = GxFloor(H) == s.Floor && GxSameSide(A.Pos, H.Pos) && !s.Fixed;
            bool level = sameFloor && MathF.Abs(dy) < 3.2f;
            Vec3 mv = Vec3.Zero; float face = MathUtil.LookYaw(to.X, to.Z); float leash = R == GuanxingPlan.Role.Cavalry ? 70 : R == GuanxingPlan.Role.Shield ? 20 : 12;
            bool mounted = R == GuanxingPlan.Role.Ballista && s.Mount >= 0;
            bool archer = R == GuanxingPlan.Role.Archer || R == GuanxingPlan.Role.Officer || (R == GuanxingPlan.Role.Ballista && !mounted);

            // —— 纵跳刺击(修士低空悬停在头顶) ——
            if (s.Act == GxAct.Jump)
            {
                if (!s.Struck && s.ActT > .4f && A.Chest.DistanceTo(H.Chest) < 2.7f) { s.Struck = true; GxMelee(s, H, R == GuanxingPlan.Role.Spear ? GxTune.SpearDmg : R == GuanxingPlan.Role.Shield ? GxTune.ShieldDmg : GxTune.SwordDmg, 2.9f); }
                if (A.OnGround && s.ActT > .2f) s.Act = GxAct.Idle;
                mv = dir * (dxz > 1 ? .8f : 0);
            }
            else if (R == GuanxingPlan.Role.Cavalry) mv = GxCavalry(s, dt, dir, dxz, level, H);
            else if (s.Act == GxAct.Wind)
            {   // 近身出手前摇
                float wind = R == GuanxingPlan.Role.Spear ? .45f : .35f;
                if (s.ActT >= wind)
                {
                    s.Act = GxAct.Idle; s.StrikeT = Time; s.MeleeCd = R == GuanxingPlan.Role.Spear ? 1.6f : 1.4f;
                    GxMelee(s, H, R == GuanxingPlan.Role.Spear ? GxTune.SpearDmg : R == GuanxingPlan.Role.Shield ? GxTune.ShieldDmg : GxTune.SwordDmg, R == GuanxingPlan.Role.Spear ? 3.5f : 2.5f);
                }
            }
            else if (s.Act == GxAct.Aim)
            {
                float aimT = mounted ? GxTune.BallistaAim : .55f;
                var want = H.Chest + H.Vel * (mounted ? .1f : .25f);
                s.Aim = mounted ? Vec3.Lerp(s.Aim, want, 1 - MathF.Exp(-dt * 2.5f)) : want;
                if (s.ActT >= aimT) { GxFire(s, mounted); s.Act = GxAct.Idle; s.ShotT = Time; s.Cd = (mounted ? GxTune.BallistaCd : GxTune.ArrowCd) * Rng.Range(.8f, 1.2f); }
            }
            else
            {
                // —— 近身: 拔剑 / 挺枪 / 盾墙前压 ——
                float engage = R == GuanxingPlan.Role.Shield ? 18 : R == GuanxingPlan.Role.Spear ? 7 : archer && !mounted ? 6 : 0;
                bool homeOk = s.Ally ? !s.Climbing || dxz < 5 : A.Pos.DistanceTo(s.Home) < leash;      // 禁军不拴岗位(赶路时只顾身边 5 米的敌人)
                bool hover = sameFloor && dy > 1.6f && dy < 5.8f && dxz < 3.4f;
                if (hover && A.OnGround && s.MeleeCd <= 0 && !mounted && !s.Fixed)
                {
                    s.Act = GxAct.Jump; s.ActT = 0; s.Struck = false; A.OnGround = false; A.Vy = GxTune.JumpV; s.MeleeCd = 2.2f; Sfx("swish");
                }
                else if (engage > 0 && level && dxz < engage && (homeOk || dxz < 3))
                {
                    float reach = R == GuanxingPlan.Role.Spear ? 3.0f : 1.9f;
                    if (dxz > reach) mv = dir * (R == GuanxingPlan.Role.Spear ? .8f : 1f);
                    else if (s.MeleeCd <= 0) { s.Act = GxAct.Wind; s.ActT = 0; }
                }
                else if (s.Ally)
                {   // 禁军: 盾/枪向同层的敌人压上去, 弓手站定放箭; 敌人不在同层(或隔着墙)就跟着陆沉
                    bool push = sameFloor && !archer && !s.Climbing;
                    if (push) mv = dir * .9f;
                    else { float f0 = face; mv = GxAllyFollow(s, ref f0); if (mv.LengthSq > .01f && dxz > 20) face = f0; }
                }
                else if (!mounted && !s.Fixed)
                {
                    var hd = s.Home - A.Pos; hd.Y = 0; float hl = hd.Length; if (hl > 1.2f) mv = hd / hl * .8f;
                    if (hl < 1.2f && dxz > 30) face = s.HomeYaw;
                }
                // —— 放箭 / 床弩 ——
                if ((archer || mounted) && s.Act == GxAct.Idle && s.Cd <= 0 && mv.LengthSq < .01f)
                {
                    float range = mounted ? 85 : GxTune.ArcherRange; var eye = A.Chest + new Vec3(0, .4f, 0);
                    if (eye.DistanceTo(H.Chest) < range && GxLos(eye, H.Chest)) { s.Act = GxAct.Aim; s.ActT = 0; s.Aim = H.Chest; }
                    else s.Cd = .6f;      // 看不见: 过会儿再看
                }
            }
            mv = GxKeepIn(s, mv);
            if (R != GuanxingPlan.Role.Cavalry || s.Act != GxAct.Charge) A.Yaw = MathUtil.AngLerp(A.Yaw, mv.LengthSq > .01f && s.Act == GxAct.Idle && dxz > 8 ? MathUtil.LookYaw(mv.X, mv.Z) : face, 1 - MathF.Exp(-dt * 7));
            GxMove(A, mv, dt);
        }

        // 凡人兵站定不动时跳过整套碰撞/重力(数十兵同屏时的主要开销)
        void GxMove(Actor A, Vec3 mv, float dt)
        {
            if (mv.LengthSq < 1e-4f && A.OnGround && !A.Fly && A.Kb.LengthSq < .0025f && A.Vel.X * A.Vel.X + A.Vel.Z * A.Vel.Z < .0025f && MathF.Abs(A.Vel.Y) < .05f)
            { A.Vel.X = 0; A.Vel.Z = 0; A.Hspeed = 0; return; }
            MoveActor(A, mv, false, dt);
        }

        Vec3 GxCavalry(GxSoldier s, float dt, Vec3 dir, float dxz, bool level, Actor H)
        {
            var A = s.A; bool reachable = level && H.Pos.Y - A.Pos.Y < 3f;
            if (s.Act == GxAct.Charge)
            {
                s.ChargeT += dt;
                if (!s.ChargeHit && A.Chest.DistanceTo(H.Chest) < 2.1f + A.HbR)
                {
                    s.ChargeHit = true; s.StrikeT = Time;
                    if (GxStrike(H, GxTune.CavDmg, A, A.Chest, true)) { H.Kb += s.ChargeDir * 11f; H.Stagger = MathF.Max(H.Stagger, .35f); }
                }
                var rel = H.Pos - A.Pos; float along = rel.X * s.ChargeDir.X + rel.Z * s.ChargeDir.Z;
                bool stuck = s.ChargeT > .8f && A.Hspeed < 4f;
                if (s.ChargeT > 3.4f || along < -9f || stuck) { s.Act = GxAct.Wheel; s.ActT = 0; }
                return s.ChargeDir * GxTune.CavChargeK;
            }
            if (s.Act == GxAct.Wheel)
            {
                A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(dir.X, dir.Z), 1 - MathF.Exp(-dt * 2.5f));
                if (s.ActT > 1.7f) { s.Act = GxAct.Idle; s.Cd = 1.2f; }
                return new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw)) * 1.5f;
            }
            if (reachable && dxz < 50 && dxz > 6 && s.Cd <= 0)
            {
                s.Act = GxAct.Charge; s.ActT = 0; s.ChargeT = 0; s.ChargeHit = false; s.ChargeDir = dir; A.Yaw = MathUtil.LookYaw(dir.X, dir.Z); Sfx("swish");
                return dir * GxTune.CavChargeK;
            }
            if (reachable && dxz <= 6) { A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(-dir.X, -dir.Z), 1 - MathF.Exp(-dt * 4)); return -dir * 1.6f; }      // 太近: 拨马拉开再冲
            if (s.Ally) { float f0 = MathUtil.LookYaw(dir.X, dir.Z); var fm = GxAllyFollow(s, ref f0); A.Yaw = MathUtil.AngLerp(A.Yaw, fm.LengthSq > .01f ? MathUtil.LookYaw(fm.X, fm.Z) : f0, 1 - MathF.Exp(-dt * 3)); return fm; }
            var hd = s.Home - A.Pos; hd.Y = 0; float hl = hd.Length; A.Yaw = MathUtil.AngLerp(A.Yaw, hl > 1.5f ? MathUtil.LookYaw(hd.X, hd.Z) : MathUtil.LookYaw(dir.X, dir.Z), 1 - MathF.Exp(-dt * 3));
            return hl > 1.5f ? hd / hl : Vec3.Zero;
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

        /// <summary>选最近的对手(别层的 +40 米, 看得见才射得着)。黑甲军: 陆沉(略优先) + 禁军; 禁军: 黑甲军 + 魔道修士。</summary>
        Actor GxPick(GxSoldier s)
        {
            var A = s.A; var G = Gx; Actor best = null; float bd = s.Ally ? 70f : 80f;
            void Try(Actor B, int bf, float k)
            {
                if (B == null || B.Dead || B.Gone) return;
                float d = B.Pos.DistanceTo(A.Pos) * k + (bf == s.Floor ? 0 : 40f); if (d < bd) { bd = d; best = B; }
            }
            if (s.Ally)
            {
                foreach (var e in G.Soldiers) if (!e.Routed) Try(e.A, e.Floor, 1f);
                // 先登台的禁军: 陆沉上来前按兵不动; 开打后先围攻转仪的霍蚀(他守着浑天仪不挪窝, 是凡人唯一射得中的修士)
                if (G.MaxFloor >= 5 || s.Floor < 5) foreach (var q in G.Squad) Try(q, GuanxingPlan.FloorOf(q.Pos), q == G.Deputy && _gxHold.Contains(q) ? GxTune.AllyDeputyK : 1.1f);
            }
            else
            {
                Try(G.Hero, G.HeroFloor, .8f);
                foreach (var e in G.Allies) Try(e.A, e.Floor, 1f);      // 梯上、绳上的禁军照样是靶子
            }
            return best;
        }

        /// <summary>禁军没有对手或对手够不着时的走位: 要进楼/上楼就去楼门/梯口, 否则跟到陆沉身边的站位(陆沉在别层就原地待命)。</summary>
        Vec3 GxAllyFollow(GxSoldier s, ref float face)
        {
            var A = s.A; var H = Gx.Hero; Vec3 goal; float run = 1f; bool stair = false;
            if (s.Breach != null)
            {   // 劈门: 散在门前 2~3 米(门外一侧)
                var b = s.Breach; bool gate = b == Gx.Gate;
                goal = new Vec3(b.X + MathUtil.Clamp(s.Off.X * .7f, -b.W * .5f + .6f, b.W * .5f - .6f), 0, b.Z + (gate ? 3.1f : 2.6f) + MathF.Abs(s.Off.Z) * .15f);
            }
            else if (s.Climbing)
            {
                if (s.Floor == 0) goal = A.Pos.Z > GuanxingPlan.DoorOut.Z - 1 || MathF.Abs(A.Pos.X) > 2.6f ? GuanxingPlan.DoorOut : GuanxingPlan.DoorIn;
                else { goal = GxStairGoal(s); stair = true; if (s.StairI >= 2) run = GxTune.AllyStairSpd; }      // 在梯上: 放慢成上楼的步速
            }
            else if (GxFloor(H) == s.Floor && (s.Floor >= 1 || GxSameSide(A.Pos, H.Pos) || A.Pos.Z > GuanxingPlan.CZ1))
            {
                goal = H.Pos + s.Off;
                if (s.Floor == 0 && !GxSameSide(A.Pos, H.Pos)) goal = new Vec3(MathUtil.Clamp(goal.X, -GuanxingPlan.PlazaHX + 2, GuanxingPlan.PlazaHX - 2), 0, MathF.Max(goal.Z, GuanxingPlan.CZ1 + 4));      // 门未破: 在广场上贴近
                if (s.Floor >= 1 && GuanxingPlan.InAtrium(goal.X, goal.Z, -1.5f)) { var o = goal - GuanxingPlan.TC; o.Y = 0; goal = GuanxingPlan.TC + o.Normalized() * (GuanxingPlan.AH + 2.5f); }      // 陆沉悬在天井上: 站到井边
                if (s.Floor >= 1) { float lim = GuanxingPlan.TH - 1.6f; goal.X = MathUtil.Clamp(goal.X, GuanxingPlan.TC.X - lim, GuanxingPlan.TC.X + lim); goal.Z = MathUtil.Clamp(goal.Z, GuanxingPlan.TC.Z - lim, GuanxingPlan.TC.Z + lim); }
            }
            else if (s.SpreadT > 0) { goal = s.Home; stair = true; }      // 刚上到新的一层: 从梯口散开, 别堵着后面的人
            else return Vec3.Zero;
            var d = goal - A.Pos; d.Y = 0; float l = d.Length;
            if (l < (stair ? .25f : s.Climbing ? .8f : 3.5f)) return Vec3.Zero;
            if (l < 8 && !s.Climbing && !stair) run = .7f;
            face = MathUtil.LookYaw(d.X, d.Z);
            return d / l * run;
        }

        /// <summary>别掉进天井(楼内); 黑甲军别走出外院; 观星门没破时禁军别贴到门上。</summary>
        Vec3 GxKeepIn(GxSoldier s, Vec3 mv)
        {
            var A = s.A; if (mv.LengthSq < .01f) return mv;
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

        /// <summary>禁军上到新的一层(走木梯或攀索上来的): 登记楼层, 从梯口散开几步。</summary>
        void GxAllyArrive(GxSoldier s)
        {
            var A = s.A; s.Floor++; s.Climbing = false; s.StairI = 0; s.WalkT = 0; s.ClimbT = 0; s.Tgt = null; s.Act = GxAct.Idle;
            float r1 = MathF.Abs(s.Off.X) * .37f, r2 = MathF.Abs(s.Off.Z) * .37f; r1 -= MathF.Floor(r1); r2 -= MathF.Floor(r2);
            s.Home = new Vec3(A.Pos.X + 2.2f + r1 * 5f, A.Pos.Y, A.Pos.Z + (r2 - .6f) * 3f); s.SpreadT = 3f;
        }

        /// <summary>
        /// 禁军进楼 / 上楼: 陆沉在更高一层、而路已打通(楼门破 / 本层黑甲兵清光) → 禁军赶往楼门或西南角木梯。
        /// 木梯是实体(GuanxingPlan.StairBoxes): 人沿路点一级级走上去 —— 梯脚旁候场 → 梯脚 → 第一跑 → 转角平台 → 第二跑 → 上一层梯口, 全程在场、看得见、打得着;
        /// 梯上两路并行, 每隔 AllyStairGap 秒放一个人上梯。掉下梯就回梯脚重走; 一段路超时(AllyWalkMax / AllyStairMax)直接算走到(兜底, 保证不卡死)。
        /// 木梯被打坏: 改从梯井口抛索攀上去(AllyClimbT 秒, 同样在场)。骑兵留在外院。
        /// </summary>
        void GxAllyClimb(float dt)
        {
            var G = Gx; int hf = G.HeroFloor;
            foreach (var s in G.Allies)
            {
                var A = s.A; if (A.Dead) { s.Climbing = false; s.ClimbT = 0; continue; }
                if (s.SpreadT > 0) s.SpreadT -= dt;
                if (s.Floor >= 2 && s.ClimbT <= 0 && A.OnGround && A.Pos.Y < (s.Floor >= 5 ? GuanxingPlan.SummitY : GuanxingPlan.FloorY(s.Floor)) - 3f)
                {   // 脚下的楼板被打穿, 掉到了下面: 按实际高度重新登记楼层, 再沿木梯走上来
                    s.Floor = Math.Max(1, GuanxingPlan.FloorOf(A.Pos)); s.Climbing = false; s.StairI = 0; s.WalkT = 0; s.Tgt = null;
                }
                if (s.ClimbT > 0)
                {   // 攀索: 沿梯井口北沿的绳子匀速上升
                    var rope = GuanxingPlan.StairRope(s.Floor); s.ClimbT -= dt; float u = 1 - MathF.Max(0, s.ClimbT) / MathF.Max(.1f, s.ClimbDur);
                    A.Vel = Vec3.Zero; A.Vy = 0; A.Kb = Vec3.Zero; A.OnGround = true;
                    float rz = rope.From.Z + MathUtil.Clamp(s.Off.X * .5f, -2.5f, 2.5f);      // 几根绳子沿井口东沿并排, 各人各攀一根
                    if (s.ClimbT > 0) { A.Pos = new Vec3(rope.From.X, rope.From.Y + u * GuanxingPlan.SH, rz); A.Yaw = MathF.PI * .5f; UpdateBoxes(A); continue; }
                    A.Pos = new Vec3(rope.To.X, GroundAt(rope.To.X, rope.To.Y + .5f, rz), rz); UpdateBoxes(A);
                    G.RopeUsed[s.Floor]++; GxAllyArrive(s); continue;
                }
                // 破门: 主角已经过了观星门(翻墙进院 / 进了楼)而门还关着 → 禁军自己劈门; 主角进了楼而楼门还关着 → 劈楼门(骑兵不进楼, 不劈楼门)
                s.Breach = null;
                if (s.Floor == 0 && !G.Won)
                {
                    bool gateUp = G.Gate != null && G.Gate.State != StructState.Destroyed, doorUp = G.Door != null && G.Door.State != StructState.Destroyed;
                    bool heroPast = hf >= 1 || G.Hero.Pos.Z < GuanxingPlan.CZ1 - 1;
                    if (heroPast && gateUp && A.Pos.Z > GuanxingPlan.CZ1) s.Breach = G.Gate;
                    else if (hf >= 1 && doorUp && !gateUp && s.Role != GuanxingPlan.Role.Cavalry) s.Breach = G.Door;
                    if (s.Breach != null)
                    {
                        s.Climbing = true; s.WalkT = 0; var b = s.Breach;
                        if (MathF.Abs(A.Pos.Z - b.Z) < 5.5f &&MathF.Abs(A.Pos.X - b.X) < b.W * .5f + 2.5f) DamageStructure(b, GxTune.AllyBreachDps * dt, A);
                        continue;
                    }
                }
                // 楼外 → 一层: 楼门破了才进得去(凡人不会飞); 楼内: 本层黑甲兵清光了才上(不丢下身后的敌人), 主角在上层久等不清也上
                bool open = s.Floor == 0 ? G.Door != null && G.Door.State == StructState.Destroyed : s.Floor <= 4 && (G.Cleared[s.Floor] || G.PushT[s.Floor] > GxTune.AllyPushT);
                bool rally = GxTune.AllyRally && s.Floor == 4 && hf >= 4;
                bool want = !G.Won && (hf > s.Floor || rally) && open && s.Role != GuanxingPlan.Role.Cavalry;
                if (!want) { s.Climbing = false; s.WalkT = 0; s.StairI = 0; continue; }
                s.Climbing = true; s.WalkT += dt;
                if (s.Floor == 0)
                {
                    if (GuanxingPlan.InTower(A.Pos.X, A.Pos.Z, 1f) || s.WalkT > GxTune.AllyWalkMax)
                    {
                        if (!GuanxingPlan.InTower(A.Pos.X, A.Pos.Z, 1f)) { var q = GuanxingPlan.DoorIn; A.Pos = new Vec3(q.X + Rng.Range(-2f, 2f), GroundAt(q.X, .5f, q.Z), q.Z); A.Vel = Vec3.Zero; UpdateBoxes(A); }
                        s.Floor = 1; s.Climbing = false; s.WalkT = 0; s.Tgt = null; s.Home = A.Pos;
                    }
                }
                else
                {
                    var g = GxStairGoal(s); float dx = A.Pos.X - g.X, dz = A.Pos.Z - g.Z, d2 = dx * dx + dz * dz;
                    if (!GxStairOk(s.Floor))
                    {   // 木梯已毁: 走到梯井口下面, 抛索攀上去
                        s.StairI = 0;
                        if (d2 < 1.2f * 1.2f || s.WalkT > GxTune.AllyWalkMax) { s.ClimbDur = s.ClimbT = GxTune.AllyClimbT * Rng.Range(.8f, 1.2f); s.WalkT = 0; s.Act = GxAct.Idle; s.Tgt = null; }
                        continue;
                    }
                    float y0 = GuanxingPlan.FloorY(s.Floor);
                    if (s.StairI >= 2 && A.OnGround)
                    {   // 在梯上被挤下去 / 击退掉下去(脚下不是踏板, 或比该处踏面低了一大截) → 回梯脚重走
                        float h = GuanxingPlan.StairHeightAt(A.Pos.X, A.Pos.Z);
                        if (h < 0 || A.Pos.Y - y0 < h - 1.2f) { s.StairI = 0; s.WalkT = 0; continue; }
                    }
                    bool at = d2 < .6f * .6f && MathF.Abs(A.Pos.Y - g.Y) < 1f;
                    if (!at && s.WalkT > (s.StairI < 2 ? GxTune.AllyWalkMax : GxTune.AllyStairMax))
                    {   // 兜底: 这段路走不通(被挤住、被什么挡了) → 直接算走到
                        A.Pos = new Vec3(g.X, GroundAt(g.X, g.Y + .5f, g.Z), g.Z); A.Vel = Vec3.Zero; A.Vy = 0; A.Kb = Vec3.Zero; A.OnGround = true; UpdateBoxes(A); at = true;
                    }
                    if (!at) continue;
                    if (s.StairI == 0)
                    {   // 候场: 轮到了才上梯(两路并行, 前后隔开)
                        if (G.Elapsed - G.StairGateT[s.Floor] < GxTune.AllyStairGap) { s.WalkT = 0; continue; }
                        G.StairGateT[s.Floor] = G.Elapsed; s.Lane = (G.StairEntered[s.Floor]++ & 1) == 0 ? -1 : 1;
                    }
                    s.WalkT = 0; s.StairI++;
                    if (s.StairI >= GuanxingPlan.StairPath(s.Floor).Length) { G.StairUsed[s.Floor]++; GxAllyArrive(s); }
                }
            }
        }

        bool GxLos(Vec3 a, Vec3 b)
        {
            var d = b - a; float L = d.Length; if (L < 1.5f) return true; d = d / L;
            for (float t = 1.2f; t < L - 1f; t += 1.5f) if (StructureAt(a + d * t, .05f) != null) return false;
            return true;
        }

        void GxMelee(GxSoldier s, Actor H, float dmg, float reach)
        {
            if (H == null || H.Dead || H.Gone || H.Chest.DistanceTo(s.A.Chest) > reach + H.HbR) return;
            if (GxStrike(H, dmg, s.A, s.A.Chest, true) && H == Gx.Hero) Gx.MeleeHits++;
        }

        void GxFire(GxSoldier s, bool ballista)
        {
            var A = s.A; var fwd = new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw));
            var from = A.Chest + new Vec3(0, ballista ? 0 : .35f, 0) + fwd * (ballista ? 2f : .5f);
            float spd = ballista ? GxTune.BallistaSpeed : GxTune.ArrowSpeed;
            var tgt = s.Aim; float dist = from.DistanceTo(tgt);
            if (!ballista)
            {
                float sp = GxTune.ArrowSpread * dist / 30f;
                tgt += new Vec3(Rng.Range(-sp, sp), Rng.Range(-sp, sp) * .6f, Rng.Range(-sp, sp));
                tgt.Y += .5f * 3f * (dist / spd) * (dist / spd);      // 抬高补偿下坠
            }
            var v = (tgt - from).Normalized() * spd;
            Gx.Shots.Add(new GxShot { Kind = ballista ? 1 : 0, Pos = from, Vel = v, Dmg = ballista ? GxTune.BallistaDmg : GxTune.ArrowDmg, Src = A, Team = A.Team });
            if (ballista || s.Tgt == Gx.Hero) Sfx(ballista ? "shatter" : "swish");
        }

        void GxShots(float dt)
        {
            var G = Gx; var H = G.Hero; var list = G.Shots;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var s = list[i]; s.Age += dt; if (s.Kind == 0) s.Vel.Y -= 3f * dt;
                var np = s.Pos + s.Vel * dt; bool kill = s.Age > 3.5f || np.Y < -1;
                if (!kill)
                {   // 打对面阵营的第一个人(陆沉 / 禁军 / 黑甲军 / 魔道修士)
                    float mx = MathF.Min(s.Pos.X, np.X) - 2.5f, Mx = MathF.Max(s.Pos.X, np.X) + 2.5f, mz = MathF.Min(s.Pos.Z, np.Z) - 2.5f, Mz = MathF.Max(s.Pos.Z, np.Z) + 2.5f;
                    for (int j = 0; j < Actors.Count; j++)
                    {
                        var B = Actors[j]; if (B.Team == s.Team || B.Dead || B.Gone || B.Phantom) continue;
                        if (B.Pos.X < mx || B.Pos.X > Mx || B.Pos.Z < mz || B.Pos.Z > Mz) continue;
                        if (MathUtil.SegSegDist2(s.Pos, np, B.HbA, B.HbB) >= (B.HbR + .25f) * (B.HbR + .25f)) continue;
                        if (GxStrike(B, s.Dmg, s.Src, s.Pos, true))
                        {
                            if (B == H) G.ArrowHits++; else if (B.Kind != GxSoldierKind && s.Team == Team.Player) G.AllyHitsOnSquad++;
                            if (s.Kind == 1) { B.Kb += s.Vel.Normalized() * 8f; B.Stagger = MathF.Max(B.Stagger, .3f); }
                        }
                        kill = true; break;
                    }
                }
                if (!kill && StructureAt(np, .02f) != null) { kill = true; if (s.Kind == 1) Burst(np, 0x9a8a70, 8, 5, .4f, .5f); }
                if (kill) { list.RemoveAt(i); continue; }
                s.Pos = np;
            }
        }

        /// <summary>凡人一击(箭/刀/枪/马/血星): 举着随身剑/玉盾/黑煞且朝向来处 → 挡下(扣法力)。返回 true = 打中了。</summary>
        bool GxStrike(Actor H, float dmg, Actor src, Vec3 from, bool blockable)
        {
            if (H.Dead || H.Invuln > 0 || (H.IsPlayer && T.God) || H.MergeT > 0) return false;
            if (blockable && H.ShieldUp && src != null && GuardCovers(H, src) && H.Ling > dmg * .5f)
            {
                H.Ling -= dmg * .5f; if (H == Gx.Hero) Gx.Blocks++; Text((H.Chest + from) * .5f, "挡", "clash"); Burst(H.Chest, 0xdff4ff, 6, 5, .25f, .35f); Sfx("ting"); return false;
            }
            bool quiet = H.Kind == GxSoldierKind && (src == null || src.Kind == GxSoldierKind);      // 凡人对砍: 不飘字(几十人混战满屏数字)
            if (blockable && H.Kind == GxSoldierKind) { dmg = GxShieldBlock(H, dmg, from, quiet); if (dmg <= 1e-3f) return false; }      // 凡人盾兵正面也挡刀箭
            if (src != null && src.Kind == GxSoldierKind && src.Team == Team.Player && H.Kind != GxSoldierKind && H != Gx.Hero) Gx.AllyHitsOnSquad++;
            GxHurt(H, dmg, from, quiet);
            if (H.Dead && src != null && src.Team == Team.Player && src.Kind == GxSoldierKind) Gx.AllyKills++;
            return true;
        }

        /// <summary>直接结算(先扣护体真气); 不给无敌帧(否则箭雨反成护身符)。</summary>
        void GxHurt(Actor B, float dmg, Vec3 from, bool quiet = false)
        {
            B.QiHitT = Time;
            if (B.Qi > 0) { float ab = MathF.Min(B.Qi, dmg); B.Qi -= ab; dmg -= ab; Text(B.Chest, ((int)MathUtil.JsRound(MathF.Max(1, ab))).ToString(), "qi"); if (B.Qi <= .001f) { B.Qi = 0; Text(B.Chest, "真气破", "stun"); Sfx("shatter"); } }
            if (dmg > 1e-3f)
            {
                B.Hp -= dmg;
                if (!quiet) { Text(B.Chest, ((int)MathUtil.JsRound(MathF.Max(1, dmg))).ToString(), B.IsPlayer ? "hurt" : "dmg"); Burst(B.Chest, 0xff6060, 8, 5, .3f, .35f); }
                if (B.IsPlayer) { DoShake(.25f); Sfx("hurt"); }
            }
            var d = B.Pos - from; d.Y = 0; if (d.LengthSq > 1e-4f) B.Kb += d.Normalized() * 2f;
            if (B.Hp <= 0) { B.Hp = 0; if (B.IsPlayer) { B.Dead = true; Mode = GameMode.Dead; Events.PlayerDefeated(); } else KillActor(B); }
        }

        /// <summary>HookIncomingDamage 钩子: 剑盾兵(黑甲/禁军)正面挡修士的飞剑法器(盾有耐久, 重击直接破盾)。其他人照常结算。</summary>
        float GuanxingDamage(Actor B, float dmg, Vec3 from)
        {
            if (Gx == null || FightKind != GxKind || B.Kind != GxSoldierKind) return dmg;
            return GxShieldBlock(B, dmg, from, false);
        }

        float GxShieldBlock(Actor B, float dmg, Vec3 from, bool quiet)
        {
            var s = GxSoldierOf(B); if (s == null || s.Role != GuanxingPlan.Role.Shield || s.Guard <= 0 || B.Stagger > 0 || s.Act == GxAct.Jump) return dmg;
            var f = new Vec3(MathF.Sin(B.Yaw), 0, MathF.Cos(B.Yaw)); var d = from - B.Pos; d.Y = 0; float l = d.Length; if (l < .05f || f.Dot(d / l) < GxTune.ShieldCone) return dmg;
            if (dmg >= GxTune.ShieldBreakDmg) { s.Guard = 0; B.Stagger = .8f; Text(B.Chest, "破盾", "crit"); Sfx("shatter"); return dmg * .5f; }
            s.Guard -= dmg; if (!quiet) { Text(B.Chest, "盾挡", "clash"); Sfx("ting"); }
            if (s.Guard <= 0) { s.Guard = 0; B.Stagger = .6f; if (!quiet) Text(B.Chest, "盾裂", "stun"); }
            return dmg * GxTune.ShieldBlockK;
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
