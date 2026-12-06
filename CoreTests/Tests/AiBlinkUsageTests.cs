using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 正道 AI 遁术用量统计(2026-12-06 策划: 「正道弟子老是乱用遁术, 皇城城内正道也总是用遁术浪费法力, 接战时法力很少」)。
    /// 只量不断言, QY_BLINKSTAT=1 才跑: 皇城两局(代打同 Evil5BalanceTests) + 一局墨寒不死看全程 / 驰援一局 / 云海 3v3 两局(青云×3 对雾都×3、青云×3 对风雨楼×3; 心灯庙没有遁术)。
    /// 每个正道 AI 修士: 各用途遁术次数(AiState.BlinkN) / 起手法力 / 合剑途中耗的法力 / 遁行(Shift 遁)耗的法力 / 接战(第一次有够得着的敌方修士进 EngR 米)时剩的法力。
    /// 结果另写到 %TEMP%/ai_blink_usage.txt。
    /// </summary>
    public class AiBlinkUsageTests
    {
        readonly ITestOutputHelper _out;
        public AiBlinkUsageTests(ITestOutputHelper o) { _out = o; }

        const float EngR = 25f;
        static readonly string[] SrcName = { "来剑", "林霜追", "闪避重招", "截击", "扑枯竭", "收割", "躲幽冥刺", "扑幽冥刺" };

        sealed class One { public float Drain, Dash, EngLing = -1, EngT = -1, Ling0 = -1, PrevLing; public int PreN, PrevN, PrevBlock, PrevFly; public bool Engaged; }
        sealed class Probe
        {
            public readonly Dictionary<Actor, One> M = new Dictionary<Actor, One>();
            public float T; public Actor Skip1, Skip2; public int LastTot; public readonly int[] ByPhase = new int[4];
            public Func<Actor, Actor, bool> Walled = (a, b) => false; public Func<int> Phase; public Func<Actor, int> Flying;
            /// <summary>接战前法力的净减少按去向分(同 SectRoomBalanceTests 的法力去向: 按这一帧发生了什么归类)。</summary>
            public readonly Dictionary<string, float> PreBy = new Dictionary<string, float>();
            public void Step(IList<Actor> all, float dt)
            {
                T += dt;
                if (Phase != null) { int tot = 0; foreach (var a in M.Keys) tot += a.Ai.BlinkN.Sum(); ByPhase[Math.Clamp(Phase(), 0, 3)] += tot - LastTot; LastTot = tot; }
                for (int i = 0; i < all.Count; i++)
                {
                    var A = all[i]; if (A == Skip1 || A == Skip2 || !Righteous(A) || A.Dead || A.Gone) continue;
                    if (!M.TryGetValue(A, out var o)) M[A] = o = new One();
                    if (A.MergeT > 0) o.Drain += Sim.MergeDrain * A.MergeK * dt;
                    if (A.Dashing) o.Dash += 5 * dt;
                    int bn = A.Ai.BlinkN.Sum(), fly = Flying != null ? Flying(A) : 0;
                    if (!o.Engaged && o.Ling0 >= 0)
                    {
                        float dl = o.PrevLing - A.Ling;
                        if (dl > 1e-3f)
                        {
                            string why = A.MergeT > 0 || bn > o.PrevN ? "遁术" : A.Dashing ? "遁行" : A.NBlock > o.PrevBlock ? "挡招" : fly > o.PrevFly ? "出手" : A.CtlW != null ? "御剑" : A.QiConv > .1f ? "转真气" : "神识/其他";
                            PreBy[why] = (PreBy.TryGetValue(why, out var v) ? v : 0) + dl;
                        }
                    }
                    if (o.Ling0 < 0) o.Ling0 = A.Ling / A.MaxLing;
                    o.PrevLing = A.Ling; o.PrevN = bn; o.PrevBlock = A.NBlock; o.PrevFly = fly;
                    if (o.Engaged) continue;
                    for (int j = 0; j < all.Count; j++)
                    {
                        var B = all[j]; if (B.Team == A.Team || B.Dead || B.Gone || B.Phantom || B.Realm <= 0 || Sim.IsMortalSoldier(B)) continue;
                        if (B.Chest.DistanceSq(A.Chest) > EngR * EngR || Walled(A, B)) continue;
                        o.Engaged = true; o.EngLing = A.Ling / A.MaxLing; o.EngT = T; o.PreN = A.Ai.BlinkN.Sum(); break;
                    }
                }
            }
            public string Report(string title)
            {
                var sb = new StringBuilder(); var L = M.Keys.ToList(); int n = L.Count; if (n == 0) return title + ": 无正道 AI 修士\n";
                var by = new int[AiBrain.BkN]; foreach (var a in L) for (int k = 0; k < by.Length; k++) by[k] += a.Ai.BlinkN[k];
                int tot = by.Sum(); float start = L.Sum(a => a.Ai.BlinkLing), drain = M.Values.Sum(o => o.Drain), dash = M.Values.Sum(o => o.Dash);
                var eng = M.Values.Where(o => o.Engaged).ToList(); var el = eng.Select(o => o.EngLing).OrderBy(x => x).ToList();
                sb.AppendLine($"## {title}  时长 {T:0}s  正道 AI 修士 {n} 人");
                sb.AppendLine($"- 遁术 {tot} 次(人均 {tot / (float)n:0.0}, 人均每分钟 {tot / (float)n / MathF.Max(1, T / 60):0.00}): " + string.Join(" ", Enumerable.Range(0, by.Length).Where(k => by[k] > 0).Select(k => $"{SrcName[k]}{by[k]}")));
                sb.AppendLine($"- 遁术法力: 起手 {start:0} + 合剑途中 {drain:0} = {start + drain:0}(人均 {(start + drain) / n:0}); 遁行(Shift 遁)另耗 {dash:0}(人均 {dash / n:0})");
                if (Phase != null) sb.AppendLine($"- 分阶段遁术次数: 破阵(罩在) {ByPhase[0]} / 破门 {ByPhase[1]} / 门破后城内 {ByPhase[2]}");
                if (eng.Count > 0)
                    sb.AppendLine($"- 接战 {eng.Count}/{n} 人: 接战时法力 平均 {el.Average():P0} 中位 {el[el.Count / 2]:P0} 低于五成 {el.Count(x => x < .5f)} 人(出场时平均 {eng.Average(o => o.Ling0):P0}); 接战前已遁 {eng.Sum(o => o.PreN)} 次; 平均接战时刻 {eng.Average(o => o.EngT):0}s");
                float pt = PreBy.Values.Sum();
                if (pt > 0) sb.AppendLine($"- 接战前法力净减少 {pt:0}(人均 {pt / n:0}) 去向: " + string.Join(" ", PreBy.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key}{kv.Value / pt:P0}")));
                return sb.ToString();
            }
        }

        static bool Righteous(Actor A) => A.Ai != null && !A.IsPlayer && !A.Evil && A.Realm > 0 && !Sim.IsMortalSoldier(A) && A.Loadout != null && A.Loadout.Blink;

        [Fact]
        public void Measure_righteous_blink_usage()
        {
            if (Environment.GetEnvironmentVariable("QY_BLINKSTAT") != "1") return;
            var jobs = new List<(string name, Func<Probe> run)>
            {
                ("皇城 seed 5000", () => E5(5000, false)), ("皇城 seed 5013", () => E5(5013, false)), ("皇城 seed 5000 墨寒不死(看全程)", () => E5(5000, true)),
                ("驰援 seed 3000", () => { var p = new Probe(); RescueBalanceTests.RunOne(3000, .7f, (sim, dt) => { p.Flying ??= a => Fly(sim, a); p.Skip1 = sim.Player; p.Skip2 = sim.RescueHero; p.Step(sim.Actors, dt); }); return p; }),
                ("云海 3v3 青云×3 对 雾都×3", () => Room(new[] { "qingyun", "qingyun", "qingyun" }, new[] { "wudu", "wudu", "wudu" })),
                ("云海 3v3 青云×3 对 风雨楼×3", () => Room(new[] { "qingyun", "qingyun", "qingyun" }, new[] { "fengyu", "fengyu", "fengyu" })),
            };
            var outs = new string[jobs.Count];
            Parallel.For(0, jobs.Count, i => { outs[i] = jobs[i].run().Report(jobs[i].name); });
            var txt = string.Join("\n", outs);
            _out.WriteLine(txt); File.WriteAllText(Path.Combine(Path.GetTempPath(), "ai_blink_usage.txt"), txt);
        }

        static Probe E5(int seed, bool god)
        {
            var p = new Probe();
            var r = Evil5BalanceTests.RunOne(seed, .7f, onStep: (sim, dt) =>
            {
                p.Skip1 = sim.Player; if (god) sim.T.God = true;
                p.Phase = () => sim.Evil5?.Phase ?? 0; p.Flying ??= a => Fly(sim, a);
                p.Walled = (a, b) => sim.Evil5 != null && sim.Evil5.DomeOn && CityPlan.InDome(a.Pos) != CityPlan.InDome(b.Pos);
                p.Step(sim.Actors, dt);
            });
            return p;
        }

        static int Fly(Sim sim, Actor a) { int n = 0; foreach (var w in sim.Weapons) if (w.Owner == a && w.State == WState.Fly) n++; return n; }

        static Probe Room(string[] a, string[] b)
        {
            var p = new Probe();
            SectRoomBalanceTests.Fight(a, b, "cloud", Tuning.R_JIDI, 2, 1101, onStep: F => p.Step(F, 1f / 30));
            return p;
        }
    }
}
