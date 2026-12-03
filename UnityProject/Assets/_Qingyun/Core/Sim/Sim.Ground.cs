using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 结构盒子的空间网格: 全部 BoxCol 按 8 米格子索引(按盒子在 XZ 的外接 AABB 登记到覆盖的格子)。
    /// 查询只看附近格子; 结构变化(半毁开洞/倒塌/重来复原)时只重建该结构的条目。换场景(Env 或 Structures 列表变了)时整体重建。
    /// 兜底: 查询中发现某结构的 Boxes 列表或数量变了(别处直接改了盒子), 会自动重建该结构并重查。
    /// </summary>
    public sealed class BoxGrid
    {
        public const float Cell = 8f;
        public BoxCol[] Box = new BoxCol[256]; public float[] Cos = new float[256], Sin = new float[256]; public Structure[] Owner = new Structure[256];
        int[] _stamp = new int[256]; List<BoxCol>[] _ref = new List<BoxCol>[256]; int[] _refN = new int[256];
        public int Count; int _cur;
        readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();
        readonly Dictionary<Structure, List<int>> _ids = new Dictionary<Structure, List<int>>();
        public WorldEnv Env; List<Structure> _list; int _listN;
        readonly List<Structure> _dirty = new List<Structure>();

        static long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;
        static int C(float v) => (int)MathF.Floor(v / Cell);

        /// <summary>环境/结构列表变了就整体重建。</summary>
        public void Sync(WorldEnv env)
        {
            if (env == Env && env != null && env.Structures == _list && (_list == null || _list.Count == _listN)) return;
            Rebuild(env);
        }
        public void Rebuild(WorldEnv env)
        {
            Env = env; _list = env?.Structures; _listN = _list?.Count ?? 0; _cells.Clear(); _ids.Clear(); Count = 0;
            if (_list != null) foreach (var s in _list) Insert(s);
        }
        void Grow()
        {
            int n = Box.Length * 2;
            Array.Resize(ref Box, n); Array.Resize(ref Cos, n); Array.Resize(ref Sin, n); Array.Resize(ref Owner, n); Array.Resize(ref _stamp, n); Array.Resize(ref _ref, n); Array.Resize(ref _refN, n);
        }
        void Insert(Structure s)
        {
            var ids = new List<int>(s.Boxes.Count); _ids[s] = ids;
            for (int i = 0; i < s.Boxes.Count; i++)
            {
                if (Count >= Box.Length) Grow();
                var b = s.Boxes[i]; int id = Count++;
                Box[id] = b; Cos[id] = MathF.Cos(b.Yaw); Sin[id] = MathF.Sin(b.Yaw); Owner[id] = s; _stamp[id] = 0; _ref[id] = s.Boxes; _refN[id] = s.Boxes.Count; ids.Add(id);
                float ac = MathF.Abs(Cos[id]), asn = MathF.Abs(Sin[id]), ex = b.HW * ac + b.HD * asn, ez = b.HW * asn + b.HD * ac;
                for (int cx = C(b.X - ex); cx <= C(b.X + ex); cx++) for (int cz = C(b.Z - ez); cz <= C(b.Z + ez); cz++)
                {
                    long k = Key(cx, cz); if (!_cells.TryGetValue(k, out var l)) { l = new List<int>(8); _cells[k] = l; } l.Add(id);
                }
            }
        }
        /// <summary>结构的盒子变了: 作废旧条目(Owner=null), 重新登记。旧条目太多时整体压缩重建。</summary>
        public void Update(Structure s)
        {
            if (_ids.TryGetValue(s, out var old)) foreach (int id in old) Owner[id] = null;
            if (_list == null || !_list.Contains(s)) { _ids.Remove(s); return; }
            Insert(s);
            if (Count > 4096 && Count > Live() * 2) Rebuild(Env);
        }
        int Live() { int n = 0; foreach (var kv in _ids) n += kv.Value.Count; return n; }

        /// <summary>取 XZ 矩形 [x0,x1]×[z0,z1] 覆盖格子里的盒子 id(去重)放进 outIds。</summary>
        public void Query(float x0, float z0, float x1, float z1, List<int> outIds)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                outIds.Clear(); _dirty.Clear(); _cur++;
                for (int cx = C(x0); cx <= C(x1); cx++) for (int cz = C(z0); cz <= C(z1); cz++)
                {
                    if (!_cells.TryGetValue(Key(cx, cz), out var l)) continue;
                    for (int j = 0; j < l.Count; j++)
                    {
                        int id = l[j]; var o = Owner[id]; if (o == null || _stamp[id] == _cur) continue; _stamp[id] = _cur;
                        if (o.State == StructState.Destroyed) continue;      // 废墟不再有碰撞(不挡法宝/人, 也不当地面)
                        if (o.Boxes != _ref[id] || o.Boxes.Count != _refN[id]) { if (!_dirty.Contains(o)) _dirty.Add(o); continue; }
                        outIds.Add(id);
                    }
                }
                if (_dirty.Count == 0) return;
                foreach (var s in _dirty) Update(s);
            }
        }
        public bool InFoot(int id, float x, float z, float pad)
        {
            var b = Box[id]; float c = Cos[id], s = Sin[id], dx = x - b.X, dz = z - b.Z;
            return MathF.Abs(dx * c - dz * s) <= b.HW + pad && MathF.Abs(dx * s + dz * c) <= b.HD + pad;
        }
        public bool Inside(int id, Vec3 p, float pad) => p.Y >= Box[id].Y0 - pad && p.Y <= Box[id].Y1 + pad && InFoot(id, p.X, p.Z, pad);
    }

    /// <summary>
    /// "地面"系统: 结构盒子(BoxCol)的顶面也是地面。落脚高度 = max(地形高, 脚下所有顶面 ≤ 脚高+StepUp 的盒子顶面)。
    /// 于是能走上楼梯(每级 .3)、站在楼板/瓦砾/矮墙/屋顶上, 走出楼板边缘就掉下去(重力沿用 MoveActor 的 Vy)。
    /// 水平阻挡: 只有"顶面高于脚高+StepUp 且底面低于头顶"的盒子挡人(门楣、楼板在头顶上方时不挡)。
    /// 头顶: 向上飞/跳时被头顶盒子的底面挡住(屋顶挡飞行, 要从门洞或屋顶破洞进出)。
    /// 所有查询走 BoxGrid(8 米格子), 只看附近格子。所有场景通用; 没有结构时等价于原来的 TerrainH。
    /// </summary>
    public partial class Sim
    {
        public const float StepUp = .6f, BodyH = 1.7f;
        public readonly BoxGrid Grid = new BoxGrid();
        readonly List<int> _gq = new List<int>(64);
        readonly HashSet<Structure> _gqS = new HashSet<Structure>();

        /// <summary>取以 (x,z) 为心、半径 r 的附近盒子(结果在 _gq 里)。</summary>
        List<int> Nearby(float x, float z, float r) { Grid.Sync(Env); Grid.Query(x - r, z - r, x + r, z + r, _gq); return _gq; }
        /// <summary>结构盒子变化后调用(半毁开洞/倒塌/复原), 更新网格。</summary>
        public void GridUpdate(Structure s) { Grid.Sync(Env); Grid.Update(s); _sBound.Remove(s); }

        struct SBound { public int N; public float R, Top; }
        readonly Dictionary<Structure, SBound> _sBound = new Dictionary<Structure, SBound>();

        /// <summary>结构的外接圆半径(以 s.X,s.Z 为心)与最高点, 按盒子数缓存(盒子变化时重算)。</summary>
        SBound BoundOf(Structure s)
        {
            if (_sBound.TryGetValue(s, out var b) && b.N == s.Boxes.Count) return b;
            float r = 0, top = 0;
            foreach (var x in s.Boxes) { float dx = x.X - s.X, dz = x.Z - s.Z; r = MathF.Max(r, MathF.Sqrt(dx * dx + dz * dz) + x.BoundR); top = MathF.Max(top, x.Y1); }
            b = new SBound { N = s.Boxes.Count, R = r, Top = top }; _sBound[s] = b; return b;
        }

        /// <summary>(x,z) 处、脚高 y 的角色能站的最高面: max(地形, 顶面 ≤ y+StepUp 的盒子顶)。pad: 脚底半径。</summary>
        public float GroundAt(float x, float y, float z, float pad = .12f)
        {
            float g = Env.TerrainH(x, z); if (Env.Structures == null || Env.Structures.Count == 0) return g;
            float lim = y + StepUp; var ids = Nearby(x, z, pad);
            for (int i = 0; i < ids.Count; i++) { int id = ids[i]; float t = Grid.Box[id].Y1; if (t > g && t <= lim && Grid.InFoot(id, x, z, pad)) g = t; }
            return g;
        }
        /// <summary>出生/复位用: 站在 (x,z) 的街面高度(地形 + 台阶等矮于 StepUp 的东西), 不会落到屋顶上。</summary>
        public float FloorAt(float x, float z) => GroundAt(x, Env.TerrainH(x, z), z);

        /// <summary>头顶限制: 头顶 headY 往上最近的盒子底面(没有则 +∞)。</summary>
        public float CeilingAt(float x, float headY, float z, float pad)
        {
            float c = float.MaxValue; if (Env.Structures == null || Env.Structures.Count == 0) return c;
            var ids = Nearby(x, z, pad);
            for (int i = 0; i < ids.Count; i++) { int id = ids[i]; float y0 = Grid.Box[id].Y0; if (y0 >= headY - .05f && y0 < c && Grid.InFoot(id, x, z, pad)) c = y0; }
            return c;
        }

        /// <summary>把角色从挡身的盒子里推出(水平)。脚下能踩上去的(顶 ≤ 脚+StepUp)与头顶以上的盒子不挡。</summary>
        void PushOutBoxes(ref Vec3 pos, float rad)
        {
            if (Env.Structures == null || Env.Structures.Count == 0) return;
            var ids = Nearby(pos.X, pos.Z, rad + .1f);
            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i]; var b = Grid.Box[id];
                if (b.Y1 <= pos.Y + StepUp || b.Y0 >= pos.Y + BodyH) continue;
                float c = Grid.Cos[id], sn = Grid.Sin[id], dx = pos.X - b.X, dz = pos.Z - b.Z;
                float lx = dx * c - dz * sn, lz = dx * sn + dz * c, ex = b.HW + rad - MathF.Abs(lx), ez = b.HD + rad - MathF.Abs(lz);
                if (ex <= 0 || ez <= 0) continue;
                if (ex < ez) lx += lx < 0 ? -ex : ex; else lz += lz < 0 ? -ez : ez;
                pos.X = b.X + lx * c + lz * sn; pos.Z = b.Z - lx * sn + lz * c;
            }
        }

        /// <summary>镜头防穿墙(Game/Control 的 CameraRig 用): 把镜头点推出与它同高度的盒子。</summary>
        public void CameraPushOut(ref Vec3 p, float rad)
        {
            if (Env.Structures == null || Env.Structures.Count == 0) return;
            var ids = Nearby(p.X, p.Z, rad + .1f);
            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i]; var b = Grid.Box[id];
                if (p.Y < b.Y0 - .3f || p.Y > b.Y1 + .3f) continue;
                float c = Grid.Cos[id], sn = Grid.Sin[id], dx = p.X - b.X, dz = p.Z - b.Z;
                float lx = dx * c - dz * sn, lz = dx * sn + dz * c, ex = b.HW + rad - MathF.Abs(lx), ez = b.HD + rad - MathF.Abs(lz);
                if (ex <= 0 || ez <= 0) continue;
                if (ex < ez) lx += lx < 0 ? -ex : ex; else lz += lz < 0 ? -ez : ez;
                p.X = b.X + lx * c + lz * sn; p.Z = b.Z - lx * sn + lz * c;
            }
        }

        /// <summary>点 p(半径 pad)碰到的第一个结构盒子的主人; 没有返回 null。武器/合剑撞建筑用。</summary>
        public Structure StructureAt(Vec3 p, float pad)
        {
            if (Env.Structures == null || Env.Structures.Count == 0) return null;
            var ids = Nearby(p.X, p.Z, pad);
            for (int i = 0; i < ids.Count; i++) if (Grid.Inside(ids[i], p, pad)) return Grid.Owner[ids[i]];
            return null;
        }

        /// <summary>线段 from→to 的 XZ 包围盒里的结构(去重), 供飞剑绕障。</summary>
        HashSet<Structure> StructuresAlong(Vec3 from, Vec3 to, float pad)
        {
            _gqS.Clear(); if (Env.Structures == null || Env.Structures.Count == 0) return _gqS;
            Grid.Sync(Env);
            Grid.Query(MathF.Min(from.X, to.X) - pad, MathF.Min(from.Z, to.Z) - pad, MathF.Max(from.X, to.X) + pad, MathF.Max(from.Z, to.Z) + pad, _gq);
            foreach (int id in _gq) _gqS.Add(Grid.Owner[id]);
            return _gqS;
        }

        /// <summary>竖直上升(飞/跳)时的头顶阻挡: 返回被限制后的新脚高; blocked=true 表示撞到了。</summary>
        float HeadClamp(Actor A, float fromY, float toY, out bool blocked)
        {
            blocked = false; if (toY <= fromY) return toY;
            float ceil = CeilingAt(A.Pos.X, fromY + BodyH, A.Pos.Z, A.HbR * .7f);
            if (toY + BodyH > ceil) { blocked = true; return MathF.Max(fromY, ceil - BodyH - .01f); }
            return toY;
        }
    }
}
