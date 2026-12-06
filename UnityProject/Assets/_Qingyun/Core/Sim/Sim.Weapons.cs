using System;

namespace Qingyun.Core
{
    /// <summary>法宝状态机: 袖中 → 飞行 → 召回/击落; 碰撞(防御法宝/对撞/身体)、精防反震与附加效果。</summary>
    public partial class Sim
    {
        public void SlotPos(Weapon w, out Vec3 pos, out Vec3 dir) => Env.WeaponSlot(w, out pos, out dir);

        public void SegOf(Weapon w)
        {
            if (w.Kind == WeaponKind.Wave)
            {
                Vec3 ax = Vec3.Up.Cross(w.Dir).Normalized();
                w.A = w.Pos - ax * w.Hl; w.B = w.Pos + ax * w.Hl;
            }
            else { w.A = w.Pos - w.Dir * w.Hl; w.B = w.Pos + w.Dir * w.Hl; }
        }

        void CtlClear(Weapon w) { var A = w.Owner; if (A.CtlW == w) A.CtlW = null; w.Ctl = null; }

        public void EndFly(Weapon w)
        {
            if (w.Ctl != null) CtlClear(w);
            if (w.IsPalm) Disperse(w.Pos, T.Palm.Disperse * MathF.Max(1, w.Hl / T.Palm.Hl), w.Team);      // 高级雾都心法放大的掌风: 散雾范围同比放大
            if (w.Kind == WeaponKind.Wave) { w.State = WState.Idle; return; }
            if (w.Reflected) { w.Reflected = false; w.Team = w.Owner.Team; }
            w.State = WState.Return; w.Target = null; w.TgtAct = null; w.HomeT = 0; w.Hit.Clear(); w.DetourT = 0; w.Aimed = false; w.Age = 0;
        }

        public void KnockDown(Weapon w, float t = -1)
        {
            if (t < 0) t = T.MISC.DOWN_T;
            if (w.Ctl != null) CtlClear(w);
            if (w.Kind == WeaponKind.Wave) { EndFly(w); return; }
            w.State = WState.Down; w.DownT = t; w.Vel = w.Dir * 2; w.Vel.X += Rng.Range(-1, 1); w.Vel.Y += 4; w.Vel.Z += Rng.Range(-1, 1);
            w.Reflected = false; w.Team = w.Owner.Team; w.Target = null; w.TgtAct = null; w.Aimed = false;
            Burst(w.Pos, 0xffffff, 10, 6, .35f, .45f);
        }

        /// <summary>被 X 精准防御后, 来剑反震回去, 威力取反震者的 pow。</summary>
        /// <summary>这件法宝此刻是不是「玩家自己打出去的」: 玩家的剑被别人精准防御弹回之后就不算了(顿帧/震屏只跟玩家自己的出手走)。</summary>
        bool PlayerOwns(Weapon w) => w.Owner != null && w.Owner.IsPlayer && !w.Reflected;

        public void Reflect(Weapon w, Actor X)
        {
            var T2 = NearestFoe(X, w.Pos);
            w.Team = X.Team; w.Reflected = true; w.State = WState.Fly; w.Speed = 32 * X.St.Wspd; w.Life = 40; w.Hit.Clear(); w.DetourT = 0;
            w.Dir = T2 != null ? (T2.Chest - w.Pos).Normalized() : -w.Dir;
            w.Dmg = T.MISC.REFLECT_DMG * X.St.Pow; w.AtkPow = X.St.Pow; w.Target = null; w.TgtAct = T2; w.HomeT = .6f; w.Aimed = false;
        }

        /// <summary>
        /// 精防附加效果: 由防御者的功法决定(玩家与 AI 同一规则)。
        /// 青云心法 → 弹刀: 来剑反震并灌注剑气(威力随层数略增); 雾都心法 → 迟滞: 来剑击落, 其主人的法宝召回迟滞;
        /// 无功法 → 干净击落 + 攻方短暂不能发剑。
        /// </summary>
        public void PerfectRider(Weapon w, Actor X)
        {
            var O = w.Owner; int ql = GongfaLv(X, "qingyun"), wl = GongfaLv(X, "wudu");
            if (w.Ctl != null) CtlClear(w);
            if (ql > 0)
            {
                Reflect(w, X); w.Dmg *= 1 + T.MISC.RIDER_REFLECT_LV * (ql - 1);
                Text(w.Pos, "弹刀", "clash"); Text(w.Pos + new Vec3(0, .5f, 0), "灌注", "stun");
            }
            else if (wl > 0)
            {
                KnockDown(w); O.RecallSlow = T.MISC.RIDER_SLOW_T; w.SlowR = true; w.Tint = true;
                Text(w.Pos, "迟滞", "stun"); Text(w.Pos + new Vec3(0, .5f, 0), "召回迟滞", "clash"); Burst(w.Pos, 0x9fd8f0, 14, 4, .7f, .7f);
            }
            else
            {
                KnockDown(w); O.SwordCd = MathF.Max(O.SwordCd, T.MISC.RIDER_STAGGER); O.BeamCd = MathF.Max(O.BeamCd, T.MISC.RIDER_STAGGER * .5f); Text(w.Pos, "击落", "clash");
            }
        }

        void MoveReturn(Weapon w, float dt)
        {
            SlotPos(w, out var o, out _);
            float dx = o.X - w.Pos.X, dy = o.Y - w.Pos.Y, dz = o.Z - w.Pos.Z, d = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
            if (d < .45f) { w.State = WState.Orbit; w.SlowR = false; w.Tint = false; return; }
            float sp = (22 + d * 2.2f) / (w.SlowR || w.Owner.RecallSlow > 0 ? T.MISC.RIDER_SLOW_K : 1);
            w.Dir = new Vec3(dx / d, dy / d, dz / d); w.Pos += w.Dir * MathF.Min(d, sp * dt);      // 回袖仍直线穿回(试过绕障回袖: 回袖变慢, 锁龙涧「主角不在场必败」翻一个种子、撼山兕胜率出区间, 先不改, 见 SwordPathTests.Recall)
        }

        void MoveDown(Weapon w, float dt)
        {
            w.DownT -= w.SlowR || w.Owner.RecallSlow > 0 ? dt / T.MISC.RIDER_SLOW_K : dt;
            w.Vel.Y -= 18 * dt; w.Pos += w.Vel * dt;
            float g = GroundAt(w.Pos.X, w.Pos.Y, w.Pos.Z, .05f) + .14f;      // 落在楼板/瓦砾/屋顶上
            if (w.Pos.Y < g) { w.Pos.Y = g; w.Vel = Vec3.Zero; }
            w.Dir.Y = MathUtil.Lerp(w.Dir.Y, -.15f, dt * 6); w.Dir = w.Dir.Normalized();
            if (w.DownT <= 0) w.State = WState.Return;
        }

        /// <summary>飞行推进一个子步(含御剑自由飞行 / 追踪 / 穿云丢追踪 / 射程)</summary>
        void Advance(Weapon w, float h)
        {
            if (w.Ctl != null)
            {
                if (w.Reflected || w.Team != w.Owner.Team) CtlClear(w);
                else
                {
                    CtlSteer(w, h); w.Pos += w.Dir * (w.Speed * h); w.Age += h; float ce = T.SKY.CEIL;
                    if (w.Pos.Y > ce) { w.Pos.Y = ce; if (w.Dir.Y > 0) { w.Dir.Y = 0; w.Dir = w.Dir.Normalized(); } }
                    if (w.Ctl != null) { w.Life -= w.Speed * h; if (w.Life <= 0) CtlStop(w, false); }      // 御剑也受射程限制(与普通飞剑相同): 飞尽即收
                    return;
                }
            }
            if (w.HomeT > 0 && MistN > 0)
                foreach (var m in Mists) if (m.On && m != w.Owner.InMist && m.Live && w.Pos.DistanceSq(m.C) < m.R2) { w.HomeT = 0; break; }      // 穿过云团: 丢失追踪
            if (w.HomeT > 0) Home(w, h);
            w.Pos += w.Dir * (w.Speed * h); w.Life -= w.Speed * h; w.Age += h;
            if (w.IsPalm) Disperse(w.Pos, w.Hl, w.Team);
            if (w.Life <= 0) EndFly(w);
        }

        /// <summary>飞剑「飞过头就不再回头」: 目标落到剑身后(与航向夹角 &gt; ~100°)且这次追踪中剑曾正对过它 → 放弃追踪, 沿当前方向飞完。</summary>
        const float PASS_COS = -.17f;
        /// <summary>转向角速度上限(弧度/秒): 普通追踪 / 绕障。追踪本身仍是指数逼近(手感不变), 只在大角度时封顶, 防止贴脸甩尾。</summary>
        const float HOME_CAP = 9, DETOUR_CAP = 12;

        /// <summary>
        /// 追踪一个子步(玩家与 AI 同一规则)。
        /// 目标: 拦截的法宝(按相遇时间预判) / 敌人(胸口 + 速度×剩余飞行时间的提前量, 最多 5 米; 横移目标不再追成弧线) / 出手瞄点。
        /// 目标失效(死/隐没/被拦的法宝落了): 不追别的、也不回头找出手时的瞄点, 沿当前方向飞完。
        /// 神识锁定(Smart): 直线被挡时朝绕障点飞(Detour)。
        /// </summary>
        void Home(Weapon w, float h)
        {
            w.HomeT -= h; bool sword = w.Kind == WeaponKind.Sword; Vec3 raw;
            var B = w.TgtAct;
            if (B != null && (B.Dead || B.Gone)) { StopHoming(w); return; }
            if (sword && w.Target != null)
            {
                if (w.Target.State != WState.Fly) { StopHoming(w); return; }
                var t = w.Target; float tt = w.Pos.DistanceTo(t.Pos) / (w.Speed + t.Speed); raw = t.Pos + t.Dir * (t.Speed * tt);
            }
            else if (B != null) raw = B.Chest;      // 仍是纯追击(试过加提前量: 横移目标命中率↑, 青云 dps 约 +12%, 等于暗改平衡, 已撤回)
            else if (sword && w.HasTgtPos) raw = w.TgtPos;
            else return;
            bool bl = false; Vec3 aim = raw;
            if (w.Smart && B != null) aim = DetourCached(w, raw, h, out bl);
            if (!bl && B != null) { aim = ShieldDetour(w, B, raw, h, out bl); if (bl) w.Aimed = false; }      // 隔着凡人的盾面: 绕去打侧面 / 背面(敌我同一套; 手动御剑不走这里, Sim.MortalArms.cs); 绕的时候目标在侧后方不算"飞过头"
            Vec3 to = raw - w.Pos; float tl = to.Length; if (tl < 1e-3f) return; float cs = to.Dot(w.Dir) / tl;
            if (cs > .7f) w.Aimed = true;
            if (!bl && w.Aimed && cs < PASS_COS) { StopHoming(w); return; }      // 飞过头: 不回头
            if (bl) w.HomeT = MathF.Max(w.HomeT, .6f);
            float rate = (sword ? (bl ? 20 : 11) : 5) * w.Steer, cap = (bl ? DETOUR_CAP : HOME_CAP) * MathF.Max(1, w.Steer);
            Vec3 want = aim - w.Pos; if (want.LengthSq < 1e-6f) return;
            SteerToward(w, want.Normalized(), MathF.Min(1, h * rate), cap * h);
        }

        void StopHoming(Weapon w) { w.HomeT = 0; w.TgtAct = null; w.Target = null; w.HasTgtPos = false; w.DetourBl = false; w.DetourSide = 0; }

        /// <summary>朝 want 指数逼近(比例 k), 单步转角不超过 lim 弧度; 正好反向时绕水平轴转。</summary>
        static void SteerToward(Weapon w, Vec3 want, float k, float lim)
        {
            float ang = w.Dir.AngleTo(want); if (ang < 1e-5f) return;
            float step = MathF.Min(ang * k, lim);
            if (ang - step < 1e-5f) { w.Dir = want; return; }
            Vec3 ax = w.Dir.Cross(want);
            if (ax.LengthSq < 1e-3f && ang > 1.5f) ax = MathF.Abs(w.Dir.Y) < .95f ? Vec3.Up : new Vec3(1, 0, 0);      // 几乎正后方: 水平掉头(绕竖轴), 不往地里/天上翻
            if (ax.LengthSq < 1e-8f) ax = new Vec3(1, 0, 0);
            w.Dir = w.Dir.RotatedAxis(ax.Normalized(), step).Normalized();
        }

        /// <summary>Detour 的节流版: 每 ~.08s(模拟时间)重算一次; 期间未绕行则直接用目标当前位置, 绕行则沿用缓存的绕行点。发射/召回时 DetourT 清零。</summary>
        Vec3 DetourCached(Weapon w, Vec3 to, float h, out bool blocked)
        {
            w.DetourT -= h;
            if (w.DetourBl && (w.DetourP - w.Pos).Dot(w.Dir) < 0) w.DetourT = 0;      // 已飞过缓存的绕行点: 立即重算, 不回头去追旧点
            if (w.DetourT <= 0) { w.DetourP = Detour(w.Pos, to, w.R, ref w.DetourSide, out w.DetourBl); w.DetourT = .08f; if (!w.DetourBl) w.DetourSide = 0; }
            blocked = w.DetourBl; return blocked ? w.DetourP : to;
        }

        // 绕障障碍编号: ≥0 = 空间网格里的结构盒子 id; &lt;0 = Env.Colliders[-1-k](竖直圆柱)
        readonly System.Collections.Generic.List<int> _dtCand = new System.Collections.Generic.List<int>(96), _dtSet = new System.Collections.Generic.List<int>(16);
        const float DT_INF = .35f, DT_PUSH = .35f;      // 障碍按 剑半径+INF 膨胀判挡; 绕行点再往外 PUSH

        /// <summary>
        /// 神识锁定的飞剑绕障: 竖直圆柱(Env.Colliders)和盒子(建筑部件: 墙段/柱/门窗, 走空间网格)都按真实形状算。
        /// 取直线上第一个挡路的障碍, 连同「绕过去的路上又挡着的」障碍并成一组(连成一片的墙段、柱廊会合在一起),
        /// 从剑的位置看这一组的左右两个最外角, 走路程更短的一侧(上次选的一侧有 30% 的偏好, 防左右横跳)。
        /// 门洞/柱间空隙够宽就直接穿过(不会被当成一整块)。目标贴着墙时最后 1.2 米不算挡; 空壳建筑里/从空壳建筑里出手时不绕这座建筑。
        /// </summary>
        Vec3 Detour(Vec3 from, Vec3 to, float r, ref int side, out bool blocked)
        {
            blocked = false;
            float dx = to.X - from.X, dz = to.Z - from.Z, l2 = dx * dx + dz * dz; if (l2 < 1e-4f) return to;
            float L = MathF.Sqrt(l2); Vec3 end = to - (to - from) * (MathF.Min(1.2f, L * .5f) / L);
            // 候选: 线段附近(含两侧 14 米)的盒子与圆柱
            _dtCand.Clear(); const float pad = 14;
            float x0 = MathF.Min(from.X, to.X) - pad, x1 = MathF.Max(from.X, to.X) + pad, z0 = MathF.Min(from.Z, to.Z) - pad, z1 = MathF.Max(from.Z, to.Z) + pad;
            if (Env.Structures != null && Env.Structures.Count > 0)
            {
                Grid.Sync(Env); Grid.Query(x0, z0, x1, z1, _gq);
                foreach (int id in _gq)
                {
                    var s = Grid.Owner[id]; if (s != null && (s.State == StructState.Destroyed || (s.Hollow && (InFoot(s, from) || InFoot(s, to))))) continue;
                    if (!_dtCand.Contains(id)) _dtCand.Add(id);
                }
            }
            for (int i = 0; i < Env.Colliders.Count; i++) { var c = Env.Colliders[i]; if (c.X + c.R >= x0 && c.X - c.R <= x1 && c.Z + c.R >= z0 && c.Z - c.R <= z1) _dtCand.Add(-1 - i); }
            if (_dtCand.Count == 0) return to;
            int first = 0; float ft = 2;
            foreach (int k in _dtCand) { float t = ObsHit(k, from, end, r, DT_INF); if (t >= 0 && t < ft) { ft = t; first = k; } }
            if (ft > 1) return to;
            _dtSet.Clear(); _dtSet.Add(first);
            float bx = dx / L, bz = dz / L; Vec3 wp = to; int s0 = side;
            for (int it = 0; it < 6; it++)
            {
                float aL = -9, aR = 9; Vec3 pL = to, pR = to;
                foreach (int k in _dtSet)
                    for (int j = 0, n = k < 0 ? 8 : 4; j < n; j++)
                    {
                        Vec3 p = ObsPoint(k, j, r + DT_INF + DT_PUSH); float vx = p.X - from.X, vz = p.Z - from.Z;
                        float a = MathF.Atan2(bx * vz - bz * vx, bx * vx + bz * vz);
                        if (a > aL) { aL = a; pL = p; }
                        if (a < aR) { aR = a; pR = p; }
                    }
                float lenL = Xz(from, pL) + Xz(pL, to), lenR = Xz(from, pR) + Xz(pR, to);
                int sd = s0 > 0 && lenL <= lenR * 1.3f ? 1 : s0 < 0 && lenR <= lenL * 1.3f ? -1 : lenL <= lenR ? 1 : -1;
                wp = sd > 0 ? pL : pR; side = sd;
                int added = 0;
                foreach (int k in _dtCand)
                {
                    if (_dtSet.Contains(k)) continue;
                    if (ObsHit(k, from, wp, r, DT_INF) >= 0 || ObsHit(k, wp, end, r, DT_INF) >= 0) { _dtSet.Add(k); added++; }
                }
                if (added == 0) break;
            }
            float tp = MathUtil.Clamp(((wp.X - from.X) * dx + (wp.Z - from.Z) * dz) / l2, 0, 1);
            wp.Y = from.Y + (to.Y - from.Y) * tp; blocked = true; return wp;
        }

        static float Xz(Vec3 a, Vec3 b) { float x = a.X - b.X, z = a.Z - b.Z; return MathF.Sqrt(x * x + z * z); }
        static bool InFoot(Structure s, Vec3 p) { float hr = MathF.Min(s.W, s.D) * .5f, x = p.X - s.X, z = p.Z - s.Z; return x * x + z * z < hr * hr; }

        /// <summary>障碍 k 膨胀 inf 后的第 j 个外角(盒子 4 个角; 圆柱取外切正八边形的 8 个角)。</summary>
        Vec3 ObsPoint(int k, int j, float inf)
        {
            if (k < 0)
            {
                var c = Env.Colliders[-1 - k]; float R = (c.R + inf) / MathF.Cos(MathF.PI / 8), a = j * MathF.PI / 4 + MathF.PI / 8;
                return new Vec3(c.X + MathF.Cos(a) * R, 0, c.Z + MathF.Sin(a) * R);
            }
            var b = Grid.Box[k]; float cs = Grid.Cos[k], sn = Grid.Sin[k];
            float lx = (j == 0 || j == 3 ? -1 : 1) * (b.HW + inf), lz = (j < 2 ? -1 : 1) * (b.HD + inf);
            return new Vec3(b.X + lx * cs + lz * sn, 0, b.Z - lx * sn + lz * cs);
        }

        /// <summary>线段 a→b(按剑半径 r + inf 膨胀障碍)第一次进入障碍 k 的参数 t∈[0,1]; 不相交(含高度错开)返回 -1。</summary>
        float ObsHit(int k, Vec3 a, Vec3 b, float r, float inf)
        {
            float dx = b.X - a.X, dz = b.Z - a.Z, t0, t1, y0, y1;
            if (k < 0)
            {
                var c = Env.Colliders[-1 - k]; float R = c.R + r + inf, fx = a.X - c.X, fz = a.Z - c.Z;
                float A = dx * dx + dz * dz, Bq = fx * dx + fz * dz, C = fx * fx + fz * fz - R * R;
                if (A < 1e-8f) { if (C > 0) return -1; t0 = 0; t1 = 1; }
                else { float disc = Bq * Bq - A * C; if (disc < 0) return -1; float sq = MathF.Sqrt(disc); t0 = (-Bq - sq) / A; t1 = (-Bq + sq) / A; if (t1 < 0 || t0 > 1) return -1; t0 = MathF.Max(0, t0); t1 = MathF.Min(1, t1); }
                y0 = c.Y0; y1 = c.Y1;
            }
            else
            {
                var bx = Grid.Box[k]; float cs = Grid.Cos[k], sn = Grid.Sin[k];
                float ox = a.X - bx.X, oz = a.Z - bx.Z, lx = ox * cs - oz * sn, lz = ox * sn + oz * cs, ldx = dx * cs - dz * sn, ldz = dx * sn + dz * cs;
                t0 = 0; t1 = 1;
                if (!Slab(lx, ldx, bx.HW + r + inf, ref t0, ref t1) || !Slab(lz, ldz, bx.HD + r + inf, ref t0, ref t1)) return -1;
                y0 = bx.Y0; y1 = bx.Y1;
            }
            float ya = a.Y + (b.Y - a.Y) * t0, yb = a.Y + (b.Y - a.Y) * t1;
            if (MathF.Max(ya, yb) + r < y0 - .1f || MathF.Min(ya, yb) - r > y1 + .1f) return -1;
            return t0;
        }

        static bool Slab(float o, float d, float e, ref float t0, ref float t1)
        {
            if (MathF.Abs(d) < 1e-8f) return MathF.Abs(o) <= e;
            float ta = (-e - o) / d, tb = (e - o) / d; if (ta > tb) { float x = ta; ta = tb; tb = x; }
            t0 = MathF.Max(t0, ta); t1 = MathF.Min(t1, tb); return t0 <= t1;
        }

        bool HitsCollider(Weapon w)
        {
            for (int k = 0; k < 3; k++)
            {
                Vec3 p = Vec3.Lerp(w.A, w.B, k * .5f);
                if (FormationWeaponHit(w, p)) return true;      // 正道法宝撞血池大阵(Sim.Formation.cs)
                if (PalaceSealWeaponHit(w, p)) return true;     // 任一方法宝撞正殿禁制(Sim.PalaceSeal.cs)
                if (SiegeWeaponHit(w, p)) return true;          // 皇城: 护城大阵 / 阵眼 / 器械 / 门扇(Sim.Evil5.cs)
                if (TempleWardWeaponHit(w, p)) return true;     // 灵光寺: 邪道法宝撞护寺金光(Sim.EvilTemple.cs)
                // 凡人被流弹殃及(躲在屋里没现身的不会被打到; 邪修回血改为"汲血秒杀凡人", 见 Sim.Town.cs)
                foreach (var m in Mortals) if (m.State != MortalState.Hide && m.State != MortalState.Dead && m.State != MortalState.Rescued)
                {
                    Vec3 c = m.Pos + new Vec3(0, .8f, 0); float rr = .35f + w.R;
                    if (MathF.Abs(p.Y - c.Y) < .9f + w.R && (p.X - c.X) * (p.X - c.X) + (p.Z - c.Z) * (p.Z - c.Z) < rr * rr) { m.Hp -= w.Dmg; if (m.Hp <= 0) KillMortal(m); return true; }
                }
                foreach (var c in Env.Colliders)
                {
                    if (p.Y < c.Y0 - .2f || p.Y > c.Y1) continue;
                    float dx = p.X - c.X, dz = p.Z - c.Z, m = c.R + w.R;
                    if (dx * dx + dz * dz < m * m) return true;
                }
                var hs = StructureAt(p, w.R);      // 空间网格: 只查附近格子
                if (hs != null && FlSiteFriendly(hs, w)) hs = null;      // 自己一方的法坛 / 契坛不挡自己人的剑(Sim.Fulu.Site.cs)
                if (hs != null) { DamageStructure(hs, w.Dmg * StructDmgK * (w.Kind == WeaponKind.Wave ? 2f : 1f) * (w.Name == YoumingName ? 1f : StructRealmK(w.Owner)) * WxStructK(w, hs), w.Owner); Events.StructureHit(hs, p, w.Owner); return true; }      // 幽冥刺的 Dmg 已按境界气血算过, 不再乘境界倍率
            }
            return false;
        }

        /// <summary>
        /// 建筑受伤(联机 Env.Destructible=false 时无效)。HP&lt;60% → 半毁(空壳屋顶开破洞); HP≤0 → 倒塌(CollapseStructure: 屋里凡人死、修士扣 15%, 变瓦砾)。
        /// 状态只会变坏不会回升; 附近躲着的凡人受惊逃跑。
        /// </summary>
        public void DamageStructure(Structure s, float dmg, Actor by)
        {
            if (FlSiteDamage(s, dmg, by)) return;      // 符箓的法坛 / 契坛自己结算(Sim.Fulu.Site.cs)
            if (WxWallDamage(s, dmg, by)) return;      // 五行诀立的土墙自己结算(Sim.Wuxing.Cast.cs)
            if (E5StructHook(s, dmg, by)) return;      // 皇城: 城墙段只认邪道的伤害; 承天殿外壳的伤害转给部件(Sim.Evil5.Walls.cs)
            if (s == null || !Env.Destructible || s.Indestructible || s.State == StructState.Destroyed || dmg <= 0) return;
            s.Hp -= dmg; var next = s.Hp <= 0 ? StructState.Destroyed : s.Hp < s.MaxHp * .6f ? StructState.Damaged : StructState.Intact;
            if (next > s.State)
            {
                var prev = s.State; s.State = next;
                if (next == StructState.Destroyed) { s.Hp = 0; GxStructureFell(s); CollapseStructure(s); ShipPartFell(s); }      // 观星楼部件: 先让站在上面的人往下掉(Sim.Guanxing.cs); 第五章飞舟部件: 连带塌的部件(Sim.RescueShip.cs)
                else if (prev == StructState.Intact && s.Hollow) TownPlan.OpenRoofHole(s);
                GridUpdate(s);      // 盒子变了: 更新空间网格
                Events.StructureChanged(s);
            }
            ScareMortals(new Vec3(s.X, 0, s.Z), 15);
        }

        /// <summary>来剑是否撞上 A 的防御法宝(黑煞: 球; 随身剑: 胶囊线段; 玉盾: 扁盒)</summary>
        public bool GuardHit(Actor A, Weapon w)
        {
            if (A.DefKind == DefKind.Qi)
            {
                Vec3 c = w.B - w.A; float l2 = c.LengthSq, t = l2 > 1e-8f ? MathUtil.Clamp((A.Chest - w.A).Dot(c) / l2, 0, 1) : 0;
                Vec3 p = w.A + c * t; float R = A.Def.Qi.R + w.R; return p.DistanceSq(A.Chest) < R * R;
            }
            if (A.DefKind != DefKind.Jade) { var s = A.Def.Shield; float rr = w.R + s.R; return MathUtil.SegSegDist2(w.A, w.B, s.A, s.B) < rr * rr; }
            var jd = A.Def.Jade;
            for (int k = 0; k <= 4; k++)
            {
                Vec3 p = Vec3.Lerp(w.A, w.B, k / 4f), c = p - jd.C;
                float lx = c.Dot(jd.Rg), ly = c.Dot(jd.Up2), lz = c.Dot(jd.F);
                float dx = lx - MathUtil.Clamp(lx, -1, 1), dy = ly - MathUtil.Clamp(ly, -1, 1), dz = lz - MathUtil.Clamp(lz, -.14f, .14f);
                if (dx * dx + dy * dy + dz * dz < w.R * w.R) return true;
            }
            return false;
        }

        void BlockSfx(Actor A) { Sfx(A.DefKind == DefKind.Jade ? "jade" : A.DefKind == DefKind.Qi ? "qi" : "clash"); }

        /// <summary>
        /// 防御成功 = 防御法宝自身磨损; 只有随身剑(hurtAtk)会同时损耗来剑耐久、且独有精防(perfect)窗口。
        /// 玉盾/黑煞真气: 稳挡、不损来剑、无精防。被攻击时的法力消耗按"对方这一击的威力"算(来袭伤害×系数)。
        /// </summary>
        public void ShieldHit(Actor A, Weapon w)
        {
            var F = FabOf(A); var d = DefObjOf(A); float q = d.Q; if (A.DefKind == DefKind.Qi) A.Def.Qi.Pulse = .2f;
            bool perfect = F.Perfect && (A.ShieldT <= WinOf(A) || A.Grace > 0);
            float pk = MathUtil.Clamp(w.Dmg / T.Sword.Dmg, .4f, 6), cost = w.Dmg * F.BlockK * CostK(q);
            A.NBlock++;
            if (w.Kind == WeaponKind.Wave)
            {
                float bf = DefHit(A, d, (perfect ? F.WearP : F.WearN * 1.5f) * pk, w.AtkPow); BreakThrough(A, w, bf, w.Pos);      // 破防: 打碎法宝后余势伤人(先于精防无敌结算)
                if (perfect) ParryOK(A, w.Pos); else { Text(w.Pos, "挡", "clash"); BlockSfx(A); A.Ling -= cost; }
                EndFly(w);
            }
            else if (perfect) { float bf = DefHit(A, d, F.WearP * pk, w.AtkPow); BreakThrough(A, w, bf, w.Pos); ParryOK(A, w.Pos); HitDur(w, T.MISC.DUR_PARRY, A.St.Pow); if (!w.Broken) PerfectRider(w, A); }
            else
            {
                Text(w.Pos, "挡", "clash"); BlockSfx(A); KnockDown(w); if (F.HurtAtk) HitDur(w, T.MISC.DUR_BLOCK, A.St.Pow); float bf = DefHit(A, d, F.WearN * pk, w.AtkPow); BreakThrough(A, w, bf, w.Pos);
                Burst(w.Pos, A.DefKind == DefKind.Jade ? 0xbfffe8 : A.DefKind == DefKind.Qi ? 0x9a6acb : 0xdff4ff, 8, 7, .35f, .4f); A.Ling -= cost;
            }
            if (A.Ling < 0) { A.Ling = 0; ShieldBreak(A); }
        }

        public void ParryOK(Actor A, Vec3 pt, string label = "精准防御")
        {
            A.Grace = .2f; A.Ling = MathF.Min(A.MaxLing, A.Ling + 12); A.Invuln = MathF.Max(A.Invuln, .35f); A.NPerfect++;
            Burst(pt, 0xffe28a, 34, 11, .6f, .8f);
            if (A.IsPlayer) { Hitstop(.13f); DoShake(.55f); Sfx("parry"); Text(A.Chest, label, "parry"); Events.Banner("精准防御", 2); }
            else { Sfx("parry"); Text(A.Chest, label, "clash"); }
        }

        public void ShieldBreak(Actor A)
        {
            A.ShieldUp = false; A.ShieldCd = 1.3f; A.Stagger = .7f;
            if (A.IsPlayer) { Text(A.Chest, "破防", "hurt"); Sfx("hurt"); DoShake(.4f); }
        }

        /// <summary>两件飞行法宝相撞: 离谁的主人更近, 谁就是"在防御"的一方 —— 在 4.8 米内击落来剑算精准(反震)。</summary>
        void ResolveClash(Weapon w1, Weapon w2)
        {
            Vec3 c = (w1.Pos + w2.Pos) * .5f;
            var X1 = NearestOpp(w1.Team, c); var X2 = NearestOpp(w2.Team, c);
            float d1 = X1 != null ? X1.Chest.DistanceTo(c) : 1e9f, d2 = X2 != null ? X2.Chest.DistanceTo(c) : 1e9f;
            Actor X; Weapon I, Y;
            if (d2 <= d1) { X = X2; I = w2; Y = w1; } else { X = X1; I = w1; Y = w2; }
            float dist = d2 <= d1 ? d2 : d1;
            // 按威力抵消(Sim.Clash.cs): 弱者落, 强者扣威力继续; 平局同落
            var strong = PowerClash(w1, w2);
            // 防守方的飞剑在主人身前 4.8 米内拦下来剑(赢或平) → 仍算精准防御, 附加功法效果
            if (X != null && I.Kind == WeaponKind.Sword && dist < 4.8f && (strong == null || strong == I)) { ParryOK(X, I.Pos); if (!I.Broken) PerfectRider(I, X); }
            if (Y.Kind == WeaponKind.Sword) Y.HomeT = 0;
        }

        void CollideFly(Weapon w)
        {
            if (w.State != WState.Fly) return;
            SegOf(w);
            if (w.Pos.Y < Env.TerrainH(w.Pos.X, w.Pos.Z) + .12f || HitsCollider(w) || MathF.Sqrt(w.Pos.X * w.Pos.X + w.Pos.Z * w.Pos.Z) > Env.FlyRadius) { Burst(w.Pos, 0xcfd8e8, 8, 5, .3f, .4f); EndFly(w); return; }
            if (JiangangHit(w) && w.State != WState.Fly) return;      // 0) 护体剑罡(Sim.NewFabao.cs): 有形法宝被弹开, 无形的削弱后继续
            // 1) 对方的防御法宝
            for (int i = 0; i < Actors.Count; i++) { var B = Actors[i]; if (B.Dead || B.Team == w.Team || !B.ShieldUp) continue; if (GuardHit(B, w)) { if (HookGuardHit(B, w)) return; ShieldHit(B, w); return; } }
            // 2) 与对方飞行法宝相撞(先做距离粗筛)
            for (int i = 0; i < _flying.Count; i++)
            {
                var o = _flying[i]; if (o == w || o.State != WState.Fly || o.Team == w.Team) continue;
                if (o.Pos.DistanceSq(w.Pos) > 9) continue;
                SegOf(o); float rr = w.R + o.R;
                if (MathUtil.SegSegDist2(w.A, w.B, o.A, o.B) < rr * rr) { if (HookClash(w, o)) { if (w.State != WState.Fly) return; continue; } ResolveClash(w, o); if (w.State != WState.Fly) return; }
            }
            // 3) 命中对方身体(先看是不是从正面撞在凡人的盾板上: Sim.MortalArms.cs)
            if (FlyPlateHit(w)) return;
            // 粗筛(纯性能, 不改结果): 剑身线段与人身线段的包围盒在任一轴上隔得比两者半径和还远, 就不可能碰上, 省掉几百人 × 每把飞剑的 SegSegDist2
            float bx0 = MathF.Min(w.A.X, w.B.X), bx1 = MathF.Max(w.A.X, w.B.X), by0 = MathF.Min(w.A.Y, w.B.Y), by1 = MathF.Max(w.A.Y, w.B.Y), bz0 = MathF.Min(w.A.Z, w.B.Z), bz1 = MathF.Max(w.A.Z, w.B.Z);
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Dead || B.Gone || B.Team == w.Team) continue;
                float rr = w.R + B.HbR, pad = rr + .05f;
                if (MathF.Min(B.HbA.X, B.HbB.X) > bx1 + pad || MathF.Max(B.HbA.X, B.HbB.X) < bx0 - pad || MathF.Min(B.HbA.Z, B.HbB.Z) > bz1 + pad || MathF.Max(B.HbA.Z, B.HbB.Z) < bz0 - pad
                    || MathF.Min(B.HbA.Y, B.HbB.Y) > by1 + pad || MathF.Max(B.HbA.Y, B.HbB.Y) < by0 - pad) continue;
                if (w.Hit.Contains(B) || (B.Invuln > 0 && !BatPierce(B, w))) continue;      // 血蝠: 同一群蝙蝠不吃彼此造成的受击无敌(Sim.NewFabao.cs) | Gone: 藏起来的师弟等不在场的人
                if (MathUtil.SegSegDist2(w.A, w.B, B.HbA, B.HbB) < rr * rr)
                {
                    if (HookBodyHit(B, w))
                    {
                        if (w.State != WState.Fly) return;
                        bx0 = MathF.Min(w.A.X, w.B.X); bx1 = MathF.Max(w.A.X, w.B.X); by0 = MathF.Min(w.A.Y, w.B.Y); by1 = MathF.Max(w.A.Y, w.B.Y); bz0 = MathF.Min(w.A.Z, w.B.Z); bz1 = MathF.Max(w.A.Z, w.B.Z);      // 钩子可能改了剑身
                        continue;
                    }
                    w.Hit.Add(B); bool wave = w.Kind == WeaponKind.Wave;
                    float pool0 = B.Hp + B.Qi, full = w.Dmg * RealmDmgK(w.Owner, B) / B.St.Pow;
                    HurtActor(B, full, w.Pos);
                    if (w.IsOrb) BindActor(B, w);
                    if (w.IsBeam) BindActor(B, w, T.Pofog.Bind);
                    if (B.IsPlayer || PlayerOwns(w)) { DoShake(wave ? .6f : .3f); Hitstop(wave ? .12f : .07f); }      // 被敌人弹回的剑不算玩家出手: 它打中友军时不该让画面顿一下
                    Burst(B.Chest, wave ? 0xbff4ff : 0xffe28a, 18, 10, .5f, .7f);
                    if (!wave) { HitDur(w, T.MISC.DUR_BODY, B.St.Pow); EndFly(w); return; }
                    if (WaveSpend(w, B, pool0, full)) return;
                }
            }
        }

        /// <summary>
        /// 剑气 / 五行掌诀的掌风是一股力道, 打倒人要花力道(玩家与 AI、凡人与修士同一条):
        /// 打倒了这人, 力道减去打倒他所用的那一份(他挨打前的气血 + 护体真气 占这一击的比例), 余下的接着往前, 用完就停;
        /// 没打倒(他还站着), 掌风照旧从他身上穿过去, 力道不减(修士之间的斗法和原来一样)。
        /// 所以一掌在凡人堆里只能打倒力道够打倒的那两三个, 不再一条线全倒。返回 true = 掌风已停。
        /// </summary>
        bool WaveSpend(Weapon w, Actor B, float pool0, float full)
        {
            if (!B.Dead || full <= 0) return false;
            w.Dmg *= 1 - MathF.Min(1, pool0 / full);
            if (w.Dmg < .5f) { EndFly(w); return true; }
            return false;
        }

        /// <summary>控水珠命中: 束缚(遁速大减、不能疾遁), 时长随雾都心法控水。</summary>
        void BindActor(Actor B, Weapon w, float duration = 0)
        {
            float t = duration > 0 ? duration : T.Orb.Bind * (w.Owner.St.WaterK > 0 ? w.Owner.St.WaterK : 1); bool fresh = !(B.Bind > 0);
            B.Bind = MathF.Max(B.Bind, t); B.BindMax = t;
            if (fresh) { Text(B.Chest, "束缚", "stun"); Burst(B.Chest, 0x9fdcff, 22, 6, .6f, .8f); if (B.IsPlayer) DoShake(.15f); }
        }

        readonly System.Collections.Generic.List<Weapon> _flying = new System.Collections.Generic.List<Weapon>(32);
        void StepFlying(float dt)
        {
            float maxSp = 0;
            for (int i = 0; i < Weapons.Count; i++) { var w = Weapons[i]; if (w.State == WState.Fly && w.Speed > maxSp) maxSp = w.Speed; }
            if (maxSp <= 0) return;
            int n = Math.Min(6, Math.Max(1, (int)MathF.Ceiling(maxSp * dt / .3f))); float h = dt / n;      // 子步上限 6: 掉帧时不越算越慢
            for (int k = 0; k < n; k++)
            {
                _flying.Clear(); for (int i = 0; i < Weapons.Count; i++) if (Weapons[i].State == WState.Fly) _flying.Add(Weapons[i]);      // 本子步开始时在飞的(对撞只需查这些)
                for (int i = 0; i < Weapons.Count; i++) { var w = Weapons[i]; if (w.State == WState.Fly) { Advance(w, h); CollideFly(w); } }
            }
        }

        void UpdateWeapons(float dt, bool fighting)
        {
            var P = Player;
            for (int i = 0; i < Weapons.Count; i++)
            {
                var w = Weapons[i]; DurTick(w, dt);
                if (w.Ctl != null) CtlTick(w, dt);
                if (fighting && P != null && w.State == WState.Fly && w.Kind == WeaponKind.Sword && !w.Passed && w.Team != P.Team)
                    if (w.Pos.DistanceSq(P.Chest) < 9) { w.Passed = true; Sfx("pass"); }
                if (w.State == WState.Orbit) { SlotPos(w, out var p, out var d); w.Pos = p; w.Dir = d; }
                else if (w.State == WState.Return) MoveReturn(w, dt);
                else if (w.State == WState.Down) MoveDown(w, dt);
            }
            if (fighting) StepFlying(dt);
        }
    }
}
