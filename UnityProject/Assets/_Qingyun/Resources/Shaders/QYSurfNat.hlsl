#ifndef QY_SURF_NAT_INCLUDED
#define QY_SURF_NAT_INCLUDED
// Tools/WebLab/surf_nature.js(SURF_NAT)与 fx.js wetExt 的逐行移植。只在 QYSurf.shader 的 QY_NAT / QY_WET 变体里编进去(一个材质编译全部种类会让编译慢到 GPU 超时)。
// 种类号: 19 石板路  20 泥土小径  21 卵石滩  22 山石崖壁  23 溪谷地表(地形用, = 种类 5 + 崖壁 + 路 + 滩)  24 河石。
// 依赖 QYSurf.shader 里先定义的 QS / qyH2 / _Blk, 以及 QYNature.hlsl 的烘焙图(_QYFxMapA/B, _QYFxBox)与风(_QYWindN)。
// 改写规则: vec→float、mix→lerp、fract→frac; 导数(fwidth)一律在分支外算好, 作为 lw 传进来(分支里取导数在部分显卡上不稳)。
// 路与滩是全局数组(C#: NatureKit.SetRoads/SetBeaches 设, 同一份数据给 CPU 的 RoadDist/BeachDist 用):
//   _QYRoad[i] = (x0, z0, x1, z1) 一段路的中线;  _QYRoadW[i] = (半宽, 类型 0 石板 1 土路, 石板边长 米, 0);  _QYBeach[i] = (x, z, 半径 x, 半径 z)。web 空间。
float _QYRoadN, _QYBeachN; float4 _QYRoad[16], _QYRoadW[16], _QYBeach[4];

float3 qyL(float3 c) { return c * c; }
// 沃罗诺伊: x = 到最近点距离(格), y = 到边的近似距离(格, 边上为 0), z / w = 该格的两个随机数
float4 qyVor(float2 p, float jit)
{
    float2 ip = floor(p), fp = frac(p); float f1 = 8.0, f2 = 8.0; float2 id = float2(0.0, 0.0);
    [unroll] for (int j = -1; j <= 1; j++) [unroll] for (int i = -1; i <= 1; i++)
    {
        float2 g = float2((float)i, (float)j); float2 o = float2(qyH2(ip + g), qyH2(ip + g + float2(37.1, 11.3))); float2 r = g + 0.5 + (o - 0.5) * jit - fp; float d = dot(r, r);
        if (d < f1) { f2 = f1; f1 = d; id = ip + g; } else if (d < f2) f2 = d;
    }
    return float4(sqrt(f1), sqrt(f2) - sqrt(f1), qyH2(id + 7.7), qyH2(id * 1.7 + 3.1));
}
float qySegD(float2 p, float4 s) { float2 ab = s.zw - s.xy; float t = clamp(dot(p - s.xy, ab) / max(dot(ab, ab), 1e-4), 0.0, 1.0); return length(p - s.xy - ab * t); }

// ---- 19 石板路: 青石板冰裂分块(size 米), 缝里的土与苔, 磨圆发亮的边, 路中间磨白, 个别开裂, 路边积土。ctr = 0(路边)..1(路中) ----
QS qyNatSlab(float3 base, float3 p, float ctr, float size, float lw)
{
    QS s; s.rough = 0.8; s.metal = 0.0; s.emit = float3(0.0, 0.0, 0.0); float lod = smoothstep(0.03, 0.14, lw);
    float2 q = p.xz / size + (float2(qyNoise(float3(p.xz * 2.1, 1.0)), qyNoise(float3(p.xz * 2.1, 5.0))) - 0.5) * 0.05;
    float4 v = qyVor(q, 0.78); float e = v.y * size, fine = qyNoise(p * 23.0);
    float jw = 0.02 + 0.03 * v.w, jm = lerp(smoothstep(jw * 0.5, jw * 0.5 + max(0.012, lw * 1.5), e), 0.9, lod);
    float3 slab = base * (0.72 + 0.5 * lerp(v.z, 0.5, lod)); slab = lerp(slab, slab * float3(1.1, 1.02, 0.84), step(0.74, v.w) * (1.0 - lod));
    slab *= (0.9 + 0.2 * qyNoise(p * 31.0)) * (0.84 + 0.3 * qyFbm(p * 2.3 + v.z * 9.0));
    float rim = smoothstep(0.14, 0.02, e) * (1.0 - lod); slab = lerp(slab, slab * 1.25 + 0.02, rim * 0.4);
    float wear = smoothstep(0.4, 0.7, qyFbm(p * 0.3 + 4.0)) * ctr; slab = lerp(slab, slab * 1.2 + 0.03, wear * 0.45);
    float crack = step(0.86, v.w) * (1.0 - lod) * (1.0 - smoothstep(0.0, 0.011, abs(qyNoise(float3(p.xz * 3.5, v.z * 20.0)) - 0.5)));
    float mossN = smoothstep(0.42, 0.7, qyFbm(p * 0.9 + 11.0)) * (1.0 - ctr * 0.75);
    float3 soil = qyL(float3(0.34, 0.27, 0.19)) * (0.7 + 0.6 * fine); soil = lerp(soil, qyL(float3(0.25, 0.36, 0.16)) * (0.7 + 0.5 * fine), mossN);
    slab = lerp(slab, qyL(float3(0.4, 0.34, 0.24)), (1.0 - ctr) * smoothstep(0.4, 0.7, qyFbm(p * 0.6 + 2.0)) * 0.5);      // 路边的浮土
    slab = lerp(slab, qyL(float3(0.24, 0.34, 0.14)) * (0.8 + 0.4 * fine), rim * mossN * 0.8 * jm);      // 苔从缝里爬上板边
    s.alb = lerp(soil, slab, jm * (1.0 - crack));
    s.rough = lerp(0.98, clamp(0.82 - wear * 0.3 + 0.1 * v.z, 0.3, 1.0), jm);
    float jmH = lerp(smoothstep(jw * 0.5, jw * 0.5 + 0.035 + lw * 2.5, e), 0.9, lod);      // 凹凸用更宽的倒角: 缝宽只有一两个像素时, 高度导数算出的法线会抖成锯齿
    s.h = jmH * (0.014 + 0.008 * smoothstep(0.0, 0.12, e)) + (v.z - 0.5) * 0.006 * jmH * (1.0 - lod) + fine * 0.0015 * (1.0 - lod) - crack * 0.006; return s;
}

// ---- 20 泥土小径: 夯实的土 + 嵌着的碎石子 + 低洼处发深的潮土 + 两边草往里长。edge: 0(路中)..1(路边) ----
QS qyNatDirt(float3 base, float3 p, float edge, float lw)
{
    QS s; s.rough = 0.95; s.metal = 0.0; s.emit = float3(0.0, 0.0, 0.0); float lod = smoothstep(0.03, 0.14, lw), fine = qyNoise(p * 23.0);
    float3 soil = base * (0.7 + 0.6 * qyFbm(p * 1.3)) * (0.85 + 0.3 * qyFbm(p * 0.17 + 5.0)); soil *= 0.9 + 0.2 * qyNoise(p * 40.0);
    float4 v = qyVor(p.xz / 0.11, 0.9); float peb = step(0.82, v.w) * smoothstep(0.3 + 0.1 * qyNoise(p * 30.0), 0.12, v.x) * (1.0 - lod), peb2 = smoothstep(0.78, 0.86, qyNoise(p * 4.0)) * smoothstep(0.55, 0.3, v.x) * step(0.4, v.w) * (1.0 - lod);
    float damp = smoothstep(0.52, 0.78, qyFbm(p * 0.27 + 3.0)); soil *= 1.0 - 0.38 * damp;
    soil = lerp(soil, lerp(qyL(float3(0.4, 0.36, 0.3)), qyL(float3(0.58, 0.52, 0.42)), v.z) * (0.8 + 0.4 * fine), max(peb, peb2) * 0.9);
    float gr = smoothstep(0.5, 0.95, edge + (qyFbm(p * 2.6) - 0.5) * 0.7); float3 grass = float3(0.105, 0.155, 0.055) * (0.7 + 0.6 * qyNoise(p * 2.3));
    s.alb = lerp(soil, grass, gr * 0.9); s.rough = lerp(lerp(0.95, 0.62, damp * 0.7), 1.0, gr);
    s.h = qyFbm(p * 3.1) * 0.03 + qyNoise(p * 9.0) * 0.008 + peb * 0.012 + peb2 * 0.03 - damp * 0.012 + gr * 0.04 * qyNoise(p * 14.0); return s;
}

// ---- 21 卵石滩: 一种粒径的卵石, 每颗一个色(灰 / 黄褐 / 青黑 / 锈红 / 白石英), 缝里是噪声砾与湿沙 ----
void qyStone(float4 v, float rad, float wob, out float3 col, out float hgt, out float mk)
{
    float dd = v.x / rad * (1.0 + wob); mk = smoothstep(1.0, 0.8, dd); hgt = pow(max(1.0 - dd * dd, 0.0), 0.35) * mk; float c = v.z;      // wob: 轮廓按噪声进出(不是正圆); 顶面偏平, 边上才收下去
    col = c < 0.4 ? qyL(float3(0.5, 0.49, 0.46)) : (c < 0.62 ? qyL(float3(0.58, 0.52, 0.4)) : (c < 0.86 ? qyL(float3(0.27, 0.29, 0.31)) : (c < 0.95 ? qyL(float3(0.5, 0.38, 0.3)) : qyL(float3(0.82, 0.8, 0.74)))));
    col *= 0.7 + 0.5 * v.w;
}
QS qyNatPebble(float3 p, float lw)
{
    QS s; s.rough = 0.7; s.metal = 0.0; s.emit = float3(0.0, 0.0, 0.0); float lod = smoothstep(0.008, 0.045, lw), lod2 = smoothstep(0.003, 0.016, lw);      // lod2: 高频噪声(砾 / 斑点)比格子更早淡掉, 远处不闪
    float2 wq = p.xz + (float2(qyNoise(float3(p.xz * 6.0, 1.0)), qyNoise(float3(p.xz * 6.0, 4.0))) - 0.5) * 0.06; wq = float2(wq.x * 0.75 + wq.y * 0.25, wq.y * 1.1 - wq.x * 0.2); float4 a = qyVor(wq / 0.17, 0.95);
    float wob = (qyNoise(float3(p.xz * 13.0, a.z * 31.0)) - 0.5) * 0.4 * (1.0 - lod);
    float3 ca; float ha, ma; qyStone(a, 0.6 + 0.32 * a.w, wob, ca, ha, ma);
    float4 b = qyVor(wq / 0.055 + 13.0, 1.0); float3 cb; float hb, mb; qyStone(b, 0.5 + 0.35 * b.w, 0.0, cb, hb, mb); mb *= (1.0 - ma) * step(0.4, b.w) * (1.0 - lod);      // 大石之间一层指头大的砾
    float gv = lerp(qyNoise(p * 38.0), 0.5, lod2), gv2 = lerp(qyNoise(p * 71.0 + 3.0), 0.5, lod2);      // 缝里的碎砾: 两层噪声当小石子
    float3 sand = qyL(float3(0.4, 0.35, 0.27)) * (0.7 + 0.6 * lerp(qyNoise(p * 35.0), 0.5, lod2)) * (0.5 + 0.5 * smoothstep(0.1, 0.45, qyNoise(p * 4.0)));
    float3 gr = lerp(sand, lerp(qyL(float3(0.45, 0.43, 0.4)), qyL(float3(0.3, 0.28, 0.25)), gv2) * (0.7 + 0.6 * gv), smoothstep(0.45, 0.62, gv)); gr = lerp(gr * 0.55, cb * (0.6 + 0.4 * hb), mb);
    float spk = lerp(0.8 + 0.4 * qyNoise(p * 60.0), 1.0, lod2), tone = 0.82 + 0.3 * qyNoise(float3(p.xz * 4.0, a.z * 17.0));      // 一颗石头上也有深浅
    s.alb = lerp(gr, ca * spk * tone * (0.62 + 0.45 * ha), ma) * lerp(0.62, 1.0, smoothstep(0.0, 0.5, ha + (1.0 - ma)));      // 石脚压暗一圈
    s.alb = lerp(s.alb, lerp(float3(0.3, 0.28, 0.24), sand, 0.5) * 0.85, lod * 0.6);
    s.rough = lerp(0.9, 0.62, ma);
    s.h = (ha * 0.06 * ma + hb * 0.02 * mb + smoothstep(0.45, 0.62, gv) * 0.008) * (1.0 - lod) + 0.002 * qyNoise(p * 30.0) * (1.0 - lod2); return s;
}

// ---- 22 山石崖壁: 大层(2~3 米厚, 每层颜色 / 凸出不同, 层面随噪声起伏) + 层内细层理 + 稀疏竖向节理 + 细裂隙 + 淌水痕 + 凸台上的苔与地衣 ----
// 沿壁方向的坐标: u 用固定斜向(p.x + 0.37 p.z), uj 只给节理用(按朝向取 x 或 z)。用法线算切向会把花纹撕成竖条(文档「踩过的坑」)。
QS qyNatCliff(float3 base, float3 p, float3 n, float lw)
{
    QS s; s.metal = 0.0; s.emit = float3(0.0, 0.0, 0.0); float lod = smoothstep(0.03, 0.25, lw), fine = qyNoise(p * 23.0);
    float u = p.x + p.z * 0.37, uj = abs(n.x) > abs(n.z) ? p.z : p.x;
    float warp = qyFbm(float3(p.xz * 0.05, 2.0)) * 7.0 + qyFbm(float3(u * 0.3, p.y * 0.1, 1.0)) * 1.2;
    float ly = (p.y + warp) * 0.4, li = floor(ly), lf = frac(ly);
    float r1 = qyH2(float2(li, 3.3)), r2 = qyH2(float2(li * 1.7, 8.1)), r3 = qyH2(float2(li, 17.9));
    float3 col = base * (0.7 + 0.6 * r1); col = lerp(col, col * float3(1.2, 0.96, 0.72), r2 * 0.75); col = lerp(col, col * float3(0.82, 0.9, 1.0), r3 * 0.5);
    float ly2 = (p.y + warp * 0.8) * 2.1, l2 = floor(ly2), f2 = frac(ly2); col *= 0.9 + 0.2 * qyH2(float2(l2, li));
    float bw = 3.0 + 5.0 * r2, uu = uj / bw + r1 * 7.0, bf = frac(uu), bid = floor(uu), jd = min(bf, 1.0 - bf) * bw;
    col *= 0.86 + 0.28 * qyH2(float2(bid, li));
    float jn = qyNoise(float3(p.y * 1.7, uj * 0.3, li)) - 0.5, hasJ = step(0.35, qyH2(float2(bid, li + 5.0)));
    float joint = smoothstep(0.07, 0.0, jd + jn * 0.5) * hasJ * (1.0 - lod), gap = smoothstep(0.1, 0.0, lf) * (1.0 - lod * 0.5), thin = smoothstep(0.08, 0.0, f2) * (1.0 - lod);
    float rg = 1.0 - abs(2.0 * qyFbm(float3(u * 0.5, p.y * 0.55, li)) - 1.0), fis = smoothstep(0.88, 0.98, rg) * (1.0 - lod);
    col *= 1.0 - 0.6 * joint - 0.5 * gap - 0.16 * thin - 0.4 * fis;
    col *= 0.78 + 0.4 * qyFbm(p * float3(0.9, 1.4, 0.9)) + 0.12 * fine;
    col = lerp(col, col * 1.25 + 0.015, smoothstep(0.9, 1.0, lf) * 0.5);      // 层顶迎光的一道亮边
    float ledge = smoothstep(0.8, 1.0, lf) * smoothstep(0.1, 0.5, n.y + 0.4 * (qyFbm(p * 0.6) - 0.4));      // 层顶的小台面: 积土长苔
    float streak = smoothstep(0.5, 0.82, qyNoise(float3(u * 1.3, p.y * 0.05, 7.0))) * smoothstep(0.3, 0.7, qyNoise(float3(u * 0.25, p.y * 0.015, 2.0)));      // 竖向水痕
    col = lerp(col, col * float3(0.6, 0.64, 0.66), streak * 0.7);
    float mossM = smoothstep(0.54, 0.74, qyFbm(p * 0.3 + 9.0)) * (0.2 + 0.8 * ledge + 0.3 * gap);
    col = lerp(col, qyL(float3(0.27, 0.36, 0.17)) * (0.6 + 0.8 * fine), mossM * 0.8);
    float lich = smoothstep(0.72, 0.82, qyNoise(p * 6.0 + r1 * 20.0)) * smoothstep(0.55, 0.7, qyFbm(p * 0.5 + 1.0)); col = lerp(col, qyL(float3(0.6, 0.55, 0.3)), lich * 0.55 * (1.0 - lod));
    col = lerp(col, qyL(float3(0.34, 0.27, 0.17)) * (0.8 + 0.4 * fine), ledge * (1.0 - mossM) * 0.55);
    s.alb = col; s.rough = lerp(0.92, 0.5, streak * 0.8); s.rough = lerp(s.rough, 0.96, mossM);
    s.h = ((r1 - 0.5) * 0.4 * smoothstep(0.0, 0.4, lf) + lf * 0.3 * r2 - gap * 0.18 - joint * 0.12 - fis * 0.05 - thin * 0.025) * (1.0 - lod * 0.7) + qyFbm(p * 0.9) * 0.45 + qyFbm(p * 3.3) * 0.08 + fine * 0.012; return s;
}

// ---- 24 河石: 圆润的花岗 / 青石大块: 细粒斑点 + 石英脉 + 隐约的层 + 锈黄风化斑(水线湿痕与青苔在 qyWet) ----
QS qyNatBoulder(float3 base, float3 p, float lw)
{
    QS s; s.metal = 0.0; s.emit = float3(0.0, 0.0, 0.0); float lod = smoothstep(0.03, 0.2, lw), fine = qyNoise(p * 23.0), sd = qyH2(floor(p.xz * 0.02) + 3.0);
    float grain = qyNoise(p * 55.0), spk = smoothstep(0.62, 0.8, qyNoise(p * 38.0 + 3.0));
    float3 col = base * (0.72 + 0.5 * qyFbm(p * 1.2 + sd * 30.0)) * (0.88 + 0.24 * grain);
    col = lerp(col, col * float3(1.25, 1.2, 1.1) + 0.02, spk * 0.5 * (1.0 - lod));
    float vein = smoothstep(0.03, 0.0, abs(qyFbm(p * 0.9 + 17.0) - 0.5) - 0.0) * (1.0 - lod); col = lerp(col, qyL(float3(0.78, 0.76, 0.7)), vein * 0.65);
    float lay = qyNoise(float3(p.x * 0.4 + p.z * 0.3, p.y * 3.5, 4.0)); col *= 0.85 + 0.3 * lay;
    col = lerp(col, col * float3(1.12, 0.94, 0.78), smoothstep(0.55, 0.75, qyFbm(p * 0.8 + 23.0)) * 0.5);      // 锈黄的风化斑
    s.alb = col; s.rough = 0.78 - 0.18 * smoothstep(0.5, 0.8, qyNoise(p * 3.0)); s.h = qyFbm(p * 5.0) * 0.012 + grain * 0.003 - vein * 0.006; return s;
}

// ---- 19..22 / 24 的统一入口(单种类使用) ----
QS qyNatKind(int k, float3 base, float3 p, float2 uv, float3 n, float lw)
{
    if (k == 19) return qyNatSlab(base, p, 0.5, _Blk.x, lw);
    if (k == 20) return qyNatDirt(base, p, 0.0, lw);
    if (k == 21) return qyNatPebble(p, lw);
    if (k == 22) return qyNatCliff(base, p, n, lw);
    return qyNatBoulder(base, p, lw);
}

// ---- 23 溪谷地表: 种类 5(山岩 + 平处长草)算完之后, 叠上 崖壁(陡处) / 石板路 / 土路 / 卵石滩。草和石头由 CPU 按同一份路 / 滩参数避开 ----
// 降成本(网页核显上地形着色器占主场景六成): 路 / 滩离镜头 > 60 米时只算颜色的平均(dist 由调用方给), 崖壁只在陡处算。
void qyNatGround(inout QS s, float3 p, float3 n, float lw)
{
    float flt = smoothstep(0.62, 0.86, n.y);
    float wall = 1.0 - smoothstep(0.42, 0.8, n.y);
    if (wall > 0.01) { QS c = qyNatCliff(qyL(float3(0.46, 0.41, 0.36)), p, n, lw); s.alb = lerp(s.alb, c.alb, wall); s.rough = lerp(s.rough, c.rough, wall); s.h = lerp(s.h, c.h, wall); }
    if (flt > 0.01)
    {      // 平处不要一片均匀的绿: 大片枯黄、斑驳的裸土、深色的湿洼
        float pz = qyFbm(float3(p.xz * 0.045, 13.0)), pz2 = qyFbm(float3(p.xz * 0.21, 21.0)), fn = qyNoise(p * 9.0);
        float dry = smoothstep(0.46, 0.66, pz) * flt, bare = smoothstep(0.56, 0.72, pz2 + (pz - 0.5) * 0.3) * flt, dark = smoothstep(0.6, 0.85, qyNoise(float3(p.xz * 0.09, 31.0))) * flt;
        s.alb = lerp(s.alb, s.alb * float3(1.5, 1.22, 0.6) + qyL(float3(0.07, 0.055, 0.0)), dry * 0.6);
        s.alb = lerp(s.alb, qyL(float3(0.36, 0.3, 0.22)) * (0.65 + 0.55 * fn), bare * 0.72); s.alb *= 1.0 - 0.3 * dark; s.h += bare * fn * 0.012;
    }
    float dS = 1e3, dD = 1e3, szS = 1.0; int rn = (int)(_QYRoadN + 0.5);
    for (int i = 0; i < 16; i++) { if (i >= rn) break; float d = qySegD(p.xz, _QYRoad[i]) - _QYRoadW[i].x; if (_QYRoadW[i].y < 0.5) { if (d < dS) { dS = d; szS = _QYRoadW[i].z; } } else dD = min(dD, d); }
    if (min(dS, dD) < 1.5)
    {
        float en = qyNoise(float3(p.xz * 1.3, 3.0)) - 0.5, en2 = qyNoise(float3(p.xz * 5.0, 8.0)) - 0.5;
        float mK = smoothstep(0.4, 0.0, dS + en * 0.2) * flt;      // 石板路两侧一圈土(压住草)
        if (mK > 0.01) { s.alb = lerp(s.alb, qyL(float3(0.3, 0.24, 0.16)) * (0.7 + 0.6 * qyNoise(p * 12.0)) * lerp(1.0, 0.7, smoothstep(0.5, 0.7, qyFbm(p * 0.8 + 4.0))), mK * 0.85); s.h = lerp(s.h, qyNoise(p * 8.0) * 0.02, mK); }
        float mD = smoothstep(0.12, -0.12, dD + en * 0.55 + en2 * 0.12) * flt;
        if (mD > 0.01) { QS d = qyNatDirt(qyL(float3(0.37, 0.29, 0.2)), p, smoothstep(-0.55, 0.05, dD + en * 0.3), lw); s.alb = lerp(s.alb, d.alb, mD); s.rough = lerp(s.rough, d.rough, mD); s.h = lerp(s.h, d.h, mD); }
        float mS = smoothstep(0.03, -0.03, dS + en * 0.1 + en2 * 0.04) * smoothstep(0.55, 0.8, n.y);
        if (mS > 0.01) { QS r = qyNatSlab(qyL(float3(0.4, 0.41, 0.4)), p, clamp(-dS / 0.8, 0.0, 1.0), szS, lw); s.alb = lerp(s.alb, r.alb, mS); s.rough = lerp(s.rough, r.rough, mS); s.h = lerp(s.h, r.h, mS); }
    }
    float mB = -1.0; int bn = (int)(_QYBeachN + 0.5);
    for (int k = 0; k < 4; k++) { if (k >= bn) break; float2 q = (p.xz - _QYBeach[k].xy) / _QYBeach[k].zw; mB = max(mB, 1.0 - length(q) + 0.25); }      // 先粗判(噪声幅度 ±0.25), 椭圆外不算噪声
    if (mB > -0.05)
    {
        mB = -1.0; float bnz = (qyFbm(float3(p.xz * 0.45, 7.0)) - 0.5) * 0.5;
        for (int k2 = 0; k2 < 4; k2++) { if (k2 >= bn) break; float2 q = (p.xz - _QYBeach[k2].xy) / _QYBeach[k2].zw; mB = max(mB, 1.0 - length(q) + bnz); }
        float mP = smoothstep(0.0, 0.18, mB) * smoothstep(0.5, 0.8, n.y);
        if (mP > 0.01) { QS b = qyNatPebble(p, lw); s.alb = lerp(s.alb, b.alb, mP); s.rough = lerp(s.rough, b.rough, mP); s.h = lerp(s.h, b.h, mP); }
    }
}
#endif
