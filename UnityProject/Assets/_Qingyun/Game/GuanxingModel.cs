using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;
using static Qingyun.Game.BuildKit;
using P = Qingyun.Core.GuanxingPlan;

namespace Qingyun.Game
{
    /// <summary>
    /// 观星楼(正道第六章, 场景 guanxing_tower)的纯代码建模: Tools/WebLab/guanxing.js 的逐函数移植(函数名/参数/数值照搬; 改设计先改 JS 再同步这里)。
    /// 流水线见 Docs/BUILD_KIT.md: Core 的部件清单(GuanxingPlan.Build)是唯一的事实来源 —— 这里逐件读它, 按部件类型调用构件库(BuildKit)建模, 不另写一份几何。
    /// 每个可破坏部件的几何连同附着在它上面的东西(墙头的腰檐斗拱檐柱、墙帽垛口、柱础替木)都记在同一个部件序号名下(SetPart), 残骸记在 SetPart(ix, true) 名下;
    /// 合并后每个材质一个 Mesh, 显隐由 GuanxingParts 改「已毁部件表」完成(BuildKit.PartTable)。营造依据写在 guanxing.js 文件头。
    /// 网页里有、这里没有的: 远处的坊市剪影(这里是 CityScene.BuildBackdrop)、等身人(这里是 MortalCrowd)、浑天仪内层三道转环(GuanxingView 单独画并驱动)。
    /// </summary>
    public static class GuanxingModel
    {
        static readonly float tx = P.TC.X, tz = P.TC.Z;
        const float TH = P.TH, SH = P.SH, WT = P.WallT, AH = P.AH;

        // ---------------- 材质表(JS 的 M) ----------------
        static readonly Dictionary<string, MatDef> M = new Dictionary<string, MatDef>
        {
            ["brick"] = new MatDef(2, 0x6f6c68, .48f, .13f, 1.6f), ["plinth"] = new MatDef(2, 0x8a857c, 1.3f, .45f, 2), ["plaster"] = new MatDef(16, 0x7c2a1f),
            ["paving"] = new MatDef(2, 0x77736c, .62f, .62f, 1.4f), ["pave2"] = new MatDef(2, 0x807b73, 1.6f, .8f, 1.6f), ["earth"] = new MatDef(0, 0x3f3a35), ["deck"] = new MatDef(2, 0x8d887f, .8f, .8f, 1.4f),
            ["stone"] = new MatDef(0, 0xb9b4aa), ["tile"] = new MatDef(15, 0xa8842c, bump: 1.2f, two: true), ["ridge"] = new MatDef(4, 0x8a631c),
            ["wood"] = new MatDef(4, 0x6a1a11), ["woodDark"] = new MatDef(4, 0x42291a), ["floor"] = new MatDef(12, 0x70502f, 3.6f, .3f, 1.2f), ["door"] = new MatDef(4, 0x7a1d13),
            ["paintG"] = new MatDef(14, 0x22483e), ["paintB"] = new MatDef(14, 0x1e3357), ["gold"] = new MatDef(6, 0xc79a3a), ["bronze"] = new MatDef(6, 0x5a4424), ["iron"] = new MatDef(6, 0x2a2622),
            ["win"] = new MatDef(13, 0x64180f, 1.25f, 4.3f, two: true, emit: .6f), ["glow"] = new MatDef(10, 0xffffff), ["plaque1"] = new MatDef(9, 0xffffff), ["plaque2"] = new MatDef(9, 0xffffff),
        };
        static Dictionary<string, Material> _mats; static Dictionary<string, Mesh> _meshes; static Mesh[] _rings;
        /// <summary>部件 id(Core 的 Structure.Id) → 部件序号(顶点 uv1.x, 已毁部件表的下标; 从 1 起)。</summary>
        public static readonly Dictionary<int, int> PartIx = new Dictionary<int, int>();

        public static Material Mat(string key)
        {
            if (_mats == null) _mats = new Dictionary<string, Material>();
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            var d = M.TryGetValue(key, out var dd) ? dd : new MatDef(0, 0x808080);
            m = SurfMat("guanxing_" + key, d, true); if (m == null) return null;
            if (key == "glow") m.SetVector("_Base", new Vector4(1.7f, .95f, .4f, 1));
            if (key == "plaque1" || key == "plaque2") { m.SetTexture("_MainTex", PlaqueTex(key == "plaque1" ? "觀星門" : "觀星樓", 600, 220, 150)); m.SetFloat("_Rough", .45f); m.SetFloat("_Metal", .2f); }
            _mats[key] = m; return m;
        }

        // ---------------- 小工具 ----------------
        static float Min0(Structure s) { float y = 1e9f; foreach (var b in s.Boxes) y = Mathf.Min(y, b.Y0); return y; }
        struct WI { public bool ns; public float sg, a, b, len, mid, nx, nz; public int st; }
        /// <summary>JS wallInfo(): 贴在楼身四面的部件在哪一面、沿墙区间、第几层、朝外法线。</summary>
        static WI WallInfo(Structure s)
        {
            var b = s.Boxes[0]; bool ns = b.HW > b.HD; float sg = ns ? Mathf.Sign(b.Z - tz) : Mathf.Sign(b.X - tx), c = ns ? b.X - tx : b.Z - tz, h = ns ? b.HW : b.HD;
            return new WI { ns = ns, sg = sg, a = c - h, b = c + h, len = h * 2, mid = c, st = (int)Math.Floor(Min0(s) / SH + .01), nx = ns ? 0 : sg, nz = ns ? sg : 0 };
        }
        /// <summary>JS Wp(): 墙上一点(返回 x, z): 沿墙坐标 u, 距墙中线向外 off 米。</summary>
        static Vector2 Wp(WI I, float u, float off) { float o = TH - WT / 2 + off; return I.ns ? new Vector2(tx + u, tz + I.sg * o) : new Vector2(tx + I.sg * o, tz + u); }
        /// <summary>JS wb(): 沿墙摆一个盒子。</summary>
        static void Wb(WI I, string key, float lu, float hh, float lv, float u, float y, float off) { var p = Wp(I, u, off); Put(key, I.ns ? Box(lu, hh, lv) : Box(lv, hh, lu), p.x, y, p.y); }

        // ================= 各类部件(JS 同名函数) =================
        static void CourtWall(Structure s)
        {
            var b = s.Boxes[0]; bool ax = b.HW > b.HD; float x = b.X, z = b.Z, y0 = b.Y0, y1 = b.Y1, len = (ax ? b.HW : b.HD) * 2, th = (ax ? b.HD : b.HW) * 2, h = y1 - y0;
            float o = ax ? Mathf.Sign(z - (P.CZ0 + P.CZ1) / 2) : Mathf.Sign(x - (P.CX0 + P.CX1) / 2);
            Action<string, float, float, float, float, float, float> B = (key, lu, hh, lv, u, y, v) => Put(key, ax ? Box(lu, hh, lv) : Box(lv, hh, lu), ax ? x + u : x + v * o, y, ax ? z + v * o : z + u);
            Put("brick", ax ? Frust(len, h - .3f, th + .5f, len, th) : Frust(th + .5f, h - .3f, len, th, len), x, y0 + (h - .3f) / 2, z);
            B("plinth", len, 1.1f, th + .8f, 0, y0 + .55f, 0); B("plinth", len, .3f, th + .36f, 0, y1 - .15f, 0);
            int n = Math.Max(1, JsRound(len / 2.0)); float pitch = len / n;
            for (int i = 0; i < n; i++) { float u = -len / 2 + (i + .5f) * pitch; B("brick", pitch - .55f, 1.0f, .5f, u, y1 + 1.05f, th / 2 - .07f); B("plinth", pitch - .45f, .12f, .62f, u, y1 + 1.61f, th / 2 - .07f); }
            B("brick", len, .55f, .5f, 0, y1 + .275f, th / 2 - .07f);
            B("brick", len, .7f, .4f, 0, y1 + .35f, -(th / 2 - .2f)); B("plinth", len, .1f, .5f, 0, y1 + .75f, -(th / 2 - .2f));
        }

        static void EaveOn(WI I, bool beams = true)
        {
            float y0 = I.st * SH; bool ea = I.a <= -TH + .01f, eb = I.b >= TH - .01f; var A = Wp(I, I.a, WT / 2); var Bp = Wp(I, I.b, WT / 2); const float ye0 = 7.35f, o = 3.2f, rise = 1.95f; float ye = y0 + ye0;
            var g = Eave(A.x, A.y, Bp.x, Bp.y, I.nx, I.nz, ye, o, rise, ea, eb, 1.0f); Put("tile", g);
            if (I.ns) foreach (var h in new[] { g.HipA, g.HipB }) if (h != null) { Put("ridge", TubeOf(h, .16f)); var e = h[h.Length - 1]; Put("ridge", Box(.32f, .5f, .32f), e.x, e.y + .16f, e.z); }
            Wb(I, "ridge", I.len, .42f, .3f, I.mid, ye + rise + .12f, WT / 2 + .12f);
            int n = Math.Max(1, JsRound(I.len / .5)); float ry = Mathf.Atan2(I.nx, I.nz);
            for (int i = 0; i < n; i++) { var p = Wp(I, I.a + (i + .5f) * I.len / n, WT / 2 + 1.7f); Put("wood", Box(.13f, .13f, 3.2f), p.x, ye + .41f, p.y, ry, .375f); }
            Wb(I, "wood", I.len, .18f, .1f, I.mid, ye - .06f, WT / 2 + o - .06f);
            if (!beams) return;
            Wb(I, "paintG", I.len, .6f, .26f, I.mid, y0 + 5.8f, WT / 2 + .1f); Wb(I, "gold", I.len, .05f, .3f, I.mid, y0 + 5.56f, WT / 2 + .1f); Wb(I, "paintB", I.len, .2f, .56f, I.mid, y0 + 6.2f, WT / 2 + .2f);
            var da = Wp(I, I.a, WT / 2 + .3f); var db = Wp(I, I.b, WT / 2 + .3f); DougongLine(da.x, da.y, db.x, db.y, y0 + 6.3f, 1.6f);
        }
        static void FacadeCol(WI I, float u) { var p = Wp(I, u, WT / 2 + .14f); float y0 = I.st * SH; Put("wood", Cyl(.3f, .34f, 4.8f, 16), p.x, y0 + 3.1f, p.y); Put("stone", Box(.84f, .28f, .84f), p.x, y0 + .64f, p.y); }

        static void TowerWall(Structure s)
        {
            var I = WallInfo(s); float y0 = I.st * SH; string tail = s.Name.Split('·')[2];
            if (tail == "门楣") { Wb(I, "brick", I.len, 2, WT, I.mid, y0 + 8, 0); Wb(I, "woodDark", I.len + .6f, .6f, WT + .24f, I.mid, y0 + 7.32f, 0); EaveOn(I, false); return; }
            if (I.st == 0)
            {
                Wb(I, "brick", I.len, SH, WT, I.mid, y0 + SH / 2, 0); Wb(I, "plinth", I.len, 1.4f, WT + .6f, I.mid, .7f, 0); Wb(I, "brick", I.len, 1.6f, WT + .24f, I.mid, 2.2f, 0); Wb(I, "plinth", I.len, .26f, WT + .16f, I.mid, 5.2f, 0);
            }
            else if (tail[0] == '墩')
            {
                Wb(I, "plaster", I.len, SH, WT, I.mid, y0 + SH / 2, 0); Wb(I, "brick", I.len, 1.2f, WT + .12f, I.mid, y0 + .6f, 0);
                if (I.a > -TH + .01f) FacadeCol(I, I.a + .3f); else if (I.ns) FacadeCol(I, I.a - .14f);
                if (I.b < TH - .01f) FacadeCol(I, I.b - .3f); else if (I.ns) FacadeCol(I, I.b + .14f);
            }
            else
            {
                Wb(I, "brick", I.len, 1.2f, WT, I.mid, y0 + .6f, 0); Wb(I, "stone", I.len, .14f, WT + .3f, I.mid, y0 + 1.27f, 0); Wb(I, "plaster", I.len, 3.5f, WT, I.mid, y0 + 7.25f, 0);
            }
            EaveOn(I);
        }
        static void WindowPart(Structure s)
        {
            var I = WallInfo(s); var b = s.Boxes[0]; float h = b.Y1 - b.Y0; var p = Wp(I, I.mid, 0);
            Put("win", Panel(I.len, h), p.x, b.Y0, p.y, Mathf.Atan2(I.nx, I.nz));
            Wb(I, "wood", I.len, .16f, .3f, I.mid, b.Y0 + .08f, 0); Wb(I, "wood", I.len, .16f, .3f, I.mid, b.Y1 - .08f, 0);
        }
        static void Pillar(Structure s)
        {
            var b = s.Boxes[0]; float x = b.X, z = b.Z, y0 = b.Y0, y1 = b.Y1, h = y1 - y0;
            Put("stone", Box(1.5f, .3f, 1.5f), x, y0 + .15f, z); Put("stone", Lathe(new float[,] { { 0, 0 }, { .78f, 0 }, { .8f, .12f }, { .7f, .3f }, { .6f, .36f }, { 0, .36f } }, 20), x, y0 + .3f, z);
            Put("wood", Cyl(.5f, .56f, h - 1.46f, 20), x, y0 + .66f + (h - 1.46f) / 2, z);
            Put("paintB", Box(1.15f, .4f, 1.15f), x, y1 - .6f, z); Put("paintG", Box(2.6f, .34f, .42f), x, y1 - .23f, z); Put("paintG", Box(.42f, .34f, 2.6f), x, y1 - .23f, z);
            float sx = x < tx ? 1 : -1;      // 柱上挂一盏灯(朝楼心一侧): 铁钩 + 纱灯
            Put("iron", Box(.5f, .05f, .05f), x + sx * .7f, y0 + 3.6f, z); Put("glow", Box(.26f, .36f, .26f), x + sx * .88f, y0 + 3.36f, z); Put("woodDark", Box(.3f, .05f, .3f), x + sx * .88f, y0 + 3.56f, z);
        }
        static void DoorLeaves(float cx, float cz, float w, float h, float leafH, int rows, int cols, string plaqueKey)
        {
            float lw = w / 2 - .22f;
            foreach (int sd in new[] { -1, 1 })
            {
                float lx = cx + sd * (lw / 2 + .03f);
                Put("door", Box(lw, leafH, .26f), lx, leafH / 2, cz);
                for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++) Put("gold", Ball(.085f, 6, 4), cx + sd * (.45f + c * (lw - .7f) / (cols - 1)), .7f + r * (leafH - 1.4f) / (rows - 1), cz + .14f);
                Put("gold", Cyl(.2f, .2f, .06f, 12), cx + sd * .42f, leafH * .46f, cz + .16f, 0, PI / 2); Put("gold", Torus(.16f, .025f, 6, 16), cx + sd * .42f, leafH * .46f - .12f, cz + .2f);
                foreach (float yy in new[] { .9f, leafH * .5f, leafH - .9f }) Put("woodDark", Box(lw - .1f, .22f, .12f), lx, yy, cz - .18f);
                Put("wood", Box(.2f, h, .5f), cx + sd * (w / 2 - .1f), h / 2, cz);
            }
            Put("woodDark", Box(w * .82f, .3f, .26f), cx, leafH * .5f, cz - .34f); Put("stone", Box(w, .22f, .5f), cx, .11f, cz);
            if (h - leafH > .3f)
            {
                Put("wood", Box(w - .4f, h - leafH, .2f), cx, (h + leafH) / 2, cz); Put("wood", Box(w - .4f, .2f, .4f), cx, leafH + .1f, cz);
                if (plaqueKey != null) { Put(plaqueKey, Plane(3.3f, 1.2f), cx, (h + leafH) / 2 + .05f, cz + .5f, 0, .12f); Put("gold", Box(3.5f, 1.4f, .08f), cx, (h + leafH) / 2 + .05f, cz + .44f, 0, .12f); }
            }
        }
        static void StairPart(Structure s)
        {
            int N = P.StairN; float R = P.StairRise, G = P.StairRun, W = P.StairW, y0 = Min0(s) + P.StairT - R, xm = (P.StairX0 + P.StairX1) / 2, zm = (P.WellZ0 + P.WellZ1) / 2, ym = y0 + N * R;
            for (int k = 0; k < N - 1; k++) Put("woodDark", Box(W - .08f, .08f, G + .04f), xm, y0 + (k + 1) * R - .04f, P.StairZ0 + (k + .5f) * G);
            for (int k = 0; k < N - 1; k++) Put("woodDark", Box(G + .04f, .08f, W - .08f), P.WellX0 + (k + .5f) * G, ym + (k + 1) * R - .04f, zm);
            Put("woodDark", Box(W, .12f, W), xm, ym - .06f, zm);
            foreach (var d in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) }) Put("woodDark", Box(.2f, ym - y0 - .12f, .2f), xm + d.x * (W / 2 - .12f), (y0 + ym - .12f) / 2, zm + d.y * (W / 2 - .12f));
            float z0 = P.StairZ0 - G * .5f, x1 = P.WellX1 + G * .5f;
            foreach (int sx in new[] { -1, 1 }) Bar("woodDark", new Vector3(xm + sx * (W / 2 - .06f), y0 - .2f, z0), new Vector3(xm + sx * (W / 2 - .06f), ym - .2f - R, P.WellZ0), .1f, .36f);
            foreach (int sz in new[] { -1, 1 }) Bar("woodDark", new Vector3(P.WellX0, ym - .2f, zm + sz * (W / 2 - .06f)), new Vector3(x1, ym + N * R - .2f - R, zm + sz * (W / 2 - .06f)), .1f, .36f);
            float xe = P.StairX1 - .05f, zn = P.WellZ0 + .05f;
            Bar("wood", new Vector3(xe, y0 + 1.0f, P.StairZ0), new Vector3(xe, ym + 1.0f, P.WellZ0), .08f, .1f); Bar("wood", new Vector3(P.WellX0, ym + 1.0f, zn), new Vector3(P.WellX1, ym + N * R + 1.0f - R, zn), .08f, .1f);
            for (int k = 0; k < N - 1; k += 3) { Put("wood", Box(.08f, 1.0f, .08f), xe, y0 + (k + 1) * R + .5f, P.StairZ0 + (k + .5f) * G); Put("wood", Box(.08f, 1.0f, .08f), P.WellX0 + (k + .5f) * G, ym + (k + 1) * R + .5f, zn); }
            Put("wood", Box(.12f, 1.15f, .12f), xe, ym + .57f, zn);
        }
        static void Barricade(Structure s)
        {
            var b = s.Boxes[0]; float w = b.HW * 2;
            Placed(b.X, b.Y0, b.Z, b.Yaw, () =>
            {
                Bar("woodDark", new Vector3(-w / 2, .72f, 0), new Vector3(w / 2, .72f, 0), .2f, .2f);
                for (double u = -w / 2 + .4; u <= w / 2 - .3; u += .8) { float f = (float)u; Bar("woodDark", new Vector3(f, .05f, -.85f), new Vector3(f, 1.5f, .85f), .11f, .11f); Bar("woodDark", new Vector3(f + .2f, .05f, .85f), new Vector3(f + .2f, 1.5f, -.85f), .11f, .11f); }
            });
        }
        static void Ballista(Structure s)
        {
            var b = s.Boxes[0];
            Placed(b.X, b.Y0, b.Z, b.Yaw, () =>
            {
                Put("woodDark", Box(2.0f, .24f, 3.0f), 0, .42f, 0); foreach (var d in new[] { new Vector2(-.85f, -1.3f), new Vector2(.85f, -1.3f), new Vector2(-.85f, 1.3f), new Vector2(.85f, 1.3f) }) Put("woodDark", Box(.24f, .5f, .24f), d.x, .25f, d.y);
                Put("woodDark", Box(.36f, .3f, 3.5f), 0, 1.0f, .1f); Put("iron", Cyl(.3f, .3f, .2f, 12), 0, .95f, -1.5f, 0, 0, PI / 2);
                Bar("woodDark", new Vector3(-1.9f, 1.22f, .5f), new Vector3(0, 1.16f, 1.3f), .16f, .16f); Bar("woodDark", new Vector3(0, 1.16f, 1.3f), new Vector3(1.9f, 1.22f, .5f), .16f, .16f);
                Bar("iron", new Vector3(-1.9f, 1.22f, .5f), new Vector3(0, 1.2f, -.9f), .03f, .03f); Bar("iron", new Vector3(0, 1.2f, -.9f), new Vector3(1.9f, 1.22f, .5f), .03f, .03f);
                Bar("woodDark", new Vector3(0, 1.3f, -.9f), new Vector3(0, 1.3f, 1.9f), .08f, .08f); Bar("iron", new Vector3(0, 1.3f, 1.9f), new Vector3(0, 1.3f, 2.3f), .14f, .14f);
            });
        }

        // ---------------- 不可破坏的结构 ----------------
        static void Slab(Structure s)
        {
            bool top = s.Name == "观星台";
            foreach (var b in s.Boxes)
            {
                Put(top ? "deck" : "floor", Box(b.HW * 2, b.Y1 - b.Y0, b.HD * 2), b.X, (b.Y0 + b.Y1) / 2, b.Z);
                if (b.HW > 3 && b.HD > 3) for (double u = -b.HW + 1.5; u <= b.HW - 1.4; u += 3) Put("woodDark", Box(.3f, .4f, b.HD * 2), b.X + (float)u, b.Y0 - .2f, b.Z);
            }
        }
        static void Parapet(Structure s) { foreach (var b in s.Boxes) { Put("brick", Box(b.HW * 2, b.Y1 - b.Y0 - .2f, b.HD * 2), b.X, (b.Y0 + b.Y1 - .2f) / 2, b.Z); Put("stone", Box(b.HW * 2 + .16f, .2f, b.HD * 2 + .16f), b.X, b.Y1 - .1f, b.Z); } }
        static void GateTower(Structure s)
        {
            foreach (var b in s.Boxes) { Put("brick", Box(b.HW * 2, b.Y1 - b.Y0, b.HD * 2 + .5f), b.X, (b.Y0 + b.Y1) / 2, b.Z); Put("plinth", Box(b.HW * 2 + .3f, .5f, b.HD * 2 + .7f), b.X, b.Y0 + .25f, b.Z); }
            float z = P.CZ1, y = P.CWallH;
            Put("plinth", Box(15.4f, .5f, 5.0f), 0, y + .25f, z); Put("stone", Box(15.0f, .12f, 4.6f), 0, y + .56f, z);
            foreach (float x in new[] { -6.3f, -2.3f, 2.3f, 6.3f }) foreach (float dz in new[] { -1.7f, 1.7f }) { Put("wood", Cyl(.24f, .27f, 3.5f, 16), x, y + 2.37f, z + dz); Put("stone", Box(.7f, .2f, .7f), x, y + .68f, z + dz); }
            foreach (float dz in new[] { -1.7f, 1.7f }) { Put("paintG", Box(13.2f, .46f, .3f), 0, y + 3.9f, z + dz); Put("paintB", Box(13.6f, .16f, .5f), 0, y + 4.2f, z + dz); DougongLine(-6.6f, z + dz, 6.6f, z + dz, y + 4.28f, 1); }
            foreach (float x in new[] { -6.3f, 6.3f }) { Put("paintG", Box(.3f, .46f, 3.4f), x, y + 3.9f, z); Put("plaster", Box(.3f, 3.0f, 3.1f), x, y + 2.1f, z); }
            Put("plaster", Box(12.3f, 3.0f, .28f), 0, y + 2.1f, z - 1.7f);
            RoofAt(0, y + 4.94f, z, 17.2f, 7.4f, 2.6f, 9.6f, .8f);
            Put("plaque1", Plane(3.3f, 1.2f), 0, y + 3.2f, z + 1.98f, 0, .1f); Put("gold", Box(3.5f, 1.4f, .08f), 0, y + 3.2f, z + 1.92f, 0, .1f);
        }
        /// <summary>浑天仪转环的中心高(观星台面以上)与外层环半径。</summary>
        public const float ArmHub = 4.2f, ArmR0 = 2.75f;
        static void Armillary(Structure s)
        {
            float x = P.Armillary.X, z = P.Armillary.Z, y = P.SummitY, hub = y + ArmHub, R0 = ArmR0;
            Put("stone", Box(7, .5f, 7), x, y + .25f, z); Put("stone", Box(6.4f, .5f, 6.4f), x, y + .75f, z); Put("stone", Box(6.8f, .4f, 6.8f), x, y + 1.2f, z);
            Put("bronze", Box(4.8f, .22f, .5f), x, y + 1.51f, z); Put("bronze", Box(.5f, .22f, 4.8f), x, y + 1.51f, z);
            Put("bronze", Lathe(new float[,] { { 0, 0 }, { .7f, 0 }, { .62f, .2f }, { .3f, .5f }, { .22f, 1.2f }, { .34f, 1.5f }, { .5f, 1.62f }, { 0, 1.62f } }, 16), x, y + 1.62f, z);
            float q = R0 * .7071f;
            foreach (var sg in new[] { new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(-1, -1) })
            {
                var pts = new[] { new Vector3(q + .25f, 1.6f, q + .25f), new Vector3(q + .45f, 2.3f, q + .1f), new Vector3(q + .05f, 3.0f, q + .4f), new Vector3(q + .2f, 3.6f, q + .05f), new Vector3(q, 4.1f, q) };
                for (int i = 0; i + 1 < pts.Length; i++) Limb("bronze", new Vector3(x + sg.x * pts[i].x, y + pts[i].y, z + sg.y * pts[i].z), new Vector3(x + sg.x * pts[i + 1].x, y + pts[i + 1].y, z + sg.y * pts[i + 1].z), .19f - i * .02f, .17f - i * .02f, 8);
                Put("bronze", Ball(.24f, 8, 6), x + sg.x * q, y + 4.1f, z + sg.y * q); Put("bronze", Box(.9f, .36f, .9f), x + sg.x * (q + .25f), y + 1.58f, z + sg.y * (q + .25f));
            }
            Put("bronze", Torus(R0, .1f, 8, 56), x, hub, z, 0, PI / 2); Put("bronze", Torus(R0, .09f, 8, 56), x, hub, z, PI / 2); Put("bronze", Torus(R0 - .02f, .09f, 8, 56), x, hub, z, 0, .698f);
            // 内层三道环 + 窥管: 游戏里是转动的, 由 GuanxingView 单独画(Rings()); 网页上摆的是一个静止的姿态
        }

        /// <summary>JS ruin(): 部件打坏后的残骸。一层的部件 = Core 留下的瓦砾盒(占地 84%、高 1.2 米); 楼上的 = 落在本层楼板内侧的碎块(纯外观)。</summary>
        static void Ruin(Structure s, params string[] keys)
        {
            Reseed(1000 + s.Id); float y0 = Min0(s), fy = (float)Math.Floor((y0 + .5f) / SH) * SH; bool ground = fy < 1, alongX = s.W >= s.D; float L = Mathf.Max(s.W, s.D), T = Mathf.Min(s.W, s.D);
            if (ground)
            {
                Placed(s.X, 0, s.Z, s.Yaw, () =>
                {
                    Put(keys[0], Frust(s.W * .84f, .6f, s.D * .84f, s.W * .62f, s.D * .5f), 0, .3f, 0);
                    int n = Math.Min(22, Math.Max(5, JsRound(L * T * .9)));
                    for (int i = 0; i < n; i++) { float sz = .35f + Rnd() * .55f, px = (Rnd() - .5f) * s.W * .7f, pz = (Rnd() - .5f) * s.D * .6f; Put(keys[i % keys.Length], Box(sz * (1 + Rnd()), sz * .7f, sz * (.8f + Rnd() * .6f)), px, .5f + Rnd() * .35f, pz, Rnd() * 3, (Rnd() - .5f) * .7f, (Rnd() - .5f) * .7f); }
                });
            }
            else
            {
                float inS = alongX ? -Mathf.Sign(s.Z - tz) : -Mathf.Sign(s.X - tx); bool inner = Mathf.Abs(alongX ? s.Z - tz : s.X - tx) < TH - 3; int n = Math.Min(14, Math.Max(5, JsRound(L * 1.2)));
                for (int i = 0; i < n; i++)
                {
                    float sz = .3f + Rnd() * .5f, u = (Rnd() - .5f) * L * .9f, v = inner ? (Rnd() - .5f) * 2.4f : (.6f + Rnd() * 2.2f) * inS;
                    Put(keys[i % keys.Length], Box(sz * (1 + Rnd()), sz * .6f, sz * (.8f + Rnd() * .6f)), s.X + (alongX ? u : v), fy + sz * .3f, s.Z + (alongX ? v : u), Rnd() * 3, (Rnd() - .5f) * .5f, (Rnd() - .5f) * .5f);
                }
            }
        }

        // ================= 搭场景(JS "搭场景" 一节, 顺序照搬) =================
        static void BuildParts(List<Structure> plan)
        {
            Begin(7); PartIx.Clear(); int next = 1;
            foreach (var s in plan)
            {
                string n = s.Name ?? ""; int ix = 0; if (!s.Indestructible) { ix = next++; PartIx[s.Id] = ix; }
                SetPart(ix);
                if (n.StartsWith("院墙")) { CourtWall(s); SetPart(ix, true); Ruin(s, "brick", "brick", "plinth"); }
                else if (n.StartsWith("楼墙")) { TowerWall(s); SetPart(ix, true); if (n.Contains("墩") || n.Contains("窗")) Ruin(s, "plaster", "brick", "tile", "woodDark"); else Ruin(s, "brick", "brick", "tile", "woodDark"); }
                else if (n.StartsWith("窗·")) { WindowPart(s); SetPart(ix, true); Ruin(s, "wood", "woodDark"); }
                else if (n.StartsWith("大柱")) { Pillar(s); SetPart(ix, true); Ruin(s, "wood", "stone", "wood"); }
                else if (n.StartsWith("木梯")) { StairPart(s); SetPart(ix, true); Ruin(s, "woodDark"); }
                else if (n == "拒马") { Barricade(s); SetPart(ix, true); Ruin(s, "woodDark"); }
                else if (n.StartsWith("床弩")) { Ballista(s); SetPart(ix, true); Ruin(s, "woodDark", "woodDark", "iron"); }
                else if (n == "观星门") { DoorLeaves(s.X, s.Z, P.GateW, P.GateH, P.GateH, 9, 7, null); SetPart(ix, true); Ruin(s, "door", "woodDark"); }
                else if (n == "楼门") { DoorLeaves(s.X, s.Z + .3f, P.DoorW, P.DoorH, 5.9f, 7, 6, "plaque2"); SetPart(ix, true); Ruin(s, "door", "woodDark"); }
                else if (n == "门楼") GateTower(s);
                else if (n.StartsWith("楼板") || n == "观星台") Slab(s);
                else if (n == "台沿") Parapet(s);
                else if (n == "浑天仪") Armillary(s);
            }
            SetPart(0);
            if (next > PartTable.Size) Debug.LogError("[GuanxingModel] 部件数 " + next + " 超过已毁部件表容量 " + PartTable.Size);

            // ---------------- 不属于任何部件的收边与陈设 ----------------
            { var g = Plane(900, 900); Apply(g, RotX(-PI / 2)); Put("earth", g, 0, -.06f, 30); }
            Put("paving", Box(P.CX1 - P.CX0, .1f, P.CZ1 - P.CZ0), 0, -.05f, (P.CZ0 + P.CZ1) / 2); Put("pave2", Box(P.PlazaHX * 2 + 8, .1f, P.PlazaZ1 - P.CZ1 + 6), 0, -.045f, (P.PlazaZ1 + P.CZ1) / 2 + 3);
            Put("plinth", Box(7, .1f, P.PlazaZ1 - (tz + TH)), 0, -.03f, (P.PlazaZ1 + tz + TH) / 2);
            Put("pave2", Box(TH * 2 - WT * 2, .12f, TH * 2 - WT * 2), tx, -.03f, tz);
            for (int lv = 1; lv <= P.Storeys; lv++)
            {
                float y = lv * SH, yb = y - P.SlabT - .4f;
                foreach (float c in new[] { -21f, -10.5f, 10.5f, 21f })
                {
                    float z0 = tz - TH + 1.7f, z1 = c == -21f ? P.WellZ0 - .4f : tz + TH - 1.7f; Put("woodDark", Box(.5f, .6f, z1 - z0), tx + c, yb - .3f, (z0 + z1) / 2);
                    Put("woodDark", Box(TH * 2 - 3.4f, .6f, .5f), tx, yb - .3f, tz + c);
                }
                Put("woodDark", Box(AH * 2 + .5f, .5f, .25f), tx, y - .45f, tz + AH + .12f); Put("woodDark", Box(AH * 2 + .5f, .5f, .25f), tx, y - .45f, tz - AH - .12f); Put("woodDark", Box(.25f, .5f, AH * 2 + .5f), tx + AH + .12f, y - .45f, tz); Put("woodDark", Box(.25f, .5f, AH * 2 + .5f), tx - AH - .12f, y - .45f, tz);
                bool top = lv == P.Storeys; float a = AH + .3f;
                if (top) { for (int k = 0; k < 7; k++) { float u0 = -a + k * 2 * a / 7, u1 = u0 + 2 * a / 7; Balustrade(tx + u0, tz + a, tx + u1, tz + a, y); Balustrade(tx + u1, tz - a, tx + u0, tz - a, y); Balustrade(tx + a, tz + u1, tx + a, tz + u0, y); Balustrade(tx - a, tz + u0, tx - a, tz + u1, y); } }
                else foreach (var q in new[] { new Vector4(0, a, a * 2, .1f), new Vector4(0, -a, a * 2, .1f), new Vector4(a, 0, .1f, a * 2), new Vector4(-a, 0, .1f, a * 2) })
                {
                    float sx = q.x, sz = q.y, w = q.z, d = q.w;
                    Put("wood", Box(w + (w > 1 ? .1f : 0), .1f, d + (d > 1 ? .1f : 0)), tx + sx, y + 1.05f, tz + sz); Put("wood", Box(w, .08f, d), tx + sx, y + .6f, tz + sz); Put("wood", Box(w, .12f, d), tx + sx, y + .12f, tz + sz);
                    for (double u = -a; u <= a + .01; u += 1.66) Put("wood", Box(.14f, 1.2f, .14f), tx + (w > 1 ? (float)u : sx), y + .6f, tz + (w > 1 ? sz : (float)u));
                }
                float wz = P.WellZ0 - .08f, wx = P.WellX0 - .08f, wl = P.WellX1 - P.WellX0;
                foreach (float yy in new[] { 1.05f, .6f, .12f }) { Put("wood", Box(wl, .09f, .09f), (P.WellX0 + P.WellX1) / 2, y + yy, wz); Put("wood", Box(.09f, .09f, P.StairW), wx, y + yy, (P.WellZ0 + P.WellZ1) / 2); }
                for (double u = 0; u <= wl + .01; u += wl / 4) Put("wood", Box(.13f, 1.2f, .13f), P.WellX0 + (float)u, y + .6f, wz);
                Put("wood", Box(.13f, 1.2f, .13f), wx, y + .6f, P.WellZ1 - .1f);
            }
            { float y = P.SummitY, gx = -17, gz = -4; Put("stone", Box(1.1f, .5f, 6.4f), gx, y + .25f, gz); Put("stone", Box(.7f, .12f, 6.0f), gx, y + .56f, gz); Put("bronze", Box(.26f, 2.8f, .12f), gx, y + 1.9f, gz + 2.9f); Put("bronze", Box(.5f, .1f, .2f), gx, y + 3.3f, gz + 2.9f);
              float sx = 17, sz = -4; Put("stone", Box(1.6f, .3f, 1.6f), sx, y + .15f, sz); Put("stone", Cyl(.34f, .44f, 1.0f, 12), sx, y + .8f, sz); Put("stone", Cyl(.95f, .95f, .12f, 32), sx, y + 1.75f, sz, 0, .87f); Put("bronze", Cyl(.03f, .03f, 1.3f, 6), sx, y + 1.75f, sz, 0, .87f); }
            foreach (float z in new[] { 72f, 86f, 100f, 114f, 128f }) foreach (int sd in new[] { -1, 1 }) Lantern(sd * 6.4f, z);
            foreach (float z in new[] { 20f, 34f, 48f }) foreach (int sd in new[] { -1, 1 }) Lantern(sd * 6.4f, z);
            foreach (int sd in new[] { -1, 1 }) { Put("stone", Box(1.6f, 1.3f, 1.9f), sd * 6.6f, .65f, P.CZ1 + 2.4f); Put("stone", Lathe(new float[,] { { 0, 0 }, { .62f, .05f }, { .7f, .5f }, { .5f, .9f }, { .26f, 1.2f }, { 0, 1.3f } }, 14), sd * 6.6f, 1.3f, P.CZ1 + 2.4f); }
        }

        static void EnsureMeshes()
        {
            bool ok = _meshes != null && _rings != null; if (ok) foreach (var kv in _meshes) if (kv.Value == null) { ok = false; break; }
            if (ok) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            BuildParts(P.Build()); _meshes = End("guanxing_", out int nv, true);
            _rings = new Mesh[4]; float[] rr = { 2.35f, 2.05f, 1.75f }, rt = { .075f, .07f, .065f };
            for (int i = 0; i < 3; i++) { var g = Torus(rr[i], rt[i], 8, 48); _rings[i] = ToMesh("guanxing_ring" + i, g.V, g.N, g.UV, g.T); }
            { var g = Box(.13f, .13f, 3.0f); _rings[3] = ToMesh("guanxing_sight", g.V, g.N, g.UV, g.T); }
            Debug.Log("[GuanxingModel] materials=" + _meshes.Count + " parts=" + PartIx.Count + " verts=" + nv + " in " + sw.ElapsedMilliseconds + "ms");
        }

        /// <summary>浑天仪内层的三道转环 + 窥管(原点 = 环心, 躺在 xy 平面)与青铜材质: GuanxingView 拿去摆动。</summary>
        public static Mesh[] Rings() { EnsureMeshes(); return _rings; }

        /// <summary>给场景根挂上观星楼全部画面: 每个材质一个 Mesh(带部件序号), 显隐由 GuanxingParts 管。</summary>
        public static GameObject Build(Transform root)
        {
            if (Shader.Find("Qingyun/Surf") == null) { Debug.LogWarning("[GuanxingModel] Qingyun/Surf 着色器缺失"); return null; }
            EnsureMeshes();
            var g0 = new GameObject("guanxing"); g0.transform.SetParent(root, false);
            foreach (var kv in _meshes)
            {
                var go = new GameObject(kv.Key); go.transform.SetParent(g0.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = kv.Value; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Mat(kv.Key);
                bool glow = kv.Key == "glow", flat = kv.Key == "earth" || kv.Key == "paving" || kv.Key == "pave2";
                mr.shadowCastingMode = glow || flat ? ShadowCastingMode.Off : ShadowCastingMode.On; mr.receiveShadows = !glow;
                mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            return g0;
        }
    }
}
