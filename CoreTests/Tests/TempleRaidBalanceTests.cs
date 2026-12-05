using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Qingyun.Core;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 邪道第二章「夜袭灵光寺」重做: 金刚护寺阵(三座护法灯塔) / 固守 AI / 五分钟元婴驰援 / 逃离。
    /// 规则测试随普通测试跑; 胜率测量(墨寒交给 AiBrain, 技能 .7 ≈ 普通玩家, 叠加"拆灯塔 → 打心灯 → 元婴来了就逃"的意图)默认跳过:
    ///   QY_TEMPLE=1 [QY_N=40] [QY_SKILL=.7] dotnet test --filter TempleRaidBalanceTests
    /// </summary>
    public class TempleRaidBalanceTests
    {
        readonly ITestOutputHelper _out;
        public TempleRaidBalanceTests(ITestOutputHelper o) { _out = o; }

        sealed class TempleEnv : WorldEnv
        {
            public TempleEnv() { Kind = "lingguang_temple"; AirOnly = false; FlyRadius = 150; Destructible = true; SpawnX = 0; SpawnZ = 118; MinFlyY = -80; FallY = -70; Structures = TemplePlan.Build(); }
            public override float TerrainH(float x, float z) => TemplePlan.Height(x, z);
            public override bool Walkable(float x, float z) => TemplePlan.Walkable(x, z);
        }
        sealed class PlainEnv : WorldEnv
        {
            public PlainEnv() { Kind = "plaza"; SpawnX = 0; SpawnZ = 6; }
            public override float TerrainH(float x, float z) => 0;
            public override bool Walkable(float x, float z) => x * x + z * z < 44 * 44;
        }

        static Sim NewSim(int seed)
        {
            var sim = new Sim(null, new PlainEnv(), new SimEvents(), new Rng(seed * 7919 + 13));
            sim.EnvFactory = k => k == "lingguang_temple" ? new TempleEnv() : new PlainEnv();
            var P0 = sim.CreatePlayer(); sim.EnsurePools(P0); sim.ApplyRealm(P0);
            return sim;
        }

        // ================= 规则 =================
        [Fact]
        public void Ward_nodes_timer_and_escape_rules()
        {
            var sim = NewSim(3); bool failed = false; sim.OnEvilFailed = t => failed = true;
            sim.StartFight("evil_temple"); sim.T.God = true;
            var W = sim.Ward; Assert.NotNull(W); Assert.True(sim.WardOn); Assert.Equal(3, W.Nodes.Count);
            foreach (var n in W.Nodes) Assert.False(W.Inside(new Vec3(n.X, 1, n.Z)));      // 灯塔在金光外, 打得到
            Assert.True(W.Inside(TemplePlan.LampPos));                                     // 心灯在金光内
            sim.Ready = 0; var P = sim.Player;

            // 邪道被推出金光
            P.Pos = new Vec3(0, 0, -10); P.Fly = false; P.OnGround = true; sim.MoveActor(P, Vec3.Zero, false, 1f / 60);
            Assert.False(W.Inside(P.Pos)); Assert.True(Sim.FlatDist(P.Pos, W.C) >= W.R - .01f);

            // 罩内正道受罩外来的伤害大减
            var M = sim.EvilMonk; M.Pos = new Vec3(0, 0, -6); sim.UpdateBoxes(M); M.Qi = 0; M.Invuln = 0; float h0 = M.Hp;
            sim.HurtActor(M, 100, new Vec3(0, 1, 30)); Assert.InRange(h0 - M.Hp, 100 * TempleTune.WardDR - .5f, 100 * TempleTune.WardDR + .5f);

            // 毁掉三座灯塔 → 阵破
            P.Pos = new Vec3(0, 0, 40); sim.UpdateBoxes(P);
            foreach (var n in W.Nodes) sim.DamageStructure(n, n.MaxHp * 2, P);
            sim.Step(1f / 60);
            Assert.False(sim.WardOn); Assert.Equal(0, W.NodesLeft);

            // 五分钟到点 → 元婴驰援; 前摇后照夜尊者登场
            sim.FightT = TempleTune.TimeLimit + .01f; sim.Step(1f / 60);
            Assert.Equal(1, sim.TempleElderPhase);
            sim.Run(TempleTune.ElderInT + .2f);
            Assert.Equal(2, sim.TempleElderPhase); Assert.NotNull(sim.TempleElder); Assert.Equal(3, sim.TempleElder.Realm);
            Assert.False(failed);

            // 逃出 100 米 = 无功而返(任务失败, 记为逃脱)
            P.Pos = new Vec3(0, 0, TemplePlan.WardC.Z + TempleTune.EscapeR + 5); sim.UpdateBoxes(P); sim.Step(1f / 60);
            Assert.True(failed); Assert.True(sim.TempleEscaped); Assert.True(sim.EvilFailed);
        }

        [Fact]
        public void Escape_timer_runs_out_means_caught()
        {
            var sim = NewSim(5); string text = null; sim.OnEvilFailed = t => text = t;
            sim.StartFight("evil_temple"); sim.T.God = true; sim.Ready = 0;
            var P = sim.Player; P.Pos = new Vec3(0, 0, 40); sim.UpdateBoxes(P);
            sim.FightT = TempleTune.TimeLimit + .01f;
            for (float t = 0; t < TempleTune.EscapeT + 15 && text == null; t += 1f / 30) { P.Pos = new Vec3(0, 0, 40); foreach (var a in sim.Actors) if (a.Team == Team.Enemy) a.Hp = a.MaxHp; sim.Step(1f / 30); }      // 守敌不死(血羽鸦会自己去打)
            _out.WriteLine($"phase={sim.TempleElderPhase} esc={sim.TempleEscapeLeft:0.0} mode={sim.Mode} fightT={sim.FightT:0} ealive={sim.EAlive} failed={sim.EvilFailed} dead={P.Dead}");
            Assert.NotNull(text); Assert.False(sim.TempleEscaped); Assert.Contains("被擒", text);
        }

        /// <summary>固守半径: 最远的岗位(西 / 东塔旁, 离阵心约 27.5 米) + 拴绳 + 4 米余量。</summary>
        static float HoldR => 27.5f + TempleTune.PostLeash + 4;

        [Fact]
        public void Defenders_hold_near_the_temple_core()
        {
            // 阵在时青云弟子的岗位在西 / 东塔旁(离阵心约 27.5 米, TemplePost), 拴绳 PostLeash, 再给 4 米回拉余量
            // 玩家远远站在山门外: 守敌不追出去(固守), 仍在大殿附近
            var sim = NewSim(9); sim.StartFight("evil_temple"); sim.T.God = true;
            var P = sim.Player; sim.Run(3.2f);
            for (int i = 0; i < 60 * 30; i++) { P.Pos = new Vec3(0, 0, 58); P.Fly = false; P.OnGround = true; sim.UpdateBoxes(P); sim.Step(1f / 60); }
            foreach (var a in sim.EvilTargets)
            {
                if (a == null || a.Dead || a == sim.TempleElder) continue;
                float d = Sim.FlatDist(a.Pos, TemplePlan.WardC);
                _out.WriteLine(a.Name + " d=" + d.ToString("0.0"));
                Assert.True(d < HoldR, a.Name + " strayed " + d);
            }
        }

        [Fact]
        public void Unleashed_defenders_would_chase_control()
        {
            // 对照: 同一情形去掉固守拴绳(TmFree), 至少有一名守敌会追出金光外圈 —— 证明上面的"不追"来自固守而非看不见玩家
            var sim = NewSim(9); sim.StartFight("evil_temple"); sim.T.God = true;
            foreach (var a in sim.EvilTargets) if (a != null) a.TmFree = true;
            var P = sim.Player; sim.Run(3.2f);
            float far = 0;
            for (int i = 0; i < 60 * 30; i++)
            {
                P.Pos = new Vec3(0, 0, 58); P.Fly = false; P.OnGround = true; sim.UpdateBoxes(P); sim.Step(1f / 60);
                foreach (var a in sim.EvilTargets) if (a != null && !a.Dead) far = MathF.Max(far, Sim.FlatDist(a.Pos, TemplePlan.WardC));
            }
            _out.WriteLine("max d=" + far.ToString("0.0"));
            Assert.True(far > HoldR, "unleashed defenders never left: " + far);
        }

        [Fact]
        public void Defender_goes_to_guard_threatened_node_and_falls_back_when_hurt()
        {
            var sim = NewSim(11); sim.StartFight("evil_temple"); sim.T.God = true; sim.Ready = 0;
            var P = sim.Player; var W = sim.Ward; var west = W.Nodes[1];      // 西塔
            var M = sim.EvilMonk; foreach (var a in sim.Actors) if (!a.IsPlayer && a != M) a.Gone = true;      // 只留明灯禅师(岗位在南塔): 西塔被拆时他得离岗去守
            west.Indestructible = true;      // 只验派人去守: 守塔的人自己的飞剑擦到灯塔(只剩百来点耐久)也会把它打塌, 塔一倒就不用守了
            for (int i = 0; i < 60 * 12; i++) { P.Pos = new Vec3(west.X - 8, 0, west.Z); P.Fly = false; P.OnGround = true; sim.UpdateBoxes(P); sim.Step(1f / 60); }
            west.Indestructible = false;
            float best = float.MaxValue;
            foreach (var a in sim.EvilTargets) if (a != null && !a.Dead && !a.Gone) best = MathF.Min(best, Sim.FlatDist(a.Pos, new Vec3(west.X, 0, west.Z)));
            _out.WriteLine("nearest defender to west node: " + best.ToString("0.0"));
            Assert.True(best < TempleTune.NodeLeash + 4, "no defender guarding the node: " + best);

            // 气血低于 FallbackHp → 退回心灯旁
            M.Hp = M.MaxHp * (TempleTune.FallbackHp - .1f);
            for (int i = 0; i < 60 * 15; i++) { P.Pos = new Vec3(west.X - 8, 0, west.Z); sim.UpdateBoxes(P); if (M.Hp > M.MaxHp * .3f) M.Hp = M.MaxHp * .3f; sim.Step(1f / 60); }
            _out.WriteLine($"monk pos=({M.Pos.X:0.0},{M.Pos.Z:0.0}) fb={M.TmFallback}"); Assert.True(M.TmFallback);
            Assert.True(Sim.FlatDist(M.Pos, TemplePlan.LampPos) < 10, "monk did not fall back: " + Sim.FlatDist(M.Pos, TemplePlan.LampPos));
        }

        [Fact]
        public void Ward_pulse_hits_attackers_near_the_rim_and_scales_with_nodes()
        {
            var sim = NewSim(13); sim.StartFight("evil_temple"); sim.T.God = false; sim.Ready = 0;
            var P = sim.Player; var W = sim.Ward;
            foreach (var a in sim.Actors) if (!a.IsPlayer && a != sim.EvilMonk) a.Gone = true;      // 只看金光震; 明灯禅师留在殿里(罩内出不了手), 免得"守敌全灭"提前判胜
            var M = sim.EvilMonk; M.TmFree = true; M.Pos = new Vec3(0, 0, -12); M.Ai.AtkT = 999; sim.UpdateBoxes(M);
            float Pulse(Vec3 at)
            {
                P.Pos = at; P.Fly = false; P.OnGround = true; P.Hp = P.MaxHp; P.Qi = 0; P.Invuln = 0; P.Kb = Vec3.Zero; sim.UpdateBoxes(P);
                for (int i = 0; i < 30; i++) sim.Step(1f / 60);      // 等上一记的顿帧(Hitstop)过去
                P.Pos = at; P.Vel = Vec3.Zero; P.Hp = P.MaxHp; P.Qi = 0; P.Invuln = 0; P.Kb = Vec3.Zero; sim.UpdateBoxes(P);
                W.PulseIn = 1f / 120; float h0 = P.Hp; int n0 = W.Pulses; sim.Step(1f / 60); Assert.Equal(n0 + 1, W.Pulses); return h0 - P.Hp;
            }
            float near = Pulse(new Vec3(0, 0, W.C.Z + W.R + 3));
            float far = Pulse(new Vec3(0, 0, W.C.Z + W.R + TempleTune.PulsePad + 8));
            sim.DamageStructure(W.Nodes[0], W.Nodes[0].MaxHp * 2, P); sim.Step(1f / 60);
            float weak = Pulse(new Vec3(0, 0, W.C.Z + W.R + 3));
            _out.WriteLine($"near={near:0.0} far={far:0.0} weak(2/3)={weak:0.0}");
            Assert.True(near > 0); Assert.Equal(0, far, 3); Assert.True(weak < near && weak > 0);
        }

        // ================= 胜率 =================
        public sealed class Result { public bool Win, Dead, Escaped, Caught; public float T; public int Nodes; public bool WardBroken, LampBroken; public int Alive; }

        static readonly MethodInfo Unstick = typeof(Sim).GetMethod("AiUnstick", BindingFlags.NonPublic | BindingFlags.Instance);

        static AiState PlayerAi(Actor P, float skill)
        {
            var L = P.Loadout;
            return new AiState
            {
                Skill = skill, Sense = true, CanFly = true, Want = 10 + skill * 4, AtkMin = 1.8f - skill * .6f, AtkMax = 3.4f - skill, Aggr = 1, WaveP = .18f,
                DefP = MathUtil.Clamp(.5f + skill * .5f, 0, 1), MistUse = true, BeamP = L.Pofog > 0 || L.Nianhua ? .9f : 0, PalmP = L.Palm ? .35f : 0, YudengP = .5f,
            };
        }

        public static Result RunOne(int seed, float skill = .7f, Action<Sim> trace = null)
        {
            var sim = NewSim(seed);
            bool won = false, failed = false;
            sim.OnFightWon = () => won = true; sim.OnEvilFailed = t => failed = true;
            sim.StartFight("evil_temple");
            var P = sim.Player; P.Ai = PlayerAi(P, skill); P.Ai.Sense = sim.HasSenseArt(P);
            var unstick = Unstick != null ? (Action<Actor, float>)Unstick.CreateDelegate(typeof(Action<Actor, float>), sim) : null;
            var goal = new TempleGoal(); var stuck = new StuckEscape(seed);
            sim.PlayerProxy = (A, dt) =>
            {
                A.IsPlayer = false;
                try { AiBrain.Think(A, dt, sim, sim); } finally { A.IsPlayer = true; }
                goal.Steer(sim, A, dt);
                unstick?.Invoke(A, dt);
                stuck.Fix(A, dt);
                sim.MoveActor(A, A.Mv, A.WantDash, dt);
            };
            float cap = TempleTune.TimeLimit + TempleTune.EscapeT + 20;
            const float dt0 = 1f / 60f; float t = 0;
            while (t < cap + 6)
            {
                sim.Step(dt0); t += dt0; trace?.Invoke(sim);
                if (won || failed || P.Dead) break;
                if (sim.Mode == GameMode.Fight && sim.FightT > cap) break;
            }
            var W = sim.Ward;
            return new Result
            {
                Win = won && !P.Dead, Dead = P.Dead && !won, Escaped = sim.TempleEscaped, Caught = failed && !sim.TempleEscaped, T = sim.FightT,
                Nodes = W == null ? 0 : W.Nodes.Count - W.NodesLeft, WardBroken = W != null && !W.On, LampBroken = sim.EvilLamp != null && sim.EvilLamp.State == StructState.Destroyed,
                Alive = sim.EvilTargets.Count(a => a != null && !a.Dead && a != sim.TempleElder),
            };
        }

        /// <summary>
        /// 玩家意图(战斗动作仍由 AiBrain 出): 金光在时去最近的灯塔、朝它发控水珠, 金光震预警时退出外圈;
        /// 阵破后心灯未毁就推进去打心灯; 元婴驰援后不恋战, 驾云往离寺最近的方向逃。
        /// </summary>
        sealed class TempleGoal
        {
            float _shotT;
            public void Steer(Sim s, Actor A, float dt)
            {
                _shotT -= dt;
                var C = TemplePlan.WardC;
                if (s.TempleElderPhase > 0)
                {
                    var away = new Vec3(A.Pos.X - C.X, 0, A.Pos.Z - C.Z); float al = away.Length; away = al > 1 ? away / al : new Vec3(0, 0, 1);
                    if (!A.Fly && A.St.CanFly && A.Ling > A.MaxLing * .08f) s.CloudCast(A);
                    var mv = away; if (A.Fly) mv.Y = MathUtil.Clamp((s.Env.TerrainH(A.Pos.X, A.Pos.Z) + 14 - A.Pos.Y) * .3f, -1, 1);
                    A.Mv = mv.LengthSq > 1 ? mv.Normalized() : mv; A.WantDash = A.Ling > A.MaxLing * .15f; A.Yaw = MathUtil.LookYaw(mv.X, mv.Z);
                    return;
                }
                var W = s.Ward;
                if (s.WardOn)
                {
                    // 金光震预警: 退出外圈
                    float dc = Sim.FlatDist(A.Pos, C);
                    if (W.PulseWarn && dc < W.R + TempleTune.PulsePad + 1.5f)
                    {
                        var o = new Vec3(A.Pos.X - C.X, 0, A.Pos.Z - C.Z) / MathF.Max(.1f, dc);
                        A.Mv = o; A.WantDash = A.Ling > A.MaxLing * .2f; return;
                    }
                    Structure node = null; float nd = float.MaxValue;
                    foreach (var n in W.Nodes) { if (n.State == StructState.Destroyed) continue; float d = Sim.FlatDist(A.Pos, new Vec3(n.X, 0, n.Z)); if (d < nd) { nd = d; node = n; } }
                    if (node == null) return;
                    bool foeNear = false;
                    foreach (var e in s.EvilTargets) if (e != null && !e.Dead && !e.Gone && e.Pos.DistanceSq(A.Pos) < 12 * 12 && !W.Inside(e.Chest)) { foeNear = true; break; }
                    if (nd > 13 && !(foeNear && A.Hp > A.MaxHp * .4f))
                    {
                        var d = new Vec3(node.X - A.Pos.X, 0, node.Z - A.Pos.Z) / nd;
                        if (A.Fly) d.Y = MathUtil.Clamp((s.Env.TerrainH(A.Pos.X, A.Pos.Z) + 4 - A.Pos.Y) * .3f, -1, 1);
                        A.Mv = d.LengthSq > 1 ? d.Normalized() : d; A.WantDash = nd > 30 && A.Ling > A.MaxLing * .4f;
                    }
                    if (nd < 30 && _shotT <= 0 && A.Ling > A.MaxLing * (foeNear ? .5f : .3f) && A.CastT <= 0)      // 有守敌在旁时留法力对敌
                    {
                        var aim = new Vec3(node.X, node.H * .5f, node.Z);
                        if (s.FireSword(A, aim, null, null, false)) _shotT = foeNear ? 1.6f : .8f;
                    }
                    return;
                }
                var L = s.EvilLamp; if (L == null || L.State == StructState.Destroyed) return;
                // 心灯在殿里: 站到殿门正前方(x≈0)隔着门洞打
                var lp = TemplePlan.LampPos; var spot = new Vec3(0, 0, 5); var dl3 = new Vec3(spot.X - A.Pos.X, 0, spot.Z - A.Pos.Z); float dl = dl3.Length;
                if (dl > 3 && A.Ling > A.MaxLing * .3f && A.Hp > A.MaxHp * .4f)
                {
                    var mv = dl3 / dl; if (A.Fly) mv.Y = MathUtil.Clamp((1.5f - A.Pos.Y) * .3f, -1, 1);
                    A.Mv = mv.LengthSq > 1 ? mv.Normalized() : mv;
                }
                if (dl < 8 && _shotT <= 0 && A.Ling > A.MaxLing * .25f && A.CastT <= 0)
                {
                    if (s.FireSword(A, new Vec3(lp.X, lp.Y + .6f, lp.Z), null, null, false)) _shotT = 1f;
                }
            }
        }

        sealed class StuckEscape
        {
            readonly Random _r; Vec3 _p0; float _t, _escT; Vec3 _dir;
            public StuckEscape(int seed) { _r = new Random(seed); }
            public void Fix(Actor A, float dt)
            {
                if (_escT > 0) { _escT -= dt; A.Mv = _dir; A.WantDash = false; return; }
                _t += dt; if (_t < 2) return;
                bool want = A.Mv.LengthSq > .25f; float moved = new Vec3(A.Pos.X - _p0.X, 0, A.Pos.Z - _p0.Z).Length;
                _t = 0; _p0 = A.Pos;
                if (want && moved < .5f) { double a = _r.NextDouble() * Math.PI * 2; _dir = new Vec3((float)Math.Cos(a), A.Fly ? -.4f : 0, (float)Math.Sin(a)).Normalized(); _escT = 1.5f; }
            }
        }

        [Fact]
        public void Temple_raid_trace()
        {
            if (Environment.GetEnvironmentVariable("QY_TEMPLE_TRACE") != "1") return;
            for (int seed = 1; seed <= 4; seed++)
            {
                float next = 0; var sb = new System.Text.StringBuilder();
                var r = RunOne(seed, .7f, s =>
                {
                    if (s.Time < next) return; next = s.Time + 5;
                    var P = s.Player; var W = s.Ward;
                    sb.Append($"t={s.FightT:0} P hp={P.Hp:0}/{P.MaxHp:0} qi={P.Qi:0} ling={P.Ling:0} pos=({P.Pos.X:0},{P.Pos.Y:0},{P.Pos.Z:0}) nodes={(W == null ? -1 : W.NodesLeft)} ward={s.WardOn} lamp={(s.EvilLamp == null ? 0 : s.EvilLamp.Hp):0} |");
                    foreach (var a in s.Actors) if (!a.IsPlayer) sb.Append($" {a.Name}:{a.Hp:0}/{a.MaxHp:0} q{a.Qi:0} fb={a.TmFallback} ({a.Pos.X:0},{a.Pos.Z:0})");
                    sb.AppendLine();
                });
                _out.WriteLine($"seed {seed}: win={r.Win} dead={r.Dead} T={r.T:0}\n" + sb);
            }
        }

        [Fact]
        public void Temple_raid_win_rate()
        {
            if (Environment.GetEnvironmentVariable("QY_TEMPLE") != "1") return;      // 测量用, 普通测试跳过(不设断言)
            // 实测 3%(N=40), 射程翻倍后(含守敌遁法不出拴绳), 待用户决定; 此前记录约 8~11%(N=80)
            int n = int.TryParse(Environment.GetEnvironmentVariable("QY_N"), out var nn) ? nn : 40;
            float sk = float.TryParse(Environment.GetEnvironmentVariable("QY_SKILL"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ss) ? ss : .7f;
            // 调参: QY_TT="PulseHpK=0;StoryTune.TempleMonkSkill=.6" 临时覆盖 TempleTune / StoryTune 的静态字段(只在本进程内)
            var tt = Environment.GetEnvironmentVariable("QY_TT");
            if (!string.IsNullOrEmpty(tt))
                foreach (var kv in tt.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var p = kv.Split('='); var name = p[0].Trim(); var type = typeof(TempleTune);
                    if (name.StartsWith("StoryTune.")) { type = typeof(StoryTune); name = name.Substring(10); }
                    var f = type.GetField(name); if (f == null) throw new Exception("no field " + kv);
                    f.SetValue(null, Convert.ChangeType(p[1].Trim(), f.FieldType, System.Globalization.CultureInfo.InvariantCulture));
                }
            var res = new Result[n];
            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i => res[i] = RunOne(i + 1, sk));
            int w = res.Count(r => r.Win), dead = res.Count(r => r.Dead), esc = res.Count(r => r.Escaped), caught = res.Count(r => r.Caught);
            string line = $"evil_temple(rework) sk={sk} [{tt}]: win {w}/{n} = {100f * w / n:0}%  dead {dead}  escaped {esc}  caught {caught}  avgT {res.Average(r => r.T):0}s  winT {(w > 0 ? res.Where(r => r.Win).Average(r => r.T) : 0):0}s"
                + $"  nodes {res.Average(r => r.Nodes):0.0}  wardBroken {res.Count(r => r.WardBroken)}  lampBroken {res.Count(r => r.LampBroken)}  leftAlive {res.Where(r => !r.Win).DefaultIfEmpty(new Result()).Average(r => r.Alive):0.0}";
            _out.WriteLine(line);
            System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "qy_temple.txt"), DateTime.Now.ToString("HH:mm:ss") + " " + line + "\n");
        }
    }
}
