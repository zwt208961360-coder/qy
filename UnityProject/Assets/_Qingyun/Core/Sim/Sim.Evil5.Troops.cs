using System;

namespace Qingyun.Core
{
    // 邪道第五章「皇城」· 母舰上召来的冥约会兵马(策划 2026-12-06:「破阵后空天母舰中召唤出极大量血蝠和兵马(邪道方)攻击阵法核心, 设定为很多修士在母舰召唤。
    //   (由于本关主角不进母舰不需要真的做修士做兵马就行。), 要做出铺天盖地的效果。」设定见 Docs/SETTINGS_邪道第五章·皇城.md 第八节「母舰上的契坛与兵马」)。
    // 设定(替策划定): 母舰四层环楼每层 E5Troop.PER_DECK 座契坛(祭品 E5Troop.XIANG = 3, 骨堂一级: 舰上的血池就是雾都攒了几十年的骨血), 每座坛前一名冥约会契客(筑基)签契。
    //   这些人和坛都在船上, 不做成 Actor; 兵马按符箓门派固定契坛的同一张表出(FuluTune.MingyueSite[XIANG]: 每座坛一契 6 骨卒 + 3 影卒, 契期 30 秒, 签契冷却 SitePactCd 36 秒),
    //   顺着坛前垂下的阴气索滑到宫城里, 成队冲向阵法核心。契坛「兵守坛, 28 米内咬人」那条换成「顺阴气索落地」: 阴气索就是把坛前接到地上。
    // 兵马: 每层、每种一队 = 一个 Actor(Kind E5Troop.Kind, 同血蝠群的聚合做法: 气血 = 只数 × 一只的血, 掉多少血死多少只), 画面按剩下的只数一个个画。
    //   一只的数值 = 符箓门派里同种兵马(召唤者筑基): 骨卒 筑基气血 60 × .2 = 12, 扑咬 = 飞剑 12 × .5 = 6, 冷却 1 秒, 奔跑 × 1.25; 影卒 27 / 9.6 / 1.1 秒 / × 1.1。不另设倍率。
    //   只扑阵法核心(策划「主攻阵法核心」): 不咬人, 不停下来和守方纠缠; 守方照常能打它(剑、剑气、掌、五雷、器械、余波)。
    //   打核心走打建筑的通用算法: 一口 = 扑咬伤害 × StructDmgK × 筑基的拆建筑倍率(骨卒 24, 影卒 38.4); 核心四周一圈站得下 E5Troop.RingSlots 只, 站不上的在后面等。

    /// <summary>母舰契坛召来的兵马数值(静态字段: 离线可改)。理由见设定文档第八节。</summary>
    public static class E5Troop
    {
        public const string Kind = "e5_troop";
        /// <summary>母舰环楼层数(画面四层环楼) / 每层几座契坛 / 契坛的祭品档次(1~3, 见 FuluTune.MingyueSite) / 签契的契客境界。</summary>
        public static int DECKS = 4, PER_DECK = 6, XIANG = 3, REALM = Tuning.R_JIDI;
        /// <summary>阴气索滑降速度(米/秒; 比骨卒跑得快一倍多, 船底到殿前约 6 秒) / 落地后多少秒还画着那条索。</summary>
        public static float ROPE_SPD = 16f, ROPE_FADE = 2f;
        /// <summary>围着核心一圈: 站在核心表面外 RING_GAP 米(骨卒扑咬够 1.4 米, 影卒 1.6 米, 都够得着), 肩宽 RING_W 米(兵马受击半径 .38~.4 的两倍)。</summary>
        public static float RING_GAP = .5f, RING_W = .8f;
        /// <summary>核心四周一圈能同时下口的只数 = 圈周长 ÷ 肩宽(核心 2.8 米见方, 外扩 RING_GAP: 4 × 3.8 ÷ .8 = 19)。</summary>
        public static int RingSlots => (int)(4f * 2f * (CityPlan.CoreHW + RING_GAP) / RING_W);
        /// <summary>一座契坛一契出多少(= 符箓门派固定契坛的同一张表)。</summary>
        public static FuluTune.SiteTier Tier => FuluTune.Tier(true, XIANG);
        /// <summary>契期(秒): 到点兵马散去(同契坛)。 / 签契间隔(秒, 同契坛冷却)。</summary>
        public static float Dur => Tier.Dur;
        public static float Gap => FuluTune.SitePactCd;
    }

    public sealed partial class E5Swarm
    {
        /// <summary>非 None = 这是母舰契坛召来的一队兵马(骨卒 / 影卒), 不是血蝠群。</summary>
        public FlTroop Troop;
        /// <summary>兵马: 哪一层的坛 / 一开始几只 / 0 顺索滑降 1 往核心走 2 围着核心下口 / 走到第几个路点 / 落点 / 索的上端 / 落地的时刻 / 下口的累计(满 1 一口)。</summary>
        public int Deck, N0; public byte Leg; public int Wp; public Vec3 Land, RopeTop; public float LandT = -99, AtkAcc;
        /// <summary>兵马这一刻在核心边上能下口的只数(由围核心的圈位分配)。</summary>
        public int Ring;
    }

    public sealed partial class E5BatState
    {
        /// <summary>这一局不出兵马 / 不出血蝠(测试只看一边时用)。</summary>
        public bool TroopsOff, BatsOff;
        /// <summary>兵马统计: 签了几轮契 / 出了几队 / 出了几只 / 落地几队 / 被打死几只 / 被打光几队 / 到点散几队 / 下口次数 / 打掉的核心耐久 / 走进殿里几队。</summary>
        public int TroopRounds, TroopSquads, TroopsOut, TroopLanded, TroopsShot, TroopSquadsKilled, TroopExpired, TroopBites, TroopIn; public float TroopCoreDmg;
        public float TroopNextT;
        public int TroopsAlive { get { int n = 0; foreach (var s in Swarms) if (!s.Done && s.Troop != FlTroop.None) n += s.Left; return n; } }
    }

    public partial class Sim
    {
        /// <summary>母舰契坛召来的一只兵马的气血(= 符箓门派同种兵马: 召唤者境界的基础气血 × HpK, 同 SpawnTroop)。</summary>
        public float E5TroopHp(FlTroop k) { int r = Math.Max(0, Math.Min(T.REALMS.Count - 1, E5Troop.REALM)); return MathF.Max(1, MathUtil.JsRound(T.REALMS[r].Hp * FuluTune.Of(k).HpK)); }
        /// <summary>一只兵马咬核心一口的耐久 = 扑咬伤害(飞剑基础伤害 × DmgK) × StructDmgK × 召唤者境界的拆建筑倍率(打建筑的通用算法)。</summary>
        public float E5TroopCoreBite(FlTroop k) => T.Sword.Dmg * FuluTune.Of(k).DmgK * StructDmgK * T.REALMS[E5Troop.REALM].Hp / T.REALMS[Tuning.R_JIDI].Hp;
        /// <summary>兵马的奔跑速度 = 基础奔跑 × 境界身法 × 兵种 SpdK(同 FlTroopStep 的移动)。</summary>
        float E5TroopSpeed(E5Swarm s) => T.MISC.BASE_RUN * s.A.St.Spd * FuluTune.Of(s.Troop).SpdK;
        public static bool IsE5Troop(Actor a) => a != null && a.Kind == E5Troop.Kind;
        /// <summary>阴兵: 五雷符 / 掌心雷打它 ×YangVsYinK(同符箓门派的骨卒 / 影卒)。</summary>
        public bool E5TroopYin(Actor a) { if (!IsE5Troop(a) || E5Bats == null) return false; foreach (var s in E5Bats.Swarms) if (s.A == a) return FuluTune.IsYin(s.Troop); return false; }

        /// <summary>
        /// 范围伤害打在一队兵马上: 一队是 Left 只挤成半径 HbR 的一团, 半径 r 的圈罩住 (r / HbR)² 那么多(至少一只, 最多全队), 每只各吃一份。
        /// 单体的一下(剑、剑气、掌)只算打中一只。血蝠群仍按原来的算法(一下只算一份, 没改)。
        /// </summary>
        public int E5AreaUnits(Actor a, float r)
        {
            if (!IsE5Troop(a)) return 1;
            int n = E5SwarmCount(a); if (n <= 1) return 1;
            float k = r * r / MathF.Max(.01f, a.HbR * a.HbR); return Math.Max(1, Math.Min(n, (int)MathF.Ceiling(n * MathF.Min(1f, k))));
        }

        /// <summary>
        /// 器械打中的那一下按「目标气血上限」算(E5.BOLT_K 等): 打在兵马队上, 按一只兵马的气血上限 × 罩住的只数(床弩 / 符箭打中一只; 法炮爆炸半径 r 按 E5AreaUnits)。
        /// 别的目标(邪修、血蝠群)照旧按整个实体的气血上限。
        /// </summary>
        public float E5ShotBase(Actor a, float r) => IsE5Troop(a) ? a.E5Unit * E5AreaUnits(a, r) : a.MaxHp;

        /// <summary>每轮签契:每层的 PER_DECK 座坛一齐签, 每层出一队骨卒、一队影卒(只数 = 坛数 × 一契的只数), 顺本层的阴气索往下滑。</summary>
        void E5TroopRound()
        {
            var B = E5Bats; var E = Evil5; var tier = E5Troop.Tier; B.TroopRounds++;
            for (int d = 0; d < E5Troop.DECKS; d++)
            {
                var land = E5TroopLand(d, E.HallDown);
                if (tier.Bone > 0) E5TroopSpawn(FlTroop.Bone, tier.Bone * E5Troop.PER_DECK, d, land, 0);
                if (tier.Shade > 0) E5TroopSpawn(FlTroop.Shade, tier.Shade * E5Troop.PER_DECK, d, land, 1);
            }
        }

        /// <summary>第 d 层契坛的阴气索落在哪: 殿立着时两层落在殿前空地(殿门两侧)、两层落在殿东西两侧(绕到殿前进门); 殿塌了就落在核心四周的瓦砾上。</summary>
        public static Vec3 E5TroopLand(int d, bool hallDown)
        {
            var c = CityPlan.CorePos;
            if (hallDown) { float a = (d & 3) * MathF.PI * .5f + .4f; return new Vec3(c.X + MathF.Cos(a) * 14f, 0, c.Z + MathF.Sin(a) * 14f); }
            switch (d & 3)
            {
                case 0: return new Vec3(-12f, 0, CityPlan.HallZ + CityPlan.HallHD + 9f);
                case 1: return new Vec3(12f, 0, CityPlan.HallZ + CityPlan.HallHD + 9f);
                case 2: return new Vec3(-(CityPlan.HallHW + 4.5f), 0, CityPlan.HallZ);
                default: return new Vec3(CityPlan.HallHW + 4.5f, 0, CityPlan.HallZ);
            }
        }

        void E5TroopSpawn(FlTroop k, int n, int deck, Vec3 land, int sub)
        {
            var B = E5Bats; var R = B.Rng; var sp = FuluTune.Of(k);
            land.X += R.Range(-1.5f, 1.5f) + (sub == 0 ? -1.2f : 1.2f); land.Z += R.Range(-1.5f, 1.5f); land.Y = FloorAt(land.X, land.Z);
            var top = new Vec3(E5Bat.SHIP.X + (land.X - E5Bat.SHIP.X) * .35f, E5Bat.SHIP.Y - 24f, E5Bat.SHIP.Z + (land.Z - E5Bat.SHIP.Z) * .35f);      // 船底: 本层契坛垂下的阴气索
            var spec = new ActorSpec
            {
                Kind = E5Troop.Kind, Name = sp.Name + "队", Look = sp.Look, Team = Team.Player, Realm = E5Troop.REALM, Stage = 0, Evil = true, Fly = true, HbR = .4f, X = top.X, Y = top.Y, Z = top.Z,
                Loadout = new Loadout { Swords = 0, Orb = 0, Pofog = 0, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false, Blood = false },
                Ai = new AiState { Skill = 0, Sense = true, CanFly = true },
            };
            var A = CreateActor(spec);
            A.E5Unit = E5TroopHp(k); A.MaxQi = 0; A.Qi = 0; A.MaxHp = n * A.E5Unit; A.Hp = A.MaxHp;      // 一队的气血 = 只数 × 一只的血; 兵马没有护体真气
            A.Fly = true; A.OnGround = false; A.Vel = Vec3.Zero; A.HbR = E5TroopSpread(n); UpdateBoxes(A);
            var s = new E5Swarm { A = A, Troop = k, Deck = deck, N0 = n, Left = n, Land = land, RopeTop = top, ToCore = true, Orbit = R.Next() * 6.2832f };
            B.Swarms.Add(s); B.TroopSquads++; B.TroopsOut += n;
            Burst(top, 0x9ab08a, 20, 6, .8f, 1f);
        }

        /// <summary>一队挤成多大一团(受击半径): 肩宽 .8 米排成方阵, 半径约 .45 × √只数(36 只约 2.7 米), 至少一只兵马的 .4。</summary>
        static float E5TroopSpread(int n) => MathF.Max(.4f, MathF.Min(3f, .45f * MathF.Sqrt(MathF.Max(1, n))));

        /// <summary>殿立着时走到哪一段: 0 殿前角(只有落在殿两侧的才走) / 1 殿门外 / 2 殿门里 / 3 核心前 / 4 到了。</summary>
        static int E5TroopStage(E5Swarm s) => s.Wp + (MathF.Abs(s.Land.X) > CityPlan.HallHW ? 0 : 1);

        /// <summary>兵马的路点(殿立着):殿两侧落下的先绕到殿前角上; 再到殿门外、门里, 最后站到核心前面。殿塌了直接走到核心跟前。</summary>
        bool E5TroopWaypoint(E5Swarm s, bool hallDown, out Vec3 p)
        {
            var c = CityPlan.CorePos; float zf = CityPlan.HallZ + CityPlan.HallHD;
            float side = s.Land.X < 0 ? -1 : 1;
            if (hallDown)
            {
                var d = new Vec3(s.A.Pos.X - c.X, 0, s.A.Pos.Z - c.Z).Normalized(); float r0 = CityPlan.CoreHW + E5Troop.RING_GAP + .4f;
                if (FlatDist(s.A.Pos, c) <= r0 + .35f) { p = default; return false; }      // 已经在核心边上
                p = new Vec3(c.X + d.X * r0, 0, c.Z + d.Z * r0); return true;
            }
            switch (E5TroopStage(s))
            {
                case 0: p = new Vec3(side * (CityPlan.HallHW + 3f), 0, zf + 3f); return true;      // 殿前角
                case 1: p = new Vec3(side * 1.2f, 0, zf + 2.5f); return true;                       // 殿门外
                case 2: p = new Vec3(side * .8f, 0, zf - 3f); return true;                          // 殿门里
                case 3: p = new Vec3(c.X + side * .6f, 0, c.Z + CityPlan.CoreHW + E5Troop.RING_GAP + .4f); return true;      // 核心正南(对着殿门那一面)
                default: p = default; return false;
            }
        }

        /// <summary>每帧: 一队兵马 —— 顺索滑降 → 落地往核心走 → 围着核心下口; 契期到了就散。</summary>
        void E5TroopTick(E5Swarm s, float dt)
        {
            var A = s.A; var B = E5Bats; var E = Evil5;
            if (A.Dead || A.Hp <= 1e-3f || !Actors.Contains(A)) { if (A.Dead || A.Hp <= 1e-3f) B.TroopSquadsKilled++; E5SwarmEnd(s); return; }
            if (E.CoreDown) { B.TroopExpired++; E5SwarmEnd(s); return; }
            s.Age += dt; if (s.Age > E5Troop.Dur) { B.TroopExpired++; E5SwarmEnd(s); return; }      // 契满: 兵马散去(同契坛)
            s.Left = E5SwarmCount(A); A.HbR = E5TroopSpread(s.Left);
            A.Target = null; A.Lock = null; A.Kb = Vec3.Zero; A.Vy = 0; A.Fly = true; A.OnGround = false;
            if (s.Leg == 0)
            {   // 顺阴气索滑降(落点按殿立没立着定; 殿在滑降途中塌了就换到瓦砾上)
                Vec3 to = s.Land - A.Pos; float l = to.Length, step = E5Troop.ROPE_SPD * dt;
                if (l <= step) { A.Pos = s.Land; s.Leg = 1; s.LandT = Time; B.TroopLanded++; Burst(s.Land + new Vec3(0, .4f, 0), 0x707a68, 16, 6, .7f, .9f); }
                else { A.Pos += to / l * step; A.Vel = to / l * E5Troop.ROPE_SPD; }
            }
            else if (s.Leg == 1)
            {
                bool hd = E.HallDown;
                if (!E5TroopWaypoint(s, hd, out var wp)) { s.Leg = 2; A.Vel = Vec3.Zero; }
                else
                {
                    var d = wp - A.Pos; d.Y = 0; float l = d.Length, spd = E5TroopSpeed(s), step = spd * dt;
                    if (l <= MathF.Max(step, .3f)) { s.Wp++; if (!hd && E5TroopStage(s) == 3) B.TroopIn++; }      // 过了殿门里那一点 = 进了殿
                    else { var v = d / l * spd; A.Pos += v * dt; A.Vel = v; A.Yaw = MathUtil.LookYaw(v.X, v.Z); }
                    A.Pos.Y = FloorAt(A.Pos.X, A.Pos.Z);
                }
            }
            else
            {   // 围着核心下口: 分到几个圈位就有几只同时咬, 每只按自己的扑咬冷却
                A.Vel = Vec3.Zero; A.Pos.Y = FloorAt(A.Pos.X, A.Pos.Z);
                var c = CityPlan.CorePos; A.Yaw = MathUtil.LookYaw(c.X - A.Pos.X, c.Z - A.Pos.Z);
                if (s.Ring > 0)
                {
                    var sp = FuluTune.Of(s.Troop); s.AtkAcc += dt * s.Ring / sp.Cd;
                    int n = (int)s.AtkAcc;
                    if (n > 0) { s.AtkAcc -= n; B.TroopBites += n; s.DiveT = Time; float dmg = n * E5TroopCoreBite(s.Troop); B.TroopCoreDmg += MathF.Min(dmg, MathF.Max(0, E.Core.Hp)); CoreSummonDamage(dmg, A); }
                }
            }
            A.Hspeed = MathF.Sqrt(A.Vel.X * A.Vel.X + A.Vel.Z * A.Vel.Z);
            UpdateBoxes(A);
        }

        /// <summary>核心四周的圈位(RingSlots 只)按先来后到分给已到核心边上的兵马队; 站不上的在后面等(这一刻不下口)。</summary>
        void E5TroopRingAssign()
        {
            int free = E5Troop.RingSlots;
            foreach (var s in E5Bats.Swarms)
            {
                if (s.Troop == FlTroop.None) continue;
                if (s.Done || s.Leg != 2) { s.Ring = 0; continue; }
                s.Ring = Math.Min(s.Left, free); free -= s.Ring;
            }
        }

        /// <summary>兵马每队每帧(Evil5BatsTick): 破阵起每 Gap 秒一轮签契, 签到破阵后 RELEASE_T 秒为止(和血蝠同一个出舰窗口)。</summary>
        void E5TroopsTick()
        {
            var B = E5Bats; var E = Evil5; if (B.TroopsOff || E.CoreDown) return;
            float t = Time - B.StartT;
            if (t >= B.TroopNextT && B.TroopNextT <= E5Bat.RELEASE_T)
            {
                bool first = B.TroopRounds == 0;
                E5TroopRound(); B.TroopNextT += E5Troop.Gap;
                if (first)
                {
                    E5Hint("母舰上的契坛开了——骨卒、影卒顺着阴气索落进宫城，直扑阵法核心", 4f);
                    if (!Bark("严峥", "船上垂下来的是阴兵！守住殿门，别让它们摸到阵心！", true)) Bark("秦怀素", "船上垂下来的是阴兵！守住殿门，别让它们摸到阵心！", true);
                }
            }
        }
    }
}
