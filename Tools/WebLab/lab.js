// 青云 · 画面调试台: 着色器效果先在这里调好, 再机械移植到 Unity(HLSL)。
// 约定: 所有共享参数叫 uXxx, 对应 Unity 里 QYAtmo.hlsl 的 _QYXxx; 噪声函数与 QYAtmo.hlsl 的 qyHash/qyNoise/qyFbm 完全一致。
import * as THREE from 'three';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js';

const W = 1280, H = 720;
const renderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
renderer.setSize(W, H); renderer.setPixelRatio(1); renderer.toneMapping = THREE.ACESFilmicToneMapping; renderer.toneMappingExposure = 1.0;
document.body.appendChild(renderer.domElement);
const scene = new THREE.Scene();
const camera = new THREE.PerspectiveCamera(55, W / H, 0.1, 3000);

// ---------------- 共享参数 ----------------
const U = {
  uTime: { value: 0 },
  uSunDir: { value: new THREE.Vector3(-0.45, 0.42, -0.78).normalize() },
  uSunCol: { value: new THREE.Color(1.7, 1.42, 1.05) },
  uAmbSky: { value: new THREE.Color(0.3, 0.4, 0.56) },
  uAmbGnd: { value: new THREE.Color(0.14, 0.17, 0.12) },
  uFogCol: { value: new THREE.Color(0.56, 0.68, 0.8) },
  uFogScat: { value: new THREE.Color(1.0, 0.86, 0.66) },
  uFog: { value: new THREE.Vector4(0.0006, -1.0, 0.1, 0.003) },      // 均匀密度, 地雾基准高度, 高度衰减, 地雾密度
  uFogMax: { value: 0.9 }, uFogScatPow: { value: 6.0 },
  uSkyTop: { value: new THREE.Color(0.2, 0.42, 0.74) }, uSkyHor: { value: new THREE.Color(0.7, 0.8, 0.88) },
  uCloud: { value: new THREE.Vector4(0.5, 0.012, 1.0, 7.0) },      // 云量, 流速, 缩放, 地平线化雾陡度
  uCloudCol: { value: new THREE.Color(0.52, 0.58, 0.68) }, uCloudLit: { value: new THREE.Color(1.0, 0.96, 0.9) },
  uWind: { value: new THREE.Vector4(0.8, 0.6, 1.0, 0.35) },      // 风向 xz, 强度, 阵风
};

const COMMON = /* glsl */`
uniform float uTime; uniform vec3 uSunDir, uSunCol, uAmbSky, uAmbGnd, uFogCol, uFogScat; uniform vec4 uFog; uniform float uFogMax, uFogScatPow;
uniform vec4 uWind;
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
// 云影: 沿太阳方向把片元投到云层高度, 采一张缓慢移动的噪声(与天上云同向流动), 地面出现成片游走的明暗
float qyCloudShadow(vec3 wp){ vec2 p = (wp.xz + uSunDir.xz / max(uSunDir.y, 0.15) * (120.0 - wp.y)) * 0.0085; float tt = uTime * 0.02;
  float n = qyNoise(vec3(p + vec2(tt, tt * 0.35), 1.7)) * 0.65 + qyNoise(vec3(p * 2.6 - vec2(tt * 0.6, 0.0), 4.2)) * 0.35;
  return mix(0.38, 1.0, smoothstep(0.42, 0.62, n)); }
vec3 qyLight(vec3 n, vec3 albedo, float sh){ float nl = clamp(dot(n, uSunDir), 0.0, 1.0);
  return albedo * (mix(uAmbGnd, uAmbSky, n.y * 0.5 + 0.5) + uSunCol * nl * sh); }
// 风: 大尺度阵风(沿风向滚动的噪声) + 小尺度抖动, 返回 xz 位移量(乘以离地高度的权重后使用)
vec2 qyWind(vec3 wp){ vec2 dir = normalize(uWind.xy);
  float gust = qyNoise(vec3(wp.xz * 0.045 - dir * uTime * 0.9, uTime * 0.12));
  float flut = sin(uTime * 3.1 + wp.x * 1.7 + wp.z * 2.3) * 0.5 + sin(uTime * 5.3 + wp.x * 3.1) * 0.25;
  return dir * (0.25 + gust * 1.2) * uWind.z + vec2(flut, flut * 0.6) * uWind.w * 0.12; }
`;
const mat = (o) => new THREE.ShaderMaterial(Object.assign({ uniforms: Object.assign({}, U, o.uniforms || {}) }, { vertexShader: COMMON + o.vs, fragmentShader: COMMON + o.fs, side: o.side ?? THREE.FrontSide, transparent: !!o.transparent, depthWrite: o.depthWrite ?? true }));

// ---------------- 天空 ----------------
const skyMat = mat({ side: THREE.BackSide, depthWrite: false, uniforms: {},
  vs: `varying vec3 vDir; void main(){ vDir = position; vec4 p = projectionMatrix * mat4(mat3(modelViewMatrix)) * vec4(position, 1.0); gl_Position = p.xyww; }`,
  fs: `uniform vec3 uSkyTop, uSkyHor, uCloudCol, uCloudLit; uniform vec4 uCloud; varying vec3 vDir;
  void main(){ vec3 d = normalize(vDir); float y = d.y; float md = clamp(dot(d, uSunDir), 0.0, 1.0);
    vec3 c = mix(uSkyHor, uSkyTop, pow(clamp(y, 0.0, 1.0), 0.55));
    c += uFogScat * (pow(md, 6.0) * 0.25 + pow(md, 60.0) * 0.5);
    c += uSunCol * smoothstep(0.9993, 0.9997, md) * 6.0;      // 日面
    if (uCloud.x > 0.001 && y > 0.0) {
      vec2 cuv = d.xz / (y + 0.16) * uCloud.z; float tt = uTime * uCloud.y;
      float n1 = qyFbm(vec3(cuv + vec2(tt, tt * 0.35), tt * 0.2));
      float n2 = qyFbm(vec3(cuv * 2.7 - vec2(tt * 0.6, 0.0), 4.0 + tt * 0.3));
      float dens = smoothstep(1.0 - uCloud.x, 1.0 - uCloud.x + 0.3, n1 * 0.75 + n2 * 0.25 + 0.12);
      // 朝太阳方向再采一次密度: 迎光面亮, 背光面暗(假体积感)
      vec2 so = normalize(uSunDir.xz + 1e-4) * 0.12;
      float n1s = qyFbm(vec3(cuv + so + vec2(tt, tt * 0.35), tt * 0.2));
      float lit = clamp(0.55 + (n1 - n1s) * 3.5, 0.0, 1.0);
      vec3 cc = mix(uCloudCol, uCloudLit, lit) + uFogScat * pow(md, 4.0) * 0.5 * (1.0 - dens * 0.6);
      c = mix(c, cc, dens * smoothstep(0.0, 0.14, y) * 0.95);
    }
    c = mix(c, qyFogColor(d), exp(-max(y, 0.0) * uCloud.w) * uFogMax);
    gl_FragColor = vec4(c, 1.0); }` });
const sky = new THREE.Mesh(new THREE.SphereGeometry(1, 48, 24), skyMat); sky.frustumCulled = false; sky.renderOrder = -10; scene.add(sky);

// ---------------- 山体(CPU 噪声高度场, 与 GLSL 同一套哈希) ----------------
const fr = (x) => x - Math.floor(x);
function hash3(x, y, z) { x = fr(x * 0.3183099 + 0.1) * 17; y = fr(y * 0.3183099 + 0.1) * 17; z = fr(z * 0.3183099 + 0.1) * 17; return fr(x * y * z * (x + y + z)); }
function noise3(x, y, z) { const ix = Math.floor(x), iy = Math.floor(y), iz = Math.floor(z); let fx = x - ix, fy = y - iy, fz = z - iz; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
  const L = (a, b, t) => a + (b - a) * t, h = (a, b, c) => hash3(ix + a, iy + b, iz + c);
  return L(L(L(h(0,0,0), h(1,0,0), fx), L(h(0,1,0), h(1,1,0), fx), fy), L(L(h(0,0,1), h(1,0,1), fx), L(h(0,1,1), h(1,1,1), fx), fy), fz); }
const sstep = (a, b, x) => { const t = Math.min(1, Math.max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
const POND = { x: 16, z: 6, r: 11 };
export function heightAt(x, z) {
  const r = Math.hypot(x, z);
  let ridged = 0, amp = 1, f = 0.006, sum = 0;
  for (let i = 0; i < 5; i++) { const n = 1 - Math.abs(noise3(x * f + 31.7, i * 9.1, z * f + 12.3) * 2 - 1); ridged += n * n * amp; sum += amp; amp *= 0.5; f *= 2.05; }
  ridged /= sum;
  const mount = sstep(55, 230, r) * (18 + ridged * 150) * (0.55 + 0.45 * noise3(x * 0.0035, 3.3, z * 0.0035));
  const roll = (noise3(x * 0.03, 1.1, z * 0.03) - 0.5) * 3.2 + (noise3(x * 0.11, 5.1, z * 0.11) - 0.5) * 0.6;
  const pd = Math.hypot(x - POND.x, z - POND.z); const pond = -2.6 * (1 - sstep(POND.r * 0.45, POND.r * 1.25, pd));
  return mount + roll * sstep(6, 40, r + 20) + pond;
}
const TS = 760, TN = 320;
const tg = new THREE.PlaneGeometry(TS, TS, TN, TN); tg.rotateX(-Math.PI / 2);
{ const p = tg.attributes.position; for (let i = 0; i < p.count; i++) p.setY(i, heightAt(p.getX(i), p.getZ(i))); tg.computeVertexNormals(); }
const terrainMat = mat({
  vs: `varying vec3 vW; varying vec3 vN; void main(){ vec4 w = modelMatrix * vec4(position, 1.0); vW = w.xyz; vN = normal; gl_Position = projectionMatrix * viewMatrix * w; }`,
  fs: `varying vec3 vW; varying vec3 vN;
  void main(){ vec3 n = normalize(vN);
    float nA = qyFbm(vW * 0.035), nB = qyNoise(vW * 0.9), nC = qyNoise(vW * 4.7);
    // 细节法线扰动: 用噪声梯度让大块山体有岩层感
    n = normalize(n + vec3(qyNoise(vW * 0.25 + 3.1) - 0.5, 0.0, qyNoise(vW * 0.25 + 9.7) - 0.5) * 0.5);
    float slope = 1.0 - n.y;
    vec3 grass = mix(vec3(0.13, 0.26, 0.07), vec3(0.26, 0.36, 0.1), nA) * (0.85 + nB * 0.3);
    vec3 dirt = vec3(0.3, 0.24, 0.17) * (0.8 + nC * 0.4);
    vec3 rock = mix(vec3(0.3, 0.31, 0.33), vec3(0.5, 0.48, 0.45), nA) * (0.75 + nB * 0.35);
    rock *= 0.9 + 0.14 * sin(vW.y * 0.55 + nA * 14.0 + nB * 2.0);      // 横向岩层
    vec3 forest = mix(vec3(0.07, 0.16, 0.1), vec3(0.13, 0.25, 0.13), nB);
    float rockK = smoothstep(0.22, 0.5, slope + (nB - 0.5) * 0.18);
    float hgt = smoothstep(14.0, 60.0, vW.y + (nA - 0.5) * 30.0);
    vec3 alb = mix(mix(grass, forest, hgt), rock, rockK);
    alb = mix(alb, dirt, smoothstep(0.62, 0.8, qyNoise(vW * 0.07 + 40.0)) * (1.0 - rockK) * (1.0 - hgt) * 0.6);
    alb = mix(alb, vec3(0.8, 0.84, 0.9), smoothstep(105.0, 150.0, vW.y + nA * 26.0) * (1.0 - rockK * 0.6));      // 峰顶积雪
    alb *= mix(0.72, 1.0, smoothstep(-2.4, -0.4, vW.y));      // 水边压暗(湿泥)
    vec3 c = qyLight(n, alb, qyCloudShadow(vW));
    gl_FragColor = vec4(qyApplyFog(c, vW), 1.0); }` });
scene.add(new THREE.Mesh(tg, terrainMat));

// ---------------- 草与花(实例化, 顶点着色器里随风摆) ----------------
function bladeGeo() {      // 一片草叶: 5 节渐窄的条带, y 0..1
  const seg = 5, v = [], uv = [], idx = [];
  for (let i = 0; i <= seg; i++) { const t = i / seg, w = 0.5 * (1 - t * t * 0.92); v.push(-w, t, 0, w, t, 0); uv.push(0, t, 1, t); }
  for (let i = 0; i < seg; i++) { const a = i * 2; idx.push(a, a + 1, a + 2, a + 1, a + 3, a + 2); }
  const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(v, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setIndex(idx); return g;
}
function scatter(n, radius, accept) {
  const off = new Float32Array(n * 3), rnd = new Float32Array(n * 4); let k = 0, tries = 0;
  while (k < n && tries++ < n * 20) {
    const a = Math.random() * Math.PI * 2, r = Math.pow(Math.random(), 0.72) * radius, x = Math.cos(a) * r, z = Math.sin(a) * r, y = heightAt(x, z);
    if (!accept(x, y, z)) continue;
    off.set([x, y, z], k * 3); rnd.set([Math.random(), Math.random(), Math.random(), Math.random()], k * 4); k++;
  }
  return { off: off.subarray(0, k * 3), rnd: rnd.subarray(0, k * 4), n: k };
}
const slopeAt = (x, z) => Math.hypot(heightAt(x + 0.5, z) - heightAt(x - 0.5, z), heightAt(x, z + 0.5) - heightAt(x, z - 0.5));
const grassOK = (x, y, z) => Math.hypot(x - POND.x, z - POND.z) > POND.r * 1.02 && slopeAt(x, z) < 0.6;
function instanced(geo, s, material) {
  const g = new THREE.InstancedBufferGeometry(); g.index = geo.index; g.attributes.position = geo.attributes.position; g.attributes.uv = geo.attributes.uv;
  g.setAttribute('aOff', new THREE.InstancedBufferAttribute(s.off, 3)); g.setAttribute('aRnd', new THREE.InstancedBufferAttribute(s.rnd, 4)); g.instanceCount = s.n;
  const m = new THREE.Mesh(g, material); m.frustumCulled = false; return m;
}
const grassMat = mat({ side: THREE.DoubleSide, uniforms: { uFlower: { value: 0 } },
  vs: `attribute vec3 aOff; attribute vec4 aRnd; uniform float uFlower; varying vec3 vW; varying vec2 vUv; varying vec4 vR; varying float vBend;
  void main(){ vUv = uv; vR = aRnd;
    float h = mix(0.22, 0.6, aRnd.x * aRnd.x) * (0.75 + 0.9 * qyNoise(aOff * 0.13)) * smoothstep(52.0, 40.0, length(aOff.xz)); float w = mix(0.022, 0.042, aRnd.y);
    float ang = aRnd.z * 6.2831; vec2 fw = vec2(cos(ang), sin(ang));      // 叶面朝向
    vec3 p = vec3(fw.y * position.x * w, position.y * h, -fw.x * position.x * w);
    float t = position.y; float lean = (aRnd.w - 0.5) * 0.5;
    p.xz += fw * (lean * t * t * h);      // 天生的弯
    vec2 wd = qyWind(aOff) * (0.35 + 0.65 * aRnd.x);
    p.xz += wd * t * t * h * 0.42; p.y -= length(wd) * t * t * h * 0.1;      // 被风压弯: 越靠叶尖位移越大, 同时略降高度
    vBend = length(wd);
    vec3 w3 = aOff + p; vW = w3; gl_Position = projectionMatrix * viewMatrix * vec4(w3, 1.0); }`,
  fs: `varying vec3 vW; varying vec2 vUv; varying vec4 vR; varying float vBend;
  void main(){ float t = vUv.y;
    vec3 root = vec3(0.06, 0.15, 0.04), tip = mix(vec3(0.22, 0.42, 0.1), vec3(0.4, 0.5, 0.15), vR.y * vR.y);
    vec3 alb = mix(root, tip, t) * (0.8 + 0.4 * qyNoise(vW * 0.06 + 20.0));
    alb = mix(alb, vec3(0.55, 0.5, 0.26), step(0.9, vR.w) * 0.6);      // 少量枯黄
    vec3 n = normalize(vec3(0.0, 1.0, 0.0) + vec3(uSunDir.x, 0.0, uSunDir.z) * 0.25);
    float sh = qyCloudShadow(vW);
    vec3 c = qyLight(n, alb, sh);
    c += sh * alb * uSunCol * pow(clamp(dot(normalize(vW - cameraPosition), uSunDir), 0.0, 1.0), 3.0) * t * 0.9;      // 逆光透亮
    c += sh * uSunCol * 0.05 * vBend * t * t;      // 风过草浪的高光带
    c *= mix(0.5, 1.0, t);      // 根部遮蔽
    gl_FragColor = vec4(qyApplyFog(c, vW), 1.0); }` });
scene.add(instanced(bladeGeo(), scatter(420000, 52, grassOK), grassMat));

function flowerGeo() {      // 花: 十字交叉的两片小卡 + 一根细茎(uv.y<0.7 为茎)
  const v = [], uv = [], idx = []; const quad = (ax, az) => { const b = v.length / 3; v.push(-ax, 0.7, -az, ax, 0.7, az, ax, 1.0, az, -ax, 1.0, -az); uv.push(0, 0.7, 1, 0.7, 1, 1, 0, 1); idx.push(b, b + 1, b + 2, b, b + 2, b + 3); };
  quad(0.5, 0); quad(0, 0.5);
  { const b = v.length / 3; v.push(-0.04, 0, 0, 0.04, 0, 0, 0.04, 0.72, 0, -0.04, 0.72, 0); uv.push(0.5, 0, 0.5, 0, 0.5, 0.6, 0.5, 0.6); idx.push(b, b + 1, b + 2, b, b + 2, b + 3); }
  const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(v, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setIndex(idx); return g;
}
const flowerMat = mat({ side: THREE.DoubleSide,
  vs: `attribute vec3 aOff; attribute vec4 aRnd; varying vec3 vW; varying vec2 vUv; varying vec4 vR;
  void main(){ vUv = uv; vR = aRnd; float h = mix(0.45, 0.8, aRnd.x); float s = mix(0.16, 0.26, aRnd.y);
    vec3 p = vec3(position.x * s, position.y * h, position.z * s);
    vec2 wd = qyWind(aOff) * 0.55; float t = position.y; p.xz += wd * t * t * h * 0.6;
    vec3 w3 = aOff + p; vW = w3; gl_Position = projectionMatrix * viewMatrix * vec4(w3, 1.0); }`,
  fs: `varying vec3 vW; varying vec2 vUv; varying vec4 vR;
  void main(){ vec3 c;
    if (vUv.y < 0.69) c = qyLight(vec3(0.0, 1.0, 0.0), vec3(0.16, 0.32, 0.1), 1.0);
    else { vec2 q = (vec2(vUv.x, (vUv.y - 0.7) / 0.3) - 0.5) * 2.0; float r = length(q), a = atan(q.y, q.x);
      float petal = 0.55 + 0.42 * cos(a * 5.0 + vR.z * 6.0); if (r > petal) discard;
      vec3 pc = vR.w < 0.4 ? vec3(0.98, 0.94, 0.86) : (vR.w < 0.72 ? vec3(0.96, 0.62, 0.74) : vec3(0.62, 0.6, 0.95));
      pc = mix(vec3(1.0, 0.82, 0.25), pc, smoothstep(0.1, 0.3, r));
      c = qyLight(vec3(0.0, 1.0, 0.0), pc, 1.0) * 1.05; }
    gl_FragColor = vec4(qyApplyFog(c, vW), 1.0); }` });
scene.add(instanced(flowerGeo(), scatter(2600, 58, (x, y, z) => grassOK(x, y, z) && noise3(x * 0.05 + 7, 2, z * 0.05 + 7) > 0.48), flowerMat));

// ---------------- 流水(池塘/溪面) ----------------
const WATER_Y = -0.75;
const waterMat = mat({ transparent: true, depthWrite: false, uniforms: { uSkyTop: U.uSkyTop, uSkyHor: U.uSkyHor, uPond: { value: new THREE.Vector3(POND.x, POND.z, POND.r) } },
  vs: `varying vec3 vW; void main(){ vec4 w = modelMatrix * vec4(position, 1.0); vW = w.xyz; gl_Position = projectionMatrix * viewMatrix * w; }`,
  fs: `uniform vec3 uSkyTop, uSkyHor, uPond; varying vec3 vW;
  float wh(vec2 p){ float t = uTime; return qyNoise(vec3(p * 1.3 + vec2(t * 0.35, t * 0.12), t * 0.25)) * 0.6 + qyNoise(vec3(p * 3.7 - vec2(t * 0.5, t * 0.3), 2.0 + t * 0.4)) * 0.3 + qyNoise(vec3(p * 9.0 + vec2(t * 0.9, 0.0), 5.0)) * 0.1; }
  void main(){ vec2 p = vW.xz; float e = 0.06;
    vec3 n = normalize(vec3(wh(p - vec2(e, 0.0)) - wh(p + vec2(e, 0.0)), 0.35, wh(p - vec2(0.0, e)) - wh(p + vec2(0.0, e))));
    vec3 v = normalize(cameraPosition - vW); float fres = 0.04 + 0.96 * pow(1.0 - clamp(dot(n, v), 0.0, 1.0), 5.0);
    vec3 r = reflect(-v, n); r.y = abs(r.y);
    vec3 skyc = mix(uSkyHor, uSkyTop, pow(clamp(r.y, 0.0, 1.0), 0.55)) + uFogScat * pow(clamp(dot(r, uSunDir), 0.0, 1.0), 6.0) * 0.3;
    float d = length(p - uPond.xy) / uPond.z;      // 0 池心 → 1 岸
    vec3 deep = vec3(0.03, 0.14, 0.15), shallow = vec3(0.16, 0.36, 0.3);
    vec3 body = mix(deep, shallow, smoothstep(0.35, 1.05, d)) * (mix(uAmbGnd, uAmbSky, 1.0) + uSunCol * 0.35);
    vec3 c = mix(body, skyc, fres);
    c += uSunCol * pow(clamp(dot(r, uSunDir), 0.0, 1.0), 220.0) * 5.0;      // 日光碎金
    float foam = smoothstep(0.92, 1.06, d + (wh(p * 2.0) - 0.5) * 0.14);      // 岸边水沫
    c = mix(c, vec3(0.9, 0.95, 0.97), foam * 0.55);
    float a = mix(0.82, 0.98, fres) * smoothstep(1.22, 1.08, d);
    gl_FragColor = vec4(qyApplyFog(c, vW), a); }` });
{ const w = new THREE.Mesh(new THREE.CircleGeometry(POND.r * 1.3, 64).rotateX(-Math.PI / 2), waterMat); w.position.set(POND.x, WATER_Y, POND.z); w.renderOrder = 2; scene.add(w); }

// ---------------- 落花/落叶(实例化, 位置由时间解析算出, 不占 CPU) ----------------
const petalMat = mat({ side: THREE.DoubleSide, uniforms: { uBox: { value: new THREE.Vector3(46, 16, 46) }, uCenter: { value: new THREE.Vector3(0, 0, 0) }, uTint: { value: new THREE.Color(1.0, 0.56, 0.7) } },
  vs: `attribute vec4 aRnd; attribute vec3 aOff; uniform vec3 uBox, uCenter; varying vec2 vUv; varying vec3 vW; varying float vFace; varying vec4 vR;
  mat3 rotAx(vec3 a, float t){ float c = cos(t), s = sin(t), o = 1.0 - c; return mat3(o*a.x*a.x+c, o*a.x*a.y+a.z*s, o*a.x*a.z-a.y*s, o*a.x*a.y-a.z*s, o*a.y*a.y+c, o*a.y*a.z+a.x*s, o*a.x*a.z+a.y*s, o*a.y*a.z-a.x*s, o*a.z*a.z+c); }
  void main(){ vUv = uv; vR = aRnd; float sp = mix(0.5, 1.1, aRnd.x); float life = fract(aRnd.w + uTime * sp / uBox.y);
    vec3 p0 = (aOff - 0.5) * uBox; vec2 dir = normalize(uWind.xy);
    vec3 c = vec3(p0.x, uBox.y * (0.5 - life), p0.z);
    c.xz += dir * life * uBox.y * 0.9 * uWind.z;      // 随风斜落
    c.x += sin(uTime * (0.9 + aRnd.y) + aRnd.z * 20.0) * 0.6; c.z += cos(uTime * (0.7 + aRnd.z) + aRnd.y * 20.0) * 0.6;      // 左右飘
    c.xz = mod(c.xz + uBox.xz * 0.5, uBox.xz) - uBox.xz * 0.5;      // 盒内循环
    c += uCenter;
    mat3 R = rotAx(normalize(vec3(aRnd.y - 0.5, 0.3, aRnd.z - 0.5)), uTime * (1.5 + aRnd.x * 2.5) + aRnd.w * 30.0);
    vec3 lp = R * vec3((position.x) * 0.11, 0.0, (position.y - 0.5) * 0.16 + (position.x * position.x) * 0.06);
    vFace = abs((R * vec3(0.0, 1.0, 0.0)).y);
    vec3 w3 = c + lp; vW = w3; gl_Position = projectionMatrix * viewMatrix * vec4(w3, 1.0); }`,
  fs: `uniform vec3 uTint; varying vec2 vUv; varying vec3 vW; varying float vFace; varying vec4 vR;
  void main(){ vec2 q = vUv - vec2(0.5, 0.5); float sh = length(vec2(q.x * 1.25, q.y * 0.95 + abs(q.x) * 0.5)); if (sh > 0.48) discard;
    vec3 alb = mix(uTint, vec3(1.0, 0.9, 0.93), vUv.y * 0.55 + vR.y * 0.15) * 0.8;
    vec3 c = alb * (mix(uAmbGnd, uAmbSky, 0.8) + uSunCol * (0.35 + 0.65 * vFace));
    gl_FragColor = vec4(qyApplyFog(c, vW), 1.0); }` });
{ const n = 520, off = new Float32Array(n * 3), rnd = new Float32Array(n * 4); for (let i = 0; i < n * 3; i++) off[i] = Math.random(); for (let i = 0; i < n * 4; i++) rnd[i] = Math.random();
  const q = new THREE.PlaneGeometry(1, 1); q.translate(0, 0.5, 0);
  scene.add(instanced(q, { off, rnd, n }, petalMat)); }

// ---------------- 后处理 ----------------
const composer = new EffectComposer(renderer); composer.setSize(W, H);
composer.addPass(new RenderPass(scene, camera));
const bloom = new UnrealBloomPass(new THREE.Vector2(W, H), 0.35, 0.7, 0.92); composer.addPass(bloom);
composer.addPass(new OutputPass());

// ---------------- 调试接口 ----------------
let auto = true, tFixed = null;
function frame(t) {
  U.uTime.value = t; sky.position.copy(camera.position); sky.scale.setScalar(1500);
  petalMat.uniforms.uCenter.value.set(camera.position.x, camera.position.y + 3, camera.position.z);
  composer.render();
}
function loop(ms) { if (auto) frame(tFixed ?? ms / 1000); requestAnimationFrame(loop); }
function cam(px, py, pz, tx, ty, tz, fov) { camera.position.set(px, py, pz); camera.lookAt(tx, ty, tz); if (fov) { camera.fov = fov; camera.updateProjectionMatrix(); } }
cam(-14, 1.7, 26, 6, 2.2, -10);
requestAnimationFrame(loop);

window.LAB = {
  U, THREE, scene, camera, renderer, bloom, heightAt, cam,
  /** 改共享参数: LAB.set({uFog:[.002,0,.07,.01], uSunCol:[1,1,.9], uFogMax:.9}) */
  set(o) { for (const k in o) { const u = U[k], v = o[k]; if (!u) continue; if (typeof v === 'number') u.value = v; else if (u.value.isColor) u.value.setRGB(v[0], v[1], v[2]); else if (u.value.isVector3 && k === 'uSunDir') u.value.set(v[0], v[1], v[2]).normalize(); else u.value.fromArray(v); } },
  /** 站在地面上看: 眼睛离地 eye 米 */
  ground(x, z, tx, tz, eye = 1.7, ty = null) { const y = Math.max(heightAt(x, z), WATER_Y) + eye; cam(x, y, z, tx, ty ?? Math.max(heightAt(tx, tz), WATER_Y) + 1.2, tz); },
  /** 渲染一帧(时间 t 秒)并把画面 POST 到 /shot?name=..., 存成 shots/name.jpg */
  async shot(name, t = 10) { auto = false; frame(t); const blob = await new Promise(r => renderer.domElement.toBlob(r, 'image/jpeg', 0.9)); await fetch('/shot?name=' + name, { method: 'POST', body: blob }); auto = true; return name + ' ' + blob.size; },
};
