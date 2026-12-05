// 青云 · 网页构件库(建筑流水线的网页一侧, 说明见 Docs/BUILD_KIT.md): 纯代码建模 + 程序化材质 + 统一的大气/光照/后期。
// 各场景页(shanmen.js 山门、guanxing.js 观星楼 …)只写自己的搭建过程, 其余都从这里引用; Unity 侧的对应物是 Game/BuildKit.cs + Resources/Shaders/QYSurf.shader。
// 约定: 共享参数 uXxx 对应 QYAtmo.hlsl 的 _QYXxx; qyHash/qyNoise/qyFbm 与 QYAtmo.hlsl 完全一致。坐标 = Sim 坐标(x 东, y 上, 北 = -z)。
// 移植要点: (1) 几何全部由 box/cyl/lathe/ball/limb/hipRoof 这几个生成函数拼成 → C# 里一一对应; (2) 材质花纹全在 qySurf(世界坐标 / 米制 uv)里 → QYSurf.shader 逐行对应。
// 注意: 行尾注释后面不要再跟语句(同一行后面的会被一起注释掉)。
import * as THREE from 'three';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
import { GTAOPass } from 'three/addons/postprocessing/GTAOPass.js';
import { ShaderPass } from 'three/addons/postprocessing/ShaderPass.js';
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import { SURF_NAT, natU } from './surf_nature.js';

export { THREE, mergeGeometries };
export const W = 1280, H = 720;
export const renderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
renderer.setSize(W, H); renderer.setPixelRatio(1); renderer.toneMapping = THREE.ACESFilmicToneMapping; renderer.toneMappingExposure = 1.04;
renderer.shadowMap.enabled = true; renderer.shadowMap.type = THREE.PCFSoftShadowMap;
document.body.appendChild(renderer.domElement);
export const scene = new THREE.Scene();
export const camera = new THREE.PerspectiveCamera(50, W / H, 0.2, 4000);

// ---------------- 共享参数(默认值 = 山门白昼, 与 ShanmenDay.Params 对应; 其它场景在搭建前用 setU 改) ----------------
// ---------------- 共享参数(与 ShanmenDay.Params 对应) ----------------
export const U = {
  ...natU(THREE),      // 路 / 滩参数(surf_nature.js)
  uTime: { value: 0 },
  uSunDir: { value: new THREE.Vector3(-0.78, 0.42, 0.3).normalize() },
  uSunCol: { value: new THREE.Color(1.6, 1.36, 1.04) },
  uFogCol: { value: new THREE.Color(0.52, 0.63, 0.78) },
  uFogScat: { value: new THREE.Color(1.0, 0.88, 0.7) },
  uFog: { value: new THREE.Vector4(0.00042, -34.0, 0.045, 0.0045) },      // 均匀密度, 地雾基准高度, 高度衰减, 地雾密度
  uFogMax: { value: 0.84 }, uFogScatPow: { value: 6.0 },
  uCloudShade: { value: 0.5 },
  uSkyTop: { value: new THREE.Color(0.13, 0.34, 0.74) }, uSkyHor: { value: new THREE.Color(0.62, 0.78, 0.95) },
  uCloudLit: { value: new THREE.Color(1.15, 1.1155, 1.058) }, uCloudDark: { value: new THREE.Color(0.6, 0.66, 0.77) }, uCloudCov: { value: 0 },      // 云: 受光面 / 背光面 / 云量偏移(默认 = 山门白昼)
};
const v4s = (n) => Array.from({ length: n }, () => new THREE.Vector4());
// 建筑的接触暗影与灯(每座建筑在搭建时用 setAO / setLamps 填; 不填 = 没有, 画面不变)。Unity: 全局数组 _QYAoA/B/C、_QYLamp…(BuildKit.SetAO / SetLamps)
Object.assign(U, { uAoN: { value: 0 }, uAoA: { value: v4s(8) }, uAoB: { value: v4s(8) }, uAoC: { value: v4s(8) },
  uLampN: { value: 0 }, uLamp: { value: v4s(16) }, uLampBox: { value: new THREE.Vector4() }, uLampY: { value: new THREE.Vector4() }, uLampCol: { value: new THREE.Color(1, .62, .3) },
  uLampOutN: { value: 0 }, uLampOut: { value: v4s(16) } });
/** 接触暗影(廉价 AO): 最多 8 条, 每条 [类型, cx, cz, hx, hz, y0, y1, 强度, p1, p2, p3]。矩形 (cx,cz,hx,hz) 是墙面线。
 *  类型 0 挑檐: 檐底高 y1, p1 = 出檐, p2 = 向下淡出的高度 —— 檐下贴墙处(朝下 / 朝外的面)压暗;
 *  类型 1 接地: 底面高 y0, p1 = 水平范围, p2 = 竖向范围 —— 墙脚与墙根地面压暗;
 *  类型 2 室内: y0..y1, p1 = 层高, p2 = 顶棚压暗的高度, p3 = 顶棚再压暗多少 —— 屋里少了天光, 整体压暗 `强度`。 */
export function setAO(list) { U.uAoN.value = list.length; list.forEach((a, i) => { U.uAoA.value[i].set(a[1], a[2], a[3], a[4]); U.uAoB.value[i].set(a[5], a[6], a[0], a[7]); U.uAoC.value[i].set(a[8] ?? 0, a[9] ?? 0, a[10] ?? 0, 0); }); }
/** 灯: 室内灯 lamps = [[x, z, 离本层楼面的高度, 照射半径], …](每层同一组位置, 只照本层), box = [cx, cz, hx, hz](楼的内轮廓), y0 / storeyH / storeys, 亮度;
 *  室外灯 out = [[x, y, z, 半径], …](只照楼外)。最多各 16 盏。 */
export function setLamps(lamps, box, y0, storeyH, storeys, intensity, out = []) {
  U.uLampN.value = lamps.length; lamps.forEach((l, i) => U.uLamp.value[i].set(...l)); U.uLampBox.value.set(...box); U.uLampY.value.set(y0, storeyH, storeys, intensity);
  U.uLampOutN.value = out.length; out.forEach((l, i) => U.uLampOut.value[i].set(...l));
}
/** 改共享参数: 数 / [r,g,b] / [x,y,z,w]; uSunDir 自动归一化。 */
export function setU(o) { for (const k in o) { const u = U[k], v = o[k]; if (!u) continue; if (typeof v === 'number') u.value = v; else if (u.value.isColor) u.value.setRGB(v[0], v[1], v[2]); else if (k === 'uSunDir') u.value.set(v[0], v[1], v[2]).normalize(); else u.value.fromArray(v); } }
export const COMMON = /* glsl */`
uniform float uTime; uniform vec3 uSunDir, uSunCol, uFogCol, uFogScat; uniform vec4 uFog; uniform float uFogMax, uFogScatPow; uniform vec3 uSkyTop, uSkyHor;
float qyHash(vec3 p){ p = fract(p * 0.3183099 + 0.1); p *= 17.0; return fract(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float qyNoise(vec3 x){ vec3 i = floor(x), f = fract(x); f = f * f * (3.0 - 2.0 * f);
  return mix(mix(mix(qyHash(i), qyHash(i + vec3(1,0,0)), f.x), mix(qyHash(i + vec3(0,1,0)), qyHash(i + vec3(1,1,0)), f.x), f.y),
             mix(mix(qyHash(i + vec3(0,0,1)), qyHash(i + vec3(1,0,1)), f.x), mix(qyHash(i + vec3(0,1,1)), qyHash(i + vec3(1,1,1)), f.x), f.y), f.z); }
float qyFbm(vec3 p){ return qyNoise(p) * 0.5 + qyNoise(p * 2.03 + 7.1) * 0.25 + qyNoise(p * 4.1 + 13.7) * 0.125 + qyNoise(p * 8.3 + 3.3) * 0.0625; }
vec3 qyFogColor(vec3 dir){ float m = pow(clamp(dot(dir, uSunDir), 0.0, 1.0), uFogScatPow); return mix(uFogCol, uFogScat, m); }
float qyFogAmt(vec3 cam, vec3 wp){ vec3 d = wp - cam; float L = length(d); float k = max(uFog.z, 1e-4);
  float t = max(k * d.y, -40.0); float integ = abs(t) > 1e-3 ? (1.0 - exp(-t)) / t : 1.0;
  float base = exp(min(-k * (cam.y - uFog.y), 4.0));
  return min(1.0 - exp(-L * (uFog.x + uFog.w * base * integ)), uFogMax); }
vec3 qyApplyFog(vec3 c, vec3 wp){ return mix(c, qyFogColor(normalize(wp - cameraPosition)), qyFogAmt(cameraPosition, wp)); }
`;

// ---------------- 程序化表面: 花纹只依赖世界坐标 / 米制 uv ----------------
// ---------------- 程序化表面: 花纹只依赖世界坐标 / 米制 uv ----------------
// uKind: 0 素面石 1 广场环形铺地 2 条石/砖砌体(按法线选面) 3 筒瓦(uv 米制) 4 油饰木 5 山岩(平处长草) 6 青铜 7 松针 8 条石砌体(uv 米制)
//        19 石板路 20 泥土小径 21 卵石滩 22 山石崖壁 23 溪谷地表(山岩+崖壁+路+滩) 24 河石(surf_nature.js)
//        11 青绿彩画枋(沿 x) 14 青绿彩画枋(沿 x 或 z) 15 筒瓦(远处淡出, 釉面风化) 16 抹灰墙 17 城砖墙 18 墁地 12 木地板 13 槅扇窗(uv 米制, 窗纸透光 uEmit)。Unity 侧: QYSurf.shader 的 _Kind(另有 9 贴图 / 10 自发光)
export const SURF = /* glsl */`
uniform int uKind; uniform vec2 uBlk; uniform float uBump, uCloudShade, uEmit;
varying vec3 vWp; varying vec3 vNw; varying vec2 vUvQ;
struct QS { vec3 alb; float rough; float metal; float h; vec3 emit; };
// 大气透视: 蓝光先被散掉(远山发蓝), 散进来的光取该视线方向的天空色 → 远景自然融进天空
vec3 qyAerial(vec3 c, vec3 wp){ vec3 d = normalize(wp - cameraPosition); float a = qyFogAmt(cameraPosition, wp);
  vec3 T = pow(vec3(1.0 - a), vec3(0.88, 1.0, 1.2));
  vec3 sky = mix(mix(uSkyHor, uFogCol, 0.7), uFogScat, pow(clamp(dot(d, uSunDir), 0.0, 1.0), uFogScatPow));
  return c * T + sky * (1.0 - T); }
float qyH2(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
uniform int uAoN, uLampN, uLampOutN; uniform vec4 uAoA[8], uAoB[8], uAoC[8], uLamp[16], uLampOut[16], uLampBox, uLampY; uniform vec3 uLampCol;
float qySdRect(vec2 p, vec2 c, vec2 h){ vec2 d = abs(p - c) - h; return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0); }      // 到矩形边线的带符号距离(里面为负)
// 接触暗影(setAO 的说明): 返回 0..1 的遮蔽系数, 乘在底色上
float qyAO(vec3 p, vec3 n){
  float ao = 1.0;
  for (int i = 0; i < 8; i++) { if (i >= uAoN) break;
    vec4 A = uAoA[i], B = uAoB[i], C = uAoC[i]; float d = qySdRect(p.xz, A.xy, A.zw);
    if (B.z < 0.5) ao *= 1.0 - B.w * smoothstep(C.y, 0.0, B.y - p.y) * step(p.y, B.y + 0.3) * smoothstep(C.x, C.x * 0.25, d) * smoothstep(-0.6, -0.1, d) * (1.0 - smoothstep(0.2, 0.6, n.y));
    else if (B.z < 1.5) ao *= 1.0 - B.w * smoothstep(C.x, 0.0, abs(d)) * smoothstep(C.y, 0.0, p.y - B.x) * step(B.x - 0.3, p.y);
    else { float inside = smoothstep(0.3, -0.3, d) * step(B.x - 0.2, p.y) * step(p.y, B.y), yr = mod(p.y - B.x, C.x); ao *= 1.0 - inside * (B.w + C.z * smoothstep(C.x - C.y, C.x, yr)); }
  }
  return ao;
}
float qyLampAtt(vec3 L, vec3 n, float r){ float d2 = dot(L, L), a = max(0.0, 1.0 - d2 / (r * r)); return a * a / (1.0 + d2 * 0.12) * (0.35 + 0.65 * max(dot(n, L * inversesqrt(d2 + 1e-4)), 0.0)); }
// 灯(setLamps 的说明): 返回照到这一点的灯光(已乘颜色与亮度), 乘底色后加进自发光
vec3 qyLamps(vec3 p, vec3 n){
  float sum = 0.0, dbox = qySdRect(p.xz, uLampBox.xy, uLampBox.zw);
  if (dbox < 0.0) { float fl = floor((p.y - uLampY.x + 0.3) / max(uLampY.y, 0.01));
    if (fl >= 0.0 && fl < uLampY.z) for (int i = 0; i < 16; i++) { if (i >= uLampN) break; sum += qyLampAtt(vec3(uLamp[i].x, uLampY.x + fl * uLampY.y + uLamp[i].z, uLamp[i].y) - p, n, uLamp[i].w); } }
  else for (int i = 0; i < 16; i++) { if (i >= uLampOutN) break; sum += qyLampAtt(uLampOut[i].xyz - p, n, uLampOut[i].w); }
  return uLampCol * (sum * uLampY.w);
}
float qyJoint(float d, float w){ return smoothstep(w * 0.5, w * 0.5 + 0.012, d); }
#ifdef QY_NAT
${SURF_NAT}
#endif
QS qySurf(vec3 base, vec3 p, vec2 uv, vec3 n){
  QS s; s.alb = base; s.rough = 0.8; s.metal = 0.0; s.h = 0.0; s.emit = vec3(0.0);
  float mott = qyFbm(p * 1.7), fine = qyNoise(p * 23.0), big = qyFbm(p * 0.13 + 3.1);
  vec3 an = abs(n);
  if (uKind == 1) {
    float r = length(p.xz), ang = atan(p.z, p.x), ax = abs(p.x), id, dj;
    if (ax < 2.4 && r > 1.3) {      // 中轴御路: 两侧牙子石 + 三路大条石错缝
      if (ax > 2.05) { float v = p.z / 1.8; id = floor(v) + 91.0 * sign(p.x); dj = min(min(fract(v), 1.0 - fract(v)) * 1.8, min(ax - 2.05, 2.4 - ax)); }
      else { float cx = (p.x + 2.05) / 1.3667, col = floor(cx), v = p.z / 2.4 + col * 0.5; id = floor(v) * 7.0 + col + 300.0;
        dj = min(min(fract(cx), 1.0 - fract(cx)) * 1.3667, min(fract(v), 1.0 - fract(v)) * 2.4); }
      dj = min(dj, r - 1.3);
    } else if (r < 1.3) { id = 0.0; dj = 1.3 - r; }      // 天心石
    else { float ri = floor((r - 1.3) / 1.2), n9 = 9.0 * (ri + 1.0), t = ang / 6.2831853 * n9 + ri * 0.5; id = ri * 131.0 + floor(t) + 900.0;
      float f = fract((r - 1.3) / 1.2); dj = min(min(f, 1.0 - f) * 1.2, min(fract(t), 1.0 - fract(t)) * (6.2831853 * r / n9)); dj = min(dj, abs(ax - 2.4) + step(r, 1.3) * 9.0); }
    float lod = smoothstep(22.0, 85.0, length(p - cameraPosition));
    float hs = qyH2(vec2(id, id * 0.37 + 1.7)), jm = mix(qyJoint(dj, 0.014), 0.94, lod);
    vec3 slab = base * (0.84 + 0.3 * hs) * (0.88 + 0.24 * mott);
    slab = mix(slab, slab * vec3(1.07, 1.0, 0.9), step(0.6, qyH2(vec2(id * 1.3, 7.0))));      // 个别石料偏暖
    float damp = smoothstep(0.52, 0.8, big); slab *= 1.0 - 0.2 * damp;      // 潮斑
    float moss = (1.0 - jm) * smoothstep(0.35, 0.7, qyNoise(p * 0.9 + 11.0)) * smoothstep(10.0, 36.0, r);
    s.alb = mix(mix(base * 0.26, vec3(0.15, 0.21, 0.07), moss), slab, jm);
    float tread = 1.0 - smoothstep(0.8, 2.4, ax);      // 御路中间被脚步磨光
    s.rough = mix(0.96, mix(0.66, 0.88, hs) - 0.16 * damp - 0.14 * tread, jm);
    s.h = jm * 0.012 + (hs - 0.5) * 0.004 * jm + fine * 0.0012 + mott * 0.002;
  } else if (uKind == 2 || uKind == 8) {
    vec2 q = uKind == 8 ? uv : (an.y > 0.6 ? p.xz : (an.x > an.z ? vec2(p.z, p.y) : vec2(p.x, p.y)));
    bool tread = uBlk.y > 50.0;      // 踏步: 每级一排条石, 只有横向接缝, 逐级错缝
    float row = tread ? floor(p.y / 0.15 + 0.01) : floor(q.y / uBlk.y), u = q.x / uBlk.x + mod(row, 2.0) * 0.5, id = row * 17.0 + floor(u);
    float fv = fract(q.y / uBlk.y), dj = min(fract(u), 1.0 - fract(u)) * uBlk.x; if (!tread) dj = min(dj, min(fv, 1.0 - fv) * uBlk.y);
    float lod = smoothstep(22.0, 85.0, length(p - cameraPosition));
    float hs = qyH2(vec2(id, id * 0.61 + 3.3)), jm = mix(qyJoint(dj, 0.012), 0.94, lod);
    vec3 blk = base * (0.84 + 0.3 * hs) * (0.88 + 0.24 * mott) * (1.0 - 0.18 * smoothstep(0.52, 0.8, big));
    float streak = an.y < 0.6 ? smoothstep(0.5, 0.82, qyNoise(vec3(q.x * 2.6, q.y * 0.22, 7.0))) : 0.0;      // 立面雨水挂痕
    blk *= 1.0 - 0.28 * streak;
    float moss = (1.0 - jm) * smoothstep(0.4, 0.7, qyNoise(p * 1.1 + 4.0));
    s.alb = mix(mix(base * 0.28, vec3(0.15, 0.21, 0.07), moss), blk, jm);
    s.rough = mix(0.96, 0.72 + 0.2 * hs, jm); s.h = jm * 0.014 + (hs - 0.5) * 0.006 * jm + fine * 0.0015 + mott * 0.003;
  } else if (uKind == 3 || uKind == 15) {      // 筒瓦; 15 = 同样的瓦, 但远处(一垄瓦不足两三个像素)淡成平均色, 大片屋面不起摩尔纹
    float c = fract(uv.x / 0.26), tc = (c - 0.5) / 0.3, tube = sqrt(max(0.0, 1.0 - tc * tc)), lap = fract(uv.y / 0.34);
    if (uKind == 15) { float far = smoothstep(0.07, 0.22, fwidth(uv.x)); tube = mix(tube, 0.72, far); lap = mix(lap, 0.5, smoothstep(0.09, 0.28, fwidth(uv.y))); }
    float tid = floor(uv.x / 0.26) * 13.0 + floor(uv.y / 0.34), hs = qyH2(vec2(tid, tid * 0.71));
    if (uKind == 15) hs = mix(hs, 0.5, smoothstep(0.07, 0.22, fwidth(uv.x)));
    float valley = 1.0 - smoothstep(0.0, 0.5, tube);
    vec3 glaze = base * (0.72 + 0.56 * hs);
    if (uKind == 15) { float far = smoothstep(0.07, 0.22, fwidth(uv.x)), ridgeV = qyH2(vec2(floor(uv.x / 0.26), 2.0)), stain = smoothstep(0.5, 0.85, qyNoise(vec3(uv.x * 0.9, uv.y * 0.25, 5.0))), worn = smoothstep(0.58, 0.72, qyFbm(p * 0.5 + 3.0));
      glaze *= (0.86 + 0.28 * mix(ridgeV, 0.5, far)) * (1.0 - 0.3 * stain); glaze = mix(glaze, glaze * 0.55 + vec3(0.05, 0.045, 0.035), worn * 0.7); }      // 逐垄深浅 / 顺坡淌下的黑水痕 / 釉面剥蚀发乌
    s.alb = mix(glaze, glaze * 0.42 + vec3(0.03, 0.05, 0.02) * smoothstep(0.4, 0.7, mott), valley);
    s.rough = mix(0.26 + 0.25 * hs, 0.92, valley); s.h = tube * 0.045 + (1.0 - lap) * 0.014 + fine * 0.001;
    if (uKind == 15) s.rough = mix(s.rough, 0.9, smoothstep(0.58, 0.72, qyFbm(p * 0.5 + 3.0)) * 0.7);
  } else if (uKind == 4) {
    float grain = qyNoise(vec3(p.x * 3.0, p.y * 40.0, p.z * 3.0)), weather = smoothstep(0.45, 0.8, qyFbm(p * 0.8 + 5.0));
    s.alb = base * (0.86 + 0.24 * grain); s.alb = mix(s.alb, s.alb * 0.62 + vec3(0.05, 0.04, 0.035), weather * 0.55);
    s.rough = 0.42 + 0.38 * weather; s.h = grain * 0.0015;
  } else if (uKind == 11 || uKind == 14) {      // 彩画: 沿枋身一段青一段绿, 段间金线, 段心一枚菱花。11 = 枋沿世界 x(山门牌楼); 14 = 枋可沿 x 或 z(按面的朝向取)
    float u = ((uKind == 14 && an.x > an.z) ? p.z : p.x) / 2.4, f = fract(u), seg = floor(u), e = min(f, 1.0 - f) * 2.4;
    vec3 alt = base.g > base.b ? vec3(0.118, 0.2, 0.34) : vec3(0.133, 0.283, 0.243);
    vec3 col = mod(seg, 2.0) < 0.5 ? base : alt;
    float dia = abs(f - 0.5) * 2.4 / 0.34 + abs(fract(p.y * 1.1 + 0.25) - 0.5) / 0.2;
    col = mix(col, col * 1.3, smoothstep(1.0, 0.86, dia) * 0.5);
    float gold = max(1.0 - smoothstep(0.035, 0.05, e), (1.0 - smoothstep(0.012, 0.02, abs(e - 0.11))) * 0.9); gold = max(gold, (1.0 - smoothstep(0.03, 0.06, abs(dia - 1.0))) * 0.7);
    float grain = qyNoise(vec3(p.x * 3.0, p.y * 40.0, p.z * 3.0)), weather = smoothstep(0.45, 0.8, qyFbm(p * 0.8 + 5.0));
    col *= 0.86 + 0.24 * grain; col = mix(col, col * 0.62 + vec3(0.05, 0.04, 0.035), weather * 0.5);
    s.alb = mix(col, vec3(0.78, 0.58, 0.2), gold * (1.0 - weather * 0.5)); s.rough = mix(0.45 + 0.35 * weather, 0.34, gold); s.metal = gold * 0.85; s.h = grain * 0.0015 + gold * 0.002;
  } else if (uKind == 12) {      // 木地板: 长条木板(uBlk = 板长, 板宽)沿 x 铺, 各行随机错缝; 走得多的地方磨白
    vec2 q = an.y > 0.6 ? p.xz : (an.x > an.z ? vec2(p.z, p.y) : vec2(p.x, p.y));
    float row = floor(q.y / uBlk.y), u = q.x / uBlk.x + qyH2(vec2(row, 3.7)), id = row * 17.0 + floor(u);
    float fv = fract(q.y / uBlk.y), dj = min(min(fract(u), 1.0 - fract(u)) * uBlk.x, min(fv, 1.0 - fv) * uBlk.y);
    float lod = smoothstep(18.0, 70.0, length(p - cameraPosition));
    float hs = qyH2(vec2(id, id * 0.61 + 3.3)), jm = mix(qyJoint(dj, 0.008), 0.95, lod);
    float grain = qyNoise(vec3(q.x * 2.2 + hs * 9.0, q.y * 46.0, hs * 5.0)), wear = smoothstep(0.4, 0.75, qyFbm(p * 0.35 + 2.0));
    vec3 wood = base * (0.78 + 0.34 * hs) * (0.84 + 0.26 * grain); wood = mix(wood, wood * 1.25 + vec3(0.03, 0.025, 0.02), wear * 0.45);
    s.alb = mix(base * 0.22, wood, jm); s.rough = mix(0.95, 0.5 + 0.3 * wear + 0.1 * hs, jm); s.h = jm * 0.006 + grain * 0.0012 + (hs - 0.5) * 0.002 * jm;
  } else if (uKind == 13) {      // 槅扇窗: uv 米制(x 沿窗宽, y 自窗底), uBlk = (一扇宽, 窗高)。边梃抹头 + 裙板 + 绦环板 + 方格棂心; 棂间窗纸透着屋里的灯(uEmit)
    float lw = uBlk.x, hh = uBlk.y, lx = mod(uv.x, lw), ex = min(lx, lw - lx), ey = min(uv.y, hh - uv.y);
    float skirt = hh * 0.24, band = hh * 0.31, aa = fwidth(uv.x) + fwidth(uv.y);
    float frame = 1.0 - smoothstep(0.075, 0.085 + aa, min(ex, ey));
    frame = max(frame, 1.0 - smoothstep(0.035, 0.045 + aa, abs(uv.y - skirt))); frame = max(frame, 1.0 - smoothstep(0.035, 0.045 + aa, abs(uv.y - band)));
    vec2 gq = vec2(lx - 0.08, uv.y - band) / 0.2; vec2 gd = (0.5 - abs(fract(gq) - 0.5)) * 0.2;
    float aw = max(aa * 0.75, 0.002), bar = 1.0 - smoothstep(0.02 - aw, 0.02 + aw, min(gd.x, gd.y)); bar = mix(bar, 0.36, smoothstep(0.04, 0.16, aa));
    float panel = step(uv.y, band), woodM = max(frame, mix(bar, 1.0, panel));
    float fld = panel * smoothstep(0.16, 0.2, ex) * smoothstep(0.05, 0.09, min(abs(uv.y - skirt), min(uv.y, abs(uv.y - band))));      // 裙板 / 绦环板的起鼓板心
    float grain = qyNoise(vec3(p.x * 3.0, p.y * 40.0, p.z * 3.0)), weather = smoothstep(0.45, 0.8, qyFbm(p * 0.8 + 5.0));
    vec3 wood = base * (0.86 + 0.24 * grain) * (1.0 + 0.12 * fld); wood = mix(wood, wood * 0.62 + vec3(0.05, 0.04, 0.035), weather * 0.55);
    float leaf = floor(uv.x / lw), lamp = 0.55 + 0.45 * qyNoise(vec3(p.x * 0.23 + leaf, p.y * 0.31, p.z * 0.23)), soot = qyNoise(vec3(uv.x * 1.3, uv.y * 0.9, 4.0));
    vec3 paper = vec3(0.74, 0.66, 0.5) * (0.75 + 0.25 * soot);
    s.alb = mix(paper, wood, woodM); s.rough = mix(0.9, 0.42 + 0.38 * weather, woodM); s.h = woodM * 0.012 + fld * 0.006 + grain * 0.0012;
    s.emit = vec3(1.0, 0.56, 0.24) * uEmit * lamp * (0.55 + 0.45 * soot) * (1.0 - woodM);
  } else if (uKind == 16) {      // 抹灰墙(红墙): 大片深浅不匀 + 细砂粒 + 雨痕 + 局部褪色; uBlk = (层高, 墙裙高): 墙裙之上溅水泛白, 零星剥落露出灰泥底(层高 ≤ 2 = 不分层)
    float cloud = qyFbm(p * 0.45 + 7.0), streak = an.y < 0.6 ? smoothstep(0.62, 0.92, qyNoise(vec3((p.x + p.z) * 1.7, p.y * 0.12, 3.0))) : 0.0;
    float yr = uBlk.x > 2.0 ? mod(p.y, uBlk.x) : p.y, splash = smoothstep(uBlk.y + 1.5, uBlk.y, yr) * step(an.y, 0.6);
    s.alb = base * (0.8 + 0.34 * cloud) * (0.93 + 0.14 * fine) * (1.0 - 0.2 * streak);
    s.alb = mix(s.alb, s.alb * vec3(1.06, 0.9, 0.86) + 0.025, smoothstep(0.55, 0.8, big) * 0.5);
    s.alb = mix(s.alb, s.alb * 0.8 + vec3(0.11, 0.095, 0.085), splash * (0.35 + 0.4 * mott));
    float peel = smoothstep(0.735, 0.76, qyFbm(p * 0.8 + 31.0) + 0.1 * splash) * step(an.y, 0.6);
    s.alb = mix(s.alb, vec3(0.3, 0.27, 0.245) * (0.8 + 0.3 * fine), peel * 0.85);
    s.rough = 0.84 + 0.12 * fine; s.h = mott * 0.002 + fine * 0.001 - peel * 0.005;
  } else if (uKind == 17) {      // 城砖墙: 错缝 + 白灰缝; 逐块深浅(过火砖青黑, 后补的砖偏黄), 成片修补, 墙根返潮发黑, 淌下来的水痕; 远处按像素大小淡出砖缝
    vec2 q = an.y > 0.6 ? p.xz : (an.x > an.z ? vec2(p.z, p.y) : vec2(p.x, p.y));
    float row = floor(q.y / uBlk.y), u = q.x / uBlk.x + mod(row, 2.0) * 0.5 + qyH2(vec2(row, 1.3)) * 0.12, id = row * 17.0 + floor(u);
    float fv = fract(q.y / uBlk.y), dj = min(min(fract(u), 1.0 - fract(u)) * uBlk.x, min(fv, 1.0 - fv) * uBlk.y);
    float lod = smoothstep(0.02, 0.09, fwidth(q.x) + fwidth(q.y));
    float hs = qyH2(vec2(id, id * 0.61 + 3.3)), hb = qyH2(vec2(id * 1.7, 9.1)), jm = mix(qyJoint(dj, 0.016), 0.9, lod);
    vec3 blk = base * (0.78 + 0.4 * mix(hs, 0.5, lod)) * (0.88 + 0.24 * mott);
    blk = mix(blk, blk * vec3(0.62, 0.66, 0.74), step(0.86, hb) * (1.0 - lod)); blk = mix(blk, blk * vec3(1.18, 1.08, 0.9), step(hb, 0.1) * (1.0 - lod));
    blk = mix(blk, blk * vec3(1.1, 1.04, 0.94) + 0.012, smoothstep(0.6, 0.66, qyFbm(p * 0.09 + 17.0)) * 0.6);
    float wallF = step(an.y, 0.6), damp = smoothstep(2.6, 0.2, p.y + (qyNoise(vec3(q.x * 0.35, 0.0, 3.0)) - 0.5) * 1.6) * wallF, streak = wallF * smoothstep(0.55, 0.9, qyNoise(vec3(q.x * 1.9, q.y * 0.16, 7.0)));
    blk *= (1.0 - 0.42 * damp) * (1.0 - 0.22 * streak);
    s.alb = mix(mix(vec3(0.5, 0.48, 0.44), base * 0.3, 0.35 + 0.5 * damp), blk, jm);
    s.rough = mix(0.95, 0.78 + 0.16 * hs - 0.2 * damp, jm); s.h = jm * 0.012 + (hs - 0.5) * 0.005 * jm * (1.0 - lod) + fine * 0.0015 + mott * 0.003;
  } else if (uKind == 18) {      // 墁地(院落 / 广场): 砖石错缝(uBlk) + 高低不平 + 走出来的磨白 + 开裂的砖 + 积灰浮土 + 潮斑 + 烟熏 + 零星血迹
    vec2 q = p.xz; float row = floor(q.y / uBlk.y), u = q.x / uBlk.x + mod(row, 2.0) * 0.5, id = row * 17.0 + floor(u);
    float fv = fract(q.y / uBlk.y), dj = min(min(fract(u), 1.0 - fract(u)) * uBlk.x, min(fv, 1.0 - fv) * uBlk.y);
    float lod = smoothstep(0.03, 0.14, fwidth(q.x) + fwidth(q.y));
    float hs = qyH2(vec2(id, id * 0.61 + 3.3)), hb = qyH2(vec2(id * 1.3, 4.7)), jm = mix(qyJoint(dj, 0.018 + 0.02 * hb), 0.92, lod);
    float wear = qyFbm(p * 0.07 + 2.0), dust = smoothstep(0.45, 0.75, qyFbm(p * 0.21 + 9.0)), damp = smoothstep(0.58, 0.8, big);
    vec3 slab = base * (0.8 + 0.36 * mix(hs, 0.5, lod)) * (0.86 + 0.26 * mott);
    slab = mix(slab, slab * vec3(1.08, 1.0, 0.88), step(0.7, hb) * (1.0 - lod));
    float crack = step(0.9, hs) * (1.0 - lod) * (1.0 - smoothstep(0.0, 0.03, abs((fract(u) - 0.5) * uBlk.x + (qyNoise(vec3(q * 3.0, 1.0)) - 0.5) * 0.3)));
    slab = mix(slab, slab * 1.22 + 0.02, smoothstep(0.5, 0.75, wear) * 0.5); slab = mix(slab, vec3(0.36, 0.31, 0.25), dust * 0.45); slab *= 1.0 - 0.22 * damp;
    float blood = smoothstep(0.74, 0.8, qyFbm(p * 0.33 + 41.0)) * smoothstep(0.3, 0.6, qyNoise(p * 2.1 + 3.0)), soot = smoothstep(0.7, 0.85, qyFbm(p * 0.045 + 77.0));
    slab = mix(slab, vec3(0.2, 0.035, 0.03), blood * 0.7) * (1.0 - 0.45 * soot);
    s.alb = mix(mix(base * 0.24, vec3(0.3, 0.26, 0.2), dust), slab, jm * (1.0 - crack));
    s.rough = mix(0.96, clamp(0.7 + 0.2 * hs - 0.25 * damp + 0.15 * dust - 0.3 * blood, 0.2, 1.0), jm);
    s.h = jm * 0.014 + ((hs - 0.5) * 0.008 + (hb - 0.5) * 0.006) * jm * (1.0 - lod) + fine * 0.0015 + mott * 0.003 - crack * 0.01;
#ifdef QY_NAT
  } else if (uKind >= 19 && uKind != 23) {      // 19 石板路 20 泥土小径 21 卵石滩 22 山石崖壁 24 河石(见 surf_nature.js)
    s = qyNatKind(uKind, base, p, uv, n);
#endif
  } else if (uKind == 5 || uKind == 23) {
    float warp = qyFbm(p * 0.05) * 14.0, strata = qyNoise(vec3(1.7, (p.y + warp) * 0.55, 2.3)), ridged = 1.0 - abs(2.0 * qyFbm(p * 0.22) - 1.0);
    vec3 rock = base * (0.62 + 0.6 * strata) * (0.78 + 0.44 * mott); rock = mix(rock, rock * vec3(1.12, 0.97, 0.8), big);
    float wall = 1.0 - smoothstep(0.3, 0.7, n.y);      // 陡壁: 竖向水痕 + 发黑
    rock *= 1.0 - 0.38 * wall * smoothstep(0.42, 0.75, qyNoise(vec3(p.x * 0.5, p.y * 0.05, p.z * 0.5)));
    float g = smoothstep(0.74, 0.9, n.y + (mott - 0.5) * 0.3);
    vec3 grass = vec3(0.105, 0.155, 0.055) * (0.7 + 0.6 * qyNoise(p * 2.3)) * mix(vec3(1.0), vec3(1.3, 1.12, 0.72), big);
    grass = mix(grass, vec3(0.045, 0.085, 0.04), smoothstep(0.42, 0.62, qyFbm(p * 0.07 + 2.0)));      // 成片的林子(远看的深色块)
    float bed = qyNoise(vec3(3.1, (p.y + warp * 0.6) * 2.4, 5.7));      // 细层理: 一道道水平岩层
    rock *= 0.8 + 0.4 * bed; rock *= 1.0 - 0.45 * smoothstep(0.55, 0.2, ridged) * wall;      // 岩缝压暗
    rock = mix(rock, vec3(0.2, 0.21, 0.1) * (0.6 + 0.8 * fine), smoothstep(0.55, 0.75, qyFbm(p * 0.35 + 9.0)) * (0.25 + 0.5 * (1.0 - wall)));      // 苔与地衣
    rock = mix(rock, vec3(0.05, 0.085, 0.04), wall * smoothstep(0.6, 0.72, qyFbm(p * 0.16 + 21.0)) * 0.85);      // 崖壁上挂着的灌木丛
    s.alb = mix(rock, grass, g); s.rough = mix(0.9, 1.0, g); s.h = (ridged * 0.3 + bed * 0.12 + fine * 0.02 + mott * 0.08) * (1.0 - g * 0.75);
#ifdef QY_NAT
    if (uKind == 23) qyNatGround(s, p, n);
#endif
         // 23 溪谷地表 = 山岩 + 崖壁 + 路 + 滩
  } else if (uKind == 6) {
    float pat = smoothstep(0.42, 0.7, qyFbm(p * 3.0));
    s.alb = mix(base, vec3(0.16, 0.34, 0.28), pat * 0.6); s.rough = mix(0.36, 0.82, pat); s.metal = 1.0 - pat * 0.65; s.h = mott * 0.002;
  } else if (uKind == 7) {
    float cl = qyNoise(p * 3.2), tip = qyNoise(p * 14.0);
    s.alb = base * (0.35 + 0.8 * cl + 0.5 * tip * tip) * mix(0.4, 1.2, n.y * 0.5 + 0.5); s.alb = mix(s.alb, s.alb * vec3(1.35, 1.25, 0.6), smoothstep(0.6, 0.9, tip) * 0.5); s.rough = 0.95; s.h = cl * 0.12 + tip * 0.05;
  } else {
    float streak = an.y < 0.6 ? smoothstep(0.5, 0.82, qyNoise(vec3((p.x + p.z) * 2.6, p.y * 0.22, 7.0))) : 0.0;
    s.alb = base * (0.84 + 0.32 * mott) * (1.0 - 0.18 * smoothstep(0.5, 0.8, big)) * (1.0 - 0.25 * streak); s.rough = 0.78 + 0.18 * fine; s.h = mott * 0.004 + fine * 0.0012;
  }
  s.alb *= 1.0 - uCloudShade * smoothstep(0.5, 0.74, qyFbm(vec3(p.xz * 0.0042 + uTime * 0.004, 9.0)));      // 云影
  if (uAoN > 0) s.alb *= qyAO(p, n);      // 接触暗影
  if (uLampN + uLampOutN > 0) s.emit += s.alb * (1.0 - s.metal) * qyLamps(p, n);      // 灯照亮周围
  return s;
}`;

export function surfMat(kind, color, o = {}) {
  const m = new THREE.MeshStandardMaterial({ color, roughness: 1, metalness: 1, side: o.side ?? THREE.FrontSide }); if (kind >= 19) m.defines = { QY_NAT: 1 };      // 19+ 的花纹代码很长, 只编进用到它的材质
  const own = { uKind: { value: kind }, uBlk: { value: new THREE.Vector2(...(o.blk ?? [1.2, 0.4])) }, uBump: { value: o.bump ?? 1.5 }, uEmit: { value: o.emit ?? 0 } };
  m.onBeforeCompile = (sh) => {
    Object.assign(sh.uniforms, U, own);
    sh.vertexShader = sh.vertexShader.replace('#include <common>', '#include <common>\nvarying vec3 vWp; varying vec3 vNw; varying vec2 vUvQ;')
      .replace('#include <project_vertex>', `#include <project_vertex>
        vec4 wpq = vec4(transformed, 1.0); vec3 nq = objectNormal;
        #ifdef USE_INSTANCING
          wpq = instanceMatrix * wpq; nq = mat3(instanceMatrix) * nq;
        #endif
        vWp = (modelMatrix * wpq).xyz; vNw = normalize(mat3(modelMatrix) * nq); vUvQ = uv;`);
    sh.fragmentShader = sh.fragmentShader.replace('#include <common>', '#include <common>\n' + COMMON + SURF)
      .replace('#include <color_fragment>', '#include <color_fragment>\n QS S = qySurf(diffuseColor.rgb, vWp, vUvQ, normalize(vNw)); diffuseColor.rgb = S.alb; totalEmissiveRadiance += S.emit;\n if (uKind == 7) { float rim = 1.0 - abs(dot(normalize(vNw), normalize(cameraPosition - vWp))); if (qyNoise(vWp * 16.0) * 0.7 + qyNoise(vWp * 37.0) * 0.45 < rim * 1.2 - 0.22) discard; }')
      .replace('#include <roughnessmap_fragment>', '#include <roughnessmap_fragment>\n roughnessFactor = clamp(S.rough, 0.04, 1.0);')
      .replace('#include <metalnessmap_fragment>', '#include <metalnessmap_fragment>\n metalnessFactor = S.metal;')
      .replace('#include <normal_fragment_maps>', `#include <normal_fragment_maps>
        { float bf = uBump * (1.0 - smoothstep(50.0, 160.0, length(vViewPosition)));
          vec2 dH = vec2(dFdx(S.h), dFdy(S.h)) * bf; vec3 sx = dFdx(-vViewPosition), sy = dFdy(-vViewPosition);
          vec3 r1 = cross(sy, normal), r2 = cross(normal, sx); float det = dot(sx, r1);
          normal = normalize(abs(det) * normal - sign(det) * (dH.x * r1 + dH.y * r2)); }`)
      .replace('#include <opaque_fragment>', '#include <opaque_fragment>\n gl_FragColor.rgb = qyAerial(gl_FragColor.rgb, vWp);');
  };
  return m;
}

// ---------------- 建模小工具(移植到 C# 时一一对应: BuildKit.cs) ----------------
// ---------------- 建模小工具(移植到 C# 时一一对应) ----------------
export const parts = {}; let XF = null, PID = -1, RUIN = false;
/** 之后 put/limb 进来的几何都记在部件 id 名下(-1 = 不属于任何可破坏部件); ruin = true 表示这是该部件打坏后才出现的残骸。 */
export function part(id = -1, ruin = false) { PID = id; RUIN = ruin; }
export function put(key, g, x = 0, y = 0, z = 0, ry = 0, rx = 0, rz = 0) {
  g.applyMatrix4(new THREE.Matrix4().makeRotationFromEuler(new THREE.Euler(rx, ry, rz, 'YXZ')).setPosition(x, y, z));
  if (XF) { g.applyMatrix4(XF.m); if (g.userData.uvM) { const u = g.attributes.uv; for (let i = 0; i < u.count; i++) u.setXY(i, u.getX(i) * XF.s, u.getY(i) * XF.s); } }
  g.userData.pid = PID; g.userData.ruin = RUIN; (parts[key] ||= []).push(g); return g;
}
/** 整体放大摆放: 在 fn 里按原点建模, 放大 S 倍后移到 (x,y,z)。米制 uv(瓦)跟着放大, 瓦的真实尺寸不变。 */
export function scaled(S, x, y, z, fn) { XF = { m: new THREE.Matrix4().makeTranslation(x, y, z).multiply(new THREE.Matrix4().makeScale(S, S, S)), s: S }; fn(); XF = null; }
/** 局部坐标摆放: 在 fn 里按原点建模(+z 为正面), 绕 y 转 ry 后移到 (x,y,z)。拒马、床弩这类带朝向的东西用。 */
export function placed(x, y, z, ry, fn) { XF = { m: new THREE.Matrix4().makeRotationY(ry).setPosition(x, y, z), s: 1 }; fn(); XF = null; }
/** 两点之间的一段圆台(树干/枝)。 */
export function limb(key, a, b, ra, rb, seg = 6) {
  const A = new THREE.Vector3(...a), B = new THREE.Vector3(...b), d = B.clone().sub(A), len = d.length(), g = new THREE.CylinderGeometry(rb, ra, len, seg);
  g.applyMatrix4(new THREE.Matrix4().makeRotationFromQuaternion(new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, 1, 0), d.normalize())).setPosition(A.add(B).multiplyScalar(.5)));
  g.userData.pid = PID; g.userData.ruin = RUIN; (parts[key] ||= []).push(g);
}
export const box = (w, h, d) => new THREE.BoxGeometry(w, h, d);
export const cyl = (r1, r2, h, seg = 18) => new THREE.CylinderGeometry(r1, r2, h, seg);
export const lathe = (pts, seg = 24) => new THREE.LatheGeometry(pts.map(p => new THREE.Vector2(p[0], p[1])), seg);
export const ball = (r, ws = 10, hs = 8) => new THREE.SphereGeometry(r, ws, hs);
export const fr = (x) => x - Math.floor(x), lerp = (a, b, t) => a + (b - a) * t;
export const sstep = (a, b, x) => { const t = Math.min(1, Math.max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
export function h2(x, y) { return fr(Math.sin(x * 127.1 + y * 311.7) * 43758.5453); }
export function n2(x, y) { const ix = Math.floor(x), iy = Math.floor(y); let fx = x - ix, fy = y - iy; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
  return lerp(lerp(h2(ix, iy), h2(ix + 1, iy), fx), lerp(h2(ix, iy + 1), h2(ix + 1, iy + 1), fx), fy); }
export const fbm2 = (x, y) => n2(x, y) * .5 + n2(x * 2.03 + 7.1, y * 2.03 + 3.3) * .25 + n2(x * 4.1 + 13.7, y * 4.1 + 1.9) * .125 + n2(x * 8.3 + 3.3, y * 8.3 + 5.1) * .0625;
let seed = 7; export const rnd = () => { seed = (seed * 16807) % 2147483647; return seed / 2147483647; };
export function reseed(n) { seed = n; }

/** 庑殿顶: 檐口矩形 W×D(y=0), 正脊长 L 高 H; 举折(k>1 上陡下缓) + 翼角起翘 lift / 出翘。uv = (沿檐口米数, 顺坡米数), 供筒瓦花纹。 */
export function hipRoof(Wd, D, Hh, L, lift = .5, k = 1.9, nu = 24, nv = 10) {
  const a = Wd / 2, b = D / 2, l = L / 2, pos = [], uv = [], idx = [];
  const pt = (R, E, s, tc) => { const out = 1 + .06 * tc ** 3 * s; return [lerp(R[0], E[0], s) * out, Hh * (1 - s) ** k + lift * tc ** 3 * s * s, lerp(R[1], E[1], s) * out]; };
  const face = (R0, R1, E0, E1) => {
    const base = pos.length / 3, alongX = Math.abs(E1[0] - E0[0]) > Math.abs(E1[1] - E0[1]);
    for (let j = 0; j <= nv; j++) for (let i = 0; i <= nu; i++) {
      const t = i / nu, s = j / nv, R = [lerp(R0[0], R1[0], t), lerp(R0[1], R1[1], t)], E = [lerp(E0[0], E1[0], t), lerp(E0[1], E1[1], t)];
      const p = pt(R, E, s, Math.abs(t * 2 - 1)); pos.push(...p); uv.push(alongX ? p[0] : p[2], s * Math.hypot(Hh, E[0] - R[0], E[1] - R[1]));
    }
    for (let j = 0; j < nv; j++) for (let i = 0; i < nu; i++) { const p = base + j * (nu + 1) + i, q = p + nu + 1; idx.push(p, q, p + 1, p + 1, q, q + 1); }
  };
  face([-l, 0], [l, 0], [-a, b], [a, b]); face([l, 0], [-l, 0], [a, -b], [-a, -b]); face([l, 0], [l, 0], [a, b], [a, -b]); face([-l, 0], [-l, 0], [-a, -b], [-a, b]);
  const g = new THREE.BufferGeometry(); g.setIndex(idx); g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.computeVertexNormals(); g.userData.uvM = true;
  g.userData.hips = [[1, 1], [1, -1], [-1, 1], [-1, -1]].map(([sx, sz]) => { const c = []; for (let j = 0; j <= 8; j++) { const p = pt([sx * l, 0], [sx * a, sz * b], j / 8, 1); c.push(new THREE.Vector3(p[0], p[1] + .06, p[2])); } return c; });
  return g;
}
/** 一座屋顶: 瓦面 + 正脊 + 鸱吻 + 四条垂脊 + 檐椽 + 望板。(x,y,z) 是檐口中心。 */
export function roofAt(x, y, z, Wd, D, Hh, L, lift) {
  const g = hipRoof(Wd, D, Hh, L, lift); const hips = g.userData.hips; put('tile', g, x, y, z);
  put('ridge', box(L + .5, .34, .24), x, y + Hh + .1, z);
  for (const s of [-1, 1]) { put('ridge', box(.3, .8, .28), x + s * (L / 2 + .16), y + Hh + .42, z, 0, 0, -s * .28); put('ridge', box(.22, .34, .24), x + s * (L / 2 + .4), y + Hh + .86, z, 0, 0, -s * .9); }
  for (const c of hips) { put('ridge', new THREE.TubeGeometry(new THREE.CatmullRomCurve3(c), 12, .1, 6), x, y, z); const e = c[c.length - 1]; put('ridge', box(.2, .3, .2), x + e.x, y + e.y + .12, z + e.z); }
  const a = Wd / 2, b = D / 2;
  for (let px = -a + .25; px <= a - .25; px += .34) for (const s of [-1, 1]) put('wood', box(.1, .1, 1.0), x + px, y - .07, z + s * (b - .55));
  for (let pz = -b + .25; pz <= b - .25; pz += .34) for (const s of [-1, 1]) put('wood', box(1.0, .1, .1), x + s * (a - .55), y - .07, z + pz);
  put('ridge', box(Wd - 1.1, .1, D - 1.1), x, y - .16, z);      // 望板: 素色, 不画彩画
}
/** 一排斗拱(沿 x): 坐斗 → 拱/翘 → 三升 → 上层拱/翘。 */
export function dougong(x0, x1, y, z) {
  const n = Math.max(2, Math.round((x1 - x0) / .86));
  for (let i = 0; i <= n; i++) {
    const x = lerp(x0, x1, i / n);
    put('paintB', box(.34, .2, .34), x, y + .1, z); put('paintG', box(1.0, .14, .16), x, y + .27, z); put('paintG', box(.16, .14, 1.1), x, y + .27, z);
    for (const d of [-.42, 0, .42]) put('paintB', box(.24, .13, .24), x + d, y + .41, z);
    put('paintG', box(1.5, .14, .16), x, y + .55, z); put('paintG', box(.16, .14, 1.7), x, y + .55, z);
  }
}
/** 望柱 + 栏板一段, 从 A 到 B(水平), y 为地面。 */
export function balustrade(ax, az, bx, bz, y) {
  const dx = bx - ax, dz = bz - az, len = Math.hypot(dx, dz), ry = Math.atan2(-dz, dx), mx = (ax + bx) / 2, mz = (az + bz) / 2;
  put('stone', box(.24, 1.25, .24), ax, y + .625, az, ry); put('stone', lathe([[0, 0], [.13, .02], [.15, .1], [.1, .2], [.13, .26], [.07, .36], [0, .4]], 10), ax, y + 1.25, az);
  put('stone', box(len - .24, .16, .3), mx, y + .08, mz, ry); put('stone', box(len - .24, .5, .08), mx, y + .45, mz, ry); put('stone', box(len - .24, .1, .14), mx, y + 1.0, mz, ry);
  put('stone', box(len - .24, .07, .13), mx, y + .7, mz, ry); put('stone', box(len - .5, .26, .12), mx, y + .43, mz, ry);      // 栏板: 上框 + 中间浮雕心
  for (const t of [.25, .5, .75]) put('stone', cyl(.05, .07, .24, 8), lerp(ax, bx, t), y + .83, lerp(az, bz, t));
}
export function lantern(x, z, y = 0) {
  put('stone', box(.72, .24, .72), x, y + .12, z); put('stone', cyl(.15, .19, 1.1, 8), x, y + .79, z); put('stone', box(.62, .12, .62), x, y + 1.4, z);
  put('stone', box(.44, .44, .44), x, y + 1.68, z); put('glow', box(.3, .26, .46), x, y + 1.68, z); put('glow', box(.46, .26, .3), x, y + 1.68, z);
  put('stone', cyl(0, .56, .4, 4), x, y + 2.1, z, Math.PI / 4); put('stone', ball(.09, 8, 6), x, y + 2.34, z);
}
/** THREE.TorusGeometry: 圆环(浑天仪的环)。r 环半径, t 管半径。 */
export const torus = (r, t, rs = 8, ts = 48) => new THREE.TorusGeometry(r, t, rs, ts);

// ---------------- 通用建筑构件(山门之后加的; C# 对应 BuildKit 同名函数) ----------------
/** 收分的方台: 底 w×d, 顶 tw×td, 高 h(砖石墙身的收分、残骸堆)。 */
export function frust(w, h, d, tw, td) {
  const g = box(w, h, d), p = g.attributes.position;
  for (let i = 0; i < p.count; i++) if (p.getY(i) > 0) p.setXYZ(i, p.getX(i) * tw / w, p.getY(i), p.getZ(i) * td / d);
  g.computeVertexNormals(); return g;
}
/** 竖直的面板 w×h(xy 平面, 朝 +z, 底边在 y=0), uv 为米(x: 0..w, y: 0..h) —— 槅扇窗(材质 13)用。 */
export function panel(w, h) {
  const g = new THREE.PlaneGeometry(w, h), u = g.attributes.uv; g.translate(0, h / 2, 0);
  for (let i = 0; i < u.count; i++) u.setXY(i, u.getX(i) * w, u.getY(i) * h);
  return g;
}
/** 两点之间的方木(截面 w 宽 × h 高, 不带侧滚): 梁、楼梯帮、扶手。 */
export function bar(key, a, b, w, h) {
  const dx = b[0] - a[0], dy = b[1] - a[1], dz = b[2] - a[2], len = Math.hypot(dx, dy, dz);
  return put(key, box(w, h, len), (a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2, Math.atan2(dx, dz), -Math.asin(dy / len));
}
/** 沿折线的圆管(戗脊)。 */
export const tube = (pts, r, seg = 12) => new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts.map(p => new THREE.Vector3(...p))), seg, r, 6);
/** 远山: 一座石峰(山门远峰的做法, 简化)。rb 山脚半径, hgt 高, sd 噪声种子。 */
export function peak(key, cx, y0, cz, rb, hgt, sd) {
  const g = new THREE.CylinderGeometry(1, 1, 1, 28, 12, true), p = g.attributes.position;
  for (let k = 0; k < p.count; k++) { const an = Math.atan2(p.getZ(k), p.getX(k)), t = p.getY(k) + .5, ca = Math.cos(an), sa = Math.sin(an);
    const rad = rb * (.03 + .97 * (1 - t) ** .85) * (.45 + 1.1 * fbm2(ca * 1.1 + sd, sa * 1.1 + t * 1.5)); p.setXYZ(k, ca * rad, t * hgt * (.75 + .5 * fbm2(ca * 2 + sd * 1.3, sa * 2)), sa * rad); }      // 山脊高低不齐, 山脚进退不一
  g.computeVertexNormals(); return put(key, g, cx, y0, cz);
}
/** 一排斗拱, 从 A 到 B(水平任意方向), sc 整体放大; 每攒: 坐斗 → 拱/翘 → 三升 → 上层拱/翘。攒距约 .86×sc, 两端各留半个攒距(相邻两段接起来不重叠)。 */
export function dougongLine(ax, az, bx, bz, y, sc = 1) {
  const dx = bx - ax, dz = bz - az, len = Math.hypot(dx, dz), ry = Math.atan2(-dz, dx), n = Math.max(1, Math.round(len / (.86 * sc))), ux = dx / len, uz = dz / len;
  for (let i = 0; i < n; i++) {
    const t = (i + .5) / n, x = lerp(ax, bx, t), z = lerp(az, bz, t);
    put('paintB', box(.34 * sc, .2 * sc, .34 * sc), x, y + .1 * sc, z, ry); put('paintG', box(1.0 * sc, .14 * sc, .16 * sc), x, y + .27 * sc, z, ry); put('paintG', box(.16 * sc, .14 * sc, 1.1 * sc), x, y + .27 * sc, z, ry);
    for (const d of [-.42, 0, .42]) put('paintB', box(.24 * sc, .13 * sc, .24 * sc), x + d * sc * ux, y + .41 * sc, z + d * sc * uz, ry);
    put('paintG', box(1.5 * sc, .14 * sc, .16 * sc), x, y + .55 * sc, z, ry); put('paintG', box(.16 * sc, .14 * sc, 1.7 * sc), x, y + .55 * sc, z, ry);
  }
}
/** 披檐(腰檐)一段的瓦面: 贴着墙面的一条斜坡。A→B 是墙面线(檐的上沿, 高 y+rise); 檐口在墙外 out 米处、高 y; (nx,nz) 是墙面朝外的法线。
 *  ea / eb: A 端 / B 端是不是转角 —— 转角端檐口再伸出 out 米成 45° 斜接, 并起翘 lift(翼角)。举折 k>1: 上陡下缓。uv = (沿檐米数, 顺坡米数), 配筒瓦材质(3)。
 *  返回的几何带 userData.hipA / hipB(转角斜接线上的点, 做戗脊用)。 */
export function eave(ax, az, bx, bz, nx, nz, y, out, rise, ea, eb, lift = .9, k = 1.6, nv = 6) {
  const dx = bx - ax, dz = bz - az, len = Math.hypot(dx, dz), ux = dx / len, uz = dz / len, nu = Math.max(2, Math.ceil(len / 1.0)), Lc = 7.0;
  const eax = ax + nx * out - (ea ? ux * out : 0), eaz = az + nz * out - (ea ? uz * out : 0), ebx = bx + nx * out + (eb ? ux * out : 0), ebz = bz + nz * out + (eb ? uz * out : 0);
  const elen = Math.hypot(ebx - eax, ebz - eaz), slope = Math.hypot(out, rise), pos = [], uv = [], idx = [];
  const pt = (t, s) => { const tx = lerp(ax, bx, t), tz = lerp(az, bz, t), ex = lerp(eax, ebx, t), ez = lerp(eaz, ebz, t);
    const ta = ea ? Math.max(0, 1 - t * elen / Lc) : 0, tb = eb ? Math.max(0, 1 - (1 - t) * elen / Lc) : 0, tc = ta ** 3 + tb ** 3;
    return [lerp(tx, ex, s), y + rise * (1 - s) ** k + lift * tc * s * s, lerp(tz, ez, s)]; };      // 相邻两面的檐在 45° 斜接线上取到同一点, 严丝合缝
  for (let j = 0; j <= nv; j++) for (let i = 0; i <= nu; i++) { const p = pt(i / nu, j / nv); pos.push(...p); uv.push((p[0] - ax) * ux + (p[2] - az) * uz, j / nv * slope); }
  const flip = nz * ux - nx * uz < 0;
  for (let j = 0; j < nv; j++) for (let i = 0; i < nu; i++) { const p = j * (nu + 1) + i, q = p + nu + 1; if (flip) idx.push(p, p + 1, q, p + 1, q + 1, q); else idx.push(p, q, p + 1, p + 1, q, q + 1); }
  const g = new THREE.BufferGeometry(); g.setIndex(idx); g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.computeVertexNormals(); g.userData.uvM = true;
  const hip = (t) => { const c = []; for (let j = 0; j <= 6; j++) { const p = pt(t, j / 6); c.push([p[0], p[1] + .08, p[2]]); } return c; };
  g.userData.hipA = ea ? hip(0) : null; g.userData.hipB = eb ? hip(1) : null;
  return g;
}

// ---------------- 合并成网格: 每个材质键一个 Mesh ----------------
export const meshes = {};
export const dead = new Set();
/** 按材质表 M 把 parts 合并成网格(每个键一个)。已毁部件(dead 里的 id)的几何不进网格, 它的残骸(ruin)才进 —— 网页上打坏部件就重新合并一次;
 *  Unity 上不重建网格: 部件号写在顶点 uv1 里, 着色器按「已毁部件表」裁掉(见 BuildKit.cs / QYSurf.shader)。 */
export function finish(M, only = null) {
  for (const k in parts) {
    if (only && !only.has(k)) continue;
    const gs = parts[k].filter(g => g.userData.pid < 0 ? true : dead.has(g.userData.pid) === !!g.userData.ruin);
    if (meshes[k]) { scene.remove(meshes[k]); meshes[k].geometry.dispose(); delete meshes[k]; }
    if (!gs.length) continue;
    const m = new THREE.Mesh(mergeGeometries(gs, false), M[k]); m.castShadow = k != 'glow'; m.receiveShadow = k != 'glow'; scene.add(m); meshes[k] = m;
  }
}
/** 打坏 / 复原部件(id 数组): 重新合并受影响的材质键。 */
export function setDead(M, ids, on = true) {
  const idset = new Set(ids), keys = new Set(); for (const id of ids) on ? dead.add(id) : dead.delete(id);
  for (const k in parts) if (parts[k].some(g => idset.has(g.userData.pid))) keys.add(k);
  finish(M, keys);
}

// ---------------- 天空 ----------------
export const skyMat = new THREE.ShaderMaterial({ uniforms: U, side: THREE.BackSide, depthWrite: false,
  vertexShader: 'varying vec3 vDir; void main(){ vDir = position; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }',
  fragmentShader: COMMON + /* glsl */`varying vec3 vDir; uniform vec3 uCloudLit, uCloudDark; uniform float uCloudCov;
  void main(){ vec3 d = normalize(vDir); float t = clamp(d.y, 0.0, 1.0); vec3 c = mix(uSkyHor, uSkyTop, pow(t, 0.55));
    float sd = max(dot(d, uSunDir), 0.0); c += uSunCol * (pow(sd, 900.0) * 8.0 + pow(sd, 40.0) * 0.25 + pow(sd, 6.0) * 0.1);
    if (d.y > 0.01) { vec2 q = d.xz / (d.y + 0.12) * 1.4; float n = qyFbm(vec3(q * 1.3 + uTime * 0.004, 3.0)), n2 = qyFbm(vec3(q * 3.1, 7.0));
      float cl = smoothstep(0.5, 0.74, n + n2 * 0.25 - 0.08 + uCloudCov), lit = smoothstep(0.3, 0.9, qyFbm(vec3(q * 1.3 + uSunDir.xz * 0.2, 3.0)));
      c = mix(c, mix(uCloudLit, uCloudDark, lit * 0.75), cl * smoothstep(0.01, 0.2, d.y)); }
    c = mix(qyFogColor(d), c, smoothstep(-0.02, 0.14, d.y)); gl_FragColor = vec4(c, 1.0); }` });
export const sky = new THREE.Mesh(new THREE.SphereGeometry(1, 32, 16), skyMat); sky.scale.setScalar(3000); sky.frustumCulled = false; scene.add(sky);

// ---------------- 光: 一盏带阴影的主光 + 天空环境图(PMREM); 半球光只建不加(山门第 9 轮就是这样定的画面, 要用再 scene.add(hemi)) ----------------
export let sun = null, hemi = null, sunDist = 260;
export function makeLights(o = {}) {
  sun = new THREE.DirectionalLight(o.color ?? new THREE.Color(1.0, 0.85, 0.64), o.intensity ?? 4.8); sun.castShadow = true; sun.shadow.mapSize.set(4096, 4096);
  const e = o.extent ?? 95; Object.assign(sun.shadow.camera, { left: -e, right: e, top: e, bottom: -e, near: 10, far: o.far ?? 560 }); sun.shadow.bias = -0.0004; sun.shadow.normalBias = 0.06;
  sun.target.position.set(...(o.target ?? [0, 4, -30])); scene.add(sun, sun.target); sunDist = o.dist ?? 260;
  hemi = new THREE.HemisphereLight(new THREE.Color(0.5, 0.66, 1.0), new THREE.Color(0.52, 0.42, 0.3), 0.72);
  const pm = new THREE.PMREMGenerator(renderer), es = new THREE.Scene(), s2 = new THREE.Mesh(sky.geometry, skyMat); s2.scale.setScalar(900); es.add(s2); scene.environment = pm.fromScene(es, 0, 1, 2000).texture; scene.environmentIntensity = o.env ?? 0.55;
  return sun;
}

// ---------------- 后处理: AO → 泛光 → 调色暗角 → 输出 ----------------
export let composer = null, gtao = null, bloom = null, grade = null;
export function makePost(o = {}) {
composer = new EffectComposer(renderer); composer.setSize(W, H); composer.addPass(new RenderPass(scene, camera));
gtao = new GTAOPass(scene, camera, W, H); gtao.updateGtaoMaterial({ radius: 0.7, distanceExponent: 1.6, thickness: 1.2, scale: 1.1, samples: 16 }); composer.addPass(gtao);
bloom = new UnrealBloomPass(new THREE.Vector2(W, H), o.bloom ?? 0.3, 0.7, o.bloomTh ?? 0.95); composer.addPass(bloom);
grade = new ShaderPass({ uniforms: { tDiffuse: { value: null }, uVig: { value: 0.34 }, uSat: { value: 1.16 }, uCon: { value: 1.1 }, uLift: { value: new THREE.Vector3(0.0, 0.004, 0.01) } },
  vertexShader: 'varying vec2 vUv; void main(){ vUv = uv; gl_Position = vec4(position.xy, 0.0, 1.0); }',
  fragmentShader: 'uniform sampler2D tDiffuse; uniform float uVig, uSat, uCon; uniform vec3 uLift; varying vec2 vUv; void main(){ vec3 c = texture2D(tDiffuse, vUv).rgb; float l = dot(c, vec3(0.2126, 0.7152, 0.0722)); c = mix(vec3(l), c, uSat) + uLift * (1.0 - smoothstep(0.0, 0.4, l)); c = 0.18 * pow(max(c, vec3(0.0)) / 0.18, vec3(uCon)) * mix(vec3(0.94, 0.99, 1.08), vec3(1.05, 1.0, 0.93), smoothstep(0.05, 0.8, l)); c *= 1.0 - uVig * smoothstep(0.35, 1.0, length(vUv - 0.5) * 1.3); gl_FragColor = vec4(c, 1.0); }' });
composer.addPass(grade); composer.addPass(new OutputPass());
}

// ---------------- 调试接口(window.LAB) ----------------
let auto = true, tFixed = null;
export function frame(t) { U.uTime.value = t; sky.position.copy(camera.position); sun.position.copy(sun.target.position).addScaledVector(U.uSunDir.value, sunDist); composer.render(); }
function loop(ms) { if (auto) frame(tFixed ?? ms / 1000); requestAnimationFrame(loop); }
export function cam(px, py, pz, tx, ty, tz, fov) { camera.position.set(px, py, pz); camera.lookAt(tx, ty, tz); if (fov) { camera.fov = fov; camera.updateProjectionMatrix(); } }
/** 开始渲染循环并挂上 window.LAB: view('a') 切机位, set({uXxx: …}) 改共享参数, await shot('名字') 存图到 shots/。extra 里放各页自己的东西。 */
export function startLab(VIEWS, first, extra = {}) {
  cam(...VIEWS[first]); requestAnimationFrame(loop);
  window.LAB = Object.assign({
    U, THREE, scene, camera, renderer, composer, bloom, gtao, grade, sun, hemi, meshes, parts, cam, VIEWS,
    view(k) { cam(...VIEWS[k]); },
    set: setU,
    async shot(name, t = 10) { auto = false; frame(t); frame(t); const blob = await new Promise(r => renderer.domElement.toBlob(r, 'image/jpeg', 0.9)); await fetch('/shot?name=' + name, { method: 'POST', body: blob }); auto = true; return name + ' ' + blob.size; },
  }, extra);
  return window.LAB;
}
