Shader "Qingyun/Fog"
{
    // 柔和云雾: 噪声纹理 + 慢速滚动, 近相机/远处淡出。
    // _Mode 0 = 网格 UV(粒子/公告牌/圆柱雨幕); 1 = 世界 XZ 平铺(水平云层)
    Properties
    {
        _MainTex ("Tex", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,0.5)
        [HDR] _Emit ("Emit", Color) = (0,0,0,0)
        _Mode ("Mode", Float) = 0
        _Tile ("World Tile", Float) = 0.01
        _Scroll ("Scroll XY", Vector) = (0.01, 0.0, 0, 0)
        _NearFade ("Near Fade", Float) = 3
        _FarStart ("Far Start", Float) = 200
        _FarEnd ("Far End", Float) = 360
        [Enum(Alpha,0,Additive,1)] _Add ("Additive", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST; half4 _Color; half4 _Emit; float _Mode, _Tile, _NearFade, _FarStart, _FarEnd, _Add; float4 _Scroll;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; float dist : TEXCOORD1; };
            V vert(A i)
            {
                V o; float3 pw = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(pw);
                float2 uv = _Mode > 0.5 ? pw.xz * _Tile : TRANSFORM_TEX(i.uv, _MainTex);
                o.uv = uv + _Scroll.xy * _Time.y; o.c = i.c; o.dist = distance(GetCameraPositionWS(), pw); return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float fade = saturate((i.dist - _NearFade) / max(_NearFade, 0.01)) * (1.0 - smoothstep(_FarStart, _FarEnd, i.dist));
                half a = t.a * _Color.a * i.c.a * fade;
                half3 rgb = _Color.rgb * i.c.rgb + _Emit.rgb;
                return half4(rgb, saturate(a));
            }
            ENDHLSL
        }
    }
}
