using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Qingyun.Core;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 开房间(Arena3v3)四门派平衡测量: AI 对 AI, 全员 AI 技能 .7, 统一修为, 门派默认配置。
    /// 建人走房间同一路径: RoomConfig 座位 + 统一修为 → NetBridge.SpecFromPlan 同款 ActorSpec → Sects.Apply(门派法宝/功法, 层数按境界) → NetBridge.Place 同款出生点;
    /// 胜负用 MatchRules(全灭 / 300 秒超时按平均气血比例)。每个对阵一半种子交换出生位。
    /// 很慢, 默认跳过:
    ///   QY_ROOMBAL=1 [QY_N=40] [QY_PART=jd3c,jd3p,jd1c,jd1p,mixc,mixp,jj3c,jj3p,oldc,oldp] dotnet test --filter SectRoomBalanceTests
    /// 验证建议: 再加 QY_WHATIF=fyhp70,mheal1 之类(见 WhatIf), 只改本测试里的 Tuning 实例/按帧补扣, 不动仓库数值; 结果文件名带改动后缀。
    /// 结果写到 CoreTests/obj/roombal/&lt;part&gt;.md(表) 和 &lt;part&gt;_log.txt(前几局的阵亡过程)。
    /// part: jd=筑基后期 jj=结丹初期; 3=3v3 1=1v1; mix=混编(每队三个不同门派); old=筑基 3v3 但射程退回翻倍前(30/40/50/追踪×1, 只在本测试的 Tuning 实例里改)。c=云海 p=演武场。
    /// </summary>
    public class SectRoomBalanceTests
    {
        readonly ITestOutputHelper _out;
        public SectRoomBalanceTests(ITestOutputHelper o) { _out = o; }

        const float Dt = 1f / 30;
        static readonly string[] Ids = { "qingyun", "fengyu", "wudu", "xindeng" };
        static string Nm(string id) => Sects.Name(id);

        /// <summary>Game/ArenaEnv.cs 的 Core 同款(云海 / 演武场 plaza: 半径 44 的平台 + 8 根石柱)。</summary>
        sealed class ArenaEnvT : WorldEnv
        {
            public float Radius = 44;
            public override float TerrainH(float x, float z) => Kind == "cloud" ? -6 : (MathF.Sqrt(x * x + z * z) <= Radius + 6 ? 0 : -30);
            public override bool Walkable(float x, float z) => Kind != "cloud" && MathF.Sqrt(x * x + z * z) <= Radius;
            public static ArenaEnvT Make(string kind)
            {
                var e = new ArenaEnvT { Kind = kind };
                if (kind == "cloud") { e.SpawnX = 10; e.SpawnZ = 6; e.AirOnly = true; e.Radius = 120; }
                else { e.SpawnX = 0; e.SpawnZ = 6; e.AirOnly = false; e.Radius = 44; }
                if (kind == "plaza") for (int i = 0; i < 8; i++) { float a = i * MathF.PI * 2 / 8 + .2f; e.Colliders.Add(new Collider(MathF.Cos(a) * 30, MathF.Sin(a) * 30 - 8, 1.1f, 0, 9)); }
                return e;
            }
        }

        public sealed class FStat
        {
            public string Sect; public int Team; public float Dealt, Taken, DeathT = -1, DryT, SelfHp, Healed, MaxHp, MaxQi, MaxLing; public int Kills; public bool Dead, EverDry; public string Cause = "", KilledBy = "";
            public Dictionary<string, float> DealtBy = new Dictionary<string, float>(), LingBy = new Dictionary<string, float>();
        }
        public sealed class Res { public int Winner = -1; public bool Timeout; public float T, Hp0, Hp1; public FStat[] S; public List<string> Log = new List<string>(); }

        static readonly HashSet<string> RoomErrors = new HashSet<string>();

        // ------------------------------------------------------------ 一局
        public static Res Fight(string[] s0, string[] s1, string map, int realm, int stage, int seed, bool oldRange = false, float skill = .7f, Func<string, Loadout> lo = null, Action<List<Actor>> onStep = null)
        {
            var sim = new Sim(null, null, new SimEvents(), new Rng(seed));
            if (oldRange) { sim.T.MISC.SWORD_RANGE = 30; sim.T.MISC.WAVE_RANGE = 40; sim.T.MISC.AIM_R = 50; sim.T.MISC.HOME_T_K = 1; }
            sim.EnvFactory = k => ArenaEnvT.Make(k); ApplyWhatIfTuning(sim);
            foreach (var a in new List<Actor>(sim.Actors)) sim.RemoveActor(a);
            sim.LoadScene(map); sim.Mode = GameMode.Fight; sim.Ready = 0; sim.HasFoes = false; sim.Sandbox = false; sim.Assist = true;

            // 房间配置(座位/统一修为/校验)
            var cfg = new RoomConfig(); cfg.Options.UniformRealm = true; cfg.Options.UniRealm = realm; cfg.Options.UniStage = stage;
            var sectOf = new Dictionary<int, string>(); int seat = 0;
            for (int t = 0; t < 2; t++)
            {
                var ss = t == 0 ? s0 : s1;
                for (int i = 0; i < ss.Length; i++)
                {
                    var sc = new SeatConfig { Seat = t * 3 + i, Team = t, Name = Nm(ss[i]) + (t == 0 ? "A" : "B") + i, IsAi = true, AiSkill = skill, Loadout = lo != null ? lo(ss[i]) : WI("newfb") ? Sects.WithNewFabao(ss[i]) : Sects.LoadoutOf(ss[i]), Gongfa = Sects.GongfaOf(ss[i], GfLv(realm)) };
                    cfg.Seats.Add(sc); sectOf[sc.Seat] = ss[i]; seat++;
                }
            }
            var vr = cfg.Validate(sim.T); if (!vr.Ok) lock (RoomErrors) foreach (var e in vr.Errors) RoomErrors.Add(e);

            var F = new List<Actor>(); var idx = new int[2];
            foreach (var sc in cfg.Seats)
            {
                string sect = sectOf[sc.Seat]; bool evil = Sects.IsEvil(sect); var cl = Sects.LoadoutOf(sect);
                cfg.EffectiveRealm(sc, out int r, out int st);
                // = Game/NetBridge.SpecFromPlan
                var spec = new ActorSpec { IsPlayer = false, Team = sc.Team == 0 ? Team.Player : Team.Enemy, Kind = "fighter", Name = sc.Name, Realm = r, Stage = st, Loadout = cl, Evil = evil, HbR = .5f, Look = evil ? "evil" : "zheng" };
                spec.Gongfa.AddRange(Sects.GongfaOf(sect, GfLv(r)));
                float k = sc.AiSkill;
                spec.Ai = new AiState { Skill = k, Sense = sc.AiSense && cfg.Options.SenseAllowed, CanFly = true, Want = 10 + k * 4, AtkMin = 1.8f - k * .6f, AtkMax = 3.4f - k, Aggr = 1, WaveP = .18f, DefP = MathUtil.Clamp(.5f + k * .5f, 0, 1), MistUse = cl.Mist, BeamP = cl.Pofog > 0 ? (evil ? .9f : .4f) : 0, PalmP = cl.Palm ? .35f : 0 };
                var A = sim.CreateActor(spec); Sects.Apply(A, sect, GfLv(A.Realm)); sim.EnsurePools(A);
                Place(sim, A, sc.Team, idx[sc.Team]++); A.Ling = A.MaxLing; A.Hp = A.MaxHp; ApplyWhatIfActor(sim, A); if (lo != null) A.Loadout = lo(A.Sect);
                if (WI("kits")) { A.Loadout = Sects.Template(A.Sect, idx[sc.Team] - 1); sim.EnsurePools(A); }      // 2026-12-06 QY_WHATIF=kits: 每队三人按门派模板 0/1/2 套(法宝多样化)
                F.Add(A);
            }
            var rules = new MatchRules(sim, cfg.Options, F);
            var res = new Res { S = F.Select(a => new FStat { Sect = a.Sect, Team = a.Team == Team.Player ? 0 : 1, MaxHp = a.MaxHp, MaxQi = a.MaxQi, MaxLing = a.MaxLing }).ToArray() };
            var pool = F.Select(a => a.Hp + a.Qi).ToArray(); var lastAtk = new int[F.Count]; var lastCause = new string[F.Count]; var prevHp = F.Select(a => a.Hp).ToArray();
            for (int i = 0; i < F.Count; i++) { lastAtk[i] = -1; lastCause[i] = "?"; }
            var at = new Dictionary<Actor, int>(); for (int i = 0; i < F.Count; i++) at[F[i]] = i;
            float time = 0;
            while (!rules.Result.Over && time < cfg.Options.TimeLimit + 5)
            {
                var snap = Snapshot(sim); var preDash = F.Select(a => a.BloodDashT).ToArray(); var prePaid = F.Select(a => a.XuefuPaid).ToArray(); var preWind = F.Select(a => a.WindT).ToArray();
                var preLing = F.Select(a => a.Ling).ToArray(); var preBlock = F.Select(a => a.NBlock).ToArray(); var preFly = F.Select(a => FlyingOf(sim, a)).ToArray();
                sim.Step(Dt); time += Dt; rules.Tick(Dt); onStep?.Invoke(F);
                for (int i = 0; i < F.Count; i++)
                {
                    var a = F[i]; var s = res.S[i];
                    if (s.Dead) continue;
                    float dl = preLing[i] - a.Ling;      // 法力去向(净减少, 回复抵掉一部分)
                    if (dl > 1e-3f)
                    {
                        string why = a.NBlock > preBlock[i] ? "挡招" : FlyingOf(sim, a) > preFly[i] ? "出手" : a.QiConv > .1f ? "转真气" : a.ManaLock > 0 || a.Dry ? "被夺/枯竭" : "神通/遁/其他";
                        s.LingBy[why] = (s.LingBy.TryGetValue(why, out var lv0) ? lv0 : 0) + dl;
                    }
                    if (WI("mheal1") && a.Mheal && !a.Dead && a.Hp < a.MaxHp && a.Hp > a.MaxHp * .01f * Dt) { a.Hp -= a.MaxHp * .01f * Dt; prevHp[i] = MathF.Min(prevHp[i], a.Hp); pool[i] -= a.MaxHp * .01f * Dt; }      // 近似: 化雾回血 2%/秒→1%/秒
                    float p = MathF.Max(0, a.Hp) + a.Qi;
                    bool self = a.BloodDashT > preDash[i] + .5f || a.WindT < preWind[i] - 1e-5f || a.XuefuPaid > prePaid[i] + 1e-4f;      // 血遁自付气血 / 罡风 / 血蝠献祭: 不算敌方伤害
                    if (p < pool[i] - 1e-4f && self) { s.SelfHp += pool[i] - p; }
                    else if (p < pool[i] - 1e-4f)
                    {
                        float d = pool[i] - p;
                        if (WI("mfog20") && a.MFog) { float x = d * (.80f / .65f - 1); a.Hp -= x; d += x; p -= x; if (a.Hp <= 0 && !a.Dead) sim.KillActor(a); }      // 近似: 化雾减伤 35%→20%
                        s.Taken += d;
                        int j = Attribute(sim, snap, a, at, out string cause);
                        if (j >= 0) { res.S[j].Dealt += d; res.S[j].DealtBy[cause] = (res.S[j].DealtBy.TryGetValue(cause, out var v) ? v : 0) + d; }
                        lastAtk[i] = j; lastCause[i] = cause;
                    }
                    pool[i] = p; if (a.Hp > prevHp[i]) s.Healed += a.Hp - prevHp[i]; prevHp[i] = a.Hp;
                    if (a.Dead)
                    {
                        s.Dead = true; s.DeathT = time; s.Cause = lastCause[i];
                        if (lastAtk[i] >= 0) { res.S[lastAtk[i]].Kills++; s.KilledBy = res.S[lastAtk[i]].Sect; }
                        res.Log.Add($"{time,6:0.0}s  {a.Name} 阵亡 ← {(lastAtk[i] >= 0 ? F[lastAtk[i]].Name : "?")} 的 {lastCause[i]}  (己方剩法力 {a.Ling / a.MaxLing:P0})");
                        continue;
                    }
                    if (a.Dry || a.Ling < a.MaxLing * .05f) { s.EverDry = true; s.DryT += Dt; }
                }
            }
            var R = rules.Result; res.Winner = R.Winner; res.Timeout = R.Reason == "超时" || !R.Over; res.T = time; res.Hp0 = R.HpFrac0; res.Hp1 = R.HpFrac1;
            res.Log.Add($"结束 {time:0.0}s {R.Reason} 胜方={(R.Winner < 0 ? "平" : R.Winner == 0 ? "A" : "B")} 余血 A{R.HpFrac0:P0} B{R.HpFrac1:P0}");
            return res;
        }

        static int FlyingOf(Sim sim, Actor a)
        {
            int n = 0; foreach (var w in sim.Weapons) if (w.Owner == a && w.State == WState.Fly) n++;
            foreach (var s in sim.Seals) if (s.Owner == a && !s.Done) n++;
            return n;
        }

        /// <summary>
        /// 只在本测试里的“假如”改动(QY_WHATIF, 逗号分隔), 用来验证平衡建议; 不改仓库里的数值。
        ///   fyhp70 = 听雨诀气血代价 ×0.5→×0.7 | jiuyou4 = 九幽雾诀气血 (.08,.08)→(.04,.04) | pofog19 = 破雾伤害 22→19
        ///   pestle7 = 金刚杵法力 9→7 | root08 = 金刚杵定身 1.2→0.8 秒 | xdqi = 心灯录护体真气每层 +25%→+35%
        ///   nowx = 不开基础五行诀(Tuning.WX.On=false, 五行诀的对照组)
        ///   newfb = 各派带上新法宝(Sects.WithNewFabao: 青云 梯云纵+护体剑罡, 雾都 血蝠, 风雨楼 判书+匿众纱+蝉蜕衣)
        ///   mheal1 = 化雾回血 2%/秒→1%/秒 | mfog20 = 化雾减伤 35%→20% | xdnostyle = 心灯庙改用通用 AI(这两个数值项是写死在 Sim 里的常数, 测试里按帧补扣近似)
        ///   xdback=米 / xdside=米 / xdlow=米 = 佛门护队友站位(AiBrain.StyXdBackD / StyXdSideD / StyXdLowBackD, 跑完恢复)
        ///   (邪道己方雾内回法力 ×2.2→×1.4 已于 2026-12-05 落实为 Sim.MistLingK, 原 mling14 去掉)
        /// </summary>
        public static string[] WhatIf = new string[0];
        static bool WI(string k) => Array.IndexOf(WhatIf, k) >= 0;
        static void ApplyWhatIfStatics()
        {
            foreach (var w in WhatIf)
            {
                var kv = w.Split('='); if (kv.Length != 2 || !float.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) continue;
                if (kv[0] == "xdback") AiBrain.StyXdBackD = v; else if (kv[0] == "xdside") AiBrain.StyXdSideD = v; else if (kv[0] == "xdlow") AiBrain.StyXdLowBackD = v;
            }
        }
        static void ApplyWhatIfTuning(Sim sim)
        {
            if (WI("nowx")) sim.T.WX.On = false;      // 不开基础五行诀(对照: Docs/DESIGN_五行法术.md 第一步实现记录)
            foreach (var w in WhatIf)      // wx.字段=值: 只在本测试里改五行诀的一个数值(Tuning.WX 的 float/int/bool 字段)
            {
                if (!w.StartsWith("wx.")) continue; var kv = w.Substring(3).Split('='); if (kv.Length != 2) continue;
                var fi = typeof(WuxingTune).GetField(kv[0]); if (fi == null) continue;
                fi.SetValue(sim.T.WX, Convert.ChangeType(kv[1], fi.FieldType, System.Globalization.CultureInfo.InvariantCulture));
            }
            if (WI("jiuyou4")) sim.T.GONGFA["jiuyou"].Hp = new Coef(.04f, .04f);
            if (WI("pofog19")) sim.T.FABAO["pofog"].Dmg = 19;
            if (WI("pestle7")) sim.T.FABAO["pestle"].Cost = 7;
            if (WI("xdqi")) sim.T.XINDENG.QI_PER = .35f;
            if (WI("root08")) sim.T.XINDENG.PESTLE_ROOT = .8f;
        }
        static void ApplyWhatIfActor(Sim sim, Actor A)
        {
            if (WI("xdnostyle") && A.Sect == "xindeng" && A.Ai != null) A.Ai.NoStyle = true;
            if (WI("newfb")) A.Loadout = Sects.WithNewFabao(A.Sect);      // 各派带上新法宝(Sects.WithNewFabao; 新增的件不需要法宝池)      // 佛门不用门派打法(护队友站位), 改用通用 AI
            if (WI("fyhp70") && sim.GongfaLv(A, "tingyu") > 0) { A.MaxHp = MathUtil.JsRound(A.MaxHp / Sim.TingyuHpK * .7f); A.Hp = A.MaxHp; }
        }

        static int GfLv(int realm) => realm <= 0 ? 1 : realm == 1 ? 2 : 3;      // = NetBridge.SectGongfaLv

        /// <summary>= Game/NetBridge.Place(非同队紧凑出生)</summary>
        static void Place(Sim sim, Actor a, int team, int index)
        {
            bool air = sim.Env.AirOnly; int col = index % 8, row = index / 8; float spread = 7f;
            float x = (col - 3.5f) * spread; x += team == 0 ? 3f : -3f;
            float baseZ = team == 0 ? 9f : -27f; float z = baseZ + (team == 0 ? row * 3.2f : -row * 3.2f);
            float y = air ? 10f + (index % 4) * 2.5f + row * 2f : 0f;
            a.Pos = new Vec3(x, air ? y : sim.Env.TerrainH(x, z), z); a.Yaw = team == 0 ? MathF.PI : 0f; a.Vel = Vec3.Zero;
            if (air && sim.T.REALMS[a.Realm].Fly) { a.Fly = true; a.OnGround = false; } else { a.Fly = false; a.OnGround = true; }
            sim.UpdateBoxes(a);
        }

        static string StyleName(Weapon w)
        {
            if (w.Bat) return "血蝠";
            if (w.Kind == WeaponKind.Wave) return w.Style == WStyle.Palm ? "破雾掌" : "剑气";
            switch (w.Style) { case WStyle.Beam: return "破雾束"; case WStyle.Orb: return "控水珠"; case WStyle.Palm: return "破雾掌"; case WStyle.Pestle: return "金刚杵"; case WStyle.Finger: return "拈花指"; default: return "飞剑"; }
        }

        sealed class Shot { public Actor Owner; public Team Team; public string Name; public Vec3 P0; public Weapon W; public SealShot S; }

        /// <summary>步进前: 所有飞行中的法宝/心印的位置与名字(打中那一帧法宝可能已转入召回/击落, 名字也可能被清掉)。</summary>
        static List<Shot> Snapshot(Sim sim)
        {
            var l = new List<Shot>();
            foreach (var w in sim.Weapons)
                if (w.Owner != null && (w.State == WState.Fly || w.State == WState.Return))
                    l.Add(new Shot { Owner = w.Owner, Team = w.Team, W = w, P0 = w.Pos, Name = sim.IsYouming(w) ? "幽冥刺" : StyleName(w) });
            foreach (var s in sim.Seals) if (!s.Done && s.Owner != null) l.Add(new Shot { Owner = s.Owner, Team = s.Owner.Team, S = s, P0 = s.Pos, Name = "心印" });
            return l;
        }

        /// <summary>
        /// 伤害来源近似(Core 的 HurtActor 不带来源): 步进前后离受击者 ≤4 米的敌方飞行法宝/心印 → 其主人(鸟妖幻影算召唤者);
        /// 否则 正在汲血我的敌人 = 汲血; 6 米内正在近身斩/血遁冲撞的敌人; 4 米内的鸟妖 = 鸟妖扑咬; 都没有 = 最近敌人的“其他”(狮吼、雾、灼烧等)。
        /// </summary>
        static int Attribute(Sim sim, List<Shot> snap, Actor a, Dictionary<Actor, int> at, out string cause)
        {
            Actor best = null; float bd = 4f; cause = "其他";
            foreach (var s in snap)
            {
                if (s.Team == a.Team) continue;
                Vec3 p1 = s.W != null ? s.W.Pos : s.S.Pos;
                float d = MathF.Min(s.P0.DistanceTo(a.Chest), p1.DistanceTo(a.Chest)); if (d < bd) { bd = d; best = s.Owner; cause = s.Name; }
            }
            if (best != null && best.Phantom) { best = best.Summoner; cause = "鸟妖·" + cause; }
            if (best != null && at.TryGetValue(best, out int j)) return j;
            foreach (var kv in at) { var o = kv.Key; if (o.Team != a.Team && !o.Dead && o.BloodTgt == a && o.BloodT > 0) { cause = "汲血"; return kv.Value; } }
            best = null; bd = 6f;
            foreach (var kv in at)
            {
                var o = kv.Key; if (o.Team == a.Team || o.Dead) continue; float d = o.Pos.DistanceTo(a.Pos);
                if (d < bd && (o.SlashT > 0 || o.BloodDashT > 0)) { bd = d; best = o; cause = o.BloodDashT > 0 ? "血遁冲撞" : (Sects.UsesGuardSword(o) ? "近身斩" : "法力震"); }
            }
            if (best != null) return at[best];
            foreach (var o in sim.Actors) if (o.Phantom && !o.Dead && o.Team != a.Team && o.Pos.DistanceTo(a.Pos) < 4 && o.Summoner != null && at.TryGetValue(o.Summoner, out int k)) { cause = "鸟妖扑咬"; return k; }
            bd = 1e9f;
            foreach (var kv in at) { var o = kv.Key; if (o.Team == a.Team || o.Dead) continue; float d = o.Pos.DistanceTo(a.Pos); if (d < bd) { bd = d; best = o; } }
            if (best == null) { cause = "其他"; return -1; }
            cause = Sects.Name(best.Sect) + "·其他";
            return at[best];
        }

        // ------------------------------------------------------------ 汇总
        /// <summary>按 A 方视角归一后的一局</summary>
        sealed class N1 { public float WinA; public bool Draw, Timeout, AFirstDeath, AnyDeath; public float T, HpA, HpB; public FStat[] A, B; public List<string> Log; }

        static List<N1> RunPair(string[] A, string[] B, string map, int realm, int stage, int n, int seed0, bool old)
        {
            var rs = new N1[n];
            Parallel.For(0, n, k =>
            {
                bool swap = (k & 1) == 1; int seed = seed0 + (k >> 1) * 7919;      // 同一种子正反各一局
                var r = swap ? Fight(B, A, map, realm, stage, seed, old) : Fight(A, B, map, realm, stage, seed, old);
                int ta = swap ? 1 : 0;
                var x = new N1 { Timeout = r.Timeout, T = r.T, HpA = ta == 0 ? r.Hp0 : r.Hp1, HpB = ta == 0 ? r.Hp1 : r.Hp0, A = r.S.Where(s => s.Team == ta).ToArray(), B = r.S.Where(s => s.Team != ta).ToArray(), Log = r.Log };
                x.Draw = r.Winner < 0; x.WinA = r.Winner < 0 ? .5f : (r.Winner == ta ? 1 : 0);
                var deaths = r.S.Where(s => s.Dead).OrderBy(s => s.DeathT).ToList();
                x.AnyDeath = deaths.Count > 0; x.AFirstDeath = deaths.Count > 0 && deaths[0].Team == ta;
                rs[k] = x;
            });
            return rs.ToList();
        }

        static string TName(string[] t) => t.Length == 1 ? Nm(t[0]) : t.Distinct().Count() == 1 ? Nm(t[0]) + "×" + t.Length : string.Join("+", t.Select(Nm));

        static string Side(IEnumerable<FStat[]> sides)
        {
            var all = sides.SelectMany(s => s).ToList(); int games = sides.Count(); int per = Math.Max(1, all.Count / Math.Max(1, games));
            float dealt = all.Sum(s => s.Dealt) / all.Count, taken = all.Sum(s => s.Taken) / all.Count, kills = (float)all.Sum(s => s.Kills) / all.Count;
            float dry = (float)all.Count(s => s.EverDry) / all.Count;
            return $"{dealt:0}/{taken:0}/{kills:0.00} | {dry:P0}";
        }

        static string Causes(IEnumerable<FStat> deadOnes)
        {
            var l = deadOnes.Where(s => s.Dead).ToList(); if (l.Count == 0) return "-";
            return string.Join(" ", l.GroupBy(s => s.Cause).OrderByDescending(g => g.Count()).Take(3).Select(g => $"{g.Key}{(float)g.Count() / l.Count:P0}"));
        }
        static string LingMix(List<FStat> ss)
        {
            var d = new Dictionary<string, float>(); foreach (var s in ss) foreach (var kv in s.LingBy) d[kv.Key] = (d.TryGetValue(kv.Key, out var v) ? v : 0) + kv.Value;
            float tot = d.Values.Sum(); if (tot <= 0) return "-";
            return $"人均 {tot / ss.Count:0} = " + string.Join(" ", d.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key}{kv.Value / tot:P0}"));
        }
        static string DmgMix(IEnumerable<FStat> ss)
        {
            var d = new Dictionary<string, float>(); foreach (var s in ss) foreach (var kv in s.DealtBy) d[kv.Key] = (d.TryGetValue(kv.Key, out var v) ? v : 0) + kv.Value;
            float tot = d.Values.Sum(); if (tot <= 0) return "-";
            return string.Join(" ", d.OrderByDescending(kv => kv.Value).Take(3).Select(kv => $"{kv.Key}{kv.Value / tot:P0}"));
        }

        void Part(string part, int n, string dir)
        {
            string map = part.EndsWith("c") ? "cloud" : "plaza"; string head = part.Substring(0, part.Length - 1);
            int realm = head == "jj3" ? 2 : Tuning.R_JIDI, stage = head == "jj3" ? 0 : 2; bool old = head == "old";
            int size = head == "jd1" ? 1 : 3;
            var sb = new StringBuilder(); var log = new StringBuilder();
            var pairs = new List<(string[] A, string[] B)>();
            if (head == "mix")
            {
                var trios = Ids.Select(miss => Ids.Where(x => x != miss).ToArray()).ToArray();      // 缺一派的四种三人组
                for (int i = 0; i < trios.Length; i++) for (int j = i + 1; j < trios.Length; j++) pairs.Add((trios[i], trios[j]));
            }
            else for (int i = 0; i < Ids.Length; i++) for (int j = i; j < Ids.Length; j++) pairs.Add((Enumerable.Repeat(Ids[i], size).ToArray(), Enumerable.Repeat(Ids[j], size).ToArray()));

            var t0 = DateTime.Now;
            sb.AppendLine($"## {part}  地图={(map == "cloud" ? "云海" : "演武场")} 境界={(realm == 2 ? "结丹初期" : "筑基后期")} {size}v{size} 每对阵 {n} 局(正反各半){(old ? " 射程退回旧值" : "")}{(WhatIf.Length > 0 ? " 假如: " + string.Join(",", WhatIf) : "")}");
            sb.AppendLine();
            sb.AppendLine("| A | B | A胜率 | 平局 | 均时长 | 超时 | A余血 | B余血 | A先死 | A 人均 伤害/承伤/击杀 \\| 见底 | B 人均 伤害/承伤/击杀 \\| 见底 | A死因 | B死因 | A伤害构成 | B伤害构成 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            var mat = new Dictionary<(string, string), float>(); var allRes = new List<(string[] A, string[] B, List<N1> R)>();
            int seedBase = 1000;
            foreach (var (A, B) in pairs)
            {
                var rs = RunPair(A, B, map, realm, stage, n, seedBase += 101, old); allRes.Add((A, B, rs));
                float wr = rs.Average(r => r.WinA); mat[(TName(A), TName(B))] = wr; mat[(TName(B), TName(A))] = 1 - wr;
                var fd = rs.Where(r => r.AnyDeath).ToList();
                sb.AppendLine($"| {TName(A)} | {TName(B)} | {wr:P0} | {rs.Count(r => r.Draw) / (float)rs.Count:P0} | {rs.Average(r => r.T):0}s | {rs.Count(r => r.Timeout) / (float)rs.Count:P0} | {rs.Average(r => r.HpA):P0} | {rs.Average(r => r.HpB):P0} | {(fd.Count > 0 ? fd.Count(r => r.AFirstDeath) / (float)fd.Count : 0):P0} | {Side(rs.Select(r => r.A))} | {Side(rs.Select(r => r.B))} | {Causes(rs.SelectMany(r => r.A))} | {Causes(rs.SelectMany(r => r.B))} | {DmgMix(rs.SelectMany(r => r.A))} | {DmgMix(rs.SelectMany(r => r.B))} |");
                log.AppendLine($"===== {TName(A)} vs {TName(B)}  A胜率 {wr:P0} =====");
                for (int k = 0; k < Math.Min(6, rs.Count); k++) { log.AppendLine($"-- 第{k}局 ({(k % 2 == 1 ? "交换出生位" : "原出生位")})"); foreach (var l in rs[k].Log) log.AppendLine("   " + l); }
            }
            // 矩阵
            var names = head == "mix" ? pairs.SelectMany(p => new[] { TName(p.A), TName(p.B) }).Distinct().ToList() : Ids.Select(id => TName(Enumerable.Repeat(id, size).ToArray())).ToList();
            sb.AppendLine(); sb.AppendLine("胜率矩阵(行 打 列, 平局算半场):"); sb.AppendLine();
            sb.AppendLine("| | " + string.Join(" | ", names) + " | 平均(不含镜像) |"); sb.AppendLine("|---" + string.Concat(names.Select(_ => "|---")) + "|---|");
            foreach (var a in names)
            {
                var row = names.Select(b => mat.TryGetValue((a, b), out var v) ? v.ToString("P0") : "-");
                var others = names.Where(b => b != a && mat.ContainsKey((a, b))).Select(b => mat[(a, b)]).ToList();
                sb.AppendLine($"| {a} | " + string.Join(" | ", row) + $" | {(others.Count > 0 ? others.Average() : 0):P0} |");
            }
            // 每派个人数据(全部对阵合计)
            sb.AppendLine(); sb.AppendLine("各派个人数据(本部分全部对局合计): 人均伤害 / 承伤 / 击杀 / 阵亡率 / 法力见底率 / 见底平均秒数"); sb.AppendLine();
            var everyone = allRes.SelectMany(x => x.R.SelectMany(r => r.A.Concat(r.B))).ToList();
            foreach (var id in Ids)
            {
                var l = everyone.Where(s => s.Sect == id).ToList(); if (l.Count == 0) continue;
                sb.AppendLine($"- {Nm(id)}: {l.Average(s => s.Dealt):0} / {l.Average(s => s.Taken):0} / {l.Average(s => s.Kills):0.00} / {l.Count(s => s.Dead) / (float)l.Count:P0} / {l.Count(s => s.EverDry) / (float)l.Count:P0} / {l.Average(s => s.DryT):0.0}s 自损 {l.Average(s => s.SelfHp):0} 回血 {l.Average(s => s.Healed):0} (气血/真气/法力上限 {l[0].MaxHp:0}/{l[0].MaxQi:0}/{l[0].MaxLing:0})  伤害构成: {DmgMix(l)}  死因: {Causes(l)}  法力去向: {LingMix(l)}");
            }
            if (head == "mix")
            {
                sb.AppendLine(); sb.AppendLine("混编: 含该派的三人组的总胜率(每组缺一派, 即“有它 vs 没它”):"); sb.AppendLine();
                foreach (var id in Ids)
                {
                    float w = 0; int c = 0;
                    foreach (var x in allRes) foreach (var r in x.R)
                        {
                            bool inA = x.A.Contains(id), inB = x.B.Contains(id); if (inA == inB) continue;
                            w += inA ? r.WinA : 1 - r.WinA; c++;
                        }
                    sb.AppendLine($"- 有{Nm(id)}的一方: {(c > 0 ? w / c : 0):P0} ({c} 局)");
                }
            }
            if (RoomErrors.Count > 0) { sb.AppendLine(); sb.AppendLine("房间校验错误: " + string.Join("; ", RoomErrors)); }
            sb.AppendLine(); sb.AppendLine($"(用时 {(DateTime.Now - t0).TotalSeconds:0}s)"); sb.AppendLine();
            string tag = WhatIf.Length > 0 ? "_" + string.Join("+", WhatIf) : "";
            File.WriteAllText(Path.Combine(dir, part + tag + ".md"), sb.ToString()); File.WriteAllText(Path.Combine(dir, part + tag + "_log.txt"), log.ToString());
            _out.WriteLine(sb.ToString());
        }

        [Fact]
        public void Sect_room_balance()
        {
            if (Environment.GetEnvironmentVariable("QY_ROOMBAL") != "1") return;
            int n = int.TryParse(Environment.GetEnvironmentVariable("QY_N"), out var nn) ? nn : 40;
            var parts = (Environment.GetEnvironmentVariable("QY_PART") ?? "jd3c,jd3p,jd1c,jd1p,mixc,mixp,jj3c,jj3p,oldc,oldp").Split(',');
            var d = new DirectoryInfo(AppContext.BaseDirectory); while (d != null && !Directory.Exists(Path.Combine(d.FullName, "Tests"))) d = d.Parent;
            string dir = Path.Combine(d?.FullName ?? ".", "obj", "roombal"); Directory.CreateDirectory(dir);
            var wi = Environment.GetEnvironmentVariable("QY_WHATIF"); WhatIf = string.IsNullOrEmpty(wi) ? new string[0] : wi.Split(',');
            float xb = AiBrain.StyXdBackD, xs = AiBrain.StyXdSideD, xl = AiBrain.StyXdLowBackD; ApplyWhatIfStatics();
            try { foreach (var p in parts) Part(p.Trim(), n, dir); } finally { WhatIf = new string[0]; AiBrain.StyXdBackD = xb; AiBrain.StyXdSideD = xs; AiBrain.StyXdLowBackD = xl; }
        }

        /// <summary>冒烟: 房间同款建人后两派都能动手、能分出结果(默认跑, 很快)。</summary>
        [Fact]
        public void Smoke_room_fight_produces_damage()
        {
            var r = Fight(new[] { "qingyun" }, new[] { "wudu" }, "plaza", Tuning.R_JIDI, 2, 5);
            Assert.True(r.S.Sum(s => s.Dealt) > 0);
            Assert.True(r.T > 0);
        }
    }
}
