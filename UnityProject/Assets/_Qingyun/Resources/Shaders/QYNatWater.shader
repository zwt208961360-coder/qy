Shader "Qingyun/NatWater"
{
    // Tools/WebLab/fx.js 的流水(WATER_FS / makeStream)、瀑布水帘(makeFall)逐行移植。关键字:
    //   _W_STREAM  溪水: 沿河道中心线的带状网格(NatureKit.MakeStream), uv0 = (沿程米数, 横向米数), uv1 = 切向 xz, uv2 = (流速, 水深)。
    //              双相位流动(两套相位差半周期的噪声交替淡入淡出, 不拉伸) / 石头按圆柱绕流的势流解改流向、石后尾涡、迎水面水枕 / 风吹皱 /
    //              跌水处同心涟漪与白沫 / 浅处透底(本体色随水深) / 岸边泡沫线 / 天空色 + 菲涅尔 + 沿光线在烘焙高度图上步进的反射(不用屏幕空间反射) / 日光碎金。
    //   _W_FALL    水帘: 网格按「下落时间」均匀分段(NatureKit.MakeFall), uv0 = (横向米数, 下落时间), uv1.x = 离边缘(0 边 .. 1 中)。
    // 全局: _QYRock[8](水里的石头 x, z, 半径) / _QYRockN / _QYFallA[2](跌水落点 x, z, 影响半径, 强度); 烘焙图与风见 QYNature.hlsl。web 空间计算。
    Properties
    {
        _WaterDeep ("Deep", Vector) = (0.012, 0.075, 0.07, 0)
        _WaterShal ("Shallow", Vector) = (0.1, 0.2, 0.15, 0)
        _FlowT ("Flow period", Float) = 0.9
        _Seed ("Fall seed", Float) = 0
        _Tf ("Fall time", Float) = 1
        _Dens ("Fall density", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _W_STREAM _W_FALL
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "QYAtmo.hlsl"
            #include "QYNature.hlsl"
            float4 _WaterDeep, _WaterShal; float _FlowT, _Seed, _Tf, _Dens;
            float4 _QYRock[8], _QYFallA[2]; float _QYRockN;
            struct A { float3 pos : POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; };
            struct V { float4 cs : SV_POSITION; float3 wp : TEXCOORD0; float2 uv : TEXCOORD1; float4 fl : TEXCOORD2; };
            V vert(A i)
            {
                V o; float3 w = TransformObjectToWorld(i.pos); o.cs = TransformWorldToHClip(w); o.wp = qyW(w); o.uv = i.uv; o.fl = float4(i.uv1, i.uv2); return o;
            }
            float fxWave(float2 q) { return qyNoise(float3(q.x * 0.8, q.y * 2.4, 1.0)) * 0.6 + qyNoise(float3(q.x * 2.1 + 5.0, q.y * 5.3, 4.0)) * 0.4; }      // 顺流方向拉长的波纹
            float fxFoamN(float2 q) { return qyNoise(float3(q.x * 1.6, q.y * 4.5, 9.0)) * 0.6 + qyNoise(float3(q.x * 5.0, q.y * 11.0, 2.0)) * 0.4; }
            half4 frag(V i) : SV_Target
            {
                float3 vWp = i.wp; float2 vUv = i.uv; float uTime = _QYTime; float3 sunDir = qyWebSun(); float3 cam = qyW(GetCameraPositionWS());
            #if defined(_W_STREAM)
                float4 vFlow = i.fl;
                float2 T = normalize(vFlow.xy), Nv = float2(-T.y, T.x); float dep = vFlow.w, wake = 0.0, pillow = 0.0; float2 vel = T * vFlow.z;
                int rn = (int)(_QYRockN + 0.5);
                for (int k0 = 0; k0 < 8; k0++)
                {
                    if (k0 >= rn) break; float2 d = vWp.xz - _QYRock[k0].xy; float R = _QYRock[k0].z, r = max(length(d), 1e-3);
                    if (r < R * 6.0)
                    {
                        float2 dh = d / r; float kk = min(R * R / (r * r), 1.0) * smoothstep(6.0, 3.0, r / R);
                        vel -= kk * (2.0 * dot(vel, dh) * dh - vel);      // 圆柱绕流(势流): 迎水面驻点流速为 0, 两侧加速到 2 倍
                        float al = dot(d, T), si = dot(d, Nv);
                        wake = max(wake, step(0.0, al) * exp(-max(al, 0.0) / (5.0 * R)) * smoothstep(R * 1.25, R * 0.3, abs(si)) * smoothstep(R * 0.8, R * 1.1, r));      // 石后的尾涡带
                        pillow = max(pillow, smoothstep(R * 1.45, R * 1.05, r) * smoothstep(0.3, -0.5, al / R));      // 迎水面壅起的水枕
                    }
                }
                vel *= 1.0 - 0.8 * wake; float spd = length(vel); float2 adv = float2(dot(vel, T), dot(vel, Nv)) * _FlowT;
                float ph = uTime / _FlowT, p0 = frac(ph), p1 = frac(ph + 0.5), w0 = 1.0 - abs(2.0 * p0 - 1.0), w1 = 1.0 - w0;      // 双相位
                float2 q0 = vUv - adv * (p0 - 0.5), q1 = vUv - adv * (p1 - 0.5) + 3.7;
                float3 wv = qyWindN(vWp); float2 wd = _QYWindN.xy, wc = float2(-wd.y, wd.x);
                float still = 1.0 - smoothstep(0.15, 1.2, spd), fAmp = 0.01 + 0.06 * smoothstep(0.1, 2.4, spd) + 0.05 * wake, rAmp = (0.003 + 0.03 * wv.z) * still;
                const float e = 0.07; float h[3];
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float2 o = k == 1 ? float2(e, 0.0) : (k == 2 ? float2(0.0, e) : float2(0.0, 0.0)); float2 ou = float2(dot(o, T), dot(o, Nv)), pw = vWp.xz + o;
                    float hh = (fxWave(q0 + ou) * w0 + fxWave(q1 + ou) * w1) * fAmp;
                    hh += qyNoise(float3(dot(pw, wd) * 6.0 - uTime * 3.0, dot(pw, wc) * 2.2, uTime * 0.4)) * rAmp + qyNoise(float3(pw * 3.0 + 9.0, uTime * 0.5)) * 0.004 * still;      // 风吹皱
                    [unroll] for (int f = 0; f < 2; f++) { float rr = length(pw - _QYFallA[f].xy); hh += sin(rr * 6.0 - uTime * 8.0) * exp(-rr / max(_QYFallA[f].z, 1e-3)) * _QYFallA[f].w * 0.02; }      // 跌水处的同心涟漪
                    h[k] = hh;
                }
                float3 n = normalize(float3((h[0] - h[1]) / e, 1.0, (h[0] - h[2]) / e));
                float far = smoothstep(12.0, 70.0, length(cam - vWp));      // 远处细波看不清(相当于更粗糙): 镜面反射弱、地平线的天光压暗(涧里水平方向反射的是崖与树), 否则远看一片灰白
                float3 Vv = normalize(cam - vWp); float fres = (0.02 + 0.98 * pow(1.0 - saturate(dot(n, Vv)), 5.0)) * (1.0 - 0.45 * far);
                float3 Rf = reflect(-Vv, n); Rf.y = abs(Rf.y) + 0.03; Rf = normalize(Rf);
                float3 sky = lerp(_QYSkyHor.rgb * (1.0 - 0.4 * far), _QYSkyTop.rgb, pow(saturate(Rf.y), 0.55)) + _QYSunCol.rgb * pow(max(dot(Rf, sunDir), 0.0), 40.0) * 0.25;
                float4 hit = fxTrace(vWp, Rf); float3 refl = lerp(sky, hit.rgb, hit.a);
                float sh = 1.0 - fxTrace(vWp + float3(0.0, 0.05, 0.0), sunDir).a * 0.85;
                float3 amb = lerp(_QYSkyHor.rgb, _QYSkyTop.rgb, 0.4) * 0.5, lit = amb + _QYSunCol.rgb * sh * 0.75;
                float3 body = lerp(_WaterShal.rgb, _WaterDeep.rgb, 1.0 - exp(-dep * 1.3)) * lit;      // 浅处透出河床, 深处发青
                float aB = 1.0 - exp(-max(dep, 0.0) * 2.6);
                float3 c = lerp(body, refl, fres); float a = lerp(aB, 1.0, fres);
                c += _QYSunCol.rgb * pow(max(dot(Rf, sunDir), 0.0), 500.0) * 8.0 * sh;      // 日光碎金
                float fn = fxFoamN(q0) * w0 + fxFoamN(q1) * w1, fa = smoothstep(0.12, 0.0, dep) * (0.3 + 0.7 * smoothstep(0.1, 1.0, spd));      // 岸边泡沫线
                fa = max(fa, smoothstep(1.2, 2.8, spd) * 0.85); fa = max(fa, max(wake * 0.9, pillow));      // 急流白水 / 尾涡 / 水枕
                [unroll] for (int f2 = 0; f2 < 2; f2++) fa = max(fa, smoothstep(_QYFallA[f2].z * 0.9, 0.0, length(vWp.xz - _QYFallA[f2].xy)) * _QYFallA[f2].w);      // 跌水处的白沫
                float foam = smoothstep(0.0, 0.22, fa - (1.0 - fn) * 0.9);
                c = lerp(c, float3(0.9, 0.94, 0.96) * (amb * 1.3 + _QYSunCol.rgb * sh * 0.55), foam); a = max(a, foam * 0.96);
                a *= smoothstep(0.0, 0.025, dep);
                return half4(qyTone(qyAerial(c, qyW(vWp))), a);
            #else
                float vE = i.fl.x; float sx = vUv.x * 3.2 + _Seed, adv = vUv.y - uTime, k = vUv.y / _Tf;
                float n1 = qyNoise(float3(sx, adv * 1.5, 2.0 + _Seed)), n2 = qyNoise(float3(sx * 3.1, adv * 3.2 + n1, 7.0)), n3 = qyNoise(float3(sx * 9.0, adv * 7.0, 3.0));      // 分缕
                float dens = n1 * 0.5 + n2 * 0.32 + n3 * 0.18, thick = smoothstep(0.0, 0.45, vE + (n2 - 0.5) * 0.5 * (0.3 + k));      // 两侧边缘破碎
                float thr = lerp(0.16, 0.5, k) / _Dens, a = smoothstep(thr, thr + 0.22, dens * thick + 0.2 * thick * (1.0 - k)) * smoothstep(0.0, 0.04, vUv.y);      // 越往下越碎
                float sh = 1.0 - fxTrace(vWp, sunDir).a * 0.7; float3 amb = lerp(_QYSkyHor.rgb, _QYSkyTop.rgb, 0.4) * 0.55;
                float3 c = lerp(float3(0.42, 0.56, 0.58), float3(0.93, 0.96, 1.0), smoothstep(0.38, 0.72, dens + 0.25 * k)) * (amb * 1.25 + _QYSunCol.rgb * sh * 0.5);
                return half4(qyTone(qyAerial(c, qyW(vWp))), a * 0.92);
            #endif
            }
            ENDHLSL
        }
    }
}
