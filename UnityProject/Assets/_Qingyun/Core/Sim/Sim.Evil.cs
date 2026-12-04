using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道 · 雾都线两章的关卡流程(见 Docs/SETTINGS_邪道线·风雨楼·心灯庙.md 第 4 节)。
    // evil_ambush  第一章·山道截杀: 墨寒(筑基后期) 截杀韩松、苏芷(青云筑基前期), 两人分头逃, 跑掉一个即失败。
    // evil_temple  第二章·夜袭灵光寺: 墨寒(结丹初期) + 血羽鸦 vs 明灯禅师(结丹中期) + 林川/秦岳/白露(护寺阵固守, 五分钟元婴驰援: Sim.EvilTemple.cs)。

    public partial class AiState
    {
        /// <summary>山道截杀: 0 = 未察觉(边走边聊), 1 = 逃跑中。</summary>
        public int FleeStage;
    }

    public partial class Actor
    {
        /// <summary>逃跑/行走航点(Core 坐标, 仅用 X/Z)。</summary>
        public List<Vec3> FleePath;
        /// <summary>明灯禅师"心灯不灭"已喊过。</summary>
        public bool EvilHalfBark;
    }

    public partial class Sim
    {
        public const string EvilUnlockKey = "qy.evil.unlocked";
        public bool EvilFight => FightKind == "evil_ambush" || FightKind == "evil_temple" || FightKind == "evil_palace";
        /// <summary>山道截杀: 目标已经察觉墨寒并分头逃跑。</summary>
        public bool EvilAlarm;
        /// <summary>任务失败(有人跑掉)。</summary>
        public bool EvilFailed; public string EvilFailText = "";
        /// <summary>任务失败回调(UI 显示失败横幅)。</summary>
        public Action<string> OnEvilFailed;
        public Actor EvilHan, EvilSu, EvilMonk; public readonly List<Actor> EvilTargets = new List<Actor>();
        public Structure EvilLamp;
        bool _evilBell; StoryLines _bkS1, _bkS2, _bkS3; bool _evilStories;

        /// <summary>两条逃跑路线的终点名(1 青云关 / 2 江口渡)。</summary>
        public static string EvilEndName(int route) => route == 1 ? "青云关" : route == 2 ? "江口渡" : "岔口";
        public static Vec3 EvilEnd(int route) { var n = MountainPath.Routes[route]; var e = n[n.Length - 1]; return new Vec3(e.X, e.H, e.Z); }
        public static float FlatDist(Vec3 a, Vec3 b) { float dx = a.X - b.X, dz = a.Z - b.Z; return MathF.Sqrt(dx * dx + dz * dz); }

        // ================= 主角: 墨寒 =================
        /// <summary>把主角换成墨寒(风雨楼杀手)。已经是墨寒则原样返回。</summary>
        Actor EnsureMohan()
        {
            var old = Player; if (old != null && old.Tag == "mohan") return old;
            if (old != null) RemoveActor(old);
            var P = CreatePlayer("墨寒"); P.Tag = "mohan"; return P;
        }

        void SetupMohan(Actor P, int realm, int stage, int gongfaLv)
        {
            Sects.Apply(P, "fengyu", gongfaLv); P.Realm = realm; P.Stage = stage;
            if (GongfaLv(P, "guanwei") <= 0) P.Gongfa.Add(new GongfaLv("guanwei", gongfaLv));      // 邪道线主角也会神识(观微诀, G 开关、辅助瞄准)
            // 风雨楼不用飞剑/剑气: 去掉创建主角时默认生成的飞剑与剑气
            foreach (var w in P.Swords) Weapons.Remove(w); P.Swords.Clear();
            foreach (var w in P.Waves) Weapons.Remove(w); P.Waves.Clear();
            EnsurePools(P); ApplyRealm(P);
        }

        /// <summary>离开邪道线: 换回陆沉(新建主角, 法宝由各入口重新配置), 恢复正道台词。</summary>
        public void RestoreHero()
        {
            ExitTower();      // 试剑塔主角也换回陆沉(Sim.Tower.cs)
            RestoreStories();
            var P = Player; if (P == null || P.Tag != "mohan") return;
            RemoveActor(P); var N = CreatePlayer(); N.Input.CamPos = new Vec3(0, 3, 12);
        }

        /// <summary>邪道关卡里不用正道台词库(受伤/击杀喊话改成墨寒的杀手心声)。</summary>
        void SwapEvilStories()
        {
            if (!_evilStories) { _bkS1 = Story1; _bkS2 = Story2; _bkS3 = Story3; _evilStories = true; }
            var s = new StoryLines();
            s.Barks["hurt"] = new List<DialogueLine> { new DialogueLine("墨寒", "啧。皮肉伤。"), new DialogueLine("墨寒", "下手倒挺黑。") };
            s.Barks["win_minion"] = new List<DialogueLine> { new DialogueLine("墨寒", "一个。"), new DialogueLine("墨寒", "下一个。"), new DialogueLine("墨寒", "楼里的规矩：不留活口。") };
            Story1 = s; Story2 = null; Story3 = null;
        }
        void RestoreStories()
        {
            if (!_evilStories) return;
            Story1 = _bkS1; Story2 = _bkS2; Story3 = _bkS3; _evilStories = false;
        }

        // ================= 开战 =================
        /// <summary>StartFight 的邪道分支: kind 不是邪道关卡时返回 false。</summary>
        bool StartEvilFight(string kind)
        {
            if (kind == "evil_palace") return StartEvilPalace();      // 第三章·古修洞府(Sim.Evil3.cs)
            if (kind == Evil4Kind) return StartEvil4();      // 第四章·断云谷夺丹(Sim.Evil4.cs)
            if (kind == Evil5Kind) return StartEvil5();      // 第五章·皇城(Sim.Evil5.cs)
            if (kind != "evil_ambush" && kind != "evil_temple") return false;
            bool ambush = kind == "evil_ambush";
            FightKind = kind; Sandbox = false; Spar = false;
            RemoveEnemies();
            string want = ambush ? "mountain_path" : "lingguang_temple";
            if (Env.Kind != want || !ambush) LoadScene(want);           // 灵光寺每次重建(建筑耐久复原)
            ResetEdgeThought(); Mortals.Clear(); Junior = null;
            EvilAlarm = false; EvilFailed = false; EvilFailText = ""; _evilBell = false; EvilHan = EvilSu = EvilMonk = null; EvilTargets.Clear(); EvilLamp = null;
            SwapEvilStories();

            var P = EnsureMohan();
            if (ambush) SetupMohan(P, Tuning.R_JIDI, StoryTune.AmbushHeroStage, StoryTune.AmbushHeroGongfa); else SetupMohan(P, 2, StoryTune.TempleHeroStage, StoryTune.TempleHeroGongfa);      // 山道截杀: 筑基后期(设定第 4 节)
            EnemyRealm = ambush ? Tuning.R_JIDI : 2;

            var sc = new List<ScriptedBark>();
            if (ambush)
            {
                // 两人自南段走来, 墨寒埋伏在岔口西侧山坡
                float hz = StoryTune.AmbushStartZ, hx = SouthPathX(hz);      // 两人出现在南段山道上的位置(离岔口越近, 察觉时越难逃)
                EvilHan = SpawnDisciple("hansong", "韩松", 0, StoryTune.AmbushHanSkill, hx - 1.4f, hz, 1);
                EvilSu = SpawnDisciple("suzhi", "苏芷", 0, StoryTune.AmbushSuSkill, hx + 1.4f, hz + 1.5f, 2);
                foreach (var d in new[] { EvilHan, EvilSu })
                {
                    d.Ai.Flee = true; d.Ai.FleeStage = 0; d.Ai.FleeWp = 0; d.Ai.FleeBackT = 0; d.Ai.FleeBackCd = 0; d.Escaped = false;
                    d.FleePath = new List<Vec3>(); MountainPath.Nearest(d.Pos.X, d.Pos.Z, out _, out _, out float along);
                    d.FleePath.AddRange(MountainPath.RouteWaypoints(0, along)); var north = MountainPath.RouteWaypoints(1, 0); for (int i = 1; i < north.Count; i++) d.FleePath.Add(north[i]);
                    d.Yaw = MathF.PI;
                }
                float sx = -22, sz = 18; P.Pos = new Vec3(sx, Env.TerrainH(sx, sz), sz);
                float yaw = MathUtil.LookYaw(EvilHan.Pos.X - sx, EvilHan.Pos.Z - sz); P.Yaw = yaw; P.Input.CamYaw = yaw + MathF.PI; P.Input.CamPitch = -.1f;
                if (StoryTune.AmbushCrow)
                {
                    // 一只筑基初期的血羽鸦(用户特许; 数值同兵种, 只是境界低一阶)伏在墨寒身旁, 专盯往江口渡逃的苏芷
                    var crow = new ActorSpec { Kind = "blood_bird", Name = "血羽鸦", Team = Team.Player, Realm = Tuning.R_JIDI, Stage = 0, Evil = true, Fly = true, Look = "blood_crow", HbR = .72f,
                        X = sx + 3, Y = Env.TerrainH(sx + 3, sz - 2) + 4, Z = sz - 2,
                        Loadout = new Loadout { Swords = 0, Orb = 4, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false, Pofog = 0 },
                        Ai = new AiState { Skill = .8f, Sense = true, CanFly = true, WantFly = true, Want = 10, AtkMin = 2.2f, AtkMax = 3.8f, Aggr = 1f, WaveP = 0, BeamP = 0, PalmP = 0, DefP = .35f, Prefer = "suzhi" } };
                    SpawnUnit(crow);
                }
                sc.Add(new ScriptedBark { T = .1f, Who = "墨寒", Text = "两个筑基前期。一个也不能放走。" });
                sc.Add(new ScriptedBark { T = 3.2f, Who = "韩松", Text = "信总算送到了。过了岔口上青云关，天亮前就能回山交差。" });
                sc.Add(new ScriptedBark { T = 7.6f, Who = "苏芷", Text = "师兄，这山道夜里静得吓人，连声鸟叫都没有。" });
                sc.Add(new ScriptedBark { T = 12f, Who = "韩松", Text = "雾都的人早被打回江北了，这里是青云地界，怕什么。" });
                sc.Add(new ScriptedBark { T = 16.4f, Who = "苏芷", Text = "嗯……还是走快些吧。" });
            }
            else
            {
                // 明灯禅师在大雄宝殿前, 三名青云弟子在中庭
                var monk = new ActorSpec { Kind = "mingdeng", Name = "明灯禅师", Team = Team.Enemy, Realm = StoryTune.TempleMonkRealm, Stage = StoryTune.TempleMonkStage, Look = "mingdeng", HbR = .5f, X = 0, Y = Env.TerrainH(0, 1), Z = 1,
                    Loadout = Sects.LoadoutOf("xindeng"), Gongfa = Sects.GongfaOf("xindeng", StoryTune.TempleMonkGongfa),
                    Ai = new AiState { Skill = StoryTune.TempleMonkSkill, Sense = true, CanFly = true, Want = 5, AtkMin = 1.5f, AtkMax = 2.6f, Aggr = 1.1f, WaveP = 0, PalmP = .5f, BeamP = 0, DefP = 1, Monk = true } };      // 近身搏杀: 金刚杵 + 拈花指 + 狮子吼
                // 同境界白板一致: 不挂任何气血 / 法力 / 真气倍率(旧 XdLingK = BOSS_LING_K、TempleMonkHpK / QiK 已删), 难度只来自境界、心法层数、法宝、AI
                EvilMonk = SpawnUnit(monk); Sects.Apply(EvilMonk, "xindeng", StoryTune.TempleMonkGongfa);
                if (StoryTune.TempleMonkAdv) for (int i = 0; i < EvilMonk.Gongfa.Count; i++) if (EvilMonk.Gongfa[i].Id == "xindeng") EvilMonk.Gongfa[i] = new GongfaLv("xindeng", GongfaAdvLv);      // 高级心灯录: 狮子吼覆盖 ROAR_ADV_R
                if (!StoryTune.TempleMonkPalm) EvilMonk.Loadout.Palm = false;
                if (!StoryTune.TempleMonkPestle) EvilMonk.Loadout.Pestle = false;
                EnsurePools(EvilMonk); ApplyRealm(EvilMonk); ResetActor(EvilMonk); EvilMonk.Ai.Monk = true; EvilMonk.Yaw = 0;
                EvilTargets.Add(EvilMonk);
                // 三名在寺中做客的青云弟子(设定原样): 林川 筑基初期、秦岳 筑基中期、白露 筑基后期, 都在中庭
                SpawnDisciple("linchuan", "林川", 0, StoryTune.TempleLinchuanSkill, -9, 22, 0).Yaw = 0;
                SpawnDisciple("qinyue", "秦岳", 1, StoryTune.TempleQinyueSkill, 9, 24, 0).Yaw = 0;
                SpawnDisciple("bailu", "白露", 2, StoryTune.TempleBailuSkill, 0, 9, 0).Yaw = 0;
                var sp = new Vec3(Env.SpawnX, 0, Env.SpawnZ); P.Pos = new Vec3(sp.X, Env.TerrainH(sp.X, sp.Z), sp.Z); P.Yaw = MathF.PI; P.Input.CamYaw = 0; P.Input.CamPitch = -.06f;
                var crow = new ActorSpec { Kind = "blood_bird", Name = "血羽鸦", Team = Team.Player, Realm = 2, Stage = StoryTune.TempleCrowStage, Evil = true, Fly = true, Look = "blood_crow", HbR = .72f,
                    X = sp.X + 4, Y = Env.TerrainH(sp.X + 4, sp.Z - 2) + 4, Z = sp.Z - 2,
                    Loadout = new Loadout { Swords = 0, Orb = StoryTune.TempleCrowOrbs, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false, Pofog = 0 },
                    Ai = new AiState { Skill = .8f, Sense = true, CanFly = true, WantFly = true, Want = 10, AtkMin = 2.2f, AtkMax = 3.8f, Aggr = 1f, WaveP = 0, BeamP = 0, PalmP = 0, DefP = .35f } };
                StoryScaleHp(SpawnUnit(crow), StoryTune.TempleCrowHpK);
                EvilLamp = Env.Structures.Find(s => s.Kind == StructureKind.Lamp);
                if (EvilLamp != null && MathF.Abs(StoryTune.TempleLampHpK - 1) > 1e-4f) { EvilLamp.MaxHp = MathF.Max(1, EvilLamp.MaxHp * StoryTune.TempleLampHpK); EvilLamp.Hp = EvilLamp.MaxHp; }
                Events.Bark("明灯禅师", "一灯能除千年暗，一智能灭万年愚。");      // 开场诵经(钟声后开战)
                sc.Add(new ScriptedBark { T = 2.4f, Who = "墨寒", Text = "灵光寺。拆干净了，好回去交差。" });
                sc.Add(new ScriptedBark { T = 6f, Who = "白露", Text = "山门有杀气——是雾都的人！" });
                sc.Add(new ScriptedBark { T = 10f, Who = "明灯禅师", Text = "莫慌，跟在老衲身后。" });
                SetupTemple(sc);      // 金刚护寺阵 / 固守 / 五分钟元婴驰援(Sim.EvilTemple.cs)
            }

            ResetActor(P); P.Q = null; P.ShieldHeld = P.JadeHeld = P.QiHeld = false; Assist = true;
            P.Fly = false; P.OnGround = true; UpdateBoxes(P);
            Group = false; HasFoes = true; EAlive = Count(Team.Enemy); EndT = 1.8f;
            Mode = GameMode.Fight; Ready = ambush ? .5f : 3f; FightT = 0; BarkLast = -99; Script = sc;
            return true;
        }

        /// <summary>南段山道(MountainPath.South)在 z 处的路心 x(按节点线性插值)。</summary>
        static float SouthPathX(float z)
        {
            var n = MountainPath.South;
            for (int i = 0; i + 1 < n.Length; i++)
                if (z <= n[i].Z && z >= n[i + 1].Z) { float t = (n[i].Z - z) / MathF.Max(1e-3f, n[i].Z - n[i + 1].Z); return n[i].X + (n[i + 1].X - n[i].X) * t; }
            return z > n[0].Z ? n[0].X : n[n.Length - 1].X;
        }

        Actor SpawnDisciple(string kind, string name, int stage, float skill, float x, float z, int route)
        {
            var s = new ActorSpec { Kind = kind, Name = name, Team = Team.Enemy, Realm = Tuning.R_JIDI, Stage = stage, Look = kind, HbR = .42f, X = x, Y = Env.TerrainH(x, z), Z = z,
                Loadout = Sects.LoadoutOf("qingyun"), Gongfa = Sects.GongfaOf("qingyun", 1),
                Ai = new AiState { Skill = skill, Sense = true, CanFly = true, Want = 9, AtkMin = 1.8f, AtkMax = 3.2f, Aggr = 1f, WaveP = .14f, PalmP = .25f, BeamP = .15f, DefP = .9f, FleeRoute = route } };
            var a = SpawnUnit(s); Sects.Apply(a, "qingyun", 1); EnsurePools(a); ApplyRealm(a); ResetActor(a); a.Fly = false; a.OnGround = true;
            a.Pos = new Vec3(x, Env.TerrainH(x, z), z); UpdateBoxes(a);
            EvilTargets.Add(a); return a;
        }

        // ================= 每帧(由 AiFlee 驱动, 每个 AI 角色每帧一次) =================
        /// <summary>邪道关卡逻辑。返回 true = 本帧该角色已由逃跑 AI 接管。</summary>
        internal bool EvilThink(Actor A, float dt, IActorActions act, ref InputFrame fr)
        {
            if (!EvilFight || Mode != GameMode.Fight) return false;
            if (FightKind == "evil_temple") { TempleThink(A); return CrowEscort(A, ref fr); }
            if (FightKind == "evil_palace") return PalaceThink(A, dt, ref fr);
            if (A.Ai == null || !A.Ai.Flee || A.Dead || A.Escaped) return false;
            var P = Player; var ai = A.Ai;
            // —— 跑掉判定 ——
            var end = EvilEnd(ai.FleeStage == 0 || ai.FleeRoute == 0 ? 1 : ai.FleeRoute);
            float pd = P != null && !P.Dead ? FlatDist(A.Pos, P.Pos) : 0;
            if (FlatDist(A.Pos, end) < 10 || (EvilAlarm && pd > StoryTune.AmbushEscapeR)) { EvilEscape(A); return true; }
            // —— 察觉: 30 米内 / 看见 / 挨打 / 有来剑 ——
            if (ai.FleeStage == 0)
            {
                bool hurt = A.Hp < A.MaxHp - .1f || A.Qi < A.MaxQi - .1f || A.Bind > 0 || A.Stagger > 0;
                ComputeThreats(A); bool threat = false; for (int i = 0; i < A.NThr; i++) if (!A.Threats[i].Blind) { threat = true; break; }
                bool seen = false;
                if (P != null && !P.Dead && !P.Hid && CanSee(A, P) && pd < 55)
                {
                    float fy = MathUtil.LookYaw(P.Pos.X - A.Pos.X, P.Pos.Z - A.Pos.Z), da = MathF.Abs(MathF.Atan2(MathF.Sin(fy - A.Yaw), MathF.Cos(fy - A.Yaw)));
                    seen = da < 1.05f;
                }
                if ((P != null && !P.Dead && pd < 30) || hurt || threat || seen) RaiseAlarm(A);
            }
            return false;
        }

        void RaiseAlarm(Actor who)
        {
            if (EvilAlarm) return; EvilAlarm = true;
            if (Script != null) foreach (var it in Script) it.Done = true;      // 聊天中断
            var shout = who == EvilSu ? "苏芷" : "韩松";
            Bark(shout, "是雾都的人！分头走——一个回山报信，一个去渡口！", true);
            foreach (var d in new[] { EvilHan, EvilSu })
            {
                if (d == null || d.Dead || d.Escaped) continue;
                d.Ai.FleeStage = 1; d.Ai.FleeWp = 0; d.FleePath = FleeRouteFrom(d.Pos, d.Ai.FleeRoute);
            }
        }

        static List<Vec3> FleeRouteFrom(Vec3 pos, int route)
        {
            var list = new List<Vec3>();
            MountainPath.Nearest(pos.X, pos.Z, out _, out int r, out float along);
            if (r == route) list.AddRange(MountainPath.RouteWaypoints(route, along));
            else
            {
                if (r == 0) list.AddRange(MountainPath.RouteWaypoints(0, along)); else list.Add(new Vec3(0, MountainPath.Junction.Y, 0));
                var w = MountainPath.RouteWaypoints(route, 0); for (int i = 1; i < w.Count; i++) list.Add(w[i]);
            }
            return list;
        }

        void EvilEscape(Actor A)
        {
            A.Escaped = true; GoneActor(A);
            string text = A.Name + "跑了。这下青云那边瞒不住了。";
            Bark("墨寒", text, true); EvilFail(text);
        }

        void EvilFail(string text)
        {
            if (EvilFailed) return;
            EvilFailed = true; EvilFailText = text; Mode = GameMode.Wait;
            OnEvilFailed?.Invoke(text);
        }

        /// <summary>
        /// 血羽鸦随行: 墨寒身边 28 米、自己身边 14 米内都没有敌人时, 跟在墨寒肩后飞, 不独自飞去寺里开打
        /// (原先它一开场就扑向 70 米外的正道弟子, 玩家还没见到人, 对面法力已经在跟它斗法时耗掉一半)。
        /// </summary>
        bool CrowEscort(Actor A, ref InputFrame fr)
        {
            if (A.Kind != "blood_bird" || A.Team != Team.Player || A.Dead || A.Gone) return false;
            var P = Player; if (P == null || P.Dead) return false;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Team == A.Team || B.Dead || B.Gone || B.Ai == null) continue;
                if (B.Pos.DistanceSq(P.Pos) < 28 * 28 || B.Pos.DistanceSq(A.Pos) < 14 * 14) return false;
            }
            float fy = P.Yaw;
            Vec3 slot = P.Pos + new Vec3(-MathF.Sin(fy) * 2.5f + MathF.Cos(fy) * 2.5f, 3.5f, -MathF.Cos(fy) * 2.5f - MathF.Sin(fy) * 2.5f);
            Vec3 d = slot - A.Pos; float dl = d.Length;
            Vec3 mv = dl > .3f ? d / dl * MathUtil.Clamp(dl / 3f, .2f, 1f) : Vec3.Zero;
            A.Fly = true; A.OnGround = false; A.Target = null;
            A.Mv = mv; A.WantDash = false; fr.Move = mv; fr.Dash = false; fr.WantLand = false;
            if (mv.X * mv.X + mv.Z * mv.Z > .01f) A.Yaw = MathUtil.LookYaw(mv.X, mv.Z);
            return true;
        }

        /// <summary>心灯阻截: 墨寒逼近心灯(45 米内且朝灯去, 或 25 米内) / 有法宝朝灯飞时, 正道修士挡到灯与墨寒之间并锁定他。</summary>
        public const float LampGuardR = 45f, LampGuardNear = 25f;
        float _lampGuardBarkT = -99, _lampThreatT = -99; bool _lampGuardBarked;      // 每次逼近只喊一次
        public bool LampThreatened => FightKind == "evil_temple" && MathF.Abs(Time - _lampThreatT) < 1.5f;

        void LampGuardSteer(Actor A)
        {
            if (FightKind != "evil_temple") return;
            if (!WardOn) LampGuardCore(A);      // 护寺金光在时心灯打不到, 不必挡灯
            TempleHoldSteer(A);                 // 固守: 岗位拴绳 / 守灯塔 / 退回心灯调息(Sim.EvilTemple.cs)
        }

        void LampGuardCore(Actor A)
        {
            if (!EvilFight || FightKind != "evil_temple" || Mode != GameMode.Fight || Ready > 0) return;
            var L = EvilLamp; var P = Player;
            if (L == null || L.State == StructState.Destroyed || P == null || P.Dead || A.Team != Team.Enemy || A.Dead || A.Gone || A.Ai == null || A.Ai.Flee || A.Phantom) return;
            Vec3 lp = TemplePlan.LampPos;
            if (MathF.Abs(Time - _lampThreatT) > .25f)      // 每 0.25 秒判定一次(全员共用)
            {
                Vec3 toL = lp - P.Pos; toL.Y = 0; float dl = toL.Length;
                bool threat = dl < LampGuardNear || (dl < LampGuardR && dl > .1f && (P.Vel.X * toL.X + P.Vel.Z * toL.Z) / dl > 1.5f);
                if (!threat)
                    for (int i = 0; i < Weapons.Count && !threat; i++)
                    {
                        var w = Weapons[i]; if (w.Owner != P || w.State != WState.Fly) continue;
                        Vec3 wl = lp - w.Pos; float wd = wl.Length;
                        if (wd < 30f && wd > .1f && w.Dir.Dot(wl / wd) > .8f) threat = true;
                    }
                if (threat) _lampThreatT = Time; else if (Time - _lampThreatT > 1.5f) { _lampThreatT = Time - 99; _lampGuardBarked = false; }
            }
            if (!LampThreatened) return;
            if (!_lampGuardBarked && MathF.Abs(Time - _lampGuardBarkT) > 20) { _lampGuardBarked = true; _lampGuardBarkT = Time; Bark(A.Name, "他要毁心灯——拦住他！", true); }
            // 守位: 灯与墨寒连线上离灯 6~10 米, 每人左右错开
            Vec3 dir = P.Pos - lp; dir.Y = 0; float dd = dir.Length; dir = dd > .1f ? dir / dd : new Vec3(0, 0, 1);
            Vec3 side = new Vec3(-dir.Z, 0, dir.X); float off = (A.Id % 3 - 1) * 3.2f;
            Vec3 g = lp + dir * MathF.Min(10f, MathF.Max(4f, dd * .45f)) + side * off; g.Y = MathF.Max(lp.Y + 1.5f, P.Pos.Y);
            A.Target = P;
            Vec3 d = g - A.Pos; float dist = d.Length;
            if (dist > 2.5f)
            {
                Vec3 mv = d / dist; if (!A.Fly) mv.Y = 0;
                A.Mv = mv; A.WantDash = dist > 15f && A.Ling > A.MaxLing * .25f;      // 赶回去拦: 远了才开遁
                if (dist > 3) A.Yaw = MathUtil.LookYaw(mv.X, mv.Z);
            }
        }

        void TempleThink(Actor A)
        {
            if (A != EvilMonk || A.Dead) return;
            if (!_evilBell)
            {
                _evilBell = true; Sfx("cue"); DoShake(.25f); Events.Bark("", "（钟楼上，一声晚钟——当——）");
            }
            if (!A.EvilHalfBark && A.Hp < A.MaxHp * .5f) { A.EvilHalfBark = true; Bark("明灯禅师", "心灯不灭。", true); }
            if (!A.LampBroken && EvilLamp != null && EvilLamp.State == StructState.Destroyed)
            {
                A.LampBroken = true; Bark("明灯禅师", "灯……灭了？！", true); Text(A.Chest, "心灯被毁", "hurt");
            }
        }
    }
}
