Shader "Qingyun/ShanmenSea"
{
    // Tools/WebLab/shanmen.js 的云海(seaMat)移植: 顶点按 fbm 起伏, 片元按屏幕导数求法线、亮暗两色 + QYAtmo 雾。噪声在 web 空间(z 取反)取样。
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite On
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "QYAtmo.hlsl"
            struct A { float4 p : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; };
            V vert(A i)
            {
                V o; float3 w = qyW(TransformObjectToWorld(i.p.xyz));
                w.y += qyFbm(float3(w.xz * 0.006 + _QYTime * 0.002, 1.0)) * 26.0 + qyFbm(float3(w.xz * 0.03, 4.0)) * 5.0;
                o.w = w; o.cs = TransformWorldToHClip(qyW(w)); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 w = i.w;
                float d = qyFbm(float3(w.xz * 0.012 + _QYTime * 0.003, 1.0)) * 0.7 + qyFbm(float3(w.xz * 0.06, 5.0)) * 0.3;
                float3 n = normalize(cross(ddx(w), ddy(w))); if (n.y < 0.0) n = -n;
                float l = saturate(dot(n, qyWebSun()) * 0.6 + 0.5);
                float3 c = lerp(float3(0.5, 0.57, 0.7), float3(1.0, 0.97, 0.93) * 1.25, l * smoothstep(0.25, 0.75, d));
                return half4(qyApplyFog(c, qyW(w)), 1);
            }
            ENDHLSL
        }
    }
}
