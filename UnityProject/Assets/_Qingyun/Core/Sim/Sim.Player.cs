using System;

namespace Qingyun.Core
{
    /// <summary>
    /// 玩家控制: 输入快照(Actor.Input) + 按键事件 → 与 AI 共用的同一套动作。
    /// 键位同网页: WASD 移动 / Space 跳·升·腾空 / C 降 / Shift 遁 / 左键 发剑(按住=御剑) / 右键 近身斩·举盾 / Q 玉盾 / Z 黑煞 /
    /// R 剑气 / E 以身合剑 / F 腾云开关 / X 聚云 / 1 破雾 / 2 破雾掌 / 3 转真气 / G 神识 / 中键 锁定。
    /// </summary>
    public partial class Sim
    {
        public struct AimResult { public Vec3 P; public Actor Act; }

        public static Vec3 AimFrom(float yaw, float pitch)
        {
            float cp = MathF.Cos(pitch);
            return new Vec3(-MathF.Sin(yaw) * cp, MathF.Sin(pitch), -MathF.Cos(yaw) * cp);
        }

        // ================= 中键锁定(需神识) =================
        /// <summary>
        /// 锁定有效性: 目标存活/未隐没/敌方, 战斗中, 神识开启且未被扰乱, 目标可感知(不在更高境界的云里), 法力&gt;0 且未枯竭, 距离 &lt; LOCK_R。
        /// </summary>
        public bool LockValid(Actor P, Actor B)
        {
            if (B == null || B.Dead || B.Gone || B.Team == P.Team || Mode != GameMode.Fight || P.Dead || !Assist || P.Dis || !SenseOK(P, B) || P.Ling <= 0 || P.Dry || ZhefuHides(P, B)) return false;      // 神识可隔墙/隔云雾锁定(范围由境界决定)
            return B.Chest.DistanceSq(P.Chest) < T.MISC.LOCK_R * T.MISC.LOCK_R;
        }

        public void LockDrop(Actor P, bool msg) { if (P.Lock != null && msg) Text(P.Chest, "脱锁", "hurt"); P.Lock = null; }

        /// <summary>
        /// 选目标的视点: 平时是人物镜头(位置 + 准星方向); 御剑中是剑本身(剑的位置 + 剑尖朝向) ——
        /// 御剑时玩家看的是剑的视角, 人物镜头的朝向是冻结的, 按它选目标会选到人物面前而不是剑前方的敌人。
        /// </summary>
        public void AimView(Actor P, out Vec3 o, out Vec3 f)
        {
            var w = P.CtlW; if (w != null && w.State == WState.Fly) { o = w.Pos; f = w.Dir; return; }
            o = P.Input.CamPos; f = P.AimDir;
        }

        /// <summary>准星(镜头中心; 御剑中为剑尖)附近最近的敌人: 锥 .6 弧度</summary>
        public Actor LockPick(Actor P)
        {
            AimView(P, out var o, out var f); Actor best = null; float ba = .6f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Team == P.Team || B.Phantom || !LockValid(P, B)) continue;      // 羽灯鸟妖不可锁定
                float a = (B.Chest - o).Normalized().AngleTo(f); if (a < ba) { ba = a; best = B; }
            }
            return best;
        }

        /// <summary>中键: 锁定 / 换锁 / 解除(需神识 + 观微诀)</summary>
        public void LockPress(Actor P)
        {
            if (Mode != GameMode.Fight || P.Dead || Ready > 0) return;
            if (!Assist || P.Dis || !HasSenseArt(P)) { Events.Hint("需开启神识（G）才能锁定", 2.5f); return; }
            var b = LockPick(P);
            if (P.Lock != null) { if (b != null && b != P.Lock) P.Lock = b; else P.Lock = null; }
            else if (b != null) P.Lock = b;
            else Events.Hint("准星附近没有可锁定的敌人", 2);
        }

        /// <summary>准星对准敌人(神识辅助锥内)则瞄其胸口, 否则打向 40 米外; 已锁定则瞄锁定目标(带提前量)</summary>
        public AimResult AimPoint(Actor P)
        {
            AimView(P, out var o, out var f);
            if (P.Lock != null && LockValid(P, P.Lock)) { var B = P.Lock; float t = o.DistanceTo(B.Chest) / 40 * .5f; return new AimResult { P = B.Chest + B.Vel * t, Act = B }; }
            Actor best = null; float ba = SenseAim(P) ? AimCone(P) : .09f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Dead || B.Team == P.Team || (B.Hid && !SenseSees(P, B))) continue;
                Vec3 v = B.Chest - o; float dist = v.Length; if (dist > T.MISC.AIM_R) continue;
                float ang = v.Normalized().AngleTo(f); if (ang < ba) { ba = ang; best = B; }
            }
            if (best != null) return new AimResult { P = best.Chest, Act = best };
            return new AimResult { P = o + f * T.MISC.AIM_FAR, Act = null };
        }

        public void ToggleSense(Actor P)
        {
            if (!HasSenseArt(P)) { Assist = false; P.Q = null; if (Mode == GameMode.Fight) Text(P.Chest, "尚未习得观微诀", "hurt"); return; }
            Assist = !Assist; P.Q = null;
        }

        // ================= 出手 / 排队 =================
        /// <summary>
        /// 玩家按下动作键: act = sword / wave / shield / jade / qi。
        /// 神识辅助开启且有来剑将至(eta 在 .34~1.6 秒)时, 动作先排队, 到最佳时机再自动出手。
        /// 右键(shield)敌人在近身范围内 → 近身斩而非举盾。
        /// </summary>
        public void PressAct(Actor P, string act)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P.Dead || P.CtlW != null) return;      // 御剑中: 不能举盾/再发剑
            if (act == "sword" && !P.Loadout.Quan && AtkList(P).TrueForAll(s => s.State != WState.Orbit || s.Broken)) return;      // 武者: 左键打拳罡(FireSword → FireQuan, Sim.Wudao.cs)
            if (act == "wave") { if (P.WaveCd > 0) return; if (P.Ling < 30) { NoMana(P); return; } RunAct(P, act, null); return; }      // 剑气: 立即出手, 不排队等来剑
            if (act == "shield" && !P.ShieldUp && P.SlashT <= 0 && (MeleeTarget(P, T.MISC.MELEE_RANGE) != null || MeleeMachineAhead(P))) { MeleeSlash(P); return; }
            if ((act == "shield" || act == "jade" || act == "qi") && (P.ShieldCd > 0 || P.ShieldUp)) return;
            Threat th = null;
            if (Assist) for (int i = 0; i < P.NThr; i++) { var t = P.Threats[i]; if (!t.Blind && t.Eta > .34f && t.Eta < 1.6f) { th = t; break; } }
            if (th != null) { P.Q = new QueuedAct { Act = act, Tw = th.W, T = 1.8f }; return; }      // 神识辅助: 先记下, 到最佳时机再出手
            RunAct(P, act, null);
        }

        void RunAct(Actor P, string act, Weapon tw)
        {
            if (act == "sword")
            {
                Threat th = tw != null ? P.Threats.Find(t => t.W == tw) : P.Threats.Find(t => !t.Blind && t.W.Kind == WeaponKind.Sword && t.Eta < 1.3f);
                if (th != null) FireSword(P, null, null, th.W, false);
                else { var ap = AimPoint(P); FireSword(P, ap.P, ap.Act, null, false); }
            }
            else if (act == "wave") { var ap = AimPoint(P); FireWave(P, ap.P, ap.Act, false); }
            else if (act == "shield") { if (P.ShieldHeld) RaiseGuard(P, DefKind.Sword); }
            else if (act == "jade") { if (P.JadeHeld) RaiseGuard(P, DefKind.Jade); }
            else if (act == "qi") { if (P.QiHeld) RaiseGuard(P, DefKind.Qi); }
        }

        void UpdateQueue(Actor P, float dt)
        {
            var q = P.Q; if (q == null) return;
            q.T -= dt;
            var th = P.Threats.Find(t => t.W == q.Tw);
            if (q.T <= 0 || th == null || th.Blind || (q.Act == "shield" && !P.ShieldHeld) || (q.Act == "jade" && !P.JadeHeld) || (q.Act == "qi" && !P.QiHeld)) { P.Q = null; return; }
            float trig = q.Act == "qi" ? .12f : q.Act == "jade" ? .15f : .22f;
            if (q.Act == "sword" || q.Act == "wave") trig = .2f + th.Dist / ((q.Act == "sword" ? 40 : 34) + q.Tw.Speed) * .55f;
            if (th.Eta <= trig) { P.Q = null; RunAct(P, q.Act, q.Tw); }
        }

        // ================= 按键事件 =================
        /// <summary>空格: 地面起跳; 空中(或云散)再按 = 腾空(凡人不能)</summary>
        public void KeyJump(Actor P)
        {
            if ((Mode != GameMode.Fight && Mode != GameMode.Town) || P.CtlW != null) return;
            if ((!P.OnGround || P.CloudBroken) && !P.Fly)
            {
                if (P.St.CanFly) { if (CloudCast(P)) { P.Vy = 0; P.Vel.Y = 3; } }
                else Text(P.Chest, "凡人不能腾空", "hurt");
            }
            else P.JumpBuf = .15f;
        }

        /// <summary>F: 云海全程空战只能重聚云; 否则腾空/落地切换</summary>
        public void KeyFly(Actor P)
        {
            if ((Mode != GameMode.Fight && Mode != GameMode.Town) || P.CtlW != null) return;
            if (AirOnly) { if (!P.Fly && P.St.CanFly && CloudCast(P)) { P.Vy = 0; P.Vel.Y = 2; } }
            else if (P.Fly) P.Fly = false;
            else if (P.St.CanFly) { if (CloudCast(P)) { P.Vy = 0; P.Vel.Y = 2; } }
            else Text(P.Chest, "凡人不能腾空", "hurt");
        }

        /// <summary>E: 人剑合一，沿镜头方向以御剑速度飞行，随时可再按 E / 右键退出。</summary>
        public bool KeyBlink(Actor P)
        {
            if (Mode != GameMode.Fight || P.CtlW != null) return false;
            if (P.MergeT > 0) { EndSwordMerge(P); return true; }      // 人剑合一中再按 E: 随时退出
            return StartSwordMerge(P);
        }

        /// <summary>1 破雾(心灯庙: 拈花指) / 2 破雾掌</summary>
        public void KeyCastSpell(Actor P, bool palm, float size = 1f)
        {
            if (Ready > 0 || P.Dead || P.CtlW != null) return;
            if (!(palm ? P.Loadout.Palm : P.Loadout.Pofog > 0 || P.Loadout.Nianhua)) { Text(P.Chest, palm ? "未装备五行掌诀" : "未装备五行妙诀", "hurt"); return; }      // 心灯庙: 1 = 拈花指
            if ((palm || !P.Loadout.Nianhua) && !WxSkillOk(P)) { Text(P.Chest, "未修五行心法", "hurt"); return; }
            var ap = AimPoint(P); if (palm) FireWave(P, ap.P, ap.Act, true, size); else FireSword(P, ap.P, ap.Act, null, true);
        }

        /// <summary>剑气/破雾掌蓄力: 按住超过该秒数即进入蓄力(与御剑长按时间无关)</summary>
        public const float ChargeHold = .3f;
        public void BeginSkillCharge(Actor P, bool palm)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P.Dead || P.CtlW != null || P.SkillChargeHeld) return;
            P.SkillChargeHeld = true; P.SkillChargeArmed = true; P.SkillChargePaid = false; P.SkillChargePalm = palm; P.SkillChargeT = 0;
        }

        void TickSkillCharge(Actor P, float dt)
        {
            if (!P.SkillChargeHeld) return;
            var C = T.Ctrl; float oldT = P.SkillChargeT, maxT = ChargeHold + 1.5f;
            float nextT = MathF.Min(maxT, oldT + dt);
            float startCost = !P.SkillChargePaid && oldT < ChargeHold && nextT >= ChargeHold ? C.Start : 0;
            float drain = MathF.Max(0, nextT - MathF.Max(oldT, ChargeHold)) * C.Cost;
            if (P.Ling < startCost + drain) { P.SkillChargeHeld = false; return; }
            if (startCost + drain > 0) P.Ling -= startCost + drain;
            if (startCost > 0) P.SkillChargePaid = true;
            P.SkillChargeT = nextT;
        }

        public void ReleaseSkillCharge(Actor P, bool palm)
        {
            if (!P.SkillChargeArmed) return;
            bool charged = P.SkillChargePaid && P.SkillChargeT >= ChargeHold;
            float size = charged ? 1f + MathF.Min(1.5f, P.SkillChargeT - ChargeHold) * .8f : 1f;
            P.SkillChargeHeld = false; P.SkillChargeArmed = false; P.SkillChargePaid = false; P.SkillChargeT = 0;
            if (Mode != GameMode.Fight) return;
            if (palm) { KeyCastSpell(P, true, charged ? size : 1f); return; }
            if (!charged) { KeyWave(P); return; }
            if (P.WaveCd > 0) return; if (P.Ling < 30) { NoMana(P); return; }
            var ap = AimPoint(P); FireWave(P, ap.P, ap.Act, false, size);      // 蓄力剑气: 更大更痛(原先误触发成破雾)
        }

        public void CancelSkillCharge(Actor P)
        {
            P.SkillChargeHeld = false; P.SkillChargeArmed = false; P.SkillChargePaid = false; P.SkillChargeT = 0;
        }

        public void KeyMist(Actor P) { if (Mode != GameMode.Fight || P.CtlW != null) return; if (P.TiaoxiT > 0) { EndTiaoxi(P); return; } CastMist(P, null); }      // 调息中再按 X = 收功

        /// <summary>K / 右键 按下(sword)、Q(jade)、Z(qi)</summary>
        public void GuardDown(Actor P, DefKind kind)
        {
            if (Mode != GameMode.Fight || P.CtlW != null) return;
            if (kind == DefKind.Qi && !P.Loadout.Qi) { Text(P.Chest, "未装备黑煞真气", "hurt"); return; }
            if (kind == DefKind.Sword) P.ShieldHeld = true; else if (kind == DefKind.Jade) P.JadeHeld = true; else P.QiHeld = true;
            PressAct(P, kind == DefKind.Sword ? "shield" : kind == DefKind.Jade ? "jade" : "qi");
        }
        public void GuardUp(Actor P, DefKind kind) { if (kind == DefKind.Sword) P.ShieldHeld = false; else if (kind == DefKind.Jade) P.JadeHeld = false; else P.QiHeld = false; }

        /// <summary>左键按下: 点按=松开时普通发剑; 按住 ≥ ctrl.hold 秒 = 御剑</summary>
        public void LmbPress(Actor P) { if (Mode != GameMode.Fight) return; P.LmbDown = true; P.LmbT = 0; P.LmbHandled = false; }
        public void LmbRelease(Actor P)
        {
            if (!P.LmbDown) return;
            P.LmbDown = false; if (!P.LmbHandled && Mode == GameMode.Fight) PressAct(P, "sword"); P.LmbHandled = false;
        }
        /// <summary>右键: 御剑中=取消(收剑); 否则近身斩/举随身剑</summary>
        public void RmbPress(Actor P)
        {
            if (Mode != GameMode.Fight) return;
            if (P.CtlW != null) { CtlStop(P.CtlW, false); P.LmbHandled = true; return; }
            if (P.MergeT > 0) { EndSwordMerge(P); return; }      // 人剑合一中右键: 退出
            GuardDown(P, DefKind.Sword);
        }
        public void RmbRelease(Actor P) => GuardUp(P, DefKind.Sword);
        public void KeyWave(Actor P) => PressAct(P, "wave");

        // ---- 新法宝(Sim.NewFabao.cs; 默认键见 KeyBindTable: 血蝠 U / 判书 P / 梯云纵 L / 护体剑罡 0 / 匿众纱 -) ----
        /// <summary>血蝠: 追杀锁定的敌人; 未锁定则取准星对准的敌人, 都没有就飞向准星。</summary>
        public void KeyXuefu(Actor P)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P.Dead || P.CtlW != null) return;
            if (!P.Loadout.Xuefu) { Text(P.Chest, "未装备血蝠契", "hurt"); return; }
            var ap = AimPoint(P); Actor t = P.Lock != null && !P.Lock.Dead ? P.Lock : ap.Act;
            StartXuefu(P, t, t != null ? t.Chest : ap.P);
        }
        /// <summary>血蝠分化数 +delta(画面层接鼠标滚轮; 1–9, 总伤害不变)。返回新值。</summary>
        public int KeyXuefuCount(Actor P, int delta) { int n = SetXuefuCount(P, P.XuefuN + delta); if (P.Loadout.Xuefu) Events.Hint("血蝠分化 " + n + " 只", .8f); return n; }
        /// <summary>判书: 标记锁定 / 准星对准的敌人。</summary>
        public void KeyPanshu(Actor P)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P.Dead) return;
            if (!P.Loadout.Panshu) { Text(P.Chest, "未装备判书", "hurt"); return; }
            StartPanshu(P, P.Lock != null && !P.Lock.Dead ? P.Lock : AimPoint(P).Act);
        }
        /// <summary>梯云纵: 向上; 按住下降键时向下。</summary>
        public void KeyTiyun(Actor P)
        {
            if (Mode != GameMode.Fight || P.Dead || P.CtlW != null) return;
            if (!P.Loadout.Tiyun) { Text(P.Chest, "未装备梯云纵", "hurt"); return; }
            StartTiyun(P, P.Input != null && P.Input.Down ? -1 : 1);
        }
        /// <summary>护体剑罡: 开 / 关。</summary>
        public void KeyJiangang(Actor P)
        {
            if (Mode != GameMode.Fight || P.Dead) return;
            if (!P.Loadout.Jiangang) { Text(P.Chest, "未装备护体剑罡", "hurt"); return; }
            SetJiangang(P, !P.JgOn);
        }
        /// <summary>匿众纱: 分出影子。</summary>
        public void KeyNizhong(Actor P)
        {
            if (Mode != GameMode.Fight || Ready > 0 || P.Dead) return;
            if (!P.Loadout.Nizhong) { Text(P.Chest, "未装备匿众纱", "hurt"); return; }
            StartNizhong(P);
        }
        /// <summary>丢失焦点: 清空所有按住状态</summary>
        public void ReleaseAll(Actor P) { P.LmbDown = false; P.LmbHandled = false; P.ShieldHeld = false; P.JadeHeld = false; P.QiHeld = false; CancelSkillCharge(P); }

        // ================= 每帧 =================
        void SyncAim(Actor P) { P.AimDir = AimFrom(P.Input.CamYaw, P.Input.CamPitch); }

        // ================= 凡人城镇: 靠近地图边缘的角色内心独白 =================
        bool _edgeSaid; float _edgeT = -99;
        public void ResetEdgeThought() { _edgeSaid = false; _edgeT = -99; }
        /// <summary>废城地图边缘(半径 ~92 米): 单人第三章 / 正道 → "我要保护城里的凡人！"; 联机中的邪修 → "保护血池！"。
        /// 每次走到边缘都会触发(退回 86 米内重新武装, 另有 2.5 秒间隔防刷屏)。</summary>
        void EdgeThought(Actor P)
        {
            if (Env.Kind != "mortal_town" || !P.IsPlayer) return;
            float r2 = P.Pos.X * P.Pos.X + P.Pos.Z * P.Pos.Z;
            if (r2 < 176f * 176f) { _edgeSaid = false; return; }
            if (_edgeSaid || r2 < 182f * 182f || Time - _edgeT < 2.5f) return;
            _edgeSaid = true; _edgeT = Time;
            bool story = FightKind == "town_blood_pit";
            Events.Bark("心声", !story && P.Evil ? "保护血池！" : "我要保护城里的凡人！");
        }

        /// <summary>离线平衡模拟: 非空时主角(仍是 IsPlayer, 关卡逻辑照常认他)每帧交给它驱动, 不读输入(CoreTests/LevelWinRateTests)。</summary>
        public Action<Actor, float> PlayerProxy;

        void UpdatePlayer(Actor P, float dt)
        {
            SyncAim(P);
            UpdateActorCommon(P, dt);
            if (Mode == GameMode.Town) { TownMove(P, dt); return; }
            if (Mode != GameMode.Fight || P.Dead) return;
            var I = P.Input;
            P.JumpBuf = MathF.Max(0, P.JumpBuf - dt);
            if (Ready > 0) return;
            if (PlayerProxy != null) { PlayerProxy(P, dt); return; }
            EdgeThought(P);
            if (I.QiChannel) QiChannel(P, dt);      // 按住 3: 法力→护体真气
            TickSkillCharge(P, dt);
            if (P.LmbDown && !P.LmbHandled && P.CtlW == null) { P.LmbT += dt; if (P.LmbT >= T.Ctrl.Hold) { P.LmbHandled = true; CtlStart(P, null); } }
            if (P.CtlW != null)          // 御剑中: 身体定住(仍可被击中), 不能举盾/近身斩/移动
            {
                P.ShieldHeld = P.JadeHeld = P.QiHeld = false; P.Q = null; P.Dashing = false; if (P.ShieldUp) { P.ShieldUp = false; P.ShieldCd = T.MISC.GUARD_CD; }
                MoveActor(P, Vec3.Zero, false, dt); return;
            }
            if (P.MergeT > 0)
            {
                P.MergeDir = P.AimDir.LengthSq > .01f ? P.AimDir.Normalized() : P.MergeDir;
                MoveActor(P, P.MergeDir, false, dt); return;
            }
            // 防御法宝按住期间升起
            if (P.ShieldHeld && P.SlashT <= 0 && !(P.ShieldUp && P.NThr > 0 && P.Threats[0].Eta < .5f) && (MeleeTarget(P, T.MISC.MELEE_RANGE) != null || MeleeMachineAhead(P))) MeleeSlash(P);
            else if (P.ShieldHeld && !P.ShieldUp && P.ShieldCd <= 0 && P.Q == null && P.SlashT <= 0) RaiseGuard(P, DefKind.Sword);
            else if (P.JadeHeld && !P.ShieldUp && P.ShieldCd <= 0 && P.Q == null) RaiseGuard(P, DefKind.Jade);
            else if (P.QiHeld && !P.ShieldUp && P.ShieldCd <= 0 && P.Q == null) RaiseGuard(P, DefKind.Qi);
            if (P.ShieldUp && !(P.DefKind == DefKind.Jade ? P.JadeHeld : P.DefKind == DefKind.Qi ? P.QiHeld : P.ShieldHeld)) { P.ShieldUp = false; P.ShieldCd = T.MISC.GUARD_CD; }
            if (Assist) { P.Ling -= 1.2f * dt; if (P.Ling <= 0) { P.Ling = 0; Assist = false; P.Q = null; Text(P.Chest, "神识涣散", "hurt"); } }      // 神识持续耗法力
            // 移动输入
            Vec3 f = new Vec3(-MathF.Sin(I.CamYaw), 0, -MathF.Cos(I.CamYaw)), r = new Vec3(MathF.Cos(I.CamYaw), 0, -MathF.Sin(I.CamYaw));
            Vec3 fa = P.Fly ? P.AimDir : f;
            Vec3 mv = Vec3.Zero; if (I.Forward) mv += fa; if (I.Back) mv -= fa; if (I.Right) mv += r; if (I.Left) mv -= r;
            if (P.Fly) { if (I.Up) mv.Y += 1; if (I.Down) mv.Y -= 1; }
            if (mv.LengthSq > 0) mv = mv.Normalized();
            P.Mv = mv; P.WantLand = I.Down;
            if (P.OnGround && P.JumpBuf > 0 && !P.Fly) { P.Vy = 7.6f * (1 + .1f * P.Realm); P.OnGround = false; P.JumpBuf = 0; }
            MoveActor(P, mv, I.Dash, dt);
            UpdateQueue(P, dt);
        }

        /// <summary>城内自由模式: 与战斗同样的移动(可跳、可腾云飞行、Shift 遁), 法力气血恒满, 无战斗。</summary>
        void TownMove(Actor P, float dt)
        {
            var I = P.Input;
            P.ShieldUp = false; P.Ling = P.MaxLing; P.Hp = P.MaxHp; P.Dead = false;
            P.JumpBuf = MathF.Max(0, P.JumpBuf - dt);
            Vec3 f = new Vec3(-MathF.Sin(I.CamYaw), 0, -MathF.Cos(I.CamYaw)), r = new Vec3(MathF.Cos(I.CamYaw), 0, -MathF.Sin(I.CamYaw));
            Vec3 fa = P.Fly ? P.AimDir : f;
            Vec3 mv = Vec3.Zero; if (I.Forward) mv += fa; if (I.Back) mv -= fa; if (I.Right) mv += r; if (I.Left) mv -= r;
            if (P.Fly) { if (I.Up) mv.Y += 1; if (I.Down) mv.Y -= 1; }
            if (mv.LengthSq > 0) mv = mv.Normalized();
            P.Mv = mv; P.WantLand = I.Down;
            if (P.OnGround && P.JumpBuf > 0 && !P.Fly) { P.Vy = 7.6f * (1 + .1f * P.Realm); P.OnGround = false; P.JumpBuf = 0; }
            MoveActor(P, mv, I.Dash, dt);
        }

        /// <summary>角色朝向跟随镜头 + 防御法宝几何(原 updatePlayerVisual)</summary>
        void UpdatePlayerVisual(float real)
        {
            for (int i = 0; i < Actors.Count; i++)
            {
                var P = Actors[i]; if (!P.IsPlayer) continue;
                P.Yaw = MathUtil.AngLerp(P.Yaw, P.Input.CamYaw + MathF.PI, 1 - MathF.Exp(-real * 16));
                SyncAim(P);
                Vec3 fwd = new Vec3(MathF.Sin(P.Yaw), 0, MathF.Cos(P.Yaw));
                UpdateGuardGeometry(P, real, P.AimDir, fwd);
                if (P.Input.CamMt > 0) P.Input.CamMt -= real;
                if (P.Lock != null && !LockValid(P, P.Lock)) LockDrop(P, true);      // 每帧校验锁定有效性
            }
        }
    }
}
