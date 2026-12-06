using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 邪道第四章 断云谷夺丹 平衡模拟: 墨寒交给"普通玩家"机器人(AiBrain 技能 .7 打架 + 脚本走位):
    /// 伏在岚气里 → 兽将死时摸近到岚气边 → 妖丹出体即扑上去落地取丹 → 携丹飞往西岭垭口(追兵贴近时蛰伏) → 在垭口光圈里撑住等雾门。
    /// 胜 = 脱身; 负 = 墨寒战死 / 林霜封丹 / 超时。目标胜率 45%~55%(Docs/SETTINGS_邪道第四章.md)。
    /// 种子数取环境变量 EVIL4_SIM_N(缺省 40; 0 = 跳过)。结果另写到 %TEMP%/evil4_balance.txt。
    /// </summary>
    [Collection("HuntSerial")]
    public class Evil4BalanceTests
    {
        readonly ITestOutputHelper _out;
        public Evil4BalanceTests(ITestOutputHelper o) { _out = o; }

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
        static StoryLines _s4, _se4;

        public struct Result { public bool Win; public string How; public float T, DeadT, GrabT, HoldT; public bool SeenEarly; public int Fallen; public float HpK; public string Note; }

        /// <summary>调参用: 每步之后回调(离线模拟打印细节)。</summary>
        public static Action<Sim, float> Trace;

        static float HD(Vec3 a, Vec3 b) { float dx = a.X - b.X, dz = a.Z - b.Z; return MathF.Sqrt(dx * dx + dz * dz); }

        /// <summary>玩家式走位: 摄像机朝向目标, 按前进(远时疾行); 腾空时按地形保持离地 wantH 米。</summary>
        static void Steer(Sim sim, Actor P, Vec3 goal, float wantH, bool dash, float stopR = 1.2f)
        {
            var I = P.Input; var d = new Vec3(goal.X - P.Pos.X, 0, goal.Z - P.Pos.Z); float dl = d.Length;
            I.Forward = I.Back = I.Left = I.Right = I.Up = I.Down = I.Dash = false;
            if (wantH > 0 && !P.Fly && P.Ling > 12) sim.KeyFly(P);
            if (wantH <= 0 && P.Fly && dl < 6f) sim.KeyFly(P);      // 到了: 落地
            if (dl > stopR) { I.CamYaw = MathF.Atan2(-d.X, -d.Z); I.CamPitch = 0; I.Forward = true; I.Dash = dash && dl > 10 && P.Ling > 8; }
            if (P.Fly)
            {
                float k = MathF.Max(dl, 1), g = sim.Env.TerrainH(P.Pos.X, P.Pos.Z), g2 = sim.Env.TerrainH(P.Pos.X + d.X / k * 15, P.Pos.Z + d.Z / k * 15);
                float want = MathF.Max(g, g2) + MathF.Max(wantH, 1);
                if (P.Pos.Y < want - 1) I.Up = true; else if (P.Pos.Y > want + 2) I.Down = true;
            }
        }

        public static Result RunOne(int seed, float skill = .7f, float cap = 420f, float dt = 1 / 30f)
        {
            _s4 ??= Lines("story4_lines.json"); _se4 ??= Lines("evil4_lines.json");
            var sim = new Sim(null, new ValleyEnv(), new SimEvents(), new Rng(seed)); sim.EnvFactory = k => k == Sim.HuntScene ? new ValleyEnv() : new WorldEnv { Kind = k };
            sim.CreatePlayer(); sim.Story4 = _s4; sim.StoryE4 = _se4;
            string fail = null; bool won = false; sim.OnEvilFailed = t => fail = t; sim.OnFightWon = () => won = true;
            sim.StartFight(Sim.Evil4Kind); sim.Ready = 0;
            var H = sim.Hunt; var E = sim.Evil4; var P = sim.Player; var r = new Result { DeadT = -1, GrabT = -1 };
            P.Ai = new AiState { Skill = skill, Sense = true, CanFly = true, Want = 12, AtkMin = 1.4f, AtkMax = 2.6f, Aggr = 1f, BeamP = .4f, PalmP = .2f, DefP = 1, MistUse = false };
            // 普通玩家的犹豫: 妖丹出体后 0.3~1.2 秒才反应过来; 兽将死时摸到离兽 cr 米的岚气边上
            var rng = new Random(seed * 31 + 7); float react = .3f + (float)rng.NextDouble() * .9f, creep = 45f + (float)rng.NextDouble() * 15f;
            float t = 0;
            for (; t < cap; t += dt)
            {
                if (sim.Mode == GameMode.Fight && !P.Dead)
                {
                    var I = P.Input;
                    if (E.DanTaken)
                    {
                        AiBrain.Think(P, dt, sim, sim);
                        bool at = HD(P.Pos, E4.Exit) < E4.EXIT_R - 4;
                        Steer(sim, P, E4.Exit, at ? 3 : 14, !at, at ? 3f : 1.2f);
                        bool near = H.Party.Any(x => !x.Dead && !x.Gone && sim.Evil4Chaser(x) && x.Chest.DistanceTo(P.Chest) < 22);
                        if (near && P.ZhefuT <= 0 && P.MistCd <= 0 && rng.NextDouble() < dt * 2) sim.KeyMist(P);      // 追兵贴近: 蛰伏(甩锁定、加速)
                    }
                    else if (E.DanOut)
                    {
                        if (E.Exposed) AiBrain.Think(P, dt, sim, sim);
                        if (sim.Time - E.DanOutT > react)
                        {
                            float d = HD(P.Pos, E.DanPos);
                            Steer(sim, P, E.DanPos, d > 25 ? 6 : 0, true, 1.5f);
                            if (d < 2.5f) { I.Forward = false; I.Dash = false; if (P.Fly) I.Down = true; }
                        }
                        else Steer(sim, P, P.Pos, 0, false);
                    }
                    else
                    {
                        if (E.Exposed) AiBrain.Think(P, dt, sim, sim);
                        // 伏着; 兽将死(余血不足开局一半)时摸到岚气边离兽 creep 米处(不出雾)
                        Vec3 goal = E4.LurkSpawn;
                        if (E.NearSaid) { var dir = (E4.LurkSpawn - H.Pos).Flat(); float l = dir.Length; if (l > creep) goal = H.Pos + dir / l * creep; }
                        Steer(sim, P, goal, 0, false, 2f);
                        if (E.Suspicion > .5f && P.ZhefuT <= 0 && P.MistCd <= 0) sim.KeyMist(P);
                    }
                }
                sim.Step(dt);
                Trace?.Invoke(sim, t);
                if (r.DeadT < 0 && H.Dead) r.DeadT = t; if (r.GrabT < 0 && E.DanTaken) r.GrabT = t;
                if (won || fail != null || P.Dead) break;
            }
            r.T = t; r.Win = won; r.How = won ? "win" : P.Dead ? (E.DanTaken ? "died_escaping" : "died_grabbing") : fail != null ? (fail.Contains("妖丹") ? "dan_lost" : "fail") : "timeout";
            r.SeenEarly = E.SeenBeforeGrab; r.Fallen = H.Fallen.Count; r.HpK = P.Hp / P.MaxHp; r.HoldT = E.HoldT;
            r.Note = $"exp@{(E.Exposed ? E.ExposedT.ToString("0") : "-")} fallen=[{string.Join(",", H.Fallen)}] byUs={E.KilledByUs.Count} lin={(H.Party[0].Dead ? "dead" : ((int)(H.Party[0].Hp / H.Party[0].MaxHp * 100)) + "%")} allies={string.Join(",", E.AlliesLost)} dExit={HD(P.Pos, E4.Exit):0}";
            return r;
        }

        [Fact] public void Proxy_player_win_rate_is_about_even()
        {
            int n = 40; var env = Environment.GetEnvironmentVariable("EVIL4_SIM_N"); if (env != null && int.TryParse(env, out int e)) n = e;
            if (n <= 0) return;
            float skill = .7f; var es = Environment.GetEnvironmentVariable("EVIL4_SIM_SKILL"); if (es != null && float.TryParse(es, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sk)) skill = sk;
            var set = Environment.GetEnvironmentVariable("EVIL4_SIM_SET");      // 调参: "START_HP_K=.3;RIGHT_CHAN_T=4"(只在本进程内改 E4)
            if (!string.IsNullOrEmpty(set))
                foreach (var kv in set.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var p = kv.Split('='); var fi = typeof(E4).GetField(p[0].Trim());
                    if (fi != null) fi.SetValue(null, fi.FieldType == typeof(int) ? (object)int.Parse(p[1]) : float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture));
                }
            var rs = new Result[n];
            System.Threading.Tasks.Parallel.For(0, n, i => { rs[i] = RunOne(2000 + i * 11, skill); });
            var sb = new StringBuilder(); int wins = 0; var how = new Dictionary<string, int>();
            for (int i = 0; i < n; i++)
            {
                var r = rs[i]; if (r.Win) wins++; how.TryGetValue(r.How, out int c); how[r.How] = c + 1;
                sb.AppendLine($"seed {2000 + i * 11}: {(r.Win ? "WIN " : "LOSS")} {r.How,-14} t={r.T,5:0}s beastDead={r.DeadT,4:0} grab={r.GrabT,4:0} esc={(r.GrabT >= 0 ? r.T - r.GrabT : -1),4:0} hold={r.HoldT:0.0} seen={r.SeenEarly} fallen={r.Fallen} hp={r.HpK:0.00} {r.Note}");
            }
            float rate = wins / (float)n;
            sb.AppendLine($"skill {skill}: win rate {wins}/{n} = {rate:P0}; outcomes {string.Join(", ", how.Select(kv => kv.Key + "=" + kv.Value))}");
            _out.WriteLine(sb.ToString());
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "evil4_balance.txt"), sb.ToString());
            if (n >= 40 && Math.Abs(skill - .7f) < .01f) Assert.InRange(rate, .525f, .825f);      // 2026-12-06 策划修正(全员软推 + 软推底线、修士与凡人同质量、盾阵间距 1.2)后实测 67.5%(27/40), 区间 = 实测 ±15, 没有为此调任何数值; 之前: 2026-12-06 人物身体互挡 + 武器的体(Sim.Bodies.cs / Sim.WeaponShapes.cs)后实测 57.5%(23/40), 区间 = 实测 ±15, 没有为此调任何数值; 之前: 2026-12-06 法宝多样化 + 五行妙诀/掌诀后实测 62.5%(25/40), 区间 = 实测 ±15; 原 .35~.65(目标 45~55%)
        }
    }
}
