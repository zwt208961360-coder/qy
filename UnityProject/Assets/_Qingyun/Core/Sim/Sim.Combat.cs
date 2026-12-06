using System;

namespace Qingyun.Core
{
    /// <summary>伤害管线(护体真气 → 气血)、击杀、近身斩</summary>
    public partial class Sim
    {
        // ================= 护体真气 =================
        /// <summary>每帧: 转化计时 + 脱战(QI_DELAY 秒没受击)后每秒回 QI_REGEN×上限。</summary>
        void QiTick(Actor A, float dt)
        {
            if (A.QiConv > 0) A.QiConv -= dt;
            if (A.Qi < A.MaxQi && Time - A.QiHitT > T.MISC.QI_DELAY) A.Qi = MathF.Min(A.MaxQi, A.Qi + A.MaxQi * T.MISC.QI_REGEN * dt);
        }

        /// <summary>转化: 法力 → 护体真气(QI_RATIO:1, 每秒 QI_RATE 点); 法力枯竭/锁定中、御剑中、已满、硬直中不可。</summary>
        public bool QiChannel(Actor A, float dt)
        {
            if (A.Dead || A.Gone || A.CtlW != null || A.ManaLock > 0 || A.Dry || A.Ling <= 0 || A.Qi >= A.MaxQi || A.Stagger > 0) return false;
            float g = MathF.Min(T.MISC.QI_RATE * dt, MathF.Min(A.MaxQi - A.Qi, A.Ling / T.MISC.QI_RATIO));
            A.Qi += g; A.Ling -= g * T.MISC.QI_RATIO; A.QiConv = .12f;
            Events.QiShell(A, 0);
            return true;
        }

        // ================= 伤害 =================
        /// <summary>
        /// 对 B 结算 dmg 点伤害(已除过 B 的 pow)。from: 伤害来源点(击退方向)。
        /// 顺序: 无敌/死亡/god → 护体真气先吸收(余量才伤气血) → 气血; 返回 false 表示被无敌挡掉。罡风不经此函数(直接伤气血)。
        /// </summary>
        public bool HurtActor(Actor B, float dmg, Vec3 from)
        {
            if (B.Invuln > 0 || B.Dead || (B.IsPlayer && T.God)) return false;
            dmg = HookIncomingDamage(B, dmg, from); if (dmg <= 0) return false;
            if (B.MFog) { dmg *= .65f; if (Time - B.NoManaT > 1.5f) { Text(B.Chest, "化雾", "qi"); B.NoManaT = Time - .5f; } }      // 化雾: 伤害减免 35%
            B.QiHitT = Time;
            if (B.Qi > 0)
            {
                float ab = MathF.Min(B.Qi, dmg); B.Qi -= ab; dmg -= ab; B.Invuln = B.IsPlayer ? .9f : .7f; Events.QiShell(B, .3f); Sfx("ting");
                if (B.IsPlayer || B.Team == Team.Enemy) Text(B.Chest, MathUtil.JsRound(ab * 10) / 10 >= 1 ? ((int)MathUtil.JsRound(ab)).ToString() : ab.ToString("0.0"), "qi");
                if (B.Qi <= .001f) { B.Qi = 0; Text(B.Chest, "真气破", "stun"); Sfx("shatter"); Burst(B.Chest, 0x9fe8ff, 18, 8, .5f, .6f); }
                if (dmg < 1e-3f)
                {
                    if (B.IsPlayer) DoShake(.2f);
                    Vec3 d = B.Pos - from; d.Y = 0; if (d.LengthSq > 1e-4f) B.Kb += d.Normalized() * (B.IsPlayer ? 3 : 1.5f);
                    return true;
                }
            }
            B.Hp -= dmg; B.Invuln = B.IsPlayer ? .9f : .7f; Sfx("hit");
            bool near = B.IsPlayer || B.Team == Team.Enemy;
            if (near) Text(B.Chest, MathUtil.JsRound(dmg * 10) / 10 >= 1 ? ((int)MathUtil.JsRound(dmg)).ToString() : dmg.ToString("0.0"), B.IsPlayer ? "hurt" : (dmg >= 20 ? "crit" : "dmg"));
            Burst(B.Chest, B.IsPlayer ? 0xff6060 : 0xdff4ff, B.IsPlayer ? 14 : 6, 6, .35f, .4f);
            if (B.IsPlayer)
            {
                DoShake(.5f); Hitstop(.06f); Sfx("hurt");
                Vec3 d = B.Pos - from; d.Y = 0; if (d.LengthSq > 1e-4f) B.Kb = d.Normalized() * 9;
                if (B.ShieldUp) { B.ShieldUp = false; B.ShieldCd = .6f; }
                if (B.Hp <= 0) { B.Hp = 0; B.Dead = true; Mode = GameMode.Dead; Events.PlayerDefeated(); }
                else if (B.Hp < B.MaxHp * .35f) BarkKey("hurt", false);
            }
            else
            {
                Vec3 d = B.Pos - from; d.Y = 0; if (d.LengthSq > 1e-4f) B.Kb += d.Normalized() * 3;
                if (B.Hp <= 0) KillActor(B);
                else if (B.Kind == "yanwu" && !B.LowBark && B.Hp < B.MaxHp * .35f) { B.LowBark = true; BarkKey("boss_low", true); }
                else if (B.Kind == "lin" && !B.LowBark && B.Hp < B.MaxHp * .35f) { B.LowBark = true; BarkKey("ally_down", true); }
                else if (B.Kind == "puppet") BarkKey("puppet_hit", false);
                else if (B.Kind == "zhaoling" && !B.Phase2 && B.Hp < B.MaxHp * .5f)
                {
                    B.Phase2 = true; B.Ai.AtkMin *= .7f; B.Ai.AtkMax *= .7f; B.Ai.WaveP = MathF.Min(.5f, B.Ai.WaveP + .15f);
                    if (!BarkKey("zhaoling_phase2", true)) Bark("赵凌", "行啊你。那我也不收着了。", true);
                    DoShake(.5f);
                }
            }
            return true;
        }

        /// <summary>
        /// 凡人的刀箭 / 血星打修士(Sim.Mortal.cs 的 MortalStrike、Sim.Guanxing.cs 的 GxStrike): 走同一条伤害管线的轻量版 ——
        /// 钩子(HookIncomingDamage: 禅定罩、护体罡气、蝉蜕衣、各关减伤……)、化雾、护体真气照常; 但不给受击无敌、不顿帧、不打落防御法宝、击退轻,
        /// 否则箭雨一下下给的无敌反成了护身符(原 GxHurt 的手感)。返回 false = 整下被挡掉(无敌 / 死了 / 钩子吃光)。
        /// </summary>
        public bool HurtActorLight(Actor B, float dmg, Vec3 from)
        {
            if (B.Invuln > 0 || B.Dead || (B.IsPlayer && T.God)) return false;
            dmg = HookIncomingDamage(B, dmg, from); if (dmg <= 0) return false;
            if (B.MFog) { dmg *= .65f; if (Time - B.NoManaT > 1.5f) { Text(B.Chest, "化雾", "qi"); B.NoManaT = Time - .5f; } }
            B.QiHitT = Time;
            if (B.Qi > 0) { float ab = MathF.Min(B.Qi, dmg); B.Qi -= ab; dmg -= ab; Text(B.Chest, ((int)MathUtil.JsRound(MathF.Max(1, ab))).ToString(), "qi"); if (B.Qi <= .001f) { B.Qi = 0; Text(B.Chest, "真气破", "stun"); Sfx("shatter"); } }
            if (dmg > 1e-3f)
            {
                B.Hp -= dmg;
                Text(B.Chest, ((int)MathUtil.JsRound(MathF.Max(1, dmg))).ToString(), B.IsPlayer ? "hurt" : "dmg"); Burst(B.Chest, 0xff6060, 8, 5, .3f, .35f);
                if (B.IsPlayer) { DoShake(.25f); Sfx("hurt"); }
            }
            var d = B.Pos - from; d.Y = 0; if (d.LengthSq > 1e-4f) B.Kb += d.Normalized() * 2f;
            if (B.Hp <= 0 && !B.Dead) { B.Hp = 0; if (B.IsPlayer) { B.Dead = true; Mode = GameMode.Dead; Events.PlayerDefeated(); } else KillActor(B); }
            return true;
        }

        public void KillActor(Actor B)
        {
            B.Hp = 0; B.Dead = true;
            int left = 0; for (int i = 0; i < Actors.Count; i++) { var X = Actors[i]; if (X != B && X.Team == Team.Enemy && !X.Dead && !X.Phantom) left++; }
            if (left == 0) { SlowK = .25f; SlowT = 1.2f; EndT = 1.8f; Hitstop(.2f); DoShake(.9f); }      // 击杀慢动作只在最后一个敌人倒下时触发
            else { DoShake(.35f); Hitstop(.05f); if (B.Team == Team.Enemy) BarkKey("win_minion", false); }
            Burst(B.Chest, 0xffffff, left > 0 ? 30 : 60, 12, 1, .9f);
            if (B.Kind == "yanwu") BarkKey("win_boss", true);
            foreach (var w in Weapons) if (w.Owner == B) { if (w.State == WState.Fly) EndFly(w); if (w.State != WState.Idle) KnockDown(w, 99); }
            B.ShieldUp = false;
            Events.ActorKilled(B);
        }

        // ================= 近身斩 =================
        /// <summary>A 胸口到 B 碰撞胶囊表面的距离</summary>
        public float HbDist(Actor A, Actor B)
        {
            Vec3 mp = B.HbB - B.HbA; float l2 = mp.LengthSq, t = l2 > 1e-8f ? MathUtil.Clamp((A.Chest - B.HbA).Dot(mp) / l2, 0, 1) : 0;
            Vec3 mq = B.HbA + mp * t; return MathF.Max(0, mq.DistanceTo(A.Chest) - B.HbR);
        }

        Vec3 FacingOf(Actor A) => new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw));

        /// <summary>最近的敌方存活角色(正前方的略优先), 到碰撞盒 ≤ range。</summary>
        public Actor MeleeTarget(Actor A, float range)
        {
            Vec3 g1 = A.IsPlayer ? new Vec3(-MathF.Sin(A.Input.CamYaw), 0, -MathF.Cos(A.Input.CamYaw)) : FacingOf(A);
            Actor best = null; float bs = 1e9f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Dead || B.Gone || B.Team == A.Team || (A.IsPlayer ? B.Hid : !CanSee(A, B))) continue;
                float d = HbDist(A, B); if (d > range) continue;
                Vec3 g2 = B.Pos - A.Pos; g2.Y = 0; float l = g2.Length; bool front = l < .3f || (g2 / l).Dot(g1) > .3f;
                float sc = d * (front ? 1 : 1.6f); if (sc < bs) { bs = sc; best = B; }
            }
            return best;
        }

        /// <summary>B 的防御法宝是否罩住来自 A 的攻击: 黑煞全向; 随身剑/玉盾要朝向 A(±80°)</summary>
        public bool GuardCovers(Actor B, Actor A)
        {
            if (B.DefKind == DefKind.Qi) return true;
            Vec3 g1 = B.IsPlayer ? B.AimDir : B.GuardAim.HasValue ? B.GuardAim.Value : FacingOf(B);
            Vec3 g2 = (A.Chest - B.Chest).Normalized(); return g1.Dot(g2) > .17f;
        }

        /// <summary>近身斩起手: 扣法力/起冷却/前冲/起挥剑动画(挥到 40% 时 MeleeResolve 一次性结算)。</summary>
        /// <param name="at">AI 拆器械: 面前没人时对着这座器械挥(玩家对着镜头方向的器械挥, 同一规则; 第五章登船的邪修用, Sim.RescueShip.cs)。</param>
        public bool MeleeSlash(Actor A) => MeleeSlash(A, null);
        public bool MeleeSlash(Actor A, Structure at)
        {
            if (A.Dead || A.Gone || A.Stagger > 0 || A.MeleeCd > 0 || A.SlashT > 0 || !A.Loadout.Guard || A.Def.Shield.Broken || Ready > 0) return false;
            var tg = MeleeTarget(A, T.MISC.MELEE_RANGE);
            Vec3 fwd0 = A.IsPlayer ? new Vec3(-MathF.Sin(A.Input.CamYaw), 0, -MathF.Cos(A.Input.CamYaw)) : at != null && at.Boxes.Count > 0 ? MachineAim(A, at) : FacingOf(A);
            if (tg == null && ((!A.IsPlayer && at == null) || MeleeStructure(A, fwd0) == null)) return false;      // 面前没人: 玩家可以对着器械挥(拆器械); AI 只在指定了器械时挥, 不空挥
            float cost = T.MISC.MELEE_COST * CostK(A.Def.Shield.Q);
            if (A.Ling < cost) { if (A.IsPlayer && Time - A.NoManaT > 1) { Text(A.Chest, "法力不足", "hurt"); A.NoManaT = Time; } return false; }
            A.Ling -= cost; A.MeleeCd = T.MISC.MELEE_CD; A.SlashMax = A.SlashT = T.MISC.MELEE_T; A.SlashHit = false; A.SlashTgt = tg; A.CastT = MathF.Max(A.CastT, .35f);
            A.ShieldUp = false; A.ShieldCd = MathF.Max(A.ShieldCd, .12f);
            A.SlashDir = tg != null ? (tg.Chest - A.Chest).Normalized() : fwd0; A.SlashYaw = MathUtil.LookYaw(A.SlashDir.X, A.SlashDir.Z);
            if (tg != null && HbDist(A, tg) > 1.2f) { A.Kb.X += MathF.Sin(A.SlashYaw) * T.MISC.MELEE_LUNGE; A.Kb.Z += MathF.Cos(A.SlashYaw) * T.MISC.MELEE_LUNGE; }      // 自动前冲一小步
            Sfx("slash"); return true;
        }

        /// <summary>斩击结算: 锥形范围(MELEE_CONE)内每个目标一次; 同时斩落锥内敌方飞剑(剑气太重不可斩)。返回命中人数。</summary>
        public int MeleeResolve(Actor A)
        {
            float cosH = MathF.Cos(T.MISC.MELEE_CONE * .5f * MathF.PI / 180f), R = T.MISC.MELEE_REACH;
            if (A.SlashTgt != null && !A.SlashTgt.Dead) A.SlashDir = (A.SlashTgt.Chest - A.Chest).Normalized();      // 前冲后重新瞄向目标
            Vec3 dir = A.SlashDir; int hits = 0;
            if (WeaponShapes.On) hits = MeleeSweep(A, dir, R);      // 随身剑的体: 扫过扇面的线段, 能被凡人的盾板挡(Sim.WeaponShapes.cs)
            else for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Dead || B.Gone || B.Team == A.Team || B.Invuln > 0) continue;
                if (HbDist(A, B) > R) continue;
                Vec3 md = B.Chest - A.Chest; float L = md.Length;
                if (L > 1e-4f && (md / L).Dot(dir) < cosH && HbDist(A, B) > .8f) continue;
                MeleeHitActor(A, B); hits++;
            }
            for (int i = 0; i < Weapons.Count; i++)
            {
                var w = Weapons[i]; if (w.State != WState.Fly || w.Team == A.Team || w.Kind != WeaponKind.Sword) continue;
                Vec3 md = w.Pos - A.Chest; float L = md.Length; if (L > R + 1 || L < 1e-4f || (md / L).Dot(dir) < cosH) continue;
                Text(w.Pos, "斩落", "clash"); Sfx("clash"); if (A.IsPlayer) Hitstop(.03f); KnockDown(w); HitDur(w, T.MISC.MELEE_CUT, A.St.Pow); Burst(w.Pos, 0xdff4ff, 10, 8, .35f, .45f);
            }
            if (hits == 0)      // 没砍到人: 剑落在面前的器械上(敌我同规则; 伤害 = 近身斩伤害 × 结构系数 × 境界系数, 与飞剑打建筑同一套)
            {
                var st = MeleeStructure(A, dir);
                if (st != null)
                {
                    float dmg = T.Sword.Dmg * T.MISC.MELEE_DMG * A.St.Pow * A.St.SwordK * DmgK(A.Def.Shield.Q) * MeleeSectK(A);
                    DamageStructure(st, dmg * StructDmgK * StructRealmK(A), A); Events.StructureHit(st, A.Chest + dir * 1.5f, A); Sfx("clash"); if (A.IsPlayer) Hitstop(.03f);
                }
            }
            return hits;
        }

        /// <summary>近身斩够得着的器械(Structure.IsMachine: 守城器械、床弩、拒马; 墙和房子不算, 否则贴墙举盾会变成砍墙): 沿挥剑方向在 MELEE_REACH 内取最近的一座未毁、可破坏的(没有返回 null)。</summary>
        /// <summary>玩家面前(镜头朝向)有没有近身斩够得着的器械。</summary>
        public bool MeleeMachineAhead(Actor A) => MeleeStructure(A, new Vec3(-MathF.Sin(A.Input.CamYaw), 0, -MathF.Cos(A.Input.CamYaw))) != null;

        /// <summary>从 A 的胸口指向器械最高那个盒子中心的方向(拆器械挥剑用)。</summary>
        static Vec3 MachineAim(Actor A, Structure s)
        {
            var b = s.Boxes[0]; foreach (var x in s.Boxes) if (x.Y1 > b.Y1) b = x;
            var d = new Vec3(b.X, (b.Y0 + b.Y1) * .5f, b.Z) - A.Chest; return d.LengthSq > 1e-6f ? d.Normalized() : new Vec3(MathF.Sin(A.Yaw), 0, MathF.Cos(A.Yaw));
        }

        Structure MeleeStructure(Actor A, Vec3 dir)
        {
            if (!Env.Destructible) return null;
            for (float d = .6f; d <= T.MISC.MELEE_REACH + .01f; d += .6f)
            {
                var s = StructureAt(A.Chest + dir * d, .5f);
                if (s != null && s.IsMachine && !s.Indestructible && s.State != StructState.Destroyed) return s;
            }
            return null;
        }

        void MeleeHitActor(Actor A, Actor B)
        {
            float q = A.Def.Shield.Q, dmg = T.Sword.Dmg * T.MISC.MELEE_DMG * A.St.Pow * A.St.SwordK * DmgK(q) * MeleeSectK(A);      // 青云随身剑近身斩最强
            if (B.ShieldUp && GuardCovers(B, A))
            {
                var F = FabOf(B); var d = DefObjOf(B); bool perfect = F.Perfect && (B.ShieldT <= WinOf(B) || B.Grace > 0);
                float pk = MathUtil.Clamp(dmg / T.Sword.Dmg, .4f, 6), cost = dmg * F.BlockK * CostK(d.Q);
                B.NBlock++; if (B.DefKind == DefKind.Qi) B.Def.Qi.Pulse = .2f;
                Vec3 mp = (A.Chest + B.Chest) * .5f;
                if (perfect) { BreakThrough(B, dmg * RealmDmgK(A, B) / B.St.Pow, DefHit(B, d, F.WearP * pk, A.St.Pow), A.Chest); ParryOK(B, mp, "精防·弹开"); A.Stagger = MathF.Max(A.Stagger, .7f); A.SlashT = MathF.Min(A.SlashT, .05f); Text(A.Chest, "被弹开", "stun"); }
                else { Text(mp, "挡", "clash"); BlockSfx(B); Burst(mp, 0xdff4ff, 8, 6, .3f, .4f); B.Ling -= cost; BreakThrough(B, dmg * RealmDmgK(A, B) / B.St.Pow, DefHit(B, d, F.WearN * pk, A.St.Pow * A.St.SwordK), A.Chest); if (F.HurtAtk) DefHit(A, A.Def.Shield, T.MISC.MELEE_WEAR, B.St.Pow); }
                if (B.Ling < 0) { B.Ling = 0; ShieldBreak(B); }
                return;
            }
            if (HurtActor(B, dmg * RealmDmgK(A, B) / B.St.Pow, A.Chest)) { Burst(B.Chest, 0xfff2b0, 16, 11, .35f, .6f); if (A.IsPlayer || B.IsPlayer) { DoShake(.3f); Hitstop(.07f); } WudaoMeleeHit(A, B); }      // 沸血经的拳留内伤(Sim.Wudao.cs)
        }
    }
}
