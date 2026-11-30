/* 场景调色 + 装饰 + 镜头遮挡淡出  QY.grade
 * r149 没开颜色管理: 写成 hex 的材质色/顶点色按「线性」参与光照再 sRGB 编码, 整体偏亮发灰(而贴图是 sRGB 解码的, 所以贴图反而比平涂深)。
 * 这里在场景建好之后(world.js buildWorld 末尾), 对每个材质色/顶点色/实例色做: 去饱和-上色(tint)-gamma(≈线性化)。
 * 每个场景一行配置(GR 表), 同时覆写 sceneInfo 的雾/日/半球光, 让六处各有一套「水墨淡彩 + 暖色点缀」。
 * 另外: decorate(地面细节贴图/草簇/落花)。镜头遮挡淡出在 style.js 的 OCCU(着色器按相机-玩家连线镂空)。 */
(function () {
'use strict';
const T = THREE, QY = window.QY = window.QY || {}, PI = Math.PI;
const G = QY.grade = { stats: {} };

/* gamma: 越大越深越浓; sat: 饱和度乘子; tint: 乘色; 其余覆写 sceneInfo */
const GR = G.table = {
  plaza: { gamma: 1.95, sat: .95, map: [.86,.8,.7], tint: [1.02, 1.0, .96], fog: { color: 0xb4c0cc, density: .0074 }, bg: 0xb4c0cc, sun: { color: 0xffdcae, intensity: 1.5 }, hemi: { sky: 0xc4d2e6, ground: 0x6a7258, intensity: 0.58 } },
  hall: { gamma: 1.7, sat: .95, map: [.9,.8,.68], tint: [1.04, .98, .9], fog: { color: 0x5a4234, density: .0055 }, bg: 0x5a4234, sun: { color: 0xffcf90, intensity: 0.8 }, hemi: { sky: 0xf0d8b8, ground: 0x6a4c38, intensity: 0.55 } },
  quiet: { gamma: 1.9, sat: 1.0, map: [.88,.9,.84], tint: [.97, 1.02, 1.0], fog: { color: 0xb6cdc6, density: .0092 }, bg: 0xb6cdc6, sun: { color: 0xfff0c8, intensity: 1.35 }, hemi: { sky: 0xc6e0e0, ground: 0x587050, intensity: 0.6 } },
  herb: { gamma: 1.9, sat: 1.0, map: [.9,.86,.7], tint: [1.02, 1.02, .94], fog: { color: 0xc4d6b2, density: .0082 }, bg: 0xc4d6b2, sun: { color: 0xffe9b4, intensity: 1.4 }, hemi: { sky: 0xd4e6d4, ground: 0x6c7c44, intensity: 0.6 } },
  duel: { gamma: 2.0, sat: 1.05, map: [.8,.72,.66], tint: [1.04, .98, .96], fog: { color: 0xdcbfa6, density: .0046 }, bg: 0xdcbfa6, sun: { color: 0xffbe84, intensity: 1.6 }, hemi: { sky: 0xaebcdc, ground: 0x7a6670, intensity: 0.5 } },
  dock: { gamma: 1.9, sat: 1.0, map: [.9,.8,.74], tint: [1.03, .98, .98], fog: { color: 0xe6c8b8, density: .0036 }, bg: 0xe6c8b8, sun: { color: 0xffcf9a, intensity: 1.5 }, hemi: { sky: 0xd8dff4, ground: 0xa08684, intensity: 0.6 } },
};

/* 地面细节贴图 / 装饰撒点 (test 判定哪里可撒) */
GR.plaza.ground = { tex: 'grass', scale: 5 }; GR.plaza.deco = { n: 700, nf: 140, np: 120, flowers: [0xf4ecd8, 0xe8a0b0, 0xf0c860], test: (x, z, h) => Math.hypot(x, z) > 18 && h < 4 && z > -36, cx: 0, cz: 0 };
GR.quiet.ground = { tex: 'moss', scale: 5 }; GR.quiet.deco = { n: 600, nf: 90, np: 140, flowers: [0xf4ecd8, 0xd8b0e0, 0xf0d070], petals: [0xf0c0c8, 0xf8e0e0], test: () => true };
GR.herb.ground = { tex: 'earth', scale: 5 }; GR.herb.deco = { n: 600, nf: 160, np: 60, flowers: [0xf8e078, 0xf4ecd8, 0xe89aa8], test: () => true };
GR.duel.pave = { slab: 2.4 }; GR.plaza.pave = { slab: 2.0 }; GR.duel.ground = null; GR.duel.deco = null;
GR.dock.ground = null; GR.dock.deco = null;
GR.hall.ground = null; GR.hall.deco = null;
/* 在已有的圆形铺地贴图(canvas)上叠加「大石板」: 每块随机冷暖明度、深色缝、苔斑、裂纹 (multiply 叠加, 保留原图案) */
function paveOver(mesh, opt) {
  const tex = mesh.material.map, cv = tex && tex.image; if (!cv || !cv.getContext) return false;
  const g = cv.getContext('2d'), w = cv.width, R = mesh.geometry.parameters.radius, ppm = w / (R * 2), sl = (opt.slab || 2.2) * ppm;
  g.save(); g.globalCompositeOperation = 'multiply';
  for (let y = 0, row = 0; y < w; y += sl, row++) for (let x = -(row % 2) * sl * .5; x < w; x += sl) {
    const t = rnd(), warm = opt.warm || [236, 226, 208], cool = opt.cool || [214, 222, 232], v = .8 + rnd() * .2;
    const c = [0, 1, 2].map(i => (warm[i] * t + cool[i] * (1 - t)) * v | 0);
    g.fillStyle = `rgb(${c[0]},${c[1]},${c[2]})`; g.fillRect(x + 1.5, y + 1.5, sl - 3, sl - 3);
    g.fillStyle = `rgba(30,24,20,${.05 + rnd() * .08})`; g.fillRect(x + 1.5, y + sl * .55, sl - 3, sl * .45 - 1.5);   // 每块下沿略暗, 像有厚度
  }
  g.globalCompositeOperation = 'source-over';
  g.strokeStyle = 'rgba(28,24,22,.6)'; g.lineWidth = Math.max(2, ppm * .09);
  for (let y = 0, row = 0; y < w + sl; y += sl, row++) { g.beginPath(); g.moveTo(0, y); g.lineTo(w, y); g.stroke(); for (let x = -(row % 2) * sl * .5; x < w; x += sl) { g.beginPath(); g.moveTo(x, y); g.lineTo(x, y + sl); g.stroke(); } }
  for (let i = 0; i < 170; i++) { const x = rnd() * w, y = rnd() * w, r = ppm * (.2 + rnd() * .5); const gr = g.createRadialGradient(x, y, 0, x, y, r); gr.addColorStop(0, 'rgba(70,96,52,.38)'); gr.addColorStop(1, 'rgba(70,96,52,0)'); g.fillStyle = gr; g.fillRect(x - r, y - r, r * 2, r * 2); }
  g.strokeStyle = 'rgba(30,26,24,.35)'; g.lineWidth = 1.5; for (let i = 0; i < 40; i++) { let x = rnd() * w, y = rnd() * w; g.beginPath(); g.moveTo(x, y); for (let k = 0; k < 4; k++) { x += (rnd() - .5) * ppm * .7; y += (rnd() - .5) * ppm * .7; g.lineTo(x, y); } g.stroke(); }
  g.restore(); tex.needsUpdate = true; return true;
}
/* 城内 NPC 人物调色: 只做轻度 gamma(白袍不过曝、淡彩更有水墨味), 材质色一次性处理 */
G.char = function (root, kind) {
  const g = Object.assign({}, GR[kind] || { sat: 1, tint: [1, 1, 1] }, { gamma: 1.4, sat: 1.08 }), seen = new Set(), attrs = new Set();
  root.traverse(o => {
    if (!o.isMesh) return; o.castShadow = false;       // 影子改由下面一个合并的代理体投射(NPC 每个部件各投一次太贵)
    const m = o.material; if (!m || !m.isMeshStandardMaterial) return;
    if (m.vertexColors && o.geometry.attributes.color && !attrs.has(o.geometry.attributes.color)) { const ca = o.geometry.attributes.color; attrs.add(ca); for (let i = 0; i < ca.array.length; i += 3) gradeRGB(ca.array, i, g); ca.needsUpdate = true; }
    if (seen.has(m)) return; seen.add(m); if (!m.vertexColors) gradeColor(m.color, g, false); if (m.emissive && m.emissiveIntensity > 0 && m.emissive.getHex() !== 0) gradeColor(m.emissive, g, true);
  });
  if (!G._shadowGeo) {   // 站姿剪影: 裙锥 + 躯干 + 头 + 双袖
    const parts = [new T.CylinderGeometry(.2, .38, .85, 8).translate(0, .43, 0), new T.CylinderGeometry(.2, .2, .62, 8).translate(0, 1.2, 0), new T.SphereGeometry(.15, 6, 5).translate(0, 1.66, 0),
      new T.CylinderGeometry(.09, .12, .6, 6).translate(-.3, 1.15, 0), new T.CylinderGeometry(.09, .12, .6, 6).translate(.3, 1.15, 0)].map(q => q.toNonIndexed());
    const pos = [], nor = []; for (const q of parts) { const a = q.attributes.position.array, b = q.attributes.normal.array; for (let i = 0; i < a.length; i++) { pos.push(a[i]); nor.push(b[i]); } }
    const geo = new T.BufferGeometry(); geo.setAttribute('position', new T.Float32BufferAttribute(pos, 3)); geo.setAttribute('normal', new T.Float32BufferAttribute(nor, 3)); G._shadowGeo = geo;
    G._shadowMat = new T.MeshBasicMaterial({ colorWrite: false, depthWrite: false });
  }
  const px = new T.Mesh(G._shadowGeo, G._shadowMat); px.castShadow = true; px.userData.noStyle = true; px.userData.noOutline = true; px.frustumCulled = false; root.add(px);
};
G.finish = function (root, kind, info) {
  const g = GR[kind]; if (!g) return;
  try { if (g.ground) detailGround(root, G.tex[g.ground.tex](), g.ground.scale); if (g.deco) G.decorate(root, kind, info, g.deco); } catch (e) { console.warn('grade deco', e); }
  if (g.pave) root.traverse(o => { if (o.isMesh && o.geometry.type === 'CircleGeometry' && o.geometry.parameters.radius > 8 && o.material.map && !o.material.map.userData.paved) { o.material.map.userData.paved = paveOver(o, g.pave); } });
  G.apply(root, kind, info);
};
const _c = new T.Color();
function gradeRGB(a, i, g) {      // a: Float32Array 内 i 处 rgb, 原地
  let r = a[i], gg = a[i + 1], b = a[i + 2];
  const L = r * .3 + gg * .59 + b * .11, s = g.sat;
  r = L + (r - L) * s; gg = L + (gg - L) * s; b = L + (b - L) * s;
  r = Math.pow(Math.max(0, r * g.tint[0]), g.gamma); gg = Math.pow(Math.max(0, gg * g.tint[1]), g.gamma); b = Math.pow(Math.max(0, b * g.tint[2]), g.gamma);
  a[i] = r; a[i + 1] = gg; a[i + 2] = b;
}
const tmp = new Float32Array(3);
function gradeColor(c, g, noGamma) {
  tmp[0] = c.r; tmp[1] = c.g; tmp[2] = c.b;
  if (noGamma) { const gg = g.gamma; g = { gamma: 1, sat: g.sat, tint: g.tint }; }
  gradeRGB(tmp, 0, g); c.setRGB(tmp[0], tmp[1], tmp[2]);
}

G.apply = function (root, kind, info) {
  const g = GR[kind]; if (!g) return;
  const mats = new Set(), attrs = new Set();
  root.traverse(o => {
    if (o.isInstancedMesh && o.instanceColor && !attrs.has(o.instanceColor)) { attrs.add(o.instanceColor); const a = o.instanceColor.array; for (let i = 0; i < a.length; i += 3) gradeRGB(a, i, g); o.instanceColor.needsUpdate = true; }
    if (!o.isMesh) return;
    const ms = Array.isArray(o.material) ? o.material : [o.material];
    for (const m of ms) {
      if (!m || mats.has(m) || !(m.isMeshStandardMaterial || m.isMeshLambertMaterial || m.isMeshPhongMaterial)) continue; mats.add(m);
      if (m.vertexColors && o.geometry.attributes.color && !attrs.has(o.geometry.attributes.color)) { const ca = o.geometry.attributes.color; attrs.add(ca); const a = ca.array; if (a instanceof Float32Array) { for (let i = 0; i < a.length; i += ca.itemSize) gradeRGB(a, i, g); ca.needsUpdate = true; } }
      gradeColor(m.color, g, !!m.map); if (m.map && g.map) { m.color.r *= g.map[0]; m.color.g *= g.map[1]; m.color.b *= g.map[2]; }
      if (m.emissive && m.emissiveIntensity > 0 && m.emissive.getHex() !== 0) gradeColor(m.emissive, g, true);
    }
  });
  const o = info; if (!o) return;
  for (const k of ['fog', 'sun', 'hemi']) if (g[k]) o[k] = Object.assign({}, o[k], g[k]);
  if (g.bg != null) o.bg = g.bg;
  G.stats.mats = mats.size;
};

/* ---------- 可复用的程序贴图 ---------- */
function ctex(w, h, fn, rep) { const c = document.createElement('canvas'); c.width = w; c.height = h; fn(c.getContext('2d'), w, h); const t = new T.CanvasTexture(c); t.encoding = T.sRGBEncoding; t.wrapS = t.wrapT = T.RepeatWrapping; t.anisotropy = 4; if (rep) t.repeat.set(rep, rep); return t; }
let _s = 7; const rnd = () => { _s = (_s * 16807) % 2147483647; return (_s - 1) / 2147483646; };
G.tex = {
  grass() { return ctex(256, 256, (g, w) => { g.fillStyle = '#d8dcc8'; g.fillRect(0, 0, w, w); for (let i = 0; i < 1800; i++) { const v = 150 + rnd() * 100 | 0; g.fillStyle = `rgba(${v - 40},${v},${v - 60},.22)`; const x = rnd() * w, y = rnd() * w; g.fillRect(x, y, 1.5, 3 + rnd() * 5); } for (let i = 0; i < 30; i++) { g.fillStyle = 'rgba(70,90,50,.18)'; g.beginPath(); g.arc(rnd() * w, rnd() * w, 8 + rnd() * 16, 0, 7); g.fill(); } }); },
  earth() { return ctex(256, 256, (g, w) => { g.fillStyle = '#d6cdbf'; g.fillRect(0, 0, w, w); for (let i = 0; i < 1500; i++) { const v = 140 + rnd() * 90 | 0; g.fillStyle = `rgba(${v},${v - 12},${v - 30},.2)`; g.fillRect(rnd() * w, rnd() * w, 2 + rnd() * 5, 2 + rnd() * 3); } for (let i = 0; i < 14; i++) { g.strokeStyle = 'rgba(70,50,35,.16)'; g.lineWidth = 1.4; g.beginPath(); let x = rnd() * w, y = rnd() * w; g.moveTo(x, y); for (let k = 0; k < 5; k++) { x += rnd() * 22 - 11; y += rnd() * 22 - 11; g.lineTo(x, y); } g.stroke(); } }); },
  moss() { return ctex(256, 256, (g, w) => { g.fillStyle = '#cfd8c4'; g.fillRect(0, 0, w, w); for (let i = 0; i < 60; i++) { g.fillStyle = `rgba(${60 + rnd() * 30},${90 + rnd() * 40},${50},.22)`; g.beginPath(); g.arc(rnd() * w, rnd() * w, 6 + rnd() * 22, 0, 7); g.fill(); } for (let i = 0; i < 1000; i++) { g.fillStyle = 'rgba(30,50,30,.14)'; g.fillRect(rnd() * w, rnd() * w, 2, 2); } }); },
  paving() { return ctex(256, 256, (g, w) => { g.fillStyle = '#e4e0d8'; g.fillRect(0, 0, w, w); const n = 4, s = w / n; for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) { const v = 205 + rnd() * 40 | 0; g.fillStyle = `rgb(${v},${v - 3},${v - 10})`; g.fillRect(i * s + 3, j * s + 3, s - 6, s - 6); for (let k = 0; k < 40; k++) { g.fillStyle = `rgba(80,76,70,${rnd() * .12})`; g.fillRect(i * s + rnd() * s, j * s + rnd() * s, 2 + rnd() * 4, 2); } } g.strokeStyle = 'rgba(40,38,36,.55)'; g.lineWidth = 4; for (let i = 0; i <= n; i++) { g.beginPath(); g.moveTo(i * s, 0); g.lineTo(i * s, w); g.moveTo(0, i * s); g.lineTo(w, i * s); g.stroke(); } }); },
};

/* ---------- 地面细节: 给带顶点色的大地形补 planar uv + 细节贴图 ---------- */
function detailGround(root, tex, scale) {
  let n = 0;
  root.traverse(o => {
    if (!o.isMesh || !o.material || !o.material.vertexColors || Array.isArray(o.material) || o.material.map) return;
    const geo = o.geometry; if (!geo.attributes.position || geo.attributes.position.count < 2500 || geo.attributes.uv) return;
    const p = geo.attributes.position, uv = new Float32Array(p.count * 2); for (let i = 0; i < p.count; i++) { uv[i * 2] = p.getX(i) / scale; uv[i * 2 + 1] = p.getZ(i) / scale; }
    geo.setAttribute('uv', new T.BufferAttribute(uv, 2)); o.material.map = tex; o.material.needsUpdate = true; n++;
  });
  return n;
}

/* ---------- 装饰: 草簇/花/落花 (每类一个 InstancedMesh) ---------- */
function scatter(root, geo, mat, pts, scaleFn) {
  const im = new T.InstancedMesh(geo, mat, pts.length), d = new T.Object3D(), cc = new T.Color();
  pts.forEach((p, i) => { d.position.set(p.x, p.y, p.z); d.rotation.set(p.rx || 0, rnd() * 6.28, p.rz || 0); const s = scaleFn ? scaleFn(i) : 1; d.scale.set(s, s * (.8 + rnd() * .5), s); d.updateMatrix(); im.setMatrixAt(i, d.matrix); if (p.c != null) { cc.setHex(p.c); im.setColorAt(i, cc); } });
  im.frustumCulled = false; im.receiveShadow = false; im.castShadow = false; im.userData.deco = true; root.add(im); return im;
}
let tuftGeo = null;
function tufts() { if (tuftGeo) return tuftGeo; const parts = []; for (let k = 0; k < 4; k++) { const g = new T.ConeGeometry(.03, .3, 3); g.translate(0, .15, 0); g.rotateZ((k - 1.5) * .3); g.rotateY(k * 1.6); parts.push(g); } const m = new T.BufferGeometry(); const pos = [], nor = []; parts.forEach(g => { const gi = g.toNonIndexed(), a = gi.attributes.position.array, b = gi.attributes.normal.array; for (let i = 0; i < a.length; i++) { pos.push(a[i]); nor.push(b[i]); } }); m.setAttribute('position', new T.Float32BufferAttribute(pos, 3)); m.setAttribute('normal', new T.Float32BufferAttribute(nor, 3)); return (tuftGeo = m); }

/* opts: n 草簇数, flowers 花色数组, petals 落花色(贴地小片) ; test(x,z,h) 判断可撒点 */
G.decorate = function (root, kind, info, o) {
  const H = QY.terrainH, W = QY.walkable, cols = o.flowers || [0xf0e8d8, 0xe8b0b8, 0xf0d070], R = (info.bounds && info.bounds.r) || 30;
  const pts = [], fp = [], pp = [], tc = o.tuft || [0x5f7f3e, 0x74924a, 0x50703a, 0x88a05a];
  const ok = (x, z) => W(x, z) && W(x + .6, z) && W(x - .6, z) && W(x, z + .6) && W(x, z - .6) && (!o.test || o.test(x, z, H(x, z)));
  const nearCol = (x, z) => { for (const c of QY.colliders) if (Math.hypot(x - c.x, z - c.z) < c.r + .3) return true; return false; };
  for (let i = 0; i < (o.n || 0) * 3 && pts.length < o.n; i++) { const a = rnd() * 6.283, r = Math.sqrt(rnd()) * R, x = Math.cos(a) * r + (o.cx || 0), z = Math.sin(a) * r + (o.cz || 0); if (!ok(x, z) || nearCol(x, z)) continue; pts.push({ x, y: H(x, z), z, c: tc[pts.length % tc.length] }); }
  for (let i = 0; i < (o.nf || 0) * 4 && fp.length < o.nf; i++) { const a = rnd() * 6.283, r = Math.sqrt(rnd()) * R, x = Math.cos(a) * r + (o.cx || 0), z = Math.sin(a) * r + (o.cz || 0); if (!ok(x, z) || nearCol(x, z)) continue; fp.push({ x, y: H(x, z) + .22, z, c: cols[fp.length % cols.length] }); }
  const pc = o.petals || [0xf2b8c0, 0xf8d8d8];
  for (let i = 0; i < (o.np || 0) * 4 && pp.length < o.np; i++) { const a = rnd() * 6.283, r = Math.sqrt(rnd()) * R, x = Math.cos(a) * r + (o.cx || 0), z = Math.sin(a) * r + (o.cz || 0); if (!W(x, z) || nearCol(x, z)) continue; pp.push({ x, y: H(x, z) + .05, z, rx: -PI / 2, c: pc[pp.length % pc.length] }); }
  const dm = (c) => { const m = new T.MeshStandardMaterial({ color: 0xffffff, roughness: 1, side: T.DoubleSide }); m.color.setHex(c); return m; };
  if (pts.length) { const m = dm(o.tuftBase || 0x6f8a4a); m.color.setRGB(1, 1, 1); const mm = new T.MeshStandardMaterial({ color: 0xffffff, roughness: 1 }); scatter(root, tufts(), mm, pts, () => .7 + rnd() * .7); }
  if (fp.length) { const g = new T.SphereGeometry(.09, 5, 4); g.translate(0, .1, 0); const st = new T.CylinderGeometry(.012, .012, .26, 3); st.translate(0, -.03, 0); const geo = new T.BufferGeometry(); const ga = g.toNonIndexed(), sa = st.toNonIndexed(); const pos = [], nor = []; [ga, sa].forEach(q => { for (let i = 0; i < q.attributes.position.array.length; i++) { pos.push(q.attributes.position.array[i]); nor.push(q.attributes.normal.array[i]); } }); geo.setAttribute('position', new T.Float32BufferAttribute(pos, 3)); geo.setAttribute('normal', new T.Float32BufferAttribute(nor, 3)); const mm = new T.MeshBasicMaterial({ color: 0xffffff }); const im = scatter(root, geo, mm, fp, () => .9 + rnd() * .5); im.userData.noGrade = true; }
  if (pp.length) { const geo = new T.PlaneGeometry(.2, .12); const mm = new T.MeshBasicMaterial({ color: 0xffffff, side: T.DoubleSide, transparent: true, opacity: .9, depthWrite: false }); const im = scatter(root, geo, mm, pp, () => .8 + rnd() * .6); }
  G.stats.deco = pts.length + fp.length + pp.length;
};

})();
