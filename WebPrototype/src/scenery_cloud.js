/* 云海场景的远/中景: 夜空 + 月 + 星 + 云海(单次绘制) + 数十座青玉峭壁(带亭台/松/栈道/吊桥) + 流光雨.  全部为无碰撞背景, 合并为极少的绘制调用。 */
import * as L from './scenery_lib.js';
const T = THREE, TAU = Math.PI * 2;
const { mkRng, clamp, lerp, smooth } = L;

export const MOON = [-300, 170, -560];

export function nightSky(scene, skyDome) {
  const zen = new T.Color(0x07122c), up = new T.Color(0x16335a), mid = new T.Color(0x2b5a78), hor = new T.Color(0x4f8696), below = new T.Color(0x3a6678);
  skyDome(scene, 640, (y, c) => { if (y < 0) c.copy(below).lerp(hor, smooth(-.4, 0, y)); else c.copy(hor).lerp(mid, smooth(0, .12, y)).lerp(up, smooth(.1, .42, y)).lerp(zen, smooth(.38, 1, y)); });
  L.stars(scene, 420, 620); L.moon(scene, MOON, 120);
}

/* 云层: 下层云海(脚下) + 山间雾带 + 天幕云. 返回 puffLayer */
export function cloudSea(scene) {
  const rng = mkRng(77), items = [], lerpC = (a, b, t) => [lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t)];
  const dk = [.30, .46, .56], lt = [.74, .86, .94], hz = [.42, .62, .72];
  for (let i = 0; i < 230; i++) { const r = Math.sqrt(rng()) * 430, w = rng.rr(110, 260); items.push({ a: rng() * TAU, r, y: rng.rr(-21, -8), sx: w, sy: w * rng.rr(.2, .36), c: lerpC(dk, lt, rng()), op: rng.rr(.7, 1), sp: rng.rr(.003, .012) * (rng() < .5 ? 1 : -1) * .12 }); }
  for (let i = 0; i < 150; i++) { const r = rng.rr(100, 440), w = rng.rr(120, 300); items.push({ a: rng() * TAU, r, y: rng.rr(-4, 150), sx: w, sy: w * rng.rr(.16, .3), c: lerpC(hz, lt, rng() * .7), op: rng.rr(.16, .34), sp: rng.rr(.002, .007) * .12 }); }          // 山间雾带
  for (let i = 0; i < 34; i++) { const r = rng.rr(40, 140), w = rng.rr(60, 120); items.push({ a: rng() * TAU, r, y: rng.rr(-6, 26), sx: w, sy: w * rng.rr(.22, .38), c: lerpC(hz, lt, rng() * .7), op: rng.rr(.1, .2), sp: rng.rr(.003, .008) * .12 }); }   // 近处薄雾(不挡战斗)
  for (let i = 0; i < 36; i++) { const w = rng.rr(240, 420); items.push({ a: rng() * TAU, r: rng.rr(440, 540), y: rng.rr(70, 230), sx: w, sy: w * rng.rr(.12, .2), c: lerpC([.22, .34, .48], [.55, .68, .82], rng()), op: rng.rr(.4, .7), sp: rng.rr(.002, .004) * .12 }); }   // 天幕层云
  const lay = L.puffLayer(items, -3); scene.add(lay.mesh); return lay;
}

/* 背景峭壁群. peaks: 玩法石峰(避让). 返回 {lanterns:Points} */
export function spireField(scene, peaks) {
  const rng = mkRng(4242), rock = L.rockMat('jade'), rockFar = L.rockMat('jade');
  const near = [], mid = [], far = [], wood = [], roof = [], lant = [], tops = [];
  const tint = (t, ny) => { const c = new T.Color().setRGB(lerp(.52, .86, t), lerp(.72, 1, t), lerp(.74, .94, t)); if (ny > .6 && t > .1) c.lerp(new T.Color(.42, .62, .3), (ny - .6) * 1.2); return c; };
  const bands = [[16, 128, 200, 0], [18, 200, 280, 1], [20, 280, 370, 2], [22, 370, 480, 2]];
  const pav = [L.pavilionParts({ w: 1.7, tiers: 2, seed: 1 }), L.pavilionParts({ w: 2.3, tiers: 3, seed: 2 }), L.pavilionParts({ w: 1.3, tiers: 2, seed: 3 })], pavLo = [L.pavilionParts({ w: 1.7, tiers: 2, seed: 1, lo: 1 }), L.pavilionParts({ w: 2.3, tiers: 3, seed: 2, lo: 1 }), L.pavilionParts({ w: 1.3, tiers: 2, seed: 3, lo: 1 })];
  const pines = [L.pine(1, { h: 5, detail: 0 }), L.pine(2, { h: 6, detail: 0, tiers: 6 }), L.pine(3, { h: 4.5, detail: 0, lean: .8 })], pinesFar = [L.pine(4, { h: 5, detail: 0 }), L.pine(5, { h: 6, detail: 0 })];
  const placed = [], cls = [];
  let id = 0;
  bands.forEach(([n, r0, r1, lod]) => {
    for (let i = 0; i < n; i++) {
      const a = (i + rng.rr(-.3, .3)) / n * TAU + lod * .21, r = rng.rr(r0, r1), x = Math.cos(a) * r, z = Math.sin(a) * r;
      if (peaks.some(p => Math.hypot(p.x - x, p.z - z) < p.rb + 18)) continue;
      const bigNear = r < 280, top = rng.rr(bigNear ? 55 : 70, bigNear ? 210 : 280), h = top + 42, rb = h * rng.rr(.1, .165), hasTop = rng() < (bigNear ? .5 : .4), rt = hasTop ? rng.rr(3.6, 5.2) : rng.rr(.8, 2);
      const seg = lod === 0 ? 16 : lod === 1 ? 12 : 9, rings = lod === 0 ? 18 : lod === 1 ? 14 : 10, sid = ++id;
      const g = L.crag({ h, rb, rt, seg, rings, seed: sid, amp: .38, steps: .22, uvScale: bigNear ? 14 : 20, cap: hasTop ? 'flat' : 'peak', tint, lean: rng.rr(-.15, .15) * h, prof: rng.rr(1.3, 2.1), ledges: Math.round(rings * .45) });
      const by = -42; (lod === 0 ? near : lod === 1 ? mid : far).push(L.place(g, x, by, z, rng() * 6));
      const cc = g.userData.center(1), ca = Math.cos(0), info = { x, z, y: by + h, rt, rb, h, a, lod, hasTop, g, r };
      placed.push(info);
      // 侧生小峰(无碰撞)
      if (lod < 2 && rng() < .75) for (let k = 0; k < 2; k++) {
        const aa = rng() * TAU, d = rb * rng.rr(.7, 1.3), hh = h * rng.rr(.3, .55), g2 = L.crag({ h: hh, rb: rb * rng.rr(.4, .6), rt: .6, seg: 9, rings: 10, seed: sid * 7 + k, amp: .32, steps: .12, tint, cap: 'peak', prof: 1.5, uvScale: 11 });
        (lod === 0 ? near : mid).push(L.place(g2, x + Math.cos(aa) * d, by - 2, z + Math.sin(aa) * d, rng() * 6));
      }
      // 山腰松 + 顶部松
      const np = lod < 2 ? 2 : 1;
      for (let k = 0; k < np; k++) {
        const t = rng.rr(.55, .93), aa = rng() * TAU, rr = g.userData.radiusAt(t) * .9, px = x + Math.cos(aa) * rr + g.userData.center(t)[0], pz = z + Math.sin(aa) * rr, py = by + t * h - .4;
        const pg = (lod < 2 ? pines : pinesFar)[Math.floor(rng() * (lod < 2 ? pines.length : pinesFar.length))], s = rng.rr(1.0, 1.8) * (r > 280 ? 1.5 : 1);
        wood.push({ pine: true, g: L.place(pg, px, py, pz, -aa + rng.rr(-.4, .4), s) });
      }
      if (hasTop) cls.push(info);
    }
  });
  // 亭台群(顶面): 平台 + 1~3 座亭 + 栈道 + 灯笼
  const stone = 0x8a9a9a, lampPts = [];
  cls.forEach((c, k) => {
    const cc = c.g.userData.center(1), cx = c.x + cc[0], cz = c.z, y = c.y, sc = c.r > 280 ? 2.1 : 1.6, np = 1 + (k % 3 === 0 ? 1 : 0) + (k % 4 === 0 ? 1 : 0);
    wood.push({ g: L.place(L.paint(new T.CylinderGeometry(c.rt * 1.04, c.rt * 1.15, 1.2, 14), stone), cx, y - .5, cz) , stone: true });
    for (let p = 0; p < np; p++) {
      const pt = (c.r < 170 ? pav : pavLo)[(k + p) % 3], ang = p * 2.1 + k, off = np === 1 ? 0 : c.rt * .45, px = cx + Math.cos(ang) * off, pz = cz + Math.sin(ang) * off, ry = rng() * TAU * .25 + Math.round(rng() * 3) * Math.PI / 2;
      wood.push({ g: L.place(pt.wood, px, y + .1, pz, ry, sc) }); roof.push(L.place(pt.roof, px, y + .1, pz, ry, sc));
      pt.lanterns.forEach(l => { const v = new T.Vector3(l[0] * sc, l[1] * sc + .1, l[2] * sc).applyAxisAngle(new T.Vector3(0, 1, 0), ry); lampPts.push(px + v.x, y + v.y, pz + v.z); });
    }
    tops.push(c);
    // 之字形栈道(正面一侧, 沿峭壁盘旋)
    if (k % 2 === 0) wood.push({ g: L.switchbacks(c.g, c.x, -42, c.z, .5, .96, 5, rng() * TAU, 1.0 * (c.r > 280 ? 1.6 : 1)), stone: true });
  });
  // 吊桥: 近处相邻亭顶之间
  let nb = 0;
  for (let i = 0; i < tops.length && nb < 9; i++) for (let j = i + 1; j < tops.length && nb < 9; j++) {
    const A = tops[i], B = tops[j], d = Math.hypot(A.x - B.x, A.z - B.z);
    if (d > 38 && d < 130 && Math.abs(A.y - B.y) < 60 && (i + j) % 2 === 0) { wood.push({ g: L.bridge([A.x + (B.x - A.x) / d * A.rt * 1.1, A.y + .55, A.z + (B.z - A.z) / d * A.rt * 1.1], [B.x - (B.x - A.x) / d * B.rt * 1.1, B.y + .55, B.z - (B.z - A.z) / d * B.rt * 1.1], 1.5 * 1.4, .07) }); nb++; break; }
  }
  const mk = (list, mat) => { if (!list.length) return null; const m = L.mesh(L.merge(list), mat, { recv: false }); scene.add(m); return m; };
  mk(near, rock); mk(mid, rock); mk(far, rockFar);
  const w1 = wood.filter(w => !w.stone && !w.pine).map(w => w.g), w2 = wood.filter(w => w.stone || w.pine);
  const woodMat = L.woodMat();
  mk(w1.concat(w2.map(w => w.g)), woodMat); mk(roof, L.roofMat('slate'));
  const lp = new Float32Array(lampPts), lg = new T.BufferGeometry(); lg.setAttribute('position', new T.BufferAttribute(lp, 3));
  const lights = new T.Points(lg, new T.PointsMaterial({ map: L.glowTex('rgba(255,190,110,1)', 'rgba(255,150,60,0)'), size: 4.2, sizeAttenuation: true, transparent: true, opacity: .9, blending: T.AdditiveBlending, depthWrite: false, fog: false }));
  lights.frustumCulled = false; lights.userData.noOutline = true; scene.add(lights);
  return { spires: placed.length, pavilions: cls.length, lights };
}
