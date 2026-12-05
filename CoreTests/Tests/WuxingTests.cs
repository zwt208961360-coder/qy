using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>基础五行诀第一步: 摄取 / 一次一种 / 放 / 附 / 四派的化 / 火的代价 / AI 同规则 / 凡人不会 / 同境界一致。</summary>
    public class WuxingTests
    {
        readonly Xunit.Abstractions.ITestOutputHelper _out;
        public WuxingTests(Xunit.Abstractions.ITestOutputHelper o) { _out = o; }
        const float Dt = 1f / 60;

        static (Sim sim, Actor p) W(string sect = "qingyun", int seed = 1)
        {
            var (sim, p, _) = H.World(seed);
            Sects.Apply(p, sect); sim.EnsurePools(p); sim.CalcStats(p);
            p.Pos = new Vec3(0, 0, 0); p.Yaw = 0; p.AimDir = new Vec3(0, 0, 1); p.Fly = false; p.OnGround = true; sim.UpdateBoxes(p);
            p.Hp = p.MaxHp; p.Ling = p.MaxLing; p.Qi = p.MaxQi;
            sim.Env.Destructible = true;
            return (sim, p);
        }

        static int _sid = 5000;
        static Structure Part(Sim sim, StructureKind k, string name, float x, float z, float hp = 300, float hw = 1.5f, float hd = .3f)
        {
            var s = new Structure { Id = _sid++, Kind = k, Name = name, X = x, Z = z, W = hw * 2, D = hd * 2, H = 4, Hp = hp, MaxHp = hp, State = StructState.Intact };
            s.Boxes.Add(new BoxCol(x, z, hw, hd, 0, 0, 4)); sim.Env.Structures.Add(s); sim.GridUpdate(s); return s;
        }

        static Loadout Bare() => new Loadout { Swords = 0, Orb = 0, Guard = false, Jade = false, Blink = false, Wave = false, Mist = false, Palm = false, Pofog = 0 };
        static Actor Dummy(Sim sim, float x, float z, Team team = Team.Enemy)
        {
            var d = H.Foe(sim, x, z, .7f, Bare()); d.Team = team; d.Qi = 0; d.MaxQi = 0; return d;
        }

        /// <summary>按帧推进; 钉住的人位置不动、一直僵直(不出手不举盾)。cond 成立就提前停。</summary>
        static void Run(Sim sim, float sec, Actor[] pin = null, Func<bool> cond = null)
        {
            pin = pin ?? new Actor[0]; var pos = pin.Select(a => a.Pos).ToArray();
            for (float t = 0; t < sec; t += Dt)
            {
                for (int i = 0; i < pin.Length; i++) { var a = pin[i]; a.Pos = pos[i]; a.Vel = Vec3.Zero; a.Kb = Vec3.Zero; a.Stagger = MathF.Max(a.Stagger, .2f); sim.UpdateBoxes(a); }
                sim.Step(Dt);
                if (cond != null && cond()) return;
            }
        }

        static WxSrc Src(Sim sim, Actor p, Wx el) => sim.WxSources(p).OrderBy(s => s.Dist).FirstOrDefault(s => s.El == el);

        static void Draw(Sim sim, Actor p, Wx el, params Actor[] pin)
        {
            var s = Src(sim, p, el); Assert.NotNull(s); p.Ling = p.MaxLing;
            Assert.True(sim.WxStartDraw(p, s), "draw " + el);
            Run(sim, s.Kind == WxSrcKind.Part && !s.Slow ? 1.0f : 1.8f, pin, () => p.WxDrawT <= 0);
            Run(sim, Dt * 2, pin);
            Assert.Equal(el, p.WxEl);
        }

        /// <summary>摆好五种来源: 窗(木) / 床弩(金) / 灯(火) / 井(水); 土 = 地面。</summary>
        static void Sources(Sim sim)
        {
            Part(sim, StructureKind.Wall, "窗·测试", -6, 3, 300);
            Part(sim, StructureKind.Workshop, "床弩·测试", 6, 3, 900);
            Part(sim, StructureKind.Lamp, "灯·测试", -6, -3, 200, .4f, .4f);
            Part(sim, StructureKind.Well, "井·测试", 6, -3, 400, .8f, .8f);
        }

        // ---------------- 五行妙诀 / 五行掌诀 ----------------
        static float SkillDmg(Sim sim, Actor p, bool beam)
        {
            p.BeamCd = 0; p.PalmCd = 0; p.Ling = p.MaxLing;
            var tgt = new Vec3(0, 1.2f, 20);
            bool ok = beam ? sim.FireSword(p, tgt, null, null, true) : sim.FireWave(p, tgt, null, true);
            Assert.True(ok, beam ? "妙诀" : "掌诀");
            var w = (beam ? p.Beams : p.Palms).First(x => x.State == WState.Fly);
            float d = w.Dmg; w.State = beam ? WState.Orbit : WState.Idle; return d;
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Miaojue_and_zhangjue_power_follows_the_energy_amount(bool beam)
        {
            var (sim, p) = W("wudu"); p.Loadout.Pofog = 1; p.Loadout.Palm = true; p.Loadout.Nianhua = false; sim.EnsurePools(p); sim.CalcStats(p);
            p.Gongfa.Clear(); sim.CalcStats(p);      // 去掉心法: 不算阴阳
            var X = sim.T.WX;
            sim.T.WX.On = false; float baseD = SkillDmg(sim, p, beam); sim.T.WX.On = true;
            float air = SkillDmg(sim, p, beam);      // 身前没有: 抽空气
            Assert.Equal(baseD * X.PowAir, air, 2);
            p.WxEl = Wx.Wood; p.WxForm = WxForm.Plain; p.WxN = 2; p.WxAmt = 1; p.WxHoldT = 10;
            float full = SkillDmg(sim, p, beam);
            Assert.Equal(baseD * X.PowFull, full, 2);
            Assert.Equal(Wx.None, p.WxEl);      // 整团吃掉
            p.WxEl = Wx.Wood; p.WxN = 1; p.WxAmt = .6f; p.WxHoldT = 10;
            Assert.Equal(baseD * sim.WxSkillPowK(.6f), SkillDmg(sim, p, beam), 2);
            Assert.True(full > baseD && air < baseD * .8f);
        }

        [Fact]
        public void Miaojue_carries_cast_nature_and_zhangjue_carries_imbue_nature()
        {
            // 妙诀·木 = 放木: 定身; 掌诀·木 = 附木: 缠(束缚)
            var (sim, p) = W("wudu"); p.Gongfa.Clear(); p.Loadout.Pofog = 1; p.Loadout.Palm = true; p.Loadout.Nianhua = false; sim.EnsurePools(p); sim.CalcStats(p);
            var d = Dummy(sim, 0, 8);
            p.WxEl = Wx.Wood; p.WxForm = WxForm.Plain; p.WxN = 1; p.WxAmt = 1; p.WxHoldT = 10; p.Lock = d; p.Ling = p.MaxLing;
            Assert.True(sim.FireSword(p, d.Chest, d, null, true));
            Run(sim, 1.5f, new[] { d }, () => d.RootT > 0);
            Assert.True(d.RootT > 0, "妙诀·木应定身");
            var (sim2, q) = W("wudu"); q.Gongfa.Clear(); q.Loadout.Pofog = 1; q.Loadout.Palm = true; sim2.EnsurePools(q); sim2.CalcStats(q);
            var e = Dummy(sim2, 0, 8);
            q.WxEl = Wx.Fire; q.WxForm = WxForm.Plain; q.WxN = 1; q.WxAmt = 1; q.WxHoldT = 10; q.Ling = q.MaxLing;
            Assert.True(sim2.FireWave(q, e.Chest, e, true));
            Run(sim2, 1.5f, new[] { e }, () => e.WxBurnT > 0);
            Assert.True(e.WxBurnT > 0 && e.WxBurnT <= sim2.T.WX.ScorchT + .01f, "掌诀·火 = 附火(灼)");
            // 阴的心法时长更长: 雾都(阴水)掌诀·雾 → 命中留雾; 风雨楼妙诀·雨 → 锁定变短更久
            var (sim3, r) = W("fengyu"); r.Loadout.Pofog = 1; r.Loadout.Nianhua = false; sim3.EnsurePools(r); sim3.CalcStats(r);
            var f = Dummy(sim3, 0, 8);
            r.WxEl = Wx.Water; r.WxForm = sim3.WxFormOf(r, Wx.Water); r.WxN = 1; r.WxAmt = 1; r.WxHoldT = 10; r.Lock = f; r.Ling = r.MaxLing;
            Assert.Equal(WxForm.Rain, r.WxForm);
            Assert.True(sim3.FireSword(r, f.Chest, f, null, true));
            Run(sim3, 1.5f, new[] { f }, () => f.WxRainT > 0);
            Assert.True(f.WxRainT > sim3.T.WX.RainLockT, "阴: 时长 ×YinLastK");
            Assert.Contains(sim3.WxZones, z => z.Kind == WxForm.Rain);
        }

        // ---------------- 摄取 ----------------
        [Fact]
        public void Draw_takes_part_durability_and_drawing_it_empty_breaks_it()
        {
            var (sim, p) = W();
            var win = Part(sim, StructureKind.Wall, "窗·测试", 0, 4, 300);
            Assert.Equal(Wx.Wood, Wuxing.OfPart(win));
            var s = sim.WxAimSource(p); Assert.NotNull(s); Assert.Equal(WxSrcKind.Part, s.Kind); Assert.Same(win, s.Part);      // 准星对着窗
            Assert.True(sim.WxStartDraw(p, s)); Assert.True(p.WxDrawT > 0);
            Run(sim, .5f); Assert.Equal(Wx.None, p.WxEl);       // 摄取要 .8 秒
            Assert.True(p.SwordCd > 0, "摄取中不能出飞剑");
            Run(sim, .4f); Assert.Equal(Wx.Wood, p.WxEl);
            float per = sim.T.WX.PartDmg * sim.StructRealmK(p);
            Assert.Equal(300 - per, win.Hp, 2);
            for (int i = 0; i < 5 && win.State != StructState.Destroyed; i++) { p.Ling = p.MaxLing; Assert.True(sim.WxStartDraw(p, Src(sim, p, Wx.Wood))); Run(sim, 1.2f, null, () => p.WxDrawT <= 0); }
            Assert.Equal(StructState.Destroyed, win.State);      // 摄空 = 打穿
        }

        [Fact]
        public void No_source_only_a_little_from_the_air()
        {
            var (sim, p) = W();
            p.Fly = true; p.OnGround = false; p.Pos = new Vec3(0, 30, 0); sim.UpdateBoxes(p);
            var L = sim.WxSources(p); Assert.Single(L); Assert.Equal(WxSrcKind.Air, L[0].Kind);
            Assert.Equal(Wx.Metal, L[0].El);      // 青云心法是金: 空气里摄到金
            Assert.Equal(WxSrcKind.Air, sim.WxAimSource(p).Kind);
            Assert.False(sim.WxStartDraw(p, null));
            sim.KeyWxDraw(p);
            for (int i = 0; i < 120; i++) { p.Pos = new Vec3(0, 30, 0); p.Vy = 0; sim.Step(Dt); }
            Assert.Equal(Wx.Metal, p.WxEl); Assert.Equal(sim.T.WX.AirAmt, p.WxAmt, 3);
            p.WxEl = Wx.None; p.WxN = 0; p.Gongfa.Clear();
            Assert.Equal(sim.T.WX.AirEl, sim.WxSources(p)[0].El);      // 没有五行心法: 得 AirEl
            // 没有分部件的地面: 土, 慢一倍, 不掉耐久
            var (sim2, q) = W(); var g = Src(sim2, q, Wx.Earth);
            Assert.NotNull(g); Assert.Equal(WxSrcKind.Ground, g.Kind); Assert.True(g.Slow);
            Assert.Equal(sim2.T.WX.DrawT * sim2.T.WX.SlowK, sim2.WxDrawTimeOf(q, g), 3);
            Assert.Null(Src(sim2, q, Wx.Water)); Assert.Null(Src(sim2, q, Wx.Fire));
        }

        [Fact]
        public void Only_one_element_at_a_time_and_it_fades()
        {
            var (sim, p) = W(); Sources(sim);
            Draw(sim, p, Wx.Wood); Assert.Equal(sim.T.WX.Uses[Wx.Wood], p.WxN);
            Draw(sim, p, Wx.Earth); Assert.Equal(Wx.Earth, p.WxEl); Assert.Equal(sim.T.WX.Uses[Wx.Earth], p.WxN);      // 换元素, 木散了
            Run(sim, sim.T.WX.HoldT + .5f); Assert.Equal(Wx.None, p.WxEl);      // 悬着太久就散
        }

        [Fact]
        public void Fire_costs_mana_while_held()
        {
            float Left(Wx el)
            {
                var (sim, p) = W(); Sources(sim); Draw(sim, p, el);
                p.Ling = 40; Run(sim, 2f); Assert.True(el == p.WxEl, $"{el} held={p.WxEl} ling={p.Ling}"); return p.Ling;
            }
            float fire = Left(Wx.Fire), metal = Left(Wx.Metal);
            Assert.True(metal - fire > sim2Drain() * 2 * .9f, $"fire={fire} metal={metal}");
            var (s3, q) = W(); Sources(s3); Draw(s3, q, Wx.Fire); q.Ling = 1; q.ManaLock = 3; Run(s3, 1f); Assert.Equal(Wx.None, q.WxEl);      // 法力耗尽就散
            static float sim2Drain() => Tuning.Default().WX.FireDrain;
        }

        // ---------------- 放 ----------------
        [Fact]
        public void Metal_needles_fly_straight_and_pierce()
        {
            var (sim, p) = W(); Sources(sim);
            var a = Dummy(sim, 0, 8); var b = Dummy(sim, 0, 12); p.Gongfa.RemoveAll(g => g.Id == "qingyun");
            Draw(sim, p, Wx.Metal, a, b);
            float ha = a.Hp, hb = b.Hp;
            Assert.True(sim.WxCast(p, a, a.Chest));
            var w = sim.Weapons.First(x => sim.WxTagOf(x) != null);
            Assert.Equal("金针", w.Name); Assert.Null(w.TgtAct);
            Run(sim, 1f, new[] { a, b });
            Assert.True(a.Hp < ha && b.Hp < hb, $"a {ha}->{a.Hp} b {hb}->{b.Hp}");
            Assert.DoesNotContain(w, sim.Weapons);      // 一次性
        }

        [Fact]
        public void Wood_vine_roots()
        {
            var (sim, p) = W(); Sources(sim); var a = Dummy(sim, 0, 9);
            Draw(sim, p, Wx.Wood, a); Assert.True(sim.WxCast(p, a, a.Chest));
            Run(sim, 1.2f, new[] { a }, () => a.RootT > 0);
            Assert.True(a.RootT > 0);
        }

        [Fact]
        public void Water_heals_self_or_ally()
        {
            var (sim, p) = W(); Sources(sim);
            var ally = Dummy(sim, 4, 0, Team.Player);
            Draw(sim, p, Wx.Water, ally);
            ally.Hp = ally.MaxHp * .4f; float h0 = ally.Hp;
            Assert.True(sim.WxCast(p, ally, ally.Chest));
            Run(sim, sim.T.WX.HealT + .2f, new[] { ally });
            Assert.True(ally.Hp - h0 >= ally.MaxHp * sim.T.WX.HealFrac * .95f, $"{h0}->{ally.Hp}");
            // 没给队友 = 给自己
            p.Hp = p.MaxHp * .4f; float s0 = p.Hp; p.WxEl = Wx.None; Draw(sim, p, Wx.Water, ally); Assert.True(sim.WxCast(p, null, p.Chest));
            Run(sim, sim.T.WX.HealT + .2f, new[] { ally }); Assert.True(p.Hp - s0 >= p.MaxHp * sim.T.WX.HealFrac * .9f);
        }

        [Fact]
        public void Fire_ignites_and_burns_without_invuln_but_not_the_wet()
        {
            var (sim, p) = W(); Sources(sim); var a = Dummy(sim, 0, 9); var b = Dummy(sim, 2.2f, 9);
            b.WxWetT = 30;
            Draw(sim, p, Wx.Fire, a, b); Assert.True(sim.WxCast(p, a, a.Chest));
            Run(sim, 1.5f, new[] { a, b }, () => a.WxBurnT > 0);
            Assert.True(a.WxBurnT > 0); float h = a.Hp; a.Invuln = 5;
            Run(sim, 1f, new[] { a, b });
            Assert.True(a.Hp < h - 1, "着火持续掉血(受击无敌挡不住)");
            Assert.True(b.WxBurnT <= 0, "湿的点不着");
        }

        [Fact]
        public void Earth_wall_is_cover_with_durability()
        {
            var (sim, p) = W(); Sources(sim); var a = Dummy(sim, 0, 15);
            Draw(sim, p, Wx.Earth, a); int n0 = sim.Env.Structures.Count;
            Assert.True(sim.WxCast(p, a, a.Chest));
            var wall = sim.Env.Structures.Last(); Assert.Equal(Wuxing.WallName, wall.Name); Assert.Equal(n0 + 1, sim.Env.Structures.Count);
            Assert.Same(wall, sim.StructureAt(new Vec3(0, 1, sim.T.WX.WallDist), .1f));
            Assert.Equal(sim.T.WX.WallHp * sim.StructRealmK(p), wall.MaxHp, 2);
            sim.Env.Destructible = false;      // 联机房间场景不可破坏, 土墙照样打得穿
            sim.DamageStructure(wall, wall.MaxHp * .5f, a); Assert.Contains(wall, sim.Env.Structures);
            sim.DamageStructure(wall, wall.MaxHp, a); Run(sim, Dt);
            Assert.DoesNotContain(wall, sim.Env.Structures); Assert.Null(sim.StructureAt(new Vec3(0, 1, sim.T.WX.WallDist), .1f));
            // 到时自己塌
            p.WxEl = Wx.None; Draw(sim, p, Wx.Earth, a); sim.WxCast(p, a, a.Chest); var w2 = sim.Env.Structures.Last();
            Run(sim, sim.T.WX.WallLife + .2f, new[] { a }); Assert.DoesNotContain(w2, sim.Env.Structures);
        }

        // ---------------- 附 ----------------
        static Weapon FireOne(Sim sim, Actor p, Actor tgt)
        {
            p.SwordCd = 0; var before = sim.Weapons.Where(x => x.State == WState.Fly).ToList();
            Assert.True(sim.FireSword(p, tgt.Chest, tgt, null));
            return sim.Weapons.First(x => x.State == WState.Fly && !before.Contains(x));
        }

        [Fact]
        public void Imbue_applies_to_next_attack_only()
        {
            foreach (var el in Wuxing.All)
            {
                var (sim, p) = W(); Sources(sim); var a = Dummy(sim, 0, 9);
                p.Gongfa.RemoveAll(g => g.Id == "qingyun");      // 白板金(不化剑芒)
                Draw(sim, p, el, a);
                Assert.Equal(WxForm.Plain, p.WxForm);
                Assert.True(sim.WxImbue(p)); Assert.Equal(el, p.WxPend);
                var w0 = FireOne(sim, p, a); var tag = sim.WxTagOf(w0); Assert.NotNull(tag); Assert.Equal(el, tag.El); Assert.Equal(Wx.None, p.WxPend);
                float dmg0 = w0.Dmg, pow0 = w0.AtkPow, sp0 = w0.Speed;
                a.Hp = a.MaxHp; float h = a.Hp; a.Invuln = 0;
                Run(sim, 1f, new[] { a }, () => a.Hp < h);
                Assert.True(a.Hp < h, el + " 没打中");
                switch (el)
                {
                    case Wx.Wood: Assert.True(a.Bind > 0, "缠"); break;
                    case Wx.Water: Assert.True(a.WxWetT > 0, "湿"); break;
                    case Wx.Fire: Assert.True(a.WxBurnT > 0, "灼"); break;
                }
                Run(sim, 1f, new[] { a });
                var w1 = FireOne(sim, p, a); Assert.Null(sim.WxTagOf(w1));      // 只管下一次
                if (el == Wx.Metal) Assert.Equal(sim.T.WX.SharpDmgK, dmg0 / w1.Dmg, 2);
                if (el == Wx.Metal) Assert.Equal(sim.T.WX.SharpWearK, pow0 / w1.AtkPow, 2);
                if (el == Wx.Earth) { Assert.Equal(sim.T.WX.HeavyWearK, pow0 / w1.AtkPow, 2); Assert.Equal(sim.T.WX.HeavySpeedK, sp0 / w1.Speed, 2); }
            }
        }

        [Fact]
        public void Heavy_knocks_back_and_wet_takes_more_metal()
        {
            var (sim, p) = W(); Sources(sim); var a = Dummy(sim, 0, 9);
            Draw(sim, p, Wx.Earth, a); sim.WxImbue(p); FireOne(sim, p, a);
            float h = a.Hp; bool kb = false;
            for (int i = 0; i < 60 && !kb; i++) { a.Pos = new Vec3(0, 0, 9); a.Kb = Vec3.Zero; a.Stagger = .2f; sim.UpdateBoxes(a); sim.Step(Dt); if (a.Hp < h) kb = a.Kb.Length > sim.T.WX.HeavyKb * .8f; }
            Assert.True(kb, "重: 击退更远");
            // 湿 × 金: 同一蓬金针, 湿的那个更疼
            var (s2, q) = W(); Sources(s2); q.Gongfa.RemoveAll(g => g.Id == "qingyun");
            var dry = Dummy(s2, -1.2f, 9); var wet = Dummy(s2, 1.2f, 9); wet.WxWetT = 30;
            Draw(s2, q, Wx.Metal, dry, wet); s2.WxCast(q, null, new Vec3(-1.2f, 1.15f, 9)); s2.WxCast(q, null, new Vec3(1.2f, 1.15f, 9));
            float d0 = dry.Hp, w0 = wet.Hp; Run(s2, 1f, new[] { dry, wet });
            Assert.Equal(s2.T.WX.WetMetalK, (w0 - wet.Hp) / (d0 - dry.Hp), 2);
        }

        // ---------------- 四派的化 ----------------
        [Theory]
        [InlineData("qingyun", Wx.Metal, WxForm.Jianmang)]
        [InlineData("wudu", Wx.Water, WxForm.Fog)]
        [InlineData("fengyu", Wx.Wood, WxForm.Wind)]
        [InlineData("fengyu", Wx.Water, WxForm.Rain)]
        [InlineData("xindeng", Wx.Fire, WxForm.Lamp)]
        public void Sect_transforms_its_element(string sect, Wx el, WxForm form)
        {
            var (sim, p) = W(sect); Sources(sim); var a = Dummy(sim, 0, 9); var ally = Dummy(sim, 3, 0, Team.Player);
            var src = Src(sim, p, el); Assert.Equal(sim.T.WX.DrawT * sim.T.WX.AffinityDrawK, sim.WxDrawTimeOf(p, src), 3);      // 摄得快
            Draw(sim, p, el, a, ally);
            Assert.Equal(form, p.WxForm); Assert.Equal(sim.T.WX.Uses[el] + sim.T.WX.AffinityUses, p.WxN);      // 多用一次
            // 别的行不化
            var other = el == Wx.Earth ? Wx.Wood : Wx.Earth; Assert.Equal(WxForm.Plain, sim.WxFormOf(p, other));
            ally.Hp = ally.MaxHp * .5f;
            switch (form)
            {
                case WxForm.Jianmang:
                    {
                        Assert.True(sim.WxCast(p, a, a.Chest)); var w = sim.Weapons.First(x => sim.WxTagOf(x) != null);
                        Assert.Equal("剑芒", w.Name); Assert.Same(a, w.TgtAct); Assert.Equal(sim.T.WX.NeedleRange * sim.T.WX.MangRangeK, w.Life, 2);
                        float h = a.Hp; Run(sim, 1f, new[] { a, ally }); Assert.True(a.Hp < h);
                        break;
                    }
                case WxForm.Fog: { int n = sim.MistN; Assert.True(sim.WxCast(p, a, a.Chest)); Assert.Equal(n + 1, sim.MistN); break; }
                case WxForm.Wind:
                    {
                        Assert.True(sim.WxCast(p, ally, ally.Chest)); Assert.True(ally.WxWindT > 0);
                        Assert.True(sim.WxImbue(p)); var w = FireOne(sim, p, a); Assert.Equal(WxForm.Wind, sim.WxTagOf(w).Form);
                        var w1 = FireOne(sim, p, a); Assert.Equal(sim.T.WX.WindSpeedK, w.Speed / w1.Speed, 2);
                        break;
                    }
                case WxForm.Rain:
                    {
                        Assert.True(sim.WxCast(p, a, a.Chest)); Assert.Contains(sim.WxZones, z => z.Kind == WxForm.Rain);
                        Run(sim, Dt * 2, new[] { a, ally }); Assert.True(a.Dis, "雨幕里看不清");
                        Assert.True(sim.WxImbue(p)); FireOne(sim, p, a); float h = a.Hp; a.Invuln = 0;
                        Run(sim, 1f, new[] { a, ally }, () => a.Hp < h); Assert.True(a.WxWetT > 0 && a.WxRainT > 0);
                        break;
                    }
                case WxForm.Lamp:
                    {
                        a.Pos = new Vec3(0, 0, 5); sim.UpdateBoxes(a);
                        float h0 = ally.Hp; Assert.True(sim.WxCast(p, p, p.Chest)); Assert.Contains(sim.WxZones, z => z.Kind == WxForm.Lamp);
                        Run(sim, 2f, new[] { a, ally });
                        Assert.True(ally.Hp > h0 + ally.MaxHp * sim.T.WX.LampHeal, "灯下队友回血"); Assert.True(a.WxLitT > 0, "照见");
                        Assert.True(a.WxBurnT <= 0, "灯火不烧人");
                        break;
                    }
            }
        }

        // ---------------- 规则 ----------------
        [Fact]
        public void Mortals_cannot_use_it()
        {
            var (sim, p) = W(); Sources(sim);
            var m = sim.CreateActor(new ActorSpec { Kind = "soldier", Name = "兵", Team = Team.Enemy, Realm = 0, X = 1, Z = 1, Loadout = Bare(), Ai = new AiState() });
            Assert.False(sim.WxCanUse(m));
            Assert.False(sim.WxStartDraw(m, Src(sim, m, Wx.Earth)));
            Run(sim, 3f); Assert.Equal(Wx.None, m.WxEl);
        }

        [Fact]
        public void Same_realm_same_effects()
        {
            var (sim, p) = W(); Sources(sim); var a = Dummy(sim, 0, 20);
            Actor Mk(string sect, float x) { var x1 = sim.CreateActor(new ActorSpec { Kind = "fighter", Name = sect, Team = Team.Player, Realm = 1, Stage = 2, X = x, Z = 0, Loadout = Sects.LoadoutOf(sect), Ai = new AiState() }); Sects.Apply(x1, sect); sim.CalcStats(x1); x1.Ling = x1.MaxLing; return x1; }
            var A = Mk("qingyun", -3); var B = Mk("wudu", 3);
            var g = Src(sim, A, Wx.Earth); Assert.Equal(sim.WxDrawTimeOf(A, g), sim.WxDrawTimeOf(B, Src(sim, B, Wx.Earth)), 4);
            foreach (var el in new[] { Wx.Wood, Wx.Earth, Wx.Fire }) Assert.Equal(sim.WxUsesOf(A, el), sim.WxUsesOf(B, el));
            // 同样的木藤与土墙(两人都不修木/土)
            foreach (var X in new[] { A, B }) { X.WxEl = Wx.Wood; X.WxN = 1; Assert.True(sim.WxCast(X, a, a.Chest)); }
            var vines = sim.Weapons.Where(w => sim.WxTagOf(w) != null).ToList(); Assert.Equal(2, vines.Count);
            Assert.Equal(vines[0].Dmg, vines[1].Dmg); Assert.Equal(vines[0].Speed, vines[1].Speed); Assert.Equal(vines[0].HomeT, vines[1].HomeT);
            int n0 = sim.Env.Structures.Count;
            foreach (var X in new[] { A, B }) { X.WxEl = Wx.Earth; X.WxN = 1; Assert.True(sim.WxCast(X, a, a.Chest)); }
            var walls = sim.Env.Structures.Skip(n0).ToList(); Assert.Equal(2, walls.Count); Assert.Equal(walls[0].MaxHp, walls[1].MaxHp);
            // 烧伤也一样
            var t1 = Dummy(sim, -10, 10); var t2 = Dummy(sim, 10, 10);
            sim.WxIgnite(t1, 3, sim.T.WX.BurnDps, A); sim.WxIgnite(t2, 3, sim.T.WX.BurnDps, B); Assert.Equal(t1.WxBurnDps, t2.WxBurnDps);
        }

        [Fact]
        public void Keybinds_are_free_and_net_mapped()
        {
            var t = new KeyBindTable();
            foreach (var id in new[] { "wx_draw", "wx_cast", "wx_imbue" }) { Assert.NotNull(KeyBindTable.Find(id)); foreach (var c in t.Codes(id)) Assert.Null(t.Conflict(id, c)); }
            string wire = System.IO.File.ReadAllText(System.IO.Path.Combine(H.Root(), "UnityProject", "Assets", "_Qingyun", "Net", "Pure", "WireTypes.cs"));
            foreach (var id in new[] { "wx_draw", "wx_cast", "wx_imbue" }) Assert.Contains("\"" + id + "\"", wire);
        }

        /// <summary>房间 3v3(AI 对 AI): 确实用了五行, 且从没在没摄取的情况下得到元素。</summary>
        [Fact]
        public void Ai_uses_wuxing_in_room_fights_and_never_from_nothing()
        {
            int draws = 0, uses = 0, bad = 0;
            foreach (var map in new[] { "plaza", "cloud" })
            {
                var prevEl = new Dictionary<Actor, Wx>(); var prevN = new Dictionary<Actor, int>();
                SectRoomBalanceTests.Fight(new[] { "qingyun", "fengyu", "wudu" }, new[] { "xindeng", "qingyun", "fengyu" }, map, 1, 3, 7, onStep: F =>
                {
                    foreach (var a in F)
                    {
                        prevEl.TryGetValue(a, out var e0); prevN.TryGetValue(a, out var n0);
                        if (a.WxEl != Wx.None && a.WxEl != e0 && a.WxDraws <= n0) bad++;
                        prevEl[a] = a.WxEl; prevN[a] = a.WxDraws;
                    }
                });
                foreach (var a in prevEl.Keys) { draws += a.WxDraws; uses += a.WxCasts + a.WxImbues + a.WxSkillFires; _out.WriteLine($"{map} {a.Sect}: 摄{a.WxDraws} 放{a.WxCasts} 附{a.WxImbues} 妙诀掌诀{a.WxSkillFires} 附中{a.WxImbueHits} 烧{a.WxBurnDealt:0} 回{a.WxHealed:0}"); }
            }
            Assert.Equal(0, bad);
            Assert.True(draws > 4, "draws=" + draws); Assert.True(uses > 4, "uses=" + uses);
        }
    }
}
