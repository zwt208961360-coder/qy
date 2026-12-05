using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    public partial class AiState
    {
        /// <summary>跟随的领头人(沈砚回城后跟着师兄): 非空且活着时, AiBrain.PickTarget 只挑领头人 LeashR 米内或正在打自己的敌人。</summary>
        public Actor Leader; public float LeashR = 15f;
    }

    /// <summary>
    /// 废城(第三章 town_blood_pit)专属逻辑: 开局布置凡人与师弟、凡人状态机(躲/蹲/沿街逃/获救/死)、邪修汲血秒杀凡人、
    /// 师弟沈砚的隐藏与发现、建筑倒塌结算、以身合剑撞建筑。联机(Env.Destructible=false)时不生成凡人与师弟。
    /// (原先 Codex 写在 Sim.cs / Sim.Flow.cs 里的这部分逻辑已整理到这里。)
    /// </summary>
    public partial class Sim
    {
        /// <summary>武器伤害 × 结构系数 = 对建筑的伤害(剑气、以身合剑再 ×2)。</summary>
        public const float StructDmgK = 4f;
        /// <summary>
        /// 境界对拆建筑的倍率: 按该境界基础气血 / 筑基基础气血(凡人 .5、筑基 1、结丹 3、元婴 9、阳神 27)。
        /// 修士斗法看的是相对实力(Pow 各境界相同), 但凡人砖木在高境界手里不堪一击。
        /// </summary>
        public float StructRealmK(Actor by)
        {
            if (by == null || by.Realm < 0 || by.Realm >= T.REALMS.Count) return 1;
            return T.REALMS[by.Realm].Hp / T.REALMS[Tuning.R_JIDI].Hp;
        }

        readonly Dictionary<Actor, float> _mortalAttackT = new Dictionary<Actor, float>();
        readonly Dictionary<Mortal, List<Vec3>> _fleeRoute = new Dictionary<Mortal, List<Vec3>>();
        readonly Dictionary<long, float> _mergeStructT = new Dictionary<long, float>();
        int _juniorHouse, _townFrame; Vec3 _juniorSpot;
        /// <summary>沈砚护送阶段: 0 无 / 1 带凡人出城 / 2 城外安顿 / 3 回城参战(交给 AI)。</summary>
        int _juniorPhase; float _juniorT; List<Vec3> _juniorRoute; readonly List<Mortal> _juniorFlock = new List<Mortal>(); bool _juniorFlared;
        /// <summary>
        /// 护送节奏: 沈砚给同行凡人贴了神行符(被护送者跑 JuniorFlockSpeed, 老人/孩子略慢), 自己领跑 JuniorEscortSpeed;
        /// 有人落后 JuniorLagSoft 米起逐渐放慢, 落后 JuniorLagHard 米以上只慢走等人(不原地站死)。原先 4.4 米/秒 + 落后 9 米就停步, 出城要 45 秒。
        /// </summary>
        public const int JuniorFlockN = 6; public const float JuniorEscortSpeed = 7.4f, JuniorFlockSpeed = 6.8f, JuniorLagSoft = 8f, JuniorLagHard = 13f, JuniorSettleT = 3f, JuniorEscortMaxT = 70f;
        /// <summary>回城后跟随师兄: 只打师兄身边 JuniorLeashR 米内(或正在打他)的敌人; 离师兄超过 JuniorRegroupR 米就遁回; 站位在师兄侧后方约 JuniorSlotR 米。</summary>
        public const float JuniorLeashR = 15f, JuniorRegroupR = 20f, JuniorKeepR = 10f, JuniorSlotR = 5f;
        public const int JuniorFlareColor = 0x7fdcff;
        bool JuniorEscorting(Actor A) => A != null && A == Junior && _juniorPhase > 0 && _juniorPhase < 3;
        bool JuniorFollowing(Actor A) => A != null && A == Junior && _juniorPhase == 3;
        bool JuniorEscorted(Mortal m) { if (_juniorPhase != 1) return false; for (int i = 0; i < _juniorFlock.Count; i++) if (_juniorFlock[i] == m) return true; return false; }

        bool TownFightOn => FightKind == "town_blood_pit" && Env != null && Env.Destructible;

        // ================= 开局 =================
        /// <summary>StartFight 末尾调用: 复原城里所有建筑(重来时), 布置凡人与藏起来的师弟。</summary>
        void SetupTownFight(bool townFight)
        {
            Mortals.Clear(); Junior = null; _juniorHouse = 0; _juniorPhase = 0; _juniorRoute = null; _juniorFlock.Clear(); _juniorFlared = false; _mortalAttackT.Clear(); _fleeRoute.Clear(); _mergeStructT.Clear();
            SetupFormation(townFight);      // 血池大阵 + 元婴计时(Sim.Formation.cs); 非废城战时清空
            if (!townFight || Env.Kind != "mortal_town") return;
            ResetTownStructures();
            if (!Env.Destructible) return;      // 联机废城: 不放凡人、不放师弟
            int n = 0;
            foreach (var spot in TownPlan.MortalSpots)
            {
                var p = spot.Pos; p.Y = FloorAt(p.X, p.Z);
                Mortals.Add(new Mortal { Id = ++n, Pos = p, State = spot.State, HouseId = spot.HouseId, LookSeed = n * 7919 + 13, Child = n % 9 == 0, Female = n % 2 == 0, Elder = n % 7 == 0, Yaw = Rng.Next() * 6.283f });
            }
            if (TownPlan.HideSpots.Count > 0)
            {
                int k = Rng.Int(TownPlan.HideSpots.Count); _juniorHouse = TownPlan.HideSpots[k];
                _juniorSpot = k < TownPlan.HideSpotPos.Count ? TownPlan.HideSpotPos[k] : Vec3.Zero;
                var home = FindStructure(_juniorHouse); if (k >= TownPlan.HideSpotPos.Count && home != null) _juniorSpot = new Vec3(home.X, 0, home.Z);
            }
            else _juniorSpot = new Vec3(35, 0, -50);
            var spec = new ActorSpec
            {
                Team = Team.Player, Kind = "junior", Name = "沈砚", Look = "junior", Realm = 1, Stage = 0, HbR = .38f, X = _juniorSpot.X, Y = FloorAt(_juniorSpot.X, _juniorSpot.Z), Z = _juniorSpot.Z,
                Loadout = new Loadout { Swords = 2, Guard = true, Jade = true, Wave = true, Blink = false, Mist = false, Qi = false, Palm = false, Pofog = 0 },
                Ai = new AiState { Skill = .6f, Sense = true, CanFly = T.REALMS[1].Fly, Want = 9, AtkMin = 2f, AtkMax = 3.4f, Aggr = .9f, WaveP = .15f, DefP = .8f, Cover = true },
            };
            spec.Gongfa.Add(new GongfaLv("qingyun", 1));
            Junior = CreateActor(spec); Junior.Fly = false; Junior.OnGround = true; Junior.Yaw = MathF.PI; UpdateBoxes(Junior);
            StartJuniorEscort();
        }

        // ================= 沈砚: 先带凡人出城, 再回来参战 =================
        /// <summary>开局: 沈砚现身于藏身处, 招呼附近躲着的凡人一起沿街逃往最近城门。</summary>
        void StartJuniorEscort()
        {
            var J = Junior; _juniorPhase = 1; _juniorT = 0; _juniorFlock.Clear(); _juniorFlared = false;
            _juniorRoute = PlanFleeRoute(new Mortal { Pos = J.Pos, HouseId = _juniorHouse });
            // 离他最近的几名凡人和他躲在一处(同一屋里), 开局一起出发, 走同一条路
            var cand = new List<Mortal>(); foreach (var m in Mortals) if (m.State == MortalState.Hide || m.State == MortalState.Cower) cand.Add(m);
            cand.Sort((a, b) => a.Pos.DistanceSq(J.Pos).CompareTo(b.Pos.DistanceSq(J.Pos)));
            for (int i = 0; i < cand.Count && i < JuniorFlockN; i++)
            {
                var m = cand[i]; float a = i * 1.047f, r = .9f + (i % 2) * .5f;
                m.Pos = new Vec3(J.Pos.X + MathF.Cos(a) * r, 0, J.Pos.Z + MathF.Sin(a) * r); m.Pos.Y = FloorAt(m.Pos.X, m.Pos.Z); m.HouseId = _juniorHouse;
                _juniorFlock.Add(m); StartFlee(m);
            }
            if (Script == null) Script = new List<ScriptedBark>();
            Script.Add(new ScriptedBark { T = 15f, Who = "沈砚", Text = "师兄！我先护着乡亲们出城，去去就回！" });      // 排在开场/邪修台词(.5~12 秒)之后, 不被顶掉
        }

        /// <summary>护送阶段每帧(代替 AI): 沿路线跑, 等落后的凡人; 出城后安顿片刻, 再交还 AI 回城参战。</summary>
        void StepJuniorEscort(Actor J, float dt)
        {
            _juniorT += dt; J.Mv = Vec3.Zero; J.WantDash = false; J.Target = null;
            if (!_juniorFlared)
            {   // 出发前先放一枚传讯烟花: 告诉师兄(和城外)他在护送凡人
                _juniorFlared = true;
                Events.Flare(J.Chest + new Vec3(0, .6f, 0), JuniorFlareColor);
                Events.Hint("沈砚放出了传讯烟花", 3f);
            }
            if (_juniorPhase == 1)
            {
                // 带头的人不能把乡亲甩太远: 最慢的那位落后 JuniorLagSoft 米起逐渐放慢, 落后 JuniorLagHard 米以上只慢走; 落后 35 米以上的视为走散, 不再等
                Vec3 head = _juniorRoute != null && _juniorRoute.Count > 0 ? _juniorRoute[0] - J.Pos : Vec3.Zero; head.Y = 0;
                float lag = 0; foreach (var m in _juniorFlock) if (m.State == MortalState.Flee) { var rel = m.Pos - J.Pos; rel.Y = 0; if (rel.Dot(head) > 0) continue;      // 跑在前头的不算掉队
                    float d = rel.Length; if (d < 35f && d > lag) lag = d; }
                float spd = JuniorEscortSpeed * (1 - .8f * MathUtil.Clamp((lag - JuniorLagSoft) / (JuniorLagHard - JuniorLagSoft), 0, 1));
                bool wait = spd < .5f;
                float step = spd * dt; Vec3 dir = Vec3.Zero;
                while (step > 0 && _juniorRoute != null && _juniorRoute.Count > 0)
                {
                    var t = _juniorRoute[0]; float dx = t.X - J.Pos.X, dz = t.Z - J.Pos.Z, d = MathF.Sqrt(dx * dx + dz * dz);
                    if (d < .05f) { _juniorRoute.RemoveAt(0); continue; }
                    dir = new Vec3(dx / d, 0, dz / d); float mv = MathF.Min(d, step); J.Pos.X += dir.X * mv; J.Pos.Z += dir.Z * mv; step -= mv;
                    if (mv >= d - 1e-4f) _juniorRoute.RemoveAt(0);
                }
                if (dir.LengthSq > 0) J.Yaw = MathF.Atan2(dir.X, dir.Z);
                J.Vel = dir * (wait ? 0 : spd); J.Fly = false; J.OnGround = true; J.Vy = 0;
                J.Pos.Y = GroundAt(J.Pos.X, J.Pos.Y + .6f, J.Pos.Z, .05f); UpdateBoxes(J);
                bool outside = MathF.Abs(J.Pos.X) > 136 || MathF.Abs(J.Pos.Z) > 136;
                if (outside || _juniorRoute == null || _juniorRoute.Count == 0 || _juniorT > JuniorEscortMaxT)
                {
                    _juniorPhase = 2; _juniorT = 0; J.Vel = Vec3.Zero;
                    Bark("沈砚", "乡亲们往山里去，别回头！", true);
                }
            }
            else if (_juniorPhase == 2)
            {
                J.Vel = Vec3.Zero;
                if (_juniorT >= JuniorSettleT)
                {
                    _juniorPhase = 3;
                    foreach (var m in _juniorFlock) if (m.State == MortalState.Flee && (MathF.Abs(m.Pos.X) > 128 || MathF.Abs(m.Pos.Z) > 128)) { m.State = MortalState.Rescued; _fleeRoute.Remove(m); }
                    Bark("沈砚", "师兄，人都送出去了，我回来了！", true);
                    if (J.Ai != null) { J.Ai.Leader = Player; J.Ai.LeashR = JuniorLeashR; }      // 回城后跟着师兄打(JuniorFollow)
                }
            }
        }

        /// <summary>
        /// 回城参战(阶段 3, UpdateEnemies 中 AiBrain.Think 之后、MoveActor 之前): 沈砚是师兄的跟班, 不单独冲阵。
        /// 出手目标已由 AiState.Leader 限制在师兄身边(AiBrain.PickTarget); 这里改写移动意图:
        /// 离师兄超过 JuniorRegroupR → 腾云遁回; 有目标时允许 AI 游斗走位, 但离师兄超过 JuniorKeepR 就往回收; 没目标 → 站到师兄侧后方。
        /// 血池大阵未破时不往阵罩里钻(去掉向阵心的分量)。
        /// </summary>
        void JuniorFollow(Actor J, float dt)
        {
            var P = Player; if (P == null || P.Dead || P.Gone || J.MergeT > 0 || J.BloodDashT > 0) return;
            float pyaw = P.Yaw; Vec3 fwd = new Vec3(MathF.Sin(pyaw), 0, MathF.Cos(pyaw)), side = new Vec3(fwd.Z, 0, -fwd.X);
            Vec3 slot = P.Pos - fwd * (JuniorSlotR * .6f) + side * (JuniorSlotR * .8f);      // 侧后方
            if (FormationActive) { float sx = slot.X - Formation.C.X, sz = slot.Z - Formation.C.Z, sd = MathF.Sqrt(sx * sx + sz * sz), keep = Formation.R + 4; if (sd < keep) { if (sd < .01f) { sx = 1; sd = 1; } slot.X = Formation.C.X + sx / sd * keep; slot.Z = Formation.C.Z + sz / sd * keep; } }
            float px = P.Pos.X - J.Pos.X, pz = P.Pos.Z - J.Pos.Z, dP = MathF.Sqrt(px * px + pz * pz);
            float sx2 = slot.X - J.Pos.X, sz2 = slot.Z - J.Pos.Z, dS = MathF.Sqrt(sx2 * sx2 + sz2 * sz2);
            Vec3 toSlot = dS > 1e-3f ? new Vec3(sx2 / dS, 0, sz2 / dS) : Vec3.Zero;
            var tg = J.Target; bool fighting = tg != null && !tg.Dead && !tg.Gone;
            Vec3 mv = J.Mv;
            if (dP > JuniorRegroupR)
            {   // 落单: 遁回师兄身边(远时升高越过屋顶, 近了再落到师兄高度)
                mv = toSlot; J.WantDash = J.Ling > J.MaxLing * .2f && !J.Dry;
                J.Yaw = MathUtil.AngLerp(J.Yaw, MathUtil.LookYaw(toSlot.X, toSlot.Z), 1 - MathF.Exp(-dt * 6));
            }
            else if (fighting)
            {   // 跟着打: AI 的游斗走位保留, 但不许离师兄超过 JuniorKeepR
                if (dP > JuniorKeepR) { float k = MathUtil.Clamp((dP - JuniorKeepR) / 4f, 0, 1); mv = mv * (1 - k) + toSlot * k; }
                J.WantDash = false;
            }
            else
            {   // 没仗可打: 站到师兄侧后方, 朝师兄看的方向
                mv = dS > 1.5f ? toSlot * (dS > 6 ? 1f : .55f) : Vec3.Zero; J.WantDash = dP > 14 && J.Ling > J.MaxLing * .3f;
                if (dS <= 1.5f) J.Yaw = MathUtil.AngLerp(J.Yaw, pyaw, 1 - MathF.Exp(-dt * 4));
                else J.Yaw = MathUtil.AngLerp(J.Yaw, MathUtil.LookYaw(toSlot.X, toSlot.Z), 1 - MathF.Exp(-dt * 6));
            }
            if (J.Fly) { float wantY = MathF.Max(FloorAt(J.Pos.X, J.Pos.Z) + (dP > JuniorRegroupR + 15 ? 9f : dP > JuniorRegroupR ? 3f : 1f), P.Pos.Y + (fighting ? 1f : .3f)); mv.Y = MathUtil.Clamp((wantY - J.Pos.Y) * .6f, -1, 1); }
            if (FormationActive)
            {   // 阵罩未破: 去掉朝阵心的分量(正道进不去, 贴上去只会被阵里的邪修围殴)
                float fx = J.Pos.X - Formation.C.X, fz = J.Pos.Z - Formation.C.Z, fd = MathF.Sqrt(fx * fx + fz * fz);
                if (fd < Formation.R + 4 && fd > .01f) { fx /= fd; fz /= fd; float inw = -(mv.X * fx + mv.Z * fz); if (inw > 0) { mv.X += fx * inw; mv.Z += fz * inw; } }
            }
            if (mv.LengthSq > 1) mv = mv.Normalized();
            J.Mv = mv;
        }

        readonly Dictionary<int, Structure> _structById = new Dictionary<int, Structure>(); List<Structure> _structByIdL; int _structByIdN = -1;
        /// <summary>按 Id 找结构: 字典缓存, Env.Structures 换了(或数量变了)就重建; 同 Id 取第一个(同原线性查找)。</summary>
        Structure FindStructure(int id)
        {
            var l = Env.Structures; if (l == null) return null;
            if (l != _structByIdL || l.Count != _structByIdN) { _structById.Clear(); foreach (var s in l) if (!_structById.ContainsKey(s.Id)) _structById[s.Id] = s; _structByIdL = l; _structByIdN = l.Count; }
            return _structById.TryGetValue(id, out var r) && r.Id == id ? r : null;
        }

        /// <summary>重来时把城复原: 按同一 seed 重新生成, 拷回耐久/状态/盒子, 并通知外观层刷新。</summary>
        void ResetTownStructures()
        {
            var fresh = TownPlan.Build(TownPlan.LastSeed); var byId = new Dictionary<int, Structure>(); foreach (var f in fresh) byId[f.Id] = f;
            foreach (var s in Env.Structures)
            {
                if (!byId.TryGetValue(s.Id, out var f)) continue;
                bool changed = s.State != f.State || MathF.Abs(s.Hp - f.Hp) > .01f;
                s.Hp = f.Hp; s.MaxHp = f.MaxHp; s.State = f.State; s.Boxes = f.Boxes;
                if (changed) Events.StructureChanged(s);
            }
            _sBound.Clear(); Grid.Rebuild(Env);
        }

        // ================= 每帧: 凡人 + 师弟 =================
        void UpdateTownPeople(float dt)
        {
            if (!TownFightOn) return;
            var p = Player; _townFrame++;
            foreach (var m in Mortals)
            {
                // 躲/蹲: 不寻路; 危险检查错开分帧(每人每 5 帧一次, 约 0.08 秒)。逃跑: 路线在 StartFlee 里算一次缓存, 每帧只沿路点移动。
                if (m.State == MortalState.Hide || m.State == MortalState.Cower)
                {
                    if ((m.Id + _townFrame) % 5 == 0 && DangerNear(m.Pos, 15)) StartFlee(m);
                }
                if (m.State == MortalState.Flee) StepFlee(m, dt);
            }
            // 沈砚: 旧版"藏起来等玩家找"(现已改为开局护送凡人出城, 见 StartJuniorEscort); 仅当他仍处于隐藏状态时才走这里
            if (_juniorPhase == 0 && Mode == GameMode.Fight && Junior != null && Junior.Gone && !Junior.Dead && p != null && !p.Dead)      // 护送版(_juniorPhase>0)不走; 胜利后全员 Gone 也不会再"现身"
            {
                var home = FindStructure(_juniorHouse); bool crushed = home != null && home.State == StructState.Destroyed;
                if (p.Pos.DistanceTo(Junior.Pos) < 6 || crushed) RevealJunior(crushed);
            }
        }

        void RevealJunior(bool crushed)
        {
            var J = Junior; J.Gone = false; J.Fly = false; J.OnGround = true; J.Vy = 0; J.Vel = Vec3.Zero;
            J.Pos.Y = FloorAt(J.Pos.X, J.Pos.Z); UpdateBoxes(J);
            foreach (var w in Weapons) if (w.Owner == J) { w.State = w.Kind == WeaponKind.Wave ? WState.Idle : WState.Orbit; w.Team = J.Team; }
            if (crushed) { J.Hp = MathF.Max(1, J.Hp - J.MaxHp * .15f); Text(J.Chest, "压伤", "hurt"); }
            var pl = Player; if (pl != null) J.Yaw = MathUtil.LookYaw(pl.Pos.X - J.Pos.X, pl.Pos.Z - J.Pos.Z);
            Burst(J.Chest, 0xbfe6ff, 16, 4, .6f, .7f);
            Bark("沈砚", "师兄！我在底下躲了三天……他们在血池边杀人，我打不过。", true);
            if (Script == null) Script = new List<ScriptedBark>();
            Script.Add(new ScriptedBark { T = FightT + 4.5f, Who = "沈砚", Text = "我跟着师兄！" });
        }

        /// <summary>附近 r 米内有邪修, 或有飞行中的法宝/流弹(修士交手) → 危险。</summary>
        bool DangerNear(Vec3 pos, float r)
        {
            float r2 = r * r;
            foreach (var a in Actors) if (a.Evil && !a.Dead && !a.Gone && a.Pos.DistanceSq(pos) < r2) return true;
            float w2 = r2 * .45f;
            foreach (var w in Weapons) if (w.State == WState.Fly && w.Pos.DistanceSq(pos) < w2) return true;
            return false;
        }
        /// <summary>建筑受击/倒塌时惊动附近躲着的凡人。</summary>
        void ScareMortals(Vec3 at, float r)
        {
            float r2 = r * r;
            foreach (var m in Mortals) if ((m.State == MortalState.Hide || m.State == MortalState.Cower) && (m.Pos.X - at.X) * (m.Pos.X - at.X) + (m.Pos.Z - at.Z) * (m.Pos.Z - at.Z) < r2) StartFlee(m);
        }

        void StartFlee(Mortal m)
        {
            if (m.State == MortalState.Dead || m.State == MortalState.Rescued) return;
            m.State = MortalState.Flee; var route = PlanFleeRoute(m); _fleeRoute[m] = route;
            m.HasFleeTarget = route.Count > 0; if (m.HasFleeTarget) m.FleeTarget = route[route.Count - 1];
        }

        /// <summary>
        /// 逃跑路线: 出屋门 → 横穿到最近的街/巷中线 → 沿街网(小巷→街, 次街→十字主街)走向最近城门, 不穿过中央血池广场 → 出城门 10 米即获救。
        /// </summary>
        List<Vec3> PlanFleeRoute(Mortal m)
        {
            var r = new List<Vec3>(); float x = m.Pos.X, z = m.Pos.Z;
            var h = m.HouseId > 0 ? FindStructure(m.HouseId) : null;
            if (h != null && h.Hollow && h.State != StructState.Destroyed && InStructFoot(h, m.Pos, .2f))
            {
                float c = MathF.Cos(h.Yaw), s = MathF.Sin(h.Yaw), hd = h.D * .5f;
                Vec3 L(float lx, float lz) => new Vec3(h.X + lx * c + lz * s, 0, h.Z - lx * s + lz * c);
                r.Add(L(0, hd - 1.1f)); var o = L(0, hd + 2.2f); r.Add(o); x = o.X; z = o.Z;
            }
            if (MathF.Abs(x) > 128 || MathF.Abs(z) > 128) { r.Add(new Vec3(x * 1.2f, 0, z * 1.2f)); return r; }
            // 最近的南北向/东西向通道(街中线或小巷)
            float bestD = 1e9f, lane = 0; bool ns = true;
            void Try(float v, bool isNs, float lo, float hi)
            {
                float along = isNs ? z : x; if (along < lo - 1 || along > hi + 1) return;
                float d = MathF.Abs((isNs ? x : z) - v); if (d < bestD) { bestD = d; lane = v; ns = isNs; }
            }
            foreach (float v in StreetLines) { Try(v, true, -126, 126); Try(v, false, -126, 126); }
            foreach (var a in TownPlan.Alleys) { if (a.D > a.W) Try(a.X, true, a.Z - a.D * .5f, a.Z + a.D * .5f); else Try(a.Z, false, a.X - a.W * .5f, a.X + a.W * .5f); }
            if (ns) { x = lane; } else { z = lane; }
            r.Add(new Vec3(x, 0, z));
            bool isStreet(float v) => MathF.Abs(v) < .5f || MathF.Abs(MathF.Abs(v) - 65) < .5f || MathF.Abs(MathF.Abs(v) - 123) < .5f;
            if (!isStreet(lane))
            {   // 小巷: 走到离得近的巷口, 上街
                TownRect al = default;      // 同 List.Find: 取第一个匹配, 找不到为 default
                foreach (var a in TownPlan.Alleys) if (ns ? MathF.Abs(a.X - lane) < .01f && z >= a.Z - a.D * .5f - 1 && z <= a.Z + a.D * .5f + 1 : MathF.Abs(a.Z - lane) < .01f && x >= a.X - a.W * .5f - 1 && x <= a.X + a.W * .5f + 1) { al = a; break; }
                if (ns) { float e0 = al.Z - al.D * .5f, e1 = al.Z + al.D * .5f; z = Nearest(z, e0, e1) < 0 ? StreetBeyond(e0, -1) : StreetBeyond(e1, 1); }
                else { float e0 = al.X - al.W * .5f, e1 = al.X + al.W * .5f; x = Nearest(x, e0, e1) < 0 ? StreetBeyond(e0, -1) : StreetBeyond(e1, 1); }
                r.Add(new Vec3(x, 0, z)); ns = !ns;      // 现在站在横向的街上
            }
            if (ns)
            {   // 在南北向的街上(x = x)
                if (MathF.Abs(x) < .5f) { float sg = z < 0 ? -1 : 1; r.Add(new Vec3(0, 0, sg * 140)); }
                else { r.Add(new Vec3(x, 0, 0)); float sg = x < 0 ? -1 : 1; r.Add(new Vec3(sg * 140, 0, 0)); }
            }
            else
            {   // 在东西向的街上(z = z)
                if (MathF.Abs(z) < .5f) { float sg = x < 0 ? -1 : 1; r.Add(new Vec3(sg * 140, 0, 0)); }
                else { r.Add(new Vec3(0, 0, z)); float sg = z < 0 ? -1 : 1; r.Add(new Vec3(0, 0, sg * 140)); }
            }
            return r;
        }
        static readonly float[] StreetLines = { -123f, -65f, 0f, 65f, 123f };      // 街中线坐标(南北/东西同)
        static int Nearest(float v, float a, float b) => MathF.Abs(v - a) <= MathF.Abs(v - b) ? -1 : 1;
        /// <summary>巷口外最近的街中线(e 为巷口坐标, dir 为出巷方向)。</summary>
        static float StreetBeyond(float e, int dir)
        {
            float best = e + dir * 4, bd = 1e9f;
            foreach (float v in StreetLines) { float d = (v - e) * dir; if (d > -1 && d < bd) { bd = d; best = v; } }
            return best;
        }

        void StepFlee(Mortal m, float dt)
        {
            if (!_fleeRoute.TryGetValue(m, out var route) || route.Count == 0) { route = PlanFleeRoute(m); _fleeRoute[m] = route; if (route.Count == 0) return; }
            float speed = m.Elder ? 3f : m.Child ? 3.5f : 4.2f;
            if (JuniorEscorted(m)) speed = JuniorFlockSpeed * (m.Elder ? .94f : m.Child ? .97f : 1f);      // 沈砚的神行符
            float step = speed * dt;
            while (step > 0 && route.Count > 0)
            {
                var t = route[0]; float dx = t.X - m.Pos.X, dz = t.Z - m.Pos.Z, d = MathF.Sqrt(dx * dx + dz * dz);
                if (d < .05f) { route.RemoveAt(0); continue; }
                m.Yaw = MathF.Atan2(dx, dz); float mv = MathF.Min(d, step); m.Pos.X += dx / d * mv; m.Pos.Z += dz / d * mv; step -= mv;
                if (mv >= d - 1e-4f) route.RemoveAt(0);
            }
            m.Pos.Y = GroundAt(m.Pos.X, m.Pos.Y, m.Pos.Z, .05f);
            if (MathF.Abs(m.Pos.X) > 136 || MathF.Abs(m.Pos.Z) > 136 || route.Count == 0) { m.State = MortalState.Rescued; _fleeRoute.Remove(m); }
        }

        /// <summary>凡人死亡(by=凶手, 可空)。</summary>
        void KillMortal(Mortal m)
        {
            if (m.State == MortalState.Dead || m.State == MortalState.Rescued) return;
            m.Hp = 0; m.State = MortalState.Dead; _fleeRoute.Remove(m);
            Burst(m.Pos + new Vec3(0, .8f, 0), 0x8a0c18, 10, 3, .6f, .7f);
        }

        // ================= 邪修汲血秒杀凡人 =================
        /// <summary>
        /// 邪修 AI(UpdateEnemies 里每帧调用): 玩家不在 20 米内、汲血可用(同样的法力消耗/冷却/射程)、25 米内有看得见的凡人 → 一定概率对凡人施放汲血。
        /// 对凡人是秒杀: 凡人当场死亡, 被吸取量 = 凡人剩余气血, 回复 = 吸取量 × BloodHeal(与对修士汲血同一比率)。
        /// 对修士优先: 本帧 AI 已对修士汲血, 或自己气血 ≤60% 且有修士目标在汲血距离内(AiBrain 会对修士用), 就不对凡人用。
        /// </summary>
        void AttackNearbyMortal(Actor a, float dt)
        {
            if (!a.Evil || !a.Loadout.Blood || a.Dead || a.Gone) return;
            _mortalAttackT.TryGetValue(a, out float timer); timer -= dt;
            if (timer > 0) { _mortalAttackT[a] = timer; return; }
            _mortalAttackT[a] = .8f + Rng.Next() * 1.6f;
            if (a.BloodT > 0 || a.BloodCd > 0 || a.Stagger > 0 || a.CtlW != null || a.Ling < BloodCost) return;
            var p = Player; if (p != null && !p.Dead && p.Pos.DistanceTo(a.Pos) <= 20) return;
            var tgt = a.Target; if (a.Hp <= a.MaxHp * .6f && tgt != null && !tgt.Dead && !tgt.Gone && a.Chest.DistanceTo(tgt.Chest) <= 30) return;
            if (Rng.Next() > .35f) return;
            Mortal best = null; float bd = 25 * 25;
            foreach (var m in Mortals)
            {
                if (m.State == MortalState.Hide || m.State == MortalState.Dead || m.State == MortalState.Rescued) continue;
                float d = m.Pos.DistanceSq(a.Pos); if (d < bd) { bd = d; best = m; }
            }
            if (best != null) BloodMortal(a, best);
        }

        /// <summary>对凡人汲血(秒杀)。消耗与冷却同 StartBlood。</summary>
        public bool BloodMortal(Actor A, Mortal m)
        {
            if (A == null || m == null || A.Dead || !CanBlood(A) || A.BloodCd > 0 || A.BloodT > 0 || A.Ling < BloodCost) return false;
            if (m.State == MortalState.Dead || m.State == MortalState.Rescued) return false;
            Vec3 mc = m.Pos + new Vec3(0, .9f, 0); if (A.Chest.DistanceTo(mc) > BloodRange) return false;
            A.Ling -= BloodCost; A.BloodCd = BloodCooldown; A.CastT = .5f;
            float got = MathF.Max(0, m.Hp);
            A.Hp = MathF.Min(A.MaxHp, A.Hp + got * BloodHealOf(A));
            A.Yaw = MathUtil.LookYaw(mc.X - A.Pos.X, mc.Z - A.Pos.Z);
            KillMortal(m);
            Text(A.Chest, "汲血", "stun"); Sfx("blink");
            Burst(mc, 0x7a0010, 18, 3.4f, 1.1f, 1.8f); Burst(mc, 0xe63243, 8, 6f, .5f, .8f);
            for (int i = 1; i <= 4; i++) Burst(mc + (A.Chest - mc) * (i / 5f), 0xc4122a, 4, 1.5f, .5f, .7f);
            Burst(A.Chest, 0xa90824, 12, 5, .6f, .9f);
            return true;
        }

        // ================= 建筑倒塌 / 以身合剑撞建筑 =================
        bool InStructFoot(Structure s, Vec3 p, float pad)
        {
            float c = MathF.Cos(s.Yaw), sn = MathF.Sin(s.Yaw), dx = p.X - s.X, dz = p.Z - s.Z;
            return MathF.Abs(dx * c - dz * sn) <= s.W * .5f + pad && MathF.Abs(dx * sn + dz * c) <= s.D * .5f + pad;
        }

        /// <summary>倒塌: 屋里(占地范围内、低于屋顶)的凡人死亡, 修士扣 15% 最大气血; 碰撞变成高 1.2 的瓦砾堆。</summary>
        void CollapseStructure(Structure s)
        {
            float top = BoundOf(s).Top + .5f, bot = float.MaxValue; foreach (var b in s.Boxes) bot = MathF.Min(bot, b.Y0);      // 楼上的墙段塌了砸不到楼下的人
            foreach (var a in Actors)
            {
                if (a.Dead || a.Gone || a.Pos.Y > top || a.Pos.Y + BodyH < bot || !InStructFoot(s, a.Pos, a.HbR)) continue;
                if (a.IsPlayer && T.God) continue;
                a.Hp -= a.MaxHp * .15f; Text(a.Chest, "压伤", "hurt"); if (a.IsPlayer) DoShake(.5f);
                if (a.Hp <= 0) { a.Hp = 0; if (a.IsPlayer) { a.Dead = true; Mode = GameMode.Dead; Events.PlayerDefeated(); } else KillActor(a); }
            }
            foreach (var m in Mortals) if ((m.State == MortalState.Hide || m.State == MortalState.Cower || m.State == MortalState.Flee) && InStructFoot(s, m.Pos, .35f)) KillMortal(m);
            s.SetDestroyedBox();
            Vec3 c = new Vec3(s.X, MathF.Min(4, s.H * .5f), s.Z);
            Burst(c, 0x9a9184, 30, 7, 1.2f, 2.2f); Burst(c, 0x6b625a, 18, 4, 1.6f, 3f); Sfx("shatter");
            var P = Player; if (P != null && P.Pos.DistanceSq(c) < 40 * 40) DoShake(.35f);
            ScareMortals(c, 25);
        }

        /// <summary>以身合剑撞上建筑: 每座建筑每 .5 秒结算一次, 伤害 = 合剑伤害 × 结构系数 × 2。</summary>
        void MergeStructures(Actor A)
        {
            float pad = A.HbR + .35f;
            var s = StructureAt(A.Chest, pad);      // 空间网格
            if (s != null)
            {
                long key = ((long)A.Id << 32) | (uint)s.Id;
                if (_mergeStructT.TryGetValue(key, out float t) && Time - t < .5f) return;
                _mergeStructT[key] = Time;
                DamageStructure(s, T.Sword.Dmg * 2f * A.St.Pow * A.St.SwordK * StructDmgK * StructRealmK(A), A); Events.StructureHit(s, A.Chest, A);
            }
        }
    }
}
