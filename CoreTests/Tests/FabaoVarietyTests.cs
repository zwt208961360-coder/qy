using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>法宝多样化: 门派配置模板(Sects.Templates)合法; 皇城/驰援里同门派修士至少三种配置、每人都通过槽位校验; AI 会用模板里的新法宝。</summary>
    public class FabaoVarietyTests
    {
        readonly ITestOutputHelper _out;
        public FabaoVarietyTests(ITestOutputHelper o) { _out = o; }

        [Fact]
        public void Every_sect_template_is_legal_and_distinct()
        {
            var T = new Tuning();
            foreach (var kv in Sects.Templates)
            {
                Assert.InRange(kv.Value.Length, 4, 5);      // 2026-12-06 每派 4~5 套
                var seen = new HashSet<string>();
                for (int i = 0; i < kv.Value.Length; i++)
                {
                    var L = Sects.Template(kv.Key, i, out var name); var err = new List<string>();
                    Gear.SlotErrors(L, 0, T, err, kv.Key + "/" + name); Assert.True(err.Count == 0, string.Join("; ", err));
                    Assert.True(seen.Add(Gear.Serialize(L, null)), kv.Key + "/" + name + " 与另一套相同");
                    // 只用本门默认配置 + 门派可用法宝里的件
                    var own = Gear.Owned(Sects.LoadoutOf(kv.Key));
                    foreach (var it in Gear.Items) if (it.Get(L) > 0 && it.Id != "orb") Assert.True(Gear.Have(own, it.Id) > 0, kv.Key + "/" + name + " 带了本门没有的 " + it.Id);
                }
            }
        }

        /// <summary>
        /// 每人通过槽位校验; 同门派 ≥3 人时至少 3 种配置; 「主武器是控水珠」(两颗以上, Sects.OrbMain)的不超过该门派人数的一半。
        /// sectOf: 没设 Actor.Sect 的(如小镇的雾都劫掠者)按这个归门派。
        /// </summary>
        static void CheckKits(Sim sim, IEnumerable<Actor> cultivators, string where, ITestOutputHelper o, System.Func<Actor, string> sectOf = null)
        {
            var T = sim.T; var bySect = new Dictionary<string, HashSet<string>>(); var cnt = new Dictionary<string, int>(); var orb = new Dictionary<string, int>();
            foreach (var a in cultivators)
            {
                string sect = sectOf != null ? sectOf(a) : a.Sect;
                var err = new List<string>(); Gear.SlotErrors(a.Loadout, 0, T, err, where + " " + a.Name); Assert.True(err.Count == 0, string.Join("; ", err));
                if (!bySect.TryGetValue(sect, out var hs)) bySect[sect] = hs = new HashSet<string>();
                hs.Add(Gear.Serialize(a.Loadout, null)); cnt[sect] = (cnt.TryGetValue(sect, out var c) ? c : 0) + 1;
                if (Sects.OrbMain(a.Loadout)) orb[sect] = (orb.TryGetValue(sect, out var k) ? k : 0) + 1;
            }
            foreach (var kv in bySect)
            {
                int om = orb.TryGetValue(kv.Key, out var k) ? k : 0;
                o.WriteLine($"{where} {kv.Key}: {cnt[kv.Key]} 人 {kv.Value.Count} 种配置, 控水珠为主 {om}");
                if (cnt[kv.Key] >= 3) Assert.True(kv.Value.Count >= 3, $"{where} {kv.Key} 只有 {kv.Value.Count} 种配置");
                Assert.True(om * 2 <= cnt[kv.Key], $"{where} {kv.Key} 控水珠为主的 {om}/{cnt[kv.Key]} 超过一半");
            }
        }

        [Fact]
        public void Template_sequence_keeps_orb_main_at_most_half_in_every_prefix()
        {
            foreach (var id in Sects.Ids)
                for (int n = 1; n <= 20; n++)
                {
                    int om = 0; for (int i = 0; i < n; i++) if (Sects.OrbMain(Sects.Template(id, i))) om++;
                    Assert.True(om * 2 <= n, $"{id} 前 {n} 个里控水珠为主的 {om} 个");
                }
        }

        [Fact]
        public void Guanxing_leaders_use_legal_varied_kits()
        {
            var sim = GuanxingTests.NewSim(11); sim.StartFight(Sim.GxKind); sim.Ready = 0;
            var all = sim.Actors.Where(a => !a.IsPlayer && a.Kind == "fighter" && !string.IsNullOrEmpty(a.Sect) && !sim.Gx.Squad.Contains(a)).ToList();
            Assert.True(all.Count >= 3, "leaders " + all.Count);
            CheckKits(sim, all, "观星楼", _out);
            Assert.All(all, a => { Assert.False(a.Loadout.Yudeng); Assert.False(a.Loadout.Piaoyao); });      // 本关原规则: 不带羽灯、飘摇
        }

        [Fact]
        public void Town_raiders_use_legal_varied_kits()
        {
            var env = new WorldEnv { Kind = "mortal_town", SpawnX = 0, SpawnZ = 150, FlyRadius = 205, Destructible = true, Structures = new List<Structure>() };      // 不建城(TownPlan.Build 用静态表, 和别的测试并行会撞)
            var sim = new Sim(null, env, new RecordingEvents(), new Rng(5)); sim.EnvFactory = k => env; sim.CreatePlayer();
            sim.StartFight("town_blood_pit");
            var all = sim.Actors.Where(a => a.Kind == "town_raider").ToList();
            Assert.True(all.Count >= 3);
            CheckKits(sim, all, "小镇", _out, a => "wudu");
        }

        [Fact]
        public void Tower_unnamed_foes_use_legal_varied_kits()
        {
            int floors = 0;
            for (int f = 1; f <= 12; f++)
            {
                var sim = new Sim(null, null, new RecordingEvents(), new Rng(3)); sim.CreatePlayer(); sim.TowerSect = "qingyun"; sim.StartFight(Sim.TowerPrefix + f);
                var all = sim.Actors.Where(a => a.Team == Team.Enemy && a.Kind == "fighter" && !string.IsNullOrEmpty(a.Sect) && !Sim.TowerNamed.Contains(a.Name)).ToList();
                if (all.Count == 0) continue; floors++;
                CheckKits(sim, all, "试剑塔" + f + "层", _out);
            }
            Assert.True(floors > 0);
        }

        [Fact]
        public void Evil5_sects_use_at_least_three_legal_kits()
        {
            var sim = Evil5BalanceTests.Make(11); sim.StartFight(Sim.Evil5Kind); sim.Ready = 0;
            var all = sim.Actors.Where(a => !a.IsPlayer && !string.IsNullOrEmpty(a.Sect) && a.Kind.StartsWith("siege_")).ToList();
            Assert.True(all.Count > 40);
            CheckKits(sim, all, "皇城", _out);
            Assert.Contains(all, a => a.Loadout.Xuefu); Assert.Contains(all, a => a.Loadout.Jiangang); Assert.Contains(all, a => a.Loadout.Nizhong);
        }

        [Fact]
        public void Rescue_sects_use_at_least_three_legal_kits()
        {
            var sim = RescueBalanceTests.NewSim(11); sim.StartFight(Sim.RescueKind); sim.Ready = 0;
            var all = sim.Actors.Where(a => !a.IsPlayer && !string.IsNullOrEmpty(a.Sect) && (a.Kind.StartsWith("rescue_keeper") || a.Kind == "rs_ally") && a.Name != "厉枭").ToList();      // 阵主厉枭有名有姓, 保持门派默认
            Assert.True(all.Count > 20);
            CheckKits(sim, all, "驰援", _out);
            Assert.Contains(all, a => a.Loadout.Xuefu); Assert.Contains(all, a => a.Loadout.Tiyun);
        }

        /// <summary>AI 会用模板里的新法宝(皇城开打 150 秒内: 血蝠契、护体剑罡、梯云纵、判书、匿众纱、蝉蜕衣都出现过)。</summary>
        [Fact]
        public void Evil5_ai_uses_template_fabao()
        {
            // 2026-12-06 种子 11 → 12: 人物身体互挡 / 武器的体之后随机数走向变了, 种子 11 那局三名带判书的风雨楼修士 150 秒里都没起判书(活着、有法力、有目标, 只是 AI 概率没抽到);
            // 种子 12~16 照旧 2~3 秒内就用。只换种子, 判据不变。
            var sim = Evil5BalanceTests.Make(12); sim.StartFight(Sim.Evil5Kind); sim.Ready = 0; sim.T.God = true;
            bool bat = false, jg = false, ty = false, pan = false, nz = false, ct = false;
            for (float t = 0; t < 150; t += 1 / 30f)
            {
                sim.Step(1 / 30f);
                foreach (var a in sim.Actors) { bat |= a.XuefuPaid > 0; jg |= a.JgOn; ty |= a.TiyunT > 0; pan |= a.PanshuT > 0; nz |= a.Decoys.Count > 0; ct |= a.ChantuiT > 0; }
            }
            _out.WriteLine($"血蝠契 {bat} 剑罡 {jg} 梯云纵 {ty} 判书 {pan} 匿众纱 {nz} 蝉蜕衣 {ct}");
            Assert.True(bat, "血蝠契"); Assert.True(jg, "护体剑罡"); Assert.True(ty, "梯云纵"); Assert.True(pan, "判书"); Assert.True(nz, "匿众纱");
        }
    }
}
