#ifndef QY_ATMO_INCLUDED
#define QY_ATMO_INCLUDED
// 场景氛围(全局参数, EnvPolish.Atmo 设置; 全为 0 时各着色器走旧路径, 画面不变)
// _QYAtmo     x = 开关, y = 细节噪声强度, z = 墙脚压暗强度, w = 主光阴影强度
// _QYFogCol   rgb = 雾色, a = 均匀密度(每米)
// _QYFogScat  rgb = 朝月亮方向的散射色, a = 指数(越大光晕越集中)
// _QYFogH     x = 地雾基准高度, y = 高度衰减(1/米), z = 地雾密度(每米), w = 雾量上限
// _QYMoonDir  xyz = 指向月亮的单位向量
// _QYAmbSky / _QYAmbGnd  半球环境光(朝上 / 朝下的面)
// _QYCloud    x = 云量 0..1, y = 流速, z = 云缩放, w = 地平线化雾的陡度
// _QYCloudCol rgb = 云暗部色, a = 月光描边强度
float4 _QYAtmo, _QYFogCol, _QYFogScat, _QYFogH, _QYMoonDir, _QYAmbSky, _QYAmbGnd, _QYCloud, _QYCloudCol;

float qyHash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float qyNoise(float3 x)
{
    float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(qyHash(i), qyHash(i + float3(1, 0, 0)), f.x), lerp(qyHash(i + float3(0, 1, 0)), qyHash(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(qyHash(i + float3(0, 0, 1)), qyHash(i + float3(1, 0, 1)), f.x), lerp(qyHash(i + float3(0, 1, 1)), qyHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}
float qyFbm(float3 p) { return qyNoise(p) * 0.5 + qyNoise(p * 2.03 + 7.1) * 0.25 + qyNoise(p * 4.1 + 13.7) * 0.125 + qyNoise(p * 8.3 + 3.3) * 0.0625; }

// 雾色: 朝月亮看时染上散射色(dir = 相机指向片元的单位向量)
half3 qyFogColor(float3 dir)
{
    float m = pow(saturate(dot(dir, _QYMoonDir.xyz)), max(_QYFogScat.a, 1.0));
    return lerp(_QYFogCol.rgb, _QYFogScat.rgb, m);
}
// 雾量: 均匀雾 + 贴地指数高度雾(沿视线解析积分)
float qyFogAmt(float3 cam, float3 wp)
{
    float3 d = wp - cam; float L = length(d); float k = max(_QYFogH.y, 1e-4);
    float t = max(k * d.y, -40.0); float integ = abs(t) > 1e-3 ? (1.0 - exp(-t)) / t : 1.0;
    float base = exp(min(-k * (cam.y - _QYFogH.x), 4.0));
    float od = L * (_QYFogCol.a + _QYFogH.z * base * integ);
    return min(1.0 - exp(-od), _QYFogH.w);
}
half3 qyApplyFog(half3 c, float3 wp)
{
    float3 cam = GetCameraPositionWS();
    return lerp(c, qyFogColor(normalize(wp - cam)), qyFogAmt(cam, wp));
}
// ---------------- 日间草甸扩展(MeadowScene; WebLab/lab.js 的 COMMON 逐行移植) ----------------
// 这些函数在"web 空间"(Z 取反)里取样噪声, 与网页版图案一致: 调用方先 qyW(世界坐标) 再传入; 法线同理。
// _QYSunCol rgb = 日光色(光强已乘入)   _QYWind xy = 风向(web 空间 xz), z = 强度, w = 阵风
// _QYSkyTop / _QYSkyHor = 日间天顶/地平线色   _QYCloudLit = 云受光面色(云暗部色用 _QYCloudCol)   _QYTime = 草甸时间(秒)
float4 _QYSunCol, _QYWind, _QYSkyTop, _QYSkyHor, _QYCloudLit; float _QYTime;
float3 qyW(float3 p) { return float3(p.x, p.y, -p.z); }
float3 qyWebSun() { return qyW(_QYMoonDir.xyz); }
// 云影: 沿太阳方向把片元投到云层高度, 采一张缓慢移动的噪声(与天上云同向流动)
float qyCloudShadow(float3 wp)
{
    float3 sd = qyWebSun();
    float2 p = (wp.xz + sd.xz / max(sd.y, 0.15) * (120.0 - wp.y)) * 0.0085; float tt = _QYTime * 0.02;
    float n = qyNoise(float3(p + float2(tt, tt * 0.35), 1.7)) * 0.65 + qyNoise(float3(p * 2.6 - float2(tt * 0.6, 0.0), 4.2)) * 0.35;
    return lerp(0.38, 1.0, smoothstep(0.42, 0.62, n));
}
// 场景布景(QYToon 等, 传 Unity 世界坐标)的云影: _QYSunCol.a = 强度; 为 0 时(草甸以外的场景)不采样, 画面不变
float qyCloudShade(float3 wpUnity) { return _QYSunCol.a > 0.001 ? lerp(1.0, qyCloudShadow(qyW(wpUnity)), _QYSunCol.a) : 1.0; }
// 半球环境光 + 日光(n 为 web 空间法线)
float3 qyLight(float3 n, float3 albedo, float sh)
{
    float nl = saturate(dot(n, qyWebSun()));
    return albedo * (lerp(_QYAmbGnd.rgb, _QYAmbSky.rgb, n.y * 0.5 + 0.5) + _QYSunCol.rgb * nl * sh);
}
// 风: 大尺度阵风(沿风向滚动的噪声) + 小尺度抖动, 返回 web 空间 xz 位移量
float2 qyWind(float3 wp)
{
    float2 dir = normalize(_QYWind.xy);
    float gust = qyNoise(float3(wp.xz * 0.045 - dir * _QYTime * 0.9, _QYTime * 0.12));
    float flut = sin(_QYTime * 3.1 + wp.x * 1.7 + wp.z * 2.3) * 0.5 + sin(_QYTime * 5.3 + wp.x * 3.1) * 0.25;
    return dir * (0.25 + gust * 1.2) * _QYWind.z + float2(flut, flut * 0.6) * _QYWind.w * 0.12;
}
#endif
