using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 战斗模拟(对应 game.js 里 ACTORS/WEAPONS/MISTS 与全部战斗规则)。纯 C#, 无渲染依赖。
    /// 用法: new Sim(tuning, env, events, rng) → CreateActor(...) → 每帧 Step(realDt)。
    /// 玩家控制: Sim.Player.Input 填输入 + PlayerController 的按键事件; AI: AiBrain 由 Step 自动驱动。
    /// 本类按主题拆成多个 partial 文件: Stats / Durability / Mist / Weapons / Combat / Actions / Ctl / Movement / Player / Flow。
    /// </summary>
    public partial class Sim : IWorldView, IActorActions
    {
        public Tuning T { get; private set; }
        public WorldEnv Env { get; set; }
        public SimEvents Events { get; set; }
        public IRng Rng { get; set; }
        public StoryLines Story1, Story2, Story3;       // 分章节台词与战斗喊话

        public readonly List<Actor> Actors = new List<Actor>();
        public readonly List<Weapon> Weapons = new List<Weapon>();
        public readonly List<Mortal> Mortals = new List<Mortal>();
        public Actor Junior; public int MortalAlive { get { int n = 0; foreach (var m in Mortals) if (m.State == MortalState.Hide || m.State == MortalState.Cower || m.State == MortalState.Flee) n++; return n; } }      // 不分配
        public int MortalRescued => MortalCount(MortalState.Rescued); public int MortalDead => MortalCount(MortalState.Dead);
        int MortalCount(MortalState st) { int n = 0; foreach (var m in Mortals) if (m.State == st) n++; return n; }
        public readonly Mist[] Mists = new Mist[6];
        Mist[] IWorldView.Mists => Mists;
        public int MistN;
        IReadOnlyList<Actor> IWorldView.Actors => Actors;

        // ---- 全局状态 S ----
        public float Time;
        public GameMode Mode = GameMode.Title;
        public float Ready, Freeze, Shake, SlowK = 1, SlowT, EndT, FightT, BarkLast = -99;
        public bool Assist = true;              // 神识开关
        public bool Group, HasFoes, Sandbox, Spar; public int EAlive;
        public string FightKind, SandboxScene = "plaza"; public int EnemyRealm = Tuning.R_JIDI;
        public List<ScriptedBark> Script;
        public Func<string, WorldEnv> EnvFactory;
        /// <summary>全部敌人倒下并过了结算延时(非演武场)时回调; 由 StoryRunner 接管。</summary>
        public Action OnFightWon;

        int _nextId;
        public Actor Player { get { for (int i = 0; i < Actors.Count; i++) if (Actors[i].IsPlayer) return Actors[i]; return null; } }
        public float Now => Time;
        float IWorldView.Time => Time;
        GameMode IWorldView.Mode => Mode;
        public bool AirOnly => Env != null && Env.AirOnly;

        public Sim(Tuning tuning = null, WorldEnv env = null, SimEvents events = null, IRng rng = null)
        {
            T = tuning ?? Tuning.Default(); Env = env ?? new WorldEnv(); Events = events ?? new SimEvents(); Rng = rng ?? new Rng(1);
            for (int i = 0; i < Mists.Length; i++) Mists[i] = new Mist();
        }

        // ---------- 事件短路 ----------
        public void Text(Vec3 pos, string s, string cls) => Events.FloatText(pos, s, cls);
        public void Sfx(string n) => Events.Sfx(n);
        public void Burst(Vec3 pos, int color, int n, float speed, float life, float size) => Events.Burst(pos, color, n, speed, life, size);
        public void Hitstop(float t) { Freeze = MathF.Max(Freeze, t); Events.Hitstop(t); }
        public void DoShake(float v) { Shake = MathF.Max(Shake, v); Events.Shake(v); }

        // ---------- 角色/法宝创建 ----------
        public Actor CreateActor(ActorSpec s)
        {
            var A = new Actor
            {
                Id = _nextId++, IsPlayer = s.IsPlayer, Team = s.Team, Name = s.Name, Kind = s.Kind, Realm = s.Realm, Stage = s.Stage,
                Gongfa = new List<GongfaLv>(s.Gongfa), Loadout = s.Loadout.Clone(), Ai = s.Ai?.Clone() ?? (s.IsPlayer ? null : new AiState()), Evil = s.Evil, HbR = s.HbR, Tag = s.Look,
                Input = s.IsPlayer ? new PlayerInput() : null,
            };
            var L = A.Loadout; int n = 0;
            // 防御法宝位上限: 至多 SLOTS.defense 件(按 随身剑/玉盾/黑煞 顺序保留)
            if (L.Guard && ++n > T.SLOTS.Defense) L.Guard = false;
            if (L.Jade && ++n > T.SLOTS.Defense) L.Jade = false;
            if (L.Qi && ++n > T.SLOTS.Defense) L.Qi = false;
            // 攻击法宝位 / 神通位上限
            if (L.Orb + L.Swords > T.SLOTS.Sword) L.Orb = Math.Max(0, T.SLOTS.Sword - L.Swords);
            n = 0;
            if (L.Wave && ++n > T.SLOTS.Spell) L.Wave = false;
            if (L.Mist && ++n > T.SLOTS.Spell) L.Mist = false;
            if (L.Pofog > 0 && ++n > T.SLOTS.Spell) L.Pofog = 0;
            if (L.Palm && ++n > T.SLOTS.Spell) L.Palm = false;
            CalcStats(A); A.Hp = A.MaxHp; A.Ling = A.MaxLing;
            for (int i = 0; i < Math.Min(T.SLOTS.Sword, L.Swords); i++) A.Swords.Add(NewWeapon(A, WeaponKind.Sword, i, WStyle.None));
            if (L.Wave) for (int i = 0; i < 2; i++) A.Waves.Add(NewWeapon(A, WeaponKind.Wave, i, WStyle.None));
            EnsurePools(A);
            A.Def = new DefSet
            {
                Shield = new DefObj { Name = "随身剑", Hl = 1.15f, R = .5f },
                Jade = new DefObj { Name = "玉盾" },
                Qi = new DefObj { Name = "黑煞真气", R = T.QiShield.R },
            };
            A.Def.Shield.Name = Sects.GuardName(A);      // 随身剑青云独有, 其他门派是法力团
            A.Pos = new Vec3(s.X, s.Y, s.Z);
            if (s.Fly && T.REALMS[A.Realm].Fly) { A.Fly = true; A.OnGround = false; }
            Actors.Add(A);
            UpdateBoxes(A);
            return A;
        }

        /// <summary>按 loadout 补齐控水珠 / 破雾 / 破雾掌的武器池(只增不减)。</summary>
        public void EnsurePools(Actor A)
        {
            var L = A.Loadout;
            for (int i = A.Orbs.Count; i < L.Orb; i++) A.Orbs.Add(NewWeapon(A, WeaponKind.Sword, i, WStyle.Orb));
            for (int i = A.Beams.Count; i < (L.Pofog > 0 || L.Nianhua ? 2 : 0); i++) A.Beams.Add(NewWeapon(A, WeaponKind.Sword, i, WStyle.Beam));
            if (L.Palm && A.Palms.Count == 0) A.Palms.Add(NewWeapon(A, WeaponKind.Wave, 0, WStyle.Palm));
            XindengPools(A);      // 心灯庙: 飞剑 → 金刚杵(只留一件), 破雾 → 拈花指(Sim.Xindeng.cs)
        }

        Weapon NewWeapon(Actor owner, WeaponKind kind, int i, WStyle style)
        {
            var w = new Weapon
            {
                Owner = owner, Team = owner.Team, Kind = kind, I = i, State = kind == WeaponKind.Wave ? WState.Idle : WState.Orbit,
                Hl = kind == WeaponKind.Wave ? 1.35f : .4f, R = kind == WeaponKind.Wave ? 1.3f : .5f,      // 判定半径加大: 飞剑/剑气更好命中
                MaxDur = kind == WeaponKind.Wave ? float.PositiveInfinity : 75, Dur = 75, Name = kind == WeaponKind.Wave ? "剑气" : "飞剑",
            };
            if (style == WStyle.Palm) { w.Style = WStyle.Palm; w.Hl = T.Palm.Hl; w.R = T.Palm.R; w.Name = "五行掌诀"; }
            else if (kind == WeaponKind.Sword && style != WStyle.None)
            {
                w.Style = style; var F = style == WStyle.Beam ? T.Pofog : T.Orb; w.Hl = F.Hl; w.R = F.R; w.Name = F.Name;
            }
            Weapons.Add(w);
            return w;
        }

        public void RemoveActor(Actor A)
        {
            Weapons.RemoveAll(w => w.Owner == A); Actors.Remove(A);
            if (Player != null && Player.Lock == A) Player.Lock = null;
        }

        /// <summary>清掉除玩家外的所有角色(removeEnemies)</summary>
        public void RemoveEnemies()
        {
            for (int i = Actors.Count - 1; i >= 0; i--) { if (Actors[i].IsPlayer) continue; var dead = Actors[i]; Weapons.RemoveAll(w => w.Owner == dead); Actors.RemoveAt(i); }
            Group = false; HasFoes = false; EAlive = 0; ClearMists();
            var P = Player; if (P != null) { P.InMist = null; P.Dis = false; }
        }

        /// <summary>战后/对白时整体隐去(武器收为闲置)</summary>
        public void GoneActor(Actor A)
        {
            A.Gone = true; A.ShieldUp = false; A.SlashT = 0;
            foreach (var w in Weapons) if (w.Owner == A) w.State = WState.Idle;
        }

        public void UpdateBoxes(Actor A)
        {
            A.HbA = new Vec3(A.Pos.X, A.Pos.Y + .12f, A.Pos.Z); A.HbB = new Vec3(A.Pos.X, A.Pos.Y + 1.65f, A.Pos.Z); A.Chest = new Vec3(A.Pos.X, A.Pos.Y + 1.15f, A.Pos.Z);
        }

        // ---------- 主循环 ----------
        /// <summary>推进一帧(real 为真实秒数, 内部已按 0.05 以内由调用方夹紧)。</summary>
        public void Step(float real)
        {
            var P = Player;
            bool fighting = Mode == GameMode.Fight && Ready <= 0;
            if (Freeze > 0) Freeze -= real;
            else
            {
                if (SlowT > 0) { SlowT -= real; if (SlowT <= 0) SlowK = 1; }
                float dt = real * SlowK; Time += dt;
                if (Mode == GameMode.Fight && Ready > 0) Ready -= dt;
                UpdateMists(dt);
                UpdateTownPeople(dt);
                for (int i = 0; i < Actors.Count; i++) if (Actors[i].IsPlayer) UpdatePlayer(Actors[i], dt);
                UpdateEnemies(dt);
                UpdateFulu(dt);           // 符箓两派: 兵马清场 / 坛与契 / 落雷与勾魂符(Sim.Fulu.cs)
                UpdateFormation(dt);      // 血池大阵 / 元婴计时(Sim.Formation.cs)
                UpdateHunt(dt);           // 第四章撼山兕: 兽脑 / 掷石 / 困兽旗 / 兽身碰撞(Sim.Hunt.cs)
                UpdateTower(dt);          // 试剑塔: 计时 / 援兵 / 护法 / 塔主换相 / 胜负(Sim.Tower.cs)
                UpdateEvil5(dt);          // 邪道第五章皇城: 阵眼 / 器械 / 援兵 / 守破口 / 胜负(Sim.Evil5.cs)
                UpdateRescue(dt);         // 正道第五章 锁龙涧: 阵眼 / 阵震 / 分队 / 计时(Sim.Rescue.cs)
                UpdateGuanxing(dt);       // 正道第六章 观星楼: 进程 / 楼层唤醒 / 埋伏 / 箭矢 / 血星 / 胜负(Sim.Guanxing.cs)
                UpdateTemple(dt);         // 邪道第二章 灵光寺: 护寺阵 / 金光震 / 五分钟元婴驰援 / 逃离(Sim.EvilTemple.cs)
                UpdateBodies(dt);         // 人物身体互挡: 队友软推、敌我硬挡(Sim.Bodies.cs)
                UpdateWeapons(dt, fighting);
                if (P != null) { if (fighting) ComputeThreats(P); else P.NThr = 0; }
                if (Mode == GameMode.Fight && HasFoes && EAlive == 0 && P != null && !P.Dead)
                {
                    EndT -= real;
                    if (EndT <= 0)
                    {
                        if (Spar) EndSpar(true);
                        else if (Sandbox) StartFight(FightKind ?? "puppet", true);
                        else { bool juniorLost = Junior != null && Junior.Gone && !Junior.Dead; foreach (var X in Actors) if (!X.IsPlayer) GoneActor(X); if (juniorLost) Events.Bark("心声","沈砚呢？……"); Mode = GameMode.Wait; OnFightWon?.Invoke(); }
                    }
                }
                if (Mode == GameMode.Fight && Ready <= 0) { FightT += dt; RunScript(); }
            }
            if (P != null) UpdatePlayerVisual(real);
            Shake = MathF.Max(0, Shake - real * 2.2f);
        }

        // 凡人/师弟/倒塌等废城逻辑: 见 Sim.Town.cs(UpdateTownPeople / AttackNearbyMortal)

        /// <summary>连续推进 seconds 秒(固定步长), 测试/离线模拟用。</summary>
        public void Run(float seconds, float step = 1f / 60f)
        {
            for (float t = 0; t < seconds - 1e-6f; t += step) Step(step);
        }

        void UpdateEnemies(float dt)
        {
            int eA = 0;
            for (int i = 0; i < Actors.Count; i++)
            {
                var A = Actors[i];
                if (A.IsPlayer || A.Gone) continue;
                UpdateActorCommon(A, dt);
                bool active = Ready <= 0 && Mode == GameMode.Fight && !A.Dead;
                if (active && JuniorEscorting(A)) StepJuniorEscort(A, dt);      // 沈砚护送凡人出城(Sim.Town.cs), 不交给 AI
                else if (active && FuluDrive(A, dt)) { }      // 符箓兵马(Sim.Fulu.cs), 不交给 AI
                else if (active && SiegeDrive(A, dt)) { }      // 邪道第五章皇城: 远处 AI 降频思考 + 攻守走位(Sim.Evil5.cs)
                else if (active && HuntBeastPart(A)) { }      // 撼山兕兽身/玄甲由 UpdateHunt 驱动(Sim.Hunt.cs)
                else if (active && GxDrive(A, dt)) { }        // 第六章凡人兵(决策在 UpdateGuanxing 的 MortalStep)与魔道修士跨层(Sim.Guanxing.cs)
                else if (active && RescueStatic(A)) { }       // 第五章阵眼: 不走 AI(Sim.Rescue.cs)
                else if (active)
                {
                    var f = AiBrain.Think(A, dt, this, this);
                    if (JuniorFollowing(A)) JuniorFollow(A, dt);      // 沈砚回城后跟着师兄打(Sim.Town.cs)
                    FormationSteer(A);     // 守阵邪修固守血池大阵(Sim.Formation.cs)
                    LampGuardSteer(A);     // 邪道第二章: 墨寒冲心灯 → 正道挡在灯前阻截(Sim.Evil.cs)
                    HuntSteer(A, dt);      // 第四章: 盟友闪避前摇 / 插困兽旗 / 占位打甲(Sim.Hunt.cs)
                    SiegeSteer(A, dt);     // 邪道第五章皇城: 攻方赶往目标并出手 / 守方守岗(Sim.Evil5.cs)
                    RescueSteer(A, dt);    // 第五章: 修士赶往本队阵眼 / 守卫拴在阵眼附近(Sim.Rescue.cs)
                    FuluSteer(A);          // 龙虎坛: 立了坛不远离(Sim.Fulu.cs)
                    AiUnstick(A, dt);       // 顶墙原地踏步 → 网格寻路绕行(Sim.Unstick.cs)
                    if(FightKind=="town_blood_pit"&&Env.Destructible&&A.Evil) AttackNearbyMortal(A,dt);
                    MoveActor(A, A.Mv, A.WantDash, dt);
                }
                else if (A.Dead)
                {
                    A.Hspeed *= .9f;
                    if (A.Fly) { A.Fly = false; A.OnGround = false; }
                    if (!A.OnGround)
                    {
                        A.Vy -= 22 * dt; float g = GroundAt(A.Pos.X, A.Pos.Y, A.Pos.Z); A.Pos.Y = MathF.Max(g, A.Pos.Y + A.Vy * dt);      // 尸体落到楼板/瓦砾上
                        if (A.Pos.Y <= g + .01f) { A.OnGround = true; A.Vy = 0; }
                    }
                }
                if (A.Team == Team.Enemy && !A.Dead && !A.Phantom) eA++;      // 羽灯鸟妖不计入胜负
                // 防御法宝几何(原 updateGuardVisual): 朝向取目标 / 来剑方向
                var fwd = new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw));
                if (!A.Dead)
                {
                    var to = A.Target;
                    Vec3 aim = new Vec3(to != null ? to.Chest.X - A.Chest.X : fwd.X, to != null ? to.Chest.Y - A.Chest.Y : 0, to != null ? to.Chest.Z - A.Chest.Z : fwd.Z).Normalized();
                    if (A.ShieldUp && A.GuardAim.HasValue && A.DefKind != DefKind.Qi)
                    {
                        aim = A.GuardAim.Value; var gw = new Vec3(aim.X, 0, aim.Z);
                        if (gw.LengthSq < .01f) gw = fwd; gw = gw.Normalized();
                        UpdateGuardGeometry(A, dt, aim, gw);
                    }
                    else UpdateGuardGeometry(A, dt, aim, fwd);
                }
                if (A.ShieldUp && A.Dead) A.ShieldUp = false;
            }
            EAlive = eA;
        }

        // ---------- 查询 ----------
        public Actor NearestOpp(Team team, Vec3 from)
        {
            Actor best = null; float bd = 1e9f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Dead || B.Gone || B.Team == team) continue;
                float d = B.Chest.DistanceSq(from); if (d < bd) { bd = d; best = B; }
            }
            return best;
        }
        public Actor NearestFoe(Actor A, Vec3 from) => NearestOpp(A.Team, from);

        public Actor FindByKind(string kind) { foreach (var a in Actors) if (a.Kind == kind) return a; return null; }
        public int Count(Team t, bool aliveOnly = true) { int n = 0; foreach (var a in Actors) if (a.Team == t && (!aliveOnly || !a.Dead)) n++; return n; }
    }

    /// <summary>群战开场喊话脚本项(按 FightT 触发)</summary>
    public class ScriptedBark { public float T; public string Who, Text; public bool Done; }
}

