using System;
using System.Collections.Generic;
using System.Linq;
using Qingyun.Core;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 正道第六章「酣战·观星楼」: 随军的龙虎坛高功 / 玄岳护法 / 骑兵护坛、魔道守顶与出击扑高功、远天元婴斗法(Sim.Guanxing.Escort.cs / Sim.Guanxing.Sky.cs)。
    /// </summary>
    public class GuanxingEscortTests
    {
        readonly ITestOutputHelper _out;
        public GuanxingEscortTests(ITestOutputHelper o) { _out = o; }

        static float Flat(Vec3 a, Vec3 b) { float dx = a.X - b.X, dz = a.Z - b.Z; return MathF.Sqrt(dx * dx + dz * dz); }
        /// <summary>所在层(同 Sim.GxInFloor: 楼外 0, 楼内 1..4, 观星台 5)。</summary>
        static int Fl(Vec3 p) => GuanxingPlan.InTower(p.X, p.Z, .9f) ? Math.Max(1, GuanxingPlan.FloorOf(p)) : 0;

        /// <summary>主角无敌钉在 pin 处(可改)。</summary>
        sealed class Pin { public Vec3 P; public bool Fly; }
        static Sim Start(int seed, Pin pin)
        {
            var sim = GuanxingTests.NewSim(seed); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            sim.PlayerProxy = (A, dt) => { A.Pos = pin.P; A.Vel = Vec3.Zero; A.Fly = pin.Fly; A.OnGround = !pin.Fly; A.Mv = Vec3.Zero; sim.MoveActor(A, Vec3.Zero, false, dt); A.Pos = pin.P; };
            return sim;
        }

        /// <summary>观星门、楼门打破, 地面层(外院 + 一层)的黑甲兵与什长清掉, 跑到高功站到一层坛前(最多 90 秒)。</summary>
        static Sim EscortSim(int seed, Pin pin, out float t)
        {
            var sim = Start(seed, pin); var G = sim.Gx; var E = sim.GxEsc;
            sim.DamageStructure(G.Gate, 1e6f, sim.Player); sim.DamageStructure(G.Door, 1e6f, sim.Player);
            foreach (var e in G.Soldiers.Where(s => s.Floor <= 1)) sim.KillActor(e.A);
            foreach (var c in G.Cadre) if (c.Team == Team.Enemy && GuanxingPlan.FloorOf(c.Pos) <= 1) sim.KillActor(c);
            t = 0; for (; t < 90 && !(Fl(E.Priest.Pos) == 1 && Flat(E.Priest.Pos, E.Stand) < 3f); t += 1 / 60f) sim.Step(1 / 60f);
            return sim;
        }

        /// <summary>一层放一名敌方筑基修士(不算魔道小队, 普通 AI), 用来引高功开坛 / 看护法迎敌 / 看拆坛。</summary>
        static Actor Intruder(Sim sim, Vec3 at, bool tough)
        {
            var spec = new ActorSpec
            {
                Kind = "fighter", Name = "试探邪修", Team = Team.Enemy, Realm = tough ? 2 : 1, Stage = 2, Evil = true, Fly = false, HbR = .46f, Look = "fengyu",
                Loadout = Sects.LoadoutOf("fengyu"), Gongfa = Sects.GongfaOf("fengyu", 2), X = at.X, Y = 0, Z = at.Z,
                Ai = new AiState { Skill = .8f, Sense = true, CanFly = false, Want = 9, AtkMin = 1.6f, AtkMax = 2.9f, Aggr = 1f, DefP = .8f },
            };
            var A = sim.SpawnUnit(spec); A.Sect = "fengyu"; sim.EnsurePools(A); sim.ApplyRealm(A); sim.ResetActor(A); A.Pos = new Vec3(at.X, 0, at.Z); A.Fly = false; A.OnGround = true;
            return A;
        }

        [Fact]
        public void Start_places_the_altar_on_floor_1_and_spawns_priest_and_guard_outside_the_cadre()
        {
            var sim = GuanxingTests.NewSim(3); sim.StartFight(Sim.GxKind);
            var G = sim.Gx; var E = sim.GxEsc; Assert.NotNull(E);
            var site = sim.FuluSites.Single(s => !s.Temp);
            Assert.Same(E.Altar, site); Assert.Equal(Team.Player, site.Team); Assert.False(site.Yin); Assert.Equal(GxEscTune.Xiang, site.Xiang); Assert.Equal(1, Fl(site.Pos));
            Assert.Equal(FuluTune.Tier(false, GxEscTune.Xiang).Hp, site.S.MaxHp);
            Assert.Equal("longhu", E.Priest.Sect); Assert.Equal(2, E.Priest.Realm); Assert.True(E.Priest.Loadout.Zhaojiang && E.Priest.Loadout.Wulei);
            Assert.Equal("xuanyue", E.Guard.Sect); Assert.Equal(2, E.Guard.Realm); Assert.True(E.Guard.Loadout.Quan);
            Assert.All(new[] { E.Priest, E.Guard }, a => { Assert.Equal(Team.Player, a.Team); Assert.Equal("fighter", a.Kind); Assert.DoesNotContain(a, G.Cadre); Assert.DoesNotContain(a, G.Squad); Assert.Equal(0, Fl(a.Pos)); });
            // 再开一局: 坛不会摆出两座
            sim.StartFight(Sim.GxKind); Assert.Single(sim.FuluSites, s => !s.Temp && !s.Down);
        }

        [Fact]
        public void Priest_enters_floor_1_and_opens_the_altar_to_summon_troops()
        {
            var pin = new Pin { P = new Vec3(0, 0, GuanxingPlan.CZ1 + 40) };
            var sim = EscortSim(41, pin, out float t0); var E = sim.GxEsc; var Pr = E.Priest;
            _out.WriteLine($"高功到坛前用了 {t0:F1} 秒: {Pr.Pos}");
            Assert.Equal(1, Fl(Pr.Pos)); Assert.True(Flat(Pr.Pos, E.Stand) < 3f, "高功没到坛前: " + Pr.Pos);
            // 敌方修士摸进一层: 高功开坛召兵马(香火 1: 护坛兵 3、雷兵 2)
            var foe = Intruder(sim, new Vec3(4, 0, -4), true);
            int most = 0; bool onSite = false;
            for (int i = 0; i < 60 * 25; i++)
            {
                foe.Invuln = 1; foe.Hp = foe.MaxHp; sim.Step(1 / 60f);
                most = Math.Max(most, Pr.FlTroops.Count(x => !x.Dead)); if (Pr.FlAltarOn && Sim.FixedSiteOf(Pr) == E.Altar) onSite = true;
                Assert.Equal(1, Fl(Pr.Pos));      // 不上楼
            }
            var tier = FuluTune.Tier(false, GxEscTune.Xiang);
            _out.WriteLine($"开坛={onSite} 兵马最多 {most}");
            Assert.True(onSite, "高功没在一层的法坛开坛"); Assert.True(most >= tier.Shield + tier.Thunder - 1, "坛上兵马太少: " + most);
            Assert.True(Flat(Pr.Pos, E.Stand) < FuluTune.AltarLeash * .7f, "高功离坛太远: " + Pr.Pos);
        }

        [Fact]
        public void Guard_stays_by_the_priest_and_meets_an_enemy_coming_at_him()
        {
            var pin = new Pin { P = new Vec3(0, 0, GuanxingPlan.CZ1 + 40) };
            var sim = EscortSim(43, pin, out _); var E = sim.GxEsc; var Pr = E.Priest; var W = E.Guard;
            for (int i = 0; i < 60 * 8; i++) sim.Step(1 / 60f);
            Assert.Equal(1, Fl(W.Pos)); Assert.True(Flat(W.Pos, Pr.Pos) < GxEscTune.GuardTetherR + 2, "护法没守在高功身边: " + W.Pos + " / " + Pr.Pos);
            var foe = Intruder(sim, new Vec3(Pr.Pos.X - 16, 0, Pr.Pos.Z - 6), false); bool aimed = false; float closest = 99, out0 = 0, d0 = Flat(W.Pos, foe.Pos);
            for (int i = 0; i < 60 * 14; i++)
            {
                foe.Invuln = 1; foe.Hp = foe.MaxHp; sim.Step(1 / 60f);
                if (W.Target == foe) aimed = true; closest = MathF.Min(closest, Flat(W.Pos, foe.Pos)); out0 = MathF.Max(out0, Flat(W.Pos, Pr.Pos));
                Assert.True(Flat(W.Pos, Pr.Pos) < GxEscTune.GuardTetherR + 10, "护法追出去太远: " + W.Pos);
            }
            _out.WriteLine($"护法盯上={aimed} 离敌最近 {closest:F1} 米(起初 {d0:F1}) 离高功最远 {out0:F1} 米");
            Assert.True(aimed && out0 > 6 && closest < d0 - 5, "敌人靠近高功, 护法没迎上去");      // 风雨楼的人会放风筝: 只看护法迎了出去
            // 敌人走远了(出了只打的范围): 回到高功身边
            foe.Pos = new Vec3(-25, 0, -45); foe.Vel = Vec3.Zero; sim.KillActor(foe);
            for (int i = 0; i < 60 * 8; i++) sim.Step(1 / 60f);
            Assert.True(Flat(W.Pos, Pr.Pos) < GxEscTune.GuardTetherR, "没敌人了护法没回高功身边: " + W.Pos);
        }

        [Fact]
        public void Enemies_hit_the_altar_while_it_is_in_use()
        {
            var pin = new Pin { P = new Vec3(0, 0, GuanxingPlan.CZ1 + 40) };
            var sim = EscortSim(47, pin, out _); var E = sim.GxEsc; var Pr = E.Priest; float hp0 = E.Altar.S.Hp;
            var foe = Intruder(sim, new Vec3(GxEscTune.AltarAt.X + 2, 0, GxEscTune.AltarAt.Z - 12), true); bool used = false;      // 从坛的侧后方来(正面有高功和雷兵挡着剑)
            for (int i = 0; i < 60 * 30 && E.Altar.S.Hp >= hp0; i++) { foe.Invuln = 1; foe.Hp = foe.MaxHp; foe.Ling = foe.MaxLing; sim.Step(1 / 60f); if (E.Altar.User != null) used = true; }
            _out.WriteLine($"坛耐久 {E.Altar.S.Hp:F0}/{hp0:F0} 用过={used}");
            Assert.True(used); Assert.True(E.Altar.S.Hp < hp0, "敌方没拆正在用的坛(AiHitSite)");
        }

        [Fact]
        public void Allied_cavalry_guard_the_priest_on_floor_1_and_never_go_upstairs()
        {
            var pin = new Pin { P = new Vec3(0, 0, GuanxingPlan.CZ1 + 40) };
            var sim = Start(37, pin); var G = sim.Gx; var E = sim.GxEsc;
            sim.DamageStructure(G.Gate, 1e6f, sim.Player); sim.DamageStructure(G.Door, 1e6f, sim.Player);
            foreach (var e in G.Soldiers.Where(s => s.Floor <= 1)) sim.KillActor(e.A);      // 地面层(外院 + 一层)打下来了
            foreach (var c in G.Cadre) if (c.Team == Team.Enemy && GuanxingPlan.FloorOf(c.Pos) <= 1) sim.KillActor(c);
            var cav = G.Allies.Where(s => s.Role == GuanxingPlan.Role.Cavalry).ToList(); Assert.Equal(GxTune.AllyCavalry, cav.Count);
            for (int i = 0; i < 60 * 120; i++)
            {
                sim.Step(1 / 60f);
                Assert.All(cav, s => Assert.True(s.A.Dead || (s.Floor <= 1 && s.A.Pos.Y < GuanxingPlan.FloorY(2) - 1 && !(s.Climbing && s.StairI >= 1)), "骑兵上楼 / 挤楼梯了: " + s.A.Pos));
            }
            var Pr = E.Priest; Assert.Equal(1, Fl(Pr.Pos));
            var alive = cav.Where(s => !s.A.Dead).ToList();
            int near = alive.Count(s => s.Floor == 1 && Flat(s.A.Pos, Pr.Pos) < GxEscTune.CavR2 + 4);
            _out.WriteLine($"骑兵 {alive.Count} 骑, 在一层高功身边 {near}: " + string.Join(" ", alive.Select(s => $"f{s.Floor}{s.A.Pos}")));
            Assert.True(near >= alive.Count - 2, "骑兵没护在高功身边: " + string.Join(" ", alive.Select(s => $"f{s.Floor}{s.A.Pos}home{s.Home}")));
            Assert.DoesNotContain(alive, s => s.Floor == 0 && s.A.Pos.Z < GuanxingPlan.CZ1 && Flat(s.A.Pos, s.Home) < 3 && !GuanxingPlan.InTower(s.A.Pos.X, s.A.Pos.Z));      // 不在楼下发呆
        }

        [Fact]
        public void Squad_holds_the_summit_by_default_and_sends_nobody_down()
        {
            var pin = new Pin { P = new Vec3(0, 0, GuanxingPlan.CZ1 + 40) };
            var sim = EscortSim(51, pin, out _); var G = sim.Gx; var E = sim.GxEsc;
            for (int i = 0; i < 60 * 40; i++) sim.Step(1 / 60f);
            Assert.Empty(E.Raiders); Assert.False(E.RaidDone);
            Assert.All(G.Squad.Where(q => GuanxingPlan.Squad.First(d => d.Name == q.Name).Floor == 5), q => Assert.Equal(5, Fl(q.Pos)));
            // 主角上了观星台但离霍蚀远、台上魔道人多: 照样守着, 不派人
            var D = G.Deputy; pin.P = new Vec3(D.Pos.X + (D.Pos.X < 0 ? 24 : -24), GuanxingPlan.SummitY + .05f, D.Pos.Z + 20);
            for (int i = 0; i < 60 * 5; i++) sim.Step(1 / 60f);
            _out.WriteLine($"台上战力比 {E.Ratio:F2} 转仪={sim.GxChanneling}");
            Assert.True(sim.GxChanneling); Assert.Empty(E.Raiders); Assert.False(E.RaidDone);
        }

        [Fact]
        public void Squad_sends_two_down_at_the_priest_when_the_summit_cannot_hold()
        {
            var pin = new Pin { P = new Vec3(0, 0, GuanxingPlan.CZ1 + 40) };
            var sim = EscortSim(53, pin, out _); var G = sim.Gx; var E = sim.GxEsc; var Pr = E.Priest; var D = G.Deputy;
            pin.P = D.Pos + new Vec3(GxTune.ChannelR * .5f, .5f, 0); pin.Fly = true;      // 主角近身霍蚀: 他只好撒手 = 守不住
            float t = 0; for (; t < 15 && !E.RaidOn; t += 1 / 60f) sim.Step(1 / 60f);
            Assert.True(E.RaidOn, "顶楼守不住却没人出击");
            Assert.Equal(GxEscTune.RaidN, E.Raiders.Count); Assert.DoesNotContain(D, E.Raiders);
            Assert.Contains(E.Raiders, r => r.Name == "鸦七");
            Assert.Contains(sim.Script, b => b.Text.Contains("掀了他的坛"));
            var raiders = E.Raiders.ToList(); bool reached = false;
            for (int i = 0; i < 60 * 40 && !reached; i++)
            {
                sim.Step(1 / 60f);
                foreach (var r in raiders) if (!r.Dead && Fl(r.Pos) == 1 && Flat(r.Pos, Pr.Pos) < 25) reached = true;
            }
            _out.WriteLine($"出击 t={t:F1}s: {string.Join(",", raiders.Select(r => r.Name + "@" + r.Pos))} 到一层={reached} 发觉={E.RaidSeen}");
            Assert.True(reached, "出击的人没下到一层扑高功");
            for (int i = 0; i < 60 * 3; i++) sim.Step(1 / 60f);
            Assert.True(E.RaidSeen, "正道没发觉");
        }

        [Fact]
        public void Longer_jamming_tilts_the_far_sky_toward_evil()
        {
            var pin = new Pin { P = new Vec3(0, 0, GuanxingPlan.CZ1 + 40) };
            var sim = Start(61, pin); var G = sim.Gx; var S = sim.GxSkyS;
            for (int i = 0; i < 60 * 30; i++) sim.Step(1 / 60f);
            float e30 = sim.GxSkyResult;
            for (int i = 0; i < 60 * 30; i++) sim.Step(1 / 60f);
            float e60 = sim.GxSkyResult;
            _out.WriteLine($"干扰 30 秒 {e30:F3}, 60 秒 {e60:F3}, 掠空 {S.FlyN} 趟 音爆 {S.BoomN}");
            Assert.True(S.Jamming); Assert.True(e30 > 0 && e60 > e30 + .05f, "干扰越久应越偏邪道");
            Assert.InRange(e60, 60 * GxSkyTune.JamRate * .8f, 60 * GxSkyTune.JamRate * 1.05f);
            Assert.True(S.FlyN >= 1 && S.BoomN >= 1, "开战 60 秒还没有元婴掠空");
            // 霍蚀死了: 星枢复位, 交锋线推回正道一边
            sim.KillActor(G.Deputy);
            for (int i = 0; i < 60 * 10; i++) sim.Step(1 / 60f);
            Assert.False(S.Jamming); Assert.True(sim.GxSkyResult < e60 - .05f);
            // 胜负分出: 结果定住
            foreach (var q in G.Squad) if (!q.Dead) sim.KillActor(q);
            for (int i = 0; i < 30; i++) sim.Step(1 / 60f);
            Assert.True(G.Won); float r0 = sim.GxSkyResult;
            for (int i = 0; i < 60; i++) sim.Step(1 / 60f);
            Assert.Equal(r0, sim.GxSkyResult);
        }

        [Fact]
        public void Altar_held_by_the_priest_halves_the_jamming()
        {
            var pin = new Pin { P = new Vec3(0, 0, GuanxingPlan.CZ1 + 40) };
            var sim = EscortSim(67, pin, out _); var S = sim.GxSkyS;
            sim.Step(1 / 60f); Assert.True(S.Pressed); Assert.True(S.Jamming);
            float e0 = S.Edge; for (int i = 0; i < 60 * 10; i++) sim.Step(1 / 60f);
            Assert.InRange(S.Edge - e0, 10 * GxSkyTune.JamRate * GxSkyTune.AltarK * .9f, 10 * GxSkyTune.JamRate * GxSkyTune.AltarK * 1.1f);
        }

        [Fact]
        public void Flyover_leaves_and_returns_without_teleport_and_the_shockwave_hurts_nobody()
        {
            var pin = new Pin { P = new Vec3(0, 0, GuanxingPlan.CZ1 + 40) };
            var sim = Start(71, pin); var S = sim.GxSkyS;
            for (int i = 0; i < 60; i++) sim.Step(1 / 60f);
            sim.GxSkyFly(); int a = S.FlyA, d = S.FlyD; float t0 = S.FlyT0;
            Assert.InRange(a, 0, 2); Assert.InRange(d, 3, 4);
            foreach (int i in new[] { a, d })
            {
                Assert.True(sim.GxSkyPos(i, t0 + .001f).DistanceTo(sim.GxSkyHome(i, t0 + .001f)) < 1f, "起飞瞬移");
                float maxStep = 0, lowest = 1e9f; var prev = sim.GxSkyPos(i, t0);
                for (float t = t0 + .02f; t < t0 + GxSkyTune.FLY_DUR + .5f; t += .02f)
                {
                    var p = sim.GxSkyPos(i, t); maxStep = MathF.Max(maxStep, p.DistanceTo(prev)); prev = p;
                    lowest = MathF.Min(lowest, Flat(p, GuanxingPlan.TC));
                }
                _out.WriteLine($"元婴 {GxSkyTune.Names[i]}: 每 .02 秒最大位移 {maxStep:F1} 米, 离楼心最近 {lowest:F0} 米");
                Assert.True(maxStep < 15f, "掠空中瞬移: " + maxStep);
                Assert.True(lowest < GxSkyTune.FLY_OFF + GxSkyTune.FLY_LAG + 5, "没从楼顶掠过");
                float tEnd = t0 + GxSkyTune.FLY_DUR - .001f; Assert.True(sim.GxSkyPos(i, tEnd).DistanceTo(sim.GxSkyHome(i, tEnd)) < 1f, "没飞回原位");
            }
            // 音爆: 不伤人、不推人
            var snap = sim.Actors.Select(x => (x, x.Hp, x.Qi, x.Kb, x.Pos, x.Stagger)).ToList(); int b0 = S.BoomN;
            sim.GxSkyBoom();
            Assert.Equal(b0 + 1, S.BoomN);
            foreach (var (x, hp, qi, kb, pos, st) in snap) { Assert.Equal(hp, x.Hp); Assert.Equal(qi, x.Qi); Assert.Equal(kb, x.Kb); Assert.Equal(pos, x.Pos); Assert.Equal(st, x.Stagger); }
        }
    }
}
