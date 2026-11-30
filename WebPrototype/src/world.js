import { TOWNS, exitMarker, mkCtx } from './world_towns.js';
import * as L from './scenery_lib.js';
import { nightSky, cloudSea, spireField, MOON } from './scenery_cloud.js';
/* 青云门外门 · 3D 地图
 * 提供: QY.terrainH(x,z) 地形高度(当前场景分发器), QY.walkable, QY.colliders(原地重建), QY.sceneInfo
 *       QY.buildWorld(parent, kind)  kind: 'plaza'(试剑坪, 默认) | 'hall' | 'quiet' | 'herb' | 'duel' | 'dock' (world_towns.js) | 'cloud'(云海)
 */
(function () {
'use strict';
const T = THREE, TAU = Math.PI * 2;
const QY = window.QY = window.QY || {};
let seed = 20260;
const rnd = () => { seed = (seed * 16807) % 2147483647; return (seed - 1) / 2147483646; };
const rr = (a, b) => a + rnd() * (b - a);
const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
const smooth = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); };
const lerp = (a, b, t) => a + (b - a) * t;

/* ================= 广场 地形 ================= */
const BUMPS = [
  { x: -40, z: -22, r: 17, h: 6.5 },  // 西·听松亭
  { x: 38, z: -8, r: 15, h: 4.2 },    // 东·观礼台
  { x: 0, z: -62, r: 26, h: 7.5 },    // 北·剑心殿山顶
  { x: 32, z: 36, r: 13, h: 3.2 },
  { x: -30, z: 38, r: 14, h: 5.2 },
  { x: -54, z: 20, r: 12, h: 3 },
];
const TH = 6.5;                                   // 山顶台地高度
const PLAT = { z: -66, r: 13 };                   // 台地圆心/半径
const ST = { z0: -40.5, n: 24, d: .52, hw: 3.4 }; // 石阶: 起点z, 级数, 级深, 半宽
const TIERS = [[14, 10, .35], [12.2, 8.4, .7], [10.5, 7, 1.05]];  // 殿基三层 半宽x, 半深z, 高
function landField(x, z) {
  let L = 46 - Math.hypot(x, z);
  for (const b of BUMPS) L = Math.max(L, b.r * 0.95 - Math.hypot(x - b.x, z - b.z));
  return L;
}
function baseH(x, z) {
  const r = Math.hypot(x, z); let h = 0;
  for (const b of BUMPS) {
    const d = Math.hypot(x - b.x, z - b.z);
    if (d < b.r) { const k = 1 - d / b.r; h += b.h * k * k * (3 - 2 * k); }
  }
  h *= smooth(14, 26, r);
  h += (Math.sin(x * .21 + 1) * Math.cos(z * .17) * .4 + Math.sin(x * .5 + z * .37) * .18) * smooth(18, 30, r);
  return h;
}
let stairY0 = null;
function plazaH(x, z) {
  let h = baseH(x, z);
  const dp = Math.hypot(x, z - PLAT.z);
  const wp = 1 - smooth(PLAT.r, PLAT.r + 6, dp); h = lerp(h, TH, wp);
  if (stairY0 === null) stairY0 = baseH(0, ST.z0);
  const u = ST.z0 - z;
  if (u > -1.5 && u < ST.n * ST.d + 1) {
    const i = clamp(Math.floor(u / ST.d), 0, ST.n - 1);
    const sh = u < 0 ? stairY0 : stairY0 + (i + 1) * (TH - stairY0) / ST.n;
    const wc = (1 - smooth(ST.hw, ST.hw + 3, Math.abs(x))) * smooth(-1.5, 0, u);
    h = lerp(h, sh, wc);
  }
  if (Math.abs(x) < TIERS[0][0] && Math.abs(z - PLAT.z) < TIERS[0][1]) {
    h = TH + TIERS[0][2];
    if (Math.abs(x) < TIERS[1][0] && Math.abs(z - PLAT.z) < TIERS[1][1]) h = TH + TIERS[1][2];
    if (Math.abs(x) < TIERS[2][0] && Math.abs(z - PLAT.z) < TIERS[2][1]) h = TH + TIERS[2][2];
  }
  const L = landField(x, z); if (L < 0) h -= L * L * 1.1;
  return Math.max(h, -70);
}

/* ================= 云海 地形 ================= */
const PR = 19;                                    // 中央悬空石台半径
const PEAKS = [ // [角度°, 距离, 顶面高, 顶面半径]
  [20, 64, 26, 9], [75, 92, 12, 8], [130, 72, 38, 10], [185, 104, 20, 11], [235, 68, 44, 8],
  [285, 96, 30, 12], [330, 108, 17, 10], [160, 112, 34, 12], [40, 112, 42, 9],
].map(([a, d, top, rt]) => ({ x: Math.cos(a * Math.PI / 180) * d, z: Math.sin(a * Math.PI / 180) * d, top, rt, rb: rt * 1.5 + (top + 22) * .18 }));
function cloudH(x, z) {
  const r = Math.hypot(x, z);
  let h = r < PR ? 0 : -14 + 14 * (1 - smooth(PR, PR + 1.5, r));
  for (let i = 0; i < PEAKS.length; i++) {
    const p = PEAKS[i], d = Math.hypot(x - p.x, z - p.z);
    if (d < p.rt) return p.top;
    if (d < p.rt + 2) h = Math.max(h, -14 + (p.top + 14) * (1 - smooth(p.rt, p.rt + 2, d)));
  }
  return h;
}
function cloudWalk(x, z) {
  if (Math.hypot(x, z) < PR - .25) return true;
  for (let i = 0; i < PEAKS.length; i++) if (Math.hypot(x - PEAKS[i].x, z - PEAKS[i].z) < PEAKS[i].rt - .25) return true;
  return false;
}

/* ================= 场景分发 ================= */
const INFO = {
  plaza: { kind: 'plaza', town: true, name: '山门广场', spawn: [0, 6], spawnYaw: Math.PI, exit: { x: 0, z: 30, r: 2.4 }, bounds: { r: 44 },
    npcSpots: [{ x: 3.2, z: -35, yaw: 0 }, { x: -8, z: -15.5, yaw: .48 }, { x: 8, z: -21, yaw: 0 }, { x: -15, z: 10, yaw: 1.2 }, { x: 15, z: 12, yaw: -1.6 }],
    spawn0: 0, fog: { color: 0xc9d6e8, density: 0.0072 }, bg: 0xc9d6e8,
    sun: { color: 0xfff2dc, intensity: 1.15, pos: [-20, 42, -14] }, hemi: { sky: 0xdfeaff, ground: 0x70806a, intensity: .95 }, h: plazaH, walk: (x, z) => plazaH(x, z) > -1.4, airOnly: false },
  cloud: { kind: 'cloud', town: false, spawn: [10, 6], fog: { color: 0x3b6577, density: 0.0036 }, bg: 0x3b6577, style: { backdrop: false },
    sun: { color: 0xb4d4ff, intensity: 1.25, pos: [-30, 40, -52] }, hemi: { sky: 0x92c0d8, ground: 0x34545e, intensity: 1.2 }, h: cloudH, walk: () => false, airOnly: true, spawnY: 16 },   // 云海全程空战: 无可站立地面; terrainH 仅作飞行下限(防穿模)
};
for (const k in TOWNS) INFO[k] = TOWNS[k].info;
let cur = INFO.plaza;
const dispH = (x, z) => cur.h(x, z), dispW = (x, z) => cur.walk(x, z);
QY.terrainH = dispH; QY.walkable = dispW;
QY.colliders = []; // {x,z,r,y0,y1}
QY.sceneInfo = cur;
const terrainH = (x, z) => cur.h(x, z);

function glowTexture(inner, outer) {
  const c = document.createElement('canvas'); c.width = c.height = 64;
  const g = c.getContext('2d'); const gr = g.createRadialGradient(32, 32, 0, 32, 32, 32);
  gr.addColorStop(0, inner); gr.addColorStop(1, outer);
  g.fillStyle = gr; g.fillRect(0, 0, 64, 64);
  const t = new T.CanvasTexture(c); t.encoding = T.sRGBEncoding; return t;
}
QY.glowTexture = glowTexture;

function plazaTexture() {
  const c = document.createElement('canvas'); c.width = c.height = 1024;
  const g = c.getContext('2d');
  g.fillStyle = '#707b8a'; g.fillRect(0, 0, 1024, 1024);
  for (let i = 0; i < 9000; i++) {
    const v = 80 + Math.random() * 80;
    g.fillStyle = `rgba(${v},${v + 6},${v + 14},0.18)`; g.fillRect(Math.random() * 1024, Math.random() * 1024, 2 + Math.random() * 6, 2 + Math.random() * 6);
  }
  g.strokeStyle = 'rgba(60,80,110,.55)'; g.lineWidth = 3;
  [496, 400, 250, 112].forEach((r, i) => { g.lineWidth = i === 0 ? 8 : 3; g.beginPath(); g.arc(512, 512, r, 0, TAU); g.stroke(); });
  g.lineWidth = 2; g.strokeStyle = 'rgba(60,80,110,.4)';
  for (let i = 0; i < 8; i++) { const a = i * Math.PI / 4; g.beginPath(); g.moveTo(512 + Math.cos(a) * 112, 512 + Math.sin(a) * 112); g.lineTo(512 + Math.cos(a) * 250, 512 + Math.sin(a) * 250); g.stroke(); }
  g.strokeStyle = 'rgba(40,60,90,.85)'; g.lineWidth = 9;
  const yao = [[1, 1, 1], [0, 1, 1], [1, 0, 1], [0, 0, 1], [1, 1, 0], [0, 1, 0], [1, 0, 0], [0, 0, 0]];
  for (let i = 0; i < 8; i++) {
    g.save(); g.translate(512, 512); g.rotate(i * Math.PI / 4); g.translate(0, -452);
    yao[i].forEach((v, k) => {
      const y = k * 18 - 18; g.beginPath();
      if (v) { g.moveTo(-36, y); g.lineTo(36, y); } else { g.moveTo(-36, y); g.lineTo(-7, y); g.moveTo(7, y); g.lineTo(36, y); }
      g.stroke();
    }); g.restore();
  }
  g.fillStyle = '#e8edf2'; g.beginPath(); g.arc(512, 512, 62, 0, TAU); g.fill();
  g.fillStyle = '#2a3446'; g.beginPath(); g.arc(512, 512, 62, Math.PI / 2, -Math.PI / 2); g.fill();
  g.beginPath(); g.arc(512, 450, 31, 0, TAU); g.fillStyle = '#e8edf2'; g.fill();
  g.beginPath(); g.arc(512, 574, 31, 0, TAU); g.fillStyle = '#2a3446'; g.fill();
  const t = new T.CanvasTexture(c); t.encoding = T.sRGBEncoding; t.anisotropy = 8; return t;
}
function plaqueTexture(text) {
  const c = document.createElement('canvas'); c.width = 512; c.height = 160;
  const g = c.getContext('2d'); g.fillStyle = '#20252d'; g.fillRect(0, 0, 512, 160);
  g.strokeStyle = '#c9a45a'; g.lineWidth = 8; g.strokeRect(8, 8, 496, 144);
  g.fillStyle = '#e8cf8a'; g.font = 'bold 104px KaiTi, STKaiti, "Noto Serif SC", serif'; g.textAlign = 'center'; g.textBaseline = 'middle';
  g.fillText(text, 256, 86);
  const t = new T.CanvasTexture(c); t.encoding = T.sRGBEncoding; return t;
}
function flagTexture(bg, trim, ink, ch) {
  const c = document.createElement('canvas'); c.width = 128; c.height = 256;
  const g = c.getContext('2d'); g.fillStyle = bg; g.fillRect(0, 0, 128, 256);
  g.strokeStyle = trim; g.lineWidth = 8; g.strokeRect(6, 6, 116, 244);
  g.fillStyle = trim; g.fillRect(0, 0, 128, 16);
  g.fillStyle = ink; g.font = 'bold 84px KaiTi, STKaiti, "Noto Serif SC", serif'; g.textAlign = 'center'; g.textBaseline = 'middle';
  g.fillText(ch, 64, 128);
  // 竖排: 旗幡长边沿 y, 贴到横向旗面时旋转
  const t = new T.CanvasTexture(c); t.encoding = T.sRGBEncoding; return t;
}
function paveTexture() {
  const c = document.createElement('canvas'); c.width = c.height = 256;
  const g = c.getContext('2d'); g.fillStyle = '#9b8c85'; g.fillRect(0, 0, 256, 256);
  for (let i = 0; i < 1500; i++) { const v = 110 + Math.random() * 70; g.fillStyle = `rgba(${v},${v - 8},${v - 14},.2)`; g.fillRect(Math.random() * 256, Math.random() * 256, 3, 3); }
  g.strokeStyle = 'rgba(70,50,60,.5)'; g.lineWidth = 2;
  for (let i = 0; i <= 256; i += 64) { g.beginPath(); g.moveTo(i, 0); g.lineTo(i, 256); g.moveTo(0, i); g.lineTo(256, i); g.stroke(); }
  g.strokeStyle = 'rgba(255,215,150,.55)'; g.lineWidth = 3; g.beginPath(); g.arc(128, 128, 100, 0, TAU); g.stroke();
  const t = new T.CanvasTexture(c); t.encoding = T.sRGBEncoding; return t;
}
function puffTexture() {   // 团状云
  const c = document.createElement('canvas'); c.width = c.height = 128;
  const g = c.getContext('2d'); let s = 7;
  const r = () => { s = (s * 16807) % 2147483647; return s / 2147483647; };
  for (let i = 0; i < 9; i++) {
    const x = 28 + r() * 72, y = 44 + r() * 40, rad = 22 + r() * 24, gr = g.createRadialGradient(x, y, 0, x, y, rad);
    gr.addColorStop(0, 'rgba(255,255,255,.55)'); gr.addColorStop(.6, 'rgba(255,255,255,.2)'); gr.addColorStop(1, 'rgba(255,255,255,0)');
    g.fillStyle = gr; g.fillRect(0, 0, 128, 128);
  }
  const t = new T.CanvasTexture(c); t.encoding = T.sRGBEncoding; return t;
}
function fallTexture() {
  const c = document.createElement('canvas'); c.width = 64; c.height = 256;
  const g = c.getContext('2d'); g.clearRect(0, 0, 64, 256);
  for (let i = 0; i < 70; i++) { const x = Math.random() * 64, w = 1 + Math.random() * 3, y = Math.random() * 256, h = 30 + Math.random() * 120; g.fillStyle = `rgba(255,255,255,${.25 + Math.random() * .5})`; g.fillRect(x, y, w, h); g.fillRect(x, y - 256, w, h); }
  const t = new T.CanvasTexture(c); t.wrapT = T.RepeatWrapping; t.encoding = T.sRGBEncoding; return t;
}

/* ================= 共享小工具 ================= */
function makeKit(scene) {
  const M = (c, o) => new T.MeshStandardMaterial(Object.assign({ color: c, roughness: .9, metalness: 0 }, o || {}));
  const shadowOn = m => { m.castShadow = true; m.receiveShadow = true; return m; };
  const add = (g, geo, mat, x, y, z, shadow) => { const m = new T.Mesh(geo, mat); m.position.set(x, y, z); if (shadow !== false) shadowOn(m); g.add(m); return m; };
  const col = (x, z, r, y0, y1) => QY.colliders.push({ x, z, r, y0, y1 });
  return { M, shadowOn, add, col, scene };
}
/* 静态网格批处理: 把 root 下(不含 userData.dyn 子树, 它们各自在自身坐标系内合并)同材质的 Mesh 烘焙世界矩阵后合并;
 * 材质按参数去重; 阴影按尺寸裁剪(cast: 大件; receive: 地面/台面); 按 100m 网格分块以保留视锥剔除。
 * 跳过: userData.keep、InstancedMesh、透明/renderOrder≠0、顶点数>20000(地形)的网格 */
function matKey(m) {
  return [m.type, m.color && m.color.getHex(), m.roughness, m.metalness, m.flatShading, m.vertexColors, m.side, m.emissive && m.emissive.getHex(), m.emissiveIntensity, m.map && m.map.uuid, m.opacity, m.fog].join('|');
}
function mergeGeos(list) {   // 均为非索引几何, 属性集一致
  let n = 0; list.forEach(g => n += g.attributes.position.count);
  const out = new T.BufferGeometry();
  for (const name of Object.keys(list[0].attributes)) {
    const sz = list[0].attributes[name].itemSize, arr = new Float32Array(n * sz); let o = 0;
    list.forEach(g => { arr.set(g.attributes[name].array, o); o += g.attributes[name].count * sz; });
    out.setAttribute(name, new T.BufferAttribute(arr, sz));
  }
  return out;
}
function batchStatic(root, frame) {
  root.updateMatrixWorld(true);
  const dyns = [];
  root.traverse(o => { if (o !== root && o.userData && o.userData.dyn) dyns.push(o); });
  const inv = new T.Matrix4(), M4 = new T.Matrix4(), matMap = new Map(), groups = new Map(), dead = [];
  const canon = m => { const k = matKey(m); if (!matMap.has(k)) matMap.set(k, m); return matMap.get(k); };
  const walk = (node, fr) => {
    node.children.forEach(c => {
      if (c.userData && (c.userData.dyn)) return;
      if (c.isMesh && !c.isInstancedMesh && !c.isSkinnedMesh && !(c.userData && c.userData.keep) && c.renderOrder === 0 && c.visible && !Array.isArray(c.material)) {
        const m = c.material, pc = c.geometry.attributes.position.count;
        if (!m.transparent && pc <= 20000 && (m.isMeshStandardMaterial || m.isMeshBasicMaterial)) {
          let g = c.geometry.index ? c.geometry.toNonIndexed() : c.geometry.clone();
          M4.multiplyMatrices(inv, c.matrixWorld); g.applyMatrix4(M4);
          for (const nm of Object.keys(g.attributes)) if (nm !== 'position' && nm !== 'normal' && !(nm === 'uv' && m.map) && !(nm === 'color' && m.vertexColors)) g.deleteAttribute(nm);
          if (m.isMeshBasicMaterial) g.deleteAttribute('normal');
          g.computeBoundingBox(); const b = g.boundingBox, sx = b.max.x - b.min.x, sy = b.max.y - b.min.y, sz = b.max.z - b.min.z, size = Math.max(sx, sy, sz);
          const wp = new T.Vector3().setFromMatrixPosition(c.matrixWorld), dist = Math.hypot(wp.x, wp.z);
          const cast = c.castShadow && size >= 2.8 && dist < 130, recv = c.receiveShadow && size >= 6 && dist < 130;
          const cm = canon(m), key = [cm.uuid, cast, recv, Object.keys(g.attributes).join(), Math.floor(wp.x / 100), Math.floor(wp.z / 100)].join('#');
          if (!groups.has(key)) groups.set(key, { mat: cm, cast, recv, geos: [], fr });
          groups.get(key).geos.push(g); dead.push(c);
          return;
        }
      }
      walk(c, fr);
    });
  };
  [root].concat(dyns).forEach(fr => { inv.copy(fr.matrixWorld).invert(); walk(fr, fr); flush(fr); });
  function flush(fr) {
    groups.forEach((gr, k) => {
      if (gr.fr !== fr) return;
      const mesh = new T.Mesh(mergeGeos(gr.geos), gr.mat); mesh.castShadow = gr.cast; mesh.receiveShadow = gr.recv; fr.add(mesh); gr.geos.forEach(g => g.dispose()); groups.delete(k);
    });
  }
  dead.forEach(c => { if (c.parent) c.parent.remove(c); });
}
function skyDome(scene, radius, colorFn) {
  const g = new T.SphereGeometry(radius, 32, 24);
  const pos = g.attributes.position, cols = new Float32Array(pos.count * 3), c = new T.Color();
  for (let i = 0; i < pos.count; i++) { colorFn(pos.getY(i) / radius, c); cols.set([c.r, c.g, c.b], i * 3); }
  g.setAttribute('color', new T.BufferAttribute(cols, 3));
  const m = new T.Mesh(g, new T.MeshBasicMaterial({ vertexColors: true, side: T.BackSide, fog: false, depthWrite: false }));
  m.renderOrder = -10; scene.add(m); return m;
}
// 粗糙锥形岩体: 沿角度/高度的确定性起伏
function rockCone(rTop, rBot, h, seg, rings, amp, ph, colFn) {   // 噪声位移 + 地层台阶 + 地层明暗带 (src/scenery_lib.js 的 fbm)
  const g = new T.CylinderGeometry(rTop, rBot, h, seg, Math.max(rings, 12), true);
  const pos = g.attributes.position, cols = new Float32Array(pos.count * 3), c = new T.Color();
  for (let i = 0; i < pos.count; i++) {
    const x = pos.getX(i), z = pos.getZ(i), y = pos.getY(i), tt = y / h + .5, a = Math.atan2(z, x), ca = Math.cos(a), sa = Math.sin(a);
    const n1 = L.fbm(ca * 1.7 + ph, y * .06, sa * 1.7, 4), n2 = L.fbm(ca * 5 + ph, y * .03, sa * 5, 2), led = (((tt * Math.max(5, h / 7) + n1 * 2) % 1) - .5) * 2;
    const k = 1 + amp * 1.5 * (n1 * 2 - 1) * (1 - tt * .6) + amp * .5 * (n2 * 2 - 1) + amp * .35 * led * (1 - tt * .5);
    pos.setX(i, x * k); pos.setZ(i, z * k);
    colFn(tt, a, c);
    const band = .88 + .16 * Math.sin(y * .55 + n1 * 5) + (n2 - .5) * .22 + (led > .6 ? .08 : 0); c.r *= band; c.g *= band; c.b *= band;
    cols.set([c.r, c.g, c.b], i * 3);
  }
  g.setAttribute('color', new T.BufferAttribute(cols, 3)); g.computeVertexNormals(); return g;
}
function buildPines(kit, list, mats) {   // list: [x,y,z,s,rotY]; 三种虬松(多层枝+针叶团)各一个 InstancedMesh
  const { scene } = kit, n = list.length; if (!n) return;
  const vars = [L.pine(31, { h: 4.6, detail: 0, tiers: 5, lean: .35, pad: .8, leaf: [0x2c5a38, 0x356446, 0x244c30] }), L.pine(32, { h: 5.4, detail: 0, tiers: 6, lean: -.4, pad: .8, leaf: [0x2e5a38, 0x386848, 0x264e32] }), L.pine(33, { h: 4.0, detail: 0, tiers: 4, lean: .7, pad: .8, leaf: [0x2a5638, 0x366244, 0x224a2e] })];
  const d = new T.Object3D(), cc = new T.Color();
  vars.forEach((geo, v) => {
    const ids = []; list.forEach((p, i) => { if (i % 3 === v) ids.push(p); });
    const im = new T.InstancedMesh(geo, new T.MeshStandardMaterial({ vertexColors: true, roughness: 1, flatShading: true }), ids.length); im.frustumCulled = false; im.castShadow = true; im.userData.occ = { r: 1.7, h: 6 }; im.userData.noOutline = true;
    ids.forEach((p, i) => { d.position.set(p[0], p[1] - .05, p[2]); d.scale.setScalar(p[3] * 1.05); d.rotation.set(0, p[4], 0); d.updateMatrix(); im.setMatrixAt(i, d.matrix); cc.setRGB(.9 + (i % 5) * .05, .92 + (i % 7) * .03, .9 + (i % 3) * .05); im.setColorAt(i, cc); });
    scene.add(im);
  });
}

/* ================= 构建: 试剑坪 ================= */
function buildPlaza(scene) {
  const kit = makeKit(scene), { M, shadowOn, add, col } = kit;
  const stone = M(0x8a94a0, { flatShading: true }), darkStone = M(0x5a6472, { flatShading: true });
  const red = M(0xa8372f), black = M(0x2b3038), wood = M(0x6a4a30), gold = M(0xd4b060, { metalness: .4, roughness: .5 });
  const marble = M(0xd9d6cc, { flatShading: true }), white = M(0xf1eee6), tile = M(0xd4a23a, { roughness: .55, metalness: .15, flatShading: true }), lip = M(0x8a2f26, { flatShading: true });
  const glowT = glowTexture('rgba(255,255,255,1)', 'rgba(255,255,255,0)');
  const banners = [], lamps = [], clouds = [], flick = [], falls = [];

  /* ---- 天空 ---- */
  {
    const top = new T.Color(0x3d66aa), mid = new T.Color(0x9cbbe0), hor = new T.Color(0xf4dcc2);
    skyDome(scene, 600, (y, c) => { if (y > 0) c.copy(hor).lerp(mid, Math.min(1, y * 3)).lerp(top, clamp((y - .25) * 1.6, 0, 1)); else c.copy(hor); });
    const sun = new T.Sprite(new T.SpriteMaterial({ map: glowTexture('rgba(255,244,214,1)', 'rgba(255,230,190,0)'), blending: T.AdditiveBlending, depthWrite: false, transparent: true, fog: false }));
    sun.scale.setScalar(260); sun.position.set(-190, 70, -480); scene.add(sun);
  }

  /* ---- 地形 ---- */
  {
    const geo = new T.PlaneGeometry(190, 190, 190, 190); geo.rotateX(-Math.PI / 2); geo.translate(0, 0, -8);
    const pos = geo.attributes.position, cols = new Float32Array(pos.count * 3);
    const c = new T.Color(), cMoss = new T.Color(.60, .67, .52), cStone = new T.Color(.62, .63, .58), cRock = new T.Color(.5, .53, .57), cDeep = new T.Color(.27, .3, .36), cPave = new T.Color(.66, .65, .6);
    for (let i = 0; i < pos.count; i++) {
      const x = pos.getX(i), z = pos.getZ(i), h = plazaH(x, z); pos.setY(i, h);
      const sl = Math.abs(plazaH(x + 1.3, z) - h) + Math.abs(plazaH(x, z + 1.3) - h);
      const r = Math.hypot(x, z);
      c.setRGB(.40, .54, .36);
      if (h > 4.5) c.lerp(cMoss, clamp((h - 4.5) / 5, 0, 1));
      c.lerp(cStone, 1 - smooth(14, 22, r));
      if (sl > .9) c.lerp(cRock, clamp((sl - .9) * 1.4, 0, 1));
      if (h < -1.2) c.lerp(cDeep, clamp((-h - 1.2) / 4, 0, 1));
      if (Math.hypot(x, z - PLAT.z) < PLAT.r + 1.5 || (Math.abs(x) < ST.hw + 1 && z < ST.z0 + 1 && z > PLAT.z)) c.lerp(cPave, .85);
      const j = (rnd() - .5) * .07; c.r += j; c.g += j; c.b += j;
      cols.set([c.r, c.g, c.b], i * 3);
    }
    geo.setAttribute('color', new T.BufferAttribute(cols, 3)); geo.computeVertexNormals();
    const m = new T.Mesh(geo, new T.MeshStandardMaterial({ vertexColors: true, flatShading: true, roughness: 1 }));
    m.receiveShadow = true; scene.add(m);
  }

  /* ---- 试剑坪 ---- */
  const plaza = new T.Mesh(new T.CircleGeometry(15.6, 72).rotateX(-Math.PI / 2), new T.MeshStandardMaterial({ map: plazaTexture(), roughness: .9 }));
  plaza.position.y = .05; plaza.receiveShadow = true; plaza.userData.keep = true; scene.add(plaza);
  const rimGeo = new T.BoxGeometry(2.4, .5, 1.1);
  for (let i = 0; i < 28; i++) {
    const a = i / 28 * TAU, m = new T.Mesh(rimGeo, i % 2 ? stone : darkStone);
    m.position.set(Math.cos(a) * 16, .22, Math.sin(a) * 16); m.rotation.y = -a + Math.PI / 2; shadowOn(m); scene.add(m);
  }
  const runeMat = new T.MeshBasicMaterial({ color: 0x9fe8ff });
  for (let i = 0; i < 6; i++) {
    const a = i * Math.PI / 3, x = Math.cos(a) * 10.5, z = Math.sin(a) * 10.5, y = terrainH(x, z);
    const g = new T.Group();
    add(g, new T.CylinderGeometry(.75, .9, 6, 10), stone, 0, 3, 0);
    add(g, new T.BoxGeometry(2, .5, 2), darkStone, 0, 6.2, 0); add(g, new T.BoxGeometry(2.2, .5, 2.2), darkStone, 0, .25, 0);
    const rune = new T.Mesh(new T.TorusGeometry(.8, .035, 6, 20), runeMat); rune.rotation.x = Math.PI / 2; rune.position.y = 2.2; g.add(rune);
    const rune2 = rune.clone(); rune2.position.y = 3.6; g.add(rune2);
    g.position.set(x, y, z); scene.add(g); col(x, z, 1.0, y, y + 6.5);
  }
  for (let i = 0; i < 4; i++) {
    const a = i * Math.PI / 2 + Math.PI / 4 + .3, x = Math.cos(a) * 13.2, z = Math.sin(a) * 13.2, y = terrainH(x, z);
    const m = new T.Mesh(L.boulder(1.7, 600 + i, { color: 0x7c8794, sx: 1.25, sy: .9, sz: 1.3 }), L.rockMat('cool')); m.position.set(x, y + .75, z); m.rotation.y = rnd() * 6; rnd(); rnd(); shadowOn(m); scene.add(m);
    col(x, z, 1.8, y, y + 2.4);
  }

  /* ---- 松林(实例化) ---- */
  let pineList = [], pineMat = null;
  {
    const list = []; let tries = 0;
    const mats = M(0xffffff, { flatShading: true });
    while (list.length < 170 && tries++ < 6000) {
      const x = rr(-80, 80), z = rr(-92, 78), r = Math.hypot(x, z);
      if (r < 21 || landField(x, z) < 3 || Math.hypot(x, z - 30) < 7) continue;
      if (Math.hypot(x, z - PLAT.z) < PLAT.r + 5 || (Math.abs(x) < ST.hw + 3.5 && z < ST.z0 + 4 && z > PLAT.z)) continue;
      if (Math.hypot(x + 40, z + 22) < 8.5 || Math.hypot(x - 38, z + 4) < 9) continue;
      const y = terrainH(x, z); if (y < -.5) continue;
      const s = rr(.8, 1.6); list.push([x, y, z, s, rnd() * 6]);
      if (r < 45 && list.length < 100) col(x, z, .35 * s, y, y + 3 * s);
    }
    pineList = list; pineMat = mats;
  }
  /* ---- 崖边巨石(位移噪声 + 地层贴图 + 苔顶; 仅装饰, 放在可走区外沿, 不新增碰撞) ---- */
  {
    const bg = []; let tries = 0;
    while (bg.length < 46 && tries++ < 4000) {
      const x = rr(-82, 82), z = rr(-92, 78), r = Math.hypot(x, z);
      if (r < 38 || landField(x, z) < 1.5 || Math.hypot(x, z - PLAT.z) < PLAT.r + 6 || (Math.abs(x) < ST.hw + 6 && z < ST.z0 + 6 && z > PLAT.z) || Math.hypot(x, z - 30) < 9) continue;
      const y = terrainH(x, z); if (y < -.6) continue; const sz = rr(.8, 2.4);
      bg.push(L.place(L.boulder(sz, 700 + bg.length, { color: 0x8c97a4, detail: sz > 1.5 ? 2 : 1, sx: rr(1, 1.5), sy: rr(.7, 1.1), sz: rr(.9, 1.3) }), x, y + sz * .25, z, rnd() * 6));
    }
    scene.add(L.mesh(L.merge(bg), L.rockMat('cool'), { recv: true, cast: true }));
  }

  /* ---- 北·青云山门(牌坊) ---- */
  {
    const gz = -38, gy = terrainH(0, gz), g = new T.Group();
    [-5.2, 5.2].forEach(x => { add(g, new T.CylinderGeometry(.5, .6, 8, 10), red, x, 4, 0); add(g, new T.BoxGeometry(1.7, .5, 1.7), darkStone, x, .25, 0); });
    add(g, new T.BoxGeometry(14, .7, 1), black, 0, 7.9, 0); add(g, new T.BoxGeometry(12, .4, .7), red, 0, 6.3, 0);
    add(g, new T.BoxGeometry(16, .45, 2.4), black, 0, 8.55, 0); add(g, new T.BoxGeometry(10, .45, 1.9), black, 0, 9.0, 0);
    [-1, 1].forEach(s => { const up = add(g, new T.BoxGeometry(1.6, .3, 2.2), black, s * 8.2, 8.9, 0, false); up.rotation.z = s * -.35; });
    const plaque = new T.Mesh(new T.PlaneGeometry(4.4, 1.35), new T.MeshBasicMaterial({ map: plaqueTexture('青云门') })); plaque.position.set(0, 7.1, .52); g.add(plaque);
    g.position.set(0, gy, gz); scene.add(g);
    col(-5.2, gz, .7, gy, gy + 9); col(5.2, gz, .7, gy, gy + 9);
  }

  /* ---- 西·听松亭 (多重檐 + 斗拱 + 起翘, src/scenery_lib.js) ---- */
  {
    const px = -40, pz = -22, py = terrainH(px, pz), g = new T.Group(), pv = L.pavilionParts({ w: 4.2, tiers: 2, seed: 5 });
    const wm = new T.Mesh(pv.wood, L.woodMat()); wm.scale.set(1, 1.5, 1); shadowOn(wm); g.add(wm);
    const rm = new T.Mesh(pv.roof, L.roofMat('slate')); rm.scale.set(1, 1.5, 1); rm.position.y = .35; shadowOn(rm); g.add(rm);
    [[-3.6, -3.6], [3.6, -3.6], [-3.6, 3.6], [3.6, 3.6]].forEach(([x, z]) => col(px + x, pz + z, .45, py, py + 6));
    g.position.set(px, py + .0, pz); scene.add(g);
  }

  /* ---- 东·观礼台 ---- */
  const addFlag = (x, z, h, ph, ry, kind) => {
    const y = terrainH(x, z), W = 2.1, H = 4.4;
    add(scene.children.length ? scene : scene, new T.CylinderGeometry(.09, .12, h, 6), wood, x, y + h / 2, z);
    add(scene, new T.SphereGeometry(.2, 8, 6), gold, x, y + h + .1, z, false);
    const geo = new T.PlaneGeometry(W, H, 8, 1); geo.translate(W / 2, 0, 0);
    const tex = kind ? flagTexture('#eef3f8', '#4aa3c8', '#2a6f95', '青云') : flagTexture('#3f9fc4', '#eef3f8', '#f6fbff', '剑道');
    const m = new T.Mesh(geo, new T.MeshStandardMaterial({ map: tex, side: T.DoubleSide, roughness: .9 })); m.castShadow = false; m.userData.keep = true;
    m.position.set(x, y + h - H / 2 - .3, z); m.rotation.y = ry; scene.add(m);
    banners.push({ m, ph, ry, base: Float32Array.from(geo.attributes.position.array), W });
  };
  {
    const bx = 38, bz = -8, by = terrainH(bx, bz);
    const stairs = new T.Group();
    for (let i = 0; i < 5; i++) add(stairs, new T.BoxGeometry(12 - i * 1.4, .6, 2.2), i % 2 ? stone : darkStone, 0, .3 + i * .6, i * 1.6);
    stairs.position.set(bx, by - .4, bz - 4); stairs.rotation.y = .3; scene.add(stairs);
    for (let i = 0; i < 4; i++) {
      const x = bx + (i - 1.5) * 4.2 + 6, z = bz + 4, y = terrainH(x, z);
      add(scene, new T.CylinderGeometry(.08, .1, 7, 6), wood, x, y + 3.5, z);
      const flag = new T.Mesh(new T.PlaneGeometry(1.5, 4, 1, 6), new T.MeshStandardMaterial({ color: i % 2 ? 0xeef3f8 : 0x4aa3c8, side: T.DoubleSide, roughness: .9 }));
      flag.position.set(x + .8, y + 4.8, z); flag.userData.keep = true; scene.add(flag); banners.push({ m: flag, ph: i * 1.3, ry: 0 });
    }
  }
  /* ---- 广场四周旌旗 ---- */
  for (let i = 0; i < 15; i++) {
    const a = i / 15 * TAU + .21, R = 23.5 + (i % 2) * 1.2, x = Math.cos(a) * R, z = Math.sin(a) * R;
    if (Math.hypot(x - 38, z + 4) < 12 || Math.hypot(x + 40, z + 22) < 9) continue;
    if (landField(x, z) < 2) continue;
    addFlag(x, z, 8.6 + (i % 3) * .5, i * .9, -a + Math.PI / 2 + Math.PI / 2, i % 2);
  }

  /* ---- 石灯 ---- */
  for (let i = 0; i < 10; i++) {
    const a = i / 10 * TAU + .15, x = Math.cos(a) * 19, z = Math.sin(a) * 19, y = terrainH(x, z), g = new T.Group();
    add(g, new T.CylinderGeometry(.2, .28, 2.2, 8), stone, 0, 1.1, 0); add(g, new T.BoxGeometry(.8, .7, .8), darkStone, 0, 2.5, 0);
    const cap = add(g, new T.ConeGeometry(.7, .5, 4), black, 0, 3.1, 0, false); cap.rotation.y = Math.PI / 4;
    add(g, new T.SphereGeometry(.2, 8, 6), new T.MeshBasicMaterial({ color: 0xffe9b0 }), 0, 2.5, 0, false);
    const gl = new T.Sprite(new T.SpriteMaterial({ map: glowT, color: 0xffd890, blending: T.AdditiveBlending, depthWrite: false, transparent: true, opacity: .8 }));
    gl.scale.setScalar(2.6); gl.position.y = 2.5; g.add(gl); lamps.push(gl);
    g.position.set(x, y, z); scene.add(g); col(x, z, .4, y, y + 3);
  }

  /* ---- 北·山门石阶(直通剑心殿) ---- */
  {
    const y0 = baseH(0, ST.z0), rise = (TH - y0) / ST.n, W = ST.hw * 2;
    const geo = new T.BoxGeometry(W, 1.2, ST.d + .04), mA = M(0xa7a79f, { flatShading: true }), mB = M(0x9a9b94, { flatShading: true });
    for (let i = 0; i < ST.n; i++) {
      const top = y0 + (i + 1) * rise;
      add(scene, geo, i % 2 ? mA : mB, 0, top - .6 + .02, ST.z0 - (i + .5) * ST.d);
    }
    // 两侧石栏(随山势倾斜)
    const len = Math.hypot(ST.n * ST.d, TH - y0), ang = Math.atan2(TH - y0, ST.n * ST.d);
    [-1, 1].forEach(s => {
      const bar = add(scene, new T.BoxGeometry(.6, .8, len), marble, s * (ST.hw + .45), (y0 + TH) / 2 + .55, ST.z0 - ST.n * ST.d / 2); bar.rotation.x = ang;
      add(scene, new T.BoxGeometry(.8, 1.5, .8), marble, s * (ST.hw + .45), y0 + .75, ST.z0 + .3);
      add(scene, new T.BoxGeometry(.8, 1.5, .8), marble, s * (ST.hw + .45), TH + .75, ST.z0 - ST.n * ST.d - .2);
      add(scene, new T.SphereGeometry(.38, 8, 6), gold, s * (ST.hw + .45), TH + 1.7, ST.z0 - ST.n * ST.d - .2, false);
      add(scene, new T.SphereGeometry(.38, 8, 6), gold, s * (ST.hw + .45), y0 + 1.7, ST.z0 + .3, false);
    });
    [-1, 1].forEach(sd => { const bm = new T.Mesh(L.balustrade([sd * (ST.hw + .45), y0 + .1, ST.z0 - .2], [sd * (ST.hw + .45), TH + .1, ST.z0 - ST.n * ST.d + .2], 1.7, 0xd9d6cc, .9), L.woodMat()); bm.castShadow = true; scene.add(bm); });
    // 沿阶石灯
    for (let k = 0; k < 3; k++) [-1, 1].forEach(s => {
      const z = ST.z0 - 2.5 - k * 4, y = y0 + (-(z - ST.z0) / ST.d) * rise + .8, x = s * (ST.hw + 1.7), g = new T.Group();
      add(g, new T.CylinderGeometry(.14, .2, 1.5, 8), stone, 0, .75, 0); add(g, new T.BoxGeometry(.6, .5, .6), darkStone, 0, 1.75, 0);
      const cap = add(g, new T.ConeGeometry(.5, .4, 4), black, 0, 2.2, 0, false); cap.rotation.y = Math.PI / 4;
      add(g, new T.SphereGeometry(.15, 8, 6), new T.MeshBasicMaterial({ color: 0xffe9b0 }), 0, 1.75, 0, false);
      const gl = new T.Sprite(new T.SpriteMaterial({ map: glowT, color: 0xffd890, blending: T.AdditiveBlending, depthWrite: false, transparent: true, opacity: .8 }));
      gl.scale.setScalar(2.2); gl.position.y = 1.75; g.add(gl); lamps.push(gl);
      g.position.set(x, plazaH(x, z) - .1, z); scene.add(g);
    });
  }

  /* ---- 剑心殿 ---- */
  {
    const cz = PLAT.z, fy = TH + TIERS[2][2], g = new T.Group(); g.position.set(0, 0, cz);
    // 三层台基
    TIERS.forEach(([hx, hz, th]) => { add(g, new T.BoxGeometry(hx * 2, 1.2, hz * 2), marble, 0, TH + th - .6, 0); add(g, new T.BoxGeometry(hx * 2 + .5, .22, hz * 2 + .5), stone, 0, TH + th - .11, 0, false); add(g, new T.BoxGeometry(hx * 2 + .2, .16, hz * 2 + .2), darkStone, 0, TH + th - .55, 0, false); });
    // 前沿台基栏杆小柱
    { const bg = L.merge([L.balustrade([-13.4, TH + TIERS[0][2], TIERS[0][1] - .35], [13.4, TH + TIERS[0][2], TIERS[0][1] - .35], 2.4, 0xd9d6cc, .95), L.balustrade([-13.4, TH + TIERS[0][2], -TIERS[0][1] + .35], [13.4, TH + TIERS[0][2], -TIERS[0][1] + .35], 2.4, 0xd9d6cc, .95), L.balustrade([-13.4, TH + TIERS[0][2], -TIERS[0][1] + .35], [-13.4, TH + TIERS[0][2], TIERS[0][1] - .35], 2.4, 0xd9d6cc, .95), L.balustrade([13.4, TH + TIERS[0][2], -TIERS[0][1] + .35], [13.4, TH + TIERS[0][2], TIERS[0][1] - .35], 2.4, 0xd9d6cc, .95)]); const bm = new T.Mesh(bg, L.woodMat()); bm.castShadow = true; g.add(bm); }
    // 红柱 8 根(3x3 去中心)
    const pillarG = new T.CylinderGeometry(.5, .56, 6.6, 14), plinthG = new T.CylinderGeometry(.8, .9, .4, 14), capG = new T.BoxGeometry(1.6, .5, 1.6);
    const px = [-8.5, 0, 8.5], pz = [5.5, 0, -5.5];
    px.forEach(x => pz.forEach(z => {
      if (!x && !z) return;
      add(g, plinthG, darkStone, x, fy + .2, z); add(g, pillarG, red, x, fy + 3.7, z); add(g, capG, tile, x, fy + 6.85, z);
      col(x, cz + z, .75, fy, fy + 7.2);
    }));
    // 檐下额枋 + 斗拱
    const beamY = fy + 7.35;
    [5.5, -5.5].forEach(z => { add(g, new T.BoxGeometry(18.4, .8, .9), red, 0, beamY, z); add(g, new T.BoxGeometry(18.4, .3, 1.3), tile, 0, beamY + .55, z, false); });
    [-8.5, 8.5].forEach(x => { add(g, new T.BoxGeometry(.9, .8, 11.4), red, x, beamY, 0); add(g, new T.BoxGeometry(1.3, .3, 11.4), tile, x, beamY + .55, 0, false); });
    // 白墙
    const wallH = 6.4, wy = fy + wallH / 2;
    add(g, new T.BoxGeometry(17.2, wallH, .6), white, 0, wy, -5.2); col(0, cz - 5.2, 1, fy, fy + 6);
    for (let x = -7; x <= 7; x += 2.3) col(x, cz - 5.2, 1.3, fy, fy + 6);
    [-1, 1].forEach(s => {
      add(g, new T.BoxGeometry(.6, wallH, 8.4), white, s * 8.2, wy, -1);
      for (let z = -4; z <= 3; z += 2.3) col(s * 8.2, cz + z, 1.3, fy, fy + 6);
      add(g, new T.BoxGeometry(5.8, wallH, .6), white, s * 5.3, wy, 3.2);
      col(s * 5.6, cz + 3.2, 1.5, fy, fy + 6); col(s * 7.4, cz + 3.2, 1.3, fy, fy + 6);
      add(g, new T.BoxGeometry(.5, wallH, .7), red, s * 2.45, wy, 3.2);                     // 门框
      const leaf = add(g, new T.BoxGeometry(1.6, 4.6, .16), M(0x8c2a22), s * 1.7, fy + 2.6, 3.9); leaf.rotation.y = s * -1.15;   // 半开门扉
    });
    add(g, new T.BoxGeometry(5.4, 1.4, .7), red, 0, fy + 5.7, 3.2);                          // 门楣
    // 殿内: 暗室 + 剑座
    add(g, new T.BoxGeometry(15.6, .1, 8.2), M(0x2a2630), 0, fy + .06, -1, false);
    add(g, new T.CylinderGeometry(1.4, 1.7, .8, 8), darkStone, 0, fy + .4, -2.8);
    const sw = add(g, new T.BoxGeometry(.36, 4.2, .1), new T.MeshBasicMaterial({ color: 0xaef0ff }), 0, fy + 3.1, -2.8, false);
    add(g, new T.BoxGeometry(1.3, .22, .2), gold, 0, fy + 1.3, -2.8, false);
    const sg = new T.Sprite(new T.SpriteMaterial({ map: glowT, color: 0x8fe0ff, blending: T.AdditiveBlending, depthWrite: false, transparent: true, opacity: .85 })); sg.scale.setScalar(7); sg.position.set(0, fy + 3, -2.2); g.add(sg); flick.push({ s: sg, base: 7, a: .6, f: 1.6, ph: 0 });
    // 红灯笼
    [-6.2, -2.2, 2.2, 6.2].forEach((x, i) => {
      add(g, new T.SphereGeometry(.42, 10, 8), new T.MeshBasicMaterial({ color: 0xe0452e }), x, fy + 6.3, 5.9, false).scale.y = 1.25;
      const lg = new T.Sprite(new T.SpriteMaterial({ map: glowT, color: 0xff9060, blending: T.AdditiveBlending, depthWrite: false, transparent: true, opacity: .6 })); lg.scale.setScalar(2); lg.position.set(x, fy + 6.3, 5.9); g.add(lg); lamps.push(lg);
    });
    // 屋顶: 庞大下檐 + 上檐 (ConeGeometry 4 段旋转 45° 压扁)
    const eave = fy + 7.9, goldTile = L.roofMat('gold'), pyr = (hx, hz, H, mat, y) => { const m = new T.Mesh(L.roofGeo(hx, hz, H, H * .2, 0xffffff, 12), goldTile); m.position.set(0, y, 0); shadowOn(m); g.add(m); return m; };
    const roofCorner = (hx, hz, y, sc) => {      // 翘角: 脊兽 + 角铃(屋面本身已带起翘)
      [-1, 1].forEach(sx => [-1, 1].forEach(sz => {
        const up = (sc > 1.2 ? 3.6 : 3.6) * .2; add(g, new T.SphereGeometry(.26 * sc, 6, 5), gold, sx * hx * 1.16, y + up + .15, sz * hz * 1.16, false);
        add(g, new T.ConeGeometry(.16 * sc, .6 * sc, 5), gold, sx * hx * 1.16, y + up + .55 * sc, sz * hz * 1.16, false);
      }));
    };
    const ridges = (hx, hz, y, H) => { const m = new T.Mesh(L.hipRidges(hx, hz, H, H * .2, 0xe0b44a), L.woodMat()); m.position.set(0, y, 0); shadowOn(m); g.add(m); };
    // 下檐
    const HL = 3.6, HXL = 13.4, HZL = 9.8;
    add(g, new T.BoxGeometry(HXL * 2 + .3, .4, HZL * 2 + .3), lip, 0, eave - .1, 0, false);
    pyr(HXL, HZL, HL, tile, eave); ridges(HXL, HZL, eave, HL); roofCorner(HXL, HZL, eave, 1.3);
    // 上层殿身(收分) + 上檐
    const ub = 3.2, uy = eave + 1.1, UX = 6.6, UZ = 4.1;
    add(g, new T.BoxGeometry(UX * 2, ub, UZ * 2), white, 0, uy + ub / 2, 0);
    add(g, new T.BoxGeometry(UX * 2 + .4, .5, UZ * 2 + .4), red, 0, uy + ub - .1, 0, false);
    [-1, 1].forEach(sx => [-1, 1].forEach(sz => add(g, new T.CylinderGeometry(.24, .26, ub, 8), red, sx * UX, uy + ub / 2, sz * UZ, false)));
    const plaque = new T.Mesh(new T.PlaneGeometry(5.2, 1.62), new T.MeshBasicMaterial({ map: plaqueTexture('剑心殿') })); plaque.position.set(0, uy + ub / 2 + .1, UZ + .04); g.add(plaque);
    const eave2 = uy + ub + .15, HXU = 10, HZU = 7, HU = 3.6;
    add(g, new T.BoxGeometry(HXU * 2 + .3, .4, HZU * 2 + .3), lip, 0, eave2 - .1, 0, false);
    pyr(HXU, HZU, HU, tile, eave2); ridges(HXU, HZU, eave2, HU); roofCorner(HXU, HZU, eave2, 1.1);
    add(g, new T.CylinderGeometry(.18, .25, 1.0, 8), gold, 0, eave2 + HU + .3, 0, false);
    add(g, new T.SphereGeometry(.7, 12, 10), gold, 0, eave2 + HU + 1.1, 0, false);
    const tg = new T.Sprite(new T.SpriteMaterial({ map: glowT, color: 0xffe0a0, blending: T.AdditiveBlending, depthWrite: false, transparent: true, opacity: .8 })); tg.scale.setScalar(5); tg.position.set(0, eave2 + HU + 1.1, 0); g.add(tg); flick.push({ s: tg, base: 5, a: .5, f: 2.2, ph: 1 });
    scene.add(g);

    // 石狮一对
    const lionMat = M(0xc7c3b8, { flatShading: true });
    [-1, 1].forEach(s => {
      const lx = s * 6.4, lz = -54.6, ly = terrainH(lx, lz), L = new T.Group();
      add(L, new T.BoxGeometry(2, .7, 2.4), marble, 0, .35, 0);
      add(L, new T.BoxGeometry(1.2, 1.1, 1.6), lionMat, 0, 1.25, -.1);                     // 躯干
      add(L, new T.SphereGeometry(.7, 8, 6), lionMat, 0, 1.2, -.7).scale.set(1, .9, .9);   // 后腿
      add(L, new T.BoxGeometry(.9, 1.5, .7), lionMat, 0, 1.55, .5);                         // 胸
      add(L, new T.BoxGeometry(.28, 1.1, .3), lionMat, -.3, 1.0, .8); add(L, new T.BoxGeometry(.28, 1.1, .3), lionMat, .3, 1.0, .8);
      add(L, new T.DodecahedronGeometry(.62, 0), lionMat, 0, 2.3, .55);                      // 鬃
      add(L, new T.SphereGeometry(.46, 8, 6), lionMat, 0, 2.25, .85);                        // 头
      add(L, new T.BoxGeometry(.5, .22, .4), lionMat, 0, 2.05, 1.2);                         // 口鼻
      add(L, new T.ConeGeometry(.12, .3, 4), lionMat, -.3, 2.8, .6, false); add(L, new T.ConeGeometry(.12, .3, 4), lionMat, .3, 2.8, .6, false);
      add(L, new T.SphereGeometry(.28, 8, 6), gold, s * .62, .98, 1.0, false);               // 绣球
      add(L, new T.SphereGeometry(.09, 6, 4), new T.MeshBasicMaterial({ color: 0x20252d }), -.17, 2.35, 1.22, false); add(L, new T.SphereGeometry(.09, 6, 4), new T.MeshBasicMaterial({ color: 0x20252d }), .17, 2.35, 1.22, false);
      L.scale.setScalar(1.25); L.position.set(lx, ly, lz); L.rotation.y = -s * .12; scene.add(L); col(lx, lz, 1.2, ly, ly + 3.8);
    });
    // 香鼎
    {
      const bx = 0, bz = -57.8, by = terrainH(bx, bz), B = new T.Group(), bronze = M(0x7a5a2e, { metalness: .6, roughness: .45, flatShading: true });
      add(B, new T.BoxGeometry(3.2, .5, 3.2), marble, 0, .25, 0); add(B, new T.CylinderGeometry(1.35, 1.5, .3, 12), darkStone, 0, .65, 0);
      for (let k = 0; k < 3; k++) { const a = k / 3 * TAU + .5; const lg = add(B, new T.CylinderGeometry(.2, .26, 1.1, 8), bronze, Math.cos(a) * .85, 1.35, Math.sin(a) * .85); lg.rotation.set(Math.sin(a) * .15, 0, -Math.cos(a) * .15); }
      add(B, new T.CylinderGeometry(1.35, .95, 1.4, 14), bronze, 0, 2.3, 0);
      const rim = add(B, new T.TorusGeometry(1.35, .12, 6, 20), bronze, 0, 3.0, 0, false); rim.rotation.x = Math.PI / 2;
      [-1, 1].forEach(s => { const h = add(B, new T.TorusGeometry(.4, .09, 6, 10, Math.PI), bronze, s * 1.4, 3.3, 0, false); h.rotation.z = s > 0 ? 0 : Math.PI; });
      add(B, new T.CylinderGeometry(1.15, 1.15, .1, 14), new T.MeshBasicMaterial({ color: 0x3a1a10 }), 0, 2.95, 0, false);
      const cone = add(B, new T.ConeGeometry(.55, 1.6, 7), new T.MeshBasicMaterial({ color: 0xffa040, transparent: true, opacity: .85 }), 0, 3.8, 0, false); cone.userData.keep = true;
      const fl = new T.Sprite(new T.SpriteMaterial({ map: glowT, color: 0xff9a3a, blending: T.AdditiveBlending, depthWrite: false, transparent: true, opacity: .9 })); fl.scale.setScalar(3); fl.position.y = 3.9; B.add(fl);
      flick.push({ s: fl, base: 3, a: .8, f: 9, ph: 2, cone });
      B.position.set(bx, by, bz); scene.add(B); col(bx, bz, 1.7, by, by + 4.5);
    }
  }

  /* ---- 远景: 云海(单次绘制) / 噪声峭壁群 / 浮岛 / 瀑布 ---- */
  const sea = (() => {
    const items = [], lc = [[.95, .93, .9], [.82, .87, .95], [1, .96, .9]];
    for (let i = 0; i < 44; i++) { const a = rnd() * TAU, r = rr(30, 290), w = rr(100, 210), c = lc[i % 3]; items.push({ a, r, y: rr(-27, -14), sx: w, sy: w * rr(.22, .36), c, op: rr(.75, 1), sp: rr(.004, .012) * (rnd() < .5 ? 1 : -1) * .12 }); }
    for (let i = 0; i < 16; i++) { const a = rnd() * TAU, r = rr(48, 100), w = rr(26, 50); items.push({ a, r, y: rr(-6, 6), sx: w, sy: w * rr(.28, .4), c: [1, 1, 1], op: rr(.22, .42), sp: rr(.004, .01) * .12 }); }
    for (let i = 0; i < 10; i++) { const a = rnd() * TAU, w = rr(160, 280); items.push({ a, r: rr(250, 330), y: rr(10, 90), sx: w, sy: w * rr(.12, .2), c: [.9, .92, 1], op: rr(.18, .32), sp: rr(.002, .005) * .12 }); }
    const lay = L.puffLayer(items, -3); scene.add(lay.mesh); return lay;
  })();
  {
    const geos = [], tint = (t, ny) => new T.Color().setRGB(lerp(.6, .9, t), lerp(.68, .95, t), lerp(.78, 1, t));
    for (let i = 0; i < 34; i++) {
      const a = i / 34 * TAU + rnd() * .2, r = rr(120, 285), h = rr(80, 200), rb = h * rr(.1, .17), g = L.crag({ h, rb, rt: rr(1, 3), seg: 10, rings: 12, seed: 300 + i, amp: .36, steps: .2, uvScale: 22, cap: 'peak', tint, prof: rr(1.3, 2), ledges: 6 });
      geos.push(L.place(g, Math.cos(a) * r, -70 + rr(0, 20), Math.sin(a) * r, rnd() * 6));
    }
    const m = L.mesh(L.merge(geos), L.rockMat('cool'), {}); scene.add(m);
  }
  // 山腰松林台(远处矮丘 + 松)
  {
    const list = [], hg = [];
    for (let i = 0; i < 9; i++) {
      const a = i / 9 * TAU + .3, r = rr(105, 150), hh = rr(30, 60), rad = rr(20, 34), x = Math.cos(a) * r, z = Math.sin(a) * r;
      hg.push(L.place(L.crag({ h: hh, rb: rad, rt: rad * .12, seg: 12, rings: 10, seed: 500 + i, amp: .22, steps: .12, uvScale: 16, cap: 'peak', prof: 1.1, tint: (t, ny) => new T.Color().setRGB(lerp(.58, .8, t), lerp(.74, .9, t), lerp(.6, .8, t)).lerp(new T.Color(.4, .66, .36), ny > .55 ? .6 : .15) }), x, -36, z, rnd() * 6));
      for (let k = 0; k < 7; k++) { const aa = rnd() * TAU, rd = rr(2, rad * .5), ty = hh - 36 - (rd / (rad)) * hh * .9; list.push([x + Math.cos(aa) * rd, ty, z + Math.sin(aa) * rd, rr(1.6, 2.6), rnd() * 6]); }
    }
    scene.add(L.mesh(L.merge(hg), L.rockMat('cool'), {}));
    buildPines(kit, pineList.concat(list), pineMat);
  }
  // 浮岛 + 飞檐小亭
  const coneG = new T.ConeGeometry(1.7, 2.2, 7), pineMats = [M(0x2f5040, { flatShading: true }), M(0x3a604a, { flatShading: true })];
  for (let i = 0; i < 6; i++) {
    const a = i / 6 * TAU + .4, r = rr(85, 125), y = rr(8, 36), s = rr(.8, 1.4);
    const g = new T.Group();
    add(g, new T.CylinderGeometry(11 * s, 9 * s, 2.5, 9), M(0x5e7f52, { flatShading: true }), 0, 0, 0);
    const bot = add(g, new T.ConeGeometry(9 * s, 15 * s, 8), M(0x6a7482, { flatShading: true }), 0, -8 * s, 0, false); bot.rotation.x = Math.PI;
    if (i % 2 === 0) {   // 小亭
      const P = new T.Group(); [[-2, -2], [2, -2], [-2, 2], [2, 2]].forEach(([x, z]) => add(P, new T.CylinderGeometry(.18, .2, 2.8, 6), red, x, 1.4, z, false));
      add(P, new T.BoxGeometry(5.4, .3, 5.4), lip, 0, 2.9, 0, false);
      const rf = add(P, new T.ConeGeometry(4.6, 2, 4), tile, 0, 4.0, 0, false); rf.rotation.y = Math.PI / 4;
      add(P, new T.SphereGeometry(.28, 6, 5), gold, 0, 5.2, 0, false); add(P, new T.BoxGeometry(5, .3, 5), marble, 0, .15, 0, false);
      P.position.y = 1.2; P.scale.setScalar(1.3); g.add(P);
    } else for (let k = 0; k < 4; k++) { const t = new T.Mesh(coneG, pineMats[k % 2]); t.position.set(rr(-6, 6) * s, 2.5, rr(-6, 6) * s); t.scale.setScalar(rr(1, 1.5)); g.add(t); }
    g.position.set(Math.cos(a) * r, y, Math.sin(a) * r); g.userData = { y, ph: i, dyn: true }; scene.add(g); clouds.push(g);
  }
  // 瀑布: 远处西北崖壁
  {
    const cx = -150, cz = -105, cliff = L.mesh(L.crag({ h: 170, rb: 52, rt: 30, seg: 18, rings: 16, seed: 91, amp: .22, steps: .12, uvScale: 22, cap: 'flat', prof: 1, tint: (t) => new T.Color().setRGB(lerp(.62, .85, t), lerp(.68, .9, t), lerp(.78, .98, t)) }), L.rockMat('cool'), {}); cliff.position.set(cx, -70, cz); scene.add(cliff);
    const ft = fallTexture(), fm = new T.Mesh(new T.PlaneGeometry(13, 100), new T.MeshBasicMaterial({ map: ft, transparent: true, depthWrite: false, opacity: .9, side: T.DoubleSide }));
    const dir = new T.Vector3(-cx, 0, -cz).normalize(); fm.position.set(cx + dir.x * 38, 30, cz + dir.z * 38); fm.rotation.y = Math.atan2(dir.x, dir.z); scene.add(fm); falls.push(ft);
    const mistTex = glowTexture('rgba(255,255,255,.75)', 'rgba(255,255,255,0)');
    const mist = new T.Sprite(new T.SpriteMaterial({ map: mistTex, transparent: true, depthWrite: false, opacity: .9 })); mist.scale.set(60, 26, 1); mist.position.set(fm.position.x + dir.x * 4, -16, fm.position.z + dir.z * 4); scene.add(mist);
    const top = new T.Mesh(new T.ConeGeometry(30, 26, 7), M(0x4d6a58, { flatShading: true })); top.position.set(cx, 108, cz); scene.add(top);
  }

  const exC = mkCtx(scene, TW, 11); exitMarker(exC, 0, terrainH(0, 30), 30, 2.4, 0, '下山', 0xbfe8ff); exC.lamps.forEach(l => lamps.push(l));
  batchStatic(scene);
  return {
    banners, lamps, clouds,
    update(dt, t) {
      exC.anim.forEach(f => f(dt, t));
      sea.uniforms.uT.value = t;
      clouds.forEach(c => {
        if (c.isSprite) { c.userData.a += c.userData.sp * dt * .12; c.position.x = Math.cos(c.userData.a) * c.userData.r; c.position.z = Math.sin(c.userData.a) * c.userData.r; }
        else c.position.y = c.userData.y + Math.sin(t * .3 + c.userData.ph) * 1.2;
      });
      lamps.forEach((l, i) => { const b = l.userData.b || (l.userData.b = l.scale.x); l.scale.setScalar(b + Math.sin(t * 3 + i) * b * .09); });
      flick.forEach(f => { const k = 1 + Math.sin(t * f.f + f.ph) * f.a * .12 + Math.sin(t * f.f * 2.3 + f.ph) * f.a * .08; f.s.scale.setScalar(f.base * k); if (f.cone) { f.cone.scale.set(1 + Math.sin(t * 11) * .12, 1 + Math.sin(t * 8 + 1) * .2, 1 + Math.sin(t * 11) * .12); } });
      banners.forEach(b => {
        b.m.rotation.y = (b.ry || 0) + Math.sin(t * 1.6 + b.ph) * .25;
        if (b.base) { const p = b.m.geometry.attributes.position, B = b.base; for (let i = 0; i < p.count; i++) { const x = B[i * 3]; p.setZ(i, Math.sin(x * 2.6 - t * 4 + b.ph) * .22 * (x / b.W)); } p.needsUpdate = true; }
      });
      falls.forEach(f => { f.offset.y = -t * .5; });
    },
  };
}

/* ================= 构建: 云海 ================= */
function buildCloud(scene) {
  const kit = makeKit(scene), { M, shadowOn, add, col } = kit;
  const glowT = glowTexture('rgba(255,255,255,1)', 'rgba(255,255,255,0)');
  const clouds = [], rocks = [], lamps = [], banners = [];
  const stone = M(0x8fa6a6, { flatShading: true }), darkStone = M(0x56707a, { flatShading: true }), warmStone = M(0x9fb6b2, { flatShading: true });
  const gold = M(0xe6bd5a, { metalness: .5, roughness: .4, emissive: 0x6a4a10, flatShading: true });

  /* ---- 夜空 + 月 + 星 + 云海 + 背景峭壁群 (src/scenery_cloud.js) ---- */
  nightSky(scene, skyDome);
  const sea = cloudSea(scene), field = spireField(scene, PEAKS);

  /* ---- 中央悬空石台 ---- */
  {
    const g = new T.Group();
    const top = new T.Mesh(new T.CircleGeometry(PR, 72).rotateX(-Math.PI / 2), new T.MeshStandardMaterial({ map: plazaTexture(), roughness: .85 })); top.position.y = .04; top.receiveShadow = true; g.add(top);
    add(g, new T.CylinderGeometry(PR + .2, PR - .3, 2.6, 56), M(0x5f7a80, { flatShading: true }), 0, -1.3, 0);
    for (let i = 0; i < 40; i++) { const a = i / 40 * TAU; add(g, new T.BoxGeometry(2.0, .55, 1.0), i % 2 ? stone : darkStone, Math.cos(a) * (PR - .45), .22, Math.sin(a) * (PR - .45), false).rotation.y = -a + Math.PI / 2; }
    // 倒锥形岩体
    const rockG = L.hangingCrag({ h: 46, rb: PR - .4, rt: 3.5, seg: 28, rings: 18, seed: 7, amp: .2, steps: .14, uvScale: 9, prof: 1.2, tint: (t, ny) => new T.Color().setRGB(lerp(.7, .4, t), lerp(.82, .56, t), lerp(.78, .58, t)).multiplyScalar(ny > .6 ? 1.1 : 1) });
    const body = new T.Mesh(rockG, L.rockMat('jade'), {}); body.position.y = -2.6; body.castShadow = true; body.userData.keep = true; g.add(body);
    for (let i = 0; i < 12; i++) { const a = i / 12 * TAU + .2, rd = rr(PR * .55, PR * .85), h = rr(5, 12); const m = add(g, new T.ConeGeometry(rr(1, 2.2), h, 5), darkStone, Math.cos(a) * rd, -2.6 - h / 2 - rr(0, 4), Math.sin(a) * rd, false); m.rotation.x = Math.PI; }
    // 石栏
    const rail = add(g, new T.TorusGeometry(PR - .7, .12, 6, 90), warmStone, 0, 1.15, 0, false); rail.rotation.x = Math.PI / 2;
    const postG = new T.BoxGeometry(.4, 1.3, .4), capG = new T.SphereGeometry(.28, 6, 5);
    for (let i = 0; i < 36; i++) { const a = i / 36 * TAU; add(g, postG, warmStone, Math.cos(a) * (PR - .7), .65, Math.sin(a) * (PR - .7), false); if (i % 3 === 0) add(g, capG, gold, Math.cos(a) * (PR - .7), 1.5, Math.sin(a) * (PR - .7), false); }
    // 八卦符文环发光
    const ring = new T.Mesh(new T.RingGeometry(PR * .5, PR * .5 + .25, 72).rotateX(-Math.PI / 2), new T.MeshBasicMaterial({ color: 0xffd890, transparent: true, opacity: .55, depthWrite: false })); ring.position.y = .09; g.add(ring);
    scene.add(g);
    col(0, 0, PR - .3, -44, 0);
    // 残柱 8 根
    const hs = [4, 7.5, 5, 9, 3.5, 6.5, 8, 4.5];
    for (let i = 0; i < 8; i++) {
      let a = i / 8 * TAU + .35 + (i % 2) * .12; if (Math.hypot(Math.cos(a) * 12 - 10, Math.sin(a) * 12 - 6) < 4.5) a += .5; const rd = 9.5 + (i % 3) * 2.6 + ((i * 7) % 3) * .6, x = Math.cos(a) * rd, z = Math.sin(a) * rd, h = hs[i];
      const geo = new T.CylinderGeometry(.8, .95, h, 10), pp = geo.attributes.position;
      for (let k = 0; k < pp.count; k++) if (pp.getY(k) > h / 2 - .01) pp.setY(k, pp.getY(k) + pp.getX(k) * .35 + Math.sin(k * 5.1) * .18);
      geo.computeVertexNormals();
      const P = new T.Group(); add(P, geo, i % 2 ? stone : warmStone, 0, h / 2, 0); add(P, new T.BoxGeometry(2.2, .5, 2.2), darkStone, 0, .25, 0);
      const rn = new T.Mesh(new T.TorusGeometry(.88, .035, 6, 20), new T.MeshBasicMaterial({ color: 0xffd890 })); rn.rotation.x = Math.PI / 2; rn.position.y = h * .45; P.add(rn);
      if (i % 3 === 0) { const f = add(P, new T.CylinderGeometry(.7, .8, 1.8, 8), stone, 1.7, .6, .6, false); f.rotation.z = 1.35; }   // 倒落残段
      P.position.set(x, 0, z); P.rotation.y = a; scene.add(P); col(x, z, 1.05, 0, h + .3);
    }
    for (let i = 0; i < 14; i++) { const a = rnd() * TAU, rd = rr(5, PR - 2); const m = new T.Mesh(new T.DodecahedronGeometry(rr(.3, .7), 0), darkStone); m.position.set(Math.cos(a) * rd, .2, Math.sin(a) * rd); m.rotation.set(rnd() * 3, rnd() * 3, 0); scene.add(m); }
    // 巨剑碑(高约30, 剑尖朝下插入台面)
    {
      const S = new T.Group(), bladeM = new T.MeshStandardMaterial({ color: 0xc9d3e4, metalness: .7, roughness: .35, emissive: 0x4a7cc0, emissiveIntensity: .45, flatShading: true });
      const sh = new T.Shape(); sh.moveTo(0, 0); sh.lineTo(1.2, 3.5); sh.lineTo(1.75, 21); sh.lineTo(-1.75, 21); sh.lineTo(-1.2, 3.5); sh.closePath();
      const bg = new T.ExtrudeGeometry(sh, { depth: .9, bevelEnabled: true, bevelThickness: .25, bevelSize: .18, bevelSegments: 1 }); bg.translate(0, 0, -.45);
      add(S, bg, bladeM, 0, .0, 0);
      add(S, new T.BoxGeometry(.28, 18, 1.5), new T.MeshBasicMaterial({ color: 0x9fe0ff }), 0, 12, 0, false);   // 血槽微光
      // 铭文竖光
      for (let k = 0; k < 6; k++) add(S, new T.BoxGeometry(1.5, .22, 1.3), new T.MeshBasicMaterial({ color: 0xbff0ff }), 0, 5 + k * 2.6, 0, false);
      add(S, new T.BoxGeometry(11, .9, 1.7), gold, 0, 21.5, 0);                                              // 剑格
      [-1, 1].forEach(s => { const w = add(S, new T.BoxGeometry(2.8, .9, 1.7), gold, s * 6.4, 22.0, 0); w.rotation.z = s * .38; add(S, new T.SphereGeometry(.7, 8, 6), gold, s * 7.7, 22.7, 0, false); });
      add(S, new T.BoxGeometry(2.2, 1.4, 1.9), gold, 0, 22.1, 0, false);
      add(S, new T.CylinderGeometry(.55, .55, 5.2, 10), M(0x2f2630), 0, 25, 0);                              // 剑柄
      for (let k = 0; k < 5; k++) { const w = add(S, new T.TorusGeometry(.56, .08, 5, 10), gold, 0, 22.9 + k * 1, 0, false); w.rotation.x = Math.PI / 2; }
      add(S, new T.SphereGeometry(1.0, 12, 10), gold, 0, 28.0, 0); add(S, new T.ConeGeometry(.5, 1.6, 8), gold, 0, 29.4, 0, false);
      for (let k = 0; k < 7; k++) { const a = k / 7 * TAU; const m = add(S, new T.DodecahedronGeometry(rr(.9, 1.5), 0), darkStone, Math.cos(a) * 3.2, .5, Math.sin(a) * 3.2, false); m.rotation.set(rnd() * 3, rnd() * 3, 0); }
      const gl = new T.Sprite(new T.SpriteMaterial({ map: glowT, color: 0xffd890, blending: T.AdditiveBlending, depthWrite: false, transparent: true, opacity: .7 })); gl.scale.setScalar(16); gl.position.y = 22; S.add(gl); lamps.push(gl);
      const gl2 = new T.Sprite(new T.SpriteMaterial({ map: glowT, color: 0x8fd8ff, blending: T.AdditiveBlending, depthWrite: false, transparent: true, opacity: .35 })); gl2.scale.set(9, 34, 1); gl2.position.y = 12; S.add(gl2);
      S.rotation.y = .5; scene.add(S); col(0, 0, 2.4, 0, 30);
    }
  }

  /* ---- 9 座石峰 (玩法掩体: 碰撞与旧版一致; 外观 = 噪声峭壁 + 地层贴图, 顶面小亭/虬松/碑, 山腰栈道, 侧生小峰) ---- */
  const paveT = paveTexture(), paveM = new T.MeshStandardMaterial({ map: paveT, roughness: .9 });
  const pkRock = [], pkWood = [], pkRoof = [], pkLamp = [], peakGroup = new T.Group();
  const pkTint = (t, ny) => new T.Color().setRGB(lerp(.36, .72, t), lerp(.52, .92, t), lerp(.56, .8, t)).lerp(new T.Color(.4, .62, .3), ny > .62 && t > .2 ? (ny - .62) * 1.3 : 0);
  const pavs = [L.pavilionParts({ w: 2.0, tiers: 2, seed: 11 }), L.pavilionParts({ w: 1.8, tiers: 3, seed: 12 })];
  const pkPines = [L.pine(21, { h: 5.5, detail: 1, lean: .6 }), L.pine(22, { h: 6, detail: 1, tiers: 6, lean: -.5 }), L.pine(23, { h: 4.5, detail: 1, lean: .9 })];
  PEAKS.forEach((p, i) => {
    const H = p.top + 24, rTop = p.rt * 1.04, rBot = p.rb;
    const geo = L.crag({ h: H, rb: rBot, rt: rTop, seg: 20, rings: 22, seed: i * 5 + 3, amp: .1, steps: .08, uvScale: 14, prof: 1, cap: 'flat', ledges: 10, tint: pkTint });
    pkRock.push(L.place(geo, p.x, -24, p.z, 0));
    // 侧生小峰(非碰撞, 在石峰外侧)
    for (let k = 0; k < 3; k++) { const aa = rnd() * TAU, d = rBot * rr(1.0, 1.35), hh = H * rr(.35, .8), g2 = L.crag({ h: hh, rb: rBot * rr(.3, .5), rt: .8, seg: 10, rings: 12, seed: i * 9 + k, amp: .3, steps: .12, tint: pkTint, uvScale: 10 }); pkRock.push(L.place(g2, p.x + Math.cos(aa) * d, -26, p.z + Math.sin(aa) * d, rnd() * 6)); }
    const disc = new T.Mesh(new T.CircleGeometry(p.rt, 40).rotateX(-Math.PI / 2), paveM); disc.position.set(p.x, p.top + .03, p.z); disc.receiveShadow = true; scene.add(disc);
    pkWood.push(L.place(L.paint(new T.CylinderGeometry(p.rt + .55, p.rt * .98, .9, 28), 0x9db0aa), p.x, p.top - .45, p.z));
    // 顶面点缀
    const topG = new T.Group(); topG.position.set(p.x, p.top, p.z);
    const kind = i % 3;
    if (kind === 0) {   // 多重檐亭
      const pv = pavs[(i / 3 | 0) % 2], sc = 1.05; pkWood.push(L.place(pv.wood, p.x, p.top, p.z, .4, sc)); pkRoof.push(L.place(pv.roof, p.x, p.top, p.z, .4, sc));
      pv.lanterns.forEach(l => { const v = new T.Vector3(l[0] * sc, l[1] * sc, l[2] * sc).applyAxisAngle(new T.Vector3(0, 1, 0), .4); pkLamp.push(p.x + v.x, p.top + v.y, p.z + v.z); });
      col(p.x - 2, p.z - 2, .4, p.top, p.top + 3.2); col(p.x + 2, p.z - 2, .4, p.top, p.top + 3.2); col(p.x - 2, p.z + 2, .4, p.top, p.top + 3.2); col(p.x + 2, p.z + 2, .4, p.top, p.top + 3.2);
    } else if (kind === 1) {   // 孤松(虬松, 向崖外斜出)
      pkWood.push(L.place(pkPines[i % 3], p.x + 2, p.top - .1, p.z + 1, rnd() * 6, 1.6));
      col(p.x + 2, p.z + 1, .5, p.top, p.top + 5);
    } else {   // 双石碑
      [-1, 1].forEach(s => { add(topG, new T.BoxGeometry(1.2, 4.6, .6), stone, s * 2.2, 2.3, 0).rotation.z = s * .05; add(topG, new T.BoxGeometry(1.8, .4, 1.1), darkStone, s * 2.2, .2, 0, false); col(p.x + s * 2.2, p.z, .8, p.top, p.top + 4.6); });
      const rn = add(topG, new T.TorusGeometry(p.rt * .6, .06, 6, 40), new T.MeshBasicMaterial({ color: 0xffd890 }), 0, .08, 0, false); rn.rotation.x = Math.PI / 2;
    }
    // 崖边垂松 + 山腰之字栈道
    for (let k = 0; k < 2; k++) { const aa = i * 1.3 + k * 3.1 + 1, rd = p.rt - 1.2; if (kind === 1 && k === 0) continue; pkWood.push(L.place(pkPines[(i + k + 1) % 3], p.x + Math.cos(aa) * rd, p.top - .2, p.z + Math.sin(aa) * rd, -aa, rr(1.1, 1.5))); }
    pkWood.push(L.switchbacks(geo, p.x, -24, p.z, .55, .97, 4, i * 1.7, 1.5));
    for (let k = 0; k < 10; k++) { const a = k / 10 * TAU; add(topG, new T.BoxGeometry(.9, .5, .5), k % 2 ? stone : darkStone, Math.cos(a) * (p.rt - .35), .25, Math.sin(a) * (p.rt - .35), false).rotation.y = -a + Math.PI / 2; }
    scene.add(topG);
    // 碰撞: 云底到平台下方, 平台之上不挡 (与旧版一致)
    const segs = [[-24, p.top * .35], [p.top * .35, p.top * .7], [p.top * .7, p.top - .05]];
    segs.forEach(([y0, y1]) => { const ym = (y0 + y1) / 2, tt = (ym - (p.top - H)) / H, r = (rBot + (rTop - rBot) * tt) * .96 + .2; col(p.x, p.z, r, y0, y1); });
  });
  { // 峰体/木石/屋顶各合并为一次绘制
    const m1 = L.mesh(L.merge(pkRock), L.rockMat('jade'), { cast: true, recv: true }); scene.add(m1);
    const m2 = L.mesh(L.merge(pkWood), L.woodMat(), { cast: true }); scene.add(m2);
    const m3 = L.mesh(L.merge(pkRoof), L.roofMat('slate'), { cast: true }); scene.add(m3);
    const lg = new T.BufferGeometry(); lg.setAttribute('position', new T.BufferAttribute(new Float32Array(pkLamp), 3));
    const lp = new T.Points(lg, new T.PointsMaterial({ map: glowT, color: 0xffb870, size: 3.6, transparent: true, opacity: .9, blending: T.AdditiveBlending, depthWrite: false, fog: false })); lp.frustumCulled = false; lp.userData.noOutline = true; scene.add(lp);
  }

  /* ---- 悬浮残岩 18 块 ---- */
  {
    const placed = [];
    for (let i = 0; i < 18; i++) {
      let a = i * 2.39996 + .4, rd = 24 + (i * 7.3) % 46, y = -1 + (i * 5.7) % 21, sz = 2.6 + (i * 1.3) % 3.4, x = 0, z = 0;
      for (let k = 0; k < 30; k++) {
        x = Math.cos(a) * rd; z = Math.sin(a) * rd;
        const bad = PEAKS.some(p => Math.hypot(x - p.x, z - p.z) < p.rb * .9 + sz * 1.3 + 3) || placed.some(q => Math.hypot(x - q[0], z - q[1]) < sz * 2.4 + q[2] * 2 && Math.abs(y - q[3]) < 7);
        if (!bad) break; a += .27;
      }
      placed.push([x, z, sz, y]);
      const g = new T.Group();
      const t = new T.Mesh(L.merge([L.boulder(sz * .95, 100 + i, { sx: 1.4, sy: .42, sz: 1.2, amp: .5, color: 0xb8cfc6 }), L.place(L.hangingCrag({ h: sz * 2.4, rb: sz * 1.05, rt: .3, seg: 10, rings: 8, seed: 200 + i, amp: .3, steps: .1, uvScale: 6, prof: 1.3, tint: (tt, ny) => new T.Color().setRGB(lerp(.7, .38, tt), lerp(.84, .54, tt), lerp(.8, .56, tt)) }), 0, -sz * .2, 0)]), L.rockMat('jade'));
      t.userData.noOutline = true; t.userData.keep = true; shadowOn(t); g.add(t);
      if (i % 3 === 0) { const c = add(g, new T.ConeGeometry(.35, 1.6, 5), new T.MeshBasicMaterial({ color: 0xffe0a0 }), sz * .3, sz * .42 + .7, 0, false); c.rotation.z = .2; }
      else if (i % 4 === 1) add(g, new T.BoxGeometry(.8, sz * .9, .8), stone, -sz * .35, sz * .42 + sz * .35, .2).rotation.z = -.1;
      g.rotation.y = i; g.position.set(x, y, z); g.userData.dyn = true; scene.add(g);
      rocks.push({ g, y, ph: i * .9, sp: .25 + (i % 5) * .05, amp: .5 + (i % 3) * .25 });
      col(x, z, sz * 1.25, y - sz * 1.9 - 1, y + sz * .5 + 1);
    }
  }

  /* ---- 流光雨(单次绘制) ---- */
  const rain = L.streaks(scene, { n: 260, R: 120, H: 170, y0: -25, op: .5 });
  /* ---- 流光 ---- */
  const N = 90, pg = new T.BufferGeometry(), pp = new Float32Array(N * 3), pv = [];
  for (let i = 0; i < N; i++) { const a = rnd() * TAU, r = rr(4, 60); pp.set([Math.cos(a) * r, rr(-4, 32), Math.sin(a) * r], i * 3); pv.push(rr(.4, 1.4)); }
  pg.setAttribute('position', new T.BufferAttribute(pp, 3));
  const motes = new T.Points(pg, new T.PointsMaterial({ map: glowT, color: 0x9fe8ff, size: .7, transparent: true, opacity: .75, blending: T.AdditiveBlending, depthWrite: false, fog: false }));
  motes.frustumCulled = false; scene.add(motes);

  batchStatic(scene);
  { // 出生点: 在石台上空, 选取 10 米内无碰撞体(水平距离-半径)的位置
    let best = null, bd = -1;
    for (let x = -16; x <= 16; x += 1) for (let z = -16; z <= 16; z += 1) {
      if (Math.hypot(x, z) > PR - 2) continue;
      let d = 1e9; for (const c of QY.colliders) { if (c.r > PR - 1) continue; d = Math.min(d, Math.hypot(x - c.x, z - c.z) - c.r); }
      if (d > bd) { bd = d; best = [x, z]; }
    }
    INFO.cloud.spawn = best; INFO.cloud.spawnClear = bd;
  }
  return {
    banners, lamps, clouds,
    update(dt, t) {
      sea.uniforms.uT.value = t; rain.uniforms.uT.value = t; rain.uniforms.uCx.value.set(QY.game && QY.game.P ? QY.game.P.pos.x : 0, QY.game && QY.game.P ? QY.game.P.pos.z : 0);
      rocks.forEach(r => { r.g.position.y = r.y + Math.sin(t * r.sp + r.ph) * r.amp; r.g.rotation.y += dt * .02; });
      lamps.forEach((l, i) => { const b = l.userData.b || (l.userData.b = l.scale.x); l.scale.setScalar(b * (1 + Math.sin(t * 1.7 + i) * .06)); });
      for (let i = 0; i < N; i++) { pp[i * 3 + 1] += pv[i] * dt; if (pp[i * 3 + 1] > 32) pp[i * 3 + 1] = -4; pp[i * 3] += Math.sin(t * .5 + i) * dt * .4; }
      pg.attributes.position.needsUpdate = true;
    },
  };
}

const TW = { glowTexture, puffTexture, skyDome, rockCone, batchStatic, mergeGeos, plaqueTexture, L };
QY.buildWorld = function (parent, kind) {
  kind = kind === 'cloud' || TOWNS[kind] ? kind : 'plaza';
  QY.colliders.length = 0; seed = 20260; stairY0 = null;
  cur = INFO[kind]; QY.sceneInfo = cur;
  if (QY.terrainH !== dispH) QY.terrainH = dispH;
  if (QY.walkable !== dispW) QY.walkable = dispW;
  const out = TOWNS[kind] ? TOWNS[kind].build(parent, TW) : kind === 'cloud' ? buildCloud(parent) : buildPlaza(parent);
  if (cur.town && QY.grade) QY.grade.finish(parent, kind, cur);     // 调色/地面细节/装饰/遮挡注册 (src/grade.js)
  return out;
};
/* 调试: QY.gotoScene(kind) = __g.loadScene(kind) + 把玩家放到出生点(城内场景可直接预览); 返回 sceneInfo */
QY.gotoScene = function (kind) {
  const g = window.__g; if (!g) return null; g.loadScene(kind);
  const si = QY.sceneInfo, P = g.P; P.pos.set(si.spawn[0], QY.terrainH(si.spawn[0], si.spawn[1]), si.spawn[1]); P.vel.set(0, 0, 0); P.yaw = si.spawnYaw != null ? si.spawnYaw : Math.PI; g.cam.yaw = 0; g.cam.snap = true;
  if (si.town) { P.fly = false; P.onGround = true; } return si;
};
})();
