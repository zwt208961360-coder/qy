using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>背包: 槽位/互斥/拥有 校验(Core/Data/Gear.cs) 与 键位表(Core/Data/KeyBindTable.cs)。</summary>
    public class GearTests
    {
        static readonly Tuning T = new Tuning();
        static Dictionary<string, int> AllSects() => Gear.Owned(Sects.Ids.Select(Sects.LoadoutOf).ToArray());

        [Fact]
        public void Sect_defaults_pass_slot_rules()
        {
            foreach (var id in Sects.Ids)
            {
                var e = new List<string>(); Gear.SlotErrors(Sects.LoadoutOf(id), Sects.GongfaOf(id).Count, T, e, id);
                Assert.True(e.Count == 0, string.Join(";", e));
            }
        }

        [Fact]
        public void Over_slot_is_rejected()
        {
            var own = AllSects(); var L = Gear.Empty();
            L = Gear.TryEquip(L, own, "guard", T, out _); L = Gear.TryEquip(L, own, "jade", T, out _);
            Assert.Null(Gear.TryEquip(L, own, "qi", T, out var err)); Assert.Contains("防御", err);      // SLOTS.Defense = 2
            for (int i = 0; i < 3; i++) L = Gear.TryEquip(L, own, "sword", T, out _);
            Assert.Equal(3, L.Swords);
            Assert.Null(Gear.TryEquip(L, own, "orb", T, out err)); Assert.Contains("攻击", err);
            foreach (var id in new[] { "wave", "mist", "pofog", "palm" }) L = Gear.TryEquip(L, own, id, T, out _);
            Assert.Equal(4, Gear.Use(L, GearSlot.Spell));
            var nh = Gear.TryEquip(L, own, "nianhua", T, out _); Assert.NotNull(nh); Assert.Equal(4, Gear.Use(nh, GearSlot.Spell));      // 拈花指换下破雾, 不超位
            Assert.NotNull(Gear.TryEquip(L, own, "seal", T, out _));      // 不占位的神通
        }

        [Fact]
        public void Not_owned_is_rejected_and_stack_capped_by_owned()
        {
            var own = Gear.Owned(Sects.LoadoutOf("qingyun"));
            Assert.Null(Gear.TryEquip(Gear.Empty(), own, "pestle", T, out var err)); Assert.Equal("尚未拥有", err);
            var L = Gear.Empty(); for (int i = 0; i < 3; i++) L = Gear.TryEquip(L, own, "sword", T, out _);
            Assert.Null(Gear.TryEquip(L, own, "sword", T, out err));
            Assert.Equal(2, Gear.Unequip(L, "sword").Swords);
        }

        [Fact]
        public void Exclusive_items_replace_each_other()
        {
            var own = AllSects(); var L = Gear.Empty();
            L = Gear.TryEquip(L, own, "sword", T, out _); L = Gear.TryEquip(L, own, "sword", T, out _);
            L = Gear.TryEquip(L, own, "pestle", T, out _); Assert.True(L.Pestle); Assert.Equal(1, L.Swords); Assert.Equal(0, Gear.Find("sword").Get(L));
            L = Gear.TryEquip(L, own, "blink", T, out _); L = Gear.TryEquip(L, own, "piaoyao", T, out _); Assert.True(L.Piaoyao); Assert.False(L.Blink);
            Assert.Null(Gear.TryEquip(L, own, "piaoyao", T, out _));
            L = Gear.TryEquip(L, own, "wave", T, out _); L = Gear.TryEquip(L, own, "youming", T, out _); Assert.True(L.Youming); Assert.False(L.Wave);
            L = Gear.TryEquip(L, own, "pofog", T, out _); Assert.Equal(2, L.Pofog); L = Gear.TryEquip(L, own, "nianhua", T, out _); Assert.True(L.Nianhua); Assert.Equal(0, L.Pofog);
            Assert.Equal(1, Gear.Use(L, GearSlot.Func));
        }

        [Fact]
        public void Room_seat_uses_same_slot_rules()
        {
            var s = new SeatConfig { Seat = 0, Team = 0, Loadout = Gear.Empty() };
            s.Loadout.Piaoyao = true; s.Loadout.Wave = s.Loadout.Mist = s.Loadout.Palm = true; s.Loadout.Pofog = 2; s.Loadout.Youming = true; s.Loadout.Wave = false; s.Loadout.Nianhua = false;
            var r = new ValidationResult(); RoomConfig.ValidateSeat(s, T, r); Assert.True(r.Ok, string.Join(";", r.Errors));
            var T3 = new Tuning(); T3.SLOTS.Spell = 3; r = new ValidationResult(); RoomConfig.ValidateSeat(s, T3, r); Assert.Contains(r.Errors, e => e.Contains("神通"));      // 幽冥刺占剑气位, 计入神通
            s.Loadout.Swords = 3; s.Loadout.Orb = 1; r = new ValidationResult(); RoomConfig.ValidateSeat(s, T, r); Assert.Contains(r.Errors, e => e.Contains("攻击法宝"));
        }

        [Fact]
        public void Any_legal_free_loadout_builds_same_actor_for_player_and_ai_seat()
        {
            var own = AllSects(); var rng = new System.Random(7);
            var ids = Gear.Items.Select(i => i.Id).ToArray();
            for (int trial = 0; trial < 40; trial++)
            {
                var L = Gear.Empty();
                for (int k = 0; k < 12; k++) { var t = Gear.TryEquip(L, own, ids[rng.Next(ids.Length)], T, out _); if (t != null) L = t; }
                var c = new RoomConfig();
                c.Seats.Add(new SeatConfig { Seat = 0, Team = 0, Loadout = L.Clone(), Gongfa = { new GongfaLv("qingyun", 2) } });
                c.Seats.Add(new SeatConfig { Seat = 1, Team = 0, IsAi = true, Loadout = L.Clone(), Gongfa = { new GongfaLv("qingyun", 2) } });
                c.Seats.Add(new SeatConfig { Seat = 3, Team = 1, IsAi = true, Loadout = L.Clone() });
                var v = c.Validate(T); Assert.True(v.Ok, string.Join(";", v.Errors));
                var sim = new Sim(null, null, new RecordingEvents(), new Rng(3)); var m = c.Build(sim);
                Actor hu = m[0], ai = m[1];
                Assert.Equal(Gear.Serialize(L, null), Gear.Serialize(hu.Loadout, null));      // 合法搭配建角时不被改动
                Assert.Equal(Gear.Serialize(hu.Loadout, null), Gear.Serialize(ai.Loadout, null));
                Assert.Equal(hu.MaxHp, ai.MaxHp); Assert.Equal(hu.MaxLing, ai.MaxLing); Assert.Equal(hu.St.Pow, ai.St.Pow);
                Assert.Equal(hu.Swords.Count, ai.Swords.Count); Assert.Equal(hu.Orbs.Count, ai.Orbs.Count);
            }
        }

        [Fact]
        public void ApplyGear_resizes_pools_without_changing_stats()
        {
            var sim = new Sim(null, null, new RecordingEvents(), new Rng(1)); var P = sim.Player ?? sim.CreatePlayer();
            float hp = P.MaxHp, ling = P.MaxLing;
            var L = Gear.Empty(); L.Swords = 1; L.Orb = 2; L.Guard = true; L.Palm = true;
            sim.ApplyGear(P, L, null);
            Assert.Equal(1, P.Swords.Count); Assert.Equal(2, P.Orbs.Count); Assert.Empty(P.Waves); Assert.Single(P.Palms); Assert.Empty(P.Beams);
            Assert.Equal(hp, P.MaxHp); Assert.Equal(ling, P.MaxLing);
            Assert.All(sim.Weapons.Where(w => w.Owner == P), w => Assert.True(P.Swords.Contains(w) || P.Orbs.Contains(w) || P.Palms.Contains(w) || P.Waves.Contains(w) || P.Beams.Contains(w)));
            var X = Gear.Empty(); X.Pestle = true; X.Swords = 1; sim.ApplyGear(P, X, null); Assert.True(P.Swords[0].IsPestle);
        }

        [Fact]
        public void Gear_serialize_roundtrip()
        {
            var L = Sects.LoadoutOf("fengyu"); var off = new List<string>();
            var R = Gear.Parse(Gear.Serialize(L, new[] { "juyun" }), off);
            Assert.Equal(Gear.Serialize(L, null), Gear.Serialize(R, null)); Assert.Equal(new[] { "juyun" }, off);
            Assert.Null(Gear.Parse("", off));
        }

        /// <summary>回归: 联机房间里玩家的动作走 Control.Do → NetBridge.ClientSampleInput 转成网络动作。Control 发的每个动作名都必须有对应(原来 wave+/spell2+ 漏了, 玩家放不出剑气/破雾掌)。</summary>
        [Fact]
        public void Every_control_action_is_mapped_for_net_rooms()
        {
            string game = System.IO.Path.Combine(H.Root(), "UnityProject", "Assets", "_Qingyun", "Game");
            string ctl = System.IO.File.ReadAllText(System.IO.Path.Combine(game, "Control.cs")), net = System.IO.File.ReadAllText(System.IO.Path.Combine(game, "NetBridge.cs"));
            string wire = System.IO.File.ReadAllText(System.IO.Path.Combine(H.Root(), "UnityProject", "Assets", "_Qingyun", "Net", "Pure", "WireTypes.cs"));
            var acts = System.Text.RegularExpressions.Regex.Matches(ctl, "Do\\(\"([^\"]+)\"").Select(m => m.Groups[1].Value).Distinct().ToList();
            Assert.Contains("wave+", acts); Assert.Contains("spell2+", acts);
            foreach (var a in acts) Assert.True(net.Contains("case \"" + a + "\"") || wire.Contains("\"" + a + "\""), "联机未映射的动作: " + a);
        }

        // ---------------- 键位表 ----------------
        [Fact]
        public void Keybind_defaults_match_old_hardcoded_keys_and_have_no_conflicts()
        {
            var t = new KeyBindTable();
            Assert.Equal("W", t.Primary("fwd")); Assert.Equal("Mouse0", t.Primary("lmb")); Assert.Equal(new[] { "LeftShift", "RightShift" }, t.Codes("dash"));
            Assert.Equal("E", t.Primary("blink")); Assert.Equal("E", t.Primary("interact"));      // 战斗/山门分场合共用 E
            foreach (var a in KeyBindTable.Actions) foreach (var c in t.Codes(a.Id)) Assert.Null(t.Conflict(a.Id, c));
            Assert.Equal("", t.Serialize());
        }

        [Fact]
        public void Keybind_conflict_swap_and_roundtrip()
        {
            var t = new KeyBindTable();
            Assert.Equal("wave", t.Conflict("jade", "R"));
            Assert.Null(t.Conflict("interact", "G"));      // 山门 vs 战斗: 不冲突
            Assert.Equal("blink", t.Conflict("sense", "E"));
            Assert.True(t.Swap("jade", "R")); Assert.Equal("R", t.Primary("jade")); Assert.Equal("Q", t.Primary("wave"));
            Assert.True(t.Bind("dash", "Mouse3")); Assert.Equal(new[] { "Mouse3", "RightShift" }, t.Codes("dash"));
            Assert.False(t.Bind("bag", "Escape"));
            Assert.True(t.Bind("spell1", "WheelUp"));
            var u = KeyBindTable.Parse(t.Serialize());
            foreach (var a in KeyBindTable.Actions) Assert.Equal(t.Codes(a.Id), u.Codes(a.Id));
            u.ResetDefaults(); Assert.Equal("", u.Serialize());
            Assert.Equal("左键", KeyBindTable.Label("Mouse0")); Assert.Equal("1", KeyBindTable.Label("Digit1")); Assert.Equal("滚轮上", KeyBindTable.Label("WheelUp"));
        }
    }
}
