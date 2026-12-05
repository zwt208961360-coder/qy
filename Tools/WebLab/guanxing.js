// 青云 · 观星楼建模台(正道第六章「酣战」): 读 Core 导出的部件清单(data/guanxing.json), 按部件类型调用构件库(kit.js)建模。
// 流水线见 Docs/BUILD_KIT.md: Core 的部件清单是唯一的事实来源 —— 每个可破坏部件 = 清单里的一条(id / 盒子 / 所在层), 这里把它建成真实的构造;
// 附着在部件上的东西(这段墙头的腰檐、斗拱、檐柱, 墙帽垛口, 柱础雀替)用 part(id) 记在同一部件名下, 打坏了一起消失, 换成 ruin(s) 的残骸。
// Unity 侧: Game/GuanxingModel.cs(逐函数对应本文件) 直接读 GuanxingPlan.Build(), 不经 JSON。
//
// 营造依据(每样东西现实里是干什么的):
//   外院 = 城墙式院墙: 城砖墙身带收分、条石下碱、墙顶马道外侧垛口(弩手掩体)内侧宇墙; 观星门上一座三间城门楼。参照明清城墙与北京古观象台的砖台。
//   楼 = 砖木混合的楼阁: 一层是城砖实墙(只开南门, 像钟鼓楼的城台); 二层起每面四个红墙墙墩夹三樘槅扇窗(槛墙 + 槅扇 + 上槛额枋);
//        每层墙头出一圈腰檐(额枋 → 平板枋 → 斗拱 → 檐椽 → 黄琉璃筒瓦, 翼角起翘, 戗脊), 上一层的槛墙压着下一层的围脊;
//        楼内每层 12 根朱漆大柱(柱础 / 栌斗 / 替木)托着楼板梁架, 中间 16×16 的天井围栏杆; 西南角两跑转角木梯。
//   观星台 = 楼顶露天平台: 方砖墁地, 四周砖砌女墙压面石, 北侧须弥座上立浑天仪(四龙柱托地平环, 子午环, 赤道环, 内套三辰仪 / 四游仪 / 窥管), 另有圭表与日晷。
import { THREE, scene, setU, setAO, setLamps, surfMat, put, part, placed, limb, box, cyl, lathe, ball, torus, frust, panel, bar, tube, peak, lerp, rnd, reseed, roofAt, dougongLine, balustrade, lantern, eave,
  finish, setDead, dead, makeLights, makePost, startLab } from './kit.js';

const D = await (await fetch('data/guanxing.json')).json();
const P = D.plan, tx = P.tx, tz = P.tz, TH = P.TH, SH = P.SH, WT = P.wallT, AH = P.AH, PI = Math.PI;

// ---------------- 黄昏(攻城战): 西南低垂的残阳, 战火映红的天际 —— 与山门同一套大气/光照/后期, 只换参数(Unity: GuanxingScene.Dusk()) ----------------
setU({ uSunDir: [-0.70, 0.34, 0.63], uSunCol: [2.3, 1.2, 0.6], uFogCol: [0.30, 0.24, 0.34], uFogScat: [1.0, 0.55, 0.3], uFog: [0.00035, 0.0, 0.03, 0.0016], uFogMax: 0.8, uFogScatPow: 4.0,
  uCloudShade: 0.2, uSkyTop: [0.07, 0.11, 0.30], uSkyHor: [0.93, 0.50, 0.27], uCloudLit: [1.25, 0.62, 0.40], uCloudDark: [0.24, 0.19, 0.30], uCloudCov: -0.03 });

// ---------------- 材质表(Unity: GuanxingModel.M) ----------------
const M = {
  brick: surfMat(17, 0x6f6c68, { blk: [.48, .13], bump: 1.6 }), plinth: surfMat(2, 0x8a857c, { blk: [1.3, .45], bump: 2 }), plaster: surfMat(16, 0x7c2a1f, { blk: [9, 1.2] }),
  paving: surfMat(19, 0x77736c, { blk: [1.1, .4], bump: 1.6 }), pave2: surfMat(18, 0x807b73, { blk: [1.6, .8], bump: 1.8 }), earth: surfMat(20, 0x3f3a35), deck: surfMat(18, 0x8d887f, { blk: [.8, .8], bump: 1.4 }),
  stone: surfMat(0, 0xb9b4aa), tile: surfMat(15, 0xa8842c, { side: THREE.DoubleSide, bump: 1.2 }), ridge: surfMat(4, 0x8a631c),
  wood: surfMat(4, 0x6a1a11), woodDark: surfMat(4, 0x42291a), floor: surfMat(12, 0x70502f, { blk: [3.6, .3], bump: 1.2 }), door: surfMat(4, 0x7a1d13),
  paintG: surfMat(14, 0x22483e), paintB: surfMat(14, 0x1e3357), gold: surfMat(6, 0xc79a3a), bronze: surfMat(6, 0x5a4424), iron: surfMat(6, 0x2a2622),
  win: surfMat(13, 0x64180f, { blk: [1.25, 4.3], emit: 0.6, side: THREE.DoubleSide }), city: surfMat(0, 0x6a6258), cityRoof: surfMat(15, 0x2b2f33), hill: surfMat(5, 0x4a4540, { bump: 1.3 }),
  glow: new THREE.MeshBasicMaterial({ color: new THREE.Color(1.7, 0.95, 0.4) }),
};
function plaqueMat(text) {      // 匾额: 深蓝底金框金字(Unity: BuildKit.PlaqueTex)
  const c = document.createElement('canvas'); c.width = 600; c.height = 220; const g = c.getContext('2d');
  g.fillStyle = '#0b1a33'; g.fillRect(0, 0, 600, 220); g.strokeStyle = '#c9a24a'; g.lineWidth = 10; g.strokeRect(12, 12, 576, 196);
  g.fillStyle = '#e2bd62'; g.font = 'bold 150px KaiTi, STKaiti, "Kaiti SC", serif'; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(text, 300, 116);
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 8; return new THREE.MeshStandardMaterial({ map: t, roughness: .45, metalness: .2 });
}
M.plaque1 = plaqueMat('觀星門'); M.plaque2 = plaqueMat('觀星樓');

// ---------------- 小工具 ----------------
const min0 = (s) => { let y = 1e9; for (const b of s.boxes) y = Math.min(y, b[5]); return y; };
/** 楼墙 / 窗这类贴在楼身四面的部件: 在哪一面(ns: 南北面; sg: +1 南/东)、沿墙的区间 [a,b](相对楼心)、第几层(0 起)、朝外法线。 */
function wallInfo(s) {
  const [x, z, hw, hd] = s.boxes[0], ns = hw > hd, sg = ns ? Math.sign(z - tz) : Math.sign(x - tx), c = ns ? x - tx : z - tz, h = ns ? hw : hd;
  return { ns, sg, a: c - h, b: c + h, len: h * 2, mid: c, st: Math.floor(min0(s) / SH + .01), nx: ns ? 0 : sg, nz: ns ? sg : 0 };
}
/** 墙上一点: 沿墙坐标 u, 距墙中线向外 off 米。 */
const Wp = (I, u, off) => { const o = TH - WT / 2 + off; return I.ns ? [tx + u, tz + I.sg * o] : [tx + I.sg * o, tz + u]; };
/** 沿墙摆一个盒子: 沿墙长 lu、高 hh、厚 lv, 中心在沿墙 u、高 y、距墙中线向外 off。 */
function wb(I, key, lu, hh, lv, u, y, off) { const [px, pz] = Wp(I, u, off); return put(key, I.ns ? box(lu, hh, lv) : box(lv, hh, lu), px, y, pz); }

// ================= 各类部件 =================
/** 院墙一段(≤10 米): 城砖墙身(收分) + 条石下碱 + 压面石 + 外侧垛口 + 内侧宇墙。 */
function courtWall(s) {
  const [x, z, hw, hd, , y0, y1] = s.boxes[0], ax = hw > hd, len = (ax ? hw : hd) * 2, th = (ax ? hd : hw) * 2, h = y1 - y0;
  const out = ax ? Math.sign(z - (P.cz0 + P.cz1) / 2) : Math.sign(x - (P.cx0 + P.cx1) / 2);
  const B = (key, lu, hh, lv, u, y, v) => put(key, ax ? box(lu, hh, lv) : box(lv, hh, lu), ax ? x + u : x + v * out, y, ax ? z + v * out : z + u);
  put('brick', ax ? frust(len, h - .3, th + .5, len, th) : frust(th + .5, h - .3, len, th, len), x, y0 + (h - .3) / 2, z);
  B('plinth', len, 1.1, th + .8, 0, y0 + .55, 0); B('plinth', len, .3, th + .36, 0, y1 - .15, 0);
  const n = Math.max(1, Math.round(len / 2.0)), pitch = len / n;
  for (let i = 0; i < n; i++) { const u = -len / 2 + (i + .5) * pitch; B('brick', pitch - .55, 1.0, .5, u, y1 + 1.05, th / 2 - .07); B('plinth', pitch - .45, .12, .62, u, y1 + 1.61, th / 2 - .07); }
  B('brick', len, .55, .5, 0, y1 + .275, th / 2 - .07);
  B('brick', len, .7, .4, 0, y1 + .35, -(th / 2 - .2)); B('plinth', len, .1, .5, 0, y1 + .75, -(th / 2 - .2));
}

/** 一段墙头上的腰檐: 额枋 → 平板枋 → 斗拱 → 檐椽 → 筒瓦 → 围脊; 转角端翼角起翘 + 戗脊(转角归南北面的墙段)。beams = false: 只出瓦面(楼门上方, 门洞比额枋高)。 */
function eaveOn(I, beams = true) {
  const y0 = I.st * SH, ea = I.a <= -TH + .01, eb = I.b >= TH - .01, [ax, az] = Wp(I, I.a, WT / 2), [bx, bz] = Wp(I, I.b, WT / 2), ye = y0 + 7.35, out = 3.2, rise = 1.95;
  const g = eave(ax, az, bx, bz, I.nx, I.nz, ye, out, rise, ea, eb, 1.0); put('tile', g);
  if (I.ns) for (const h of [g.userData.hipA, g.userData.hipB]) if (h) { put('ridge', tube(h, .16)); const e = h[h.length - 1]; put('ridge', box(.32, .5, .32), e[0], e[1] + .16, e[2]); }
  wb(I, 'ridge', I.len, .42, .3, I.mid, ye + rise + .12, WT / 2 + .12);
  const n = Math.max(1, Math.round(I.len / .5)), ry = Math.atan2(I.nx, I.nz);
  for (let i = 0; i < n; i++) { const [px, pz] = Wp(I, I.a + (i + .5) * I.len / n, WT / 2 + 1.7); put('wood', box(.13, .13, 3.2), px, ye + .41, pz, ry, .375); }
  wb(I, 'wood', I.len, .18, .1, I.mid, ye - .06, WT / 2 + out - .06);
  if (!beams) return;
  wb(I, 'paintG', I.len, .6, .26, I.mid, y0 + 5.8, WT / 2 + .1); wb(I, 'gold', I.len, .05, .3, I.mid, y0 + 5.56, WT / 2 + .1); wb(I, 'paintB', I.len, .2, .56, I.mid, y0 + 6.2, WT / 2 + .2);
  const [dax, daz] = Wp(I, I.a, WT / 2 + .3), [dbx, dbz] = Wp(I, I.b, WT / 2 + .3); dougongLine(dax, daz, dbx, dbz, y0 + 6.3, 1.6);
}
/** 檐柱(二层起, 半露在墙外, 立在下一层的围脊上)。 */
function facadeCol(I, u) { const [px, pz] = Wp(I, u, WT / 2 + .14), y0 = I.st * SH; put('wood', cyl(.3, .34, 4.8, 16), px, y0 + 3.1, pz); put('stone', box(.84, .28, .84), px, y0 + .64, pz); }

/** 楼墙部件: 一层的城砖墙段 / 门楣; 二层起的墙墩(红墙 + 砖下碱 + 檐柱)、窗间(槛墙 + 榻板 + 上槛横墙)。腰檐跟着墙段走。 */
function towerWall(s) {
  const I = wallInfo(s), y0 = I.st * SH, tail = s.name.split('·')[2];
  if (tail == '门楣') { wb(I, 'brick', I.len, 2, WT, I.mid, y0 + 8, 0); wb(I, 'woodDark', I.len + .6, .6, WT + .24, I.mid, y0 + 7.32, 0); eaveOn(I, false); return; }
  if (I.st == 0) {      // 一层: 城砖实墙, 条石台明 + 砖下碱 + 腰线石
    wb(I, 'brick', I.len, SH, WT, I.mid, y0 + SH / 2, 0); wb(I, 'plinth', I.len, 1.4, WT + .6, I.mid, .7, 0); wb(I, 'brick', I.len, 1.6, WT + .24, I.mid, 2.2, 0); wb(I, 'plinth', I.len, .26, WT + .16, I.mid, 5.2, 0);
  } else if (tail[0] == '墩') {
    wb(I, 'plaster', I.len, SH, WT, I.mid, y0 + SH / 2, 0); wb(I, 'brick', I.len, 1.2, WT + .12, I.mid, y0 + .6, 0);
    if (I.a > -TH + .01) facadeCol(I, I.a + .3); else if (I.ns) facadeCol(I, I.a - .14);      // 窗边立檐柱; 转角柱只立一根(归南北面的墙墩)
    if (I.b < TH - .01) facadeCol(I, I.b - .3); else if (I.ns) facadeCol(I, I.b + .14);
  } else {      // 窗间: 窗下槛墙 + 窗上横墙
    wb(I, 'brick', I.len, 1.2, WT, I.mid, y0 + .6, 0); wb(I, 'stone', I.len, .14, WT + .3, I.mid, y0 + 1.27, 0); wb(I, 'plaster', I.len, 3.5, WT, I.mid, y0 + 7.25, 0);
  }
  eaveOn(I);
}
/** 一樘槅扇窗(5 × 4.3 米, 四扇): 花纹与窗纸透光都在材质 13 里, 几何只是一块面板 + 上下槛。 */
function windowPart(s) {
  const I = wallInfo(s), b = s.boxes[0], h = b[6] - b[5], [px, pz] = Wp(I, I.mid, 0);
  put('win', panel(I.len, h), px, b[5], pz, Math.atan2(I.nx, I.nz));
  wb(I, 'wood', I.len, .16, .3, I.mid, b[5] + .08, 0); wb(I, 'wood', I.len, .16, .3, I.mid, b[6] - .08, 0);
}
/** 大柱: 柱础(础石 + 鼓镜) + 收分的朱漆柱身 + 栌斗 + 十字替木。 */
function pillar(s) {
  const [x, z, , , , y0, y1] = s.boxes[0], h = y1 - y0;
  put('stone', box(1.5, .3, 1.5), x, y0 + .15, z); put('stone', lathe([[0, 0], [.78, 0], [.8, .12], [.7, .3], [.6, .36], [0, .36]], 20), x, y0 + .3, z);
  put('wood', cyl(.5, .56, h - 1.46, 20), x, y0 + .66 + (h - 1.46) / 2, z);
  put('paintB', box(1.15, .4, 1.15), x, y1 - .6, z); put('paintG', box(2.6, .34, .42), x, y1 - .23, z); put('paintG', box(.42, .34, 2.6), x, y1 - .23, z);
  const sx = x < tx ? 1 : -1;      // 柱上挂一盏灯(朝楼心一侧): 铁钩 + 纱灯
  put('iron', box(.5, .05, .05), x + sx * .7, y0 + 3.6, z); put('glow', box(.26, .36, .26), x + sx * .88, y0 + 3.36, z); put('woodDark', box(.3, .05, .3), x + sx * .88, y0 + 3.56, z);
}
/** 两扇板门(门钉、铺首、门闩) + 抱框门槛 + 上方走马板(可挂匾)。cx,cz 门心; w,h 门洞; face 门外一侧(+1 = 南); th 门扇所在的进深位置。 */
function doorLeaves(cx, cz, w, h, leafH, rows, cols, plaqueKey, bars) {
  const lw = w / 2 - .22;
  for (const sd of [-1, 1]) {
    const lx = cx + sd * (lw / 2 + .03);
    put('door', box(lw, leafH, .26), lx, leafH / 2, cz);
    for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) put('gold', ball(.085, 6, 4), cx + sd * (.45 + c * (lw - .7) / (cols - 1)), .7 + r * (leafH - 1.4) / (rows - 1), cz + .14);
    put('gold', cyl(.2, .2, .06, 12), cx + sd * .42, leafH * .46, cz + .16, 0, PI / 2); put('gold', torus(.16, .025, 6, 16), cx + sd * .42, leafH * .46 - .12, cz + .2);      // 铺首衔环
    for (let k = 0; k < 5; k++) put('door', box(lw - .12, .16, .1), lx, .55 + k * (leafH - 1.1) / 4, cz - .17);      // 门背后的穿带: 五道横木, 与门板同漆(钉住竖板的)
    put('door', box(.2, leafH, .12), cx + sd * (w / 2 - .34), leafH / 2, cz - .17);      // 门轴一侧的大边
    put('wood', box(.2, h, .5), cx + sd * (w / 2 - .1), h / 2, cz);      // 抱框
  }
  for (const yb of bars) { put('woodDark', box(w * .9, .24, .22), cx, yb, cz - .36); for (const bx of [-.36, -.14, .14, .36]) put('iron', box(.1, .42, .36), cx + bx * w, yb, cz - .31); }      // 门闩: 齐胸高的横木, 搭在门扇背后的铁闩架里(大门上下两道)
  put('stone', box(w, .22, .5), cx, .11, cz);      // 门槛
  if (h - leafH > .3) {      // 走马板 + 匾
    put('wood', box(w - .4, h - leafH, .2), cx, (h + leafH) / 2, cz); put('wood', box(w - .4, .2, .4), cx, leafH + .1, cz);
    if (plaqueKey) { put(plaqueKey, new THREE.PlaneGeometry(3.3, 1.2), cx, (h + leafH) / 2 + .05, cz + .5, 0, .12); put('gold', box(3.5, 1.4, .08), cx, (h + leafH) / 2 + .05, cz + .44, 0, .12); }
  }
}
/** 木梯(一层一架, 转角两跑, 宽 3.6 米的主楼梯): 踏板 + 每跑三根楼梯帮 + 外侧栏杆与中间扶手 + 转角平台(四根立柱托着)。尺寸全取自平面常数, 与 Core 的踏步碰撞盒逐级对应。 */
function stairPart(s) {
  const y0 = min0(s) + P.stairT - P.stairRise, N = P.stairN, R = P.stairRise, G = P.stairRun, W = P.stairW, xm = (P.stairX0 + P.stairX1) / 2, zm = (P.stairSZ0 + P.stairSZ1) / 2, ym = y0 + N * R, fx = P.stairFootX;
  for (let k = 0; k < N - 1; k++) put('woodDark', box(G + .04, .08, W - .1), fx - (k + .5) * G, y0 + (k + 1) * R - .04, zm);      // 第一跑: 贴南墙, 向西上
  for (let k = 0; k < N - 1; k++) put('woodDark', box(W - .1, .08, G + .04), xm, ym + (k + 1) * R - .04, P.wellZ1 - (k + .5) * G);      // 第二跑: 贴西墙, 向北上
  put('woodDark', box(W, .12, W), xm, ym - .06, zm); for (const [dx, dz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) put('woodDark', box(.24, ym - y0 - .12, .24), xm + dx * (W / 2 - .14), (y0 + ym - .12) / 2, zm + dz * (W / 2 - .14));
  for (const o of [-1, 0, 1]) {      // 楼梯帮
    bar('woodDark', [fx + G * .5, y0 - .2, zm + o * (W / 2 - .08)], [P.stairX1, ym - .2 - R, zm + o * (W / 2 - .08)], .12, .36);
    bar('woodDark', [xm + o * (W / 2 - .08), ym - .2, P.wellZ1], [xm + o * (W / 2 - .08), ym + N * R - .2 - R, P.wellZ0 - G * .5], .12, .36);
  }
  const zn = P.stairSZ0 + .06, xe = P.stairX1 - .06;      // 栏杆: 第一跑北侧 + 中间扶手; 第二跑东侧 + 中间扶手
  for (const zz of [zn, zm]) bar('wood', [fx, y0 + 1.0, zz], [P.stairX1, ym + 1.0, zz], .08, .1);
  for (const xx of [xe, xm]) bar('wood', [xx, ym + 1.0, P.wellZ1], [xx, ym + N * R + 1.0 - R, P.wellZ0], .08, .1);
  for (let k = 0; k < N - 1; k += 2) { for (const zz of [zn, zm]) put('wood', box(.08, 1.0, .08), fx - (k + .5) * G, y0 + (k + 1) * R + .5, zz); for (const xx of [xe, xm]) put('wood', box(.08, 1.0, .08), xx, ym + (k + 1) * R + .5, P.wellZ1 - (k + .5) * G); }
  put('wood', box(.14, 1.2, .14), xe, ym + .6, zn);
}
/** 拒马: 一根横木上交叉穿着削尖的木桩。 */
function barricade(s) {
  const [x, z, hw, , yaw, y0] = s.boxes[0], w = hw * 2;
  placed(x, y0, z, yaw, () => {
    bar('woodDark', [-w / 2, .72, 0], [w / 2, .72, 0], .2, .2);
    for (let u = -w / 2 + .4; u <= w / 2 - .3; u += .8) { bar('woodDark', [u, .05, -.85], [u, 1.5, .85], .11, .11); bar('woodDark', [u + .2, .05, .85], [u + .2, 1.5, -.85], .11, .11); }
  });
}
/** 床弩: 木架 + 弩臂 + 弦 + 上好的弩矢, 朝 +z。 */
function ballista(s) {
  const [x, z, , , yaw, y0] = s.boxes[0];
  placed(x, y0, z, yaw, () => {
    put('woodDark', box(2.0, .24, 3.0), 0, .42, 0); for (const [dx, dz] of [[-.85, -1.3], [.85, -1.3], [-.85, 1.3], [.85, 1.3]]) put('woodDark', box(.24, .5, .24), dx, .25, dz);
    put('woodDark', box(.36, .3, 3.5), 0, 1.0, .1); put('iron', cyl(.3, .3, .2, 12), 0, .95, -1.5, 0, 0, PI / 2);
    bar('woodDark', [-1.9, 1.22, .5], [0, 1.16, 1.3], .16, .16); bar('woodDark', [0, 1.16, 1.3], [1.9, 1.22, .5], .16, .16);
    bar('iron', [-1.9, 1.22, .5], [0, 1.2, -.9], .03, .03); bar('iron', [0, 1.2, -.9], [1.9, 1.22, .5], .03, .03);
    bar('woodDark', [0, 1.3, -.9], [0, 1.3, 1.9], .08, .08); bar('iron', [0, 1.3, 1.9], [0, 1.3, 2.3], .14, .14);
  });
}

// ---------------- 不可破坏的结构 ----------------
/** 一块楼板(按柱网分格的可破坏部件): 木地板(材质 12) + 底下的楞木; 观星台台面是方砖。 */
function slabTile(s) {
  const top = s.name.startsWith('台面');
  for (const [x, z, hw, hd, , y0, y1] of s.boxes) {
    put(top ? 'deck' : 'floor', box(hw * 2, y1 - y0, hd * 2), x, (y0 + y1) / 2, z);
    if (hw > 1.5 && hd > 1.5) for (let u = -hw + 1.2; u <= hw - 1.1; u += 2.4) put('woodDark', box(.3, .4, hd * 2), x + u, y0 - .2, z);      // 楞木
  }
}
/** 梁架上不可破坏的小块: 柱脚、梯口(楼板块打掉以后它们还在, 柱子和梯口不悬空)。 */
function slabFrame(s) { const top = s.name == '观星台'; for (const [x, z, hw, hd, , y0, y1] of s.boxes) put(top ? 'deck' : 'floor', box(hw * 2 + .02, y1 - y0 + .02, hd * 2 + .02), x, (y0 + y1) / 2, z); }
/** 观星台台沿: 砖砌女墙 + 压面石。 */
function parapet(s) { for (const [x, z, hw, hd, , y0, y1] of s.boxes) { put('brick', box(hw * 2, y1 - y0 - .2, hd * 2), x, (y0 + y1 - .2) / 2, z); put('stone', box(hw * 2 + .16, .2, hd * 2 + .16), x, y1 - .1, z); } }
/** 门楼: 观星门上方的砖过梁 + 墙顶一座三间城门楼(石台明、六柱、额枋斗拱、庑殿顶、匾)。 */
function gateTower(s) {
  for (const [x, z, hw, hd, , y0, y1] of s.boxes) { put('brick', box(hw * 2, y1 - y0, hd * 2 + .5), x, (y0 + y1) / 2, z); put('plinth', box(hw * 2 + .3, .5, hd * 2 + .7), x, y0 + .25, z); }
  const z = P.cz1, y = P.cWallH;
  put('plinth', box(15.4, .5, 5.0), 0, y + .25, z); put('stone', box(15.0, .12, 4.6), 0, y + .56, z);
  for (const x of [-6.3, -2.3, 2.3, 6.3]) for (const dz of [-1.7, 1.7]) { put('wood', cyl(.24, .27, 3.5, 16), x, y + 2.37, z + dz); put('stone', box(.7, .2, .7), x, y + .68, z + dz); }
  for (const dz of [-1.7, 1.7]) { put('paintG', box(13.2, .46, .3), 0, y + 3.9, z + dz); put('paintB', box(13.6, .16, .5), 0, y + 4.2, z + dz); dougongLine(-6.6, z + dz, 6.6, z + dz, y + 4.28, 1); }
  for (const x of [-6.3, 6.3]) { put('paintG', box(.3, .46, 3.4), x, y + 3.9, z); put('plaster', box(.3, 3.0, 3.1), x, y + 2.1, z); }
  put('plaster', box(12.3, 3.0, .28), 0, y + 2.1, z - 1.7);      // 后檐墙(朝院内一面封住, 朝外一面敞开)
  roofAt(0, y + 4.94, z, 17.2, 7.4, 2.6, 9.6, .8);
  put('plaque1', new THREE.PlaneGeometry(3.3, 1.2), 0, y + 3.2, z + 1.98, 0, .1); put('gold', box(3.5, 1.4, .08), 0, y + 3.2, z + 1.92, 0, .1);
}
/** 浑天仪: 须弥座 → 十字水趺 + 鳌云柱 → 四龙柱托地平环 → 子午环、赤道环(六合仪) → 内套三辰仪、四游仪、窥管。 */
function armillary(s) {
  const [x, , z] = P.armillary, y = P.summitY, hub = y + 4.2, R0 = 2.75;
  put('stone', box(7, .5, 7), x, y + .25, z); put('stone', box(6.4, .5, 6.4), x, y + .75, z); put('stone', box(6.8, .4, 6.8), x, y + 1.2, z);
  put('bronze', box(4.8, .22, .5), x, y + 1.51, z); put('bronze', box(.5, .22, 4.8), x, y + 1.51, z);
  put('bronze', lathe([[0, 0], [.7, 0], [.62, .2], [.3, .5], [.22, 1.2], [.34, 1.5], [.5, 1.62], [0, 1.62]], 16), x, y + 1.62, z);
  const q = R0 * .7071;
  for (const [sx, sz] of [[1, 1], [1, -1], [-1, 1], [-1, -1]]) {      // 龙柱: 盘曲向上, 龙首托环
    const pts = [[q + .25, 1.6, q + .25], [q + .45, 2.3, q + .1], [q + .05, 3.0, q + .4], [q + .2, 3.6, q + .05], [q, 4.1, q]];
    for (let i = 0; i + 1 < pts.length; i++) limb('bronze', [x + sx * pts[i][0], y + pts[i][1], z + sz * pts[i][2]], [x + sx * pts[i + 1][0], y + pts[i + 1][1], z + sz * pts[i + 1][2]], .19 - i * .02, .17 - i * .02, 8);
    put('bronze', ball(.24, 8, 6), x + sx * q, y + 4.1, z + sz * q); put('bronze', box(.9, .36, .9), x + sx * (q + .25), y + 1.58, z + sz * (q + .25));
  }
  put('bronze', torus(R0, .1, 8, 56), x, hub, z, 0, PI / 2); put('bronze', torus(R0, .09, 8, 56), x, hub, z, PI / 2); put('bronze', torus(R0 - .02, .09, 8, 56), x, hub, z, 0, .698);
  // 内层(游戏里是转动的: Unity 由 GuanxingView 单独画并驱动; 网页上摆一个静止的姿态)
  put('bronze', torus(2.35, .075, 8, 48), x, hub, z, .5, .4); put('bronze', torus(2.05, .07, 8, 48), x, hub, z, 1.3, 1.0); put('bronze', torus(1.75, .065, 8, 48), x, hub, z, 2.2, .3);
  bar('bronze', [x - 1.2, hub - .9, z + .9], [x + 1.2, hub + .9, z - .9], .13, .13);
}

// ---------------- 残骸: 部件打坏后露出来(part(id, true))。按部件类型出, 不是一堆随机方块 ----------------
// 一层的部件 = Core 留下的瓦砾盒(占地 84%、高 1.2 米, 人翻不过去): 砖墙是两头阶梯状的断茬(露出墙芯) + 中间一堆碎砖; 木构是折断的木料; 柱是残桩和滚落的柱段。
// 楼上的部件 = 落在本层楼板内侧的碎砖、灰皮、断椽、碎瓦(纯外观, 楼上那一段墙打掉后是通的)。
// type: brick 院墙 / wall 一层楼墙(带塌下来的檐) / wallUp 楼上的墙 / window 窗 / pillar 柱 / door 门 / wood 其它木构(木梯、拒马、床弩)
function ruin(s, type) {
  reseed(1000 + s.id); const y0 = min0(s), fy = Math.floor((y0 + .5) / SH) * SH, ground = fy < 1, alongX = s.w >= s.d, L = Math.max(s.w, s.d);
  const bricks = (n, cx, cz, rx, rz, yb, key) => { for (let i = 0; i < n; i++) put(key, box(.46, .12, .22), cx + (rnd() - .5) * rx, yb + .06 + rnd() * rnd() * .5, cz + (rnd() - .5) * rz, rnd() * 3.1, (rnd() - .5) * .9, (rnd() - .5) * .6); };
  const sticks = (n, cx, cz, rx, rz, yb, key, len) => { for (let i = 0; i < n; i++) { const l = len * (.5 + rnd() * .7), a = rnd() * 3.1, px = cx + (rnd() - .5) * rx, pz = cz + (rnd() - .5) * rz, h = rnd() * .5, ca = Math.cos(a) * l / 2, sa = Math.sin(a) * l / 2;
      bar(key, [px - ca, yb + .08 + h * .2, pz - sa], [px + ca, yb + .1 + h, pz + sa], .1 + rnd() * .1, .1 + rnd() * .08); } };
  const flats = (n, cx, cz, rx, rz, yb, key, a, b) => { for (let i = 0; i < n; i++) put(key, box(a * (.6 + rnd() * .8), .04, b * (.6 + rnd() * .8)), cx + (rnd() - .5) * rx, yb + .03 + rnd() * .22, cz + (rnd() - .5) * rz, rnd() * 3.1, (rnd() - .5) * .5, (rnd() - .5) * .5); };
  const stump = (x, y, z) => { put('stone', box(1.3, .3, 1.3), x, y + .15, z); put('wood', cyl(.5, .56, .7, 14), x, y + .65, z); put('woodDark', cyl(.16, .5, .28, 7), x, y + 1.06, z);      // 残桩: 柱础 + 一截柱身 + 劈裂的断口
    put('wood', cyl(.5, .5, 1.2, 12), x + .95, y + .5, z + .5, rnd() * 3.1, 0, PI / 2); put('wood', cyl(.5, .5, .8, 12), x - .7, y + .5, z - 1.0, rnd() * 3.1, 0, PI / 2); };      // 滚落的柱段
  if (type == 'slab') { const yb = Math.floor(y0 / SH) * SH, key = s.name.startsWith('台面') ? 'deck' : 'floor'; flats(12, s.x, s.z, s.w * .55, s.d * .55, yb, key, 2.0, .34); sticks(6, s.x, s.z, s.w * .5, s.d * .5, yb, 'woodDark', 3.2); return; }      // 楼板块: 断板和楞木落在下一层
  if (ground) {
    placed(s.x, 0, s.z, s.yaw || 0, () => {
      const w = s.w * .84, d = s.d * .84, ax = s.w >= s.d;
      if (type == 'brick' || type == 'wall') {
        put('brick', frust(w, .5, d, w * .7, d * .55), 0, .25, 0);
        for (const e of [-1, 1]) for (let k = 0; k < 3; k++) { const al = (ax ? w : d) / 2 - .25 - k * .5, hh = 1.15 - k * .32; put('brick', ax ? box(.5, hh, d * .96) : box(w * .96, hh, .5), ax ? e * al : 0, hh / 2, ax ? 0 : e * al); }
        bricks(Math.min(60, Math.round(w * d * 2.2)), 0, 0, w * .8, d * .8, .45, 'brick');
        if (type == 'wall') { sticks(4, 0, 0, w * .7, d * .7, .6, 'wood', 2.4); flats(14, 0, 0, w * .8, d * .8, .6, 'tile', .24, .3); }
      } else if (type == 'pillar') stump(0, 0, 0);
      else { sticks(Math.min(26, Math.max(8, Math.round(w * d * 1.5))), 0, 0, w * .9, d * .9, 0, 'woodDark', Math.min(2.6, L * .5)); if (type == 'door') flats(8, 0, 0, w * .8, d * 1.2, .1, 'door', 1.3, .45); }
    });
  } else if (type == 'pillar') stump(s.x, fy, s.z);
  else {
    const inS = alongX ? -Math.sign(s.z - tz) : -Math.sign(s.x - tx), inner = Math.abs(alongX ? s.z - tz : s.x - tx) < TH - 3, off = inner ? 0 : 1.7 * inS;
    const cx = s.x + (alongX ? 0 : off), cz = s.z + (alongX ? off : 0), rx = alongX ? L * .9 : 2.4, rz = alongX ? 2.4 : L * .9;
    if (type == 'wallUp') { bricks(Math.min(26, Math.round(L * 2.2)), cx, cz, rx, rz, fy, 'brick'); flats(6, cx, cz, rx, rz, fy, 'plaster', .6, .5); sticks(3, cx, cz, rx, rz, fy, 'wood', 2.2); flats(10, cx, cz, rx, rz, fy, 'tile', .24, .3); }
    else if (type == 'window') { sticks(7, cx, cz, rx, rz, fy, 'wood', 1.6); flats(4, cx, cz, rx, rz, fy, 'wood', .7, .5); }
    else sticks(12, cx, cz, rx, rz, fy, 'woodDark', 2.2);
  }
}

// ================= 搭场景: 逐件读部件清单 =================
for (const s of D.parts) {
  const n = s.name, solid = s.solid;
  part(solid ? -1 : s.id);
  if (n.startsWith('院墙')) { courtWall(s); part(s.id, true); ruin(s, 'brick'); }
  else if (n.startsWith('楼墙')) { towerWall(s); part(s.id, true); ruin(s, min0(s) < SH - 1 ? 'wall' : 'wallUp'); }
  else if (n.startsWith('窗·')) { windowPart(s); part(s.id, true); ruin(s, 'window'); }
  else if (n.startsWith('大柱')) { pillar(s); part(s.id, true); ruin(s, 'pillar'); }
  else if (n.startsWith('木梯')) { stairPart(s); part(s.id, true); ruin(s, 'wood'); }
  else if (n == '拒马') { barricade(s); part(s.id, true); ruin(s, 'wood'); }
  else if (n.startsWith('床弩')) { ballista(s); part(s.id, true); ruin(s, 'wood'); }
  else if (n == '观星门') { doorLeaves(s.x, s.z, P.gateW, P.gateH, P.gateH, 9, 7, null, [1.3, 2.7]); part(s.id, true); ruin(s, 'door'); }
  else if (n == '楼门') { doorLeaves(s.x, s.z + .3, P.doorW, P.doorH, 5.9, 7, 6, 'plaque2', [1.3]); part(s.id, true); ruin(s, 'door'); }
  else if (n == '门楼') gateTower(s);
  else if (n.startsWith('楼面·') || n.startsWith('台面·')) { slabTile(s); part(s.id, true); ruin(s, 'slab'); }
  else if (n.startsWith('楼板') || n == '观星台') slabFrame(s);
  else if (n == '台沿') parapet(s);
  else if (n == '浑天仪') armillary(s);
}
part(-1);

// ---------------- 不属于任何部件的收边与陈设(纯外观, 不可破坏) ----------------
// 地面: 院内方砖、广场条石、御路, 院外街面
put('earth', new THREE.PlaneGeometry(900, 900).rotateX(-PI / 2), 0, -.06, 30);
put('paving', box(P.cx1 - P.cx0, .1, P.cz1 - P.cz0), 0, -.05, (P.cz0 + P.cz1) / 2); put('pave2', box(P.plazaHX * 2 + 8, .1, P.plazaZ1 - P.cz1 + 6), 0, -.045, (P.plazaZ1 + P.cz1) / 2 + 3);
put('plinth', box(7, .1, P.plazaZ1 - (tz + TH)), 0, -.03, (P.plazaZ1 + tz + TH) / 2);      // 御路: 广场 → 观星门 → 楼门
for (const sd of [-1, 1]) { put('stone', box(.32, .1, P.plazaZ1 - (tz + TH)), sd * 3.66, -.025, (P.plazaZ1 + tz + TH) / 2);      // 御路两侧的牙子石
  put('plinth', box(.8, .1, P.cz1 - P.cz0 - 6), sd * (P.cx1 - 2.6), -.035, (P.cz0 + P.cz1) / 2); }      // 院墙根的排水明沟盖石
for (const sx of [-1, 1]) for (const sz of [0, 1]) {      // 院墙四角的角台: 比墙厚一圈的砖墩, 顶上四个垛
  const x = sx * P.cx1, z = sz ? P.cz1 : P.cz0, h = P.cWallH + .9;
  put('brick', frust(5.2, h, 5.2, 4.8, 4.8), x, h / 2, z); put('plinth', box(5.6, 1.1, 5.6), x, .55, z); put('plinth', box(5.1, .3, 5.1), x, h + .05, z);
  for (const [dx, dz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) put('brick', box(1.4, 1.0, 1.4), x + dx * 1.7, h + .7, z + dz * 1.7);
}
// 楼内: 一层地面条石; 各层梁(柱网之间, 托着楞木); 天井栏杆; 梯井口栏杆
put('pave2', box(TH * 2 - WT * 2, .12, TH * 2 - WT * 2), tx, -.03, tz);
for (let lv = 1; lv <= P.storeys; lv++) {
  const y = lv * SH, yb = y - P.slabT - .4;
  for (const c of [-21, -10.5, 10.5, 21]) {      // 柱网上的大梁(柱列都在天井之外; 楼板块打掉以后梁架还在)
    const z0 = tz - TH + 1.7, z1 = tz + TH - 1.7; put('woodDark', box(.5, .6, z1 - z0), tx + c, yb - .3, (z0 + z1) / 2);
    put('woodDark', box(TH * 2 - 3.4, .6, .5), tx, yb - .3, tz + c);
  }
  put('woodDark', box(AH * 2 + .5, .5, .25), tx, y - .45, tz + AH + .12); put('woodDark', box(AH * 2 + .5, .5, .25), tx, y - .45, tz - AH - .12); put('woodDark', box(.25, .5, AH * 2 + .5), tx + AH + .12, y - .45, tz); put('woodDark', box(.25, .5, AH * 2 + .5), tx - AH - .12, y - .45, tz);      // 天井口的封边枋
  const top = lv == P.storeys, a = AH + .3;
  if (top) { for (let k = 0; k < 7; k++) { const u0 = -a + k * 2 * a / 7, u1 = u0 + 2 * a / 7; balustrade(tx + u0, tz + a, tx + u1, tz + a, y); balustrade(tx + u1, tz - a, tx + u0, tz - a, y); balustrade(tx + a, tz + u1, tx + a, tz + u0, y); balustrade(tx - a, tz + u0, tx - a, tz + u1, y); } }
  else for (const [sx, sz, w, d] of [[0, a, a * 2, .1], [0, -a, a * 2, .1], [a, 0, .1, a * 2], [-a, 0, .1, a * 2]]) {      // 木栏杆: 寻杖 + 中枋 + 地栿 + 望柱
    put('wood', box(w + (w > 1 ? .1 : 0), .1, d + (d > 1 ? .1 : 0)), tx + sx, y + 1.05, tz + sz); put('wood', box(w, .08, d), tx + sx, y + .6, tz + sz); put('wood', box(w, .12, d), tx + sx, y + .12, tz + sz);
    for (let u = -a; u <= a + .01; u += 1.66) put('wood', box(.14, 1.2, .14), tx + (w > 1 ? u : sx), y + .6, tz + (w > 1 ? sz : u));
  }
  // 梯井口: 东沿、南沿栏杆(北头是梯口, 西边是墙)
  const wx = P.wellX1 + .08, wz = P.wellZ1 + .08, wl = P.wellZ1 - P.wellZ0;
  for (const yy of [1.05, .6, .12]) { put('wood', box(.09, .09, wl), wx, y + yy, (P.wellZ0 + P.wellZ1) / 2); put('wood', box(P.stairW, .09, .09), (P.wellX0 + P.wellX1) / 2, y + yy, wz); }
  for (let u = 0; u <= wl + .01; u += wl / 4) put('wood', box(.13, 1.2, .13), wx, y + .6, P.wellZ0 + u);
  put('wood', box(.13, 1.2, .13), P.wellX0 + .1, y + .6, wz);
}
// 观星台陈设: 圭表(北 - 南向的石圭 + 铜表)、日晷
{ const y = P.summitY, gx = -17, gz = -4; put('stone', box(1.1, .5, 6.4), gx, y + .25, gz); put('stone', box(.7, .12, 6.0), gx, y + .56, gz); put('bronze', box(.26, 2.8, .12), gx, y + 1.9, gz + 2.9); put('bronze', box(.5, .1, .2), gx, y + 3.3, gz + 2.9);
  const sx = 17, sz = -4; put('stone', box(1.6, .3, 1.6), sx, y + .15, sz); put('stone', cyl(.34, .44, 1.0, 12), sx, y + .8, sz); put('stone', cyl(.95, .95, .12, 32), sx, y + 1.75, sz, 0, .87); put('bronze', cyl(.03, .03, 1.3, 6), sx, y + 1.75, sz, 0, .87); }
// 石灯: 广场御路两侧、院内御路两侧(黄昏已点上)
for (const z of [72, 86, 100, 114, 128]) for (const s of [-1, 1]) lantern(s * 6.4, z);
for (const z of [20, 34, 48]) for (const s of [-1, 1]) lantern(s * 6.4, z);
// 观星门两侧的门墩石与上马石
for (const s of [-1, 1]) { put('stone', box(1.6, 1.3, 1.9), s * 6.6, .65, P.cz1 + 2.4); put('stone', lathe([[0, 0], [.62, .05], [.7, .5], [.5, .9], [.26, 1.2], [0, 1.3]], 14), s * 6.6, 1.3, P.cz1 + 2.4); }

// ---------------- 远景(两边共用): 四周的坊市(按街坊成排的硬山小屋, 零星亮着灯的窗)与远山 ----------------
reseed(99);
for (let gx = -9; gx <= 9; gx++) for (let gz = -8; gz <= 9; gz++) {
  const cx = gx * 34 + (rnd() - .5) * 6, cz = 30 + gz * 30 + (rnd() - .5) * 6;
  if ((Math.abs(cx) < P.cx1 + 22 && cz > P.cz0 - 22 && cz < P.plazaZ1 + 24) || Math.hypot(cx, cz - 30) > 330) continue;      // 让开外院与广场; 太远的不排
  const n = 2 + Math.floor(rnd() * 2);
  for (let k = 0; k < n; k++) {
    const w = 9 + rnd() * 9, d = 6 + rnd() * 5, h = 3.4 + rnd() * 2.6, x = cx + (k - (n - 1) / 2) * 11 + (rnd() - .5) * 2, z = cz + (rnd() - .5) * 8, rh = 1.8 + rnd() * 1.4, ry = rnd() < .5 ? 0 : PI / 2;
    put('city', box(w, h, d), x, h / 2, z, ry); put('cityRoof', frust(w + 1.2, rh, d + 1.6, w + 1.2, .3), x, h + rh / 2, z, ry);
    if (rnd() < .25) put('glow', box(.6, .5, .1), x + (ry ? d / 2 + .06 : 0), 1.8, z + (ry ? 0 : d / 2 + .06), ry);
  }
}
for (let i = 0; i < 22; i++) { const a = i / 22 * 6.283 + rnd() * .3, r = 560 + rnd() * 300; peak('hill', Math.cos(a) * r, -6, Math.sin(a) * r + 30, 190 + rnd() * 170, 45 + rnd() * 85, i * 3.7); }      // 一圈连绵的矮山

// ---------------- 接触暗影与灯(Unity: GuanxingScene 里同一组数) ----------------
setAO([
  ...[0, 1, 2, 3].map(st => [0, tx, tz, TH, TH, 0, st * SH + 8.9, .5, 3.2, 4.2]),      // 四层腰檐的檐下
  [0, 0, P.cz1, 7.2, 2.2, 0, P.cWallH + 5.3, .45, 1.6, 2.6],      // 城门楼檐下
  [1, tx, tz, TH, TH, 0, 0, .38, 2.4, 2.2],      // 楼脚
  [1, 0, (P.cz0 + P.cz1) / 2, (P.cx1 - P.cx0) / 2, (P.cz1 - P.cz0) / 2, 0, 0, .34, 3.4, 2.4],      // 院墙脚(矩形取院墙中线, 内外两侧都压)
  [2, tx, tz, TH - WT, TH - WT, 0, P.summitY - .9, .3, SH, 2.4, .3],      // 楼内
]);
{ const pil = [[-10.5, -10.5], [10.5, -10.5], [-10.5, 10.5], [10.5, 10.5], [-10.5, 0], [10.5, 0], [0, -10.5], [0, 10.5], [-21, -21], [21, -21], [-21, 21], [21, 21]], out = [];
  for (const z of [72, 86, 100, 114, 128, 20, 34, 48]) for (const sd of [-1, 1]) out.push([sd * 6.4, 1.7, z, 6.5]);
  setLamps(pil.map(([px, pz]) => [tx + px + (px < 0 ? .88 : -.88), tz + pz, 3.36, 12]), [tx, tz, TH - WT, TH - WT], 0, SH, P.storeys, 3.6, out); }

finish(M);
// 仅网页: 等身人当尺度参照(Unity 里是 MortalCrowd)
const men = new THREE.Group(); scene.add(men);
{ const mg = new THREE.CapsuleGeometry(.24, 1.27, 4, 8), mm = new THREE.MeshStandardMaterial({ color: 0x24201f, roughness: .8 }), am = new THREE.MeshStandardMaterial({ color: 0xb8902e, roughness: .6 });
  for (const q of D.posts) { const y = q.floor == 0 ? (Math.abs(q.z - P.cz1) < 2 ? P.cWallH : 0) : q.floor >= 5 ? P.summitY : (q.floor - 1) * SH; const m = new THREE.Mesh(mg, mm); m.position.set(q.x, y + .875, q.z); m.castShadow = true; men.add(m); }
  for (let i = 0; i < 34; i++) { const m = new THREE.Mesh(mg, am); m.position.set((i % 12 - 5.5) * 2.4, .875, 128 + Math.floor(i / 12) * 3.5); m.castShadow = true; men.add(m); }
  const hero = new THREE.Mesh(mg, new THREE.MeshStandardMaterial({ color: 0xd8d4c8, roughness: .8 })); hero.position.set(0, .875, 124); hero.castShadow = true; men.add(hero); }

makeLights({ color: new THREE.Color(1.0, 0.6, 0.34), intensity: 5.4, extent: 150, far: 700, dist: 330, target: [0, 12, 10], env: 0.7 });
makePost({ bloom: 0.42, bloomTh: 0.9 });

const VIEWS = {
  a: [0, 3.2, 150, 0, 15, -20, 48],            // 开场: 门前广场望观星门与楼
  a2: [-16, 2.0, 100, 3, 17, -20, 52],         // 广场中段
  b: [-30, 2.0, 50, 2, 15, -12, 52],           // 外院里仰看楼身
  c: [-150, 85, 165, 0, 12, 0, 40],            // 鸟瞰
  d: [-52, 13, 30, -20, 15, -4, 38],           // 西南翼角 / 腰檐近景
  e: [14, 38.2, 2, -2, 39.6, -37, 52],         // 观星台与浑天仪
  f: [-14, 2.2, -4, -27, 5.0, 6, 62],          // 一层堂内看西南角木梯
  k: [-40, 10, 46, -18, 9, 8, 50],             // 打坏部件的演示机位(同 Unity u_brk)
  g: [-64, 5, 96, -30, 9, 60, 40],             // 院墙与城门楼近景
  h: [0, 60, 40, 0, 30, -20, 50],              // 俯看观星台
};
const byName = (pre) => D.parts.filter(s => !s.solid && s.name.startsWith(pre)).map(s => s.id);
startLab(VIEWS, 'a', { M, D, men, dead, byName,
  /** 打坏名字以 pre 开头的部件(同 Unity 的 gxbreak); restore() 全部复原。 */
  break(pre) { const ids = byName(pre); setDead(M, ids, true); return ids.length; },
  restore() { setDead(M, [...dead], false); },
});
