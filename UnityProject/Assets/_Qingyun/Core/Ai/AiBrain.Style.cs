using System;

namespace Qingyun.Core
{
    public partial class AiState
    {
        /// <summary>true = 不套门派战斗风格(AiBrain.Style.cs), 保持通用 AI(测试对照 / 关卡特殊角色)。</summary>
        public bool NoStyle;
        /// <summary>本帧生效的门派风格(AiBrain.Sty*), 由 Think 每帧写入。</summary>
        public int Sty;
        /// <summary>风格旋钮(每帧由 StyleWant 写入, 无风格 = 1/1/0): 出手间隔倍率 / 剑气概率倍率 / 每轮飞剑额外把数。</summary>
        public float StyAtkK = 1, StyWaveK = 1; public int StyBurst;
        /// <summary>青云: 灌伤收割中(目标残血 / 护体真气被打破 / 法力枯竭)。</summary>
        public bool StyCommit;
        /// <summary>风雨楼: 幽冥刺出手后脱身的剩余秒数。</summary>
        public float StyRunT;
        /// <summary>雾都: 目标一直不进雾的累计秒数(超过 StyWuduPatience 就离雾前压)。</summary>
        public float StyIdleT; public bool StyLeave;
        /// <summary>雾都: 阵脚(自己的雾心 / 没雾时的接敌处)。</summary>
        public Vec3 StyAnchor; public bool StyHasAnchor;
        /// <summary>佛门: 当前护着的队友。</summary>
        public Actor StyWard;
    }

    /// <summary>
    /// 门派 AI 风格(按 Actor.Sect): 在通用 AI 之上调"想保持的距离 / 出手节奏 / 走位", 不改任何战斗公式。
    ///   青云(灌伤): 平时照常对攻、剑气多放(×1.3); 目标露破绽(残血 &lt;40% / 护体真气 &lt;10% / 法力枯竭)且自己法力 &gt;20% → 灌:
    ///                立刻出手(不等上轮间隔)、出手间隔 ×.55、每轮多 2 把飞剑、剑气再 ×1.5、御剑提前, 压到 8 米, 远于 16 米人剑合一扑上去。调息仍只在安全时用。
    ///                (平衡测试: 平时就贴到 9 米 / 加快出手 → 对心灯庙 1:19、法力被打空, 故只在破绽窗口灌)
    ///   风雨楼(打了就跑): 幽冥刺好了但法力不够蓄 → 少出手攒法力; 8–25 米蓄力(残血目标也用它收尾), 悬浮时目标跑远就遁过去;
    ///                    一出手就脱身(背向飘摇 + 遁 + 蛰伏甩锁定)5 秒/拉到 38 米, 冷却期间 20 米外游斗, 冷却剩 6 秒再压到 15 米。
    ///   雾都(阵地战): 守着自己的雾打: 平时站在雾的边沿(朝目标一侧), 残血/缺蓝/目标进雾 → 退到雾心(化雾减伤回血、控水减速来人), 不出雾追人;
    ///                目标 StyWuduPatience 秒都不靠近雾 → 离雾前压。起雾仍按通用规则(额外主动起雾在平衡测试里一边倒, 已去掉)。
    ///   佛门(保守控制 + 辅助): 有队友时站到最危险队友的侧后方(身后 4 米、偏一侧 3 米, 禅定罩罩得到; 不护正在护别人的和尚), 优先打正在打队友的敌人;
    ///                无队友时保持 14 米用镇心印/传灯手; 气血 &lt;35% 退到 24 米(有队友则躲到队友身后)。禅定: 罩内队友残血也撑。
    /// 不套风格: 无门派 / 玩家与玩家替身 / 幻影·傀儡·鸟妖 / 逃跑 / 林霜 / 第四章两关(围猎·邪道第四章) / 各关首领(塔主·护塔弟子·佛门首座·顾长风·血河老祖) / ai.NoStyle。
    /// </summary>
    public static partial class AiBrain
    {
        public const int StyNone = 0, StyQingyun = 1, StyFengyu = 2, StyWudu = 3, StyXindeng = 4;
        public const float StyQyWant = 13f, StyQyCommitWant = 8f, StyQyCommitHp = .4f, StyQyCommitLing = .2f, StyQyAtkK = 1f, StyQyCommitAtkK = .55f, StyQyWaveK = 1.3f;
        public const int StyQyCommitBurst = 2;
        public const float StyFyRunDur = 5f, StyFyRunDist = 38f, StyFyKiteWant = 20f, StyFyEngageWant = 15f, StyFyReengageCd = 6f, StyFyHoardAtkK = 2f;
        public const float StyWuduWant = 14f, StyWuduPatience = 9f, StyWuduLeash = 30f, StyWuduEdge = 1.15f, StyWuduHideHp = .45f, StyWuduHoldR = 12f;
        public const float StyXdWant = 14f, StyXdLowHp = .35f, StyXdRetreatWant = 24f, StyXdAtkK = 1f, StyXdWardR = 60f;
        /// <summary>
        /// 佛门护队友的站位(相对"被护的队友", 以"队友→其对手"为前方): 平时在队友身后 StyXdBackD 米、偏一侧 StyXdSideD 米(禅定罩半径 6 米内罩得到),
        /// 残血退到身后 StyXdLowBackD 米。2026-12-05 前是站到队友与敌人之间 3.5 米当盾, 3v3 里三个和尚挤在火线前 10 秒内被集火打光(见 Docs/BALANCE_门派房间.md)。
        /// 不写成 const: 平衡测试(SectRoomBalanceTests 的 QY_WHATIF=xdback=..)要临时改。
        /// </summary>
        public static float StyXdBackD = 4f, StyXdSideD = 3f, StyXdLowBackD = 7f;

        /// <summary>该角色本帧用哪种门派风格(StyNone = 通用 AI)。</summary>
        public static int StyleOf(Actor A, IWorldView w)
        {
            var ai = A.Ai; if (ai == null || ai.NoStyle || A.IsPlayer || A == w.Player || A.Phantom || ai.Flee) return StyNone;
            if (A.Kind == "puppet" || A.Kind == "lin" || A.Kind.EndsWith("_bird")) return StyNone;
            if (w is Sim s)
            {
                if (s.HuntOn || s.Evil4On || s.RescueOn || s.Evil5On) return StyNone;      // 第四/五章各关(围猎/邪四/锁龙峡救援/攻城): 剧本走位/平衡由关卡自己管
                if (A == s.TowerBoss || A == s.TowerWard || A == s.EvilMonk || A == s.PalaceBoss || A == s.Yuanying) return StyNone;      // 首领按关卡设计打
            }
            switch (A.Sect)
            {
                case "qingyun": return StyQingyun;
                case "fengyu": return StyFengyu;
                case "wudu": return StyWudu;
                case "xindeng": return StyXindeng;
                default: return StyNone;
            }
        }

        /// <summary>选目标的门派加权: 佛门优先正在打队友的敌人(×.6)。</summary>
        static float StyleTargetK(Actor A, Actor B)
        {
            if (A.Ai.Sty == StyXindeng && B.Target != null && B.Target != A && B.Target.Team == A.Team && !B.Target.Dead) return .6f;
            return 1f;
        }

        /// <summary>
        /// 每帧(HookThink 之后): 维护风格状态并给出想保持的距离; 写 ai.StyAtkK / StyWaveK / StyBurst / StyCommit。
        /// 返回新的 want; brawl 可被青云收割置 true。
        /// </summary>
        static float StyleWant(Actor A, AiState ai, Actor T2, IWorldView w, float want, float dt, ref bool brawl)
        {
            ai.StyAtkK = 1; ai.StyWaveK = 1; ai.StyBurst = 0; ai.StyCommit = false;
            if (ai.StyRunT > 0) ai.StyRunT = MathF.Max(0, ai.StyRunT - dt);
            int sty = ai.Sty; if (sty == StyNone) { ai.StyRunT = 0; ai.StyLeave = false; ai.StyWard = null; return want; }
            bool order = ai.TacticT > 0 && ai.Tactic != 0;
            switch (sty)
            {
                case StyQingyun:
                {
                    // 平时照常对攻(省着法力), 剑气多放; 破绽一露(残血 / 护体真气被打破 / 法力枯竭)就灌: 出手间隔大减、每轮多放飞剑、压近
                    ai.StyAtkK = StyQyAtkK; ai.StyWaveK = StyQyWaveK;
                    if (T2 != null && !T2.Dead && !T2.Phantom && !order && A.Hp > A.MaxHp * .25f && A.Ling > A.MaxLing * StyQyCommitLing
                        && (T2.Hp < T2.MaxHp * StyQyCommitHp || (T2.MaxQi > 0 && T2.Qi < T2.MaxQi * .1f) || T2.Dry || T2.Ling <= T2.MaxLing * .06f))
                    {
                        ai.StyCommit = true; ai.StyAtkK = StyQyCommitAtkK; ai.StyBurst = StyQyCommitBurst; ai.StyWaveK = StyQyWaveK * 1.5f;
                        ai.AtkT = MathF.Min(ai.AtkT, .3f); if (ai.CtlInit) ai.CtlT = MathF.Min(ai.CtlT, .6f);      // 破绽一露: 不等上一轮的出手间隔, 马上灌(飞剑连发 / 剑气 / 御剑)
                        return brawl ? want : MathF.Min(want, StyQyCommitWant);
                    }
                    return order || brawl ? want : MathF.Min(want, StyQyWant);
                }
                case StyFengyu:
                {
                    // 幽冥刺刚出手(FireYouming 把冷却置满) → 开始脱身
                    if (A.FyYoumingW != null && A.YoumingCd > Sim.YoumingCooldown - .5f && ai.StyRunT <= 0 && A.YoumingSt == 0) ai.StyRunT = StyFyRunDur;
                    if (ai.StyRunT > 0 && T2 != null && A.Chest.DistanceTo(T2.Chest) >= StyFyRunDist) ai.StyRunT = 0;
                    if (ai.StyRunT > 0) A.FyAiPiaoT = MathF.Max(A.FyAiPiaoT, .3f);      // 脱身中不让 AiFengyu 朝目标飘摇
                    if (order || brawl) return want;
                    bool ymReady = A.Loadout.Youming && A.YoumingSt == 0 && A.YoumingCd <= 0 && ai.StyRunT <= 0;
                    if (ymReady && A.Ling < A.MaxLing * (Sim.YoumingCostK + .12f)) ai.StyAtkK = StyFyHoardAtkK;      // 幽冥刺好了但法力不够蓄: 少出手攒法力
                    else if (ymReady && w is Sim S && T2 != null && !T2.Dead && !T2.Hid && !T2.Phantom && T2.Hp < T2.MaxHp * .5f && A.Stagger <= 0 && A.CtlW == null && w.Rng.Next() < dt * .7f)
                    {
                        // AiFengyu 只对半血以上的目标起手; 风格: 残血目标也用幽冥刺收尾(伤害按对方气血上限算)
                        float d = A.Chest.DistanceTo(T2.Chest);
                        if (d >= 8 && d <= 25 && S.StartYoumingCharge(A)) A.FyAiFireT = w.Rng.Range(.15f, 1.2f);
                    }
                    if (A.YoumingSt != 0) return MathF.Max(want, StyFyEngageWant);
                    if (A.Loadout.Youming && A.YoumingCd > StyFyReengageCd) return MathF.Max(want, StyFyKiteWant);      // 冷却中: 远处游斗
                    return StyFyEngageWant;      // 冷却快好: 压到蓄力距离
                }
                case StyWudu:
                    return order || brawl ? want : MathF.Max(want, StyWuduWant);
                case StyXindeng:
                {
                    ai.StyAtkK = StyXdAtkK;
                    if (order) return want;
                    if (A.Hp < A.MaxHp * StyXdLowHp) return MathF.Max(want, StyXdRetreatWant);
                    return MathF.Max(want, StyXdWant);
                }
            }
            return want;
        }

        /// <summary>风格是否接管本帧走位(邪道"雾内结阵"占位让路)。</summary>
        static bool StyleOwnsMove(AiState ai) => ai.Sty == StyFengyu && ai.StyRunT > 0 || ai.Sty == StyWudu || ai.Sty == StyXindeng && ai.StyWard != null;

        /// <summary>
        /// 门派走位(Think 算完通用走位之后调用, 玩家战术令 / 点名移动 / 破幽冥刺 / 误入敌雾时不调用)。
        /// </summary>
        static void StyleMove(Actor A, AiState ai, Actor T2, IWorldView w, IActorActions act, bool brawl, bool bloodReserve, float dt, ref Vec3 mv, ref InputFrame fr)
        {
            var S = w as Sim;
            switch (ai.Sty)
            {
                case StyQingyun:
                {
                    // 收割: 远了以身合剑扑上去(AiTacticalBlink 的"欺身"模式负责一路咬住、贴身收剑)
                    if (!ai.StyCommit || T2 == null || !A.Loadout.Blink || A.Evil || !InTether(ai, T2)) return;      // 带队修士不扑出本队跟随圈(AiBrain.Tether.cs)
                    float d = A.Chest.DistanceTo(T2.Chest);
                    if (d > 16f && d < 45f && ai.TbMode == 0 && A.MergeT <= 0 && A.BlinkCd <= 0 && A.MoveLockT <= 0 && A.Stagger <= 0 && AtkBlinkMana(A) && w.Time >= ai.TbNext && !T2.Hid && FoeCultivator(T2) && Reachable(A, T2.Chest, w))      // 遁完还有法力灌(AiBrain.Blink.cs AtkBlinkMana; 原先 22 + 两成就扑)
                    {
                        if (AiBlink(A, (T2.Chest - A.Chest).Normalized(), act, BkReap)) { fr.Blink = true; ai.TbMode = 2; ai.TbTgt = T2; ai.TbNext = w.Time + TbGap; }
                    }
                    return;
                }
                case StyFengyu:
                {
                    if (T2 == null) return;
                    if (A.YoumingSt != 0 && ai.StyRunT <= 0)
                    {
                        // 蓄力/悬浮中目标跑远了(正道见幽冥刺会散开): 遁过去压到 24 米内好出手
                        Vec3 to = new Vec3(T2.Pos.X - A.Pos.X, 0, T2.Pos.Z - A.Pos.Z); float dd = to.Length;
                        if (dd > 24f) { mv = to / dd; if (A.Fly) mv.Y = MathUtil.Clamp((T2.Pos.Y - A.Pos.Y) * .4f, -.6f, .6f); A.WantDash = A.Ling > A.MaxLing * .08f; }
                        return;
                    }
                    if (ai.StyRunT <= 0) return;
                    Vec3 away = new Vec3(A.Pos.X - T2.Pos.X, 0, A.Pos.Z - T2.Pos.Z);
                    away = away.LengthSq > 1e-4f ? away.Normalized() : -new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw));
                    Vec3 side = new Vec3(-away.Z * ai.Strafe, 0, away.X * ai.Strafe);
                    Vec3 dir = SafeFleeDir(A, (away + side * .35f).Normalized(), w, AvFoot * 1.5f);
                    mv = dir; if (A.Fly) mv.Y = MathUtil.Clamp((T2.Pos.Y + 3 - A.Pos.Y) * .4f, -1, 1);
                    A.WantDash = A.Ling > A.MaxLing * .1f;
                    if (S != null && A.Loadout.Piaoyao && A.PiaoT <= 0 && A.PiaoCd <= 0 && A.MoveLockT <= 0 && A.Stagger <= 0 && A.Ling > Sim.PiaoCost + 6 && dir.LengthSq > .01f)
                    { if (S.StartPiaoyao(A, dir, Sim.PiaoDist)) fr.Blink = true; }
                    return;
                }
                case StyWudu:
                {
                    if (T2 == null) { ai.StyIdleT = 0; ai.StyLeave = false; return; }
                    Mist own = null; float od = 1e9f;
                    for (int i = 0; i < w.Mists.Length; i++) { var m = w.Mists[i]; if (!m.On || m.Team != A.Team) continue; float d = m.C.DistanceTo(A.Chest); if (d < od) { od = d; own = m; } }
                    float dT = A.Chest.DistanceTo(T2.Chest);
                    bool hasMist = own != null && own.Live && od <= own.R + 25f;
                    // 目标迟迟不靠近(雾外 StyWuduLeash 米 / 阵脚外 20 米) → 离阵前压, 防止对峙到超时; 靠近了就重置
                    bool far = hasMist ? T2.Chest.DistanceTo(own.C) >= own.R + StyWuduLeash : dT > StyWuduWant + 20f;
                    if (far) ai.StyIdleT += dt; else ai.StyIdleT = MathF.Max(0, ai.StyIdleT - dt * 2);
                    if (ai.StyIdleT > StyWuduPatience) { ai.StyLeave = true; ai.StyHasAnchor = false; }
                    if (ai.StyLeave && dT < 20f) { ai.StyLeave = false; ai.StyIdleT = 0; }
                    // 起雾仍走通用"聚云"规则(被来剑锁定 / 气血 <60% / 每 12–15 秒且 22 米内): 平衡测试里额外主动起雾会让雾都一边倒(化雾减伤 + 雾中回血 + 盲射)
                    if (ai.StyLeave || brawl) return;      // 离阵前压 / 缠斗: 通用走位
                    if (!hasMist)
                    {
                        // 没有雾: 守住阵脚(接敌处 / 上一团雾的位置), 不追出 StyWuduHoldR 米
                        if (!ai.StyHasAnchor) { ai.StyHasAnchor = true; ai.StyAnchor = A.Pos; }
                        Vec3 fa = new Vec3(A.Pos.X - ai.StyAnchor.X, 0, A.Pos.Z - ai.StyAnchor.Z); float fl = fa.Length;
                        if (fl > StyWuduHoldR && mv.X * fa.X + mv.Z * fa.Z > 0)
                        {
                            Vec3 tt = new Vec3(T2.Pos.X - A.Pos.X, 0, T2.Pos.Z - A.Pos.Z); tt = tt.LengthSq > 1e-4f ? tt.Normalized() : Vec3.Zero;
                            mv = -fa / fl * .6f + new Vec3(-tt.Z, mv.Y, tt.X) * (.4f * ai.Strafe);      // 正往阵外追 → 回阵脚并横移
                        }
                        return;
                    }
                    ai.StyHasAnchor = true; ai.StyAnchor = own.C;
                    // 守雾: 平时站在雾的边沿(面向目标一侧, 进可攻退可守); 残血/缺蓝/目标进了雾 → 退到雾心(化雾减伤回血、控水减速来人)
                    Vec3 tf = new Vec3(T2.Pos.X - own.C.X, 0, T2.Pos.Z - own.C.Z); tf = tf.LengthSq > 1e-4f ? tf.Normalized() : new Vec3(0, 0, 1);
                    bool hide = A.Hp < A.MaxHp * StyWuduHideHp || A.Ling < A.MaxLing * .25f || T2.InMist == own;
                    float ang = (A.Id * 2.39996323f) % (MathF.PI * 2);
                    Vec3 hold = hide ? own.C + new Vec3(MathF.Cos(ang), 0, MathF.Sin(ang)) * (own.R * .3f) : own.C + tf * (own.R * StyWuduEdge);
                    Vec3 g = new Vec3(hold.X - A.Pos.X, 0, hold.Z - A.Pos.Z); float gl = g.Length;
                    mv = gl > 2.2f ? g / gl * (gl > 9f ? 1f : .6f) : new Vec3(-tf.Z * ai.Strafe, 0, tf.X * ai.Strafe) * .35f;
                    if (A.Fly) mv.Y = MathUtil.Clamp((own.C.Y - A.Pos.Y) * .4f, -.6f, .6f);
                    return;
                }
                case StyXindeng:
                {
                    var ward = PickWard(A, w); ai.StyWard = ward;
                    if (ward == null) return;
                    Actor foe = null; float fd = 1e9f;
                    for (int i = 0; i < w.Actors.Count; i++)
                    {
                        var B = w.Actors[i]; if (B.Dead || B.Gone || B.Team == A.Team || B.Phantom) continue;
                        float d = B.Chest.DistanceSq(ward.Chest) * (B.Target == ward ? .5f : 1f); if (d < fd) { fd = d; foe = B; }
                    }
                    if (foe == null) foe = T2; if (foe == null) return;
                    Vec3 to = new Vec3(foe.Pos.X - ward.Pos.X, 0, foe.Pos.Z - ward.Pos.Z); to = to.LengthSq > 1e-4f ? to.Normalized() : new Vec3(0, 0, 1);
                    bool low = A.Hp < A.MaxHp * StyXdLowHp;
                    Vec3 sd = new Vec3(-to.Z, 0, to.X) * ((A.Id & 1) == 0 ? 1f : -1f);      // 两个和尚护同一人时一左一右
                    Vec3 gp = ward.Pos + ward.Vel * .5f - to * (low ? StyXdLowBackD : StyXdBackD) + sd * (low ? 0f : StyXdSideD);      // 站队友侧后方(不挡在火线前), 残血躲到正后方(带一点提前量跟上)
                    Vec3 g = new Vec3(gp.X - A.Pos.X, 0, gp.Z - A.Pos.Z); float gd = g.Length;
                    mv = gd > 1.5f ? g / gd * MathF.Min(1f, .4f + gd / 4f) : new Vec3(-to.Z * ai.Strafe, 0, to.X * ai.Strafe) * .3f;
                    if (A.Fly) mv.Y = MathUtil.Clamp((ward.Pos.Y - A.Pos.Y) * .4f, -.5f, .5f);
                    A.WantDash = gd > 12f && A.Ling > A.MaxLing * .25f;
                    return;
                }
            }
        }

        /// <summary>敌方云团值不值得用破雾掌拆: 里面藏着敌人, 或自己陷在里面(空雾不拆, 免得被一团雾骗光法力)。</summary>
        static bool MistWorthPalm(Actor A, Mist m, IWorldView w)
        {
            if (A.InMist == m) return true;
            for (int i = 0; i < w.Actors.Count; i++) { var B = w.Actors[i]; if (B.InMist == m && B.Team != A.Team && !B.Dead && !B.Gone && !B.Phantom) return true; }
            return false;
        }

        /// <summary>佛门护谁: StyXdWardR 米内的队友里最危险的(缺血 + 被几个人盯着 + 有来招)。</summary>
        static Actor PickWard(Actor A, IWorldView w)
        {
            Actor best = null; float bs = -1;
            for (int i = 0; i < w.Actors.Count; i++)
            {
                var B = w.Actors[i]; if (B == A || B.Dead || B.Gone || B.Team != A.Team || B.Phantom || B.Kind == "puppet") continue;
                if (B.Chest.DistanceSq(A.Chest) > StyXdWardR * StyXdWardR) continue;
                if (B.Ai != null && B.Ai.Sty == StyXindeng && B.Ai.StyWard != null) continue;      // 不护"正在护别人"的和尚: 否则几个和尚互相躲到对方身后, 一路往后退
                float s = 1 - B.Hp / MathF.Max(1, B.MaxHp);
                for (int j = 0; j < w.Actors.Count; j++) { var E = w.Actors[j]; if (E.Target == B && E.Team != A.Team && !E.Dead) s += .5f; }
                if (B.NThr > 0) s += .3f;
                if (B == A.Ai.StyWard) s += .25f;      // 滞回: 不来回换人
                if (s > bs) { bs = s; best = B; }
            }
            return best;
        }
    }
}
