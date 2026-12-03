using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 正道第四章「围猎撼山兕」(hunt_beast, 场景 beast_valley = 断云谷)。设计见 Docs/SETTINGS_正道第四章·围猎妖兽.md, 数值见 Hunt.Tune.cs(HB)。
    // 撼山兕 = 一个"兽身"Actor(Kind hunt_beast, 大胶囊) + 四块"玄甲"Actor(Kind beast_plate0..3, 贴在兽身表面)。
    // 玄甲未碎时兽身只吃 ARMOR_K0 的伤害; 打在完好玄甲附近的伤害记到玄甲上。兽身与玄甲不走 AI、不吃护体真气/无敌帧/击退(HuntDamage 直接结算)。
    // 招式全部有前摇(震地 / 吐息 / 甩尾 / 掷石 / 兽吼召鹞), AI 盟友按技能延迟察觉后闪避(HuntSteer)。
    // 困兽旗: 谷心四角各一面, 盟友(或主角)站定数秒插下; 四旗齐 = 困兽阵(减速、增伤、破围时撞阵)。
    // 气血 ≤ ENRAGE_K: 破围冲回北端兽穴; 逃进兽穴 = 失败(OnHuntFailed)。兽身倒下 = 胜利(OnFightWon)。
    // 钩子: Sim.Step(UpdateHunt) / UpdateEnemies(HuntBeastPart 跳过 AI, HuntSteer 改写盟友走位) / HookIncomingDamage(HuntDamage) / StartFight(StartHuntFight)。

    public enum BeastAct { Idle, Stomp, Breath, Tail, Throw, Roar, Stagger, Ram, Run, Dead }

    public sealed class BeastPlate
    {
        public int I; public string Name; public Vec3 Local, Normal; public Actor A; public bool Broken; public float BreakT = -99;
        /// <summary>本帧世界坐标 / 外法线(HuntPlace 维护)。</summary>
        public Vec3 World, WorldN;
    }

    public sealed class BeastRock { public Vec3 Pos, Vel; public float Age; public bool Live = true; public Actor Tgt; }

    public sealed class HuntFlag
    {
        public int I; public Vec3 Pos; public float Progress; public bool Planted; public Actor Assigned, Planter; public float PlantedT = -99;
        public bool Planting => Planter != null;
        /// <summary>邪道第四章: 旗座被墨寒打下血煞印(再也插不上旗, 已插的旗倒下)。</summary>
        public bool Tainted; public float TaintProgress;
    }

    public sealed class HuntState
    {
        /// <summary>
        /// 阵营: 正道第四章 = 兽(Enemy) vs 围猎队(Player, 含主角)。
        /// 邪道第四章(Rival) = 兽(Wild) / 围猎队(Enemy, 主角的对手) / 墨寒一行(Player) 三方混战。
        /// </summary>
        public Team BeastTeam = Team.Enemy, PartyTeam = Team.Player; public bool Rival;
        /// <summary>本场倍率: 兽招伤害 / 破围奔逃速度(邪道第四章没有陆沉引兽, 另行调参; 正道第四章恒为 1)。</summary>
        public float DmgK = 1f, RunK = 1f;
        /// <summary>围猎队打兽的伤害倍率 / 破围线(≤0 = HB.ENRAGE_K)。邪道第四章用来缩短潜伏; 正道第四章恒为默认。</summary>
        public float PartyDmgK = 1f, EnrageK = -1f;
        public float EnrageAt => EnrageK > 0 ? EnrageK : HB.ENRAGE_K;
        /// <summary>兽身/玄甲每次受伤(攻击者, 结算后的伤害)后回调; 邪道第四章用来算"动静"。</summary>
        public Action<Actor, float> OnPartHit;
        public Actor Body; public readonly List<BeastPlate> Plates = new List<BeastPlate>();
        /// <summary>兽足落地中心(地面高度) / 朝向 / 当前移动速度 / 步态相位(外观)。</summary>
        public Vec3 Pos; public float Yaw, Speed, Gait;
        public BeastAct Act = BeastAct.Idle; public float ActT, ActDur, Wind; public bool Released; public int ActSeq;
        /// <summary>吐息方向 / 招式目标点(落地预警圈) / 当前仇恨目标。</summary>
        public float AimYaw; public Vec3 AimPos; public Actor Tgt;
        public bool Enraged; public int Phase = 1;
        public float CdStomp, CdBreath, CdTail, CdThrow, CdRoar, Gap, StaggerT, RetargetT;
        public bool Formation, FormationBroken; public int BarrierHp; public float BarrierFlash, FormationT = -99;
        public bool Escaped; public float Elapsed, DeadT = -99, EnrageT = -99;
        /// <summary>撼山兕已踏进谷心(诱饵处): 此后困兽旗才插得下(阵要把兽圈在里面)。</summary>
        public bool Lured;
        public readonly List<BeastRock> Rocks = new List<BeastRock>();
        public readonly List<HuntFlag> Flags = new List<HuntFlag>();
        public readonly Dictionary<Actor, float> Threat = new Dictionary<Actor, float>();
        /// <summary>AI 盟友(林霜 + 六名筑基), 阵亡者名单(出场顺序), 召出的岩鹞。</summary>
        public readonly List<Actor> Party = new List<Actor>();
        public readonly List<string> Fallen = new List<string>();
        public readonly List<Actor> Minions = new List<Actor>();
        public int PlatesBroken { get { int n = 0; foreach (var p in Plates) if (p.Broken) n++; return n; } }
        public int FlagsPlanted { get { int n = 0; foreach (var f in Flags) if (f.Planted) n++; return n; } }
        public bool Dead => Act == BeastAct.Dead;
        /// <summary>前摇中(尚未出手)。</summary>
        public bool Winding => !Released && (Act == BeastAct.Stomp || Act == BeastAct.Breath || Act == BeastAct.Tail || Act == BeastAct.Throw || Act == BeastAct.Roar || Act == BeastAct.Ram);
    }

    public partial class Sim
    {
        public const string HuntKind = "hunt_beast", HuntScene = "beast_valley", BeastName = "撼山兕";
        /// <summary>兽身碰撞胶囊半径(米)。</summary>
        public const float BeastBodyR = 5.2f, BeastPlateR = 2.2f;
        public HuntState Hunt;
        /// <summary>第四章台词(story4_lines.json); 围猎战中临时顶替 Story1~3。</summary>
        public StoryLines Story4;
        public Action<string> OnHuntFailed;
        public bool HuntFailed; public string HuntFailText = "";
        /// <summary>离线模拟用: 撼山兕不把主角当目标(主角挂机, 用 AI 替身测盟友能否打赢)。</summary>
        public bool HuntPlayerAfk;
        StoryLines _hbS1, _hbS2, _hbS3; bool _huntStories;
        readonly Dictionary<Actor, float> _breathT = new Dictionary<Actor, float>();
        readonly HashSet<Actor> _huntDeadSeen = new HashSet<Actor>();
        float _huntHintT = -99;

        public bool HuntOn => Hunt != null && (FightKind == HuntKind || (Hunt.Rival && FightKind == Evil4Kind)) && Env is ValleyEnv;
        /// <summary>围猎提示(邪道第四章由 Sim.Evil4 自己出提示, 这里静音)。</summary>
        void HuntHint(string text, float t) { if (Hunt == null || !Hunt.Rival) Events.Hint(text, t); }
        public bool IsBeastPart(Actor a) => a != null && Hunt != null && (a == Hunt.Body || a.Kind.StartsWith("beast_plate", StringComparison.Ordinal));

        // ================= 兽身局部坐标 =================
        /// <summary>兽身局部(x 右, y 上, z 前, 原点 = 落地中心)→ 世界。</summary>
        public Vec3 BeastLocal(float x, float y, float z)
        {
            var H = Hunt; float s = MathF.Sin(H.Yaw), c = MathF.Cos(H.Yaw);
            return new Vec3(H.Pos.X + c * x + s * z, H.Pos.Y + y, H.Pos.Z - s * x + c * z);
        }
        Vec3 BeastDir(Vec3 l) { var H = Hunt; float s = MathF.Sin(H.Yaw), c = MathF.Cos(H.Yaw); return new Vec3(c * l.X + s * l.Z, l.Y, -s * l.X + c * l.Z); }
        Vec3 BFwd => new Vec3(MathF.Sin(Hunt.Yaw), 0, MathF.Cos(Hunt.Yaw));
        public Vec3 BeastMouth => BeastLocal(0, 6.6f, 17f);
        public Vec3 StompCenter => BeastLocal(0, 0, 8f);
        public Vec3 TailCenter => BeastLocal(0, 0, -6f);
        /// <summary>点相对兽首朝向的水平夹角(-π..π, 正 = 右侧)。</summary>
        float BeastAngle(Vec3 p, Vec3 from)
        {
            float dx = p.X - from.X, dz = p.Z - from.Z, s = MathF.Sin(Hunt.Yaw), c = MathF.Cos(Hunt.Yaw);
            return MathF.Atan2(dx * c - dz * s, dx * s + dz * c);
        }
        static float HDist(Vec3 a, Vec3 b) { float dx = a.X - b.X, dz = a.Z - b.Z; return MathF.Sqrt(dx * dx + dz * dz); }
        float GroundY(Vec3 p) => Env.TerrainH(p.X, p.Z);

        static readonly (string Name, Vec3 L, Vec3 N)[] PlateDefs =
        {
            ("左肩玄甲", new Vec3(-5.4f, 11.4f, 6f), new Vec3(-.8f, .6f, .1f)),
            ("右肩玄甲", new Vec3(5.4f, 11.4f, 6f), new Vec3(.8f, .6f, .1f)),
            ("背脊玄甲", new Vec3(0, 14.8f, -2f), new Vec3(0, 1f, -.1f)),
            ("尾根玄甲", new Vec3(0, 11f, -14.2f), new Vec3(0, .55f, -.85f)),
        };

        // ================= 开战 =================
        /// <summary>StartFight 的第四章分支: kind 不是 hunt_beast 时退出围猎状态并返回 false。</summary>
        bool StartHuntFight(string kind)
        {
            if (kind != HuntKind) { if (Hunt != null || _huntStories) ExitHunt(); return false; }
            var P = Player; FightKind = kind; Sandbox = false; Spar = false;
            RemoveEnemies();
            LoadScene(HuntScene); if (!(Env is ValleyEnv)) Env = new ValleyEnv();
            ResetEdgeThought(); Mortals.Clear(); Junior = null; HuntFailed = false; HuntFailText = ""; _breathT.Clear(); _huntDeadSeen.Clear(); _huntHintT = -99;
            SwapHuntStories();
            if (P.Realm < 2) { P.Realm = 2; P.Stage = 0; }
            EnemyRealm = 2; ApplyRealm(P);

            var H = SetupHuntBeast(new HuntState());
            SpawnHuntParty(H);
            HuntPlace();

            var sp = BeastValley.PartySpawn; P.Pos = new Vec3(sp.X, FloorAt(sp.X, sp.Z), sp.Z);
            ResetActor(P); P.Q = null; P.ShieldHeld = P.JadeHeld = P.QiHeld = false; Assist = true;
            P.Yaw = MathF.PI; P.Input.CamYaw = 0; P.Input.CamPitch = -.08f; P.Fly = false; P.OnGround = true; UpdateBoxes(P);
            Group = true; HasFoes = true; EAlive = Count(Team.Enemy); EndT = 1.8f;
            Mode = GameMode.Fight; Ready = 3f; FightT = 0; BarkLast = -99;
            var sc = new List<ScriptedBark>(); var st = Story4?.Bark("start");
            if (st != null) for (int i = 0; i < st.Count; i++) sc.Add(new ScriptedBark { T = .4f + i * 3.1f, Who = st[i].Who, Text = st[i].Text });
            Script = sc;
            HuntHint("诱住撼山兕，掩护同门在谷心四角插下困兽旗；打碎玄甲，方能伤其本体", 7f);
            return true;
        }

        /// <summary>撼山兕(兽身 + 四块玄甲, 阵营 H.BeastTeam) + 谷心四角困兽旗。正道/邪道第四章共用。</summary>
        HuntState SetupHuntBeast(HuntState H, float hpK = 1f)
        {
            Hunt = H;
            H.Pos = BeastValley.BeastSpawn; H.Pos.Y = GroundY(H.Pos); H.Yaw = 0;      // 面朝南(谷心诱饵)
            H.Gap = 4f; H.CdRoar = HB.ROAR_FIRST; H.CdBreath = 6f; H.CdThrow = 4f;
            var noWeapons = new Loadout { Swords = 0, Orb = 0, Pofog = 0, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false };
            var body = SpawnUnit(new ActorSpec { Kind = "hunt_beast", Name = BeastName, Team = H.BeastTeam, Realm = 2, Stage = 3, Look = "hunt_beast", HbR = BeastBodyR, Loadout = noWeapons, X = H.Pos.X, Y = H.Pos.Y + 8, Z = H.Pos.Z, Fly = true,
                Ai = new AiState { Skill = 0, Sense = false, CanFly = false } });
            BeastStats(body, HB.BODY_HP * hpK); H.Body = body;
            for (int i = 0; i < PlateDefs.Length; i++)
            {
                var d = PlateDefs[i];
                var a = SpawnUnit(new ActorSpec { Kind = "beast_plate" + i, Name = d.Name, Team = H.BeastTeam, Realm = 2, Stage = 3, Look = "hunt_beast", HbR = BeastPlateR, Loadout = noWeapons, X = H.Pos.X, Y = H.Pos.Y + 10, Z = H.Pos.Z, Fly = true,
                    Ai = new AiState { Skill = 0, Sense = false, CanFly = false } });
                BeastStats(a, HB.PLATE_HP * hpK);
                H.Plates.Add(new BeastPlate { I = i, Name = d.Name, Local = d.L, Normal = d.N.Normalized(), A = a });
            }
            // 困兽旗: 谷心四角
            for (int i = 0; i < 4; i++)
            {
                float ang = MathF.PI * .25f + i * MathF.PI * .5f; var fp = new Vec3(MathF.Sin(ang) * HB.FLAG_R, 0, MathF.Cos(ang) * HB.FLAG_R); fp.Y = GroundY(fp);
                H.Flags.Add(new HuntFlag { I = i, Pos = fp });
            }
            return H;
        }

        void BeastStats(Actor a, float hp)
        {
            a.MaxHp = hp; a.Hp = hp; a.MaxQi = 0; a.Qi = 0; a.Ling = a.MaxLing; a.Fly = true; a.OnGround = false; a.Sect = "";
        }

        /// <summary>林霜(结丹中期) + 青云四名筑基(各执一面困兽旗) + 心灯庙两名筑基僧。</summary>
        void SpawnHuntParty(HuntState H)
        {
            var sp = BeastValley.PartySpawn;
            Actor Add(ActorSpec s, string sect, int lv)
            {
                s.Team = H.PartyTeam; s.Fly = false; s.Y = FloorAt(s.X, s.Z);
                var a = SpawnUnit(s);
                if (sect != null) { Sects.Apply(a, sect, lv); a.Loadout = s.Loadout.Clone(); a.Gongfa = new List<GongfaLv>(s.Gongfa); }
                EnsurePools(a); ApplyRealm(a); ResetActor(a); a.Fly = false; a.OnGround = true; a.Pos = new Vec3(s.X, FloorAt(s.X, s.Z), s.Z); a.Yaw = MathF.PI; UpdateBoxes(a);
                H.Party.Add(a); return a;
            }
            var full = new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Mist = true, Palm = true, Pofog = 2 };
            var lin = new ActorSpec { Kind = "lin", Name = "林霜", Realm = 2, Stage = 2, Loadout = full, Look = "lin", HbR = .5f, X = sp.X + 4, Z = sp.Z - 1,
                Ai = new AiState { Skill = .9f, Sense = true, CanFly = true, Want = 12, AtkMin = 1.3f, AtkMax = 2.5f, Aggr = 1.1f, WaveP = .22f, PalmP = .1f, DefP = 1, Cover = true } };
            lin.Gongfa.Add(new GongfaLv("qingyun", 3)); lin.Gongfa.Add(new GongfaLv("duanti", 2)); lin.Gongfa.Add(new GongfaLv("juyun", 2));
            Add(lin, null, 0);
            (string kind, string name, string look, float skill, int stage)[] qy = { ("junior", "沈砚", "junior", .62f, 1), ("wenxu", "温叙", "linchuan", .6f, 2), ("chengyao", "程瑶", "bailu", .64f, 1), ("duheng", "杜衡", "qinyue", .56f, 0) };
            for (int i = 0; i < qy.Length; i++)
            {
                var q = qy[i];
                var s = new ActorSpec { Kind = q.kind, Name = q.name, Realm = 1, Stage = q.stage, Look = q.look, HbR = .42f, X = sp.X - 9 + i * 4.5f, Z = sp.Z + 3.5f,
                    Loadout = Sects.LoadoutOf("qingyun"), Gongfa = Sects.GongfaOf("qingyun", 2),
                    Ai = new AiState { Skill = q.skill, Sense = true, CanFly = true, Want = 11, AtkMin = 1.8f, AtkMax = 3.2f, Aggr = 1f, WaveP = .14f, PalmP = .05f, BeamP = .1f, DefP = .9f } };
                Add(s, "qingyun", 2);
            }
            (string kind, string name, float skill)[] xd = { ("liaochen", "了尘", .6f), ("liaoyin", "了因", .58f) };
            for (int i = 0; i < xd.Length; i++)
            {
                var s = new ActorSpec { Kind = xd[i].kind, Name = xd[i].name, Realm = 1, Stage = 2, Look = "mingdeng", HbR = .44f, X = sp.X + 9 + i * 3.5f, Z = sp.Z + 2,
                    Loadout = Sects.LoadoutOf("xindeng"), Gongfa = Sects.GongfaOf("xindeng", 2),
                    Ai = new AiState { Skill = xd[i].skill, Sense = true, CanFly = true, Want = 9, AtkMin = 1.7f, AtkMax = 3f, Aggr = 1f, WaveP = 0, PalmP = .2f, BeamP = 0, DefP = .9f, Monk = true } };
                Add(s, "xindeng", 2).Ai.Monk = true;
            }
            // 分甲: 每人先盯一块玄甲(林霜打背脊, 余者分到左右肩与尾根), 四名青云弟子各执一面困兽旗
            int[] plateOf = { 2, 0, 1, 3, 0, 1, 3 };
            for (int i = 0; i < H.Party.Count; i++) H.Party[i].Ai.Prefer = "beast_plate" + plateOf[i % plateOf.Length];
            for (int i = 0; i < 4 && i + 1 < H.Party.Count; i++) H.Flags[i].Assigned = H.Party[i + 1];
        }

        // ================= 台词 =================
        void SwapHuntStories()
        {
            if (!_huntStories) { _hbS1 = Story1; _hbS2 = Story2; _hbS3 = Story3; _huntStories = true; }
            Story1 = null; Story2 = null; Story3 = Story4;
        }
        /// <summary>离开围猎战(开别的仗): 恢复正道台词库、清掉围猎状态。</summary>
        public void ExitHunt()
        {
            if (_huntStories) { Story1 = _hbS1; Story2 = _hbS2; Story3 = _hbS3; _huntStories = false; }
            Hunt = null; HuntPlayerAfk = false;
        }
        /// <summary>按 key 取第四章喊话, {0} 替换为 arg; 只取说话人在场(且不是 arg 本人)的句子。</summary>
        bool HuntSay(string key, string arg = null, bool force = true)
        {
            var src = Story4?.Bark(key); if (src == null || src.Count == 0 || Mode != GameMode.Fight) return false;
            var pool = new List<DialogueLine>();
            foreach (var l in src) if (SpeakerPresent(l.Who) && l.Who != arg) pool.Add(l);
            if (pool.Count == 0) return false;
            var pick = pool[Rng.Int(pool.Count)];
            return Bark(pick.Who, arg != null ? pick.Text.Replace("{0}", arg) : pick.Text, force);
        }

        // ================= 每帧 =================
        /// <summary>Sim.Step 中(UpdateEnemies 之后、UpdateWeapons 之前)调用。</summary>
        void UpdateHunt(float dt)
        {
            if (!HuntOn) return;
            var H = Hunt; bool live = Mode == GameMode.Fight && Ready <= 0 && !HuntFailed;
            H.BarrierFlash = MathF.Max(0, H.BarrierFlash - dt * 2f);
            if (live)
            {
                H.Elapsed += dt;
                HuntWatch();
                if (!H.Dead) { HuntThreatTick(dt); HuntBrain(dt); HuntFlagsTick(dt); }
                HuntRocks(dt);
            }
            HuntPlace();
            if (!H.Dead) HuntPushOut();
            if (H.Rival) UpdateEvil4(dt);      // 邪道第四章: 藏匿 / 动旗 / 夺丹 / 突围(Sim.Evil4.cs)
        }

        /// <summary>兽身 / 玄甲的位置与碰撞体(每帧覆盖 UpdateBoxes 的小胶囊)。</summary>
        void HuntPlace()
        {
            var H = Hunt; var B = H.Body; var fwd = BFwd;
            var c = BeastLocal(0, 8.4f, 1.5f);
            B.Pos = c - new Vec3(0, 1.15f, 0); B.Yaw = H.Yaw; B.Vel = fwd * H.Speed; B.Kb = Vec3.Zero;
            B.HbA = BeastLocal(0, 8.4f, -8.5f); B.HbB = BeastLocal(0, 8.2f, 12f); B.HbR = BeastBodyR; B.Chest = c;
            foreach (var p in H.Plates)
            {
                p.World = BeastLocal(p.Local.X, p.Local.Y, p.Local.Z); p.WorldN = BeastDir(p.Normal);
                var a = p.A; a.Kb = Vec3.Zero;
                if (!a.Dead) { a.Pos = p.World - new Vec3(0, 1.15f, 0); a.Yaw = H.Yaw; a.Vel = B.Vel; UpdateBoxes(a); a.Chest = p.World; }
            }
            if (!H.Dead) foreach (var a in PartsOf(H)) { a.Invuln = 0; a.Qi = 0; a.Ling = a.MaxLing; a.Dry = false; a.Fly = true; a.OnGround = false; a.Stagger = 0; a.Bind = 0; a.RootT = 0; a.MoveLockT = 0; }
        }
        IEnumerable<Actor> PartsOf(HuntState H) { yield return H.Body; foreach (var p in H.Plates) if (!p.A.Dead) yield return p.A; }

        /// <summary>把角色推出兽身(3D 胶囊, 略放大), 兽走过时把人挤开。</summary>
        void HuntPushOut()
        {
            var H = Hunt; var B = H.Body; float R = BeastBodyR + .7f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i]; if (a.Dead || a.Gone || IsBeastPart(a)) continue;
                Vec3 mid = a.Pos + new Vec3(0, .9f, 0), ab = B.HbB - B.HbA; float t = MathUtil.Clamp((mid - B.HbA).Dot(ab) / ab.LengthSq, 0, 1);
                Vec3 q = B.HbA + ab * t, d = mid - q; float dl = d.Length;
                if (dl >= R) continue;
                if (dl < .01f) { d = new Vec3(MathF.Cos(H.Yaw), 0, -MathF.Sin(H.Yaw)); dl = 1; }
                Vec3 push = d / dl * (R - dl);
                if (!a.Fly) push.Y = 0;
                a.Pos += push; UpdateBoxes(a);
            }
        }

        /// <summary>阵亡/破甲/兽死 的检测与结算。</summary>
        void HuntWatch()
        {
            var H = Hunt;
            foreach (var p in H.Plates) if (!p.Broken && p.A.Dead) PlateBroken(p);
            foreach (var a in H.Party)
                if (a.Dead && _huntDeadSeen.Add(a))
                {
                    H.Fallen.Add(a.Name); FlagLost(a);
                    if (!HuntSay("disciple_down", a.Name) && !H.Rival) Bark("陆沉", a.Name + "！", true);
                }
            for (int i = H.Minions.Count - 1; i >= 0; i--) if (H.Minions[i].Dead) H.Minions.RemoveAt(i);
            if (!H.Dead && H.Body.Dead)
            {
                H.Act = BeastAct.Dead; H.DeadT = Time; H.Speed = 0; H.Rocks.Clear();
                if (Script != null) foreach (var it in Script) it.Done = true;
                Burst(H.Body.Chest, 0xd8b070, 80, 14, 1.4f, 1.4f); DoShake(1f);
                HuntSay("beast_dead");
            }
        }

        void PlateBroken(BeastPlate p)
        {
            var H = Hunt; p.Broken = true; p.BreakT = Time;
            Burst(p.World, 0x8a7a66, 46, 11, 1.1f, 1.3f); Burst(p.World, 0xffb347, 24, 8, .8f, .9f); Sfx("shatter"); DoShake(.6f);
            Text(p.World + new Vec3(0, 2, 0), "破甲", "crit");
            if (!H.Enraged && H.Act != BeastAct.Ram) StartStagger(HB.STAGGER_T);
            HuntSay(H.PlatesBroken >= 4 ? "armor_gone" : "plate_break");
            // 盯这块甲的人改盯别的甲(没甲了就打兽身)
            foreach (var a in H.Party) if (a.Ai != null && a.Ai.Prefer == p.A.Kind) a.Ai.Prefer = NextPlateKind(H);
        }

        string NextPlateKind(HuntState H)
        {
            BeastPlate best = null; int bn = 99;
            foreach (var p in H.Plates)
            {
                if (p.Broken) continue; int n = 0; foreach (var a in H.Party) if (!a.Dead && a.Ai != null && a.Ai.Prefer == p.A.Kind) n++;
                if (n < bn) { bn = n; best = p; }
            }
            return best != null ? best.A.Kind : "hunt_beast";
        }

        void StartStagger(float t)
        {
            var H = Hunt; H.Rocks.RemoveAll(r => r.Age < .01f);
            H.Act = BeastAct.Stagger; H.ActT = 0; H.ActDur = t; H.Released = true; H.StaggerT = t; H.Speed = 0; H.ActSeq++;
        }

        // ================= 仇恨 =================
        void HuntThreatTick(float dt)
        {
            var H = Hunt; float k = MathF.Exp(-dt * HB.THREAT_DECAY);
            var keys = _threatKeys; keys.Clear(); keys.AddRange(H.Threat.Keys);
            foreach (var a in keys) H.Threat[a] *= k;
        }
        readonly List<Actor> _threatKeys = new List<Actor>();
        void AddThreat(Actor a, float v) { if (a == null || a.Team == Hunt.BeastTeam) return; var H = Hunt; H.Threat.TryGetValue(a, out float t); H.Threat[a] = t + v; }

        /// <summary>撼山兕眼里的"人": 不是兽这一方的都打(邪道第四章里正邪两边都是它的猎物)。</summary>
        bool HuntTargetable(Actor a) => a != null && !a.Dead && !a.Gone && a.Team != Hunt.BeastTeam && !(a.IsPlayer && HuntPlayerAfk);

        Actor PickBeastTarget()
        {
            var H = Hunt; Actor best = null; float bs = -1e9f;
            foreach (var a in Actors)
            {
                if (!HuntTargetable(a)) continue;
                H.Threat.TryGetValue(a, out float th);
                float d = HDist(a.Pos, H.Pos), s = th - d * .35f;
                if (a == H.Tgt) s += 8f;
                if (s > bs) { bs = s; best = a; }
            }
            return best;
        }

        // ================= 兽脑 =================
        void HuntBrain(float dt)
        {
            var H = Hunt; var B = H.Body;
            float hpK = B.Hp / B.MaxHp;
            H.CdStomp -= dt; H.CdBreath -= dt; H.CdTail -= dt; H.CdThrow -= dt; H.CdRoar -= dt;
            H.RetargetT -= dt;
            if (H.RetargetT <= 0 || H.Tgt == null || !HuntTargetable(H.Tgt)) { H.RetargetT = 1.5f; H.Tgt = PickBeastTarget(); }
            if (!H.Enraged && hpK <= H.EnrageAt && H.Act != BeastAct.Stagger) { StartEnrage(); return; }
            if (H.Phase == 1 && hpK <= HB.PHASE2_K) { H.Phase = 2; HuntSay("beast_phase2"); }
            if (H.Act == BeastAct.Stagger)
            {
                H.ActT += dt; H.StaggerT -= dt; H.Speed = 0;
                if (H.StaggerT <= 0) { H.Act = H.Enraged ? BeastAct.Run : BeastAct.Idle; H.ActT = 0; H.Gap = .8f; }
                return;
            }
            if (H.Act == BeastAct.Idle) { BeastWalk(dt); H.Gap -= dt; if (H.Gap <= 0) BeastChoose(); return; }
            if (H.Act == BeastAct.Run) { BeastRun(dt); return; }
            // —— 招式进行中 ——
            H.ActT += dt; H.Speed = 0;
            if (H.Act == BeastAct.Breath)
            {
                var t = H.Tgt; if (t != null && !t.Dead)
                {
                    float want = MathUtil.LookYaw(t.Pos.X - BeastMouth.X, t.Pos.Z - BeastMouth.Z), sw = H.Phase >= 2 ? HB.BREATH_SWEEP2 : HB.BREATH_SWEEP;
                    float da = MathF.Atan2(MathF.Sin(want - H.AimYaw), MathF.Cos(want - H.AimYaw)); H.AimYaw += MathUtil.Clamp(da, -sw * dt, sw * dt);
                }
                float dy = MathF.Atan2(MathF.Sin(H.AimYaw - H.Yaw), MathF.Cos(H.AimYaw - H.Yaw)); H.Yaw += MathUtil.Clamp(dy, -.5f * dt, .5f * dt);
            }
            if (!H.Released && H.ActT >= H.Wind) { H.Released = true; BeastRelease(); }
            if (H.Act == BeastAct.Breath && H.Released) BreathTick(dt);
            if (H.ActT >= H.ActDur)
            {
                H.Act = H.Enraged ? BeastAct.Run : BeastAct.Idle; H.ActT = 0;
                float g = Rng.Range(HB.GAP_MIN, HB.GAP_MAX); if (H.Phase >= 2) g *= HB.GAP2_K; H.Gap = g;
            }
        }

        float BeastTurn => Hunt.Enraged ? HB.TURN_RUN : Hunt.Phase >= 2 ? HB.TURN2 : HB.TURN;
        float FormSlow(Vec3 p) => Hunt.Formation && HDist(p, BeastValley.Center) < HB.RING_R ? HB.FORM_SLOW : 1f;

        /// <summary>朝 goal 转身(限速)并前行; 朝向偏差大时原地转。</summary>
        void BeastSteer(Vec3 goal, float speed, float dt)
        {
            var H = Hunt;
            float want = MathUtil.LookYaw(goal.X - H.Pos.X, goal.Z - H.Pos.Z);
            float da = MathF.Atan2(MathF.Sin(want - H.Yaw), MathF.Cos(want - H.Yaw)), tr = BeastTurn * dt;
            H.Yaw += MathUtil.Clamp(da, -tr, tr);
            float go = MathUtil.Clamp(1.4f - MathF.Abs(da) * 1.4f, 0, 1);
            H.Speed = MathUtil.Lerp(H.Speed, speed * go * FormSlow(H.Pos), 1 - MathF.Exp(-dt * 2.5f));
            var f = BFwd; H.Pos.X += f.X * H.Speed * dt; H.Pos.Z += f.Z * H.Speed * dt;
            float rr = MathF.Sqrt(H.Pos.X * H.Pos.X + H.Pos.Z * H.Pos.Z), lim = BeastValley.Radius - 25; if (rr > lim) { H.Pos.X *= lim / rr; H.Pos.Z *= lim / rr; }
            H.Pos.Y = GroundY(H.Pos); H.Gait += H.Speed * dt;
        }

        void BeastWalk(float dt)
        {
            var H = Hunt; var t = H.Tgt;
            Vec3 goal = BeastValley.Center;
            if (t != null)
            {
                goal = t.Pos; float d = HDist(goal, BeastValley.Center);
                if (d > HB.LEASH) { goal = BeastValley.Center + (goal - BeastValley.Center).Flat() * (HB.LEASH / d); }
            }
            float dist = HDist(goal, H.Pos), sp = H.Phase >= 2 ? HB.WALK2 : HB.WALK;
            if (t != null && HDist(t.Pos, H.Pos) < 15f) sp = 0;      // 已贴身: 原地转向
            if (dist < 6f) sp = 0;
            BeastSteer(goal, sp, dt);
        }

        // —— 选招 ——
        void BeastChoose()
        {
            var H = Hunt; var t = H.Tgt;
            float wStomp = 0, wBreath = 0, wTail = 0, wThrow = 0, wRoar = 0; Actor flier = null; float fBest = -1e9f;
            int nStomp = 0, nTail = 0; var sc = StompCenter; var tc = TailCenter;
            foreach (var a in Actors)
            {
                if (!HuntTargetable(a)) continue;
                float h = a.Pos.Y - GroundY(a.Pos);
                if (h < HB.STOMP_SAFE_H && HDist(a.Pos, sc) < HB.STOMP_R - 1) nStomp++;
                if (InTail(a, -2f)) nTail++;
                float d = HDist(a.Pos, H.Pos);
                if (a.Fly && h > HB.THROW_MIN_H && d < 80f && d > 14f) { H.Threat.TryGetValue(a, out float th); float s = th + h * .5f + Rng.Next() * 10; if (s > fBest) { fBest = s; flier = a; } }
            }
            if (H.CdStomp <= 0 && nStomp > 0) wStomp = 2.5f + nStomp * 1.5f;
            if (H.CdTail <= 0 && nTail > 0) wTail = 4f + nTail;
            if (H.CdThrow <= 0 && flier != null) wThrow = 3f;
            // 有人在插困兽旗: 撼山兕认得那面旗, 优先掷石砸人(主角须把它的注意力引开)
            if (H.CdThrow <= 0) foreach (var f in H.Flags)
                    if (f.Planter != null && !f.Planted && HuntTargetable(f.Planter) && HDist(f.Planter.Pos, H.Pos) > 14f) { flier = f.Planter; wThrow = 7f; break; }
            if (H.CdBreath <= 0 && t != null)
            {
                float ang = MathF.Abs(BeastAngle(t.Pos, H.Pos)), d = HDist(t.Pos, BeastMouth);
                if (ang < .6f && d < HB.BREATH_LEN - 4) wBreath = 4.5f;
            }
            if (H.CdRoar <= 0 && H.Minions.Count < HB.MINION_CAP) wRoar = 5f;
            float sum = wStomp + wBreath + wTail + wThrow + wRoar;
            if (sum <= 0) { H.Gap = .4f; return; }
            float r = Rng.Next() * sum;
            if ((r -= wStomp) < 0) BeginAct(BeastAct.Stomp, HB.STOMP_WIND, HB.STOMP_WIND + .9f);
            else if ((r -= wBreath) < 0) { BeginAct(BeastAct.Breath, HB.BREATH_WIND, HB.BREATH_WIND + HB.BREATH_DUR + .5f); H.AimYaw = MathUtil.LookYaw(t.Pos.X - BeastMouth.X, t.Pos.Z - BeastMouth.Z); }
            else if ((r -= wTail) < 0) BeginAct(BeastAct.Tail, HB.TAIL_WIND, HB.TAIL_WIND + 1f);
            else if ((r -= wThrow) < 0) { BeginAct(BeastAct.Throw, HB.THROW_WIND, HB.THROW_WIND + .8f); H.Tgt = flier; H.AimPos = flier.Pos; }
            else BeginAct(BeastAct.Roar, HB.ROAR_WIND, HB.ROAR_WIND + 1f);
        }

        void BeginAct(BeastAct act, float wind, float dur)
        {
            var H = Hunt; float k = H.Phase >= 2 ? .85f : 1f;
            H.Act = act; H.ActT = 0; H.Wind = wind * k; H.ActDur = dur * k; H.Released = false; H.Speed = 0; H.ActSeq++;
            switch (act)
            {
                case BeastAct.Stomp: H.CdStomp = HB.STOMP_CD; H.AimPos = StompCenter; HuntSay("stomp", null, false); Sfx("cue"); break;
                case BeastAct.Breath: H.CdBreath = HB.BREATH_CD; HuntSay("breath", null, false); break;
                case BeastAct.Tail: H.CdTail = HB.TAIL_CD; H.AimPos = TailCenter; HuntSay("tail", null, false); break;
                case BeastAct.Throw: H.CdThrow = HB.THROW_CD; HuntSay("rock", null, false); break;
                case BeastAct.Roar: H.CdRoar = HB.ROAR_CD; HuntSay("roar", null, false); break;
            }
        }

        bool InTail(Actor a, float margin)
        {
            var tc = TailCenter; float d = HDist(a.Pos, tc), h = a.Pos.Y - GroundY(a.Pos);
            if (d > HB.TAIL_R + margin || h > HB.TAIL_H + margin) return false;
            float ang = MathF.Abs(BeastAngle(a.Pos, tc));
            return ang > MathF.PI - HB.TAIL_HALF - margin * .03f;
        }

        /// <summary>点是否在吐息锥内(margin: 角度/长度的放宽, 用于 AI 预判)。</summary>
        public bool InBreath(Vec3 p, float margin = 0)
        {
            var H = Hunt; var m = BeastMouth; float dx = p.X - m.X, dz = p.Z - m.Z, d = MathF.Sqrt(dx * dx + dz * dz);
            if (d > HB.BREATH_LEN + margin * 3) return false;
            float a = MathF.Atan2(MathF.Sin(MathUtil.LookYaw(dx, dz) - H.AimYaw), MathF.Cos(MathUtil.LookYaw(dx, dz) - H.AimYaw));
            float half = HB.BREATH_HALF + margin * .1f + (d < 4 ? .6f : 0);
            if (MathF.Abs(a) > half) return false;
            float g = GroundY(p); return p.Y < m.Y + d * .45f + 3f + margin && p.Y > g - 1.5f;
        }

        // —— 出手 ——
        void BeastRelease()
        {
            var H = Hunt;
            switch (H.Act)
            {
                case BeastAct.Stomp:
                {
                    var c = StompCenter; DoShake(.9f); Sfx("shatter"); Burst(c + new Vec3(0, .5f, 0), 0x8a7a66, 60, 16, 1.1f, 1.6f);
                    foreach (var a in Actors)
                    {
                        if (!HuntTargetable(a)) continue; float d = HDist(a.Pos, c), h = a.Pos.Y - GroundY(a.Pos);
                        if (d > HB.STOMP_R || h > HB.STOMP_SAFE_H) continue;
                        HitAlly(a, HB.STOMP_DMG * (1 - .45f * d / HB.STOMP_R), c, 11f, .6f);
                    }
                    break;
                }
                case BeastAct.Tail:
                {
                    var c = TailCenter; DoShake(.6f); Sfx("wave"); Burst(BeastLocal(0, 4, -16), 0x8a7a66, 30, 12, .8f, 1.2f);
                    foreach (var a in Actors) if (HuntTargetable(a) && InTail(a, 0)) HitAlly(a, HB.TAIL_DMG, c, HB.TAIL_KB, .8f);
                    break;
                }
                case BeastAct.Throw:
                {
                    var t = H.Tgt; if (t == null || t.Dead) break;
                    float side = BeastAngle(t.Pos, H.Pos) >= 0 ? 1 : -1; var from = BeastLocal(side * 3.5f, 13.5f, 9f);
                    float dist = from.DistanceTo(t.Chest), tt = dist / HB.ROCK_SPEED;
                    var aim = t.Chest + t.Vel * (tt * .8f);
                    var v = (aim - from).Normalized() * HB.ROCK_SPEED; v.Y += .5f * HB.ROCK_GRAV * tt;
                    H.Rocks.Add(new BeastRock { Pos = from, Vel = v, Tgt = t }); Sfx("swish"); Burst(from, 0x8a7a66, 14, 6, .5f, .9f);
                    break;
                }
                case BeastAct.Roar:
                {
                    DoShake(.7f); Sfx("cue"); Burst(BeastMouth, 0xffd8a0, 40, 18, .9f, 1.4f);
                    foreach (var a in Actors)
                    {
                        if (!HuntTargetable(a)) continue; float d = HDist(a.Pos, H.Pos);
                        if (d < HB.ROAR_PUSH_R + 8) { Vec3 dir = (a.Pos - H.Pos).Flat(); if (dir.LengthSq > .01f) a.Kb += dir.Normalized() * 9f; a.Stagger = MathF.Max(a.Stagger, .5f); }
                    }
                    foreach (var f in H.Flags) if (!f.Planted && f.Progress > 0) f.Progress = MathF.Max(0, f.Progress - .5f);      // 兽吼震散插旗的灵力
                    if (!H.Enraged) SummonMinions();
                    break;
                }
                case BeastAct.Ram:
                {
                    DoShake(1f); Sfx("shatter"); H.BarrierHp--; H.BarrierFlash = 1f;
                    var hit = BeastLocal(0, 6, 16); Burst(hit, 0xffe08a, 60, 16, 1f, 1.4f);
                    var back = -BFwd; H.Pos += back * 4f; H.Pos.Y = GroundY(H.Pos);
                    if (H.BarrierHp <= 0) { H.Formation = false; H.FormationBroken = true; foreach (var f in H.Flags) f.Planted = false; HuntSay("barrier_break"); HuntHint("困兽阵被撞碎了！撼山兕要冲回兽穴——拦住它！", 4f); }
                    else HuntSay("ram");
                    break;
                }
            }
        }

        /// <summary>撼山兕的招式打中盟友/主角: 经护体真气的正常伤害 + 击退 + 硬直; 插旗中的人插旗进度倒退。</summary>
        void HitAlly(Actor a, float dmg, Vec3 from, float kb, float stagger)
        {
            if (HurtActor(a, dmg * Hunt.DmgK / MathF.Max(.1f, a.St.Pow), from))
            {
                Vec3 d = (a.Pos - from).Flat(); if (d.LengthSq > .01f) a.Kb += d.Normalized() * kb;
                a.Stagger = MathF.Max(a.Stagger, stagger);
                foreach (var f in Hunt.Flags) if (f.Planter == a && !f.Planted) f.Progress = MathF.Max(0, f.Progress - HB.PLANT_HIT_LOSS);
            }
        }

        void BreathTick(float dt)
        {
            var H = Hunt; var m = BeastMouth;
            if (Rng.Next() < dt * 20) { var dir = new Vec3(MathF.Sin(H.AimYaw), -.18f, MathF.Cos(H.AimYaw)); Burst(m + dir * Rng.Range(3, HB.BREATH_LEN * .8f), 0xffa040, 3, 4, .5f, 1.6f); }
            foreach (var a in Actors)
            {
                if (!HuntTargetable(a) || !InBreath(a.Chest)) continue;
                _breathT.TryGetValue(a, out float t);
                if (Time - t < HB.BREATH_GAP) continue;
                _breathT[a] = Time; HitAlly(a, HB.BREATH_TICK, m, 3f, .2f); Text(a.Chest + new Vec3(0, .4f, 0), "灼", "hurt");
            }
        }

        void SummonMinions()
        {
            var H = Hunt; int n = Math.Min(HB.MINION_N, HB.MINION_CAP - H.Minions.Count);
            for (int i = 0; i < n; i++)
            {
                float a = H.Yaw + (i - (n - 1) * .5f) * .9f; var p = BeastLocal(0, 0, 0) + new Vec3(MathF.Sin(a) * 14, 0, MathF.Cos(a) * 14);
                var s = new ActorSpec { Kind = "blood_bird", Name = "岩鹞", Look = "blood_crow", Team = H.BeastTeam, Realm = 1, Stage = 1, Fly = true, HbR = .7f, X = p.X, Y = GroundY(p) + 12 + i * 2, Z = p.Z,
                    Loadout = new Loadout { Swords = 0, Orb = 2, Pofog = 0, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false },
                    Ai = new AiState { Skill = .55f, Sense = true, CanFly = true, WantFly = true, Want = 9, AtkMin = 2.2f, AtkMax = 3.8f, Aggr = 1f, WaveP = 0, BeamP = 0, PalmP = 0, DefP = .3f } };
                var m = SpawnUnit(s); m.Yaw = a; Burst(m.Chest, 0x8a7a66, 16, 6, .6f, .7f); H.Minions.Add(m);
            }
            if (n > 0) { EAlive = Count(Team.Enemy); HuntSay("minion"); }
        }

        // —— 破围 ——
        void StartEnrage()
        {
            var H = Hunt; H.Enraged = true; H.EnrageT = Time; H.Phase = 3;
            H.Act = BeastAct.Roar; H.ActT = 0; H.Wind = 1.6f; H.ActDur = 2.6f; H.Released = false; H.Speed = 0; H.ActSeq++;
            HuntSay("breakout"); HuntHint(H.Formation ? "撼山兕要破围逃回兽穴——困兽阵还能挡住它几下，趁现在猛攻！" : "撼山兕要冲回兽穴！困兽阵未成——拼死拦住它！", 6f);
        }

        void BeastRun(float dt)
        {
            var H = Hunt; var lair = BeastValley.Lair;
            if (HDist(H.Pos, lair) < HB.ESCAPE_R) { HuntEscape(); return; }
            // 困兽阵: 阵内的兽撞到阵壁就撞阵
            float rc = HDist(H.Pos, BeastValley.Center);
            if (H.Formation && rc < HB.RING_R && rc > HB.RING_R - 9f)
            {
                var next = H.Pos + BFwd * 4f; if (HDist(next, BeastValley.Center) > rc)
                { H.Act = BeastAct.Ram; H.ActT = 0; H.Wind = HB.RAM_WIND; H.ActDur = HB.RAM_WIND + HB.RAM_REST; H.Released = false; H.Speed = 0; H.ActSeq++; return; }
            }
            // 边跑边甩尾 / 踩踏挡路的人
            H.Gap -= dt;
            if (H.Gap <= 0)
            {
                H.Gap = .5f; int nT = 0, nS = 0; foreach (var a in Actors) { if (!HuntTargetable(a)) continue; if (InTail(a, -2)) nT++; if (a.Pos.Y - GroundY(a.Pos) < HB.STOMP_SAFE_H && HDist(a.Pos, StompCenter) < HB.STOMP_R - 3) nS++; }
                if (nT > 0 && H.CdTail <= 0 && Rng.Next() < .5f) { BeginAct(BeastAct.Tail, HB.TAIL_WIND, HB.TAIL_WIND + .6f); return; }
                if (nS > 0 && H.CdStomp <= 0 && Rng.Next() < .4f) { BeginAct(BeastAct.Stomp, HB.STOMP_WIND, HB.STOMP_WIND + .6f); return; }
            }
            BeastSteer(lair, HB.RUN * H.RunK, dt);
        }

        void HuntEscape()
        {
            var H = Hunt; H.Escaped = true; H.Speed = 0;
            foreach (var a in PartsOf(H)) GoneActor(a);
            foreach (var m in H.Minions) if (!m.Dead) GoneActor(m);
            HuntSay("escaped"); HuntFail("撼山兕逃回了兽穴。养好伤，它还会再出来。");
        }

        void HuntFail(string text)
        {
            if (HuntFailed) return;
            if (Hunt != null && Hunt.Rival) { HuntFailed = true; HuntFailText = text; EvilFail(text); return; }      // 邪道第四章: 兽逃回兽穴 = 妖丹没了
            HuntFailed = true; HuntFailText = text; Mode = GameMode.Wait;
            OnHuntFailed?.Invoke(text);
        }

        // ================= 掷石 =================
        void HuntRocks(float dt)
        {
            var H = Hunt;
            for (int i = H.Rocks.Count - 1; i >= 0; i--)
            {
                var r = H.Rocks[i]; r.Age += dt; r.Vel.Y -= HB.ROCK_GRAV * dt; r.Pos += r.Vel * dt;
                bool boom = r.Age > 4f || r.Pos.Y < GroundY(r.Pos) + .3f; Actor direct = null;
                if (!boom)
                    foreach (var a in Actors)
                    {
                        if (!HuntTargetable(a)) continue; float rr = HB.ROCK_R + a.HbR + .3f;
                        if (a.Chest.DistanceSq(r.Pos) < rr * rr) { direct = a; boom = true; break; }
                    }
                if (!boom)
                    foreach (var w in Weapons)
                    {
                        if (w.State != WState.Fly || w.Team == H.BeastTeam) continue; float rr = HB.ROCK_R + w.R + .4f;
                        if (w.Pos.DistanceSq(r.Pos) < rr * rr)
                        {   // 飞剑击碎巨石
                            EndFly(w); Text(r.Pos, "碎石", "clash"); Burst(r.Pos, 0x9a8f80, 24, 9, .6f, .8f); Sfx("shatter");
                            H.Rocks.RemoveAt(i); r.Live = false; break;
                        }
                    }
                if (!r.Live) continue;
                if (!boom) continue;
                Burst(r.Pos, 0x8a7a66, 30, 10, .8f, 1.2f); Sfx("shatter");
                foreach (var a in Actors)
                {
                    if (!HuntTargetable(a)) continue;
                    if (a == direct) { HitAlly(a, HB.ROCK_DMG, r.Pos, 10f, .5f); continue; }
                    float d = a.Chest.DistanceTo(r.Pos); if (d < HB.ROCK_SPLASH) HitAlly(a, HB.ROCK_DMG * .5f, r.Pos, 6f, .3f);
                }
                H.Rocks.RemoveAt(i);
            }
        }

        // ================= 困兽旗 =================
        void HuntFlagsTick(float dt)
        {
            var H = Hunt; if (H.Formation || H.FormationBroken) return;
            var P = Player;
            if (!H.Lured)
            {
                if (HDist(H.Pos, BeastValley.Center) < 20f || H.Elapsed > 45f) { H.Lured = true; HuntSay("lured"); HuntHint("撼山兕踏进谷心了——插旗！", 3f); }
                else return;
            }
            foreach (var f in H.Flags)
            {
                if (f.Planted) continue;
                if (f.Tainted) { f.Planter = null; f.Assigned = null; f.Progress = 0; continue; }      // 血煞印污了旗座: 再也插不上
                if (f.Assigned != null && (f.Assigned.Dead || f.Assigned.Gone)) f.Assigned = null;
                if (f.Assigned == null) f.Assigned = PickFlagBearer(f);
                f.Planter = null;
                foreach (var a in Actors)
                {
                    if (a.Dead || a.Gone || a.Team != H.PartyTeam) continue;
                    if (!(a.IsPlayer && !H.Rival) && a != f.Assigned) continue;
                    if (HDist(a.Pos, f.Pos) > HB.PLANT_REACH || a.Pos.Y - GroundY(a.Pos) > 3f) continue;
                    f.Planter = a; break;
                }
                if (f.Planter != null)
                {
                    f.Progress += dt / (f.Planter.IsPlayer ? HB.PLANT_T_PLAYER : HB.PLANT_T); AddThreat(f.Planter, HB.THREAT_PLANT * dt);
                    if (f.Progress >= 1)
                    {
                        f.Progress = 1; f.Planted = true; f.PlantedT = Time;
                        Burst(f.Pos + new Vec3(0, 4, 0), 0xffe08a, 30, 8, .8f, .8f); Sfx("cue");
                        int n = H.FlagsPlanted;
                        if (n >= 4) FormationOn();
                        else if (!HuntSayAs("flag_planted", f.Planter.Name)) HuntSay("flag_planted");
                        if (n < 4) HuntHint("困兽旗 " + n + "/4", 2.5f);
                    }
                }
                else f.Progress = MathF.Max(0, f.Progress - dt * .06f);
            }
            if (P != null && !P.Dead && Time - _huntHintT > 20)
            {
                bool orphan = false; foreach (var f in H.Flags) if (!f.Planted && f.Assigned == null) orphan = true;
                if (orphan) { _huntHintT = Time; HuntHint("执旗的同门倒下了——亲自去谷心四角插下困兽旗(站定片刻)", 4f); }
            }
        }

        bool HuntSayAs(string key, string who)
        {
            var src = Story4?.Bark(key); if (src == null) return false;
            var pool = new List<DialogueLine>(); foreach (var l in src) if (l.Who == who) pool.Add(l);
            if (pool.Count == 0) return false; var p = pool[Rng.Int(pool.Count)]; return Bark(p.Who, p.Text, true);
        }

        Actor PickFlagBearer(HuntFlag f)
        {
            var H = Hunt; Actor best = null; float bd = 1e9f;
            foreach (var a in H.Party)
            {
                if (a.Dead || a.Gone || a.Kind == "lin") continue;
                bool busy = false; foreach (var g in H.Flags) if (g != f && !g.Planted && g.Assigned == a) busy = true;
                if (busy) continue; float d = HDist(a.Pos, f.Pos); if (d < bd) { bd = d; best = a; }
            }
            return best;
        }

        void FlagLost(Actor a) { foreach (var f in Hunt.Flags) if (f.Assigned == a && !f.Planted) f.Assigned = null; }

        void FormationOn()
        {
            var H = Hunt; H.Formation = true; H.FormationT = Time; H.BarrierHp = HB.BARRIER_HITS;
            DoShake(.6f); Sfx("cue"); HuntSay("formation");
            bool inside = HDist(H.Pos, BeastValley.Center) < HB.RING_R;
            if (inside && !H.Enraged && H.Act != BeastAct.Stagger) StartStagger(HB.FORM_STAGGER_T);
            HuntHint(inside ? "困兽阵成！撼山兕被锁链拽住——身法迟滞、甲身受创加重" : "困兽阵成，但撼山兕已在阵外……", 5f);
        }

        // ================= 伤害 =================
        /// <summary>HookIncomingDamage: 兽身/玄甲自己结算(返回 0 让 HurtActor 不再处理)。</summary>
        float HuntDamage(Actor B, float dmg, Vec3 from)
        {
            if (!HuntOn || !IsBeastPart(B) || B.Dead) return dmg;
            var H = Hunt; if (H.Dead) return 0;
            var src = HuntAttacker(from);
            if (H.Rival) dmg = MathF.Min(dmg, HB.HIT_CAP_RIVAL);      // 幽冥刺按最大气血比例结算, 对数千血的巨兽要封顶
            float formK = H.Formation && HDist(H.Pos, BeastValley.Center) < HB.RING_R ? HB.FORM_DMG_K : 1f;
            Actor tgt = B; float k = formK; bool armored = false;
            if (B == H.Body)
            {
                BeastPlate near = null; float nd = HB.PLATE_SNAP * HB.PLATE_SNAP;
                foreach (var p in H.Plates) { if (p.Broken) continue; float d = p.World.DistanceSq(from); if (d < nd) { nd = d; near = p; } }
                if (near != null) tgt = near.A;
                else
                {
                    k *= HB.ARMOR_K0 + HB.ARMOR_STEP * H.PlatesBroken; armored = H.PlatesBroken < 4;
                    if (H.Act == BeastAct.Stagger) k *= HB.STAGGER_K;
                }
            }
            float v = dmg * k; if (v <= 0) return 0;
            if (H.Rival && src != null && src.Team == H.PartyTeam) v *= H.PartyDmgK;
            AddThreat(src, v * (src != null && src.IsPlayer ? HB.THREAT_PLAYER_K : 1f));
            H.OnPartHit?.Invoke(src, v);
            if (tgt == H.Body && tgt.Hp - v <= 0)
            {   // 兽死: 先清掉玄甲与岩鹞, 让 KillActor 把它算作最后一个敌人(慢动作 + 结算)
                foreach (var p in H.Plates) if (!p.A.Dead) { p.A.Dead = true; p.A.Hp = 0; p.Broken = true; }
                foreach (var m in H.Minions) if (!m.Dead) { m.Hp = 0; m.Dead = true; Burst(m.Chest, 0x8a7a66, 12, 6, .5f, .6f); }
            }
            tgt.Hp -= v;
            string txt = v >= 1 ? ((int)MathUtil.JsRound(v)).ToString() : v.ToString("0.0");
            if (armored) { Text(from, txt, "qi"); Burst(from, 0x9a8f80, 5, 4, .3f, .5f); }
            else { Text(tgt == H.Body ? from : tgt.Chest, txt, v >= 20 ? "crit" : "dmg"); Burst(from, tgt == H.Body ? 0xffc070 : 0xd8c8a8, 6, 6, .35f, .5f); }
            if (Rng.Next() < .35f) Sfx("hit");
            if (tgt.Hp <= 0) { tgt.Hp = 0; KillActor(tgt); }
            return 0;
        }

        Actor HuntAttacker(Vec3 from)
        {
            var bt = Hunt.BeastTeam;
            for (int i = 0; i < Weapons.Count; i++) { var w = Weapons[i]; if (w.Team != bt && w.Pos.DistanceSq(from) < .01f) return w.Owner; }
            for (int i = 0; i < Actors.Count; i++) { var a = Actors[i]; if (a.Team != bt && a.Chest.DistanceSq(from) < .01f) return a; }
            return null;
        }

        // ================= 兽身与玄甲不走 AI =================
        /// <summary>UpdateEnemies: 撼山兕的兽身/玄甲由 Sim.Hunt 驱动(返回 true = 跳过 AI 与 MoveActor)。</summary>
        bool HuntBeastPart(Actor A) => HuntOn && IsBeastPart(A);

        // ================= 盟友走位(AiBrain.Think 之后改写移动意图) =================
        /// <summary>闪避前摇 > 插困兽旗 > 占位打甲(不站在兽首吐息区里)。</summary>
        void HuntSteer(Actor A, float dt)
        {
            if (!HuntOn || A.IsPlayer || A.Ai == null || A.Dead || A.Gone) return;
            var H = Hunt; if (H.Dead || H.Escaped) return;
            if (H.Rival ? !H.Party.Contains(A) : A.Team != H.PartyTeam) return;      // 邪道第四章: 只管围猎队, 墨寒的同伴自己行动
            if (HuntDodge(A)) return;
            if (HuntPlantSteer(A)) return;
            HuntEngage(A);
        }

        float HuntReact(Actor A)
        {
            uint h = (uint)(A.Id * 73856093) ^ (uint)(Hunt.ActSeq * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return HB.REACT0 + (1 - A.Ai.Skill) * HB.REACT_SK + (h % 1000) / 1000f * HB.REACT_RND;
        }

        bool HuntDodge(Actor A)
        {
            var H = Hunt; float react = HuntReact(A), h = A.Pos.Y - GroundY(A.Pos);
            Vec3 flee = Vec3.Zero; bool up = false;
            switch (H.Act)
            {
                case BeastAct.Stomp:
                    if (!H.Released && H.ActT >= react && h < HB.STOMP_SAFE_H + 1.5f)
                    { var c = StompCenter; if (HDist(A.Pos, c) < HB.STOMP_R + 3) { flee = (A.Pos - c).Flat(); up = A.Fly; } }
                    break;
                case BeastAct.Breath:
                    if (H.ActT >= react && InBreath(A.Chest, 4f))
                    {
                        var m = BeastMouth; var dir = new Vec3(MathF.Sin(H.AimYaw), 0, MathF.Cos(H.AimYaw)); var side = new Vec3(dir.Z, 0, -dir.X);
                        float s = (A.Pos - m).Dot(side) >= 0 ? 1 : -1; flee = side * s - dir * .25f;
                    }
                    break;
                case BeastAct.Tail:
                    if (!H.Released && H.ActT >= react && InTail(A, 3f)) { flee = (A.Pos - TailCenter).Flat(); up = A.Fly && h < HB.TAIL_H + 4; }
                    break;
            }
            if (flee.LengthSq < 1e-4f)
                foreach (var r in H.Rocks)
                {
                    if (r.Age < react * .7f) continue;
                    Vec3 rel = A.Chest - r.Pos; float v2 = r.Vel.LengthSq; float t = MathUtil.Clamp(rel.Dot(r.Vel) / v2, 0, 3);
                    if (t > 1.4f) continue; Vec3 miss = rel - r.Vel * t; if (miss.Length > HB.ROCK_R + 3f) continue;
                    var side = new Vec3(r.Vel.Z, 0, -r.Vel.X); if (side.LengthSq < 1e-4f) side = new Vec3(1, 0, 0);
                    flee = side.Normalized() * (miss.Dot(side) >= 0 ? 1 : -1); break;
                }
            if (flee.LengthSq < 1e-4f && !up) return false;
            Vec3 mv = flee.LengthSq > 1e-4f ? flee.Normalized() : Vec3.Zero;
            if (A.Fly) mv.Y = up ? 1f : 0f;
            mv = AiBrain.SafeFleeDir(A, mv, this, AiBrain.AvFoot);
            if (mv.LengthSq > 1) mv = mv.Normalized();
            A.Mv = mv; A.WantDash = A.Ling > 6 && !A.Dry;
            return true;
        }

        bool HuntPlantSteer(Actor A)
        {
            var H = Hunt; if (H.Formation || H.FormationBroken || !H.Lured) return false;
            HuntFlag f = null; foreach (var g in H.Flags) if (!g.Planted && g.Assigned == A) { f = g; break; }
            if (f == null) return false;
            bool urgent = H.Enraged || H.Elapsed > 150f;
            float bd = HDist(H.Pos, f.Pos);
            if (!urgent && bd < HB.PLANT_SAFE && f.Planter != A) return false;      // 兽在旗位附近: 先等主角把它引开
            Vec3 d = (f.Pos - A.Pos).Flat(); float dist = d.Length; Vec3 mv;
            float gy = GroundY(A.Pos);
            if (dist > HB.PLANT_REACH * .55f)
            {
                mv = d / dist; A.WantDash = dist > 18f && A.Ling > A.MaxLing * .25f;
                if (A.Fly) mv.Y = MathUtil.Clamp(((dist < 15 ? gy + 1f : gy + 6f) - A.Pos.Y) * .5f, -1, 1);
            }
            else { mv = Vec3.Zero; A.WantDash = false; if (A.Fly) mv.Y = MathUtil.Clamp((gy + .8f - A.Pos.Y) * .8f, -1, 1); }
            if (mv.LengthSq > 1) mv = mv.Normalized();
            A.Mv = mv; return true;
        }

        void HuntEngage(Actor A)
        {
            var H = Hunt; var t = A.Target; if (t == null || !IsBeastPart(t) || t.Dead) return;
            Vec3 anchor = t.Chest, n;
            BeastPlate pl = null; foreach (var p in H.Plates) if (p.A == t) pl = p;
            if (pl != null) n = pl.WorldN;
            else { n = (A.Pos - anchor).Flat(); n = n.LengthSq > .01f ? n.Normalized() : new Vec3(1, 0, 0); n.Y = .35f; }
            float ang = ((A.Id * 7) % 5 - 2) * .3f, c = MathF.Cos(ang), s = MathF.Sin(ang);
            n = new Vec3(n.X * c + n.Z * s, n.Y, -n.X * s + n.Z * c);
            Vec3 slot = anchor + n.Normalized() * 13f;
            // 不站在兽首前方(吐息/震地区): 往侧面挪
            float a = BeastAngle(slot, H.Pos), dd = HDist(slot, H.Pos);
            if (MathF.Abs(a) < .75f && dd < 50f)
            {
                float rot = (a >= 0 ? 1 : -1) * (.95f - MathF.Abs(a)); var rel = slot - H.Pos; float cr = MathF.Cos(rot), sr = MathF.Sin(rot);
                slot = H.Pos + new Vec3(rel.X * cr + rel.Z * sr, rel.Y, -rel.X * sr + rel.Z * cr);
            }
            slot.Y = MathF.Max(slot.Y, GroundY(slot) + 1.5f);
            Vec3 d = slot - A.Pos; if (!A.Fly) d.Y = 0; float dl = d.Length;
            Vec3 mv;
            if (dl > 2.5f) { mv = d / dl; A.WantDash = dl > 28f && A.Ling > A.MaxLing * .45f; }
            else mv = A.Mv * .3f;
            if (mv.LengthSq > 1) mv = mv.Normalized();
            A.Mv = mv;
        }
    }
}
