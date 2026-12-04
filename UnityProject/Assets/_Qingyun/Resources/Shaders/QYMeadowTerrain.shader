Shader "Qingyun/MeadowTerrain"
{
    // WebLab/lab.js 山体着色器的逐行移植(position/normal 在 Unity 空间, 噪声取样在 web 空间 = Z 取反)
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Back ZWrite On
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "QYAtmo.hlsl"
            struct A { float3 p : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; };
            V vert(A i) { V o; float3 w = TransformObjectToWorld(i.p); o.cs = TransformWorldToHClip(w); o.w = qyW(w); o.n = qyW(TransformObjectToWorldDir(i.n)); return o; }
            half4 frag(V i) : SV_Target
            {
                float3 vW = i.w; float3 n = normalize(i.n);
                float nA = qyFbm(vW * 0.035), nB = qyNoise(vW * 0.9), nC = qyNoise(vW * 4.7);
                n = normalize(n + float3(qyNoise(vW * 0.25 + 3.1) - 0.5, 0.0, qyNoise(vW * 0.25 + 9.7) - 0.5) * 0.5);
                float slope = 1.0 - n.y;
                float3 grass = lerp(float3(0.13, 0.26, 0.07), float3(0.26, 0.36, 0.1), nA) * (0.85 + nB * 0.3);
                float3 dirt = float3(0.3, 0.24, 0.17) * (0.8 + nC * 0.4);
                float3 rock = lerp(float3(0.3, 0.31, 0.33), float3(0.5, 0.48, 0.45), nA) * (0.75 + nB * 0.35);
                rock *= 0.9 + 0.14 * sin(vW.y * 0.55 + nA * 14.0 + nB * 2.0);
                float3 forest = lerp(float3(0.07, 0.16, 0.1), float3(0.13, 0.25, 0.13), nB);
                float rockK = smoothstep(0.22, 0.5, slope + (nB - 0.5) * 0.18);
                float hgt = smoothstep(14.0, 60.0, vW.y + (nA - 0.5) * 30.0);
                float3 alb = lerp(lerp(grass, forest, hgt), rock, rockK);
                alb = lerp(alb, dirt, smoothstep(0.62, 0.8, qyNoise(vW * 0.07 + 40.0)) * (1.0 - rockK) * (1.0 - hgt) * 0.6);
                alb = lerp(alb, float3(0.8, 0.84, 0.9), smoothstep(105.0, 150.0, vW.y + nA * 26.0) * (1.0 - rockK * 0.6));
                alb *= lerp(0.72, 1.0, smoothstep(-2.4, -0.4, vW.y));
                float3 c = qyLight(n, alb, qyCloudShadow(vW));
                return half4(qyApplyFog(c, qyW(vW)), 1);
            }
            ENDHLSL
        }
    }
}
