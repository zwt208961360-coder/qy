using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xunit;
using Xunit.Abstractions;
using Qingyun.Core;
namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 飞剑轨迹(「莫名其妙的飞」): 在可重复的场景里发剑, 逐帧记录剑的位置/朝向, 用客观指标判定飞得怪不怪。
    /// 指标: 路径长/直线距离(Ratio)、单帧最大转向角速度(MaxTurn, 弧度/秒)、累计转角(Turn, 绕圈会远超 π)、
    /// 左右来回摆的次数(Wig)、目标失效后的累计转角(After)、是否钻进障碍(In)、结局(hit/wall/life)、用时。
    /// </summary>
    public class SwordPathTests
    {
        readonly ITestOutputHelper _o; public SwordPathTests(ITestOutputHelper o) { _o = o; }
        const float Dt = 1f / 60;

        public sealed class Tr
        {
            public string Name, End = "fly"; public float T, Ratio, MaxTurn, Turn, After, Speed, Straight; public int Wig, Hits; public bool In, Bystander, Back;
            public List<Vec3> P = new List<Vec3>(), D = new List<Vec3>();
            public override string ToString() => $"{Name,-14} {End,-5} t={T:0.00}s ratio={Ratio:0.00} maxTurn={MaxTurn:0.0} turn={Turn:0.00} wig={Wig} after={After:0.00} in={(In ? 1 : 0)} by={(Bystander ? 1 : 0)} back={(Back ? 1 : 0)} hits={Hits}";
        }

        static Loadout Bare() => new Loadout { Jade = false, Blink = false, Wave = false, Guard = false, Qi = false, Mist = false };

        /// <summary>空场: 主角在原点, 一个不还手的靶子(每帧按脚本摆位)。</summary>
        static (Sim sim, Actor p, Actor e) Field(Vec3 tgt, int seed = 1)
        {
            var (sim, p, _) = H.World(seed); p.Pos = Vec3.Zero; p.Hp = p.MaxHp = 9999; p.Ling = p.MaxLing = 9999; sim.Assist = true;
            var e = H.Foe(sim, tgt.X, tgt.Z, .1f, Bare()); e.Ai.DefP = 0; e.Hp = e.MaxHp = 1e6f; Pin(sim, e, tgt, Vec3.Zero);
            sim.UpdateBoxes(p); p.Input.CamPos = p.Chest; return (sim, p, e);
        }

        static void Pin(Sim sim, Actor e, Vec3 at, Vec3 vel)
        {
            if (e.Dead || e.Gone) return;
            e.Pos = at; e.Vel = vel; e.Mv = Vec3.Zero; e.Ling = 0; e.Fly = at.Y > .01f; e.OnGround = !e.Fly; e.Vy = 0; sim.UpdateBoxes(e);
        }

        static void Kill(Sim sim, Actor e) { e.Hp = 0; e.Dead = true; }

        /// <summary>立在 (x,z) 的不可摧毁盒子(观星楼的墙段/柱是一个个这样的盒子); yaw 弧度。</summary>
        static void Box(Sim sim, float x, float z, float hw, float hd, float h, float yaw = 0)
        {
            var s = new Structure { Id = 800 + sim.Env.Structures.Count, Name = "墙", X = x, Z = z, W = hw * 2, D = hd * 2, H = h, Hp = 1e6f, MaxHp = 1e6f, Indestructible = true, State = StructState.Intact };
            s.Boxes.Add(new BoxCol(x, z, hw, hd, yaw, 0, h)); sim.Env.Structures.Add(s); sim.GridUpdate(s);
        }

        static bool Inside(Sim sim, Vec3 p)
        {
            foreach (var c in sim.Env.Colliders) if (p.Y >= c.Y0 && p.Y <= c.Y1 && (p.X - c.X) * (p.X - c.X) + (p.Z - c.Z) * (p.Z - c.Z) < c.R * c.R) return true;
            foreach (var s in sim.Env.Structures) foreach (var b in s.Boxes) if (b.PointInside(p, 0)) return true;
            return false;
        }

        static bool InsideSeg(Sim sim, Vec3 a, Vec3 b) { int n = 1 + (int)(a.DistanceTo(b) / .1f); for (int i = 1; i <= n; i++) if (Inside(sim, Vec3.Lerp(a, b, i / (float)n))) return true; return false; }

        /// <summary>跟踪一把剑直到它不再飞(或超时), 每帧先摆靶。evT 时刻触发 ev(目标失效等)。</summary>
        static Tr Track(string name, Sim sim, Weapon w, Actor e, Func<float, Vec3> path, float evT = -1, Action ev = null, Actor by = null, float maxT = 6, Func<Vec3> aimOf = null)
        {
            var tr = new Tr { Name = name, Speed = w.Speed }; float hp0 = e.QiHitT, by0 = by != null ? by.QiHitT : 0; float t = 0; bool fired = false; Vec3 p0 = w.Pos;
            tr.P.Add(w.Pos); tr.D.Add(w.Dir); float lastSign = 0; Vec3 tEnd = e.Chest;
            while (t < maxT && w.State == WState.Fly)
            {
                if (!fired && evT >= 0 && t >= evT) { ev?.Invoke(); fired = true; }
                var at = path(t); var at2 = path(t + Dt); Pin(sim, e, at, (at2 - at) / Dt); if (by != null) Pin(sim, by, by.Pos, Vec3.Zero);
                if (!e.Dead && !e.Gone) tEnd = e.Chest;
                sim.Step(Dt); t += Dt;
                if (w.State != WState.Fly) break;
                var d0 = tr.D[tr.D.Count - 1]; float a = d0.AngleTo(w.Dir); tr.MaxTurn = MathF.Max(tr.MaxTurn, a / Dt); tr.Turn += a; if (fired) tr.After += a;
                float sg = d0.Cross(w.Dir).Y; if (a / Dt > 1.5f && MathF.Abs(sg) > 1e-5f) { float s = MathF.Sign(sg); if (lastSign != 0 && s != lastSign) tr.Wig++; lastSign = s; }
                if (InsideSeg(sim, tr.P[tr.P.Count - 1], w.Pos)) tr.In = true;
                if (w.Dir.Dot(tr.D[0]) < -.2f) tr.Back = true;      // 航向相对出手方向掉了头(飞过头又回头 / 绕圈)
                tr.P.Add(w.Pos); tr.D.Add(w.Dir);
            }
            tr.T = t; tr.Hits = e.QiHitT != hp0 ? 1 : 0; tr.Bystander = by != null && by.QiHitT != by0;
            tr.End = tr.Hits > 0 ? "hit" : w.State == WState.Fly ? "fly" : w.Life <= 0 ? "life" : "wall";
            float len = 0; for (int i = 1; i < tr.P.Count; i++) len += tr.P[i].DistanceTo(tr.P[i - 1]);
            tr.Straight = tr.Hits > 0 ? MathF.Max(p0.DistanceTo(tEnd), p0.DistanceTo(tr.P[tr.P.Count - 1])) : p0.DistanceTo(tr.P[tr.P.Count - 1]); tr.Ratio = len / MathF.Max(1, tr.Straight);
            return tr;
        }

        static Weapon Fire(Sim sim, Actor p, Actor e, bool lockOn = true, Vec3? point = null)
        {
            p.Lock = lockOn ? e : null; p.SwordCd = 0; p.Stagger = 0;
            var before = p.Swords.Where(x => x.State == WState.Fly).ToList();
            Assert.True(sim.FireSword(p, point ?? e.Chest, e, null));
            return p.Swords.First(x => x.State == WState.Fly && !before.Contains(x));
        }

        // ================= 场景 =================
        public static Tr Open(string kind)
        {
            Vec3 t0 = kind == "high" ? new Vec3(0, 9, 28) : kind == "low" ? new Vec3(0, -0f, 22) : kind == "far" ? new Vec3(-15, 0, 50) : kind == "close" ? new Vec3(-4, 0, 11) : new Vec3(0, 0, 30);
            var (sim, p, e) = Field(t0);
            if (kind == "low") p.Pos = new Vec3(0, 10, 0); sim.UpdateBoxes(p);
            Func<float, Vec3> path = kind == "strafe" || kind == "far" ? (t => t0 + new Vec3(7 * t, 0, 0)) : kind == "close" ? (t => t0 + new Vec3(10 * t, 0, 0)) : kind == "retreat" ? (t => t0 + new Vec3(0, 0, 7 * t)) : kind == "circle" ? (t => new Vec3(MathF.Sin(t * .6f) * 14, 0, 18 + MathF.Cos(t * .6f) * 14)) : (Func<float, Vec3>)(t => t0);
            if (kind == "circle") Pin(sim, e, path(0), Vec3.Zero);
            var w = Fire(sim, p, e);
            return Track(kind, sim, w, e, path);
        }

        public static Tr Obstacle(string kind)
        {
            var tgt = new Vec3(0, 0, 30); if (kind == "door") tgt = new Vec3(-1.5f, 0, 21); if (kind == "wallside") tgt = new Vec3(4, 0, 30);
            var (sim, p, e) = Field(tgt);
            switch (kind)
            {
                case "pillar": sim.Env.Colliders.Add(new Collider(0, 15, 1.5f, -5, 40)); break;
                case "pillarOff": sim.Env.Colliders.Add(new Collider(.8f, 15, 1.5f, -5, 40)); break;      // 偏一点: 应从左侧(近侧)绕
                case "wall": Box(sim, 0, 15, 5, .4f, 12); break;       // 观星楼那种墙段(10 米宽)
                case "wallside": Box(sim, 0, 15, 5, .4f, 12); break;   // 目标偏右: 应从右侧绕(短边)
                case "wallYaw": Box(sim, 0, 15, 5, .4f, 12, .6f); break;
                case "door": Box(sim, -6, 15, 4.5f, .4f, 12); Box(sim, 6, 15, 4.5f, .4f, 12); break;      // 两段墙夹 3 米门洞(x∈[-1.5,1.5])
                case "pillars": for (int i = -2; i <= 2; i++) sim.Env.Colliders.Add(new Collider(i * 3.2f, 15, .9f, -5, 40)); break;      // 一排柱子(柱廊)
                case "tower": foreach (var b in BuildingShell.Hollow(0, 16, 0, 10, 10, 12, 1, 2.2f, false, 1.6f)) { var s = new Structure { Id = 700 + sim.Env.Structures.Count, X = 0, Z = 16, W = 10, D = 10, H = 12, Hp = 1e6f, MaxHp = 1e6f, Indestructible = true, Hollow = true }; s.Boxes.Add(b); sim.Env.Structures.Add(s); sim.GridUpdate(s); } break;      // 一座楼的每面墙都是单独的部件
            }
            var w = Fire(sim, p, e);
            return Track(kind, sim, w, e, t => tgt);
        }

        /// <summary>追踪中目标失效: 旁边(右前方)另有一个敌人, 剑不应掉头去追他, 也不应原地打转。</summary>
        public static Tr Lose(string kind)
        {
            var tgt = new Vec3(0, 0, 30); var (sim, p, e) = Field(tgt);
            var by = H.Foe(sim, 14, 12, .1f, Bare()); by.Ai.DefP = 0; by.Hp = by.MaxHp = 1e6f; Pin(sim, by, new Vec3(14, 0, 12), Vec3.Zero);
            Vec3 cur = tgt; Func<float, Vec3> path = t => cur; Action ev = null;
            switch (kind)
            {
                case "dead": ev = () => Kill(sim, e); break;
                case "gone": ev = () => e.Gone = true; break;
                case "range": ev = () => cur = new Vec3(0, 0, -70); break;      // 目标瞬移到身后很远(超出锁定距离)
                case "blink": ev = () => cur = new Vec3(9, 0, 18); break;       // 剑快到时目标侧闪 9 米(乾坤梭)
                case "mist":
                    { var m = sim.Mists[0]; m.On = m.Live = true; m.C = new Vec3(0, 1.5f, 14); m.R = 4; m.R2 = 16; m.Life = m.Max = 30; m.Age = 5; m.Owner = e; m.Tier = e.Realm; m.Team = e.Team; }
                    break;
            }
            var w = Fire(sim, p, e);
            float evT = kind == "blink" ? (tgt.Z - 6) / w.Speed : kind == "mist" ? -1 : .25f;
            return Track(kind, sim, w, e, path, evT, ev, by);
        }

        public static Tr NoAssist()
        {
            var t0 = new Vec3(0, 0, 30); var (sim, p, e) = Field(t0); sim.Assist = false;
            var w = Fire(sim, p, e, false);
            return Track("assistOff", sim, w, e, t => t0 + new Vec3(7 * t, 0, 0));
        }

        public static Tr Reflected()
        {
            var t0 = new Vec3(10, 0, 30); var (sim, p, e) = Field(t0);
                        // 敌人的剑被主角精防弹回: 直接用敌人的剑模拟(从主角身前 2 米朝主角飞来)
            var ew = e.Swords[0]; ew.State = WState.Fly; ew.Pos = p.Chest + new Vec3(0, 0, 2); ew.Dir = new Vec3(0, 0, -1); ew.Speed = 30; ew.Life = 60; ew.Team = e.Team; ew.Dmg = 1;
            p.Lock = null; sim.Reflect(ew, p);
            return Track("reflect", sim, ew, e, t => t0);
        }

        /// <summary>召回: 剑在墙后, 主角在墙这边。记录回袖途中是否穿进墙里。</summary>
        public static Tr Recall()
        {
            var t0 = new Vec3(0, 0, 40); var (sim, p, e) = Field(t0); Box(sim, 0, 15, 5, .4f, 12);
            var w = p.Swords[0]; w.State = WState.Fly; w.Pos = new Vec3(0, 1.5f, 22); w.Dir = new Vec3(0, 0, 1); w.Speed = 30; w.Life = 10; sim.EndFly(w);
            var tr = new Tr { Name = "recall" }; float t = 0, lastSign = 0; tr.P.Add(w.Pos); tr.D.Add(w.Dir);
            while (t < 5 && w.State == WState.Return)
            {
                Pin(sim, e, t0, Vec3.Zero); sim.Step(Dt); t += Dt;
                var d0 = tr.D[tr.D.Count - 1]; float a = tr.P.Count > 1 ? d0.AngleTo(w.Dir) : 0; tr.MaxTurn = MathF.Max(tr.MaxTurn, a / Dt); tr.Turn += a;
                float sg = d0.Cross(w.Dir).Y; if (a / Dt > 1.5f && MathF.Abs(sg) > 1e-5f) { float s = MathF.Sign(sg); if (lastSign != 0 && s != lastSign) tr.Wig++; lastSign = s; }
                if (InsideSeg(sim, tr.P[tr.P.Count - 1], w.Pos)) tr.In = true; tr.P.Add(w.Pos); tr.D.Add(w.Dir);
            }
            tr.T = t; tr.End = w.State == WState.Orbit ? "home" : "fly";
            float len = 0; for (int i = 1; i < tr.P.Count; i++) len += tr.P[i].DistanceTo(tr.P[i - 1]); tr.Straight = tr.P[0].DistanceTo(tr.P[tr.P.Count - 1]); tr.Ratio = len / MathF.Max(1, tr.Straight);
            return tr;
        }

        /// <summary>飞剑 ×3 同时射向一个横移目标: 三把都该打到, 路径不该绕圈; 记录飞行后半段两两最近距离。</summary>
        public static (Tr[] tr, float minSep) Volley()
        {
            var t0 = new Vec3(0, 0, 30); var (sim, p, e) = Field(t0);
            var ws = new Weapon[3]; for (int i = 0; i < 3; i++) ws[i] = Fire(sim, p, e);
            var trs = ws.Select((w, i) => new Tr { Name = "volley" + i, Speed = w.Speed }).ToArray(); float t = 0, minSep = 1e9f; int hits = 0; float hp = e.QiHitT;
            var last = ws.Select(w => w.Dir).ToArray(); var p0 = ws.Select(w => w.Pos).ToArray(); var len = new float[3]; var prev = ws.Select(w => w.Pos).ToArray(); var done = new bool[3];
            while (t < 6 && ws.Any(w => w.State == WState.Fly))
            {
                Vec3 at = t0 + new Vec3(7 * t, 0, 0); Pin(sim, e, at, new Vec3(7, 0, 0)); sim.Step(Dt); t += Dt;
                if (e.QiHitT != hp) { hits++; hp = e.QiHitT; }
                for (int i = 0; i < 3; i++)
                {
                    var w = ws[i]; if (done[i]) continue; if (w.State != WState.Fly) { done[i] = true; trs[i].T = t; continue; }
                    float a = last[i].AngleTo(w.Dir); trs[i].Turn += a; trs[i].MaxTurn = MathF.Max(trs[i].MaxTurn, a / Dt); last[i] = w.Dir; len[i] += w.Pos.DistanceTo(prev[i]); prev[i] = w.Pos;
                }
                if (t > .25f) for (int i = 0; i < 3; i++) for (int j = i + 1; j < 3; j++) if (!done[i] && !done[j]) minSep = MathF.Min(minSep, ws[i].Pos.DistanceTo(ws[j].Pos));
            }
            for (int i = 0; i < 3; i++) { trs[i].Ratio = len[i] / MathF.Max(1, p0[i].DistanceTo(prev[i])); trs[i].End = done[i] ? "end" : "fly"; }
            trs[0].Hits = hits; return (trs, minSep);
        }

        // ================= 判定 =================
        static readonly string[] OpenKinds = { "static", "strafe", "retreat", "high", "low", "circle", "far", "close" };
        static readonly string[] ObsKinds = { "pillar", "pillarOff", "wall", "wallside", "wallYaw", "door", "pillars", "tower" };
        static readonly string[] LoseKinds = { "dead", "gone", "range", "blink", "mist" };

        [Fact] public void Report_all()      // 不判定, 只打印(修前/修后对比用)
        {
            var sb = new StringBuilder();
            foreach (var k in OpenKinds) sb.AppendLine(Open(k).ToString());
            foreach (var k in ObsKinds) sb.AppendLine(Obstacle(k).ToString());
            foreach (var k in LoseKinds) sb.AppendLine(Lose(k).ToString());
            sb.AppendLine(NoAssist().ToString()); sb.AppendLine(Reflected().ToString()); sb.AppendLine(Recall().ToString());
            var (v, sep) = Volley(); foreach (var x in v) sb.AppendLine(x.ToString()); sb.AppendLine("volley minSep=" + sep.ToString("0.00"));
            _o.WriteLine(sb.ToString()); System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "swordpath.txt"), sb.ToString());
        }

        [Theory, InlineData("static"), InlineData("strafe"), InlineData("retreat"), InlineData("high"), InlineData("low"), InlineData("circle"), InlineData("far"), InlineData("close")]
        public void Open_field_paths_are_smooth(string k)
        {
            var r = Open(k); _o.WriteLine(r.ToString());
            Assert.Equal("hit", r.End);
            Assert.True(r.Ratio < 1.15f, "路径太绕: " + r);
            Assert.True(r.Turn < 1.6f, "累计转角过大(绕圈/折返): " + r);
            Assert.True(r.Wig <= 1, "左右来回摆: " + r);
            Assert.False(r.Back, "背对目标飞(过冲回头): " + r);
            Assert.True(r.T < r.Straight / r.Speed * 1.25f + .15f, "到达太慢: " + r);
            Assert.True(r.MaxTurn < 9.5f, "转向过猛: " + r);
        }

        [Theory, InlineData("pillar"), InlineData("pillarOff"), InlineData("wall"), InlineData("wallside"), InlineData("wallYaw"), InlineData("door"), InlineData("pillars"), InlineData("tower")]
        public void Detour_paths_are_short_and_clean(string k)
        {
            var r = Obstacle(k); _o.WriteLine(r.ToString());
            if (k == "tower") { Assert.NotEqual("fly", r.End); Assert.False(r.In); Assert.True(r.Turn < 3.2f && r.MaxTurn < 12.5f, "绕楼打转/急拐: " + r); return; }      // 目标在一座封闭楼的背后: 能绕到就好, 至少不能钻墙/打转
            Assert.Equal("hit", r.End);
            Assert.False(r.In, "钻进障碍: " + r);
            Assert.True(r.Ratio < 1.45f, "绕得太远: " + r);
            Assert.True(r.Wig <= 2, "贴着障碍左右抖: " + r);
            Assert.True(r.Turn < 2.6f, "累计转角过大: " + r);
            Assert.True(r.MaxTurn < 12.5f, "绕障时急拐: " + r);
        }

        [Fact] public void Detour_takes_the_short_side()
        {
            var r = Obstacle("pillarOff"); Assert.True(r.P.Min(q => q.X) < -1f && r.P.Max(q => q.X) < 1.2f, "柱子偏右, 应从左侧绕: " + r);
            var s = Obstacle("wallside"); Assert.True(s.P.Max(q => q.X) > 5f && s.P.Min(q => q.X) > -1f, "目标偏右, 应从墙的右端绕: " + s);
        }

        [Theory, InlineData("dead"), InlineData("gone"), InlineData("range"), InlineData("blink"), InlineData("mist")]
        public void Lost_target_does_not_spin_or_switch(string k)
        {
            var r = Lose(k); _o.WriteLine(r.ToString());
            Assert.False(r.Bystander, "掉头去打了旁边的人: " + r);
            Assert.True(r.After < (k == "blink" ? 1.0f : .5f), "目标失效后还在大幅转向/打转: " + r);
            Assert.True(r.Turn < 1.6f, "累计转角过大: " + r);
        }

        [Fact] public void No_assist_short_homing_is_smooth()
        {
            var r = NoAssist(); _o.WriteLine(r.ToString());
            Assert.True(r.Turn < 1.0f && r.Wig <= 1 && !r.Back, r.ToString());
        }

        [Fact] public void Reflected_sword_flies_clean()
        {
            var r = Reflected(); _o.WriteLine(r.ToString());
            Assert.Equal("hit", r.End); Assert.True(r.Ratio < 1.15f && r.Turn < 1.0f, r.ToString());
        }

        [Fact] public void Recall_returns_quickly()
        {
            var r = Recall(); _o.WriteLine(r.ToString());
            Assert.Equal("home", r.End); Assert.True(r.T < 3f && r.Wig <= 2, r.ToString());
            // 已知: 召回仍直线穿墙回袖(r.In = true)。试过让回袖走同一套绕障, 锁龙涧「主角不在场必败」12 个种子里有 1 个翻盘, 先保留原样, 待用户决定。
        }

        [Fact] public void Volley_of_three_lands_without_bunching_or_looping()
        {
            var (v, sep) = Volley(); foreach (var x in v) _o.WriteLine(x.ToString()); _o.WriteLine("minSep=" + sep);
            Assert.True(v[0].Hits >= 1);      // 第一把打中后目标护体真气给 .7 秒无敌, 后两把穿身而过(规则如此); 关键是穿过后不回头绕圈
            foreach (var x in v) Assert.True(x.Turn < 1.2f && x.Ratio < 1.15f && x.MaxTurn < 9.5f, "绕圈/甩尾: " + x);
        }
    }

    /// <summary>御剑途中的锁定与辅助转向: 视点是剑不是人物镜头; 可中键换锁; 吸附幅度有上限; AI 御剑不受玩家逻辑影响。</summary>
    public class CtlLockTests
    {
        const float Dt = 1f / 60;
        static Loadout Bare() => new Loadout { Jade = false, Blink = false, Wave = false, Guard = false, Qi = false, Mist = false };
        static Actor Dummy(Sim sim, Vec3 at) { var e = H.Foe(sim, at.X, at.Z, .1f, Bare()); e.Ai.DefP = 0; e.Hp = e.MaxHp = 1e6f; e.Ling = 0; sim.UpdateBoxes(e); return e; }

        /// <summary>主角在原点面朝 +z(人物镜头也朝 +z); 正前方 25 米 A, 右侧 B(30,_,10)。开始御剑并把剑转向 B。</summary>
        static (Sim sim, Actor p, Actor a, Actor b, Weapon w) Setup()
        {
            var (sim, p, _) = H.World(); p.Pos = Vec3.Zero; p.Hp = p.MaxHp = 9999; p.Ling = p.MaxLing = 9999; sim.Assist = true;
            sim.LevelGongfa(p, "guanwei", 1); p.Input.CamYaw = MathF.PI; p.Input.CamPitch = 0; p.AimDir = Sim.AimFrom(MathF.PI, 0); sim.UpdateBoxes(p); p.Input.CamPos = p.Chest + new Vec3(0, .4f, -6);
            var a = Dummy(sim, new Vec3(0, 0, 25)); var b = Dummy(sim, new Vec3(30, 0, 10));
            p.LmbDown = true; Assert.True(sim.CtlStart(p, null)); var w = p.CtlW;
            w.Pos = new Vec3(4, 1.5f, 4); w.Dir = (b.Chest - w.Pos).Normalized();
            return (sim, p, a, b, w);
        }

        [Fact] public void Lock_during_ctl_picks_enemy_in_front_of_the_sword()
        {
            var (sim, p, a, b, w) = Setup();
            p.Lock = null; sim.LockPress(p); Assert.Same(b, p.Lock);      // 剑尖对着 B: 锁 B, 不是人物面前的 A
            Assert.Same(b, sim.AimPoint(p).Act);
            sim.CtlStop(w, false); Assert.Null(p.CtlW); p.Lock = null; Assert.Same(a, sim.LockPick(p));      // 不御剑时仍按人物镜头: A
        }

        [Fact] public void Can_switch_lock_during_ctl()
        {
            var (sim, p, a, b, w) = Setup();
            p.Lock = a; sim.LockPress(p); Assert.Same(b, p.Lock);
            w.Dir = (a.Chest - w.Pos).Normalized(); sim.LockPress(p); Assert.Same(a, p.Lock);
            sim.LockPress(p); Assert.Null(p.Lock);      // 对着已锁目标再按: 解锁(同平时)
        }

        /// <summary>转一帧后剑的转角(无鼠标待转量, 只看辅助)。</summary>
        static float TurnOneFrame(Sim sim, Actor p, Weapon w, Vec3 dir, bool mouseActive)
        {
            w.Dir = dir.Normalized(); w.Ctl.Py = w.Ctl.Pp = 0; p.Input.CamMt = mouseActive ? 1 : 0; var d0 = w.Dir;
            sim.Step(Dt); return d0.AngleTo(w.Dir);
        }

        [Fact] public void Assist_steer_is_small_and_capped()
        {
            float turn = new Sim().T.Ctrl.Turn;
            {   // 无锁定, 剑尖 0.1 弧度外有敌人: 轻吸, 每秒不超过 CTL_ASSIST×turn
                var (sim, p, a, b, w) = Setup(); p.Lock = null; Vec3 to = (b.Chest - w.Pos).Normalized(); Vec3 d = to.RotatedAxis(Vec3.Up, .1f);
                float ang = TurnOneFrame(sim, p, w, d, true);
                Assert.True(ang > 1e-4f, "锥内应有吸附");
                Assert.True(ang <= Sim.CTL_ASSIST * turn * Dt * 1.05f + 1e-4f, "吸附过猛: " + ang);
            }
            {   // 锥外(0.5 弧度)且无锁定: 不吸
                var (sim, p, a, b, w) = Setup(); p.Lock = null; Vec3 d = (b.Chest - w.Pos).Normalized().RotatedAxis(Vec3.Up, .5f);
                Assert.True(TurnOneFrame(sim, p, w, d, true) < 1e-4f);
            }
            {   // 有锁定、玩家正在操控、锁定目标在小锥内: 同样只轻吸
                var (sim, p, a, b, w) = Setup(); p.Lock = b; Vec3 d = (b.Chest - w.Pos).Normalized().RotatedAxis(Vec3.Up, .2f);
                float ang = TurnOneFrame(sim, p, w, d, true); Assert.True(ang > 1e-4f && ang <= Sim.CTL_ASSIST * turn * Dt * 1.05f + 1e-4f, "操控中锁定吸附: " + ang);
            }
            {   // 有锁定、玩家正把剑往别处带(锁定目标在锥外): 不拽回
                var (sim, p, a, b, w) = Setup(); p.Lock = b; Vec3 d = (b.Chest - w.Pos).Normalized().RotatedAxis(Vec3.Up, .8f);
                Assert.True(TurnOneFrame(sim, p, w, d, true) < 1e-4f);
            }
            {   // 关掉神识: 不吸
                var (sim, p, a, b, w) = Setup(); p.Lock = null; sim.Assist = false; Vec3 d = (b.Chest - w.Pos).Normalized().RotatedAxis(Vec3.Up, .1f);
                Assert.True(TurnOneFrame(sim, p, w, d, true) < 1e-4f);
            }
        }

        [Fact] public void Release_keeps_homing_onto_lock_even_if_behind()
        {
            var (sim, p, a, b, w) = Setup(); p.Lock = a; w.Pos = new Vec3(0, 1.5f, 40); w.Dir = new Vec3(0, 0, 1);      // 锁定的 A 在剑身后
            p.LmbDown = false; float qi = a.QiHitT; float t = 0;
            while (t < 3 && w.State == WState.Fly) { a.Ling = 0; sim.Step(Dt); t += Dt; }
            Assert.NotEqual(qi, a.QiHitT);      // 松开左键后照旧回头追锁定目标 2.5 秒并命中(飞过头不回头只针对"已经正对过目标"的追踪)
        }

        [Fact] public void Ai_ctl_still_chases_its_target()
        {
            var (sim, p, _) = H.World(); p.Pos = Vec3.Zero; p.Hp = p.MaxHp = 9999; p.Ling = p.MaxLing; sim.UpdateBoxes(p); sim.T.God = true;
            var e = H.Foe(sim, 0, 30, .9f, Bare()); e.Ling = e.MaxLing; e.Lock = p;
            Assert.True(sim.CtlStart(e, p)); var w = e.CtlW; float best = 1e9f, t = 0;
            while (t < 4 && w.State == WState.Fly) { e.Pos = new Vec3(0, 0, 30); sim.Step(Dt); t += Dt; best = MathF.Min(best, w.Pos.DistanceTo(p.Chest)); }
            Assert.True(best < 1.5f, "AI 御剑没追到人: " + best);
            Assert.Null(sim.CtlAssistTarget(e, w));      // 玩家专属的辅助对 AI 不生效
        }
    }
}
