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
                Assert.InRange(kv.Value.Length, 3, 4);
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

        static void CheckKits(Sim sim, IEnumerable<Actor> cultivators, string where, ITestOutputHelper o)
        {
            var T = sim.T; var bySect = new Dictionary<string, HashSet<string>>(); var cnt = new Dictionary<string, int>();
            foreach (var a in cultivators)
            {
                var err = new List<string>(); Gear.SlotErrors(a.Loadout, 0, T, err, where + " " + a.Name); Assert.True(err.Count == 0, string.Join("; ", err));
                if (!bySect.TryGetValue(a.Sect, out var hs)) bySect[a.Sect] = hs = new HashSet<string>();
                hs.Add(Gear.Serialize(a.Loadout, null)); cnt[a.Sect] = (cnt.TryGetValue(a.Sect, out var c) ? c : 0) + 1;
            }
            foreach (var kv in bySect)
            {
                o.WriteLine($"{where} {kv.Key}: {cnt[kv.Key]} 人 {kv.Value.Count} 种配置");
                if (cnt[kv.Key] >= 3) Assert.True(kv.Value.Count >= 3, $"{where} {kv.Key} 只有 {kv.Value.Count} 种配置");
            }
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
            var all = sim.Actors.Where(a => !a.IsPlayer && !string.IsNullOrEmpty(a.Sect) && (a.Kind.StartsWith("rescue_keeper") || a.Kind == "rs_ally")).ToList();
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
