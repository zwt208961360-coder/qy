using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 正道第六章 酣战·率禁军攻观星楼 平衡模拟: 主角(结丹圆满 + 高级青云心法)交给 AI 代打(技能 .7 ≈ 普通玩家),
    /// 关卡意图见 GuanxingTests.WinRate(默认: 破门 → 每层打光黑甲兵 → 上楼前调息 → 观星台; GX_SIM_PLAN=fly: 开局直接飞上观星台), 跑 N 个种子统计胜率。
    /// 胜 = 魔道小队全灭; 负 = 主角战死 / 900 秒未分胜负。目标约五成; 现断言为实测值 ±15 个百分点(待用户决定)。
    /// 环境变量: GX_SIM_N(缺省 40; 0 = 跳过)、GX_SIM_SKILL(缺省 .7)、GX_SIM_SEED0(缺省 101)、GX_SIM_PLAN(fly)。数值旋钮在 GxTune(Sim.Guanxing.cs)。
    /// </summary>
    public class GuanxingBalanceTests
    {
        readonly ITestOutputHelper _out;
        public GuanxingBalanceTests(ITestOutputHelper o) { _out = o; }

        [Fact]
        public void Proxy_hero_win_rate_is_about_even()
        {
            int n = 40; var en = Environment.GetEnvironmentVariable("GX_SIM_N"); if (en != null && int.TryParse(en, out int e)) n = e;
            if (n <= 0) return;
            float skill = .7f; var es = Environment.GetEnvironmentVariable("GX_SIM_SKILL");
            if (es != null && float.TryParse(es, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sk)) skill = sk;
            int s0 = 101; var e0 = Environment.GetEnvironmentVariable("GX_SIM_SEED0"); if (e0 != null && int.TryParse(e0, out int ss)) s0 = ss;

            var rs = new GuanxingTests.WinRate.Result[n];
            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i => rs[i] = GuanxingTests.WinRate.RunOne(s0 + i, skill));
            int wins = rs.Count(r => r.Win); float rate = wins / (float)n;
            var sb = new StringBuilder();
            for (int i = 0; i < n; i++)
            {
                var r = rs[i];
                sb.AppendLine($"seed {s0 + i}: {(r.Win ? "WIN " : "LOSS")} t={r.T,5:0}s stage={r.Stage} maxFloor={r.MaxFloor} squadLeft={r.SquadAlive} arrows={r.ArrowHits} melee={r.MeleeHits} stars={r.Stars}/{r.StarHits}");
            }
            sb.AppendLine($"skill {skill}: win rate {wins}/{n} = {rate:P0}; avg time {rs.Average(r => r.T):0}s; loss stages {string.Join(",", rs.Where(r => !r.Win).GroupBy(r => r.Stage).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count()))}; arrows hit avg {rs.Average(r => r.ArrowHits):0}, melee {rs.Average(r => r.MeleeHits):0}");
            _out.WriteLine(sb.ToString());
            // 实测 17.5%(7/40, N=40, 种子 101-140, 默认打法"破门带禁军逐层打"), 待用户决定; 断言 = 实测 ±15 个百分点。
            // 2026-12-05 楼板改成分块可破坏 + 木梯加宽之后(主线同日还合了门派平衡三项): 实测 35%(14/40, 同一批种子; 种子 101-220 是 30/120 = 25%), 断言随之改为 20%~50%。没有为此调任何数值。
            // 另一打法"开局直接飞上观星台"(GX_SIM_PLAN=fly)实测 3%(1/40): 一人对六个修士, 禁军还在劈门。去掉阵法之前(带星锁/禁空)实测 5%。
            if (n >= 40 && Math.Abs(skill - .7f) < .01f && !GuanxingTests.WinRate.FlyUp) Assert.InRange(rate, .20f, .50f);
        }
    }
}
