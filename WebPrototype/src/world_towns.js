/* 青云门 · 五个独立地点场景 (传功殿 hall / 静心院 quiet / 灵药圃 herb / 问剑台 duel / 云海渡口 dock) + 通用出口标识
 * 由 world.js 引入: import { TOWNS, exitMarker, mkCtx } from './world_towns.js'
 * 每个场景: { info: sceneInfo 字段(含 h/walk), build(scene, W) -> { update(dt,t) } }
 * W = world.js 传入的共享工具 { glowTexture, puffTexture, skyDome, rockCone, batchStatic, mergeGeos, plaqueTexture }
 * 约定: 玩家出生朝 -z (spawnYaw = PI), npc yaw = atan2(dx,dz) (朝 +z 为 0)。 */
const PI = Math.PI, TAU = PI * 2;
const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
const smooth = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); };
const lerp = (a, b, t) => a + (b - a) * t;
const face = (x, z, tx, tz) => Math.atan2(tx - x, tz - z);
const segDist = (px, pz, ax, az, bx, bz) => { const dx = bx - ax, dz = bz - az, t = clamp(((px - ax) * dx + (pz - az) * dz) / (dx * dx + dz * dz), 0, 1); return Math.hypot(px - ax - dx * t, pz - az - dz * t); };
const polyDist = (px, pz, P) => { let d = 1e9; for (let i = 0; i < P.length - 1; i++) d = Math.min(d, segDist(px, pz, P[i][0], P[i][1], P[i + 1][0], P[i + 1][1])); return d; };

/* ---------- 构建上下文: 材质缓存 / 网格速写 / 动画表 ---------- */
export function mkCtx(scene, W, seed) {
  const T = window.THREE, QY = window.QY;
  let s = seed; const rnd = () => { s = (s * 16807) % 2147483647; return (s - 1) / 2147483646; }, rr = (a, b) => a + rnd() * (b - a);
  const cache = {};
  const M = (c, o) => { const k = c + (o ? JSON.stringify(o) : ''); return cache[k] || (cache[k] = new T.MeshStandardMaterial(Object.assign({ color: c, roughness: .9, metalness: 0 }, o || {}))); };
  const B = (c, o) => { const k = 'b' + c + (o ? JSON.stringify(o) : ''); return cache[k] || (cache[k] = new T.MeshBasicMaterial(Object.assign({ color: c }, o || {}))); };
  const put = (g, geo, mat, x, y, z, o) => {
    const m = new T.Mesh(geo, mat); m.position.set(x, y, z);
    if (o) { if (o.ry) m.rotation.y = o.ry; if (o.rx) m.rotation.x = o.rx; if (o.rz) m.rotation.z = o.rz; if (o.s) m.scale.set(o.s[0], o.s[1], o.s[2]); }
    m.castShadow = !(o && o.ns); m.receiveShadow = true; g.add(m); return m;
  };
  const box = (g, w, h, d, mat, x, y, z, o) => put(g, new T.BoxGeometry(w, h, d), mat, x, y, z, o);
  const cyl = (g, rt, rb, h, mat, x, y, z, o, seg) => put(g, new T.CylinderGeometry(rt, rb, h, seg || 8), mat, x, y, z, o);
  const sph = (g, r, mat, x, y, z, o, ws, hs) => put(g, new T.SphereGeometry(r, ws || 8, hs || 6), mat, x, y, z, o);
  const col = (x, z, r, y0, y1) => QY.colliders.push({ x, z, r, y0, y1 });
  const lamps = [], anim = [], drift = [];
  const glowT = W.glowTexture('rgba(255,255,255,1)', 'rgba(255,255,255,0)');
  const glow = (g, x, y, z, size, color, op) => {
    const sp = new T.Sprite(new T.SpriteMaterial({ map: glowT, color, blending: T.AdditiveBlending, depthWrite: false, transparent: true, opacity: op == null ? .8 : op }));
    sp.scale.setScalar(size); sp.position.set(x, y, z); g.add(sp); lamps.push(sp); return sp;
  };
  const C = { T, QY, W, scene, rnd, rr, M, B, put, box, cyl, sph, col, lamps, anim, drift, glow, glowT, seed };
  C.sky = (stops, sunPos, sunCol) => {
    const cols = stops.map(([y, c]) => [y, new T.Color(c)]), out = new T.Color();
    W.skyDome(scene, 600, (y, c) => {
      if (y <= cols[0][0]) { c.copy(cols[0][1]); return; }
      for (let i = 1; i < cols.length; i++) if (y <= cols[i][0]) { c.copy(cols[i - 1][1]).lerp(cols[i][1], (y - cols[i - 1][0]) / (cols[i][0] - cols[i - 1][0])); return; }
      c.copy(cols[cols.length - 1][1]);
    });
    if (sunPos) { const sp = new T.Sprite(new T.SpriteMaterial({ map: W.glowTexture('rgba(255,244,214,1)', 'rgba(255,230,190,0)'), color: sunCol || 0xffffff, blending: T.AdditiveBlending, depthWrite: false, transparent: true, fog: false })); sp.scale.setScalar(300); sp.position.set(sunPos[0], sunPos[1], sunPos[2]); scene.add(sp); }
  };
  C.terrain = (hfn, colfn, half, res, cx, cz) => {
    const geo = new T.PlaneGeometry(half * 2, half * 2, res, res); geo.rotateX(-PI / 2); geo.translate(cx || 0, 0, cz || 0);
    const pos = geo.attributes.position, cols = new Float32Array(pos.count * 3), c = new T.Color();
    for (let i = 0; i < pos.count; i++) { const x = pos.getX(i), z = pos.getZ(i), h = hfn(x, z); pos.setY(i, h); colfn(x, z, h, c); cols.set([c.r, c.g, c.b], i * 3); }
    geo.setAttribute('color', new T.BufferAttribute(cols, 3)); geo.computeVertexNormals();
    const m = new T.Mesh(geo, new T.MeshStandardMaterial({ vertexColors: true, flatShading: true, roughness: 1 })); m.receiveShadow = true; m.userData.keep = true; scene.add(m); return m;
  };
  // 远山剪影(多层, 靠雾色渐隐): 噪声峭壁(地层台阶 + 竖向沟槽 + 明暗带), 每层合并为一次绘制; 无贴图的 Basic 材质(顶点色), 随雾渐隐
  C.ridges = (layers) => layers.forEach((Ly, li) => {
    const L = W.L, base = new T.Color(Ly.color), geos = [];
    const tint = (t, ny, y) => { const k = .82 + .34 * t + .1 * Math.sin(y * .5 + li) + (ny > .5 ? .08 : 0); return new T.Color(base.r * k, base.g * k, base.b * k); };
    for (let i = 0; i < Ly.n; i++) {
      const a = (Ly.a0 || 0) + (i + rnd() * .6) / Ly.n * ((Ly.a1 == null ? TAU : Ly.a1) - (Ly.a0 || 0)), r = rr(Ly.r0, Ly.r1), h = rr(Ly.h0, Ly.h1), w = rr(Ly.w0, Ly.w1);
      const rot = rnd() * 3, sz = rr(.7, 1.3), q = L.mkRng(seed * 100 + li * 40 + i + 1);       // 与旧版同样消耗 6 次场景随机数, 保持后续(含碰撞体)布局不变
      const g = L.crag({ h, rb: w * .95, rt: q.rr(1.2, 3.4), seg: r > 230 ? 8 : 10, rings: r > 230 ? 9 : 11, seed: seed * 100 + li * 40 + i, amp: .34, steps: .2, cap: 'peak', tint, prof: q.rr(1.15, 1.6), ledges: 5 });
      g.scale(1, 1, sz); geos.push(L.place(g, Math.cos(a) * r, Ly.y, Math.sin(a) * r, rot * 2));
    }
    const m = new T.Mesh(L.merge(geos), new T.MeshBasicMaterial({ vertexColors: true })); m.userData.keep = true; m.userData.noOutline = true; scene.add(m);
  });
  // 云带: 单次绘制的 billboard 云团(顶亮底暗), 慢速绕场景旋转(fog:false)
  C.clouds = (n, r0, r1, y0, y1, w0, w1, color, op0, op1, flat) => {
    const items = [];
    for (let i = 0; i < n; i++) {
      const a = rnd() * TAU, r = r0 + Math.sqrt(rnd()) * (r1 - r0), w = rr(w0, w1), cc = new T.Color(Array.isArray(color) ? color[i % color.length] : color);
      items.push({ a, r, y: rr(y0, y1), sx: w, sy: w * (flat || .3), c: [cc.r, cc.g, cc.b], op: rr(op0, op1), sp: rr(.003, .01) * (rnd() < .5 ? 1 : -1) * .12 });
    }
    const lay = W.L.puffLayer(items, -3); scene.add(lay.mesh); anim.push((dt, t) => { lay.uniforms.uT.value = t; });
  };
  // 悬挂灯笼
  C.lantern = (g, x, y, z, s, color) => { const m = sph(g, .45 * s, B(color || 0xe0452e), x, y, z, { ns: true, s: [1, 1.25, 1] }, 10, 8); cyl(g, .3 * s, .3 * s, .1, B(0x2b2a28), x, y + .6 * s, z, { ns: true }, 6); cyl(g, .3 * s, .3 * s, .1, B(0x2b2a28), x, y - .6 * s, z, { ns: true }, 6); return m; };
  // 双坡屋面(棱柱山墙 + 瓦面): 脊线沿 x, g 内局部坐标
  C.gable = (g, tile, trim, cx, cy, cz, len, span, rise, over, ry) => {
    const R = new T.Group(); R.position.set(cx, cy, cz); R.rotation.y = ry || 0; g.add(R);
    const hs = span / 2 + (over || .6), L = Math.hypot(hs, rise), ang = Math.atan2(rise, hs);
    [-1, 1].forEach(sd => { const m = box(R, len + (over || .6) * 2, .24, L, tile, 0, rise / 2 + .1, sd * hs / 2); m.rotation.x = sd * ang; });
    box(R, len + (over || .6) * 2 + .3, .3, .45, trim, 0, rise + .22, 0, { ns: true });
    const sh = new T.Shape(); sh.moveTo(-span / 2, 0); sh.lineTo(span / 2, 0); sh.lineTo(0, rise); sh.closePath();
    [-1, 1].forEach(sd => { const geo = new T.ExtrudeGeometry(sh, { depth: .2, bevelEnabled: false }); geo.rotateY(PI / 2); const m = new T.Mesh(geo, trim); m.position.set(sd * (len / 2) - (sd > 0 ? .2 : 0), 0, 0); m.castShadow = true; R.add(m); });
    return R;
  };
  return C;
}

/* ---------- 贴图 ---------- */
function canvasTex(w, h, fn) { const c = document.createElement('canvas'); c.width = w; c.height = h; const g = c.getContext('2d'); fn(g, w, h); const t = new THREE.CanvasTexture(c); t.encoding = THREE.sRGBEncoding; t.anisotropy = 4; return t; }
const FONT = 'KaiTi, STKaiti, "Noto Serif SC", serif';
function textTex(cols, w, h, bg, fg, edge) {   // cols: 竖排文字列(自右向左)
  return canvasTex(w, h, (g) => {
    g.fillStyle = bg; g.fillRect(0, 0, w, h);
    if (edge) { g.strokeStyle = edge; g.lineWidth = 8; g.strokeRect(8, 8, w - 16, h - 16); }
    g.fillStyle = fg; g.textAlign = 'center'; g.textBaseline = 'middle';
    const n = cols.length, cw = (w - 40) / n;
    cols.forEach((s, i) => { const chars = [...s], fs = Math.min(cw * .8, (h - 80) / chars.length); g.font = `bold ${fs}px ${FONT}`; chars.forEach((ch, k) => g.fillText(ch, w - 20 - cw * (i + .5), 50 + (h - 100) * (k + .5) / chars.length)); });
  });
}
function plankTex(base, line, w, h, vertical) {
  return canvasTex(256, 256, (g) => {
    g.fillStyle = base; g.fillRect(0, 0, 256, 256);
    for (let i = 0; i < 400; i++) { const v = Math.random() * 40 - 20; g.fillStyle = `rgba(${v > 0 ? 255 : 0},${v > 0 ? 220 : 0},${v > 0 ? 180 : 0},${Math.abs(v) / 260})`; g.fillRect(Math.random() * 256, Math.random() * 256, 30 + Math.random() * 60, 2); }
    g.strokeStyle = line; g.lineWidth = 3; for (let i = 0; i <= 256; i += 64) { g.beginPath(); if (vertical) { g.moveTo(i, 0); g.lineTo(i, 256); } else { g.moveTo(0, i); g.lineTo(256, i); } g.stroke(); }
    g.lineWidth = 2; for (let i = 0; i < 6; i++) { const y = Math.random() * 256; g.beginPath(); g.moveTo(0, y); g.lineTo(256, y + (Math.random() - .5) * 8); g.strokeStyle = 'rgba(40,20,10,.15)'; g.stroke(); }
  });
}
function paveTex(base, line, grid) {
  return canvasTex(256, 256, (g) => {
    g.fillStyle = base; g.fillRect(0, 0, 256, 256);
    for (let i = 0; i < 1400; i++) { const v = 100 + Math.random() * 80; g.fillStyle = `rgba(${v},${v},${v},.1)`; g.fillRect(Math.random() * 256, Math.random() * 256, 3 + Math.random() * 4, 3); }
    g.strokeStyle = line; g.lineWidth = 3; const st = 256 / grid; for (let i = 0; i <= 256; i += st) { g.beginPath(); g.moveTo(i, 0); g.lineTo(i, 256); g.moveTo(0, i); g.lineTo(256, i); g.stroke(); }
  });
}
const repeatTex = (t, rx, ry) => { const c = t.clone(); c.needsUpdate = true; c.wrapS = c.wrapT = THREE.RepeatWrapping; c.repeat.set(rx, ry); return c; };

/* ---------- 出口标识: 灯笼门 + 光柱 + 地面光环 ---------- */
export function exitMarker(C, x, y, z, r, yaw, label, tint, opt) {
  const { T, scene, M, B, box, cyl, sph } = C, g = new T.Group(); g.position.set(x, y, z); g.rotation.y = yaw || 0; scene.add(g);
  const red = M(0xa8372f), dark = M(0x2b3038), gold = M(0xd4b060, { metalness: .4, roughness: .5 });
  if (!(opt && opt.nogate)) {
    const hw = r + .9;
    [-1, 1].forEach(s => { cyl(g, .26, .32, 5.4, red, s * hw, 2.7, 0, null, 10); box(g, .9, .35, .9, dark, s * hw, .17, 0); C.lantern(g, s * (hw - 1.1), 3.6, 0, 1, 0xe0452e); C.glow(g, s * (hw - 1.1), 3.6, 0, 3, 0xff9060, .55); });
    box(g, hw * 2 + 1.6, .5, .7, dark, 0, 5.5, 0); box(g, hw * 2 + 2.6, .3, 1.3, red, 0, 6.0, 0); box(g, hw * 2, .3, .55, red, 0, 4.7, 0);
    const pl = new T.Mesh(new T.PlaneGeometry(2.6, .9), new T.MeshBasicMaterial({ map: C.W.plaqueTexture(label || '出口') })); pl.position.set(0, 5.1, .4); g.add(pl);
  }
  const ring = new T.Mesh(new T.RingGeometry(r - .14, r, 48).rotateX(-PI / 2), new T.MeshBasicMaterial({ color: tint || 0x9fe8ff, transparent: true, opacity: .8, depthWrite: false })); ring.position.y = .09; ring.userData.keep = true; ring.renderOrder = 2; g.add(ring);
  const disc = new T.Mesh(new T.CircleGeometry(r - .14, 40).rotateX(-PI / 2), new T.MeshBasicMaterial({ color: tint || 0x9fe8ff, transparent: true, opacity: .16, depthWrite: false })); disc.position.y = .08; disc.userData.keep = true; disc.renderOrder = 2; g.add(disc);
  const pil = new T.Mesh(new T.CylinderGeometry(r * .5, r * .62, 15, 20, 1, true), new T.MeshBasicMaterial({ color: tint || 0x9fe8ff, transparent: true, opacity: .12, depthWrite: false, side: T.DoubleSide, blending: T.AdditiveBlending, fog: false })); pil.position.y = 7.5; pil.userData.keep = true; pil.renderOrder = 3; g.add(pil);
  const gl = C.glow(g, 0, 1.2, 0, r * 2.6, tint || 0x9fe8ff, .5);
  C.anim.push((dt, t) => { pil.material.opacity = .11 + Math.sin(t * 2.2) * .04; ring.material.opacity = .65 + Math.sin(t * 3) * .2; });
  return g;
}

const BASE = { town: true, airOnly: false };
const NOCOL = [];

/* =========================================================================================
 * 传功殿 (hall): 大殿内景(剖开屋面, 方便俯视), 44 x 45 米
 * ========================================================================================= */
const hallRoom = (x, z) => Math.abs(x) < 22 && z > -26.4 && z < 18.4;
const st = (z, z0) => smooth(z0 + .3, z0 - .3, z);
function hallH(x, z) { if (!hallRoom(x, z)) return -.6; return (.45 * st(z, -18) + .45 * st(z, -20.2)) * (1 - smooth(12.7, 13.3, Math.abs(x))); }
function buildHall(scene, W) {
  const C = mkCtx(scene, W, 777), { T, M, B, box, cyl, sph, col, glow, rr, rnd } = C, QY = C.QY;
  C.sky([[0, 0xe6b27a], [.12, 0xc58a6e], [.4, 0x6a5878], [1, 0x2e3158]], [-200, 90, -420], 0xffd8a0);
  C.ridges([{ n: 18, r0: 200, r1: 280, h0: 60, h1: 120, w0: 30, w1: 55, y: -40, color: 0x7c6a7e }, { n: 16, r0: 120, r1: 170, h0: 30, h1: 70, w0: 22, w1: 36, y: -24, color: 0x5d5266 }]);
  C.clouds(22, 40, 200, -26, -16, 90, 170, [0xf0c8a0, 0xe0b090], .5, .85);
  const wood = M(0x5a3a28), woodD = M(0x3d2a20), red = M(0x7a261e), plaster = M(0xe6dcc4), stone = M(0x8c8a84, { flatShading: true }), dstone = M(0x5c5a58, { flatShading: true }), gold = M(0xd4b060, { metalness: .4, roughness: .5 }), tile = M(0x39474b, { flatShading: true });
  C.terrain(hallH, (x, z, h, c) => { if (hallRoom(x, z)) c.setRGB(.42, .3, .2); else c.setRGB(.4, .42, .4).multiplyScalar(.9 + (Math.sin(x * .7) * Math.cos(z * .6)) * .1); }, 62, 50, 0, -4);
  // 地板与红毯
  const floorT = plankTex('#8a5e3c', 'rgba(40,22,12,.6)', 0, 0, true), fm = new T.MeshStandardMaterial({ map: repeatTex(floorT, 14, 14), roughness: .85 });
  const fl = new T.Mesh(new T.PlaneGeometry(44, 44.8).rotateX(-PI / 2), fm); fl.position.set(0, .02, -4); fl.receiveShadow = true; scene.add(fl);
  box(scene, 4.6, .05, 36, M(0x9a2c28), 0, .06, -.5, { ns: true }); box(scene, 5.0, .04, 36.4, gold, 0, .05, -.5, { ns: true });
  // 讲坛 (两级)
  box(scene, 26, .45, 8.6, stone, 0, .225, -22.1); box(scene, 26, .45, 6.4, dstone, 0, .675, -23.2); box(scene, 26.4, .1, 8.8, gold, 0, .45, -22.1, { ns: true }).scale.y = .3;
  // 外墙与木构
  const wallZ0 = -26.4, wallZ1 = 18.4;
  const wallBay = [-26, -20.5, -15, -9.5, -4, 1.5, 7, 12.5, 18];
  [-1, 1].forEach(sd => {
    const wx = sd * 22;
    box(scene, .8, 9.2, 45, plaster, wx, 4.6, -4); box(scene, 1.1, .5, 45.4, woodD, wx, .3, -4); box(scene, 1.1, .5, 45.4, red, wx, 9.2, -4);
    box(scene, 1.0, .35, 45, wood, wx - sd * .1, 3.6, -4);
    wallBay.forEach(z => { box(scene, 1.0, 9.2, .8, red, wx - sd * .1, 4.6, z); });
    for (let i = 0; i < 8; i++) { const zc = (wallBay[i] + wallBay[i + 1]) / 2, wi = i === 0 || i === 7 ? 4.6 : 3.4;
      box(scene, .1, 2.0, wi, B(0xffe2a8), wx - sd * .55, 7.9, zc, { ns: true }); [-1, 0, 1].forEach(k => box(scene, .14, 2.1, .1, woodD, wx - sd * .6, 7.9, zc + k * wi / 3.1, { ns: true })); box(scene, .14, .1, wi, woodD, wx - sd * .6, 7.9, zc, { ns: true });
      if (i === 0 || i === 7) { box(scene, .1, 2.6, wi - .8, B(0xffe2a8), wx - sd * .55, 5.2, zc, { ns: true }); } }
    for (let z = -26; z <= 18; z += 3.2) col(wx + sd * .4, z, 1.5, 0, 10);
  });
  box(scene, 45, 9.2, .8, plaster, 0, 4.6, wallZ0 - .4); box(scene, 45.4, .5, 1.1, red, 0, 9.2, wallZ0 - .4); box(scene, 45, .5, 1.1, woodD, 0, .3, wallZ0 - .4);
  [-22, -14, -7, 7, 14, 22].forEach(x => box(scene, .8, 9.2, 1.0, red, x, 4.6, wallZ0 - .2));
  for (let x = -24; x <= 24; x += 3.2) col(x, wallZ0 - .8, 1.5, 0, 10);
  // 前檐矮墙 + 门口
  [[-13.1, 17.8], [13.1, 17.8]].forEach(([cx]) => { box(scene, 17.8, 1.2, .6, plaster, cx, .6, 18.2); box(scene, 18, .2, .8, tile, cx, 1.3, 18.2); });
  [-21.6, -10, 10, 21.6].forEach(x => { cyl(scene, .5, .56, 9.2, red, x, 4.6, 18.2, null, 12); box(scene, 1.5, .5, 1.5, tile, x, 9.4, 18.2); });
  for (let x = -22; x <= -4; x += 3.6) { col(x, 19.3, 1.2, 0, 3); col(-x, 19.3, 1.2, 0, 3); }
  // 梁柱: 中排柱
  const PZ = [-21, -13, -5, 3, 11];
  PZ.forEach(z => [-10, 10].forEach(x => {
    const y = hallH(x, z);
    cyl(scene, .5, .58, 9, red, x, y + 4.5, z, null, 14); cyl(scene, .8, .9, .5, dstone, x, y + .25, z, null, 12);
    box(scene, 1.5, .4, 1.5, wood, x, y + 9.1, z); box(scene, 2.4, .3, .6, woodD, x, y + 9.45, z, { ns: true }); box(scene, .6, .3, 2.4, woodD, x, y + 9.45, z, { ns: true });
    col(x, z, .75, y, y + 9.5);
  }));
  // 屋架骨架: 横梁 / 脊檩 / 椽
  const beamY = 9.5;
  PZ.concat([-25.6, 17.6]).forEach(z => { box(scene, 44, .55, .6, wood, 0, beamY, z); [-10, 10].forEach(x => 0); cyl(scene, .22, .26, 3, wood, 0, beamY + 1.7, z, null, 8); });
  [-21.6, -10, 10, 21.6].forEach(x => box(scene, .5, .6, 44, wood, x, beamY + .05, -4));
  box(scene, .6, .5, 44.4, woodD, 0, 12.6, -4); box(scene, .4, .4, 44.4, wood, -11, 11.1, -4); box(scene, .4, .4, 44.4, wood, 11, 11.1, -4);
  const rl = Math.hypot(22, 3.2), ra = Math.atan2(3.2, 22);
  for (let z = -26; z <= 18; z += 2.2) [-1, 1].forEach(sd => box(scene, rl, .3, .32, wood, sd * 11, 11.1, z, { rz: -sd * ra, ns: true }));
  // 讲坛上方保留瓦顶
  [-1, 1].forEach(sd => { box(scene, rl + .6, .3, 9.4, tile, sd * 11, 11.35, -22.2, { rz: -sd * ra }); box(scene, rl + .8, .4, .5, red, sd * 11, 11.1, -17.3, { rz: -sd * ra, ns: true }); });
  box(scene, 1.4, .45, 9.6, gold, 0, 12.85, -22.2, { ns: true });
  // 讲坛: 三碑
  const tabs = [[-9, -24.5, 2.6, 5.2, ['青云剑诀'], 0x8fe0ff], [0, -25.1, 3.8, 6.8, ['传功殿'], 0xffd890], [9, -24.5, 2.6, 5.2, ['观微诀'], 0x8fe0ff]];
  tabs.forEach(([x, z, w, h, cols, tint], i) => {
    box(scene, w + .8, .5, 1.5, dstone, x, .9 + .25, z); box(scene, w, h, .55, M(0x3a3e46, { flatShading: true }), x, 1.15 + h / 2, z);
    const pl = new T.Mesh(new T.PlaneGeometry(w - .35, h - .4), new T.MeshBasicMaterial({ map: textTex(cols, 128 * Math.max(1, cols.length), 256, '#2a2f3a', '#' + tint.toString(16).padStart(6, '0'), '#' + tint.toString(16).padStart(6, '0')) })); pl.position.set(x, 1.15 + h / 2, z + .29); scene.add(pl);
    col(x, z, w * .5 + .2, .9, .9 + h + 1); glow(scene, x, 1.15 + h / 2, z + 1, w * 2.4, tint, .22);
  });
  // 墙上悬挂条幅
  [[-15.5, 'ink'], [15.5, 'ink']].forEach(([x]) => { const pl = new T.Mesh(new T.PlaneGeometry(1.8, 5.4), new T.MeshBasicMaterial({ map: textTex([x < 0 ? '云开见剑' : '心定功成'], 128, 384, '#e8dcc0', '#2a2018', '#6a4a30') })); pl.position.set(x, 5.4, wallZ0 + .1); scene.add(pl); box(scene, 2.2, .2, .2, woodD, x, 8.2, wallZ0 + .1, { ns: true }); });
  // 书架(两侧) + 梯
  const bookCols = [0x7a3a2e, 0x3d5a6e, 0x8a7a4a, 0x4a5e48, 0x5a4660, 0xb09a78, 0xa89060];
  const shelf = (x, z, sd, len) => {
    const g = new T.Group(); g.position.set(x, 0, z); scene.add(g);
    box(g, 1.5, .4, len, woodD, 0, .2, 0); box(g, 1.5, .3, len, wood, 0, 6.7, 0);
    [-1, 1].forEach(e => box(g, 1.5, 6.6, .25, wood, 0, 3.3, e * (len / 2 - .12)));
    box(g, .12, 6.4, len, woodD, sd * .7, 3.2, 0, { ns: true });
    for (let L = 0; L < 5; L++) {
      const y = .55 + L * 1.28; box(g, 1.5, .12, len - .3, wood, 0, y, 0, { ns: true });
      let p = -len / 2 + .3; while (p < len / 2 - .6) { const w = rr(.3, .9), h = rr(.62, 1.0); if (rnd() < .12) { p += rr(.2, .6); continue; } box(g, 1.0, h, w, M(bookCols[(rnd() * bookCols.length) | 0]), -sd * .1, y + h / 2 + .06, p + w / 2, { ns: true }); p += w + .04; }
    }
    return g;
  };
  [-1, 1].forEach(sd => [-13.4, -6.9, -.4, 6.1].forEach(z => shelf(sd * 20.75, z, sd, 6.2)));
  [-15, 15].forEach(x => shelf(x, wallZ0 + .9, 1, 8).rotation.y = PI / 2);
  box(scene, .25, 7.4, .12, wood, -19.6, 3.7, 3.0, { rz: .08 }); box(scene, .25, 7.4, .12, wood, -19.6, 3.7, 3.7, { rz: .08 });
  [1, 2, 3].forEach(k => box(scene, .18, .1, .8, wood, -19.6, 1.2 * k + .2, 3.35, { ns: true }));
  // 蒲团与矮几
  [-12, -8.5, -5, -1.5].forEach((z, ri) => [-7.8, -4.6, 4.6, 7.8].forEach((x, ci) => {
    cyl(scene, .78, .85, .22, M((ri + ci) % 2 ? 0xc9a03a : 0xa8372f), x, .13, z, { ns: true }, 14); cyl(scene, .5, .5, .06, M(0xe8d090), x, .26, z, { ns: true }, 12);
  }));
  [[-14, -14.5], [14, -14.5]].forEach(([x, z]) => { box(scene, 2.6, .12, 1.3, wood, x, .85, z); [-1, 1].forEach(a => [-1, 1].forEach(b => box(scene, .14, .8, .14, woodD, x + a * 1.1, .4, z + b * .5, { ns: true }))); box(scene, .7, .08, .5, M(0xe8dcc0), x - .5, .93, z, { ns: true }); col(x, z, 1.5, 0, 1); });
  // 香炉 + 青烟
  { const bz = -14.8, bronze = M(0x7a5a2e, { metalness: .6, roughness: .45, flatShading: true }); box(scene, 2.2, .4, 2.2, dstone, 0, .2, bz); cyl(scene, 1.0, .7, 1.1, bronze, 0, .95, bz, null, 12); cyl(scene, .9, .9, .08, B(0x3a1a10), 0, 1.5, bz, { ns: true }, 12); [0, 1, 2].forEach(k => { const a = k * 2.1; cyl(scene, .12, .14, .5, bronze, Math.cos(a) * .6, .5, bz + Math.sin(a) * .6, { ns: true }, 6); }); col(0, bz, 1.2, 0, 2);
    for (let k = 0; k < 4; k++) { const sp = new T.Sprite(new T.SpriteMaterial({ map: C.glowT, color: 0xcfd8e0, transparent: true, depthWrite: false, opacity: .3 })); sp.scale.setScalar(1.2); scene.add(sp); C.anim.push((dt, t) => { const u = (t * .3 + k / 4) % 1; sp.position.set(Math.sin(u * 7 + k) * .4, 1.8 + u * 5, bz); sp.scale.setScalar(1 + u * 2.2); sp.material.opacity = .3 * (1 - u); }); } }
  // 灯: 吊灯笼 + 灯树
  PZ.forEach((z, i) => [-16, -5, 5, 16].forEach((x, k) => { if ((i + k) % 2 === 0 || i === 2) { C.lantern(scene, x, 7.6, z, 1.1, 0xe0452e); box(scene, .03, 1.9, .03, woodD, x, 8.8, z, { ns: true }); if ((i + k) % 4 === 0) glow(scene, x, 7.6, z, 4.2, 0xff9a50, .55); } }));
  [-12.5, 12.5].forEach(x => { const z = -17; cyl(scene, .1, .18, 3.2, M(0x2b2a28), x, 1.6, z, null, 6); cyl(scene, .8, .5, .3, M(0x2b2a28), x, 3.2, z, null, 8); sph(scene, .35, B(0xffc060), x, 3.6, z, { ns: true }); glow(scene, x, 3.7, z, 5, 0xffa040, .7); col(x, z, .5, 0, 3.5); });
  const flick = glow(scene, 0, 5, -23, 12, 0xffb860, .3);
  C.anim.push((dt, t) => { flick.scale.setScalar(12 * (1 + Math.sin(t * 1.9) * .05)); });
  // 暖光
  const L1 = new T.PointLight(0xffa860, .5, 34); L1.position.set(0, 6.5, -16); scene.add(L1); const L2 = new T.PointLight(0xffb878, .4, 30); L2.position.set(0, 6.5, 6); scene.add(L2);
  // 出口: 前檐灯笼门
  exitMarker(C, 0, 0, 16.2, 2.4, 0, '出殿', 0xffd890);
  [-1, 1].forEach(sd => { const g = new T.Group(); g.position.set(sd * 16.5, 0, 16); scene.add(g); cyl(g, .35, .45, 1, dstone, 0, .5, 0, null, 8); cyl(g, .55, .35, .8, M(0x7a5a2e, { metalness: .5 }), 0, 1.4, 0, null, 10); col(sd * 16.5, 16, .8, 0, 2); });
  W.batchStatic(scene);
  return { update(dt, t) { C.anim.forEach(f => f(dt, t)); C.drift.forEach(c => { c.userData.a += c.userData.sp * dt * .12; c.position.x = Math.cos(c.userData.a) * c.userData.r; c.position.z = Math.sin(c.userData.a) * c.userData.r; }); } };
}

/* =========================================================================================
 * 静心院 (quiet): 圆形竹林小院, 池塘 + 拱桥, 竹屋
 * ========================================================================================= */
const POND = { x: 10, z: -3, r: 9.6 };
const inGrove = (x, z) => (x < -17 && z < 9) || (z < -23 && x < 15);
const HUT = { x0: -12.8, x1: -1.8, z0: -21.8, z1: -14.6 };
const inHut = (x, z) => x > HUT.x0 - .6 && x < HUT.x1 + .6 && z > HUT.z0 - .6 && z < HUT.z1 + .3;
const bridgeStrip = (x, z) => Math.abs(z - POND.z) < 1.35 && x > 0.2 && x < 19.8;
const bridgeY = x => 1.7 * Math.sin(PI * clamp((x - 1) / 18, 0, 1)) ** .8;
function quietH(x, z) {
  const r = Math.hypot(x, z), dp = Math.hypot(x - POND.x, z - POND.z);
  let h = Math.sin(x * .3) * Math.cos(z * .27) * .1 * smooth(8, 15, r);
  h -= 1.5 * (1 - smooth(POND.r - 2.2, POND.r + .2, dp));
  if (bridgeStrip(x, z) && x > 1 && x < 19) h = Math.max(h, bridgeY(x));
  h -= smooth(30, 38, r) * 6;
  return h;
}
function quietWalk(x, z) {
  const r = Math.hypot(x, z); if (r > 28.2) return false; if (inGrove(x, z) || inHut(x, z)) return false;
  if (Math.hypot(x - POND.x, z - POND.z) < POND.r - .4) return bridgeStrip(x, z);
  if (Math.hypot(x - 23, z - 6) < 0) return false; return true;
}
const QPATH = [[-2, 27], [-2, 16], [-3, 6], [-5, -3], [-7, -12.5]], QPATH2 = [[-3.5, 4], [.5, -3]], QPATH3 = [[19.5, -3], [23, -3], [23, 6]], QPATH4 = [[-2, 16], [9, 22], [10, 26.5]];
function buildQuiet(scene, W) {
  const C = mkCtx(scene, W, 4141), { T, M, B, box, cyl, sph, col, glow, rr, rnd } = C;
  C.sky([[0, 0xe8efe6], [.15, 0xcfe0e4], [.5, 0x9cc0d8], [1, 0x6e9cc6]], [-150, 90, -480], 0xfff4d8);
  C.ridges([{ n: 22, r0: 210, r1: 300, h0: 80, h1: 160, w0: 24, w1: 50, y: -30, color: 0x9fb4b8 }, { n: 20, r0: 140, r1: 190, h0: 40, h1: 90, w0: 20, w1: 38, y: -20, color: 0x82a09a }, { n: 16, r0: 95, r1: 125, h0: 18, h1: 40, w0: 14, w1: 24, y: -14, color: 0x6b8c7c }]);
  C.clouds(26, 30, 220, -9, -2, 70, 140, [0xffffff, 0xeef6f4], .35, .6, .28);
  const stone = M(0xa8a69c, { flatShading: true }), dstone = M(0x6e6c68, { flatShading: true }), white = M(0xf0ece0), tile = M(0x3c4648, { flatShading: true }), wood = M(0x6a4a30), woodD = M(0x4a3426), bam = M(0xc9b86a), red = M(0x8e3228);
  C.terrain(quietH, (x, z, h, c) => {
    c.setRGB(.15, .29, .17); const n = Math.sin(x * .9) * Math.cos(z * .8) * .03; c.r += n; c.g += n * 2;
    const dpath = Math.min(polyDist(x, z, QPATH), polyDist(x, z, QPATH2), polyDist(x, z, QPATH3), polyDist(x, z, QPATH4));
    if (dpath < 1.6) c.lerp(new T.Color(.36, .33, .27), (1 - smooth(1.1, 1.7, dpath)) * .85);
    if (h < -.3) c.lerp(new T.Color(.08, .16, .17), clamp(-h / 1.5, 0, 1));
    if (Math.hypot(x - 23, z - 6) < 4.2) c.lerp(new T.Color(.34, .32, .28), .9);
    if (Math.hypot(x, z) > 29) c.lerp(new T.Color(.12, .22, .14), .6);
    if (inGrove(x, z)) c.lerp(new T.Color(.12, .2, .1), .6);
  }, 52, 104, 0, 0);
  // 池塘水面 + 荷叶
  const wm = new T.Mesh(new T.CircleGeometry(POND.r + .3, 40).rotateX(-PI / 2), new T.MeshStandardMaterial({ color: 0x5f9a98, transparent: true, opacity: .82, roughness: .2, metalness: .3 })); wm.position.set(POND.x, -.35, POND.z); wm.userData.keep = true; wm.renderOrder = 1; scene.add(wm);
  for (let i = 0; i < 18; i++) { const a = rnd() * TAU, d = rr(2, 8), x = POND.x + Math.cos(a) * d, z = POND.z + Math.sin(a) * d; if (bridgeStrip(x, z) || Math.abs(z - POND.z) < 2.2) continue; cyl(scene, rr(.5, .85), rr(.5, .85), .05, M(0x4e8a4a), x, -.3, z, { ns: true }, 9); if (i % 3 === 0) sph(scene, .22, B(0xf2a0b8), x, -.2, z, { ns: true, s: [1, .7, 1] }); }
  const koi = []; for (let k = 0; k < 4; k++) { const f = sph(scene, .32, B(k % 2 ? 0xf08040 : 0xf4f0e8), 0, -.55, 0, { ns: true, s: [1.8, .5, .7] }, 8, 6); f.userData.keep = true; koi.push(f); C.anim.push((dt, t) => { const a = t * (.3 + k * .05) + k * 1.7, d = 4.5 + k * .9; f.position.set(POND.x + Math.cos(a) * d, -.6, POND.z + Math.sin(a) * d * .85); f.rotation.y = -a; }); }
  // 池岸石
  for (let i = 0; i < 24; i++) { const a = i / 24 * TAU + .1, d = POND.r - .1 + rr(0, .6), x = POND.x + Math.cos(a) * d, z = POND.z + Math.sin(a) * d; if (bridgeStrip(x, z) || Math.abs(z - POND.z) < 2.0 && (x < 1.6 || x > 18.4)) continue; const s = rr(.5, 1.1); const m = put0(scene, C, new T.DodecahedronGeometry(s, 0), i % 3 ? dstone : stone, x, -.1 + s * .2, z); m.scale.set(1.2, .8, 1); m.rotation.y = a; }
  // 太湖石
  { const tx = POND.x - 3, tz = POND.z - 11.4, g = new T.Group(); g.position.set(tx, 0, tz); scene.add(g); [[0, 1.2, 0, 1.3, 2.4], [.5, 3.0, .2, .9, 1.7], [-.6, 2.0, .3, .8, 1.4]].forEach(([x, y, z, rx, ry]) => { const m = put0(g, C, new T.IcosahedronGeometry(1, 0), M(0xb8b4a8, { flatShading: true }), x, y, z); m.scale.set(rx, ry, rx * .9); m.rotation.set(.3, x, 0); }); col(tx, tz, 1.8, 0, 5); }
  // 拱桥
  { const g = new T.Group(); scene.add(g), N = 18;
    for (let i = 0; i < N; i++) { const x0 = 1 + i, x1 = x0 + 1, y0 = bridgeY(x0), y1 = bridgeY(x1), len = Math.hypot(1, y1 - y0), ang = Math.atan2(y1 - y0, 1), xm = (x0 + x1) / 2, ym = (y0 + y1) / 2;
      box(g, len + .05, .45, 3.0, i % 2 ? stone : M(0xb4b2a8, { flatShading: true }), xm, ym - .22, POND.z, { rz: ang }); box(g, len + .05, 1.4, 2.6, dstone, xm, ym - 1.0, POND.z, { rz: ang, ns: true });
      [-1, 1].forEach(sd => box(g, len + .05, .22, .3, white, xm, ym + .95, POND.z + sd * 1.35, { rz: ang, ns: true })); }
    for (let i = 0; i <= 18; i += 2) [-1, 1].forEach(sd => { const x = 1 + i, y = bridgeY(x); box(g, .3, 1.0, .3, white, x, y + .5, POND.z + sd * 1.35, { ns: true }); if (i % 6 === 0) sph(g, .22, M(0xd4b060, { metalness: .4 }), x, y + 1.15, POND.z + sd * 1.35, { ns: true }); });
    box(g, 2, .5, 3.4, stone, .3, .2, POND.z); box(g, 2, .5, 3.4, stone, 19.7, .2, POND.z); }
  // 竹屋
  { const g = new T.Group(); scene.add(g), cx = (HUT.x0 + HUT.x1) / 2, cz = (HUT.z0 + HUT.z1) / 2, w = HUT.x1 - HUT.x0, d = HUT.z1 - HUT.z0;
    box(g, w + .8, .7, d + .8, stone, cx, .35, cz); box(g, w, .12, d, wood, cx, .74, cz, { ns: true });
    const wy = .7 + 1.8;
    box(g, w, 3.6, .3, bam, cx, wy, HUT.z0); [-1, 1].forEach(sd => box(g, .3, 3.6, d, bam, cx + sd * w / 2, wy, cz));
    box(g, 3.4, 3.6, .3, bam, HUT.x0 + 1.7, wy, HUT.z1); box(g, 4.2, 3.6, .3, bam, HUT.x1 - 2.1, wy, HUT.z1); box(g, 3.6, .8, .3, bam, cx + .2, wy + 1.4, HUT.z1);
    const doorX = cx + .2; box(g, .5, 3.6, .4, red, doorX - 1.9, wy, HUT.z1); box(g, .5, 3.6, .4, red, doorX + 1.9, wy, HUT.z1);
    [-1, 1].forEach(sd => [0, 1, 2].forEach(k => cyl(g, .14, .16, 3.8, M(0x7a9a4a), HUT.x0 + (sd > 0 ? w : 0) + (sd > 0 ? 0 : 0) + (k - 1) * (w / 2) * .0 + (k * w / 2), wy, HUT.z1, { ns: true }, 6)));
    for (let k = 0; k <= 4; k++) { cyl(g, .16, .18, 3.8, red, HUT.x0 + k * w / 4, wy, HUT.z1 + .1, { ns: true }, 8); cyl(g, .16, .18, 3.8, red, HUT.x0 + k * w / 4, wy, HUT.z0 - .1, { ns: true }, 8); }
    [-1, 1].forEach(sd => box(g, .12, 1.3, 2.0, B(0xf5e6b8), cx + sd * (w / 2 + .17), wy + .3, cz, { ns: true }));
    C.gable(g, tile, woodD, cx, wy + 1.9, cz, w, d, 3.2, 1.2, 0);
    box(g, 6, .2, 2.4, wood, doorX, .82, HUT.z1 + 1.4); [-1, 1].forEach(sd => cyl(g, .12, .12, 2.8, red, doorX + sd * 2.8, 2.1, HUT.z1 + 2.4, { ns: true }, 6)); box(g, 6.3, .2, .3, red, doorX, 3.5, HUT.z1 + 2.4, { ns: true });
    C.lantern(g, doorX - 2.8, 2.7, HUT.z1 + 2.4, .9, 0xf0d070); glow(g, doorX - 2.8, 2.7, HUT.z1 + 2.4, 3.2, 0xffe090, .5);
    glow(g, cx, 2.6, cz + 1, 6, 0xffd890, .35);
    box(g, 1.6, 1, 2.4, M(0x7a5a3a), cx - 3, 1.3, cz - 1.2, { ns: true }); box(g, 2.4, .8, 1.2, M(0xc8b890), cx + 2.2, 1.1, cz - 1.8, { ns: true });
    for (let x = HUT.x0 + .5; x <= HUT.x1 + .3; x += 2.4) { col(x, HUT.z0 + .2, 1.4, 0, 6); col(x, HUT.z1 - .1, 1.4, 0, 6); }
    for (let z = HUT.z0 + 1.6; z < HUT.z1 - 1; z += 2.4) { col(HUT.x0 + .2, z, 1.4, 0, 6); col(HUT.x1 - .2, z, 1.4, 0, 6); } }
  // 石桌凳
  { const tx = -13.2, tz = 6; cyl(scene, 1.3, 1.3, .2, M(0xb0aea4, { flatShading: true }), tx, 1.1, tz, null, 12); cyl(scene, .35, .55, 1.0, dstone, tx, .5, tz, null, 8); col(tx, tz, 1.4, 0, 1.4);
    [[1.9, 0], [-1.9, 0], [0, 1.9], [0, -1.9]].forEach(([a, b]) => { cyl(scene, .42, .5, .55, stone, tx + a, .28, tz + b, null, 8); col(tx + a, tz + b, .5, 0, .6); });
    box(scene, .5, .06, .4, M(0xe8dcc0), tx + .2, 1.23, tz - .2, { ns: true, ry: .4 }); sph(scene, .16, M(0x6e5a48), tx - .4, 1.3, tz + .3, { ns: true }); }
  // 打坐台
  { cyl(scene, 3.4, 3.6, .35, stone, 23, .17, 6, null, 20); cyl(scene, 2.6, 2.6, .08, dstone, 23, .38, 6, { ns: true }, 20); cyl(scene, .9, 1.0, .25, M(0xc9a03a), 23, .5, 6, { ns: true }, 12); }
  // 银杏
  { const g = new T.Group(), tx = -15.5, tz = -6; g.position.set(tx, 0, tz); scene.add(g); cyl(g, .7, 1.1, 5.5, M(0x5a4636), 0, 2.7, 0, null, 8); cyl(g, .3, .5, 3, M(0x5a4636), .6, 6.5, .2, { rz: -.4 }, 6); cyl(g, .3, .4, 3, M(0x5a4636), -.6, 6.3, -.2, { rz: .45 }, 6);
    [[0, 8.5, 0, 3.6], [-2.8, 7.2, .6, 2.6], [2.8, 7.6, -.4, 2.8], [.6, 10.2, .4, 2.4], [-1.2, 9.4, -2.2, 2.2], [1.6, 8.6, 2.4, 2.3]].forEach(([x, y, z, r], i) => { const m = put0(g, C, new T.IcosahedronGeometry(r, 1), M(i % 2 ? 0xe0b43a : 0xd49a2c, { flatShading: true }), x, y, z); m.scale.y = .72; m.castShadow = true; });
    cyl(g, 5.4, 5.4, .03, M(0xe0b43a), 0, .05, 0, { ns: true }, 18); col(tx, tz, 1.1, 0, 10); }
  // 垂柳
  { const g = new T.Group(), tx = POND.x - 8.6, tz = POND.z + 6; g.position.set(tx, 0, tz); scene.add(g); cyl(g, .3, .5, 4, M(0x4a3a2c), 0, 2, 0, null, 6); sph(g, 2.2, M(0x7aa05a, { flatShading: true }), 0, 4.6, 0, { s: [1.4, .7, 1.4] }, 8, 6); for (let k = 0; k < 12; k++) { const a = k / 12 * TAU; box(g, .08, 3.2, .08, M(0x8cb06a), Math.cos(a) * 2.6, 3.0, Math.sin(a) * 2.6, { ns: true }); } col(tx, tz, .7, 0, 5); }
  // 石灯 + 垫脚石
  [[-4.4, 20], [.6, 20], [-1.2, 8.5], [-5.8, -2], [-9.5, -10], [-.4, -11]].forEach(([x, z], i) => { const g = new T.Group(); g.position.set(x, 0, z); scene.add(g); cyl(g, .16, .22, 1.6, stone, 0, .8, 0, null, 6); box(g, .8, .6, .8, dstone, 0, 1.9, 0); const cap = put0(g, C, new T.ConeGeometry(.7, .5, 4), M(0x3c4648), 0, 2.45, 0); cap.rotation.y = PI / 4; sph(g, .17, B(0xffe9b0), 0, 1.9, 0, { ns: true }); if (i < 5) glow(g, 0, 1.9, 0, 2.4, 0xffd890, .75); col(x, z, .4, 0, 3); });
  // 围墙(圆形, 竹林一侧留空) + 月洞门
  const gateA = Math.atan2(27.7, 10.1);
  for (let i = 0; i < 64; i++) { const a = i / 64 * TAU, x = Math.cos(a) * 29.8, z = Math.sin(a) * 29.8; if (inGrove(x * .82, z * .82) || Math.abs(Math.atan2(Math.sin(a - gateA), Math.cos(a - gateA))) < .1) continue;
    box(scene, 2.95, 2.3, .55, white, x, 1.15, z, { ry: -a + PI / 2 }); box(scene, 3.1, .22, .8, tile, x, 2.4, z, { ry: -a + PI / 2, ns: true }); col(x, z, 1.1, 0, 3); }
  { const g = new T.Group(); g.position.set(Math.cos(gateA) * 29.8, 0, Math.sin(gateA) * 29.8); g.rotation.y = PI / 2 - gateA; scene.add(g);
    const ring = put0(g, C, new T.TorusGeometry(2.1, .42, 8, 28), stone, 0, 2.5, 0); box(g, 4.2, 1.2, .6, white, -3.6, .6, 0); box(g, 4.2, 1.2, .6, white, 3.6, .6, 0); box(g, 1.2, 4.7, .6, white, -2.6, 2.35, 0); box(g, 1.2, 4.7, .6, white, 2.6, 2.35, 0); box(g, 6.6, .7, .7, tile, 0, 4.9, 0); box(g, 5.4, 1, .5, white, 0, 4.4, 0, { ns: true });
    const pl = new T.Mesh(new T.PlaneGeometry(1.9, .62), new T.MeshBasicMaterial({ map: W.plaqueTexture('静心') })); pl.position.set(0, 5.6, .36); g.add(pl); [-1, 1].forEach(sd => { col(g.position.x + Math.cos(gateA + PI / 2) * sd * 3.6, g.position.z + Math.sin(gateA + PI / 2) * sd * 3.6, 1.3, 0, 5); }); }
  exitMarker(C, 10.0, 0, 26.2, 2.4, PI / 2 - gateA, '出院', 0xbfffe0, { nogate: true });
  // 竹林(实例化)
  { const stalks = [], leaves = []; let tries = 0;
    while (stalks.length < 330 && tries++ < 8000) { const x = rr(-46, 24), z = rr(-46, 14); if (!inGrove(x, z) || Math.hypot(x, z) > 46) continue; if (x > -17 && z > -23 && !(x < -17)) continue; const y = quietH(x, z); stalks.push([x, y, z, rr(7, 13), rr(0, 6)]); }
    for (let k = 0; k < 26; k++) { const a = rr(.9 * PI, 1.4 * PI), r = rr(26, 33), x = Math.cos(a) * r, z = Math.sin(a) * r; if (quietWalk(x, z)) continue; stalks.push([x, 0, z, rr(7, 12), rr(0, 6)]); }
    const sg = new T.CylinderGeometry(.075, .1, 1, 6), sm = new T.MeshStandardMaterial({ color: 0xffffff, roughness: .8 }), si = new T.InstancedMesh(sg, sm, stalks.length), lg = new T.ConeGeometry(.22, 1.5, 4).translate(0, -.75, 0), lm = new T.MeshStandardMaterial({ color: 0xffffff, roughness: .9, flatShading: true }), li = new T.InstancedMesh(lg, lm, stalks.length * 8);
    const d = new T.Object3D(), cc = new T.Color(); let li_ = 0;
    stalks.forEach(([x, y, z, h, ph], i) => { d.position.set(x, y + h / 2, z); d.rotation.set(Math.sin(ph) * .03, 0, Math.cos(ph) * .03); d.scale.set(1, h, 1); d.updateMatrix(); si.setMatrixAt(i, d.matrix); cc.setHSL(.2 + Math.sin(ph * 3) * .03, .42, .3 + (i % 5) * .02); si.setColorAt(i, cc);
      for (let k = 0; k < 8; k++) { const hh = h - (k >> 1) * 1.3 - .3; d.position.set(x, y + hh, z); d.rotation.set(0, ph + k * 2.3, 1.1 + (k % 3) * .2); d.scale.set(1, 1, 1); d.updateMatrix(); li.setMatrixAt(li_, d.matrix); cc.setHSL(.24 + (k % 3) * .02, .5, .26 + ((i + k) % 4) * .03); li.setColorAt(li_++, cc); } });
    si.frustumCulled = li.frustumCulled = false; si.castShadow = false; li.castShadow = false; scene.add(si, li); }
  // 地面落叶/苔点缀 & 薄雾
  C.clouds(10, 8, 28, 1.5, 4.5, 20, 34, 0xffffff, .12, .22, .2);
  W.batchStatic(scene);
  return { update(dt, t) { C.anim.forEach(f => f(dt, t)); C.drift.forEach(c => { c.userData.a += c.userData.sp * dt * .12; c.position.x = Math.cos(c.userData.a) * c.userData.r; c.position.z = Math.sin(c.userData.a) * c.userData.r; }); C.lamps.forEach((l, i) => { const b = l.userData.b || (l.userData.b = l.scale.x); l.scale.setScalar(b * (1 + Math.sin(t * 2.4 + i) * .05)); }); } };
}
var N, cx, cz, w, d;   // quiet 内部临时变量(避免严格模式下未声明)
function put0(g, C, geo, mat, x, y, z) { const m = new THREE.Mesh(geo, mat); m.position.set(x, y, z); m.castShadow = true; m.receiveShadow = true; g.add(m); return m; }

/* =========================================================================================
 * 灵药圃 (herb): 梯田 / 药棚 / 丹炉 / 溪流水车
 * ========================================================================================= */
const HL = [0, 1.3, 2.6, 3.9, 5.2], HZR = [8, -2, -12, -22], HSX = [0, -14, 14, 0];   // 台层高、台阶所在 z、台阶所在 x
const streamX = z => -27.5 + Math.sin(z * .14) * 1.4;
const BEDS = [[-22, -6, 2.6, 6.6], [6, 22, 2.6, 6.6], [-22, -6, -19.8, -14.2], [6, 22, -19.8, -14.2]];  // [x0,x1,z0,z1]
const inBed = (x, z) => BEDS.some(b => x > b[0] - .3 && x < b[1] + .3 && z > b[2] - .3 && z < b[3] + .3);
function herbBase(z) { let h = 0; HZR.forEach((zr, i) => { h += (HL[i + 1] - HL[i]) * smooth(zr + .5, zr - .5, z); }); return h; }
function herbH(x, z) {
  let h = herbBase(z);
  HZR.forEach((zr, i) => { const ws = 1 - smooth(2.1, 2.6, Math.abs(x - HSX[i])); if (ws > 0 && z > zr - .7 && z < zr + 3.5) { const u = clamp((zr + 3.3 - z) / 3.2, 0, 1), n = 5, k = Math.min(n - 1, Math.floor(u * n)), f = u * n - k, fr = (k + smooth(0, .3, f)) / n; h = lerp(h, Math.max(h, HL[i] + (HL[i + 1] - HL[i]) * fr), ws); } });
  const sx = streamX(z), ds = Math.abs(x - sx);
  if (ds < 3.4 && z > -33) { const inB = [3, -17].some(zb => Math.abs(z - zb) < 1.5 && ds < 3.2); h = inB ? herbBase(z) + .12 : lerp(h, herbBase(z) - 1.0, 1 - smooth(1.7, 2.6, ds)); }
  if (x < -30) h += smooth(-30, -42, x) * -1 * 0 + (-x - 30) * .5; if (x > 31) h += (x - 31) * .45; if (z < -30) h += (-z - 30) * .9;
  if (z > 33) h -= (z - 33) * .6;
  return h;
}
function herbWalk(x, z) {
  if (x < -24.2 || x > 30 || z > 31 || z < -29) return false;
  const sx = streamX(z), ds = Math.abs(x - sx); if (ds < 2.5 && !([3, -17].some(zb => Math.abs(z - zb) < 1.5))) return false;
  if (inBed(x, z)) return false;
  for (let i = 0; i < 4; i++) { if (Math.abs(z - HZR[i]) < .9 && Math.abs(x - HSX[i]) > 1.9) { if (z < HZR[i] + .9 && z > HZR[i] - .9) return false; } }
  return true;
}
function buildHerb(scene, W) {
  const C = mkCtx(scene, W, 9090), { T, M, B, box, cyl, sph, col, glow, rr, rnd } = C, QY = C.QY;
  C.sky([[0, 0xf6ecd0], [.15, 0xd6e6dc], [.5, 0x9cc8e0], [1, 0x6aa0d4]], [-120, 120, -480], 0xfff4cc);
  C.ridges([{ n: 22, r0: 220, r1: 300, h0: 90, h1: 170, w0: 26, w1: 52, y: -30, color: 0xa8c0b0 }, { n: 18, r0: 130, r1: 180, h0: 50, h1: 100, w0: 22, w1: 40, y: -20, color: 0x82a888 }]);
  C.clouds(20, 40, 220, -10, -3, 70, 140, [0xffffff, 0xf4f8ee], .3, .55, .28);
  const stone = M(0x9a9a8c, { flatShading: true }), dstone = M(0x6a6c62, { flatShading: true }), wood = M(0x7a5a38), woodD = M(0x4a3626), thatch = M(0xc8a860, { flatShading: true }), red = M(0x8e3228), soil = M(0x5a3e2c), bronze = M(0x7a5a2e, { metalness: .6, roughness: .45, flatShading: true });
  C.terrain(herbH, (x, z, h, c) => {
    c.setRGB(.19, .34, .12); const n = Math.sin(x * .8 + z * .5) * .03; c.r += n; c.g += n;
    if (herbWalk(x, z) && !inBed(x, z)) c.lerp(new T.Color(.36, .28, .18), .45);
    if (Math.abs(x - streamX(z)) < 3) c.lerp(new T.Color(.16, .2, .17), .7 * (1 - smooth(1.5, 3, Math.abs(x - streamX(z)))));
    if (z < -30 || x < -30 || x > 33) c.lerp(new T.Color(.15, .28, .14), .7);
    if (z < -34) c.lerp(new T.Color(.3, .3, .3), clamp((-z - 34) / 10, 0, 1));
  }, 50, 100, 0, 0);
  // 挡土墙 + 台阶
  HZR.forEach((zr, i) => {
    const lo = HL[i], hi = HL[i + 1], hh = hi - lo, sx = HSX[i];
    [[-34, sx - 2.3], [sx + 2.3, 34]].forEach(([x0, x1]) => { if (x1 - x0 > 0) box(scene, x1 - x0, hh + .3, .9, i % 2 ? stone : M(0xa6a698, { flatShading: true }), (x0 + x1) / 2, lo + hh / 2 - .15 + .08, zr, {}); });
    [-1, 1].forEach(sd => box(scene, .5, hh + .5, 3.4, stone, sx + sd * 2.45, lo + hh / 2 - .1, zr + 1.9));
    for (let k = 0; k < 5; k++) { const top = lo + (k + 1) * hh / 5; box(scene, 4.4, top - lo + .04, .65, k % 2 ? stone : M(0xaaa89a, { flatShading: true }), sx, lo + (top - lo) / 2 - .02, zr + 3.3 - k * .64 - .32); }
    for (let x = -34; x <= 34; x += 5) if (Math.abs(x - sx) > 3.2) box(scene, .5, .35, .5, dstone, x, hi + .15, zr - .2, { ns: true });
    [-1, 1].forEach(sd => { sph(scene, .22, M(0xd4b060, { metalness: .4 }), sx + sd * 2.45, hi + .7, zr + .2, { ns: true }); box(scene, .5, .9, .5, stone, sx + sd * 2.45, hi + .45, zr + .3, { ns: true }); });
  });
  // 药畦(实例化植物)
  const plantSpots = [];
  BEDS.forEach(([x0, x1, z0, z1]) => {
    const lvl = herbBase((z0 + z1) / 2), cx_ = (x0 + x1) / 2, cz_ = (z0 + z1) / 2;
    box(scene, x1 - x0 + .6, .5, z1 - z0 + .6, M(0x8a7a60, { flatShading: true }), cx_, lvl + .25, cz_); box(scene, x1 - x0, .3, z1 - z0, soil, cx_, lvl + .5, cz_, { ns: true });
    for (let x = x0 + .8; x < x1; x += 1.5) for (let z = z0 + .8; z < z1; z += 1.5) plantSpots.push([x + rr(-.2, .2), lvl + .6, z + rr(-.2, .2), (Math.abs(Math.floor(x / 4.5) + Math.floor(z / 2.5)) % 4)]);
    for (let z = z0 + 1.5; z < z1; z += 3) box(scene, x1 - x0, .06, .12, woodD, cx_, lvl + .66, z, { ns: true });
  });
  { const kinds = [0, 1, 2, 3].map(k => plantSpots.filter(p => p[3] === k)), palettes = [[0x4e9a4a, 0x68b058], [0x8a60b0, 0x6a8ad0], [0xe8c040, 0xe07a40], [0xe8e8e8, 0xf0a0b8]];
    const geos = [new T.IcosahedronGeometry(.55, 0), new T.ConeGeometry(.28, 1.3, 5), new T.CylinderGeometry(.5, .08, .3, 7), new T.IcosahedronGeometry(.42, 0)], d = new T.Object3D(), cc = new T.Color();
    kinds.forEach((list, k) => { if (!list.length) return; const im = new T.InstancedMesh(geos[k], new T.MeshStandardMaterial({ color: 0xffffff, roughness: .9, flatShading: true }), list.length); list.forEach((p, i) => { d.position.set(p[0], p[1] + (k === 1 ? .6 : k === 0 ? .35 : k === 2 ? .85 : .35), p[2]); d.rotation.set(0, i, 0); d.scale.setScalar(rr(.8, 1.3)); d.updateMatrix(); im.setMatrixAt(i, d.matrix); cc.setHex(palettes[k][i % 2]); im.setColorAt(i, cc); }); im.frustumCulled = false; scene.add(im);
      if (k === 2 || k === 3) { const stems = new T.InstancedMesh(new T.CylinderGeometry(.04, .05, .8, 4), new T.MeshStandardMaterial({ color: 0x4e8a42 }), list.length); list.forEach((p, i) => { d.position.set(p[0], p[1] + .4, p[2]); d.rotation.set(0, 0, 0); d.scale.set(1, 1, 1); d.updateMatrix(); stems.setMatrixAt(i, d.matrix); }); stems.frustumCulled = false; scene.add(stems); } }); }
  // 溪流: 带状水面 + 瀑布
  { const N2 = 64, pos = [], uv = [], idx = [], z0 = -34, z1 = 34;
    for (let i = 0; i <= N2; i++) { const z = z0 + (z1 - z0) * i / N2, sx = streamX(z), y = herbBase(z) - .18; pos.push(sx - 1.9, y, z, sx + 1.9, y, z); uv.push(0, i * .5, 1, i * .5); if (i) { const a = (i - 1) * 2; idx.push(a, a + 1, a + 2, a + 1, a + 3, a + 2); } }
    const geo = new T.BufferGeometry(); geo.setAttribute('position', new T.Float32BufferAttribute(pos, 3)); geo.setAttribute('uv', new T.Float32BufferAttribute(uv, 2)); geo.setIndex(idx); geo.computeVertexNormals();
    const tex = canvasTex(64, 128, (g, w, h) => { g.fillStyle = '#6fb4c0'; g.fillRect(0, 0, w, h); for (let i = 0; i < 40; i++) { g.fillStyle = `rgba(255,255,255,${.15 + Math.random() * .35})`; g.fillRect(Math.random() * w, Math.random() * h, 2 + Math.random() * 3, 8 + Math.random() * 20); } }); tex.wrapT = tex.wrapS = T.RepeatWrapping;
    const m = new T.Mesh(geo, new T.MeshBasicMaterial({ map: tex, transparent: true, opacity: .85, side: T.DoubleSide, depthWrite: false })); m.userData.keep = true; m.renderOrder = 1; scene.add(m); C.anim.push((dt, t) => { tex.offset.y = -t * .6; });
    const ft = canvasTex(64, 256, (g, w, h) => { g.clearRect(0, 0, w, h); for (let i = 0; i < 60; i++) { g.fillStyle = `rgba(255,255,255,${.3 + Math.random() * .5})`; g.fillRect(Math.random() * w, Math.random() * h, 1 + Math.random() * 3, 30 + Math.random() * 100); } }); ft.wrapT = T.RepeatWrapping;
    const cliff = new T.Mesh(W.rockCone(26, 40, 54, 9, 4, .12, 2, (t, a, c) => { c.setRGB(.42, .44, .42).lerp(new T.Color(.3, .45, .3), smooth(.7, 1, t)); }), new T.MeshStandardMaterial({ vertexColors: true, flatShading: true, roughness: 1, side: T.DoubleSide })); cliff.position.set(-4, 14, -60); scene.add(cliff);
    const fall = new T.Mesh(new T.PlaneGeometry(5, 26), new T.MeshBasicMaterial({ map: ft, transparent: true, opacity: .9, depthWrite: false, side: T.DoubleSide })); fall.position.set(-26.5, 13, -33.4); fall.userData.keep = true; scene.add(fall); C.anim.push((dt, t) => { ft.offset.y = -t * .7; });
    [-1, 1].forEach(sd => { for (let k = 0; k < 7; k++) { const z = -33 + k * 2.4, m = put0(scene, C, new T.DodecahedronGeometry(rr(.8, 1.5), 0), dstone, streamX(z) + sd * rr(2.8, 3.3), herbBase(z) - .4, z); m.scale.y = .7; } });
    glow(scene, -26.5, 1.5, -31, 14, 0xffffff, .35);
    // 木桥 x2
    [3, -17].forEach(zb => { const sx = streamX(zb), y = herbBase(zb) + .12; box(scene, 6.4, .25, 3, wood, sx, y - .1, zb); for (let k = 0; k < 8; k++) box(scene, .06, .27, 3, woodD, sx - 3 + k * .85, y - .09, zb, { ns: true }); [-1, 1].forEach(sd => { box(scene, 6.4, .1, .14, red, sx, y + .85, zb + sd * 1.4, { ns: true }); [-3, 0, 3].forEach(dx => box(scene, .16, .9, .16, red, sx + dx, y + .4, zb + sd * 1.4, { ns: true })); }); }); }
  // 水车(绕 x 轴转) + 水碓棚
  { const wz = -7.4, sx = streamX(wz), by = herbBase(wz), wy = by + 1.9, R = 2.5, g = new T.Group(); g.position.set(sx, wy, wz); g.userData.dyn = true; scene.add(g);
    cyl(g, .22, .22, 3.2, wood, 0, 0, 0, { rz: PI / 2 }, 8);
    for (let side = -1; side <= 1; side += 2) { const rim = put0(g, C, new T.TorusGeometry(R, .1, 5, 22), woodD, side * 1.3, 0, 0); rim.rotation.y = PI / 2; }
    for (let k = 0; k < 10; k++) { const a = k / 10 * TAU; box(g, 2.7, .14, .14, wood, 0, Math.sin(a) * R * .5, Math.cos(a) * R * .5, { rx: -a + PI / 2 }); box(g, 2.8, .12, .75, woodD, 0, Math.sin(a) * R, Math.cos(a) * R, { rx: -a + PI / 2 }); }
    C.anim.push((dt, t) => { g.rotation.x = -t * .45; });
    [-1, 1].forEach(sd => { box(scene, .35, 4.2, .35, wood, sx + sd * 1.7, by + 1.4, wz - 1.3, { rz: sd * .0 }); box(scene, .35, 4.2, .35, wood, sx + sd * 1.7, by + 1.4, wz + 1.3); box(scene, .3, .3, 3.2, wood, sx + sd * 1.7, wy, wz); });
    box(scene, 1.0, .25, 5, wood, sx, wy + 2.2, wz - 4, { rz: 0, rx: .12, ns: true });
    // 小棚
    const hx = sx + 6.6, hz = wz, hy = herbBase(hz); box(scene, 5.6, .4, 5, stone, hx, hy + .2, hz); [-1, 1].forEach(a => [-1, 1].forEach(b => { cyl(scene, .17, .2, 3.4, wood, hx + a * 2.4, hy + 2.1, hz + b * 2.1, null, 6); col(hx + a * 2.4, hz + b * 2.1, .4, hy, hy + 4); }));
    C.gable(scene, thatch, woodD, hx, hy + 3.7, hz, 5.6, 5, 1.8, .7, PI / 2); box(scene, 1.6, .5, .5, wood, hx, hy + .65, hz, { ns: true }); box(scene, 2.4, 1.6, .5, stone, hx, hy + 1.2, hz - .4, { ns: true }); }
  // 丹炉亭 (T2, x=10)
  { const fx = 10, fz = -7.2, fy = HL[2], g = new T.Group(); g.position.set(fx, fy, fz); scene.add(g);
    box(g, 8, .5, 7, stone, 0, .25, 0); box(g, 7.4, .3, 6.4, M(0xb4b2a6, { flatShading: true }), 0, .6, 0, { ns: true });
    [-1, 1].forEach(a => [-1, 1].forEach(b => { cyl(g, .26, .3, 4.6, red, a * 3.4, 3.1, b * 2.9, null, 10); col(fx + a * 3.4, fz + b * 2.9, .45, fy, fy + 5); }));
    box(g, 8, .5, .6, red, 0, 5.4, -2.9); box(g, 8, .5, .6, red, 0, 5.4, 2.9); [-1, 1].forEach(a => box(g, .6, .5, 6.4, red, a * 3.4, 5.4, 0));
    C.gable(g, M(0x4a5a58, { flatShading: true }), woodD, 0, 5.6, 0, 8, 7, 2.6, 1.0, 0);
    cyl(g, 1.4, 1.7, .9, dstone, 0, 1.0, -.2, null, 10); cyl(g, 1.7, 1.2, 1.6, bronze, 0, 2.2, -.2, null, 12); cyl(g, 1.5, 1.5, .08, B(0x4a2a14), 0, 3.0, -.2, { ns: true }, 12);
    [0, 1, 2].forEach(k => { const a = k * 2.09 + .4; cyl(g, .16, .2, .8, bronze, Math.cos(a) * 1.1, 1.35, -.2 + Math.sin(a) * 1.1, { ns: true }, 6); }); [-1, 1].forEach(s => { const r = put0(g, C, new T.TorusGeometry(.35, .08, 5, 8, PI), bronze, s * 1.75, 3.0, -.2); r.rotation.z = s > 0 ? 0 : PI; });
    const fire = glow(g, 0, 1.2, 1.5, 3.6, 0xff8a30, .85); C.anim.push((dt, t) => { fire.scale.setScalar(3.6 * (1 + Math.sin(t * 9) * .1 + Math.sin(t * 5.3) * .08)); });
    box(g, 1.2, 1.0, .5, B(0xff8030), 0, 1.0, 1.1, { ns: true }); box(g, 2.6, 1.0, .4, dstone, 0, 1.0, 1.4, { ns: true });
    for (let k = 0; k < 5; k++) { const sp = new T.Sprite(new T.SpriteMaterial({ map: C.glowT, color: 0xdfe8ec, transparent: true, depthWrite: false, opacity: .3, fog: true })); scene.add(sp); C.anim.push((dt, t) => { const u = (t * .22 + k / 5) % 1; sp.position.set(fx + Math.sin(u * 6 + k) * .6, fy + 3.2 + u * 7, fz - .2); sp.scale.setScalar(1.2 + u * 3.5); sp.material.opacity = .32 * (1 - u); }); }
    [[3, 2.2], [-3, 2.4]].forEach(([x, z]) => { cyl(g, .5, .45, .9, M(0x7a6a50), x, 1.1, z, null, 8); }); col(fx, fz - .2, 2.0, fy, fy + 3.5); }
  // 晾药棚 (T2, x=-15)
  { const sx0 = -13.5, sz0 = -7, sy = HL[2], g = new T.Group(); g.position.set(sx0, sy, sz0); scene.add(g);
    [-1, 1].forEach(a => [-1, 1].forEach(b => { cyl(g, .16, .2, 3.4, wood, a * 3.2, 1.7, b * 2, null, 6); col(sx0 + a * 3.2, sz0 + b * 2, .4, sy, sy + 4); }));
    C.gable(g, thatch, woodD, 0, 3.4, 0, 7, 4.4, 1.6, .8, 0);
    [-1, 1].forEach(b => box(g, 6.4, .12, .12, wood, 0, 2.6, b * 1.3, { ns: true }));
    for (let k = 0; k < 9; k++) { const x = -2.8 + k * .7, cc = [0xe08a30, 0x6aa850, 0xb04a4a, 0xd8c070][k % 4]; cyl(g, .16, .04, .9, M(cc), x, 2.1, -1.3, { ns: true }, 5); cyl(g, .16, .04, .9, M(cc), x + .2, 2.1, 1.3, { ns: true }, 5); }
    [-.9, .9].forEach(z => box(g, 4.2, .18, 1.1, M(0xd8c898), 0, .6, z, { ns: true }));
    box(g, 4.4, .4, 2.8, wood, 0, .2, 0, { ns: true }); }
  // 顶层神农小祠 (T4)
  { const sx0 = 0, sz0 = -27, sy = HL[4], g = new T.Group(); g.position.set(sx0, sy, sz0); scene.add(g); box(g, 7, .5, 5, stone, 0, .25, 0);
    [-1, 1].forEach(a => [-1, 1].forEach(b => { cyl(g, .2, .24, 3.6, red, a * 2.7, 2.3, b * 1.7, null, 8); col(sx0 + a * 2.7, sz0 + b * 1.7, .45, sy, sy + 4); }));
    C.gable(g, M(0x4a5a58, { flatShading: true }), woodD, 0, 4.1, 0, 7, 5, 1.8, .9, 0); box(g, 1.6, 1.6, 1.2, dstone, 0, 1.3, -.8); cyl(g, .5, .6, 1.1, bronze, 0, 2.5, -.8, null, 8); const gg = glow(g, 0, 2.4, 0, 5, 0xc8ffb0, .4); col(sx0, sz0 - .8, 1.3, sy, sy + 3); }
  // 入口牌坊 + 筐/罐
  exitMarker(C, 0, 0, 25.6, 2.4, 0, '出圃', 0xc8ffb0);
  [[6, 19], [-7, 18], [8, 24], [-9, 23]].forEach(([x, z], i) => { const y = herbH(x, z); cyl(scene, .8, .6, .9, M(0xa8845a), x, y + .45, z, null, 10); cyl(scene, .78, .78, .06, M(0x6aa850), x, y + .92, z, { ns: true }, 10); col(x, z, .9, y, y + 1.2); if (i % 2) box(scene, 1.4, .8, 1, woodD, x + 1.6, y + .4, z + .4); });
  // 周边松与竹(实例化): 山坡
  { const pm = M(0xffffff, { flatShading: true }), list = []; let tr = 0; while (list.length < 70 && tr++ < 2000) { const x = rr(-46, 46), z = rr(-48, 40); const inside = x > -31 && x < 32 && z > -31 && z < 33; if (inside) continue; if (z > 34) continue; const y = herbH(x, z); if (y < 0) continue; list.push([x, y, z, rr(1, 2), rnd() * 6]); }
    const parts = [[new T.CylinderGeometry(.16, .26, 2.4, 6), 1.2, M(0x6a4a30)], [new T.ConeGeometry(1.7, 2.2, 7), 2.6, pm], [new T.ConeGeometry(1.3, 2, 7), 3.8, pm], [new T.ConeGeometry(.9, 1.8, 7), 5.0, pm]], d = new T.Object3D(), cc = new T.Color();
    parts.forEach(([geo, py, mat], k) => { const im = new T.InstancedMesh(geo, mat, list.length); list.forEach((p, i) => { d.position.set(p[0], p[1] + py * p[3], p[2]); d.scale.setScalar(p[3]); d.rotation.set(0, p[4], 0); d.updateMatrix(); im.setMatrixAt(i, d.matrix); if (k) { cc.setHSL(.3 + (i % 5) * .012, .38, .26 + (i % 7) * .012); im.setColorAt(i, cc); } }); im.frustumCulled = false; im.castShadow = true; scene.add(im); });
    list.forEach(p => { if (Math.hypot(p[0], p[2]) < 50) { /* 场外, 不设碰撞 */ } }); }
  [[-20, 12], [20, 14], [-19, -1.5], [23, -1.5]].forEach(([x, z]) => { const g = new T.Group(), y = herbH(x, z); g.position.set(x, y, z); scene.add(g); cyl(g, .12, .16, 1.6, woodD, 0, .8, 0, null, 6); box(g, .8, .6, .1, M(0xe8dcc0), 0, 1.8, 0, { ns: true }); });
  C.clouds(8, 6, 26, 2, 7, 18, 30, 0xffffff, .1, .2, .2);
  W.batchStatic(scene);
  return { update(dt, t) { C.anim.forEach(f => f(dt, t)); C.drift.forEach(c => { c.userData.a += c.userData.sp * dt * .12; c.position.x = Math.cos(c.userData.a) * c.userData.r; c.position.z = Math.sin(c.userData.a) * c.userData.r; });  } };
}

/* =========================================================================================
 * 问剑台 (duel): 悬崖圆台, 演武圈, 剑碑林, 兵器架, 北面剑冢高台
 * ========================================================================================= */
const DR = 29.2;
function duelH(x, z) {
  const r = Math.hypot(x, z);
  let h = r < DR ? 0 : -(r - DR) * 7;
  if (r < 9.2) h += .3 * (1 - smooth(8.4, 9.2, r));
  const u = -20.5 - z; // 剑冢台阶: z<-20.5 起
  if (Math.abs(x) < 9 && z < -20.5 && r < DR) { const k = clamp(Math.floor(-(z + 20.5) / .7), 0, 4), f = -(z + 20.5) / .7 - k; h = z < -23.9 ? 2.6 : (k + smooth(0, .3, f)) * .52; }
  return h;
}
const duelWalk = (x, z) => Math.hypot(x, z) < 27.4 && !(z < -20.5 && Math.abs(x) > 8.6 && Math.abs(x) < 9.7);
function buildDuel(scene, W) {
  const C = mkCtx(scene, W, 5151), { T, M, B, box, cyl, sph, col, glow, rr, rnd } = C, QY = C.QY;
  C.sky([[0, 0xffe0b4], [.1, 0xf8c898], [.3, 0xa8b8d8], [.6, 0x6a8cc8], [1, 0x3a5aa4]], [-260, 80, -420], 0xfff0c8);
  C.ridges([{ n: 26, r0: 230, r1: 340, h0: 120, h1: 220, w0: 30, w1: 62, y: -95, color: 0x8d8aa4 }, { n: 22, r0: 140, r1: 200, h0: 90, h1: 170, w0: 24, w1: 46, y: -85, color: 0x7a8498 }, { n: 12, r0: 75, r1: 100, h0: 60, h1: 110, w0: 14, w1: 28, y: -62, color: 0x6a7c8c }]);
  C.clouds(70, 14, 260, -34, -12, 80, 200, [0xffffff, 0xfff0e0, 0xf6e4d8], .6, .95, .26);
  C.clouds(14, 30, 120, -6, 4, 40, 90, 0xffffff, .15, .3, .22);
  const stone = M(0x5c5e66, { flatShading: true }), dstone = M(0x42444c, { flatShading: true }), wood = M(0x6a4a30), woodD = M(0x3d2c22), red = M(0xa8372f), gold = M(0xd4b060, { metalness: .4, roughness: .5 }), steel = M(0xc9d3e4, { metalness: .6, roughness: .4 }), tile = M(0x39474b, { flatShading: true });
  // 圆台
  const dt = canvasTex(1024, 1024, (g, w) => { g.fillStyle = '#8e9096'; g.fillRect(0, 0, w, w); for (let i = 0; i < 9000; i++) { const v = 90 + Math.random() * 90; g.fillStyle = `rgba(${v},${v},${v + 6},.16)`; g.fillRect(Math.random() * w, Math.random() * w, 2 + Math.random() * 6, 2 + Math.random() * 6); }
    const s = w / (DR * 2), c = w / 2; g.strokeStyle = 'rgba(50,56,70,.5)'; g.lineWidth = 3; for (let i = -14; i <= 14; i++) { g.beginPath(); g.moveTo(c + i * 4 * s, 0); g.lineTo(c + i * 4 * s, w); g.moveTo(0, c + i * 4 * s); g.lineTo(w, c + i * 4 * s); g.stroke(); }
    g.strokeStyle = 'rgba(30,36,50,.85)'; [9, 8, 4.6, 4].forEach((r, i) => { g.lineWidth = i % 2 ? 3 : 9; g.beginPath(); g.arc(c, c, r * s, 0, TAU); g.stroke(); [-1, 1].forEach(sd => { if (i > 1) { g.beginPath(); g.arc(c + sd * 17 * s, c + 2 * s, r * s, 0, TAU); g.stroke(); } }); });
    g.lineWidth = 4; for (let k = 0; k < 8; k++) { const a = k * PI / 4; g.beginPath(); g.moveTo(c + Math.cos(a) * 9 * s, c + Math.sin(a) * 9 * s); g.lineTo(c + Math.cos(a) * 26 * s, c + Math.sin(a) * 26 * s); g.stroke(); }
    g.fillStyle = '#e8edf2'; g.beginPath(); g.arc(c, c, 3.1 * s, 0, TAU); g.fill(); g.fillStyle = '#2a3446'; g.beginPath(); g.arc(c, c, 3.1 * s, PI / 2, -PI / 2); g.fill(); g.beginPath(); g.arc(c, c - 1.55 * s, 1.55 * s, 0, TAU); g.fillStyle = '#e8edf2'; g.fill(); g.beginPath(); g.arc(c, c + 1.55 * s, 1.55 * s, 0, TAU); g.fillStyle = '#2a3446'; g.fill(); });
  const top = new T.Mesh(new T.CircleGeometry(DR, 72).rotateX(-PI / 2), new T.MeshStandardMaterial({ map: dt, roughness: .9 })); top.position.y = .04; top.receiveShadow = true; top.userData.keep = true; scene.add(top);
  // 中央圈台
  cyl(scene, 9.2, 9.5, .34, M(0x484a52, { flatShading: true }), 0, .17, 0, null, 48); cyl(scene, 9.0, 9.0, .06, M(0x585a62), 0, .36, 0, { ns: true }, 48);
  const cy = put0(scene, C, new T.CylinderGeometry(DR + .3, DR - .6, 3, 56), stone, 0, -1.5, 0); cy.castShadow = false;
  const body = new T.Mesh(W.rockCone(DR - .6, 5, 70, 20, 9, .22, 1.8, (t, a, c) => { c.setRGB(.34, .33, .38).lerp(new T.Color(.58, .52, .5), smooth(.5, 1, t)); const n = Math.sin(a * 7 + t * 12) * .03; c.r += n; c.g += n; c.b += n; }), new T.MeshStandardMaterial({ vertexColors: true, flatShading: true, roughness: 1, side: T.DoubleSide })); body.position.y = -3 - 35; scene.add(body);
  for (let i = 0; i < 10; i++) { const a = i / 10 * TAU + .2, rd = rr(10, 22), h = rr(8, 20), m = put0(scene, C, new T.ConeGeometry(rr(1.2, 2.6), h, 5), dstone, Math.cos(a) * rd, -3 - h / 2 - rr(2, 12), Math.sin(a) * rd); m.rotation.x = PI; }
  // 栏杆: 立柱 + 横栏, 东南留口为下山石阶
  const exA = Math.atan2(13, 21);
  for (let i = 0; i < 72; i++) { const a = i / 72 * TAU, R = 28.3, x = Math.cos(a) * R, z = Math.sin(a) * R, da = Math.abs(Math.atan2(Math.sin(a - exA), Math.cos(a - exA))); if (da < .17) continue; box(scene, .4, 1.4, .4, stone, x, .7, z, { ry: -a }); if (i % 6 === 0) sph(scene, .26, gold, x, 1.55, z, { ns: true }); box(scene, 2.45, .22, .26, dstone, Math.cos(a + .0436) * R, 1.15, Math.sin(a + .0436) * R, { ry: -(a + PI / 2) + PI / 2 + .0 * a, ns: true }).rotation.y = -(a + .0436) + PI / 2; }
  // 下山石阶(视觉) + 出口
  { const g = new T.Group(), R = 29; g.position.set(Math.cos(exA) * R, 0, Math.sin(exA) * R); g.rotation.y = PI / 2 - exA; scene.add(g); for (let k = 0; k < 9; k++) box(g, 5.4, .5, 1.1, k % 2 ? stone : M(0xa8a8a4, { flatShading: true }), 0, -.25 - k * .45, 1.0 + k * 1.05, { ns: k > 3 }); [-1, 1].forEach(s => { box(g, .5, 1.6, .5, stone, s * 3.2, .8, 0); sph(g, .3, gold, s * 3.2, 1.8, 0, { ns: true }); }); }
  exitMarker(C, Math.cos(exA) * 24.2, 0, Math.sin(exA) * 24.2, 2.4, PI / 2 - exA, '下台', 0xffe8a8);
  // 剑碑林 (实例化) + 大碑
  { const sh = new T.Shape(); sh.moveTo(0, 0); sh.lineTo(.5, 2.2); sh.lineTo(.62, 12); sh.lineTo(-.62, 12); sh.lineTo(-.5, 2.2); sh.closePath();
    const bl = new T.ExtrudeGeometry(sh, { depth: .26, bevelEnabled: true, bevelThickness: .06, bevelSize: .06, bevelSegments: 1 }); bl.translate(0, 0, -.13);
    const guard = new T.BoxGeometry(2.6, .34, .5).translate(0, 12.3, 0), grip = new T.CylinderGeometry(.17, .17, 2.4, 6).translate(0, 13.7, 0), pom = new T.SphereGeometry(.34, 6, 5).translate(0, 15.1, 0);
    const parts = [bl, guard, grip, pom].map(g => (g.index ? g.toNonIndexed() : g)); parts.forEach(g => { if (!g.attributes.uv) g.setAttribute('uv', new T.BufferAttribute(new Float32Array(g.attributes.position.count * 2), 2)); });
    const geo = W.mergeGeos(parts), list = []; let tr = 0;
    while (list.length < 34 && tr++ < 4000) { const a = rr(PI * 1.1, PI * 1.9), rd = rr(15, 25.8), x = Math.cos(a) * rd, z = Math.sin(a) * rd; if (Math.abs(x) < 10 && z < -17) continue; if (list.some(p => Math.hypot(p[0] - x, p[1] - z) < 3.6)) continue; list.push([x, z, rr(.2, .5) * (rd > 22 ? 1.25 : 1), a * 2.1]); }
    const im = new T.InstancedMesh(geo, new T.MeshStandardMaterial({ color: 0xffffff, roughness: .7, metalness: .25, flatShading: true }), list.length), d = new T.Object3D(), cc = new T.Color();
    list.forEach((p, i) => { const y = duelH(p[0], p[1]); d.position.set(p[0], y - .6, p[1]); d.rotation.set(0, p[3], (i % 3 - 1) * .035); d.scale.set(.9 + p[2] * .3, p[2], .9 + p[2] * .3); d.updateMatrix(); im.setMatrixAt(i, d.matrix); cc.setHSL(.6, .06 + (i % 4) * .02, .5 + (i % 5) * .035); im.setColorAt(i, cc); if (Math.hypot(p[0], p[1]) < DR - 1.5) col(p[0], p[1], .7 * Math.min(1, p[2] + .35), y, y + 14 * p[2]); });
    im.castShadow = true; im.frustumCulled = false; scene.add(im);
    // 8 座发光大碑
    [[-21, -11, .75], [-13, -21, .6], [14, -20, .65], [22, -10, .8], [-25, 1, .55], [25, 2.5, .5]].forEach(([x, z, s], i) => { if (!duelWalk(x * .9, z * .9) && Math.hypot(x, z) > 27.4) { } const g = new T.Group(), y = duelH(x, z); g.position.set(x, y, z); g.rotation.y = i; g.scale.setScalar(s); scene.add(g);
      const mm = put0(g, C, geo, new T.MeshStandardMaterial({ color: 0xc9d3e4, metalness: .7, roughness: .35, emissive: 0x4a7cc0, emissiveIntensity: .35, flatShading: true }), 0, -.6, 0);
      for (let k = 0; k < 5; k++) box(g, .7, .18, .1, B(0xbff0ff), 0, 3 + k * 1.6, .2, { ns: true }); [0, 1, 2, 3, 4].forEach(k => 0);
      for (let k = 0; k < 6; k++) { const a = k / 6 * TAU; put0(g, C, new T.DodecahedronGeometry(rr(.4, .8), 0), dstone, Math.cos(a) * 1.3, .2, Math.sin(a) * 1.3).rotation.set(a, a * 2, 0); }
      if (i < 4) glow(scene, x, y + 9 * s, z, 7 * s, 0x9fd8ff, .3); col(x, z, 1.6 * s, y, y + 15 * s); }); }
  // 演武小圈标志 + 擂鼓
  [-1, 1].forEach(sd => { cyl(scene, 4.7, 4.9, .26, M(0x484a52, { flatShading: true }), sd * 17, .13, 2, null, 28); cyl(scene, 4.5, 4.5, .06, M(0x585a62), sd * 17, .29, 2, { ns: true }, 28); });
  { const dx = 14.5, dz = -13.5, g = new T.Group(); g.position.set(dx, 0, dz); scene.add(g); cyl(g, 1.0, 1.1, 1.3, M(0x8a3a2a), 0, .75, 0, { rz: 0 }, 14); cyl(g, 1.06, 1.06, .1, M(0xe0cfa0), 0, 1.42, 0, { ns: true }, 14); box(g, 2.6, .5, 2.6, stone, 0, .25, 0, { ns: true }); col(dx, dz, 1.7, 0, 2); }
  // 兵器架 x2
  [[19.6, -4.6], [20.4, 6.6]].forEach(([x, z], ri) => { const g = new T.Group(); g.position.set(x, 0, z); g.rotation.y = -PI / 2 + (ri ? .15 : -.15); scene.add(g);
    box(g, 6, .3, 1.4, dstone, 0, .15, 0); [-2.6, 2.6].forEach(px => { cyl(g, .13, .15, 3.6, wood, px, 1.9, 0, null, 8); sph(g, .22, gold, px, 3.8, 0, { ns: true }); }); box(g, 6, .2, .22, wood, 0, 3.0, 0, { ns: true }); box(g, 5.8, .18, .3, wood, 0, 1.2, 0, { ns: true }); box(g, 6, .18, .6, wood, 0, .5, .15, { ns: true });
    for (let k = 0; k < 6; k++) { const px = -2.2 + k * .88; if (k % 3 === 0) { cyl(g, .05, .05, 3.6, wood, px, 1.9, .2, { rz: (k - 2) * .02 }, 5); put0(g, C, new T.ConeGeometry(.12, .5, 4), steel, px, 3.9, .2); } else if (k % 3 === 1) { box(g, .14, 2.2, .06, steel, px, 1.9, .2, { ns: true }); box(g, .5, .1, .1, gold, px, .9 + .0, .2, { ns: true }); box(g, .1, .7, .1, M(0x2b2630), px, .6 + .0, .2, { ns: true }); } else { cyl(g, .05, .05, 3.2, wood, px, 1.7, .2, null, 5); box(g, .5, .5, .06, steel, px, 3.0, .2, { ns: true }).rotation.z = .5; } }
    col(x, z, 3.1, 0, 4); col(x, z + 2.2, 1.0, 0, 4); col(x, z - 2.2, 1.0, 0, 4); });
  // 剑冢高台 (z<-24): 小殿 + 巨剑座
  { const g = new T.Group(); g.position.set(0, 2.6, -26); scene.add(g); box(g, 18, 2.6, 6.2, stone, 0, -1.3, 0); box(g, 18.2, .3, 6.6, dstone, 0, -.15, 0, { ns: true });
    [-7, -3.5, 3.5, 7].forEach(x => { cyl(g, .4, .46, 5.4, red, x, 2.7, 1.8, null, 12); col(x, -24.2, .6, 2.6, 8); });
    box(g, 16, .5, .7, red, 0, 5.5, 1.8); C.gable(g, tile, woodD, 0, 5.7, -.4, 16.6, 6.2, 2.4, 1.1, 0);
    box(g, 16, 5.4, .5, M(0xdcd6c8), 0, 2.7, -2.5); [-1, 1].forEach(s => box(g, .4, 5.4, 4, M(0xdcd6c8), s * 7.8, 2.7, -.6));
    box(g, 3.4, .4, 2.4, dstone, 0, .2, -1.2); const swm = new T.MeshStandardMaterial({ color: 0xc9d3e4, metalness: .7, roughness: .35, emissive: 0x4a7cc0, emissiveIntensity: .5 }); box(g, .5, 4.4, .14, swm, 0, 2.6, -1.2); box(g, 1.6, .22, .24, gold, 0, 1.0, -1.2, { ns: true }); glow(g, 0, 3, -.6, 7, 0x9fd8ff, .5); glow(g, 0, 3, 3.5, 5, 0xffd890, .25);
    const pl = new T.Mesh(new T.PlaneGeometry(4.2, 1.3), new T.MeshBasicMaterial({ map: W.plaqueTexture('剑冢') })); pl.position.set(0, 5.0, 2.2); g.add(pl);
    col(-8.4, -26, 1.4, 2.6, 8); col(8.4, -26, 1.4, 2.6, 8);
    for (let k = 0; k < 5; k++) box(scene, 18, (k + 1) * .52, .72, k % 2 ? stone : M(0xa8a8a4, { flatShading: true }), 0, (k + 1) * .26, -20.5 - k * .7 - .35); }
  // 旗幡 (绕圈)
  const flags = [];
  for (let i = 0; i < 9; i++) { const a = i / 9 * TAU + .15, R = 15.2, x = Math.cos(a) * R, z = Math.sin(a) * R; if (z < -8 && Math.abs(x) < 12) continue; if (Math.hypot(x - 19.6, z + 4.6) < 4 || Math.hypot(x - 20.4, z - 6.6) < 4) continue; const y = .3; cyl(scene, .1, .13, 8, wood, x, y + 4, z, null, 6); sph(scene, .22, gold, x, y + 8.1, z, { ns: true });
    const geo = new T.PlaneGeometry(2.0, 4.4, 8, 1); geo.translate(1.0, 0, 0); const bt = textTex([i % 2 ? '问剑' : '青云'], 128, 256, i % 2 ? '#3f9fc4' : '#eef3f8', i % 2 ? '#f6fbff' : '#2a6f95', i % 2 ? '#eef3f8' : '#4aa3c8');
    const m = new T.Mesh(geo, new T.MeshStandardMaterial({ map: bt, side: T.DoubleSide, roughness: .9 })); m.position.set(x, y + 5.7, z); m.rotation.y = -a + PI / 2; m.userData.keep = true; scene.add(m); flags.push({ m, ph: i * 1.3, ry: -a + PI / 2, base: Float32Array.from(geo.attributes.position.array) }); col(x, z, .3, 0, 8); }
  C.anim.push((dt, t) => flags.forEach(f => { f.m.rotation.y = f.ry + Math.sin(t * 1.4 + f.ph) * .2; const p = f.m.geometry.attributes.position; for (let i = 0; i < p.count; i++) p.setZ(i, Math.sin(f.base[i * 3] * 2.8 - t * 4 + f.ph) * .22 * (f.base[i * 3] / 2)); p.needsUpdate = true; }));
  // 石灯 4
  [[-9, 17], [9, 17], [-23, 11], [-24, -2]].forEach(([x, z]) => { const g = new T.Group(); g.position.set(x, 0, z); scene.add(g); cyl(g, .2, .28, 2.2, stone, 0, 1.1, 0, null, 8); box(g, .8, .7, .8, dstone, 0, 2.5, 0); put0(g, C, new T.ConeGeometry(.7, .5, 4), tile, 0, 3.1, 0).rotation.y = PI / 4; sph(g, .2, B(0xffe9b0), 0, 2.5, 0, { ns: true }); glow(g, 0, 2.5, 0, 2.6, 0xffd890, .8); col(x, z, .45, 0, 3.4); });
  // 远处浮岛小亭 / 孤松石柱
  [[-70, 14, -40], [60, 26, -90], [85, 8, 30], [-50, 18, 70]].forEach(([x, y, z], i) => { const g = new T.Group(); g.position.set(x, y, z); scene.add(g); cyl(g, 7, 5, 3, M(0x6a8452, { flatShading: true }), 0, 0, 0, { ns: true }, 8); const b = put0(g, C, new T.ConeGeometry(5.5, 13, 7), M(0x6a6c78, { flatShading: true }), 0, -8, 0); b.rotation.x = PI; for (let k = 0; k < 3; k++) put0(g, C, new T.ConeGeometry(1.4, 3.6, 6), M(0x3a5a46, { flatShading: true }), -2 + k * 2.2, 3, (k % 2) * 1.5); });
  W.batchStatic(scene);
  return { update(dt, t) { C.anim.forEach(f => f(dt, t)); C.drift.forEach(c => { c.userData.a += c.userData.sp * dt * .12; c.position.x = Math.cos(c.userData.a) * c.userData.r; c.position.z = Math.sin(c.userData.a) * c.userData.r; }); C.lamps.forEach((l, i) => { const b = l.userData.b || (l.userData.b = l.scale.x); l.scale.setScalar(b * (1 + Math.sin(t * 1.9 + i) * .05)); }); } };
}

/* =========================================================================================
 * 云海渡口 (dock): 悬空木栈道 / 云舟 / 系缆桩 / 灯塔, 云海在脚下
 * ========================================================================================= */
const DK_RECTS = [  // [x0,x1,z0,z1] 栈道 (y=0)
  [-1.8, 1.8, -13, 21], [-1.8, 1.8, -31, -12], [8, 24, -5.8, -2.2], [-24, -8, -5.8, -2.2], [21, 33, -10, 2.5], [-33, -21, -10, 2.5], [-14, -10, -8, 6], [-3.8, 3.8, -5, 5],
];
const DK_DISCS = [[0, -4, 9.2], [0, 25, 7.2], [0, -35, 6.2]];
const dockWalk = (x, z) => { for (const d of DK_DISCS) if (Math.hypot(x - d[0], z - d[1]) < d[2] - .35) return true; for (const r of DK_RECTS) if (x > r[0] + .35 && x < r[1] - .35 && z > r[2] + .35 && z < r[3] - .35) return true; return false; };
const dockH = (x, z) => dockWalk(x, z) ? 0 : (Math.hypot(x, z) > 60 ? -60 : -3 - Math.min(20, smoothDist(x, z)));
function smoothDist(x, z) { let d = 1e9; for (const r of DK_RECTS) d = Math.min(d, Math.hypot(Math.max(r[0] - x, 0, x - r[1]), Math.max(r[2] - z, 0, z - r[3]))); for (const c of DK_DISCS) d = Math.min(d, Math.max(0, Math.hypot(x - c[0], z - c[1]) - c[2])); return d * .5; }
function buildDock(scene, W) {
  const C = mkCtx(scene, W, 3030), { T, M, B, box, cyl, sph, col, glow, rr, rnd } = C, QY = C.QY;
  C.sky([[0, 0xffe4c4], [.08, 0xf8d0b0], [.25, 0xc8d4e8], [.55, 0x86b0e0], [1, 0x4a78c4]], [-240, 60, -440], 0xffe8c0);
  C.ridges([{ n: 26, r0: 240, r1: 350, h0: 120, h1: 230, w0: 30, w1: 60, y: -110, color: 0x9a98b8 }, { n: 22, r0: 150, r1: 210, h0: 90, h1: 170, w0: 24, w1: 48, y: -90, color: 0x8890b0 }, { n: 12, r0: 80, r1: 110, h0: 60, h1: 110, w0: 14, w1: 30, y: -70, color: 0x7a88a8 }]);
  C.clouds(110, 8, 300, -26, -8, 90, 220, [0xffffff, 0xfff0e4, 0xf8dcd0, 0xeef0f8], .65, .98, .27);
  C.clouds(16, 12, 90, -2.5, 3, 30, 70, 0xffffff, .18, .34, .22);
  const plank = new T.MeshStandardMaterial({ map: repeatTex(plankTex('#8a6a46', 'rgba(40,24,12,.7)', 0, 0, false), 1, 1), roughness: .9 }), woodD = M(0x4a3426), wood = M(0x6e5036), red = M(0xa8372f), dstone = M(0x6a6c7a, { flatShading: true }), stone = M(0x9a9aa0, { flatShading: true }), rope = M(0xc8b48a), gold = M(0xd4b060, { metalness: .4, roughness: .5 });
  const mkPlank = (w, d, rx, rz) => { const t = plank.map.clone(); t.needsUpdate = true; t.wrapS = t.wrapT = T.RepeatWrapping; t.repeat.set(Math.max(1, w / 4), Math.max(1, d / 4)); return new T.MeshStandardMaterial({ map: t, roughness: .9 }); };
  const mats = new Map(); const pm = (w, d) => { const k = Math.round(w) + 'x' + Math.round(d); if (!mats.has(k)) mats.set(k, mkPlank(w, d)); return mats.get(k); };
  // 栈道
  DK_RECTS.forEach(([x0, x1, z0, z1]) => {
    const w = x1 - x0, d = z1 - z0, cx_ = (x0 + x1) / 2, cz_ = (z0 + z1) / 2;
    const deck = new T.Mesh(new T.BoxGeometry(w, .36, d), pm(w, d)); deck.position.set(cx_, -.18, cz_); deck.receiveShadow = true; deck.castShadow = true; scene.add(deck);
    box(scene, w + .3, .22, .22, woodD, cx_, -.45, z0 + .3, { ns: true }); box(scene, w + .3, .22, .22, woodD, cx_, -.45, z1 - .3, { ns: true });
    const long = w > d, n = Math.floor((long ? w : d) / 4);
    for (let i = 0; i <= n; i++) { const u = (long ? x0 : z0) + (i + .0) * (long ? w : d) / Math.max(n, 1); if (long) box(scene, .45, .5, d + .5, woodD, u, -.6, cz_); else box(scene, w + .5, .5, .45, woodD, cx_, -.6, u); }
    // 立柱 + 斜撑 垂入云海
    for (let i = 0; i <= n; i++) { const u = (long ? x0 : z0) + i * (long ? w : d) / Math.max(n, 1); [-1, 1].forEach(sd => { const px = long ? u : cx_ + sd * (w / 2 - .2), pz = long ? cz_ + sd * (d / 2 - .2) : u, len = 9 + ((i + (sd > 0 ? 1 : 0)) % 3) * 6; cyl(scene, .22, .3, len, woodD, px, -.4 - len / 2, pz, { ns: true }, 6); if (i % 2 === 0) { box(scene, .16, len * .55, .16, wood, px + (long ? 0 : -sd * .9), -.7 - len * .27, pz + (long ? -sd * .9 : 0), { rx: long ? sd * .42 : 0, rz: long ? 0 : sd * -.42, ns: true }); } }); }
  });
  DK_DISCS.forEach(([x, z, r], i) => {
    const t = plank.map.clone(); t.needsUpdate = true; t.wrapS = t.wrapT = T.RepeatWrapping; t.repeat.set(r / 2.5, r / 2.5); const dm = new T.Mesh(new T.CylinderGeometry(r, r, .36, 40), [new T.MeshStandardMaterial({ color: 0x6e5036 }), new T.MeshStandardMaterial({ map: t, roughness: .9 }), new T.MeshStandardMaterial({ color: 0x4a3426 })]); dm.position.set(x, -.18, z); dm.receiveShadow = true; dm.castShadow = true; scene.add(dm);
    cyl(scene, r + .4, r + .2, .3, woodD, x, -.55, z, { ns: true }, 40);
    for (let k = 0; k < 8; k++) { const a = k / 8 * TAU; cyl(scene, .26, .34, 22, woodD, x + Math.cos(a) * (r - .6), -11, z + Math.sin(a) * (r - .6), { ns: true }, 6); }
  });
  // 栏杆: 沿各块边缘取样, 与其它块相连处留口
  { const regs = DK_RECTS.map(q => ({ q })).concat(DK_DISCS.map(c => ({ c }))), inReg = (r, x, z, m) => r.q ? (x > r.q[0] + m && x < r.q[1] - m && z > r.q[2] + m && z < r.q[3] - m) : Math.hypot(x - r.c[0], z - r.c[1]) < r.c[2] - m;
    regs.forEach((rg, ri) => {
      const pts = []; if (rg.q) { const [x0, x1, z0, z1] = rg.q, o = .22; for (let x = x0 + o; x <= x1 - o + .01; x += 1.1) pts.push([x, z0 + o]); for (let z = z0 + o; z <= z1 - o + .01; z += 1.1) pts.push([x1 - o, z]); for (let x = x1 - o; x >= x0 + o - .01; x -= 1.1) pts.push([x, z1 - o]); for (let z = z1 - o; z >= z0 + o - .01; z -= 1.1) pts.push([x0 + o, z]); }
      else { const n = Math.round(rg.c[2] * TAU / 1.1); for (let k = 0; k < n; k++) { const a = k / n * TAU; pts.push([rg.c[0] + Math.cos(a) * (rg.c[2] - .22), rg.c[1] + Math.sin(a) * (rg.c[2] - .22)]); } }
      const keep = pts.map(p => !regs.some((o, oi) => oi !== ri && inReg(o, p[0], p[1], -.15) && inReg(o, p[0], p[1], .3)));
      pts.forEach((p, k) => { if (!keep[k]) return; box(scene, .2, 1.1, .2, red, p[0], .55, p[1], { ns: true }); const q = pts[(k + 1) % pts.length]; if (keep[(k + 1) % pts.length] && Math.hypot(q[0] - p[0], q[1] - p[1]) < 1.6) { const L = Math.hypot(q[0] - p[0], q[1] - p[1]); [1.0, .5].forEach(y => { const m = box(scene, .1, .1, L, wood, (p[0] + q[0]) / 2, y, (p[1] + q[1]) / 2, { ns: true }); m.rotation.y = Math.atan2(q[0] - p[0], q[1] - p[1]); }); } });
    }); }
  // 中心罗盘台面
  { const cm = canvasTex(512, 512, (g, w) => { g.fillStyle = 'rgba(0,0,0,0)'; g.clearRect(0, 0, w, w); g.strokeStyle = 'rgba(255,230,170,.9)'; g.lineWidth = 6; [230, 170, 90].forEach(r => { g.beginPath(); g.arc(256, 256, r, 0, TAU); g.stroke(); }); g.lineWidth = 4; for (let k = 0; k < 8; k++) { const a = k * PI / 4; g.beginPath(); g.moveTo(256 + Math.cos(a) * 90, 256 + Math.sin(a) * 90); g.lineTo(256 + Math.cos(a) * 230, 256 + Math.sin(a) * 230); g.stroke(); } g.fillStyle = 'rgba(255,230,170,.9)'; g.beginPath(); g.moveTo(256, 150); g.lineTo(276, 256); g.lineTo(256, 362); g.lineTo(236, 256); g.fill(); });
    const rm = new T.Mesh(new T.CircleGeometry(8.4, 40).rotateX(-PI / 2), new T.MeshBasicMaterial({ map: cm, transparent: true, depthWrite: false, opacity: .8 })); rm.position.set(0, .02, -4); rm.userData.keep = true; rm.renderOrder = 1; scene.add(rm); }
  // 中心灯柱四根 + 系缆桩
  [[-5.8, -8.8], [5.8, -8.8], [-5.8, .8], [5.8, .8]].forEach(([x, z]) => { cyl(scene, .2, .26, 4.6, red, x, 2.3, z, null, 8); box(scene, .8, .3, .8, dstone, x, .15, z); box(scene, 1.0, .2, 1.0, woodD, x, 4.7, z, { ns: true }); C.lantern(scene, x, 4.0, z, 1.0, 0xe8a040); glow(scene, x, 4.0, z, 4, 0xffc070, .7); col(x, z, .5, 0, 5); });
  const moor = (x, z, y) => { cyl(scene, .26, .32, 1.2, woodD, x, y + .6, z, null, 8); cyl(scene, .42, .34, .3, wood, x, y + 1.3, z, { ns: true }, 8); const tr = put0(scene, C, new T.TorusGeometry(.4, .09, 5, 10), rope, x, y + .8, z); tr.rotation.x = PI / 2; col(x, z, .45, y, y + 1.5); };
  [[22.8, -8.3], [22.8, .8], [31.2, -8.3], [31.2, .8], [-22.8, -8.3], [-22.8, .8], [-31.2, -8.3], [-31.2, .8], [-4, 21.4], [4, 21.4], [-4.4, 28], [4.4, 28]].forEach(([x, z]) => moor(x, z, 0));
  // 云舟
  const boats = [];
  const cloudBoat = (x, y, z, ry, len, sc, sailCol, ph) => {
    const g = new T.Group(); g.position.set(x, y, z); g.rotation.y = ry; scene.add(g); const inner = new T.Group(); inner.userData.dyn = true; g.add(inner);
    const hull = put0(inner, C, new T.SphereGeometry(1, 14, 8, 0, TAU, 0, PI / 2), M(0x7a5238, { flatShading: true }), 0, 0, 0); hull.rotation.x = PI; hull.scale.set(2.3 * sc, 1.6 * sc, len / 2); hull.position.y = .3;
    box(inner, 4.4 * sc, .22, len * .92, M(0xa88458), 0, .32, 0); [-1, 1].forEach(sd => { box(inner, .18, .7, len * .86, M(0x5a3a28), sd * 2.15 * sc, .65, 0, { ns: true }); });
    const bow = put0(inner, C, new T.ConeGeometry(1.4 * sc, 3.2 * sc, 6), M(0x7a5238, { flatShading: true }), 0, 1.0 * sc, len / 2 + .2); bow.rotation.x = -PI / 2 - .5; bow.scale.set(1, 1, .8);
    box(inner, .2, 3 * sc, .2, red, 0, 1.6 * sc, len / 2 + 1.2, { ns: true });
    cyl(inner, .16, .22, 11 * sc, M(0x5a3a28), 0, 5.8 * sc, -.5, null, 6); box(inner, 4.6 * sc, .16, .16, M(0x5a3a28), 0, 8.4 * sc, -.5, { ns: true }); box(inner, 3.4 * sc, .16, .16, M(0x5a3a28), 0, 10.8 * sc, -.5, { ns: true });
    const sg = new T.PlaneGeometry(4.2 * sc, 5.6 * sc, 6, 4), sp = sg.attributes.position; for (let i = 0; i < sp.count; i++) sp.setZ(i, Math.sin(sp.getX(i) * .7) * .5 + (sp.getY(i) + 2.8 * sc) * .02);
    const sail = new T.Mesh(sg, new T.MeshStandardMaterial({ color: sailCol, side: T.DoubleSide, roughness: .9 })); sail.position.set(0, 5.5 * sc, -.5); sail.castShadow = true; sail.userData.keep = true; inner.add(sail);
    box(inner, 3.2 * sc, .5, .06, red, 0, 5.5 * sc, -.1, { ns: true });
    const cloudMat = M(0xf6f4f2, { flatShading: true, emissive: 0xf0e8e0, emissiveIntensity: .25 }); [[-1.9, 0, 1.4], [1.9, 0, -1.2], [0, -.4, 2.8], [-.5, -.5, -3], [1.4, -.3, 3], [-1.6, -.2, -2.2]].forEach(([a, b, c]) => { const m = put0(inner, C, new T.IcosahedronGeometry(1.1 * sc, 1), cloudMat, a * sc, b - .6, c * sc * (len / 11)); m.scale.set(1.4, .6, 1.4); });
    C.lantern(inner, 0, 3.6 * sc, len / 2 + 1.3, .9, 0xe8a040); glow(inner, 0, 3.6 * sc, len / 2 + 1.3, 4, 0xffc070, .7); C.lantern(inner, 0, 3.0 * sc, -len / 2 + .3, .7, 0xe8a040);
    boats.push({ inner, ph, base: y }); C.anim.push((dt, t) => { inner.position.y = Math.sin(t * .7 + ph) * .22; inner.rotation.z = Math.sin(t * .5 + ph) * .025; inner.rotation.x = Math.sin(t * .6 + ph * 2) * .015; });
    for (let k = -2; k <= 2; k++) col(x + Math.sin(ry) * k * len * .2, z + Math.cos(ry) * k * len * .2, 2.4 * sc, y - 3, y + 6);
    return g;
  };
  cloudBoat(37.5, -1.4, -3.8, 0, 15, 1.05, 0xf4ecd8, 0); cloudBoat(-37.5, -1.6, -3.0, PI, 12, .9, 0xe8d0c8, 2); cloudBoat(-14.5, -1.8, 14, PI / 2, 8, .7, 0xdde8f0, 4); cloudBoat(12, -2.0, 30.5, PI / 2 + .3, 7, .6, 0xf2d8b4, 1);
  // 系缆绳 (船到桩)
  [[-22.5, -9.4, -34, -9.0], [22.5, 2.0, 34.4, 2.0]].forEach(() => 0);
  const ropeSeg = (x0, y0, z0, x1, y1, z1) => { const dx = x1 - x0, dy = y1 - y0, dz = z1 - z0, L = Math.hypot(dx, dy, dz), m = box(scene, .07, .07, L, rope, (x0 + x1) / 2, (y0 + y1) / 2 - .15, (z0 + z1) / 2, { ns: true }); m.lookAt(x1, y1 - .15, z1); };
  ropeSeg(31.2, 1.4, -8.3, 36.3, 1.0, -9.0); ropeSeg(31.2, 1.4, .8, 36.3, 1.0, 2.5); ropeSeg(-31.2, 1.4, -8.3, -36.3, 1.0, -8.0); ropeSeg(-31.2, 1.4, .8, -36.3, 1.0, .5);
  // 悬索桅塔 (四根中心 + 缆)
  [[-9.2, -4], [9.2, -4]].forEach(([x, z]) => { cyl(scene, .35, .45, 13, woodD, x, 6.5, z, null, 8); box(scene, 1.2, .35, 1.2, red, x, 13, z, { ns: true }); [0, 1, 2, 3].forEach(k => { const a = k / 4 * TAU + PI / 4, tx = x + Math.cos(a) * (x < 0 ? 5 : 5) * 1, tz = z + Math.sin(a) * 5; ropeSeg(x, 12.6, z, tx, .3, tz); }); C.lantern(scene, x, 11.2, z, 1.1, 0xe0452e); glow(scene, x, 11.2, z, 4, 0xff9060, .5); col(x, z, .55, 0, 13); });
  // 灯塔
  { const lx = 0, lz = -39.5, g = new T.Group(); g.position.set(lx, 0, lz); scene.add(g);
    const rock = new T.Mesh(W.rockCone(7, 12, 46, 14, 8, .22, 1.1, (t, a, c) => { c.setRGB(.36, .34, .4).lerp(new T.Color(.62, .56, .52), smooth(.55, 1, t)); }), new T.MeshStandardMaterial({ vertexColors: true, flatShading: true, roughness: 1, side: T.DoubleSide })); rock.position.set(0, -.9 - 23, 0); g.add(rock);
    cyl(g, 4.2, 4.6, .8, stone, 0, .3, 0, null, 16); for (let k = 0; k < 6; k++) cyl(g, 3.0 - k * .16, 3.15 - k * .16, 2.4, k % 2 ? red : M(0xf0ece0), 0, 1.5 + k * 2.4, 0, null, 14);
    cyl(g, 3.6, 3.6, .3, dstone, 0, 16.0, 0, null, 16); const rl = put0(g, C, new T.TorusGeometry(3.4, .08, 5, 24), wood, 0, 16.9, 0); rl.rotation.x = PI / 2; for (let k = 0; k < 10; k++) { const a = k / 10 * TAU; cyl(g, .06, .06, 1, wood, Math.cos(a) * 3.4, 16.5, Math.sin(a) * 3.4, { ns: true }, 4); }
    cyl(g, 1.8, 1.9, 2.4, B(0xffe0a0), 0, 17.4, 0, { ns: true }, 12); for (let k = 0; k < 6; k++) { const a = k / 6 * TAU; box(g, .16, 2.5, .16, woodD, Math.cos(a) * 1.9, 17.4, Math.sin(a) * 1.9, { ns: true }); }
    put0(g, C, new T.ConeGeometry(2.5, 2.2, 12), red, 0, 19.7, 0); sph(g, .4, gold, 0, 21.0, 0, { ns: true });
    glow(g, 0, 17.4, 0, 14, 0xffd890, .75);
    const beam = new T.Group(); beam.position.y = 17.4; g.add(beam); [0, PI].forEach(a => { const bm = new T.Mesh(new T.PlaneGeometry(40, 4.5), new T.MeshBasicMaterial({ color: 0xffe8b0, transparent: true, opacity: .22, depthWrite: false, side: T.DoubleSide, blending: T.AdditiveBlending, fog: false })); bm.rotation.x = -PI / 2; bm.rotation.z = 0; bm.position.x = a === 0 ? 20 : -20; bm.userData.keep = true; bm.renderOrder = 3; beam.add(bm); });
    C.anim.push((dt, t) => { beam.rotation.y = t * .5; });
    col(lx, lz, 3.8, -4, 22); box(g, 1.4, 2.4, .2, B(0x6a4a30), 0, 2.2, 3.1, { ns: true }); }
  // 入口门 + 出口
  exitMarker(C, 0, 0, 29.4, 2.4, 0, '归山', 0xffe0a0);
  // 远处浮岛(松 + 小阁)
  [[-60, 4, -20], [56, 10, -46], [70, -2, 34], [-48, 6, 52], [20, 14, -90]].forEach(([x, y, z], i) => { const g = new T.Group(); g.position.set(x, y, z); scene.add(g); cyl(g, 9, 6, 3, M(0x6a8452, { flatShading: true }), 0, 0, 0, { ns: true }, 8); const b = put0(g, C, new T.ConeGeometry(7, 18, 7), M(0x6a6c7c, { flatShading: true }), 0, -10, 0); b.rotation.x = PI; for (let k = 0; k < 4; k++) put0(g, C, new T.ConeGeometry(1.5, 4, 6), M(0x3a5a46, { flatShading: true }), -3 + k * 2.2, 3, (k % 2) * 2 - 1); if (i % 2 === 0) { cyl(g, .2, .2, 3, red, 0, 3.5, -2, { ns: true }, 6); box(g, 4, .4, 4, M(0x39474b), 0, 5.2, -2, { ns: true }); } C.anim.push((dt, t) => { g.position.y = y + Math.sin(t * .3 + i) * .8; }); });
  W.batchStatic(scene);
  return { update(dt, t) { C.anim.forEach(f => f(dt, t)); C.drift.forEach(c => { c.userData.a += c.userData.sp * dt * .12; c.position.x = Math.cos(c.userData.a) * c.userData.r; c.position.z = Math.sin(c.userData.a) * c.userData.r; }); C.lamps.forEach((l, i) => { const b = l.userData.b || (l.userData.b = l.scale.x); l.scale.setScalar(b * (1 + Math.sin(t * 2.1 + i) * .05)); }); } };
}

/* ---------- 场景表 ---------- */
export const TOWNS = {
  hall: { build: buildHall, info: Object.assign({ kind: 'hall', name: '传功殿', spawn: [0, 9], spawnYaw: PI, exit: { x: 0, z: 16.2, r: 2.4 }, bounds: { r: 30 },
    npcSpots: [{ x: 0, z: -21.2, yaw: 0 }, { x: -15.2, z: -9.5, yaw: PI / 2 }, { x: 14.6, z: -3, yaw: -PI / 2 }, { x: 4.2, z: 6.5, yaw: PI }, { x: -4.2, z: 2.6, yaw: PI }],
    fog: { color: 0x7a5e4c, density: .0055 }, bg: 0x7a5e4c, sun: { color: 0xffd9a0, intensity: .5, pos: [14, 52, 26] }, hemi: { sky: 0xffe6c8, ground: 0x7a5a42, intensity: .62 }, h: hallH, walk: (x, z) => Math.abs(x) < 19.4 && z > (Math.abs(x) < 12.5 ? -23 : -25) && z < 17.4 }, BASE) },
  quiet: { build: buildQuiet, info: Object.assign({ kind: 'quiet', name: '静心院', spawn: [-2, 19], spawnYaw: PI, exit: { x: 10, z: 26.2, r: 2.4 }, bounds: { r: 28 },
    npcSpots: [{ x: 4.5, z: 16.5, yaw: face(4.5, 16.5, -2, 17) }, { x: 23, z: 6, yaw: -PI / 2 }, { x: -9.5, z: -4.5, yaw: PI / 2 }, { x: -3.5, z: -8.5, yaw: 0 }, { x: -9.5, z: 9.5, yaw: face(-9.5, 9.5, -13, 6) }],
    fog: { color: 0xdbe8e2, density: .0085 }, bg: 0xdbe8e2, sun: { color: 0xfff0d4, intensity: .8, pos: [-24, 46, -10] }, hemi: { sky: 0xe4f0f4, ground: 0x6f8a62, intensity: .72 }, h: quietH, walk: quietWalk }, BASE) },
  herb: { build: buildHerb, info: Object.assign({ kind: 'herb', name: '灵药圃', spawn: [0, 17], spawnYaw: PI, exit: { x: 0, z: 25.6, r: 2.4 }, bounds: { r: 34 },
    npcSpots: [{ x: -9.5, z: 16, yaw: face(-9.5, 16, 0, 20) }, { x: 8.5, z: -0.6, yaw: 0 }, { x: -3.5, z: -6.5, yaw: PI / 2 }, { x: 4, z: -16.5, yaw: 0 }, { x: 14, z: 18, yaw: -PI / 2 }],
    fog: { color: 0xe0ecd8, density: .0075 }, bg: 0xe0ecd8, sun: { color: 0xfff4d0, intensity: .85, pos: [-24, 50, 12] }, hemi: { sky: 0xe6f4f0, ground: 0x7a8a50, intensity: .72 }, h: herbH, walk: herbWalk }, BASE) },
  duel: { build: buildDuel, info: Object.assign({ kind: 'duel', name: '问剑台', spawn: [0, 20], spawnYaw: PI, exit: { x: Math.cos(Math.atan2(13, 21)) * 24.2, z: Math.sin(Math.atan2(13, 21)) * 24.2, r: 2.4 }, bounds: { r: 27.5 },
    npcSpots: [{ x: 0, z: -6.8, yaw: 0 }, { x: -17, z: 2, yaw: PI / 2 }, { x: 16.5, z: 0.4, yaw: -PI / 2 }, { x: -11.5, z: 9, yaw: face(-11.5, 9, 0, 6) }, { x: 9, z: 12.5, yaw: face(9, 12.5, 0, 6) }],
    fog: { color: 0xe8dcd0, density: .0042 }, bg: 0xe8dcd0, sun: { color: 0xffe4b8, intensity: .9, pos: [-30, 36, -16] }, hemi: { sky: 0xdfe8ff, ground: 0x9a8e88, intensity: .62 }, h: duelH, walk: duelWalk }, BASE) },
  dock: { build: buildDock, info: Object.assign({ kind: 'dock', name: '云海渡口', spawn: [0, 21], spawnYaw: PI, exit: { x: 0, z: 29.4, r: 2.4 }, bounds: { r: 44 },
    npcSpots: [{ x: 4.6, z: -1.2, yaw: face(4.6, -1.2, 0, -4) }, { x: 27, z: -3, yaw: -PI / 2 }, { x: -27, z: -2.5, yaw: PI / 2 }, { x: 0, z: -29.5, yaw: 0 }, { x: -12, z: 1, yaw: face(-12, 1, -12, 10) }],
    fog: { color: 0xf0dcd0, density: .0033 }, bg: 0xf0dcd0, sun: { color: 0xffe0b0, intensity: 1.0, pos: [-30, 28, -20] }, hemi: { sky: 0xe8f0ff, ground: 0xb09a98, intensity: .8 }, h: dockH, walk: dockWalk }, BASE) },
};
