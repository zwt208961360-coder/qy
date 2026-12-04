Shader "Qingyun/ShanmenMist"
{
    // Tools/WebLab/shanmen.js 的山岚(mistMat)移植: 横在山腰的半透明大片, 噪声做边; 朝太阳一侧染散射色。噪声在 web 空间(z 取反)取样。
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "QYAtmo.hlsl"
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float2 uv : TEXCOORD1; };
            V vert(A i) { V o; float3 wp = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(wp); o.w = qyW(wp); o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float3 w = i.w; float2 uv = i.uv;
                float n = qyFbm(float3(w.x * 0.012 + _QYTime * 0.01, w.y * 0.05, w.z * 0.012 + 3.0));
                float a = smoothstep(0.38, 0.72, n) * smoothstep(0.0, 0.3, uv.y) * smoothstep(1.0, 0.45, uv.y) * smoothstep(0.0, 0.2, uv.x) * smoothstep(1.0, 0.8, uv.x);
                float3 cam = qyW(GetCameraPositionWS());
                float3 c = lerp(_QYFogCol.rgb, _QYFogScat.rgb, 0.35 + 0.5 * pow(saturate(dot(normalize(w - cam), qyWebSun())), 4.0)) * 1.25;
                return half4(c, a * 0.5);
            }
            ENDHLSL
        }
    }
}
