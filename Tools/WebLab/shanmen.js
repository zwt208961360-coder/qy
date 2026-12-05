// 青云 · 山门建模台: 纯代码建模 + 程序化材质, 在浏览器里调好再移植到 Unity。通用的建模/材质/大气/后期在 kit.js(构件库), 这里只有山门自己的搭建。
// 建模按真实营造逻辑: 圜丘式环形铺地(每环 9 的倍数) + 中轴御路 + 望柱栏板 + 垂带踏跺 + 四柱三间三楼牌楼(夹杆石/额枋/花板/斗拱/庑殿顶)。
// Unity 侧: Game/ShanmenModel.cs(逐函数对应本文件) + Game/BuildKit.cs(对应 kit.js)。
import { THREE, scene, camera, U, COMMON, surfMat, put, scaled, limb, box, cyl, lathe, ball, lerp, sstep, n2, fbm2, rnd, roofAt, dougong, balustrade, lantern, finish, meshes, sky, makeLights, makePost, startLab } from './kit.js';

/** 四柱三间三楼牌楼, 立在 (0,y0,z0), 面朝 +z。 */
function pailou(y0, z0) {
  const cx = [3.3, 8.0];
  for (const s of [-1, 1]) for (let i = 0; i < 2; i++) {
    const x = s * cx[i], hCol = i == 0 ? 8.8 : 7.1;
    put('wood', cyl(.3, .33, hCol, 20), x, y0 + hCol / 2, z0);      // 柱(略收分)
    put('stone', box(1.15, 2.0, 1.5), x, y0 + 1.0, z0); put('stone', box(1.3, .3, 1.7), x, y0 + .15, z0); put('iron', box(1.19, .1, 1.54), x, y0 + 1.5, z0); put('iron', box(1.19, .1, 1.54), x, y0 + .7, z0);      // 夹杆石 + 铁箍
    for (const f of [-1, 1]) { put('stone', box(.7, .5, .9), x, y0 + .25, z0 + f * 1.15); put('stone', cyl(.52, .52, .36, 24), x, y0 + .98, z0 + f * 1.12, 0, 0, Math.PI / 2); put('stone', cyl(.2, .2, .44, 16), x, y0 + .98, z0 + f * 1.12, 0, 0, Math.PI / 2); }      // 抱鼓石
  }
  const bay = (xa, xb, yb, top) => {      // 一间: 小额枋 / 折柱花板 / 大额枋 / 平板枋 / 斗拱
    const w = xb - xa, xm = (xa + xb) / 2;
    put('paintG', box(w, .5, .42), xm, y0 + yb, z0); put('gold', box(w - .7, .06, .46), xm, y0 + yb - .16, z0);
    put('paintB', box(w - .6, top ? 1.3 : .9, .14), xm, y0 + yb + (top ? .9 : .7), z0);
    const nz = Math.round(w / 1.1); for (let i = 1; i < nz; i++) put('wood', box(.16, top ? 1.3 : .9, .2), xa + w * i / nz, y0 + yb + (top ? .9 : .7), z0);
    const yb2 = yb + (top ? 1.9 : 1.5);
    put('paintG', box(w, .66, .5), xm, y0 + yb2, z0); put('gold', box(w - .7, .06, .54), xm, y0 + yb2 + .2, z0); put('gold', box(w - .7, .06, .54), xm, y0 + yb2 - .2, z0);
    put('paintB', box(w + .6, .2, .74), xm, y0 + yb2 + .43, z0);
    dougong(xa - .1, xb + .1, y0 + yb2 + .53, z0);
    return yb2 + .53 + .66;
  };
  const yc = bay(-3.3, 3.3, 6.5, true); roofAt(0, y0 + yc, z0, 9.4, 3.8, 1.75, 5.6, .55);
  for (const s of [-1, 1]) { const ys = bay(s > 0 ? 3.3 : -8.0, s > 0 ? 8.0 : -3.3, 5.1, false); roofAt(s * 5.9, y0 + ys, z0, 7.0, 3.3, 1.35, 3.8, .5); }
  for (const f of [-1, 1]) { put('plaque', new THREE.PlaneGeometry(2.7, 1.25), 0, y0 + 7.42, z0 + f * .14, f < 0 ? Math.PI : 0, .1); put('gold', box(2.9, 1.45, .06), 0, y0 + 7.42, z0 + f * .1, 0, f * .1); }
}
function pine(x, y, z, hgt) {      // 黄山松式: 弯干 + 平展的枝 + 扁平松针团(底平顶圆)
  const lean = rnd() * 6.28, bend = .08 + rnd() * .22, segs = 6, r0 = .12 + hgt * .022, P = [], near = Math.hypot(x, z) < 110;
  for (let i = 0; i <= segs; i++) { const t = i / segs; P.push([x + Math.cos(lean) * bend * hgt * t * t, y + hgt * t, z + Math.sin(lean) * bend * hgt * t * t]); }
  for (let i = 0; i < segs; i++) limb('bark', P[i], P[i + 1], r0 * (1 - .78 * i / segs), r0 * (1 - .78 * (i + 1) / segs), 7);
  const pad = (cx, cy, cz, rx, ry, rz, yaw) => {      // 一团松针 = 十来个小团簇挤在一个扁椭球里(底平), 轮廓才碎
    if (!near) { const g = ball(1, 9, 6), p = g.attributes.position;      // 远树(离圆台中心 110 米外): 每团松针只用一个扁球, 省顶点
      for (let i = 0; i < p.count; i++) { const vx = p.getX(i), vy = p.getY(i), vz = p.getZ(i), f = .72 + .56 * n2(vx * 2.1 + cx, vz * 2.1 + cz + vy * 1.3); p.setXYZ(i, vx * f * rx, (vy < 0 ? vy * .3 : vy) * f * ry * .8, vz * f * rz); }
      g.computeVertexNormals(); put('needle', g, cx, cy, cz, yaw); return; }
    const nL = 9 + Math.floor(rnd() * 6), cy_ = Math.cos(yaw), sy_ = Math.sin(yaw);
    for (let q = 0; q < nL; q++) { const a = rnd() * 6.2831853, rr = Math.sqrt(rnd()) * .8, lx = Math.cos(a) * rr * rx, lz = Math.sin(a) * rr * rz, ly = (rnd() * .5) * ry * (1 - rr * rr * .7), sz = (.26 + rnd() * .24) * Math.max(rx, rz) * (1.05 - rr * .45);
      const g = ball(1, 7, 5), p = g.attributes.position;
      for (let i = 0; i < p.count; i++) { const vx = p.getX(i), vy = p.getY(i), vz = p.getZ(i), f = .78 + .44 * n2(vx * 2.6 + cx + q, vz * 2.6 + cz + vy * 1.7); p.setXYZ(i, vx * f * sz, (vy < 0 ? vy * .22 : vy * .42) * f * sz, vz * f * sz); }
      g.computeVertexNormals(); put('needle', g, cx + lx * cy_ + lz * sy_, cy + ly, cz - lx * sy_ + lz * cy_, rnd() * 3); } };
  const tiers = 5 + Math.floor(rnd() * 4);
  for (let k = 0; k < tiers; k++) { const t = .42 + .55 * k / (tiers - 1), i = Math.min(segs - 1, Math.floor(t * segs)), f = t * segs - i, b = [lerp(P[i][0], P[i + 1][0], f), lerp(P[i][1], P[i + 1][1], f), lerp(P[i][2], P[i + 1][2], f)];
    const a = lean + k * 2.4 + rnd() * 1.2, L = hgt * (.46 - .3 * t) * (.7 + rnd() * .6), e = [b[0] + Math.cos(a) * L, b[1] + L * (.12 + rnd() * .12), b[2] + Math.sin(a) * L];
    limb('bark', b, e, r0 * .32 * (1.2 - t), r0 * .1, 5);
    pad(e[0], e[1] + L * .08, e[2], L * .78, L * .3, L * .6, -a); if (rnd() < .6) pad(lerp(b[0], e[0], .5), lerp(b[1], e[1], .5) + L * .1, lerp(b[2], e[2], .5), L * .5, L * .24, L * .42, -a + .6); }
  const T = P[segs]; pad(T[0], T[1], T[2], hgt * .2, hgt * .1, hgt * .18, rnd() * 3);
}

// ---------------- 匾额 ----------------
const pc = document.createElement('canvas'); pc.width = 540; pc.height = 250; const pg = pc.getContext('2d');
pg.fillStyle = '#0b1a33'; pg.fillRect(0, 0, 540, 250); pg.strokeStyle = '#c9a24a'; pg.lineWidth = 10; pg.strokeRect(12, 12, 516, 226);
pg.fillStyle = '#e2bd62'; pg.font = 'bold 170px KaiTi, STKaiti, "Kaiti SC", serif'; pg.textAlign = 'center'; pg.textBaseline = 'middle'; pg.fillText('青雲', 270, 132);
const ptex = new THREE.CanvasTexture(pc); ptex.colorSpace = THREE.SRGBColorSpace; ptex.anisotropy = 8;
const plaqueMat = new THREE.MeshStandardMaterial({ map: ptex, roughness: .45, metalness: .2 });

// ---------------- 地形: 山顶削平成台, 北高南低 ----------------
const ZS = -4.6;      // 北侧建筑整体北移: 游戏里半径 44 米的圆台是平的可走区, 踏跺必须从圆台外沿(z=-44.6)起步
const STAIR2 = { z0: -80.5 + ZS, n: 170, rise: .15, run: .35 };
const stair2Y = (z) => 4.5 + Math.min(STAIR2.n * STAIR2.rise, Math.max(0, (STAIR2.z0 - z) / STAIR2.run * STAIR2.rise));
function hT(x, z) {      // 山岬: 广场在断崖边, 东西南三面落入云海; 北面主峰升起, 石阶沿中轴的谷上山
  const r = Math.hypot(x, z), ax = Math.abs(x), n = fbm2(x * .01, z * .01);
  const rid = 1 - Math.abs(2 * fbm2(x * .022 + 9, z * .022 + 4) - 1), rid2 = 1 - Math.abs(2 * fbm2(x * .07 + 3, z * .07 + 8) - 1);
  const north = sstep(-50, -260, z) * sstep(-470, -330, z), fall = sstep(47, 88, r) * (1 - sstep(-25, -95, z));
  const wx = x + 34 * fbm2(x * .008 + 5, z * .008), wz = z + 34 * fbm2(x * .008, z * .008 + 7);      // 域扭曲, 让岩脊不走直线
  const crag = (1 - Math.abs(2 * fbm2(wx * .03, wz * .03) - 1)) ** 2.2, summit = .55 + .9 * fbm2(x * .006 + 1, z * .006 + 2);
  let h = -4 + north * 175 * summit * (.45 + .55 * sstep(0, 130, ax)) - fall * 90 + (n - .5) * 34 * (.15 + north + fall * .5) + rid * 14 * (north + fall * .7) + rid2 * 4.5 * (north + fall)
    + crag * (north * 58 + fall * 20) + fbm2(wx * .1 + 2, wz * .1 + 6) * 8 * (north + fall);
  { const band = 24, q = h / band, f = q - Math.floor(q); h = lerp(h, (Math.floor(q) + sstep(.38, .62, f)) * band, .72 * Math.max(north, fall * .8)); }      // 台地化: 一层层绝壁 + 可以长树的平台
  h = lerp(h, -1.0, sstep(53, 46, r));
  const zz = z - ZS;
  if (zz < -49 && zz > -84) h = lerp(h, 4.2, sstep(37, 31, ax) * sstep(-49, -51, zz) * sstep(-84, -81, zz));
  if (zz < -80 && zz > -142) h = lerp(h, stair2Y(z) - .5, sstep(12, 6, ax));
  if (zz < -138 && zz > -172) h = lerp(h, 29.6, sstep(26, 19, ax) * sstep(-138, -141, zz) * sstep(-172, -167, zz));
  return h;
}

// ================= 搭场景 =================
// 广场: 圆台 R=44, 台帮条石, 台面环形铺地
const R = 44;
{ const top = new THREE.CircleGeometry(R, 128); top.rotateX(-Math.PI / 2); put('paving', top, 0, 0, 0);
  const wall = new THREE.CylinderGeometry(R, R + .5, 5, 128, 1, true); const uvA = wall.attributes.uv; for (let i = 0; i < uvA.count; i++) uvA.setXY(i, uvA.getX(i) * 2 * Math.PI * R, uvA.getY(i) * 5); put('wallUv', wall, 0, -2.5, 0);
  const lip = new THREE.CylinderGeometry(R + .18, R + .18, .22, 128, 1, true); put('stone', lip, 0, -.13, 0); }
// 栏杆: 沿圆周每 2.4 米一根望柱, 南北各留口
{ const rr = R - .5, N = Math.round(2 * Math.PI * rr / 2.4);
  for (let i = 0; i < N; i++) { const a0 = i / N * 6.2831853, a1 = (i + 1) / N * 6.2831853, ax = Math.cos(a0) * rr, az = Math.sin(a0) * rr, bx = Math.cos(a1) * rr, bz = Math.sin(a1) * rr;
    if ((az > 0 && Math.abs(ax) < 7.2 && Math.abs(bx) < 7.2) || (az < 0 && Math.abs(ax) < 11.8 && Math.abs(bx) < 11.8)) continue; balustrade(ax, az, bx, bz, 0); } }
// 北踏跺(30 级)上二台, 垂带 + 栏
{ for (let i = 0; i < 30; i++) put('step', box(20, (i + 1) * .15, .35), 0, (i + 1) * .075, -40 + ZS - i * .35 - .175);
  put('step', box(21.6, .5, 3.4), 0, -.26, -43.2);      // 圆台外沿到第一级之间的垫石
  const ang = Math.atan2(4.5, 10.5), len = Math.hypot(4.5, 10.5);
  for (const s of [-1, 1]) { put('stone', box(.8, .55, len + .3), s * 10.4, 2.3, -45.25 + ZS, 0, ang); put('stone', box(.16, .12, len), s * 10.4, 3.45, -45.25 + ZS, 0, ang);
    for (let k = 0; k <= 5; k++) { const t = k / 5; put('stone', box(.24, 1.3, .24), s * 10.4, t * 4.5 + .85, -40 + ZS - t * 10.5); put('stone', lathe([[0, 0], [.13, .02], [.15, .1], [.1, .2], [.13, .26], [.07, .36], [0, .4]], 10), s * 10.4, t * 4.5 + 1.5, -40 + ZS - t * 10.5); } } }
// 二台(44×30) + 牌楼
put('terrace', box(64, 5.5, 30), 0, 1.75, -65.5 + ZS); put('stone', box(64.5, .24, 30.5), 0, 4.4, -65.5 + ZS); put('stone', box(64.24, .16, 30.24), 0, 4.2, -65.5 + ZS); put('stone', box(64.5, .5, 30.5), 0, -.6, -65.5 + ZS);      // 须弥座: 上枭/上枋/圭角
for (const s of [-1, 1]) { const zb = -50.9 + ZS; for (let k = 0; k < 8; k++) balustrade(s * (11.2 + k * 2.6), zb, s * (11.2 + (k + 1) * 2.6), zb, 4.5); for (let k = 0; k < 12; k++) balustrade(s * 32, zb - k * 2.45, s * 32, zb - (k + 1) * 2.45, 4.5);
  balustrade(s * 11.75, -41.9, s * 10.4, -44.5, 0); }      // 圆台栏杆接到垂带
scaled(1.6, 0, 4.5, -59 + ZS, () => pailou(0, 0));
// 上山长阶 + 远处大殿
for (let i = 0; i < STAIR2.n; i++) put('step', box(10, .34, .36), 0, 4.5 + (i + 1) * .15 - .17, STAIR2.z0 - i * .35 - .175);
{ const y = 30, z = -154 + ZS; put('terrace', box(34, 2.2, 20), 0, y - .1, z); put('wallRed', box(26, 6.2, 11), 0, y + 4.1, z - .5);
  for (let i = 0; i < 8; i++) for (const f of [1, -1]) put('wood', cyl(.36, .4, 6.4, 16), -12.6 + i * 3.6, y + 4.2, z + f * 7.2);
  put('paintG', box(27.5, .8, .5), 0, y + 7.0, z + 7.2); put('paintG', box(27.5, .8, .5), 0, y + 7.0, z - 7.2); roofAt(0, y + 7.5, z, 33, 20, 5.6, 19, 1.3); }
// 石灯、天心石旁香炉、南口华表、下山踏跺
for (const z of [-32, -22, -12, 12, 22, 32]) for (const s of [-1, 1]) lantern(s * 3.5, z);
{ const z = -14; put('stone', cyl(1.7, 1.85, .5, 32), 0, .25, z); put('stone', cyl(1.3, 1.5, .3, 32), 0, .65, z);
  put('bronze', lathe([[0, .55], [.55, .6], [.95, .95], [1.05, 1.4], [.98, 1.8], [.86, 1.95], [.98, 2.02], [1.02, 2.12], [.9, 2.14], [.86, 2.02]], 32), 0, .55, z);
  for (let i = 0; i < 3; i++) { const a = i * 2.094 + .5; put('bronze', cyl(.16, .1, .75, 10), Math.cos(a) * .7, 1.1, z + Math.sin(a) * .7); }
  for (const s of [-1, 1]) put('bronze', box(.12, .5, .34), s * 1.0, 2.85, z); }
function huabiao(x, z) {      // 华表式石柱: 须弥座 + 八角柱础 + 收分柱身 + 云板 + 承露盘 + 柱顶; 总高约 9 米, 底座半径不超过 1.1 米(游戏里的碰撞)
  put('stone', box(1.9, .45, 1.9), x, .225, z); put('stone', box(1.6, .3, 1.6), x, .6, z); put('stone', cyl(.62, .78, .5, 8), x, 1.0, z); put('stone', cyl(.44, .54, 6.4, 16), x, 4.45, z);
  put('stone', box(2.4, .44, .2), x, 6.9, z, Math.atan2(x, z + 8)); put('stone', cyl(.7, .46, .32, 16), x, 7.8, z); put('stone', lathe([[0, 0], [.34, .05], [.4, .34], [.22, .62], [.1, .86], [0, 1.0]], 12), x, 7.96, z);
}
for (let i = 0; i < 8; i++) { const a = i * Math.PI / 4 + .2; huabiao(Math.cos(a) * 30, Math.sin(a) * 30 - 8); }      // 位置同 ArenaEnv.Make("plaza") 的八根柱
for (let i = 0; i < 60; i++) put('step', box(13, .34, .36), 0, -(i + 1) * .15 + .01, 43.9 + i * .35);
// 山体
{ const S = 780, seg = 380, g = new THREE.PlaneGeometry(S, S, seg, seg); g.rotateX(-Math.PI / 2); const p = g.attributes.position;
  for (let i = 0; i < p.count; i++) p.setY(i, hT(p.getX(i), p.getZ(i) - 110)); g.translate(0, 0, -110); g.computeVertexNormals(); put('rock', g); }
// 远峰: 一圈石峰(石林式), 每座 = 主峰 + 两三根贴着的副峰, 立在云海里
for (let i = 0; i < 18; i++) {
  const a = i / 18 * 6.2831853 + rnd() * .25, d = 420 + rnd() * 520, H0 = 240 + rnd() * 280, R0 = 110 + rnd() * 110, cx = Math.cos(a) * d, cz = Math.sin(a) * d - 60, nSub = 2 + Math.floor(rnd() * 3);
  for (let j = 0; j <= nSub; j++) {
    const sc = j == 0 ? 1 : .35 + rnd() * .4, hgt = H0 * (j == 0 ? 1 : .55 + rnd() * .35), rb = R0 * sc, oa = rnd() * 6.28, od = j == 0 ? 0 : R0 * (.45 + rnd() * .3);
    const g = new THREE.CylinderGeometry(1, 1, 1, 40, 30, true), p = g.attributes.position, lx = (rnd() - .5) * .5, lz = (rnd() - .5) * .5, sd = i * 7.3 + j * 3.1;
    for (let k = 0; k < p.count; k++) { const an = Math.atan2(p.getZ(k), p.getX(k)), t0 = p.getY(k) + .5, ca = Math.cos(an), sa = Math.sin(an);
      const t = Math.min(1, t0 * (.82 + .36 * fbm2(ca * 1.3 + sd, sa * 1.3))), st = lerp(t, (Math.floor(t * 5) + sstep(.3, .7, t * 5 - Math.floor(t * 5))) / 5, .5);      // 峰顶高低不齐 + 台阶状的崖
      const rad = rb * (.07 + .93 * (1 - st) ** 1.25) * (.5 + .95 * fbm2(ca * 2.2 + sd, sa * 2.2 + t * 3.4)) * (1 + .16 * Math.sin(an * 5 + sd) + .08 * Math.sin(an * 13 + t * 9));
      p.setXYZ(k, ca * rad + lx * t * rb, (t - .5) * hgt, sa * rad + lz * t * rb); }
    g.computeVertexNormals(); put('rock', g, cx + Math.cos(oa) * od, hgt / 2 - 130, cz + Math.sin(oa) * od);
  }
}
// 松: 只长在山坡和崖边, 不长在石台上
{ let n = 0; for (let k = 0; k < 20000 && n < 280; k++) { const x = (rnd() - .5) * 360, z = -260 + rnd() * 330, r = Math.hypot(x, z), ax = Math.abs(x);
    const zz = z - ZS; if (r < 49 || (ax < 35 && zz < -40 && zz > -86) || (ax < 13 && zz < -80 && zz > -144) || (ax < 28 && zz < -136 && zz > -176)) continue;
    const y = hT(x, z), sl = Math.hypot(hT(x + 1, z) - hT(x - 1, z), hT(x, z + 1) - hT(x, z - 1)); if (y < -30 || sl > 1.3) continue; pine(x, Math.min(y, hT(x + 1.5, z), hT(x - 1.5, z), hT(x, z + 1.5), hT(x, z - 1.5)) - .4, z, 5 + rnd() * rnd() * 14); n++; } }

for (const [x, z, hg] of [[-50.5, 10, 15], [51, -12, 13], [-49, -27, 11], [47.5, 22, 12]]) pine(x, Math.min(hT(x, z), -1) - .5, z, hg);      // 崖边的迎客松

// 材质表
const M = {
  paving: surfMat(1, 0x8c867d), wallUv: surfMat(8, 0x736f68, { blk: [1.3, .5], bump: 2 }), terrace: surfMat(2, 0x76726b, { blk: [1.2, .55], bump: 2 }),
  step: surfMat(2, 0x7f7b74, { blk: [1.8, 100] }), stone: surfMat(0, 0x7e7a72), iron: surfMat(6, 0x2a2622),
  tile: surfMat(3, 0x1b4040, { side: THREE.DoubleSide, bump: 1.2 }), ridge: surfMat(4, 0x1a3b3b), wood: surfMat(4, 0x5c1710), wallRed: surfMat(4, 0x7a251a),
  paintG: surfMat(11, 0x22483e), paintB: surfMat(11, 0x1e3357), gold: surfMat(6, 0xc79a3a), bronze: surfMat(6, 0x4a3a22),
  rock: surfMat(5, 0x625c53, { bump: 1.3 }), bark: surfMat(0, 0x3a2a1e), needle: surfMat(7, 0x24471c, { bump: 1 }), plaque: plaqueMat,
  glow: new THREE.MeshBasicMaterial({ color: new THREE.Color(1.6, 1.0, .45) }),
};
finish(M);

// 尺度参照: 1.75 米的人
const man = new THREE.Mesh(new THREE.CapsuleGeometry(.24, 1.27, 4, 10), new THREE.MeshStandardMaterial({ color: 0xd8d4c8, roughness: .8 })); man.position.set(1.6, .875, 8); man.castShadow = true; scene.add(man);

// 云海
const seaMat = new THREE.ShaderMaterial({ uniforms: U,
  vertexShader: COMMON + 'varying vec3 vWp; void main(){ vec4 w = modelMatrix * vec4(position, 1.0); w.y += qyFbm(vec3(w.xz * 0.006 + uTime * 0.002, 1.0)) * 26.0 + qyFbm(vec3(w.xz * 0.03, 4.0)) * 5.0; vWp = w.xyz; gl_Position = projectionMatrix * viewMatrix * w; }',
  fragmentShader: COMMON + /* glsl */`varying vec3 vWp; void main(){ float d = qyFbm(vec3(vWp.xz * 0.012 + uTime * 0.003, 1.0)) * 0.7 + qyFbm(vec3(vWp.xz * 0.06, 5.0)) * 0.3;
    vec3 n = normalize(cross(dFdx(vWp), dFdy(vWp))); float l = clamp(dot(n, uSunDir) * 0.6 + 0.5, 0.0, 1.0);
    vec3 c = mix(vec3(0.5, 0.57, 0.7), vec3(1.0, 0.97, 0.93) * 1.25, l * smoothstep(0.25, 0.75, d)); gl_FragColor = vec4(qyApplyFog(c, vWp), 1.0); }` });
const sea = new THREE.Mesh(new THREE.PlaneGeometry(5000, 5000, 220, 220).rotateX(-Math.PI / 2), seaMat); sea.position.y = -42; scene.add(sea);

// 山岚: 几层横在山腰的薄云带(半透明大片, 噪声做边), 给出层层纵深
const mistMat = new THREE.ShaderMaterial({ uniforms: U, transparent: true, depthWrite: false, side: THREE.DoubleSide,
  vertexShader: 'varying vec3 vWp; varying vec2 vUv; void main(){ vUv = uv; vec4 w = modelMatrix * vec4(position, 1.0); vWp = w.xyz; gl_Position = projectionMatrix * viewMatrix * w; }',
  fragmentShader: COMMON + /* glsl */`varying vec3 vWp; varying vec2 vUv; void main(){ float n = qyFbm(vec3(vWp.x * 0.012 + uTime * 0.01, vWp.y * 0.05, vWp.z * 0.012 + 3.0));
    float a = smoothstep(0.38, 0.72, n) * smoothstep(0.0, 0.3, vUv.y) * smoothstep(1.0, 0.45, vUv.y) * smoothstep(0.0, 0.2, vUv.x) * smoothstep(1.0, 0.8, vUv.x);
    vec3 c = mix(uFogCol, uFogScat, 0.35 + 0.5 * pow(clamp(dot(normalize(vWp - cameraPosition), uSunDir), 0.0, 1.0), 4.0)) * 1.25; gl_FragColor = vec4(c, a * 0.5); }` });
for (const [x, y, z, w, hh] of [[-40, 22, -105, 420, 50], [60, 52, -170, 520, 70], [-80, 86, -250, 640, 90], [0, -18, 95, 700, 60], [170, 4, -40, 300, 60], [-170, 0, -30, 300, 60]]) {
  const m = new THREE.Mesh(new THREE.PlaneGeometry(w, hh), mistMat); m.position.set(x, y, z); if (Math.abs(x) > 150) m.rotation.y = Math.PI / 2; m.renderOrder = 5; scene.add(m); }

makeLights();
makePost();

const VIEWS = { a: [0, 1.7, 20, 0, 12, -63.6, 46], b: [-12, 1.0, 4, 3, 10, -63.6, 38], c: [-95, 60, 95, 0, 4, -50, 42], d: [-17, 6.2, -39, 2, 16, -63.6, 45], e: [5, 1.6, -2, -3, 0.4, -16, 45], f: [40, 9, 14, -8, 13, -75, 36], g: [120, 26, 60, -20, 20, -110, 40] };
startLab(VIEWS, 'a', { M, man, hT });
