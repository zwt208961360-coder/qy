Shader "Qingyun/MeadowWater"
{
    Properties { _Pond ("Pond x z r (web space)", Vector) = (16, 6, 11, 0) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "QYAtmo.hlsl"
            CBUFFER_START(UnityPerMaterial) float4 _Pond; CBUFFER_END
            struct A { float3 p : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; };
            V vert(A i) { V o; float3 w = TransformObjectToWorld(i.p); o.cs = TransformWorldToHClip(w); o.w = qyW(w); return o; }
            float wh(float2 p)
            {
                float t = _QYTime;
                return qyNoise(float3(p * 1.3 + float2(t * 0.35, t * 0.12), t * 0.25)) * 0.6 + qyNoise(float3(p * 3.7 - float2(t * 0.5, t * 0.3), 2.0 + t * 0.4)) * 0.3 + qyNoise(float3(p * 9.0 + float2(t * 0.9, 0.0), 5.0)) * 0.1;
            }
            half4 frag(V i) : SV_Target
            {
                float3 vW = i.w; float2 p = vW.xz; float e = 0.06;
                float3 n = normalize(float3(wh(p - float2(e, 0.0)) - wh(p + float2(e, 0.0)), 0.35, wh(p - float2(0.0, e)) - wh(p + float2(0.0, e))));
                float3 v = normalize(qyW(GetCameraPositionWS()) - vW); float fres = 0.04 + 0.96 * pow(1.0 - saturate(dot(n, v)), 5.0);
                float3 sunW = qyWebSun();
                float3 r = reflect(-v, n); r.y = abs(r.y);
                float3 skyc = lerp(_QYSkyHor.rgb, _QYSkyTop.rgb, pow(saturate(r.y), 0.55)) + _QYFogScat.rgb * pow(saturate(dot(r, sunW)), 6.0) * 0.3;
                float d = length(p - _Pond.xy) / _Pond.z;
                float3 deep = float3(0.03, 0.14, 0.15), shallow = float3(0.16, 0.36, 0.3);
                float3 body = lerp(deep, shallow, smoothstep(0.35, 1.05, d)) * (lerp(_QYAmbGnd.rgb, _QYAmbSky.rgb, 1.0) + _QYSunCol.rgb * 0.35);
                float3 c = lerp(body, skyc, fres);
                c += _QYSunCol.rgb * pow(saturate(dot(r, sunW)), 220.0) * 5.0;
                float foam = smoothstep(0.92, 1.06, d + (wh(p * 2.0) - 0.5) * 0.14);
                c = lerp(c, float3(0.9, 0.95, 0.97), foam * 0.55);
                float a = lerp(0.82, 0.98, fres) * smoothstep(1.22, 1.08, d);
                return half4(qyApplyFog(c, qyW(vW)), a);
            }
            ENDHLSL
        }
    }
}
