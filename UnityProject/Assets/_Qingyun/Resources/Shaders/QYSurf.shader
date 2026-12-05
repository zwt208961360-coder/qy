Shader "Qingyun/Surf"
{
    // Tools/WebLab/shanmen.js 的 qySurf(程序化表面) + 光照的移植。花纹只依赖 web 空间世界坐标(Unity z 取反, 见 QYAtmo.hlsl qyW) / 米制 uv。
    // _Kind: 0 素面石 1 广场环形铺地 2 条石砌体(按法线选面) 3 筒瓦(uv 米制) 4 油饰木 5 山岩(平处长草) 6 青铜 7 松针 8 条石砌体(uv 米制)
    //        9 贴图(匾额)  10 自发光(灯窗, JS 的 glow = MeshBasicMaterial)  11 青绿彩画枋(沿世界 x 分段 + 金线 + 菱花)
    //        12 木地板  13 槅扇窗(uv 米制, 窗纸透光 _Emit)  14 青绿彩画枋(沿 x 或 z)  15 筒瓦(远处淡出, 釉面风化)  16 抹灰墙  17 城砖墙  18 墁地 —— 12 起是观星楼加的(kit.js 同号)
    // 部件显隐: _Parts = 1 的材质, 网格 uv1 = (部件序号, 是否残骸), 按全局已毁部件表 _QYPartTex 把不该出现的顶点塌缩掉(BuildKit.PartTable; Docs/BUILD_KIT.md)。
    // 光照: 主光(_QYSunCol, 方向 _QYMoonDir, URP 主光阴影) + 天/地半球环境光(_QYAmbSky/_QYAmbGnd) + 天空反射近似 + GGX 高光 + 高度 S.h 的屏幕导数凹凸 + QYAtmo 高度雾。
    Properties
    {
        _Kind ("Kind", Float) = 0
        _Base ("Base (linear)", Vector) = (0.5, 0.5, 0.5, 1)
        _Blk ("Block size", Vector) = (1.2, 0.4, 0, 0)
        _Bump ("Bump", Float) = 1.5
        _Cull ("Cull", Float) = 2
        _MainTex ("Texture (kind 9)", 2D) = "white" {}
        _Rough ("Roughness (kind 9)", Float) = 0.45
        _Metal ("Metalness (kind 9)", Float) = 0.2
        _Emit ("Emit (kind 13)", Float) = 0
        _Parts ("Parts (uv1 = part index, ruin)", Float) = 0
        _Pebble ("Wet: riverbed pebbles", Float) = 0
        _Moss ("Wet: moss above waterline", Float) = 1
        _Puddle ("Wet: puddles", Float) = 0
        _Litter ("Wet: leaf litter", Float) = 0
        _LitA ("Litter colour A", Vector) = (0.62, 0.4, 0.06, 0)
        _LitB ("Litter colour B", Vector) = (0.5, 0.1, 0.03, 0)
    }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "QYAtmo.hlsl"
    #include "QYNature.hlsl"
    CBUFFER_START(UnityPerMaterial)
    float _Kind; float4 _Base; float4 _Blk; float _Bump; float _Cull; float4 _MainTex_ST; float _Rough; float _Metal; float _Emit; float _Parts;
    float _Pebble; float _Moss; float _Puddle; float _Litter; float4 _LitA; float4 _LitB;
    CBUFFER_END
    TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
    TEXTURE2D(_QYPartTex);      // 已毁部件表(全局, BuildKit.PartTable)

    float qyMod(float x, float y) { return x - y * floor(x / y); }      // GLSL mod(负数也取正余数)
    struct A { float4 pos : POSITION; float3 nrm : NORMAL; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; };
    struct V { float4 cs : SV_POSITION; float3 wp : TEXCOORD0; float3 p : TEXCOORD1; float3 n : TEXCOORD2; float2 uv : TEXCOORD3; };

    float qyH2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
    float qyJoint(float d, float w) { return smoothstep(w * 0.5, w * 0.5 + 0.012, d); }
    // ---- 建筑的接触暗影与灯(JS setAO / setLamps; C#: BuildKit.SetAO / SetLamps 设全局数组; 个数为 0 = 没有, 画面不变) ----
    float _QYAoN, _QYLampN, _QYLampOutN; float4 _QYAoA[8], _QYAoB[8], _QYAoC[8], _QYLamp[16], _QYLampOut[16], _QYLampBox, _QYLampY, _QYLampCol;
    float qySdRect(float2 p, float2 c, float2 h) { float2 d = abs(p - c) - h; return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0); }      // 到矩形边线的带符号距离(里面为负)
    float qyAO(float3 p, float3 n)
    {
        float ao = 1.0;
        for (int i = 0; i < 8; i++)
        {
            if (i >= (int)(_QYAoN + 0.5)) break;
            float4 A = _QYAoA[i], B = _QYAoB[i], C = _QYAoC[i]; float d = qySdRect(p.xz, A.xy, A.zw);
            if (B.z < 0.5) ao *= 1.0 - B.w * smoothstep(C.y, 0.0, B.y - p.y) * step(p.y, B.y + 0.3) * smoothstep(C.x, C.x * 0.25, d) * smoothstep(-0.6, -0.1, d) * (1.0 - smoothstep(0.2, 0.6, n.y));
            else if (B.z < 1.5) ao *= 1.0 - B.w * smoothstep(C.x, 0.0, abs(d)) * smoothstep(C.y, 0.0, p.y - B.x) * step(B.x - 0.3, p.y);
            else { float inside = smoothstep(0.3, -0.3, d) * step(B.x - 0.2, p.y) * step(p.y, B.y), yr = qyMod(p.y - B.x, C.x); ao *= 1.0 - inside * (B.w + C.z * smoothstep(C.x - C.y, C.x, yr)); }
        }
        return ao;
    }
    float qyLampAtt(float3 L, float3 n, float r) { float d2 = dot(L, L), a = max(0.0, 1.0 - d2 / (r * r)); return a * a / (1.0 + d2 * 0.12) * (0.35 + 0.65 * max(dot(n, L * rsqrt(d2 + 1e-4)), 0.0)); }
    float3 qyLamps(float3 p, float3 n)
    {
        float sum = 0.0, dbox = qySdRect(p.xz, _QYLampBox.xy, _QYLampBox.zw); int i;
        if (dbox < 0.0)
        {
            float fl = floor((p.y - _QYLampY.x + 0.3) / max(_QYLampY.y, 0.01));
            if (fl >= 0.0 && fl < _QYLampY.z) for (i = 0; i < 16; i++) { if (i >= (int)(_QYLampN + 0.5)) break; sum += qyLampAtt(float3(_QYLamp[i].x, _QYLampY.x + fl * _QYLampY.y + _QYLamp[i].z, _QYLamp[i].y) - p, n, _QYLamp[i].w); }
        }
        else for (i = 0; i < 16; i++) { if (i >= (int)(_QYLampOutN + 0.5)) break; sum += qyLampAtt(_QYLampOut[i].xyz - p, n, _QYLampOut[i].w); }
        return _QYLampCol.rgb * (sum * _QYLampY.w);
    }
    struct QS { float3 alb; float rough; float metal; float h; float3 emit; };
    // 自然地表 19~24 与近水 / 积叶: 只编进 QY_NAT / QY_WET 变体(BuildKit.SurfMat 按种类开关键字; NatureKit.Wet 开 QY_WET)
    #if defined(QY_NAT)
    #include "QYSurfNat.hlsl"
    #endif
    #if defined(QY_WET)
    #include "QYSurfWet.hlsl"
    #endif
    // 部件显隐: 已毁部件的几何、未毁部件的残骸 → 顶点塌缩成同一点(三角形面积为零: 不出片元, 也不投影)
    bool qyPartHidden(float2 uv1)
    {
        if (_Parts < 0.5) return false;
        float dead = LOAD_TEXTURE2D_LOD(_QYPartTex, uint2((uint)(uv1.x + 0.5), 0), 0).r;
        return (dead > 0.5) != (uv1.y > 0.5);
    }
    // 大气透视 qyAerial 移到 QYNature.hlsl(水面 / 草 / 落叶共用)

    // ---- JS qySurf(base, p, uv, n) 逐行 ----
    QS qySurf(int kind, float3 base, float3 p, float2 uv, float3 n, float3 cam, float lw)
    {
        QS s; s.alb = base; s.rough = 0.8; s.metal = 0.0; s.h = 0.0; s.emit = float3(0.0, 0.0, 0.0);
        float mott = qyFbm(p * 1.7), fine = qyNoise(p * 23.0), big = qyFbm(p * 0.13 + 3.1);
        float3 an = abs(n);
        if (kind == 1)
        {
            float r = length(p.xz), ang = atan2(p.z, p.x), ax = abs(p.x), id, dj;
            if (ax < 2.4 && r > 1.3)
            {      // 中轴御路: 两侧牙子石 + 三路大条石错缝
                if (ax > 2.05) { float v = p.z / 1.8; id = floor(v) + 91.0 * sign(p.x); dj = min(min(frac(v), 1.0 - frac(v)) * 1.8, min(ax - 2.05, 2.4 - ax)); }
                else
                {
                    float cx = (p.x + 2.05) / 1.3667, col = floor(cx), v = p.z / 2.4 + col * 0.5; id = floor(v) * 7.0 + col + 300.0;
                    dj = min(min(frac(cx), 1.0 - frac(cx)) * 1.3667, min(frac(v), 1.0 - frac(v)) * 2.4);
                }
                dj = min(dj, r - 1.3);
            }
            else if (r < 1.3) { id = 0.0; dj = 1.3 - r; }      // 天心石
            else
            {
                float ri = floor((r - 1.3) / 1.2), n9 = 9.0 * (ri + 1.0), t = ang / 6.2831853 * n9 + ri * 0.5; id = ri * 131.0 + floor(t) + 900.0;
                float f = frac((r - 1.3) / 1.2); dj = min(min(f, 1.0 - f) * 1.2, min(frac(t), 1.0 - frac(t)) * (6.2831853 * r / n9)); dj = min(dj, abs(ax - 2.4) + step(r, 1.3) * 9.0);
            }
            float lod = smoothstep(22.0, 85.0, length(p - cam));
            float hs = qyH2(float2(id, id * 0.37 + 1.7)), jm = lerp(qyJoint(dj, 0.014), 0.94, lod);
            float3 slab = base * (0.84 + 0.3 * hs) * (0.88 + 0.24 * mott);
            slab = lerp(slab, slab * float3(1.07, 1.0, 0.9), step(0.6, qyH2(float2(id * 1.3, 7.0))));      // 个别石料偏暖
            float damp = smoothstep(0.52, 0.8, big); slab *= 1.0 - 0.2 * damp;      // 潮斑
            float moss = (1.0 - jm) * smoothstep(0.35, 0.7, qyNoise(p * 0.9 + 11.0)) * smoothstep(10.0, 36.0, r);
            s.alb = lerp(lerp(base * 0.26, float3(0.15, 0.21, 0.07), moss), slab, jm);
            float tread = 1.0 - smoothstep(0.8, 2.4, ax);      // 御路中间被脚步磨光
            s.rough = lerp(0.96, lerp(0.66, 0.88, hs) - 0.16 * damp - 0.14 * tread, jm);
            s.h = jm * 0.012 + (hs - 0.5) * 0.004 * jm + fine * 0.0012 + mott * 0.002;
        }
        else if (kind == 2 || kind == 8)
        {
            float2 q = kind == 8 ? uv : (an.y > 0.6 ? p.xz : (an.x > an.z ? float2(p.z, p.y) : float2(p.x, p.y)));
            bool tread = _Blk.y > 50.0;      // 踏步: 每级一排条石, 只有横向接缝, 逐级错缝
            float row = tread ? floor(p.y / 0.15 + 0.01) : floor(q.y / _Blk.y), u = q.x / _Blk.x + qyMod(row, 2.0) * 0.5, id = row * 17.0 + floor(u);
            float fv = frac(q.y / _Blk.y), dj = min(frac(u), 1.0 - frac(u)) * _Blk.x; if (!tread) dj = min(dj, min(fv, 1.0 - fv) * _Blk.y);
            float lod = smoothstep(22.0, 85.0, length(p - cam));
            float hs = qyH2(float2(id, id * 0.61 + 3.3)), jm = lerp(qyJoint(dj, 0.012), 0.94, lod);
            float3 blk = base * (0.84 + 0.3 * hs) * (0.88 + 0.24 * mott) * (1.0 - 0.18 * smoothstep(0.52, 0.8, big));
            float streak = an.y < 0.6 ? smoothstep(0.5, 0.82, qyNoise(float3(q.x * 2.6, q.y * 0.22, 7.0))) : 0.0;      // 立面雨水挂痕
            blk *= 1.0 - 0.28 * streak;
            float moss = (1.0 - jm) * smoothstep(0.4, 0.7, qyNoise(p * 1.1 + 4.0));
            s.alb = lerp(lerp(base * 0.28, float3(0.15, 0.21, 0.07), moss), blk, jm);
            s.rough = lerp(0.96, 0.72 + 0.2 * hs, jm); s.h = jm * 0.014 + (hs - 0.5) * 0.006 * jm + fine * 0.0015 + mott * 0.003;
        }
        else if (kind == 3 || kind == 15)
        {      // 筒瓦; 15 = 远处(一垄瓦不足两三个像素)淡成平均色, 大片屋面不起摩尔纹
            float c = frac(uv.x / 0.26), cc = (c - 0.5) / 0.3, tube = sqrt(max(0.0, 1.0 - cc * cc)), lap = frac(uv.y / 0.34);
            if (kind == 15) { float far = smoothstep(0.07, 0.22, fwidth(uv.x)); tube = lerp(tube, 0.72, far); lap = lerp(lap, 0.5, smoothstep(0.09, 0.28, fwidth(uv.y))); }
            float tid = floor(uv.x / 0.26) * 13.0 + floor(uv.y / 0.34), hs = qyH2(float2(tid, tid * 0.71));
            if (kind == 15) hs = lerp(hs, 0.5, smoothstep(0.07, 0.22, fwidth(uv.x)));
            float valley = 1.0 - smoothstep(0.0, 0.5, tube);
            float3 glaze = base * (0.72 + 0.56 * hs);
            if (kind == 15)
            {      // 逐垄深浅 / 顺坡淌下的黑水痕 / 釉面剥蚀发乌
                float far2 = smoothstep(0.07, 0.22, fwidth(uv.x)), ridgeV = qyH2(float2(floor(uv.x / 0.26), 2.0)), stain = smoothstep(0.5, 0.85, qyNoise(float3(uv.x * 0.9, uv.y * 0.25, 5.0))), worn = smoothstep(0.58, 0.72, qyFbm(p * 0.5 + 3.0));
                glaze *= (0.86 + 0.28 * lerp(ridgeV, 0.5, far2)) * (1.0 - 0.3 * stain); glaze = lerp(glaze, glaze * 0.55 + float3(0.05, 0.045, 0.035), worn * 0.7);
            }
            s.alb = lerp(glaze, glaze * 0.42 + float3(0.03, 0.05, 0.02) * smoothstep(0.4, 0.7, mott), valley);
            s.rough = lerp(0.26 + 0.25 * hs, 0.92, valley); s.h = tube * 0.045 + (1.0 - lap) * 0.014 + fine * 0.001;
            if (kind == 15) s.rough = lerp(s.rough, 0.9, smoothstep(0.58, 0.72, qyFbm(p * 0.5 + 3.0)) * 0.7);
        }
        else if (kind == 4)
        {
            float grain = qyNoise(float3(p.x * 3.0, p.y * 40.0, p.z * 3.0)), weather = smoothstep(0.45, 0.8, qyFbm(p * 0.8 + 5.0));
            s.alb = base * (0.86 + 0.24 * grain); s.alb = lerp(s.alb, s.alb * 0.62 + float3(0.05, 0.04, 0.035), weather * 0.55);
            s.rough = 0.42 + 0.38 * weather; s.h = grain * 0.0015;
        }
        else if (kind == 11 || kind == 14)
        {      // 彩画: 沿枋身一段青一段绿, 段间金线, 段心一枚菱花。11 = 枋沿世界 x(山门牌楼); 14 = 枋可沿 x 或 z(按面的朝向取)
            float u = ((kind == 14 && an.x > an.z) ? p.z : p.x) / 2.4, f = frac(u), seg = floor(u), e = min(f, 1.0 - f) * 2.4;
            float3 alt = base.g > base.b ? float3(0.118, 0.2, 0.34) : float3(0.133, 0.283, 0.243);
            float3 col = qyMod(seg, 2.0) < 0.5 ? base : alt;
            float dia = abs(f - 0.5) * 2.4 / 0.34 + abs(frac(p.y * 1.1 + 0.25) - 0.5) / 0.2;
            col = lerp(col, col * 1.3, smoothstep(1.0, 0.86, dia) * 0.5);
            float gold = max(1.0 - smoothstep(0.035, 0.05, e), (1.0 - smoothstep(0.012, 0.02, abs(e - 0.11))) * 0.9); gold = max(gold, (1.0 - smoothstep(0.03, 0.06, abs(dia - 1.0))) * 0.7);
            float grain = qyNoise(float3(p.x * 3.0, p.y * 40.0, p.z * 3.0)), weather = smoothstep(0.45, 0.8, qyFbm(p * 0.8 + 5.0));
            col *= 0.86 + 0.24 * grain; col = lerp(col, col * 0.62 + float3(0.05, 0.04, 0.035), weather * 0.5);
            s.alb = lerp(col, float3(0.78, 0.58, 0.2), gold * (1.0 - weather * 0.5)); s.rough = lerp(0.45 + 0.35 * weather, 0.34, gold); s.metal = gold * 0.85; s.h = grain * 0.0015 + gold * 0.002;
        }
        else if (kind == 12)
        {      // 木地板: 长条木板(_Blk = 板长, 板宽)沿 x 铺, 各行随机错缝; 走得多的地方磨白
            float2 q = an.y > 0.6 ? p.xz : (an.x > an.z ? float2(p.z, p.y) : float2(p.x, p.y));
            float row = floor(q.y / _Blk.y), u = q.x / _Blk.x + qyH2(float2(row, 3.7)), id = row * 17.0 + floor(u);
            float fv = frac(q.y / _Blk.y), dj = min(min(frac(u), 1.0 - frac(u)) * _Blk.x, min(fv, 1.0 - fv) * _Blk.y);
            float lod = smoothstep(18.0, 70.0, length(p - cam));
            float hs = qyH2(float2(id, id * 0.61 + 3.3)), jm = lerp(qyJoint(dj, 0.008), 0.95, lod);
            float grain = qyNoise(float3(q.x * 2.2 + hs * 9.0, q.y * 46.0, hs * 5.0)), wear = smoothstep(0.4, 0.75, qyFbm(p * 0.35 + 2.0));
            float3 wood = base * (0.78 + 0.34 * hs) * (0.84 + 0.26 * grain); wood = lerp(wood, wood * 1.25 + float3(0.03, 0.025, 0.02), wear * 0.45);
            s.alb = lerp(base * 0.22, wood, jm); s.rough = lerp(0.95, 0.5 + 0.3 * wear + 0.1 * hs, jm); s.h = jm * 0.006 + grain * 0.0012 + (hs - 0.5) * 0.002 * jm;
        }
        else if (kind == 13)
        {      // 槅扇窗: uv 米制(x 沿窗宽, y 自窗底), _Blk = (一扇宽, 窗高)。边梃抹头 + 裙板 + 绦环板 + 方格棂心; 棂间窗纸透着屋里的灯(_Emit)
            float lw = _Blk.x, hh = _Blk.y, lx = qyMod(uv.x, lw), ex = min(lx, lw - lx), ey = min(uv.y, hh - uv.y);
            float skirt = hh * 0.24, band = hh * 0.31, aa = fwidth(uv.x) + fwidth(uv.y);
            float frame = 1.0 - smoothstep(0.075, 0.085 + aa, min(ex, ey));
            frame = max(frame, 1.0 - smoothstep(0.035, 0.045 + aa, abs(uv.y - skirt))); frame = max(frame, 1.0 - smoothstep(0.035, 0.045 + aa, abs(uv.y - band)));
            float2 gq = float2(lx - 0.08, uv.y - band) / 0.2; float2 gd = (0.5 - abs(frac(gq) - 0.5)) * 0.2;
            float aw = max(aa * 0.75, 0.002), bar = 1.0 - smoothstep(0.02 - aw, 0.02 + aw, min(gd.x, gd.y)); bar = lerp(bar, 0.36, smoothstep(0.04, 0.16, aa));
            float panel = step(uv.y, band), woodM = max(frame, lerp(bar, 1.0, panel));
            float fld = panel * smoothstep(0.16, 0.2, ex) * smoothstep(0.05, 0.09, min(abs(uv.y - skirt), min(uv.y, abs(uv.y - band))));      // 裙板 / 绦环板的起鼓板心
            float grain = qyNoise(float3(p.x * 3.0, p.y * 40.0, p.z * 3.0)), weather = smoothstep(0.45, 0.8, qyFbm(p * 0.8 + 5.0));
            float3 wood = base * (0.86 + 0.24 * grain) * (1.0 + 0.12 * fld); wood = lerp(wood, wood * 0.62 + float3(0.05, 0.04, 0.035), weather * 0.55);
            float leaf = floor(uv.x / lw), lamp = 0.55 + 0.45 * qyNoise(float3(p.x * 0.23 + leaf, p.y * 0.31, p.z * 0.23)), soot = qyNoise(float3(uv.x * 1.3, uv.y * 0.9, 4.0));
            float3 paper = float3(0.74, 0.66, 0.5) * (0.75 + 0.25 * soot);
            s.alb = lerp(paper, wood, woodM); s.rough = lerp(0.9, 0.42 + 0.38 * weather, woodM); s.h = woodM * 0.012 + fld * 0.006 + grain * 0.0012;
            s.emit = float3(1.0, 0.56, 0.24) * _Emit * lamp * (0.55 + 0.45 * soot) * (1.0 - woodM);
        }
        else if (kind == 16)
        {      // 抹灰墙(红墙): 大片深浅不匀 + 细砂粒 + 雨痕 + 局部褪色; _Blk = (层高, 墙裙高): 墙裙之上溅水泛白, 零星剥落露出灰泥底(层高 ≤ 2 = 不分层)
            float cloud = qyFbm(p * 0.45 + 7.0), streak = an.y < 0.6 ? smoothstep(0.62, 0.92, qyNoise(float3((p.x + p.z) * 1.7, p.y * 0.12, 3.0))) : 0.0;
            float yr = _Blk.x > 2.0 ? qyMod(p.y, _Blk.x) : p.y, splash = smoothstep(_Blk.y + 1.5, _Blk.y, yr) * step(an.y, 0.6);
            s.alb = base * (0.8 + 0.34 * cloud) * (0.93 + 0.14 * fine) * (1.0 - 0.2 * streak);
            s.alb = lerp(s.alb, s.alb * float3(1.06, 0.9, 0.86) + 0.025, smoothstep(0.55, 0.8, big) * 0.5);
            s.alb = lerp(s.alb, s.alb * 0.8 + float3(0.11, 0.095, 0.085), splash * (0.35 + 0.4 * mott));
            float peel = smoothstep(0.735, 0.76, qyFbm(p * 0.8 + 31.0) + 0.1 * splash) * step(an.y, 0.6);
            s.alb = lerp(s.alb, float3(0.3, 0.27, 0.245) * (0.8 + 0.3 * fine), peel * 0.85);
            s.rough = 0.84 + 0.12 * fine; s.h = mott * 0.002 + fine * 0.001 - peel * 0.005;
        }
        else if (kind == 17)
        {      // 城砖墙: 错缝 + 白灰缝; 逐块深浅(过火砖青黑, 后补的砖偏黄), 成片修补, 墙根返潮发黑, 淌下来的水痕; 远处按像素大小淡出砖缝
            float2 q = an.y > 0.6 ? p.xz : (an.x > an.z ? float2(p.z, p.y) : float2(p.x, p.y));
            float row = floor(q.y / _Blk.y), u = q.x / _Blk.x + qyMod(row, 2.0) * 0.5 + qyH2(float2(row, 1.3)) * 0.12, id = row * 17.0 + floor(u);
            float fv = frac(q.y / _Blk.y), dj = min(min(frac(u), 1.0 - frac(u)) * _Blk.x, min(fv, 1.0 - fv) * _Blk.y);
            float lod = smoothstep(0.02, 0.09, fwidth(q.x) + fwidth(q.y));
            float hs = qyH2(float2(id, id * 0.61 + 3.3)), hb = qyH2(float2(id * 1.7, 9.1)), jm = lerp(qyJoint(dj, 0.016), 0.9, lod);
            float3 blk = base * (0.78 + 0.4 * lerp(hs, 0.5, lod)) * (0.88 + 0.24 * mott);
            blk = lerp(blk, blk * float3(0.62, 0.66, 0.74), step(0.86, hb) * (1.0 - lod)); blk = lerp(blk, blk * float3(1.18, 1.08, 0.9), step(hb, 0.1) * (1.0 - lod));
            blk = lerp(blk, blk * float3(1.1, 1.04, 0.94) + 0.012, smoothstep(0.6, 0.66, qyFbm(p * 0.09 + 17.0)) * 0.6);
            float wallF = step(an.y, 0.6), damp = smoothstep(2.6, 0.2, p.y + (qyNoise(float3(q.x * 0.35, 0.0, 3.0)) - 0.5) * 1.6) * wallF, streak = wallF * smoothstep(0.55, 0.9, qyNoise(float3(q.x * 1.9, q.y * 0.16, 7.0)));
            blk *= (1.0 - 0.42 * damp) * (1.0 - 0.22 * streak);
            s.alb = lerp(lerp(float3(0.5, 0.48, 0.44), base * 0.3, 0.35 + 0.5 * damp), blk, jm);
            s.rough = lerp(0.95, 0.78 + 0.16 * hs - 0.2 * damp, jm); s.h = jm * 0.012 + (hs - 0.5) * 0.005 * jm * (1.0 - lod) + fine * 0.0015 + mott * 0.003;
        }
        else if (kind == 18)
        {      // 墁地(院落 / 广场): 砖石错缝(_Blk) + 高低不平 + 走出来的磨白 + 开裂的砖 + 积灰浮土 + 潮斑 + 烟熏 + 零星血迹
            float2 q = p.xz; float row = floor(q.y / _Blk.y), u = q.x / _Blk.x + qyMod(row, 2.0) * 0.5, id = row * 17.0 + floor(u);
            float fv = frac(q.y / _Blk.y), dj = min(min(frac(u), 1.0 - frac(u)) * _Blk.x, min(fv, 1.0 - fv) * _Blk.y);
            float lod = smoothstep(0.03, 0.14, fwidth(q.x) + fwidth(q.y));
            float hs = qyH2(float2(id, id * 0.61 + 3.3)), hb = qyH2(float2(id * 1.3, 4.7)), jm = lerp(qyJoint(dj, 0.018 + 0.02 * hb), 0.92, lod);
            float wear = qyFbm(p * 0.07 + 2.0), dust = smoothstep(0.45, 0.75, qyFbm(p * 0.21 + 9.0)), damp = smoothstep(0.58, 0.8, big);
            float3 slab = base * (0.8 + 0.36 * lerp(hs, 0.5, lod)) * (0.86 + 0.26 * mott);
            slab = lerp(slab, slab * float3(1.08, 1.0, 0.88), step(0.7, hb) * (1.0 - lod));
            float crack = step(0.9, hs) * (1.0 - lod) * (1.0 - smoothstep(0.0, 0.03, abs((frac(u) - 0.5) * _Blk.x + (qyNoise(float3(q * 3.0, 1.0)) - 0.5) * 0.3)));
            slab = lerp(slab, slab * 1.22 + 0.02, smoothstep(0.5, 0.75, wear) * 0.5); slab = lerp(slab, float3(0.36, 0.31, 0.25), dust * 0.45); slab *= 1.0 - 0.22 * damp;
            float blood = smoothstep(0.74, 0.8, qyFbm(p * 0.33 + 41.0)) * smoothstep(0.3, 0.6, qyNoise(p * 2.1 + 3.0)), soot = smoothstep(0.7, 0.85, qyFbm(p * 0.045 + 77.0));
            slab = lerp(slab, float3(0.2, 0.035, 0.03), blood * 0.7) * (1.0 - 0.45 * soot);
            s.alb = lerp(lerp(base * 0.24, float3(0.3, 0.26, 0.2), dust), slab, jm * (1.0 - crack));
            s.rough = lerp(0.96, clamp(0.7 + 0.2 * hs - 0.25 * damp + 0.15 * dust - 0.3 * blood, 0.2, 1.0), jm);
            s.h = jm * 0.014 + ((hs - 0.5) * 0.008 + (hb - 0.5) * 0.006) * jm * (1.0 - lod) + fine * 0.0015 + mott * 0.003 - crack * 0.01;
        }
        #if defined(QY_NAT)
        else if (kind >= 19 && kind != 23) s = qyNatKind(kind, base, p, uv, n, lw);      // 19 石板路 20 泥土小径 21 卵石滩 22 山石崖壁 24 河石(QYSurfNat.hlsl)
        #endif
        else if (kind == 5 || kind == 23)
        {
            float warp = qyFbm(p * 0.05) * 14.0, strata = qyNoise(float3(1.7, (p.y + warp) * 0.55, 2.3)), ridged = 1.0 - abs(2.0 * qyFbm(p * 0.22) - 1.0);
            float3 rock = base * (0.62 + 0.6 * strata) * (0.78 + 0.44 * mott); rock = lerp(rock, rock * float3(1.12, 0.97, 0.8), big);
            float wall = 1.0 - smoothstep(0.3, 0.7, n.y);      // 陡壁: 竖向水痕 + 发黑
            rock *= 1.0 - 0.38 * wall * smoothstep(0.42, 0.75, qyNoise(float3(p.x * 0.5, p.y * 0.05, p.z * 0.5)));
            float g = smoothstep(0.74, 0.9, n.y + (mott - 0.5) * 0.3);
            float3 grass = float3(0.105, 0.155, 0.055) * (0.7 + 0.6 * qyNoise(p * 2.3)) * lerp(float3(1.0, 1.0, 1.0), float3(1.3, 1.12, 0.72), big);
            grass = lerp(grass, float3(0.045, 0.085, 0.04), smoothstep(0.42, 0.62, qyFbm(p * 0.07 + 2.0)));      // 成片的林子(远看的深色块)
            float bed = qyNoise(float3(3.1, (p.y + warp * 0.6) * 2.4, 5.7));      // 细层理
            rock *= 0.8 + 0.4 * bed; rock *= 1.0 - 0.45 * smoothstep(0.55, 0.2, ridged) * wall;      // 岩缝压暗
            rock = lerp(rock, float3(0.2, 0.21, 0.1) * (0.6 + 0.8 * fine), smoothstep(0.55, 0.75, qyFbm(p * 0.35 + 9.0)) * (0.25 + 0.5 * (1.0 - wall)));      // 苔与地衣
            rock = lerp(rock, float3(0.05, 0.085, 0.04), wall * smoothstep(0.6, 0.72, qyFbm(p * 0.16 + 21.0)) * 0.85);      // 崖壁上挂着的灌木丛
            s.alb = lerp(rock, grass, g); s.rough = lerp(0.9, 1.0, g); s.h = (ridged * 0.3 + bed * 0.12 + fine * 0.02 + mott * 0.08) * (1.0 - g * 0.75);
            #if defined(QY_NAT)
            if (kind == 23) qyNatGround(s, p, n, lw);      // 23 溪谷地表 = 山岩 + 崖壁 + 路 + 滩
            #endif
        }
        else if (kind == 6)
        {
            float pat = smoothstep(0.42, 0.7, qyFbm(p * 3.0));
            s.alb = lerp(base, float3(0.16, 0.34, 0.28), pat * 0.6); s.rough = lerp(0.36, 0.82, pat); s.metal = 1.0 - pat * 0.65; s.h = mott * 0.002;
        }
        else if (kind == 7)
        {
            float cl = qyNoise(p * 3.2), tip = qyNoise(p * 14.0);
            s.alb = base * (0.35 + 0.8 * cl + 0.5 * tip * tip) * lerp(0.4, 1.2, n.y * 0.5 + 0.5); s.alb = lerp(s.alb, s.alb * float3(1.35, 1.25, 0.6), smoothstep(0.6, 0.9, tip) * 0.5); s.rough = 0.95; s.h = cl * 0.12 + tip * 0.05;
        }
        else
        {
            float streak = an.y < 0.6 ? smoothstep(0.5, 0.82, qyNoise(float3((p.x + p.z) * 2.6, p.y * 0.22, 7.0))) : 0.0;
            s.alb = base * (0.84 + 0.32 * mott) * (1.0 - 0.18 * smoothstep(0.5, 0.8, big)) * (1.0 - 0.25 * streak); s.rough = 0.78 + 0.18 * fine; s.h = mott * 0.004 + fine * 0.0012;
        }
        s.alb *= 1.0 - _QYSunCol.a * smoothstep(0.5, 0.74, qyFbm(float3(p.xz * 0.0042 + _QYTime * 0.004, 9.0)));      // 云影(uCloudShade = _QYSunCol.a)
        if (_QYAoN > 0.5) s.alb *= qyAO(p, n);      // 接触暗影
        if (_QYLampN + _QYLampOutN > 0.5) s.emit += s.alb * (1.0 - s.metal) * qyLamps(p, n);      // 灯照亮周围
        return s;
    }

    V vert(A i)
    {
        V o; float3 wp = TransformObjectToWorld(i.pos.xyz);
        o.cs = TransformWorldToHClip(wp); o.wp = wp; o.p = qyW(wp); o.n = qyW(TransformObjectToWorldNormal(i.nrm)); o.uv = i.uv;
        if (qyPartHidden(i.uv1)) o.cs = float4(0.0, 0.0, 0.0, 0.0);
        return o;
    }
    // 松针的碎边(JS: 视线掠过处按噪声挖掉)
    void needleClip(float3 p, float3 n, float3 cam)
    {
        float rim = 1.0 - abs(dot(normalize(n), normalize(cam - p)));
        clip(qyNoise(p * 16.0) * 0.7 + qyNoise(p * 37.0) * 0.45 - (rim * 1.2 - 0.22));
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull] ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            // 自然地表 / 近水: 材质在运行时创建, shader_feature 的变体在打包时会被剔掉, 所以用 multi_compile_local(只多出 4 个变体, 不用的材质不编这些代码)
            #pragma multi_compile_local_fragment _ QY_NAT
            #pragma multi_compile_local_fragment _ QY_WET

            half4 frag(V i, bool ff : SV_IsFrontFace) : SV_Target
            {
                int kind = (int)(_Kind + 0.5);
                if (kind == 10) return half4(qyApplyFog(_Base.rgb, i.wp), 1);
                float3 cam = qyW(GetCameraPositionWS());
                float3 n = normalize(i.n); if (!ff) n = -n;
                if (kind == 7) needleClip(i.p, n, cam);
                float lw = fwidth(i.p.x) + fwidth(i.p.z);      // 导数在分支外算好(分支里取导数在部分显卡上不稳)
                QS S;
                if (kind == 9) { S.alb = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb; S.rough = _Rough; S.metal = _Metal; S.h = 0; S.emit = float3(0.0, 0.0, 0.0); }
                else S = qySurf(kind, _Base.rgb, i.p, i.uv, n, cam, lw);
                #if defined(QY_WET)
                float puddle = qyWet(S, i.p, n, lw);
                #endif

                // 凹凸: 高度 S.h 的屏幕导数扰动法线(JS normal_fragment_maps 那段; web 空间同为右手系)
                float dist = length(i.p - cam);
                float bf = _Bump * (1.0 - smoothstep(50.0, 160.0, dist));
                float2 dH = float2(ddx(S.h), ddy(S.h)) * bf; float3 sx = ddx(i.p), sy = ddy(i.p);
                float3 r1 = cross(sy, n), r2 = cross(n, sx); float det = dot(sx, r1);
                float3 nb = abs(det) * n - sign(det) * (dH.x * r1 + dH.y * r2);
                if (dot(nb, nb) > 1e-12) n = normalize(nb);
                #if defined(QY_WET)
                n = normalize(lerp(n, float3(0.0, 1.0, 0.0), puddle));      // 积水压平法线
                #endif

                float3 L = qyWebSun(), Vv = normalize(cam - i.p), H = normalize(L + Vv);
                float NoL = saturate(dot(n, L)), NoV = max(dot(n, Vv), 1e-3), NoH = saturate(dot(n, H)), VoH = saturate(dot(Vv, H));
                float sh = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.wp));
                float rough = clamp(S.rough, 0.04, 1.0), a = rough * rough, a2 = a * a;
                float3 F0 = lerp(float3(0.04, 0.04, 0.04), S.alb, S.metal), diff = S.alb * (1.0 - S.metal);
                float dd = NoH * NoH * (a2 - 1.0) + 1.0, D = a2 / (PI * dd * dd);
                float Vis = 0.5 / (NoL * (NoV * (1.0 - a) + a) + NoV * (NoL * (1.0 - a) + a) + 1e-5);
                float3 F = F0 + (1.0 - F0) * pow(1.0 - VoH, 5.0);
                float3 sun = _QYSunCol.rgb * NoL * sh;
                float3 col = diff * sun + D * Vis * F * sun * PI;
                // 环境: 半球漫反射 + 天空反射(粗糙面糊成半球光)
                col += diff * lerp(_QYAmbGnd.rgb, _QYAmbSky.rgb, n.y * 0.5 + 0.5);
                float3 R = reflect(-Vv, n);
                float3 skyR = R.y > 0.0 ? lerp(_QYSkyHor.rgb, _QYSkyTop.rgb, pow(saturate(R.y), 0.55)) : _QYFogCol.rgb * 0.8;
                float3 env = lerp(skyR, lerp(_QYAmbGnd.rgb, _QYAmbSky.rgb, R.y * 0.5 + 0.5), rough);
                float3 Fe = F0 + (max(float3(1.0 - rough, 1.0 - rough, 1.0 - rough), F0) - F0) * pow(1.0 - NoV, 5.0);
                col += env * Fe * (1.0 - 0.5 * rough) * 0.55;      // JS environmentIntensity = 0.55
                // 网页版是 ACES + 调色(对比 1.14), 比 URP 的 Neutral 色调映射硬: 雾之后补中间调对比 + 暗部压缩(同网页"先雾后色调映射"的顺序)
                col += S.emit;      // 窗纸透出的灯光(JS totalEmissiveRadiance)
                col = qyAerial(col, i.wp);
                col = 0.35 * pow(max(col, 0.0) / 0.35, 1.12); col *= float3(1.02, 1.08, 1.2) * col / (col + 0.02);      // 系数: 对齐参考图的平均亮度与冷暖(实测)
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex sv
            #pragma fragment sf
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            float4 sv(A i) : SV_POSITION
            {
                float3 wp = TransformObjectToWorld(i.pos.xyz); float3 wn = TransformObjectToWorldNormal(i.nrm);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 ld = normalize(_LightPosition - wp);
                #else
                float3 ld = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(wp, wn, ld));
                if (qyPartHidden(i.uv1)) return float4(0.0, 0.0, 0.0, 0.0);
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
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment df
            half4 df(V i) : SV_Target
            {
                if ((int)(_Kind + 0.5) == 7) needleClip(i.p, i.n, qyW(GetCameraPositionWS()));
                return 0;
            }
            ENDHLSL
        }
    }
}
