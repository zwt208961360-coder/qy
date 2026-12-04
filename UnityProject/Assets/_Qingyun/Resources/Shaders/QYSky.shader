Shader "Qingyun/NightSky"
{
    Properties { _Top ("Top", Color) = (0.02,0.05,0.12,1) _Mid ("Mid", Color) = (0.08,0.22,0.3,1) _Hor ("Horizon", Color) = (0.35,0.55,0.6,1) _Stars ("Stars", Float) = 1 }
    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "QYAtmo.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _Top; half4 _Mid; half4 _Hor; half _Stars; CBUFFER_END
            struct A { float4 p : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            V vert(A i) { V o; o.cs = TransformObjectToHClip(i.p.xyz); o.d = i.p.xyz; return o; }
            float h21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.d); float y = d.y;
                half3 c = lerp(_Hor.rgb, _Mid.rgb, smoothstep(-0.05, 0.25, y)); c = lerp(c, _Top.rgb, smoothstep(0.2, 0.9, y));
                if (y < 0) c = lerp(_Hor.rgb, _Mid.rgb * 0.4, saturate(-y * 3));
                float2 uv = d.xz / (abs(y) + 0.45) * 70.0;      // 平面投影: 星点为圆点, 不再被拉成斜线
                float2 g = floor(uv), f = frac(uv); float r = h21(g);
                float s = step(0.993, r) * smoothstep(0.32, 0.0, length(f - 0.5)) * _Stars * smoothstep(0.1, 0.4, y);
                c += s * (0.6 + 0.4 * h21(g + 7));
                if (_QYAtmo.x > 0.5)
                {   // 氛围路径: 月晕散射 + 流云(月光描边) + 地平线化进雾色(与地面高度雾同色, 远景不再有硬边)
                    float md = saturate(dot(d, _QYMoonDir.xyz));
                    c += _QYFogScat.rgb * (pow(md, 6.0) * 0.22 + pow(md, 60.0) * 0.6);
                    if (_QYCloud.x > 0.001 && y > 0.0)
                    {
                        float2 cuv = d.xz / (y + 0.18) * _QYCloud.z; float tt = _Time.y * _QYCloud.y;
                        float n1 = qyFbm(float3(cuv + float2(tt, tt * 0.35), tt * 0.2));
                        float n2 = qyFbm(float3(cuv * 2.7 - float2(tt * 0.6, 0.0), 4.0 + tt * 0.3));
                        float dens = smoothstep(1.0 - _QYCloud.x, 1.0 - _QYCloud.x + 0.32, n1 * 0.75 + n2 * 0.25 + 0.12);
                        float edge = dens * (1.0 - dens) * 4.0;      // 云边最亮
                        half3 cc = _QYCloudCol.rgb + _QYFogScat.rgb * (_QYCloudCol.a * (0.25 + edge) * (0.25 + pow(md, 3.0) * 1.6));
                        c = lerp(c, cc, dens * smoothstep(0.0, 0.16, y) * 0.92);
                    }
                    c = lerp(c, qyFogColor(d), exp(-max(y, 0.0) * _QYCloud.w) * _QYFogH.w);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
