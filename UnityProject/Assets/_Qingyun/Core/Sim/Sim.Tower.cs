using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 试剑塔(可重复挑战的十二层擂台, 设计见 Docs/SETTINGS_试剑塔.md)。
    // 开战: StartFight("tower_N")(Sim.Flow.cs 首行钩子 → StartTowerFight); 主角门派由 TowerSect 决定(塔门选), 境界/功法层数按层固定。
    // 胜负: 每帧 UpdateTower(Sim.Step 钩子)。击败型层 = 敌人全灭(原有结算 → OnFightWon);
    //       存活/护法层 = 撑满时限(余敌隐去 → OnFightWon); 限时层 = 超时 → OnTowerFailed; 护法层 = 沈砚倒下 → OnTowerFailed;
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
        /// <summary>每层敌人气血倍率(塔主层另见 BossHp)。</summary>
        public static float[] FoeHpK = { 1, .85f, .75f, 1, .65f, 1, .35f, .5f, .7f, 1, .85f, 1, 1 };
        /// <summary>每层主要敌人的 AI 技能(离线模拟替身 AI 技能 .8 时, 胜率由约 90% 逐层降到约 50%; 见 SETTINGS_试剑塔.md)。</summary>
        public static float[] Skill = { 0, .7f, .4f, .7f, .8f, .85f, .35f, .4f, .58f, .85f, .42f, .76f, .2f };
        /// <summary>塔主(元婴)气血上限 / 换相阈值。</summary>
        public static float BossHp = 200, BossPhase2 = .65f, BossPhase3 = .3f;
        /// <summary>按主角门派再乘的敌人气血(全层通用; 逐层的门派差见 SectHpK / HeroHpK)。</summary>
        public static float SectQingyun = 1, SectXindeng = 1, SectWudu = 1, SectFengyu = 1;
        public static float SectK(string s) => s == "xindeng" ? SectXindeng : s == "wudu" ? SectWudu : s == "fengyu" ? SectFengyu : SectQingyun;
        /// <summary>逐层按主角门派再乘的敌人气血: SectHpK[层][青云, 心灯, 雾都, 风雨]。各门派克制关系逐层不同(无头模拟定, 见 SETTINGS_试剑塔.md)。</summary>
        public static float[][] SectHpK =
        {
            new[] { 1f, 1f, 1f, 1f },
            new[] { 2f, 1.89f, .6f, 1.13f },      // 1 问剑
            new[] { 1.26f, 1.42f, .68f, .89f },   // 2 灯焰
            new[] { 1.34f, .72f, .59f, 1.44f },   // 3 雾锁
            new[] { 1.25f, 1.93f, .5f, .52f },    // 4 幽冥
            new[] { 1.7f, 1f, 1f, 1f },           // 5 百鸟(存活层, 主要看 HeroHpK)
            new[] { 1.01f, 1.06f, .5f, .5f },     // 6 雾城
            new[] { 1f, 1f, 1f, .69f },           // 7 护法(主要看 HeroHpK)
            new[] { 1.2f, 1.79f, 1.19f, 1.32f },  // 8 双僧
            new[] { 2f, 1.06f, .7f, .74f },       // 9 首座
            new[] { .5f, 1.91f, .55f, .98f },     // 10 限时
            new[] { 1.01f, 1.15f, .61f, .5f },    // 11 联手
            new[] { .83f, 1.45f, .5f, .5f },      // 12 塔主(乘在 BossHp 上, 雾傀同乘)
        };
        public static int SectIdx(string s) => s == "xindeng" ? 1 : s == "wudu" ? 2 : s == "fengyu" ? 3 : 0;
        /// <summary>第 n 层、主角门派 s 时敌人气血的总倍率(门派总系数 × 逐层门派系数)。</summary>
        public static float SectK(int n, string s) => SectK(s) * (n >= 0 && n < SectHpK.Length ? SectHpK[n][SectIdx(s)] : 1);
        /// <summary>逐层按门派乘的主角气血: HeroHpK[层][青云, 心灯, 雾都, 风雨]。存活/护法层胜负看主角撑不撑得住, 用它调门派差。</summary>
        public static float[][] HeroHpK =
        {
            new[] { 1f, 1f, 1f, 1f },
            new[] { .9f, 1f, 1f, 1f },            // 1
            new[] { 1f, 1f, 1f, 1f },             // 2
            new[] { 1f, 1f, 1f, 1f },             // 3
            new[] { 1f, 1f, 1.09f, 1f },          // 4
            new[] { .5f, .56f, .79f, 1.7f },      // 5 百鸟: 撑 45 秒, 风雨楼最吃亏
            new[] { 1f, 1f, 1.67f, 1.42f },       // 6 雾城: 邪道两派打雾城吃亏
            new[] { 1.13f, .76f, .72f, 2f },      // 7 护法: 风雨楼不擅守人
            new[] { 1f, 1f, 1f, 1f },             // 8
            new[] { .74f, 1f, 1f, 1f },           // 9 首座: 青云对青云太顺
            new[] { 1f, 1f, 1f, 1f },             // 10
            new[] { 1f, 1f, 1f, 1f },             // 11
            new[] { 1f, 1f, 1.18f, 1.21f },       // 12
        };
        public static float HeroK(int n, string s) => n >= 0 && n < HeroHpK.Length ? HeroHpK[n][SectIdx(s)] : 1;
        /// <summary>每层敌人护体真气倍率: 结丹同境界"输出追不上回复"(BALANCE_REPORT 5.3), 塔中幻身的护体真气打折, 才分得出胜负。</summary>
        public static float[] FoeQiK = { 1, 1, 1, 1, 1, 1, 1, 1, .25f, .3f, 1, .35f, .22f };
        /// <summary>每层敌人法力倍率(法力少 → 格挡/化真气少, 结丹幻身才打得穿)。</summary>
        public static float[] FoeLingK = { 1, 1, 1, 1, 1, 1, 1, 1, .4f, .55f, 1, .6f, .45f };
        /// <summary>限时层四名邪修的小境界 / 功法层数; 塔主各相功法层数(≥4 = 高级心法)。</summary>
        public static int TimeFoeStage = 0, TimeFoeGf = 1, BossGf = 3;
        /// <summary>护法层沈砚气血 / 雾城半径(米; 被破雾掌驱散前一直在)。</summary>
        public static float WardHp = 300, FortMistR = 10;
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
                Goal = "击败青云剑修秦朗", Intro = "试剑塔第一层，青云秦朗。剑来——接得住，便上楼。" },
            new TowerFloor { N = 2, Name = "灯焰", Scene = "duel", Kind = TowerGoal.Defeat, PRealm = 1, PStage = 1, PGf = 2, Who = "了尘",
                Goal = "击败心灯庙了尘（金刚杵命中会定身，贴身拈花指会夺法力）", Intro = "贫僧了尘。金刚杵一中，施主便走不动了。" },
            new TowerFloor { N = 3, Name = "雾锁", Scene = "dock", Kind = TowerGoal.Defeat, PRealm = 1, PStage = 1, PGf = 2, Who = "雾中客",
                Goal = "击败雾都修士（破雾掌可驱散他的云团）", Intro = "进了我的云，你就看不清我；我在云里，回血回法。" },
            new TowerFloor { N = 4, Name = "幽冥", Scene = "duel", Kind = TowerGoal.Defeat, PRealm = 1, PStage = 1, PGf = 2, Who = "夜枭",
                Goal = "击败风雨楼刺客：见他蓄力就横移躲开幽冥刺，趁冷却反击", Intro = "幽冥刺蓄满只要一息。躲得开，你便赢了一半。" },
            new TowerFloor { N = 5, Name = "百鸟", Scene = "cloud", Kind = TowerGoal.Survive, Limit = 45, PRealm = 1, PStage = 2, PGf = 2, Who = "点灯人",
                Goal = "撑过 45 秒，或击败三名点灯人（鸟妖打散后点灯人要冷却 10 秒）", Intro = "三盏羽灯，百鸟随身。撑过四十五息，或先灭了点灯人。" },
            new TowerFloor { N = 6, Name = "雾城", Scene = "herb", Kind = TowerGoal.Defeat, PRealm = 1, PStage = 2, PGf = 2, Who = "守城人",
                Goal = "用破雾掌驱散三团雾城，击败两名守城人（雾中他们减伤、回血、隐身）", Intro = "这座雾城不散，你就别想伤到我们。" },
            new TowerFloor { N = 7, Name = "护法", Scene = "mountain_path", Kind = TowerGoal.Protect, Limit = 60, PRealm = 1, PStage = 2, PGf = 2, Who = "沈砚",
                Goal = "守护冲关的沈砚 60 秒（沈砚倒下即失败），三拨来敌", Intro = "师兄，我要冲关了……这一分钟，替我护法！" },
            new TowerFloor { N = 8, Name = "双僧", Scene = "lingguang_temple", Kind = TowerGoal.Defeat, PRealm = 2, PStage = 0, PGf = 3, Who = "了空",
                Goal = "击败两名结丹僧人（禅定金罩先吸伤害：等罩破，或把二人拉开）", Intro = "两盏灯，一座罩。施主的剑，进得来么？" },
            new TowerFloor { N = 9, Name = "首座", Scene = "plaza", Kind = TowerGoal.Defeat, PRealm = 2, PStage = 0, PGf = 3, Who = "沈孤鸿",
                Goal = "击败结丹后期的青云首座（高级心法：以身合剑时三剑齐出）", Intro = "青云首座沈孤鸿。合剑之时，三剑齐出——看好了。" },
            new TowerFloor { N = 10, Name = "限时", Scene = "mortal_town", Kind = TowerGoal.TimeAttack, Limit = 90, PRealm = 2, PStage = 0, PGf = 3, Who = "心声",
                Goal = "90 秒内击败全部四名邪修", Intro = "废城里还藏着四个邪修。一炷香内，斩尽。" },
            new TowerFloor { N = 11, Name = "联手", Scene = "cloud", Kind = TowerGoal.Defeat, PRealm = 2, PStage = 1, PGf = 3, Who = "林霜",
                Goal = "与同伴联手，击败三名结丹邪修", Intro = "这一层我随你上。三个结丹——一人一个半。" },
            new TowerFloor { N = 12, Name = "塔主", Scene = "gu_palace", Kind = TowerGoal.Boss, PRealm = 2, PStage = 2, PGf = 3, Who = "千面塔主",
                Goal = "击败元婴塔主（三相：青云剑 → 雾都 → 风雨楼）", Intro = "十一层都过了？好。本座千面，一身三相——剑、雾、风雨。" },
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
        public float TowerLeft => TowerCur != null && TowerCur.Limit > 0 ? MathF.Max(0, TowerCur.Limit - FightT) : -1;
        public bool TowerWavesPending { get { foreach (var w in _towerWaves) if (!w.Done) return true; return false; } }
        public int TowerFoesAlive { get { int n = 0; foreach (var a in Actors) if (a.Team == Team.Enemy && !a.Dead && !a.Gone && !a.Phantom) n++; return n; } }

        public static string TowerHeroName(string sect) => sect == "xindeng" ? "明心" : sect == "wudu" ? "魇生" : sect == "fengyu" ? "墨寒" : "陆沉";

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
            P.MaxHp = MathF.Max(1, MathUtil.JsRound(P.MaxHp * TowerTune.HeroK(F.N, TowerSect))); P.Hp = P.MaxHp;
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
            s.Barks["hurt"] = new List<DialogueLine> { new DialogueLine(hero, "……塔里的幻身，下手倒是一点不留情。"), new DialogueLine(hero, "稳住，还撑得住。") };
            s.Barks["win_minion"] = new List<DialogueLine> { new DialogueLine(hero, "一个。"), new DialogueLine(hero, "下一个。") };
            Story1 = s; Story2 = null; Story3 = null;
        }

        // ================= 配置 =================
        /// <summary>把一名修士整个换成某门派(功法层数 gf, 境界不变): 重建全部法宝(飞剑/剑气/控水珠/破雾/破雾掌/金刚杵)。</summary>
        public void TowerApplySect(Actor A, string sect, int gf)
        {
            if (A.YudengOn) StopYudeng(A);
            A.YoumingSt = 0; A.YoumingT = 0; A.FyYoumingW = null; A.CtlW = null; A.MergeT = 0; A.BloodT = 0;
            Sects.Apply(A, sect, gf);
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

        /// <summary>生一名塔中修士(幻身): 门派配置全套, 技能 skill; 气血按层/门派倍率。</summary>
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
            TowerApplySect(a, sect, gf); ResetActor(a);
            if (team == Team.Enemy) TowerScale(a);
            a.Pos = at; if (AirOnly) { a.Fly = true; a.OnGround = false; } else { a.Fly = false; a.OnGround = true; }
            UpdateBoxes(a);
            if (team == Team.Enemy) TowerFoes.Add(a);
            return a;
        }

        /// <summary>按层/主角门派缩放敌人气血与护体真气(满状态)。hp &gt; 0 = 直接指定气血上限(塔主)。</summary>
        void TowerScale(Actor a, float hp = 0)
        {
            if (TowerCur == null) return; int n = TowerCur.N;
            a.MaxHp = hp > 0 ? hp : MathF.Max(1, MathUtil.JsRound(a.MaxHp * TowerTune.FoeHpK[n] * TowerTune.SectK(n, TowerSect))); a.Hp = a.MaxHp;
            a.MaxQi = MathF.Max(1, a.MaxQi * TowerTune.FoeQiK[n]); a.Qi = a.MaxQi;
            a.MaxLing = MathF.Max(10, a.MaxLing * TowerTune.FoeLingK[n]); a.Ling = a.MaxLing;
        }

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
            float sk = TowerTune.Skill[F.N]; string me = TowerHero.Name;
            sc.Add(new ScriptedBark { T = .3f, Who = F.Who, Text = F.Intro });
            switch (F.N)
            {
                case 1:
                    TowerFoe("qingyun", "秦朗", 1, 0, 1, sk, TowerSpot(0, -12));
                    return TowerSpot(0, 14);
                case 2:
                    TowerFoe("xindeng", "了尘", 1, 1, 2, sk, TowerSpot(0, -12));
                    sc.Add(new ScriptedBark { T = 3.6f, Who = me, Text = "金刚杵快，拈花指要贴身才夺法力——拉开打。" });
                    return TowerSpot(0, 14);
                case 3:
                    TowerFoe("wudu", "雾中客", 1, 1, 2, sk, TowerSpot(0, -10));
                    sc.Add(new ScriptedBark { T = 3.6f, Who = me, Text = "他一聚云，就用破雾掌打散。" });
                    return TowerSpot(0, 16);
                case 4:
                    {
                        var a = TowerFoe("fengyu", "夜枭", 1, 1, 2, sk, TowerSpot(0, -12));
                        a.Ai.YudengP = 0; a.FyAiYoumingT = .2f;      // 只用幽冥刺与飘摇: 一对一的刺客
                        sc.Add(new ScriptedBark { T = 3.6f, Who = me, Text = "他身上黑气一凝，就是在蓄幽冥刺。" });
                        return TowerSpot(0, 14);
                    }
                case 5:
                    {
                        string[] names = { "点灯人·甲", "点灯人·乙", "点灯人·丙" };
                        for (int i = 0; i < 3; i++)
                        {
                            var a = TowerFoe("wudu", names[i], 1, 0, 1, sk, TowerSpot(10 + (i - 1) * 14, -24 - (i % 2) * 6, 12 + i * 2));
                            a.Ai.YudengP = 1; a.Ai.Want = 24; a.Ai.AtkMin = 3.4f; a.Ai.AtkMax = 5f; a.Ai.BeamP = .3f; a.Ai.PalmP = 0; a.Ai.Aggr = .7f; a.FyAiYudengT = .2f * i;      // 点灯人远远吊着, 主要靠鸟妖缠人
                        }
                        sc.Add(new ScriptedBark { T = 3.6f, Who = me, Text = "鸟妖只是幻影——斩碎它，点灯人就得等。" });
                        return TowerSpot(10, 8, 10);
                    }
                case 6:
                    {
                        var a = TowerFoe("wudu", "守城人·左", 1, 0, 2, sk, TowerSpot(-8, -8));
                        var b = TowerFoe("wudu", "守城人·右", 1, 0, 2, sk, TowerSpot(8, -8));
                        foreach (var x in new[] { a, b }) { x.Ai.Want = 8; x.Ai.YudengP = 0; }
                        TowerFortMist(a.Pos, a); TowerFortMist(b.Pos, b); TowerFortMist(TowerSpot(0, -18), a);
                        sc.Add(new ScriptedBark { T = 3.6f, Who = me, Text = "三团雾城……先破雾，再杀人。" });
                        return TowerSpot(0, 17);
                    }
                case 7:
                    {
                        var j = Vec3.Zero; var jp = TowerSpot(j.X, j.Z);
                        var w = SpawnUnit(new ActorSpec
                        {
                            Kind = "junior", Name = "沈砚", Look = "junior", Team = Team.Player, Realm = 1, Stage = 0, HbR = .4f, X = jp.X, Y = jp.Y, Z = jp.Z,
                            Loadout = new Loadout { Swords = 0, Guard = true, Jade = true, Wave = false, Blink = false, Mist = false, Qi = false, Palm = false, Pofog = 0 },
                            Ai = new AiState { Skill = .55f, Sense = true, CanFly = false, Want = 6, AtkMin = 3, AtkMax = 4, Aggr = .5f, WaveP = 0, DefP = 1, Cover = true },
                        });
                        w.Sect = "qingyun"; w.Fly = false; w.OnGround = true; w.MaxHp = TowerTune.WardHp; w.Hp = w.MaxHp; TowerWard = w;
                        TowerFoe("wudu", "劫道人·甲", 1, 0, 1, sk, TowerSpot(jp.X - 26, jp.Z - 22)).Ai.Prefer = "junior";
                        TowerFoe("wudu", "劫道人·乙", 1, 0, 1, sk, TowerSpot(jp.X + 24, jp.Z - 26));
                        TowerWaveAt(20, () =>
                        {
                            TowerFoe("fengyu", "劫道人·丙", 1, 0, 1, sk, TowerSpot(jp.X + 30, jp.Z + 20)).Ai.Prefer = "junior";
                            Bark("沈砚", "又来了……师兄！", true);
                        });
                        TowerWaveAt(40, () => { TowerFoe("wudu", "劫道人·丁", 1, 1, 1, sk + .05f, TowerSpot(jp.X - 30, jp.Z + 18)).Ai.Prefer = "junior"; Bark(me, "最后一拨——守住！", true); });
                        foreach (var x in TowerFoes) x.Ai.YudengP = .3f;
                        return TowerSpot(jp.X + 2, jp.Z + 5);
                    }
                case 8:
                    {
                        // 站在前院(离大殿心灯 50 米开外, 不吃心灯灵光; 灯下的僧人几乎打不死)
                        var a = TowerFoe("xindeng", "了空", 2, 0, 3, sk, TowerSpot(-4, 38));
                        var b = TowerFoe("xindeng", "了色", 2, 0, 3, sk, TowerSpot(4, 38));
                        a.Ai.Cover = b.Ai.Cover = true;
                        sc.Add(new ScriptedBark { T = 3.4f, Who = "了色", Text = "师兄撑罩，贫僧出手。" });
                        sc.Add(new ScriptedBark { T = 6.4f, Who = me, Text = "那金罩只护六步之内——把他们拉开。" });
                        return TowerSpot(0, 64);
                    }
                case 9:
                    {
                        var a = TowerFoe("qingyun", "沈孤鸿", 2, 2, 3, sk, TowerSpot(0, -12));
                        for (int i = 0; i < a.Gongfa.Count; i++) if (a.Gongfa[i].Id == "qingyun") a.Gongfa[i] = new GongfaLv("qingyun", 5);      // 高级青云心法: 合剑齐射
                        CalcStats(a); a.Loadout.Mist = true; TowerScale(a);
                        a.Ai.WaveP = .25f; a.Ai.Aggr = 1.1f;
                        return TowerSpot(0, 8);
                    }
                case 10:
                    {
                        var c = TowerSpot(Env.SpawnX, Env.SpawnZ);
                        (string sect, string name, float dx, float dz)[] r = { ("wudu", "血池余孽", -14, -22), ("fengyu", "夜行客", 16, -26), ("wudu", "炼魂客", -24, -44), ("fengyu", "断魂刺", 22, -48) };
                        foreach (var x in r) { var a = TowerFoe(x.sect, x.name, 1, TowerTune.TimeFoeStage, TowerTune.TimeFoeGf, sk, TowerSpot(c.X + x.dx, c.Z + x.dz)); a.Ai.YudengP = .3f; }
                        return c;
                    }
                case 11:
                    {
                        bool evilHero = Sects.IsEvil(TowerSect);
                        var al = evilHero
                            ? TowerFoe("wudu", "血影", 2, 1, 3, .82f, TowerSpot(14, 7, 10), "xueying", "xueying", Team.Player)
                            : TowerFoe("qingyun", "林霜", 2, 1, 3, .85f, TowerSpot(14, 7, 10), "lin", "lin", Team.Player);
                        al.Ai.Prefer = null; al.Ai.Cover = true; TowerAlly = al;
                        if (evilHero) sc[0] = new ScriptedBark { T = .3f, Who = "血影", Text = "楼里让我陪你上这一层。三个结丹——一人一个半。" };
                        TowerFoe("wudu", "黑水客", 2, 0, 3, sk, TowerSpot(2, -26, 14));
                        TowerFoe("fengyu", "无影", 2, 0, 3, sk, TowerSpot(14, -30, 16));
                        TowerFoe("wudu", "鬼灯客", 2, 0, 3, sk, TowerSpot(24, -24, 12));
                        return TowerSpot(9, 8, 10);
                    }
                case 12:
                    {
                        var bp = TowerSpot(0, 6);
                        var B = TowerFoe("qingyun", "千面塔主", 3, 0, TowerTune.BossGf, sk, bp, "tower_boss", "yanwu");      // 一相青云剑(高级心法: 合剑三剑齐出)
                        CalcStats(B); TowerScale(B, TowerTune.BossHp * TowerTune.SectK(12, TowerSect)); B.Ling = B.MaxLing;
                        B.Ai.Want = 9; B.Ai.Aggr = 1.1f; TowerBoss = B; TowerBossPhase = 1;
                        sc.Add(new ScriptedBark { T = 4f, Who = "千面塔主", Text = "第一相，剑。三剑齐出——先接住再说。" });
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
                if (W.Dead) { TowerFail("沈砚倒下了……护法失败。"); return; }
                W.RootT = MathF.Max(W.RootT, .25f); W.Fly = false;      // 冲关中: 寸步不移
                if (!_towerWardLow && W.Hp < W.MaxHp * .35f) { _towerWardLow = true; Bark("沈砚", "师兄……我快撑不住了！", true); }
            }
            if (F.Kind == TowerGoal.Boss) TowerBossTick();

            int alive = TowerFoesAlive;
            if (F.Kind == TowerGoal.Boss && TowerBoss != null && TowerBoss.Dead) { TowerWin("千面塔主伏诛。"); return; }
            if (alive == 0 && !pending) { TowerWin(null); return; }
            if ((F.Kind == TowerGoal.Survive || F.Kind == TowerGoal.Protect) && t >= F.Limit) { TowerWin(F.Kind == TowerGoal.Protect ? "沈砚冲关成功！" : "撑过去了。"); return; }
            if (F.Kind == TowerGoal.TimeAttack && t >= F.Limit) { TowerFail("时限已到，还剩 " + alive + " 名邪修。"); return; }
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
                TowerBossShift(B, 2, "wudu", "第二相，雾。云里来，云里去。");
                // 二相: 控水珠 + 破雾 + 一团血雾开场; 不再聚云、不汲血、不点羽灯(元婴的雾里回血、元婴鸟妖都太硬), 雾傀才是这一相的看点
                B.MistCd = 0; CastMist(B, null); B.MistCd = 99f; B.Ai.MistUse = false; B.Ai.YudengP = 0; B.Loadout.Blood = false; B.Loadout.Yudeng = false;
                float sk = TowerTune.Skill[12] - .25f;
                for (int i = 0; i < 2; i++)
                {
                    var a = TowerFoe("wudu", i == 0 ? "雾傀·左" : "雾傀·右", 1, 2, 2, sk, TowerSpot(B.Pos.X + (i == 0 ? -10 : 10), B.Pos.Z - 4));
                    a.Ai.YudengP = 0; Burst(a.Chest, 0xa070d0, 24, 6, .7f, .6f);
                }
                Events.Hint("塔主召出两具雾傀，云团里它们减伤回血——用破雾掌打散云雾", 6);
            }
            else if (TowerBossPhase == 2 && k <= TowerTune.BossPhase3)
            {
                TowerBossShift(B, 3, "fengyu", "第三相，风雨。幽冥一刺，取你性命。");
                B.FyAiYoumingT = .3f; B.Ai.YudengP = 0; B.Ai.Aggr = 1.25f; B.Loadout.Blood = false; B.Loadout.Yudeng = false;
                Events.Hint("最后一相：塔主蓄幽冥刺时横移躲开，冷却 14 秒内全力强攻", 6);
            }
        }

        void TowerBossShift(Actor B, int phase, string sect, string line)
        {
            float k = B.Hp / MathF.Max(1, B.MaxHp), maxHp = B.MaxHp;
            TowerApplySect(B, sect, TowerTune.BossGf); CalcStats(B); TowerScale(B, maxHp);
            B.Hp = maxHp * k; B.Ling = B.MaxLing; B.Invuln = 1.2f; B.Stagger = 0;
            TowerBossPhase = phase;
            Bark(B.Name, line, true); Sfx("cue"); DoShake(.45f);
            Burst(B.Chest, sect == "wudu" ? 0xa070d0 : 0xb02a30, 50, 10, 1f, .9f); Text(B.Chest, phase == 2 ? "二相 · 雾" : "三相 · 风雨", "stun");
        }
    }
}
