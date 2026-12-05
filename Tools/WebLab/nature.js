// 青云 · 自然效果台: 山溪从崖上跌下成瀑 → 潭 → 石滩(急流, 绕石) → 缓流的宽水面 → 石桥下流走; 西岸一个带院墙的小院(石渠排水、台阶、积叶); 岸边银杏与枫。
// 效果都在 fx.js(流水 / 瀑布 / 风场 / 树 / 落叶 / 草), 这里只有这个场景的地形与摆放。建筑构件、材质、天空、后期来自 kit.js(不改它)。
// 移植要点: 本文件 = Unity 里的一个场景搭建脚本(仿 ShanmenModel.cs): hT / chan 是地形高度函数; LOW / UP / CH 三条中心线是唯一的事实来源 ——
//   地形按它挖河道, 水带按它铺, 烘焙图按它写水位, 落叶按它漂。换一个场景(观星楼的排水沟、山门的溪)只是换这几条线和 SURFS / TRAPS 两张表。
// 调试: LAB.view('a'..'g'), await LAB.snap('nature_x'), await LAB.seq('nature_x_seq', 6, .2), LAB.run(秒), LAB.tier('low'|'mid'|'high'), LAB.perf(), LAB.ball(true|false)。
// 注意: 行尾注释后面不要再跟语句。
import { THREE, scene, U as KU, camera, renderer, U, surfMat, put, box, cyl, ball, bar, lerp, sstep, fbm2, rnd, balustrade, lantern, peak, finish, makeLights, makePost, startLab, frame } from './kit.js';
import * as FX from './fx.js';
import { roadDist, beachDist } from './surf_nature.js';

// ---------------- 三条水的中心线: [x, z, 水面高, 半宽, 中心水深] ----------------
const Q = 1.2;      // 溪的流量 米³/秒: 各段流速 = Q / 断面
const UP = FX.makePath([[4, -70, 15.3, 1.8, .4], [-1, -55, 14.8, 2.0, .4], [2, -41, 14.35, 1.8, .35], [.5, -31, 14.1, 1.6, .3], [0, -25, 14, 1.5, .25]]);      // 崖上的溪 → 崖口
const LOW = FX.makePath([[0, -22.5, 0, 5, 1.5], [0, -14, 0, 8, 2.2], [.5, -8, 0, 6, 1.6], [2, -3.5, -.02, 2.4, .5], [4.5, 1, -.25, 1.7, .28], [5.5, 6, -.75, 2.2, .25], [3, 11.5, -1.15, 2.6, .35],
  [-1, 17, -1.3, 4.6, .9], [-3, 23, -1.32, 3.6, .8], [-1.5, 30, -1.4, 2.4, .45], [3, 40, -1.9, 2.2, .35], [6, 56, -2.6, 2.2, .4], [6, 72, -3.2, 2.2, .4]]);      // 潭 → 石滩 → 缓流 → 桥 → 下游
const CH = FX.makePath([[-30.4, 15.6, .5, .11, .05], [-12, 15.6, .44, .11, .05], [-9, 16.1, .2, .11, .05], [-4.7, 17.1, -.3, .11, .05]]);      // 院子南侧的石渠 → 出水口跌进溪里
const ROCKS = [[4.0, 2.2, .5], [5.7, 4.6, .65], [4.9, 7.6, .45], [3.4, 10.4, .55], [1.2, -5.2, .7], [2.4, 13.6, .4]];      // 水里的石头: x, z, 半径
const FALL = { x: 0, y: 14, z: -25, dx: 0, dz: 1, v0: 2.4, w: 2.6, H: 14 };

// ---------------- 路与滩: 全局参数(surf_nature.js), 地形着色器(种类 23)按它画, CPU 按它避开(草、石头) ----------------
// 每条 = [类型 0 石板 / 1 土路, 半宽, 石板边长, [x, z], ...]。Unity: 同样的数组由 C# 设成 _QYRoad / _QYRoadW。
const ROADS = [[0, 1.0, .85, [-9.4, 5.5], [-8.2, 10], [-6.9, 15], [-7.3, 20], [-10.6, 23.6], [-14.5, 24.6]], [0, 1.2, .9, [3.4, 24], [8, 24.5], [13, 22], [18, 17], [23, 10], [27, 2], [31, -6]], [1, .75, 1, [13, 22], [14, 17], [12.8, 12], [10.6, 8.6]]];
const BEACHES = [[8.6, 7, 1.7, 4.4]];
{ let k = 0; for (const [ty, hw, sz, ...pts] of ROADS) for (let i = 1; i < pts.length; i++, k++) { KU.uRoad.value[k].set(pts[i - 1][0], pts[i - 1][1], pts[i][0], pts[i][1]); KU.uRoadW.value[k].set(hw, ty, sz, 0); } KU.uRoadN.value = k;
  BEACHES.forEach((b, i) => KU.uBeach.value[i].set(...b)); KU.uBeachN.value = BEACHES.length; }
const offRoad = (x, z, m = .3) => roadDist(KU, x, z) > m && beachDist(KU, x, z) > m * .5;

// ---------------- 地形 ----------------
const cliffZ = (x) => -23.4 + 7 * (fbm2(x * .06 + 3, 1.7) - fbm2(3, 1.7));
function chan(P, x, z) {      // 河道断面: 抛物线河床 → 岸坡 → 远处并入起伏的地面(四周隆起成谷)
  const q = FX.nearest(P, x, z), d = q.d, bed = (fbm2(x * .9, z * .9) - .5) * .12;
  const prof = d < q.hw ? q.y - q.dp * (1 - (d / q.hw) ** 2) + bed : q.y + .55 * sstep(0, 1.6, d - q.hw) + bed;
  const rim = sstep(46, 74, Math.hypot(x, z - 4)) * 18 * (.6 + .8 * fbm2(x * .02 + 4, z * .02));
  const base = q.y + .9 + (fbm2(x * .035 + 9, z * .035 + 2) - .35) * 3.2 * sstep(2, 14, d - q.hw) + (fbm2(x * .15, z * .15) - .5) * .5 + rim;
  return lerp(prof, base, sstep(q.hw + .8, q.hw + 5, d));
}
function hT(x, z) {
  const zc = cliffZ(x) + (fbm2(x * .4 + 1, z * .4) - .5) * 1.2, ct = sstep(zc + .6, zc - 1.8, z);
  let h = ct <= 0 ? chan(LOW, x, z) : (ct >= 1 ? chan(UP, x, z) : lerp(chan(LOW, x, z), chan(UP, x, z), ct));
  h = lerp(.3, h, sstep(0, 5, Math.max(Math.abs(x + 21) - 10.6, Math.abs(z - 5) - 10.6)));      // 小院周围平整
  if (x > -32 && x < -3 && z > 13 && z < 19) { const c = FX.nearest(CH, x, z); if (c.d < .45 && !c.cap) h = Math.min(h, c.y - .14); }      // 石渠的沟槽
  return h;
}

// ---------------- 搭场景 ----------------
{ const g = new THREE.PlaneGeometry(144, 144, 288, 288); g.rotateX(-Math.PI / 2); const p = g.attributes.position; for (let i = 0; i < p.count; i++) p.setY(i, hT(p.getX(i), p.getZ(i))); g.computeVertexNormals(); put('rock', g); }
for (let i = 0; i < 16; i++) { const a = i / 16 * 6.2831853 + rnd() * .3, d = 170 + rnd() * 90, rb = 90 + rnd() * 70; peak('far', Math.cos(a) * d, -14, Math.sin(a) * d, rb, rb * (.28 + rnd() * .12), i * 3.7); }
function rock(x, y, z, r, sq = .7, mk = 'stoneR') {      // 一块石头: 圆球按噪声捏出棱角, 压扁
  const g = ball(1, 18, 13), p = g.attributes.position, sd = rnd() * 50;
  for (let i = 0; i < p.count; i++) { const vx = p.getX(i), vy = p.getY(i), vz = p.getZ(i), f = .7 + .6 * fbm2(vx * 1.3 + sd + vy, vz * 1.3 + vy * .7 + sd); p.setXYZ(i, vx * f * r, vy * f * r * sq, vz * f * r); }
  g.computeVertexNormals(); put(mk, g, x, y, z, rnd() * 6);
}
for (const [x, z, r] of ROCKS) rock(x, FX.nearest(LOW, x, z).y - .08, z, r * 1.12);
for (let i = 0; i < 70; i++) { const a = LOW[Math.floor(rnd() * (LOW.length - 40))], s = rnd() < .5 ? -1 : 1, L = s * (a[3] + (rnd() - .35) * 1.6), x = a[0] - a[7] * L, z = a[1] + a[6] * L, rr = .25 + rnd() * rnd() * 1.1; if (offRoad(x, z, rr + .3)) rock(x, hT(x, z) + .05, z, rr); }      // 岸边与滩上的石头
for (const [x, z, r] of [[-3.6, -21.6, 1.5], [3.9, -21.2, 1.8], [-5.5, -19.5, 1.0], [5.6, -18.6, .9], [1.6, -22.6, .8]]) rock(x, hT(x, z) + .3, z, r, .8, 'cliffR');      // 崖脚的大石
for (let i = 0; i < 26; i++) { const x = (rnd() - .5) * 60, z = cliffZ(x) + 1.5 + rnd() * 3; rock(x, hT(x, z), z, .4 + rnd() * 1.2, .7, 'cliffR'); }      // 崖下的崩积石
// 小院: 台基 + 铺地 + 西 / 北两面院墙(墙帽) + 东侧四级台阶 + 树池
put('plinth', box(20.4, .6, 20.4), -21, .3, 5); put('pave', box(20, .12, 20), -21, .84, 5);
put('wall', box(.6, 2.7, 20.6), -31, 2.25, 4.7); put('wall', box(17.3, 2.7, .6), -22.35, 2.25, -5); put('tile', box(.95, .26, 20.9), -31, 3.72, 4.7); put('tile', box(17.6, .26, .95), -22.35, 3.72, -5);
for (let k = 0; k < 4; k++) put('step', box(.4, .75 - k * .15, 8), -10.8 + k * .4, (.75 - k * .15) / 2, 5);
for (let i = 0; i < 10; i++) { const a = i / 10 * 6.2831853; put('stone', box(.5, .22, .24), -21 + Math.cos(a) * .85, 1.0, 5 + Math.sin(a) * .85, -a + Math.PI / 2); }
lantern(-13, -3, .9); lantern(-13, 13, .9);
// 石渠: 底石 + 两道帮石, 出水口下垫两块石
for (let i = 1; i < CH.length; i++) { const a = CH[i - 1], b = CH[i], nx = -(a[7]), nz = a[6];
  bar('stone', [a[0], a[2] - .1, a[1]], [b[0], b[2] - .1, b[1]], .46, .1);
  for (const s of [-1, 1]) bar('stone', [a[0] + nx * s * .18, a[2] + .01, a[1] + nz * s * .18], [b[0] + nx * s * .18, b[2] + .01, b[1] + nz * s * .18], .12, .2); }
put('stone', box(.5, 1.1, .5), -5.6, -.95, 16.85, .25); put('stone', box(.6, .7, .6), -7.2, -.3, 16.5, .25);
// 石桥: 两岸桥台 + 一圈拱石 + 桥面 + 望柱栏板
{ const cx = -3, z = 24, a = 3.7, b = 1.55;
  for (let i = 0; i < 14; i++) { const th = Math.PI * (i + .5) / 14; put('stone', box(.82, .42, 2.6), cx + a * Math.cos(th), -1.25 + b * Math.sin(th), z, 0, 0, Math.atan2(b * Math.cos(th), -a * Math.sin(th))); }
  put('stone', box(13.2, .3, 2.6), cx, .4, z); put('stone', box(3, 2.4, 2.6), cx - 5.1, -.85, z); put('stone', box(3, 2.4, 2.6), cx + 5.1, -.85, z); put('stone', box(7.6, .3, 2.5), cx, .12, z);
  for (let k = 0; k < 5; k++) for (const s of [-1.15, 1.15]) balustrade(-9.6 + k * 2.64, z + s, -9.6 + (k + 1) * 2.64, z + s, .55); }
// 树: 银杏三棵(院里一棵、桥头一棵、崖上一棵 —— 它的叶会随水漂过崖口), 枫三棵(潭边两棵、东岸一棵)
const LG = FX.newLeafSet(), LM = FX.newLeafSet();
FX.tree('ginkgo', -21, .9, 5, 12.5, LG); FX.tree('ginkgo', -10.5, hT(-10.5, 21) - .2, 21, 11, LG); FX.tree('ginkgo', 7, hT(7, -32) - .2, -32, 10, LG);
FX.tree('maple', 9.5, hT(9.5, -11) - .2, -11, 8.5, LM); FX.tree('maple', -10, hT(-10, -10) - .2, -10, 7.5, LM); FX.tree('maple', 9, hT(9, 13) - .2, 13, 8, LM);
for (const b of LG.blobs) b.col = [.5, .36, .06]; for (const b of LM.blobs) b.col = [.36, .09, .035];

// ---------------- 烘焙: 地面 / 水位 / 流速网格 + 两张贴图 ----------------
const SURFS = [{ x0: -31, x1: -11, z0: -5, z1: 15, y: .9 }, { x0: -31.35, x1: -30.65, z0: -5.35, z1: 15, y: 3.85, col: [.1, .11, .12] }, { x0: -31.35, x1: -13.7, z0: -5.35, z1: -4.65, y: 3.85, col: [.1, .11, .12] }, { x0: -9.6, x1: 3.6, z0: 22.7, z1: 25.3, y: .55 }];
for (let k = 0; k < 4; k++) SURFS.push({ x0: -11 + k * .4, x1: -10.6 + k * .4, z0: 1, z1: 9, y: .75 - k * .15 });
const TRAPS = [[-30.65, -4.65, -30.65, 15, 1, 0], [-30.65, -4.65, -13.7, -4.65, 0, 1], [-30.65, -4.65, -30.65, 0, 1, 0], [-30.65, -4.65, -26, -4.65, 0, 1], [-9.4, 1, -9.4, 9, 1, 0]];      // 墙根(西、北, 墙角算两遍)、台阶脚
for (let k = 0; k < 3; k++) TRAPS.push([-10.6 + k * .4, 1, -10.6 + k * .4, 9, 1, 0]);
const G = FX.bake({ cx: 0, cz: 0, size: 128, n: 256, hT, paths: [{ P: LOW, Q }, { P: UP, Q }, { P: CH, Q: .02, margin: 0 }], surfs: SURFS, blobs: [...LG.blobs, ...LM.blobs],
  colorAt: (x, z, h, sl) => sl > .9 ? [.2, .19, .17] : [.1, .14, .05] });
FX.FXU.uRockN.value = ROCKS.length; ROCKS.forEach((r, i) => FX.FXU.uRock.value[i].set(r[0], r[1], r[2], 0));

// ---------------- 材质 ----------------
const LIT = { litter: 1 };
const M = {
  rock: FX.wetExt(surfMat(23, 0x625c53, { bump: 1.3 }), { pebble: 1, ...LIT }), cliffR: FX.wetExt(surfMat(24, 0x6a655c, { bump: 2.2 })), far: surfMat(5, 0x625c53, { bump: 1 }), stoneR: FX.wetExt(surfMat(24, 0x86807a, { bump: 2 })), stone: FX.wetExt(surfMat(0, 0x7e7a72)),
  plinth: FX.wetExt(surfMat(2, 0x76726b, { blk: [1.2, .3], bump: 2 })), pave: FX.wetExt(surfMat(2, 0x85807a, { blk: [.9, .6] }), { puddle: 1, moss: 0, ...LIT }), step: FX.wetExt(surfMat(2, 0x7f7b74, { blk: [1.8, 100] }), LIT),
  wall: surfMat(16, 0xcfc8b8, { blk: [0, .5] }), tile: surfMat(0, 0x2a2f33), barkG: surfMat(0, 0x5a5146), barkM: surfMat(0, 0x3d2f26), glow: new THREE.MeshBasicMaterial({ color: new THREE.Color(1.6, 1.0, .45) }),
};
finish(M);

// ---------------- 水 ----------------
const up = FX.makeStream(UP, { hT, Q }), low = FX.makeStream(LOW, { hT, Q }), chw = FX.makeStream(CH, { depth: .05, speed: 1.1, margin: 0, nc: 4 });
const spout = { x: -4.7, y: -.3, z: 17.1, dx: CH[CH.length - 1][6], dz: CH[CH.length - 1][7], v0: 1.1, w: .2, H: 1.0 };
FX.FXU.uFallA.value[0].set(FALL.x + FALL.dx * FALL.v0 * 1.69, FALL.z + FALL.dz * FALL.v0 * 1.69, 2.6, 1); FX.FXU.uFallA.value[1].set(spout.x + spout.dx * .5, spout.z + spout.dz * .5, .45, .7);
const spray = FX.makeSpray({ ...FALL, max: 900 }), mist = FX.makeMist({ x: FALL.x, y: .2, z: FALL.z + FALL.v0 * 1.69, r: 2.2, max: 40 });
scene.add(up, low, chw, FX.makeFall({ ...FALL, seed: 0 }), FX.makeFall({ ...FALL, seed: 5.3, v0: 2.9, w: 2.0, dens: .75 }), FX.makeFall({ ...spout, seed: 2, dens: 1.5 }), spray, mist);

// ---------------- 树冠 / 草 / 芦苇 ----------------
const GK = { colA: [.72, .48, .05], colB: [.62, .56, .1], colC: [.34, .4, .08] }, MP = { colA: [.5, .07, .025], colB: [.68, .26, .04], colC: [.42, .2, .04] };
const canG = FX.makeCanopy(LG, FX.ginkgoGeo(), GK.colA, GK.colB, GK.colC), canM = FX.makeCanopy(LM, FX.mapleGeo(), MP.colA, MP.colB, MP.colC);
const inCourt = (x, z) => x > -32 && x < -9 && z > -6 && z < 16.5;
const grassPts = FX.grassTufts(260000, () => { const a = Math.random() * 6.2831853, r = Math.pow(Math.random(), .7) * 58; return [Math.cos(a) * r, Math.sin(a) * r + 4]; },
  (x, z) => { if (inCourt(x, z) || !offRoad(x, z, .3)) return false; const y = G.ground(x, z, -50); return !(G.water || G.out || G.ny < .82 || Math.abs(y - G.terrain(x, z)) > .01); }, (x, z) => G.terrain(x, z), .06, .42);      // 成丛成片(有疏有密, 露出地表)
const grass = FX.makeGrass(grassPts);
const reedPts = []; for (let k = 0; k < 2600; k++) { const i = 20 + Math.floor(Math.random() * 60) + (Math.random() < .7 ? 62 : 0), a = LOW[Math.min(LOW.length - 1, i)], s = Math.random() < .5 ? -1 : 1, L = s * a[3] * (.86 + .2 * Math.random()), cx = a[0] - a[7] * L, cz = a[1] + a[6] * L;
  if (fbm2(cx * .35, cz * .35) < .5) continue; const x = cx + (Math.random() - .5) * .5, z = cz + (Math.random() - .5) * .5, y = G.terrain(x, z); if (a[2] - y > .3 || y - a[2] > .25) continue; reedPts.push(x, y - .05, z); }      // 浅水边一丛一丛
const reeds = FX.makeGrass(reedPts, { h: [.9, 1.9], w: [.025, .05], root: [.07, .1, .03], tip: [.3, .33, .12], stiff: 2.2 });
scene.add(canG, canM, grass, reeds);

// ---------------- 落叶: GPU 飘落(镜头盒) + CPU 少量(墙根堆、水面漂、可被带起) ----------------
const fallG = FX.makeLeafFall(FX.ginkgoGeo(), { max: 9000, size: .15, box: [40, 12], ...GK }), fallM = FX.makeLeafFall(FX.mapleGeo(), { max: 9000, size: .19, box: [40, 9], ...MP });
const LS = [new FX.Leaves(FX.ginkgoGeo(), { max: 2500, size: .12, spawn: LG.spawn, traps: TRAPS, G, rate: 4, ...GK }), new FX.Leaves(FX.mapleGeo(), { max: 2500, size: .16, spawn: LM.spawn, traps: [], G, rate: 4, ...MP })];
scene.add(fallG, fallM, LS[0].mesh, LS[1].mesh);
// 扰动源演示: 一个球在院里来回(人走过 / 剑气掠过), 带起它经过处的叶
const orb = new THREE.Mesh(new THREE.SphereGeometry(.3, 16, 12), new THREE.MeshBasicMaterial({ color: new THREE.Color(.5, 1.2, 1.8) })); scene.add(orb); let orbOn = true;
const man = new THREE.Mesh(new THREE.CapsuleGeometry(.24, 1.27, 4, 10), new THREE.MeshStandardMaterial({ color: 0xd8d4c8, roughness: .8 })); man.position.set(-6, 1.425, 24); man.castShadow = true; scene.add(man);

makeLights({ target: [0, 2, 0], extent: 64, dist: 220 });
makePost();

// ---------------- 每帧: CPU 侧只有落叶的少量更新与扰动源 ----------------
let simT = 0, hold = false;
function step(t, dt) {
  const ox = -24 + 6.5 * Math.sin(t * .7), oz = 1.5 + 5.5 * Math.sin(t * .35), vx = 6.5 * .7 * Math.cos(t * .7), vz = 5.5 * .35 * Math.cos(t * .35); orb.visible = orbOn; orb.position.set(ox, 1.35, oz);
  for (const L of LS) { if (orbOn) L.disturb(ox, 1.0, oz, vx, 0, vz, 1.3); L.update(t, dt); }
  simT = t;
}
scene.onBeforeRender = () => { const t = U.uTime.value; if (hold || t === simT) return; step(t, Math.min(.05, Math.max(0, t - simT))); };
function advance(sec) { let t = simT; for (let k = Math.max(1, Math.round(sec * 30)); k > 0; k--) { t += 1 / 30; step(t, 1 / 30); } return t; }

const TIERS = { low: { grass: 50000, canopy: .45, fall: 1500, leaves: 600, spray: 150, mist: 12 }, mid: { grass: 120000, canopy: .72, fall: 6000, leaves: 1200, spray: 400, mist: 24 }, high: { grass: 260000, canopy: 1, fall: 9000, leaves: 2500, spray: 900, mist: 40 } };
function tier(k) { const T = TIERS[k]; grass.geometry.instanceCount = Math.min(grass.userData.max, T.grass); for (const c of [canG, canM]) c.geometry.instanceCount = Math.round(c.userData.max * T.canopy);
  fallG.geometry.instanceCount = fallM.geometry.instanceCount = T.fall; for (const L of LS) L.setCount(T.leaves); spray.geometry.instanceCount = T.spray; mist.geometry.instanceCount = T.mist; return k; }
tier('mid');

const VIEWS = { a: [30, 13, 44, -3, 2, -6, 45], b: [9, 2.0, 3, 0, 4.5, -21, 52], c: [9.5, 1.0, 9.5, 3.8, -.9, 4, 45], d: [-12.5, 2.7, 15, -25, 1.0, 1, 52], e: [7, 1.2, 36, -3, -.4, 20, 45], f: [-8.5, 1.0, 20.5, -6.5, -.2, 16.2, 42], g: [-20, 2.2, 22, -11, 6.5, 21, 50], h: [14, 3.5, -2, 2, -.5, -13, 45], i: [10, 1.7, 29, 17, .2, 19, 50], j: [8, 2.6, -8, -6, 7, -24, 52], k: [13, 1.5, 11, 8.4, -.3, 6, 48], l: [-3.5, 1.5, 10.5, -7.5, .2, 17, 50], m: [4.5, 1.7, -6, 9.5, 4.2, -11, 55] };
startLab(VIEWS, 'a', { M, G, FX, hT, LS, tier, TIERS,
  ball(on) { orbOn = on; },
  /** 让模拟往前走 sec 秒(不渲染)。 */
  run(sec) { hold = true; const t = advance(sec); hold = false; return t; },
  /** 按当前模拟时刻存一张图。 */
  async snap(name) { hold = true; frame(simT); frame(simT); const blob = await new Promise(r => renderer.domElement.toBlob(r, 'image/jpeg', 0.9)); await fetch('/shot?name=' + name, { method: 'POST', body: blob }); hold = false; return name + ' ' + blob.size; },
  /** 运动序列: 同一机位每隔 dt 秒一帧, n 帧拼成一张图。 */
  async seq(name, n = 6, dt = .2, cols = 3) { hold = true; const cv = document.createElement('canvas'), w = 640, h = 360; cv.width = w * cols; cv.height = h * Math.ceil(n / cols); const cx = cv.getContext('2d'); let t = simT;
    for (let i = 0; i < n; i++) { if (i) t = advance(dt); frame(t); frame(t); cx.drawImage(renderer.domElement, (i % cols) * w, Math.floor(i / cols) * h, w, h); }
    const blob = await new Promise(r => cv.toBlob(r, 'image/jpeg', 0.9)); await fetch('/shot?name=' + name, { method: 'POST', body: blob }); hold = false; return name + ' ' + blob.size; },
  /** 量帧时间(毫秒): 连续 n 帧, 每帧读一个像素等 GPU 画完。 */
  perf(n = 60) { hold = true; const gl = renderer.getContext(), px = new Uint8Array(4); let t = simT, cpu = 0; frame(t); const t0 = performance.now();
    for (let i = 0; i < n; i++) { t += 1 / 60; const c0 = performance.now(); step(t, 1 / 60); cpu += performance.now() - c0; frame(t); gl.readPixels(0, 0, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, px); }
    const ms = (performance.now() - t0) / n; hold = false; return { ms: +ms.toFixed(2), cpuMs: +(cpu / n).toFixed(3), air: LS.map(L => L.air), tris: renderer.info.render.triangles }; },
});
