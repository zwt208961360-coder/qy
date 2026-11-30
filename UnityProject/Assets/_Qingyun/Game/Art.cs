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
                for (int y = 0; y < 64; y++) for (int x = 0; x < 8; x++) { float xx = 1 - Mathf.Abs(x - 3.5f) / 3.5f, yy = Mathf.Pow(y / 63f, 1.6f); _streak.SetPixel(x, y, new Color(1, 1, 1, xx * yy)); }
                _streak.Apply(); return _streak;
            }
        }

        // ---------------------------------------------------------------- 山石(噪声塔峰, 顶点色: 底深青 -> 中青绿 -> 顶苔绿)
        public static Mesh RockMesh(int seed, float h, float r, int rings = 11, int seg = 10)
        {
            var rnd = new System.Random(seed); float s0 = (float)rnd.NextDouble() * 50, s1 = (float)rnd.NextDouble() * 50;
            var vs = new List<Vector3>(); var cs = new List<Color>(); var tri = new List<int>();
            Color bot = new Color(.07f, .14f, .21f), mid = new Color(.13f, .32f, .35f), top = new Color(.2f, .4f, .27f), lite = new Color(.32f, .56f, .52f);
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings, y = t * h;
                float prof = Mathf.Max(Mathf.Pow(1 - t, .7f) * .85f + .15f * (1 - t), .05f);
                float belly = 1 + .25f * Mathf.Sin(t * 9 + s0) * (1 - t);
                for (int j = 0; j < seg; j++)
                {
                    float a = j / (float)seg * Mathf.PI * 2, nx = Mathf.Cos(a), nz = Mathf.Sin(a);
                    float n = Mathf.PerlinNoise(s0 + nx * 1.7f + t * 2.2f, s1 + nz * 1.7f) * 1.3f - .5f;
                    float ridge = Mathf.Abs(Mathf.Sin(a * 5 + s1 + t * 3)) * .22f;
                    float rr = r * prof * belly * (1 + n * .5f + ridge);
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
            int ctr = vs.Count; vs.Add(new Vector3(0, h * 1.02f, 0)); cs.Add(top);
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
        static GameObject MeshObj(string name, Transform parent, Mesh m, Material mat, Vector3 pos, Vector3 scale, Quaternion? rot = null)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale; if (rot.HasValue) g.transform.localRotation = rot.Value;
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; return g;
        }

        public static GameObject Pine(Transform parent, Vector3 pos, float s, int seed)
        {
            var g = Prim.Empty("pine", parent); g.transform.localPosition = pos; var rnd = new System.Random(seed);
            var bark = Mats.Toon(new Color(.2f, .12f, .1f), .6f); var leaf = Mats.Toon(new Color(.1f, .32f, .22f), .6f);
            Prim.Make(PrimitiveType.Cylinder, g.transform, bark, new Vector3(0, 1.4f * s, 0), new Vector3(.22f * s, 1.4f * s, .22f * s));
            for (int i = 0; i < 4; i++) { float k = 1 - i * .2f; MeshLib.MakeCone(g.transform, leaf, new Vector3((float)(rnd.NextDouble() - .5) * .3f * s, (1.6f + i * .95f) * s, 0), new Vector3(3.2f * k * s, 1.9f * s, 3.2f * k * s)); }
            g.transform.localRotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 360, 0); return g;
        }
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
        public static GameObject Peak(Transform parent, Vector3 pos, float h, float r, int seed, bool detail = true)
        {
            var g = Prim.Empty("peak", parent); g.transform.position = pos;
            MeshObj("rock", g.transform, RockMesh(seed, h, r), Mats.Toon(Color.white, .5f, null, .22f), Vector3.zero, Vector3.one);
            if (!detail) return g;
            var rnd = new System.Random(seed + 1); float topR = r * .22f; int np = 3 + rnd.Next(4);
            for (int i = 0; i < np; i++) { float a = (float)(rnd.NextDouble() * 6.28), d = (float)rnd.NextDouble() * topR * 2.4f; Pine(g.transform, new Vector3(Mathf.Cos(a) * d, h * .995f, Mathf.Sin(a) * d), .8f + (float)rnd.NextDouble() * .7f, seed * 7 + i); }
            if (r > 6 && rnd.NextDouble() < .75) Pavilion(g.transform, new Vector3(topR * .6f, h * .99f, 0), 1.1f);
            for (int i = 0; i < 4; i++) { float t = .35f + (float)rnd.NextDouble() * .3f, a = (float)(rnd.NextDouble() * 6.28); float prof = Mathf.Pow(1 - t, .7f) * .85f + .15f * (1 - t); Pine(g.transform, new Vector3(Mathf.Cos(a) * r * prof * .85f, h * t, Mathf.Sin(a) * r * prof * .85f), 1.1f, seed * 13 + i); }
            return g;
        }

        // ---------------------------------------------------------------- 云海
        public static void CloudLayer(Transform parent, float y, float radius, int n, int seed, Color tint, float sMin, float sMax, float drift = 0f)
        {
            var mesh = LP.CloudField(seed, n, radius, sMin * .6f, sMax * .6f, .32f, new Color(.86f, .95f, 1f), new Color(.22f, .36f, .44f), 2.5f);
            var mat = Mats.ToonAlpha(new Color(1, 1, 1, Mathf.Clamp01(tint.a + .1f)), .2f, false); mat.SetColor("_Emission", new Color(.3f, .42f, .48f));
            var g = new GameObject("cloudLayer"); g.transform.SetParent(parent, false); g.transform.localPosition = new Vector3(0, y, 0);
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
            if (drift != 0) g.AddComponent<Drift>().Speed = drift;
        }
        /// <summary>云海下的雾面: 大圆盘, 填满云团之间的空隙。</summary>
        public static void MistFloor(Transform parent, float y, float radius, Color c)
        {
            Prim.Make(PrimitiveType.Cylinder, parent, Mats.ToonAlpha(c, 0f), new Vector3(0, y, 0), new Vector3(radius * 2, .02f, radius * 2), "mistFloor");
        }

        // ---------------------------------------------------------------- 月亮 / 灵阵 / 剑雨
        static Material GlowTex(Texture2D t, Color hdr)
        {
            var m = new Material(Shader.Find("Qingyun/Glow") ?? Shader.Find("Sprites/Default")); m.mainTexture = t; if (m.HasProperty("_Color")) m.SetColor("_Color", hdr); else m.color = hdr; return m;
        }
        public static void Moon(Transform parent, Vector3 dir, float size)
        {
            var g = Prim.Empty("moon2", parent); g.transform.position = dir.normalized * 700f; g.transform.localScale = Vector3.one * size;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.Destroy(q.GetComponent<UnityEngine.Collider>()); q.transform.SetParent(g.transform, false);
            q.GetComponent<Renderer>().sharedMaterial = GlowTex(MoonTex, new Color(.9f, .92f, .88f, 1f)); q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; q.AddComponent<Billboard>();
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
        /// <summary>剑雨 + 雨丝: 跟随相机的下落粒子。</summary>
        public static GameObject SwordRain(Transform parent)
        {
            var g = new GameObject("rain"); g.transform.SetParent(parent, false); g.AddComponent<RainFollow>();
            var rm = new Material(Shader.Find("Qingyun/Glow") ?? Shader.Find("Sprites/Default")); rm.mainTexture = Texture2D.whiteTexture; if (rm.HasProperty("_Color")) rm.SetColor("_Color", new Color(.55f, .8f, .9f, .32f));
            var rg = new GameObject("drops"); rg.transform.SetParent(g.transform, false); rg.transform.localPosition = new Vector3(0, 24, 0); rg.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var ps = rg.AddComponent<ParticleSystem>(); ps.Stop();
            var mn = ps.main; mn.loop = true; mn.startLifetime = 1.0f; mn.startSpeed = 40f; mn.startSize = .035f; mn.maxParticles = 700; mn.simulationSpace = ParticleSystemSimulationSpace.World; mn.startColor = Color.white;
            var em = ps.emission; em.rateOverTime = 420f;
            var sp = ps.shape; sp.shapeType = ParticleSystemShapeType.Box; sp.scale = new Vector3(46, 46, 1); sp.rotation = new Vector3(8, 0, 0);
            var pr = rg.GetComponent<ParticleSystemRenderer>(); pr.renderMode = ParticleSystemRenderMode.Stretch; pr.lengthScale = 2.4f; pr.velocityScale = .02f; pr.sharedMaterial = rm; ps.Play();
            return g;
        }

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
            Prim.Make(PrimitiveType.Cylinder, parent, Mats.Toon(new Color(.25f, .16f, .12f), .5f), p + new Vector3(0, h / 2, 0), new Vector3(.12f, h / 2, .12f));
            Prim.Make(PrimitiveType.Cube, parent, Mats.Toon(c, .6f), p + new Vector3(.55f, h - 1.3f, 0), new Vector3(1.1f, 2.2f, .06f));
            Prim.Make(PrimitiveType.Cube, parent, Mats.Toon(new Color(.9f, .75f, .3f), .4f), p + new Vector3(.55f, h - 2.4f, 0), new Vector3(1.1f, .12f, .08f));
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
            MeshObj("under", g.transform, RockMesh(seed, r * 1.7f, r * .98f, 10, 10), Mats.Toon(Color.white, .5f, null, .22f), Vector3.zero, Vector3.one, Quaternion.Euler(180, 0, 0));
            Prim.Make(PrimitiveType.Cylinder, g.transform, Mats.Toon(new Color(.2f, .42f, .26f), .6f), new Vector3(0, .12f, 0), new Vector3(r * 2f, .14f, r * 2f), "grass");
            var rnd = new System.Random(seed); int np = 2 + rnd.Next(4);
            for (int i = 0; i < np; i++) { float a = (float)(rnd.NextDouble() * 6.28), d = (float)rnd.NextDouble() * r * .7f; Pine(g.transform, new Vector3(Mathf.Cos(a) * d, .2f, Mathf.Sin(a) * d), .8f + (float)rnd.NextDouble() * .6f, seed + i); }
            if (temple) Pavilion(g.transform, new Vector3(0, .2f, 0), 1.2f);
            Prim.Make(PrimitiveType.Cube, g.transform, Mats.ToonAlpha(new Color(.75f, .95f, 1f, .5f), .8f), new Vector3(r * .85f, -r * .95f, 0), new Vector3(.9f, r * 1.9f, .5f), "waterfall");
            return g;
        }

        public static GameObject BuildNightBattle(string kind)
        {
            var root = new GameObject("Scenery_" + kind); bool cloud = kind == "cloud";
            var fog = new Color(.035f, .1f, .14f);
            Scenery.SetupLight(root.transform, new Color(.55f, .7f, 1f), .8f, new Color(.12f, .18f, .24f), fog, cloud ? .0075f : .009f, new Color(.1f, .3f, .4f));
            Scenery.Sun.transform.rotation = Quaternion.Euler(38, 150, 0);
            var T = root.transform;
            if (!cloud)
            {
                float R = 44; var stone = Mats.Textured(LP.StoneTex, new Color(.36f, .43f, .46f), 10, 10, .7f); var floor = Mats.Textured(LP.StoneTex, new Color(.3f, .37f, .4f), 22, 22, 0f); var dark = Mats.Textured(LP.StoneTex, new Color(.17f, .22f, .28f), 5, 5, .7f); var rock = Mats.Toon(Color.white, .5f, null, .22f);
                Prim.Make(PrimitiveType.Cylinder, T, floor, new Vector3(0, -.55f, 0), new Vector3(R * 2, .55f, R * 2), "platform");
                Prim.Make(PrimitiveType.Cylinder, T, dark, new Vector3(0, -.5f, -8), new Vector3(20, .56f, 20), "inlay");
                Prim.Make(PrimitiveType.Cylinder, T, stone, new Vector3(0, -.48f, -8), new Vector3(17, .6f, 17), "inlay2");
                Prim.Make(PrimitiveType.Cylinder, T, Mats.Glow(new Color(.4f, 1f, 1f, .55f), 1.6f, false), new Vector3(0, -.19f, -8), new Vector3(18.5f, .01f, 18.5f), "glowRing");
                MeshObj("underrock", T, RockMesh(77, R * 1.5f, R * .98f, 12, 12), rock, new Vector3(0, -1.1f, 0), Vector3.one, Quaternion.Euler(180, 0, 0));
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * 2 / 8 + .2f; var p = new Vector3(Mathf.Cos(a) * 30, 0, -(Mathf.Sin(a) * 30 - 8));
                    Prim.Make(PrimitiveType.Cube, T, stone, p + Vector3.up * .5f, new Vector3(3.2f, 1f, 3.2f), "base");
                    Prim.Make(PrimitiveType.Cylinder, T, stone, p + Vector3.up * 5f, new Vector3(2.0f, 4.0f, 2.0f), "pillar");
                    Prim.Make(PrimitiveType.Cube, T, dark, p + Vector3.up * 9.2f, new Vector3(3.2f, .5f, 3.2f), "cap");
                    Prim.Make(PrimitiveType.Cube, T, Mats.Toon(new Color(.6f, 1f, 1f), 0, new Color(1.2f, 2.6f, 2.8f)), p + Vector3.up * 10.2f, new Vector3(.8f, .8f, .8f), "lamp");
                }
                for (int i = 0; i < 24; i++)
                {
                    float a = i * Mathf.PI * 2 / 24; var q = Prim.Make(PrimitiveType.Cube, T, i % 2 == 0 ? stone : dark, new Vector3(Mathf.Cos(a) * (R - .3f), .45f, Mathf.Sin(a) * (R - .3f)), new Vector3(3.4f, .9f, .6f)); q.transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                    if (i % 3 == 0) Lantern(T, new Vector3(Mathf.Cos(a) * (R - .6f), .9f, Mathf.Sin(a) * (R - .6f)), 1.4f);
                }
                for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2 + .8f; Banner(T, new Vector3(Mathf.Cos(a) * 17f, 0, -8 + Mathf.Sin(a) * 17f), i % 2 == 0 ? new Color(.5f, .1f, .12f) : new Color(.12f, .3f, .38f), 7f); }
                for (int i = 0; i < 2; i++) { float a = i * Mathf.PI + 1.6f; var from = new Vector3(Mathf.Cos(a) * (R - 1), -.1f, Mathf.Sin(a) * (R - 1)); var to = new Vector3(Mathf.Cos(a) * (R + 55), 6f + i * 5, Mathf.Sin(a) * (R + 55)); Bridge(T, from, to); }
            }
            var rnd = new System.Random(cloud ? 3 : 11);
            for (int k = 0; k < 3; k++)
            {
                int n = 9 + k * 5; float dist = 95 + k * 70;
                for (int i = 0; i < n; i++)
                {
                    double a = i * (Math.PI * 2 / n) + rnd.NextDouble() * .5; float d = dist + (float)rnd.NextDouble() * 45, h = 40 + (float)rnd.NextDouble() * 90 + k * 25, r = 8 + (float)rnd.NextDouble() * 12;
                    Peak(T, new Vector3((float)(Math.Cos(a) * d), -24 + (float)rnd.NextDouble() * 18 - k * 8, (float)(Math.Sin(a) * d)), h, r, 100 + k * 40 + i, k == 0);
                }
            }
            for (int i = 0; i < 7; i++) { double a = i * .9 + .3; float d = 55 + (i % 3) * 22; Island(T, new Vector3((float)(Math.Cos(a) * d), 10 + (i % 4) * 7, (float)(Math.Sin(a) * d)), 5 + (i % 3) * 2, 300 + i, i % 2 == 0); }
            MistFloor(T, cloud ? -11f : -16f, 420, new Color(.16f, .32f, .4f, .95f));
            CloudLayer(T, cloud ? -9f : -14f, 260, 70, 5, new Color(.8f, .95f, 1f, .8f), 40, 80, .5f);
            CloudLayer(T, -2f, 240, 28, 6, new Color(.7f, .9f, 1f, .5f), 40, 80, -.35f);
            if (cloud) { CloudLayer(T, 28f, 220, 18, 8, new Color(.8f, .92f, 1f, .35f), 40, 80, .3f); CloudLayer(T, 78f, 230, 14, 9, new Color(.85f, .95f, 1f, .3f), 50, 90, -.2f); }
            Moon(T, new Vector3(-.5f, .25f, 1f), 200);
            SwordRain(T);
            return root;
        }
    }

    public class Spin : MonoBehaviour { public float Speed = 3f; void Update() { transform.Rotate(0, 0, Speed * Time.deltaTime, Space.Self); } }
    public class Drift : MonoBehaviour { public float Speed = .5f; void Update() { transform.Rotate(0, Speed * Time.deltaTime, 0, Space.World); } }
    public class RainFollow : MonoBehaviour { void LateUpdate() { var c = Camera.main; if (c != null) transform.position = c.transform.position; } }
}
