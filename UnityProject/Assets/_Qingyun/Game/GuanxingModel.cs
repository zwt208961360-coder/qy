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
            ["brick"] = new MatDef(17, 0x6f6c68, .48f, .13f, 1.6f), ["plinth"] = new MatDef(2, 0x8a857c, 1.3f, .45f, 2), ["plaster"] = new MatDef(16, 0x7c2a1f, 9, 1.2f),
            ["paving"] = new MatDef(19, 0x77736c, 1.1f, .4f, 1.6f), ["pave2"] = new MatDef(18, 0x807b73, 1.6f, .8f, 1.8f), ["earth"] = new MatDef(20, 0x3f3a35), ["deck"] = new MatDef(18, 0x8d887f, .8f, .8f, 1.4f),
            ["city"] = new MatDef(0, 0x6a6258), ["cityRoof"] = new MatDef(15, 0x2b2f33), ["hill"] = new MatDef(5, 0x4a4540, bump: 1.3f),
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
        static void DoorLeaves(float cx, float cz, float w, float h, float leafH, int rows, int cols, string plaqueKey, float[] bars)
        {
            float lw = w / 2 - .22f;
            foreach (int sd in new[] { -1, 1 })
            {
                float lx = cx + sd * (lw / 2 + .03f);
                Put("door", Box(lw, leafH, .26f), lx, leafH / 2, cz);
                for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++) Put("gold", Ball(.085f, 6, 4), cx + sd * (.45f + c * (lw - .7f) / (cols - 1)), .7f + r * (leafH - 1.4f) / (rows - 1), cz + .14f);
                Put("gold", Cyl(.2f, .2f, .06f, 12), cx + sd * .42f, leafH * .46f, cz + .16f, 0, PI / 2); Put("gold", Torus(.16f, .025f, 6, 16), cx + sd * .42f, leafH * .46f - .12f, cz + .2f);
                for (int k = 0; k < 5; k++) Put("door", Box(lw - .12f, .16f, .1f), lx, .55f + k * (leafH - 1.1f) / 4, cz - .17f);      // 门背后的穿带: 五道横木, 与门板同漆
                Put("door", Box(.2f, leafH, .12f), cx + sd * (w / 2 - .34f), leafH / 2, cz - .17f);      // 门轴一侧的大边
                Put("wood", Box(.2f, h, .5f), cx + sd * (w / 2 - .1f), h / 2, cz);
            }
            foreach (float yb in bars) { Put("woodDark", Box(w * .9f, .24f, .22f), cx, yb, cz - .36f); foreach (float bx in new[] { -.36f, -.14f, .14f, .36f }) Put("iron", Box(.1f, .42f, .36f), cx + bx * w, yb, cz - .31f); }      // 门闩: 齐胸高的横木, 搭在门扇背后的铁闩架里(大门上下两道)
            Put("stone", Box(w, .22f, .5f), cx, .11f, cz);      // 门槛
            if (h - leafH > .3f)
            {
                Put("wood", Box(w - .4f, h - leafH, .2f), cx, (h + leafH) / 2, cz); Put("wood", Box(w - .4f, .2f, .4f), cx, leafH + .1f, cz);
                if (plaqueKey != null) { Put(plaqueKey, Plane(3.3f, 1.2f), cx, (h + leafH) / 2 + .05f, cz + .5f, 0, .12f); Put("gold", Box(3.5f, 1.4f, .08f), cx, (h + leafH) / 2 + .05f, cz + .44f, 0, .12f); }
            }
        }
        static void StairPart(Structure s)
        {
            int N = P.StairN; float R = P.StairRise, G = P.StairRun, W = P.StairW, y0 = Min0(s) + P.StairT - R, xm = (P.StairX0 + P.StairX1) / 2, zm = (P.StairSZ0 + P.StairSZ1) / 2, ym = y0 + N * R, fx = P.StairFootX;
            for (int k = 0; k < N - 1; k++) Put("woodDark", Box(G + .04f, .08f, W - .1f), fx - (k + .5f) * G, y0 + (k + 1) * R - .04f, zm);
            for (int k = 0; k < N - 1; k++) Put("woodDark", Box(W - .1f, .08f, G + .04f), xm, ym + (k + 1) * R - .04f, P.WellZ1 - (k + .5f) * G);
            Put("woodDark", Box(W, .12f, W), xm, ym - .06f, zm);
            foreach (var d in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) }) Put("woodDark", Box(.24f, ym - y0 - .12f, .24f), xm + d.x * (W / 2 - .14f), (y0 + ym - .12f) / 2, zm + d.y * (W / 2 - .14f));
            foreach (int o in new[] { -1, 0, 1 })
            {
                Bar("woodDark", new Vector3(fx + G * .5f, y0 - .2f, zm + o * (W / 2 - .08f)), new Vector3(P.StairX1, ym - .2f - R, zm + o * (W / 2 - .08f)), .12f, .36f);
                Bar("woodDark", new Vector3(xm + o * (W / 2 - .08f), ym - .2f, P.WellZ1), new Vector3(xm + o * (W / 2 - .08f), ym + N * R - .2f - R, P.WellZ0 - G * .5f), .12f, .36f);
            }
            float zn = P.StairSZ0 + .06f, xe = P.StairX1 - .06f;
            foreach (float zz in new[] { zn, zm }) Bar("wood", new Vector3(fx, y0 + 1.0f, zz), new Vector3(P.StairX1, ym + 1.0f, zz), .08f, .1f);
            foreach (float xx in new[] { xe, xm }) Bar("wood", new Vector3(xx, ym + 1.0f, P.WellZ1), new Vector3(xx, ym + N * R + 1.0f - R, P.WellZ0), .08f, .1f);
            for (int k = 0; k < N - 1; k += 2)
            {
                foreach (float zz in new[] { zn, zm }) Put("wood", Box(.08f, 1.0f, .08f), fx - (k + .5f) * G, y0 + (k + 1) * R + .5f, zz);
                foreach (float xx in new[] { xe, xm }) Put("wood", Box(.08f, 1.0f, .08f), xx, ym + (k + 1) * R + .5f, P.WellZ1 - (k + .5f) * G);
            }
            Put("wood", Box(.14f, 1.2f, .14f), xe, ym + .6f, zn);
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
        static void SlabTile(Structure s)
        {
            bool top = s.Name.StartsWith("台面");
            foreach (var b in s.Boxes)
            {
                Put(top ? "deck" : "floor", Box(b.HW * 2, b.Y1 - b.Y0, b.HD * 2), b.X, (b.Y0 + b.Y1) / 2, b.Z);
                if (b.HW > 1.5f && b.HD > 1.5f) for (double u = -b.HW + 1.2; u <= b.HW - 1.1; u += 2.4) Put("woodDark", Box(.3f, .4f, b.HD * 2), b.X + (float)u, b.Y0 - .2f, b.Z);
            }
        }
        static void SlabFrame(Structure s) { bool top = s.Name == "观星台"; foreach (var b in s.Boxes) Put(top ? "deck" : "floor", Box(b.HW * 2 + .02f, b.Y1 - b.Y0 + .02f, b.HD * 2 + .02f), b.X, (b.Y0 + b.Y1) / 2, b.Z); }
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

        // ---- JS ruin() 的几个小工具(随机数的取用顺序与 JS 一致) ----
        static void Bricks(int n, float cx, float cz, float rx, float rz, float yb, string key) { for (int i = 0; i < n; i++) Put(key, Box(.46f, .12f, .22f), cx + (Rnd() - .5f) * rx, yb + .06f + Rnd() * Rnd() * .5f, cz + (Rnd() - .5f) * rz, Rnd() * 3.1f, (Rnd() - .5f) * .9f, (Rnd() - .5f) * .6f); }
        static void Sticks(int n, float cx, float cz, float rx, float rz, float yb, string key, float len)
        {
            for (int i = 0; i < n; i++)
            {
                float l = len * (.5f + Rnd() * .7f), a = Rnd() * 3.1f, px = cx + (Rnd() - .5f) * rx, pz = cz + (Rnd() - .5f) * rz, h = Rnd() * .5f, ca = Mathf.Cos(a) * l / 2, sa = Mathf.Sin(a) * l / 2;
                Bar(key, new Vector3(px - ca, yb + .08f + h * .2f, pz - sa), new Vector3(px + ca, yb + .1f + h, pz + sa), .1f + Rnd() * .1f, .1f + Rnd() * .08f);
            }
        }
        static void Flats(int n, float cx, float cz, float rx, float rz, float yb, string key, float a, float b) { for (int i = 0; i < n; i++) Put(key, Box(a * (.6f + Rnd() * .8f), .04f, b * (.6f + Rnd() * .8f)), cx + (Rnd() - .5f) * rx, yb + .03f + Rnd() * .22f, cz + (Rnd() - .5f) * rz, Rnd() * 3.1f, (Rnd() - .5f) * .5f, (Rnd() - .5f) * .5f); }
        static void Stump(float x, float y, float z)
        {
            Put("stone", Box(1.3f, .3f, 1.3f), x, y + .15f, z); Put("wood", Cyl(.5f, .56f, .7f, 14), x, y + .65f, z); Put("woodDark", Cyl(.16f, .5f, .28f, 7), x, y + 1.06f, z);
            Put("wood", Cyl(.5f, .5f, 1.2f, 12), x + .95f, y + .5f, z + .5f, Rnd() * 3.1f, 0, PI / 2); Put("wood", Cyl(.5f, .5f, .8f, 12), x - .7f, y + .5f, z - 1.0f, Rnd() * 3.1f, 0, PI / 2);
        }
        /// <summary>
        /// JS ruin(): 部件打坏后的残骸, 按部件类型出。一层的部件 = Core 留下的瓦砾盒(占地 84%、高 1.2 米): 砖墙是两头阶梯状的断茬 + 中间一堆碎砖, 木构是折断的木料, 柱是残桩和滚落的柱段;
        /// 楼上的部件 = 落在本层楼板内侧的碎砖、灰皮、断椽、碎瓦(纯外观)。type: brick / wall / wallUp / window / pillar / door / wood。
        /// </summary>
        static void Ruin(Structure s, string type)
        {
            Reseed(1000 + s.Id); float y0 = Min0(s), fy = (float)Math.Floor((y0 + .5f) / SH) * SH; bool ground = fy < 1, alongX = s.W >= s.D; float L = Mathf.Max(s.W, s.D);
            if (type == "slab") { float yb = (float)Math.Floor(y0 / SH) * SH; string key = s.Name.StartsWith("台面") ? "deck" : "floor"; Flats(12, s.X, s.Z, s.W * .55f, s.D * .55f, yb, key, 2.0f, .34f); Sticks(6, s.X, s.Z, s.W * .5f, s.D * .5f, yb, "woodDark", 3.2f); return; }
            if (ground)
            {
                Placed(s.X, 0, s.Z, s.Yaw, () =>
                {
                    float w = s.W * .84f, d = s.D * .84f; bool ax = s.W >= s.D;
                    if (type == "brick" || type == "wall")
                    {
                        Put("brick", Frust(w, .5f, d, w * .7f, d * .55f), 0, .25f, 0);
                        foreach (int e in new[] { -1, 1 }) for (int k = 0; k < 3; k++) { float al = (ax ? w : d) / 2 - .25f - k * .5f, hh = 1.15f - k * .32f; Put("brick", ax ? Box(.5f, hh, d * .96f) : Box(w * .96f, hh, .5f), ax ? e * al : 0, hh / 2, ax ? 0 : e * al); }
                        Bricks(Math.Min(60, JsRound(w * d * 2.2)), 0, 0, w * .8f, d * .8f, .45f, "brick");
                        if (type == "wall") { Sticks(4, 0, 0, w * .7f, d * .7f, .6f, "wood", 2.4f); Flats(14, 0, 0, w * .8f, d * .8f, .6f, "tile", .24f, .3f); }
                    }
                    else if (type == "pillar") Stump(0, 0, 0);
                    else { Sticks(Math.Min(26, Math.Max(8, JsRound(w * d * 1.5))), 0, 0, w * .9f, d * .9f, 0, "woodDark", Mathf.Min(2.6f, L * .5f)); if (type == "door") Flats(8, 0, 0, w * .8f, d * 1.2f, .1f, "door", 1.3f, .45f); }
                });
            }
            else if (type == "pillar") Stump(s.X, fy, s.Z);
            else
            {
                float inS = alongX ? -Mathf.Sign(s.Z - tz) : -Mathf.Sign(s.X - tx); bool inner = Mathf.Abs(alongX ? s.Z - tz : s.X - tx) < TH - 3; float off = inner ? 0 : 1.7f * inS;
                float cx = s.X + (alongX ? 0 : off), cz = s.Z + (alongX ? off : 0), rx = alongX ? L * .9f : 2.4f, rz = alongX ? 2.4f : L * .9f;
                if (type == "wallUp") { Bricks(Math.Min(26, JsRound(L * 2.2)), cx, cz, rx, rz, fy, "brick"); Flats(6, cx, cz, rx, rz, fy, "plaster", .6f, .5f); Sticks(3, cx, cz, rx, rz, fy, "wood", 2.2f); Flats(10, cx, cz, rx, rz, fy, "tile", .24f, .3f); }
                else if (type == "window") { Sticks(7, cx, cz, rx, rz, fy, "wood", 1.6f); Flats(4, cx, cz, rx, rz, fy, "wood", .7f, .5f); }
                else Sticks(12, cx, cz, rx, rz, fy, "woodDark", 2.2f);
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
                if (n.StartsWith("院墙")) { CourtWall(s); SetPart(ix, true); Ruin(s, "brick"); }
                else if (n.StartsWith("楼墙")) { TowerWall(s); SetPart(ix, true); Ruin(s, Min0(s) < SH - 1 ? "wall" : "wallUp"); }
                else if (n.StartsWith("窗·")) { WindowPart(s); SetPart(ix, true); Ruin(s, "window"); }
                else if (n.StartsWith("大柱")) { Pillar(s); SetPart(ix, true); Ruin(s, "pillar"); }
                else if (n.StartsWith("木梯")) { StairPart(s); SetPart(ix, true); Ruin(s, "wood"); }
                else if (n == "拒马") { Barricade(s); SetPart(ix, true); Ruin(s, "wood"); }
                else if (n.StartsWith("床弩")) { Ballista(s); SetPart(ix, true); Ruin(s, "wood"); }
                else if (n == "观星门") { DoorLeaves(s.X, s.Z, P.GateW, P.GateH, P.GateH, 9, 7, null, new[] { 1.3f, 2.7f }); SetPart(ix, true); Ruin(s, "door"); }
                else if (n == "楼门") { DoorLeaves(s.X, s.Z + .3f, P.DoorW, P.DoorH, 5.9f, 7, 6, "plaque2", new[] { 1.3f }); SetPart(ix, true); Ruin(s, "door"); }
                else if (n == "门楼") GateTower(s);
                else if (n.StartsWith("楼面·") || n.StartsWith("台面·")) { SlabTile(s); SetPart(ix, true); Ruin(s, "slab"); }
                else if (n.StartsWith("楼板") || n == "观星台") SlabFrame(s);
                else if (n == "台沿") Parapet(s);
                else if (n == "浑天仪") Armillary(s);
            }
            SetPart(0);
            if (next > PartTable.Size) Debug.LogError("[GuanxingModel] 部件数 " + next + " 超过已毁部件表容量 " + PartTable.Size);

            // ---------------- 不属于任何部件的收边与陈设 ----------------
            { var g = Plane(900, 900); Apply(g, RotX(-PI / 2)); Put("earth", g, 0, -.06f, 30); }
            Put("paving", Box(P.CX1 - P.CX0, .1f, P.CZ1 - P.CZ0), 0, -.05f, (P.CZ0 + P.CZ1) / 2); Put("pave2", Box(P.PlazaHX * 2 + 8, .1f, P.PlazaZ1 - P.CZ1 + 6), 0, -.045f, (P.PlazaZ1 + P.CZ1) / 2 + 3);
            Put("plinth", Box(7, .1f, P.PlazaZ1 - (tz + TH)), 0, -.03f, (P.PlazaZ1 + tz + TH) / 2);
            foreach (int sd in new[] { -1, 1 })
            {
                Put("stone", Box(.32f, .1f, P.PlazaZ1 - (tz + TH)), sd * 3.66f, -.025f, (P.PlazaZ1 + tz + TH) / 2);      // 御路两侧的牙子石
                Put("plinth", Box(.8f, .1f, P.CZ1 - P.CZ0 - 6), sd * (P.CX1 - 2.6f), -.035f, (P.CZ0 + P.CZ1) / 2);      // 院墙根的排水明沟盖石
            }
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { 0, 1 })
            {      // 院墙四角的角台
                float x = sx * P.CX1, z = sz != 0 ? P.CZ1 : P.CZ0, h = P.CWallH + .9f;
                Put("brick", Frust(5.2f, h, 5.2f, 4.8f, 4.8f), x, h / 2, z); Put("plinth", Box(5.6f, 1.1f, 5.6f), x, .55f, z); Put("plinth", Box(5.1f, .3f, 5.1f), x, h + .05f, z);
                foreach (var d in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) }) Put("brick", Box(1.4f, 1.0f, 1.4f), x + d.x * 1.7f, h + .7f, z + d.y * 1.7f);
            }
            Put("pave2", Box(TH * 2 - WT * 2, .12f, TH * 2 - WT * 2), tx, -.03f, tz);
            for (int lv = 1; lv <= P.Storeys; lv++)
            {
                float y = lv * SH, yb = y - P.SlabT - .4f;
                foreach (float c in new[] { -21f, -10.5f, 10.5f, 21f })
                {
                    float z0 = tz - TH + 1.7f, z1 = tz + TH - 1.7f; Put("woodDark", Box(.5f, .6f, z1 - z0), tx + c, yb - .3f, (z0 + z1) / 2);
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
                float wx = P.WellX1 + .08f, wz = P.WellZ1 + .08f, wl = P.WellZ1 - P.WellZ0;
                foreach (float yy in new[] { 1.05f, .6f, .12f }) { Put("wood", Box(.09f, .09f, wl), wx, y + yy, (P.WellZ0 + P.WellZ1) / 2); Put("wood", Box(P.StairW, .09f, .09f), (P.WellX0 + P.WellX1) / 2, y + yy, wz); }
                for (double u = 0; u <= wl + .01; u += wl / 4) Put("wood", Box(.13f, 1.2f, .13f), wx, y + .6f, P.WellZ0 + (float)u);
                Put("wood", Box(.13f, 1.2f, .13f), P.WellX0 + .1f, y + .6f, wz);
            }
            { float y = P.SummitY, gx = -17, gz = -4; Put("stone", Box(1.1f, .5f, 6.4f), gx, y + .25f, gz); Put("stone", Box(.7f, .12f, 6.0f), gx, y + .56f, gz); Put("bronze", Box(.26f, 2.8f, .12f), gx, y + 1.9f, gz + 2.9f); Put("bronze", Box(.5f, .1f, .2f), gx, y + 3.3f, gz + 2.9f);
              float sx = 17, sz = -4; Put("stone", Box(1.6f, .3f, 1.6f), sx, y + .15f, sz); Put("stone", Cyl(.34f, .44f, 1.0f, 12), sx, y + .8f, sz); Put("stone", Cyl(.95f, .95f, .12f, 32), sx, y + 1.75f, sz, 0, .87f); Put("bronze", Cyl(.03f, .03f, 1.3f, 6), sx, y + 1.75f, sz, 0, .87f); }
            foreach (float z in new[] { 72f, 86f, 100f, 114f, 128f }) foreach (int sd in new[] { -1, 1 }) Lantern(sd * 6.4f, z);
            foreach (float z in new[] { 20f, 34f, 48f }) foreach (int sd in new[] { -1, 1 }) Lantern(sd * 6.4f, z);
            foreach (int sd in new[] { -1, 1 }) { Put("stone", Box(1.6f, 1.3f, 1.9f), sd * 6.6f, .65f, P.CZ1 + 2.4f); Put("stone", Lathe(new float[,] { { 0, 0 }, { .62f, .05f }, { .7f, .5f }, { .5f, .9f }, { .26f, 1.2f }, { 0, 1.3f } }, 14), sd * 6.6f, 1.3f, P.CZ1 + 2.4f); }
            // ---------------- 远景: 四周的坊市与远山(JS 同一段; rnd 的取用顺序照搬) ----------------
            Reseed(99);
            for (int gx = -9; gx <= 9; gx++) for (int gz = -8; gz <= 9; gz++)
            {
                float cx = gx * 34 + (Rnd() - .5f) * 6, cz = 30 + gz * 30 + (Rnd() - .5f) * 6;
                if ((Mathf.Abs(cx) < P.CX1 + 22 && cz > P.CZ0 - 22 && cz < P.PlazaZ1 + 24) || Mathf.Sqrt(cx * cx + (cz - 30) * (cz - 30)) > 330) continue;
                int n = 2 + (int)Math.Floor(Rnd() * 2);
                for (int k = 0; k < n; k++)
                {
                    float w = 9 + Rnd() * 9, d = 6 + Rnd() * 5, h = 3.4f + Rnd() * 2.6f, x = cx + (k - (n - 1) / 2f) * 11 + (Rnd() - .5f) * 2, z = cz + (Rnd() - .5f) * 8, rh = 1.8f + Rnd() * 1.4f, ry = Rnd() < .5f ? 0 : PI / 2;
                    Put("city", Box(w, h, d), x, h / 2, z, ry); Put("cityRoof", Frust(w + 1.2f, rh, d + 1.6f, w + 1.2f, .3f), x, h + rh / 2, z, ry);
                    if (Rnd() < .25f) Put("glow", Box(.6f, .5f, .1f), x + (ry != 0 ? d / 2 + .06f : 0), 1.8f, z + (ry != 0 ? 0 : d / 2 + .06f), ry);
                }
            }
            for (int i = 0; i < 22; i++) { float a = i / 22f * 6.283f + Rnd() * .3f, r = 560 + Rnd() * 300; Peak("hill", Mathf.Cos(a) * r, -6, Mathf.Sin(a) * r + 30, 190 + Rnd() * 170, 45 + Rnd() * 85, i * 3.7f); }
        }

        /// <summary>接触暗影与灯(JS 文件末尾 setAO / setLamps 的同一组数): 进场景时设(GuanxingScene.Dusk), 离场 BuildKit.ClearFx()。</summary>
        public static void ApplyFx()
        {
            var ao = new List<float[]>();
            for (int st = 0; st < 4; st++) ao.Add(new[] { 0f, tx, tz, TH, TH, 0, st * SH + 8.9f, .5f, 3.2f, 4.2f });      // 四层腰檐的檐下
            ao.Add(new[] { 0f, 0, P.CZ1, 7.2f, 2.2f, 0, P.CWallH + 5.3f, .45f, 1.6f, 2.6f });      // 城门楼檐下
            ao.Add(new[] { 1f, tx, tz, TH, TH, 0, 0, .38f, 2.4f, 2.2f });      // 楼脚
            ao.Add(new[] { 1f, 0, (P.CZ0 + P.CZ1) / 2, (P.CX1 - P.CX0) / 2, (P.CZ1 - P.CZ0) / 2, 0, 0, .34f, 3.4f, 2.4f });      // 院墙脚
            ao.Add(new[] { 2f, tx, tz, TH - WT, TH - WT, 0, P.SummitY - .9f, .3f, SH, 2.4f, .3f });      // 楼内
            SetAO(ao.ToArray());
            var pil = new[] { new Vector2(-10.5f, -10.5f), new Vector2(10.5f, -10.5f), new Vector2(-10.5f, 10.5f), new Vector2(10.5f, 10.5f), new Vector2(-10.5f, 0), new Vector2(10.5f, 0), new Vector2(0, -10.5f), new Vector2(0, 10.5f), new Vector2(-21, -21), new Vector2(21, -21), new Vector2(-21, 21), new Vector2(21, 21) };
            var lamps = new List<Vector4>(); foreach (var q in pil) lamps.Add(new Vector4(tx + q.x + (q.x < 0 ? .88f : -.88f), tz + q.y, 3.36f, 12));
            var outL = new List<Vector4>(); foreach (float z in new[] { 72f, 86f, 100f, 114f, 128f, 20f, 34f, 48f }) foreach (int sd in new[] { -1, 1 }) outL.Add(new Vector4(sd * 6.4f, 1.7f, z, 6.5f));
            SetLamps(lamps, new Vector4(tx, tz, TH - WT, TH - WT), 0, SH, P.Storeys, 3.6f, new Color(1f, .62f, .3f), outL);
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
