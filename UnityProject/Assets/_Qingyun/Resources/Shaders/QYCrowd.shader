// 布景人群(GPU instancing): 皇城禁军 vs 魔教 的远景拼杀(CitySkirmish.cs)。
// 每个实例的相位由其世界坐标哈希得到, 不需要逐实例属性; 动作全在顶点着色器里(零 CPU 开销):
//   uv.x = 持兵手臂权重(绕肩部 x 轴劈砍), uv.y = 自发光强度(剑光/刀光); uv.y > 4 的网格(剑光交击星芒)按节拍缩放闪现。
//   _Anim = 0 时完全静止(倒地的尸身、旗帜)。
//   顶点色 alpha > .5 的网格(步战的凡人武者)每隔几秒纵身高跳一次(离地约 2 米, 凡人武者跳得比常人高); 弓手/骑兵 alpha = 0 不跳。
Shader "Qingyun/Crowd"
{
    Properties { _Anim ("Anim", Float) = 1 _Speed ("Speed", Float) = 1 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Anim; float _Speed; CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; half4 c : COLOR; float3 wn : TEXCOORD0; half fog : TEXCOORD1; half e : TEXCOORD2; };
            V vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o;
                float3 org = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                float ph = frac(sin(dot(org.xz, float2(12.9898, 78.233))) * 43758.5453) * 6.2831;
                float t = _Time.y * _Speed + ph;
                float3 p = i.p.xyz; float3 n = i.n;
                if (_Anim > .5)
                {
                    if (i.uv.y > 4)
                    {
                        // 交击星芒: 大部分时间缩成 0, 每 ~2.7 秒亮一下
                        float fl = pow(saturate(sin(t * 2.3 + ph * 3.0)), 10);
                        p *= fl * 1.6;
                    }
                    else
                    {
                        float sw = i.uv.x;
                        float rate = 3.1 + frac(ph * 7.1) * 1.4;
                        float a = (sin(t * rate) * 1.05 - .15) * sw;
                        float3 q = p - float3(0, 1.36, 0); float ca = cos(a), sa = sin(a);
                        q = float3(q.x, q.y * ca - q.z * sa, q.y * sa + q.z * ca);
                        float3 qn = float3(n.x, n.y * ca - n.z * sa, n.y * sa + n.z * ca);
                        p = sw > .01 ? q + float3(0, 1.36, 0) : p; n = sw > .01 ? qn : n;
                        // 进退步 + 起伏 + 上身前倾
                        p.z += sin(t * .9) * .38;
                        p.y += abs(sin(t * rate)) * .05;
                        p.z += p.y * .08 * sin(t * rate);
                        // 纵跳: 每个实例错开相位, 约 9 秒一跳, 腾空约 .8 秒; 起跳时身子前倾
                        float jp = i.c.a > .5 ? pow(saturate(sin(t * .7 + ph * 3.7)), 14) : 0;
                        p.y += jp * 2.1; p.z += jp * .6;
                    }
                }
                float3 wp = TransformObjectToWorld(p);
                o.cs = TransformWorldToHClip(wp);
                o.wn = TransformObjectToWorldNormal(n);
                o.c = i.c; o.e = i.uv.y;
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                Light L = GetMainLight();
                float3 nn = normalize(i.wn);
                half nl = saturate(abs(dot(nn, L.direction)));
                half3 amb = SampleSH(nn);
                half3 col = i.c.rgb * (amb + L.color * nl * .75) + i.c.rgb * i.e;
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
