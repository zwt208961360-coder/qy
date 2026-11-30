Shader "Qingyun/NightSky"
{
    Properties { _Top ("Top", Color) = (0.02,0.05,0.12,1) _Mid ("Mid", Color) = (0.08,0.22,0.3,1) _Hor ("Horizon", Color) = (0.35,0.55,0.6,1) _Stars ("Stars", Float) = 1 }
    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _Top; half4 _Mid; half4 _Hor; half _Stars; CBUFFER_END
            struct A { float4 p : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            V vert(A i) { V o; o.cs = TransformObjectToHClip(i.p.xyz); o.d = i.p.xyz; return o; }
            float h21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.d); float y = d.y;
                half3 c = lerp(_Hor.rgb, _Mid.rgb, smoothstep(-0.05, 0.25, y)); c = lerp(c, _Top.rgb, smoothstep(0.2, 0.9, y));
                if (y < 0) c = lerp(_Hor.rgb, _Mid.rgb * 0.4, saturate(-y * 3));
                float2 uv = float2(atan2(d.x, d.z) * 0.159, y) * float2(420, 220);
                float2 g = floor(uv), f = frac(uv); float r = h21(g);
                float s = step(0.992, r) * smoothstep(0.5, 0.0, length(f - 0.5)) * _Stars * smoothstep(0.1, 0.4, y);
                c += s * (0.6 + 0.4 * h21(g + 7));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
