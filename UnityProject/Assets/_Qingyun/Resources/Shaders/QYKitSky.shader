Shader "Qingyun/KitSky"
{
    // Tools/WebLab/kit.js 的天空(skyMat)的移植: 天顶→地平线渐变 + 太阳光晕 + 噪声云 + 地平线化进雾色。作天空盒用(RenderSettings.skybox)。
    // 天色、太阳、雾取全局量(_QYSkyTop/_QYSkyHor/_QYSunCol/_QYMoonDir/_QYFog*, 与 QYSurf 同一组, 即网页的 U); 云的三个量是材质属性(网页 uCloudLit/uCloudDark/uCloudCov)。
    // 用法: BuildKit.KitSky(受光色, 背光色, 云量偏移)。山门白昼与观星楼黄昏各一组参数。
    Properties
    {
        _Lit ("Cloud lit (uCloudLit)", Vector) = (1.15, 1.1155, 1.058, 0)
        _Dark ("Cloud dark (uCloudDark)", Vector) = (0.6, 0.66, 0.77, 0)
        _Cov ("Cloud cover offset (uCloudCov)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "QYAtmo.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Lit, _Dark; float _Cov;
            CBUFFER_END
            struct V { float4 cs : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(float4 pos : POSITION) { V o; o.cs = TransformObjectToHClip(pos.xyz); o.dir = pos.xyz; return o; }
            half4 frag(V i) : SV_Target
            {
                float3 du = normalize(i.dir), d = qyW(du), L = qyWebSun();      // d, L: web 空间(z 取反), 噪声图案与网页一致
                float t = saturate(d.y); float3 c = lerp(_QYSkyHor.rgb, _QYSkyTop.rgb, pow(t, 0.55));
                float sd = max(dot(d, L), 0.0); c += _QYSunCol.rgb * (pow(sd, 900.0) * 8.0 + pow(sd, 40.0) * 0.25 + pow(sd, 6.0) * 0.1);
                if (d.y > 0.01)
                {
                    float2 q = d.xz / (d.y + 0.12) * 1.4; float n = qyFbm(float3(q * 1.3 + _QYTime * 0.004, 3.0)), n2 = qyFbm(float3(q * 3.1, 7.0));
                    float cl = smoothstep(0.5, 0.74, n + n2 * 0.25 - 0.08 + _Cov), lit = smoothstep(0.3, 0.9, qyFbm(float3(q * 1.3 + L.xz * 0.2, 3.0)));
                    c = lerp(c, lerp(_Lit.rgb, _Dark.rgb, lit * 0.75), cl * smoothstep(0.01, 0.2, d.y));
                }
                c = lerp(qyFogColor(du), c, smoothstep(-0.02, 0.14, d.y));
                c = 0.35 * pow(max(c, 0.0) / 0.35, 1.12); c *= float3(1.02, 1.08, 1.2) * c / (c + 0.02);      // 与 QYSurf 片元末尾同一条曲线(对齐网页的色调映射)
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
