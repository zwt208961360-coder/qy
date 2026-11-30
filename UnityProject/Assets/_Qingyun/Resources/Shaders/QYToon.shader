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
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
        [HideInInspector] _ZWrite ("ZW", Float) = 1
    }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
    CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST; half _Flat; half _Dim;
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
                half3 lit = lerp(_ShadeColor.rgb * baseC * 0.7, baseC * (0.5 + 0.45 * l.color.rgb), smoothstep(0.0, 1.0, band)); lit *= _Dim;
                half rim = pow(1 - saturate(dot(n, v)), _RimPower) * _RimAmt * saturate(nl + 0.2);
                half3 c = lit + _RimColor.rgb * rim + _Emission.rgb;
                c = MixFog(c, i.fog);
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
                o.cs = cs; o.wn = 0; o.wp = 0; o.col = 1; o.uv = 0; o.fog = ComputeFogFactor(cs.z); return o;
            }
            half4 frag(V i) : SV_Target { return half4(MixFog(_OutlineColor.rgb, i.fog), 1); }
            ENDHLSL
        }
    }
}
