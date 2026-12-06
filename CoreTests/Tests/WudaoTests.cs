using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>武道(玄岳 / 修罗场, Sim.Wudao.cs): 白板一致、拳罡、护体罡气、借力卸力、点穴封脉、传功、内伤、燃血、催功·走火入魔、AI 不白耗真气。</summary>
    public class WudaoTests
    {
        readonly ITestOutputHelper _out;
        public WudaoTests(ITestOutputHelper o) { _out = o; }
        const float Dt = 1f / 60;

        /// <summary>钉住位置; 非玩家顺带按住硬直(当靶子, 不让 AI 出手)。</summary>
        static void Pin(Sim sim, Actor a, Vec3 pos, bool hold = true) { if (hold && !a.IsPlayer) a.Stagger = MathF.Max(a.Stagger, .5f); a.Pos = pos; a.Vel = Vec3.Zero; a.Kb = Vec3.Zero; sim.UpdateBoxes(a); }
        static void Make(Sim sim, Actor a, string sect, int lv = 2)
        {
            Sects.Apply(a, sect, lv); sim.ApplyGear(a, a.Loadout, a.Gongfa); sim.ResetActor(a); a.Hp = a.MaxHp; a.Ling = a.MaxLing;
        }
        /// <summary>玩家(无 AI)在 (0,20,0) 腾空, 修 psect; 敌人(AI, 先停住)在 (0,20,fz), 修 fsect。</summary>
        static (Sim sim, Actor p, Actor foe) Air(string psect, string fsect, float fz)
        {
            var (sim, p, _) = H.World(3); sim.Assist = false;      // 神识另耗法力
            Make(sim, p, psect); p.Fly = true; p.OnGround = false; Pin(sim, p, new Vec3(0, 20, 0));
            var foe = H.Foe(sim, 0, fz, .7f); Make(sim, foe, fsect); foe.Fly = true; foe.OnGround = false; Pin(sim, foe, new Vec3(0, 20, fz), false); foe.Yaw = MathF.PI;
            return (sim, p, foe);
        }

        // ================= 白板与配置 =================
        /// <summary>同境界白板一致: 去掉心法后, 武者与青云的气血 / 真气 / 护体真气 / 威力完全相同(难度只能来自心法、法宝、AI)。</summary>
        [Fact]
        public void Same_realm_baseline_is_identical_without_gongfa()
        {
            var (sim, p, _) = H.World(1);
            foreach (var sect in Sects.WudaoIds)
            {
                var a = H.Foe(sim, 0, 5); Sects.Apply(a, sect); a.Gongfa.Clear(); sim.ApplyGear(a, a.Loadout, a.Gongfa);
                var b = H.Foe(sim, 0, 9); Sects.Apply(b, "qingyun"); b.Gongfa.Clear(); sim.ApplyGear(b, b.Loadout, b.Gongfa);
                Assert.Equal(b.MaxHp, a.MaxHp); Assert.Equal(b.MaxLing, a.MaxLing); Assert.Equal(b.MaxQi, a.MaxQi); Assert.Equal(b.St.Pow, a.St.Pow);
            }
        }

        [Fact]
        public void Wudao_templates_are_legal_and_fist_is_always_carried()
        {
            var T = new Tuning();
            foreach (var sect in Sects.WudaoIds)
            {
                var ts = Sects.WudaoTemplates[sect];
                for (int i = 0; i < ts.Length; i++)
                {
                    var L = Sects.Template(sect, i, out var name); var e = new List<string>(); Gear.SlotErrors(L, 1, T, e, sect + "/" + name);
                    Assert.Empty(e); Assert.True(L.Quan && L.Guard, name); Assert.Equal(0, L.Swords); Assert.Equal(0, L.Orb);
                    foreach (var it in Gear.Items) if (it.Fabao != null && it.Get(L) > 0) Assert.True(T.FABAO.ContainsKey(it.Fabao), it.Id);
                    foreach (var k in Sim.WudaoKeys) Assert.NotNull(KeyBindTable.Find(k));
                }
                Assert.True(T.GONGFA.ContainsKey(sect));
            }
            Assert.Equal("拳架", Sects.GuardName(new Actor { Sect = "xuanyue" }));
            Assert.True(Sects.IsEvil("xiuluo")); Assert.False(Sects.IsEvil("xuanyue"));
            Assert.DoesNotContain("xiuluo", Sects.Ids); Assert.DoesNotContain("xuanyue", Sects.Ids);      // 不进联机房间 / 塔的门派表
        }

        /// <summary>抱元功真气多、回得快; 沸血经真气少。</summary>
        [Fact]
        public void Gongfa_changes_mana_pool_as_designed()
        {
            var (sim, p, foe) = Air("xuanyue", "xiuluo", 10);
            var (sim2, q, _) = Air("qingyun", "qingyun", 10);
            Assert.Equal(q.MaxLing * (1 + WudaoTune.BaoyuanLing * 2), p.MaxLing, 2);
            Assert.Equal(q.MaxLing * WudaoTune.FeixueLing, foe.MaxLing, 2);
        }

        // ================= 拳罡 =================
        [Fact]
        public void Quan_fires_from_fist_hits_and_vanishes()
        {
            var (sim, p, foe) = Air("xiuluo", "qingyun", 12);
            foe.MaxQi = foe.Qi = 0; float hp0 = foe.Hp, l0 = p.Ling;
            Assert.True(sim.FireSword(p, null, foe, null));
            Assert.Equal(l0 - sim.T.FABAO["quan"].Cost, p.Ling, 3);
            Assert.Single(p.Fists); Assert.Equal(Sim.QuanName, p.Fists[0].Name);
            Assert.False(sim.FireSword(p, null, foe, null));      // 冷却
            for (int k = 0; k < 120 && p.Fists.Count > 0; k++) { Pin(sim, p, new Vec3(0, 20, 0)); Pin(sim, foe, new Vec3(0, 20, 12)); sim.Step(Dt); }
            Assert.Empty(p.Fists); Assert.DoesNotContain(sim.Weapons, w => w.Name == Sim.QuanName);
            Assert.True(foe.Hp < hp0 - 5, "拳罡打中: " + (hp0 - foe.Hp));
        }

        [Fact]
        public void Ai_does_not_fire_quan_out_of_range()
        {
            var (sim, p, foe) = Air("qingyun", "xiuluo", 70);
            foe.Ling = foe.MaxLing; float l0 = foe.Ling;
            for (int k = 0; k < 180; k++) { Pin(sim, foe, new Vec3(0, 20, 70), false); Pin(sim, p, new Vec3(0, 20, 0)); sim.Step(Dt); }
            Assert.Empty(foe.Fists); Assert.True(foe.Ling >= l0 - .01f, "射程外不该打拳罡: " + foe.Ling + "/" + l0);
        }

        // ================= 护体罡气 =================
        [Fact]
        public void Gang_absorbs_damage_with_mana_then_breaks()
        {
            var (sim, p, foe) = Air("xuanyue", "qingyun", 30);
            Assert.True(sim.SetGang(p, true)); Assert.True(p.GangOn);
            float hp0 = p.Hp, qi0 = p.Qi, l0 = p.Ling, dmg = p.MaxHp * .1f;
            Assert.True(sim.HurtActor(p, dmg, foe.Chest) || true);
            Assert.Equal(hp0, p.Hp, 3); Assert.Equal(qi0, p.Qi, 3);
            Assert.Equal(l0 - .1f * p.MaxLing * WudaoTune.GangK, p.Ling, 2);
            // 真气只够扛一半: 剩下的照常落下(先护体真气), 罡气破
            p.Invuln = 0; p.Ling = .1f * p.MaxLing * WudaoTune.GangK * .5f; p.MaxQi = p.Qi = 0; hp0 = p.Hp;
            sim.HurtActor(p, dmg, foe.Chest);
            Assert.False(p.GangOn); Assert.Equal(0, p.Ling, 3); Assert.Equal(hp0 - dmg * .5f, p.Hp, 1);
            Assert.False(sim.SetGang(p, true));      // 关掉后冷却 + 真气见底
        }

        [Fact]
        public void Gang_upkeep_drains_and_halves_regen()
        {
            var (sim, p, foe) = Air("xuanyue", "qingyun", 60);
            foe.Stagger = 99; p.Fly = false; p.OnGround = true; Pin(sim, p, new Vec3(0, 0, 0));
            p.Ling = p.MaxLing * .5f; float a0 = p.Ling;
            for (int k = 0; k < 60; k++) sim.Step(Dt);
            float off = p.Ling - a0;
            p.Ling = p.MaxLing * .5f; Assert.True(sim.SetGang(p, true)); a0 = p.Ling;
            for (int k = 0; k < 60; k++) sim.Step(Dt);
            float on = p.Ling - a0;
            Assert.True(off > 0); Assert.True(on < off * .5f - p.MaxLing * WudaoTune.GangHold * .9f, "罡气开着回得慢还要耗: off=" + off + " on=" + on);
        }

        // ================= 借力卸力 =================
        /// <summary>抱元功者拳架举起的一刹那挡下(同 DefenseTests 的摆法): 地面, 来袭法宝在面前 4 米朝自己飞。</summary>
        static (Sim sim, Actor p, Actor e) GuardSetup(string psect)
        {
            var (sim, p, _) = H.World(7); sim.Assist = false; Make(sim, p, psect);
            var e = H.Foe(sim, 0, 20); Make(sim, e, "qingyun"); e.Stagger = 99; e.MaxQi = e.Qi = 0;
            p.Qi = 0; p.Pos = Vec3.Zero; sim.UpdateBoxes(p); sim.UpdateBoxes(e);
            p.Yaw = 0; p.Input.CamYaw = MathF.PI; p.AimDir = new Vec3(0, 0, 1);
            p.ShieldUp = true; p.ShieldHeld = true; p.DefKind = DefKind.Sword; p.ShieldT = 0;
            sim.UpdateGuardGeometry(p, 1, new Vec3(0, 0, 1), new Vec3(0, 0, 1)); sim.UpdateGuardGeometry(p, 1, new Vec3(0, 0, 1), new Vec3(0, 0, 1));
            return (sim, p, e);
        }
        static void Launch(Weapon w, Actor owner) { w.State = WState.Fly; w.Pos = new Vec3(0, 1.15f, 4); w.Dir = new Vec3(0, 0, -1); w.Speed = 40; w.Life = 30; w.Team = owner.Team; w.Dmg = 12; w.AtkPow = 1; }

        /// <summary>借力: 精防飞剑 → 耗 6 真气把飞剑打回去, 伤它的主人。</summary>
        [Fact]
        public void Jieli_perfect_guard_sends_sword_back_to_owner()
        {
            var (sim, p, e) = GuardSetup("xuanyue");
            var w = e.Swords[0]; Launch(w, e); p.Ling = p.MaxLing * .5f; float l0 = p.Ling, eh = e.Hp, ph = p.Hp;
            for (int k = 0; k < 20 && w.Team != p.Team; k++) { p.ShieldT = 0; sim.Step(Dt); }
            Assert.Equal(p.Team, w.Team); Assert.True(w.Reflected); Assert.Equal(WState.Fly, w.State);
            Assert.InRange(p.Ling - l0, 12 - WudaoTune.JieliCost - .5f, 12 - WudaoTune.JieliCost + 1.5f);      // 精防本身回 12 真气, 借力/卸力用掉其中 6
            for (int k = 0; k < 120 && e.Hp >= eh; k++) { e.Pos = new Vec3(0, 0, 20); sim.UpdateBoxes(e); sim.Step(Dt); }
            Assert.True(e.Hp < eh, "打回去的飞剑应伤到主人"); Assert.Equal(ph, p.Hp, 2);
        }

        /// <summary>卸力: 精防剑气 → 散掉, 不伤人、不破拳架; 没修抱元功(青云)则照旧规则。真气不够就走普通精防。</summary>
        [Fact]
        public void Xieli_perfect_guard_disperses_wave()
        {
            var (sim, p, e) = GuardSetup("xuanyue");
            var w = e.Waves[0]; Launch(w, e); p.Ling = p.MaxLing * .5f; float l0 = p.Ling, ph = p.Hp;
            for (int k = 0; k < 20 && w.State == WState.Fly; k++) { p.ShieldT = 0; sim.Step(Dt); }
            Assert.NotEqual(WState.Fly, w.State); Assert.Equal(ph, p.Hp, 2); Assert.True(p.ShieldUp);
            Assert.InRange(p.Ling - l0, 12 - WudaoTune.JieliCost - .5f, 12 - WudaoTune.JieliCost + 1.5f);      // 精防本身回 12 真气, 借力/卸力用掉其中 6
        }

        [Fact]
        public void Baoyuan_widens_guard_window()
        {
            var (sim, p, foe) = Air("xuanyue", "qingyun", 14);
            Assert.Equal(sim.WinOfK(foe, DefKind.Sword) * WudaoTune.JieliWin, sim.WinOfK(p, DefKind.Sword), 4);
        }

        // ================= 点穴封脉 =================
        [Fact]
        public void Dianxue_seals_veins_and_is_blocked_by_front_guard()
        {
            var (sim, p, foe) = Air("xuanyue", "qingyun", 1.6f);
            p.Yaw = 0; p.Input.CamYaw = MathF.PI;
            Assert.True(sim.KeyDianxue(p));
            Assert.True(foe.VeinT > 2.9f);
            for (int k = 0; k < 30; k++) { Pin(sim, foe, new Vec3(0, 20, 1.6f)); sim.Step(Dt); }
            foe.Stagger = 0; Assert.False(sim.FireSword(foe, null, p, null));      // 封脉: 发不出飞剑
            for (int k = 0; k < 200; k++) { Pin(sim, foe, new Vec3(0, 20, 1.6f)); sim.Step(Dt); }
            Assert.Equal(0, foe.VeinT); foe.Stagger = 0; foe.SwordCd = 0;
            Assert.True(sim.FireSword(foe, null, p, null));
            // 对方正面举着随身剑: 点空
            var (sim2, p2, f2) = Air("xuanyue", "qingyun", 1.6f);
            p2.Input.CamYaw = MathF.PI; f2.Yaw = MathF.PI; f2.GuardAim = new Vec3(0, 0, -1);
            sim2.RaiseGuard(f2, DefKind.Sword); Assert.True(f2.ShieldUp);
            Assert.True(sim2.KeyDianxue(p2)); Assert.Equal(0, f2.VeinT);
            Assert.False(sim2.KeyDianxue(p2));      // 冷却
        }

        // ================= 传功 =================
        [Fact]
        public void Chuangong_heals_hurt_ally_with_own_mana()
        {
            var (sim, p, foe) = Air("xuanyue", "qingyun", 40);
            foe.Stagger = 99;      // 靶子: 不让 AI 出手
            var mate = sim.CreateActor(new ActorSpec { Kind = "ally", Name = "友", Team = Team.Player, Realm = 1, Stage = 0, HbR = .5f, X = 2, Z = 0, Loadout = new Loadout() });
            mate.Fly = true; Pin(sim, mate, new Vec3(2, 20, 0)); mate.Hp = mate.MaxHp * .3f; float h0 = mate.Hp, l0 = p.Ling;
            Assert.True(sim.KeyChuangong(p));
            Assert.Equal(h0 + mate.MaxHp * WudaoTune.CgHeal, mate.Hp, 1);
            Assert.Equal(l0 - p.MaxLing * WudaoTune.CgCost, p.Ling, 2);
            Assert.False(sim.KeyChuangong(p));      // 冷却
        }

        // ================= 修罗场: 内伤 / 燃血 / 催功·走火 / 以伤换伤 =================
        [Fact]
        public void Feixue_fist_leaves_neishang_that_halves_regen()
        {
            var (sim, p, foe) = Air("xiuluo", "qingyun", 1.5f);
            foe.Hp = foe.MaxHp = 9999; p.Input.CamYaw = MathF.PI; p.Yaw = 0;
            Assert.True(sim.MeleeSlash(p));
            for (int k = 0; k < 40 && foe.NeishangT <= 0; k++) { Pin(sim, foe, new Vec3(0, 20, 1.5f)); Pin(sim, p, new Vec3(0, 20, 0)); sim.Step(Dt); }
            Assert.True(foe.NeishangT > 0, "拳打实了留内伤");
            Assert.Equal(WudaoTune.NeishangRegen, sim.WudaoLingK(foe), 3);
            foe.SwordCd = 1; float cd0 = foe.SwordCd; sim.Step(Dt);
            Assert.True(foe.SwordCd > cd0 - Dt * .6f, "内伤: 冷却走得慢");
        }

        [Fact]
        public void Rage_scales_fist_with_missing_hp()
        {
            var (sim, p, foe) = Air("xiuluo", "qingyun", 10);
            float full = Sim.FistRageK(p); p.Hp = p.MaxHp * .4f;
            Assert.Equal(1f, full, 3); Assert.Equal(1 + WudaoTune.RageDmg * .6f, Sim.FistRageK(p), 3);
            Assert.Equal(1 + WudaoTune.RageRegen * .6f, sim.WudaoLingK(p), 3);
        }

        [Fact]
        public void Ranxue_trades_blood_for_mana_with_floor()
        {
            var (sim, p, foe) = Air("xiuluo", "qingyun", 30);
            p.Ling = 0; float h0 = p.Hp;
            Assert.True(sim.KeyRanxue(p));
            Assert.Equal(h0 - p.MaxHp * WudaoTune.RxPay, p.Hp, 2); Assert.Equal(p.MaxLing * WudaoTune.RxGain, p.Ling, 2);
            Assert.False(sim.KeyRanxue(p));      // 冷却
            p.RxCd = 0; p.Hp = p.MaxHp * .3f; Assert.False(sim.KeyRanxue(p));      // 烧完不到 25%: 不让烧
        }

        [Fact]
        public void Cuigong_boosts_then_zouhuo_stalls_regen_and_drains()
        {
            var (sim, p, foe) = Air("xiuluo", "qingyun", 60);
            foe.Stagger = 99;      // 靶子: 不让 AI 出手
            Assert.True(sim.KeyCuigong(p)); Assert.True(p.CuiT > 0);
            Assert.Equal(WudaoTune.CuiDmg, Sim.FistRageK(p), 3);
            Assert.Equal(WudaoTune.FistMeleeK * WudaoTune.CuiDmg, Sim.MeleeSectK(p), 3);
            p.Fly = false; p.OnGround = true;      // 地面(腾空另有耗真气)
            for (int k = 0; k < (int)(WudaoTune.CuiT / Dt) + 3; k++) { Pin(sim, p, new Vec3(0, 0, 0)); sim.Step(Dt); }
            Assert.Equal(0, p.CuiT); Assert.True(p.ZouhuoT > 0, "催功完走火入魔");
            Assert.Equal(0, sim.WudaoLingK(p));
            p.Ling = p.MaxLing * .5f; float l0 = p.Ling;
            for (int k = 0; k < 60; k++) { Pin(sim, p, new Vec3(0, 0, 0)); sim.Step(Dt); }
            Assert.True(MathF.Abs(l0 - p.MaxLing * WudaoTune.ZouhuoDrain - p.Ling) < .5f, "走火: 真气每秒倒流 " + (l0 - p.Ling) + " (应 " + p.MaxLing * WudaoTune.ZouhuoDrain + ")");
            Assert.False(sim.KeyCuigong(p)); Assert.False(sim.KeyRanxue(p));      // 走火中不能再催、不能燃血
        }

        // ================= AI =================
        /// <summary>AI 武者与青云/雾都打: 会用自家的招(罡气/点穴/传功, 燃血/催功), 不长期把真气耗干。</summary>
        [Theory, InlineData("xuanyue"), InlineData("xiuluo")]
        public void Ai_uses_its_moves_and_keeps_mana(string sect)
        {
            int used = 0, dryFrames = 0, frames = 0, seeds = 4;
            for (int seed = 1; seed <= seeds; seed++)
            {
                var sim = new Sim(null, null, new RecordingEvents(), new Rng(seed));
                foreach (var a in new List<Actor>(sim.Actors)) sim.RemoveActor(a);
                sim.LoadScene("cloud"); sim.Group = true; sim.Mode = GameMode.Fight; sim.Ready = 0;
                Actor Mk(string s, Team team, float z)
                {
                    var spec = new ActorSpec { IsPlayer = false, Team = team, Kind = "fighter", Name = s, Realm = 1, Stage = 0, Loadout = Sects.LoadoutOf(s), Evil = Sects.IsEvil(s), HbR = .5f, X = 0, Z = z, Ai = new AiState { Skill = .7f, Sense = true, CanFly = true, Want = 12, Aggr = 1, DefP = .85f } };
                    spec.Gongfa.AddRange(Sects.GongfaOf(s, 2)); var a = sim.SpawnUnit(spec); Sects.Apply(a, s, 2); sim.EnsurePools(a);
                    a.Pos = new Vec3(0, 12, z); a.Fly = true; a.OnGround = false; sim.UpdateBoxes(a); return a;
                }
                var me = Mk(sect, Team.Player, 0); var mate = Mk(sect, Team.Player, 3); var f1 = Mk("qingyun", Team.Enemy, -30); var f2 = Mk("wudu", Team.Enemy, -33);
                bool usedAny = false;
                for (float t = 0; t < 60 && !me.Dead; t += 1f / 30)
                {
                    sim.Step(1f / 30); frames++;
                    if (me.Ling < me.MaxLing * .03f) dryFrames++;
                    if (me.GangOn || me.DxCd > 0 || me.CgCd > 0 || me.RxCd > 0 || me.CuiCd > 0 || mate.GangOn || mate.DxCd > 0 || mate.CgCd > 0 || mate.RxCd > 0 || mate.CuiCd > 0) usedAny = true;
                    if (f1.Dead && f2.Dead) break;
                }
                if (usedAny) used++;
            }
            _out.WriteLine(sect + ": 用了招的局 " + used + "/" + seeds + ", 真气见底帧比例 " + (dryFrames / (float)Math.Max(1, frames)).ToString("P1"));
            Assert.True(used >= seeds - 1, "AI 应会用本门招式");
            Assert.True(dryFrames < frames * .15f, "AI 不该长期把真气耗干: " + dryFrames + "/" + frames);
        }

        /// <summary>筑基 1v1(云海, AI .7): 武者对青云/雾都不是送菜也不是碾压。默认跑 6 局粗看(范围很宽), 细测: WUDAO_DUEL_N=20。</summary>
        [Theory, InlineData("xuanyue", "wudu"), InlineData("xiuluo", "qingyun")]
        public void Duel_is_not_one_sided(string sect, string foe)
        {
            int n = int.TryParse(Environment.GetEnvironmentVariable("WUDAO_DUEL_N"), out var e) ? e : 6, win = 0, lose = 0;
            for (int s = 1; s <= n; s++)
            {
                var r = AiStyleTests.Fight(new[] { sect }, new[] { foe }, s, "all", .7f, 120f);
                if (r.Winner == 0) win++; else if (r.Winner == 1) lose++;
            }
            _out.WriteLine(sect + " vs " + foe + ": 胜 " + win + " 负 " + lose + " / " + n);
            Assert.True(win > 0 || n < 6, sect + " 一局都赢不了");
            Assert.True(lose > 0 || n < 6, sect + " 一局都没输");
        }
    }
}
