// 青云 · 自然效果模块(流水 / 落叶 / 风场 / 草): 各场景页引用; 样板场景见 nature.js, 说明见 Docs/BUILD_KIT.md「自然效果」。
// 约定同 kit.js: 共享参数 uXxx ↔ Unity 全局 _QYXxx; 着色器函数 qyXxx / fxXxx 逐行可搬到 HLSL; CPU 侧每个小函数对应一个 C# 函数。
// 移植要点:
//  (1) 风场只有一个函数: GLSL 的 qyWind(wp) 与 JS 的 wind(x,z,t) 逐项相同(只用正弦, 不用哈希噪声 → CPU 与 GPU 算出的阵风锋面在同一位置)。
//      Unity: 放进 QYAtmo.hlsl(_QYWind / _QYWind2) + C# 的 QYWind.Sample(); 草、树叶、水面、水雾、落叶都只读它。
//  (2) 场景烘焙图 bake(): 两张 256² 的图(半浮点)。A = 俯视的颜色 + 遮挡物高度(水面反射与水面阴影沿光线在它上面步进, 不用反射相机);
//      B.r = 该处的水位, B.g = 地面 / 台面 / 水面的高度(GPU 飘落的叶落到哪), B.a = 水面高(没有水 = -100)。B.r(任何材质用它算「离水面多高」→ 水下卵石、水线上的湿痕 / 水渍 / 青苔)。Unity: 进场景时 C# 生成两张 RGBAHalf 贴图设成全局。
//      同一份网格数据在 CPU 上是 G.ground(x,z): 落叶落在哪(地面 / 台面 / 水面)、水往哪流, 都查它。
//  (3) 流水 = 沿河道中心线的带状网格 makeStream(): uv = (沿程米数, 横向米数), aFlow = (切向 xz, 流速, 水深)。流速按连续性 v = Q / (宽 × 深)。
//      着色器在 uv 空间做双相位流动(两套相位差半周期的噪声交替淡入淡出, 不拉伸); 石头按圆柱绕流的势流解改流向, 下游加尾涡。
//  (4) 落叶 Leaves: 实例化网格; 只有在空中 / 贴地滚 / 漂在水上的叶子逐帧在 CPU 上算(一帧几百片), 落定的不算(每 8 帧轮流查一次风够不够吹动)。
//      Unity: 一个 NativeArray + Graphics.RenderMeshInstanced(或一张合并网格的顶点流); update() 里各状态一段, 逐段对应。
//  (5) 树 tree(): 按分枝规则递归生成枝(limb)与叶(实例); 树冠叶 makeCanopy() 的抖动全在顶点着色器里。
//  (6) fxMat() = three 的标准材质 + 自定义顶点函数 fxVert(世界坐标直接给出); Unity 里对应一个 URP Lit 变体(顶点阶段调用同名函数)。
// 注意: 行尾注释后面不要再跟语句。
import { THREE, U, COMMON, limb, rnd, lerp, sstep, fbm2 } from './kit.js';

export const FAR_Y = -900;      // 实例化网格的物体原点放到地下很远: 后期的 AO 预渲染用替换材质画不出实例, 只会在原点画出一片基础几何
export const FXU = {
  uWind: { value: new THREE.Vector4(-0.72, -0.69, 2.0, 6.5) },      // 主风向 xz(单位向量), 基础风速 米/秒, 阵风追加风速
  uWind2: { value: new THREE.Vector4(7.0, 46.0, 0.5, 0) },      // 阵风锋面推进速度 米/秒, 锋面间距 米, 小涡偏转 弧度
  uFxMapA: { value: null }, uFxMapB: { value: null }, uFxBox: { value: new THREE.Vector4(0, 0, 1 / 128, 0.5) },      // 烘焙图: 中心 xz, 1/边长, uv 偏移
  uRockN: { value: 0 }, uRock: { value: Array.from({ length: 8 }, () => new THREE.Vector4()) },      // 水里的石头: x, z, 半径
  uFallA: { value: [new THREE.Vector4(0, 0, 1, 0), new THREE.Vector4(0, 0, 1, 0)] },      // 跌水落点: x, z, 影响半径, 强度
};
export function setWind(dx, dz, base, gust) { const l = Math.hypot(dx, dz); FXU.uWind.value.set(dx / l, dz / l, base, gust); }

export const FXG = /* glsl */`
uniform vec4 uWind, uWind2, uFxBox; uniform sampler2D uFxMapA, uFxMapB;
// 风场: 返回 (x 向风速, z 向风速, 阵风强度 0..1)。主风 + 一道道沿风向推进的阵风锋面(锋线左右弯曲) + 小涡(方向与强弱的局部摆动)
vec3 qyWindT(vec3 wp, float uTime){ vec2 dir = uWind.xy, crs = vec2(-dir.y, dir.x); float al = dot(wp.xz, dir) - uWind2.x * uTime, ac = dot(wp.xz, crs), kf = 6.2831853 / uWind2.y;
  float n = 0.5 + 0.31 * sin(al * kf + 1.7 * sin(ac * 0.045 + uTime * 0.05)) + 0.19 * sin(al * kf * 0.37 + 2.1 + 1.3 * sin(ac * 0.023 - 1.0));
  float g = smoothstep(0.58, 0.92, n);
  float ed = 0.5 * sin(wp.x * 0.37 + wp.z * 0.21 + uTime * 1.3) * sin(wp.z * 0.41 - wp.x * 0.19 - uTime * 0.9);
  float sp = uWind.z * (0.6 + 0.4 * n) + uWind.w * g, a = ed * uWind2.z * (1.0 + g);
  return vec3((dir * cos(a) + crs * sin(a)) * sp * (1.0 + 0.4 * ed), g); }
vec3 qyWind(vec3 wp){ return qyWindT(wp, uTime); }
// 与 kit.js SURF 里的 qyAerial 相同(这里的材质不带 SURF)
vec3 qyAerial(vec3 c, vec3 wp){ vec3 d = normalize(wp - cameraPosition); float a = qyFogAmt(cameraPosition, wp);
  vec3 T = pow(vec3(1.0 - a), vec3(0.88, 1.0, 1.2));
  vec3 sky = mix(mix(uSkyHor, uFogCol, 0.7), uFogScat, pow(clamp(dot(d, uSunDir), 0.0, 1.0), uFogScatPow));
  return c * T + sky * (1.0 - T); }
// 沿光线在烘焙的高度图上步进(步长逐步加大): 碰到遮挡物返回 (它的颜色, 1), 否则 0。水面反射岸、树、崖; 朝太阳方向走一次就是水面上的影子
vec4 fxTrace(vec3 p, vec3 d){ float t = 0.6; for (int i = 0; i < 9; i++) { vec3 q = p + d * t; vec4 m = texture2D(uFxMapA, (q.xz - uFxBox.xy) * uFxBox.z + uFxBox.w);
    if (m.a > q.y) return vec4(m.rgb, smoothstep(0.0, 0.5, m.a - q.y)); t *= 1.65; } return vec4(0.0); }
vec3 fxQrot(vec4 q, vec3 v){ return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }
`;
const W4 = [0, 0, 0];
/** 风场的 CPU 版, 与 qyWind 逐项相同。o = [x 向风速, z 向风速, 阵风强度]。 */
export function wind(x, z, t, o = W4) {
  const W = FXU.uWind.value, W2 = FXU.uWind2.value, dx = W.x, dz = W.y, al = x * dx + z * dz - W2.x * t, ac = -x * dz + z * dx, kf = 6.2831853 / W2.y;
  const n = .5 + .31 * Math.sin(al * kf + 1.7 * Math.sin(ac * .045 + t * .05)) + .19 * Math.sin(al * kf * .37 + 2.1 + 1.3 * Math.sin(ac * .023 - 1));
  const g = sstep(.58, .92, n), ed = .5 * Math.sin(x * .37 + z * .21 + t * 1.3) * Math.sin(z * .41 - x * .19 - t * .9);
  const sp = (W.z * (.6 + .4 * n) + W.w * g) * (1 + .4 * ed), a = ed * W2.z * (1 + g), c = Math.cos(a), s = Math.sin(a);
  o[0] = (dx * c - dz * s) * sp; o[1] = (dz * c + dx * s) * sp; o[2] = g; return o;
}

// ---------------- 材质: 标准材质 + 自定义顶点函数 ----------------
/** o.vhead(顶点声明) / o.vert(函数体: 写出世界坐标 P 与法线 Nn) / o.fhead / o.frag(改 diffuseColor、totalEmissiveRadiance, 可 discard) / o.noFlip(背面不翻法线)。 */
export function fxMat(o) {
  const m = new THREE.MeshStandardMaterial({ color: 0xffffff, roughness: o.rough ?? .8, metalness: 0, side: o.side ?? THREE.DoubleSide });
  const hook = (sh, depth) => {
    Object.assign(sh.uniforms, U, FXU, o.uniforms || {});
    sh.vertexShader = sh.vertexShader.replace('#include <common>', '#include <common>\n' + COMMON + FXG + 'varying vec3 vFxW;\n' + (o.vhead || '') + '\nvoid fxVert(out vec3 P, out vec3 Nn){' + o.vert + '}');
    if (depth) sh.vertexShader = sh.vertexShader.replace('#include <begin_vertex>', 'vec3 fxP, fxN; fxVert(fxP, fxN); vFxW = fxP; vec3 transformed = fxP - modelMatrix[3].xyz;');
    else {
      sh.vertexShader = sh.vertexShader.replace('#include <beginnormal_vertex>', 'vec3 fxP, fxN; fxVert(fxP, fxN); vFxW = fxP; vec3 objectNormal = fxN;').replace('#include <begin_vertex>', 'vec3 transformed = fxP - modelMatrix[3].xyz;');
      sh.fragmentShader = sh.fragmentShader.replace('#include <common>', '#include <common>\n' + COMMON + FXG + 'varying vec3 vFxW;\n' + (o.fhead || ''))
        .replace('#include <color_fragment>', '#include <color_fragment>\n' + (o.frag || ''))
        .replace('#include <emissivemap_fragment>', (o.noFlip ? 'normal *= faceDirection;\n' : '') + '#include <emissivemap_fragment>')
        .replace('#include <opaque_fragment>', '#include <opaque_fragment>\n gl_FragColor.rgb = qyAerial(gl_FragColor.rgb, vFxW);');
    }
  };
  m.onBeforeCompile = (sh) => hook(sh, false);
  const key = (o.vhead || '') + (o.vert || '') + (o.fhead || '') + (o.frag || '') + (o.noFlip ? 'n' : ''); m.customProgramCacheKey = () => key;      // three 按 onBeforeCompile 的源码判断能否共用着色器: 这里每个材质源码相同, 不加这行会共用别人的着色器(落叶整个画不出来)
  m.userData.depth = new THREE.MeshDepthMaterial({ depthPacking: THREE.RGBADepthPacking, side: THREE.DoubleSide }); m.userData.depth.onBeforeCompile = (sh) => hook(sh, true); m.userData.depth.customProgramCacheKey = () => 'd' + key;
  return m;
}
function instMesh(geo, attrs, count, mat, cast) {
  const g = new THREE.InstancedBufferGeometry(); g.index = geo.index; for (const k of ['position', 'normal', 'uv']) g.setAttribute(k, geo.attributes[k]);
  for (const k in attrs) g.setAttribute(k, attrs[k]); g.instanceCount = count;
  const m = new THREE.Mesh(g, mat); m.frustumCulled = false; m.position.y = FAR_Y; m.receiveShadow = true; m.castShadow = !!cast; if (cast && mat.userData.depth) m.customDepthMaterial = mat.userData.depth;
  return m;
}
const iattr = (arr, n) => new THREE.InstancedBufferAttribute(arr instanceof Float32Array ? arr : new Float32Array(arr), n);

/** 给 kit 的 surfMat 材质加「近水」效果(不改 kit): 水下河床卵石 pebble、水线上的湿痕与水渍、青苔 moss、雨后积水 puddle(水洼压平法线、近镜面)。 */
export function wetExt(m, o = {}) {
  const prev = m.onBeforeCompile, own = { uPuddle: { value: o.puddle ?? 0 }, uMoss: { value: o.moss ?? 1 }, uPebble: { value: o.pebble ?? 0 }, uLitter: { value: o.litter ?? 0 }, uLitA: { value: new THREE.Color(...(o.litA ?? [.62, .4, .06])) }, uLitB: { value: new THREE.Color(...(o.litB ?? [.5, .1, .03])) } };
  m.onBeforeCompile = (sh, r) => {
    prev(sh, r); Object.assign(sh.uniforms, FXU, own);
    sh.fragmentShader = sh.fragmentShader.replace('#include <common>', '#include <common>\nuniform sampler2D uFxMapB; uniform vec4 uFxBox; uniform sampler2D uFxMapA; uniform vec4 uWind; uniform float uPuddle, uMoss, uPebble, uLitter; uniform vec3 uLitA, uLitB;')
      .replace('#include <emissivemap_fragment>', /* glsl */`{ float lw0 = fwidth(vWp.x) + fwidth(vWp.z); float wl = texture2D(uFxMapB, (vWp.xz - uFxBox.xy) * uFxBox.z + uFxBox.w).r, hw = vWp.y - wl, nz = qyNoise(vWp * 3.1), up = normalize(vNw).y;
        if (wl > -50.0) {
          #ifdef QY_NAT
          vec3 peb = qyNatPebble(vWp, lw0).alb;      // 河床卵石(水下与水边的砾滩): 与种类 21 同一个函数
#else
          vec3 peb = mix(vec3(0.3, 0.27, 0.23), vec3(0.62, 0.59, 0.52), qyNoise(vWp * 9.0)) * (0.55 + 0.7 * qyNoise(vWp * 27.0));
#endif
          diffuseColor.rgb = mix(diffuseColor.rgb, peb, uPebble * smoothstep(0.38 + 0.2 * nz, 0.0, hw));
          float under = smoothstep(0.02, -0.03, hw), band = smoothstep(0.34 + 0.3 * nz, 0.0, hw);      // 湿痕: 水线以上一拃高都是深色、发亮
          float mark = smoothstep(0.07, 0.0, abs(hw - (0.38 + 0.3 * nz))) * (1.0 - under);      // 水渍: 高水位留下的一道浅色边
          float moss = uMoss * smoothstep(0.03, 0.18, hw) * smoothstep(1.3, 0.35, hw) * smoothstep(0.54, 0.7, qyFbm(vWp * 1.4) + (up - 0.5) * 0.3);      // 青苔: 水线上方、朝上的面
          diffuseColor.rgb = mix(diffuseColor.rgb, vec3(0.085, 0.14, 0.035) * (0.6 + 0.8 * nz), moss);
          diffuseColor.rgb *= mix(1.0, 0.48, band * (1.0 - 0.5 * moss)); diffuseColor.rgb = mix(diffuseColor.rgb, diffuseColor.rgb * 1.3 + 0.03, mark * 0.5);
          roughnessFactor = mix(roughnessFactor, 0.22, band * (1.0 - under) * (1.0 - moss)); }
        if (uLitter > 0.0 && up > 0.72 && hw > 0.04) {      // 地上的积叶: 写在地面着色器里(不摆模型)。密度 = 树冠下 + 下风处 + 顺风的落叶带 + 墙根 / 坎下; 近处是一片片叶形单元格, 远处淡成叶毯
          vec2 fuv = (vWp.xz - uFxBox.xy) * uFxBox.z + uFxBox.w, wdir = uWind.xy, wcr = vec2(-wdir.y, wdir.x);
          vec4 sA = texture2D(uFxMapA, fuv), sB = texture2D(uFxMapA, fuv - wdir * 3.5 * uFxBox.z), sC = texture2D(uFxMapA, fuv - wdir * 8.0 * uFxBox.z);      // 头顶 / 上风 3.5 米 / 上风 8 米处有没有树冠, 是什么树
          float hA = sA.a - vWp.y, hD = texture2D(uFxMapA, fuv + wdir * 0.7 * uFxBox.z).a - vWp.y, hU = texture2D(uFxMapA, fuv - wdir * 0.7 * uFxBox.z).a - vWp.y;
          float tA = smoothstep(2.5, 4.5, hA), tB = smoothstep(2.5, 4.5, sB.a - vWp.y), tC = smoothstep(2.5, 4.5, sC.a - vWp.y), tree = max(tA, 0.75 * tB), near = max(tree, 0.6 * tC);
          vec3 sp = (tA > 0.3 ? sA.rgb : (tB > 0.3 ? sB.rgb : (tC > 0.3 ? sC.rgb : uLitA * 0.75))) * 1.35;      // 落的是哪棵树的叶
          float edge = max(smoothstep(0.35, 0.7, hD) * smoothstep(4.0, 3.0, hD), 0.7 * smoothstep(0.35, 0.7, hU) * smoothstep(4.0, 3.0, hU));
          float row = smoothstep(0.56, 0.74, qyNoise(vec3(dot(vWp.xz, wcr) / 0.7 + 2.5 * qyNoise(vec3(vWp.xz * 0.13, 1.0)), dot(vWp.xz, wdir) / 9.0, 3.0)));      // 顺风方向成条的落叶带(约 0.7 × 9 米, 带扭曲)
          float dens = clamp(uLitter * (0.02 + 0.6 * tree + 0.8 * edge * (0.3 + 0.7 * near) + 0.55 * row * near), 0.0, 1.0), cov = 0.0; vec3 lit = vec3(0.0);
          for (int L = 0; L < 2; L++) { vec2 g = vWp.xz / 0.15 + float(L) * 17.37, id = floor(g) + float(L) * 31.0; float r1 = qyH2(id), r2 = qyH2(id * 1.7 + 3.1), r3 = qyH2(id * 2.3 + 7.7);
            if (r1 > dens) continue;
            vec2 c = fract(g) - 0.5 - (vec2(r2, r3) - 0.5) * 0.3; float an = r3 * 6.2831, cu = (c.x * cos(an) + c.y * sin(an)) / 0.33, cv = -c.x * sin(an) + c.y * cos(an);
            float wd2 = (0.13 + 0.07 * r2) * (1.0 - cu * cu) * (1.0 + 0.18 * sin(cu * 38.0) * step(r2, 0.33)), m = smoothstep(0.0, 0.03, wd2 - abs(cv)) * step(abs(cu), 1.0);      // 尖头的透镜形, 三分之一带锯齿
            vec3 col = mix(mix(sp, sp * vec3(1.15, 0.8, 0.7), r3), vec3(0.2, 0.12, 0.05), step(0.72, r1 / max(dens, 0.01)) * 0.8) * (0.55 + 0.8 * r2) * (1.0 - 0.35 * smoothstep(0.0, 0.05, abs(cv)) * r3);
            lit = mix(lit, col, m); cov = max(cov, m); }
          float far = smoothstep(0.008, 0.035, fwidth(vWp.x) + fwidth(vWp.z)); vec3 avg = sp * (0.5 + 0.5 * qyNoise(vec3(vWp.xz * 1.7, 6.0)));
          diffuseColor.rgb = mix(diffuseColor.rgb, diffuseColor.rgb * 0.5 + vec3(0.035, 0.022, 0.01), smoothstep(0.35, 0.9, dens));      // 底下压着的一层腐叶
          diffuseColor.rgb = mix(diffuseColor.rgb, mix(lit, avg, far), mix(cov, dens * 0.62, far)); roughnessFactor = mix(roughnessFactor, 0.8, cov); }
        if (uPuddle > 0.0 && up > 0.9) { float pn = qyFbm(vec3(vWp.xz * 0.3, 2.0)) + 0.06 * qyNoise(vec3(vWp.xz * 2.3, 5.0)), pd = smoothstep(0.56, 0.6, pn) * uPuddle, damp = smoothstep(0.48, 0.58, pn) * uPuddle;      // 雨后积水: 低洼处一汪水, 外圈一圈潮
          diffuseColor.rgb *= mix(1.0, 0.62, damp) * mix(1.0, 0.55, pd); roughnessFactor = mix(mix(roughnessFactor, 0.45, damp), 0.02, pd);
          normal = normalize(mix(normal, normalize((viewMatrix * vec4(0.0, 1.0, 0.0, 0.0)).xyz), pd)); } }
      #include <emissivemap_fragment>`);
  };
  return m;
}

// ---------------- 河道中心线 ----------------
/** 控制点 [x, z, 水面高, 半宽, 中心水深] → 每 step 米一个采样点 [x, z, y, hw, dp, 沿程 s, 切向 tx, tz]。平面走样条, 水面高在控制点之间缓入缓出(一潭一跌)。 */
export function makePath(pts, step = .5) {
  const P = [], n = pts.length, cr = (a, b, c, d, t) => .5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
  for (let i = 0; i < n - 1; i++) { const p0 = pts[Math.max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Math.min(n - 1, i + 2)], m = Math.max(1, Math.round(Math.hypot(p2[0] - p1[0], p2[1] - p1[1]) / step));
    for (let j = 0; j < m + (i == n - 2 ? 1 : 0); j++) { const t = j / m, e = t * t * (3 - 2 * t); P.push([cr(p0[0], p1[0], p2[0], p3[0], t), cr(p0[1], p1[1], p2[1], p3[1], t), lerp(p1[2], p2[2], e), lerp(p1[3], p2[3], e), lerp(p1[4], p2[4], e)]); } }
  let s = 0; for (let i = 0; i < P.length; i++) { const a = P[Math.max(0, i - 1)], b = P[Math.min(P.length - 1, i + 1)], tx = b[0] - a[0], tz = b[1] - a[1], l = Math.hypot(tx, tz); if (i) s += Math.hypot(P[i][0] - P[i - 1][0], P[i][1] - P[i - 1][1]); P[i].push(s, tx / l, tz / l); }
  return P;
}
/** 点 (x,z) 在中心线上的最近点: 该处的水面高 y / 半宽 hw / 水深 dp / 切向, 横向偏移 lat(左负右正), 距离 d; cap = 落在线的两端之外。 */
export function nearest(P, x, z) {
  let bi = 0, bd = 1e18; for (let i = 0; i < P.length; i++) { const dx = x - P[i][0], dz = z - P[i][1], d = dx * dx + dz * dz; if (d < bd) { bd = d; bi = i; } }
  const a = P[bi], al = (x - a[0]) * a[6] + (z - a[1]) * a[7]; let b = a, t = 0, cap = false;
  if (al >= 0) { if (bi < P.length - 1) { b = P[bi + 1]; t = Math.min(1, al / (b[5] - a[5])); } else cap = al > .25; }
  else if (bi > 0) { b = P[bi - 1]; t = Math.min(1, -al / (a[5] - b[5])); } else cap = al < -.25;
  const L = (k) => a[k] + (b[k] - a[k]) * t, px = L(0), pz = L(1), tx = L(6), tz = L(7);
  return { y: L(2), hw: L(3), dp: L(4), s: L(5), tx, tz, lat: (x - px) * -tz + (z - pz) * tx, d: Math.hypot(x - px, z - pz), cap };
}
/** 连续性: 流量 Q 不变, 断面小(窄 / 浅)处流得急。1.33 = 抛物线断面的面积系数 ×2。 */
export const flowSpeed = (hw, dp, Q) => Math.min(3.2, Math.max(.04, Q / (1.33 * hw * dp)));

// ---------------- 场景烘焙: 地面高 / 水位 / 流速的网格(CPU) + 两张贴图(GPU) ----------------
/** o: cx, cz, size(米), n(格数), hT(x,z), paths: [{P, Q, margin}], surfs: [{x0,x1,z0,z1,y}](台面、桥面、墙顶), blobs: [{x,y,z,r,ry,col}](树冠), colorAt(x,z,h,坡度)。 */
export function bake(o) {
  const n = o.n ?? 256, size = o.size ?? 128, cell = size / n, x0 = o.cx - size / 2, z0 = o.cz - size / 2;
  const G = { n, cell, x0, z0, h: new Float32Array(n * n), wl: new Float32Array(n * n), flx: new Float32Array(n * n), flz: new Float32Array(n * n), surfs: o.surfs || [], water: false, out: false, fx: 0, fz: 0, nx: 0, ny: 1, nz: 0 };
  const A = new Uint16Array(n * n * 4), B = new Uint16Array(n * n * 4), hf = THREE.DataUtils.toHalfFloat;
  for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) G.h[j * n + i] = o.hT(x0 + i * cell, z0 + j * cell);
  for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) {
    const k = j * n + i, x = x0 + i * cell, z = z0 + j * cell, h = G.h[k]; let wl = -100, wet = -100, best = 1e9;
    for (const p of o.paths) { const q = nearest(p.P, x, z); if (q.cap) continue; const e = q.d - q.hw;
      if (e < (p.margin ?? .6) && q.y > h) { wl = q.y; const sp = flowSpeed(q.hw, q.dp, p.Q) * (1 - .7 * Math.min(1, (q.lat / q.hw) ** 2)); G.flx[k] = q.tx * sp; G.flz[k] = q.tz * sp; }
      if (e < 6 && e < best && q.y > h - 2.5) { best = e; wet = q.y; } }
    G.wl[k] = wl;
    const i1 = Math.min(n - 1, i + 1), j1 = Math.min(n - 1, j + 1), sl = Math.hypot(G.h[j * n + i1] - h, G.h[j1 * n + i] - h) / cell; let top = Math.max(h, wl), col = o.colorAt(x, z, h, sl);
    for (const s of G.surfs) if (x > s.x0 && x < s.x1 && z > s.z0 && z < s.z1 && s.y > top) { top = s.y; col = s.col ?? [.3, .29, .27]; }
    const gt = top;
    for (const b of o.blobs || []) { const d = Math.hypot(x - b.x, z - b.z) / b.r; if (d < 1) { const y = b.y + Math.sqrt(1 - d * d) * b.ry; if (y > top) { top = y; col = b.col; } } }
    A[k * 4] = hf(col[0]); A[k * 4 + 1] = hf(col[1]); A[k * 4 + 2] = hf(col[2]); A[k * 4 + 3] = hf(top); B[k * 4] = hf(wet); B[k * 4 + 1] = hf(gt); B[k * 4 + 2] = hf(0); B[k * 4 + 3] = hf(wl);
  }
  const tex = (d) => { const t = new THREE.DataTexture(d, n, n, THREE.RGBAFormat, THREE.HalfFloatType); t.magFilter = t.minFilter = THREE.LinearFilter; t.needsUpdate = true; return t; };
  FXU.uFxMapA.value = tex(A); FXU.uFxMapB.value = tex(B); FXU.uFxBox.value.set(x0, z0, 1 / size, .5 / n);
  /** 地形高(双线性, 与地形网格同一套格点)。 */
  G.terrain = (x, z) => { const fx = Math.min(n - 1.001, Math.max(0, (x - x0) / cell)), fz = Math.min(n - 1.001, Math.max(0, (z - z0) / cell)), ix = Math.floor(fx), iz = Math.floor(fz), k = iz * n + ix, u = fx - ix, v = fz - iz;
    const a = G.h[k], b = G.h[k + 1], c = G.h[k + n], d = G.h[k + n + 1]; G.nx = -((b - a) * (1 - v) + (d - c) * v) / cell; G.nz = -((c - a) * (1 - u) + (d - b) * u) / cell; G._k = (v > .5 ? k + n : k) + (u > .5 ? 1 : 0);
    return (a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v; };
  /** 从高度 yFrom 往下落, 落在哪: 返回高度; 之后读 G.water(是不是水面)、G.fx/fz(水流速度)、G.nx/ny/nz(地面法线)、G.out(出了范围)。 */
  G.ground = (x, z, yFrom) => {
    G.out = x < x0 + 1 || z < z0 + 1 || x > x0 + size - 1 || z > z0 + size - 1; let y = G.terrain(x, z); const k = G._k, l = 1 / Math.hypot(G.nx, 1, G.nz); G.nx *= l; G.nz *= l; G.ny = l;
    for (const s of G.surfs) if (x > s.x0 && x < s.x1 && z > s.z0 && z < s.z1 && s.y <= yFrom + .3 && s.y > y) { y = s.y; G.nx = 0; G.ny = 1; G.nz = 0; }
    G.water = G.wl[k] > y; if (G.water) { G.fx = G.flx[k]; G.fz = G.flz[k]; return G.wl[k]; }
    return y; };
  return G;
}

// ---------------- 流水 ----------------
const WATER_VS = 'attribute vec4 aFlow; varying vec3 vWp; varying vec2 vUv; varying vec4 vFlow; void main(){ vec4 w = modelMatrix * vec4(position, 1.0); vWp = w.xyz; vUv = uv; vFlow = aFlow; gl_Position = projectionMatrix * viewMatrix * w; }';
const WATER_FS = COMMON + FXG + /* glsl */`
varying vec3 vWp; varying vec2 vUv; varying vec4 vFlow;
uniform vec4 uRock[8], uFallA[2]; uniform int uRockN; uniform vec3 uWaterDeep, uWaterShal; uniform float uFlowT;
float fxWave(vec2 q){ return qyNoise(vec3(q.x * 0.8, q.y * 2.4, 1.0)) * 0.6 + qyNoise(vec3(q.x * 2.1 + 5.0, q.y * 5.3, 4.0)) * 0.4; }      // 顺流方向拉长的波纹
float fxFoamN(vec2 q){ return qyNoise(vec3(q.x * 1.6, q.y * 4.5, 9.0)) * 0.6 + qyNoise(vec3(q.x * 5.0, q.y * 11.0, 2.0)) * 0.4; }
void main(){
  vec2 T = normalize(vFlow.xy), Nv = vec2(-T.y, T.x); float dep = vFlow.w, wake = 0.0, pillow = 0.0; vec2 vel = T * vFlow.z;
  for (int i = 0; i < 8; i++) { if (i >= uRockN) break; vec2 d = vWp.xz - uRock[i].xy; float R = uRock[i].z, r = max(length(d), 1e-3);
    if (r < R * 6.0) { vec2 dh = d / r; float kk = min(R * R / (r * r), 1.0) * smoothstep(6.0, 3.0, r / R);
      vel -= kk * (2.0 * dot(vel, dh) * dh - vel);      // 圆柱绕流(势流): 迎水面驻点流速为 0, 两侧加速到 2 倍
      float al = dot(d, T), si = dot(d, Nv);
      wake = max(wake, step(0.0, al) * exp(-max(al, 0.0) / (5.0 * R)) * smoothstep(R * 1.25, R * 0.3, abs(si)) * smoothstep(R * 0.8, R * 1.1, r));      // 石后的尾涡带
      pillow = max(pillow, smoothstep(R * 1.45, R * 1.05, r) * smoothstep(0.3, -0.5, al / R)); } }      // 迎水面壅起的水枕
  vel *= 1.0 - 0.8 * wake; float spd = length(vel); vec2 adv = vec2(dot(vel, T), dot(vel, Nv)) * uFlowT;
  float ph = uTime / uFlowT, p0 = fract(ph), p1 = fract(ph + 0.5), w0 = 1.0 - abs(2.0 * p0 - 1.0), w1 = 1.0 - w0;      // 双相位: 一套快要拉坏时已经淡出, 另一套接上
  vec2 q0 = vUv - adv * (p0 - 0.5), q1 = vUv - adv * (p1 - 0.5) + 3.7;
  vec3 wv = qyWind(vWp); vec2 wd = uWind.xy, wc = vec2(-wd.y, wd.x);
  float still = 1.0 - smoothstep(0.15, 1.2, spd), fAmp = 0.01 + 0.06 * smoothstep(0.1, 2.4, spd) + 0.05 * wake, rAmp = (0.003 + 0.03 * wv.z) * still;
  const float e = 0.07; float h[3];
  for (int k = 0; k < 3; k++) { vec2 o = k == 1 ? vec2(e, 0.0) : (k == 2 ? vec2(0.0, e) : vec2(0.0)); vec2 ou = vec2(dot(o, T), dot(o, Nv)), pw = vWp.xz + o;
    float hh = (fxWave(q0 + ou) * w0 + fxWave(q1 + ou) * w1) * fAmp;
    hh += qyNoise(vec3(dot(pw, wd) * 6.0 - uTime * 3.0, dot(pw, wc) * 2.2, uTime * 0.4)) * rAmp + qyNoise(vec3(pw * 3.0 + 9.0, uTime * 0.5)) * 0.004 * still;      // 风吹皱: 波峰线垂直于风向, 阵风到时加深
    for (int f = 0; f < 2; f++) { float rr = length(pw - uFallA[f].xy); hh += sin(rr * 6.0 - uTime * 8.0) * exp(-rr / uFallA[f].z) * uFallA[f].w * 0.02; }      // 跌水处向外扩散的同心涟漪
    h[k] = hh; }
  vec3 n = normalize(vec3((h[0] - h[1]) / e, 1.0, (h[0] - h[2]) / e));
  float far = smoothstep(12.0, 70.0, length(cameraPosition - vWp));      // 远处细波看不清(相当于更粗糙): 镜面反射弱、地平线的天光压暗(涧里水平方向反射的是崖与树), 否则远看一片灰白
  vec3 V = normalize(cameraPosition - vWp); float fres = (0.02 + 0.98 * pow(1.0 - clamp(dot(n, V), 0.0, 1.0), 5.0)) * (1.0 - 0.45 * far);
  vec3 Rf = reflect(-V, n); Rf.y = abs(Rf.y) + 0.03; Rf = normalize(Rf);
  vec3 sky = mix(uSkyHor * (1.0 - 0.4 * far), uSkyTop, pow(clamp(Rf.y, 0.0, 1.0), 0.55)) + uSunCol * pow(max(dot(Rf, uSunDir), 0.0), 40.0) * 0.25;
  vec4 hit = fxTrace(vWp, Rf); vec3 refl = mix(sky, hit.rgb, hit.a);
  float sh = 1.0 - fxTrace(vWp + vec3(0.0, 0.05, 0.0), uSunDir).a * 0.85;
  vec3 amb = mix(uSkyHor, uSkyTop, 0.4) * 0.5, lit = amb + uSunCol * sh * 0.75;
  vec3 body = mix(uWaterShal, uWaterDeep, 1.0 - exp(-dep * 1.3)) * lit;      // 浅处透出河床, 深处发青
  float aB = 1.0 - exp(-max(dep, 0.0) * 2.6);
  vec3 c = mix(body, refl, fres); float a = mix(aB, 1.0, fres);
  c += uSunCol * pow(max(dot(Rf, uSunDir), 0.0), 500.0) * 8.0 * sh;      // 日光碎金
  float fn = fxFoamN(q0) * w0 + fxFoamN(q1) * w1, fa = smoothstep(0.12, 0.0, dep) * (0.3 + 0.7 * smoothstep(0.1, 1.0, spd));      // 岸边泡沫线
  fa = max(fa, smoothstep(1.2, 2.8, spd) * 0.85); fa = max(fa, max(wake * 0.9, pillow));      // 急流白水 / 尾涡 / 水枕
  for (int f = 0; f < 2; f++) fa = max(fa, smoothstep(uFallA[f].z * 0.9, 0.0, length(vWp.xz - uFallA[f].xy)) * uFallA[f].w);      // 跌水处的白沫
  float foam = smoothstep(0.0, 0.22, fa - (1.0 - fn) * 0.9);
  c = mix(c, vec3(0.9, 0.94, 0.96) * (amb * 1.3 + uSunCol * sh * 0.55), foam); a = max(a, foam * 0.96);
  a *= smoothstep(0.0, 0.025, dep);
  gl_FragColor = vec4(qyAerial(c, vWp), a); }`;
export const waterMat = new THREE.ShaderMaterial({ uniforms: Object.assign({}, U, FXU, { uWaterDeep: { value: new THREE.Color(0.012, 0.075, 0.07) }, uWaterShal: { value: new THREE.Color(0.1, 0.2, 0.15) }, uFlowT: { value: 0.9 } }),
  vertexShader: WATER_VS, fragmentShader: WATER_FS, transparent: true, depthWrite: false });
/** 一条水带。P = makePath 的结果; o.hT 给了就按地形算水深, 否则 o.depth(定值, 石渠); o.speed 定值或按连续性(o.Q); o.margin 水带比河道两侧各多出多少(盖住岸线)。 */
export function makeStream(P, o = {}) {
  const nc = o.nc ?? 16, mg = o.margin ?? .6, pos = [], uv = [], fl = [], idx = [];
  for (let i = 0; i < P.length; i++) { const a = P[i];
    for (let j = 0; j <= nc; j++) { const t = j / nc * 2 - 1, L = t * (a[3] + mg), x = a[0] - a[7] * L, z = a[1] + a[6] * L, tn = Math.min(1, Math.abs(L) / a[3]);
      pos.push(x, a[2], z); uv.push(a[5], L); fl.push(a[6], a[7], (o.speed ?? flowSpeed(a[3], a[4], o.Q)) * (1 - .7 * tn * tn), o.hT ? a[2] - o.hT(x, z) : o.depth); }
    if (i) for (let j = 0; j < nc; j++) { const p = (i - 1) * (nc + 1) + j, q = p + nc + 1; idx.push(p, p + 1, q, p + 1, q + 1, q); } }
  const g = new THREE.BufferGeometry(); g.setIndex(idx); g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setAttribute('aFlow', new THREE.Float32BufferAttribute(fl, 4)); g.computeVertexNormals();      // 法线只给后期的 AO 预渲染用(没有法线它会把水面当成全遮蔽, 整条溪发黑)
  const m = new THREE.Mesh(g, waterMat); m.renderOrder = 2; return m;
}

// ---------------- 瀑布: 水帘 + 飞溅的水珠 + 水雾 ----------------
const GRAV = 9.8;
/** 水帘: 从 (x,y,z) 以水平初速 v0 沿 (dx,dz) 冲出, 落差 H。网格按「下落时间」均匀分段 → 花纹按时间平移, 越往下拉得越长(= 加速)。 */
export function makeFall(o) {
  const Tf = Math.sqrt(2 * o.H / GRAV), nu = 20, nv = 36, pos = [], uv = [], ed = [], idx = [], lx = -o.dz, lz = o.dx;
  for (let j = 0; j <= nv; j++) for (let i = 0; i <= nu; i++) { const tau = Tf * j / nv, a = i / nu * 2 - 1, hw = o.w / 2 * (1 + .3 * tau / Tf);
    pos.push(o.x + lx * a * hw + o.dx * o.v0 * tau, o.y - GRAV / 2 * tau * tau, o.z + lz * a * hw + o.dz * o.v0 * tau); uv.push(a * hw, tau); ed.push(1 - Math.abs(a)); }
  for (let j = 0; j < nv; j++) for (let i = 0; i < nu; i++) { const p = j * (nu + 1) + i, q = p + nu + 1; idx.push(p, q, p + 1, p + 1, q, q + 1); }
  const g = new THREE.BufferGeometry(); g.setIndex(idx); g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setAttribute('aE', new THREE.Float32BufferAttribute(ed, 1)); g.computeVertexNormals();
  const mat = new THREE.ShaderMaterial({ uniforms: Object.assign({}, U, FXU, { uSeed: { value: o.seed ?? 0 }, uTf: { value: Tf }, uDens: { value: o.dens ?? 1 } }), transparent: true, depthWrite: false, side: THREE.DoubleSide,
    vertexShader: 'attribute float aE; varying vec3 vWp; varying vec2 vUv; varying float vE; void main(){ vec4 w = modelMatrix * vec4(position, 1.0); vWp = w.xyz; vUv = uv; vE = aE; gl_Position = projectionMatrix * viewMatrix * w; }',
    fragmentShader: COMMON + FXG + /* glsl */`varying vec3 vWp; varying vec2 vUv; varying float vE; uniform float uSeed, uTf, uDens;
    void main(){ float sx = vUv.x * 3.2 + uSeed, adv = vUv.y - uTime, k = vUv.y / uTf;
      float n1 = qyNoise(vec3(sx, adv * 1.5, 2.0 + uSeed)), n2 = qyNoise(vec3(sx * 3.1, adv * 3.2 + n1, 7.0)), n3 = qyNoise(vec3(sx * 9.0, adv * 7.0, 3.0));      // 分缕: 横向三档粗细, 竖向随下落时间平移
      float dens = n1 * 0.5 + n2 * 0.32 + n3 * 0.18, thick = smoothstep(0.0, 0.45, vE + (n2 - 0.5) * 0.5 * (0.3 + k));      // 两侧边缘破碎
      float thr = mix(0.16, 0.5, k) / uDens, a = smoothstep(thr, thr + 0.22, dens * thick + 0.2 * thick * (1.0 - k)) * smoothstep(0.0, 0.04, vUv.y);      // 越往下越碎
      float sh = 1.0 - fxTrace(vWp, uSunDir).a * 0.7; vec3 amb = mix(uSkyHor, uSkyTop, 0.4) * 0.55;
      vec3 c = mix(vec3(0.42, 0.56, 0.58), vec3(0.93, 0.96, 1.0), smoothstep(0.38, 0.72, dens + 0.25 * k)) * (amb * 1.25 + uSunCol * sh * 0.5);
      gl_FragColor = vec4(qyAerial(c, vWp), a * 0.92); }` });
  const m = new THREE.Mesh(g, mat); m.renderOrder = 3; m.userData.Tf = Tf; return m;
}
/** 水珠: 一部分跟着水帘边缘抛落, 一部分从落点溅起(都是抛物线, 位置由时间直接算出)。 */
export function makeSpray(o) {
  const n = o.max, r = new Float32Array(n * 4); for (let i = 0; i < n * 4; i++) r[i] = Math.random();
  const Tf = Math.sqrt(2 * o.H / GRAV), mat = new THREE.ShaderMaterial({ uniforms: Object.assign({}, U, FXU, { uA: { value: new THREE.Vector4(o.x, o.y, o.z, o.v0) }, uB: { value: new THREE.Vector4(o.dx, o.dz, o.w, Tf) } }), transparent: true, depthWrite: false,
    vertexShader: COMMON + FXG + /* glsl */`attribute vec4 aRnd; uniform vec4 uA, uB; varying vec2 vUv; varying float vA;
    void main(){ vUv = uv; vec2 dir = uB.xy, lat = vec2(-dir.y, dir.x); vec3 c; float sz;
      if (aRnd.x < 0.55) { float tau = fract(aRnd.w + uTime / (uB.w * 1.05)) * uB.w * 1.05, a = (aRnd.y * 2.0 - 1.0); a = sign(a) * pow(abs(a), 0.4);      // 水帘两侧甩出去的
        vec2 h = lat * (a * uB.z * 0.5 + (a * 0.9 + aRnd.z - 0.5) * tau) + dir * (uA.w * (1.0 + 0.35 * aRnd.z)) * tau; c = vec3(uA.x + h.x, uA.y - 4.9 * tau * tau, uA.z + h.y); vA = smoothstep(0.0, 0.3, tau) * 0.8; sz = 0.035 + 0.05 * aRnd.z; }
      else { float vy = 2.0 + 4.5 * aRnd.y, T = 2.0 * vy / 9.8, lt = fract(aRnd.w + uTime / T) * T, an = aRnd.z * 6.2831; vec2 o2 = dir * (uA.w * uB.w) + lat * ((aRnd.x - 0.775) * 4.4 * uB.z * 0.5);      // 落点溅起的
        vec2 h = o2 + vec2(cos(an), sin(an)) * (0.4 + 1.6 * aRnd.x) * lt; c = vec3(uA.x + h.x, uA.y - 4.9 * uB.w * uB.w + vy * lt - 4.9 * lt * lt, uA.z + h.y); vA = 0.75 * (1.0 - lt / T); sz = 0.03 + 0.05 * aRnd.y; }
      vec4 mv = viewMatrix * vec4(c, 1.0); mv.xy += position.xy * sz; gl_Position = projectionMatrix * mv; }`,
    fragmentShader: COMMON + 'varying vec2 vUv; varying float vA; void main(){ float d = length(vUv - 0.5) * 2.0; if (d > 1.0) discard; gl_FragColor = vec4((mix(uSkyHor, uSkyTop, 0.4) * 0.7 + uSunCol * 0.45), vA * (1.0 - d * d)); }' });
  const m = instMesh(new THREE.PlaneGeometry(1, 1), { aRnd: iattr(r, 4) }, n, mat); m.renderOrder = 4; return m;
}
/** 水雾: 落点处一团团升起、被风带走的软片(朝向相机)。 */
export function makeMist(o) {
  const n = o.max, r = new Float32Array(n * 4); for (let i = 0; i < n * 4; i++) r[i] = Math.random();
  const mat = new THREE.ShaderMaterial({ uniforms: Object.assign({}, U, FXU, { uA: { value: new THREE.Vector4(o.x, o.y, o.z, o.r) } }), transparent: true, depthWrite: false,
    vertexShader: COMMON + FXG + /* glsl */`attribute vec4 aRnd; uniform vec4 uA; varying vec2 vUv; varying float vA; varying float vS;
    void main(){ vUv = uv; vS = aRnd.w * 37.0; float life = fract(aRnd.w + uTime * (0.1 + 0.08 * aRnd.x)), an = aRnd.y * 6.2831; vec3 wv = qyWind(uA.xyz);
      vec3 c = uA.xyz + vec3(cos(an), 0.0, sin(an)) * uA.w * (0.2 + 0.8 * aRnd.z) * (0.5 + life); c.y += 0.3 + life * (2.0 + 3.5 * aRnd.x); c.xz += wv.xy * life * life * 1.6;      // 升起, 再被风带走
      vA = sin(3.14159 * life) * (0.5 + 0.5 * aRnd.z); float sz = uA.w * (1.2 + 2.2 * life);
      vec4 mv = viewMatrix * vec4(c, 1.0); mv.xy += position.xy * sz; gl_Position = projectionMatrix * mv; }`,
    fragmentShader: COMMON + /* glsl */`varying vec2 vUv; varying float vA; varying float vS;
    void main(){ vec2 q = vUv - 0.5; float d = length(q) * 2.0, nz = qyNoise(vec3(q * 3.0 + vS, uTime * 0.25 + vS)); float a = smoothstep(1.0, 0.1, d + (nz - 0.5) * 0.9) * vA * 0.16;
      gl_FragColor = vec4((mix(uSkyHor, uSkyTop, 0.3) * 0.75 + uSunCol * 0.35), a); }` });
  const m = instMesh(new THREE.PlaneGeometry(1, 1), { aRnd: iattr(r, 4) }, n, mat); m.renderOrder = 5; return m;
}

// ---------------- 叶片几何(xz 平面, +z 是叶尖方向, 原点在叶柄基部) ----------------
function fanGeo(outline, cz, stalk) {      // 以 (0, cz) 为心的扇形三角 + 一根叶柄
  const v = [0, 0, cz], idx = []; for (const [a, r] of outline) v.push(Math.sin(a) * r, 0, cz + Math.cos(a) * r);
  for (let i = 1; i < outline.length; i++) idx.push(0, i, i + 1);
  const b = v.length / 3; v.push(-.02, 0, 0, .02, 0, 0, .02, 0, stalk, -.02, 0, stalk); idx.push(b, b + 1, b + 2, b, b + 2, b + 3);
  const g = new THREE.BufferGeometry(), uv = [], nr = []; for (let i = 0; i < v.length; i += 3) { uv.push(v[i] + .5, v[i + 2]); nr.push(0, 1, 0); }
  g.setIndex(idx); g.setAttribute('position', new THREE.Float32BufferAttribute(v, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(nr, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); return g;
}
/** 银杏叶: 扇形, 顶端中间一道缺刻, 长叶柄。 */
export function ginkgoGeo() { const o = []; for (let i = 0; i <= 10; i++) { const a = (i / 10 * 2 - 1) * 1.12; o.push([a, i == 5 ? .7 : (1 - .06 * Math.abs(i - 5) / 5) * (i % 2 ? 1 : .96)]); } return fanGeo(o, .45, .5); }
/** 枫叶: 掌状五裂(裂片尖 / 裂口交替), 叶柄。 */
export function mapleGeo() { const o = [], L = [[0, .85], [.42, .36], [.9, .74], [1.3, .3], [1.85, .52], [2.4, .2], [3.14159, .16]]; for (let i = L.length - 1; i > 0; i--) o.push([-L[i][0], L[i][1]]); for (const p of L) o.push(p); return fanGeo(o, .62, .5); }
/** 花瓣: 一片椭圆(落花用)。 */
export function petalGeo() { const o = []; for (let i = 0; i <= 8; i++) { const a = (i / 8 * 2 - 1) * 3.14159; o.push([a, .34 + .16 * Math.cos(a)]); } return fanGeo(o, .5, .12); }
const LEAF_FRAG = 'float lv = 0.72 + 0.28 * smoothstep(0.0, 1.2, vUvL.y); diffuseColor.rgb = vCol * lv; totalEmissiveRadiance += vCol * uSunCol * (0.04 + 0.26 * pow(max(dot(normalize(vFxW - cameraPosition), uSunDir), 0.0), 2.0)) * vAo;';

// ---------------- 树: 按分枝规则生成枝与叶 ----------------
const vadd = (a, b, s = 1) => [a[0] + b[0] * s, a[1] + b[1] * s, a[2] + b[2] * s], vdot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const vnorm = (v) => { const l = Math.hypot(v[0], v[1], v[2]) || 1; return [v[0] / l, v[1] / l, v[2] / l]; };
const vcross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
/** 与 d 夹角 el、绕 d 转 az 的方向(az = 0 / π 是水平的左右两侧)。 */
function vAround(d, az, el) { const u = vnorm(vcross(d, Math.abs(d[1]) > .95 ? [1, 0, 0] : [0, 1, 0])), w = vcross(d, u), c = Math.cos(el), s = Math.sin(el), ca = Math.cos(az) * s, sa = Math.sin(az) * s;
  return vnorm([d[0] * c + u[0] * ca + w[0] * sa, d[1] * c + u[1] * ca + w[1] * sa, d[2] * c + u[2] * ca + w[2] * sa]); }
export const newLeafSet = () => ({ base: [], tip: [], nrm: [], ctr: [], spawn: [], blobs: [] });
/** 一棵树。kind: 'ginkgo' 银杏(中央主干直通到顶, 主枝螺旋着生、斜向上, 叶成簇长在短枝上) / 'maple' 枫(主干低处分叉成几根大枝, 逐级二叉, 小枝上叶对生、叶面平展成层)。
 *  枝进 kit 的 parts('barkG' / 'barkM'); 叶记进 L(之后 makeCanopy)。dens = 叶的疏密。 */
export function tree(kind, x, y, z, H, L, dens = 1) {
  const G = kind == 'ginkgo', r0 = H * (G ? .028 : .036), ctr = [x, y + H * (G ? .6 : .7), z], cR = H * (G ? .36 : .5), sz = G ? .25 : .3, key = G ? 'barkG' : 'barkM'; let cnt = 0;
  const leaf = (p, tip, nr, s) => { nr = vnorm(vadd(nr, tip, -vdot(nr, tip))); const dc = Math.hypot(p[0] - ctr[0], (p[1] - ctr[1]) * (G ? .55 : 1), p[2] - ctr[2]) / cR;
    L.base.push(p[0], p[1], p[2], s); L.tip.push(tip[0], tip[1], tip[2], rnd()); L.nrm.push(nr[0], nr[1], nr[2], sstep(.15, 1, (p[1] - y) / H)); L.ctr.push(ctr[0], ctr[1], ctr[2], .3 + .7 * sstep(.2, .95, dc));
    if (cnt++ % 5 == 0) L.spawn.push(p[0], p[1], p[2]); };
  const branch = (a, d, len, rad, lv) => {      // 一根枝: 分段生长(向光的趋性 + 抖动)
    const n = lv == 0 ? 8 : (lv == 1 ? 5 : 3), pts = [a], dirs = [d], trop = lv == 0 ? 0 : (G ? .1 : (lv < 3 ? .12 : -.05)), jit = lv == 0 ? .05 : .16, tp = lv == 0 ? (G ? .8 : .35) : .7;
    for (let i = 0; i < n; i++) { d = vnorm([d[0] + (rnd() - .5) * jit, d[1] + trop + (rnd() - .5) * jit * .5, d[2] + (rnd() - .5) * jit]); const b = vadd(pts[i], d, len / n);
      limb(key, pts[i], b, rad * (1 - tp * i / n), rad * (1 - tp * (i + 1) / n), lv == 0 ? 9 : (lv == 1 ? 6 : 4)); pts.push(b); dirs.push(d); }
    return { at(t) { const f = Math.min(.9999, t) * n, i = Math.floor(f); return [vadd(pts[i], vadd(pts[i + 1], pts[i], -1), f - i), dirs[i + 1], rad * (1 - tp * t)]; } };
  };
  if (G) {
    const cluster = (p, bd) => { const s = vnorm(vadd(vAround(bd, rnd() * 6.28, 1.35), [0, 1, 0], .6)), nL = 4 + Math.floor(rnd() * 3);      // 短枝: 一簇 4~6 片扇形叶, 叶柄外展下垂
      for (let i = 0; i < nL; i++) { const tip = vAround(s, i / nL * 6.28 + rnd(), .9 + rnd() * .4); tip[1] -= .3; leaf(vadd(p, s, .04), vnorm(tip), vadd(s, [0, 1, 0], .7), sz * (.8 + .4 * rnd())); } };
    const leafy = (b, len, t0) => { const st = .1 / dens; for (let s = t0 * len; s < len; s += st * (.7 + .6 * rnd())) { const [p, d] = b.at(s / len); cluster(p, d); } };
    const tr = branch([x, y, z], [0, 1, 0], H, r0, 0), nS = Math.round(H * 1.7);
    for (let i = 0; i < nS; i++) { const t = .26 + .7 * i / (nS - 1), [p, , r] = tr.at(t);      // 主枝: 沿主干螺旋着生(137.5°), 下部平展, 上部斜升
      const len = H * (.1 + .3 * Math.pow(1 - t, .8)) * (.8 + .4 * rnd()), b = branch(p, vAround([0, 1, 0], i * 2.39996 + rnd() * .5, lerp(1.15, .5, t)), len, Math.max(.02, r * .42), 1); leafy(b, len, .12);
      for (let k = 0; k < 4; k++) { const tt = .25 + .18 * k + rnd() * .08, [q, bd, br] = b.at(tt), sl = len * (1 - tt) * (.55 + .3 * rnd()); if (sl < .35) continue;
        leafy(branch(q, vAround(bd, (k % 2 ? 0 : 3.14159) + (rnd() - .5), .75), sl, br * .5, 2), sl, 0); } }
    const top = tr.at(1)[0]; for (let i = 0; i < 6; i++) cluster(top, [0, 1, 0]);
  } else {
    const twig = (p, bd) => { const td = vAround(bd, rnd() * 6.28, 1 + rnd() * .4); td[1] = td[1] * .4 - .05; const d = vnorm(td), tl = .3 + .25 * rnd(), e = vadd(p, d, tl), side = vnorm(vcross(d, [0, 1, 0])); limb(key, p, e, .012, .006, 3);
      for (let i = 0; i < 3; i++) { const q = vadd(p, d, tl * (.35 + .3 * i)), ax = i % 2 ? [0, 1, 0] : side;      // 交互对生: 每节一对, 相邻两节互相垂直; 叶面朝上
        for (const s of [-1, 1]) leaf(q, vnorm([d[0] * .5 + ax[0] * s + (rnd() - .5) * .3, d[1] * .5 + ax[1] * s * .5 - .35, d[2] * .5 + ax[2] * s + (rnd() - .5) * .3]), [(rnd() - .5) * .5, 1, (rnd() - .5) * .5], sz * (.75 + .5 * rnd())); }
      leaf(e, vnorm([d[0], d[1] - .3, d[2]]), [0, 1, 0], sz); };
    const leafy = (b, len) => { const st = .2 / dens; for (let s = st; s < len; s += st * (.7 + .6 * rnd())) { const [p, d] = b.at(s / len); twig(p, d); } };
    const fork = (p, d, len, rad, lv) => { const b = branch(p, d, len, rad, lv); if (lv >= 3) leafy(b, len); if (lv >= 5 || len < .45) return;
      const [e, ed, er] = b.at(1), az = rnd() * 6.28, nk = lv == 1 && rnd() < .4 ? 3 : 2;
      for (let k = 0; k < nk; k++) fork(e, vAround(ed, az + k * 6.28 / nk, .5 + rnd() * .2), len * (.66 + .14 * rnd()), er * .72, lv + 1);
      if (lv >= 2 && rnd() < .6) { const [q, qd, qr] = b.at(.45 + rnd() * .2); fork(q, vAround(qd, rnd() * 6.28, .9), len * .55, qr * .5, Math.min(5, lv + 2)); } };
    const tr = branch([x, y, z], vnorm([(rnd() - .5) * .2, 1, (rnd() - .5) * .2]), H * .3, r0, 0), [e, , er] = tr.at(1), nL = 3 + Math.floor(rnd() * 2), a0 = rnd() * 6.28;
    for (let k = 0; k < nL; k++) fork(e, vAround([0, 1, 0], a0 + k * 6.28 / nL + rnd() * .4, .6 + rnd() * .25), H * .3 * (.85 + .3 * rnd()), er * .6, 1);
  }
  L.blobs.push({ x, z, y: y + H * (G ? .3 : .45), r: cR * (G ? .8 : 1), ry: H * (G ? .68 : .5) });
}
/** 松: 直立主干(微斜) + 一轮一轮的主枝(下长上短、下部略垂、上部斜升), 针叶是扇形针簇(pineGeo), 沿枝两侧朝外上翘, 与 makeCanopy 同一套。
 *  枝进 parts('barkP'); 不进 L.blobs(松针不飘落)。 */
export function pine(x, y, z, H, L, dens = 1) {
  const r0 = H * .022, ctr = [x, y + H * .55, z], cR = H * .33, key = 'barkP', b0 = [x, y, z];
  const leaf = (p, tip, nr, s) => { nr = vnorm(vadd(nr, tip, -vdot(nr, tip))); const dc = Math.hypot(p[0] - ctr[0], (p[1] - ctr[1]) * .45, p[2] - ctr[2]) / cR;
    L.base.push(p[0], p[1], p[2], s); L.tip.push(tip[0], tip[1], tip[2], rnd()); L.nrm.push(nr[0], nr[1], nr[2], sstep(.15, 1, (p[1] - y) / H)); L.ctr.push(ctr[0], ctr[1], ctr[2], .3 + .7 * sstep(.2, .95, dc)); };
  const ax = vnorm([(rnd() - .5) * .08, 1, (rnd() - .5) * .08]), top = vadd(b0, ax, H);
  for (let i = 0; i < 6; i++) limb(key, vadd(b0, ax, H * i / 6), vadd(b0, ax, H * (i + 1) / 6), r0 * (1 - .85 * i / 6), r0 * (1 - .85 * (i + 1) / 6), 7);
  const nW = Math.max(5, Math.round(H * 1.05));
  for (let w = 0; w < nW; w++) { const t = .22 + .74 * w / (nW - 1), p = vadd(b0, ax, H * t), nb = 5 + Math.floor(rnd() * 2), a0 = rnd() * 6.28;
    for (let k = 0; k < nb; k++) { const az = a0 + k * 6.28 / nb + (rnd() - .5) * .6, len = H * (.06 + .3 * Math.pow(1 - t, 1.1)) * (.8 + .4 * rnd()), dr = vnorm([Math.cos(az), lerp(-.35, .35, t) + (rnd() - .5) * .2, Math.sin(az)]);
      const e = vadd(p, dr, len), sag = [e[0], e[1] - len * .12, e[2]]; limb(key, p, sag, r0 * .3 * (1 - t * .6), .01, 4);
      const st = .16 / dens; for (let s = st * .5; s < len; s += st * (.7 + .6 * rnd())) { const u = s / len, q = vadd(p, vadd(sag, p, -1), u);      // 针簇: 沿枝两侧与梢头, 朝外上翘
        const out = vnorm([dr[0] + (rnd() - .5) * .8, -.3 + rnd() * .85, dr[2] + (rnd() - .5) * .8]); leaf(q, out, [0, 1, 0], .48 + .34 * (1 - u) * rnd()); } } }
  for (let i = 0; i < 5; i++) leaf(top, vnorm([(rnd() - .5) * .6, 1, (rnd() - .5) * .6]), [rnd() - .5, 0, rnd() - .5], .4);
}
/** 松针簇: 一把向前张开的细针(长短相间的尖), 心在根部。 */
export function pineGeo() { const o = []; for (let i = 0; i <= 18; i++) o.push([(i / 18 * 2 - 1) * 1.2, i % 2 ? .62 : 1.0]); return fanGeo(o, .05, .05); }
/** 树冠的叶: 一次绘制。叶随风抖(幅度随风速, 阵风到时翻出叶背发亮), 枝梢随风摆; 里层的叶压暗(体积感), 法线向树冠外侧偏(整团受光)。 */
export function makeCanopy(L, geo, colA, colB, colC) {
  const n = L.base.length / 4, ord = Array.from({ length: n }, (_, i) => i); for (let i = n - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)), t = ord[i]; ord[i] = ord[j]; ord[j] = t; }      // 打乱顺序: 降档时均匀变疏
  const sh = (src) => { const d = new Float32Array(n * 4); for (let i = 0; i < n; i++) for (let k = 0; k < 4; k++) d[i * 4 + k] = src[ord[i] * 4 + k]; return iattr(d, 4); };
  const mat = fxMat({ noFlip: true, rough: .6, uniforms: { uLeafA: { value: new THREE.Color(...colA) }, uLeafB: { value: new THREE.Color(...colB) }, uLeafC: { value: new THREE.Color(...colC) } },
    vhead: 'attribute vec4 aBase, aTip, aNrm, aCtr; uniform vec3 uLeafA, uLeafB, uLeafC; varying vec3 vCol; varying float vAo; varying vec2 vUvL;',
    vert: /* glsl */`vec3 wv = qyWind(aBase.xyz); float ws = length(wv.xy), ph = aTip.w * 40.0, fl = 0.03 + 0.05 * ws;
      float a1 = fl * sin(uTime * (7.0 + 5.0 * aTip.w) + ph), a2 = fl * 0.7 * sin(uTime * (11.0 + 3.0 * aTip.w) + ph * 1.7);
      vec3 T = normalize(aTip.xyz), Nl = normalize(aNrm.xyz), B = normalize(cross(Nl, T));
      Nl = normalize(Nl + B * a1 * 2.0); T = normalize(T + vec3(wv.x, 0.0, wv.y) * 0.035 + Nl * a2); B = normalize(cross(Nl, T));
      vec3 lp = position; float sway = 0.012 * aNrm.w * (1.0 + 0.5 * sin(uTime * 1.3 + aBase.x * 0.3 + aBase.z * 0.2));
      P = aBase.xyz + (B * lp.x + T * lp.z + Nl * (lp.x * lp.x * 0.35 - lp.z * lp.z * 0.08)) * aBase.w + vec3(wv.x, 0.0, wv.y) * sway;
      Nn = normalize(mix(Nl, normalize(aBase.xyz - aCtr.xyz), 0.6)); vAo = aCtr.w; vUvL = uv;
      float r = fract(aTip.w * 7.31); vCol = mix(mix(uLeafA, uLeafB, r * r), uLeafC, step(0.86, fract(aTip.w * 3.17))) * (0.55 + 0.45 * aCtr.w) * (1.0 + 0.22 * wv.z);`,
    fhead: 'varying vec3 vCol; varying float vAo; varying vec2 vUvL;', frag: LEAF_FRAG });
  const m = instMesh(geo, { aBase: sh(L.base), aTip: sh(L.tip), aNrm: sh(L.nrm), aCtr: sh(L.ctr) }, n, mat, true); m.userData.max = n; return m;
}

// ---------------- 草 / 芦苇(实例化, 顶点着色器里随风伏倒) ----------------
function bladeGeo() { const seg = 5, v = [], uv = [], nr = [], idx = [];
  for (let i = 0; i <= seg; i++) { const t = i / seg, w = .5 * (1 - t * t * .92); v.push(-w, t, 0, w, t, 0); uv.push(0, t, 1, t); nr.push(0, 1, 0, 0, 1, 0); }
  for (let i = 0; i < seg; i++) { const a = i * 2; idx.push(a, a + 1, a + 2, a + 1, a + 3, a + 2); }
  const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(v, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(nr, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setIndex(idx); return g; }
/** 草成丛成片: 大片噪声定哪里有草(片里密、片边疏、片外零星几丛, 露出地表), 每处一丛 4~13 根挤在半径 0.1~0.32 米内。
 *  pick() → [x, z] 候选中心; ok(x, z) = false 不种; y(x, z) 地面高。返回 [x,y,z, …](给 makeGrass)。Unity: NatureKit.GrassTufts。 */
export function grassTufts(blades, pick, ok, y, patchScale = .045, patchCut = .45, seed = 0) {
  const pts = []; let tries = 0;
  while (pts.length < blades * 3 && tries++ < blades * 4) { const [cx, cz] = pick(), patch = fbm2(cx * patchScale + 3 + seed, cz * patchScale + 1 + seed * .7), dens = sstep(patchCut, patchCut + .22, patch);
    if (Math.random() > dens * .92 + .04 || !ok(cx, cz)) continue; const n = 4 + Math.floor(Math.random() * 10 * (.35 + .65 * dens)), r = .1 + .22 * Math.random();
    for (let i = 0; i < n; i++) { const a = Math.random() * 6.2832, rr = r * Math.sqrt(Math.random()), x = cx + Math.cos(a) * rr, z = cz + Math.sin(a) * rr; pts.push(x, y(x, z), z); } }
  return pts;
}
/** pts = [x,y,z, …]; o.h = [最矮, 最高], o.w = [最窄, 最宽], o.root / o.tip 颜色, o.stiff 硬挺程度(芦苇比草硬)。 */
export function makeGrass(pts, o = {}) {
  const n = pts.length / 3, r = new Float32Array(n * 4); for (let i = 0; i < n * 4; i++) r[i] = Math.random();
  const mat = fxMat({ noFlip: true, rough: .85, uniforms: { uGrass: { value: new THREE.Vector4(...(o.h ?? [.16, .58]), ...(o.w ?? [.012, .026])) }, uGrassA: { value: new THREE.Color(...(o.root ?? [.05, .1, .03])) }, uGrassB: { value: new THREE.Color(...(o.tip ?? [.2, .33, .09])) }, uStiff: { value: o.stiff ?? 1 } },
    vhead: 'attribute vec3 aOff; attribute vec4 aRnd; uniform vec4 uGrass; uniform float uStiff; varying vec2 vUvG; varying vec4 vR; varying float vBend;',
    vert: /* glsl */`vUvG = uv; vR = aRnd; vR.w = max(step(0.9, aRnd.w), 0.85 * smoothstep(0.52, 0.72, qyNoise(aOff * 0.045 + 7.0)));      // vR.w = 枯黄程度(零星几根 + 成片发黄)
      float dist = length(aOff - cameraPosition), fd = mix(26.0, 72.0, fract(aRnd.y * 13.7));      // 远处逐根淡出(每根的淡出距离不同, 不出一道线)
      float h = mix(uGrass.x, uGrass.y, aRnd.x * aRnd.x) * (0.5 + 0.85 * qyNoise(aOff * 0.13)) * (0.75 + 0.5 * fract(aRnd.w * 5.7)) * (1.0 - smoothstep(fd * 0.7, fd, dist));
      float w = mix(uGrass.z, uGrass.w, aRnd.y) * (1.0 + 0.012 * dist);      // 远处略加宽: 一两个像素宽的叶片会闪
      float ang = aRnd.z * 6.2831, t = position.y; vec2 fw = vec2(cos(ang), sin(ang));
      float lean = (fract(aRnd.z * 7.31) - 0.3) * 0.9, la = fract(aRnd.w * 3.71) * 6.2831; vec2 ld = vec2(cos(la), sin(la));      // 天生的倾角: 多数微斜, 少数伏倒
      vec3 p = vec3(fw.y * position.x * w, t * h * (1.0 - 0.3 * lean * lean), -fw.x * position.x * w); p.xz += fw * ((aRnd.w - 0.5) * 0.9 * t * t * h) + ld * (lean * 0.6 * t * h);      // 天生的弯
      vec3 wv = qyWind(aOff); vec2 wd = wv.xy * (0.05 + 0.05 * aRnd.x) / uStiff; float bl = min(length(wd), 0.85); wd = normalize(wd + 1e-5) * bl;
      wd += vec2(sin(uTime * (3.0 + 2.0 * aRnd.y) + aRnd.w * 30.0), cos(uTime * 2.3 + aRnd.z * 30.0)) * 0.03 * (0.4 + wv.z * 2.0);      // 叶尖的细抖
      p.xz += wd * t * t * h; p.y -= bl * bl * t * t * h * 0.45;      // 被风压弯: 越靠叶尖位移越大, 同时伏低
      vBend = wv.z; P = aOff + p; Nn = normalize(vec3(wd.x * 0.6, 1.0, wd.y * 0.6));`,
    fhead: 'uniform vec3 uGrassA, uGrassB; varying vec2 vUvG; varying vec4 vR; varying float vBend;',
    frag: /* glsl */`{ float t = vUvG.y; vec3 c = mix(uGrassA, mix(uGrassB, uGrassB * vec3(1.5, 1.25, 1.1), vR.y * vR.y), t) * (0.8 + 0.4 * qyNoise(vFxW * 0.06 + 20.0));
      c = mix(c, vec3(0.3, 0.27, 0.12), vR.w * 0.6); c *= mix(0.5, 1.0, t); c += vec3(0.07, 0.08, 0.03) * vBend * t * t;      // 少量枯黄 / 根部压暗 / 阵风扫过时翻出的亮带
      diffuseColor.rgb = c; totalEmissiveRadiance += c * uSunCol * 0.25 * pow(max(dot(normalize(vFxW - cameraPosition), uSunDir), 0.0), 3.0) * t; }` });
  const m = instMesh(bladeGeo(), { aOff: iattr(pts, 3), aRnd: iattr(r, 4) }, n, mat); m.userData.max = n; return m;
}

// ---------------- 落叶: 脱落 → 飘落 → 落地堆积 / 漂在水上 → 被风吹走 / 被带起 ----------------
export const ST_IDLE = 0, ST_FALL = 1, ST_REST = 2, ST_SLIDE = 3, ST_FLOAT = 4;
const QA = [0, 0, 0, 1], QB = [0, 0, 0, 1], QC = [0, 0, 0, 1];
function qmul(a, b, o) { const x = a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1], y = a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0], z = a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3], w = a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2];
  o[0] = x; o[1] = y; o[2] = z; o[3] = w; return o; }
const qAxis = (o, ax, a) => { const s = Math.sin(a / 2); o[0] = ax == 0 ? s : 0; o[1] = ax == 1 ? s : 0; o[2] = ax == 2 ? s : 0; o[3] = Math.cos(a / 2); return o; };
export class Leaves {
  /** o: max 片数, size 叶大小, spawn [x,y,z,…] 树上的脱落点, traps [[x0,z0,x1,z1,nx,nz], …] 墙根 / 台阶根(初始堆积用), G 场景网格, colA/colB/colC, rate 每秒脱落片数。 */
  constructor(geo, o) {
    const N = this.N = o.max; this.n = N; this.o = o; this.G = o.G; this.frame = 0; this.acc = 0; this.idle = 0; this.air = 0;
    this.p = new Float32Array(N * 3); this.v = new Float32Array(N * 3); this.ph = new Float32Array(N); this.ax = new Float32Array(N); this.sd = new Float32Array(N * 4); this.st = new Uint8Array(N);
    this.age = new Float32Array(N); this.life = new Float32Array(N); this.thr = new Float32Array(N); this.sz = new Float32Array(N); this.yaw = new Float32Array(N);
    this.aPos = iattr(new Float32Array(N * 4), 4); this.aQuat = iattr(new Float32Array(N * 4), 4); this.aPos.setUsage(THREE.DynamicDrawUsage); this.aQuat.setUsage(THREE.DynamicDrawUsage);
    const va = new Float32Array(N); for (let i = 0; i < N; i++) va[i] = Math.random();
    const mat = fxMat({ rough: .7, uniforms: { uLeafA: { value: new THREE.Color(...o.colA) }, uLeafB: { value: new THREE.Color(...o.colB) }, uLeafC: { value: new THREE.Color(...o.colC) } },
      vhead: 'attribute vec4 aPos, aQuat; attribute float aVar; uniform vec3 uLeafA, uLeafB, uLeafC; varying vec3 vCol; varying float vAo; varying vec2 vUvL;',
      vert: /* glsl */`vec3 lp = vec3(position.x, position.x * position.x * 0.3 + (position.z - 0.8) * (position.z - 0.8) * 0.12, position.z - 0.8) * aPos.w;      // 叶片微卷, 绕叶心转
        P = aPos.xyz + fxQrot(aQuat, lp); Nn = fxQrot(aQuat, vec3(0.0, 1.0, 0.0)); vAo = 1.0; vUvL = uv;
        float r = fract(aVar * 7.31); vCol = mix(mix(uLeafA, uLeafB, r * r), uLeafC, step(0.7, fract(aVar * 3.17)));`,
      fhead: 'varying vec3 vCol; varying float vAo; varying vec2 vUvL;', frag: LEAF_FRAG });
    this.mesh = instMesh(geo, { aPos: this.aPos, aQuat: this.aQuat, aVar: iattr(va, 1) }, N, mat, true);
    for (let i = 0; i < N; i++) { for (let k = 0; k < 4; k++) this.sd[i * 4 + k] = Math.random(); this.sz[i] = o.size * (.8 + .4 * Math.random()); this.thr[i] = 4.2 + 3 * Math.random(); this.life[i] = 150 + 250 * Math.random(); }
    this.seed();
  }
  /** 开场的样子: 大部分已经落在树下(偏下风处)或漂在水上, 一部分堆在墙根 / 台阶根, 其余还在树上等着落。 */
  seed() { const N = this.N, sp = this.o.spawn, tr = this.o.traps || [], W = FXU.uWind.value;
    for (let i = 0; i < N; i++) { const r = Math.random(); this.st[i] = ST_IDLE; this.aPos.array[i * 4 + 3] = 0;
      if (r < .62) { const k = Math.floor(Math.random() * sp.length / 3) * 3, a = Math.random() * 6.28, d = Math.sqrt(-2 * Math.log(1 - Math.random())) * 1.6, dw = Math.random() * 5;
        this.place(i, sp[k] + Math.cos(a) * d + W.x * dw, sp[k + 2] + Math.sin(a) * d + W.y * dw, 0); this.age[i] = Math.random() * this.life[i] * .8; }
      else if (r < .85 && tr.length) { const t = tr[Math.floor(Math.random() * tr.length)], u = Math.random(), d = -Math.log(1 - Math.random()) * .22 + .05;
        this.place(i, lerp(t[0], t[2], u) + t[4] * d, lerp(t[1], t[3], u) + t[5] * d, Math.max(0, .1 - d * .2)); this.thr[i] += 2.5; this.age[i] = Math.random() * this.life[i] * .5; } }
    this.aPos.needsUpdate = this.aQuat.needsUpdate = true; }
  place(i, x, z, pile) { const G = this.G, y = G.ground(x, z, 50); if (G.out) return; this.p[i * 3] = x; this.p[i * 3 + 2] = z;
    if (G.water) { this.p[i * 3 + 1] = y; this.st[i] = ST_FLOAT; this.yaw[i] = Math.random() * 6.28; } else this.rest(i, y, pile); this.write(i); }
  /** 落定: 贴着地面的法线躺下, 朝向随机, 略有翘起; pile > 0 = 堆在墙根(垫高、翘得更厉害)。 */
  rest(i, y, pile) { const G = this.G; this.st[i] = ST_REST; this.age[i] = 0; this.p[i * 3 + 1] = y + .012 + Math.random() * (.02 + pile);
    QA[0] = G.nz; QA[1] = 0; QA[2] = -G.nx; QA[3] = 1 + G.ny; const l = 1 / Math.hypot(QA[0], QA[2], QA[3]); QA[0] *= l; QA[2] *= l; QA[3] *= l;
    qmul(QA, qAxis(QB, 1, Math.random() * 6.28), QC); qmul(QC, qAxis(QB, 0, (Math.random() - .5) * (.3 + pile * 8)), QA); this.aQuat.array.set(QA, i * 4); }
  write(i) { const a = this.aPos.array; a[i * 4] = this.p[i * 3]; a[i * 4 + 1] = this.p[i * 3 + 1]; a[i * 4 + 2] = this.p[i * 3 + 2]; a[i * 4 + 3] = this.st[i] == ST_IDLE ? 0 : this.sz[i]; }
  /** 从树上脱落一片(取一片闲置的)。 */
  drop(i, t) { const sp = this.o.spawn, k = Math.floor(Math.random() * sp.length / 3) * 3; this.p[i * 3] = sp[k]; this.p[i * 3 + 1] = sp[k + 1]; this.p[i * 3 + 2] = sp[k + 2]; this.v[i * 3] = this.v[i * 3 + 1] = this.v[i * 3 + 2] = 0;
    this.st[i] = ST_FALL; this.ph[i] = Math.random() * 6.28; this.ax[i] = Math.random() * 6.28; }
  /** 带起(阵风 / 扰动源): 给一个初速度, 之后按飘落处理。 */
  kick(i, vx, vy, vz) { this.st[i] = ST_FALL; this.v[i * 3] = vx; this.v[i * 3 + 1] = vy; this.v[i * 3 + 2] = vz; this.p[i * 3 + 1] += .06; this.ph[i] = Math.random() * 6.28; this.ax[i] = Math.atan2(vz, vx); }
  update(t, dt) {
    const G = this.G, n = this.n, p = this.p, v = this.v, sd = this.sd, st = this.st, W = W4, fr = this.frame++, o = this.o; let idle = 0, air = 0;
    // 脱落: 平时零星几片, 阵风扫到树上时成片落
    wind(o.spawn[0], o.spawn[2], t, W); this.acc += dt * (o.rate ?? 8) * (n / this.N) * (1 + 6 * W[2]);
    for (let i = 0; i < n; i++) {
      const s = st[i], k3 = i * 3;
      if (s == ST_IDLE) { idle++; if (this.acc >= 1) { this.acc -= 1; this.drop(i, t); this.write(i); } continue; }
      if (s == ST_REST) {      // 落定的: 不逐帧算。每 8 帧轮到一次: 老了就收走; 风够大就贴地滚, 阵风里有一部分被整片掀起
        this.age[i] += dt; if ((i + fr) & 7) continue;
        if (this.age[i] > this.life[i]) { const a = this.aPos.array; a[i * 4 + 3] *= .8; if (a[i * 4 + 3] < .01) { st[i] = ST_IDLE; a[i * 4 + 3] = 0; } continue; }
        wind(p[k3], p[k3 + 2], t, W); const ws = Math.hypot(W[0], W[1]);
        if (ws > this.thr[i]) { if (W[2] > .3 && Math.random() < .3) this.kick(i, W[0] * .5, 1.2 + 2.2 * Math.random(), W[1] * .5); else st[i] = ST_SLIDE; }
        continue;
      }
      wind(p[k3], p[k3 + 2], t, W); const ws = Math.hypot(W[0], W[1]);
      if (s == ST_FALL) {      // 飘落: 薄片在空气里左右摆荡(摆到头时几乎停住、叶面立起, 过中点时滑得快), 摆动轴慢慢转(打旋); 一部分是连续翻转着斜落
        air++; const tumble = sd[i * 4 + 3] < .3, om = 2.2 + 2.6 * sd[i * 4], A = .8 + .9 * sd[i * 4 + 1], vt = 1 + .7 * sd[i * 4 + 2];
        this.ph[i] += om * dt; this.ax[i] += (.3 + 1.1 * sd[i * 4 + 1]) * (sd[i * 4] < .5 ? -1 : 1) * dt;
        const ph = this.ph[i], ax = this.ax[i], c = Math.cos(ph), gy0 = G.ground(p[k3], p[k3 + 2], p[k3 + 1]), hf = .45 + .55 * sstep(0, 2.5, p[k3 + 1] - gy0);      // 贴近地面风小
        const gl = tumble ? A * .5 : A * c, ux = Math.cos(ax) * gl, uz = Math.sin(ax) * gl;
        const uy = -vt * (tumble ? .9 : .3 + .7 * c * c) + W[2] * hf * (1.3 + 2.4 * Math.sin(ph * .37 + sd[i * 4 + 2] * 20));      // 阵风里的上下翻卷, 净向上
        const k = 1 - Math.exp(-4 * dt); v[k3] += (W[0] * hf + ux - v[k3]) * k; v[k3 + 1] += (uy - v[k3 + 1]) * k; v[k3 + 2] += (W[1] * hf + uz - v[k3 + 2]) * k;
        p[k3] += v[k3] * dt; p[k3 + 1] += v[k3 + 1] * dt; p[k3 + 2] += v[k3 + 2] * dt;
        const gy = G.ground(p[k3], p[k3 + 2], p[k3 + 1]);
        if (G.out) st[i] = ST_IDLE;
        else if (p[k3 + 1] <= gy + .02) { if (G.water) { p[k3 + 1] = gy; st[i] = ST_FLOAT; this.yaw[i] = ax; } else this.rest(i, gy, 0); }
        else { qmul(qAxis(QA, 1, -ax), qAxis(QB, 2, tumble ? ph * 1.7 : .95 * Math.sin(ph)), QC); qmul(QC, qAxis(QB, 0, .35 * Math.sin(2 * ph + 1)), QA); this.aQuat.array.set(QA, i * 4); }
      } else if (s == ST_SLIDE) {      // 贴地滚: 顺风走, 边走边翻; 撞上墙根 / 台阶就停下(堆在那儿), 滚出台沿就飘下去, 滚进水里就漂走
        air++; const vx = W[0] * .42, vz = W[1] * .42, nx = p[k3] + vx * dt, nz = p[k3 + 2] + vz * dt, y = p[k3 + 1], g2 = G.ground(nx, nz, y + .1);
        if (G.out) st[i] = ST_IDLE;
        else if (G.water) { p[k3] = nx; p[k3 + 2] = nz; p[k3 + 1] = g2; st[i] = ST_FLOAT; }
        else if (g2 > y + .08) { G.ground(p[k3], p[k3 + 2], y + .1); this.rest(i, y - .012, .08); this.thr[i] = Math.min(12, this.thr[i] + 2.5); }
        else if (g2 < y - .3) { p[k3] = nx; p[k3 + 2] = nz; this.kick(i, vx, 0, vz); }
        else if (ws < this.thr[i] * .7) this.rest(i, g2, 0);
        else if (W[2] > .4 && Math.random() < dt * .5) this.kick(i, W[0] * .5, 1.5 + 2 * Math.random(), W[1] * .5);
        else { this.ph[i] += ws * .42 / .07 * dt; p[k3] = nx; p[k3 + 2] = nz; p[k3 + 1] = g2 + .03 + .05 * Math.abs(Math.sin(this.ph[i] * .5));
          qmul(qAxis(QA, 1, Math.atan2(-vz, vx) + 1.5708), qAxis(QB, 0, this.ph[i]), QC); this.aQuat.array.set(QC, i * 4); }
      } else {      // 漂在水上: 跟着水流走(潭里很慢, 滩上很快), 风也推一点; 漂到跌水口就掉下去, 搁浅就留在岸边
        let nx = p[k3] + (G.ground(p[k3], p[k3 + 2], p[k3 + 1] + .1), G.fx + W[0] * .025) * dt, nz = p[k3 + 2] + (G.fz + W[1] * .025) * dt;
        const R = FXU.uRock.value; for (let r = 0; r < FXU.uRockN.value; r++) { const dx = nx - R[r].x, dz = nz - R[r].y, d = Math.hypot(dx, dz), rr = R[r].z * 1.1; if (d < rr) { nx = R[r].x + dx / d * rr; nz = R[r].y + dz / d * rr; } }
        const g2 = G.ground(nx, nz, p[k3 + 1] + .1);
        if (G.out) st[i] = ST_IDLE;
        else if (!G.water) { if (g2 < p[k3 + 1] - .3) { p[k3] = nx; p[k3 + 2] = nz; this.kick(i, G.fx, 0, G.fz); } else if (Math.random() < dt * .3) { p[k3] = nx; p[k3 + 2] = nz; this.rest(i, g2, 0); } }
        else { p[k3] = nx; p[k3 + 2] = nz; p[k3 + 1] = g2 + .012; this.yaw[i] += (sd[i * 4] - .5) * .5 * dt;
          qmul(qAxis(QA, 1, this.yaw[i]), qAxis(QB, 0, .06 * Math.sin(t * 2 + sd[i * 4 + 1] * 30)), QC); this.aQuat.array.set(QC, i * 4); }
      }
      this.write(i);
    }
    this.idle = idle; this.air = air; this.aPos.needsUpdate = this.aQuat.needsUpdate = true;
  }
  /** 扰动源(人走过 / 剑气掠过): 球心 (x,y,z)、速度 (vx,vy,vz)、半径 R 之内的叶被带起 —— 顺着扰动方向 + 向外 + 向上。 */
  disturb(x, y, z, vx, vy, vz, R) {
    const p = this.p, st = this.st, sp = Math.hypot(vx, vy, vz);
    for (let i = 0; i < this.n; i++) { if (st[i] == ST_IDLE) continue; const dx = p[i * 3] - x, dy = p[i * 3 + 1] - y, dz = p[i * 3 + 2] - z, d2 = dx * dx + dy * dy + dz * dz; if (d2 > R * R) continue;
      const d = Math.sqrt(d2) + 1e-3, f = 1 - d / R, k = .35 + .5 * Math.random();
      if (st[i] == ST_FALL) { this.v[i * 3] += (vx * .5 + dx / d * 2) * f * .3; this.v[i * 3 + 1] += f * .5; this.v[i * 3 + 2] += (vz * .5 + dz / d * 2) * f * .3; }
      else if (Math.random() < .25 + f) this.kick(i, vx * k + dx / d * 2.5 * f, 1 + (1.5 + sp * .25) * f * Math.random() + vy * .5, vz * k + dz / d * 2.5 * f); }
  }
  setCount(n) { this.n = Math.min(this.N, n); this.mesh.geometry.instanceCount = this.n; }
}

// ---------------- 飘落的叶(GPU): 跟着镜头走的盒子, 位置全在顶点着色器里由时间算出, 出盒绕回 ----------------
/** 每片叶一个循环: 从树冠高度脱落 → 滑翔(沿缓慢转向的方向左右摆荡, 折返处略上扬)或翻滚(绕叶宽方向一头一尾地翻) → 落地 / 落水后躺一会儿淡出 → 回到上方。
 *  只从树冠下方出发(查烘焙图 A 的遮挡高度); 是否出现由「脱落那一刻该处的阵风」决定 → 叶跟着阵风锋面成带到来; 大风里全部翻滚、贴着风向平飞, 并被卷成上升的螺旋。
 *  o: max, size, box = [宽, 最大落差], colA / colB / colC。Unity: 一个实例化绘制 + 同一段顶点函数; CPU 不参与。 */
export function makeLeafFall(geo, o) {
  const n = o.max, r = new Float32Array(n * 4); for (let i = 0; i < n * 4; i++) r[i] = Math.random();
  const mat = fxMat({ rough: .6, uniforms: { uLBox: { value: new THREE.Vector3(o.box[0], o.box[1], o.size) }, uLeafA: { value: new THREE.Color(...o.colA) }, uLeafB: { value: new THREE.Color(...o.colB) }, uLeafC: { value: new THREE.Color(...o.colC) } },
    vhead: 'attribute vec4 aRnd; uniform vec3 uLBox, uLeafA, uLeafB, uLeafC; varying vec3 vCol; varying float vAo; varying vec2 vUvL;\nvec2 fxMapUv(vec2 xz){ return (xz - uFxBox.xy) * uFxBox.z + uFxBox.w; }\nfloat fxGround(vec2 xz){ vec4 b = texture2D(uFxMapB, fxMapUv(xz)); return max(b.g, b.a); }',
    vert: /* glsl */`float vt = 1.0 + 0.7 * aRnd.x, Hc = uLBox.y, Tc = Hc / vt * 1.3 + 2.5, cy = aRnd.w + uTime / Tc, tau = fract(cy) * Tc, cyc = floor(cy);
      vec2 hm = aRnd.yz * uLBox.x + fract(cyc * vec2(0.618, 0.381)) * uLBox.x; hm = mod(hm - cameraPosition.xz + uLBox.x * 0.5, uLBox.x) - uLBox.x * 0.5 + cameraPosition.xz;      // 出发点: 在跟着镜头的盒子里绕回, 世界里不动
      float g0 = fxGround(hm), can = texture2D(uFxMapA, fxMapUv(hm)).a - g0, top = g0 + min(can, Hc) * (0.45 + 0.5 * fract(aRnd.w * 5.3));
      float band = qyWindT(vec3(hm.x, 0.0, hm.y), uTime - tau).z, show = step(3.0, can) * step(fract(aRnd.w * 13.7), 0.14 + 0.86 * band);      // 只从树冠下出发; 脱落时刻有阵风才多
      float ang = aRnd.y * 6.2831 + tau * (aRnd.z - 0.5) * 1.2, om = 2.2 + 2.4 * aRnd.z, A = 0.35 + 0.4 * aRnd.x;
      // 先按未落地算一遍位置, 查那里的地面高, 得到落地时刻; 落地后时间停在那一刻
      vec2 mean = uWind.xy * uWind.z * 0.55; float tl = (top - fxGround(hm + mean * ((top - g0) / vt))) / vt, te = min(tau, tl), land = step(tl, tau), sw = sin(te * om + aRnd.w * 40.0);
      vec2 dg = vec2(cos(ang), sin(ang)); vec3 c = vec3(hm.x, top - vt * te + 0.14 * sw * sw, hm.y); c.xz += mean * te + dg * A * sw;
      vec3 wv = qyWind(c) * (1.0 - land); float gs = wv.z * smoothstep(0.0, 1.5, c.y - g0), sa = uTime * 3.3 + aRnd.w * 40.0;
      c.xz += wv.xy * gs * 0.22 + vec2(cos(sa), sin(sa)) * 0.65 * gs; c.y += gs * (1.0 + 1.4 * aRnd.x);      // 阵风: 顺风一送, 卷成上升的螺旋
      float gy = fxGround(c.xz); c.y = mix(c.y, gy + 0.015 + 0.02 * aRnd.x, land); c.y = max(c.y, gy + 0.015);
      float tum = max(step(aRnd.z, 0.3), smoothstep(0.25, 0.7, wv.z)) * (1.0 - land), th = 0.95 * sw + 0.2 * sin(tau * 13.0 + aRnd.x * 9.0), fa = tau * (5.0 + 3.0 * aRnd.x);
      vec3 Ng = vec3(dg.x * sin(th), cos(th), dg.y * sin(th)), Tg = vec3(-dg.y, 0.0, dg.x);      // 滑翔: 叶面朝摆动方向倾侧, 带快速细抖
      vec3 wd3 = normalize(vec3(uWind.x, 0.0, uWind.y) + vec3(dg.x, 0.0, dg.y) * 0.4), Tt = wd3 * cos(fa) + vec3(0.0, 1.0, 0.0) * sin(fa), Nt = vec3(0.0, 1.0, 0.0) * cos(fa) - wd3 * sin(fa);      // 翻滚: 绕叶宽方向一头一尾地翻
      vec3 Nl = normalize(mix(mix(Ng, Nt, tum), vec3(0.0, 1.0, 0.0), land)), T = normalize(mix(mix(Tg, Tt, tum), vec3(cos(ang), 0.0, sin(ang)), land)); T = normalize(T - Nl * dot(T, Nl)); vec3 B = cross(Nl, T);
      float dc = length(c - cameraPosition), sc = uLBox.z * (0.8 + 0.4 * aRnd.x) * show * smoothstep(0.0, 0.6, tau) * (1.0 - smoothstep(0.35, 1.0, (tau - tl) / max(Tc - tl, 0.1)) * land) * smoothstep(0.7, 2.6, dc);      // 新叶渐显 / 落地后躺着淡出 / 贴脸的不画
      sc *= 1.0 - 0.75 * smoothstep(cameraPosition.y + 2.0, cameraPosition.y + 7.0, c.y) * step(0.4, fract(aRnd.w * 29.0));      // 眼睛高度以上变稀(免得在天空背景上像灰尘)
      vec3 lp = vec3(position.x, position.x * position.x * 0.3, position.z - 0.8) * sc; P = c + B * lp.x + T * lp.z + Nl * lp.y; Nn = Nl; vUvL = uv;
      vec3 Hv = normalize(uSunDir + normalize(cameraPosition - c)); vAo = 1.0 + 9.0 * pow(abs(dot(Nl, Hv)), 60.0) * (1.0 - land);      // 叶面转向太阳的一瞬闪光(两面都有)
      float rr = fract(aRnd.w * 7.31); vCol = mix(mix(uLeafA, uLeafB, rr * rr), uLeafC, step(0.8, fract(aRnd.w * 3.17)));`,
    fhead: 'varying vec3 vCol; varying float vAo; varying vec2 vUvL;', frag: LEAF_FRAG });
  const m = instMesh(geo, { aRnd: iattr(r, 4) }, n, mat, false); m.userData.max = n; return m;
}
