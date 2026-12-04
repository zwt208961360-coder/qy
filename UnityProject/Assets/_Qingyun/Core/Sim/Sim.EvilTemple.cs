using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道第二章「夜袭灵光寺」(evil_temple) 的固守 / 护寺阵 / 五分钟元婴驰援。设计见 Docs/SETTINGS_邪道线·风雨楼·心灯庙.md §第二章。
    // 金刚护寺阵: 罩住大雄宝殿与心灯的金色半球(TemplePlan.WardC/R/H), 由三座护法灯塔(阵眼, TemplePlan.WardNodes, 可破坏的 Structure)供力。
    //   · 单向屏障: 正道(敌方)与其法宝自由出入; 邪道修士被推出罩外, 邪道法宝撞上金光被挡下(不伤阵)。罩内正道受罩外来的其他伤害 ×WardDR。
    //   · 定时金光震: 罩外 PulsePad 米内的邪道受震伤 + 击退(按剩余灯塔比例), 蓄势 PulseWarn 秒有预警。
    //   · 三座灯塔全毁 = 阵破, 心灯才打得到。
    // 固守 AI(TempleHoldSteer, 接在 LampGuardSteer 后): 守敌拴在大殿前各自岗位, 不远追; 灯塔被拆时最近的守敌出罩去守; 气血低于 FallbackHp 退回心灯旁调息(心灯回血)。
    // 五分钟(只计正式开打后的战斗时间)未诛尽守敌 → 心灯庙本院的元婴「照夜尊者」驰援: 墨寒须在 EscapeT 秒内逃到离寺 EscapeR 米外(= 无功而返, 任务失败);
    //   逃不掉 = 被擒(任务失败); 被打死 = 战败。五分钟内诛尽守敌 = 胜。
    // 钩子: Sim.Step(UpdateTemple) / LampGuardSteer(TempleHoldSteer) / MoveActor(TempleWardPush) / HitsCollider(TempleWardWeaponHit) / HookIncomingDamage(TempleWardDamage)。

    /// <summary>第二章数值(平衡测试 TempleRaidBalanceTests 用)。</summary>
    public static class TempleTune
    {
        /// <summary>元婴驰援前的战斗时限(秒)。</summary>
        public static float TimeLimit = 300f;
        /// <summary>罩内正道受罩外来的非法宝伤害(破雾、掌、吼等)倍率。</summary>
        public static float WardDR = .2f;
        /// <summary>金光震: 首次 / 间隔 / 预警(秒); 罩外作用范围(米); 伤害(最大气血比例, 按剩余灯塔比例); 击退速度。</summary>
        public static float PulseFirst = 18f, PulseT = 14f, PulseWarn = 1.8f, PulsePad = 9f, PulseHpK = .04f, PulseKb = 14f;
        /// <summary>护法灯塔耐久倍率(基数 TemplePlan.WardNodeHp)。</summary>
        public static float NodeHpK = .4f;
        /// <summary>元婴降临前摇 / 逃跑时限(从时限到点算起) / 逃离半径(离大殿水平距离)。</summary>
        public static float ElderInT = 3.5f, EscapeT = 45f, EscapeR = 100f;
        public static int ElderRealm = 3, ElderStage = 0; public static float ElderSkill = .85f;
        /// <summary>固守: 阵在时岗位拴绳 / 阵破后拴绳 / 守灯塔拴绳(米); 玩家离灯塔多近算"在拆灯塔"; 每座被拆灯塔派几人去守。</summary>
        public static float PostLeash = 8f, PostLeashOpen = 14f, NodeLeash = 7f, NodeThreatR = 20f;
        public static int NodeGuards = 1;
        /// <summary>阵在时青云弟子守在金光内的大殿前(true), 或分守西 / 东塔与南塔旁的金光外沿(false)。</summary>
        public static bool DisciplesInside = false;
        /// <summary>阵在时明灯禅师在殿门内守灯持阵(不出金光、不去护塔), 由三名青云弟子分守三座灯塔; 阵破才出殿迎敌。</summary>
        public static bool MonkHoldsLamp = false;
        /// <summary>气血低于此比例退回心灯旁调息, 回到此比例再出来。</summary>
        public static float FallbackHp = .35f, RecoverHp = .75f;
        /// <summary>阵破反噬: 心灯掉其最大耐久的这一比例(1 = 阵破灯碎: 护寺阵以心灯为根)。</summary>
        public static float BreakLampK = 1f;
    }

    /// <summary>金刚护寺阵(罩住大雄宝殿的金色半球)。</summary>
    public sealed class TempleWard
    {
        public bool On; public Vec3 C; public float R, H, HitFlash;
        /// <summary>挡下法宝的次数与最近一次的位置(表现层读来放涟漪)。</summary>
        public int HitSeq; public Vec3 LastHit;
        public readonly List<Structure> Nodes = new List<Structure>();
        public float PulseIn; public bool PulseWarn; public int Pulses; public float LastPulseT = -99, BreakT = -99;
        public int NodesLeft { get { int n = 0; foreach (var s in Nodes) if (s.State != StructState.Destroyed) n++; return n; } }
        public float Power => Nodes.Count == 0 ? 0 : NodesLeft / (float)Nodes.Count;
        /// <summary>点是否在罩内(半球, 高 H; pad 向外扩)。</summary>
        public bool Inside(Vec3 p, float pad = 0)
        {
            float r = R + pad, dx = p.X - C.X, dz = p.Z - C.Z, dy = MathF.Max(0, p.Y - C.Y) * (R / MathF.Max(.1f, H));
            return dx * dx + dy * dy + dz * dz < r * r;
        }
    }

    public partial class Actor
    {
        /// <summary>第二章守敌: 正退回心灯旁调息。</summary>
        public bool TmFallback;
        /// <summary>不受固守约束(脚本 / 寻路测试用)。</summary>
        public bool TmFree;
    }

    public partial class Sim
    {
        /// <summary>还有青云弟子(林川 / 秦岳 / 白露)活着(明灯禅师的喊话随之变化)。</summary>
        bool TmDisciplesUp { get { foreach (var a in EvilTargets) if (a != null && a != EvilMonk && a != TempleElder && !a.Dead && !a.Gone) return true; return false; } }
        public TempleWard Ward;
        public bool WardOn => Ward != null && Ward.On && FightKind == "evil_temple";
        /// <summary>元婴驰援前剩余秒数。</summary>
        public float TempleTimeLeft;
        /// <summary>0 = 未到 / 1 = 金光破云(降临前摇) / 2 = 照夜尊者已到。</summary>
        public int TempleElderPhase;
        public float TempleElderInT, TempleEscapeLeft;
        public Actor TempleElder;
        /// <summary>元婴驰援后墨寒逃离灵光寺(无功而返)。</summary>
        public bool TempleEscaped;
        public const string TempleElderName = "照夜尊者";
        public static Vec3 TempleEscapeC => TemplePlan.WardC;

        bool[] _tmNodeDown = new bool[0]; bool _tmW120, _tmW60, _tmW30, _tmElderBark; float _tmBlockHintT = -99, _tmThreatT = -99; int _tmThreatNode = -1;
        readonly HashSet<Actor> _tmGuards = new HashSet<Actor>(); readonly HashSet<int> _tmNodeBarked = new HashSet<int>();

        /// <summary>StartEvilFight 灵光寺分支末尾: 布阵、计时清零、追加开场台词。</summary>
        void SetupTemple(List<ScriptedBark> sc)
        {
            TempleTimeLeft = TempleTune.TimeLimit; TempleElderPhase = 0; TempleElderInT = 0; TempleEscapeLeft = 0; TempleElder = null; TempleEscaped = false;
            _tmW120 = _tmW60 = _tmW30 = _tmElderBark = false; _tmBlockHintT = -99; _tmThreatT = -99; _tmThreatNode = -1; _tmGuards.Clear(); _tmNodeBarked.Clear();
            var W = Ward = new TempleWard { On = true, C = TemplePlan.WardC, R = TemplePlan.WardR, H = TemplePlan.WardH, PulseIn = TempleTune.PulseFirst };
            foreach (var n in TemplePlan.WardNodes)
            {
                var s = Env.Structures.Find(x => x.Name == n.Name); if (s == null) continue;
                if (MathF.Abs(TempleTune.NodeHpK - 1) > 1e-4f) { s.MaxHp = MathF.Max(1, s.MaxHp * TempleTune.NodeHpK); s.Hp = s.MaxHp; }
                W.Nodes.Add(s);
            }
            if (W.Nodes.Count == 0) { Ward = null; return; }      // 场景没有灯塔(旧场景): 不布阵
            _tmNodeDown = new bool[W.Nodes.Count];
            foreach (var A in Actors) A.TmFallback = false;
            sc.Add(new ScriptedBark { T = 13.5f, Who = "明灯禅师", Text = "护寺阵起了。" +(TmDisciplesUp ? "诸位守在殿前，莫要追远。" : "施主，请回吧。") });
            sc.Add(new ScriptedBark { T = 18f, Who = "墨寒", Text = "老秃驴缩壳里了。三座塔撑着……先拆塔，手脚要快。" });
            Events.Hint("拆三座灯塔破阵，五分钟内杀尽守寺的人", 5f);
        }

        // ================= 每帧(Sim.Step) =================
        void UpdateTemple(float dt)
        {
            if (FightKind != "evil_temple") { if (Ward != null || TempleElderPhase != 0) { Ward = null; TempleElderPhase = 0; TempleElder = null; } return; }
            var W = Ward; if (W != null) W.HitFlash = MathF.Max(0, W.HitFlash - dt * 2.5f);
            if (Mode != GameMode.Fight || Ready > 0 || EvilFailed) return;
            var P = Player; if (P == null || P.Dead) return;
            if (HasFoes && EAlive == 0) return;      // 已胜: 不再计时

            if (W != null && W.On)
            {
                for (int i = 0; i < W.Nodes.Count; i++)
                    if (!_tmNodeDown[i] && W.Nodes[i].State == StructState.Destroyed) { _tmNodeDown[i] = true; TempleNodeBroken(i); }
                if (W.NodesLeft == 0) BreakTempleWard();
                else TemplePulse(W, dt);
            }

            TempleTimeLeft = MathF.Max(0, TempleTune.TimeLimit - FightT);
            if (TempleElderPhase == 0)
            {
                if (!_tmW120 && TempleTimeLeft <= 120) { _tmW120 = true; TempleWarn(120); }
                if (!_tmW60 && TempleTimeLeft <= 60) { _tmW60 = true; TempleWarn(60); }
                if (!_tmW30 && TempleTimeLeft <= 30) { _tmW30 = true; TempleWarn(30); }
                if (TempleTimeLeft <= 0) TempleElderIncoming();
                return;
            }
            TempleEscapeLeft -= dt;
            if (TempleElderPhase == 1) { TempleElderInT -= dt; if (TempleElderInT <= 0) SpawnTempleElder(); }
            if (FlatDist(P.Pos, TempleEscapeC) > TempleTune.EscapeR) { TempleEscape(); return; }
            if (!_tmElderBark && TempleEscapeLeft <= 15 && TempleElder != null && !TempleElder.Dead) { _tmElderBark = true; Bark(TempleElderName, "施主，莫跑了。山门出不去的。", true); }
            if (TempleEscapeLeft <= 0)
            {
                if (TempleElder != null && !TempleElder.Dead) Bark(TempleElderName, "灯网已成。施主，随老衲回山听经吧。", true);
                EvilFail("照夜尊者一张灯网封住山门。墨寒力竭被擒。");
            }
        }

        void TempleWarn(int left)
        {
            Sfx("cue");
            if (left >= 120)
            {
                Bark("墨寒", "已经耗了三分钟……寺里这么大动静，瞒不了多久。", true);
                // 剩余时间 HUD 顶栏一直在显示, 这里只留喊话
            }
            else if (left >= 60)
            {
                var D = TempleDefenderAlive(); if (D != null) Bark(D.Name, D == EvilMonk ? "本院已传灯相召——再撑一时半刻，援手便到。" : "撑住！心灯庙本院的援手就快到了！", true);
            }
            else
            {
                Bark("墨寒", "北面山巅亮起来了……三十息内拿不下，就只能走。", true);
                Events.Hint("30 秒后正道元婴驰援！", 3.5f);
            }
        }

        Actor TempleDefenderAlive()
        {
            if (EvilMonk != null && !EvilMonk.Dead) return EvilMonk;
            foreach (var a in EvilTargets) if (a != null && !a.Dead && a != TempleElder) return a;
            return null;
        }

        // ================= 灯塔 / 阵破 =================
        void TempleNodeBroken(int i)
        {
            var W = Ward; var s = W.Nodes[i]; int left = W.NodesLeft;
            W.HitFlash = 1; DoShake(.35f); Sfx("shatter");
            Burst(new Vec3(s.X, s.H * .8f, s.Z), 0xffd060, 40, 10, 1f, 1.2f);
            if (left > 0)
            {
                var D = TempleDefenderAlive(); if (D != null) Bark(D.Name, left == 2 ? "倒了一座！守住另外两座！" : "只剩一座灯塔了！护住它！", true);
                Bark("墨寒", left == 2 ? "一座。" : "最后一座。", false);
                Events.Hint("护法灯塔已毁 " + (W.Nodes.Count - left) + " / " + W.Nodes.Count + "  ·  金光震减弱", 3f);
            }
        }

        void BreakTempleWard()
        {
            var W = Ward; if (W == null || !W.On) return;
            W.On = false; W.BreakT = Time; W.HitFlash = 1; W.PulseWarn = false; _tmGuards.Clear();
            Burst(W.C + new Vec3(0, 6, 0), 0xffe08a, 70, 18, 1.2f, 1.6f); DoShake(.8f); Sfx("shatter");
            var L = EvilLamp;      // 阵破反噬: 护寺阵借的是心灯的灯力, 阵一破心灯也跟着裂
            if (L != null && L.State != StructState.Destroyed && TempleTune.BreakLampK > 0) DamageStructure(L, L.MaxHp * TempleTune.BreakLampK, Player);
            bool lampGone = L == null || L.State == StructState.Destroyed;
            if (!lampGone)
            {
                if (EvilMonk != null && !EvilMonk.Dead) Bark("明灯禅师", TmDisciplesUp ? "护寺金光……散了。诸位退到灯前，守住心灯！" : "护寺金光……散了。老衲，退守心灯。", true);
                else { var D = TempleDefenderAlive(); if (D != null) Bark(D.Name, "金光散了——守住心灯！", true); }
            }
            Bark("墨寒", lampGone ? "灯也跟着碎了？省事。" : "壳子没了。剩下的，一个个来。", true);
            Events.Hint(lampGone ? "阵破，心灯也碎了——杀尽守敌" : "阵破了——打碎心灯，守敌就没处调息", 4f);
        }

        void TemplePulse(TempleWard W, float dt)
        {
            W.PulseIn -= dt;
            if (!W.PulseWarn && W.PulseIn <= TempleTune.PulseWarn)
            {
                W.PulseWarn = true;
                if (W.Pulses == 0) Events.Hint("退出金光外圈", 2.2f);      // "金光蓄势"在 HUD 上已有, 这里只在第一次说怎么躲
            }
            if (W.PulseIn > 0) return;
            W.PulseIn = TempleTune.PulseT; W.PulseWarn = false; W.Pulses++; W.LastPulseT = Time;
            float k = TempleTune.PulseHpK * W.Power; if (k <= 0) return;
            DoShake(.45f); Sfx("stun");
            float rr = W.R + TempleTune.PulsePad;
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i]; if (a.Team != Team.Player || a.Dead || a.Gone) continue;
                float dx = a.Pos.X - W.C.X, dz = a.Pos.Z - W.C.Z, d = MathF.Sqrt(dx * dx + dz * dz);
                if (d > rr || a.Pos.Y > W.C.Y + W.H + 6) continue;
                Vec3 o = d > .1f ? new Vec3(dx / d, 0, dz / d) : new Vec3(0, 0, 1);
                a.Invuln = 0;
                // 来源取在人身内侧(仍在罩外): 别被自家金光的 WardDR 减免
                if (HurtActor(a, a.MaxHp * k, a.Pos - o * .3f)) { Text(a.Chest, "金光震", "stun"); Burst(a.Chest, 0xffd060, 10, 6, .4f, .5f); }
                a.Kb += o * TempleTune.PulseKb;
            }
        }

        // ================= 屏障 =================
        /// <summary>MoveActor 末尾: 邪道一方碰到护寺金光被推出(地面水平推, 空中沿球面法线推)。</summary>
        void TempleWardPush(Actor A)
        {
            if (!WardOn || A.Team != Team.Player || A.Dead || A.Gone) return;
            var W = Ward; float rad = A.HbR + .05f, R = W.R + rad, k = W.R / W.H;
            float dx = A.Pos.X - W.C.X, dz = A.Pos.Z - W.C.Z, dy = MathF.Max(0, A.Pos.Y - W.C.Y) * k;
            float d2 = dx * dx + dy * dy + dz * dz; if (d2 >= R * R) return;
            float d = MathF.Sqrt(d2);
            if (!A.Fly || dy < 1.5f)
            {
                float hr = MathF.Sqrt(MathF.Max(0, R * R - dy * dy)), h = MathF.Sqrt(dx * dx + dz * dz);
                float nx = h > 1e-3f ? dx / h : 0, nz = h > 1e-3f ? dz / h : 1;
                A.Pos.X = W.C.X + nx * hr; A.Pos.Z = W.C.Z + nz * hr;
                float vin = A.Vel.X * nx + A.Vel.Z * nz; if (vin < 0) { A.Vel.X -= nx * vin; A.Vel.Z -= nz * vin; }
                float kin = A.Kb.X * nx + A.Kb.Z * nz; if (kin < 0) { A.Kb.X -= nx * kin; A.Kb.Z -= nz * kin; }
            }
            else
            {
                float nx = dx / d, ny = dy / d, nz = dz / d;
                A.Pos.X = W.C.X + nx * R; A.Pos.Z = W.C.Z + nz * R; A.Pos.Y = W.C.Y + ny * R / k;
                float vin = A.Vel.X * nx + A.Vel.Y * ny + A.Vel.Z * nz; if (vin < 0) A.Vel -= new Vec3(nx, ny, nz) * vin;
            }
            UpdateBoxes(A);
        }

        /// <summary>HitsCollider 采样点: 邪道法宝撞上护寺金光 → 被挡下(不伤阵), 返回 true(结束飞行)。</summary>
        bool TempleWardWeaponHit(Weapon w, Vec3 p)
        {
            if (!WardOn) return false;
            if (w.Team == Team.Player) { if (!Ward.Inside(p, w.R * .5f)) return false; }
            else if (w.Team != Team.Enemy || w.Owner == null || w.Owner == TempleElder || !Ward.Inside(w.Owner.Chest, -.5f) || Ward.Inside(p, -w.R * .5f)) return false;      // 罩内正道的法宝也出不去: 要出手就得走出金光
            TempleWardBlocked(p, w.Owner);
            return true;
        }

        /// <summary>HookIncomingDamage: 金光两侧互不相伤 —— 一方在罩内、伤害来自罩外(或反之)时 ×WardDR(破雾、掌、吼……)。</summary>
        float TempleWardDamage(Actor B, float dmg, Vec3 from)
        {
            if (dmg <= 0 || !WardOn || B == TempleElder) return dmg;
            bool bIn = Ward.Inside(B.Chest, .3f), fIn = Ward.Inside(from, -.5f);
            if (bIn == fIn) return dmg;
            if (B.Team == Team.Player ? !fIn : !bIn) return dmg;      // 只管"罩内正道 ↔ 罩外邪道"
            TempleWardBlocked(B.Chest, null);
            return dmg * TempleTune.WardDR;
        }

        void TempleWardBlocked(Vec3 p, Actor by)
        {
            var W = Ward; W.HitFlash = 1; W.HitSeq++; W.LastHit = p;
            Burst(p, 0xffd870, 6, 5, .35f, .5f);
            if (by != null && by.IsPlayer && Time - _tmBlockHintT > 25)
            {
                _tmBlockHintT = Time; Text(p, "金光护寺", "qi");
                Events.Hint("打不穿金光——先拆灯塔", 3f);
            }
        }

        // ================= 固守 AI =================
        /// <summary>LampGuardSteer 之后: 守敌拴在岗位 / 守灯塔 / 退回心灯调息。照夜尊者不受约束。</summary>
        void TempleHoldSteer(Actor A)
        {
            if (FightKind != "evil_temple" || Mode != GameMode.Fight || Ready > 0) return;
            if (A.Team != Team.Enemy || A.Dead || A.Gone || A.Ai == null || A.Phantom || A == TempleElder || A.TmFree) return;
            var P = Player; if (P == null) return;
            var L = EvilLamp; bool lampUp = L != null && L.State != StructState.Destroyed;
            float hk = A.MaxHp > 0 ? A.Hp / A.MaxHp : 1;
            if (!A.TmFallback && lampUp && hk < TempleTune.FallbackHp)
            {
                A.TmFallback = true;
                Bark(A.Name, A == EvilMonk ? (TmDisciplesUp ? "老衲退守心灯，诸位稍挡。" : "老衲退守心灯。") : "我退到心灯旁调息——顶住！", false);
            }
            else if (A.TmFallback && (hk >= TempleTune.RecoverHp || !lampUp)) A.TmFallback = false;

            // 每 0.4 秒重判一次: 玩家在拆哪座灯塔, 派谁去守
            if (MathF.Abs(Time - _tmThreatT) > .4f) { _tmThreatT = Time; TempleAssignGuards(P); }

            Vec3 anchor; float leash;
            var lp = TemplePlan.LampPos;
            if (A.TmFallback)
            {
                // 大殿南墙(z≈-3)只在正中开门: 殿外先走到门口, 再进殿到灯前
                if (A.Pos.Z > -4.5f && MathF.Abs(A.Pos.X) > 1.6f) { anchor = new Vec3(0, 0, 0.5f); leash = 1.2f; }
                else { anchor = new Vec3(lp.X + (A.Id % 3 - 1) * 2.4f, 0, lp.Z + 5f); leash = 2.5f; }
            }
            else if (WardOn && _tmThreatNode >= 0 && _tmGuards.Contains(A))
            {
                var s = Ward.Nodes[_tmThreatNode]; var to = new Vec3(Ward.C.X - s.X, 0, Ward.C.Z - s.Z); float tl = to.Length;
                anchor = new Vec3(s.X, 0, s.Z) + (tl > .1f ? to / tl * 3.5f : Vec3.Zero); leash = TempleTune.NodeLeash;
                if (!_tmNodeBarked.Contains(_tmThreatNode)) { _tmNodeBarked.Add(_tmThreatNode); Bark(A.Name, A == EvilMonk ? "施主，那座塔动不得。" : "他在拆灯塔——我去守！", false); }
                A.Target = P;
            }
            else { anchor = TemplePost(A); leash = WardOn ? TempleTune.PostLeash : TempleTune.PostLeashOpen; }
            // 固守不远追: 战术遁法(截击/欺身的人剑合一、血遁)一出拴绳就收住。原先遁到六十米外的人身边再慢慢飞回来, 离岗几十米(射程翻倍后更容易被测到)
            if (!A.TmFallback && (A.Ai.TbMode == 1 || A.Ai.TbMode == 2) && (A.MergeT > 0 || A.BloodDashT > 0) && FlatDist(A.Pos, anchor) > leash + 2)
            {
                if (A.MergeT > 0) { A.MergeT = 0; A.BlinkCd = MathF.Max(A.BlinkCd, MergeCd); }
                A.BloodDashT = 0; A.Ai.TbMode = 0; A.Ai.TbTgt = null;
            }
            TempleLeash(A, anchor, leash, A.TmFallback ? .2f : 1.5f);      // 退守时贴地飞: 殿门只有 2.8 米高
        }

        void TempleAssignGuards(Actor P)
        {
            _tmGuards.Clear(); _tmThreatNode = -1;
            if (!WardOn || P == null || P.Dead) return;
            float best = TempleTune.NodeThreatR;
            for (int i = 0; i < Ward.Nodes.Count; i++)
            {
                var s = Ward.Nodes[i]; if (s.State == StructState.Destroyed) continue;
                float d = FlatDist(P.Pos, new Vec3(s.X, 0, s.Z)); if (d < best) { best = d; _tmThreatNode = i; }
            }
            if (_tmThreatNode < 0) return;
            var n = Ward.Nodes[_tmThreatNode]; var np = new Vec3(n.X, 0, n.Z);
            for (int k = 0; k < TempleTune.NodeGuards; k++)
            {
                Actor pick = null; float pd = float.MaxValue;
                foreach (var a in EvilTargets)
                {
                    if (a == null || a.Dead || a.Gone || a.TmFallback || a == TempleElder || _tmGuards.Contains(a) || (a == EvilMonk && TempleTune.MonkHoldsLamp)) continue;
                    float d = FlatDist(a.Pos, np); if (d < pd) { pd = d; pick = a; }
                }
                if (pick == null) break; _tmGuards.Add(pick);
            }
        }

        /// <summary>
        /// 岗位。金光在时守在金光外沿的灯塔旁(罩内出不了手, 要打就得站出来): 明灯禅师守南塔(正对山门), 青云弟子分守西 / 东塔;
        /// 阵破后都收回大殿前(心灯灵光内)。
        /// </summary>
        Vec3 TemplePost(Actor A)
        {
            int i = -1; if (A != EvilMonk) { i = 0; foreach (var a in EvilTargets) { if (a == A) break; if (a != EvilMonk && a != TempleElder) i++; } }
            if (WardOn && i < 0 && TempleTune.MonkHoldsLamp) return new Vec3(0, 0, 0.5f);      // 明灯禅师在殿门内守灯持阵(金光内出不了手), 阵破才出殿
            if (WardOn && i >= 0 && TempleTune.DisciplesInside)
                switch (i % 3) { case 0: return new Vec3(-8, 0, 3); case 1: return new Vec3(8, 0, 3); default: return new Vec3(0, 0, 5); }      // 青云弟子在金光内大殿前结阵(出不了手), 有灯塔被拆才出罩去守
            if (WardOn)
                switch (i < 0 ? -1 : i % 3) { case -1: return new Vec3(-3.5f, 0, 11.5f); case 0: return new Vec3(-26.5f, 0, -6.5f); case 1: return new Vec3(26.5f, 0, -6.5f); default: return new Vec3(4, 0, 11.5f); }
            switch (i < 0 ? -1 : i % 3) { case -1: return new Vec3(0, 0, 0); case 0: return new Vec3(-9, 0, 3); case 1: return new Vec3(9, 0, 3); default: return new Vec3(0, 0, 6); }
        }

        /// <summary>水平拴绳: 超出就往回走(不远追), 贴近边缘时去掉往外的移动分量。仍可远程出手。</summary>
        void TempleLeash(Actor A, Vec3 anchor, float leash, float flyH = 1.5f)
        {
            float dx = A.Pos.X - anchor.X, dz = A.Pos.Z - anchor.Z, d = MathF.Sqrt(dx * dx + dz * dz);
            if (d > leash)
            {
                var mv = new Vec3(-dx / d, 0, -dz / d);
                if (A.Fly) mv.Y = MathUtil.Clamp((Env.TerrainH(anchor.X, anchor.Z) + flyH - A.Pos.Y) * (flyH < 1 ? .6f : .3f), -1, 1);
                A.Mv = mv.LengthSq > 1 ? mv.Normalized() : mv;
                A.WantDash = d > leash + 12 && A.Ling > A.MaxLing * .3f;
                if (A.Target == null || d > leash + 6) A.Yaw = MathUtil.LookYaw(mv.X, mv.Z);
            }
            else if (d > leash * .6f && d > .01f)
            {
                float nx = dx / d, nz = dz / d, o = A.Mv.X * nx + A.Mv.Z * nz;
                if (o > 0) { A.Mv = new Vec3(A.Mv.X - nx * o, A.Mv.Y, A.Mv.Z - nz * o); A.WantDash = false; }
            }
        }

        // ================= 元婴驰援 =================
        void TempleElderIncoming()
        {
            TempleElderPhase = 1; TempleElderInT = TempleTune.ElderInT; TempleEscapeLeft = TempleTune.EscapeT;
            DoShake(.6f); Sfx("cue");
            Events.Bark("", "（北面山巅，一道金光破云而下——）");
            var D = TempleDefenderAlive(); if (D != null) Bark(D.Name, D == EvilMonk ? "照夜师叔……本院的灯，到了。" : "是心灯庙本院的照夜尊者！我们撑住了！", true);
            Bark("墨寒", "元婴……楼里的情报没算到这一个。走！", true);
            Events.Banner(TempleElderName + " 驰援", 1);
            Events.Hint("正道元婴驰援！" + (int)TempleTune.EscapeT + " 秒内逃出灵光寺（离寺 " + (int)TempleTune.EscapeR + " 米外）", 5f);
        }

        /// <summary>照夜尊者(心灯庙本院戒律首座, 元婴初期)自大殿上空降下, 专追墨寒。</summary>
        public Actor SpawnTempleElder()
        {
            TempleElderPhase = 2; TempleElderInT = 0;
            float x = 0, z = -30, y = 30;
            var s = new ActorSpec
            {
                Kind = "zhaoye", Name = TempleElderName, Team = Team.Enemy, Realm = TempleTune.ElderRealm, Stage = TempleTune.ElderStage, Look = "mingdeng", HbR = .5f, Fly = true, X = x, Y = y, Z = z,
                Loadout = Sects.LoadoutOf("xindeng"), Gongfa = Sects.GongfaOf("xindeng", 3),
                Ai = new AiState { Skill = TempleTune.ElderSkill, Sense = true, CanFly = true, WantFly = true, Want = 7, AtkMin = 1.1f, AtkMax = 2.2f, Aggr = 1.3f, WaveP = 0, PalmP = .5f, BeamP = 0, DefP = 1, Monk = true, Prefer = "player" },
            };
            var E = SpawnUnit(s); Sects.Apply(E, "xindeng", 3);      // 元婴初期白板 + 高级心灯录, 不挂法力倍率
            for (int i = 0; i < E.Gongfa.Count; i++) if (E.Gongfa[i].Id == "xindeng") E.Gongfa[i] = new GongfaLv("xindeng", GongfaAdvLv);
            EnsurePools(E); ApplyRealm(E); ResetActor(E); E.Ai.Monk = true; E.TmFallback = false;
            E.Fly = true; E.OnGround = false; E.Pos = new Vec3(x, y, z); var P = Player; if (P != null) E.Target = P;
            E.Yaw = P != null ? MathUtil.LookYaw(P.Pos.X - x, P.Pos.Z - z) : 0; UpdateBoxes(E);
            TempleElder = E; EvilTargets.Add(E); EAlive++;
            Burst(E.Chest, 0xffe08a, 80, 14, 1.4f, 1.8f); DoShake(.7f); Sfx("cue");
            Bark(TempleElderName, "灵光寺的灯，轮不到雾都来吹。", true);
            return E;
        }

        void TempleEscape()
        {
            if (EvilFailed) return;
            TempleEscaped = true;
            Bark("墨寒", "白跑一趟……这笔账先记着。", true);
            EvilFail("照夜尊者驰援灵光寺，墨寒负伤遁走。心灯未灭、守敌未尽——此行无功而返。");
        }
    }
}
