using System;

namespace Qingyun.Core
{
    /// <summary>移动 / 每帧通用更新(法力、冷却、耐久自愈) / 罡风 / 防御法宝碰撞几何</summary>
    public partial class Sim
    {
        /// <summary>
        /// 邪道站在己方云雾里回法力的倍率(基础回复: 地面 4%/秒, 腾空减半, 举盾减半)。
        /// 2026-12-05 由 2.2 降到 1.4: 开房间平衡测试里雾都人均花掉的法力是别派的两倍多, 多出来的全变成了破雾束(见 Docs/BALANCE_门派房间.md)。
        /// </summary>
        public const float MistLingK = 1.4f;
        /// <summary>化雾: 站在己方云里每秒回复的气血(占气血上限)。</summary>
        public const float MistHealK = .02f;

        void PushOut(ref Vec3 pos, float rad)
        {
            foreach (var c in Env.Colliders)
            {
                if (pos.Y > c.Y1 || pos.Y + 1.7f < c.Y0) continue;
                float dx = pos.X - c.X, dz = pos.Z - c.Z, m = c.R + rad;
                if (dx * dx + dz * dz < m * m) { float d = MathF.Sqrt(dx * dx + dz * dz); if (d > 1e-4f) { pos.X = c.X + dx / d * m; pos.Z = c.Z + dz / d * m; } }
            }
            PushOutBoxes(ref pos, rad);      // 结构盒子: 见 Sim.Ground.cs(能踩上去的不挡, 头顶以上的不挡)
        }

        /// <summary>
        /// 通用移动: mv 为期望方向(腾空时含竖直), 惯性、法力消耗(遁)、地形/碰撞都在这里, 玩家和 AI 完全一样。
        /// 速度 = BASE_RUN×遁速 ×(遁1.7; 举盾×slow; 硬直×.3; 水汽×.85; 转真气×QI_MOVE; 束缚×orb.slow)。
        /// </summary>
        public void MoveActor(Actor A, Vec3 mv, bool dashWant, float dt)
        {
            if (AirOnly && !A.Dead && !A.CloudBroken) { A.Fly = true; A.OnGround = false; }
            bool merging = A.MergeT > 0, bloodDashing = A.BloodDashT > 0; Vec3 moveFrom = A.Pos;
            if (merging) { mv = A.MergeDir; dashWant = false; }
            else if (bloodDashing) { mv = A.BloodDashDir; dashWant = false; }
            bool moving = mv.LengthSq > .0001f;
            float spd = merging ? T.Sword.Speed * A.St.Wspd * A.MergeK : T.MISC.BASE_RUN * A.St.Spd * (bloodDashing ? 2.4f : 1f);
            A.Dashing = moving && dashWant && A.Ling > 4 && A.Stagger <= 0 && A.Bind <= 0 && A.MoveLockT <= 0;         // 举盾时也可以遁
            if (A.Dashing) { spd *= 1.7f; A.Ling -= 5 * dt; }
            if (!merging && !bloodDashing) { if (A.ShieldUp) spd *= FabOf(A).Slow; if (A.Stagger > 0) spd *= .3f; if (A.Mslow) spd *= .85f; if (A.QiConv > 0) spd *= T.MISC.QI_MOVE; if (A.Bind > 0) spd *= T.Orb.Slow; if (A.ZhefuT > 0) spd *= ZhefuSpd; spd *= WxMoveK(A); if (A.RootT > 0 || A.TiaoxiT > 0) spd = 0; }      // 定身(金刚杵/狮子吼): 走不动, 击退照常
            float k = 1 - MathF.Exp(-dt * (A.OnGround ? 10 : A.Fly ? 3.6f : 4));        // 有惯性: 起步/收步有缓冲, 腾空更明显
            A.Vel.X = MathUtil.Lerp(A.Vel.X, mv.X * spd, k); A.Vel.Z = MathUtil.Lerp(A.Vel.Z, mv.Z * spd, k); A.Vel.Y = A.Fly ? MathUtil.Lerp(A.Vel.Y, mv.Y * spd, k) : 0;
            if (A.TiyunT > 0 && A.Fly) A.Vel.Y = A.TiyunV;      // 梯云纵: 竖直速度直接给定(Sim.NewFabao.cs)
            float nx = A.Pos.X + (A.Vel.X + A.Kb.X) * dt, nz = A.Pos.Z + (A.Vel.Z + A.Kb.Z) * dt;
            if (A.Fly) { A.Pos.X = nx; A.Pos.Z = nz; float rr = MathF.Sqrt(nx * nx + nz * nz); if (rr > Env.FlyRadius) { A.Pos.X *= Env.FlyRadius / rr; A.Pos.Z *= Env.FlyRadius / rr; } }
            else if (Env.Walkable(nx, nz)) { A.Pos.X = nx; A.Pos.Z = nz; }
            else if (Env.Walkable(nx, A.Pos.Z)) A.Pos.X = nx;
            else if (Env.Walkable(A.Pos.X, nz)) A.Pos.Z = nz;
            A.Kb *= MathF.Exp(-dt * 8);
            PushOut(ref A.Pos, A.HbR + .02f);
            float g = GroundAt(A.Pos.X, A.Pos.Y, A.Pos.Z, A.HbR * .85f);      // 地面 = 地形与脚下可踩的盒子顶(楼板/楼梯/瓦砾/矮墙/屋顶), 见 Sim.Ground.cs
            if (A.Fly)
            {
                float ny = MathF.Min(T.SKY.CEIL, A.Pos.Y + (A.Vel.Y + A.Kb.Y) * dt);
                ny = HeadClamp(A, A.Pos.Y, ny, out bool bump); if (bump && A.Vel.Y > 0) A.Vel.Y = 0;      // 屋顶/楼板挡住向上飞
                A.Pos.Y = ny; A.Vy = 0; A.OnGround = false;
                float minY = MathF.Max(g, Env.MinFlyY) + .25f; if (A.Pos.Y < minY) { A.Pos.Y = minY; if (A.Vel.Y < 0) A.Vel.Y = 0; }
                if (A.WantLand && !AirOnly && A.Pos.Y <= g + .3f && g > -2) { A.Fly = false; A.OnGround = true; }
            }
            else if (A.Pos.Y < Env.FallY && A.Pos.Y < g - 3)
            {
                A.Pos = new Vec3(Env.SpawnX, FloorAt(Env.SpawnX, Env.SpawnZ), Env.SpawnZ); A.Vy = 0; A.Vel = Vec3.Zero;
                if (A.IsPlayer) Text(A.Chest, "坠崖·回坪", "hurt");
            }
            else if (A.OnGround) { if (g < A.Pos.Y - .7f) A.OnGround = false; else A.Pos.Y = g; }
            if (!A.OnGround && !A.Fly)
            {
                A.Vy -= 22 * dt; float ny = A.Pos.Y + A.Vy * dt;
                if (A.Vy > 0) { ny = HeadClamp(A, A.Pos.Y, ny, out bool bump); if (bump) A.Vy = 0; }      // 起跳撞头
                A.Pos.Y = ny; if (A.Pos.Y <= g && A.Vy <= 0) { A.Pos.Y = g; A.Vy = 0; A.OnGround = true; }
            }
            if (AirOnly)
            {
                // 云海战场的安全高度下限：云散坠落也会被托住，不能落到村落上空。
                const float cloudFloor = -5.75f;
                if (A.Pos.Y < cloudFloor) { A.Pos.Y = cloudFloor; A.Vy = 0; if (A.Vel.Y < 0) A.Vel.Y = 0; }
                A.LowAltitudeWarnT = MathF.Max(0, A.LowAltitudeWarnT - dt);
                if (A.Pos.Y < -3.2f && A.LowAltitudeWarnT <= 0 && (A.IsPlayer || A.Evil))
                {
                    string warning = A.Evil ? "底下是凡人地界，别露了行迹" : "下面有凡人，别把邪修往下引";
                    Events.Bark(A.Name, warning); A.LowAltitudeWarnT = 7f;      // 只喊一声, 不再同时弹同一句提示
                }
            }
            FormationPush(A, merging);      // 血池大阵挡住正道(Sim.Formation.cs)
            PalaceSealPush(A, merging);     // 古修洞府正殿禁制挡住双方(Sim.PalaceSeal.cs)
            SiegeDomePush(A);               // 皇城护城大阵挡住邪道(Sim.Evil5.cs)
            TempleWardPush(A);              // 灵光寺护寺金光挡住邪道(Sim.EvilTemple.cs)
            if (merging) { UpdateBoxes(A); MergeContact(A, moveFrom, A.Pos); MergeStructures(A); }
            A.Hspeed = A.Vel.Length;
        }

        void MergeContact(Actor A, Vec3 from, Vec3 to)
        {
            float vx = to.X - from.X, vy = to.Y - from.Y, vz = to.Z - from.Z;
            float lenSq = vx * vx + vy * vy + vz * vz;
            foreach (var B in Actors)
            {
                if (B == A || B.Dead || B.Team == A.Team || A.MergeHit.Contains(B)) continue;
                Vec3 c = B.Chest; float t = lenSq > .0001f ? MathUtil.Clamp(((c.X - from.X) * vx + (c.Y - from.Y) * vy + (c.Z - from.Z) * vz) / lenSq, 0, 1) : 0;
                float dx = c.X - (from.X + vx * t), dy = c.Y - (from.Y + vy * t), dz = c.Z - (from.Z + vz * t); float rr = B.HbR + .72f;
                if (dx * dx + dy * dy + dz * dz > rr * rr) continue;
                A.MergeHit.Add(B);
                float dmg = T.Sword.Dmg * 2f * A.St.Pow * A.St.SwordK;
                if (B.ShieldUp && GuardCovers(B, A))
                {
                    var def = DefObjOf(B); var fab = FabOf(B); float pk = MathUtil.Clamp(dmg / T.Sword.Dmg, .4f, 6);
                    float cost = dmg * fab.BlockK * CostK(def.Q); B.NBlock++; if (B.DefKind == DefKind.Qi) B.Def.Qi.Pulse = .2f;
                    B.Ling -= cost; BreakThrough(B, dmg * RealmDmgK(A, B) / MathF.Max(.1f, B.St.Pow), DefHit(B, def, fab.WearN * pk, A.St.Pow * A.St.SwordK), A.Chest);      // 破防: 合剑打碎法宝, 余势伤人
                    Text((A.Chest + B.Chest) * .5f, "合剑被挡", "clash"); BlockSfx(B); Burst(B.Chest, 0xdff4ff, 14, 8, .35f, .55f);
                    if (B.Ling < 0) { B.Ling = 0; ShieldBreak(B); }
                }
                else if (HurtActor(B, dmg * RealmDmgK(A, B) / MathF.Max(.1f, B.St.Pow), A.Chest))
                {
                    B.Stagger = MathF.Max(B.Stagger, .45f); Burst(B.Chest, 0x9feaff, 24, 12, .45f, .9f);
                    if (A.IsPlayer || B.IsPlayer) { DoShake(.45f); Hitstop(.1f); }
                }
            }
        }

        /// <summary>高空罡风: 飞得越高掉血越快(玩家与 AI 同样; 直接伤气血, 不经护体真气)。AI 会避开罡风区。</summary>
        void WindHurt(Actor A, float dt)
        {
            if (A.Dead || !A.Fly) return;
            var sk = T.SKY;
            if (!A.IsPlayer && A.Pos.Y > sk.WARN_Y) { A.Pos.Y -= 9 * dt; A.Vel.Y = MathF.Min(A.Vel.Y, -2); }
            float r = sk.WindRate(A.Pos.Y); if (r == 0) return;
            if (A.IsPlayer && T.God) return;
            A.Hp -= A.MaxHp * r * dt; A.WindT -= dt;
            if (A.WindT <= 0) { A.WindT = .9f; Text(A.Chest, "罡风", "hurt"); if (A.IsPlayer) DoShake(.15f); }
            if (A.Hp <= 0) { A.Hp = 0; if (A.IsPlayer) { A.Dead = true; Mode = GameMode.Dead; Events.PlayerDefeated(); } else KillActor(A); }
        }

        /// <summary>
        /// 每帧通用: 碰撞盒、无敌/冷却、法力(防御持续耗, 回复随修为, 枯竭锁定 1.5 秒)、防御法宝耐久自愈、近身斩计时。
        /// </summary>
        public void UpdateActorCommon(Actor A, float dt)
        {
            WindHurt(A, dt);
            UpdateBoxes(A);
            if (A.Dead) return;
            A.BeamCd = MathF.Max(0, A.BeamCd - dt); A.PalmCd = MathF.Max(0, A.PalmCd - dt);
            if (A.MergeT > 0) { A.MergeT = MathF.Max(0, A.MergeT - dt); A.Ling -= MergeDrain * A.MergeK * dt; if (A.Ling <= 0) { A.Ling = 0; A.MergeT = 0; } if (A.MergeT <= 0) A.BlinkCd = MathF.Max(A.BlinkCd, MergeCd); } A.BloodDashT = MathF.Max(0, A.BloodDashT - dt);
            TickBlood(A, dt);
            HookTick(A, dt);
            if (A.Bind > 0) A.Bind -= dt;
            A.MistCd = MathF.Max(0, A.MistCd - dt); A.Invuln = MathF.Max(0, A.Invuln - dt); A.ShieldCd = MathF.Max(0, A.ShieldCd - dt); A.WaveCd = MathF.Max(0, A.WaveCd - dt);
            A.BlinkCd = MathF.Max(0, A.BlinkCd - dt); A.SwordCd = MathF.Max(0, A.SwordCd - dt); A.CastT = MathF.Max(0, A.CastT - dt);
            QiTick(A, dt); A.RecallSlow = MathF.Max(0, A.RecallSlow - dt); A.Stagger = MathF.Max(0, A.Stagger - dt); A.Grace = MathF.Max(0, A.Grace - dt); A.MeleeCd = MathF.Max(0, A.MeleeCd - dt);
            if (A.SlashT > 0)
            {
                A.SlashT -= dt;
                if (!A.SlashHit && A.SlashMax - A.SlashT >= A.SlashMax * .4f) { A.SlashHit = true; MeleeResolve(A); }
                if (A.Stagger > 0) A.SlashT = 0;
            }
            if (A.ShieldUp)
            {
                A.ShieldT += dt; A.Ling -= FabOf(A).Hold * CostK(DefObjOf(A).Q) * dt;      // 举盾本身耗得很少
                if (A.Ling <= 0) { A.Ling = 0; ShieldBreak(A); }
            }
            var D = A.Def; var cur = A.ShieldUp ? DefObjOf(A) : null;
            if (cur != D.Shield) DurTick(D.Shield, dt); if (cur != D.Jade) DurTick(D.Jade, dt); if (cur != D.Qi) DurTick(D.Qi, dt);
            A.ManaLock = MathF.Max(0, A.ManaLock - dt); bool air = AirOnly;
            if (A.Fly && !air && T.CloudRide.Drain != 0) A.Ling -= T.CloudRide.Drain * (A.Hspeed > 1.5f ? 1 : .4f) * dt;      // 腾云聚成后默认不再耗法力(drain 可调)
            if (A.Ling <= 0) { A.Ling = 0; if (!A.Dry) { A.Dry = true; A.ManaLock = 1.5f; if (A.IsPlayer) Text(A.Chest, "法力枯竭", "hurt"); } }
            else if (A.ManaLock <= 0) A.Dry = false;
            if (!A.Dashing && A.ManaLock <= 0) A.Ling = MathF.Min(A.MaxLing, A.Ling + A.MaxLing * .04f * (A.Fly && !air ? .5f : 1) * (A.ShieldUp ? .5f : 1) * (A.Evil && A.InMist != null && A.InMist.Team == A.Team ? MistLingK : 1f) * (A.InLampAura ? XD.LAMP_LING_K : 1f) * (A.TiaoxiT > 0 ? TiaoxiLingK : 1f) * WudaoLingK(A) * dt);   // 邪道在己方雾内回蓝 ×MistLingK | 心灯灵光内正道 ×LAMP_LING_K | 回复: 地面 4%/秒, 腾空 2%/秒, 举盾减半
            A.Ling = MathF.Min(A.MaxLing, A.Ling);
            TickTiaoxi(A, dt);      // 青云调息: 计时 / 真气 / 回血
            TickXSkill(A, dt);      // 禅定罩 / 蛰伏计时(Sim.XSkill.cs)
            if (A.Mheal && A.Hp < A.MaxHp) A.Hp = MathF.Min(A.MaxHp, A.Hp + A.MaxHp * MistHealK * OtherHealK(A) * dt);      // 化雾: 己方云里每秒回 2% 气血
        }

        /// <summary>
        /// 防御法宝的碰撞几何(原 updateGuardVisual 中参与判定的部分): 随身剑线段 sh.A/B、玉盾局部坐标系 jd.*、背剑↔举起的过渡、近身斩挥剑位置。
        /// aim: 朝向(玩家=镜头方向, AI=朝目标/来剑), fwd: 角色水平朝向。
        /// </summary>
        public void UpdateGuardGeometry(Actor A, float dt, Vec3 aim, Vec3 fwd)
        {
            var D = A.Def; var sh = D.Shield; var jd = D.Jade; var qi = D.Qi;
            Vec3 f = aim; f.Y *= .7f; f = f.Normalized();
            Vec3 rgt = new Vec3(-fwd.Z, 0, fwd.X);
            sh.K = MathUtil.Lerp(sh.K, A.ShieldUp && A.DefKind == DefKind.Sword ? 1 : 0, 1 - MathF.Exp(-dt * 20));
            Vec3 raise = A.Pos + new Vec3(0, 1.2f, 0) + f * 1.35f;
            Vec3 back = new Vec3(0, 1.05f, -.32f).RotatedYXZ(A.LeanX, A.Yaw, A.LeanZ);      // 背剑: 骨架根局部系 → 世界
            back = new Vec3(back.X + A.Pos.X, back.Y + A.Pos.Y + (A.Fly && !A.Dead ? .1f : 0), back.Z + A.Pos.Z);
            sh.C = Vec3.Lerp(back, raise, sh.K);
            sh.Bd = (rgt + Vec3.Up * .3f).Normalized();
            Vec3 carry = (Vec3.Up + rgt * .5f + fwd * -.3f).Normalized().RotatedYXZ(A.LeanX, A.Yaw, A.LeanZ);
            Vec3 dirNow = Vec3.Lerp(carry, sh.Bd, sh.K).Normalized();
            if (A.SlashT > 0)          // 近身斩: 随身剑在身前水平扫过 ±MELEE_CONE/2 的弧(缓入缓出)
            {
                float u = 1 - A.SlashT / A.SlashMax, e = u * u * (3 - 2 * u), ang = A.SlashYaw + MathUtil.Lerp(1, -1, e) * T.MISC.MELEE_CONE * .5f * MathF.PI / 180f;
                dirNow = new Vec3(MathF.Sin(ang), -.12f + .2f * MathF.Sin(MathF.PI * u), MathF.Cos(ang)).Normalized(); sh.K = 1;
                sh.C = new Vec3(A.Pos.X + dirNow.X * 1.0f, A.Pos.Y + 1.2f + dirNow.Y * 1.0f, A.Pos.Z + dirNow.Z * 1.0f);
            }
            sh.Dir = dirNow;
            sh.A = sh.C - sh.Bd * sh.Hl; sh.B = sh.C + sh.Bd * sh.Hl;
            bool isJade = A.ShieldUp && A.DefKind == DefKind.Jade;
            jd.K = MathUtil.Lerp(jd.K, isJade ? 1 : 0, 1 - MathF.Exp(-dt * 20));
            jd.F = f; jd.Rg = Vec3.Up.Cross(f).Normalized(); jd.Up2 = f.Cross(jd.Rg);
            jd.C = A.Pos + new Vec3(0, 1.2f, 0) + f * 1.5f;
            qi.K = MathUtil.Lerp(qi.K, A.ShieldUp && A.DefKind == DefKind.Qi ? 1 : 0, 1 - MathF.Exp(-dt * (A.ShieldUp ? 12 : 7))); qi.Pulse = MathF.Max(0, qi.Pulse - dt);
        }
    }
}

