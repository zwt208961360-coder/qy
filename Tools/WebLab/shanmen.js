// 青云 · 山门建模台: 纯代码建模 + 程序化材质, 在浏览器里调好再移植到 Unity。
// 约定同 lab.js: 共享参数 uXxx 对应 QYAtmo.hlsl 的 _QYXxx; qyHash/qyNoise/qyFbm 与 QYAtmo.hlsl 完全一致。
// 建模按真实营造逻辑: 圜丘式环形铺地(每环 9 的倍数) + 中轴御路 + 望柱栏板 + 垂带踏跺 + 四柱三间三楼牌楼(夹杆石/额枋/花板/斗拱/庑殿顶)。
// 移植要点: (1) 几何全部由 box/cyl/lathe/hipRoof 这几个生成函数拼成 → C# 里一一对应; (2) 材质花纹全在 qySurf(世界坐标) 里 → 移到 QYToon 的细节路径。
import * as THREE from 'three';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
import { GTAOPass } from 'three/addons/postprocessing/GTAOPass.js';
import { ShaderPass } from 'three/addons/postprocessing/ShaderPass.js';
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';

const W = 1280, H = 720;
const renderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
renderer.setSize(W, H); renderer.setPixelRatio(1); renderer.toneMapping = THREE.ACESFilmicToneMapping; renderer.toneMappingExposure = 1.04;
renderer.shadowMap.enabled = true; renderer.shadowMap.type = THREE.PCFSoftShadowMap;
document.body.appendChild(renderer.domElement);
const scene = new THREE.Scene();
const camera = new THREE.PerspectiveCamera(50, W / H, 0.2, 4000);

// ---------------- 共享参数(与 ShanmenDay.Params 对应) ----------------
const U = {
  uTime: { value: 0 },
  uSunDir: { value: new THREE.Vector3(-0.78, 0.42, 0.3).normalize() },
  uSunCol: { value: new THREE.Color(1.6, 1.36, 1.04) },
  uFogCol: { value: new THREE.Color(0.52, 0.63, 0.78) },
  uFogScat: { value: new THREE.Color(1.0, 0.88, 0.7) },
  uFog: { value: new THREE.Vector4(0.00042, -34.0, 0.045, 0.0045) },      // 均匀密度, 地雾基准高度, 高度衰减, 地雾密度
  uFogMax: { value: 0.84 }, uFogScatPow: { value: 6.0 },
  uCloudShade: { value: 0.5 },
  uSkyTop: { value: new THREE.Color(0.13, 0.34, 0.74) }, uSkyHor: { value: new THREE.Color(0.62, 0.78, 0.95) },
};
const COMMON = /* glsl */`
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
// uKind: 0 素面石 1 广场环形铺地 2 条石砌体(按法线选面) 3 筒瓦(uv 米制) 4 油饰木 5 山岩(平处长草) 6 青铜 7 松针 8 条石砌体(uv 米制)
const SURF = /* glsl */`
uniform int uKind; uniform vec2 uBlk; uniform float uBump, uCloudShade;
varying vec3 vWp; varying vec3 vNw; varying vec2 vUvQ;
struct QS { vec3 alb; float rough; float metal; float h; };
// 大气透视: 蓝光先被散掉(远山发蓝), 散进来的光取该视线方向的天空色 → 远景自然融进天空
vec3 qyAerial(vec3 c, vec3 wp){ vec3 d = normalize(wp - cameraPosition); float a = qyFogAmt(cameraPosition, wp);
  vec3 T = pow(vec3(1.0 - a), vec3(0.88, 1.0, 1.2));
  vec3 sky = mix(mix(uSkyHor, uFogCol, 0.7), uFogScat, pow(clamp(dot(d, uSunDir), 0.0, 1.0), uFogScatPow));
  return c * T + sky * (1.0 - T); }
float qyH2(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float qyJoint(float d, float w){ return smoothstep(w * 0.5, w * 0.5 + 0.012, d); }
QS qySurf(vec3 base, vec3 p, vec2 uv, vec3 n){
  QS s; s.alb = base; s.rough = 0.8; s.metal = 0.0; s.h = 0.0;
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
  } else if (uKind == 3) {
    float c = fract(uv.x / 0.26), tc = (c - 0.5) / 0.3, tube = sqrt(max(0.0, 1.0 - tc * tc)), lap = fract(uv.y / 0.34);
    float tid = floor(uv.x / 0.26) * 13.0 + floor(uv.y / 0.34), hs = qyH2(vec2(tid, tid * 0.71));
    float valley = 1.0 - smoothstep(0.0, 0.5, tube);
    vec3 glaze = base * (0.72 + 0.56 * hs);
    s.alb = mix(glaze, glaze * 0.42 + vec3(0.03, 0.05, 0.02) * smoothstep(0.4, 0.7, mott), valley);
    s.rough = mix(0.26 + 0.25 * hs, 0.92, valley); s.h = tube * 0.045 + (1.0 - lap) * 0.014 + fine * 0.001;
  } else if (uKind == 4) {
    float grain = qyNoise(vec3(p.x * 3.0, p.y * 40.0, p.z * 3.0)), weather = smoothstep(0.45, 0.8, qyFbm(p * 0.8 + 5.0));
    s.alb = base * (0.86 + 0.24 * grain); s.alb = mix(s.alb, s.alb * 0.62 + vec3(0.05, 0.04, 0.035), weather * 0.55);
    s.rough = 0.42 + 0.38 * weather; s.h = grain * 0.0015;
  } else if (uKind == 11) {      // 彩画: 沿枋身(世界 x)一段青一段绿, 段间金线, 段心一枚菱花
    float u = p.x / 2.4, f = fract(u), seg = floor(u), e = min(f, 1.0 - f) * 2.4;
    vec3 alt = base.g > base.b ? vec3(0.118, 0.2, 0.34) : vec3(0.133, 0.283, 0.243);
    vec3 col = mod(seg, 2.0) < 0.5 ? base : alt;
    float dia = abs(f - 0.5) * 2.4 / 0.34 + abs(fract(p.y * 1.1 + 0.25) - 0.5) / 0.2;
    col = mix(col, col * 1.3, smoothstep(1.0, 0.86, dia) * 0.5);
    float gold = max(1.0 - smoothstep(0.035, 0.05, e), (1.0 - smoothstep(0.012, 0.02, abs(e - 0.11))) * 0.9); gold = max(gold, (1.0 - smoothstep(0.03, 0.06, abs(dia - 1.0))) * 0.7);
    float grain = qyNoise(vec3(p.x * 3.0, p.y * 40.0, p.z * 3.0)), weather = smoothstep(0.45, 0.8, qyFbm(p * 0.8 + 5.0));
    col *= 0.86 + 0.24 * grain; col = mix(col, col * 0.62 + vec3(0.05, 0.04, 0.035), weather * 0.5);
    s.alb = mix(col, vec3(0.78, 0.58, 0.2), gold * (1.0 - weather * 0.5)); s.rough = mix(0.45 + 0.35 * weather, 0.34, gold); s.metal = gold * 0.85; s.h = grain * 0.0015 + gold * 0.002;
  } else if (uKind == 5) {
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
  return s;
}`;

function surfMat(kind, color, o = {}) {
  const m = new THREE.MeshStandardMaterial({ color, roughness: 1, metalness: 1, side: o.side ?? THREE.FrontSide });
  const own = { uKind: { value: kind }, uBlk: { value: new THREE.Vector2(...(o.blk ?? [1.2, 0.4])) }, uBump: { value: o.bump ?? 1.5 } };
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
      .replace('#include <color_fragment>', '#include <color_fragment>\n QS S = qySurf(diffuseColor.rgb, vWp, vUvQ, normalize(vNw)); diffuseColor.rgb = S.alb;\n if (uKind == 7) { float rim = 1.0 - abs(dot(normalize(vNw), normalize(cameraPosition - vWp))); if (qyNoise(vWp * 16.0) * 0.7 + qyNoise(vWp * 37.0) * 0.45 < rim * 1.2 - 0.22) discard; }')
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

// ---------------- 建模小工具(移植到 C# 时一一对应) ----------------
const parts = {}; let XF = null;
function put(key, g, x = 0, y = 0, z = 0, ry = 0, rx = 0, rz = 0) {
  g.applyMatrix4(new THREE.Matrix4().makeRotationFromEuler(new THREE.Euler(rx, ry, rz, 'YXZ')).setPosition(x, y, z));
  if (XF) { g.applyMatrix4(XF.m); if (g.userData.uvM) { const u = g.attributes.uv; for (let i = 0; i < u.count; i++) u.setXY(i, u.getX(i) * XF.s, u.getY(i) * XF.s); } }
  (parts[key] ||= []).push(g); return g;
}
/** 整体放大摆放: 在 fn 里按原点建模, 放大 S 倍后移到 (x,y,z)。米制 uv(瓦)跟着放大, 瓦的真实尺寸不变。 */
function scaled(S, x, y, z, fn) { XF = { m: new THREE.Matrix4().makeTranslation(x, y, z).multiply(new THREE.Matrix4().makeScale(S, S, S)), s: S }; fn(); XF = null; }
/** 两点之间的一段圆台(树干/枝)。 */
function limb(key, a, b, ra, rb, seg = 6) {
  const A = new THREE.Vector3(...a), B = new THREE.Vector3(...b), d = B.clone().sub(A), len = d.length(), g = new THREE.CylinderGeometry(rb, ra, len, seg);
  g.applyMatrix4(new THREE.Matrix4().makeRotationFromQuaternion(new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, 1, 0), d.normalize())).setPosition(A.add(B).multiplyScalar(.5)));
  (parts[key] ||= []).push(g);
}
const box = (w, h, d) => new THREE.BoxGeometry(w, h, d);
const cyl = (r1, r2, h, seg = 18) => new THREE.CylinderGeometry(r1, r2, h, seg);
const lathe = (pts, seg = 24) => new THREE.LatheGeometry(pts.map(p => new THREE.Vector2(p[0], p[1])), seg);
const ball = (r, ws = 10, hs = 8) => new THREE.SphereGeometry(r, ws, hs);
const fr = (x) => x - Math.floor(x), lerp = (a, b, t) => a + (b - a) * t;
const sstep = (a, b, x) => { const t = Math.min(1, Math.max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
function h2(x, y) { return fr(Math.sin(x * 127.1 + y * 311.7) * 43758.5453); }
function n2(x, y) { const ix = Math.floor(x), iy = Math.floor(y); let fx = x - ix, fy = y - iy; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
  return lerp(lerp(h2(ix, iy), h2(ix + 1, iy), fx), lerp(h2(ix, iy + 1), h2(ix + 1, iy + 1), fx), fy); }
const fbm2 = (x, y) => n2(x, y) * .5 + n2(x * 2.03 + 7.1, y * 2.03 + 3.3) * .25 + n2(x * 4.1 + 13.7, y * 4.1 + 1.9) * .125 + n2(x * 8.3 + 3.3, y * 8.3 + 5.1) * .0625;
let seed = 7; const rnd = () => { seed = (seed * 16807) % 2147483647; return seed / 2147483647; };

/** 庑殿顶: 檐口矩形 W×D(y=0), 正脊长 L 高 H; 举折(k>1 上陡下缓) + 翼角起翘 lift / 出翘。uv = (沿檐口米数, 顺坡米数), 供筒瓦花纹。 */
function hipRoof(Wd, D, Hh, L, lift = .5, k = 1.9, nu = 24, nv = 10) {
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
function roofAt(x, y, z, Wd, D, Hh, L, lift) {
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
function dougong(x0, x1, y, z) {
  const n = Math.max(2, Math.round((x1 - x0) / .86));
  for (let i = 0; i <= n; i++) {
    const x = lerp(x0, x1, i / n);
    put('paintB', box(.34, .2, .34), x, y + .1, z); put('paintG', box(1.0, .14, .16), x, y + .27, z); put('paintG', box(.16, .14, 1.1), x, y + .27, z);
    for (const d of [-.42, 0, .42]) put('paintB', box(.24, .13, .24), x + d, y + .41, z);
    put('paintG', box(1.5, .14, .16), x, y + .55, z); put('paintG', box(.16, .14, 1.7), x, y + .55, z);
  }
}
/** 四柱三间三楼牌楼, 立在 (0,y0,z0), 面朝 +z。 */
function pailou(y0, z0) {
  const cx = [3.3, 8.0];
  for (const s of [-1, 1]) for (let i = 0; i < 2; i++) {
    const x = s * cx[i], hCol = i == 0 ? 8.8 : 7.1;
    put('wood', cyl(.3, .33, hCol, 20), x, y0 + hCol / 2, z0);      // 柱(略收分)
    put('stone', box(1.15, 2.0, 1.5), x, y0 + 1.0, z0); put('stone', box(1.3, .3, 1.7), x, y0 + .15, z0); put('iron', box(1.19, .1, 1.54), x, y0 + 1.5, z0); put('iron', box(1.19, .1, 1.54), x, y0 + .7, z0);      // 夹杆石 + 铁箍
    for (const f of [-1, 1]) { put('stone', box(.7, .5, .9), x, y0 + .25, z0 + f * 1.15); put('stone', cyl(.52, .52, .36, 24), x, y0 + .98, z0 + f * 1.12, 0, 0, Math.PI / 2); put('stone', cyl(.2, .2, .44, 16), x, y0 + .98, z0 + f * 1.12, 0, 0, Math.PI / 2); }      // 抱鼓石
  }
  const bay = (xa, xb, yb, top) => {      // 一间: 小额枋 / 折柱花板 / 大额枋 / 平板枋 / 斗拱
    const w = xb - xa, xm = (xa + xb) / 2;
    put('paintG', box(w, .5, .42), xm, y0 + yb, z0); put('gold', box(w - .7, .06, .46), xm, y0 + yb - .16, z0);
    put('paintB', box(w - .6, top ? 1.3 : .9, .14), xm, y0 + yb + (top ? .9 : .7), z0);
    const nz = Math.round(w / 1.1); for (let i = 1; i < nz; i++) put('wood', box(.16, top ? 1.3 : .9, .2), xa + w * i / nz, y0 + yb + (top ? .9 : .7), z0);
    const yb2 = yb + (top ? 1.9 : 1.5);
    put('paintG', box(w, .66, .5), xm, y0 + yb2, z0); put('gold', box(w - .7, .06, .54), xm, y0 + yb2 + .2, z0); put('gold', box(w - .7, .06, .54), xm, y0 + yb2 - .2, z0);
    put('paintB', box(w + .6, .2, .74), xm, y0 + yb2 + .43, z0);
    dougong(xa - .1, xb + .1, y0 + yb2 + .53, z0);
    return yb2 + .53 + .66;
  };
  const yc = bay(-3.3, 3.3, 6.5, true); roofAt(0, y0 + yc, z0, 9.4, 3.8, 1.75, 5.6, .55);
  for (const s of [-1, 1]) { const ys = bay(s > 0 ? 3.3 : -8.0, s > 0 ? 8.0 : -3.3, 5.1, false); roofAt(s * 5.9, y0 + ys, z0, 7.0, 3.3, 1.35, 3.8, .5); }
  for (const f of [-1, 1]) { put('plaque', new THREE.PlaneGeometry(2.7, 1.25), 0, y0 + 7.42, z0 + f * .14, f < 0 ? Math.PI : 0, .1); put('gold', box(2.9, 1.45, .06), 0, y0 + 7.42, z0 + f * .1, 0, f * .1); }
}
/** 望柱 + 栏板一段, 从 A 到 B(水平), y 为地面。 */
function balustrade(ax, az, bx, bz, y) {
  const dx = bx - ax, dz = bz - az, len = Math.hypot(dx, dz), ry = Math.atan2(-dz, dx), mx = (ax + bx) / 2, mz = (az + bz) / 2;
  put('stone', box(.24, 1.25, .24), ax, y + .625, az, ry); put('stone', lathe([[0, 0], [.13, .02], [.15, .1], [.1, .2], [.13, .26], [.07, .36], [0, .4]], 10), ax, y + 1.25, az);
  put('stone', box(len - .24, .16, .3), mx, y + .08, mz, ry); put('stone', box(len - .24, .5, .08), mx, y + .45, mz, ry); put('stone', box(len - .24, .1, .14), mx, y + 1.0, mz, ry);
  put('stone', box(len - .24, .07, .13), mx, y + .7, mz, ry); put('stone', box(len - .5, .26, .12), mx, y + .43, mz, ry);      // 栏板: 上框 + 中间浮雕心
  for (const t of [.25, .5, .75]) put('stone', cyl(.05, .07, .24, 8), lerp(ax, bx, t), y + .83, lerp(az, bz, t));
}
function lantern(x, z, y = 0) {
  put('stone', box(.72, .24, .72), x, y + .12, z); put('stone', cyl(.15, .19, 1.1, 8), x, y + .79, z); put('stone', box(.62, .12, .62), x, y + 1.4, z);
  put('stone', box(.44, .44, .44), x, y + 1.68, z); put('glow', box(.3, .26, .46), x, y + 1.68, z); put('glow', box(.46, .26, .3), x, y + 1.68, z);
  put('stone', cyl(0, .56, .4, 4), x, y + 2.1, z, Math.PI / 4); put('stone', ball(.09, 8, 6), x, y + 2.34, z);
}
function pine(x, y, z, hgt) {      // 黄山松式: 弯干 + 平展的枝 + 扁平松针团(底平顶圆)
  const lean = rnd() * 6.28, bend = .08 + rnd() * .22, segs = 6, r0 = .12 + hgt * .022, P = [], near = Math.hypot(x, z) < 110;
  for (let i = 0; i <= segs; i++) { const t = i / segs; P.push([x + Math.cos(lean) * bend * hgt * t * t, y + hgt * t, z + Math.sin(lean) * bend * hgt * t * t]); }
  for (let i = 0; i < segs; i++) limb('bark', P[i], P[i + 1], r0 * (1 - .78 * i / segs), r0 * (1 - .78 * (i + 1) / segs), 7);
  const pad = (cx, cy, cz, rx, ry, rz, yaw) => {      // 一团松针 = 十来个小团簇挤在一个扁椭球里(底平), 轮廓才碎
    if (!near) { const g = ball(1, 9, 6), p = g.attributes.position;      // 远树(离圆台中心 110 米外): 每团松针只用一个扁球, 省顶点
      for (let i = 0; i < p.count; i++) { const vx = p.getX(i), vy = p.getY(i), vz = p.getZ(i), f = .72 + .56 * n2(vx * 2.1 + cx, vz * 2.1 + cz + vy * 1.3); p.setXYZ(i, vx * f * rx, (vy < 0 ? vy * .3 : vy) * f * ry * .8, vz * f * rz); }
      g.computeVertexNormals(); put('needle', g, cx, cy, cz, yaw); return; }
    const nL = 9 + Math.floor(rnd() * 6), cy_ = Math.cos(yaw), sy_ = Math.sin(yaw);
    for (let q = 0; q < nL; q++) { const a = rnd() * 6.2831853, rr = Math.sqrt(rnd()) * .8, lx = Math.cos(a) * rr * rx, lz = Math.sin(a) * rr * rz, ly = (rnd() * .5) * ry * (1 - rr * rr * .7), sz = (.26 + rnd() * .24) * Math.max(rx, rz) * (1.05 - rr * .45);
      const g = ball(1, 7, 5), p = g.attributes.position;
      for (let i = 0; i < p.count; i++) { const vx = p.getX(i), vy = p.getY(i), vz = p.getZ(i), f = .78 + .44 * n2(vx * 2.6 + cx + q, vz * 2.6 + cz + vy * 1.7); p.setXYZ(i, vx * f * sz, (vy < 0 ? vy * .22 : vy * .42) * f * sz, vz * f * sz); }
      g.computeVertexNormals(); put('needle', g, cx + lx * cy_ + lz * sy_, cy + ly, cz - lx * sy_ + lz * cy_, rnd() * 3); } };
  const tiers = 5 + Math.floor(rnd() * 4);
  for (let k = 0; k < tiers; k++) { const t = .42 + .55 * k / (tiers - 1), i = Math.min(segs - 1, Math.floor(t * segs)), f = t * segs - i, b = [lerp(P[i][0], P[i + 1][0], f), lerp(P[i][1], P[i + 1][1], f), lerp(P[i][2], P[i + 1][2], f)];
    const a = lean + k * 2.4 + rnd() * 1.2, L = hgt * (.46 - .3 * t) * (.7 + rnd() * .6), e = [b[0] + Math.cos(a) * L, b[1] + L * (.12 + rnd() * .12), b[2] + Math.sin(a) * L];
    limb('bark', b, e, r0 * .32 * (1.2 - t), r0 * .1, 5);
    pad(e[0], e[1] + L * .08, e[2], L * .78, L * .3, L * .6, -a); if (rnd() < .6) pad(lerp(b[0], e[0], .5), lerp(b[1], e[1], .5) + L * .1, lerp(b[2], e[2], .5), L * .5, L * .24, L * .42, -a + .6); }
  const T = P[segs]; pad(T[0], T[1], T[2], hgt * .2, hgt * .1, hgt * .18, rnd() * 3);
}

// ---------------- 匾额 ----------------
const pc = document.createElement('canvas'); pc.width = 540; pc.height = 250; const pg = pc.getContext('2d');
pg.fillStyle = '#0b1a33'; pg.fillRect(0, 0, 540, 250); pg.strokeStyle = '#c9a24a'; pg.lineWidth = 10; pg.strokeRect(12, 12, 516, 226);
pg.fillStyle = '#e2bd62'; pg.font = 'bold 170px KaiTi, STKaiti, "Kaiti SC", serif'; pg.textAlign = 'center'; pg.textBaseline = 'middle'; pg.fillText('青雲', 270, 132);
const ptex = new THREE.CanvasTexture(pc); ptex.colorSpace = THREE.SRGBColorSpace; ptex.anisotropy = 8;
const plaqueMat = new THREE.MeshStandardMaterial({ map: ptex, roughness: .45, metalness: .2 });

// ---------------- 地形: 山顶削平成台, 北高南低 ----------------
const ZS = -4.6;      // 北侧建筑整体北移: 游戏里半径 44 米的圆台是平的可走区, 踏跺必须从圆台外沿(z=-44.6)起步
const STAIR2 = { z0: -80.5 + ZS, n: 170, rise: .15, run: .35 };
const stair2Y = (z) => 4.5 + Math.min(STAIR2.n * STAIR2.rise, Math.max(0, (STAIR2.z0 - z) / STAIR2.run * STAIR2.rise));
function hT(x, z) {      // 山岬: 广场在断崖边, 东西南三面落入云海; 北面主峰升起, 石阶沿中轴的谷上山
  const r = Math.hypot(x, z), ax = Math.abs(x), n = fbm2(x * .01, z * .01);
  const rid = 1 - Math.abs(2 * fbm2(x * .022 + 9, z * .022 + 4) - 1), rid2 = 1 - Math.abs(2 * fbm2(x * .07 + 3, z * .07 + 8) - 1);
  const north = sstep(-50, -260, z) * sstep(-470, -330, z), fall = sstep(47, 88, r) * (1 - sstep(-25, -95, z));
  const wx = x + 34 * fbm2(x * .008 + 5, z * .008), wz = z + 34 * fbm2(x * .008, z * .008 + 7);      // 域扭曲, 让岩脊不走直线
  const crag = (1 - Math.abs(2 * fbm2(wx * .03, wz * .03) - 1)) ** 2.2, summit = .55 + .9 * fbm2(x * .006 + 1, z * .006 + 2);
  let h = -4 + north * 175 * summit * (.45 + .55 * sstep(0, 130, ax)) - fall * 90 + (n - .5) * 34 * (.15 + north + fall * .5) + rid * 14 * (north + fall * .7) + rid2 * 4.5 * (north + fall)
    + crag * (north * 58 + fall * 20) + fbm2(wx * .1 + 2, wz * .1 + 6) * 8 * (north + fall);
  { const band = 24, q = h / band, f = q - Math.floor(q); h = lerp(h, (Math.floor(q) + sstep(.38, .62, f)) * band, .72 * Math.max(north, fall * .8)); }      // 台地化: 一层层绝壁 + 可以长树的平台
  h = lerp(h, -1.0, sstep(53, 46, r));
  const zz = z - ZS;
  if (zz < -49 && zz > -84) h = lerp(h, 4.2, sstep(37, 31, ax) * sstep(-49, -51, zz) * sstep(-84, -81, zz));
  if (zz < -80 && zz > -142) h = lerp(h, stair2Y(z) - .5, sstep(12, 6, ax));
  if (zz < -138 && zz > -172) h = lerp(h, 29.6, sstep(26, 19, ax) * sstep(-138, -141, zz) * sstep(-172, -167, zz));
  return h;
}

// ================= 搭场景 =================
// 广场: 圆台 R=44, 台帮条石, 台面环形铺地
const R = 44;
{ const top = new THREE.CircleGeometry(R, 128); top.rotateX(-Math.PI / 2); put('paving', top, 0, 0, 0);
  const wall = new THREE.CylinderGeometry(R, R + .5, 5, 128, 1, true); const uvA = wall.attributes.uv; for (let i = 0; i < uvA.count; i++) uvA.setXY(i, uvA.getX(i) * 2 * Math.PI * R, uvA.getY(i) * 5); put('wallUv', wall, 0, -2.5, 0);
  const lip = new THREE.CylinderGeometry(R + .18, R + .18, .22, 128, 1, true); put('stone', lip, 0, -.13, 0); }
// 栏杆: 沿圆周每 2.4 米一根望柱, 南北各留口
{ const rr = R - .5, N = Math.round(2 * Math.PI * rr / 2.4);
  for (let i = 0; i < N; i++) { const a0 = i / N * 6.2831853, a1 = (i + 1) / N * 6.2831853, ax = Math.cos(a0) * rr, az = Math.sin(a0) * rr, bx = Math.cos(a1) * rr, bz = Math.sin(a1) * rr;
    if ((az > 0 && Math.abs(ax) < 7.2 && Math.abs(bx) < 7.2) || (az < 0 && Math.abs(ax) < 11.8 && Math.abs(bx) < 11.8)) continue; balustrade(ax, az, bx, bz, 0); } }
// 北踏跺(30 级)上二台, 垂带 + 栏
{ for (let i = 0; i < 30; i++) put('step', box(20, (i + 1) * .15, .35), 0, (i + 1) * .075, -40 + ZS - i * .35 - .175);
  put('step', box(21.6, .5, 3.4), 0, -.26, -43.2);      // 圆台外沿到第一级之间的垫石
  const ang = Math.atan2(4.5, 10.5), len = Math.hypot(4.5, 10.5);
  for (const s of [-1, 1]) { put('stone', box(.8, .55, len + .3), s * 10.4, 2.3, -45.25 + ZS, 0, ang); put('stone', box(.16, .12, len), s * 10.4, 3.45, -45.25 + ZS, 0, ang);
    for (let k = 0; k <= 5; k++) { const t = k / 5; put('stone', box(.24, 1.3, .24), s * 10.4, t * 4.5 + .85, -40 + ZS - t * 10.5); put('stone', lathe([[0, 0], [.13, .02], [.15, .1], [.1, .2], [.13, .26], [.07, .36], [0, .4]], 10), s * 10.4, t * 4.5 + 1.5, -40 + ZS - t * 10.5); } } }
// 二台(44×30) + 牌楼
put('terrace', box(64, 5.5, 30), 0, 1.75, -65.5 + ZS); put('stone', box(64.5, .24, 30.5), 0, 4.4, -65.5 + ZS); put('stone', box(64.24, .16, 30.24), 0, 4.2, -65.5 + ZS); put('stone', box(64.5, .5, 30.5), 0, -.6, -65.5 + ZS);      // 须弥座: 上枭/上枋/圭角
for (const s of [-1, 1]) { const zb = -50.9 + ZS; for (let k = 0; k < 8; k++) balustrade(s * (11.2 + k * 2.6), zb, s * (11.2 + (k + 1) * 2.6), zb, 4.5); for (let k = 0; k < 12; k++) balustrade(s * 32, zb - k * 2.45, s * 32, zb - (k + 1) * 2.45, 4.5);
  balustrade(s * 11.75, -41.9, s * 10.4, -44.5, 0); }      // 圆台栏杆接到垂带
scaled(1.6, 0, 4.5, -59 + ZS, () => pailou(0, 0));
// 上山长阶 + 远处大殿
for (let i = 0; i < STAIR2.n; i++) put('step', box(10, .34, .36), 0, 4.5 + (i + 1) * .15 - .17, STAIR2.z0 - i * .35 - .175);
{ const y = 30, z = -154 + ZS; put('terrace', box(34, 2.2, 20), 0, y - .1, z); put('wallRed', box(26, 6.2, 11), 0, y + 4.1, z - .5);
  for (let i = 0; i < 8; i++) for (const f of [1, -1]) put('wood', cyl(.36, .4, 6.4, 16), -12.6 + i * 3.6, y + 4.2, z + f * 7.2);
  put('paintG', box(27.5, .8, .5), 0, y + 7.0, z + 7.2); put('paintG', box(27.5, .8, .5), 0, y + 7.0, z - 7.2); roofAt(0, y + 7.5, z, 33, 20, 5.6, 19, 1.3); }
// 石灯、天心石旁香炉、南口华表、下山踏跺
for (const z of [-32, -22, -12, 12, 22, 32]) for (const s of [-1, 1]) lantern(s * 3.5, z);
{ const z = -14; put('stone', cyl(1.7, 1.85, .5, 32), 0, .25, z); put('stone', cyl(1.3, 1.5, .3, 32), 0, .65, z);
  put('bronze', lathe([[0, .55], [.55, .6], [.95, .95], [1.05, 1.4], [.98, 1.8], [.86, 1.95], [.98, 2.02], [1.02, 2.12], [.9, 2.14], [.86, 2.02]], 32), 0, .55, z);
  for (let i = 0; i < 3; i++) { const a = i * 2.094 + .5; put('bronze', cyl(.16, .1, .75, 10), Math.cos(a) * .7, 1.1, z + Math.sin(a) * .7); }
  for (const s of [-1, 1]) put('bronze', box(.12, .5, .34), s * 1.0, 2.85, z); }
function huabiao(x, z) {      // 华表式石柱: 须弥座 + 八角柱础 + 收分柱身 + 云板 + 承露盘 + 柱顶; 总高约 9 米, 底座半径不超过 1.1 米(游戏里的碰撞)
  put('stone', box(1.9, .45, 1.9), x, .225, z); put('stone', box(1.6, .3, 1.6), x, .6, z); put('stone', cyl(.62, .78, .5, 8), x, 1.0, z); put('stone', cyl(.44, .54, 6.4, 16), x, 4.45, z);
  put('stone', box(2.4, .44, .2), x, 6.9, z, Math.atan2(x, z + 8)); put('stone', cyl(.7, .46, .32, 16), x, 7.8, z); put('stone', lathe([[0, 0], [.34, .05], [.4, .34], [.22, .62], [.1, .86], [0, 1.0]], 12), x, 7.96, z);
}
for (let i = 0; i < 8; i++) { const a = i * Math.PI / 4 + .2; huabiao(Math.cos(a) * 30, Math.sin(a) * 30 - 8); }      // 位置同 ArenaEnv.Make("plaza") 的八根柱
for (let i = 0; i < 60; i++) put('step', box(13, .34, .36), 0, -(i + 1) * .15 + .01, 43.9 + i * .35);
// 山体
{ const S = 780, seg = 380, g = new THREE.PlaneGeometry(S, S, seg, seg); g.rotateX(-Math.PI / 2); const p = g.attributes.position;
  for (let i = 0; i < p.count; i++) p.setY(i, hT(p.getX(i), p.getZ(i) - 110)); g.translate(0, 0, -110); g.computeVertexNormals(); put('rock', g); }
// 远峰: 一圈石峰(石林式), 每座 = 主峰 + 两三根贴着的副峰, 立在云海里
for (let i = 0; i < 18; i++) {
  const a = i / 18 * 6.2831853 + rnd() * .25, d = 420 + rnd() * 520, H0 = 240 + rnd() * 280, R0 = 110 + rnd() * 110, cx = Math.cos(a) * d, cz = Math.sin(a) * d - 60, nSub = 2 + Math.floor(rnd() * 3);
  for (let j = 0; j <= nSub; j++) {
    const sc = j == 0 ? 1 : .35 + rnd() * .4, hgt = H0 * (j == 0 ? 1 : .55 + rnd() * .35), rb = R0 * sc, oa = rnd() * 6.28, od = j == 0 ? 0 : R0 * (.45 + rnd() * .3);
    const g = new THREE.CylinderGeometry(1, 1, 1, 40, 30, true), p = g.attributes.position, lx = (rnd() - .5) * .5, lz = (rnd() - .5) * .5, sd = i * 7.3 + j * 3.1;
    for (let k = 0; k < p.count; k++) { const an = Math.atan2(p.getZ(k), p.getX(k)), t0 = p.getY(k) + .5, ca = Math.cos(an), sa = Math.sin(an);
      const t = Math.min(1, t0 * (.82 + .36 * fbm2(ca * 1.3 + sd, sa * 1.3))), st = lerp(t, (Math.floor(t * 5) + sstep(.3, .7, t * 5 - Math.floor(t * 5))) / 5, .5);      // 峰顶高低不齐 + 台阶状的崖
      const rad = rb * (.07 + .93 * (1 - st) ** 1.25) * (.5 + .95 * fbm2(ca * 2.2 + sd, sa * 2.2 + t * 3.4)) * (1 + .16 * Math.sin(an * 5 + sd) + .08 * Math.sin(an * 13 + t * 9));
      p.setXYZ(k, ca * rad + lx * t * rb, (t - .5) * hgt, sa * rad + lz * t * rb); }
    g.computeVertexNormals(); put('rock', g, cx + Math.cos(oa) * od, hgt / 2 - 130, cz + Math.sin(oa) * od);
  }
}
// 松: 只长在山坡和崖边, 不长在石台上
{ let n = 0; for (let k = 0; k < 20000 && n < 280; k++) { const x = (rnd() - .5) * 360, z = -260 + rnd() * 330, r = Math.hypot(x, z), ax = Math.abs(x);
    const zz = z - ZS; if (r < 49 || (ax < 35 && zz < -40 && zz > -86) || (ax < 13 && zz < -80 && zz > -144) || (ax < 28 && zz < -136 && zz > -176)) continue;
    const y = hT(x, z), sl = Math.hypot(hT(x + 1, z) - hT(x - 1, z), hT(x, z + 1) - hT(x, z - 1)); if (y < -30 || sl > 1.3) continue; pine(x, Math.min(y, hT(x + 1.5, z), hT(x - 1.5, z), hT(x, z + 1.5), hT(x, z - 1.5)) - .4, z, 5 + rnd() * rnd() * 14); n++; } }

for (const [x, z, hg] of [[-50.5, 10, 15], [51, -12, 13], [-49, -27, 11], [47.5, 22, 12]]) pine(x, Math.min(hT(x, z), -1) - .5, z, hg);      // 崖边的迎客松

// 材质表
const M = {
  paving: surfMat(1, 0x8c867d), wallUv: surfMat(8, 0x736f68, { blk: [1.3, .5], bump: 2 }), terrace: surfMat(2, 0x76726b, { blk: [1.2, .55], bump: 2 }),
  step: surfMat(2, 0x7f7b74, { blk: [1.8, 100] }), stone: surfMat(0, 0x7e7a72), iron: surfMat(6, 0x2a2622),
  tile: surfMat(3, 0x1b4040, { side: THREE.DoubleSide, bump: 1.2 }), ridge: surfMat(4, 0x1a3b3b), wood: surfMat(4, 0x5c1710), wallRed: surfMat(4, 0x7a251a),
  paintG: surfMat(11, 0x22483e), paintB: surfMat(11, 0x1e3357), gold: surfMat(6, 0xc79a3a), bronze: surfMat(6, 0x4a3a22),
  rock: surfMat(5, 0x625c53, { bump: 1.3 }), bark: surfMat(0, 0x3a2a1e), needle: surfMat(7, 0x24471c, { bump: 1 }), plaque: plaqueMat,
  glow: new THREE.MeshBasicMaterial({ color: new THREE.Color(1.6, 1.0, .45) }),
};
const meshes = {};
for (const k in parts) { const m = new THREE.Mesh(mergeGeometries(parts[k], false), M[k]); m.castShadow = k != 'glow'; m.receiveShadow = k != 'glow'; scene.add(m); meshes[k] = m; }

// 尺度参照: 1.75 米的人
const man = new THREE.Mesh(new THREE.CapsuleGeometry(.24, 1.27, 4, 10), new THREE.MeshStandardMaterial({ color: 0xd8d4c8, roughness: .8 })); man.position.set(1.6, .875, 8); man.castShadow = true; scene.add(man);

// 天空 / 云海
const skyMat = new THREE.ShaderMaterial({ uniforms: U, side: THREE.BackSide, depthWrite: false,
  vertexShader: 'varying vec3 vDir; void main(){ vDir = position; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }',
  fragmentShader: COMMON + /* glsl */`varying vec3 vDir;
  void main(){ vec3 d = normalize(vDir); float t = clamp(d.y, 0.0, 1.0); vec3 c = mix(uSkyHor, uSkyTop, pow(t, 0.55));
    float sd = max(dot(d, uSunDir), 0.0); c += uSunCol * (pow(sd, 900.0) * 8.0 + pow(sd, 40.0) * 0.25 + pow(sd, 6.0) * 0.1);
    if (d.y > 0.01) { vec2 q = d.xz / (d.y + 0.12) * 1.4; float n = qyFbm(vec3(q * 1.3 + uTime * 0.004, 3.0)), n2 = qyFbm(vec3(q * 3.1, 7.0));
      float cl = smoothstep(0.5, 0.74, n + n2 * 0.25 - 0.08), lit = smoothstep(0.3, 0.9, qyFbm(vec3(q * 1.3 + uSunDir.xz * 0.2, 3.0)));
      c = mix(c, mix(vec3(1.0, 0.97, 0.92) * 1.15, vec3(0.6, 0.66, 0.77), lit * 0.75), cl * smoothstep(0.01, 0.2, d.y)); }
    c = mix(qyFogColor(d), c, smoothstep(-0.02, 0.14, d.y)); gl_FragColor = vec4(c, 1.0); }` });
const sky = new THREE.Mesh(new THREE.SphereGeometry(1, 32, 16), skyMat); sky.scale.setScalar(3000); sky.frustumCulled = false; scene.add(sky);
const seaMat = new THREE.ShaderMaterial({ uniforms: U,
  vertexShader: COMMON + 'varying vec3 vWp; void main(){ vec4 w = modelMatrix * vec4(position, 1.0); w.y += qyFbm(vec3(w.xz * 0.006 + uTime * 0.002, 1.0)) * 26.0 + qyFbm(vec3(w.xz * 0.03, 4.0)) * 5.0; vWp = w.xyz; gl_Position = projectionMatrix * viewMatrix * w; }',
  fragmentShader: COMMON + /* glsl */`varying vec3 vWp; void main(){ float d = qyFbm(vec3(vWp.xz * 0.012 + uTime * 0.003, 1.0)) * 0.7 + qyFbm(vec3(vWp.xz * 0.06, 5.0)) * 0.3;
    vec3 n = normalize(cross(dFdx(vWp), dFdy(vWp))); float l = clamp(dot(n, uSunDir) * 0.6 + 0.5, 0.0, 1.0);
    vec3 c = mix(vec3(0.5, 0.57, 0.7), vec3(1.0, 0.97, 0.93) * 1.25, l * smoothstep(0.25, 0.75, d)); gl_FragColor = vec4(qyApplyFog(c, vWp), 1.0); }` });
const sea = new THREE.Mesh(new THREE.PlaneGeometry(5000, 5000, 220, 220).rotateX(-Math.PI / 2), seaMat); sea.position.y = -42; scene.add(sea);

// 山岚: 几层横在山腰的薄云带(半透明大片, 噪声做边), 给出层层纵深
const mistMat = new THREE.ShaderMaterial({ uniforms: U, transparent: true, depthWrite: false, side: THREE.DoubleSide,
  vertexShader: 'varying vec3 vWp; varying vec2 vUv; void main(){ vUv = uv; vec4 w = modelMatrix * vec4(position, 1.0); vWp = w.xyz; gl_Position = projectionMatrix * viewMatrix * w; }',
  fragmentShader: COMMON + /* glsl */`varying vec3 vWp; varying vec2 vUv; void main(){ float n = qyFbm(vec3(vWp.x * 0.012 + uTime * 0.01, vWp.y * 0.05, vWp.z * 0.012 + 3.0));
    float a = smoothstep(0.38, 0.72, n) * smoothstep(0.0, 0.3, vUv.y) * smoothstep(1.0, 0.45, vUv.y) * smoothstep(0.0, 0.2, vUv.x) * smoothstep(1.0, 0.8, vUv.x);
    vec3 c = mix(uFogCol, uFogScat, 0.35 + 0.5 * pow(clamp(dot(normalize(vWp - cameraPosition), uSunDir), 0.0, 1.0), 4.0)) * 1.25; gl_FragColor = vec4(c, a * 0.5); }` });
for (const [x, y, z, w, hh] of [[-40, 22, -105, 420, 50], [60, 52, -170, 520, 70], [-80, 86, -250, 640, 90], [0, -18, 95, 700, 60], [170, 4, -40, 300, 60], [-170, 0, -30, 300, 60]]) {
  const m = new THREE.Mesh(new THREE.PlaneGeometry(w, hh), mistMat); m.position.set(x, y, z); if (Math.abs(x) > 150) m.rotation.y = Math.PI / 2; m.renderOrder = 5; scene.add(m); }

// 光
const sun = new THREE.DirectionalLight(new THREE.Color(1.0, 0.85, 0.64), 4.8); sun.castShadow = true; sun.shadow.mapSize.set(4096, 4096);
Object.assign(sun.shadow.camera, { left: -95, right: 95, top: 95, bottom: -95, near: 10, far: 560 }); sun.shadow.bias = -0.0004; sun.shadow.normalBias = 0.06;
sun.target.position.set(0, 4, -30); scene.add(sun, sun.target);
const hemi = new THREE.HemisphereLight(new THREE.Color(0.5, 0.66, 1.0), new THREE.Color(0.52, 0.42, 0.3), 0.72)      // 地面色偏暖: 受光石台把暖光反弹到檐下; scene.add(hemi);
{ const pm = new THREE.PMREMGenerator(renderer), es = new THREE.Scene(), s2 = new THREE.Mesh(sky.geometry, skyMat); s2.scale.setScalar(900); es.add(s2); scene.environment = pm.fromScene(es, 0, 1, 2000).texture; scene.environmentIntensity = 0.55; }

// 后处理: AO → 泛光 → 调色暗角 → 输出
const composer = new EffectComposer(renderer); composer.setSize(W, H); composer.addPass(new RenderPass(scene, camera));
const gtao = new GTAOPass(scene, camera, W, H); gtao.updateGtaoMaterial({ radius: 0.7, distanceExponent: 1.6, thickness: 1.2, scale: 1.1, samples: 16 }); composer.addPass(gtao);
const bloom = new UnrealBloomPass(new THREE.Vector2(W, H), 0.3, 0.7, 0.95); composer.addPass(bloom);
const grade = new ShaderPass({ uniforms: { tDiffuse: { value: null }, uVig: { value: 0.34 }, uSat: { value: 1.16 }, uCon: { value: 1.1 }, uLift: { value: new THREE.Vector3(0.0, 0.004, 0.01) } },
  vertexShader: 'varying vec2 vUv; void main(){ vUv = uv; gl_Position = vec4(position.xy, 0.0, 1.0); }',
  fragmentShader: 'uniform sampler2D tDiffuse; uniform float uVig, uSat, uCon; uniform vec3 uLift; varying vec2 vUv; void main(){ vec3 c = texture2D(tDiffuse, vUv).rgb; float l = dot(c, vec3(0.2126, 0.7152, 0.0722)); c = mix(vec3(l), c, uSat) + uLift * (1.0 - smoothstep(0.0, 0.4, l)); c = 0.18 * pow(max(c, vec3(0.0)) / 0.18, vec3(uCon)) * mix(vec3(0.94, 0.99, 1.08), vec3(1.05, 1.0, 0.93), smoothstep(0.05, 0.8, l)); c *= 1.0 - uVig * smoothstep(0.35, 1.0, length(vUv - 0.5) * 1.3); gl_FragColor = vec4(c, 1.0); }' });
composer.addPass(grade); composer.addPass(new OutputPass());

// ---------------- 调试接口 ----------------
let auto = true, tFixed = null;
function frame(t) { U.uTime.value = t; sky.position.copy(camera.position); sun.position.copy(sun.target.position).addScaledVector(U.uSunDir.value, 260); composer.render(); }
function loop(ms) { if (auto) frame(tFixed ?? ms / 1000); requestAnimationFrame(loop); }
function cam(px, py, pz, tx, ty, tz, fov) { camera.position.set(px, py, pz); camera.lookAt(tx, ty, tz); if (fov) { camera.fov = fov; camera.updateProjectionMatrix(); } }
const VIEWS = { a: [0, 1.7, 20, 0, 12, -63.6, 46], b: [-12, 1.0, 4, 3, 10, -63.6, 38], c: [-95, 60, 95, 0, 4, -50, 42], d: [-17, 6.2, -39, 2, 16, -63.6, 45], e: [5, 1.6, -2, -3, 0.4, -16, 45], f: [40, 9, 14, -8, 13, -75, 36], g: [120, 26, 60, -20, 20, -110, 40] };
cam(...VIEWS.a); requestAnimationFrame(loop);
window.LAB = {
  U, THREE, scene, camera, renderer, composer, bloom, gtao, grade, sun, hemi, M, meshes, man, cam, VIEWS, hT,
  view(k) { cam(...VIEWS[k]); },
  set(o) { for (const k in o) { const u = U[k], v = o[k]; if (!u) continue; if (typeof v === 'number') u.value = v; else if (u.value.isColor) u.value.setRGB(v[0], v[1], v[2]); else if (k === 'uSunDir') u.value.set(v[0], v[1], v[2]).normalize(); else u.value.fromArray(v); } },
  async shot(name, t = 10) { auto = false; frame(t); frame(t); const blob = await new Promise(r => renderer.domElement.toBlob(r, 'image/jpeg', 0.9)); await fetch('/shot?name=' + name, { method: 'POST', body: blob }); auto = true; return name + ' ' + blob.size; },
};
