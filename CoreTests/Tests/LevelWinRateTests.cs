using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Qingyun.Core;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 剧情关卡胜率(无头模拟): 主角仍是 IsPlayer(关卡逻辑照常认他), 但每帧交给 AiBrain(技能 .7 ≈ 普通玩家)驱动(Sim.PlayerProxy),
    /// 少数关卡叠加"目标意图"(古修洞府: 破禁 → 夺宝 → 冲出洞口)。每关 N 个种子, 统计主角胜率。
    /// 正道第 1–3 章(puppet / zhaoling / cloudgroup / town_blood_pit)、邪道第 1–3 章(evil_ambush / evil_temple / evil_palace)。
    /// 测量很慢, 默认跳过: 设环境变量 QY_WINRATE=1 才跑(QY_LEVELS=逗号分隔关卡, QY_N=种子数, QY_SKILL=玩家技能)。
    ///   QY_WINRATE=1 dotnet test --filter LevelWinRateTests
    /// </summary>
    [Collection("BloodFormationSerial")]      // 废城(TownPlan)用静态表: 与其他废城测试并行会互相踩
    public class LevelWinRateTests
    {
        readonly ITestOutputHelper _out;
        public LevelWinRateTests(ITestOutputHelper o) { _out = o; }

        public static readonly string[] Levels = { "puppet", "zhaoling", "cloudgroup", "town_blood_pit", "evil_ambush", "evil_temple", "evil_palace" };

        // ================= 场景(与 Game 层 ArenaEnv / EvilEnv 同源) =================
        sealed class ArenaLikeEnv : WorldEnv
        {
            public float Radius = 44;
            public override float TerrainH(float x, float z) { if (Kind == "cloud") return -6; return MathF.Sqrt(x * x + z * z) <= Radius + 6 ? 0 : -30; }
            public override bool Walkable(float x, float z)
            {
                if (Kind == "cloud" || MathF.Sqrt(x * x + z * z) > Radius) return false;
                if (Kind == "mortal_town") foreach (var r in TownPlan.River) if (MathF.Abs(x - r.X) < r.W * .5f && MathF.Abs(z - r.Z) < r.D * .5f) return OnBridge(x, z);
                return true;
            }
            bool OnBridge(float x, float z)
            {
                foreach (var s in Structures)
                {
                    if (s.Kind != StructureKind.Bridge || s.State == StructState.Destroyed) continue;
                    foreach (var b in s.Boxes) if (b.PointInside(new Vec3(x, (b.Y0 + b.Y1) * .5f, z), .2f)) return true;
                }
                return false;
            }
        }
        sealed class MountainEnv : WorldEnv
        {
            public MountainEnv()
            {
                Kind = "mountain_path"; AirOnly = false; FlyRadius = MountainPath.Radius; SpawnX = -22; SpawnZ = 18;
                MinFlyY = MountainPath.WaterY + .6f; FallY = -20; Colliders.AddRange(MountainPath.Rocks(11));
            }
            public override float TerrainH(float x, float z) => MountainPath.Height(x, z);
            public override bool Walkable(float x, float z) => MountainPath.Walkable(x, z);
        }
        sealed class TempleEnv : WorldEnv
        {
            public TempleEnv() { Kind = "lingguang_temple"; AirOnly = false; FlyRadius = 150; Destructible = true; SpawnX = 0; SpawnZ = 118; MinFlyY = -80; FallY = -70; Structures = TemplePlan.Build(); }
            public override float TerrainH(float x, float z) => TemplePlan.Height(x, z);
            public override bool Walkable(float x, float z) => TemplePlan.Walkable(x, z);
        }
        sealed class PalaceEnv : WorldEnv
        {
            public PalaceEnv() { Kind = "gu_palace"; AirOnly = false; FlyRadius = PalacePlan.Radius; Destructible = true; SpawnX = PalacePlan.PlayerSpawn.X; SpawnZ = PalacePlan.PlayerSpawn.Z; MinFlyY = -6; FallY = -9; Structures = PalacePlan.Build(); }
            public override float TerrainH(float x, float z) => PalacePlan.Height(x, z);
            public override bool Walkable(float x, float z) => PalacePlan.Walkable(x, z);
        }

        static readonly object TownLock = new object();
        internal static WorldEnv MakeEnv(string kind)
        {
            switch (kind)
            {
                case "mountain_path": return new MountainEnv();
                case "lingguang_temple": return new TempleEnv();
                case "gu_palace": return new PalaceEnv();
                case "cloud": return new ArenaLikeEnv { Kind = "cloud", SpawnX = 10, SpawnZ = 6, AirOnly = true, Radius = 120 };
                case "mortal_town":
                    lock (TownLock) return new ArenaLikeEnv { Kind = "mortal_town", Radius = 190, SpawnX = 0, SpawnZ = 150, FlyRadius = 205, Destructible = true, Structures = TownPlan.Build(1) };
                default:
                    var e = new ArenaLikeEnv { Kind = kind, SpawnX = 0, SpawnZ = 6, Radius = 44 };
                    for (int i = 0; i < 8; i++) { float a = i * MathF.PI * 2 / 8 + .2f; e.Colliders.Add(new Collider(MathF.Cos(a) * 30, MathF.Sin(a) * 30 - 8, 1.1f, 0, 9)); }
                    return e;
            }
        }

        // ================= 一局 =================
        public sealed class Result { public bool Win, Timeout, Failed; public float T, PHp; public int EAlive; public string Note = ""; }

        static readonly MethodInfo Unstick = typeof(Sim).GetMethod("AiUnstick", BindingFlags.NonPublic | BindingFlags.Instance);

        static AiState PlayerAi(Actor P, float skill, bool evil)
        {
            var L = P.Loadout;
            return new AiState
            {
                Skill = skill, Sense = true, CanFly = true, Want = 10 + skill * 4, AtkMin = 1.8f - skill * .6f, AtkMax = 3.4f - skill, Aggr = 1, WaveP = .18f,
                DefP = MathUtil.Clamp(.5f + skill * .5f, 0, 1), MistUse = true, BeamP = L.Pofog > 0 || L.Nianhua ? (evil ? .9f : .4f) : 0, PalmP = L.Palm ? .35f : 0, YudengP = evil ? .5f : 0,
            };
        }

        public static Result RunOne(string level, int seed, float skill = .7f, float cap = 0, Action<Sim> trace = null)
        {
            WorldEnv env0 = level == "town_blood_pit" ? MakeEnv("mortal_town") : level == "cloudgroup" ? MakeEnv("cloud") : MakeEnv("plaza");
            var sim = new Sim(null, env0, new SimEvents(), new Rng(seed * 7919 + 13));
            sim.EnvFactory = k => k == env0.Kind ? env0 : MakeEnv(k);
            var P0 = sim.CreatePlayer();
            // 与 Game 层剧情入口一致的主角配置(GameApp.Journey.cs)
            P0.Loadout = new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Pofog = 2, Palm = true };
            if (level == "puppet" || level == "zhaoling") P0.Gongfa = new List<GongfaLv> { new GongfaLv("qingyun", 1) };
            else if (level == "cloudgroup") P0.Gongfa = new List<GongfaLv> { new GongfaLv("qingyun", 2), new GongfaLv("guanwei", 1) };
            else if (level == "town_blood_pit") { P0.Gongfa = new List<GongfaLv> { new GongfaLv("qingyun", 2), new GongfaLv("guanwei", 1) }; P0.Realm = 2; }
            sim.EnsurePools(P0); sim.ApplyRealm(P0);
            bool won = false, failed = false; string failText = null;
            sim.OnFightWon = () => won = true; sim.OnEvilFailed = t => { failed = true; failText = t; };
            sim.StartFight(level);
            if (level == "town_blood_pit") sim.Assist = true;
            var P = sim.Player; bool evil = P.Evil || P.Tag == "mohan";
            P.Ai = PlayerAi(P, skill, evil); P.Ai.Sense = sim.HasSenseArt(P);      // 神识法力维持由 AiSenseRest 扣(同玩家 G)
            var unstick = Unstick != null ? (Action<Actor, float>)Unstick.CreateDelegate(typeof(Action<Actor, float>), sim) : null;
            var goal = new PalaceGoal(); var town = new TownGoal(); var lamp = new LampGoal(); var stuck = new StuckEscape(seed);
            sim.PlayerProxy = (A, dt) =>
            {
                A.IsPlayer = false;
                try { AiBrain.Think(A, dt, sim, sim); } finally { A.IsPlayer = true; }
                if (level == "evil_palace") goal.Steer(sim, A, dt);
                else if (level == "town_blood_pit") town.Steer(sim, A, dt);
                else if (level == "evil_temple") lamp.Steer(sim, A, dt);
                unstick?.Invoke(A, dt);
                stuck.Fix(A, dt);
                sim.MoveActor(A, A.Mv, A.WantDash, dt);
            };
            if (cap <= 0) cap = level == "town_blood_pit" ? 600 : 420;
            const float dt0 = 1f / 60f; float t = 0;
            while (t < cap + 4)
            {
                sim.Step(dt0); t += dt0; trace?.Invoke(sim);
                if (won || failed || P.Dead) break;
                if (sim.Mode == GameMode.Fight && sim.FightT > cap) break;
            }
            var r = new Result { Win = won && !P.Dead, Failed = failed, T = sim.FightT, PHp = P.MaxHp > 0 ? P.Hp / P.MaxHp : 0, EAlive = sim.EAlive };
            r.Timeout = !won && !failed && !P.Dead;
            if (failed) r.Note = failText ?? "";
            return r;
        }

        /// <summary>古修洞府的玩家意图: 先打顾长风; 他倒下 / 遁走后破禁(朝禁制发法宝) → 去祭台 / 尸身夺宝 → 飞向洞口。战斗动作仍由 AiBrain 出。</summary>
        sealed class PalaceGoal
        {
            float _shotT;
            public void Steer(Sim s, Actor A, float dt)
            {
                var B = s.PalaceBoss; bool bossUp = B != null && !B.Dead && !B.Gone;
                Vec3? goal = null; bool fly = false;
                if (s.PalaceSeized) { goal = PalacePlan.BossExit; fly = true; }
                else if (bossUp) return;      // 先对付顾长风(常规战斗)
                else if (s.PalaceSealActive)
                {
                    var S = s.Seal; float sd = S.SurfaceDist(A.Pos);
                    if (sd > 10) goal = new Vec3(S.C.X, 0, S.C.Z + S.RZ + 7);
                    _shotT -= dt;
                    if (sd < 24 && _shotT <= 0 && A.Ling > A.MaxLing * .15f && A.CastT <= 0)
                    {
                        var aim = new Vec3(S.C.X, S.C.Y + 4, S.C.Z);
                        if (s.FireSword(A, aim, null, null, false) || s.FireSword(A, aim, null, null, true)) _shotT = .7f;
                    }
                }
                else goal = s.PalaceTreasureAt;
                if (goal == null) return;
                var g = goal.Value; var d = new Vec3(g.X - A.Pos.X, 0, g.Z - A.Pos.Z); float dl = d.Length;
                if (dl < .5f) return;
                var mv = d / dl;
                if (A.Fly)
                {
                    float wantY = fly ? MathF.Max(s.Env.TerrainH(A.Pos.X, A.Pos.Z), s.Env.TerrainH(A.Pos.X + mv.X * 10, A.Pos.Z + mv.Z * 10)) + 12f : s.Env.TerrainH(A.Pos.X, A.Pos.Z) + .3f;
                    mv.Y = MathUtil.Clamp((wantY - A.Pos.Y) * .5f, -1, 1);
                }
                else if (fly && A.St.CanFly && A.Ling > A.MaxLing * .1f) s.CloudCast(A);
                A.Mv = mv.LengthSq > 1 ? mv.Normalized() : mv; A.WantDash = dl > 12 && A.Ling > A.MaxLing * .2f; A.WantLand = !fly;
                if (dl > 2) A.Yaw = MathUtil.LookYaw(mv.X, mv.Z);
            }
        }

        /// <summary>血池大阵的玩家意图: 阵罩未破时靠近到 30 米内, 法力够就朝阵罩发飞剑 / 剑气(玩家都知道要先破阵); 阵破后常规战斗。</summary>
        sealed class TownGoal
        {
            float _shotT;
            public void Steer(Sim s, Actor A, float dt)
            {
                var F = s.Formation; if (F == null || !F.On) return;
                var d = new Vec3(F.C.X - A.Pos.X, 0, F.C.Z - A.Pos.Z); float dl = d.Length, surf = dl - F.R;
                if (surf > 26 && A.Ling > A.MaxLing * .35f)
                {
                    var mv = d / dl; if (A.Fly) mv.Y = MathUtil.Clamp((F.C.Y + (surf > 40 ? 18 : 9) - A.Pos.Y) * .3f, -1, 1);      // 越过屋顶再降下
                    A.Mv = mv.LengthSq > 1 ? mv.Normalized() : mv; A.WantDash = false;
                }
                _shotT -= dt;
                if (surf < 30 && _shotT <= 0 && A.Ling > A.MaxLing * .3f && A.CastT <= 0)
                {
                    var aim = new Vec3(F.C.X, F.C.Y + 5, F.C.Z);
                    if (s.FireSword(A, aim, null, null, false)) _shotT = 1.1f;
                    else if (A.Loadout.Wave && A.WaveCd <= 0 && s.FireWave(A, aim, null, false)) _shotT = 1.1f;
                }
            }
        }

        /// <summary>灵光寺的玩家意图: 心灯未毁时朝大殿推进, 30 米内法力够就朝心灯发法宝(灯在, 正道弟子回血回蓝); 灯毁后常规战斗。</summary>
        sealed class LampGoal
        {
            float _shotT;
            public void Steer(Sim s, Actor A, float dt)
            {
                var L = s.EvilLamp; if (L == null || L.State == StructState.Destroyed) return;
                var lp = TemplePlan.LampPos; var d = new Vec3(lp.X - A.Pos.X, 0, lp.Z - A.Pos.Z); float dl = d.Length;
                if (dl > 22 && A.Ling > A.MaxLing * .3f && A.Hp > A.MaxHp * .4f)
                {
                    var mv = d / dl; if (A.Fly) mv.Y = MathUtil.Clamp((lp.Y + 8 - A.Pos.Y) * .3f, -1, 1);
                    A.Mv = mv.LengthSq > 1 ? mv.Normalized() : mv;
                }
                _shotT -= dt;
                if (dl < 30 && _shotT <= 0 && A.Ling > A.MaxLing * .25f && A.CastT <= 0)
                {
                    var aim = new Vec3(lp.X, lp.Y + .6f, lp.Z);
                    if (s.FireSword(A, aim, null, null, false)) _shotT = 1f;
                }
            }
        }

        /// <summary>卡在屋里(想走却 2 秒挪不到半米, 多半是飞进了有顶的房子): 换个随机水平方向并下降走 1.5 秒(真人会找门出去)。</summary>
        sealed class StuckEscape
        {
            readonly Random _r; Vec3 _p0; float _t, _escT; Vec3 _dir;
            public StuckEscape(int seed) { _r = new Random(seed); }
            public void Fix(Actor A, float dt)
            {
                if (_escT > 0) { _escT -= dt; A.Mv = _dir; A.WantDash = false; return; }
                _t += dt; if (_t < 2) return;
                bool want = A.Mv.LengthSq > .25f; float moved = new Vec3(A.Pos.X - _p0.X, 0, A.Pos.Z - _p0.Z).Length;
                _t = 0; _p0 = A.Pos;
                if (want && moved < .5f) { double a = _r.NextDouble() * Math.PI * 2; _dir = new Vec3((float)Math.Cos(a), A.Fly ? -.4f : 0, (float)Math.Sin(a)).Normalized(); _escT = 1.5f; }
            }
        }

        // ================= 测量 =================
        public static (int W, int L, int TO, float AvgT, string Notes) Measure(string level, int n, float skill, int seed0 = 1)
        {
            var res = new Result[n];
            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = level == "town_blood_pit" ? 1 : Math.Max(1, Environment.ProcessorCount - 1) }, i => res[i] = RunOne(level, seed0 + i, skill));      // 废城: TownPlan 用静态表, 只能串行
            int w = res.Count(r => r.Win), to = res.Count(r => r.Timeout), l = n - w - to;
            var notes = string.Join("; ", res.Where(r => r.Failed).GroupBy(r => r.Note).Select(g => g.Key + "×" + g.Count()));
            return (w, l, to, res.Average(r => r.T), notes);
        }

        [Fact]
        public void Story_level_win_rates()
        {
            if (Environment.GetEnvironmentVariable("QY_WINRATE") != "1") return;      // 测量用, 普通测试跳过
            int n = int.TryParse(Environment.GetEnvironmentVariable("QY_N"), out var nn) ? nn : 40;
            float sk = float.TryParse(Environment.GetEnvironmentVariable("QY_SKILL"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ss) ? ss : .7f;
            var lv = Environment.GetEnvironmentVariable("QY_LEVELS"); var list = string.IsNullOrEmpty(lv) ? Levels : lv.Split(',');
            var sb = new System.Text.StringBuilder();
            var tune = Environment.GetEnvironmentVariable("QY_TUNE");      // 调参: "PalaceBossSkill=.8;CloudGuishou=false" 临时改 StoryTune 字段
            if (!string.IsNullOrEmpty(tune))
            {
                foreach (var kv in tune.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var p = kv.Split('='); var f = typeof(StoryTune).GetField(p[0].Trim(), BindingFlags.Public | BindingFlags.Static);
                    Assert.True(f != null, "StoryTune." + p[0]);
                    f.SetValue(null, Convert.ChangeType(p[1].Trim(), f.FieldType, System.Globalization.CultureInfo.InvariantCulture));
                }
                sb.AppendLine("tune " + tune); _out.WriteLine("tune " + tune);
            }
            foreach (var L in list)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var m = Measure(L, n, sk);
                string line = $"{L}: win {m.W}/{n} = {100f * m.W / n:0}%  lose {m.L}  timeout {m.TO}  avgT {m.AvgT:0}s  [{sw.Elapsed.TotalSeconds:0}s wall] {m.Notes}";
                _out.WriteLine(line); sb.AppendLine(line);
            }
            System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "qy_winrate.txt"), DateTime.Now.ToString("HH:mm:ss") + " sk=" + sk + "\n" + sb);
        }

        /// <summary>冒烟: 每个剧情关卡用代理主角跑几秒不抛异常(普通测试套件里跑, 很快)。</summary>
        [Fact]
        public void Proxy_runs_every_story_level()
        {
            foreach (var L in Levels)
            {
                var r = RunOne(L, 1, .7f, cap: 6);
                Assert.True(r.T > 0 || r.Win || r.Failed, L);
            }
        }

        /// <summary>
        /// 同境界白板一致: 剧情关卡开场时, 每名修士(敌、我、友)的气血 / 法力 / 护体真气上限都等于按境界、小境界、功法重算的值(没有章节专属倍率)。
        /// 妖禽(血羽鸦)、妖兽不是修士, 不在此列。
        /// </summary>
        [Theory]
        [InlineData("puppet")] [InlineData("zhaoling")] [InlineData("cloudgroup")] [InlineData("town_blood_pit")] [InlineData("evil_ambush")] [InlineData("evil_palace")]
        public void Story_cultivators_use_realm_baseline(string level)
        {
            int checkedN = 0; bool done = false;
            RunOne(level, 3, .7f, cap: .05f, trace: s =>
            {
                if (done || s.Mode != GameMode.Fight) return; done = true;
                foreach (var a in s.Actors)
                {
                    if (a.Dead || a.Gone || a.Kind == "blood_bird" || a.Kind == "hunt_beast" || (a.Kind != null && a.Kind.StartsWith("beast_plate"))) continue;
                    float hp = a.MaxHp, ling = a.MaxLing, qi = a.MaxQi;
                    s.CalcStats(a);
                    float lingWant = a.MaxLing * (1 + Sim.TingyuLingLv * s.GongfaLv(a, "tingyu"));      // 听雨诀的法力加成在 TingyuTick 里补(功法, 不是章节倍率)
                    Assert.True(MathF.Abs(hp - a.MaxHp) < .01f, $"{level} {a.Name} 气血上限 {hp} ≠ 白板 {a.MaxHp}");
                    Assert.True(MathF.Abs(ling - a.MaxLing) < .01f || MathF.Abs(ling - lingWant) < .01f, $"{level} {a.Name} 法力上限 {ling} ≠ 白板 {a.MaxLing}");
                    Assert.True(MathF.Abs(qi - a.MaxQi) < .01f, $"{level} {a.Name} 护体真气上限 {qi} ≠ 白板 {a.MaxQi}");
                    checkedN++;
                }
            });
            Assert.True(checkedN >= 2, level);
        }

        /// <summary>
        /// 原始编成(用户设计, 不拿人数调难度): 邪一 韩松 + 苏芷(筑基初期), 墨寒筑基后期, 唯一特许的加员是一只筑基初期的血羽鸦;
        /// 邪二 明灯禅师 + 林川 / 秦岳 / 白露都在场, 墨寒 + 结丹血羽鸦; 邪三 墨寒独闯(无血羽鸦), 顾长风一人。
        /// </summary>
        [Fact]
        public void Evil_story_original_lineups()
        {
            foreach (var L in new[] { "evil_ambush", "evil_temple", "evil_palace" })
            {
                bool done = false;
                RunOne(L, 1, .7f, cap: .05f, trace: s =>
                {
                    if (done || s.Mode != GameMode.Fight) return; done = true;
                    var foes = s.Actors.Where(a => a.Team == Team.Enemy && !a.Dead && !a.Gone).Select(a => a.Name).OrderBy(x => x).ToArray();
                    var birds = s.Actors.Where(a => a.Kind == "blood_bird" && a.Team == Team.Player && !a.Gone).ToList();
                    if (L == "evil_ambush")
                    {
                        Assert.Equal(new[] { "苏芷", "韩松" }.OrderBy(x => x), foes);
                        Assert.All(s.Actors.Where(a => a.Team == Team.Enemy), a => { Assert.Equal(1, a.Realm); Assert.Equal(0, a.Stage); });
                        Assert.Equal(1, s.Player.Realm); Assert.Equal(2, s.Player.Stage);
                        Assert.Single(birds); Assert.Equal(1, birds[0].Realm); Assert.Equal(0, birds[0].Stage);      // 一只筑基初期的鸟
                    }
                    else if (L == "evil_temple")
                    {
                        Assert.Equal(new[] { "明灯禅师", "林川", "秦岳", "白露" }.OrderBy(x => x), foes);
                        Assert.Single(birds); Assert.Equal(2, birds[0].Realm);
                    }
                    else
                    {
                        Assert.Equal(new[] { "顾长风" }, foes); Assert.Empty(birds);
                    }
                });
                Assert.True(done, L);
            }
        }
    }
}
