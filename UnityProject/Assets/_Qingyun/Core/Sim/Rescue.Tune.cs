namespace Qingyun.Core
{
    /// <summary>
    /// 正道第五章「驰援 · 锁龙涧破阵」的数值(Sim.Rescue.cs)。只影响本关, 不动全局战斗公式。
    /// 平衡目标: 主角交给 AI(技能 .7)代打, 胜率 40%~60%(CoreTests/Tests/RescueBalanceTests.cs)。
    /// </summary>
    public static class RT
    {
        /// <summary>限时(秒): 到时锁龙阵合拢 = 失败。</summary>
        public static float TIME_LIMIT = 300f;
        /// <summary>阵罩半径(米)。</summary>
        public const float DOME_R = 135f;

        // ---- 阵眼 ----
        /// <summary>阵眼气血(五眼一样, 金眼不加倍)。阵眼没有护罩/减伤/回血: 一名结丹修士单独集火约 4~6 秒就碎(RescueTests.A_lone_jindan_breaks_an_unguarded_eye_in_seconds), 难点在守阵邪修让不让你轰。</summary>
        public static float EYE_HP = 520f;
        /// <summary>阵眼碰撞胶囊半径 / 高度。</summary>
        public const float EYE_R = 1.8f, EYE_H = 5.6f;
        /// <summary>碎眼反噬: 本眼残存守卫掉气血上限的比例。</summary>
        public static float BACKLASH_K = .3f;

        // ---- 阵法 ----
        /// <summary>阵震间隔 / 前摇(秒)。</summary>
        public static float PULSE_T = 24f, PULSE_WARN = 2.5f, PULSE_FIRST = 20f;
        /// <summary>阵震伤害 = 最大气血 × PULSE_HP_K × 阵力(落地者减半)。</summary>
        public static float PULSE_HP_K = .09f, PULSE_GROUND_K = .5f;
        /// <summary>抽灵: 每秒法力 × 阵力。</summary>
        public static float DRAIN = 1.6f;

        // ---- 守阵邪修 / 妖兽 ----
        /// <summary>每眼守阵邪修人数(含一名结丹执事; 金眼的执事即阵主厉枭) / 开场妖禽 / 妖禽上限。</summary>
        public static int KEEPERS = 3, BEASTS = 2, BEAST_CAP = 3;
        /// <summary>阵眼唤兽间隔(秒)。</summary>
        public static float SPAWN_T = 40f;
        /// <summary>AI 水平: 筑基守阵邪修 / 结丹执事 / 厉枭 / 妖禽。</summary>
        /// KEEPER_SKILL .9→.95(2026-12-05): 门派平衡把邪道雾内回法力 ×2.2 降到 ×1.4(Sim.MistLingK)后, 守阵邪修变弱, 主角不在场时同门 12 个种子里破阵 2 次; 提到 .95 后 12/12 仍破不了, 代打胜率 28%→25%。
        public static float KEEPER_SKILL = .95f, ELDER_SKILL = .9f, BOSS_SKILL = .95f, BEAST_SKILL = .5f;
        /// <summary>筑基守阵邪修的小境界(0 初期 .. 3 圆满; 最后一名再高一阶, 封顶圆满) / 结丹执事的小境界 / 厉枭的小境界。</summary>
        public static int KEEPER_STAGE = 2, ELDER_STAGE = 1, BOSS_STAGE = 3;
        /// <summary>雾都心法层数: 筑基守阵 / 结丹执事 / 厉枭(另修血煞诀二层; 4 层起是雾都高级心法: 破雾、破雾掌范围与威力大增)。
        /// 实测(N=40): 执事改 4 层胜率掉到 0~8%; 筑基守阵改圆满+九幽雾诀二层掉到约 25%。</summary>
        public static int KEEPER_GF = 3, ELDER_GF = 3, BOSS_GF = 4;
        /// <summary>筑基守阵邪修兼修的九幽雾诀层数(0 = 不修)。</summary>
        public static int KEEPER_JY = 0;
        /// <summary>每眼几名守阵是结丹执事(其余筑基; 人数仍是 KEEPERS)。</summary>
        public static int KEEPER_JD = 1;
        /// <summary>筑基守阵邪修带雾都本门的聚云与破雾掌。</summary>
        public static bool KEEPER_KIT = true;
        /// <summary>守卫 / 妖兽被拴在阵眼附近的半径。
        /// 射程翻倍(2026-12-05)后守阵拴绳 22 → 34: 同门停在离阵眼约 30 米(LEASH_ALLY)处, 剑气/破雾掌能飞 80 米, 从守阵够不着的地方就能把掌风砸进阵眼(多是朝聚云打的破雾掌连带打中雾里的阵眼);
        /// 守阵要能迎到 LEASH_ALLY 外沿。实测(主角不在场, 24 个种子): 22 米 → 同门自己破阵 6/24; 34 米 + 盯防 50 米 → 0/24。</summary>
        public static float LEASH_KEEPER = 34f, LEASH_BEAST = 30f;
        /// <summary>守阵邪修的盯防半径(离阵眼, 米): 此半径内的正道修士都会被当作目标(更远的只在他打自己时还手)。原为 LEASH_KEEPER + 8 = 30, 随射程翻倍放到 50。</summary>
        public static float KEEPER_WATCH = 50f;
        /// <summary>主角进到某眼此半径内, 守在该眼的邪修一齐改盯主角(集火来破阵的结丹; 妖禽不听号令)。</summary>
        public static float FOCUS_R = 40f;
        /// <summary>出阵截击: 主角飞进某眼此半径内, 该眼的筑基守阵邪修就离眼迎上去截他(结丹执事/厉枭坐镇不动)。0 = 不截击。</summary>
        public static float INTERCEPT_R = 50f;      // 开战点离最近的阵眼约 61 米: 再大就是一开场八名守阵一齐扑主角(实测 75 米 → 胜率 0%)

        // ---- 追杀(厉枭点将: 用的是原本守眼的血羽执事, 不另加人) ----
        /// <summary>点几人去追杀主角(含厉枭) / 碎了几眼厉枭就坐不住、点将追杀(≥6 = 不因碎眼出动)。</summary>
        public static int HUNTERS = 3, HUNT_EYES = 6;
        /// <summary>主角连续这么多秒不在任何一眼 FOCUS_R 内(躲在后面/站着不动) → 厉枭点将追杀他。</summary>
        public static float HUNT_IDLE_T = 30f;
        /// <summary>厉枭亲自出手(算在 HUNTERS 里)。</summary>
        public static bool HUNT_BOSS = true;

        // ---- 正道修士 ----
        public static float ALLY_SKILL = .58f, LEAD_SKILL = .72f, LIN_SKILL = .85f;
        /// <summary>离本队阵眼超过此距离就径直赶去; 只打阵眼此半径内的敌人。</summary>
        public static float LEASH_ALLY = 30f, TARGET_R = 34f;
        /// <summary>重新分队间隔(秒)。</summary>
        public static float REBAL_T = 3f;
        /// <summary>主角在某阵眼此半径内时算作该队战力。</summary>
        public const float HERO_NEAR = 40f;

        // ---- 开场 ----
        /// <summary>过涧航行 / 被拽落的时长(秒)。</summary>
        public const float VOYAGE_T = 38f, DESCENT_T = 5.5f;
    }
}
