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
            float shW = .282f * build;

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
                    new Ring(.085f, 0f, outerCol),
                    new Ring(.1f, -.14f, outerCol),
                    new Ring(.115f, -.3f, fold),
                    new Ring(.14f, -.44f, outerCol) }, 6), mat, Vector3.zero);
                Part("cuff", piv, Lathe(new List<Ring> {
                    new Ring(.14f, -.44f, outerCol),
                    new Ring(.17f, -.5f, seam),
                    new Ring(.172f, -.545f, trim),
                    new Ring(.155f, -.57f, seam) }, 6), mat, Vector3.zero);
                Part("forearm", piv, Lathe(new List<Ring> {
                    new Ring(.07f, -.5f, skinDark),
                    new Ring(.062f, -.6f, skin) }, 5), mat, Vector3.zero);
                var hand = new GameObject("hand").transform; hand.SetParent(piv, false); hand.localPosition = new Vector3(0, -.63f, .01f);
                Part("palm", hand, Block(new Vector3(.075f, .105f, .05f), .92f, skin), mat, Vector3.zero);
                Part("fingers", hand, Block(new Vector3(.072f, .07f, .045f), .8f, skin), mat, new Vector3(0, -.075f, .004f), Quaternion.Euler(-6, 0, 0));
                Part("thumb", hand, Block(new Vector3(.026f, .07f, .028f), .8f, skin), mat, new Vector3(.045f * s, .01f, .012f), Quaternion.Euler(0, 0, -14f * s));
                if (s < 0) rg.ArmL = piv; else rg.ArmR = piv;
            }

            // ---------------- 颈 / 头
            Part("neck", body, Lathe(new List<Ring> { new Ring(.052f, 1.42f, skinDark), new Ring(.05f, 1.53f, skin) }, 6), mat, Vector3.zero);
            var head = new List<Ring> {
                new Ring(.048f, 1.52f, skin, .94f),
                new Ring(.086f, 1.575f, skin, .96f),
                new Ring(.113f, 1.63f, skin, .92f),
                new Ring(.117f, 1.7f, skin, .92f),
                new Ring(.111f, 1.77f, skin, .92f),
                new Ring(.086f, 1.82f, skin, .94f),
                new Ring(.044f, 1.85f, skinDark, .92f) };
            rg.Head = Part("head", body, Lathe(head, 8, 0, 7), mat, Vector3.zero).transform;

            // ---------------- 五官
            for (int s = -1; s <= 1; s += 2)
            {
                Part("eye" + s, body, Block(new Vector3(.05f, .028f, .016f), 1f, new Color(.97f, .95f, .93f)), mat, new Vector3(.05f * s, 1.663f, .102f), Quaternion.Euler(0, 0, -3f * s));
                Part("iris" + s, body, Block(new Vector3(.024f, .026f, .01f), 1f, new Color(.14f, .12f, .16f)), mat, new Vector3(.052f * s, 1.661f, .108f));
                Part("spark" + s, body, Block(new Vector3(.008f, .009f, .007f), 1f, new Color(1f, .99f, .96f)), mat, new Vector3(.058f * s, 1.668f, .112f));
                Part("lash" + s, body, Block(new Vector3(.056f, .008f, .012f), 1f, Mul(hair, .92f)), mat, new Vector3(.05f * s, 1.678f, .103f), Quaternion.Euler(0, 0, -7f * s));
                Part("brow" + s, body, Block(new Vector3(.054f, .01f, .012f), 1f, Mul(hair, .8f)), mat, new Vector3(.052f * s, 1.706f, .099f), Quaternion.Euler(0, 0, -9f * s));
                Part("ear" + s, body, Lathe(new List<Ring> { new Ring(.02f, 1.6f, skin), new Ring(.034f, 1.655f, skin), new Ring(.02f, 1.7f, skin) }, 5), mat, new Vector3(.108f * s, 0, -.008f));
            }
            Part("nose", body, Block(new Vector3(.018f, .04f, .022f), .7f, new Color(.86f, .63f, .53f)), mat, new Vector3(0, 1.625f, .108f));
            Part("lipUpper", body, Block(new Vector3(.036f, .009f, .012f), 1f, new Color(.66f, .36f, .35f)), mat, new Vector3(0, 1.588f, .1f));
            Part("lipLower", body, Block(new Vector3(.03f, .008f, .011f), 1f, new Color(.72f, .42f, .4f)), mat, new Vector3(0, 1.578f, .099f));

            // ---------------- 头发: 发罩 + 刘海 + 发髻 + 发簪
            var capRings = new List<Ring> {
                new Ring(.124f, 1.735f, hair, .99f, 1.05f, 0, -.008f),
                new Ring(.128f, 1.785f, hair, .99f, 1.05f, 0, -.006f),
                new Ring(.112f, 1.828f, hair, .97f, 1.03f),
                new Ring(.062f, 1.862f, hair, .95f, 1f) };
            Part("hair", body, Lathe(capRings, 8, .028f, 9), mat, Vector3.zero);
            Part("hairBack", body, Block(new Vector3(.235f, .34f, .1f), .84f, hair), mat, new Vector3(0, 1.7f, -.075f), Quaternion.Euler(4, 0, 0));
            Part("bangs", body, Block(new Vector3(.19f, .042f, .035f), 1f, hair), mat, new Vector3(0, 1.752f, .098f), Quaternion.Euler(10, 0, 0));
            Part("bangsSideL", body, Block(new Vector3(.05f, .075f, .03f), .7f, hair), mat, new Vector3(-.072f, 1.725f, .095f), Quaternion.Euler(8, 0, 14));
            Part("bangsSideR", body, Block(new Vector3(.05f, .075f, .03f), .7f, Hair2(hair)), mat, new Vector3(.072f, 1.725f, .095f), Quaternion.Euler(8, 0, -14));
            Part("sideburnL", body, Block(new Vector3(.038f, .16f, .05f), .7f, hair), mat, new Vector3(-.104f, 1.72f, .052f));
            Part("sideburnR", body, Block(new Vector3(.038f, .16f, .05f), .7f, hair), mat, new Vector3(.104f, 1.72f, .052f));
            if (headband.HasValue)
            {
                Part("headband", body, Lathe(new List<Ring> { new Ring(.13f, 1.755f, headband.Value, .99f, 1.02f, 0, -.012f), new Ring(.132f, 1.79f, headband.Value, .99f, 1.02f, 0, -.012f) }, 8), mat, Vector3.zero);
                Part("headbandTail", body, Block(new Vector3(.05f, .26f, .03f), .7f, headband.Value), mat, new Vector3(.1f, 1.6f, -.06f), Quaternion.Euler(0, 0, -10));
            }
            bool twinTails = hairStyle != null && hairStyle.ToLowerInvariant().Contains("twin");
            Part("bun", body, Lathe(new List<Ring> { new Ring(.048f, 1.855f, hair), new Ring(.066f, 1.905f, hair), new Ring(.042f, 1.965f, hair) }, 6, .045f, 11), mat, new Vector3(0, 0, -.02f));
            Part("bunBand", body, Lathe(new List<Ring> { new Ring(.05f, 1.884f, trim), new Ring(.052f, 1.9f, trim) }, 6), mat, new Vector3(0, 0, -.02f));
            Part("pin", body, Block(new Vector3(.2f, .014f, .014f), 1f, trim), mat, new Vector3(0, 1.925f, -.02f), Quaternion.Euler(0, 0, 8));
            if (longHair || twinTails)
            {
                Part("longHairBack", body, Block(new Vector3(.27f, .8f, .09f), .68f, hair), mat, new Vector3(0, 1.33f, -.125f), Quaternion.Euler(7, 0, 0));
                Part("hairLockL", body, Block(new Vector3(.07f, .56f, .066f), .66f, hair), mat, new Vector3(-.108f, 1.38f, .028f), Quaternion.Euler(0, 0, -5));
                Part("hairLockR", body, Block(new Vector3(.07f, .56f, .066f), .66f, hair), mat, new Vector3(.108f, 1.38f, .028f), Quaternion.Euler(0, 0, 5));
            }
            if (beard)
            {
                Part("beard", body, Lathe(new List<Ring> { new Ring(.075f, 1.58f, hair), new Ring(.085f, 1.5f, hair), new Ring(.06f, 1.36f, hair) }, 6, .05f, 12), mat, new Vector3(0, 0, .02f));
                Part("mustache", body, Block(new Vector3(.1f, .014f, .018f), 1f, hair), mat, new Vector3(0, 1.6f, .104f));
            }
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
