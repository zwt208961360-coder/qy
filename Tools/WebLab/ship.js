// 青云 · 飞舟「青鸾号」建模台(正道第五章「驰援」): 读 Core 导出的部件清单(data/rescue_ship.json), 按部件类型调用构件库(kit.js)建模。
// 流水线见 Docs/BUILD_KIT.md: Core 的部件清单(RescueShipPlan.Build)是唯一的事实来源 —— 每个可破坏部件 = 清单里的一条(id / 碰撞盒), 这里把它建成真实的构造;
// 附着在部件上的东西(船壳上的护舷木、舷墙的扶栏、桅上的帆和望斗)用 part(id) 记在同一部件名下, 打坏了一起消失, 换成 ruin(s) 的残骸。
// Unity 侧: Game/RescueShipModel.cs(逐函数对应本文件) 直接读 RescueShipPlan.Build(), 不经 JSON。
//
// 营造依据: 明代楼船 / 福船 —— 平底方头, 船壳是一道道横拼的厚板外加几条护舷大木(wale), 舷墙上开弩窗;
//   船尾起两层高的艉楼(红漆板壁 + 槅扇窗 + 披檐), 顶上是露天的弩台, 三面栏杆; 主桅、前桅挂竹篾撑条的硬篷帆(junk sail), 桅顶有望斗;
//   床弩(三弓床弩)架在弩台上, 操弩手站台尾。舱底中段两道隔舱壁围着灵核(飞舟的灵力之源, 青光)。
// 坐标: 部件清单是船体局部(x 右舷、z 船首、y 从船底起)。网页里整条船绕 y 转 90°(船首朝 +x), 让木地板(材质 12, 板沿世界 x)顺着船长铺。
import { THREE, scene, setU, setAO, setLamps, surfMat, put, part, placed, box, cyl, ball, torus, frust, panel, bar, peak, rnd, reseed, eave,
  finish, setDead, dead, makeLights, makePost, startLab } from './kit.js';

const D = await (await fetch('data/rescue_ship.json')).json();
const P = D.plan, PI = Math.PI;

// ---------------- 锁龙涧的暮色(同 Unity RescueScene.DuskParams: 冷青天 + 一线残阳) ----------------
setU({ uSunDir: [0.49, 0.37, -0.79], uSunCol: [1.9, 1.2, 0.75], uFogCol: [0.30, 0.34, 0.46], uFogScat: [1.0, 0.6, 0.38], uFog: [0.0011, 0.0, 0.035, 0.002], uFogMax: 0.85, uFogScatPow: 4.0,
  uCloudShade: 0.15, uSkyTop: [0.07, 0.10, 0.24], uSkyHor: [0.66, 0.54, 0.50], uCloudLit: [1.2, 0.66, 0.45], uCloudDark: [0.20, 0.22, 0.32], uCloudCov: 0.0 });

// ---------------- 材质表(Unity: RescueShipModel.M; 木 / 漆 / 瓦 / 铜与山门、观星楼同一套) ----------------
const M = {
  hull: surfMat(4, 0x4a3322), wale: surfMat(4, 0x2e1f15), paint: surfMat(4, 0x6a1a11), woodDark: surfMat(4, 0x42291a), wood: surfMat(4, 0x6a1a11),
  deck: surfMat(12, 0x7d6143, { blk: [3.6, .26], bump: 1.2 }), hold: surfMat(12, 0x5a4430, { blk: [3.0, .3], bump: 1.2 }),
  plaster: surfMat(16, 0x7c2a1f, { blk: [9, 1.2] }), tile: surfMat(15, 0x2f3a3f, { side: THREE.DoubleSide, bump: 1.2 }), ridge: surfMat(4, 0x252a2c),
  win: surfMat(13, 0x64180f, { blk: [.9, 1.5], emit: 0.7, side: THREE.DoubleSide }), door: surfMat(4, 0x7a1d13),
  paintG: surfMat(14, 0x22483e), paintB: surfMat(14, 0x1e3357), gold: surfMat(6, 0xc79a3a), bronze: surfMat(6, 0x5a4424), iron: surfMat(6, 0x2a2622),
  sail: surfMat(0, 0x8c6f4c, { side: THREE.DoubleSide }), flag: surfMat(0, 0x7a1810, { side: THREE.DoubleSide }), rope: surfMat(0, 0x6b5a40),
  beach: surfMat(21, 0x6d665c), hill: surfMat(5, 0x4a4540, { bump: 1.3 }),
  glow: new THREE.MeshBasicMaterial({ color: new THREE.Color(1.7, 0.95, 0.4) }), core: new THREE.MeshBasicMaterial({ color: new THREE.Color(0.55, 1.5, 1.9) }),
};
function plaqueMat(text) {      // 匾额: 深蓝底金框金字(Unity: BuildKit.PlaqueTex)
  const c = document.createElement('canvas'); c.width = 600; c.height = 220; const g = c.getContext('2d');
  g.fillStyle = '#0b1a33'; g.fillRect(0, 0, 600, 220); g.strokeStyle = '#c9a24a'; g.lineWidth = 10; g.strokeRect(12, 12, 576, 196);
  g.fillStyle = '#e2bd62'; g.font = 'bold 150px KaiTi, STKaiti, "Kaiti SC", serif'; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(text, 300, 116);
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 8; return new THREE.MeshStandardMaterial({ map: t, roughness: .45, metalness: .2 });
}
M.plaque = plaqueMat('青鸞');

// ---------------- 小工具(船体局部坐标) ----------------
/** 盒子 b = [x, z, 半宽, 半深, yaw, y0, y1] 的局部框架里一点(u 沿盒子 x, v 沿盒子 z) → 船体局部 [x, z](与 Core BoxCol 同一换算)。 */
const bp = (b, u, v) => { const c = Math.cos(b[4]), s = Math.sin(b[4]); return [b[0] + u * c + v * s, b[1] - u * s + v * c]; };
/** 照碰撞盒原样摆一块。 */
const slab = (key, b, dy0 = 0, dy1 = 0, grow = 0) => put(key, box(b[2] * 2 + grow, b[6] - b[5] - dy0 - dy1, b[3] * 2 + grow), b[0], (b[5] + dy0 + b[6] - dy1) / 2, b[1], b[4]);
/** 盒子长边上的一根方木: 沿 v 从 -hd 到 +hd, 偏 u, 高 y。 */
function along(key, b, u, y, w, h, shrink = 0) { const [ax, az] = bp(b, u, -b[3] + shrink), [bx, bz] = bp(b, u, b[3] - shrink); bar(key, [ax, y, az], [bx, y, bz], w, h); }
/** 床弩的局部框架: 座位 (m.x, m.z) 朝 face; u 横、v 向前。 */
const mp = (m, u, y, v) => { const c = Math.cos(m.face), s = Math.sin(m.face); return [m.x + u * c + v * s, y, m.z - u * s + v * c]; };
const sideOf = (s) => s.name.includes('左') ? -1 : 1;
/** 一组三角形(帆角旗、灵翼绢面): 带索引、法线、uv(米), 好和别的几何合并。 */
function tris(pos) { const g = new THREE.BufferGeometry(), n = pos.length / 3; g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(pos.flatMap((v, i) => i % 3 == 1 ? [] : [v]), 2)); g.setIndex([...Array(n).keys()]); g.computeVertexNormals(); return g; }

// ================= 各类部件 =================
/** 船壳一段: 横拼厚板(材质 4 的木纹沿高度走 = 一道道板缝) + 三道护舷大木 + 舷顶一条朱漆腰带(金线压边) + 每 2 米一根外肋。 */
function hullPart(s) {
  const end = s.name.endsWith('艉') || s.name.endsWith('艏');
  for (const b of s.boxes) {
    slab('hull', b);
    if (b[6] - b[5] < 2) continue;      // 舱门洞的门槛 / 门楣小块不加装饰
    if (end) {      // 艉板 / 艏板: 外侧(艉 -z, 艏 +z)
      const out = s.name.endsWith('艉') ? -1 : 1, zf = b[1] + out * (b[3] + .06);
      for (const y of [1.7, 3.1]) put('wale', box(b[2] * 2 + .2, .32, .16), b[0], y, zf);
      put('paint', box(b[2] * 2, .7, .08), b[0], P.deckY - .45, zf); put('gold', box(b[2] * 2, .06, .1), b[0], P.deckY - .84, zf);
      if (out > 0) for (const sx of [-1, 1]) { put('gold', cyl(.55, .55, .08, 20), sx * 1.5, 3.4, zf + .02, 0, PI / 2); put('iron', cyl(.25, .25, .1, 16), sx * 1.5, 3.4, zf + .05, 0, PI / 2); }      // 船首龙目
      else { put('gold', torus(1.1, .08, 6, 32), 0, 3.0, zf + .02); put('paintB', cyl(1.05, 1.05, .05, 28), 0, 3.0, zf, 0, PI / 2); }      // 艉板上的鸾纹圆章
      continue;
    }
    const c = Math.cos(b[4]), out = Math.sign(c * b[0]) || sideOf(s), u = out * (b[2] + .07);
    for (const y of [1.7, 2.9]) along('wale', b, u, y, .2, .32, -.05);
    along('paint', b, out * (b[2] + .03), P.deckY - .42, .06, .7); along('gold', b, out * (b[2] + .05), P.deckY - .8, .06, .06);
    const n = Math.max(1, Math.round(b[3] * 2 / 2)); for (let k = 0; k <= n; k++) { const v = -b[3] + k * b[3] * 2 / n, [x, z] = bp(b, out * (b[2] + .1), v); put('wale', box(.18, P.deckY - 1.1, .18), x, (P.deckY + 1.1) / 2 - .1, z, b[4]); }
  }
}
/** 甲板一块: 木地板 + 板边一道压条。 */
function deckPart(s) { for (const b of s.boxes) slab('deck', b); }
/** 舷墙一段: 朱漆板墙 + 扶栏 + 内侧立柱 + 一个个弩窗口上的黑铁包角。 */
function bulPart(s) {
  for (const b of s.boxes) {
    slab('paint', b); const L = b[3] * 2, cap = box(b[2] * 2 + .14, .1, L + .02);
    put('woodDark', cap, b[0], b[6] + .05, b[1], b[4]);
    const n = Math.max(1, Math.round(L / 1.6));
    for (let k = 0; k <= n; k++) { const [x, z] = bp(b, 0, -b[3] + k * L / n); put('woodDark', box(.2, b[6] - b[5] + .04, .2), x, (b[5] + b[6]) / 2, z, b[4]); }
    for (let k = 0; k < n; k++) { const [x, z] = bp(b, 0, -b[3] + (k + .5) * L / n); put('iron', box(b[2] * 2 + .04, .3, .5), x, b[6] - .35, z, b[4]); }
  }
}
/** 艉楼墙: 红漆板壁(抹灰材质) + 角柱 + 两侧与后壁的槅扇窗 + 墙头披檐(青瓦); 前壁开门挂匾。 */
function castleWall(s) {
  const b = s.boxes[0], tail = s.name.split('·')[1], y0 = b[5], y1 = b[6], h = y1 - y0;
  slab('plaster', b); put('woodDark', box(b[2] * 2 + .1, .3, b[3] * 2 + .1), b[0], y0 + .15, b[1], b[4]); put('paintG', box(b[2] * 2 + .08, .34, b[3] * 2 + .08), b[0], y1 - .17, b[1], b[4]);
  for (const e of [-1, 1]) { const [x, z] = bp(b, 0, e * (b[3] - .1)); put('wood', box(.36, h, .36), x, y0 + h / 2, z, b[4]); }
  let nx, nz, ax, az, bx2, bz2, along;      // 朝外法线 + 墙外皮线
  if (tail == '左' || tail == '右') { const sd = tail == '左' ? -1 : 1, c = Math.cos(b[4]), out = sd * Math.sign(c) || sd; nx = Math.cos(b[4]) * out; nz = -Math.sin(b[4]) * out; [ax, az] = bp(b, out * b[2], -b[3]); [bx2, bz2] = bp(b, out * b[2], b[3]); along = b[3]; }
  else { const out = tail == '后' ? -1 : 1; nx = 0; nz = out; ax = b[0] - b[2]; bx2 = b[0] + b[2]; az = bz2 = b[1] + out * b[3]; along = b[2]; }
  if (out2(nx, nz, ax, az, bx2, bz2) < 0) [ax, az, bx2, bz2] = [bx2, bz2, ax, az];      // eave 要求 A→B 与法线成右手
  put('tile', eave(ax, az, bx2, bz2, nx, nz, y1 - .45, .9, .55, false, false, 0));
  const ry = Math.atan2(nx, nz), mid = [(ax + bx2) / 2, (az + bz2) / 2];
  if (tail == '前') {      // 艉楼门(在左半边, 右半边贴着艉楼梯) + 匾
    const dx = -2.1, w = 1.6, dh = 2.4, z = mid[1] + nz * .04;
    put('door', box(w, dh, .1), dx, y0 + dh / 2, z); put('woodDark', box(w + .3, .2, .16), dx, y0 + dh + .1, z); for (const e of [-1, 1]) put('woodDark', box(.16, dh, .16), dx + e * (w / 2 + .08), y0 + dh / 2, z);
    for (let r = 0; r < 4; r++) for (const e of [-.4, .4]) put('gold', ball(.05, 6, 4), dx + e, y0 + .5 + r * .5, z + .06);
    put('plaque', new THREE.PlaneGeometry(1.8, .66), 0, y1 - .95, z + .06); put('gold', box(1.95, .78, .06), 0, y1 - .95, z + .02);
  } else {      // 槅扇窗: 侧壁两樘, 后壁两樘
    const n = 2, ww = Math.min(2.4, along * 2 / 3.2);
    for (let k = 0; k < n; k++) { const t = (k + .5) / n, x = ax + (bx2 - ax) * t + nx * .03, z = az + (bz2 - az) * t + nz * .03; put('win', panel(ww, 1.5), x, y0 + 1.05, z, ry);
      put('woodDark', box(ww + .2, .12, .14), x, y0 + 1.0, z, ry); put('woodDark', box(ww + .2, .12, .14), x, y0 + 2.6, z, ry); }
  }
}
function out2(nx, nz, ax, az, bx, bz) { const ux = bx - ax, uz = bz - az; return nz * ux - nx * uz; }
/** 艉楼顶(半边): 木地板 + 下面的楞木。 */
function roofPart(s) { for (const b of s.boxes) { slab('deck', b); for (let u = -b[2] + .5; u <= b[2] - .3; u += 1.2) { const [x, z] = bp(b, u, 0); put('woodDark', box(.22, .3, b[3] * 2), x, b[5] - .15, z, b[4]); } } }
/** 艉楼栏(木): 望柱 + 寻杖 + 中枋 + 地栿。 */
function railPart(s) {
  for (const b of s.boxes) {
    const lz = b[3] >= b[2], L = (lz ? b[3] : b[2]) * 2, y0 = b[5];
    put('wood', lz ? box(.12, .1, L) : box(L, .1, .12), b[0], y0 + .95, b[1]); put('wood', lz ? box(.08, .08, L) : box(L, .08, .08), b[0], y0 + .55, b[1]); put('woodDark', lz ? box(.14, .12, L) : box(L, .12, .14), b[0], y0 + .06, b[1]);
    const n = Math.max(1, Math.round(L / 1.2)); for (let k = 0; k <= n; k++) { const t = -L / 2 + k * L / n; put('wood', box(.14, 1.1, .14), b[0] + (lz ? 0 : t), y0 + .55, b[1] + (lz ? t : 0)); }
  }
}
/** 木梯 / 跳板: 每级一块踏板 + 两根梯帮 + 扶手。跳板的顶平台是一座四柱木台。 */
function stairPart(s, gang) {
  const steps = gang ? s.boxes.slice(1) : s.boxes;
  for (const b of steps) { const lz = b[3] < b[2]; put('woodDark', lz ? box(b[2] * 2 + .1, .08, b[3] * 2 + .06) : box(b[2] * 2 + .06, .08, b[3] * 2 + .1), b[0], b[6] - .04, b[1]); }
  const a = steps[0], z = steps[steps.length - 1];
  if (!gang) {      // 艉楼梯: 沿 x 上升, 宽在 z
    for (const e of [-1, 1]) { const zz = a[1] + e * (a[3] - .05); bar('woodDark', [a[0] - .2, a[5] - .1, zz], [z[0] + .1, z[6] - .1, zz], .1, .3); }
    const zr = a[1] + (a[3] + .02); bar('wood', [a[0], a[6] + 1, zr], [z[0], z[6] + 1, zr], .07, .07);
    for (let k = 0; k < steps.length; k += 4) { const b = steps[k]; put('wood', box(.07, 1, .07), b[0], b[6] + .5, zr); }
    return;
  }
  const t = s.boxes[0];      // 跳板顶平台
  put('deck', box(t[2] * 2, .12, t[3] * 2), t[0], t[6] - .06, t[1]);
  for (const [dx, dz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) put('woodDark', box(.22, t[6] - P.groundY, .22), t[0] + dx * (t[2] - .12), (t[6] + P.groundY) / 2, t[1] + dz * (t[3] - .12));
  for (const e of [-1, 1]) { const xx = a[0] + e * (a[2] - .05); bar('woodDark', [xx, a[6] - .1, a[1] - a[3]], [xx, z[6] - .1, z[1] + z[3]], .1, .28);
    bar('rope', [xx, a[6] + .95, a[1] - a[3]], [xx, z[6] + .95, z[1] + z[3]], .04, .04); }
  for (let k = 3; k < steps.length; k += 4) { const b = steps[k]; for (const e of [-1, 1]) { put('woodDark', box(.16, b[6] - P.groundY, .16), b[0] + e * (b[2] - .08), (b[6] + P.groundY) / 2, b[1]); put('wood', box(.06, .95, .06), b[0] + e * (b[2] - .05), b[6] + .47, b[1]); } }
}
/** 桅: 收分的桅杆(铁箍) + 桅顶望斗 + 竹篾撑条的硬篷帆(帆桁上下两根) + 桅顶三角旗 + 腰上一盏灯。帆跟着桅走: 桅断帆没。 */
function mastPart(s, mm) {
  const b = s.boxes[0], x = b[0], z = b[1], y0 = b[5], top = b[6], h = top - y0;
  put('hull', cyl(.24, .36, h, 14), x, y0 + h / 2, z);
  for (let y = P.deckY + 1; y < top - 1; y += 2.6) put('iron', cyl(.38, .38, .12, 14), x, y, z);
  const ny = top - 3.2;      // 望斗: 圆木桶 + 托架
  put('woodDark', cyl(.95, .8, 1.0, 16), x, ny, z); put('wood', cyl(1.0, 1.0, .1, 16), x, ny + .5, z); put('woodDark', box(2.2, .18, .3), x, ny - .55, z); put('woodDark', box(.3, .18, 2.2), x, ny - .55, z);
  const main = mm.top > 22, sw = main ? 9.5 : 7.2, s0 = P.deckY + (main ? 3.2 : 2.6), s1 = ny - 1.2, sh = s1 - s0;
  put('sail', panel(sw, sh), x, s0, z + .45);      // 帆面(朝船首, 鼓在桅前)
  for (let k = 0; k <= Math.round(sh / 1.4); k++) put('woodDark', box(sw + .3, .1, .1), x, s0 + k * sh / Math.round(sh / 1.4), z + .52);      // 撑条
  for (const e of [-1, 1]) bar('rope', [x + e * sw / 2, s0, z + .5], [x, P.deckY + .1, z - 6], .04, .04);      // 帆脚索拉到甲板
  bar('rope', [x, top, z], [x, P.deckY + 1, z + (main ? 9 : 7)], .04, .04); bar('rope', [x, top, z], [x, P.deckY + 1, z - (main ? 8 : 5)], .04, .04);      // 前后支索
  put('flag', tris([0, 0, 0, 0, -.9, 0, 0, -.45, -2.6]), x, top + .2, z); put('gold', ball(.16, 8, 6), x, top + .3, z);
  put('iron', box(.5, .05, .05), x + .45, P.deckY + 3.0, z); put('glow', box(.3, .42, .3), x + .65, P.deckY + 2.72, z); put('woodDark', box(.34, .05, .34), x + .65, P.deckY + 2.96, z);
}
/** 床弩(三弓床弩): 弩台(木板 + 护栏) + 木架 + 三张弓 + 弦 + 上好的弩矢; 朝 face。 */
function ballista(s, m) {
  const pl = s.boxes[0]; slab('deck', pl); put('woodDark', box(pl[2] * 2 + .08, .12, pl[3] * 2 + .08), pl[0], pl[6] - .06, pl[1], pl[4]);
  const y = m.floor + P.platH, r = m.face, P3 = (u, yy, v) => mp(m, u, yy, v);
  const at = (key, g, u, yy, v, ry = 0, rx = 0, rz = 0) => { const p = P3(u, yy, v); put(key, g, p[0], p[1], p[2], r + ry, rx, rz); };
  at('woodDark', box(1.6, .2, 1.8), 0, y + .55, 1.25); for (const [du, dv] of [[-.7, .45], [.7, .45], [-.7, 2.0], [.7, 2.0]]) at('woodDark', box(.18, .5, .18), du, y + .25, dv);
  at('woodDark', box(.3, .26, 2.6), 0, y + .8, 1.1); at('iron', cyl(.24, .24, .5, 12), 0, y + .78, -.1, 0, 0, PI / 2);      // 弩身 + 绞盘
  for (const [vv, span] of [[1.9, 1.6], [1.55, 1.35], [1.2, 1.1]]) { bar('woodDark', P3(-span, y + .95, vv - .5), P3(0, y + .92, vv), .12, .12); bar('woodDark', P3(0, y + .92, vv), P3(span, y + .95, vv - .5), .12, .12); }      // 三张弓
  bar('iron', P3(-1.6, y + .96, 1.4), P3(0, y + .96, .2), .025, .025); bar('iron', P3(0, y + .96, .2), P3(1.6, y + .96, 1.4), .025, .025);
  bar('woodDark', P3(0, y + 1.02, .2), P3(0, y + 1.02, 2.7), .07, .07); bar('iron', P3(0, y + 1.02, 2.7), P3(0, y + 1.02, 3.05), .12, .12);      // 弩矢
}
/** 灵核舱: 前后两道隔舱壁(厚木板 + 铜箍)。 */
function chamberPart(s) { for (const b of s.boxes) { slab('woodDark', b); for (const y of [b[5] + .6, b[6] - .5]) put('bronze', box(b[2] * 2 + .04, .14, b[3] * 2 + .04), b[0], y, b[1], b[4]); } }
/** 左舷舱门: 两扇包铁木门(门钉)。 */
function doorPart(s) {
  const b = s.boxes[0]; slab('door', b);
  const c = Math.cos(b[4]), out = Math.sign(c * b[0]) || -1, n = 3;
  for (let r = 0; r < 4; r++) for (let k = 0; k < n; k++) { const [x, z] = bp(b, out * (b[2] + .02), -b[3] + (k + .5) * b[3] * 2 / n); put('iron', ball(.05, 6, 4), x, b[5] + .4 + r * (b[6] - b[5] - .8) / 3, z); }
  for (const y of [b[5] + .5, b[6] - .5]) { const [x, z] = bp(b, out * (b[2] + .01), 0); put('iron', box(b[2] * 2 + .04, .12, b[3] * 2), x, y, z, b[4]); }
}
/** 龙骨 + 舱底(不可破坏): 舱底木地板。 */
function keelPart(s) { for (const b of s.boxes) slab('hold', b, b[6] - b[5] - .3); }

// ---------------- 残骸: 部件打坏后露出来(part(id, true))。按部件类型出 ----------------
function ruin(s, type) {
  reseed(2000 + s.id); const b0 = s.boxes[0];
  const sticks = (n, cx, cz, rx, rz, yb, key, len) => { for (let i = 0; i < n; i++) { const l = len * (.5 + rnd() * .7), a = rnd() * 3.1, px = cx + (rnd() - .5) * rx, pz = cz + (rnd() - .5) * rz, h = rnd() * .5, ca = Math.cos(a) * l / 2, sa = Math.sin(a) * l / 2;
      bar(key, [px - ca, yb + .08 + h * .2, pz - sa], [px + ca, yb + .1 + h, pz + sa], .1 + rnd() * .1, .06 + rnd() * .08); } };
  const flats = (n, cx, cz, rx, rz, yb, key, a, b) => { for (let i = 0; i < n; i++) put(key, box(a * (.6 + rnd() * .8), .05, b * (.6 + rnd() * .8)), cx + (rnd() - .5) * rx, yb + .03 + rnd() * .2, cz + (rnd() - .5) * rz, rnd() * 3.1, (rnd() - .5) * .5, (rnd() - .5) * .5); };
  const stubs = (b, key, hmin, hmax) => { const n = Math.max(2, Math.round(b[3] * 2 / .7)); for (let k = 0; k < n; k++) { const v = -b[3] + (k + .5) * b[3] * 2 / n, [x, z] = bp(b, 0, v), hh = hmin + rnd() * (hmax - hmin); put(key, box(b[2] * 2, hh, b[3] * 2 / n + .02), x, b[5] + hh / 2, z, b[4]); } };
  if (type == 'hull') {      // 船壳: 留一截参差的断板(埋在碎石里的部分还在), 碎板散在船外地面和舱底
    for (const b of s.boxes) { if (b[6] - b[5] < 2) continue; stubs(b, 'hull', 1.2, 2.4); const c = Math.cos(b[4]), out = Math.sign(c * b[0]) || 1, [ox, oz] = bp(b, out * 2.2, 0), [ix, iz] = bp(b, -out * 1.6, 0);
      sticks(Math.round(b[3] * 1.6), ox, oz, 2.6, b[3] * 1.6, P.groundY, 'hull', 1.8); sticks(Math.round(b[3]), ix, iz, 1.4, b[3] * 1.4, P.holdY, 'wale', 1.4); }
    if (s.name.endsWith('艉') || s.name.endsWith('艏')) { const out = s.name.endsWith('艉') ? -1 : 1; stubs([b0[0], b0[1], b0[3], b0[2], PI / 2, b0[5], b0[6]], 'hull', 1.2, 2.2); sticks(10, b0[0], b0[1] + out * 2.4, b0[2] * 1.6, 2.6, P.groundY, 'hull', 1.8); }
  } else if (type == 'deck') {      // 甲板: 洞口边上挂着几根断板, 碎板和楞木掉在舱底
    for (const b of s.boxes.slice(0, 1)) { flats(12, b[0], b[1], b[2] * 1.6, b[3] * 1.6, P.holdY, 'deck', .3, 2.2); sticks(6, b[0], b[1], b[2] * 1.4, b[3] * 1.4, P.holdY, 'woodDark', 2.6);
      for (let k = 0; k < 5; k++) { const v = -b[3] + rnd() * b[3] * 2, x = b[0] + (rnd() - .5) * b[2] * 1.6; bar('deck', [x, P.deckY - .15, b[1] + v], [x + (rnd() - .5) * .6, P.deckY - 1.2 - rnd(), b[1] + v + (rnd() - .5) * .8], .3, .06); } }
  } else if (type == 'bul') { for (const b of s.boxes) { stubs(b, 'paint', .15, .45); sticks(Math.round(b[3] * 1.5), b[0], b[1], 1.4, b[3] * 1.6, P.deckY, 'paint', 1.2); } }
  else if (type == 'cwall') { stubs(b0, 'plaster', .4, 1.3); sticks(8, b0[0], b0[1], Math.max(2, b0[2] * 2), Math.max(2, b0[3] * 2), P.deckY, 'wood', 2); flats(8, b0[0], b0[1], Math.max(2, b0[2] * 2), Math.max(2, b0[3] * 2), P.deckY, 'plaster', .6, .5); flats(10, b0[0], b0[1], Math.max(2, b0[2] * 2), Math.max(2, b0[3] * 2), P.deckY, 'tile', .24, .3); }
  else if (type == 'roof') { flats(14, b0[0], b0[1], b0[2] * 1.6, b0[3] * 1.6, P.deckY, 'deck', .3, 2.2); sticks(6, b0[0], b0[1], b0[2] * 1.4, b0[3] * 1.4, P.deckY, 'woodDark', 2.6); }
  else if (type == 'rail') { sticks(6, b0[0], b0[1], Math.max(1, b0[2] * 2), Math.max(1, b0[3] * 2), b0[5], 'wood', 1.2); }
  else if (type == 'mast') {      // 桅: 甲板上一截劈裂的残桩, 桅身横倒在甲板上压着帆
    const x = b0[0], z = b0[1]; put('hull', cyl(.32, .36, 1.4, 14), x, P.deckY + .7, z); put('woodDark', cyl(.08, .3, .4, 7), x, P.deckY + 1.6, z);
    const a = .5 + rnd() * .6, L = 13; put('hull', cyl(.24, .32, L, 12), x + Math.sin(a) * L / 2, P.deckY + .45, z + Math.cos(a) * L / 2 * .3 - 2, 0, 0, PI / 2 - .05);
    flats(6, x + 2, z - 1, 6, 4, P.deckY, 'sail', 2.2, 1.6); sticks(5, x + 2, z - 1, 6, 4, P.deckY, 'woodDark', 3);
  } else if (type == 'bal') { sticks(10, b0[0], b0[1], 2.4, 2.4, b0[5], 'woodDark', 1.6); flats(3, b0[0], b0[1], 1.6, 1.6, b0[5], 'iron', .3, .2); }
  else if (type == 'door') { flats(6, b0[0] + (b0[0] < 0 ? 1.2 : -1.2), b0[1], 1.6, 1.6, P.holdY, 'door', .5, 1.2); }
  else { sticks(10, b0[0], b0[1], Math.max(2, b0[2] * 2), Math.max(2, b0[3] * 2), P.holdY, 'woodDark', 2.2); }
}

// ================= 搭场景: 逐件读部件清单(整条船转 90°: 船首朝 +x) =================
const mount = (n) => D.mounts.find(m => m.name == n), mast = (n) => D.masts.find(m => m.name == n);
/** 挂灯(船体局部): 船首两侧、艉楼前壁两角、艉楼后角。 */
const LAMPS = [[-2.4, P.deckY + 2.0, 21.8], [2.4, P.deckY + 2.0, 21.8], [-4.9, P.deckY + 2.4, P.castleZ + .9], [4.9, P.deckY + 2.4, P.castleZ + .9], [-4.0, P.castleY - 1.2, P.stZ[0] - .6], [4.0, P.castleY - 1.2, P.stZ[0] - .6]];
placed(0, 0, 0, PI / 2, () => {
  for (const s of D.parts) {
    const n = s.name;
    part(s.solid ? -1 : s.id);
    if (n == '龙骨') keelPart(s);
    else if (n.startsWith('船壳')) { hullPart(s); part(s.id, true); ruin(s, 'hull'); }
    else if (n.startsWith('甲板')) { deckPart(s); part(s.id, true); ruin(s, 'deck'); }
    else if (n.startsWith('舷墙')) { bulPart(s); part(s.id, true); ruin(s, 'bul'); }
    else if (n.startsWith('艉楼墙')) { castleWall(s); part(s.id, true); ruin(s, 'cwall'); }
    else if (n.startsWith('艉楼顶')) { roofPart(s); part(s.id, true); ruin(s, 'roof'); }
    else if (n.startsWith('艉楼栏')) { railPart(s); part(s.id, true); ruin(s, 'rail'); }
    else if (n == '艉楼梯') stairPart(s, false);
    else if (n == '跳板') stairPart(s, true);
    else if (n.startsWith('桅')) { mastPart(s, mast(n)); part(s.id, true); ruin(s, 'mast'); }
    else if (n.startsWith('床弩')) { ballista(s, mount(n)); part(s.id, true); ruin(s, 'bal'); }
    else if (n == '灵核舱') { chamberPart(s); part(s.id, true); ruin(s, 'chamber'); }
    else if (n.startsWith('舱门')) { doorPart(s); part(s.id, true); ruin(s, 'door'); }
  }
  part(-1);
  // ---- 不属于任何部件的骨架(打穿了船壳 / 甲板它们还在): 甲板下的横梁、艉楼前的檐柱 ----
  for (let z = P.stZ[0] + 1; z < P.stZ[P.stZ.length - 1] - .5; z += 2.0) { let hb = 0; for (let i = 0; i + 1 < P.stZ.length; i++) if (z >= P.stZ[i] && z <= P.stZ[i + 1]) hb = P.stB[i] + (P.stB[i + 1] - P.stB[i]) * (z - P.stZ[i]) / (P.stZ[i + 1] - P.stZ[i]);
    put('woodDark', box(hb * 2 - P.hullT * 2 - .1, .36, .26), 0, P.deckY - P.deckT - .18, z); }
  // ---- 灵核: 青铜莲台托着一团青光, 外套两道转环(游戏里是一个 Actor; 碎了 Unity 由 RescueView 换成碎片) ----
  { const [x, y, z] = P.core; put('bronze', cyl(.9, 1.1, .35, 20), x, y + .17, z); put('bronze', cyl(.35, .6, .9, 16), x, y + .8, z); put('bronze', cyl(.8, .4, .3, 20), x, y + 1.35, z);
    put('core', ball(.62, 20, 14), x, y + 2.05, z); put('gold', torus(.95, .05, 6, 40), x, y + 2.05, z, .3, PI / 2); put('gold', torus(1.05, .05, 6, 40), x, y + 2.05, z, 1.4, PI / 2.6); }
  // ---- 灯: 船首、艉楼四角各一盏挂灯 ----
  for (const [x, y, z] of LAMPS) { put('woodDark', box(.06, .5, .06), x, y + .45, z); put('glow', cyl(.2, .22, .44, 10), x, y, z); put('paint', cyl(.24, .24, .06, 10), x, y + .24, z); put('paint', cyl(.24, .24, .06, 10), x, y - .24, z); }
  // ---- 灵翼(收拢在两舷的四片鳍翼, 竹骨绢面; 外观, 不可破坏) ----
  for (const sd of [-1, 1]) for (const [z0, len] of [[4.5, 6], [12, 4.5]]) {
    const hb = 5.6, rx = sd * (hb + .1);
    for (let k = 0; k < 5; k++) { const t = k / 4; bar('woodDark', [rx, P.deckY - 1.2, z0], [rx + sd * (2.4 + 1.2 * t), P.deckY - 2.6 - 1.4 * t, z0 + len * t], .1, .1); }
    put('sail', tris([rx, P.deckY - 1.2, z0, rx + sd * 2.4, P.deckY - 2.6, z0, rx + sd * 3.6, P.deckY - 4.0, z0 + len, rx, P.deckY - 1.2, z0, rx + sd * 3.6, P.deckY - 4.0, z0 + len, rx + sd * .2, P.deckY - 1.6, z0 + len * .8]));
  }
});
part(-1);
const W = (x, y, z) => [z, y, -x];      // 船体局部 → 网页世界(船首朝 +x)

// ---------------- 锁龙涧: 卵石滩 + 两岸崖壁(纯外观) ----------------
put('beach', new THREE.PlaneGeometry(900, 900).rotateX(-PI / 2), 0, P.groundY, 0);
reseed(77);
for (let i = 0; i < 26; i++) { const sd = i % 2 ? 1 : -1, x = -300 + (i >> 1) * 50 + (rnd() - .5) * 20; peak('hill', x, -4, sd * (150 + rnd() * 40), 45 + rnd() * 30, 80 + rnd() * 70, i * 2.3); }      // 涧两岸的峭壁(涧宽约 270 米, 同 SuolongGorge)
for (let i = 0; i < 40; i++) { const x = (rnd() - .5) * 120, z = (rnd() - .5) * 90; if (Math.abs(x) < 26 && Math.abs(z) < 9) continue; const r = .4 + rnd() * 1.6; put('hill', ball(r, 6, 4), x, P.groundY + r * .3, z, rnd() * 3, rnd(), rnd()); }      // 滩上的乱石

// ---------------- 接触暗影与灯 ----------------
setAO([[1, 0, 0, 23, 5.4, 0, P.groundY, .38, 2.4, 2.0], [2, (P.stZ[0] + P.castleZ) / 2, 0, (P.castleZ - P.stZ[0]) / 2, 4.6, P.deckY, P.castleY, .3, 3.4, 1.6, .3]]);
setLamps([], [0, 0, 0, 0], 0, 1, 0, 3.2, LAMPS.map(([x, y, z]) => [...W(x, y, z), 7]));

finish(M);
// 仅网页: 等身人当尺度参照(Unity 里是 GuanxingCrowd 画的护舟十人队与同门) —— 床弩座位上的操弩手、甲板站位上的同门、右舷外地面列队
const men = new THREE.Group(); scene.add(men);
{ const mg = new THREE.CapsuleGeometry(.24, 1.27, 4, 8), crew = new THREE.MeshStandardMaterial({ color: 0x5a1f17, roughness: .8 }), ally = new THREE.MeshStandardMaterial({ color: 0xd8d4c8, roughness: .8 });
  const man = (m, x, y, z) => { const o = new THREE.Mesh(mg, m); o.position.set(...W(x, y + .875, z)); o.castShadow = true; men.add(o); };
  for (const m of D.mounts) { const c = Math.cos(m.face), s = Math.sin(m.face); man(crew, m.x - s * .3, m.floor + P.platH, m.z - c * .3); }
  for (const [x, z] of [[-4.6, -9], [4.3, 13], [-3.8, 16.5], [2.5, -5], [-1.5, 9], [1, -9]]) man(crew, x, P.deckY, z);
  for (let i = 0; i < 12; i++) { const q = D.slots[i * 2]; man(ally, q[0], q[1], q[2]); }
  for (let i = 0; i < 12; i++) man(ally, 12.5 + (i % 4) * 2, P.groundY, -12 + Math.floor(i / 4) * 3.4); }

makeLights({ color: new THREE.Color(1.0, 0.66, 0.42), intensity: 4.6, extent: 60, far: 400, dist: 200, target: [0, 6, 0], env: 0.7 });
makePost({ bloom: 0.4, bloomTh: 0.9 });

const VIEWS = {
  a: [34, 11, -40, 0, 7, 0, 45],             // 右舷船首方向看全船(跳板、舷门、两座床弩)
  b: [-16, 11.6, 1.5, 14, 6.4, 0, 62],       // 站在艉楼顶望甲板(桅、帆、床弩、船首)
  c: [6, 4.2, 42, 0, 8, 0, 48],              // 左舷平视(舱门、护舷大木、灵翼)
  d: [-46, 24, 26, 0, 7, 0, 40],             // 艉楼后上方鸟瞰
  e: [-1, 6.2, 3.2, -1, 2.6, 0, 70],         // 甲板洞口往下看灵核舱(打掉甲板·左3 / 右3 后)
  k: [30, 16, -34, -2, 6, 0, 45],            // 打坏部件的演示机位(同 Unity 的 ship_brk)
};
const byName = (pre) => D.parts.filter(s => !s.solid && s.name.startsWith(pre)).map(s => s.id);
startLab(VIEWS, 'a', { M, D, men, dead, byName,
  /** 打坏名字以 pre 开头的部件; restore() 全部复原。 */
  break(pre) { const ids = byName(pre); setDead(M, ids, true); return ids.length; },
  restore() { setDead(M, [...dead], false); },
});
