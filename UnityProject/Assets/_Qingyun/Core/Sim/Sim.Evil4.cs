using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道 · 雾都线第四章 evil_hunt「断云谷 · 趁火打劫」(场景 beast_valley, 设计见 Docs/SETTINGS_邪道第四章.md, 数值见 E4)。
    // 三方混战: 撼山兕(Team.Wild, 谁都打) / 青云围猎队(林霜 + 六名筑基, Team.Enemy, 复用正道第四章的兽与 AI) / 墨寒 + 屠九 + 血羽鸦(Team.Player)。
    // 潜伏: 墨寒一行藏在谷中岚气里; 正道的神识/肉眼按距离、雾、蛰伏累积"察觉"(Suspicion), 满了即暴露(Exposed), 此前正道看不见他们(Evil4Masked)。
    // 动旗(可选): 墨寒落地站在困兽旗座上 TAINT_T 秒 → 血煞印污旗座, 旗倒、阵不成 —— 兽对正道更凶, 但破围时也没有阵壁替你拖住它。
    // 主目标: 兽死后妖丹出体 → 墨寒站到丹旁读条 PLAYER_CHAN_T 秒(挨打减半)取丹 → 携丹飞到西岭垭口(Exit)即胜。
    // 失败: 墨寒战死 / 林霜(或接替的正道弟子)先读完 RIGHT_CHAN_T 秒收走妖丹 / 兽逃回兽穴(HuntFail → EvilFail)。
    // 钩子: UpdateHunt 末尾(UpdateEvil4) / CanSee(Evil4Masked) / HookIncomingDamage(Evil4Damage) / AiFlee(AiEvil4 → Evil4Think) / StartEvilFight(StartEvil4)。

    /// <summary>邪道第四章数值(静态字段: 离线模拟可改)。</summary>
    public static class E4
    {
        /// <summary>撼山兕气血倍率(这一回没有陆沉引兽, 正道七人打得慢)。</summary>
        public static float BEAST_HP_K = .62f;
        /// <summary>兽招伤害倍率 / 破围奔逃速度倍率(给截杀留出窗口)。</summary>
        public static float BEAST_DMG_K = 1f, BEAST_RUN_K = .8f;
        /// <summary>正道打兽的伤害倍率 / 兽的破围线(气血比例): 缩短潜伏, 让兽约 90~150 秒破围(正道第四章不受影响)。</summary>
        public static float PARTY_DMG_K = 1.45f, ENRAGE_K = .25f;
        /// <summary>携丹遁逃时墨寒的身法倍率(妖丹搏动、灵力被它牵住): 让脱身成为 30~45 秒的追逐。</summary>
        public static float LADEN_SPD = .42f;
        /// <summary>夺丹刹那屠九撒血雾遮眼的秒数(屠九须活着)。</summary>
        public static float VEIL_T = 3f;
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
        public static float DAN_REACH = 4.5f, PLAYER_CHAN_T = 3.5f, RIGHT_CHAN_T = 8f, CHAN_HIT_K = .5f;
        // ---- 同伴 ----
        /// <summary>墨寒对兽造成的仇恨超过此值 = 动手了, 同伴跟着出手。</summary>
        public static float ENGAGE_THREAT = 25f;
        /// <summary>兽破围时, 追兽的正道只顾得上这么近(米)的墨寒一行。</summary>
        public static float FOCUS_R = 18f;
        /// <summary>屠九的血哨: 兽破围后屠九赶到 WHISTLE_R 米内吹响, 兽僵立 WHISTLE_T 秒(只一次)。</summary>
        public static float WHISTLE_R = 60f, WHISTLE_T = 6f;
        // ---- 地形 ----
        public static float EXIT_R = 22f;
        /// <summary>西岭垭口(雾都接应处, 也是一行人的来路) / 墨寒潜伏起点。Core 坐标(北 = -z)。</summary>
        public static Vec3 Exit = new Vec3(-100, 0, 170);      // 西南岭肩(地面约 87 米), 离兽死处约 300 米: 携丹逃约 30~45 秒
        public static readonly Vec3 LurkSpawn = new Vec3(-98, 0, -62);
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
        public bool StrikeSaid, HarvestWarned, AlliesOut, Whistled;
        /// <summary>夺丹时屠九的血雾遮眼持续到(Sim.Time)。</summary>
        public float VeilUntil = -99;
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
        /// <summary>墨寒携丹未脱身(Sim.Movement 里减速)。</summary>
        public bool Evil4Laden => Evil4 != null && Evil4.DanTaken && !Evil4.Escaped && Evil4On;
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
            SetupMohan(P, 2, 3, 3);                 // 结丹圆满(洞府夺宝之后), 功法 3 层
            EnemyRealm = 2;

            var H = SetupHuntBeast(new HuntState { BeastTeam = Team.Wild, PartyTeam = Team.Enemy, Rival = true, DmgK = E4.BEAST_DMG_K, RunK = E4.BEAST_RUN_K, PartyDmgK = E4.PARTY_DMG_K, EnrageK = E4.ENRAGE_K }, E4.BEAST_HP_K);
            SpawnHuntParty(H);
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
            var sc = new List<ScriptedBark>(); var st = StoryE4?.Bark("start");
            if (st != null) for (int i = 0; i < st.Count; i++) sc.Add(new ScriptedBark { T = .4f + i * 3.4f, Who = st[i].Who, Text = st[i].Text });
            var hs = Story4?.Bark("start"); if (hs != null && hs.Count > 0) sc.Add(new ScriptedBark { T = .4f + (st?.Count ?? 0) * 3.4f, Who = hs[0].Who, Text = hs[0].Text });
            Script = sc;
            Events.Hint("藏在岚气里，别让正道察觉。等撼山兕重伤，再夺它的妖丹", 7f);
            return true;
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
            // 血哨: 兽破围后屠九吹响喂了它三年血食的哨子, 兽闻声僵立片刻(只一次, 屠九须活着)
            if (H.Enraged && !H.Dead && !E.Whistled && E.AlliesOut && E.Tujiu != null && !E.Tujiu.Dead && H.Act == BeastAct.Run && HDist(E.Tujiu.Pos, H.Pos) < E4.WHISTLE_R)
            {
                E.Whistled = true; StartStagger(E4.WHISTLE_T);
                Burst(E.Tujiu.Chest, 0xb02a30, 20, 5, .8f, .6f); Sfx("cue");
                if (!E4Say("whistle")) Bark("屠九", "畜生——还认得这哨子吗！", true);
                E4Hint("屠九吹响血哨，撼山兕僵在原地——趁现在！", 4f);
            }
            if (E.AlliesOut && H.Dead) foreach (var a in E.Allies) if (a.Ai != null && a.Ai.Prefer == "hunt_beast") a.Ai.Prefer = "lin";
            TaintTick(dt);
            // —— 破围: 动手的时机 ——
            if (H.Enraged && !E.StrikeSaid && !H.Dead) { E.StrikeSaid = true; E4Say("strike"); E4Hint("撼山兕重伤破围，正逃回兽穴——抢在它入穴之前截杀它！", 6f); }
            // —— 妖丹 ——
            if (H.Dead && !E.DanOut)
            {
                E.DanOut = true; E.DanOutT = Time;
                var dp = BeastLocal(9f, 0, 4f); dp.Y = GroundY(dp) + 1.4f; E.DanPos = dp;
                Burst(dp, 0xffd060, 50, 9, 1.4f, 1f); Sfx("cue");
                foreach (var a in H.Party) if (!a.Dead && a.Ai != null) a.Ai.Prefer = Evil4Chaser(a) ? "player" : null;      // 兽已死: 林霜、了尘冲着抢丹的人来(未暴露前仍看不见), 筑基弟子收拢伤者
                E4Say("dan_out"); E4Hint("妖丹出体！落地站到妖丹旁读条取丹（挨打会打断）——林霜也在抢", 6f);
            }
            if (E.DanOut && !E.DanTaken && !E.DanLost) DanTick(P, dt);
            if (E.DanTaken && !E.Escaped && FlatDist(P.Pos, E4.Exit) < E4.EXIT_R) Evil4Escape(P);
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
            else if (E.Suspicion > .6f && gain > .05f) E4Hint((who != null ? who.Name : "正道") + "的神识扫过来了——退进岚气，或用蛰伏（X）敛息", 2.5f, 8f);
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
            if (!E4Say("noticed")) Bark("林霜", "有人藏在雾里——是雾都的气息！", true);
            Script?.Add(new ScriptedBark { T = FightT + 2.6f, Who = "墨寒", Text = E.DanTaken ? "东西到手，不陪你们玩了。" : "被发现了……那就不必藏了。" });
            // 兽还活着: 林霜与了尘分身来对付墨寒, 余者仍围兽; 兽已破围逃命时, 林霜也只能先拦兽(放它回穴, 这一趟就白来了), 只了尘回身
            bool run = Hunt.Enraged && !Hunt.Dead;
            foreach (var a in Hunt.Party) if (!a.Dead && a.Ai != null && (Hunt.Dead ? Evil4Chaser(a) : a.Kind == "liaochen" || (a.Kind == "lin" && !run))) a.Ai.Prefer = "player";
            E4Hint(why + (Hunt.Dead ? "！正道众人转而对付你们" : run ? "！了尘回身来拦你们——林霜还在追兽" : "！林霜与了尘转而对付你们，余者仍在围兽"), 5f);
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
                E4Hint(fell ? "困兽旗倒了——困兽阵破！旗座再也插不上旗" : "血煞印污了旗座——这面旗再也插不上了（困兽阵不成）", 4f);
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
                if (E.RightChan > .5f && !E.HarvestWarned) { E.HarvestWarned = true; E4Hint(Hv.Name + "快把妖丹收走了——打断她！", 4f); }
                if (E.RightChan >= 1)
                {
                    E.DanLost = true; Burst(dp, 0xcfe4ff, 40, 8, 1f, .8f); Sfx("cue");
                    if (!E4Say("dan_lost")) Bark(Hv.Name, "妖丹已封。", true);
                    EvilFail(Hv.Name + "收走了撼山兕的妖丹。风雨楼三年的血食，替青云做了嫁衣。");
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
                    foreach (var a in H.Party) if (!a.Dead && a.Ai != null) a.Ai.Prefer = Evil4Chaser(a) ? "player" : null;      // 林霜与了尘追出谷, 余者守尸救伤
                    var ds = StoryE4?.Bark("dan_stolen");
                    if (ds != null) foreach (var l in ds) if (SpeakerPresent(l.Who)) { Script?.Add(new ScriptedBark { T = FightT + 2.2f, Who = l.Who, Text = l.Text }); break; }
                    if (E.Tujiu != null && !E.Tujiu.Dead) { E.VeilUntil = Time + E4.VEIL_T; Burst(P.Chest, 0xb02a30, 70, 12, 1.6f, 1.4f); Script?.Add(new ScriptedBark { T = FightT + 1.1f, Who = "屠九", Text = "血雾——走！" }); }
                    E4Hint("妖丹到手，遁速大减！林霜与了尘追来——蛰伏（X）甩脱锁定，飞往西岭垭口", 7f);
                }
            }
            else E.PlayerChan = MathF.Max(0, E.PlayerChan - dt * .25f);
        }

        void Evil4Escape(Actor P)
        {
            var E = Evil4; E.Escaped = true; EndT = 1.6f;
            if (Script != null) foreach (var it in Script) it.Done = true;
            foreach (var X in Actors) if (!X.IsPlayer && X.Team == Team.Enemy && !X.Dead && !X.Gone) GoneActor(X);
            if (!E4Say("escape")) Bark("墨寒", "断云谷的雾，替我送客了。", true);
            Sfx("cue"); DoShake(.3f); Burst(P.Chest, 0xb02a30, 40, 9, 1f, .7f);
        }

        // ================= 钩子 =================
        /// <summary>CanSee: 未暴露前, 正道看不见墨寒一行; 墨寒的同伴也不去招惹正道(只打兽)。</summary>
        bool Evil4Masked(Actor obs, Actor tgt)
        {
            if (Evil4 == null || obs == null || tgt == null || !Evil4On) return false;
            if (Evil4.Exposed)
            {
                // 兽破围奔逃时, 仍在追兽的正道一心拦兽; 妖丹被夺后, 只林霜与了尘追出谷, 筑基弟子守着兽尸与伤者:
                // 墨寒一行不贴到 FOCUS_R 米内、不刚打过他, 他们就顾不上
                var H = Hunt; if (obs.Team != Team.Enemy || tgt.Team != Team.Player || obs.Ai == null) return false;
                if (_e4UsHit.TryGetValue(obs, out float ht) && Time - ht < 5f) return false;
                bool far = obs.Chest.DistanceSq(tgt.Chest) > E4.FOCUS_R * E4.FOCUS_R;
                if (Time < Evil4.VeilUntil) return true;      // 夺丹刹那屠九撒出的血雾: 正道一时看不见墨寒一行
                if (Evil4.DanTaken || H.Dead) return far && !Evil4Chaser(obs);
                if (!H.Enraged || H.Dead || obs.Ai.Prefer == "player") return false;
                return far;
            }
            if (obs.Team == Team.Enemy && tgt.Team == Team.Player) return true;
            if (obs.Team == Team.Player && !obs.IsPlayer && tgt.Team == Team.Enemy) return true;
            return false;
        }

        /// <summary>夺丹后追出谷的人: 林霜与了尘; 两人都倒了, 由了因补上。</summary>
        public bool Evil4Chaser(Actor a)
        {
            if (a == null || Hunt == null) return false;
            if (a.Kind == "lin" || a.Kind == "liaochen") return true;
            if (a.Kind != "liaoyin") return false;
            foreach (var o in Hunt.Party) if ((o.Kind == "lin" || o.Kind == "liaochen") && !o.Dead && !o.Gone) return false;
            return true;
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
        /// 林霜(取丹人): 兽死后奔到妖丹旁站定封丹; 屠九 / 血羽鸦: 未动手时跟在墨寒身侧(屠九见正道靠近就起聚云遮掩), 动手后无目标也回到墨寒身边。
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
