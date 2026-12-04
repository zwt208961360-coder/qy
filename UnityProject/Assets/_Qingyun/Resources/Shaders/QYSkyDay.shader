Shader "Qingyun/DaySky"
{
    // WebLab/lab.js 天空着色器的移植: 日面 + 亮暗两色云 + 朝日第二次密度采样。参数全来自 QYAtmo.hlsl 的全局量。
    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest LEqual Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "QYAtmo.hlsl"
            struct A { float4 p : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            V vert(A i)
            {
                V o; o.cs = TransformObjectToHClip(i.p.xyz); o.d = i.p.xyz;
            #if UNITY_REVERSED_Z
                o.cs.z = o.cs.w * 1e-6;
            #else
                o.cs.z = o.cs.w * 0.999999;
            #endif
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 dU = normalize(i.d); float3 d = qyW(dU); float3 sun = qyWebSun();
                float y = d.y; float md = saturate(dot(d, sun));
                float3 c = lerp(_QYSkyHor.rgb, _QYSkyTop.rgb, pow(saturate(y), 0.55));
                c += _QYFogScat.rgb * (pow(md, 6.0) * 0.25 + pow(md, 60.0) * 0.5);
                c += _QYSunCol.rgb * smoothstep(0.9993, 0.9997, md) * 6.0;
                if (_QYCloud.x > 0.001 && y > 0.0)
                {
                    float2 cuv = d.xz / (y + 0.16) * _QYCloud.z; float tt = _QYTime * _QYCloud.y;
                    float n1 = qyFbm(float3(cuv + float2(tt, tt * 0.35), tt * 0.2));
                    float n2 = qyFbm(float3(cuv * 2.7 - float2(tt * 0.6, 0.0), 4.0 + tt * 0.3));
                    float dens = smoothstep(1.0 - _QYCloud.x, 1.0 - _QYCloud.x + 0.3, n1 * 0.75 + n2 * 0.25 + 0.12);
                    float2 so = normalize(sun.xz + 1e-4) * 0.12;
                    float n1s = qyFbm(float3(cuv + so + float2(tt, tt * 0.35), tt * 0.2));
                    float lit = saturate(0.55 + (n1 - n1s) * 3.5);
                    float3 cc = lerp(_QYCloudCol.rgb, _QYCloudLit.rgb, lit) + _QYFogScat.rgb * pow(md, 4.0) * 0.5 * (1.0 - dens * 0.6);
                    c = lerp(c, cc, dens * smoothstep(0.0, 0.14, y) * 0.95);
                }
                c = lerp(c, qyFogColor(dU), exp(-max(y, 0.0) * _QYCloud.w) * _QYFogH.w);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
