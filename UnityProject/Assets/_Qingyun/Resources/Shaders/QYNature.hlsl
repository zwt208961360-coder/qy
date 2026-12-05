#ifndef QY_NATURE_INCLUDED
#define QY_NATURE_INCLUDED
// 自然效果的公共函数(Tools/WebLab/fx.js 的 FXG 逐行移植): 风场、场景烘焙图、沿高度图的光线步进、四元数旋转、大气透视、给实例化效果用的光照。
// 先 include Core.hlsl / Lighting.hlsl / QYAtmo.hlsl。所有坐标都是 web 空间(Unity z 取反, qyW)。
//
// 风场(网页 uWind / uWind2 → 全局 _QYWindN / _QYWindN2; 改名是因为 QYAtmo.hlsl 里草甸已占用 _QYWind / qyWind, 语义不同):
//   _QYWindN  = (主风向 x, 主风向 z(单位向量), 基础风速 米/秒, 阵风追加风速)
//   _QYWindN2 = (阵风锋面推进速度 米/秒, 锋面间距 米, 小涡偏转 弧度, 0)
//   时间 = _QYTime(秒)。C# 的 NatureKit.Wind(x, z, t) 与 qyWindT 逐项相同, 阵风锋面在同一位置。由 NatureWind 组件每帧设置。
// 烘焙图(fx.js bake, C# NatureKit.Bake 生成): _QYFxMapA = 俯视颜色 rgb + 遮挡物顶高 a; _QYFxMapB = (近水的水位, 地面/台面高, 0, 水面高(-100 = 无水)); _QYFxBox = (x0, z0, 1/边长, 0.5/格数)。
float4 _QYWindN, _QYWindN2, _QYFxBox;
TEXTURE2D(_QYFxMapA); SAMPLER(sampler_QYFxMapA); TEXTURE2D(_QYFxMapB); SAMPLER(sampler_QYFxMapB);

// 风场: 返回 (x 向风速, z 向风速, 阵风强度 0..1)。主风 + 一道道沿风向推进的阵风锋面(锋线左右弯曲) + 小涡(方向与强弱的局部摆动)
float3 qyWindT(float3 wp, float t)
{
    float2 dir = _QYWindN.xy, crs = float2(-dir.y, dir.x); float al = dot(wp.xz, dir) - _QYWindN2.x * t, ac = dot(wp.xz, crs), kf = 6.2831853 / max(_QYWindN2.y, 1e-3);
    float n = 0.5 + 0.31 * sin(al * kf + 1.7 * sin(ac * 0.045 + t * 0.05)) + 0.19 * sin(al * kf * 0.37 + 2.1 + 1.3 * sin(ac * 0.023 - 1.0));
    float g = smoothstep(0.58, 0.92, n);
    float ed = 0.5 * sin(wp.x * 0.37 + wp.z * 0.21 + t * 1.3) * sin(wp.z * 0.41 - wp.x * 0.19 - t * 0.9);
    float sp = _QYWindN.z * (0.6 + 0.4 * n) + _QYWindN.w * g, a = ed * _QYWindN2.z * (1.0 + g);
    return float3((dir * cos(a) + crs * sin(a)) * sp * (1.0 + 0.4 * ed), g);
}
float3 qyWindN(float3 wp) { return qyWindT(wp, _QYTime); }

float2 fxMapUv(float2 xz) { return (xz - _QYFxBox.xy) * _QYFxBox.z + _QYFxBox.w; }
float4 fxMapA(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_QYFxMapA, sampler_QYFxMapA, fxMapUv(xz), 0); }
float4 fxMapB(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_QYFxMapB, sampler_QYFxMapB, fxMapUv(xz), 0); }
float fxGround(float2 xz) { float4 b = fxMapB(xz); return max(b.g, b.a); }
// 沿光线在烘焙的高度图上步进(步长逐步加大): 碰到遮挡物返回 (它的颜色, 1), 否则 0。水面反射岸、树、崖; 朝太阳方向走一次就是水面上的影子
float4 fxTrace(float3 p, float3 d)
{
    float t = 0.6;
    [unroll] for (int i = 0; i < 9; i++) { float3 q = p + d * t; float4 m = fxMapA(q.xz); if (m.a > q.y) return float4(m.rgb, smoothstep(0.0, 0.5, m.a - q.y)); t *= 1.65; }
    return float4(0.0, 0.0, 0.0, 0.0);
}
float3 fxQrot(float4 q, float3 v) { return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }

// 大气透视(JS qyAerial): wpU = Unity 世界坐标
float3 qyAerial(float3 c, float3 wpU)
{
    float3 cam = GetCameraPositionWS(); float3 d = normalize(wpU - cam); float a = qyFogAmt(cam, wpU);
    float3 T = pow(float3(1.0 - a, 1.0 - a, 1.0 - a), float3(0.88, 1.0, 1.2));
    float3 sky = lerp(lerp(_QYSkyHor.rgb, _QYFogCol.rgb, 0.7), _QYFogScat.rgb, pow(saturate(dot(d, _QYMoonDir.xyz)), max(_QYFogScat.a, 1.0)));
    return c * T + sky * (1.0 - T);
}
// 网页 ACES + 调色 → URP Neutral 的补偿(与 QYSurf 同一行)
float3 qyTone(float3 col) { col = 0.35 * pow(max(col, 0.0) / 0.35, 1.12); return col * float3(1.02, 1.08, 1.2) * col / (col + 0.02); }

// 实例化效果(树冠 / 草 / 落叶)的光照: three MeshStandardMaterial 的近似, 与 QYSurf 同一套(主光 GGX + 半球环境 + 天空反射 + 主光阴影)。n / p 为 web 空间。
float3 qyNatLit(float3 alb, float rough, float3 n, float3 p, float3 wpU, float3 emit, float sh)
{
    float3 cam = qyW(GetCameraPositionWS());
    float3 L = qyWebSun(), Vv = normalize(cam - p), H = normalize(L + Vv);
    // 薄叶片侧着看(NoV→0)时 GGX 的可见项会爆成一片灰白(远处的松 / 夜里尤甚): 按双面薄片取 |N·V| 并设下限
    float NoL = saturate(dot(n, L)), NoV = max(abs(dot(n, Vv)), 0.25), NoH = saturate(dot(n, H)), VoH = saturate(dot(Vv, H));
    float r = clamp(rough, 0.04, 1.0), a = r * r, a2 = a * a;
    float3 F0 = float3(0.04, 0.04, 0.04);
    float dd = NoH * NoH * (a2 - 1.0) + 1.0, D = a2 / (PI * dd * dd);
    float Vis = 0.5 / (NoL * (NoV * (1.0 - a) + a) + NoV * (NoL * (1.0 - a) + a) + 1e-5);
    float3 F = F0 + (1.0 - F0) * pow(1.0 - VoH, 5.0);
    float3 sun = _QYSunCol.rgb * NoL * sh;
    float3 col = alb * sun + D * Vis * F * sun * PI;
    col += alb * lerp(_QYAmbGnd.rgb, _QYAmbSky.rgb, n.y * 0.5 + 0.5);
    float3 R = reflect(-Vv, n);
    float3 skyR = R.y > 0.0 ? lerp(_QYSkyHor.rgb, _QYSkyTop.rgb, pow(saturate(R.y), 0.55)) : _QYFogCol.rgb * 0.8;
    float3 env = lerp(skyR, lerp(_QYAmbGnd.rgb, _QYAmbSky.rgb, R.y * 0.5 + 0.5), r);
    float3 Fe = F0 + (max(float3(1.0 - r, 1.0 - r, 1.0 - r), F0) - F0) * pow(1.0 - NoV, 5.0);
    col += env * Fe * (1.0 - 0.5 * r) * 0.55;
    col += emit;
    return qyTone(qyAerial(col, wpU));
}
#endif
