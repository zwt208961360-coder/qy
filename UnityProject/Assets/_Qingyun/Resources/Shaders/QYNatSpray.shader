Shader "Qingyun/NatSpray"
{
    // Tools/WebLab/fx.js makeSpray(水珠) / makeMist(水雾)逐行移植: 朝向相机的小片, 位置全由时间在顶点里算出(抛物线 / 升起后被风带走)。
    // 实例数据 StructuredBuffer<float4> _Inst(每实例一个随机 float4), NatureKit.Inst 用 RenderMeshIndirect 画。web 空间计算。
    //   _S_SPRAY: _UA = (x, y, z, 水平初速 v0), _UB = (方向 dx, dz, 水帘宽, 下落时间 Tf)      _S_MIST: _UA = (x, y, z, 半径)
    Properties { _UA ("A", Vector) = (0, 0, 0, 1) _UB ("B", Vector) = (0, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _S_SPRAY _S_MIST
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "QYAtmo.hlsl"
            #include "QYNature.hlsl"
            float4 _UA, _UB; StructuredBuffer<float4> _Inst;
            struct A { float3 pos : POSITION; float2 uv : TEXCOORD0; uint id : SV_InstanceID; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float a : TEXCOORD1; float s : TEXCOORD2; float3 wp : TEXCOORD3; };
            V vert(A i)
            {
                V o; o.uv = i.uv; float4 aRnd = _Inst[i.id]; float uTime = _QYTime; float3 c; float sz; o.s = 0;
            #if defined(_S_SPRAY)
                float2 dir = _UB.xy, lat = float2(-dir.y, dir.x);
                if (aRnd.x < 0.55)
                {      // 水帘两侧甩出去的
                    float tau = frac(aRnd.w + uTime / (_UB.w * 1.05)) * _UB.w * 1.05, a = (aRnd.y * 2.0 - 1.0); a = sign(a) * pow(abs(a), 0.4);
                    float2 h = lat * (a * _UB.z * 0.5 + (a * 0.9 + aRnd.z - 0.5) * tau) + dir * (_UA.w * (1.0 + 0.35 * aRnd.z)) * tau; c = float3(_UA.x + h.x, _UA.y - 4.9 * tau * tau, _UA.z + h.y); o.a = smoothstep(0.0, 0.3, tau) * 0.8; sz = 0.035 + 0.05 * aRnd.z;
                }
                else
                {      // 落点溅起的
                    float vy = 2.0 + 4.5 * aRnd.y, T = 2.0 * vy / 9.8, lt = frac(aRnd.w + uTime / T) * T, an = aRnd.z * 6.2831; float2 o2 = dir * (_UA.w * _UB.w) + lat * ((aRnd.x - 0.775) * 4.4 * _UB.z * 0.5);
                    float2 h = o2 + float2(cos(an), sin(an)) * (0.4 + 1.6 * aRnd.x) * lt; c = float3(_UA.x + h.x, _UA.y - 4.9 * _UB.w * _UB.w + vy * lt - 4.9 * lt * lt, _UA.z + h.y); o.a = 0.75 * (1.0 - lt / T); sz = 0.03 + 0.05 * aRnd.y;
                }
            #else
                o.s = aRnd.w * 37.0; float life = frac(aRnd.w + uTime * (0.1 + 0.08 * aRnd.x)), an = aRnd.y * 6.2831; float3 wv = qyWindN(_UA.xyz);
                c = _UA.xyz + float3(cos(an), 0.0, sin(an)) * _UA.w * (0.2 + 0.8 * aRnd.z) * (0.5 + life); c.y += 0.3 + life * (2.0 + 3.5 * aRnd.x); c.xz += wv.xy * life * life * 1.6;      // 升起, 再被风带走
                o.a = sin(3.14159 * life) * (0.5 + 0.5 * aRnd.z); sz = _UA.w * (1.2 + 2.2 * life);
            #endif
                float3 w = qyW(c); o.wp = w; float3 mv = TransformWorldToView(w); mv.xy += i.pos.xy * sz; o.cs = TransformWViewToHClip(mv); return o;
            }
            half4 frag(V i) : SV_Target
            {
            #if defined(_S_SPRAY)
                float d = length(i.uv - 0.5) * 2.0; clip(1.0 - d);
                float3 c = lerp(_QYSkyHor.rgb, _QYSkyTop.rgb, 0.4) * 0.7 + _QYSunCol.rgb * 0.45; float a = i.a * (1.0 - d * d);
            #else
                float2 q = i.uv - 0.5; float d = length(q) * 2.0, nz = qyNoise(float3(q * 3.0 + i.s, _QYTime * 0.25 + i.s)); float a = smoothstep(1.0, 0.1, d + (nz - 0.5) * 0.9) * i.a * 0.16;
                float3 c = lerp(_QYSkyHor.rgb, _QYSkyTop.rgb, 0.3) * 0.75 + _QYSunCol.rgb * 0.35;
            #endif
                return half4(qyTone(c), a);
            }
            ENDHLSL
        }
    }
}
