using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Qingyun.Core;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 试剑塔胜率测量(无头, 主角交给 AI 替身, 技巧默认 .7 = 普通玩家)。平时跳过; 设环境变量才跑:
    ///   QY_TOWER_SIM=1            开启
    ///   QY_TOWER_FLOORS=1,2,12    只跑这些层(默认 1..12)
    ///   QY_TOWER_SECTS=wudu       只跑这些门派(默认四派)
    ///   QY_TOWER_N=24             每层每门派局数(默认 24)
    ///   QY_TOWER_SKILL=.7         替身技巧
    ///   QY_TOWER_SET=Skill.3=.5;FoeGf.6=1;SectSkill.3=0,0,.1,0;Floor10.Limit=120   临时改 TowerTune(数组用 .层号)或层定义(FloorN.字段)
    ///   QY_TOWER_OUT=path         结果另写到文件
    /// 例: QY_TOWER_SIM=1 dotnet test --filter TowerBalanceTests
    /// 胜 = TowerCleared(存活/护法层撑满时限也算); 败 = 主角战死 / 塔层失败 / 单局超时(Defeat 层 240 秒)。
    /// </summary>
    public class TowerBalanceTests
    {
        readonly ITestOutputHelper _out;
        public TowerBalanceTests(ITestOutputHelper o) { _out = o; }

        public enum Outcome { Win, Dead, Fail, Timeout }

        /// <summary>跑一局: 返回结果与用时。</summary>
        public static (Outcome res, float t) RunFloor(int floor, string sect, int seed, float skill, float cap = 240f)
        {
            var sim = new Sim(null, null, new SimEvents(), new Rng(seed)); sim.CreatePlayer();
            bool won = false, failed = false;
            sim.OnFightWon = () => won = true; sim.OnTowerFailed = _ => failed = true;
            sim.TowerSect = sect; sim.StartFight(Sim.TowerPrefix + floor);
            sim.TowerProxyHero(skill);
            var H = sim.TowerHero; const float dt = 1f / 60f; float palmT = 0;
            int maxSteps = (int)((cap + 3) / dt);
            for (int i = 0; i < maxSteps; i++)
            {
                sim.Step(dt);
                if (sim.TowerCleared || won) return (Outcome.Win, sim.FightT);
                if (failed || sim.TowerFailed) return (Outcome.Fail, sim.FightT);
                if (H.Dead || sim.Mode == GameMode.Dead) return (Outcome.Dead, sim.FightT);
                // 玩家常识: 看到附近有敌方雾团(雾城 / 聚云)就朝它打破雾掌
                palmT -= dt;
                if (palmT <= 0 && sim.Ready <= 0) { palmT = .25f; PalmMist(sim, H, skill); }
            }
            return (Outcome.Timeout, sim.FightT);
        }

        static void PalmMist(Sim sim, Actor H, float skill)
        {
            if (H.Dead || H.PalmCd > 0 || !H.Loadout.Palm || H.Ling < sim.T.Palm.Cost + H.MaxLing * .1f) return;
            Mist best = null; float bd = 32 * 32;
            foreach (var m in sim.Mists)
            {
                if (!m.On || !m.Live || m.Team == H.Team || m.Life <= .9f) continue;
                float d = m.C.DistanceSq(H.Chest); if (d < bd) { bd = d; best = m; }
            }
            if (best == null) return;
            if (new Rng((int)(sim.FightT * 1000) + 7).Next() > skill) return;      // 不是每次都想得起来
            sim.FireWave(H, best.C, null, true);
        }

        static void ApplyOverrides(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return;
            foreach (var kv in s.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = kv.Split('='); string key = p[0].Trim(); string val = p[1].Trim();
                if (key.StartsWith("Floor", StringComparison.Ordinal))      // Floor9.PGf=4 / Floor10.Limit=120: 改层定义(主角境界/功法、时限)
                {
                    var kk = key.Substring(5).Split('.'); var fl = Sim.TowerFloors[int.Parse(kk[0])];
                    var ff = typeof(TowerFloor).GetField(kk[1]) ?? throw new ArgumentException("no TowerFloor." + kk[1]);
                    ff.SetValue(fl, Convert.ChangeType(val, ff.FieldType, CultureInfo.InvariantCulture)); continue;
                }
                int idx = -1; int dot = key.IndexOf('.');
                if (dot > 0) { idx = int.Parse(key.Substring(dot + 1)); key = key.Substring(0, dot); }
                var f = typeof(TowerTune).GetField(key) ?? throw new ArgumentException("no TowerTune." + key);
                if (f.FieldType == typeof(float[][]))      // SectSkill.层=青云,心灯,雾都,风雨
                    ((float[][])f.GetValue(null))[idx] = val.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                else if (f.FieldType == typeof(int[][]))      // SectGf.层=青云,心灯,雾都,风雨
                    ((int[][])f.GetValue(null))[idx] = val.Split(',').Select(int.Parse).ToArray();
                else if (idx < 0 && f.FieldType.IsArray)      // WardFoeN=3,3,3,2: 整个一维数组
                {
                    var arr = (Array)f.GetValue(null); var parts = val.Split(',');
                    for (int i = 0; i < parts.Length; i++) arr.SetValue(Convert.ChangeType(parts[i], arr.GetType().GetElementType(), CultureInfo.InvariantCulture), i);
                }
                else if (idx >= 0)
                {
                    var arr = (Array)f.GetValue(null);
                    arr.SetValue(Convert.ChangeType(val, arr.GetType().GetElementType(), CultureInfo.InvariantCulture), idx);
                }
                else f.SetValue(null, Convert.ChangeType(val, f.FieldType, CultureInfo.InvariantCulture));
            }
        }

        /// <summary>
        /// 自动调参(QY_TOWER_TUNE=1): 每格(层 × 门派)各自迭代敌人 AI 技能(TowerTune.SectSkill), 让该格胜率逼近 50%。
        /// 结果以 C# 数组字面量打印(贴回 TowerTune)。局数 QY_TOWER_N, 迭代数 QY_TOWER_IT(默认 8), 首轮步长 QY_TOWER_G0(技能/胜率差, 默认 1)。
        /// </summary>
        [Fact]
        public void Tune_sect_skill()
        {
            if (Environment.GetEnvironmentVariable("QY_TOWER_TUNE") != "1") return;
            string E(string k, string d) => Environment.GetEnvironmentVariable(k) is string v && v.Length > 0 ? v : d;
            var floors = E("QY_TOWER_FLOORS", "1,2,3,4,5,6,7,8,9,10,11,12").Split(',').Select(int.Parse).ToArray();
            var sects = new[] { "qingyun", "xindeng", "wudu", "fengyu" };
            int n = int.Parse(E("QY_TOWER_N", "100")), iters = int.Parse(E("QY_TOWER_IT", "8"));
            float g0 = float.Parse(E("QY_TOWER_G0", "1"), CultureInfo.InvariantCulture);      // 首轮步长: 胜率差 1 → 技能 +g0
            float skill = float.Parse(E("QY_TOWER_SKILL", ".7"), CultureInfo.InvariantCulture);
            ApplyOverrides(E("QY_TOWER_SET", ""));
            var cells = new List<(int f, int s)>(); foreach (var f in floors) for (int s = 0; s < 4; s++) cells.Add((f, s));
            var p = new float[cells.Count]; var sb = new StringBuilder();
            // 唯一的自动杠杆是敌人 AI 技能(SectSkill 加在 Skill[层] 上, 合计夹在 [.05, 1]); 气血/伤害不许调(同境界白板一致)。
            // 技能拉到头仍不到 50% 的格子要手改编成 / 境界 / 功法 / 时限。
            void Put(int c, float delta)
            {
                var (f, s) = cells[c]; float v = TowerTune.SectSkill[f][s] + delta;
                v = MathUtil.Clamp(v, .05f - TowerTune.Skill[f], 1f - TowerTune.Skill[f]); TowerTune.SectSkill[f][s] = MathF.Round(v, 2);
            }
            for (int it = 0; it <= iters; it++)
            {
                var wins = new int[cells.Count];
                Parallel.For(0, cells.Count * n, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, k =>
                {
                    int c = k / n, i = k % n; var (f, s) = cells[c];
                    if (RunFloor(f, sects[s], 5000 + it * 104729 + i * 7919 + f * 31, skill).res == Outcome.Win) System.Threading.Interlocked.Increment(ref wins[c]);
                });
                float g = g0 * MathF.Pow(.78f, it);
                for (int c = 0; c < cells.Count; c++)
                {
                    p[c] = wins[c] / (float)n; if (it == iters) continue;
                    Put(c, g * (p[c] - .5f));
                }
                sb.AppendLine($"it{it}: " + string.Join(" ", floors.Select(f => f + ":" + string.Join("/", Enumerable.Range(0, 4).Select(s => (p[cells.IndexOf((f, s))] * 100).ToString("0"))))));
            }
            string Arr(float[] a) => "new[] { " + string.Join(", ", a.Select(v => v.ToString("0.##", CultureInfo.InvariantCulture) + "f")) + " }";
            foreach (var f in floors) sb.AppendLine($"F{f} Skill {TowerTune.Skill[f].ToString(CultureInfo.InvariantCulture)} SectSkill {Arr(TowerTune.SectSkill[f])}  win {string.Join("/", Enumerable.Range(0, 4).Select(s => (p[cells.IndexOf((f, s))] * 100).ToString("0")))}");
            _out.WriteLine(sb.ToString());
            var path = E("QY_TOWER_OUT", ""); if (path.Length > 0) File.AppendAllText(path, sb.ToString() + "\n");
        }

        /// <summary>单局逐 5 秒追踪(QY_TOWER_TRACE=层,门派,种子): 主角 / 护法 / 敌人气血。</summary>
        [Fact]
        public void Trace_one()
        {
            var tr = Environment.GetEnvironmentVariable("QY_TOWER_TRACE"); if (string.IsNullOrEmpty(tr)) return;
            var a = tr.Split(','); int floor = int.Parse(a[0]), seed = int.Parse(a[2]);
            ApplyOverrides(Environment.GetEnvironmentVariable("QY_TOWER_SET"));
            var sim = new Sim(null, null, new SimEvents(), new Rng(seed)); sim.CreatePlayer();
            sim.TowerSect = a[1]; sim.StartFight(Sim.TowerPrefix + floor); sim.TowerProxyHero(.7f);
            var H = sim.TowerHero; var sb = new StringBuilder(); float next = 0;
            for (int i = 0; i < 60 * 240 && !sim.TowerCleared && !sim.TowerFailed && !H.Dead; i++)
            {
                sim.Step(1f / 60f);
                if (sim.FightT >= next) { next += 5; sb.AppendLine($"t={sim.FightT:0} hero {H.Hp:0}/{H.MaxHp:0} q{H.Qi:0} l{H.Ling:0} ward {(sim.TowerWard != null ? sim.TowerWard.Hp.ToString("0") : "-")} foes " + string.Join(" ", sim.TowerFoes.Select(f => $"{f.Name}:{(f.Dead ? "x" : f.Hp.ToString("0"))}@{(f.Pos - H.Pos).Length:0}"))); }
            }
            sb.AppendLine($"end t={sim.FightT:0} cleared={sim.TowerCleared} failed={sim.TowerFailed} dead={H.Dead}");
            File.WriteAllText(Environment.GetEnvironmentVariable("QY_TOWER_OUT") ?? "trace.txt", sb.ToString());
        }

        [Fact]
        public void Measure_win_rates()
        {
            if (Environment.GetEnvironmentVariable("QY_TOWER_SIM") != "1") return;      // 测量用, 平时不跑
            string E(string k, string d) => Environment.GetEnvironmentVariable(k) is string v && v.Length > 0 ? v : d;
            var floors = E("QY_TOWER_FLOORS", "1,2,3,4,5,6,7,8,9,10,11,12").Split(',').Select(int.Parse).ToArray();
            var sects = E("QY_TOWER_SECTS", "qingyun,xindeng,wudu,fengyu").Split(',');
            int n = int.Parse(E("QY_TOWER_N", "24"));
            float skill = float.Parse(E("QY_TOWER_SKILL", ".7"), CultureInfo.InvariantCulture);
            ApplyOverrides(E("QY_TOWER_SET", ""));

            var jobs = new List<(int f, string s, int i)>();
            foreach (var f in floors) foreach (var s in sects) for (int i = 0; i < n; i++) jobs.Add((f, s, i));
            var res = new (Outcome o, float t)[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, k =>
            {
                var j = jobs[k]; res[k] = RunFloor(j.f, j.s, 1000 + j.i * 7919 + j.f * 31, skill);
            });

            var sb = new StringBuilder();
            sb.AppendLine($"skill={skill} n={n} set={E("QY_TOWER_SET", "-")}");
            sb.AppendLine("floor | " + string.Join(" | ", sects) + " | avg");
            foreach (var f in floors)
            {
                var row = new List<string>(); float sum = 0;
                foreach (var s in sects)
                {
                    var r = jobs.Select((j, k) => (j, k)).Where(x => x.j.f == f && x.j.s == s).Select(x => res[x.k]).ToList();
                    float wr = r.Count(x => x.o == Outcome.Win) / (float)r.Count; sum += wr;
                    int d = r.Count(x => x.o == Outcome.Dead), fl = r.Count(x => x.o == Outcome.Fail), to = r.Count(x => x.o == Outcome.Timeout);
                    float tw = r.Where(x => x.o == Outcome.Win).Select(x => x.t).DefaultIfEmpty(0).Average();
                    row.Add($"{wr * 100,3:0}% (d{d} f{fl} t{to} {tw:0}s)");
                }
                sb.AppendLine($"{f,2} | " + string.Join(" | ", row) + $" | {sum / sects.Length * 100:0}%");
            }
            _out.WriteLine(sb.ToString());
            var path = E("QY_TOWER_OUT", ""); if (path.Length > 0) File.AppendAllText(path, sb.ToString() + "\n");
        }
    }
}
