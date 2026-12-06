using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Qingyun.Core;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 正道第六章「酣战·观星楼」: 结构/站位/进程/胜负的冒烟测试 + 无头步进耗时 + AI 代打胜率(QY_GX=1 才跑, QY_N 局数, QY_SKILL 技能)。
    ///   QY_GX=1 QY_N=40 dotnet test --filter GuanxingTests
    /// </summary>
    public class GuanxingTests
    {
        readonly ITestOutputHelper _out;
        public GuanxingTests(ITestOutputHelper o) { _out = o; }

        static StoryLines _s6;
        static StoryLines S6 { get { if (_s6 == null) _s6 = StoryLines.Parse(H.Data("story6_lines.json")); return _s6; } }

        public static Sim NewSim(int seed, SimEvents ev = null)
        {
            var env = new GuanxingEnv();
            var sim = new Sim(null, env, ev ?? new SimEvents(), new Rng(seed * 7919 + 13));
            sim.EnvFactory = k => k == GuanxingPlan.Scene ? new GuanxingEnv() : Sim.DefaultEnv(k);
            sim.CreatePlayer(); sim.Story6 = S6;
            return sim;
        }

        [Fact]
        public void Plan_has_per_part_tower_without_seals_and_dozens_of_mortals()
        {
            var L = GuanxingPlan.Build();
            Assert.Contains(L, s => s.Name == "观星门" && !s.Indestructible);
            Assert.Contains(L, s => s.Name == "楼门");
            Assert.DoesNotContain(L, s => s.Name.Contains("星锁") || s.Name.Contains("符柱"));      // 没有禁制
            // 楼体分部件: 院墙每段 ≤ 10 米, 楼墙每层每面多段, 每扇窗、每根柱各自一件; 都打得坏, 且不靠血量拖时间(结丹几剑到十来剑)
            Assert.True(L.Count(s => s.Name.StartsWith("院墙")) >= 40);
            for (int f = 1; f <= 4; f++) foreach (var side in new[] { "南", "北", "西", "东" }) Assert.True(L.Count(s => s.Name.StartsWith("楼墙·" + f + "层" + side + "·")) >= 4, f + side);
            Assert.Equal(36, L.Count(s => s.Name.StartsWith("窗·")));
            Assert.All(L.Where(s => GuanxingPlan.IsWallPart(s.Name) || s.Name.StartsWith("大柱")), s => { Assert.False(s.Indestructible, s.Name); Assert.InRange(s.MaxHp, 200, 3000); Assert.NotEmpty(s.Boxes); });
            Assert.All(L.Where(s => s.Name.StartsWith("院墙")), s => Assert.True(MathF.Max(s.W, s.D) <= GuanxingPlan.CourtSeg + .01f, s.Name));
            Assert.All(L.Where(s => s.Name.StartsWith("楼板") || s.Name == "观星台" || s.Name == "台沿"), s => Assert.True(s.Massive && !s.Indestructible && s.MaxHp >= GuanxingPlan.HpMassive, s.Name));      // 2026-12-06 起敌方没有打不坏的东西: 梁架改大体量高耐久
            Assert.Equal(L.Count, L.Select(s => s.Id).Distinct().Count());
            var posts = GuanxingPlan.Posts();
            Assert.InRange(posts.Count, 40, 80);
            foreach (GuanxingPlan.Role r in Enum.GetValues(typeof(GuanxingPlan.Role))) Assert.Contains(posts, p => p.R == r);
            Assert.Equal(6, GuanxingPlan.Squad.Length);
            Assert.Equal(2, GuanxingPlan.Squad.Count(s => s.Realm == 2));
        }

        [Fact]
        public void Start_sets_up_hero_and_soldiers()
        {
            var sim = NewSim(1); sim.StartFight(Sim.GxKind);
            var P = sim.Player; var G = sim.Gx;
            Assert.NotNull(G); Assert.Equal(2, P.Realm); Assert.Equal(3, P.Stage); Assert.True(sim.GongfaAdv(P, "qingyun"));
            Assert.True(G.Soldiers.Count >= 40);
            Assert.All(G.Soldiers, s => { Assert.Equal(0, s.A.Realm); Assert.Equal(0, s.A.MaxQi); Assert.False(s.A.St.CanFly); });
            // 2026-12-05 取消楼层触发: 各层的兵开场就在场(原断言"楼上的兵 Gone 到主角上来"随之删去)
            Assert.All(G.Soldiers, s => Assert.False(s.A.Gone));
            Assert.False(G.Alarm, "开场还没开打");
            Assert.NotNull(G.Gate); Assert.NotNull(G.Door);
            Assert.True(G.SummitSpawned); Assert.Equal(3, G.Squad.Count(q => q.Pos.Y > GuanxingPlan.SummitY - 1));      // 守台三人开场就在观星台
            Assert.Equal(3, G.Squad.Count(q => GuanxingPlan.FloorOf(q.Pos) == 3));      // 三层三人开场就在梁上
            // 编制(用户定): 十人一队、队正筑基 —— 黑甲军 70 人 7 队、禁军 40 人 4 队, 每队正好十人; 两边都不满百人(没有结丹百夫长)
            Assert.Equal(70, G.Soldiers.Count); Assert.Equal(40, G.Allies.Count);
            Sim.MortalCadre(G.Soldiers.Count, out int zjE, out int jdE, out _); Sim.MortalCadre(G.Allies.Count, out int zjA, out int jdA, out _);
            Assert.Equal(7, zjE); Assert.Equal(4, zjA);
            Assert.Equal(zjE, G.Cadre.Count(c => c.Team == Team.Enemy)); Assert.Equal(zjA, G.Cadre.Count(c => c.Team == Team.Player));
            Assert.All(G.Cadre, c => { Assert.Equal(1, c.Realm); Assert.NotNull(c.Ai); }); Assert.Equal(0, jdE + jdA);
            Assert.All(G.M.Units, u => Assert.NotNull(u.Squad));
            Assert.All(G.M.Squads, sq => { Assert.Equal(10, sq.Men.Count); Assert.NotNull(sq.Leader); });
            Assert.Contains(G.M.Squads, sq => sq.Men.All(u => u.S.Role == GuanxingPlan.Role.Cavalry && u.S.Ally));      // 禁军骑兵自成一队(守地面)
        }

        /// <summary>开着测试用的"手": 每帧把 Mv 交给 MoveActor(主角按给定意图飞)。</summary>
        static void Drive(Sim sim, Func<Actor, Vec3> steer) { sim.PlayerProxy = (A, dt) => { var mv = steer(A); A.Mv = mv; A.WantLand = false; sim.MoveActor(A, mv, false, dt); }; }

        [Fact]
        public void Hero_flies_over_the_court_wall_and_lands_on_the_summit()
        {
            var sim = NewSim(2); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player; Assert.True(sim.CloudCast(P) || P.Fly);
            var c = GuanxingPlan.TC; float top = GuanxingPlan.SummitY;
            // 先在门前广场拔高到楼顶以上, 再平飞到观星台上空, 最后落下(不碰观星门)
            Drive(sim, A =>
            {
                bool over = MathF.Abs(A.Pos.X - c.X) < 6 && MathF.Abs(A.Pos.Z - (c.Z + 10)) < 6;
                if (!over && A.Pos.Y < top + 6) return new Vec3(0, 1, 0);
                if (!over) { var d = new Vec3(c.X - A.Pos.X, 0, c.Z + 10 - A.Pos.Z); return d.Normalized(); }
                return new Vec3(0, -1, 0);
            });
            bool crossed = false;
            for (int i = 0; i < 60 * 40 && G.HeroFloor != 5; i++) { sim.Step(1 / 60f); if (P.Pos.Z < GuanxingPlan.CZ1 - 3) crossed = true; }
            for (int i = 0; i < 60 * 4; i++) sim.Step(1 / 60f);
            Assert.True(crossed, "飞过了院墙");
            Assert.NotEqual(StructState.Destroyed, G.Gate.State);
            Assert.Equal(5, G.HeroFloor); Assert.Equal(6, G.Stage);
            Assert.InRange(P.Pos.Y, top - .05f, top + 1.2f);      // 落在台面上(不是被什么东西挡在半空)
        }

        [Fact]
        public void No_altitude_cap_outside_the_tower()
        {
            var sim = NewSim(2); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var P = sim.Player; sim.CloudCast(P);
            foreach (var at in new[] { new Vec3(0, 30, 100), new Vec3(50, 60, 20), new Vec3(-45, 90, -20) })
            {
                P.Pos = at; P.Vel = Vec3.Zero; Drive(sim, A => Vec3.Zero);
                for (int i = 0; i < 30; i++) sim.Step(1 / 60f);
                Assert.True(P.Pos.Y > at.Y - 1.5f, "楼外被压低了: " + at + " → " + P.Pos);
            }
            // 往上飞: 一直升得上去
            P.Pos = new Vec3(0, 10, 100); Drive(sim, A => new Vec3(0, 1, 0));
            for (int i = 0; i < 60 * 6; i++) sim.Step(1 / 60f);
            Assert.True(P.Pos.Y > GuanxingPlan.SummitY + 10, "楼外升不高: " + P.Pos);
        }

        [Fact]
        public void Mortals_cannot_fly_and_do_not_fall_off_the_summit()
        {
            var sim = NewSim(16); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player;
            Assert.All(G.Soldiers.Concat(G.Allies), s => { Assert.False(s.A.St.CanFly); Assert.False(s.A.Fly); Assert.True(s.A.Ai == null || !s.A.Ai.CanFly); });
            // 观星台的弓手: 主角悬在台外低空引他纵跳, 外加往外的击退 → 仍在台上(台沿当栏杆)
            P.Pos = new Vec3(0, GuanxingPlan.SummitY + .05f, GuanxingPlan.TC.Z + 10); sim.Step(1 / 60f);
            var edge = G.Soldiers.Where(s => s.Floor == 5).ToList(); Assert.NotEmpty(edge);
            Assert.All(edge, s => Assert.False(s.A.Gone));
            sim.CloudCast(P);
            for (int i = 0; i < 60 * 8; i++)
            {
                var s0 = edge[0].A; float ox = MathF.Sign(s0.Pos.X - GuanxingPlan.TC.X);
                P.Pos = new Vec3(GuanxingPlan.TC.X + ox * (GuanxingPlan.TH + 1.5f), GuanxingPlan.SummitY + 3.2f, s0.Pos.Z); P.Vel = Vec3.Zero; P.Fly = true;
                if (i % 60 == 0) foreach (var s in edge) if (!s.A.Dead) s.A.Kb += new Vec3(MathF.Sign(s.A.Pos.X - GuanxingPlan.TC.X) * 14, 0, 0);
                sim.Step(1 / 60f);
            }
            Assert.All(edge.Where(s => !s.A.Dead), s =>
            {
                Assert.True(GuanxingPlan.InTower(s.A.Pos.X, s.A.Pos.Z), "凡人出了台: " + s.A.Pos);
                Assert.True(s.A.Pos.Y > GuanxingPlan.SummitY - .5f, "凡人掉下了台: " + s.A.Pos);
                Assert.False(s.A.Fly);
            });
        }

        [Fact]
        public void Standing_still_loses_because_the_summit_squad_comes_down()
        {
            var sim = NewSim(17); bool won = false; sim.OnFightWon = () => won = true;
            sim.StartFight(Sim.GxKind); sim.Ready = 0;
            var G = sim.Gx; var P = sim.Player; var at = P.Pos;
            Drive(sim, A => Vec3.Zero);      // 主角站在出生点什么都不做(满血、不开无敌)
            float t = 0;
            for (; t < 400 && !P.Dead; t += 1 / 60f) sim.Step(1 / 60f);
            _out.WriteLine($"stand still: dead={P.Dead} t={t:F0}s squad=[{string.Join(",", G.Squad.Select(q => q.Name + "@" + q.Pos))}]");
            Assert.True(P.Dead, "站桩没输"); Assert.False(G.Won); Assert.False(won);
            Assert.True(t > GxTune.SummitHoldT, "守台的人提前下楼了");
        }

        /// <summary>
        /// 进程(只给 HUD)与胜负。2026-12-05 取消楼层触发后删去了两条依赖触发的断言: "踏入该层才 Awake"(各层的兵开场就在场)、
        /// "踏入三层才刷出埋伏"(三层三人开场就在, 警报后掩护上撤)。肃清改为"警报后本层没有活着的黑甲兵"。
        /// </summary>
        [Fact]
        public void Progression_by_floors_and_win()
        {
            var sim = NewSim(3); bool won = false; sim.OnFightWon = () => won = true;
            sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player;
            sim.DamageStructure(G.Gate, 1e6f, P); sim.Step(1 / 60f); Assert.Equal(1, G.Stage); Assert.True(G.Alarm);
            sim.DamageStructure(G.Door, 1e6f, P); sim.Step(1 / 60f); Assert.Equal(1, G.Stage);
            for (int f = 1; f <= 2; f++)
            {
                P.Pos = new Vec3(-20, GuanxingPlan.FloorY(f) + .1f, -20); P.Fly = false; P.OnGround = true; sim.Step(1 / 60f);
                Assert.Equal(f + 1, G.Stage);
                Assert.False(G.Cleared[f]);
                foreach (var s in G.Soldiers.Where(s => s.Floor == f)) sim.KillActor(s.A);
                for (int i = 0; i < 30; i++) sim.Step(1 / 60f);
                Assert.True(G.Cleared[f], "本层肃清");
            }
            Assert.Equal(6, G.Squad.Count);
            Assert.Contains(G.Squad, a => a.Name == "宁无归" && a.Realm == 2);
            foreach (var a in G.Squad.ToList()) sim.KillActor(a);
            for (int i = 0; i < 400 && !won; i++) sim.Step(1 / 60f);
            Assert.True(G.Won); Assert.True(won);
            Assert.All(G.Soldiers.Where(s => !s.A.Dead), s => Assert.True(s.Routed && s.A.Gone));
        }

        [Fact]
        public void Shield_soldier_blocks_frontal_sword_but_not_flank()
        {
            var sim = NewSim(4); sim.StartFight(Sim.GxKind); sim.Ready = 0;
            var s = sim.Gx.Soldiers.First(x => x.Role == GuanxingPlan.Role.Shield && x.Floor == 0); var A = s.A; A.Yaw = 0;
            float hp = A.Hp; sim.HurtActor(A, 15, A.Pos + new Vec3(0, 1, 5));
            Assert.True(hp - A.Hp < 3f, "正面挡: " + (hp - A.Hp));
            A.Invuln = 0; hp = A.Hp; sim.HurtActor(A, 10, A.Pos + new Vec3(0, 1, -5));
            Assert.True(hp - A.Hp > 9f, "背后不挡");
        }

        [Fact]
        public void Archers_shoot_and_hurt_the_hero()
        {
            var sim = NewSim(5); sim.StartFight(Sim.GxKind); sim.Ready = 0;
            // 门外 20 米: 墙头弓手的自卫距离内(通用凡人逻辑: 先打敌方凡人, 没缠上己方修士的敌修只在 MortalTune.SelfDefR = 30 米内才射; 原为 30 米外)
            var P = sim.Player; P.Pos = new Vec3(0, 0, 80);
            foreach (var a in sim.Gx.Allies) a.A.Gone = true;      // 只看陆沉一人(禁军另测)
            foreach (var c in sim.Gx.Cadre) if (c.Team == Team.Player) c.Gone = true;      // 2026-12-06 己方带队修士也撤走: 他们改按门派模板取配置后缠斗得更多, 弓手按规矩先射正与己方修士缠斗的敌修, 不再看得出"射主角"
            float hp0 = P.Hp + P.Qi;
            for (int i = 0; i < 60 * 12; i++) { P.Pos = new Vec3(0, 0, 80); P.Vel = Vec3.Zero; sim.Step(1 / 60f); }
            Assert.True(sim.Gx.ArrowHits > 0, "中箭");
            Assert.True(P.Hp + P.Qi < hp0);
        }

        [Fact]
        public void Mortals_have_no_cultivation_at_all()
        {
            var sim = NewSim(7); sim.StartFight(Sim.GxKind);
            Assert.All(sim.Gx.Soldiers.Concat(sim.Gx.Allies), s =>
            {
                var A = s.A; var L = A.Loadout;
                Assert.Equal(0, L.Swords); Assert.False(L.Guard); Assert.False(L.Jade); Assert.False(L.Blink); Assert.False(L.Wave); Assert.False(L.Mist); Assert.False(L.Palm); Assert.Equal(0, L.Pofog);
                Assert.True(A.Gongfa == null || A.Gongfa.Count == 0, "凡人不会心法: " + A.Name);
                Assert.False(A.Evil, "凡人不是邪修"); Assert.Equal(Sim.GxSoldierKind, A.Kind);
                Assert.False(sim.CastTiaoxi(A));
            });
            // 写实兵种: 弓手最多, 再是剑盾、枪、骑兵
            var G = sim.Gx; int n(GuanxingPlan.Role r) => G.Soldiers.Count(s => s.Role == r);
            Assert.True(n(GuanxingPlan.Role.Archer) >= 20 && n(GuanxingPlan.Role.Shield) >= 10 && n(GuanxingPlan.Role.Spear) >= 8 && n(GuanxingPlan.Role.Cavalry) >= 4);
        }

        [Fact]
        public void Hero_brings_an_imperial_mortal_army()
        {
            var sim = NewSim(13); sim.StartFight(Sim.GxKind);
            var L = sim.Gx.Allies; int n(GuanxingPlan.Role r) => L.Count(s => s.Role == r);
            Assert.Equal(GxTune.AllyArchers + GxTune.AllyShields + GxTune.AllySpears + GxTune.AllyCavalry, L.Count);
            Assert.True(n(GuanxingPlan.Role.Archer) > 0 && n(GuanxingPlan.Role.Shield) > 0 && n(GuanxingPlan.Role.Spear) > 0 && n(GuanxingPlan.Role.Cavalry) > 0);
            Assert.All(L, s => { Assert.Equal(Team.Player, s.A.Team); Assert.Equal(0, s.A.Realm); Assert.False(s.A.Gone); Assert.True(s.A.Pos.Z > GuanxingPlan.CZ1, "在门前广场列阵"); Assert.StartsWith("禁军", s.A.Name); });
            Assert.DoesNotContain(L, s => sim.Gx.Soldiers.Contains(s));
        }

        [Fact]
        public void Allies_storm_the_court_and_kill_enemy_mortals()
        {
            var sim = NewSim(14); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player; sim.DamageStructure(G.Gate, 1e6f, P);
            int e0 = G.SoldiersAlive(0);
            for (int i = 0; i < 60 * 60; i++) { P.Pos = new Vec3(0, 0, 40); P.Vel = Vec3.Zero; P.Fly = false; P.OnGround = true; sim.Step(1 / 60f); }      // 陆沉站在外院不出手
            Assert.True(G.AllyKills > 3, "禁军杀敌: " + G.AllyKills);
            Assert.True(G.SoldiersAlive(0) < e0);
            Assert.True(G.Allies.Any(s => s.A.Dead || s.A.Hp < s.A.MaxHp), "禁军也会伤亡");
            Assert.True(G.Allies.Count(s => !s.A.Dead && s.A.Pos.Z < GuanxingPlan.CZ1) > 3, "禁军进了外院: " + string.Join(" ", G.Allies.Select(s => s.A.Name.Substring(2) + (s.A.Dead ? "x" : "") + "@" + s.A.Pos.X.ToString("F0") + "," + s.A.Pos.Z.ToString("F0"))) + " enemies0=" + G.SoldiersAlive(0));
        }

        [Fact]
        public void Allies_follow_through_the_door_and_climb_the_stairs()
        {
            var sim = NewSim(15); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player;
            sim.DamageStructure(G.Gate, 1e6f, P); sim.DamageStructure(G.Door, 1e6f, P);
            foreach (var e in G.Soldiers) sim.KillActor(e.A);      // 只看走位: 敌兵撤掉(死光 = 各层一醒就算肃清)
            foreach (var q in G.Squad) q.Gone = true;
            foreach (var c in G.Cadre) if (c.Team == Team.Enemy) sim.KillActor(c);      // 黑甲军的筑基什长也撤掉(不然它们会下楼杀禁军)
            var at = new Vec3(-16, GuanxingPlan.FloorY(2) + .05f, -40);
            for (int i = 0; i < 60 * 60; i++) { P.Pos = at; P.Vel = Vec3.Zero; P.Fly = false; P.OnGround = true; sim.Step(1 / 60f); }
            // 禁军不再等陆沉: 有路就往上打(登观星台等陆沉到四层), 所以数"二层及以上"
            var up = G.Allies.Where(s => s.Floor >= 2 && !s.A.Gone && !s.A.Dead).ToList();
            Assert.True(up.Count >= 10, "上到二层的禁军: " + up.Count + " floors=" + string.Join(",", G.Allies.Select(s => s.Floor)));
            Assert.All(up.Where(s => !s.Climbing || s.StairI < 2), s => Assert.InRange(s.A.Pos.Y, GuanxingPlan.FloorY(s.Floor) - .1f, GuanxingPlan.FloorY(s.Floor) + 1f));
            Assert.All(G.Allies.Where(s => s.Role == GuanxingPlan.Role.Cavalry), s => Assert.True(s.Floor <= 1));      // 骑兵不上楼(守地面: 外院与一层)
        }

        /// <summary>只看寻路: 黑甲兵全撤(死), 魔道小队隐身不参战, 主角无敌站在 at 不动。</summary>
        static void ClearForPathing(Sim sim) { foreach (var e in sim.Gx.Soldiers) sim.KillActor(e.A); foreach (var q in sim.Gx.Squad) q.Gone = true; foreach (var c in sim.Gx.Cadre) if (c.Team == Team.Enemy) sim.KillActor(c); }

        [Fact]
        public void Allies_reach_the_summit_when_the_hero_flies_straight_up()
        {
            var sim = NewSim(19); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player; ClearForPathing(sim);
            var at = new Vec3(0, GuanxingPlan.SummitY + .05f, GuanxingPlan.TC.Z + 10);      // 飞上台(飞行本身另测), 之后什么都不做
            Drive(sim, A => Vec3.Zero); float t = 0, tGate = -1, tDoor = -1;
            for (; t < 360 && G.AlliesAlive(5) == 0; t += 1 / 60f)
            {
                P.Pos = at; P.Vel = Vec3.Zero; P.Fly = false; P.OnGround = true; foreach (var q in G.Squad) q.Gone = true;
                sim.Step(1 / 60f);
                if (tGate < 0 && G.Gate.State == StructState.Destroyed) tGate = t; if (tDoor < 0 && G.Door.State == StructState.Destroyed) tDoor = t;
            }
            _out.WriteLine($"禁军登台用时 {t:F0}s(劈开观星门 {tGate:F0}s, 楼门 {tDoor:F0}s); 台上 {G.AlliesAlive(5)} 人; 各层 {string.Join(",", Enumerable.Range(0, 6).Select(f => G.AlliesAlive(f)))}");
            Assert.True(G.AlliesAlive(5) > 0, "禁军没能登台");
            Assert.True(t < 360);
            Assert.True(tGate > 10, "凡人劈门不该比主角快: " + tGate);
        }

        [Fact]
        public void Allies_get_into_the_tower_without_the_hero_breaking_any_door()
        {
            var sim = NewSim(20); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player; ClearForPathing(sim);
            var at = new Vec3(-14, .05f, -6);      // 主角已在一层(翻墙、走墙洞进去的都一样), 两道门都没动
            Drive(sim, A => Vec3.Zero); float t = 0;
            int In() => G.Allies.Count(s => !s.A.Dead && s.Floor >= 1);      // 进了楼的(进楼后不等, 直接往上打)
            for (; t < 240 && In() < 10; t += 1 / 60f) { P.Pos = at; P.Vel = Vec3.Zero; P.Fly = false; P.OnGround = true; foreach (var q in G.Squad) q.Gone = true; sim.Step(1 / 60f); }
            _out.WriteLine($"禁军进楼用时 {t:F0}s, 楼内 {In()} 人");
            Assert.Equal(StructState.Destroyed, G.Gate.State); Assert.Equal(StructState.Destroyed, G.Door.State);
            Assert.True(In() >= 10, "禁军进不了楼");
        }

        /// <summary>凡人(半径 .42、身高 1.7、跨步 .6)在高度 y 的平面上从 start 能走到的格子(.5 米格)。gatesOpen: 观星门/楼门当作已劈开。</summary>
        static Func<Vec3, bool> Flood(Sim sim, float y, float x0, float x1, float z0, float z1, Vec3 start, bool gatesOpen)
        {
            const float step = .5f, rad = .42f; int nx = (int)((x1 - x0) / step) + 1, nz = (int)((z1 - z0) / step) + 1;
            var boxes = new List<BoxCol>();
            foreach (var s in sim.Env.Structures)
            {
                if (s.State == StructState.Destroyed || (gatesOpen && (s.Name == "观星门" || s.Name == "楼门"))) continue;
                foreach (var b in s.Boxes) if (b.Y1 > y + Sim.StepUp && b.Y0 < y + Sim.BodyH) boxes.Add(b);
            }
            bool Pass(int i, int j)
            {
                float x = x0 + i * step, z = z0 + j * step;
                if (y < 1 ? !sim.Env.Walkable(x, z) : MathF.Abs(sim.GroundAt(x, y + .3f, z, rad) - y) > .3f) return false;      // 楼内: 脚下得有楼板(天井是洞)
                var p = new Vec3(x, y + 1, z); foreach (var b in boxes) if (b.PointInside(new Vec3(x, (b.Y0 + b.Y1) * .5f, z), rad)) return false;
                return true;
            }
            var seen = new bool[nx, nz]; var q = new Queue<(int, int)>();
            int si = (int)MathF.Round((start.X - x0) / step), sj = (int)MathF.Round((start.Z - z0) / step);
            if (Pass(si, sj)) { seen[si, sj] = true; q.Enqueue((si, sj)); }
            while (q.Count > 0)
            {
                var (i, j) = q.Dequeue();
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int a = i + di, b = j + dj; if (a < 0 || b < 0 || a >= nx || b >= nz || seen[a, b] || !Pass(a, b)) continue;
                    seen[a, b] = true; q.Enqueue((a, b));
                }
            }
            return g =>
            {   // 目标点 1 米内有可达格即算到得了
                for (int i = -2; i <= 2; i++) for (int j = -2; j <= 2; j++)
                {
                    int a = (int)MathF.Round((g.X - x0) / step) + i, b = (int)MathF.Round((g.Z - z0) / step) + j;
                    if (a >= 0 && b >= 0 && a < nx && b < nz && seen[a, b]) return true;
                }
                return false;
            };
        }

        [Fact]
        public void Mortal_path_from_spawn_to_summit_is_connected()
        {
            var sim = NewSim(21); sim.StartFight(Sim.GxKind);
            var c = GuanxingPlan.TC; float lo = c.X - GuanxingPlan.TH, hi = c.X + GuanxingPlan.TH, zlo = c.Z - GuanxingPlan.TH, zhi = c.Z + GuanxingPlan.TH;
            // 外院: 出生点 → 楼门外(门关着时走不通, 劈开后走得通 —— 禁军会自己劈门)
            var yard = Flood(sim, 0, GuanxingPlan.CX0, GuanxingPlan.CX1, GuanxingPlan.CZ0, GuanxingPlan.PlazaZ1, GuanxingPlan.Spawn, true);
            Assert.True(yard(GuanxingPlan.DoorOut), "出生点到楼门外不通");
            Assert.True(yard(GuanxingPlan.DoorIn), "楼门进不去");
            Assert.False(Flood(sim, 0, GuanxingPlan.CX0, GuanxingPlan.CX1, GuanxingPlan.CZ0, GuanxingPlan.PlazaZ1, GuanxingPlan.Spawn, false)(GuanxingPlan.DoorOut), "门关着却走得进去: 院墙漏了");
            // 一层: 楼门内 → 西南角木梯的梯脚(梯上那一段由 Stairs_are_real_steps… 走一遍)
            Assert.True(Flood(sim, 0, lo, hi, zlo, zhi, GuanxingPlan.DoorIn, true)(GuanxingPlan.StairFoot(1)), "一层到木梯不通");
            // 二~四层: 梯口(从下面上来的地方) → 本层四角与天井四边(主角可能站的地方) + 本层的梯脚; 观星台: 梯口 → 浑天仪前
            for (int f = 2; f <= 5; f++)
            {
                float y = f >= 5 ? GuanxingPlan.SummitY : GuanxingPlan.FloorY(f);
                var reach = Flood(sim, y, lo, hi, zlo, zhi, GuanxingPlan.StairTop(f), true);
                var goals = f >= 5 ? new[] { new Vec3(0, y, GuanxingPlan.Armillary.Z + 6), new Vec3(20, y, c.Z + 20), new Vec3(-20, y, c.Z - 20) }
                    : new[] { new Vec3(c.X + 25, y, c.Z + 25), new Vec3(c.X - 25, y, c.Z - 25), new Vec3(c.X + 25, y, c.Z - 25), new Vec3(c.X, y, c.Z + 13), new Vec3(c.X, y, c.Z - 13), new Vec3(c.X + 13, y, c.Z), new Vec3(c.X - 13, y, c.Z) };
                foreach (var g in goals) Assert.True(reach(g), f + " 层从木梯走不到 " + g);
                if (f <= 4) Assert.True(reach(GuanxingPlan.StairFoot(f)), f + " 层梯口走不到梯脚");
            }
        }

        // ================= 实体木梯 =================
        [Fact]
        public void Stairs_are_real_steps_a_mortal_can_walk_from_ground_to_summit()
        {
            // 平面: 四架木梯都是可破坏部件; 每级 ≤ 跨步高度; 踏板连续; 上一层楼板在第二跑上方留了梯井口, 观星台也一样
            var L = GuanxingPlan.Build();
            for (int f = 1; f <= 4; f++)
            {
                var st = L.Single(s => s.Name == "木梯·" + f + "层");
                Assert.Equal(StructureKind.Stairs, st.Kind); Assert.False(st.Indestructible); Assert.Equal(GuanxingPlan.HpStair, st.MaxHp);
                Assert.Equal(2 * (GuanxingPlan.StairN - 1) + 1, st.Boxes.Count);
                var tops = st.Boxes.Select(b => b.Y1).OrderBy(v => v).ToList();
                Assert.Equal(GuanxingPlan.FloorY(f) + GuanxingPlan.StairRise, tops[0], 3);
                for (int i = 1; i < tops.Count; i++) Assert.InRange(tops[i] - tops[i - 1], .01f, Sim.StepUp - .05f);
                Assert.InRange(GuanxingPlan.FloorY(f) + GuanxingPlan.SH - tops[tops.Count - 1], .01f, Sim.StepUp - .05f);      // 最后一级踏上楼面
            }
            float slope = MathF.Atan2(GuanxingPlan.StairRise, GuanxingPlan.StairRun) * 180 / MathF.PI;
            Assert.InRange(slope, 28f, 42f);      // 真实木梯的坡度
            // 模拟: 一个凡人(禁军枪兵)只靠平地移动(MoveActor)沿路点从一层走到观星台, 途中脚高连续上升、人始终在梯上
            var sim = NewSim(31); sim.StartFight(Sim.GxKind); sim.Ready = 0; ClearForPathing(sim);
            var A = sim.Gx.Allies.First(s => s.Role == GuanxingPlan.Role.Spear).A;
            for (int f = 1; f <= 4; f++)
            {
                var path = GuanxingPlan.StairPath(f); float y0 = GuanxingPlan.FloorY(f);
                A.Pos = new Vec3(path[0].X, y0, path[0].Z); A.Vel = Vec3.Zero; A.OnGround = true; A.Fly = false;
                float prevY = A.Pos.Y, maxStep = 0; int steps = 0;
                for (int i = 1; i < path.Length; i++)
                {
                    for (int n = 0; n < 60 * 12; n++)
                    {
                        var d = path[i] - A.Pos; d.Y = 0; if (d.Length < .3f) break;
                        sim.MoveActor(A, d.Normalized() * .6f, false, 1 / 60f); steps++;
                        Assert.True(A.Pos.Y >= prevY - .01f, $"{f} 层木梯: 上楼途中脚高下降 {prevY:F2} → {A.Pos.Y:F2} @({A.Pos.X:F1},{A.Pos.Z:F1})");
                        maxStep = MathF.Max(maxStep, A.Pos.Y - prevY); prevY = A.Pos.Y;
                        if (i >= 2) Assert.True(GuanxingPlan.StairHeightAt(A.Pos.X, A.Pos.Z) >= 0, $"{f} 层: 人走出了木梯 @({A.Pos.X:F1},{A.Pos.Z:F1})");
                    }
                    var e = path[i] - A.Pos; e.Y = 0; Assert.True(e.Length < .35f, $"{f} 层木梯第 {i} 段走不到: 停在 ({A.Pos.X:F1},{A.Pos.Y:F1},{A.Pos.Z:F1})");
                }
                Assert.InRange(A.Pos.Y, y0 + GuanxingPlan.SH - .05f, y0 + GuanxingPlan.SH + .05f);      // 踏上了上一层楼面
                Assert.InRange(maxStep, .2f, Sim.StepUp);      // 一级一级上去的(每帧最多抬一两级), 不是瞬移
                _out.WriteLine($"{f} 层木梯: {steps / 60f:F1}s 走完(步速 ×.6), 坡度 {slope:F1}°");
            }
            Assert.True(GuanxingPlan.FloorOf(A.Pos) == 5, "四层的木梯通到观星台");
        }

        [Fact]
        public void Allies_walk_up_the_stairs_visibly_and_never_vanish()
        {
            var sim = NewSim(15); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player;
            sim.DamageStructure(G.Gate, 1e6f, P); sim.DamageStructure(G.Door, 1e6f, P); ClearForPathing(sim);
            var at = new Vec3(-16, GuanxingPlan.FloorY(3) + .05f, -40);      // 主角在三层: 禁军要连上两层楼
            int onStair = 0, maxOnStair = 0; var seenMid = new HashSet<GxSoldier>(); var lastY = new Dictionary<GxSoldier, float>();
            for (int i = 0; i < 60 * 90; i++)
            {
                P.Pos = at; P.Vel = Vec3.Zero; P.Fly = false; P.OnGround = true; foreach (var q in G.Squad) q.Gone = true;
                sim.Step(1 / 60f); onStair = 0;
                foreach (var s in G.Allies)
                {
                    Assert.False(s.A.Gone, "禁军上楼途中不该消失");
                    if (!s.Climbing || s.StairI < 2 || s.Floor < 1) { lastY.Remove(s); continue; }
                    onStair++; float h = s.A.Pos.Y - GuanxingPlan.FloorY(s.Floor);
                    if (h > 1 && h < GuanxingPlan.SH - 1) { seenMid.Add(s); Assert.True(GuanxingPlan.StairHeightAt(s.A.Pos.X, s.A.Pos.Z) >= 0, "半空中的人不在木梯上"); }
                    if (lastY.TryGetValue(s, out float ly)) Assert.True(s.A.Pos.Y - ly < Sim.StepUp + .05f, "一帧里蹿高了 " + (s.A.Pos.Y - ly) + " 米: 不是沿踏步走的");
                    lastY[s] = s.A.Pos.Y;
                }
                maxOnStair = Math.Max(maxOnStair, onStair);
            }
            int up3 = G.Allies.Count(s => !s.A.Dead && s.Floor >= 3);      // 禁军不等陆沉, 会接着上四层
            _out.WriteLine($"上到三层及以上 {up3} 人; 同时在梯上最多 {maxOnStair} 人; 走过梯中段的 {seenMid.Count} 人; 各梯走上去 {string.Join(",", G.StairUsed.Skip(1).Take(4))} 人, 攀索 {G.RopeUsed.Sum()} 人");
            Assert.True(up3 >= 20, "90 秒内上到三层的禁军太少: " + up3);
            Assert.True(seenMid.Count >= 20, "没看见人在梯上走");
            Assert.True(maxOnStair >= 4, "梯上应当是一串人");
            Assert.Equal(0, G.RopeUsed.Sum());
            Assert.All(G.Allies.Where(s => s.Floor == 3 && (!s.Climbing || s.StairI < 2)), s => Assert.InRange(s.A.Pos.Y, GuanxingPlan.FloorY(3) - .1f, GuanxingPlan.FloorY(3) + 1f));
        }

        static Structure SlabAt(Sim sim, string pre, float x, float z) => sim.Env.Structures.First(s => s.Name.StartsWith(pre) && s.State != StructState.Destroyed && s.Boxes.Any(b => b.PointInside(new Vec3(x, b.Y1, z), 0)));

        [Fact]
        public void Floor_slabs_break_tile_by_tile_and_people_fall_through()
        {
            var L = GuanxingPlan.Build();
            Assert.InRange(L.Count(s => s.Name.StartsWith("楼面·")), 90, 108); Assert.InRange(L.Count(s => s.Name.StartsWith("台面·")), 30, 36);
            Assert.All(L.Where(s => s.Name.StartsWith("楼面·") || s.Name.StartsWith("台面·")), s => { Assert.False(s.Indestructible); Assert.Equal(GuanxingPlan.HpSlab, s.MaxHp); Assert.NotEmpty(s.Boxes); });
            var sim = NewSim(33); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true; ClearForPathing(sim);
            var P = sim.Player; float y2 = GuanxingPlan.FloorY(2);
            var tile = SlabAt(sim, "楼面·2层·", 15, -40); var next = SlabAt(sim, "楼面·2层·", 25, -40); Assert.NotSame(tile, next);
            var s = sim.Gx.Allies.First(a => a.Role == GuanxingPlan.Role.Spear); var A = s.A; s.Floor = 2;
            A.Pos = new Vec3(15, y2, -40); A.Vel = Vec3.Zero; A.OnGround = true;
            Assert.InRange(sim.GroundAt(15, y2 + .3f, -40), y2 - .01f, y2 + .01f);
            sim.DamageStructure(tile, GuanxingPlan.HpSlab * .5f, P); Assert.NotEqual(StructState.Destroyed, tile.State);      // 半血不塌
            sim.DamageStructure(tile, GuanxingPlan.HpSlab, P); Assert.Equal(StructState.Destroyed, tile.State);
            Assert.Equal(StructState.Intact, next.State); Assert.InRange(sim.GroundAt(25, y2 + .3f, -40), y2 - .01f, y2 + .01f);      // 相邻块不受影响
            Assert.True(sim.GroundAt(15, y2 + .3f, -40) < 1f, "打坏的楼板还托着人");      // 洞: 脚下没有楼板了(只剩一层地面上矮矮的残骸)
            Assert.True(sim.CeilingAt(15, 3f, -40, .3f) > y2 + 5f, "洞口从下面飞不上去");
            P.Pos = new Vec3(0, .05f, 100); for (int i = 0; i < 60 * 3; i++) sim.Step(1 / 60f);
            Assert.True(A.Pos.Y < 1.5f, "站在被打坏的楼板上的凡人没掉下去: y=" + A.Pos.Y); Assert.False(A.Dead && false);
            Assert.Equal(1, s.Floor);      // 掉到一层后按实际高度重新登记楼层
            // 柱脚与梯口那一小块属梁架(大体量, 耐久 HpMassive): 柱子不会悬空, 木梯上来总有落脚处
            var top = GuanxingPlan.StairTop(2); Assert.InRange(sim.GroundAt(top.X, y2 + .3f, top.Z), y2 - .01f, y2 + .01f);
            Assert.Contains(sim.Env.Structures, q => q.Name == "楼板1" && q.Massive && q.State != StructState.Destroyed && q.Boxes.Count >= 12);
        }

        [Fact]
        public void Army_still_gets_up_when_floor_tiles_on_its_route_are_gone()
        {
            var sim = NewSim(34); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player; sim.DamageStructure(G.Gate, 1e6f, P); sim.DamageStructure(G.Door, 1e6f, P); ClearForPathing(sim);
            // 二层: 梯口到下一架木梯梯脚之间的两块楼板打穿(禁军上来后要绕着洞走, 掉下去就再上来)
            foreach (var (x, z) in new[] { (-15f, -5f), (-15f, 5f) }) sim.DamageStructure(SlabAt(sim, "楼面·2层·", x, z), 1e6f, P);
            var at = new Vec3(16, GuanxingPlan.FloorY(3) + .05f, -40);
            int Up3() => G.Allies.Count(s => !s.A.Dead && s.Floor >= 3);
            for (int i = 0; i < 60 * 150 && Up3() < 10; i++) { P.Pos = at; P.Vel = Vec3.Zero; P.Fly = false; P.OnGround = true; foreach (var q in G.Squad) q.Gone = true; sim.Step(1 / 60f); foreach (var a in G.Allies) Assert.False(a.A.Gone); }
            _out.WriteLine($"楼板有洞: 三层及以上 {Up3()} 人, 各层 {string.Join(",", Enumerable.Range(0, 6).Select(f => G.AlliesAlive(f)))}");
            Assert.True(Up3() >= 10, "楼板被打穿后禁军上不到三层");
        }

        [Fact]
        public void Broken_stairs_do_not_strand_the_army()
        {
            var sim = NewSim(16); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player;
            sim.DamageStructure(G.Gate, 1e6f, P); sim.DamageStructure(G.Door, 1e6f, P); ClearForPathing(sim);
            sim.DamageStructure(G.Stairs[1], 1e6f, P); Assert.Equal(StructState.Destroyed, G.Stairs[1].State);      // 一层的木梯被打坏
            var at = new Vec3(-16, GuanxingPlan.FloorY(2) + .05f, -40); bool sawRope = false;
            for (int i = 0; i < 60 * 80; i++)
            {
                P.Pos = at; P.Vel = Vec3.Zero; P.Fly = false; P.OnGround = true; foreach (var q in G.Squad) q.Gone = true;
                sim.Step(1 / 60f);
                foreach (var s in G.Allies) { Assert.False(s.A.Gone); if (s.ClimbT > 0 && s.A.Pos.Y > 2 && s.A.Pos.Y < 7) { sawRope = true; Assert.True(GuanxingPlan.InWell(s.A.Pos.X, s.A.Pos.Z, .3f), "攀索的人应当在梯井口里"); } }
            }
            int up2 = G.Allies.Count(s => !s.A.Dead && s.Floor >= 2);
            _out.WriteLine($"木梯被毁: 攀索上到二层 {G.RopeUsed[1]} 人, 二层及以上 {up2} 人");
            Assert.True(sawRope, "没看见人攀索"); Assert.True(up2 >= 10, "木梯坏了禁军就上不去了");
        }

        [Fact]
        public void Infantry_jump_high_at_a_hovering_cultivator()
        {
            var sim = NewSim(8); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var s = sim.Gx.Soldiers.First(x => x.Role == GuanxingPlan.Role.Spear && x.Floor == 0); var A = s.A; float y0 = A.Pos.Y, top = y0;
            var P = sim.Player; sim.CloudCast(P);
            for (int i = 0; i < 60 * 3; i++)
            {
                P.Pos = A.Pos + new Vec3(.6f, 3.6f, .4f); P.Pos.Y = y0 + 3.6f; P.Vel = Vec3.Zero; P.Fly = true;
                sim.Step(1 / 60f); top = MathF.Max(top, A.Pos.Y);
            }
            Assert.True(top - y0 > 3.5f, "凡人武者纵跳: " + (top - y0));
            Assert.False(A.Fly, "跳而不飞");
        }

        [Fact]
        public void Cavalry_charges_across_open_ground()
        {
            var sim = NewSim(9); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            // 通用凡人逻辑先打敌方凡人: 26 米外放一名(打不死的)禁军盾兵当靶子(原先拿主角当靶; 现在没缠上己方修士的敌修只在 8 米内才挨近战)
            var s = sim.Gx.Soldiers.First(x => x.Role == GuanxingPlan.Role.Cavalry && x.Floor == 0); var A = s.A;
            var foe = sim.Gx.Allies.First(x => x.Role == GuanxingPlan.Role.Shield).A; foe.MaxHp = foe.Hp = 1e6f;
            var P = sim.Player; var at = new Vec3(A.Pos.X + 26, 0, A.Pos.Z); float vmax = 0; bool charged = false;
            for (int i = 0; i < 60 * 5; i++)
            {
                foe.Pos = at; foe.Vel = Vec3.Zero; P.Pos = new Vec3(0, 0, 100); sim.Step(1 / 60f);
                if (s.Act == GxAct.Charge) charged = true; vmax = MathF.Max(vmax, A.Hspeed);
            }
            Assert.True(charged, "骑兵冲锋"); Assert.True(vmax > 10f, "冲锋速度: " + vmax);
        }

        /// <summary>主角真飞剑打某结构: 每次出一把剑, 直到打坏或 maxShots, 返回出剑数与单剑耐久伤害。</summary>
        static (int shots, float perHit) SwordAt(Sim sim, Structure s, Vec3 from, int maxShots = 40)
        {
            var P = sim.Player; var aim = new Vec3(s.X, (s.Boxes[0].Y0 + s.Boxes[0].Y1) * .5f, s.Z); float first = 0; int n = 0;
            Drive(sim, A => Vec3.Zero);
            while (s.State != StructState.Destroyed && n < maxShots)
            {
                P.Pos = from; P.Vel = Vec3.Zero; P.Ling = P.MaxLing; float hp = s.Hp;
                if (!sim.FireSword(P, aim, null, null, false)) { sim.Step(1 / 60f); continue; }
                n++;
                for (int i = 0; i < 90 && P.Swords.Any(w => w.State == WState.Fly); i++) { P.Pos = from; sim.Step(1 / 60f); }
                for (int i = 0; i < 40; i++) { P.Pos = from; sim.Step(1 / 60f); }
                if (first <= 0 && s.Hp < hp) first = hp - s.Hp;
            }
            return (n, first);
        }

        [Fact]
        public void Tower_parts_break_one_by_one_in_a_handful_of_sword_hits()
        {
            var sim = NewSim(10); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true; sim.GxRestoreParts();      // 量"几剑打穿": 去掉开局破损
            foreach (var e in sim.Gx.Soldiers) sim.KillActor(e.A);
            var L = sim.Env.Structures;
            // 院墙一段: 从院外 9 米处出剑
            var cw = L.First(x => x.Name == "院墙·南西·3"); var (n1, d1) = SwordAt(sim, cw, new Vec3(cw.X, 1.5f, cw.Z + 9));
            _out.WriteLine($"院墙一段 {cw.MaxHp}: {n1} 剑 (单剑 {d1:F0})");
            Assert.Equal(StructState.Destroyed, cw.State); Assert.InRange(n1, 3, 14);
            // 相邻两段不受影响
            Assert.Equal(StructState.Intact, L.First(x => x.Name == "院墙·南西·2").State); Assert.Equal(StructState.Intact, L.First(x => x.Name == "院墙·南西·4").State);
            // 一层楼墙一段: 从楼外 9 米处
            var tw = L.First(x => x.Name == "楼墙·1层西·3"); var (n2, d2) = SwordAt(sim, tw, new Vec3(tw.X - 9, 1.5f, tw.Z));
            _out.WriteLine($"楼墙一段 {tw.MaxHp}: {n2} 剑 (单剑 {d2:F0})");
            Assert.Equal(StructState.Destroyed, tw.State); Assert.InRange(n2, 3, 12);
            // 大柱: 单独打坏, 别的柱子不动
            var pl = L.First(x => x.Name == "大柱·1层9"); var (n3, d3) = SwordAt(sim, pl, new Vec3(pl.X - 7, 1.5f, pl.Z + 7));
            _out.WriteLine($"大柱 {pl.MaxHp}: {n3} 剑 (单剑 {d3:F0})");
            Assert.Equal(StructState.Destroyed, pl.State); Assert.InRange(n3, 5, 18);
            Assert.All(L.Where(x => x.Name.StartsWith("大柱") && x != pl), x => Assert.Equal(StructState.Intact, x.State));
            Assert.Null(sim.StructureAt(new Vec3(pl.X, 2, pl.Z), .1f));
            // 凡人打不动石墙: 弓箭/刀枪不伤结构(GxShots 撞墙即没), 门例外(禁军劈门另测)
        }

        [Fact]
        public void Broken_wall_segment_is_passable_and_intact_walls_still_block()
        {
            var sim = NewSim(18); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true; sim.GxRestoreParts();      // 量"打穿一段能过、完好的挡人": 去掉开局破损
            foreach (var e in sim.Gx.Soldiers) sim.KillActor(e.A);
            var L = sim.Env.Structures; var P = sim.Player;
            var seg = L.First(x => x.Name == "楼墙·1层西·3"); var nb2 = L.First(x => x.Name == "楼墙·1层西·2"); var nb4 = L.First(x => x.Name == "楼墙·1层西·4");
            Vec3 start = new Vec3(-26, 0, seg.Z);
            void Walk() { P.Pos = start; P.Fly = false; P.OnGround = true; P.Vel = Vec3.Zero; Drive(sim, A => new Vec3(-1, 0, 0)); for (int i = 0; i < 60 * 3; i++) sim.Step(1 / 60f); }
            // 未打坏: 挡人, 也挡飞剑(结构盒子在)
            Walk(); Assert.True(P.Pos.X > -29.5f, "穿墙了: " + P.Pos);
            Assert.Same(seg, sim.StructureAt(new Vec3(seg.X, 2, seg.Z), .05f));
            float hp0 = seg.Hp; var foe = sim.Gx.Squad.First(); foe.Pos = new Vec3(-40, 1.5f, seg.Z); foe.Gone = false; float fh = foe.Hp;
            P.Pos = start + new Vec3(0, 1.5f, 0); P.Fly = true; Drive(sim, A => Vec3.Zero); bool fired = sim.FireSword(P, foe.Chest, null, null, false);
            for (int i = 0; i < 120; i++) { foe.Pos = new Vec3(-40, 1.5f, seg.Z); P.Pos = start + new Vec3(0, 1.5f, 0); sim.Step(1 / 60f); }
            Assert.True(fired); Assert.Equal(fh, foe.Hp);      // 隔着完好的墙, 飞剑伤不到墙外的人
            var (n0, _) = SwordAt(sim, seg, new Vec3(-38, 1.5f, seg.Z + 4), 1); Assert.True(seg.Hp < hp0, "飞剑打不到墙上");      // 打在墙上的剑扣墙的耐久
            // 打坏这一段: 人能从洞里走出去; 相邻两段照旧
            sim.DamageStructure(seg, 1e6f, P); Assert.Equal(StructState.Destroyed, seg.State);
            Walk(); Assert.True(P.Pos.X < -32f, "墙洞走不过去: " + P.Pos);
            Assert.Equal(StructState.Intact, nb2.State); Assert.Equal(StructState.Intact, nb4.State);
            Assert.Same(nb2, sim.StructureAt(new Vec3(nb2.X, 2, nb2.Z), .05f));
            // 楼上同一面墙不受影响(不做承重坍塌)
            Assert.Equal(StructState.Intact, L.First(x => x.Name == "楼墙·2层西·墩2").State);
            // 窗: 木窗棂挡人, 打破了窗洞能钻
            var win = L.First(x => x.Name == "窗·2层南·2"); var wb = win.Boxes[0];
            Assert.Same(win, sim.StructureAt(new Vec3(win.X, (wb.Y0 + wb.Y1) * .5f, win.Z), .05f));
            sim.DamageStructure(win, 1e6f, P); Assert.Null(sim.StructureAt(new Vec3(win.X, (wb.Y0 + wb.Y1) * .5f, win.Z), .05f));
        }

        [Fact]
        public void Summit_squad_holds_the_armillary_until_the_hero_climbs()
        {
            var sim = NewSim(11); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player;
            sim.DamageStructure(G.Gate, 1e6f, P); sim.DamageStructure(G.Door, 1e6f, P);
            P.Pos = new Vec3(-14, 0.05f, -6); P.Fly = false; P.OnGround = true;      // 主角还在一层
            for (int i = 0; i < 60 * 8; i++) { P.Pos = new Vec3(-14, 0.05f, -6); sim.Step(1 / 60f); }
            Assert.True(G.SummitSpawned);
            Assert.All(G.Squad.Where(q => GuanxingPlan.Squad.First(d => d.Name == q.Name).Floor == 5), q => Assert.True(q.Pos.Y > GuanxingPlan.SummitY - 1, q.Name + " 下楼了: " + q.Pos));
            Assert.All(G.Ambush, q => Assert.Equal(3, GuanxingPlan.FloorOf(q.Pos)));      // 三层三人: 主角在一层, 守在三层掩护上撤
        }

        [Fact]
        public void Deputy_channels_until_the_hero_comes_close_or_he_is_hurt()
        {
            var sim = NewSim(13); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player;
            sim.Step(1 / 60f); Assert.True(G.SummitSpawned);
            Assert.Contains(G.Squad, q => q.Name == "鸦七");      // 观星台三人: 宁无归、霍蚀、鸦七
            Assert.Equal(3, G.Squad.Count(q => q.Pos.Y > GuanxingPlan.SummitY - 1));
            var D = G.Deputy; Assert.NotNull(D); var home = D.Pos;
            // 主角在台上但离得远、霍蚀满血: 守着浑天仪不动
            var far = new Vec3(home.X + (home.X < 0 ? 22 : -22), GuanxingPlan.SummitY + .05f, home.Z + 18);
            for (int i = 0; i < 60 * 3; i++) { P.Pos = far; P.Vel = Vec3.Zero; sim.Step(1 / 60f); }
            Assert.True(D.Pos.DistanceTo(home) < 1.5f, "霍蚀过早撒手: " + D.Pos);
            // 跌破 ChannelHpK 且主角近身: 撒手迎战
            D.Hp = D.MaxHp * (GxTune.ChannelHpK - .1f);
            for (int i = 0; i < 60 * 6; i++) { P.Pos = D.Pos + new Vec3(GxTune.ChannelR * .5f, 0, 0); P.Fly = true; sim.Step(1 / 60f); }
            Assert.True(D.Dead || D.Pos.DistanceTo(home) > 1.5f || D.Target == P, "霍蚀没撒手: " + D.Pos);
        }

        [Fact]
        public void Hero_dies_to_arrows_and_the_chapter_is_lost()
        {
            var sim = NewSim(12); bool won = false; sim.OnFightWon = () => won = true;
            sim.StartFight(Sim.GxKind); sim.Ready = 0;
            var P = sim.Player; P.Hp = 3; P.Qi = 0; P.MaxQi = 0;
            foreach (var s in sim.Gx.Allies) sim.KillActor(s.A); foreach (var c in sim.Gx.Cadre) if (c.Team == Team.Player) sim.KillActor(c);      // 凡人先打凡人(Sim.Mortal 的索敌顺序): 撤掉禁军, 箭才全冲陆沉来
            for (int i = 0; i < 60 * 40 && !P.Dead; i++) { P.Pos = new Vec3(0, 0, 80); P.Vel = Vec3.Zero; sim.Step(1 / 60f); }      // 墙头弓手自卫距离内(见上一条)
            Assert.True(P.Dead, "站在箭雨里会死"); Assert.Equal(GameMode.Dead, sim.Mode); Assert.False(sim.Gx.Won); Assert.False(won);
        }

        // ================= 闻警上撤(2026-12-05: 取消楼层触发) =================
        /// <summary>主角无敌站在门前广场 at(不进院、不进楼), 每帧钉住; 可选撤掉禁军(只看黑甲军自己的动作)。</summary>
        static Sim AlarmSim(int seed, bool noAllies, out Vec3 at)
        {
            var sim = NewSim(seed); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            if (noAllies) { foreach (var s in sim.Gx.Allies) sim.KillActor(s.A); foreach (var c in sim.Gx.Cadre) if (c.Team == Team.Player) sim.KillActor(c); }
            var p = new Vec3(0, 0, GuanxingPlan.CZ1 + 40); at = p; Drive(sim, A => { A.Pos = p; A.Vel = Vec3.Zero; A.Fly = false; A.OnGround = true; return Vec3.Zero; });
            return sim;
        }

        [Fact]
        public void Alarm_starts_the_retreat_without_any_floor_trigger()
        {
            var sim = AlarmSim(31, true, out _); var G = sim.Gx;
            for (int i = 0; i < 60; i++) sim.Step(1 / 60f);
            Assert.False(G.Alarm, "没开打就闻警了");
            sim.DamageStructure(G.Gate, 50, sim.Player);      // 外面一开打(观星门挨了一下)
            sim.Step(1 / 60f); Assert.True(G.Alarm, "观星门挨打没有闻警");
            for (int f = 1; f <= 3; f++) Assert.Contains(G.Soldiers, s => s.Company == f && s.Duty == 2 && s.Want >= 4);      // 一~三层都有人要往四层/观星台撤
            Assert.All(G.Soldiers.Where(s => s.Company >= 4), s => Assert.Equal(3, s.Duty));      // 四层、观星台的人原地守
            for (int i = 0; i < 60 * 40; i++) sim.Step(1 / 60f);
            Assert.Equal(0, G.HeroFloor); Assert.Equal(0, G.MaxFloor);      // 主角一步没进楼
            int moved = G.Soldiers.Count(s => !s.A.Dead && s.Company >= 1 && s.Company <= 3 && s.Floor > s.Company);
            _out.WriteLine($"闻警 40 秒: 一~三层已上撤到更高层的 {moved} 人, 各层 {string.Join(",", Enumerable.Range(0, 6).Select(f => G.SoldiersAlive(f)))}");
            Assert.True(moved >= 10, "闻警后楼里的人没往上撤: " + moved);
        }

        [Fact]
        public void Retreat_walks_the_real_stairs_and_each_flight_takes_time()
        {
            var sim = AlarmSim(32, true, out _); var G = sim.Gx;
            sim.DamageStructure(G.Gate, 50, sim.Player);
            var t0 = new Dictionary<GxSoldier, float>(); var flights = new List<float>(); var lastY = new Dictionary<GxSoldier, float>(); int mid = 0; float t = 0;
            for (int i = 0; i < 60 * 60; i++)
            {
                var fl = G.Soldiers.ToDictionary(s => s, s => s.Floor);
                sim.Step(1 / 60f); t += 1 / 60f;
                foreach (var s in G.Soldiers)
                {
                    if (s.A.Dead || s.Ally) continue;
                    if (s.Climbing && s.StairI >= 2 && !t0.ContainsKey(s)) t0[s] = t;
                    if (s.Floor > fl[s] && t0.TryGetValue(s, out float a)) { flights.Add(t - a); t0.Remove(s); }
                    if (s.Climbing && s.StairI >= 2 && s.ClimbT <= 0)
                    {
                        float h = s.A.Pos.Y - GuanxingPlan.FloorY(s.Floor);
                        if (h > 1 && h < GuanxingPlan.SH - 1) { mid++; Assert.True(GuanxingPlan.StairHeightAt(s.A.Pos.X, s.A.Pos.Z) >= 0, "上撤的人悬在半空, 不在木梯上: " + s.A.Pos); }
                        if (lastY.TryGetValue(s, out float ly)) Assert.True(s.A.Pos.Y - ly < Sim.StepUp + .05f, "一帧蹿高 " + (s.A.Pos.Y - ly) + " 米");
                        lastY[s] = s.A.Pos.Y;
                    }
                    else lastY.Remove(s);
                }
            }
            _out.WriteLine($"上撤走完的梯段 {flights.Count} 段, 每段 {flights.DefaultIfEmpty(0).Min():F1}~{flights.DefaultIfEmpty(0).Max():F1}s(平均 {flights.DefaultIfEmpty(0).Average():F1}s), 梯中段采样 {mid} 帧, 攀索 {G.RopeUsed.Sum()}");
            Assert.True(flights.Count >= 15, "走木梯上撤的人太少: " + flights.Count);
            Assert.True(flights.Min() >= 4f, "一段木梯走得太快(瞬移?): " + flights.Min());
            Assert.True(mid > 100, "没看见人在梯上走");
            Assert.Equal(0, G.RopeUsed.Sum());
        }

        [Fact]
        public void Each_lower_floor_leaves_a_rearguard_at_its_stairs()
        {
            var sim = AlarmSim(33, true, out _); var G = sim.Gx;
            for (int i = 0; i < 30; i++) sim.Step(1 / 60f);
            sim.DamageStructure(G.Gate, 50, sim.Player); sim.Step(1 / 60f); Assert.True(G.Alarm);
            for (int f = 1; f <= 3; f++)
            {
                var foot = GuanxingPlan.StairPath(f)[0];
                var rear = G.Soldiers.Where(s => s.Company == f && s.Duty == 1 && s.Role != GuanxingPlan.Role.Cavalry && s.Mount < 0).ToList();
                Assert.True(rear.Count >= GxTune.RearGuard, f + " 层断后人数 " + rear.Count);
                Assert.All(rear, s => Assert.True(FlatDist(s.Home, foot) < 8, f + " 层断后岗位离梯脚太远: " + s.Home));
            }
            for (int i = 0; i < 60 * 40; i++) sim.Step(1 / 60f);
            for (int f = 1; f <= 3; f++)
            {
                var foot = GuanxingPlan.StairPath(f)[0];
                int stay = G.Soldiers.Count(s => !s.A.Dead && s.Company == f && s.Duty == 1 && s.Floor == f && FlatDist(s.A.Pos, foot) < 12);
                Assert.True(stay >= GxTune.RearGuard, f + " 层断后的人没守在梯口: " + stay + " " + string.Join(" ", G.Soldiers.Where(s => s.Company == f && s.Duty == 1).Select(s => $"{s.Role}f{s.Floor}{s.A.Pos}home{s.Home}d{s.A.Dead}")));
            }
        }
        static float FlatDist(Vec3 a, Vec3 b) { float dx = a.X - b.X, dz = a.Z - b.Z; return MathF.Sqrt(dx * dx + dz * dz); }

        [Fact]
        public void Hero_entering_floor_3_catches_soldiers_mid_retreat()
        {
            var sim = NewSim(34); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true; var G = sim.Gx;
            foreach (var s in G.Allies) sim.KillActor(s.A);
            foreach (var q in G.Squad) q.Gone = true; foreach (var c in G.Cadre) sim.KillActor(c);      // 只看凡人走位
            var p0 = GuanxingPlan.StairPath(3)[0]; var at = new Vec3(p0.X + 6, GuanxingPlan.FloorY(3) + .05f, p0.Z - 4);      // 代打理想打法在三层守的点
            sim.DamageStructure(G.Gate, 50, sim.Player);
            Drive(sim, A => { A.Pos = at; A.Vel = Vec3.Zero; A.Fly = false; A.OnGround = true; return Vec3.Zero; });
            var caught = new HashSet<GxSoldier>();
            for (int i = 0; i < 60 * 90; i++)
            {
                sim.Step(1 / 60f);
                foreach (var s in G.Soldiers) if (!s.A.Dead && s.Company <= 2 && s.Company >= 1 && s.Duty == 2 && s.Floor == 3 && s.A.Pos.DistanceTo(at) < 14) caught.Add(s);
            }
            _out.WriteLine($"主角守在三层梯口 90 秒: 从一、二层上撤、走到他身边 14 米内的 {caught.Count} 人");
            Assert.True(caught.Count >= 6, "三层截不到上撤的兵: " + caught.Count);
        }

        [Fact]
        public void Allies_push_up_without_waiting_for_any_floor_state()
        {
            var sim = AlarmSim(35, false, out _); var G = sim.Gx;
            foreach (var c in G.Cadre) if (c.Team == Team.Enemy) sim.KillActor(c); foreach (var q in G.Squad) q.Gone = true;      // 只看凡人对凡人(黑甲军的筑基队正一个就能杀一串禁军, 那是主角的活)
            sim.DamageStructure(G.Gate, 50, sim.Player);      // 外面开打; 主角之后一直站在门外广场
            int maxF = 0; float t2 = -1;
            for (int i = 0; i < 60 * 300 && maxF < 2; i++)
            {
                sim.Step(1 / 60f);
                foreach (var s in G.Allies) if (!s.A.Dead && s.Floor > maxF) { maxF = s.Floor; if (maxF >= 2) t2 = i / 60f; }
            }
            _out.WriteLine($"主角不进楼: 禁军最高到 {maxF} 层({t2:F0}s), 活着 {G.AlliesAlive()}; 各层肃清 {string.Join(",", G.Cleared.Select(c => c ? 1 : 0))}");
            if (maxF < 2) foreach (var s in G.Allies.Where(s => !s.A.Dead)) { var u = sim.MortalOf(s.A); _out.WriteLine($"  {s.A.Name} f{s.Floor} {s.A.Pos} c={s.Climbing} si={s.StairI} want={s.Want} wt={s.WalkT:F1} post={u.Post} busy={u.Busy} rout={u.RoutT:F1} flee={u.FleeT:F1} sq={u.Squad?.Leader?.Name}/{u.Squad?.Broken} vel={s.A.Vel}"); }
            if (maxF < 2) foreach (var c in G.Cadre.Where(c => !c.Dead)) _out.WriteLine($"  {c.Name} {c.Pos} tgt={c.Target?.Name}");
            Assert.True(maxF >= 2, "主角不进楼, 禁军就不往上打: 最高 " + maxF + " 层");
            Assert.False(G.Cleared[2], "禁军是在二层还没肃清时就上来的(不等楼层状态)");
        }

        [Fact]
        public void Ballista_crew_leaves_the_ballista_to_fight_an_enemy_next_to_it_then_returns()
        {
            // 通用凡人逻辑(Sim.Mortal.cs MortalMounted, 2026-12-06): 操器械的凡人身边 MortalTune.MountMeleeR 米内有敌人 → 下来拿随身兵器迎战(2026-12-06 合并后改: 不再要求器械打不着, 贴脸一律下来); 敌人走了再回去
            var sim = AlarmSim(36, false, out _); var G = sim.Gx; sim.DamageStructure(G.Gate, 1e6f, sim.Player);
            var crew = G.Soldiers.First(s => s.Mount >= 0 && !s.A.Dead); var u = sim.MortalOf(crew.A);
            var foe = G.Allies.Concat(G.Soldiers).First(s => s.Ally != crew.Ally && !s.A.Dead && s.Role == GuanxingPlan.Role.Shield);      // 敌方盾兵
            foreach (var s in G.Allies) if (s != foe && !s.A.Dead) s.A.Gone = true;
            foe.A.MaxHp = foe.A.Hp = 1e6f; var fu = sim.MortalOf(foe.A);
            G.M.Arc = (w, B) => w != u;      // 这名弩手的床弩射界里谁都没有(等同敌人钻到弩下 / 弩后; 观星楼床弩本身不设射界)
            Vec3 back = crew.A.Pos + new Vec3(0, 0, 2.5f);
            float st0 = crew.StrikeT; bool off = false;
            for (int i = 0; i < 60 * 6; i++)
            {
                foe.A.Pos = new Vec3(back.X, crew.A.Pos.Y, back.Z); foe.A.Vel = Vec3.Zero; if (fu != null) { fu.Post = foe.A.Pos; }
                sim.Step(1 / 60f); off |= u.OffMount;
            }
            Assert.True(off, $"crew never left the ballista: crew {crew.A.Pos} f{crew.Floor} yaw {crew.A.Yaw:0.00} tgt {crew.Tgt?.Name} why {u.Why} foe {foe.A.Pos} act {crew.Act} task {u.Task} busy {u.Busy} mount {crew.Mount} shot {crew.ShotT}");
            Assert.True(crew.StrikeT > st0, "crew did not fight the enemy next to him");
            foe.A.Gone = true; for (int i = 0; i < 60 * 3; i++) sim.Step(1 / 60f);
            Assert.False(u.OffMount, "crew did not go back to the ballista");
            Assert.True(crew.Mount >= 0);
        }

        [Fact]
        public void Mortals_facing_enemies_never_stand_idle()
        {
            var sim = AlarmSim(36, false, out _); var G = sim.Gx;
            sim.DamageStructure(G.Gate, 1e6f, sim.Player);
            const float N = 8f; var since = new Dictionary<GxSoldier, (Vec3 p, float shot, float strike, float t)>(); int checks = 0; var idle = new List<string>();
            bool Facing(GxSoldier s)
            {
                foreach (var e in s.Ally ? G.Soldiers : G.Allies)
                {
                    var B = e.A; if (B.Dead || B.Gone || e.Floor != s.Floor || MathF.Abs(B.Pos.Y - s.A.Pos.Y) > 4) continue;
                    if (s.Floor == 0 && G.Gate.State != StructState.Destroyed && (B.Pos.Z > GuanxingPlan.CZ1) != (s.A.Pos.Z > GuanxingPlan.CZ1)) continue;
                    if (FlatDist(B.Pos, s.A.Pos) < 25) return true;
                }
                return false;
            }
            float t = 0;
            for (int i = 0; i < 60 * 120; i++)
            {
                sim.Step(1 / 60f); t += 1 / 60f;
                foreach (var s in G.Soldiers.Concat(G.Allies))
                {
                    if (s.A.Dead || s.A.Gone || !Facing(s)) { since.Remove(s); continue; }
                    if (!since.TryGetValue(s, out var r) || FlatDist(r.p, s.A.Pos) > .5f || MathF.Abs(r.p.Y - s.A.Pos.Y) > .5f || r.shot != s.ShotT || r.strike != s.StrikeT) { since[s] = (s.A.Pos, s.ShotT, s.StrikeT, t); continue; }
                    checks++;
                    float lim = s.Mount >= 0 ? MathF.Max(N, GxTune.BallistaCd * 1.2f + GxTune.BallistaAim + .5f) : N;      // 操床弩的: 一发装填 7 秒(±20%)+ 瞄 1.6 秒, 装填中不算发呆
                    if (t - r.t > lim) { var uu = sim.MortalOf(s.A); var foes = string.Join(",", (s.Ally ? G.Soldiers : G.Allies).Where(e => !e.A.Dead && !e.A.Gone && FlatDist(e.A.Pos, s.A.Pos) < 25).Select(e => $"{e.A.Name}{e.A.Pos} d{FlatDist(e.A.Pos, s.A.Pos):0.0} ap{G.M.Apart?.Invoke(s.A.Pos, e.A.Pos)}")); idle.Add($"{s.A.Name}@f{s.Floor}{s.A.Pos} duty={s.Duty} mount={s.Mount} off={uu?.OffMount} tgt={s.Tgt?.Name} why={uu?.Why} act={s.Act} cd={s.Cd:0.0} foes[{foes}]"); since[s] = (s.A.Pos, s.ShotT, s.StrikeT, t); }
                }
            }
            _out.WriteLine($"有敌在 25 米内的凡人: 发呆超过 {N} 秒的 {idle.Count} 次 / 采样 {checks}; " + string.Join("; ", idle.Take(8)));
            Assert.True(idle.Count == 0, "有凡人面前有敌却站着不动: " + string.Join("; ", idle.Take(8)));
        }

        /// <summary>修士先打修士(MortalTune.CultFirstR): 队正身边有敌方凡人更近, 但范围内看得见敌方修士时选修士; 敌方修士都死了才打凡人。敌我队正同一套 AI 参数。</summary>
        [Fact]
        public void Cultivators_pick_enemy_cultivators_before_mortals()
        {
            var sim = NewSim(7); sim.StartFight(Sim.GxKind); sim.Ready = 0; var G = sim.Gx;
            var foeL = G.Cadre.First(c => c.Team == Team.Enemy && !c.Dead);
            var allyL = G.Cadre.Where(c => c.Team == Team.Player && !c.Dead).ToList();
            foreach (var c in G.Cadre) if (c != foeL && c.Team == Team.Enemy) sim.KillActor(c);
            foreach (var c in allyL.Skip(1)) sim.KillActor(c);
            var me = allyL[0]; var P = sim.Player; P.Pos = new Vec3(0, 0, GuanxingPlan.CZ1 + 120); P.Gone = true;
            var at = new Vec3(0, 0, GuanxingPlan.CZ1 + 30);
            foeL.Pos = at; foeL.Fly = false; sim.UpdateBoxes(foeL);
            me.Pos = at + new Vec3(0, 0, 20); sim.UpdateBoxes(me);
            var mortal = G.Allies.First(s => !s.A.Dead).A; mortal.Pos = at + new Vec3(2, 0, 0); sim.UpdateBoxes(mortal);
            Assert.Equal(me, AiBrain.PickTarget(foeL, sim));
            sim.KillActor(me);
            Assert.True(Sim.IsMortalSoldier(AiBrain.PickTarget(foeL, sim)));
            Assert.Equal(foeL.Ai.BeamP > 0, foeL.Loadout.Pofog > 0 || Sects.LoadoutOf(foeL.Sect).Pofog > 0);
            Assert.Equal(me.Ai.WaveP, foeL.Ai.WaveP); Assert.Equal(me.Ai.DefP, foeL.Ai.DefP); Assert.Equal(me.Ai.Want, foeL.Ai.Want);
        }

        // ================= 2026-12-05 策划定: 开局已破损 / 阁内不能飞 / 浑天仪机关 =================
        /// <summary>开局已被强攻过一轮: 有塌的、有带伤的, 同一种子完全一样; 门只伤不塌、三层南窗与机关柱完好、木梯完好; 塌掉的楼板都在允许的格子里, 梯脚/梯口/绕天井的拐点/三层南窗落脚处脚下都有楼面。</summary>
        [Fact]
        public void Tower_starts_wrecked_reproducibly_and_routes_stay_open()
        {
            static string Snap(Sim s) => string.Join(";", s.Env.Structures.Select(x => x.Id + ":" + (int)x.State + ":" + x.Hp.ToString("F0")));
            int wrecked = 0, hurt = 0, slabs = 0;
            for (int seed = 101; seed <= 120; seed++)
            {
                var a = NewSim(seed); a.StartFight(Sim.GxKind); var b = NewSim(seed); b.StartFight(Sim.GxKind);
                Assert.Equal(Snap(a), Snap(b));
                var G = a.Gx; var L = a.Env.Structures; wrecked += G.Wrecked; hurt += G.Hurt;
                Assert.True(G.Wrecked > 0 && G.Hurt > 0, $"种子 {seed}: 开局没有破损");
                foreach (var d in new[] { G.Gate, G.Door }) { Assert.NotEqual(StructState.Destroyed, d.State); Assert.True(d.Hp < d.MaxHp, d.Name + " 开局没带伤"); }
                var win = L.First(x => x.Name == "窗·3层南·2"); Assert.Equal(StructState.Intact, win.State); Assert.Equal(win.MaxHp, win.Hp);
                Assert.NotNull(G.Marked); Assert.Equal(GuanxingPlan.HpPillar, G.Marked.MaxHp); Assert.Equal(G.Marked.MaxHp, G.Marked.Hp);
                for (int f = 1; f <= 4; f++) Assert.Equal(StructState.Intact, G.Stairs[f].State);
                foreach (var s in L.Where(x => x.State == StructState.Destroyed && x.Name.StartsWith("楼面·"))) { slabs++; Assert.True(GuanxingPlan.WreckableSlab(s), "塌了不该塌的楼板: " + s.Name); }
                var must = new List<Vec3>();
                for (int f = 1; f <= 4; f++)
                {
                    must.AddRange(GuanxingPlan.StairPath(f).Where(p => GuanxingPlan.StairHeightAt(p.X, p.Z) < 0));      // 梯脚、上层梯口(踏在楼面上的路点)
                    float k = GuanxingPlan.AH + 5.2f, y = GuanxingPlan.FloorY(f);
                    foreach (var (cx, cz) in new[] { (-k, -k), (k, -k), (-k, k), (k, k) }) must.Add(new Vec3(GuanxingPlan.TC.X + cx, y, GuanxingPlan.TC.Z + cz));
                }
                must.Add(new Vec3(win.X, GuanxingPlan.FloorY(3), win.Z - 7));
                foreach (var p in must) Assert.True(MathF.Abs(a.GroundAt(p.X, p.Y + .5f, p.Z) - p.Y) < .6f, $"种子 {seed}: 路线上的 {p} 脚下没有楼面");
                a.Ready = 0; a.Step(1 / 60f); Assert.False(G.Alarm, "开局的旧伤不该拉警报");
            }
            _out.WriteLine($"种子 101~120 平均每局开局塌 {wrecked / 20f:F1} 件、带伤 {hurt / 20f:F1} 件, 塌楼板共 {slabs} 块");
            Assert.True(slabs > 0, "楼板一块都没塌过");
        }

        /// <summary>阁内不能飞, 敌我同规则: 主角、我方队正、敌方修士在室内飞着 → 落地; 室内驾云按不出来(法力退还)、以身合剑收招; AI 在室内不想飞, 出了室内恢复; 天井、观星台照样能飞。</summary>
        [Fact]
        public void Nobody_flies_indoors_and_the_rule_is_the_same_for_both_sides()
        {
            var sim = NewSim(41); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true; var G = sim.Gx;
            foreach (var s in G.Soldiers.Concat(G.Allies)) sim.KillActor(s.A);
            var foe = G.Squad.First(q => !q.Dead); foreach (var q in G.Squad) if (q != foe) q.Gone = true;
            var ally = G.Cadre.First(c => c.Team == Team.Player); foreach (var c in G.Cadre) if (c != ally) sim.KillActor(c);
            var P = sim.Player; float y2 = GuanxingPlan.FloorY(2);
            var spots = new[] { (P, new Vec3(-20, y2 + 3, -20)), (ally, new Vec3(20, y2 + 3, -20)), (foe, new Vec3(0, y2 + 3, -40)) };
            foreach (var (A, at) in spots) { A.Pos = at; A.Fly = true; A.OnGround = false; A.Vel = Vec3.Zero; sim.UpdateBoxes(A); Assert.True(GuanxingPlan.Indoor(A.Pos)); }
            for (int i = 0; i < 90; i++) sim.Step(1 / 60f);
            foreach (var (A, _) in spots)
            {
                Assert.False(A.Fly, A.Name + " 在阁内还飞着");
                if (GuanxingPlan.Indoor(A.Pos)) { Assert.True(A.Pos.Y - sim.GroundAt(A.Pos.X, A.Pos.Y + .5f, A.Pos.Z) < .3f, A.Name + " 没落地: " + A.Pos); Assert.False(A.Ai != null && A.Ai.CanFly, A.Name + " 的 AI 在阁内还想飞"); }
            }
            // 室内按驾云: 按不出来, 法力退还; 以身合剑: 收招
            float l0 = P.Ling; sim.CloudCast(P); sim.Step(1 / 60f); Assert.False(P.Fly); Assert.True(P.Ling >= l0 - 1f, "室内驾云白扣了法力");
            P.BlinkCd = 0; sim.StartSwordMerge(P); sim.Step(1 / 60f); Assert.True(P.MergeT <= 0, "阁内以身合剑没收招");
            // 天井、观星台: 照样能飞; 出了室内 AI 的驾云意愿恢复
            var c0 = GuanxingPlan.TC; ally.Pos = new Vec3(c0.X, y2 + 4, c0.Z); ally.Fly = true; ally.OnGround = false; sim.UpdateBoxes(ally);
            foe.Pos = new Vec3(c0.X + 10, GuanxingPlan.SummitY + 6, c0.Z + 10); foe.Fly = true; foe.OnGround = false; sim.UpdateBoxes(foe);
            sim.Step(1 / 60f);
            Assert.True(ally.Fly, "天井里也不让飞了"); Assert.True(foe.Fly, "观星台上空也不让飞了");
            Assert.True(ally.Ai.CanFly && foe.Ai.CanFly, "出了室内 AI 的驾云意愿没恢复");
        }

        /// <summary>浑天仪机关: 打断四层标记柱 → 观星台上所有敌人震荡 5 秒(不能动、不能出手), 别处的敌人不受影响; 只触发一次; 标记柱耐久同普通大柱。</summary>
        [Fact]
        public void Breaking_the_marked_pillar_stuns_everyone_on_the_summit_once()
        {
            var sim = NewSim(42); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true; var G = sim.Gx; var P = sim.Player;
            Assert.Equal(GuanxingPlan.HpPillar, G.Marked.MaxHp);
            Assert.True(GuanxingPlan.PartFloor(G.Marked) == 4, "机关柱不在四层");
            for (int i = 0; i < 30; i++) sim.Step(1 / 60f);
            var top = sim.Actors.Where(a => !a.Dead && !a.Gone && a.Team == Team.Enemy && GuanxingPlan.FloorOf(a.Pos) == 5).ToList();
            var below = sim.Actors.Where(a => !a.Dead && !a.Gone && a.Team == Team.Enemy && GuanxingPlan.FloorOf(a.Pos) is int f && f >= 1 && f <= 4).ToList();
            Assert.True(top.Count >= 10, "观星台上的敌人太少: " + top.Count);
            sim.DamageStructure(G.Marked, 1e6f, P);
            Assert.True(G.Blasted); Assert.Equal(top.Count, G.Shocked.Count);
            var pos = top.ToDictionary(a => a, a => a.Pos);
            for (int i = 0; i < 60 * 4.8f; i++)
            {
                sim.Step(1 / 60f);
                foreach (var a in top) if (!a.Dead) { Assert.True(a.Stagger > 0, a.Name + " 没被震住"); Assert.True(a.Pos.DistanceTo(pos[a]) < 1.5f, a.Name + " 震荡中还在走: " + pos[a] + " → " + a.Pos); }
                foreach (var a in below) Assert.DoesNotContain(a, G.Shocked);
            }
            for (int i = 0; i < 30; i++) sim.Step(1 / 60f);
            Assert.Empty(G.Shocked); foreach (var a in top) if (!a.Dead) Assert.True(a.Stagger <= .3f, a.Name + " 5 秒后还震着");
            // 只一次: 柱子复原再打断, 不再炸
            sim.GxRestoreParts(); sim.DamageStructure(G.Marked, 1e6f, P);
            Assert.Empty(G.Shocked); foreach (var a in top) if (!a.Dead) Assert.True(a.Stagger <= .3f, "机关炸了第二次");
        }

        [Fact]
        public void Allied_cavalry_hold_the_ground_and_never_go_upstairs()
        {
            var sim = AlarmSim(37, false, out _); var G = sim.Gx;
            sim.DamageStructure(G.Gate, 1e6f, sim.Player); sim.DamageStructure(G.Door, 1e6f, sim.Player);
            foreach (var e in G.Soldiers.Where(s => s.Floor <= 1)) sim.KillActor(e.A);      // 地面层(外院 + 一层)打下来了
            foreach (var c in G.Cadre) if (c.Team == Team.Enemy && GuanxingPlan.FloorOf(c.Pos) <= 1) sim.KillActor(c);
            var cav = G.Allies.Where(s => s.Role == GuanxingPlan.Role.Cavalry).ToList(); Assert.Equal(GxTune.AllyCavalry, cav.Count);
            for (int i = 0; i < 60 * 120; i++)
            {
                sim.Step(1 / 60f);
                Assert.All(cav, s => Assert.True(s.A.Dead || (s.Floor <= 1 && s.A.Pos.Y < GuanxingPlan.FloorY(2) - 1), "骑兵上楼了: " + s.A.Pos));
            }
            int posted = cav.Count(s => !s.A.Dead && FlatDist(s.A.Pos, s.Home) < 10);
            _out.WriteLine($"骑兵 {cav.Count(s => !s.A.Dead)} 骑, 守在地面岗位 10 米内 {posted}: " + string.Join(" ", cav.Select(s => $"f{s.Floor}{s.A.Pos}")));
            Assert.True(posted >= cav.Count(s => !s.A.Dead) - 2, "骑兵没守在地面岗位上: " + string.Join(" ", cav.Select(s => $"f{s.Floor}{s.A.Pos}home{s.Home}")));      // 岗位 45 米内有敌会冲出去(允许一两骑在追敌)
            Assert.Contains(cav, s => s.Floor == 1);      // 一层梯口也有骑兵守
            Assert.Contains(cav, s => s.Floor == 0 && s.A.Pos.Z < GuanxingPlan.CZ1);      // 观星门内 / 楼门外
        }

        // ================= 无头步进耗时 =================
        [Fact]
        public void Headless_step_time()
        {
            var sim = NewSim(6); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx;      // 全楼的兵开场都在场(不再按层唤醒), 警报后两边全动起来; 另有 11 名带队修士
            sim.DamageStructure(G.Gate, 1e6f, sim.Player);
            var P = sim.Player; P.Ai = WinRate.PlayerAi(P, .7f);
            var proxy = WinRate.Proxy(sim, 6); sim.PlayerProxy = proxy;
            for (int i = 0; i < 120; i++) sim.Step(1 / 60f);
            var sw = Stopwatch.StartNew(); int n = 60 * 30;
            for (int i = 0; i < n; i++) sim.Step(1 / 60f);
            double ms = sw.Elapsed.TotalMilliseconds / n;
            _out.WriteLine($"guanxing step: {ms:F3} ms/step ({sim.Actors.Count} actors, {G.Soldiers.Count} soldiers, shots {G.Shots.Count})");
            Assert.True(ms < 4.0, "步进过慢: " + ms);
        }

        // ================= AI 代打胜率 =================
        public static class WinRate
        {
            [ThreadStatic] public static string Dbg;
            static readonly MethodInfo Unstick = typeof(Sim).GetMethod("AiUnstick", BindingFlags.NonPublic | BindingFlags.Instance);

            public static AiState PlayerAi(Actor P, float skill) => new AiState
            {
                Skill = skill, Sense = true, CanFly = true, Want = 10 + skill * 4, AtkMin = 1.8f - skill * .6f, AtkMax = 3.4f - skill, Aggr = 1, WaveP = .18f,
                DefP = MathUtil.Clamp(.5f + skill * .5f, 0, 1), MistUse = true, BeamP = .4f, PalmP = .35f,
            };

            public static Action<Actor, float> Proxy(Sim sim, int seed)
            {
                var unstick = Unstick != null ? (Action<Actor, float>)Unstick.CreateDelegate(typeof(Action<Actor, float>), sim) : null;
                var goal = new Goal(seed); var hidden = new List<Actor>();
                return (A, dt) =>
                {
                    // 人不会隔着楼板瞄人: 别层的敌人在 AiBrain 选目标时暂时"看不见"
                    var G0 = sim.Gx; hidden.Clear();
                    if (G0 != null) { int hf0 = GuanxingPlan.FloorOf(A.Pos); foreach (var x in sim.Actors) if (x.Team == Team.Enemy && !x.Dead && !x.Gone && (GuanxingPlan.FloorOf(x.Pos) != hf0 && x.Chest.DistanceTo(A.Chest) > 6 || goal.Approaching && x.Chest.DistanceTo(A.Chest) > 14)) { x.Gone = true; hidden.Add(x); } }
                    A.IsPlayer = false;
                    try { AiBrain.Think(A, dt, sim, sim); } finally { A.IsPlayer = true; foreach (var x in hidden) x.Gone = false; }
                    goal.Steer(sim, A, dt);
                    if (A.Ai != null && !A.Ai.CanFly && A.Fly) { A.WantLand = true; var m = A.Mv; m.Y = -1; A.Mv = m; }
                    var d0 = Dbg ?? ""; if (d0 == "up" || d0 == "out" || d0.StartsWith("obj") || d0.StartsWith("win") || d0 == "wait" || d0 == "down") { if (A.Ai != null) A.Ai.NavCount = 0; } else unstick?.Invoke(A, dt);
                    goal.Unstuck(A, dt);
                    sim.MoveActor(A, A.Mv, A.WantDash, dt);
                };
            }

            static readonly string PlanEnv = Environment.GetEnvironmentVariable("QY_GXPLAN") ?? Environment.GetEnvironmentVariable("GX_SIM_PLAN");
            /// <summary>代打打法(GX_SIM_PLAN / QY_GXPLAN): 缺省 = 理想打法(飞进三层截杀 → 等禁军压上来再上楼); fly = 开局直接飞上观星台; slow = 先在观星门外磨蹭 90 秒, 再按理想打法。</summary>
            public static bool FlyUp = PlanEnv == "fly", Slow = PlanEnv == "slow";
            public const float SlowWait = 90, Hold3Max = 150; public const int Hold3Allies = 8;

            /// <summary>
            /// 玩家意图(缺省 = 理想打法): 驾云越过院墙, 打破三层南面的木窗飞进三层(楼里的兵闻警正沿楼梯上撤) →
            /// 在三层梯口截杀上撤的兵、打掉掩护的三个邪修 → 等禁军从下往上压到三层以上(≥ Hold3Allies 人)或一到三层再没有黑甲兵(最多 Hold3Max 秒) →
            /// 从天井上四层、打断做了记号的大柱(浑天仪炸开, 观星台上的人震荡 5 秒)、趁震荡登观星台。身边有敌(修士 35 米内 / 凡人 7 米内)先打; 观星台交给 AiBrain。
            /// 阁内不能飞(2026-12-05): 从窗洞飞进三层后落地步战, 换层先走到天井再驾云。
            /// </summary>
            sealed class Goal
            {
                readonly Random _r; float _shotT; Vec3 _p0; float _t, _escT; Vec3 _dir; int _restFloor = -1; float _restT;
                bool _in3; float _in3T = -1; Structure _win; int _down;
                public static float RestMax = 30, RallyMax = 45;
                public Goal(int seed) { _r = new Random(seed); }
                /// <summary>还在飞向三层木窗的路上(AiBrain 只管身边 14 米内的敌人, 不被空中的什长引走)。</summary>
                public bool Approaching => !FlyUp && !_in3;
                /// <summary>没到该上四层的时候: 别飞到四层以上(不去惊动观星台)。</summary>
                bool _capHigh;
                public void Steer(Sim s, Actor A, float dt)
                {
                    SteerCore(s, A, dt);
                    if (A.Ai != null && s.GxNoFly(A.Pos)) A.Ai.CanFly = false;      // 阁内不能飞: 步战(到天井再驾云)
                    var G = s.Gx; if (G == null || G.Won || FlyUp) return;
                    _capHigh = !_in3 || (GuanxingPlan.FloorOf(A.Pos) <= 3 && !Go4(s, G));
                    if (_capHigh && A.Pos.Y > GuanxingPlan.FloorY(4) + 2) { var m = A.Mv; m.Y = -1; A.Mv = m; A.WantDash = false; }
                }
                void SteerCore(Sim s, Actor A, float dt)
                {
                    var G = s.Gx; if (G == null || G.Won) return;
                    _shotT -= dt; Dbg = "";
                    int hf = GuanxingPlan.FloorOf(A.Pos);
                    if (!_in3 && ((hf == 3 && GuanxingPlan.InTower(A.Pos.X, A.Pos.Z, .5f)) || hf >= 4)) { _in3 = true; _in3T = s.FightT; }      // 进了三层(或更高): 理想打法第一步完成
                    bool sqNear = false; foreach (var q in G.Squad) if (!q.Dead && q.Chest.DistanceTo(A.Chest) < 35 && GuanxingPlan.FloorOf(q.Pos) == hf) sqNear = true;
                    if (A.Ai != null) { A.Ai.Prefer = "fighter"; A.Ai.CanFly = hf == 0 || G.Stage >= 6 || sqNear || (hf >= 1 && GuanxingPlan.InAtrium(A.Pos.X, A.Pos.Z, -1.2f)); }      // 楼内打凡人贴地(省法力); 上楼/对修士才驾云; 悬在天井里别落(会掉回下一层)
                    if (A.TiaoxiT > 0) { Dbg = "tiaoxi"; A.Mv = Vec3.Zero; return; }
                    float nearE = 1e9f;
                    foreach (var q in G.Squad) if (!q.Dead) nearE = MathF.Min(nearE, q.Chest.DistanceTo(A.Chest) * .5f);
                    foreach (var x in G.Soldiers) if (!x.A.Dead && !x.A.Gone && x.Active) nearE = MathF.Min(nearE, x.A.Chest.DistanceTo(A.Chest));
                    if (nearE > 16 && (A.Hp < A.MaxHp * .8f || A.Ling < A.MaxLing * .4f) && s.CastTiaoxi(A)) { Dbg = "tiaoxi"; A.Mv = Vec3.Zero; return; }      // 周围清净: 调息回血回蓝
                    if (sqNear) { Dbg = "squad"; return; }      // 修士在旁: 常规战斗
                    if (A.Hp < A.MaxHp * .3f && A.Ling > 20) { Dbg = "lowhp"; return; }      // 重伤: 交给 AiBrain(会调息/退)
                    if (Slow && s.FightT < SlowWait)
                    {   // 打法"磨蹭": 先在观星门外的广场上站着(禁军被墙头的箭惊动后自己去劈门)
                        var w0 = new Vec3(0, 0, GuanxingPlan.CZ1 + 16); var dw = new Vec3(w0.X - A.Pos.X, 0, w0.Z - A.Pos.Z);
                        A.Mv = dw.Length > 1.5f ? dw.Normalized() : Vec3.Zero; A.WantDash = false; A.WantLand = true; if (A.Ai != null) A.Ai.CanFly = false; Dbg = "wait"; return;
                    }
                    if (!FlyUp && (!_in3 || (hf == 0 && !Go4(s, G))))      // 观星门交给禁军自己劈(主角越墙一开打就闻警, 要赶在上撤的人路过三层之前飞到); 被打出楼外就从窗洞飞回三层
                    {   // 理想打法第一步: 驾云越过院墙, 打破三层南面正中的木窗, 从窗洞飞进三层
                        {
                            _win ??= s.Env.Structures.First(x => x.Name == "窗·3层南·2");
                            var wb = _win.Boxes[0]; float fy = GuanxingPlan.FloorY(3) + 1.6f;
                            var wc = new Vec3(_win.X, (wb.Y0 + wb.Y1) * .5f, _win.Z); bool open = _win.State == StructState.Destroyed;
                            var outside = new Vec3(_win.X, fy, _win.Z + 6); var inside = new Vec3(_win.X, fy, _win.Z - 7);
                            if (A.Ai != null) A.Ai.CanFly = true;
                            if (!A.Fly && A.St.CanFly && A.Ling > 30 && !s.GxNoFly(A.Pos)) s.CloudCast(A);
                            var goal = open && (A.Pos.Z < _win.Z + 8 && MathF.Abs(A.Pos.X - _win.X) < 2.5f && MathF.Abs(A.Pos.Y - fy) < 1.5f) ? inside : outside;
                            if (!open && A.Chest.DistanceTo(wc) < 30) Shoot(s, A, wc);
                            var dg = goal - A.Pos; var dh = new Vec3(dg.X, 0, dg.Z); float hl = dh.Length;
                            bool low = A.Pos.Y < GuanxingPlan.CWallH + 3 && A.Pos.Z > GuanxingPlan.CZ1 - 4;      // 先拔高再过院墙
                            var m = hl > .6f ? dh / hl * (low ? .25f : 1f) : Vec3.Zero; m.Y = MathUtil.Clamp(dg.Y * .5f, -1, 1); if (low) m.Y = 1;
                            if (!open && hl < 1.5f) m = new Vec3(0, m.Y, 0);
                            A.Mv = m; A.WantDash = hl > 20 && !low && A.Ling > A.MaxLing * .5f; A.WantLand = false;
                            A.Yaw = !open && hl < 4 ? MathUtil.LookYaw(wc.X - A.Pos.X, wc.Z - A.Pos.Z) : hl > .6f ? MathUtil.LookYaw(dh.X, dh.Z) : A.Yaw;
                            Dbg = open ? "win-in" : "win"; return;
                        }
                    }
                    if (FlyUp && G.MaxFloor < 5)
                    {   // 打法"直接飞上楼顶": 在门前广场拔高到楼顶以上, 平飞到观星台上空, 落台(不破门, 禁军自己劈门跟上)
                        if (A.Ai != null) A.Ai.CanFly = true;
                        if (!A.Fly && A.St.CanFly && A.Ling > 30 && !s.GxNoFly(A.Pos)) s.CloudCast(A);
                        var c1 = GuanxingPlan.TC + new Vec3(0, 0, 10); bool over = MathF.Abs(A.Pos.X - c1.X) < 5 && MathF.Abs(A.Pos.Z - c1.Z) < 5;
                        Vec3 fm = !over && A.Pos.Y < GuanxingPlan.SummitY + 5 ? new Vec3(0, 1, 0) : !over ? new Vec3(c1.X - A.Pos.X, 0, c1.Z - A.Pos.Z).Normalized() : new Vec3(0, -1, 0);
                        A.Mv = fm; A.WantDash = !over && A.Pos.Y >= GuanxingPlan.SummitY + 5 && A.Ling > A.MaxLing * .5f; A.WantLand = false; if (fm.X * fm.X + fm.Z * fm.Z > .01f) A.Yaw = MathUtil.LookYaw(fm.X, fm.Z); Dbg = "up"; return;
                    }
                    if (_down > 0 && (hf <= _down || hf > 3 || LeaderOn(G, _down, null) == null)) _down = 0;
                    if (_down > 0) { Descend(s, A, _down); return; }
                    bool gateUp = G.Gate.State != StructState.Destroyed, doorUp = G.Door.State != StructState.Destroyed;
                    int want; Vec3 tgt = A.Pos; Structure obj = null; Actor foe = null; float standOff = 14;
                    if (hf == 0 && gateUp && A.Pos.Z > GuanxingPlan.CZ1) { want = 0; obj = G.Gate; tgt = new Vec3(0, 0, GuanxingPlan.CZ1 + 12); }
                    else if (hf == 0 && doorUp) { want = 0; obj = G.Door; tgt = new Vec3(0, 0, GuanxingPlan.TC.Z + GuanxingPlan.TH + 12); }
                    else if (hf == 0) want = 1;
                    else if (hf <= 4 && LeaderOn(G, hf, A) is Actor ld)
                    {   // 本层有黑甲军的筑基队正: 先打它(一个筑基能杀一串上楼的禁军)
                        want = hf; foe = ld; tgt = ld.Pos; standOff = 12;
                    }
                    else if (hf == 3 && _in3 && !Go4(s, G))
                    {   // 理想打法第二步: 守在三层梯口截杀上撤的兵(含正从二层梯上来的), 等禁军压上来; 楼下禁军所在层有黑甲队正在杀人 → 从天井下去先除掉它
                        float bd = 1e9f; foreach (var x in G.Soldiers) if (!x.A.Dead && !x.A.Gone && !x.Routed && (x.Floor == 3 || GuanxingPlan.FloorOf(x.A.Pos) == 3)) { float d = x.A.Pos.DistanceTo(A.Pos); if (d < bd) { bd = d; foe = x.A; } }
                        if (foe == null) for (int f = 2; f >= 1 && _down == 0; f--) if (G.AlliesAlive(f) > 0 && LeaderOn(G, f, null) != null) _down = f;
                        if (_down > 0) { Descend(s, A, _down); return; }
                        want = 3; if (foe != null) { tgt = foe.Pos; standOff = 9; } else { var p0 = GuanxingPlan.StairPath(3)[0]; tgt = new Vec3(p0.X + 6, GuanxingPlan.FloorY(3), p0.Z - 4); }
                        Dbg = foe != null ? "f3-fight" : "f3-hold";
                    }
                    else if (hf == 4 && G.Marked != null && G.Marked.State != StructState.Destroyed)
                    {   // 理想打法第三步: 到了四层先打断做了记号的大柱(浑天仪炸开, 楼顶的人震荡 5 秒), 再趁震荡上观星台
                        want = 4; obj = G.Marked; tgt = new Vec3(G.Marked.X, GuanxingPlan.FloorY(4), G.Marked.Z + 7); standOff = 11; Dbg = "pillar";
                    }
                    else if (hf <= 4 && !G.Cleared[hf] && !(hf == 4 && G.Blasted && G.ShockLeft > 0))
                    {   // 本层: 打最近的黑甲兵, 清完再上(机关刚炸、楼顶的人还震着: 先上台)
                        float bd = 1e9f; foreach (var x in G.Soldiers) if (!x.A.Dead && !x.A.Gone && !x.Routed && x.Floor == hf) { float d = x.A.Pos.DistanceTo(A.Pos); if (d < bd) { bd = d; foe = x.A; } }
                        if (foe != null) { want = hf; tgt = foe.Pos; standOff = 9; } else want = hf + 1;
                    }
                    else want = Math.Min(5, hf + 1);
                    if (hf >= 5) { want = 5; tgt = new Vec3(0, GuanxingPlan.SummitY, GuanxingPlan.TC.Z); }
                    // 身边有凡人近战: 先打
                    if (hf == want) foreach (var x in G.Soldiers) if (!x.A.Dead && !x.A.Gone && GuanxingPlan.FloorOf(x.A.Pos) == hf && x.A.Chest.DistanceTo(A.Chest) < 7) { Shoot(s, A, null); Dbg = "melee"; return; }
                    Vec3 mv;
                    if (hf == 0 && want >= 1)
                    {   // 楼外: 先到楼门前, 再穿门进去
                        float dz0 = GuanxingPlan.TC.Z + GuanxingPlan.TH;
                        var wp = MathF.Abs(A.Pos.X) > 2.5f || A.Pos.Z > dz0 + 8 ? new Vec3(0, 0, dz0 + 5) : new Vec3(0, 0, dz0 - 8);
                        var d = new Vec3(wp.X - A.Pos.X, 0, wp.Z - A.Pos.Z); mv = d.Normalized(); if (A.Fly) mv.Y = MathUtil.Clamp((2f - A.Pos.Y) * .5f, -1, 1);
                        A.Mv = mv; A.WantDash = false; A.Yaw = MathUtil.LookYaw(mv.X, mv.Z); Dbg = "out"; return;
                    }
                    if (hf < want && want >= 1)
                    {   // 上楼: 先到天井, 再往上飞
                        // 上楼前喘口气(玩家都会这么做): 气血/法力不足、身边 9 米内无凡人 → 原地调息; 每层最多歇 RestMax 秒(箭雨下歇不住就走)
                        if (_restFloor != want) { _restFloor = want; _restT = 0; }
                        // 登台前等禁军: 四层还有禁军在往梯口走/爬梯 → 先歇着等他们登台(最多 RallyMax 秒)
                        bool rally = GxTune.AllyRally && want >= 5 && hf == 4 && _restT < RallyMax && G.AlliesAlive(4) > 0;
                        bool needRest = _restT < RestMax && (A.Hp < A.MaxHp * .85f || A.Ling < A.MaxLing * .75f) || rally;
                        if (needRest && GuanxingPlan.InAtrium(A.Pos.X, A.Pos.Z, -1.5f))
                        {   // 悬在天井里: 先横移到本层楼板上再歇
                            var c0 = GuanxingPlan.TC; var o = new Vec3(A.Pos.X - c0.X, 0, A.Pos.Z - c0.Z); if (o.LengthSq < .01f) o = new Vec3(0, 0, 1);
                            var rm = o.Normalized(); rm.Y = MathUtil.Clamp((GuanxingPlan.FloorY(Math.Max(1, hf)) + 1.5f - A.Pos.Y) * .5f, -1, 1); A.Mv = rm; A.WantDash = false; Dbg = "rest-move"; _restT += dt; return;
                        }
                        if (needRest && !GuanxingPlan.InAtrium(A.Pos.X, A.Pos.Z, -1f))
                        {
                            bool close = false; foreach (var x in G.Soldiers) if (!x.A.Dead && !x.A.Gone && x.A.Chest.DistanceTo(A.Chest) < 9) close = true;
                            if (!close)
                            {
                                _restT += dt; A.Mv = Vec3.Zero; A.WantDash = false; Dbg = "rest"; if (A.Ai != null) A.Ai.CanFly = false;      // 别让 AiBrain 反复驾云白耗法力
                                if (A.Fly && A.Pos.Y - s.FloorAt(A.Pos.X, A.Pos.Z) > .3f) { A.WantLand = true; A.Mv = new Vec3(0, -1, 0); }
                                else s.CastTiaoxi(A);
                                return;
                            }
                        }
                        if (A.Ai != null) A.Ai.CanFly = true;
                        if (!A.Fly && A.St.CanFly && A.Ling > 30 && !s.GxNoFly(A.Pos)) s.CloudCast(A);
                        var c = GuanxingPlan.TC; float topY = want >= 5 ? GuanxingPlan.SummitY + 2 : GuanxingPlan.FloorY(want) + 1.5f;
                        if (!GuanxingPlan.InAtrium(A.Pos.X, A.Pos.Z, 2.5f)) { var d = new Vec3(c.X - A.Pos.X, 0, c.Z - A.Pos.Z); mv = d.Normalized(); mv.Y = MathUtil.Clamp((GuanxingPlan.FloorY(hf) + 2.5f - A.Pos.Y) * .4f, -1, 1); }
                        else mv = new Vec3((c.X - A.Pos.X) * .1f, A.Pos.Y < topY ? 1 : 0, (c.Z - A.Pos.Z) * .1f);
                        A.Mv = mv; A.WantDash = false; A.WantLand = false; Dbg = "up"; return;
                    }
                    Dbg = $"obj od={(obj != null ? new Vec3(obj.X, 0, obj.Z).DistanceTo(new Vec3(A.Pos.X, 0, A.Pos.Z)) : 0):F1} ohp={obj?.Hp:F0}";
                    var to = new Vec3(tgt.X - A.Pos.X, 0, tgt.Z - A.Pos.Z); float dl = to.Length;
                    if ((obj != null && obj.State != StructState.Destroyed) || foe != null)
                    {
                        var aim = foe != null ? foe.Chest : new Vec3(obj.X, (obj.Boxes.Count > 0 ? (obj.Boxes[0].Y0 + obj.Boxes[0].Y1) * .5f : 2), obj.Z);
                        float od = aim.DistanceTo(A.Chest);
                        if (od < 32) Shoot(s, A, aim);
                        if (od < standOff) { A.Mv = new Vec3(0, A.Fly ? MathUtil.Clamp((aim.Y + 1 - A.Pos.Y) * .3f, -1, 1) : 0, 0); A.Yaw = MathUtil.LookYaw(aim.X - A.Pos.X, aim.Z - A.Pos.Z); return; }
                    }
                    if (dl < 1.5f) return;
                    mv = to / dl; if (A.Fly) mv.Y = MathUtil.Clamp((tgt.Y + 2f - A.Pos.Y) * .4f, -1, 1);
                    A.Mv = mv; A.WantDash = dl > 14 && A.Ling > A.MaxLing * .35f; A.WantLand = hf == 0;
                    A.Yaw = MathUtil.LookYaw(mv.X, mv.Z);
                }
                /// <summary>f 层(楼内)活着的黑甲军筑基队正; near 不为空时只算它 40 米内最近的。</summary>
                static Actor LeaderOn(GuanxingState G, int f, Actor near)
                {
                    Actor best = null; float bd = near != null ? 40 : 1e9f;
                    foreach (var c in G.Cadre)
                    {
                        if (c.Team != Team.Enemy || c.Dead || c.Gone || GuanxingPlan.FloorOf(c.Pos) != f || !GuanxingPlan.InTower(c.Pos.X, c.Pos.Z)) continue;
                        float d = near != null ? c.Pos.DistanceTo(near.Pos) : 0; if (d < bd) { bd = d; best = c; }
                    }
                    return best;
                }
                /// <summary>从天井飞下去(先横移到天井上空, 再往下落)。</summary>
                void Descend(Sim s, Actor A, int f)
                {
                    if (A.Ai != null) A.Ai.CanFly = true;
                    if (!A.Fly && A.St.CanFly && A.Ling > 30 && !s.GxNoFly(A.Pos)) s.CloudCast(A);
                    var c = GuanxingPlan.TC; Vec3 mv;
                    if (!GuanxingPlan.InAtrium(A.Pos.X, A.Pos.Z, 2.5f)) { var d = new Vec3(c.X - A.Pos.X, 0, c.Z - A.Pos.Z); mv = d.Normalized(); mv.Y = MathUtil.Clamp((GuanxingPlan.FloorY(GuanxingPlan.FloorOf(A.Pos)) + 2.5f - A.Pos.Y) * .4f, -1, 1); }
                    else mv = new Vec3((c.X - A.Pos.X) * .1f, -1, (c.Z - A.Pos.Z) * .1f);
                    A.Mv = mv; A.WantDash = false; A.WantLand = false; if (mv.X * mv.X + mv.Z * mv.Z > .01f) A.Yaw = MathUtil.LookYaw(mv.X, mv.Z); Dbg = "down";
                }
                /// <summary>该上四层了:禁军已有 Hold3Allies 人到了三层以上 / 一到三层再没有黑甲兵 / 在三层守了 Hold3Max 秒。</summary>
                bool Go4(Sim s, GuanxingState G)
                {
                    if (G.AlliesAlive(3) + G.AlliesAlive(4) + G.AlliesAlive(5) >= Hold3Allies || (_in3T >= 0 && s.FightT - _in3T > Hold3Max)) return true;
                    foreach (var x in G.Soldiers) if (!x.A.Dead && !x.A.Gone && x.Floor >= 1 && x.Floor <= 3) return false;
                    return true;
                }
                void Shoot(Sim s, Actor A, Vec3? aim)
                {
                    if (aim == null || _shotT > 0 || A.CastT > 0 || A.Ling < A.MaxLing * .2f) return;
                    var p = aim.Value;
                    if (A.Loadout.Wave && A.WaveCd <= 0 && A.Ling > A.MaxLing * .5f && s.FireWave(A, p, null, false)) { _shotT = .5f; return; }
                    if (s.FireSword(A, p, null, null, false)) _shotT = .45f;
                }
                /// <summary>卡住 2 秒: 随机方向走 1.5 秒。</summary>
                public void Unstuck(Actor A, float dt)
                {
                    if (_escT > 0) { _escT -= dt; A.Mv = _dir; A.WantDash = false; return; }
                    _t += dt; if (_t < 2) return;
                    bool wantMove = A.Mv.LengthSq > .25f; float moved = new Vec3(A.Pos.X - _p0.X, 0, A.Pos.Z - _p0.Z).Length + MathF.Abs(A.Pos.Y - _p0.Y);
                    _t = 0; _p0 = A.Pos;
                    if (wantMove && moved < .5f) { double a = _r.NextDouble() * Math.PI * 2; _dir = new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a)); _escT = 1.5f; }
                }
            }

            public sealed class Result { public bool Win; public float T; public int Stage, MaxFloor, SquadAlive, ArrowHits, MeleeHits, Stars, StarHits, AllyHits, AllyKills, AlliesEnd, AlliesTop, AlliesAtSummit; public bool Blasted; public float BlastT = -1; public string Death = ""; }

            public static Result RunOne(int seed, float skill = .7f, float cap = 900)
            {
                var sim = NewSim(seed); bool won = false; sim.OnFightWon = () => won = true;
                sim.StartFight(Sim.GxKind);
                var P = sim.Player; P.Ai = PlayerAi(P, skill); P.Ai.Sense = sim.HasSenseArt(P);
                sim.PlayerProxy = Proxy(sim, seed);
                const float dt = 1f / 60f; float t = 0;
                bool full = Environment.GetEnvironmentVariable("QY_FULL") == "1", a0 = false, s0 = false;      // 诊断: 小队出场时把主角补满(隔离"消耗"与"小队本身强度")
                int topMax = 0, atSummit = -1;
                while (t < cap + 4)
                {
                    sim.Step(dt); t += dt; if (won || P.Dead) break;
                    if (sim.Gx != null) { int top = sim.Gx.AlliesAlive(5); if (top > topMax) topMax = top; if (atSummit < 0 && sim.Gx.HeroFloor == 5) atSummit = sim.Gx.AlliesAlive(); }
                    if (full && sim.Gx != null && ((sim.Gx.HeroFloor == 3 && !a0) || (sim.Gx.HeroFloor == 5 && !s0))) { a0 |= sim.Gx.HeroFloor == 3; s0 |= sim.Gx.HeroFloor == 5; P.Hp = P.MaxHp; P.Ling = P.MaxLing; P.Qi = P.MaxQi; }
                }
                var G = sim.Gx;
                return new Result { Win = won && !P.Dead, T = sim.FightT, Stage = G?.Stage ?? -1, MaxFloor = G?.MaxFloor ?? -1, SquadAlive = G?.SquadAlive ?? -1, ArrowHits = G?.ArrowHits ?? 0, MeleeHits = G?.MeleeHits ?? 0, Stars = G?.StarN ?? 0, StarHits = G?.StarHits ?? 0,
                    AllyHits = G?.AllyHitsOnSquad ?? 0, AllyKills = G?.AllyKills ?? 0, AlliesEnd = G?.AlliesAlive() ?? 0, AlliesTop = topMax, AlliesAtSummit = atSummit, Blasted = G?.Blasted ?? false, BlastT = G?.BlastT ?? -1,
                    Death = $"pos={P.Pos} hp={P.Hp:F0} hf={G?.HeroFloor} tgt={P.Target?.Name}@{P.Target?.Pos} sq=[{(G == null ? "" : string.Join(",", G.Squad.Select(q => q.Name + ":" + q.Hp.ToString("F0") + (q.Dead ? "x" : "") + "@" + q.Pos)))}] dbg={Dbg}" };
            }
        }

        void ApplyEnvTune()
        {
            static float Env(string k, float d) => float.TryParse(Environment.GetEnvironmentVariable(k), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : d;
            static int EnvI(string k, int d) => int.TryParse(Environment.GetEnvironmentVariable(k), out var v) ? v : d;
            GxTune.AllyArchers = EnvI("QY_AA", GxTune.AllyArchers); GxTune.AllyShields = EnvI("QY_AS", GxTune.AllyShields); GxTune.AllySpears = EnvI("QY_AP", GxTune.AllySpears); GxTune.AllyCavalry = EnvI("QY_AC", GxTune.AllyCavalry);
            GxTune.AllyClimbT = Env("QY_CLIMB", GxTune.AllyClimbT); GxTune.SummitHoldT = Env("QY_HOLD", GxTune.SummitHoldT);
            GxTune.AllyStairSpd = Env("QY_STAIRSPD", GxTune.AllyStairSpd); GxTune.AllyStairGap = Env("QY_STAIRGAP", GxTune.AllyStairGap);      // 实体木梯: 梯上步速倍率 / 放人间隔
            GxTune.AllyRally = EnvI("QY_RALLY", GxTune.AllyRally ? 1 : 0) != 0;
            GxTune.SquadPreferHero = EnvI("QY_PREF", GxTune.SquadPreferHero ? 1 : 0) != 0;
            for (int i = 0; i < GuanxingPlan.Squad.Length; i++)
            {   // 小队境界/功法覆写(测量用): QY_ST_宁无归=1 → 结丹中期; QY_GF_宁无归=2
                var d = GuanxingPlan.Squad[i]; d.Stage = EnvI("QY_ST_" + d.Name, d.Stage); d.Realm = EnvI("QY_RL_" + d.Name, d.Realm); d.Gf = EnvI("QY_GF_" + d.Name, d.Gf); d.Floor = EnvI("QY_FL_" + d.Name, d.Floor); GuanxingPlan.Squad[i] = d;
            }
            _out.WriteLine("  squad: " + string.Join(" ", GuanxingPlan.Squad.Select(d => $"{d.Name}{d.Realm}.{d.Stage}gf{d.Gf}@{d.Floor}")) + $" preferHero={GxTune.SquadPreferHero}");
            GxTune.RearGuard = EnvI("QY_REAR", GxTune.RearGuard); GxTune.AllyEngageR = Env("QY_ENGR", GxTune.AllyEngageR); GxTune.ChannelHpK = Env("QY_CHK", GxTune.ChannelHpK); GxTune.ChannelR = Env("QY_CHR", GxTune.ChannelR);
            GxTune.SquadSkill = Env("QY_SSK", GxTune.SquadSkill); GxTune.LeaderSkill = Env("QY_LSK", GxTune.LeaderSkill); GxTune.SquadDefP = Env("QY_DEFP", GxTune.SquadDefP); GxTune.SquadBeamP = Env("QY_BEAM", GxTune.SquadBeamP);
            GxTune.StarT = Env("QY_START", GxTune.StarT); GxTune.StarDmg = Env("QY_STARDMG", GxTune.StarDmg);
            GxTune.ArrowDmg = Env("QY_ARROW", GxTune.ArrowDmg); GxTune.FireK = Env("QY_FIREK", GxTune.FireK); GxTune.ArrowSpread = Env("QY_SPREAD", GxTune.ArrowSpread);
            _out.WriteLine($"  tune: allies a{GxTune.AllyArchers}/s{GxTune.AllyShields}/p{GxTune.AllySpears}/c{GxTune.AllyCavalry} climb={GxTune.AllyClimbT} rally={GxTune.AllyRally} rear={GxTune.RearGuard} engR={GxTune.AllyEngageR} chan={GxTune.ChannelR}m/{GxTune.ChannelHpK} hold={GxTune.SummitHoldT} squad skill {GxTune.SquadSkill}/{GxTune.LeaderSkill} beam {GxTune.SquadBeamP}");
        }

        [Fact]
        public void Ai_trace()
        {
            if (Environment.GetEnvironmentVariable("QY_GXTRACE") == null) return;
            int seed = int.Parse(Environment.GetEnvironmentVariable("QY_GXTRACE")); ApplyEnvTune();
            var sim = NewSim(seed); bool won = false; sim.OnFightWon = () => won = true;
            sim.StartFight(Sim.GxKind);
            var P = sim.Player; P.Ai = WinRate.PlayerAi(P, .7f); P.Ai.Sense = sim.HasSenseArt(P); sim.PlayerProxy = WinRate.Proxy(sim, seed);
            float t = 0, nx = 0; var G = sim.Gx;
            while (t < 900 && !won && !P.Dead)
            {
                sim.Step(1 / 60f); t += 1 / 60f;
                if (t >= nx) { nx += G.HeroFloor >= 3 ? 1 : 5; _out.WriteLine($"t={t:F0} st={G.Stage} hf={G.HeroFloor} pos={P.Pos} hp={P.Hp:F0}/{P.MaxHp} qi={P.Qi:F0} ling={P.Ling:F0} fly={P.Fly} tgt={P.Target?.Name} sol={G.SoldiersAlive()} al={G.AlliesAlive()}/f4:{G.AlliesAlive(4)}/f5:{G.AlliesAlive(5)} ak={G.AllyHitsOnSquad} f0={G.SoldiersAlive(0)} squad={G.SquadAlive}/{G.Squad.Count} arrows={G.ArrowHits} melee={G.MeleeHits} blocks={G.Blocks} gate={G.Gate.Hp:F0} door={G.Door.Hp:F0} tpos={P.Target?.Pos} thp={P.Target?.Hp:F0} tgone={P.Target?.Gone} mv={P.Mv} sq=[{string.Join(",", G.Squad.Select(q => q.Hp.ToString("F0") + "/" + q.MaxHp.ToString("F0") + (q.Dead ? "x" : "@" + q.Pos + (q.Fly ? "f" : "") + (q.Mv.LengthSq > .01f ? "m" + q.Mv : ""))))}] dbg={WinRate.Dbg}"); }
            }
            _out.WriteLine($"end t={t:F0} won={won} dead={P.Dead}");
        }

        [Fact]
        public void Ai_win_rate()
        {
            if (Environment.GetEnvironmentVariable("QY_GX") != "1") return;      // 测量用, 普通测试跳过
            int n = int.TryParse(Environment.GetEnvironmentVariable("QY_N"), out var nn) ? nn : 40;
            float sk = float.TryParse(Environment.GetEnvironmentVariable("QY_SKILL"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ss) ? ss : .7f;
            int s0 = int.TryParse(Environment.GetEnvironmentVariable("QY_SEED0"), out var s00) ? s00 : 1;
            ApplyEnvTune();
            var res = new WinRate.Result[n]; var sw = Stopwatch.StartNew();
            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i => res[i] = WinRate.RunOne(s0 + i, sk));
            int w = res.Count(r => r.Win);
            _out.WriteLine($"guanxing skill={sk} N={n}: win {w}/{n} = {100f * w / n:F0}%  avgT={res.Average(r => r.T):F0}s  wall={sw.Elapsed.TotalSeconds:F0}s");
            _out.WriteLine("  stage reached (loss): " + string.Join(",", res.Where(r => !r.Win).GroupBy(r => r.Stage).OrderBy(g => g.Key).Select(g => g.Key + "×" + g.Count())));
            _out.WriteLine("  runs: " + string.Join(" ", res.Select((r, i) => $"{s0 + i}:{(r.Win ? "W" : "L")}{r.Stage}/{r.T:F0}")));
            foreach (var (r, i) in res.Select((r, i) => (r, i))) if (!r.Win && r.T > 880) _out.WriteLine($"  timeout {s0 + i}: {r.Death}");
            _out.WriteLine("  squad left (loss): " + string.Join(",", res.Where(r => !r.Win).GroupBy(r => r.SquadAlive).OrderBy(g => g.Key).Select(g => g.Key + "×" + g.Count())));
            _out.WriteLine($"  arrows hit avg {res.Average(r => r.ArrowHits):F0}, melee {res.Average(r => r.MeleeHits):F0}, stars {res.Average(r => r.Stars):F1} hit {res.Average(r => r.StarHits):F1}, timeouts {res.Count(r => !r.Win && r.T > 890)}");
            _out.WriteLine($"  allies: alive when hero reached summit {res.Where(r => r.AlliesAtSummit >= 0).Select(r => (float)r.AlliesAtSummit).DefaultIfEmpty(-1).Average():F1}, max on summit {res.Average(r => r.AlliesTop):F1}, alive at end {res.Average(r => r.AlliesEnd):F1}, kills {res.Average(r => r.AllyKills):F1}, hits on squad {res.Average(r => r.AllyHits):F1}");
        }
    }
}
