using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 动作接口: 玩家控制器、AI 大脑、测试、Net 层(服务器按输入帧执行)共用同一套动作函数。
    /// 对应 game.js 的 fireSword / fireWave / raiseGuard / blinkActor / castMist / meleeSlash / ctlStart / qiChannel / cloudCast。
    /// 返回 true 表示动作真的执行了(法力/冷却/装备检查都通过)。
    /// </summary>
    public interface IActorActions
    {
        /// <summary>发剑(beam=true: 神通破雾)。point=瞄准点; tgtAct=追踪角色; interceptW=拦截来剑。</summary>
        bool FireSword(Actor a, Vec3? point, Actor tgtAct, Weapon interceptW, bool beam);
        /// <summary>剑气 / 破雾掌(palm=true)</summary>
        bool FireWave(Actor a, Vec3 point, Actor tgtAct, bool palm);
        bool RaiseGuard(Actor a, DefKind kind);
        /// <summary>放下防御法宝, 进入统一冷却 GUARD_CD</summary>
        void LowerGuard(Actor a);
        /// <summary>战术位移动作；邪修转为血遁，玩家转为以身合剑。</summary>
        bool Blink(Actor a, Vec3 dir);
        bool CastMist(Actor a, Vec3? at);
        /// <summary>汲血(邪修专属): 远程锁定 tgt 吸取其血液</summary>
        bool StartBlood(Actor a, Actor tgt);
        bool MeleeSlash(Actor a);
        /// <summary>御剑(精细控制法宝)起手</summary>
        bool CtlStart(Actor a, Actor tgt);
        void CtlStop(Weapon w, bool home);
        /// <summary>法力→护体真气转化(每帧调用)</summary>
        bool QiChannel(Actor a, float dt);
        /// <summary>聚云腾空(耗 5 法力)</summary>
        bool CloudCast(Actor a);
        void BreakCloud(Actor a);
    }

    /// <summary>AI 看到的世界(只读查询 + 少量缓存刷新)。Sim 实现之; 测试可伪造。</summary>
    public interface IWorldView
    {
        Tuning T { get; }
        IRng Rng { get; }
        float Time { get; }
        GameMode Mode { get; }
        bool AirOnly { get; }
        WorldEnv Env { get; }
        Actor Player { get; }
        IReadOnlyList<Actor> Actors { get; }
        int GongfaLv(Actor a, string id);
        bool CanMistCast(Actor a);
        /// <summary>青云弟子的 X 是调息而不是聚云。</summary>
        bool UsesTiaoxi(Actor a);
        /// <summary>X 键: 0 聚云 / 1 调息 / 2 禅定(心灯庙) / 3 蛰伏(风雨楼)。</summary>
        int XSkill(Actor a);
        bool CanSee(Actor obs, Actor tgt);
        bool SenseOK(Actor obs, Actor tgt);
        Actor NearestOpp(Team team, Vec3 from);
        /// <summary>场上的云团(邪道结阵、化雾用)</summary>
        Mist[] Mists { get; }
        Actor MeleeTarget(Actor a, float range);
        void ComputeThreats(Actor a);
        /// <summary>从 barks 里随机取一句喊话(战斗中; force 忽略全局 5 秒冷却)</summary>
        bool BarkKey(string key, bool force);
    }

    /// <summary>
    /// 玩家输入快照(Unity 输入层/Net 客户端每帧填写)。键位同网页:
    /// WASD 移动, Space 升, C 降, Shift 遁, 3 转真气; 方向键转御剑/视角。
    /// </summary>
    public class PlayerInput
    {
        public bool Forward, Back, Left, Right, Up, Down, Dash;
        public bool ArrowLeft, ArrowRight, ArrowUp, ArrowDown;
        /// <summary>按住 3: 法力→真气</summary>
        public bool QiChannel;
        /// <summary>镜头 yaw/pitch(弧度)与镜头位置(锁定/瞄准用)</summary>
        public float CamYaw, CamPitch = -.14f; public Vec3 CamPos;
        /// <summary>鼠标刚动过后的剩余秒数(cam.mt): >0 时锁定软追踪不干预</summary>
        public float CamMt;
    }

    /// <summary>
    /// AI/控制器每帧的决策结果(输入帧): 移动向量 + 本帧触发的动作标记。
    /// AI 通过 IActorActions 执行动作, 同时在帧里记录, 便于日志/联机同步/测试断言。
    /// </summary>
    public struct InputFrame
    {
        public Vec3 Move; public bool Dash; public float Yaw; public bool WantLand;
        public bool Sword, Wave, Palm, Beam, Blink, Mist, Melee, CtlStart, QiChannel, CloudCast, LockOn, LockOff, Blood;
        public DefKind? Guard;
        public bool AnyAction => Blood || Sword || Wave || Palm || Beam || Blink || Mist || Melee || CtlStart || QiChannel || CloudCast || Guard.HasValue;
    }
}
