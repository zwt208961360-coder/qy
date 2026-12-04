namespace Qingyun.Core
{
    /// <summary>
    /// 正道第四章「围猎撼山兕」的数值(Sim.Hunt.cs 读取)。静态字段而非 const: 离线模拟/调参可在运行时改。
    /// 设计说明见 Docs/SETTINGS_正道第四章·围猎妖兽.md。时间单位秒, 距离单位米, 伤害为气血点数(经护体真气)。
    /// </summary>
    public static class HB
    {
        // ---- 体魄 ----
        /// <summary>兽身气血 / 每块玄甲气血。</summary>
        public static float BODY_HP = 5200f, PLATE_HP = 640f;
        /// <summary>兽身受伤倍率: 玄甲全在 ARMOR_K0, 每碎一块 +ARMOR_STEP(四块全碎 = 1)。</summary>
        public static float ARMOR_K0 = .2f, ARMOR_STEP = .2f;
        /// <summary>打在完好玄甲附近(玄甲中心 PLATE_SNAP 米内)的伤害记到玄甲上。</summary>
        public static float PLATE_SNAP = 3.4f;
        /// <summary>破甲踉跄秒数 / 踉跄时兽身受伤倍率。</summary>
        public static float STAGGER_T = 3.6f, STAGGER_K = 1.5f;
        /// <summary>困兽阵成: 兽身与玄甲受伤倍率 / 移动速度倍率 / 阵成时被锁链拽住的踉跄秒数。</summary>
        public static float FORM_DMG_K = 1.3f, FORM_SLOW = .6f, FORM_STAGGER_T = 4.5f;
        /// <summary>气血降到此比例开始破围(冲回兽穴)。</summary>
        public static float ENRAGE_K = .28f, PHASE2_K = .6f;

        // ---- 移动 ----
        public static float WALK = 4.2f, WALK2 = 5.2f, RUN = 6.6f, TURN = .66f, TURN2 = .9f, TURN_RUN = 1.1f;
        /// <summary>正道第四章破围奔逃速度倍率(HuntState.RunK; 邪道第四章自定)。平衡模拟(HuntBalanceTests, AI 代打技能 .7)定在 1.05(≈6.9 米/秒), 胜率约 50%。</summary>
        public static float RUN_K_HUNT = 1.05f;
        /// <summary>未破围时不离谷心(诱饵)超过 LEASH 米。</summary>
        public static float LEASH = 40f;

        // ---- 招式(前摇 WIND / 冷却 CD / 伤害 DMG / 范围) ----
        public static float STOMP_WIND = 1.45f, STOMP_CD = 7f, STOMP_R = 16.5f, STOMP_DMG = 40f, STOMP_SAFE_H = 5f;
        public static float BREATH_WIND = 1.65f, BREATH_DUR = 2.4f, BREATH_CD = 13f, BREATH_LEN = 42f, BREATH_HALF = .46f, BREATH_TICK = 17f, BREATH_GAP = .45f, BREATH_SWEEP = .2f, BREATH_SWEEP2 = .33f;
        public static float TAIL_WIND = 1.15f, TAIL_CD = 6f, TAIL_R = 24f, TAIL_HALF = 1.3f, TAIL_DMG = 38f, TAIL_KB = 15f, TAIL_H = 14f;
        public static float THROW_WIND = 1.25f, THROW_CD = 7.5f, ROCK_SPEED = 34f, ROCK_R = 2.1f, ROCK_DMG = 42f, ROCK_SPLASH = 4.5f, ROCK_GRAV = 9f, THROW_MIN_H = 6f;
        public static float ROAR_WIND = 1.9f, ROAR_CD = 50f, ROAR_FIRST = 34f, ROAR_PUSH_R = 13f;
        public static int MINION_N = 3, MINION_CAP = 4;
        /// <summary>
        /// 冲撞: 前摇(低头刨地, 前 CHARGE_LOCK 比例内跟着目标转身, 之后锁定方向) → 沿地面长条预警冲出 CHARGE_LEN 米(仇恨目标或正对兽首的地面目标)。
        /// 正面撞上(半宽 CHARGE_HW, 离地 CHARGE_H 以内)= CHARGE_DMG(结算前, 经护体真气): 筑基一撞濒死/毙命, 结丹去掉大半。
        /// 撞上巨岩/山壁/阵壁 = 自己失衡 CHARGE_WALL_T 秒(诱它撞岩是反制手段)。冲完喘息 CHARGE_REST 秒。
        /// </summary>
        public static float CHARGE_WIND = 1.35f, CHARGE_CD = 9f, CHARGE_LOCK = .6f, CHARGE_TURN = 2.4f, CHARGE_SPEED = 30f, CHARGE_LEN = 62f, CHARGE_HW = 5.2f, CHARGE_H = 9f,
            CHARGE_DMG = 190f, CHARGE_KB = 26f, CHARGE_REST = 1.4f, CHARGE_WALL_T = 3f, CHARGE_MIN = 14f, CHARGE_MAX = 75f;
        /// <summary>
        /// 跃扑: 伏身蓄力(前摇 LEAP_WIND, 前 LEAP_LOCK 比例内落点跟着目标走)→ 腾空 LEAP_AIR 秒(弧顶按目标离地高度, 最高 LEAP_MAX_H)→ 落地震波。
        /// 扑向: 离地 LEAP_FLY_H 以上的飞行者(天上也不安全), 或扎堆(LEAP_R×0.8 内 ≥3 人)的地面目标。
        /// 腾空途中兽身撞到的人 = LEAP_SWAT_DMG; 落地 LEAP_R 内、离地 LEAP_SAFE_H 以下 = LEAP_DMG(随距离衰减到一半)。落地后喘息 LEAP_REST 秒。
        /// </summary>
        public static float LEAP_WIND = 1.35f, LEAP_CD = 20f, LEAP_LOCK = .5f, LEAP_AIR = 1.1f, LEAP_MAX_H = 26f, LEAP_FLY_H = 6.5f, LEAP_MIN = 12f, LEAP_MAX = 55f,
            LEAP_R = 10f, LEAP_SAFE_H = 6f, LEAP_DMG = 50f, LEAP_SWAT_DMG = 65f, LEAP_REST = 1.2f;
        /// <summary>出招间隔(秒, 一阶段; 二阶段 ×GAP2_K)。</summary>
        public static float GAP_MIN = 1.6f, GAP_MAX = 2.8f, GAP2_K = .75f;

        // ---- 破围 ----
        public static float RAM_WIND = 1.25f, RAM_REST = 1.6f; public static int BARRIER_HITS = 5;
        public static float ESCAPE_R = 16f;

        // ---- 困兽旗 ----
        public static float FLAG_R = 46f, RING_R = 56f, PLANT_T = 8f, PLANT_T_PLAYER = 3.2f, PLANT_REACH = 3.6f, PLANT_SAFE = 24f, PLANT_HIT_LOSS = .35f;

        // ---- 仇恨 ----
        /// <summary>主角造成伤害的仇恨倍率(诱兽), 插旗者每秒附加仇恨, 仇恨每秒衰减比例。</summary>
        public static float THREAT_PLAYER_K = 1.7f, THREAT_PLANT = 26f, THREAT_DECAY = .1f;

        // ---- 盟友闪避 ----
        /// <summary>盟友察觉前摇的反应时间 = REACT0 + (1-技能)×REACT_SK + 随机(0~REACT_RND)。</summary>
        public static float REACT0 = .18f, REACT_SK = .85f, REACT_RND = .3f;
        /// <summary>同门气血低于 FALLBACK_K 时退到兽身 FALLBACK_R 米外喘息, 回到 FALLBACK_BACK 再上前。</summary>
        public static float FALLBACK_K = .35f, FALLBACK_BACK = .6f, FALLBACK_R = 34f, FALLBACK_T = 22f;

        // ---- 邪道第四章(Rival) ----
        /// <summary>单次命中兽身/玄甲的伤害上限(结算倍率之前): 幽冥刺按最大气血比例结算, 对巨兽须封顶。</summary>
        public static float HIT_CAP_RIVAL = 600f;
    }
}
