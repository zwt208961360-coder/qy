using System;

namespace Qingyun.Core
{
    public partial class AiState
    {
        /// <summary>卡墙检测 + 绕行路径(Sim.Unstick.cs)。NavPath 首次卡住时分配一次, 之后复用。</summary>
        public Vec3 StuckRef; public float StuckChkT, StuckT;
        public Vec3[] NavPath; public int NavCount, NavI, NavSide = 1; public float NavT; public Vec3 NavGoal;
    }

    /// <summary>
    /// AI 地面/低空移动的脱困: AiBrain 只会朝目标直走(碰撞只把人推回墙外), 目标在建筑另一侧时会顶着墙原地踏步。
    /// 每 .25 秒量一次实际位移, 连续 ~1 秒不到期望的 25% 就在角色周围的 1 米格子上做一次 A*(结构盒子/碰撞柱/不可走区为障碍),
    /// 把路径拉直成少量路点后沿路点走, 走完或超时交回 AiBrain。只在卡住时寻路; 所有缓冲区按 Sim 预分配, 每帧无分配。
    /// 钩子: UpdateEnemies 中 AiBrain.Think / FormationSteer 之后、MoveActor 之前。
    /// </summary>
    public partial class Sim
    {
        const float StuckWin = .25f, StuckNeed = 1f, StuckRatio = .25f, NavCell = 1f;
        const int NavW = 128, NavMaxExpand = 7000, NavPathMax = 24, NavLook = 40;
        const byte NavProbed = 1, NavBlock = 2, NavClosed = 4;
        static readonly int[] NavDX = { -1, 0, 1, -1, 1, -1, 0, 1 }, NavDZ = { -1, -1, -1, 0, 0, 1, 1, 1 };
        int[] _navStamp, _navFrom, _navHeap, _navTmp; float[] _navG, _navF, _navY; byte[] _navFlag; int _navGen, _navHeapN; int _navOX, _navOZ; float _navR;

        void AiUnstick(Actor A, float dt)
        {
            var ai = A.Ai; if (ai == null || AirOnly) return;
            if (A.MergeT > 0 || A.BloodDashT > 0 || FormationActive && _formationHolders.Contains(A)) { ai.NavCount = 0; ai.StuckT = 0; ai.StuckChkT = 0; ai.StuckRef = A.Pos; return; }
            Vec3 mv = A.Mv; float mh = MathF.Sqrt(mv.X * mv.X + mv.Z * mv.Z);
            // —— 沿绕行路点走(AI 本帧不想移动则放弃) ——
            if (ai.NavCount > 0)
            {
                ai.NavT -= dt;
                if (ai.NavT <= 0 || mh < .2f) ai.NavCount = 0;
                else
                {
                    while (ai.NavI < ai.NavCount) { var p = ai.NavPath[ai.NavI]; float ex = p.X - A.Pos.X, ez = p.Z - A.Pos.Z; if (ex * ex + ez * ez > .7f * .7f) break; ai.NavI++; }
                    if (ai.NavI >= ai.NavCount) ai.NavCount = 0;
                    else
                    {
                        var p = ai.NavPath[ai.NavI]; float ex = p.X - A.Pos.X, ez = p.Z - A.Pos.Z, el = MathF.Sqrt(ex * ex + ez * ez);
                        A.Mv = new Vec3(ex / el, mv.Y, ez / el); A.WantDash = A.WantDash && !A.Fly;
                        A.Yaw = MathUtil.AngLerp(A.Yaw, MathUtil.LookYaw(ex, ez), 1 - MathF.Exp(-dt * 6));
                    }
                }
            }
            // —— 卡墙检测: 想走(|mv|>.4)却几乎没挪窝 ——
            ai.StuckChkT += dt; if (ai.StuckChkT < StuckWin) return;
            float win = ai.StuckChkT; ai.StuckChkT = 0;
            float dx = A.Pos.X - ai.StuckRef.X, dz = A.Pos.Z - ai.StuckRef.Z, moved = MathF.Sqrt(dx * dx + dz * dz); ai.StuckRef = A.Pos;
            var fm = A.Mv; float fh = MathF.Sqrt(fm.X * fm.X + fm.Z * fm.Z);
            bool trying = fh > .4f && A.Stagger <= 0 && A.Bind <= 0 && A.MoveLockT <= 0 && A.SlashT <= 0;
            if (trying && moved < fh * T.MISC.BASE_RUN * A.St.Spd * win * StuckRatio) ai.StuckT += win; else ai.StuckT = 0;
            if (ai.StuckT < StuckNeed) return;
            ai.StuckT = 0;
            // 目标点: 正在绕行就沿用原目标; 否则朝着(大致)目标走时取目标位置, 不然取意图方向 12 米外
            Vec3 goal;
            if (ai.NavCount > 0) goal = ai.NavGoal;
            else
            {
                float gx = mh > 1e-3f ? mv.X / mh : MathF.Sin(A.Yaw), gz = mh > 1e-3f ? mv.Z / mh : MathF.Cos(A.Yaw);
                goal = new Vec3(A.Pos.X + gx * 12, A.Pos.Y, A.Pos.Z + gz * 12);
                var tg = A.Target;
                if (tg != null && !tg.Dead) { float tx = tg.Pos.X - A.Pos.X, tz = tg.Pos.Z - A.Pos.Z, tl = MathF.Sqrt(tx * tx + tz * tz); if (tl > 1 && (tx * gx + tz * gz) / tl > .3f) goal = tg.Pos; }
            }
            if (ai.NavPath == null) ai.NavPath = new Vec3[NavPathMax];
            ai.NavGoal = goal; ai.NavI = 0;
            ai.NavCount = PlanPath(A.Pos, goal, A.HbR * .9f, ai.NavPath, out float len);
            if (ai.NavCount == 0)
            {
                // 无路可寻(四面被围/目标方向全堵): 侧移一小段, 左右交替
                ai.NavSide = -ai.NavSide; float gx = goal.X - A.Pos.X, gz = goal.Z - A.Pos.Z, gl = MathF.Max(1e-3f, MathF.Sqrt(gx * gx + gz * gz));
                ai.NavPath[0] = new Vec3(A.Pos.X - gz / gl * 2.5f * ai.NavSide, A.Pos.Y, A.Pos.Z + gx / gl * 2.5f * ai.NavSide); ai.NavCount = 1; len = 2.5f;
            }
            ai.NavT = len / MathF.Max(1, T.MISC.BASE_RUN * A.St.Spd) * 2f + 1.5f;
        }

        // ================= 网格 A* =================
        int NavIdx(int cx, int cz) => cz * NavW + cx;

        /// <summary>格子是否挡路(懒求值, 本次寻路内缓存): 不可走 / 身体高度内有结构盒子或碰撞柱。</summary>
        bool NavBlocked(int i)
        {
            if (_navStamp[i] != _navGen) { _navStamp[i] = _navGen; _navFlag[i] = 0; _navG[i] = float.MaxValue; }
            if ((_navFlag[i] & NavProbed) != 0) return (_navFlag[i] & NavBlock) != 0;
            float x = _navOX + (i % NavW + .5f) * NavCell, z = _navOZ + (i / NavW + .5f) * NavCell, y = 0;
            bool bl = !Env.Walkable(x, z);
            if (!bl) { y = FloorAt(x, z); bl = BodyBlocked(x, y, z, _navR); }
            _navY[i] = y; _navFlag[i] |= (byte)(NavProbed | (bl ? NavBlock : 0));
            return bl;
        }

        bool BodyBlocked(float x, float y, float z, float r)
        {
            foreach (var c in Env.Colliders)
            {
                if (y + BodyH < c.Y0 || y > c.Y1) continue;
                float ex = x - c.X, ez = z - c.Z, m = c.R + r; if (ex * ex + ez * ez < m * m) return true;
            }
            if (Env.Structures == null || Env.Structures.Count == 0) return false;
            var ids = Nearby(x, z, r);
            for (int k = 0; k < ids.Count; k++) { int id = ids[k]; var b = Grid.Box[id]; if (b.Y1 > y + StepUp && b.Y0 < y + BodyH && Grid.InFoot(id, x, z, r)) return true; }
            return false;
        }

        void NavPush(int i)
        {
            if (_navHeapN >= _navHeap.Length) return;
            int k = _navHeapN++; float f = _navF[i];
            while (k > 0) { int p = (k - 1) >> 1; if (_navF[_navHeap[p]] <= f) break; _navHeap[k] = _navHeap[p]; k = p; }
            _navHeap[k] = i;
        }

        int NavPop()
        {
            int top = _navHeap[0], last = _navHeap[--_navHeapN]; float f = _navF[last]; int k = 0;
            while (true)
            {
                int c = 2 * k + 1; if (c >= _navHeapN) break;
                if (c + 1 < _navHeapN && _navF[_navHeap[c + 1]] < _navF[_navHeap[c]]) c++;
                if (_navF[_navHeap[c]] >= f) break; _navHeap[k] = _navHeap[c]; k = c;
            }
            if (_navHeapN > 0) _navHeap[k] = last;
            return top;
        }

        static float Octile(int ax, int az, int bx, int bz) { int dx = Math.Abs(ax - bx), dz = Math.Abs(az - bz); return dx > dz ? dx + .414f * dz : dz + .414f * dx; }

        /// <summary>格子直线可通(每半格采样一次)。</summary>
        bool NavLine(int a, int b)
        {
            float ax = a % NavW + .5f, az = a / NavW + .5f, bx = b % NavW + .5f, bz = b / NavW + .5f;
            float dx = bx - ax, dz = bz - az; int n = (int)(MathF.Max(MathF.Abs(dx), MathF.Abs(dz)) * 2) + 1; float py = _navY[a];
            for (int s = 1; s <= n; s++)
            {
                float t = s / (float)n; int i = NavIdx((int)(ax + dx * t), (int)(az + dz * t));
                if (NavBlocked(i) || MathF.Abs(_navY[i] - py) > StepUp * 1.5f) return false; py = _navY[i];
            }
            return true;
        }

        /// <summary>
        /// from→goal 的绕障路径(XZ, 1 米格, 128 米窗口; 目标过远则截到窗口内, 目标不可达则走到离它最近的可达格)。
        /// 写入 outPath(已拉直的路点), 返回路点数; 0 = 无路。len = 路径长度(米)。
        /// </summary>
        public int PlanPath(Vec3 from, Vec3 goal, float r, Vec3[] outPath, out float len)
        {
            len = 0;
            if (_navStamp == null)
            {
                int n = NavW * NavW; _navStamp = new int[n]; _navFrom = new int[n]; _navG = new float[n]; _navF = new float[n]; _navY = new float[n]; _navFlag = new byte[n];
                _navHeap = new int[NavMaxExpand * 4]; _navTmp = new int[NavMaxExpand + 8];
            }
            _navGen++; _navHeapN = 0; _navR = r;
            float gx = goal.X - from.X, gz = goal.Z - from.Z, gm = MathF.Max(MathF.Abs(gx), MathF.Abs(gz)), lim = NavW * NavCell * .5f - 4;
            if (gm > lim) { gx *= lim / gm; gz *= lim / gm; }
            _navOX = (int)MathF.Floor(from.X + gx * .5f) - NavW / 2; _navOZ = (int)MathF.Floor(from.Z + gz * .5f) - NavW / 2;
            int sx = (int)MathF.Floor(from.X - _navOX), sz = (int)MathF.Floor(from.Z - _navOZ), tx = (int)MathF.Floor(from.X + gx - _navOX), tz = (int)MathF.Floor(from.Z + gz - _navOZ);
            if (sx < 1 || sz < 1 || sx >= NavW - 1 || sz >= NavW - 1) return 0;
            tx = Math.Min(Math.Max(tx, 1), NavW - 2); tz = Math.Min(Math.Max(tz, 1), NavW - 2);
            int si = NavIdx(sx, sz), ti = NavIdx(tx, tz);
            if (NavBlocked(si))
            {
                // 贴墙站着时起点格的中心常落在墙里: 改用离实际位置最近的空闲邻格(就是人所在的那一侧, 不会把路径起点放到墙另一面)
                int bi = -1; float bd = float.MaxValue;
                for (int k = 0; k < 8; k++)
                {
                    int nx = sx + NavDX[k], nz = sz + NavDZ[k], ni = NavIdx(nx, nz); if (NavBlocked(ni)) continue;
                    float ex = _navOX + nx + .5f - from.X, ez = _navOZ + nz + .5f - from.Z, d2 = ex * ex + ez * ez; if (d2 < bd) { bd = d2; bi = ni; }
                }
                if (bi < 0) return 0;
                si = bi; sx = si % NavW; sz = si / NavW;
            }
            _navG[si] = 0; _navF[si] = Octile(sx, sz, tx, tz); _navFrom[si] = -1; NavPush(si);
            int best = si; float bestH = _navF[si]; int expand = 0;
            while (_navHeapN > 0 && expand < NavMaxExpand)
            {
                int c = NavPop(); if ((_navFlag[c] & NavClosed) != 0) continue;
                _navFlag[c] |= NavClosed; expand++;
                int cx = c % NavW, cz = c / NavW; float h = Octile(cx, cz, tx, tz);
                if (h < bestH) { bestH = h; best = c; }
                if (c == ti) break;
                for (int k = 0; k < 8; k++)
                {
                    int ox = NavDX[k], oz = NavDZ[k];
                    int nx = cx + ox, nz = cz + oz; if (nx < 1 || nz < 1 || nx >= NavW - 1 || nz >= NavW - 1) continue;
                    int ni = NavIdx(nx, nz); if (NavBlocked(ni) || (_navFlag[ni] & NavClosed) != 0) continue;
                    if (ox != 0 && oz != 0 && (NavBlocked(NavIdx(cx + ox, cz)) || NavBlocked(NavIdx(cx, cz + oz)))) continue;      // 斜走不切墙角
                    if (MathF.Abs(_navY[ni] - _navY[c]) > StepUp * 1.5f) continue;      // 高差过大(断崖/高台)
                    float g = _navG[c] + (ox != 0 && oz != 0 ? 1.414f : 1f);
                    if (g >= _navG[ni]) continue;
                    _navG[ni] = g; _navF[ni] = g + Octile(nx, nz, tx, tz); _navFrom[ni] = c; NavPush(ni);
                }
            }
            if (best == si) return 0;
            int m = 0; for (int i = best; i >= 0 && m < _navTmp.Length; i = _navFrom[i]) _navTmp[m++] = i;      // 反序: _navTmp[m-1] = 起点
            // 拉直: 从当前点往后找最远的直线可达点
            int cnt = 0, cur = m - 1;
            while (cur > 0 && cnt < outPath.Length)
            {
                int nxt = cur - 1, lookEnd = Math.Max(0, cur - NavLook);
                for (int j = cur - 2; j >= lookEnd; j--) { if (NavLine(_navTmp[cur], _navTmp[j])) nxt = j; else break; }
                int ci = _navTmp[nxt]; var p = new Vec3(_navOX + (ci % NavW + .5f) * NavCell, _navY[ci], _navOZ + (ci / NavW + .5f) * NavCell);
                Vec3 q = cnt == 0 ? from : outPath[cnt - 1]; len += MathF.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Z - q.Z) * (p.Z - q.Z));
                outPath[cnt++] = p; cur = nxt;
            }
            return cnt;
        }
    }
}
