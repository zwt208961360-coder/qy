// 法宝能量壳: 控水珠 / 法力团 / 黑煞真气罩 / 灯焰光晕。
// 菲涅尔边缘 + 物体空间流动噪声(无贴图) + 顶点色。
//   _Mode 0: 加色(水珠/法力团/灯焰: 亮)   由 _SrcBlend/_DstBlend 决定(加色 1,1 / 混合 5,10)
//   _Dark  : 正面暗色烟体比例(黑煞: 中心发黑, 边缘紫光)
Shader "Qingyun/FabaoShell"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.4,0.8,1,0.6)
        [HDR] _EdgeColor ("Edge", Color) = (0.8,1,1,1)
        _EdgePow ("Edge Pow", Float) = 2.2
        _Noise ("Noise Scale", Float) = 3
        _Speed ("Flow Speed", Float) = 0.6
        _Streak ("Streak", Float) = 0.6
        _Dark ("Dark Core", Float) = 0
        [HideInInspector] _SrcBlend ("Src", Float) = 5
        [HideInInspector] _DstBlend ("Dst", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half4 _EdgeColor; half _EdgePow; half _Noise; half _Speed; half _Streak; half _Dark; half _SrcBlend; half _DstBlend;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 wn : TEXCOORD0; float3 wp : TEXCOORD1; float3 op : TEXCOORD2; half4 c : COLOR; half fog : TEXCOORD3; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i);
                o.wp = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.wp); o.wn = TransformObjectToWorldNormal(i.n);
                o.op = i.p.xyz; o.c = i.c; o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            float h3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float vn(float3 x)
            {
                float3 i = floor(x); float3 f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(h3(i), h3(i + float3(1,0,0)), f.x), lerp(h3(i + float3(0,1,0)), h3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(h3(i + float3(0,0,1)), h3(i + float3(1,0,1)), f.x), lerp(h3(i + float3(0,1,1)), h3(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.wn); float3 v = normalize(GetWorldSpaceViewDir(i.wp));
                half fres = pow(1 - saturate(abs(dot(n, v))), _EdgePow);
                float t = _Time.y * _Speed;
                float3 q = i.op * _Noise;
                float nz = vn(q + float3(0, t, t * 0.7)) * 0.6 + vn(q * 2.1 - float3(t * 1.3, 0, t)) * 0.4;
                // 流纹: 噪声等值线 → 细亮丝(水纹 / 真气流)
                half streak = saturate(1 - abs(nz - 0.5) * 9) * _Streak;
                half body = saturate(0.35 + nz * 0.65);
                half3 col = _Color.rgb * i.c.rgb * body + _EdgeColor.rgb * (fres + streak * (0.4 + fres));
                half a = saturate(_Color.a * i.c.a * (body * (1 - _Dark * 0.2) + fres * 1.2 + streak * 0.6));
                col = lerp(col, col * (0.15 + fres * 1.6 + streak), _Dark);
                col = MixFog(col, i.fog);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
