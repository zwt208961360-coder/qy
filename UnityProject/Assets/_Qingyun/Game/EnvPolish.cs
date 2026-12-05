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
    /// <summary>跟随主相机(粒子盒子用)。</summary>
    public class EnvFollowCam : MonoBehaviour
    {
        void LateUpdate() { var c = Camera.main; if (c != null) transform.position = c.transform.position; }
    }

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
            if (Scenery.Sun == null || root == null) return;
            if (Scenery.Sun.transform.parent != root) Scenery.Sun.transform.SetParent(root, true);
            Scenery.Sun.enabled = true;      // 实测: 换场景后主光组件会变成 disabled(第二次进任何场景都没有主光), 这里强制打开
        }

        static void Fog(Color c, float density) { RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogColor = c; RenderSettings.fogDensity = density; }

        static readonly Color NightShadow = new Color(.36f, .48f, .62f), NightHigh = new Color(.72f, .6f, .44f);

        /// <summary>按场景种类加氛围。kind 同 GameApp.BuildScene。</summary>
        public static void Apply(string kind, Transform root)
        {
            if (root == null || GraphicsSettings.currentRenderPipeline == null || Shader.Find("Qingyun/Fog") == null) return;
            KeepSun(root); AtmoOff(); ShanmenDay.Off();      // 山门白昼: 还原天空盒与云影(只有 plaza 重新打开)
            var o = Vector3.zero;
            switch (kind)
            {
                case "plaza":
                {
                    // 青云山门白昼(ShanmenDay.cs): 日间天空流云 + 高度雾 + 云影 + 落花; 山体/云海/山岚都在 ShanmenModel 里(shanmen.js 移植), 不再加远景雾带
                    ShanmenDay.Apply(root);
                    Grade(new Color(.46f, .5f, .58f), new Color(.6f, .57f, .52f), 0f, new Color(.97f, 1f, 1.04f), 14f);      // (JS 饱和 1.04→1.16) 同 shanmen.js 调色: 暗部偏冷、亮部微暖
                    break;
                }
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
                    // 废城血夜: 血月从城门方向低角度照来(长影) + 冷紫环境光 + 街灯暖光, 贴地一层血色薄雾, 流云被月光描边
                    var moon = new Vector3(.4f, .26f, 1f);      // 出生点(城南)望向城门时悬在城头上方
                    var key = new Vector3(.4f, .42f, 1f);      // 主光比月亮略高一点: 影子长而不至于铺满全城
                    if (Scenery.Sun != null) { Scenery.Sun.color = new Color(1f, .68f, .58f); Scenery.Sun.intensity = .8f; SunShadows(key, .92f); }
                    RenderSettings.ambientLight = new Color(.16f, .13f, .16f);
                    Fog(new Color(.11f, .06f, .075f), .0045f);      // 旧着色器(光晕/雾片)仍走引擎雾, 颜色与氛围雾对齐
                    Sky(new Color(.012f, .012f, .03f), new Color(.075f, .035f, .06f), new Color(.2f, .075f, .075f), .7f);
                    Atmo(moon, detail: .9f, groundAo: 1f, shadow: .92f,
                        fog: new Color(.085f, .045f, .06f), density: .0034f, scatter: new Color(.6f, .17f, .12f), scatterPow: 8f,
                        fogBase: 0f, fogFalloff: .22f, groundFog: .007f, fogMax: .9f,
                        ambSky: new Color(.2f, .2f, .34f), ambGnd: new Color(.15f, .09f, .09f),
                        cloud: .52f, cloudSpeed: .012f, cloudScale: 1.15f, horizon: 9f, cloudCol: new Color(.05f, .028f, .045f), cloudRim: .55f);
                    LevelDress.MortalTownLight();
                    StaticDetail(root);
                    LampLights(root, TownBuilder.LampLights, new Color(1f, .5f, .22f), 2.4f, 11f);
                    PointLight(root, new Vector3(0, 2.2f, 0), new Color(1f, .12f, .14f), 3.2f, 30f);      // 血池的红光
                    HazeRing(root, o, 300f, -8f, 70f, new Color(.2f, .08f, .08f, .7f), 3f);
                    BloodMoon(root, moon, 95f);
                    Embers(root, new Color(1f, .42f, .14f), 55f);      // 余烬随风飘(跟着镜头走)
                    Grade(new Color(.4f, .42f, .6f), new Color(.86f, .52f, .4f), -6f, new Color(1f, .95f, .94f), -2f);
                    break;
                }
                case "lingguang_temple":
                {
                    // 山顶古寺: 台地四周是悬崖与云海; 崖下一圈浓岚 + 远山腰一圈, 寺在"云上"
                    // 原先整体近乎全黑(主光丢失 + 环境光很暗): 提一点冷月光与环境光, 石灯的暖光才有对比
                    if (Scenery.Sun != null) { Scenery.Sun.color = new Color(.62f, .74f, 1f); Scenery.Sun.intensity = 1.0f; }
                    LevelDress.TempleLight();      // 新地表 / 草 / 树冠的月光与夜色(旧着色器不受影响)
                    RenderSettings.ambientLight = new Color(.2f, .25f, .32f);
                    Sky(new Color(.012f, .03f, .085f), new Color(.05f, .16f, .24f), new Color(.23f, .37f, .45f));
                    HazeRing(root, o, 125f, -70f, 46f, new Color(.14f, .25f, .32f, .9f), 4f);      // 顶在 -24(低于石阶脚 -14), 少占屏幕
                    Grade(NightShadow, new Color(.78f, .6f, .4f), -12f, new Color(.92f, .98f, 1f), -2f);
                    break;
                }
                case "mountain_path":
                {
                    LevelDress.MountainPathLight();      // 新地表 / 草 / 树冠的月光与夜色(旧着色器不受影响)
                    Sky(new Color(.012f, .03f, .085f), new Color(.05f, .16f, .24f), new Color(.22f, .36f, .43f));
                    HazeRing(root, o, 300f, -20f, 70f, new Color(.16f, .28f, .35f, .88f), 4f);
                    Grade(NightShadow, NightHigh, -15f, new Color(.9f, .98f, 1f), -4f);
                    break;
                }
                case "gu_palace":
                {
                    // 地底宫阙: 洞壁脚下一圈暖金烟尘, 让洞壁有纵深而不是一堵墙
                    // 洞内不加雾带(试过: 洞壁脚下一圈褐带反而像墙上的污渍); 只做调色: 暗部中性、亮部暖金, 汉白玉不发灰
                    LevelDress.PalaceLight();      // 宫墙外新地表的顶光(旧着色器不受影响)
                    Grade(new Color(.5f, .5f, .5f), new Color(.72f, .6f, .44f), 20f, new Color(1f, .97f, .92f), 4f);
                    break;
                }
                case GuanxingPlan.Scene:
                {
                    // 观星楼的黄昏(GuanxingScene.Dusk, 与网页 guanxing.js 同一组天光参数): 与山门同一套大气/光照; 调色: 暗部偏冷紫、亮部暖
                    GuanxingScene.Dusk(root);
                    Grade(new Color(.44f, .44f, .58f), new Color(.66f, .56f, .46f), 0f, new Color(1f, .98f, .97f), 12f);
                    break;
                }
                case "suolong_gorge":
                {
                    // 锁龙涧暮色(RescueScene.Dusk): 地表 / 溪 / 草 / 落叶走 NatureKit + QYSurf, 天光与山门同一套全局量; 调色: 暗部冷青、亮部暖
                    RescueScene.Dusk(root);
                    Grade(new Color(.42f, .46f, .6f), new Color(.7f, .58f, .46f), 0f, new Color(1f, .98f, .97f), 8f);
                    break;
                }
                case "imperial_city":      // 皇城战火之夜(CityScene.cs 已设天色雾带): 冷暗部 + 火光暖亮部
                    Grade(new Color(.4f, .42f, .58f), new Color(.95f, .58f, .36f), -6f, new Color(1f, .95f, .9f), -2f);
                    break;
                case "beast_valley":      // 断云谷黎明: 新地表 / 草 / 树冠的天光(旧着色器不受影响), 调色同默认
                    LevelDress.ValleyLight();
                    Grade(NightShadow, NightHigh, -15f, new Color(.88f, .98f, 1f), -6f);
                    break;
                default:
                    Grade(NightShadow, NightHigh, -15f, new Color(.88f, .98f, 1f), -6f);
                    break;
            }
        }

        // ---------------- 氛围(QYAtmo.hlsl 的全局参数): 阴影 / 半球环境光 / 点光源 / 高度雾 / 流云 ----------------
        static readonly int _idAtmo = Shader.PropertyToID("_QYAtmo"), _idFogCol = Shader.PropertyToID("_QYFogCol"), _idFogScat = Shader.PropertyToID("_QYFogScat"), _idFogH = Shader.PropertyToID("_QYFogH"),
            _idMoon = Shader.PropertyToID("_QYMoonDir"), _idAmbSky = Shader.PropertyToID("_QYAmbSky"), _idAmbGnd = Shader.PropertyToID("_QYAmbGnd"), _idCloud = Shader.PropertyToID("_QYCloud"), _idCloudCol = Shader.PropertyToID("_QYCloudCol");

        /// <summary>关闭氛围路径(各着色器回到旧画法)并关掉主光阴影。每次换场景先调。</summary>
        public static void AtmoOff()
        {
            Shader.SetGlobalVector(_idAtmo, Vector4.zero);
            if (Scenery.Sun != null) Scenery.Sun.shadows = LightShadows.None;
        }

        static void Atmo(Vector3 moonDir, float detail, float groundAo, float shadow, Color fog, float density, Color scatter, float scatterPow,
            float fogBase, float fogFalloff, float groundFog, float fogMax, Color ambSky, Color ambGnd,
            float cloud, float cloudSpeed, float cloudScale, float horizon, Color cloudCol, float cloudRim)
        {
            var m = moonDir.normalized;
            Shader.SetGlobalVector(_idAtmo, new Vector4(1, detail, groundAo, shadow));
            Shader.SetGlobalVector(_idFogCol, new Vector4(fog.r, fog.g, fog.b, density));
            Shader.SetGlobalVector(_idFogScat, new Vector4(scatter.r, scatter.g, scatter.b, scatterPow));
            Shader.SetGlobalVector(_idFogH, new Vector4(fogBase, fogFalloff, groundFog, fogMax));
            Shader.SetGlobalVector(_idMoon, new Vector4(m.x, m.y, m.z, 0));
            Shader.SetGlobalVector(_idAmbSky, ambSky); Shader.SetGlobalVector(_idAmbGnd, ambGnd);
            Shader.SetGlobalVector(_idCloud, new Vector4(cloud, cloudSpeed, cloudScale, horizon));
            Shader.SetGlobalVector(_idCloudCol, new Vector4(cloudCol.r, cloudCol.g, cloudCol.b, cloudRim));
        }

        /// <summary>主光改为从 dir(指向光源)照来并投软阴影。</summary>
        static void SunShadows(Vector3 dir, float strength)
        {
            var s = Scenery.Sun; if (s == null) return;
            s.transform.rotation = Quaternion.LookRotation(-dir.normalized, Vector3.up);
            s.shadows = LightShadows.Soft; s.shadowStrength = strength; s.shadowBias = .06f; s.shadowNormalBias = .5f;
        }

        /// <summary>场景根下的静态布景材质打开世界空间细节(噪声做旧 + 墙脚压暗)。角色不在场景根下, 不受影响。</summary>
        static void StaticDetail(Transform root)
        {
            var seen = new System.Collections.Generic.HashSet<Material>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || !m.HasProperty("_Detail")) continue;
                    if (m.renderQueue < 2500) r.shadowCastingMode = ShadowCastingMode.On;      // 不透明布景都投影(TownKit 默认关)
                    if (seen.Add(m)) m.SetFloat("_Detail", 1f);
                }
            foreach (var m in new[] { TownKit.WaterMat }) if (m != null && m.HasProperty("_Detail")) m.SetFloat("_Detail", 0f);
        }

        static Light PointLight(Transform root, Vector3 pos, Color c, float intensity, float range)
        {
            var g = new GameObject("envLight"); g.transform.SetParent(root, false); g.transform.position = pos;
            var L = g.AddComponent<Light>(); L.type = LightType.Point; L.color = c; L.intensity = intensity; L.range = range; L.shadows = LightShadows.None;
            return L;
        }

        /// <summary>街灯: 每盏亮着的灯一个不投影的点光源(暖光洒在地面与墙上)。</summary>
        static void LampLights(Transform root, System.Collections.Generic.List<Vector3> at, Color c, float intensity, float range)
        {
            if (at == null) return;
            var g = new GameObject("lampLights").transform; g.SetParent(root, false);
            foreach (var p in at) PointLight(g, p + Vector3.down * .2f, c, intensity, range);
        }

        /// <summary>余烬/火星: 镜头周围一个盒子里缓缓上飘的小亮点(HDR, 交给泛光), 跟随主相机。</summary>
        static void Embers(Transform root, Color c, float rate)
        {
            var g = new GameObject("embers"); g.transform.SetParent(root, false); g.AddComponent<EnvFollowCam>();
            var ps = g.AddComponent<ParticleSystem>(); var main = ps.main;
            main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f); main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(.035f, .1f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(c.r, c.g, c.b, 1f), new Color(1f, .75f, .35f, 1f)); main.maxParticles = 700; main.simulationSpace = ParticleSystemSimulationSpace.World; main.prewarm = true;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(70f, 14f, 70f); sh.position = new Vector3(0, 4f, 0);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-.9f, -.2f); vel.y = new ParticleSystem.MinMaxCurve(.25f, .9f); vel.z = new ParticleSystem.MinMaxCurve(-.5f, .1f);
            var noise = ps.noise; noise.enabled = true; noise.strength = .6f; noise.frequency = .35f; noise.scrollSpeed = .3f;
            var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, .5f, .3f), 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .15f), new GradientAlphaKey(.8f, .7f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Mats.Glow(Color.white, 3.2f); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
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
