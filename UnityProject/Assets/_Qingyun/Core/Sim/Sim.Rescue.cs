using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 正道第五章「驰援 · 锁龙涧破阵」(rescue_gorge, 场景 suolong_gorge)。设计见 Docs/SETTINGS_正道第五章·驰援.md, 数值见 Rescue.Tune.cs(RT)。
    // 五个阵眼 = 五个不走 AI 的 Actor(Kind rescue_eye0..4, 阵营 Enemy), 由守阵邪修(Kind rescue_keeper{i})与噬灵鹫(blood_bird)看守。
    // 二十五名正道修士分五队(五名结丹带队)各扑一眼; 阵眼碎 / 某队打光时自动重新分队。主角自由选择去哪一眼。
    // 锁龙阵: 阵罩挡住正道出逃、定时阵震(按阵力)、持续抽灵; 五分钟未破 = 失败(OnRescueFailed)。
    // 五眼全碎 = 破阵(RescueCollapse): 计时停, 所有邪修阵崩震荡 RT.ROUT_STUN 秒(妖禽不受), 然后接着打 —— 邪修不再守眼、扑主角与同门, 同门不再分队、就近打;
    // 场上血羽会邪修与噬灵鹫全部倒下才胜(RescueWin → OnFightWon); 破阵后主角战死仍是负。
    // 阵眼没有护罩、气血不多; 难点是守阵的邪修: 每眼一名结丹执事(金眼是阵主厉枭) + 筑基守阵, 主角一到就集火主角, 主角躲着不去破阵时厉枭点最近的执事去追杀他。
    // 钩子: Sim.Step(UpdateRescue) / UpdateEnemies(RescueStatic 跳过 AI, RescueSteer 改写走位) / HookIncomingDamage(RescueDamage) / StartFight(StartRescueFight)。

    public sealed class RescueEye
    {
        public int I; public string Name, Elem; public int Color; public Vec3 Pos; public Actor A;
        public bool Broken; public float BreakT = -99, SpawnT, HitT = -99;
        public readonly List<Actor> Keepers = new List<Actor>(), Beasts = new List<Actor>();
        /// <summary>本队带队人(初始分队)。</summary>
        public Actor Lead;
        public bool Guarded { get { foreach (var k in Keepers) if (!k.Dead && !k.Gone) return true; return false; } }
        public int KeepersAlive { get { int n = 0; foreach (var k in Keepers) if (!k.Dead && !k.Gone) n++; return n; } }
        public int BeastsAlive { get { int n = 0; foreach (var k in Beasts) if (!k.Dead && !k.Gone) n++; return n; } }
        public float HpK => A == null ? 0 : MathUtil.Clamp(A.Hp / MathF.Max(1, A.MaxHp), 0, 1);
    }

    public sealed class RescueState
    {
        public readonly List<RescueEye> Eyes = new List<RescueEye>();
        /// <summary>二十五名 AI 修士(不含主角), 出场顺序。</summary>
        public readonly List<Actor> Party = new List<Actor>();
        /// <summary>修士 → 所属阵眼下标。</summary>
        public readonly Dictionary<Actor, int> Squad = new Dictionary<Actor, int>();
        /// <summary>破阵手(始终优先轰阵眼)。</summary>
        public readonly HashSet<Actor> Breakers = new HashSet<Actor>();
        public readonly List<string> Fallen = new List<string>();
        public Actor Boss;
        /// <summary>被厉枭点去追杀主角的血羽执事(原本守眼的人, 不另加)。</summary>
        public readonly List<Actor> Hunters = new List<Actor>(); public bool HuntSent;
        /// <summary>主角连续不在任何阵眼附近的秒数(到 HUNT_IDLE_T 就招来猎手)。</summary>
        public float AwayT;
        public float Elapsed, Limit = 300f, PulseIn, RebalT; public bool PulseWarn; public int Pulses; public float LastPulseT = -99;
        public bool Won, Voyage; public float BoatU = 2f, AmbushT = -1;
        /// <summary>五眼全碎 = 破阵(之后计时停, 接着打到邪修与妖禽全倒)。CollapseT = 破阵时的 Sim.Time, CollapseAt = 破阵时的关内计时。</summary>
        public bool Collapsed; public float CollapseT = -99, CollapseAt;
        /// <summary>破阵那一刻被阵崩震住的邪修 / 震荡剩余秒数(RT.ROUT_STUN)。</summary>
        public readonly List<Actor> Shocked = new List<Actor>(); public float ShockLeft;
        /// <summary>AI 代打主角当前去的阵眼(离线模拟)。</summary>
        public int HeroEye = -1;
        public int Warned;
        /// <summary>统计: 阵震伤害总量 / 重新分队次数。</summary>
        public float PulseDmg; public int Reassigns;
        public int EyesLeft { get { int n = 0; foreach (var e in Eyes) if (!e.Broken) n++; return n; } }
        public float Power => Eyes.Count == 0 ? 0 : EyesLeft / (float)Eyes.Count;
        public float TimeLeft => MathF.Max(0, Limit - (Collapsed ? CollapseAt : Elapsed));      // 破阵后计时停在破阵那一刻
        public int PartyAlive { get { int n = 0; foreach (var a in Party) if (!a.Dead) n++; return n; } }
        public int SquadAlive(int eye) { int n = 0; foreach (var kv in Squad) if (kv.Value == eye && !kv.Key.Dead && !kv.Key.Gone) n++; return n; }
    }

    public partial class Sim
    {
        public const string RescueKind = "rescue_gorge", RescueScene = "suolong_gorge";
        public RescueState Rescue;
        /// <summary>第五章台词(story5_lines.json); 战中临时顶替 Story1~3。</summary>
        public StoryLines Story5;
        public Action<string> OnRescueFailed;
        public bool RescueFailed; public string RescueFailText = "";
        /// <summary>离线模拟: 交给 AI 代打的主角。</summary>
        public Actor RescueHero;
        StoryLines _rsS1, _rsS2, _rsS3; bool _rsStories;
        readonly HashSet<Actor> _rsDeadSeen = new HashSet<Actor>();
        readonly Dictionary<Actor, int> _rsGuard = new Dictionary<Actor, int>();      // 守卫/妖兽 → 阵眼

        public bool RescueOn => Rescue != null && !Rescue.Voyage && FightKind == RescueKind && Env is GorgeEnv;
        public bool IsRescueEye(Actor a) => a != null && a.Kind.StartsWith("rescue_eye", StringComparison.Ordinal);
        bool IsRescueHero(Actor a) => a != null && (a.IsPlayer || a == RescueHero);
        Actor RescueMe => RescueHero ?? Player;

        // ================= 开场: 飞舟过涧 =================
        /// <summary>过场: 二十五名修士与主角立在飞舟甲板上, 飞舟沿涧上空北行(Sim.Step 推进 BoatU)。随后 RescueAmbush → StartFight。</summary>
        public void RescueBoard()
        {
            var P = Player; RemoveEnemies(); ExitRescueState();
            if (!(Env is GorgeEnv)) { LoadScene(RescueScene); if (!(Env is GorgeEnv)) Env = new GorgeEnv(); }
            var R = Rescue = new RescueState { Voyage = true, BoatU = 0 };
            SwapRescueStories();
            if (P != null) { if (P.Realm < 2) { P.Realm = 2; P.Stage = 0; } ApplyRealm(P); ResetActor(P); }
            SpawnRescueParty(R, true);
            RescuePinDeck(R);
        }
        /// <summary>过场: 阵光升起, 飞舟被阵链拽落(BoatU 1 → 2)。</summary>
        public void RescueAmbush() { var R = Rescue; if (R == null || !R.Voyage) return; if (R.BoatU < 1) R.BoatU = 1; R.AmbushT = Time; DoShake(.8f); Sfx("shatter"); }

        void RescueVoyageTick(RescueState R, float dt)
        {
            if (R.AmbushT < 0) R.BoatU = MathF.Min(1f, R.BoatU + dt / RT.VOYAGE_T);
            else R.BoatU = MathF.Min(2f, R.BoatU + dt / RT.DESCENT_T);
            RescuePinDeck(R);
        }

        void RescuePinDeck(RescueState R)
        {
            SuolongGorge.BoatPose(R.BoatU, out var bp, out float yaw, out _, out _);
            int i = 0;
            void Pin(Actor a)
            {
                var p = SuolongGorge.BoatLocal(bp, yaw, SuolongGorge.DeckSlot(i++));
                a.Pos = p; a.Vel = Vec3.Zero; a.Kb = Vec3.Zero; a.Vy = 0; a.Fly = false; a.OnGround = true; a.Yaw = yaw; UpdateBoxes(a);
            }
            var me = RescueMe; if (me != null) Pin(me);
            foreach (var a in R.Party) Pin(a);
        }

        // ================= 开战 =================
        /// <summary>StartFight 的第五章分支: kind 不是 rescue_gorge 时退出状态并返回 false。</summary>
        bool StartRescueFight(string kind)
        {
            if (kind != RescueKind) { if (Rescue != null || _rsStories) ExitRescue(); return false; }
            var P = Player; FightKind = kind; Sandbox = false; Spar = false;
            RemoveEnemies(); ExitRescueState(); _kitSeq.Clear();
            if (!(Env is GorgeEnv)) { LoadScene(RescueScene); if (!(Env is GorgeEnv)) Env = new GorgeEnv(); }
            ResetEdgeThought(); Mortals.Clear(); Junior = null; RescueFailed = false; RescueFailText = ""; RescueHero = null;
            SwapRescueStories();
            if (P.Realm < 2) { P.Realm = 2; P.Stage = 0; }
            EnemyRealm = 2; ApplyRealm(P);
            var R = Rescue = new RescueState { Limit = RT.TIME_LIMIT, PulseIn = RT.PULSE_FIRST, RebalT = RT.REBAL_T, BoatU = 2f };
            SetupRescueEyes(R);
            SpawnRescueParty(R, false);
            SetupRescueShip();      // 飞舟部件复原 + 护舟十人队 + 灵核(Sim.RescueShip.cs)
            RescueRebalance(true);

            float sx = Env.SpawnX, sz = Env.SpawnZ; P.Pos = new Vec3(sx, FloorAt(sx, sz), sz);
            ResetActor(P); P.Q = null; P.ShieldHeld = P.JadeHeld = P.QiHeld = false; Assist = true;
            P.Yaw = MathF.PI; P.Input.CamYaw = 0; P.Input.CamPitch = -.1f; P.Fly = false; P.OnGround = true; UpdateBoxes(P);
            Group = true; HasFoes = true; EAlive = Count(Team.Enemy); EndT = 2.6f;
            Mode = GameMode.Fight; Ready = 3f; FightT = 0; BarkLast = -99;
            var sc = new List<ScriptedBark>(); var st = Story5?.Bark("start");
            if (st != null) for (int i = 0; i < st.Count; i++) sc.Add(new ScriptedBark { T = .4f + i * 2.8f, Who = st[i].Who, Text = st[i].Text });
            Script = sc;
            Events.Hint("五分钟内拆掉五个阵眼！阵眼不经打，难的是守阵的邪修——同门已分头扑去，你去帮最吃紧的那一处", 7f);
            return true;
        }

        void SetupRescueEyes(RescueState R)
        {
            var none = new Loadout { Swords = 0, Orb = 0, Pofog = 0, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false };
            for (int i = 0; i < SuolongGorge.EyePos.Length; i++)
            {
                var p = SuolongGorge.EyePos[i]; p.Y = Env.TerrainH(p.X, p.Z);
                var e = new RescueEye { I = i, Name = SuolongGorge.EyeNames[i], Elem = SuolongGorge.EyeElems[i], Color = SuolongGorge.EyeColors[i], Pos = p, SpawnT = RT.SPAWN_T * (.6f + .1f * i) };
                var a = SpawnUnit(new ActorSpec { Kind = "rescue_eye" + i, Name = e.Name, Team = Team.Enemy, Realm = 2, Stage = 0, Look = "rescue_eye", HbR = RT.EYE_R, Loadout = none, X = p.X, Y = p.Y, Z = p.Z, Fly = true,
                    Ai = new AiState { Skill = 0, Sense = false, CanFly = false } });
                float hp = RT.EYE_HP;      // 五眼一样(金眼也不加血): 摸到就很快打掉
                a.MaxHp = hp; a.Hp = hp; a.MaxQi = 0; a.Qi = 0; a.Sect = ""; e.A = a;
                R.Eyes.Add(e);
                // 守卫: 每眼一名血羽会结丹执事坐镇(金眼是阵主厉枭本人) + 筑基守阵邪修。全是雾都功法, 数值只由境界/小境界/心法决定。
                int nk = RT.KEEPERS;
                for (int k = 0; k < nk; k++)
                {
                    bool elder = k < RT.KEEPER_JD, boss = i == 0 && k == 0;
                    float ang = i * 1.3f + k * MathF.PI * 2 / nk; var q = new Vec3(p.X + MathF.Sin(ang) * 8f, 0, p.Z + MathF.Cos(ang) * 8f); q.Y = Env.TerrainH(q.X, q.Z) + 3f + k;
                    var L = elder ? new Loadout { Swords = 0, Orb = 2, Pofog = 2, Guard = true, Jade = false, Qi = true, Blink = true, Wave = false, Mist = true, Palm = true, Blood = true }
                                  : new Loadout { Swords = 0, Orb = 2, Pofog = 2, Guard = true, Jade = false, Qi = true, Blink = true, Wave = false, Mist = RT.KEEPER_KIT, Palm = RT.KEEPER_KIT, Blood = true };      // 雾都本门: 聚云 + 破雾掌
                    if (!boss)      // 法宝多样化: 厉枭之外的守阵修士按座次轮流取雾都配置模板(Sects.Templates; 不带羽灯, 同原配置)
                    {
                        L = Sects.Template("wudu", NextKit("wudu")); L.Yudeng = false;
                        if (L.Orb == 0) L.Orb = 1;      // 2026-12-06: 守阵的至少一颗控水珠(全无珠的血蝠套守不住阵眼, 同门不带主角也能破完五眼, 站桩必输破了)
                        if (!elder && !RT.KEEPER_KIT) { L.Mist = false; L.Palm = false; }
                    }
                    var s = new ActorSpec { Kind = "rescue_keeper" + i, Name = boss ? "厉枭" : elder ? "血羽执事" : "守阵邪修", Team = Team.Enemy, Realm = elder ? 2 : 1, Stage = boss ? RT.BOSS_STAGE : elder ? RT.ELDER_STAGE : Math.Min(3, RT.KEEPER_STAGE + (k == RT.KEEPERS - 1 ? 1 : 0)), Evil = true, Fly = true,
                        Look = elder ? "yanwu" : "xueying", HbR = .46f, X = q.X, Y = q.Y, Z = q.Z, Loadout = L,
                        Ai = new AiState { Skill = boss ? RT.BOSS_SKILL : elder ? RT.ELDER_SKILL : RT.KEEPER_SKILL, Sense = true, CanFly = true, WantFly = true, Want = elder ? 11 : 9, AtkMin = 1.9f, AtkMax = 3.1f, Aggr = 1f, WaveP = 0, BeamP = .85f, PalmP = elder ? .3f : RT.KEEPER_KIT ? .2f : 0, DefP = .75f, MistUse = elder || RT.KEEPER_KIT, YudengP = 0 } };
                    s.Gongfa.Add(new GongfaLv("wudu", boss ? RT.BOSS_GF : elder ? RT.ELDER_GF : RT.KEEPER_GF)); if (boss) s.Gongfa.Add(new GongfaLv("xuesha", 2));
                    if (!elder && RT.KEEPER_JY > 0) s.Gongfa.Add(new GongfaLv("jiuyou", RT.KEEPER_JY));      // 筑基守阵兼修九幽雾诀(气血、聚云)
                    var ka = SpawnUnit(s); ka.Sect = "wudu"; ka.Evil = true; ka.Yaw = ang + MathF.PI; ka.Ai.Leader = a; ka.Ai.LeashR = RT.KEEPER_WATCH;
                    e.Keepers.Add(ka); _rsGuard[ka] = i; if (boss) R.Boss = ka;
                }
                for (int b = 0; b < RT.BEASTS; b++) SpawnRescueBeast(e, b);
            }
        }

        /// <summary>
        /// 厉枭点将追杀主角: 主角躲着不去破阵(或阵眼碎了 HUNT_EYES 处)时, 厉枭亲自(HUNT_BOSS)带上手头没在缠斗、离主角最近的血羽执事, 共 HUNTERS 人离开本眼去取他。
        /// 不另加人, 用的就是原本守眼的执事; 主角倒下 / 不在场时他们回本眼。只点一次将。
        /// </summary>
        void DispatchRescueHunters(RescueState R)
        {
            R.HuntSent = true; var me = RescueMe; if (RT.HUNTERS <= 0 || me == null || me.Dead || me.Gone) return;
            var pool = new List<Actor>();
            foreach (var e in R.Eyes) if (e.I != 0 && !e.Broken && e.Keepers.Count > 0 && !e.Keepers[0].Dead && !e.Keepers[0].Gone && e.Keepers[0].Realm >= 2) pool.Add(e.Keepers[0]);
            float Busy(Actor x) => (x.Target != null && x.Target.Team == Team.Player ? 1000f : 0f) + HDist(x.Pos, me.Pos);      // 先点没在缠斗的, 再按远近
            pool.Sort((x, y) => Busy(x).CompareTo(Busy(y)));
            if (RT.HUNT_BOSS && R.Boss != null && !R.Boss.Dead && !R.Boss.Gone) pool.Insert(0, R.Boss);      // 厉枭亲自出手
            for (int k = 0; k < RT.HUNTERS && k < pool.Count; k++) { R.Hunters.Add(pool[k]); Text(pool[k].Chest, "追杀", "stun"); }
            if (R.Hunters.Count == 0) return;
            RescueSay("hunters");
            if (me.IsPlayer) Events.Hint("厉枭点了" + R.Hunters.Count + "名血羽执事追杀你——别站着，去破阵！", 4f);
        }
        bool RescueHunting(Actor A) { var me = RescueMe; return Rescue != null && me != null && !me.Dead && !me.Gone && Rescue.Hunters.Contains(A); }

        Actor SpawnRescueBeast(RescueEye e, int n)
        {
            float ang = e.I * 2.1f + n * 2.4f; var p = new Vec3(e.Pos.X + MathF.Sin(ang) * 6f, e.Pos.Y + 9f + n * 1.5f, e.Pos.Z + MathF.Cos(ang) * 6f);
            var s = new ActorSpec { Kind = "blood_bird", Name = "噬灵鹫", Look = "blood_crow", Team = Team.Enemy, Realm = 1, Stage = 1, Fly = true, HbR = .7f, X = p.X, Y = p.Y, Z = p.Z,
                Loadout = new Loadout { Swords = 0, Orb = 2, Pofog = 0, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false },
                Ai = new AiState { Skill = RT.BEAST_SKILL, Sense = true, CanFly = true, WantFly = true, Want = 8, AtkMin = 2.2f, AtkMax = 3.6f, Aggr = 1f, WaveP = 0, BeamP = 0, PalmP = 0, DefP = .3f } };
            var m = SpawnUnit(s); m.Yaw = ang; m.Ai.Leader = e.A; m.Ai.LeashR = RT.LEASH_BEAST + 6;      // 与第四章岩鹞同一兵种(筑基中期妖禽), 不另调数值
            e.Beasts.Add(m); _rsGuard[m] = e.I;
            return m;
        }

        static readonly (string Kind, string Name, string Look, string Sect, int Stage)[] RsLeaders =
        {
            ("lin", "林霜", "lin", "qingyun", 2), ("qincang", "秦沧", "qinyue", "qingyun", 0), ("juehui", "觉慧", "mingdeng", "xindeng", 0),
            ("weiqingya", "韦青崖", "linchuan", "qingyun", 0), ("jueming", "觉明", "mingdeng", "xindeng", 0),
        };
        static readonly (string Name, string Look, string Sect, int Stage)[] RsMembers =
        {
            ("沈砚", "linchuan", "qingyun", 2), ("程瑶", "bailu", "qingyun", 2), ("陶然", "linchuan", "qingyun", 1), ("许清", "bailu", "qingyun", 1),      // 金
            ("温叙", "linchuan", "qingyun", 2), ("骆峰", "qinyue", "qingyun", 1), ("江晚", "bailu", "qingyun", 1), ("庄敬", "linchuan", "qingyun", 0),      // 木
            ("了尘", "mingdeng", "xindeng", 2), ("了因", "mingdeng", "xindeng", 2), ("杜衡", "linchuan", "qingyun", 1), ("苗青", "bailu", "qingyun", 0),      // 水
            ("宋澜", "linchuan", "qingyun", 1), ("何簌", "bailu", "qingyun", 1), ("乔远", "qinyue", "qingyun", 1), ("简松", "linchuan", "qingyun", 0),      // 火
            ("了空", "mingdeng", "xindeng", 1), ("了明", "mingdeng", "xindeng", 1), ("方屿", "linchuan", "qingyun", 1), ("韩萦", "bailu", "qingyun", 0),      // 土
        };
        public static int RescuePartySize => RsLeaders.Length + RsMembers.Length;

        /// <summary>五名结丹带队 + 二十名筑基; 初始各队对应一眼。onDeck: 过场里只站在甲板上(不分队)。</summary>
        void SpawnRescueParty(RescueState R, bool onDeck)
        {
            RescueShipPlan.RestPose(out var bp, out float byaw);
            Actor Add(ActorSpec s, string sect, int lv, bool lead, int eye, int idx)
            {
                var g = RescueShipPlan.ToWorld(bp, byaw, SuolongGorge.GroundSlot(idx));      // 右舷外的地面上列队(飞舟分部件之后船身是实体, 不能再围着船心站)
                s.X = g.X; s.Z = g.Z;
                if (!Env.Walkable(s.X, s.Z)) { s.X = SuolongGorge.BoatRest.X - 9; s.Z = SuolongGorge.BoatRest.Z + idx * .5f; }
                s.Team = Team.Player; s.Fly = false; s.Y = FloorAt(s.X, s.Z);
                var a = SpawnUnit(s);
                Sects.Apply(a, sect, lv); a.Loadout = s.Loadout.Clone(); a.Gongfa = new List<GongfaLv>(s.Gongfa);
                if (sect == "xindeng") a.Ai.Monk = true;
                EnsurePools(a); ApplyRealm(a); ResetActor(a); a.Fly = false; a.OnGround = true; a.Pos = new Vec3(s.X, FloorAt(s.X, s.Z), s.Z); a.Yaw = MathF.PI; UpdateBoxes(a);
                R.Party.Add(a); if (!onDeck) R.Squad[a] = eye;
                return a;
            }
            int n = 0;
            for (int i = 0; i < RsLeaders.Length; i++)
            {
                var d = RsLeaders[i]; bool lin = d.Kind == "lin";
                var L = d.Sect == "xindeng" ? Sects.LoadoutOf("xindeng") : new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Mist = true, Palm = true, Pofog = 2 };
                var s = new ActorSpec { Kind = d.Kind, Name = d.Name, Realm = 2, Stage = d.Stage, Look = d.Look, HbR = lin ? .5f : .44f, Loadout = L,
                    Gongfa = d.Sect == "xindeng" ? Sects.GongfaOf("xindeng", 3) : new List<GongfaLv> { new GongfaLv("qingyun", 3), new GongfaLv("guanwei", 2) },
                    Ai = new AiState { Skill = lin ? RT.LIN_SKILL : RT.LEAD_SKILL, Sense = true, CanFly = true, Want = d.Sect == "xindeng" ? 8 : 12, AtkMin = 1.4f, AtkMax = 2.6f, Aggr = 1.1f, WaveP = d.Sect == "xindeng" ? 0 : .2f, PalmP = .15f, BeamP = d.Sect == "xindeng" ? 0 : .2f, DefP = 1, Cover = lin } };
                if (lin) s.Gongfa.Add(new GongfaLv("juyun", 2));
                var a = Add(s, d.Sect, d.Sect == "xindeng" ? 3 : 3, true, i, n++);
                if (!onDeck && i < SuolongGorge.EyePos.Length && R.Eyes.Count > i) R.Eyes[i].Lead = a;
            }
            for (int i = 0; i < RsMembers.Length; i++)
            {
                var d = RsMembers[i]; bool monk = d.Sect == "xindeng";
                // 同门筑基: 按座次轮流取本门配置模板(Sects.Templates, 法宝多样化); 青云的仍是两把飞剑、不带剑气/破雾(场上法宝太多)
                var L = Sects.Template(d.Sect, NextKit(d.Sect));
                if (!monk) { L.Swords = Math.Min(L.Swords, 2); L.Wave = false; L.Pofog = 0; }
                var s = new ActorSpec { Kind = "rs_ally", Name = d.Name, Realm = 1, Stage = d.Stage, Look = d.Look, HbR = .42f, Loadout = L,
                    Gongfa = monk ? Sects.GongfaOf("xindeng", 2) : Sects.GongfaOf("qingyun", 2),
                    Ai = new AiState { Skill = RT.ALLY_SKILL + (d.Stage - 1) * .03f, Sense = true, CanFly = true, Want = monk ? 8 : 11, AtkMin = 1.8f, AtkMax = 3.2f, Aggr = 1f, WaveP = 0, PalmP = .06f, BeamP = 0, DefP = .9f } };
                var a = Add(s, d.Sect, 2, false, i / 4, n++);
                if (i % 4 == 3 || i % 4 == 1 && monk) R.Breakers.Add(a);
            }
        }

        // ================= 台词 =================
        void SwapRescueStories()
        {
            if (!_rsStories) { _rsS1 = Story1; _rsS2 = Story2; _rsS3 = Story3; _rsStories = true; }
            Story1 = null; Story2 = null; Story3 = Story5;
        }
        void ExitRescueState() { Rescue = null; RescueHero = null; Ship = null; _rsDeadSeen.Clear(); _rsGuard.Clear(); _rsSortie.Clear(); }
        /// <summary>离开第五章(开别的仗/回山门): 恢复台词库、清掉状态。</summary>
        public void ExitRescue()
        {
            if (_rsStories) { Story1 = _rsS1; Story2 = _rsS2; Story3 = _rsS3; _rsStories = false; }
            ExitRescueState(); RescueFailed = false; RescueFailText = "";
        }
        bool RescueSay(string key, string arg = null, bool force = true)
        {
            var src = Story5?.Bark(key); if (src == null || src.Count == 0 || Mode != GameMode.Fight) return false;
            var pool = new List<DialogueLine>();
            foreach (var l in src) if (SpeakerPresent(l.Who) && l.Who != arg) pool.Add(l);
            if (pool.Count == 0) return false;
            var pick = pool[Rng.Int(pool.Count)];
            return Bark(pick.Who, arg != null ? pick.Text.Replace("{0}", arg) : pick.Text, force);
        }

        /// <summary>
        /// 离线模拟(平衡测试): 主角交给 AI(技能 skill ≈ 普通玩家 .7)。挑最吃紧的阵眼去帮, 先斩守卫再破眼; 主角倒下 = 失败。
        /// </summary>
        public void RescueProxyHero(float skill = .7f)
        {
            var P = Player; if (P == null || Rescue == null) return;
            P.IsPlayer = false; P.Input = null; RescueHero = P;
            P.Ai = new AiState { Skill = skill, Sense = true, CanFly = true, Want = 11, AtkMin = 1.3f, AtkMax = 2.6f, Aggr = 1.1f, WaveP = .2f, PalmP = .1f, BeamP = .25f, DefP = .9f };
            Rescue.HeroEye = -1; RescueRebalance(true);
        }

        // ================= 每帧 =================
        /// <summary>Sim.Step 中(UpdateEnemies 之后、UpdateWeapons 之前)调用。</summary>
        void UpdateRescue(float dt)
        {
            var R = Rescue; if (R == null || !(Env is GorgeEnv)) return;
            if (R.Voyage) { RescueVoyageTick(R, dt); return; }
            if (FightKind != RescueKind) return;
            RescuePlaceEyes(R);
            bool live = Mode == GameMode.Fight && Ready <= 0 && !RescueFailed && !R.Won;
            if (!live) return;
            R.Elapsed += dt;
            RescueWatch(R);
            if (R.Won) return;
            if (R.Collapsed)
            {   // 破阵之后: 阵震、抽灵、唤兽、计时、追杀、分队都停了; 邪修震荡完就扑主角与同门, 同门就近打(见 RescueRout*)
                RescueShockTick(R, dt);
                RescueRoutOrders(R);
                RescueDome(R);
                UpdateRescueShip(R, dt);
                return;
            }
            RescuePulse(R, dt);
            RescueSpawnTick(R, dt);
            if (!R.HuntSent)
            {   // 厉枭派猎手: 主角躲在后面不去破阵, 或阵眼已碎了 HUNT_EYES 处
                var me = RescueMe; bool atEye = false;
                if (me != null && !me.Dead && !me.Gone) foreach (var e in R.Eyes) if (!e.Broken && HDist(me.Pos, e.Pos) < RT.FOCUS_R) { atEye = true; break; }
                R.AwayT = atEye ? 0 : R.AwayT + dt;
                if (R.AwayT >= RT.HUNT_IDLE_T || 5 - R.EyesLeft >= RT.HUNT_EYES) DispatchRescueHunters(R);
            }
            RescueFocus(R);
            R.RebalT -= dt; if (R.RebalT <= 0) { R.RebalT = RT.REBAL_T; RescueRebalance(false); RescueKeeperPosts(R); }
            RescueDome(R);
            UpdateRescueShip(R, dt);      // 飞舟: 船员与床弩、补位、血羽会登船(Sim.RescueShip.cs)
            float left = R.TimeLeft;
            if (R.Warned < 1 && left <= 120) { R.Warned = 1; RescueSay("time120"); }
            if (R.Warned < 2 && left <= 60) { R.Warned = 2; RescueSay("time60"); Events.Hint("锁龙阵将合——只剩一分钟！", 4f); DoShake(.4f); }
            if (R.Warned < 3 && left <= 30) { R.Warned = 3; RescueSay("time30"); Events.Hint("三十息！阵壁在收拢！", 4f); DoShake(.6f); }
            if (left <= 0) { RescueSay("timeout"); RescueFail("锁龙阵合拢了。阵中灵气抽尽，飞舟与众人困死在涧底——皇城的急讯，也再没人送得到。"); }
        }

        void RescuePlaceEyes(RescueState R)
        {
            foreach (var e in R.Eyes)
            {
                var a = e.A; a.Pos = e.Pos; a.Vel = Vec3.Zero; a.Kb = Vec3.Zero; a.Yaw = 0;
                a.HbA = e.Pos + new Vec3(0, .6f, 0); a.HbB = e.Pos + new Vec3(0, RT.EYE_H, 0); a.HbR = RT.EYE_R; a.Chest = e.Pos + new Vec3(0, 3.2f, 0);
                if (!a.Dead) { a.Invuln = 0; a.Qi = 0; a.Ling = a.MaxLing; a.Dry = false; a.Fly = true; a.OnGround = false; a.Stagger = 0; a.Bind = 0; a.RootT = 0; a.MoveLockT = 0; a.ShieldUp = false; }
            }
        }

        /// <summary>阵亡 / 碎眼 / 胜负。</summary>
        void RescueWatch(RescueState R)
        {
            foreach (var a in R.Party)
                if (a.Dead && _rsDeadSeen.Add(a))
                {
                    R.Fallen.Add(a.Name);
                    if (!RescueSay("ally_down", a.Name, false) && R.Squad.TryGetValue(a, out int ei) && R.Eyes[ei].Lead == a) RescueSay("lead_down", a.Name);
                }
            foreach (var e in R.Eyes) if (!e.Broken && e.A.Dead) EyeBroken(R, e);
            if (R.Boss != null && R.Boss.Dead && _rsDeadSeen.Add(R.Boss)) RescueSay(R.Collapsed ? "boss_dead_late" : "boss_dead");      // 破阵后金眼已碎, 不再喊「轰金眼」
            var me = RescueMe; if (me != null && me.Dead) return;
            if (R.EyesLeft == 0 && !R.Collapsed) RescueCollapse(R);
            if (R.Collapsed && !R.Won && RescueFoesLeft() == 0) RescueWin(R);      // 血羽会邪修与噬灵鹫全部倒下才胜
        }

        /// <summary>场上还站着的敌方(血羽会邪修 + 噬灵鹫; 不算阵眼与羽灯幻影)。</summary>
        public int RescueFoesLeft()
        {
            int n = 0;
            foreach (var a in Actors) if (a.Team == Team.Enemy && !a.Dead && !a.Gone && !a.Phantom && !IsRescueEye(a)) n++;
            return n;
        }

        /// <summary>
        /// 破阵(五眼全碎): 锁龙阵崩解, 计时停、阵罩散; 场上所有邪修(厉枭、血羽执事、守阵邪修, 含追杀 / 登船 / 驰援别眼的)被阵崩震住 RT.ROUT_STUN 秒,
        /// 噬灵鹫是妖禽, 不受。之后不再四散, 接着打(RescueRoutOrders / RescueRoutSteer)。
        /// </summary>
        void RescueCollapse(RescueState R)
        {
            R.Collapsed = true; R.CollapseT = Time; R.CollapseAt = R.Elapsed; R.PulseWarn = false;
            RescueSay("all_broken");
            R.Shocked.Clear();
            foreach (var a in Actors)
            {
                if (a.Team != Team.Enemy || a.Dead || a.Gone || a.Phantom || IsRescueEye(a) || a.Kind == "blood_bird") continue;
                R.Shocked.Add(a); Text(a.Chest, "震荡", "stun"); Burst(a.Chest, 0xb08cff, 14, 7, .5f, .6f);
            }
            R.ShockLeft = RT.ROUT_STUN; RescueShockTick(R, 0);
            _rsSortie.Clear(); if (Ship != null) Ship.Boarders.Clear();      // 不再截击、不再登船: 全体扑人
            RescueRoutOrders(R);
            DoShake(1.1f); Sfx("shatter"); SlowK = .4f; SlowT = 1.2f;
            Events.Hint("五眼尽碎——锁龙阵崩了！邪修被震住两息，趁现在杀光他们", 5f);
        }

        /// <summary>阵崩震荡: 不能行动(硬直 + 定身 + 禁身法), 每帧按剩余秒数设, 到时清零(同观星楼浑天仪的震荡 GxShockTick)。</summary>
        void RescueShockTick(RescueState R, float dt)
        {
            if (R.Shocked.Count == 0) return;
            R.ShockLeft -= dt; float left = MathF.Max(0, R.ShockLeft);
            foreach (var A in R.Shocked)
            {
                if (A.Dead) continue;
                A.Stagger = left; A.RootT = left; A.MoveLockT = left;
                if (left > 0) { A.Mv = Vec3.Zero; A.WantDash = false; A.MergeT = 0; A.CastT = MathF.Max(A.CastT, MathF.Min(left, .2f)); }
            }
            if (left <= 0) { R.Shocked.Clear(); RescueSay("rout_rally", null, false); }
        }

        /// <summary>
        /// 破阵后的双方战术(每帧刷新):
        /// 邪修不再拴在阵眼上(Leader = null)。厉枭与血羽执事(结丹)专取主角; 筑基守阵邪修就近打正道修士, 主角在 FOCUS_R 内就先打主角; 噬灵鹫谁近啄谁。
        /// 同门(含代打主角)不再按眼分队, 就近打。远了由 RescueRoutSteer 径直扑过去。
        /// </summary>
        void RescueRoutOrders(RescueState R)
        {
            var me = RescueMe; bool heroUp = me != null && !me.Dead && !me.Gone;
            foreach (var kv in _rsGuard)
            {
                var k = kv.Key; if (k.Dead || k.Gone || k.Ai == null) continue;
                k.Ai.Leader = null; k.Ai.LeashR = RT.KEEPER_WATCH;
                if (k.Kind == "blood_bird") k.Ai.Prefer = null;
                else if (k.Realm >= 2) k.Ai.Prefer = heroUp ? me.Kind : null;
                else k.Ai.Prefer = heroUp && HDist(k.Pos, me.Pos) < RT.FOCUS_R ? me.Kind : null;
            }
            foreach (var a in R.Party) if (!a.Dead && a.Ai != null) { a.Ai.Leader = null; a.Ai.Prefer = null; a.Ai.LeashR = RT.TARGET_R; }
            var hero = RescueHero; if (hero != null && !hero.Dead && hero.Ai != null) { hero.Ai.Leader = null; hero.Ai.Prefer = null; R.HeroEye = -1; }
        }

        /// <summary>破阵后 A 该扑向谁: 结丹邪修 → 主角; 其余邪修与妖禽 → 最近的正道修士(主角或同门, 不算凡人船员); 正道修士 → 最近的邪修或妖禽。</summary>
        Actor RescueRoutGoal(Actor A)
        {
            var R = Rescue; var me = RescueMe; bool heroUp = me != null && !me.Dead && !me.Gone;
            Actor best = null; float bd = 1e9f;
            void Try(Actor b) { if (b == null || b.Dead || b.Gone || b == A) return; float d = HDist(A.Pos, b.Pos); if (d < bd) { bd = d; best = b; } }
            if (A.Team == Team.Enemy)
            {
                if (A.Realm >= 2 && A.Kind != "blood_bird" && heroUp) return me;
                if (heroUp) Try(me);
                foreach (var a in R.Party) Try(a);
            }
            else foreach (var kv in _rsGuard) Try(kv.Key);
            return best;
        }

        /// <summary>破阵后的走位(AiBrain.Think 之后): 离要打的人超过 RT.ROUT_CLOSE 就径直扑过去(远了开遁), 近了交给常规 AI。</summary>
        void RescueRoutSteer(Actor A)
        {
            var R = Rescue;
            if (A.Team == Team.Player ? A != RescueHero && !R.Squad.ContainsKey(A) : !_rsGuard.ContainsKey(A)) return;      // 只管修士与守阵的邪修 / 妖禽(船员、队正照旧)
            if (A.RootT > 0) return;      // 震荡中
            var g = RescueRoutGoal(A); if (g == null) return;
            Vec3 d = g.Pos - A.Pos; d.Y = 0; float dist = d.Length; if (dist <= RT.ROUT_CLOSE) return;
            Vec3 mv = d / dist;
            if (A.Fly) { float gy = FloorAt(A.Pos.X, A.Pos.Z); float wantY = MathF.Max(g.Pos.Y + 4f, gy + 4f); mv.Y = MathUtil.Clamp((wantY - A.Pos.Y) * .3f, -1, 1); }
            A.Mv = mv.LengthSq > 1 ? mv.Normalized() : mv; A.WantDash = dist > 40f && A.Ling > A.MaxLing * .35f;
        }

        void EyeBroken(RescueState R, RescueEye e)
        {
            e.Broken = true; e.BreakT = Time;
            var c = e.Pos + new Vec3(0, 3, 0);
            Burst(c, e.Color, 70, 14, 1.3f, 1.3f); Burst(c, 0xffffff, 30, 9, .8f, .8f); Sfx("shatter"); DoShake(.9f);
            Text(c + new Vec3(0, 3, 0), e.Name + "碎", "crit");
            foreach (var k in e.Keepers) if (!k.Dead && !k.Gone) { float v = k.MaxHp * RT.BACKLASH_K; k.Hp -= v; k.Stagger = MathF.Max(k.Stagger, 2f); Text(k.Chest, "反噬", "stun"); if (k.Hp <= 0) KillActor(k); }
            foreach (var b in e.Beasts) if (!b.Dead && !b.Gone) { b.Hp -= b.MaxHp * RT.BACKLASH_K; b.Stagger = MathF.Max(b.Stagger, 2f); if (b.Hp <= 0) KillActor(b); }
            if (R.EyesLeft > 0)
            {
                if (!RescueSay("eye_break", e.Name)) Bark("林霜", e.Name + "已破！还剩" + R.EyesLeft + "处！", true);
                Events.Hint(e.Name + "已破　阵力 " + R.EyesLeft + "/5", 4f);
            }
            RescueRebalance(true);
        }

        void RescueWin(RescueState R)
        {
            R.Won = true; RescueSay("all_down");
            foreach (var a in Actors) if (a.Team == Team.Enemy && !a.Dead && !a.Gone) GoneActor(a);      // 只剩不计胜负的东西(羽灯幻影等), 收掉
            if (Script != null) foreach (var it in Script) it.Done = true;
            DoShake(.6f); EndT = 3f; SlowK = .4f; SlowT = 1.2f;
            Events.Hint("血羽会伏尽——锁龙涧之围解了", 5f);
        }

        void RescueFail(string text)
        {
            if (RescueFailed) return;
            RescueFailed = true; RescueFailText = text; Mode = GameMode.Wait;
            OnRescueFailed?.Invoke(text);
        }

        // ================= 阵法 =================
        void RescuePulse(RescueState R, float dt)
        {
            R.PulseIn -= dt;
            if (!R.PulseWarn && R.PulseIn <= RT.PULSE_WARN) { R.PulseWarn = true; if (R.Pulses == 0) RescueSay("pulse_warn"); Events.Hint("锁龙阵蓄力——落地站稳，可减半阵震！", 2.5f); }
            float drain = RT.DRAIN * R.Power * dt;
            foreach (var a in Actors)
            {
                if (a.Team != Team.Player || a.Dead || a.Gone) continue;
                a.Ling = MathF.Max(0, a.Ling - drain);
            }
            if (R.PulseIn > 0) return;
            R.PulseIn = RT.PULSE_T; R.PulseWarn = false; R.Pulses++; R.LastPulseT = Time;
            float k = RT.PULSE_HP_K * R.Power; if (k <= 0) return;
            DoShake(.7f); Sfx("stun");
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i]; if (a.Team != Team.Player || a.Dead || a.Gone || IsShipCore(a)) continue;      // 灵核不是人, 阵震打不到它
                bool ground = a.OnGround && !a.Fly;
                float v = a.MaxHp * k * (ground ? RT.PULSE_GROUND_K : 1f);
                float hp0 = a.Hp + a.Qi; a.Invuln = 0;
                if (HurtActor(a, v, a.Chest + new Vec3(0, 3, 0))) { Burst(a.Chest, 0xff4060, 8, 6, .4f, .5f); R.PulseDmg += hp0 - a.Hp - a.Qi; }
            }
        }

        /// <summary>
        /// 守阵配合: 主角进到某眼 FOCUS_R 内 → 守在该眼的守阵邪修集火主角(来破阵的结丹最危险);
        /// 否则集火本队带队的结丹(先斩领头的, 筑基弟子就乱了), 带队人不在了就谁近打谁。血羽猎手始终盯主角。
        /// </summary>
        void RescueFocus(RescueState R)
        {
            var me = RescueMe; bool heroUp = me != null && !me.Dead && !me.Gone;
            for (int i = 0; i < R.Eyes.Count; i++)
            {
                var e = R.Eyes[i]; string pref = null;
                if (!e.Broken)
                {
                    if (heroUp && HDist(me.Pos, e.Pos) < RT.FOCUS_R) pref = me.Kind;
                    else
                        foreach (var kv in R.Squad)
                            if (kv.Value == i && !kv.Key.Dead && !kv.Key.Gone && kv.Key.Realm >= 2 && HDist(kv.Key.Pos, e.Pos) < RT.FOCUS_R) { pref = kv.Key.Kind; break; }
                }
                _rsPref[i] = pref;
            }
            _rsSortie.Clear();
            foreach (var kv in _rsGuard)
            {
                var k = kv.Key; if (k.Dead || k.Gone || k.Ai == null) continue;
                bool bird = k.Kind == "blood_bird"; int post = kv.Value;
                k.Ai.Prefer = !bird && post >= 0 && post < R.Eyes.Count ? _rsPref[post] : null;      // 妖禽不听号令, 谁近啄谁
                if (bird || k.Realm >= 2 || RescueHunting(k) || ShipBoarding(k) || post < 0 || post >= R.Eyes.Count) continue;      // 登船的人听登船的令(Sim.RescueShip.cs)
                var pe = R.Eyes[post]; if (pe.Broken) continue;
                // 出阵截击: 主角飞进本眼 INTERCEPT_R 内, 筑基守阵邪修迎上去截他(半路就缠上, 不等他摸到阵眼); 结丹执事/厉枭坐镇不动
                if (heroUp && HDist(me.Pos, pe.Pos) < RT.INTERCEPT_R) { _rsSortie.Add(k); k.Ai.Leader = me; k.Ai.LeashR = 16f; k.Ai.Prefer = me.Kind; }
                else if (k.Ai.Leader == me) { k.Ai.Leader = pe.A; k.Ai.LeashR = RT.KEEPER_WATCH; }
            }
            foreach (var h in R.Hunters)
            {
                if (h.Dead || h.Gone || h.Ai == null) continue;
                if (heroUp) { h.Ai.Leader = me; h.Ai.LeashR = 16f; h.Ai.Prefer = me.Kind; }      // 只打主角身边的人(或正在打自己的人)
                else if (_rsGuard.TryGetValue(h, out int hp)) { h.Ai.Leader = R.Eyes[hp].Broken ? null : R.Eyes[hp].A; h.Ai.LeashR = RT.KEEPER_WATCH; }      // 主角倒下 / 不在场: 回本眼
            }
        }
        readonly string[] _rsPref = new string[5];
        /// <summary>正在出阵截击主角的筑基守阵邪修(每帧由 RescueFocus 重算)。</summary>
        readonly HashSet<Actor> _rsSortie = new HashSet<Actor>();

        /// <summary>有没有正道修士(含主角)在攻这一眼。</summary>
        bool RescueContested(RescueState R, RescueEye e)
        {
            if (e.Broken) return false;
            var me = RescueMe; if (me != null && !me.Dead && !me.Gone && HDist(me.Pos, e.Pos) < RT.FOCUS_R) return true;
            foreach (var a in R.Party) if (!a.Dead && !a.Gone && HDist(a.Pos, e.Pos) < RT.FOCUS_R) return true;
            return false;
        }

        /// <summary>
        /// 守阵邪修互相驰援(与同门的重新分队对称): 来攻本眼的那队打光了(或本眼已碎)时, 筑基守阵邪修赶去最近一处正在被攻的阵眼;
        /// 结丹执事 / 厉枭始终坐镇本眼; 本眼一有人来攻就回防。妖禽不离本眼。
        /// </summary>
        void RescueKeeperPosts(RescueState R)
        {
            for (int i = 0; i < R.Eyes.Count; i++) _rsHot[i] = RescueContested(R, R.Eyes[i]);
            foreach (var e in R.Eyes)
            {
                bool quiet = e.Broken || !_rsHot[e.I] && R.SquadAlive(e.I) == 0 && Time - e.HitT > 4f;      // 来攻这一眼的那队已打光
                for (int k = 0; k < e.Keepers.Count; k++)
                {
                    var a = e.Keepers[k]; if (a.Dead || a.Gone || a.Ai == null || k == 0 && !e.Broken || RescueHunting(a) || ShipBoarding(a)) continue;      // 0 号 = 结丹执事/厉枭, 不离眼
                    int post = e.I;
                    if (quiet)
                    {
                        float bd = 1e9f; int best = -1;
                        foreach (var o in R.Eyes) { if (o == e || o.Broken || !_rsHot[o.I]) continue; float d = HDist(a.Pos, o.Pos); if (d < bd) { bd = d; best = o.I; } }
                        if (best >= 0) post = best;
                    }
                    _rsGuard[a] = post; a.Ai.Leader = R.Eyes[post].Broken ? null : R.Eyes[post].A;
                }
            }
        }
        readonly bool[] _rsHot = new bool[5];

        void RescueSpawnTick(RescueState R, float dt)
        {
            bool any = false;
            foreach (var e in R.Eyes)
            {
                if (e.Broken) continue;
                e.SpawnT -= dt; if (e.SpawnT > 0) continue;
                e.SpawnT = RT.SPAWN_T;
                if (e.BeastsAlive >= RT.BEAST_CAP) continue;
                var m = SpawnRescueBeast(e, e.Beasts.Count); EnsurePools(m); Burst(e.Pos + new Vec3(0, 5, 0), e.Color, 24, 8, .7f, .9f); any = true;
            }
            if (any) { EAlive = Count(Team.Enemy); RescueSay("beast_spawn", null, false); }
        }

        /// <summary>阵罩: 正道修士(含主角)出不去, 也飞不出半球顶。</summary>
        void RescueDome(RescueState R)
        {
            float R0 = RT.DOME_R - 2f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i]; if (a.Team != Team.Player || a.Dead || a.Gone) continue;
                float r = MathF.Sqrt(a.Pos.X * a.Pos.X + a.Pos.Z * a.Pos.Z);
                if (r > R0) { a.Pos.X *= R0 / r; a.Pos.Z *= R0 / r; r = R0; }
                float top = SuolongGorge.DomeTop(r) - 2f;
                if (a.Pos.Y > top) { a.Pos.Y = top; if (a.Vel.Y > 0) a.Vel.Y = 0; }
            }
        }

        // ================= 分队 =================
        static float Might(Actor a) => a.Realm >= 2 ? 3f : 1f;

        /// <summary>每眼敌我战力(敌 = 守卫 + 妖兽×.6 + 阵眼剩余气血×2)。</summary>
        void RescueForces(RescueState R, float[] foe, float[] ally)
        {
            var me = RescueMe;
            for (int i = 0; i < R.Eyes.Count; i++)
            {
                var e = R.Eyes[i]; float f = 0;
                if (!e.Broken)
                {
                    foreach (var k in e.Keepers) if (!k.Dead && !k.Gone) f += Might(k);
                    foreach (var b in e.Beasts) if (!b.Dead && !b.Gone) f += .6f;
                    f += e.HpK * 2f;
                }
                foe[i] = f; ally[i] = 0;
            }
            foreach (var kv in R.Squad) if (!kv.Key.Dead && !kv.Key.Gone) ally[kv.Value] += Might(kv.Key);
            if (me != null && !me.Dead)
            {
                int near = -1; float nd = RT.HERO_NEAR;
                foreach (var e in R.Eyes) { if (e.Broken) continue; float d = HDist(me.Pos, e.Pos); if (d < nd) { nd = d; near = e.I; } }
                if (near >= 0) ally[near] += 3f;
            }
        }

        readonly float[] _rsFoe = new float[5], _rsAlly = new float[5];
        readonly List<Actor> _rsMove = new List<Actor>();

        /// <summary>
        /// 重新分队: 碎眼的人转去最吃紧的阵眼(敌/我 最大); 某眼的队打光(≤1 人)而眼未碎 → 从最宽裕(≥4 人)的队抽两人。
        /// 最后刷新每人的目标偏好与拴绳(Leader = 阵眼)。
        /// </summary>
        void RescueRebalance(bool force)
        {
            var R = Rescue; if (R == null || R.Eyes.Count == 0) return;
            var foe = _rsFoe; var ally = _rsAlly; RescueForces(R, foe, ally);
            int Neediest(int skip)
            {
                int best = -1; float bs = -1;
                for (int i = 0; i < R.Eyes.Count; i++) { if (R.Eyes[i].Broken || i == skip) continue; float s = foe[i] / (ally[i] + 1f); if (s > bs) { bs = s; best = i; } }
                return best;
            }
            // 1) 碎眼 → 转队
            _rsMove.Clear(); foreach (var kv in R.Squad) if (R.Eyes[kv.Value].Broken && !kv.Key.Dead) _rsMove.Add(kv.Key);
            foreach (var a in _rsMove)
            {
                int to = Neediest(-1); if (to < 0) break;
                ally[R.Squad[a]] -= Might(a); R.Squad[a] = to; ally[to] += Might(a); R.Reassigns++;
            }
            if (_rsMove.Count > 0 && Neediest(-1) >= 0) RescueSay("reassign", R.Eyes[Neediest(-1)].Name, false);
            // 2) 打光的队 → 补人
            for (int i = 0; i < R.Eyes.Count; i++)
            {
                var e = R.Eyes[i]; if (e.Broken || R.SquadAlive(i) > 1) continue;
                int donor = -1, dn = 3;
                for (int j = 0; j < R.Eyes.Count; j++) { if (j == i || R.Eyes[j].Broken) continue; int n = R.SquadAlive(j); if (n > dn) { dn = n; donor = j; } }
                if (donor < 0) continue;
                _rsMove.Clear(); foreach (var kv in R.Squad) if (kv.Value == donor && !kv.Key.Dead && kv.Key != R.Eyes[donor].Lead && kv.Key.Realm < 2) _rsMove.Add(kv.Key);
                _rsMove.Sort((x, y) => HDist(x.Pos, e.Pos).CompareTo(HDist(y.Pos, e.Pos)));
                for (int k = 0; k < 2 && k < _rsMove.Count; k++) { R.Squad[_rsMove[k]] = i; R.Reassigns++; }
                if (_rsMove.Count > 0) RescueSay("squad_wiped", e.Name, false);
            }
            // 3) AI 代打主角: 挑最吃紧的阵眼(眼碎了再挑)
            var hero = RescueHero;
            if (hero != null && !hero.Dead && (R.HeroEye < 0 || R.Eyes[R.HeroEye].Broken))
            {
                RescueForces(R, foe, ally); int best = -1; float bs = -1;
                for (int i = 0; i < R.Eyes.Count; i++)
                {
                    if (R.Eyes[i].Broken) continue;
                    float s = foe[i] / (ally[i] + 1f) - HDist(hero.Pos, R.Eyes[i].Pos) * .004f;
                    if (i == 0 && R.EyesLeft > 1) s -= 1f;      // 金眼(阵主坐镇)交给林霜, 别处都破了再去
                    if (s > bs) { bs = s; best = i; }
                }
                R.HeroEye = best;
            }
            // 4) 目标偏好 / 拴绳
            foreach (var kv in R.Squad) RescueOrders(R, kv.Key, kv.Value, R.Breakers.Contains(kv.Key));
            if (hero != null && hero.Ai != null && R.HeroEye >= 0)
            {   // 代打主角像玩家那样直扑阵眼(阵眼不经打), 守卫和猎手扑上来再回手
                var he = R.Eyes[R.HeroEye]; hero.Ai.Leader = he.Broken ? null : he.A; hero.Ai.LeashR = RT.TARGET_R; hero.Ai.Prefer = he.Broken ? null : he.A.Kind;
            }
        }

        void RescueOrders(RescueState R, Actor a, int eye, bool breaker)
        {
            if (a.Ai == null || a.Dead) return;
            var e = R.Eyes[eye];
            a.Ai.Leader = e.Broken ? null : e.A; a.Ai.LeashR = RT.TARGET_R;
            // 阵眼没有护罩, 可守卫在旁边时谁轰阵眼谁就挨集火: 同门先斩守卫, 只剩一名守卫时破阵手才转去轰眼; 守卫死光全队轰眼。
            a.Ai.Prefer = e.Broken ? null : (!e.Guarded || breaker && e.KeepersAlive <= 1) ? e.A.Kind : "rescue_keeper" + eye;
        }

        /// <summary>离 Actor 最近的未碎阵眼(HUD 用)。</summary>
        public RescueEye RescueNearestEye(Vec3 p)
        {
            if (Rescue == null) return null; RescueEye best = null; float bd = 1e9f;
            foreach (var e in Rescue.Eyes) { if (e.Broken) continue; float d = HDist(p, e.Pos); if (d < bd) { bd = d; best = e; } }
            return best;
        }

        // ================= 伤害 =================
        /// <summary>HookIncomingDamage: 阵眼自己结算(不吃无敌帧/击退; 返回 0 让 HurtActor 不再处理)。</summary>
        float RescueDamage(Actor B, float dmg, Vec3 from)
        {
            if (Rescue != null && IsShipCore(B)) return ShipCoreDamage(B, dmg, from);      // 飞舟灵核(Sim.RescueShip.cs)
            if (Rescue == null || !IsRescueEye(B)) return dmg;
            if (B.Dead || !RescueOn) return 0;
            RescueEye e = null; foreach (var x in Rescue.Eyes) if (x.A == B) e = x;
            if (e == null || e.Broken) return 0;
            float v = dmg; if (v <= 0) return 0;      // 阵眼没有护罩: 打到就吃满
            B.Hp -= v; e.HitT = Time;
            string txt = v >= 1 ? ((int)MathUtil.JsRound(v)).ToString() : v.ToString("0.0");
            Text(from, txt, v >= 20 ? "crit" : "dmg"); Burst(from, e.Color, 8, 6, .35f, .5f);
            if (Rng.Next() < .3f) Sfx("hit");
            if (B.Hp <= 0) { B.Hp = 0; KillActor(B); }
            return 0;
        }

        // ================= 不走 AI / 走位 =================
        /// <summary>UpdateEnemies: 阵眼不走 AI 也不移动(返回 true = 跳过)。</summary>
        bool RescueStatic(Actor A) => Rescue != null && (IsRescueEye(A) || IsShipCore(A));

        /// <summary>AiBrain.Think 之后: 修士离本队阵眼太远就径直赶去; 守卫/妖兽被拴在本眼附近。</summary>
        void RescueSteer(Actor A, float dt)
        {
            if (!RescueOn || A.IsPlayer || A.Ai == null || A.Dead || A.Gone) return;
            var R = Rescue; if (R.Won) return;
            if (R.Collapsed) { RescueRoutSteer(A); return; }      // 破阵后不再按眼拴人
            int eye; float leash;
            if (A.Team == Team.Player)
            {
                if (A == RescueHero) eye = R.HeroEye; else if (!R.Squad.TryGetValue(A, out eye)) return;
                leash = RT.LEASH_ALLY;
            }
            else
            {
                bool sortie = _rsSortie.Contains(A);
                if (sortie || RescueHunting(A))
                {   // 追杀主角的执事 / 出阵截击的守阵邪修: 离主角远了就径直追过去(遁光), 近了交给常规 AI
                    var me = RescueMe; if (me == null || me.Dead || me.Gone) return;
                    Vec3 dh = me.Pos - A.Pos; dh.Y = 0; float dd = dh.Length; if (dd <= (sortie ? 12f : 18f)) return;
                    Vec3 mh = dh / dd;
                    if (A.Fly) { float gy = FloorAt(A.Pos.X, A.Pos.Z); float wantY = MathF.Max(me.Pos.Y + 4f, gy + 4f); mh.Y = MathUtil.Clamp((wantY - A.Pos.Y) * .3f, -1, 1); }
                    A.Mv = mh.LengthSq > 1 ? mh.Normalized() : mh; A.WantDash = dd > 40f && A.Ling > A.MaxLing * .35f;
                    return;
                }
                if (ShipBoarding(A)) { ShipBoarderSteer(A); return; }      // 登船拆器械 / 打灵核(Sim.RescueShip.cs)
                if (!_rsGuard.TryGetValue(A, out eye)) return;
                if (R.Eyes[eye].Broken) return;
                leash = A.Kind == "blood_bird" ? RT.LEASH_BEAST : RT.LEASH_KEEPER;
                if (A.Target != null && A.Target.Chest.DistanceSq(R.Eyes[eye].Pos) < (leash + 10) * (leash + 10)) leash += 8;      // 追打阵眼边上的人可多追几步
            }
            if (eye < 0) return;
            var e = R.Eyes[eye]; if (e.Broken && A.Team == Team.Player) return;
            Vec3 d = e.Pos - A.Pos; d.Y = 0; float dist = d.Length;
            if (dist <= leash) return;
            Vec3 mv = d / dist;
            if (A.Fly) { float gy = FloorAt(A.Pos.X, A.Pos.Z); float wantY = MathF.Max(e.Pos.Y + 6f, gy + 4f); mv.Y = MathUtil.Clamp((wantY - A.Pos.Y) * .3f, -1, 1); }
            A.Mv = mv.LengthSq > 1 ? mv.Normalized() : mv;
            A.WantDash = A.Team == Team.Player && dist > leash + 18f && A.Ling > A.MaxLing * .35f;
        }
    }
}
