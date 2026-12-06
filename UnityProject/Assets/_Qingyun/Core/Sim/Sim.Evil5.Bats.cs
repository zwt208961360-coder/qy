using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道第五章「皇城」· 雾都空天母舰与血蝠群(策划 2026-12-06: 「雾都的空天母舰(几层楼的样子, 中间一个大血池, 血色护罩)浮在皇城上。
    //   因为上面轰不破护盾才放陆战队下来破阵。破阵后里面飞出无数蝙蝠(血蝠契)攻击正道修士。」设定见 Docs/SETTINGS_邪道第五章·皇城.md 第八节)。
    // 母舰: 只是外形(画面 Game/Evil5Ship.cs), 不是可攻击目标、不进可达范围; Core 里只有位置常量 E5Bat.SHIP(画面与血蝠出发点共用)。
    // 血蝠群: 大阵一破(Phase 0 → 1), 母舰血池里成群的血蝠飞出, 只扑正道修士(不打凡人兵、不打符箓兵马)。
    //   一群 = 一个 Actor(Kind E5Bat.Kind, Team.Player, 筑基初期, 无护体真气, 不挡人身), 画面上画几十只; 模拟里一群一个实体, 同时在场的群数有上限。
    //   单只血蝠 = 血蝠契的单只规格(FABAO["xuefu"], 默认分化数 Count 只时的一只, 施术者筑基初期): 一只是 筑基气血 × Pay ÷ Count 点血,
    //     扑人时放出去就是一只真正的血蝠契蝙蝠(Sim.LaunchBats: 同样的判定半径、速度、追踪, 威力 = 血 × Dmg ÷ 境界伤害系数), 挡、精防、剑罡、相撞全照血蝠契的规则。
    //   一群 BATS 只 = 群的气血(BATS × 一只的血); 被打中掉多少血就死多少只(没有护体真气、没有受击无敌), 打光就散; 放出去的蝙蝠也从群里扣掉。
    //   正道修士照常能打它(它是普通的敌方 Actor: 剑、剑气、破雾、掌、拳、余波都算), AI 选目标、举盾挡来蝠和对付别的敌人是同一套规则。

    /// <summary>雾都母舰与血蝠群数值(静态字段: 离线可改)。理由见设定文档第八节。</summary>
    public static class E5Bat
    {
        public const string Kind = "e5_bats", Name = "血蝠群";
        /// <summary>开关(false = 母舰不出蝠; 只给平衡对照用, 正式一律开着)。</summary>
        public static bool On = true;
        /// <summary>雾都空天母舰中间那口血池的液面中心(Core 坐标)。皇城正上方偏南, 液面离地 112 米, 高过护城大阵罩顶(78 米); 画面整艘船以它为中心, 血蝠群从这里出舰。</summary>
        public static readonly Vec3 SHIP = new Vec3(0, 112, -58);
        /// <summary>一群几只(= 一群的气血 ÷ 一只的血)。25 只 = 默认分化数 5 只 × 5 契, 一群的血正好是一名筑基初期修士的气血。</summary>
        public static int BATS = 25;
        /// <summary>单只规格取哪个境界的施术者(筑基初期, 与骑队的血羽鸦同一级): 决定一只的血、威力和打中时的境界系数。</summary>
        public static int REALM = Tuning.R_JIDI, STAGE = 0;
        /// <summary>一群的受击半径(米; 一团几十只散开约 3 米宽)。</summary>
        public static float HB_R = 1.4f;
        /// <summary>群飞行速度(米/秒) / 转向快慢(每秒) / 在目标身边盘旋的半径和高出胸口多少米。</summary>
        public static float SPD = 18f, TURN = 3f, HOVER_R = 9f, HOVER_UP = 3f;
        /// <summary>离目标多远开始扑 / 每一扑放几只(= 血蝠契默认分化数, 一扑就是一契) / 两扑间隔(秒)。</summary>
        public static float BITE_R = 16f, BITE_GAP = 2.5f; public static int BITE_N = 5;
        /// <summary>一群最多在场多少秒(到点散回血雾, 免得卡在哪里)。</summary>
        public static float LIFE = 60f;
        /// <summary>
        /// 出舰节奏: 大阵破的那一刻先放 FIRST_N 群; 之后每 GAP 秒放 WAVE_N 群, 放到破阵后 RELEASE_T 秒为止; 同时在场最多 LIVE_CAP 群(超了这一拨少放); 同一名修士最多被 PER_TGT 群盯着。
        /// 数量(策划 2026-12-06「得几百只, 皇城内得有点遮天蔽日」、「首批再多放几群」): 单只规格不动(一只的血、威力仍按筑基初期血蝠契算), 只加群数 ——
        /// FIRST_N 40 = 破阵那一刻 1000 只一齐出舰(加船边常绕的 120 只); 8 群 200 只时城里仰看是稀稀拉拉的小点, 24 群 600 只时还只是船肚子下一团加一道往下泻的蝠流, 40 群才铺满头顶;
        ///   每人最多 PER_TGT 2 群盯着, 40 群能同时压住 20 名正道修士(场上正道修士三十来名);
        /// WAVE_N 15(2026-12-06 策划「破阵后空天母舰中召唤出极大量血蝠和兵马…要做出铺天盖地的效果」由 5 调到 15) = 之后每拨 375 只, 一拨 15 群从船底一直往下泻到殿前,
        ///   平均每秒 25 只(5 群时每 15 秒一小撮, 中间天上是空的); 一群仍是 25 只、一只仍按筑基初期血蝠契算(一只啃核心 Sim.E5BatCoreBite);
        /// LIVE_CAP 100 = 首批 40 群 + 四拨扑核心(4 × 15)还没散时到顶(扑核心的群从出舰到扑完约 20 秒, 最多叠两拨; 留到四拨是为了首批没打散时后补的照样出舰)。
        /// </summary>
        public static int FIRST_N = 40, WAVE_N = 15, LIVE_CAP = 100, PER_TGT = 2;
        public static float GAP = 15f, RELEASE_T = 120f;
        /// <summary>
        /// 第二批起的群直扑阵法核心(策划 2026-12-06): 飞到承天殿的门窗外(离墙 ENTRY_OUT 米), 从门窗钻进殿里, 停在核心跟前 IN_R 米处(殿中守坛小队在这里拦),
        /// 每一扑(BITE_N 只 / BITE_GAP 秒, 同扑人)扑上核心;
        /// 每只扑上核心就耗掉自己, 打掉核心 Sim.E5BatCoreBite 点耐久(殿立着也打得到 —— 蝙蝠从门窗钻进去; 不受「核心只认墨寒」限制, 那条只管修士和凡人)。
        /// 一只啃掉多少不另设数: 就是一只血蝠打建筑的通用算法 = 一只的威力 × 结构系数 StructDmgK × 筑基的拆建筑倍率(= 3.12 × 4 × 1 ≈ 12.5)。
        /// 原来一批 5 群 = 125 只, 没人拦时打掉约 1560 = 核心(E5.CORE_HP 3000)的一半多(策划定的「一批打掉一半到全部」); 现在一批 15 群, 没人拦时一批就够毁核心。
        /// </summary>
        public static float ENTRY_OUT = 3f, ENTRY_R = 4f, IN_R = 5f;
        /// <summary>正道回防: 每有一群扑核心, 派 GUARD_PER 名最近的、手头没在缠斗(GUARD_FREE_R 米内没有正在打的对手)的修士回殿拦截, 同时回防的最多 GUARD_MAX 名; 拦完或蝠群散了回原岗位。</summary>
        public static int GUARD_PER = 2, GUARD_MAX = 6; public static float GUARD_FREE_R = 20f;
    }

    public partial class Actor
    {
        /// <summary>皇城 · 正道回殿拦截的那群血蝠(null = 没在回防) / 回防前的目标偏好(拦完还原)。</summary>
        public E5Swarm E5Hunt; public string E5HuntPrev;
        /// <summary>皇城 · 聚合实体(血蝠群 / 母舰兵马队)里一只的血: 剩几只 = 气血 ÷ 这个数。</summary>
        public float E5Unit = 1;
    }

    /// <summary>一群血蝠(A = 模拟实体)。</summary>
    public sealed partial class E5Swarm
    {
        public Actor A, Tgt; public Vec3 Vel; public float Age, BiteT, Orbit;
        /// <summary>扑阵法核心的群(第二批起) / 走哪个门窗(E5CoreEntry 下标) / 已钻进殿里 / 已到核心跟前(正在扑) / 上一扑扑上核心的时刻(画面)。</summary>
        public bool ToCore, Inside, AtDoor; public int Door; public float DiveT = -99;
        /// <summary>已散(被打光 / 放完 / 到点): 不再参战, 等放出去的蝙蝠飞完就清掉。</summary>
        public bool Done;
        /// <summary>剩几只(画面按这个画)。</summary>
        public int Left;
    }

    public sealed partial class E5BatState
    {
        public readonly List<E5Swarm> Swarms = new List<E5Swarm>();
        public bool Started; public float StartT = -99, NextT; public int Waves;
        /// <summary>这一局不出蝠(测试对照用, 只关这一局; 全局开关是 E5Bat.On)。</summary>
        public bool Off;
        /// <summary>统计: 出舰的群数 / 被打光的群数 / 放完的群数 / 到点散的群数 / 放出去的蝙蝠 / 被打死在群里的蝙蝠 / 咬中正道修士的次数 / 被正道修士的防御法宝挡下的次数 / 咬中的伤害(扣护体真气之前)。</summary>
        public int Launched, Killed, Spent, Expired, BatsOut, BatsShot, Bites, Blocked; public float BiteDmg;
        /// <summary>统计(扑核心): 出舰的群数 / 被打光的群数 / 钻进殿里扑上核心的只数 / 打掉的核心耐久 / 派出回防的人次 / 回防后回岗的人次。</summary>
        public int CoreLaunched, CoreKilled, CoreBats, GuardSent, GuardBack; public float CoreDmg, GuardT;
        /// <summary>统计(殿内): 钻进殿里的群数 / 在殿里被打光的群数 / 在殿里被打死的蝙蝠只数。</summary>
        public int CoreIn, InKilled, InShot;
        /// <summary>血蝠群专用随机源(破阵那一刻按时刻播种: 不打乱关卡和余波的随机序列, 同一种子可复现)。</summary>
        public Rng Rng = new Rng(3);
        /// <summary>在场的血蝠群数(不算母舰契坛的兵马队; LIVE_CAP 只管血蝠)。</summary>
        public int Alive { get { int n = 0; foreach (var s in Swarms) if (!s.Done && s.Troop == FlTroop.None) n++; return n; } }
    }

    public partial class Sim
    {
        public E5BatState E5Bats;
        /// <summary>母舰放下来的聚合实体: 血蝠群或契坛兵马队(一个 Actor 代表几十只; 不挡人身、不走 AI、挨打按只数结算)。</summary>
        public static bool IsE5Swarm(Actor a) => a != null && (a.Kind == E5Bat.Kind || a.Kind == E5Troop.Kind);

        /// <summary>一只血蝠的血(= 筑基初期气血 × 血蝠契 Pay ÷ 默认分化数 Count)。</summary>
        public float E5BatBlood { get { var F = FbXuefu; return T.REALMS[E5Bat.REALM].Hp * F.Pay / Math.Max(1, F.Count); } }
        /// <summary>一只血蝠放出去的威力(同血蝠契: 血 × Dmg ÷ 本境界伤害系数; 命中时照常乘境界系数、除目标 Pow)。</summary>
        public float E5BatDmg { get { var F = FbXuefu; float dk = MathF.Max(.01f, T.REALMS[E5Bat.REALM].Dk); return E5BatBlood * F.Dmg / dk; } }
        /// <summary>一只血蝠扑上阵法核心打掉的耐久 = 一只血蝠打任何建筑的通用算法: 威力 × StructDmgK × 施术境界(筑基)的拆建筑倍率。</summary>
        public float E5BatCoreBite => E5BatDmg * StructDmgK * T.REALMS[E5Bat.REALM].Hp / T.REALMS[Tuning.R_JIDI].Hp;

        /// <summary>血蝠只扑正道修士: 敌方、活着、是修士(不是凡人兵、不是符箓兵马/分身)。</summary>
        public static bool E5BatFoe(Actor a) => a != null && a.Team == Team.Enemy && !a.Dead && !a.Gone && !a.Phantom && a.Realm > 0 && !IsMortalSoldier(a) && !IsE5Swarm(a);

        void Evil5BatsStart() { E5Bats = new E5BatState(); }

        // ================= 每帧(UpdateEvil5) =================
        void Evil5BatsTick(float dt)
        {
            var B = E5Bats; var E = Evil5; if (B == null || E == null || !E5Bat.On || B.Off) return;
            if (!B.Started && !E.DomeOn && E.Phase >= 1)
            {
                B.Started = true; B.StartT = Time; B.Rng = new Rng(1 + (int)(Time * 1000) % 999983); B.TroopNextT = 0;
                if (!B.BatsOff) { E5BatLaunch(E5Bat.FIRST_N, false); E5Hint("母舰的血池开了——血蝠出舰，扑向正道修士", 4f); }
                B.Waves = 1; B.NextT = E5Bat.GAP;
            }
            else if (B.Started && !B.BatsOff && Time - B.StartT >= B.NextT && B.NextT <= E5Bat.RELEASE_T && !E.CoreDown)
            {
                bool first = B.CoreLaunched == 0;
                E5BatLaunch(E5Bat.WAVE_N, true); B.Waves++; B.NextT += E5Bat.GAP;      // 第二批起: 直扑阵法核心
                if (first && B.CoreLaunched > 0)
                {
                    E5Hint("第二拨血蝠扑向承天殿——要从门窗钻进去啃阵法核心", 4f);
                    if (!Bark("严峥", "血蝠冲着阵法核心去了！近的几个回殿，拦住它们！", true)) Bark("秦怀素", "血蝠冲着阵法核心去了！近的几个回殿，拦住它们！", true);
                }
                B.GuardT = 0;
            }
            if (B.Started) E5TroopsTick();      // 母舰契坛的兵马: 每 36 秒一轮签契(Sim.Evil5.Troops.cs)
            E5TroopRingAssign();
            for (int i = B.Swarms.Count - 1; i >= 0; i--)
            {
                var s = B.Swarms[i];
                if (s.Done) { if (E5SwarmFlush(s)) B.Swarms.RemoveAt(i); continue; }
                if (s.Troop != FlTroop.None) E5TroopTick(s, dt); else if (s.ToCore) E5CoreSwarmTick(s, dt); else E5SwarmTick(s, dt);
            }
            B.GuardT -= dt; if (B.GuardT <= 0) { B.GuardT = 1f; E5GuardRecall(); }      // 正道回防: 每秒补派一次(有人倒了、蝠群多了就再派)
        }

        /// <summary>从母舰血池放出 n 群(同时在场的不超过 LIVE_CAP)。toCore: 扑阵法核心(第二批起), 否则扑正道修士。</summary>
        void E5BatLaunch(int n, bool toCore)
        {
            var B = E5Bats; n = Math.Min(n, E5Bat.LIVE_CAP - B.Alive);
            for (int k = 0; k < n; k++)
            {
                var R = B.Rng; float a = R.Next() * 6.2832f, r = R.Range(2f, 9f);
                var p = E5Bat.SHIP + new Vec3(MathF.Cos(a) * r, R.Range(-1f, 2f), MathF.Sin(a) * r);
                var spec = new ActorSpec
                {
                    Kind = E5Bat.Kind, Name = E5Bat.Name, Look = E5Bat.Kind, Team = Team.Player, Realm = E5Bat.REALM, Stage = E5Bat.STAGE, Evil = true, Fly = true, HbR = E5Bat.HB_R, X = p.X, Y = p.Y, Z = p.Z,
                    Loadout = new Loadout { Swords = 0, Orb = 0, Pofog = 0, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false, Blood = false },
                    Ai = new AiState { Skill = 0, Sense = true, CanFly = true },
                };
                var A = CreateActor(spec);
                A.E5Unit = E5BatBlood; A.MaxQi = 0; A.Qi = 0; A.MaxHp = E5Bat.BATS * E5BatBlood; A.Hp = A.MaxHp;      // 一群的气血 = 只数 × 一只的血; 蝙蝠没有护体真气
                A.Fly = true; A.OnGround = false; A.Vel = Vec3.Zero; UpdateBoxes(A);
                var s = new E5Swarm { A = A, Orbit = R.Next() * 6.2832f, BiteT = R.Range(.3f, 1.2f), Left = E5Bat.BATS, ToCore = toCore };
                s.Vel = new Vec3(MathF.Cos(a) * 6f, -4f, MathF.Sin(a) * 6f);      // 从池里四散涌出、往下扑
                B.Swarms.Add(s); B.Launched++;
                if (toCore) { s.Door = B.CoreLaunched % 4; B.CoreLaunched++; }
                Burst(p, 0x8a0a1e, 26, 8, .8f, 1.1f);
            }
        }

        int E5SwarmCount(Actor A) => Math.Max(0, (int)MathF.Ceiling(A.Hp / MathF.Max(1e-3f, A.E5Unit) - 1e-3f));

        void E5SwarmTick(E5Swarm s, float dt)
        {
            var A = s.A; var B = E5Bats;
            if (A.Dead || A.Hp <= 1e-3f || !Actors.Contains(A)) { if (A.Dead || A.Hp <= 1e-3f) B.Killed++; E5SwarmEnd(s); return; }      // 别的路子(直接扣血 + KillActor)打死的
            s.Age += dt; if (s.BiteT > 0) s.BiteT -= dt;
            if (s.Age > E5Bat.LIFE) { B.Expired++; E5SwarmEnd(s); return; }
            // —— 目标: 还能扑就不换; 否则挑最近的、盯着他的群还不满 PER_TGT 的正道修士 ——
            if (!E5BatFoe(s.Tgt)) s.Tgt = E5SwarmPick(s);
            var T2 = s.Tgt; Vec3 goal;
            if (T2 != null)
            {
                s.Orbit += dt * .9f;
                goal = T2.Chest + new Vec3(MathF.Cos(s.Orbit) * E5Bat.HOVER_R, E5Bat.HOVER_UP + MathF.Sin(s.Orbit * 1.7f) * 1.5f, MathF.Sin(s.Orbit) * E5Bat.HOVER_R);
            }
            else goal = E5Bat.SHIP + new Vec3(MathF.Cos(s.Orbit) * 20f, -8f, MathF.Sin(s.Orbit) * 20f);      // 没人可扑: 回母舰下面盘旋
            E5SwarmFly(s, goal, dt);
            A.Target = T2; A.Lock = T2; UpdateBoxes(A);
            // —— 扑: 够近就放出一契的蝙蝠(真正的血蝠契蝙蝠, 追着目标飞) ——
            if (T2 != null && s.BiteT <= 0 && A.Chest.DistanceSq(T2.Chest) < E5Bat.BITE_R * E5Bat.BITE_R)
            {
                int n = Math.Min(E5Bat.BITE_N, E5SwarmCount(A));
                if (n > 0)
                {
                    Vec3 dir = (T2.Chest - A.Chest).Normalized();
                    LaunchBats(A, n, A.Chest + dir * .8f, dir, E5BatDmg, 1f, T2, T2.Chest);
                    A.Hp = MathF.Max(0, A.Hp - n * E5BatBlood); B.BatsOut += n; s.BiteT = E5Bat.BITE_GAP * B.Rng.Range(.85f, 1.15f);
                    Burst(A.Chest, 0x8a0a1e, 10, 5, .4f, .6f);
                }
                if (E5SwarmCount(A) <= 0) { B.Spent++; E5SwarmEnd(s); return; }
            }
            s.Left = E5SwarmCount(A);
        }

        /// <summary>群往 goal 飞(速度 SPD, 离得近了减速; 转向 TURN; 不钻地)。</summary>
        void E5SwarmFly(E5Swarm s, Vec3 goal, float dt)
        {
            var A = s.A; Vec3 d = goal - A.Pos; float dl = d.Length;
            Vec3 want = dl > .05f ? d / dl * (E5Bat.SPD * MathUtil.Clamp(dl / 6f, .25f, 1f)) : Vec3.Zero;
            s.Vel += (want - s.Vel) * (1 - MathF.Exp(-E5Bat.TURN * dt));
            var np = A.Pos + s.Vel * dt; float g = FloorAt(np.X, np.Z) + 1.5f; if (np.Y < g) { np.Y = g; if (s.Vel.Y < 0) s.Vel.Y = 0; }
            A.Pos = np; A.Vel = s.Vel; A.Vy = 0; A.Kb = Vec3.Zero; A.Fly = true; A.OnGround = false; A.Hspeed = MathF.Sqrt(s.Vel.X * s.Vel.X + s.Vel.Z * s.Vel.Z);
            if (A.Hspeed > .3f) A.Yaw = MathUtil.LookYaw(s.Vel.X, s.Vel.Z);
        }

        /// <summary>
        /// 扑核心的群钻进承天殿的门窗(第 k 个): 0 殿门 / 1 前檐西窗 / 2 前檐东窗 / 3 东山墙窗, 都在墙外 ENTRY_OUT 米(群停在殿外, 正道修士拦得到);
        /// 殿塌了直接扑到核心顶上。返回群的悬停点(群中心)。
        /// </summary>
        public static Vec3 E5CoreEntry(int k, bool hallDown)
        {
            if (hallDown) return new Vec3(CityPlan.CorePos.X, CityPlan.CoreY0 + CityPlan.CoreH + 2f, CityPlan.CorePos.Z);
            float zf = CityPlan.HallZ + CityPlan.HallHD + E5Bat.ENTRY_OUT, o = E5Bat.ENTRY_OUT;
            switch (k & 3)
            {
                case 0: return new Vec3(0, 1.6f, zf);
                case 1: return new Vec3(-12f, 8f, zf);
                case 2: return new Vec3(12f, 8f, zf);
                default: return new Vec3(CityPlan.HallHW + o, 8f, CityPlan.HallZ);
            }
        }

        /// <summary>群在殿里扑核心的位置: 核心朝它所走门窗那一侧 IN_R 米、半人多高(殿塌了就是核心顶上)。</summary>
        public static Vec3 E5CoreInner(int k, bool hallDown)
        {
            if (hallDown) return E5CoreEntry(k, true);
            var c = CityPlan.CorePos; var e = E5CoreEntry(k, false); var d = new Vec3(e.X - c.X, 0, e.Z - c.Z).Normalized();
            return new Vec3(c.X + d.X * E5Bat.IN_R, CityPlan.CoreY0 + CityPlan.CoreH * .6f, c.Z + d.Z * E5Bat.IN_R);
        }

        /// <summary>扑核心的群: 直飞所走的门窗外, 从门窗钻进殿里停在核心跟前, 一扑一契(BITE_N 只 / BITE_GAP 秒)扑上核心, 扑完就散; 不理会身边的人(只顾核心)。</summary>
        void E5CoreSwarmTick(E5Swarm s, float dt)
        {
            var A = s.A; var B = E5Bats; var E = Evil5;
            if (A.Dead || A.Hp <= 1e-3f || !Actors.Contains(A)) { if (A.Dead || A.Hp <= 1e-3f) { B.Killed++; B.CoreKilled++; if (s.Inside) B.InKilled++; } E5SwarmEnd(s); return; }
            if (E.CoreDown) { B.Expired++; E5SwarmEnd(s); return; }
            s.Age += dt; if (s.BiteT > 0) s.BiteT -= dt;
            if (s.Age > E5Bat.LIFE) { B.Expired++; E5SwarmEnd(s); return; }
            var entry = E5CoreEntry(s.Door, E.HallDown); s.Orbit += dt * 1.6f;
            if (!s.Inside && (E.HallDown || A.Pos.DistanceSq(entry) < E5Bat.ENTRY_R * E5Bat.ENTRY_R))
            {
                s.Inside = true; B.CoreIn++;
                if (B.CoreIn == 1 && !E.HallDown && E.CoreGuard.Count > 0 && !E.CoreGuard[0].Dead) Bark(E.CoreGuard[0].Name, "血蝠进殿了！雷部听令——护住阵心！", true);
            }
            var goal = s.Inside ? E5CoreInner(s.Door, E.HallDown) : entry;      // 先到门窗外, 再钻进殿里停在核心跟前
            E5SwarmFly(s, goal + new Vec3(MathF.Cos(s.Orbit) * 1.2f, MathF.Sin(s.Orbit * 1.3f) * .6f, MathF.Sin(s.Orbit) * 1.2f), dt);
            A.Target = null; A.Lock = null; UpdateBoxes(A);
            s.AtDoor = s.Inside && A.Pos.DistanceSq(goal) < E5Bat.ENTRY_R * E5Bat.ENTRY_R;
            if (s.AtDoor && s.BiteT <= 0)
            {
                int n = Math.Min(E5Bat.BITE_N, E5SwarmCount(A));
                if (n > 0)
                {
                    A.Hp = MathF.Max(0, A.Hp - n * E5BatBlood); B.CoreBats += n; s.BiteT = E5Bat.BITE_GAP * B.Rng.Range(.85f, 1.15f); s.DiveT = Time;
                    Burst(new Vec3(CityPlan.CorePos.X, CityPlan.CoreY0 + CityPlan.CoreH * .6f, CityPlan.CorePos.Z), 0x8a0a1e, 12, 5, .4f, .6f);
                    CoreBatDamage(n, A);
                }
                if (E5SwarmCount(A) <= 0) { B.Spent++; E5SwarmEnd(s); return; }
            }
            s.Left = E5SwarmCount(A);
        }

        /// <summary>
        /// 血蝠扑上阵法核心: 每只打掉 E5BatCoreBite 点耐久、耗掉自己。殿立着也算(蝙蝠从门窗钻进殿里), 不受「核心只认墨寒」限制(那条只管修士和凡人)。毁掉即胜。
        /// </summary>
        public void CoreBatDamage(int n, Actor by)
        {
            if (n <= 0) return;
            float dmg = n * E5BatCoreBite; if (E5Bats != null && Evil5?.Core != null && !Evil5.CoreDown) E5Bats.CoreDmg += dmg;
            CoreSummonDamage(dmg, by);
        }

        /// <summary>母舰召来的东西(血蝠 / 契坛兵马)打在阵法核心上: 殿立着也算(从门窗钻进去 / 从殿门走进去), 不受「核心只认墨寒」限制(那条只管修士和凡人)。毁掉即胜。</summary>
        public void CoreSummonDamage(float dmg, Actor by)
        {
            var E = Evil5; var c = E?.Core; if (c == null || E.CoreDown || dmg <= 0) return;
            c.Hp -= dmg;
            var at = new Vec3(c.X, CityPlan.CoreY0 + CityPlan.CoreH * .5f, c.Z); Events.StructureHit(c, at, by);
            if (c.State == StructState.Intact && c.Hp < c.MaxHp * .6f) c.State = StructState.Damaged;
            if (c.Hp > 0) return;
            CoreBreak(c);
        }

        // ================= 正道回防 =================
        /// <summary>
        /// 每有一群扑核心的血蝠在场, 正道就要有 GUARD_PER 人回殿拦它(合计最多 GUARD_MAX 人): 缺几个补几个, 挑离那群要钻的门窗最近、手头没在缠斗的修士。
        /// 这是调动, 不加人。拦完(群被打光)或群散了(扑完 / 到点), 他们回原岗位(SiegeSteer 照常拉回)。
        /// </summary>
        void E5GuardRecall()
        {
            var B = E5Bats; var E = Evil5; if (E.CoreDown) return;
            int busy = 0; foreach (var d in E.Defenders) if (d.E5Hunt != null) busy++;
            foreach (var s in B.Swarms)
            {
                if (s.Done || !s.ToCore) continue;
                int on = 0; foreach (var d in E.Defenders) if (d.E5Hunt == s) on++;
                var entry = s.Troop != FlTroop.None ? s.A.Pos : E5CoreEntry(s.Door, E.HallDown);      // 兵马队: 派离它最近的人(同一条规则, 2026-12-06 起兵马队也算)
                while (on < E5Bat.GUARD_PER && busy < E5Bat.GUARD_MAX)
                {
                    Actor best = null; float bd = 1e18f;
                    foreach (var d in E.Defenders)
                    {
                        if (d.E5Hunt != null || d.Dead || d.Gone || d.IsPlayer || d.Realm <= 0 || IsMortalSoldier(d) || d.SiegeRole == 0 || d.SiegeRole == 7 || d.Ai == null) continue;      // 殿中守坛小队本来就在殿里, 不另派
                        var t = d.Target; if (t != null && !t.Dead && !t.Gone && !IsE5Swarm(t) && t.Chest.DistanceSq(d.Chest) < E5Bat.GUARD_FREE_R * E5Bat.GUARD_FREE_R) continue;      // 正在缠斗: 不派
                        float dd = d.Pos.DistanceSq(entry); if (dd < bd) { bd = dd; best = d; }
                    }
                    if (best == null) break;
                    best.E5Hunt = s; best.E5HuntPrev = best.Ai.Prefer; best.Ai.Prefer = E5Bat.Kind; on++; busy++; B.GuardSent++;
                }
            }
        }

        /// <summary>SiegeSteer 守方开头: 回防的修士飞去拦那群血蝠(近了交给 AI 打, 偏好目标 = 血蝠群); 那群没了就回岗(返回 false, 照常拉回岗位)。</summary>
        bool E5GuardSteer(Actor A, float dt)
        {
            var s = A.E5Hunt; if (s == null) return false;
            if (s.Done || s.A == null || s.A.Gone || s.A.Dead || Evil5.CoreDown)
            {
                A.E5Hunt = null; if (A.Ai != null) A.Ai.Prefer = A.E5HuntPrev; A.E5HuntPrev = null; if (E5Bats != null) E5Bats.GuardBack++;
                return false;
            }
            var at = s.Inside && !Evil5.HallDown ? CityPlan.HallFront : s.A.Pos;      // 已钻进殿里: 守到殿门前(殿里交给守坛小队)
            float d = FlatDist(A.Pos, at);
            if (d > 9f) SteerTo(A, at, true, dt, d < 20f ? MathF.Max(2f, at.Y - 1f) : -1f);      // 远路交给 SteerTo 定高度(宫城里飞过午门、中和殿殿顶), 近了再贴到蝠群的高度
            return true;
        }

        Actor E5SwarmPick(E5Swarm s)
        {
            var B = E5Bats; Actor best = null; float bd = 1e18f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i]; if (!E5BatFoe(a)) continue;
                int on = 0; foreach (var o in B.Swarms) if (o != s && !o.Done && o.Tgt == a) on++;
                if (on >= E5Bat.PER_TGT) continue;
                float d = a.Chest.DistanceSq(s.A.Chest); if (d < bd) { bd = d; best = a; }
            }
            return best;
        }

        /// <summary>这一群散了(被打光 / 放完 / 到点): 撤出战场(Gone), 已放出去的蝙蝠照常飞完, 飞完再清掉这个实体。</summary>
        void E5SwarmEnd(E5Swarm s)
        {
            var A = s.A; s.Done = true; s.Left = 0; s.Tgt = null; s.Ring = 0;
            if (!A.Gone) Burst(A.Chest, s.Troop != FlTroop.None ? 0x8a9a80 : 0x7a0010, 34, 7, .9f, 1.2f);      // 散成一团血雾 / 兵马散成一团阴气
            A.Gone = true; A.Target = null; A.Lock = null; A.ShieldUp = false;
            if (Player != null && Player.Lock == A) Player.Lock = null;
        }

        /// <summary>已散的群: 清掉飞完的蝙蝠(同 TickXuefu; Gone 的实体 UpdateEnemies 不再跑); 都飞完了 → 从场上移除, 返回 true。</summary>
        bool E5SwarmFlush(E5Swarm s)
        {
            var A = s.A;
            for (int i = A.Bats.Count - 1; i >= 0; i--)
            {
                var w = A.Bats[i];
                if (w.State == WState.Fly && Mode == GameMode.Fight) continue;
                if (w.State != WState.Idle) Burst(w.Pos, 0x7a0010, 8, 3, .35f, .5f);
                Weapons.Remove(w); A.Bats.RemoveAt(i);
            }
            if (A.Bats.Count > 0) return false;
            RemoveActor(A); return true;
        }

        // ================= 挨打(钩子) =================
        /// <summary>
        /// HurtActor 开头(HookIncomingDamage): 打在血蝠群上的伤害由这里结算 —— 掉多少血死多少只, 没有护体真气、没有受击无敌, 打光就散。
        /// 返回 0(原伤害管线跳过: 不飘字、不顿帧、不走 KillActor)。余波(ShockHurt)同样转到这里。
        /// </summary>
        float E5SwarmDamage(Actor B, float dmg)
        {
            if (!IsE5Swarm(B)) return dmg;
            E5SwarmHurt(B, dmg); return 0;
        }

        void E5SwarmHurt(Actor B, float dmg)
        {
            var st = E5Bats; if (st == null || B.Gone || B.Dead || dmg <= 0) return;
            int before = E5SwarmCount(B); B.Hp -= dmg; int after = E5SwarmCount(B);
            var sw = st.Swarms.Find(x => x.A == B); bool troop = sw != null && sw.Troop != FlTroop.None;
            if (troop) st.TroopsShot += before - after; else st.BatsShot += before - after;
            B.QiHitT = Time;
            if (before > after && sw != null && sw.Inside) st.InShot += before - after;
            Burst(B.Chest, troop ? 0xb8c8a0 : 0x9a0c20, 4 + 2 * Math.Min(8, before - after), 5, .35f, .5f);
            if (after <= 0)
            {
                B.Hp = 0; B.Dead = true;      // 打光了: 算倒下(剑气按「打倒这人用掉的那份力道」接着往前)
                if (troop) st.TroopSquadsKilled++; else st.Killed++;
                if (sw != null) { if (sw.ToCore && !troop) st.CoreKilled++; if (sw.Inside) st.InKilled++; E5SwarmEnd(sw); }
                Sfx("shatter");
            }
            else foreach (var s in st.Swarms) if (s.A == B) { s.Left = after; break; }
        }

        /// <summary>
        /// HookBodyHit 最前面: 母舰放出的血蝠只咬正道修士 —— 路上擦到凡人兵、符箓兵马就穿过去(不算命中、不消失)。
        /// 咬到正道修士的交给血蝠契原来的命中(BatBodyHit), 这里只记数。
        /// </summary>
        bool E5BatPass(Actor B, Weapon w)
        {
            if (!w.Bat || !IsE5Swarm(w.Owner)) return false;
            if (!E5BatFoe(B)) { w.Hit.Add(B); return true; }
            if (E5Bats != null) { E5Bats.Bites++; E5Bats.BiteDmg += w.Dmg * RealmDmgK(w.Owner, B) / MathF.Max(.1f, B.St.Pow); }
            return false;
        }

        /// <summary>HookGuardHit 最前面: 母舰的血蝠撞上凡人兵的盾也穿过去(不打凡人); 撞上正道修士举的防御法宝交给血蝠契原来的挡法(BatGuardHit), 这里只记数。</summary>
        bool E5BatGuardPass(Actor B, Weapon w)
        {
            if (!w.Bat || !IsE5Swarm(w.Owner)) return false;
            if (!E5BatFoe(B)) return true;
            if (E5Bats != null) E5Bats.Blocked++;
            return false;
        }
    }
}
