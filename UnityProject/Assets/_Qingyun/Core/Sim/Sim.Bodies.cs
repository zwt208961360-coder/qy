using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 人物身体互挡(策划 2026-12-06 定, 方案见 Docs/DESIGN_碰撞体积.md 第一步; 数值 Tuning.BODY = BodyDef)。
    // · 每个人(修士、凡人兵、妖禽)有一个竖直胶囊: 半径 = Actor.HbR, 高 BODY.Height。两人水平重叠、脚底高差 < 高 → 沿水平方向推开。
    // · 队友之间软推(每秒消掉 AllyRate 的重叠, 挤得过去), 敌我之间硬挡(每帧全部推开)。推开的份额按质量分: 修士 8、骑兵 3、凡人 1(凡人挤不动修士)。
    // · 穿人的情形: 合剑(MergeT)、血遁(BloodDashT)、遁(Dashing)期间不挡, 结束后若还重叠就照常推开; 瞬移本来就是落点, 落点重叠同样推开。
    //   羽灯鸟妖等分身(Phantom)、撼山兕兽身(自带兽身碰撞, Sim.Hunt.cs)、被关卡接管的凡人(推撞车/爬绳/走马道: MortalUnit.Busy)不参与。
    // · 击退(Kb)撞到敌方的身体: 沿接触方向的击退按质量做一次完全非弹性的分摊(把人撞进人堆, 人堆跟着退一点, 撞的人停下)。
    // · 推开后的位置再过一遍地形(Env.Walkable)与结构盒子(PushOut), 凡人兵再夹回自己的活动范围(墙头的不会被挤下墙)。
    // · 空间网格: 2 米一格, 每帧重建一次(几百人只是几百次插入); 武器的体(Sim.WeaponShapes.cs)也用它找附近的人。
    // 挂钩: Sim.Step 里 UpdateTemple 之后、UpdateWeapons 之前一行 UpdateBodies(dt)。

    public partial class Sim
    {
        // ---------- 人用的空间网格 ----------
        readonly Dictionary<long, int> _bgHead = new Dictionary<long, int>(1024);
        int[] _bgNext = new int[512]; Actor[] _bgA = new Actor[512]; float[] _bgM = new float[512]; Vec3[] _bgP0 = new Vec3[512]; byte[] _bgFlag = new byte[512];
        int _bgN; float _bgTime = -1; int _bgCount = -1; bool _bgDirty = true;
        float BgCell => MathF.Max(1f, T.BODY.Cell);
        static long BgKey(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;
        int BgC(float v) => (int)MathF.Floor(v / BgCell);
        /// <summary>统计: 本局推开过的(人, 帧)次数 / 其中敌我硬挡的次数。</summary>
        public int BodyPushes, BodyHardPushes;

        /// <summary>网格作废(测试里手动摆了人之后调用; 正常每帧自动重建)。</summary>
        public void BodyGridInvalidate() => _bgDirty = true;
        /// <summary>只走一遍身体互挡(测试用; 正常由 Step 调)。</summary>
        public void StepBodies(float dt) => UpdateBodies(dt);

        void BodyGridBuild()
        {
            _bgHead.Clear(); _bgN = 0;
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i]; if (a.Dead || a.Gone) continue;
                if (_bgN >= _bgA.Length)
                {
                    int n = _bgA.Length * 2;
                    Array.Resize(ref _bgNext, n); Array.Resize(ref _bgA, n); Array.Resize(ref _bgM, n); Array.Resize(ref _bgP0, n); Array.Resize(ref _bgFlag, n);
                }
                int id = _bgN++; _bgA[id] = a; _bgP0[id] = a.Pos;
                long k = BgKey(BgC(a.Pos.X), BgC(a.Pos.Z));
                _bgNext[id] = _bgHead.TryGetValue(k, out int h) ? h : -1; _bgHead[k] = id;
            }
            _bgTime = Time; _bgCount = Actors.Count; _bgDirty = false;
        }

        void BodyGridEnsure() { if (_bgDirty || _bgTime != Time || _bgCount != Actors.Count) BodyGridBuild(); }

        /// <summary>XZ 矩形 [x0,x1]×[z0,z1] 覆盖格子里的人(活着、没隐去; 格子按本帧开头的位置登记, 调用方自己留余量)。</summary>
        public void BodiesNear(float x0, float z0, float x1, float z1, List<Actor> outL)
        {
            BodyGridEnsure(); outL.Clear();
            int cx0 = BgC(x0), cx1 = BgC(x1), cz0 = BgC(z0), cz1 = BgC(z1);
            if ((long)(cx1 - cx0 + 1) * (cz1 - cz0 + 1) > 4096) { for (int i = 0; i < _bgN; i++) outL.Add(_bgA[i]); return; }      // 极长的线段: 直接全给
            for (int cx = cx0; cx <= cx1; cx++) for (int cz = cz0; cz <= cz1; cz++)
            {
                if (!_bgHead.TryGetValue(BgKey(cx, cz), out int j)) continue;
                for (; j >= 0; j = _bgNext[j]) outL.Add(_bgA[j]);
            }
        }

        /// <summary>推开时的质量(修士 / 骑兵 / 凡人; 飞舟灵核一类固定物当无穷大)。</summary>
        float BodyMass(Actor a)
        {
            if (RescueStatic(a)) return 1e6f;
            var u = MortalOf(a);
            if (u != null) return u.S.Role == GuanxingPlan.Role.Cavalry ? T.BODY.MassCav : T.BODY.MassMortal;
            return IsMortalSoldier(a) ? T.BODY.MassMortal : T.BODY.MassCult;
        }

        /// <summary>这一帧不挡人(可穿过): 阵眼 / 合剑 / 血遁 / 遁 / 分身 / 兽身 / 骑在鸦背上的人 / 被关卡接管的凡人。</summary>
        bool BodyGhost(Actor a)
        {
            if (Rescue != null && IsRescueEye(a)) return true;      // 阵眼是悬着的阵法光柱(半径 1.8 米), 不占地。当成身体挡人时, 主角不在场同门平均能碎 2 个阵眼、40 种子里 5 局破全阵(不挡: 1.1 个、0 局)
            if (a.Phantom || a.MergeT > 0 || a.BloodDashT > 0 || a.Dashing || HuntBeastPart(a) || IsE5Swarm(a)) return true;      // 血蝠群是一团蝙蝠, 不挡人
            if (E5Riders != null && (a.Kind == E5R.RiderKind || a.Kind == E5R.LeadKind))      // 骑在鸦背上的人: 人和坐骑算一个身体(坐骑挡), 不把人从鞍上推下来
                foreach (var r in E5Riders.Riders) if (r.Man == a) return r.ManState == 0;
            var u = MortalOf(a); return u != null && u.Busy;
        }

        /// <summary>每帧: 重叠的两人沿水平方向推开(队友软、敌我硬, 按质量分), 再把被推的人放回能站的地方。</summary>
        void UpdateBodies(float dt)
        {
            var B = T.BODY; if (!B.On || Mode != GameMode.Fight) { _bgDirty = true; return; }
            BodyGridBuild();
            for (int i = 0; i < _bgN; i++) { var a = _bgA[i]; bool g = BodyGhost(a); _bgFlag[i] = (byte)(g ? 1 : 0); _bgM[i] = g ? 0 : BodyMass(a); }
            float soft = 1 - MathF.Exp(-dt * MathF.Max(0, B.AllyRate)), hard = MathUtil.Clamp(B.FoeK, 0, 1), H = B.Height;
            for (int i = 0; i < _bgN; i++)
            {
                if (_bgFlag[i] == 1) continue;
                var a = _bgA[i]; int cx = BgC(_bgP0[i].X), cz = BgC(_bgP0[i].Z);
                for (int ox = -1; ox <= 1; ox++) for (int oz = -1; oz <= 1; oz++)
                {
                    if (!_bgHead.TryGetValue(BgKey(cx + ox, cz + oz), out int j)) continue;
                    for (; j >= 0; j = _bgNext[j])
                    {
                        if (j <= i || (_bgFlag[j] & 1) == 1) continue;
                        var b = _bgA[j];
                        float dy = b.Pos.Y - a.Pos.Y; if (dy >= H || dy <= -H) continue;
                        float dx = b.Pos.X - a.Pos.X, dz = b.Pos.Z - a.Pos.Z, R = a.HbR + b.HbR, d2 = dx * dx + dz * dz;
                        if (d2 >= R * R) continue;
                        float d = MathF.Sqrt(d2), nx, nz;
                        if (d > 1e-4f) { nx = dx / d; nz = dz / d; }
                        else { float ang = ((a.Id * 73856093) ^ (b.Id * 19349663)) % 628 * .01f; nx = MathF.Cos(ang); nz = MathF.Sin(ang); }      // 正好叠在一点: 按两人编号定一个方向(确定性)
                        bool foe = a.Team != b.Team && !T.BODY.AllSoft;
                        float pen = R - d, c = pen * (foe ? hard : soft);
                        if (!foe) c = MathF.Max(c, pen - R * MathUtil.Clamp(B.SoftMaxOverlap, 0, 1));      // 软推的底线: 叠得太深的部分当帧推开(可以挤着擦肩, 不能穿心而过)
                        if (c <= 1e-5f) continue;
                        float ma = _bgM[i], mb = _bgM[j], wa = mb / (ma + mb), wb = ma / (ma + mb);
                        a.Pos.X -= nx * c * wa; a.Pos.Z -= nz * c * wa; b.Pos.X += nx * c * wb; b.Pos.Z += nz * c * wb;
                        _bgFlag[i] |= 2; _bgFlag[j] |= 2; BodyPushes++; if (foe) BodyHardPushes++;
                        if (foe && B.KbTransfer)
                        {   // 击退撞人: 沿接触方向的相对击退速度按质量分摊(完全非弹性)
                            float kn = (a.Kb.X - b.Kb.X) * nx + (a.Kb.Z - b.Kb.Z) * nz;
                            if (kn > .5f)
                            {
                                float jm = kn * ma * mb / (ma + mb);
                                a.Kb.X -= nx * jm / ma; a.Kb.Z -= nz * jm / ma; b.Kb.X += nx * jm / mb; b.Kb.Z += nz * jm / mb;
                            }
                        }
                    }
                }
            }
            for (int i = 0; i < _bgN; i++) if ((_bgFlag[i] & 2) != 0) BodySettle(_bgA[i], _bgP0[i]);
            _bgDirty = true;      // 位置变了: 武器查询前按新位置重建
        }

        /// <summary>被推过的人: 不进墙、不出活动范围; 脚下没地了就让他掉下去(站定不动、跳过 MoveActor 的凡人也一样), 小台阶顺势踩上。</summary>
        void BodySettle(Actor a, Vec3 p0)
        {
            var p = a.Pos;
            if (!a.Fly && !Env.Walkable(p.X, p.Z))
            {
                if (Env.Walkable(p.X, p0.Z)) p.Z = p0.Z; else if (Env.Walkable(p0.X, p.Z)) p.X = p0.X; else { p.X = p0.X; p.Z = p0.Z; }
            }
            var u = MortalOf(a);
            if (u != null) { p.X = MathUtil.Clamp(p.X, MathF.Min(u.X0, p0.X), MathF.Max(u.X1, p0.X)); p.Z = MathUtil.Clamp(p.Z, MathF.Min(u.Z0, p0.Z), MathF.Max(u.Z1, p0.Z)); }
            PushOut(ref p, a.HbR + .02f);
            if (!a.Fly && a.OnGround)
            {
                float g = GroundAt(p.X, p.Y, p.Z, a.HbR * .85f);
                if (g < p.Y - .7f) a.OnGround = false;
                else if (g > p.Y && g < p.Y + .5f) p.Y = g;
            }
            a.Pos = p; UpdateBoxes(a);
        }

        // ---------- 走不动就侧移(凡人兵; 身体互挡之后人会挤在墙角 / 门洞 / 柱子边) ----------
        readonly Dictionary<MortalUnit, (Vec3 P, float T, float Side, Vec3 Step)> _bodyJam = new Dictionary<MortalUnit, (Vec3, float, float, Vec3)>();
        /// <summary>侧移判定: 想走(mv ≥ .2)却 JamT 秒没挪过 JamD 米 → 往 mv 的左或右(随机)斜后方让 SideT 秒。</summary>
        public const float JamT = 1.2f, JamD = .3f, SideT = .8f;
        /// <summary>统计: 侧移让路的次数。</summary>
        public int BodySidesteps;

        /// <summary>MortalTick 末尾(MortalDrive 之前): 顶着墙角或人堆、想走走不动的凡人兵往旁边让一步(骑兵有自己的"冲不动就拨马")。</summary>
        Vec3 MortalSidestep(MortalArmy M, MortalUnit u, Vec3 mv, float dt)
        {
            var s = u.S; var A = u.A;
            if (!T.BODY.On || u.Busy || s.Role == GuanxingPlan.Role.Cavalry || s.Act == GxAct.Jump || mv.LengthSq < .04f) { _bodyJam.Remove(u); return mv; }
            _bodyJam.TryGetValue(u, out var j);
            if (j.Side > 0) { j.Side -= dt; _bodyJam[u] = j; return MortalKeepIn(M, u, j.Step); }
            if (j.T <= 0 || FlatDist(A.Pos, j.P) > JamD) { if (_bodyJam.Count > 4096) _bodyJam.Clear(); _bodyJam[u] = (A.Pos, JamT, 0, Vec3.Zero); return mv; }
            j.T -= dt;
            if (j.T <= 0)
            {
                float l = MathF.Sqrt(mv.X * mv.X + mv.Z * mv.Z), nx = mv.X / l, nz = mv.Z / l, sg = Rng.Range(0f, 1f) < .5f ? -1 : 1;
                var st = new Vec3(-nz * sg - nx * .35f, 0, nx * sg - nz * .35f); st = st / st.Length * .9f;
                j = (A.Pos, JamT, SideT, st); BodySidesteps++; _bodyJam[u] = j; return MortalKeepIn(M, u, st);
            }
            _bodyJam[u] = j; return mv;
        }
    }
}
