// 法宝材质(半写实国漫): 顶点色 RGB = 固有色, A = 材质遮罩
//   A ∈ [0, .5]  : 金属度 (0 哑光布/木/绳, .5 镜面钢/金)
//   A ∈ (.5, 1]  : 自发光 (符文/刃光/灯焰, 亮度 _EmitBoost, 超过泛光阈值)
// 光照: 柔和两阶漫反射(贴合 Toon 场景) + 天空/地面环境反射(SH) + 地平线高光带(刀身流光) + Blinn 高光 + 菲涅尔边光。
// 透明模式(玉盾): _SrcBlend/_DstBlend/_ZWrite + _FresAlpha(边缘更实, 正面通透)。
Shader "Qingyun/Fabao"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1,1,1,1)
        [HDR] _EmitTint ("Emit Tint", Color) = (1,1,1,1)
        _EmitBoost ("Emit Boost", Float) = 2.6
        _RimColor ("Rim", Color) = (0.55,0.8,1,1)
        _RimAmt ("Rim Amount", Float) = 0.55
        _Spec ("Spec", Float) = 1.4
        _Gloss ("Gloss", Float) = 64
        _Band ("Env Band", Float) = 0.9
        _FresAlpha ("Fresnel Alpha", Float) = 0
        _OutlineColor ("OutlineColor", Color) = (0.03,0.05,0.1,1)
        _OutlineWidth ("OutlineWidth", Float) = 0
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
        [HideInInspector] _ZWrite ("ZW", Float) = 1
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor; half4 _EmitTint; half _EmitBoost; half4 _RimColor; half _RimAmt;
        half _Spec; half _Gloss; half _Band; half _FresAlpha; half4 _OutlineColor; half _OutlineWidth;
    CBUFFER_END
    struct A { float4 pos : POSITION; float3 nrm : NORMAL; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_POSITION; float3 wn : TEXCOORD0; float3 wp : TEXCOORD1; half4 col : COLOR; half fog : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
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
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.wp = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.wp);
                o.wn = TransformObjectToWorldNormal(i.nrm); o.col = i.col; o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                Light l = GetMainLight();
                float3 n = normalize(i.wn); if (!front) n = -n;
                float3 v = normalize(GetWorldSpaceViewDir(i.wp));
                half3 albedo = i.col.rgb * _BaseColor.rgb;
                half a = i.col.a;
                half emis = saturate(a * 2 - 1.0);
                half metal = saturate(a * 2) * (1 - emis);
                half ndl = dot(n, l.direction);
                // 柔和两阶: 与场景 Toon 的分阶相近, 但边界柔化, 显得"工笔"而非"卡通"
                half ramp = smoothstep(-0.12, 0.28, ndl) * 0.75 + saturate(ndl) * 0.25;
                half3 amb = max(SampleSH(n), 0.05);
                half3 lightC = l.color.rgb;
                half3 diff = albedo * (amb * 0.85 + lightC * ramp * 0.8);
                // 金属: 反射天空(SH) + 地平线一道亮带(刀身流光) + 地面暗色
                float3 r = reflect(-v, n);
                half3 env = max(SampleSH(r), 0.04) * 1.35;
                half band = exp(-pow((r.y - 0.12) * 7.0, 2)) * _Band;
                half sky = saturate(r.y * 0.5 + 0.5);
                // 夜景 SH 很暗: 给金属一个"天光"底, 不至于金银发黑
                env = (env + 0.22 + lightC * 0.12) * lerp(0.45, 1.15, sky) + band * (lightC * 0.6 + 0.45) * lerp(half3(1,1,1), albedo * 1.5, 0.6);      // 亮带带固有色: 金仍是金, 不洗成银
                half3 h = normalize(l.direction + v);
                half sp = pow(saturate(dot(n, h)), _Gloss) * _Spec * saturate(ndl * 4);
                half3 metAlb = albedo * (albedo * 0.75 + 0.25) * 1.35;      // 金属固有色加深(反射是"有色"的): 金更金, 钢基本不变
                half3 metC = metAlb * (env + lightC * ramp * 0.45) + sp * lightC * lerp(half3(1,1,1), albedo, 0.35);
                half3 c = lerp(diff + sp * lightC * 0.12, metC, metal);
                // 边光(菲涅尔)
                half fres = pow(1 - saturate(dot(n, v)), 3);
                c += _RimColor.rgb * fres * _RimAmt * (0.35 + 0.65 * metal);
                // 自发光
                c = lerp(c, i.col.rgb * _EmitTint.rgb * _EmitBoost, emis);
                c = MixFog(c, i.fog);
                half alpha = _BaseColor.a * lerp(1, saturate(0.5 + fres * 1.2), _FresAlpha);
                alpha = max(alpha, emis * _BaseColor.a);
                return half4(c, alpha);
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
            #pragma multi_compile_instancing
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 cs = TransformObjectToHClip(i.pos.xyz);
                float3 nc = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(i.nrm));
                float2 d = normalize(nc.xy + 1e-5);
                cs.xy += d * _OutlineWidth * cs.w * 0.012;
                if (_OutlineWidth <= 0) cs = float4(2, 2, 2, 1);
                o.cs = cs; o.wn = 0; o.wp = 0; o.col = 1; o.fog = ComputeFogFactor(cs.z); return o;
            }
            half4 frag(V i) : SV_Target { return half4(MixFog(_OutlineColor.rgb, i.fog), 1); }
            ENDHLSL
        }
    }
}
