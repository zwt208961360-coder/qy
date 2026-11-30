import io
G = 'C:/QingyunUnity/UnityProject/Assets/_Qingyun/Game/'
def rd(p): return io.open(p, encoding='utf8').read()
def wr(p, s): io.open(p, 'w', encoding='utf8', newline='').write(s)

p = G + 'Art.cs'; s = rd(p)

# --- post
a = s.index('            var bl = p.Add<Bloom>(true);'); b = s.index('            v.sharedProfile = p;')
s = s[:a] + """            var bl = p.Add<Bloom>(true); bl.threshold.Override(1.05f); bl.intensity.Override(night ? .9f : .4f); bl.scatter.Override(.6f); bl.tint.Override(new Color(.85f, 1f, 1f));
            var vg = p.Add<Vignette>(true); vg.intensity.Override(night ? .42f : .25f); vg.smoothness.Override(.6f);
            var ca = p.Add<ColorAdjustments>(true); ca.postExposure.Override(night ? -.25f : 0f); ca.contrast.Override(22f); ca.saturation.Override(night ? -6f : 4f); ca.colorFilter.Override(night ? new Color(.88f, .98f, 1f) : Color.white);
            var tm = p.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.Neutral);
            var fg = p.Add<FilmGrain>(true); fg.type.Override(FilmGrainLookup.Thin2); fg.intensity.Override(.22f);
""" + s[b:]

# --- cloud layer
a = s.index('        public static void CloudLayer('); b = s.index('        // ---------------------------------------------------------------- 月亮')
s = s[:a] + """        public static void CloudLayer(Transform parent, float y, float radius, int n, int seed, Color tint, float sMin, float sMax, float drift = 0f)
        {
            var mesh = LP.CloudField(seed, n, radius, sMin * .6f, sMax * .6f, .32f, new Color(.86f * tint.r + .14f, .95f * tint.g + .05f, 1f), new Color(.14f * tint.r, .3f * tint.g, .38f * tint.b), 2.5f);
            var mat = Mats.ToonAlpha(new Color(1, 1, 1, Mathf.Clamp01(tint.a + .15f)), .5f);
            var g = new GameObject("cloudLayer"); g.transform.SetParent(parent, false); g.transform.localPosition = new Vector3(0, y, 0);
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
            if (drift != 0) g.AddComponent<Drift>().Speed = drift;
        }
        /// <summary>云海下的雾面: 大圆盘, 填满云团之间的空隙。</summary>
        public static void MistFloor(Transform parent, float y, float radius, Color c)
        {
            Prim.Make(PrimitiveType.Cylinder, parent, Mats.ToonAlpha(c, 0f), new Vector3(0, y, 0), new Vector3(radius * 2, .02f, radius * 2), "mistFloor");
        }

""" + s[b:]

s = s.replace('float disc = Mathf.Clamp01((.5f - d) * 60f), halo = Mathf.Pow(Mathf.Clamp01(1 - d), 3.2f) * .75f;', 'float disc = d < .46f ? 1f : 0f, halo = Mathf.Pow(Mathf.Clamp01(1 - d), 5f) * .35f;')
s = s.replace('float sh = Mathf.Lerp(.82f, 1.08f, n);', 'float sh = Mathf.Lerp(.7f, 1.05f, n); sh = Mathf.Round(sh * 6f) / 6f;')

# --- rain
a = s.index('        public static GameObject SwordRain('); b = s.index('        // ---------------------------------------------------------------- 云海夜战场景')
s = s[:a] + """        public static GameObject SwordRain(Transform parent)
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

""" + s[b:]

# --- battle scene
a = s.index('        public static GameObject BuildNightBattle(')
b = s.index('    public class Spin')
s = s[:a] + io.open('C:/QingyunUnity/cmd/scene_part.cs', encoding='utf8').read() + s[b:]
s = s.replace('int rings = 18, int seg = 22', 'int rings = 11, int seg = 10')
wr(p, s)

p = G + 'Scenery.cs'; s = rd(p)
s = s.replace('public static void CloudSea(Transform parent, float y, float radius, int n, int seed, float opacity, float sizeMin, float sizeMax)\n        {', 'public static void CloudSea(Transform parent, float y, float radius, int n, int seed, float opacity, float sizeMin, float sizeMax)\n        {\n            if (Shader.Find("Qingyun/Toon") != null && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null) { Art.MistFloor(parent, y - 2f, radius * 2.4f, new Color(.1f, .28f, .34f, .72f)); Art.CloudLayer(parent, y, radius, Mathf.Max(30, n / 3), seed, new Color(.8f, .95f, 1f, opacity), sizeMin, sizeMax, .4f); return; }')
s = s.replace('public static void Moon(Transform parent)\n        {', 'public static void Moon(Transform parent)\n        {\n            if (Shader.Find("Qingyun/Glow") != null && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null) { Art.Moon(parent, new Vector3(-.5f, .25f, 1f), 200); return; }')
wr(p, s)

p = G + '../Editor/QingyunSetup.cs'; s = rd(p)
s = s.replace('asset.supportsHDR = true; asset.msaaSampleCount = 4; asset.shadowDistance = 80f;', 'asset.supportsHDR = true; asset.msaaSampleCount = 1; asset.shadowDistance = 80f;')
s = s.replace('            GraphicsSettings.defaultRenderPipeline = asset;', '            asset.renderScale = .6f; asset.upscalingFilter = UpscalingFilterSelection.Point; asset.msaaSampleCount = 1; EditorUtility.SetDirty(asset);\n            GraphicsSettings.defaultRenderPipeline = asset;')
wr(p, s)
print('patched')
