Shader "Qingyun/Toon"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,1)
        _ShadeColor ("Shade", Color) = (0.38,0.42,0.6,1)
        _RimColor ("Rim", Color) = (0.6,0.9,1,1)
        _RimPower ("RimPower", Float) = 3
        _RimAmt ("RimAmt", Float) = 0.5
        [HDR] _Emission ("Emission", Color) = (0,0,0,1)
        _OutlineColor ("OutlineColor", Color) = (0.03,0.05,0.1,1)
        _OutlineWidth ("OutlineWidth", Float) = 0
        _Steps ("Steps", Float) = 3
        _MainTex ("Tex", 2D) = "white" {}
        _Flat ("Flat", Float) = 1
        _Dim ("Dim", Float) = 0.95
        _Detail ("World Detail (static scenery)", Float) = 0
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
        [HideInInspector] _ZWrite ("ZW", Float) = 1
    }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "QYAtmo.hlsl"
    TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
    CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST; half _Flat; half _Dim; half _Detail;
        half4 _BaseColor; half4 _ShadeColor; half4 _RimColor; half _RimPower; half _RimAmt;
        half4 _Emission; half4 _OutlineColor; half _OutlineWidth; half _Steps;
    CBUFFER_END
    struct A { float4 pos : POSITION; float3 nrm : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; };
    struct V { float4 cs : SV_POSITION; float3 wn : TEXCOORD0; float3 wp : TEXCOORD1; half4 col : COLOR; half fog : TEXCOORD2; float2 uv : TEXCOORD3; };
    ENDHLSL
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            V vert(A i)
            {
                V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.wn = TransformObjectToWorldNormal(i.nrm);
                o.wp = TransformObjectToWorld(i.pos.xyz); o.col = i.col; o.fog = ComputeFogFactor(o.cs.z); o.uv = TRANSFORM_TEX(i.uv, _MainTex); return o;
            }
            half4 frag(V i) : SV_Target
            {
                Light l = GetMainLight(); float3 n = normalize(i.wn);
                float3 v = normalize(GetWorldSpaceViewDir(i.wp));
                if (_Flat > 0.5) { n = normalize(cross(ddy(i.wp), ddx(i.wp))); if (dot(n, v) < 0) n = -n; }
                half nl = dot(n, l.direction) * 0.5 + 0.5;
                half st = max(2, _Steps); half band = floor(nl * st) / (st - 1); band = saturate(band);
                half4 tx = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv); half3 baseC = _BaseColor.rgb * i.col.rgb * tx.rgb;
                half rim = pow(1 - saturate(dot(n, v)), _RimPower) * _RimAmt * saturate(nl + 0.2);
                half3 c;
                if (_QYAtmo.x > 0.5)
                {   // 氛围路径(EnvPolish.Atmo): 主光阴影 + 半球环境光 + 点光源 + 高度雾; 静态布景(_Detail)再加世界空间噪声与墙脚压暗
                    half sh = lerp(1.0, MainLightRealtimeShadow(TransformWorldToShadowCoord(i.wp)), _QYAtmo.w) * qyCloudShade(i.wp);      // cloud shadow (ShanmenDay); 1 when _QYSunCol.a = 0
                    half det = _Detail * _QYAtmo.y;
                    if (det > 0.001)
                    {
                        float nz = (qyNoise(i.wp * 0.21 + 11.3) - 0.5) * 0.55 + (qyNoise(i.wp * 1.7) - 0.5) * 0.3 + (qyNoise(i.wp * 6.3 + 5.1) - 0.5) * 0.15;
                        baseC *= 1.0 + det * nz * 1.6;
                        half wall = saturate(1.0 - abs(n.y) * 1.6);      // 竖直面: 墙脚积灰/潮气压暗
                        baseC *= 1.0 - _Detail * _QYAtmo.z * wall * saturate(1.0 - i.wp.y / 2.6) * 0.55;
                    }
                    half3 amb = lerp(_QYAmbGnd.rgb, _QYAmbSky.rgb, n.y * 0.5 + 0.5);
                    half key = smoothstep(0.0, 1.0, band) * sh;
                    half3 light = amb + l.color.rgb * key;
                    #ifdef _ADDITIONAL_LIGHTS
                    uint cnt = GetAdditionalLightsCount();
                    for (uint k = 0u; k < cnt; k++)
                    {
                        Light al = GetAdditionalLight(k, i.wp);
                        light += al.color * al.distanceAttenuation * saturate(dot(n, al.direction) * 0.6 + 0.4);
                    }
                    #endif
                    c = lerp(_ShadeColor.rgb * baseC, baseC, 0.65 + 0.35 * key) * light * _Dim;
                    c += _RimColor.rgb * rim * sh * l.color.rgb + _Emission.rgb;
                    c = qyApplyFog(c, i.wp);
                }
                else
                {
                    half3 lit = lerp(_ShadeColor.rgb * baseC * 0.7, baseC * (0.5 + 0.45 * l.color.rgb), smoothstep(0.0, 1.0, band)); lit *= _Dim;
                    c = lit + _RimColor.rgb * rim + _Emission.rgb;
                    c = MixFog(c, i.fog);
                }
                return half4(c, _BaseColor.a * tx.a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            V vert(A i)
            {
                V o; float4 cs = TransformObjectToHClip(i.pos.xyz);
                float3 nc = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(i.nrm));
                float2 d = normalize(nc.xy + 1e-5);
                cs.xy += d * _OutlineWidth * cs.w * 0.012 * (_OutlineWidth > 0 ? 1 : 0);
                if (_OutlineWidth <= 0) cs = float4(2, 2, 2, 1);
                o.cs = cs; o.wn = 0; o.wp = TransformObjectToWorld(i.pos.xyz); o.col = 1; o.uv = 0; o.fog = ComputeFogFactor(cs.z); return o;
            }
            half4 frag(V i) : SV_Target { if (_QYAtmo.x > 0.5) return half4(qyApplyFog(_OutlineColor.rgb, i.wp), 1); return half4(MixFog(_OutlineColor.rgb, i.fog), 1); }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex sv
            #pragma fragment sf
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            float4 sv(A i) : SV_POSITION
            {
                float3 wp = TransformObjectToWorld(i.pos.xyz); float3 wn = TransformObjectToWorldNormal(i.nrm);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 ld = normalize(_LightPosition - wp);
                #else
                float3 ld = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(wp, wn, ld));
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
    }
}
