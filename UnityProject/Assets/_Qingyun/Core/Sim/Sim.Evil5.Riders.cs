using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道第五章「皇城」· 骑妖禽的凡人(用户要求加的攻城队, 不是为凑胜率加减人; 修士编成不动)。
    // 坐骑 = 筑基初期的血羽鸦(与邪道第一章伏在墨寒身旁的那只同一份 ActorSpec: Realm 筑基 / Stage 0 / 法珠 4 / HbR .72, 无任何倍率);
    // 骑手 = 凡人弓手(与观星楼弓手同一兵种: Realm 0 / 无法宝 / 气血 ×GxTune.ArcherHpK / 箭伤 GxTune.ArrowDmg / 射程 / 冷却 / 箭速 / 散布)。
    // 坐骑与骑手都是普通 Actor(Team.Player), 能被剑、箭、弩、炮正常打中; 位置由这里按"鸟的飞行状态"直接写(UpdateEnemies 之后), AiBrain 不让它们出手。
    // 死亡: 骑手中任何一下(掉血) → 落鞍坠下, 着地即死; 骑手被当场打死 → 尸体坠下; 鸟先死 → 骑手随之坠落摔死;
    //       骑手没了 → 鸟受惊不再听指挥, 拉高往南飞离战场(出了外城南缘就不在场), 不再参战。
    // 皇城大阵在时只打罩外的守方凡人(没有就在罩外盘旋待命); 大阵破后才去墙头: 俯冲啄击墙头守军(近身吐法珠)、骑手放箭、向墙头器械投火罐(器械着火持续掉耐久)。
    // 被修士盯上(有正道修士以它为目标且很近, 或有剑/法珠朝它飞来)就拉高侧闪; 目标附近有结丹修士就不去俯冲。

    /// <summary>骑队调参(静态字段, 离线可改)。</summary>
    public static class E5R
    {
        public const string LeadKind = "e5_rider_lead", LeadName = "驭禽队正", RiderKind = "e5_rider", BirdKind = "blood_bird", BirdName = "血羽鸦", RiderName = "驭禽手";
        /// <summary>骑数(三小队: 西 / 中 / 东)。</summary>
        public static int N = 10;
        /// <summary>升空时刻(开战后秒数) / 小队之间间隔。</summary>
        public static float LAUNCH_T = 6f, LAUNCH_GAP = 2.5f;
        /// <summary>飞行速度(× 坐骑速度系数 St.Spd): 巡航 / 俯冲 / 拉起; 巡航高度; 盘旋半径。</summary>
        public static float CRUISE_V = 12f, DIVE_V = 20f, CLIMB_V = 14f, CRUISE_Y = 30f, CIRCLE_R = 14f;
        /// <summary>俯冲: 出手距离 / 两次俯冲最短间隔 / 拉起时长。</summary>
        public static float PECK_R = 3.2f, DIVE_CD = 5f, PULL_T = 2.2f;
        /// <summary>每名骑手携带的火罐数 / 投掷水平距离上限 / 火罐重力 / 着火时长(每罐) / 着火上限 / 每秒烧掉的耐久。</summary>
        public static int POTS = 2;
        public static float POT_RANGE = 26f, POT_G = 14f, BURN_T = 14f, BURN_MAX = 24f, BURN_DPS = 18f;
        /// <summary>规避: 盯上它的修士距离 / 来剑距离 / 规避时长。</summary>
        public static float THREAT_R = 30f, WEAPON_R = 14f, EVADE_T = 1.6f;
        /// <summary>目标附近有结丹(及以上)修士的半径: 不去俯冲。</summary>
        public static float JD_AVOID_R = 10f;
        /// <summary>盘旋点: 大阵在时的 z / 大阵破后离南墙的距离(都在墙头弓手射程外); 接近目标超过此秒数还没俯冲就放弃换目标。</summary>
        public static float HOLD_Z0 = 78f, HOLD_DZ = 62f, APPROACH_T = 6f;
        /// <summary>骑手(脚底原点)在鸟原点之上的高度: 骑手的受击胶囊在鸟背以上, 与鸟的只略有重叠。</summary>
        public const float SEAT_Y = 1.0f;
        /// <summary>队正(修士)立在鸟背上: 脚底在鸟原点之上的高度。</summary>
        public const float LEAD_SEAT_Y = 1.9f;
    }

    public sealed class E5Rider
    {
        /// <summary>0 地面待命 / 1 升空 / 2 盘旋 / 3 接近 / 4 俯冲 / 5 拉起 / 6 规避 / 7 惊飞(骑手没了) / 8 鸟已死。</summary>
        public int Mode;
        public Actor Bird, Man; public int Squad, Slot, Pots;
        public Vec3 Pos, Vel, EvadeDir; public float ModeT, ShootCd, DiveCd, ThreatT, LastManHp;
        public Actor Tgt; public SiegeMachine MTgt;
        /// <summary>骑手: 0 在鞍上 / 1 落鞍坠落中 / 2 死了。</summary>
        public int ManState; public Vec3 FallPos, FallVel;
        /// <summary>带队的筑基修士(十人队一个筑基): 他也骑一只血羽鸦, 自己出剑(AiBrain); 挨打不落鞍, 鸟死了就自己御空接着打(ManState 3 = 已离鞍, 归入攻城军走位)。</summary>
        public bool Lead;
        /// <summary>表现层用: 最近一次放箭 / 投罐 / 落鞍的时刻(Sim.Time)。</summary>
        public float ShotT = -99, ThrowT = -99, UnseatT = -99;
        public bool Diving => Mode == 4;
    }

    public sealed class E5Arrow { public bool On; public Vec3 Pos, Prev, Vel; public float Age; public Actor Src; }
    public sealed class E5Pot { public bool On; public Vec3 Pos, Prev, Vel; public float Age; public Actor Src; public SiegeMachine M; }

    public sealed class E5RiderState
    {
        public readonly List<E5Rider> Riders = new List<E5Rider>();
        public readonly E5Arrow[] Arrows = new E5Arrow[48];
        public readonly E5Pot[] Pots = new E5Pot[16];
        /// <summary>器械着火剩余秒数(表现层画火)。</summary>
        public readonly Dictionary<SiegeMachine, float> Burn = new Dictionary<SiegeMachine, float>();
        public readonly Dictionary<SiegeMachine, Actor> BurnBy = new Dictionary<SiegeMachine, Actor>();
        public bool Launched; public int PotsThrown, PotsHit, Unseated, Fled, Pecks, ArrowHits, ArrowKills; public float BurnDealt;
        public E5RiderState() { for (int i = 0; i < Arrows.Length; i++) Arrows[i] = new E5Arrow(); for (int i = 0; i < Pots.Length; i++) Pots[i] = new E5Pot(); }
        public int Flying { get { int n = 0; foreach (var r in Riders) if (r.Mode >= 1 && r.Mode <= 6) n++; return n; } }
    }

    public partial class Sim
    {
        public E5RiderState E5Riders;
        static readonly float[] E5SquadX = { -36f, 0f, 36f };

        // ================= 开局 =================
        void Evil5RidersStart()
        {
            var R = E5Riders = new E5RiderState();
            var sp = CityPlan.ArmySpawn;
            for (int i = 0; i < E5R.N; i++)
            {
                int sq = i % 3, slot = i / 3;
                float x = sp.X + E5SquadX[sq] * .6f + (slot - 1.5f) * 3.2f, z = sp.Z + 26 + slot * 2.5f, gy = FloorAt(x, z);
                // 坐骑: 与邪道第一章那只筑基初期血羽鸦同一份规格
                // 骑手先建: 同一支箭同时擦到鞍上的人和鸟时, 先算中人(器械 / 弓箭按 Actors 顺序取第一个)
                var ms = new ActorSpec { Kind = E5R.RiderKind, Name = E5R.RiderName, Team = Team.Player, Realm = 0, Stage = 0, HbR = .42f, Look = "e5_rider", X = x, Y = gy + 2.2f, Z = z,
                    Loadout = new Loadout { Swords = 0, Guard = false, Jade = false, Blink = false, Wave = false, Mist = false, Palm = false, Pofog = 0 },
                    Ai = new AiState { Skill = .5f, Sense = false, CanFly = false } };
                var M = CreateActor(ms); M.MaxQi = 0; M.Qi = 0; StoryScaleHp(M, GxTune.ArcherHpK);
                var bs = new ActorSpec { Kind = E5R.BirdKind, Name = E5R.BirdName, Team = Team.Player, Realm = Tuning.R_JIDI, Stage = 0, Evil = true, Fly = true, Look = "blood_crow", HbR = .72f, X = x, Y = gy + 1.2f, Z = z,
                    Loadout = new Loadout { Swords = 0, Orb = 4, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false, Pofog = 0 },
                    Ai = new AiState { Skill = .8f, Sense = true, CanFly = true, WantFly = true, Want = 10, AtkMin = 2.2f, AtkMax = 3.8f, Aggr = 1f, WaveP = 0, BeamP = 0, PalmP = 0, DefP = .35f } };
                var B = SpawnUnit(bs); EnsurePools(B); ApplyRealm(B); ResetActor(B);
                var r = new E5Rider { Bird = B, Man = M, Squad = sq, Slot = slot, Pots = E5R.POTS, Pos = new Vec3(x, gy + 1.2f, z), LastManHp = M.Hp, ShootCd = Rng.Range(.5f, 2f) };
                R.Riders.Add(r); E5Place(r, 0);
            }
            if (E5R.N > 0) Evil5RiderLeadSpawn(R, sp);
        }

        /// <summary>
        /// 队正: 军制「十人队一个筑基」, 骑队按一个十人队算, 由一名雾都筑基弟子带队。他是普通修士(雾都功法, 境界白板, 小境界与攻城军筑基同样随机),
        /// 也骑一只血羽鸦(同一份坐骑规格), 位置跟中队走, 出手交给他自己的 AiBrain(飞剑 / 破雾)。不算进修士攻城军的溃散线(E.Attackers), 与骑手一样是另加的一队。
        /// </summary>
        void Evil5RiderLeadSpawn(E5RiderState R, Vec3 sp)
        {
            float x = sp.X + 4f, z = sp.Z + 24f, gy = FloorAt(x, z);
            var L = SpawnSiege(true, E5R.LeadKind, E5R.LeadName, "wudu", Tuning.R_JIDI, 1 + Rng.Int(3), E5.ATK_SKILL, x, z + 1, "xueying");
            Evil5.Attackers.Remove(L); L.SiegeRole = 0;
            var bs = new ActorSpec { Kind = E5R.BirdKind, Name = E5R.BirdName, Team = Team.Player, Realm = Tuning.R_JIDI, Stage = 0, Evil = true, Fly = true, Look = "blood_crow", HbR = .72f, X = x, Y = gy + 1.2f, Z = z,
                Loadout = new Loadout { Swords = 0, Orb = 4, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false, Pofog = 0 },
                Ai = new AiState { Skill = .8f, Sense = true, CanFly = true, WantFly = true, Want = 10, AtkMin = 2.2f, AtkMax = 3.8f, Aggr = 1f, WaveP = 0, BeamP = 0, PalmP = 0, DefP = .35f } };
            var B = SpawnUnit(bs); EnsurePools(B); ApplyRealm(B); ResetActor(B);
            var r = new E5Rider { Bird = B, Man = L, Squad = 1, Slot = 3, Pots = 0, Lead = true, Pos = new Vec3(x, gy + 1.2f, z), LastManHp = L.Hp };
            R.Riders.Add(r); E5Place(r, 0);
        }

        // ================= 每帧(UpdateEvil5 末尾) =================
        void Evil5RidersTick(float dt)
        {
            var R = E5Riders; if (R == null || !Evil5On) return;
            var E = Evil5;
            E5ArrowsTick(dt); E5PotsTick(dt); E5BurnTick(dt);
            for (int i = 0; i < R.Riders.Count; i++)
            {
                var r = R.Riders[i];
                if (r.Mode == 0 && !r.Bird.Dead && r.ManState == 0 && FightT >= E5R.LAUNCH_T + r.Squad * E5R.LAUNCH_GAP) { r.Mode = 1; r.ModeT = 0; if (!R.Launched) { R.Launched = true; E5Say("riders", false); } }
                E5RiderTick(r, dt);
            }
        }

        void E5RiderTick(E5Rider r, float dt)
        {
            var B = r.Bird; var M = r.Man; var E = Evil5;
            r.ModeT += dt; if (r.DiveCd > 0) r.DiveCd -= dt; if (r.ShootCd > 0) r.ShootCd -= dt;
            if (B.Gone) return;
            // —— 骑手状态 ——
            if (r.Lead && r.ManState == 0 && !M.Dead && B.Dead) { r.ManState = 3; M.Fly = true; M.OnGround = false; M.SiegeRole = 1; M.SiegePost = 1; }      // 坐骑死了: 队正自己御空, 跟大军走
            if (r.ManState == 0)
            {
                if (M.Dead) { r.ManState = 2; r.UnseatT = Time; E5Riders.Unseated++; M.Fly = false; M.OnGround = false; }      // 当场打死: 尸体由死亡分支落地
                else if (!r.Lead && r.Mode != 0 && (M.Hp < r.LastManHp - 1e-3f || B.Dead)) { r.ManState = 1; r.UnseatT = Time; E5Riders.Unseated++; r.FallPos = M.Pos; r.FallVel = r.Vel * .6f; Text(M.Chest, B.Dead ? "坠" : "落鞍", "stun"); }
            }
            if (r.ManState == 1) E5RiderFall(r, dt);
            if (B.Dead) { r.Mode = 8; return; }      // 鸟死: 死亡分支落地
            if (r.ManState != 0 && r.Mode != 7) { r.Mode = 7; r.ModeT = 0; r.Tgt = null; r.MTgt = null; }
            B.SwordCd = MathF.Max(B.SwordCd, 1f);      // 法珠只由这里(俯冲啄击)放, AiBrain 不替它出手
            if (r.Mode == 0) { E5Place(r, dt); return; }

            float spdK = MathF.Max(.5f, B.St.Spd);
            Vec3 goal; float v = E5R.CRUISE_V * spdK; bool freeY = false;
            bool domeOn = E.DomeOn;
            // —— 规避(每 .25 秒查一次) ——
            if (r.Mode != 7 && r.Mode != 1)
            {
                r.ThreatT -= dt;
                if (r.ThreatT <= 0) { r.ThreatT = .25f; if (r.Mode != 6 && (Evil5ShockFlee(r.Pos, 3f, .2f, out var away) || E5Threatened(r, out away))) { r.Mode = 6; r.ModeT = 0; r.EvadeDir = away; r.Vel += away * 6f; } }
            }
            switch (r.Mode)
            {
                case 1:      // 升空: 先直上, 再去本队盘旋点
                    goal = new Vec3(r.Pos.X, E5R.CRUISE_Y + r.Slot * 2f, r.Pos.Z - 6); v = E5R.CLIMB_V * spdK; freeY = true;
                    if (r.Pos.Y > E5R.CRUISE_Y - 4) { r.Mode = 2; r.ModeT = 0; }
                    break;
                case 3:      // 接近: 飞到目标上方偏南
                    {
                        if (!E5TargetOk(r)) { r.Mode = 2; r.ModeT = 0; goto case 2; }
                        var tp = r.Tgt != null ? r.Tgt.Pos : r.MTgt.Muzzle;
                        goal = new Vec3(tp.X, MathF.Max(tp.Y + 14f, E5R.CRUISE_Y - 8), tp.Z + 12f);
                        float hd = FlatDist(r.Pos, goal);
                        if (r.MTgt != null && r.Pots > 0 && FlatDist(r.Pos, r.MTgt.Muzzle) < E5R.POT_RANGE && Time - r.ThrowT > 1.2f) E5ThrowPot(r, r.MTgt);
                        if (r.Tgt != null && hd < 6f && r.DiveCd <= 0 && !E5JdNear(r.Tgt.Pos)) { r.Mode = 4; r.ModeT = 0; }
                        else if (r.MTgt != null && (r.Pots <= 0 || r.ModeT > 8f)) { r.MTgt = null; r.Mode = 2; r.ModeT = 0; }
                        else if (r.Tgt != null && r.ModeT > E5R.APPROACH_T) { r.Tgt = null; r.Mode = 5; r.ModeT = 0; }      // 迟迟下不去(结丹守在旁边 / 追不上): 先拉回
                        break;
                    }
                case 4:      // 俯冲: 冲向目标胸口, 3 米内吐法珠(啄)
                    {
                        if (r.Tgt == null || r.Tgt.Dead || r.Tgt.Gone || r.ModeT > 4f) { r.Mode = 5; r.ModeT = 0; goto case 5; }
                        goal = r.Tgt.Chest + new Vec3(0, 1.2f, 0); v = E5R.DIVE_V * spdK; freeY = true;
                        if (B.Chest.DistanceTo(r.Tgt.Chest) < E5R.PECK_R + 1.5f)
                        {
                            B.SwordCd = 0; B.Stagger = 0; if (FireSword(B, r.Tgt.Chest, r.Tgt, null, false)) E5Riders.Pecks++; B.SwordCd = MathF.Max(B.SwordCd, 1f);
                            r.DiveCd = E5R.DIVE_CD * Rng.Range(.8f, 1.2f); r.Mode = 5; r.ModeT = 0;
                        }
                        break;
                    }
                case 5:      // 拉起: 向南向上
                    goal = new Vec3(r.Pos.X + MathF.Sin(r.Slot * 1.7f) * 8f, E5R.CRUISE_Y, r.Pos.Z + 18f); v = E5R.CLIMB_V * spdK; freeY = true;
                    if (r.ModeT > E5R.PULL_T) { r.Mode = 2; r.ModeT = 0; }
                    break;
                case 6:      // 规避: 拉高, 侧闪
                    {
                        var home = E5Anchor(r.Squad, domeOn) - r.Pos; home.Y = 0; home = home.LengthSq > 1 ? home.Normalized() : Vec3.Zero;
                        goal = r.Pos + r.EvadeDir * 9f + home * 6f + new Vec3(0, 7f, 0); goal.Y = MathF.Min(goal.Y, E5R.CRUISE_Y + 18f); v = E5R.CLIMB_V * spdK * 1.1f; freeY = true;      // 侧闪 + 拉高, 同时往本队盘旋点偏, 不越闪越远
                    }
                    if (r.ModeT > E5R.EVADE_T) { r.Mode = 2; r.ModeT = 0; r.Tgt = null; }
                    break;
                case 7:      // 惊飞: 没了骑手, 往南拉高飞离
                    goal = new Vec3(r.Pos.X, 55f, CityPlan.MaxZ + 40f); v = E5R.CRUISE_V * spdK * 1.2f; freeY = true;
                    if (r.Pos.Z > CityPlan.MaxZ - 4) { GoneActor(B); E5Riders.Fled++; return; }
                    break;
                case 2: default:     // 2 盘旋待命 / 找目标
                    {
                        r.Mode = 2;
                        var c = E5Anchor(r.Squad, domeOn);
                        float a = Time * (E5R.CRUISE_V / E5R.CIRCLE_R) * (r.Squad == 1 ? -1 : 1) + r.Slot * 1.9f;
                        goal = c + new Vec3(MathF.Cos(a) * E5R.CIRCLE_R, r.Slot * 2.5f, MathF.Sin(a) * E5R.CIRCLE_R * .7f);
                        if (r.ModeT > .4f) { r.ModeT = 0; E5PickTarget(r); if (r.Tgt != null || r.MTgt != null) r.Mode = 3; }
                        break;
                    }
            }
            // —— 飞: 平滑转向, 不进大阵, 不出战场, 不钻地 ——
            var d = goal - r.Pos; float dl = d.Length;
            var want = dl > .05f ? d / dl * MathF.Min(v, dl * 2.5f) : Vec3.Zero;
            if (!freeY && r.Mode == 2) want.Y = MathUtil.Clamp(goal.Y - r.Pos.Y, -4, 4);
            float k = 1 - MathF.Exp(-dt * (r.Mode == 4 ? 4f : 2.6f));
            r.Vel += (want - r.Vel) * k;
            var np = r.Pos + r.Vel * dt;
            if (domeOn && CityPlan.InDome(np, 3f)) { np = r.Pos; r.Vel = new Vec3(r.Vel.X * .3f, MathF.Abs(r.Vel.Y) * .3f + 1f, MathF.Abs(r.Vel.Z) * .5f + 2f); if (r.Mode == 3 || r.Mode == 4) { r.Mode = 5; r.ModeT = 0; } }
            if (r.Mode != 7) { np.X = MathUtil.Clamp(np.X, -CityPlan.HalfX + 15, CityPlan.HalfX - 15); np.Z = MathUtil.Clamp(np.Z, CityPlan.MinZ + 15, CityPlan.MaxZ - 15); }
            float floor = MathF.Max(Env.TerrainH(np.X, np.Z), 0) + (r.Mode == 4 ? 1.5f : 4f);
            if (r.Mode != 4 && MathF.Abs(np.X) < CityPlan.InnerHW + 6 && np.Z < CityPlan.InnerS + 8 && np.Z > CityPlan.InnerN - 8) floor = MathF.Max(floor, CityPlan.WallH + 4f);      // 墙头上方不贴墙飞
            if (E.Phase == 2 && r.Mode != 4 && FlatDist(np, CityPlan.Breach) < E5.HOLD_R + 4) floor = MathF.Max(floor, 24f);      // 破口光圈上方: 不计入守圈人数
            if (np.Y < floor) { np.Y = floor; if (r.Vel.Y < 0) r.Vel.Y = 0; }
            r.Pos = np;
            if (r.Vel.X * r.Vel.X + r.Vel.Z * r.Vel.Z > .25f) B.Yaw = MathUtil.AngLerp(B.Yaw, MathUtil.LookYaw(r.Vel.X, r.Vel.Z), 1 - MathF.Exp(-dt * 5));
            // —— 骑手放箭(凡人弓手同一规则) ——
            if (r.ManState == 0 && !r.Lead && r.Mode != 7 && r.ShootCd <= 0) E5RiderShoot(r);
            E5Place(r, dt);
        }

        /// <summary>把鸟(和鞍上的骑手)放到飞行状态的位置; 清掉 MoveActor 这一帧给它们的移动。</summary>
        void E5Place(E5Rider r, float dt)
        {
            var B = r.Bird; var M = r.Man;
            if (!B.Dead && !B.Gone) { B.Pos = r.Pos; B.Vel = r.Vel; B.Vy = 0; B.Kb = Vec3.Zero; B.Fly = r.Mode != 0; B.OnGround = r.Mode == 0; B.Hspeed = MathF.Sqrt(r.Vel.X * r.Vel.X + r.Vel.Z * r.Vel.Z); UpdateBoxes(B); }
            if (r.ManState == 0 && !M.Dead)
            {
                M.Pos = r.Pos + new Vec3(0, r.Lead ? E5R.LEAD_SEAT_Y : E5R.SEAT_Y, 0); M.Vel = r.Vel; M.Vy = 0; M.Kb = Vec3.Zero; M.Yaw = B.Yaw; M.Fly = r.Mode != 0; M.OnGround = r.Mode == 0; M.Hspeed = B.Hspeed; UpdateBoxes(M);
                r.LastManHp = M.Hp;
            }
        }

        /// <summary>落鞍: 自由落体, 着地即死(从高处摔下)。</summary>
        void E5RiderFall(E5Rider r, float dt)
        {
            var M = r.Man;
            if (M.Dead) { r.ManState = 2; return; }
            r.FallVel.Y -= 20f * dt; r.FallVel.X *= MathF.Exp(-dt * .5f); r.FallVel.Z *= MathF.Exp(-dt * .5f);
            var np = r.FallPos + r.FallVel * dt; float g = FloorAt(np.X, np.Z);
            if (np.Y <= g) { np.Y = g; M.Pos = np; UpdateBoxes(M); M.Invuln = 0; KillActor(M); M.Fly = false; M.OnGround = true; r.ManState = 2; Burst(np + new Vec3(0, .3f, 0), 0x8a7a66, 10, 4, .5f, .7f); return; }
            r.FallPos = np; M.Pos = np; M.Vel = r.FallVel; M.Vy = 0; M.Kb = Vec3.Zero; M.Fly = true; M.OnGround = false; UpdateBoxes(M);
        }

        /// <summary>本队盘旋点: 都在墙头弓手射程(55 米)之外 —— 大阵在时在罩外的外城南, 大阵破后在南墙外 HOLD_DZ 米; 出击时才飞进射程, 打完拉回来。</summary>
        static Vec3 E5Anchor(int squad, bool domeOn) => domeOn ? new Vec3(E5SquadX[squad] * 1.6f, E5R.CRUISE_Y, E5R.HOLD_Z0) : new Vec3(E5SquadX[squad], E5R.CRUISE_Y + 4f, CityPlan.InnerS + E5R.HOLD_DZ);

        bool E5TargetOk(E5Rider r)
        {
            if (r.Tgt != null) { var t = r.Tgt; if (t.Dead || t.Gone) return false; if (Evil5.DomeOn && CityPlan.InDome(t.Pos, 2f)) return false; return true; }
            if (r.MTgt != null) return r.MTgt.Alive && !Evil5.DomeOn;
            return false;
        }

        /// <summary>
        /// 选目标: 墙头附近(南墙内外 30 米带)的守方凡人(Realm 0)优先本队那一段; 大阵在时只选罩外的。
        /// 带着火罐、大阵已破时先挑本队那一段还没着火的墙头器械。没有就继续盘旋。
        /// </summary>
        void E5PickTarget(E5Rider r)
        {
            var E = Evil5; r.Tgt = null; r.MTgt = null;
            float cx = E5SquadX[r.Squad];
            if (!E.DomeOn && r.Pots > 0 && r.ManState == 0)
            {
                float bd = 1e9f;
                foreach (var m in E.Machines)
                {
                    if (!m.Alive) continue; float bt; E5Riders.Burn.TryGetValue(m, out bt); if (bt > 6f) continue;
                    float d = MathF.Abs(m.Muzzle.X - cx) + (m.Muzzle.Z < CityPlan.InnerS - 6 ? 40 : 0) + Rng.Next() * 8;
                    if (d < bd) { bd = d; r.MTgt = m; }
                }
                if (r.MTgt != null && bd < 60) return;
                r.MTgt = null;
            }
            float best = 1e9f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i]; if (a.Team != Team.Enemy || a.Realm != 0 || a.Dead || a.Gone || a.Phantom) continue;
                if (MathF.Abs(a.Pos.X) > CityPlan.InnerHW + 14 || a.Pos.Z < CityPlan.InnerS - 16 || a.Pos.Z > CityPlan.InnerS + 34) continue;
                if (E.DomeOn && CityPlan.InDome(a.Pos, 2f)) continue;
                if (E.Phase == 2 && FlatDist(a.Pos, CityPlan.Breach) < E5.HOLD_R + 6) continue;      // 破口里的混战交给修士
                float s = MathF.Abs(a.Pos.X - cx) + r.Pos.DistanceTo(a.Pos) * .3f + (a.Pos.Y > CityPlan.WallH - 2 ? 0 : 15) + Rng.Next() * 6;
                if (s < best) { best = s; r.Tgt = a; }
            }
        }

        /// <summary>目标附近有正道结丹(及以上)修士: 不去俯冲。</summary>
        bool E5JdNear(Vec3 p)
        {
            float r2 = E5R.JD_AVOID_R * E5R.JD_AVOID_R;
            for (int i = 0; i < Actors.Count; i++) { var a = Actors[i]; if (a.Team == Team.Enemy && a.Realm >= 2 && !a.Dead && !a.Gone && a.Pos.DistanceSq(p) < r2) return true; }
            return false;
        }

        /// <summary>被修士盯上(以鸟或骑手为目标、且在 THREAT_R 内), 或有守方的剑 / 法珠在 WEAPON_R 内朝它飞来。away = 侧闪方向(水平)。</summary>
        bool E5Threatened(E5Rider r, out Vec3 away)
        {
            away = Vec3.Zero; var B = r.Bird; var M = r.Man; float t2 = E5R.THREAT_R * E5R.THREAT_R;
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i]; if (a.Team != Team.Enemy || a.Realm < 1 || a.Dead || a.Gone) continue;
                if ((a.Target == B || a.Target == M) && a.Pos.DistanceSq(r.Pos) < t2) { away = E5Side(a.Pos - r.Pos); return true; }
            }
            float w2 = E5R.WEAPON_R * E5R.WEAPON_R;
            for (int i = 0; i < Weapons.Count; i++)
            {
                var w = Weapons[i]; if (w.State != WState.Fly || w.Team != Team.Enemy) continue;
                var d = r.Pos - w.Pos; if (d.LengthSq > w2 || d.Dot(w.Dir) <= 0) continue;
                away = E5Side(w.Dir); return true;
            }
            return false;
        }
        static Vec3 E5Side(Vec3 from) { var s = new Vec3(-from.Z, 0, from.X); return s.LengthSq > 1e-4f ? s.Normalized() : new Vec3(1, 0, 0); }

        // ================= 骑手放箭(观星楼弓手同一套数值) =================
        void E5RiderShoot(E5Rider r)
        {
            var M = r.Man; Actor tgt = null; float bd = GxTune.ArcherRange * GxTune.ArcherRange;
            if (r.Tgt != null && !r.Tgt.Dead && !r.Tgt.Gone && r.Tgt.Pos.DistanceSq(M.Chest) < bd) tgt = r.Tgt;
            else
                for (int i = 0; i < Actors.Count; i++)
                {
                    var a = Actors[i]; if (a.Team != Team.Enemy || a.Realm != 0 || a.Dead || a.Gone || a.Phantom) continue;
                    if (Evil5.DomeOn && CityPlan.InDome(a.Pos, 1f)) continue;
                    float d = a.Chest.DistanceSq(M.Chest); if (d < bd) { bd = d; tgt = a; }
                }
            if (tgt == null) { r.ShootCd = .5f; return; }
            r.ShootCd = GxTune.ArrowCd * GxTune.FireK * Rng.Range(.8f, 1.2f);
            var from = M.Chest + new Vec3(0, .35f, 0); float spd = GxTune.ArrowSpeed;
            float dist = from.DistanceTo(tgt.Chest); var aim = tgt.Chest + tgt.Vel * (dist / spd);
            float sp = GxTune.ArrowSpread * dist / 30f;
            aim += new Vec3(Rng.Range(-sp, sp), Rng.Range(-sp, sp) * .6f, Rng.Range(-sp, sp));
            aim.Y += .5f * 3f * (dist / spd) * (dist / spd);
            foreach (var a in E5Riders.Arrows) if (!a.On) { a.On = true; a.Pos = a.Prev = from; a.Vel = (aim - from).Normalized() * spd; a.Age = 0; a.Src = M; break; }
            r.ShotT = Time; Sfx("swish");
        }

        void E5ArrowsTick(float dt)
        {
            foreach (var s in E5Riders.Arrows)
            {
                if (!s.On) continue;
                s.Age += dt; s.Vel.Y -= 3f * dt; s.Prev = s.Pos; var np = s.Pos + s.Vel * dt;
                if (s.Age > 3.5f || np.Y < -1 || (Evil5.DomeOn && CityPlan.InDome(np))) { s.On = false; continue; }
                float mx = MathF.Min(s.Pos.X, np.X) - 2.5f, Mx = MathF.Max(s.Pos.X, np.X) + 2.5f, mz = MathF.Min(s.Pos.Z, np.Z) - 2.5f, Mz = MathF.Max(s.Pos.Z, np.Z) + 2.5f;
                bool kill = false;
                for (int j = 0; j < Actors.Count && !kill; j++)
                {
                    var B = Actors[j]; if (B.Team != Team.Enemy || B.Dead || B.Gone || B.Phantom) continue;
                    if (B.Pos.X < mx || B.Pos.X > Mx || B.Pos.Z < mz || B.Pos.Z > Mz) continue;
                    if (MathUtil.SegSegDist2(s.Pos, np, B.HbA, B.HbB) >= (B.HbR + .25f) * (B.HbR + .25f)) continue;
                    kill = true;
                    if (B.ShieldUp && s.Src != null && GuardCovers(B, s.Src) && B.Ling > GxTune.ArrowDmg * .5f) { B.Ling -= GxTune.ArrowDmg * .5f; Text(B.Chest, "挡", "clash"); Sfx("ting"); }
                    else if (HurtActor(B, GxTune.ArrowDmg, s.Pos)) { E5Riders.ArrowHits++; if (B.Dead) E5Riders.ArrowKills++; }
                }
                if (!kill && StructureAt(np, .02f) != null) kill = true;
                if (kill) { s.On = false; continue; }
                s.Pos = np;
            }
        }

        // ================= 火罐 =================
        void E5ThrowPot(E5Rider r, SiegeMachine m)
        {
            var from = r.Man.Chest + new Vec3(0, .4f, 0); var to = m.Muzzle;
            var d = to - from; float hd = MathF.Sqrt(d.X * d.X + d.Z * d.Z), tf = MathUtil.Clamp(hd / 16f, .7f, 1.8f), g = E5R.POT_G;
            var v = new Vec3(d.X / tf, (d.Y + .5f * g * tf * tf) / tf, d.Z / tf);
            foreach (var p in E5Riders.Pots) if (!p.On) { p.On = true; p.Pos = p.Prev = from; p.Vel = v; p.Age = 0; p.Src = r.Man; p.M = m; r.Pots--; r.ThrowT = Time; E5Riders.PotsThrown++; Sfx("swish"); return; }
        }

        void E5PotsTick(float dt)
        {
            foreach (var p in E5Riders.Pots)
            {
                if (!p.On) continue;
                p.Age += dt; p.Vel.Y -= E5R.POT_G * dt; p.Prev = p.Pos; p.Pos += p.Vel * dt;
                bool hitM = p.M != null && p.M.Alive && p.M.S.Boxes[0].PointInside(p.Pos, .4f);
                bool ground = p.Pos.Y <= MathF.Max(Env.TerrainH(p.Pos.X, p.Pos.Z), 0) + .1f || (p.M != null && p.Pos.Y < p.M.Muzzle.Y - 1.5f && p.Vel.Y < 0) || p.Age > 4f;
                if (Evil5.DomeOn && CityPlan.InDome(p.Pos)) { p.On = false; Burst(p.Pos, 0xff8a30, 10, 5, .4f, .6f); continue; }
                if (!hitM && !ground) continue;
                p.On = false;
                Burst(p.Pos, 0xff7a20, 26, 7, .7f, 1.1f); Burst(p.Pos, 0x4a3a30, 10, 3, 1f, 1.4f); Sfx("shatter");
                var m = p.M;
                if (m != null && m.Alive && (hitM || p.Pos.DistanceTo(m.Muzzle) < 5f))
                {
                    float bt; E5Riders.Burn.TryGetValue(m, out bt);
                    E5Riders.Burn[m] = MathF.Min(E5R.BURN_MAX, bt + E5R.BURN_T); E5Riders.BurnBy[m] = p.Src; E5Riders.PotsHit++;
                    Text(m.Muzzle, "着火", "stun");
                }
            }
        }

        readonly List<SiegeMachine> _e5BurnKeys = new List<SiegeMachine>();
        float _e5BurnFx;
        void E5BurnTick(float dt)
        {
            var bn = E5Riders.Burn; if (bn.Count == 0) return;
            _e5BurnKeys.Clear(); _e5BurnKeys.AddRange(bn.Keys);
            _e5BurnFx -= dt; bool fx = _e5BurnFx <= 0; if (fx) _e5BurnFx = .3f;
            foreach (var m in _e5BurnKeys)
            {
                float t = bn[m] - dt;
                if (t <= 0 || !m.Alive) { bn.Remove(m); continue; }
                bn[m] = t;
                float dmg = E5R.BURN_DPS * dt; Actor by; E5Riders.BurnBy.TryGetValue(m, out by);
                DamageStructure(m.S, dmg, by); E5Riders.BurnDealt += dmg;
                if (fx) { Burst(m.Muzzle + new Vec3(Rng.Range(-1, 1), .3f, Rng.Range(-1, 1)), 0xff7a20, 5, 3, .7f, 1f); Burst(m.Muzzle + new Vec3(0, 1.5f, 0), 0x3a3430, 3, 2, 1.6f, 1.6f); }
            }
        }

        /// <summary>表现层: 某器械是否着火(剩余秒数)。</summary>
        public float Evil5BurnT(SiegeMachine m) { if (E5Riders == null) return 0; float t; return E5Riders.Burn.TryGetValue(m, out t) ? t : 0; }
    }
}
