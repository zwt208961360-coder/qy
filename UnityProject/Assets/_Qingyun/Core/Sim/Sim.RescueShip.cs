using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 正道第五章「驰援」的飞舟「青鸾号」: 分部件耐久的楼船(部件表 RescueShipPlan) + 舟上四座床弩 + 护舟凡人十人队(一名筑基队正) + 舱底的灵核。
    // 双方战术(设定文档第五节之二):
    //   我方: 修士下船分头破阵; 飞舟迫降在涧心, 四座床弩由凡人操弩手操作(通用凡人逻辑 Sim.Mortal.cs), 望斗瞭望 85 米, 只射射界里、正与同门缠斗的守阵邪修(压制),
    //         弓手沿舷墙放箭, 刀盾长枪守甲板, 队正护队; 操弩手死了就哑火, 最近的船员去补位(艉楼的床弩走艉楼梯上去)。
    //   敌方: 床弩开火射中守阵邪修几次(或开战一段时间)后, 厉枭从各眼抽两名筑基守阵邪修登船 —— 先杀船员(有队正先打队正), 再近身斩拆床弩, 床弩拆光就打舱底的灵核;
    //         一批打光了隔一阵再派。灵核碎 = 炸裂(半径内敌我都挨) + 炸塌上面的甲板 + 床弩改手摇上弦(装填慢)。
    //         破阵(五眼全碎)后不再登船, 船上的登船者也撤下来跟着扑主角与同门; 床弩与船员照旧。
    // 部件毁了的后果: 甲板塌 → 人掉进舱底、架在上面的床弩跟着掉; 船壳段塌 → 压在上面的舷墙 / 艉楼侧壁跟着塌, 地面的人能钻进舱底;
    //   舷墙没了没有掩护; 艉楼塌两面墙 → 艉楼顶落架(顶上的床弩、栏杆一起塌); 两根桅都断 → 望斗没了, 床弩只看得见凡人目力内的敌人。不加护盾、不回血。

    /// <summary>舟上一座床弩: 结构、座位(世界坐标)、操弩手、统计。</summary>
    public sealed class ShipMount
    {
        public int I; public RescueShipPlan.Mount D; public Structure S; public Vec3 Seat; public MortalUnit Op;
        public int Shots; public float LastShotT = -99;
        public bool Alive => S != null && S.State != StructState.Destroyed;
    }

    public sealed class RescueShipState
    {
        /// <summary>迫降姿态(船底中心、船首朝向)。</summary>
        public Vec3 Pos; public float Yaw;
        public readonly List<Structure> Parts = new List<Structure>();
        public readonly Dictionary<string, Structure> ByName = new Dictionary<string, Structure>();
        public readonly List<ShipMount> Mounts = new List<ShipMount>();
        public MortalArmy Army; public Actor Captain, Core; public float CoreHp;
        public readonly List<MortalUnit> Crew = new List<MortalUnit>();
        /// <summary>正在船上的血羽登船者 / 已派批数 / 下一批倒计时。</summary>
        public readonly List<Actor> Boarders = new List<Actor>(); public int BoardWaves; public float BoardCd; public bool BoardActive;
        public bool PowerLost, LookoutLost;
        /// <summary>统计: 床弩射中敌修次数 / 补位次数 / 塌掉的部件数 / 登船者用近身斩砍器械的次数。</summary>
        public int BoltHits, Refills, PartsLost, Wrecks;
        public int MountsAlive { get { int n = 0; foreach (var m in Mounts) if (m.Alive) n++; return n; } }
        public int CrewAlive { get { int n = 0; foreach (var u in Crew) if (!u.A.Dead && !u.A.Gone) n++; return n; } }
        public Vec3 W(Vec3 l) => RescueShipPlan.ToWorld(Pos, Yaw, l);
        public Vec3 L(Vec3 w) => RescueShipPlan.ToLocal(Pos, Yaw, w);
    }

    public partial class Sim
    {
        public const string ShipCoreKind = "rescue_core", ShipCaptKind = "rs_shipcap";
        /// <summary>第五章飞舟(null = 不在本关)。</summary>
        public RescueShipState Ship;
        public bool IsShipCore(Actor a) => a != null && Ship != null && a == Ship.Core;
        bool ShipBoarding(Actor a) => Ship != null && Ship.Boarders.Contains(a);

        // ================= 开战 =================
        void SetupRescueShip()
        {
            var S = Ship = new RescueShipState(); RescueShipPlan.RestPose(out S.Pos, out S.Yaw);
            // 部件复原(不换列表, 外观层按 id 刷新)
            var fresh = RescueShipPlan.World(); var byId = new Dictionary<int, Structure>(); foreach (var f in fresh) byId[f.Id] = f;
            foreach (var s in Env.Structures)
            {
                if (!byId.TryGetValue(s.Id, out var f)) continue;
                bool changed = s.State != f.State || MathF.Abs(s.Hp - f.Hp) > .01f;
                s.Hp = f.Hp; s.MaxHp = f.MaxHp; s.State = f.State; s.Boxes = f.Boxes;
                if (changed) Events.StructureChanged(s);
                S.Parts.Add(s); S.ByName[s.Name] = s;
            }
            _sBound.Clear(); Grid.Rebuild(Env);
            for (int i = 0; i < RescueShipPlan.Mounts.Length; i++)
            {
                var d = RescueShipPlan.Mounts[i]; S.ByName.TryGetValue(d.Name, out var st);
                S.Mounts.Add(new ShipMount { I = i, D = d, S = st, Seat = S.W(RescueShipPlan.Seat(d)) });
            }
            // 灵核: 舱底中段一个不走 AI 的 Actor(同阵眼的做法: 没有护罩、不回血; 敌方 AI 能把它当目标, 飞剑打不进舱就砸在船壳 / 甲板 / 舱门上)
            var cp = S.W(RescueShipPlan.CorePos);
            var none = new Loadout { Swords = 0, Orb = 0, Pofog = 0, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false };
            var core = SpawnUnit(new ActorSpec { Kind = ShipCoreKind, Name = "灵核", Team = Team.Player, Realm = 1, Stage = 0, Look = "rescue_core", HbR = .8f, Loadout = none, X = cp.X, Y = cp.Y, Z = cp.Z, Fly = true,
                Ai = new AiState { Skill = 0, Sense = false, CanFly = false } });
            core.MaxHp = core.Hp = RT.SHIP_CORE_HP; core.MaxQi = core.Qi = 0; core.Sect = ""; S.Core = core; S.CoreHp = core.Hp;
            ShipPinCore(S);
            // 护舟十人队(凡人, 通用凡人逻辑) + 筑基队正
            MortalReset();
            var M = S.Army = new MortalArmy();
            M.Mounted = u => ShipMountOf(u) is ShipMount m && ShipSeated(m, u);
            M.Arc = (u, B) => { var m = ShipMountOf(u); return m == null || ShipInArc(S, m, B.Pos); };
            M.Keep = (u, mv) => ShipKeep(S, u, mv);
            M.Route = (from, to) => ShipRoute(S, from, to);
            M.OnHit = (H, src, kind) => { if (kind == 0 && src != null && H.Team == Team.Enemy && !IsMortalSoldier(H) && ShipMountOf(MortalOf(src)) != null) S.BoltHits++; };
            int slot = 0;
            MortalUnit Crew(GuanxingPlan.Role r, string name, Vec3 local, float yaw)
            {
                var w = S.W(local); var u = MortalSpawn(M, r, true, Team.Player, name, w.X, w.Y, w.Z, S.Yaw + yaw);
                u.Leash = RT.SHIP_CREW_LEASH; u.Group = 0; u.Slot = slot++; S.Crew.Add(u); return u;
            }
            for (int i = 0; i < S.Mounts.Count && i < RT.SHIP_CREW_BALLISTA; i++)
            {
                var m = S.Mounts[i]; var u = Crew(GuanxingPlan.Role.Ballista, "床弩手", RescueShipPlan.Seat(m.D), m.D.Face); m.Op = u; u.S.Mount = i; u.Post = m.Seat; u.PostYaw = S.Yaw + m.D.Face; u.Near = .3f;
            }
            Vec3[] archer = { new Vec3(-4.6f, RescueShipPlan.DeckY, -9f), new Vec3(4.3f, RescueShipPlan.DeckY, 13f), new Vec3(-3.8f, RescueShipPlan.DeckY, 16.5f) };
            for (int i = 0; i < RT.SHIP_CREW_ARCHER; i++) { var p = archer[i % archer.Length]; Crew(GuanxingPlan.Role.Archer, "舟上弓手", p, p.X < 0 ? -MathF.PI / 2 : MathF.PI / 2); }
            Vec3[] shield = { new Vec3(2.5f, RescueShipPlan.DeckY, -5f), new Vec3(-1.5f, RescueShipPlan.DeckY, 9f) };
            for (int i = 0; i < RT.SHIP_CREW_SHIELD; i++) Crew(GuanxingPlan.Role.Shield, "舟上刀盾", shield[i % shield.Length], MathF.PI / 2);
            for (int i = 0; i < RT.SHIP_CREW_SPEAR; i++) Crew(GuanxingPlan.Role.Spear, "舟上长枪", new Vec3(1f - i * 2f, RescueShipPlan.DeckY, -9f), 0);
            // 队正: 青云筑基(座次模板 0: 两把飞剑, 不带剑气 / 破雾, 同第五章同门筑基), 走 AiBrain + 护队(MortalLeadTick)
            var L = Sects.Template("qingyun", 0); L.Swords = Math.Min(L.Swords, 2); L.Wave = false; L.Pofog = 0;
            var cw = S.W(new Vec3(0, RescueShipPlan.DeckY, -3f));
            var cs = new ActorSpec { Kind = ShipCaptKind, Name = "护舟队正", Team = Team.Player, Realm = 1, Stage = RT.SHIP_CAPT_STAGE, Look = "linchuan", HbR = .42f, Loadout = L, X = cw.X, Y = cw.Y, Z = cw.Z, Fly = false,
                Gongfa = Sects.GongfaOf("qingyun", RT.SHIP_CAPT_GF), Ai = MortalCadreAi(RT.SHIP_CAPT_SKILL, L) };
            var cap = SpawnUnit(cs);
            Sects.Apply(cap, "qingyun", RT.SHIP_CAPT_GF); cap.Loadout = cs.Loadout.Clone(); cap.Gongfa = new List<GongfaLv>(cs.Gongfa);
            EnsurePools(cap); ApplyRealm(cap); ResetActor(cap); cap.Fly = false; cap.OnGround = true; cap.Pos = new Vec3(cw.X, GroundAt(cw.X, cw.Y + .3f, cw.Z), cw.Z); cap.Yaw = S.Yaw; UpdateBoxes(cap);
            S.Captain = cap;
            MortalOrganize(M, u => true, new List<Actor> { cap }, null);
            S.BoardCd = RT.BOARD_T;
        }

        // ================= 每帧 =================
        void UpdateRescueShip(RescueState R, float dt)
        {
            var S = Ship; if (S == null) return;
            ShipPinCore(S);
            if (!S.LookoutLost)
            {
                bool mast = false; foreach (var m in RescueShipPlan.Masts) if (S.ByName.TryGetValue(m.Name, out var ms) && ms.State != StructState.Destroyed) mast = true;
                if (!mast) { S.LookoutLost = true; if (Player != null && !Player.Gone && RescueHero == null) Events.Hint("两根桅都断了——望斗没了，床弩只看得见近处的敌人", 3.5f); }
            }
            S.Army.MountedSense = S.LookoutLost ? 0 : RT.SHIP_SENSE_MAST;
            ShipCrewTick(S);
            MortalStep(S.Army, dt);
            foreach (var m in S.Mounts)
            {   // 统计开火; 灵核碎了改手摇上弦(每发多花 SHIP_HAND_CD 秒)
                var u = m.Op; if (u == null || u.A.Dead || u.S.ShotT <= m.LastShotT) continue;
                m.LastShotT = u.S.ShotT; if (!ShipSeated(m, u)) continue;
                m.Shots++; if (S.PowerLost) u.S.Cd += RT.SHIP_HAND_CD;
            }
            if (!R.Collapsed) ShipBoardTick(R, S, dt);      // 破阵后不再分兵登船: 邪修全数扑人(Sim.Rescue.cs RescueRoutOrders)
        }

        /// <summary>灵核钉在舱底; 气血只降不升(不吃任何回血)。</summary>
        void ShipPinCore(RescueShipState S)
        {
            var a = S.Core; if (a == null) return;
            var p = S.W(RescueShipPlan.CorePos);
            a.Pos = p; a.Vel = Vec3.Zero; a.Kb = Vec3.Zero; a.Yaw = S.Yaw; a.HbA = p + new Vec3(0, .2f, 0); a.HbB = p + new Vec3(0, 2f, 0); a.HbR = .8f; a.Chest = p + new Vec3(0, 1.1f, 0);
            if (a.Dead) return;
            if (a.Hp > S.CoreHp) a.Hp = S.CoreHp; else S.CoreHp = a.Hp;
            a.Invuln = 0; a.Qi = 0; a.Fly = true; a.OnGround = false; a.Stagger = 0; a.Bind = 0; a.RootT = 0; a.MoveLockT = 0; a.ShieldUp = false;
        }

        /// <summary>HookIncomingDamage(经 RescueDamage): 灵核自己结算(没有护罩、不吃击退)。碎了 → 炸裂。</summary>
        float ShipCoreDamage(Actor B, float dmg, Vec3 from)
        {
            var S = Ship; if (S == null || B.Dead || !RescueOn || dmg <= 0) return 0;
            B.Hp -= dmg; S.CoreHp = B.Hp;
            Text(from, ((int)MathUtil.JsRound(MathF.Max(1, dmg))).ToString(), "dmg"); Burst(from, 0x7fe0ff, 8, 6, .35f, .5f);
            if (B.Hp <= 0) { B.Hp = 0; KillActor(B); ShipCoreBlast(S); }
            return 0;
        }

        void ShipCoreBlast(RescueShipState S)
        {
            var c = S.Core.Chest; float r = RT.SHIP_CORE_BLAST_R;
            Burst(c, 0x7fe0ff, 90, 16, 1.4f, 1.6f); Burst(c, 0xffffff, 40, 10, .9f, 1f); Sfx("shatter"); DoShake(1f);
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i]; if (a == S.Core || a.Dead || a.Gone || IsRescueEye(a) || a.Chest.DistanceTo(c) > r) continue;
                HurtActor(a, RT.SHIP_CORE_BLAST_DMG, c);
            }
            S.PowerLost = true;
            ShipBreak(S, "灵核舱"); ShipBreak(S, "甲板·左3"); ShipBreak(S, "甲板·右3");
            if (Player != null && !Player.Gone && RescueHero == null) Events.Hint("灵核碎了——飞舟失了动力，床弩只能手摇上弦", 4f);
        }

        void ShipBreak(RescueShipState S, string name)
        {
            if (S.ByName.TryGetValue(name, out var s) && s.State != StructState.Destroyed) DamageStructure(s, s.Hp + 1f, null);
        }

        /// <summary>DamageStructure 钩子: 飞舟部件塌了 → 压在它上面 / 架在它上面的部件跟着塌。</summary>
        void ShipPartFell(Structure st)
        {
            var S = Ship; if (S == null || st.Id < RescueShipPlan.IdBase || st.Id >= RescueShipPlan.IdBase + 1000 || !S.ByName.TryGetValue(st.Name, out var mine) || mine != st) return;
            S.PartsLost++;
            string n = st.Name;
            if (n.StartsWith("船壳·", StringComparison.Ordinal))
            {
                string rest = n.Substring(3);
                if (rest == "艉") ShipBreak(S, "艉楼墙·后");
                else if (rest == "艏") ShipBreak(S, "舷墙·艏");
                else if (rest.Length >= 2) { string sd = rest.Substring(0, 1); int idx = rest[1] - '0'; if (idx == 1) ShipBreak(S, "艉楼墙·" + sd); else ShipBreak(S, "舷墙·" + sd + idx); }
            }
            else if (n.StartsWith("甲板·", StringComparison.Ordinal))
            {
                bool left = n[3] == '左'; int seg = n[4] - '1';
                foreach (var m in S.Mounts)
                {   // 架在这块甲板上的床弩跟着掉
                    if (!m.Alive || m.D.Floor != RescueShipPlan.DeckY) continue;
                    float z = m.D.Z; if (z < RescueShipPlan.StZ[seg] || z > RescueShipPlan.StZ[seg + 1]) continue;
                    if (left ? m.D.X <= .01f : m.D.X >= -.01f) ShipBreak(S, m.D.Name);
                }
            }
            else if (n.StartsWith("艉楼墙", StringComparison.Ordinal))
            {
                int down = 0; foreach (var w in new[] { "艉楼墙·左", "艉楼墙·右", "艉楼墙·后", "艉楼墙·前" }) if (S.ByName.TryGetValue(w, out var ws) && ws.State == StructState.Destroyed) down++;
                if (down >= 2) { ShipBreak(S, "艉楼顶·左"); ShipBreak(S, "艉楼顶·右"); }
            }
            else if (n.StartsWith("艉楼顶", StringComparison.Ordinal))
            {
                ShipBreak(S, "床弩·艉楼"); ShipBreak(S, "艉楼栏·" + n.Substring(4)); ShipBreak(S, "艉楼栏·后");
            }
            else if (n.StartsWith("床弩", StringComparison.Ordinal))
            {
                foreach (var m in S.Mounts) if (m.S == st && m.Op != null) { m.Op.S.Mount = -1; m.Op.Near = 1.2f; m.Op.Post = m.Op.A.Pos; m.Op = null; }
                if (Player != null && !Player.Gone && RescueHero == null) Events.Hint(n + "被拆了　床弩 " + S.MountsAlive + "/" + S.Mounts.Count, 3f);
            }
        }

        // ================= 船员 =================
        ShipMount ShipMountOf(MortalUnit u)
        {
            var S = Ship; if (S == null || u == null) return null;
            foreach (var m in S.Mounts) if (m.Op == u && m.Alive) return m;
            return null;
        }
        /// <summary>操弩手站上弩台(座位 .7 米内、同一高度)才算在操弩。</summary>
        static bool ShipSeated(ShipMount m, MortalUnit u) => m.Alive && m.Op == u && FlatDist(u.A.Pos, m.Seat) < .7f && MathF.Abs(u.A.Pos.Y - m.Seat.Y) < .4f;

        /// <summary>目标在不在这座床弩的射界里(船体局部朝向 ± 射界半角)。</summary>
        public bool ShipInArc(RescueShipState S, ShipMount m, Vec3 target)
        {
            var l = S.L(target); float dx = l.X - m.D.X, dz = l.Z - m.D.Z; if (dx * dx + dz * dz < 1) return true;
            float a = MathF.Atan2(dx, dz) - m.D.Face; while (a > MathF.PI) a -= 2 * MathF.PI; while (a < -MathF.PI) a += 2 * MathF.PI;
            return MathF.Abs(a) <= m.D.Arc;
        }

        /// <summary>补位: 操弩手死了(或掉下弩台), 最近的活着的船员去顶上(先挑同一层面的, 弓手优先); 床弩毁了就散回甲板。</summary>
        void ShipCrewTick(RescueShipState S)
        {
            foreach (var m in S.Mounts)
            {
                if (!m.Alive) continue;
                var op = m.Op;
                if (op != null && (op.A.Dead || op.A.Gone)) { op = m.Op = null; }
                if (op == null)
                {
                    MortalUnit best = null; float bd = 1e9f;
                    foreach (var u in S.Crew)
                    {
                        if (u.A.Dead || u.A.Gone || u.RoutT > 0 || ShipMountOf(u) != null) continue;
                        float d = FlatDist(u.A.Pos, m.Seat) + MathF.Abs(u.A.Pos.Y - m.Seat.Y) * 6f + (u.S.Role == GuanxingPlan.Role.Archer || u.S.Role == GuanxingPlan.Role.Ballista ? 0 : 8f);
                        if (S.L(u.A.Pos).Y < RescueShipPlan.DeckY - 1f) d += 100f;      // 掉进舱底的上不来
                        if (d < bd) { bd = d; best = u; }
                    }
                    if (best == null) continue;
                    m.Op = op = best; S.Refills++; Text(best.A.Chest, "补位", "stun");
                }
                op.Post = m.Seat; op.PostYaw = S.Yaw + m.D.Face; op.Near = .3f; op.Leash = RT.SHIP_CREW_LEASH;
                if (op.S.Role == GuanxingPlan.Role.Ballista) op.S.Mount = m.I;
            }
            foreach (var u in S.Crew)
            {   // 掉进舱底的船员: 就地守着(上不去)
                if (u.A.Dead || u.A.Gone) continue;
                if (S.L(u.A.Pos).Y < RescueShipPlan.DeckY - 1f && ShipMountOf(u) == null && u.A.OnGround) u.Post = u.A.Pos;
            }
        }

        /// <summary>船员不越出甲板 / 艉楼顶(不从舷门、梯边掉下去), 也不往塌了的甲板上走。</summary>
        Vec3 ShipKeep(RescueShipState S, MortalUnit u, Vec3 mv)
        {
            var l = S.L(u.A.Pos); int lvl = MathF.Abs(l.Y - RescueShipPlan.DeckY) < .75f ? 1 : MathF.Abs(l.Y - RescueShipPlan.CastleY) < .75f ? 2 : 0;
            if (lvl == 0 || !RescueShipPlan.OnDeckArea(l, lvl)) return mv;
            var lm = S.L(S.Pos + mv); lm.Y = 0;      // 方向转到船体局部
            bool Ok(Vec3 d) { var q = l + d * .6f; return RescueShipPlan.OnDeckArea(q, lvl) && (lvl != 1 || !ShipHoleAt(S, q)); }
            if (Ok(lm)) return mv;
            var a = new Vec3(lm.X, 0, 0); var b = new Vec3(0, 0, lm.Z);
            var pick = Ok(b) && MathF.Abs(lm.Z) > .05f ? b : Ok(a) && MathF.Abs(lm.X) > .05f ? a : Vec3.Zero;
            var w = S.W(pick); return new Vec3(w.X - S.Pos.X, mv.Y, w.Z - S.Pos.Z);
        }
        /// <summary>船体局部点 q 下面的甲板塌了没有。</summary>
        bool ShipHoleAt(RescueShipState S, Vec3 q)
        {
            int seg = -1; for (int i = 0; i < RescueShipPlan.Segs; i++) if (q.Z >= RescueShipPlan.StZ[i] && q.Z < RescueShipPlan.StZ[i + 1]) seg = i;
            if (seg < 0) return false;
            return S.ByName.TryGetValue("甲板·" + (q.X < 0 ? "左" : "右") + (seg + 1), out var d) && d.State == StructState.Destroyed;
        }

        /// <summary>甲板 ↔ 艉楼顶要走艉楼梯: 给出下一个路点。</summary>
        Vec3 ShipRoute(RescueShipState S, Vec3 from, Vec3 to)
        {
            var lf = S.L(from); var lt = S.L(to); float cy = RescueShipPlan.CastleY;
            bool fRoof = lf.Y > cy - .8f, tRoof = lt.Y > cy - .8f;
            if (fRoof == tRoof || lf.Y < RescueShipPlan.DeckY - 1f) return to;
            float zm = (RescueShipPlan.CStairZ0 + RescueShipPlan.CStairZ1) * .5f, xTop = RescueShipPlan.CStairX0 + RescueShipPlan.CStairN * RescueShipPlan.CStairRun - .25f, xBot = RescueShipPlan.CStairX0 - .5f;
            bool onStair = lf.X > RescueShipPlan.CStairX0 - .8f && lf.X < xTop + .5f && lf.Z > RescueShipPlan.CStairZ0 - .3f && lf.Z < RescueShipPlan.CStairZ1 + .3f;
            var entry = new Vec3(3.9f, cy, RescueShipPlan.CastleZ - 1f);
            Vec3 wp;
            if (tRoof)
            {
                if (fRoof) wp = lt;
                else if (onStair) wp = lf.Y > cy - .9f || lf.X > xTop - .2f ? entry : new Vec3(xTop + .2f, cy, zm);
                else wp = new Vec3(xBot, RescueShipPlan.DeckY, zm);
            }
            else
            {
                if (fRoof) wp = FlatDist(lf, entry) > .8f && lf.Z < RescueShipPlan.CastleZ - .3f ? entry : new Vec3(xTop, cy, zm);
                else if (onStair) wp = new Vec3(xBot - .4f, RescueShipPlan.DeckY, zm);
                else wp = lt;
            }
            return S.W(wp);
        }

        // ================= 血羽会登船 =================
        void ShipBoardTick(RescueState R, RescueShipState S, float dt)
        {
            S.Boarders.RemoveAll(a => a.Dead || a.Gone);
            bool objective = S.MountsAlive > 0 || (S.Core != null && !S.Core.Dead);
            if (S.Boarders.Count > 0 && !objective) { S.Boarders.Clear(); }      // 器械拆光、灵核也碎了: 回本眼(RescueSteer 的拴绳带回去)
            if (S.Boarders.Count > 0) return;
            if (S.BoardActive) { S.BoardActive = false; S.BoardCd = RT.BOARD_CD; }
            S.BoardCd -= dt;
            if (RT.BOARDERS <= 0 || !objective) return;
            bool go = S.BoardWaves == 0 ? (S.BoardCd <= 0 || S.BoltHits >= RT.BOARD_HITS) : S.BoardCd <= 0;
            if (go) DispatchBoarders(R, S);
        }

        /// <summary>厉枭分兵登船: 从未碎的阵眼抽筑基守阵邪修(先抽没人来攻的眼、离飞舟近的), 每批 BOARDERS 人。抽不出人就过一阵再看。</summary>
        void DispatchBoarders(RescueState R, RescueShipState S)
        {
            var pool = new List<(Actor A, float Sc)>();
            foreach (var e in R.Eyes)
            {
                if (e.Broken) continue; bool hot = RescueContested(R, e);
                for (int k = 1; k < e.Keepers.Count; k++)
                {
                    var a = e.Keepers[k]; if (a.Dead || a.Gone || a.Ai == null || a.Realm >= 2 || RescueHunting(a) || _rsSortie.Contains(a)) continue;
                    pool.Add((a, HDist(a.Pos, S.Pos) + (hot ? 40f : 0f)));
                }
            }
            if (pool.Count == 0) { S.BoardCd = 10f; return; }
            pool.Sort((x, y) => x.Sc.CompareTo(y.Sc));
            for (int i = 0; i < RT.BOARDERS && i < pool.Count; i++) { S.Boarders.Add(pool[i].A); Text(pool[i].A.Chest, "登船", "stun"); }
            S.BoardWaves++; S.BoardActive = true;
            if (Player != null && !Player.Gone && RescueHero == null) Events.Hint("血羽会分兵登船——要拆床弩、砸灵核！", 3.5f);
        }

        /// <summary>登船者的目标: 还有床弩就是最近的床弩, 没有了就是灵核。</summary>
        ShipMount ShipObjective(RescueShipState S, Actor A)
        {
            ShipMount best = null; float bd = 1e9f;
            foreach (var m in S.Mounts) { if (!m.Alive) continue; float d = A.Pos.DistanceTo(m.Seat); if (d < bd) { bd = d; best = m; } }
            return best;
        }

        /// <summary>
        /// 登船者(AiBrain.Think 之后): 拴在船上(Leader = 灵核, 只打船上的人); 先打船员(有队正先打队正 —— AiBrain 的"修士先打修士"),
        /// 身边没人了就飞到床弩跟前用近身斩拆(与玩家拆器械同一规则), 床弩拆光就打灵核(飞剑打不进舱就砸船壳 / 甲板 / 舱门)。
        /// </summary>
        void ShipBoarderSteer(Actor A)
        {
            var S = Ship; if (S == null || A.Ai == null) return;
            var m = ShipObjective(S, A); bool coreUp = S.Core != null && !S.Core.Dead;
            A.Ai.Leader = coreUp ? S.Core : null; A.Ai.LeashR = 28f;
            A.Ai.Prefer = m != null ? GxSoldierKind : coreUp ? ShipCoreKind : null;
            var tg = A.Target; bool busy = tg != null && !tg.Dead && !tg.Gone && tg != S.Core && A.Chest.DistanceTo(tg.Chest) < 6f;
            Vec3 goal; float stand;
            if (m != null)
            {
                var b = m.S.Boxes[m.S.Boxes.Count - 1]; goal = new Vec3(b.X, b.Y1 + .2f, b.Z); stand = 2.2f;
                if (A.Chest.DistanceTo(new Vec3(b.X, (b.Y0 + b.Y1) * .5f, b.Z)) < T.MISC.MELEE_REACH + 1f && !busy && MeleeSlash(A, m.S)) S.Wrecks++;
            }
            else if (coreUp) { goal = S.Core.Chest + new Vec3(0, 4.5f, 0); stand = 6f; }
            else return;
            if (busy) return;
            Vec3 d = goal - A.Pos; d.Y = 0; float dist = d.Length;
            if (dist <= stand) { if (A.Fly) { A.Mv.X *= .3f; A.Mv.Z *= .3f; A.Mv.Y = MathUtil.Clamp((goal.Y - A.Pos.Y) * .3f, -1, 1); } return; }
            Vec3 mv = d / dist;
            if (A.Fly) { float wantY = MathF.Max(goal.Y + 1.5f, FloorAt(A.Pos.X, A.Pos.Z) + 3f); mv.Y = MathUtil.Clamp((wantY - A.Pos.Y) * .3f, -1, 1); }
            A.Mv = mv.LengthSq > 1 ? mv.Normalized() : mv; A.WantDash = dist > 30f && A.Ling > A.MaxLing * .35f;
        }
    }
}
