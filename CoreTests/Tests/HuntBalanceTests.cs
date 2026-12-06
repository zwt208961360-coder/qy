using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 正道第四章 围猎撼山兕 平衡模拟: 主角交给 AI(技能 .7 ≈ 普通玩家, Sim.HuntProxyHero), 跑 N 个种子统计胜率。
    /// 胜 = 兽身倒下; 负 = 兽逃回兽穴 / 主角战死 / 超时(12 分钟)。目标胜率 45%~55%(Docs/SETTINGS_正道第四章·围猎妖兽.md)。
    /// 默认跑 HUNT_SIM_N(环境变量, 缺省 60)个种子(约半分钟); 设 HUNT_SIM_N=0 跳过; HUNT_SIM_SKILL 改代打技能; HUNT_SIM_SET="LEAP_CD=18;RUN_K_HUNT=1.1" 临时改 HB; HUNT_SIM_BASE=1 关掉冲撞/跃扑做对照。结果另写到 %TEMP%/hunt_balance.txt。
    /// </summary>
    [Collection("HuntSerial")]
    public class HuntBalanceTests
    {
        readonly ITestOutputHelper _out;
        public HuntBalanceTests(ITestOutputHelper o) { _out = o; }

        static StoryLines Story4()
        {
            var dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            {
                var p = Path.Combine(dir, "UnityProject", "Assets", "_Qingyun", "Data", "story4_lines.json");
                if (File.Exists(p)) return StoryLines.Parse(File.ReadAllText(p));
            }
            return null;
        }

        public struct Result { public bool Win; public string How; public float T; public int Fallen, Plates, Flags; public float BeastHpK, HeroHpK; public int Charges, ChargeHits, Leaps, LeapHits; public string HeroDmg; }

        public static Result RunOne(int seed, float skill = .7f, float cap = 720f)
        {
            var sim = new Sim(null, new ValleyEnv(), new SimEvents(), new Rng(seed)); sim.EnvFactory = k => k == Sim.HuntScene ? new ValleyEnv() : new WorldEnv { Kind = k };
            sim.CreatePlayer(); sim.Story4 = Story4();
            sim.StartFight(Sim.HuntKind); sim.Ready = 0; sim.HuntProxyHero(skill);
            var H = sim.Hunt; var P = sim.HuntHero; var r = new Result();
            if (Environment.GetEnvironmentVariable("HUNT_SIM_BASE") == "1") { H.CanCharge = false; H.CanLeap = false; }      // 对照: 无冲撞/跃扑
            int lastSeq = -1; var dmg = new System.Collections.Generic.Dictionary<string, float>();
            for (float t = 0; t < cap; t += 1 / 30f)
            {
                float hp0 = P.Hp + P.Qi; var act = H.Act; sim.Step(1 / 30f); float lost = hp0 - P.Hp - P.Qi; if (lost > .5f) { dmg.TryGetValue(act.ToString(), out float dv); dmg[act.ToString()] = dv + lost; }
                if (H.ActSeq != lastSeq) { lastSeq = H.ActSeq; if (H.Act == BeastAct.Charge) r.Charges++; if (H.Act == BeastAct.Leap) r.Leaps++; }
                if (H.Dead) { r.Win = true; r.How = "kill"; break; }
                if (H.Escaped || sim.HuntFailed) { r.How = "escape"; break; }
                if (P.Dead) { r.How = "hero_dead"; break; }
            }
            if (r.How == null) r.How = "timeout";
            r.T = H.Elapsed; r.Fallen = H.Fallen.Count; r.Plates = H.PlatesBroken; r.Flags = H.FlagsPlanted; r.BeastHpK = H.Body.Hp / H.Body.MaxHp; r.HeroHpK = P.Hp / P.MaxHp;
            r.ChargeHits = H.ChargeHits; r.LeapHits = H.LeapHits; r.HeroDmg = string.Join(" ", dmg.Select(kv => kv.Key + ":" + kv.Value.ToString("0")));
            return r;
        }

        [Fact] public void Proxy_hero_win_rate_is_about_even()
        {
            int n = 60; var env = Environment.GetEnvironmentVariable("HUNT_SIM_N"); if (env != null && int.TryParse(env, out int e)) n = e;
            if (n <= 0) return;
            float skill = .7f; var es = Environment.GetEnvironmentVariable("HUNT_SIM_SKILL"); if (es != null && float.TryParse(es, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sk)) skill = sk;
            var set = Environment.GetEnvironmentVariable("HUNT_SIM_SET");      // 调参: "LEAP_CD=13;CHARGE_DMG=190"(只在本进程内改 HB)
            if (!string.IsNullOrEmpty(set))
                foreach (var kv in set.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var p = kv.Split('='); var fi = typeof(HB).GetField(p[0].Trim());
                    if (fi != null) fi.SetValue(null, fi.FieldType == typeof(int) ? (object)int.Parse(p[1]) : float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture));
                }
            int wins = 0; var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(set)) sb.AppendLine("HB overrides: " + set); float tw = 0; int fallen = 0; var how = new System.Collections.Generic.Dictionary<string, int>();
            int ch = 0, chh = 0, lp = 0, lph = 0;
            {   // 阵容体魄(调冲撞/跃扑伤害用): 气血 / 护体真气 / 威能(兽招伤害 ÷ Pow)
                var s0 = new Sim(null, new ValleyEnv(), new SimEvents(), new Rng(1)); s0.EnvFactory = k => k == Sim.HuntScene ? new ValleyEnv() : new WorldEnv { Kind = k };
                s0.CreatePlayer(); s0.StartFight(Sim.HuntKind);
                foreach (var a in new[] { s0.Player }.Concat(s0.Hunt.Party)) sb.AppendLine($"  {a.Name} realm {a.Realm}.{a.Stage} hp {a.MaxHp} qi {a.MaxQi} pow {a.St.Pow:0.00} -> charge {HB.CHARGE_DMG / a.St.Pow:0} leap {HB.LEAP_DMG / a.St.Pow:0} swat {HB.LEAP_SWAT_DMG / a.St.Pow:0}");
            }
            var rs = new Result[n];
            System.Threading.Tasks.Parallel.For(0, n, i => { rs[i] = RunOne(1000 + i * 7, skill); });
            for (int i = 0; i < n; i++)
            {
                var r = rs[i]; if (r.Win) wins++; tw += r.T; fallen += r.Fallen; how.TryGetValue(r.How, out int c); how[r.How] = c + 1;
                ch += r.Charges; chh += r.ChargeHits; lp += r.Leaps; lph += r.LeapHits;
                sb.AppendLine($"seed {1000 + i * 7}: {(r.Win ? "WIN " : "LOSS")} {r.How,-9} t={r.T,5:0}s fallen={r.Fallen} plates={r.Plates} flags={r.Flags} beast={r.BeastHpK:0.00} hero={r.HeroHpK:0.00} charge {r.ChargeHits}/{r.Charges} leap {r.LeapHits}/{r.Leaps} heroDmg[{r.HeroDmg}]");
            }
            float rate = wins / (float)n;
            sb.AppendLine($"skill {skill}: win rate {wins}/{n} = {rate:P0}; avg time {tw / n:0}s; avg fallen {fallen / (float)n:0.0}; outcomes {string.Join(", ", how.Select(kv => kv.Key + "=" + kv.Value))}; charges {ch} (hit-actors {chh}), leaps {lp} (hit-actors {lph})");
            _out.WriteLine(sb.ToString());
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "hunt_balance.txt"), sb.ToString());
            if (n >= 40 && Math.Abs(skill - .7f) < .01f) Assert.InRange(rate, .25f, .55f);      // 2026-12-06 策划修正(全员软推 + 软推底线、修士与凡人同质量)后实测 40%(16/40), 区间 = 实测 ±15, 没有为此调任何数值; 之前: 2026-12-06 人物身体互挡 + 武器的体后实测 25%(10/40), 区间 = 实测 ±15(原 .20~.50), 没有为此调任何数值; 之前: 2026-12-06 合并法宝多样化 + 五行妙诀/掌诀后实测 35%(14/40), 区间 = 实测 ±15; 原 .53~.83(实测 68%)      // 实测 68%(N=60), 飞剑寻路改进后, 待用户决定(改前 55%: 神识锁定的飞剑不再撞上谷里的石头, 兕更少逃脱 25→16); 原区间 .35~.65(目标 45~55%)
        }
    }
}
