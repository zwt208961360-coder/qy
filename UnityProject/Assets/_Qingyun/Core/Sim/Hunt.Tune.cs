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
        public static float ENRAGE_K = .25f, PHASE2_K = .6f;

        // ---- 移动 ----
        public static float WALK = 4.2f, WALK2 = 5.2f, RUN = 6.6f, TURN = .66f, TURN2 = .9f, TURN_RUN = 1.1f;
        /// <summary>未破围时不离谷心(诱饵)超过 LEASH 米。</summary>
        public static float LEASH = 40f;

        // ---- 招式(前摇 WIND / 冷却 CD / 伤害 DMG / 范围) ----
        public static float STOMP_WIND = 1.45f, STOMP_CD = 7f, STOMP_R = 16.5f, STOMP_DMG = 40f, STOMP_SAFE_H = 5f;
        public static float BREATH_WIND = 1.65f, BREATH_DUR = 2.4f, BREATH_CD = 13f, BREATH_LEN = 42f, BREATH_HALF = .46f, BREATH_TICK = 17f, BREATH_GAP = .45f, BREATH_SWEEP = .2f, BREATH_SWEEP2 = .33f;
        public static float TAIL_WIND = 1.15f, TAIL_CD = 6f, TAIL_R = 24f, TAIL_HALF = 1.3f, TAIL_DMG = 38f, TAIL_KB = 15f, TAIL_H = 14f;
        public static float THROW_WIND = 1.25f, THROW_CD = 7.5f, ROCK_SPEED = 34f, ROCK_R = 2.1f, ROCK_DMG = 42f, ROCK_SPLASH = 4.5f, ROCK_GRAV = 9f, THROW_MIN_H = 6f;
        public static float ROAR_WIND = 1.9f, ROAR_CD = 50f, ROAR_FIRST = 34f, ROAR_PUSH_R = 13f;
        public static int MINION_N = 3, MINION_CAP = 4;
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

        // ---- 邪道第四章(Rival) ----
        /// <summary>单次命中兽身/玄甲的伤害上限(结算倍率之前): 幽冥刺按最大气血比例结算, 对巨兽须封顶。</summary>
        public static float HIT_CAP_RIVAL = 600f;
    }
}
