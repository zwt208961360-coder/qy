using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道 · 雾都线第四章 evil_hunt「断云谷 · 趁火打劫」(场景 beast_valley, 设计见 Docs/SETTINGS_邪道第四章.md, 数值见 E4)。
    // 三方混战: 撼山兕(Team.Wild, 谁都打) / 青云围猎队(裴云舒 + 六名筑基, Team.Enemy, 复用正道第四章的兽与 AI) / 墨寒 + 屠九 + 血羽鸦(Team.Player)。
    // 开局即收官: 撼山兕玄甲尽碎、困在阵中只剩一口气(START_HP_K), 正道七人围着它收割(不再破围奔逃); 墨寒一行伏在谷西的岚气里。
    // 潜伏: 正道的神识/肉眼按距离、雾、蛰伏累积"察觉"(Suspicion), 满了即暴露(Exposed), 此前正道看不见他们(Evil4Masked)。
    // 动旗(可选): 墨寒落地站在困兽旗座上 TAINT_T 秒 → 血煞印污旗座, 困兽阵破 —— 正道收割变慢, 但正道起了警觉。
    // 主目标: 兽死后妖丹出体 → 墨寒站到丹旁读条 PLAYER_CHAN_T 秒(挨打减半)取丹 → 携丹飞到西岭垭口(Exit), 在垭口撑住 EXIT_HOLD 秒等雾都接应开雾门即胜。
    // 携丹不减速; 追兵(E4.Chasers / Evil4Chaser, 现为全队)吞丹回灵、腾空疾追; 在垭口每挨一下, 雾门进度倒退 HOLD_HIT_LOSS 秒。
    // 失败: 墨寒战死 / 裴云舒(或接替的正道弟子)先读完 RIGHT_CHAN_T 秒收走妖丹。
    // 钩子: UpdateHunt 末尾(UpdateEvil4) / CanSee(Evil4Masked) / HookIncomingDamage(Evil4Damage) / AiFlee(AiEvil4 → Evil4Think) / StartEvilFight(StartEvil4)。

    /// <summary>邪道第四章数值(静态字段: 离线模拟可改)。</summary>
    public static class E4
    {
        // 平衡(2026-12-04 二次, Evil4BalanceTests, 普通玩家机器人技能 .7, 160 种子): 胜率 57%(91/160); 败因: 裴云舒封丹 32、夺丹时战死 20、携丹途中战死 17。
        // 同境界白板一致(2026-12-04 二次调整): 已删正道打兽伤害倍率 PARTY_DMG_K(.35) 与开局气血灵力比例 PARTY_HP_K, 裴云舒不再升到结丹圆满(与正道第四章同一场围猎: 结丹中期);
        // 撼山兕(妖兽, 非修士)与正道第四章同一气血上限(旧 BEAST_HP_K .62 已删), 濒死程度改由 START_HP_K 表达。
        /// <summary>开局兽身余血比例(濒死; 正道约 8~13 秒收割完) / 兽招伤害倍率(血快流干了; 妖兽, 非修士)。</summary>
        public static float START_HP_K = .32f, BEAST_DMG_K = .6f;
        /// <summary>墨寒的风雨楼功法层数(≥4 = 高级; 与第三章古修洞府相同)。</summary>
        public static int HERO_GONGFA = 4;
        /// <summary>兽的破围线: 濒死的兽已无力破围, 只在阵中困兽犹斗(给一个到不了的极小值)。</summary>
        public const float NO_BREAKOUT = .0001f;
        /// <summary>开局时撼山兕所在(谷心偏北, 困兽阵内; 面朝南)。</summary>
        public static readonly Vec3 BeastAt = new Vec3(0, 0, -24);
        /// <summary>夺丹刹那屠九撒血雾遮眼的秒数(屠九须活着)。</summary>
        public static float VEIL_T = 3f;
        /// <summary>雾都接应在垭口开雾门所需的秒数: 携丹的墨寒须在垭口 EXIT_R 米内撑住这么久(离开则进度缓退)。</summary>
        public static float EXIT_HOLD = 15f;
        /// <summary>在垭口等雾门时每挨一下, 进度倒退的秒数(追兵赶到就得先把他们打退)。</summary>
        public static float HOLD_HIT_LOSS = 2f;
        // ---- 察觉 ----
        /// <summary>每名正道修士贴脸时每秒增加的察觉; 无人察觉时每秒回落。</summary>
        public static float SUS_RATE = .55f, SUS_DECAY = .07f;
        /// <summary>肉眼距离(蛰伏也躲不过); 岚气 / 自家聚云中神识距离倍率; 正道正与巨兽缠斗时的分心倍率; 旗座被污后的警觉倍率。</summary>
        public static float EYE_R = 16f, FOG_K = .42f, MIST_K = .35f, BUSY_K = .6f, ALERT_K = 1.35f;
        /// <summary>偷打撼山兕的动静: 每点伤害折算的察觉 / 单次上下限 / 正道在 NOISE_R 米内才算听得真切。</summary>
        public static float NOISE_PER_DMG = 1f / 160f, NOISE_MIN = .01f, NOISE_MAX = .1f, NOISE_R = 70f;
        // ---- 动旗 ----
        public static float TAINT_T = 2.5f, TAINT_REACH = 4.6f, TAINT_NOISE = .25f, TAINT_NOISE_R = 55f;
        // ---- 妖丹 ----
        public static float DAN_REACH = 4.5f, PLAYER_CHAN_T = 3.5f, RIGHT_CHAN_T = 3.5f, CHAN_HIT_K = .5f;      // 裴云舒就在兽旁, 封丹与墨寒取丹一样快: 得先打断她
        // ---- 同伴 ----
        /// <summary>墨寒对兽造成的仇恨超过此值 = 动手了, 同伴跟着出手。</summary>
        public static float ENGAGE_THREAT = 25f;
        /// <summary>暴露后仍在收割巨兽 / 守尸的正道只顾得上这么近(米)的墨寒一行。</summary>
        public static float FOCUS_R = 18f;
        /// <summary>兽死后冲着墨寒来 / 夺丹后追出谷的正道(Kind; 不在名单上的守尸救伤)。现为全队七人。</summary>
        public static string[] Chasers = { "lin", "liaochen", "liaoyin", "chengyao", "wenxu", "junior", "duheng" };
        /// <summary>
        /// 本章围猎队的显示名(按 Kind; 不同剧情线不重名): 复用正道第四章的编成与 AI, 但人换成另一队青云 / 心灯庙弟子。
        /// 领队 LeadName(结丹中期, 取丹人) + 青云四名筑基 + 心灯庙两名筑基僧。
        /// </summary>
        public const string LeadName = "裴云舒";
        public static readonly Dictionary<string, string> PartyNames = new Dictionary<string, string>
        {
            ["lin"] = LeadName, ["junior"] = "孟启", ["wenxu"] = "钟岩", ["chengyao"] = "唐蓁", ["duheng"] = "邵平", ["liaochen"] = "净海", ["liaoyin"] = "净山",
        };
        /// <summary>追兵离墨寒超过这么远(米)就只顾腾空疾追(不出手), 追近了再交回战斗 AI。</summary>
        public static float CHASE_R = 30f;
        /// <summary>妖丹被夺时追兵吞丹回灵到的灵力比例(否则苦战一场的筑基灵力见底, 遁不起来)。</summary>
        public static float CHASE_LING = 1f;
        // ---- 地形 ----
        public static float EXIT_R = 22f;
        /// <summary>西岭垭口(雾都接应处, 也是一行人的来路) / 墨寒潜伏起点(谷西岚气, 离兽约 70 米)。Core 坐标(北 = -z)。</summary>
        public static Vec3 Exit = new Vec3(-100, 0, 170);      // 西南岭肩(地面约 87 米), 离兽死处约 220 米
        public static readonly Vec3 LurkSpawn = new Vec3(-70, 0, -30);
        /// <summary>谷中岚气(低处浓雾, 离地 FOG_H 米内算在雾中): (x, z, 半径)。</summary>
        public static readonly (float X, float Z, float R)[] Fog =
        {
            (-92, -60, 20), (-70, -32, 17), (-58, -92, 19), (-30, -128, 18), (-84, 6, 16), (34, -112, 18), (72, -40, 17), (-18, -80, 13), (60, 30, 15),
        };
        public static float FOG_H = 12f;
    }

    public sealed class Evil4State
    {
        /// <summary>察觉 0..1(满 = 暴露) / 本帧察觉增速(HUD) / 察觉最重的正道修士。</summary>
        public float Suspicion, Gain; public Actor Watcher;
        public bool Exposed; public float ExposedT = -99; public string ExposedBy = "";
        /// <summary>旗座被污、正道起了警觉(察觉加快)。</summary>
        public bool Alert; public int Taints;
        public bool DanOut, DanTaken, DanLost, Escaped; public Vec3 DanPos; public float PlayerChan, RightChan, DanOutT = -99, DanTakenT = -99;
        public Actor Harvester;
        public Actor Tujiu, Crow; public readonly List<Actor> Allies = new List<Actor>();
        /// <summary>死在墨寒一行手里的正道 / 阵亡的同伴(名字)。</summary>
        public readonly List<string> KilledByUs = new List<string>(), AlliesLost = new List<string>();
        public bool SeenBeforeGrab => Exposed && (!DanTaken || ExposedT < DanTakenT - .01f);
        public bool HarvestWarned, AlliesOut, HoldSaid, NearSaid, SenseTipSaid;
        /// <summary>夺丹时屠九的血雾遮眼持续到(Sim.Time)。</summary>
        public float VeilUntil = -99;
        /// <summary>在垭口等接应开雾门的进度(秒, 满 E4.EXIT_HOLD 即脱身)。</summary>
        public float HoldT;
        /// <summary>夺丹后的追杀喊话节拍(Sim.Time)。</summary>
        public float ChaseBarkT = -99;
    }

    public partial class Sim
    {
        public const string Evil4Kind = "evil_hunt";
        /// <summary>第三章胜利后解锁第四章(Game 层存档键)。</summary>
        public const string EvilUnlock4Key = "QY_EVIL_UNLOCK4";
        public Evil4State Evil4;
        /// <summary>邪道第四章台词(evil4_lines.json); 正道一方的喊话仍取 Story4。</summary>
        public StoryLines StoryE4;
        public bool Evil4On => Evil4 != null && Hunt != null && Hunt.Rival && FightKind == Evil4Kind;
        readonly Dictionary<Actor, float> _e4UsHit = new Dictionary<Actor, float>();
        readonly HashSet<Actor> _e4Dead = new HashSet<Actor>();
        float _e4HintT = -99;

        public static bool InValleyFog(Vec3 p, float ground)
        {
            if (p.Y - ground > E4.FOG_H) return false;
            foreach (var f in E4.Fog) { float dx = p.X - f.X, dz = p.Z - f.Z; if (dx * dx + dz * dz < f.R * f.R) return true; }
            return false;
        }

        // ================= 开战 =================
        bool StartEvil4()
        {
            FightKind = Evil4Kind; Sandbox = false; Spar = false;
            RemoveEnemies();
            LoadScene(HuntScene); if (!(Env is ValleyEnv)) Env = new ValleyEnv();
            ResetEdgeThought(); Mortals.Clear(); Junior = null;
            EvilAlarm = false; EvilFailed = false; EvilFailText = ""; EvilHan = EvilSu = EvilMonk = null; EvilTargets.Clear(); EvilLamp = null;
            HuntFailed = false; HuntFailText = ""; _breathT.Clear(); _huntDeadSeen.Clear(); _huntHintT = -99; _e4UsHit.Clear(); _e4Dead.Clear(); _e4HintT = -99;
            SwapEvilStories();

            var P = EnsureMohan();
            SetupMohan(P, 2, 3, E4.HERO_GONGFA);    // 结丹圆满(洞府夺宝之后), 风雨楼功法 E4.HERO_GONGFA 层
            EnemyRealm = 2;

            var H = SetupHuntBeast(new HuntState { BeastTeam = Team.Wild, PartyTeam = Team.Enemy, Rival = true, DmgK = E4.BEAST_DMG_K, EnrageK = E4.NO_BREAKOUT });
            SpawnHuntParty(H);
            foreach (var a in H.Party) if (E4.PartyNames.TryGetValue(a.Kind, out var nm)) a.Name = nm;      // 换成本章自己的围猎队(与正道线不重名)
            Evil4EndGame(H);
            H.OnPartHit = Evil4PartHit;
            var E = Evil4 = new Evil4State();

            // —— 墨寒一行: 西坡岚气里 ——
            var sp = E4.LurkSpawn; float gy = FloorAt(sp.X, sp.Z);
            var tu = new ActorSpec { Kind = "tujiu", Name = "屠九", Team = Team.Player, Realm = 2, Stage = 0, Evil = true, Look = "guishou", HbR = .5f, X = sp.X - 3, Y = FloorAt(sp.X - 3, sp.Z + 3), Z = sp.Z + 3,
                Loadout = Sects.LoadoutOf("wudu"), Gongfa = Sects.GongfaOf("wudu", 2),
                Ai = new AiState { Skill = .72f, Sense = true, CanFly = true, Want = 12, AtkMin = 1.6f, AtkMax = 2.9f, Aggr = 1f, WaveP = 0, BeamP = .6f, PalmP = .3f, DefP = .8f, MistUse = true } };
            tu.Loadout.Yudeng = false;
            var T1 = SpawnUnit(tu); Sects.Apply(T1, "wudu", 2); T1.Loadout.Yudeng = false; EnsurePools(T1); ApplyRealm(T1); ResetActor(T1);
            T1.Fly = false; T1.OnGround = true; T1.Pos = new Vec3(tu.X, tu.Y, tu.Z); UpdateBoxes(T1);
            var crow = new ActorSpec { Kind = "blood_bird", Name = "血羽鸦", Team = Team.Player, Realm = 2, Stage = 0, Evil = true, Fly = true, Look = "blood_crow", HbR = .72f, X = sp.X + 3, Y = gy + 5, Z = sp.Z + 2,
                Loadout = new Loadout { Swords = 0, Orb = 4, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false, Pofog = 0 },
                Ai = new AiState { Skill = .8f, Sense = true, CanFly = true, WantFly = true, Want = 10, AtkMin = 2.2f, AtkMax = 3.8f, Aggr = 1f, WaveP = 0, BeamP = 0, PalmP = 0, DefP = .35f } };
            var C1 = SpawnUnit(crow);
            E.Tujiu = T1; E.Crow = C1; E.Allies.Add(T1); E.Allies.Add(C1);
            HuntPlace();

            ResetActor(P); P.Q = null; P.ShieldHeld = P.JadeHeld = P.QiHeld = false; Assist = true;
            P.Pos = new Vec3(sp.X, gy, sp.Z); P.Fly = false; P.OnGround = true;
            float yaw = MathUtil.LookYaw(-sp.X, -sp.Z); P.Yaw = yaw; P.Input.CamYaw = yaw + MathF.PI; P.Input.CamPitch = -.08f; UpdateBoxes(P);
            Group = false; HasFoes = true; EAlive = Count(Team.Enemy); EndT = 99f;      // 结算由 Evil4Escape 放行
            Mode = GameMode.Fight; Ready = 3f; FightT = 0; BarkLast = -99;
            // 开场: 正道收割的喊杀 + 墨寒一行两句(短), 之后各凭本事
            var sc = new List<ScriptedBark>(); var st = StoryE4?.Bark("start");
            if (st != null) for (int i = 0; i < st.Count; i++) sc.Add(new ScriptedBark { T = .3f + i * 2.6f, Who = st[i].Who, Text = st[i].Text });
            Script = sc;      // 开场目标只在 HUD 目标栏显示一行, 不再另弹提示
            return true;
        }

        /// <summary>
        /// 开局即收官: 四块玄甲已碎、困兽阵已成, 兽身只剩 START_HP_K 的气血, 不再破围(EnrageK 极小), 在阵中困兽犹斗;
        /// 正道七人(与正道第四章同一名单、同一境界)散在兽身两侧与身后收割。只改 HuntState 字段与站位, 不动 Sim.Hunt 的逻辑。
        /// </summary>
        void Evil4EndGame(HuntState H)
        {
            var bp = E4.BeastAt; H.Pos = new Vec3(bp.X, GroundY(bp), bp.Z); H.Yaw = 0;
            foreach (var p in H.Plates) { p.A.Hp = 0; p.A.Dead = true; p.Broken = true; }      // 甲早碎了(不走 PlateBroken: 不出破甲踉跄与喊话)
            H.Body.Hp = H.Body.MaxHp * E4.START_HP_K;
            H.Phase = 2; H.Lured = true; H.Gap = 1.2f; H.CdRoar = 20f; H.CdBreath = 4f; H.CdThrow = 3f;
            foreach (var f in H.Flags) { f.Planted = true; f.Progress = 1; f.Assigned = null; f.Planter = null; }
            H.Formation = true; H.BarrierHp = HB.BARRIER_HITS;
            H.CanCharge = false; H.CanLeap = false;      // 腿被锁链缠着、血也快流干了: 冲不动、跳不起, 只剩原地的踏、甩、吐息、掷石
            // 围猎队: 散在兽身两侧与身后(不站兽首前), 人人盯兽身
            int n = H.Party.Count;
            for (int i = 0; i < n; i++)
            {
                var a = H.Party[i];
                float ang = MathF.PI * .42f + i * (MathF.PI * 1.16f / Math.Max(1, n - 1));      // 兽面朝南(+z): 从东侧绕过身后到西侧
                float r = a.Kind == "lin" ? 17f : 19f + (i % 2) * 3f;
                float x = H.Pos.X + MathF.Sin(ang) * r, z = H.Pos.Z + MathF.Cos(ang) * r;
                a.Pos = new Vec3(x, FloorAt(x, z), z); a.Fly = false; a.OnGround = true; a.Vel = Vec3.Zero;
                a.Yaw = MathUtil.LookYaw(H.Pos.X - x, H.Pos.Z - z);
                if (a.Ai != null) a.Ai.Prefer = "hunt_beast";
                UpdateBoxes(a);
            }
        }

        bool E4Say(string key, string arg = null, bool force = true)
        {
            var src = StoryE4?.Bark(key); if (src == null || src.Count == 0 || Mode != GameMode.Fight) return false;
            var pool = new List<DialogueLine>();
            foreach (var l in src) if (SpeakerPresent(l.Who) && l.Who != arg) pool.Add(l);
            if (pool.Count == 0) return false;
            var pick = pool[Rng.Int(pool.Count)];
            return Bark(pick.Who, arg != null ? pick.Text.Replace("{0}", arg) : pick.Text, force);
        }
        void E4Hint(string text, float t, float gap = 0) { if (gap > 0 && Time - _e4HintT < gap) return; _e4HintT = Time; Events.Hint(text, t); }

        // ================= 每帧(UpdateHunt 末尾) =================
        void UpdateEvil4(float dt)
        {
            var E = Evil4; var H = Hunt; if (E == null) return;
            if (!E.Escaped) EndT = MathF.Max(EndT, 99f);
            if (Mode != GameMode.Fight || Ready > 0 || EvilFailed) return;
            var P = Player; if (P == null || P.Dead) return;
            // —— 阵亡 ——
            foreach (var a in H.Party)
                if (a.Dead && _e4Dead.Add(a) && _e4UsHit.TryGetValue(a, out float ht) && Time - ht < 5f) E.KilledByUs.Add(a.Name);
            foreach (var a in E.Allies)
                if (a.Dead && _e4Dead.Add(a)) { E.AlliesLost.Add(a.Name); if (!E4Say("ally_down_" + a.Name)) Bark("墨寒", a.Name + "……", true); }
            if (!E.Exposed) SuspicionTick(dt);
            if (!E.AlliesOut && Evil4AlliesEngaged)
            {
                // 同伴动手: 聚云散去(否则雾都的人会缩在自家云里不出来), 先盯兽身
                E.AlliesOut = true;
                foreach (var m in Mists) if (m.On && m.Live && m.Team == Team.Player && m.Owner != null && !m.Owner.IsPlayer) m.Life = MathF.Min(m.Life, .8f);
                foreach (var a in E.Allies) if (a.Ai != null) a.Ai.Prefer = H.Dead ? "lin" : "hunt_beast";
                if (E.Tujiu != null) E.Tujiu.Loadout.Mist = false;      // 屠九不再起云自藏, 出雾厮杀
                if (!H.Dead && !E.DanTaken) E4Say("allies_strike");
            }
            if (E.AlliesOut && H.Dead) foreach (var a in E.Allies) if (a.Ai != null && a.Ai.Prefer == "hunt_beast") a.Ai.Prefer = "lin";
            TaintTick(dt);
            // —— 兽将死: 提醒一次(兽身气血不足开局的一半) ——
            if (!H.Dead && !E.NearSaid && H.Body.Hp < H.Body.MaxHp * E4.START_HP_K * .45f)
            { E.NearSaid = true; E4Say("near_death"); E4Hint("兽快断气了，摸近些", 4f); }
            // —— 妖丹 ——
            if (H.Dead && !E.DanOut)
            {
                E.DanOut = true; E.DanOutT = Time;
                var dp = BeastLocal(9f, 0, 4f); dp.Y = GroundY(dp) + 1.4f; E.DanPos = dp;
                Burst(dp, 0xffd060, 50, 9, 1.4f, 1f); Sfx("cue");
                foreach (var a in H.Party) if (!a.Dead && a.Ai != null) a.Ai.Prefer = Evil4Chaser(a) ? "player" : null;      // 兽已死: 裴云舒、净海冲着抢丹的人来(未暴露前仍看不见), 筑基弟子收拢伤者
                E4Say("dan_out"); E4Hint("妖丹出体！落地站到旁边取丹，挨打会打断", 6f);
            }
            if (E.DanOut && !E.DanTaken && !E.DanLost) DanTick(P, dt);
            if (E.DanTaken && !E.Escaped) ExitTick(P, dt);
        }

        // —— 携丹脱身: 追兵喊话 / 垭口等接应开雾门 ——
        void ExitTick(Actor P, float dt)
        {
            var E = Evil4;
            if (Time - E.ChaseBarkT > 11f && Time - E.DanTakenT > 4f)
            {
                Actor near = null; float nd = 60f;
                foreach (var a in Hunt.Party) if (!a.Dead && !a.Gone && Evil4Chaser(a)) { float d = a.Chest.DistanceTo(P.Chest); if (d < nd) { nd = d; near = a; } }
                if (near != null) { E.ChaseBarkT = Time; E4Say("chase", null, false); }
            }
            bool at = FlatDist(P.Pos, E4.Exit) < E4.EXIT_R;
            if (at)
            {
                if (!E.HoldSaid) { E.HoldSaid = true; E4Say("hold"); E4Hint("在光圈里撑住 " + (int)MathF.Ceiling(E4.EXIT_HOLD) + " 秒，等雾门开", 4f); Sfx("cue"); }
                E.HoldT += dt;
                if (E.HoldT >= E4.EXIT_HOLD) Evil4Escape(P);
            }
            else if (E.HoldT > 0)
            {
                E.HoldT = MathF.Max(0, E.HoldT - dt * .5f);
                E4Hint("出了光圈，雾门在合拢", 2.5f, 6f);
            }
        }

        // —— 察觉 ——
        void SuspicionTick(float dt)
        {
            var E = Evil4; var H = Hunt; float gain = 0, best = 0; Actor who = null;
            bool busy = !H.Dead && !H.Enraged;
            foreach (var O in H.Party)
            {
                if (O.Dead || O.Gone) continue;
                float sr = SenseRange(O), att = (busy ? E4.BUSY_K : 1f) * (O.Kind == "lin" ? 1.15f : 1f) * (E.Alert ? E4.ALERT_K : 1f), g = 0;
                foreach (var X in EvilSide())
                {
                    float d = O.Chest.DistanceTo(X.Chest);
                    bool fog = InValleyFog(X.Pos, GroundY(X.Pos)), mist = X.InMist != null && X.InMist.Live && X.InMist.Team == X.Team && !MirrorSees(O);
                    float k = (fog ? E4.FOG_K : 1f) * (mist ? E4.MIST_K : 1f);
                    float R = ZhefuHides(O, X) ? 0 : sr * k, f = R > 0 && d < R ? MathF.Pow(1 - d / R, 1.3f) : 0;
                    float eye = E4.EYE_R * (fog || mist ? .5f : 1f); if (d < eye) f = MathF.Max(f, 1 - d / eye);
                    g += f;
                }
                g *= E4.SUS_RATE * att; gain += g; if (g > best) { best = g; who = O; }
            }
            E.Gain = gain; E.Watcher = who;
            if (gain > 1e-3f) E.Suspicion += gain * dt; else E.Suspicion = MathF.Max(0, E.Suspicion - E4.SUS_DECAY * dt);
            if (E.Suspicion >= 1f) Evil4Expose(who != null ? who.Name + "察觉了你们" : "行迹败露", who);
            else if (E.Suspicion > .6f && gain > .05f && !E.SenseTipSaid) { E.SenseTipSaid = true; E4Hint((who != null ? who.Name : "正道") + "的神识扫过来了：进岚气，或蛰伏（X）", 3.5f); }      // 操作提示只在第一次用得上时出现一次
        }

        IEnumerable<Actor> EvilSide()
        {
            var P = Player; if (P != null && !P.Dead && !P.Gone) yield return P;
            foreach (var a in Evil4.Allies) if (!a.Dead && !a.Gone) yield return a;
        }

        void Evil4Expose(string why, Actor by)
        {
            var E = Evil4; if (E == null || E.Exposed) return;
            E.Exposed = true; E.ExposedT = Time; E.ExposedBy = why; E.Suspicion = 1;
            Sfx("cue"); DoShake(.25f);
            if (!E4Say("noticed")) Bark(E4.LeadName, "雾里有人！雾都的！", true);
            Script?.Add(new ScriptedBark { T = FightT + 2.6f, Who = "墨寒", Text = E.DanTaken ? "东西到手，不陪你们玩了。" : "啧，露了。那就不藏了。" });
            // 兽还活着: 裴云舒与净海分身来对付墨寒, 余者仍在收割; 兽已死: 追兵(裴云舒 / 净海 / 净山)全冲着墨寒来
            foreach (var a in Hunt.Party) if (!a.Dead && a.Ai != null && (Hunt.Dead ? Evil4Chaser(a) : a.Kind == "liaochen" || a.Kind == "lin")) a.Ai.Prefer = "player";
            if (!E.DanTaken) E4Hint(why + (Hunt.Dead ? "——正道冲你们来了" : "——" + E4.LeadName + "和" + E4.PartyNames["liaochen"] + "冲你们来了"), 5f);
        }

        // —— 动旗 ——
        void TaintTick(float dt)
        {
            var E = Evil4; var H = Hunt; var P = Player; if (H.Dead) return;
            foreach (var f in H.Flags)
            {
                if (f.Tainted) continue;
                bool on = HDist(P.Pos, f.Pos) < E4.TAINT_REACH && P.Pos.Y - GroundY(P.Pos) < 3f && P.Stagger <= 0;
                if (!on) { f.TaintProgress = MathF.Max(0, f.TaintProgress - dt * .5f); continue; }
                f.TaintProgress += dt / E4.TAINT_T;
                if (f.TaintProgress < 1) continue;
                f.TaintProgress = 1; f.Tainted = true; E.Taints++; E.Alert = true;
                bool fell = f.Planted; f.Planted = false; f.Progress = 0; f.Planter = null; f.Assigned = null;
                if (H.Formation) { H.Formation = false; H.FormationBroken = true; foreach (var g in H.Flags) g.Planted = false; }
                Burst(f.Pos + new Vec3(0, 1.5f, 0), 0xb02a30, 40, 7, 1f, .9f); Sfx("shatter");
                float dn = NearestPartyDist(f.Pos);
                if (!E.Exposed && dn < E4.TAINT_NOISE_R) E.Suspicion += E4.TAINT_NOISE;
                if (dn < 90f) E4Say("flag_tainted"); else E4Say("taint");
                E4Hint(fell ? "困兽阵破了，这座旗座废了" : "旗座污了，这面旗插不上了", 4f);
            }
        }

        float NearestPartyDist(Vec3 p) { float bd = 1e9f; foreach (var a in Hunt.Party) if (!a.Dead && !a.Gone) bd = MathF.Min(bd, a.Chest.DistanceTo(p)); return bd; }

        /// <summary>撼山兕挨了墨寒一行的打: 动静传到附近的正道耳中。</summary>
        void Evil4PartHit(Actor src, float v)
        {
            var E = Evil4; if (E == null || E.Exposed || src == null || src.Team != Team.Player) return;
            float dn = NearestPartyDist(src.Chest), near = dn < E4.NOISE_R ? 1f : dn < E4.NOISE_R * 1.7f ? .4f : .15f;
            E.Suspicion += MathUtil.Clamp(v * E4.NOISE_PER_DMG, E4.NOISE_MIN, E4.NOISE_MAX) * near;
        }

        // —— 妖丹 ——
        void DanTick(Actor P, float dt)
        {
            var E = Evil4; var H = Hunt; var dp = E.DanPos;
            if (E.Harvester == null || E.Harvester.Dead || E.Harvester.Gone)
            {
                Actor pick = null; foreach (var a in H.Party) if (!a.Dead && !a.Gone && a.Kind == "lin") pick = a;
                if (pick == null) { float bd = 1e9f; foreach (var a in H.Party) if (!a.Dead && !a.Gone) { float d = HDist(a.Pos, dp); if (d < bd) { bd = d; pick = a; } } }
                if (pick != E.Harvester && pick != null) { E.Harvester = pick; E.RightChan *= .5f; if (!E4Say("harvest")) Bark(pick.Name, "我去取丹，护住我！", true); }
                E.Harvester = pick;
            }
            var Hv = E.Harvester;
            if (Hv != null && HDist(Hv.Pos, dp) < E4.DAN_REACH && MathF.Abs(Hv.Pos.Y - dp.Y) < 4f)
            {
                E.RightChan += dt / E4.RIGHT_CHAN_T;
                if (E.RightChan > .5f && !E.HarvestWarned) { E.HarvestWarned = true; E4Hint(Hv.Name + "快把妖丹封住了——打断！", 4f); }
                if (E.RightChan >= 1)
                {
                    E.DanLost = true; Burst(dp, 0xcfe4ff, 40, 8, 1f, .8f); Sfx("cue");
                    if (!E4Say("dan_lost")) Bark(Hv.Name, "妖丹已封。", true);
                    EvilFail(Hv.Name + "收走了撼山兕的妖丹。楼里拿血食喂了它三年，白喂了。");
                    return;
                }
            }
            if (HDist(P.Pos, dp) < E4.DAN_REACH && MathF.Abs(P.Pos.Y - dp.Y) < 4f)
            {
                E.PlayerChan += dt / E4.PLAYER_CHAN_T;
                if (E.PlayerChan >= 1)
                {
                    E.PlayerChan = 1; E.DanTaken = true; E.DanTakenT = Time; E.RightChan = 0;
                    Burst(dp, 0xffd060, 60, 10, 1.2f, 1f); Sfx("cue"); DoShake(.3f); Text(P.Chest + new Vec3(0, 1, 0), "撼山兕妖丹", "loot");
                    E4Say("grab");
                    Evil4Expose("妖丹被夺", Hv);
                    foreach (var a in H.Party) if (!a.Dead && a.Ai != null) a.Ai.Prefer = Evil4Chaser(a) ? "player" : null;      // 追兵追出谷, 余者守尸救伤
                    foreach (var a in H.Party) if (!a.Dead && !a.Gone && Evil4Chaser(a)) a.Ling = MathF.Max(a.Ling, a.MaxLing * E4.CHASE_LING);      // 追兵吞下回灵丹: 灵力回满, 好一路疾追
                    var ds = StoryE4?.Bark("dan_stolen");
                    if (ds != null) foreach (var l in ds) if (SpeakerPresent(l.Who)) { Script?.Add(new ScriptedBark { T = FightT + 2.2f, Who = l.Who, Text = l.Text }); break; }
                    if (E.Tujiu != null && !E.Tujiu.Dead) { E.VeilUntil = Time + E4.VEIL_T; Burst(P.Chest, 0xb02a30, 70, 12, 1.6f, 1.4f); Script?.Add(new ScriptedBark { T = FightT + 1.1f, Who = "屠九", Text = "血雾——走！" }); }
                    E4Hint("妖丹到手！去西南垭口的红色光柱，在光圈里撑住 " + (int)MathF.Ceiling(E4.EXIT_HOLD) + " 秒（挨打会拖慢）", 7f);
                }
            }
            else E.PlayerChan = MathF.Max(0, E.PlayerChan - dt * .25f);
        }

        void Evil4Escape(Actor P)
        {
            var E = Evil4; E.Escaped = true; EndT = 1.6f;
            if (Script != null) foreach (var it in Script) it.Done = true;
            foreach (var X in Actors) if (!X.IsPlayer && X.Team == Team.Enemy && !X.Dead && !X.Gone) GoneActor(X);
            if (!E4Say("escape")) Bark("墨寒", "门开了。走。", true);
            Sfx("cue"); DoShake(.3f); Burst(P.Chest, 0xb02a30, 40, 9, 1f, .7f);
        }

        // ================= 钩子 =================
        /// <summary>CanSee: 未暴露前, 正道看不见墨寒一行; 墨寒的同伴也不去招惹正道(只打兽)。</summary>
        bool Evil4Masked(Actor obs, Actor tgt)
        {
            if (Evil4 == null || obs == null || tgt == null || !Evil4On) return false;
            if (Evil4.Exposed)
            {
                // 兽未死时仍在收割的正道一心对付巨兽; 兽死后 / 妖丹被夺后, 只追兵(Evil4Chaser)追出, 筑基弟子守着兽尸与伤者:
                // 墨寒一行不贴到 FOCUS_R 米内、不刚打过他, 他们就顾不上
                var H = Hunt; if (obs.Team != Team.Enemy || tgt.Team != Team.Player || obs.Ai == null) return false;
                if (_e4UsHit.TryGetValue(obs, out float ht) && Time - ht < 5f) return false;
                bool far = obs.Chest.DistanceSq(tgt.Chest) > E4.FOCUS_R * E4.FOCUS_R;
                if (Time < Evil4.VeilUntil) return true;      // 夺丹刹那屠九撒出的血雾: 正道一时看不见墨寒一行
                if (Evil4.DanTaken || H.Dead) return far && !Evil4Chaser(obs);
                if (obs.Ai.Prefer == "player") return false;
                return far;
            }
            if (obs.Team == Team.Enemy && tgt.Team == Team.Player) return true;
            if (obs.Team == Team.Player && !obs.IsPlayer && tgt.Team == Team.Enemy) return true;
            return false;
        }

        /// <summary>兽死后冲着墨寒来、夺丹后追出谷的人(E4.Chasers); 其余筑基弟子守尸救伤。名单上的人都倒了, 由余下的人补上一个。</summary>
        public bool Evil4Chaser(Actor a)
        {
            if (a == null || Hunt == null) return false;
            if (Array.IndexOf(E4.Chasers, a.Kind) >= 0) return true;
            foreach (var o in Hunt.Party) if (Array.IndexOf(E4.Chasers, o.Kind) >= 0 && !o.Dead && !o.Gone) return false;
            foreach (var o in Hunt.Party) if (!o.Dead && !o.Gone) return o == a;      // 名单上的全倒了: 余下第一个顶上
            return false;
        }

        /// <summary>HookIncomingDamage: 打中正道 = 暴露; 取丹读条中挨打, 进度减半。不改伤害。</summary>
        float Evil4Damage(Actor B, float dmg, Vec3 from)
        {
            if (dmg <= 0 || !Evil4On) return dmg;
            var E = Evil4; Actor src = null;
            for (int i = 0; i < Weapons.Count && src == null; i++) { var w = Weapons[i]; if (w.Pos.DistanceSq(from) < .01f) src = w.Owner; }
            for (int i = 0; i < Actors.Count && src == null; i++) { var a = Actors[i]; if (a != B && a.Chest.DistanceSq(from) < .01f) src = a; }
            if (B.Team == Team.Enemy && src != null && src.Team == Team.Player)
            {
                _e4UsHit[B] = Time;
                if (!E.Exposed) Evil4Expose(B.Name + "遭了偷袭", B);
            }
            if (B.IsPlayer && E.DanTaken && !E.Escaped && E.HoldT > 0) { E.HoldT = MathF.Max(0, E.HoldT - E4.HOLD_HIT_LOSS); Text(B.Chest + new Vec3(0, .8f, 0), "雾门受扰", "stun"); }
            if (B.IsPlayer && E.PlayerChan > 0 && !E.DanTaken) { E.PlayerChan *= E4.CHAN_HIT_K; Text(B.Chest + new Vec3(0, .8f, 0), "取丹受扰", "stun"); }
            if (B == E.Harvester && E.RightChan > 0 && !E.DanTaken) { E.RightChan *= E4.CHAN_HIT_K; Text(B.Chest + new Vec3(0, .8f, 0), "封丹被扰", "stun"); }
            return dmg;
        }

        /// <summary>同伴是否已动手(否则潜伏随行)。</summary>
        public bool Evil4AlliesEngaged
        {
            get
            {
                var E = Evil4; var H = Hunt; if (E == null || H == null) return false;
                if (E.Exposed || H.Enraged || H.Dead || E.DanTaken) return true;
                var P = Player; return P != null && H.Threat.TryGetValue(P, out float th) && th > E4.ENGAGE_THREAT;
            }
        }

        /// <summary>
        /// AI 每帧(AiFlee 之前): 返回 true = 本帧由这里接管移动。
        /// 裴云舒(取丹人): 兽死后奔到妖丹旁站定封丹; 屠九 / 血羽鸦: 未动手时跟在墨寒身侧(屠九见正道靠近就起聚云遮掩), 动手后无目标也回到墨寒身边。
        /// </summary>
        internal bool Evil4Think(Actor A, float dt, IActorActions act, ref InputFrame fr)
        {
            if (!Evil4On || Mode != GameMode.Fight || A.Dead || A.Gone || A.IsPlayer) return false;
            var E = Evil4; var P = Player; if (P == null || P.Dead) return false;
            if (A == E.Harvester && E.DanOut && !E.DanTaken && !E.DanLost)
            {
                var dp = E.DanPos; float d = HDist(A.Pos, dp);
                if (d > E4.DAN_REACH * .6f) PalaceSteer(A, dp, dt, d > 40f, ref fr);
                else
                {
                    var mv = Vec3.Zero; if (A.Fly) mv.Y = MathUtil.Clamp((GroundY(A.Pos) + .4f - A.Pos.Y) * .6f, -1, 1);
                    A.Mv = mv; A.WantDash = false; A.WantLand = true; fr.Move = mv; fr.Dash = false; fr.WantLand = true;
                }
                return true;
            }
            // 追兵: 妖丹被夺后咬住墨寒(知道他往西岭垭口去), 隔得远就腾空疾追, 追到 CHASE_R 米内再交回常规战斗 AI
            if (E.DanTaken && !E.Escaped && A.Team == Team.Enemy && Evil4Chaser(A) && Hunt.Party.Contains(A))
            {
                float d = A.Chest.DistanceTo(P.Chest);
                if (d < E4.CHASE_R) return false;
                if (!A.Fly && A.St.CanFly && A.Ling > A.MaxLing * .1f && CloudCast(A)) { A.Vel.Y = 2; fr.CloudCast = true; }
                var goal = d > 120f ? E4.Exit : P.Pos;      // 远了就直奔垭口截他
                PalaceSteer(A, goal, dt, A.Fly, ref fr);
                if (A.Fly && P.Pos.Y > A.Pos.Y + 6f) { A.Mv.Y = 1f; fr.Move = A.Mv; }      // 墨寒飞得高: 跟着拔高
                return true;
            }
            if (A.Team != Team.Player || !E.Allies.Contains(A)) return false;
            bool engaged = Evil4AlliesEngaged;
            if (!engaged && A == E.Tujiu && A.MistCd <= 0 && CanMistCast(A) && A.Ling > A.MaxLing * .4f && NearestPartyDist(A.Chest) < 75f)
            { bool own = A.InMist != null && A.InMist.Live && A.InMist.Team == A.Team; if (!own && act.CastMist(A, A.Chest)) fr.Mist = true; }
            if (engaged && A.Target != null && !A.Target.Dead) return false;
            // —— 潜伏: 两名同伴守在西坡岚气里(墨寒独自摸出去动旗/窥探, 不带尾巴); 动手后: 屠九在墨寒右后, 血羽鸦在左肩上方 ——
            Vec3 anchor = engaged ? P.Pos : new Vec3(E4.LurkSpawn.X, GroundY(E4.LurkSpawn), E4.LurkSpawn.Z);
            float fy = engaged ? P.Yaw : MathUtil.LookYaw(-anchor.X, -anchor.Z), side = A == E.Crow ? -1 : 1, up = A == E.Crow ? (engaged ? 3.5f : 2f) : 0;
            Vec3 slot = anchor + new Vec3(MathF.Cos(fy) * 2.8f * side - MathF.Sin(fy) * 2.6f, up, -MathF.Sin(fy) * 2.8f * side - MathF.Cos(fy) * 2.6f);
            if (A != E.Crow && !A.Fly) slot.Y = A.Pos.Y;
            Vec3 dd = slot - A.Pos; float dl = dd.Length;
            Vec3 m = dl > .4f ? dd / dl * MathUtil.Clamp(dl / 3f, .2f, 1f) : Vec3.Zero;
            if (A == E.Crow) { A.Fly = true; A.OnGround = false; }
            A.Mv = m; A.WantDash = dl > 14f && A.Ling > A.MaxLing * .3f; A.WantLand = A != E.Crow && !P.Fly;
            fr.Move = m; fr.Dash = A.WantDash; fr.WantLand = A.WantLand;
            if (m.X * m.X + m.Z * m.Z > .01f) A.Yaw = MathUtil.LookYaw(m.X, m.Z);
            return true;
        }
    }
}
