using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// AI 决策(纯逻辑, 对应 game.js aiThink/aiDefend/pickDefense/pickTarget)。
    /// 输入: 角色 + IWorldView(只读世界) ; 动作通过 IActorActions 执行(与玩家同一套函数), 返回 InputFrame(移动向量 + 本帧触发的动作)。
    /// AI 与玩家同规则: 区别只在"怎么决策": 反应时间随 skill, 精防定时误差随 (1-skill), 看不见(云雾)就找不到目标。
    /// 技能表: 林霜 .9 / 魇雾真人 .9 / 血影 .7 / 鬼手 .65 / 赵凌 .75 / 傀儡 .1 (见 Rosters)。
    /// </summary>
    public static partial class AiBrain
    {
        /// <summary>选目标: 最近的可见敌人; 偏好目标 ×.45, 当前目标 ×.8(滞回)。</summary>
        public static Actor PickTarget(Actor A, IWorldView w)
        {
            var pref = A.Ai.Prefer; Actor best = null; float bs = 1e12f;
            var lead = A.Ai.Leader; if (lead != null && (lead.Dead || lead.Gone)) lead = null; float leash2 = A.Ai.LeashR * A.Ai.LeashR;      // 跟班(沈砚): 只打领头人身边或正在打自己的敌人
            var list = w.Actors;
            bool cultFirst = false;      // 修士先打修士(MortalTune.CultFirstR): 主角与凡人兵不受限; 范围内看得见敌方修士就不挑凡人
            if (!A.IsPlayer && A.Kind != "player" && !Sim.IsMortalSoldier(A))      // 代打的主角(IsPlayer 临时关掉)也按玩家算
            {
                float cr2 = MortalTune.CultFirstR * MortalTune.CultFirstR;
                for (int i = 0; i < list.Count && !cultFirst; i++)
                {
                    var B = list[i]; if (B.Dead || B.Gone || B.Phantom || B.Team == A.Team || Sim.IsMortalSoldier(B) || B.Chest.DistanceSq(A.Chest) > cr2) continue;
                    if (lead != null && B.Target != A && B.Chest.DistanceSq(lead.Chest) > leash2) continue;
                    if (w.CanSee(A, B)) cultFirst = true;
                }
            }
            for (int i = 0; i < list.Count; i++)
            {
                var B = list[i]; bool exposed = B.PanshuTgt == A && B.PanshuT > 0;      // 判书: 被标记的人看得见下判书的人(Sim.NewFabao.cs)
                if (B.Dead || B.Gone || B.Team == A.Team || (cultFirst && Sim.IsMortalSoldier(B)) || !(exposed || w.CanSee(A, B))) continue;
                if (lead != null && B.Target != A && B.Chest.DistanceSq(lead.Chest) > leash2) continue;
                if (B.Phantom && B.Chest.DistanceSq(A.Chest) > 36) continue;      // 羽灯鸟妖: 只有扑到身边(6 米内)才会被当作目标(吸引火力)
                float s = B.Chest.DistanceTo(A.Chest);
                if (pref != null && B.Kind == pref) s *= .45f; if (B == A.Target) s *= .8f; if (exposed) s *= .6f;
                if (A.Ai.Sty != StyNone) s *= StyleTargetK(A, B);      // 门派风格: 佛门优先打正在打队友的敌人(AiBrain.Style.cs)
                if (s < bs) { bs = s; best = B; }
            }
            return best;
        }

        /// <summary>该防御法宝已装备、未损毁, 且法力够一次格挡</summary>
        public static bool DefReady(Actor A, DefKind kind, Weapon w, Tuning T)
        {
            if (!A.Loadout.HasDef(kind)) return false; var o = A.Def.Get(kind); if (o.Broken) return false;
            return A.Ling > w.Dmg * T.FabOf(kind).BlockK * Sim.CostK(o.Q) + 3;
        }

        /// <summary>
        /// 选防御法宝: 随身剑独有精防/反震且挡剑损敌法宝 → 对付单把飞剑(技能够)优先用它;
        /// 剑气/破雾掌(重击要减伤)、多把齐至、侧后来袭 → 玉盾/黑煞真气(稳挡·全向)。
        /// </summary>
        static readonly DefKind[] OrdWave = { DefKind.Jade, DefKind.Qi, DefKind.Sword }, OrdFrontSk = { DefKind.Sword, DefKind.Jade, DefKind.Qi },
            OrdFront = { DefKind.Jade, DefKind.Sword, DefKind.Qi }, OrdSide = { DefKind.Qi, DefKind.Jade, DefKind.Sword };      // 防御法宝优先顺序(不每次 new)
        public static DefKind? PickDefense(Actor A, Threat th, int nClose, bool allowSword, Tuning T)
        {
            var w = th.W; Vec3 dv1 = w.Pos - A.Chest, dv2 = new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw));
            bool front = dv1.AngleTo(dv2) < .87f && nClose < 2; float sk = A.Ai != null ? A.Ai.Skill : .7f;
            DefKind[] order = w.Kind == WeaponKind.Wave ? OrdWave : front && sk >= .4f ? OrdFrontSk : front ? OrdFront : OrdSide;
            foreach (var k in order) { if (k == DefKind.Sword && !allowSword) continue; if (DefReady(A, k, w, T)) return k; }
            return null;
        }

        /// <summary>
        /// 举盾类防御的基础概率(skill→概率): 低技能几乎不防, ≥.7 约 70~80%。
        /// </summary>
        public static float DefendBase(float sk) => sk < .25f ? .05f : sk < .7f ? .05f + MathF.Pow((sk - .25f) / .45f, 1.4f) * .62f : MathF.Min(.8f, .7f + (sk - .7f));

        static void AiDefend(Actor A, AiState ai, float sk, IWorldView w, IActorActions act, ref InputFrame fr)
        {
            var T = w.T; var rng = w.Rng; float now = w.Time;
            bool low = A.Hp < A.MaxHp * .4f;
            TetherBlinkTick(A, ai, now);      // 带队修士截短的防御遁法: 到点收遁(AiBrain.Tether.cs)
            float pDef = MathUtil.Clamp(DefendBase(sk) * ai.DefP * (ai.Cover ? 1.1f : 1) + (low && sk >= .25f ? .15f : 0), 0, .95f);      // 气血<40% 更保守
            for (int i = 0; i < A.NThr; i++)
            {
                var th = A.Threats[i]; var wp = th.W; if (th.Blind) continue;
                if (w is Sim bs && bs.BarrierStops(wp, A.Chest)) continue;      // 罩子挡得住的来剑(皇城护城大阵挡邪道法宝): 不举盾、不遁
                if (!ai.Seen.TryGetValue(wp, out var rec))
                {
                    rec = new ThreatRec { T = now, React = .06f + (1 - sk) * .28f + rng.Range(0, .05f) }; ai.Seen[wp] = rec;
                }
                if (rec.Plan == null && now - rec.T >= rec.React)
                {
                    // 邪修血遁要付最大气血 8%: 只为躲护体真气挡不住、且比这 8% 更痛的一击而遁(原先见剑就遁, 1v1 一局自损约半管血)
                    // 正道人剑合一(起手 22 法力 + 途中每秒 9, 一次约 34): 只为盾挡不住的重招遁(剑气/破雾掌, 或一下掉 28% 以上气血)。
                    // 原先任何来剑都可能遁(没举盾时 55% 遁), 皇城一局人均遁掉约一管法力, 接战时法力只剩三成(2026-12-06 策划反馈, AiBlinkUsageTests)
                    bool heavyAttack = wp.Kind == WeaponKind.Wave || wp.Dmg >= A.MaxHp * .28f;
                    bool canBlink = A.Loadout.Blink && (A.Evil ? A.BloodDashT <= 0 && A.BlinkCd <= 0 && A.Hp > A.MaxHp * .04f && A.Ling >= A.MaxLing * .03f && wp.Dmg / MathF.Max(.1f, A.St.Pow) > A.Qi + A.MaxHp * .08f : heavyAttack && A.BlinkCd <= 0 && A.Ling >= Sim.MergeCost + 2);
                    bool canCounter = false; if (wp.Kind == WeaponKind.Sword) foreach (var s in A.Swords) if (s.State == WState.Orbit && !s.Broken) { canCounter = true; break; }
                    int nClose = 0; for (int j = 0; j < A.NThr; j++) if (!A.Threats[j].Blind && MathF.Abs(A.Threats[j].Eta - th.Eta) < .6f) nClose++;
                    if (heavyAttack && A.Evil && canBlink && rng.Next() < .55f + .4f * sk)
                    { rec.Plan = "blink"; rec.Trig = .62f; }
                    else if (rng.Next() < pDef)
                    {
                        var kind = PickDefense(A, th, nClose, wp.Kind != WeaponKind.Wave || !canBlink, T);
                        if (kind.HasValue)
                        {
                            var F = T.FabOf(kind.Value);
                            rec.Plan = "guard"; rec.Kind = kind.Value; rec.Trig = F.Perfect ? w_WinOfK(A, kind.Value, T) * .7f : F.Pre; rec.Perf = F.Perfect;      // 窗口内的最佳点
                        }
                        else if (canBlink) { rec.Plan = "blink"; rec.Trig = .45f; }
                        else rec.Plan = "none";
                    }
                    else if (canBlink && rng.Next() < .55f) { rec.Plan = "blink"; rec.Trig = .45f; }
                    else if (canCounter && rng.Next() < .6f) { rec.Plan = "counter"; rec.Trig = .5f; }
                    else rec.Plan = "none";
                    // 时机误差: 精防定时误差幅度 AI_PERF_ERR×(1-技能)
                    rec.Trig += rec.Plan == "guard" && rec.Perf ? (rng.Next() + rng.Next() - 1) * (1 - sk) * T.MISC.AI_PERF_ERR : (rng.Next() - .5f) * 2 * (1 - sk) * (rec.Plan == "guard" ? .08f : .12f);
                }
                if (rec.Plan != null && !rec.Done && rec.Plan != "none" && th.Eta <= rec.Trig)
                {
                    if (rec.Plan == "guard")
                    {
                        if (A.ShieldUp || act.RaiseGuard(A, rec.Kind)) { rec.Done = true; ai.GuardUntil = MathF.Max(ai.GuardUntil, now + .3f); fr.Guard = rec.Kind; }
                        else if (th.Eta < .05f) rec.Done = true;
                    }
                    else
                    {
                        rec.Done = true;
                        if (rec.Plan == "blink")
                        {
                            float side = rng.Next() < .5f ? 1 : -1;
                            Vec3 perp = new Vec3(-wp.Dir.Z, 0, wp.Dir.X) * side, side0 = perp, away = Vec3.Zero;
                            bool heavy = wp.Kind == WeaponKind.Wave || wp.Dmg >= A.MaxHp * .28f;
                            if (heavy)
                            {
                                away = new Vec3(A.Chest.X - wp.Pos.X, 0, A.Chest.Z - wp.Pos.Z).Normalized();
                                perp = (perp + away * .8f).Normalized();
                            }
                            float dy = A.Fly ? rng.Range(-.4f, .6f) : 0; if (A.Fly) perp.Y = dy;
                            if (Tethered(ai))
                            {   // 带队修士: 侧闪往本队那边、落点不出跟随圈太远(超了截短); 截短后躲不开就改举防御法宝 / 侧移(AiBrain.Tether.cs)
                                if (TetherDodge(A, ai, side0, away, heavy, T, out var td, out float hold))
                                {
                                    if (A.Fly) { td.Y = dy; td = td.Normalized(); }
                                    if (AiBlink(A, td, act, BkDefend)) { fr.Blink = true; TetherBlinkHold(ai, now, hold); }
                                }
                                else TetherDodgeFallback(A, ai, th, side0, T, act, now, ref fr);
                            }
                            else if (AiBlink(A, perp.Normalized(), act, BkDefend)) fr.Blink = true;
                        }
                        else if (rec.Plan == "counter") { if (act.FireSword(A, null, null, wp, false)) fr.Sword = true; }
                    }
                }
            }
            if (A.ShieldUp)          // 持盾时长覆盖所有正在逼近的威胁(连续弹幕不放下); 随身剑/玉盾朝向最近来剑
            {
                Threat near = null;
                for (int i = 0; i < A.NThr; i++)
                {
                    var th = A.Threats[i]; if (th.Blind || th.Eta > 2) continue;
                    if (!ai.Seen.TryGetValue(th.W, out var rc) || rc.Plan != "guard") continue;
                    ai.GuardUntil = MathF.Max(ai.GuardUntil, now + th.Eta + .12f);      // 尾巴 .12 秒(+统一冷却 .3 秒): 连发间隔 .5 秒时仍来得及再举
                    if (near == null) near = th;
                }
                if (near != null && A.DefKind != DefKind.Qi) A.GuardAim = (near.W.Pos - A.Chest).Normalized();
            }
        }

        static float w_WinOfK(Actor A, DefKind k, Tuning T) => T.FabOf(k).Win * (.6f + .4f * A.Def.Get(k).Q) * (k == DefKind.Sword && A.WdArt && Sim.WudaoJieli(A) ? WudaoTune.JieliWin : 1);

        /// <summary>每帧决策。返回的 InputFrame 同时已通过 act 执行完动作; 移动由调用方用 A.Mv/A.WantDash 去 MoveActor。</summary>
        public static InputFrame Think(Actor A, float dt, IWorldView w, IActorActions act)
        {
            var fr = new InputFrame(); var ai = A.Ai; var T = w.T; var rng = w.Rng; var env = w.Env; float sk = ai.Skill; float now = w.Time;
            float want = ai.Want, aggression = ai.Aggr;
            if (ai.TacticT > 0)
            {
                ai.TacticT = MathF.Max(0, ai.TacticT - dt);
                if (ai.Tactic == 1) { want = 3.2f; aggression *= 1.5f; }
                else if (ai.Tactic == 2) { want = 28; aggression *= .15f; }
                else if (ai.Tactic == 3) { want = 22; aggression *= .25f; }
            }
            else ai.Tactic = 0;
            ai.Sty = StyleOf(A, w);      // 门派战斗风格(AiBrain.Style.cs): 青云灌伤 / 风雨楼打了就跑 / 雾都阵地战 / 佛门保守控制辅助
            var T2 = PickTarget(A, w);
            var antiT = AntiYouming(A, dt, w, ai); bool antiY = antiT != null;      // 破幽冥刺(AiBrain.AntiYouming.cs): 青云/心灯庙见风雨楼起手幽冥刺 → 锁定他贴身缠斗
            if (antiY) T2 = antiT;
            A.Target = T2;
            AiXSkill(A, ai, T2, w, act, ref fr);      // 禅定 / 蛰伏(AiBrain.XSkill.cs): 心灯庙/风雨楼的 AI 走 HookThink 提前返回, 故放在前面
            if (HookThink(A, dt, w, act, ref fr)) return fr;
            // 汲血是雾都绝技: 冷却剩 3 秒内就开始为它留足法力(聚云/御剑/普攻都让路)
            bool bloodReserve = A.Evil && A.Loadout.Blood && A.BloodT <= 0 && A.BloodCd <= 3f && A.Hp <= A.MaxHp * (A.Loadout.Xuefu ? .75f : .65f) && A.Ling < Sim.BloodCost + 14f;
            // —— 缠斗: 看见有人法力被打空(枯竭/近乎空), 提着随身剑欺身近战 ——
            bool linHunt = A.Kind == "lin" && T2 != null && !T2.Dead;
            bool brawl0 = linHunt && (T2.Kind == "yanwu" || T2.BloodDashT > 0 || T2.BloodDashDir.LengthSq > .01f && T2.BloodDashT > 0);      // 林霜: 第二章一直近身缠斗邪道金丹; 邪修血遁逃走则以身合剑追上
            bool brawl = T2 != null && A.Loadout.Guard && !T2.Dead && !T2.Hid && ((T2.Dry || T2.Ling <= T2.MaxLing * .04f) || brawl0) && A.Hp > A.MaxHp * .2f && ai.Tactic != 2 && ai.Tactic != 3;
            if (brawl) { want = 2.8f; aggression *= 1.5f; }
            if (antiY) { brawl = true; want = AntiYoumingWant; aggression *= 1.6f; }
            if (!antiY) want = StyleWant(A, ai, T2, w, want, dt, ref brawl);      // 门派风格: 想保持的距离 / 出手节奏(无风格原样返回)
            else ai.StyRunT = 0;
            // —— 邪道弟子: 正面战场人多时起雾, 聚在雾里结阵抵抗 ——
            Mist fm = null; bool bigFight = false;
            if (A.Evil)
            {
                int living = 0; for (int i = 0; i < w.Actors.Count && living < 3; i++) { var o = w.Actors[i]; if (!o.Dead && !o.Gone) living++; }      // 只看够不够 3 人: 数到 3 就停(性能; 几百人同场时每次思考都要数一遍)
                bigFight = living >= 3;      // 邪道知道青云功法灌伤快, 倾向起雾结阵、呆在雾内应战
                var ms = w.Mists; for (int i = 0; i < ms.Length; i++) { var m0 = ms[i]; if (m0.On && m0.Live && m0.Team == A.Team && A.Chest.DistanceSq(m0.C) < 45f * 45f) { fm = m0; break; } }
                if (bigFight && fm == null && A.Loadout.Mist && w.XSkill(A) == 0 && w.CanMistCast(A) && A.MistCd <= 0 && A.Ling > A.MaxLing * .3f && !bloodReserve)
                {
                    Vec3 sum = A.Chest; int cnt = 1;
                    for (int i = 0; i < w.Actors.Count; i++) { var o = w.Actors[i]; if (o != A && !o.Dead && !o.Gone && o.Team == A.Team && o.Chest.DistanceSq(A.Chest) < 24f * 24f) { sum = sum + o.Chest; cnt++; } }
                    if (act.CastMist(A, sum / cnt)) fr.Mist = true;
                }
            }
            if (A.Evil && !brawl && ai.Tactic == 0) { want = MathF.Max(want, 13f); aggression *= .7f; }      // 保守: 不贸然近身
            if (linHunt && A.Loadout.Blink && T2 != null)
            {
                float hd = A.Chest.DistanceTo(T2.Chest);
                if (A.MergeT <= 0 && A.BlinkCd <= 0 && AtkBlinkMana(A) && Reachable(A, T2.Chest, w) && hd > 7f && (T2.BloodDashT > 0 || T2.Kind == "yanwu" && hd > 14f)) { if (AiBlink(A, (T2.Chest - A.Chest).Normalized(), act, BkLin)) fr.Blink = true; }
                if (A.MergeT > 0) { A.MergeDir = (T2.Chest - A.Chest).Normalized(); if (hd < 3.2f) { A.MergeT = 0; A.BlinkCd = Sim.MergeCd; } }      // 合体追击: 一路咬住目标, 贴身即现身缠斗
            }
            // —— 腾空管理(与玩家同样耗法力) ——
            if (w.AirOnly)
            {
                ai.CanFly = true;
                if (A.CloudBroken) { ai.CloudT -= dt; if (ai.CloudT <= 0 && act.CloudCast(A)) { A.Vy = 0; A.Vel.Y = 2; fr.CloudCast = true; } }
                else { A.Fly = true; A.OnGround = false; }
            }
            else if (ai.CanFly && !A.Fly && A.Ling > A.MaxLing * .3f && A.InMist == null)
            {
                bool blocked = false; if (A.CloudBroken) { ai.CloudT -= dt; blocked = ai.CloudT > 0; }
                if (!blocked && act.CloudCast(A)) { A.Vel.Y = 2; fr.CloudCast = true; }
            }
            A.WantLand = !A.Fly || (A.InMist != null && A.InMist.Team == A.Team);
            Vec3 mv = Vec3.Zero; Vec3 ad0 = new Vec3(0, 0, 1);
            if (T2 != null)
            {
                ad0 = new Vec3(T2.Pos.X - A.Pos.X, 0, T2.Pos.Z - A.Pos.Z); if (ad0.LengthSq > 1e-6f) ad0 = ad0.Normalized(); else ad0 = new Vec3(0, 0, 1);
                ai.HasLast = true; ai.LastPos = T2.Pos; ai.LostT = 0;
                Vec3 ad = new Vec3(T2.Pos.X - A.Pos.X, 0, T2.Pos.Z - A.Pos.Z); float dist = ad.Length; if (dist > 1e-4f) ad = ad / dist;
                A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(ad.X, ad.Z), 1 - MathF.Exp(-dt * 8));
                // —— 走位: 保持距离 + 左右/上下游斗 ——
                ai.StrafeT -= dt; if (ai.StrafeT <= 0) { ai.Strafe = rng.Next() < .5f ? -1 : 1; ai.Dy = rng.Range(-1.8f, 1.8f); ai.StrafeT = rng.Range(1.3f, 2.8f); }      // 上下对称: 原先偏上(-1.2~2.6), 双方都"比对手高一点" → 越打越高, 3 分钟能爬到 128 米限高
                int packSize = 0; for (int i = 0; i < w.Actors.Count && packSize < 2; i++) { var mate = w.Actors[i]; if (mate != A && !mate.Dead && !mate.Gone && mate.Team == A.Team && mate.Ai != null) packSize++; }
                if (packSize >= 2 && !antiY)
                {
                    // 多人战优先占据目标周围不同方位，避免所有敌人挤成一团从正面排队。
                    float angle = (A.Id * 2.39996323f) % (MathF.PI * 2), radius = MathF.Max(5f, want);
                    Vec3 orbit = new Vec3(T2.Pos.X + MathF.Cos(angle) * radius, T2.Pos.Y, T2.Pos.Z + MathF.Sin(angle) * radius);
                    Vec3 slot = new Vec3(orbit.X - A.Pos.X, 0, orbit.Z - A.Pos.Z);
                    if (slot.Length > 2.2f) mv = slot.Normalized();
                    else mv = new Vec3(-ad.Z * ai.Strafe, 0, ad.X * ai.Strafe) * .75f;
                }
                else if (dist > want + 1.5f) mv = ad; else if (dist < want - 2.2f) mv = ad * -.8f; else mv = new Vec3(-ad.Z * ai.Strafe, 0, ad.X * ai.Strafe) * .8f;
                if (A.Fly) { float wantY = MathF.Max(((w as Sim)?.FloorAt(A.Pos.X, A.Pos.Z) ?? env.TerrainH(A.Pos.X, A.Pos.Z)) + 1, T2.Pos.Y + ai.Dy); mv.Y = MathUtil.Clamp((wantY - A.Pos.Y) * .6f, -1, 1); }
                A.WantDash = false;      // 遁: 每秒耗 5 法力且期间不回蓝 → 接敌时不再自动开(原先没见面法力就掉一半)
                if (antiY) AntiYoumingMove(A, T2, dist, ad, w, act, ref mv, ref fr);
            }
            else
            {                                     // 看不见任何敌人(云雾遮蔽): 向最后已知位置慢速搜索, 到了再朝最近的敌人摸去
                ai.LostT += dt; var foe = w.NearestOpp(A.Team, A.Chest);
                if (foe != null)
                {
                    Vec3 sp = ai.HasLast ? ai.LastPos : foe.Pos;
                    Vec3 ad = new Vec3(sp.X - A.Pos.X, 0, sp.Z - A.Pos.Z); float d = ad.Length; if (d < 4) ai.HasLast = false; if (d > 1e-4f) ad = ad / d;
                    A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(ad.X, ad.Z), 1 - MathF.Exp(-dt * 4));
                    mv = ad * .55f; if (A.Fly) mv.Y = MathUtil.Clamp((sp.Y - A.Pos.Y) * .3f, -.4f, .4f);
                }
                A.WantDash = false;
            }
            if (A.InMist != null && A.InMist.Live && A.InMist.Team != A.Team)      // 误入敌方云团: 被遮蔽视线, 立刻朝云外机动脱出
            {
                Vec3 ad = new Vec3(A.Pos.X - A.InMist.C.X, 0, A.Pos.Z - A.InMist.C.Z); float dd = ad.Length;
                if (dd < 1e-3f) ad = new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw)); else ad = ad / dd;
                mv = ad; mv.Y = A.Fly ? MathUtil.Clamp((A.InMist.C.Y - A.Pos.Y) * .15f, -.4f, .4f) : 0;
                mv = SafeFleeDir(A, mv, w, AvFoot);      // 脱出时绕开墙/建筑/断崖(AiBrain.Avoid.cs)
                A.WantDash = A.Ling > A.MaxLing * .35f; A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(ad.X, ad.Z), 1 - MathF.Exp(-dt * 6));      // 原先 >6 就一直遁: 邪道满场起雾时正道弟子法力被遁耗光且不回
            }
            if (ai.Tactic == 2 && ai.TacticT > 0 && T2 != null) { Vec3 away = new Vec3(A.Pos.X - T2.Pos.X, 0, A.Pos.Z - T2.Pos.Z); mv = SafeFleeDir(A, away.LengthSq > .001f ? away.Normalized() : -new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw)), w, AvFoot); A.WantDash = A.Ling > 6; }
            else if (ai.Tactic == 3 && ai.TacticT > 0) { if (T2 != null && A.Pos.DistanceTo(T2.Pos) < 22) { Vec3 away = new Vec3(A.Pos.X - T2.Pos.X, 0, A.Pos.Z - T2.Pos.Z); mv = away.LengthSq > .001f ? SafeFleeDir(A, away.Normalized(), w, AvFoot) : Vec3.Zero; } A.WantDash = false; }
            else if (ai.OrderT > 0) { mv = ai.OrderMove; ai.OrderT = MathF.Max(0, ai.OrderT - dt); }
            if (A.Evil && fm != null && !brawl && ai.Tactic != 2 && ai.Tactic != 3 && !StyleOwnsMove(ai))
            {
                float ang = (A.Id * 2.39996323f) % (MathF.PI * 2), rr = MathF.Max(3f, fm.R * .5f);
                Vec3 slot = new Vec3(fm.C.X + MathF.Cos(ang) * rr - A.Pos.X, 0, fm.C.Z + MathF.Sin(ang) * rr - A.Pos.Z);
                float sl = slot.Length; if (sl > 2.2f) mv = slot.Normalized() * (sl > 9f ? 1f : .6f); else mv = new Vec3(-ad0.Z * ai.Strafe, 0, ad0.X * ai.Strafe) * .25f;
                if (A.Fly) mv.Y = MathUtil.Clamp((fm.C.Y - A.Pos.Y) * .4f, -.6f, .6f);
            }
            if (ai.Sty != StyNone && !antiY && !(ai.TacticT > 0 && ai.Tactic != 0) && ai.OrderT <= 0 && !(A.InMist != null && A.InMist.Live && A.InMist.Team != A.Team))
                StyleMove(A, ai, T2, w, act, brawl, bloodReserve, dt, ref mv, ref fr);      // 门派走位(AiBrain.Style.cs)
            else ai.StyWard = null;
            if (A.InMist != null && A.InMist.Team == A.Team)
            {
                // 己方雾内据守: 上面的遁行意愿按"到目标的距离"算, 但此处移动已被改写成雾内几米的占位挪动。
                // 若仍开着遁, 就会原地小幅走位空耗法力(5/秒), 且遁行期间不回蓝 → 法力在遁行门槛(50%)上下反复震荡。
                A.WantDash = false;
                if (A.Fly) mv.Y = -1;      // 主动落地吃满回蓝
            }
            bool follow = TetherBusy(A, ai);      // 带队修士在圈外 / 本队正在推进: 不停下回蓝、调息(AiBrain.Tether.cs)
            AiSenseRest(A, ai, w, brawl || antiY || linHunt || ai.OrderT > 0 || ai.StyRunT > 0 || ai.StyWard != null || follow, dt, ref mv);      // 神识耗法力 / 法力见底且附近无敌 → 收神识退开回蓝(AiBrain.Rest.cs)
            AiTiaoxi(A, ai, w, act, brawl || antiY || linHunt || ai.OrderT > 0 || follow, ref mv, ref fr);      // 青云调息(AiBrain.Tiaoxi.cs): 安全且缺法力/真气/气血时原地调息
            AiTether(A, ai, T2, w, dt, ref mv);      // 带队修士跟着本队: 在本队周围作战, 随队推进(AiBrain.Tether.cs)
            if (mv.LengthSq > 1) mv = mv.Normalized();
            A.Mv = mv; fr.Move = mv; fr.Dash = A.WantDash; fr.WantLand = A.WantLand;
            AiTacticalBlink(A, T2, brawl, antiY || linHunt || ai.OrderT > 0, w, act, ai, dt, ref fr);      // 战术遁法(AiBrain.Blink.cs): 截击 / 扑向枯竭之敌 / 闪避蓄力重招
            // —— 锁定: 需 神识(ai.sense) + 法力 + 未被云雾扰乱; 技能越高锁得越快 ——
            {
                bool ok = ai.SenseLive && T2 != null && !A.Dis && w.SenseOK(A, T2) && A.Ling > 0 && !A.Dry && !T2.Dead && !Sim.ZhefuHides(A, T2);      // 蛰伏: 高一阶及以下锁不住
                if (A.Lock != null && (!ok || A.Lock != T2)) { A.Lock = null; ai.LockT = 0; fr.LockOff = true; }
                else if (A.Lock == null && ok) { ai.LockT += dt; if (ai.LockT >= .2f + (1 - sk) * 2.5f) { A.Lock = T2; ai.LockT = 0; fr.LockOn = true; } }
                else if (!ok) ai.LockT = 0;
            }
            // —— 防御(见 AiDefend): 反应时间随 skill, 以格挡为主, 按来向选法宝, 按精准窗口定时机 ——
            w.ComputeThreats(A); AiDefend(A, ai, sk, w, act, ref fr);
            {          // 脱险时转化真气(技能越高越积极), 转到 95% 才停; 在己方雾内不转化(专心吃雾内回蓝)
                bool calm = A.NThr == 0 || A.Threats[0].Eta > 1.6f;
                bool inOwnMist = A.InMist != null && A.InMist.Team == A.Team;
                if (ai.Tactic == 3 && calm && !inOwnMist && A.Ling < A.MaxLing * .98f && act.QiChannel(A, dt)) fr.QiChannel = true;
                if (ai.Tactic != 2 && ai.Tactic != 3 && calm && !inOwnMist && !ai.SenseRest && A.Ling > A.MaxLing * (.45f - .28f * sk) && (A.Qi < A.MaxQi * (.35f + .5f * sk) || (A.QiConv > 0 && A.Qi < A.MaxQi * .95f))) { if (act.QiChannel(A, dt)) fr.QiChannel = true; }
            }
            if (now % 1f < dt) { List<Weapon> rm = null; foreach (var kv in ai.Seen) if (kv.Key.State != WState.Fly || kv.Key.Team == A.Team) (rm ?? (rm = new List<Weapon>())).Add(kv.Key); if (rm != null) foreach (var k in rm) ai.Seen.Remove(k); }
            if (A.ShieldUp && now > ai.GuardUntil) act.LowerGuard(A);
            // —— 掩护(盟友): 替玩家击落来剑 / 玩家危险时聚云 ——
            var P = w.Player;
            if (ai.Cover && P != null && !P.Dead && w.Mode == GameMode.Fight)
            {
                ai.CoverT -= dt;
                if (ai.CoverT <= 0)
                {
                    ai.CoverT = .3f;
                    for (int k = 0; k < P.NThr; k++)
                    {
                        var th = P.Threats[k]; if (th.W.Kind != WeaponKind.Sword || th.Eta < .22f || th.Eta > .9f || th.W.Pos.DistanceSq(A.Chest) > 400 || rng.Next() > .4f) continue;
                        if (act.FireSword(A, null, null, th.W, false)) { ai.CoverT = 1.4f; fr.Sword = true; if (A.Kind == "lin" && rng.Next() < .3f) w.BarkKey("ally_help", false); break; }
                    }
                }
                ai.CoverMistT -= dt;
                if (ai.CoverMistT <= 0 && A.Loadout.Mist && w.XSkill(A) == 0 && w.CanMistCast(A) && A.MistCd <= 0 && A.Ling > A.MaxLing * .45f && P.InMist == null)
                {
                    float pd = A.Pos.DistanceTo(P.Pos);
                    if (pd < 14 && (P.Hp < P.MaxHp * .5f || P.NThr >= 2)) { ai.CoverMistT = 6; if (act.CastMist(A, pd < 12 ? (A.Chest + P.Chest) * .5f : (Vec3?)null)) fr.Mist = true; if (A.Kind == "lin") w.BarkKey("ally_help", false); }
                    else ai.CoverMistT = 1;
                }
            }
            // —— 聚云(首领): 被来剑锁定 / 气血<60% / 每 ~12 秒且与目标距离<22 ——
            if (ai.MistUse && A.Loadout.Mist && w.XSkill(A) == 0 && w.CanMistCast(A) && A.MistCd <= 0 && A.Ling > A.MaxLing * .3f && A.InMist == null && !bloodReserve)
            {
                ai.MistT -= dt; bool go = false;
                if (A.NThr > 0 && A.Threats[0].Eta < 1.2f && !A.Threats[0].Blind) go = true;
                else if (A.Hp < A.MaxHp * .6f && ai.MistT < 8) go = true;
                else if (ai.MistT <= 0 && T2 != null && T2.Chest.DistanceTo(A.Chest) < 22) go = true;
                if (go && act.CastMist(A, null)) { ai.MistT = 12 + rng.Range(0, 3); fr.Mist = true; }
            }
            // —— 看见敌方聚云据守 → 破雾掌驱散云雾(无需看见云内敌人, 正邪双方都装备破雾掌; 邪道对邪道也拆, 否则雾都内战双方各守各的雾一直耗到超时) ——
            if (A.Loadout.Palm && A.PalmCd <= 0 && A.Ling > T.Palm.Cost + A.MaxLing * .15f)
            {
                Mist em = null;
                for (int i = 0; i < w.Mists.Length; i++) { var m0 = w.Mists[i]; if (m0.On && m0.Live && m0.Team != A.Team && A.Chest.DistanceSq(m0.C) < 50f * 50f && (ai.Sty == StyNone || MistWorthPalm(A, m0, w))) { em = m0; break; } }      // 套门派风格的: 只拆藏着敌人/罩着自己的雾(AiBrain.Style.cs)
                if (em != null && rng.Next() < .85f && act.FireWave(A, em.C, null, true)) fr.Palm = true;
            }
            if (T2 == null) return fr;
            // —— 汲血(雾都成名绝技, 邪修专属): 冷却一好就用, 射程内、法力够即发 ——
            if (A.Evil && A.Loadout.Blood && A.BloodT <= 0 && A.BloodCd <= 0 && A.Stagger <= 0 && !T2.Hid && !T2.Dead && A.Ling >= Sim.BloodCost + 2f && A.Hp <= A.MaxHp * (A.Loadout.Xuefu ? .7f : .6f))      // 邪道弟子平时主打破雾, 掉血到 60% 以下才考虑汲血回血; 带血蝠契时汲血回得多(献祭后正好接汲血), 70% 以下就用
            {
                ai.BloodChk -= dt;
                if (ai.BloodChk <= 0)
                {
                    ai.BloodChk = .35f;
                    float bd = A.Chest.DistanceTo(T2.Chest);
                    if (bd <= 30f && (A.Lock == T2 || !ai.Sense || bd <= 20f) && rng.Next() < .9f) { if (act.StartBlood(A, T2)) fr.Blood = true; }
                }
            }
            // —— 近身斩: 目标进入近身范围时按技能概率挥随身剑(同玩家冷却/法力) ——
            if (A.Loadout.Guard && A.MeleeCd <= 0 && A.SlashT <= 0)
            {
                ai.MeleeT -= dt;
                if (ai.MeleeT <= 0)
                {
                    ai.MeleeT = .2f;
                    float mp = T.MISC.MELEE_AI_P * (.3f + sk * .7f); if (brawl) { mp = MathF.Max(mp, .95f); ai.MeleeT = .1f; }
                    if (rng.Next() < mp && w.MeleeTarget(A, T.MISC.MELEE_RANGE) != null)
                    { if (A.ShieldUp && A.NThr > 0) ai.MeleeT = .2f; else if (act.MeleeSlash(A)) fr.Melee = true; }
                }
            }
            // —— 御剑(skill ≥ aiSkill, 平均约每 aiGap 秒一次, 与玩家同样耗法力/同一套转向规则) ——
            if (sk >= T.Ctrl.AiSkill && A.CtlW == null && A.Stagger <= 0 && !bloodReserve)
            {
                if (!ai.CtlInit) { ai.CtlInit = true; ai.CtlT = rng.Range(2, T.Ctrl.AiGap); }
                ai.CtlT -= dt;
                if (ai.CtlT <= 0)
                {
                    ai.CtlT = T.Ctrl.AiGap * (1.9f - sk * 1.1f) * rng.Range(.7f, 1.3f) * ai.StyAtkK;
                    if (!T2.Hid && !T2.Dead && !T2.Phantom && A.Ling > A.MaxLing * MathF.Max(LowMana, .4f - .25f * sk) && T2.Chest.DistanceTo(A.Chest) < 48)
                    { if (act.CtlStart(A, A.Lock != null && !A.Lock.Dead ? A.Lock : T2)) fr.CtlStart = true; else ai.CtlT = 1.5f; }
                    else ai.CtlT = 1.5f;
                }
            }
            // —— 进攻: 飞剑连发 / 剑气 / 破雾 / 破雾掌 ——
            if (ai.Tactic != 2 && ai.Tactic != 3) ai.AtkT -= dt;
            if (ai.Tactic != 2 && ai.Tactic != 3 && ai.AtkT <= 0 && A.Ling > A.MaxLing * .1f && !bloodReserve)               // 举着盾也能进攻(与玩家一样)
            {
                float rich = MathUtil.Clamp((A.Ling / A.MaxLing - .3f) / .6f, 0, 1);      // 法力充裕时打得更密, 与玩家的法力消耗节奏接近
                ai.AtkT = rng.Range(ai.AtkMin, ai.AtkMax) / ai.Aggr * (1 - .55f * rich) * (A.Hp < A.MaxHp * .4f ? 1.3f : 1) * ai.StyAtkK;      // StyAtkK: 门派出手节奏(青云 .8 / 收割 .6 / 佛门 1.1)
                bool lowM = A.Ling < A.MaxLing * LowMana; if (lowM) ai.AtkT *= 2.5f;      // 法力见底: 出手放缓, 让回蓝追得上(原先回多少打多少, 蓝条看着一直不涨)
                float d3a = T2.Chest.DistanceTo(A.Chest);
                if (d3a > T.MISC.AI_ATK_RANGE) { ai.AtkT = MathF.Min(ai.AtkT, .25f); ai.BurstN = 0; }   // 敌人在射程外: 不攻击(省法力), 稍后重试
                else if (lowM) { ai.BurstN = 1; ai.BurstT = 0; }      // 低蓝只发单剑
                else if (T2.Phantom) { ai.BurstN = 1 + (sk > .5f ? rng.Int(2) : 0); ai.BurstT = 0; }      // 羽灯鸟妖是幻影: 只放几把飞剑, 不砸破雾掌/剑气/破雾/御剑
                else if (A.Loadout.Palm && A.PalmCd <= 0 && A.Ling > T.Palm.Cost + A.MaxLing * .15f && rng.Next() < ai.PalmP)
                { Vec3 lead = T2.Chest + T2.Vel * (d3a / T.Palm.Speed * .5f * sk); if (act.FireWave(A, lead, T2, true)) fr.Palm = true; }
                else if (A.Loadout.Pofog > 0 && A.BeamCd <= 0 && A.Ling > T.Pofog.Cost + A.MaxLing * .15f && rng.Next() < ai.BeamP)
                {
                    Vec3 lead = T2.Chest + T2.Vel * (d3a / (T.Pofog.Speed * A.St.Wspd) * sk * .9f); lead.X += rng.Range(-1, 1) * (1 - sk) * 2.5f; lead.Y += rng.Range(-1, 1) * (1 - sk) * 1.5f;
                    if (act.FireSword(A, lead, null, null, true)) fr.Beam = true;
                }
                else if (A.WaveCd <= 0 && A.Ling > A.MaxLing * .35f && rng.Next() < ai.WaveP * (1 + rich) * ai.StyWaveK)
                { Vec3 lead = T2.Chest + T2.Vel * (.25f * sk); if (act.FireWave(A, lead, T2, false)) fr.Wave = true; }
                else { ai.BurstN = 1 + (sk > .5f ? rng.Int(3) : 0) + (rich > .5f ? 1 + rng.Int(3) : 0) + ai.StyBurst; ai.BurstT = 0; }
            }
            if (ai.Tactic != 2 && ai.Tactic != 3 && ai.BurstN > 0)
            {
                ai.BurstT -= dt;
                if (ai.BurstT <= 0)
                {
                    float d3 = T2.Chest.DistanceTo(A.Chest);
                    if (d3 > T.MISC.AI_ATK_RANGE) { ai.BurstN = 0; }                       // 射程外: 停止连发
                    else { float tt = d3 / (SwordSpeedOf(A, T) * A.St.Wspd);
                    Vec3 lead = T2.Chest + T2.Vel * (tt * sk * .9f);                      // 提前量
                    lead.X += rng.Range(-1, 1) * (1 - sk) * 2.5f; lead.Y += rng.Range(-1, 1) * (1 - sk) * 1.5f; // 失误: 低 skill 瞄不准
                    if (act.FireSword(A, lead, null, null, false)) { ai.BurstN--; ai.BurstT = .17f; fr.Sword = true; } else ai.BurstN = 0;
                    }
                }
            }
            return fr;
        }

        /// <summary>AI 低法力线(占最大法力): 低于它只放单剑、不御剑, 攻击间隔 ×2.5。</summary>
        public const float LowMana = .3f;

        static float SwordSpeedOf(Actor A, Tuning T) => A.Loadout.Swords > 0 ? T.Sword.Speed : T.Orb.Speed;
    }
}


