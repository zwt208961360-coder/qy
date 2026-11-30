Shader "Qingyun/Ghost"
{
    // 神识视觉: 穿透云雾/障碍的发光剪影 (ZTest Always, 加色, 边缘更亮)
    Properties { [HDR] _Color ("Color", Color) = (0.4,1,0.8,1) _Rim ("Rim", Float) = 1.6 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+30" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off ZTest Always Cull Back
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _Color; half _Rim; CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 nw : TEXCOORD0; float3 vw : TEXCOORD1; };
            V vert(A i) { V o; float3 pw = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(pw); o.nw = TransformObjectToWorldNormal(i.n); o.vw = GetCameraPositionWS() - pw; return o; }
            half4 frag(V i) : SV_Target
            {
                float f = pow(1.0 - saturate(dot(normalize(i.nw), normalize(i.vw))), 2.0);
                float a = 0.22 + f * _Rim * 0.5;
                return half4(_Color.rgb * (0.6 + f * _Rim), saturate(a) * _Color.a);
            }
            ENDHLSL
        }
    }
}
