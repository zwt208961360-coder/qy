using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;
using static Qingyun.Game.BuildKit;
using P = Qingyun.Core.RescueShipPlan;

namespace Qingyun.Game
{
    /// <summary>
    /// 第五章飞舟「青鸾号」的纯代码建模: Tools/WebLab/ship.js 的逐函数移植(函数名/参数/数值照搬; 改设计先改 JS 再同步这里)。
    /// 流水线见 Docs/BUILD_KIT.md: Core 的部件清单(RescueShipPlan.Build, 船体局部坐标)是唯一的事实来源 —— 逐件读它, 按部件类型调用构件库(BuildKit)建模。
    /// 每个可破坏部件(连同附着在它上面的护舷木、扶栏、帆、望斗)记在同一个部件序号名下(SetPart), 残骸记在 SetPart(ix, true) 名下; 显隐由 RescueShipView 改「已毁部件表」。
    /// 与网页的不同: 网页里整条船转 90°(让木地板顺船长), 这里按船体局部坐标直接建, 由 RescueShipView 摆到迫降姿态;
    /// 四座床弩的弩头(三张弓 + 弩身 + 弩矢)单独成网格(Heads), 跟着操弩手的朝向转; 灵核的光球由 RescueShipView 单独画; 船外的卵石滩、崖壁是 RescueScene 的地形, 这里不建。
    /// </summary>
    public static class RescueShipModel
    {
        // ---------------- 材质表(JS 的 M) ----------------
        static readonly Dictionary<string, MatDef> M = new Dictionary<string, MatDef>
        {
            ["hull"] = new MatDef(4, 0x4a3322), ["wale"] = new MatDef(4, 0x2e1f15), ["paint"] = new MatDef(4, 0x6a1a11), ["woodDark"] = new MatDef(4, 0x42291a), ["wood"] = new MatDef(4, 0x6a1a11),
            ["deck"] = new MatDef(12, 0x7d6143, 3.6f, .26f, 1.2f), ["hold"] = new MatDef(12, 0x5a4430, 3.0f, .3f, 1.2f),
            ["plaster"] = new MatDef(16, 0x7c2a1f, 9, 1.2f), ["tile"] = new MatDef(15, 0x2f3a3f, bump: 1.2f, two: true), ["ridge"] = new MatDef(4, 0x252a2c),
            ["win"] = new MatDef(13, 0x64180f, .9f, 1.5f, two: true, emit: .7f), ["door"] = new MatDef(4, 0x7a1d13),
            ["paintG"] = new MatDef(14, 0x22483e), ["paintB"] = new MatDef(14, 0x1e3357), ["gold"] = new MatDef(6, 0xc79a3a), ["bronze"] = new MatDef(6, 0x5a4424), ["iron"] = new MatDef(6, 0x2a2622),
            ["sail"] = new MatDef(0, 0x8c6f4c, two: true), ["flag"] = new MatDef(0, 0x7a1810, two: true), ["rope"] = new MatDef(0, 0x6b5a40),
            ["glow"] = new MatDef(10, 0xffffff), ["plaque"] = new MatDef(9, 0xffffff),
        };
        static Dictionary<string, Material> _mats; static Dictionary<string, Mesh> _meshes, _head;
        /// <summary>部件 id(Core 的 Structure.Id) → 部件序号(顶点 uv1.x, 已毁部件表的下标; 从 1 起)。</summary>
        public static readonly Dictionary<int, int> PartIx = new Dictionary<int, int>();

        public static Material Mat(string key)
        {
            if (_mats == null) _mats = new Dictionary<string, Material>();
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            var d = M.TryGetValue(key, out var dd) ? dd : new MatDef(0, 0x808080);
            m = SurfMat("ship_" + key, d, true); if (m == null) return null;
            if (key == "glow") m.SetVector("_Base", new Vector4(1.7f, .95f, .4f, 1));
            if (key == "plaque") { m.SetTexture("_MainTex", PlaqueTex("青鸞", 600, 220, 150)); m.SetFloat("_Rough", .45f); m.SetFloat("_Metal", .2f); }
            _mats[key] = m; return m;
        }

        // ---------------- 小工具(船体局部坐标; JS 同名) ----------------
        /// <summary>JS bp(): 盒子局部框架里一点(u 沿盒子 x, v 沿盒子 z) → 船体局部 (x, z)(与 Core BoxCol 同一换算)。</summary>
        static Vector2 Bp(BoxCol b, float u, float v) { float c = Mathf.Cos(b.Yaw), s = Mathf.Sin(b.Yaw); return new Vector2(b.X + u * c + v * s, b.Z - u * s + v * c); }
        static void Slab(string key, BoxCol b, float dy0 = 0, float dy1 = 0, float grow = 0) => Put(key, Box(b.HW * 2 + grow, b.Y1 - b.Y0 - dy0 - dy1, b.HD * 2 + grow), b.X, (b.Y0 + dy0 + b.Y1 - dy1) / 2, b.Z, b.Yaw);
        static void Along(string key, BoxCol b, float u, float y, float w, float h, float shrink = 0) { var a = Bp(b, u, -b.HD + shrink); var e = Bp(b, u, b.HD - shrink); Bar(key, new Vector3(a.x, y, a.y), new Vector3(e.x, y, e.y), w, h); }
        static Vector3 Mp(P.Mount m, float u, float y, float v) { float c = Mathf.Cos(m.Face), s = Mathf.Sin(m.Face); return new Vector3(m.X + u * c + v * s, y, m.Z - u * s + v * c); }
        static int SideOf(Structure s) => s.Name.Contains("左") ? -1 : 1;
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        /// <summary>JS tris(): 一组三角形, 带法线、uv(米)。</summary>
        static Geo Tris(params float[] pos)
        {
            var g = new Geo(); int n = pos.Length / 3;
            for (int i = 0; i < n; i++) { g.V.Add(new Vector3(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2])); g.UV.Add(new Vector2(pos[i * 3], pos[i * 3 + 2])); g.T.Add(i); }
            Normals(g); return g;
        }

        // ================= 各类部件(JS 同名函数) =================
        static void HullPart(Structure s)
        {
            bool end = s.Name.EndsWith("艉") || s.Name.EndsWith("艏");
            foreach (var b in s.Boxes)
            {
                Slab("hull", b);
                if (b.Y1 - b.Y0 < 2) continue;
                if (end)
                {
                    float o = s.Name.EndsWith("艉") ? -1 : 1, zf = b.Z + o * (b.HD + .06f);
                    foreach (float y in new[] { 1.7f, 3.1f }) Put("wale", Box(b.HW * 2 + .2f, .32f, .16f), b.X, y, zf);
                    Put("paint", Box(b.HW * 2, .7f, .08f), b.X, P.DeckY - .45f, zf); Put("gold", Box(b.HW * 2, .06f, .1f), b.X, P.DeckY - .84f, zf);
                    if (o > 0) foreach (int sx in new[] { -1, 1 }) { Put("gold", Cyl(.55f, .55f, .08f, 20), sx * 1.5f, 3.4f, zf + .02f, 0, PI / 2); Put("iron", Cyl(.25f, .25f, .1f, 16), sx * 1.5f, 3.4f, zf + .05f, 0, PI / 2); }
                    else { Put("gold", Torus(1.1f, .08f, 6, 32), 0, 3.0f, zf + .02f); Put("paintB", Cyl(1.05f, 1.05f, .05f, 28), 0, 3.0f, zf, 0, PI / 2); }
                    continue;
                }
                float c = Mathf.Cos(b.Yaw), out0 = Mathf.Sign(c * b.X); if (out0 == 0) out0 = SideOf(s); float u = out0 * (b.HW + .07f);
                foreach (float y in new[] { 1.7f, 2.9f }) Along("wale", b, u, y, .2f, .32f, -.05f);
                Along("paint", b, out0 * (b.HW + .03f), P.DeckY - .42f, .06f, .7f); Along("gold", b, out0 * (b.HW + .05f), P.DeckY - .8f, .06f, .06f);
                int n = Math.Max(1, JsRound(b.HD * 2 / 2)); for (int k = 0; k <= n; k++) { float v = -b.HD + k * b.HD * 2 / n; var p = Bp(b, out0 * (b.HW + .1f), v); Put("wale", Box(.18f, P.DeckY - 1.1f, .18f), p.x, (P.DeckY + 1.1f) / 2 - .1f, p.y, b.Yaw); }
            }
        }
        static void DeckPart(Structure s) { foreach (var b in s.Boxes) Slab("deck", b); }
        static void BulPart(Structure s)
        {
            foreach (var b in s.Boxes)
            {
                Slab("paint", b); float L = b.HD * 2;
                Put("woodDark", Box(b.HW * 2 + .14f, .1f, L + .02f), b.X, b.Y1 + .05f, b.Z, b.Yaw);
                int n = Math.Max(1, JsRound(L / 1.6f));
                for (int k = 0; k <= n; k++) { var p = Bp(b, 0, -b.HD + k * L / n); Put("woodDark", Box(.2f, b.Y1 - b.Y0 + .04f, .2f), p.x, (b.Y0 + b.Y1) / 2, p.y, b.Yaw); }
                for (int k = 0; k < n; k++) { var p = Bp(b, 0, -b.HD + (k + .5f) * L / n); Put("iron", Box(b.HW * 2 + .04f, .3f, .5f), p.x, b.Y1 - .35f, p.y, b.Yaw); }
            }
        }
        static void CastleWall(Structure s)
        {
            var b = s.Boxes[0]; string tail = s.Name.Split('·')[1]; float y0 = b.Y0, y1 = b.Y1, h = y1 - y0;
            Slab("plaster", b); Put("woodDark", Box(b.HW * 2 + .1f, .3f, b.HD * 2 + .1f), b.X, y0 + .15f, b.Z, b.Yaw); Put("paintG", Box(b.HW * 2 + .08f, .34f, b.HD * 2 + .08f), b.X, y1 - .17f, b.Z, b.Yaw);
            foreach (int e in new[] { -1, 1 }) { var p = Bp(b, 0, e * (b.HD - .1f)); Put("wood", Box(.36f, h, .36f), p.x, y0 + h / 2, p.y, b.Yaw); }
            float nx, nz, ax, az, bx, bz, along;
            if (tail == "左" || tail == "右")
            {
                int sd = tail == "左" ? -1 : 1; float o = sd * Mathf.Sign(Mathf.Cos(b.Yaw)); if (o == 0) o = sd;
                nx = Mathf.Cos(b.Yaw) * o; nz = -Mathf.Sin(b.Yaw) * o; var A = Bp(b, o * b.HW, -b.HD); var B = Bp(b, o * b.HW, b.HD); ax = A.x; az = A.y; bx = B.x; bz = B.y; along = b.HD;
            }
            else { float o = tail == "后" ? -1 : 1; nx = 0; nz = o; ax = b.X - b.HW; bx = b.X + b.HW; az = bz = b.Z + o * b.HD; along = b.HW; }
            if (nz * (bx - ax) - nx * (bz - az) < 0) { float t = ax; ax = bx; bx = t; t = az; az = bz; bz = t; }
            Put("tile", Eave(ax, az, bx, bz, nx, nz, y1 - .45f, .9f, .55f, false, false, 0));
            float ry = Mathf.Atan2(nx, nz); float mx = (ax + bx) / 2, mz = (az + bz) / 2;
            if (tail == "前")
            {
                float dx = -2.1f, w = 1.6f, dh = 2.4f, z = mz + nz * .04f;
                Put("door", Box(w, dh, .1f), dx, y0 + dh / 2, z); Put("woodDark", Box(w + .3f, .2f, .16f), dx, y0 + dh + .1f, z); foreach (int e in new[] { -1, 1 }) Put("woodDark", Box(.16f, dh, .16f), dx + e * (w / 2 + .08f), y0 + dh / 2, z);
                for (int r = 0; r < 4; r++) foreach (float e in new[] { -.4f, .4f }) Put("gold", Ball(.05f, 6, 4), dx + e, y0 + .5f + r * .5f, z + .06f);
                Put("plaque", Plane(1.8f, .66f), 0, y1 - .95f, z + .06f); Put("gold", Box(1.95f, .78f, .06f), 0, y1 - .95f, z + .02f);
            }
            else
            {
                const int n = 2; float ww = Mathf.Min(2.4f, along * 2 / 3.2f);
                for (int k = 0; k < n; k++)
                {
                    float t = (k + .5f) / n, x = ax + (bx - ax) * t + nx * .03f, z = az + (bz - az) * t + nz * .03f; Put("win", Panel(ww, 1.5f), x, y0 + 1.05f, z, ry);
                    Put("woodDark", Box(ww + .2f, .12f, .14f), x, y0 + 1.0f, z, ry); Put("woodDark", Box(ww + .2f, .12f, .14f), x, y0 + 2.6f, z, ry);
                }
            }
        }
        static void RoofPart(Structure s) { foreach (var b in s.Boxes) { Slab("deck", b); for (float u = -b.HW + .5f; u <= b.HW - .3f; u += 1.2f) { var p = Bp(b, u, 0); Put("woodDark", Box(.22f, .3f, b.HD * 2), p.x, b.Y0 - .15f, p.y, b.Yaw); } } }
        static void RailPart(Structure s)
        {
            foreach (var b in s.Boxes)
            {
                bool lz = b.HD >= b.HW; float L = (lz ? b.HD : b.HW) * 2, y0 = b.Y0;
                Put("wood", lz ? Box(.12f, .1f, L) : Box(L, .1f, .12f), b.X, y0 + .95f, b.Z); Put("wood", lz ? Box(.08f, .08f, L) : Box(L, .08f, .08f), b.X, y0 + .55f, b.Z); Put("woodDark", lz ? Box(.14f, .12f, L) : Box(L, .12f, .14f), b.X, y0 + .06f, b.Z);
                int n = Math.Max(1, JsRound(L / 1.2f)); for (int k = 0; k <= n; k++) { float t = -L / 2 + k * L / n; Put("wood", Box(.14f, 1.1f, .14f), b.X + (lz ? 0 : t), y0 + .55f, b.Z + (lz ? t : 0)); }
            }
        }
        static void StairPart(Structure s, bool gang)
        {
            var steps = gang ? s.Boxes.GetRange(1, s.Boxes.Count - 1) : s.Boxes;
            foreach (var b in steps) { bool lz = b.HD < b.HW; Put("woodDark", lz ? Box(b.HW * 2 + .1f, .08f, b.HD * 2 + .06f) : Box(b.HW * 2 + .06f, .08f, b.HD * 2 + .1f), b.X, b.Y1 - .04f, b.Z); }
            var a = steps[0]; var z = steps[steps.Count - 1];
            if (!gang)
            {
                foreach (int e in new[] { -1, 1 }) { float zz = a.Z + e * (a.HD - .05f); Bar("woodDark", V(a.X - .2f, a.Y0 - .1f, zz), V(z.X + .1f, z.Y1 - .1f, zz), .1f, .3f); }
                float zr = a.Z + (a.HD + .02f); Bar("wood", V(a.X, a.Y1 + 1, zr), V(z.X, z.Y1 + 1, zr), .07f, .07f);
                for (int k = 0; k < steps.Count; k += 4) { var b = steps[k]; Put("wood", Box(.07f, 1, .07f), b.X, b.Y1 + .5f, zr); }
                return;
            }
            var t = s.Boxes[0];
            Put("deck", Box(t.HW * 2, .12f, t.HD * 2), t.X, t.Y1 - .06f, t.Z);
            foreach (var d in new[] { V(-1, 0, -1), V(1, 0, -1), V(-1, 0, 1), V(1, 0, 1) }) Put("woodDark", Box(.22f, t.Y1 - P.GroundY, .22f), t.X + d.x * (t.HW - .12f), (t.Y1 + P.GroundY) / 2, t.Z + d.z * (t.HD - .12f));
            foreach (int e in new[] { -1, 1 })
            {
                float xx = a.X + e * (a.HW - .05f); Bar("woodDark", V(xx, a.Y1 - .1f, a.Z - a.HD), V(xx, z.Y1 - .1f, z.Z + z.HD), .1f, .28f);
                Bar("rope", V(xx, a.Y1 + .95f, a.Z - a.HD), V(xx, z.Y1 + .95f, z.Z + z.HD), .04f, .04f);
            }
            for (int k = 3; k < steps.Count; k += 4) { var b = steps[k]; foreach (int e in new[] { -1, 1 }) { Put("woodDark", Box(.16f, b.Y1 - P.GroundY, .16f), b.X + e * (b.HW - .08f), (b.Y1 + P.GroundY) / 2, b.Z); Put("wood", Box(.06f, .95f, .06f), b.X + e * (b.HW - .05f), b.Y1 + .47f, b.Z); } }
        }
        static void MastPart(Structure s, float mtop)
        {
            var b = s.Boxes[0]; float x = b.X, z = b.Z, y0 = b.Y0, top = b.Y1, h = top - y0;
            Put("hull", Cyl(.24f, .36f, h, 14), x, y0 + h / 2, z);
            for (float y = P.DeckY + 1; y < top - 1; y += 2.6f) Put("iron", Cyl(.38f, .38f, .12f, 14), x, y, z);
            float ny = top - 3.2f;
            Put("woodDark", Cyl(.95f, .8f, 1.0f, 16), x, ny, z); Put("wood", Cyl(1.0f, 1.0f, .1f, 16), x, ny + .5f, z); Put("woodDark", Box(2.2f, .18f, .3f), x, ny - .55f, z); Put("woodDark", Box(.3f, .18f, 2.2f), x, ny - .55f, z);
            bool main = mtop > 22; float sw = main ? 9.5f : 7.2f, s0 = P.DeckY + (main ? 3.2f : 2.6f), s1 = ny - 1.2f, sh = s1 - s0;
            Put("sail", Panel(sw, sh), x, s0, z + .45f);
            int nb = JsRound(sh / 1.4f); for (int k = 0; k <= nb; k++) Put("woodDark", Box(sw + .3f, .1f, .1f), x, s0 + k * sh / nb, z + .52f);
            foreach (int e in new[] { -1, 1 }) Bar("rope", V(x + e * sw / 2, s0, z + .5f), V(x, P.DeckY + .1f, z - 6), .04f, .04f);
            Bar("rope", V(x, top, z), V(x, P.DeckY + 1, z + (main ? 9 : 7)), .04f, .04f); Bar("rope", V(x, top, z), V(x, P.DeckY + 1, z - (main ? 8 : 5)), .04f, .04f);
            Put("flag", Tris(0, 0, 0, 0, -.9f, 0, 0, -.45f, -2.6f), x, top + .2f, z); Put("gold", Ball(.16f, 8, 6), x, top + .3f, z);
            Put("iron", Box(.5f, .05f, .05f), x + .45f, P.DeckY + 3.0f, z); Put("glow", Box(.3f, .42f, .3f), x + .65f, P.DeckY + 2.72f, z); Put("woodDark", Box(.34f, .05f, .34f), x + .65f, P.DeckY + 2.96f, z);
        }
        /// <summary>床弩: 弩台 + 木架(随部件)。弩头(三弓 / 弦 / 弩身 / 弩矢)在 BuildHead 里单独建, RescueShipView 让它跟着操弩手转。</summary>
        static void Ballista(Structure s, P.Mount m)
        {
            var pl = s.Boxes[0]; Slab("deck", pl); Put("woodDark", Box(pl.HW * 2 + .08f, .12f, pl.HD * 2 + .08f), pl.X, pl.Y1 - .06f, pl.Z, pl.Yaw);
            float y = m.Floor + P.PlatH, r = m.Face;
            Action<string, Geo, float, float, float> at = (key, g, u, yy, v) => { var p = Mp(m, u, yy, v); Put(key, g, p.x, p.y, p.z, r); };
            at("woodDark", Box(1.6f, .2f, 1.8f), 0, y + .55f, 1.25f); foreach (var d in new[] { new Vector2(-.7f, .45f), new Vector2(.7f, .45f), new Vector2(-.7f, 2.0f), new Vector2(.7f, 2.0f) }) at("woodDark", Box(.18f, .5f, .18f), d.x, y + .25f, d.y);
        }
        /// <summary>弩头(原点 = 弩架顶面中心, 朝 +z): 弩身 + 绞盘 + 三张弓 + 弦 + 弩矢(JS ballista() 的上半截, 坐标相对座位前 1.25 米)。</summary>
        static void BuildHead()
        {
            const float o = -1.25f, y = -.55f;      // JS 里弩架中心在座位前 1.25、台面上 .55
            Put("woodDark", Box(.3f, .26f, 2.6f), 0, y + .8f, 1.1f + o); Put("iron", Cyl(.24f, .24f, .5f, 12), 0, y + .78f, -.1f + o, 0, 0, PI / 2);
            foreach (var q in new[] { new Vector2(1.9f, 1.6f), new Vector2(1.55f, 1.35f), new Vector2(1.2f, 1.1f) }) { float vv = q.x + o, span = q.y; Bar("woodDark", V(-span, y + .95f, vv - .5f), V(0, y + .92f, vv), .12f, .12f); Bar("woodDark", V(0, y + .92f, vv), V(span, y + .95f, vv - .5f), .12f, .12f); }
            Bar("iron", V(-1.6f, y + .96f, 1.4f + o), V(0, y + .96f, .2f + o), .025f, .025f); Bar("iron", V(0, y + .96f, .2f + o), V(1.6f, y + .96f, 1.4f + o), .025f, .025f);
            Bar("woodDark", V(0, y + 1.02f, .2f + o), V(0, y + 1.02f, 2.7f + o), .07f, .07f); Bar("iron", V(0, y + 1.02f, 2.7f + o), V(0, y + 1.02f, 3.05f + o), .12f, .12f);
        }
        static void ChamberPart(Structure s) { foreach (var b in s.Boxes) { Slab("woodDark", b); foreach (float y in new[] { b.Y0 + .6f, b.Y1 - .5f }) Put("bronze", Box(b.HW * 2 + .04f, .14f, b.HD * 2 + .04f), b.X, y, b.Z, b.Yaw); } }
        static void DoorPart(Structure s)
        {
            var b = s.Boxes[0]; Slab("door", b);
            float o = Mathf.Sign(Mathf.Cos(b.Yaw) * b.X); if (o == 0) o = -1; const int n = 3;
            for (int r = 0; r < 4; r++) for (int k = 0; k < n; k++) { var p = Bp(b, o * (b.HW + .02f), -b.HD + (k + .5f) * b.HD * 2 / n); Put("iron", Ball(.05f, 6, 4), p.x, b.Y0 + .4f + r * (b.Y1 - b.Y0 - .8f) / 3, p.y); }
            foreach (float y in new[] { b.Y0 + .5f, b.Y1 - .5f }) { var p = Bp(b, o * (b.HW + .01f), 0); Put("iron", Box(b.HW * 2 + .04f, .12f, b.HD * 2), p.x, y, p.y, b.Yaw); }
        }
        static void KeelPart(Structure s) { foreach (var b in s.Boxes) Slab("hold", b, b.Y1 - b.Y0 - .3f); }

        // ---------------- 残骸(JS ruin(); rnd 的取用顺序照搬) ----------------
        static void Sticks(int n, float cx, float cz, float rx, float rz, float yb, string key, float len)
        {
            for (int i = 0; i < n; i++)
            {
                float l = len * (.5f + Rnd() * .7f), a = Rnd() * 3.1f, px = cx + (Rnd() - .5f) * rx, pz = cz + (Rnd() - .5f) * rz, h = Rnd() * .5f, ca = Mathf.Cos(a) * l / 2, sa = Mathf.Sin(a) * l / 2;
                float w = .1f + Rnd() * .1f, hh = .06f + Rnd() * .08f; Bar(key, V(px - ca, yb + .08f + h * .2f, pz - sa), V(px + ca, yb + .1f + h, pz + sa), w, hh);
            }
        }
        static void Flats(int n, float cx, float cz, float rx, float rz, float yb, string key, float a, float b)
        {
            for (int i = 0; i < n; i++) { float w = a * (.6f + Rnd() * .8f), d = b * (.6f + Rnd() * .8f), x = cx + (Rnd() - .5f) * rx, y = yb + .03f + Rnd() * .2f, z = cz + (Rnd() - .5f) * rz, ry = Rnd() * 3.1f, rx2 = (Rnd() - .5f) * .5f, rz2 = (Rnd() - .5f) * .5f; Put(key, Box(w, .05f, d), x, y, z, ry, rx2, rz2); }
        }
        static void Stubs(BoxCol b, string key, float hmin, float hmax)
        {
            int n = Math.Max(2, JsRound(b.HD * 2 / .7f));
            for (int k = 0; k < n; k++) { float v = -b.HD + (k + .5f) * b.HD * 2 / n; var p = Bp(b, 0, v); float hh = hmin + Rnd() * (hmax - hmin); Put(key, Box(b.HW * 2, hh, b.HD * 2 / n + .02f), p.x, b.Y0 + hh / 2, p.y, b.Yaw); }
        }
        static void Ruin(Structure s, string type)
        {
            Reseed(2000 + s.Id); var b0 = s.Boxes[0];
            if (type == "hull")
            {
                foreach (var b in s.Boxes)
                {
                    if (b.Y1 - b.Y0 < 2) continue; Stubs(b, "hull", 1.2f, 2.4f); float o = Mathf.Sign(Mathf.Cos(b.Yaw) * b.X); if (o == 0) o = 1; var op = Bp(b, o * 2.2f, 0); var ip = Bp(b, -o * 1.6f, 0);
                    Sticks(JsRound(b.HD * 1.6f), op.x, op.y, 2.6f, b.HD * 1.6f, P.GroundY, "hull", 1.8f); Sticks(JsRound(b.HD), ip.x, ip.y, 1.4f, b.HD * 1.4f, P.HoldY, "wale", 1.4f);
                }
                if (s.Name.EndsWith("艉") || s.Name.EndsWith("艏")) { float o = s.Name.EndsWith("艉") ? -1 : 1; Stubs(new BoxCol(b0.X, b0.Z, b0.HD, b0.HW, PI / 2, b0.Y0, b0.Y1), "hull", 1.2f, 2.2f); Sticks(10, b0.X, b0.Z + o * 2.4f, b0.HW * 1.6f, 2.6f, P.GroundY, "hull", 1.8f); }
            }
            else if (type == "deck")
            {
                var b = b0; Flats(12, b.X, b.Z, b.HW * 1.6f, b.HD * 1.6f, P.HoldY, "deck", .3f, 2.2f); Sticks(6, b.X, b.Z, b.HW * 1.4f, b.HD * 1.4f, P.HoldY, "woodDark", 2.6f);
                for (int k = 0; k < 5; k++) { float v = -b.HD + Rnd() * b.HD * 2, x = b.X + (Rnd() - .5f) * b.HW * 1.6f; float x2 = x + (Rnd() - .5f) * .6f, y2 = P.DeckY - 1.2f - Rnd(), z2 = b.Z + v + (Rnd() - .5f) * .8f; Bar("deck", V(x, P.DeckY - .15f, b.Z + v), V(x2, y2, z2), .3f, .06f); }
            }
            else if (type == "bul") { foreach (var b in s.Boxes) { Stubs(b, "paint", .15f, .45f); Sticks(JsRound(b.HD * 1.5f), b.X, b.Z, 1.4f, b.HD * 1.6f, P.DeckY, "paint", 1.2f); } }
            else if (type == "cwall")
            {
                float rx = Mathf.Max(2, b0.HW * 2), rz = Mathf.Max(2, b0.HD * 2);
                Stubs(b0, "plaster", .4f, 1.3f); Sticks(8, b0.X, b0.Z, rx, rz, P.DeckY, "wood", 2); Flats(8, b0.X, b0.Z, rx, rz, P.DeckY, "plaster", .6f, .5f); Flats(10, b0.X, b0.Z, rx, rz, P.DeckY, "tile", .24f, .3f);
            }
            else if (type == "roof") { Flats(14, b0.X, b0.Z, b0.HW * 1.6f, b0.HD * 1.6f, P.DeckY, "deck", .3f, 2.2f); Sticks(6, b0.X, b0.Z, b0.HW * 1.4f, b0.HD * 1.4f, P.DeckY, "woodDark", 2.6f); }
            else if (type == "rail") Sticks(6, b0.X, b0.Z, Mathf.Max(1, b0.HW * 2), Mathf.Max(1, b0.HD * 2), b0.Y0, "wood", 1.2f);
            else if (type == "mast")
            {
                float x = b0.X, z = b0.Z; Put("hull", Cyl(.32f, .36f, 1.4f, 14), x, P.DeckY + .7f, z); Put("woodDark", Cyl(.08f, .3f, .4f, 7), x, P.DeckY + 1.6f, z);
                float a = .5f + Rnd() * .6f; const float L = 13; Put("hull", Cyl(.24f, .32f, L, 12), x + Mathf.Sin(a) * L / 2, P.DeckY + .45f, z + Mathf.Cos(a) * L / 2 * .3f - 2, 0, 0, PI / 2 - .05f);
                Flats(6, x + 2, z - 1, 6, 4, P.DeckY, "sail", 2.2f, 1.6f); Sticks(5, x + 2, z - 1, 6, 4, P.DeckY, "woodDark", 3);
            }
            else if (type == "bal") { Sticks(10, b0.X, b0.Z, 2.4f, 2.4f, b0.Y0, "woodDark", 1.6f); Flats(3, b0.X, b0.Z, 1.6f, 1.6f, b0.Y0, "iron", .3f, .2f); }
            else if (type == "door") Flats(6, b0.X + (b0.X < 0 ? 1.2f : -1.2f), b0.Z, 1.6f, 1.6f, P.HoldY, "door", .5f, 1.2f);
            else Sticks(10, b0.X, b0.Z, Mathf.Max(2, b0.HW * 2), Mathf.Max(2, b0.HD * 2), P.HoldY, "woodDark", 2.2f);
        }

        /// <summary>挂灯(船体局部; JS LAMPS)。</summary>
        public static readonly Vector3[] Lamps = { V(-2.4f, P.DeckY + 2.0f, 21.8f), V(2.4f, P.DeckY + 2.0f, 21.8f), V(-4.9f, P.DeckY + 2.4f, P.CastleZ + .9f), V(4.9f, P.DeckY + 2.4f, P.CastleZ + .9f), V(-4.0f, P.CastleY - 1.2f, P.StZ[0] - .6f), V(4.0f, P.CastleY - 1.2f, P.StZ[0] - .6f) };

        // ================= 搭船: 逐件读部件清单(JS 主循环) =================
        static void BuildParts(List<Structure> list)
        {
            Begin(7); PartIx.Clear(); int next = 1;
            Func<string, P.Mount> mount = n => { foreach (var m in P.Mounts) if (m.Name == n) return m; return P.Mounts[0]; };
            Func<string, float> mastTop = n => { foreach (var m in P.Masts) if (m.Name == n) return m.Top; return 20; };
            foreach (var s in list)
            {
                string n = s.Name; int ix = 0; if (!s.Indestructible) { ix = next++; PartIx[s.Id] = ix; }
                SetPart(ix);
                if (n == "龙骨") KeelPart(s);
                else if (n.StartsWith("船壳")) { HullPart(s); SetPart(ix, true); Ruin(s, "hull"); }
                else if (n.StartsWith("甲板")) { DeckPart(s); SetPart(ix, true); Ruin(s, "deck"); }
                else if (n.StartsWith("舷墙")) { BulPart(s); SetPart(ix, true); Ruin(s, "bul"); }
                else if (n.StartsWith("艉楼墙")) { CastleWall(s); SetPart(ix, true); Ruin(s, "cwall"); }
                else if (n.StartsWith("艉楼顶")) { RoofPart(s); SetPart(ix, true); Ruin(s, "roof"); }
                else if (n.StartsWith("艉楼栏")) { RailPart(s); SetPart(ix, true); Ruin(s, "rail"); }
                else if (n == "艉楼梯") StairPart(s, false);
                else if (n == "跳板") StairPart(s, true);
                else if (n.StartsWith("桅")) { MastPart(s, mastTop(n)); SetPart(ix, true); Ruin(s, "mast"); }
                else if (n.StartsWith("床弩")) { Ballista(s, mount(n)); SetPart(ix, true); Ruin(s, "bal"); }
                else if (n == "灵核舱") { ChamberPart(s); SetPart(ix, true); Ruin(s, "chamber"); }
                else if (n.StartsWith("舱门")) { DoorPart(s); SetPart(ix, true); Ruin(s, "door"); }
            }
            SetPart(0);
            for (float z = P.StZ[0] + 1; z < P.StZ[P.StZ.Length - 1] - .5f; z += 2.0f) { float hb = P.HalfBeam(z); Put("woodDark", Box(hb * 2 - P.HullT * 2 - .1f, .36f, .26f), 0, P.DeckY - P.DeckT - .18f, z); }
            { var c = P.CorePos; Put("bronze", Cyl(.9f, 1.1f, .35f, 20), c.X, c.Y + .17f, c.Z); Put("bronze", Cyl(.35f, .6f, .9f, 16), c.X, c.Y + .8f, c.Z); Put("bronze", Cyl(.8f, .4f, .3f, 20), c.X, c.Y + 1.35f, c.Z); }      // 灵核莲台(光球与转环由 RescueShipView 画)
            foreach (var l in Lamps) { Put("woodDark", Box(.06f, .5f, .06f), l.x, l.y + .45f, l.z); Put("glow", Cyl(.2f, .22f, .44f, 10), l.x, l.y, l.z); Put("paint", Cyl(.24f, .24f, .06f, 10), l.x, l.y + .24f, l.z); Put("paint", Cyl(.24f, .24f, .06f, 10), l.x, l.y - .24f, l.z); }
            foreach (int sd in new[] { -1, 1 }) foreach (var q in new[] { new Vector2(4.5f, 6), new Vector2(12, 4.5f) })
            {
                float z0 = q.x, len = q.y, hb = 5.6f, rx = sd * (hb + .1f);
                for (int k = 0; k < 5; k++) { float t = k / 4f; Bar("woodDark", V(rx, P.DeckY - 1.2f, z0), V(rx + sd * (2.4f + 1.2f * t), P.DeckY - 2.6f - 1.4f * t, z0 + len * t), .1f, .1f); }
                Put("sail", Tris(rx, P.DeckY - 1.2f, z0, rx + sd * 2.4f, P.DeckY - 2.6f, z0, rx + sd * 3.6f, P.DeckY - 4.0f, z0 + len, rx, P.DeckY - 1.2f, z0, rx + sd * 3.6f, P.DeckY - 4.0f, z0 + len, rx + sd * .2f, P.DeckY - 1.6f, z0 + len * .8f));
            }
        }

        static void EnsureMeshes()
        {
            bool ok = _meshes != null && _head != null; if (ok) { foreach (var kv in _meshes) if (kv.Value == null) { ok = false; break; } foreach (var kv in _head) if (kv.Value == null) { ok = false; break; } }
            if (ok) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            BuildParts(P.Build()); _meshes = End("ship_", out int nv, true);
            Begin(7); BuildHead(); _head = End("shiphead_", out int nh, true);
            Debug.Log("[RescueShipModel] materials=" + _meshes.Count + " parts=" + PartIx.Count + " verts=" + nv + " head verts=" + nh + " in " + sw.ElapsedMilliseconds + "ms");
        }

        static void Attach(Transform parent, Dictionary<string, Mesh> meshes)
        {
            foreach (var kv in meshes)
            {
                var go = new GameObject(kv.Key); go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = kv.Value; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Mat(kv.Key);
                bool glow = kv.Key == "glow"; mr.shadowCastingMode = glow ? ShadowCastingMode.Off : ShadowCastingMode.On; mr.receiveShadows = !glow;
                mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        /// <summary>
        /// 建整条船, 挂在 parent 下: 返回的节点是船体局部坐标系(Unity 空间 = (x, y, -z), 船首朝 -z; RescueShipView 再转 180° 摆到迫降姿态)。
        /// heads: 四座床弩的弩头节点(按 RescueShipPlan.Mounts 顺序; 局部原点 = 弩架顶面中心)。着色器缺失返回 null。
        /// </summary>
        public static Transform Build(Transform parent, out Transform[] heads)
        {
            heads = null;
            if (Shader.Find("Qingyun/Surf") == null) { Debug.LogWarning("[RescueShipModel] Qingyun/Surf 着色器缺失"); return null; }
            EnsureMeshes();
            var g0 = new GameObject("shipModel"); g0.transform.SetParent(parent, false);
            Attach(g0.transform, _meshes);
            heads = new Transform[P.Mounts.Length];
            for (int i = 0; i < P.Mounts.Length; i++)
            {
                var m = P.Mounts[i]; var c = Mp(m, 0, m.Floor + P.PlatH + .55f, 1.25f);
                var h = new GameObject("head_" + m.Name); h.transform.SetParent(g0.transform, false); h.transform.localPosition = new Vector3(c.x, c.y, -c.z);
                h.transform.localRotation = Quaternion.Euler(0, -m.Face * Mathf.Rad2Deg, 0);
                Attach(h.transform, _head); heads[i] = h.transform;
            }
            return g0.transform;
        }
    }
}
