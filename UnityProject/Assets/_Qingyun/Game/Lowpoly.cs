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

        /// <summary>复古低模修仙人物(约 1.85 高, 面朝 +z): 道袍长摆、宽袖、发髻束发、靴。肢体挂在枢轴上以便摆动。</summary>
        public static Rig Humanoid(Transform body, Color robe, Color trim, Color hair, Material mat, float tall = 1f)
        {
            var rg = new Rig(); var skin = new Color(.93f, .76f, .62f); var dark = Mul(robe, .62f); var boot = new Color(.12f, .1f, .12f); var pants = Mul(trim, .85f);
            // 下裳(长袍摆) + 下摆镶边
            var skirt = new List<Ring> { new Ring(.52f, .05f, trim, 1, .85f), new Ring(.47f, .2f, trim, 1, .85f), new Ring(.47f, .2f, dark, 1, .85f), new Ring(.34f, .56f, robe, 1, .85f), new Ring(.24f, .93f, robe, 1, .85f), new Ring(.21f, 1.02f, robe, 1, .85f) };
            Part("skirt", body, Lathe(skirt, 8, .03f, 3), mat, Vector3.zero);
            // 躯干 + 腰带 + 领口
            var torso = new List<Ring> { new Ring(.2f, 1.0f, dark, 1.05f, .75f), new Ring(.215f, 1.1f, robe, 1.05f, .75f), new Ring(.255f, 1.28f, robe, 1.15f, .8f), new Ring(.235f, 1.42f, robe, 1.2f, .8f), new Ring(.14f, 1.5f, trim, 1f, .8f) };
            rg.Torso = Part("torso", body, Lathe(torso, 8, 0, 5), mat, Vector3.zero).transform;
            Part("belt", body, Lathe(new List<Ring> { new Ring(.225f, .97f, trim, 1.06f, .78f), new Ring(.225f, 1.09f, trim, 1.06f, .78f) }, 8), mat, Vector3.zero);
            Part("sash", body, Block(new Vector3(.07f, .55f, .02f), .9f, trim), mat, new Vector3(.05f, .78f, .2f));
            Part("collarL", body, Block(new Vector3(.05f, .3f, .03f), 1f, trim), mat, new Vector3(-.055f, 1.34f, .19f), Quaternion.Euler(0, 0, -24f));
            Part("collarR", body, Block(new Vector3(.05f, .3f, .03f), 1f, trim), mat, new Vector3(.055f, 1.34f, .19f), Quaternion.Euler(0, 0, 24f));
            // 颈 + 头
            Part("neck", body, Lathe(new List<Ring> { new Ring(.05f, 1.46f, skin), new Ring(.05f, 1.56f, skin) }, 6), mat, Vector3.zero);
            var head = new List<Ring> { new Ring(.045f, 1.53f, skin, .9f), new Ring(.1f, 1.58f, skin, .9f), new Ring(.125f, 1.65f, skin, .9f), new Ring(.12f, 1.73f, skin, .9f), new Ring(.07f, 1.8f, skin, .9f) };
            rg.Head = Part("head", body, Lathe(head, 8, 0, 7), mat, Vector3.zero).transform;
            var eye = new Color(.06f, .05f, .08f);
            Part("eyeL", body, Block(new Vector3(.035f, .02f, .02f), 1f, eye), mat, new Vector3(-.045f, 1.665f, .118f)); Part("eyeR", body, Block(new Vector3(.035f, .02f, .02f), 1f, eye), mat, new Vector3(.045f, 1.665f, .118f));
            Part("browL", body, Block(new Vector3(.05f, .012f, .02f), 1f, hair), mat, new Vector3(-.05f, 1.7f, .118f), Quaternion.Euler(0, 0, -8)); Part("browR", body, Block(new Vector3(.05f, .012f, .02f), 1f, hair), mat, new Vector3(.05f, 1.7f, .118f), Quaternion.Euler(0, 0, 8));
            Part("mouth", body, Block(new Vector3(.03f, .008f, .02f), 1f, new Color(.55f, .25f, .25f)), mat, new Vector3(0, 1.595f, .112f));
            // 头发: 罩 + 刘海 + 束发髻 + 长马尾 + 发簪
            var cap = new List<Ring> { new Ring(.142f, 1.64f, hair, .95f, 1.02f, 0, -.012f), new Ring(.148f, 1.72f, hair, .95f, 1.02f, 0, -.012f), new Ring(.125f, 1.79f, hair, .95f, 1.0f, 0, -.005f), new Ring(.07f, 1.85f, hair, .95f, 1.0f) };
            Part("hair", body, Lathe(cap, 8, .04f, 9), mat, Vector3.zero);
            Part("bangs", body, Block(new Vector3(.22f, .05f, .04f), 1f, hair), mat, new Vector3(0, 1.775f, .12f));
            Part("bun", body, Lathe(new List<Ring> { new Ring(.05f, 1.84f, hair), new Ring(.065f, 1.89f, hair), new Ring(.04f, 1.95f, hair) }, 6, .05f, 11), mat, new Vector3(0, 0, -.01f));
            Part("pin", body, Block(new Vector3(.2f, .016f, .016f), 1f, trim), mat, new Vector3(0, 1.9f, -.01f));
            Part("tail", body, Block(new Vector3(.2f, .72f, .07f), .55f, hair), mat, new Vector3(0, 1.36f, -.15f), Quaternion.Euler(8, 0, 0));
            // 手臂(宽袖) —— 枢轴在肩, 向下垂
            for (int s = -1; s <= 1; s += 2)
            {
                var piv = new GameObject(s < 0 ? "armL" : "armR").transform; piv.SetParent(body, false); piv.localPosition = new Vector3(.27f * s, 1.4f, 0);
                var sl = new List<Ring> { new Ring(.075f, 0f, robe), new Ring(.085f, -.22f, robe), new Ring(.15f, -.5f, robe), new Ring(.17f, -.6f, trim), new Ring(.15f, -.62f, dark) };
                Part("sleeve", piv, Lathe(sl, 6, .04f, 21 + s), mat, Vector3.zero);
                Part("hand", piv, Block(new Vector3(.07f, .11f, .08f), .9f, skin), mat, new Vector3(0, -.58f, .02f));
                if (s < 0) rg.ArmL = piv; else rg.ArmR = piv;
            }
            // 腿(隐于袍下, 露靴)
            for (int s = -1; s <= 1; s += 2)
            {
                var piv = new GameObject(s < 0 ? "legL" : "legR").transform; piv.SetParent(body, false); piv.localPosition = new Vector3(.1f * s, .6f, 0);
                Part("leg", piv, Block(new Vector3(.12f, .42f, .12f), .8f, pants), mat, new Vector3(0, -.3f, 0));
                Part("boot", piv, Block(new Vector3(.14f, .2f, .26f), .85f, boot), mat, new Vector3(0, -.52f, .05f));
                if (s < 0) rg.LegL = piv; else rg.LegR = piv;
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
