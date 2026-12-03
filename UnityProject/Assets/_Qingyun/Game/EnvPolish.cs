using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 场景氛围补丁(只改画面, 不碰碰撞/耐久): 场景建好后由 GameApp.BuildScene 调一次。
    /// 便宜手段: 远景"雾带"圆环(一圈开口圆筒, 一张渐变噪声贴图, 每圈 1 个 draw call) 让山脚化进雾里(水墨层次),
    /// 天空地平线颜色按场景定, 后处理分离色调(冷暗部/暖亮部, 走 LUT 不加 pass), 修复主光被旧场景一起销毁的问题。
    /// </summary>
    public static class EnvPolish
    {
        // 共享: 一张贴图 + 按颜色缓存的材质(换场景不重复 new)
        static Texture2D _haze;
        static readonly System.Collections.Generic.Dictionary<Color, Material> _hazeMats = new System.Collections.Generic.Dictionary<Color, Material>();
        static Mesh _ringMesh;

        /// <summary>雾带贴图: 底部浓、顶部按起伏的"山岚线"淡出; u 方向无缝(整数频率正弦)。</summary>
        static Texture2D HazeTex
        {
            get
            {
                if (_haze != null) return _haze;
                const int W = 256, H = 64; var t = new Texture2D(W, H, TextureFormat.RGBA32, true); t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Bilinear;
                var px = new Color[W * H]; const float TAU = Mathf.PI * 2;
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W;
                    float n = .5f + .22f * Mathf.Sin(TAU * u * 2 + 1.3f) + .14f * Mathf.Sin(TAU * u * 5 + 2.1f) + .08f * Mathf.Sin(TAU * u * 11 + .4f) + .05f * Mathf.Sin(TAU * u * 23 + 3f);
                    float top = .42f + .4f * n;      // 山岚上沿高度(0..1)
                    for (int y = 0; y < H; y++)
                    {
                        float v = y / (float)(H - 1);
                        float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((v - top * .35f) / Mathf.Max(.05f, top * .65f)));
                        float wisp = .85f + .15f * Mathf.Sin(TAU * (u * 7 + v * 1.5f) + n * 4f);
                        px[y * W + x] = new Color(1, 1, 1, Mathf.Clamp01(a * wisp));
                    }
                }
                // 最上一行强制透明(clamp 也不会出硬边)
                for (int x = 0; x < W; x++) px[(H - 1) * W + x].a = 0;
                t.SetPixels(px); t.Apply(); t.wrapModeV = TextureWrapMode.Clamp; _haze = t; return t;
            }
        }

        /// <summary>单位开口圆筒(半径 1, 高 0..1, 无顶无底), 64 段。uv.x 绕一圈 0..1, uv.y 自下而上 0..1。</summary>
        static Mesh RingMesh
        {
            get
            {
                if (_ringMesh != null) return _ringMesh;
                const int seg = 64; var v = new Vector3[(seg + 1) * 2]; var uv = new Vector2[v.Length]; var tri = new int[seg * 6];
                for (int i = 0; i <= seg; i++)
                {
                    float a = i * Mathf.PI * 2 / seg, c = Mathf.Cos(a), s = Mathf.Sin(a);
                    v[i * 2] = new Vector3(c, 0, s); v[i * 2 + 1] = new Vector3(c, 1, s);
                    uv[i * 2] = new Vector2(i / (float)seg, 0); uv[i * 2 + 1] = new Vector2(i / (float)seg, 1);
                }
                for (int i = 0, q = 0; i < seg; i++) { int a = i * 2; tri[q++] = a; tri[q++] = a + 1; tri[q++] = a + 2; tri[q++] = a + 1; tri[q++] = a + 3; tri[q++] = a + 2; }
                var m = new Mesh { name = "hazeRing", vertices = v, uv = uv, triangles = tri }; m.RecalculateBounds(); _ringMesh = m; return m;
            }
        }

        static Material HazeMat(Color c, float tileU)
        {
            var key = new Color(c.r, c.g, c.b, c.a + tileU * 1000f);
            if (_hazeMats.TryGetValue(key, out var m) && m != null) return m;
            m = Art.FogMat(HazeTex, c, false, 1, new Vector2(.0016f, 0), 40f, 4000f, 5000f);
            m.mainTextureScale = new Vector2(tileU, 1); m.renderQueue = 2950;      // 先于其它透明物(云团/特效)画, 免得远雾盖住近处云
            _hazeMats[key] = m; return m;
        }

        /// <summary>远景雾带: 以 center 为心、半径 radius 的一圈山岚(底 y0, 高 h)。相机距离 40 米内淡出, 飞进去也不糊屏。</summary>
        public static GameObject HazeRing(Transform parent, Vector3 center, float radius, float y0, float h, Color c, float tileU = 3f)
        {
            if (Shader.Find("Qingyun/Fog") == null) return null;
            var g = new GameObject("hazeRing"); g.transform.SetParent(parent, false);
            g.transform.localPosition = center + Vector3.up * y0; g.transform.localScale = new Vector3(radius, h, radius);
            g.AddComponent<MeshFilter>().sharedMesh = RingMesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = HazeMat(c, tileU);
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return g;
        }

        /// <summary>天空三段色(NightSky 着色器: 顶 / 中 / 地平线)。</summary>
        public static void Sky(Color top, Color mid, Color hor, float stars = 1f)
        {
            var s = RenderSettings.skybox; if (s == null || !s.HasProperty("_Hor")) return;
            s.SetColor("_Top", top); s.SetColor("_Mid", mid); s.SetColor("_Hor", hor); if (s.HasProperty("_Stars")) s.SetFloat("_Stars", stars);
        }

        /// <summary>后处理: 分离色调 + 调色滤镜(全局 Volume 的共享 profile, 每个场景覆盖一次)。</summary>
        static void Grade(Color shadows, Color highlights, float balance, Color filter, float sat)
        {
            var go = GameObject.Find("QY_PostVolume"); if (go == null) return;
            var v = go.GetComponent<Volume>(); if (v == null || v.sharedProfile == null) return;
            var p = v.sharedProfile;
            if (!p.TryGet<SplitToning>(out var st)) st = p.Add<SplitToning>(true);
            st.shadows.Override(shadows); st.highlights.Override(highlights); st.balance.Override(balance);
            if (p.TryGet<ColorAdjustments>(out var ca)) { ca.colorFilter.Override(filter); ca.saturation.Override(sat); }
        }

        /// <summary>主光是第一次 SetupLight 时挂在当时场景根下的; 换场景 Destroy 旧根(帧末才生效)时 SetupLight 仍拿到旧灯,
        /// 帧末灯随旧根一起被删 → 隔一个场景就没有主光(实测灵光寺 lights=0)。这里把灯挂到新根下。</summary>
        static void KeepSun(Transform root)
        {
            if (Scenery.Sun != null && root != null && Scenery.Sun.transform.parent != root) Scenery.Sun.transform.SetParent(root, true);
        }

        static void Fog(Color c, float density) { RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogColor = c; RenderSettings.fogDensity = density; }

        static readonly Color NightShadow = new Color(.36f, .48f, .62f), NightHigh = new Color(.72f, .6f, .44f);

        /// <summary>按场景种类加氛围。kind 同 GameApp.BuildScene。</summary>
        public static void Apply(string kind, Transform root)
        {
            if (root == null || GraphicsSettings.currentRenderPipeline == null || Shader.Find("Qingyun/Fog") == null) return;
            KeepSun(root);
            var o = Vector3.zero;
            switch (kind)
            {
                case "plaza":
                case "duel":
                {
                    // 夜色青山: 地平线提亮一点, 让远山层层化进月下岚气; 近处山脚压一圈雾
                    Sky(new Color(.012f, .03f, .085f), new Color(.05f, .17f, .24f), new Color(.24f, .4f, .46f));
                    var near = new Color(.13f, .25f, .31f, .78f); var far = new Color(.2f, .34f, .41f, .9f);
                    HazeRing(root, o, 135f, -24f, 44f, near, 4f);      // 第一圈远山(145 米起)的山脚
                    HazeRing(root, o, 290f, -26f, 80f, far, 3f);
                    ShrinkMoon(root, .62f);
                    Grade(NightShadow, NightHigh, -15f, new Color(.9f, .98f, 1f), -4f);
                    break;
                }
                case "cloud":
                {
                    // 云海之战: 谷地村落 + 四周山群。山脚浓岚、山腰一缕薄云带, 远处与天融成一片
                    Sky(new Color(.014f, .034f, .09f), new Color(.06f, .19f, .26f), new Color(.27f, .43f, .49f));
                    HazeRing(root, o, 250f, -14f, 52f, new Color(.18f, .32f, .38f, .86f), 4f);      // 一圈就够: 空战全程能看到整圈, 多一圈约 -10% 帧率(实测)
                    HideBelow(root, -6.4f);      // 埋在谷地地面下面的云层/雾盘: 看不见, 白占填充率
                    ShrinkMoon(root, .62f);
                    Grade(NightShadow, NightHigh, -15f, new Color(.9f, .98f, 1f), -2f);
                    break;
                }
                case "mortal_town":
                {
                    // 废城血夜: 血月 + 暗红天际 + 冷月光照城(冷暖对比), 远山脚下压一圈暗红烟尘
                    if (Scenery.Sun != null) { Scenery.Sun.color = new Color(.6f, .66f, .86f); Scenery.Sun.intensity = .78f; }
                    RenderSettings.ambientLight = new Color(.16f, .13f, .16f);
                    Fog(new Color(.1f, .065f, .075f), .0075f);
                    Sky(new Color(.02f, .015f, .03f), new Color(.12f, .045f, .06f), new Color(.3f, .1f, .09f), .5f);
                    HazeRing(root, o, 205f, -6f, 34f, new Color(.2f, .08f, .08f, .8f), 4f);
                    HazeRing(root, o, 300f, -8f, 70f, new Color(.27f, .1f, .09f, .88f), 3f);
                    BloodMoon(root, new Vector3(.4f, .26f, 1f), 95f);      // 出生点(城南)望向城门时悬在城头上方
                    Grade(new Color(.42f, .4f, .55f), new Color(.82f, .5f, .4f), -10f, new Color(1f, .94f, .93f), -8f);
                    break;
                }
                case "lingguang_temple":
                {
                    // 山顶古寺: 台地四周是悬崖与云海; 崖下一圈浓岚 + 远山腰一圈, 寺在"云上"
                    // 原先整体近乎全黑(主光丢失 + 环境光很暗): 提一点冷月光与环境光, 石灯的暖光才有对比
                    if (Scenery.Sun != null) { Scenery.Sun.color = new Color(.62f, .74f, 1f); Scenery.Sun.intensity = 1.0f; }
                    RenderSettings.ambientLight = new Color(.2f, .25f, .32f);
                    Sky(new Color(.012f, .03f, .085f), new Color(.05f, .16f, .24f), new Color(.23f, .37f, .45f));
                    HazeRing(root, o, 125f, -70f, 46f, new Color(.14f, .25f, .32f, .9f), 4f);      // 顶在 -24(低于石阶脚 -14), 少占屏幕
                    Grade(NightShadow, new Color(.78f, .6f, .4f), -12f, new Color(.92f, .98f, 1f), -2f);
                    break;
                }
                case "mountain_path":
                {
                    Sky(new Color(.012f, .03f, .085f), new Color(.05f, .16f, .24f), new Color(.22f, .36f, .43f));
                    HazeRing(root, o, 300f, -20f, 70f, new Color(.16f, .28f, .35f, .88f), 4f);
                    Grade(NightShadow, NightHigh, -15f, new Color(.9f, .98f, 1f), -4f);
                    break;
                }
                case "gu_palace":
                {
                    // 地底宫阙: 洞壁脚下一圈暖金烟尘, 让洞壁有纵深而不是一堵墙
                    // 洞内不加雾带(试过: 洞壁脚下一圈褐带反而像墙上的污渍); 只做调色: 暗部中性、亮部暖金, 汉白玉不发灰
                    Grade(new Color(.5f, .5f, .5f), new Color(.72f, .6f, .44f), 20f, new Color(1f, .97f, .92f), 4f);
                    break;
                }
                default:
                    Grade(NightShadow, NightHigh, -15f, new Color(.88f, .98f, 1f), -6f);
                    break;
            }
        }

        /// <summary>月亮(Art.Moon 生成的 moon2)缩小并略提亮, 让泛光给出柔和月晕而不是一张大白盘。</summary>
        static void ShrinkMoon(Transform root, float k)
        {
            var m = root.Find("moon2"); if (m == null) return;
            m.localScale *= k;
            foreach (var r in m.GetComponentsInChildren<Renderer>())
                if (r.sharedMaterial != null && r.sharedMaterial.mainTexture == Art.MoonTex && r.sharedMaterial.HasProperty("_Color")) r.sharedMaterial.SetColor("_Color", new Color(1.25f, 1.2f, 1.08f, 1f));
        }

        /// <summary>隐藏完全埋在地面以下的云层/雾盘(只看 root 的直接子物体)。</summary>
        static void HideBelow(Transform root, float y)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i); if (c.name != "cloudSea" && c.name != "mistFloor") continue;
                if (c.position.y < y - 2f) c.gameObject.SetActive(false);
            }
        }

        /// <summary>血月: 月面贴图染暗红 + 一圈暗红月晕(两张公告牌)。</summary>
        static void BloodMoon(Transform root, Vector3 dir, float size)
        {
            var g = new GameObject("bloodMoon"); g.transform.SetParent(root, false); g.transform.position = dir.normalized * 700f; g.transform.localScale = Vector3.one * size;
            var halo = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(halo.GetComponent<UnityEngine.Collider>()); halo.transform.SetParent(g.transform, false); halo.transform.localScale = Vector3.one * 3.4f;
            var hr = halo.GetComponent<Renderer>(); hr.sharedMaterial = Art.GlowTex(Mats.Soft, new Color(.75f, .16f, .1f, .5f)); hr.shadowCastingMode = ShadowCastingMode.Off; halo.AddComponent<Billboard>();
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(q.GetComponent<UnityEngine.Collider>()); q.transform.SetParent(g.transform, false);
            var qr = q.GetComponent<Renderer>(); qr.sharedMaterial = Art.GlowTex(Art.MoonTex, new Color(1.5f, .55f, .4f, 1f)); qr.shadowCastingMode = ShadowCastingMode.Off; q.AddComponent<Billboard>();
        }
    }
}
