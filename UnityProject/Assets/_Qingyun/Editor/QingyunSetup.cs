using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Qingyun.EditorTools
{
    /// <summary>确保工程使用 URP(有 Bloom/后处理): 没有渲染管线资产时自动创建并设为默认。</summary>
    [InitializeOnLoad]
    public static class QingyunSetup
    {
        static QingyunSetup() { EditorApplication.delayCall += () => { if (GraphicsSettings.defaultRenderPipeline == null) Apply(); }; }

        [MenuItem("Qingyun/Setup URP Pipeline")]
        public static void Apply()
        {
            const string dir = "Assets/Settings";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets", "Settings");
            const string pa = dir + "/Qingyun_URP.asset", ra = dir + "/Qingyun_URP_Renderer.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pa);
            if (asset == null)
            {
                var rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rd, ra);
                asset = UniversalRenderPipelineAsset.Create(rd);
                asset.supportsHDR = true; asset.msaaSampleCount = 1; asset.shadowDistance = 80f;
                AssetDatabase.CreateAsset(asset, pa);
                AssetDatabase.SaveAssets();
            }
            asset.renderScale = .6f; asset.upscalingFilter = UpscalingFilterSelection.Point; asset.msaaSampleCount = 1; EditorUtility.SetDirty(asset);
            GraphicsSettings.defaultRenderPipeline = asset;
            QualitySettings.renderPipeline = asset;
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = asset; }
            QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, false);
            AssetDatabase.SaveAssets();
            Debug.Log("[Qingyun] URP pipeline asset set: " + pa);
        }
    }
}
