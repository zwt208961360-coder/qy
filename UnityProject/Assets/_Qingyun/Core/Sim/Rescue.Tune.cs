namespace Qingyun.Core
{
    /// <summary>
    /// 正道第五章「驰援 · 锁龙涧破阵」的数值(Sim.Rescue.cs)。只影响本关, 不动全局战斗公式。
    /// 平衡目标: 主角交给 AI(技能 .7)代打, 胜率 40%~60%(CoreTests/Tests/RescueBalanceTests.cs)。
    /// </summary>
    public static class RT
    {
        /// <summary>限时(秒): 到时锁龙阵合拢 = 失败。五眼全碎(破阵)后计时停, 不再合拢。</summary>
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
        /// <summary>每眼守阵邪修人数(含一名结丹执事; 金眼的执事即阵主厉枭) / 开场妖禽 / 妖禽上限。
        /// 妖禽 2/3 → 3/4(2026-12-06, 飞舟改分部件楼船那一轮): 挂机测试扩到 40 个种子后, 改版前就有「主角不在场同门破阵」4/40; 船员与床弩上船后同门站位散开仍有 1/40 破阵、1/40 挂机主角拖过 90 秒。
        /// 实测(N=40): 妖禽 3/4 → 挂机 40/40 战死、不在场 40/40 破不了; 代打胜率 43% → 35%。只改妖禽(3/3 或 2/4)各自仍有 1~2 个种子破阵; 阵震 .09→.12 胜率掉到 17%。</summary>
        public static int KEEPERS = 3, BEASTS = 3, BEAST_CAP = 4;
        /// <summary>阵眼唤兽间隔(秒)。</summary>
        public static float SPAWN_T = 40f;
        /// <summary>AI 水平: 筑基守阵邪修 / 结丹执事 / 厉枭 / 妖禽。</summary>
        /// KEEPER_SKILL .9→.95(2026-12-05): 门派平衡把邪道雾内回法力 ×2.2 降到 ×1.4(Sim.MistLingK)后, 守阵邪修变弱, 主角不在场时同门 12 个种子里破阵 2 次; 提到 .95 后 12/12 仍破不了, 代打胜率 28%→25%。
        public static float KEEPER_SKILL = .95f, ELDER_SKILL = .9f, BOSS_SKILL = .95f, BEAST_SKILL = .5f;
        /// <summary>筑基守阵邪修的小境界(0 初期 .. 3 圆满; 最后一名再高一阶, 封顶圆满) / 结丹执事的小境界 / 厉枭的小境界。</summary>
        /// ELDER_STAGE 1→2(2026-12-06): 五行 AI 改为「有对策才摄」后, 敌方(妖禽、守阵)不再整局摄土立墙, 主角不在场时同门自己破阵 1~3/40(换哪种五行改法都在这个数上下, 一次都不摄也是 1/40);
        /// 实测(N=40 挂机 / N=20 代打): 结丹执事 中期→后期 → 不在场 40/40 破不了, 代打 30%; 守阵 AI .95→1 或筑基守阵圆满仍各有 1~2 个种子破阵; 守阵兼修九幽雾诀二层 40/40 但代打掉到 10%。
        public static int KEEPER_STAGE = 2, ELDER_STAGE = 2, BOSS_STAGE = 3;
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
        /// <summary>主角连续这么多秒不在任何一眼 FOCUS_R 内(躲在后面/站着不动) → 厉枭点将追杀他。
        /// 30 → 25(2026-12-06, 飞舟改分部件楼船那一轮): 妖禽 3/4 后挂机仍有 1/40(种子 5182)主角靠船员护着拖到 110 秒; 改 25 后挂机 40/40 在 90 秒内战死、不在场 40/40 破不了阵, 代打胜率 32%(13/40)。</summary>
        public static float HUNT_IDLE_T = 25f;
        /// <summary>厉枭亲自出手(算在 HUNTERS 里)。</summary>
        public static bool HUNT_BOSS = true;

        // ---- 破阵之后(五眼全碎: 阵崩震荡, 然后接着打; 2026-12-06 策划: 「驰援破阵不是结束, 所有邪修震荡 2 秒然后继续打」) ----
        /// <summary>阵崩震荡: 破阵那一刻场上所有邪修(厉枭、血羽执事、守阵邪修)不能行动的秒数(硬直 + 定身 + 禁身法)。噬灵鹫是妖禽, 不受。</summary>
        public static float ROUT_STUN = 2f;
        /// <summary>破阵后不再按眼拴人: 双方离自己要打的人超过此距离(米)就径直扑过去, 近了交给常规 AI。</summary>
        public static float ROUT_CLOSE = 30f;

        // ---- 正道修士 ----
        public static float ALLY_SKILL = .58f, LEAD_SKILL = .72f, LIN_SKILL = .85f;
        /// <summary>离本队阵眼超过此距离就径直赶去; 只打阵眼此半径内的敌人。</summary>
        public static float LEASH_ALLY = 30f, TARGET_R = 34f;
        /// <summary>重新分队间隔(秒)。</summary>
        public static float REBAL_T = 3f;
        /// <summary>主角在某阵眼此半径内时算作该队战力。</summary>
        public const float HERO_NEAR = 40f;

        // ---- 飞舟「青鸾号」(部件表 RescueShipPlan, 玩法 Sim.RescueShip.cs; 部件耐久写在 RescueShipPlan 顶部) ----
        /// <summary>护舟凡人十人队的编成(用户定的编制: 十人一队、一名筑基队正): 床弩手 / 弓手 / 刀盾 / 长枪。兵种数值同观星楼、皇城(GxTune), 不另调。</summary>
        public static int SHIP_CREW_BALLISTA = 4, SHIP_CREW_ARCHER = 3, SHIP_CREW_SHIELD = 2, SHIP_CREW_SPEAR = 1;
        /// <summary>护舟队正(青云筑基): 小境界 / 心法层数 / AI 水平(同观星楼、皇城的什长: MortalCadreAi)。</summary>
        public static int SHIP_CAPT_STAGE = 1, SHIP_CAPT_GF = 2; public static float SHIP_CAPT_SKILL = .6f;
        /// <summary>桅上望斗有人瞭望时床弩认敌的距离(米; 床弩射程 85)。两根桅都断了只剩凡人目力 MortalTune.Sense(55)。</summary>
        public static float SHIP_SENSE_MAST = 85f;
        /// <summary>船员离岗多远就不再追(米; 不下船)。</summary>
        public static float SHIP_CREW_LEASH = 6f;
        /// <summary>灵核气血(舱底中段, 不走 AI 的 Actor; 没有护罩、不回血) / 炸裂半径 / 炸裂伤害(半径内敌我都挨, 先由护体真气吸收)。</summary>
        public static float SHIP_CORE_HP = 420f, SHIP_CORE_BLAST_R = 7f, SHIP_CORE_BLAST_DMG = 40f;
        /// <summary>灵核碎了床弩的灵力绞盘停转, 改手摇上弦: 每发多花的秒数(GxTune.BallistaCd 之外)。</summary>
        public static float SHIP_HAND_CD = 8f;
        /// <summary>血羽会分兵登船: 每批几名筑基守阵邪修 / 开战多少秒后或床弩射中守阵邪修几次就派第一批 / 一批打光后隔多久再派。0 人 = 不登船。</summary>
        public static int BOARDERS = 2, BOARD_HITS = 3; public static float BOARD_T = 45f, BOARD_CD = 50f;

        // ---- 开场 ----
        /// <summary>过涧航行 / 被拽落的时长(秒)。</summary>
        public const float VOYAGE_T = 38f, DESCENT_T = 5.5f;
    }
}
