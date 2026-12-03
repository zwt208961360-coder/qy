// 角色专用柔光材质(Blender 管线生成的人物): 顶点色 x 图集(脸/发丝/纹样), 顶点 alpha 区分材质类型
//   1.0 布  .9 绸  .75 金属  .62 玉  .5 皮肤  .25 头发
// 柔和包裹光 + 冷色暗部 + 球谐环境光 + 接收主光阴影 + 边缘光; 双面(宽袖内侧可见)。
Shader "Qingyun/Char"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _ShadeColor ("Shade", Color) = (0.46,0.5,0.64,1)
        _RimColor ("Rim", Color) = (0.42,0.6,0.78,1)
        _RimAmt ("RimAmt", Float) = 0.3
        _Amb ("Ambient", Float) = 0.45
        [HDR] _Emission ("Emission", Color) = (0,0,0,1)
    }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
    CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST; half4 _Tint; half4 _ShadeColor; half4 _RimColor; half _RimAmt; half _Amb; half4 _Emission;
    CBUFFER_END
    struct A { float4 pos : POSITION; float3 nrm : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; };
    ENDHLSL
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            struct V { float4 cs : SV_POSITION; float3 wn : TEXCOORD0; float3 wp : TEXCOORD1; half4 col : COLOR; float2 uv : TEXCOORD2; half fog : TEXCOORD3; };
            V vert(A i)
            {
                V o; o.wp = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.wp); o.wn = TransformObjectToWorldNormal(i.nrm);
                o.col = i.col; o.uv = TRANSFORM_TEX(i.uv, _MainTex); o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            half4 frag(V i, bool ff : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.wn); if (!ff) n = -n;
                float3 v = normalize(GetWorldSpaceViewDir(i.wp));
                Light l = GetMainLight(TransformWorldToShadowCoord(i.wp));
                half m = i.col.a;
                half skin = (m > 0.4 && m < 0.56) ? 1 : 0, hair = (m > 0.1 && m < 0.35) ? 1 : 0;
                half metal = (m > 0.7 && m < 0.82) ? 1 : 0, jade = (m > 0.56 && m < 0.7) ? 1 : 0, silk = (m > 0.85 && m < 0.95) ? 1 : 0;
                half3 base = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb * i.col.rgb * _Tint.rgb;
                half wrap = lerp(0.35, 0.6, skin);
                half ndl = dot(n, l.direction);
                half d = saturate((ndl + wrap) / (1 + wrap)); d = d * d * (3 - 2 * d);
                half sh = lerp(0.6, 1.0, l.shadowAttenuation);           // 投影偏淡: 低分辨率阴影在白内衫上不显锯齿
                d *= sh;
                half3 lightC = 0.5 + 0.45 * l.color.rgb;
                half3 shade = _ShadeColor.rgb * base * 0.8;
                half3 c = lerp(shade, base * lightC, d);
                c += skin * base * half3(0.22, 0.06, 0.03) * saturate(1 - abs(ndl)) * 0.8;          // 皮肤透光: 明暗交界处偏暖
                c += SampleSH(n) * base * _Amb;
                float3 h = normalize(l.direction + v); half nh = saturate(dot(n, h));
                half spec = hair * pow(nh, 30) * 0.35 + silk * pow(nh, 22) * 0.12 + metal * pow(nh, 50) * 0.8 + jade * pow(nh, 70) * 0.6 + skin * pow(nh, 18) * 0.05;
                c += spec * l.color.rgb * sh;
                c += jade * base * 0.18 + metal * base * 0.1;
                half rim = pow(1 - saturate(dot(n, v)), 3.5) * _RimAmt * saturate(ndl * 0.5 + 0.6);
                c += _RimColor.rgb * rim + _Emission.rgb;
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex sv
            #pragma fragment sf
            float3 _LightDirection;
            float4 sv(A i) : SV_POSITION
            {
                float3 wp = TransformObjectToWorld(i.pos.xyz); float3 wn = TransformObjectToWorldNormal(i.nrm);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(wp, wn, _LightDirection));
                #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;
            }
            half4 sf() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex dv
            #pragma fragment df
            float4 dv(A i) : SV_POSITION { return TransformObjectToHClip(i.pos.xyz); }
            half df() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
