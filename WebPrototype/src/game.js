import L2 from './story2_lines.json';
import L1 from './story1_lines.json';
/* 青云试剑 · 原型 v3 —— 腾空斗法
 *
 * 设计原则
 *  1. 玩家与 AI 用同一套系统: 同样的属性公式、法力、法宝耐久、腾空、飞剑/剑气/挪移/防御。
 *     敌人的"特色"只是配置不同(法宝数量、技能偏好、反应速度……), 都是主角也能做到的事。
 *  2. 境界决定一切: 修为每高一层, 法力/遁速/法宝威力数倍增长, 伤害按"攻方威力÷守方威力"结算,
 *     无意外时高境界碾压低境界; 同境界内的小境界(初/中/后/圆满)差距很小, 靠操作决胜, 不靠堆血量磨。
 *  3. 多角色架构(ACTORS): 战斗逻辑只面向"角色列表", 现在只有 1v1, 以后可直接扩展群战。
 *     热路径复用向量、法宝/剑气对象池化、碰撞先做距离粗筛, 为群战留出性能余量。
 *  4. 战斗逻辑只读写角色/法宝数据, 渲染只读这些数据, 以后做联网可抽成服务器权威模拟。
 */
(() => {
'use strict';
const T = THREE, QY = window.QY;
const $ = id => document.getElementById(id);
const V3 = (x = 0, y = 0, z = 0) => new T.Vector3(x, y, z);
const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
const rand = (a, b) => a + Math.random() * (b - a);
const lerp = (a, b, t) => a + (b - a) * t;
const TAU = Math.PI * 2;
const terrainH = (x, z) => QY.terrainH(x, z);   // 场景切换时地形分发器会变, 始终走 QY.terrainH
const UP = V3(0, 1, 0), Z_AXIS = V3(0, 0, 1), ZERO = V3();

/* ================= 渲染基础 ================= */
const renderer = new T.WebGLRenderer({ antialias: true });
renderer.setPixelRatio(Math.min(devicePixelRatio, 1.5));
renderer.outputEncoding = T.sRGBEncoding;
renderer.shadowMap.enabled = true; renderer.shadowMap.type = T.PCFSoftShadowMap;
$('game').appendChild(renderer.domElement);
const scene = new T.Scene();
scene.background = new T.Color(0xc9d6e8);
scene.fog = new T.FogExp2(0xc9d6e8, .0072);
const camera = new T.PerspectiveCamera(58, 1, .05, 900);
scene.add(camera);
if (QY.vfx) QY.vfx.init(scene, camera);      // 战斗特效(飘带/火花/冲击环/剑雨流光): fabao_models.js
function resize() { renderer.setSize(innerWidth, innerHeight); camera.aspect = innerWidth / innerHeight; camera.updateProjectionMatrix(); }
addEventListener('resize', resize); resize();

let world = null, worldRoot = null;
const hemi = new T.HemisphereLight(0xdfeaff, 0x70806a, .95);
const sun = new T.DirectionalLight(0xfff2dc, 1.15); sun.castShadow = true;
sun.shadow.mapSize.set(1024, 1024); sun.shadow.bias = -.0006; sun.shadow.normalBias = .04;
Object.assign(sun.shadow.camera, { left: -28, right: 28, top: 28, bottom: -28, near: 1, far: 120 });
scene.add(hemi, sun, sun.target);
const STY = QY.style; if (QY.sky) QY.sky.attach(scene); if (STY) STY.init({ scene, camera, renderer, hemi, sun });   // 画风模块(src/style.js): ?style=0 关闭
const sunOff = new T.Vector3(-20, 42, -14);
const pLight = new T.PointLight(0x8fe0ff, .25, 8); scene.add(pLight);
const npcRoot = new T.Group(); scene.add(npcRoot);      // 广场观众 + 沈长老: 仅 plaza 显示
const npcCol = [];                                       // 他们的碰撞柱(buildWorld 会清空 colliders, 每次切到 plaza 重新加入)
const SCENE_DEF = {
  plaza: { spawn: [0, 6], fog: { color: 0xc9d6e8, density: .0072 }, bg: 0xc9d6e8, sun: { color: 0xfff2dc, intensity: 1.15, pos: [-20, 42, -14] }, hemi: { sky: 0xdfeaff, ground: 0x70806a, intensity: .95 } },
  cloud: { spawn: [0, 6], fog: { color: 0xdfe6f2, density: .010 }, bg: 0xdfe6f2, sun: { color: 0xfff0dc, intensity: 1.0, pos: [-20, 42, -14] }, hemi: { sky: 0xe4eeff, ground: 0x9aa8ba, intensity: 1.0 } },
};
const sceneInfo = { kind: 'plaza', spawn: [0, 6], airOnly: false };
function disposeTree(o) { o.traverse(c => { if (c.geometry) c.geometry.dispose(); const m = c.material; if (m) (Array.isArray(m) ? m : [m]).forEach(x => x.dispose()); }); }
/* 场景切换: 重建 worldRoot, 按 QY.sceneInfo(缺省用内置默认)设置雾/背景/灯光/出生点。API 未到位(旧 buildWorld)时同样可运行。 */
function loadScene(kind) {
  if (worldRoot) { scene.remove(worldRoot); disposeTree(worldRoot); }
  QY.colliders.length = 0; QY.sceneInfo = null;
  worldRoot = new T.Group(); scene.add(worldRoot);
  world = QY.buildWorld(worldRoot, kind);
  const D = SCENE_DEF[kind] || SCENE_DEF.plaza, si = QY.sceneInfo || {};
  const fog = Object.assign({}, D.fog, si.fog), sn = Object.assign({}, D.sun, si.sun), hm = Object.assign({}, D.hemi, si.hemi);
  scene.fog = new T.FogExp2(fog.color, fog.density); scene.background = new T.Color(si.bg != null ? si.bg : (D.bg != null ? D.bg : fog.color));
  sun.color.set(sn.color); sun.intensity = sn.intensity; sunOff.set(sn.pos[0], sn.pos[1], sn.pos[2]).normalize().multiplyScalar(48);
  hemi.color.set(hm.sky); hemi.groundColor.set(hm.ground); hemi.intensity = hm.intensity;
  sceneInfo.kind = kind; sceneInfo.spawn = (si.spawn || D.spawn).slice(); sceneInfo.airOnly = !!si.airOnly;
  npcRoot.visible = kind === 'plaza'; if (kind === 'plaza') for (const c of npcCol) QY.colliders.push(c);
  S.scene = kind; if (typeof clearMists === 'function') clearMists();
  if (STY) STY.apply(worldRoot, { kind: 'world' });
}

/* ================= 粒子 / 飘字 / 音效 ================= */
const glowTex = QY.glowTexture('rgba(255,255,255,1)', 'rgba(255,255,255,0)');
const pool = [];
for (let i = 0; i < 700; i++) {
  const s = new T.Sprite(new T.SpriteMaterial({ map: glowTex, blending: T.AdditiveBlending, depthWrite: false, transparent: true, fog: false }));
  s.visible = false; scene.add(s); pool.push({ s, life: 0, max: 1, vel: V3(), size: 1, grow: 0 });
}
let pIdx = 0;
function emit(pos, color, size, life, vel, grow = 0) {
  size *= .65; grow *= .65;      // 特效克制: 只留少量小粒子
  const p = pool[pIdx++ % QUAL.pcap];
  p.s.position.copy(pos); p.s.material.color.set(color); p.size = size; p.grow = grow;
  p.life = p.max = life; p.vel.copy(vel || ZERO); p.s.visible = true; p.s.scale.setScalar(size);
}
function burst(pos, color, n, speed, life = .5, size = .5) {
  if (QY.vfx && n >= 6) QY.vfx.impact(pos, color, size);
  n = Math.ceil(n * .4);
  for (let i = 0; i < n; i++) {
    const v = V3(rand(-1, 1), rand(-.5, 1), rand(-1, 1)).normalize().multiplyScalar(rand(speed * .4, speed));
    emit(pos, color, rand(size * .5, size), rand(life * .6, life), v, -size * .5);
  }
}
function updateParticles(dt) {
  for (const p of pool) {
    if (!p.s.visible) continue;
    p.life -= dt; if (p.life <= 0) { p.s.visible = false; continue; }
    p.s.position.addScaledVector(p.vel, dt); p.s.material.opacity = p.life / p.max;
    p.s.scale.setScalar(Math.max(.04, p.size + p.grow * (p.max - p.life)));
  }
}
const fxLayer = $('fx'); const texts = [];
function floatText(pos, str, cls = 'dmg') {
  if (texts.length > 28) return;                 // 群战时限制飘字数量
  const el = document.createElement('div'); el.className = 'ft ' + cls; el.textContent = str; fxLayer.appendChild(el);
  texts.push({ el, pos: pos.clone().add(V3(rand(-.3, .3), 1.0, 0)), t: 0 });
}
const _tv = V3();
function updateTexts(dt) {
  for (let i = texts.length - 1; i >= 0; i--) {
    const q = texts[i]; q.t += dt; q.pos.y += dt * 1.1;
    const v = _tv.copy(q.pos).project(camera);
    if (v.z > 1) q.el.style.opacity = 0; else {
      q.el.style.left = ((v.x * .5 + .5) * innerWidth) + 'px'; q.el.style.top = ((-v.y * .5 + .5) * innerHeight) + 'px';
      q.el.style.opacity = clamp(1.6 - q.t * 1.3, 0, 1);
    }
    if (q.t > 1.2) { q.el.remove(); texts.splice(i, 1); }
  }
}
let ac = null;
function audio() { if (!ac) { try { ac = new (window.AudioContext || window.webkitAudioContext)(); } catch (e) {} } return ac; }
function tone(f, dur, type = 'sine', vol = .12, slide = 0) {
  const a = audio(); if (!a) return;
  const o = a.createOscillator(), g = a.createGain(); o.type = type; o.frequency.setValueAtTime(f, a.currentTime);
  if (slide) o.frequency.exponentialRampToValueAtTime(Math.max(30, f + slide), a.currentTime + dur);
  g.gain.setValueAtTime(vol, a.currentTime); g.gain.exponentialRampToValueAtTime(.001, a.currentTime + dur);
  o.connect(g).connect(a.destination); o.start(); o.stop(a.currentTime + dur);
}
let noiseBuf = null;
function ensureNoiseBuf(a) { if (!noiseBuf) { noiseBuf = a.createBuffer(1, a.sampleRate, a.sampleRate); const d = noiseBuf.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = (Math.random() * 2 - 1) * (1 - i / d.length * .6); } return noiseBuf; }
function noise(dur, vol = .15, freq = 2000) {
  const a = audio(); if (!a) return; ensureNoiseBuf(a);
  const s = a.createBufferSource(); s.buffer = noiseBuf; const f = a.createBiquadFilter(); f.type = 'highpass'; f.frequency.value = freq;
  const g = a.createGain(); g.gain.setValueAtTime(vol, a.currentTime); g.gain.exponentialRampToValueAtTime(.001, a.currentTime + dur);
  s.connect(f).connect(g).connect(a.destination); s.start(); s.stop(a.currentTime + dur);
}
let sfxT = 0;      // 简单限流: 群战时避免音效刷屏
const _sfxLim = {};
const sfxOK = (k, gap) => { if (S.time - (_sfxLim[k] || -9) < gap) return false; _sfxLim[k] = S.time; return true; };
// 金属/玻璃"叮": 一组非谐正弦泛音, 各自快速指数衰减(decay 越小越脆), 可延迟 delay 秒; vol 为首个泛音音量
function ping(freqs, vols, dur, delay = 0, vol = 1) {
  const a = audio(); if (!a) return; const t0 = a.currentTime + delay;
  for (let i = 0; i < freqs.length; i++) {
    const o = a.createOscillator(), g = a.createGain(), d = dur * (1 - i * .18); o.type = 'sine'; o.frequency.setValueAtTime(freqs[i], t0);
    g.gain.setValueAtTime(.0001, t0); g.gain.linearRampToValueAtTime(vols[i] * vol, t0 + .002); g.gain.exponentialRampToValueAtTime(.0001, t0 + d);
    o.connect(g).connect(a.destination); o.start(t0); o.stop(t0 + d + .02);
  }
}
// 带通噪声扫频(共享噪声缓冲): f0→f1 Hz, 用于"咻"的风声
function sweepNoise(f0, f1, dur, vol, q = 6, delay = 0, att = .012) {
  const a = audio(); if (!a) return; ensureNoiseBuf(a); const t0 = a.currentTime + delay;
  const s = a.createBufferSource(); s.buffer = noiseBuf; s.loop = true; const f = a.createBiquadFilter(); f.type = 'bandpass'; f.Q.value = q;
  f.frequency.setValueAtTime(f0, t0); f.frequency.exponentialRampToValueAtTime(Math.max(60, f1), t0 + dur);
  const g = a.createGain(); g.gain.setValueAtTime(.0001, t0); g.gain.linearRampToValueAtTime(vol, t0 + att); g.gain.exponentialRampToValueAtTime(.0001, t0 + dur);
  s.connect(f).connect(g).connect(a.destination); s.start(t0); s.stop(t0 + dur + .02);
}
const sfx = {
  ting() { if (!sfxOK('ting', .05)) return; ping([3800, 5700], [.08, .04], .12); },      // 真气挡下一击: 轻脆一声
  shatter() { noise(.06, .16, 7500); ping([2600, 4100, 6200, 8000], [.1, .08, .06, .04], .3); ping([3300, 5100], [.07, .05], .35, .05); },      // 真气破: 玻璃碎裂
  // 挡下飞剑(随身剑): 清脆金属叮 —— 2.3k/3.9k/5.6kHz 非谐泛音, 衰减约 190ms, 外加极短高频噪声瞬态
  clash() { if (S.time - sfxT < .04) return; sfxT = S.time; noise(.025, .12, 6500); ping([2300, 3900, 5600], [.11, .07, .05], .19); },
  // 精防: 更亮的双连叮(3.1k/5.2k/7.4k, 间隔 70ms) + 柔和高频颤音(6.2k/6.27k 拍频, 约 0.55s)
  parry() { noise(.03, .16, 7000); ping([3100, 5200, 7400], [.12, .08, .05], .22); ping([3500, 5900, 8300], [.1, .07, .04], .26, .07); ping([6200, 6270], [.025, .025], .55, .02); tone(1500, .35, 'sine', .08, 700); },
  // 玉盾稳挡: 清亮玻璃"叮" —— 较纯的 1760Hz 正弦 + 泛音 3520/5274, 衰减较长(~0.5s)
  jade() { if (!sfxOK('jade', .04)) return; ping([1760, 3520, 5274], [.12, .045, .02], .5); },
  // 黑煞真气: 低沉闷响 —— 90→45Hz 正弦下滑 + 低通噪声
  qi() { if (!sfxOK('qi', .06)) return; tone(95, .28, 'sine', .28, -50); noise(.14, .1, 150); },
  hit() { tone(260, .09, 'square', .05, -140); },
  hurt() { tone(120, .3, 'sawtooth', .15, -70); noise(.15, .18, 400); },
  swish() { noise(.14, .12, 1800); tone(900, .1, 'sine', .04, 700); },
  // 飞剑出袖"咻": 窄带通噪声 3.5k→0.9kHz 扫频 160ms(攻击 ~10ms) + 同向正弦滑音
  xiu() { if (!sfxOK('xiu', .05)) return; sweepNoise(3500, 900, .16, .22, 9); tone(3500, .15, 'sine', .035, -2600); },
  // 近距离飞剑掠过(轻度多普勒: 频率由高到低), 限流 .3s
  pass() { if (!sfxOK('pass', .3)) return; sweepNoise(2400, 700, .26, .11, 5, 0, .05); },
  slash() { if (!sfxOK('slash', .08)) return; sweepNoise(1400, 3200, .12, .2, 3.5); tone(500, .1, 'triangle', .04, 900); },
  blink() { noise(.18, .12, 1000); tone(500, .15, 'sine', .06, 900); },
  wave() { tone(300, .5, 'sawtooth', .1, 1000); noise(.25, .15, 1500); },
  cue() { tone(1320, .12, 'sine', .09); tone(1980, .12, 'sine', .06); },
  stun() { tone(700, .5, 'sine', .14, -400); tone(350, .5, 'triangle', .1, -200); },
};

/* ================= 数学 / 碰撞 ================= */
const _d1 = V3(), _d2 = V3(), _r = V3();
function segSegDist2(p1, q1, p2, q2) {
  _d1.subVectors(q1, p1); _d2.subVectors(q2, p2); _r.subVectors(p1, p2);
  const a = _d1.dot(_d1), e = _d2.dot(_d2), f = _d2.dot(_r); let s, t; const EPS = 1e-8;
  if (a <= EPS && e <= EPS) return _r.lengthSq();
  if (a <= EPS) { s = 0; t = clamp(f / e, 0, 1); } else {
    const c = _d1.dot(_r);
    if (e <= EPS) { t = 0; s = clamp(-c / a, 0, 1); } else {
      const b = _d1.dot(_d2), den = a * e - b * b;
      s = den > EPS ? clamp((b * f - c * e) / den, 0, 1) : 0; t = (b * s + f) / e;
      if (t < 0) { t = 0; s = clamp(-c / a, 0, 1); } else if (t > 1) { t = 1; s = clamp((b - c) / a, 0, 1); }
    }
  }
  const dx = _r.x + _d1.x * s - _d2.x * t, dy = _r.y + _d1.y * s - _d2.y * t, dz = _r.z + _d1.z * s - _d2.z * t;
  return dx * dx + dy * dy + dz * dz;
}
function pushOut(pos, rad) {
  for (const c of QY.colliders) {
    if (pos.y > c.y1 || pos.y + 1.7 < c.y0) continue;
    const dx = pos.x - c.x, dz = pos.z - c.z, m = c.r + rad;
    if (dx * dx + dz * dz < m * m) { const d = Math.hypot(dx, dz); if (d > 1e-4) { pos.x = c.x + dx / d * m; pos.z = c.z + dz / d * m; } }
  }
}
const _p = V3();
function hitsCollider(w) {
  for (let k = 0; k < 3; k++) {
    _p.lerpVectors(w.a, w.b, k * .5);
    for (const c of QY.colliders) {
      if (_p.y < c.y0 - .2 || _p.y > c.y1) continue;
      const dx = _p.x - c.x, dz = _p.z - c.z, m = c.r + w.r;
      if (dx * dx + dz * dz < m * m) return true;
    }
  }
  return false;
}
const lookYaw = (dx, dz) => Math.atan2(dx, dz);
function angLerp(a, b, k) { let d = b - a; while (d > Math.PI) d -= TAU; while (d < -Math.PI) d += TAU; return a + d * k; }
const d2xz = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);

/* ================= 境界与属性(玩家与 AI 共用) =================
 * pow : 小境界带来的极小威力差(1.00~1.12), 大境界不再有威力倍率;
 * spd : 遁速倍率(飞剑速度取其 0.6 次方);  ling: 法力上限;  hp: 气血 —— 高境界靠"血条厚"体现差距。 */
const REALMS = [      // pow 恒为 1: 不做"威力倍率", 境界差距体现在气血厚度、法力与遁速上
  { n: '凡人', pow: 1, spd: .7, ling: 12, hp: 30, qi: 6, fly: false },     // 凡人: 无修为, 法力极少、不能腾空
  { n: '筑基', pow: 1, spd: 1, ling: 100, hp: 60, qi: 30, fly: true },
  { n: '结丹', pow: 1, spd: 1.5, ling: 200, hp: 180, qi: 90, fly: true },
  { n: '元婴', pow: 1, spd: 2.2, ling: 400, hp: 540, qi: 270, fly: true },
  { n: '阳神', pow: 1, spd: 3.2, ling: 800, hp: 1620, qi: 810, fly: true },
];
const R_JIDI = 1;     // 筑基的下标(主线起点)
const STAGES = [{ n: '初期', k: 1 }, { n: '中期', k: 1.04 }, { n: '后期', k: 1.08 }, { n: '圆满', k: 1.12 }];   // 小境界: 差距很小
/* 功法栏(被动): 青云门主修剑法、辅修体术。青云心法 → 飞剑威力 + 气血; 随剧情/修炼提升层数。 */
const GONGFA = {
  qingyun: { name: '青云心法', kind: '主修·剑法', sword: lv => .10 + .05 * (lv - 1), hp: lv => .10 + .06 * (lv - 1), desc: '飞剑威力、气血', perf: '精防·弹刀灌注：精准防御时反震来剑并灌注剑气，反震威力随层数略增' },
  duanti: { name: '青云锻体诀', kind: '辅修·体术', sword: lv => 0, hp: lv => .12 + .08 * (lv - 1), desc: '气血（体术）' },
  guanwei: { name: '观微诀', kind: '神识', sword: lv => 0, hp: lv => 0, aim: lv => Math.min(.32, .24 + .02 * (lv - 1)), desc: '神识（G）、辅助瞄准' },
  juyun: { name: '聚云诀', kind: '术法', sword: lv => 0, hp: lv => 0, mist: lv => .15 * (lv - 1), mdur: lv => lv - 1, desc: '聚云（X）、半径、持续' },
  jiuyou: { name: '九幽雾诀', kind: '邪功', sword: lv => 0, hp: lv => .08 * lv, mist: lv => .25 * lv, desc: '聚云半径、气血' },
  xuesha: { name: '血煞诀', kind: '邪功', sword: lv => .15 * lv, hp: lv => 0, desc: '飞剑威力' },
  // 雾都(邪道宗门)心法: 被动。聚云(算作习得聚云诀)+半径、腾云更快(遁速)、控水妙用(自己的云里: 每秒回 1% 气血, 云内敌人移速 -15%)
  wudu: { name: '雾都心法', kind: '邪功·雾都', sword: lv => 0, hp: lv => .08 * lv, mist: lv => .25 * lv, spd: lv => .2 + .1 * (lv - 1), water: lv => .15 * lv, note: '控水：控水珠束缚更久、威力更高；自己的云内每秒回复 1% 气血，云内敌人移速 -15%', perf: '精防·召回迟滞：精准防御时，来剑被击落，其主人所有法宝召回大幅迟滞（约 4 秒、慢 3 倍）', desc: '聚云、腾云更快、控水妙用' },
};
const gongfaLv = (A, id) => { const g = A.gongfa && A.gongfa.find(x => x.id === id); return g ? g.lv : 0; };
const airOnly = () => !!sceneInfo.airOnly;      // 云海全程空战(世界侧 QY.sceneInfo.airOnly)
const canMistCast = A => gongfaLv(A, 'juyun') > 0 || gongfaLv(A, 'wudu') > 0 || (!A.isP && gongfaLv(A, 'jiuyou') > 0);
function gongfaMods(A) {
  let sw = 0, hp = 0, mist = 0, mdur = 0, spd = 0, water = 0;
  if (A.gongfa) for (const g of A.gongfa) { const d = GONGFA[g.id]; if (d && g.lv > 0) { sw += d.sword(g.lv); hp += d.hp(g.lv); if (d.mist) mist += d.mist(g.lv); if (d.mdur) mdur += d.mdur(g.lv); if (d.spd) spd += d.spd(g.lv); if (d.water) water += d.water(g.lv); } }
  return { sw, hp, mist, mdur, spd, water };
}
function calcStats(A) {
  const r = REALMS[A.realm], s = STAGES[A.stage].k, gm = gongfaMods(A);
  A.st = { pow: r.pow * s, spd: r.spd * (1 + (s - 1) * .6) * (1 + gm.spd), wspd: Math.pow(r.spd * s, .6), swordK: 1 + gm.sw, waterK: 1 + gm.water, mistK: 1 + gm.mist, mistDur: gm.mdur, canFly: r.fly };
  A.maxHp = Math.round(r.hp * (1 + gm.hp)); A.maxLing = r.ling * s;
  { const om = A.maxQi; A.maxQi = Math.round(r.qi * s * 10) / 10; A.qi = om > 0 ? Math.min(A.maxQi, A.qi / om * A.maxQi) : A.maxQi; }      // 护体真气上限随境界/小境界; 改境界时保持比例, 初次为满
}
const realmLabel = A => A.realm === 0 ? '凡人' : REALMS[A.realm].n + STAGES[A.stage].n;
/* 法宝位与技能数据 —— 玩家与敌人使用同一张表、同样的法宝位: 主角能拿到的, 敌人才能拿; 敌人"特色"只是这张表里的不同搭配。 */
const SLOTS = { sword: 3, defense: 2, func: 1, spell: 4, gongfa: 4 };      // sword: 攻击法宝位(飞剑/控水珠合计≤3); spell: 神通位(剑气 / 聚云 / 破雾 / 破雾掌)
const FABAO = {
  sword: { name: '飞剑', cost: 4, dmg: 12, speed: 40, cd: .16 },
  // 防御法宝三类不等价: 随身剑(perfect:true)可精防(窗口 win 秒内反震来剑), 且挡下来剑会磨损攻方法宝(hurtAtk:true);
  // 玉盾/黑煞真气是纯护盾: 只能稳挡(耗法力+自身磨损), 没有精防窗口, 也不损攻方法宝。pre: AI 举盾提前量(秒)
  guard: { name: '随身剑', win: .3, blockK: .8, wearP: 1.1, wearN: 5.5, hold: .6, slow: .8, perfect: true, hurtAtk: true, tag: '精防(附加效果由功法决定: 青云心法=弹刀灌注, 雾都心法=召回迟滞, 无功法=击落+僵直), 挡剑损敌法宝' },     // 防御成功被攻击消耗 = 来袭威力 × blockK
  jade: { name: '玉盾', win: 0, blockK: .5, wearP: 0, wearN: 3.6, hold: .6, slow: .7, perfect: false, hurtAtk: false, pre: .25, tag: '稳挡, 无精防' },
  qi: { name: '黑煞真气', win: 0, blockK: .6, wearP: 0, wearN: 4.3, hold: .9, slow: .85, r: 1.7, perfect: false, hurtAtk: false, pre: .22, tag: '全向稳挡, 无精防' },     // 邪修特色: 全向球形护体(不需朝向), 无精防、持续耗法力更高
  blink: { name: '乾坤梭', cost: 12, cd: 1.6, dist: 9, inv: .4 },
  wave: { name: '剑气', cost: 30, cd: 2.2, dmg: 30, speed: 34 },
  // —— 雾都(邪道宗门)法宝与神通 ——
  orb: { name: '控水珠', cost: 6, dmg: 4, speed: 34, cd: .45, hl: .25, r: .3, home: 1.3, bind: 3.5, slow: .5 },     // 独门攻击法宝(占飞剑位): 直接伤害极低, 命中则束缚 bind 秒, 遁速×slow、不能疾遁; 可被防御法宝挡下
  pofog: { name: '破雾', cost: 14, cd: 1.4, dmg: 16, speed: 66, hl: 1, r: .15, home: .6 },     // 神通: 手中射出的快速云雾束(更细更直), 走飞剑池的状态机, 防御/格挡/反震与飞剑相同
  palm: { name: '破雾掌', cost: 34, cd: 5, dmg: 34, speed: 24, hl: 1.7, r: .6, disperse: 3 },     // 神通: 巨掌拍出(大型"剑气"类), 飞过/落点处驱散云团: 云团寿命削到 <=.9 秒; disperse: 落点额外驱散半径
  cloudride: { name: '腾云', cost: 5, drain: 0, regather: .8 },     // 腾云: 聚云一次耗 5 法力, 之后不耗; 云被打散(破雾掌)需重新聚(regather=AI 重聚延迟)
  ctrl: { name: '御剑', hold: .3, start: 6, cost: 8, dur: 5, speed: 15, wheelMin: .3, wheelMax: 1.7, wheelStep: 1.12, turn: 3.5, fast: 1.4, slow: .6, boost: 1.7, boostCost: 8, camBack: 1.25, camUp: .42, fov: 74, aiGap: 12, aiSkill: .6 },     // 精细控制法宝: 按住左键 hold 秒进入; 起手 start 法力, 每秒 cost; 最长 dur 秒; speed 基础飞速(×境界速度); turn 最大转向(弧度/秒)
  mist: { name: '聚云', cost: 25, cd: 10, dur: 13, r: 16 },     // 云团遮蔽视线; 施放者境界高于观察者时还扰乱其神识
};
const atkList = A => A.loadout.swords > 0 ? A.swords : A.orbs;      // 玩家与 AI 同一个入口: 当前攻击法宝池(飞剑 / 控水珠)
const swordF = A => A.loadout.swords > 0 ? FABAO.sword : FABAO.orb;
const MISC = {      // 开发面板(F2)可实时调整
  REFLECT_DMG: 22, BASE_RUN: 6.2, SWORD_SC: .5,
  // —— 法宝耐久(旧值: PARRY 45 / BLOCK 20 / BODY 4 / CLASH_PARRY 45 / CLASH_KO 25 / CLASH_Y 8, 约放慢 2.8 倍) ——
  DUR_PARRY: 11, DUR_BLOCK: 5, DUR_BODY: 1.2, DUR_CLASH_PARRY: 11, DUR_CLASH_KO: 6, DUR_CLASH_Y: 2, DOWN_T: 3,      // DOWN_T: 来剑被挡落后落地多久才飞回(旧 4.6)
  REGEN: .015, REGEN_DELAY: 3, REPAIR_T: 12, REPAIR_Q: .4,      // 未破损: 3 秒没被打则每秒回 1.5% 耐久; 损毁: 12 秒后以 40% 耐久修复(玩家/AI 相同)
  // —— 随身剑近身斩(右键) ——
  MELEE_RANGE: 4.5, MELEE_REACH: 3.6, MELEE_CONE: 110, MELEE_DMG: 1.2, MELEE_COST: 3, MELEE_CD: .55, MELEE_LUNGE: 9, MELEE_T: .26, MELEE_WEAR: 9, MELEE_CUT: 14, MELEE_AI_P: .6,
  // —— 精防附加效果(功法决定) ——
  QI_RATIO: 2, QI_RATE: 6, QI_REGEN: .02, QI_DELAY: 6, QI_MOVE: .8,      // 护体真气: 法力→真气 2:1、每秒转 6 点; 脱战(QI_DELAY 秒没受击)后每秒回 2% 上限; 转化时移速 ×.8
  RIDER_SLOW_K: 3, RIDER_SLOW_T: 4, RIDER_REFLECT_LV: .06, RIDER_STAGGER: .8, AI_PERF_ERR: .9,      // 召回迟滞: 倍数/秒数; 青云心法每层反震威力 +6%; 无功法: 攻方 .8 秒不能再发剑; AI 精防定时误差幅度(×(1-技能))
};
const GUARD_CD = .3;      // 放下防御法宝后的冷却: 玩家与 AI 统一
const DEFKEY = { sword: 'shield', jade: 'jade', qi: 'qi' }, LOADKEY = { sword: 'guard', jade: 'jade', qi: 'qi' }, FABKEY = { sword: 'guard', jade: 'jade', qi: 'qi' };
const durQ = o => clamp(o.dur / o.maxDur, 0, 1), dmgK = q => .4 + .6 * q, spdK = q => .6 + .4 * q, costK = q => 2 - q;   // 耐久越低: 伤害↓ 速度↓ 耗法力↑

/* ================= 全局状态 ================= */
const S = {
  mode: 'title', step: 0, time: 0, freeze: 0, shake: 0, slow: 1, slowT: 0, enemy: null, ready: 0, endT: 0,
  hintT: 0, barkT: 0, assist: true, showHit: false, sandbox: false, fightT: 0, fightKind: null, enemyRealm: R_JIDI,
  scene: 'none', group: false, hasFoes: false, eAlive: 0, barkLast: -99, script: null, storyList: null, senseOff: false,
};
const cam = { mt: 0, yaw: 0, pitch: -.14, dist: 6.4, fp: false, locked: false, snap: false, sens: (() => { try { const v = parseFloat(localStorage.getItem('qy_sens')); if (v > 0.0005 && v < 0.05) return v; } catch (e) {} return .0045; })() };
const keys = {};
const ACTORS = [];          // 所有战斗角色(玩家在 0 号)。以后群战只需往这里加角色
const WEAPONS = [];         // 所有飞剑/剑气(对象池, 不在战斗中创建/销毁)
const MISTS = []; let MIST_N = 0;   // 云团对象池(≤6)

/* ================= 材质 / 法宝网格 ================= */
const flyFront = new T.ConeGeometry(.11, 1.0, 6).rotateX(Math.PI / 2).translate(0, 0, .25).scale(1, .6, 1);
const flyRear = new T.ConeGeometry(.11, .5, 6).rotateX(-Math.PI / 2).translate(0, 0, -.5).scale(1, .6, 1);
const matDark = new T.MeshStandardMaterial({ color: 0x2f3644, roughness: .7 });
const wireGeoSword = new T.CapsuleGeometry(.4, 1.6 - .8, 4, 8).rotateX(Math.PI / 2);
const wireGeoWave = new T.CapsuleGeometry(.35, 2.7 - .7, 4, 8).rotateZ(Math.PI / 2);
const wireMat = () => new T.MeshBasicMaterial({ color: 0x20ff80, wireframe: true, transparent: true, opacity: .8, depthTest: false });
// 另一子智能体提供的法宝模型(QY.fabao.*)缺失时保持手写模型; 找出外来模型里第一个带 emissive 的材质, 供 setWeaponColor 使用
function fabaoModel(fn, ...args) { try { if (QY.fabao && QY.fabao[fn]) { const m = QY.fabao[fn](...args); if (m && m.isObject3D) return m; } } catch (e) { console.warn('QY.fabao.' + fn, e); } return null; }
function firstMat(o) { let r = null; o.traverse(c => { if (!r && c.isMesh && c.material && c.material.emissive) r = c.material; }); return r; }
function makeSwordMesh(color, evil) {
  const ext = fabaoModel(evil ? 'evilSword' : 'flySword', color) || (evil ? fabaoModel('flySword', color) : null);
  const mat = (ext && firstMat(ext)) || new T.MeshStandardMaterial({ color, emissive: color, emissiveIntensity: .7, roughness: .3, metalness: .5 });
  const g = new T.Group(), body = new T.Group();           // 飞剑: 流线梭形, 无剑格; body 装剑身, 云雾束的网格按需挂在 g 下(setWeaponStyle)
  if (ext) body.add(ext); else body.add(new T.Mesh(flyFront, mat), new T.Mesh(flyRear, mat));
  g.add(body);
  const wire = new T.Mesh(wireGeoSword, wireMat()); wire.visible = false; g.add(wire);
  g.userData = { mat, swordMat: mat, wire, body }; g.scale.setScalar(MISC.SWORD_SC); g.visible = false; scene.add(g); return g;
}
// 云雾束的网格: 优先用 QY.fabao.mistBeam, 缺失时用手写的白色半透明细长条(无加色)
const beamSphere = new T.SphereGeometry(1, 10, 7);
function makeBeamMesh() {
  const ext = fabaoModel('mistBeam');
  if (ext) return { g: ext, mat: (ext.userData && ext.userData.mat) || firstMat(ext) };
  const core = new T.MeshStandardMaterial({ color: 0xeef6ff, emissive: 0xcfe4ff, emissiveIntensity: .5, roughness: 1, transparent: true, opacity: .85, depthWrite: false });
  const shell = new T.MeshBasicMaterial({ color: 0xf4f9ff, transparent: true, opacity: .26, depthWrite: false });
  const g = new T.Group();
  const mk = (m, sx, sy, sz, z) => { const o = new T.Mesh(beamSphere, m); o.scale.set(sx, sy, sz); o.position.z = z; g.add(o); };
  mk(core, .1, .1, 2.2, 0); mk(shell, .3, .07, 2.1, -.1); mk(shell, .18, .18, .5, -1.9);
  return { g, mat: core };
}
const orbGeo = new T.SphereGeometry(.6, 14, 10), orbRingGeo = new T.TorusGeometry(.95, .05, 6, 22);
function makeOrbMesh() {      // 控水珠: 半透明水蓝珠 + 一圈水环(非加色)
  const ext = fabaoModel('waterOrb'); if (ext) return { g: ext, mat: ext.userData.mat };
  const mat = new T.MeshStandardMaterial({ color: 0x7fd0ff, emissive: 0x2a7acc, emissiveIntensity: .6, roughness: .2, transparent: true, opacity: .78, depthWrite: false });
  const ring = new T.MeshBasicMaterial({ color: 0xbfeaff, transparent: true, opacity: .5, depthWrite: false });
  const g = new T.Group(); g.add(new T.Mesh(orbGeo, mat)); const r = new T.Mesh(orbRingGeo, ring); r.rotation.x = 1.1; g.add(r);
  return { g, mat };
}
const palmBox = new T.BoxGeometry(2.2, 2.4, .25), palmFinger = new T.CapsuleGeometry(.25, 1.2, 3, 6);
function makePalmMesh() {      // 破雾掌: 半透明白蓝巨掌(掌心 + 四指 + 拇指), 掌面朝飞行方向
  let mat = new T.MeshStandardMaterial({ color: 0xcfe8ff, emissive: 0x8cc4ff, emissiveIntensity: .45, transparent: true, opacity: .5, roughness: 1, depthWrite: false, side: T.DoubleSide });
  const g = new T.Group(), hand = new T.Group(), pext = fabaoModel('palmHand');
  if (pext) { hand.add(pext); mat = pext.userData.mat; } else {
  hand.add(new T.Mesh(palmBox, mat));
  [1.05, 1.35, 1.25, .95].forEach((len, i) => { const f = new T.Mesh(palmFinger, mat); f.scale.y = len / 1.2; f.position.set(-.82 + i * .55, 1.2 + len / 2 + .1, 0); hand.add(f); });
  const th = new T.Mesh(palmFinger, mat); th.scale.y = .8; th.position.set(1.45, .2, 0); th.rotation.z = -.9; hand.add(th); }
  hand.scale.setScalar(1.5); hand.position.y = .3; g.add(hand);
  const wire = new T.Mesh(wireGeoWave, wireMat()); wire.scale.set(FABAO.palm.hl / 1.35, 1, 1); wire.visible = false; g.add(wire);
  g.userData = { mat, wire }; g.visible = false; scene.add(g); return g;
}
// 同一件攻击法宝位的外观: 飞剑(默认) / 破雾(云雾束) / 控水珠; 换网格、材质、碰撞尺寸与基础色。网格首次用到时才创建
function setWeaponStyle(w, style) {
  if (w.kind !== 'sword' || (w.style || '') === (style || '')) return;
  const u = w.mesh.userData; w.style = style || null; w.beam = style === 'beam'; w.orb = style === 'orb';
  if (style && !u[style]) { u[style] = style === 'beam' ? makeBeamMesh() : makeOrbMesh(); w.mesh.add(u[style].g); }
  u.body.visible = !style; if (u.beam) u.beam.g.visible = style === 'beam'; if (u.orb) u.orb.g.visible = style === 'orb';
  w.mat = style ? u[style].mat : u.swordMat; u.mat = w.mat;
  const F = style === 'beam' ? FABAO.pofog : style === 'orb' ? FABAO.orb : null; w.hl = F ? F.hl : .4; w.r = F ? F.r : .2;
  w.color = style === 'beam' ? 0xeef6ff : style === 'orb' ? 0x7fd0ff : w.color0; setWeaponColor(w, w.color, .7);
}
function makeWaveMesh() {
  const g = new T.Group();
  const mat = new T.MeshBasicMaterial({ color: 0xbff4ff, transparent: true, opacity: .9, blending: T.AdditiveBlending, depthWrite: false });
  g.add(new T.Mesh(new T.TorusGeometry(1.35, .09, 6, 28, Math.PI).rotateX(Math.PI / 2), mat));
  const arc2 = new T.Mesh(new T.TorusGeometry(1.15, .05, 6, 28, Math.PI).rotateX(Math.PI / 2), mat); arc2.position.z = -.12; g.add(arc2);
  const wire = new T.Mesh(wireGeoWave, wireMat()); wire.visible = false; g.add(wire);
  g.userData = { mat, wire }; g.visible = false; scene.add(g); return g;
}
// 随身剑(防御法宝): 有剑格、剑柄, 横于身前格挡
function makeGuardSword(color) {
  const ext = fabaoModel('guardSword', color);
  if (ext) { const g = new T.Group(); g.add(ext); g.userData = { mat: firstMat(ext) || new T.MeshStandardMaterial() }; return g; }
  const mat = new T.MeshStandardMaterial({ color: 0xe8f2ff, emissive: color, emissiveIntensity: .5, roughness: .25, metalness: .7 });
  const gold = new T.MeshStandardMaterial({ color: 0xd8b060, roughness: .4, metalness: .6 });
  const g = new T.Group();
  const blade = new T.Mesh(new T.ConeGeometry(.1, 1.4, 4).rotateX(Math.PI / 2).scale(1, .3, 1), mat); blade.position.z = .3; g.add(blade);
  const gd = new T.Mesh(new T.BoxGeometry(.52, .08, .09), gold); gd.position.z = -.42; g.add(gd);
  const hd = new T.Mesh(new T.CylinderGeometry(.035, .035, .34, 6).rotateX(Math.PI / 2), matDark); hd.position.z = -.62; g.add(hd);
  const pm = new T.Mesh(new T.SphereGeometry(.06, 8, 6), gold); pm.position.z = -.82; g.add(pm);
  const tas = new T.Mesh(new T.ConeGeometry(.04, .4, 5), new T.MeshStandardMaterial({ color: 0xb83a30 })); tas.rotation.x = Math.PI; tas.position.set(0, -.2, -.82); g.add(tas);
  g.userData = { mat }; return g;
}
// 腾空: 脚下踩一团气
function makeCloud(color, emissive) {
  const mat = new T.MeshStandardMaterial({ color, emissive: emissive || color, emissiveIntensity: .25, roughness: 1, transparent: true, opacity: .88 });
  const g = new T.Group(); g.userData = { puffs: [] };
  const defs = [[0, 0, 0, .62], [.5, -.05, .15, .42], [-.5, -.05, .1, .45], [.1, -.05, -.5, .4], [-.15, -.05, .55, .38], [.38, -.12, -.35, .3], [-.4, -.1, -.38, .3]];
  defs.forEach(([x, y, z, r], i) => { const m = new T.Mesh(new T.SphereGeometry(r, 10, 8), mat); m.scale.y = .5; m.position.set(x, y, z); m.userData = { b: m.position.clone(), ph: i * 1.7 }; g.add(m); g.userData.puffs.push(m); });
  g.visible = false; scene.add(g); return g;
}
function animCloud(c, t, spd) {
  const ps = c.userData.puffs;
  for (let i = 0; i < ps.length; i++) { const m = ps[i], u = m.userData; m.position.set(u.b.x + Math.sin(t * 1.3 + u.ph) * .06, u.b.y + Math.sin(t * 2 + u.ph) * .03, u.b.z + Math.cos(t * 1.1 + u.ph) * .06); m.scale.set(1 + Math.sin(t * 1.7 + u.ph) * .06, .5, 1 + Math.cos(t * 1.5 + u.ph) * .06); }
  ps[0].scale.z = 1 + Math.min(.5, spd * .04);
}

/* ================= 角色 / 法宝 / 防御法宝 的创建 ================= */
let actorId = 0;
(() => {      // HUD: 神通栏增加"破雾 / 破雾掌"格(仅装备时显示)
  const w = document.getElementById('skW'); if (!w || document.getElementById('skP')) return;
  const mk = (id, nm, key) => { const el = document.createElement('div'); el.className = 'sk'; el.id = id; el.style.display = 'none'; el.innerHTML = `<b>${nm}</b><span>${key}·神通</span><em></em>`; w.parentNode.insertBefore(el, w.nextSibling); };
  mk('skH', '破雾掌', '2'); mk('skP', '破雾', '1');
})();
(() => {      // HUD 文案: 随身剑 = 近身斩/格挡(精防); 玉盾 = 稳挡无精防; 以及帮助行(index.html 静态文案在此改写, 数值取自 FABAO/MISC)
  const set = (id, t) => { const sp = document.querySelector('#' + id + ' span'); if (sp) sp.textContent = t; };
  set('skD', '右键·近身斩/格挡'); set('skJ', 'Q·稳挡 无精防');
  document.querySelectorAll('p').forEach(p => { if (p.innerHTML.indexOf('随身剑</kbd>') < 0 && p.innerHTML.indexOf('随身剑（防御）') < 0) return; p.innerHTML = p.innerHTML.replace('随身剑（防御）', '随身剑（近身斩/格挡·可精防）').replace('玉盾（防御）', '玉盾（稳挡·无精防）'); });
})();
(() => {      // HUD: 技能栏增加"黑煞真气"格(仅装备时显示), 沿用 .sk 样式
  const j = document.getElementById('skJ'); if (!j || document.getElementById('skQ')) return;
  const el = document.createElement('div'); el.className = 'sk'; el.id = 'skQ'; el.style.display = 'none';
  el.innerHTML = '<b>黑煞</b><span>Z·稳挡 无精防</span><em></em><i class="db"></i>'; j.parentNode.insertBefore(el, j.nextSibling);
})();
function makeDefense(color) {
  const shield = (() => {
    const g = new T.Group(), sword = makeGuardSword(color); sword.scale.setScalar(.72); g.add(sword);
    const wire = new T.Mesh(new T.CapsuleGeometry(.5, 2.3 - 1, 4, 10).rotateZ(Math.PI / 2), wireMat()); wire.visible = false; g.add(wire);
    scene.add(g);
    return { g, sword, wire, k: 0, C: V3(), bd: V3(1, 0, 0), a: V3(), b: V3(), r: .5, hl: 1.15, dur: 100, maxDur: 100, broken: false, hitT: -99, repairT: 0, name: '随身剑' };
  })();
  const jade = (() => {          // 玉盾(另一种防御法宝): 盘形盾面更大、耗法力更低, 但精准窗口更窄
    const g = new T.Group();
    const jext = fabaoModel('jadeShield');
    let disc;
    if (jext) { disc = { material: firstMat(jext) || new T.MeshStandardMaterial() }; g.add(jext); }
    else {
      disc = new T.Mesh(new T.CylinderGeometry(1, 1, .08, 32).rotateX(Math.PI / 2), new T.MeshStandardMaterial({ color: 0x8ff0cc, emissive: 0x2a9a7a, emissiveIntensity: .35, transparent: true, opacity: .55, roughness: .25 }));
      g.add(disc); g.add(new T.Mesh(new T.TorusGeometry(1, .04, 8, 40), new T.MeshStandardMaterial({ color: 0xe8d28a, roughness: .4, metalness: .5 })));
    }
    const wire = new T.Mesh(new T.BoxGeometry(2, 2, .28), wireMat()); wire.visible = false; g.add(wire);
    g.visible = false; scene.add(g);
    return { g, disc, wire, k: 0, C: V3(), f: V3(0, 0, 1), rg: V3(1, 0, 0), up2: V3(0, 1, 0), dur: 100, maxDur: 100, broken: false, hitT: -99, repairT: 0, name: '玉盾' };
  })();
  const qi = (() => {            // 黑煞真气(邪修防御法宝): 以胸口为心的球形罡气, 模型按需(装备时)创建
    const g = new T.Group(); g.visible = false; scene.add(g);
    return { g, m: null, k: 0, pulse: 0, r: FABAO.qi.r, dur: 100, maxDur: 100, broken: false, hitT: -99, repairT: 0, name: '黑煞真气' };
  })();
  return { shield, jade, qi };
}
function ensureQi(A) {          // 为装备黑煞真气的角色创建罡气网格(缺 QY.fabao.darkQi 时用暗色半透明球保底)
  const q = A.def.qi; if (q.m || !A.loadout.qi) return;
  let m = fabaoModel('darkQi', q.r);
  if (!m) {
    const mat = new T.MeshStandardMaterial({ color: 0x120a1a, emissive: 0x4a0a18, emissiveIntensity: .5, transparent: true, opacity: .4, side: T.DoubleSide, depthWrite: false });
    m = new T.Mesh(new T.SphereGeometry(q.r, 20, 14), mat);
    m.userData = { update() {}, setFade(k) { mat.opacity = .4 * k; }, setPulse(v) { mat.emissiveIntensity = .5 + v * 3; } };
  }
  const wire = new T.Mesh(new T.SphereGeometry(q.r, 12, 8), wireMat()); wire.visible = false; m.add(wire); m.userData.wire = wire;
  q.m = m; q.g.add(m);
}
function makeActor(o) {   // o.evil: 邪修法宝外观
  const A = Object.assign({
    id: actorId++, isP: false, team: 'e', name: '', realm: 0, stage: 0, st: null, hp: 0, maxHp: 0, ling: 0, maxLing: 0,
    pos: V3(), vel: V3(), kb: V3(), vy: 0, onGround: true, fly: false, yaw: 0, invuln: 0, dead: false, hspeed: 0, dashing: false,
    hbA: V3(), hbB: V3(), hbR: .38, chest: V3(), swords: [], waves: [], orbs: [], beams: [], palms: [], beamCd: 0, palmCd: 0, bind: 0, bindFx: null, rig: null, ride: null, wire: null, def: null,
    guardAim: null, meleeCd: 0, slashT: 0, slashMax: .26, slashHit: true, slashYaw: 0, slashDir: V3(0, 0, 1), slashTgt: null, slashFx: null, nPerfect: 0, nBlock: 0, shieldUp: false, defKind: 'sword', shieldT: 9, shieldCd: 0, grace: 0, waveCd: 0, blinkCd: 0, swordCd: 0, castT: 0, stagger: 0, recallSlow: 0, qiHitT: -99, qiConv: 0, qiFxT: 0, qiFx: null, ctlW: null,
    mv: V3(), wantDash: false, threats: [], nThr: 0, _thrPool: [], target: null, ai: null,
    gongfa: [], manaLock: 0, dry: false, kind: '', tag: '', mistCd: 0, mist: null, dis: false, hid: false, gone: false,              // 功法栏(被动); mist: 所在(最高阶)云团; dis: 神识被扰; hid: 对玩家不可见
    loadout: { swords: SLOTS.sword, guard: true, jade: true, blink: true, wave: true, mist: false },   // 法宝位: 不得超过 SLOTS(主角能拿的才是敌人能拿的)
  }, o);
  { const L = A.loadout, order = ['guard', 'jade', 'qi']; let n = 0; for (const k of order) { if (L[k]) { if (++n > SLOTS.defense) L[k] = false; } } }   // 防御法宝位上限: 至多 SLOTS.defense 件
  { const L = A.loadout; if ((L.orb | 0) + L.swords > SLOTS.sword) L.orb = Math.max(0, SLOTS.sword - L.swords); let n = 0; for (const k of ['wave', 'mist', 'pofog', 'palm']) if (L[k] && ++n > SLOTS.spell) L[k] = false; }   // 攻击法宝位 / 神通位上限
  calcStats(A); A.hp = A.maxHp; A.ling = A.maxLing;
  const col = A.team === 'p' ? 0x9fe8ff : 0xff6a5a;
  for (let i = 0; i < Math.min(SLOTS.sword, A.loadout.swords); i++) A.swords.push(newWeapon(A, 'sword', i, col));
  if (A.loadout.wave) for (let i = 0; i < 2; i++) A.waves.push(newWeapon(A, 'wave', i, 0xbff4ff));
  ensurePools(A);
  A.def = makeDefense(A.team === 'p' ? 0x9fd8ff : 0xffb090);
  A.wire = new T.Mesh(new T.CapsuleGeometry(A.hbR, 1.65 - A.hbR * 2, 4, 10), wireMat()); A.wire.visible = false; scene.add(A.wire);
  ACTORS.push(A); return A;
}
function ensurePools(A) {          // 按 loadout 补齐控水珠 / 破雾 / 破雾掌的武器池(只增不减; 演武场装备时也走这里)
  const L = A.loadout;
  for (let i = A.orbs.length; i < (L.orb | 0); i++) A.orbs.push(newWeapon(A, 'sword', i, 0x7fd0ff, 'orb'));
  for (let i = A.beams.length; i < (L.pofog ? 2 : 0); i++) A.beams.push(newWeapon(A, 'sword', i, 0xeef6ff, 'beam'));
  if (L.palm && !A.palms.length) A.palms.push(newWeapon(A, 'wave', 0, 0xbff4ff, 'palm'));
}
function newWeapon(owner, kind, i, color, style) {
  const mesh = kind === 'wave' ? (style === 'palm' ? makePalmMesh() : makeWaveMesh()) : makeSwordMesh(color, owner.team === 'e' && owner.evil);
  const w = {
    owner, team: owner.team, kind, i, mesh, mat: mesh.userData.mat, wire: mesh.userData.wire, color, pos: V3(), dir: V3(0, 0, 1), vel: V3(), speed: 0,
    state: kind === 'wave' ? 'idle' : 'orbit', age: 0, down: 0, life: 0, hl: kind === 'wave' ? 1.35 : .4, r: kind === 'wave' ? .35 : .2, dmg: 0, atkPow: 1,
    hit: new Set(), reflected: false, a: V3(), b: V3(), target: null, tgtAct: null, tgtPos: V3(), hasTgtPos: false, homeT: 0, steer: 1, warned: false, ctl: null, tint: false, slowR: false,
    maxDur: kind === 'wave' ? Infinity : 100, dur: 100, broken: false, hitT: -99, repairT: 0, passed: false, style: null, beam: false, orb: false, palm: style === 'palm', color0: color,
  };
  if (w.palm) { w.hl = FABAO.palm.hl; w.r = FABAO.palm.r; }
  WEAPONS.push(w); if (kind === 'sword' && style) setWeaponStyle(w, style); return w;
}
const _ax = V3();
function segOf(w) {
  if (w.kind === 'wave') { _ax.crossVectors(UP, w.dir).normalize(); w.a.copy(w.pos).addScaledVector(_ax, -w.hl); w.b.copy(w.pos).addScaledVector(_ax, w.hl); }
  else { w.a.copy(w.pos).addScaledVector(w.dir, -w.hl); w.b.copy(w.pos).addScaledVector(w.dir, w.hl); }
}
function poseWeapon(w) {
  if (w.state === 'idle' || (w.kind === 'sword' && w.state === 'orbit')) { w.mesh.visible = false; return; }   // 袖中/闲置不可见
  w.mesh.visible = true; w.mesh.position.copy(w.pos);
  if (QY.vfx && w.kind === 'sword' && w.state === 'fly' && !w.beam) QY.vfx.trail(w, w.pos, w.color, w.orb ? .18 : .12);
  if (w.kind === 'sword') w.mesh.scale.setScalar(MISC.SWORD_SC * (w.state === 'fly' ? Math.min(1, .35 + w.age * 8) : 1));   // 出袖时由小变大
  if (w.palm) w.mesh.scale.setScalar(Math.min(1, .3 + w.age * 2.5));
  if (w.kind === 'wave') w.mesh.rotation.set(0, lookYaw(w.dir.x, w.dir.z), 0); else w.mesh.quaternion.setFromUnitVectors(Z_AXIS, w.dir);
  w.wire.visible = S.showHit;
}
function setWeaponColor(w, c, glow) { w.mat.color.set(c); w.mat.emissive.set(c); if (glow) w.mat.emissiveIntensity = glow; }

/* 玩家 */
const P = makeActor({ isP: true, team: 'p', kind: 'player', name: '陆沉', realm: R_JIDI, stage: 0, gongfa: [{ id: 'qingyun', lv: 1 }, { id: 'guanwei', lv: 1 }] });
Object.assign(P, { lock: null, ctlUp: V3(0, 1, 0), ctlK: 1, ctlBoost: false, ctlLast: null, shieldHeld: false, jadeHeld: false, qiHeld: false, q: null, jumpBuf: 0, noManaT: -9, orbitC: V3() });
P.pos.set(0, 0, 7);
const playerRig = QY.makeRigAuto('player', { robe: 0xeef2f8, trim: 0x3f98c4, hair: 0x15181f, longHair: true, belt: 0x24425e, inner: 0xcfe6f2, pendant: 0x9ff0e0 });
scene.add(playerRig.root); if (STY) STY.apply(playerRig.root, { kind: 'char' }); P.rig = playerRig; P.ride = makeCloud(0xf6fbff, 0xbfe6ff);
const npcs = [];
loadScene('plaza');
{
  const robes = [0x7d8da0, 0x8a96a6, 0x6f8294], hairs = [0x15181f, 0x2a2018, 0x1a1a22];
  for (let i = 0; i < 9; i++) {
    const a = (i / 9) * TAU + .35, x = Math.cos(a) * 17.8, z = Math.sin(a) * 17.8;
    const r = QY.makeRig({ robe: robes[i % 3], trim: 0xcfc7b0, hair: hairs[i % 3], scale: rand(.96, 1.04) });
    r.root.position.set(x, terrainH(x, z), z); r.root.rotation.y = lookYaw(-x, -z) + rand(-.15, .15);
    npcRoot.add(r.root); npcs.push(r); { const c = { x, z, r: .45, y0: terrainH(x, z), y1: terrainH(x, z) + 1.9 }; npcCol.push(c); QY.colliders.push(c); }
  }
  const eld = QY.makeRig({ robe: 0xe6e2d6, trim: 0xc9a450, hair: 0xe8e8ee, cape: 0xb8c6d8, scale: 1.04 });
  eld.root.position.set(-8, terrainH(-8, -15.5), -15.5); eld.root.rotation.y = lookYaw(8, 15.5); npcRoot.add(eld.root); npcs.push(eld);
  if (STY) STY.apply(npcRoot, { kind: 'char', minR: .2 });
}

/* ================= 耐久 / 威胁 ================= */
// 耐久损耗按"攻方威力 ÷ 被损法宝主人威力"缩放: 低境界几乎伤不了高境界的法宝, 反之一击即毁。
function hitDur(w, amt, byPow) {
  if (!isFinite(w.maxDur) || w.broken) return;
  w.dur = Math.max(0, w.dur - amt * byPow / w.owner.st.pow); w.hitT = S.time;
  if (w.dur <= 0) { w.broken = true; w.repairT = MISC.REPAIR_T; floatText(w.pos, '法宝损毁', 'stun'); sfx.stun(); if (w.state !== 'down') knockDown(w, 9); }
}
const defObj = A => A.def[DEFKEY[A.defKind]], fabOf = A => FABAO[FABKEY[A.defKind]];
function defHit(A, o, amt, byPow) {
  o.dur = Math.max(0, o.dur - amt * byPow / A.st.pow); o.hitT = S.time;
  if (o.dur <= 0 && !o.broken) { o.broken = true; o.repairT = MISC.REPAIR_T; if (A.isP) { floatText(A.chest, o.name + '碎裂', 'hurt'); sfx.hurt(); } if (A.shieldUp && defObj(A) === o) { A.shieldUp = false; A.shieldCd = 1; } }
}
const winOfK = (A, kind) => FABAO[FABKEY[kind]].win * (.6 + .4 * durQ(A.def[DEFKEY[kind]])), winOf = A => fabOf(A).win * (.6 + .4 * durQ(defObj(A)));    // 随身剑才有精防窗口(玉盾/黑煞 win=0); 耐久低则更窄
// 耐久自愈(法宝/防御法宝通用, 玩家与 AI 相同): 损毁者 REPAIR_T 秒后以 REPAIR_Q 耐久恢复; 未损毁者 REGEN_DELAY 秒没被打后每秒回 REGEN×maxDur
function durTick(o, dt) {
  if (!isFinite(o.maxDur)) return;
  if (o.broken) { o.repairT -= dt; if (o.repairT <= 0) { o.broken = false; o.dur = o.maxDur * MISC.REPAIR_Q; o.repairT = 0; } }
  else if (o.dur < o.maxDur && S.time - o.hitT > MISC.REGEN_DELAY) o.dur = Math.min(o.maxDur, o.dur + o.maxDur * MISC.REGEN * dt);
}

// 威胁: 正朝角色 A 飞来的敌方飞剑/剑气 (对象复用, 不产生垃圾)
const _rel = V3(), _cl = V3();
function computeThreats(A) {
  A.nThr = 0; if (A.dead) return;
  for (let i = 0; i < WEAPONS.length; i++) {
    const w = WEAPONS[i];
    if (w.state !== 'fly' || w.team === A.team) continue;
    _rel.subVectors(A.chest, w.pos); const along = _rel.dot(w.dir);
    if (along < .3) { if (A.isP) w.warned = false; continue; }
    _cl.copy(w.pos).addScaledVector(w.dir, along); const miss = _cl.distanceTo(A.chest);
    if (miss > (w.kind === 'wave' ? w.hl + 1.25 : !A.isP && w.homeT > 0 ? 2.4 : 1.5)) continue;     // AI 还会预判刚发射、仍在追踪的飞剑
    const th = A._thrPool[A.nThr] || (A._thrPool[A.nThr] = {});
    th.w = w; th.eta = Math.max(0, (along - .6) / w.speed); th.dist = along; th.pos = w.pos; th.blind = blindTo(A, w); A.threats[A.nThr++] = th;
  }
  A.threats.length = A.nThr; A.threats.sort((x, y) => x.eta - y.eta);
}

/* ================= 云雾(聚云) =================
 * 云团对象池(≤6)。规则:
 *  1) 遮蔽视线: 云内角色, 对云外(或另一团云)且距离>6米的敌方"不可见"(自动锁定/AI 选目标/方位标记/模型显示都跳过);
 *  2) 扰乱神识: 云团施放者境界(tier) > 观察者境界时, 观察者在该云内、或目标/来剑在该云内 → 观察者对其神识失效;
 *  3) 飞行法宝穿过云团(非自己所在的云)丢失追踪; 4) 友军同样受益(队友彼此永远可见)。 */
const mistGeo = new T.SphereGeometry(1, 14, 10);
function makeMistObj() {
  const g = new T.Group(); g.visible = false;
  const mat = new T.MeshBasicMaterial({ color: 0xe8f0ff, transparent: true, opacity: .5, depthWrite: false, side: T.DoubleSide });
  const puffs = [];
  for (let i = 0; i < 14; i++) {      // 14 球共享几何体, 铺满大半径
    const m = new T.Mesh(mistGeo, mat); m.renderOrder = 3;
    m.userData = { a: i / 14 * TAU * 2.3, rr: i === 0 ? 0 : .2 + .5 * (((i * 37) % 7) / 6), h: (((i * 53) % 7) / 7 - .5) * .8, sc: i === 0 ? .5 : .28 + .2 * (((i * 29) % 5) / 4), ph: i * 1.3, sp: (i % 2 ? 1 : -1) * (.06 + .015 * i) };
    g.add(m); puffs.push(m);
  }
  scene.add(g);
  return { on: false, live: false, g, mat, puffs, ext: null, c: V3(), r: 1, r2: 1, life: 0, max: 1, owner: null, tier: 0, team: 'p', age: 0, wd: false };
}
for (let i = 0; i < 6; i++) MISTS.push(makeMistObj());
function clearMists() { for (const m of MISTS) { m.on = false; m.live = false; m.g.visible = false; } MIST_N = 0; for (const A of ACTORS) { A.mist = null; A.dis = false; A.hid = false; } }
function castMist(A, at) {
  const F = FABAO.mist;
  if (A.isP && !canMistCast(A)) { if (S.time - A.noManaT > 1) { floatText(A.chest, '尚未习得聚云诀', 'hurt'); A.noManaT = S.time; } return false; }
  if (!A.loadout.mist || !canMistCast(A) || A.dead || A.mistCd > 0 || A.ling < F.cost || A.stagger > 0) return false;
  let m = null; for (let i = 0; i < MISTS.length; i++) if (!MISTS[i].on) { m = MISTS[i]; break; }
  if (!m) { m = MISTS[0]; for (let i = 1; i < MISTS.length; i++) if (MISTS[i].life < m.life) m = MISTS[i]; }
  A.ling -= F.cost; A.mistCd = F.cd; A.castT = .5; if (A.isP) castBanner('聚云', 1);
  m.on = true; m.live = true; m.age = 0; m.c.copy(at || A.chest); m.r = F.r * A.st.mistK; m.r2 = m.r * m.r; m.life = m.max = F.dur + (A.st.mistDur || 0); m.owner = A; m.tier = A.realm; m.team = A.team; m.wd = gongfaLv(A, 'wudu') > 0;      // wd: 雾都心法的"控水"云
  m.mat.color.set(A.team === 'p' ? 0xe4f2ff : (A.evil ? 0xb8a4cc : 0xd8d0e0)); m.g.position.copy(m.c); m.g.visible = true; MIST_N = MISTS.filter(x => x.on).length;
  if (QY.fabao && QY.fabao.mistPuff && !m.ext) { try { const e = QY.fabao.mistPuff(1); if (e && e.isObject3D) { m.ext = e; m.g.add(e); } } catch (er) {} }
  if (m.ext) m.ext.scale.setScalar(m.r);
  sfx.blink(); floatText(A.chest, '聚云', 'stun'); burst(A.chest, 0xffffff, 18, 5, .8, 1.2);
  if (A.team === 'e' && A.kind === 'yanwu') (barkKey('boss_mist_taunt') || barkKey('mist'));
  return true;
}
function updateMists(dt) {
  let n = 0;
  for (let i = 0; i < MISTS.length; i++) {
    const m = MISTS[i]; if (!m.on) continue;
    m.life -= dt; m.age += dt;
    if (m.life <= 0) { m.on = false; m.live = false; m.g.visible = false; continue; }
    n++; m.live = m.age > .4 && m.life > .5;        // 淡入/淡出期间不生效
    const R = m.r, t = S.time, fade = Math.min(1, m.age / 1.2, m.life / 1.5);
    m.mat.opacity = (.3 + .1 * Math.sin(t * .6 + i)) * fade;
    const grow = .55 + .45 * Math.min(1, m.age / 1.0);
    for (let k = 0; k < m.puffs.length; k++) {
      const p = m.puffs[k], u = p.userData, a = u.a + t * u.sp;
      p.position.set(Math.cos(a) * u.rr * R * grow, (u.h + Math.sin(t * .5 + u.ph) * .06) * R, Math.sin(a) * u.rr * R * grow);
      p.scale.setScalar(u.sc * R * grow * (1 + .06 * Math.sin(t * .8 + u.ph)));
    }
  }
  MIST_N = n;
  for (let i = 0; i < ACTORS.length; i++) {
    const A = ACTORS[i]; A.mist = null; A.dis = false; A.mslow = false; A.mheal = false; if (!n) continue;
    for (let k = 0; k < MISTS.length; k++) {
      const m = MISTS[k]; if (!m.on || !m.live || A.chest.distanceToSquared(m.c) >= m.r2) continue;
      if (!A.mist || m.tier > A.mist.tier) A.mist = m;
      if (m.tier > A.realm) A.dis = true;
      if (m.wd) { if (m.team !== A.team) A.mslow = true; else if (m.owner === A) A.mheal = true; }      // 雾都心法·控水: 云内敌人减速 / 施云者自己回血
    }
  }
  for (let i = 1; i < ACTORS.length; i++) { const A = ACTORS[i]; A.hid = !A.dead && !canSee(P, A); }
}
function canSee(obs, tgt) {
  if (!MIST_N || obs.team === tgt.team || !tgt.mist || tgt.mist === obs.mist) return true;
  return obs.chest.distanceToSquared(tgt.chest) <= 36;
}
function higherMistAt(pos, realm) {
  if (!MIST_N) return false;
  for (let i = 0; i < MISTS.length; i++) { const m = MISTS[i]; if (m.on && m.live && m.tier > realm && pos.distanceToSquared(m.c) < m.r2) return true; }
  return false;
}
const senseOK = (obs, tgt) => !obs.dis && !(tgt.mist && tgt.mist.tier > obs.realm);          // 神识能否感知目标 tgt
const blindTo = (obs, w) => obs.dis || higherMistAt(w.pos, obs.realm) || higherMistAt(w.owner.chest, obs.realm);   // 神识看不见这把来剑
function posHidden(pos, obs) {          // 云里的东西, 云外>6米看不见
  if (!MIST_N) return false;
  for (let i = 0; i < MISTS.length; i++) { const m = MISTS[i]; if (m.on && m.live && m !== obs.mist && pos.distanceToSquared(m.c) < m.r2 && obs.chest.distanceToSquared(pos) > 36) return true; }
  return false;
}

/* ================= 法宝状态机 ================= */
const _o = V3(), _fw = V3(), _rg = V3();
function slotPos(w, out, outDir) {            // 飞剑藏于袖口: 随时从袖中飞出, 收回后又隐入袖中
  const A = w.owner;
  if (A.isP && (cam.fp || !A.rig.root.visible)) {
    const sd = (w.i % 2 === 0) ? 1 : -1; _rg.set(Math.cos(cam.yaw), 0, -Math.sin(cam.yaw)); _fw.set(-Math.sin(cam.yaw), 0, -Math.cos(cam.yaw));
    out.copy(A.pos); out.y += 1.0; out.addScaledVector(_rg, sd * .4).addScaledVector(_fw, .35);
  } else {
    const cuff = (w.i % 2 === 0) ? A.rig.cuffR : A.rig.cuffL;
    if (cuff) cuff.getWorldPosition(out); else { out.copy(A.pos); out.y += 1.1; }
  }
  if (outDir) { if (A.isP) outDir.set(-Math.sin(cam.yaw), 0, -Math.cos(cam.yaw)); else outDir.set(Math.sin(A.yaw), 0, Math.cos(A.yaw)); }
}
function cloudCast(A) {          // 聚云腾空: 一次性耗法力
  const c = FABAO.cloudride.cost;
  if (A.ling < c) { if (A.isP && S.time - A.noManaT > 1) { floatText(A.chest, '法力不足', 'hurt'); A.noManaT = S.time; } return false; }
  A.ling -= c; A.fly = true; A.cloudBroken = false; A.onGround = false; return true;
}
function breakCloud(A) {          // 腾云被打散: 失去飞行, 需重新聚云
  A.fly = false; A.cloudBroken = true; A.onGround = false; A.vy = Math.min(A.vy || 0, 0); A.ai && (A.ai.cloudT = FABAO.cloudride.regather);
  floatText(A.chest, '云散', 'stun'); burst(A.chest, 0xffffff, 16, 5, .7, 1);
}
function disperse(pos, rad, team) {      // 破雾掌: 触到(或落点附近)的云团寿命削到 <=.9 秒(淡出后失效)
  for (let i = 0; i < ACTORS.length; i++) { const A = ACTORS[i]; if (A.fly && !A.dead && A.team !== team && A.chest.distanceToSquared(pos) < (rad + 1.2) * (rad + 1.2)) breakCloud(A); }
  if (!MIST_N) return;
  for (let i = 0; i < MISTS.length; i++) { const m = MISTS[i]; if (m.on && m.life > .9 && pos.distanceToSquared(m.c) < (m.r + rad) * (m.r + rad)) { m.life = .9; floatText(m.c, '云散', 'stun'); burst(m.c, 0xffffff, 10, 6, .6, 1); } }
}
function endFly(w) {
  if (w.ctl) ctlClear(w);
  if (w.palm) disperse(w.pos, FABAO.palm.disperse, w.team);
  if (w.kind === 'wave') { w.state = 'idle'; w.mesh.visible = false; return; }
  if (w.reflected) { w.reflected = false; w.team = w.owner.team; setWeaponColor(w, w.color, .7); }
  w.state = 'return'; w.target = null; w.tgtAct = null; w.homeT = 0; w.hit.clear();
}
function knockDown(w, t = MISC.DOWN_T) {
  if (w.ctl) ctlClear(w);
  if (w.kind === 'wave') { endFly(w); return; }
  w.state = 'down'; w.down = t; w.vel.copy(w.dir).multiplyScalar(2); w.vel.x += rand(-1, 1); w.vel.y += 4; w.vel.z += rand(-1, 1);
  w.mat.emissiveIntensity = .05; w.reflected = false; w.team = w.owner.team; w.target = null; w.tgtAct = null;
  burst(w.pos, 0xffffff, 10, 6, .35, .45);
}
function nearestOpp(team, from) {     // 离 from 最近的、不属于 team 的存活角色
  let best = null, bd = 1e9;
  for (let i = 0; i < ACTORS.length; i++) { const B = ACTORS[i]; if (B.dead || B.team === team) continue; const d = B.chest.distanceToSquared(from); if (d < bd) { bd = d; best = B; } }
  return best;
}
const nearestFoe = (A, from) => nearestOpp(A.team, from);
function reflect(w, X) {             // 被 X 精准防御后, 来剑反震回去, 威力取反震者的 pow
  const T2 = nearestFoe(X, w.pos);
  w.team = X.team; w.reflected = true; w.state = 'fly'; w.speed = 32 * X.st.wspd; w.life = 40; w.hit.clear();
  if (T2) w.dir.subVectors(T2.chest, w.pos).normalize(); else w.dir.negate();
  w.dmg = MISC.REFLECT_DMG * X.st.pow; w.atkPow = X.st.pow; setWeaponColor(w, 0xffd36a, 2); w.target = null; w.tgtAct = T2; w.homeT = .6;
}
/* 精防附加效果: 由防御者的功法决定(玩家与 AI 同一规则)。
 * 青云心法 → 弹刀: 来剑反震并灌注剑气(威力随层数略增); 雾都心法 → 迟滞: 来剑击落, 其主人的法宝召回迟滞; 无功法 → 干净击落 + 攻方短暂不能发剑。 */
const _rp = V3();
function perfectRider(w, X) {
  const O = w.owner, ql = gongfaLv(X, 'qingyun'), wl = gongfaLv(X, 'wudu');
  if (w.ctl) ctlClear(w);
  if (ql > 0) {
    reflect(w, X); w.dmg *= 1 + MISC.RIDER_REFLECT_LV * (ql - 1);
    floatText(w.pos, '弹刀', 'clash'); floatText(_rp.copy(w.pos).setY(w.pos.y + .5), '灌注', 'stun');
  } else if (wl > 0) {
    knockDown(w); O.recallSlow = MISC.RIDER_SLOW_T; w.slowR = true; if (!w.tint) { w.tint = true; setWeaponColor(w, 0x7fc8ff, .4); }
    floatText(w.pos, '迟滞', 'stun'); floatText(_rp.copy(w.pos).setY(w.pos.y + .5), '召回迟滞', 'clash'); burst(w.pos, 0x9fd8f0, 14, 4, .7, .7);
  } else {
    knockDown(w); O.swordCd = Math.max(O.swordCd, MISC.RIDER_STAGGER); O.beamCd = Math.max(O.beamCd, MISC.RIDER_STAGGER * .5); floatText(w.pos, '击落', 'clash');
  }
}
function moveReturn(w, dt) {
  slotPos(w, _o, null);
  const dx = _o.x - w.pos.x, dy = _o.y - w.pos.y, dz = _o.z - w.pos.z, d = Math.hypot(dx, dy, dz);
  if (d < .45) { w.state = 'orbit'; w.slowR = false; if (w.tint) { w.tint = false; setWeaponColor(w, w.color, .7); } return; }
  const sp = (22 + d * 2.2) / (w.slowR || w.owner.recallSlow > 0 ? MISC.RIDER_SLOW_K : 1); w.dir.set(dx / d, dy / d, dz / d); w.pos.addScaledVector(w.dir, Math.min(d, sp * dt));
}
function moveDown(w, dt) {
  w.down -= w.slowR || w.owner.recallSlow > 0 ? dt / MISC.RIDER_SLOW_K : dt; w.vel.y -= 18 * dt; w.pos.addScaledVector(w.vel, dt);
  const g = terrainH(w.pos.x, w.pos.z) + .14;
  if (w.pos.y < g) { w.pos.y = g; w.vel.set(0, 0, 0); }
  w.dir.y = lerp(w.dir.y, -.15, dt * 6); w.dir.normalize(); w.mat.emissiveIntensity = .05;
  if (w.down <= 0) { w.state = 'return'; w.mat.emissiveIntensity = .7; }
}
const _tp = V3(), _mv0 = V3(0, .6, 0);
function advance(w, h) {
  if (w.ctl) {
    if (w.reflected || w.team !== w.owner.team) ctlClear(w);
    else { ctlSteer(w, h); w.pos.addScaledVector(w.dir, w.speed * h); w.age += h; const ce = QY.sky ? QY.sky.CEIL : 90; if (w.pos.y > ce) { w.pos.y = ce; if (w.dir.y > 0) { w.dir.y = 0; w.dir.normalize(); } } return; }
  }
  if (w.homeT > 0 && MIST_N) { for (let i = 0; i < MISTS.length; i++) { const m = MISTS[i]; if (m.on && m !== w.owner.mist && m.live && w.pos.distanceToSquared(m.c) < m.r2) { w.homeT = 0; break; } } }   // 穿过云团: 丢失追踪
  if (w.homeT > 0) {
    w.homeT -= h; let has = false;
    if (w.kind === 'sword') {
      if (w.target && w.target.state === 'fly') { const t = w.target, tt = w.pos.distanceTo(t.pos) / (w.speed + t.speed); _tp.copy(t.pos).addScaledVector(t.dir, t.speed * tt); has = true; }
      else if (w.tgtAct && !w.tgtAct.dead) { _tp.copy(w.tgtAct.chest); has = true; }
      else if (w.hasTgtPos) { _tp.copy(w.tgtPos); has = true; }
      if (has) { _tp.sub(w.pos).normalize(); w.dir.lerp(_tp, Math.min(1, h * 11 * w.steer)).normalize(); }
    } else if (w.tgtAct && !w.tgtAct.dead) { _tp.copy(w.tgtAct.chest).sub(w.pos).normalize(); w.dir.lerp(_tp, Math.min(1, h * 5 * w.steer)).normalize(); }
  }
  w.pos.addScaledVector(w.dir, w.speed * h); w.life -= w.speed * h; w.age += h;
  if (w.palm) disperse(w.pos, w.hl, w.team);
  if (w.life <= 0) endFly(w);
}

/* ================= 战斗结算(对任意角色通用) ================= */
function hitstop(t) { S.freeze = Math.max(S.freeze, t); }
function shake(v) { S.shake = Math.max(S.shake, v); }
/* 护体真气: 受击先扣真气(余量才伤气血; 罡风直接伤气血, 不经真气); 法力→真气(按住 3 / AI 脱险时)按 QI_RATIO:1、QI_RATE/秒; 脱战缓慢自回 */
const qiGeo = new T.SphereGeometry(1, 14, 10);
function qiShell(A, t) {          // 青色真气罩: 每角色一个(懒创建, 单材质, 1 次绘制), 受击闪一下 / 转化时淡淡显示
  let m = A.qiFx; if (!m) { m = A.qiFx = new T.Mesh(qiGeo, new T.MeshBasicMaterial({ color: 0x7fe8ff, transparent: true, opacity: 0, depthWrite: false, blending: T.AdditiveBlending })); m.visible = false; scene.add(m); }
  A.qiFxT = Math.max(A.qiFxT || 0, t); A.qiFxMax = Math.max(t, .3);
}
function qiTick(A, dt) {          // 每帧: 罩的显示/淡出 + 脱战回复
  if (A.qiConv > 0) A.qiConv -= dt;
  const m = A.qiFx;
  if (m) {
    if (A.qiFxT > 0) A.qiFxT -= dt;
    const o = Math.max(A.qiFxT > 0 ? A.qiFxT / A.qiFxMax * .55 : 0, A.qiConv > 0 ? .18 + .06 * Math.sin(S.time * 14) : 0);
    m.visible = o > .01 && !A.dead && !A.gone && !A.hid && !(A.isP && cam.fp); if (m.visible) { m.material.opacity = o; m.position.set(A.pos.x, A.pos.y + .9, A.pos.z); m.scale.set(.95, 1.35, .95); }
  }
  if (A.qi < A.maxQi && S.time - A.qiHitT > MISC.QI_DELAY) A.qi = Math.min(A.maxQi, A.qi + A.maxQi * MISC.QI_REGEN * dt);
}
function qiChannel(A, dt) {          // 转化: 法力 → 护体真气; 法力枯竭/锁定中、御剑中、已满不可
  if (A.dead || A.gone || A.ctlW || A.manaLock > 0 || A.dry || A.ling <= 0 || A.qi >= A.maxQi || A.stagger > 0) return false;
  const g = Math.min(MISC.QI_RATE * dt, A.maxQi - A.qi, A.ling / MISC.QI_RATIO); A.qi += g; A.ling -= g * MISC.QI_RATIO; A.qiConv = .12;
  if (Math.random() < dt * 9) emit(_rp.set(A.pos.x + rand(-.4, .4), A.pos.y + .2, A.pos.z + rand(-.4, .4)), 0x8fe8ff, .3, .7, _mv0, -.2);
  qiShell(A, 0); return true;
}
function hurtActor(B, dmg, from) {
  if (B.invuln > 0 || B.dead || (B.isP && QY.tune && QY.tune.god)) return false;
  B.qiHitT = S.time;
  if (B.qi > 0) {          // 护体真气先吸收伤害, 吸完后余量才伤气血
    const ab = Math.min(B.qi, dmg); B.qi -= ab; dmg -= ab; B.invuln = B.isP ? .9 : .7; qiShell(B, .3); sfx.ting();
    if (B.isP || B.team === 'e') floatText(B.chest, Math.round(ab * 10) / 10 >= 1 ? Math.round(ab) : ab.toFixed(1), 'qi');
    if (B.qi <= .001) { B.qi = 0; floatText(B.chest, '真气破', 'stun'); sfx.shatter(); burst(B.chest, 0x9fe8ff, 18, 8, .5, .6); }
    if (dmg < 1e-3) { if (B.isP) shake(.2); _tv.copy(B.pos).sub(from); _tv.y = 0; if (_tv.lengthSq() > 1e-4) B.kb.addScaledVector(_tv.normalize(), B.isP ? 3 : 1.5); return true; }
  }
  B.hp -= dmg; B.invuln = B.isP ? .9 : .7; sfx.hit();
  const near = B.isP || B.team === 'e';
  if (near) floatText(B.chest, Math.round(dmg * 10) / 10 >= 1 ? Math.round(dmg) : dmg.toFixed(1), B.isP ? 'hurt' : (dmg >= 20 ? 'crit' : 'dmg'));
  burst(B.chest, B.isP ? 0xff6060 : 0xdff4ff, B.isP ? 14 : 6, 6, .35, .4);
  if (B.isP) {
    shake(.5); hitstop(.06); sfx.hurt();
    _tv.copy(B.pos).sub(from); _tv.y = 0; if (_tv.lengthSq() > 1e-4) B.kb.copy(_tv.normalize().multiplyScalar(9));
    $('flash').style.opacity = 1; setTimeout(() => $('flash').style.opacity = 0, 140);
    if (B.shieldUp) { B.shieldUp = false; B.shieldCd = .6; }
    if (B.hp <= 0) { B.hp = 0; B.dead = true; S.mode = 'dead'; setTimeout(showDefeat, 900); }
    else if (B.hp < B.maxHp * .35) barkKey('hurt');
  } else {
    _tv.copy(B.pos).sub(from); _tv.y = 0; if (_tv.lengthSq() > 1e-4) B.kb.addScaledVector(_tv.normalize(), 3);
    if (B.hp <= 0) killActor(B);
    else if (B.kind === 'yanwu' && !B.lowBark && B.hp < B.maxHp * .35) { B.lowBark = true; barkKey('boss_low', true); }
    else if (B.kind === 'lin' && !B.lowBark && B.hp < B.maxHp * .35) { B.lowBark = true; barkKey('ally_down', true); }
    else if (B.kind === 'puppet') barkKey('puppet_hit');
    else if (B.kind === 'zhaoling' && !B.phase2 && B.hp < B.maxHp * .5) { B.phase2 = true; B.ai.atkMin *= .7; B.ai.atkMax *= .7; B.ai.waveP = Math.min(.5, B.ai.waveP + .15); (barkKey('zhaoling_phase2', true) || bark('赵凌', '有点意思……接下来，我可不留手了！', true)); shake(.5); }
  }
  return true;
}
function killActor(B) {
  B.hp = 0; B.dead = true;
  let left = 0; for (let i = 0; i < ACTORS.length; i++) { const X = ACTORS[i]; if (X !== B && X.team === 'e' && !X.dead) left++; }
  if (left === 0) { S.slow = .25; S.slowT = 1.2; S.endT = 1.8; hitstop(.2); shake(.9); }      // 击杀慢动作只在最后一个敌人倒下时触发
  else { shake(.35); hitstop(.05); if (B.team === 'e') barkKey('win_minion'); }
  burst(B.chest, 0xffffff, left ? 30 : 60, 12, 1, .9);
  if (B.kind === 'yanwu') barkKey('win_boss', true);
  for (const w of WEAPONS) if (w.owner === B) { if (w.state === 'fly') endFly(w); if (w.state !== 'idle') knockDown(w, 99); }
  B.shieldUp = false;
}
function parryOK(A, pt, label = '精准防御') {
  A.grace = .2; A.ling = Math.min(A.maxLing, A.ling + 12); A.invuln = Math.max(A.invuln, .35); A.nPerfect = (A.nPerfect | 0) + 1;
  burst(pt, 0xffe28a, 34, 11, .6, .8);
  if (A.isP) { hitstop(.13); shake(.55); sfx.parry(); floatText(A.chest, label, 'parry'); castBanner('精准防御', 2); }
  else { sfx.parry(); floatText(A.chest, label, 'clash'); }
}
function shieldBreak(A) { A.shieldUp = false; A.shieldCd = 1.3; A.stagger = .7; if (A.isP) { floatText(A.chest, '破防', 'hurt'); sfx.hurt(); shake(.4); } }
const blockSfx = A => A.defKind === 'jade' ? sfx.jade() : A.defKind === 'qi' ? sfx.qi() : sfx.clash();
// 防御成功 = 防御法宝自身磨损; 只有随身剑(hurtAtk)会同时损耗来剑耐久、且独有精防(perfect)窗口。玉盾/黑煞真气: 稳挡、不损来剑、无精防。
// 举盾本身消耗很小, 但被攻击时的消耗按"对方这一击的威力"算(来袭伤害 × 系数), 磨损也随威力放大。
function shieldHit(A, w) {
  const F = fabOf(A), d = defObj(A), q = durQ(d); if (A.defKind === 'qi') A.def.qi.pulse = .2;
  const perfect = !!F.perfect && (A.shieldT <= winOf(A) || A.grace > 0), pk = clamp(w.dmg / FABAO.sword.dmg, .4, 6);
  const cost = w.dmg * F.blockK * costK(q);
  A.nBlock = (A.nBlock | 0) + 1;
  if (w.kind === 'wave') {
    if (perfect) parryOK(A, w.pos); else { floatText(w.pos, '挡', 'clash'); blockSfx(A); A.ling -= cost; }
    defHit(A, d, (perfect ? F.wearP : F.wearN * 1.5) * pk, w.atkPow); endFly(w);
  } else if (perfect) { parryOK(A, w.pos); hitDur(w, MISC.DUR_PARRY, A.st.pow); defHit(A, d, F.wearP * pk, w.atkPow); if (!w.broken) perfectRider(w, A); }
  else { floatText(w.pos, '挡', 'clash'); blockSfx(A); knockDown(w); if (F.hurtAtk) hitDur(w, MISC.DUR_BLOCK, A.st.pow); defHit(A, d, F.wearN * pk, w.atkPow); burst(w.pos, A.defKind === 'jade' ? 0xbfffe8 : A.defKind === 'qi' ? 0x9a6acb : 0xdff4ff, 8, 7, .35, .4); A.ling -= cost; }
  if (A.ling < 0) { A.ling = 0; shieldBreak(A); }
}
/* ================= 随身剑·近身斩(右键: 敌人在 MELEE_RANGE 内则斩, 否则举盾; 玩家与 AI 共用 meleeSlash) =================
 * 流程: meleeSlash(A) 扣法力/起冷却/前冲/起挥剑动画 → 挥到 40% 时 meleeResolve(A) 一次性结算锥形范围: 命中身体(可被朝向正确的防御法宝挡, 随身剑精防则弹开攻方)、
 * 同时斩落锥内的敌方飞剑(磨损其耐久)。同一斩每个目标只结算一次。 */
const _mp = V3(), _mq = V3(), _md = V3(), _g1 = V3(), _g2 = V3();
function hbDist(A, B) {          // A 胸口到 B 碰撞胶囊表面的距离
  _mp.subVectors(B.hbB, B.hbA); const l2 = _mp.lengthSq(), t = l2 > 1e-8 ? clamp(_mq.subVectors(A.chest, B.hbA).dot(_mp) / l2, 0, 1) : 0;
  _mq.copy(B.hbA).addScaledVector(_mp, t); return Math.max(0, _mq.distanceTo(A.chest) - B.hbR);
}
function meleeTarget(A, range) {      // 最近的敌方存活角色(正前方的略优先), 到碰撞盒 ≤ range
  if (A.isP) _g1.set(-Math.sin(cam.yaw), 0, -Math.cos(cam.yaw)); else _g1.set(Math.sin(A.yaw), 0, Math.cos(A.yaw));
  let best = null, bs = 1e9;
  for (let i = 0; i < ACTORS.length; i++) {
    const B = ACTORS[i]; if (B.dead || B.gone || B.team === A.team || (A.isP ? B.hid : !canSee(A, B))) continue;
    const d = hbDist(A, B); if (d > range) continue;
    _g2.subVectors(B.pos, A.pos); _g2.y = 0; const l = _g2.length(), front = l < .3 || _g2.divideScalar(l).dot(_g1) > .3;
    const sc = d * (front ? 1 : 1.6); if (sc < bs) { bs = sc; best = B; }
  }
  return best;
}
function guardCovers(B, A) {          // B 的防御法宝是否罩住来自 A 的攻击: 黑煞全向; 随身剑/玉盾要朝向 A(±80°)
  if (B.defKind === 'qi') return true;
  if (B.isP) _g1.copy(aimDir()); else if (B.guardAim) _g1.copy(B.guardAim); else _g1.set(Math.sin(B.yaw), 0, Math.cos(B.yaw));
  _g2.subVectors(A.chest, B.chest).normalize(); return _g1.dot(_g2) > .17;
}
function meleeSlash(A) {
  if (A.dead || A.gone || A.stagger > 0 || A.meleeCd > 0 || A.slashT > 0 || !A.loadout.guard || A.def.shield.broken || S.ready > 0) return false;
  const tg = meleeTarget(A, MISC.MELEE_RANGE); if (!tg) return false;
  const cost = MISC.MELEE_COST * costK(durQ(A.def.shield));
  if (A.ling < cost) { if (A.isP && S.time - A.noManaT > 1) { floatText(A.chest, '法力不足', 'hurt'); A.noManaT = S.time; } return false; }
  A.ling -= cost; A.meleeCd = MISC.MELEE_CD; A.slashMax = A.slashT = MISC.MELEE_T; A.slashHit = false; A.slashTgt = tg; A.castT = Math.max(A.castT, .35);
  A.shieldUp = false; A.shieldCd = Math.max(A.shieldCd, .12);
  A.slashDir.subVectors(tg.chest, A.chest).normalize(); A.slashYaw = lookYaw(A.slashDir.x, A.slashDir.z);
  if (hbDist(A, tg) > 1.2) { A.kb.x += Math.sin(A.slashYaw) * MISC.MELEE_LUNGE; A.kb.z += Math.cos(A.slashYaw) * MISC.MELEE_LUNGE; }      // 自动前冲一小步
  sfx.slash(); return true;
}
function meleeResolve(A) {
  const cosH = Math.cos(MISC.MELEE_CONE * .5 * Math.PI / 180), R = MISC.MELEE_REACH;
  if (A.slashTgt && !A.slashTgt.dead) A.slashDir.subVectors(A.slashTgt.chest, A.chest).normalize();      // 前冲后重新瞄向目标
  const dir = A.slashDir; let hits = 0;
  for (let i = 0; i < ACTORS.length; i++) {
    const B = ACTORS[i]; if (B.dead || B.gone || B.team === A.team || B.invuln > 0) continue;
    if (hbDist(A, B) > R) continue;
    _md.subVectors(B.chest, A.chest); const L = _md.length(); if (L > 1e-4 && _md.divideScalar(L).dot(dir) < cosH && hbDist(A, B) > .8) continue;
    meleeHitActor(A, B); hits++;
  }
  for (let i = 0; i < WEAPONS.length; i++) {      // 斩落来剑(飞剑类; 剑气太重, 不可斩)
    const w = WEAPONS[i]; if (w.state !== 'fly' || w.team === A.team || w.kind !== 'sword') continue;
    _md.subVectors(w.pos, A.chest); const L = _md.length(); if (L > R + 1 || L < 1e-4 || _md.divideScalar(L).dot(dir) < cosH) continue;
    floatText(w.pos, '斩落', 'clash'); sfx.clash(); hitstop(.03); knockDown(w); hitDur(w, MISC.MELEE_CUT, A.st.pow); burst(w.pos, 0xdff4ff, 10, 8, .35, .45);
  }
  return hits;
}
function meleeHitActor(A, B) {
  const q = durQ(A.def.shield), dmg = FABAO.sword.dmg * MISC.MELEE_DMG * A.st.pow * A.st.swordK * dmgK(q);
  if (B.shieldUp && guardCovers(B, A)) {
    const F = fabOf(B), d = defObj(B), perfect = !!F.perfect && (B.shieldT <= winOf(B) || B.grace > 0), pk = clamp(dmg / FABAO.sword.dmg, .4, 6), cost = dmg * F.blockK * costK(durQ(d));
    B.nBlock = (B.nBlock | 0) + 1; if (B.defKind === 'qi') B.def.qi.pulse = .2;
    _mp.addVectors(A.chest, B.chest).multiplyScalar(.5);
    if (perfect) { parryOK(B, _mp, '精防·弹开'); defHit(B, d, F.wearP * pk, A.st.pow); A.stagger = Math.max(A.stagger, .7); A.slashT = Math.min(A.slashT, .05); floatText(A.chest, '被弹开', 'stun'); }
    else { floatText(_mp, '挡', 'clash'); blockSfx(B); burst(_mp, 0xdff4ff, 8, 6, .3, .4); B.ling -= cost; defHit(B, d, F.wearN * pk, A.st.pow * A.st.swordK); if (F.hurtAtk) defHit(A, A.def.shield, MISC.MELEE_WEAR, B.st.pow); }
    if (B.ling < 0) { B.ling = 0; shieldBreak(B); }
    return;
  }
  if (hurtActor(B, dmg / B.st.pow, A.chest) !== false) { burst(B.chest, 0xfff2b0, 16, 11, .35, .6); if (A.isP || B.isP) { shake(.3); hitstop(.07); } }
}
const _c = V3();
function guardHit(A, w) {
  if (A.defKind === 'qi') {               // 黑煞真气: 全向球形 —— 飞行法宝线段到胸口的距离 < 半径 + 法宝半径
    _c.subVectors(w.b, w.a); const l2 = _c.lengthSq(), t = l2 > 1e-8 ? clamp(_p.subVectors(A.chest, w.a).dot(_c) / l2, 0, 1) : 0;
    _p.copy(w.a).addScaledVector(_c, t); const R = A.def.qi.r + w.r; return _p.distanceToSquared(A.chest) < R * R;
  }
  if (A.defKind !== 'jade') { const s = A.def.shield; return segSegDist2(w.a, w.b, s.a, s.b) < (w.r + s.r) ** 2; }   // 随身剑: 胶囊碰撞箱
  const jd = A.def.jade;
  for (let k = 0; k <= 4; k++) {          // 玉盾: 盘形(扁盒)碰撞箱
    _p.lerpVectors(w.a, w.b, k / 4); _c.subVectors(_p, jd.C);
    const lx = _c.dot(jd.rg), ly = _c.dot(jd.up2), lz = _c.dot(jd.f);
    const dx = lx - clamp(lx, -1, 1), dy = ly - clamp(ly, -1, 1), dz = lz - clamp(lz, -.14, .14);
    if (dx * dx + dy * dy + dz * dz < w.r * w.r) return true;
  }
  return false;
}
// 两件飞行法宝相撞: 离谁的主人更近, 谁就是"在防御"的一方 —— 在 4.8 米内击落来剑算精准(反震)
function resolveClash(w1, w2) {
  const cx = (w1.pos.x + w2.pos.x) * .5, cy = (w1.pos.y + w2.pos.y) * .5, cz = (w1.pos.z + w2.pos.z) * .5;
  _tv.set(cx, cy, cz);
  const X1 = nearestOpp(w1.team, _tv);          // w1 的目标(敌方)
  const X2 = nearestOpp(w2.team, _tv);          // w2 的目标
  const d1 = X1 ? X1.chest.distanceTo(_tv) : 1e9, d2 = X2 ? X2.chest.distanceTo(_tv) : 1e9;
  let X, I, Y;                                                                           // X 防御者, I 来剑, Y 拦截者
  if (d2 <= d1) { X = X2; I = w2; Y = w1; } else { X = X1; I = w1; Y = w2; }
  if (!X || I.kind !== 'sword') return;                                                  // 剑气不会被飞剑拦停
  const dist = d2 <= d1 ? d2 : d1;
  if (dist < 4.8) { parryOK(X, I.pos); hitDur(I, MISC.DUR_CLASH_PARRY, X.st.pow); if (!I.broken) perfectRider(I, X); }
  else { floatText(I.pos, '击落', 'clash'); sfx.clash(); hitstop(.03); knockDown(I); hitDur(I, MISC.DUR_CLASH_KO, X.st.pow); }
  if (Y.kind === 'sword') { Y.homeT = 0; hitDur(Y, MISC.DUR_CLASH_Y, I.atkPow); }
}
function collideFly(w) {
  if (w.state !== 'fly') return; segOf(w);
  if (w.pos.y < terrainH(w.pos.x, w.pos.z) + .12 || hitsCollider(w) || Math.hypot(w.pos.x, w.pos.z) > 135) { burst(w.pos, 0xcfd8e8, 8, 5, .3, .4); endFly(w); return; }
  // 1) 对方的防御法宝
  for (let i = 0; i < ACTORS.length; i++) { const B = ACTORS[i]; if (B.dead || B.team === w.team || !B.shieldUp) continue; if (guardHit(B, w)) { shieldHit(B, w); return; } }
  // 2) 与对方飞行法宝相撞(先做距离粗筛)
  for (let i = 0; i < WEAPONS.length; i++) {
    const o = WEAPONS[i]; if (o === w || o.state !== 'fly' || o.team === w.team) continue;
    const dx = o.pos.x - w.pos.x, dy = o.pos.y - w.pos.y, dz = o.pos.z - w.pos.z; if (dx * dx + dy * dy + dz * dz > 9) continue;
    segOf(o); if (segSegDist2(w.a, w.b, o.a, o.b) < (w.r + o.r) ** 2) { resolveClash(w, o); if (w.state !== 'fly') return; }
  }
  // 3) 命中对方身体
  for (let i = 0; i < ACTORS.length; i++) {
    const B = ACTORS[i]; if (B.dead || B.team === w.team || w.hit.has(B) || B.invuln > 0) continue;
    if (segSegDist2(w.a, w.b, B.hbA, B.hbB) < (w.r + B.hbR) ** 2) {
      w.hit.add(B); const wave = w.kind === 'wave';
      hurtActor(B, w.dmg / B.st.pow, w.pos);
      if (w.orb) bindActor(B, w);
      if (B.isP || w.owner.isP) { shake(wave ? .6 : .3); hitstop(wave ? .12 : .07); }
      burst(B.chest, wave ? 0xbff4ff : 0xffe28a, 18, 10, .5, .7);
      if (!wave) { hitDur(w, MISC.DUR_BODY, B.st.pow); endFly(w); return; }
    }
  }
}
function bindActor(B, w) {          // 控水珠命中: 束缚(遁速大减、不能疾遁), 时长随雾都心法控水
  const t = FABAO.orb.bind * (w.owner.st.waterK || 1), fresh = !(B.bind > 0); B.bind = Math.max(B.bind, t); B.bindMax = t;
  if (fresh) { floatText(B.chest, '束缚', 'stun'); burst(B.chest, 0x9fdcff, 22, 6, .6, .8); if (B.isP) S.shake = Math.max(S.shake, .15); }
}
let _stepMax = 0;
function stepFlying(dt) {
  let maxSp = 0; for (let i = 0; i < WEAPONS.length; i++) { const w = WEAPONS[i]; if (w.state === 'fly' && w.speed > maxSp) maxSp = w.speed; }
  if (!maxSp) return;
  const n = Math.max(1, Math.ceil(maxSp * dt / .3)), h = dt / n;
  for (let k = 0; k < n; k++) for (let i = 0; i < WEAPONS.length; i++) { const w = WEAPONS[i]; if (w.state === 'fly') { advance(w, h); collideFly(w); } }
}
function updateWeapons(dt, fighting) {
  for (let i = 0; i < WEAPONS.length; i++) {
    const w = WEAPONS[i]; durTick(w, dt); if (w.ctl) { ctlTick(w, dt); if (w.ctl && fighting && w.owner.isP) emit(w.pos, 0xffe9a8, .24, .3, ZERO, -.5); }
    if (fighting && w.state === 'fly' && w.kind === 'sword' && !w.passed && w.team !== P.team) {      // 敌方飞剑掠过玩家 3 米内: 轻声"嗖"(每把一次)
      const dx = w.pos.x - P.chest.x, dy = w.pos.y - P.chest.y, dz = w.pos.z - P.chest.z; if (dx * dx + dy * dy + dz * dz < 9) { w.passed = true; sfx.pass(); }
    }
    if ((w.slowR || w.owner.recallSlow > 0) && (w.state === 'down' || w.state === 'return') && Math.random() < .5) emit(w.pos, 0xa8dcf4, .4, .6, _mv0, -.4);
    if (w.state === 'orbit') {
      slotPos(w, w.pos, w.dir);
    } else if (w.state === 'return') moveReturn(w, dt);
    else if (w.state === 'down') moveDown(w, dt);
    else if (w.state === 'fly' && fighting && w.kind === 'sword' && Math.random() < (w.beam ? .2 : .35)) emit(w.pos, w.reflected ? 0xffd36a : w.beam ? 0xf2f6ff : w.team === 'p' ? 0xbfeaff : 0xff9a8a, .16, .2, ZERO, -.4);
  }
  if (fighting) stepFlying(dt);
  for (let i = 0; i < WEAPONS.length; i++) poseWeapon(WEAPONS[i]);
}

/* ================= 角色动作(玩家与 AI 共用) ================= */
function fireSword(A, point, tgtAct, interceptW, beam) {      // beam=true: 神通·破雾(走 A.beams 池 + beamCd); 否则主攻击法宝(飞剑 / 控水珠, 见 atkList)
  if (A.dead || A.stagger > 0 || (beam ? (A.beamCd > 0 || !A.loadout.pofog) : A.swordCd > 0)) return false;
  const list = beam ? A.beams : atkList(A);
  let w = null; for (let i = 0; i < list.length; i++) { const s = list[i]; if (s.state === 'orbit' && !s.broken && (!w || s.dur > w.dur)) w = s; }
  if (!w) return false;
  const F = w.beam ? FABAO.pofog : w.orb ? FABAO.orb : FABAO.sword, q = durQ(w), cost = F.cost * costK(q);            // 耐久越低, 耗法力越多
  if (A.ling < cost) { if (A.isP && S.time - A.noManaT > 1) { floatText(A.chest, '法力不足', 'hurt'); A.noManaT = S.time; } return false; }
  A.ling -= cost;
  slotPos(w, w.pos, null); w.age = 0; w.hit.clear(); w.state = 'fly'; w.team = A.team; w.life = 30; w.reflected = false; w.passed = false; w.slowR = false;
  w.speed = F.speed * A.st.wspd * spdK(q); w.dmg = F.dmg * A.st.pow * A.st.swordK * (w.orb ? A.st.waterK : 1) * dmgK(q); w.atkPow = A.st.pow * A.st.swordK;   // 青云心法等功法加成飞剑威力; 雾都心法·控水加成控水珠
  const assistOff = (A.isP ? !senseAim() : !!A.ai && !A.lock) && !interceptW;     // 无神识辅助: 追踪缩短到 .3 秒、转向更弱
  w.steer = assistOff ? .4 : 1;
  w.target = interceptW || null; w.tgtAct = interceptW ? null : (tgtAct || null); w.homeT = (interceptW || tgtAct) ? (assistOff ? .3 : .9) * (F.home || 1) : 0;
  w.hasTgtPos = !!point; if (point) w.tgtPos.copy(point);
  _tp.copy(interceptW ? interceptW.pos : (point || A.chest)).sub(w.pos);
  if (_tp.lengthSq() < 1e-4) _tp.set(0, 0, 1); w.dir.copy(_tp).normalize();
  if (beam) { A.beamCd = F.cd; if (A.isP) castBanner('破雾', 1); } else A.swordCd = F.cd; A.castT = .35; sfx.xiu(); return true;
}
/* ================= 御剑·精细控制法宝 =================
 * 按住左键 ≥ FABAO.ctrl.hold 秒: 一把飞剑(同 fireSword 挑选)进入"自由飞行"(w.ctl), 玩家镜头切到剑的第一视角, 鼠标增量(同 cam.yaw/pitch 的那份)转为转向输入,
 * 以恒定速度飞行(W 加速 / S 减速 / Shift 疾冲), 转向速率受限(turn 弧度/秒)。剑仍是 state='fly' 的普通飞剑: 碰撞/伤害/耐久/被挡/精防反震都走同一套 collideFly。
 * 结束(松开左键 / 超时 / 法力尽 / 命中 / 被挡 / 右键取消): ctlStop → endFly → 普通 'return' 回袖。AI(skill>=aiSkill)用同一函数, 只是转向由追击曲线给出。 */
const _cr = V3(), _cdv = V3(), _cpr = V3();
function ctlClear(w) { const A = w.owner; if (A.ctlW === w) A.ctlW = null; w.ctl = null; }
function ctlStop(w, home) {          // home=true(松开左键/超时): 若锁定着敌人, 剑不回袖而继续自动追击锁定目标一小段时间
  const A = w.owner, c = w.ctl, live = w.state === 'fly' && !w.reflected, tg = c && (A.isP ? A.lock : c.tgt);
  ctlClear(w);
  if (live && home && tg && !tg.dead && !tg.gone && (!A.isP || lockValid(tg))) {
    const F = w.orb ? FABAO.orb : FABAO.sword; w.tgtAct = tg; w.homeT = 2.5; w.steer = 1.8; w.hasTgtPos = false; w.speed = F.speed * A.st.wspd * spdK(durQ(w)); return;
  }
  if (live) endFly(w);
}
function ctlStart(A, tgt) {
  const C = FABAO.ctrl;
  if (S.mode !== 'fight' || S.ready > 0 || A.dead || A.gone || A.ctlW || A.stagger > 0 || A.slashT > 0) return false;
  if (A.realm === 0) { if (A.isP && S.time - A.noManaT > 1) { floatText(A.chest, '凡人不能御剑', 'hurt'); A.noManaT = S.time; } return false; }
  const list = atkList(A); let w = null; for (let i = 0; i < list.length; i++) { const x = list[i]; if (x.state === 'orbit' && !x.broken && (!w || x.dur > w.dur)) w = x; }
  if (!w) return false;
  if (A.ling < C.start) { if (A.isP && S.time - A.noManaT > 1) { floatText(A.chest, '法力不足', 'hurt'); A.noManaT = S.time; } return false; }
  A.ling -= C.start;
  const F = w.orb ? FABAO.orb : FABAO.sword, q = durQ(w);
  slotPos(w, w.pos, null); w.age = 0; w.hit.clear(); w.state = 'fly'; w.team = A.team; w.life = 30; w.reflected = false; w.passed = false; w.slowR = false;
  w.speed = C.speed * A.st.wspd * spdK(q); w.dmg = F.dmg * A.st.pow * A.st.swordK * (w.orb ? A.st.waterK : 1) * dmgK(q); w.atkPow = A.st.pow * A.st.swordK;
  w.steer = 0; w.target = null; w.tgtAct = null; w.homeT = 0; w.hasTgtPos = false;
  if (A.isP) w.dir.copy(aimDir()); else { _tp.copy((tgt || A).chest).sub(w.pos); if (_tp.lengthSq() < 1e-4) _tp.set(0, 0, 1); w.dir.copy(_tp).normalize(); }
  const c = w.ctl = { t: 0, k: 1, base: w.speed, py: 0, pp: 0, up: A.isP ? A.ctlUp : (A.ctlUp || (A.ctlUp = V3())), tgt: tgt || null, wh: 1, ph: Math.random() * 6.28, sk: 1, dm: 1, err: A.isP ? null : V3() };
  if (!A.isP) { const sk = A.ai ? A.ai.skill : .7; c.sk = sk; c.dm = clamp((sk - .35) / .5, .35, 1); c.err.set(rand(-1, 1), rand(-.6, .6), rand(-1, 1)).multiplyScalar((1 - sk) * 6); }      // AI: 技能越低 持续越短、瞄点误差越大
  c.up.set(0, 1, 0).addScaledVector(w.dir, -w.dir.y); if (c.up.lengthSq() < 1e-4) c.up.set(Math.sin(cam.yaw), 0, Math.cos(cam.yaw)); c.up.normalize();
  A.ctlW = w; A.castT = .35; sfx.xiu();
  if (A.isP) { A.shieldUp = false; A.shieldHeld = A.jadeHeld = A.qiHeld = false; A.q = null; A.ctlK = 1; A.ctlLast = w; castBanner('御剑', 1); }
  return true;
}
function ctlSteer(w, h) {          // 每个子步: 玩家按待转角度(受 turn 限速)转向; AI 朝目标追击曲线转向(同样限速)
  const c = w.ctl, A = w.owner, lim = FABAO.ctrl.turn * h;
  if (A.isP) {
    const m = Math.hypot(c.py, c.pp);
    if (m > 1e-6) {
      const k = Math.min(1, lim / m), dy = c.py * k, dp = c.pp * k; c.py -= dy; c.pp -= dp;
      if (dy) w.dir.applyAxisAngle(c.up, dy);
      if (dp) { _cr.crossVectors(w.dir, c.up).normalize(); w.dir.applyAxisAngle(_cr, dp); c.up.applyAxisAngle(_cr, dp); }
      w.dir.normalize(); c.up.addScaledVector(w.dir, -c.up.dot(w.dir)).normalize();
    }
    if (P.lock && lockValid(P.lock) && cam.mt <= 0 && m < .02) {          // 锁定的软追踪: 鼠标无输入时朝目标偏转(速率 0.45×turn)
      _cdv.subVectors(P.lock.chest, w.pos).normalize(); const ang = w.dir.angleTo(_cdv);
      if (ang > 1e-3) { _cr.crossVectors(w.dir, _cdv).normalize(); const st = Math.min(ang, lim * .45); w.dir.applyAxisAngle(_cr, st); c.up.applyAxisAngle(_cr, st); w.dir.normalize(); c.up.addScaledVector(w.dir, -c.up.dot(w.dir)).normalize(); }
    }
    if (c.up.y > .05 && Math.abs(w.dir.y) < .96) {          // 自动摆正(翻到背面的大回环中不干预)
      _cpr.set(0, 1, 0).addScaledVector(w.dir, -w.dir.y).normalize(); c.up.lerp(_cpr, Math.min(1, 1.6 * h)).addScaledVector(w.dir, 0); c.up.addScaledVector(w.dir, -c.up.dot(w.dir)).normalize();
    }
  } else {
    let t = c.tgt; if (!t || t.dead || t.gone) t = c.tgt = nearestFoe(A, w.pos); if (!t) return;
    _cdv.subVectors(t.chest, w.pos); let dist = _cdv.length(); if (dist < 1e-3) return;
    if (dist > 6) {          // 远处: 技能高 → 绕到目标背侧(避开举盾正面); 技能低 → 瞄点带误差
      if (c.sk >= .75) { if (t.isP) _cpr.set(-Math.sin(cam.yaw), 0, -Math.cos(cam.yaw)); else _cpr.set(Math.sin(t.yaw), 0, Math.cos(t.yaw)); _cdv.addScaledVector(_cpr, -Math.min(6, dist * .3) * (c.sk - .6) * 2.5); }
      else _cdv.addScaledVector(c.err, 1);
      dist = _cdv.length(); if (dist < 1e-3) return;
    }
    _cdv.divideScalar(dist);
    if (dist > 7) { _cr.crossVectors(_cdv, UP); if (_cr.lengthSq() > 1e-6) { _cr.normalize(); _cdv.addScaledVector(_cr, Math.sin(c.t * 4 + c.ph) * Math.min(.45, dist * .02) * (.3 + c.sk)).normalize(); } }      // 远处侧向摆动(技能高摆得更大), 近处纯追击
    const ang = w.dir.angleTo(_cdv); if (ang < 1e-4) return; const lim2 = lim * (.55 + .45 * c.sk);
    _cr.crossVectors(w.dir, _cdv); if (_cr.lengthSq() < 1e-8) _cr.set(-w.dir.z, 0, w.dir.x); _cr.normalize(); w.dir.applyAxisAngle(_cr, Math.min(ang, lim2)).normalize();
  }
}
function ctlTick(w, dt) {          // 每帧一次: 计时 / 法力 / 速度档 / 结束条件
  const A = w.owner, c = w.ctl, C = FABAO.ctrl; if (!c) return;
  if (S.mode !== 'fight' || S.ready > 0 || A.dead || A.gone || w.state !== 'fly' || w.reflected || w.team !== A.team) { ctlStop(w); return; }
  c.t += dt; let want = c.wh || 1, boost = false;
  if (A.isP) {
    if (keys.KeyW) want *= C.fast; else if (keys.KeyS) want *= C.slow;
    boost = !!(keys.ShiftLeft || keys.ShiftRight) && A.ling > 2; if (boost) want *= C.boost;
    const ax = (keys.ArrowLeft ? 1 : 0) - (keys.ArrowRight ? 1 : 0), ay = (keys.ArrowUp ? 1 : 0) - (keys.ArrowDown ? 1 : 0);
    if (ax || ay) { c.py = clamp(c.py + ax * 2.6 * dt, -1.4, 1.4); c.pp = clamp(c.pp + ay * 1.7 * dt, -1.4, 1.4); }
    A.ctlK = c.k; A.ctlBoost = boost;
  }
  c.k = lerp(c.k, want, 1 - Math.exp(-dt * 6)); w.speed = c.base * c.k;
  A.ling -= (C.cost + (boost ? C.boostCost : 0)) * dt; A.manaLock = Math.max(A.manaLock, .12);
  if (A.ling <= 0) { A.ling = 0; ctlStop(w); return; }
  if (c.t >= C.dur * c.dm || (A.isP && !A.lmbDown)) ctlStop(w, true);
}
addEventListener('wheel', e => {          // 御剑中滚轮调速(上滚加速 / 下滚减速)
  const cw = P.ctlW, c = cw && cw.ctl; if (!c) return; const C = FABAO.ctrl;
  c.wh = clamp((c.wh || 1) * (e.deltaY < 0 ? C.wheelStep : 1 / C.wheelStep), C.wheelMin, C.wheelMax);
}, { passive: true, capture: true });
function fireWave(A, point, tgtAct, palm) {      // palm=true: 神通·破雾掌(A.palms 池 + palmCd, 大型剑气类)
  const F = palm ? FABAO.palm : FABAO.wave, list = palm ? A.palms : A.waves;
  if (!(palm ? A.loadout.palm : A.loadout.wave) || (palm ? A.palmCd : A.waveCd) > 0 || A.ling < F.cost || A.dead || A.stagger > 0) return false;
  let w = null; for (let i = 0; i < list.length; i++) if (list[i].state === 'idle') { w = list[i]; break; }
  if (!w) return false;
  A.ling -= F.cost; if (palm) A.palmCd = F.cd; else A.waveCd = F.cd; A.castT = .45; if (A.isP) castBanner(palm ? '破雾掌' : '剑气', 1);
  _tp.copy(point).sub(A.chest); if (_tp.lengthSq() < 1e-4) _tp.set(0, 0, 1); _tp.normalize();
  w.pos.copy(A.chest).addScaledVector(_tp, palm ? 2.8 : 1.4); w.dir.copy(_tp); w.state = 'fly'; w.team = A.team; w.speed = F.speed * A.st.wspd; w.life = 40;
  w.dmg = F.dmg * A.st.pow * A.st.swordK; w.atkPow = A.st.pow * A.st.swordK; w.tgtAct = tgtAct || null; w.steer = A.isP && !senseAim() ? .4 : 1; w.homeT = A.isP && !senseAim() ? .12 : .25; w.hit.clear(); w.age = 0;
  sfx.wave(); if (A.isP) shake(palm ? .4 : .25); burst(w.pos, 0xbff4ff, 14, 8, .4, .6); return true;
}
function raiseGuard(A, kind) {
  if (!A.loadout[LOADKEY[kind]]) return false;
  if (A.shieldCd > 0 || A.dead || A.stagger > 0 || A.ling <= 2 || A.shieldUp || A.def[DEFKEY[kind]].broken) return false;
  A.shieldUp = true; A.shieldT = 0; A.defKind = kind; return true;
}
function blinkActor(A, dir) {           // 乾坤梭: 朝 dir 挪移, 腾空时可沿任意方向(含上下); 带短暂无敌
  if (!A.loadout.blink || A.blinkCd > 0 || A.ling < FABAO.blink.cost || A.dead || A.stagger > 0) return false;
  const maxD = FABAO.blink.dist * Math.sqrt(A.st.spd); let d = 0; const from = A.pos.clone(), test = V3();
  for (let s = 1; s <= maxD; s++) {
    test.copy(from).addScaledVector(dir, s);
    const g = terrainH(test.x, test.z);
    if (A.fly) { if (test.y < Math.max(g, -6) + .25 || test.y > 90) break; } else { if (!QY.walkable(test.x, test.z)) break; if (g - from.y > 3.2) break; }
    let blocked = false; for (const c of QY.colliders) { if (Math.hypot(test.x - c.x, test.z - c.z) < c.r + .45 && test.y < c.y1 && test.y + 1.7 > c.y0) { blocked = true; break; } }
    if (blocked) break; d = s;
  }
  if (d < 1.5) return false;
  A.ling -= FABAO.blink.cost; A.blinkCd = FABAO.blink.cd; A.invuln = Math.max(A.invuln, FABAO.blink.inv);
  for (let k = 0; k <= d; k += .8) emit(from.clone().addScaledVector(dir, k).add(V3(0, 1.1, 0)), 0xbfe8ff, 1.4, .45, ZERO, -2.5);
  A.pos.copy(from).addScaledVector(dir, d); A.pos.y = Math.max(A.pos.y, terrainH(A.pos.x, A.pos.z)); A.vy = Math.max(A.vy, 0);
  if (A.fly) A.vel.set(dir.x * 6, dir.y * 6, dir.z * 6); else { A.vel.x = dir.x * 6; A.vel.z = dir.z * 6; }
  sfx.blink(); if (A.isP) shake(.15); burst(A.chest, 0xbfe8ff, 16, 6, .4, .7); return true;
}
// 通用移动: mv 为期望方向(腾空时含竖直), 惯性、法力消耗、地形/碰撞都在这里, 玩家和 AI 完全一样
const _vv = V3();
function moveActor(A, mv, dashWant, dt) {
  if (airOnly() && !A.dead && !A.cloudBroken) { A.fly = true; A.onGround = false; }
  const moving = mv.lengthSq() > .0001;
  let spd = MISC.BASE_RUN * A.st.spd;
  A.dashing = moving && dashWant && A.ling > 4 && A.stagger <= 0 && A.bind <= 0;         // 举盾时也可以遁
  if (A.dashing) { spd *= 1.7; A.ling -= 5 * dt; }
  if (A.shieldUp) spd *= fabOf(A).slow; if (A.stagger > 0) spd *= .3; if (A.mslow) spd *= .85; if (A.qiConv > 0) spd *= MISC.QI_MOVE; if (A.bind > 0) spd *= FABAO.orb.slow;
  const k = 1 - Math.exp(-dt * (A.onGround ? 10 : A.fly ? 3.6 : 4));        // 有惯性: 起步/收步有缓冲, 腾空更明显
  A.vel.x = lerp(A.vel.x, mv.x * spd, k); A.vel.z = lerp(A.vel.z, mv.z * spd, k); A.vel.y = A.fly ? lerp(A.vel.y, mv.y * spd, k) : 0;
  const nx = A.pos.x + (A.vel.x + A.kb.x) * dt, nz = A.pos.z + (A.vel.z + A.kb.z) * dt;
  if (A.fly) { A.pos.x = nx; A.pos.z = nz; const rr = Math.hypot(nx, nz); if (rr > 118) { A.pos.x *= 118 / rr; A.pos.z *= 118 / rr; } }
  else if (QY.walkable(nx, nz)) { A.pos.x = nx; A.pos.z = nz; } else if (QY.walkable(nx, A.pos.z)) A.pos.x = nx; else if (QY.walkable(A.pos.x, nz)) A.pos.z = nz;
  A.kb.multiplyScalar(Math.exp(-dt * 8));
  pushOut(A.pos, A.hbR + .02);
  const g = terrainH(A.pos.x, A.pos.z);
  if (A.fly) {
    A.pos.y = Math.min(QY.sky ? QY.sky.CEIL : 90, A.pos.y + (A.vel.y + A.kb.y) * dt); A.vy = 0; A.onGround = false;
    const minY = Math.max(g, -6) + .25; if (A.pos.y < minY) { A.pos.y = minY; if (A.vel.y < 0) A.vel.y = 0; }
    if (A.wantLand && !airOnly() && A.pos.y <= g + .3 && g > -2) { A.fly = false; A.onGround = true; }
  } else if (A.pos.y < -9) { A.pos.set(sceneInfo.spawn[0], terrainH(sceneInfo.spawn[0], sceneInfo.spawn[1]), sceneInfo.spawn[1]); A.vy = 0; A.vel.set(0, 0, 0); if (A.isP) floatText(A.chest, '坠崖·回坪', 'hurt'); }
  else if (A.onGround) { if (g < A.pos.y - .7) A.onGround = false; else A.pos.y = g; }
  if (!A.onGround && !A.fly) { A.vy -= 22 * dt; A.pos.y += A.vy * dt; if (A.pos.y <= g && A.vy <= 0) { A.pos.y = g; A.vy = 0; A.onGround = true; } }
  A.hspeed = Math.hypot(A.vel.x, A.vel.y, A.vel.z);
}
// 每帧通用: 碰撞盒、无敌/冷却、法力(腾空/防御持续耗, 回复随修为)、防御法宝修复
const bindGeo = new T.TorusGeometry(.8, .06, 6, 28), dropGeo = new T.SphereGeometry(.11, 6, 5);
function bindFx(A, dt) {          // 束缚: 腰间一圈水环 + 3 颗绕行水滴(懒创建, 非加色)
  let g = A.bindFx;
  if (!g) {
    g = A.bindFx = new T.Group(); const m = new T.MeshBasicMaterial({ color: 0x7cc8ff, transparent: true, opacity: .85, depthWrite: false });
    const r = new T.Mesh(bindGeo, m); r.rotation.x = Math.PI / 2; g.add(r); for (let i = 0; i < 6; i++) g.add(new T.Mesh(dropGeo, m));
    const r2 = new T.Mesh(bindGeo, m); r2.rotation.x = Math.PI / 2; r2.position.y = -.55; g.add(r2); const r3 = new T.Mesh(bindGeo, m); r3.rotation.x = Math.PI / 2; r3.position.y = .55; g.add(r3); scene.add(g);
  }
  g.visible = true; g.position.set(A.pos.x, A.pos.y + .75, A.pos.z); const t = S.time * 2.4;
  for (let i = 1; i < 7; i++) { const a = t + i * 1.05; g.children[i].position.set(Math.cos(a) * .85, Math.sin(t * 1.7 + i) * .7, Math.sin(a) * .85); }
  const pul = 1 + Math.sin(t * 2) * .08; g.children[0].scale.setScalar(pul); g.children[7].scale.setScalar(pul * 1.1); g.children[8].scale.setScalar(pul * .9);
}
function windHurt(A, dt) {          // 高空罡风: 飞得越高掉血越快(玩家与 AI 同样)
  const sk = QY.sky; if (!sk || A.dead || !A.fly) return;
  if (!A.isP && A.pos.y > sk.WARN_Y) { A.pos.y -= 9 * dt; A.vel.y = Math.min(A.vel.y, -2); }     // AI 会避开罡风区
  const r = sk.windRate(A.pos.y); if (!r) return;
  if (A.isP && QY.tune && QY.tune.god) return;
  A.hp -= A.maxHp * r * dt; A.windT = (A.windT || 0) - dt;
  if (A.windT <= 0) { A.windT = .9; floatText(A.chest, '罡风', 'hurt'); if (A.isP) shake(.15); }
  if (A.hp <= 0) { A.hp = 0; if (A.isP) { A.dead = true; S.mode = 'dead'; setTimeout(showDefeat, 900); } else killActor(A); }
}
function updateActorCommon(A, dt) {
  windHurt(A, dt);
  A.hbA.set(A.pos.x, A.pos.y + .12, A.pos.z); A.hbB.set(A.pos.x, A.pos.y + 1.65, A.pos.z); A.chest.set(A.pos.x, A.pos.y + 1.15, A.pos.z);
  if (A.dead) { if (A.bindFx) A.bindFx.visible = false; return; }
  A.beamCd = Math.max(0, A.beamCd - dt); A.palmCd = Math.max(0, A.palmCd - dt);
  if (A.bind > 0) { A.bind -= dt; bindFx(A, dt); } else if (A.bindFx && A.bindFx.visible) A.bindFx.visible = false;
  A.mistCd = Math.max(0, A.mistCd - dt); A.invuln = Math.max(0, A.invuln - dt); A.shieldCd = Math.max(0, A.shieldCd - dt); A.waveCd = Math.max(0, A.waveCd - dt);
  A.blinkCd = Math.max(0, A.blinkCd - dt); A.swordCd = Math.max(0, A.swordCd - dt); A.castT = Math.max(0, A.castT - dt);
  qiTick(A, dt); A.recallSlow = Math.max(0, A.recallSlow - dt); A.stagger = Math.max(0, A.stagger - dt); A.grace = Math.max(0, A.grace - dt); A.meleeCd = Math.max(0, A.meleeCd - dt);
  if (A.slashT > 0) { A.slashT -= dt; if (!A.slashHit && A.slashMax - A.slashT >= A.slashMax * .4) { A.slashHit = true; meleeResolve(A); } if (A.stagger > 0) A.slashT = 0; }
  if (A.shieldUp) { A.shieldT += dt; A.ling -= fabOf(A).hold * costK(durQ(defObj(A))) * dt; if (A.ling <= 0) { A.ling = 0; shieldBreak(A); } }   // 举盾本身耗得很少
  const D = A.def; for (const o of [D.shield, D.jade, D.qi]) if (!(A.shieldUp && defObj(A) === o)) durTick(o, dt);
  A.manaLock = Math.max(0, A.manaLock - dt); const air = airOnly();
  if (A.fly && !air && FABAO.cloudride.drain) A.ling -= FABAO.cloudride.drain * (A.hspeed > 1.5 ? 1 : .4) * dt;      // 腾云聚成后默认不再耗法力(drain 可在开发面板调)
  if (A.ling <= 0) { A.ling = 0; if (!A.dry) { A.dry = true; A.manaLock = 1.5; if (A.isP) floatText(A.chest, '法力枯竭', 'hurt'); } } else if (A.manaLock <= 0) A.dry = false;
  if (!A.dashing && A.manaLock <= 0) A.ling = Math.min(A.maxLing, A.ling + A.maxLing * .04 * (A.fly && !air ? .5 : 1) * (A.shieldUp ? .5 : 1) * dt);   // 回复: 地面 4%/秒, 腾空 2%/秒, 举盾减半; 枯竭后停滞 1.5 秒
  A.ling = Math.min(A.maxLing, A.ling);
  if (A.mheal && A.hp < A.maxHp) A.hp = Math.min(A.maxHp, A.hp + A.maxHp * .01 * dt);      // 雾都心法·控水: 自己的云里每秒回 1% 气血
}

/* ================= 玩家 ================= */
function aimDir() { const cp = Math.cos(cam.pitch); return V3(-Math.sin(cam.yaw) * cp, Math.sin(cam.pitch), -Math.cos(cam.yaw) * cp); }
const senseAim = () => S.assist && !P.dis;      // 神识开启且未被扰乱/遮蔽: 才有小幅辅助瞄准(锁定圆锥更宽、飞剑追踪更久更灵)
/* ================= 中键锁定(需神识) =================
 * MMB: 锁定准星附近最近的可感知敌人; 再按: 准星对着另一个敌人则换锁, 否则解除。普通发剑/剑气/破雾/掌以其为目标(带提前量); 镜头轻柔辅助(鼠标优先);
 * 御剑中给剑轻微追踪偏置(鼠标优先)并显示方向箭头/距离。神识关闭/被扰/目标不可感知/法力枯竭/目标死亡隐藏/超 60 米/战斗结束 → 脱锁。 */
const LOCK_R = 60;
const lockValid = B => !!B && !B.dead && !B.gone && !B.hid && B.team !== P.team && S.mode === 'fight' && !P.dead && S.assist && !P.dis && senseOK(P, B) && P.ling > 0 && !P.dry && B.chest.distanceToSquared(P.chest) < LOCK_R * LOCK_R;
function lockDrop(msg) { if (P.lock && msg) floatText(P.chest, '脱锁', 'hurt'); P.lock = null; }
function lockPick() {          // 准星(镜头中心)附近最近的敌人: 锥 .6 弧度
  const f = aimDir(), o = camera.position; let best = null, ba = .6;
  for (let i = 0; i < ACTORS.length; i++) { const B = ACTORS[i]; if (B.team === P.team || !lockValid(B)) continue; _tv.subVectors(B.chest, o).normalize(); const a = _tv.angleTo(f); if (a < ba) { ba = a; best = B; } }
  return best;
}
function lockPress() {
  if (S.mode !== 'fight' || P.dead || S.ready > 0) return;
  if (!S.assist || P.dis || !gongfaLv(P, 'guanwei')) { hint('需开启神识（G）才能锁定', 2.5); return; }
  const b = lockPick();
  if (P.lock) { if (b && b !== P.lock) P.lock = b; else P.lock = null; } else if (b) P.lock = b; else hint('准星附近没有可锁定的敌人', 2);
}
function updateLock(real) {          // 每帧: 有效性 + 镜头辅助 + 标记
  const el = $('lockmk');
  if (P.lock && !lockValid(P.lock)) { lockDrop(true); }
  if (!P.lock) { if (hudCache.lk !== 0) { hudCache.lk = 0; el.style.display = 'none'; } return; }
  const B = P.lock;
  if (cam.mt > 0) cam.mt -= real;
  if (!P.ctlW && S.mode === 'fight') {          // 镜头轻柔跟随(鼠标刚动过则几乎不拉)
    _tv.set(P.pos.x, P.pos.y + 1.55, P.pos.z); _lk.subVectors(B.chest, _tv); const h = Math.hypot(_lk.x, _lk.z);
    const yt = Math.atan2(-_lk.x, -_lk.z), pt = Math.atan2(_lk.y, h), k = 1 - Math.exp(-real * (cam.mt > 0 ? .5 : 2.2));
    let dy = yt - cam.yaw; dy = Math.atan2(Math.sin(dy), Math.cos(dy)); cam.yaw += dy * k; cam.pitch = clamp(cam.pitch + (pt - cam.pitch) * k, -1.15, 1.2);
  }
  const v = _tv.copy(B.chest).project(camera); let x = v.x, y = v.y; const behind = v.z > 1; if (behind) { x = -x * 1000; y = -y * 1000; }
  const m = Math.max(Math.abs(x) / .9, Math.abs(y) / .82), off = behind || m > 1; if (m > 1) { x /= m; y /= m; }
  const px = Math.round((x * .5 + .5) * innerWidth), py = Math.round((-y * .5 + .5) * innerHeight), d = Math.round(B.chest.distanceTo(P.chest));
  const key = px + ',' + py + ',' + d + ',' + off + ',' + !!P.ctlW; if (hudCache.lkk !== key) {
    hudCache.lkk = key; el.style.left = px + 'px'; el.style.top = py + 'px'; el.className = (off ? 'off' : '') + (P.ctlW ? ' red' : ''); $('lkd').textContent = d + ' 米';
    if (off) $('lka').style.transform = 'rotate(' + Math.round(Math.atan2(x, y) * 57.3) + 'deg)';
  }
  if (hudCache.lk !== 1) { hudCache.lk = 1; el.style.display = 'block'; }
}
const _lk = V3();
function aimPoint() {                          // 准星对准敌人(14° 内)则锁定其胸口, 否则打向 40 米外
  const f = aimDir(), o = camera.position;
  if (P.lock && lockValid(P.lock)) { const B = P.lock, t = o.distanceTo(B.chest) / 40 * .5; return { p: B.chest.clone().addScaledVector(B.vel, t), act: B }; }      // 中键锁定: 以其为目标(带提前量)
  let best = null, ba = senseAim() ? GONGFA.guanwei.aim(gongfaLv(P, 'guanwei') || 1) : .09;
  for (let i = 0; i < ACTORS.length; i++) { const B = ACTORS[i]; if (B.dead || B.team === P.team || B.hid) continue; _tv.subVectors(B.chest, o); const dist = _tv.length(); if (dist > 50) continue; const ang = _tv.normalize().angleTo(f); if (ang < ba) { ba = ang; best = B; } }
  if (best) return { p: best.chest, act: best };
  return { p: o.clone().addScaledVector(f, 40), act: null };
}
function pressAct(act) {
  if (S.mode !== 'fight' || S.ready > 0 || P.dead || P.ctlW) return;      // 御剑中: 不能举盾/再发剑
  if (act === 'sword' && atkList(P).every(s => s.state !== 'orbit' || s.broken)) return;
  if (act === 'wave' && (P.waveCd > 0 || P.ling < 30)) return;
  if (act === 'shield' && !P.shieldUp && P.slashT <= 0 && meleeTarget(P, MISC.MELEE_RANGE)) { meleeSlash(P); return; }      // 右键近身: 斩而非举盾
  if ((act === 'shield' || act === 'jade' || act === 'qi') && (P.shieldCd > 0 || P.shieldUp)) return;
  let th = null; if (S.assist) for (let i = 0; i < P.nThr; i++) { const t = P.threats[i]; if (!t.blind && t.eta > .34 && t.eta < 1.6) { th = t; break; } }
  if (th) { P.q = { act, tw: th.w, t: 1.8 }; return; }     // 神识辅助: 先记下, 到最佳时机再出手
  runAct(act, null);
}
function runAct(act, tw) {
  if (act === 'sword') { const th = tw ? P.threats.find(t => t.w === tw) : P.threats.find(t => !t.blind && t.w.kind === 'sword' && t.eta < 1.3); if (th) fireSword(P, null, null, th.w); else { const ap = aimPoint(); fireSword(P, ap.p, ap.act, null); } }
  else if (act === 'wave') { const ap = aimPoint(); fireWave(P, ap.p, ap.act); }
  else if (act === 'shield') { if (P.shieldHeld) raiseGuard(P, 'sword'); }
  else if (act === 'jade') { if (P.jadeHeld) raiseGuard(P, 'jade'); }
  else if (act === 'qi') { if (P.qiHeld) raiseGuard(P, 'qi'); }
}
function updateQueue(dt) {
  const q = P.q; if (!q) return;
  q.t -= dt;
  const th = P.threats.find(t => t.w === q.tw);
  if (q.t <= 0 || !th || th.blind || (q.act === 'shield' && !P.shieldHeld) || (q.act === 'jade' && !P.jadeHeld) || (q.act === 'qi' && !P.qiHeld)) { P.q = null; return; }
  let trig = q.act === 'qi' ? .12 : q.act === 'jade' ? .15 : .22;
  if (q.act === 'sword' || q.act === 'wave') trig = .2 + th.dist / ((q.act === 'sword' ? 40 : 34) + q.tw.speed) * .55;
  if (th.eta <= trig) { P.q = null; runAct(q.act, q.tw); }
}
function townMove(dt) {          // 城内模式(journey.js): 只许步行 + Shift 遁, 无战斗/腾空/法力消耗; 零分配
  P.fly = false; P.shieldUp = false; P.ling = P.maxLing; P.hp = P.maxHp; const mv = P.mv.set(0, 0, 0);
  const sy = Math.sin(cam.yaw), cy = Math.cos(cam.yaw);
  if (keys.KeyW) { mv.x -= sy; mv.z -= cy; } if (keys.KeyS) { mv.x += sy; mv.z += cy; } if (keys.KeyD) { mv.x += cy; mv.z -= sy; } if (keys.KeyA) { mv.x -= cy; mv.z += sy; }
  if (mv.lengthSq() > 0) mv.normalize();
  P.wantLand = false; moveActor(P, mv, keys.ShiftLeft || keys.ShiftRight, dt);
}
function updatePlayer(dt) {
  updateActorCommon(P, dt);
  if (S.mode === 'town') return townMove(dt);
  if (S.mode !== 'fight' || P.dead) return;
  P.jumpBuf = Math.max(0, P.jumpBuf - dt);
  if (S.ready > 0) return;
  if (keys.Digit3) qiChannel(P, dt);      // 按住 3: 法力→护体真气
  if (P.lmbDown && !P.lmbHandled && !P.ctlW) { P.lmbT += dt; if (P.lmbT >= FABAO.ctrl.hold) { P.lmbHandled = true; ctlStart(P); } }      // 按住左键 ≥ hold 秒: 进入御剑(点按仍是普通发剑, 在松开时发)
  if (P.ctlW) {          // 御剑中: 身体定住(仍可被击中), 不能举盾/近身斩/移动
    P.shieldHeld = P.jadeHeld = P.qiHeld = false; P.q = null; P.dashing = false; if (P.shieldUp) { P.shieldUp = false; P.shieldCd = GUARD_CD; }
    moveActor(P, P.mv.set(0, 0, 0), false, dt); return;
  }
  // 防御法宝按住期间升起
  if (P.shieldHeld && P.slashT <= 0 && !(P.shieldUp && P.nThr && P.threats[0].eta < .5) && meleeTarget(P, MISC.MELEE_RANGE)) meleeSlash(P);      // 右键: 敌人在近身范围内 → 近身斩(按住自动连斩, 受冷却限制); 来剑将至时已举着的盾不放
  else if (P.shieldHeld && !P.shieldUp && P.shieldCd <= 0 && !P.q && P.slashT <= 0) raiseGuard(P, 'sword');      // 否则举起随身剑格挡
  else if (P.jadeHeld && !P.shieldUp && P.shieldCd <= 0 && !P.q) raiseGuard(P, 'jade');
  else if (P.qiHeld && !P.shieldUp && P.shieldCd <= 0 && !P.q) raiseGuard(P, 'qi');
  if (P.shieldUp && !(P.defKind === 'jade' ? P.jadeHeld : P.defKind === 'qi' ? P.qiHeld : P.shieldHeld)) { P.shieldUp = false; P.shieldCd = GUARD_CD; }
  if (S.assist) { P.ling -= 1.2 * dt; if (P.ling <= 0) { P.ling = 0; S.assist = false; P.q = null; floatText(P.chest, '神识涣散', 'hurt'); } }   // 神识持续耗法力
  // 移动输入
  const f = V3(-Math.sin(cam.yaw), 0, -Math.cos(cam.yaw)), r = V3(Math.cos(cam.yaw), 0, -Math.sin(cam.yaw));
  const fa = P.fly ? aimDir() : f;
  const mv = P.mv.set(0, 0, 0); if (keys.KeyW) mv.add(fa); if (keys.KeyS) mv.sub(fa); if (keys.KeyD) mv.add(r); if (keys.KeyA) mv.sub(r);
  if (P.fly) { if (keys.Space) mv.y += 1; if (keys.KeyC) mv.y -= 1; }
  if (mv.lengthSq() > 0) mv.normalize();
  P.wantLand = !!keys.KeyC;
  // 起跳
  if (P.onGround && P.jumpBuf > 0 && !P.fly) { P.vy = 7.6 * (1 + .1 * P.realm); P.onGround = false; P.jumpBuf = 0; }
  moveActor(P, mv, keys.ShiftLeft || keys.ShiftRight, dt);
  updateQueue(dt);
  if (P.dashing && Math.random() < .5) emit(P.pos.clone().add(V3(rand(-.3, .3), .2, rand(-.3, .3))), 0xdff0ff, 1.1, .5, V3(0, .6, 0), -1.5);
}

/* ---- 角色外观(玩家与敌人共用) ---- */
const _bE = new T.Euler(); const _f1 = V3(), _f2 = V3(), _f3 = V3(), _f4 = V3(), _f5 = V3(), _f6 = V3();
let _crGeo = null;
function slashTrail(A, u) {          // 月牙形挥剑残影: 每个角色一块共享几何体的半透明薄片(非加色), 只在挥剑期间显示
  if (!_crGeo) {
    const n = 14, pos = [], idx = [], half = MISC.MELEE_CONE * .5 * Math.PI / 180, R0 = 2.05;
    for (let i = 0; i <= n; i++) { const t = i / n, ph = (t * 2 - 1) * half, rin = R0 - .75 * Math.sin(Math.PI * t) - .02; pos.push(Math.sin(ph) * R0, 0, Math.cos(ph) * R0, Math.sin(ph) * rin, 0, Math.cos(ph) * rin); if (i < n) { const k = i * 2; idx.push(k, k + 1, k + 2, k + 1, k + 3, k + 2); } }
    _crGeo = new T.BufferGeometry(); _crGeo.setAttribute('position', new T.Float32BufferAttribute(pos, 3)); _crGeo.setIndex(idx);
  }
  let m = A.slashFx;
  if (!m) { m = A.slashFx = new T.Mesh(_crGeo, new T.MeshBasicMaterial({ color: A.team === 'p' ? 0xdff6ff : 0xffd8c8, transparent: true, opacity: 0, depthWrite: false, side: T.DoubleSide })); m.renderOrder = 4; m.visible = false; scene.add(m); }
  m.visible = u < 1 && !A.dead && !A.hid;
  if (m.visible) { m.position.set(A.pos.x, A.pos.y + 1.15, A.pos.z); m.rotation.y = A.slashYaw; m.material.opacity = .6 * Math.sin(Math.PI * clamp(u * 1.15, 0, 1)); m.scale.setScalar(.9 + .15 * u); }
}
function updateGuardVisual(A, dt, aim, fwd) {
  const D = A.def, sh = D.shield, jd = D.jade, qi = D.qi;
  const f = _f1.copy(aim); f.y *= .7; f.normalize();
  const rgt = _f2.set(-fwd.z, 0, fwd.x);
  sh.k = lerp(sh.k, A.shieldUp && A.defKind === 'sword' ? 1 : 0, 1 - Math.exp(-dt * 20));
  const raise = _f3.copy(A.pos); raise.y += 1.2; raise.addScaledVector(f, 1.35);
  const back = _f4.set(0, 1.05, -.32);   // 背剑: 在骨架根局部系(含腾空前倾/侧倾)里取背部点, 再转到世界
  _bE.set(A.rig.lean.x, A.yaw, A.rig.lean.z, 'YXZ'); back.applyEuler(_bE); back.x += A.pos.x; back.y += A.pos.y + (A.fly && !A.dead ? .1 : 0); back.z += A.pos.z;
  sh.C.lerpVectors(back, raise, sh.k);
  sh.bd.copy(rgt).addScaledVector(UP, .3).normalize();
  const carry = _f5.copy(UP).addScaledVector(rgt, .5).addScaledVector(fwd, -.3).normalize().applyEuler(_bE);
  const dirNow = _f6.lerpVectors(carry, sh.bd, sh.k).normalize();
  const slashing = A.slashT > 0;
  if (slashing) {          // 近身斩: 随身剑在身前水平扫过 ±MELEE_CONE/2 的弧(缓入缓出), 剑尖向外微下压
    const u = 1 - A.slashT / A.slashMax, e = u * u * (3 - 2 * u), ang = A.slashYaw + lerp(1, -1, e) * MISC.MELEE_CONE * .5 * Math.PI / 180;
    dirNow.set(Math.sin(ang), -.12 + .2 * Math.sin(Math.PI * u), Math.cos(ang)).normalize(); sh.k = 1;
    sh.C.set(A.pos.x + dirNow.x * 1.0, A.pos.y + 1.2 + dirNow.y * 1.0, A.pos.z + dirNow.z * 1.0); slashTrail(A, u);
  } else if (A.slashFx && A.slashFx.visible) A.slashFx.visible = false;
  sh.g.position.copy(sh.C); sh.g.visible = !A.dead && !A.hid && !A.gone && (!(A.isP && cam.fp) || A.shieldUp || slashing);
  sh.sword.quaternion.setFromUnitVectors(Z_AXIS, dirNow);
  sh.wire.quaternion.setFromUnitVectors(_f4.set(1, 0, 0), sh.bd);
  sh.a.copy(sh.C).addScaledVector(sh.bd, -sh.hl); sh.b.copy(sh.C).addScaledVector(sh.bd, sh.hl);
  const isJade = A.shieldUp && A.defKind === 'jade', isSword = A.shieldUp && A.defKind === 'sword', hot = A.shieldUp && A.shieldT < winOf(A);
  sh.sword.userData.mat.emissiveIntensity = hot ? 1.2 : (isSword ? .6 : .2);
  sh.wire.visible = S.showHit && isSword;
  jd.k = lerp(jd.k, isJade ? 1 : 0, 1 - Math.exp(-dt * 20));
  jd.g.visible = jd.k > .05 && !A.dead && !A.hid && !A.gone; jd.g.scale.setScalar(.2 + .8 * jd.k);
  jd.f.copy(f); jd.rg.crossVectors(UP, f).normalize(); jd.up2.crossVectors(f, jd.rg);
  jd.C.copy(A.pos); jd.C.y += 1.2; jd.C.addScaledVector(f, 1.5);
  jd.g.position.copy(jd.C); jd.g.quaternion.setFromUnitVectors(Z_AXIS, f);
  jd.disc.material.opacity = hot && isJade ? .8 : .5; jd.disc.material.emissiveIntensity = hot && isJade ? 1.2 : .35;
  jd.wire.visible = S.showHit && isJade;
  if (A.loadout.qi && !qi.m) ensureQi(A);
  if (qi.m) {                                // 黑煞真气: 升起时淡入、放下淡出; 被击中瞬亮 0.2 秒
    qi.k = lerp(qi.k, A.shieldUp && A.defKind === 'qi' ? 1 : 0, 1 - Math.exp(-dt * (A.shieldUp ? 12 : 7))); qi.pulse = Math.max(0, qi.pulse - dt);
    qi.g.visible = qi.k > .03 && !A.dead && !A.hid && !A.gone && !(A.isP && cam.fp);
    if (qi.g.visible) { qi.g.position.copy(A.chest); qi.m.userData.update(S.time); qi.m.userData.setFade(qi.k * (A.isP ? clamp((camera.position.distanceTo(A.chest) - 1.2) / 2.2, .2, 1) : 1));   // 玩家自己的罡气: 镜头贴近时变淡, 不遮视线
      qi.m.userData.setPulse(clamp(qi.pulse / .2, 0, 1) * (hot ? 1 : .8)); const wr = qi.m.userData.wire; if (wr) wr.visible = S.showHit; }
  }
  A.wire.visible = S.showHit && !A.dead; A.wire.position.set(A.pos.x, A.pos.y + .9, A.pos.z);
}
function rigDue(A, dt) {      // 远处(>40)非玩家角色骨架每3帧更新一次(累积dt)
  A._rdt = dt + (A._ra || 0);
  if (!A.isP && camera.position.distanceToSquared(A.pos) > 1600 && (A._rn = ((A._rn | 0) + 1) % 3) !== 0) { A._ra = A._rdt; return false; }
  A._ra = 0; return true;
}
function updateRigVisual(A, dt, fwd, aimPitch) {
  const hov = A.fly && !A.dead;
  A.rig.root.position.set(A.pos.x, A.pos.y + (hov ? .1 : 0), A.pos.z); A.rig.root.rotation.y = A.yaw;
  const maxS = MISC.BASE_RUN * A.st.spd * 1.7;      // 惯性倾斜: 腾空时随运动方向前倾/侧倾, 地面疾行微微前倾(骨架里做弹簧平滑)
  const vf = fwd.x * A.vel.x + fwd.z * A.vel.z, vr = -fwd.z * A.vel.x + fwd.x * A.vel.z;
  const leanX = clamp(vf / maxS, -1, 1) * (A.fly ? .55 : .12), leanZ = clamp(vr / maxS, -1, 1) * (A.fly ? .5 : .1);
  if (rigDue(A, dt)) A.rig.update(A._rdt, { speed: A.hspeed, dash: A.dashing ? 1 : 0, shield: A.shieldUp ? 1 : 0, cast: A.castT > 0 ? 1 : 0, air: !A.onGround && !A.fly, ride: hov, leanX, leanZ, aimPitch, stun: A.stagger > 0, dead: A.dead, glow: A.isP ? (S.mode === 'fight' ? .4 : .15) : .3 });
  if (A.ride) {
    A.ride.visible = hov && !(A.isP && cam.fp);
    if (A.ride.visible) {
      A.ride.position.set(A.pos.x, A.pos.y + .05, A.pos.z); A.ride.rotation.order = 'YXZ'; A.ride.rotation.y = A.yaw;
      A.ride.rotation.x = A.rig.lean.x * .5; A.ride.rotation.z = A.rig.lean.z * .5; animCloud(A.ride, S.time, A.hspeed);
      if (A.hspeed > 2 && Math.random() < .3) emit(_tv.set(A.pos.x + rand(-.4, .4), A.pos.y - .1, A.pos.z + rand(-.4, .4)), 0xffffff, .55, .6, ZERO, .3);
    }
  }
}
function updatePlayerVisual(dt) {
  P.yaw = angLerp(P.yaw, cam.yaw + Math.PI, 1 - Math.exp(-dt * 16));
  if (S.mode === 'title') P.pos.y = terrainH(P.pos.x, P.pos.z);
  _fw.set(Math.sin(P.yaw), 0, Math.cos(P.yaw));
  updateRigVisual(P, dt, _fw, cam.pitch);
  P.rig.root.visible = !cam.fp && !(P.invuln > 0 && P.invuln < .8 && Math.floor(S.time * 26) % 2 === 0);
  pLight.position.set(P.pos.x, P.pos.y + 2.2, P.pos.z);
  updateGuardVisual(P, dt, aimDir(), _fw);
}

/* ================= 敌人 / AI =================
 * AI 与玩家共用 moveActor / fireSword / fireWave / raiseGuard / blinkActor / castMist 及同一套法力、耐久、伤害公式,
 * 区别只在"怎么决策": 有反应时间(skill 越低越慢、时机越不准), 不会读玩家的输入, 看不见(云雾)就找不到目标。
 * 敌我"特色"只是 loadout / 功法 / AI 参数(prefer 偏好目标, want 间距, aggr 进攻欲, cover 掩护, mistUse 用聚云)的不同搭配。 */
const aiDef = () => ({ skill: .7, sense: false, canFly: false, want: 10, atkMin: 1.8, atkMax: 3.2, aggr: 1, waveP: .15, defP: 1, prefer: null, cover: false, mistUse: false,
  strafe: 1, strafeT: 1, dy: 0, atkT: 2, burstN: 0, burstT: 0, seen: new Map(), guardUntil: 0, wantFly: false, mistT: 5, coverT: 1, coverMistT: 0, lastPos: V3(), hasLast: false, lostT: 0 });
function spawnEnemy(kind, realm, stage, at) {
  const boss = kind === 'zhaoling';
  const rig = boss ? QY.makeRig({ robe: 0x56203a, trim: 0xd8a848, hair: 0x101010, crown: true, cape: 0x2a1020, scale: 1.08, glow: 0xff9a8a, boots: 0x1a1a20 })
    : QY.makeRig({ robe: 0xb08050, trim: 0xb83a30, hair: 0x8a6038, skin: 0xb98a58, boots: 0x5a3c24, puppet: true, glow: 0xffd890 });
  scene.add(rig.root); if (STY) STY.apply(rig.root, { kind: 'char' });
  const e = makeActor({
    kind, name: boss ? '赵凌' : '试炼木傀儡', realm, stage, team: 'e', hbR: .5,
    rig, ride: makeCloud(boss ? 0x7a3a4e : 0xcdb28a, boss ? 0x4a1a2a : 0x6a5030),
    // 法宝位与主角完全一致(赵凌满配; 教学傀儡只带 2 把飞剑和随身剑); 赵凌修有青云心法二层 —— 这些主角都能得到
    gongfa: boss ? [{ id: 'qingyun', lv: 2 }] : [],
    loadout: boss ? { swords: SLOTS.sword, guard: true, jade: true, blink: true, wave: true } : { swords: 2, guard: true, jade: false, blink: false, wave: false },
    ai: Object.assign(aiDef(), {
      skill: boss ? .75 : .1, sense: boss, canFly: boss && REALMS[realm].fly, want: boss ? 9 : 11, atkMin: boss ? 1.5 : 2.4, atkMax: boss ? 3.0 : 3.6, waveP: boss ? .18 : 0, defP: boss ? 1 : .1, wantFly: boss,
    }),
  });
  e.pos.copy(at); e.pos.y = terrainH(at.x, at.z); e.phase2 = false;
  if (airOnly()) { e.fly = true; e.onGround = false; e.pos.y += 6; e.ai.canFly = true; }
  S.enemy = e; return e;
}
/* 通用生成(群战): d = {kind,name,team,realm,stage,gongfa,loadout,ai,look,evil,x,y,z,fly} */
function spawnUnit(d) {
  const rig = QY.makeRig(d.look); scene.add(rig.root); if (STY) STY.apply(rig.root, { kind: 'char' });
  const ev = d.team === 'e';
  const e = makeActor({
    kind: d.kind, name: d.name, team: d.team, realm: d.realm, stage: d.stage, hbR: .5, evil: !!d.evil, rig,
    ride: ev ? makeCloud(0x6a5a78, 0x2a1a3a) : makeCloud(0xf6fbff, 0xbfe6ff),
    gongfa: d.gongfa || [], loadout: d.loadout, ai: Object.assign(aiDef(), d.ai),
  });
  e.pos.set(d.x, d.y, d.z); e.yaw = Math.PI;
  if ((d.fly || airOnly()) && REALMS[e.realm].fly) { e.fly = true; e.onGround = false; e.vel.y = 0; }
  e.rig.root.visible = true; e.rig.root.scale.setScalar(d.look.scale || 1);
  return e;
}
/* 第二章·云海群战阵容: 林霜(同伴) vs 魇雾真人; 陆沉 vs 血影 + 鬼手 */
function cloudRoster() {
  const [sx, sz] = sceneInfo.spawn;
  const spot = (x, z) => { for (let t = 0; t <= 1.001; t += .08) { const px = lerp(x, sx, t), pz = lerp(z, sz, t); if (QY.walkable(px, pz)) return [px, pz]; } return [sx, sz - 6]; };
  const at = (x, z, up) => { if (airOnly()) return { x, z, y: Math.max(terrainH(x, z), -6) + up }; const [px, pz] = spot(x, z); return { x: px, z: pz, y: Math.max(terrainH(px, pz), -6) + up }; };
  const full = { swords: 3, guard: true, jade: true, blink: true, wave: true, mist: true }, evilFull = Object.assign({}, full, { jade: false, qi: true });   // 邪修: 随身剑 + 黑煞真气
  const ao = airOnly(), L = at(sx + 3.5, sz - .5, ao ? 8 : 0), B = at(sx - 3, sz - 27, ao ? 14 : 8), X = at(sx + 7, sz - 19, ao ? 6 : 0), G = at(sx - 8, sz - 22, ao ? 11 : 3);
  return [
    Object.assign({ kind: 'lin', name: '林霜', team: 'p', realm: 2, stage: 1, gongfa: [{ id: 'qingyun', lv: 3 }, { id: 'duanti', lv: 2 }, { id: 'juyun', lv: 2 }], loadout: full, fly: true,
      look: { robe: 0xf4f7fb, trim: 0x4aa3c8, hair: 0x14161e, scale: .97, glow: 0x9fe8ff, female: true, longHair: true, ribbon: true },
      ai: { skill: .9, sense: true, canFly: true, want: 12, atkMin: 1.3, atkMax: 2.5, aggr: 1.1, waveP: .22, defP: 1, prefer: 'yanwu', cover: true } }, L),
    Object.assign({ kind: 'yanwu', name: '魇雾真人', team: 'e', realm: 2, stage: 3, gongfa: [{ id: 'wudu', lv: 2 }], loadout: Object.assign({}, evilFull, { swords: 0, orb: 2, wave: false, pofog: 2 }), fly: true, evil: true,
      look: { robe: 0x2a1838, trim: 0x8a3aa8, hair: 0x101010, scale: 1.05, cape: 0x1a0f26, glow: 0xb070ff, boots: 0x1a1a20, evil: 'mist', mask: true },
      ai: { skill: .9, sense: true, canFly: true, want: 14, atkMin: 1.4, atkMax: 2.8, waveP: 0, beamP: .55, defP: 1, prefer: 'lin', mistUse: true } }, B),
    Object.assign({ kind: 'xueying', name: '血影', team: 'e', realm: 1, stage: 3, gongfa: [{ id: 'xuesha', lv: 1 }, { id: 'wudu', lv: 1 }], loadout: { swords: 0, orb: 2, pofog: 2, guard: true, jade: false, qi: true, blink: false, wave: false, mist: false }, evil: true,
      look: { robe: 0x5a1218, trim: 0x2a2a30, hair: 0x401010, scale: 1.12, cape: 0x3a0a0e, glow: 0xff5040, boots: 0x201010, evil: 'blood', heavy: true },
      ai: { skill: .7, sense: true, canFly: false, want: 5, atkMin: 1.8, atkMax: 3.2, aggr: 1.1, waveP: 0, beamP: .7, defP: .7, prefer: 'player' } }, X),
    Object.assign({ kind: 'guishou', name: '鬼手', team: 'e', realm: 1, stage: 2, gongfa: [{ id: 'wudu', lv: 1 }], loadout: { swords: 0, orb: 2, palm: true, guard: false, jade: false, qi: true, blink: false, wave: false, mist: false }, fly: true, evil: true,
      look: { robe: 0x35203f, trim: 0x9a2030, hair: 0xcfcfd8, scale: .98, glow: 0xff8060, boots: 0x1a1a20, evil: 'ghost', hunch: true },
      ai: { skill: .65, sense: false, canFly: true, want: 12, atkMin: 1.2, atkMax: 2.4, waveP: 0, palmP: .5, defP: .6, prefer: 'player' } }, G),
  ];
}
function killWeapons(A) {
  scene.remove(A.rig.root); if (A.qiFx) scene.remove(A.qiFx); if (A.ride) scene.remove(A.ride); scene.remove(A.wire); if (A.bindFx) scene.remove(A.bindFx); scene.remove(A.def.shield.g); scene.remove(A.def.jade.g); scene.remove(A.def.qi.g); if (A.slashFx) scene.remove(A.slashFx);
  for (let k = WEAPONS.length - 1; k >= 0; k--) if (WEAPONS[k].owner === A) { scene.remove(WEAPONS[k].mesh); WEAPONS.splice(k, 1); }
}
function removeEnemies() {
  for (let i = ACTORS.length - 1; i >= 1; i--) { killWeapons(ACTORS[i]); ACTORS.splice(i, 1); }
  S.enemy = null; S.group = false; S.hasFoes = false; S.eAlive = 0; clearMists(); P.mist = null; P.dis = false;
}
function goneActor(A) {          // 战后/对白时整体隐去(武器收为闲置)
  A.gone = true; A.shieldUp = false; A.slashT = 0; if (A.slashFx) A.slashFx.visible = false; if (A.bindFx) A.bindFx.visible = false;
  for (const w of WEAPONS) if (w.owner === A) { w.state = 'idle'; w.mesh.visible = false; }
}
const _ad = V3(), _lead = V3(), _perp = V3(), _gw = V3();
function pickTarget(A) {
  const pref = A.ai.prefer; let best = null, bs = 1e12;
  for (let i = 0; i < ACTORS.length; i++) {
    const B = ACTORS[i]; if (B.dead || B.gone || B.team === A.team || !canSee(A, B)) continue;
    let s = B.chest.distanceTo(A.chest);
    if (pref && B.kind === pref) s *= .45; if (B === A.target) s *= .8;      // 偏好目标 + 滞回(不来回切换)
    if (s < bs) { bs = s; best = B; }
  }
  return best;
}
/* ---- AI 防御(与玩家同一套防御法宝/冷却; 只是"决策"由 AI 做) ---- */
const _dv1 = V3(), _dv2 = V3();
const defReady = (A, kind, w) => {            // 该防御法宝已装备、未损毁, 且法力够一次格挡
  if (!A.loadout[LOADKEY[kind]]) return false; const o = A.def[DEFKEY[kind]]; if (o.broken) return false;
  return A.ling > w.dmg * FABAO[FABKEY[kind]].blockK * costK(durQ(o)) + 3;
};
function pickDefense(A, th, nClose, allowSword) {      // 随身剑独有精防/反震且挡剑损敌法宝 → 对付单把飞剑(技能够)优先用它; 剑气/破雾掌(重击要减伤)、多把齐至、侧后来袭 → 玉盾/黑煞真气(稳挡·全向)
  const w = th.w; _dv1.subVectors(w.pos, A.chest); _dv2.set(Math.sin(A.yaw), 0, Math.cos(A.yaw));
  const front = _dv1.angleTo(_dv2) < .87 && nClose < 2, sk = A.ai ? A.ai.skill : .7;
  const order = w.kind === 'wave' ? ['jade', 'qi', 'sword'] : front && sk >= .4 ? ['sword', 'jade', 'qi'] : front ? ['jade', 'sword', 'qi'] : ['qi', 'jade', 'sword'];
  for (const k of order) { if (k === 'sword' && !allowSword) continue; if (defReady(A, k, w)) return k; }
  return null;
}
function aiDefend(A, ai, sk) {
  const low = A.hp < A.maxHp * .4;
  const base = sk < .25 ? .05 : sk < .7 ? .05 + Math.pow((sk - .25) / .45, 1.4) * .62 : Math.min(.8, .7 + (sk - .7));         // 举盾类防御的概率: 低技能几乎不防, ≥.7 约 70~80%
  const pDef = clamp(base * ai.defP * (ai.cover ? 1.1 : 1) + (low && sk >= .25 ? .15 : 0), 0, .95);          // 气血<40% 更保守
  let nonBlind = 0;
  for (let i = 0; i < A.nThr; i++) if (!A.threats[i].blind) nonBlind++;
  for (let i = 0; i < A.nThr; i++) {
    const th = A.threats[i], w = th.w; if (th.blind) continue;
    let rec = ai.seen.get(w);
    if (!rec) { rec = { t: S.time, react: .06 + (1 - sk) * .28 + rand(0, .05), plan: null, kind: null, trig: 0, done: false }; ai.seen.set(w, rec); }
    if (!rec.plan && S.time - rec.t >= rec.react) {
      const canBlink = A.loadout.blink && A.blinkCd <= 0 && A.ling > 14, canCounter = w.kind === 'sword' && A.swords.some(s => s.state === 'orbit' && !s.broken);
      let nClose = 0; for (let j = 0; j < A.nThr; j++) if (!A.threats[j].blind && Math.abs(A.threats[j].eta - th.eta) < .6) nClose++;
      if (Math.random() < pDef) {
        const kind = pickDefense(A, th, nClose, w.kind !== 'wave' || !canBlink);
        if (kind) { rec.plan = 'guard'; rec.kind = kind; rec.trig = FABAO[FABKEY[kind]].perfect ? winOfK(A, kind) * .7 : FABAO[FABKEY[kind]].pre; rec.perf = !!FABAO[FABKEY[kind]].perfect; }      // 窗口内的最佳点
        else if (canBlink) { rec.plan = 'blink'; rec.trig = .45; }
        else rec.plan = 'none';
      } else if (canBlink && Math.random() < .55) { rec.plan = 'blink'; rec.trig = .45; }
      else if (canCounter && Math.random() < .6) { rec.plan = 'counter'; rec.trig = .5; }
      else rec.plan = 'none';
      rec.trig += rec.plan === 'guard' && rec.perf ? (Math.random() + Math.random() - 1) * (1 - sk) * MISC.AI_PERF_ERR : (Math.random() - .5) * 2 * (1 - sk) * (rec.plan === 'guard' ? .08 : .12);                      // 时机误差
    }
    if (rec.plan && !rec.done && rec.plan !== 'none' && th.eta <= rec.trig) {
      if (rec.plan === 'guard') {
        if (A.shieldUp || raiseGuard(A, rec.kind)) { rec.done = true; ai.guardUntil = Math.max(ai.guardUntil, S.time + .3); } else if (th.eta < .05) rec.done = true;
      } else {
        rec.done = true;
        if (rec.plan === 'blink') { _perp.set(-w.dir.z, 0, w.dir.x).multiplyScalar(Math.random() < .5 ? 1 : -1); if (A.fly) _perp.y = rand(-.4, .6); _perp.normalize(); blinkActor(A, _perp); }
        else if (rec.plan === 'counter') fireSword(A, null, null, w);
      }
    }
  }
  if (A.shieldUp) {          // 持盾时长覆盖所有正在逼近的威胁(连续弹幕不放下); 随身剑/玉盾朝向最近来剑
    let near = null;
    for (let i = 0; i < A.nThr; i++) { const th = A.threats[i]; if (th.blind || th.eta > 2) continue; const rc = ai.seen.get(th.w); if (!rc || rc.plan !== 'guard') continue; ai.guardUntil = Math.max(ai.guardUntil, S.time + th.eta + .12);   // 尾巴 .12 秒(+统一冷却 .3 秒): 连发间隔 .5 秒时仍来得及再举
    if (!near) near = th; }
    if (near && A.defKind !== 'qi') (A.guardAim || (A.guardAim = V3())).subVectors(near.w.pos, A.chest).normalize();
  }
}
function aiThink(A, dt) {
  const ai = A.ai, sk = ai.skill, T2 = pickTarget(A); A.target = T2;
  // —— 腾空管理(与玩家同样耗法力) ——
  if (airOnly()) { ai.canFly = true; if (A.cloudBroken) { ai.cloudT = (ai.cloudT || 0) - dt; if (ai.cloudT <= 0 && cloudCast(A)) { A.vy = 0; A.vel.y = 2; } } else { A.fly = true; A.onGround = false; } }
  else if (ai.canFly) {
    if (!A.fly && A.ling > A.maxLing * .3 && !(A.cloudBroken && (ai.cloudT = (ai.cloudT || 0) - dt) > 0) && cloudCast(A)) { A.vel.y = 2; }
  }
  A.wantLand = !A.fly;
  const mv = A.mv.set(0, 0, 0);
  if (T2) {
    ai.hasLast = true; ai.lastPos.copy(T2.pos); ai.lostT = 0;
    _ad.set(T2.pos.x - A.pos.x, 0, T2.pos.z - A.pos.z); const dist = _ad.length(); if (dist > 1e-4) _ad.divideScalar(dist);
    A.yaw = angLerp(A.yaw, lookYaw(_ad.x, _ad.z), 1 - Math.exp(-dt * 8));
    // —— 走位: 保持距离 + 左右/上下游斗 ——
    ai.strafeT -= dt; if (ai.strafeT <= 0) { ai.strafe = Math.random() < .5 ? -1 : 1; ai.dy = rand(-1.2, 2.6); ai.strafeT = rand(1.3, 2.8); }
    if (dist > ai.want + 1.5) mv.copy(_ad); else if (dist < ai.want - 2.2) mv.copy(_ad).multiplyScalar(-.8); else { mv.set(-_ad.z * ai.strafe, 0, _ad.x * ai.strafe).multiplyScalar(.8); }
    if (A.fly) { const wantY = Math.max(terrainH(A.pos.x, A.pos.z) + 1, T2.pos.y + ai.dy); mv.y = clamp((wantY - A.pos.y) * .6, -1, 1); }
    A.wantDash = dist > ai.want + 6 && A.ling > A.maxLing * .5;
  } else {                                     // 看不见任何敌人(云雾遮蔽): 向最后已知位置慢速搜索, 到了再朝最近的敌人摸去
    ai.lostT += dt; const foe = nearestOpp(A.team, A.chest);
    if (foe) {
      const sp = ai.hasLast ? ai.lastPos : foe.pos;
      _ad.set(sp.x - A.pos.x, 0, sp.z - A.pos.z); const d = _ad.length(); if (d < 4) ai.hasLast = false; if (d > 1e-4) _ad.divideScalar(d);
      A.yaw = angLerp(A.yaw, lookYaw(_ad.x, _ad.z), 1 - Math.exp(-dt * 4));
      mv.copy(_ad).multiplyScalar(.55); if (A.fly) mv.y = clamp((sp.y - A.pos.y) * .3, -.4, .4);
    }
    A.wantDash = false;
  }
  if (A.mist && A.mist.live && A.mist.team !== A.team) {      // 误入敌方云团: 被遮蔽视线, 立刻朝云外机动脱出(与玩家同样可做的走位)
    _ad.set(A.pos.x - A.mist.c.x, 0, A.pos.z - A.mist.c.z); const dd = _ad.length();
    if (dd < 1e-3) _ad.set(Math.sin(A.yaw), 0, Math.cos(A.yaw)); else _ad.divideScalar(dd);
    mv.copy(_ad); mv.y = A.fly ? clamp((A.mist.c.y - A.pos.y) * .15, -.4, .4) : 0;
    A.wantDash = A.ling > 6; A.yaw = angLerp(A.yaw, lookYaw(_ad.x, _ad.z), 1 - Math.exp(-dt * 6));
  }
  if (mv.lengthSq() > 1) mv.normalize();
  // —— 防御(见 aiDefend): 反应时间随 skill, 以格挡为主, 按来向选法宝, 按精准窗口定时机 ——
  { const ok = ai.sense && T2 && !A.dis && senseOK(A, T2) && A.ling > 0 && !A.dry && !T2.dead;          // AI 锁定: 需 神识(ai.sense) + 法力 + 未被云雾扰乱; 技能越高锁得越快
    if (A.lock && (!ok || A.lock !== T2)) { A.lock = null; ai.lockT = 0; }
    else if (!A.lock && ok) { ai.lockT = (ai.lockT || 0) + dt; if (ai.lockT >= .2 + (1 - sk) * 2.5) { A.lock = T2; ai.lockT = 0; } } else if (!ok) ai.lockT = 0; }
  computeThreats(A); aiDefend(A, ai, sk);
  { const calm = A.nThr === 0 || A.threats[0].eta > 1.6;      // 脱险时转化真气(技能越高越积极), 转到 95% 才停
    if (calm && A.ling > A.maxLing * (.45 - .28 * sk) && (A.qi < A.maxQi * (.35 + .5 * sk) || (A.qiConv > 0 && A.qi < A.maxQi * .95))) qiChannel(A, dt); }
  if (S.time % 1 < dt) ai.seen.forEach((r, w) => { if (w.state !== 'fly' || w.team === A.team) ai.seen.delete(w); });
  if (A.shieldUp && S.time > ai.guardUntil) { A.shieldUp = false; A.shieldCd = GUARD_CD; }
  // —— 掩护(盟友): 替玩家击落来剑 / 玩家危险时聚云 ——
  if (ai.cover && !P.dead && S.mode === 'fight') {
    ai.coverT -= dt;
    if (ai.coverT <= 0) {
      ai.coverT = .3;
      for (let k = 0; k < P.nThr; k++) { const th = P.threats[k]; if (th.w.kind !== 'sword' || th.eta < .22 || th.eta > .9 || th.w.pos.distanceToSquared(A.chest) > 400 || Math.random() > .4) continue; if (fireSword(A, null, null, th.w)) { ai.coverT = 1.4; if (Math.random() < .5) barkKey('ally_help'); break; } }
    }
    ai.coverMistT -= dt;
    if (ai.coverMistT <= 0 && A.loadout.mist && canMistCast(A) && A.mistCd <= 0 && A.ling > A.maxLing * .45 && !P.mist) {
      const pd = A.pos.distanceTo(P.pos);
      if (pd < 14 && (P.hp < P.maxHp * .5 || P.nThr >= 2)) { ai.coverMistT = 6; castMist(A, pd < 12 ? _lead.copy(A.chest).add(P.chest).multiplyScalar(.5) : null); barkKey('ally_help'); }
      else ai.coverMistT = 1;
    }
  }
  // —— 聚云(首领): 被来剑锁定 / 气血<60% / 每 ~12 秒且与目标距离<22 ——
  if (ai.mistUse && A.loadout.mist && canMistCast(A) && A.mistCd <= 0 && A.ling > A.maxLing * .3 && !A.mist) {
    ai.mistT -= dt; let go = false;
    if (A.nThr > 0 && A.threats[0].eta < 1.2 && !A.threats[0].blind) go = true;
    else if (A.hp < A.maxHp * .6 && ai.mistT < 8) go = true;
    else if (ai.mistT <= 0 && T2 && T2.chest.distanceTo(A.chest) < 22) go = true;
    if (go && castMist(A)) ai.mistT = 12 + rand(0, 3);
  }
  if (!T2) return;
  // —— 近身斩: 目标进入近身范围时按技能概率挥随身剑(同玩家冷却/法力) ——
  if (A.loadout.guard && A.meleeCd <= 0 && A.slashT <= 0) { ai.meleeT = (ai.meleeT || 0) - dt; if (ai.meleeT <= 0) { ai.meleeT = .2; if (Math.random() < MISC.MELEE_AI_P * (.3 + sk * .7) && meleeTarget(A, MISC.MELEE_RANGE)) { if (A.shieldUp && A.nThr) ai.meleeT = .2; else meleeSlash(A); } } }
  // —— 御剑(skill ≥ aiSkill, 平均约每 aiGap 秒一次, 与玩家同样耗法力/同一套转向规则) ——
  if (sk >= FABAO.ctrl.aiSkill && !A.ctlW && A.stagger <= 0) { ai.ctlT = (ai.ctlT === undefined ? rand(2, FABAO.ctrl.aiGap) : ai.ctlT) - dt; if (ai.ctlT <= 0) { ai.ctlT = FABAO.ctrl.aiGap * (1.9 - sk * 1.1) * rand(.7, 1.3); if (!T2.hid && !T2.dead && A.ling > A.maxLing * (.4 - .25 * sk) && T2.chest.distanceTo(A.chest) < 48) { if (!ctlStart(A, A.lock && !A.lock.dead ? A.lock : T2)) ai.ctlT = 1.5; } else ai.ctlT = 1.5; } }
  // —— 进攻: 飞剑连发 / 剑气 ——
  ai.atkT -= dt;
  if (ai.atkT <= 0 && A.ling > A.maxLing * .1) {              // 举着盾也能进攻(与玩家一样)
    const rich = clamp((A.ling / A.maxLing - .3) / .6, 0, 1);      // 法力充裕时打得更密, 与玩家的法力消耗节奏接近
    ai.atkT = rand(ai.atkMin, ai.atkMax) / ai.aggr * (1 - .55 * rich) * (A.hp < A.maxHp * .4 ? 1.3 : 1);
    const d3a = T2.chest.distanceTo(A.chest);
    if (A.loadout.palm && A.palmCd <= 0 && A.ling > FABAO.palm.cost + A.maxLing * .15 && Math.random() < (ai.palmP || 0)) { _lead.copy(T2.chest).addScaledVector(T2.vel, d3a / FABAO.palm.speed * .5 * sk); fireWave(A, _lead, T2, true); }
    else if (A.loadout.pofog && A.beamCd <= 0 && A.ling > FABAO.pofog.cost + A.maxLing * .15 && Math.random() < (ai.beamP || 0)) {
      _lead.copy(T2.chest).addScaledVector(T2.vel, d3a / (FABAO.pofog.speed * A.st.wspd) * sk * .9); _lead.x += rand(-1, 1) * (1 - sk) * 2.5; _lead.y += rand(-1, 1) * (1 - sk) * 1.5; fireSword(A, _lead, null, null, true);
    }
    else if (A.waveCd <= 0 && A.ling > A.maxLing * .35 && Math.random() < ai.waveP * (1 + rich)) { _lead.copy(T2.chest).addScaledVector(T2.vel, .25 * sk); fireWave(A, _lead, T2); }
    else { ai.burstN = 1 + (sk > .5 ? (Math.random() * 3 | 0) : 0) + (rich > .5 ? 1 + (Math.random() * 3 | 0) : 0); ai.burstT = 0; }
  }
  if (ai.burstN > 0) {
    ai.burstT -= dt;
    if (ai.burstT <= 0) {
      const d3 = T2.chest.distanceTo(A.chest), tt = d3 / (swordF(A).speed * A.st.wspd);
      _lead.copy(T2.chest).addScaledVector(T2.vel, tt * sk * .9);                      // 提前量
      _lead.x += rand(-1, 1) * (1 - sk) * 2.5; _lead.y += rand(-1, 1) * (1 - sk) * 1.5; // 失误: 低 skill 瞄不准
      if (fireSword(A, _lead, null, null)) { ai.burstN--; ai.burstT = .17; } else ai.burstN = 0;
    }
  }
}
function updateEnemy(dt) {
  let eA = 0;
  for (let i = 1; i < ACTORS.length; i++) {
    const A = ACTORS[i];
    if (A.gone) { A.rig.root.visible = false; A.ride.visible = false; A.wire.visible = false; A.def.shield.g.visible = false; A.def.jade.g.visible = false; A.def.qi.g.visible = false; continue; }
    updateActorCommon(A, dt);
    const active = S.ready <= 0 && S.mode === 'fight' && !A.dead;
    if (active) { aiThink(A, dt); moveActor(A, A.mv, A.wantDash, dt); }
    else if (A.dead) { A.hspeed *= .9; if (A.fly) { A.fly = false; A.onGround = false; } if (!A.onGround) { A.vy -= 22 * dt; A.pos.y = Math.max(terrainH(A.pos.x, A.pos.z), A.pos.y + A.vy * dt); if (A.pos.y <= terrainH(A.pos.x, A.pos.z) + .01) { A.onGround = true; A.vy = 0; } } }
    if (A.team === 'e' && !A.dead) eA++;
    _fw.set(Math.sin(A.yaw), 0, Math.cos(A.yaw));
    A.rig.root.visible = !A.hid;
    updateRigVisual(A, dt, _fw, 0);
    if (A.hid) A.ride.visible = false;
    if (A.dead) { A.rig.root.scale.multiplyScalar(1 - dt * .3); }
    else {
      const to = A.target; _f4.set(to ? to.chest.x - A.chest.x : _fw.x, to ? to.chest.y - A.chest.y : 0, to ? to.chest.z - A.chest.z : _fw.z).normalize();
      if (A.shieldUp && A.guardAim && A.defKind !== 'qi') { _f4.copy(A.guardAim); _gw.set(_f4.x, 0, _f4.z); if (_gw.lengthSq() < .01) _gw.copy(_fw); _gw.normalize(); updateGuardVisual(A, dt, _f4, _gw); }   // 防御朝向取来剑方向
      else updateGuardVisual(A, dt, _f4, _fw);
    }
    if (A.shieldUp && A.dead) A.shieldUp = false;
  }
  S.eAlive = eA;
}

/* ================= 摄像机 / 输入 ================= */
let ctlBlend = 0, _ctlOvr = false; const _cbase = V3(), _cpos = V3(), _clook = V3(), _cup2 = V3(), _cq = new T.Quaternion(), _cm = new T.Matrix4();
function updateCamera(real) {
  if (_ctlOvr) { camera.position.copy(_cbase); _ctlOvr = false; }      // 还原上一帧御剑镜头覆盖前的第三人称基准位置(其平滑状态不被污染)
  if (!P.ctlW) {
    if (keys.ArrowLeft) cam.yaw += 2.6 * real; if (keys.ArrowRight) cam.yaw -= 2.6 * real;
    if (keys.ArrowUp) cam.pitch += 1.7 * real; if (keys.ArrowDown) cam.pitch -= 1.7 * real;
  }
  ctlBlend = clamp(ctlBlend + (P.ctlW && S.mode === 'fight' ? real / .25 : -real / .4), 0, 1);
  cam.pitch = clamp(cam.pitch, -1.15, 1.2);
  const cine = (S.mode === 'dialogue' && !dlg.keep) || S.mode === 'title' || S.mode === 'end';
  const sp = Math.max(0, P.hspeed - 6.5);
  const baseFov = cam.fp ? 76 : 58; let fov = baseFov + clamp(sp * .7, 0, 16);
  if (ctlBlend > 0) fov = lerp(fov, FABAO.ctrl.fov + clamp((P.ctlK - 1) * 28, -6, 22), ctlBlend);      // 御剑: 速度越快视野越宽
  camera.fov = lerp(camera.fov, fov, 1 - Math.exp(-real * 6)); camera.updateProjectionMatrix();
  if (cine) {
    const a = S.time * .12 + .4, plaza = S.scene === 'plaza', cx = plaza ? 0 : sceneInfo.spawn[0], cz = plaza ? -5 : sceneInfo.spawn[1] - 6, by = plaza ? 0 : P.pos.y;
    camera.position.set(cx + Math.sin(a) * 11, by + 3.4 + Math.sin(S.time * .2) * .5, cz + 6 + Math.cos(a) * 11);
    camera.lookAt(cx, by + 2.2, cz); return;
  }
  const head = _f1.set(P.pos.x, P.pos.y + 1.55, P.pos.z), f = aimDir();
  if (cam.fp) { camera.position.copy(head).addScaledVector(f, .12); camera.position.y += Math.sin(S.time * 10) * .015 * clamp(P.hspeed / 8, 0, 1); }
  else {
    const rg = _f2.set(Math.cos(cam.yaw), 0, -Math.sin(cam.yaw));
    const want = _f3.copy(head).addScaledVector(f, -cam.dist).addScaledVector(rg, .75); want.y += .25;
    const gy = terrainH(want.x, want.z) + .55; if (want.y < gy) want.y = gy;
    pushOut(want, .6);
    const tsi = QY.sceneInfo;          // 城内: 镜头不得钻进出口拱门/光柱(玩家在门外时把镜头拉回到门前)
    if (tsi && tsi.town && tsi.exit && S.mode !== 'fight') {
      const ex = tsi.exit, R = ex.r + 1.5, hx = head.x - ex.x, hz = head.z - ex.z;
      if (hx * hx + hz * hz > (R + .3) * (R + .3)) for (let k = 1; k <= 16; k++) { const t = k / 16, px = head.x + (want.x - head.x) * t - ex.x, pz = head.z + (want.z - head.z) * t - ex.z; if (px * px + pz * pz < R * R) { const tt = Math.max(.3, (k - 1) / 16); want.lerpVectors(head, want, tt); break; } }
    }
    camera.position.lerp(want, cam.snap ? 1 : 1 - Math.exp(-real * 30)); cam.snap = false;
  }
  if (S.shake > 0) camera.position.add(_f4.set(rand(-1, 1), rand(-1, 1), rand(-1, 1)).multiplyScalar(S.shake * .12));
  camera.lookAt(_f5.copy(head).addScaledVector(f, 30));
  if (ctlBlend > .001 && P.ctlLast) {          // 御剑第一视角: 镜头在剑尾稍后上方, 朝剑头方向; 进出用 smoothstep 与普通镜头混合
    const w = P.ctlLast, C = FABAO.ctrl, e = ctlBlend * ctlBlend * (3 - 2 * ctlBlend);
    _cbase.copy(camera.position); _ctlOvr = true;
    _cpos.copy(w.pos).addScaledVector(w.dir, -C.camBack).addScaledVector(P.ctlUp, C.camUp);
    _clook.copy(_cpos).addScaledVector(w.dir, 20); _cup2.copy(P.ctlUp);
    _cm.lookAt(_cpos, _clook, _cup2); _cq.setFromRotationMatrix(_cm);
    camera.position.lerp(_cpos, e); camera.quaternion.slerp(_cq, e);
  }
}
function toggleSense() {
  if (!gongfaLv(P, 'guanwei')) { S.assist = false; P.q = null; if (S.mode === 'fight') floatText(P.chest, '尚未习得观微诀', 'hurt'); return; }
  S.assist = !S.assist; P.q = null;
}
function extraKeys(e) {          // 演武场调试: M 聚云诀+1, Comma 观微诀+1, L 飞剑<->控水珠, I 装备/卸下 破雾+破雾掌, P 雾都心法 0-1-2-3-0
  if (!S.sandbox) return;
  if (e.code === 'KeyM') levelGongfa(P, 'juyun', 1); else if (e.code === 'Comma') levelGongfa(P, 'guanwei', 1);
  else if (e.code === 'KeyL') { const orb = !(P.loadout.orb > 0); P.loadout.swords = orb ? 0 : SLOTS.sword; P.loadout.orb = orb ? 2 : 0; ensurePools(P); floatText(P.chest, orb ? '攻击法宝：控水珠 (J/左键)' : '攻击法宝：飞剑 (J/左键)', 'clash'); }
  else if (e.code === 'KeyI') { const on = !P.loadout.pofog; P.loadout.pofog = on ? 2 : 0; P.loadout.palm = on; ensurePools(P); floatText(P.chest, on ? '神通：破雾 (1) · 破雾掌 (2)' : '已卸下破雾 / 破雾掌', 'clash'); }
  else if (e.code === 'KeyP') { const lv = gongfaLv(P, 'wudu'); levelGongfa(P, 'wudu', lv >= 3 ? -3 : 1); applyRealm(); }
}
function castSpell(kind) {      // 玩家神通: 1 破雾 / 2 破雾掌
  if (S.ready > 0 || P.dead) return;
  if (!(kind === 'beam' ? P.loadout.pofog : P.loadout.palm)) { floatText(P.chest, kind === 'beam' ? '未装备破雾' : '未装备破雾掌', 'hurt'); return; }
  const ap = aimPoint(); if (kind === 'beam') fireSword(P, ap.p, ap.act, null, true); else fireWave(P, ap.p, ap.act, true);
}
const CTL_LOCK = new Set(['Space', 'KeyE', 'KeyF', 'KeyR', 'KeyJ', 'KeyK', 'KeyQ', 'KeyZ', 'KeyX', 'Digit1', 'Digit2', 'KeyC']);
addEventListener('keydown', e => {
  if (e.repeat) return; keys[e.code] = true;
  if (S.mode === 'dialogue' && ['Space', 'Enter'].includes(e.code)) return advanceDialogue();
  if (S.mode === 'dead' && e.code === 'KeyR') return retry();
  if (S.mode === 'fight') {
    if (P.ctlW && CTL_LOCK.has(e.code)) { e.preventDefault(); }      // 御剑中: 不能跳/挪移/施法/举盾
    else if (e.code === 'Space') { e.preventDefault(); if ((!P.onGround || P.cloudBroken) && !P.fly) { if (P.st.canFly) { if (cloudCast(P)) { P.vy = 0; P.vel.y = 3; } } else floatText(P.chest, '凡人不能腾空', 'hurt'); } else P.jumpBuf = .15; }   // 起跳后再按空格 = 腾空(凡人不能)
    else if (e.code === 'KeyE') { const f = aimDir(), r = V3(Math.cos(cam.yaw), 0, -Math.sin(cam.yaw)), base = P.fly ? f : V3(f.x, 0, f.z).normalize();
      const mv = V3((keys.KeyD ? 1 : 0) - (keys.KeyA ? 1 : 0), 0, (keys.KeyS ? 1 : 0) - (keys.KeyW ? 1 : 0));
      const dir = mv.lengthSq() > 0 ? base.clone().multiplyScalar(-mv.z).addScaledVector(r, mv.x).normalize() : base; blinkActor(P, dir); }
    else if (e.code === 'KeyR') pressAct('wave');
    else if (e.code === 'Digit1') castSpell('beam');
    else if (e.code === 'Digit2') castSpell('palm');
    else if (e.code === 'KeyX') castMist(P);
    else if (e.code === 'KeyJ') pressAct('sword');
    else if (e.code === 'KeyK') { P.shieldHeld = true; pressAct('shield'); }
    else if (e.code === 'KeyQ') { P.jadeHeld = true; pressAct('jade'); }
    else if (e.code === 'KeyZ') { if (!P.loadout.qi) floatText(P.chest, '未装备黑煞真气', 'hurt'); else { P.qiHeld = true; pressAct('qi'); } }
    else if (e.code === 'Slash' && S.sandbox) { const q = !P.loadout.qi; P.loadout.qi = q; P.loadout.jade = !q; if (P.shieldUp && P.defKind !== 'sword') P.shieldUp = false; floatText(P.chest, q ? '第二防御位：黑煞真气 (Z)' : '第二防御位：玉盾 (Q)', 'clash'); }
    else if (e.code === 'KeyF') { if (airOnly()) { if (!P.fly && P.st.canFly && cloudCast(P)) { P.vy = 0; P.vel.y = 2; } /* 云海全程空战: 不能落地; 云被打散后按 F/空格 重聚 */ } else if (P.fly) P.fly = false; else if (P.st.canFly) { if (cloudCast(P)) { P.vy = 0; P.vel.y = 2; } } else floatText(P.chest, '凡人不能腾空', 'hurt'); }
    else if (e.code === 'KeyN' && S.sandbox) levelGongfa(P, 'qingyun', 1);
    else if (e.code === 'KeyT' && S.sandbox) { P.realm = (P.realm + 1) % REALMS.length; applyRealm(); }
    else if (e.code === 'KeyY' && S.sandbox) { S.enemyRealm = (S.enemyRealm + 1) % REALMS.length; startFight('puppet', true); }
    else if (e.code === 'KeyU' && S.sandbox) { S.sandboxScene = S.scene === 'plaza' ? 'cloud' : 'plaza'; startFight('puppet', true); }      // 演武场: 广场 / 云海 切换
    else if (e.code === 'KeyO' && S.sandbox) startFight('cloudgroup', true);                                                              // 演武场: 云海群战测试
  }
  if (e.code === 'KeyB') { const p = $('gf'); p.style.display = p.style.display === 'block' ? 'none' : 'block'; }
  if (e.code === 'KeyV') { cam.fp = !cam.fp; cam.snap = true; }
  if (e.code === 'KeyH') S.showHit = !S.showHit;
  if (e.code === 'KeyG') toggleSense();
  if (S.mode === 'fight') extraKeys(e);
});
addEventListener('keyup', e => { keys[e.code] = false; if (e.code === 'KeyK') P.shieldHeld = false; if (e.code === 'KeyQ') P.jadeHeld = false; if (e.code === 'KeyZ') P.qiHeld = false; });
addEventListener('mousemove', e => { if (cam.locked) { if (Math.abs(e.movementX) > 300 || Math.abs(e.movementY) > 300) return; cam.mt = .35; const cw = P.ctlW; if (cw && cw.ctl) { cw.ctl.py = clamp(cw.ctl.py - e.movementX * cam.sens, -1.4, 1.4); cw.ctl.pp = clamp(cw.ctl.pp - e.movementY * cam.sens, -1.4, 1.4); return; }      // 御剑: 鼠标增量转为剑的转向输入, 镜头 yaw/pitch 不动
    cam.yaw -= e.movementX * cam.sens; cam.pitch = clamp(cam.pitch - e.movementY * cam.sens, -1.15, 1.2); } });
addEventListener('contextmenu', e => e.preventDefault());
// 防止浏览器手势/默认行为干扰: 禁用滚轮缩放、拖拽、选中、中键滚动、触控板手势
addEventListener('wheel', e => e.preventDefault(), { passive: false });
for (const ev of ['dragstart', 'selectstart', 'gesturestart', 'gesturechange']) addEventListener(ev, e => e.preventDefault());
addEventListener('mousedown', e => { if (e.button === 1 || e.button === 3 || e.button === 4) e.preventDefault(); });
addEventListener('auxclick', e => e.preventDefault());
addEventListener('keydown', e => { if (e.ctrlKey && ['Equal', 'Minus', 'Digit0', 'NumpadAdd', 'NumpadSubtract'].includes(e.code)) e.preventDefault(); });
/* ================= 输入防护 / 鼠标灵敏度 / 自适应画质 (独立模块) ================= */
function requestLock() {
  const c = renderer.domElement; if (!c.requestPointerLock) return;
  try { const r = c.requestPointerLock({ unadjustedMovement: true }); if (r && r.catch) r.catch(() => { try { c.requestPointerLock(); } catch (e) {} }); } catch (e) { try { c.requestPointerLock(); } catch (e2) {} }
}
function setSens(f) {
  cam.sens = clamp(cam.sens * f, .001, .02); try { localStorage.setItem('qy_sens', String(cam.sens)); } catch (e) {}
  hint('鼠标灵敏度 ' + Math.round(cam.sens / .0045 * 100) + '%  ( [ 减 / ] 加 )', 2);
}
function installInputGuards() {
  const pass = e => e.code === 'F12' || (e.ctrlKey && e.shiftKey && e.code === 'KeyI') || e.code === 'Escape';
  addEventListener('keydown', e => {
    if (pass(e) || (e.target && e.target.closest && e.target.closest('#devpanel'))) return;
    e.preventDefault();
    if (e.repeat) return;
    if (e.code === 'BracketLeft') setSens(.9); else if (e.code === 'BracketRight') setSens(1.1);
    else if (e.code === 'Backquote') QUAL.toggleOverlay();
  }, true);
  addEventListener('keyup', e => { if (!pass(e) && !(e.target.closest && e.target.closest('#devpanel'))) e.preventDefault(); }, true);
  const stop = e => { if (!(e.target.closest && e.target.closest('#devpanel'))) e.preventDefault(); };
  for (const ev of ['contextmenu', 'selectstart', 'dragstart', 'auxclick']) addEventListener(ev, stop, true);
  addEventListener('wheel', e => { if (!(e.target.closest && e.target.closest('#devpanel'))) e.preventDefault(); }, { passive: false, capture: true });
  addEventListener('mousedown', e => { if (e.button !== 0 && e.button !== 2) e.preventDefault(); }, true);
  addEventListener('mouseup', e => { if (e.button === 3 || e.button === 4) e.preventDefault(); }, true);
  const noFocus = el => { if (el && el.tagName === 'BUTTON') { el.tabIndex = -1; el.blur(); } };
  addEventListener('focusin', e => noFocus(e.target), true);
  addEventListener('click', e => noFocus(e.target.closest && e.target.closest('button')), true);
  document.querySelectorAll('button').forEach(b => b.tabIndex = -1);
  new MutationObserver(ms => { for (const m of ms) m.addedNodes.forEach(n => { if (n.tagName === 'BUTTON') n.tabIndex = -1; else if (n.querySelectorAll) n.querySelectorAll('button').forEach(b => b.tabIndex = -1); }); }).observe(document.body, { childList: true, subtree: true });
  addEventListener('beforeunload', e => { if (['fight', 'dialogue', 'dead'].includes(S.mode)) { e.preventDefault(); e.returnValue = '战斗/对白进行中，确定离开？'; return e.returnValue; } });
  document.addEventListener('visibilitychange', () => { if (!document.hidden) { for (const k in keys) keys[k] = false; P.shieldHeld = false; P.jadeHeld = false; P.lmbDown = false; } });
  document.addEventListener('fullscreenchange', () => { if (document.fullscreenElement) { try { navigator.keyboard && navigator.keyboard.lock && Promise.resolve(navigator.keyboard.lock()).catch(() => {}); } catch (e) {} } });
}
/* 自适应画质: 等级 0=最高; 先降像素比(-0.15/级, 最低0.6) → 关阴影 → 缩粒子池 */
const QUAL = (() => {
  const base = Math.min(devicePixelRatio || 1, 1.5), nPr = Math.max(0, Math.ceil((base - .6) / .15 - 1e-6));
  const q = { base, nPr, max: nPr + 2, lv: 0, auto: true, pr: base, shadow: true, pcap: 700, ema: 0, slowT: 0, fastT: 0, el: null, shown: false, cpu: 0, fps: 0, fc: 0, ft: 0 };
  q.state = lv => ({ pr: Math.max(.6, base - .15 * Math.min(lv, nPr)), shadow: lv <= nPr, pcap: lv <= nPr + 1 ? 700 : 250 });
  // 纯函数式判定: 状态 st + 一帧耗时(ms) → 'down' | 'up' | null (连续1.5s平均>20ms 降级; 连续5s <12ms 升级; >100ms 尖峰忽略)
  q.decide = (st, dtMs) => {
    if (dtMs > 100) return null;
    st.ema = st.ema ? st.ema * .9 + dtMs * .1 : dtMs;
    if (st.ema > 20) { st.slowT += dtMs; st.fastT = 0; } else if (st.ema < 12) { st.fastT += dtMs; st.slowT = 0; } else { st.slowT = st.fastT = 0; }
    if (st.slowT >= 1500 && st.lv < st.max) { st.slowT = st.fastT = 0; return 'down'; }
    if (st.fastT >= 5000 && st.lv > 0) { st.slowT = st.fastT = 0; return 'up'; }
    return null;
  };
  q.apply = lv => {
    q.lv = lv = clamp(lv, 0, q.max); const s = q.state(lv), shadowChanged = s.shadow !== q.shadow;
    q.pr = s.pr; q.shadow = s.shadow; q.pcap = s.pcap; renderer.setPixelRatio(q.pr);
    if (shadowChanged) { renderer.shadowMap.enabled = q.shadow; sun.castShadow = q.shadow; scene.traverse(o => { const m = o.material; if (m) (Array.isArray(m) ? m : [m]).forEach(x => x.needsUpdate = true); }); }
    if (q.pcap < 700) for (let i = q.pcap; i < pool.length; i++) { pool[i].life = 0; pool[i].s.visible = false; }
    renderer.setSize(innerWidth, innerHeight);
    if (STY) STY.setQuality(lv >= q.max - 1 ? 0 : lv >= 2 ? 1 : 2);     // 画质降级: 先关世界描边, 再关角色描边/暗角/纸纹
  };
  q.tick = dtSec => {
    q.fc++; q.ft += dtSec; if (q.ft >= .5) { q.fps = q.fc / q.ft; q.fc = 0; q.ft = 0; q.paint(); }
    if (!q.auto) return;
    const r = q.decide(q, dtSec * 1000); if (r) q.apply(q.lv + (r === 'down' ? 1 : -1));
  };
  q.toggleOverlay = () => {
    if (!q.el) { q.el = document.createElement('div'); q.el.style.cssText = 'position:fixed;left:6px;top:6px;z-index:99;font:12px/1.4 monospace;color:#9fffa8;background:rgba(0,0,0,.55);padding:3px 7px;pointer-events:none;white-space:pre'; document.body.appendChild(q.el); }
    q.shown = !q.shown; q.el.style.display = q.shown ? 'block' : 'none'; q.paint();
  };
  q.paint = () => { if (!q.shown) return; const i = renderer.info.render; q.el.textContent = `FPS ${q.fps.toFixed(0)}  画质L${q.lv}${q.auto ? '(自动)' : '(锁定)'}  PR ${q.pr.toFixed(2)}  阴影 ${q.shadow ? '开' : '关'}  粒子 ${q.pcap}\ncalls ${i.calls}  tris ${i.triangles}  step ${q.cpu.toFixed(1)}ms`; };
  const m = /[?&]q=(low|mid|high)/.exec(location.search);
  if (m) { q.auto = false; q.apply(m[1] === 'low' ? q.max : m[1] === 'mid' ? q.nPr : 0); } else q.apply(0);
  return q;
})();
installInputGuards();
function goFullscreen() { try { const el = document.documentElement; if (!document.fullscreenElement && el.requestFullscreen) el.requestFullscreen({ navigationUI: 'hide' }).then(() => { try { navigator.keyboard && navigator.keyboard.lock && Promise.resolve(navigator.keyboard.lock()).catch(() => {}); } catch (e) {} }).catch(() => {}); } catch (e) {} }
document.addEventListener('pointerlockchange', () => { cam.locked = document.pointerLockElement === renderer.domElement; });
addEventListener('mousedown', e => {
  audio() && ac.resume && ac.resume();
  if (S.mode === 'dialogue') return advanceDialogue();
  if (!['fight', 'dead', 'town'].includes(S.mode)) return;
  if (!cam.locked && e.target === renderer.domElement) { requestLock(); }
  if (S.mode !== 'fight') return;
  if (e.button === 1) { e.preventDefault(); lockPress(); }      // 中键: 锁定 / 换锁 / 解除(需神识)
  if (e.button === 0) { P.lmbDown = true; P.lmbT = 0; P.lmbHandled = false; }      // 左键: 点按 → 松开时普通发剑; 按住 ≥ FABAO.ctrl.hold 秒 → 御剑(见 updatePlayer)
  if (e.button === 2) { if (P.ctlW) { ctlStop(P.ctlW); P.lmbHandled = true; return; } P.shieldHeld = true; pressAct('shield'); }      // 御剑中右键 = 取消(收剑)
});
addEventListener('mouseup', e => {
  if (e.button === 0 && P.lmbDown) { P.lmbDown = false; if (!P.lmbHandled && S.mode === 'fight') pressAct('sword'); P.lmbHandled = false; }
  if (e.button === 2) P.shieldHeld = false;
});
addEventListener('blur', () => { for (const k in keys) keys[k] = false; P.lmbDown = false; P.lmbHandled = false; P.shieldHeld = false; P.jadeHeld = false; P.qiHeld = false; });

/* ================= 剧情 / 界面 ================= */
const voicePlay = (who, text) => { try { window.QY && window.QY.voice && window.QY.voice.play(who, text); } catch (e) {} };
function bark(who, text, force) {            // 喊话: 全局冷却 ≥5 秒避免刷屏(force 用于剧情脚本与关键台词)
  if (!force && S.time - S.barkLast < 5) return false;
  S.barkLast = S.time; const b = $('bark'); b.innerHTML = `<b style="color:#e8c97a">${who}</b>　${text}`; b.style.opacity = 1; S.barkT = 3; voicePlay(who, text); return true;
}
function barkKey(key, force) {               // 从 story2_lines.json 的 barks 里随机取一句
  const arr = (L2.barks && L2.barks[key]) || (L1.barks && L1.barks[key]); if (!arr || !arr.length || S.mode !== 'fight') return false;
  const l = arr[Math.random() * arr.length | 0]; return bark(l[0], l[1], force);
}
function runScript() {                       // 群战开场喊话脚本: 按 fightT 依次触发
  const sc = S.script; if (!sc) return;
  for (const it of sc) if (!it.done && S.fightT >= it.t) { it.done = true; bark(it.who, it.text, true); }
}
function hint(text, t = 5, dev) { const h = $('hint'); h.className = dev ? 'dev' : ''; h.textContent = text; h.style.opacity = 1; S.hintT = t; }
const CAST_EL = ['cast'].map(() => document.getElementById('cast')).map(c => c ? Array.from(c.children) : [])[0], CAST_GLOW = document.getElementById('castGlow'); let castI = 0, castLast = 0;
const CAST_SUB = { '剑气': '一剑霜寒十四州', '聚云': '云起龙骧　雾锁千峰', '破雾': '拨云见日', '破雾掌': '掌开天地　云散雾消', '精准防御': '以静制动' };
function castBanner(name, glow) {      // 神通书法字: 池化 DOM(3 个), 仅重启 CSS 动画, 无逐帧开销
  const now = performance.now(); if (!CAST_EL.length || (glow === 2 && now - castLast < 700)) return; castLast = now;
  const e = CAST_EL[castI++ % CAST_EL.length]; e.classList.remove('go'); e.textContent = name; e.dataset.sub = CAST_SUB[name] || ''; void e.offsetWidth; e.classList.add('go');
  CAST_GLOW.classList.remove('go', 'g2'); if (glow === 2) CAST_GLOW.classList.add('g2'); void CAST_GLOW.offsetWidth; CAST_GLOW.classList.add('go');
}
function banner(text, t = 1.6) { const b = $('banner'); b.textContent = text; b.style.opacity = 1; setTimeout(() => b.style.opacity = 0, t * 1000); }
const STORY = [
  { type: 'dialogue', lines: L1.intro || [] },
  { type: 'fight', enemy: 'puppet' },
  { type: 'dialogue', lines: L1.after_puppet || [] },
  { type: 'fight', enemy: 'zhaoling' },
  { type: 'dialogue', lines: L1.after_zhaoling || [] },
  { type: 'end' },
];
/* 第二章·云海: 场景切换 → 对白 → 群战 → 对白(得聚云、青云心法精进) → 结束画面 */
const STORY2 = [
  { type: 'scene', kind: 'cloud' },
  { type: 'dialogue', lines: L2.ch2_intro || [] },
  { type: 'fight', enemy: 'cloudgroup' },
  { type: 'dialogue', lines: L2.ch2_end || [] },
  { type: 'fn', fn: () => { levelGongfa(P, 'juyun', 1); levelGongfa(P, 'qingyun', 1); renderGongfa(); } },
  { type: 'end2' },
];
const HINTS2 = [
  [7, '魇雾真人的云雾可遮蔽视线——云里的人，云外 6 丈外看不见；结丹的雾还会扰乱你筑基的神识（来剑标记全失）'],
  [14, '云海·全程空战：此地无处落脚，所有人都在天上，腾空不耗法力；空格升 / C 降'],
  [20, '看不见，就别硬打：绕开云团，等人出来；林霜会替你拖住魇雾真人，你先收拾血影与鬼手'],
];
const HINTS = [
  [.5, '鼠标转视角（点击画面锁定，方向键也可）· WASD 移动 · Shift 遁 · 空格 跃'],
  [5, '傀儡出剑时，神识会标出来剑——圈缩成金色「防御」时按住【右键】举随身剑 = 精准防御（可精防），反震来剑并损其法宝耐久；玉盾(Q)/黑煞真气(Z)只能稳挡、无精防、也不损敌剑。敌人贴身(≤4.5米)时【右键】改为近身斩'],
  [12, '也可在金圈时按【左键】飞剑 / 【R】剑气击落来剑；提前按下，人物会自己找准时机。法宝耐久越低越难用'],
  [20, '空中再按空格或 F 腾空（空格升 / C 降，耗少量法力；法力自然回复，被打空后停滞 1.5 秒）· G 开关神识（需习得观微诀）· E 乾坤梭 · V 第一人称'],
];
let dlg = { lines: [], i: 0, text: '', shown: 0, done: false, onDone: null, keep: false };
function startDialogue(lines, keep) {      // keep=true(城内对话): 不动人物/镜头/HUD, 只叠出对白框
  S.mode = 'dialogue'; dlg = { lines, i: 0, text: '', shown: 0, done: false, onDone: null, keep: !!keep }; S.script = null;
  if (keep) { P.vel.set(0, 0, 0); P.hspeed = 0; $('dlg').style.display = 'block'; showLine(); return; }
  if (document.pointerLockElement) document.exitPointerLock();
  $('dlg').style.display = 'block'; $('hud').style.display = 'block'; $('bossbar').style.display = 'none'; $('pl').style.display = 'none';
  $('hint').style.opacity = 0; $('bark').style.opacity = 0; $('cross').style.display = 'none'; $('status').style.display = 'none';
  for (let i = 1; i < ACTORS.length; i++) goneActor(ACTORS[i]);
  clearMists(); S.group = false; $('units').style.display = 'none'; $('sensewarn').style.opacity = 0; $('mistov').style.opacity = 0;
  const pl = S.scene === 'plaza', dx = pl ? 2.5 : sceneInfo.spawn[0] + 2.5, dz = pl ? 3 : sceneInfo.spawn[1] - 3;
  const ao = airOnly(); P.fly = ao; P.onGround = !ao; P.pos.set(dx, terrainH(dx, dz) + (ao ? 6 : 0), dz); P.vel.set(0, 0, 0); P.yaw = Math.PI * .85; cam.yaw = -.35; P.dead = false; P.shieldUp = false; P.hspeed = 0;
  showLine();
}
function showLine() {
  const [who, text] = dlg.lines[dlg.i]; voicePlay(who, text);
  $('dwho').textContent = who; $('dtext').textContent = ''; $('dtext').style.fontStyle = who ? 'normal' : 'italic'; $('dtext').style.color = who ? '#2a2018' : '#6a5a40';
  dlg.text = text; dlg.shown = 0; dlg.done = false;
}
function advanceDialogue() {
  if (!dlg.done) { dlg.shown = dlg.text.length; $('dtext').textContent = dlg.text; dlg.done = true; return; }
  dlg.i++; if (dlg.i >= dlg.lines.length) { $('dlg').style.display = 'none'; try { window.QY && window.QY.voice && window.QY.voice.stop(); } catch (e) {} const f = dlg.onDone; if (f) { dlg.onDone = null; f(); } else nextStep(); } else showLine();
}
function updateDialogue(real) {
  if (S.mode !== 'dialogue' || dlg.done) return;
  dlg.shown += real * 28; const n = Math.min(dlg.text.length, Math.floor(dlg.shown)); $('dtext').textContent = dlg.text.slice(0, n); if (n >= dlg.text.length) dlg.done = true;
}
function nextStep() {
  const st = (S.storyList || STORY)[S.step++]; if (!st) return;
  if (st.type === 'dialogue') { if (!st.lines || !st.lines.length) return nextStep(); startDialogue(st.lines); } else if (st.type === 'fight') startFight(st.enemy); else if (st.type === 'end') { if (QY.journey && QY.journey.active) { levelGongfa(P, 'qingyun', 1); QY.journey.onExamEnd(); } else showEnd(); }
  else if (st.type === 'scene') { loadScene(st.kind); nextStep(); }
  else if (st.type === 'fn') { st.fn(); nextStep(); } else if (st.type === 'end2') { if (QY.journey && QY.journey.active) QY.journey.onCh2End(); else showEnd2(); }
}
function applyRealm() {
  const full = P.hp >= P.maxHp - .01; calcStats(P); P.hp = full ? P.maxHp : Math.min(P.hp, P.maxHp); P.ling = Math.min(P.ling, P.maxLing);
  if (!P.st.canFly) P.fly = false;
  P.loadout.mist = canMistCast(P);
  $('prealm').textContent = realmLabel(P); renderGongfa();
}
function levelGongfa(A, id, n = 1) {          // 功法精进(剧情/修炼): 重算属性, 气血上限增加时同步补上
  let g = A.gongfa.find(x => x.id === id); if (!g) { g = { id, lv: 0 }; A.gongfa.push(g); }
  const old = A.maxHp; g.lv = clamp(g.lv + n, 0, 9); calcStats(A); A.hp += Math.max(0, A.maxHp - old);
  if (A.isP) { A.loadout.mist = canMistCast(A); floatText(A.chest, GONGFA[id].name + ' 第' + g.lv + '层', 'stun'); renderGongfa(); }
}
const NUMS = ['零', '一', '二', '三', '四', '五', '六', '七', '八', '九'];
function gfEffect(g, lv) { const f = []; if (g.spd) f.push(`遁速 +${Math.round(g.spd(lv) * 100)}%`); if (g.water) f.push(`控水珠束缚时长/威力 +${Math.round(g.water(lv) * 100)}%`); if (g.sword(lv)) f.push(`飞剑威力 +${Math.round(g.sword(lv) * 100)}%`); if (g.hp(lv)) f.push(`气血 +${Math.round(g.hp(lv) * 100)}%`); if (g.mist && g.mist(lv)) f.push(`聚云半径 +${Math.round(g.mist(lv) * 100)}%`); if (g.mdur && g.mdur(lv)) f.push(`聚云持续 +${g.mdur(lv)}秒`); if (g.aim) f.push(`神识辅助瞄准锥 ${g.aim(lv).toFixed(2)} 弧度`); if (g.note) f.push(g.note); if (g.perf) f.push(g.perf); return f.join('　'); }
function renderGongfa() {          // 功法栏(4 栏): 主修剑法 / 辅修体术 / 神识 / 术法
  const q = gongfaLv(P, 'qingyun'), gm = GONGFA.qingyun, ids = ['guanwei', 'juyun', 'duanti'];
  const rest = ids.filter(id => gongfaLv(P, id)).map(id => `${GONGFA[id].name}·${NUMS[gongfaLv(P, id)]}层`);
  setT('gfline', (q ? `${gm.name}·${NUMS[q]}层` : '未习得功法') + (rest.length ? '　' + rest.join('　') : ''));
  const row = (id, slot) => { const g = GONGFA[id], lv = gongfaLv(P, id); return lv ? `<div class="gr"><em>${slot || g.kind}</em><b>${g.name}</b> · 第${NUMS[lv]}层<br><span>${gfEffect(g, lv)}</span></div>` : `<div class="gr"><em>${slot || g.kind}</em><b style="opacity:.55">${g.name}</b><br><span>（尚未习得）</span></div>`; };
  let h = `<h3>功法栏（被动）</h3>` + row('qingyun', '主修·剑法') + row('duanti', '辅修·体术') + row('guanwei', '神识') + row('juyun', '术法');
  for (const g of P.gongfa) if (!['qingyun', 'duanti', 'guanwei', 'juyun'].includes(g.id) && GONGFA[g.id]) h += row(g.id);
  if (!gongfaLv(P, 'wudu')) h += row('wudu');
  $('gf').innerHTML = h + `<p>雾都（邪道宗门）弟子：独门法宝<b>控水珠</b>（占飞剑位，直接伤害极低，命中束缚目标 3~4 秒，遁速大减）；神通<b>破雾</b>（手中射出云雾束，更快更细更直）与<b>破雾掌</b>（拍出巨掌，大伤害并驱散云团）。均可被防御法宝挡下、精准格挡。${P.loadout.orb > 0 ? '控水珠已装备。' : ''}${P.loadout.pofog ? '破雾 (1) / 破雾掌 (2) 已装备。' : ''}演武场 L 飞剑↔控水珠，I 装备破雾与破雾掌，P 习得/精进雾都心法。</p><p>防御法宝位 2 件：<b>随身剑</b>（右键：敌人在 ${MISC.MELEE_RANGE} 米内＝近身斩，否则格挡；可<b>精防</b>反震，挡剑会磨损敌方法宝）/ <b>玉盾</b>（Q：稳挡，无精防，不损敌剑）/ <b>黑煞真气</b>（Z，邪修特色，全向球形稳挡，无精防）。${P.loadout.qi ? '黑煞真气已装备。' : ''}法宝损毁 ${MISC.REPAIR_T} 秒后以 ${MISC.REPAIR_Q * 100}% 耐久修复，未损毁者 ${MISC.REGEN_DELAY} 秒不受击后每秒回 ${MISC.REGEN * 100}%。</p><p><b>护体真气：</b>每个人（含敌人）有一条<b>护体真气</b>，上限随境界；受到伤害先扣真气，扣完才伤气血（罡风直接伤气血）；真气破时提示“真气破”。<b>按住 3</b>：把法力按 ${MISC.QI_RATIO}:1 转成真气（每秒 ${MISC.QI_RATE} 点，法力枯竭中/御剑中不可，转化时移速 ×${MISC.QI_MOVE}）；脱战 ${MISC.QI_DELAY} 秒后每秒自回 ${MISC.QI_REGEN * 100}%。</p><p><b>精防附加效果（由功法决定，玩家与敌人同规）：</b>随身剑在 窗口内精准防御时 —— <b>青云心法</b>：弹刀·灌注，来剑被反震并灌注剑气（威力随层数 +${Math.round(MISC.RIDER_REFLECT_LV * 100)}%/层）；<b>雾都心法</b>：召回迟滞，来剑被击落，其主人的法宝约 ${MISC.RIDER_SLOW_T} 秒内召回慢 ${MISC.RIDER_SLOW_K} 倍（可用飞剑变少）；无这两门功法：仅击落来剑，攻方 ${MISC.RIDER_STAGGER} 秒内不能再发剑。普通格挡无附加效果。</p><p><b>御剑（精细控制法宝）：</b>按住<b>左键</b> ${FABAO.ctrl.hold} 秒（点按＝普通直线发剑）：一把飞剑自由飞行，镜头切到剑的第一视角，鼠标转向（转向速率有限，可绕大弯、绕掩体、翻圈），<kbd>W</kbd> 加速 <kbd>S</kbd> 减速 <kbd>Shift</kbd> 疾冲；起手耗 ${FABAO.ctrl.start} 法力、每秒耗 ${FABAO.ctrl.cost}，最长 ${FABAO.ctrl.dur} 秒；期间身体定住（仍会被击中）、不能举盾，神识辅助瞄准关闭。松开左键收剑，右键取消。飞剑命中/被挡/精防照常结算。凡人不可用。</p><p><b>中键锁定（需开启神识）：</b>按<b>鼠标中键</b>锁定准星附近最近的敌人（再按：准星对着另一人则换锁，否则解除）；锁定后镜头轻柔跟随（鼠标优先）、飞剑/剑气/破雾/破雾掌自动以其为目标并带提前量；御剑中给剑轻微追踪并显示方向箭头与距离。关闭神识、被云雾扰乱、法力枯竭、目标死亡/隐没/超过 ${LOCK_R} 米都会“脱锁”。</p><p>观微诀：G 开启神识；聚云诀：X 聚云。未习得则无法使用。按 B 关闭。</p>`;
}
function resetActor(A) {
  Object.assign(A, { mistCd: 0, mist: null, dis: false, hid: false, gone: false, lowBark: false, invuln: 0, shieldUp: false, shieldT: 9, shieldCd: 0, grace: 0, waveCd: 0, blinkCd: 0, swordCd: 0, castT: 0, stagger: 0, dashing: false, dead: false, vy: 0, onGround: true, fly: false, manaLock: 0, dry: false, mslow: false, mheal: false, bind: 0, beamCd: 0, palmCd: 0, recallSlow: 0, qiHitT: -99, qiConv: 0, qiFxT: 0, ctlW: null, lock: null, lmbDown: false, lmbT: 0, lmbHandled: false });
  if (A.bindFx) A.bindFx.visible = false;
  A.vel.set(0, 0, 0); A.kb.set(0, 0, 0); A.hp = A.maxHp; A.ling = A.maxLing; A.qi = A.maxQi; A.defKind = 'sword';
  for (const w of WEAPONS) if (w.owner === A) { w.state = w.kind === 'wave' ? 'idle' : 'orbit'; w.team = A.team; w.reflected = false; w.ctl = null; w.tint = false; w.slowR = false; w.dur = w.maxDur; w.broken = false; w.repairT = 0; w.hitT = -99; w.hit.clear(); if (w.kind === 'sword') setWeaponColor(w, w.color, .7); }
  for (const o of [A.def.shield, A.def.jade, A.def.qi]) { o.dur = o.maxDur; o.broken = false; o.repairT = 0; o.hitT = -99; o.pulse = 0; } A.guardAim = null; A.meleeCd = 0; A.slashT = 0; A.nPerfect = 0; A.nBlock = 0; if (A.slashFx) A.slashFx.visible = false;
}
function ch2Player() {          // 第二章开场的主角: 筑基后期 + 青云心法 2 层 (聚云需剧情获得)
  P.realm = R_JIDI; P.stage = 2; const g = P.gongfa.find(x => x.id === 'qingyun');
  if (!g) P.gongfa.push({ id: 'qingyun', lv: 2 }); else g.lv = Math.max(g.lv, 2);
  if (!gongfaLv(P, 'guanwei')) P.gongfa.push({ id: 'guanwei', lv: 1 });
}
function startFight(kind, sandbox = false) {
  S.fightKind = kind; S.sandbox = sandbox;
  const group = kind === 'cloudgroup', want = group ? 'cloud' : (sandbox ? (S.sandboxScene || 'plaza') : 'plaza');
  removeEnemies();
  if (S.scene !== want) loadScene(want);
  if (!sandbox) { if (group) ch2Player(); else { P.realm = R_JIDI; P.stage = 0; } S.enemyRealm = R_JIDI; } applyRealm();
  const [sx, sz] = sceneInfo.spawn;
  let e = null;
  if (group) for (const d of cloudRoster()) spawnUnit(d);
  else e = spawnEnemy(kind, sandbox ? S.enemyRealm : R_JIDI, kind === 'zhaoling' ? 3 : 0, V3(sx, 0, sz - 15));   // 同境(筑基)对决: 傀儡=初期, 赵凌=圆满+青云心法二层
  resetActor(P); P.q = null; P.shieldHeld = false; P.jadeHeld = false; P.qiHeld = false; S.assist = gongfaLv(P, 'guanwei') > 0;
  P.pos.set(sx, terrainH(sx, sz), sz); P.yaw = Math.PI; cam.yaw = 0;
  if (airOnly()) { P.fly = true; P.onGround = false; P.pos.y += 4; } cam.pitch = -.12; cam.snap = true;
  if (e) { e.rig.root.visible = true; e.rig.root.scale.setScalar(1); }
  S.group = group; S.hasFoes = true; S.eAlive = ACTORS.filter(x => x.team === 'e').length; S.endT = 1.8;
  S.mode = 'fight'; S.ready = sandbox ? .5 : 2.0; S.fightT = 0; S.hintT = 0; S.barkLast = -99; S.barkT = 0; $('bark').style.opacity = 0;
  S.script = null;
  if (group) {
    const b = L2.barks || {}, sc = [];
    if (b.start) b.start.forEach((l, i) => sc.push({ t: .5 + i * 2.6, who: l[0], text: l[1], done: false }));
    if (b.minion) b.minion.forEach((l, i) => sc.push({ t: 6.5 + i * 3, who: l[0], text: l[1], done: false }));
    S.script = sc;
  }
  $('hud').style.display = 'block'; $('bossbar').style.display = group ? 'none' : 'block'; $('units').style.display = group ? 'flex' : 'none';
  $('pl').style.display = 'block'; $('dlg').style.display = 'none'; $('cross').style.display = 'block'; $('status').style.display = 'block';
  if (e) $('bossname').innerHTML = e.name + `<small>${realmLabel(e)}</small>`;
  if (group) banner(sandbox ? '演武场 · 云海群战' : '第二章 · 云海群战');
  else if (!sandbox) banner(kind === 'puppet' ? '第一关 · 试炼木傀儡（教学）' : '第二关 · 内门执事 赵凌');
  else hint(`演武场：T 切换自己的修为 · Y 切换对手境界（现为${realmLabel(e)}）· N 青云心法+1 · M 聚云诀+1 · , 观微诀+1 · U 切换广场/云海（现为${S.scene === 'plaza' ? '广场' : '云海'}）· O 云海群战 · X 聚云（需聚云诀）· Z 黑煞真气 · / 切换第二防御位（玉盾↔黑煞真气）· L 飞剑↔控水珠 · I 破雾/破雾掌（1/2 施放）· P 雾都心法 · B 功法栏`, 10, true);
}
function retry() { $('screen').classList.add('hide'); startFight(S.fightKind, S.sandbox); }
function showDefeat() {
  if (S.mode !== 'dead') return;
  const s = $('screen'); s.classList.remove('hide');
  s.innerHTML = '<h1 style="font-size:56px">道心受挫</h1><h2>剑未折，人可再来</h2><button id="retryBtn">再 试 一 次</button><p style="margin-top:18px;font-size:14px">（或按 R）</p>';
  $('retryBtn').onclick = retry;
  if (QY.journey && QY.journey.active && !S.sandbox) QY.journey.onDefeat(s);      // 追加「回宗门地图」
}
function showEnd() {
  S.mode = 'end'; $('hud').style.display = 'none';
  levelGongfa(P, 'qingyun', 1);         // 试剑通过: 青云心法精进一层(剧情奖励示例)
  const q = gongfaLv(P, 'qingyun');
  const s = $('screen'); s.classList.remove('hide');
  s.innerHTML = `<h1 style="font-size:60px">序 章 · 终</h1><h2>—— 筑基之后，便是结丹；结丹之后，方见元婴 ——</h2><p>外门试剑已过，内门之路刚刚开始。<br>青云心法精进至第${NUMS[q]}层（飞剑威力、气血提升）。<br>后续：宗门任务、体术辅修、更多法宝、结丹期试炼、群战……</p><button id="ch2Next">继 续 · 第 二 章 　云 海</button><button class="sub" onclick="location.reload()">重 来</button>`;
  $('ch2Next').onclick = startChapter2;
}
function showEnd2() {
  S.mode = 'end'; $('hud').style.display = 'none'; $('units').style.display = 'none';
  const q = gongfaLv(P, 'qingyun');
  const s = $('screen'); s.classList.remove('hide');
  s.innerHTML = `<h1 style="font-size:60px">第 二 章 · 终</h1><h2>—— 云海之下，更深处的黑暗 ——</h2><p>陆沉习得功法《聚云诀》（按 <kbd>X</kbd>）：以法力聚云成雾，遮蔽视线；层数越高，云团越大、持续越久。<br>结丹以下的雾遮得住视线，却遮不住更高境界的神识；雾能藏身，也会误己。<br>青云心法精进至第${NUMS[q]}层。</p><button onclick="location.reload()">重 来</button>`;
}
function startChapter2() {      // 第二章开场(标题界面直进 / 第一章结束后继续): 筑基后期 + 青云心法 2 层 + 无聚云
  goFullscreen(); audio() && ac.resume && ac.resume(); $('screen').classList.add('hide');
  S.storyList = STORY2; S.step = 0; S.sandbox = false; P.gongfa = [{ id: 'qingyun', lv: 2 }, { id: 'guanwei', lv: 1 }]; P.realm = R_JIDI; P.stage = 2; removeEnemies();
  applyRealm(); P.hp = P.maxHp; P.ling = P.maxLing; nextStep();
}
function startChapter1() { goFullscreen(); audio() && ac.resume && ac.resume(); $('screen').classList.add('hide'); S.storyList = null; S.step = 0; P.gongfa = [{ id: 'qingyun', lv: 1 }, { id: 'guanwei', lv: 1 }]; P.realm = R_JIDI; P.stage = 0; removeEnemies(); if (S.scene !== 'plaza') loadScene('plaza'); resetActor(P); applyRealm(); nextStep(); }
$('startBtn').onclick = startChapter1;
$('ch2Btn').onclick = startChapter2;
$('freeBtn').onclick = () => { goFullscreen(); audio() && ac.resume && ac.resume(); $('screen').classList.add('hide'); S.storyList = null; S.sandboxScene = 'plaza'; P.gongfa = [{ id: 'qingyun', lv: 1 }, { id: 'guanwei', lv: 1 }, { id: 'juyun', lv: 1 }]; startFight('puppet', true); };

/* ================= HUD: 神识 ================= */
const thrEls = []; for (let i = 0; i < 12; i++) { const d = document.createElement('div'); d.className = 'thr'; d.innerHTML = '<div class="ring"></div><span></span>'; $('thr').appendChild(d); thrEls.push(d); }
const cued = new Set(); const hudItems = [];
function projectHud(pos, out) {
  _tv.copy(pos).project(camera); let x = _tv.x, y = _tv.y; const behind = _tv.z > 1;
  const inside = !behind && Math.abs(x) < .95 && Math.abs(y) < .92; let edge = false;
  if (behind) { x = -x; y = -y; }
  const m = Math.max(Math.abs(x) / .9, Math.abs(y) / .85);
  if (m > 1 || behind) { x /= Math.max(m, .001); y /= Math.max(m, .001); edge = true; }
  out.px = (x * .5 + .5) * innerWidth; out.py = (-y * .5 + .5) * innerHeight; out.on = inside; out.edge = edge; return out;
}
const _ph = {};
const esEls = []; for (let i = 0; i < 8; i++) { const d = document.createElement('div'); d.className = 'es'; d.innerHTML = '<i></i><span></span>'; $('hud').appendChild(d); esEls.push(d); }
// 神识开启时: 自己在飞的飞剑/云雾束/剑气上各挂一个小青色菱形标记(池化 6 个, 神识关闭时整批隐藏后不再有任何开销)
{ const st = document.createElement('style'); st.textContent = '.my{position:absolute;display:none;pointer-events:none;transform:translate(-50%,-50%)}.my i{display:block;width:9px;height:9px;border:2px solid #7fe9ff;transform:rotate(45deg);background:rgba(127,233,255,.28);box-shadow:0 0 6px rgba(127,233,255,.8)}'; document.head.appendChild(st); }
const myEls = []; for (let i = 0; i < 6; i++) { const d = document.createElement('div'); d.className = 'my'; d.innerHTML = '<i></i>'; $('hud').appendChild(d); myEls.push(d); } let myShown = 0;
function updateMyMarks(sense) {
  let n = 0;
  if (sense) for (let i = 0; i < WEAPONS.length && n < myEls.length; i++) {
    const w = WEAPONS[i]; if (w.owner !== P || w.team !== 'p' || w.state !== 'fly') continue;
    const p = projectHud(w.pos, _ph); if (!p.on) continue;
    const el = myEls[n++]; if (el._d !== 1) { el._d = 1; el.style.display = 'block'; }
    const lx = Math.round(p.px), ly = Math.round(p.py); if (el._x !== lx) { el._x = lx; el.style.left = lx + 'px'; } if (el._y !== ly) { el._y = ly; el.style.top = ly + 'px'; }
  }
  if (!n && !myShown) return;
  for (let k = n; k < myShown; k++) if (myEls[k]._d !== 0) { myEls[k]._d = 0; myEls[k].style.display = 'none'; }
  myShown = n;
}
function thrSet(el, cls, size, txt) {
  if (el._c !== cls) { el._c = cls; el.className = cls; }
  if (el._s !== size) { el._s = size; el.firstChild.style.width = el.firstChild.style.height = size + 'px'; }
  if (el._t !== txt) { el._t = txt; el.lastChild.textContent = txt; }
}
function updateThreatHud() {
  const fighting = S.mode === 'fight', sense = S.assist && fighting && !P.dis; let anyWin = false; hudItems.length = 0;
  // 神识开 → 全部来袭法宝带时机圈(含视野外) + 其余敌方飞行法宝小点; 神识关/被扰 → 只标出视野内可见(未被雾遮)的敌方法宝(无时机信息)
  if (fighting) {
    for (let i = 0; i < WEAPONS.length && hudItems.length < 12; i++) {
      const w = WEAPONS[i]; if (w.state !== 'fly' || w.team === 'p' || posHidden(w.pos, P)) continue;
      let th = null; if (sense) for (let k = 0; k < P.nThr; k++) if (P.threats[k].w === w) { th = P.threats[k].blind ? null : P.threats[k]; break; }
      hudItems.push({ pos: w.pos, th, w });
    }
  }
  for (let i = 0; i < thrEls.length; i++) {
    const el = thrEls[i], it = hudItems[i]; if (!it) { if (el._d !== 0) { el._d = 0; el.style.display = 'none'; } continue; }
    const p = projectHud(it.pos, _ph), th = it.th;
    if (!th && !p.on) { if (el._d !== 0) { el._d = 0; el.style.display = 'none'; } continue; }
    if (el._d !== 1) { el._d = 1; el.style.display = 'block'; }
    { const lx = Math.round(p.px), ly = Math.round(p.py); if (el._x !== lx) { el._x = lx; el.style.left = lx + 'px'; } if (el._y !== ly) { el._y = ly; el.style.top = ly + 'px'; } }
    if (!th) { thrSet(el, 'thr plain', 16, ''); continue; }
    const win = th.eta >= .08 && th.eta <= .36, late = th.eta < .08, queued = P.q && P.q.tw === th.w;
    thrSet(el, 'thr' + (win ? ' win' : late ? ' late' : '') + (p.edge ? ' edge' : ''), Math.round(30 + clamp(th.eta, 0, 1.5) * 80), queued ? '待发' : win ? '防御!' : late ? '迟' : '·');
    if (win) { anyWin = true; if (!th.w.warned) { th.w.warned = true; sfx.cue(); } }
  }
  $('timing').style.opacity = anyWin ? 1 : 0;
  updateMyMarks(sense);
  // 神识感知: 敌/友位置标记(屏幕内菱形+距离, 屏幕外贴边); 神识关闭/被扰/目标在更高境界的云里 → 仅显示屏幕内可见(未被雾遮)的敌人
  let n = 0;
  if (fighting) for (let i = 1; i < ACTORS.length && n < esEls.length; i++) {
    const B = ACTORS[i]; if (B.dead || B.gone) continue;
    const full = sense && senseOK(P, B);
    if (!full && (B.hid || B.team === P.team || !S.group)) continue;
    const p = projectHud(_f6.set(B.chest.x, B.chest.y + 1.2, B.chest.z), _ph);
    if (!full && !p.on) continue;
    const el = esEls[n++]; if (el._d !== 1) { el._d = 1; el.style.display = 'block'; } { const lx = Math.round(p.px), ly = Math.round(p.py); if (el._x !== lx) { el._x = lx; el.style.left = lx + 'px'; } if (el._y !== ly) { el._y = ly; el.style.top = ly + 'px'; } }
    const cls = 'es' + (B.team === P.team ? ' ally' : '') + (p.edge ? ' edge' : (p.on ? ' near' : '')); if (el._c !== cls) { el._c = cls; el.className = cls; }
    const lab = Math.round(P.pos.distanceTo(B.pos)) + ' 丈'; if (el._t !== lab) { el._t = lab; el.lastChild.textContent = lab; }
  }
  for (; n < esEls.length; n++) if (esEls[n]._d !== 0) { esEls[n]._d = 0; esEls[n].style.display = 'none'; }
  const warn = fighting && P.dis ? 1 : 0; if (hudCache.warn !== warn) { hudCache.warn = warn; $('sensewarn').style.opacity = warn; }
}
/* 多单位面板: 群战时替代 #bossbar, 每个非玩家角色一行(名字+境界+气血+法力); 盟友蓝绿、敌人红、已死变灰 */
const uRows = [];
function updateUnits() {
  const el = $('units'); let n = 0;
  if (S.group && S.mode !== 'title') for (let i = 1; i < ACTORS.length; i++) {
    const A = ACTORS[i]; if (A.gone) continue;
    let r = uRows[n]; if (!r) { const d = document.createElement('div'); d.innerHTML = '<div class="un"><b></b><small></small></div><div class="bar"><i class="uh"></i></div><div class="bar lg"><i class="ul"></i></div><div class="bar lg"><i class="uq"></i></div>'; el.appendChild(d); r = uRows[n] = { d, nm: d.firstChild.firstChild, tg: d.firstChild.lastChild, h: d.children[1].firstChild, l: d.children[2].firstChild, q: d.children[3].firstChild, id: -1, c: '', hv: '', lv: '', qv: '' }; }
    n++; if (r.d.style.display === 'none') r.d.style.display = '';
    if (r.id !== A.id) { r.id = A.id; r.nm.textContent = A.name; r.tg.textContent = realmLabel(A); }
    const cls = 'u ' + (A.team === P.team ? 'ally' : 'foe') + (A.dead ? ' dead' : ''); if (r.c !== cls) { r.c = cls; r.d.className = cls; }
    const hv = (clamp(A.hp / A.maxHp, 0, 1) * 100).toFixed(0) + '%', lv = (clamp(A.ling / A.maxLing, 0, 1) * 100).toFixed(0) + '%';
    const qv = (clamp(A.qi / A.maxQi, 0, 1) * 100).toFixed(0) + '%'; if (r.qv !== qv) { r.qv = qv; r.q.style.width = qv; }
    if (r.hv !== hv) { r.hv = hv; r.h.style.width = hv; } if (r.lv !== lv) { r.lv = lv; r.l.style.width = lv; }
  }
  for (let i = n; i < uRows.length; i++) uRows[i].d.style.display = 'none';
}
const hudCache = {};
function setT(id, s) { if (hudCache[id] !== s) { hudCache[id] = s; $(id).textContent = s; } }
function setW(id, v) { const s = (clamp(v, 0, 1) * 100).toFixed(1) + '%'; if (hudCache[id] !== s) { hudCache[id] = s; $(id).style.width = s; } }
const STAT = { el: null, chips: new Map(), alt: null };
const STAT_DEF = {      // 状态: [字, 类型, tooltip]
  bind: ['缚', 'bad', '束缚'], broken: ['散', 'warn', '云散'], ride: ['云', 'good', '腾云'], sense: ['识', 'good', '神识'], mist: ['雾', 'good', '云中'],
  slow: ['水', 'bad', '水汽减速'], heal: ['润', 'good', '水润回血'], dry: ['竭', 'warn', '法力枯竭'], hurt: ['创', 'warn', '受创'], guard: ['盾', 'good', '举盾'],
  wind: ['罡', 'warn', '罡风'], warn: ['风', 'bad', '高空风'], layer: ['层', 'good', '云层'],
};
function statusBar() {          // 状态栏: 圆形图标(一个字 + 环形倒计时), 居中在技能栏上方, 不挡血条; 只在变化时改 DOM
  if (!STAT.el) {
    const st = document.createElement('style');
    st.textContent = '#statusbar{position:fixed;right:26px;bottom:84px;display:flex;gap:9px;align-items:center;z-index:6;pointer-events:none}#statusbar .stc{position:relative;width:32px;height:32px;border-radius:50%;display:flex;align-items:center;justify-content:center;font:17px KaiTi,STKaiti,serif;color:#fff;background:conic-gradient(var(--c) calc(var(--p,1)*360deg),rgba(255,255,255,.14) 0);text-shadow:0 0 4px #000}#statusbar .stc::before{content:"";position:absolute;inset:3px;border-radius:50%;background:rgba(10,18,28,.9);z-index:0}#statusbar .stc b{position:relative;z-index:1;font-weight:normal}#statusbar .stc small{position:absolute;z-index:2;bottom:-12px;left:50%;transform:translateX(-50%);font:10px sans-serif;color:#dfe9f5;text-shadow:0 0 3px #000;white-space:nowrap}#statusbar .stc.bad{--c:#5ab4ff}#statusbar .stc.good{--c:#8be0a8}#statusbar .stc.warn{--c:#ff7a6a;animation:stblink .8s infinite}@keyframes stblink{50%{opacity:.55}}#statusbar .alt{font:12px KaiTi,STKaiti,serif;color:#dfe9f5;letter-spacing:1px;margin-left:4px;text-shadow:0 0 4px #000}#bindov{position:fixed;inset:0;pointer-events:none;opacity:0;transition:opacity .25s;background:radial-gradient(ellipse at center,rgba(60,140,220,0) 45%,rgba(60,140,220,.42) 100%);z-index:5}';
    document.head.appendChild(st);
    STAT.el = document.createElement('div'); STAT.el.id = 'statusbar'; document.body.appendChild(STAT.el);
    STAT.ov = document.createElement('div'); STAT.ov.id = 'bindov'; document.body.appendChild(STAT.ov);
    STAT.alt = document.createElement('span'); STAT.alt.className = 'alt'; STAT.el.appendChild(STAT.alt);
  }
  const show = S.mode === 'fight' || S.mode === 'wait';
  const on = {};          // id -> [进度0..1, 角标文字]
  if (show) {
    const sk = QY.sky; let layer = null, zone = '';
    if (sk) { layer = sk.layerAt(P.pos.y); zone = sk.zone(P.pos.y); }
    if (P.bind > 0) on.bind = [P.bind / (P.bindMax || 1), P.bind.toFixed(1)];
    if (P.cloudBroken && !P.fly) on.broken = [1, ''];
    else if (P.fly && !airOnly()) on.ride = [1, ''];
    if (S.assist) on.sense = [1, ''];
    if (P.mist) on.mist = [1, ''];
    if (P.mslow) on.slow = [1, '']; if (P.mheal) on.heal = [1, ''];
    if (P.dry) on.dry = [1, '']; if (P.stagger > 0) on.hurt = [Math.min(1, P.stagger), '']; if (P.shieldUp) on.guard = [1, ''];
    if (zone === 'wind') on.wind = [1, '-' + (sk.windRate(P.pos.y) * 100).toFixed(1) + '%']; else if (zone === 'warn') on.warn = [1, '']; else if (layer) on.layer = [1, ''];
  }
  for (const id in on) {
    let c = STAT.chips.get(id);
    if (!c) { const d = STAT_DEF[id]; const el = document.createElement('div'); el.className = 'stc ' + d[1]; el.title = d[2]; el.innerHTML = '<b>' + d[0] + '</b><small></small>'; c = { el, sm: el.lastChild, t: '', p: -1, shown: false }; STAT.chips.set(id, c); }
    if (!c.shown) { STAT.el.insertBefore(c.el, STAT.alt); c.shown = true; }
    const p = Math.round(on[id][0] * 50) / 50; if (p !== c.p) { c.p = p; c.el.style.setProperty('--p', p); }
    if (on[id][1] !== c.t) { c.t = on[id][1]; c.sm.textContent = c.t; }
  }
  for (const [id, c] of STAT.chips) if (c.shown && !on[id]) { c.el.remove(); c.shown = false; }
  const alt = show && P.fly ? '高 ' + Math.round(P.pos.y / 5) * 5 : ''; if (alt !== STAT.altT) { STAT.altT = alt; STAT.alt.textContent = alt; }
  STAT.ov.style.opacity = show && P.bind > 0 ? .55 + Math.sin(S.time * 6) * .15 : 0;
}
function updateHud(real) {
  statusBar();
  const e = S.enemy; updateUnits();
  if (e && S.mode !== 'title' && !S.group) {
    setW('bossHp', e.hp / e.maxHp); setW('bossPoise', e.ling / e.maxLing);
    const bw = $('bweap'), ws = e.swords;
    if (bw.children.length !== ws.length) bw.innerHTML = ws.map(() => '<div class="wb"><i></i></div>').join('');
    ws.forEach((w, i) => { const i2 = bw.children[i].firstChild; i2.style.width = (durQ(w) * 100) + '%'; i2.style.background = w.broken ? '#555' : `hsl(${durQ(w) * 110},70%,50%)`; });
  }
  setW('pHp', P.hp / P.maxHp); setW('pLing', P.ling / P.maxLing); setW('pQi', P.qi / P.maxQi); { const cv = P.qiConv > 0 ? 1 : 0; if (hudCache.qcv !== cv) { hudCache.qcv = cv; $('pQi').classList.toggle('conv', !!cv); } }
  const run = MISC.BASE_RUN * P.st.spd; setT('spd', `遁速 ${run.toFixed(1)}${P.dashing ? ' → ' + (run * 1.7).toFixed(1) : ''}`);
  const cd = (id, v, m) => { const em = $(id).querySelector('em'); const s = (clamp(v / m, 0, 1) * 100).toFixed(0) + '%'; if (hudCache[id + 'c'] !== s) { hudCache[id + 'c'] = s; em.style.height = s; } };
  const AL = atkList(P); cd('skS', AL.some(s => s.state === 'orbit' && !s.broken) ? 0 : 1, 1); cd('skD', P.shieldCd, 1.3); cd('skJ', P.shieldCd, 1.3); cd('skQ', P.shieldCd, 1.3); cd('skB', P.blinkCd, 1.6); cd('skW', P.waveCd, 2.2); cd('skM', P.mistCd, FABAO.mist.cd); cd('skP', P.beamCd, FABAO.pofog.cd); cd('skH', P.palmCd, FABAO.palm.cd);
  for (const [id, on] of [['skP', P.loadout.pofog], ['skH', P.loadout.palm]]) { const v = on ? '' : 'none'; if (hudCache[id + 'v'] !== v) { hudCache[id + 'v'] = v; $(id).style.display = v; } }
  { const sm = P.loadout.mist ? '' : 'none'; if (hudCache.skM !== sm) { hudCache.skM = sm; $('skM').style.display = sm; } }
  { const nm = P.loadout.swords > 0 ? '飞剑' : '控水珠'; if (hudCache.skSn !== nm) { hudCache.skSn = nm; $('skS').firstChild.textContent = nm; } }
  setT('skSu', AL.filter(s => s.state === 'orbit' && !s.broken).length + '/' + AL.length);
  setT('pnums', `气血 ${Math.ceil(P.hp)}/${P.maxHp}　法力 ${Math.floor(P.ling)}/${Math.floor(P.maxLing)}${P.manaLock > 0 ? '　法力枯竭' : ''}　真气 ${Math.ceil(P.qi)}/${Math.round(P.maxQi)}${P.qiConv > 0 ? ' 转' : ''}`);
  $('pLing').classList.toggle('dry', P.manaLock > 0);
  $('skD').classList.toggle('on', P.shieldUp && P.defKind === 'sword'); $('skJ').classList.toggle('on', P.shieldUp && P.defKind === 'jade'); $('skQ').classList.toggle('on', P.shieldUp && P.defKind === 'qi');
  { const a = P.loadout.qi ? '' : 'none', b = P.loadout.jade ? '' : 'none'; if (hudCache.skQ !== a) { hudCache.skQ = a; $('skQ').style.display = a; } if (hudCache.skJv !== b) { hudCache.skJv = b; $('skJ').style.display = b; } }
  const durBar = (id, v, broken) => { const b = $(id).querySelector('.db'); const s = (clamp(v, 0, 1) * 100).toFixed(0) + '%'; if (hudCache[id + 'd'] !== s) { hudCache[id + 'd'] = s; b.style.width = s; b.style.background = `hsl(${clamp(v, 0, 1) * 110},70%,50%)`; } $(id).classList.toggle('broken', !!broken); };
  durBar('skS', AL.reduce((a, s) => a + s.dur / s.maxDur, 0) / (AL.length || 1), AL.every(s => s.broken));
  durBar('skD', P.def.shield.dur / P.def.shield.maxDur, P.def.shield.broken); durBar('skJ', P.def.jade.dur / P.def.jade.maxDur, P.def.jade.broken); durBar('skQ', P.def.qi.dur / P.def.qi.maxDur, P.def.qi.broken);
  setT('status', `${airOnly() ? '云海·全程空战 (空格升 / C 降 · 腾空不耗法力)' : P.fly ? '腾空中 (F 落 / C 降)' : '步行 (空中再按空格 / F 腾空)'} · ${cam.fp ? '第一人称' : '第三人称'} (V) · 神识${S.assist ? (P.dis ? '受扰' : '开') : '关'} (G，耗法力${gongfaLv(P, 'guanwei') ? '' : '，未习得观微诀'})${P.loadout.mist ? ' · 聚云 (X)' : ''} · 碰撞箱${S.showHit ? '显示' : '隐藏'} (H)${cam.locked ? '' : ' · 点击画面锁定鼠标'}`);
  { const on = S.assist, st = on ? (P.dis ? 'dis' : 'on') : 'off'; if (hudCache.sst !== st) { hudCache.sst = st; const el = $('sensestate'); el.className = st; el.textContent = st === 'off' ? (gongfaLv(P, 'guanwei') ? '神识 关' : '神识 未习') : st === 'dis' ? '神识 开 · 受扰' : '神识 开'; } }
  $('cross').classList.toggle('shield', P.shieldUp);
  {          // 御剑 HUD(DOM 固定, 仅在数值变化时写): 暗角 + 金环准星 + 法力条 + 剩余时间 + 速度流线
    const cw = P.ctlW, c = cw && cw.ctl, on = c ? 1 : 0;
    if (hudCache.ctl !== on) { hudCache.ctl = on; $('ctlhud').classList.toggle('on', !!on); }
    if (c) {
      setW('ctlMana', P.ling / P.maxLing); setT('ctlT', Math.max(0, FABAO.ctrl.dur - c.t).toFixed(1) + ' 秒 · 速 ×' + c.k.toFixed(1));
      { const lk = P.lock && lockValid(P.lock), aim = !!(lk && cw.dir.angleTo(_tv.subVectors(P.lock.chest, cw.pos).normalize()) < .14); if (hudCache.ctlA !== aim) { hudCache.ctlA = aim; $('ctlhud').classList.toggle('aim', aim); } }
      const sp = Math.round(clamp((c.k - .5) * .55 + (P.ctlBoost ? .25 : 0), 0, 1) * 20) / 20; if (hudCache.ctlS !== sp) { hudCache.ctlS = sp; $('ctlstreak').style.opacity = sp; }
    }
  }
  let ov = 0; if (MIST_N) for (let i = 0; i < MISTS.length; i++) { const m = MISTS[i]; if (!m.on) continue; const d = camera.position.distanceTo(m.c); ov = Math.max(ov, clamp((1 - d / m.r) * 2.5, 0, 1) * Math.min(1, m.age / 1.2, m.life / 1.5)); }
  ov = Math.round(ov * 55) / 100; if (hudCache.mov !== ov) { hudCache.mov = ov; $('mistov').style.opacity = ov; }
  if (S.barkT > 0) { S.barkT -= real; if (S.barkT <= 0) $('bark').style.opacity = 0; }
  if (S.hintT > 0) { S.hintT -= real; if (S.hintT <= 0) $('hint').style.opacity = 0; }
}

/* ================= 主循环 ================= */
const clock = new T.Clock();
function frame() {
  requestAnimationFrame(frame);
  const rd = clock.getDelta(); QUAL.tick(rd);
  const t0 = performance.now(); stepGame(Math.min(rd, .05), true); QUAL.cpu = QUAL.cpu * .9 + (performance.now() - t0) * .1;
}
function stepGame(real, doRender) {      // 一帧逻辑(可脱离渲染单独推进, 便于自动化测试)
  updateDialogue(real);
  const fighting = S.mode === 'fight' && S.ready <= 0;
  if (S.freeze > 0) S.freeze -= real; else {
    if (S.slowT > 0) { S.slowT -= real; if (S.slowT <= 0) S.slow = 1; }
    const dt = real * S.slow; S.time += dt;
    if (S.mode === 'fight' && S.ready > 0) S.ready -= dt;
    updateMists(dt); updatePlayer(dt); updateEnemy(dt); updateWeapons(dt, fighting);
    if (fighting) computeThreats(P); else P.nThr = 0;
    if (S.mode === 'fight' && S.hasFoes && S.eAlive === 0 && !P.dead) {         // 所有敌人倒下 → 胜利进入下一步剧情
      S.endT -= real;
      if (S.endT <= 0) {
        if (S.sandbox) startFight(S.fightKind || 'puppet', true);
        else { for (let i = 1; i < ACTORS.length; i++) goneActor(ACTORS[i]); S.mode = 'wait'; nextStep(); }
      }
    }
    if (S.mode === 'fight' && S.ready <= 0) {
      S.fightT += dt; runScript();
      if (!S.sandbox && S.fightKind === 'puppet') { for (const [t, txt] of HINTS) if (S.fightT >= t && S.fightT < t + .1 && S.hintT <= 0) hint(txt, 6.5); }
      else if (!S.sandbox && S.group) { for (const [t, txt] of HINTS2) if (S.fightT >= t && S.fightT < t + .1 && S.hintT <= 0) hint(txt, 8); }
    }
    updateParticles(dt); if (QY.vfx) QY.vfx.update(dt, S.assist && S.mode === 'fight'); if (world && world.update) world.update(dt, S.time);
    if (npcRoot.visible) for (let i = 0; i < npcs.length; i++) npcs[i].update(dt, { speed: 0, glow: 0 });
    sun.position.set(P.pos.x + sunOff.x, sunOff.y, P.pos.z + sunOff.z); sun.target.position.set(P.pos.x, 0, P.pos.z);
  }
  updatePlayerVisual(real);
  S.shake = Math.max(0, S.shake - real * 2.2);
  updateCamera(real);
  updateLock(real); updateThreatHud(); updateHud(real);
  updateTexts(real);
  if (QY.journey) QY.journey.update(real);
  if (STY) STY.update(real);
  if (QY.sky) QY.sky.update(camera, P.pos.y, real, S.mode === 'fight' || S.mode === 'wait' || S.mode === 'dead');
  if (doRender && S.mode !== 'map') renderer.render(scene, camera);
}
applyRealm(); frame();
QY.tune = { SKY: QY.sky, REALMS, STAGES, FABAO, SLOTS, MISC, L1, L2, S, P, ACTORS, voicePlay, bark, breakCloud, cloudCast,
  apply() { for (const A of ACTORS) { const f = A.maxHp ? A.hp / A.maxHp : 1; calcStats(A); A.hp = Math.min(A.maxHp, Math.max(A.dead ? 0 : 1, f * A.maxHp)); A.ling = Math.min(A.ling, A.maxLing); } },
  refill() { for (const A of ACTORS) if (!A.dead) { A.hp = A.maxHp; A.ling = A.maxLing; } },
  setRealm(i, st) { P.realm = i; P.stage = st; applyRealm && applyRealm(); } };
/* ---- 开放世界流程钩子(journey.js 使用) ---- */
function showDialogue(lines, onDone, keep) { if (!lines || !lines.length) { if (onDone) onDone(); return; } startDialogue(lines, keep); dlg.onDone = onDone || null; }
function setAudience(on) {       // 广场观众 + 沈长老(仅考试时需要): 城内模式关闭, 同时摘/复碰撞柱
  const v = !!on && S.scene === 'plaza'; npcRoot.visible = v;
  for (const c of npcCol) { const i = QY.colliders.indexOf(c); if (v) { if (i < 0) QY.colliders.push(c); } else if (i >= 0) QY.colliders.splice(i, 1); }
}
function journeyReset() {         // 回地图/进城前: 清敌人、复位玩家
  removeEnemies(); resetActor(P); P.dead = false; P.q = null; P.shieldHeld = P.jadeHeld = P.qiHeld = false; S.assist = false; S.sandbox = false; S.script = null; S.group = false; S.hasFoes = false;
  P.hp = P.maxHp; P.ling = P.maxLing; P.fly = false; P.onGround = true; $('mistov').style.opacity = 0; $('sensewarn').style.opacity = 0;
  $('screen').classList.add('hide'); $('dlg').style.display = 'none'; try { QY.voice && QY.voice.stop(); } catch (e) {}
}
QY.game = { S, P, ACTORS, cam, keys, camera, scene, startFight, startChapter1, startChapter2, loadScene, applyRealm, showDialogue, setAudience, journeyReset, goFullscreen, audio: () => { audio() && ac.resume && ac.resume(); },
  setMode(m) { S.mode = m; }, advance: advanceDialogue, angLerp, terrainH, levelGongfa, realmLabel, R_JIDI, sceneInfo, get npcRoot() { return npcRoot; }, hideHud() { $('hud').style.display = 'none'; $('dlg').style.display = 'none'; } };
window.__g = { renderer, stepGame, scene, camera, playerRig, S, P, cam, REALMS, STAGES, ACTORS, WEAPONS, MISTS, startFight, nextStep, pressAct, blinkActor, fireWave, fireSword, raiseGuard, spawnEnemy, spawnUnit, applyRealm, aimDir, calcStats, hurtActor,
  meleeSlash, meleeTarget, meleeResolve, hbDist, shieldHit, hitDur, defHit, durTick, MISC, sfx, resetActor, aimPoint, castMist, canSee, senseOK, blindTo, loadScene, startChapter2, barkKey, bark, GONGFA, FABAO, sceneInfo, keys, STORY2, goneActor, ctlStart, ctlStop, perfectRider };
})();
