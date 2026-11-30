import io
G = 'C:/QingyunUnity/UnityProject/Assets/_Qingyun/Game/'
def rd(p): return io.open(p, encoding='utf8').read()
def wr(p, s): io.open(p, 'w', encoding='utf8', newline='').write(s)

p = G + 'Art.cs'; s = rd(p)

# ---- textures: add after StreakTex property
a = s.index('        public static Texture2D StreakTex')
b = s.index('        // ---------------------------------------------------------------- 山石')
tex = '''        public static Texture2D StreakTex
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

'''
s = s[:a] + tex + s[b:]

# ---- cloud layers / mist floor: new implementation
a = s.index('        public static void CloudLayer('); b = s.index('        /// <summary>云海下的雾面')
cl = '''        /// <summary>云海: 几层缓慢滚动的柔云平面(层间视差) + 若干体积感柔云团。radius 云层半径, n 云团数量基数, tint.a 浓度, drift 滚动方向/快慢。</summary>
        public static void CloudLayer(Transform parent, float y, float radius, int n, int seed, Color tint, float sMin, float sMax, float drift = 0f)
        {
            if (Shader.Find("Qingyun/Fog") == null) return;
            var g = new GameObject("cloudSea"); g.transform.SetParent(parent, false); g.transform.localPosition = new Vector3(0, y, 0);
            float dr = drift == 0 ? .4f : drift; var rnd = new System.Random(seed);
            int layers = 4;
            for (int i = 0; i < layers; i++)
            {
                float k = i / (float)(layers - 1);
                var c = Color.Lerp(new Color(.17f, .34f, .42f), new Color(.62f, .8f, .88f), k); c.a = Mathf.Clamp01(tint.a * (.55f + .4f * k));
                float tile = .0042f + .0021f * i; var sc = new Vector2(.0012f * dr * (1 + i * .5f), .0007f * dr * (i % 2 == 0 ? 1 : -1));
                var mat = FogMat(FogTileTex, c, true, tile, sc, 6f, radius * .55f, radius * 1.15f);
                var pl = GameObject.CreatePrimitive(PrimitiveType.Plane); UnityEngine.Object.Destroy(pl.GetComponent<UnityEngine.Collider>()); pl.transform.SetParent(g.transform, false);
                pl.transform.localPosition = new Vector3(0, i * 2.2f, 0); pl.transform.localScale = new Vector3(radius * .25f, 1, radius * .25f); var r = pl.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            }
            // 云团: 公告牌柔云, 给云面起伏与体积
            int cnt = Mathf.Clamp(n / 2, 14, 46);
            for (int i = 0; i < cnt; i++)
            {
                double a = rnd.NextDouble() * 6.283; float d = Mathf.Sqrt((float)rnd.NextDouble()) * radius * .85f, sz = Mathf.Lerp(sMin, sMax, (float)rnd.NextDouble()) * 1.4f;
                var c = Color.Lerp(new Color(.38f, .56f, .64f), new Color(.78f, .9f, .95f), (float)rnd.NextDouble()); c.a = Mathf.Clamp01(tint.a * .42f);
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.Destroy(q.GetComponent<UnityEngine.Collider>()); q.transform.SetParent(g.transform, false);
                q.transform.localPosition = new Vector3(Mathf.Cos((float)a) * d, 2f + (float)rnd.NextDouble() * 5f, Mathf.Sin((float)a) * d); q.transform.localScale = new Vector3(sz, sz * .55f, 1);
                var r = q.GetComponent<Renderer>(); r.sharedMaterial = FogMat(SoftPuffTex, c, false, 1, null, 8f, radius * .5f, radius * 1.05f); r.shadowCastingMode = ShadowCastingMode.Off; q.AddComponent<Billboard>();
            }
        }
'''
s = s[:a] + cl + s[b:]

# ---- rain
a = s.index('        /// <summary>剑雨 + 雨丝'); b = s.index('        // ---------------------------------------------------------------- 云海夜战场景')
rain = '''        /// <summary>雨: 近处斜落雨丝(粒子) + 远处雨幕(卷动圆筒) + 地面溅起的水纹。均跟随相机。</summary>
        public static GameObject SwordRain(Transform parent)
        {
            var g = new GameObject("rain"); g.transform.SetParent(parent, false);
            var glow = Shader.Find("Qingyun/Glow") ?? Shader.Find("Sprites/Default");
            // 近处雨丝
            var rm = new Material(glow); rm.mainTexture = StreakTex; if (rm.HasProperty("_Color")) rm.SetColor("_Color", new Color(.62f, .8f, .95f, .55f));
            var rg = new GameObject("drops"); rg.transform.SetParent(g.transform, false); g.AddComponent<RainFollow>(); rg.transform.localPosition = new Vector3(0, 20, 0); rg.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var ps = rg.AddComponent<ParticleSystem>(); ps.Stop();
            var mn = ps.main; mn.loop = true; mn.startLifetime = .9f; mn.startSpeed = new ParticleSystem.MinMaxCurve(30f, 48f); mn.startSize = new ParticleSystem.MinMaxCurve(.012f, .03f); mn.maxParticles = 1400; mn.simulationSpace = ParticleSystemSimulationSpace.World;
            mn.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 1, 1, .15f), new Color(1, 1, 1, .6f));
            var em = ps.emission; em.rateOverTime = 900f;
            var sp = ps.shape; sp.shapeType = ParticleSystemShapeType.Box; sp.scale = new Vector3(34, 34, 1); sp.rotation = new Vector3(10, 0, 0);
            var pr = rg.GetComponent<ParticleSystemRenderer>(); pr.renderMode = ParticleSystemRenderMode.Stretch; pr.lengthScale = 3.2f; pr.velocityScale = .0f; pr.sharedMaterial = rm; ps.Play();
            // 远处雨幕(两层, 不同速度)
            if (Shader.Find("Qingyun/Fog") != null)
                for (int i = 0; i < 2; i++)
                {
                    var cy = GameObject.CreatePrimitive(PrimitiveType.Cylinder); UnityEngine.Object.Destroy(cy.GetComponent<UnityEngine.Collider>()); cy.transform.SetParent(g.transform, false);
                    float R = 34 + i * 38; cy.transform.localPosition = new Vector3(0, 14, 0); cy.transform.localScale = new Vector3(R * 2, 40, R * 2);
                    var mat = FogMat(RainTileTex, new Color(.6f, .78f, .9f, .26f - .08f * i), false, 1, new Vector2(0, -(1.9f + i * .6f)), 8f, R * 1.2f, R * 3f); mat.mainTextureScale = new Vector2(10 + i * 6, 1.4f);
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

'''
s = s[:a] + rain + s[b:]
s = s.replace('public class RainFollow : MonoBehaviour { void LateUpdate() { var c = Camera.main; if (c != null) transform.position = c.transform.position; } }',
 'public class RainFollow : MonoBehaviour { public bool XZOnly; public float Y; void LateUpdate() { var c = Camera.main; if (c != null) { var p = c.transform.position; transform.position = XZOnly ? new Vector3(p.x, Y, p.z) : p; } } }')
wr(p, s)
print('art ok')
