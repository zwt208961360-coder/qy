/* scenery_lib.js — 程序化场景部件库 (全部输出「合并后的索引几何」, 一个材质一次绘制)
 *   噪声 / 岩石贴图(地层+裂纹+苔) / 瓦片贴图 / 峭壁尖峰 crag / 巨石 boulder / 亭台 pavilion(多重檐+起翘+斗拱+立柱+灯笼)
 *   虬松 pine / 栈道 stepsAlong / 吊桥 bridge / 铁链 chain / 云团层(单次绘制 billboard) / 月亮 / 星 / 流光雨(单次绘制)
 * 约定: 几何属性 position, normal, uv, color(顶点色, 与贴图相乘)。 材质由 xxxMat() 提供(MeshStandardMaterial + vertexColors),
 * 因此 style.js 的卡通化(patchMat)仍然生效; 背景网格请设 userData.noOutline = true 以免外壳描边。 */
const T = THREE, TAU = Math.PI * 2;
const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
const lerp = (a, b, t) => a + (b - a) * t;
const smooth = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); };
export const mkRng = seed => { let s = (seed | 0) || 1; const r = () => { s = (s * 16807) % 2147483647; return (s - 1) / 2147483646; }; r.rr = (a, b) => a + r() * (b - a); return r; };

/* ---------------- 噪声 ---------------- */
function h3(x, y, z) { const n = Math.sin(x * 127.1 + y * 311.7 + z * 74.7) * 43758.5453; return n - Math.floor(n); }
export function noise3(x, y, z) {
  const ix = Math.floor(x), iy = Math.floor(y), iz = Math.floor(z), fx = x - ix, fy = y - iy, fz = z - iz;
  const ux = fx * fx * (3 - 2 * fx), uy = fy * fy * (3 - 2 * fy), uz = fz * fz * (3 - 2 * fz);
  const a = lerp(lerp(h3(ix, iy, iz), h3(ix + 1, iy, iz), ux), lerp(h3(ix, iy + 1, iz), h3(ix + 1, iy + 1, iz), ux), uy);
  const b = lerp(lerp(h3(ix, iy, iz + 1), h3(ix + 1, iy, iz + 1), ux), lerp(h3(ix, iy + 1, iz + 1), h3(ix + 1, iy + 1, iz + 1), ux), uy);
  return lerp(a, b, uz);
}
export function fbm(x, y, z, o = 4) { let s = 0, a = .5, f = 1; for (let i = 0; i < o; i++) { s += a * noise3(x * f, y * f, z * f); f *= 2.03; a *= .5; } return s / (1 - Math.pow(.5, o)) * .5 + 0; }   // ≈ 0..1

/* ---------------- 几何工具 ---------------- */
const ensureIdx = g => { if (!g.index) { const n = g.attributes.position.count, a = new Uint32Array(n); for (let i = 0; i < n; i++) a[i] = i; g.setIndex(new T.BufferAttribute(a, 1)); } return g; };
export function paint(g, hex) {   // 单色顶点色
  const c = hex.isColor ? hex : new T.Color(hex), n = g.attributes.position.count, a = new Float32Array(n * 3);
  for (let i = 0; i < n; i++) { a[i * 3] = c.r; a[i * 3 + 1] = c.g; a[i * 3 + 2] = c.b; }
  g.setAttribute('color', new T.BufferAttribute(a, 3)); return g;
}
export function merge(list) {
  list = list.filter(Boolean); if (!list.length) return new T.BufferGeometry();
  let nv = 0, ni = 0; list.forEach(g => { ensureIdx(g); nv += g.attributes.position.count; ni += g.index.count; });
  const P = new Float32Array(nv * 3), N = new Float32Array(nv * 3), U = new Float32Array(nv * 2), C = new Float32Array(nv * 3).fill(1), I = new Uint32Array(ni);
  let vo = 0, io = 0;
  for (const g of list) {
    const a = g.attributes, n = a.position.count;
    P.set(a.position.array, vo * 3); if (a.normal) N.set(a.normal.array, vo * 3); if (a.uv) U.set(a.uv.array, vo * 2); if (a.color) C.set(a.color.array, vo * 3);
    for (let i = 0; i < g.index.count; i++) I[io + i] = g.index.array[i] + vo;
    vo += n; io += g.index.count;
  }
  const o = new T.BufferGeometry(); o.setAttribute('position', new T.BufferAttribute(P, 3)); o.setAttribute('normal', new T.BufferAttribute(N, 3));
  o.setAttribute('uv', new T.BufferAttribute(U, 2)); o.setAttribute('color', new T.BufferAttribute(C, 3)); o.setIndex(new T.BufferAttribute(I, 1)); return o;
}
const _m = new T.Matrix4(), _q = new T.Quaternion(), _e = new T.Euler(), _p = new T.Vector3(), _s = new T.Vector3();
export function place(g, x, y, z, ry = 0, sx = 1, sy = sx, sz = sx, rx = 0, rz = 0) {   // 克隆并变换
  const o = g.clone(); _e.set(rx, ry, rz, 'YXZ'); _q.setFromEuler(_e); _m.compose(_p.set(x, y, z), _q, _s.set(sx, sy, sz)); o.applyMatrix4(_m); return o;
}
function boxG(sx, sy, sz, x, y, z, hex, ry = 0, rx = 0, rz = 0) { const g = new T.BoxGeometry(sx, sy, sz); paint(g, hex); return place(g, x, y, z, ry, 1, 1, 1, rx, rz); }
function cylG(rt, rb, h, seg, x, y, z, hex) { const g = new T.CylinderGeometry(rt, rb, h, seg, 1); paint(g, hex); return place(g, x, y, z); }
function sphG(r, x, y, z, hex, sy = 1, ws = 8, hs = 6) { const g = new T.SphereGeometry(r, ws, hs); paint(g, hex); return place(g, x, y, z, 0, 1, sy, 1); }
const col = (hex, k = 1) => { const c = new T.Color(hex); c.r *= k; c.g *= k; c.b *= k; return c; };

/* ---------------- 贴图 ---------------- */
let _rockTex = {}, _tileTex = {};
/* 岩石: 横向地层(带噪声扭曲) + 竖向沟槽 + 裂纹 + 苔斑。 u 方向无缝(圆环采样), v 方向镜像无缝 */
export function rockTexture(kind = 'jade', size = 256) {
  const key = kind + size; if (_rockTex[key]) return _rockTex[key];
  const cv = document.createElement('canvas'); cv.width = size; cv.height = size; const g = cv.getContext('2d'), img = g.createImageData(size, size), D = img.data;
  const P = kind === 'jade' ? { dk: [58, 98, 104], md: [112, 160, 156], lt: [184, 218, 204], wm: [188, 190, 168], moss: [92, 134, 84] }
    : kind === 'warm' ? { dk: [70, 62, 62], md: [132, 118, 108], lt: [190, 176, 156], wm: [200, 180, 150], moss: [86, 112, 66] }
      : { dk: [60, 70, 78], md: [118, 130, 140], lt: [178, 188, 190], wm: [190, 186, 172], moss: [80, 112, 76] };
  const R = size / TAU * .9;
  for (let y = 0; y < size; y++) {
    const yy = y < size / 2 ? y : size - 1 - y;
    for (let x = 0; x < size; x++) {
      const a = x / size * TAU, cx = Math.cos(a) * 2.2, cz = Math.sin(a) * 2.2, v = yy / size * 6;
      const warp = fbm(cx, v * .6, cz, 3) * 2.2;
      const strata = (Math.sin(v * 3.1 + warp * 7.0) * .5 + .5) * .5 + fbm(cx * .7, v * 2.6, cz * .7, 3) * .9, strata2 = fbm(cx * 1.5, v * 9, cz * 1.5, 3);
      const groove = fbm(cx * 3.1, v * .35, cz * 3.1, 3);                         // 竖向沟槽: x 高频、y 低频
      const grain = fbm(cx * 9, v * 9, cz * 9, 3);
      const crackN = Math.abs(fbm(cx * 2.4 + 5, v * 1.4, cz * 2.4, 4) - .5);
      const crack = 1 - smooth(.0, .028, crackN);
      const mossN = fbm(cx * 1.8 + 11, v * 1.1, cz * 1.8, 4);
      let t = clamp(.2 + strata * .22 + strata2 * .05 + groove * .5 + (grain - .5) * .2, 0, 1);
      let r = lerp(P.dk[0], P.md[0], smooth(0, .55, t)), gg = lerp(P.dk[1], P.md[1], smooth(0, .55, t)), b = lerp(P.dk[2], P.md[2], smooth(0, .55, t));
      const l = smooth(.55, 1, t); r = lerp(r, P.lt[0], l); gg = lerp(gg, P.lt[1], l); b = lerp(b, P.lt[2], l);
      const wmx = smooth(.72, .92, strata2 * .6 + grain * .5) * .4; r = lerp(r, P.wm[0], wmx); gg = lerp(gg, P.wm[1], wmx); b = lerp(b, P.wm[2], wmx);
      const mo = smooth(.56, .72, mossN) * (.35 + .65 * (1 - strata)); r = lerp(r, P.moss[0], mo * .8); gg = lerp(gg, P.moss[1], mo * .8); b = lerp(b, P.moss[2], mo * .8);
      const k = 1 - crack * .42; const i = (y * size + x) * 4; D[i] = r * k; D[i + 1] = gg * k; D[i + 2] = b * k; D[i + 3] = 255;
    }
  }
  g.putImageData(img, 0, 0);
  const t = new T.CanvasTexture(cv); t.encoding = T.sRGBEncoding; t.wrapS = t.wrapT = T.RepeatWrapping; t.anisotropy = 4; return (_rockTex[key] = t);
}
/* 琉璃瓦: 竖向瓦垄 + 横向瓦当渐变 + 噪点; 深灰青 / 金黄 / 朱红 */
export function tileTexture(kind = 'slate') {
  if (_tileTex[kind]) return _tileTex[kind];
  const S = 128, cv = document.createElement('canvas'); cv.width = cv.height = S; const g = cv.getContext('2d');
  const B = kind === 'gold' ? ['#d9ad46', '#9a6a22', '#f2d680'] : kind === 'red' ? ['#a4382e', '#5e1812', '#d86a54'] : ['#566a76', '#222f38', '#8ea4ae'];
  g.fillStyle = B[1]; g.fillRect(0, 0, S, S);
  const cw = 16, rh = 16;
  for (let r = 0; r < S / rh; r++) for (let c = 0; c < S / cw; c++) {
    const x = c * cw, y = r * rh, gr = g.createLinearGradient(x, y, x, y + rh);
    gr.addColorStop(0, B[1]); gr.addColorStop(.45, B[0]); gr.addColorStop(1, B[2]);
    g.fillStyle = gr; g.fillRect(x + 1, y, cw - 2, rh);
    g.fillStyle = 'rgba(0,0,0,.35)'; g.fillRect(x + cw - 3, y, 2, rh);       // 瓦垄间缝
    g.fillStyle = 'rgba(255,255,255,.12)'; g.fillRect(x + 2, y + 1, 3, rh - 2);
  }
  for (let i = 0; i < 500; i++) { g.fillStyle = `rgba(${Math.random() < .5 ? '0,0,0' : '255,255,255'},${Math.random() * .08})`; g.fillRect(Math.random() * S, Math.random() * S, 2, 2); }
  const t = new T.CanvasTexture(cv); t.encoding = T.sRGBEncoding; t.wrapS = t.wrapT = T.RepeatWrapping; t.anisotropy = 4; return (_tileTex[kind] = t);
}
export const rockMat = (kind = 'jade', o = {}) => new T.MeshStandardMaterial(Object.assign({ map: rockTexture(kind), vertexColors: true, roughness: 1, metalness: 0 }, o));
export const roofMat = (kind = 'slate', o = {}) => new T.MeshStandardMaterial(Object.assign({ map: tileTexture(kind), vertexColors: true, roughness: .6, metalness: .1, side: T.DoubleSide }, o));
export const woodMat = (o = {}) => new T.MeshStandardMaterial(Object.assign({ vertexColors: true, roughness: .85, metalness: 0 }, o));

/* ---------------- 峭壁尖峰 ---------------- */
/* opt: h 高, rb 底半径, rt 顶半径, seg/rings, seed, amp 起伏, lean 顶部偏移, steps 地层台阶强度, uvScale, cap('peak'尖顶|'flat'|'none'),
 *      tint(t, ny, y) → Color 顶点色(默认青玉渐变+上表面苔绿), prof 轮廓指数 */
export function crag(o) {
  const h = o.h || 60, rb = o.rb || 8, rt = o.rt != null ? o.rt : 2, seg = o.seg || 14, rings = o.rings || 16, seed = o.seed || 1, amp = o.amp != null ? o.amp : .26, steps = o.steps != null ? o.steps : .1;
  const lean = o.lean || 0, prof = o.prof || 1.5, us = o.uvScale || 12, cap = o.cap || 'peak', L = o.ledges || Math.max(4, Math.round(h / 9));
  const rng = mkRng(seed * 977), ox = rng() * 50, oz = rng() * 50, bend = rng.rr(-.5, .5), ph = rng() * 10;
  const nv = (rings + 1) * (seg + 1) + (cap === 'peak' ? 1 : 0), P = new Float32Array(nv * 3), U = new Float32Array(nv * 2), C = new Float32Array(nv * 3), idx = [];
  const K = Math.max(1, Math.round(TAU * Math.max(rb, rt) / us)), center = t => [Math.sin(t * 2.4 + ph) * rb * .22 * bend * 2 + lean * t * t, 0];
  const tint = o.tint || ((t, ny) => { const c = new T.Color().setRGB(.55, .78, .74).multiplyScalar(.55 + t * .6); if (ny > .55 && t > .15) c.lerp(new T.Color(.5, .68, .38), (ny - .55) * 1.6 * .5); return c; });
  const rad = [];
  for (let j = 0; j <= rings; j++) {
    const t = j / rings, y = t * h, base = rt + (rb - rt) * Math.pow(1 - t, prof), ct = center(t);
    const led = 1 + steps * ((((t * L + noise3(seed, t * 3, 0) * 3) % 1) - .5) * 2) * (1 - t * .4);
    for (let i = 0; i <= seg; i++) {
      const a = i / seg * TAU, ca = Math.cos(a), sa = Math.sin(a);
      const n1 = fbm(ca * 1.6 + ox, y * .05, sa * 1.6 + oz, 4), n2 = fbm(ca * 5 + ox, y * .02, sa * 5 + oz, 2);   // 竖向起伏
      const k = 1 + amp * (n1 * 2 - 1) * 1.5 + amp * .6 * (n2 * 2 - 1);
      const r = Math.max(.15, base * led * k), v = j * (seg + 1) + i;
      P[v * 3] = ca * r + ct[0]; P[v * 3 + 1] = y; P[v * 3 + 2] = sa * r;
      U[v * 2] = i / seg * K; U[v * 2 + 1] = y / us;
      const c = tint(t, 0, y); C[v * 3] = c.r; C[v * 3 + 1] = c.g; C[v * 3 + 2] = c.b;
    }
    rad.push(base);
  }
  for (let j = 0; j < rings; j++) for (let i = 0; i < seg; i++) { const a = j * (seg + 1) + i, b = a + seg + 1; idx.push(a, a + 1, b, a + 1, b + 1, b); }
  if (cap === 'peak') {
    const v = nv - 1, ct = center(1), tip = rt * 1.6 + 1.2; P[v * 3] = ct[0]; P[v * 3 + 1] = h + tip; P[v * 3 + 2] = 0; U[v * 2] = K / 2; U[v * 2 + 1] = (h + tip) / us;
    const c = tint(1, 1, h); C[v * 3] = c.r; C[v * 3 + 1] = c.g; C[v * 3 + 2] = c.b;
    const a0 = rings * (seg + 1); for (let i = 0; i < seg; i++) idx.push(a0 + i, v, a0 + i + 1);
  }
  const g = new T.BufferGeometry(); g.setAttribute('position', new T.BufferAttribute(P, 3)); g.setAttribute('uv', new T.BufferAttribute(U, 2)); g.setAttribute('color', new T.BufferAttribute(C, 3)); g.setIndex(idx);
  g.computeVertexNormals();
  const nn = g.attributes.normal, S = seg + 1;   // 接缝法线平均 + 按法线 y 补苔色
  for (let j = 0; j <= rings; j++) { const a = j * S, b = a + seg; const x = nn.getX(a) + nn.getX(b), y = nn.getY(a) + nn.getY(b), z = nn.getZ(a) + nn.getZ(b), l = Math.hypot(x, y, z) || 1; nn.setXYZ(a, x / l, y / l, z / l); nn.setXYZ(b, x / l, y / l, z / l); }
  for (let v = 0; v < nv; v++) { const ny = nn.getY(v), t = P[v * 3 + 1] / h; const c = tint(t, ny, P[v * 3 + 1]); C[v * 3] = c.r; C[v * 3 + 1] = c.g; C[v * 3 + 2] = c.b; }
  g.userData.radiusAt = t => rt + (rb - rt) * Math.pow(1 - clamp(t, 0, 1), prof); g.userData.center = center; g.userData.h = h;
  return g;
}
/* 倒悬(下垂)岩体: crag 翻转 */
export function hangingCrag(o) { const g = crag(Object.assign({ cap: 'peak' }, o)); g.scale(1, -1, 1); const idx = g.index.array; for (let i = 0; i < idx.length; i += 3) { const t = idx[i + 1]; idx[i + 1] = idx[i + 2]; idx[i + 2] = t; } g.computeVertexNormals(); return g; }

/* 巨石: 二级二十面体 + 位移 + 三向投影 uv + 苔顶 */
export function boulder(r, seed = 1, o = {}) {
  const g = new T.IcosahedronGeometry(r, o.detail != null ? o.detail : 2), p = g.attributes.position, n = p.count, rng = mkRng(seed * 31), ox = rng() * 40;
  const sx = o.sx || 1.2, sy = o.sy || .8, sz = o.sz || 1;
  for (let i = 0; i < n; i++) {
    const x = p.getX(i) / r, y = p.getY(i) / r, z = p.getZ(i) / r, d = 1 + (fbm(x * 1.8 + ox, y * 1.8, z * 1.8, 4) - .5) * (o.amp || .75) + (fbm(x * 6 + ox, y * 6, z * 6, 2) - .5) * .12;
    p.setXYZ(i, x * r * d * sx, y * r * d * sy, z * r * d * sz);
  }
  g.computeVertexNormals(); const ng = g.toNonIndexed(), pp = ng.attributes.position, cnt = pp.count, U = new Float32Array(cnt * 2), C = new Float32Array(cnt * 3);
  const base = new T.Color(o.color != null ? o.color : 0xb4c8c0), moss = new T.Color(o.moss != null ? o.moss : 0x5f8a48), tmp = new T.Color(), us = o.uvScale || 5, nm = ng.attributes.normal;
  const a = new T.Vector3(), b = new T.Vector3(), c = new T.Vector3(), fn = new T.Vector3();
  for (let i = 0; i < cnt; i += 3) {
    a.fromBufferAttribute(pp, i); b.fromBufferAttribute(pp, i + 1); c.fromBufferAttribute(pp, i + 2); fn.copy(b).sub(a).cross(c.clone().sub(a)).normalize();
    const ax = Math.abs(fn.x), ay = Math.abs(fn.y), az = Math.abs(fn.z);
    for (let k = 0; k < 3; k++) {
      const q = k === 0 ? a : k === 1 ? b : c, v = i + k;
      if (ay >= ax && ay >= az) { U[v * 2] = q.x / us; U[v * 2 + 1] = q.z / us; } else if (ax >= az) { U[v * 2] = q.z / us; U[v * 2 + 1] = q.y / us; } else { U[v * 2] = q.x / us; U[v * 2 + 1] = q.y / us; }
      const ny = nm.getY(v); tmp.copy(base).multiplyScalar(.7 + .4 * (q.y / (r * sy) * .5 + .5)); if (o.mossy !== false && ny > .5) tmp.lerp(moss, (ny - .5) * 1.4 * (o.mossy || 1) * .55);
      C[v * 3] = tmp.r; C[v * 3 + 1] = tmp.g; C[v * 3 + 2] = tmp.b;
    }
  }
  ng.setAttribute('uv', new T.BufferAttribute(U, 2)); ng.setAttribute('color', new T.BufferAttribute(C, 3)); return ensureIdx(ng);
}

/* ---------------- 亭台 ---------------- */
/* 曲面庑殿屋顶: 凹曲面坡 + 四角起翘 + 出檐外展; DoubleSide 材质; uv 按瓦垄 */
export function roofGeo(hx, hz, H, up, hex, N = 8) {
  const S = N + 1, P = new Float32Array(S * S * 3), U = new Float32Array(S * S * 2), idx = [];
  for (let j = 0; j <= N; j++) for (let i = 0; i <= N; i++) {
    const u = -1 + 2 * i / N, v = -1 + 2 * j / N, s = Math.max(Math.abs(u), Math.abs(v)), cr = Math.abs(u) * Math.abs(v), k = 1 + .16 * Math.pow(cr, 3), q = j * S + i;
    P[q * 3] = u * hx * k; P[q * 3 + 1] = H * Math.pow(1 - s, 1.75) + up * Math.pow(cr, 4); P[q * 3 + 2] = v * hz * k;
    const pe = Math.abs(u) >= Math.abs(v) ? v : u; U[q * 2] = pe * Math.max(hx, hz) * 1.2; U[q * 2 + 1] = (1 - s) * (H * 1.3 + 1.2) * .8;
  }
  for (let j = 0; j < N; j++) for (let i = 0; i < N; i++) { const a = j * S + i; idx.push(a, a + S, a + 1, a + 1, a + S, a + S + 1); }
  const g = new T.BufferGeometry(); g.setAttribute('position', new T.BufferAttribute(P, 3)); g.setAttribute('uv', new T.BufferAttribute(U, 2)); g.setIndex(idx); g.computeVertexNormals(); paint(g, hex || 0xffffff); return g;
}
/* 返回 {wood, roof, lanterns[], top}  局部坐标: y=0 为台面; w 半宽(柱中心到中心的一半) */
export function pavilionParts(o = {}) {
  const w = o.w || 2, tiers = o.tiers || 2, rng = mkRng((o.seed || 1) * 13), wood = [], roof = [], lanterns = [];
  const stone = o.stone || 0x9aa4a4, red = o.red || 0xb23a2c, dark = o.dark || 0x5a2a22, cream = o.cream || 0xe8dcc0, gold = 0xe0b050, tile = o.tile || 0xffffff;
  wood.push(boxG(2 * w + 1.8, .35, 2 * w + 1.8, 0, .175, 0, stone), boxG(2 * w + 1.1, .4, 2 * w + 1.1, 0, .55, 0, col(stone, 1.08)));   // 二层台基
  const lo = o.lo;
  if (!lo) for (let k = -2; k <= 2; k += 1) wood.push(boxG(.5, .5, .5, k * (w * .5 + .35), .85, w + .95, stone));                                      // 栏杆小柱
  let y = .75, hw = w;
  for (let ti = 0; ti < tiers; ti++) {
    const ph = ti === 0 ? 1.7 + w * .18 : 1.15 + hw * .12;
    // 墙(中心暗室, 奶白) + 立柱(朱红) + 额枋 + 斗拱
    wood.push(boxG(hw * 1.5, ph * .92, hw * 1.5, 0, y + ph * .46, 0, ti === 0 ? cream : col(cream, .96)));
    wood.push(boxG(hw * .5, ph * .6, hw * 1.52, 0, y + ph * .4, 0, 0x3a2a26));                                                                  // 门窗暗影
    [[-1, -1], [1, -1], [-1, 1], [1, 1]].forEach(([sx, sz]) => wood.push(cylG(.11 + hw * .012, .13 + hw * .012, ph, lo ? 5 : 8, sx * hw * .86, y + ph / 2, sz * hw * .86, red)));
    const by = y + ph;
    [[0, hw * .86, 1], [0, -hw * .86, 1], [hw * .86, 0, 0], [-hw * .86, 0, 0]].forEach(([x, z, alongX]) => wood.push(boxG(alongX ? hw * 1.84 : .26, .26, alongX ? .26 : hw * 1.84, x, by + .12, z, dark)));
    if (!lo) for (const sx of [-1, 0, 1]) for (const sz of [-1, 1]) {            // 斗拱: 三层渐宽方块 + 昂
      const bx = sx * hw * .86, bz = sz * hw * .86;
      wood.push(boxG(.34, .1, .34, bx, by + .3, bz, gold), boxG(.5, .1, .5, bx, by + .4, bz, 0xb88a44), boxG(.72, .1, .46, bx, by + .5, bz + sz * .12, gold));
    }
    if (!lo) for (const sz of [-1, 1]) for (const sx of [-1, 1]) wood.push(boxG(.46, .1, .72, sx * hw * .86, by + .5, sz * hw * .86, 0xb88a44));
    const eaveX = hw + (ti === 0 ? 1.15 : .95), H = ti === 0 ? .9 + w * .28 : .75 + hw * .3;
    roof.push(place(roofGeo(eaveX, eaveX, H, .55 + hw * .1, tile, 8), 0, by + .55, 0));
    wood.push(boxG(eaveX * 1.74, .1, eaveX * 1.74, 0, by + .5, 0, col(dark, .9)));                                                                 // 檐下遮板
    [[-1, -1], [1, -1], [-1, 1], [1, 1]].forEach(([sx, sz]) => { const lx = sx * eaveX * .9, lz = sz * eaveX * .9; lanterns.push([lx, by - .2, lz]); if (!lo) wood.push(sphG(.12, lx, by - .22, lz, 0xe05030, 1.25, 6, 5), cylG(.012, .012, .35, 3, lx, by + .1, lz, 0x302018)); });
    y = by + .55 + H * .96; hw *= .66;
    if (ti < tiers - 1) wood.push(boxG(hw * 1.1, .3, hw * 1.1, 0, y + .1, 0, col(dark, 1)));
  }
  wood.push(cylG(.05, .09, .9, 6, 0, y + .35, 0, gold), sphG(.17, 0, y + .88, 0, gold), cylG(.02, .02, .5, 4, 0, y + 1.1, 0, gold));
  return { wood: merge(wood), roof: merge(roof), lanterns, top: y + 1.3, radius: w + 1.4 };
}

/* 庑殿四条垂脊(沿凹曲面采样的贴面脊条) */
export function hipRidges(hx, hz, H, up, hex = 0xd9ad46, N = 8) {
  const out = [];
  for (const sx of [-1, 1]) for (const sz of [-1, 1]) {
    const pts = []; for (let k = 0; k <= N; k++) { const s = 1 - k / N, kk = 1 + .16 * Math.pow(s * s, 3); pts.push([sx * s * hx * kk, H * Math.pow(1 - s, 1.75) + up * Math.pow(s, 8) + .1, sz * s * hz * kk]); }
    out.push(ribbon(pts, .34, hex));
  }
  return merge(out);
}
/* 栏杆: 沿 (x0,y0,z0)->(x1,y1,z1) 每 gap 一根望柱(方柱+莲花头) + 通长扶手 + 寻杖下横板 */
export function balustrade(a, b, gap = 1.6, hex = 0xd9d6cc, post = 1.0) {
  const out = [], d = Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]), n = Math.max(1, Math.round(d / gap)), hz = Math.hypot(b[0] - a[0], b[2] - a[2]), hd = Math.atan2(b[0] - a[0], b[2] - a[2]), pit = -Math.atan2(b[1] - a[1], hz);
  for (let k = 0; k <= n; k++) { const t = k / n, x = lerp(a[0], b[0], t), y = lerp(a[1], b[1], t), z = lerp(a[2], b[2], t); out.push(boxG(.34, post, .34, x, y + post / 2, z, hex, hd), boxG(.44, .12, .44, x, y + post * .9, z, col(hex, .9), hd), sphG(.2, x, y + post + .12, z, col(hex, 1.05), 1.15, 6, 5)); }
  const mx = (a[0] + b[0]) / 2, my = (a[1] + b[1]) / 2, mz = (a[2] + b[2]) / 2;
  out.push(boxG(.2, .16, d, mx, my + post * .82, mz, hex, hd, pit), boxG(.12, post * .42, d, mx, my + post * .42, mz, col(hex, .94), hd, pit));
  return merge(out);
}
/* ---------------- 栈道 / 吊桥 / 铁链 ---------------- */
/* 沿折线铺台阶: pts=[[x,y,z],...], 每 .55m 一级 */
export function stepsAlong(pts, width = 1.1, hex = 0xb4b8ae, rail = true) {
  const out = [];
  for (let i = 0; i < pts.length - 1; i++) {
    const a = pts[i], b = pts[i + 1], d = Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]), n = Math.max(1, Math.ceil(d / .55)), hd = Math.atan2(b[0] - a[0], b[2] - a[2]);
    for (let k = 0; k < n; k++) {
      const t = (k + .5) / n, x = lerp(a[0], b[0], t), yy = lerp(a[1], b[1], t), z = lerp(a[2], b[2], t);
      out.push(boxG(width, .22, .6, x, yy, z, col(hex, .9 + (k % 2) * .12), hd));
      if (rail && k % 3 === 0) { const nx = Math.cos(hd) * (width * .5 + .06), nz = -Math.sin(hd) * (width * .5 + .06); out.push(boxG(.1, .5, .1, x + nx, yy + .3, z + nz, 0xa8402e), boxG(.1, .5, .1, x - nx, yy + .3, z - nz, 0xa8402e)); }
    }
  }
  return merge(out);
}
/* 在 crag 表面盘绕的之字形石阶 (peak 局部坐标: 底中心为原点; 返回合并几何, 已按 base 偏移) */
export function ribbon(pts, width = 1.1, hex = 0x8e9c98) {
  const out = [];
  for (let i = 0; i < pts.length - 1; i++) {
    const a = pts[i], b = pts[i + 1], hz = Math.hypot(b[0] - a[0], b[2] - a[2]), L = Math.hypot(hz, b[1] - a[1]), hd = Math.atan2(b[0] - a[0], b[2] - a[2]);
    out.push(boxG(width, .22, L + .1, (a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2, col(hex, .92 + (i % 2) * .14), hd, -Math.atan2(b[1] - a[1], hz), 0));
  }
  return merge(out);
}
export function switchbacks(crg, bx, by, bz, t0, t1, sweeps, a0, width = 1.2) {
  const r = crg.userData.radiusAt, c = crg.userData.center, h = crg.userData.h, pts = []; let dir = 1, a = a0;
  for (let s = 0; s <= sweeps; s++) {
    const tt = lerp(t0, t1, s / sweeps), tn = lerp(t0, t1, Math.min(1, (s + 1) / sweeps));
    for (let k = 0; k <= 5; k++) { const t = lerp(tt, tn, k / 5), ang = a + dir * k / 5 * 2.0, rr = r(t) * .96, cc = c(t); pts.push([bx + Math.cos(ang) * rr + cc[0], by + t * h, bz + Math.sin(ang) * rr]); }
    a += dir * 2.0; dir = -dir;
  }
  return ribbon(pts, width, 0x66787a);
}
export function bridge(a, b, width = 1.3, sag = .06) {
  const out = [], d = Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]), n = Math.max(2, Math.ceil(d / 1.0)), hd = Math.atan2(b[0] - a[0], b[2] - a[2]), nx = Math.cos(hd), nz = -Math.sin(hd);
  let prev = null;
  for (let k = 0; k <= n; k++) {
    const t = k / n, x = lerp(a[0], b[0], t), z = lerp(a[2], b[2], t), y = lerp(a[1], b[1], t) - d * sag * 4 * t * (1 - t), pt = [x, y, z];
    if (k < n) out.push(boxG(width, .1, .9, x, y, z, 0x7a5638, hd, 0, 0));
    if (k % 3 === 0) { out.push(boxG(.07, .8, .07, x + nx * width * .5, y + .4, z + nz * width * .5, 0x8a3a2a), boxG(.07, .8, .07, x - nx * width * .5, y + .4, z - nz * width * .5, 0x8a3a2a)); }
    if (prev) for (const s of [-1, 1]) { const lx = (pt[0] + prev[0]) / 2 + nx * width * .5 * s, ly = (pt[1] + prev[1]) / 2 + .78, lz = (pt[2] + prev[2]) / 2 + nz * width * .5 * s, L = Math.hypot(pt[0] - prev[0], pt[1] - prev[1], pt[2] - prev[2]); out.push(boxG(.05, .05, L, lx, ly, lz, 0x4a3a30, hd, -Math.atan2(pt[1] - prev[1], Math.hypot(pt[0] - prev[0], pt[2] - prev[2])), 0)); }
    prev = pt;
  }
  return merge(out);
}
export function chain(a, b, hex = 0x3a4048) {
  const out = [], d = Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]), n = Math.max(2, Math.floor(d / .32));
  for (let k = 0; k < n; k++) { const t = (k + .5) / n; out.push(boxG(k % 2 ? .06 : .1, .3, k % 2 ? .1 : .06, lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t), hex)); }
  return merge(out);
}

/* ---------------- 虬松 ---------------- */
function tubeG(pts, r0, r1, seg, hex) {
  const n = pts.length, P = new Float32Array(n * (seg + 1) * 3), idx = [], v = new T.Vector3(), tg = new T.Vector3(), nA = new T.Vector3(), nB = new T.Vector3(), up = new T.Vector3(0, 1, 0);
  for (let i = 0; i < n; i++) {
    const a = pts[Math.max(0, i - 1)], b = pts[Math.min(n - 1, i + 1)]; tg.set(b[0] - a[0], b[1] - a[1], b[2] - a[2]).normalize();
    nA.crossVectors(Math.abs(tg.y) > .95 ? new T.Vector3(1, 0, 0) : up, tg).normalize(); nB.crossVectors(tg, nA);
    const r = lerp(r0, r1, i / (n - 1)) * (1 + .12 * Math.sin(i * 2.3));
    for (let k = 0; k <= seg; k++) { const an = k / seg * TAU; v.set(pts[i][0], pts[i][1], pts[i][2]).addScaledVector(nA, Math.cos(an) * r).addScaledVector(nB, Math.sin(an) * r); P.set([v.x, v.y, v.z], (i * (seg + 1) + k) * 3); }
  }
  for (let i = 0; i < n - 1; i++) for (let k = 0; k < seg; k++) { const a = i * (seg + 1) + k, b = a + seg + 1; idx.push(a, b, a + 1, a + 1, b, b + 1); }
  const g = new T.BufferGeometry(); g.setAttribute('position', new T.BufferAttribute(P, 3)); g.setIndex(idx); g.computeVertexNormals();
  g.setAttribute('uv', new T.BufferAttribute(new Float32Array(n * (seg + 1) * 2), 2)); return paint(g, hex);
}
/* 虬松: 弯曲主干 + 多层枝 + 针叶团(压扁位移二十面体, 顶亮底暗). 约 5 层; lean 倾斜(崖边斜出) */
export function pine(seed = 1, o = {}) {
  const rng = mkRng(seed * 71), H = o.h || 5, lean = o.lean != null ? o.lean : rng.rr(-.5, .5), tiers = o.tiers || 5, parts = [], pad = o.pad != null ? o.pad : 1, det = o.detail != null ? o.detail : 1;
  const trunk = [], tc = 0x4a3426, leaf = o.leaf || [0x2f5a40, 0x3d7050, 0x244c38];
  for (let i = 0; i <= 8; i++) { const t = i / 8; trunk.push([lean * H * t * t + Math.sin(t * 5 + seed) * .22 * H * .1, t * H, Math.cos(t * 4 + seed) * .18 * H * .1]); }
  parts.push(tubeG(trunk, .17 * H / 5, .05, 6, tc));
  const at = t => { const f = t * 8, i = Math.min(7, Math.floor(f)), k = f - i; return [lerp(trunk[i][0], trunk[i + 1][0], k), lerp(trunk[i][1], trunk[i + 1][1], k), lerp(trunk[i][2], trunk[i + 1][2], k)]; };
  const padG = (r, x, y, z, sd, c) => {
    const g = new T.IcosahedronGeometry(r, det), p = g.attributes.position, n = p.count, cs = new Float32Array(n * 3), tmp = new T.Color();
    for (let i = 0; i < n; i++) { const vx = p.getX(i), vy = p.getY(i), vz = p.getZ(i), d = 1 + (noise3(vx * 2 + sd, vy * 2, vz * 2) - .5) * .7; p.setXYZ(i, vx * d * 1.35, vy * d * .5, vz * d * 1.35); tmp.setHex(c).multiplyScalar(.7 + .5 * smooth(-r * .4, r * .5, vy)); cs[i * 3] = tmp.r; cs[i * 3 + 1] = tmp.g; cs[i * 3 + 2] = tmp.b; }
    g.computeVertexNormals(); g.setAttribute('color', new T.BufferAttribute(cs, 3)); g.setAttribute('uv', new T.BufferAttribute(new Float32Array(n * 2), 2));
    return place(ensureIdx(g), x, y, z, rng() * 6);
  };
  for (let k = 0; k < tiers; k++) {
    const t = .34 + .62 * k / Math.max(1, tiers - 1), base = at(t), ang = rng() * TAU + k * 2.4, len = (1.9 - t * 1.0) * H * .3 * (.8 + rng() * .4) * pad;
    const end = [base[0] + Math.cos(ang) * len, base[1] + len * .22 + rng.rr(-.1, .15), base[2] + Math.sin(ang) * len];
    const mid = [(base[0] + end[0]) / 2, (base[1] + end[1]) / 2 - len * .1, (base[2] + end[2]) / 2];
    parts.push(tubeG([base, mid, end], .06 * H / 5 + .02, .025, 4, tc));
    parts.push(padG(len * .42 + .28, end[0], end[1] + .05, end[2], k * 3.1 + seed, leaf[k % 3]));
    if (k % 2 === 0) { const a2 = ang + 2.6; parts.push(padG(len * .3 + .2, base[0] + Math.cos(a2) * len * .55, base[1] + .1, base[2] + Math.sin(a2) * len * .55, k + seed * 2, leaf[(k + 1) % 3])); }
  }
  const tp = at(1); parts.push(padG(H * .17 * pad + .3, tp[0], tp[1] + .1, tp[2], seed, leaf[0]));
  return merge(parts);
}

/* ---------------- 云团层 / 月亮 / 星 / 流光雨 ---------------- */
let _puffTex = null;
export function puffTex() {
  if (_puffTex) return _puffTex;
  const S = 256, cv = document.createElement('canvas'); cv.width = S; cv.height = S; const g = cv.getContext('2d'), rng = mkRng(11);
  for (let i = 0; i < 26; i++) {
    const x = 40 + rng() * 176, y = 120 + (rng() - .5) * 60 * (1 - Math.abs(x - 128) / 128), r = 22 + rng() * 40 * (1 - Math.abs(x - 128) / 190), gr = g.createRadialGradient(x, y, 0, x, y, r);
    gr.addColorStop(0, 'rgba(255,255,255,.5)'); gr.addColorStop(.55, 'rgba(255,255,255,.22)'); gr.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = gr; g.fillRect(0, 0, S, S);
  }
  g.globalCompositeOperation = 'source-atop'; const vg = g.createLinearGradient(0, 40, 0, 200); vg.addColorStop(0, 'rgba(255,255,255,1)'); vg.addColorStop(1, 'rgba(120,140,170,1)'); g.fillStyle = vg; g.fillRect(0, 0, S, S);
  const fade = g.createRadialGradient(128, 128, 60, 128, 128, 128); g.globalCompositeOperation = 'destination-in'; fade.addColorStop(0, 'rgba(0,0,0,1)'); fade.addColorStop(1, 'rgba(0,0,0,0)'); g.fillStyle = fade; g.fillRect(0, 0, S, S);
  const t = new T.CanvasTexture(cv); t.encoding = T.sRGBEncoding; return (_puffTex = t);
}
/* items: {a:角度, r:半径, y, sx, sy, c:[r,g,b](0..1), op, sp:角速度} → 单次绘制的公告板云; returns {mesh, uniforms} */
export function puffLayer(items, order = -3) {
  const n = items.length, geo = new T.InstancedBufferGeometry(), q = new T.PlaneGeometry(1, 1);
  geo.setAttribute('position', q.attributes.position); geo.setAttribute('uv', q.attributes.uv); geo.setIndex(q.index);
  const A = new Float32Array(n * 3), B = new Float32Array(n * 2), C = new Float32Array(n * 4), S = new Float32Array(n);
  items.forEach((p, i) => { A.set([p.a, p.r, p.y], i * 3); B.set([p.sx, p.sy], i * 2); C.set([p.c[0], p.c[1], p.c[2], p.op], i * 4); S[i] = p.sp || 0; });
  geo.setAttribute('iPos', new T.InstancedBufferAttribute(A, 3)); geo.setAttribute('iSize', new T.InstancedBufferAttribute(B, 2)); geo.setAttribute('iCol', new T.InstancedBufferAttribute(C, 4)); geo.setAttribute('iSp', new T.InstancedBufferAttribute(S, 1));
  geo.instanceCount = n;
  const uniforms = { uT: { value: 0 }, map: { value: puffTex() } };
  const mat = new T.ShaderMaterial({
    uniforms, transparent: true, depthWrite: false,
    vertexShader: 'uniform float uT; attribute vec3 iPos; attribute vec2 iSize; attribute vec4 iCol; attribute float iSp; varying vec2 vUv; varying vec4 vCol;\n void main(){ float a=iPos.x+uT*iSp; vec3 c=vec3(cos(a)*iPos.y,iPos.z,sin(a)*iPos.y); vec4 mv=viewMatrix*vec4(c,1.); mv.xy+=position.xy*iSize; gl_Position=projectionMatrix*mv; vUv=uv; vCol=iCol; }',
    fragmentShader: 'uniform sampler2D map; varying vec2 vUv; varying vec4 vCol; void main(){ vec4 t=texture2D(map,vUv); gl_FragColor=vec4(vCol.rgb*t.rgb,t.a*vCol.a); }',
  });
  const mesh = new T.Mesh(geo, mat); mesh.frustumCulled = false; mesh.renderOrder = order; mesh.userData.noOutline = true; mesh.userData.noStyle = true; return { mesh, uniforms };
}
export function moonTexture() {
  const S = 256, cv = document.createElement('canvas'); cv.width = cv.height = S; const g = cv.getContext('2d'), rng = mkRng(5);
  const gr = g.createRadialGradient(S / 2, S / 2, 0, S / 2, S / 2, S / 2); gr.addColorStop(0, '#fbfdff'); gr.addColorStop(.9, '#dfe9f0'); gr.addColorStop(1, '#c6d4e0'); g.fillStyle = gr; g.beginPath(); g.arc(S / 2, S / 2, S / 2 - 6, 0, TAU); g.fill();
  g.save(); g.beginPath(); g.arc(S / 2, S / 2, S / 2 - 6, 0, TAU); g.clip();
  for (let i = 0; i < 16; i++) { const x = rng() * S, y = rng() * S, r = 10 + rng() * 34, c = g.createRadialGradient(x, y, 0, x, y, r); c.addColorStop(0, `rgba(120,140,160,${.18 + rng() * .2})`); c.addColorStop(1, 'rgba(120,140,160,0)'); g.fillStyle = c; g.fillRect(0, 0, S, S); }
  for (let i = 0; i < 26; i++) { const x = rng() * S, y = rng() * S, r = 3 + rng() * 9; g.strokeStyle = 'rgba(110,130,150,.35)'; g.lineWidth = 1.5; g.beginPath(); g.arc(x, y, r, 0, TAU); g.stroke(); }
  g.restore(); const t = new T.CanvasTexture(cv); t.encoding = T.sRGBEncoding; return t;
}
export function glowTex(inner, outer, size = 128) { const c = document.createElement('canvas'); c.width = c.height = size; const g = c.getContext('2d'), gr = g.createRadialGradient(size / 2, size / 2, 0, size / 2, size / 2, size / 2); gr.addColorStop(0, inner); gr.addColorStop(.35, inner.replace(/[\d.]+\)$/, '.35)')); gr.addColorStop(1, outer); g.fillStyle = gr; g.fillRect(0, 0, size, size); const t = new T.CanvasTexture(c); t.encoding = T.sRGBEncoding; return t; }
export function moon(scene, pos, size) {
  const mk = (map, s, op, add) => { const m = new T.Sprite(new T.SpriteMaterial({ map, transparent: true, depthWrite: false, fog: false, opacity: op, blending: add ? T.AdditiveBlending : T.NormalBlending })); m.scale.setScalar(s); m.position.set(...pos); m.renderOrder = -6; m.userData.noOutline = true; scene.add(m); return m; };
  mk(glowTex('rgba(150,200,255,.75)', 'rgba(120,170,255,0)'), size * 7, .55, true); mk(glowTex('rgba(200,230,255,.9)', 'rgba(160,200,255,0)'), size * 3, .7, true);
  const m = mk(moonTexture(), size, 1, false); m.renderOrder = -5; return m;
}
export function stars(scene, n, R, seed = 3) {
  const rng = mkRng(seed), P = new Float32Array(n * 3);
  for (let i = 0; i < n; i++) { const a = rng() * TAU, e = Math.asin(rng.rr(.05, 1)); P.set([Math.cos(a) * Math.cos(e) * R, Math.sin(e) * R, Math.sin(a) * Math.cos(e) * R], i * 3); }
  const g = new T.BufferGeometry(); g.setAttribute('position', new T.BufferAttribute(P, 3));
  const p = new T.Points(g, new T.PointsMaterial({ color: 0xdbeaff, size: 2.2, sizeAttenuation: false, transparent: true, opacity: .75, depthWrite: false, fog: false })); p.renderOrder = -7; p.frustumCulled = false; p.userData.noOutline = true; scene.add(p); return p;
}
/* 流光雨: 单次绘制; 每条: 世界 x,z, 相位, 速度, 长度, 宽度. 落区 [y0,y0+H] 循环. */
export function streaks(scene, o = {}) {
  const n = o.n || 240, R = o.R || 110, H = o.H || 150, y0 = o.y0 || -20, rng = mkRng(o.seed || 9), geo = new T.InstancedBufferGeometry(), q = new T.PlaneGeometry(1, 1); q.translate(0, .5, 0);
  geo.setAttribute('position', q.attributes.position); geo.setAttribute('uv', q.attributes.uv); geo.setIndex(q.index);
  const A = new Float32Array(n * 4), B = new Float32Array(n * 3);
  for (let i = 0; i < n; i++) { const a = rng() * TAU, r = Math.sqrt(rng()) * R; A.set([Math.cos(a) * r, Math.sin(a) * r, rng(), rng.rr(18, 40)], i * 4); B.set([rng.rr(3, 9), rng.rr(.04, .11), rng.rr(.4, 1)], i * 3); }
  geo.setAttribute('iA', new T.InstancedBufferAttribute(A, 4)); geo.setAttribute('iB', new T.InstancedBufferAttribute(B, 3)); geo.instanceCount = n;
  const uniforms = { uT: { value: 0 }, uH: { value: H }, uY: { value: y0 }, uOp: { value: o.op != null ? o.op : .5 }, uC: { value: new T.Color(o.color != null ? o.color : 0xb8f0ff) }, uCx: { value: new T.Vector2(0, 0) }, uR: { value: R } };
  const mat = new T.ShaderMaterial({
    uniforms, transparent: true, depthWrite: false, blending: T.AdditiveBlending, fog: false,
    vertexShader: 'uniform float uT,uH,uY,uR; uniform vec2 uCx; attribute vec4 iA; attribute vec3 iB; varying float vA;\n void main(){ float y=uH-mod(iA.z*uH+uT*iA.w,uH); vec2 xz=iA.xy; xz=mod(xz-uCx+uR,2.*uR)-uR+uCx; vec4 wp=vec4(xz.x+(y+position.y*iB.x)*.07,uY+y+position.y*iB.x,xz.y,1.); vec4 mv=viewMatrix*wp; mv.x+=position.x*iB.y; gl_Position=projectionMatrix*mv; float f=smoothstep(0.,12.,y)*smoothstep(0.,14.,uH-y); vA=(1.-position.y)*iB.z*f*(1.-smoothstep(uR*.7,uR,length(xz-uCx))); }',
    fragmentShader: 'uniform vec3 uC; uniform float uOp; varying float vA; void main(){ gl_FragColor=vec4(uC,vA*uOp); }',
  });
  const mesh = new T.Mesh(geo, mat); mesh.frustumCulled = false; mesh.renderOrder = 4; mesh.userData.noOutline = true; mesh.userData.noStyle = true; scene.add(mesh); return { mesh, uniforms };
}

/* ---------------- 便捷: 合并几何 → 网格 ---------------- */
export function mesh(geo, mat, o = {}) { const m = new T.Mesh(geo, mat); m.userData.keep = true; m.userData.noOutline = o.outline ? false : true; m.castShadow = !!o.cast; m.receiveShadow = !!o.recv; m.frustumCulled = o.cull !== false; if (o.parent) o.parent.add(m); return m; }
export { clamp, lerp, smooth, boxG, cylG, sphG };
