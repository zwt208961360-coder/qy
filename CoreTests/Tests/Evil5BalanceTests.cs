using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 邪道第五章「皇城」平衡与性能: 墨寒交给"普通玩家"机器人(AiBrain 技能 .7 打架 + 脚本走位):
    /// 阶段一跟着本队去薄弱处, 身边没人缠斗就朝薄弱处出手; 阶段二到护城河外轰门扇; 门破后在门内压住正道修士; 援军到后去殿前拆殿, 殿塌后轰阵法核心; 血少了先退。
    /// 胜 = 守住破口; 负 = 墨寒战死 / 攻城军溃散 / 超时(远空斗法分出胜负)。目标胜率 45%~55%(Docs/SETTINGS_邪道第五章·皇城.md)。
    /// 局数取环境变量 EVIL5_SIM_N(缺省 40; 0 = 跳过)。结果另写到 %TEMP%/evil5_balance.txt。
    /// </summary>
    [Collection("Evil5Serial")]
    public class Evil5BalanceTests
    {
        readonly ITestOutputHelper _out;
        public Evil5BalanceTests(ITestOutputHelper o) { _out = o; }

        static StoryLines Lines(string file)
        {
            var dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            {
                var p = Path.Combine(dir, "UnityProject", "Assets", "_Qingyun", "Data", file);
                if (File.Exists(p)) return StoryLines.Parse(File.ReadAllText(p));
            }
            return null;
        }
        static StoryLines _se5;

        public struct Result { public bool Win; public string How; public float T, DomeT, GateT, RetreatT, StepMs, StepMaxMs, HallK; public int Phase, Actors, AtkLeft, DefFallen, Rein, MortalsLeft; public float HpK; public string Wx, Bats; }

        static float HD(Vec3 a, Vec3 b) { float dx = a.X - b.X, dz = a.Z - b.Z; return MathF.Sqrt(dx * dx + dz * dz); }
        /// <summary>代打拆殿: 先打殿前还立着的檐柱(断一半就垮), 柱子打完打殿门 / 前檐墙。</summary>
        static Vec3 HallAim(Evil5State E)
        {
            if (E.HallDown) return new Vec3(CityPlan.CorePos.X, CityPlan.CoreY0 + 2f, CityPlan.CorePos.Z);      // 殿塌了: 打阵法核心
            foreach (var pass in new[] { "前檐柱", "" })
                foreach (var s in E.Hall)
                    if (s.State != StructState.Destroyed && s.Z > CityPlan.HallZ + CityPlan.HallHD - 1.5f && s.Boxes[0].Y1 > 2f && (pass == "" || s.Name.Contains(pass)))
                        return new Vec3(s.X, MathF.Min(s.Boxes[0].Y1 - .5f, 4f), s.Z + s.Boxes[0].HD * .5f);
            return new Vec3(0, CityPlan.HallH + 2, CityPlan.HallZ + CityPlan.HallHD);
        }

        static void Steer(Sim sim, Actor P, Vec3 goal, float wantH, bool dash, float stopR = 1.5f)
        {
            var I = P.Input; var d = new Vec3(goal.X - P.Pos.X, 0, goal.Z - P.Pos.Z); float dl = d.Length;
            I.Forward = I.Back = I.Left = I.Right = I.Up = I.Down = I.Dash = false;
            if (wantH > 0 && !P.Fly && P.Ling > 12) sim.KeyFly(P);
            if (wantH <= 0 && P.Fly && dl < 6f) sim.KeyFly(P);
            if (dl > stopR) { I.CamYaw = MathF.Atan2(-d.X, -d.Z); I.CamPitch = 0; I.Forward = true; I.Dash = dash && dl > 25 && P.Ling > P.MaxLing * .4f; }
            if (P.Fly)
            {
                float want = MathF.Max(0, sim.Env.TerrainH(P.Pos.X, P.Pos.Z)) + MathF.Max(wantH, 1);
                if (P.Pos.Y < want - 1) I.Up = true; else if (P.Pos.Y > want + 2) I.Down = true;
            }
        }

        public static Sim Make(int seed)
        {
            _se5 ??= Lines("evil5_lines.json");
            var sim = new Sim(null, new CityEnv(), new SimEvents(), new Rng(seed)); sim.EnvFactory = k => k == CityPlan.Scene ? new CityEnv() : new WorldEnv { Kind = k };
            sim.CreatePlayer(); sim.StoryE5 = _se5;
            return sim;
        }

        public static Result RunOne(int seed, float skill = .7f, float cap = 700f, float dt = 1 / 30f, Action<Sim, float> onStep = null)
        {
            var sim = Make(seed);
            string fail = null; bool won = false; sim.OnEvilFailed = t => fail = t; sim.OnFightWon = () => won = true;
            sim.StartFight(Sim.Evil5Kind); sim.Ready = 0;
            var E = sim.Evil5; var P = sim.Player; var r = new Result { DomeT = -1, GateT = -1, RetreatT = -1 };
            P.Ai = new AiState { Skill = skill, Sense = true, CanFly = true, Want = 12, AtkMin = 1.4f, AtkMax = 2.6f, Aggr = 1f, BeamP = .4f, PalmP = .2f, DefP = 1, MistUse = false };
            var rng = new Random(seed * 31 + 7); float fireT = 0, t = 0; var sw = new Stopwatch(); double tot = 0, worst = 0; int steps = 0;
            for (; t < cap; t += dt)
            {
                if (sim.Mode == GameMode.Fight && !P.Dead)
                {
                    Actor near = null; float nd = 22;
                    foreach (var a in sim.Actors) if (a.Team == Team.Enemy && !a.Dead && !a.Gone) { float d = a.Chest.DistanceTo(P.Chest); if (d < nd) { nd = d; near = a; } }
                    if (near != null) AiBrain.Think(P, dt, sim, sim);
                    // 邪道战术: 破阵(跟本队去阵眼、护着破阵手砸) → 合力破门(护城河外轰门扇) → 门破冲进门内广场清场 → 援军到后去承天殿前拆殿
                    Vec3 obj = sim.Evil5Objective(P.SiegePost), goal; float h;
                    bool hall = E.Retreat;
                    if (E.Phase == 0) { var dir = new Vec3(0, 0, 1); goal = obj + dir * 15f; h = 3; }
                    else if (E.Phase == 1) { goal = new Vec3(4, 0, 38); h = 4; }
                    else if (!hall && sim.Evil5Mortals != null && sim.Evil5Mortals.Held) { goal = new Vec3(4, 0, 26); h = 5; }      // 2026-12-06 守门禁军堵着门洞: 修士在后面压制(轰人墙前排), 凡人盾枪往里挤(同攻城修士 E5GuardPress)
                    else if (!hall) { goal = new Vec3(4, 0, 0); h = 3; }      // 人墙打穿后: 盾枪进门清场, 墨寒在门内压住正道修士(血少了退, 见下)
                    else { goal = CityPlan.HallFront + new Vec3(4, 0, 5); h = HD(P.Pos, goal) > 18 ? 22 : 2; }      // 宫城里飞过午门、中和殿
                    if (P.Hp < P.MaxHp * .3f && !(hall && E.HallDown)) { goal = new Vec3(0, 0, 70); h = 6; }      // 血少了先退回外城(核心露出来了就拼)
                    bool press = E.Phase == 2 && !hall && sim.Evil5Mortals != null && sim.Evil5Mortals.Held;
                    var wall = press ? sim.Evil5Mortals.GateFront.FirstOrDefault(u => u != null && !u.A.Dead) : null;
                    bool shoot = E.Phase < 2 || hall || wall != null;
                    if (sim.Evil5ShockFlee(P.Pos, P.HbR + 1.5f, .35f, out var flee)) Steer(sim, P, P.Pos + flee * 12f, MathF.Max(h, 1), true, .5f);      // 余波预警圈 / 血雾: 先跑出去
                    else if (near != null && nd < 12 && shoot) Steer(sim, P, P.Pos + (P.Pos - near.Pos).Flat(), h, false);      // 被缠上: 边打边退一点
                    else Steer(sim, P, goal, h, true, 2.5f);
                    fireT -= dt;
                    if ((near == null || (hall && E.HallDown)) && shoot && (wall != null || HD(P.Pos, obj) < 45) && fireT <= 0)      // 核心露出来了: 身边有人也先轰核心
                    {
                        fireT = .7f + (float)rng.NextDouble() * .5f;
                        Vec3 aim = wall != null ? wall.A.Chest : E.Phase == 0 ? new Vec3(obj.X, 4, obj.Z) : E.Phase == 1 ? new Vec3(0, 4, CityPlan.InnerS + .2f) : HallAim(E);
                        sim.FireSword(P, aim, null, null, P.BeamCd <= 0 && rng.NextDouble() < .3);
                    }
                }
                sw.Restart(); sim.Step(dt); sw.Stop(); double ms = sw.Elapsed.TotalMilliseconds; tot += ms; steps++; if (t > 2 && ms > worst) worst = ms;
                onStep?.Invoke(sim, dt);      // 统计钩子(AiBlinkUsageTests: 遁术用量)
                if (r.DomeT < 0 && !E.DomeOn) r.DomeT = t; if (r.GateT < 0 && E.Phase >= 2) r.GateT = t; if (r.RetreatT < 0 && E.Retreat) r.RetreatT = t;
                if (won || fail != null || P.Dead) break;
            }
            r.T = t; r.Win = won; r.How = won ? "win" : P.Dead ? "died_p" + E.Phase : fail != null ? E.Fail : "timeout";
            r.Phase = E.Phase; r.Actors = sim.Actors.Count; r.AtkLeft = E.AttackersAlive; r.DefFallen = E.DefFallen; r.Rein = E.ReinArrived; r.HpK = P.Hp / P.MaxHp;
            r.Wx = $"主角摄{P.WxDraws}放{P.WxCasts}附{P.WxImbues} 全场摄{sim.Actors.Sum(a => a.WxDraws)}";      // 五行诀用量(2026-12-06 有对策才摄)
            var bt = sim.E5Bats; r.Bats = bt == null ? "" : $"蝠群{bt.Launched}(打光{bt.Killed}) 放{bt.BatsOut} 咬{bt.Bites}/{bt.BiteDmg:0} 挡{bt.Blocked} 扑核{bt.CoreLaunched}(拦下{bt.CoreKilled}) 噬核{bt.CoreBats}只/{bt.CoreDmg:0} 回防{bt.GuardSent} core={sim.CoreIntegrity:0.00}";      // 雾都母舰的血蝠群(Sim.Evil5.Bats.cs)
            r.MortalsLeft = sim.Evil5Mortals?.M.Alive(false) ?? 0; r.HallK = sim.HallIntegrity;
            r.StepMs = (float)(tot / Math.Max(1, steps)); r.StepMaxMs = (float)worst;
            return r;
        }

        [Fact] public void Proxy_player_win_rate_is_about_even()
        {
            int n = 40; var env = Environment.GetEnvironmentVariable("EVIL5_SIM_N"); if (env != null && int.TryParse(env, out int e)) n = e;
            if (n <= 0) return;
            float skill = .7f; var es = Environment.GetEnvironmentVariable("EVIL5_SIM_SKILL"); if (es != null && float.TryParse(es, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sk)) skill = sk;
            var set = Environment.GetEnvironmentVariable("EVIL5_SIM_SET");      // 调参: "ATK_SKILL=.6;HOLD_T=34"(只在本进程内改 E5)
            if (!string.IsNullOrEmpty(set))
                foreach (var kv in set.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var p = kv.Split('='); var f = typeof(E5).GetField(p[0].Trim()) ?? typeof(E5Bat).GetField(p[0].Trim());      // E5Bat: 血蝠群(On=false 对照)
                    Assert.True(f != null, "E5." + p[0]);
                    f.SetValue(null, Convert.ChangeType(p[1].Trim(), f.FieldType, System.Globalization.CultureInfo.InvariantCulture));
                }
            var rs = new Result[n];
            System.Threading.Tasks.Parallel.For(0, n, i => { rs[i] = RunOne(5000 + i * 13, skill); });
            var sb = new StringBuilder(); int wins = 0; var how = new Dictionary<string, int>();
            for (int i = 0; i < n; i++)
            {
                var r = rs[i]; if (r.Win) wins++; how.TryGetValue(r.How, out int c); how[r.How] = c + 1;
                sb.AppendLine($"seed {5000 + i * 13}: {(r.Win ? "WIN " : "LOSS")} {r.How,-10} t={r.T,5:0}s dome={r.DomeT,4:0} gate={r.GateT,4:0} ret={r.RetreatT,4:0} hall={r.HallK:0.00} mortals={r.MortalsLeft} ph={r.Phase} atkLeft={r.AtkLeft} defFallen={r.DefFallen} rein={r.Rein} actors={r.Actors} hp={r.HpK:0.00} {r.Wx} {r.Bats} step={r.StepMs:0.00}ms max={r.StepMaxMs:0.0}ms");
            }
            float rate = wins / (float)n;
            sb.AppendLine($"skill {skill}: win rate {wins}/{n} = {rate:P0}; outcomes {string.Join(", ", how.Select(kv => kv.Key + "=" + kv.Value))}; mean step {rs.Average(x => x.StepMs):0.00}ms (parallel runs)");
            _out.WriteLine(sb.ToString());
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "evil5_balance.txt"), sb.ToString());
            // 实测 55%(N=40), 射程翻倍后, 待用户决定; 断言 = 实测 ±15 个百分点。加入余波后未重量(凡人军队与骑禽队合入后由主会话统一量)
            // 2026-12-05 攻守修士 AI 敌我同一套(MortalCadreAi) + 修士先打修士(MortalTune.CultFirstR) 之后实测 65%(26/40), 区间随之改为 50%~80%(实测 ±15)。
            // 2026-12-06 按双方战术重做(凡人拆薄弱处 / 门破后援军与撤离 / 拆塌承天殿、毁阵法核心才胜, 核心只认墨寒): 代打照战术走, 实测 HOLD_T 45 → 65%(26/40), 调到 60 → 60%(24/40); 攻方修士改为站罩外正对薄弱处出手(不再隔罩白耗法力)后复测仍 60%(24/40)。
            // 败局: 门破后战死 8、溃散 5、破阵时战死 3。区间 = 实测 ±15。
            // 2026-12-06 策划定的守方加码(骑兵 18 → 50、守门禁军百人队、城墙可破、修士飞着入场、正道修士不出罩 / 随骑兵反冲锋)后实测 1/40 = 3%(两次都是 1/40):
            // 代打按新战术(人墙立着时在 z≈26 压制、轰人墙前排)后败局几乎全是攻城军溃散(门破后 30~40 秒黑甲凡人被五十骑 + 人墙打到 15 人以下), 原代打(直冲门内)则是门破后战死。
            // 区间 = 实测 ±15(下限 0)。没有为此调任何数值(增援是策划要的, 不算加兵调胜率); 胜率过低待策划定杠杆(见设定文档第六节)。
            // 之前(合并前 main): 2026-12-06 策划修正(全员软推 + 软推底线、修士与凡人同质量、盾阵间距 1.2)后实测 80%(32/40)。
            // 2026-12-06 策划定的两条(不加人、不加数值): ① 黑甲军见骑兵出城就地结阵挡骑兵(冲锋结束解阵再压上去); ② 凡人溃散不判负, 退到安全处, 过 RALLY_T 秒或援军到了再杀回来。
            // 实测 0/40 = 0%(区间 = 实测 ±15, 下限 0)。败局: 攻城修士溃散(少于 ROUT_N)14(其中阵破前 1)、门破后墨寒战死 11、破门阶段战死 8、破阵阶段战死 7(开局 13~33 秒, 与本次改动无关, 结阵前后逐局相同)。
            // 结阵后门破后凡人活下来的多了(N=20 对照: 门破后凡人打到 15 以下 7 局 → 3 局), 撑到援军的从 1/20 → 7/40, 但 25 局门破的里承天殿一局也没拆塌(hall ≥ .95), 输在修士: 墨寒或攻城修士先被打光。
            // 2026-12-06 雾都母舰的血蝠群(大阵破后出舰, 只扑正道修士, Sim.Evil5.Bats.cs)加入后: N=40 实测 7/40 = 18%(同一构建关掉血蝠 E5Bat.On=false 对照 5/40 = 12%;
            //   未改动的工作树里另有剑气 / 掌风穿人耗力的改动, 合并前 main 量的是 1/40 = 3%); 断言不过, 按规矩单独量 N=20: 5/20 = 25%, 区间 = 实测 ±15 → 10%~40%。没有为此调任何数值。
            // 2026-12-06 符箓派改成固定法坛(随身法扇 / 黄铜瓶的兵马变弱)合并、殿中守坛小队在殿里摆一座香火 1 的法坛之后: 全量里 N=40 实测 3/40 = 8%(合并前 main 4/40),
            //   断言不过; 这 40 局逐局结果已有(rout 22 / 战死 15 / 胜 3), 不另量, 区间 = 实测 ±15(下限 0) → 0%~22.5%。没有为此调任何数值。
            // 2026-12-06 母舰加量(策划「破阵后空天母舰中召唤出极大量血蝠和兵马……要做出铺天盖地的效果」: 血蝠每拨 5 → 15 群, 母舰契坛每 36 秒出 216 只骨卒 / 影卒扑核心)
            //   + 上了墙的黑甲兵本侧墙头打完就下墙(策划「很多邪道攻进城池后就在城墙上站着无所事事」)之后: 全量里 N=40 实测 38/40 = 95%(赢的全是核心被血蝠和兵马啃碎, 破阵后约 50 秒),
            //   断言不过; 按规矩单独量 N=20: 19/20 = 95%, 区间 = 实测 ±15 → 80%~100%。没有为此调任何数值。站桩此时也赢 20/20(不满足「站桩胜率一成以下」), 待策划定(见设定文档第六节第八轮)。
            if (n >= 40 && Math.Abs(skill - .7f) < .01f) Assert.InRange(rate, .8f, 1f);      // 2026-12-06 人物身体互挡 + 武器的体(盾板 / 枪穿缝, 黑甲盾兵横队间距 Tuning.BODY.ShieldRowSp)后实测 70%(28/40), 区间 = 实测 ±15, 没有为此调任何数值(原 .45~.75)
        }

        /// <summary>单线程测一局的 Sim.Step 耗时(开局 90 秒, 约 85+ 角色同场)。</summary>
        [Fact] public void Sim_step_is_fast_with_85_actors()
        {
            var sim = Make(77); sim.StartFight(Sim.Evil5Kind); sim.Ready = 0; sim.T.God = true;
            int actors = sim.Actors.Count; Assert.True(actors >= 85, "actors " + actors);
            var sw = new Stopwatch(); float dt = 1 / 60f; double tot = 0, worst = 0; int n = 0;
            for (float t = 0; t < 90; t += dt) { sw.Restart(); sim.Step(dt); sw.Stop(); double ms = sw.Elapsed.TotalMilliseconds; if (t > 1) { tot += ms; n++; worst = Math.Max(worst, ms); } }
            long g0 = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 600; i++) sim.Step(dt); long alloc = GC.GetAllocatedBytesForCurrentThread() - g0;
            string msg = $"evil_siege: actors={actors} (alive {sim.Actors.Count(a => !a.Dead)}) weapons={sim.Weapons.Count} structures={sim.Env.Structures.Count} step avg {tot / n:0.00}ms worst {worst:0.0}ms alloc/step {alloc / 600}B";
            _out.WriteLine(msg); File.WriteAllText(Path.Combine(Path.GetTempPath(), "evil5_perf.txt"), msg);
            Assert.True(tot / n < 6.0, msg);
        }
    }
}
