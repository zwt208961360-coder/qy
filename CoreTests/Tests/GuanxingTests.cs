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
        public void Plan_has_durable_tower_and_dozens_of_mortals()
        {
            var L = GuanxingPlan.Build();
            Assert.Contains(L, s => s.Name == "观星门" && !s.Indestructible);
            Assert.Contains(L, s => s.Name == "楼门");
            for (int k = 1; k <= 4; k++) { Assert.Contains(L, s => s.Name == "星锁" + k && s.Indestructible); Assert.Contains(L, s => s.Name == "镇星符柱" + k); }
            Assert.All(L.Where(s => s.Name.StartsWith("楼墙")), s => Assert.True(s.MaxHp >= 30000));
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
            Assert.All(G.Soldiers.Where(s => s.Floor > 0), s => Assert.True(s.A.Gone));
            Assert.All(G.Soldiers.Where(s => s.Floor == 0), s => Assert.False(s.A.Gone));
            Assert.NotNull(G.Gate); Assert.NotNull(G.Door); for (int k = 1; k <= 4; k++) { Assert.NotNull(G.Anchors[k]); Assert.NotNull(G.Grilles[k]); }
        }

        [Fact]
        public void Outside_no_fly_cap_and_tower_confine()
        {
            var sim = NewSim(2); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var P = sim.Player; sim.CloudCast(P); P.Pos = new Vec3(0, 20, 100);
            sim.Step(1 / 60f);
            Assert.True(P.Pos.Y <= GuanxingPlan.OutsideCapY + .01f, "禁空: " + P.Pos);
            P.Pos = new Vec3(31.5f, 20, -20); sim.Step(1 / 60f);      // 从二层窗口出去 → 挡回楼内
            Assert.True(GuanxingPlan.InTower(P.Pos.X, P.Pos.Z, .5f), "楼身血幕: " + P.Pos);
        }

        [Fact]
        public void Progression_anchors_open_grilles_and_squad_spawns_then_win()
        {
            var sim = NewSim(3); bool won = false; sim.OnFightWon = () => won = true;
            sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player;
            sim.DamageStructure(G.Gate, 1e6f, P); sim.Step(1 / 60f); Assert.Equal(1, G.Stage);
            sim.DamageStructure(G.Door, 1e6f, P); sim.Step(1 / 60f); Assert.Equal(2, G.Stage);
            for (int k = 1; k <= 4; k++)
            {
                Assert.NotEqual(StructState.Destroyed, G.Grilles[k].State);
                sim.DamageStructure(G.Anchors[k], 1e6f, P); sim.Step(1 / 60f);
                Assert.Equal(StructState.Destroyed, G.Grilles[k].State);
                Assert.Equal(k + 2, G.Stage);
                Assert.True(G.Awake[k + 1], "上一层被唤醒");
            }
            Assert.True(G.SummitSpawned); Assert.False(G.AmbushSpawned);
            P.Pos = new Vec3(-20, GuanxingPlan.FloorY(3) + .1f, -20); P.Fly = false; P.OnGround = true; sim.Step(1 / 60f);
            Assert.True(G.AmbushSpawned); Assert.Equal(6, G.Squad.Count);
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
            var P = sim.Player; P.Pos = new Vec3(0, 0, 90);      // 门外 30 米: 墙头弓手射程内
            foreach (var a in sim.Gx.Allies) a.A.Gone = true;      // 只看陆沉一人(禁军另测)
            float hp0 = P.Hp + P.Qi;
            for (int i = 0; i < 60 * 12; i++) { P.Pos = new Vec3(0, 0, 90); P.Vel = Vec3.Zero; sim.Step(1 / 60f); }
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
            sim.DamageStructure(G.Gate, 1e6f, P); sim.DamageStructure(G.Door, 1e6f, P); sim.DamageStructure(G.Anchors[1], 1e6f, P);
            foreach (var e in G.Soldiers) e.A.Gone = true;      // 只看走位: 敌人撤掉
            var at = new Vec3(-16, GuanxingPlan.FloorY(2) + .05f, -40);
            for (int i = 0; i < 60 * 60; i++) { P.Pos = at; P.Vel = Vec3.Zero; P.Fly = false; P.OnGround = true; sim.Step(1 / 60f); }
            var up = G.Allies.Where(s => s.Floor == 2 && !s.A.Gone).ToList();
            Assert.True(up.Count >= 10, "上到二层的禁军: " + up.Count + " floors=" + string.Join(",", G.Allies.Select(s => s.Floor)));
            Assert.All(up, s => Assert.InRange(s.A.Pos.Y, GuanxingPlan.FloorY(2) - .1f, GuanxingPlan.FloorY(2) + 1f));
            Assert.All(G.Allies.Where(s => s.Role == GuanxingPlan.Role.Cavalry), s => Assert.Equal(0, s.Floor));      // 骑兵留在外院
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
            var s = sim.Gx.Soldiers.First(x => x.Role == GuanxingPlan.Role.Cavalry && x.Floor == 0); var A = s.A;
            var P = sim.Player; var at = new Vec3(A.Pos.X + 26, 0, A.Pos.Z); float vmax = 0; bool charged = false;
            for (int i = 0; i < 60 * 5; i++)
            {
                P.Pos = at; P.Vel = Vec3.Zero; P.Fly = false; P.OnGround = true; sim.Step(1 / 60f);
                if (s.Act == GxAct.Charge) charged = true; vmax = MathF.Max(vmax, A.Hspeed);
            }
            Assert.True(charged, "骑兵冲锋"); Assert.True(vmax > 10f, "冲锋速度: " + vmax);
        }

        [Fact]
        public void Structures_are_very_durable()
        {
            var sim = NewSim(10); sim.StartFight(Sim.GxKind); sim.Ready = 0;
            var wall = sim.Env.Structures.First(x => x.Name.StartsWith("楼墙·2层")); var pillar = sim.Env.Structures.First(x => x.Name.StartsWith("大柱"));
            for (int i = 0; i < 20; i++) { sim.DamageStructure(wall, 1000, sim.Player); sim.DamageStructure(pillar, 300, sim.Player); }      // 二十道剑气 / 二十剑
            Assert.NotEqual(StructState.Destroyed, wall.State); Assert.NotEqual(StructState.Destroyed, pillar.State);
            Assert.All(sim.Env.Structures.Where(x => x.Name.StartsWith("星锁")), g => { sim.DamageStructure(g, 1e6f, sim.Player); Assert.NotEqual(StructState.Destroyed, g.State); });      // 星锁打不坏, 只能碎符柱
            Assert.True(sim.Gx.Gate.MaxHp >= 2000 && sim.Gx.Anchors[1].MaxHp >= 2000);
        }

        [Fact]
        public void Summit_squad_holds_the_armillary_until_the_hero_climbs()
        {
            var sim = NewSim(11); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player;
            sim.DamageStructure(G.Gate, 1e6f, P); sim.DamageStructure(G.Door, 1e6f, P); for (int k = 1; k <= 4; k++) sim.DamageStructure(G.Anchors[k], 1e6f, P);
            P.Pos = new Vec3(-14, 0.05f, -6); P.Fly = false; P.OnGround = true;      // 主角还在一层
            for (int i = 0; i < 60 * 8; i++) { P.Pos = new Vec3(-14, 0.05f, -6); sim.Step(1 / 60f); }
            Assert.True(G.SummitSpawned);
            Assert.All(G.Squad, q => Assert.True(q.Pos.Y > GuanxingPlan.SummitY - 1, q.Name + " 下楼了: " + q.Pos));
        }

        [Fact]
        public void Deputy_channels_until_the_hero_comes_close_or_he_is_hurt()
        {
            var sim = NewSim(13); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; var P = sim.Player;
            sim.DamageStructure(G.Gate, 1e6f, P); sim.DamageStructure(G.Door, 1e6f, P); for (int k = 1; k <= 4; k++) sim.DamageStructure(G.Anchors[k], 1e6f, P);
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
            for (int i = 0; i < 60 * 40 && !P.Dead; i++) { P.Pos = new Vec3(0, 0, 90); P.Vel = Vec3.Zero; sim.Step(1 / 60f); }
            Assert.True(P.Dead, "站在箭雨里会死"); Assert.Equal(GameMode.Dead, sim.Mode); Assert.False(sim.Gx.Won); Assert.False(won);
        }

        // ================= 无头步进耗时 =================
        [Fact]
        public void Headless_step_time()
        {
            var sim = NewSim(6); sim.StartFight(Sim.GxKind); sim.Ready = 0; sim.T.God = true;
            var G = sim.Gx; foreach (var s in G.Soldiers) { s.Active = true; s.A.Gone = false; }      // 最坏情况: 全楼的兵都醒着
            for (int f = 0; f < 6; f++) G.Awake[f] = true;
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
                    if (G0 != null) { int hf0 = GuanxingPlan.FloorOf(A.Pos); foreach (var x in sim.Actors) if (x.Team == Team.Enemy && !x.Dead && !x.Gone && GuanxingPlan.FloorOf(x.Pos) != hf0 && x.Chest.DistanceTo(A.Chest) > 6) { x.Gone = true; hidden.Add(x); } }
                    A.IsPlayer = false;
                    try { AiBrain.Think(A, dt, sim, sim); } finally { A.IsPlayer = true; foreach (var x in hidden) x.Gone = false; }
                    goal.Steer(sim, A, dt);
                    if (A.Ai != null && !A.Ai.CanFly && A.Fly) { A.WantLand = true; var m = A.Mv; m.Y = -1; A.Mv = m; }
                    var d0 = Dbg ?? ""; if (d0 == "up" || d0 == "out" || d0.StartsWith("obj")) { if (A.Ai != null) A.Ai.NavCount = 0; } else unstick?.Invoke(A, dt);
                    goal.Unstuck(A, dt);
                    sim.MoveActor(A, A.Mv, A.WantDash, dt);
                };
            }

            /// <summary>玩家意图: 破观星门 → 破楼门 → 每层去符柱轰碎 → 从天井上楼; 身边有敌(修士 35 米内 / 凡人 9 米内)先打; 观星台交给 AiBrain。</summary>
            sealed class Goal
            {
                readonly Random _r; float _shotT; Vec3 _p0; float _t, _escT; Vec3 _dir; int _restFloor = -1; float _restT;
                public static float RestMax = 30, RallyMax = 45;
                public Goal(int seed) { _r = new Random(seed); }
                public void Steer(Sim s, Actor A, float dt)
                {
                    var G = s.Gx; if (G == null || G.Won) return;
                    _shotT -= dt; Dbg = "";
                    int hf = GuanxingPlan.FloorOf(A.Pos);
                    bool sqNear = false; foreach (var q in G.Squad) if (!q.Dead && q.Chest.DistanceTo(A.Chest) < 35 && GuanxingPlan.FloorOf(q.Pos) == hf) sqNear = true;
                    if (A.Ai != null) { A.Ai.Prefer = "fighter"; A.Ai.CanFly = hf == 0 || G.Stage >= 6 || sqNear; }      // 楼内打凡人贴地(省法力); 上楼/对修士才驾云
                    if (A.TiaoxiT > 0) { Dbg = "tiaoxi"; A.Mv = Vec3.Zero; return; }
                    float nearE = 1e9f;
                    foreach (var q in G.Squad) if (!q.Dead) nearE = MathF.Min(nearE, q.Chest.DistanceTo(A.Chest) * .5f);
                    foreach (var x in G.Soldiers) if (!x.A.Dead && !x.A.Gone && x.Active) nearE = MathF.Min(nearE, x.A.Chest.DistanceTo(A.Chest));
                    if (nearE > 16 && (A.Hp < A.MaxHp * .8f || A.Ling < A.MaxLing * .4f) && s.CastTiaoxi(A)) { Dbg = "tiaoxi"; A.Mv = Vec3.Zero; return; }      // 周围清净: 调息回血回蓝
                    if (sqNear) { Dbg = "squad"; return; }      // 修士在旁: 常规战斗
                    if (A.Hp < A.MaxHp * .3f && A.Ling > 20) { Dbg = "lowhp"; return; }      // 重伤: 交给 AiBrain(会调息/退)
                    int st = G.Stage; int want = st == 0 ? 0 : st == 1 ? 0 : st <= 5 ? st - 1 : 5;
                    Vec3 tgt; Structure obj = null; float standOff = 14;
                    if (st == 0) { obj = G.Gate; tgt = new Vec3(0, 0, GuanxingPlan.CZ1 + 12); }
                    else if (st == 1) { obj = G.Door; tgt = new Vec3(0, 0, GuanxingPlan.TC.Z + GuanxingPlan.TH + 12); }
                    else if (st <= 5) { obj = G.Anchors[st - 1]; tgt = new Vec3(obj.X * .6f, GuanxingPlan.FloorY(st - 1), obj.Z * .6f + GuanxingPlan.TC.Z * .4f); standOff = 9; }
                    else tgt = new Vec3(0, GuanxingPlan.SummitY, GuanxingPlan.TC.Z);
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
                        if (!A.Fly && A.St.CanFly && A.Ling > 30) s.CloudCast(A);
                        var c = GuanxingPlan.TC; float topY = want >= 5 ? GuanxingPlan.SummitY + 2 : GuanxingPlan.FloorY(want) + 1.5f;
                        if (!GuanxingPlan.InAtrium(A.Pos.X, A.Pos.Z, 2.5f)) { var d = new Vec3(c.X - A.Pos.X, 0, c.Z - A.Pos.Z); mv = d.Normalized(); mv.Y = MathUtil.Clamp((GuanxingPlan.FloorY(hf) + 2.5f - A.Pos.Y) * .4f, -1, 1); }
                        else mv = new Vec3((c.X - A.Pos.X) * .1f, A.Pos.Y < topY ? 1 : 0, (c.Z - A.Pos.Z) * .1f);
                        A.Mv = mv; A.WantDash = false; A.WantLand = false; Dbg = "up"; return;
                    }
                    Dbg = $"obj od={(obj != null ? new Vec3(obj.X, 0, obj.Z).DistanceTo(new Vec3(A.Pos.X, 0, A.Pos.Z)) : 0):F1} ohp={obj?.Hp:F0}";
                    var to = new Vec3(tgt.X - A.Pos.X, 0, tgt.Z - A.Pos.Z); float dl = to.Length;
                    if (obj != null && obj.State != StructState.Destroyed)
                    {
                        var aim = new Vec3(obj.X, (obj.Boxes.Count > 0 ? (obj.Boxes[0].Y0 + obj.Boxes[0].Y1) * .5f : 2), obj.Z);
                        float od = aim.DistanceTo(A.Chest);
                        if (od < 32) Shoot(s, A, aim);
                        if (od < standOff) { A.Mv = new Vec3(0, A.Fly ? MathUtil.Clamp((aim.Y + 1 - A.Pos.Y) * .3f, -1, 1) : 0, 0); A.Yaw = MathUtil.LookYaw(aim.X - A.Pos.X, aim.Z - A.Pos.Z); return; }
                    }
                    if (dl < 1.5f) return;
                    mv = to / dl; if (A.Fly) mv.Y = MathUtil.Clamp((tgt.Y + 2f - A.Pos.Y) * .4f, -1, 1);
                    A.Mv = mv; A.WantDash = dl > 14 && A.Ling > A.MaxLing * .35f; A.WantLand = hf == 0;
                    A.Yaw = MathUtil.LookYaw(mv.X, mv.Z);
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

            public sealed class Result { public bool Win; public float T; public int Stage, MaxFloor, SquadAlive, ArrowHits, MeleeHits, Stars, StarHits, AllyHits, AllyKills, AlliesEnd, AlliesTop, AlliesAtSummit; public string Death = ""; }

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
                    if (full && sim.Gx != null && ((sim.Gx.AmbushSpawned && !a0) || (sim.Gx.SummitSpawned && !s0))) { a0 = sim.Gx.AmbushSpawned; s0 = sim.Gx.SummitSpawned; P.Hp = P.MaxHp; P.Ling = P.MaxLing; P.Qi = P.MaxQi; }
                }
                var G = sim.Gx;
                return new Result { Win = won && !P.Dead, T = sim.FightT, Stage = G?.Stage ?? -1, MaxFloor = G?.MaxFloor ?? -1, SquadAlive = G?.SquadAlive ?? -1, ArrowHits = G?.ArrowHits ?? 0, MeleeHits = G?.MeleeHits ?? 0, Stars = G?.StarN ?? 0, StarHits = G?.StarHits ?? 0,
                    AllyHits = G?.AllyHitsOnSquad ?? 0, AllyKills = G?.AllyKills ?? 0, AlliesEnd = G?.AlliesAlive() ?? 0, AlliesTop = topMax, AlliesAtSummit = atSummit,
                    Death = $"pos={P.Pos} hp={P.Hp:F0} hf={G?.HeroFloor} tgt={P.Target?.Name}@{P.Target?.Pos} sq=[{(G == null ? "" : string.Join(",", G.Squad.Select(q => q.Name + ":" + q.Hp.ToString("F0") + (q.Dead ? "x" : "") + "@" + q.Pos)))}] dbg={Dbg}" };
            }
        }

        void ApplyEnvTune()
        {
            static float Env(string k, float d) => float.TryParse(Environment.GetEnvironmentVariable(k), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : d;
            static int EnvI(string k, int d) => int.TryParse(Environment.GetEnvironmentVariable(k), out var v) ? v : d;
            GxTune.AllyArchers = EnvI("QY_AA", GxTune.AllyArchers); GxTune.AllyShields = EnvI("QY_AS", GxTune.AllyShields); GxTune.AllySpears = EnvI("QY_AP", GxTune.AllySpears); GxTune.AllyCavalry = EnvI("QY_AC", GxTune.AllyCavalry);
            GxTune.AllyClimbT = Env("QY_CLIMB", GxTune.AllyClimbT); GxTune.SummitHoldT = Env("QY_HOLD", GxTune.SummitHoldT);
            GxTune.AllyRally = EnvI("QY_RALLY", GxTune.AllyRally ? 1 : 0) != 0;
            GxTune.SquadPreferHero = EnvI("QY_PREF", GxTune.SquadPreferHero ? 1 : 0) != 0;
            for (int i = 0; i < GuanxingPlan.Squad.Length; i++)
            {   // 小队境界/功法覆写(测量用): QY_ST_宁无归=1 → 结丹中期; QY_GF_宁无归=2
                var d = GuanxingPlan.Squad[i]; d.Stage = EnvI("QY_ST_" + d.Name, d.Stage); d.Realm = EnvI("QY_RL_" + d.Name, d.Realm); d.Gf = EnvI("QY_GF_" + d.Name, d.Gf); d.Floor = EnvI("QY_FL_" + d.Name, d.Floor); GuanxingPlan.Squad[i] = d;
            }
            _out.WriteLine("  squad: " + string.Join(" ", GuanxingPlan.Squad.Select(d => $"{d.Name}{d.Realm}.{d.Stage}gf{d.Gf}@{d.Floor}")) + $" preferHero={GxTune.SquadPreferHero}");
            GxTune.AllyDeputyK = Env("QY_DEPK", GxTune.AllyDeputyK); GxTune.ChannelHpK = Env("QY_CHK", GxTune.ChannelHpK); GxTune.ChannelR = Env("QY_CHR", GxTune.ChannelR);
            GxTune.SquadSkill = Env("QY_SSK", GxTune.SquadSkill); GxTune.LeaderSkill = Env("QY_LSK", GxTune.LeaderSkill); GxTune.SquadDefP = Env("QY_DEFP", GxTune.SquadDefP); GxTune.SquadBeamP = Env("QY_BEAM", GxTune.SquadBeamP);
            GxTune.StarT = Env("QY_START", GxTune.StarT); GxTune.StarDmg = Env("QY_STARDMG", GxTune.StarDmg);
            GxTune.ArrowDmg = Env("QY_ARROW", GxTune.ArrowDmg); GxTune.FireK = Env("QY_FIREK", GxTune.FireK); GxTune.ArrowSpread = Env("QY_SPREAD", GxTune.ArrowSpread);
            _out.WriteLine($"  tune: allies a{GxTune.AllyArchers}/s{GxTune.AllyShields}/p{GxTune.AllySpears}/c{GxTune.AllyCavalry} climb={GxTune.AllyClimbT} rally={GxTune.AllyRally} depK={GxTune.AllyDeputyK} chan={GxTune.ChannelR}m/{GxTune.ChannelHpK} hold={GxTune.SummitHoldT} squad skill {GxTune.SquadSkill}/{GxTune.LeaderSkill} beam {GxTune.SquadBeamP}");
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
                if (t >= nx) { nx += G.SummitSpawned || G.AmbushSpawned && G.SquadAlive > 0 ? 1 : 5; _out.WriteLine($"t={t:F0} st={G.Stage} hf={G.HeroFloor} pos={P.Pos} hp={P.Hp:F0}/{P.MaxHp} qi={P.Qi:F0} ling={P.Ling:F0} fly={P.Fly} tgt={P.Target?.Name} sol={G.SoldiersAlive()} al={G.AlliesAlive()}/f4:{G.AlliesAlive(4)}/f5:{G.AlliesAlive(5)} ak={G.AllyHitsOnSquad} f0={G.SoldiersAlive(0)} squad={G.SquadAlive}/{G.Squad.Count} arrows={G.ArrowHits} melee={G.MeleeHits} blocks={G.Blocks} gate={G.Gate.Hp:F0} door={G.Door.Hp:F0} tpos={P.Target?.Pos} thp={P.Target?.Hp:F0} tgone={P.Target?.Gone} mv={P.Mv} sq=[{string.Join(",", G.Squad.Select(q => q.Hp.ToString("F0") + "/" + q.MaxHp.ToString("F0") + (q.Dead ? "x" : "@" + q.Pos + (q.Fly ? "f" : "") + (q.Mv.LengthSq > .01f ? "m" + q.Mv : ""))))}] dbg={WinRate.Dbg}"); }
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
