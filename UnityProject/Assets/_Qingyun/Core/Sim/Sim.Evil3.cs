using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道 · 雾都线第三章 evil_palace「古修洞府夺宝」(场景 gu_palace, 布局见 World/PalacePlan.cs):
    // 墨寒(结丹中期, 风雨楼功法 4 层, 携血羽鸦) 独闯上古洞府, 对上先一步到达的青云内门首座顾长风(结丹圆满, 青云战斗技能全开)。
    // 胜利条件: 击败顾长风 → 走到正殿祭台(PalaceGrabR 米内)夺取古修遗宝 → OnFightWon。
    // 太虚正殿外罩着一道太虚禁制(耐久 3000, Sim.PalaceSeal.cs): 禁制未破谁都进不了殿; 顾长风的首要目标是破禁 → 入殿夺宝 → 携宝飞出洞口。
    // 他只在墨寒逼近(PalaceEngageR)或打中他时回身迎战, 否则一心追自己的目标。
    // 夺宝: 击败顾长风后(或抢在他之前)到祭台 / 他尸身旁夺得遗宝 → 携宝(PalaceSeized), 但不立即结算。
    // 追兵: 顾长风伏诛或遗宝被夺(先到者, 只一次)时, 三名正道筑基(PalacePursuers)从洞口 / 侧面赶到堵截墨寒。
    // 胜利: 携宝杀出洞府 —— 走 / 飞到洞口(PalacePlan.BossExit)PalaceExitR 米内 → OnFightWon(追兵不必杀光)。
    // 失败: 墨寒战死; 或顾长风携宝遁出洞口(PalacePlan.BossExit)/ 携宝 PalaceEscapeT 秒未被截住 → OnEvilFailed("顾长风夺走了古修遗宝")。

    public partial class Sim
    {
        /// <summary>第二章胜利后解锁第三章(Game 层存档键)。</summary>
        public const string EvilUnlock3Key = "QY_EVIL_UNLOCK3";
        /// <summary>夺宝 / 顾长风抢宝 的判定半径(水平米)。</summary>
        public const float PalaceGrabR = 3.2f;
        /// <summary>顾长风只在墨寒逼近到这么近(水平米), 或刚被打中且墨寒在 PalaceAggroR 内(此后 PalaceAggroT 秒)时回身迎战; 否则一心破禁夺宝。</summary>
        public const float PalaceEngageR = 12f, PalaceAggroR = 35f, PalaceAggroT = 5f;
        /// <summary>顾长风携宝遁走: 飞到洞口 PalaceExitR 米内, 或携宝赶路累计 PalaceEscapeT 秒(不含回身缠斗) → 夺宝失败。</summary>
        public const float PalaceExitR = 10f, PalaceEscapeT = 45f;
        /// <summary>顾长风破禁时的出手间隔(秒): 留着法力防墨寒偷袭, 独自破禁(3000)约需 40 秒。</summary>
        public const float PalaceSealShotGap = 4f;      // 实测 2.4 秒一发约 23 秒破禁, 太快; 4 秒 ≈ 40 秒

        /// <summary>顾长风(第三章唯一的敌人)。</summary>
        public Actor PalaceBoss;
        /// <summary>顾长风已被击败(此后去祭台夺宝)。</summary>
        public bool PalaceBossDown;
        /// <summary>墨寒已夺得古修遗宝(携宝中; 还须杀出洞府)。</summary>
        public bool PalaceSeized;
        /// <summary>墨寒已携宝冲出洞口(结算中)。</summary>
        public bool PalaceEscaped;
        /// <summary>赶来堵截的三名正道筑基(顾长风伏诛 / 遗宝被夺时出现)。</summary>
        public readonly List<Actor> PalacePursuers = new List<Actor>();
        /// <summary>还活着(未死未走)的追兵人数。</summary>
        public int PalacePursuersAlive { get { int n = 0; foreach (var a in PalacePursuers) if (a != null && !a.Dead && !a.Gone) n++; return n; } }
        /// <summary>顾长风已从祭台夺走遗宝(随身携带; 被击杀则遗宝落在尸身旁)。</summary>
        public bool PalaceBossHolds;
        /// <summary>顾长风当前目标: 0 破禁 / 1 入殿夺宝 / 2 携宝遁走。</summary>
        public int PalaceBossPhase => Seal != null && Seal.On ? 0 : PalaceBossHolds ? 2 : 1;
        /// <summary>顾长风正回身与墨寒缠斗(否则在追自己的目标)。</summary>
        public bool PalaceBossEngaged => _palEngaged;
        /// <summary>顾长风正奔向祭台抢宝(禁制已破、遗宝未被夺; HUD 提示)。</summary>
        public bool PalaceBossRushing => PalaceBossPhase == 1 && !_palEngaged && PalaceBoss != null && !PalaceBoss.Dead && !PalaceBoss.Gone;
        /// <summary>遗宝此刻所在: 祭台, 或顾长风身上 / 尸身旁。</summary>
        public Vec3 PalaceTreasureAt => PalaceBossHolds && PalaceBoss != null ? PalaceBoss.Pos : PalacePlan.TreasurePos;
        float _palHintT = -99, _palShotT, _palAggroT, _palLastHp, _palCarryT, _palEngageBarkT = -99; bool _palEngaged;

        bool StartEvilPalace()
        {
            FightKind = "evil_palace"; Sandbox = false; Spar = false;
            RemoveEnemies();
            LoadScene("gu_palace");                 // 每次重建(建筑耐久复原)
            ResetEdgeThought(); Mortals.Clear(); Junior = null;
            EvilAlarm = false; EvilFailed = false; EvilFailText = ""; _evilBell = false; EvilHan = EvilSu = EvilMonk = null; EvilTargets.Clear(); EvilLamp = null;
            PalaceBoss = null; PalaceBossDown = false; PalaceSeized = false; PalaceEscaped = false; PalacePursuers.Clear(); PalaceBossHolds = false; _palHintT = -99; _palAggroT = 0; _palCarryT = 0; _palShotT = 0; _palEngaged = false; _palEngageBarkT = -99;
            SetupPalaceSeal();                      // 太虚正殿禁制(Sim.PalaceSeal.cs)
            SwapEvilStories();

            var P = EnsureMohan();
            SetupMohan(P, 2, StoryTune.PalaceHeroStage, StoryTune.PalaceHeroGongfa);                 // 结丹中期, 功法 4 层(StoryTune)
            EnemyRealm = 2;

            // —— 顾长风: 青云内门首座, 结丹圆满, 青云战斗神通全开(飞剑 StoryTune.PalaceBossSwords 把), 青云心法 5 层(高级: 合剑齐射), 观微 4 层, 聚云 3 层, 锻体 StoryTune.PalaceBossDuantiLv 层 ——
            var bp = PalacePlan.BossSpawn;
            var L = new Loadout { Swords = StoryTune.PalaceBossSwords, Guard = true, Jade = true, Qi = false, Blink = true, Wave = StoryTune.PalaceBossWave, Mist = true, Palm = StoryTune.PalaceBossPalm, Pofog = 2 };      // 防御位 2(随身剑+玉盾), 神通位 4(剑气/聚云/破雾/破雾掌)
            var gf = new List<GongfaLv> { new GongfaLv("qingyun", StoryTune.PalaceBossQingyunLv), new GongfaLv("duanti", StoryTune.PalaceBossDuantiLv), new GongfaLv("guanwei", 4), new GongfaLv("juyun", 3) };
            var spec = new ActorSpec
            {
                Kind = "guchangfeng", Name = "顾长风", Team = Team.Enemy, Realm = StoryTune.PalaceBossRealm, Stage = StoryTune.PalaceBossStage, Look = "linchuan", HbR = .5f,
                X = bp.X, Y = Env.TerrainH(bp.X, bp.Z), Z = bp.Z, Loadout = L, Gongfa = gf,
                Ai = new AiState { Skill = StoryTune.PalaceBossSkill, Sense = true, CanFly = true, Want = 12, AtkMin = 1.3f, AtkMax = 2.5f, Aggr = 1.1f, WaveP = .25f, PalmP = .35f, BeamP = .2f, DefP = 1, MistUse = true, Prefer = "player" },
            };
            var B = SpawnUnit(spec);
            Sects.Apply(B, "qingyun", 3); B.Loadout = L.Clone(); B.Gongfa = new List<GongfaLv>(gf);
            EnsurePools(B); ApplyRealm(B); ResetActor(B);
            B.Fly = false; B.OnGround = true; B.Pos = new Vec3(bp.X, Env.TerrainH(bp.X, bp.Z), bp.Z); B.Yaw = 0; UpdateBoxes(B);      // 面朝宫门(+z)
            PalaceBoss = B; EvilTargets.Add(B); _palLastHp = B.Hp;

            var sp = PalacePlan.PlayerSpawn; P.Pos = new Vec3(sp.X, Env.TerrainH(sp.X, sp.Z), sp.Z); P.Yaw = MathF.PI; P.Input.CamYaw = 0; P.Input.CamPitch = -.06f;
            if (StoryTune.PalaceCrow)
            {
                // 血羽鸦(结丹妖禽, 墨寒在灵光寺 / 断云谷的同伴; 与第二章同一兵种同一数值)随墨寒入洞府
                var crow = new ActorSpec { Kind = "blood_bird", Name = "血羽鸦", Team = Team.Player, Realm = 2, Stage = 0, Evil = true, Fly = true, Look = "blood_crow", HbR = .72f,
                    X = sp.X + 4, Y = Env.TerrainH(sp.X + 4, sp.Z - 2) + 4, Z = sp.Z - 2,
                    Loadout = new Loadout { Swords = 0, Orb = 4, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false, Pofog = 0 },
                    Ai = new AiState { Skill = .8f, Sense = true, CanFly = true, WantFly = true, Want = 10, AtkMin = 2.2f, AtkMax = 3.8f, Aggr = 1f, WaveP = 0, BeamP = 0, PalmP = 0, DefP = .35f } };
                SpawnUnit(crow);
            }

            Events.Bark("顾长风", "外禁开了。就剩正殿这一道。");
            var sc = new List<ScriptedBark>
            {
                new ScriptedBark { T = .3f, Who = "墨寒", Text = "啧，金砖铺地。随便抠一块都够买条命。" },
                new ScriptedBark { T = 3.4f, Who = "顾长风", Text = "雾都的耗子也钻进来了？" },
                new ScriptedBark { T = 7.2f, Who = "墨寒", Text = "青云首座顾长风，结丹圆满。楼里给你的价可不低。" },
                new ScriptedBark { T = 11f, Who = "顾长风", Text = "禁制一破，东西归青云。你来晚了。" },
                new ScriptedBark { T = 15f, Who = "墨寒", Text = "晚不晚的，东西和你的脑袋，我一起带走。" },
            };
            Events.Hint("抢在顾长风之前破禁夺宝", 6);

            ResetActor(P); P.Q = null; P.ShieldHeld = P.JadeHeld = P.QiHeld = false; Assist = true;
            P.Fly = false; P.OnGround = true; UpdateBoxes(P);
            Group = false; HasFoes = true; EAlive = Count(Team.Enemy); EndT = 99f;      // 打败顾长风后不立即结算: 携宝杀出洞口后才放行(EvilPalaceTick)
            Mode = GameMode.Fight; Ready = 3f; FightT = 0; BarkLast = -99; Script = sc;
            return true;
        }

        /// <summary>每帧(HookTick, 仅主角): 扣住结算直到夺宝; 禁制闪光衰减; 顾长风倒下的喊话; 夺宝判定(祭台 / 顾长风尸身)。</summary>
        void EvilPalaceTick(Actor A, float dt)
        {
            if (!A.IsPlayer || FightKind != "evil_palace" || Mode != GameMode.Fight) return;
            if (Seal != null) Seal.HitFlash = MathF.Max(0, Seal.HitFlash - dt * 2.5f);
            if (!PalaceEscaped) EndT = MathF.Max(EndT, 99f);
            var B = PalaceBoss;
            if (!PalaceBossDown && B != null && B.Dead)
            {
                PalaceBossDown = true; _palEngaged = false;
                if (Script != null) foreach (var it in Script) it.Done = true;
                Bark("顾长风", "师尊……弟子……", true);
                string next;
                if (PalaceSeized) next = "带着遗宝杀到洞口";
                else if (PalaceBossHolds)
                {
                    Script?.Add(new ScriptedBark { T = FightT + 2.4f, Who = "墨寒", Text = "东西在他身上，自己去摸。" });
                    next = "去顾长风尸身旁取宝";
                }
                else if (PalaceSealActive)
                {
                    Script?.Add(new ScriptedBark { T = FightT + 2.4f, Who = "墨寒", Text = "碍事的躺下了。接着砸这层壳子。" });
                    next = "轰开正殿禁制夺宝";
                }
                else
                {
                    Script?.Add(new ScriptedBark { T = FightT + 2.4f, Who = "墨寒", Text = "该收货了。" });
                    next = "去正殿祭台取宝";
                }
                PalaceCallPursuers("三名正道筑基赶到——" + next);
            }
            if (A.Dead || PalaceEscaped) return;
            if (PalaceSeized)
            {
                // —— 携宝突围: 到洞口即胜(追兵不必杀光) ——
                if (FlatDist(A.Pos, PalacePlan.BossExit) < PalaceExitR) PalaceEscape(A);
                return;
            }
            if (PalaceSealActive)
            {
                if (Seal.SurfaceDist(A.Pos) < 3f && Time - _palHintT > 8) { _palHintT = Time; Events.Hint("禁制未破，进不去（耐久 " + Mathf0(PalacePlan.SealMaxHp) + "）", 3f); }
                return;
            }
            if (PalaceBossHolds && B != null && !B.Dead) return;      // 遗宝在顾长风身上: 先截杀他
            var tp = PalaceTreasureAt; float ty = PalaceBossHolds ? tp.Y : Env.TerrainH(tp.X, tp.Z);
            if (FlatDist(A.Pos, tp) > PalaceGrabR || MathF.Abs(A.Pos.Y - ty) > 5) return;
            PalaceSeized = true;      // 携宝: 还须杀出洞府才结算
            if (Script != null) foreach (var it in Script) it.Done = true;
            if (B != null && !B.Dead && !B.Gone)
            {
                // 抢在顾长风之前夺得遗宝: 首座不走, 回身与赶到的三名正道筑基一同追杀墨寒(PalaceThink 此后交回常规战斗 AI, 只盯墨寒)
                Bark("顾长风", "放下！东西放下，留你全尸！", true);
                Burst(B.Chest, 0xcfe4ff, 30, 8, .8f, .6f);
                _palEngaged = true; _palAggroT = 0;
                if (B.Ai != null) { B.Ai.Prefer = "player"; B.Ai.Aggr = MathF.Max(B.Ai.Aggr, 1.2f); }
                if (Player != null) B.Target = Player;
            }
            Bark("墨寒", "沉手。是好货。", true);
            Sfx("cue"); DoShake(.3f); Burst(new Vec3(tp.X, ty + 1.6f, tp.Z), 0xffd870, 50, 8, 1.2f, .8f); Text(new Vec3(tp.X, ty + 2.2f, tp.Z), "古修遗宝", "loot");
            bool bossChase = B != null && !B.Dead && !B.Gone;
            if (PalacePursuers.Count == 0) PalaceCallPursuers(bossChase ? "遗宝到手！顾长风和三名正道筑基追来了——杀到洞口" : "遗宝到手！三名正道筑基赶来堵截——杀到洞口");
            else
            {
                Script?.Add(new ScriptedBark { T = FightT + 2f, Who = "墨寒", Text = "走。" });
                Events.Hint("遗宝到手——杀到洞口", 6);
            }
        }

        /// <summary>三名正道筑基赶到堵截(只一次): 两人自洞口飞入封住去路, 一人自西侧洞窟包抄; 常规战斗 AI, 盯住墨寒。</summary>
        void PalaceCallPursuers(string hint)
        {
            if (PalacePursuers.Count > 0) return;
            var ex = PalacePlan.BossExit;
            PalacePursuers.Add(SpawnPalacePursuer("ye_chong", "叶崇", "qingyun", "qinyue", 1, ex.X - 7, ex.Z - 4));
            PalacePursuers.Add(SpawnPalacePursuer("shen_qingshuang", "沈清霜", "qingyun", "bailu", 0, ex.X + 7, ex.Z - 4));
            PalacePursuers.Add(SpawnPalacePursuer("huiming", "慧明", "xindeng", "mingdeng", 1, -88, 10));
            EAlive = Count(Team.Enemy);
            Sfx("cue"); DoShake(.25f);
            bool bossUp = PalaceBoss != null && !PalaceBoss.Dead && !PalaceBoss.Gone;
            Bark("叶崇", bossUp ? "首座！我们来了！先封洞口！" : "首座的魂灯灭了……封洞口，别让他跑了！", true);
            var t0 = FightT;
            Script?.Add(new ScriptedBark { T = t0 + 3.2f, Who = "沈清霜", Text = "黑红衣裳……是风雨楼的人。省得我们去江北找了。" });
            Script?.Add(new ScriptedBark { T = t0 + 6.4f, Who = "慧明", Text = "阿弥陀佛。施主，东西放下，人可以走。" });
            Script?.Add(new ScriptedBark { T = t0 + 9.6f, Who = "墨寒", Text = "和尚说话好听。三个筑基，就想留我？" });
            Events.Hint(hint, 7);
        }

        Actor SpawnPalacePursuer(string kind, string name, string sect, string look, int stage, float x, float z)
        {
            var s = new ActorSpec
            {
                Kind = kind, Name = name, Team = Team.Enemy, Realm = StoryTune.PalacePursuerRealm, Stage = stage, Look = look, HbR = .46f, Fly = true,
                X = x, Y = Env.TerrainH(x, z) + 9, Z = z, Loadout = Sects.LoadoutOf(sect), Gongfa = Sects.GongfaOf(sect, StoryTune.PalacePursuerGongfa),
                Ai = new AiState { Skill = StoryTune.PalacePursuerSkill, Sense = true, CanFly = true, Want = 10, AtkMin = 1.6f, AtkMax = 2.9f, Aggr = 1.05f, WaveP = .2f, PalmP = .3f, BeamP = .18f, DefP = .9f, MistUse = sect == "qingyun", Prefer = "player" },
            };
            var a = SpawnUnit(s); Sects.Apply(a, sect, StoryTune.PalacePursuerGongfa); EnsurePools(a); ApplyRealm(a); ResetActor(a);
            a.Fly = true; a.OnGround = false; a.Pos = new Vec3(x, Env.TerrainH(x, z) + 9, z);
            var P = Player; if (P != null) a.Yaw = MathUtil.LookYaw(P.Pos.X - x, P.Pos.Z - z);
            UpdateBoxes(a); Burst(a.Chest, sect == "xindeng" ? 0xffd070 : 0xcfe4ff, 24, 6, .7f, .5f);
            EvilTargets.Add(a); return a;
        }

        /// <summary>携宝冲出洞口: 撇下追兵, 结算胜利(EndT 倒数后 OnFightWon)。</summary>
        void PalaceEscape(Actor A)
        {
            PalaceEscaped = true; EndT = 1.6f;
            if (Script != null) foreach (var it in Script) it.Done = true;
            foreach (var X in Actors) if (!X.IsPlayer && X.Team == Team.Enemy && !X.Dead && !X.Gone) GoneActor(X);      // 追兵被甩在洞里
            Bark("墨寒", "慢慢追。", true);
            Sfx("cue"); DoShake(.3f); Burst(A.Chest, 0xb02a30, 40, 9, 1f, .7f);
        }

        static string Mathf0(float v) => ((int)MathF.Round(v)).ToString();

        /// <summary>
        /// EvilThink 的第三章分支(顾长风每帧)。返回 true = 本帧由目标行为接管(破禁 / 入殿夺宝 / 携宝遁走);
        /// false = 交回常规战斗 AI(墨寒逼近到 PalaceEngageR 内, 或刚打中他且在 PalaceAggroR 内)。
        /// </summary>
        bool PalaceThink(Actor A, float dt, ref InputFrame fr)
        {
            if (A != PalaceBoss || A.Dead || A.Gone || PalaceSeized) return false;
            if (!A.EvilHalfBark && A.Hp < A.MaxHp * .5f) { A.EvilHalfBark = true; Bark("顾长风", "好阴的手段……风雨楼的狗，果然会咬人。", true); }
            var P = Player; bool pOk = P != null && !P.Dead && !P.Gone;
            float pd = pOk ? FlatDist(A.Pos, P.Pos) : 1e9f;
            if (A.Hp < _palLastHp - .01f && pd < PalaceAggroR) _palAggroT = PalaceAggroT;
            _palLastHp = A.Hp; _palAggroT = MathF.Max(0, _palAggroT - dt);
            bool engage = pOk && (pd < PalaceEngageR || _palAggroT > 0);
            if (engage != _palEngaged)
            {
                _palEngaged = engage;
                if (engage && Time - _palEngageBarkT > 12) { _palEngageBarkT = Time; Bark("顾长风", PalaceBossHolds ? "还想抢回去？" : "滚开！", true); }
            }
            if (engage) return false;

            int ph = PalaceBossPhase;
            if (ph == 0) { PalaceBreakSeal(A, dt, ref fr); return true; }
            float front = PalacePlan.HallZ + PalacePlan.HallD * .5f;
            if (ph == 1)
            {
                // —— 禁制已破: 入殿夺宝 ——
                var tp = PalacePlan.TreasurePos;
                if (FlatDist(A.Pos, tp) < PalaceGrabR && MathF.Abs(A.Pos.Y - Env.TerrainH(tp.X, tp.Z)) < 5)
                {
                    PalaceBossHolds = true; _palCarryT = 0;
                    Bark("顾长风", "到手了！", true); Sfx("cue");
                    Burst(new Vec3(tp.X, tp.Y + 1.6f, tp.Z), 0xffd870, 40, 10, 1, .8f); Text(A.Chest, "古修遗宝", "loot");
                    Events.Hint("遗宝被顾长风拿走了——在他出洞前截住他", 5);
                    return true;
                }
                Vec3 goal = tp;
                if (A.Pos.Z > front - 1 && MathF.Abs(A.Pos.X) > 2.5f) goal = new Vec3(0, 0, MathUtil.Clamp(A.Pos.Z, front + 3, 10));      // 先回中轴, 再沿中轴进殿门
                PalaceSteer(A, goal, dt, false, ref fr);
                return true;
            }
            // —— 携宝遁走: 出殿门 → 腾空 → 越过宫阙飞向洞口 ——
            _palCarryT += dt;
            var ex = PalacePlan.BossExit;
            if (FlatDist(A.Pos, ex) < PalaceExitR || _palCarryT > PalaceEscapeT)
            {
                Bark("顾长风", "东西青云收下了。你回去跟你们楼主交差吧！", true); Sfx("cue"); Burst(A.Chest, 0xffd870, 40, 10, 1, .8f);
                GoneActor(A); EvilFail("顾长风夺走了古修遗宝");
                return true;
            }
            if (!A.Fly && A.Pos.Z < front + 4) { PalaceSteer(A, new Vec3(0, 0, front + 9), dt, false, ref fr); return true; }      // 先走出殿门
            if (!A.Fly && A.St.CanFly && CloudCast(A)) { A.Vel.Y = 2; fr.CloudCast = true; }
            PalaceSteer(A, ex, dt, A.Fly, ref fr);
            return true;
        }

        /// <summary>破禁: 走到正殿禁制前(罩面 10 米左右), 站定朝禁制连发飞剑 / 剑气 / 破雾掌。</summary>
        void PalaceBreakSeal(Actor A, float dt, ref InputFrame fr)
        {
            var S = Seal; float sd = S.SurfaceDist(A.Pos);
            var aim = new Vec3(S.C.X, S.C.Y + 4, S.C.Z);
            if (sd > 11f)
            {
                Vec3 goal;
                if (A.Pos.Z > S.C.Z - 4) goal = new Vec3(S.C.X, 0, S.C.Z + S.RZ + 8);      // 从殿前(中轴、白玉桥)正面破禁
                else { var r = new Vec3(A.Pos.X - S.C.X, 0, A.Pos.Z - S.C.Z); r = r.LengthSq > .01f ? r.Normalized() : new Vec3(0, 0, 1); goal = new Vec3(S.C.X + r.X * (S.RX + 8), 0, S.C.Z + r.Z * (S.RZ + 8)); }
                PalaceSteer(A, goal, dt, false, ref fr);
            }
            else
            {
                var mv = Vec3.Zero;
                if (A.Fly) { float wantY = Env.TerrainH(A.Pos.X, A.Pos.Z) + .4f; mv.Y = MathUtil.Clamp((wantY - A.Pos.Y) * .5f, -1, 1); }
                A.WantDash = false; A.WantLand = true; A.Mv = mv; fr.Move = mv; fr.Dash = false; fr.WantLand = true;
            }
            if (sd > 26f) return;
            var d = new Vec3(aim.X - A.Pos.X, 0, aim.Z - A.Pos.Z);
            if (sd <= 11f && d.LengthSq > .01f) A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(d.X, d.Z), 1 - MathF.Exp(-dt * 8));
            _palShotT -= dt;
            if (_palShotT > 0 || A.Ling < A.MaxLing * .2f || A.CastT > 0) return;
            bool shot = false;
            if (FireSword(A, aim, null, null, false)) { fr.Sword = true; shot = true; }
            else if (A.Loadout.Wave && A.WaveCd <= 0 && FireWave(A, aim, null, false)) { fr.Wave = true; shot = true; }
            if (shot) _palShotT = PalaceSealShotGap * (.8f + .4f * Rng.Next());
        }

        /// <summary>朝 goal 水平移动; fly = 腾空赶路(离地约 14 米, 疾行), 否则贴地(在空中则降落)。</summary>
        void PalaceSteer(Actor A, Vec3 goal, float dt, bool fly, ref InputFrame fr)
        {
            var d = new Vec3(goal.X - A.Pos.X, 0, goal.Z - A.Pos.Z); d = d.LengthSq > .01f ? d.Normalized() : Vec3.Zero;
            var mv = d;
            if (A.Fly)
            {
                float g = MathF.Max(Env.TerrainH(A.Pos.X, A.Pos.Z), Env.TerrainH(A.Pos.X + d.X * 10, A.Pos.Z + d.Z * 10));
                float wantY = fly ? g + 14f : Env.TerrainH(A.Pos.X, A.Pos.Z) + .4f;
                mv.Y = MathUtil.Clamp((wantY - A.Pos.Y) * .5f, -1, 1);
            }
            if (d.LengthSq > .01f) A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(d.X, d.Z), 1 - MathF.Exp(-dt * 8));
            if (mv.LengthSq > 1) mv = mv.Normalized();
            bool dash = fly && A.Ling > A.MaxLing * .15f;
            A.WantDash = dash; A.WantLand = !fly; A.Mv = mv; fr.Move = mv; fr.Dash = dash; fr.WantLand = !fly;
        }
    }
}
