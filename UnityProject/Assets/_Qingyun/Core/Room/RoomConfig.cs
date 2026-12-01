using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>一个座位的配置(真人与 AI 同一结构; 座位 id = 队伍*3 + 序号)。Team 0=正道(web 'p'), 1=邪道(web 'e')。</summary>
    public sealed class SeatConfig
    {
        public int Seat; public int Team; public string Name = "";
        public int Realm = Tuning.R_JIDI, Stage;
        public Loadout Loadout = new Loadout();
        public List<GongfaLv> Gongfa = new List<GongfaLv>();
        public bool IsAi; public float AiSkill = .7f; public bool AiSense = true;

        public SeatConfig Clone()
        {
            var c = (SeatConfig)MemberwiseClone(); c.Loadout = Loadout.Clone(); c.Gongfa = new List<GongfaLv>(Gongfa); return c;
        }
    }

    public sealed class RoomOptions
    {
        public bool UniformRealm = true; public int UniRealm = Tuning.R_JIDI, UniStage = 2;
        /// <summary>回合时间(秒) 60-900</summary>
        public float TimeLimit = 300;
        public bool Respawn; public int RespawnCount = 1; public float RespawnDelay = 3;
        public bool FriendlyFire;
        /// <summary>false = 全员禁用神识(AI 的 sense 也被关掉)</summary>
        public bool SenseAllowed = true;
    }

    public sealed class ValidationResult
    {
        public readonly List<string> Errors = new List<string>(), Warnings = new List<string>();
        public bool Ok => Errors.Count == 0;
    }

    /// <summary>房间配置: 座位 + 选项。Validate 校验槽位/层数/AI 技能/队伍人数; Build 用同一路径为真人与 AI 生成 Actor。</summary>
    public sealed class RoomConfig
    {
        public const int MaxPerTeam = 3;
        public readonly List<SeatConfig> Seats = new List<SeatConfig>();
        public RoomOptions Options = new RoomOptions();

        /// <summary>校验单个座位(含槽位上限: 攻击≤SLOTS.sword, 防御≤SLOTS.defense, 神通≤SLOTS.spell, 功法≤SLOTS.gongfa 且层数 1-3 不重复)</summary>
        public static void ValidateSeat(SeatConfig s, Tuning T, ValidationResult r)
        {
            string who = "座位" + s.Seat;
            if (s.Team != 0 && s.Team != 1) r.Errors.Add(who + ": 队伍必须为 0 或 1");
            if (s.Realm < 0 || s.Realm >= T.REALMS.Count) r.Errors.Add(who + ": 境界越界");
            if (s.Stage < 0 || s.Stage >= T.STAGES.Count) r.Errors.Add(who + ": 小境界越界");
            var L = s.Loadout;
            if (L.Swords < 0 || L.Orb < 0 || L.Pofog < 0 || L.Pofog > 2) r.Errors.Add(who + ": 法宝数量非法");
            if (L.Swords + L.Orb > T.SLOTS.Sword) r.Errors.Add(who + ": 攻击法宝(飞剑+控水珠)超过 " + T.SLOTS.Sword);
            int def = (L.Guard ? 1 : 0) + (L.Jade ? 1 : 0) + (L.Qi ? 1 : 0);
            if (def > T.SLOTS.Defense) r.Errors.Add(who + ": 防御法宝超过 " + T.SLOTS.Defense);
            int spell = (L.Wave ? 1 : 0) + (L.Mist ? 1 : 0) + (L.Pofog > 0 ? 1 : 0) + (L.Palm ? 1 : 0);
            if (spell > T.SLOTS.Spell) r.Errors.Add(who + ": 神通超过 " + T.SLOTS.Spell);
            if (s.Gongfa.Count > T.SLOTS.Gongfa) r.Errors.Add(who + ": 功法超过 " + T.SLOTS.Gongfa);
            var seen = new HashSet<string>();
            foreach (var g in s.Gongfa)
            {
                if (!T.GONGFA.ContainsKey(g.Id)) r.Errors.Add(who + ": 未知功法 " + g.Id);
                else if (!seen.Add(g.Id)) r.Errors.Add(who + ": 功法重复 " + g.Id);
                if (g.Lv < 1 || g.Lv > 3) r.Errors.Add(who + ": 功法层数须为 1-3 (" + g.Id + ")");
            }
            if (s.IsAi && (s.AiSkill < .1f - 1e-4f || s.AiSkill > 1f + 1e-4f)) r.Errors.Add(who + ": AI 技能须在 0.1-1.0");
            // 警告(不阻止开始)
            if (s.Realm == 0) r.Warnings.Add(who + ": 凡人不能腾空/聚云");
            if (L.Swords > 0 && L.Orb > 0) r.Warnings.Add(who + ": 飞剑与控水珠同带时控水珠不生效");
            if (L.Swords + L.Orb == 0) r.Warnings.Add(who + ": 没有攻击法宝");
            if (def == 0) r.Warnings.Add(who + ": 没有防御法宝");
            bool canMist = false; foreach (var g in s.Gongfa) if (g.Id == "juyun" || g.Id == "wudu" || (s.IsAi && g.Id == "jiuyou")) canMist = true;
            if (L.Mist && !canMist) r.Warnings.Add(who + ": 装备聚云但没有聚云诀/雾都心法");
            if (L.Palm && L.Pofog == 0) r.Warnings.Add(who + ": 破雾掌无破雾");
        }

        public ValidationResult Validate(Tuning T)
        {
            var r = new ValidationResult(); var ids = new HashSet<int>(); int[] cnt = new int[2];
            if (Options.TimeLimit < 60 || Options.TimeLimit > 900) r.Errors.Add("回合时间须在 60-900 秒");
            if (Options.Respawn && (Options.RespawnCount < 1 || Options.RespawnCount > 9)) r.Errors.Add("复活次数须在 1-9");
            if (Options.UniformRealm && (Options.UniRealm < 0 || Options.UniRealm >= T.REALMS.Count || Options.UniStage < 0 || Options.UniStage >= T.STAGES.Count)) r.Errors.Add("统一修为越界");
            foreach (var s in Seats)
            {
                if (!ids.Add(s.Seat)) r.Errors.Add("座位号重复 " + s.Seat);
                if (s.Team == 0 || s.Team == 1) cnt[s.Team]++;
                ValidateSeat(s, T, r);
            }
            for (int t = 0; t < 2; t++) { if (cnt[t] > MaxPerTeam) r.Errors.Add("队伍 " + t + " 超过 " + MaxPerTeam + " 席"); if (cnt[t] == 0) r.Errors.Add("队伍 " + t + " 没有参战者"); }
            return r;
        }

        /// <summary>生效境界: 统一修为开启时忽略座位自带的境界</summary>
        public void EffectiveRealm(SeatConfig s, out int realm, out int stage)
        { if (Options.UniformRealm) { realm = Options.UniRealm; stage = Options.UniStage; } else { realm = s.Realm; stage = s.Stage; } }

        /// <summary>座位 → ActorSpec(真人与 AI 同一路径: 同样的属性公式、法宝位、功法; 区别仅在 IsPlayer / Ai)。</summary>
        public ActorSpec ToSpec(SeatConfig s, Tuning T)
        {
            EffectiveRealm(s, out int realm, out int stage);
            var spec = new ActorSpec
            {
                Kind = s.IsAi ? "seat_ai" : "player", Name = s.Name, Team = s.Team == 0 ? Team.Player : Team.Enemy, Realm = realm, Stage = stage,
                Loadout = s.Loadout.Clone(), Gongfa = new List<GongfaLv>(s.Gongfa), IsPlayer = !s.IsAi, Evil = s.Team == 1, HbR = s.IsAi ? .5f : .38f,
                Fly = true, Look = "seat" + s.Seat,
            };
            if (s.IsAi)
                spec.Ai = new AiState { Skill = MathUtil.Clamp(s.AiSkill, .1f, 1f), Sense = s.AiSense && Options.SenseAllowed, CanFly = true, Want = 10 + 4 * s.AiSkill, AtkMin = 1.8f - .5f * s.AiSkill, AtkMax = 3.2f - .8f * s.AiSkill, WaveP = .15f, DefP = 1, MistUse = s.Loadout.Mist, BeamP = s.Loadout.Pofog > 0 ? (spec.Evil ? .9f : .55f) : 0, PalmP = s.Loadout.Palm ? .5f : 0 };
            return spec;
        }

        /// <summary>
        /// 为所有座位创建 Actor(云海全程空战, 同队出生在一条线上)。返回 座位→Actor。真人座位的 Input 由 Net/Game 填写。
        /// 同时把 sim 设为云海场景并清空已有角色(玩家也由本函数创建)。
        /// </summary>
        public Dictionary<int, Actor> Build(Sim sim)
        {
            var map = new Dictionary<int, Actor>(); int[] idx = new int[2];
            sim.RemoveEnemies(); foreach (var a in new List<Actor>(sim.Actors)) sim.RemoveActor(a);
            sim.LoadScene("cloud"); sim.Group = true;
            foreach (var s in Seats)
            {
                var sp = ToSpec(s, sim.T); int i = idx[s.Team & 1]++;
                sp.X = sim.Env.SpawnX + (i - 1) * 6; sp.Z = sim.Env.SpawnZ - (s.Team == 0 ? 0 : 30); sp.Y = 10 + i;
                var A = sim.SpawnUnit(sp); A.Yaw = s.Team == 0 ? MathF.PI : 0; sim.ResetActor(A); A.Fly = true; A.OnGround = false;
                if (sp.IsPlayer) A.Input.CamYaw = s.Team == 0 ? 0 : MathF.PI;
                map[s.Seat] = A;
            }
            return map;
        }
    }

    public sealed class MatchResult { public bool Over; public int Winner = -1; public string Reason = ""; public float HpFrac0, HpFrac1; }

    /// <summary>
    /// 3v3 对局规则: 一方全灭(在场 = 存活或仍可复活)即败; 超时按双方平均气血比例高者胜, 相等平局; 可选复活(次数/延迟)。
    /// 用法: new MatchRules(sim, options, map...) 每帧 Tick(dt)(在 sim.Step 之后), 读 Result。
    /// </summary>
    public sealed class MatchRules
    {
        readonly Sim _sim; readonly RoomOptions _o; readonly List<Actor> _all = new List<Actor>();
        readonly Dictionary<Actor, int> _lives = new Dictionary<Actor, int>(); readonly Dictionary<Actor, float> _timer = new Dictionary<Actor, float>();
        public float Elapsed; public MatchResult Result = new MatchResult();
        public Action<Actor> OnRespawn;

        public MatchRules(Sim sim, RoomOptions o, IEnumerable<Actor> fighters)
        {
            _sim = sim; _o = o;
            foreach (var a in fighters) { _all.Add(a); _lives[a] = o.Respawn ? o.RespawnCount : 0; }
        }

        public int LivesLeft(Actor a) => _lives.TryGetValue(a, out var n) ? n : 0;
        /// <summary>在场: 存活, 或阵亡但还有复活次数</summary>
        public bool Present(Actor a) => !a.Dead || LivesLeft(a) > 0;
        int TeamIdx(Actor a) => a.Team == Team.Player ? 0 : 1;

        public float TeamHpFrac(int team)
        {
            float sum = 0; int n = 0;
            foreach (var a in _all) if (TeamIdx(a) == team) { n++; sum += a.Dead ? 0 : MathUtil.Clamp(a.Hp / a.MaxHp, 0, 1); }
            return n == 0 ? 0 : sum / n;
        }

        public void Respawn(Actor a)
        {
            _lives[a]--; var p = a.Pos; _sim.ResetActor(a); a.Fly = true; a.OnGround = false;
            a.Pos = new Vec3(_sim.Env.SpawnX + (a.Id % 3 - 1) * 6, 10, _sim.Env.SpawnZ - (a.Team == Team.Player ? 0 : 30)); a.Invuln = 2; _sim.UpdateBoxes(a);
            OnRespawn?.Invoke(a);
        }

        public MatchResult Tick(float dt)
        {
            if (Result.Over) return Result;
            Elapsed += dt;
            foreach (var a in _all)
            {
                if (a.Dead && LivesLeft(a) > 0)
                {
                    float t = _timer.TryGetValue(a, out var tt) ? tt : _o.RespawnDelay; t -= dt;
                    if (t <= 0) { _timer.Remove(a); Respawn(a); } else _timer[a] = t;
                }
            }
            Result = Decide(); return Result;
        }

        /// <summary>当前胜负判定(纯函数式, 不推进时间)</summary>
        public MatchResult Decide()
        {
            int[] present = new int[2], total = new int[2];
            foreach (var a in _all) { total[TeamIdx(a)]++; if (Present(a)) present[TeamIdx(a)]++; }
            var r = new MatchResult { HpFrac0 = TeamHpFrac(0), HpFrac1 = TeamHpFrac(1) };
            if (present[0] == 0 && present[1] == 0) { r.Over = true; r.Winner = -1; r.Reason = "同归于尽"; }
            else if (present[0] == 0) { r.Over = true; r.Winner = 1; r.Reason = "全灭"; }
            else if (present[1] == 0) { r.Over = true; r.Winner = 0; r.Reason = "全灭"; }
            else if (Elapsed >= _o.TimeLimit)
            {
                r.Over = true; r.Reason = "超时";
                r.Winner = MathF.Abs(r.HpFrac0 - r.HpFrac1) < 1e-4f ? -1 : (r.HpFrac0 > r.HpFrac1 ? 0 : 1);
            }
            return r;
        }
    }
}
