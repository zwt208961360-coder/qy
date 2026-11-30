/* 画风模块 QY.style —— 近似 2.5D 的赛璐珞/水墨混合风格
 *  1) 卡通光照: 不替换材质, 而是给 MeshStandardMaterial 就地打 onBeforeCompile 补丁, 把直射光 N·L 量化成 3 阶(保留颜色/顶点色/贴图/透明/Instanced/合并网格);
 *     共享一个 uniform 开关, 开/关风格不需要重编译, 也不会破坏游戏里按引用修改材质的代码(法宝/特效不经过 apply, 完全不动)。
 *  2) 反转壳描边: 角色(程序骨架/VRM)每个较大部件一个共享几何的外壳; 世界里每个合并批次一个外壳(有数量/面数上限)。
 *     着色器里沿平滑法线外扩, 宽度 ∝ 视距(近似恒定像素宽), 远处淡出, 带雾色。
 *  3) 远景: 三层山影(顶点 alpha 渐变, 随相机缓动视差) + 两层云带(缓慢漂移) + 地平雾带, 全部随雾色着色。
 *  4) CSS 暗角 + 纸纹(#qyVig/#qyGrain, 样式在 index.html)。 5) 光照微调(半球光略提、阴影偏冷)。
 * 接口: init(ctx) / apply(root,{kind:'char'|'world'}) / enable(bool) / setQuality(0|1|2) / update(dt)。?style=0 关闭。 F4 开关。
 * 场景可在 QY.sceneInfo.style 里提示: { backdrop:false 不要远景山云, mountain:0x色 山影基色 }; interior:true 或 kind==='hall' 也不画远景。 */
(function () {
'use strict';
const T = THREE, QY = window.QY = window.QY || {};
const ST = QY.style = { on: !/[?&]style=0/.test(location.search), q: 2, ctx: null, hulls: [], pending: [], stats: { hulls: 0, hullTris: 0 } };
const UON = { value: ST.on ? 1 : 0 };

/* ---------- 1) 卡通光照补丁 ---------- */
let TOON_CHUNK = null;
function toonChunk() {
  if (TOON_CHUNK !== null) return TOON_CHUNK;
  let c = T.ShaderChunk.lights_physical_pars_fragment;
  const a = 'float dotNL = saturate( dot( geometry.normal, directLight.direction ) );';
  const b = 'reflectedLight.directSpecular += irradiance * BRDF_GGX(';
  if (c.indexOf(a) < 0 || c.indexOf(b) < 0) return (TOON_CHUNK = '');
  c = c.replace(a, 'float dotNL = qyStep( saturate( dot( geometry.normal, directLight.direction ) ) );')
       .replace(b, 'reflectedLight.directSpecular += (1.0 - .75 * qyToon) * irradiance * BRDF_GGX(');
  return (TOON_CHUNK = 'uniform float qyToon;\nfloat qyStep( float x ) {\n' +
    '  float t = .34 * smoothstep( .05, .12, x ) + .33 * smoothstep( .40, .48, x ) + .33 * smoothstep( .76, .84, x );\n' +
    '  return mix( x, .02 + .98 * t, qyToon );\n}\n' + c);
}
const seen = new WeakSet();
/* 镜头遮挡淡出: 世界材质在「相机→玩家」连线 R 米范围内按屏幕噪点镂空(非朝上表面), 零 CPU 分配; 只在城内模式启用(ST.occ.on) */
const OCCU = { p: { value: new T.Vector3() }, o: { value: new T.Vector2(1.5, 0) } };
const OCC_FN = [
  'uniform vec3 qyOccP;', 'uniform vec2 qyOcc;',
  'float qyOccF( vec3 v ) {', '  float t = dot( v, qyOccP ) / dot( qyOccP, qyOccP );', '  if ( t <= .02 || t >= .93 ) return 0.;',
  '  float d = length( v - qyOccP * t );', '  return ( 1. - smoothstep( qyOcc.x * .5, qyOcc.x, d ) ) * .94 * qyOcc.y;', '}',
  'float qyOccN() { return fract( 52.9829189 * fract( dot( gl_FragCoord.xy, vec2( .06711056, .00583715 ) ) ) ); }', ''].join('\n');
function patchMat(m, occ) {
  if (!m || seen.has(m)) return; seen.add(m);
  if (!m.isMeshStandardMaterial || m.transparent || m.blending !== T.NormalBlending || (m.userData && m.userData.noToon)) return;
  const chunk = toonChunk(); if (!chunk) return;
  const prev = m.onBeforeCompile;
  m.onBeforeCompile = function (sh, r) {
    if (prev) prev.call(this, sh, r);
    sh.uniforms.qyToon = UON;
    sh.fragmentShader = sh.fragmentShader.replace('#include <lights_physical_pars_fragment>', chunk);
    if (occ) {
      sh.uniforms.qyOccP = OCCU.p; sh.uniforms.qyOcc = OCCU.o;
      sh.fragmentShader = sh.fragmentShader.replace('void main() {', OC_PARS() + 'void main() {').replace('#include <normal_fragment_begin>', '#include <normal_fragment_begin>\n  if ( qyOcc.y > .5 && dot( normal, normalize( mat3( viewMatrix ) * vec3( 0., 1., 0. ) ) ) < .72 && qyOccF( -vViewPosition ) > qyOccN() ) discard;');
    }
  };
  m.customProgramCacheKey = () => occ ? 'qyo1' : 'qyo0';
  m.needsUpdate = true;
}

/* ---------- 2) 描边 ---------- */
const INK = 0x0b1220;
function hullMat(px, min, far, occ) {
  return new T.ShaderMaterial({
    side: T.BackSide, fog: true, depthWrite: true,
    uniforms: T.UniformsUtils.merge([T.UniformsLib.fog, { uPx: { value: px }, uMin: { value: min }, uFar: { value: far }, uColor: { value: new T.Color(INK) } }, occ ? { qyOccP: OCCU.p, qyOcc: OCCU.o } : {}]),
    vertexShader: 'uniform float uPx,uMin,uFar;\nvarying vec3 vVP;\n#include <common>\n#include <fog_pars_vertex>\n#include <skinning_pars_vertex>\nvoid main(){\n#include <skinbase_vertex>\n#include <beginnormal_vertex>\n#include <skinnormal_vertex>\n#include <begin_vertex>\n#include <skinning_vertex>\n' +
      'vec4 mvPosition = modelViewMatrix * vec4(transformed,1.0);\nvVP = mvPosition.xyz;\nvec3 n = normalize(normalMatrix * objectNormal);\nfloat d = -mvPosition.z;\n' +
      'float w = max(uMin, uPx*d) * (1.0 - smoothstep(uFar*.7, uFar, d));\nmvPosition.xyz += n * w;\ngl_Position = projectionMatrix * mvPosition;\n#include <fog_vertex>\n}',
    fragmentShader: 'uniform vec3 uColor;\nvarying vec3 vVP;\n' + (occ ? OCC_FN : '') + '#include <common>\n#include <fog_pars_fragment>\nvoid main(){\n' + (occ ? 'if ( qyOcc.y > .5 && qyOccF( vVP ) > qyOccN() ) discard;\n' : '') + 'gl_FragColor = vec4(uColor,1.0);\n#include <encodings_fragment>\n#include <fog_fragment>\n}',
  });
}
const OC_PARS = () => OCC_FN;
let MAT_CHAR = null, MAT_WORLD = null;
const worldMat = () => MAT_WORLD || (MAT_WORLD = hullMat(.0022, .006, 260, true));
const hullGeoCache = new WeakMap();
function smoothHullGeo(g) {       // 位置相同的顶点共享法线(去掉硬边/UV 缝造成的外壳裂口)
  let h = hullGeoCache.get(g); if (h) return h;
  const pos = g.attributes.position, idx = g.index, n = pos.count, tri = idx ? idx.count : n;
  const key = new Int32Array(n), map = new Map(); let nu = 0;
  for (let i = 0; i < n; i++) {
    const kx = Math.round(pos.getX(i) * 2000), ky = Math.round(pos.getY(i) * 2000), kz = Math.round(pos.getZ(i) * 2000);
    const hs = ((kx * 73856093) ^ (ky * 19349663) ^ (kz * 83492791)) | 0;
    let u = map.get(hs); if (u === undefined) { u = nu++; map.set(hs, u); } key[i] = u;
  }
  const acc = new Float32Array(nu * 3), tv = [0, 0, 0];
  for (let i = 0; i < tri; i += 3) {
    const a = idx ? idx.getX(i) : i, b = idx ? idx.getX(i + 1) : i + 1, c = idx ? idx.getX(i + 2) : i + 2;
    const ax = pos.getX(a), ay = pos.getY(a), az = pos.getZ(a);
    const ux = pos.getX(b) - ax, uy = pos.getY(b) - ay, uz = pos.getZ(b) - az, vx = pos.getX(c) - ax, vy = pos.getY(c) - ay, vz = pos.getZ(c) - az;
    const nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
    tv[0] = a; tv[1] = b; tv[2] = c;
    for (let q = 0; q < 3; q++) { const k = key[tv[q]] * 3; acc[k] += nx; acc[k + 1] += ny; acc[k + 2] += nz; }
  }
  const nor = new Float32Array(n * 3);
  for (let i = 0; i < n; i++) {
    const k = key[i] * 3, x = acc[k], y = acc[k + 1], z = acc[k + 2], l = Math.hypot(x, y, z) || 1;
    nor[i * 3] = x / l; nor[i * 3 + 1] = y / l; nor[i * 3 + 2] = z / l;
  }
  h = new T.BufferGeometry(); h.setAttribute('position', pos); h.setAttribute('normal', new T.BufferAttribute(nor, 3));
  if (idx) h.setIndex(idx);
  for (const nm of ['skinIndex', 'skinWeight']) if (g.attributes[nm]) h.setAttribute(nm, g.attributes[nm]);
  h.boundingSphere = g.boundingSphere; h.boundingBox = g.boundingBox;
  hullGeoCache.set(g, h); return h;
}
const SKIPGEO = /^(Plane|Circle|Ring|Shape|Extrude)/;
const _s = new T.Vector3();
function hullOK(mesh, minR) {
  const g = mesh.geometry, m = mesh.material;
  if (!g || !g.attributes || !g.attributes.position || Array.isArray(m) || !m) return 0;
  if (m.transparent || m.blending !== T.NormalBlending || m.side === T.BackSide || m.depthWrite === false || mesh.renderOrder < 0) return 0;
  if (SKIPGEO.test(g.type) || (mesh.userData && (mesh.userData.noOutline || mesh.userData.qyHull))) return 0;
  if (!g.boundingSphere) g.computeBoundingSphere();
  const ws = mesh.getWorldScale(_s), r = g.boundingSphere.radius * Math.max(ws.x, ws.y, ws.z);
  return r >= minR ? (g.index ? g.index.count : g.attributes.position.count) / 3 : 0;
}
function addHull(mesh, kind, budget, minR) {
  const g = mesh.geometry, tris = hullOK(mesh, minR); if (!tris) return false;
  const hg = smoothHullGeo(g);
  const mat = kind === 'char' ? (MAT_CHAR || (MAT_CHAR = hullMat(.0017, .0035, 60))) : worldMat();
  let h;
  if (mesh.isSkinnedMesh) {
    h = new T.SkinnedMesh(hg, mat); h.bind(mesh.skeleton, mesh.bindMatrix); h.position.copy(mesh.position); h.quaternion.copy(mesh.quaternion); h.scale.copy(mesh.scale);
    (mesh.parent || mesh).add(h);
  } else { h = new T.Mesh(hg, mat); mesh.add(h); }
  h.frustumCulled = mesh.isSkinnedMesh ? false : mesh.frustumCulled; h.castShadow = h.receiveShadow = false; h.userData.qyHull = true; h.renderOrder = mesh.renderOrder;
  h.visible = ST.on && ST.q >= (kind === 'char' ? 1 : 2);
  ST.hulls.push({ h, mesh, kind, tris }); budget.n++; budget.tris += tris; return true;
}

const _m4 = new T.Matrix4(), _inv = new T.Matrix4(), _nm = new T.Matrix3(), _v = new T.Vector3();
function worldHull(root, list) {    // 世界: 把所有够大的静态网格的外壳并成一个网格(一次绘制)
  const items = []; let tris = 0;
  _inv.copy(root.matrixWorld).invert();
  for (const o of list) {
    if (o.isInstancedMesh || o.isSkinnedMesh || (o.userData && o.userData.noStyle)) continue;
    let dyn = false; for (let p = o; p && p !== root; p = p.parent) if (p.userData && p.userData.dyn) { dyn = true; break; }
    if (dyn) continue;
    const t = hullOK(o, .6); if (!t || tris + t > 260000) continue;
    items.push(o); tris += t;
  }
  if (!items.length) return;
  const P = new Float32Array(tris * 9), N = new Float32Array(tris * 9); let w = 0;
  for (const o of items) {
    const hg = smoothHullGeo(o.geometry), pos = hg.attributes.position, nor = hg.attributes.normal, idx = hg.index, cnt = idx ? idx.count : pos.count;
    _m4.multiplyMatrices(_inv, o.matrixWorld); _nm.getNormalMatrix(_m4);
    for (let i = 0; i < cnt; i++) {
      const v = idx ? idx.getX(i) : i;
      _v.fromBufferAttribute(pos, v).applyMatrix4(_m4); P[w] = _v.x; P[w + 1] = _v.y; P[w + 2] = _v.z;
      _v.fromBufferAttribute(nor, v).applyMatrix3(_nm).normalize(); N[w] = _v.x; N[w + 1] = _v.y; N[w + 2] = _v.z; w += 3;
    }
  }
  const g = new T.BufferGeometry(); g.setAttribute('position', new T.BufferAttribute(P, 3)); g.setAttribute('normal', new T.BufferAttribute(N, 3));
  const h = new T.Mesh(g, worldMat()); h.frustumCulled = false; h.castShadow = h.receiveShadow = false; h.userData.qyHull = true; h.userData.noStyle = true;
  h.visible = ST.on && ST.q >= 2; root.add(h); ST.hulls.push({ h, mesh: root, kind: 'world', tris });
}

/* ---------- apply ---------- */
ST.apply = function (root, opt) {
  if (!root) return;
  opt = opt || {}; const kind = opt.kind === 'char' ? 'char' : 'world';
  if (!ST.on && !opt._force) { ST.pending.push([root, opt]); return; }
  root.updateMatrixWorld(true);
  const budget = { n: 0, tris: 0 }, list = [];
  root.traverse(o => { if (o.isMesh && !(o.userData && o.userData.qyHull)) list.push(o); });
  const minR = opt.minR || .11;
  for (const o of list) {
    if (o.userData && o.userData.noStyle) continue;
    const ms = Array.isArray(o.material) ? o.material : [o.material]; for (const m of ms) patchMat(m, kind === 'world');
    if (kind === 'char' && !o.isInstancedMesh) { try { addHull(o, kind, budget, minR); } catch (e) { console.warn('[style] outline failed', e); } }
  }
  if (kind === 'world') { try { worldHull(root, list); } catch (e) { console.warn('[style] world outline failed', e); } }
  if (kind === 'world') { ST.tuneLights(); ST.retint(); }
  ST.recount();
};
ST.recount = function () { let n = 0, t = 0; for (const e of ST.hulls) if (e.h.visible) { n++; t += e.tris; } ST.stats.hulls = n; ST.stats.hullTris = t; };

/* ---------- 3) 远景山影 / 云带 / 雾带 ---------- */
let BD = null, SKY = null;
const ridge = (th, ph, amps) => { let s = 0, k = 0; for (const [f, a] of amps) { s += a * Math.sin(f * th + ph + k * 1.7); k++; } return s; };
function mountainRing(R, base, hMin, hMax, seed, amps) {
  const N = 288, pos = new Float32Array(N * 3 * 3), col = new Float32Array(N * 3 * 4), idx = [];
  const hs = []; let lo = 1e9, hi = -1e9;
  for (let i = 0; i < N; i++) { const th = i / N * Math.PI * 2, v = ridge(th, seed, amps) + .45 * Math.abs(Math.sin(th * 7 + seed * 3)); hs.push(v); lo = Math.min(lo, v); hi = Math.max(hi, v); }
  for (let i = 0; i < N; i++) {
    const th = i / N * Math.PI * 2, x = Math.cos(th) * R, z = Math.sin(th) * R, hh = hMin + (hs[i] - lo) / (hi - lo) * (hMax - hMin);
    for (let r = 0; r < 3; r++) { const o = (i * 3 + r) * 3; pos[o] = x; pos[o + 1] = base + (r === 0 ? 0 : r === 1 ? hh * .45 : hh); pos[o + 2] = z; }
    const j = (i + 1) % N;
    for (let r = 0; r < 2; r++) { const a = i * 3 + r, b = i * 3 + r + 1, c = j * 3 + r, d = j * 3 + r + 1; idx.push(a, c, b, b, c, d); }
  }
  const g = new T.BufferGeometry(); g.setAttribute('position', new T.BufferAttribute(pos, 3)); g.setAttribute('color', new T.BufferAttribute(col, 4)); g.setIndex(idx);
  g.boundingSphere = new T.Sphere(new T.Vector3(0, 0, 0), R * 2);
  return g;
}
function paintMountain(g, top, mid, foot) {   // foot=雾色(alpha 0)
  const col = g.attributes.color, N = col.count / 3;
  for (let i = 0; i < N; i++) for (let r = 0; r < 3; r++) { const c = r === 0 ? foot : r === 1 ? mid : top, a = r === 0 ? 0 : r === 1 ? .94 : 1; col.setXYZW(i * 3 + r, c.r, c.g, c.b, a); }
  col.needsUpdate = true;
}
function cloudTexture() {
  const cv = document.createElement('canvas'); cv.width = 1024; cv.height = 128; const x = cv.getContext('2d');
  let s = 7; const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647;
  for (let i = 0; i < 46; i++) {
    const cx = rnd() * 1024, cy = 38 + rnd() * 56, rx = 50 + rnd() * 120, ry = 8 + rnd() * 16, a = .16 + rnd() * .3;
    for (const ox of [-1024, 0, 1024]) { x.save(); x.translate(cx + ox, cy); x.scale(1, ry / rx); const gr = x.createRadialGradient(0, 0, 0, 0, 0, rx); gr.addColorStop(0, 'rgba(255,255,255,' + a + ')'); gr.addColorStop(1, 'rgba(255,255,255,0)'); x.fillStyle = gr; x.beginPath(); x.arc(0, 0, rx, 0, 7); x.fill(); x.restore(); }
  }
  const t = new T.CanvasTexture(cv); t.wrapS = T.RepeatWrapping; t.wrapT = T.ClampToEdgeWrapping; t.repeat.set(2, 1); return t;
}
function hazeRing(R, h) {
  const N = 96, pos = new Float32Array(N * 2 * 3), col = new Float32Array(N * 2 * 4), idx = [];
  for (let i = 0; i < N; i++) {
    const th = i / N * Math.PI * 2, x = Math.cos(th) * R, z = Math.sin(th) * R;
    pos.set([x, -h * .15, z, x, h, z], i * 6); const j = (i + 1) % N; idx.push(i * 2, j * 2, i * 2 + 1, i * 2 + 1, j * 2, j * 2 + 1);
  }
  const g = new T.BufferGeometry(); g.setAttribute('position', new T.BufferAttribute(pos, 3)); g.setAttribute('color', new T.BufferAttribute(col, 4)); g.setIndex(idx); g.boundingSphere = new T.Sphere(new T.Vector3(), R * 2); return g;
}
function buildBackdrop() {
  const grp = new T.Group(); grp.name = 'qyBackdrop';
  const mk = g => { const m = new T.Mesh(g, new T.MeshBasicMaterial({ vertexColors: true, transparent: true, depthWrite: false, fog: false, side: T.DoubleSide })); m.frustumCulled = false; m.userData.noStyle = true; return m; };
  const L = [
    { R: 330, base: -34, h0: 34, h1: 80, seed: 1.3, amps: [[2, .9], [3, .7], [5, .5], [9, .28], [17, .15], [31, .08]], f: .90, t: .30, ro: -8 },
    { R: 390, base: -40, h0: 46, h1: 105, seed: 4.1, amps: [[2, .8], [4, .7], [6, .45], [11, .3], [19, .14], [37, .07]], f: .955, t: .50, ro: -9 },
    { R: 450, base: -46, h0: 60, h1: 130, seed: 2.2, amps: [[3, .8], [5, .6], [7, .4], [13, .25], [23, .12], [41, .06]], f: .985, t: .68, ro: -10 }];
  const layers = L.map(l => { const m = mk(mountainRing(l.R, l.base, l.h0, l.h1, l.seed, l.amps)); m.renderOrder = l.ro; grp.add(m); return Object.assign({ m }, l); });
  const tex = cloudTexture();
  const clouds = [{ R: 230, y: -2, h: 20, f: .86, op: .5, ro: -5.5, sp: .007 }, { R: 300, y: 8, h: 26, f: .9, op: .55, ro: -6, sp: .004 }, { R: 420, y: 24, h: 34, f: .97, op: .42, ro: -7, sp: -.0025 }].map(c => {
    const g = new T.CylinderGeometry(c.R, c.R, c.h, 48, 1, true); g.boundingSphere = new T.Sphere(new T.Vector3(), c.R * 2);
    const map = tex.clone(); map.needsUpdate = true; map.repeat.set(2, 1);
    const m = new T.Mesh(g, new T.MeshBasicMaterial({ map, transparent: true, opacity: c.op, depthWrite: false, fog: false, side: T.DoubleSide })); m.renderOrder = c.ro; m.frustumCulled = false; m.userData.noStyle = true; grp.add(m); return Object.assign({ m }, c);
  });
  const haze = mk(hazeRing(300, 60)); haze.renderOrder = -5; grp.add(haze);
  return { grp, layers, clouds, haze, hid: false };
}
const _c1 = new T.Color(), _c2 = new T.Color(), _c3 = new T.Color();
ST.retint = function () {
  const sc = ST.ctx && ST.ctx.scene; if (!sc) return;
  if (!BD) { BD = buildBackdrop(); sc.add(BD.grp); }
  const nk = ST.on ? nightK() : 0; if (nk && sc.background && sc.background.isColor && !NIGHTED.has(sc.background)) { NIGHTED.add(sc.background); sc.background.lerp(NIGHT_C, .72); if (sc.fog) sc.fog.color.copy(sc.background); }
  const fog = sc.fog ? sc.fog.color : (sc.background && sc.background.isColor ? sc.background : _c1.set(0xc9d6e8)), info = QY.sceneInfo || {}, sty = info.style || {};
  BD.hid = sty.backdrop === false || info.kind === 'hall' || info.interior === true;
  BD.grp.visible = ST.on && !BD.hid;
  const base = _c2.set(sty.mountain != null ? sty.mountain : 0x46608a);
  for (const l of BD.layers) { _c1.copy(base).lerp(fog, l.t); _c3.copy(_c1).lerp(fog, .35); paintMountain(l.m.geometry, _c1, _c3, fog); }
  if (!SKY) { SKY = buildSky(); sc.add(SKY.grp); }
  if (nk) nightSky(sc, sc.background);
  SKY.night = nk; SKY.hid = BD.hid || sty.moon === false; SKY.moon.material.opacity = nk ? .95 : .55; SKY.moon.scale.setScalar(nk ? 300 : 230); SKY.ring.visible = SKY.lines.visible = !!nk; SKY.grp.visible = ST.on && !SKY.hid;
  for (const c of BD.clouds) c.m.material.color.copy(fog).lerp(_c1.set(0xffffff), .55);
  const hz = BD.haze.geometry.attributes.color, N = hz.count / 2; for (let i = 0; i < N; i++) { hz.setXYZW(i * 2, fog.r, fog.g, fog.b, .62); hz.setXYZW(i * 2 + 1, fog.r, fog.g, fog.b, 0); } hz.needsUpdate = true;
};

/* ---------- 5) 天象: 大月 + 月晕 / 青色法阵环(旋转) / 流光线 / 近层云 ----------
 * 夜色: sceneInfo.style.night = true|false 可显式指定; 默认仅云海(kind==='cloud')入夜(雾色/背景偏青蓝); ?night=0 关闭, QY.style.setNight(bool|null) 运行时切换。
 * 月: info.style.moon === false 可关; 白天场景(广场等)只画淡淡的日间月。全部是 1 个 Sprite + 1 个平面 + 1 个 LineSegments(共 3 次绘制), 逐帧只改 uniform/位置, 无分配。 */
const NIGHT_C = new T.Color(0x1d3a52), NIGHTED = new WeakSet();
ST.nightOverride = /[?&]night=0/.test(location.search) ? false : null;
ST.setNight = function (b) { ST.nightOverride = b; if (ST.ctx && ST.ctx.scene) ST.retint(); };
function nightK() { const i = QY.sceneInfo || {}, sty = i.style || {}; const n = ST.nightOverride != null ? ST.nightOverride : (sty.night != null ? sty.night : i.kind === 'cloud'); return n && !(sty.backdrop === false || i.interior || i.kind === 'hall') ? 1 : 0; }
function moonTex() {
  const S = 512, cv = document.createElement('canvas'); cv.width = cv.height = S; const x = cv.getContext('2d'), c = S / 2;
  let g = x.createRadialGradient(c, c, 60, c, c, c); g.addColorStop(0, 'rgba(210,235,238,.55)'); g.addColorStop(.25, 'rgba(160,205,215,.22)'); g.addColorStop(.6, 'rgba(120,180,200,.07)'); g.addColorStop(1, 'rgba(120,180,200,0)'); x.fillStyle = g; x.fillRect(0, 0, S, S);
  x.strokeStyle = 'rgba(200,232,236,.22)'; x.lineWidth = 2; x.beginPath(); x.arc(c, c, 150, 0, 7); x.stroke(); x.strokeStyle = 'rgba(200,232,236,.1)'; x.beginPath(); x.arc(c, c, 190, 0, 7); x.stroke();
  const R = 72; x.save(); x.beginPath(); x.arc(c, c, R, 0, 7); x.clip();
  g = x.createRadialGradient(c - 18, c - 20, 6, c, c, R); g.addColorStop(0, '#fbfaf0'); g.addColorStop(.7, '#e6e4d2'); g.addColorStop(1, '#c4c8be'); x.fillStyle = g; x.fillRect(c - R, c - R, R * 2, R * 2);
  let sd = 5; const rn = () => (sd = (sd * 16807) % 2147483647) / 2147483647;
  for (let i = 0; i < 14; i++) { const r = 6 + rn() * 20, px = c + (rn() - .5) * 110, py = c + (rn() - .5) * 110, gg = x.createRadialGradient(px, py, 0, px, py, r); gg.addColorStop(0, 'rgba(120,130,130,' + (.16 + rn() * .16) + ')'); gg.addColorStop(1, 'rgba(120,130,130,0)'); x.fillStyle = gg; x.beginPath(); x.arc(px, py, r, 0, 7); x.fill(); }
  x.restore(); x.strokeStyle = 'rgba(255,255,245,.55)'; x.lineWidth = 2; x.beginPath(); x.arc(c, c, R - 1, 0, 7); x.stroke();
  return new T.CanvasTexture(cv);
}
function ringTex() {
  const S = 1024, cv = document.createElement('canvas'); cv.width = cv.height = S; const x = cv.getContext('2d'), c = S / 2;
  x.translate(c, c); x.lineCap = 'round'; x.shadowBlur = 10;
  const T1 = '110,245,225', G1 = '255,214,120';
  const ring = (r, w, col, a, dash) => { x.shadowColor = 'rgb(' + col + ')'; x.strokeStyle = 'rgba(' + col + ',' + a + ')'; x.lineWidth = w; x.setLineDash(dash || []); x.beginPath(); x.arc(0, 0, r, 0, 7); x.stroke(); x.setLineDash([]); };
  ring(492, 3, T1, .9); ring(478, 1.5, T1, .6); ring(430, 2, T1, .75, [3, 9]); ring(372, 2.5, T1, .85); ring(366, 1, G1, .7); ring(280, 2, T1, .7); ring(200, 2, G1, .7, [14, 8]); ring(110, 2.5, G1, .85);
  for (let i = 0; i < 96; i++) { const a = i / 96 * 6.2832, l = i % 8 === 0 ? 26 : 12; x.strokeStyle = 'rgba(' + T1 + ',.75)'; x.lineWidth = i % 8 === 0 ? 2.5 : 1.2; x.beginPath(); x.moveTo(Math.cos(a) * 492, Math.sin(a) * 492); x.lineTo(Math.cos(a) * (492 - l), Math.sin(a) * (492 - l)); x.stroke(); }
  x.shadowBlur = 8; x.shadowColor = 'rgb(' + T1 + ')'; x.fillStyle = 'rgba(190,255,245,.9)'; x.font = '30px STKaiti,KaiTi,serif'; x.textAlign = 'center'; x.textBaseline = 'middle';
  const txt = '天地玄黄宇宙洪荒日月盈昃辰宿列张寒来暑往秋收冬藏闰余成岁律吕调阳'; for (let i = 0; i < txt.length; i++) { x.save(); x.rotate(i / txt.length * 6.2832); x.translate(0, -404); x.fillText(txt[i], 0, 0); x.restore(); }
  const poly = (n, r, rot, col, w) => { x.shadowColor = 'rgb(' + col + ')'; x.strokeStyle = 'rgba(' + col + ',.6)'; x.lineWidth = w; x.beginPath(); for (let i = 0; i <= n; i++) { const a = rot + i / n * 6.2832; x[i ? 'lineTo' : 'moveTo'](Math.cos(a) * r, Math.sin(a) * r); } x.stroke(); };
  poly(8, 366, 0, T1, 1.5); poly(8, 366, .3927, T1, 1.2); poly(3, 280, -1.5708, G1, 2); poly(3, 280, 1.5708, G1, 2); poly(6, 200, 0, T1, 1.5);
  for (let i = 0; i < 24; i++) { const a = i / 24 * 6.2832; x.strokeStyle = 'rgba(' + T1 + ',.28)'; x.lineWidth = 1; x.beginPath(); x.moveTo(Math.cos(a) * 112, Math.sin(a) * 112); x.lineTo(Math.cos(a) * 366, Math.sin(a) * 366); x.stroke(); }
  const g = x.createRadialGradient(0, 0, 0, 0, 0, 120); g.addColorStop(0, 'rgba(255,240,190,.95)'); g.addColorStop(.35, 'rgba(255,214,120,.4)'); g.addColorStop(1, 'rgba(255,214,120,0)'); x.shadowBlur = 0; x.fillStyle = g; x.beginPath(); x.arc(0, 0, 120, 0, 7); x.fill();
  const t = new T.CanvasTexture(cv); t.center.set(.5, .5); return t;
}
function buildSky() {
  const grp = new T.Group(); grp.name = 'qySky';
  const moon = new T.Sprite(new T.SpriteMaterial({ map: moonTex(), transparent: true, depthWrite: false, fog: false, opacity: .95 })); moon.scale.set(300, 300, 1); moon.renderOrder = -11; moon.frustumCulled = false; moon.userData.noStyle = true; grp.add(moon);
  const rt = ringTex(), ring = new T.Mesh(new T.PlaneGeometry(1, 1), new T.MeshBasicMaterial({ map: rt, transparent: true, depthWrite: false, fog: false, blending: T.AdditiveBlending, side: T.DoubleSide, opacity: .75 }));
  ring.scale.set(420, 420, 1); ring.rotation.x = Math.PI / 2 + .12; ring.renderOrder = -4; ring.frustumCulled = false; ring.userData.noStyle = true; grp.add(ring);
  const N = 190, pos = new Float32Array(N * 6), ap = new Float32Array(N * 4); let sd = 11; const rn = () => (sd = (sd * 16807) % 2147483647) / 2147483647;
  for (let i = 0; i < N; i++) { const x = rn() * 180, y = rn() * 140, z = rn() * 180, sp = 26 + rn() * 30, ln = 3 + rn() * 7; pos.set([x, y, z, x, y, z], i * 6); ap.set([sp, ln, sp, ln], i * 4); }
  const g = new T.BufferGeometry(); g.setAttribute('position', new T.BufferAttribute(pos, 3)); g.setAttribute('aP', new T.BufferAttribute(ap, 2)); g.boundingSphere = new T.Sphere(new T.Vector3(), 1e5);
  const uni = { uTime: { value: 0 }, uCam: { value: new T.Vector3() }, uOp: { value: .8 } };
  const mat = new T.ShaderMaterial({ uniforms: uni, transparent: true, depthWrite: false, blending: T.AdditiveBlending, fog: false,
    vertexShader: 'uniform float uTime;uniform vec3 uCam;attribute vec2 aP;varying float vA;const vec3 B=vec3(180.,140.,180.);' +
      'void main(){vec3 p=position;float tail=mod(float(gl_VertexID),2.);p.y-=uTime*aP.x;vec3 w=uCam+(mod(p-uCam+B*.5,B)-B*.5);w.y+=tail*aP.y;' +
      'float d=length(w-uCam);vA=(1.-tail*.85)*smoothstep(95.,35.,d)*smoothstep(1.,12.,d);gl_Position=projectionMatrix*viewMatrix*vec4(w,1.);}',
    fragmentShader: 'uniform float uOp;varying float vA;void main(){gl_FragColor=vec4(.62,.95,.92,vA*uOp);}' });
  const lines = new T.LineSegments(g, mat); lines.frustumCulled = false; lines.renderOrder = -3; lines.userData.noStyle = true; grp.add(lines);
  return { grp, moon, ring, rt, lines, uni, hid: false, night: 0 };
}
function nightSky(sc, fogC) {      // 世界自带的天穹(渐变球)与日辉精灵: 入夜时一次性改色/隐藏(只在场景加载时做)
  const hor = new T.Color().copy(fogC).lerp(new T.Color(0x3c7c8c), .55), mid = new T.Color(0x1b3f58), top = new T.Color(0x07142a), c = new T.Color(), sm = (a, b, x) => { x = Math.max(0, Math.min(1, (x - a) / (b - a))); return x * x * (3 - 2 * x); };
  sc.traverse(o => {
    if (o.userData.qyNight) return;
    if (o.isMesh && o.material && o.material.side === T.BackSide && o.geometry && o.geometry.type === 'SphereGeometry' && o.geometry.attributes.color) {
      const g = o.geometry, R = g.parameters.radius, pos = g.attributes.position, col = g.attributes.color;
      for (let i = 0; i < pos.count; i++) { const y = pos.getY(i) / R; if (y < 0) c.copy(hor).lerp(mid, .35 * sm(0, .4, -y)); else c.copy(hor).lerp(mid, sm(0, .22, y)).lerp(top, sm(.2, .85, y)); col.setXYZ(i, c.r, c.g, c.b); }
      col.needsUpdate = true; o.userData.qyNight = 1;
    } else if (o.isSprite && o.material.blending === T.AdditiveBlending && o.material.fog === false && o.scale.x >= 100 && o !== SKY.moon) { o.visible = false; o.userData.qyNight = 1; }
  });
}
const _md = new T.Vector3(-.5, .46, -.73).normalize();
function skyUpdate(dt, cam) {
  if (!SKY || !SKY.grp.visible) return; cam.getWorldPosition(_s);
  SKY.moon.position.copy(_s).addScaledVector(_md, 370);
  if (SKY.night) { SKY.ring.position.set(_s.x - 70, _s.y * .85 + 175, _s.z - 130); SKY.rt.rotation += dt * .035; SKY.uni.uTime.value += dt; SKY.uni.uCam.value.copy(_s); }
}

/* ---------- 光照微调 ---------- */
ST.tuneLights = function () {
  const c = ST.ctx; if (!c) return;
  ST.lb = { hi: c.hemi.intensity, si: c.sun.intensity, hg: c.hemi.groundColor.clone() };
  ST.applyLights();
};
ST.applyLights = function () {
  const c = ST.ctx, b = ST.lb; if (!c || !b) return;
  if (ST.on) { const nk = nightK(); c.hemi.intensity = b.hi * (1.05 - .1 * nk); c.sun.intensity = b.si * (.94 - .22 * nk); c.hemi.groundColor.copy(b.hg).lerp(_c1.set(0x6a7a9c), .3); }
  else { c.hemi.intensity = b.hi; c.sun.intensity = b.si; c.hemi.groundColor.copy(b.hg); }
};

/* ---------- 4) CSS 暗角/纸纹 ---------- */
function makeOverlay() {
  if (ST.vig) return;
  const g = document.getElementById('game'); if (!g) return;
  ST.vig = document.createElement('div'); ST.vig.id = 'qyVig'; ST.grain = document.createElement('div'); ST.grain.id = 'qyGrain';
  g.after(ST.grain); g.after(ST.vig); ST.cssShow();
}
ST.cssShow = function () { if (ST.vig) ST.vig.style.display = ST.on && ST.q >= 1 ? '' : 'none'; if (ST.grain) ST.grain.style.display = ST.on && ST.q >= 2 ? '' : 'none'; };

/* ---------- 控制 ---------- */
ST.refreshVis = function () {
  for (const e of ST.hulls) e.h.visible = ST.on && ST.q >= (e.kind === 'char' ? 1 : 2);
  if (BD) BD.grp.visible = ST.on && !BD.hid; if (SKY) SKY.grp.visible = ST.on && !SKY.hid; ST.cssShow(); ST.recount();
};
ST.enable = function (b) {
  b = !!b; if (b === ST.on && !ST.pending.length) return;
  ST.on = b; UON.value = b ? 1 : 0;
  if (b && ST.pending.length) { const p = ST.pending.splice(0); for (const [r, o] of p) ST.apply(r, o); }
  if (b && ST.ctx && !BD) ST.retint();
  ST.applyLights(); ST.refreshVis();
};
ST.setQuality = function (q) { q = Math.max(0, Math.min(2, q | 0)); if (q === ST.q) return; ST.q = q; ST.refreshVis(); };   // 2=全开 1=仅角色描边+暗角 0=关描边/暗角/纸纹(保留卡通光照和远景)
ST.init = function (ctx) { ST.ctx = ctx; makeOverlay(); if (ST.on) ST.retint(); };
let fr = 0;
const _pv = new T.Vector3(), _mi = new T.Matrix4();
ST.occ = { on: true, R: 1.5 };
ST.update = function (dt) {
  const c = ST.ctx; if (!c) return; const cam = c.camera;
  { const Q = window.QY, jt = Q.journey && Q.journey.TOWN, G = Q.game, on = !!(ST.occ.on && ST.on && jt && jt.active && G);    // 镜头遮挡淡出: 仅城内
    OCCU.o.value.set(ST.occ.R, on ? 1 : 0);
    if (on) { cam.updateMatrixWorld(); _mi.copy(cam.matrixWorld).invert(); _pv.copy(G.P.pos); _pv.y += 1.1; OCCU.p.value.copy(_pv.applyMatrix4(_mi)); } }
  if (BD && BD.grp.visible) {
    cam.getWorldPosition(_s);
    for (const l of BD.layers) l.m.position.set(_s.x * l.f, _s.y * .85, _s.z * l.f);
    for (const k of BD.clouds) { k.m.position.set(_s.x * k.f, _s.y * .85 + k.y, _s.z * k.f); k.m.material.map.offset.x += dt * k.sp; }
    BD.haze.position.set(_s.x, _s.y * .85 - 6, _s.z);
  }
  skyUpdate(dt, cam);
  if ((++fr & 7) === 0 && ST.on && ST.q >= 1) {      // 角色描边按距离裁剪
    cam.getWorldPosition(_s);
    for (let i = ST.hulls.length - 1; i >= 0; i--) {
      const e = ST.hulls[i]; if (e.kind !== 'char') continue;
      const m = e.mesh.matrixWorld.elements, dx = m[12] - _s.x, dy = m[13] - _s.y, dz = m[14] - _s.z;
      e.h.visible = dx * dx + dy * dy + dz * dz < 3600;
    }
  }
  if ((fr & 255) === 0) {      // 清理已离开场景的描边记录
    for (let i = ST.hulls.length - 1; i >= 0; i--) {
      let o = ST.hulls[i].mesh, ok = false; for (let k = 0; k < 40 && o; k++, o = o.parent) if (o === c.scene) { ok = true; break; }
      if (!ok) { const h = ST.hulls[i].h; if (h.parent) h.parent.remove(h); ST.hulls.splice(i, 1); }
    }
    ST.recount();
  }
};
addEventListener('keydown', e => { if (e.code === 'F4') { e.preventDefault(); ST.enable(!ST.on); } });
})();
