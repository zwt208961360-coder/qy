/* 青云试剑 · 开放世界流程 (journey.js)
 * 状态机: menu → exam(第一章) → elder(对白) → map(2D 水墨宗门图) → town(3D 地点) → ch2 → epilogue → map
 * 2D 地图全部程序绘制(山/云/水/路/建筑图标), 碰撞用低分辨率位图 mask; 城内模式为纯步行+NPC 对话。
 * 与 game.js 的接口: QY.game (见 game.js 末尾) + game.js 里的 QY.journey.{active,update,onExamEnd,onCh2End,onDefeat} 钩子。 */
import NPCDATA from './npcs.json';

const QY = (window.QY = window.QY || {}), T = window.THREE, G = QY.game;
const SAVE_KEY = 'qy_journey_v3';
const clamp = (v, a, b) => Math.max(a, Math.min(b, v)), lerp = (a, b, t) => a + (b - a) * t, TAU = Math.PI * 2;
const $ = id => document.getElementById(id);
const mulberry = a => () => { a |= 0; a = a + 0x6D2B79F5 | 0; let t = Math.imul(a ^ a >>> 15, 1 | a); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
const INK = '#2a2622', PAPER = '#ece4cf', VERM = '#b8372b';
const FONT = '"STKaiti","KaiTi","Kaiti SC","Noto Serif SC","Songti SC","SimSun",serif';

/* ================= 数据: 地点 / 内置对白后备 ================= */
const ORDER = ['plaza', 'hall', 'quiet', 'herb', 'duel', 'dock'];
const SITES = {
  plaza: { name: '山门广场', seal: '山', x: 860, y: 960, ax: 860, ay: 1032, bx: 860, by: 905, br: 44, ly: 130 },
  hall:  { name: '传功殿', seal: '功', x: 1010, y: 560, ax: 1010, ay: 650, bx: 1010, by: 535, br: 78, ly: 108 },
  quiet: { name: '静心院', seal: '静', x: 400, y: 545, ax: 440, ay: 625, bx: 392, by: 522, br: 44, ly: 104 },
  herb:  { name: '灵药圃', seal: '药', x: 430, y: 965, ax: 530, ay: 985, bx: 392, by: 935, br: 40, ly: 118 },
  duel:  { name: '问剑台', seal: '剑', x: 1560, y: 320, ax: 1560, ay: 430, bx: 1560, by: 320, br: 30, ly: 124 },
  dock:  { name: '云海渡口', seal: '渡', x: 1590, y: 985, ax: 1590, ay: 1075, bx: 1625, by: 940, br: 36, ly: 150 },
};
const FALLBACK = {
  elder_after_exam: [['沈长老', '陆沉，你这一手剑，比前几日稳了。'], ['沈长老', '内门名额已定。不过宗门里还有些事，你先去问剑台找林霜师姐，她等你有一阵了。'], ['陆沉', '弟子这就去。']],
  lin_shuang_call: [['林霜', '来了？云海那边出了点事，邪修混在渡口的云雾里。随我走一趟。'], ['陆沉', '弟子领命。']],
  ch2_epilogue: [['林霜', '今日多亏有你。回山再说。']],
};
const D = NPCDATA || {}, LOCS = D.locations || {};
const lines = k => (D[k] && D[k].length ? D[k] : FALLBACK[k]);

/* ================= 存档 ================= */
const J = { active: false, stage: 'menu', site: 'plaza', visited: {}, flags: {}, busy: false };
function readSave() { try { const s = JSON.parse(localStorage.getItem(SAVE_KEY)); return s && s.v === 3 ? s : null; } catch (e) { return null; } }
function save() {
  if (!J.active) return;
  const P = G.P;
  try { localStorage.setItem(SAVE_KEY, JSON.stringify({ v: 3, stage: J.stage, site: J.site, visited: J.visited, flags: J.flags, pg: P.gongfa.map(g => [g.id, g.lv]), pr: P.realm, ps: P.stage })); } catch (e) {}
}

/* ================= 程序绘制: 水墨宗门图 ================= */
const MW = 2000, MH = 1250, SC = 1.5, BM = 200, BMY = 130, BS = .75, MS = .25;      // 世界尺寸 / 地表图缩放 / 背景边距与缩放 / mask 缩放
const mk = (w, h) => { const c = document.createElement('canvas'); c.width = Math.ceil(w); c.height = Math.ceil(h); return c; };
function spline(pts, per = 12) {          // Catmull-Rom → 折线
  const out = [];
  for (let i = 0; i < pts.length - 1; i++) {
    const p0 = pts[Math.max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Math.min(pts.length - 1, i + 2)];
    for (let k = 0; k < per; k++) {
      const t = k / per, t2 = t * t, t3 = t2 * t;
      out.push([.5 * (2 * p1[0] + (-p0[0] + p2[0]) * t + (2 * p0[0] - 5 * p1[0] + 4 * p2[0] - p3[0]) * t2 + (-p0[0] + 3 * p1[0] - 3 * p2[0] + p3[0]) * t3),
        .5 * (2 * p1[1] + (-p0[1] + p2[1]) * t + (2 * p0[1] - 5 * p1[1] + 4 * p2[1] - p3[1]) * t2 + (-p0[1] + 3 * p1[1] - 3 * p2[1] + p3[1]) * t3)]);
    }
  }
  out.push(pts[pts.length - 1]); return out;
}
const RIVER_PTS = [[1255, 20], [1215, 170], [1285, 330], [1300, 470], [1215, 590], [1150, 690], [1020, 748], [880, 792], [740, 776], [610, 802], [470, 772], [330, 806], [190, 772], [30, 792]];
const RIVER = spline(RIVER_PTS, 14), RIVER_W = 46;
function nearestOnPoly(poly, x, y) { let bi = 0, bd = 1e12; for (let i = 0; i < poly.length; i++) { const d = (poly[i][0] - x) ** 2 + (poly[i][1] - y) ** 2; if (d < bd) { bd = d; bi = i; } } return bi; }
function tangentAt(poly, i) { const a = poly[Math.max(0, i - 1)], b = poly[Math.min(poly.length - 1, i + 1)]; const dx = b[0] - a[0], dy = b[1] - a[1], l = Math.hypot(dx, dy) || 1; return [dx / l, dy / l]; }
const BRIDGES = [{ x: 1000, y: 750 }, { x: 1290, y: 400 }].map(b => { const i = nearestOnPoly(RIVER, b.x, b.y), p = RIVER[i], t = tangentAt(RIVER, i); return { x: p[0], y: p[1], ang: Math.atan2(t[1], t[0]) + Math.PI / 2, len: 120, wid: 46 }; });
const bridgeEnds = b => { const dx = Math.cos(b.ang) * (b.len / 2 + 50), dy = Math.sin(b.ang) * (b.len / 2 + 50); return [[b.x + dx, b.y + dy], [b.x - dx, b.y - dy]]; };
const bA = BRIDGES[0], bB = BRIDGES[1], eA = bridgeEnds(bA), eB = bridgeEnds(bB);
const bAs = eA[0][1] > eA[1][1] ? eA[0] : eA[1], bAn = eA[0][1] > eA[1][1] ? eA[1] : eA[0], bBw = eB[0][0] < eB[1][0] ? eB[0] : eB[1], bBe = eB[0][0] < eB[1][0] ? eB[1] : eB[0];
const sA = k => [SITES[k].ax, SITES[k].ay];
const ROADS = [
  [sA('plaza'), [940, 930], bAs, bAn, [1010, 700], sA('hall')],
  [sA('hall'), [820, 640], [610, 640], sA('quiet')],
  [sA('hall'), [1120, 620], [1190, 520], bBw, bBe, [1400, 400], sA('duel')],
  [sA('plaza'), [700, 1040], sA('herb')],
  [sA('plaza'), [1100, 1060], [1330, 1080], sA('dock')],
  [sA('dock'), [1700, 860], [1740, 640], [1690, 480], sA('duel')],
].map(r => spline(r, 10));
const OBST = [          // 不可通行的山石/林/池: x,y,r,type
  [640, 300, 100, 'peak'], [860, 250, 70, 'peak'], [1760, 570, 90, 'peak'], [1860, 330, 80, 'peak'], [170, 620, 80, 'peak'], [260, 380, 70, 'rock'],
  [1430, 800, 70, 'rock'], [760, 560, 50, 'grove'], [610, 470, 55, 'grove'], [270, 700, 50, 'pond'], [1160, 960, 60, 'grove'], [700, 920, 54, 'grove'],
  [250, 1090, 80, 'rock'], [1820, 900, 70, 'rock'], [1440, 170, 70, 'rock'], [1040, 330, 60, 'grove'], [1700, 1120, 50, 'grove'], [900, 1130, 60, 'rock'],
];
function groundBlobs() {
  const r = mulberry(77), L = [[1000, 650, 880, 540], [1600, 1030, 230, 170], [420, 985, 260, 190], [1600, 320, 250, 200]];
  return L.map(([cx, cy, rx, ry]) => { const p1 = r() * 6, p2 = r() * 6, p3 = r() * 6, pts = []; for (let i = 0; i < 140; i++) { const a = i / 140 * TAU, k = 1 + .035 * Math.sin(3 * a + p1) + .03 * Math.sin(7 * a + p2) + .018 * Math.sin(15 * a + p3); pts.push([cx + Math.cos(a) * rx * k, cy + Math.sin(a) * ry * k]); } return pts; });
}
const GROUND = groundBlobs();
function groundPath(ctx, dy = 0) { ctx.beginPath(); for (const pts of GROUND) { pts.forEach((p, i) => i ? ctx.lineTo(p[0], p[1] + dy) : ctx.moveTo(p[0], p[1] + dy)); ctx.closePath(); } }
function polyPath(ctx, poly) { ctx.beginPath(); poly.forEach((p, i) => i ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1])); }
function wash(ctx, x, y, r, rgb, a) { const g = ctx.createRadialGradient(x, y, 0, x, y, r); g.addColorStop(0, `rgba(${rgb},${a})`); g.addColorStop(1, `rgba(${rgb},0)`); ctx.fillStyle = g; ctx.fillRect(x - r, y - r, r * 2, r * 2); }
function shadowE(ctx, x, y, rx, ry, a = .2) { ctx.fillStyle = `rgba(40,36,28,${a})`; ctx.beginPath(); ctx.ellipse(x, y, rx, ry, 0, 0, TAU); ctx.fill(); }

function paintPeak(ctx, x, y, w, h, rnd, tone, a) {           // 水墨山峰: 渐变 + 皴擦 + 山脚雾
  const n = 9, L = [], Rr = [];
  for (let i = 0; i <= n; i++) { const t = i / n, hh = h * (1 - Math.pow(Math.abs(t - .45) / .55, 1.5) * (.9)) * (.86 + rnd() * .24); L.push([x - w / 2 + w * t, y - Math.max(0, hh)]); }
  ctx.beginPath(); ctx.moveTo(x - w / 2 - 20, y + 6); L.forEach(p => ctx.lineTo(p[0], p[1])); ctx.lineTo(x + w / 2 + 20, y + 6); ctx.closePath();
  const g = ctx.createLinearGradient(0, y - h, 0, y); g.addColorStop(0, `rgba(${tone},${a})`); g.addColorStop(.65, `rgba(${tone},${a * .6})`); g.addColorStop(1, `rgba(${tone},${a * .1})`);
  ctx.fillStyle = g; ctx.fill();
  ctx.strokeStyle = `rgba(30,34,36,${a * .55})`; ctx.lineWidth = 1.6; ctx.lineJoin = 'round'; ctx.beginPath(); L.forEach((p, i) => i ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1])); ctx.stroke();
  const apex = L.reduce((m, p) => p[1] < m[1] ? p : m, L[0]);          // 背光面: 顶点右侧压暗
  ctx.fillStyle = `rgba(20,26,30,${a * .22})`; ctx.beginPath(); ctx.moveTo(apex[0], apex[1]); L.filter(p => p[0] > apex[0]).forEach(p => ctx.lineTo(p[0], p[1])); ctx.lineTo(x + w / 2 + 20, y + 6); ctx.lineTo(apex[0] + w * .05, y + 6); ctx.closePath(); ctx.fill();
  ctx.strokeStyle = `rgba(30,34,36,${a * .3})`; ctx.lineWidth = 1;          // 皴
  const cnt = Math.floor(w * h / 1500);
  for (let i = 0; i < cnt; i++) { const px = x - w * .4 + rnd() * w * .8, top = L[Math.max(0, Math.min(n, Math.round((px - (x - w / 2)) / w * n)))][1], py = top + rnd() * (y - top) * .8, ln = 6 + rnd() * 14; ctx.beginPath(); ctx.moveTo(px, py); ctx.lineTo(px + (px > apex[0] ? -1 : 1) * ln * .5, py + ln); ctx.stroke(); }
  wash(ctx, x, y, w * .75, '236,238,236', .8);
}
function cloudCurl(ctx, x, y, s, a) {           // 祥云纹
  ctx.strokeStyle = `rgba(78,98,112,${a})`; ctx.lineWidth = 1.6; ctx.lineCap = 'round';
  ctx.beginPath(); ctx.arc(x, y, 14 * s, Math.PI, TAU); ctx.arc(x + 24 * s, y + 2 * s, 11 * s, Math.PI, TAU); ctx.arc(x - 22 * s, y + 4 * s, 9 * s, Math.PI, TAU); ctx.stroke();
  ctx.beginPath(); ctx.moveTo(x - 36 * s, y + 6 * s); ctx.bezierCurveTo(x - 10 * s, y + 18 * s, x + 20 * s, y + 6 * s, x + 44 * s, y + 14 * s); ctx.bezierCurveTo(x + 56 * s, y + 18 * s, x + 56 * s, y + 6 * s, x + 48 * s, y + 6 * s); ctx.stroke();
}
function paintBackdrop() {
  const cv = mk((MW + BM * 2) * BS, (MH + BMY * 2) * BS), ctx = cv.getContext('2d'), rnd = mulberry(11);
  ctx.scale(BS, BS); ctx.translate(BM, BMY);
  const W0 = -BM, H0 = -BMY, W1 = MW + BM, H1 = MH + BMY;
  let g = ctx.createLinearGradient(0, H0, 0, H1); g.addColorStop(0, '#c9d3d2'); g.addColorStop(.32, '#e4e1cf'); g.addColorStop(.62, '#e9e3cf'); g.addColorStop(.78, '#d5dfe0'); g.addColorStop(1, '#c4d3da');
  ctx.fillStyle = g; ctx.fillRect(W0, H0, W1 - W0, H1 - H0);
  for (let i = 0; i < 40; i++) wash(ctx, W0 + rnd() * (W1 - W0), H0 + rnd() * (H1 - H0), 120 + rnd() * 240, i % 3 ? '120,140,150' : '190,170,120', .07 + rnd() * .06);
  const outside = (x, y) => ((x - 1000) / 900) ** 2 + ((y - 650) / 560) ** 2 > 1.04;
  // 云海(下方)
  const sea = ctx.createLinearGradient(0, 760, 0, H1); sea.addColorStop(0, 'rgba(225,235,238,0)'); sea.addColorStop(.35, 'rgba(214,228,234,.85)'); sea.addColorStop(1, 'rgba(190,210,222,1)');
  ctx.fillStyle = sea; ctx.fillRect(W0, 760, W1 - W0, H1 - 760);
  const peaks = []; let tries = 0;
  while (peaks.length < 74 && tries++ < 4000) {
    const x = W0 + rnd() * (W1 - W0), y = H0 + 40 + rnd() * (MH * .78 + BMY); if (!outside(x, y)) continue;
    const far = clamp((y - H0) / 900, 0, 1.15), sc = .55 + far * .65, below = y > 880;
    if (below && rnd() < .72) continue;
    peaks.push({ x, y: y + 60 * sc, w: (150 + rnd() * 190) * sc, h: (140 + rnd() * 230) * sc * (below ? .5 : 1), far });
  }
  peaks.sort((a, b) => a.y - b.y);
  for (let i = 0; i < 46; i++) { const x = W0 + rnd() * (W1 - W0), y = 900 + rnd() * (H1 - 900); if (outside(x, y)) cloudCurl(ctx, x, y, .8 + rnd() * 1.1, .18 + rnd() * .22); }
  for (let i = 0, bandY = -1; i < peaks.length; i++) {
    const p = peaks[i]; paintPeak(ctx, p.x, p.y, p.w, p.h, rnd, p.far < .35 ? '104,126,138' : p.far < .7 ? '72,92,104' : '48,62,70', p.far < .35 ? .6 : .78);
    if (Math.floor(p.y / 170) !== bandY) { bandY = Math.floor(p.y / 170); const mg = ctx.createLinearGradient(0, p.y - 60, 0, p.y + 50); mg.addColorStop(0, 'rgba(235,238,235,0)'); mg.addColorStop(.6, 'rgba(235,238,235,.45)'); mg.addColorStop(1, 'rgba(235,238,235,0)'); ctx.fillStyle = mg; ctx.fillRect(W0, p.y - 60, W1 - W0, 110); }
  }
  return cv;
}
const bark = (ctx, x, y, w, h) => { ctx.strokeStyle = INK; ctx.lineWidth = 1.4; ctx.strokeRect(x, y, w, h); };
function pine(ctx, x, y, s, rnd) {
  shadowE(ctx, x + 2 * s, y + 2, 14 * s, 5 * s, .18);
  ctx.strokeStyle = '#3b2e24'; ctx.lineWidth = 3 * s; ctx.lineCap = 'round'; ctx.beginPath(); ctx.moveTo(x, y); ctx.quadraticCurveTo(x - 3 * s, y - 14 * s, x + 1 * s, y - 28 * s); ctx.stroke();
  for (let i = 0; i < 3; i++) { const cy = y - (18 + i * 10) * s, rw = (20 - i * 4) * s; ctx.fillStyle = i % 2 ? '#4f6a50' : '#3f5a44'; ctx.beginPath(); ctx.ellipse(x + (rnd() - .5) * 4 * s, cy, rw, 7 * s, 0, 0, TAU); ctx.fill(); ctx.strokeStyle = 'rgba(25,38,28,.55)'; ctx.lineWidth = 1; ctx.stroke(); }
}
function bamboo(ctx, x, y, s, rnd, n = 7) {
  for (let i = 0; i < n; i++) {
    const bx = x + (rnd() - .5) * 34 * s, by = y + (rnd() - .5) * 12 * s, hh = (34 + rnd() * 24) * s; ctx.strokeStyle = i % 2 ? '#6f9a62' : '#5a8650'; ctx.lineWidth = 2.6 * s; ctx.lineCap = 'round';
    ctx.beginPath(); ctx.moveTo(bx, by); ctx.lineTo(bx + (rnd() - .5) * 3, by - hh); ctx.stroke();
    ctx.strokeStyle = 'rgba(30,50,30,.7)'; ctx.lineWidth = 1; for (let k = 1; k < 4; k++) { const ky = by - hh * k / 4; ctx.beginPath(); ctx.moveTo(bx - 2.4 * s, ky); ctx.lineTo(bx + 2.4 * s, ky); ctx.stroke(); }
    ctx.fillStyle = 'rgba(70,112,70,.85)'; for (let k = 0; k < 3; k++) { ctx.beginPath(); ctx.ellipse(bx + (rnd() - .5) * 16 * s, by - hh + k * 6 * s, 9 * s, 2.4 * s, (rnd() - .5) * 1.2, 0, TAU); ctx.fill(); }
  }
}
function blossom(ctx, x, y, s, rnd, col) { shadowE(ctx, x, y + 2, 14 * s, 5 * s, .16); ctx.strokeStyle = '#4a382c'; ctx.lineWidth = 2.6 * s; ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x, y - 14 * s); ctx.stroke(); for (let i = 0; i < 9; i++) { ctx.fillStyle = col; ctx.globalAlpha = .55 + rnd() * .35; ctx.beginPath(); ctx.arc(x + (rnd() - .5) * 26 * s, y - 18 * s + (rnd() - .5) * 14 * s, (4 + rnd() * 5) * s, 0, TAU); ctx.fill(); } ctx.globalAlpha = 1; }
function rockMt(ctx, x, y, r, rnd, kind) {
  if (kind === 'peak') { paintPeak(ctx, x, y + r * .5, r * 2.2, r * 2.1, rnd, '58,74,80', .92); return; }
  shadowE(ctx, x, y + r * .4, r, r * .35, .25);
  for (let i = 0; i < 3; i++) { const rx = x + (i - 1) * r * .5, rr = r * (.55 + rnd() * .3); ctx.fillStyle = ['#8c8a80', '#7a786f', '#9b988c'][i]; ctx.beginPath(); ctx.moveTo(rx - rr, y + r * .3); ctx.bezierCurveTo(rx - rr, y - rr * .9, rx + rr * .3, y - rr * 1.2, rx + rr, y + r * .3); ctx.closePath(); ctx.fill(); ctx.strokeStyle = INK; ctx.lineWidth = 1.4; ctx.stroke(); }
}
function pond(ctx, x, y, r, rnd) {
  ctx.fillStyle = 'rgba(70,60,48,.55)'; ctx.beginPath(); ctx.ellipse(x, y, r * 1.15, r * .78, 0, 0, TAU); ctx.fill();
  const g = ctx.createRadialGradient(x, y - 6, 4, x, y, r); g.addColorStop(0, '#b9d6d6'); g.addColorStop(1, '#7fa7ae'); ctx.fillStyle = g; ctx.beginPath(); ctx.ellipse(x, y, r, r * .66, 0, 0, TAU); ctx.fill();
  ctx.strokeStyle = 'rgba(255,255,255,.6)'; ctx.lineWidth = 1.5; for (let i = 0; i < 4; i++) { ctx.beginPath(); ctx.ellipse(x + (rnd() - .5) * r * .6, y + (rnd() - .5) * r * .3, r * (.2 + rnd() * .2), r * .06, 0, 0, Math.PI); ctx.stroke(); }
  for (let i = 0; i < 6; i++) { const lx = x + (rnd() - .5) * r * 1.3, ly = y + (rnd() - .5) * r * .7; ctx.fillStyle = '#5f8f5a'; ctx.beginPath(); ctx.ellipse(lx, ly, 8, 4, 0, 0, TAU); ctx.fill(); if (i % 3 === 0) { ctx.fillStyle = '#e9a7b0'; ctx.beginPath(); ctx.arc(lx, ly - 3, 3.4, 0, TAU); ctx.fill(); } }
}
/* ---- 建筑图标(斜俯视: 台基 / 墙 / 屋顶) ---- */
function platform(ctx, x, y, w, d, col = '#c9c3b0') { ctx.fillStyle = col; ctx.beginPath(); ctx.moveTo(x - w / 2 - 8, y); ctx.lineTo(x + w / 2 + 8, y); ctx.lineTo(x + w / 2 + 16, y + d); ctx.lineTo(x - w / 2 - 16, y + d); ctx.closePath(); ctx.fill(); ctx.strokeStyle = INK; ctx.lineWidth = 1.6; ctx.stroke(); ctx.strokeStyle = 'rgba(40,36,30,.35)'; ctx.lineWidth = 1; for (let k = 1; k < 3; k++) { ctx.beginPath(); ctx.moveTo(x - w / 2 - 8 - 8 * k / 3, y + d * k / 3); ctx.lineTo(x + w / 2 + 8 + 8 * k / 3, y + d * k / 3); ctx.stroke(); } }
function wall(ctx, x, y, w, h, col = '#ece0c0') { ctx.fillStyle = col; ctx.fillRect(x - w / 2, y - h, w, h); ctx.strokeStyle = INK; ctx.lineWidth = 1.6; ctx.strokeRect(x - w / 2, y - h, w, h); const n = Math.max(2, Math.round(w / 26)); for (let i = 0; i <= n; i++) { const px = x - w / 2 + w * i / n; ctx.fillStyle = '#a63a2c'; ctx.fillRect(px - 2, y - h, 4, h); } ctx.fillStyle = 'rgba(60,40,30,.55)'; ctx.fillRect(x - w / 10, y - h * .75, w / 5, h * .75); }
function roof(ctx, x, y, w, h, col = '#4f6d71', hi = '#7c9a9a') {
  ctx.beginPath(); ctx.moveTo(x - w / 2 - 14, y + 3); ctx.quadraticCurveTo(x - w / 2 + 6, y - 2, x - w * .3, y - h); ctx.lineTo(x + w * .3, y - h); ctx.quadraticCurveTo(x + w / 2 - 6, y - 2, x + w / 2 + 14, y + 3); ctx.quadraticCurveTo(x, y + 10, x - w / 2 - 14, y + 3); ctx.closePath();
  const g = ctx.createLinearGradient(0, y - h, 0, y + 6); g.addColorStop(0, hi); g.addColorStop(1, col); ctx.fillStyle = g; ctx.fill(); ctx.strokeStyle = INK; ctx.lineWidth = 1.8; ctx.lineJoin = 'round'; ctx.stroke();
  ctx.strokeStyle = 'rgba(20,34,36,.4)'; ctx.lineWidth = 1; for (let i = 1; i < 9; i++) { const t = i / 9, tx = lerp(x - w * .3, x + w * .3, t), bx = lerp(x - w / 2 - 6, x + w / 2 + 6, t); ctx.beginPath(); ctx.moveTo(tx, y - h); ctx.lineTo(bx, y); ctx.stroke(); }
  ctx.strokeStyle = '#2b3a3a'; ctx.lineWidth = 4; ctx.beginPath(); ctx.moveTo(x - w * .31, y - h); ctx.lineTo(x + w * .31, y - h); ctx.stroke();
}
function hall(ctx, x, y, w, hw, hr, tiers = 1) {          // y = 台基前沿
  shadowE(ctx, x + 14, y + 6, w * .66, 12, .22); platform(ctx, x, y - 8, w * .9, 16);
  let by = y - 8; wall(ctx, x, by, w * .76, hw); by -= hw; roof(ctx, x, by + 4, w, hr);
  for (let i = 1; i < tiers; i++) { by -= hr - 6; const w2 = w * (1 - .22 * i); wall(ctx, x, by + 4, w2 * .62, hw * .7); by -= hw * .7; roof(ctx, x, by + 6, w2, hr * .9); }
}
function lantern(ctx, x, y, s = 1) { ctx.fillStyle = '#8d8a80'; ctx.fillRect(x - 3 * s, y - 6 * s, 6 * s, 6 * s); ctx.fillRect(x - 5 * s, y - 14 * s, 10 * s, 8 * s); ctx.fillStyle = '#f2d58a'; ctx.fillRect(x - 3 * s, y - 12 * s, 6 * s, 4 * s); ctx.fillStyle = '#5c5a52'; ctx.fillRect(x - 7 * s, y - 18 * s, 14 * s, 4 * s); }
function flag(ctx, x, y, s = 1, col = VERM) { ctx.strokeStyle = '#3b2e24'; ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x, y - 46 * s); ctx.stroke(); ctx.fillStyle = col; ctx.beginPath(); ctx.moveTo(x, y - 46 * s); ctx.lineTo(x + 24 * s, y - 42 * s); ctx.lineTo(x + 18 * s, y - 36 * s); ctx.lineTo(x + 24 * s, y - 30 * s); ctx.lineTo(x, y - 32 * s); ctx.closePath(); ctx.fill(); ctx.strokeStyle = INK; ctx.lineWidth = 1; ctx.stroke(); }
function stele(ctx, x, y, s = 1, h = 26) { shadowE(ctx, x + 3, y + 1, 8 * s, 3 * s, .25); ctx.fillStyle = '#4b4a46'; ctx.fillRect(x - 6 * s, y - h * s, 12 * s, h * s); ctx.strokeStyle = INK; ctx.lineWidth = 1.2; ctx.strokeRect(x - 6 * s, y - h * s, 12 * s, h * s); ctx.fillStyle = '#7a776d'; ctx.fillRect(x - 3 * s, y - (h - 4) * s, 2 * s, (h - 10) * s); }
function paifang(ctx, x, y, w) { ctx.fillStyle = '#a63a2c'; ctx.fillRect(x - w / 2, y - 54, 8, 54); ctx.fillRect(x + w / 2 - 8, y - 54, 8, 54); ctx.fillRect(x - 4, y - 46, 8, 46); ctx.strokeStyle = INK; ctx.lineWidth = 1.4; ctx.strokeRect(x - w / 2, y - 54, 8, 54); ctx.strokeRect(x + w / 2 - 8, y - 54, 8, 54); ctx.fillRect(x - w / 2 - 6, y - 50, w + 12, 7); roof(ctx, x, y - 54, w * .5, 18); roof(ctx, x - w * .36, y - 50, w * .3, 12); roof(ctx, x + w * .36, y - 50, w * .3, 12); }

function paintSites(ctx, rnd) {
  // 山门广场: 石坪 + 剑心殿 + 牌坊
  { const s = SITES.plaza; ctx.fillStyle = '#d6d0bc'; ctx.strokeStyle = 'rgba(40,36,30,.5)'; ctx.lineWidth = 2; ctx.beginPath(); ctx.ellipse(s.x, s.y + 40, 150, 76, 0, 0, TAU); ctx.fill(); ctx.stroke();
    ctx.strokeStyle = 'rgba(40,36,30,.28)'; ctx.lineWidth = 1.2; for (let k = 1; k < 4; k++) { ctx.beginPath(); ctx.ellipse(s.x, s.y + 40, 150 - k * 34, 76 - k * 17, 0, 0, TAU); ctx.stroke(); }
    ctx.strokeStyle = 'rgba(60,50,40,.55)'; ctx.lineWidth = 2.4; ctx.beginPath(); ctx.moveTo(s.x, s.y + 4); ctx.lineTo(s.x, s.y + 62); ctx.moveTo(s.x - 14, s.y + 22); ctx.lineTo(s.x + 14, s.y + 22); ctx.stroke();
    hall(ctx, s.x, s.y - 14, 120, 34, 38, 1); paifang(ctx, s.x, s.y + 118, 108); flag(ctx, s.x - 120, s.y + 30, .9); flag(ctx, s.x + 120, s.y + 30, .9, '#3f7c8a'); lantern(ctx, s.x - 74, s.y + 78, .9); lantern(ctx, s.x + 74, s.y + 78, .9); }
  // 传功殿: 大殿 + 藏经阁 + 功法碑
  { const s = SITES.hall; hall(ctx, s.x, s.y + 30, 190, 44, 48, 2); hall(ctx, s.x + 150, s.y + 30, 80, 34, 30, 3); hall(ctx, s.x - 140, s.y + 30, 74, 26, 26, 1); stele(ctx, s.x - 60, s.y + 100, 1, 28); stele(ctx, s.x + 60, s.y + 100, 1, 28);
    ctx.fillStyle = '#6b6a60'; ctx.beginPath(); ctx.ellipse(s.x, s.y + 92, 14, 6, 0, 0, TAU); ctx.fill(); ctx.fillRect(s.x - 10, s.y + 76, 20, 16); ctx.strokeStyle = INK; ctx.lineWidth = 1.2; ctx.strokeRect(s.x - 10, s.y + 76, 20, 16); }
  // 静心院: 竹林 + 小屋 + 池 + 石灯
  { const s = SITES.quiet; for (let i = 0; i < 7; i++) bamboo(ctx, s.x - 100 + (i % 4) * 54 + (rnd() - .5) * 30, s.y - 34 + Math.floor(i / 4) * 78 + (rnd() - .5) * 10, 1.05, rnd, 6); pond(ctx, s.x + 96, s.y + 78, 40, rnd);
    hall(ctx, s.x - 6, s.y + 30, 78, 26, 28, 1); ctx.strokeStyle = '#6a4a30'; ctx.lineWidth = 4; ctx.beginPath(); ctx.moveTo(s.x + 70, s.y + 76); ctx.quadraticCurveTo(s.x + 96, s.y + 62, s.x + 124, s.y + 76); ctx.stroke(); lantern(ctx, s.x + 50, s.y + 56, .9); ctx.fillStyle = '#9a968a'; ctx.beginPath(); ctx.ellipse(s.x - 40, s.y + 70, 14, 6, 0, 0, TAU); ctx.fill(); ctx.strokeStyle = INK; ctx.lineWidth = 1.2; ctx.stroke(); }
  // 灵药圃: 梯田药畦 + 药棚 + 药炉
  { const s = SITES.herb; for (let k = 0; k < 4; k++) { const ty = s.y - 54 + k * 34, tw = 200 + k * 16; ctx.fillStyle = ['#a9bd7e', '#9ab474', '#b7c88a', '#8fae6e'][k]; ctx.beginPath(); ctx.moveTo(s.x - tw / 2, ty + 28); ctx.quadraticCurveTo(s.x, ty - 10, s.x + tw / 2, ty + 28); ctx.lineTo(s.x + tw / 2 + 4, ty + 36); ctx.quadraticCurveTo(s.x, ty + 6, s.x - tw / 2 - 4, ty + 36); ctx.closePath(); ctx.fill(); ctx.strokeStyle = 'rgba(40,52,30,.7)'; ctx.lineWidth = 1.4; ctx.stroke();
      for (let i = 0; i < 12; i++) { const px = s.x - tw / 2 + 16 + i * (tw - 32) / 11, py = ty + 24 - Math.sin((px - (s.x - tw / 2)) / tw * Math.PI) * 22; ctx.fillStyle = k % 2 ? '#e8b8c6' : '#f1e6a0'; ctx.beginPath(); ctx.arc(px, py + 4, 2.4, 0, TAU); ctx.fill(); ctx.strokeStyle = '#4d7a43'; ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(px, py + 10); ctx.lineTo(px, py + 3); ctx.stroke(); } }
    hall(ctx, s.x - 62, s.y - 40, 66, 22, 24, 1); ctx.fillStyle = '#5b514a'; ctx.beginPath(); ctx.ellipse(s.x + 70, s.y - 34, 16, 7, 0, 0, TAU); ctx.fill(); ctx.fillRect(s.x + 54, s.y - 52, 32, 18); ctx.strokeStyle = INK; ctx.lineWidth = 1.4; ctx.strokeRect(s.x + 54, s.y - 52, 32, 18); ctx.beginPath(); ctx.ellipse(s.x + 70, s.y - 52, 16, 6, 0, 0, TAU); ctx.fillStyle = '#3d3732'; ctx.fill(); ctx.stroke(); }
  // 问剑台: 圆台 + 剑碑林 + 兵器架 + 旗
  { const s = SITES.duel; shadowE(ctx, s.x + 10, s.y + 72, 130, 40, .25); ctx.fillStyle = '#9d988a'; ctx.beginPath(); ctx.ellipse(s.x, s.y + 62, 134, 60, 0, 0, TAU); ctx.fill(); ctx.strokeStyle = INK; ctx.lineWidth = 1.8; ctx.stroke(); ctx.fillStyle = '#bdb8a8'; ctx.beginPath(); ctx.ellipse(s.x, s.y + 52, 134, 60, 0, 0, TAU); ctx.fill(); ctx.stroke();
    ctx.strokeStyle = 'rgba(40,36,30,.5)'; ctx.lineWidth = 1.4; ctx.beginPath(); ctx.ellipse(s.x, s.y + 52, 88, 38, 0, 0, TAU); ctx.stroke(); ctx.beginPath(); ctx.ellipse(s.x, s.y + 52, 42, 18, 0, 0, TAU); ctx.stroke(); ctx.beginPath(); ctx.moveTo(s.x - 88, s.y + 52); ctx.lineTo(s.x + 88, s.y + 52); ctx.moveTo(s.x, s.y + 14); ctx.lineTo(s.x, s.y + 90); ctx.stroke();
    for (let i = 0; i < 9; i++) { const a = i / 9 * TAU + .3; if (Math.sin(a) < -.2) continue; stele(ctx, s.x + Math.cos(a) * 118, s.y + 52 + Math.sin(a) * 52, 1.1, 30 + (i % 3) * 6); }
    for (let i = 0; i < 2; i++) { const a = i ? 1.9 : 1.2; ctx.strokeStyle = '#3b2e24'; ctx.lineWidth = 3; ctx.beginPath(); ctx.moveTo(s.x - 50 + i * 100 - 14, s.y + 72); ctx.lineTo(s.x - 50 + i * 100 + 14, s.y + 72); ctx.stroke(); ctx.strokeStyle = '#cfd6dc'; ctx.lineWidth = 2; for (let k = 0; k < 4; k++) { ctx.beginPath(); ctx.moveTo(s.x - 50 + i * 100 - 9 + k * 6, s.y + 72); ctx.lineTo(s.x - 50 + i * 100 - 9 + k * 6 + (k - 1.5) * 1.5, s.y + 46 + k % 2 * 4); ctx.stroke(); } }
    flag(ctx, s.x - 100, s.y + 28, 1.1); flag(ctx, s.x + 100, s.y + 28, 1.1, '#3f7c8a'); }
  // 云海渡口: 悬空木栈道 + 云舟 + 灯塔
  { const s = SITES.dock; ctx.fillStyle = '#9a7a52'; ctx.fillRect(s.x - 34, s.y - 10, 68, 190); ctx.strokeStyle = INK; ctx.lineWidth = 1.6; ctx.strokeRect(s.x - 34, s.y - 10, 68, 190); ctx.strokeStyle = 'rgba(40,24,14,.45)'; ctx.lineWidth = 1; for (let y = s.y; y < s.y + 180; y += 9) { ctx.beginPath(); ctx.moveTo(s.x - 34, y); ctx.lineTo(s.x + 34, y); ctx.stroke(); }
    ctx.fillStyle = '#8a6a44'; ctx.fillRect(s.x - 94, s.y + 118, 188, 44); ctx.strokeRect(s.x - 94, s.y + 118, 188, 44); for (let x = s.x - 94; x < s.x + 94; x += 10) { ctx.beginPath(); ctx.moveTo(x, s.y + 118); ctx.lineTo(x, s.y + 162); ctx.stroke(); }
    for (const px of [-34, 34]) for (let y = s.y + 8; y < s.y + 180; y += 46) { ctx.fillStyle = '#3b2e24'; ctx.fillRect(s.x + px - 3, y - 6, 6, 12); }
    const bx = s.x + 130, by = s.y + 140; shadowE(ctx, bx, by + 30, 70, 14, .14); ctx.fillStyle = '#7a5a3a'; ctx.beginPath(); ctx.moveTo(bx - 60, by); ctx.quadraticCurveTo(bx, by + 40, bx + 70, by - 4); ctx.lineTo(bx + 60, by - 14); ctx.lineTo(bx - 52, by - 12); ctx.closePath(); ctx.fill(); ctx.strokeStyle = INK; ctx.lineWidth = 1.8; ctx.stroke();
    ctx.strokeStyle = '#3b2e24'; ctx.lineWidth = 3; ctx.beginPath(); ctx.moveTo(bx, by - 12); ctx.lineTo(bx, by - 74); ctx.stroke(); ctx.fillStyle = '#f2ece0'; ctx.beginPath(); ctx.moveTo(bx + 2, by - 72); ctx.quadraticCurveTo(bx + 40, by - 50, bx + 2, by - 22); ctx.closePath(); ctx.fill(); ctx.strokeStyle = INK; ctx.lineWidth = 1.4; ctx.stroke();
    wash(ctx, bx, by + 10, 70, '236,240,244', .8);
    const lx = s.x + 40, ly = s.y - 20; ctx.fillStyle = '#cfc7b4'; ctx.beginPath(); ctx.moveTo(lx - 14, ly + 40); ctx.lineTo(lx - 9, ly - 16); ctx.lineTo(lx + 9, ly - 16); ctx.lineTo(lx + 14, ly + 40); ctx.closePath(); ctx.fill(); ctx.strokeStyle = INK; ctx.lineWidth = 1.6; ctx.stroke(); ctx.fillStyle = '#f4d98a'; ctx.fillRect(lx - 9, ly - 30, 18, 14); ctx.strokeRect(lx - 9, ly - 30, 18, 14); roof(ctx, lx, ly - 28, 34, 14); wash(ctx, lx, ly - 22, 36, '255,224,140', .5); }
}
function paintGround() {
  const cv = mk(MW * SC, MH * SC), ctx = cv.getContext('2d'), rnd = mulberry(2026);
  ctx.scale(SC, SC); ctx.lineJoin = 'round';
  // 悬崖: 台地下方的岩壁
  ctx.save(); ctx.shadowColor = 'rgba(40,50,60,.45)'; ctx.shadowBlur = 24; ctx.shadowOffsetY = 18; groundPath(ctx, 34); ctx.fillStyle = '#6c675c'; ctx.fill(); ctx.restore();
  { groundPath(ctx, 34); const g = ctx.createLinearGradient(0, 200, 0, 1280); g.addColorStop(0, '#8a8574'); g.addColorStop(1, '#4e4b44'); ctx.fillStyle = g; ctx.fill();
    ctx.save(); groundPath(ctx, 34); ctx.clip(); ctx.strokeStyle = 'rgba(30,28,24,.35)'; ctx.lineWidth = 1.2; for (let i = 0; i < 700; i++) { const x = rnd() * MW, y = 700 + rnd() * 560, l = 10 + rnd() * 26; ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x + (rnd() - .5) * 4, y + l); ctx.stroke(); } ctx.restore(); }
  groundPath(ctx);
  { const g = ctx.createRadialGradient(1000, 600, 100, 1000, 650, 950); g.addColorStop(0, '#e2dfba'); g.addColorStop(.7, '#d4d8ae'); g.addColorStop(1, '#bcc79a'); ctx.fillStyle = g; ctx.fill(); }
  ctx.save(); groundPath(ctx); ctx.clip();
  for (let i = 0; i < 90; i++) wash(ctx, rnd() * MW, 120 + rnd() * 1100, 80 + rnd() * 200, i % 3 === 0 ? '140,168,110' : i % 3 === 1 ? '214,190,130' : '120,150,140', .09 + rnd() * .1);
  ctx.strokeStyle = 'rgba(70,98,60,.4)'; ctx.lineWidth = 1.2; for (let i = 0; i < 1600; i++) { const x = rnd() * MW, y = 100 + rnd() * 1120; ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x - 2, y - 5 - rnd() * 4); ctx.moveTo(x + 2, y); ctx.lineTo(x + 3, y - 4 - rnd() * 4); ctx.stroke(); }
  // 边缘墨晕
  groundPath(ctx); ctx.lineWidth = 46; ctx.strokeStyle = 'rgba(70,84,60,.18)'; ctx.stroke(); ctx.lineWidth = 16; ctx.strokeStyle = 'rgba(60,70,50,.22)'; ctx.stroke(); ctx.restore();
  groundPath(ctx); ctx.lineWidth = 2.4; ctx.strokeStyle = 'rgba(30,30,24,.7)'; ctx.stroke();
  // 河
  ctx.lineCap = 'round'; polyPath(ctx, RIVER); ctx.strokeStyle = 'rgba(40,60,70,.55)'; ctx.lineWidth = RIVER_W + 8; ctx.stroke(); ctx.strokeStyle = '#86aab2'; ctx.lineWidth = RIVER_W; ctx.stroke(); ctx.strokeStyle = '#b3d0d2'; ctx.lineWidth = RIVER_W * .55; ctx.stroke(); ctx.strokeStyle = 'rgba(255,255,255,.55)'; ctx.lineWidth = 1.4;
  for (let i = 3; i < RIVER.length - 3; i += 4) { const p = RIVER[i], t = tangentAt(RIVER, i), off = (rnd() - .5) * RIVER_W * .6; ctx.beginPath(); ctx.moveTo(p[0] - t[0] * 14 - t[1] * off, p[1] - t[1] * 14 + t[0] * off); ctx.lineTo(p[0] + t[0] * 14 - t[1] * off, p[1] + t[1] * 14 + t[0] * off); ctx.stroke(); }
  // 路
  for (const r of ROADS) { polyPath(ctx, r); ctx.strokeStyle = 'rgba(70,58,38,.38)'; ctx.lineWidth = 36; ctx.stroke(); ctx.strokeStyle = '#d9c99c'; ctx.lineWidth = 30; ctx.stroke(); ctx.strokeStyle = 'rgba(255,248,224,.5)'; ctx.lineWidth = 14; ctx.stroke(); ctx.setLineDash([2, 22]); ctx.strokeStyle = 'rgba(70,58,38,.55)'; ctx.lineWidth = 3; ctx.stroke(); ctx.setLineDash([]); }
  // 零散树木(按 y 排序); 避开路/地点
  const items = [];
  const nearAny = (x, y, rad) => { for (const k of ORDER) { const s = SITES[k]; if (Math.hypot(x - s.x, y - s.y) < 190 + rad) return true; } for (const o of OBST) if (Math.hypot(x - o[0], y - o[1]) < o[2] + 20) return true; for (const r of ROADS) for (let i = 0; i < r.length; i += 2) if (Math.hypot(x - r[i][0], y - r[i][1]) < 44 + rad) return true; const ri = nearestOnPoly(RIVER, x, y); return Math.hypot(RIVER[ri][0] - x, RIVER[ri][1] - y) < 50 + rad; };
  const inG = (x, y) => ((x - 1000) / 800) ** 2 + ((y - 650) / 480) ** 2 < 1 || Math.hypot(x - 1600, y - 1030) < 150 || Math.hypot(x - 420, y - 985) < 190;
  for (let n = 0, t = 0; n < 150 && t < 3000; t++) { const x = 120 + rnd() * (MW - 240), y = 130 + rnd() * 1040; if (!inG(x, y) || nearAny(x, y, 12)) continue; n++; items.push({ y, f: () => { const k = rnd(); if (k < .5) pine(ctx, x, y, .8 + rnd() * .5, rnd); else if (k < .75) blossom(ctx, x, y, 1, rnd, '#e8a9b6'); else if (k < .9) blossom(ctx, x, y, 1, rnd, '#c9513a'); else bamboo(ctx, x, y, .9, rnd, 5); } }); }
  for (const o of OBST) items.push({ y: o[1] + (o[3] === 'peak' ? o[2] * .5 : 0), f: () => { if (o[3] === 'grove') { for (let i = 0; i < 6; i++) pine(ctx, o[0] + Math.cos(i * 1.1) * o[2] * .6, o[1] + Math.sin(i * 1.1) * o[2] * .4, 1.1 + rnd() * .3, rnd); } else if (o[3] === 'pond') pond(ctx, o[0], o[1], o[2], rnd); else rockMt(ctx, o[0], o[1], o[2], rnd, o[3]); } });
  items.sort((a, b) => a.y - b.y); for (const it of items) it.f();
  // 地点建筑
  paintSites(ctx, rnd);
  // 桥
  for (const b of BRIDGES) { ctx.save(); ctx.translate(b.x, b.y); ctx.rotate(b.ang); ctx.fillStyle = '#9a7a52'; ctx.fillRect(-b.len / 2, -b.wid / 2, b.len, b.wid); ctx.strokeStyle = INK; ctx.lineWidth = 2; ctx.strokeRect(-b.len / 2, -b.wid / 2, b.len, b.wid); ctx.strokeStyle = 'rgba(40,24,14,.5)'; ctx.lineWidth = 1; for (let x = -b.len / 2 + 8; x < b.len / 2; x += 9) { ctx.beginPath(); ctx.moveTo(x, -b.wid / 2); ctx.lineTo(x, b.wid / 2); ctx.stroke(); } ctx.fillStyle = '#a63a2c'; for (const sy of [-b.wid / 2 - 3, b.wid / 2 - 1]) { ctx.fillRect(-b.len / 2, sy, b.len, 4); ctx.strokeRect(-b.len / 2, sy, b.len, 4); for (const px of [-b.len / 2, 0, b.len / 2 - 5]) ctx.fillRect(px, sy - 4, 5, 12); } ctx.restore(); }
  return cv;
}
function paintMask() {          // 通行 mask: 0 可走, 255 阻挡
  const cv = mk(MW * MS, MH * MS), ctx = cv.getContext('2d', { willReadFrequently: true });
  ctx.scale(MS, MS); ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, MW, MH);
  groundPath(ctx); ctx.fillStyle = '#000'; ctx.fill(); ctx.lineWidth = 34; ctx.strokeStyle = '#fff'; ctx.lineJoin = 'round'; ctx.stroke();
  ctx.fillStyle = '#fff'; for (const o of OBST) { ctx.beginPath(); ctx.arc(o[0], o[1] + (o[3] === 'peak' ? o[2] * .25 : 0), o[2] * (o[3] === 'peak' ? .85 : .9) + 10, 0, TAU); ctx.fill(); }
  polyPath(ctx, RIVER); ctx.lineWidth = RIVER_W + 26; ctx.lineCap = 'round'; ctx.strokeStyle = '#fff'; ctx.stroke();
  ctx.strokeStyle = '#000'; ctx.lineWidth = 92; for (const r of ROADS) { polyPath(ctx, r); ctx.stroke(); }
  for (const b of BRIDGES) { ctx.save(); ctx.translate(b.x, b.y); ctx.rotate(b.ang); ctx.fillStyle = '#000'; ctx.fillRect(-b.len / 2 - 30, -b.wid / 2 - 6, b.len + 60, b.wid + 12); ctx.restore(); }
  const d = SITES.dock; ctx.fillStyle = '#000'; ctx.fillRect(d.x - 38, d.y - 20, 76, 205); ctx.fillRect(d.x - 98, d.y + 112, 196, 56);
  ctx.fillStyle = '#fff'; for (const k of ORDER) { const s = SITES[k]; ctx.beginPath(); ctx.arc(s.bx, s.by, s.br, 0, TAU); ctx.fill(); }
  for (const k of ['hall']) { const s = SITES[k]; ctx.fillRect(s.x - 130, s.y - 20, 260, 56); }
  ctx.fillRect(SITES.herb.x - 110, SITES.herb.y - 58, 220, 14);
  const id = ctx.getImageData(0, 0, cv.width, cv.height).data, m = new Uint8Array(cv.width * cv.height); for (let i = 0; i < m.length; i++) m[i] = id[i * 4] > 127 ? 1 : 0;
  return { w: cv.width, h: cv.height, d: m };
}

/* ================= DOM / 样式 ================= */
(function css() {
  const st = document.createElement('style');
  st.textContent = `
  #jmap{position:fixed;inset:0;width:100%;height:100%;display:none;z-index:3;background:#d9d2bc;cursor:default}
  #jquest{position:fixed;left:22px;top:20px;z-index:4;display:none;min-width:230px;max-width:340px;padding:12px 18px 12px 20px;color:#2a2622;font-family:${FONT};
    background:linear-gradient(90deg,rgba(236,228,207,.93),rgba(228,219,192,.86));border:1px solid rgba(60,48,32,.65);border-left:6px solid #b8372b;box-shadow:0 2px 10px rgba(30,24,12,.35);pointer-events:none}
  #jquest b{display:block;font-size:13px;letter-spacing:6px;color:#8a3a2a;font-weight:normal;margin-bottom:4px}
  #jquest span{display:block;font-size:19px;line-height:1.55;letter-spacing:1px}
  #jquest small{display:block;margin-top:5px;font-size:13px;color:#6a5e48;letter-spacing:2px}
  #jtitle{position:fixed;left:50%;transform:translateX(-50%);top:14px;z-index:4;display:none;font-family:${FONT};font-size:22px;letter-spacing:12px;color:#2a2622;pointer-events:none;
    padding:5px 14px 5px 26px;background:rgba(236,228,207,.8);border:1px solid rgba(60,48,32,.6);border-top:3px solid #b8372b}
  #jtitle i{display:block;font-style:normal;font-size:13px;letter-spacing:4px;color:#b8372b;margin-top:10px;writing-mode:horizontal-tb;text-align:center}
  #jprompt{position:fixed;left:50%;bottom:96px;transform:translateX(-50%);z-index:4;display:none;padding:8px 26px;font-family:${FONT};font-size:23px;letter-spacing:4px;color:#2a2622;
    background:rgba(236,228,207,.94);border:1px solid #b8372b;box-shadow:0 0 14px rgba(184,55,43,.35);pointer-events:none;white-space:nowrap}
  #jprompt kbd{display:inline-block;padding:0 9px;margin-right:8px;border:1px solid #b8372b;color:#b8372b;font-family:inherit;background:rgba(255,255,255,.55)}
  #jlegend{position:fixed;right:20px;bottom:14px;z-index:4;display:none;font-family:${FONT};font-size:14px;letter-spacing:2px;color:#4a4030;padding:5px 12px;background:rgba(236,228,207,.78);pointer-events:none}
  #jbark{position:fixed;left:50%;bottom:150px;transform:translateX(-50%);z-index:4;display:none;max-width:70vw;padding:7px 24px;font-family:${FONT};font-size:20px;color:#ecdfb8;background:linear-gradient(rgba(14,28,42,.78),rgba(6,13,24,.84));border:1px solid rgba(214,180,110,.55);border-radius:4px;box-shadow:0 4px 16px rgba(0,0,0,.4);pointer-events:none}
  #jbark b{color:#e8c97a;margin-right:10px;font-weight:normal;letter-spacing:3px}
  #jfade{position:fixed;inset:0;z-index:9;pointer-events:none;opacity:0;background:radial-gradient(ellipse at center,#26221c,#0d0b09)}
  #jbanner{position:fixed;left:0;right:0;top:27%;z-index:8;text-align:center;pointer-events:none;opacity:0;font-family:${FONT};color:#f4ecd6;text-shadow:0 0 18px #000,0 0 4px #000}
  #jbanner h1{font-family:var(--brush,${FONT});font-size:clamp(44px,6.5vw,72px);letter-spacing:.3em;margin-left:.3em;font-weight:900;text-shadow:none;color:transparent;background:linear-gradient(180deg,#fff6d2 5%,#f3cf6a 50%,#b9822c 100%);-webkit-background-clip:text;background-clip:text;-webkit-text-stroke:1px rgba(255,226,140,.5);filter:drop-shadow(0 0 14px rgba(240,190,90,.5)) drop-shadow(0 3px 4px rgba(0,0,0,.8))}
  #jbanner p{font-size:20px;letter-spacing:4px;margin-top:12px;color:#e8d8a8}
  #screen button.jnew{font-size:25px;border-color:#e8c97a;background:linear-gradient(rgba(120,44,34,.82),rgba(66,24,20,.9));box-shadow:0 0 0 1px rgba(243,220,156,.35),0 4px 18px rgba(0,0,0,.45)}#screen button.jnew:hover{background:linear-gradient(rgba(160,60,44,.9),rgba(90,34,26,.94))}`;
  document.head.appendChild(st);
})();
const mkEl = (tag, id, html) => { const e = document.createElement(tag); e.id = id; if (html) e.innerHTML = html; document.body.appendChild(e); return e; };
const EL = {
  map: mkEl('canvas', 'jmap'), quest: mkEl('div', 'jquest'), title: mkEl('div', 'jtitle', '青云宗全境图'), prompt: mkEl('div', 'jprompt'),
  legend: mkEl('div', 'jlegend', 'WASD 移动　Shift 疾行　E 进入'), bark: mkEl('div', 'jbark'), fade: mkEl('div', 'jfade'), banner: mkEl('div', 'jbanner', '<h1></h1><p></p>'),
};
const show = (el, on, d = 'block') => { const v = on ? d : 'none'; if (el.style.display !== v) el.style.display = v; };
let _pt = '';
function setPrompt(html) { if (html === _pt) return; _pt = html; EL.prompt.innerHTML = html; show(EL.prompt, !!html); }

/* ================= 任务提示 ================= */
function questLine() {
  const f = J.flags;
  if (!f.exam_done) return '';
  if (!f.ch2_done) return J.site === 'duel' && J.stage === 'town' ? '与林霜师姐交谈。' : '去问剑台，寻林霜师姐。';
  return '云海一战已毕。宗门各处走走，听听弟子们怎么说。';
}
let _qk = '';
function updateQuest(on) {
  const txt = on ? questLine() : '', n = ORDER.filter(k => J.visited[k]).length, key = txt + n + on;
  if (key === _qk) return; _qk = key;
  if (!txt) { show(EL.quest, false); return; }
  EL.quest.innerHTML = `<b>任　务</b><span>${txt}</span><small>已游历 ${n} / ${ORDER.length} 处</small>`; show(EL.quest, true);
}

/* ================= 过场: 淡入淡出(由 update 驱动, 不依赖 setTimeout) ================= */
const FADE = { ph: 0, t: 0, out: .5, inn: .7, cb: null, op: 0, bt: 0, bShow: false };
function fadeThen(cb, out = .5, inn = .7) { FADE.ph = 1; FADE.t = 0; FADE.out = out; FADE.inn = inn; FADE.cb = cb; J.busy = true; }
function setFade(o) { o = Math.round(o * 100) / 100; if (o !== FADE.op) { FADE.op = o; EL.fade.style.opacity = o; } }
function fadeStep(dt) {
  if (FADE.ph === 1) { FADE.t += dt; setFade(clamp(FADE.t / FADE.out, 0, 1)); if (FADE.t >= FADE.out) { FADE.ph = 2; const f = FADE.cb; FADE.cb = null; try { f && f(); } catch (e) { console.error('journey transition', e); } FADE.t = 0; } }
  else if (FADE.ph === 2) { FADE.ph = 3; FADE.t = 0; setFade(1); }
  else if (FADE.ph === 3) { FADE.t += dt; setFade(1 - clamp(FADE.t / FADE.inn, 0, 1)); if (FADE.t >= FADE.inn) { FADE.ph = 0; J.busy = false; setFade(0); } }
  if (FADE.bShow) { FADE.bt += dt; const a = FADE.bt < .5 ? FADE.bt / .5 : FADE.bt > 3.2 ? 1 - (FADE.bt - 3.2) / .8 : 1; EL.banner.style.opacity = clamp(a, 0, 1).toFixed(2); if (FADE.bt > 4) { FADE.bShow = false; EL.banner.style.opacity = 0; } }
}
function banner(title, sub) { EL.banner.firstChild.textContent = title; EL.banner.lastChild.textContent = sub || ''; FADE.bt = -.9; FADE.bShow = true; EL.banner.style.opacity = 0; }

/* ================= 2D 地图运行时 ================= */
const MAP = { ready: false, w: 0, h: 0, dpr: 1, x: 0, y: 0, vx: 0, vy: 0, face: 1, cx: 0, cy: 0, zoom: 1, intro: 1, t: 0, near: null, moving: false, trail: new Float32Array(48), tn: 0, tt: 0, clouds: [], spr: [], vig: null, mask: null, back: null, ground: null, c: null };
function cloudSprite(seed) {
  const cv = mk(640, 240), c = cv.getContext('2d'), r = mulberry(seed);
  for (let i = 0; i < 18; i++) { const x = 110 + r() * 420, y = 100 + r() * 60 - Math.abs(x - 320) * .12, rad = 46 + r() * 52; const g = c.createRadialGradient(x, y, 0, x, y, rad); g.addColorStop(0, 'rgba(255,255,255,.8)'); g.addColorStop(.6, 'rgba(244,248,250,.4)'); g.addColorStop(1, 'rgba(240,246,250,0)'); c.fillStyle = g; c.fillRect(x - rad, y - rad, rad * 2, rad * 2); }
  const g2 = c.createLinearGradient(0, 120, 0, 240); g2.addColorStop(0, 'rgba(255,255,255,0)'); g2.addColorStop(1, 'rgba(255,255,255,0)'); return cv;
}
function buildMap() {
  if (MAP.ready) return; const t0 = performance.now();
  MAP.back = paintBackdrop(); MAP.ground = paintGround(); MAP.mask = paintMask();
  for (let i = 0; i < 4; i++) MAP.spr.push(cloudSprite(300 + i * 17));
  const r = mulberry(5);
  for (let i = 0; i < 7; i++) MAP.clouds.push({ s: i % 4, x: r() * 2400, y: r() * 1200, f: 1.35, sc: .9 + r() * .8, a: .55, v: 6 + r() * 6, layer: 0 });
  for (let i = 0; i < 4; i++) MAP.clouds.push({ s: i % 4, x: r() * 2400, y: r() * 1200, f: 1.95, sc: 1.8 + r() * 1.2, a: .34, v: 14 + r() * 8, layer: 1 });
  for (let i = 0; i < 8; i++) MAP.clouds.push({ s: (i + 1) % 4, x: r() * 2400, y: 880 + r() * 360, f: .9, sc: 1 + r(), a: .5, v: 4 + r() * 5, layer: 2 });      // 背景层云海流云(在地表图之下)
  MAP.c = EL.map.getContext('2d'); MAP.ready = true; MAP.buildMs = Math.round(performance.now() - t0);
}
function mapResize() {
  const dpr = Math.min(window.devicePixelRatio || 1, 1.5); MAP.dpr = dpr; MAP.w = Math.round(innerWidth * dpr); MAP.h = Math.round(innerHeight * dpr);
  if (EL.map.width !== MAP.w || EL.map.height !== MAP.h) { EL.map.width = MAP.w; EL.map.height = MAP.h; }
  const g = MAP.c.createRadialGradient(MAP.w / 2, MAP.h / 2, Math.min(MAP.w, MAP.h) * .35, MAP.w / 2, MAP.h / 2, Math.hypot(MAP.w, MAP.h) * .55); g.addColorStop(0, 'rgba(70,56,36,0)'); g.addColorStop(1, 'rgba(70,56,36,.42)'); MAP.vig = g;
  MAP.base = Math.max(MAP.w / 1700, MAP.h / 1060, MAP.w / MW, MAP.h / MH);
}
addEventListener('resize', () => { if (MAP.ready) mapResize(); });
const mapWalk = (x, y) => { const m = MAP.mask, ix = (x * MS) | 0, iy = (y * MS) | 0; return ix >= 0 && iy >= 0 && ix < m.w && iy < m.h && m.d[iy * m.w + ix] === 0; };
function nearSite() { let best = null, bd = 95; for (let i = 0; i < ORDER.length; i++) { const s = SITES[ORDER[i]], d = Math.hypot(MAP.x - s.ax, MAP.y - s.ay); if (d < bd) { bd = d; best = ORDER[i]; } } return best; }
function mapEnterAt(site) {         // 进入地图界面(在淡出黑屏期间调用)
  buildMap(); mapResize(); const s = SITES[site] || SITES.plaza;
  MAP.x = s.ax; MAP.y = s.ay; MAP.vx = MAP.vy = 0; MAP.cx = MAP.x; MAP.cy = MAP.y; MAP.intro = 0; MAP.tn = 0; MAP.near = null; MAP.trail.fill(-9999);
  if (document.pointerLockElement) document.exitPointerLock();
  G.journeyReset(); G.setMode('map'); G.hideHud(); J.stage = 'map'; J.site = site; save();
  EL.legend.textContent = 'WASD 移动　Shift 疾行　E 进入';   show(EL.map, true); show(EL.title, true); show(EL.legend, true); show(EL.bark, false); setPrompt(''); updateQuest(true);
}
function mapLeave() { show(EL.map, false); show(EL.title, false); show(EL.legend, false); setPrompt(''); }
function drawMarker(c, x, y, t) {
  const mv = MAP.moving, bob = mv ? Math.abs(Math.sin(t * 11)) * 3 : Math.sin(t * 2) * .8, f = MAP.face, y0 = y - bob;
  c.fillStyle = 'rgba(30,26,18,.28)'; c.beginPath(); c.ellipse(x, y + 3, 14, 5, 0, 0, TAU); c.fill();
  c.strokeStyle = `rgba(184,55,43,${.45 + .25 * Math.sin(t * 3)})`; c.lineWidth = 2.2; c.beginPath(); c.ellipse(x, y + 3, 22 + Math.sin(t * 3) * 2, 8 + Math.sin(t * 3), 0, 0, TAU); c.stroke();
  c.lineJoin = 'round'; c.lineCap = 'round'; c.strokeStyle = '#7d8896'; c.lineWidth = 3; c.beginPath(); c.moveTo(x - f * 7, y0 - 33); c.lineTo(x + f * 11, y0 - 6); c.stroke(); c.strokeStyle = INK; c.lineWidth = 1; c.stroke();
  c.fillStyle = '#f4f1e6'; c.strokeStyle = INK; c.lineWidth = 1.8; c.beginPath(); c.moveTo(x - 10, y0 - 2); c.lineTo(x + 10, y0 - 2); c.lineTo(x + 6, y0 - 27); c.lineTo(x - 6, y0 - 27); c.closePath(); c.fill(); c.stroke();
  c.fillStyle = '#3f98c4'; c.fillRect(x - 8, y0 - 17, 16, 4); c.strokeRect(x - 8, y0 - 17, 16, 4);
  c.fillStyle = '#f0d3b8'; c.beginPath(); c.arc(x, y0 - 33, 7, 0, TAU); c.fill(); c.stroke();
  c.fillStyle = '#15181f'; c.beginPath(); c.arc(x, y0 - 36, 7, Math.PI * 1.05, Math.PI * 1.95); c.fill(); c.beginPath(); c.arc(x - f * 1, y0 - 44, 3.6, 0, TAU); c.fill();
  c.fillStyle = '#f4f1e6'; c.beginPath(); c.arc(x + f * 9, y0 - 21, 3.6, 0, TAU); c.fill(); c.stroke();
}
function drawLabel(c, k, near, t) {
  const s = SITES[k], vis = J.visited[k], sc = near ? 1.18 : 1, x = s.x, y = s.y + s.ly;
  c.font = `bold ${30 * sc}px ${FONT}`; c.textAlign = 'center'; c.textBaseline = 'middle'; const w = c.measureText(s.name).width + 46 * sc, h = 42 * sc;
  c.fillStyle = near ? 'rgba(244,236,214,.96)' : 'rgba(236,228,207,.84)'; c.strokeStyle = near ? VERM : 'rgba(50,40,28,.75)'; c.lineWidth = near ? 2.6 : 1.4;
  c.beginPath(); c.rect(x - w / 2, y - h / 2, w, h); c.fill(); c.stroke();
  c.strokeStyle = 'rgba(50,40,28,.35)'; c.lineWidth = 1; c.strokeRect(x - w / 2 + 3, y - h / 2 + 3, w - 6, h - 6);
  c.fillStyle = INK; c.fillText(s.name, x + 8 * sc, y + 1);
  c.fillStyle = VERM; c.fillRect(x - w / 2 + 8 * sc, y - 13 * sc, 26 * sc, 26 * sc); c.fillStyle = '#f7ead0'; c.font = `bold ${17 * sc}px ${FONT}`; c.fillText(s.seal, x - w / 2 + 21 * sc, y + 1);
  if (vis) { c.fillStyle = VERM; c.beginPath(); c.arc(x + w / 2 - 2, y - h / 2 + 2, 9, 0, TAU); c.fill(); c.fillStyle = '#f7ead0'; c.font = `bold 12px ${FONT}`; c.fillText('游', x + w / 2 - 2, y - h / 2 + 3); }
  if (near) {
    const a = .5 + .3 * Math.sin(t * 4); c.strokeStyle = `rgba(184,55,43,${a})`; c.lineWidth = 3.2; c.beginPath(); c.ellipse(s.ax, s.ay, 54 + Math.sin(t * 4) * 3, 22, 0, 0, TAU); c.stroke();
    const by = s.y - 110 - Math.abs(Math.sin(t * 4)) * 8; c.fillStyle = VERM; c.beginPath(); c.moveTo(s.x, by + 14); c.lineTo(s.x - 11, by); c.lineTo(s.x + 11, by); c.closePath(); c.fill();
  }
}
const RT = RIVER.map((p, i) => tangentAt(RIVER, i));
function mapUpdate(dt) {
  const K = G.keys, c = MAP.c; MAP.t += dt; const t = MAP.t;
  if (MAP.intro < 1) MAP.intro = Math.min(1, MAP.intro + dt / 1.5);
  // 输入 + 惯性 + 碰撞
  let ix = 0, iy = 0;
  if (!J.busy && S_mode() === 'map') { if (K.KeyA || K.ArrowLeft) ix -= 1; if (K.KeyD || K.ArrowRight) ix += 1; if (K.KeyW || K.ArrowUp) iy -= 1; if (K.KeyS || K.ArrowDown) iy += 1; }
  if (ix && iy) { ix *= .7071; iy *= .7071; }
  const run = K.ShiftLeft || K.ShiftRight, spd = run ? 430 : 255, k = 1 - Math.exp(-dt * (ix || iy ? 6.5 : 7.5));
  MAP.vx = lerp(MAP.vx, ix * spd, k); MAP.vy = lerp(MAP.vy, iy * spd, k);
  const nx = MAP.x + MAP.vx * dt, ny = MAP.y + MAP.vy * dt;
  if (mapWalk(nx, MAP.y)) MAP.x = nx; else MAP.vx *= -.1; if (mapWalk(MAP.x, ny)) MAP.y = ny; else MAP.vy *= -.1;
  MAP.moving = Math.hypot(MAP.vx, MAP.vy) > 30; if (Math.abs(MAP.vx) > 20) MAP.face = MAP.vx > 0 ? 1 : -1;
  if (MAP.moving) { MAP.tt -= dt; if (MAP.tt <= 0) { MAP.tt = .07; const n = MAP.trail.length / 2; MAP.tn = (MAP.tn + 1) % n; MAP.trail[MAP.tn * 2] = MAP.x; MAP.trail[MAP.tn * 2 + 1] = MAP.y; } }
  MAP.near = nearSite();
  if (!J.busy) setPrompt(MAP.near ? `<kbd>E</kbd>进入 · ${SITES[MAP.near].name}` : '');
  // 相机
  const W = MAP.w, H = MAP.h, ease = 1 - Math.pow(1 - MAP.intro, 3), zoom = MAP.base * (1 - .2 * (1 - ease)), vw = W / zoom, vh = H / zoom;
  const tx = clamp(MAP.x + MAP.vx * .25, vw / 2, MW - vw / 2), ty = clamp(MAP.y + MAP.vy * .25 - 30, vh / 2, MH - vh / 2), kc = 1 - Math.exp(-dt * 4);
  MAP.cx = lerp(MAP.cx, tx, kc); MAP.cy = lerp(MAP.cy, ty, kc); const cx = clamp(MAP.cx, vw / 2, MW - vw / 2), cy = clamp(MAP.cy, vh / 2, MH - vh / 2);
  // 背景(视差 .9)
  const bx = MW / 2 + (cx - MW / 2) * .9, by = MH / 2 + (cy - MH / 2) * .9;
  c.imageSmoothingEnabled = true; c.imageSmoothingQuality = 'high';
  c.drawImage(MAP.back, (bx - vw / 2 + BM) * BS, (by - vh / 2 + BMY) * BS, vw * BS, vh * BS, 0, 0, W, H);
  drawClouds(c, 2, zoom, cx, cy, dt);
  c.drawImage(MAP.ground, (cx - vw / 2) * SC, (cy - vh / 2) * SC, vw * SC, vh * SC, 0, 0, W, H);
  // 世界层动态元素
  c.save(); c.translate(W / 2 - cx * zoom, H / 2 - cy * zoom); c.scale(zoom, zoom);
  c.lineCap = 'round'; c.lineWidth = 1.6; const nR = RIVER.length - 1;
  for (let i = 0; i < 46; i++) { const u = ((i / 46) + t * .035) % 1, j = Math.min(nR, (u * nR) | 0), p = RIVER[j], tg = RT[j], off = Math.sin(i * 7.3) * RIVER_W * .3, a = .25 + .3 * Math.sin(t * 2 + i); if (p[0] < cx - vw / 2 - 20 || p[0] > cx + vw / 2 + 20) continue; c.strokeStyle = `rgba(255,255,255,${a})`; c.beginPath(); c.moveTo(p[0] - tg[0] * 8 - tg[1] * off, p[1] - tg[1] * 8 + tg[0] * off); c.lineTo(p[0] + tg[0] * 8 - tg[1] * off, p[1] + tg[1] * 8 + tg[0] * off); c.stroke(); }
  const hb = SITES.herb; for (let i = 0; i < 6; i++) { const u = (t * .3 + i / 6) % 1; c.fillStyle = `rgba(236,236,230,${.38 * (1 - u)})`; c.beginPath(); c.arc(hb.x + 70 + Math.sin(u * 6 + i) * 9, hb.y - 62 - u * 70, 5 + u * 15, 0, TAU); c.fill(); }
  const dk = SITES.dock, gl = .5 + .3 * Math.sin(t * 2.2); c.fillStyle = `rgba(255,214,120,${gl * .35})`; c.beginPath(); c.arc(dk.x + 40, dk.y - 42, 30 + gl * 6, 0, TAU); c.fill();
  const tr = MAP.trail, nT = tr.length / 2; for (let i = 1; i <= nT; i++) { const id = (MAP.tn - i + nT * 2) % nT, px = tr[id * 2]; if (px < -9000) continue; c.fillStyle = `rgba(42,38,34,${.32 * (1 - i / nT)})`; c.beginPath(); c.ellipse(px, tr[id * 2 + 1] + 2, 5 * (1 - i / nT) + 1.5, 2.2, 0, 0, TAU); c.fill(); }
  // 标签 / 玩家(按 y 先后: 玩家在建筑北侧时被建筑遮挡无需处理, 直接最上)
  for (let i = 0; i < ORDER.length; i++) drawLabel(c, ORDER[i], ORDER[i] === MAP.near, t);
  drawMarker(c, MAP.x, MAP.y, t);
  c.restore();
  drawClouds(c, 0, zoom, cx, cy, dt); drawClouds(c, 1, zoom, cx, cy, dt);
  c.fillStyle = MAP.vig; c.fillRect(0, 0, W, H);
}
function drawClouds(c, layer, zoom, cx, cy, dt) {
  const W = MAP.w, H = MAP.h, spanX = W + 900, spanY = H + 500;
  for (let i = 0; i < MAP.clouds.length; i++) {
    const o = MAP.clouds[i]; if (o.layer !== layer) continue; o.x += o.v * dt * zoom * .5;
    const spr = MAP.spr[o.s], sw = spr.width * o.sc * zoom * .55, sh = spr.height * o.sc * zoom * .55;
    let sx, sy;
    if (layer === 2) { sx = ((o.x * zoom * .6 - cx * zoom * o.f) % spanX + spanX) % spanX - 450; sy = (o.y - cy) * zoom * o.f + H * .5; if (sy < H * .55) continue; }
    else { sx = ((o.x - cx * zoom * o.f * .8) % spanX + spanX) % spanX - 450; sy = ((o.y - cy * zoom * o.f * .5) % spanY + spanY) % spanY - 250; }
    c.globalAlpha = o.a * (layer === 2 ? 1 : (.8 + .2 * Math.sin(MAP.t * .3 + i))); c.drawImage(spr, sx, sy, sw, sh);
  }
  c.globalAlpha = 1;
}
const S_mode = () => G.S.mode;
function mapEnter() {
  if (J.busy || G.S.mode !== 'map' || !MAP.near) return; const k = MAP.near; G.audio();
  fadeThen(() => { mapLeave(); enterTown(k); });
}
EL.map.addEventListener('mousedown', e => { if (e.button === 0) mapEnter(); });

/* ================= 城内模式(3D 步行 + NPC 对白) ================= */
const TOWN = { active: false, kind: '', root: null, info: null, npcs: [], exitMarker: null, nearNpc: -1, inExit: false, colliders: [], saveCam: null };
const NPC_OPTS = { speed: 0, glow: 0 };
const hexOf = v => typeof v === 'string' ? parseInt(v.replace('#', '').replace(/^0x/i, ''), 16) : v;
function makeLook(look) { const o = {}; for (const k in look) { const v = look[k]; o[k] = (/^(robe|trim|hair|skin|boots|cape|glow)$/.test(k)) ? hexOf(v) : v; } return o; }
function tagSprite(text, color, big) {
  const cv = mk(256, 72), c = cv.getContext('2d'); c.font = `bold ${big ? 66 : 34}px ${FONT}`; c.textAlign = 'center'; c.textBaseline = 'middle'; c.lineJoin = 'round';
  c.lineWidth = 8; c.strokeStyle = 'rgba(10,14,24,.85)'; c.strokeText(text, 128, 38); c.fillStyle = color; c.fillText(text, 128, 38);
  const tex = new T.CanvasTexture(cv), sp = new T.Sprite(new T.SpriteMaterial({ map: tex, transparent: true, depthTest: false, depthWrite: false }));
  sp.scale.set(big ? 2.4 : 1.9, big ? .68 : .53, 1); sp.renderOrder = 20; return sp;
}
function fallbackInfo() {          // 世界侧未提供 town 场景时: 以出生点为中心在可走处摆 NPC/出口(开发用后备)
  const sp = QY.sceneInfo && QY.sceneInfo.spawn || [0, 6], W = QY.walkable, spots = [];
  for (let i = 0; i < 40 && spots.length < 6; i++) { const a = i * 2.399 + .5, r = 6 + (i % 5) * 1.6, x = sp[0] + Math.cos(a) * r, z = sp[1] + Math.sin(a) * r; if (W(x, z) && W(x + 1.5, z) && W(x - 1.5, z) && W(x, z + 1.5) && W(x, z - 1.5) && Math.hypot(x - sp[0], z - sp[1]) > 4) spots.push({ x, z, yaw: Math.atan2(sp[0] - x, sp[1] - z) }); }
  let ex = sp[0], ez = sp[1] + 10; for (let i = 0; i < 30; i++) { const a = i * .9 + 1.2, x = sp[0] + Math.cos(a) * 12, z = sp[1] + Math.sin(a) * 12; if (W(x, z) && W(x + 1.5, z) && W(x, z + 1.5)) { ex = x; ez = z; break; } }
  return { town: false, spawn: sp.slice(), spawnYaw: Math.PI, exit: { x: ex, z: ez, r: 2.6 }, npcSpots: spots, bounds: { r: 40 }, name: '' };
}
function buildFallbackExit(info) {
  const g = new T.Group(), m = new T.MeshBasicMaterial({ color: 0xffe2a0, transparent: true, opacity: .35, blending: T.AdditiveBlending, depthWrite: false });
  const pil = new T.Mesh(new T.CylinderGeometry(info.exit.r * .8, info.exit.r * .8, 7, 20, 1, true), m), ring = new T.Mesh(new T.TorusGeometry(info.exit.r, .08, 6, 36), new T.MeshBasicMaterial({ color: 0xffd98a }));
  ring.rotation.x = Math.PI / 2; pil.position.y = 3.5; g.add(pil, ring); g.position.set(info.exit.x, G.terrainH(info.exit.x, info.exit.z) + .1, info.exit.z); return g;
}
function clearTown() {
  if (!TOWN.active && !TOWN.root) return;
  if (TOWN.root) { G.scene.remove(TOWN.root); TOWN.root.traverse(o => { if (o.isSprite) { if (o.material.map) o.material.map.dispose(); o.material.dispose(); } }); TOWN.root = null; }
  for (const c of TOWN.colliders) { const i = QY.colliders.indexOf(c); if (i >= 0) QY.colliders.splice(i, 1); }
  TOWN.colliders.length = 0; TOWN.npcs.length = 0; TOWN.active = false; TOWN.exitMarker = null; TOWN.nearNpc = -1; TOWN.inExit = false;
  G.cam.dist = 6.4; G.cam.pitch = -.14; show(EL.bark, false); show(EL.legend, false);
}
function enterTown(kind) {
  clearTown(); G.journeyReset();
  let ok = true; try { G.loadScene(kind); } catch (e) { console.warn('journey: loadScene', kind, e); ok = false; }
  if (!ok || !QY.sceneInfo) { G.loadScene('plaza'); }
  const si = QY.sceneInfo || {}; let info = si.town ? si : Object.assign({}, fallbackInfo(), { spawn: si.spawn || [0, 6] });
  if (!info.exit) info = Object.assign({}, fallbackInfo(), info, { exit: fallbackInfo().exit });
  if (!info.npcSpots || !info.npcSpots.length) info = Object.assign({}, info, { npcSpots: fallbackInfo().npcSpots });
  TOWN.pk = null; TOWN.info = info; TOWN.kind = kind; TOWN.active = true; TOWN.root = new T.Group(); G.scene.add(TOWN.root);
  G.setAudience(false);
  if (!si.town) { TOWN.exitMarker = buildFallbackExit(info); TOWN.root.add(TOWN.exitMarker); }
  const { P, cam } = G; G.setMode('town'); J.stage = 'town'; J.site = kind; J.visited[kind] = true;
  const sx = info.spawn[0], sz = info.spawn[1], yaw = info.spawnYaw != null ? info.spawnYaw : Math.PI;
  P.pos.set(sx, G.terrainH(sx, sz), sz); P.vel.set(0, 0, 0); P.kb.set(0, 0, 0); P.vy = 0; P.fly = false; P.onGround = true; P.dead = false; P.hspeed = 0; P.yaw = yaw; cam.yaw = yaw - Math.PI;
  cam.pitch = -.34; cam.dist = 7.6; cam.fp = false; cam.snap = true; G.hideHud();
  const data = (LOCS[kind] && LOCS[kind].npcs) || [], spots = info.npcSpots;
  data.forEach((nd, i) => {
    const sp = spots[(nd.spot != null ? nd.spot : i) % spots.length]; if (!sp) return;
    const rig = QY.makeRig(makeLook(nd.look || {})), y = G.terrainH(sp.x, sp.z);
    rig.root.position.set(sp.x, y, sp.z); rig.root.rotation.y = sp.yaw || 0; TOWN.root.add(rig.root); if (QY.grade && QY.grade.char) QY.grade.char(rig.root, kind); if (QY.style) QY.style.apply(rig.root, { kind: 'char', minR: .28 });
    const tag = tagSprite(nd.name, nd.id === 'lin_shuang' ? '#ffd98a' : '#e8f0ff'); tag.position.set(sp.x, y + 2.35 * (nd.look && nd.look.scale || 1), sp.z); tag.visible = false; TOWN.root.add(tag);
    let mark = null; if (nd.id === 'lin_shuang' && !J.flags.ch2_done) { mark = tagSprite('！', '#ffd36a', true); mark.position.set(sp.x, y + 3.0, sp.z); TOWN.root.add(mark); }
    const col = { x: sp.x, z: sp.z, r: .5, y0: y, y1: y + 1.9 }; QY.colliders.push(col); TOWN.colliders.push(col);
    TOWN.npcs.push({ d: nd, rig, tag, mark, x: sp.x, z: sp.z, y, yaw0: sp.yaw || 0, yaw: sp.yaw || 0, barked: false, dist2: 1e9 });
  });
  EL.legend.textContent = 'WASD 移动　Shift 疾行　点击画面后鼠标转向　E 交谈 / 离开'; show(EL.legend, true);
  const L = LOCS[kind] || {}; banner((si.name || L.title || (SITES[kind] && SITES[kind].name) || ''), L.enter_bark ? L.enter_bark[1] : ''); J.barkPending = null;
  save(); updateQuest(true);
}
const condOK = c => { if (c == null || c === '') return true; if (Array.isArray(c)) return c.every(condOK); return c[0] === '!' ? !J.flags[c.slice(1)] : !!J.flags[c]; };
function pickTalk(nd) {
  const F = J.flags;
  if (nd.id === 'lin_shuang' && !F.ch2_done) return { lines: lines('lin_shuang_call'), trigger: true };
  for (const t of nd.talk || []) { const key = 'told_' + nd.id + '_' + t.id; if (F[key] || !condOK(t.if)) continue; F[key] = 1; for (const s of [].concat(t.set || [])) F[s] = 1; return { lines: t.lines }; }
  return { lines: nd.after && nd.after.length ? nd.after : [[nd.name, '……']] };
}
function townInteract() {
  if (J.busy || G.S.mode !== 'town') return;
  if (TOWN.nearNpc >= 0) {
    const n = TOWN.npcs[TOWN.nearNpc], pick = pickTalk(n.d), P = G.P; n.talking = true;
    P.yaw = Math.atan2(n.x - P.pos.x, n.z - P.pos.z); setPrompt(''); show(EL.bark, false); save();
    G.showDialogue(pick.lines, () => { n.talking = false; G.setMode('town'); if (pick.trigger) { J.flags.lin_called = true; save(); startCh2(); } else save(); }, true);
  } else if (TOWN.inExit) { G.audio(); fadeThen(() => { clearTown(); G.setAudience(true); mapEnterAt(J.site); }); }
}
function startCh2() {
  J.busy = true; fadeThen(() => { clearTown(); G.journeyReset(); J.stage = 'ch2'; G.startChapter2(); });
}
let _bt = 0;
function townUpdate(dt) {
  const { P, S } = G, N = TOWN.npcs, px = P.pos.x, pz = P.pos.z, t = S.time;
  let near = -1, nd = 10.5;       // 3.2m^2
  for (let i = 0; i < N.length; i++) {
    const n = N[i], dx = n.x - px, dz = n.z - pz, d2 = dx * dx + dz * dz; n.dist2 = d2;
    if (d2 < nd) { nd = d2; near = i; }
    const fy = (d2 < 64 || n.talking) ? Math.atan2(-dx, -dz) : n.yaw0;
    n.yaw = G.angLerp(n.yaw, fy, 1 - Math.exp(-dt * 5)); n.rig.root.rotation.y = n.yaw;
    if (d2 < 2500) n.rig.update(dt, NPC_OPTS);
    n.tag.visible = d2 < 256; if (n.mark) n.mark.position.y = n.y + 3.0 + Math.sin(t * 3) * .12;
    if (!n.barked && d2 < 30 && n.d.bark && S.mode === 'town') { n.barked = true; EL.bark.innerHTML = `<b>${n.d.bark[0]}</b>${n.d.bark[1]}`; show(EL.bark, true); _bt = 3.2; }
  }
  if (_bt > 0) { _bt -= dt; if (_bt <= 0 || S.mode !== 'town') show(EL.bark, false); }
  if (J.barkPending && !J.busy && S.mode === 'town' && FADE.bt > 0.2) { const b = J.barkPending; J.barkPending = null; if (b[0]) { EL.bark.innerHTML = `<b>${b[0]}</b>${b[1]}`; show(EL.bark, true); _bt = 3.5; } }
  TOWN.nearNpc = near; const ex = TOWN.info.exit, ddx = px - ex.x, ddz = pz - ex.z; TOWN.inExit = ddx * ddx + ddz * ddz < ex.r * ex.r;
  if (TOWN.exitMarker) { const m = TOWN.exitMarker; m.children[1].scale.setScalar(1 + Math.sin(t * 3) * .04); m.children[0].material.opacity = .3 + Math.sin(t * 2.4) * .08; }
  const pk = (S.mode === 'town' && !J.busy) ? (near >= 0 ? near : TOWN.inExit ? -2 : -1) : -3;
  if (pk !== TOWN.pk) { TOWN.pk = pk; setPrompt(pk >= 0 ? `<kbd>E</kbd>交谈 · ${N[pk].d.name}` : pk === -2 ? '<kbd>E</kbd>离开 · 回宗门地图' : ''); }
}

/* ================= 流程 ================= */
function onExamEnd() {          // 第一章打完(game.js nextStep 'end' 钩子)
  J.stage = 'elder'; J.flags.exam_done = true; G.S.mode = 'wait';
  G.showDialogue(lines('elder_after_exam'), () => { save(); fadeThen(() => mapEnterAt('plaza'), .7, .8); });
}
function onCh2End() {           // 第二章打完(STORY2 'end2' 钩子)
  J.stage = 'epilogue'; J.flags.ch2_done = true; G.S.mode = 'wait';
  G.showDialogue(lines('ch2_epilogue'), () => { save(); fadeThen(() => mapEnterAt('duel'), .7, .8); });
}
function onDefeat(scr) {        // 第二章失败: 追加「回宗门地图」
  if (!J.flags.exam_done || G.S.fightKind !== 'cloudgroup') return;
  const b = document.createElement('button'); b.className = 'sub'; b.textContent = '回 宗 门 地 图'; b.onclick = () => { scr.classList.add('hide'); fadeThen(() => mapEnterAt('duel'), .4, .7); };
  const r = $('retryBtn'); r.parentNode.insertBefore(b, r.nextSibling);
}
function newGame() {
  Object.assign(J, { active: true, stage: 'exam', site: 'plaza', visited: {}, flags: {}, busy: false }); _qk = '';
  clearTown(); G.startChapter1();
}
function continueGame() {
  const s = readSave(); if (!s) return; G.goFullscreen(); G.audio();
  Object.assign(J, { active: true, stage: 'map', site: s.site || 'plaza', visited: s.visited || {}, flags: s.flags || {}, busy: false }); _qk = '';
  const P = G.P; P.gongfa = (s.pg || [['qingyun', 2], ['guanwei', 1]]).map(([id, lv]) => ({ id, lv })); P.realm = s.pr != null ? s.pr : G.R_JIDI; P.stage = s.ps != null ? s.ps : 0;
  $('screen').classList.add('hide'); clearTown(); G.journeyReset(); if (G.S.scene !== 'plaza') G.loadScene('plaza'); G.applyRealm();
  G.setMode('wait'); setFade(1); FADE.ph = 2; FADE.cb = null; J.busy = true; mapEnterAt(J.site);
}
(function titleButtons() {
  const sb = $('startBtn'), row = sb.parentNode, nb = document.createElement('button'); nb.id = 'newBtn'; nb.className = 'jnew'; nb.textContent = '从 头 来 过'; row.insertBefore(nb, sb);
  let cb = null, armed = 0;
  const refresh = () => { const has = !!readSave(); if (has && !cb) { cb = document.createElement('button'); cb.id = 'contBtn'; cb.textContent = '继 续'; row.insertBefore(cb, sb); cb.onclick = continueGame; } if (!has && cb) { cb.remove(); cb = null; } };
  refresh(); QY.journeyRefreshTitle = refresh;
  nb.onclick = () => { if (readSave() && !armed) { armed = 1; nb.textContent = '覆 盖 存 档 ？ 再 点 一 次'; setTimeout(() => { armed = 0; nb.textContent = '从 头 来 过'; }, 3500); return; } newGame(); };
  for (const id of ['startBtn', 'ch2Btn', 'freeBtn']) $(id).addEventListener('click', () => { J.active = false; clearTown(); }, true);      // 老入口: 退出 journey 模式
})();
addEventListener('keydown', e => {
  if (e.repeat || !J.active || J.busy) return;
  if (e.code === 'KeyE') { const m = G.S.mode; if (m === 'map') mapEnter(); else if (m === 'town') townInteract(); else if (m === 'dialogue' && TOWN.active) G.advance(); }
});
function update(dt) {
  if (!J.active) return; fadeStep(dt); const m = G.S.mode;
  if (m === 'map') mapUpdate(dt); else if (TOWN.active && (m === 'town' || m === 'dialogue')) townUpdate(dt);
  updateQuest(m === 'map' || (TOWN.active && (m === 'town' || m === 'dialogue')));
}
QY.journey = {
  get active() { return J.active; }, J, MAP, TOWN, FADE, SITES, ORDER, update, onExamEnd, onCh2End, onDefeat, newGame, continueGame, save, readSave, enterSite: k => { if (G.S.mode === 'map') { MAP.near = k; mapEnter(); } },
  debug: {
    toMap: s => { J.active = true; J.flags.exam_done = true; mapEnterAt(s || 'plaza'); }, enterTown, mapEnterAt, mapWalk, buildMap, reach() {          // 洪泛检验: 各地点从山门广场是否可达
      buildMap(); const m = MAP.mask, W = m.w, seen = new Uint8Array(W * m.h), st = [((SITES.plaza.ay * MS) | 0) * W + ((SITES.plaza.ax * MS) | 0)]; seen[st[0]] = 1;
      while (st.length) { const i = st.pop(), x = i % W, y = (i / W) | 0; for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) { const nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= W || ny >= m.h) continue; const j = ny * W + nx; if (!seen[j] && m.d[j] === 0) { seen[j] = 1; st.push(j); } } }
      const r = {}; for (const k of ORDER) r[k] = !!seen[((SITES[k].ay * MS) | 0) * W + ((SITES[k].ax * MS) | 0)]; return r;
    },
  },
};
