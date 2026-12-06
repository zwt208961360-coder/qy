using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 正道第六章「酣战」观星楼 · 随军高功与护坛(设计见 Docs/SETTINGS_正道第六章·酣战.md 第五之四节)。
    // 正道: 龙虎坛高功(结丹, 符箓)随禁军出征, 一层东侧开局就摆着一座法坛(香火 1, 临时坛); 楼门一破他就进楼守坛, 开坛请护坛兵、雷兵, 用法扇和五雷符。
    //   玄岳护法(结丹, 武道)跟着高功: 敌人靠近高功、或冲着坛来就迎上去打, 没敌人时站在高功身边。
    //   禁军十骑(上不了楼梯)楼门一破就全进一层, 在高功身边围成半圈, 挡冲向坛和高功的人; 冲完回岗, 不往楼梯上挤。
    // 魔道: 默认守顶楼(霍蚀在楼顶转浑天仪干扰护国大阵, 远天斗法据此偏向邪道, 见 Sim.Guanxing.Sky.cs)。
    //   陆沉登上观星台、顶楼开打以后, 一旦「可能守不住」(霍蚀被迫撒手, 或顶楼战力比跌破 RaidRatio)持续 RaidSureT 秒, 就分出 RaidN 人直扑一层的高功(只出一波)。
    // 全部敌我同一套: 高功和护法是普通修士 AI(AiBrain, 带队修士的参数 MortalCadreAi), 拆坛、打高功走现有的 AiHitSite / 选目标逻辑。
    // 高功、护法不进 Gx.Cadre / Gx.Squad, 不算胜负。

    /// <summary>随军高功、护法、骑兵护坛与魔道出击的数值(静态字段: 离线可改)。标「建议」的都是替策划定的。</summary>
    public static class GxEscTune
    {
        /// <summary>法坛坛心(一层东侧, 楼门进来右手边)、朝向(坛面朝西: 站坛的人面对天井和楼门)。避开大柱、一层黑甲站位、禁军上楼的路线(梯在西南角)。</summary>
        public static Vec3 AltarAt = new Vec3(19, 0, -3);
        public const float AltarYaw = -MathF.PI * .5f;
        /// <summary>香火(建议 1 = 临时坛): 随军出征、阵前临时搭的坛, 不是自家宫观, 地方上没有香火供着。</summary>
        public static int Xiang = 1;
        /// <summary>高功的法宝配置(Sects.Templates["longhu"] 下标, 建议 3 =「无盾持符」: 不带玉盾, 兵马在前挡着; 法扇召将、五雷符照带。试过 2 =「单剑雷符」: 只剩一把剑, 高功常被引离坛前)。</summary>
        public static int PriestKit = 3;
        /// <summary>高功 / 护法: 小境界(1 = 结丹中期) / 技巧值(同魔道两名结丹, GxTune.LeaderSkill)。</summary>
        public static int PriestStage = 1, GuardStage = 1; public static float PriestSkill = .8f, GuardSkill = .8f;
        /// <summary>开局站位(门前广场, 禁军弓手身后)。</summary>
        public static Vec3 PriestSpawn = new Vec3(-9, 0, 141), GuardSpawn = new Vec3(-7.2f, 0, 142.4f);
        /// <summary>楼门破之前高功等在哪: 观星门没破 = 门外广场; 破了 = 外院楼门前。</summary>
        public static Vec3 StageOut = new Vec3(-6, 0, GuanxingPlan.CZ1 + 16), StageIn = new Vec3(-8, 0, 32);
        /// <summary>高功: 只打自己 PriestLeashR 米内(或正在打自己)的敌人; 在坛前 PriestTetherR 米的圈里作战; 楼外集结点的圈 StageTetherR 米。</summary>
        public static float PriestLeashR = 24f, PriestTetherR = 4f, StageTetherR = 6f;
        /// <summary>护法拴绳(建议): 只打高功 GuardLeashR 米内(或正在打自己)的敌人, 在高功身边 GuardTetherR 米的圈里迎敌。</summary>
        public static float GuardLeashR = 22f, GuardTetherR = 14f;
        /// <summary>骑兵护坛: 内圈 / 外圈半径(围在高功西侧半圈, 东边是坛和墙); 岗位拴绳(冲锋只在离岗 CavLeash + 20 米内发起)。</summary>
        public static float CavR1 = 6.5f, CavR2 = 9.5f, CavLeash = 10f;
        /// <summary>
        /// 魔道出击(建议): 顶楼开战后(陆沉到过观星台), 每 .5 秒看一次「可能守不住」= 霍蚀被迫撒手(不再转仪), 或顶楼战力比(魔道 / 正道) &lt; RaidRatio;
        /// 连续 RaidSureT 秒都这样就派 RaidN 人下楼直扑高功(只出一波; 鸦七优先, 其次三层那三人, 宁无归最后; 霍蚀不走; 气血低于 RaidMinHpK 的不派)。
        /// 出击的人只打高功身边 RaidLeashR 米内(或正在打自己)的人。战力 = 气血比例 × 境界权重(结丹 2、筑基 1、凡人 .1)。
        /// </summary>
        public static int RaidN = 2; public static float RaidRatio = 1.2f, RaidSureT = 2f, RaidLeashR = 10f, RaidMinHpK = .3f;
    }

    /// <summary>随军高功一行的状态(StartGuanxingFight 里新建)。</summary>
    public sealed class GxEscortState
    {
        public Actor Priest, Guard; public FlSite Altar;
        /// <summary>坛前站位点(高功守坛的地方)。</summary>
        public Vec3 Stand;
        /// <summary>高功进过一层 / 开场喊话已说 / 开坛喊话已说。</summary>
        public bool PriestIn, IntroSaid, AltarSaid;
        /// <summary>魔道出击: 进行中 / 已出过(只一波) / 正道已发觉; 出击时刻; 「守不住」累计秒数; 最近一次量的顶楼战力比(没量过 = 99)。</summary>
        public bool RaidOn, RaidDone, RaidSeen; public float RaidT = -1, LoseT, RaidChkT, Ratio = 99; public int RaidN;
        public readonly List<Actor> Raiders = new List<Actor>();
    }

    public partial class Sim
    {
        public GxEscortState GxEsc;
        public const string GxPriestName = "龙虎坛高功", GxGuardName = "玄岳护法";

        /// <summary>StartGuanxingFight 里(编制之后)调: 摆一层的法坛, 生成高功与护法; 远天斗法也在这里开始。</summary>
        void GxEscortStart()
        {
            var E = GxEsc = new GxEscortState();
            var a = GxEscTune.AltarAt;
            E.Altar = PlaceFuluAltar(new Vec3(a.X, GuanxingPlan.FloorY(1), a.Z), GxEscTune.AltarYaw, Team.Player, false, GxEscTune.Xiang, "观星楼");
            E.Stand = E.Altar.Pos;
            E.Priest = GxEscSpawn(GxPriestName, "longhu", GxEscTune.PriestStage, GxEscTune.PriestSkill, GxEscTune.PriestSpawn);
            E.Guard = GxEscSpawn(GxGuardName, "xuanyue", GxEscTune.GuardStage, GxEscTune.GuardSkill, GxEscTune.GuardSpawn);
            GxSkyStart();
        }

        /// <summary>生成一名随军结丹(同皇城 SpawnSiege 的做法: 门派默认配置、带队修士的 AI 参数, 敌我同一套)。Kind 保持 fighter(外观按门派配色)。</summary>
        Actor GxEscSpawn(string name, string sect, int stage, float skill, Vec3 at)
        {
            float gy = FloorAt(at.X, at.Z);
            var spec = new ActorSpec
            {
                Kind = "fighter", Name = name, Team = Team.Player, Realm = 2, Stage = stage, Evil = false, Fly = false, HbR = .44f, Look = sect,
                Loadout = Sects.LoadoutOf(sect), Gongfa = Sects.GongfaOf(sect, 2), X = at.X, Y = gy, Z = at.Z,
            };
            spec.Ai = MortalCadreAi(skill, spec.Loadout); spec.Loadout.Yudeng = false;
            var A = SpawnUnit(spec); Sects.Apply(A, sect, 2);
            if (sect == "longhu") A.Loadout = Sects.Template(sect, GxEscTune.PriestKit);      // 法宝多样化: 两名龙虎坛什长占了「五营兵马」「只召不符」, 高功取另一套(同门派 ≥3 人至少 3 种配置, FabaoVarietyTests)
            A.Loadout.Yudeng = false; A.Loadout.Piaoyao = false; EnsurePools(A); ApplyRealm(A); ResetActor(A);
            if (A.Ai != null) A.Ai.Monk = false;
            A.Pos = new Vec3(at.X, gy, at.Z); A.Yaw = MathF.PI; A.Fly = false; A.OnGround = true; UpdateBoxes(A);
            return A;
        }

        // ================= 走位(GxDrive 钩子) =================
        /// <summary>这个人的移动归随军这套管(高功 / 护法 / 出击扑高功的魔道修士)。</summary>
        bool GxEscortOwns(Actor A)
        {
            var E = GxEsc; if (E == null || Gx == null || FightKind != GxKind) return false;
            return A == E.Priest || A == E.Guard || E.Raiders.Contains(A);
        }

        /// <summary>返回 true = 本帧移动已在这里处理; false = 交给 AiBrain(拴绳、只打谁由 GxEscortTick 每帧写)。</summary>
        bool GxEscortNav(Actor A, float dt)
        {
            var E = GxEsc; var G = Gx; if (G.Won || A.Dead || A.Gone || G.Hero == null) return false;
            if (A == E.Priest) return GxPriestNav(A, dt);
            if (A == E.Guard) return GxGuardNav(A, dt);
            return GxRaidNav(A, dt);
        }

        bool GxDoorDown => Gx.Door == null || Gx.Door.State == StructState.Destroyed;
        bool GxGateDown => Gx.Gate == null || Gx.Gate.State == StructState.Destroyed;

        /// <summary>
        /// 高功: 开打前跟在陆沉身后(不出手, 免得提前惊动楼里); 开打后楼门没破 = 在楼外集结点作战(法扇、五雷符照用);
        /// 楼门一破(观星门也破了) = 经楼门进一层, 到坛前守着(之后交给 AiBrain: 有敌方修士进了坛的 40 米就开坛)。不上楼。
        /// </summary>
        bool GxPriestNav(Actor A, float dt)
        {
            var G = Gx; var E = GxEsc;
            if (!G.Alarm) return GxEscWalk(A, GxEscFollow(A, G.Hero.Pos, -7f, 9f), dt);
            int af = GxInFloor(A.Pos);
            if (af == 1) return false;
            if (af >= 2) return GxFlyRoute(A, dt, 1, E.Stand, 0f);      // 被打飞到楼上(不该发生): 经天井回一层
            if (!GxDoorDown) return false;
            if (A.Pos.Z > GuanxingPlan.CZ1 - 3f) return GxGateDown && GxEscWalk(A, GxEscGate(A.Pos, false), dt);      // 还在院墙外: 先穿观星门
            return GxFlyRoute(A, dt, 1, E.Stand, 0f);      // 外院 → 楼门 → 一层
        }

        /// <summary>护法: 开打前跟着高功; 之后与高功不在同一层就跟过去(穿观星门 / 楼门), 同层交给 AiBrain(拴在高功身边)。高功阵亡后就地守一层。</summary>
        bool GxGuardNav(Actor A, float dt)
        {
            var G = Gx; var Pr = GxEsc.Priest;
            if (Pr == null || Pr.Dead || Pr.Gone) return false;
            if (!G.Alarm) return GxEscWalk(A, Pr.Pos + new Vec3(1.8f, 0, 1.4f), dt);
            int af = GxInFloor(A.Pos), pf = GxInFloor(Pr.Pos);
            if (af == pf) return false;
            if (af == 0 && A.Pos.Z > GuanxingPlan.CZ1 - 3f) return GxGateDown && GxEscWalk(A, GxEscGate(A.Pos, false), dt);
            return GxFlyRoute(A, dt, pf, Pr.Pos, .5f);
        }

        /// <summary>出击的魔道修士: 与高功不在同一层就经天井 / 楼门飞过去(不等); 同层交给 AiBrain(只打高功身边的人)。高功倒了就收手, 交回小队的规则。</summary>
        bool GxRaidNav(Actor A, float dt)
        {
            var Pr = GxEsc.Priest;
            if (Pr == null || Pr.Dead || Pr.Gone) { GxRaidEnd(); return false; }
            int af = GxInFloor(A.Pos), pf = GxInFloor(Pr.Pos);
            return af != pf && GxFlyRoute(A, dt, pf, Pr.Pos, 0f);
        }

        /// <summary>直接走向 goal(不出手; 开打前跟队 / 穿门洞用)。飞着的贴低走。</summary>
        bool GxEscWalk(Actor A, Vec3 goal, float dt)
        {
            var d = goal - A.Pos; d.Y = 0; float l = d.Length;
            Vec3 mv = l > 1.5f ? d / l * MathF.Min(1f, l / 4f + .35f) : Vec3.Zero;
            if (A.Fly) mv.Y = MathUtil.Clamp((FloorAt(A.Pos.X, A.Pos.Z) + 1.5f - A.Pos.Y) * .4f, -1, 1);
            A.WantDash = false; A.WantLand = A.Fly;
            if (mv.X * mv.X + mv.Z * mv.Z > .01f) A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(mv.X, mv.Z), 1 - MathF.Exp(-dt * 6));
            A.Mv = mv; MoveActor(A, mv, false, dt);
            return true;
        }

        /// <summary>开打前跟队的站位: 陆沉身后偏一侧; 陆沉进了院墙而自己还在门外 = 在门外广场等。</summary>
        Vec3 GxEscFollow(Actor A, Vec3 h, float ox, float oz)
        {
            var g = new Vec3(h.X + ox, 0, h.Z + oz);
            if (A.Pos.Z > GuanxingPlan.CZ1 - 1 && g.Z < GuanxingPlan.CZ1 + 6) g.Z = GuanxingPlan.CZ1 + 6;
            g.X = MathUtil.Clamp(g.X, -GuanxingPlan.PlazaHX + 2, GuanxingPlan.PlazaHX - 2); g.Z = MathF.Min(g.Z, GuanxingPlan.PlazaZ1 - 2);
            return g;
        }

        /// <summary>穿观星门的路点: 先对准门洞, 再穿过去(inward = 往院里)。</summary>
        static Vec3 GxEscGate(Vec3 p, bool outward)
        {
            float cz = GuanxingPlan.CZ1;
            if (!outward) return MathF.Abs(p.X) > 3f && p.Z > cz + 1.5f ? new Vec3(0, 0, cz + 5) : new Vec3(0, 0, cz - 6);
            return MathF.Abs(p.X) > 3f && p.Z < cz - 1.5f ? new Vec3(0, 0, cz - 5) : new Vec3(0, 0, cz + 6);
        }

        /// <summary>出了拴绳圈往回走的路点: 隔着院墙走观星门, 进出楼走楼门(AiBrain 不懂墙)。</summary>
        Vec3 GxEscGo(Actor A, Vec3 goal)
        {
            float cz = GuanxingPlan.CZ1;
            bool aOut = A.Pos.Z > cz - 2f, gOut = goal.Z > cz - 2f;
            if (aOut != gOut && A.Pos.Y < GuanxingPlan.CWallH + 1) return GxEscGate(A.Pos, gOut);
            bool aIn = GuanxingPlan.InTower(A.Pos.X, A.Pos.Z, .9f), gIn = GuanxingPlan.InTower(goal.X, goal.Z, .9f);
            if (gIn && !aIn) return A.Pos.Z > GuanxingPlan.DoorOut.Z - 1 || MathF.Abs(A.Pos.X) > 2.6f ? GuanxingPlan.DoorOut : GuanxingPlan.DoorIn;
            if (aIn && !gIn) return MathF.Abs(A.Pos.X) > 2.6f || A.Pos.Z < GuanxingPlan.DoorIn.Z - 1 ? GuanxingPlan.DoorIn : GuanxingPlan.DoorOut;
            return goal;
        }

        static void GxEscTether(AiState ai, Vec3 c, float r, Vec3 v, Vec3 go) { ai.TetherC = c; ai.TetherR = r; ai.TetherV = v; ai.TetherGo = go; ai.TetherT = .5f; }

        /// <summary>楼门破之前高功的集结点。</summary>
        Vec3 GxEscStage() => GxGateDown ? GxEscTune.StageIn : GxEscTune.StageOut;

        // ================= 每帧(UpdateGuanxing 钩子) =================
        /// <summary>写高功 / 护法 / 出击者的「只打谁」和拴绳(AiBrain 读), 喊话; 判魔道出击。</summary>
        void GxEscortTick(float dt)
        {
            var E = GxEsc; var G = Gx; if (E == null || G == null) return;
            var Pr = E.Priest; bool pAlive = Pr != null && !Pr.Dead && !Pr.Gone;
            if (G.Alarm && !E.IntroSaid && pAlive) { E.IntroSaid = true; GxEscSay("gx_escort"); }
            if (pAlive && Pr.Ai != null)
            {
                var ai = Pr.Ai; ai.Leader = Pr; ai.LeashR = GxEscTune.PriestLeashR;
                if (GxInFloor(Pr.Pos) == 1) { E.PriestIn = true; GxEscTether(ai, E.Stand, GxEscTune.PriestTetherR, Vec3.Zero, GxEscGo(Pr, E.Stand)); }
                else if (G.Alarm) { var st = GxEscStage(); GxEscTether(ai, st, GxEscTune.StageTetherR, Vec3.Zero, GxEscGo(Pr, st)); }
                if (!E.AltarSaid && Pr.FlAltarOn && FixedSiteOf(Pr) == E.Altar) { E.AltarSaid = true; GxEscSay("gx_altar"); }
            }
            var W = E.Guard;
            if (W != null && !W.Dead && !W.Gone && W.Ai != null)
            {
                var ai = W.Ai;
                if (pAlive) { ai.Leader = Pr; ai.LeashR = GxEscTune.GuardLeashR; GxEscTether(ai, Pr.Pos, GxEscTune.GuardTetherR, new Vec3(Pr.Vel.X, 0, Pr.Vel.Z), GxEscGo(W, Pr.Pos)); }
                else { ai.Leader = null; if (GxInFloor(W.Pos) == 1) GxEscTether(ai, E.Stand, GxEscTune.GuardTetherR + 4f, Vec3.Zero, E.Stand); }
            }
            GxRaidTick(dt);
        }

        // ================= 骑兵护坛(GxAllyTask 钩子) =================
        /// <summary>
        /// 禁军骑兵(开打后、劈完观星门): 楼门、观星门都破了 → 全部经楼门进一层(只到一层, 不上楼梯), 在高功西侧围成两道半圈
        /// (高功不在一层时围着坛前), 岗位拴绳 CavLeash: 冲向坛和高功的人(正在打高功的修士、一层的黑甲兵)进了冲锋距离就冲, 冲完拨马回岗。
        /// 楼门没破时照旧: 守观星门内、楼门外。
        /// </summary>
        void GxCavTask(GxSoldier s, MortalUnit u, float dt)
        {
            var G = Gx; var E = GxEsc;
            if (E != null && GxDoorDown && GxGateDown)
            {
                s.Want = 1;
                if (s.Floor == 0 && GxClimb(s, u, dt)) return;
                var Pr = E.Priest; var c = Pr != null && !Pr.Dead && !Pr.Gone && GxInFloor(Pr.Pos) == 1 ? Pr.Pos : E.Stand;
                u.Post = GxCavPost(u.Slot, c, out u.PostYaw); u.Leash = GxEscTune.CavLeash; u.Near = 1.2f;
                s.Home = u.Post; return;
            }
            // 楼门没破(原来的守法): 一号位观星门内、二号位楼门外、三号位楼门外近处(没有随军高功时楼门破了进一层梯脚旁); 岗位 45 米内有敌就冲
            int k = u.Slot % 3; float sx = (u.Slot / 3) % 2 == 0 ? -1 : 1; u.Leash = 45;
            if (k == 2 && s.Floor == 0 && GxGateDown) { s.Want = 1; if (GxClimb(s, u, dt)) return; }
            u.Post = k == 0 ? new Vec3(sx * 5, 0, GuanxingPlan.CZ1 - 10) : k == 1 ? GuanxingPlan.DoorOut + new Vec3(sx * 6, 0, 6) : s.Floor >= 1 ? GuanxingPlan.StairPath(1)[0] + new Vec3(4 + sx * 2, 0, -5) : GuanxingPlan.DoorOut + new Vec3(sx * 3, 0, 9);
            s.Home = u.Post;
        }

        /// <summary>护坛骑兵的岗位: 双数号内圈、单数号外圈, 各五个点从南(楼门方向)经西(天井)到北排成半圈; 夹在楼里、让开天井。面朝外。</summary>
        static Vec3 GxCavPost(int slot, Vec3 c, out float yaw)
        {
            int i = ((slot % 10) + 10) % 10; bool outer = (i & 1) == 1; int j = i >> 1;
            float ang = MathF.PI * (.5f + j * .25f + (outer ? .125f : 0)), r = outer ? GxEscTune.CavR2 : GxEscTune.CavR1;
            var p = new Vec3(c.X + MathF.Cos(ang) * r, c.Y, c.Z + MathF.Sin(ang) * r);
            float lim = GuanxingPlan.TH - 2.5f, tx = GuanxingPlan.TC.X, tz = GuanxingPlan.TC.Z;
            p.X = MathUtil.Clamp(p.X, tx - lim, tx + lim); p.Z = MathUtil.Clamp(p.Z, tz - lim, tz + lim);
            if (GuanxingPlan.InAtrium(p.X, p.Z, -1.5f)) p.X = tx + (p.X >= tx ? 1 : -1) * (GuanxingPlan.AH + 2.5f);
            yaw = MathUtil.LookYaw(p.X - c.X, p.Z - c.Z);
            return p;
        }

        // ================= 魔道: 守顶楼, 守不住就出击扑高功 =================
        /// <summary>霍蚀此刻在转浑天仪(守着仪、没撒手)。远天斗法的干扰也看这个(Sim.Guanxing.Sky.cs)。</summary>
        public bool GxChanneling => Gx != null && Gx.Deputy != null && !Gx.Deputy.Dead && !Gx.Deputy.Gone && _gxHold.Contains(Gx.Deputy);

        /// <summary>顶楼(观星台)战力比 = 魔道 / 正道; 战力 = 气血比例 × 境界权重(结丹 2、筑基 1、凡人 .1)。兵马、幻影不算; 已出击的不算。正道没人在台上 = 99。</summary>
        public float GxSummitRatio()
        {
            float ev = 0, gd = 0; var E = GxEsc;
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i]; if (a.Dead || a.Gone || a.Phantom || IsFuluTroop(a) || GxInFloor(a.Pos) != 5) continue;
                if (E != null && E.Raiders.Contains(a)) continue;
                float w = (a.Realm >= 2 ? 2f : a.Realm == 1 ? 1f : .1f) * MathUtil.Clamp(a.Hp / MathF.Max(1, a.MaxHp), 0, 1);
                if (a.Team == Team.Enemy) ev += w; else gd += w;
            }
            return gd < .05f ? 99f : ev / gd;
        }

        void GxRaidTick(float dt)
        {
            var E = GxEsc; var G = Gx; var Pr = E.Priest;
            if (E.RaidOn)
            {
                if (Pr == null || Pr.Dead || Pr.Gone || G.Won) { GxRaidEnd(); return; }
                for (int i = E.Raiders.Count - 1; i >= 0; i--)
                {
                    var r = E.Raiders[i]; if (r.Dead || r.Gone) { E.Raiders.RemoveAt(i); continue; }
                    if (r.Ai != null) { r.Ai.Leader = Pr; r.Ai.LeashR = GxEscTune.RaidLeashR; }
                }
                if (E.Raiders.Count == 0) { E.RaidOn = false; return; }
                if (!E.RaidSeen)
                    foreach (var r in E.Raiders)
                        if (GxInFloor(r.Pos) == GxInFloor(Pr.Pos) && FlatDist(r.Pos, Pr.Pos) < 30f) { E.RaidSeen = true; GxEscSay("gx_raid_seen"); break; }
                return;
            }
            if (E.RaidDone || G.Won || Pr == null || Pr.Dead || Pr.Gone || G.Deputy == null || G.Deputy.Dead || G.MaxFloor < 5) return;
            E.RaidChkT -= dt; if (E.RaidChkT > 0) return; E.RaidChkT = .5f;
            E.Ratio = GxSummitRatio();
            bool shaky = !GxChanneling || E.Ratio < GxEscTune.RaidRatio;
            E.LoseT = shaky ? E.LoseT + .5f : 0;
            if (E.LoseT >= GxEscTune.RaidSureT) GxRaidStart();
        }

        /// <summary>派人出击(只一波): 鸦七优先, 其次三层那三人, 宁无归最后; 霍蚀留下转仪。</summary>
        void GxRaidStart()
        {
            var E = GxEsc; var G = Gx; var Pr = E.Priest; E.RaidDone = true;
            var pick = new List<Actor>();
            void Try(Actor a) { if (a != null && !a.Dead && !a.Gone && a != G.Deputy && a.Hp >= a.MaxHp * GxEscTune.RaidMinHpK && !pick.Contains(a) && pick.Count < GxEscTune.RaidN) pick.Add(a); }
            foreach (var q in G.Squad) if (q.Name == "鸦七") Try(q);
            foreach (var q in G.Ambush) Try(q);
            Try(G.Leader);
            if (pick.Count == 0) return;
            foreach (var a in pick)
            {
                E.Raiders.Add(a); _gxHold.Remove(a); _gxCover.Remove(a);
                if (a.Ai != null) { a.Ai.Leader = Pr; a.Ai.LeashR = GxEscTune.RaidLeashR; }
            }
            E.RaidOn = true; E.RaidN = pick.Count; E.RaidT = G.Elapsed;
            GxEscSay("gx_raid"); Events.Hint("魔道分兵下楼，直扑一层的龙虎坛高功！", 6);
        }

        /// <summary>出击收手(高功倒了 / 胜负已分): 交回小队的规则(跨层追陆沉)。</summary>
        void GxRaidEnd()
        {
            var E = GxEsc; if (E == null) return;
            foreach (var r in E.Raiders) if (r.Ai != null && r.Ai.Leader == E.Priest) r.Ai.Leader = null;
            E.Raiders.Clear(); E.RaidOn = false;
        }

        /// <summary>按 story6 的 key 排一段喊话(同 GxSay; 说话人不在场 / 已死的句子跳过)。</summary>
        void GxEscSay(string key)
        {
            var arr = Story6?.Bark(key); if (arr == null || arr.Count == 0) return;
            if (Script == null) Script = new List<ScriptedBark>();
            float t0 = FightT; foreach (var it in Script) if (!it.Done) t0 = MathF.Max(t0, it.T);
            int n = 0;
            foreach (var l in arr)
            {
                if (!string.IsNullOrEmpty(l.Who) && !SpeakerPresent(l.Who)) continue;
                Script.Add(new ScriptedBark { T = t0 + .2f + n++ * 2.8f, Who = l.Who, Text = l.Text });
            }
        }
    }
}
