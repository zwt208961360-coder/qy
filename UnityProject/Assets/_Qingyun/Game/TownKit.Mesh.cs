using System;
using System.Collections.Generic;
using UnityEngine;

namespace Qingyun.Game
{
    public enum RoofStyle { Gable, Hip, HipGable, Pyramid }

    /// <summary>
    /// 建筑美术用的顶点色网格累加器: 一座建筑的所有零件(盒子/棱柱/椭球/屋面/墙段)累加进一个网格, 最后生成一个 GameObject,
    /// 子网格 0 = 普通卡通描边材质(颜色在顶点色里), 子网格 1 = 暖光自发光(窗纸/灯笼/佛光)。整城共享两三个材质。
    /// 坐标是 Unity 局部坐标(建筑正面朝 -z)。
    /// </summary>
    public class KitMesh
    {
        public readonly List<Vector3> V = new List<Vector3>(2048);
        public readonly List<Color> C = new List<Color>(2048);
        public readonly List<int>[] T = { new List<int>(4096), new List<int>(256) };
        /// <summary>当前写入的子网格(0 普通 / 1 暖光)。</summary>
        public int Sub;
        /// <summary>熏黑程度 0..1(废城里半毁的屋子)。</summary>
        public float Soot;
        Matrix4x4 _m = Matrix4x4.identity; readonly Stack<Matrix4x4> _st = new Stack<Matrix4x4>();

        static int _lin = -1;
        public static bool Linear { get { if (_lin < 0) _lin = QualitySettings.activeColorSpace == ColorSpace.Linear ? 1 : 0; return _lin == 1; } }

        public int Count => V.Count;
        /// <summary>当前变换栈下的点 → 网格空间(= 建筑根物体的局部空间), 用来在 Push 过的零件上挂发光片/文字。</summary>
        public Vector3 ToLocal(Vector3 p) { return _m.MultiplyPoint3x4(p); }
        public Quaternion RotLocal() { return _m.rotation; }
        public static float Gp(float t) { return G(t); }
        public void Push(Vector3 p, Quaternion r) { _st.Push(_m); _m = _m * Matrix4x4.TRS(p, r, Vector3.one); }
        public void Push(Vector3 p, Quaternion r, Vector3 s) { _st.Push(_m); _m = _m * Matrix4x4.TRS(p, r, s); }
        public void Pop() { if (_st.Count > 0) _m = _st.Pop(); }

        Color Prep(Color c)
        {
            if (Soot > 0) c = Color.Lerp(c, new Color(.07f, .06f, .06f), Soot * .45f);
            c.a = 1; return Linear ? c.linear : c;
        }
        int Add(Vector3 p, Color preppedCol) { V.Add(_m.MultiplyPoint3x4(p)); C.Add(preppedCol); return V.Count - 1; }

        /// <summary>按"朝外"方向(世界=网格局部空间)决定绕序, 保证背面剔除正确。</summary>
        void TriW(int a, int b, int c, Vector3 outW)
        {
            Vector3 pa = V[a]; Vector3 n = Vector3.Cross(V[b] - pa, V[c] - pa); var t = T[Sub];
            if (Vector3.Dot(n, outW) < 0) { t.Add(a); t.Add(c); t.Add(b); } else { t.Add(a); t.Add(b); t.Add(c); }
        }
        void TriL(int a, int b, int c, Vector3 outLocal) { TriW(a, b, c, _m.MultiplyVector(outLocal)); }

        public void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color col, Vector3 outward)
        {
            var cc = Prep(col); int a = Add(p0, cc), b = Add(p1, cc), c = Add(p2, cc), d = Add(p3, cc);
            TriL(a, b, c, outward); TriL(a, c, d, outward);
        }
        public void Tri(Vector3 p0, Vector3 p1, Vector3 p2, Color col, Vector3 outward)
        {
            var cc = Prep(col); int a = Add(p0, cc), b = Add(p1, cc), c = Add(p2, cc); TriL(a, b, c, outward);
        }

        static readonly Vector3[] Ax = { Vector3.right, Vector3.up, Vector3.forward };
        public void Box(Vector3 c, Vector3 size, Color col) { Box(c, size, col, Quaternion.identity); }
        public void Box(Vector3 c, Vector3 size, Color col, Quaternion r)
        {
            if (size.x <= 0 || size.y <= 0 || size.z <= 0) return;
            Vector3 h = size * .5f; var cc = Prep(col);
            for (int ax = 0; ax < 3; ax++) for (int sg = -1; sg <= 1; sg += 2)
                {
                    int u = (ax + 1) % 3, v = (ax + 2) % 3; Vector3 n = Ax[ax] * sg;
                    int i0 = 0, i1 = 0, i2 = 0, i3 = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        float su = (k == 1 || k == 2) ? 1 : -1, sv = (k >= 2) ? 1 : -1;
                        var q = Vector3.zero; q[ax] = sg * h[ax]; q[u] = su * h[u]; q[v] = sv * h[v];
                        int id = Add(c + r * q, cc); if (k == 0) i0 = id; else if (k == 1) i1 = id; else if (k == 2) i2 = id; else i3 = id;
                    }
                    TriL(i0, i1, i2, r * n); TriL(i0, i2, i3, r * n);
                }
        }
        /// <summary>底面中心 c, 底半宽(bx,bz) 顶半宽(tx,tz) 高 h 的台体; topOff 让顶面偏移(倾斜的墙/土堆)。</summary>
        public void BoxT(Vector3 c, float bx, float bz, float tx, float tz, float h, Color col, Vector3 topOff = default(Vector3))
        {
            Vector3 t = c + Vector3.up * h + topOff;
            Vector3 b0 = c + new Vector3(-bx, 0, -bz), b1 = c + new Vector3(bx, 0, -bz), b2 = c + new Vector3(bx, 0, bz), b3 = c + new Vector3(-bx, 0, bz);
            Vector3 t0 = t + new Vector3(-tx, 0, -tz), t1 = t + new Vector3(tx, 0, -tz), t2 = t + new Vector3(tx, 0, tz), t3 = t + new Vector3(-tx, 0, tz);
            Quad(b0, b1, b2, b3, col, Vector3.down);
            if (tx > .001f || tz > .001f) Quad(t0, t1, t2, t3, col, Vector3.up);
            Quad(b0, b1, t1, t0, col, Vector3.back); Quad(b1, b2, t2, t1, col, Vector3.right);
            Quad(b2, b3, t3, t2, col, Vector3.forward); Quad(b3, b0, t0, t3, col, Vector3.left);
        }
        /// <summary>从 a 到 b 的方梁(宽 w 高 hgt)。</summary>
        public void Beam(Vector3 a, Vector3 b, float w, float hgt, Color col)
        {
            Vector3 d = b - a; float len = d.magnitude; if (len < 1e-4f) return; d /= len;
            var rot = Quaternion.LookRotation(d, Mathf.Abs(d.y) > .98f ? Vector3.forward : Vector3.up);
            Box((a + b) * .5f, new Vector3(w, hgt, len), col, rot);
        }
        /// <summary>折线梁(手臂、飘带、垂脊)。</summary>
        public void Limb(Color col, float w, params Vector3[] pts)
        {
            for (int i = 0; i + 1 < pts.Length; i++) { Beam(pts[i], pts[i + 1], w, w, col); if (i > 0) Box(pts[i], Vector3.one * w * 1.05f, col); }
        }

        /// <summary>竖直 n 棱台(底中心 c, 底半径 r0 顶半径 r1, 高 h); sx/sz 压扁成椭圆。</summary>
        public void Prism(Vector3 c, float r0, float r1, float h, int n, Color col, float rot0 = 0, float sx = 1, float sz = 1, bool caps = true)
        {
            var cc = Prep(col); float step = Mathf.PI * 2 / n;
            for (int i = 0; i < n; i++)
            {
                float a0 = rot0 + i * step, a1 = a0 + step, am = a0 + step * .5f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0) * sx, 0, Mathf.Sin(a0) * sz), d1 = new Vector3(Mathf.Cos(a1) * sx, 0, Mathf.Sin(a1) * sz);
                int i0 = Add(c + d0 * r0, cc), i1 = Add(c + d1 * r0, cc), i2 = Add(c + d1 * r1 + Vector3.up * h, cc), i3 = Add(c + d0 * r1 + Vector3.up * h, cc);
                Vector3 o = new Vector3(Mathf.Cos(am), (r0 - r1) / Mathf.Max(.01f, h) * .5f, Mathf.Sin(am));
                TriL(i0, i1, i2, o); TriL(i0, i2, i3, o);
            }
            if (!caps) return;
            for (int cap = 0; cap < 2; cap++)
            {
                float r = cap == 0 ? r0 : r1; if (r < .001f) continue; Vector3 cen = c + Vector3.up * (cap == 0 ? 0 : h); Vector3 o = cap == 0 ? Vector3.down : Vector3.up;
                int ci = Add(cen, cc);
                for (int i = 0; i < n; i++)
                {
                    float a0 = rot0 + i * step, a1 = a0 + step;
                    int i0 = Add(cen + new Vector3(Mathf.Cos(a0) * sx, 0, Mathf.Sin(a0) * sz) * r, cc), i1 = Add(cen + new Vector3(Mathf.Cos(a1) * sx, 0, Mathf.Sin(a1) * sz) * r, cc);
                    TriL(ci, i0, i1, o);
                }
            }
        }
        /// <summary>竖立的椭圆片(背光/铜镜/匾), 在 XY 平面, 厚度沿 z。</summary>
        public void Disc(Vector3 c, float rx, float ry, float th, Color col, int n = 14)
        {
            Push(c, Quaternion.Euler(-90, 0, 0)); Prism(new Vector3(0, -th * .5f, 0), 1, 1, th, n, col, 0, rx, ry); Pop();
        }
        public void Ellipsoid(Vector3 c, Vector3 r, Color col, int seg = 8, int rings = 5)
        {
            var cc = Prep(col); int top = Add(c + new Vector3(0, r.y, 0), cc); int first = V.Count;
            for (int i = 1; i < rings; i++)
            {
                float th = Mathf.PI * i / rings, y = Mathf.Cos(th), s = Mathf.Sin(th);
                for (int j = 0; j < seg; j++) { float a = j * Mathf.PI * 2 / seg; Add(c + new Vector3(Mathf.Cos(a) * s * r.x, y * r.y, Mathf.Sin(a) * s * r.z), cc); }
            }
            int bot = Add(c - new Vector3(0, r.y, 0), cc); Vector3 cw = _m.MultiplyPoint3x4(c);
            Func<int, int, int> R = (i, j) => first + (i - 1) * seg + ((j % seg) + seg) % seg;
            for (int j = 0; j < seg; j++)
            {
                int a = R(1, j), b = R(1, j + 1); TriW(top, a, b, (V[top] + V[a] + V[b]) / 3 - cw);
                a = R(rings - 1, j); b = R(rings - 1, j + 1); TriW(bot, a, b, (V[bot] + V[a] + V[b]) / 3 - cw);
            }
            for (int i = 1; i < rings - 1; i++) for (int j = 0; j < seg; j++)
                {
                    int a = R(i, j), b = R(i, j + 1), c2 = R(i + 1, j + 1), d = R(i + 1, j);
                    Vector3 o = (V[a] + V[c2]) * .5f - cw; TriW(a, b, c2, o); TriW(a, c2, d, o);
                }
        }

        // ------------------------------------------------------------------ 屋面
        static float G(float t) { t = Mathf.Clamp01(t); return .25f * t + .75f * t * t; }   // 凹曲面: 檐口平缓, 近脊陡
        /// <summary>屋面一块: u∈[u0,u1](沿 x), v∈[-hd,hd](沿 z), 高度 = rise·G(t(u,v)) + 翘角; 上下两层面 + 外沿封边; skip(u,v) 为 true 的格子不画(破洞)。</summary>
        void RoofPatch(float u0, float u1, int nu, float hw, float hd, float rise, Func<float, float, float> tf, Color tile, Color under, float upturn, Func<float, float, bool> skip, float thick)
        {
            int nv = Mathf.Clamp(Mathf.RoundToInt(hd * 2 / 1.0f), 4, 18); if (nv % 2 == 1) nv++;
            nu = Mathf.Max(1, nu); float L = Mathf.Max(.8f, Mathf.Min(hw, hd) * .45f);
            int w = nu + 1; var top = new int[w * (nv + 1)]; var bot = new int[w * (nv + 1)]; var hs = new float[w * (nv + 1)];
            var uu = new float[w]; var vv = new float[nv + 1];
            for (int i = 0; i < w; i++) uu[i] = Mathf.Lerp(u0, u1, i / (float)nu);
            for (int j = 0; j <= nv; j++) vv[j] = Mathf.Lerp(-hd, hd, j / (float)nv);
            Color under2 = Prep(under);
            for (int j = 0; j <= nv; j++) for (int i = 0; i < w; i++)
                {
                    float u = uu[i], v = vv[j]; float t = tf(u, v);
                    float du = hw - Mathf.Abs(u), dv = hd - Mathf.Abs(v);
                    float corner = Mathf.Clamp01(1 - du / L) * Mathf.Clamp01(1 - dv / L); float lift = upturn * corner * corner * (1.2f - .2f * corner);
                    float y = rise * G(t) + lift; hs[j * w + i] = y;
                    float stripe = (Mathf.RoundToInt(u * 2.2f) & 1) == 0 ? 1f : .86f; float k = t > .97f ? .8f : dv < .35f ? 1.12f : 1f;
                    var tc = tile * (stripe * k); tc.a = 1;
                    top[j * w + i] = Add(new Vector3(u, y, v), Prep(tc));
                    bot[j * w + i] = Add(new Vector3(u, y - thick, v), under2);
                }
            Vector3 upW = _m.MultiplyVector(Vector3.up);
            Func<int, int, bool> cellOn = (i, j) => i >= 0 && j >= 0 && i < nu && j < nv && (skip == null || !skip((uu[i] + uu[i + 1]) * .5f, (vv[j] + vv[j + 1]) * .5f));
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++)
                {
                    if (!cellOn(i, j)) continue;
                    int a = j * w + i, b = a + 1, c = a + w + 1, d = a + w;
                    TriW(top[a], top[b], top[c], upW); TriW(top[a], top[c], top[d], upW);
                    TriW(bot[a], bot[b], bot[c], -upW); TriW(bot[a], bot[c], bot[d], -upW);
                }
            // 封边: 只画"外沿"或破洞边
            Color edge = tile * .7f; edge.a = 1;
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++)
                {
                    if (!cellOn(i, j)) continue;
                    if (!cellOn(i, j - 1)) Edge(uu[i], vv[j], uu[i + 1], vv[j], hs[j * w + i], hs[j * w + i + 1], thick, edge, new Vector3(0, 0, -1));
                    if (!cellOn(i, j + 1)) Edge(uu[i], vv[j + 1], uu[i + 1], vv[j + 1], hs[(j + 1) * w + i], hs[(j + 1) * w + i + 1], thick, edge, new Vector3(0, 0, 1));
                    if (!cellOn(i - 1, j)) Edge(uu[i], vv[j], uu[i], vv[j + 1], hs[j * w + i], hs[(j + 1) * w + i], thick, edge, new Vector3(-1, 0, 0));
                    if (!cellOn(i + 1, j)) Edge(uu[i + 1], vv[j], uu[i + 1], vv[j + 1], hs[j * w + i + 1], hs[(j + 1) * w + i + 1], thick, edge, new Vector3(1, 0, 0));
                }
        }
        void Edge(float ua, float va, float ub, float vb, float ya, float yb, float thick, Color col, Vector3 o)
        {
            Quad(new Vector3(ua, ya, va), new Vector3(ub, yb, vb), new Vector3(ub, yb - thick, vb), new Vector3(ua, ya - thick, va), col, o);
        }

        /// <summary>
        /// 屋顶。c = 檐口中心(檐口高度), hw/hd = 含出檐的半宽/半深, rise = 屋脊高出檐口。style: 悬山/庑殿/歇山/攒尖。
        /// holes: (x, z, r) 破洞; ringDepth&gt;0 时只画外圈(重檐的下檐、腰檐)。
        /// </summary>
        public void Roof(Vector3 c, float hw, float hd, float rise, RoofStyle style, Color tile, Color ridge, Color under, float upturn, List<Vector3> holes = null, float ringDepth = 0, Color? gableCol = null, float hipCut = .5f)
        {
            Push(c, Quaternion.identity);
            Func<float, float, bool> skip = null;
            if (holes != null && holes.Count > 0 || ringDepth > 0)
            {
                skip = (u, v) =>
                {
                    if (ringDepth > 0 && Mathf.Min(hw - Mathf.Abs(u), hd - Mathf.Abs(v)) > ringDepth) return true;
                    if (holes != null) foreach (var h in holes) { float dx = u - h.x, dz = v - h.y; if (dx * dx + dz * dz < h.z * h.z) return true; }
                    return false;
                };
            }
            float thick = ringDepth > 0 ? .16f : .24f; int nuAll = Mathf.Clamp(Mathf.RoundToInt(hw * 2 / 1.0f), 4, 30);
            Func<float, float> tz = v => (hd - Mathf.Abs(v)) / hd;
            float ridgeY = rise + .08f; float rw = .3f, rh = .34f;
            switch (style)
            {
                case RoofStyle.Gable:
                    RoofPatch(-hw, hw, nuAll, hw, hd, rise, (u, v) => tz(v), tile, under, 0, skip, thick);
                    if (ringDepth <= 0)
                    {
                        Box(new Vector3(0, ridgeY, 0), new Vector3(hw * 2 + .1f, rh, rw), ridge);
                        for (int s = -1; s <= 1; s += 2) { Box(new Vector3(s * hw, ridgeY + .25f, 0), new Vector3(.3f, .7f, .36f), ridge, Quaternion.Euler(0, 0, s * 12)); }
                    }
                    break;
                case RoofStyle.Hip:
                case RoofStyle.Pyramid:
                    {
                        bool pyr = style == RoofStyle.Pyramid; float run = pyr ? Mathf.Max(hw, hd) : hd;
                        Func<float, float, float> tf = (u, v) => Mathf.Min(tz(v), (hw - Mathf.Abs(u)) / run);
                        if (pyr) tf = (u, v) => Mathf.Min((hd - Mathf.Abs(v)) / hd, (hw - Mathf.Abs(u)) / hw);
                        RoofPatch(-hw, hw, nuAll, hw, hd, rise, tf, tile, under, upturn, skip, thick);
                        if (ringDepth > 0) break;
                        float rl = pyr ? 0 : Mathf.Max(0, hw - hd);
                        if (rl > .05f) Box(new Vector3(0, ridgeY, 0), new Vector3(rl * 2 + .3f, rh, rw), ridge);
                        float L = Mathf.Max(.8f, Mathf.Min(hw, hd) * .45f);
                        for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2)
                            {
                                var pts = new Vector3[6];
                                for (int k = 0; k < 6; k++)
                                {
                                    float t = k / 5f; float u = pyr ? hw * (1 - t) : rl + (hw - rl) * (1 - t); float v = hd * (1 - t);
                                    float du = hw - u, dv = hd - v; float corner = Mathf.Clamp01(1 - du / L) * Mathf.Clamp01(1 - dv / L);
                                    pts[k] = new Vector3(sx * u, rise * G(t) + upturn * corner * corner * (1.2f - .2f * corner) + .1f, sz * v);
                                }
                                Limb(ridge, .24f, pts);
                                Box(pts[0] + new Vector3(sx * .12f, .12f, sz * .12f), new Vector3(.22f, .32f, .22f), ridge);
                            }
                        if (pyr) { Ellipsoid(new Vector3(0, rise + .35f, 0), new Vector3(.35f, .45f, .35f), ridge * 1.3f, 6, 4); }
                    }
                    break;
                case RoofStyle.HipGable:
                    {
                        float ub = hw - hipCut * hd;
                        if (ub < .6f) { Pop(); Roof(c, hw, hd, rise, RoofStyle.Hip, tile, ridge, under, upturn, holes, ringDepth); return; }
                        int ne = Mathf.Clamp(Mathf.RoundToInt((hw - ub) / 1.0f), 2, 6), nm = Mathf.Clamp(Mathf.RoundToInt(ub * 2 / 1.0f), 2, 26);
                        Func<float, float, float> endT = (u, v) => Mathf.Min(tz(v), (hw - Mathf.Abs(u)) / hd);
                        RoofPatch(-hw, -ub, ne, hw, hd, rise, endT, tile, under, upturn, skip, thick);
                        RoofPatch(-ub, ub, nm, hw, hd, rise, (u, v) => tz(v), tile, under, upturn, skip, thick);
                        RoofPatch(ub, hw, ne, hw, hd, rise, endT, tile, under, upturn, skip, thick);
                        if (ringDepth > 0) break;
                        // 山花(两端竖直三角面)
                        Color gc = gableCol ?? new Color(.45f, .16f, .12f); int nv = 8;
                        for (int s = -1; s <= 1; s += 2)
                            for (int j = 0; j < nv; j++)
                            {
                                float va = Mathf.Lerp(-hd * (1 - hipCut), hd * (1 - hipCut), j / (float)nv), vb = Mathf.Lerp(-hd * (1 - hipCut), hd * (1 - hipCut), (j + 1) / (float)nv);
                                float ya0 = rise * G(hipCut), ya1 = rise * G(tz(va)), yb1 = rise * G(tz(vb));
                                Quad(new Vector3(s * ub, ya0 - .05f, va), new Vector3(s * ub, ya0 - .05f, vb), new Vector3(s * ub, yb1, vb), new Vector3(s * ub, ya1, va), gc, new Vector3(s, 0, 0));
                            }
                        Box(new Vector3(0, ridgeY, 0), new Vector3(ub * 2 + .2f, rh, rw), ridge);
                        for (int s = -1; s <= 1; s += 2) Box(new Vector3(s * ub, ridgeY + .28f, 0), new Vector3(.32f, .75f, .38f), ridge, Quaternion.Euler(0, 0, s * 14));
                        float L = Mathf.Max(.8f, Mathf.Min(hw, hd) * .45f);
                        for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2)
                            {
                                var ptsV = new Vector3[4];
                                for (int k = 0; k < 4; k++) { float t = Mathf.Lerp(1, hipCut, k / 3f); ptsV[k] = new Vector3(sx * ub, rise * G(t) + .1f, sz * hd * (1 - t)); }
                                Limb(ridge, .22f, ptsV);
                                var pts = new Vector3[5];
                                for (int k = 0; k < 5; k++)
                                {
                                    float t = hipCut * (1 - k / 4f); float u = hw - t * hd, v = hd - t * hd;
                                    float du = hw - u, dv = hd - v; float corner = Mathf.Clamp01(1 - du / L) * Mathf.Clamp01(1 - dv / L);
                                    pts[k] = new Vector3(sx * u, rise * G(t) + upturn * corner * corner * (1.2f - .2f * corner) + .1f, sz * v);
                                }
                                Limb(ridge, .24f, pts);
                                Box(pts[4] + new Vector3(sx * .12f, .14f, sz * .12f), new Vector3(.22f, .34f, .22f), ridge);
                            }
                    }
                    break;
            }
            Pop();
        }
        /// <summary>屋面在 (u,v) 处的高度(与 Roof 同公式, 用于给破洞搭椽子、给悬山补山墙)。</summary>
        public static float RoofY(float u, float v, float hw, float hd, float rise, RoofStyle style, float hipCut = .5f)
        {
            float tz = (hd - Mathf.Abs(v)) / hd, t;
            switch (style)
            {
                case RoofStyle.Gable: t = tz; break;
                case RoofStyle.Pyramid: t = Mathf.Min(tz, (hw - Mathf.Abs(u)) / hw); break;
                case RoofStyle.HipGable: t = Mathf.Abs(u) <= hw - hipCut * hd ? tz : Mathf.Min(tz, (hw - Mathf.Abs(u)) / hd); break;
                default: t = Mathf.Min(tz, (hw - Mathf.Abs(u)) / hd); break;
            }
            return rise * G(t);
        }

        // ------------------------------------------------------------------ 墙
        public struct Opening
        {
            public float U, W, Y0, Y1; public byte K;   // K: 0 门 1 窗(棂格) 2 亮窗(窗纸发光) 3 破洞 4 拱门(无框) 6 铺面(无棂)
            public Opening(float u, float w, float y0, float y1, byte k) { U = u; W = w; Y0 = y0; Y1 = y1; K = k; }
        }
        public struct WallCols { public Color Wall, Plinth, Beam, Frame; public float PlinthH, BeamH; }

        /// <summary>沿局部 x 从 a0 到 a1 的一段墙(厚度沿 z, 外侧为 -z), 在 openings 处留洞并加门框/窗棂。</summary>
        public void Wall(float a0, float a1, float y0, float y1, float th, List<Opening> ops, WallCols wc, System.Random rnd)
        {
            if (ops != null) ops.Sort((p, q) => p.U.CompareTo(q.U));
            float cur = a0;
            if (ops != null)
                foreach (var o in ops)
                {
                    float l = Mathf.Max(a0, o.U - o.W * .5f), r = Mathf.Min(a1, o.U + o.W * .5f); if (r <= l) continue;
                    if (l > cur) WallSeg(cur, l, y0, y1, y0, y1, th, wc, rnd);
                    if (o.Y0 > y0) WallSeg(l, r, y0, o.Y0, y0, y1, th, wc, rnd);
                    if (o.Y1 < y1) WallSeg(l, r, o.Y1, y1, y0, y1, th, wc, rnd);
                    Frame(o, l, r, th, wc, rnd);
                    cur = Mathf.Max(cur, r);
                }
            if (a1 > cur) WallSeg(cur, a1, y0, y1, y0, y1, th, wc, rnd);
        }
        void WallSeg(float u0, float u1, float ya, float yb, float y0, float y1, float th, WallCols wc, System.Random rnd)
        {
            float k = .94f + (float)rnd.NextDouble() * .1f;
            float p = y0 + wc.PlinthH, bm = y1 - wc.BeamH;
            Band(u0, u1, ya, Mathf.Min(yb, p), th + .04f, wc.Plinth * k);
            Band(u0, u1, Mathf.Max(ya, p), Mathf.Min(yb, bm), th, wc.Wall * k);
            Band(u0, u1, Mathf.Max(ya, bm), yb, th + .03f, wc.Beam * k);
        }
        void Band(float u0, float u1, float ya, float yb, float th, Color c)
        {
            if (yb - ya < .01f || u1 - u0 < .01f) return; c.a = 1;
            Box(new Vector3((u0 + u1) * .5f, (ya + yb) * .5f, 0), new Vector3(u1 - u0, yb - ya, th), c);
        }
        void Frame(Opening o, float l, float r, float th, WallCols wc, System.Random rnd)
        {
            float w = r - l, cx = (l + r) * .5f, hgt = o.Y1 - o.Y0, fd = th + .08f; Color f = wc.Frame;
            switch (o.K)
            {
                case 0:
                    Box(new Vector3(l + .07f, (o.Y0 + o.Y1) * .5f, 0), new Vector3(.14f, hgt, fd), f); Box(new Vector3(r - .07f, (o.Y0 + o.Y1) * .5f, 0), new Vector3(.14f, hgt, fd), f);
                    Box(new Vector3(cx, o.Y1 - .08f, 0), new Vector3(w, .16f, fd), f);
                    Box(new Vector3(cx, o.Y0 + .05f, 0), new Vector3(w, .1f, th + .2f), wc.Plinth * 1.1f);
                    break;
                case 1:
                case 2:
                case 6:
                    {
                        Box(new Vector3(cx, o.Y0 + .05f, 0), new Vector3(w + .1f, .1f, fd + .06f), f); Box(new Vector3(cx, o.Y1 - .05f, 0), new Vector3(w, .1f, fd), f);
                        Box(new Vector3(l + .05f, (o.Y0 + o.Y1) * .5f, 0), new Vector3(.1f, hgt, fd), f); Box(new Vector3(r - .05f, (o.Y0 + o.Y1) * .5f, 0), new Vector3(.1f, hgt, fd), f);
                        if (o.K == 6) break;
                        int nvb = Mathf.Max(1, Mathf.RoundToInt(w / .32f) - 1);
                        for (int i = 1; i <= nvb; i++) Box(new Vector3(l + w * i / (nvb + 1), (o.Y0 + o.Y1) * .5f, 0), new Vector3(.05f, hgt, .06f), f);
                        int nhb = Mathf.Max(1, Mathf.RoundToInt(hgt / .36f) - 1);
                        for (int i = 1; i <= nhb; i++) Box(new Vector3(cx, o.Y0 + hgt * i / (nhb + 1), 0), new Vector3(w, .05f, .06f), f);
                        if (o.K == 2) { int s = Sub; Sub = 1; Box(new Vector3(cx, (o.Y0 + o.Y1) * .5f, th * .22f), new Vector3(w - .12f, hgt - .12f, .03f), new Color(.95f, .72f, .42f)); Sub = s; }
                    }
                    break;
                case 3:
                    {
                        int n = 5 + rnd.Next(5);
                        for (int i = 0; i < n; i++)
                        {
                            bool side = rnd.Next(2) == 0; float x = side ? (rnd.Next(2) == 0 ? l : r) : l + (float)rnd.NextDouble() * w;
                            float y = side ? o.Y0 + (float)rnd.NextDouble() * hgt : (rnd.Next(2) == 0 ? o.Y0 : o.Y1);
                            var sz = new Vector3(.25f + (float)rnd.NextDouble() * .4f, .18f + (float)rnd.NextDouble() * .3f, th * (.6f + (float)rnd.NextDouble() * .5f));
                            Box(new Vector3(x, y, 0), sz, (rnd.Next(2) == 0 ? wc.Wall : wc.Plinth) * .85f, Quaternion.Euler(0, 0, (float)rnd.NextDouble() * 40 - 20));
                        }
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ 生成
        public GameObject Build(string name, Transform parent, Material body, Material warm)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            if (V.Count == 0) return g;
            var m = new Mesh { name = "kit_" + name }; if (V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(V); m.SetColors(C);
            bool has0 = T[0].Count > 0, has1 = T[1].Count > 0;
            if (has0 && has1) { m.subMeshCount = 2; m.SetTriangles(T[0], 0); m.SetTriangles(T[1], 1); }
            else { m.subMeshCount = 1; m.SetTriangles(has0 ? T[0] : T[1], 0); }
            m.RecalculateNormals(); m.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterials = has0 && has1 ? new[] { body, warm } : new[] { has0 ? body : warm };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return g;
        }
        public void Clear() { V.Clear(); C.Clear(); T[0].Clear(); T[1].Clear(); Sub = 0; Soot = 0; _st.Clear(); _m = Matrix4x4.identity; }
    }
}
