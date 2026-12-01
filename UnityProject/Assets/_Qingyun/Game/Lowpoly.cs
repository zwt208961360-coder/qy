using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Qingyun.Game
{
    /// <summary>复古低多边形工具: 旋转体/盒体网格(顶点色)、云团合并网格、像素贴图。平直着色由 Toon 着色器的 _Flat 完成。</summary>
    public static class LP
    {
        /// <summary>顶点色按线性空间存入(项目为 Linear 色彩空间, 网格颜色不会自动转换)。</summary>
        public static List<Color> Lin(List<Color> c) { for (int i = 0; i < c.Count; i++) c[i] = c[i].linear; return c; }
        public struct Ring { public float R, Y; public Color C; public float Sx, Sz, Ox, Oz; public Ring(float r, float y, Color c, float sx = 1, float sz = 1, float ox = 0, float oz = 0) { R = r; Y = y; C = c; Sx = sx; Sz = sz; Ox = ox; Oz = oz; } }

        /// <summary>环从下到上排列; 自动封顶封底。</summary>
        public static Mesh Lathe(IList<Ring> rings, int sides = 8, float jitter = 0f, int seed = 1)
        {
            var rnd = new System.Random(seed); var vs = new List<Vector3>(); var cs = new List<Color>(); var tri = new List<int>();
            for (int i = 0; i < rings.Count; i++)
                for (int j = 0; j < sides; j++)
                {
                    var g = rings[i]; float a = j / (float)sides * Mathf.PI * 2 + (sides == 4 ? Mathf.PI / 4 : 0), r = g.R * (1 + (float)(rnd.NextDouble() - .5) * jitter);
                    vs.Add(new Vector3(Mathf.Cos(a) * r * g.Sx + g.Ox, g.Y, Mathf.Sin(a) * r * g.Sz + g.Oz)); cs.Add(g.C);
                }
            for (int i = 0; i < rings.Count - 1; i++) for (int j = 0; j < sides; j++)
                {
                    int a = i * sides + j, b = i * sides + (j + 1) % sides, c = (i + 1) * sides + j, d = (i + 1) * sides + (j + 1) % sides;
                    tri.Add(a); tri.Add(c); tri.Add(b); tri.Add(b); tri.Add(c); tri.Add(d);
                }
            var top = rings[rings.Count - 1]; int tc = vs.Count; vs.Add(new Vector3(top.Ox, top.Y + (rings.Count > 1 ? Mathf.Max(.0f, top.R * .15f) : 0), top.Oz)); cs.Add(top.C);
            int tb = (rings.Count - 1) * sides; for (int j = 0; j < sides; j++) { tri.Add(tb + j); tri.Add(tc); tri.Add(tb + (j + 1) % sides); }
            var bot = rings[0]; int bc = vs.Count; vs.Add(new Vector3(bot.Ox, bot.Y, bot.Oz)); cs.Add(bot.C);
            for (int j = 0; j < sides; j++) { tri.Add(bc); tri.Add(j); tri.Add((j + 1) % sides); }
            var m = new Mesh { name = "lathe" }; m.SetVertices(vs); m.SetColors(cs); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        /// <summary>方块(可上下收口): 中心在原点, 顶/底面尺寸可不同。</summary>
        public static Mesh Block(Vector3 size, float topScale = 1f, Color? c = null)
        {
            var col = c ?? Color.white; float hx = size.x / 2, hy = size.y / 2, hz = size.z / 2; float tx = hx * topScale, tz = hz * topScale;
            var v = new[] { new Vector3(-hx, -hy, -hz), new Vector3(hx, -hy, -hz), new Vector3(hx, -hy, hz), new Vector3(-hx, -hy, hz), new Vector3(-tx, hy, -tz), new Vector3(tx, hy, -tz), new Vector3(tx, hy, tz), new Vector3(-tx, hy, tz) };
            var vs = new List<Vector3>(); var cs = new List<Color>(); var tri = new List<int>();
            int[][] f = { new[] { 0, 1, 5, 4 }, new[] { 1, 2, 6, 5 }, new[] { 2, 3, 7, 6 }, new[] { 3, 0, 4, 7 }, new[] { 4, 5, 6, 7 }, new[] { 3, 2, 1, 0 } };
            foreach (var q in f) { int b = vs.Count; foreach (var k in q) { vs.Add(v[k]); cs.Add(col); } tri.Add(b); tri.Add(b + 2); tri.Add(b + 1); tri.Add(b); tri.Add(b + 3); tri.Add(b + 2); }
            var m = new Mesh { name = "block" }; m.SetVertices(vs); m.SetColors(cs); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        public static GameObject Part(string name, Transform parent, Mesh m, Material mat, Vector3 pos, Quaternion? rot = null, Vector3? scale = null)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = pos; if (rot.HasValue) g.transform.localRotation = rot.Value; if (scale.HasValue) g.transform.localScale = scale.Value;
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; return g;
        }

        // ---------------------------------------------------------------- 人物
        /// <summary>单位球(半径1), 用 Part 的非等比缩放压成椭球, 比 Block 少很多方块感。</summary>
        public static Mesh Ball(Color c, int sides = 12, int steps = 6)
        {
            var rings = new List<Ring>();
            for (int i = 0; i <= steps; i++)
            {
                float a = (i / (float)steps - .5f) * Mathf.PI;
                float r = Mathf.Cos(a); if (r < .02f) r = .02f;
                rings.Add(new Ring(r, Mathf.Sin(a), c));
            }
            return Lathe(rings, sides);
        }

        /// <summary>贴着头部曲面的贴片, 坐标是 headRig 局部坐标(下巴 y0 -> 额头 y1), UV 的 v 由下到上。</summary>
        public static Mesh FaceCurve(float halfW, float y0, float y1, float zScale)
        {
            const int nx = 12, ny = 16;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>(); var tris = new List<int>();
            float yc = (y0 + y1) * .5f, ry = (y1 - y0) * .56f, rx = halfW * 1.2f;
            for (int j = 0; j <= ny; j++)
            {
                for (int i = 0; i <= nx; i++)
                {
                    float u = i / (float)nx, v = j / (float)ny;
                    float x = (u * 2f - 1f) * halfW;
                    float y = Mathf.Lerp(y0, y1, v);
                    float ty = (y - .1775f) / .1725f;
                    float hz = zScale * Mathf.Sqrt(Mathf.Max(.06f, 1f - ty * ty));
                    float xr = Mathf.Max(.02f, hz * .92f);
                    float z = (hz + .005f) * Mathf.Sqrt(Mathf.Max(.10f, 1f - (x / xr) * (x / xr)));
                    verts.Add(new Vector3(x, y, z)); uvs.Add(new Vector2(u, v)); cols.Add(Color.white);
                }
            }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, dd = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(b); tris.Add(dd); tris.Add(c);
                }
            var m = new Mesh { name = "facePanel" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetColors(cols); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>程序化右手: 原点在腕, 手指朝 +Z, 掌心朝 -Y, 拇指在 -X 侧。
        /// 比例按真人手(掌长 10cm, 掌宽 9cm, 中指约 8cm), jianZhi=true 时摆剑指。</summary>
        public static GameObject Hand(Transform parent, Color skinCol, bool jianZhi = true)
        {
            var mat = Mats.Toon(Color.white, .3f, null, .38f);
            var g = new GameObject("hand").transform;
            g.SetParent(parent, false);
            var nailC = new Color(.99f, .94f, .9f);
            var crease = Mul(skinCol, .88f);

            // 掌: 先沿 Y 建旋转体, 再绕 X 转 90 度让手指方向变 +Z, 横截面压扁成掌形
            Part("palm", g, Lathe(new List<Ring> {
                new Ring(.028f, -.034f, skinCol, 1f, .8f),
                new Ring(.036f, .0f, skinCol, 1f, .74f),
                new Ring(.043f, .04f, skinCol, 1f, .66f),
                new Ring(.046f, .075f, skinCol, 1f, .62f),
                new Ring(.043f, .104f, skinCol, 1f, .6f) }, 14), mat, Vector3.zero, Quaternion.Euler(90, 0, 0));
            Part("thenar", g, Ball(skinCol, 10, 6), mat, new Vector3(-.027f, -.012f, .034f), null, new Vector3(.021f, .016f, .038f));
            Part("wrist", g, Ball(skinCol, 10, 6), mat, new Vector3(0, 0, -.026f), null, new Vector3(.031f, .026f, .03f));

            void Finger(string nm, Vector3 start, Vector3[] dirs, float[] lens, float r0, float r1)
            {
                var p = start; float rA = r0;
                for (int i = 0; i < dirs.Length; i++)
                {
                    var dir = dirs[i].normalized; float L = lens[i];
                    float rB = Mathf.Lerp(r0, r1, (i + 1) / (float)dirs.Length);
                    Part(nm + i, g, Ball(skinCol, 10, 6), mat, p + dir * (L * .5f), Quaternion.FromToRotation(Vector3.up, dir), new Vector3(rA, L * .56f, rA * .95f));
                    p += dir * L; rA = rB;
                    if (i < dirs.Length - 1) Part(nm + "j" + i, g, Ball(crease, 8, 5), mat, p, null, Vector3.one * (rA * 1.08f));
                }
            }

            var a1 = new Vector3(0, .06f, 1f); var a2 = new Vector3(0, .1f, 1f); var a3 = new Vector3(0, .14f, 1f);
            // 食指 / 中指: 并拢伸直
            Finger("index", new Vector3(-.03f, 0, .096f), new[] { a1, a2, a3 }, new[] { .031f, .026f, .019f }, .0104f, .0082f);
            Finger("middle", new Vector3(-.007f, 0, .1f), new[] { a1, a2, a3 }, new[] { .034f, .028f, .021f }, .0108f, .0086f);
            // 无名指 / 小指: 剑指时蜷进掌心, 否则伸直
            if (jianZhi)
            {
                Finger("ring", new Vector3(.015f, 0, .098f), new[] { new Vector3(0, -.72f, .7f), new Vector3(0, -.88f, -.4f), new Vector3(0, -.55f, -.84f) }, new[] { .028f, .022f, .014f }, .0102f, .0084f);
                Finger("little", new Vector3(.034f, 0, .09f), new[] { new Vector3(0, -.78f, .63f), new Vector3(0, -.9f, -.34f), new Vector3(0, -.55f, -.83f) }, new[] { .024f, .019f, .012f }, .0092f, .0076f);
            }
            else
            {
                Finger("ring", new Vector3(.015f, 0, .098f), new[] { a1, a2, a3 }, new[] { .032f, .026f, .02f }, .0102f, .0084f);
                Finger("little", new Vector3(.034f, 0, .09f), new[] { a1, a2, a3 }, new[] { .024f, .019f, .014f }, .0092f, .0076f);
            }
            // 拇指: 从掌侧翻过来横压在蜷起的四五指上
            Finger("thumb", new Vector3(-.034f, -.012f, .018f), new[] { new Vector3(.42f, -.32f, .85f), new Vector3(.86f, -.3f, .4f), new Vector3(.94f, -.18f, -.2f) }, new[] { .031f, .026f, .015f }, .0138f, .0098f);

            // 指甲
            Part("nailIndex", g, Ball(nailC, 8, 4), mat, new Vector3(-.03f, .008f, .169f), Quaternion.Euler(6, 0, 0), new Vector3(.0085f, .0035f, .011f));
            Part("nailMiddle", g, Ball(nailC, 8, 4), mat, new Vector3(-.007f, .009f, .178f), Quaternion.Euler(6, 0, 0), new Vector3(.009f, .0035f, .0115f));

            return g.gameObject;
        }

        public class Rig { public Transform Torso, Head, ArmL, ArmR, LegL, LegR; }
        static Color Mul(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, 1); }
        static Color Hair2(Color c) { return new Color(c.r * 1.12f, c.g * 1.1f, c.b * 1.14f, 1); }

        /// <summary>复古低模修仙人物(约 1.9 高, 面朝 +z): 交领道袍 / 收腰窄摆 / 宽袖 / 束发髻 / 云靴。
        /// 四肢挂在枢轴上以便摆动; 下摆收到踝上, 让行走时能看出腿和靴子。</summary>
        public static Rig Humanoid(Transform body, Color robe, Color trim, Color hair, Material mat, float tall = 1f, bool female = false, bool longHair = false, bool beard = false, bool heavy = false, string hairStyle = null, bool hunch = false, Color? headband = null, Color? outer = null, Color? beltColor = null)
        {
            var rg = new Rig();
            var skin = new Color(.94f, .79f, .67f);
            var skinDark = new Color(.8f, .62f, .51f);
            var dark = Mul(robe, .56f);
            var boot = new Color(.15f, .13f, .15f);
            var pants = Mul(trim, .72f);
            float build = heavy ? 1.16f : female ? .92f : 1f;
            var outerCol = outer ?? Mul(robe, .86f);
            var sashCol = beltColor ?? trim;
            var fold = Mul(robe, .78f);   // 衣褶暗面
            var seam = Mul(trim, .86f);   // 滚边
            float shW = .238f * build;

            // ---------------- 腿与云靴 (下摆之下可见)
            for (int s = -1; s <= 1; s += 2)
            {
                var piv = new GameObject(s < 0 ? "legL" : "legR").transform; piv.SetParent(body, false);
                piv.localPosition = new Vector3(.082f * s * build, .6f, 0);
                Part("shin", piv, Block(new Vector3(.105f, .46f, .11f), .8f, pants), mat, new Vector3(0, -.29f, 0));
                Part("boot", piv, Block(new Vector3(.115f, .15f, .215f), .92f, boot), mat, new Vector3(0, -.525f, .03f));
                Part("bootSole", piv, Block(new Vector3(.122f, .042f, .232f), 1f, Mul(boot, .5f)), mat, new Vector3(0, -.597f, .034f));
                Part("bootBand", piv, Block(new Vector3(.124f, .04f, .126f), 1f, trim), mat, new Vector3(0, -.455f, .004f));
                if (s < 0) rg.LegL = piv; else rg.LegR = piv;
            }

            // ---------------- 内袍下摆 (短于外袍, 露出一圈层次)
            Part("innerSkirt", body, Lathe(new List<Ring> {
                new Ring(.208f, .05f, Mul(pants, .9f), 1f, .78f),
                new Ring(.222f, .17f, Mul(pants, .98f), 1f, .8f),
                new Ring(.208f, .52f, pants, 1f, .82f),
                new Ring(.196f, .86f, pants, 1f, .84f) }, 8), mat, Vector3.zero);

            // ---------------- 外袍下摆: 收窄成直筒微喇叭, 不再钟形
            Part("skirt", body, Lathe(new List<Ring> {
                new Ring(.298f, .16f, seam, 1f, .8f),
                new Ring(.304f, .20f, outerCol, 1f, .8f),
                new Ring(.296f, .36f, outerCol, 1f, .82f),
                new Ring(.268f, .6f, fold, 1f, .82f),
                new Ring(.236f, .82f, outerCol, 1f, .84f),
                new Ring(.208f, .98f, outerCol, 1f, .86f),
                new Ring(.19f, 1.03f, dark, 1f, .88f) }, 10, .012f, 3), mat, Vector3.zero);

            // ---------------- 躯干: 收腰、溜肩
            var torso = new List<Ring> {
                new Ring(.172f, 1f, outerCol, 1.02f, .78f),
                new Ring(.18f, 1.1f, outerCol, 1.04f, .78f),
                new Ring(.198f, 1.22f, outerCol, 1.08f, .8f),
                new Ring(.222f, 1.33f, outerCol, 1.14f, .82f),
                new Ring(.224f, 1.41f, outerCol, 1.12f, .82f),
                new Ring(.148f, 1.49f, fold, 1f, .86f) };
            rg.Torso = Part("torso", body, Lathe(torso, 8, 0, 5), mat, Vector3.zero).transform;

            // ---------------- 腰带 + 玉扣 + 飘带
            Part("sash", body, Lathe(new List<Ring> {
                new Ring(.188f, .985f, Mul(sashCol, .7f), 1.03f, .8f),
                new Ring(.191f, 1.025f, sashCol, 1.03f, .8f),
                new Ring(.188f, 1.06f, Mul(sashCol, .7f), 1.03f, .8f) }, 8), mat, Vector3.zero);
            Part("sashTailL", body, Block(new Vector3(.072f, .44f, .026f), .78f, sashCol), mat, new Vector3(-.075f, .8f, .17f), Quaternion.Euler(0, 0, 4));
            Part("sashTailR", body, Block(new Vector3(.058f, .34f, .024f), .8f, Mul(sashCol, .92f)), mat, new Vector3(-.135f, .85f, .15f), Quaternion.Euler(0, -8, -7));
            Part("sashKnot", body, Lathe(new List<Ring> { new Ring(.05f, -.035f, seam), new Ring(.056f, .03f, Mul(sashCol, .95f)) }, 6), mat, new Vector3(-.1f, .99f, .185f));
            Part("beltTassel", body, Lathe(new List<Ring> { new Ring(.022f, -.34f, seam), new Ring(.03f, -.1f, trim), new Ring(.022f, 0, seam) }, 5), mat, new Vector3(-.11f, .76f, .2f));

            // ---------------- 交领 + 护领
            // 交领: 两片贴胸的斜襟(贴在胸面 z≈.175 上), 中间露出深色领口
            Part("collarVoid", body, Block(new Vector3(.15f, .3f, .02f), .55f, Mul(robe, .42f)), mat, new Vector3(0, 1.36f, .168f));
            Part("collarL", body, Block(new Vector3(.062f, .36f, .012f), .74f, trim), mat, new Vector3(-.048f, 1.34f, .178f), Quaternion.Euler(0, -9, -30));
            Part("collarR", body, Block(new Vector3(.062f, .36f, .012f), .74f, trim), mat, new Vector3(.048f, 1.34f, .181f), Quaternion.Euler(0, 9, 30));
            Part("collarEdgeL", body, Block(new Vector3(.012f, .34f, .014f), .8f, Mul(trim, .72f)), mat, new Vector3(-.021f, 1.32f, .181f), Quaternion.Euler(0, -9, -30));
            Part("collarEdgeR", body, Block(new Vector3(.012f, .34f, .014f), .8f, Mul(trim, .72f)), mat, new Vector3(.021f, 1.32f, .184f), Quaternion.Euler(0, 9, 30));
            Part("collarBand", body, Lathe(new List<Ring> { new Ring(.146f, 1.4f, trim, 1.04f, .92f), new Ring(.152f, 1.465f, trim, 1.04f, .92f) }, 8), mat, Vector3.zero);
            Part("chestSeam", body, Block(new Vector3(.012f, .26f, .012f), 1f, Mul(robe, .45f)), mat, new Vector3(0, 1.2f, .166f));
            Part("jadeClasp", body, Lathe(new List<Ring> { new Ring(.014f, -.022f, Mul(trim, .75f)), new Ring(.02f, 0, Mul(trim, 1.1f)), new Ring(.014f, .022f, Mul(trim, .75f)) }, 6), mat, new Vector3(0, 1.33f, .17f));

            // ---------------- 肩头披风 (厚重者/老者更像斗篷)
            if (heavy || hunch)
                Part("mantle", body, Lathe(new List<Ring> {
                    new Ring(.235f, 1.24f, Mul(outerCol, .82f), 1.15f, .92f),
                    new Ring(.252f, 1.32f, Mul(outerCol, .9f), 1.16f, .94f),
                    new Ring(.2f, 1.42f, Mul(outerCol, .95f), 1.1f, .9f),
                    new Ring(.15f, 1.5f, fold, 1f, .88f) }, 8, .01f, 6), mat, Vector3.zero);

            // ---------------- 手臂 (宽袖, 枢轴在肩)
            for (int s = -1; s <= 1; s += 2)
            {
                var piv = new GameObject(s < 0 ? "armL" : "armR").transform; piv.SetParent(body, false);
                piv.localPosition = new Vector3(shW * s, 1.4f, 0);
                Part("upperSleeve", piv, Lathe(new List<Ring> {
                    new Ring(.078f, 0f, outerCol),
                    new Ring(.092f, -.14f, outerCol),
                    new Ring(.105f, -.3f, fold),
                    new Ring(.122f, -.44f, outerCol) }, 10), mat, Vector3.zero);
                Part("cuff", piv, Lathe(new List<Ring> {
                    new Ring(.122f, -.44f, outerCol),
                    new Ring(.142f, -.5f, seam),
                    new Ring(.144f, -.545f, trim),
                    new Ring(.128f, -.57f, seam) }, 10), mat, Vector3.zero);
                Part("forearm", piv, Lathe(new List<Ring> {
                    new Ring(.07f, -.5f, skinDark),
                    new Ring(.062f, -.6f, skin) }, 5), mat, Vector3.zero);
                var hand = new GameObject("hand").transform; hand.SetParent(piv, false); hand.localPosition = new Vector3(0, -.63f, .01f);
                Part("palm", hand, Ball(skin, 12, 6), mat, new Vector3(0, -.012f, 0), null, new Vector3(.038f, .054f, .026f));
                for (int f = 0; f < 4; f++)
                {
                    float fx = -.026f + f * .0175f;
                    Part("finger" + f, hand, Ball(skin, 8, 5), mat, new Vector3(fx, -.076f, .005f), Quaternion.Euler(-6, 0, 0), new Vector3(.0075f, .032f, .009f));
                }
                Part("knuckles", hand, Ball(Mul(skin, .95f), 10, 5), mat, new Vector3(0, -.042f, .003f), null, new Vector3(.036f, .014f, .024f));
                Part("thumb", hand, Ball(skin, 8, 5), mat, new Vector3(.042f * s, .005f, .012f), Quaternion.Euler(0, 0, -18f * s), new Vector3(.012f, .03f, .011f));
                if (s < 0) rg.ArmL = piv; else rg.ArmR = piv;
            }

            // ---------------- 颈 / 头
            Part("neck", body, Lathe(new List<Ring> { new Ring(.058f, 1.375f, skinDark, 1f, .95f), new Ring(.05f, 1.44f, skin, 1f, .95f), new Ring(.042f, 1.505f, skin, 1f, .95f) }, 10), mat, Vector3.zero);
            var headRig = new GameObject("headRig").transform; headRig.SetParent(body, false);
            headRig.localPosition = new Vector3(0, 1.5f, 0); headRig.localScale = Vector3.one * .74f;
            var head = new List<Ring> {
                new Ring(.042f, 0.0050f, skinDark, .94f),
                new Ring(.078f, 0.0500f, skin, .96f),
                new Ring(.102f, 0.1000f, skin, .94f),
                new Ring(.114f, 0.1520f, skin, .92f),
                new Ring(.118f, 0.2020f, skin, .92f),
                new Ring(.113f, 0.2520f, skin, .92f),
                new Ring(.098f, 0.2980f, skin, .93f),
                new Ring(.066f, 0.3320f, skin, .95f),
                new Ring(.03f, 0.3500f, skinDark, .92f) };
            Part("head", headRig, Lathe(head, 16, 0, 7), mat, Vector3.zero);

            // ---------------- 五官
            for (int s = -1; s <= 1; s += 2)
            {
                Part("ear" + s, headRig, Lathe(new List<Ring> { new Ring(.012f, 0.115f, skin), new Ring(.028f, 0.152f, skin), new Ring(.03f, 0.178f, skin), new Ring(.012f, 0.215f, skin) }, 10), mat, new Vector3(.112f * s, 0, -.004f), null, new Vector3(.85f, 1f, .62f));
            }
            // 脸: 用脸贴图贴在头部曲面上(几何五官做不出人味, 改成贴图)
            var faceTex = Resources.Load<Texture2D>("Faces/face");
            Part("chin", headRig, Ball(skin, 10, 5), mat, new Vector3(0, 0.042f, .081f), null, new Vector3(.03f, .018f, .022f));
            if (faceTex != null)
            {
                var fm = Mats.Toon(Color.white, 0f, null, .35f);
                fm.SetTexture("_MainTex", faceTex);
                fm.SetColor("_BaseColor", Color.white);
                fm.SetFloat("_Flat", 0f);
                fm.SetFloat("_Dim", 1f);
                fm.SetFloat("_RimAmt", .25f);
                fm.SetColor("_ShadeColor", new Color(.86f, .80f, .78f, 1f));
                fm.SetFloat("_Dim", 1.08f);
                fm.SetFloat("_SrcBlend", 5f); fm.SetFloat("_DstBlend", 10f); fm.SetFloat("_ZWrite", 0f);
                fm.renderQueue = 3000;
                Part("facePanel", headRig, FaceCurve(.078f, .012f, .205f, .112f), fm, Vector3.zero);
            }

            // ---------------- 头发: 发罩 + 刘海 + 发髻 + 发簪
            var capRings = new List<Ring> {
                new Ring(.124f, 0.2350f, hair, .99f, 1.05f, 0, -.008f),
                new Ring(.128f, 0.2850f, hair, .99f, 1.05f, 0, -.006f),
                new Ring(.112f, 0.3280f, hair, .97f, 1.03f),
                new Ring(.062f, 0.3620f, hair, .95f, 1f) };
            Part("hair", headRig, Lathe(capRings, 8, .028f, 9), mat, Vector3.zero);
            Part("hairBack", headRig, Block(new Vector3(.235f, .34f, .1f), .84f, hair), mat, new Vector3(0, 0.2000f, -.075f), Quaternion.Euler(4, 0, 0));
            Part("bangs", headRig, Block(new Vector3(.19f, .042f, .035f), 1f, hair), mat, new Vector3(0, 0.2520f, .098f), Quaternion.Euler(10, 0, 0));
            Part("bangsSideL", headRig, Block(new Vector3(.05f, .075f, .03f), .7f, hair), mat, new Vector3(-.072f, 0.2250f, .095f), Quaternion.Euler(8, 0, 14));
            Part("lockL", headRig, Ball(hair, 10, 5), mat, new Vector3(-.089f, 0.1280f, .062f), Quaternion.Euler(0, 0, 5), new Vector3(.015f, .088f, .024f));
            Part("lockR", headRig, Ball(Hair2(hair), 10, 5), mat, new Vector3(.089f, 0.1280f, .062f), Quaternion.Euler(0, 0, -5), new Vector3(.015f, .088f, .024f));
            Part("sideBurnL", headRig, Ball(hair, 8, 4), mat, new Vector3(-.095f, 0.1740f, .028f), null, new Vector3(.019f, .05f, .03f));
            Part("sideBurnR", headRig, Ball(hair, 8, 4), mat, new Vector3(.095f, 0.1740f, .028f), null, new Vector3(.019f, .05f, .03f));
            Part("bangsSideR", headRig, Block(new Vector3(.05f, .075f, .03f), .7f, Hair2(hair)), mat, new Vector3(.072f, 0.2250f, .095f), Quaternion.Euler(8, 0, -14));
            Part("sideburnL", headRig, Block(new Vector3(.038f, .16f, .05f), .7f, hair), mat, new Vector3(-.104f, 0.2200f, .052f));
            Part("sideburnR", headRig, Block(new Vector3(.038f, .16f, .05f), .7f, hair), mat, new Vector3(.104f, 0.2200f, .052f));
            if (headband.HasValue)
            {
                Part("headband", headRig, Lathe(new List<Ring> { new Ring(.13f, 0.2550f, headband.Value, .99f, 1.02f, 0, -.012f), new Ring(.132f, 0.2900f, headband.Value, .99f, 1.02f, 0, -.012f) }, 8), mat, Vector3.zero);
                Part("headbandTail", headRig, Block(new Vector3(.05f, .26f, .03f), .7f, headband.Value), mat, new Vector3(.1f, 0.1000f, -.06f), Quaternion.Euler(0, 0, -10));
            }
            bool twinTails = hairStyle != null && hairStyle.ToLowerInvariant().Contains("twin");
            Part("bun", headRig, Lathe(new List<Ring> { new Ring(.048f, 0.3550f, hair), new Ring(.066f, 0.4050f, hair), new Ring(.042f, 0.4650f, hair) }, 6, .045f, 11), mat, new Vector3(0, 0, -.02f));
            Part("bunBand", headRig, Lathe(new List<Ring> { new Ring(.05f, 0.3840f, trim), new Ring(.052f, 0.4000f, trim) }, 6), mat, new Vector3(0, 0, -.02f));
            Part("pin", headRig, Block(new Vector3(.2f, .014f, .014f), 1f, trim), mat, new Vector3(0, 0.4250f, -.02f), Quaternion.Euler(0, 0, 8));
            if (longHair || twinTails)
            {
                Part("longHairBack", headRig, Block(new Vector3(.27f, .8f, .09f), .68f, hair), mat, new Vector3(0, -0.1700f, -.125f), Quaternion.Euler(7, 0, 0));
                Part("hairLockL", headRig, Block(new Vector3(.07f, .56f, .066f), .66f, hair), mat, new Vector3(-.108f, -0.1200f, .028f), Quaternion.Euler(0, 0, -5));
                Part("hairLockR", headRig, Block(new Vector3(.07f, .56f, .066f), .66f, hair), mat, new Vector3(.108f, -0.1200f, .028f), Quaternion.Euler(0, 0, 5));
            }
            if (beard)
            {
                Part("beard", headRig, Lathe(new List<Ring> { new Ring(.075f, 0.0800f, hair), new Ring(.085f, 0.0000f, hair), new Ring(.06f, -0.1400f, hair) }, 6, .05f, 12), mat, new Vector3(0, 0, .02f));
                Part("mustache", headRig, Block(new Vector3(.1f, .014f, .018f), 1f, hair), mat, new Vector3(0, 0.1000f, .104f));
            }
            rg.Head = headRig;
            return rg;
        }

        // ---------------------------------------------------------------- 云团(合并网格, 低多边形)
        static Vector3[] _ico; static int[] _icoT;
        static void Ico()
        {
            if (_ico != null) return;
            float t = (1 + Mathf.Sqrt(5)) / 2;
            var v = new List<Vector3> { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            // 细分一次(42 顶点/80 面), 更圆润
            var tris = new List<int>(); var cache = new Dictionary<long, int>();
            Func<int, int, int> mid = (x, y) => { long k = x < y ? ((long)x << 32) | (uint)y : ((long)y << 32) | (uint)x; int r; if (cache.TryGetValue(k, out r)) return r; v.Add(((v[x] + v[y]) * .5f).normalized); cache[k] = v.Count - 1; return v.Count - 1; };
            for (int i = 0; i < f.Length; i += 3) { int a = f[i], b = f[i + 1], c = f[i + 2], ab = mid(a, b), bc = mid(b, c), ca = mid(c, a); tris.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca }); }
            _ico = v.ToArray(); _icoT = tris.ToArray();
        }
        /// <summary>在 XZ 平面撒 n 个低模云团并合并成一个网格。顶亮底暗, 自带顶点色。</summary>
        public static Mesh CloudField(int seed, int n, float radius, float sMin, float sMax, float flat, Color top, Color bottom, float hMax = 3f, int puffs = 0)
        {
            Ico(); var rnd = new System.Random(seed); var vs = new List<Vector3>(); var cs = new List<Color>(); var tri = new List<int>();
            for (int k = 0; k < n; k++)
            {
                double a = rnd.NextDouble() * Math.PI * 2, rr = Math.Sqrt(rnd.NextDouble()) * radius; var c = new Vector3((float)(Math.Cos(a) * rr), (float)rnd.NextDouble() * hMax, (float)(Math.Sin(a) * rr));
                float s = sMin + (float)rnd.NextDouble() * (sMax - sMin);
                // 一朵云 = 3~5 个相连的扁球
                int m = puffs > 0 ? puffs : 5 + rnd.Next(4);
                for (int q = 0; q < m; q++)
                {
                    var o = c + new Vector3((float)(rnd.NextDouble() - .5) * s * 1.2f, (float)(rnd.NextDouble() - .5) * s * .18f, (float)(rnd.NextDouble() - .5) * s * .9f); float sz = s * (.3f + (float)rnd.NextDouble() * .38f);
                    int bi = vs.Count;
                    for (int i = 0; i < _ico.Length; i++)
                    {
                        var p = _ico[i]; float j = 1 + (float)(rnd.NextDouble() - .5) * .22f; var w = o + new Vector3(p.x * sz * 1.1f * j, p.y * sz * flat * j, p.z * sz * j);
                        vs.Add(w); float hh = Mathf.Clamp01(p.y * .5f + .5f); cs.Add(Color.Lerp(bottom, top, hh * hh * (3 - 2 * hh)));
                    }
                    for (int i = 0; i < _icoT.Length; i += 3) { tri.Add(bi + _icoT[i]); tri.Add(bi + _icoT[i + 2]); tri.Add(bi + _icoT[i + 1]); }
                }
            }
            var mesh = new Mesh { name = "clouds" }; mesh.indexFormat = IndexFormat.UInt32; mesh.SetVertices(vs); mesh.SetColors(cs); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }

        // ---------------------------------------------------------------- 像素贴图(点采样)
        static Texture2D _stone, _wood, _roofT, _noise;
        static Texture2D Make(int n, Func<int, int, Color> f) { var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat }; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) t.SetPixel(x, y, f(x, y)); t.Apply(); return t; }
        static float H(int x, int y, int s) { unchecked { int h = x * 374761393 + y * 668265263 + s * 144665; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
        public static Texture2D StoneTex { get { return _stone ?? (_stone = Make(32, (x, y) => { int bx = x % 16, by = y % 16; bool g = bx == 0 || by == 0 || (by == 8 && false); float n = H(x / 2, y / 2, 3) * .18f + H(x, y, 4) * .1f; float v = g ? .45f : .78f + n - .1f; int cell = (x / 16) + (y / 16) * 2; v *= .92f + H(cell, 1, 9) * .16f; return new Color(v, v * 1.01f, v * 1.03f, 1); })); } }
        public static Texture2D WoodTex { get { return _wood ?? (_wood = Make(32, (x, y) => { float g = (x % 8 == 0) ? .55f : 1f; float v = (.7f + H(x / 8, 2, 5) * .2f + H(x, y / 4, 6) * .12f) * g; return new Color(v, v * .9f, v * .82f, 1); })); } }
        public static Texture2D RoofTex { get { return _roofT ?? (_roofT = Make(16, (x, y) => { float v = (y % 4 == 0) ? .6f : .95f; v *= .9f + H(x / 2, y / 4, 7) * .15f; return new Color(v, v, v, 1); })); } }
        static Texture2D _grass, _dirt;
        public static Texture2D GrassTex { get { return _grass ?? (_grass = Make(32, (x, y) => { float n = H(x, y, 21) * .35f + H(x / 3, y / 3, 22) * .25f; return new Color(.6f + n * .5f, .8f + n * .5f, .5f + n * .3f, 1); })); } }
        public static Texture2D DirtTex { get { return _dirt ?? (_dirt = Make(32, (x, y) => { float n = H(x, y, 31) * .3f + H(x / 2, y / 2, 32) * .3f; return new Color(.7f + n, .6f + n * .8f, .5f + n * .6f, 1); })); } }
        public static Texture2D NoiseTex { get { return _noise ?? (_noise = Make(32, (x, y) => { float v = .75f + H(x, y, 11) * .25f; return new Color(v, v, v, 1); })); } }
    }
}
