using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道第五章「皇城」双方战术(策划 2026-12-05 定; 设计见 Docs/SETTINGS_邪道第五章·皇城.md「四、流程、战术与胜负」):
    // · 承天殿部件耐久(CityPlan.HallParts): 拆到主体结构垮(屋架毁 / 柱断一半 / 台基毁)殿就塌, 露出殿中的阵法核心; 毁掉核心才胜。没有护盾、不随战况加血。
    // · 凡人拆东西: 邪道凡人够得着阵眼 / 墙头器械 / 承天殿部件、身边没有对手时动手砸(凡人的伤害算数)。
    // · 宫城寻路: 中轴上的午门、中和殿门洞窄, 地面上进出宫城走两侧甬道(x = ±20)。
    // · 正道修士不出罩子(2026-12-06 撤掉出阵骚扰): 大阵在时在阵内固守; SiegeRole 6 那批修士等反冲锋时机(E5.SALLY_AT, 默认门破)与骑兵一同杀出, 冲完回门内配合堵门。
    // · 正阳门一破: 邪道援军百人队从外城南出发顶上(2026-12-06 策划定); 门破后守够 E5.HOLD_T 秒: 正道开始撤离(往承天殿且战且退)。

    public partial class Actor
    {
        /// <summary>皇城之战 · 出阵骚扰的正道修士: 计时(出阵剩余 / 歇息剩余)、是否在外、盯的目标。</summary>
        public float SiegeHarT; public bool SiegeHarOut; public Actor SiegeHarTgt;
    }

    public partial class Sim
    {
        // ================= 承天殿 =================
        void HallStart()
        {
            var E = Evil5; E.Hall.Clear(); E.Hall.AddRange(CityPlan.HallParts());
            E.HallShell = null;
            foreach (var s in Env.Structures) if (s.Name == "承天殿") { E.HallShell = s; s.Massive = true; s.RubbleH = .3f; break; }      // 整座殿只当外壳(画面 / 碰撞), 耐久看部件: 打在外壳上的伤害转给最近的部件(E5StructHook, Sim.Evil5.Walls.cs); 部件垮了外壳跟着塌(瓦砾矮, 人能走进去砸核心)
            E.Core = CityPlan.ArrayCore(E5.CORE_HP); E.CoreDown = false; E.MortalCoreDmg = 0;
        }

        /// <summary>阵法核心受伤: 殿没塌时打不到; 墨寒的伤害照算, 其他修士乘 E5.CORE_AI_K、凡人乘 E5.CORE_MORTAL_K; 毁掉即胜。</summary>
        public void CoreDamage(float dmg, Actor by, Vec3 at)
        {
            var E = Evil5; var c = E?.Core; if (c == null || E.CoreDown || !E.HallDown || dmg <= 0) return;
            if (by != null && IsMortalSoldier(by)) { dmg *= E5.CORE_MORTAL_K; E.MortalCoreDmg += dmg; }
            else if (by == null || !by.IsPlayer) dmg *= E5.CORE_AI_K;
            if (dmg <= 0) return;
            c.Hp -= dmg; Events.StructureHit(c, at, by);
            if (c.State == StructState.Intact && c.Hp < c.MaxHp * .6f) c.State = StructState.Damaged;
            if (c.Hp > 0) return;
            CoreBreak(c);
        }

        /// <summary>阵法核心毁了(墨寒打碎 / 血蝠噬尽): 即胜; 远空的正道元婴没了大阵加持, 脱离战场向东遁走(E5.SkyFleeT, Sim.Evil5.Sky.cs)。</summary>
        void CoreBreak(Structure c)
        {
            var E = Evil5;
            c.Hp = 0; c.State = StructState.Destroyed; E.CoreDown = true; E.SkyFleeT = Time;
            Burst(new Vec3(c.X, 3, c.Z), 0xffe08a, 120, 24, 2f, 3f); Events.SealBroken(new Vec3(c.X, 3, c.Z)); DoShake(.9f); Sfx("shatter");
            if (!E.Won && !EvilFailed && Mode == GameMode.Fight) { E5Hint("阵法核心碎了——钟衍之没了大阵加持，远空的正道元婴向东遁走", 4f); Evil5Win(); }
        }

        /// <summary>阵法核心剩余耐久比例(0..1, HUD 用)。</summary>
        public float CoreIntegrity { get { var c = Evil5?.Core; return c == null ? 1 : MathUtil.Clamp(c.Hp / c.MaxHp, 0, 1); } }

        /// <summary>攻方修士朝核心出手的点(殿塌之后)。</summary>
        Vec3 CoreAim(Actor A) => new Vec3(CityPlan.CorePos.X + (A.Id % 3 - 1) * .8f, CityPlan.CoreY0 + 1f + (A.Id % 3), CityPlan.CorePos.Z);
        /// <summary>围着核心的一圈站位(第 k 个; 内圈 14、外圈 20): 凡人砸核心 / 正道退守核心都用它。</summary>
        internal static Vec3 CoreSpot(int k, float rIn = 3.4f)
        {
            k %= 34; bool inner = k < 14; int j = inner ? k : k - 14, n = inner ? 14 : 20; float r = inner ? rIn : rIn + 2.2f, a = 6.2832f * (j + .5f) / n;
            return new Vec3(CityPlan.CorePos.X + MathF.Cos(a) * r, 0, CityPlan.CorePos.Z + MathF.Sin(a) * r);
        }
        /// <summary>正道退守核心的站位(殿塌后): 核心外 6~10 米一圈。</summary>
        static Vec3 CoreDefPost(int id) { float a = 6.2832f * ((id * 7) % 16) / 16f, r = 6.5f + (id % 3) * 1.6f; return new Vec3(MathF.Cos(a) * r, 0, CityPlan.CorePos.Z + MathF.Sin(a) * r); }

        // ================= 殿中守坛小队(SiegeRole 7; 策划 2026-12-06:「安排一个十人龙虎坛修士小队在殿中专门保护阵法核心」) =================
        /// <summary>
        /// 坛位(第 k 位, 守坛规矩): 0 高功立在核心正南、对着殿门; 1..8 八名道士按八方围着核心(半径 E5.SQUAD_R); 9 一名守在殿门里侧。
        /// </summary>
        internal static Vec3 CoreGuardPost(int k)
        {
            var c = CityPlan.CorePos;
            if (k <= 0) return new Vec3(c.X, 0, c.Z + 4f);
            if (k >= 9) return new Vec3(c.X, 0, CityPlan.HallZ + CityPlan.HallHD - 2.5f);
            float a = 6.2832f * (k - 1) / 8f + .3927f; return new Vec3(c.X + MathF.Cos(a) * E5.SQUAD_R, 0, c.Z + MathF.Sin(a) * E5.SQUAD_R);
        }
        /// <summary>p 在承天殿里面(离四面墙 m 米以上)。</summary>
        internal static bool InHall(Vec3 p, float m = 1.2f) => MathF.Abs(p.X - CityPlan.CorePos.X) < CityPlan.HallHW - .6f - m && p.Z < CityPlan.HallZ + CityPlan.HallHD - .6f - m && p.Z > CityPlan.HallZ - CityPlan.HallHD + .6f + m;

        /// <summary>开局: 龙虎坛十人小队(1 名结丹高功 + 9 名筑基道士)守在承天殿里, 都功印·召将 / 五雷符用门派现成的配置。</summary>
        void SpawnCoreGuard()
        {
            var E = Evil5; E.CoreGuard.Clear();
            for (int k = 0; k < E5.SQUAD_N; k++)
            {
                bool lead = k == 0; var p = CoreGuardPost(k);
                var a = SpawnSiege(false, lead ? "siege_right_jd" : "siege_right", lead ? "龙虎坛高功" : "守坛道士", "longhu", lead ? 2 : Tuning.R_JIDI, lead ? 1 : 1 + k % 3, E5.DEF_SKILL, p.X, p.Z, "longhu");
                a.Loadout = Sects.Template("longhu", k % 2 == 0 ? 0 : 2); a.Loadout.Yudeng = false; a.Loadout.Piaoyao = false; EnsurePools(a);      // 「五营兵马」/「单剑雷符」: 都带召将和五雷符
                a.Tag = "longhu"; a.SiegeRole = 7; a.SiegePost = k;
                if (a.Ai != null) a.Ai.Prefer = E5Bat.Kind;      // 专打钻进殿来的血蝠群(没有蝠群时照常挑进殿的攻方)
                a.Pos = new Vec3(p.X, FloorAt(p.X, p.Z), p.Z); a.Fly = false; a.OnGround = true; a.Vel = Vec3.Zero; a.Yaw = 0; UpdateBoxes(a);      // 站在殿里的坛位上
                E.CoreGuard.Add(a);
            }
            // 殿里摆一座法坛(香火 1 临时坛): 坛在高功坛位与殿门之间, 坛前站位点就是高功的坛位(Sim.Fulu.Site.cs; 一座坛同时只给一人用, 高功冷却时别的道士也能来开)
            var g = CoreGuardPost(0); float az = g.Z + FlSiteD * .5f + 1.2f;
            PlaceFuluAltar(new Vec3(g.X, FloorAt(g.X, az), az), MathF.PI, Team.Enemy, false, E5.SQUAD_XIANG, "承天殿");
        }

        /// <summary>皇城里只有殿中守坛小队去用殿里的法坛; 别的守方守岗 / 随军, 不离岗去坛前(AiBrain.Fulu 选坛时问这里), 照常用法扇。</summary>
        internal bool FlSiteOffLimits(Actor A) => Evil5On && A.SiegeRole != 7;

        /// <summary>
        /// 守坛小队走位(SiegeSteer 守方开头; 出手照常交给 AiBrain, 目标偏好血蝠群):
        /// 殿里(殿塌后: 核心 SQUAD_LEASH + 6 米内)有对手(钻进来的血蝠群 / 进殿的攻方)时, 由 AiBrain 自己走位接战, 只是出了殿就拉回、离坛位超过 SQUAD_LEASH 米也拉回;
        /// 殿里没有对手时守在坛位上(殿外的人照样可以隔着殿门放飞剑 / 落五雷, 但人不出去)。不参加城门和外城的仗。
        /// </summary>
        void CoreGuardSteer(Actor A, float dt)
        {
            var E = Evil5; var post = CoreGuardPost(A.SiegePost); var c = CityPlan.CorePos;
            bool InZone(Vec3 p, float m) => E.HallDown ? FlatDist(p, c) < E5.SQUAD_LEASH + 6f - m : InHall(p, m);
            float dp = FlatDist(A.Pos, post);
            var T2 = A.Target; bool fighting = T2 != null && !T2.Dead && !T2.Gone && InZone(T2.Pos, -2f);
            if (fighting && InZone(A.Pos, 1f) && dp <= E5.SQUAD_LEASH) return;      // 离殿墙(殿门)留 1 米: 追到门口的兵马时, AiBrain 这一步跨不出殿

            if (A.Ai != null) A.Ai.NavCount = 0;      // 别沿着追殿外目标时算的绕行路点走出去
            if (dp > 1.2f) SteerTo(A, post, false, dt, 2.5f);
            else { A.Mv = Vec3.Zero; A.WantDash = false; }      // 站坛位
        }

        /// <summary>水平方向上点到(正南北朝向的)盒子的距离(在盒子里 = 0)。</summary>
        static float BoxGap(BoxCol b, Vec3 p)
        {
            float dx = MathF.Max(0, MathF.Abs(p.X - b.X) - b.HW), dz = MathF.Max(0, MathF.Abs(p.Z - b.Z) - b.HD);
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>法宝撞到承天殿部件(SiegeWeaponHit 里): 撞上就停; 只有邪道的伤害算数(与阵眼、门扇同一算法)。</summary>
        bool HallWeaponHit(Weapon w, Vec3 p)
        {
            var E = Evil5; if (E.Hall.Count == 0) return false;
            if (E.HallDown)
            {   // 殿塌了: 只剩核心挡法宝
                var c = E.Core; if (c == null || E.CoreDown || !c.Boxes[0].PointInside(p, w.R)) return false;
                if (w.Team == Team.Player) CoreDamage(w.Dmg * StructDmgK * (w.Kind == WeaponKind.Wave ? 2f : 1f) * (w.Name == YoumingName ? 1f : StructRealmK(w.Owner)), w.Owner, p);
                return true;
            }
            if (p.Z > CityPlan.HallZ + CityPlan.HallHD + 3 || p.Z < CityPlan.HallZ - CityPlan.HallHD - 3 || MathF.Abs(p.X) > CityPlan.HallHW + 3) return false;
            foreach (var s in E.Hall)
            {
                if (s.State == StructState.Destroyed || !s.Boxes[0].PointInside(p, w.R)) continue;
                if (w.Team == Team.Player)
                {
                    float dmg = w.Dmg * StructDmgK * (w.Kind == WeaponKind.Wave ? 2f : 1f) * (w.Name == YoumingName ? 1f : StructRealmK(w.Owner));
                    HallDamage(s, dmg, w.Owner, p);
                }
                return true;
            }
            return false;
        }

        /// <summary>承天殿部件受伤(修士法宝 / 凡人砸)。部件毁了检查主体结构垮没垮。</summary>
        public void HallDamage(Structure s, float dmg, Actor by, Vec3 at)
        {
            var E = Evil5; if (E == null || E.HallDown || s == null || s.State == StructState.Destroyed || dmg <= 0) return;
            s.Hp -= dmg; if (by != null && IsMortalSoldier(by)) E.MortalHallDmg += dmg;
            var next = s.Hp <= 0 ? StructState.Destroyed : s.Hp < s.MaxHp * .6f ? StructState.Damaged : StructState.Intact;
            if (next > s.State)
            {
                s.State = next;
                if (next == StructState.Destroyed)
                {
                    s.Hp = 0; E.HallPartsDown++; var b = s.Boxes[0];
                    Burst(new Vec3(s.X, (b.Y0 + b.Y1) * .5f, s.Z), 0xc8a070, 30, 8, 1f, 1.4f); Sfx("shatter");
                }
            }
            HallCheck();
        }

        /// <summary>主体结构垮了没有: 屋架毁 / 柱子只剩 HallPillarMin 根 / 台基毁 → 整座殿塌(外壳变瓦砾) → 胜。</summary>
        void HallCheck()
        {
            var E = Evil5; if (E.HallDown) return;
            int pillars = 0; bool roof = true, bas = true;
            foreach (var s in E.Hall)
            {
                bool up = s.State != StructState.Destroyed;
                if (s.Name.IndexOf("柱", StringComparison.Ordinal) >= 0) { if (up) pillars++; }
                else if (s.Name.EndsWith("屋架", StringComparison.Ordinal)) roof = up;
                else if (s.Name.EndsWith("台基", StringComparison.Ordinal)) bas = up;
            }
            if (roof && bas && pillars > CityPlan.HallPillarMin) return;
            E.HallDown = true; E.HallDownT = Time;
            foreach (var s in E.Hall) if (s.State != StructState.Destroyed) { s.State = StructState.Destroyed; s.Hp = 0; }
            if (E.HallShell != null) { E.HallShell.Indestructible = false; DamageStructure(E.HallShell, E.HallShell.Hp + 1, null); }
            Burst(new Vec3(0, 10, CityPlan.HallZ), 0xc8a070, 120, 20, 2f, 3f); Burst(new Vec3(0, 6, CityPlan.HallZ), 0x6b625a, 80, 10, 2.4f, 3.4f); DoShake(.9f); Sfx("shatter");
            if (!E.Won && !EvilFailed && Mode == GameMode.Fight)
            {
                Bark("厉无咎", "殿塌了！核心露出来了——砸碎它！", true);
                E5Hint("承天殿塌了——毁掉阵法核心", 5f);
            }
        }

        /// <summary>主体结构的剩余比例(0..1, HUD 用): 柱子(扣到 HallPillarMin 为 0) / 屋架 / 台基 取最小。</summary>
        public float HallIntegrity
        {
            get
            {
                var E = Evil5; if (E == null || E.Hall.Count == 0) return 1; if (E.HallDown) return 0;
                int pillars = 0, all = 0; float roof = 1, bas = 1;
                foreach (var s in E.Hall)
                {
                    if (s.Name.IndexOf("柱", StringComparison.Ordinal) >= 0) { all++; if (s.State != StructState.Destroyed) pillars++; }
                    else if (s.Name.EndsWith("屋架", StringComparison.Ordinal)) roof = s.Hp / s.MaxHp;
                    else if (s.Name.EndsWith("台基", StringComparison.Ordinal)) bas = s.Hp / s.MaxHp;
                }
                float pk = (pillars - CityPlan.HallPillarMin) / (float)Math.Max(1, all - CityPlan.HallPillarMin);
                return MathUtil.Clamp(MathF.Min(pk, MathF.Min(roof, bas)), 0, 1);
            }
        }

        /// <summary>攻方修士朝殿出手的点: 按 Id 轮到殿前还立着的檐柱 / 殿门 / 前檐墙; 都没了打屋架。</summary>
        Vec3 HallAim(Actor A)
        {
            var E = Evil5; int n = 0;
            foreach (var s in E.Hall) if (s.State != StructState.Destroyed && HallFrontPart(s)) n++;
            if (n > 0)
            {
                int k = A.Id % n;
                foreach (var s in E.Hall)
                {
                    if (s.State == StructState.Destroyed || !HallFrontPart(s)) continue;
                    if (k-- > 0) continue;
                    var b = s.Boxes[0]; return new Vec3(s.X + (A.Id % 3 - 1) * MathF.Min(b.HW * .5f, 3f), MathUtil.Clamp(b.Y0 + 1.5f + (A.Id % 4), b.Y0 + .8f, b.Y1 - .5f), s.Z + b.HD * .5f);
                }
            }
            return new Vec3((A.Id % 5 - 2) * 4f, CityPlan.HallH + 2f, CityPlan.HallZ + CityPlan.HallHD);
        }
        static bool HallFrontPart(Structure s) => s.Z > CityPlan.HallZ + CityPlan.HallHD - 1.5f && s.Boxes[0].Y1 > 2f;

        /// <summary>攻方修士在殿前的站位(殿前空地 z −89…−94, 按 Id 错开)。</summary>
        static Vec3 HallAtkPost(int id) { int k = id % 12; return new Vec3((k - 5.5f) * 4f, 0, CityPlan.HallZ + CityPlan.HallHD + 11f - (id / 12 % 3) * 2.5f); }
        /// <summary>撤到殿前的正道修士站位(贴着殿前檐, 挡在攻方和殿之间)。</summary>
        static Vec3 HallDefPost(int id) { int k = id % 10; return new Vec3((k - 4.5f) * 4.6f, 0, CityPlan.HallZ + CityPlan.HallHD + 4.5f - (id / 10 % 2) * 1.5f); }
        /// <summary>凡人砸殿的位置(第 k 个): 前檐 27 个、两侧山墙各 11 个、后檐 27 个。</summary>
        internal static Vec3 HallWreckSpot(int k, out float yaw)
        {
            float zf = CityPlan.HallZ + CityPlan.HallHD, zb = CityPlan.HallZ - CityPlan.HallHD, hw = CityPlan.HallHW;
            k %= 76;
            if (k < 27) { yaw = MathF.PI; return new Vec3(-20.8f + k * 1.6f, 0, zf + 1.6f + (k % 2) * .7f); }
            k -= 27;
            if (k < 22) { float sg = k % 2 == 0 ? -1 : 1; int j = k / 2; yaw = sg < 0 ? MathF.PI * .5f : -MathF.PI * .5f; return new Vec3(sg * (hw + 1.6f), 0, zf - 2.5f - j * 2.1f); }
            k -= 22; yaw = 0; return new Vec3(-20.8f + k * 1.6f, 0, zb - 1.6f);
        }

        // ================= 凡人拆东西 =================
        /// <summary>
        /// 邪道凡人砸目标: 够得着(离外壳 WRECK_R 米内)、手上没在出招、身边 3.5 米内没有对手 → 每 WRECK_CD 秒砸一下(WRECK_DMG 点)。
        /// 地面上: 大阵在时砸阵眼, 大阵破后砸承天殿部件; 墙头上: 砸守城器械。按 Id 错开, 每 ThinkK 帧轮到一次。
        /// </summary>
        void E5Wreck(Evil5Army X)
        {
            var E = Evil5; var M = X.M; int K = Math.Max(1, MortalTune.ThinkK); float r = E5Army.WRECK_R;
            for (int i = 0; i < M.Units.Count; i++)
            {
                var u = M.Units[i]; if (u.Def || u.Busy) continue; var A = u.A;
                if (A.Dead || A.Gone || (M.Frame + A.Id) % K != 0) continue;
                var s = u.S; if (s.MeleeCd > 0 || A.Stagger > 0 || u.FleeT > 0 || u.RoutT > 0 || s.Act != GxAct.Idle) continue;
                var H = s.Tgt; if (H != null && !H.Dead && !H.Gone && FlatDist(H.Pos, A.Pos) < 3.5f && MathF.Abs(H.Pos.Y - A.Pos.Y) < 3.2f) continue;      // 身边有对手: 先打人
                Structure hit = null; int kind = 0;
                if (u.Wall) { foreach (var m in E.Machines) if (m.Alive && BoxGap(m.S.Boxes[0], A.Pos) < r + .4f && MathF.Abs(A.Pos.Y - m.S.Boxes[0].Y0) < 3f) { hit = m.S; kind = 1; break; } }
                else if (A.Pos.Y > CityPlan.WallH - 3f) continue;
                else if (E.Phase == 0) { foreach (var e in E.Eyes) if (e != null && e.State != StructState.Destroyed && BoxGap(e.Boxes[0], A.Pos) < r) { hit = e; kind = 0; break; } }
                else if (E.HallDown)
                {
                    var c = E.Core; if (c == null || E.CoreDown || E5.CORE_MORTAL_K <= 0 || BoxGap(c.Boxes[0], A.Pos) > r) continue;      // 凡人砸不动核心时就只围着护阵
                    hit = c; kind = 3;
                }
                else if (A.Pos.Z < CityPlan.HallZ + CityPlan.HallHD + r + 1.5f && A.Pos.Z > CityPlan.HallZ - CityPlan.HallHD - r - 1.5f)
                {
                    float bd = r; int bp = 9;
                    foreach (var p in E.Hall)
                    {
                        if (p.State == StructState.Destroyed || p.Boxes[0].Y0 > 2f) continue;      // 屋架够不着
                        int pri = p.Name.EndsWith("台基", StringComparison.Ordinal) ? 2 : p.Name.IndexOf("柱", StringComparison.Ordinal) >= 0 ? 0 : 1;      // 先砍柱, 再砸墙门, 最后凿台基
                        float d = BoxGap(p.Boxes[0], A.Pos); if (d > r) continue;
                        if (pri < bp || (pri == bp && d < bd)) { bp = pri; bd = d; hit = p; kind = 2; }
                    }
                }
                if (hit == null) continue;
                s.MeleeCd = E5Army.WRECK_CD * Rng.Range(.85f, 1.15f); s.StrikeT = Time;
                var hb = hit.Boxes[0]; var near = new Vec3(MathUtil.Clamp(A.Pos.X, hb.X - hb.HW, hb.X + hb.HW), MathF.Max(A.Pos.Y + 1.2f, hb.Y0 + .5f), MathUtil.Clamp(A.Pos.Z, hb.Z - hb.HD, hb.Z + hb.HD));
                A.Yaw = MathUtil.LookYaw(near.X - A.Pos.X, near.Z - A.Pos.Z);
                float dmg = E5Army.WRECK_DMG; X.Wrecks++;
                if (kind == 2) HallDamage(hit, dmg, A, near);
                else if (kind == 3) CoreDamage(dmg, A, near);
                else
                {
                    DamageStructure(hit, dmg, A); Events.StructureHit(hit, near, A);
                    if (kind == 0) E.MortalEyeDmg += dmg; else E.MortalMachineDmg += dmg;
                }
                Burst(near, 0xc8a070, 4, 4, .3f, .4f);
            }
        }

        // ================= 宫城甬道 =================
        /// <summary>
        /// 城里地面上从 a 走向 b 的下一个路点: 宫门(午门, z −44)与中和殿(z −78)挡在中轴上、门洞只有几米宽, 成队的人挤不过去 ——
        /// 进出宫城先横到两侧甬道(x = ±20), 沿甬道走到目标那一段再直走; 殿前空地(z −88 以南)里直走; 绕到殿侧 / 殿后先到殿角(±26, −97)。
        /// </summary>
        static Vec3 E5PalaceRoute(Vec3 a, Vec3 b)
        {
            const float Z0 = -38f, Z1 = -87.5f, LX = 20f;
            float zg = CityPlan.InnerS - CityPlan.WallT * .5f;      // 门洞(z 6…14)里: 先顺着门洞走出来, 别横着撞门垛
            if (a.Z > zg - 1f && b.Z < a.Z - 2f && MathF.Abs(a.X) < CityPlan.GateW * .5f + 1f) return new Vec3(MathUtil.Clamp(a.X, -3, 3), 0, zg - 3f);
            if (a.Z > Z0 && b.Z > Z0) return b;
            if (a.Z > -6f && MathF.Abs(a.X) < 30f) return new Vec3(a.X, 0, -8f);      // 贴着城墙里侧(马道在这儿)别横走: 先离开墙根
            if (a.Z < Z1 && b.Z < Z1)
            {   // 殿前(0) / 殿侧(1) / 殿后(2) 之间绕殿角走: 殿前 ↔ 前角(±26, −97) ↔ 殿侧 ↔ 后角(±26, −127) ↔ 殿后
                int za = HallZone(a), zb = HallZone(b);
                if (za == zb)
                {   // 同一面: 砸殿的人沿墙排成一排, 别从排里横穿 —— 先退到排外的走道, 对准了再进去
                    if (FlatDist(a, b) < 2.5f) return b;
                    if (za == 1) { float lx2 = (b.X >= 0 ? 1 : -1) * (CityPlan.HallHW + 4.2f); if (MathF.Abs(a.Z - b.Z) <= 1.2f) return b; return MathF.Abs(a.X - lx2) > 1f ? new Vec3(lx2, 0, a.Z + MathF.Sign(b.Z - a.Z)) : new Vec3(lx2, 0, b.Z); }
                    float lz = za == 2 ? CityPlan.HallZ - CityPlan.HallHD - 4.2f : CityPlan.HallZ + CityPlan.HallHD + 4.5f;
                    if (za == 0 && b.Z > lz) return b;      // 目标本身在走道外(殿前空地): 直走
                    if (MathF.Abs(a.X - b.X) <= 1.2f) return b; return MathF.Abs(a.Z - lz) > 1f ? new Vec3(a.X + MathF.Sign(b.X - a.X), 0, lz) : new Vec3(b.X, 0, lz);      // 先垂直退到走道, 再沿走道走
                }
                float sx = ((za == 1 ? a.X : zb == 1 ? b.X : a.X + b.X * .01f) >= 0) ? 1 : -1, cx = sx * (CityPlan.HallHW + 3f);
                Vec3 cf = new Vec3(cx, 0, CityPlan.HallZ + CityPlan.HallHD + 3f), cb = new Vec3(cx, 0, CityPlan.HallZ - CityPlan.HallHD - 3f);
                if (za == 0) return FlatDist(a, cf) > 2.5f ? cf : zb == 2 ? cb : b;
                if (za == 2) return FlatDist(a, cb) > 2.5f ? cb : zb == 0 ? cf : b;
                var c = zb == 0 ? cf : cb; return FlatDist(a, c) > 2.5f ? c : b;
            }
            float lx = (a.X >= 0 ? 1 : -1) * LX;
            if (MathF.Abs(a.X - lx) > 2f) return new Vec3(lx, 0, a.Z);      // 先横到甬道
            float tz = b.Z < Z1 ? MathF.Max(b.Z, -97f) : b.Z > Z0 ? Z0 + 2f : b.Z;
            if (MathF.Abs(a.Z - tz) > 1.5f) return new Vec3(lx, 0, tz);      // 沿甬道走
            return b;
        }

        /// <summary>承天殿周围: 0 殿前 / 1 殿侧(山墙外) / 2 殿后。</summary>
        static int HallZone(Vec3 p)
        {
            float zf = CityPlan.HallZ + CityPlan.HallHD, zb = CityPlan.HallZ - CityPlan.HallHD;
            if (MathF.Abs(p.X) > CityPlan.HallHW + 1f && p.Z < zf + 4f && p.Z > zb - 4f) return 1;      // 殿角也算殿侧: 到了角上直接沿山墙走(免得在角上来回挑路点)
            if (p.Z > zf - .5f) return 0;
            if (p.Z < zb + .5f) return 2;
            return MathF.Abs(p.X) > CityPlan.HallHW - .5f ? 1 : 0;
        }

        // ================= 门破之后: 援军与撤离 =================
        void BreachTick(float dt)
        {
            var E = Evil5; if (E.Retreat) return;
            E.HoldT += dt;      // 门破后守住的时间(HUD 读 HoldT / E5.HOLD_T)
            if (E.HoldT >= E5.HOLD_T) StartRetreat();
        }

        /// <summary>门破后守够 HOLD_T 秒: 正道开始往承天殿撤。援军百人队改为门破当时就出发(策划 2026-12-06「援军早到, 破门就有援军顶上」, 见 E5ReinAtGate); 这里只补一次(没出发过才派)。</summary>
        void StartRetreat()
        {
            var E = Evil5; if (E.Retreat) return;
            E.Retreat = true; E.RetreatT = Time; E.RetreatFightT = FightT;
            Evil5ArmyRein();      // 援军百人队(Sim.Evil5.Army.cs; 已在门破时派出则不重复)
            Bark("厉无咎", "他们退了！杀进去——拆了承天殿！", true);
            E5Hint("正道退守阵法核心——拆塌承天殿，毁掉核心", 5f);
        }

        /// <summary>正阳门一破, 邪道援军百人队就从外城南出发顶上(约 90 米, 十几秒到门前)。策划 2026-12-06 定; 之前是门破后守够 HOLD_T 秒才到。</summary>
        void E5ReinAtGate()
        {
            Evil5ArmyRein();
            Bark("厉无咎", "门开了！后队压上来——一口气冲进去！", true);
            E5Hint("门破了，援军百人队正从外城压上来", 4f);
        }

        // ================= 正道修士随骑兵反冲锋(SiegeRole 6; 策划 2026-12-06: 「正道不再出去骚扰, 而是等阵破后和骑兵一起反冲锋」) =================
        /// <summary>反冲锋的修士冲锋前在哪等: 罩里、自己那处薄弱处一侧的城墙后面(门后)。</summary>
        static Vec3 HarassHome(Actor A) => new Vec3(CityPlan.Eyes[Math.Clamp(A.SiegePost, 0, 2)].X * .35f, 0, CityPlan.InnerS - 10f);

        /// <summary>反冲锋发动的时刻 / 结束的时刻(E5SallyTick 设; 开局 −99)。冲锋时长与骑兵一致(E5Army.CAV_SALLY_T)。</summary>
        public float E5SallyT = -99, E5SallyEndT = -99; bool _e5SallyDone;

        /// <summary>
        /// 每帧: 到了反冲锋的时机(E5.SALLY_AT: 0 = 正阳门破、与五十骑同出(默认); 1 = 大阵破), DEF_HARASS 名修士(SiegeRole 6)一同杀出;
        /// 冲锋 CAV_SALLY_T 秒后改为普通守军(SiegeRole 4: 门破后守在门内, 配合堵门的禁军百人队)。骑兵出门仍以门破为准(门没破出不去)。
        /// </summary>
        void E5SallyTick()
        {
            var E = Evil5;
            if (E5SallyT < 0)
            {
                if (E.Phase < (E5.SALLY_AT == 1 ? 1 : 2)) return;
                E5SallyT = Time; E5SallyEndT = Time + E5Army.CAV_SALLY_T;
                foreach (var a in E.Defenders) if (!a.Dead && !a.Gone && a.SiegeRole == 6) { a.SiegeHarOut = true; E.HarassSorties++; }
                return;
            }
            if (_e5SallyDone || Time < E5SallyEndT) return;
            _e5SallyDone = true;
            foreach (var a in E.Defenders) if (a.SiegeRole == 6) { a.SiegeRole = 4; if (a.SiegeHarOut && !a.Dead) E.HarassBacks++; a.SiegeHarOut = false; a.SiegeHarTgt = null; }
        }

        /// <summary>
        /// SiegeRole 6 的走位: 反冲锋前在门后(罩里)待命, 不出罩子(E5DefKeepInDome 另有硬性约束); 反冲锋时飞到门外骑兵冲锋的那片(z≈34)交给 AiBrain 打, 离那片 22 米以上就往回拉。
        /// </summary>
        void HarassSteer(Actor A, float dt)
        {
            if (A.SiegeHarOut)
            {
                var goal = new Vec3(((A.Id % 5) - 2) * 6f, 0, 34f + (A.Id % 3) * 4f); float d = FlatDist(A.Pos, goal);
                if (d > 22) SteerTo(A, goal, true, dt);
                return;
            }
            var home = HarassHome(A); float dh = FlatDist(A.Pos, home);
            if (dh > 6) SteerTo(A, home, true, dt);
        }

        /// <summary>
        /// MoveActor 末尾(SiegeDomePush 开头): 大阵在时正道修士(不含凡人兵)不出罩子 —— 出了罩面就按径向推回罩里(与邪道被推出罩外对称)。
        /// 例外: E5.SALLY_AT = 1 时大阵一破就反冲锋, 不受此限(那时罩子已没了)。
        /// </summary>
        /// <summary>带凡人兵的修士(队正 / 守门百夫长)。</summary>
        bool E5IsCadre(Actor A)
        {
            var X = Evil5Mortals; if (X == null) return false;
            if (A == X.GuardCaptain) return true;
            foreach (var q in X.M.Squads) if (q.Leader == A) return true;
            return false;
        }

        void E5DefKeepInDome(Actor A)
        {
            var E = Evil5; if (E == null || A.Team != Team.Enemy || A.Dead || A.Gone || IsMortalSoldier(A) || A.Realm <= 0) return;
            if (A.SiegeRole == 0 && A.FlKind == FlTroop.None && !E5IsCadre(A)) return;      // 既不按攻守站位走、也不带兵的(剧情 / 测试摆放)不管; 带兵的队正、百夫长照样不出罩; 龙虎坛的兵马(Sim.Fulu.cs)也不出罩
            if (!E.DomeOn)
            {
                // 罩子没了、还没到反冲锋的时机: 反冲锋的修士守在城墙以内(门后待命), 不提前出城
                if (A.SiegeRole == 6 && !A.SiegeHarOut && A.Pos.Z > CityPlan.InnerS + 3) { A.Pos.Z = CityPlan.InnerS + 3; if (A.Vel.Z > 0) A.Vel.Z = 0; UpdateBoxes(A); }
                return;
            }
            var C = CityPlan.DomeC; float pad = A.HbR + .6f, rx = CityPlan.DomeRX - pad, rz = CityPlan.DomeRZ - pad, h = CityPlan.DomeH - pad;
            float dx = A.Pos.X - C.X, dz = A.Pos.Z - C.Z, dy = MathF.Max(0, A.Pos.Y - C.Y);
            float ex = dx / rx, ey = dy / h, ez = dz / rz, e2 = ex * ex + ey * ey + ez * ez;
            if (e2 <= 1) return;
            float k = 1 / MathF.Sqrt(e2);
            A.Pos.X = C.X + dx * k; A.Pos.Z = C.Z + dz * k; if (A.Fly) A.Pos.Y = MathF.Max(Env.TerrainH(A.Pos.X, A.Pos.Z), C.Y + dy * k);
            Vec3 n = new Vec3(dx / (rx * rx), dy / (h * h), dz / (rz * rz)); if (n.LengthSq > 1e-12f) n = n.Normalized();
            float vout = A.Vel.X * n.X + A.Vel.Y * n.Y + A.Vel.Z * n.Z; if (vout > 0) A.Vel -= n * vout;
            UpdateBoxes(A);
        }

    }
}
