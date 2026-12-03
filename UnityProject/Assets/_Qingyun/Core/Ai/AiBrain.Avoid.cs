using System;

namespace Qingyun.Core
{
    public partial class AiState
    {
        /// <summary>避障逃跑方向缓存(AiBrain.Avoid.cs): [0] 跑步(短探测) / [1] 遁法(长探测)。到期时间 / 当时的期望方向(XZ 单位) / 选中的偏转角(弧度) / 是否上抬。</summary>
        public float AvT0 = -1, AvT1 = -1, AvAng0, AvAng1; public Vec3 AvWant0, AvWant1; public bool AvUp0, AvUp1;
    }

    /// <summary>
    /// 紧急脱身避障: AI 决定"赶紧跑"(避幽冥刺、闪避蓄力重招、收神识退开、撤退令、逃出敌方云团、血遁/人剑合一)时,
    /// 不再直线背离危险一头撞上建筑/悬崖/围墙。以期望方向为中心左右扇形取 13 个候选, 沿每个方向按 1 米步进探测
    /// (结构盒子/碰撞柱/不可走区/陡坡与大落差; 飞行者看地形、头顶盒子、天顶、飞行半径, 全堵时可以往上抬),
    /// 取最接近期望方向的通畅者; 都不通则取探得最远的。结果按角色缓存 .2 秒(期望方向变化大则重算), 每帧无分配。
    /// </summary>
    public static partial class AiBrain
    {
        public const float AvCache = .2f, AvFoot = 8f, AvBlinkMerge = 18f, AvBlinkBlood = 14f, AvUpTilt = .55f;
        const int AvN = 7;      // 0, ±.4, ±.8, ±1.2, ±1.6, ±2.0, ±2.4 弧度

        static float[] AvMake(bool cos)
        {
            var a = new float[AvN];
            for (int i = 0; i < AvN; i++) a[i] = cos ? MathF.Cos(i * .4f) : MathF.Sin(i * .4f);
            return a;
        }
        static readonly float[] AvCos = AvMake(true), AvSin = AvMake(false);

        /// <summary>
        /// 安全逃跑方向: desired 为想跑的方向(可带 Y、可非单位长), probe 为探测距离(米)。
        /// 返回与 desired 水平长度相同、绕开障碍的方向(飞行者可能带上抬 Y); 非 Sim 世界或无障碍时原样返回。
        /// fly: null = 按 A.Fly; 人剑合一起手前传 true。
        /// </summary>
        public static Vec3 SafeFleeDir(Actor A, Vec3 desired, IWorldView w, float probe, bool? fly = null)
        {
            if (!(w is Sim sim) || A == null) return desired;
            float hx = desired.X, hz = desired.Z, hl = MathF.Sqrt(hx * hx + hz * hz);
            if (hl < 1e-3f) return desired;
            hx /= hl; hz /= hl;
            bool fl = fly ?? A.Fly; var ai = A.Ai; bool slot1 = probe > 12f;
            float ang = 0; bool up = false, hit = false;
            if (ai != null)
            {
                float t = slot1 ? ai.AvT1 : ai.AvT0; Vec3 wv = slot1 ? ai.AvWant1 : ai.AvWant0;
                if (w.Time < t && wv.X * hx + wv.Z * hz > .94f) { ang = slot1 ? ai.AvAng1 : ai.AvAng0; up = slot1 ? ai.AvUp1 : ai.AvUp0; hit = true; }
            }
            if (!hit)
            {
                AvPick(sim, A, hx, hz, desired.Y / hl, probe, fl, ai, out ang, out up);
                if (ai != null)
                {
                    var wv = new Vec3(hx, 0, hz);
                    if (slot1) { ai.AvT1 = w.Time + AvCache; ai.AvWant1 = wv; ai.AvAng1 = ang; ai.AvUp1 = up; }
                    else { ai.AvT0 = w.Time + AvCache; ai.AvWant0 = wv; ai.AvAng0 = ang; ai.AvUp0 = up; }
                }
            }
            if (ang == 0 && !up) return desired;
            float c = MathF.Cos(ang), s = MathF.Sin(ang);
            var o = new Vec3((hx * c - hz * s) * hl, desired.Y, (hx * s + hz * c) * hl);
            if (up) o.Y = MathF.Max(o.Y, AvUpTilt * hl);
            return o;
        }

        /// <summary>遁法(人剑合一 / 血遁)起手方向: 单位向量, 探测距离按遁法取; 人剑合一一律按飞行探测。</summary>
        public static Vec3 SafeBlinkDir(Actor A, Vec3 dir, IWorldView w)
        {
            if (dir.LengthSq < 1e-6f) return dir;
            bool blood = A.Evil;
            var d = SafeFleeDir(A, dir, w, blood ? AvBlinkBlood : AvBlinkMerge, blood ? A.Fly : true);
            return d.LengthSq > 1e-6f ? d.Normalized() : dir;
        }

        /// <summary>闪避遁法方向: 横向一侧被墙挡住则换另一侧(扇形只覆盖 ±2.4 弧度, 不含正对侧), 再做扇形避障。</summary>
        public static Vec3 SafeDodgeDir(Actor A, Vec3 dir, IWorldView w)
        {
            if (w is Sim sim)
            {
                float hl = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z);
                if (hl > 1e-3f)
                {
                    bool fly = !A.Evil || A.Fly; float p = A.Evil ? AvBlinkBlood : AvBlinkMerge, hx = dir.X / hl, hz = dir.Z / hl;
                    float r1 = sim.FleeReach(A, hx, hz, 0, p, fly);
                    if (r1 < p && sim.FleeReach(A, -hx, -hz, 0, p, fly) > r1 + 1f) { dir.X = -dir.X; dir.Z = -dir.Z; }
                }
            }
            return SafeBlinkDir(A, dir, w);
        }

        static void AvPick(Sim sim, Actor A, float hx, float hz, float vy, float probe, bool fly, AiState ai, out float ang, out bool up)
        {
            ang = 0; up = false;
            if (fly && (vy > 1.5f || vy < -1.5f)) vy = MathF.Sign(vy) * 1.5f;
            if (!fly) vy = 0;
            float side = ai != null && ai.Strafe < 0 ? -1 : 1;
            // 沿用上次选的那一侧(防左右抖动)
            if (ai != null && ai.AvAng0 != 0) side = ai.AvAng0 > 0 ? 1 : -1;
            float best = -1, bestAng = 0; bool bestUp = false;
            for (int pass = 0; pass < (fly ? 2 : 1); pass++)
            {
                float pv = pass == 0 ? vy : MathF.Max(vy, AvUpTilt);
                for (int i = 0; i < AvN; i++)
                {
                    for (int k = 0; k < (i == 0 ? 1 : 2); k++)
                    {
                        float sg = k == 0 ? side : -side, cs = AvCos[i], sn = AvSin[i] * sg;
                        float dx = hx * cs - hz * sn, dz = hx * sn + hz * cs;
                        float r = sim.FleeReach(A, dx, dz, pv, probe, fly);
                        if (r >= probe - .01f) { ang = i * .4f * sg; up = pass == 1; return; }
                        float score = r - i * .35f;      // 不通时: 探得越远越好, 略偏向期望方向
                        if (score > best) { best = score; bestAng = i * .4f * sg; bestUp = pass == 1; }
                    }
                }
            }
            if (best > 1.5f) { ang = bestAng; up = bestUp; }
        }

    }

    public partial class Sim
    {
        /// <summary>
        /// 逃跑探测: 从 A 出发沿水平单位方向 (hx,hz)(飞行时每水平米升降 vy)最多 dist 米, 按 1 米步进,
        /// 返回第一次受阻前的可通距离(全程通畅返回 dist)。
        /// 地面: 不可走区 / 身体高度内的结构盒子与碰撞柱 / 单步上坡 >1.2 米(峭壁) / 落差 >3 米(断崖)。
        /// 飞行: 飞行半径 / 天顶 / 地形高过脚 / 结构盒子与碰撞柱。
        /// </summary>
        public float FleeReach(Actor A, float hx, float hz, float vy, float dist, bool fly)
        {
            float r = MathF.Max(.3f, A.HbR * .9f), prev = 0;
            float py = fly ? A.Pos.Y : GroundAt(A.Pos.X, A.Pos.Y, A.Pos.Z);
            int n = (int)MathF.Ceiling(dist);
            for (int s = 1; s <= n; s++)
            {
                float d = MathF.Min(dist, s), x = A.Pos.X + hx * d, z = A.Pos.Z + hz * d, y;
                if (fly)
                {
                    y = A.Pos.Y + vy * d;
                    if (Env.FlyRadius > 0 && x * x + z * z > Env.FlyRadius * Env.FlyRadius) return prev;
                    if (y + BodyH > T.SKY.CEIL) return prev;
                    float g = Env.TerrainH(x, z); if (g > y + StepUp) return prev;
                    if (BodyBlocked(x, MathF.Max(y, g), z, r)) return prev;
                }
                else
                {
                    if (!Env.Walkable(x, z)) return prev;
                    y = GroundAt(x, py, z);
                    if (y - py > 1.2f || py - y > 3f) return prev;
                    if (BodyBlocked(x, y, z, r)) return prev;
                    py = y;
                }
                prev = d;
            }
            return dist;
        }
    }
}
