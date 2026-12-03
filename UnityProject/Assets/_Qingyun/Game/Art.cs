using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Qingyun.Game
{
    /// <summary>程序化美术: 夜空/月亮/灵阵/云海/青绿山峰/松树/亭台/剑雨 + URP 后处理(泛光、暗角、调色)。</summary>
    public static class Art
    {
        // ---------------------------------------------------------------- 后处理
        static GameObject _vol;
        public static void PostWeight(float w) { if (_vol != null) { var v = _vol.GetComponent<Volume>(); if (v != null) v.weight = w; } }
        public static void SetupPost(Camera cam, bool night)
        {
            if (cam == null || GraphicsSettings.currentRenderPipeline == null) return;
            var cd = cam.GetUniversalAdditionalCameraData();
            if (cd != null) { cd.renderPostProcessing = true; cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; cd.antialiasingQuality = AntialiasingQuality.Medium; }
            cam.allowHDR = true;
            if (_vol == null) { _vol = new GameObject("QY_PostVolume"); UnityEngine.Object.DontDestroyOnLoad(_vol); }
            var v = _vol.GetComponent<Volume>(); if (v == null) v = _vol.AddComponent<Volume>();
            v.isGlobal = true; v.priority = 10; v.weight = 1;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            var bl = p.Add<Bloom>(true); bl.threshold.Override(1.1f); bl.intensity.Override(night ? .8f : .4f); bl.scatter.Override(.6f); bl.tint.Override(new Color(.85f, 1f, 1f));
            var vg = p.Add<Vignette>(true); vg.intensity.Override(night ? .42f : .25f); vg.smoothness.Override(.6f);
            var ca = p.Add<ColorAdjustments>(true); ca.postExposure.Override(night ? -.1f : 0f); ca.contrast.Override(22f); ca.saturation.Override(night ? -6f : 4f); ca.colorFilter.Override(night ? new Color(.88f, .98f, 1f) : Color.white);
            var tm = p.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.Neutral);
            var fg = p.Add<FilmGrain>(true); fg.type.Override(FilmGrainLookup.Thin2); fg.intensity.Override(.22f);
            v.sharedProfile = p;
        }

        // ---------------------------------------------------------------- 纹理
        static Texture2D _cloud, _moon, _array, _streak;
        public static Texture2D CloudTex
        {
            get
            {
                if (_cloud != null) return _cloud;
                int N = 128; _cloud = new Texture2D(N, N, TextureFormat.RGBA32, true); _cloud.wrapMode = TextureWrapMode.Clamp;
                var rnd = new System.Random(5); var blobs = new List<Vector3>();
                for (int i = 0; i < 26; i++) { float a = (float)(rnd.NextDouble() * 6.28), r = (float)Math.Sqrt(rnd.NextDouble()) * .32f; blobs.Add(new Vector3(.5f + Mathf.Cos(a) * r, .5f + Mathf.Sin(a) * r * .7f, .09f + (float)rnd.NextDouble() * .12f)); }
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, w = y / (float)N, d = 0;
                    foreach (var b in blobs) { float dd = Mathf.Sqrt((u - b.x) * (u - b.x) + (w - b.y) * (w - b.y)) / b.z; d += Mathf.Clamp01(1 - dd); }
                    float a = Mathf.Clamp01(d * .75f); a = a * a * (3 - 2 * a); float e = Mathf.Clamp01(Mathf.Sqrt((u - .5f) * (u - .5f) + (w - .5f) * (w - .5f)) * 2f); a *= 1 - e * e;
                    _cloud.SetPixel(x, y, new Color(1, 1, 1, a));
                }
                _cloud.Apply(); return _cloud;
            }
        }
        public static Texture2D MoonTex
        {
            get
            {
                if (_moon != null) return _moon;
                int N = 256; _moon = new Texture2D(N, N, TextureFormat.RGBA32, true); _moon.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = (x - N / 2f) / (N / 2f), w = (y - N / 2f) / (N / 2f), d = Mathf.Sqrt(u * u + w * w);
                    float disc = d < .46f ? 1f : 0f, halo = Mathf.Pow(Mathf.Clamp01(1 - d), 5f) * .35f;
                    float n = Mathf.PerlinNoise(x * .04f + 3, y * .04f + 9) * .6f + Mathf.PerlinNoise(x * .13f, y * .13f) * .3f;
                    float sh = Mathf.Lerp(.7f, 1.05f, n); sh = Mathf.Round(sh * 6f) / 6f;
                    _moon.SetPixel(x, y, new Color(sh, sh * .98f, sh * .9f, Mathf.Clamp01(disc + halo)));
                }
                _moon.Apply(); return _moon;
            }
        }
        /// <summary>灵阵纹理: 同心圆 + 刻度 + 星形 + 噪纹, 金青色。</summary>
        public static Texture2D ArrayTex
        {
            get
            {
                if (_array != null) return _array;
                int N = 1024; _array = new Texture2D(N, N, TextureFormat.RGBA32, true); _array.wrapMode = TextureWrapMode.Clamp; _array.filterMode = FilterMode.Bilinear;
                var px = new Color[N * N]; float[] radii = { .98f, .93f, .78f, .6f, .42f, .26f };
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = (x - N / 2f) / (N / 2f), w = (y - N / 2f) / (N / 2f), d = Mathf.Sqrt(u * u + w * w), ang = Mathf.Atan2(w, u);
                    float a = 0;
                    foreach (var r in radii) a = Mathf.Max(a, Line(d - r, .004f));
                    a = Mathf.Max(a, Line(d - .88f, .0025f) * .7f);
                    float tick = Mathf.Abs(Mathf.Sin(ang * 36)); if (d > .93f && d < .98f) a = Mathf.Max(a, tick > .93f ? .9f : 0);
                    float run = Mathf.Abs(Mathf.Sin(ang * 12 + Mathf.PerlinNoise(d * 18, 3) * 4)); if (d > .6f && d < .78f) a = Mathf.Max(a, run > .86f ? .8f : 0);
                    for (int k = 0; k < 6; k++) { float c = Mathf.Cos(ang - k * Mathf.PI / 3), cut = d * c; if (d < .6f && d > .26f) a = Mathf.Max(a, Line(cut - .45f, .004f) * .8f); }
                    float marb = Mathf.PerlinNoise(u * 9 + 5, w * 9 + 2); if (d < .42f && Mathf.Abs(marb - .5f) < .018f) a = Mathf.Max(a, .75f);
                    float core = Mathf.Pow(Mathf.Clamp01(1 - d * 3.4f), 2.2f); a = Mathf.Max(a, core);
                    float fade = Mathf.Clamp01((1 - d) * 14f);
                    Color c0 = Color.Lerp(new Color(.25f, .95f, 1f), new Color(1f, .85f, .4f), Mathf.Clamp01(d < .3f ? 1 - d * 3 : marb * .6f));
                    px[y * N + x] = new Color(c0.r, c0.g, c0.b, Mathf.Clamp01(a) * fade);
                }
                _array.SetPixels(px); _array.Apply(); return _array;
            }
        }
        static float Line(float dist, float wd) { return Mathf.Clamp01(1 - Mathf.Abs(dist) / wd); }
        public static Texture2D StreakTex
        {
            get
            {
                if (_streak != null) return _streak;
                _streak = new Texture2D(8, 64, TextureFormat.RGBA32, false); _streak.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < 64; y++) for (int x = 0; x < 8; x++) { float xx = Mathf.Pow(1 - Mathf.Abs(x - 3.5f) / 3.5f, 1.5f), yy = Mathf.Sin(Mathf.Pow(y / 63f, 1.3f) * Mathf.PI * .5f); _streak.SetPixel(x, y, new Color(1, 1, 1, xx * yy)); }
                _streak.Apply(); return _streak;
            }
        }
        // 可无缝平铺的分形噪声
        static float TNoise(float u, float v, float s, int seed)
        {
            float x = u * s + seed * 17.3f, y = v * s + seed * 9.1f;
            float a = Mathf.PerlinNoise(x, y), b = Mathf.PerlinNoise(x - s, y), c = Mathf.PerlinNoise(x, y - s), d = Mathf.PerlinNoise(x - s, y - s);
            return a * (1 - u) * (1 - v) + b * u * (1 - v) + c * (1 - u) * v + d * u * v;
        }
        static Texture2D _fogTile, _softPuff, _rainTile, _ring;
        /// <summary>水平云层: 无缝平铺的柔云(密度进 alpha)</summary>
        public static Texture2D FogTileTex
        {
            get
            {
                if (_fogTile != null) return _fogTile;
                int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, true); t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Bilinear;
                var px = new Color[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float n = TNoise(u, v, 4, 1) * .5f + TNoise(u, v, 8, 2) * .28f + TNoise(u, v, 16, 3) * .14f + TNoise(u, v, 32, 4) * .08f;
                    float a = Mathf.SmoothStep(.34f, .78f, n);
                    px[y * N + x] = new Color(1, 1, 1, a);
                }
                t.SetPixels(px); t.Apply(); _fogTile = t; return t;
            }
        }
        /// <summary>单朵柔云(公告牌/粒子): 圆形淡出 × 噪声</summary>
        public static Texture2D SoftPuffTex
        {
            get
            {
                if (_softPuff != null) return _softPuff;
                int N = 128; var t = new Texture2D(N, N, TextureFormat.RGBA32, true); t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
                var px = new Color[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = (x - N / 2f) / (N / 2f), w = (y - N / 2f) / (N / 2f), d = Mathf.Sqrt(u * u + w * w);
                    float n = Mathf.PerlinNoise(x * .05f + 11, y * .05f + 4) * .6f + Mathf.PerlinNoise(x * .12f, y * .12f + 7) * .4f;
                    float r = Mathf.Clamp01(1 - d); r = r * r * (3 - 2 * r);
                    float a = Mathf.Clamp01(r * (.55f + n * .9f) - .05f);
                    px[y * N + x] = new Color(1, 1, 1, a);
                }
                t.SetPixels(px); t.Apply(); _softPuff = t; return t;
            }
        }
        /// <summary>远处雨幕: 无缝竖向细雨丝</summary>
        public static Texture2D RainTileTex
        {
            get
            {
                if (_rainTile != null) return _rainTile;
                int W = 128, H = 256; var t = new Texture2D(W, H, TextureFormat.RGBA32, true); t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Bilinear;
                var px = new Color[W * H]; var rnd = new System.Random(31);
                for (int i = 0; i < 70; i++)
                {
                    int x = rnd.Next(W), y0 = rnd.Next(H), len = 24 + rnd.Next(70); float al = .35f + (float)rnd.NextDouble() * .65f;
                    for (int k = 0; k < len; k++) { int y = (y0 + k) % H; float f = Mathf.Sin(k / (float)len * Mathf.PI); px[y * W + x].a = Mathf.Max(px[y * W + x].a, al * f); px[y * W + (x + 1) % W].a = Mathf.Max(px[y * W + (x + 1) % W].a, al * f * .35f); }
                }
                for (int i = 0; i < px.Length; i++) { px[i].r = px[i].g = px[i].b = 1; }
                t.SetPixels(px); t.Apply(); _rainTile = t; return t;
            }
        }
        public static Texture2D RingTex
        {
            get
            {
                if (_ring != null) return _ring;
                int N = 64; var t = new Texture2D(N, N, TextureFormat.RGBA32, true); t.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float u = (x - N / 2f) / (N / 2f), w = (y - N / 2f) / (N / 2f), d = Mathf.Sqrt(u * u + w * w); t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1 - Mathf.Abs(d - .75f) / .14f) * Mathf.Clamp01((1 - d) * 5))); }
                t.Apply(); _ring = t; return t;
            }
        }

        public static Material FogMat(Texture2D tex, Color c, bool world = false, float tile = .01f, Vector2? scroll = null, float near = 3f, float far0 = 200f, float far1 = 360f, Color? emit = null)
        {
            var m = new Material(Shader.Find("Qingyun/Fog")); m.mainTexture = tex; m.SetColor("_Color", c); m.SetColor("_Emit", emit ?? Color.black);
            m.SetFloat("_Mode", world ? 1 : 0); m.SetFloat("_Tile", tile); var sc = scroll ?? Vector2.zero; m.SetVector("_Scroll", new Vector4(sc.x, sc.y, 0, 0));
            m.SetFloat("_NearFade", near); m.SetFloat("_FarStart", far0); m.SetFloat("_FarEnd", far1); m.renderQueue = 3000; return m;
        }

        // ---------------------------------------------------------------- 山石(噪声塔峰, 顶点色: 底深青 -> 中青绿 -> 顶苔绿)
        public static Mesh RockMesh(int seed, float h, float r, int rings = 11, int seg = 10)
        {
            var rnd = new System.Random(seed); float s0 = (float)rnd.NextDouble() * 50, s1 = (float)rnd.NextDouble() * 50;
            var vs = new List<Vector3>(); var cs = new List<Color>(); var tri = new List<int>();
            Color bot = new Color(.07f, .14f, .21f), mid = new Color(.13f, .32f, .35f), top = new Color(.2f, .4f, .27f), lite = new Color(.32f, .56f, .52f);
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                // Broad shoulders and a fractured, multi-point crest read as an eroded mountain range,
                // instead of a stack of identical pointed cones.
                float prof = Mathf.Max(.12f + .62f * Mathf.Pow(1 - t, .72f) + .26f * (1 - t), .065f);
                float belly = 1 + .17f * Mathf.Sin(t * 8 + s0) * (1 - t);
                for (int j = 0; j < seg; j++)
                {
                    float a = j / (float)seg * Mathf.PI * 2, nx = Mathf.Cos(a), nz = Mathf.Sin(a);
                    float n = Mathf.PerlinNoise(s0 + nx * 1.7f + t * 2.2f, s1 + nz * 1.7f) * 1.3f - .5f;
                    float ridge = Mathf.Abs(Mathf.Sin(a * 4 + s1 + t * 2.4f)) * .13f + Mathf.Abs(Mathf.Sin(a * 7 + s0 - t)) * .055f;
                    float rr = r * prof * belly * (1 + n * .34f + ridge);
                    float crest = Mathf.Sin(a * 3 + s1) * .48f + Mathf.Sin(a * 5 + s0 * .7f) * .2f;
                    float y = t * h + crest * h * .105f * Mathf.SmoothStep(.68f, 1f, t);
                    vs.Add(new Vector3(nx * rr, y, nz * rr));
                    float up = Mathf.Clamp01(t * 1.3f); Color c = up < .5f ? Color.Lerp(bot, mid, up * 2) : Color.Lerp(mid, top, (up - .5f) * 2);
                    c = Color.Lerp(c, lite, Mathf.Clamp01(ridge * 2.2f) * .45f); float strata = Mathf.Sin(y * 1.9f + s0) * .5f + .5f; c *= .88f + strata * .2f; c.a = 1;
                    cs.Add(c);
                }
            }
            for (int i = 0; i < rings; i++) for (int j = 0; j < seg; j++)
            {
                int a = i * seg + j, b = i * seg + (j + 1) % seg, c = (i + 1) * seg + j, d = (i + 1) * seg + (j + 1) % seg;
                tri.Add(a); tri.Add(c); tri.Add(b); tri.Add(b); tri.Add(c); tri.Add(d);
            }
            // Close the summit below the ridgeline, leaving a small fractured crown rather than a sharp apex.
            int ctr = vs.Count; vs.Add(new Vector3(0, h * .9f, 0)); cs.Add(top);
            for (int j = 0; j < seg; j++) { tri.Add(rings * seg + j); tri.Add(ctr); tri.Add(rings * seg + (j + 1) % seg); }
            int bc = vs.Count; vs.Add(new Vector3(0, 0, 0)); cs.Add(bot);
            for (int j = 0; j < seg; j++) { tri.Add(bc); tri.Add(j); tri.Add((j + 1) % seg); }
            var m = new Mesh { name = "rock" }; m.indexFormat = IndexFormat.UInt32; m.SetVertices(vs); m.SetColors(cs); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        static Mesh _roof;
        /// <summary>方锥屋顶(檐口四角略微上挑)。</summary>
        public static Mesh RoofMesh()
        {
            if (_roof != null) return _roof;
            var vs = new List<Vector3>(); var tri = new List<int>(); const int N = 9; Vector3 apex = new Vector3(0, 1, 0);
            for (int j = 0; j < 4; j++)
            {
                float a0 = j * Mathf.PI / 2 + Mathf.PI / 4, a1 = (j + 1) * Mathf.PI / 2 + Mathf.PI / 4;
                Vector3 c0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * 1.4142f, c1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * 1.4142f;
                int baseI = vs.Count;
                for (int k = 0; k <= N; k++)
                {
                    float t = k / (float)N, mid = 1 - Mathf.Abs(t - .5f) * 2; Vector3 e = Vector3.Lerp(c0, c1, t);
                    e.y = .2f - Mathf.Pow(mid, 1.3f) * .12f; vs.Add(e);
                }
                vs.Add(apex); int ai = vs.Count - 1;
                for (int k = 0; k < N; k++) { tri.Add(baseI + k); tri.Add(ai); tri.Add(baseI + k + 1); }
            }
            _roof = new Mesh { name = "roof" }; _roof.SetVertices(vs); _roof.SetTriangles(tri, 0); _roof.RecalculateNormals(); _roof.RecalculateBounds(); return _roof;
        }
        public static GameObject MeshObj(string name, Transform parent, Mesh m, Material mat, Vector3 pos, Vector3 scale, Quaternion? rot = null)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale; if (rot.HasValue) g.transform.localRotation = rot.Value;
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; return g;
        }

        public static GameObject Pine(Transform parent, Vector3 pos, float s, int seed)
        {
            var g = Prim.Empty("pine", parent); g.transform.localPosition = pos; var rnd = new System.Random(seed);
            var bark = _pineBark ?? (_pineBark = Mats.Toon(new Color(.2f, .12f, .1f), .6f));
            var leaf = _pineLeaf ?? (_pineLeaf = Mats.Toon(new Color(.1f, .32f, .22f), .6f));
            Prim.Make(PrimitiveType.Cylinder, g.transform, bark, new Vector3(0, 1.4f * s, 0), new Vector3(.22f * s, 1.4f * s, .22f * s));
            for (int i = 0; i < 4; i++) { float k = 1 - i * .2f; MeshLib.MakeCone(g.transform, leaf, new Vector3((float)(rnd.NextDouble() - .5) * .3f * s, (1.6f + i * .95f) * s, 0), new Vector3(3.2f * k * s, 1.9f * s, 3.2f * k * s)); }
            g.transform.localRotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 360, 0); return g;
        }
        static Material _pineBark, _pineLeaf;
        public static GameObject Pavilion(Transform parent, Vector3 pos, float s)
        {
            var g = Prim.Empty("pavilion", parent); g.transform.localPosition = pos;
            var wall = Mats.Toon(new Color(.92f, .88f, .8f), .5f); var red = Mats.Toon(new Color(.55f, .14f, .12f), .5f); var roof = Mats.Toon(new Color(.18f, .3f, .36f), .6f, null, .8f);
            Prim.Make(PrimitiveType.Cube, g.transform, wall, new Vector3(0, .25f * s, 0), new Vector3(3.6f * s, .5f * s, 3.6f * s));
            for (int i = 0; i < 4; i++) { float x = (i % 2 == 0 ? -1 : 1) * 1.4f * s, z = (i < 2 ? -1 : 1) * 1.4f * s; Prim.Make(PrimitiveType.Cylinder, g.transform, red, new Vector3(x, 1.5f * s, z), new Vector3(.2f * s, 1f * s, .2f * s)); }
            Prim.Make(PrimitiveType.Cube, g.transform, wall, new Vector3(0, 1.4f * s, 0), new Vector3(2.4f * s, 1.8f * s, 2.4f * s));
            MeshObj("roof", g.transform, RoofMesh(), roof, new Vector3(0, 2.4f * s, 0), new Vector3(2.5f * s, 1.5f * s, 2.5f * s));
            MeshObj("roof2", g.transform, RoofMesh(), roof, new Vector3(0, 3.4f * s, 0), new Vector3(1.5f * s, 1.1f * s, 1.5f * s));
            Prim.Make(PrimitiveType.Sphere, g.transform, Mats.Glow(new Color(1f, .75f, .35f, .9f), 2.5f), new Vector3(0, 1.3f * s, 0), Vector3.one * .6f * s);
            return g;
        }
        /// <summary>青绿山峰: 岩体 + 顶部松树 + 亭台 + 山腰松树。</summary>
        public static GameObject Peak(Transform parent, Vector3 pos, float h, float r, int seed, bool detail = true, Material surface = null)
        {
            var g = Prim.Empty("peak", parent); g.transform.position = pos;
            MeshObj("rock", g.transform, RockMesh(seed, h, r, 20, 24), surface ?? Mats.Toon(Color.white, .5f, null, .22f), Vector3.zero, Vector3.one);
            if (!detail) return g;
            var rnd = new System.Random(seed + 1); float topR = r * .2f; int np = 1 + rnd.Next(3);
            for (int i = 0; i < np; i++) { float a = (float)(rnd.NextDouble() * 6.28), d = (float)rnd.NextDouble() * topR * 1.4f; Pine(g.transform, new Vector3(Mathf.Cos(a) * d, h * .94f, Mathf.Sin(a) * d), .75f + (float)rnd.NextDouble() * .45f, seed * 7 + i); }
            // Mountain summits stay natural: temples and houses belong in the valley settlement.
            for (int i = 0; i < 5; i++) { float t = .28f + (float)rnd.NextDouble() * .38f, a = (float)(rnd.NextDouble() * 6.28); float prof = Mathf.Pow(1 - t, .7f) * .85f + .15f * (1 - t); Pine(g.transform, new Vector3(Mathf.Cos(a) * r * prof * .78f, h * t, Mathf.Sin(a) * r * prof * .78f), .9f + (float)rnd.NextDouble() * .35f, seed * 13 + i); }
            return g;
        }

        static Mesh CloudGroundMesh(int seed, float radius)
        {
            const int rings = 24, seg = 72; var v = new List<Vector3>(); var tri = new List<int>(); var uv = new List<Vector2>();
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                for (int j = 0; j < seg; j++)
                {
                    float a = j * Mathf.PI * 2 / seg, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    float noise = Mathf.PerlinNoise(seed + ca * 2.2f + 3f, seed + sa * 2.2f + 7f) - .5f;
                    float rr = radius * t * (1f + noise * .08f);
                    float hills = t < .2f ? 0f : (Mathf.Sin(a * 3f + seed) * 1.7f + noise * 5f) * Mathf.SmoothStep(.2f, 1f, t);
                    v.Add(new Vector3(ca * rr, hills, sa * rr)); uv.Add(new Vector2(ca * rr / 22f, sa * rr / 22f));
                }
            }
            for (int i = 0; i < rings; i++) for (int j = 0; j < seg; j++)
            {
                int a = i * seg + j, b = i * seg + (j + 1) % seg, c = (i + 1) * seg + j, d = (i + 1) * seg + (j + 1) % seg;
                tri.Add(a); tri.Add(b); tri.Add(c); tri.Add(b); tri.Add(d); tri.Add(c);
            }
            var m = new Mesh { name = "CloudSeaValleyGround" }; m.indexFormat = IndexFormat.UInt32; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        static Material[] _villageWalls, _villageRoofs;
        static Material _villageWood, _villageStone, _villageWindow;
        static void EnsureVillageMaterials()
        {
            if(_villageWalls!=null) return;
            Color[] walls={new Color(.72f,.55f,.37f),new Color(.62f,.47f,.34f),new Color(.8f,.67f,.46f)};
            Color[] roofs={new Color(.28f,.19f,.15f),new Color(.36f,.22f,.16f),new Color(.18f,.25f,.25f)};
            _villageWalls=new Material[walls.Length]; _villageRoofs=new Material[roofs.Length];
            for(int i=0;i<walls.Length;i++) _villageWalls[i]=Mats.Toon(walls[i],.55f);
            for(int i=0;i<roofs.Length;i++) _villageRoofs[i]=Mats.Toon(roofs[i],.62f);
            _villageWood=Mats.Toon(new Color(.2f,.12f,.09f)); _villageStone=Mats.Toon(new Color(.39f,.35f,.29f));
            _villageWindow=Mats.Toon(new Color(.83f,.62f,.31f),.2f,new Color(.8f,.4f,.1f));
        }
        static GameObject VillageHouse(Transform parent, Vector3 pos, float scale, int seed)
        {
            var g = Prim.Empty("valleyVillageHouse", parent); g.transform.localPosition = pos;
            EnsureVillageMaterials();
            var wall = _villageWalls[seed % _villageWalls.Length]; var roof = _villageRoofs[seed % _villageRoofs.Length]; var wood = _villageWood;
            var stone = _villageStone;
            Prim.Make(PrimitiveType.Cube,g.transform,stone,new Vector3(0,.14f*scale,0),new Vector3(2.36f,.28f,2.05f)*scale,"stone foundation");
            Prim.Make(PrimitiveType.Cube, g.transform, wall, new Vector3(0,.83f*scale,0), new Vector3(2.2f,1.38f,1.9f)*scale,"plastered walls");
            MeshObj("deep eaved thatch roof",g.transform,RoofMesh(),roof,new Vector3(0,1.47f*scale,0),new Vector3(1.72f*scale,.95f*scale,1.54f*scale));
            // Front porch with two posts and a low raised threshold; the door remains visible from the road.
            Prim.Make(PrimitiveType.Cube,g.transform,wood,new Vector3(0,.34f*scale,1.34f*scale),new Vector3(1.55f,.16f,.72f)*scale,"porch step");
            for(int side=-1;side<=1;side+=2) Prim.Make(PrimitiveType.Cube,g.transform,wood,new Vector3(side*.63f*scale,.77f*scale,1.39f*scale),new Vector3(.09f,1.0f,.09f)*scale,"porch post");
            Prim.Make(PrimitiveType.Cube,g.transform,wood,new Vector3(0,1.27f*scale,1.4f*scale),new Vector3(1.55f,.12f,.12f)*scale,"porch lintel");
            Prim.Make(PrimitiveType.Cube,g.transform,wood,new Vector3(0,.59f*scale,.965f*scale),new Vector3(.43f,.9f,.07f)*scale,"wood door");
            Prim.Make(PrimitiveType.Sphere,g.transform,Mats.Toon(new Color(.73f,.53f,.2f)),new Vector3(.13f*scale,.58f*scale,1.01f*scale),Vector3.one*.055f*scale,"door knob");
            foreach(float side in new[]{-1f,1f})
            {
                float x=side*.72f*scale;
                Prim.Make(PrimitiveType.Cube,g.transform,_villageWindow,new Vector3(x,1.0f*scale,.976f*scale),new Vector3(.36f,.34f,.05f)*scale,"warm window");
                Prim.Make(PrimitiveType.Cube,g.transform,wood,new Vector3(x,1.0f*scale,1.015f*scale),new Vector3(.045f,.43f,.045f)*scale,"window mullion");
                Prim.Make(PrimitiveType.Cube,g.transform,wood,new Vector3(x,1.0f*scale,1.017f*scale),new Vector3(.42f,.045f,.045f)*scale,"window crossbar");
                Prim.Make(PrimitiveType.Cube,g.transform,wood,new Vector3(x,.79f*scale,1.035f*scale),new Vector3(.5f,.055f,.18f)*scale,"window sill");
            }
            Prim.Make(PrimitiveType.Cube,g.transform,wood,new Vector3(0,1.86f*scale,0),new Vector3(.1f,.1f,2.72f)*scale,"roof ridge beam");
            if(seed%3==0) Prim.Make(PrimitiveType.Cube,g.transform,stone,new Vector3(.72f*scale,1.95f*scale,-.35f*scale),new Vector3(.28f,.55f,.3f)*scale,"short chimney");
            if(seed%2==0)
            {
                Prim.Make(PrimitiveType.Cylinder,g.transform,wood,new Vector3(-1.55f*scale,.34f*scale,.4f*scale),new Vector3(.52f,.68f,.52f)*scale,"rain barrel");
                Prim.Make(PrimitiveType.Cube,g.transform,wood,new Vector3(1.48f*scale,.18f*scale,-.38f*scale),new Vector3(.75f,.28f,.52f)*scale,"wood stack");
                for(int k=0;k<3;k++) Prim.Make(PrimitiveType.Cylinder,g.transform,wood,new Vector3((1.22f+k*.23f)*scale,.38f*scale,-.38f*scale),new Vector3(.16f,.85f,.16f)*scale,"firewood");
            }
            return g;
        }

        static void BuildCloudGround(Transform parent)
        {
            const float groundY = -6.3f; const float radius = 360f;
            var g = new GameObject("ValleyGroundAndVillage"); g.transform.SetParent(parent,false); g.transform.localPosition = new Vector3(0,groundY,0);
            var terrain = new GameObject("rollingGrassland"); terrain.transform.SetParent(g.transform,false);
            terrain.AddComponent<MeshFilter>().sharedMesh = CloudGroundMesh(19,radius);
            var rr = terrain.AddComponent<MeshRenderer>(); rr.sharedMaterial = Mats.Textured(LP.GrassTex,new Color(.78f,.84f,.63f),15,15,.82f); rr.shadowCastingMode = ShadowCastingMode.Off;
            // 山体按重叠的山群生成：基座宽、峰线错落，避免地平线像一圈等距尖柱。
            for (int i=0;i<10;i++)
            {
                float a=i*Mathf.PI*2/10f, d=278f+(i%3)*16f, h=25f+(i%4)*4f, r=54f+(i%3)*7f;
                var center = new Vector3(Mathf.Cos(a)*d,-8.2f,Mathf.Sin(a)*d);
                Peak(g.transform,center,h,r,700+i,true);
                var side = new Vector3(-Mathf.Sin(a),0,Mathf.Cos(a));
                Peak(g.transform,center+side*r*.46f,h*.55f,r*.78f,740+i,false);
                Peak(g.transform,center-side*r*.42f,h*.48f,r*.72f,780+i,false);
            }
            var road=Mats.Textured(LP.DirtTex,new Color(.68f,.56f,.4f),1,1,.5f); var pathStone=Mats.Toon(new Color(.43f,.4f,.34f));
            Vector3 PathPoint(float t) => new Vector3(Mathf.Lerp(4f,10f,t)+Mathf.Sin(t*Mathf.PI*2f)*6f*(1f-t),0,Mathf.Lerp(-124f,-77f,t));
            Vector3 prevPath=PathPoint(0);
            for(int i=1;i<=11;i++)
            {
                float t=i/11f; Vector3 p=PathPoint(t);
                var seg=Prim.Make(PrimitiveType.Cube,g.transform,road,(prevPath+p)*.5f+Vector3.up*.015f,new Vector3(3.6f,.07f,Vector3.Distance(prevPath,p)+.8f),"winding dirt road");
                seg.transform.rotation=Quaternion.LookRotation((p-prevPath).normalized,Vector3.up); prevPath=p;
            }
            // Repeated but irregular edge stones keep the path bounded without making a perfect geometric border.
            for(int i=0;i<24;i++)
            {
                float t=(i+.5f)/24f, side=i%2==0?-1f:1f; Vector3 p=PathPoint(t), tangent=(PathPoint(Mathf.Min(1,t+.015f))-PathPoint(Mathf.Max(0,t-.015f))).normalized;
                Vector3 normal=new Vector3(tangent.z,0,-tangent.x);
                var stone=Prim.Make(PrimitiveType.Cube,g.transform,pathStone,p+normal*side*(2.1f+(i%3)*.2f)+Vector3.up*.08f,new Vector3(.38f,.15f,.55f),"roadside stone");
                stone.transform.localRotation=Quaternion.Euler(0,(i*37)%360,0);
            }
            // Keep an open southern approach so the road reaches the shared well instead of running through a doorway.
            for(int i=0;i<8;i++)
            {
                float a=(i+.5f)*Mathf.PI*2/8f, d=22f+(i%3)*4.5f; Vector3 p=new Vector3(10f+Mathf.Cos(a)*d,0,-72f+Mathf.Sin(a)*d);
                var house=VillageHouse(g.transform,p,1.04f+(i%3)*.1f,i);
                Vector3 toward=new Vector3(10f-p.x,0,-72f-p.z); if(toward.sqrMagnitude>.1f) house.transform.rotation=Quaternion.LookRotation(toward.normalized,Vector3.up);
            }
            // Small, bounded kitchen gardens make the village read as a lived-in place rather than props scattered on grass.
            var earth=Mats.Toon(new Color(.3f,.22f,.14f)); var cropA=Mats.Toon(new Color(.3f,.47f,.2f)); var cropB=Mats.Toon(new Color(.57f,.63f,.27f)); var fence=Mats.Toon(new Color(.28f,.19f,.12f));
            for(int plot=0;plot<3;plot++)
            {
                float x=58f,z=-52f+plot*11f;
                Prim.Make(PrimitiveType.Cube,g.transform,earth,new Vector3(x,.055f,z),new Vector3(7f,.11f,5f),"garden soil");
                for(int row=0;row<3;row++)
                {
                    Prim.Make(PrimitiveType.Cube,g.transform,row%2==0?cropA:cropB,new Vector3(x-2.2f+row*2.2f,.24f,z),new Vector3(.22f,.36f,3.8f),"crop row");
                    for(int leaf=0;leaf<5;leaf++) Prim.Make(PrimitiveType.Sphere,g.transform,leaf%2==0?cropA:cropB,new Vector3(x-2.2f+row*2.2f,.43f,z-1.5f+leaf*.7f),new Vector3(.44f,.24f,.5f),"crop leaves");
                }
                for(int post=0;post<4;post++)
                {
                    float px=x-3.6f+(post%2)*7.2f,pz=z-2.6f+(post/2)*5.2f;
                    Prim.Make(PrimitiveType.Cube,g.transform,fence,new Vector3(px,.42f,pz),new Vector3(.12f,.84f,.12f),"garden fence post");
                }
                for(int side=-1;side<=1;side+=2) Prim.Make(PrimitiveType.Cube,g.transform,fence,new Vector3(x+side*3.6f,.34f,z),new Vector3(.1f,.1f,5.1f),"garden rail");
            }
            // A shared stone well and a footpath anchor the village centre.
            var wellStone=Mats.Toon(new Color(.48f,.46f,.39f));
            for(int i=0;i<10;i++){float a=i*Mathf.PI*2/10f;var block=Prim.Make(PrimitiveType.Cube,g.transform,wellStone,new Vector3(10+Mathf.Cos(a)*2.3f,.42f,-72+Mathf.Sin(a)*2.3f),new Vector3(1.48f,.85f,.55f),"village well");block.transform.rotation=Quaternion.Euler(0,-a*Mathf.Rad2Deg-90f,0);}
            Prim.Make(PrimitiveType.Cylinder,g.transform,Mats.Glass(new Color(.12f,.23f,.27f,.85f)),new Vector3(10,.4f,-72),new Vector3(3.2f,.08f,3.2f),"well water");
            // Carry the road the last few steps into the village centre, with individual worn pavers.
            for(int step=0;step<5;step++)
            {
                float z=-76.4f+step*.82f, x=10f+(step%2==0?-.14f:.14f);
                var paver=Prim.Make(PrimitiveType.Cube,g.transform,wellStone,new Vector3(x,.075f,z),new Vector3(1.25f,.13f,.58f),"well approach paver");
                paver.transform.localRotation=Quaternion.Euler(0,(step%2==0?-3f:3f),0);
            }
            for(int i=0;i<10;i++) { float a=i*2.4f; Pine(g.transform,new Vector3(10f+Mathf.Cos(a)*39f,.1f,-72f+Mathf.Sin(a)*35f),.75f+(i%3)*.16f,900+i); }
            for(int i=0;i<5;i++) Lantern(g.transform,new Vector3(-8f+i*7f,.1f,-92f+(i%2)*6f),.9f);
        }

        // ---------------------------------------------------------------- 云海
        /// <summary>云海: 几层缓慢滚动的柔云平面(层间视差) + 若干体积感柔云团。radius 云层半径, n 云团数量基数, tint.a 浓度, drift 滚动方向/快慢。</summary>
        public static void CloudLayer(Transform parent, float y, float radius, int n, int seed, Color tint, float sMin, float sMax, float drift = 0f)
        {
            if (Shader.Find("Qingyun/Fog") == null) return;
            var g = new GameObject("cloudSea"); g.transform.SetParent(parent, false); g.transform.localPosition = new Vector3(0, y, 0);
            float dr = drift == 0 ? .4f : drift; var rnd = new System.Random(seed);
            int layers = 2;      // 原 4 层全屏透明雾面: 减半省填充率, 每层稍浓补回观感
            for (int i = 0; i < layers; i++)
            {
                float k = i / (float)(layers - 1);
                var c = Color.Lerp(new Color(.14f, .3f, .38f), new Color(.5f, .68f, .78f), k); c.a = Mathf.Clamp01(tint.a * (.75f + .4f * k));
                float tile = .0042f + .0021f * i; var sc = new Vector2(.0012f * dr * (1 + i * .5f), .0007f * dr * (i % 2 == 0 ? 1 : -1));
                var mat = FogMat(FogTileTex, c, true, tile, sc, 6f, radius * .55f, radius * 1.15f);
                var pl = GameObject.CreatePrimitive(PrimitiveType.Plane); UnityEngine.Object.Destroy(pl.GetComponent<UnityEngine.Collider>()); pl.transform.SetParent(g.transform, false);
                pl.transform.localPosition = new Vector3(0, i * 2.2f, 0); pl.transform.localScale = new Vector3(radius * .25f, 1, radius * .25f); var r = pl.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            }
            // 云团: 公告牌柔云, 给云面起伏与体积
            int cnt = Mathf.Clamp(n / 3, 10, 22);      // 公告牌云团(各带一个透明材质): 数量减半
            for (int i = 0; i < cnt; i++)
            {
                double a = rnd.NextDouble() * 6.283; float d = Mathf.Sqrt((float)rnd.NextDouble()) * radius * .85f, sz = Mathf.Lerp(sMin, sMax, (float)rnd.NextDouble()) * 1.4f;
                var c = Color.Lerp(new Color(.38f, .56f, .64f), new Color(.78f, .9f, .95f), (float)rnd.NextDouble()); c.a = Mathf.Clamp01(tint.a * .42f);
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.Destroy(q.GetComponent<UnityEngine.Collider>()); q.transform.SetParent(g.transform, false);
                q.transform.localPosition = new Vector3(Mathf.Cos((float)a) * d, 2f + (float)rnd.NextDouble() * 5f, Mathf.Sin((float)a) * d); q.transform.localScale = new Vector3(sz, sz * .55f, 1);
                var r = q.GetComponent<Renderer>(); r.sharedMaterial = FogMat(SoftPuffTex, c, false, 1, null, 8f, radius * .5f, radius * 1.05f); r.shadowCastingMode = ShadowCastingMode.Off; q.AddComponent<Billboard>();
            }
        }
        /// <summary>云海下的雾面: 大圆盘, 填满云团之间的空隙。</summary>
        public static void MistFloor(Transform parent, float y, float radius, Color c)
        {
            Prim.Make(PrimitiveType.Cylinder, parent, Mats.ToonAlpha(c, 0f), new Vector3(0, y, 0), new Vector3(radius * 2, .02f, radius * 2), "mistFloor");
        }

        // ---------------------------------------------------------------- 月亮 / 灵阵 / 剑雨
        public static Material GlowTex(Texture2D t, Color hdr)
        {
            var m = new Material(Shader.Find("Qingyun/Glow") ?? Shader.Find("Sprites/Default")); m.mainTexture = t; if (m.HasProperty("_Color")) m.SetColor("_Color", hdr); else m.color = hdr; return m;
        }
        public static void Moon(Transform parent, Vector3 dir, float size)
        {
            var g = Prim.Empty("moon2", parent); g.transform.position = dir.normalized * 700f; g.transform.localScale = Vector3.one * size;
            // 外圈光晕: 加色软边, HDR 值让泛光继续向外扩散
            var halo = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.Destroy(halo.GetComponent<UnityEngine.Collider>()); halo.transform.SetParent(g.transform, false);
            halo.transform.localScale = Vector3.one * 3.2f;
            var hm = halo.GetComponent<Renderer>(); hm.sharedMaterial = GlowTex(Mats.Soft, new Color(.72f, .82f, .92f, .55f)); hm.shadowCastingMode = ShadowCastingMode.Off; halo.AddComponent<Billboard>();
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.Destroy(q.GetComponent<UnityEngine.Collider>()); q.transform.SetParent(g.transform, false);
            q.GetComponent<Renderer>().sharedMaterial = GlowTex(MoonTex, new Color(1.02f, .98f, .9f, 1f)); q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; q.AddComponent<Billboard>();
        }
        public static GameObject SkyArray(Transform parent, Vector3 pos, float radius)
        {
            var g = Prim.Empty("skyArray", parent); g.transform.position = pos;
            for (int k = 0; k < 2; k++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.Destroy(q.GetComponent<UnityEngine.Collider>()); q.transform.SetParent(g.transform, false);
                q.transform.localPosition = new Vector3(0, -k * 3f, 0); q.transform.localRotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = Vector3.one * radius * (k == 0 ? 2f : 1.35f);
                q.GetComponent<Renderer>().sharedMaterial = GlowTex(ArrayTex, k == 0 ? new Color(1.6f, 1.7f, 1.8f, .95f) : new Color(1.8f, 1.4f, .7f, .7f)); q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                q.AddComponent<Spin>().Speed = k == 0 ? 2.2f : -3.6f;
            }
            return g;
        }
        /// <summary>雨: 近处斜落雨丝(粒子) + 远处雨幕(卷动圆筒) + 地面溅起的水纹。均跟随相机。</summary>
        public static GameObject SwordRain(Transform parent)
        {
            var g = new GameObject("rain"); g.transform.SetParent(parent, false);
            var glow = Shader.Find("Qingyun/Glow") ?? Shader.Find("Sprites/Default");
            // 近处雨丝
            var rm = new Material(glow); rm.mainTexture = StreakTex; if (rm.HasProperty("_Color")) rm.SetColor("_Color", new Color(.62f, .8f, .95f, .55f));
            var rg = new GameObject("drops"); rg.transform.SetParent(g.transform, false); g.AddComponent<RainFollow>(); rg.transform.localPosition = new Vector3(0, 20, 0); rg.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var ps = rg.AddComponent<ParticleSystem>(); ps.Stop();
            var mn = ps.main; mn.loop = true; mn.startLifetime = .9f; mn.startSpeed = new ParticleSystem.MinMaxCurve(30f, 48f); mn.startSize = new ParticleSystem.MinMaxCurve(.007f, .016f); mn.maxParticles = 1400; mn.simulationSpace = ParticleSystemSimulationSpace.World;
            mn.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 1, 1, .08f), new Color(1, 1, 1, .3f));
            var em = ps.emission; em.rateOverTime = 460f;
            var sp = ps.shape; sp.shapeType = ParticleSystemShapeType.Box; sp.scale = new Vector3(34, 34, 1); sp.rotation = new Vector3(10, 0, 0);
            var pr = rg.GetComponent<ParticleSystemRenderer>(); pr.renderMode = ParticleSystemRenderMode.Stretch; pr.lengthScale = 3.2f; pr.velocityScale = .0f; pr.sharedMaterial = rm; ps.Play();
            // 远处雨幕(两层, 不同速度)
            if (Shader.Find("Qingyun/Fog") != null)
                for (int i = 0; i < 2; i++)
                {
                    var cy = GameObject.CreatePrimitive(PrimitiveType.Cylinder); UnityEngine.Object.Destroy(cy.GetComponent<UnityEngine.Collider>()); cy.transform.SetParent(g.transform, false);
                    float R = 34 + i * 38; cy.transform.localPosition = new Vector3(0, 14, 0); cy.transform.localScale = new Vector3(R * 2, 40, R * 2);
                    var mat = FogMat(RainTileTex, new Color(.6f, .78f, .9f, .12f - .04f * i), false, 1, new Vector2(0, -(1.9f + i * .6f)), 8f, R * 1.2f, R * 3f); mat.mainTextureScale = new Vector2(10 + i * 6, 1.4f);
                    var r = cy.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
                }
            // 地面水纹
            {
                var sg = new GameObject("splash"); sg.transform.SetParent(g.transform, false); var f = sg.AddComponent<RainFollow>(); f.XZOnly = true; f.Y = .06f;
                var sm = new Material(glow); sm.mainTexture = RingTex; if (sm.HasProperty("_Color")) sm.SetColor("_Color", new Color(.7f, .88f, 1f, .5f));
                var sps = sg.AddComponent<ParticleSystem>(); sps.Stop();
                var m2 = sps.main; m2.loop = true; m2.startLifetime = .35f; m2.startSpeed = 0; m2.startSize = .5f; m2.maxParticles = 300; m2.simulationSpace = ParticleSystemSimulationSpace.World; m2.startColor = new Color(1, 1, 1, .8f);
                var e2 = sps.emission; e2.rateOverTime = 140; var s2 = sps.shape; s2.shapeType = ParticleSystemShapeType.Circle; s2.radius = 16; s2.rotation = new Vector3(90, 0, 0);
                var sz = sps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, .15f), new Keyframe(1, 1f)));
                var cl = sps.colorOverLifetime; cl.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(.8f, 0), new GradientAlphaKey(0, 1) }); cl.color = gr;
                var spr = sg.GetComponent<ParticleSystemRenderer>(); spr.renderMode = ParticleSystemRenderMode.HorizontalBillboard; spr.sharedMaterial = sm; sps.Play();
            }
            return g;
        }

        static Color MulX(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, c.a); }

        // ---------------------------------------------------------------- 云海夜战场景
        // 低模“山水”小件
        public static void Lantern(Transform parent, Vector3 p, float sc = 1f)
        {
            var st = Mats.Textured(LP.StoneTex, new Color(.55f, .6f, .62f), 1, 1, .5f);
            Prim.Make(PrimitiveType.Cube, parent, st, p + new Vector3(0, .35f * sc, 0), new Vector3(.4f, .7f, .4f) * sc);
            Prim.Make(PrimitiveType.Cube, parent, Mats.Toon(new Color(1f, .8f, .4f), 0, new Color(2.6f, 1.6f, .6f)), p + new Vector3(0, .95f * sc, 0), new Vector3(.34f, .34f, .34f) * sc);
            MeshObj("lanternRoof", parent, RoofMesh(), Mats.Toon(new Color(.2f, .27f, .32f), .5f), p + new Vector3(0, 1.1f * sc, 0), new Vector3(.34f, .3f, .34f) * sc);
        }
        public static void Banner(Transform parent, Vector3 p, Color c, float h = 6f)
        {
            var wood = Mats.Toon(new Color(.25f, .16f, .12f), .5f);
            var gold = Mats.Toon(new Color(.86f, .7f, .3f), .35f, new Color(.12f, .08f, .02f));
            Prim.Make(PrimitiveType.Cylinder, parent, wood, p + new Vector3(0, h / 2, 0), new Vector3(.1f, h / 2, .1f));
            Prim.Make(PrimitiveType.Sphere, parent, gold, p + new Vector3(0, h + .06f, 0), Vector3.one * .17f);
            // 横挑: 让幡布挂在杆上而不是悬空
            var arm = Prim.Make(PrimitiveType.Cylinder, parent, wood, p + new Vector3(.42f, h - .5f, 0), new Vector3(.06f, .46f, .06f));
            arm.transform.rotation = Quaternion.Euler(0, 0, 90);
            Prim.Make(PrimitiveType.Cube, parent, Mats.Toon(c, .6f), p + new Vector3(.44f, h - 1.68f, 0), new Vector3(.72f, 2.24f, .05f), "bannerCloth");
            Prim.Make(PrimitiveType.Cube, parent, gold, p + new Vector3(.44f, h - .56f, 0), new Vector3(.78f, .1f, .07f));
            Prim.Make(PrimitiveType.Cube, parent, gold, p + new Vector3(.44f, h - 2.78f, 0), new Vector3(.76f, .11f, .07f));
            for (int t = -1; t <= 1; t += 2)
                Prim.Make(PrimitiveType.Cylinder, parent, Mats.Toon(MulX(c, .9f), .3f), p + new Vector3(.44f + t * .27f, h - 3.05f, 0), new Vector3(.045f, .12f, .045f));
        }
        public static GameObject Bridge(Transform parent, Vector3 from, Vector3 to)
        {
            var g = Prim.Empty("bridge", parent); var wood = Mats.Textured(LP.WoodTex, new Color(.7f, .5f, .38f), 1, 1, .6f); var rail = Mats.Toon(new Color(.45f, .22f, .16f), .6f);
            var d = to - from; float len = d.magnitude; var dir = d / len; var flat = new Vector3(dir.x, 0, dir.z).normalized; var rot = Quaternion.LookRotation(flat);
            float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            int n = Mathf.CeilToInt(len / 1.1f);
            for (int i = 0; i < n; i++) { var p = from + d * ((i + .5f) / n); Prim.Make(PrimitiveType.Cube, g.transform, wood, p, new Vector3(3f, .18f, 1.0f)).transform.rotation = rot * Quaternion.Euler(pitch, 0, 0); }
            for (int s = -1; s <= 1; s += 2)
            {
                var side = rot * new Vector3(1.45f * s, 0, 0); var a = from + side + Vector3.up * .9f; var b = to + side + Vector3.up * .9f;
                var q = Prim.Make(PrimitiveType.Cube, g.transform, rail, (a + b) / 2, new Vector3(.1f, .1f, (b - a).magnitude)); q.transform.rotation = Quaternion.LookRotation(b - a);
                for (int i = 0; i <= n; i += 4) { var pp = from + d * (i / (float)n) + side; Prim.Make(PrimitiveType.Cube, g.transform, rail, pp + Vector3.up * .45f, new Vector3(.12f, .9f, .12f)); }
            }
            return g;
        }
        public static GameObject Island(Transform parent, Vector3 pos, float r, int seed, bool temple)
        {
            var g = Prim.Empty("island", parent); g.transform.position = pos;
            MeshObj("under", g.transform, RockMesh(seed, r * .82f, r * 1.04f, 12, 14), Mats.Toon(Color.white, .5f, null, .22f), Vector3.zero, Vector3.one, Quaternion.Euler(180, 0, 0));
            Prim.Make(PrimitiveType.Cylinder, g.transform, Mats.Toon(new Color(.2f, .42f, .26f), .6f), new Vector3(0, .12f, 0), new Vector3(r * 2f, .14f, r * 2f), "grass");
            var rnd = new System.Random(seed); int np = 1 + rnd.Next(2);
            for (int i = 0; i < np; i++) { float a = (float)(rnd.NextDouble() * 6.28), d = (float)rnd.NextDouble() * r * .48f; Pine(g.transform, new Vector3(Mathf.Cos(a) * d, .2f, Mathf.Sin(a) * d), .58f + (float)rnd.NextDouble() * .32f, seed + i); }
            if (temple) Pavilion(g.transform, new Vector3(0, .2f, 0), 1.2f);
            var fall = Mats.ToonAlpha(new Color(.65f, .86f, .92f, .2f), .8f);
            Prim.Make(PrimitiveType.Cube, g.transform, fall, new Vector3(r * .7f, -r * .44f, 0), new Vector3(.35f, r * .9f, .32f), "waterfall");
            return g;
        }

        public static GameObject BuildNightBattle(string kind)
        {
            var root = new GameObject("Scenery_" + kind); bool cloud = kind == "cloud";
            var fog = new Color(.045f, .088f, .118f);
            Scenery.SetupLight(root.transform, new Color(.62f, .74f, 1f), .95f, new Color(.13f, .17f, .21f), fog, cloud ? .0062f : .0072f, new Color(.09f, .24f, .33f));
            Scenery.Sun.transform.rotation = Quaternion.Euler(24, 148, 0);
            // 补光: 主光在角色背后, 正面全靠环境光会黑成剪影, 加一盏无阴影冷调补光
            var fillGo = new GameObject("fillLight"); fillGo.transform.SetParent(root.transform, false);
            var fill = fillGo.AddComponent<Light>(); fill.type = LightType.Directional;
            fill.color = new Color(.56f, .72f, .96f); fill.intensity = .42f; fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(16, -34, 0);
            var T = root.transform;
            if (!cloud)
            {
                float R = 44; var stone = Mats.Textured(LP.StoneTex, new Color(.36f, .40f, .41f), 8, 8, .5f); var floor = Mats.Textured(LP.StoneTex, new Color(.30f, .35f, .37f), 16, 16, 0f); var dark = Mats.Textured(LP.StoneTex, new Color(.17f, .22f, .28f), 5, 5, .7f); var rock = Mats.Toon(Color.white, .5f, null, .22f);
                Prim.Make(PrimitiveType.Cylinder, T, floor, new Vector3(0, -.55f, 0), new Vector3(R * 2, .55f, R * 2), "platform");
                Prim.Make(PrimitiveType.Cylinder, T, dark, new Vector3(0, -.5f, -8), new Vector3(20, .56f, 20), "inlay");
                Prim.Make(PrimitiveType.Cylinder, T, stone, new Vector3(0, -.48f, -8), new Vector3(17, .6f, 17), "inlay2");
                Prim.Make(PrimitiveType.Cylinder, T, Mats.Glow(new Color(.4f, 1f, 1f, .55f), 1.6f, false), new Vector3(0, -.19f, -8), new Vector3(18.5f, .01f, 18.5f), "glowRing");
                // Eight low-profile jade sigils make the dueling array readable at ground level.
                var runeMat = Mats.Toon(new Color(.3f, .85f, .9f), .15f, new Color(.18f, .8f, 1.1f));
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * .25f; Vector3 p = new Vector3(Mathf.Cos(a) * 12f, -.12f, -8f + Mathf.Sin(a) * 12f);
                    var mark = Prim.Make(PrimitiveType.Cube, T, runeMat, p, new Vector3(.22f, .025f, 1.25f), "arraySigil");
                    mark.transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                    Prim.Make(PrimitiveType.Sphere, T, runeMat, p + new Vector3(Mathf.Cos(a) * .85f, .14f, Mathf.Sin(a) * .85f), Vector3.one * .16f, "arrayBead");
                }
                MeshObj("underrock", T, RockMesh(77, R * 1.5f, R * .98f, 12, 12), rock, new Vector3(0, -1.1f, 0), Vector3.one, Quaternion.Euler(180, 0, 0));
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * 2 / 8 + .2f; var p = new Vector3(Mathf.Cos(a) * 30, 0, -(Mathf.Sin(a) * 30 - 8));
                    Prim.Make(PrimitiveType.Cube, T, stone, p + Vector3.up * .5f, new Vector3(3.2f, 1f, 3.2f), "base");
                    Prim.Make(PrimitiveType.Cylinder, T, stone, p + Vector3.up * 5f, new Vector3(2.0f, 4.0f, 2.0f), "pillar");
                    Prim.Make(PrimitiveType.Cube, T, dark, p + Vector3.up * 9.2f, new Vector3(3.2f, .5f, 3.2f), "cap");
                    Prim.Make(PrimitiveType.Cube, T, dark, p + Vector3.up * 9.62f, new Vector3(1.15f, .3f, 1.15f), "lampBase");
                    Prim.Make(PrimitiveType.Sphere, T, Mats.Toon(new Color(.6f, .98f, 1f), 0, new Color(1.05f, 2.2f, 2.4f)), p + Vector3.up * 9.98f, Vector3.one * .66f, "lamp");
                }
                // 环形护栏: 96 段首尾相接, 避免过去 24 段稀疏摆放像散落的白色木板
                const int segs = 96;
                for (int i = 0; i < segs; i++)
                {
                    float a = i * Mathf.PI * 2 / segs;
                    var qm = Prim.Make(PrimitiveType.Cube, T, i % 4 < 2 ? stone : dark, new Vector3(Mathf.Cos(a) * (R - .35f), .42f, Mathf.Sin(a) * (R - .35f)), new Vector3(2.95f, .84f, .56f), "rim");
                    qm.transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                    var rail = Prim.Make(PrimitiveType.Cube, T, dark, new Vector3(Mathf.Cos(a) * (R - .35f), .91f, Mathf.Sin(a) * (R - .35f)), new Vector3(3.0f, .16f, .72f), "rail");
                    rail.transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                    if (i % 12 == 0) Lantern(T, new Vector3(Mathf.Cos(a) * (R - .9f), .9f, Mathf.Sin(a) * (R - .9f)), 1.4f);
                }
                for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2 + .8f; Banner(T, new Vector3(Mathf.Cos(a) * 17f, 0, -8 + Mathf.Sin(a) * 17f), i % 2 == 0 ? new Color(.5f, .1f, .12f) : new Color(.12f, .3f, .38f), 7f); }
                for (int i = 0; i < 2; i++) { float a = i * Mathf.PI + 1.6f; var from = new Vector3(Mathf.Cos(a) * (R - 1), -.1f, Mathf.Sin(a) * (R - 1)); var to = new Vector3(Mathf.Cos(a) * (R + 55), 6f + i * 5, Mathf.Sin(a) * (R + 55)); Bridge(T, from, to); }
            }
            if (cloud) BuildCloudGround(T);
            var rnd = new System.Random(cloud ? 3 : 11);
            for (int k = 0; k < 3; k++)
            {
                int n = 7 + k * 3; float dist = 145 + k * 95;
                for (int i = 0; i < n; i++)
                {
                    double a = i * (Math.PI * 2 / n) + rnd.NextDouble() * .35; float d = dist + (float)rnd.NextDouble() * 35, h = 26 + (float)rnd.NextDouble() * 23 + k * 7, r = 34 + (float)rnd.NextDouble() * 24;
                    Vector3 center = new Vector3((float)(Math.Cos(a) * d), -16 + (float)rnd.NextDouble() * 3 - k * 1.5f, (float)(Math.Sin(a) * d));
                    Peak(T, center, h, r, 100 + k * 40 + i, false);
                    Vector3 side = new Vector3(-(float)Math.Sin(a), 0, (float)Math.Cos(a));
                    Peak(T, center + side * (r * .52f), h * .56f, r * .78f, 400 + k * 40 + i, false);
                    if ((i + k) % 2 == 0) Peak(T, center - side * (r * .48f), h * .44f, r * .7f, 600 + k * 40 + i, false);
                }
            }
            for (int i = 0; i < 4; i++) { double a = i * 1.42 + .3; float d = 64 + (i % 2) * 24; Island(T, new Vector3((float)(Math.Cos(a) * d), 8 + (i % 3) * 5, (float)(Math.Sin(a) * d)), 7 + (i % 2) * 2, 300 + i, i == 0); }
            MistFloor(T, cloud ? -11f : -16f, 420, new Color(.16f, .32f, .4f, .95f));
            CloudLayer(T, cloud ? -16f : -14f, 260, 70, 5, new Color(.5f, .68f, .84f, .42f), 34, 62, .5f);
            if (cloud) CloudLayer(T, -10f, 240, 28, 6, new Color(.72f, .88f, 1f, .3f), 30, 58, -.35f);
            if (cloud) { CloudLayer(T, 28f, 220, 18, 8, new Color(.8f, .92f, 1f, .35f), 40, 80, .3f); CloudLayer(T, 78f, 230, 14, 9, new Color(.85f, .95f, 1f, .3f), 50, 90, -.2f); }
            Moon(T, new Vector3(-.5f, .25f, 1f), 200);
            // 雨已取消(不再生成 SwordRain)
            return root;
        }
    }

    public class Spin : MonoBehaviour { public float Speed = 3f; void Update() { transform.Rotate(0, 0, Speed * Time.deltaTime, Space.Self); } }
    public class Drift : MonoBehaviour { public float Speed = .5f; void Update() { transform.Rotate(0, Speed * Time.deltaTime, 0, Space.World); } }
    public class RainFollow : MonoBehaviour { public bool XZOnly; public float Y; void LateUpdate() { var c = Camera.main; if (c != null) { var p = c.transform.position; transform.position = XZOnly ? new Vector3(p.x, Y, p.z) : p; } } }
}
