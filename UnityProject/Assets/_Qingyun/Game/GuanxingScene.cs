using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 正道第六章「酣战」观星楼的场景: 黄昏的承天京皇城西北角。门前广场 → 城墙式外院(垛口、城门楼) → 四层砖木楼阁(每层腰檐、槅扇窗、天井、转角木梯) → 楼顶观星台(浑天仪)。
    /// 画面由流水线生成(Docs/BUILD_KIT.md): Core 部件清单(GuanxingPlan.Build) → GuanxingModel(guanxing.js 的移植, 用 BuildKit 建模) → 每个材质一个网格;
    /// 部件打坏后的显隐由 GuanxingParts 改「已毁部件表」完成(与 Core 的部件按 id 一一对应)。这里不再手写任何楼体几何。
    /// GuanxingView 只管会动的东西: 凡人兵、箭、浑天仪的转环、血星、过场镜头。
    /// 远景(四周的坊市与远山)也在 GuanxingModel 里用构件库建; 这里只加火光(CityFires)与禁军、魔教拼杀的布景人群(CitySkirmish.Spawn)。
    /// 天光: Dusk()(由 EnvPolish.Apply 在换场景的全局复位之后调用), 与网页 guanxing.js 的 setU 同一组参数、与山门同一套大气/光照/着色器。
    /// </summary>
    public static class GuanxingScene
    {
        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, -z); }

        public static TownInfo Build(TownInfo info)
        {
            info.Kind = GuanxingPlan.Scene; info.Name = "观星楼"; info.Radius = 190; info.SpawnX = GuanxingPlan.Spawn.X; info.SpawnZ = GuanxingPlan.Spawn.Z; info.ExitX = 0; info.ExitZ = 9999; info.ExitLabel = "";
            info.Spots.Add(new Vector2(info.SpawnX, info.SpawnZ));
            var root = new GameObject("Scene_Guanxing"); info.Root = root; var t = root.transform;
            root.AddComponent<CityCamFar>();
            Scenery.SetupLight(t, new Color(1f, .6f, .36f), 1.25f, new Color(.30f, .22f, .26f), new Color(.34f, .22f, .22f), .0016f, new Color(.16f, .09f, .14f));      // 先有主光; 颜色/方向由 Dusk() 定
            GuanxingModel.Build(t);
            var fires = root.AddComponent<CityFires>();
            var spots = SkirmishSpots();
            // 近处几处着火的街坊(广场两侧外)
            foreach (var (x, z, s) in new[] { (-104f, 96f, 5f), (112f, 70f, 6f), (-96f, -30f, 4.5f), (118f, -60f, 5f), (-40f, 178f, 5.5f), (52f, 190f, 4f) }) fires.Add(P(x, 3.5f, z), s, true);
            CitySkirmish.Spawn(t, spots, 11, 1);
            root.AddComponent<GuanxingView>();
            root.AddComponent<GuanxingParts>();
            root.AddComponent<GxSky>();      // 远天元婴斗法与掠空(Core/Sim/Sim.Guanxing.Sky.cs)
            return info;
        }

        /// <summary>
        /// 黄昏的天光, 与 Tools/WebLab/guanxing.js 的 setU 一致。Sun 是 Unity 世界方向(JS uSunDir 的 z 取反): 西南低垂的残阳, 照亮楼的南面与西面。
        /// SunCol = JS 主光(颜色 × 强度 / π); AmbSky/AmbGnd ≈ JS 天空环境图(强度 0.7)折算的半球环境光。
        /// </summary>
        public static MeadowKit.Day DuskParams()
        {
            return new MeadowKit.Day
            {
                Sun = new Vector3(-0.70f, 0.34f, -0.63f),
                SunCol = new Color(1.72f, 1.03f, 0.58f), CloudShade = 0.2f,
                AmbSky = new Color(0.30f, 0.25f, 0.34f), AmbGnd = new Color(0.25f, 0.19f, 0.2f),
                Fog = new Color(0.30f, 0.24f, 0.34f), Density = 0.00035f, Scatter = new Color(1.0f, 0.55f, 0.3f), ScatterPow = 4f,
                FogBase = 0f, FogFalloff = 0.03f, GroundFog = 0.0016f, FogMax = 0.8f,
                SkyTop = new Color(0.07f, 0.11f, 0.30f), SkyHor = new Color(0.93f, 0.50f, 0.27f),
                Cloud = 0.5f, CloudSpeed = 0.01f, CloudScale = 1.0f, Horizon = 5f,
                CloudCol = new Color(0.24f, 0.19f, 0.30f), CloudLit = new Color(1.25f, 0.62f, 0.40f),
                WindDir = new Vector2(0.8f, 0.6f), Wind = 0.6f, Gust = 0.3f,
            };
        }

        /// <summary>EnvPolish.Apply(guanxing_tower) 调用: 设黄昏的全局天光参数、主光、天空盒; 旧着色器的东西(凡人兵、远景)走引擎雾与平光环境光, 一并换成黄昏。</summary>
        public static void Dusk(Transform root)
        {
            if (root == null) return;
            var d = DuskParams(); MeadowKit.ApplyDay(d);
            GuanxingModel.ApplyFx();      // 接触暗影 + 灯(全局量, DuskDriver 销毁时清掉)
            var sun = Scenery.Sun;
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.LookRotation(-d.Sun.normalized, Vector3.up); sun.color = new Color(1f, .62f, .38f); sun.intensity = 1.35f;
                sun.shadows = LightShadows.Soft; sun.shadowStrength = 1f; sun.shadowBias = 0.06f; sun.shadowNormalBias = 0.5f;
            }
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.34f, .27f, .32f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogColor = new Color(.36f, .25f, .27f); RenderSettings.fogDensity = .0016f;
            var drv = root.GetComponent<DuskDriver>(); if (drv == null) drv = root.gameObject.AddComponent<DuskDriver>();
            // URP 的主光(投影的那盏)取 RenderSettings.sun; 编辑器场景里自带的 "Directional Light"(正午角度)若占着这个位置, 影子就会是正午的短影、与着色器里的夕阳方向对不上(实测)
            if (sun != null && RenderSettings.sun != sun) { if (!drv.SunSet) { drv.SavedSun = RenderSettings.sun; drv.SunSet = true; } RenderSettings.sun = sun; }
            if (drv.Sky == null) { drv.SavedSky = RenderSettings.skybox; drv.Sky = BuildKit.KitSky(new Color(1.25f, 0.62f, 0.40f), new Color(0.24f, 0.19f, 0.30f), -0.03f) ?? MeadowKit.SkyMat(); }
            if (drv.Sky != null) RenderSettings.skybox = drv.Sky;
        }

        /// <summary>每帧推进着色器时间(云影/流云); 场景销毁时还原天空盒与 RenderSettings.sun。</summary>
        [DefaultExecutionOrder(5000)]
        class DuskDriver : MonoBehaviour
        {
            public Material Sky, SavedSky; public Light SavedSun; public bool SunSet;
            void LateUpdate() { Shader.SetGlobalFloat("_QYTime", Time.time); }
            void OnDestroy()
            {
                if (Sky != null) { if (RenderSettings.skybox == Sky) RenderSettings.skybox = SavedSky; Destroy(Sky); }
                if (SunSet && RenderSettings.sun == Scenery.Sun) RenderSettings.sun = SavedSun;
                BuildKit.ClearFx();
            }
        }

        /// <summary>禁军与魔教拼杀的布景点位(Unity 坐标): 广场两翼外、院墙外的街口、南面远处的御街。</summary>
        public static List<Vector3> SkirmishSpots()
        {
            var core = new[] { (-112f, 120f), (112f, 118f), (-120f, 40f), (124f, 30f), (-118f, -50f), (120f, -70f), (-70f, 196f), (74f, 200f), (0f, 214f), (-46f, -118f), (52f, -120f), (-150f, 160f), (150f, 170f) };
            var L = new List<Vector3>(); foreach (var (x, z) in core) L.Add(P(x, 0, z)); return L;
        }
    }
}
