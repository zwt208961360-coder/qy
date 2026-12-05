using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Qingyun.Game.BuildKit;
using N = Qingyun.Game.NatureKit;

namespace Qingyun.Game
{
    /// <summary>
    /// 自然效果演示台(Tools/WebLab/nature.js 的 1:1 移植, 对照截图用): 山溪从崖上跌下成瀑 → 潭 → 石滩(急流, 绕石) → 缓流 → 石桥下流走; 西岸带院墙的小院(石渠排水、台阶、积叶); 银杏与枫。
    /// 入口: AutoShot 命令 nature [on|off|view a..m|time 秒|off]。打开时隐藏当前场景的全部渲染器(同草甸展台 MeadowScene), 建一个独立的根; 镜头用 nature view 或 webcam(网页坐标)。
    /// 效果都在 NatureKit(流水 / 瀑布 / 风场 / 树 / 落叶 / 草), 这里只有这个场景的地形与摆放。数值、调用顺序与 nature.js 相同(网页的 Math.random 换成固定种子)。
    /// 档位: 网页默认 tier('mid') —— 草 12 万、树冠 72%、飘落叶 6000、CPU 落叶 1200、水珠 400、水雾 24。
    /// </summary>
    public static class NatureScene
    {
        // ---------------- 三条水的中心线: [x, z, 水面高, 半宽, 中心水深] ----------------
        const float Q = 1.2f;
        static N.PP[] UP, LOW, CH;
        static readonly float[][] ROCKS = { new[] { 4.0f, 2.2f, .5f }, new[] { 5.7f, 4.6f, .65f }, new[] { 4.9f, 7.6f, .45f }, new[] { 3.4f, 10.4f, .55f }, new[] { 1.2f, -5.2f, .7f }, new[] { 2.4f, 13.6f, .4f } };
        static readonly float FX0 = 0, FY = 14, FZ = -25, FDX = 0, FDZ = 1, FV0 = 2.4f, FW = 2.6f, FH = 14;      // 瀑布 FALL
        public static readonly Dictionary<string, float[]> VIEWS = new Dictionary<string, float[]>
        {
            ["a"] = new[] { 30, 13, 44, -3, 2, -6, 45f }, ["b"] = new[] { 9, 2.0f, 3, 0, 4.5f, -21, 52 }, ["c"] = new[] { 9.5f, 1.0f, 9.5f, 3.8f, -.9f, 4, 45 }, ["d"] = new[] { -12.5f, 2.7f, 15, -25, 1.0f, 1, 52 },
            ["e"] = new[] { 7, 1.2f, 36, -3, -.4f, 20, 45f }, ["f"] = new[] { -8.5f, 1.0f, 20.5f, -6.5f, -.2f, 16.2f, 42 }, ["g"] = new[] { -20, 2.2f, 22, -11, 6.5f, 21, 50f }, ["h"] = new[] { 14, 3.5f, -2, 2, -.5f, -13, 45f },
            ["i"] = new[] { 10, 1.7f, 29, 17, .2f, 19, 50f }, ["j"] = new[] { 8, 2.6f, -8, -6, 7, -24, 52f }, ["k"] = new[] { 13, 1.5f, 11, 8.4f, -.3f, 6, 48 }, ["l"] = new[] { -3.5f, 1.5f, 10.5f, -7.5f, .2f, 17, 50f }, ["m"] = new[] { 4.5f, 1.7f, -6, 9.5f, 4.2f, -11, 55f },
        };

        static float F(double v) { return (float)v; }
        static float CliffZ(float x) { return F(-23.4 + 7 * (Fbm2(x * .06 + 3, 1.7) - Fbm2(3, 1.7))); }
        static float Chan(N.PP[] P, float x, float z)
        {      // 河道断面: 抛物线河床 → 岸坡 → 远处并入起伏的地面(四周隆起成谷)
            var q = N.Nearest(P, x, z); float d = q.d, bed = F((Fbm2(x * .9, z * .9) - .5) * .12);
            float prof = d < q.hw ? q.y - q.dp * (1 - (d / q.hw) * (d / q.hw)) + bed : q.y + .55f * F(SStep(0, 1.6, d - q.hw)) + bed;
            float rim = F(SStep(46, 74, Math.Sqrt(x * x + (z - 4) * (z - 4))) * 18 * (.6 + .8 * Fbm2(x * .02 + 4, z * .02)));
            float bas = F(q.y + .9 + (Fbm2(x * .035 + 9, z * .035 + 2) - .35) * 3.2 * SStep(2, 14, d - q.hw) + (Fbm2(x * .15, z * .15) - .5) * .5 + rim);
            return Lerpf(prof, bas, F(SStep(q.hw + .8, q.hw + 5, d)));
        }
        public static float HT(float x, float z)
        {
            float zc = CliffZ(x) + F((Fbm2(x * .4 + 1, z * .4) - .5) * 1.2), ct = F(SStep(zc + .6, zc - 1.8, z));
            float h = ct <= 0 ? Chan(LOW, x, z) : (ct >= 1 ? Chan(UP, x, z) : Lerpf(Chan(LOW, x, z), Chan(UP, x, z), ct));
            h = Lerpf(.3f, h, F(SStep(0, 5, Math.Max(Math.Abs(x + 21) - 10.6, Math.Abs(z - 5) - 10.6))));      // 小院周围平整
            if (x > -32 && x < -3 && z > 13 && z < 19) { var c = N.Nearest(CH, x, z); if (c.d < .45f && !c.cap) h = Mathf.Min(h, c.y - .14f); }      // 石渠的沟槽
            return h;
        }
        static bool OffRoad(float x, float z, float m = .3f) { return N.RoadDist(x, z) > m && N.BeachDist(x, z) > m * .5f; }

        // ---------------- 状态 ----------------
        class State
        {
            public GameObject Root; public Driver Drv; public readonly List<Renderer> HiddenR = new List<Renderer>(); public readonly List<Canvas> HiddenC = new List<Canvas>();
            public Dictionary<string, Vector4> Saved; public Material Sky, SavedSky; public Light Sun, SavedSun; public bool SunSet;
            public readonly List<UnityEngine.Object> Objs = new List<UnityEngine.Object>();
        }
        static State _s;
        public static bool On { get { return _s != null; } }
        public static float? FixedTime;

        /// <summary>AutoShot: nature | nature off | nature view a..m | nature time 秒|off | nature tier low|mid|high</summary>
        public static string Command(string[] a)
        {
            string sub = a.Length > 1 ? a[1] : "on";
            if (sub == "off") { Hide(); return "nature off | "; }
            if (sub == "time") { FixedTime = a.Length > 2 && a[2] != "off" ? float.Parse(a[2]) : (float?)null; return "nature time " + FixedTime + " | "; }
            if (sub == "view")
            {
                if (!VIEWS.TryGetValue(a.Length > 2 ? a[2] : "a", out var v)) return "nature view ? | ";
                AutoShot.CamAt = true; AutoShot.CamAtP = new Vector3(v[0], v[1], -v[2]); AutoShot.CamAtT = new Vector3(v[3], v[4], -v[5]); AutoShot.CamAtFov = v[6]; return "nature view " + a[2] + " | ";
            }
            if (sub == "tier" && _s != null) { _s.Drv.Tier(a.Length > 2 ? a[2] : "mid"); return "nature tier " + a[2] + " | "; }
            if (sub == "info" && _s != null) { var d = _s.Drv; return "nature leaves air=" + d.LS[0].Air + "/" + d.LS[1].Air + " idle=" + d.LS[0].Idle + "/" + d.LS[1].Idle + " grass=" + d.Grass.Count + " canopy=" + d.CanG.Count + "+" + d.CanM.Count + " | "; }
            if (_s == null) { var sw = System.Diagnostics.Stopwatch.StartNew(); Show(); return "nature built in " + sw.ElapsedMilliseconds + "ms | "; }
            return "nature already on | ";
        }

        internal static Material Wet(Material m, float pebble = 0, float moss = 1, float puddle = 0, float litter = 0)
        {      // fx.js wetExt(m, { pebble, moss, puddle, litter }): 近水(河床卵石 / 水线湿痕 / 青苔 / 积水)+ 地上积叶
            m.EnableKeyword("QY_WET"); m.SetFloat("_Pebble", pebble); m.SetFloat("_Moss", moss); m.SetFloat("_Puddle", puddle); m.SetFloat("_Litter", litter); return m;
        }

        static void Show()
        {
            var s = _s = new State(); var sw = System.Diagnostics.Stopwatch.StartNew(); string tlog = "";
            s.Saved = MeadowKit.SaveGlobals();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.enabled) { s.HiddenR.Add(r); r.enabled = false; }
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.enabled) { s.HiddenC.Add(c); c.enabled = false; }
            s.Root = new GameObject("NatureScene"); var tr = s.Root.transform;

            // 天光: 与网页 kit.js 的 U 默认值(= 山门白昼)相同
            var day = ShanmenDay.Params(); MeadowKit.ApplyDay(day);
            var sunGo = new GameObject("natSun"); sunGo.transform.SetParent(tr, false); var sun = s.Sun = sunGo.AddComponent<Light>(); sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.LookRotation(-day.Sun.normalized, Vector3.up); sun.color = new Color(1f, 0.92f, 0.8f); sun.intensity = 1.3f; sun.shadows = LightShadows.Soft; sun.shadowBias = 0.06f; sun.shadowNormalBias = 0.5f;
            s.SavedSun = RenderSettings.sun; s.SunSet = true; RenderSettings.sun = sun;
            s.SavedSky = RenderSettings.skybox; s.Sky = BuildKit.KitSky(new Color(1.15f, 1.1155f, 1.058f), new Color(0.6f, 0.66f, 0.77f), 0f); if (s.Sky != null) RenderSettings.skybox = s.Sky;
            N.ResetMR(20261206);

            // ---------------- 中心线 / 路与滩 ----------------
            UP = N.MakePath(new[] { new[] { 4f, -70, 15.3f, 1.8f, .4f }, new[] { -1f, -55, 14.8f, 2.0f, .4f }, new[] { 2f, -41, 14.35f, 1.8f, .35f }, new[] { .5f, -31, 14.1f, 1.6f, .3f }, new[] { 0f, -25, 14, 1.5f, .25f } });
            LOW = N.MakePath(new[] { new[] { 0f, -22.5f, 0, 5, 1.5f }, new[] { 0f, -14, 0, 8, 2.2f }, new[] { .5f, -8, 0, 6, 1.6f }, new[] { 2f, -3.5f, -.02f, 2.4f, .5f }, new[] { 4.5f, 1, -.25f, 1.7f, .28f }, new[] { 5.5f, 6, -.75f, 2.2f, .25f }, new[] { 3f, 11.5f, -1.15f, 2.6f, .35f },
                new[] { -1f, 17, -1.3f, 4.6f, .9f }, new[] { -3f, 23, -1.32f, 3.6f, .8f }, new[] { -1.5f, 30, -1.4f, 2.4f, .45f }, new[] { 3f, 40, -1.9f, 2.2f, .35f }, new[] { 6f, 56, -2.6f, 2.2f, .4f }, new[] { 6f, 72, -3.2f, 2.2f, .4f } });
            CH = N.MakePath(new[] { new[] { -30.4f, 15.6f, .5f, .11f, .05f }, new[] { -12f, 15.6f, .44f, .11f, .05f }, new[] { -9f, 16.1f, .2f, .11f, .05f }, new[] { -4.7f, 17.1f, -.3f, .11f, .05f } });
            N.Road.Clear(); N.RoadW.Clear(); N.Beach.Clear(); N.Rocks.Clear();
            N.AddRoad(0, 1.0f, .85f, -9.4f, 5.5f, -8.2f, 10, -6.9f, 15, -7.3f, 20, -10.6f, 23.6f, -14.5f, 24.6f);
            N.AddRoad(0, 1.2f, .9f, 3.4f, 24, 8, 24.5f, 13, 22, 18, 17, 23, 10, 27, 2, 31, -6);
            N.AddRoad(1, .75f, 1, 13, 22, 14, 17, 12.8f, 12, 10.6f, 8.6f);
            N.AddBeach(8.6f, 7, 1.7f, 4.4f); N.ApplyRoads();
            foreach (var r in ROCKS) N.Rocks.Add(new Vector4(r[0], r[1], r[2], 0));

            // ---------------- 搭场景(BuildKit, web 空间) ----------------
            Begin(7);
            { var g = Plane(144, 144, 288, 288); Apply(g, RotX(-PI / 2)); for (int i = 0; i < g.V.Count; i++) { var p = g.V[i]; g.V[i] = new Vector3(p.x, HT(p.x, p.z), p.z); } Normals(g); Put("rock", g); }
            tlog += " terrain " + sw.ElapsedMilliseconds;
            for (int i = 0; i < 16; i++) { float a = i / 16f * 6.2831853f + Rnd() * .3f, pd = 170 + Rnd() * 90, rb = 90 + Rnd() * 70; Peak("far", Mathf.Cos(a) * pd, -14, Mathf.Sin(a) * pd, rb, rb * (.28f + Rnd() * .12f), i * 3.7f); }
            void Rock(float x, float y, float z, float r, float sq = .7f, string mk = "stoneR")
            {      // 一块石头: 圆球按噪声捏出棱角, 压扁
                var g = Ball(1, 18, 13, false); float sd = Rnd() * 50;
                for (int i = 0; i < g.V.Count; i++) { var v = g.V[i]; float f = .7f + .6f * F(Fbm2(v.x * 1.3 + sd + v.y, v.z * 1.3 + v.y * .7 + sd)); g.V[i] = new Vector3(v.x * f * r, v.y * f * r * sq, v.z * f * r); }
                Normals(g); Put(mk, g, x, y, z, Rnd() * 6);
            }
            foreach (var r in ROCKS) Rock(r[0], N.Nearest(LOW, r[0], r[1]).y - .08f, r[1], r[2] * 1.12f);
            for (int i = 0; i < 70; i++)
            {      // 岸边与滩上的石头
                var a = LOW[(int)Mathf.Floor(Rnd() * (LOW.Length - 40))]; float sg = Rnd() < .5f ? -1 : 1, L = sg * (a.hw + (Rnd() - .35f) * 1.6f), x = a.x - a.tz * L, z = a.z + a.tx * L, rr = .25f + Rnd() * Rnd() * 1.1f;
                if (OffRoad(x, z, rr + .3f)) Rock(x, HT(x, z) + .05f, z, rr);
            }
            foreach (var c in new[] { new[] { -3.6f, -21.6f, 1.5f }, new[] { 3.9f, -21.2f, 1.8f }, new[] { -5.5f, -19.5f, 1.0f }, new[] { 5.6f, -18.6f, .9f }, new[] { 1.6f, -22.6f, .8f } }) Rock(c[0], HT(c[0], c[1]) + .3f, c[1], c[2], .8f, "cliffR");      // 崖脚的大石
            for (int i = 0; i < 26; i++) { float x = (Rnd() - .5f) * 60, z = CliffZ(x) + 1.5f + Rnd() * 3; Rock(x, HT(x, z), z, .4f + Rnd() * 1.2f, .7f, "cliffR"); }      // 崖下的崩积石
            // 小院: 台基 + 铺地 + 西 / 北两面院墙(墙帽) + 东侧四级台阶 + 树池
            Put("plinth", Box(20.4f, .6f, 20.4f), -21, .3f, 5); Put("pave", Box(20, .12f, 20), -21, .84f, 5);
            Put("wall", Box(.6f, 2.7f, 20.6f), -31, 2.25f, 4.7f); Put("wall", Box(17.3f, 2.7f, .6f), -22.35f, 2.25f, -5); Put("tile", Box(.95f, .26f, 20.9f), -31, 3.72f, 4.7f); Put("tile", Box(17.6f, .26f, .95f), -22.35f, 3.72f, -5);
            for (int k = 0; k < 4; k++) Put("step", Box(.4f, .75f - k * .15f, 8), -10.8f + k * .4f, (.75f - k * .15f) / 2, 5);
            for (int i = 0; i < 10; i++) { float a = i / 10f * 6.2831853f; Put("stone", Box(.5f, .22f, .24f), -21 + Mathf.Cos(a) * .85f, 1.0f, 5 + Mathf.Sin(a) * .85f, -a + PI / 2); }
            Lantern(-13, -3, .9f); Lantern(-13, 13, .9f);
            // 石渠: 底石 + 两道帮石, 出水口下垫两块石
            for (int i = 1; i < CH.Length; i++)
            {
                var a = CH[i - 1]; var b = CH[i]; float nx = -a.tz, nz = a.tx;
                Bar("stone", new Vector3(a.x, a.y - .1f, a.z), new Vector3(b.x, b.y - .1f, b.z), .46f, .1f);
                foreach (float sg in new[] { -1f, 1f }) Bar("stone", new Vector3(a.x + nx * sg * .18f, a.y + .01f, a.z + nz * sg * .18f), new Vector3(b.x + nx * sg * .18f, b.y + .01f, b.z + nz * sg * .18f), .12f, .2f);
            }
            Put("stone", Box(.5f, 1.1f, .5f), -5.6f, -.95f, 16.85f, .25f); Put("stone", Box(.6f, .7f, .6f), -7.2f, -.3f, 16.5f, .25f);
            {      // 石桥: 两岸桥台 + 一圈拱石 + 桥面 + 望柱栏板
                float cx = -3, z = 24, a = 3.7f, b = 1.55f;
                for (int i = 0; i < 14; i++) { float th = PI * (i + .5f) / 14; Put("stone", Box(.82f, .42f, 2.6f), cx + a * Mathf.Cos(th), -1.25f + b * Mathf.Sin(th), z, 0, 0, Mathf.Atan2(b * Mathf.Cos(th), -a * Mathf.Sin(th))); }
                Put("stone", Box(13.2f, .3f, 2.6f), cx, .4f, z); Put("stone", Box(3, 2.4f, 2.6f), cx - 5.1f, -.85f, z); Put("stone", Box(3, 2.4f, 2.6f), cx + 5.1f, -.85f, z); Put("stone", Box(7.6f, .3f, 2.5f), cx, .12f, z);
                for (int k = 0; k < 5; k++) foreach (float sg in new[] { -1.15f, 1.15f }) Balustrade(-9.6f + k * 2.64f, z + sg, -9.6f + (k + 1) * 2.64f, z + sg, .55f);
            }
            // 树: 银杏三棵(院里、桥头、崖上), 枫三棵(潭边两棵、东岸一棵)
            var LG = new N.LeafSet(); var LM = new N.LeafSet();
            N.Tree("ginkgo", -21, .9f, 5, 12.5f, LG); N.Tree("ginkgo", -10.5f, HT(-10.5f, 21) - .2f, 21, 11, LG); N.Tree("ginkgo", 7, HT(7, -32) - .2f, -32, 10, LG);
            N.Tree("maple", 9.5f, HT(9.5f, -11) - .2f, -11, 8.5f, LM); N.Tree("maple", -10, HT(-10, -10) - .2f, -10, 7.5f, LM); N.Tree("maple", 9, HT(9, 13) - .2f, 13, 8, LM);
            foreach (var b in LG.Blobs) b.col = new Vector3(.5f, .36f, .06f); foreach (var b in LM.Blobs) b.col = new Vector3(.36f, .09f, .035f);
            tlog += " model " + sw.ElapsedMilliseconds;

            // ---------------- 烘焙 ----------------
            var SURFS = new List<N.Surf> { new N.Surf { x0 = -31, x1 = -11, z0 = -5, z1 = 15, y = .9f }, new N.Surf { x0 = -31.35f, x1 = -30.65f, z0 = -5.35f, z1 = 15, y = 3.85f, col = new Vector3(.1f, .11f, .12f) },
                new N.Surf { x0 = -31.35f, x1 = -13.7f, z0 = -5.35f, z1 = -4.65f, y = 3.85f, col = new Vector3(.1f, .11f, .12f) }, new N.Surf { x0 = -9.6f, x1 = 3.6f, z0 = 22.7f, z1 = 25.3f, y = .55f } };
            for (int k = 0; k < 4; k++) SURFS.Add(new N.Surf { x0 = -11 + k * .4f, x1 = -10.6f + k * .4f, z0 = 1, z1 = 9, y = .75f - k * .15f });
            var TRAPS = new List<float[]> { new[] { -30.65f, -4.65f, -30.65f, 15, 1, 0 }, new[] { -30.65f, -4.65f, -13.7f, -4.65f, 0, 1 }, new[] { -30.65f, -4.65f, -30.65f, 0, 1, 0 }, new[] { -30.65f, -4.65f, -26, -4.65f, 0, 1 }, new[] { -9.4f, 1, -9.4f, 9, 1, 0 } };
            for (int k = 0; k < 3; k++) TRAPS.Add(new[] { -10.6f + k * .4f, 1, -10.6f + k * .4f, 9, 1, 0 });
            var blobs = new List<N.Blob>(LG.Blobs); blobs.AddRange(LM.Blobs);
            var G = N.Bake(0, 0, 128, 256, HT, new List<N.Path> { new N.Path { P = LOW, Q = Q }, new N.Path { P = UP, Q = Q }, new N.Path { P = CH, Q = .02f, Margin = 0 } }, SURFS, blobs,
                (x, z, h, sl) => sl > .9f ? new Vector3(.2f, .19f, .17f) : new Vector3(.1f, .14f, .05f));
            s.Objs.Add(G.A); s.Objs.Add(G.B); N.ApplyRocks();
            tlog += " bake " + sw.ElapsedMilliseconds;

            // ---------------- 材质 ----------------
            Material SM(string k, int kind, int hex, float bx = 1.2f, float by = .4f, float bump = 1.5f) { var m = SurfMat("nat_" + k, new MatDef(kind, hex, bx, by, bump)); s.Objs.Add(m); return m; }
            var M = new Dictionary<string, Material>
            {
                ["rock"] = Wet(SM("rock", 23, 0x625c53, bump: 1.3f), pebble: 1, litter: 1), ["cliffR"] = Wet(SM("cliffR", 24, 0x6a655c, bump: 2.2f)), ["far"] = SM("far", 5, 0x625c53, bump: 1), ["stoneR"] = Wet(SM("stoneR", 24, 0x86807a, bump: 2)), ["stone"] = Wet(SM("stone", 0, 0x7e7a72)),
                ["plinth"] = Wet(SM("plinth", 2, 0x76726b, 1.2f, .3f, 2)), ["pave"] = Wet(SM("pave", 2, 0x85807a, .9f, .6f), puddle: 1, moss: 0, litter: 1), ["step"] = Wet(SM("step", 2, 0x7f7b74, 1.8f, 100), litter: 1),
                ["wall"] = SM("wall", 16, 0xcfc8b8, 0, .5f), ["tile"] = SM("tile", 0, 0x2a2f33), ["barkG"] = SM("barkG", 0, 0x5a5146), ["barkM"] = SM("barkM", 0, 0x3d2f26), ["glow"] = SM("glow", 10, 0xffffff),
            };
            M["glow"].SetVector("_Base", new Vector4(1.6f, 1.0f, .45f, 1));
            var meshes = End("nat_", out int nv);
            foreach (var kv in meshes)
            {
                var go = new GameObject(kv.Key); go.transform.SetParent(tr, false); go.AddComponent<MeshFilter>().sharedMesh = kv.Value; s.Objs.Add(kv.Value);
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = M.TryGetValue(kv.Key, out var mm) ? mm : M["stone"]; mr.shadowCastingMode = kv.Key == "far" ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }

            // ---------------- 水 ----------------
            var wsh = Shader.Find("Qingyun/NatWater");
            Material WM(string kw, int q) { var m = new Material(wsh) { name = "nat_water" + kw }; m.EnableKeyword(kw); m.renderQueue = q; s.Objs.Add(m); return m; }
            void Obj(string name, Mesh mesh, Material mat) { var go = new GameObject(name); go.transform.SetParent(tr, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; s.Objs.Add(mesh); }
            var wmat = WM("_W_STREAM", 3002);
            Obj("streamUp", N.MakeStream(UP, HT, Q), wmat); Obj("streamLow", N.MakeStream(LOW, HT, Q), wmat); Obj("channel", N.MakeStream(CH, null, 0, .05f, 1.1f, 0, 4), wmat);
            var last = CH[CH.Length - 1]; float spX = -4.7f, spY = -.3f, spZ = 17.1f, spDx = last.tx, spDz = last.tz;
            N.FallA0 = new Vector4(FX0 + FDX * FV0 * 1.69f, FZ + FDZ * FV0 * 1.69f, 2.6f, 1); N.FallA1 = new Vector4(spX + spDx * .5f, spZ + spDz * .5f, .45f, .7f); N.ApplyRocks();
            void Fall(string name, float x, float y, float z, float dx, float dz, float v0, float w, float H, float seed, float dens)
            {
                var m = WM("_W_FALL", 3003); var mesh = N.MakeFall(x, y, z, dx, dz, v0, w, H, out float Tf); m.SetFloat("_Seed", seed); m.SetFloat("_Tf", Tf); m.SetFloat("_Dens", dens); Obj(name, mesh, m);
            }
            Fall("fall0", FX0, FY, FZ, FDX, FDZ, FV0, FW, FH, 0, 1); Fall("fall1", FX0, FY, FZ, FDX, FDZ, 2.9f, 2.0f, FH, 5.3f, .75f); Fall("spout", spX, spY, spZ, spDx, spDz, 1.1f, .2f, 1.0f, 2, 1.5f);
            var d = s.Drv = s.Root.AddComponent<Driver>(); d.S = s; d.G = G;
            d.Spray = N.MakeSpray(false, 900, new Vector4(FX0, FY, FZ, FV0), new Vector4(FDX, FDZ, FW, Mathf.Sqrt(2 * FH / N.GRAV))); d.Spray.Mat.renderQueue = 3004;
            d.Mist = N.MakeSpray(true, 40, new Vector4(FX0, .2f, FZ + FV0 * 1.69f, 2.2f), Vector4.zero); d.Mist.Mat.renderQueue = 3005;

            // ---------------- 树冠 / 草 / 芦苇 ----------------
            Vector3 gA = new Vector3(.72f, .48f, .05f), gB = new Vector3(.62f, .56f, .1f), gC = new Vector3(.34f, .4f, .08f), mA = new Vector3(.5f, .07f, .025f), mB = new Vector3(.68f, .26f, .04f), mC = new Vector3(.42f, .2f, .04f);
            d.CanG = N.MakeCanopy(LG, N.GinkgoGeo(), gA, gB, gC); d.CanM = N.MakeCanopy(LM, N.MapleGeo(), mA, mB, mC);
            bool InCourt(float x, float z) { return x > -32 && x < -9 && z > -6 && z < 16.5f; }
            var grassPts = new List<float>();
            for (int k = 0, tries = 0; k < 260000 && tries < 3000000; tries++)
            {
                float a = N.MR() * 6.2831853f, r = Mathf.Pow(N.MR(), .7f) * 58, x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r + 4; if (InCourt(x, z) || !OffRoad(x, z, .15f)) continue;
                float y = G.Ground(x, z, -50); if (G.water || G.@out || G.ny < .82f || Mathf.Abs(y - G.Terrain(x, z)) > .01f) continue; grassPts.Add(x); grassPts.Add(y); grassPts.Add(z); k++;
            }
            d.Grass = N.MakeGrass(grassPts);
            var reedPts = new List<float>();
            for (int k = 0; k < 2600; k++)
            {      // 浅水边一丛一丛
                int i = 20 + (int)Mathf.Floor(N.MR() * 60) + (N.MR() < .7f ? 62 : 0); var a = LOW[Math.Min(LOW.Length - 1, i)]; float sg = N.MR() < .5f ? -1 : 1, L = sg * a.hw * (.86f + .2f * N.MR()), cx = a.x - a.tz * L, cz = a.z + a.tx * L;
                if (Fbm2(cx * .35, cz * .35) < .5) continue; float x = cx + (N.MR() - .5f) * .5f, z = cz + (N.MR() - .5f) * .5f, y = G.Terrain(x, z); if (a.y - y > .3f || y - a.y > .25f) continue; reedPts.Add(x); reedPts.Add(y - .05f); reedPts.Add(z);
            }
            d.Reeds = N.MakeGrass(reedPts, new Vector2(.9f, 1.9f), new Vector2(.025f, .05f), new Vector3(.07f, .1f, .03f), new Vector3(.3f, .33f, .12f), 2.2f);

            // ---------------- 落叶: GPU 飘落(镜头盒) + CPU 少量(墙根堆、水面漂、可被带起) ----------------
            d.FallG = N.MakeLeafFall(N.GinkgoGeo(), 9000, .15f, new Vector2(40, 12), gA, gB, gC); d.FallM = N.MakeLeafFall(N.MapleGeo(), 9000, .19f, new Vector2(40, 9), mA, mB, mC);
            d.LS = new[] { new N.Leaves(N.GinkgoGeo(), 2500, .12f, LG.Spawn, TRAPS, G, 4, gA, gB, gC), new N.Leaves(N.MapleGeo(), 2500, .16f, LM.Spawn, null, G, 4, mA, mB, mC) };
            // 扰动源演示: 一个球在院里来回(人走过 / 剑气掠过), 带起它经过处的叶
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere); orb.name = "orb"; UnityEngine.Object.Destroy(orb.GetComponent<Collider>()); orb.transform.SetParent(tr, false); orb.transform.localScale = Vector3.one * .6f; orb.GetComponent<Renderer>().sharedMaterial = M["glow"]; d.Orb = orb.transform;
            M["glow"].renderQueue = 2000;
            var man = GameObject.CreatePrimitive(PrimitiveType.Capsule); man.name = "man"; UnityEngine.Object.Destroy(man.GetComponent<Collider>()); man.transform.SetParent(tr, false); man.transform.position = new Vector3(-6, 1.425f, -24); man.transform.localScale = new Vector3(.48f, .875f, .48f);
            man.GetComponent<Renderer>().sharedMaterial = SM("man", 0, 0xd8d4c8);
            d.Tier("mid"); d.T0 = Time.time;
            var cam = Camera.main; if (cam != null) { d.Far = cam.farClipPlane; d.Near = cam.nearClipPlane; d.Fov = cam.fieldOfView; cam.farClipPlane = 2000; cam.nearClipPlane = .05f; }
            Debug.Log("[Nature] verts=" + nv + " leaves canopy=" + (LG.Base.Count / 4) + "+" + (LM.Base.Count / 4) + " grass=" + grassPts.Count / 3 + " reeds=" + reedPts.Count / 3 + " ms:" + tlog + " total " + sw.ElapsedMilliseconds);
        }

        static void Hide()
        {
            var s = _s; if (s == null) return; _s = null;
            foreach (var r in s.HiddenR) if (r != null) r.enabled = true;
            foreach (var c in s.HiddenC) if (c != null) c.enabled = true;
            MeadowKit.RestoreGlobals(s.Saved); N.Clear();
            if (RenderSettings.skybox == s.Sky) RenderSettings.skybox = s.SavedSky;
            if (s.SunSet && RenderSettings.sun == s.Sun) RenderSettings.sun = s.SavedSun;
            var cam = Camera.main; if (cam != null && s.Drv != null) { cam.farClipPlane = s.Drv.Far; cam.nearClipPlane = s.Drv.Near; cam.fieldOfView = s.Drv.Fov; }
            AutoShot.CamAt = false; FixedTime = null;
            s.Drv?.Release();
            foreach (var o in s.Objs) if (o != null) UnityEngine.Object.Destroy(o);
            if (s.Sky != null) UnityEngine.Object.Destroy(s.Sky);
            if (s.Root != null) UnityEngine.Object.Destroy(s.Root);
        }

        // ---------------- 每帧: 全局时间 / 风, 实例化绘制, CPU 落叶与扰动源 ----------------
        [DefaultExecutionOrder(5000)]
        class Driver : MonoBehaviour
        {
            public State S; public N.Grid G; public float T0, Far, Near, Fov; public Transform Orb;
            public N.Inst CanG, CanM, Grass, Reeds, FallG, FallM, Spray, Mist; public N.Leaves[] LS; float simT = -1;
            static readonly Dictionary<string, float[]> TIERS = new Dictionary<string, float[]>
            {      // 草, 树冠比例, 飘落叶, CPU 落叶, 水珠, 水雾(nature.js TIERS)
                ["low"] = new[] { 50000f, .45f, 1500, 600, 150, 12 }, ["mid"] = new[] { 120000f, .72f, 6000, 1200, 400, 24 }, ["high"] = new[] { 260000f, 1, 9000, 2500, 900, 40 },
            };
            public void Tier(string k)
            {
                if (!TIERS.TryGetValue(k, out var T)) return;
                Grass.Count = Math.Min(Grass.Max, (int)T[0]); foreach (var c in new[] { CanG, CanM }) c.Count = JsRound(c.Max * T[1]);
                FallG.Count = FallM.Count = (int)T[2]; foreach (var L in LS) L.SetCount((int)T[3]); Spray.Count = (int)T[4]; Mist.Count = (int)T[5];
            }
            void LateUpdate()
            {
                if (S == null || _s != S) return;
                float t = FixedTime ?? (Time.time - T0 + 10f);      // 网页的 uTime 从页面打开算起; 这里从进场景 + 10 秒起算(避开开场头几秒没有落叶)
                N.PushGlobals(t);
                if (t != simT)
                {
                    float dt = simT < 0 ? 1 / 30f : Mathf.Min(.05f, Mathf.Max(0, t - simT)); simT = t;
                    float ox = -24 + 6.5f * Mathf.Sin(t * .7f), oz = 1.5f + 5.5f * Mathf.Sin(t * .35f), vx = 6.5f * .7f * Mathf.Cos(t * .7f), vz = 5.5f * .35f * Mathf.Cos(t * .35f);
                    if (Orb != null) Orb.position = new Vector3(ox, 1.35f, -oz);
                    foreach (var L in LS) { L.Disturb(ox, 1.0f, oz, vx, 0, vz, 1.3f); L.Update(t, dt); L.Upload(); }
                }
                foreach (var I in new[] { CanG, CanM, Grass, Reeds, FallG, FallM, Spray, Mist }) I?.Draw();
                foreach (var L in LS) L.Draw.Draw();
            }
            public void Release() { foreach (var I in new[] { CanG, CanM, Grass, Reeds, FallG, FallM, Spray, Mist }) I?.Dispose(); if (LS != null) foreach (var L in LS) L.Dispose(); }
            void OnDestroy() { if (_s == S && S != null) Release(); }
        }
    }
}
