Shader "Qingyun/NatFx"
{
    // Tools/WebLab/fx.js 的实例化效果(fxMat = 标准材质 + 自定义顶点函数)逐行移植。每种效果一个关键字 = 一个独立的着色器变体(网页上要靠 customProgramCacheKey 区分的那个坑):
    //   _FX_CANOPY  树冠的叶(makeCanopy): 叶随风抖、阵风翻出叶背、枝梢随风摆; 里层压暗; 投影
    //   _FX_GRASS   草 / 芦苇(makeGrass): 顶点里按风场伏倒
    //   _FX_FALL    飘落的叶(makeLeafFall): 跟着镜头的盒子, 整个动画在顶点着色器(CPU 零参与), 读烘焙图(树冠高 / 地面高)
    //   _FX_LEAVES  CPU 模拟的落叶(Leaves): 位置 + 四元数由 C# 每帧写进缓冲; 投影
    // 实例数据: StructuredBuffer<float4> _Inst, 每实例 K 个 float4(见各段); 由 Graphics.RenderMeshIndirect 绘制(NatureKit.Inst)。全部在 web 空间里算, 最后 qyW 换到 Unity。
    // 风读 qyWindN(QYNature.hlsl, 与 C# NatureKit.Wind 逐项相同)。光照 qyNatLit(与 QYSurf 同一套)。
    Properties
    {
        _LeafA ("Leaf A", Vector) = (0.72, 0.48, 0.05, 0)
        _LeafB ("Leaf B", Vector) = (0.62, 0.56, 0.1, 0)
        _LeafC ("Leaf C", Vector) = (0.34, 0.4, 0.08, 0)
        _Grass ("Grass h min/max, w min/max", Vector) = (0.22, 0.6, 0.03, 0.06)
        _Stiff ("Stiffness", Float) = 1
        _LBox ("Leaf box (width, max drop, size)", Vector) = (40, 12, 0.15, 0)
        _Rough ("Roughness", Float) = 0.6
    }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "QYAtmo.hlsl"
    #include "QYNature.hlsl"
    float4 _LeafA, _LeafB, _LeafC, _Grass, _LBox; float _Stiff, _Rough;
    StructuredBuffer<float4> _Inst;
    struct A { float3 pos : POSITION; float2 uv : TEXCOORD0; uint id : SV_InstanceID; };
    struct V { float4 cs : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float3 col : TEXCOORD2; float4 x : TEXCOORD3; };      // x = (uvL.y / uvG.y, ao, bend, rnd.w)
    float2 qyMod2(float2 x, float y) { return x - y * floor(x / y); }

    // 顶点函数: 写出 web 空间的 P 与法线 Nn(JS fxVert)
    void fxVert(A i, out float3 P, out float3 Nn, out float3 col, out float4 x)
    {
        float tm = _QYTime; float3 position = i.pos; float2 uv = i.uv; float3 cam = qyW(GetCameraPositionWS());
        P = 0; Nn = float3(0, 1, 0); col = 0; x = 0;
        #if defined(_FX_CANOPY)
        float4 aBase = _Inst[i.id * 4], aTip = _Inst[i.id * 4 + 1], aNrm = _Inst[i.id * 4 + 2], aCtr = _Inst[i.id * 4 + 3];
        float3 wv = qyWindN(aBase.xyz); float ws = length(wv.xy), ph = aTip.w * 40.0, fl = 0.03 + 0.05 * ws;
        float a1 = fl * sin(tm * (7.0 + 5.0 * aTip.w) + ph), a2 = fl * 0.7 * sin(tm * (11.0 + 3.0 * aTip.w) + ph * 1.7);
        float3 T = normalize(aTip.xyz), Nl = normalize(aNrm.xyz), B = normalize(cross(Nl, T));
        Nl = normalize(Nl + B * a1 * 2.0); T = normalize(T + float3(wv.x, 0.0, wv.y) * 0.035 + Nl * a2); B = normalize(cross(Nl, T));
        float3 lp = position; float sway = 0.012 * aNrm.w * (1.0 + 0.5 * sin(tm * 1.3 + aBase.x * 0.3 + aBase.z * 0.2));
        P = aBase.xyz + (B * lp.x + T * lp.z + Nl * (lp.x * lp.x * 0.35 - lp.z * lp.z * 0.08)) * aBase.w + float3(wv.x, 0.0, wv.y) * sway;
        Nn = normalize(lerp(Nl, normalize(aBase.xyz - aCtr.xyz), 0.6)); x = float4(uv.y, aCtr.w, 0, 0);
        float r = frac(aTip.w * 7.31); col = lerp(lerp(_LeafA.rgb, _LeafB.rgb, r * r), _LeafC.rgb, step(0.86, frac(aTip.w * 3.17))) * (0.55 + 0.45 * aCtr.w) * (1.0 + 0.22 * wv.z);
        #elif defined(_FX_GRASS)
        float4 aOff = _Inst[i.id * 2], aRnd = _Inst[i.id * 2 + 1];
        float dist = length(aOff.xyz - cam), fd = lerp(26.0, 72.0, frac(aRnd.y * 13.7));      // 远处逐根淡出(每根的淡出距离不同, 不出一道线)
        float h = lerp(_Grass.x, _Grass.y, aRnd.x * aRnd.x) * (0.5 + 0.85 * qyNoise(aOff.xyz * 0.13)) * (0.75 + 0.5 * frac(aRnd.w * 5.7)) * (1.0 - smoothstep(fd * 0.7, fd, dist));
        float w = lerp(_Grass.z, _Grass.w, aRnd.y) * (1.0 + 0.012 * dist);      // 远处略加宽: 一两个像素宽的叶片会闪
        float ang = aRnd.z * 6.2831, t = position.y; float2 fw = float2(cos(ang), sin(ang));
        float lean = (frac(aRnd.z * 7.31) - 0.3) * 0.9, la = frac(aRnd.w * 3.71) * 6.2831; float2 ld = float2(cos(la), sin(la));      // 天生的倾角: 多数微斜, 少数伏倒
        float3 p = float3(fw.y * position.x * w, t * h * (1.0 - 0.3 * lean * lean), -fw.x * position.x * w); p.xz += fw * ((aRnd.w - 0.5) * 0.9 * t * t * h) + ld * (lean * 0.6 * t * h);      // 天生的弯
        float3 wv = qyWindN(aOff.xyz); float2 wd = wv.xy * (0.05 + 0.05 * aRnd.x) / _Stiff; float bl = min(length(wd), 0.85); wd = normalize(wd + 1e-5) * bl;
        wd += float2(sin(tm * (3.0 + 2.0 * aRnd.y) + aRnd.w * 30.0), cos(tm * 2.3 + aRnd.z * 30.0)) * 0.03 * (0.4 + wv.z * 2.0);      // 叶尖的细抖
        p.xz += wd * t * t * h; p.y -= bl * bl * t * t * h * 0.45;      // 被风压弯: 越靠叶尖位移越大, 同时伏低
        P = aOff.xyz + p; Nn = normalize(float3(wd.x * 0.6, 1.0, wd.y * 0.6)); x = float4(uv.y, aRnd.y, wv.z, max(step(0.9, aRnd.w), 0.85 * smoothstep(0.52, 0.72, qyNoise(aOff.xyz * 0.045 + 7.0))));      // w = 枯黄程度(零星几根 + 成片发黄)
        #elif defined(_FX_FALL)
        float4 aRnd = _Inst[i.id];
        float vt = 1.0 + 0.7 * aRnd.x, Hc = _LBox.y, Tc = Hc / vt * 1.3 + 2.5, cy = aRnd.w + tm / Tc, tau = frac(cy) * Tc, cyc = floor(cy);
        float2 hm = aRnd.yz * _LBox.x + frac(cyc * float2(0.618, 0.381)) * _LBox.x; hm = qyMod2(hm - cam.xz + _LBox.x * 0.5, _LBox.x) - _LBox.x * 0.5 + cam.xz;      // 出发点: 在跟着镜头的盒子里绕回, 世界里不动
        float g0 = fxGround(hm), can = fxMapA(hm).a - g0, top = g0 + min(can, Hc) * (0.45 + 0.5 * frac(aRnd.w * 5.3));
        float band = qyWindT(float3(hm.x, 0.0, hm.y), tm - tau).z, show = step(3.0, can) * step(frac(aRnd.w * 13.7), 0.14 + 0.86 * band);      // 只从树冠下出发; 脱落时刻有阵风才多
        float ang = aRnd.y * 6.2831 + tau * (aRnd.z - 0.5) * 1.2, om = 2.2 + 2.4 * aRnd.z, Am = 0.35 + 0.4 * aRnd.x;
        // 先按未落地算一遍位置, 查那里的地面高, 得到落地时刻; 落地后时间停在那一刻
        float2 mean = _QYWindN.xy * _QYWindN.z * 0.55; float tl = (top - fxGround(hm + mean * ((top - g0) / vt))) / vt, te = min(tau, tl), land = step(tl, tau), sw = sin(te * om + aRnd.w * 40.0);
        float2 dg = float2(cos(ang), sin(ang)); float3 c = float3(hm.x, top - vt * te + 0.14 * sw * sw, hm.y); c.xz += mean * te + dg * Am * sw;
        float3 wv = qyWindN(c) * (1.0 - land); float gs = wv.z * smoothstep(0.0, 1.5, c.y - g0), sa = tm * 3.3 + aRnd.w * 40.0;
        c.xz += wv.xy * gs * 0.22 + float2(cos(sa), sin(sa)) * 0.65 * gs; c.y += gs * (1.0 + 1.4 * aRnd.x);      // 阵风: 顺风一送, 卷成上升的螺旋
        float gy = fxGround(c.xz); c.y = lerp(c.y, gy + 0.015 + 0.02 * aRnd.x, land); c.y = max(c.y, gy + 0.015);
        float tum = max(step(aRnd.z, 0.3), smoothstep(0.25, 0.7, wv.z)) * (1.0 - land), th = 0.95 * sw + 0.2 * sin(tau * 13.0 + aRnd.x * 9.0), fa = tau * (5.0 + 3.0 * aRnd.x);
        float3 Ng = float3(dg.x * sin(th), cos(th), dg.y * sin(th)), Tg = float3(-dg.y, 0.0, dg.x);      // 滑翔: 叶面朝摆动方向倾侧
        float3 wd3 = normalize(float3(_QYWindN.x, 0.0, _QYWindN.y) + float3(dg.x, 0.0, dg.y) * 0.4), Tt = wd3 * cos(fa) + float3(0.0, 1.0, 0.0) * sin(fa), Nt = float3(0.0, 1.0, 0.0) * cos(fa) - wd3 * sin(fa);      // 翻滚
        float3 Nl = normalize(lerp(lerp(Ng, Nt, tum), float3(0.0, 1.0, 0.0), land)), T = normalize(lerp(lerp(Tg, Tt, tum), float3(cos(ang), 0.0, sin(ang)), land)); T = normalize(T - Nl * dot(T, Nl)); float3 B = cross(Nl, T);
        float dc = length(c - cam), sc = _LBox.z * (0.8 + 0.4 * aRnd.x) * show * smoothstep(0.0, 0.6, tau) * (1.0 - smoothstep(0.35, 1.0, (tau - tl) / max(Tc - tl, 0.1)) * land) * smoothstep(0.7, 2.6, dc);      // 新叶渐显 / 落地后躺着淡出 / 贴脸的不画
        sc *= 1.0 - 0.75 * smoothstep(cam.y + 2.0, cam.y + 7.0, c.y) * step(0.4, frac(aRnd.w * 29.0));      // 眼睛高度以上变稀
        float3 lp = float3(position.x, position.x * position.x * 0.3, position.z - 0.8) * sc; P = c + B * lp.x + T * lp.z + Nl * lp.y; Nn = Nl;
        float3 Hv = normalize(qyWebSun() + normalize(cam - c)); x = float4(uv.y, 1.0 + 9.0 * pow(abs(dot(Nl, Hv)), 60.0) * (1.0 - land), 0, 0);      // 叶面转向太阳的一瞬闪光
        float rr = frac(aRnd.w * 7.31); col = lerp(lerp(_LeafA.rgb, _LeafB.rgb, rr * rr), _LeafC.rgb, step(0.8, frac(aRnd.w * 3.17)));
        #else
        float4 aPos = _Inst[i.id * 3], aQuat = _Inst[i.id * 3 + 1]; float aVar = _Inst[i.id * 3 + 2].x;
        float3 lp = float3(position.x, position.x * position.x * 0.3 + (position.z - 0.8) * (position.z - 0.8) * 0.12, position.z - 0.8) * aPos.w;      // 叶片微卷, 绕叶心转
        P = aPos.xyz + fxQrot(aQuat, lp); Nn = fxQrot(aQuat, float3(0.0, 1.0, 0.0)); x = float4(uv.y, 1.0, 0, 0);
        float r = frac(aVar * 7.31); col = lerp(lerp(_LeafA.rgb, _LeafB.rgb, r * r), _LeafC.rgb, step(0.7, frac(aVar * 3.17)));
        #endif
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma multi_compile_local _FX_CANOPY _FX_GRASS _FX_FALL _FX_LEAVES
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            V vert(A i)
            {
                V o; float3 P, Nn, col; float4 x; fxVert(i, P, Nn, col, x);
                o.p = P; o.n = Nn; o.col = col; o.x = x; o.cs = TransformWorldToHClip(qyW(P)); return o;
            }
            half4 frag(V i, bool ff : SV_IsFrontFace) : SV_Target
            {
                float3 cam = qyW(GetCameraPositionWS()); float3 n = normalize(i.n);
                float3 wpU = qyW(i.p); float sh = MainLightRealtimeShadow(TransformWorldToShadowCoord(wpU));
                float3 alb, emit; float lookSun;
                #if defined(_FX_GRASS)
                {      // 草: 根部压暗 / 少量枯黄 / 阵风扫过时翻出的亮带; 逆光透亮
                    float t = i.x.x; float3 c = lerp(_LeafA.rgb, lerp(_LeafB.rgb, _LeafB.rgb * float3(1.5, 1.25, 1.1), i.x.y * i.x.y), t) * (0.8 + 0.4 * qyNoise(i.p * 0.06 + 20.0));
                    c = lerp(c, float3(0.3, 0.27, 0.12), i.x.w * 0.6); c *= lerp(0.5, 1.0, t); c += float3(0.07, 0.08, 0.03) * i.x.z * t * t;
                    alb = c; lookSun = max(dot(normalize(i.p - cam), qyWebSun()), 0.0); emit = c * _QYSunCol.rgb * 0.25 * pow(lookSun, 3.0) * t;      // 草不翻法线(noFlip)
                }
                #else
                {      // 叶(LEAF_FRAG): 叶柄端略暗; 逆光透亮
                    float lv = 0.72 + 0.28 * smoothstep(0.0, 1.2, i.x.x); alb = i.col * lv;
                    lookSun = max(dot(normalize(i.p - cam), qyWebSun()), 0.0); emit = i.col * _QYSunCol.rgb * (0.04 + 0.26 * pow(lookSun, 2.0)) * i.x.y;
                    #if !defined(_FX_CANOPY)
                    if (!ff) n = -n;      // 落叶两面受光(树冠 noFlip: 法线已朝树冠外)
                    #endif
                }
                #endif
                return half4(qyNatLit(alb, _Rough, n, i.p, wpU, emit, sh), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma multi_compile_local _FX_CANOPY _FX_GRASS _FX_FALL _FX_LEAVES
            #pragma vertex sv
            #pragma fragment sf
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 sv(A i) : SV_POSITION
            {
                float3 P, Nn, col; float4 x; fxVert(i, P, Nn, col, x);
                float3 wp = qyW(P); float4 cs = TransformWorldToHClip(ApplyShadowBias(wp, qyW(Nn), _LightDirection));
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
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma multi_compile_local _FX_CANOPY _FX_GRASS _FX_FALL _FX_LEAVES
            #pragma vertex dv
            #pragma fragment df
            float4 dv(A i) : SV_POSITION { float3 P, Nn, col; float4 x; fxVert(i, P, Nn, col, x); return TransformWorldToHClip(qyW(P)); }
            half4 df() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
