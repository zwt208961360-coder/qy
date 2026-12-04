// 凡人群众(观星楼黑甲军/禁军、皇城战团): Blender 管线的 m_*/w_* 模型, GPU instancing + 顶点着色器里做骨骼蒙皮。
// 骨骼动画烘在一张小浮点贴图 _BoneTex 里(MortalCrowd.cs): 每行一帧, 每根骨 3 个像素 = 3x4 矩阵(已乘绑定逆矩阵, 模型空间)。
// 每个实例只带一个浮点 _Frame(行号, 带小数 = 与下一行插值), CPU 按兵的状态(站立/行进/挥砍/挺枪/拉弓/举盾/倒地)算出来。
// 顶点: uv1 = (骨0, 骨1, 权重0, 0)。兵器/盾/弓是挂在"虚拟骨"上的部件, 该骨矩阵为 0 时部件缩成一点(不画)。
// 光照与 Qingyun/Char(QYChar.shader)同一套: 顶点色 x 图集, 顶点 alpha 区分材质(1 布 .9 绸 .75 金属 .62 玉 .5 皮肤 .25 头发)。
// 必须从 Resources/Crowd/QYCrowdSkin.mat(勾了 GPU Instancing)实例化材质, 否则打包时实例化变体会被剔除(exe 里看不到凡人)。
Shader "Qingyun/CrowdSkin"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
        _BoneTex ("Bones", 2D) = "black" {}
        _ShadeColor ("Shade", Color) = (0.46,0.5,0.64,1)
        _RimColor ("Rim", Color) = (0.42,0.6,0.78,1)
        _RimAmt ("RimAmt", Float) = 0.22
        _Amb ("Ambient", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D_FLOAT(_BoneTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float4 _BoneTex_ST; half4 _ShadeColor; half4 _RimColor; half _RimAmt; half _Amb;
            CBUFFER_END
            UNITY_INSTANCING_BUFFER_START(QYCrowdInst)
                UNITY_DEFINE_INSTANCED_PROP(float, _Frame)
            UNITY_INSTANCING_BUFFER_END(QYCrowdInst)

            struct A { float4 pos : POSITION; float3 nrm : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; float4 bw : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 wn : TEXCOORD0; float3 wp : TEXCOORD1; half4 col : COLOR; float2 uv : TEXCOORD2; half fog : TEXCOORD3; };

            float3x4 BoneAt(int b, int f)
            {
                int x = b * 3;
                return float3x4(LOAD_TEXTURE2D(_BoneTex, int2(x, f)), LOAD_TEXTURE2D(_BoneTex, int2(x + 1, f)), LOAD_TEXTURE2D(_BoneTex, int2(x + 2, f)));
            }
            float3x4 Bone(int b, int f0, float t) { return lerp(BoneAt(b, f0), BoneAt(b, f0 + 1), t); }

            V vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float fr = max(0, UNITY_ACCESS_INSTANCED_PROP(QYCrowdInst, _Frame));
                int f0 = (int)floor(fr); float t = fr - f0;
                int b0 = (int)(i.bw.x + .5), b1 = (int)(i.bw.y + .5); float w0 = i.bw.z;
                float3x4 M = Bone(b0, f0, t) * w0 + Bone(b1, f0, t) * (1 - w0);
                float3 p = mul(M, float4(i.pos.xyz, 1)); float3 n = mul((float3x3)M, i.nrm);
                V o; o.wp = TransformObjectToWorld(p); o.cs = TransformWorldToHClip(o.wp); o.wn = TransformObjectToWorldNormal(n);
                o.col = i.col; o.uv = TRANSFORM_TEX(i.uv, _MainTex); o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }
            half4 frag(V i, bool ff : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.wn); if (!ff) n = -n;
                float3 v = normalize(GetWorldSpaceViewDir(i.wp));
                Light l = GetMainLight();
                half m = i.col.a;
                half skin = (m > 0.4 && m < 0.56) ? 1 : 0, hair = (m > 0.1 && m < 0.35) ? 1 : 0;
                half metal = (m > 0.7 && m < 0.82) ? 1 : 0, silk = (m > 0.85 && m < 0.95) ? 1 : 0;
                half3 base = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb * i.col.rgb;
                half wrap = lerp(0.35, 0.6, skin);
                half ndl = dot(n, l.direction);
                half d = saturate((ndl + wrap) / (1 + wrap)); d = d * d * (3 - 2 * d);
                half3 lightC = 0.5 + 0.45 * l.color.rgb;
                half3 c = lerp(_ShadeColor.rgb * base * 0.8, base * lightC, d);
                c += SampleSH(n) * base * _Amb;
                float3 h = normalize(l.direction + v); half nh = saturate(dot(n, h));
                c += (hair * pow(nh, 30) * 0.3 + silk * pow(nh, 22) * 0.12 + metal * pow(nh, 50) * 0.8) * l.color.rgb;
                c += metal * base * 0.1;
                c += _RimColor.rgb * pow(1 - saturate(dot(n, v)), 3.5) * _RimAmt * saturate(ndl * 0.5 + 0.6);
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
