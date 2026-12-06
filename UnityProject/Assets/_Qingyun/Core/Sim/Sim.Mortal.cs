using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 与关卡无关的凡人兵作战逻辑(邪道第五章皇城 Sim.Evil5.Army.cs、正道第六章观星楼 Sim.Guanxing.cs 共用这一份; 关卡只给岗位 Post 与地形钩子)。
    // · 兵种数值: 一律直接读 GxTune(Sim.Guanxing.cs 开头 —— 弓箭冷却/射程/箭速/散布, 气血倍率, 纵跳初速, 骑兵冲锋倍率), 不另抄一份: 改一处各处同变, 同一兵种在各处一致。
    // · 兵器(2026-12-06 起是独立物件, Sim.MortalArms.cs): 伤害 / 耐久 / 盾的挡法都在兵器表 MortalArms; 每人身上 A.MainArm / OffArm / SideArm。
    //   出手伤害取手里那件(ArmMelee / ArmShoots), 命中掉耐久, 用坏了换备用的或拳脚; 弓断了改近战。
    //   动作时序(原观星楼 GxSoldierTick 的那一套, 现已并入这里): 拉弓 .55 秒(床弩瞄 BallistaAim 秒)、剑盾前摇 .35 / 枪 .45 秒、出手间隔 1.4 / 1.6 秒、出手距离 1.9 / 3.0 米、
    //   修士低空悬停在头顶 → 纵跳刺击、骑兵冲锋(≤3.4 秒) → 拨马(1.7 秒)。表现层 GuanxingCrowd 按同一套时序出帧。
    // · 凡人是普通 Actor: Kind = GxSoldierKind, Realm 0(境界决定不会飞: St.CanFly = false), 无护体真气、无法宝, Ai = null(不走 AiBrain; SiegeDrive 等按 Ai == null 跳过)。
    //   修士的飞剑/剑气、守城器械、余波都照常打得到(HurtActor)。凡人的刀箭打修士也走通用伤害结算(HurtActorLight: 禅定罩、护体罡气、蝉蜕衣照常挡; 不给受击无敌)。
    // · 驱动: Sim.UpdateEnemies 里 GxDrive 对"不在观星楼"的 GxSoldierKind 只做一次零输入 MoveActor(重力/碰撞/击退/惯性);
    //   MortalStep 在关卡每帧 Tick 里做决策, 把想走的速度预写进 Vel(下一帧那次 MoveActor 的惯性收敛正好落在它上面), 不重复积分。
    // · 作战优先级(用户定): ① 感知范围内有敌方凡人 → 只打凡人(弓手对射, 盾/枪接战, 骑兵冲阵; 近战够不着就守住阵位);
    //   ② 附近没有敌方凡人 → 协助己方修士: 先打"正与己方修士缠斗"的敌修(弓弩齐射, 盾/枪围上去, 悬在头顶就纵跳刺);
    //   保命: 关卡给的危险圈(余波预警 / 法炮落点) → 散开(盾兵面朝来处后撤)。两边用同一套。

    /// <summary>凡人作战的通用参数(兵种数值见 GxTune)。</summary>
    public static class MortalTune
    {
        /// <summary>感知敌方凡人的半径(米; = 弓箭射程 GxTune.ArcherRange)。</summary>
        public static float Sense = 55f;
        /// <summary>敌修与"它正在打的己方修士"相距此距离内, 算被缠住(协助的首选)。</summary>
        public static float EngagedR = 25f;
        /// <summary>没被缠住的敌修: 弓手只射这么近的(自卫), 近战只打这么近的。</summary>
        public static float SelfDefR = 30f, SelfDefMelee = 8f;
        /// <summary>近战接敌距离: 打凡人时盾/枪冲上去的距离; 协助修士时盾 / 枪围上去的距离(观星楼原值: 盾 18、枪 7)。</summary>
        public static float ChargeMortal = 40f, HelpShield = 18f, HelpSpear = 12f;
        /// <summary>刀枪砍中修士: 打断(硬直秒); 同一个修士每 StaggerGap 秒最多被凡人打断一次(十几人围着也不会被锁死)。</summary>
        public static float MeleeStagger = .25f, StaggerGap = 1.5f;
        /// <summary>危险圈检查: 每 ThinkK 帧轮到一次(按 Id 错开); 散开持续秒数。</summary>
        public static int ThinkK = 3; public static float FleeT = .7f;
        /// <summary>编制(用户定): 十人队一名筑基(什长), 每满百人一名结丹(百夫长), 万人一名本阵营元婴。</summary>
        public static int SquadSize = 10, CaptainPer = 100, MarshalPer = 10000;
        /// <summary>
        /// 带队修士跟着本队(策划 2026-12-06「队正会跟着自己的部下一起突进而不是脱离军队独自作战」): 什长在本队(人最密那一团, ClusterR 米)重心 LeadR 米内作战、随队推进 / 冲锋, 出圈就回;
        /// 百夫长同理, 跟着整支百人队人最密的那一团(CaptainR)。护队: 只打离本队 GuardR 米内的敌人(或正在打自己的; 飞剑射程够得着, 不必追过去)。
        /// 原先 LeadR 22 / CaptainR 35 且圈里照常绕着目标打、看不见敌人就朝最近的敌人摸, 实测什长平均离队 19 米、两成时间在 22 米外。
        /// </summary>
        public static float LeadR = 10f, GuardR = 40f, CaptainR = 14f, ClusterR = 15f;
        /// <summary>什长阵亡: 本队士气受挫, 散开后撤 RoutT 秒, 之后并入邻队。</summary>
        public static float RoutT = 5f;
        /// <summary>修士先打修士(策划定的战术, AiBrain.PickTarget): AI 修士(主角除外)CultFirstR 米内看得见敌方修士时只打修士, 没有才打凡人。</summary>
        public static float CultFirstR = 40f;
        /// <summary>带队修士(什长/百夫长)的 AI 参数, 敌我同一套(观星楼、皇城共用 MortalCadreAi); 差别只来自门派配置(有没有破雾)和技巧值。</summary>
        public static float CadreWaveP = .14f, CadreBeamP = .35f, CadrePalmP = .25f, CadreDefP = .85f;
        /// <summary>操器械的凡人(2026-12-06): 这么近(米)有敌人时离开器械拿随身兵器迎战(贴脸用不了床弩, 打得着也不用); 身边 MountBackR 米内没敌人了再回去操作。通用(观星楼、皇城、驰援飞舟)。</summary>
        public static float MountMeleeR = 4f, MountBackR = 6f;
    }

    /// <summary>十人队: 什长(筑基修士, 普通 AI)与兵。</summary>
    public sealed class MortalSquad
    {
        public int Id; public bool Def, Broken; public Actor Leader;
        public readonly List<MortalUnit> Men = new List<MortalUnit>();
        public Vec3 Center { get { Vec3 c = Vec3.Zero; int n = 0; foreach (var u in Men) if (!u.A.Dead && !u.A.Gone) { c += u.A.Pos; n++; } return n > 0 ? c / n : Vec3.Zero; } }
        public int Alive { get { int n = 0; foreach (var u in Men) if (!u.A.Dead && !u.A.Gone) n++; return n; } }
    }

    /// <summary>一名凡人兵在关卡里的编制与岗位(GxSoldier 是作战状态, 外观层 GuanxingCrowd 直接画它)。</summary>
    public sealed class MortalUnit
    {
        public GxSoldier S;
        public Actor A => S.A;
        /// <summary>守城一方(禁军配色; S.Ally 同步为 true 只为表现层挑配色, 作战逻辑不看 S.Ally)。</summary>
        public bool Def;
        /// <summary>关卡任务: 0 野战 / 1 墙头 / 2 撞车 / 3 云梯 / 4 预备队。</summary>
        public int Task;
        /// <summary>在墙顶 / 旗手(画旗) / 关卡接管中(推撞车、爬云梯: 不接战, 位置与速度由关卡给)。</summary>
        public bool Wall, Flag, Busy, Climbing;
        /// <summary>岗位(阵位)、朝向、离岗多远就不再追。</summary>
        public Vec3 Post; public float PostYaw, Leash = 20f;
        /// <summary>活动范围(墙头不掉下去): X0..X1 × Z0..Z1。</summary>
        public float X0 = -1e9f, X1 = 1e9f, Z0 = -1e9f, Z1 = 1e9f;
        /// <summary>当前对手的来由: 0 无 / 1 敌方凡人 / 2 协助修士(敌修正被缠住) / 3 自卫(敌修就在身边); 4 正在躲。</summary>
        public int Why;
        public float FleeT; public Vec3 Away;
        /// <summary>弓手瞄的敌方凡人被挡住: 朝它走这么多秒去找射界(不站着干等)。</summary>
        public float SeekT;
        /// <summary>关卡编组 / 组内序号(按阶段换阵位用); 云梯号。</summary>
        public int Group, Slot, Ladder = -1;
        /// <summary>所属十人队; 士气受挫(什长阵亡)后撤的剩余秒数。</summary>
        public MortalSquad Squad; public float RoutT;
        /// <summary>赶往岗位的步速(相对跑速; 皇城 .8, 观星楼赶路 1、梯上 .6)与"到岗"的距离(米; 楼梯路点要走准)。</summary>
        public float Run = .8f, Near = 1.2f;
        /// <summary>操器械的兵暂时离开器械近身迎战(MortalMounted; 敌人走了自动回去)。</summary>
        public bool OffMount;
    }

    public delegate bool MortalDanger(Actor A, out Vec3 away);

    /// <summary>一支(两边合在一起的)凡人军队: 兵、箭、关卡给的地形判断。</summary>
    public sealed class MortalArmy
    {
        public readonly List<MortalUnit> Units = new List<MortalUnit>();
        public readonly List<GxShot> Shots = new List<GxShot>();
        /// <summary>并队次数(MortalJoinSquad 每并一个兵 +1): 关卡按战术排岗位的, 看到它变了就重排一次(并队时岗位是那一队当时的重心, 战术变了以后会落在旧地方)。</summary>
        public int Joins;
        public int Frame;
        /// <summary>两点之间隔着走不过去、也看不穿的东西(例如城门没破时的城墙内外)。null = 都连通。</summary>
        public Func<Vec3, Vec3, bool> Apart;
        /// <summary>从 from 走向 to 的下一个路点(例如绕到城门洞)。null = 直线。</summary>
        public Func<Vec3, Vec3, Vec3> Route;
        /// <summary>某一方射出的箭在此处被挡下(例如护城大阵只挡邪道)。</summary>
        public Func<Vec3, Team, bool> Blocked;
        /// <summary>危险圈(余波预警 / 法炮落点): 在圈里 → true + 逃离方向。</summary>
        public MortalDanger Danger;
        /// <summary>士气受挫时往哪退(兵 → 后撤点)。null = 退离最近的敌方凡人。</summary>
        public Func<MortalUnit, Vec3> Rear;
        /// <summary>十人队与百夫长(下标 0 攻 / 1 守, 按 MortalUnit.Def)。</summary>
        public readonly List<MortalSquad> Squads = new List<MortalSquad>();
        public readonly Actor[] Captain = new Actor[2];
        /// <summary>什长该待的位置(默认 = 本队重心; 例如墙下的队, 什长在墙头督阵)。</summary>
        public Func<MortalSquad, Vec3> Anchor;
        /// <summary>关卡的额外走位限制(例如别踩进天井、别往楼板的洞里走): 给出想走的方向, 返回改过的方向。null = 不限。</summary>
        public Func<MortalUnit, Vec3, Vec3> Keep;
        /// <summary>此兵正操作守城床弩(瞄 BallistaAim 秒, 射床弩矢; 不走动、不纵跳)。null = 没有床弩。</summary>
        public Func<MortalUnit, bool> Mounted;
        /// <summary>操弩手的射界: 目标不在 (兵, 目标) 的射界里就不挑、不射。null = 不限。</summary>
        public Func<MortalUnit, Actor, bool> Arc;
        /// <summary>操弩手认敌的距离(米; 例如有望斗瞭望)。0 = 同凡人目力 MortalTune.Sense。</summary>
        public float MountedSense;
        /// <summary>出手快慢倍率(士气: 校尉活着 &gt;1、阵亡 &lt;1)。null = 1。</summary>
        public Func<MortalUnit, float> Morale;
        /// <summary>凡人一击之后(受击者, 出手者, 0 箭/床弩 · 1 刀枪马 · 2 被法宝挡下): 关卡记统计用。</summary>
        public Action<Actor, Actor, int> OnHit;
        /// <summary>统计: 射出的箭 / 凡人打中修士的次数 / 凡人打断修士的次数 / 凡人杀敌(含凡人)。</summary>
        public int Arrows, HitsOnCultivators, Staggers, Kills;
        public int Alive(bool def) { int n = 0; foreach (var u in Units) if (u.Def == def && !u.A.Dead && !u.A.Gone) n++; return n; }
    }

    public partial class Sim
    {
        readonly Dictionary<Actor, MortalUnit> _mortalOf = new Dictionary<Actor, MortalUnit>();
        readonly Dictionary<Actor, float> _mortalStagT = new Dictionary<Actor, float>();
        public MortalUnit MortalOf(Actor a) => a != null && _mortalOf.TryGetValue(a, out var u) ? u : null;
        public static bool IsMortalSoldier(Actor a) => a != null && a.Kind == GxSoldierKind;
        /// <summary>带队修士的 AI(敌我同一套, MortalTune.Cadre*): 破雾倾向只看门派配置里有没有破雾。</summary>
        public static AiState MortalCadreAi(float skill, Loadout L) => new AiState { Skill = skill, Sense = true, CanFly = true, Want = 11, AtkMin = 1.8f, AtkMax = 3.2f, Aggr = 1f,
            WaveP = MortalTune.CadreWaveP, BeamP = L != null && L.Pofog > 0 ? MortalTune.CadreBeamP : 0, PalmP = MortalTune.CadrePalmP, DefP = MortalTune.CadreDefP, MistUse = false, YudengP = 0 };
        void MortalReset() { _mortalOf.Clear(); _mortalStagT.Clear(); ArmsReset(); }
        /// <summary>按编制是远射的兵种(站位 / 战术用; 此刻能不能放箭看手里的弓: ArmShoots)。</summary>
        static bool MortalRanged(GuanxingPlan.Role r) => r == GuanxingPlan.Role.Archer || r == GuanxingPlan.Role.Officer || r == GuanxingPlan.Role.Ballista;

        /// <summary>凡人气血倍率(与 GxSpawnSoldier 第 235 行同一张表)。</summary>
        public static float MortalHpK(GuanxingPlan.Role r)
            => r == GuanxingPlan.Role.Shield ? GxTune.ShieldHpK : r == GuanxingPlan.Role.Spear ? GxTune.SpearHpK : r == GuanxingPlan.Role.Cavalry ? GxTune.CavHpK
             : r == GuanxingPlan.Role.Officer ? GxTune.OfficerHpK : r == GuanxingPlan.Role.Ballista ? GxTune.CrewHpK : GxTune.ArcherHpK;

        /// <summary>
        /// 此兵此刻在操器械: 关卡说他在器械上(M.Mounted), 且没有暂时下来近身迎战。
        /// MortalTune.MountMeleeR 米内有敌人(凡人或修士, 没隔着墙/楼板) → 下来拿随身兵器打; MountBackR 米内没敌人了 → 回去。
        /// </summary>
        bool MortalMounted(MortalArmy M, MortalUnit u)
        {
            if (M.Mounted == null || !M.Mounted(u)) { u.OffMount = false; return false; }
            var A = u.A;
            float r = u.OffMount ? MortalTune.MountBackR : MortalTune.MountMeleeR; bool near = false;
            void See(Actor B)
            {
                if (B.Dead || B.Gone || B.Phantom || B.Team == A.Team || B.Pos.DistanceSq(A.Pos) > r * r) return;
                if (M.Apart != null && M.Apart(A.Pos, B.Pos)) return;
                if (MathF.Abs(B.Pos.Y - A.Pos.Y) < 3.2f) near = true;      // 不看视线: 器械本身会挡住弩后的人
            }
            for (int i = 0; i < M.Units.Count; i++) if (M.Units[i].Def != u.Def) See(M.Units[i].A);
            for (int i = 0; i < Actors.Count; i++) if (!IsMortalSoldier(Actors[i])) See(Actors[i]);
            u.OffMount = near;
            return !u.OffMount;
        }

        /// <summary>
        /// 生成一名凡人兵(建法与 GxSpawnSoldier 相同: Realm 0、无法宝、无护体真气、气血 = 凡人基础 × 兵种倍率), 按兵种发兵器(ArmEquip: 盾兵一面盾 + 腰刀, 弓手弓 + 短刀……)。
        /// def = 表现层配色(true 禁军 / false 黑甲); team = 阵营。
        /// </summary>
        public MortalUnit MortalSpawn(MortalArmy M, GuanxingPlan.Role role, bool def, Team team, string name, float x, float y, float z, float yaw)
        {
            bool cav = role == GuanxingPlan.Role.Cavalry;
            var spec = new ActorSpec
            {
                Kind = GxSoldierKind, Name = name, Team = team, Realm = 0, Stage = 0, HbR = cav ? .85f : .42f, Look = (def ? "gx_ally_" : "gx_") + role.ToString().ToLowerInvariant(),
                Loadout = new Loadout { Swords = 0, Guard = false, Jade = false, Blink = false, Wave = false, Mist = false, Palm = false, Pofog = 0 },
                Ai = new AiState { Skill = .5f, Sense = false, CanFly = false }, X = x, Y = y, Z = z,
            };
            var A = CreateActor(spec); A.Ai = null;      // 不走 AiBrain
            A.Pos = new Vec3(x, GroundAt(x, y + .3f, z), z); A.Yaw = yaw; A.MaxQi = 0; A.Qi = 0; A.OnGround = true; A.Fly = false; UpdateBoxes(A);
            StoryScaleHp(A, MortalHpK(role));
            var s = new GxSoldier { A = A, Role = role, Home = A.Pos, HomeYaw = yaw, Active = true, Cd = Rng.Range(.5f, 2.5f), Ally = def, PickT = Rng.Range(0f, .5f) };
            ArmEquip(A, role);
            var u = new MortalUnit { S = s, Def = def, Post = A.Pos, PostYaw = yaw };
            M.Units.Add(u); _mortalOf[A] = u;
            return u;
        }

        // ================= 编制: 十人队 / 百夫长 =================
        /// <summary>按人数算带队修士(用户定的编制): 十人一队一名筑基什长(人数按 10 取整, 至少一队), 每满百人一名结丹百夫长, 每满万人一名本阵营元婴。</summary>
        public static void MortalCadre(int n, out int zhuji, out int jiedan, out int yuanying)
        {
            zhuji = n <= 0 ? 0 : Math.Max(1, (int)MathF.Round(n / (float)MortalTune.SquadSize));
            jiedan = n / MortalTune.CaptainPer; yuanying = n / MortalTune.MarshalPer;
        }

        /// <summary>
        /// 把挑中的兵(按 Group、Slot 的阵列顺序, 相邻的人进同一队)分成十人队, 每队配一名什长(从 leaders 里挑离本队最近的); captain 统领这一边。
        /// 队数 = MortalCadre 的筑基数(带队修士不够就少分几队、每队人多些)。返回新建的队。
        /// </summary>
        public List<MortalSquad> MortalOrganize(MortalArmy M, Func<MortalUnit, bool> pick, IList<Actor> leaders, Actor captain)
        {
            var men = new List<MortalUnit>(); foreach (var u in M.Units) if (pick(u)) men.Add(u);
            men.Sort((a, b) => a.Group != b.Group ? a.Group.CompareTo(b.Group) : a.Slot.CompareTo(b.Slot));
            var made = new List<MortalSquad>(); if (men.Count == 0) return made;
            MortalCadre(men.Count, out int ns, out _, out _); ns = Math.Max(1, Math.Min(ns, leaders.Count));
            var free = new List<Actor>(leaders);
            for (int k = 0; k < ns; k++)
            {
                var sq = new MortalSquad { Id = M.Squads.Count, Def = men[0].Def };
                for (int i = k * men.Count / ns; i < (k + 1) * men.Count / ns; i++) { sq.Men.Add(men[i]); men[i].Squad = sq; }
                var c = sq.Center; Actor best = null; float bd = 1e9f;
                foreach (var a in free) { float d = FlatDist(a.Pos, c); if (d < bd) { bd = d; best = a; } }
                if (best != null) { free.Remove(best); sq.Leader = best; }
                M.Squads.Add(sq); made.Add(sq);
            }
            if (captain != null) M.Captain[men[0].Def ? 1 : 0] = captain;
            return made;
        }

        /// <summary>什长阵亡后受挫的兵: 并入最近的、什长还活着的同侧队(同在墙头 / 同在地面), 换到那一队的阵位附近。</summary>
        void MortalJoinSquad(MortalArmy M, MortalUnit u)
        {
            MortalSquad best = null; float bd = 1e9f;
            foreach (var sq in M.Squads)
            {
                if (sq.Def != u.Def || sq.Broken || sq.Leader == null || sq.Leader.Dead || sq.Leader.Gone || sq.Alive == 0) continue;
                bool wall = false; foreach (var m in sq.Men) if (!m.A.Dead) { wall = m.Wall; break; }
                if (wall != u.Wall) continue;
                float d = FlatDist(sq.Center, u.A.Pos); if (d < bd) { bd = d; best = sq; }
            }
            if (u.Squad != null) u.Squad.Men.Remove(u);
            M.Joins++; u.Squad = best; if (best == null) { u.Post = u.A.Pos; return; }
            var c = best.Center; best.Men.Add(u);
            if (!u.Wall) u.Post = c + new Vec3(Rng.Range(-3f, 3f), 0, Rng.Range(-3f, 3f));
            else u.Post = new Vec3(MathUtil.Clamp(c.X + Rng.Range(-3f, 3f), u.X0, u.X1), u.A.Pos.Y, MathUtil.Clamp(c.Z, u.Z0, u.Z1));
        }

        /// <summary>
        /// 带队修士每帧: 什长阵亡 → 本队受挫后撤(RoutT 秒)再并入邻队; 什长活着 → 护队(AiState.Leader = 队里离重心最近的兵, 只打队伍 GuardR 米内或正在打自己的敌人),
        /// 并跟着本队(跟随锚点 AiState.Tether*, 见 MortalGuard / AiBrain.Tether.cs: 在本队 LeadR 米内作战, 随队推进)。百夫长跟着整边军队人最密的那一团(CaptainR)。修士本身仍走正常 AI。
        /// </summary>
        public void MortalLeadTick(MortalArmy M, float dt)
        {
            foreach (var sq in M.Squads)
            {
                var L = sq.Leader; if (L == null || sq.Broken) continue;
                if (L.Dead || L.Gone)
                {
                    sq.Broken = true;
                    foreach (var u in sq.Men) if (!u.A.Dead && !u.A.Gone && !u.Busy) { u.RoutT = MortalTune.RoutT * Rng.Range(.8f, 1.2f); u.FleeT = 0; }
                    continue;
                }
                if (L.Ai == null || L.IsPlayer) continue;
                if (sq.Alive == 0) { if (L.Ai.Leader != null && MortalOf(L.Ai.Leader) != null) L.Ai.Leader = null; L.Ai.TetherT = 0; continue; }
                MortalGuard(L, M.Anchor != null ? M.Anchor(sq) : (Vec3?)null, MortalTune.GuardR, MortalTune.LeadR, sq.Men, dt, M.Route);
            }
            for (int s = 0; s < 2; s++)
            {
                var C = M.Captain[s]; if (C == null || C.Dead || C.Gone || C.Ai == null) continue;
                MortalGuard(C, null, MortalTune.GuardR + 15, MortalTune.CaptainR, M.Units, dt, M.Route, s == 1);
            }
        }

        /// <summary>
        /// 带队修士护队、跟队(敌我同一套): 本队所在处 = 本队人最密的那一团的重心(MortalTune.ClusterR 米内; 关卡给了锚点就取锚点旁那一团; 队伍被打散、有人上了墙也不会落在半空的"平均位置")。
        /// AiState.Leader = 那一团里离重心最近的兵(只打它 guard 米内或正在打自己的敌人); AiState.Tether* = 跟随锚点(AiBrain.Tether.cs: 在本队 follow 米内作战, 随队推进 / 冲锋, 没敌人时回到队里)。
        /// side: 只算这一边的兵(null = 不限)。
        /// </summary>
        void MortalGuard(Actor L, Vec3? anchor, float guard, float follow, List<MortalUnit> men, float dt, Func<Vec3, Vec3, Vec3> route, bool? side = null)
        {
            var ai = L.Ai; float cr = MortalTune.ClusterR, cr2 = cr * cr; bool had = ai.TetherT > 0;
            bool Mine(MortalUnit u) => !u.A.Dead && !u.A.Gone && u.A.Team == L.Team && (side == null || u.Def == side.Value);
            // 取团: 关卡给了锚点 → 锚点旁的那个兵; 否则挑"ClusterR 米内人最多"的兵(上一帧的锚点附近 +1.5 人, 不来回跳); 人多时隔几个挑一个当候选
            MortalUnit seed = null; float best = -1;
            if (anchor.HasValue) { float bd = 1e9f; foreach (var u in men) if (Mine(u)) { float d = u.A.Pos.DistanceSq(anchor.Value); if (d < bd) { bd = d; seed = u; } } }
            else
            {
                int alive = 0; foreach (var u in men) if (Mine(u)) alive++;
                int step = Math.Max(1, alive / 40), k = 0;
                foreach (var u in men)
                {
                    if (!Mine(u) || (k++ % step) != 0) continue;
                    float sc = 0; foreach (var o in men) if (Mine(o) && FlatDist2(o.A.Pos, u.A.Pos) < cr2 && MathF.Abs(o.A.Pos.Y - u.A.Pos.Y) < 4f) sc++;
                    if (had && FlatDist2(u.A.Pos, ai.TetherC) < cr2) sc += 1.5f;
                    if (sc > best) { best = sc; seed = u; }
                }
            }
            if (seed == null) { ai.TetherT = 0; return; }
            Vec3 c = Vec3.Zero; int n = 0;
            foreach (var o in men) if (Mine(o) && FlatDist2(o.A.Pos, seed.A.Pos) < cr2 && MathF.Abs(o.A.Pos.Y - seed.A.Pos.Y) < 4f) { c += o.A.Pos; n++; }
            c /= Math.Max(1, n);
            MortalUnit near = seed; float nd = 1e9f;
            foreach (var o in men) if (Mine(o)) { float d = o.A.Pos.DistanceSq(c); if (d < nd) { nd = d; near = o; } }
            ai.Leader = near.A; ai.LeashR = guard;
            // 本队的水平速度(锚点逐帧的位移, 平滑; 换团 / 死人造成的跳变不算)
            var v = had && dt > 0 ? (c - ai.TetherC) / dt : Vec3.Zero; v.Y = 0;
            if (v.LengthSq > 15f * 15f) v = ai.TetherV;
            ai.TetherV = had ? Vec3.Lerp(ai.TetherV, v, 1 - MathF.Exp(-dt * 3f)) : Vec3.Zero;
            ai.TetherC = c; ai.TetherR = follow; ai.TetherT = .5f;
            ai.TetherGo = route != null && FlatDist2(L.Pos, c) > follow * follow ? route(L.Pos, c) : c;      // 出了圈: 隔着城墙就按凡人的路走(高过城墙的照直飞)
        }

        static float FlatDist2(Vec3 a, Vec3 b) { float dx = a.X - b.X, dz = a.Z - b.Z; return dx * dx + dz * dz; }

        // ================= 每帧 =================
        /// <summary>整支凡人军队走一帧(关卡每帧 Tick 里调用): 箭矢 → 每个兵(决策 + 出手 + 预写速度)。</summary>
        public void MortalStep(MortalArmy M, float dt)
        {
            M.Frame++;
            MortalLeadTick(M, dt);
            MortalShots(M, dt);
            int K = Math.Max(1, MortalTune.ThinkK);
            for (int i = 0; i < M.Units.Count; i++)
            {
                var u = M.Units[i];
                if (u.A.Dead) { if (u.A.MainArm != null || u.A.OffArm != null || u.A.SideArm != null) ArmDropAll(u.A); continue; }      // 倒下: 兵器掉在原地(Sim.MortalArms.cs)
                if (u.A.Gone) continue;
                MortalTick(M, u, dt, (M.Frame + u.A.Id) % K == 0);
            }
        }

        /// <summary>把"想走的方向 × 跑速"预写进 Vel: 下一帧 GxDrive 的零输入 MoveActor 按惯性 Vel ← Vel·(1−k) 正好收敛到它(只积分一次)。</summary>
        public void MortalDrive(Actor A, Vec3 mv, float dt)
        {
            A.Mv = mv;
            float spd = T.MISC.BASE_RUN * A.St.Spd; if (A.Stagger > 0) spd *= .3f;
            float k = 1 - MathF.Exp(-dt * (A.OnGround ? 10 : A.Fly ? 3.6f : 4)), inv = 1f / MathF.Max(.05f, 1 - k);
            A.Vel.X = mv.X * spd * inv; A.Vel.Z = mv.Z * spd * inv;
        }

        Vec3 MortalToward(MortalArmy M, Vec3 from, Vec3 to)
        {
            var g = M.Route != null ? M.Route(from, to) : to;
            var d = g - from; d.Y = 0; float l = d.Length; return l > .01f ? d / l : Vec3.Zero;
        }

        /// <summary>近战够得着(同一层面、没有隔着墙)。</summary>
        bool MortalReach(MortalArmy M, Actor A, Actor B) => MathF.Abs(B.Pos.Y - A.Pos.Y) < 3.2f && (M.Apart == null || !M.Apart(A.Pos, B.Pos));

        void MortalTick(MortalArmy M, MortalUnit u, float dt, bool think)
        {
            var s = u.S; var A = s.A; var R = s.Role;
            s.ActT += dt; s.Cd -= dt / GxTune.FireK * (M.Morale != null ? M.Morale(u) : 1f); s.MeleeCd -= dt; s.PickT -= dt;
            if (u.Busy) return;      // 推撞车 / 爬云梯: 关卡接管
            if (A.Stagger > 0) { MortalDrive(A, Vec3.Zero, dt); return; }
            // —— 什长阵亡: 散开后撤, 之后并入邻队 ——
            if (u.RoutT > 0)
            {
                u.RoutT -= dt; u.Why = 5; s.Act = GxAct.Idle; s.Tgt = null;
                if (u.RoutT <= 0) { MortalJoinSquad(M, u); return; }
                Vec3 goal = M.Rear != null ? M.Rear(u) : A.Pos; var rd = goal - A.Pos; rd.Y = 0; float rl = rd.Length;
                var rm = MortalKeepIn(M, u, rl > 1f ? MortalToward(M, A.Pos, goal) : Vec3.Zero);
                if (rm.LengthSq > .01f) A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(rm.X, rm.Z), 1 - MathF.Exp(-dt * 6));
                MortalDrive(A, rm, dt); return;
            }
            // —— 保命: 危险圈 → 散开 ——
            if (think && M.Danger != null && s.Act != GxAct.Jump && s.Act != GxAct.Charge && M.Danger(A, out var away)) { u.FleeT = MortalTune.FleeT; u.Away = away; }
            if (u.FleeT > 0)
            {
                u.FleeT -= dt; u.Why = 4; if (s.Act == GxAct.Aim || s.Act == GxAct.Wind) s.Act = GxAct.Idle;
                var fm = MortalKeepIn(M, u, u.Away);
                float fy = R == GuanxingPlan.Role.Shield && s.Guard > 0 ? MathUtil.LookYaw(-u.Away.X, -u.Away.Z) : MathUtil.LookYaw(fm.X, fm.Z);      // 盾兵面朝来处后撤
                A.Yaw = MathUtil.AngLerp(A.Yaw, fy, 1 - MathF.Exp(-dt * 8)); MortalDrive(A, fm, dt); return;
            }
            // —— 选对手(每半秒; 出手动作中不换人) ——
            if (s.Tgt != null && (s.Tgt.Dead || s.Tgt.Gone)) { s.Tgt = null; s.PickT = 0; if (s.Act == GxAct.Aim || s.Act == GxAct.Wind) s.Act = GxAct.Idle; }      // 对手倒了: 当帧就换下一个(人挤在一起, 不站着等半秒)
            if (s.PickT <= 0 && (s.Act == GxAct.Idle || s.Tgt == null)) { s.PickT = .5f; s.Tgt = MortalPick(M, u, out u.Why); }
            var H = s.Tgt;
            if (H == null)
            {   // 没有对手: 回岗位、按岗位朝向站定
                u.Why = 0; Vec3 mv0 = Vec3.Zero; float face0 = u.PostYaw;
                var hd0 = u.Post - A.Pos; hd0.Y = 0; if (hd0.Length > u.Near) { mv0 = MortalToward(M, A.Pos, u.Post) * u.Run; face0 = MathUtil.LookYaw(mv0.X, mv0.Z); }
                if (s.Act != GxAct.Jump) s.Act = GxAct.Idle;
                mv0 = MortalKeepIn(M, u, mv0);
                A.Yaw = MathUtil.AngLerp(A.Yaw, face0, 1 - MathF.Exp(-dt * 6)); MortalDrive(A, mv0, dt); return;
            }
            Vec3 to = H.Pos - A.Pos; float dxz = MathF.Sqrt(to.X * to.X + to.Z * to.Z), dy = H.Pos.Y - A.Pos.Y;
            Vec3 dir = dxz > .01f ? new Vec3(to.X / dxz, 0, to.Z / dxz) : new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw));
            bool reach = MortalReach(M, A, H), level = reach && MathF.Abs(dy) < 3.2f;
            Vec3 mv = Vec3.Zero; float face = MathUtil.LookYaw(to.X, to.Z);
            bool archer = ArmShoots(A), mounted = MortalMounted(M, u);      // 手里有能用的弓才放箭(弓断了改近战, Sim.MortalArms.cs)
            var arm = ArmMelee(A); bool spear = arm != null && arm.Kind == ArmKind.Spear;      // 近身用的兵器(手里的刀枪 / 弓手腰间的短刀; null = 拳脚)
            float dmgOf = ArmDmg(arm);

            if (s.Act == GxAct.Jump)
            {   // 纵跳刺击(修士低空悬停在头顶)
                if (!s.Struck && s.ActT > .4f && A.Chest.DistanceTo(H.Chest) < 2.7f) { s.Struck = true; MortalMelee(M, u, H, dmgOf, 2.9f); }
                if (A.OnGround && s.ActT > .2f) s.Act = GxAct.Idle;
                mv = dir * (dxz > 1 ? .8f : 0);
            }
            else if (R == GuanxingPlan.Role.Cavalry) mv = MortalCavalry(M, u, dt, dir, dxz, level, H);
            else if (s.Act == GxAct.Wind)
            {   // 近身出手前摇
                float wind = spear ? .45f : .35f;
                if (s.ActT >= wind)
                {
                    s.Act = GxAct.Idle; s.StrikeT = Time; s.MeleeCd = spear ? 1.6f : 1.4f;
                    MortalMelee(M, u, H, dmgOf, ArmHitReach(arm));
                }
            }
            else if (s.Act == GxAct.Aim)
            {   // 拉弓 .55 秒(床弩瞄 BallistaAim 秒, 准星慢慢跟)
                var want = H.Chest + H.Vel * (mounted ? .1f : .25f);
                s.Aim = mounted ? Vec3.Lerp(s.Aim, want, 1 - MathF.Exp(-dt * 2.5f)) : want;
                if (s.ActT >= (mounted ? GxTune.BallistaAim : .55f)) { MortalFire(M, s, mounted); s.Act = GxAct.Idle; s.ShotT = Time; s.Cd = (mounted ? GxTune.BallistaCd : GxTune.ArrowCd) * Rng.Range(.8f, 1.2f); }
            }
            else if (mounted)
            {   // 床弩: 不走动, 射程 85 米
                var eye = A.Chest + new Vec3(0, .4f, 0);
                if (s.Cd <= 0) { if (eye.DistanceTo(H.Chest) < 85 && GxLos(eye, H.Chest) && (M.Arc == null || M.Arc(u, H))) { s.Act = GxAct.Aim; s.ActT = 0; s.Aim = H.Chest; } else s.Cd = .6f; }
            }
            else
            {
                // —— 近身: 拔剑 / 挺枪 / 盾墙前压 ——
                float engage = archer ? 6 : u.Why == 1 ? MortalTune.ChargeMortal : A.OffArm != null || !spear ? MortalTune.HelpShield : MortalTune.HelpSpear;      // 刀(含盾碎了的盾兵、弓断了的弓手)按盾兵的距离围上去, 枪按枪
                bool homeOk = FlatDist(A.Pos, u.Post) < u.Leash;
                // 修士低空悬在头顶(高出 1.6~5.8 米、水平 3.4 米内, 中间没隔着墙/楼板) → 纵身扑刺; 墙头钉死的弓手不跳
                bool hover = (M.Apart == null || !M.Apart(A.Pos, H.Pos)) && dy > 1.6f && dy < 5.8f && dxz < 3.4f && !s.Fixed;
                if (hover && A.OnGround && s.MeleeCd <= 0)
                {
                    s.Act = GxAct.Jump; s.ActT = 0; s.Struck = false; A.OnGround = false; A.Vy = GxTune.JumpV; s.MeleeCd = 2.2f; Sfx("swish");
                }
                else if (level && dxz < engage && (homeOk || dxz < 3))
                {
                    float rch = ArmReach(arm);
                    if (dxz > rch) mv = (dxz > 8 ? MortalToward(M, A.Pos, H.Pos) : dir) * (spear ? .8f : 1f);
                    else if (s.MeleeCd <= 0) { s.Act = GxAct.Wind; s.ActT = 0; }
                }
                else
                {   // 够不着 / 离岗太远: 守住阵位(盾墙护着后面的弓手), 面朝对手
                    var hd = u.Post - A.Pos; hd.Y = 0; float hl = hd.Length; if (hl > u.Near) mv = MortalToward(M, A.Pos, u.Post) * u.Run;
                    if (hl < u.Near && dxz > 30) face = u.PostYaw;
                }
                // —— 放箭 ——
                if (archer && s.Act == GxAct.Idle && s.Cd <= 0 && mv.LengthSq < .01f)
                {
                    var eye = A.Chest + new Vec3(0, .4f, 0);
                    if (eye.DistanceTo(H.Chest) < GxTune.ArcherRange && GxLos(eye, H.Chest)) { s.Act = GxAct.Aim; s.ActT = 0; s.Aim = H.Chest; }
                    else { s.Cd = .6f; if (u.Why == 1 && !s.Fixed && homeOk) u.SeekT = 1.2f; }      // 看不见: 过会儿再看; 对手是凡人就往它那边走, 找射界
                }
                if (archer && u.SeekT > 0 && s.Act == GxAct.Idle && mv.LengthSq < .01f) { u.SeekT -= dt; if (dxz > 3) mv = MortalToward(M, A.Pos, H.Pos) * .8f; }
            }
            mv = MortalKeepIn(M, u, mv);
            mv = MortalSidestep(M, u, mv, dt);      // 顶着墙角 / 人堆走不动: 侧移让一步(Sim.Bodies.cs)
            if (R != GuanxingPlan.Role.Cavalry || s.Act != GxAct.Charge) A.Yaw = MathUtil.AngLerp(A.Yaw, mv.LengthSq > .01f && s.Act == GxAct.Idle && dxz > 8 ? MathUtil.LookYaw(mv.X, mv.Z) : face, 1 - MathF.Exp(-dt * 7));
            MortalDrive(A, mv, dt);
        }

        /// <summary>活动范围(墙顶): 要出界的分量清零; 再过一遍关卡的走位限制(M.Keep)。</summary>
        static Vec3 MortalKeepIn(MortalArmy M, MortalUnit u, Vec3 mv)
        {
            var p = u.A.Pos;
            if ((p.X <= u.X0 && mv.X < 0) || (p.X >= u.X1 && mv.X > 0)) mv.X = 0;
            if ((p.Z <= u.Z0 && mv.Z < 0) || (p.Z >= u.Z1 && mv.Z > 0)) mv.Z = 0;
            return M.Keep != null && mv.LengthSq > .0001f ? M.Keep(u, mv) : mv;
        }

        /// <summary>
        /// 选对手。① 感知范围内有敌方凡人(没隔着墙) → 只在凡人里挑(近战够不着的排后面, 但仍不去打修士);
        /// ② 没有 → 敌修: 正与己方修士缠斗的优先(距离 ×.5), 没被缠住的只在自卫距离内; 近战只挑够得着的(或低空悬在头顶的)。
        /// </summary>
        Actor MortalPick(MortalArmy M, MortalUnit u, out int why)
        {
            var A = u.A; Actor best = null; float bd = 1e9f, sense = MortalTune.Sense;
            bool mounted = MortalMounted(M, u); if (mounted && M.MountedSense > 0) sense = M.MountedSense;      // 操弩手: 望斗瞭望看得远, 只挑射界里的
            bool ranged = ArmShoots(A) || mounted;      // 有弓(或操着床弩)才按远射挑人; 弓断了按近战挑
            for (int i = 0; i < M.Units.Count; i++)
            {
                var e = M.Units[i]; if (e.Def == u.Def) continue; var B = e.A; if (B.Dead || B.Gone) continue;
                float d = B.Pos.DistanceTo(A.Pos); if (d > sense) continue;
                if (M.Apart != null && M.Apart(A.Pos, B.Pos)) continue;
                if (mounted && M.Arc != null && !M.Arc(u, B)) continue;
                if (!ranged && !MortalReach(M, A, B)) d += 60;
                if (B == u.S.Tgt) d *= .8f;
                if (d < bd) { bd = d; best = B; }
            }
            if (best != null) { why = 1; return best; }
            why = 0; float er2 = MortalTune.EngagedR * MortalTune.EngagedR;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Team == A.Team || B.Dead || B.Gone || B.Phantom || IsMortalSoldier(B)) continue;
                float d = B.Pos.DistanceTo(A.Pos); if (d > sense) continue;
                if (M.Apart != null && M.Apart(A.Pos, B.Pos)) continue;
                if (mounted && M.Arc != null && !M.Arc(u, B)) continue;
                var T2 = B.Target; bool engaged = T2 != null && !T2.Dead && T2.Team == A.Team && !IsMortalSoldier(T2) && T2.Chest.DistanceSq(B.Chest) < er2;
                if (!ranged)
                {
                    float dy = B.Pos.Y - A.Pos.Y; bool can = MortalReach(M, A, B) || (dy > 1.6f && dy < 5.8f);
                    if (!can || (!engaged && d > MortalTune.SelfDefMelee)) continue;
                }
                else if (!engaged && d > MortalTune.SelfDefR) continue;
                float sc = d * (engaged ? .5f : 1f); if (B == u.S.Tgt) sc *= .8f;
                if (sc < bd) { bd = sc; best = B; why = engaged ? 2 : 3; }
            }
            return best;
        }

        Vec3 MortalCavalry(MortalArmy M, MortalUnit u, float dt, Vec3 dir, float dxz, bool level, Actor H)
        {
            var s = u.S; var A = s.A; bool reachable = level && H.Pos.Y - A.Pos.Y < 3f;
            if (s.Act == GxAct.Charge)
            {
                s.ChargeT += dt;
                if (!s.ChargeHit && A.Chest.DistanceTo(H.Chest) < 2.1f + A.HbR)
                {
                    s.ChargeHit = true; s.StrikeT = Time;
                    var arm = ArmMelee(A); _armPlate = false;      // 冲撞用手里的骑枪(折了换马刀, 伤害随兵器; Sim.MortalArms.cs)
                    bool hit = MortalStrike(M, H, ArmDmg(arm), A, A.Chest, true, 1);
                    if (arm != null) ArmWear(A, arm, _armPlate ? arm.Def.WearPlate : arm.Def.WearHit, IsMortalSoldier(H));
                    if (hit) { H.Kb += s.ChargeDir * 11f; H.Stagger = MathF.Max(H.Stagger, .35f); }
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
                return MortalKeepIn(M, u, new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw)) * 1.5f);
            }
            if (reachable && dxz < 50 && dxz > 6 && s.Cd <= 0 && FlatDist(A.Pos, u.Post) < u.Leash + 20)
            {
                s.Act = GxAct.Charge; s.ActT = 0; s.ChargeT = 0; s.ChargeHit = false; s.ChargeDir = dir; A.Yaw = MathUtil.LookYaw(dir.X, dir.Z); Sfx("swish");
                return dir * GxTune.CavChargeK;
            }
            if (reachable && dxz <= 6) { A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(-dir.X, -dir.Z), 1 - MathF.Exp(-dt * 4)); return -dir * 1.6f; }      // 太近: 拨马拉开再冲
            var hd = u.Post - A.Pos; hd.Y = 0; float hl = hd.Length;
            var back = hl > 1.5f ? MortalToward(M, A.Pos, u.Post) : Vec3.Zero;
            A.Yaw = MathUtil.AngLerp(A.Yaw, hl > 1.5f ? MathUtil.LookYaw(back.X, back.Z) : MathUtil.LookYaw(dir.X, dir.Z), 1 - MathF.Exp(-dt * 3));
            return back;
        }

        // ================= 出手 / 箭矢 =================
        void MortalMelee(MortalArmy M, MortalUnit u, Actor H, float dmg, float reach)
        {
            if (MortalWeaponStrike(M, u, H, dmg)) return;      // 枪 / 刀按武器的体判定(Sim.WeaponShapes.cs); 纵跳刺击、关掉体判定时走下面的旧距离判定
            var A = u.A; if (H == null || H.Dead || H.Gone || H.Chest.DistanceTo(A.Chest) > reach + H.HbR) return;
            var arm = ArmMelee(A); _armPlate = false;
            bool hit = MortalStrike(M, H, dmg, A, A.Chest, true, 1);
            if (arm != null && (hit || _armPlate || H.ShieldUp)) ArmWear(A, arm, _armPlate ? arm.Def.WearPlate : arm.Def.WearHit, IsMortalSoldier(H));      // 砍中人 / 砍在盾或防御法宝上都掉耐久
            if (hit && !IsMortalSoldier(H) && !H.Dead)
            {   // 刀枪砍中修士: 打断(同一修士 StaggerGap 秒内只打断一次)
                if (!_mortalStagT.TryGetValue(H, out float t0) || Time - t0 > MortalTune.StaggerGap)
                { _mortalStagT[H] = Time; H.Stagger = MathF.Max(H.Stagger, MortalTune.MeleeStagger); M.Staggers++; }
            }
        }

        /// <summary>放一箭(bolt = 床弩矢: 直飞不坠、不散布, 伤 BallistaDmg, 命中击退)。</summary>
        void MortalFire(MortalArmy M, GxSoldier s, bool bolt = false)
        {
            var A = s.A; var fwd = new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw));
            var from = A.Chest + new Vec3(0, bolt ? 0 : .35f, 0) + fwd * (bolt ? 2f : .5f);
            float spd = bolt ? GxTune.BallistaSpeed : GxTune.ArrowSpeed; var tgt = s.Aim; float dist = from.DistanceTo(tgt);
            if (!bolt)
            {
                float sp = GxTune.ArrowSpread * dist / 30f;
                tgt += new Vec3(Rng.Range(-sp, sp), Rng.Range(-sp, sp) * .6f, Rng.Range(-sp, sp));
                tgt.Y += .5f * 3f * (dist / spd) * (dist / spd);      // 抬高补偿下坠
            }
            var v = (tgt - from).Normalized() * spd;
            M.Shots.Add(new GxShot { Kind = bolt ? 1 : 0, Pos = from, Vel = v, Dmg = bolt ? GxTune.BallistaDmg : GxTune.ArrowDmg, Src = A, Team = A.Team }); M.Arrows++;
            if (bolt) Sfx("shatter"); else if (s.Tgt != null && s.Tgt.IsPlayer) Sfx("swish");
            if (!bolt && A.MainArm != null && A.MainArm.Kind == ArmKind.Bow) ArmWear(A, A.MainArm, A.MainArm.Def.WearUse, !(s.Tgt != null && s.Tgt.IsPlayer));      // 弓按箭数掉耐久, 断了改拔短刀(Sim.MortalArms.cs)
        }

        /// <summary>箭: 与 GxShots 同一套飞行与命中(打对面阵营的第一个人; 撞墙/落地/3.5 秒消失), 另加关卡的挡箭(护城大阵)。</summary>
        void MortalShots(MortalArmy M, float dt)
        {
            var list = M.Shots;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var s = list[i]; s.Age += dt; if (s.Kind == 0) s.Vel.Y -= 3f * dt;
                var np = s.Pos + s.Vel * dt; bool kill = s.Age > 3.5f || np.Y < -1;
                if (!kill && M.Blocked != null && M.Blocked(np, s.Team)) kill = true;
                if (!kill && WeaponShapes.On) kill = MortalShotHit(M, s, np);      // 箭的体: 射在盾板上被挡, 从缝里 / 上方过去的照常命中(Sim.WeaponShapes.cs)
                else if (!kill)
                {
                    float mx = MathF.Min(s.Pos.X, np.X) - 2.5f, Mx = MathF.Max(s.Pos.X, np.X) + 2.5f, mz = MathF.Min(s.Pos.Z, np.Z) - 2.5f, Mz = MathF.Max(s.Pos.Z, np.Z) + 2.5f;
                    for (int j = 0; j < Actors.Count; j++)
                    {
                        var B = Actors[j]; if (B.Team == s.Team || B.Dead || B.Gone || B.Phantom) continue;
                        if (B.Pos.X < mx || B.Pos.X > Mx || B.Pos.Z < mz || B.Pos.Z > Mz) continue;
                        if (MathUtil.SegSegDist2(s.Pos, np, B.HbA, B.HbB) >= (B.HbR + .25f) * (B.HbR + .25f)) continue;
                        if (MortalStrike(M, B, s.Dmg, s.Src, s.Pos, true, 0) && s.Kind == 1) { B.Kb += s.Vel.Normalized() * 8f; B.Stagger = MathF.Max(B.Stagger, .3f); }      // 床弩矢: 击退
                        kill = true; break;
                    }
                }
                if (!kill && StructureAt(np, .02f) != null) { kill = true; if (s.Kind == 1) Burst(np, 0x9a8a70, 8, 5, .4f, .5f); }
                if (kill) { list.RemoveAt(i); continue; }
                s.Pos = np;
            }
        }

        /// <summary>
        /// 凡人一击(箭/刀/枪/马; 同 GxStrike): 修士举着防御法宝且朝向来处 → 挡下(扣法力); 凡人盾兵正面也挡(扣盾的耐久);
        /// 打修士走通用伤害结算的轻量版 HurtActorLight(禅定罩 / 护体罡气 / 蝉蜕衣等钩子照常生效, 不给受击无敌); 凡人对砍走 MortalHurt。
        /// </summary>
        /// <param name="shield">凡人盾兵怎么挡: 0 按正面锥(旧规则: 骑兵冲撞、纵跳) / 1 武器的体已碰到他的盾板(必挡, 不看锥) / 2 武器的体绕过了盾板(不挡)。</param>
        bool MortalStrike(MortalArmy M, Actor H, float dmg, Actor src, Vec3 from, bool blockable, int kind, int shield = 0)
        {
            if (H.Dead || H.Invuln > 0 || (H.IsPlayer && T.God) || H.MergeT > 0) return false;
            if (blockable && H.ShieldUp && src != null && GuardCovers(H, src) && H.Ling > dmg * .5f)
            {
                H.Ling -= dmg * .5f; Text((H.Chest + from) * .5f, "挡", "clash"); Burst(H.Chest, 0xdff4ff, 6, 5, .25f, .35f); Sfx("ting");
                M.OnHit?.Invoke(H, src, 2); return false;
            }
            bool hm = IsMortalSoldier(H), quiet = hm && (src == null || IsMortalSoldier(src));      // 凡人对砍: 不飘字
            if (blockable && hm && shield != 2) { dmg = MortalShieldBlock(H, dmg, from, quiet, shield == 0); if (dmg <= 1e-3f) return false; }
            if (hm) MortalHurt(H, dmg, from, quiet);
            else if (!HurtActorLight(H, dmg, from)) { M.OnHit?.Invoke(H, src, 2); return false; }      // 被禅定罩 / 罡气 / 蝉蜕衣等整下吃掉: 算挡下
            if (src != null && IsMortalSoldier(src)) { if (!hm) M.HitsOnCultivators++; if (H.Dead) M.Kills++; }
            M.OnHit?.Invoke(H, src, kind);
            return true;
        }

        /// <summary>凡人挨凡人的刀箭: 直接扣血(凡人没有护体真气), 倒下时不走 KillActor —— 几百人对砍, 每倒一个都顿帧/震屏/喊"又倒一个"不合适。</summary>
        void MortalHurt(Actor B, float dmg, Vec3 from, bool quiet)
        {
            B.QiHitT = Time; B.Hp -= dmg;
            if (!quiet) { Text(B.Chest, ((int)MathUtil.JsRound(MathF.Max(1, dmg))).ToString(), "dmg"); Burst(B.Chest, 0xff6060, 8, 5, .3f, .35f); }
            var d = B.Pos - from; d.Y = 0; if (d.LengthSq > 1e-4f) B.Kb += d.Normalized() * 2f;
            if (B.Hp <= 0) { B.Hp = 0; B.Dead = true; B.ShieldUp = false; Events.ActorKilled(B); }
        }

        /// <summary>
        /// 凡人盾兵正面挡(各关通用; 数值 MortalArms.Shield): 正面锥内只吃 BlockK, 挡下的那一击整个扣盾的耐久; 一击 ≥ BreakDmg 盾直接碎(漏一半过去);
        /// 耐久扣光盾碎(Sim.MortalArms.cs 的 ArmBreak)→ 成了只拿腰刀的步卒。挨打时在硬直 / 纵跳里不挡。
        /// </summary>
        float MortalShieldBlock(Actor B, float dmg, Vec3 from, bool quiet, bool cone = true)
        {
            var sh = B.OffArm; if (sh == null || sh.Broken || sh.Kind != ArmKind.Shield || B.Stagger > 0 || B.Dead) return dmg;
            var s = MortalOf(B)?.S; if (s != null && s.Act == GxAct.Jump) return dmg;
            var f = new Vec3(MathF.Sin(B.Yaw), 0, MathF.Cos(B.Yaw)); var d = from - B.Pos; d.Y = 0; float l = d.Length; if (cone && (l < .05f || f.Dot(d / l) < sh.Def.Cone)) return dmg;      // cone = false: 武器的体已碰到盾板(Sim.WeaponShapes.cs)
            _armPlate = true;
            var at = B.Chest + f * .45f;
            if (dmg >= sh.Def.BreakDmg) { B.Stagger = .8f; if (!quiet) { Text(B.Chest, "破盾", "crit"); Sfx("shatter"); } ArmBreak(B, sh, at, true); return dmg * .5f; }      // 一击破盾: 飘"破盾"(不再飘"盾碎")
            sh.Dur -= dmg; if (!quiet) { Text(B.Chest, "盾挡", "clash"); Sfx("ting"); }
            if (sh.Dur <= 0) { B.Stagger = .6f; ArmBreak(B, sh, at, quiet); }
            return dmg * sh.Def.BlockK;
        }
    }
}
