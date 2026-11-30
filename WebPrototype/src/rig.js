/* 人物骨架: 褶皱布料袍裙(位移+顶点明暗)、广袖/裙摆二级摆动、发束与玉冠、渐变虹膜面部、指节分明的剑指、云头靴、刺绣饰边贴图。
 * 右手常结「剑指」(食指中指并拢, 其余收拢), 御使法宝时臂指向目标, 指尖泛光。
 * 静态部件在每个关节组内合并(顶点色烘焙) => 单人约 35 个网格。
 */
(function () {
'use strict';
const T = THREE, QY = window.QY = window.QY || {};
const lerp = (a, b, t) => a + (b - a) * t;
const clamp = (v, a, b) => Math.max(a, Math.min(b, v));

const _g = {}, _m = {};
const G = (k, f) => _g[k] || (_g[k] = f());
const Mc = (c, e, tag) => { const k = c + '|' + (tag || ''); return _m[k] || (_m[k] = new T.MeshStandardMaterial(Object.assign({ color: c, roughness: .85 }, e || {}))); };
const Mb = (c, e) => { const k = 'b' + c + '|' + (e ? 1 : 0); return _m[k] || (_m[k] = new T.MeshBasicMaterial(Object.assign({ color: c }, e || {}))); };
const tint = (c, k) => new T.Color(c).multiplyScalar(k).getHex();
const lighten = (c, k) => new T.Color(c).lerp(new T.Color(0xffffff), k).getHex();
const ragged = (w, h, n) => G('rg' + w + '_' + h + '_' + n, () => {
  const s = new T.Shape(); s.moveTo(-w / 2, 0); s.lineTo(w / 2, 0);
  for (let i = 0; i <= n; i++) s.lineTo(w / 2 - w * i / n, -h * (.62 + .38 * (((i * 37) % 5) / 4)) * (i % 2 ? .8 : 1));
  return new T.ShapeGeometry(s);
});

/* ---- 几何工具: 带褶皱位移+顶点明暗的布料筒 / 条带 / 发束 / 刺绣贴图 ---- */
const paint = (g, f) => { const p = g.attributes.position, n = p.count, c = new Float32Array(n * 3), t = new T.Color(); for (let i = 0; i < n; i++) { t.setRGB(1, 1, 1); f(t, p.getX(i), p.getY(i), p.getZ(i), i); c[i * 3] = t.r; c[i * 3 + 1] = t.g; c[i * 3 + 2] = t.b; } g.setAttribute('color', new T.BufferAttribute(c, 3)); return g; };
/* tube: prof=[[y,r],...] 自上而下; folds/amp 褶皱, hemW/hemDrop/hemAmp 下摆波浪, tone 褶谷明暗, lining 末行提亮 */
function tube(prof, o) {
  o = o || {}; const seg = o.seg || 20, rows = prof.length - 1, folds = o.folds || 7, amp = o.amp || 0, ph = o.ph || 0, hw = o.hemW || 0, hd = o.hemDrop || 0, ha = o.hemAmp || 0, tone = o.tone === undefined ? .16 : o.tone, lin = o.lining || 1;
  const pos = [], col = [], idx = [];
  for (let j = 0; j <= rows; j++) {
    const v = j / rows, y0 = prof[j][0], r0 = prof[j][1];
    for (let i = 0; i < seg; i++) {
      const a = i / seg * Math.PI * 2;
      const f = Math.sin(a * folds + ph + v * 1.3) * (.3 + .7 * v) + .45 * Math.sin(a * folds * 2.3 + ph * 2 + v * 2.2) * v;
      let r = r0 * (1 + amp * f), y = y0;
      if (hd && j === rows) y -= hd * Math.abs(Math.sin(a * hw / 2));
      if (ha) r *= 1 + ha * Math.sin(a * hw) * v * v;
      pos.push(Math.sin(a) * r, y, Math.cos(a) * r);
      const s = (1 + tone * f * .5 - v * .05) * (j === rows ? lin : 1); col.push(s, s, s);
    }
  }
  for (let j = 0; j < rows; j++) for (let i = 0; i < seg; i++) { const a = j * seg + i, b = j * seg + (i + 1) % seg, c = (j + 1) * seg + (i + 1) % seg, d = (j + 1) * seg + i; idx.push(a, d, c, a, c, b); }
  const g = new T.BufferGeometry(); g.setAttribute('position', new T.Float32BufferAttribute(pos, 3)); g.setAttribute('color', new T.Float32BufferAttribute(col, 3)); g.setIndex(idx); g.computeVertexNormals(); return g;
}
const cloth = (rt, rb, h, o) => { o = o || {}; const rows = o.rows || 4, p = []; for (let j = 0; j <= rows; j++) { const v = j / rows; p.push([h / 2 - v * h, rt + (rb - rt) * v + (o.bulge || 0) * Math.sin(v * Math.PI)]); } return tube(p, o); };
// 沿折线的条带(宽 w), 点为 [x,y,z]
function strip(pts, w) {
  const pos = [], idx = [], n = pts.length;
  for (let i = 0; i < n; i++) { const a = pts[Math.max(0, i - 1)], b = pts[Math.min(n - 1, i + 1)]; let tx = b[0] - a[0], ty = b[1] - a[1]; const l = Math.hypot(tx, ty) || 1; tx /= l; ty /= l; const nx = -ty * w / 2, ny = tx * w / 2; pos.push(pts[i][0] + nx, pts[i][1] + ny, pts[i][2], pts[i][0] - nx, pts[i][1] - ny, pts[i][2]); }
  for (let i = 0; i < n - 1; i++) idx.push(i * 2, i * 2 + 1, i * 2 + 3, i * 2, i * 2 + 3, i * 2 + 2);
  const g = new T.BufferGeometry(); g.setAttribute('position', new T.Float32BufferAttribute(pos, 3)); g.setIndex(idx); g.computeVertexNormals(); return g;
}
// 发束: 锥形扁管, 竖纹 + 高光带(颜色绝对值)
function lock(len, r0, r1, base, flat, seed, rows) {
  const prof = []; rows = rows || 4; for (let j = 0; j <= rows; j++) { const v = j / rows; prof.push([-v * len, r0 + (r1 - r0) * Math.pow(v, .8)]); }
  const g = tube(prof, { seg: 6, folds: 3, amp: .16, ph: seed || 0, tone: .5 });
  g.scale(1, 1, flat || .55); const bc = new T.Color(base), hi = bc.clone().lerp(new T.Color(0xb8cce8), .34), lo = bc.clone().multiplyScalar(.7);
  return paint(g, (c, x, y, z) => { const v = Math.min(1, -y / len), a = Math.atan2(x, z); const sh = Math.max(0, Math.cos(a - .5)) * Math.exp(-Math.pow((v - .32) / .2, 2)); c.copy(bc).lerp(lo, clamp(v * .55 + .15 * Math.sin(a * 5 + (seed || 0)), 0, 1)).lerp(hi, sh * .55); });
}
// 下颌收窄(头球与脸片共用)
function shapeHead(g) { const p = g.attributes.position; for (let i = 0; i < p.count; i++) { const y = p.getY(i); if (y < 0) { const k = 1 - .26 * Math.pow(Math.min(1, -y / .13), 1.4); p.setX(i, p.getX(i) * k); p.setZ(i, p.getZ(i) * (k * .5 + .5)); } } g.computeVertexNormals(); return g; }
// 刺绣纹样(灰阶, 乘以饰边色): cloud 祥云 / wave 海水江崖 / key 回纹
function trimTex(kind) {
  return G('trimtex' + kind, () => {
    const W = 256, H = 64, c = document.createElement('canvas'); c.width = W; c.height = H; const g = c.getContext('2d');
    g.fillStyle = '#d6d6d6'; g.fillRect(0, 0, W, H); g.lineWidth = 3; g.lineCap = g.lineJoin = 'round';
    if (kind === 'wave') { for (let r = 0; r < 3; r++) for (let x = -16 + (r % 2) * 16; x < W + 32; x += 32) { for (let k = 0; k < 3; k++) { g.strokeStyle = k === 1 ? '#ffffff' : k === 2 ? '#9a9a9a' : '#bdbdbd'; g.beginPath(); g.arc(x, 14 + r * 18 + 14, 15 - k * 4.5, Math.PI, 0); g.stroke(); } } }
    else if (kind === 'key') { g.strokeStyle = '#8c8c8c'; g.beginPath(); for (let x = 0; x < W; x += 32) { g.moveTo(x + 2, 52); g.lineTo(x + 2, 12); g.lineTo(x + 26, 12); g.lineTo(x + 26, 40); g.lineTo(x + 14, 40); g.lineTo(x + 14, 26); } g.stroke(); }
    else { for (let x = 16; x < W + 40; x += 44) { const y = 32 + ((x / 44 | 0) % 2 ? 6 : -6); g.strokeStyle = '#8f8f8f'; g.beginPath(); g.arc(x, y, 9, 0, 5.2); g.stroke(); g.beginPath(); g.arc(x + 16, y + 6, 6, Math.PI, Math.PI * 2.8); g.stroke(); g.beginPath(); g.moveTo(x - 14, y + 11); g.quadraticCurveTo(x, y + 16, x + 24, y + 11); g.stroke(); g.strokeStyle = '#fff'; g.lineWidth = 1.6; g.beginPath(); g.arc(x, y, 4, 0, 5); g.stroke(); g.lineWidth = 3; } }
    g.strokeStyle = '#ffffff'; g.lineWidth = 2; g.beginPath(); g.moveTo(0, 2); g.lineTo(W, 2); g.moveTo(0, H - 2); g.lineTo(W, H - 2); g.stroke();
    const t = new T.CanvasTexture(c); t.wrapS = t.wrapT = T.RepeatWrapping; t.encoding = T.sRGBEncoding; t.anisotropy = 4; return t;
  });
}
const bandGeo = (r0, r1, h, rep, seg) => G('band' + r0 + '_' + r1 + '_' + h + '_' + rep, () => { const g = new T.CylinderGeometry(r0, r1, h, seg || 20, 1, true); const uv = g.attributes.uv; for (let i = 0; i < uv.count; i++) uv.setX(i, uv.getX(i) * rep); return g; });
const skullGeo = () => G('skullg', () => { const a = new T.SphereGeometry(.03, 8, 6).translate(0, .004, 0), j = new T.BoxGeometry(.03, .016, .024).translate(0, -.03, .004);
  const e1 = new T.SphereGeometry(.0085, 5, 4).translate(-.012, 0, .025), e2 = new T.SphereGeometry(.0085, 5, 4).translate(.012, 0, .025);
  const parts = [a, j, e1, e2].map((q, i) => { q = q.index ? q.toNonIndexed() : q; q.deleteAttribute('uv'); return paint(q, (c) => { if (i > 1) c.setRGB(.05, .04, .06); else c.setRGB(.86, .82, .73); }); });
  const pos = [], nor = [], col = []; for (const q of parts) { pos.push(...q.attributes.position.array); nor.push(...q.attributes.normal.array); col.push(...q.attributes.color.array); }
  const g = new T.BufferGeometry(); g.setAttribute('position', new T.Float32BufferAttribute(pos, 3)); g.setAttribute('normal', new T.Float32BufferAttribute(nor, 3)); g.setAttribute('color', new T.Float32BufferAttribute(col, 3)); return g; });

// 魇雾兜帽阴影脸: 深色渐隐椭圆 + 发光斜眼
function mistFaceTex(col) {
  const W = 256, H = 256, c = document.createElement('canvas'); c.width = W; c.height = H; const g = c.getContext('2d'), hx = '#' + new T.Color(col).getHexString();
  const gr = g.createRadialGradient(W / 2, H * .5, 6, W / 2, H * .5, W * .52); gr.addColorStop(0, 'rgba(4,2,8,.97)'); gr.addColorStop(.62, 'rgba(6,3,10,.92)'); gr.addColorStop(1, 'rgba(6,3,10,0)'); g.fillStyle = gr; g.fillRect(0, 0, W, H);
  for (const sd of [-1, 1]) { const x = W / 2 + sd * 46, y = H * .5; g.shadowColor = hx; g.shadowBlur = 16; g.fillStyle = hx; g.beginPath(); g.moveTo(x - sd * 22, y + 8); g.quadraticCurveTo(x, y - 6, x + sd * 26, y - 14); g.quadraticCurveTo(x + sd * 6, y + 10, x - sd * 22, y + 8); g.fill(); g.shadowBlur = 0; g.fillStyle = '#fff'; g.beginPath(); g.ellipse(x - sd * 2, y - 1, 9, 2.6, sd * -.3, 0, 7); g.fill(); }
  const t = new T.CanvasTexture(c); t.encoding = T.sRGBEncoding; return t;
}
/* 脸贴图: 透明底, 画眼(渐变虹膜+高光)、眉、口、腮红、鼻影。m 男 f 女 o 老者; eye=虹膜色 */
function faceTex(kind, brow, eye) {
  const W = 512, H = 512, c = document.createElement('canvas'); c.width = W; c.height = H; const g = c.getContext('2d');
  const hex = (v) => '#' + (v >>> 0).toString(16).padStart(6, '0');
  const ink = '#2a1c1c', bc = brow ? hex(brow) : (kind === 'o' ? '#f4f2ee' : '#241a1a');
  const iris = new T.Color(eye || (kind === 'f' ? 0x5aa0d8 : kind === 'o' ? 0x6a5a48 : 0x3a6a8a)), irD = '#' + iris.clone().multiplyScalar(.35).getHexString(), irM = '#' + iris.getHexString(), irL = '#' + iris.clone().lerp(new T.Color(0xffffff), .55).getHexString();
  const eyeY = H * .45, ex = [W * .5 - W * .205, W * .5 + W * .205], S = 2;
  { const gr = g.createLinearGradient(0, 0, 0, H * .3); gr.addColorStop(0, 'rgba(120,70,60,.30)'); gr.addColorStop(1, 'rgba(120,70,60,0)'); g.fillStyle = gr; g.fillRect(0, 0, W, H * .3); }
  for (const x of ex) { const sd = x < W / 2 ? -1 : 1, gr = g.createLinearGradient(x + sd * W * .2, 0, x + sd * W * .08, 0); gr.addColorStop(0, 'rgba(110,70,60,.22)'); gr.addColorStop(1, 'rgba(110,70,60,0)'); g.fillStyle = gr; g.fillRect(Math.min(x + sd * W * .2, x + sd * W * .08), H * .3, W * .12, H * .5); }
  { const k = kind === 'f' ? .5 : kind === 'o' ? .18 : .26; for (const x of ex) { const gr = g.createRadialGradient(x, H * .67, 0, x, H * .67, W * .12); gr.addColorStop(0, `rgba(236,110,110,${k})`); gr.addColorStop(1, 'rgba(236,110,110,0)'); g.fillStyle = gr; g.fillRect(x - W * .13, H * .5, W * .26, H * .3); } }
  ex.forEach((x, i) => {
    const sd = i ? 1 : -1, ew = (kind === 'f' ? 31 : kind === 'o' ? 24 : 28) * S, eh = (kind === 'f' ? 19 : kind === 'o' ? 7 : 14) * S;
    g.strokeStyle = 'rgba(120,80,70,.32)'; g.lineWidth = 2.5 * S; g.beginPath(); g.ellipse(x, eyeY - 4 * S, ew * .95, eh * 1.25, 0, Math.PI * 1.1, Math.PI * 1.88); g.stroke();
    g.save(); g.beginPath(); g.ellipse(x, eyeY, ew, eh, 0, 0, 7); g.clip();
    const wg = g.createLinearGradient(0, eyeY - eh, 0, eyeY + eh); wg.addColorStop(0, '#d9d2cd'); wg.addColorStop(.35, '#fbf6f0'); wg.addColorStop(1, '#fffaf5'); g.fillStyle = wg; g.fillRect(x - ew, eyeY - eh, ew * 2, eh * 2);
    const ir = eh * (kind === 'o' ? 1.05 : 1.12), ix = x - sd * 1.5 * S, iy = eyeY + eh * .06;
    const ig = g.createLinearGradient(0, iy - ir, 0, iy + ir); ig.addColorStop(0, irD); ig.addColorStop(.55, irM); ig.addColorStop(1, irL);
    g.fillStyle = ig; g.beginPath(); g.ellipse(ix, iy, ir * .86, ir, 0, 0, 7); g.fill();
    g.fillStyle = '#0c0a10'; g.beginPath(); g.ellipse(ix, iy - ir * .02, ir * .38, ir * .5, 0, 0, 7); g.fill();
    const rg = g.createRadialGradient(ix, iy + ir * .55, 0, ix, iy + ir * .55, ir * .6); rg.addColorStop(0, 'rgba(255,255,255,.55)'); rg.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = rg; g.fillRect(ix - ir, iy, ir * 2, ir);
    g.fillStyle = '#fff'; g.beginPath(); g.ellipse(ix - ir * .34, iy - ir * .42, Math.max(3, ir * .24), Math.max(3.5, ir * .28), 0, 0, 7); g.fill();
    g.beginPath(); g.arc(ix + ir * .36, iy + ir * .32, Math.max(1.8, ir * .11), 0, 7); g.fill();
    g.restore();
    g.strokeStyle = ink; g.lineCap = 'round'; g.lineWidth = (kind === 'f' ? 6.5 : 5) * S * .75;
    g.beginPath(); g.ellipse(x, eyeY, ew + 1, eh + 1, 0, Math.PI * 1.03, Math.PI * 1.97); g.stroke();
    if (kind === 'f') { g.lineWidth = 4.2 * S * .75; g.beginPath(); g.moveTo(x + sd * ew, eyeY - 2); g.quadraticCurveTo(x + sd * (ew + 10 * S), eyeY - 7 * S, x + sd * (ew + 15 * S), eyeY - 15 * S); g.stroke(); for (let k = 0; k < 3; k++) { g.lineWidth = 2.2 * S * .75; g.beginPath(); g.moveTo(x + sd * (ew * (.45 + k * .22)), eyeY - eh * (.95 - k * .08)); g.lineTo(x + sd * (ew * (.5 + k * .24) + 5 * S), eyeY - eh * (1.25 - k * .1) - 4 * S); g.stroke(); } }
    g.strokeStyle = 'rgba(70,40,40,.38)'; g.lineWidth = 1.6 * S; g.beginPath(); g.ellipse(x, eyeY, ew * .9, eh * .98, 0, Math.PI * .12, Math.PI * .88); g.stroke();
    if (kind === 'o') { g.lineWidth = 2; g.strokeStyle = 'rgba(90,60,50,.5)'; g.beginPath(); g.arc(x, eyeY + 14 * S, ew * .8, Math.PI * .15, Math.PI * .85); g.stroke(); }
    const by = H * (kind === 'f' ? .27 : .285), bw = (kind === 'f' ? 31 : 37) * S, th = (kind === 'o' ? 12 : kind === 'f' ? 4.6 : 8.5) * S * .75, lift = kind === 'f' ? 9 * S : kind === 'm' ? -4 * S : 5 * S;
    const bg = g.createLinearGradient(x - sd * bw * .75, 0, x + sd * bw * .95, 0); bg.addColorStop(0, bc + 'aa'); bg.addColorStop(.45, bc); bg.addColorStop(1, bc + '22'); g.fillStyle = bg; g.beginPath();
    g.moveTo(x - sd * bw * .75, by + 3 * S); g.quadraticCurveTo(x, by - 9 * S - Math.abs(lift) * .2, x + sd * bw * .95, by + lift); g.quadraticCurveTo(x, by - 2 * S, x - sd * bw * .75, by + 3 * S + th); g.fill();
  });
  g.strokeStyle = 'rgba(130,80,70,.38)'; g.lineWidth = 3.4 * S; g.lineCap = 'round'; g.beginPath(); g.moveTo(W * .5 - 5 * S, H * .55); g.quadraticCurveTo(W * .5 + 7 * S, H * .64, W * .5 - 4 * S, H * .67); g.stroke();
  { const gr = g.createRadialGradient(W * .5, H * .58, 0, W * .5, H * .58, 14 * S); gr.addColorStop(0, 'rgba(255,255,255,.28)'); gr.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = gr; g.fillRect(W * .5 - 20 * S, H * .5, 40 * S, 40 * S); }
  const lc = kind === 'f' ? '#c0505a' : '#9a4a46', my = H * .81, mw = (kind === 'f' ? 15 : 18) * S;
  g.fillStyle = kind === 'f' ? 'rgba(214,100,110,.7)' : 'rgba(190,110,100,.4)'; g.beginPath(); g.moveTo(W * .5 - mw * .8, my + 2 * S); g.quadraticCurveTo(W * .5, my + (kind === 'o' ? 5 : 11) * S, W * .5 + mw * .8, my + 2 * S); g.quadraticCurveTo(W * .5, my + 3 * S, W * .5 - mw * .8, my + 2 * S); g.fill();
  g.strokeStyle = lc; g.lineWidth = (kind === 'f' ? 4.5 : 3.6) * S * .75; g.beginPath(); g.moveTo(W * .5 - mw, my); g.quadraticCurveTo(W * .5 - mw * .3, my - 3 * S, W * .5, my); g.quadraticCurveTo(W * .5 + mw * .3, my - 3 * S, W * .5 + mw, my); g.stroke();
  if (kind === 'o') { g.strokeStyle = 'rgba(110,80,70,.3)'; g.lineWidth = 2; for (const x of [W * .3, W * .7]) { g.beginPath(); g.moveTo(x - 20 * S, H * .68); g.quadraticCurveTo(x, H * .72, x + 20 * S, H * .68); g.stroke(); } }
  g.globalCompositeOperation = 'destination-in'; { const m = g.createRadialGradient(W / 2, H * .5, W * .26, W / 2, H * .5, W * .56); m.addColorStop(0, 'rgba(0,0,0,1)'); m.addColorStop(.62, 'rgba(0,0,0,1)'); m.addColorStop(1, 'rgba(0,0,0,0)'); g.fillStyle = m; g.fillRect(0, 0, W, H); }
  const t = new T.CanvasTexture(c); t.encoding = T.sRGBEncoding; t.anisotropy = 4; return t;
}

QY.makeRig = function (o) {
  o = Object.assign({ robe: 0xeef2f8, trim: 0x4aa3c8, hair: 0x15181f, skin: 0xf0d3b8, boots: 0x2a2e36, scale: 1, puppet: false, crown: false, cape: 0, glow: 0x9fe8ff,
    female: false, longHair: false, ribbon: false, evil: '', mask: false, heavy: false, hunch: false,
    hairStyle: '', beard: 0, staff: 0, pins: false, headband: 0, pendant: 0x8fe0bc, outer: 0, belt: 0, inner: 0, elder: false, brow: 0, eye: 0, pattern: '' }, o);
  const human = !o.puppet && !o.evil, evM = o.evil === 'mist', evB = o.evil === 'blood', evG = o.evil === 'ghost', evil = !!o.evil;
  if (evG && !o.cape) o.cape = tint(o.robe, .7);
  const hs = evM ? 1.08 : evG ? 1.06 : 1, bw = evM ? .88 : evB ? 1.15 : evG ? .9 : 1;
  const sk = o.female ? 1.15 : evM ? 1.1 : evG ? .9 : 1, skW = o.female ? 1.12 : evM ? 1.05 : 1;
  const tw = o.female ? .88 : 1, shx = o.female ? .21 : .235, shy = .52 + (o.hunch ? .07 : 0);
  const sleeveK = o.female ? 1.25 : evM ? 1.15 : evG ? .62 : 1;
  const pat = o.pattern || (evil ? 'key' : o.female ? 'wave' : 'cloud');
  const M = (c, e) => new T.MeshStandardMaterial(Object.assign({ color: c, roughness: .85, side: T.DoubleSide }, e || {}));
  const mRobe = M(o.robe), mTrim = M(o.trim), mSkin = M(o.skin), mWhite = M(0xffffff), mBoot = M(o.boots);
  const mGold = M(0xe6c068, { metalness: .55, roughness: .38 });
  const add = (p, g, m, x = 0, y = 0, z = 0) => { const k = new T.Mesh(g, m); k.position.set(x, y, z); k.castShadow = true; p.add(k); return k; };
  const grps = [];
  const grp = (p, x = 0, y = 0, z = 0) => { const g = new T.Group(); g.position.set(x, y, z); p.add(g); grps.push(g); return g; };
  const mIn = M(o.inner || lighten(o.robe, .5)), mBelt = M(o.belt || tint(o.trim, .55));
  const mTex = (rep) => new T.MeshStandardMaterial({ color: new T.Color(o.trim).multiplyScalar(1.12), map: trimTex(pat), roughness: .8, side: T.DoubleSide });
  const hairC = new T.Color(o.hair), hairHi = hairC.clone().lerp(new T.Color(0xb8cce8), .4);
  const hairPaint = (c, x, y, z) => { const r = Math.hypot(x, y, z) || 1, a = Math.atan2(x, z), st = Math.sin(a * 16 + y * 40) * .5 + .5, band = Math.exp(-Math.pow((y / r - .6) / .13, 2)) * (Math.cos(a - .5) * .4 + .6); c.copy(hairC).multiplyScalar(.8 + .3 * st).lerp(hairHi, band * .45); };
  const hgeo = (key, f) => G(key + '|' + o.hair, () => paint(f(), (c, x, y, z, i) => hairPaint(c, x, y, z)));
  let pend = null;

  const root = new T.Group();
  const body = grp(root, 0, .92, 0);
  const torso = grp(body);
  // ---------- 躯干: 收腰胸廓放样 + 肩线 + 交领层叠 ----------
  const bodProf = o.female ? [[.6, .07], [.565, .14], [.51, .185], [.42, .2], [.34, .178], [.2, .15], [.0, .168]] : [[.6, .07], [.565, .15], [.51, .2], [.4, .205], [.26, .185], [.12, .17], [.0, .175]];
  const bodR = (y) => { for (let i = 0; i < bodProf.length - 1; i++) { const a = bodProf[i], b = bodProf[i + 1]; if (y <= a[0] && y >= b[0]) return lerp(b[1], a[1], (y - b[0]) / (a[0] - b[0])); } return .17; };
  const tz = tw * (o.female ? .93 : .97);
  add(torso, G('bod' + o.female, () => tube(bodProf, { seg: 16, folds: 5, amp: .03, tone: .2 })), mRobe).scale.set(tw, 1, tz);
  add(torso, G('shy', () => new T.CapsuleGeometry(.058, .3, 4, 10).rotateZ(Math.PI / 2)), mRobe, 0, .535, 0).scale.set(tw * 1.05, 1, 1.05);   // 圆润肩线
  if (!o.puppet) add(torso, new T.OctahedronGeometry(.04), M(0x7fe8c0, { emissive: 0x2a8a6a }), .1, -.06, .2);
  if (human) {
    // 交领右衽: 内衬(浅) + 饰边(饰边色)两层条带, 贴着胸廓; 立领 + 领口饰线
    const lap = (sx, ex, lay, w, mat, curve) => { const pts = []; for (let i = 0; i <= 8; i++) { const t = i / 8, y = lerp(.6, .05, t), x = lerp(sx, ex, t) + Math.sin(t * Math.PI) * curve, r = bodR(y) * 1.03; pts.push([x, y, r * tz * Math.sqrt(Math.max(.05, 1 - Math.pow(x / (r * tw), 2))) + lay]); } add(torso, strip(pts, w), mat); };
    const kk = o.female ? 0 : 1;
    lap(-.065, .075, .006, .06, mIn, -.012); lap(-.065, .075, .0075, .03, mTrim, -.012);
    lap(.065, -.07, .012, .06, mIn, .012); lap(.065, -.07, .0135, .03, mTrim, .012);
    add(torso, G('collar', () => tube([[.675, .075], [.6, .092]], { seg: 14, folds: 0, tone: 0 })), mIn);
    add(torso, G('collarT', () => tube([[.675, .077], [.66, .08]], { seg: 14, folds: 0, tone: 0 })), mTrim);
    if (o.outer) {   // 罩衫: 开口褶袍, 前襟饰边
      const mO = M(o.outer);
      add(torso, G('outer' + o.female, () => cloth(.222, .206, .42, { seg: 18, rows: 3, folds: 8, amp: .035 })), mO, 0, .31, 0).scale.set(tw, 1, tz);
      [-1, 1].forEach(s => { const c = add(torso, new T.BoxGeometry(.03, .4, .012), mTrim, s * .075, .33, .215 * tw); c.rotation.z = -s * .1; });
    }
    // 腰封: 宽腰带(折痕) + 云纹饰边 + 金玉带扣 + 双垂带(燕尾)
    add(torso, G('obi', () => tube([[.07, .196], [.03, .207], [-.025, .2]], { seg: 18, folds: 14, amp: .012, tone: .35 })), mBelt).scale.set(tw, 1, tz);
    [.07, -.025].forEach(y => { const t = add(torso, G('obt', () => new T.TorusGeometry(.2, .006, 4, 20)), mGold, 0, y, 0); t.rotation.x = Math.PI / 2; t.scale.set(tw, tz, 1); });
    add(torso, G('buckle', () => new T.CylinderGeometry(.05, .05, .02, 6).rotateX(Math.PI / 2)), mGold, 0, .025, .205 * tz);
    add(torso, G('bjade', () => new T.SphereGeometry(.024, 8, 6).scale(1, 1, .5)), M(o.pendant, { emissive: tint(o.pendant, .25), roughness: .3 }), 0, .025, .216 * tz);
    [-1, 1].forEach(s => {
      const pts = [[0, -.0, 0], [s * .012, -.1, 0], [s * .03, -.2, 0], [s * .05, -.27, 0]].map(p => [p[0], p[1], .21 * tz]);
      add(torso, strip(pts, .04), mBelt); add(torso, strip([[s * .05, -.27, .21 * tz], [s * .03, -.2, .21 * tz]], .01), mGold);
      const tip = add(torso, G('swt', () => new T.ConeGeometry(.02, .05, 3).rotateX(Math.PI)), mBelt, s * .052, -.29, .21 * tz); tip.scale.z = .3;
    });
    if (o.pendant) {   // 玉璧佩 + 丝绦流苏(随步摆动)
      pend = grp(torso, -.13, .01, .2 * tz);
      add(pend, new T.CylinderGeometry(.004, .004, .14, 4), mBelt, 0, -.07, 0);
      const jd = add(pend, G('bi', () => new T.TorusGeometry(.03, .012, 6, 14)), M(o.pendant, { emissive: tint(o.pendant, .25), roughness: .35 }), 0, -.18, 0);
      add(pend, G('bic', () => new T.CylinderGeometry(.014, .014, .012, 8).rotateX(Math.PI / 2)), mGold, 0, -.18, 0);
      add(pend, G('bik', () => new T.SphereGeometry(.014, 6, 5)), mGold, 0, -.145, 0);
      const mRed = M(0xb8383a); for (let k = -2; k <= 2; k++) add(pend, G('tsl', () => new T.CylinderGeometry(.003, .006, .13, 4)), mRed, k * .007, -.28, 0).rotation.z = -k * .04;
      add(pend, G('tsk', () => new T.SphereGeometry(.011, 6, 5)), mRed, 0, -.218, 0);
    }
  }
  add(torso, new T.CylinderGeometry(.06, .07, .12, 8), mSkin, 0, .62, 0); // 颈
  // ---------- 下裳: 褶裙 + 里裙 + 前襟中缝 ; 裙摆(hem)独立摆动 ----------
  const skirt = grp(body, 0, 0, 0);
  const hemY = -.42 * sk, hemH = .36 * sk;
  add(skirt, G('sk' + sk + skW, () => tube([[.02, .19], [-.12 * sk, .215 * skW], [-.27 * sk, .255 * skW], [-.42 * sk, .295 * skW]], { seg: 18, folds: 9, amp: .03, ph: .5, tone: .22 })), mRobe, 0, 0, 0);
  if (human) {
    const fp = []; for (let i = 0; i <= 6; i++) { const t = i / 6, y = lerp(.0, -.42 * sk, t), r = lerp(.2, .295 * skW, t); fp.push([0, y, r + .008]); }
    add(skirt, strip(fp, .16), mIn); add(skirt, strip(fp.map(p => [p[0], p[1], p[2] + .003]), .02), mTrim, 0, 0, 0).position.x = .08; add(skirt, strip(fp.map(p => [p[0], p[1], p[2] + .003]), .02), mTrim, 0, 0, 0).position.x = -.08;
  }
  const hem = grp(skirt, 0, hemY, 0), hemBot = -hemH;
  if (human) add(hem, strip([[0, 0, .295 * skW + .008], [0, hemBot * .5, .345 * skW + .008], [0, hemBot, .39 * skW + .008]], .16), mIn);
  add(hem, G('hem' + sk + skW + evil, () => tube([[0, .3 * skW], [hemBot * .33, .33 * skW], [hemBot * .66, .36 * skW], [hemBot, .39 * skW]], { seg: 20, folds: 10, amp: .06, ph: 1.1, hemW: evil ? 14 : 8, hemDrop: evil ? .05 : .018, tone: .26 })), mRobe);
  if (human) add(hem, G('hemi' + sk + skW, () => tube([[0, .27 * skW], [hemBot * .5, .335 * skW], [hemBot - .035, .385 * skW]], { seg: 16, folds: 11, amp: .05, ph: 2, tone: .2 })), mIn, 0, 0, 0).scale.set(.97, 1, .97);
  { const b = add(hem, bandGeo(.37 * skW, .385 * skW, .07, 5 * skW, 24), mTex(), 0, hemBot + .075, 0); b.castShadow = false; }
  add(hem, G('hemt' + skW, () => new T.TorusGeometry(.386 * skW, .012, 6, 24)), mGold, 0, hemBot + .02, 0).rotation.x = Math.PI / 2;
  const fogs = [];
  if (evM) {   // 雾都: 云雾披裙(两层半透明撕裂雾带, 缓慢旋转)
    const fm = [0, 1].map(i => new T.MeshStandardMaterial({ color: lighten(o.trim, .55), emissive: o.trim, emissiveIntensity: .35, roughness: 1, transparent: true, opacity: .2 - i * .06, side: T.DoubleSide, depthWrite: false }));
    [0, 1].forEach(i => { const f = add(hem, G('fog' + i + sk, () => tube([[.08, .33], [hemBot * .5, .46 + i * .1], [hemBot - .1 - i * .06, .58 + i * .14]], { seg: 20, folds: 5, amp: .12, ph: i * 2, hemW: 10 + i * 3, hemDrop: .14, tone: 0 })), fm[i], 0, 0, 0); f.castShadow = false; f.renderOrder = 2; fogs.push(f); });
  }
  if (evG) for (let i = 0; i < 6; i++) { const a = i / 6 * Math.PI * 2, c = add(hem, ragged(.2, .32, 5), M(tint(o.robe, .85)), Math.sin(a) * .39, hemBot + .1, Math.cos(a) * .39); c.rotation.y = a; c.castShadow = false; }
  let tail = null, hairs = null;
  // ---------- 头 ----------
  const head = grp(torso, 0, .74, 0);
  add(head, G('head', () => shapeHead(new T.SphereGeometry(.125, 18, 13))), mSkin).scale.y = 1.08;
  const mHairW = mWhite;
  if (o.puppet) {
    add(head, new T.SphereGeometry(.132, 12, 8, 0, Math.PI * 2, 0, Math.PI * .45), M(o.hair));
    const t = add(head, new T.PlaneGeometry(.09, .22), new T.MeshBasicMaterial({ color: 0xf2dc7a, side: T.DoubleSide }), 0, .02, .128);
    t.material.map = null; add(head, new T.PlaneGeometry(.04, .12), new T.MeshBasicMaterial({ color: 0xb02020 }), 0, .02, .132);
  } else {
    add(head, hgeo('hcap' + human, () => new T.SphereGeometry(.134, 18, 8, 0, Math.PI * 2, 0, Math.PI * (human ? .31 : .46))), mHairW).scale.y = 1.08;
    add(head, hgeo('hback', () => new T.SphereGeometry(.134, 16, 10, Math.PI, Math.PI, 0, Math.PI * .8)), mHairW).scale.y = 1.08;
    const eye = new T.MeshBasicMaterial({ color: 0x1a1c22 });
    if (human) {   // 脸: 贴合头球前部的弧面片 + 渐变虹膜/睫/眉/唇/腮红
      const fk = o.elder ? 'o' : o.female ? 'f' : 'm';
      const fm = G('fmat' + fk + (o.brow || 0) + '_' + (o.eye || 0), () => new T.MeshBasicMaterial({ map: faceTex(fk, o.brow, o.eye), transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 }));
      const fc = add(head, G('fpatch2', () => shapeHead(new T.SphereGeometry(.1262, 16, 10, Math.PI / 2 - .78, 1.56, Math.PI * .33, Math.PI * .37))), fm); fc.scale.y = 1.08; fc.castShadow = false;
      [-1, 1].forEach(s => add(head, G('ear', () => new T.SphereGeometry(.026, 6, 5)), mSkin, s * .124, -.005, .005).scale.set(.5, 1, .8));
    } else {
      [-1, 1].forEach(s => { add(head, new T.BoxGeometry(.03, .014, .01), eye, s * .045, .01, .118); add(head, new T.BoxGeometry(.04, .008, .01), M(o.hair), s * .045, .04, .118); });
      add(head, new T.BoxGeometry(.03, .006, .01), M(0xb86a60), 0, -.05, .12);
    }
    if (human) {   // 发量: 前刘海(尖梢发束) + 鬓发 + 后发体积
      const hy = o.hairStyle;
      for (let i = -3; i <= 3; i++) {
        const a = i * .3 + .08, len = .05 + .018 * Math.abs(i % 3) + (Math.abs(i) >= 3 ? .045 : 0), b = add(head, G('bang' + i + o.hair + len, () => lock(len, .022, .003, o.hair, .4, i * 1.3, 2)), mHairW, Math.sin(a) * .117, .108 - Math.abs(i) * .01, Math.cos(a) * .085 + .004);
        b.rotation.set(-.3 - Math.abs(i) * .03, a * .85, -i * .1 - Math.sign(i) * .12);
      }
      [-1, 1].forEach(s => { const lk = add(head, G('lock' + o.hair, () => lock(.17, .024, .006, o.hair, .5, 2, 3)), mHairW, s * .121, .0, .035); lk.rotation.z = s * .05;
        if (o.female) { const l2 = add(head, G('lockF' + o.hair, () => lock(.3, .022, .004, o.hair, .45, 4, 4)), mHairW, s * .108, .03, .095); l2.rotation.set(-.06, 0, s * .1); } });
      add(head, hgeo('hvol', () => new T.SphereGeometry(.142, 16, 8, Math.PI, Math.PI, 0, Math.PI * .56)), mHairW, 0, .0, -.012).scale.set(1, 1.02, 1.04);
      if (hy === 'twin') [-1, 1].forEach(s => { add(head, hgeo('bun', () => new T.SphereGeometry(.058, 10, 8)), mHairW, s * .1, .14, -.02); add(head, G('bunr', () => new T.TorusGeometry(.05, .01, 5, 10)), mTrim, s * .1, .115, -.02).rotation.x = Math.PI / 2; });
      if (o.headband) { const hb = add(head, G('hband', () => new T.TorusGeometry(.136, .011, 5, 18)), M(o.headband), 0, .062, 0); hb.rotation.x = Math.PI / 2 - .12; hb.scale.set(1, 1.02, 1.04); }
      if (o.pins) {   // 发簪 + 步摇(垂珠) + 珠花
        const pk = M(0xf0a8b8);
        [-1, 1].forEach(s => { const pn = add(head, G('pin', () => new T.CylinderGeometry(.005, .005, .2, 4)), mGold, s * .06, .165, -.045); pn.rotation.z = -s * 1.15; add(head, G('pinb', () => new T.SphereGeometry(.014, 6, 5)), mGold, s * .15, .205, -.045);
          for (let k = 0; k < 3; k++) add(head, G('pinbead', () => new T.SphereGeometry(.007, 5, 4)), k === 2 ? M(o.pendant) : mGold, s * (.152 + k * .004), .185 - k * .022, -.045); });
        for (let k = 0; k < 5; k++) { const a = k / 5 * Math.PI * 2; add(head, G('pet', () => new T.SphereGeometry(.016, 5, 4)), pk, .1 + Math.cos(a) * .024, .115 + Math.sin(a) * .024, .075); }
        add(head, G('petc', () => new T.SphereGeometry(.012, 5, 4)), mGold, .1, .115, .082);
      }
      if (o.beard) {   // 长须: 髭 + 颔下长髯两节
        const mb = M(o.beard);
        [-1, 1].forEach(s => { const m2 = add(head, G('stach', () => new T.CylinderGeometry(.004, .014, .07, 5)), mb, s * .03, -.032, .128); m2.rotation.z = s * 1.2; });
        add(head, G('bd1', () => new T.CylinderGeometry(.075, .03, .16, 7)), mb, 0, -.09, .085).scale.z = .6;
        add(head, G('bd2', () => new T.ConeGeometry(.045, .3, 6)), mb, 0, -.26, .105).rotation.x = Math.PI;
        [-1, 1].forEach(s => add(head, G('bsd', () => new T.CylinderGeometry(.022, .03, .12, 5)), mb, s * .1, -.04, .06));
      }
    }
    if (!evil && !(human && (o.hairStyle === 'short' || o.hairStyle === 'twin'))) {
      add(head, hgeo('knot', () => new T.SphereGeometry(.058, 12, 10)), mHairW, 0, .15, -.03);
      if (human && !o.female) {   // 玉冠: 束发小冠 + 金箍 + 玉簪横穿 + 冠前玉饰
        const jm = M(lighten(o.trim, .35), { emissive: tint(o.trim, .15), roughness: .35 });
        add(head, G('guan', () => new T.CylinderGeometry(.044, .058, .06, 12)), jm, 0, .162, -.03);
        add(head, G('guanr', () => new T.TorusGeometry(.056, .008, 6, 14)), mGold, 0, .137, -.03).rotation.x = Math.PI / 2;
        add(head, G('guant', () => new T.ConeGeometry(.034, .06, 8)), jm, 0, .222, -.03);
        add(head, G('guang', () => new T.SphereGeometry(.014, 6, 5)), mGold, 0, .17, .03);
        const pn = add(head, G('gpin', () => new T.CylinderGeometry(.007, .007, .24, 5)), mGold, 0, .165, -.03); pn.rotation.z = Math.PI / 2;
        [-1, 1].forEach(s => add(head, G('gpb', () => new T.SphereGeometry(.014, 6, 5)), jm, s * .12, .165, -.03));
      } else if (!human) {
        add(head, new T.TorusGeometry(.05, .012, 6, 10), mTrim, 0, .125, -.03).rotation.x = Math.PI / 2;
        add(head, new T.CylinderGeometry(.008, .008, .22, 5), o.crown ? M(0xe0b050, { emissive: 0x805010 }) : mTrim, 0, .15, -.03).rotation.z = Math.PI / 2;
        if (o.crown) add(head, new T.ConeGeometry(.07, .12, 5), M(0xe0b050, { emissive: 0x805010 }), 0, .21, -.03);
      } else {   // 女: 发髻珠环 + 玉簪
        add(head, G('fring', () => new T.TorusGeometry(.052, .011, 6, 12)), mTrim, 0, .128, -.03).rotation.x = Math.PI / 2;
        add(head, G('fcone', () => new T.ConeGeometry(.03, .08, 6)), mTrim, 0, .215, -.03);
      }
    }
    if (o.longHair) {  // 披肩长发: 中束 3 节 + 两侧长束, 束内竖纹与高光
      const mk = (x, z, n, len, r0, r1, rz, key, flat) => {
        let p = grp(head, x, .05, z); const c = [];
        for (let i = 0; i < n; i++) { const g = grp(p, 0, i ? -len : 0, 0); const ra = r0 + (r1 - r0) * i / n, rb = r0 + (r1 - r0) * (i + 1) / n; add(g, G(key + i + '|' + o.hair, () => lock(len + .02, ra, i === n - 1 ? Math.max(.006, rb * .35) : rb, o.hair, flat || .55, i * 1.7 + x * 9, 3)), mHairW, 0, 0, 0); c.push({ g, rz }); p = g; }
        return c;
      };
      hairs = [mk(0, -.15, 2, .42, .088, .06, 0, 'hm'), mk(-.1, -.14, 1, .5, .052, .012, .12, 'hs', .5), mk(.1, -.14, 1, .5, .052, .012, -.12, 'hs', .5)];
      { const rb = new T.MeshStandardMaterial({ color: o.trim, roughness: .7, side: T.DoubleSide }); [-1, 1].forEach(s => { const r = add(hairs[0][0].g, G('hrib', () => new T.PlaneGeometry(.026, .55)), rb, s * .05, -.28, -.07); r.rotation.z = s * .08; r.castShadow = false; }); }
    }
    // 发辫(3 节)
    if (!o.longHair && !evM && !evB && !(human && (o.hairStyle === 'short' || o.hairStyle === 'twin'))) {
      tail = []; let par = grp(head, 0, .07, -.12);
      for (let i = 0; i < 3; i++) { const g = grp(par, 0, i ? -.2 : 0, 0); add(g, G('tail' + i + o.hair, () => lock(.21, .04 - i * .008, .034 - i * .008, o.hair, .9, i * 2, 3)), mHairW, 0, 0, 0); tail.push(g); par = g; }
    }
    if (evM) {  // 魇雾: 兜帽(带尾) + 面部阴影 + 发光双眼 + 骨刺冠
      const hm = Mc(o.cape || o.robe, { side: T.DoubleSide }, 'hood');
      add(head, G('hood', () => new T.SphereGeometry(.17, 16, 12, Math.PI / 2 + .65, Math.PI * 2 - 1.3, 0, Math.PI * .72)), hm, 0, .02, -.02);
      add(head, G('hoodt', () => new T.ConeGeometry(.1, .32, 8).rotateX(Math.PI / 2 + .5)), hm, 0, -.04, -.26);
      { const fm = G('mface' + o.trim, () => new T.MeshBasicMaterial({ map: mistFaceTex(lighten(o.trim, .55)), transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 })); const fc = add(head, G('mpatch', () => new T.SphereGeometry(.15, 16, 10, Math.PI / 2 - .85, 1.7, Math.PI * .3, Math.PI * .42)), fm, 0, .0, -.0); fc.scale.y = 1.05; fc.castShadow = false; }
      for (let k = -2; k <= 2; k++) { const sp = add(head, G('hsp', () => new T.ConeGeometry(.012, .07, 4)), Mc(0xd8d2c0, null, 'bone'), k * .05, .175 - Math.abs(k) * .02, .1 - Math.abs(k) * .02); sp.rotation.x = -.5; sp.rotation.z = -k * .2; }
    }
    if (evB) {  // 血影: 带角头盔 + 面甲
      const mt = Mc(tint(o.trim, .55), { metalness: .55, roughness: .45 }, 'metal');
      add(head, G('helm', () => new T.SphereGeometry(.15, 14, 8, 0, Math.PI * 2, 0, Math.PI * .55)), mt, 0, .02, -.005).scale.y = 1.05;
      add(head, G('guard', () => new T.BoxGeometry(.19, .13, .03)), mt, 0, -.03, .125);
      add(head, G('crest', () => new T.BoxGeometry(.02, .1, .26)), mt, 0, .15, -.02);
      [-1, 1].forEach(s => {
        add(head, G('bey', () => new T.BoxGeometry(.04, .012, .01)), Mb(0xff3a20), s * .045, .012, .142);
        const h = add(head, G('horn', () => new T.ConeGeometry(.03, .2, 6)), Mc(0xcfc2a8, null, 'horn'), s * .13, .15, 0); h.rotation.z = -s * .75;
      });
    }
    if (evG) {  // 鬼手: 骷髅面具 + 额饰
      const bone = Mc(0xd8d2c0, null, 'bone');
      add(head, G('gmask', () => new T.BoxGeometry(.17, .19, .03)), bone, 0, .0, .125);
      [-1, 1].forEach(s => add(head, G('gmeye', () => new T.BoxGeometry(.04, .05, .01)), Mb(0x0a0a0c), s * .04, .02, .142));
      add(head, G('gcone', () => new T.ConeGeometry(.03, .08, 4)), Mc(o.trim, null, 'tr'), 0, .1, .14);
    }
  }
  // ---------- 手: 剑指(食指/中指并拢两节, 无名指/小指蜷握, 拇指压扣) ----------
  function makeHand(parent) {
    const h = grp(parent, 0, -.29, 0);
    add(h, G('palm', () => new T.CylinderGeometry(.036, .03, .09, 8).scale(1.1, 1, .55)), mSkin, 0, -.045, 0);
    add(h, G('wrist', () => new T.CylinderGeometry(.026, .03, .04, 7)), mSkin, 0, .005, 0);
    const finger = (x, l1, l2) => {
      add(h, G('f1' + l1, () => new T.CylinderGeometry(.0105, .0115, l1, 6)), mSkin, x, -.09 - l1 / 2, .002);
      const f2 = add(h, G('f2' + l2, () => new T.CylinderGeometry(.0072, .0100, l2, 6)), mSkin, x, -.09 - l1 - l2 / 2 + .002, .008); f2.rotation.x = -.1;
      add(h, G('ftip', () => new T.SphereGeometry(.0074, 6, 5)), mSkin, x, -.09 - l1 - l2 + .004, .011);
      add(h, G('fknu', () => new T.SphereGeometry(.0112, 6, 5)), mSkin, x, -.09 - l1, .004);
    };
    finger(-.0145, .055, .05); finger(.0125, .06, .054);
    [.036, .046].forEach((x, i) => { add(h, G('curl' + i, () => new T.CapsuleGeometry(.0105, .03, 3, 6)), mSkin, x, -.088 + i * .006, .012 + i * .004).rotation.z = .25; add(h, G('curlt' + i, () => new T.SphereGeometry(.0095, 6, 5)), mSkin, x - .004, -.066 + i * .006, .028 + i * .004); });
    const th = add(h, G('thumb', () => new T.CapsuleGeometry(.0105, .036, 3, 6)), mSkin, .014, -.07, .03); th.rotation.z = 1.2;
    const tip = new T.Object3D(); tip.position.set(0, -.21, 0); h.add(tip);
    const gl = new T.Sprite(new T.SpriteMaterial({ map: QY.glowTexture('rgba(255,255,255,1)', 'rgba(255,255,255,0)'), color: o.glow, blending: T.AdditiveBlending, depthWrite: false, transparent: true, opacity: 0 }));
    gl.scale.setScalar(.01); tip.add(gl);
    return { h, tip, gl };
  }
  function makeArm(side) {
    const sh = grp(torso, side * shx, shy, 0);
    add(sh, G('upa' + sleeveK, () => cloth(.052, .08, .3, { seg: 8, rows: 2, folds: 4, amp: .08, ph: side })), mRobe, 0, -.15, 0);
    if (human) add(sh, G('shc', () => new T.SphereGeometry(.07, 10, 8)), mRobe, 0, -.005, 0);
    const el = grp(sh, 0, -.3, 0);
    add(el, G('fore' + sleeveK, () => cloth(.078 * sleeveK, .1 * sleeveK, .15, { seg: 10, rows: 2, folds: 5, amp: .08, ph: 1 + side })), mRobe, 0, -.075, 0);
    if (o.puppet) add(el, new T.SphereGeometry(.05, 6, 6), mTrim, 0, 0, 0);
    const cuff = grp(el, 0, -.15, 0);   // 广袖袖口: 独立摆动
    add(cuff, G('cuffc' + sleeveK, () => tube([[0, .1 * sleeveK], [-.07, .122 * sleeveK], [-.145, .145 * sleeveK]], { seg: 12, folds: 6, amp: .09, ph: 2 + side, hemW: 8, hemDrop: .02, tone: .26, lining: 1.12 })), mRobe, 0, 0, 0);
    add(cuff, G('cuffr' + sleeveK, () => new T.TorusGeometry(.147 * sleeveK, .013, 5, 14)), mTrim, 0, -.135, 0).rotation.x = Math.PI / 2;
    add(cuff, G('cuffr2' + sleeveK, () => new T.TorusGeometry(.14 * sleeveK, .008, 5, 14)), mGold, 0, -.115, 0).rotation.x = Math.PI / 2;
    if (human) add(cuff, G('cuffin', () => new T.CylinderGeometry(.056, .06, .14, 10)), mIn, 0, -.12, 0);
    const hand = makeHand(el);
    let og = null;
    if (evM) {  // 肩甲 / 骷髅 / 袖口云雾
      add(sh, G('mpad', () => new T.SphereGeometry(.1, 10, 7, 0, Math.PI * 2, 0, Math.PI * .5)), Mc(tint(o.robe, .8), null, 'pad'), 0, .02, 0).scale.set(1.2, .9, 1.1);
      add(sh, skullGeo(), Mc(0xffffff, null, 'sk'), side * .03, .1, .03).scale.setScalar(1.35);
      [0, 1, 2].forEach(k => { const sp = add(sh, G('spk', () => new T.ConeGeometry(.03, .2 - k * .04, 5)), Mc(o.trim, null, 'tr'), side * (.05 + k * .04), .13 - k * .02, -.03); sp.rotation.z = -side * (.35 + k * .35); });
      og = grp(el, 0, -.26, 0);
      const om = Mb(lighten(o.trim, .35), { transparent: true, opacity: .5, depthWrite: false });
      og.orbs = [0, 1].map(i => add(og, G('orb', () => new T.SphereGeometry(.05, 6, 5)), om));
    }
    if (evB) {  // 肩甲(带刺) / 护臂
      const mt = Mc(tint(o.trim, .55), { metalness: .55, roughness: .45 }, 'metal');
      add(sh, G('paul', () => new T.SphereGeometry(.125, 10, 6, 0, Math.PI * 2, 0, Math.PI * .58)), mt, side * .03, .04, 0).scale.set(1.15, .9, 1.1);
      [0, 1].forEach(k => { const sp = add(sh, G('pspk', () => new T.ConeGeometry(.028, .14, 5)), Mc(0xcfc2a8, null, 'horn'), side * (.07 + k * .06), .13 - k * .015, 0); sp.rotation.z = -side * (.5 + k * .4); });
      add(cuff, G('brac', () => new T.CylinderGeometry(.14, .15, .13, 8)), mt, 0, -.12, 0);
    }
    if (evG) {  // 长手套 / 骨爪
      add(cuff, G('glove', () => new T.CylinderGeometry(.075, .082, .17, 7)), Mc(tint(o.robe, .6), null, 'glove'), 0, -.1, 0);
      hand.h.scale.set(1.12, 1.4, 1.12);
      const bone = Mc(0xd8d2c0, null, 'bone');
      [-.016, .012].forEach(x => { const c = add(hand.h, G('claw', () => new T.ConeGeometry(.012, .08, 4)), bone, x, -.235, 0); c.rotation.x = Math.PI; });
    }
    return { sh, el, cuff, hand, og, pr: 0, w: 0 };
  }
  const aL = makeArm(-1), aR = makeArm(1);
  if (human && o.staff) {   // 手杖(拄杖老者): 左手握持, 杖头弯钩 + 红绳
    const sm = M(o.staff), hd = aL.hand.h;
    add(hd, G('stf', () => new T.CylinderGeometry(.022, .026, 1.55, 6)), sm, 0, -.1, .02);
    const hk = add(hd, G('stfh', () => new T.TorusGeometry(.07, .02, 5, 10, Math.PI * 1.3)), sm, .05, .66, .02); hk.rotation.z = Math.PI * .1;
    add(hd, G('stfr', () => new T.CylinderGeometry(.03, .03, .03, 6)), M(0xb8383a), 0, .12, .02);
  }
  // ---------- 腿 / 云头靴 ----------
  const soleC = lighten(o.boots, .72), mSole = M(soleC), mBootT = M(lighten(o.boots, .25));
  function makeLeg(side) {
    const th = grp(body, side * .1, 0, 0);
    add(th, new T.CylinderGeometry(.085, .065, .46, 8), mRobe, 0, -.23, 0);
    const kn = grp(th, 0, -.46, 0);
    add(kn, new T.CylinderGeometry(.065, .05, .44, 8), mRobe, 0, -.22, 0);
    if (human || evil) { add(kn, G('bsh', () => new T.CylinderGeometry(.062, .052, .2, 10)), mBoot, 0, -.34, 0); add(kn, G('bcf', () => new T.TorusGeometry(.062, .011, 5, 12)), mBootT, 0, -.24, 0).rotation.x = Math.PI / 2; }
    if (o.puppet) add(kn, new T.SphereGeometry(.055, 6, 6), mTrim);
    const ft = { rotation: { x: 0 } }, fy = -.44;
    add(kn, G('bf1', () => new T.SphereGeometry(1, 10, 8).scale(.052, .042, .115)), mBoot, 0, fy - .032, .07);
    add(kn, G('bf2', () => new T.CylinderGeometry(.046, .05, .07, 10)), mBoot, 0, fy - .03, -.015);
    add(kn, G('bf3', () => new T.CylinderGeometry(.052, .052, .022, 12).scale(1, 1, 2.45)), mSole, 0, fy - .074, .05);
    add(kn, G('bf4', () => new T.ConeGeometry(.03, .06, 6).rotateX(-1.2)), mBoot, 0, fy, .17);   // 云头上翘
    return { th, kn, ft };
  }
  const lL = makeLeg(-1), lR = makeLeg(1);
  // ---------- 飘带(燕尾) ----------
  const ribbons = [];
  [-1, 1].forEach(s => {
    const rh = o.ribbon ? .31 : .25, rw = o.ribbon ? .09 : .075, g = grp(body, s * .1, -.02, -.19);
    add(g, G('rb' + rw + rh, () => { const q = new T.PlaneGeometry(rw, rh * 3, 1, 5); const ps = q.attributes.position; for (let k = 0; k < ps.count; k++) { const y = ps.getY(k); if (y < -rh * 1.3 && Math.abs(ps.getX(k)) < .002) ps.setY(k, y + rh * .45); } q.computeVertexNormals(); const n = q.attributes.position.count, c = new Float32Array(n * 3); for (let k = 0; k < n; k++) { const v = (ps.getY(k) + rh * 1.5) / (rh * 3); c[k * 3] = c[k * 3 + 1] = c[k * 3 + 2] = .8 + .35 * v; } q.setAttribute('color', new T.BufferAttribute(c, 3)); return q; }), mBelt, 0, -rh * 1.5, 0);
    ribbons.push([g]);
  });
  const pibo = [];  // 披帛(半透明, 肩后垂下)
  if (o.ribbon) {
    const pm = Mc(lighten(o.trim, .35), { side: T.DoubleSide, transparent: true, opacity: .55, depthWrite: false }, 'pibo');
    [-1, 1].forEach(s => { let p = grp(torso, s * .15, .5, -.18); const c = []; for (let i = 0; i < 2; i++) { const g = grp(p, 0, i ? -.36 : 0, 0); add(g, G('pb', () => new T.PlaneGeometry(.1, .38)), pm, 0, -.19, 0); c.push(g); p = g; } pibo.push(c); });
  }
  // 披风(可选)
  let cape = null;
  if (o.cape) {
    const cm = M(o.cape); let p = grp(torso, 0, .55, -.19); cape = [];
    const cn = evG ? 2 : 3, ch = evG ? .3 : .4;
    for (let i = 0; i < cn; i++) {
      const g = grp(p, 0, i ? -ch + .02 : 0, 0), w = (.52 - i * .04) * (evG ? .85 : 1);
      if ((evM || evG) && i === cn - 1) add(g, ragged(w, ch, 7), cm, 0, 0, 0); else add(g, G('cp' + w + ch, () => new T.PlaneGeometry(w, ch)), cm, 0, -ch / 2, 0);
      cape.push(g); p = g;
    }
  }
  body.scale.set(bw, hs, bw);
  const BASE = .92 * hs, hv = !!(o.heavy || evB);
  if (hv) torso.scale.set(1.1, 1.03, 1.1);
  if (evB) {
    const mt = Mc(tint(o.trim, .55), { metalness: .55, roughness: .45 }, 'metal');
    add(torso, G('chest', () => tube([[.58, .16], [.52, .235], [.4, .245], [.3, .21], [.16, .2]], { seg: 14, folds: 7, amp: .035 })), mt).scale.set(1, 1, .98);
    for (let k = -1; k <= 1; k++) { const t = add(torso, G('tass', () => new T.BoxGeometry(.11, .2, .02)), mt, k * .12, -.1, .2 - Math.abs(k) * .03); t.rotation.z = k * .12; }
    add(torso, skullGeo(), Mc(0xffffff, null, 'sk'), 0, .38, .225).scale.setScalar(1.6);
  }
  if (evM) {
    const bone = Mc(0xffffff, null, 'sk');
    for (let k = -3; k <= 3; k++) { const a = k * .36; add(torso, skullGeo(), bone, Math.sin(a) * .205 * tw, .035 + (k % 2 ? .004 : 0), Math.cos(a) * .205 * tw).rotation.y = a; }   // 颅骨腰链
    add(torso, skullGeo(), bone, 0, .3, .215).scale.setScalar(1.7);   // 胸前骷髅佩
    const rune = add(torso, G('rune', () => new T.RingGeometry(.04, .052, 6)), Mb(lighten(o.trim, .5)), 0, .42, .214); rune.castShadow = false;
  }
  if (evG) {   // 鬼手: 外露肋骨
    const bone = Mc(0xd8d2c0, null, 'bone');
    for (let k = 0; k < 4; k++) add(torso, G('rib' + k, () => new T.TorusGeometry(.17 - k * .01, .008, 4, 10, Math.PI * .8).rotateZ(Math.PI * .1).rotateX(Math.PI / 2)), bone, 0, .14 + k * .07, .0);
  }
  root.scale.setScalar(o.scale);

  const st = { ph: 0, t: Math.random() * 6, dash: 0, shield: 0, cast: 0, raise: 0, stun: 0, dead: 0, air: 0, ride: 0, tipGlow: 0 };
  const lean = { x: 0, z: 0 };
  function update(dt, s) {
    st.t += dt;
    const spd = s.speed || 0, sn = clamp(spd / 6, 0, 1.6);
    st.ph += dt * clamp(2 + spd * .9, 0, 17) * (hv ? .78 : 1);
    const k = 1 - Math.exp(-dt * 14);
    st.dash = lerp(st.dash, s.dash || 0, k); st.shield = lerp(st.shield, s.shield || 0, k);
    st.cast = lerp(st.cast, s.cast || 0, 1 - Math.exp(-dt * 20)); st.raise = lerp(st.raise, s.raise || 0, k);
    st.stun = lerp(st.stun, s.stun ? 1 : 0, k); st.dead = lerp(st.dead, s.dead ? 1 : 0, 1 - Math.exp(-dt * 5));
    st.air = lerp(st.air, s.air ? 1 : 0, k); st.ride = lerp(st.ride, s.ride ? 1 : 0, k);
    const ph = st.ph, wa = Math.min(1, sn) * (hv ? .8 : .9) * (1 - st.ride), t = st.t, pitch = s.aimPitch || 0;
    const calm = Math.max(st.ride, 1 - Math.min(1, sn * .9));
    // 身体 (御剑时: 立于剑上, 随速度前倾)
    body.position.y = BASE + Math.abs(Math.sin(ph)) * (hv ? .055 : .035) * Math.min(1, sn) * (1 - st.ride) - .12 * st.stun - .1 * st.shield - .05 * st.ride + Math.sin(t * 2) * .006;
    body.rotation.x = .5 * st.dash + .18 * st.stun + .06 * Math.min(1, sn) * (1 - st.ride) + .08 * st.shield + .3 * st.ride * Math.min(1, sn) + (o.hunch ? .14 : 0);
    torso.rotation.y = -.35 * st.cast + .3 * st.shield; torso.rotation.x = Math.sin(t * 2) * .008 + (o.hunch ? .22 : 0) + (hv ? Math.abs(Math.sin(ph)) * .03 * Math.min(1, sn) : 0);
    head.rotation.x = (o.hunch ? -.32 : 0) - .25 * st.stun - .5 * st.dash + pitch * .0 + Math.sin(t * 1.3) * .02; head.rotation.z = Math.sin(t * 9) * .12 * st.stun;
    head.rotation.y = -torso.rotation.y;
    // 右臂: 剑指置胸前 → 行走摆动 → 出招直指
    const gx = -.6, gz = -.18, ge = -1.7;
    let rx = lerp(Math.sin(ph) * wa * .7, gx, .45 + .55 * calm), rz = lerp(0, gz, .5 + .5 * calm), re = lerp(-.3 - wa * .5, ge, .5 + .5 * calm);
    const cx = -(Math.PI / 2 + pitch);
    rx = lerp(rx, cx, st.cast); rz = lerp(rz, -.05, st.cast); re = lerp(re, -.12, st.cast);
    rx = lerp(rx, -2.6, st.raise); rz = lerp(rz, -.35, st.raise); re = lerp(re, -.2, st.raise);
    rx += .9 * st.dash; re = lerp(re, -.1, st.dash);
    aR.sh.rotation.set(rx, 0, rz); aR.el.rotation.x = re;
    // 左臂: 背手 / 举盾 / 摆动
    let lx = lerp(-Math.sin(ph) * wa * .7, .3, .35 * calm), lz = lerp(0, .12, calm), le = lerp(-.3 - wa * .5, -.5, calm);
    lx = lerp(lx, -1.25, st.shield); lz = lerp(lz, .55, st.shield); le = lerp(le, -.9, st.shield);
    lx = lerp(lx, -2.6, st.raise); lz = lerp(lz, .35, st.raise); le = lerp(le, -.2, st.raise);
    lx += .9 * st.dash;
    aL.sh.rotation.set(lx, 0, lz); aL.el.rotation.x = le;
    // 腿
    const sw = Math.sin(ph) * wa * 1.0, sw2 = -sw;
    let tl = sw, tr = sw2, kl = Math.max(0, Math.sin(ph + 1.3)) * wa * 1.2, kr = Math.max(0, Math.sin(ph + 1.3 + Math.PI)) * wa * 1.2;
    tl = lerp(tl, -.5, st.air); tr = lerp(tr, .2, st.air); kl = lerp(kl, .9, st.air); kr = lerp(kr, .3, st.air);
    tl = lerp(tl, .22, st.ride); tr = lerp(tr, -.14, st.ride); kl = lerp(kl, .22, st.ride); kr = lerp(kr, .34, st.ride);
    tl = lerp(tl, .35, st.dash); tr = lerp(tr, .5, st.dash); kl = lerp(kl, .25, st.dash); kr = lerp(kr, .2, st.dash);
    tl += .35 * st.stun; tr += .35 * st.stun; kl += .5 * st.stun; kr += .5 * st.stun;
    lL.th.rotation.x = tl; lR.th.rotation.x = tr; lL.kn.rotation.x = kl; lR.kn.rotation.x = kr;
    lL.ft.rotation.x = -.2 * (tl + kl) * .3; lR.ft.rotation.x = -.2 * (tr + kr) * .3;
    skirt.scale.set(1 + .08 * Math.min(1, sn) + .1 * st.dash, 1, 1 + .18 * Math.min(1, sn) + .3 * st.dash);
    skirt.rotation.x = .12 * Math.min(1, sn) + .35 * st.dash;
    // 发辫 / 飘带 / 披风 随速度飘
    const lag = Math.min(1.4, sn) * .6 + st.dash * .6;
    // 裙摆: 随速度后扬 + 步伐左右荡; 袖口: 随手臂角速度滞后甩动
    hem.rotation.x = .04 + lag * .26 + Math.sin(t * 2.4 + ph * .5) * (.03 + lag * .06) + st.ride * .1; hem.rotation.z = Math.sin(t * 1.6 + 1) * (.025 + lag * .04) + Math.sin(ph) * wa * .06;
    hem.scale.set(1 + lag * .05, 1, 1 + lag * .09);
    for (const f of fogs) f.rotation.y += dt * (.25 + lag * .5);
    [[aL, lx, lz], [aR, rx, rz]].forEach(([a, ax, az], n) => {
      const w = (ax - a.pr) / Math.max(dt, 1e-3); a.pr = ax; a.w = lerp(a.w, clamp(w, -14, 14), 1 - Math.exp(-dt * 12));
      a.cuff.rotation.x = clamp(a.w * .055, -.6, .6) + Math.sin(t * 2.7 + n * 2) * (.05 + lag * .05) + lag * .12;
      a.cuff.rotation.z = (n ? -1 : 1) * (.05 + lag * .1 + Math.abs(a.w) * .012) + Math.sin(t * 2.1 + n) * .04;
    });
    if (tail) tail.forEach((g, i) => { g.rotation.x = (i ? .12 : .5) + lag * (i ? .35 : .6) + Math.sin(t * 3.2 - i * .9) * (.08 + lag * .12); g.rotation.z = Math.sin(t * 2.1 - i) * .06; });
    ribbons.forEach((c, n) => c.forEach((g, i) => { g.rotation.x = .25 + lag * .55 + Math.sin(t * 3.6 - i * .9 + n) * (.12 + lag * .2); g.rotation.z = Math.sin(t * 2.4 - i + n * 2) * .12; }));
    if (hairs) hairs.forEach((c, n) => c.forEach((h, i) => { const g = h.g; g.rotation.x = (i ? -.1 : .4) + lag * (i ? .22 : .3) + Math.sin(t * 2.8 - i * .8 + n) * (.04 + lag * .08); g.rotation.z = (i ? 0 : h.rz) + Math.sin(t * 2 - i + n * 1.7) * .04; }));
    if (pend) { pend.rotation.z = Math.sin(t * 2.2) * .06 + lag * .3 + st.dash * .4; pend.rotation.x = -.15 * Math.min(1.2, sn) - .2 * st.dash; }
    pibo.forEach((c, n) => c.forEach((g, i) => { g.rotation.x = .12 + lag * .6 + Math.sin(t * 3.3 - i * 1.1 + n * 1.5) * (.1 + lag * .2); g.rotation.z = Math.sin(t * 2.2 - i + n) * .1 + (n ? .08 : -.08); }));
    [aL, aR].forEach((a, n) => { if (a.og) a.og.orbs.forEach((b, i) => { const an = t * 1.6 + i * Math.PI + n, r = .15 * (1 + .15 * Math.sin(t * 2 + i)); b.position.set(Math.cos(an) * r, Math.sin(t * 2.3 + i * 2) * .035, Math.sin(an) * r); }); });
    if (cape) cape.forEach((g, i) => { g.rotation.x = .12 + lag * .55 + Math.sin(t * 2.6 - i * .7) * (.06 + lag * .12); });
    // 惯性倾斜(弹簧式缓入缓出, 略有滞后)
    const kLean = 1 - Math.exp(-dt * 4.2);
    lean.x += ((s.leanX || 0) - lean.x) * kLean; lean.z += ((s.leanZ || 0) - lean.z) * kLean;
    root.rotation.order = 'YXZ'; root.rotation.x = -1.45 * st.dead + lean.x; root.rotation.z = lean.z; root.position.y += .12 * st.dead;
    // 剑指泛光
    const glowT = Math.max(s.glow || 0, st.cast);
    st.tipGlow = lerp(st.tipGlow, glowT, k);
    const gl = aR.hand.gl; gl.material.opacity = st.tipGlow * .55; gl.scale.setScalar(.06 + st.tipGlow * .14);
  }
  // 合并静态部件: 每个关节组内合并(几何烘焙进父组局部坐标); 普通不透明材质按「粗糙度/金属度/双面」归类, 颜色(材质色 × 几何顶点色)烘进顶点色 => 一组通常只剩 1~2 个网格
  { const keep = new Set(); if (aL.og) keep.add(aL.og); if (aR.og) keep.add(aR.og);
    const vm = {}, vcol = (k, m) => vm[k] || (vm[k] = new T.MeshStandardMaterial({ vertexColors: true, roughness: m.roughness, metalness: m.metalness, side: m.side }));
    for (const g of grps) {
      if (keep.has(g)) continue;
      const by = new Map();
      for (const c of g.children) if (c.isMesh && !c.isSkinnedMesh && c.geometry && c.geometry.attributes.position) {
        c.updateMatrix(); const m = c.material, plain = m.isMeshStandardMaterial && !m.transparent && !m.map && m.emissive.getHex() === 0;
        const key = plain ? 'v|' + m.roughness + '|' + m.metalness + '|' + m.side : m.uuid; const a = by.get(key) || []; a.push(c); by.set(key, a);
      }
      for (const [key, list] of by) {
        const plain = key[0] === 'v' && key[1] === '|'; if (list.length < 2 && !plain) continue;
        const pos = [], nor = [], uv = [], col = [];
        for (const c of list) {
          const gi = c.geometry.index ? c.geometry.toNonIndexed() : c.geometry.clone(); gi.applyMatrix4(c.matrix); const mc = c.material.color, ca = gi.attributes.color;
          const n = gi.attributes.position.count; for (let i = 0; i < n * 3; i++) { pos.push(gi.attributes.position.array[i]); nor.push(gi.attributes.normal ? gi.attributes.normal.array[i] : 0); }
          for (let i = 0; i < n * 2; i++) uv.push(gi.attributes.uv ? gi.attributes.uv.array[i] : 0);
          if (plain) for (let i = 0; i < n; i++) col.push(mc.r * (ca ? ca.getX(i) : 1), mc.g * (ca ? ca.getY(i) : 1), mc.b * (ca ? ca.getZ(i) : 1));
          g.remove(c);
        }
        const mg = new T.BufferGeometry(); mg.setAttribute('position', new T.Float32BufferAttribute(pos, 3)); mg.setAttribute('normal', new T.Float32BufferAttribute(nor, 3)); mg.setAttribute('uv', new T.Float32BufferAttribute(uv, 2));
        if (plain) mg.setAttribute('color', new T.Float32BufferAttribute(col, 3));
        const mm = new T.Mesh(mg, plain ? vcol(key, list[0].material) : list[0].material); mm.castShadow = list[0].castShadow; g.add(mm);
      }
    } }
  return { appearance: o.evil || (o.puppet ? 'puppet' : o.female ? 'female' : 'default'), root, update, lean, tipR: aR.hand.tip, cuffR: aR.hand.h, cuffL: aL.hand.h, head, torso, body, parts: { body, torso, head, aL, aR, lL, lR } };
};
})();
