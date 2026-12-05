using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

using static Qingyun.Game.BuildKit;
namespace Qingyun.Game
{
    /// <summary>
    /// 青云山门(场景 "plaza")的纯代码建模: Tools/WebLab/shanmen.js 的逐函数移植(函数名/参数/数值照搬, 注释标出对应的 JS 函数)。
    /// 通用的几何/营造/材质函数在 BuildKit(对应 kit.js), 这里只有山门自己的东西: 牌楼、松、华表、地形与搭建顺序。花纹在 Qingyun/Surf 着色器(QYSurf.shader)。
    /// 玩法不变: 半径 44 米圆台顶面 y=0; 八根华表正好立在 ArenaEnv.Make("plaza") 的八个圆柱碰撞上。网格建一次后静态缓存。
    /// </summary>
    public static class ShanmenModel
    {
        // ---------------- 几何容器(web 空间) ----------------
        static Dictionary<string, Mesh> _meshes; static Mesh _sea, _mist;

        // ---------------- 营造(JS 同名函数) ----------------
        /// <summary>JS pailou(): 四柱三间三楼牌楼, 立在 (0,y0,z0), 面朝 +z。</summary>
        static void Pailou(float y0, float z0)
        {
            float[] cx = { 3.3f, 8.0f };
            foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 2; i++)
            {
                float x = s * cx[i], hCol = i == 0 ? 8.8f : 7.1f;
                Put("wood", Cyl(.3f, .33f, hCol, 20), x, y0 + hCol / 2, z0);
                Put("stone", Box(1.15f, 2.0f, 1.5f), x, y0 + 1.0f, z0); Put("stone", Box(1.3f, .3f, 1.7f), x, y0 + .15f, z0); Put("iron", Box(1.19f, .1f, 1.54f), x, y0 + 1.5f, z0); Put("iron", Box(1.19f, .1f, 1.54f), x, y0 + .7f, z0);
                foreach (int f in new[] { -1, 1 }) { Put("stone", Box(.7f, .5f, .9f), x, y0 + .25f, z0 + f * 1.15f); Put("stone", Cyl(.52f, .52f, .36f, 24), x, y0 + .98f, z0 + f * 1.12f, 0, 0, PI / 2); Put("stone", Cyl(.2f, .2f, .44f, 16), x, y0 + .98f, z0 + f * 1.12f, 0, 0, PI / 2); }
            }
            Func<float, float, float, bool, float> bay = (xa, xb, yb, top) =>
            {
                float w = xb - xa, xm = (xa + xb) / 2;
                Put("paintG", Box(w, .5f, .42f), xm, y0 + yb, z0); Put("gold", Box(w - .7f, .06f, .46f), xm, y0 + yb - .16f, z0);
                Put("paintB", Box(w - .6f, top ? 1.3f : .9f, .14f), xm, y0 + yb + (top ? .9f : .7f), z0);
                int nz = JsRound(w / 1.1); for (int i = 1; i < nz; i++) Put("wood", Box(.16f, top ? 1.3f : .9f, .2f), xa + w * i / nz, y0 + yb + (top ? .9f : .7f), z0);
                float yb2 = yb + (top ? 1.9f : 1.5f);
                Put("paintG", Box(w, .66f, .5f), xm, y0 + yb2, z0); Put("gold", Box(w - .7f, .06f, .54f), xm, y0 + yb2 + .2f, z0); Put("gold", Box(w - .7f, .06f, .54f), xm, y0 + yb2 - .2f, z0);
                Put("paintB", Box(w + .6f, .2f, .74f), xm, y0 + yb2 + .43f, z0);
                Dougong(xa - .1f, xb + .1f, y0 + yb2 + .53f, z0);
                return yb2 + .53f + .66f;
            };
            float yc = bay(-3.3f, 3.3f, 6.5f, true); RoofAt(0, y0 + yc, z0, 9.4f, 3.8f, 1.75f, 5.6f, .55f);
            foreach (int s in new[] { -1, 1 }) { float ys = bay(s > 0 ? 3.3f : -8.0f, s > 0 ? 8.0f : -3.3f, 5.1f, false); RoofAt(s * 5.9f, y0 + ys, z0, 7.0f, 3.3f, 1.35f, 3.8f, .5f); }
            foreach (int f in new[] { -1, 1 }) { Put("plaque", Plane(2.7f, 1.25f), 0, y0 + 7.42f, z0 + f * .14f, f < 0 ? PI : 0, .1f); Put("gold", Box(2.9f, 1.45f, .06f), 0, y0 + 7.42f, z0 + f * .1f, 0, f * .1f); }
        }
        /// <summary>JS pine(): 黄山松式 —— 弯干 + 平展的枝 + 扁平松针团(底平顶圆)。离圆台中心 110 米外用简化松针团。</summary>
        static void Pine(float x, float y, float z, float hgt)
        {
            float lean = Rnd() * 6.28f, bend = .08f + Rnd() * .22f, r0 = .12f + hgt * .022f; const int segs = 6; bool near = Mathf.Sqrt(x * x + z * z) < 110;
            var P = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++) { float t = i / (float)segs; P[i] = new Vector3(x + Mathf.Cos(lean) * bend * hgt * t * t, y + hgt * t, z + Mathf.Sin(lean) * bend * hgt * t * t); }
            for (int i = 0; i < segs; i++) Limb("bark", P[i], P[i + 1], r0 * (1 - .78f * i / segs), r0 * (1 - .78f * (i + 1) / segs), 7);
            Action<float, float, float, float, float, float, float> pad = (cx, cy, cz, rx, ry, rz, yaw) =>
            {
                if (!near)
                {
                    var g = Ball(1, 9, 6, false);
                    for (int i = 0; i < g.V.Count; i++) { var v = g.V[i]; float f = .72f + .56f * (float)N2(v.x * 2.1 + cx, v.z * 2.1 + cz + v.y * 1.3); g.V[i] = new Vector3(v.x * f * rx, (v.y < 0 ? v.y * .3f : v.y) * f * ry * .8f, v.z * f * rz); }
                    BallNormals(g, 9, 6); Put("needle", g, cx, cy, cz, yaw); return;
                }
                int nL = 9 + (int)Math.Floor(Rnd() * 6); float cy_ = Mathf.Cos(yaw), sy_ = Mathf.Sin(yaw);
                for (int q = 0; q < nL; q++)
                {
                    float a = Rnd() * 6.2831853f, rr = Mathf.Sqrt(Rnd()) * .8f, lx = Mathf.Cos(a) * rr * rx, lz = Mathf.Sin(a) * rr * rz, ly = (Rnd() * .5f) * ry * (1 - rr * rr * .7f), sz = (.26f + Rnd() * .24f) * Mathf.Max(rx, rz) * (1.05f - rr * .45f);
                    var g = Ball(1, 7, 5, false);
                    for (int i = 0; i < g.V.Count; i++) { var v = g.V[i]; float f = .78f + .44f * (float)N2(v.x * 2.6 + cx + q, v.z * 2.6 + cz + v.y * 1.7); g.V[i] = new Vector3(v.x * f * sz, (v.y < 0 ? v.y * .22f : v.y * .42f) * f * sz, v.z * f * sz); }
                    BallNormals(g, 7, 5); Put("needle", g, cx + lx * cy_ + lz * sy_, cy + ly, cz - lx * sy_ + lz * cy_, Rnd() * 3);
                }
            };
            int tiers = 5 + (int)Math.Floor(Rnd() * 4);
            for (int k = 0; k < tiers; k++)
            {
                float t = .42f + .55f * k / (tiers - 1); int i = Math.Min(segs - 1, (int)Math.Floor(t * segs)); float f = t * segs - i; var b = Vector3.Lerp(P[i], P[i + 1], f);
                float a = lean + k * 2.4f + Rnd() * 1.2f, L = hgt * (.46f - .3f * t) * (.7f + Rnd() * .6f); var e = new Vector3(b.x + Mathf.Cos(a) * L, 0, b.z + Mathf.Sin(a) * L); e.y = b.y + L * (.12f + Rnd() * .12f);
                // JS 数组字面量从左到右求值: e[1] 的 rnd() 在 e[0] 之后、e[2] 之前, e[0]/e[2] 不含 rnd, 顺序等价
                Limb("bark", b, e, r0 * .32f * (1.2f - t), r0 * .1f, 5);
                pad(e.x, e.y + L * .08f, e.z, L * .78f, L * .3f, L * .6f, -a); if (Rnd() < .6f) pad(Lerpf(b.x, e.x, .5f), Lerpf(b.y, e.y, .5f) + L * .1f, Lerpf(b.z, e.z, .5f), L * .5f, L * .24f, L * .42f, -a + .6f);
            }
            var T = P[segs]; pad(T.x, T.y, T.z, hgt * .2f, hgt * .1f, hgt * .18f, Rnd() * 3);
        }
        /// <summary>JS huabiao(): 华表式石柱, 总高约 9 米, 底座半径不超过 1.1 米(游戏里的碰撞)。</summary>
        static void Huabiao(float x, float z)
        {
            Put("stone", Box(1.9f, .45f, 1.9f), x, .225f, z); Put("stone", Box(1.6f, .3f, 1.6f), x, .6f, z); Put("stone", Cyl(.62f, .78f, .5f, 8), x, 1.0f, z); Put("stone", Cyl(.44f, .54f, 6.4f, 16), x, 4.45f, z);
            Put("stone", Box(2.4f, .44f, .2f), x, 6.9f, z, Mathf.Atan2(x, z + 8)); Put("stone", Cyl(.7f, .46f, .32f, 16), x, 7.8f, z); Put("stone", Lathe(new float[,] { { 0, 0 }, { .34f, .05f }, { .4f, .34f }, { .22f, .62f }, { .1f, .86f }, { 0, 1.0f } }, 12), x, 7.96f, z);
        }

        // ---------------- 地形: JS hT() ----------------
        const double ZS = -4.6;      // 北侧建筑整体北移: 踏跺从圆台外沿(z=-44.6)起步
        const double S2z0 = -80.5 + ZS, S2rise = .15, S2run = .35; const int S2n = 170;
        static double Stair2Y(double z) { return 4.5 + Math.Min(S2n * S2rise, Math.Max(0, (S2z0 - z) / S2run * S2rise)); }
        public static double HT(double x, double z)
        {
            double r = Math.Sqrt(x * x + z * z), ax = Math.Abs(x), n = Fbm2(x * .01, z * .01);
            double rid = 1 - Math.Abs(2 * Fbm2(x * .022 + 9, z * .022 + 4) - 1), rid2 = 1 - Math.Abs(2 * Fbm2(x * .07 + 3, z * .07 + 8) - 1);
            double north = SStep(-50, -260, z) * SStep(-470, -330, z), fall = SStep(47, 88, r) * (1 - SStep(-25, -95, z));
            double wx = x + 34 * Fbm2(x * .008 + 5, z * .008), wz = z + 34 * Fbm2(x * .008, z * .008 + 7);
            double crag = Math.Pow(1 - Math.Abs(2 * Fbm2(wx * .03, wz * .03) - 1), 2.2), summit = .55 + .9 * Fbm2(x * .006 + 1, z * .006 + 2);
            double h = -4 + north * 175 * summit * (.45 + .55 * SStep(0, 130, ax)) - fall * 90 + (n - .5) * 34 * (.15 + north + fall * .5) + rid * 14 * (north + fall * .7) + rid2 * 4.5 * (north + fall)
                + crag * (north * 58 + fall * 20) + Fbm2(wx * .1 + 2, wz * .1 + 6) * 8 * (north + fall);
            { double band = 24, q = h / band, f = q - Math.Floor(q); h = Lerp(h, (Math.Floor(q) + SStep(.38, .62, f)) * band, .72 * Math.Max(north, fall * .8)); }
            h = Lerp(h, -1.0, SStep(53, 46, r));
            double zz = z - ZS;
            if (zz < -49 && zz > -84) h = Lerp(h, 4.2, SStep(37, 31, ax) * SStep(-49, -51, zz) * SStep(-84, -81, zz));
            if (zz < -80 && zz > -142) h = Lerp(h, Stair2Y(z) - .5, SStep(12, 6, ax));
            if (zz < -138 && zz > -172) h = Lerp(h, 29.6, SStep(26, 19, ax) * SStep(-138, -141, zz) * SStep(-172, -167, zz));
            return h;
        }

        // ================= 搭场景(JS "搭场景" 一节, 顺序照搬: rnd 的消耗顺序决定松树/远峰的位置) =================
        static void BuildParts()
        {
            Begin(7);
            const float R = 44; float zs = (float)ZS;
            // 广场: 圆台 R=44, 台帮条石, 台面环形铺地
            { var top = Circle(R, 128); Apply(top, RotX(-PI / 2)); Put("paving", top, 0, 0, 0);
              var wall = Cyl(R, R + .5f, 5, 128, 1, true); for (int i = 0; i < wall.UV.Count; i++) wall.UV[i] = new Vector2(wall.UV[i].x * 2 * PI * R, wall.UV[i].y * 5); Put("wallUv", wall, 0, -2.5f, 0);
              var lip = Cyl(R + .18f, R + .18f, .22f, 128, 1, true); Put("stone", lip, 0, -.13f, 0); }
            // 栏杆: 沿圆周每 2.4 米一根望柱, 南北各留口
            { float rr = R - .5f; int N = JsRound(2 * Math.PI * rr / 2.4);
              for (int i = 0; i < N; i++)
              {
                  float a0 = i / (float)N * 6.2831853f, a1 = (i + 1) / (float)N * 6.2831853f, ax = Mathf.Cos(a0) * rr, az = Mathf.Sin(a0) * rr, bx = Mathf.Cos(a1) * rr, bz = Mathf.Sin(a1) * rr;
                  if ((az > 0 && Mathf.Abs(ax) < 7.2f && Mathf.Abs(bx) < 7.2f) || (az < 0 && Mathf.Abs(ax) < 11.8f && Mathf.Abs(bx) < 11.8f)) continue; Balustrade(ax, az, bx, bz, 0);
              } }
            // 北踏跺(30 级)上二台, 垂带 + 栏
            { for (int i = 0; i < 30; i++) Put("step", Box(20, (i + 1) * .15f, .35f), 0, (i + 1) * .075f, -40 + zs - i * .35f - .175f);
              Put("step", Box(21.6f, .5f, 3.4f), 0, -.26f, -43.2f);
              float ang = Mathf.Atan2(4.5f, 10.5f), len = Mathf.Sqrt(4.5f * 4.5f + 10.5f * 10.5f);
              foreach (int s in new[] { -1, 1 })
              {
                  Put("stone", Box(.8f, .55f, len + .3f), s * 10.4f, 2.3f, -45.25f + zs, 0, ang); Put("stone", Box(.16f, .12f, len), s * 10.4f, 3.45f, -45.25f + zs, 0, ang);
                  for (int k = 0; k <= 5; k++) { float t = k / 5f; Put("stone", Box(.24f, 1.3f, .24f), s * 10.4f, t * 4.5f + .85f, -40 + zs - t * 10.5f); Put("stone", Lathe(Baluster, 10), s * 10.4f, t * 4.5f + 1.5f, -40 + zs - t * 10.5f); }
              } }
            // 二台(64×30) + 须弥座 + 牌楼
            Put("terrace", Box(64, 5.5f, 30), 0, 1.75f, -65.5f + zs); Put("stone", Box(64.5f, .24f, 30.5f), 0, 4.4f, -65.5f + zs); Put("stone", Box(64.24f, .16f, 30.24f), 0, 4.2f, -65.5f + zs); Put("stone", Box(64.5f, .5f, 30.5f), 0, -.6f, -65.5f + zs);
            foreach (int s in new[] { -1, 1 })
            {
                float zb = -50.9f + zs; for (int k = 0; k < 8; k++) Balustrade(s * (11.2f + k * 2.6f), zb, s * (11.2f + (k + 1) * 2.6f), zb, 4.5f); for (int k = 0; k < 12; k++) Balustrade(s * 32, zb - k * 2.45f, s * 32, zb - (k + 1) * 2.45f, 4.5f);
                Balustrade(s * 11.75f, -41.9f, s * 10.4f, -44.5f, 0);
            }
            Scaled(1.6f, 0, 4.5f, -59 + zs, () => Pailou(0, 0));
            // 上山长阶 + 远处大殿
            for (int i = 0; i < S2n; i++) Put("step", Box(10, .34f, .36f), 0, 4.5f + (i + 1) * .15f - .17f, (float)S2z0 - i * .35f - .175f);
            { float y = 30, z = -154 + zs; Put("terrace", Box(34, 2.2f, 20), 0, y - .1f, z); Put("wallRed", Box(26, 6.2f, 11), 0, y + 4.1f, z - .5f);
              for (int i = 0; i < 8; i++) foreach (int f in new[] { 1, -1 }) Put("wood", Cyl(.36f, .4f, 6.4f, 16), -12.6f + i * 3.6f, y + 4.2f, z + f * 7.2f);
              Put("paintG", Box(27.5f, .8f, .5f), 0, y + 7.0f, z + 7.2f); Put("paintG", Box(27.5f, .8f, .5f), 0, y + 7.0f, z - 7.2f); RoofAt(0, y + 7.5f, z, 33, 20, 5.6f, 19, 1.3f); }
            // 石灯、香炉、华表、下山踏跺
            foreach (float z in new[] { -32f, -22f, -12f, 12f, 22f, 32f }) foreach (int s in new[] { -1, 1 }) Lantern(s * 3.5f, z);
            { float z = -14; Put("stone", Cyl(1.7f, 1.85f, .5f, 32), 0, .25f, z); Put("stone", Cyl(1.3f, 1.5f, .3f, 32), 0, .65f, z);
              Put("bronze", Lathe(new float[,] { { 0, .55f }, { .55f, .6f }, { .95f, .95f }, { 1.05f, 1.4f }, { .98f, 1.8f }, { .86f, 1.95f }, { .98f, 2.02f }, { 1.02f, 2.12f }, { .9f, 2.14f }, { .86f, 2.02f } }, 32), 0, .55f, z);
              for (int i = 0; i < 3; i++) { float a = i * 2.094f + .5f; Put("bronze", Cyl(.16f, .1f, .75f, 10), Mathf.Cos(a) * .7f, 1.1f, z + Mathf.Sin(a) * .7f); }
              foreach (int s in new[] { -1, 1 }) Put("bronze", Box(.12f, .5f, .34f), s * 1.0f, 2.85f, z); }
            for (int i = 0; i < 8; i++) { float a = i * PI / 4 + .2f; Huabiao(Mathf.Cos(a) * 30, Mathf.Sin(a) * 30 - 8); }      // 位置同 ArenaEnv.Make("plaza") 的八根柱
            for (int i = 0; i < 60; i++) Put("step", Box(13, .34f, .36f), 0, -(i + 1) * .15f + .01f, 43.9f + i * .35f);
            // 山体: 780 米见方, 380 段
            { const float S = 780; const int seg = 380; var g = Plane(S, S, seg, seg); Apply(g, RotX(-PI / 2));
              for (int i = 0; i < g.V.Count; i++) { var v = g.V[i]; g.V[i] = new Vector3(v.x, (float)HT(v.x, v.z - 110), v.z - 110); }
              Normals(g); Put("terrain", g); }      // 种类 23(溪谷地表): 平处土草有枯有裸, 陡处自动转崖壁(原来是种类 5, 与远峰共用 "rock")
            // 远峰: 一圈石峰(石林式), 每座 = 主峰 + 两三根贴着的副峰
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * 6.2831853f + Rnd() * .25f, d = 420 + Rnd() * 520, H0 = 240 + Rnd() * 280, R0 = 110 + Rnd() * 110, cx = Mathf.Cos(a) * d, cz = Mathf.Sin(a) * d - 60; int nSub = 2 + (int)Math.Floor(Rnd() * 3);
                for (int j = 0; j <= nSub; j++)
                {
                    float sc = j == 0 ? 1 : .35f + Rnd() * .4f, hgt = H0 * (j == 0 ? 1 : .55f + Rnd() * .35f), rb = R0 * sc, oa = Rnd() * 6.28f, od = j == 0 ? 0 : R0 * (.45f + Rnd() * .3f);
                    var g = Cyl(1, 1, 1, 40, 30, true); float lx = (Rnd() - .5f) * .5f, lz = (Rnd() - .5f) * .5f, sd = i * 7.3f + j * 3.1f;
                    for (int k = 0; k < g.V.Count; k++)
                    {
                        var p = g.V[k]; double an = Math.Atan2(p.z, p.x), t0 = p.y + .5, ca = Math.Cos(an), sa = Math.Sin(an);
                        double t = Math.Min(1, t0 * (.82 + .36 * Fbm2(ca * 1.3 + sd, sa * 1.3))), st = Lerp(t, (Math.Floor(t * 5) + SStep(.3, .7, t * 5 - Math.Floor(t * 5))) / 5, .5);
                        double rad = rb * (.07 + .93 * Math.Pow(1 - st, 1.25)) * (.5 + .95 * Fbm2(ca * 2.2 + sd, sa * 2.2 + t * 3.4)) * (1 + .16 * Math.Sin(an * 5 + sd) + .08 * Math.Sin(an * 13 + t * 9));
                        g.V[k] = new Vector3((float)(ca * rad + lx * t * rb), (float)((t - .5) * hgt), (float)(sa * rad + lz * t * rb));
                    }
                    Normals(g); WeldSeam(g, 0, 31, 40); Put("rock", g, cx + Mathf.Cos(oa) * od, hgt / 2 - 130, cz + Mathf.Sin(oa) * od);
                }
            }
            // 松: 只长在山坡和崖边, 不长在石台上
            { int n = 0; for (int k = 0; k < 20000 && n < 280; k++)
              {
                  float x = (Rnd() - .5f) * 360, z = -260 + Rnd() * 330, r = Mathf.Sqrt(x * x + z * z), ax = Mathf.Abs(x);
                  float zz = z - zs; if (r < 49 || (ax < 35 && zz < -40 && zz > -86) || (ax < 13 && zz < -80 && zz > -144) || (ax < 28 && zz < -136 && zz > -176)) continue;
                  double y = HT(x, z), sl = Math.Sqrt(Math.Pow(HT(x + 1, z) - HT(x - 1, z), 2) + Math.Pow(HT(x, z + 1) - HT(x, z - 1), 2)); if (y < -30 || sl > 1.3) continue;
                  float py = (float)Math.Min(Math.Min(Math.Min(y, HT(x + 1.5, z)), Math.Min(HT(x - 1.5, z), HT(x, z + 1.5))), HT(x, z - 1.5)) - .4f;
                  Pine(x, py, z, 5 + Rnd() * Rnd() * 14); n++;
              } }
            foreach (var w in new[] { new Vector3(-50.5f, 10, 15), new Vector3(51, -12, 13), new Vector3(-49, -27, 11), new Vector3(47.5f, 22, 12) }) Pine(w.x, (float)Math.Min(HT(w.x, w.y), -1) - .5f, w.y, w.z);      // 崖边的迎客松
        }

        static void EnsureMeshes()
        {
            bool ok = _meshes != null && _sea != null && _mist != null; if (ok) foreach (var kv in _meshes) if (kv.Value == null) { ok = false; break; }
            if (ok) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            BuildParts(); _meshes = End("shanmen_", out int nv);
            // 云海: JS sea = PlaneGeometry(5000, 5000, 220, 220).rotateX(-π/2), y = -42(起伏在着色器里)
            { var g = Plane(5000, 5000, 220, 220); Apply(g, RotX(-PI / 2)); _sea = ToMesh("shanmen_sea", g.V, g.N, g.UV, g.T); }
            // 山岚: 六片横在山腰的薄云带(JS mistMat 那几片)
            {
                var all = new Geo();
                foreach (var q in new[] { new[] { -40f, 22, -105, 420, 50 }, new[] { 60f, 52, -170, 520, 70 }, new[] { -80f, 86, -250, 640, 90 }, new[] { 0f, -18, 95, 700, 60 }, new[] { 170f, 4, -40, 300, 60 }, new[] { -170f, 0, -30, 300, 60 } })
                {
                    var g = Plane(q[3], q[4]); Apply(g, Matrix4x4.Translate(new Vector3(q[0], q[1], q[2])) * RotY(Mathf.Abs(q[0]) > 150 ? PI / 2 : 0));
                    int b = all.V.Count; all.V.AddRange(g.V); all.N.AddRange(g.N); all.UV.AddRange(g.UV); foreach (var i in g.T) all.T.Add(i + b);
                }
                _mist = ToMesh("shanmen_mist", all.V, all.N, all.UV, all.T);
            }
            Debug.Log("[ShanmenModel] parts=" + _meshes.Count + " verts=" + nv + " in " + sw.ElapsedMilliseconds + "ms");
        }

        // ---------------- 材质表(JS 的 M): kind, 底色(sRGB hex), blk, bump, 双面 ----------------
        static readonly Dictionary<string, MatDef> M = new Dictionary<string, MatDef>
        {
            ["paving"] = new MatDef(1, 0x8c867d), ["wallUv"] = new MatDef(8, 0x736f68, 1.3f, .5f, 2), ["terrace"] = new MatDef(2, 0x76726b, 1.2f, .55f, 2),
            ["step"] = new MatDef(2, 0x7f7b74, 1.8f, 100), ["stone"] = new MatDef(0, 0x7e7a72), ["iron"] = new MatDef(6, 0x2a2622),
            ["tile"] = new MatDef(3, 0x1b4040, bump: 1.2f, two: true), ["ridge"] = new MatDef(4, 0x1a3b3b), ["wood"] = new MatDef(4, 0x5c1710), ["wallRed"] = new MatDef(4, 0x7a251a),
            ["paintG"] = new MatDef(11, 0x22483e), ["paintB"] = new MatDef(11, 0x1e3357), ["gold"] = new MatDef(6, 0xc79a3a), ["bronze"] = new MatDef(6, 0x4a3a22),
            ["rock"] = new MatDef(5, 0x625c53, bump: 1.3f), ["terrain"] = new MatDef(23, 0x625c53, bump: 1.3f), ["bark"] = new MatDef(0, 0x3a2a1e), ["needle"] = new MatDef(7, 0x24471c, bump: 1),
            ["plaque"] = new MatDef(9, 0xffffff), ["glow"] = new MatDef(10, 0xffffff),
        };
        static Dictionary<string, Material> _mats; static Material _seaMat, _mistMat;
        static Material Mat(string key)
        {
            if (_mats == null) _mats = new Dictionary<string, Material>();
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            var d = M.TryGetValue(key, out var dd) ? dd : new MatDef(0, 0x808080);
            m = SurfMat("shanmen_" + key, d); if (m == null) return null;
            if (key == "glow") m.SetVector("_Base", new Vector4(1.6f, 1.0f, .45f, 1));
            if (key == "plaque") { m.SetTexture("_MainTex", PlaqueTex()); m.SetFloat("_Rough", .45f); m.SetFloat("_Metal", .2f); }
            _mats[key] = m; return m;
        }

        /// <summary>给 plaza 场景根挂上山门全部画面(各材质一个 Mesh) + 云海 + 山岚; 相机远裁剪面拉到 3000 米(远峰在 400~950 米外)。</summary>
        public static void Build(Transform root)
        {
            if (Shader.Find("Qingyun/Surf") == null) { Debug.LogWarning("[ShanmenModel] Qingyun/Surf 着色器缺失"); return; }
            EnsureMeshes();
            var g0 = new GameObject("shanmen"); g0.transform.SetParent(root, false);
            foreach (var kv in _meshes)
            {
                var go = new GameObject(kv.Key); go.transform.SetParent(g0.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = kv.Value; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Mat(kv.Key);
                mr.shadowCastingMode = kv.Key == "glow" ? ShadowCastingMode.Off : ShadowCastingMode.On; mr.receiveShadows = kv.Key != "glow";
                mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            if (_seaMat == null) { var s = Shader.Find("Qingyun/ShanmenSea"); if (s != null) _seaMat = new Material(s) { name = "shanmen_sea" }; }
            if (_mistMat == null) { var s = Shader.Find("Qingyun/ShanmenMist"); if (s != null) _mistMat = new Material(s) { name = "shanmen_mist" }; }
            if (_seaMat != null) { var go = new GameObject("sea"); go.transform.SetParent(g0.transform, false); go.transform.localPosition = new Vector3(0, -42, 0); go.AddComponent<MeshFilter>().sharedMesh = _sea; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = _seaMat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; }
            if (_mistMat != null) { var go = new GameObject("mist"); go.transform.SetParent(g0.transform, false); go.AddComponent<MeshFilter>().sharedMesh = _mist; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = _mistMat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; }
            g0.AddComponent<FarClip>();
        }

        /// <summary>
        /// 山坡上的草(成丛成片, NatureKit 实例化)与崖脚落石; 只是外观(广场 / 二台 / 长阶 / 大殿台基 / 下山踏跺都避开, 高度取 HT 与山体网格同源)。
        /// 天光沿用 ShanmenDay 的白昼全局量。
        /// </summary>
        public static void Dress(Transform root)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var fx = NatureDress.Begin(root, 4404, "shanmen", new Vector4(.8f, .6f, 1.4f, 3.5f));
            Func<float, float, float> hT = (x, z) => (float)HT(x, z); float zs = (float)ZS;
            bool Free(float x, float z, float m)
            {      // 石台 / 台阶 / 大殿台基(同松树的避让) + 下山踏跺
                float r = Mathf.Sqrt(x * x + z * z), ax = Mathf.Abs(x), zz = z - zs;
                if (r < 47 + m || (ax < 35 + m && zz < -38 && zz > -88) || (ax < 13 + m && zz < -78 && zz > -146) || (ax < 28 + m && zz < -134 && zz > -178)) return false;
                if (ax < 8.5f + m && z > 40 && z < 68) return false;
                return hT(x, z) > -28;
            }
            NatureDress.Props(fx, root, 4405, kit =>
            {      // 崖脚、坡脚的落石: 只摆在中等坡度上, 按脚下最低处沉下去
                int n = 0; for (int k = 0; k < 4000 && n < 46; k++)
                {
                    float x = (Rnd() - .5f) * 300, z = -230 + Rnd() * 300; if (!Free(x, z, 4)) continue;
                    float gx = hT(x + 1, z) - hT(x - 1, z), gz = hT(x, z + 1) - hT(x, z - 1), ny = 1 / Mathf.Sqrt(1 + (gx * gx + gz * gz) / 4); if (ny < .55f || ny > .9f) continue;
                    float s = 1.2f + Rnd() * Rnd() * 4.5f; kit.RockOnSlope(hT, x, z, s, .75f, s > 3 ? "crag" : "boulder"); n++;
                }
            });
            var gi = NatureDress.Grass(fx, 150000, -175, -255, 175, 90, hT, (x, z) => Free(x, z, 1), .8f, .045f, .44f);
            Debug.Log("[ShanmenModel] dress grass=" + gi.Max + " ms=" + sw.ElapsedMilliseconds);
        }

        class FarClip : MonoBehaviour
        {
            Camera _cam; float _was;
            void OnEnable() { _cam = Camera.main; if (_cam != null) { _was = _cam.farClipPlane; _cam.farClipPlane = Mathf.Max(_was, 3000f); } }
            void OnDestroy() { if (_cam != null && _was > 0) _cam.farClipPlane = _was; }
        }
    }
}
