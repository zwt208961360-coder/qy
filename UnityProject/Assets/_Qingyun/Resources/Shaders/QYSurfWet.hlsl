#ifndef QY_SURF_WET_INCLUDED
#define QY_SURF_WET_INCLUDED
// Tools/WebLab/fx.js wetExt 的逐行移植: 给 QYSurf 材质加「近水」与「积叶」(只在 QY_WET 变体里)。
// 材质参数 _Pebble(水下河床卵石) _Moss(水线上的青苔) _Puddle(雨后积水) _Litter(地上积叶) _LitA / _LitB(落叶的默认颜色)。
// 读烘焙图 _QYFxMapA / _QYFxMapB(QYNature.hlsl)。lw0 = fwidth(p.x) + fwidth(p.z), 在分支外算好传入。返回积水量(调用方把法线往上拉平)。
float qyWet(inout QS s, float3 p, float3 nw, float lw0)
{
    float pd = 0.0;
    float wl = fxMapB(p.xz).r, hw = p.y - wl, nz = qyNoise(p * 3.1), up = normalize(nw).y;
    if (wl > -50.0)
    {
        #ifdef QY_NAT
        float3 peb = qyNatPebble(p, lw0).alb;      // 河床卵石(水下与水边的砾滩): 与种类 21 同一个函数
        #else
        float3 peb = lerp(float3(0.3, 0.27, 0.23), float3(0.62, 0.59, 0.52), qyNoise(p * 9.0)) * (0.55 + 0.7 * qyNoise(p * 27.0));
        #endif
        s.alb = lerp(s.alb, peb, _Pebble * smoothstep(0.38 + 0.2 * nz, 0.0, hw));
        float under = smoothstep(0.02, -0.03, hw), band = smoothstep(0.34 + 0.3 * nz, 0.0, hw);      // 湿痕: 水线以上一拃高都是深色、发亮
        float mark = smoothstep(0.07, 0.0, abs(hw - (0.38 + 0.3 * nz))) * (1.0 - under);      // 水渍: 高水位留下的一道浅色边
        float moss = _Moss * smoothstep(0.03, 0.18, hw) * smoothstep(1.3, 0.35, hw) * smoothstep(0.54, 0.7, qyFbm(p * 1.4) + (up - 0.5) * 0.3);      // 青苔: 水线上方、朝上的面
        s.alb = lerp(s.alb, float3(0.085, 0.14, 0.035) * (0.6 + 0.8 * nz), moss);
        s.alb *= lerp(1.0, 0.48, band * (1.0 - 0.5 * moss)); s.alb = lerp(s.alb, s.alb * 1.3 + 0.03, mark * 0.5);
        s.rough = lerp(s.rough, 0.22, band * (1.0 - under) * (1.0 - moss));
    }
    if (_Litter > 0.0 && up > 0.72 && hw > 0.04)
    {      // 地上的积叶: 密度 = 树冠下 + 下风处 + 顺风的落叶带 + 墙根 / 坎下; 近处是一片片叶形单元格, 远处淡成叶毯
        float2 wdir = _QYWindN.xy, wcr = float2(-wdir.y, wdir.x);
        float4 sA = fxMapA(p.xz), sB = fxMapA(p.xz - wdir * 3.5), sC = fxMapA(p.xz - wdir * 8.0);      // 头顶 / 上风 3.5 米 / 上风 8 米处有没有树冠, 是什么树
        float hA = sA.a - p.y, hD = fxMapA(p.xz + wdir * 0.7).a - p.y, hU = fxMapA(p.xz - wdir * 0.7).a - p.y;
        float tA = smoothstep(2.5, 4.5, hA), tB = smoothstep(2.5, 4.5, sB.a - p.y), tC = smoothstep(2.5, 4.5, sC.a - p.y), tree = max(tA, 0.75 * tB), near = max(tree, 0.6 * tC);
        float3 sp = (tA > 0.3 ? sA.rgb : (tB > 0.3 ? sB.rgb : (tC > 0.3 ? sC.rgb : _LitA.rgb * 0.75))) * 1.35;      // 落的是哪棵树的叶
        float edge = max(smoothstep(0.35, 0.7, hD) * smoothstep(4.0, 3.0, hD), 0.7 * smoothstep(0.35, 0.7, hU) * smoothstep(4.0, 3.0, hU));
        float row = smoothstep(0.56, 0.74, qyNoise(float3(dot(p.xz, wcr) / 0.7 + 2.5 * qyNoise(float3(p.xz * 0.13, 1.0)), dot(p.xz, wdir) / 9.0, 3.0)));      // 顺风方向成条的落叶带(约 0.7 × 9 米, 带扭曲)
        float dens = clamp(_Litter * (0.02 + 0.6 * tree + 0.8 * edge * (0.3 + 0.7 * near) + 0.55 * row * near), 0.0, 1.0), cov = 0.0; float3 lit = float3(0.0, 0.0, 0.0);
        float far = smoothstep(0.008, 0.035, lw0);
        if (far < 0.999)      // 远处只剩叶毯平均色: 两层叶形单元格不算(网页核显上地形着色器的大头)
        {
            [unroll] for (int L = 0; L < 2; L++)
            {
                float2 g = p.xz / 0.15 + (float)L * 17.37, id = floor(g) + (float)L * 31.0; float r1 = qyH2(id), r2 = qyH2(id * 1.7 + 3.1), r3 = qyH2(id * 2.3 + 7.7);
                if (r1 > dens) continue;
                float2 c = frac(g) - 0.5 - (float2(r2, r3) - 0.5) * 0.3; float an = r3 * 6.2831, cu = (c.x * cos(an) + c.y * sin(an)) / 0.33, cv = -c.x * sin(an) + c.y * cos(an);
                float wd2 = (0.13 + 0.07 * r2) * (1.0 - cu * cu) * (1.0 + 0.18 * sin(cu * 38.0) * step(r2, 0.33)), m = smoothstep(0.0, 0.03, wd2 - abs(cv)) * step(abs(cu), 1.0);      // 尖头的透镜形, 三分之一带锯齿
                float3 col = lerp(lerp(sp, sp * float3(1.15, 0.8, 0.7), r3), float3(0.2, 0.12, 0.05), step(0.72, r1 / max(dens, 0.01)) * 0.8) * (0.55 + 0.8 * r2) * (1.0 - 0.35 * smoothstep(0.0, 0.05, abs(cv)) * r3);
                lit = lerp(lit, col, m); cov = max(cov, m);
            }
        }
        float3 avg = sp * (0.5 + 0.5 * qyNoise(float3(p.xz * 1.7, 6.0)));
        s.alb = lerp(s.alb, s.alb * 0.5 + float3(0.035, 0.022, 0.01), smoothstep(0.35, 0.9, dens));      // 底下压着的一层腐叶
        s.alb = lerp(s.alb, lerp(lit, avg, far), lerp(cov, dens * 0.62, far)); s.rough = lerp(s.rough, 0.8, cov);
    }
    if (_Puddle > 0.0 && up > 0.9)
    {      // 雨后积水: 低洼处一汪水, 外圈一圈潮
        float pn = qyFbm(float3(p.xz * 0.3, 2.0)) + 0.06 * qyNoise(float3(p.xz * 2.3, 5.0)), pdd = smoothstep(0.56, 0.6, pn) * _Puddle, damp = smoothstep(0.48, 0.58, pn) * _Puddle;
        s.alb *= lerp(1.0, 0.62, damp) * lerp(1.0, 0.55, pdd); s.rough = lerp(lerp(s.rough, 0.45, damp), 0.02, pdd); pd = pdd;
    }
    return pd;
}
#endif
