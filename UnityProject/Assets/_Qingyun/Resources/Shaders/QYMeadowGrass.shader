Shader "Qingyun/MeadowGrass"
{
    // 草叶 + 花 + 落花: 实例数据在 StructuredBuffer _Inst(每实例 2 个 float4: off.xyz,rnd.x / rnd.yzw,0), 由 Graphics.RenderMeshIndirect 绘制。
    // 位置计算全在 web 空间(Z 取反), 最后转回 Unity 世界。_Kind: 0 草 1 花 2 落花
    // 分块绘制(MeadowKit.Layer): 每块一次间接绘制, 块起点 _InstBase 走 MaterialPropertyBlock(SV_InstanceID 不含 startInstance)。
    Properties
    {
        _Fade ("Radial fade: center xz (web), r0, r1", Vector) = (0, 0, 100000, 200000)
        _CamFade ("Camera-distance fade: start, end", Vector) = (100000, 200000, 0, 0)
        _GrassH ("Grass height scale", Float) = 1
        _GrassTint ("Grass tint", Vector) = (1, 1, 1, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite On
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _KIND_GRASS _KIND_FLOWER _KIND_PETAL
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "QYAtmo.hlsl"
            StructuredBuffer<float4> _Inst;
            float4 _PetalBox, _PetalCenter, _PetalTint;      // xyz: 范围盒 / 中心(web 空间) / 花瓣色
            float _InstBase, _GrassH; float4 _Fade, _CamFade, _GrassTint;      // 块起点 / 草高倍率 / 以某点为心的径向收矮(展台) / 按离镜头距离收矮(山门) / 草色倍率
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; uint id : SV_InstanceID; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float2 uv : TEXCOORD1; float4 r : TEXCOORD2; float bend : TEXCOORD3; };

            float3x3 rotAx(float3 a, float t)
            {
                float c = cos(t), s = sin(t), o = 1.0 - c;
                return float3x3(float3(o*a.x*a.x+c, o*a.x*a.y+a.z*s, o*a.x*a.z-a.y*s),
                                float3(o*a.x*a.y-a.z*s, o*a.y*a.y+c, o*a.y*a.z+a.x*s),
                                float3(o*a.x*a.z+a.y*s, o*a.y*a.z-a.x*s, o*a.z*a.z+c));      // 行 = GLSL 的列, 用 mul(v, M) 等价 GLSL 的 M*v
            }

            V vert(A i)
            {
                uint id = i.id + (uint)_InstBase;
                V o; float4 d0 = _Inst[id * 2], d1 = _Inst[id * 2 + 1];
                float3 aOff = d0.xyz; float4 aRnd = float4(d0.w, d1.xyz);
                o.uv = i.uv; o.r = aRnd; o.bend = 0;
                float3 w3;
            #if defined(_KIND_GRASS)
                float h = lerp(0.22, 0.6, aRnd.x * aRnd.x) * (0.75 + 0.9 * qyNoise(aOff * 0.13)) * smoothstep(_Fade.w, _Fade.z, length(aOff.xz - _Fade.xy))
                        * smoothstep(_CamFade.y, _CamFade.x, distance(aOff, qyW(GetCameraPositionWS()))) * _GrassH; float w = lerp(0.022, 0.042, aRnd.y);
                float ang = aRnd.z * 6.2831; float2 fw = float2(cos(ang), sin(ang));
                float3 p = float3(fw.y * i.p.x * w, i.p.y * h, -fw.x * i.p.x * w);
                float t = i.p.y; float lean = (aRnd.w - 0.5) * 0.5;
                p.xz += fw * (lean * t * t * h);
                float2 wd = qyWind(aOff) * (0.35 + 0.65 * aRnd.x);
                p.xz += wd * t * t * h * 0.42; p.y -= length(wd) * t * t * h * 0.1;
                o.bend = length(wd);
                w3 = aOff + p;
            #elif defined(_KIND_FLOWER)
                float cf = smoothstep(_CamFade.y, _CamFade.x, distance(aOff, qyW(GetCameraPositionWS())));
                float h = lerp(0.45, 0.8, aRnd.x) * _GrassH * cf; float s = lerp(0.16, 0.26, aRnd.y) * cf;
                float3 p = float3(i.p.x * s, i.p.y * h, i.p.z * s);
                float2 wd = qyWind(aOff) * 0.55; float t = i.p.y; p.xz += wd * t * t * h * 0.6;
                w3 = aOff + p;
            #else
                float sp = lerp(0.5, 1.1, aRnd.x); float life = frac(aRnd.w + _QYTime * sp / _PetalBox.y);
                float3 p0 = (aOff - 0.5) * _PetalBox.xyz; float2 dir = normalize(_QYWind.xy);
                float3 c = float3(p0.x, _PetalBox.y * (0.5 - life), p0.z);
                c.xz += dir * life * _PetalBox.y * 0.9 * _QYWind.z;
                c.x += sin(_QYTime * (0.9 + aRnd.y) + aRnd.z * 20.0) * 0.6; c.z += cos(_QYTime * (0.7 + aRnd.z) + aRnd.y * 20.0) * 0.6;
                float2 bx = _PetalBox.xz; c.xz = (c.xz + bx * 0.5) - bx * floor((c.xz + bx * 0.5) / bx) - bx * 0.5;      // GLSL mod
                c += _PetalCenter.xyz;
                float3x3 R = rotAx(normalize(float3(aRnd.y - 0.5, 0.3, aRnd.z - 0.5)), _QYTime * (1.5 + aRnd.x * 2.5) + aRnd.w * 30.0);
                float3 lp = mul(float3(i.p.x * 0.11, 0.0, (i.p.y - 0.5) * 0.16 + (i.p.x * i.p.x) * 0.06), R);
                o.bend = abs(mul(float3(0.0, 1.0, 0.0), R).y);      // vFace
                w3 = c + lp;
            #endif
                o.w = w3; o.cs = TransformWorldToHClip(qyW(w3)); return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 vW = i.w; float3 camW = qyW(GetCameraPositionWS()); float3 sunW = qyWebSun();
                float3 c;
            #if defined(_KIND_GRASS)
                float t = i.uv.y;
                float3 root = float3(0.06, 0.15, 0.04), tip = lerp(float3(0.22, 0.42, 0.1), float3(0.4, 0.5, 0.15), i.r.y * i.r.y);
                float3 alb = lerp(root, tip, t) * (0.8 + 0.4 * qyNoise(vW * 0.06 + 20.0)) * _GrassTint.rgb;
                alb = lerp(alb, float3(0.55, 0.5, 0.26), step(0.9, i.r.w) * 0.6);
                float3 n = normalize(float3(0.0, 1.0, 0.0) + float3(sunW.x, 0.0, sunW.z) * 0.25);
                float sh = qyCloudShadow(vW);
                c = qyLight(n, alb, sh);
                c += sh * alb * _QYSunCol.rgb * pow(saturate(dot(normalize(vW - camW), sunW)), 3.0) * t * 0.9;
                c += sh * _QYSunCol.rgb * 0.05 * i.bend * t * t;
                c *= lerp(0.5, 1.0, t);
            #elif defined(_KIND_FLOWER)
                if (i.uv.y < 0.69) c = qyLight(float3(0, 1, 0), float3(0.16, 0.32, 0.1), 1.0);
                else
                {
                    float2 q = (float2(i.uv.x, (i.uv.y - 0.7) / 0.3) - 0.5) * 2.0; float r = length(q), a = atan2(q.y, q.x);
                    float petal = 0.55 + 0.42 * cos(a * 5.0 + i.r.z * 6.0); if (r > petal) discard;
                    float3 pc = i.r.w < 0.4 ? float3(0.98, 0.94, 0.86) : (i.r.w < 0.72 ? float3(0.96, 0.62, 0.74) : float3(0.62, 0.6, 0.95));
                    pc = lerp(float3(1.0, 0.82, 0.25), pc, smoothstep(0.1, 0.3, r));
                    c = qyLight(float3(0, 1, 0), pc, 1.0) * 1.05;
                }
            #else
                float2 q = i.uv - float2(0.5, 0.5); float sh = length(float2(q.x * 1.25, q.y * 0.95 + abs(q.x) * 0.5)); if (sh > 0.48) discard;
                float3 alb = lerp(_PetalTint.rgb, float3(1.0, 0.9, 0.93), i.uv.y * 0.55 + i.r.y * 0.15) * 0.8;
                c = alb * (lerp(_QYAmbGnd.rgb, _QYAmbSky.rgb, 0.8) + _QYSunCol.rgb * (0.35 + 0.65 * i.bend));
            #endif
                return half4(qyApplyFog(c, qyW(vW)), 1);
            }
            ENDHLSL
        }
    }
}
