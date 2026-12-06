using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>Wild: 不属任何一方的野兽(邪道第四章的撼山兕), 与两边都敌对、不计入胜负。</summary>
    public enum Team { Player, Enemy, Wild }
    /// <summary>防御法宝种类: 随身剑(sword) / 玉盾(jade) / 黑煞真气(qi)</summary>
    public enum DefKind { Sword, Jade, Qi }
    public enum WeaponKind { Sword, Wave }
    /// <summary>法宝状态机: 袖中(orbit) / 飞行(fly) / 召回(return) / 击落(down) / 闲置(idle, 仅剑气)</summary>
    public enum WState { Orbit, Fly, Return, Down, Idle }
    /// <summary>同一攻击法宝位的外观/规则: 飞剑(None) / 破雾云雾束 / 控水珠 / 破雾掌 / 金刚杵(心灯庙飞剑位) / 拈花指(心灯庙破雾位)</summary>
    public enum WStyle { None, Beam, Orb, Palm, Pestle, Finger }
    public enum GameMode { Title, Dialogue, Fight, Dead, Town, Wait, Map, End }

    public struct GongfaLv { public string Id; public int Lv; public GongfaLv(string id, int lv) { Id = id; Lv = lv; } }

    /// <summary>由境界/小境界/功法派生的战斗属性(calcStats 的 A.st)。</summary>
    public class Stats
    {
        public float Pow = 1, Spd = 1, Wspd = 1, SwordK = 1, WaterK = 1, MistK = 1, MistDur;
        public bool CanFly;
    }

    /// <summary>法宝位配置(不得超过 SLOTS: 主角能拿的才是敌人能拿的)。</summary>
    public partial class Loadout
    {
        public int Swords = 3;
        public bool Guard = true, Jade = true, Blink = true, Wave = true, Mist, Qi, Palm, Blood;      // Blood: 汲血(邪修专属神通)
        public int Orb, Pofog;

        public Loadout Clone() => (Loadout)MemberwiseClone();
        public bool HasDef(DefKind k) => k == DefKind.Sword ? Guard : k == DefKind.Jade ? Jade : Qi;
    }

    /// <summary>带耐久的物件(飞行法宝 / 防御法宝)。耐久越低: 伤害↓ 速度↓ 耗法力↑。</summary>
    public class Durable
    {
        public float Dur = 75, MaxDur = 75, HitT = -99, RepairT;
        public bool Broken;
        public string Name;
        public float Q => MathUtil.Clamp(Dur / MaxDur, 0, 1);
    }

    /// <summary>防御法宝对象(含碰撞几何, 由 Sim.UpdateGuardGeometry 每帧维护)。</summary>
    public class DefObj : Durable
    {
        public float K;                       // 升起程度 0..1
        public Vec3 C;                        // 中心
        public Vec3 Bd = new Vec3(1, 0, 0), A, B;   // 随身剑: 横向方向与线段端点
        public float R = .5f, Hl = 1.15f;     // 随身剑碰撞胶囊半径 / 半长
        public Vec3 F = new Vec3(0, 0, 1), Rg = new Vec3(1, 0, 0), Up2 = new Vec3(0, 1, 0);   // 玉盾局部坐标
        public float Pulse;                   // 黑煞: 被击中瞬亮
        public Vec3 Dir = new Vec3(0, 0, 1);  // 随身剑当前剑尖朝向(表现层用: 背剑/格挡/挥斩)
    }

    public class DefSet { public DefObj Shield, Jade, Qi; public DefObj Get(DefKind k) => k == DefKind.Sword ? Shield : k == DefKind.Jade ? Jade : Qi; }

    /// <summary>御剑控制状态(w.ctl)。</summary>
    public class CtlState
    {
        public float T, K = 1, Base, Py, Pp, Wh = 1, Ph, Sk = 1, Dm = 1;
        public Vec3 Up;
        public Actor Tgt;
        public Vec3 Err;
    }

    /// <summary>飞剑 / 控水珠 / 云雾束 / 剑气 / 破雾掌 的运行时对象。</summary>
    public class Weapon : Durable
    {
        public Actor Owner; public Team Team; public WeaponKind Kind; public int I;
        public WState State;
        public Vec3 Pos, Dir = new Vec3(0, 0, 1), Vel;
        public float Speed, Age, DownT, Life, Hl = .4f, R = .2f, Dmg, AtkPow = 1, VisualScale = 1; public bool Smart;
        public HashSet<Actor> Hit = new HashSet<Actor>();
        public bool Reflected;
        public Vec3 A, B;                     // 碰撞线段端点(segOf)
        public Weapon Target; public Actor TgtAct; public Vec3 TgtPos; public bool HasTgtPos;
        public float HomeT, Steer = 1;
        public float DetourT; public Vec3 DetourP; public bool DetourBl; public int DetourSide;      // 绕障结果缓存(Sim.Weapons Advance; 每 ~.08s 重算); DetourSide: 正在从哪一侧绕(+1 左 / -1 右, 防左右反复横跳)
        public float ShT, ShR; public Vec3 ShP; public bool ShBl, ShFlank, ShCounted; public int ShSide;      // 绕凡人盾面的缓存(Sim.MortalArms.cs ShieldDetour; 同上, 每 ~.08s 重算); ShFlank: 正绕向目标本人的侧面
        public bool Warned, Tint, SlowR, Passed;
        public bool Aimed;                    // 这次追踪中剑曾正对过目标(之后目标落到身后 = 飞过头, 不再回头追; Sim.Weapons Home)
        public CtlState Ctl;
        public WStyle Style;
        /// <summary>血蝠(Sim.NewFabao.cs): 一次性飞行物, 离开飞行状态即消散。</summary>
        public bool Bat;
        public bool IsBeam => Style == WStyle.Beam;
        public bool IsOrb => Style == WStyle.Orb;
        public bool IsPalm => Style == WStyle.Palm;
        public bool IsPestle => Style == WStyle.Pestle;
        public bool IsFinger => Style == WStyle.Finger;
        public bool Flying => State == WState.Fly;
    }

    /// <summary>云团(聚云)。</summary>
    public class Mist
    {
        public bool On, Live, Wd;
        public Vec3 C; public float R = 1, R2 = 1, Life, Max = 1, Age;
        public Actor Owner; public int Tier; public Team Team;
    }

    /// <summary>来袭威胁(computeThreats)。</summary>
    public class Threat { public Weapon W; public float Eta, Dist; public Vec3 Pos; public bool Blind; }

    /// <summary>AI 对某把来剑的防御计划记录。</summary>
    public class ThreatRec { public float T, React; public string Plan; public DefKind Kind; public float Trig; public bool Done, Perf; }

    /// <summary>AI 参数与内部状态(aiDef)。</summary>
    public partial class AiState
    {
        public float BloodChk; public float Skill = .7f; public bool Sense, CanFly; public float Want = 10, AtkMin = 1.8f, AtkMax = 3.2f, Aggr = 1, WaveP = .15f, DefP = 1;
        public string Prefer; public bool Cover, MistUse;
        public float BeamP, PalmP;
        public float Strafe = 1, StrafeT = 1, Dy, AtkT = 2; public int BurstN; public float BurstT;
        public Dictionary<Weapon, ThreatRec> Seen = new Dictionary<Weapon, ThreatRec>();
        public float GuardUntil; public bool WantFly; public float MistT = 5, CoverT = 1, CoverMistT;
        public Vec3 LastPos; public bool HasLast; public float LostT, CloudT, LockT, MeleeT;
        public float CtlT; public bool CtlInit;
        public Vec3 OrderMove; public float OrderT; public int Tactic; public float TacticT;
        public AiState Clone() { var c = (AiState)MemberwiseClone(); c.Seen = new Dictionary<Weapon, ThreatRec>(); return c; }
    }

    /// <summary>玩家排队的"神识辅助"动作(P.q)。</summary>
    public class QueuedAct { public string Act; public Weapon Tw; public float T; }

    /// <summary>战斗角色(玩家与 AI 同一结构: ACTORS 里的元素)。</summary>
    public partial class Actor
    {
        public int Id; public bool IsPlayer; public Team Team = Team.Enemy; public string Name = "", Kind = "";
        public int Realm, Stage; public Stats St = new Stats();
        public float Hp, MaxHp, Ling, MaxLing, Qi, MaxQi;
        public Vec3 Pos, Vel, Kb; public float Vy; public bool OnGround = true, Fly; public float Yaw;
        public float Invuln; public bool Dead; public float Hspeed; public bool Dashing;
        public Vec3 HbA, HbB, Chest; public float HbR = .38f;
        public List<Weapon> Swords = new List<Weapon>(), Waves = new List<Weapon>(), Orbs = new List<Weapon>(), Beams = new List<Weapon>(), Palms = new List<Weapon>();
        public float BeamCd, PalmCd, Bind, BindMax;
        public DefSet Def;
        public Vec3? GuardAim;
        public float MeleeCd, SlashT, SlashMax = .26f; public bool SlashHit = true; public float SlashYaw; public Vec3 SlashDir = new Vec3(0, 0, 1); public Actor SlashTgt;
        public int NPerfect, NBlock;
        public bool ShieldUp; public DefKind DefKind = DefKind.Sword; public float ShieldT = 9, ShieldCd, Grace, WaveCd, BlinkCd, SwordCd, CastT, Stagger, RecallSlow, QiHitT = -99, QiConv;
        public Weapon CtlW;
        public Vec3 Mv; public bool WantDash;
        public List<Threat> Threats = new List<Threat>(); public int NThr; public readonly List<Threat> ThreatPool = new List<Threat>();      // ComputeThreats 复用的 Threat 对象(只增不减)
        public Actor Target; public AiState Ai;
        public List<GongfaLv> Gongfa = new List<GongfaLv>();
        public float ManaLock; public bool Dry;
        public string Tag = "";
        public float MistCd; public Mist InMist; public bool Dis, Hid, Gone;
        public Loadout Loadout = new Loadout();
        public bool CloudBroken, WantLand, Mslow, Mheal, MFog, Evil, LowBark, Phase2;      // MFog: 化雾(雾都心法者在己方云里)
        public float WindT, NoManaT = -9, LowAltitudeWarnT;
        public float BloodT, BloodCd, BloodVictimT, BloodFxT; public Actor BloodTgt;      // 汲血: 施术剩余/冷却/被汲血剩余/特效计时/目标
        public float MergeT, MergeMax, MergeK = 1f; public Vec3 MergeDir; public HashSet<Actor> MergeHit = new HashSet<Actor>();
        public float BloodDashT; public Vec3 BloodDashDir;
        public Actor Lock;
        // 玩家专用
        public Vec3 CtlUp = new Vec3(0, 1, 0); public float CtlK = 1; public bool CtlBoost; public Weapon CtlLast;
        public bool ShieldHeld, JadeHeld, QiHeld; public QueuedAct Q; public float JumpBuf;
        public bool LmbDown, LmbHandled; public float LmbT;
        public bool SkillChargeHeld, SkillChargeArmed, SkillChargePaid, SkillChargePalm; public float SkillChargeT;
        /// <summary>玩家瞄准方向(镜头), 供防御法宝朝向/发射/锁定使用; AI 不用。</summary>
        public Vec3 AimDir = new Vec3(0, 0, -1);
        /// <summary>玩家输入快照(由控制层写入; AI 为 null)</summary>
        public PlayerInput Input = new PlayerInput();
        /// <summary>骨架倾斜(腾空前倾/侧倾), 视觉层可回填; 影响背剑点位置。</summary>
        public float LeanX, LeanZ;

        public bool IsAlly(Actor o) => o.Team == Team;
        public override string ToString() => $"{Name}#{Id}";
    }

    /// <summary>角色规格(生成用): makeActor 参数 + 阵容数据。</summary>
    public class ActorSpec
    {
        public string Kind = "", Name = "", Look = ""; public Team Team = Team.Enemy; public int Realm, Stage;
        public List<GongfaLv> Gongfa = new List<GongfaLv>(); public Loadout Loadout = new Loadout();
        public AiState Ai; public bool Evil; public float HbR = .38f; public bool IsPlayer;
        public float X, Y, Z; public bool Fly;
    }

    /// <summary>碰撞柱(场景障碍)。</summary>
    public struct Collider { public float X, Z, R, Y0, Y1; public Collider(float x, float z, float r, float y0, float y1) { X = x; Z = z; R = r; Y0 = y0; Y1 = y1; } }

    /// <summary>
    /// 世界环境: 地形高度/可走区域/碰撞柱/场景信息。默认平地; Unity 层可继承并覆写。
    /// </summary>
    public class WorldEnv
    {
        public List<Collider> Colliders = new List<Collider>();
        public List<Structure> Structures = new List<Structure>();
        public bool Destructible;
        public float FlyRadius = 118;
        public float SpawnX, SpawnZ = 6; public bool AirOnly; public string Kind = "plaza";
        /// <summary>飞行最低高度 / 地面单位低于此高度视为坠崖回出生点(山道、灵光寺地势低, 由场景放宽)。</summary>
        public float MinFlyY = -6, FallY = -9;
        public virtual float TerrainH(float x, float z) => 0;
        public virtual bool Walkable(float x, float z) => true;
        /// <summary>飞剑在袖口的位置与出袖方向(默认: 肩侧偏前, 方向=角色朝向)。</summary>
        public virtual void WeaponSlot(Weapon w, out Vec3 pos, out Vec3 dir)
        {
            var A = w.Owner; float s = (w.I % 2 == 0) ? 1 : -1;
            Vec3 fwd = new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw)), rg = new Vec3(MathF.Cos(A.Yaw), 0, -MathF.Sin(A.Yaw));
            // 倒悬三剑: 悬在背后两侧肩高, 由低到高错开, 出鞘时朝正前
            pos = A.Pos + new Vec3(0, 1.52f + w.I * .26f, 0) + rg * (s * (.34f + w.I * .06f)) - fwd * .34f;
            dir = fwd;
        }
    }
}




