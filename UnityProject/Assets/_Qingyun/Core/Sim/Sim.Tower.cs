using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 试剑塔(可重复挑战的十二层擂台, 设计见 Docs/SETTINGS_试剑塔.md)。
    // 开战: StartFight("tower_N")(Sim.Flow.cs 首行钩子 → StartTowerFight); 主角门派由 TowerSect 决定(塔门选), 境界/功法层数按层固定。
    // 胜负: 每帧 UpdateTower(Sim.Step 钩子)。击败型层 = 敌人全灭(原有结算 → OnFightWon);
    //       存活/护法层 = 撑满时限(余敌隐去 → OnFightWon); 限时层 = 超时 → OnTowerFailed; 护法层 = 周牧倒下 → OnTowerFailed;
    //       塔主层 = 三相(剑 → 雾 → 风雨楼)换门派、第二相召雾傀; 塔主倒下即胜。主角战死照旧(GameMode.Dead)。
    // 离线模拟可把主角交给 AI(IsPlayer = false), 胜负一律以 TowerHero / TowerCleared / TowerFailed 判定。

    public enum TowerGoal { Defeat, Survive, Protect, TimeAttack, Boss }

    public sealed class TowerFloor
    {
        public int N; public string Name, Scene, Goal, Intro, Who; public TowerGoal Kind; public float Limit;
        /// <summary>主角在本层的境界 / 小境界 / 功法层数。</summary>
        public int PRealm, PStage, PGf;
        public string Title => "试剑塔 · 第" + Sim.TowerNum(N) + "层 · " + Name;
    }

    /// <summary>试剑塔数值(开发/离线调参用 public static)。下标 = 层数(0 不用)。</summary>
    public static class TowerTune
    {
        // 硬规矩: 同境界同小境界的修士白板属性(伤害/气血/法力/护体真气/速度)一律由 T.REALMS / T.STAGES 决定(Sim.CalcStats),
        // 塔里不许再乘任何气血/伤害/法力系数。难度只来自: 敌人境界与小境界、功法层数、人数与编成、AI 水平、场地、目标与时限。

        /// <summary>每层敌人的 AI 技能(各层主要敌人)。</summary>
        public static float[] Skill = { 0, .7f, .4f, .7f, .8f, .85f, .7f, .6f, .05f, .45f, .42f, .2f, .05f };
        /// <summary>逐层按主角门派加减的敌人 AI 技能: SectSkill[层][青云, 心灯, 雾都, 风雨]。
        /// 只改幻身的出手判断(躲闪/防御/出手时机), 不改任何属性。</summary>
        public static float[][] SectSkill =
        {
            new[] { 0f, 0f, 0f, 0f },
            new[] { .3f, -.02f, -.14f, -.02f }, // 1
            new[] { -.05f, -.35f, -.24f, -.1f }, // 2
            new[] { .3f, -.03f, -.13f, .01f }, // 3
            new[] { .12f, .18f, -.11f, -.1f }, // 4
            new[] { -.12f, -.28f, .04f, -.55f }, // 5
            new[] { .3f, .08f, -.19f, .3f },  // 6
            new[] { -.45f, .4f, .18f, -.45f }, // 7
            new[] { 0f, .36f, .62f, .03f },   // 8
            new[] { .11f, .2f, -.16f, .01f }, // 9
            new[] { -.09f, .03f, -.37f, -.08f }, // 10
            new[] { -.13f, -.15f, .8f, .6f }, // 11
            new[] { 0f, 0f, 0f, 0f },             // 12
        };
        /// <summary>存活层(百鸟)时限倍率, 按主角门派: 青云, 心灯, 雾都, 风雨(层目标文字里写明)。</summary>
        public static float[] SurviveK = { 1, 1, 70 / 45f, 1 };
        /// <summary>限时层时限倍率, 按主角门派(层目标文字里写明)。</summary>
        public static float[] TimeK = { 1, 1, 2f, 1 };
        public static float SkillOf(int n, string s) => MathUtil.Clamp(Skill[n] + (n >= 0 && n < SectSkill.Length ? SectSkill[n][SectIdx(s)] : 0), .05f, 1f);
        public static int SectIdx(string s) => s == "xindeng" ? 1 : s == "wudu" ? 2 : s == "fengyu" ? 3 : 0;
        /// <summary>塔主换相阈值(气血比例)。</summary>
        public static float BossPhase2 = .65f, BossPhase3 = .3f;
        /// <summary>每层敌人(主要敌人)的小境界 / 功法层数 / 人数(下标 = 层)。境界见各层布阵与层目标文字。
        /// 人数是设计编成(不随门派变, 不拿人数调难度): 5 层点灯人 3、6 层守城人 2、7 层劫道人 4(两人开场, 两人按 WardWaveT 陆续到)、8 层僧人 2、10 层邪修 4、11 层结丹邪修 3; 12 层塔主二相召雾傀 2。</summary>
        public static int[] FoeStage = { 0, 0, 1, 1, 1, 0, 0, 0, 0, 2, 0, 0, 0 };
        public static int[] FoeGf = { 0, 1, 2, 2, 2, 1, 2, 1, 1, 3, 1, 1, 1 };
        public static int[] FoeN = { 0, 1, 1, 1, 1, 3, 2, 4, 2, 1, 4, 3, 0 };
        /// <summary>塔主境界 / 小境界 / 各相功法层数(≥4 = 高级心法)。</summary>
        public static int BossRealm = 3, BossStage = 0, BossGf = 1;
        /// <summary>塔主二相召出的两具雾傀: 筑基后期, 雾都功法 2 层(原设计); 技能 = Skill[12] + PuppetSkillD。</summary>
        public static int PuppetStage = 0, PuppetGf = 1; public static float PuppetSkillD = 0f;
        /// <summary>按主角门派换的对手: 小境界 / 功法层数加减 SectStage[层][青云, 心灯, 雾都, 风雨] / SectGf(12 层加在塔主功法上)。
        /// 同一层不同门派面对的是不同修为的幻身(真实的小境界与功法, 不是属性系数); 小境界写进层目标的层要同步文字。</summary>
        public static int[][] SectStage = NewSectInt((1, 0, 1), (1, 1, 1), (4, 0, 1)), SectGf = NewSectInt((6, 0, 1), (7, 1, 1));
        static int[][] NewSectInt(params (int floor, int sect, int v)[] set) { var a = new int[13][]; for (int i = 0; i < a.Length; i++) a[i] = new int[4]; foreach (var s in set) a[s.floor][s.sect] = s.v; return a; }
        /// <summary>护法层周牧的小境界 / 功法层数(青云心法 + 锻体诀)。</summary>
        public static int WardStage = 3, WardGf = 4;
        /// <summary>护法层: 劫道人甲、乙开场, 丙、丁到场的时刻(秒)。</summary>
        public static float[] WardWaveT = { 20, 40 };      // 原设计(abbc6d6): 第 20 秒、第 40 秒
        /// <summary>雾城半径(米; 被破雾掌驱散前一直在)。</summary>
        public static float FortMistR = 10;
    }

    public partial class Sim
    {
        public const string TowerPrefix = "tower_", TowerTag = "tower";
        public const int TowerFloorCount = 12;
        static readonly string[] _cnNum = { "零", "一", "二", "三", "四", "五", "六", "七", "八", "九", "十", "十一", "十二" };
        public static string TowerNum(int n) => n >= 0 && n < _cnNum.Length ? _cnNum[n] : n.ToString();

        public static readonly TowerFloor[] TowerFloors =
        {
            null,
            new TowerFloor { N = 1, Name = "问剑", Scene = "duel", Kind = TowerGoal.Defeat, PRealm = 1, PStage = 1, PGf = 2, Who = "秦朗",
                Goal = "击败青云剑修秦朗", Intro = "青云秦朗。接得住，就上楼去。" },
            new TowerFloor { N = 2, Name = "灯焰", Scene = "duel", Kind = TowerGoal.Defeat, PRealm = 1, PStage = 1, PGf = 2, Who = "净远",
                Goal = "击败心灯庙净远", Intro = "贫僧净远。施主请。" },
            new TowerFloor { N = 3, Name = "雾锁", Scene = "dock", Kind = TowerGoal.Defeat, PRealm = 1, PStage = 1, PGf = 2, Who = "雾中客",
                Goal = "击败雾都修士", Intro = "来，到云里来。" },
            new TowerFloor { N = 4, Name = "幽冥", Scene = "duel", Kind = TowerGoal.Defeat, PRealm = 1, PStage = 1, PGf = 2, Who = "夜枭",
                Goal = "击败风雨楼刺客夜枭", Intro = "风雨楼，夜枭。" },
            new TowerFloor { N = 5, Name = "百鸟", Scene = "cloud", Kind = TowerGoal.Survive, Limit = 45, PRealm = 1, PStage = 2, PGf = 2, Who = "点灯人",
                Goal = "撑过 45 秒（雾都 70 秒），或击败三名点灯人", Intro = "灯点上了。看你躲得了多久。" },
            new TowerFloor { N = 6, Name = "雾城", Scene = "herb", Kind = TowerGoal.Defeat, PRealm = 2, PStage = 0, PGf = 2, Who = "守城人",
                Goal = "用五行掌诀驱散三团雾城，击败两名守城人", Intro = "雾不散，你们碰不着我们。" },
            new TowerFloor { N = 7, Name = "护法", Scene = "mountain_path", Kind = TowerGoal.Protect, Limit = 60, PRealm = 2, PStage = 0, PGf = 2, Who = "周牧",
                Goal = "护住冲关的周牧 60 秒，他倒下即失败（劫道人分三拨来）", Intro = "师兄，我冲关了，外头交给你。" },
            new TowerFloor { N = 8, Name = "双僧", Scene = "lingguang_temple", Kind = TowerGoal.Defeat, PRealm = 2, PStage = 3, PGf = 4, Who = "净慈",
                Goal = "击败两名结丹僧人净慈、净忍", Intro = "阿弥陀佛。施主的剑，怕是进不来。" },
            new TowerFloor { N = 9, Name = "首座", Scene = "plaza", Kind = TowerGoal.Defeat, PRealm = 2, PStage = 0, PGf = 3, Who = "沈孤鸿",
                Goal = "击败结丹后期的青云首座沈孤鸿", Intro = "沈孤鸿。出剑吧，不必留手。" },
            new TowerFloor { N = 10, Name = "限时", Scene = "mortal_town", Kind = TowerGoal.TimeAttack, Limit = 120, PRealm = 2, PStage = 0, PGf = 3, Who = "心声",
                Goal = "120 秒内击败全部四名筑基邪修（雾都 240 秒）", Intro = "废城里还藏着几个邪修。得快。" },
            new TowerFloor { N = 11, Name = "联手", Scene = "cloud", Kind = TowerGoal.Defeat, PRealm = 2, PStage = 2, PGf = 4, Who = "谢筠",
                Goal = "与同伴联手，击败三名结丹邪修", Intro = "这层我跟你上。三个结丹，一人一个半。" },
            new TowerFloor { N = 12, Name = "塔主", Scene = "gu_palace", Kind = TowerGoal.Boss, PRealm = 2, PStage = 2, PGf = 4, Who = "千面塔主",
                Goal = "以结丹后期之身击败元婴塔主（三相：剑、雾、风雨）", Intro = "十一层都过了？上来，让本座瞧瞧。" },
        };

        public static TowerFloor TowerFloorOf(string kind)
        {
            if (kind == null || !kind.StartsWith(TowerPrefix, StringComparison.Ordinal)) return null;
            return int.TryParse(kind.Substring(TowerPrefix.Length), out int n) && n >= 1 && n <= TowerFloorCount ? TowerFloors[n] : null;
        }

        // ================= 状态 =================
        /// <summary>塔门所选门派: qingyun / xindeng / wudu / fengyu。</summary>
        public string TowerSect = "qingyun";
        public TowerFloor TowerCur;
        public bool TowerOn => TowerCur != null && FightKind == TowerPrefix + TowerCur.N;
        public bool TowerCleared, TowerFailed; public string TowerFailText = ""; public float TowerClearT;
        public Action<string> OnTowerFailed;
        /// <summary>本层主角(离线模拟交给 AI 时 IsPlayer=false, 仍是它)、护法目标、塔主、同伴。</summary>
        public Actor TowerHero, TowerWard, TowerBoss, TowerAlly;
        /// <summary>塔主当前相: 1 佛门 / 2 雾都 / 3 风雨楼。</summary>
        public int TowerBossPhase;
        public readonly List<Actor> TowerFoes = new List<Actor>();
        sealed class TowerWave { public float T; public Action Spawn; public bool Done; }
        readonly List<TowerWave> _towerWaves = new List<TowerWave>();
        bool _towerStories, _towerWardLow; StoryLines _twS1, _twS2, _twS3;

        /// <summary>存活 / 护法 / 限时层: 剩余秒数(其余层 -1)。</summary>
        public float TowerLeft => TowerCur != null && TowerCur.Limit > 0 ? MathF.Max(0, TowerLimit(TowerCur) - FightT) : -1;
        /// <summary>本层时限(存活层按主角门派乘 TowerTune.SurviveK)。</summary>
        public float TowerLimit(TowerFloor F) => F.Kind == TowerGoal.Survive ? F.Limit * TowerTune.SurviveK[TowerTune.SectIdx(TowerSect)]
            : F.Kind == TowerGoal.TimeAttack ? F.Limit * TowerTune.TimeK[TowerTune.SectIdx(TowerSect)] : F.Limit;
        public bool TowerWavesPending { get { foreach (var w in _towerWaves) if (!w.Done) return true; return false; } }
        public int TowerFoesAlive { get { int n = 0; foreach (var a in Actors) if (a.Team == Team.Enemy && !a.Dead && !a.Gone && !a.Phantom) n++; return n; } }

        /// <summary>塔主各相功法层数(按主角门派的 SectGf[12] 加减)。</summary>
        int TowerBossGf => Math.Max(1, TowerTune.BossGf + TowerTune.SectGf[12][TowerTune.SectIdx(TowerSect)]);

        public static string TowerHeroName(string sect) => sect == "xindeng" ? "明心" : sect == "wudu" ? "魇生" : sect == "fengyu" ? "断弦" : "陈言";      // 塔中幻身另起名字(不与正道 / 邪道线重名)

        // ================= 开战 / 离开 =================
        /// <summary>StartFight 首行: kind 不是 tower_N 时退出试剑塔状态(换回陆沉、恢复台词)并返回 false。</summary>
        bool StartTowerFight(string kind)
        {
            var F = TowerFloorOf(kind);
            if (F == null) { if (TowerCur != null || _towerStories || (Player != null && Player.Tag == TowerTag)) ExitTower(); return false; }
            if (Hunt != null || _huntStories) ExitHunt();
            RestoreStories();      // 邪道线台词库
            FightKind = kind; Sandbox = false; Spar = false; TowerCur = F;
            RemoveEnemies(); LoadScene(F.Scene);      // 每次重建(建筑耐久复原)
            ResetEdgeThought(); SetupTownFight(false); Seal = null;
            EvilFailed = false; EvilFailText = ""; EvilTargets.Clear(); EvilLamp = null; PalaceBoss = null;
            TowerCleared = false; TowerFailed = false; TowerFailText = ""; TowerClearT = 0; TowerWard = TowerBoss = TowerAlly = null; TowerBossPhase = 0; _towerWardLow = false;
            TowerFoes.Clear(); _towerWaves.Clear();

            // —— 主角: 每层重建(门派模型/法宝池随门派走) ——
            var old = Player; if (old != null) RemoveActor(old);
            var P = CreatePlayer(TowerHeroName(TowerSect)); P.Tag = TowerTag; P.Input.CamPos = new Vec3(0, 3, 12);
            TowerSetupHero(P, TowerSect, F.PRealm, F.PStage, F.PGf);
            TowerHero = P; EnemyRealm = F.PRealm;
            SwapTowerStories(P.Name);

            var sc = new List<ScriptedBark>();
            Vec3 hp = TowerBuild(F, sc);      // 布阵, 返回主角站位

            ResetActor(P); P.Q = null; P.ShieldHeld = P.JadeHeld = P.QiHeld = false; Assist = true;
            P.Pos = hp; P.Vel = Vec3.Zero;
            if (AirOnly) { P.Fly = true; P.OnGround = false; } else { P.Fly = false; P.OnGround = true; }
            var foe = TowerFoes.Count > 0 ? TowerFoes[0] : null;
            float yaw = foe != null ? MathUtil.LookYaw(foe.Pos.X - hp.X, foe.Pos.Z - hp.Z) : MathF.PI;
            P.Yaw = yaw; P.Input.CamYaw = yaw + MathF.PI; P.Input.CamPitch = -.1f; UpdateBoxes(P);
            foreach (var a in TowerFoes) if (a.Ai != null) a.Yaw = MathUtil.LookYaw(hp.X - a.Pos.X, hp.Z - a.Pos.Z);

            Group = TowerAlly != null; HasFoes = true; EAlive = Count(Team.Enemy); EndT = 1.8f;
            Mode = GameMode.Fight; Ready = 2.2f; FightT = 0; BarkLast = -99; Script = sc;
            Events.Hint(F.Goal, 7);
            return true;
        }

        /// <summary>离开试剑塔: 恢复台词库; 主角换回陆沉(新建, 法宝由各入口重新配置)。不在塔里时无事。</summary>
        public void ExitTower()
        {
            if (_towerStories) { Story1 = _twS1; Story2 = _twS2; Story3 = _twS3; _towerStories = false; }
            TowerCur = null; TowerHero = TowerWard = TowerBoss = TowerAlly = null; TowerFoes.Clear(); _towerWaves.Clear();
            var P = Player; if (P == null || P.Tag != TowerTag) return;
            RemoveActor(P); var N = CreatePlayer(); N.Input.CamPos = new Vec3(0, 3, 12);
        }

        void SwapTowerStories(string hero)
        {
            if (!_towerStories) { _twS1 = Story1; _twS2 = Story2; _twS3 = Story3; _towerStories = true; }
            var s = new StoryLines();
            s.Barks["hurt"] = new List<DialogueLine> { new DialogueLine(hero, "幻身下手倒狠。"), new DialogueLine(hero, "还撑得住。") };
            s.Barks["win_minion"] = new List<DialogueLine> { new DialogueLine(hero, "一个。"), new DialogueLine(hero, "下一个。") };
            Story1 = s; Story2 = null; Story3 = null;
        }

        // ================= 配置 =================
        /// <summary>把一名修士整个换成某门派(功法层数 gf, 境界不变): 重建全部法宝(飞剑/剑气/控水珠/破雾/破雾掌/金刚杵)。</summary>
        public void TowerApplySect(Actor A, string sect, int gf, Loadout kit = null)
        {
            if (A.YudengOn) StopYudeng(A);
            A.YoumingSt = 0; A.YoumingT = 0; A.FyYoumingW = null; A.CtlW = null; A.MergeT = 0; A.BloodT = 0;
            Sects.Apply(A, sect, gf);
            if (kit != null) A.Loadout = kit;      // 法宝多样化: 非具名的塔中修士取门派模板(Sim.Kits.cs)
            if (!HasSenseArt(A)) A.Gongfa.Add(new GongfaLv("guanwei", Math.Max(1, gf - 1)));      // 邪道两派也会神识(G 开关、锁定)
            Weapons.RemoveAll(w => w.Owner == A);
            A.Swords.Clear(); A.Waves.Clear(); A.Orbs.Clear(); A.Beams.Clear(); A.Palms.Clear();
            var L = A.Loadout;
            for (int i = 0; i < Math.Min(T.SLOTS.Sword, L.Swords); i++) A.Swords.Add(NewWeapon(A, WeaponKind.Sword, i, WStyle.None));
            if (L.Wave) for (int i = 0; i < 2; i++) A.Waves.Add(NewWeapon(A, WeaponKind.Wave, i, WStyle.None));
            EnsurePools(A);
            ApplyRealm(A); A.Loadout.Mist = true;      // X 键: 调息 / 禅定 / 聚云 / 蛰伏, 四派都有(ApplyRealm 只认聚云的功法)
            if (A.Ai != null) { A.Ai.Monk = sect == "xindeng"; A.Ai.MistUse = true; }
        }

        void TowerSetupHero(Actor P, string sect, int realm, int stage, int gf)
        {
            P.Realm = realm; P.Stage = stage; TowerApplySect(P, sect, gf);
            P.Hp = P.MaxHp; P.Ling = P.MaxLing; P.Qi = P.MaxQi;
        }

        /// <summary>离线模拟: 主角交给 AI(skill 默认 .8), 门派技能照用。</summary>
        public void TowerProxyHero(float skill = .8f)
        {
            var P = TowerHero; if (P == null) return; var L = P.Loadout; bool evil = Sects.IsEvil(P.Sect);
            P.IsPlayer = false; P.Input = null;
            P.Ai = new AiState { Skill = skill, Sense = true, CanFly = T.REALMS[P.Realm].Fly, Want = 13, AtkMin = 1.3f, AtkMax = 2.6f, Aggr = 1, WaveP = .2f, DefP = .9f, MistUse = true,
                BeamP = L.Pofog > 0 || L.Nianhua ? (evil ? .9f : .4f) : 0, PalmP = L.Palm ? .35f : 0, YudengP = evil ? .5f : 0, Monk = P.Sect == "xindeng", WantFly = AirOnly };
            if (TowerWard != null) { P.Ai.Leader = TowerWard; P.Ai.LeashR = 18f; }      // 护法层: 玩家常识是守在周牧身边, 先打扑向他的人
        }

        /// <summary>按场景找一个能站的点(空战场景: 离云海 up 米)。</summary>
        Vec3 TowerSpot(float x, float z, float up = 0)
        {
            if (AirOnly) return new Vec3(x, MathF.Max(Env.TerrainH(x, z), -6) + (up > 0 ? up : 8), z);
            for (int r = 0; r <= 40; r += 2)
                for (int k = 0; k < (r == 0 ? 1 : 12); k++)
                {
                    float a = k * MathF.PI / 6, px = x + MathF.Cos(a) * r, pz = z + MathF.Sin(a) * r;
                    if (Env.Walkable(px, pz)) return new Vec3(px, FloorAt(px, pz) + up, pz);
                }
            return new Vec3(Env.SpawnX, FloorAt(Env.SpawnX, Env.SpawnZ) + up, Env.SpawnZ);
        }

        /// <summary>有名有姓、单挑的塔中修士(保持门派默认配置); 其余敌方修士(点灯人、守城人、劫道人、雾傀、各层群战的)按门派模板轮流取。</summary>
        public static readonly HashSet<string> TowerNamed = new HashSet<string> { "秦朗", "净远", "雾中客", "夜枭", "净慈", "净忍", "沈孤鸿", "千面塔主" };

        /// <summary>生一名塔中修士(幻身): 门派配置全套, 技能 skill; 气血/法力/护体真气就是本境界白板 + 功法。</summary>
        Actor TowerFoe(string sect, string name, int realm, int stage, int gf, float skill, Vec3 at, string kind = "fighter", string look = "", Team team = Team.Enemy)
        {
            var L = Sects.LoadoutOf(sect); bool evil = Sects.IsEvil(sect);
            var s = new ActorSpec
            {
                Kind = kind, Name = name, Team = team, Realm = realm, Stage = stage, Look = look, HbR = .46f, X = at.X, Y = at.Y, Z = at.Z, Loadout = L, Gongfa = Sects.GongfaOf(sect, gf), Evil = evil, Fly = AirOnly,
                Ai = new AiState { Skill = skill, Sense = true, CanFly = T.REALMS[realm].Fly, Want = 10 + skill * 4, AtkMin = 1.8f - skill * .6f, AtkMax = 3.4f - skill, Aggr = 1, WaveP = .18f,
                    DefP = MathUtil.Clamp(.5f + skill * .5f, 0, 1), MistUse = true, BeamP = L.Pofog > 0 || L.Nianhua ? (evil ? .9f : .4f) : 0, PalmP = L.Palm ? .35f : 0, Prefer = "player", YudengP = evil ? .5f : 0, WantFly = AirOnly },
            };
            var a = SpawnUnit(s);
            TowerApplySect(a, sect, gf, team == Team.Enemy && kind == "fighter" && !TowerNamed.Contains(name) ? KitFor(sect) : null); ResetActor(a);
            TowerFull(a);
            a.Pos = at; if (AirOnly) { a.Fly = true; a.OnGround = false; } else { a.Fly = false; a.OnGround = true; }
            UpdateBoxes(a);
            if (team == Team.Enemy) TowerFoes.Add(a);
            return a;
        }

        /// <summary>敌人满状态(气血/护体真气/法力都是本境界白板 + 功法, 不另乘系数)。</summary>
        static void TowerFull(Actor a) { a.Hp = a.MaxHp; a.Qi = a.MaxQi; a.Ling = a.MaxLing; }

        void TowerWaveAt(float t, Action spawn) => _towerWaves.Add(new TowerWave { T = t, Spawn = spawn });

        void TowerFortMist(Vec3 c, Actor owner)
        {
            Mist m = null; foreach (var x in Mists) if (!x.On) { m = x; break; }
            if (m == null) return;
            m.On = true; m.Live = true; m.Age = 1; m.C = c + new Vec3(0, 1.2f, 0); m.R = TowerTune.FortMistR; m.R2 = m.R * m.R; m.Life = m.Max = 9999;
            m.Owner = owner; m.Tier = owner.Realm; m.Team = owner.Team; m.Wd = true;
        }

        // ================= 各层布阵 =================
        Vec3 TowerBuild(TowerFloor F, List<ScriptedBark> sc)
        {
            float sk = TowerTune.SkillOf(F.N, TowerSect); string me = TowerHero.Name;
            int si = TowerTune.SectIdx(TowerSect);
            int st = Math.Clamp(TowerTune.FoeStage[F.N] + TowerTune.SectStage[F.N][si], 0, 3), gf = Math.Max(1, TowerTune.FoeGf[F.N] + TowerTune.SectGf[F.N][si]), cnt = TowerTune.FoeN[F.N];
            sc.Add(new ScriptedBark { T = .3f, Who = F.Who, Text = F.Intro });
            switch (F.N)
            {
                case 1:
                    TowerFoe("qingyun", "秦朗", 1, st, gf, sk, TowerSpot(0, -12));
                    return TowerSpot(0, 14);
                case 2:
                    TowerFoe("xindeng", "净远", 1, st, gf, sk, TowerSpot(0, -12));
                    sc.Add(new ScriptedBark { T = 3.6f, Who = me, Text = "那根杵挨上就动不了。也别让他贴身。" });
                    return TowerSpot(0, 14);
                case 3:
                    TowerFoe("wudu", "雾中客", 1, st, gf, sk, TowerSpot(0, -10));
                    return TowerSpot(0, 16);
                case 4:
                    {
                        var a = TowerFoe("fengyu", "夜枭", 1, st, gf, sk, TowerSpot(0, -12));
                        a.Ai.YudengP = 0; a.FyAiYoumingT = .2f;      // 只用幽冥刺与飘摇: 一对一的刺客
                        sc.Add(new ScriptedBark { T = 3.6f, Who = me, Text = "黑气一凝就是在蓄刺，往旁边躲。" });
                        return TowerSpot(0, 14);
                    }
                case 5:
                    {
                        string[] names = { "点灯人·甲", "点灯人·乙", "点灯人·丙", "点灯人·丁" };
                        for (int i = 0; i < Math.Min(cnt, names.Length); i++)
                        {
                            var a = TowerFoe("wudu", names[i], 1, st, gf, sk, TowerSpot(10 + (i - 1) * 14, -24 - (i % 2) * 6, 12 + i * 2));
                            a.Ai.YudengP = 1; a.Ai.Want = 24; a.Ai.AtkMin = 3.4f; a.Ai.AtkMax = 5f; a.Ai.BeamP = .3f; a.Ai.PalmP = 0; a.Ai.Aggr = .7f; a.FyAiYudengT = .2f * i;      // 点灯人远远吊着, 主要靠鸟妖缠人
                        }
                        sc.Add(new ScriptedBark { T = 3.6f, Who = me, Text = "鸟是幻出来的。斩碎了，他们得重新点灯。" });
                        return TowerSpot(10, 8, 10);
                    }
                case 6:
                    {
                        var a = TowerFoe("wudu", "守城人·左", 1, st, gf, sk, TowerSpot(-8, -8));
                        var b = TowerFoe("wudu", "守城人·右", 1, st, gf, sk, TowerSpot(8, -8));
                        foreach (var x in TowerFoes) { x.Ai.Want = 8; x.Ai.YudengP = 0; }
                        TowerFortMist(a.Pos, a); TowerFortMist(b.Pos, b); TowerFortMist(TowerSpot(0, -18), a);
                        return TowerSpot(0, 17);
                    }
                case 7:
                    {
                        var j = Vec3.Zero; var jp = TowerSpot(j.X, j.Z);
                        var w = SpawnUnit(new ActorSpec
                        {
                            Kind = "junior", Name = "周牧", Look = "junior", Team = Team.Player, Realm = 1, Stage = TowerTune.WardStage, HbR = .4f, X = jp.X, Y = jp.Y, Z = jp.Z,
                            Loadout = new Loadout { Swords = 0, Guard = true, Jade = true, Wave = false, Blink = false, Mist = false, Qi = false, Palm = false, Pofog = 0 },
                            Ai = new AiState { Skill = .55f, Sense = true, CanFly = false, Want = 6, AtkMin = 3, AtkMax = 4, Aggr = .5f, WaveP = 0, DefP = 1, Cover = true },
                        });
                        w.Sect = "qingyun"; w.Fly = false; w.OnGround = true;
                        if (TowerTune.WardGf > 0) { w.Gongfa.Add(new GongfaLv("qingyun", TowerTune.WardGf)); w.Gongfa.Add(new GongfaLv("duanti", TowerTune.WardGf)); CalcStats(w); }
                        TowerFull(w); TowerWard = w;      // 筑基白板气血(+ 青云心法 / 锻体诀)
                        // 三拨来敌(原设计): 甲、乙开场, 丙(风雨楼)第 WardWaveT[0] 秒、丁(高一个小境界)第 WardWaveT[1] 秒到
                        TowerFoe("wudu", "劫道人·甲", 1, st, gf, sk, TowerSpot(jp.X - 26, jp.Z - 22)).Ai.Prefer = "junior";
                        TowerFoe("wudu", "劫道人·乙", 1, st, gf, sk, TowerSpot(jp.X + 24, jp.Z - 26));
                        foreach (var x in TowerFoes) x.Ai.YudengP = .3f;
                        TowerWaveAt(TowerTune.WardWaveT[0], () =>
                        {
                            var c = TowerFoe("fengyu", "劫道人·丙", 1, st, gf, sk, TowerSpot(jp.X + 30, jp.Z + 20)); c.Ai.Prefer = "junior"; c.Ai.YudengP = .3f;
                            Bark("周牧", "又来了……师兄！", true);
                        });
                        TowerWaveAt(TowerTune.WardWaveT[1], () =>
                        {
                            var c = TowerFoe("wudu", "劫道人·丁", 1, Math.Min(3, st + 1), gf, MathF.Min(1, sk + .05f), TowerSpot(jp.X - 30, jp.Z + 18)); c.Ai.Prefer = "junior"; c.Ai.YudengP = .3f;
                            Bark(me, "最后一拨——守住！", true);
                        });
                        return TowerSpot(jp.X + 2, jp.Z + 5);
                    }
                case 8:
                    {
                        // 站在前院(离大殿心灯 50 米开外, 不吃心灯灵光; 灯下的僧人几乎打不死)
                        var a = TowerFoe("xindeng", "净慈", 2, st, gf, sk, TowerSpot(-4, 38));
                        var b = TowerFoe("xindeng", "净忍", 2, st, gf, sk, TowerSpot(4, 38));
                        a.Ai.Cover = b.Ai.Cover = true;
                        sc.Add(new ScriptedBark { T = 3.4f, Who = "净忍", Text = "师兄撑罩，贫僧出手。" });
                        sc.Add(new ScriptedBark { T = 6.4f, Who = me, Text = "那罩子只护六步，把两人拉开打。" });
                        return TowerSpot(0, 64);
                    }
                case 9:
                    {
                        var a = TowerFoe("qingyun", "沈孤鸿", 2, st, 3, sk, TowerSpot(0, -12));
                        for (int i = 0; i < a.Gongfa.Count; i++) if (a.Gongfa[i].Id == "qingyun") a.Gongfa[i] = new GongfaLv("qingyun", gf);      // 青云心法(≥4 高级: 合剑齐射)
                        CalcStats(a); a.Loadout.Mist = true; TowerFull(a);
                        a.Ai.WaveP = .25f; a.Ai.Aggr = 1.1f;
                        return TowerSpot(0, 8);
                    }
                case 10:
                    {
                        var c = TowerSpot(Env.SpawnX, Env.SpawnZ);
                        (string sect, string name, float dx, float dz)[] r = { ("wudu", "血池余孽", -14, -22), ("fengyu", "夜行客", 16, -26), ("xiuluo", "擂台客", -24, -44), ("fengyu", "断魂刺", 22, -48) };
                        for (int i = 0; i < r.Length; i++) { var x = r[i]; var a = TowerFoe(x.sect, x.name, 1, st, gf, sk, TowerSpot(c.X + x.dx, c.Z + x.dz)); a.Ai.YudengP = .3f; }
                        return c;
                    }
                case 11:
                    {
                        bool evilHero = Sects.IsEvil(TowerSect);
                        var al = evilHero
                            ? TowerFoe("wudu", "绛衣", 2, 1, 3, .82f, TowerSpot(14, 7, 10), "xueying", "xueying", Team.Player)
                            : TowerFoe("qingyun", "谢筠", 2, 1, 3, .85f, TowerSpot(14, 7, 10), "lin", "lin", Team.Player);
                        al.Ai.Prefer = null; al.Ai.Cover = true; TowerAlly = al;
                        if (evilHero) sc[0] = new ScriptedBark { T = .3f, Who = "绛衣", Text = "楼里派我来的。三个结丹，一人一个半，别拖我后腿。" };
                        (string sect, string name, float x, float z, float up)[] r = { ("wudu", "黑水客", 2, -26, 14), ("fengyu", "无影", 14, -30, 16), ("wudu", "鬼灯客", 24, -24, 12) };
                        for (int i = 0; i < r.Length; i++) TowerFoe(r[i].sect, r[i].name, 2, st, gf, sk, TowerSpot(r[i].x, r[i].z, r[i].up));
                        return TowerSpot(9, 8, 10);
                    }
                case 12:
                    {
                        var bp = TowerSpot(0, 6);
                        var B = TowerFoe("qingyun", "千面塔主", TowerTune.BossRealm, TowerTune.BossStage, TowerBossGf, sk, bp, "tower_boss", "yanwu");      // 一相青云剑
                        CalcStats(B); TowerFull(B);
                        B.Ai.Want = 9; B.Ai.Aggr = 1.1f; TowerBoss = B; TowerBossPhase = 1;
                        sc.Add(new ScriptedBark { T = 4f, Who = "千面塔主", Text = "先接本座的剑。" });
                        return TowerSpot(0, 44);
                    }
            }
            return TowerSpot(0, 10);
        }

        // ================= 每帧 =================
        void UpdateTower(float dt)
        {
            if (!TowerOn || Mode != GameMode.Fight || Ready > 0 || TowerCleared || TowerFailed) return;
            var H = TowerHero; if (H == null || H.Dead) return;
            var F = TowerCur; float t = FightT;
            foreach (var w in _towerWaves) if (!w.Done && t >= w.T) { w.Done = true; w.Spawn(); EAlive = TowerFoesAlive; }
            bool pending = TowerWavesPending;
            if (pending) EndT = MathF.Max(EndT, 99f);      // 下一拨还没到: 别让原有的全灭结算抢先

            if (F.Kind == TowerGoal.Protect && TowerWard != null)
            {
                var W = TowerWard;
                if (W.Dead) { TowerFail("周牧倒下，护法失败。"); return; }
                W.RootT = MathF.Max(W.RootT, .25f); W.Fly = false;      // 冲关中: 寸步不移
                if (!_towerWardLow && W.Hp < W.MaxHp * .35f) { _towerWardLow = true; Bark("周牧", "师兄……我快撑不住了！", true); }
            }
            if (F.Kind == TowerGoal.Boss) TowerBossTick();

            int alive = TowerFoesAlive;
            if (F.Kind == TowerGoal.Boss && TowerBoss != null && TowerBoss.Dead) { TowerWin("……倒了。"); return; }
            if (alive == 0 && !pending) { TowerWin(null); return; }
            if ((F.Kind == TowerGoal.Survive || F.Kind == TowerGoal.Protect) && t >= TowerLimit(F)) { TowerWin(F.Kind == TowerGoal.Protect ? "成了，周牧出关了。" : "撑过去了。"); return; }
            if (F.Kind == TowerGoal.TimeAttack && t >= TowerLimit(F)) { TowerFail("时限已到，还剩 " + alive + " 名邪修。"); return; }
        }

        void TowerWin(string bark)
        {
            TowerCleared = true; TowerClearT = FightT;
            foreach (var X in Actors) if (X.Team == Team.Enemy && !X.Dead && !X.Gone) GoneActor(X);      // 余下的幻身散去
            foreach (var m in Mists) if (m.On && m.Life > 1) m.Life = 1;
            if (bark != null) Bark(TowerHero != null ? TowerHero.Name : "心声", bark, true);
            EndT = MathF.Min(EndT, 1.6f); Sfx("cue");
        }

        void TowerFail(string text)
        {
            if (TowerFailed) return;
            TowerFailed = true; TowerFailText = text; Mode = GameMode.Wait;
            OnTowerFailed?.Invoke(text);
        }

        void TowerBossTick()
        {
            var B = TowerBoss; if (B == null || B.Dead) return;
            float k = B.Hp / MathF.Max(1, B.MaxHp);
            if (TowerBossPhase == 1 && k <= TowerTune.BossPhase2)
            {
                TowerBossShift(B, 2, "wudu", "剑不顶用？那换雾。");
                // 二相: 控水珠 + 破雾 + 一团血雾开场; 不再聚云、不汲血、不点羽灯(元婴的雾里回血、元婴鸟妖都太硬), 雾傀才是这一相的看点
                B.MistCd = 0; CastMist(B, null); B.MistCd = 99f; B.Ai.MistUse = false; B.Ai.YudengP = 0; B.Loadout.Blood = false; B.Loadout.Yudeng = false;
                float sk = MathUtil.Clamp(TowerTune.SkillOf(12, TowerSect) + TowerTune.PuppetSkillD, .05f, 1f);
                for (int i = 0; i < 2; i++)
                {
                    var a = TowerFoe("wudu", i == 0 ? "雾傀·左" : "雾傀·右", 1, TowerTune.PuppetStage, TowerTune.PuppetGf, sk, TowerSpot(B.Pos.X + (i == 0 ? -10 : 10), B.Pos.Z - 4));
                    a.Ai.YudengP = 0; Burst(a.Chest, 0xa070d0, 24, 6, .7f, .6f);
                }
                Events.Hint("雾傀在云里减伤回血，用五行掌诀打散", 6);
            }
            else if (TowerBossPhase == 2 && k <= TowerTune.BossPhase3)
            {
                TowerBossShift(B, 3, "fengyu", "有点本事。来，尝尝风雨楼的刺。");
                B.FyAiYoumingT = .3f; B.Ai.YudengP = 0; B.Ai.Aggr = 1.25f; B.Loadout.Blood = false; B.Loadout.Yudeng = false;
                Events.Hint("塔主蓄幽冥刺时横移躲开，趁冷却强攻", 6);
            }
        }

        void TowerBossShift(Actor B, int phase, string sect, string line)
        {
            float k = B.Hp / MathF.Max(1, B.MaxHp);
            TowerApplySect(B, sect, TowerBossGf); CalcStats(B); TowerFull(B);      // 换相 = 换一身功法, 气血上限随功法(听雨诀减半等), 比例不变
            B.Hp = B.MaxHp * k; B.Invuln = 1.2f; B.Stagger = 0;
            TowerBossPhase = phase;
            Bark(B.Name, line, true); Sfx("cue"); DoShake(.45f);
            Burst(B.Chest, sect == "wudu" ? 0xa070d0 : 0xb02a30, 50, 10, 1f, .9f); Text(B.Chest, phase == 2 ? "二相 · 雾" : "三相 · 风雨", "stun");
        }
    }
}
