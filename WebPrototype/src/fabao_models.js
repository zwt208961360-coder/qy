/* 法宝程序化模型: 飞剑 / 随身剑 / 玉盾 / 邪修飞剑 / 云雾团
 * 经典脚本(IIFE), 使用全局 THREE, 导出 window.QY.fabao
 * 约定: 剑尖朝 +Z, 中心在原点; 几何体首次调用时创建并缓存, 之后只复用 */
(function () {
  window.QY = window.QY || {};
  const C = {};                       // 几何/共享材质缓存
  let T = null;

  /* ---------- 工具 ---------- */
  function xf(g, o) {                 // 克隆并变换: s 缩放 → r 旋转(欧拉) → p 平移
    g = g.clone();
    if (o.s) g.scale(o.s[0], o.s[1], o.s[2]);
    if (o.r) g.applyMatrix4(new T.Matrix4().makeRotationFromEuler(new T.Euler(o.r[0], o.r[1], o.r[2])));
    if (o.p) g.translate(o.p[0], o.p[1], o.p[2]);
    return g;
  }
  function merge(list) {              // 合并为一个非索引几何(只保留 position/normal)
    const P = [], N = [];
    for (const g0 of list) { const g = g0.index ? g0.toNonIndexed() : g0; P.push(g.attributes.position.array); N.push(g.attributes.normal.array); }
    const cat = (a) => { let n = 0; a.forEach(x => n += x.length); const o = new Float32Array(n); let i = 0; a.forEach(x => { o.set(x, i); i += x.length; }); return o; };
    const g = new T.BufferGeometry();
    g.setAttribute('position', new T.BufferAttribute(cat(P), 3));
    g.setAttribute('normal', new T.BufferAttribute(cat(N), 3));
    g.computeBoundingSphere(); return g;
  }
  function mergeC(list) {             // [[geo,color]...] 合并, 带顶点色
    const P = [], N = [], Cc = [], c = new T.Color();
    for (const [g0, col] of list) { const g = g0.index ? g0.toNonIndexed() : g0; c.set(col); P.push(g.attributes.position.array); N.push(g.attributes.normal.array); const n = g.attributes.position.count, a = new Float32Array(n * 3); for (let i = 0; i < n; i++) { a[i * 3] = c.r; a[i * 3 + 1] = c.g; a[i * 3 + 2] = c.b; } Cc.push(a); }
    const cat = (a) => { let n = 0; a.forEach(x => n += x.length); const o = new Float32Array(n); let i = 0; a.forEach(x => { o.set(x, i); i += x.length; }); return o; };
    const g = new T.BufferGeometry();
    g.setAttribute('position', new T.BufferAttribute(cat(P), 3)); g.setAttribute('normal', new T.BufferAttribute(cat(N), 3)); g.setAttribute('color', new T.BufferAttribute(cat(Cc), 3));
    g.computeBoundingSphere(); return g;
  }
  // 沿 Z 的放样体: st=[{z,hw,th,y}] 按 z 升序, poly=单位截面(逆时针), 平面着色
  function ringGeo(st, poly, rearCap) {
    const n = poly.length, pos = [];
    const R = st.map(s => poly.map(p => [p[0] * s.hw, p[1] * s.th + (s.y || 0), s.z]));
    const tri = (a, b, c) => pos.push(a[0], a[1], a[2], b[0], b[1], b[2], c[0], c[1], c[2]);
    for (let i = 0; i < R.length - 1; i++) for (let k = 0; k < n; k++) {
      const a = R[i][k], b = R[i][(k + 1) % n], c = R[i + 1][(k + 1) % n], d = R[i + 1][k];
      tri(a, b, c); tri(a, c, d);
    }
    if (rearCap !== false) { const r = R[0], cx = [0, st[0].y || 0, st[0].z]; for (let k = 0; k < n; k++) tri(cx, r[(k + 1) % n], r[k]); }
    const g = new T.BufferGeometry();
    g.setAttribute('position', new T.BufferAttribute(new Float32Array(pos), 3));
    g.computeVertexNormals(); g.computeBoundingSphere(); return g;
  }
  const DIAMOND = [[1, 0], [0, 1], [-1, 0], [0, -1]];
  const GROOVE = [[1, 0], [.5, .65], [.28, .65], [.2, .35], [-.2, .35], [-.28, .65], [-.5, .65], [-1, 0], [-.5, -.65], [-.28, -.65], [-.2, -.35], [.2, -.35], [.28, -.65], [.5, -.65]];
  const mix = (a, b, k) => new T.Color(a).lerp(new T.Color(b), k);
  const stdMat = (o) => new T.MeshStandardMaterial(o);

  function init() {
    if (C.ready) return; T = THREE; C.ready = true;
    const tmin = (hw, cap, k) => Math.min(cap, hw * k);

    /* ===== 飞剑: 柳叶流线剑身(血槽+棱线), 发光剑芯, 无剑格, 总长 1.5 ===== */
    {
      const prof = [[-.46, .03], [-.38, .05], [-.2, .085], [0, .105], [.25, .108], [.45, .097], [.58, .074], [.68, .046], [.74, .02], [.785, 0]];
      const st = prof.map(([z, hw]) => ({ z, hw, th: tmin(hw, .04, .4) }));
      C.flyBlade = ringGeo(st, GROOVE);
      const thAt = (z) => { for (let i = 0; i < st.length - 1; i++) if (z <= st[i + 1].z) { const k = (z - st[i].z) / (st[i + 1].z - st[i].z || 1); return st[i].th + (st[i + 1].th - st[i].th) * k; } return 0; };
      const hwAt = (z) => { for (let i = 0; i < st.length - 1; i++) if (z <= st[i + 1].z) { const k = (z - st[i].z) / (st[i + 1].z - st[i].z || 1); return st[i].hw + (st[i + 1].hw - st[i].hw) * k; } return 0; };
      // 血槽内的发光剑芯(上下两面): 沿剑身一条窄亮带, 近尖端收细
      const zs = [-.3, -.15, 0, .2, .4, .55, .66, .72];
      const core = (sg) => ringGeo(zs.map((z) => ({ z, hw: Math.max(.003, hwAt(z) * .17), th: .004, y: sg * (thAt(z) * .35 + .0015) })), DIAMOND);
      C.flyRune = merge([core(1), core(-1)]);
      // 剑身两侧细金线(靠刃处)
      C.flyHiltMat = stdMat({ vertexColors: true, color: 0xffffff, roughness: .5, metalness: .4 });
      // 配件(顶点色): 深色漆柄 + 金环 + 玉首 + 剑根金箍(云头)
      C.flyFit = mergeC([
        [new T.CylinderGeometry(.021, .026, .3, 8).rotateX(Math.PI / 2).translate(0, 0, -.6), 0x1d2a33],
        [new T.TorusGeometry(.03, .008, 6, 12).translate(0, 0, -.455), 0xd8b060],
        [new T.TorusGeometry(.027, .006, 6, 12).translate(0, 0, -.62), 0xd8b060],
        [new T.TorusGeometry(.025, .006, 6, 12).translate(0, 0, -.7), 0xd8b060],
        [new T.SphereGeometry(.036, 10, 8).scale(1, 1, .9).translate(0, 0, -.76), 0x7fe0c0],
        [new T.SphereGeometry(.05, 8, 6).scale(1.5, .55, 1).translate(0, 0, -.42), 0xd8b060],
        [new T.ConeGeometry(.02, .07, 5).rotateX(-Math.PI / 2).translate(0, 0, -.82), 0xd8b060],
      ]);
      C.goldMat = stdMat({ color: 0xd8b060, roughness: .35, metalness: .7, emissive: 0x3a2a08, emissiveIntensity: .25 });
      C.runeMat = new T.MeshBasicMaterial({ color: 0xeafffb });
    }

    /* ===== 邪修飞剑: 倒刺 + 骷髅 + 暗红脉络, 无剑格 ===== */
    {
      const prof = [[-.45, .055], [-.3, .09], [-.14, .09], [-.14, .17], [.12, .1], [.12, .15], [.42, .07], [.62, .04], [.75, 0]];
      const st = prof.map(([z, hw]) => ({ z, hw, th: tmin(hw, .032, .36) }));
      C.evBlade = ringGeo(st, DIAMOND);
      const L = [];
      // 中央主脉(上下两面)
      const ridge = (sgn) => ringGeo([-.36, -.2, 0, .2, .4, .58].map((z, i) => ({ z, hw: i == 5 ? .004 : .012, th: .005, y: sgn * (.0335 * (1 - Math.max(0, z - .1) / .7) + .001) })), DIAMOND);
      L.push(ridge(1), ridge(-1));
      // 分叉斜脉
      for (const sgn of [1, -1]) for (const sx of [-1, 1]) for (const [z, ln] of [[-.1, .09], [.14, .08], [.32, .07]]) {
        const hwz = .09, x = sx * .03, th = .03 * (1 - .4 * Math.abs(x) / hwz);
        L.push(xf(new T.BoxGeometry(.01, .004, ln), { r: [0, sx * .55, 0], p: [x + sx * ln * .12, sgn * (th * .75), z + ln * .3] }));
      }
      // 骷髅眼
      L.push(new T.SphereGeometry(.011, 6, 5).translate(-.02, .012, -.79), new T.SphereGeometry(.011, 6, 5).translate(.02, .012, -.79));
      C.evVein = merge(L);
      C.evHilt = merge([
        new T.CylinderGeometry(.02, .028, .26, 6).rotateX(Math.PI / 2).translate(0, 0, -.58),
        new T.ConeGeometry(.035, .07, 4).rotateX(-Math.PI / 2).translate(0, 0, -.44),      // 柄首尖刺箍
      ]);
      C.evSkull = merge([
        new T.SphereGeometry(.045, 10, 8).scale(1, 1.05, .95).translate(0, .005, -.76),
        new T.BoxGeometry(.04, .025, .03).translate(0, -.04, -.75),                      // 颌
        new T.ConeGeometry(.008, .04, 4).translate(0, -.015, -.715).rotateX(0),            // 鼻骨
      ]);
      C.evVeinMat = new T.MeshBasicMaterial({ color: 0xff3a2a });
      C.evHiltMat = stdMat({ color: 0x1a0f12, roughness: .7, metalness: .3 });
      C.boneMat = stdMat({ color: 0x8f8573, roughness: .85, metalness: 0, emissive: 0x300808, emissiveIntensity: .25 });
    }

    /* ===== 随身剑: 剑格/缠绳柄/剑首/剑穗/血槽, 总长约 1.9 ===== */
    {
      const prof = [[-.30, .088], [.0, .1], [.5, .094], [.74, .075], [.88, .042], [.95, 0]];
      const st = prof.map(([z, hw]) => ({ z, hw, th: tmin(hw, .034, .5) }));
      C.gBlade = ringGeo(st, GROOVE);
      const thAt = (z) => { for (let i = 0; i < st.length - 1; i++) if (z <= st[i + 1].z) { const k = (z - st[i].z) / (st[i + 1].z - st[i].z || 1); return st[i].th + (st[i + 1].th - st[i].th) * k; } return 0; };
      const zs = [-.2, .0, .3, .6, .8], gl = zs.map((z, i) => ({ z, hw: i == 4 ? .006 : .016, th: .004, y: thAt(z) * .35 + .002 }));
      const gl2 = gl.map(s => ({ ...s, y: -s.y }));
      C.gRune = merge([ringGeo(gl, DIAMOND), ringGeo(gl2, DIAMOND)]);
      // 护手: 如意云头
      const half = (a) => new T.SplineCurve(a.map(p => new T.Vector2(p[0], p[1]))).getPoints(12);
      const top = half([[0, .05], [.1, .05], [.18, .075], [.24, .115], [.275, .15]]);
      const bot = half([[.275, .15], [.262, .085], [.2, .01], [.1, -.04], [0, -.05]]);
      const Rr = top.concat(bot), Ll = Rr.map(p => new T.Vector2(-p.x, p.y)).reverse();
      const shape = new T.Shape(Rr.concat(Ll));
      const guard = new T.ExtrudeGeometry(shape, { depth: .05, bevelEnabled: true, bevelSize: .008, bevelThickness: .01, bevelSegments: 1, curveSegments: 6 })
        .translate(0, 0, -.025).rotateX(Math.PI / 2).translate(0, 0, -.33);
      // 握柄: 缠绳(车削出螺纹起伏)
      const pts = []; const gl0 = .42, rn = 40;
      for (let i = 0; i <= rn; i++) { const t = i / rn; pts.push(new T.Vector2(.033 + .004 * Math.sin(t * Math.PI * 2 * 14) + .003 * Math.sin(t * Math.PI), -gl0 / 2 + t * gl0)); }
      C.gGrip = new T.LatheGeometry(pts, 8).rotateX(Math.PI / 2).translate(0, 0, -.57);
      C.gGold = merge([
        guard,
        new T.CylinderGeometry(.052, .06, .04, 8).rotateX(Math.PI / 2).translate(0, 0, -.31).scale(1, .55, 1),       // 剑箍
        new T.CylinderGeometry(.042, .042, .03, 8).rotateX(Math.PI / 2).translate(0, 0, -.375),                        // 柄首端箍
        new T.CylinderGeometry(.04, .04, .028, 8).rotateX(Math.PI / 2).translate(0, 0, -.77),
        new T.SphereGeometry(.07, 12, 9).scale(1, 1, .75).translate(0, 0, -.83),                                        // 剑首配重
        new T.TorusGeometry(.022, .007, 6, 12).translate(0, 0, -.9),                                                    // 穗孔环
      ]);
      C.gJade = merge([
        new T.SphereGeometry(.03, 8, 6).scale(1, .45, 1).translate(0, .042, -.33),
        new T.SphereGeometry(.03, 8, 6).scale(1, .45, 1).translate(0, -.042, -.33),
        new T.SphereGeometry(.026, 8, 6).translate(0, 0, -.875),
        new T.SphereGeometry(.018, 6, 5).translate(-.255, 0, -.33 + .09),
        new T.SphereGeometry(.018, 6, 5).translate(.255, 0, -.33 + .09),
      ]);
      // 剑穗: 绳结 + 玉珠 + 流苏
      C.tsA = merge([new T.CylinderGeometry(.006, .006, .1, 5).translate(0, -.05, 0), new T.SphereGeometry(.018, 8, 6).translate(0, -.1, 0)]);
      const fr = [];
      for (let i = 0; i < 9; i++) { const a = i / 9 * Math.PI * 2; fr.push(xf(new T.CylinderGeometry(.002, .008, .2, 4).translate(0, -.1, 0), { r: [Math.cos(a) * .1, 0, Math.sin(a) * .1], p: [Math.cos(a) * .012, -.045, Math.sin(a) * .012] })); }
      fr.push(new T.CylinderGeometry(.01, .014, .04, 6).translate(0, -.03, 0));
      C.tsRed = merge(fr);
      C.tsJade = new T.SphereGeometry(.024, 8, 6).scale(1, 1.2, 1).translate(0, -.0, 0);
      C.gSteel = null;
      C.gGripMat = stdMat({ color: 0x24303a, roughness: .85, metalness: 0 });
      C.gRed = stdMat({ color: 0xc03a32, roughness: .8, metalness: 0 });
      C.gJadeMat = stdMat({ color: 0x7fe0c0, roughness: .25, metalness: .1, emissive: 0x1a6a58, emissiveIntensity: .35 });
    }

    /* ===== 玉盾 ===== */
    {
      C.shDisc = new T.CylinderGeometry(1, 1, .1, 64).rotateX(Math.PI / 2);
      const g = [new T.TorusGeometry(1, .05, 10, 72)];
      for (const z of [-.052, .052]) { g.push(new T.TorusGeometry(.93, .012, 6, 72).translate(0, 0, z), new T.TorusGeometry(.67, .01, 6, 72).translate(0, 0, z), new T.SphereGeometry(.085, 12, 8).scale(1, 1, .5).translate(0, 0, z)); }
      for (let i = 0; i < 8; i++) { const a = i * Math.PI / 4 + Math.PI / 8; g.push(new T.SphereGeometry(.06, 8, 6).translate(Math.cos(a) * 1.0, Math.sin(a) * 1.0, 0)); }
      g.push(new T.TorusGeometry(.03, .008, 6, 10).translate(0, -1.07, 0));
      C.shGold = merge(g);
      C.shJade = merge([new T.SphereGeometry(.05, 8, 6).scale(1, 1.3, 1).translate(0, -1.17, 0)]);
      const f = [new T.CylinderGeometry(.012, .018, .06, 6).translate(0, -1.23, 0)];
      for (let i = 0; i < 7; i++) { const a = i / 7 * Math.PI * 2; f.push(xf(new T.CylinderGeometry(.003, .01, .3, 4).translate(0, -.15, 0), { r: [Math.cos(a) * .09, 0, Math.sin(a) * .09], p: [Math.cos(a) * .015, -1.26, Math.sin(a) * .015] })); }
      C.shRed = merge(f);
      C.shTexs = null;
    }

    /* ===== 云雾 ===== */
    C.puff = new T.SphereGeometry(1, 12, 9);
  }

  /* ---------- 玉盘贴图: 云雷纹 + 八卦 + 太极 ---------- */
  function jadeTextures() {
    if (C.shTexs) return C.shTexs;
    const S = 1024, H = S / 2;
    const mk = () => { const c = document.createElement('canvas'); c.width = c.height = S; return c; };
    const cb = mk(), ce = mk(), xb = cb.getContext('2d'), xe = ce.getContext('2d');
    // 底色: 青玉渐变 + 云絮
    const gr = xb.createRadialGradient(H, H, 20, H, H, H);
    gr.addColorStop(0, '#d2fbea'); gr.addColorStop(.6, '#8fe3c6'); gr.addColorStop(1, '#52bb9c');
    xb.fillStyle = gr; xb.fillRect(0, 0, S, S);
    let sd = 7; const rnd = () => (sd = (sd * 16807) % 2147483647) / 2147483647;
    for (let i = 0; i < 40; i++) { const x = rnd() * S, y = rnd() * S, r = 30 + rnd() * 90; const g2 = xb.createRadialGradient(x, y, 0, x, y, r); g2.addColorStop(0, 'rgba(255,255,255,.16)'); g2.addColorStop(1, 'rgba(255,255,255,0)'); xb.fillStyle = g2; xb.fillRect(x - r, y - r, r * 2, r * 2); }
    xe.fillStyle = '#000'; xe.fillRect(0, 0, S, S);
    const both = (fn, stroke, glow, lw) => {
      for (const [cx, col] of [[xb, stroke], [xe, glow]]) { cx.save(); cx.translate(H, H); cx.strokeStyle = col; cx.fillStyle = col; cx.lineWidth = lw; cx.lineCap = 'round'; cx.lineJoin = 'round'; fn(cx); cx.restore(); }
    };
    const ring = (r) => (cx) => { cx.beginPath(); cx.arc(0, 0, r * H, 0, Math.PI * 2); cx.stroke(); };
    const L1 = '#237a63', G1 = '#9ffff0';
    [.95, .91, .70, .66, .37, .34].forEach((r, i) => both(ring(r), L1, G1, i < 2 ? 5 : 4));
    // 云雷纹: 双回旋云头
    const curl = (cx, sx) => { cx.beginPath(); for (let t = 0; t <= Math.PI * 3.2; t += .15) { const rr = (.075 - t * .0165) * H * 1; const x = sx * (.05 * H + Math.cos(t * -1 * sx * -1 + (sx > 0 ? Math.PI : 0)) * rr), y = Math.sin(t) * rr; t === 0 ? cx.moveTo(x, y) : cx.lineTo(x, y); } cx.stroke(); };
    both((cx) => { for (let i = 0; i < 20; i++) { cx.save(); cx.rotate(i / 20 * Math.PI * 2); cx.translate(0, -.8 * H); curl(cx, 1); curl(cx, -1); cx.beginPath(); cx.moveTo(-.05 * H, .075 * H); cx.lineTo(.05 * H, .075 * H); cx.stroke(); cx.restore(); } }, L1, G1, 5);
    // 八卦: 乾兑离震巽坎艮坤, 每卦三爻(由内至外)
    const tri = [[1, 1, 1], [0, 1, 1], [1, 0, 1], [0, 0, 1], [1, 1, 0], [0, 1, 0], [1, 0, 0], [0, 0, 0]];
    both((cx) => { tri.forEach((t, i) => { const a0 = i / 8 * Math.PI * 2 - Math.PI / 2, hw = .13; t.forEach((yang, k) => { const r = (.43 + k * .07) * H; cx.beginPath(); if (yang) cx.arc(0, 0, r, a0 - hw, a0 + hw); else { cx.arc(0, 0, r, a0 - hw, a0 - .035); cx.moveTo(Math.cos(a0 + .035) * r, Math.sin(a0 + .035) * r); cx.arc(0, 0, r, a0 + .035, a0 + hw); } cx.stroke(); }); }); }, '#1e6e59', '#8affea', 11);
    // 太极
    const R = .27 * H;
    for (const [cx, dark, light, line] of [[xb, '#3a9a82', '#e6fff5', '#237a63'], [xe, '#000', '#1d6a5c', '#9ffff0']]) {
      cx.save(); cx.translate(H, H); cx.rotate(-Math.PI / 2);
      cx.fillStyle = light; cx.beginPath(); cx.arc(0, 0, R, 0, Math.PI * 2); cx.fill();
      cx.fillStyle = dark; cx.beginPath(); cx.arc(0, 0, R, -Math.PI / 2, Math.PI / 2); cx.arc(0, R / 2, R / 2, Math.PI / 2, -Math.PI / 2, true); cx.arc(0, -R / 2, R / 2, Math.PI / 2, -Math.PI / 2, false); cx.fill();
      cx.fillStyle = light; cx.beginPath(); cx.arc(0, R / 2, R / 7, 0, Math.PI * 2); cx.fill();
      cx.fillStyle = dark; cx.beginPath(); cx.arc(0, -R / 2, R / 7, 0, Math.PI * 2); cx.fill();
      cx.strokeStyle = line; cx.lineWidth = 4; cx.beginPath(); cx.arc(0, 0, R, 0, Math.PI * 2); cx.stroke(); cx.restore();
    }
    const mkT = (c) => { const t = new T.CanvasTexture(c); t.encoding = T.sRGBEncoding; t.anisotropy = 4; return t; };
    return (C.shTexs = { map: mkT(cb), emi: mkT(ce) });
  }

  /* ---------- 噪声/纹理工具 ---------- */
  const hash = (x, y) => { const n = Math.sin(x * 127.1 + y * 311.7) * 43758.5453; return n - Math.floor(n); };
  function vnoise(x, y, Px, Py) { const ix = Math.floor(x), iy = Math.floor(y), fx = x - ix, fy = y - iy, u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy), w = (a, b) => hash(Px ? ((a % Px) + Px) % Px : a, Py ? ((b % Py) + Py) % Py : b); return (w(ix, iy) * (1 - u) + w(ix + 1, iy) * u) * (1 - v) + (w(ix, iy + 1) * (1 - u) + w(ix + 1, iy + 1) * u) * v; }
  function mkTex(c, rep) { const t = new T.CanvasTexture(c); t.wrapS = t.wrapT = T.RepeatWrapping; t.encoding = T.sRGBEncoding; if (rep) t.repeat.set(rep[0], rep[1]); return t; }
  function swirlTex() {   // 黑煞: 暗紫黑烟 + 暗红裂脉(涡旋形), 返回 {map, emi}
    if (C.swirl) return C.swirl;
    const S = 192, c1 = document.createElement('canvas'), c2 = document.createElement('canvas'); c1.width = c1.height = c2.width = c2.height = S;
    const g1 = c1.getContext('2d'), g2 = c2.getContext('2d'), d1 = g1.createImageData(S, S), d2 = g2.createImageData(S, S);
    for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
      const u = x / S, v = y / S;
      const n1 = vnoise(u * 6 + Math.sin(v * 6.283) * 1.5, v * 6 + Math.cos(u * 6.283) * 1.5, 6, 6) * .6 + vnoise(u * 12 + 3 + Math.sin(v * 6.283) * 2, v * 12 + Math.sin(u * 6.283) * 2, 12, 12) * .4;
      const sw = Math.sin((u * 3 + n1 * 3.2) * 6.283) * .5 + .5, vein = Math.pow(1 - Math.abs(sw - .5) * 2, 6);
      const i = (y * S + x) * 4, base = .06 + n1 * .22;
      d1.data[i] = (base * 255 * .8 + vein * 90) | 0; d1.data[i + 1] = (base * 255 * .35) | 0; d1.data[i + 2] = (base * 255 * .75 + vein * 20) | 0; d1.data[i + 3] = 255;
      const e = vein * (.5 + n1 * .6); d2.data[i] = Math.min(255, e * 255) | 0; d2.data[i + 1] = (e * 40) | 0; d2.data[i + 2] = (e * 70) | 0; d2.data[i + 3] = 255;
    }
    g1.putImageData(d1, 0, 0); g2.putImageData(d2, 0, 0);
    return (C.swirl = { map: mkTex(c1, [2, 1]), emi: mkTex(c2, [2, 1]) });
  }
  function waterTex() {   // 控水珠: 流动水纹(焦散亮线) + 渐变蓝, 可平铺
    if (C.water) return C.water;
    const S = 256, c = document.createElement('canvas'); c.width = c.height = S; const g = c.getContext('2d'), d = g.createImageData(S, S);
    for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
      const u = x / S, v = y / S, w = (a, b, k) => Math.sin((a * 6.283 * k) + Math.sin(b * 6.283 * 2) * 1.6) , n = w(u, v, 2) + w(v, u + .3, 3) * .7 + Math.sin((u + v) * 6.283 * 3 + Math.sin(u * 6.283 * 2) * 2) * .6;
      const cau = Math.pow(1 - Math.abs(Math.sin(n * 1.4)), 5), i = (y * S + x) * 4, k = .5 + .5 * Math.sin(n);
      d.data[i] = (70 + k * 40 + cau * 150) | 0; d.data[i + 1] = (150 + k * 50 + cau * 100) | 0; d.data[i + 2] = (225 + k * 25 + cau * 30) | 0; d.data[i + 3] = 255;
    }
    g.putImageData(d, 0, 0); return (C.water = mkTex(c, [2, 1]));
  }
  function streakTex() {  // 破雾束: 沿长度方向的雾丝(横向软边)
    if (C.streak) return C.streak;
    const W = 64, H = 256, c = document.createElement('canvas'); c.width = W; c.height = H; const g = c.getContext('2d'), d = g.createImageData(W, H);
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) { const u = x / W, v = y / H, edge = Math.sin(u * Math.PI), n = vnoise(u * 5 + 2, v * 14, 0, 14) * .6 + vnoise(u * 11, v * 30 + 7, 0, 30) * .4, a = Math.pow(edge, .7) * (.25 + n * .9), i = (y * W + x) * 4; d.data[i] = 238; d.data[i + 1] = 246; d.data[i + 2] = 255; d.data[i + 3] = Math.min(255, a * 255) | 0; }
    g.putImageData(d, 0, 0); const t = new T.CanvasTexture(c); t.wrapS = t.wrapT = T.RepeatWrapping; t.encoding = T.sRGBEncoding; return (C.streak = t);
  }
  function sealTex() {    // 破雾掌心: 金青掌印(圆环 + 「破」)
    if (C.seal) return C.seal;
    const S = 256, c = document.createElement('canvas'); c.width = c.height = S; const g = c.getContext('2d'); g.translate(S / 2, S / 2);
    g.strokeStyle = 'rgba(255,230,150,.95)'; g.lineWidth = 5; for (const r of [112, 98]) { g.beginPath(); g.arc(0, 0, r, 0, 7); g.stroke(); }
    g.lineWidth = 3; for (let i = 0; i < 12; i++) { g.save(); g.rotate(i / 12 * 6.283); g.beginPath(); g.moveTo(98, 0); g.lineTo(112, 0); g.stroke(); g.restore(); }
    g.fillStyle = 'rgba(255,236,170,.95)'; g.font = 'bold 120px KaiTi,STKaiti,serif'; g.textAlign = 'center'; g.textBaseline = 'middle'; g.shadowColor = 'rgba(160,230,255,.9)'; g.shadowBlur = 18; g.fillText('破', 0, 6);
    const t = new T.CanvasTexture(c); t.encoding = T.sRGBEncoding; return (C.seal = t);
  }

  /* ---------- 对外接口 ---------- */
  const F = {};

  F.flySword = function (color) {
    init(); color = color === undefined ? 0x7fe8ff : color;
    const mat = stdMat({ color: mix(0xb4c4d2, color, .28), emissive: color, emissiveIntensity: .22, roughness: .3, metalness: .6 });
    const g = new T.Group(), blade = new T.Mesh(C.flyBlade, mat);
    g.add(blade, new T.Mesh(C.flyRune, C.runeMat), new T.Mesh(C.flyFit, C.flyHiltMat));
    g.userData = { mat, blade }; return g;
  };

  F.evilSword = function (color) {
    init(); color = color === undefined ? 0xc01830 : color;
    const mat = stdMat({ color: mix(0x1c1216, color, .22), emissive: color, emissiveIntensity: .35, roughness: .35, metalness: .75, side: T.DoubleSide });
    const g = new T.Group(), blade = new T.Mesh(C.evBlade, mat);
    g.add(blade, new T.Mesh(C.evVein, C.evVeinMat), new T.Mesh(C.evHilt, C.evHiltMat), new T.Mesh(C.evSkull, C.boneMat));
    g.userData = { mat, blade }; return g;
  };

  F.guardSword = function (color) {
    init(); color = color === undefined ? 0x7fe8ff : color;
    const mat = stdMat({ color: 0xc8d4de, emissive: color, emissiveIntensity: .12, roughness: .28, metalness: .65 });
    const runeMat = stdMat({ color: 0xeafffb, emissive: color, emissiveIntensity: .9, roughness: .5 });
    const g = new T.Group(), blade = new T.Mesh(C.gBlade, mat);
    g.add(blade, new T.Mesh(C.gRune, runeMat), new T.Mesh(C.gGold, C.goldMat), new T.Mesh(C.gJade, C.gJadeMat), new T.Mesh(C.gGrip, C.gripMat || C.gGripMat));
    // 剑穗: 三节可摆动
    const a = new T.Group(); a.position.set(0, 0, -.9); a.rotation.x = .12;
    a.add(new T.Mesh(C.tsA, C.gRed));
    const b = new T.Group(); b.position.set(0, -.1, 0);
    b.add(new T.Mesh(C.tsJade, C.gJadeMat), new T.Mesh(C.tsRed, C.gRed));
    a.add(b); g.add(a);
    g.userData = {
      mat, blade, tassel: [a, b],
      update(t) { a.rotation.x = .12 + Math.sin(t * 2.1) * .1; a.rotation.z = Math.sin(t * 1.4) * .08; b.rotation.x = Math.sin(t * 2.6 + 1) * .16; b.rotation.z = Math.sin(t * 1.9 + .5) * .12; },
    };
    return g;
  };

  F.jadeShield = function () {
    init(); const tx = jadeTextures();
    const mat = stdMat({ color: 0xffffff, map: tx.map, emissive: 0x8fffe0, emissiveMap: tx.emi, emissiveIntensity: .35, transparent: true, opacity: .62, roughness: .22, metalness: .05, bumpMap: tx.emi, bumpScale: -2.2 });
    const g = new T.Group(), disc = new T.Mesh(C.shDisc, mat);
    g.add(disc, new T.Mesh(C.shGold, C.goldMat), new T.Mesh(C.shJade, C.gJadeMat), new T.Mesh(C.shRed, C.gRed));
    g.group = g; g.disc = disc; g.userData = { mat, disc }; return g;
  };

  /* 云雾束: 雾都弟子的攻击法宝 —— 一道从手中射出的细长白色云雾带(半透明, 非加色), 剑尖朝 +Z, 总长约 4.4(游戏里 ×SWORD_SC)。
   * 内芯细而亮, 外层是扁平的雾带, 尾部两团软雾; userData.mat = 内芯材质(供 setWeaponColor 使用)。 */
  F.mistBeam = function (color) {
    init(); color = color === undefined ? 0xeef6ff : color;
    if (!C.beamGeo) C.beamGeo = new T.SphereGeometry(1, 10, 7);
    const core = stdMat({ color, emissive: 0xcfe4ff, emissiveIntensity: .5, roughness: 1, transparent: true, opacity: .85, depthWrite: false });
    const wisp = new T.MeshBasicMaterial({ color: 0xe6eefa, transparent: true, opacity: .2, depthWrite: false });
    const g = new T.Group();
    const mk = (m, sx, sy, sz, z) => { const o = new T.Mesh(C.beamGeo, m); o.scale.set(sx, sy, sz); o.position.z = z; o.renderOrder = 3; g.add(o); return o; };
    mk(core, .1, .1, 2.2, 0); mk(wisp, .16, .16, .5, -1.9); mk(wisp, .22, .22, .4, -2.5);
    // 旋转雾丝管(带流动贴图, 两层反向流动)
    if (!C.beamTube) C.beamTube = new T.CylinderGeometry(.34, .06, 4.2, 14, 1, true).rotateX(Math.PI / 2).translate(0, 0, -.1);
    const st = streakTex(), sm = [0, 1].map(i => new T.MeshBasicMaterial({ map: st, color: 0xffffff, transparent: true, opacity: .55 - i * .15, depthWrite: false, side: T.DoubleSide }));
    const tubes = [0, 1].map(i => { const t = new T.Mesh(C.beamTube, sm[i]); t.scale.set(1 - i * .35, 1 - i * .35, 1); t.rotation.z = i * 1.3; t.renderOrder = 3; g.add(t); return t; });
    tubes[0].onBeforeRender = () => { const tm = performance.now() / 1000; st.offset.set(0, -tm * 1.4); tubes[0].rotation.z = tm * 1.1; tubes[1].rotation.z = -tm * 1.7 + 1.3; };
    g.userData = { mat: core }; return g;
  };

  /* 控水珠: 半透明流动水纹壳 + 亮核 + 两道绕转水环 + 环绕水滴; 半径 ≈ .6, userData.mat = 外壳材质 */
  F.waterOrb = function () {
    init(); const wt = waterTex();
    const mat = new T.MeshStandardMaterial({ color: 0x7fd0ff, map: wt, emissive: 0x2a7acc, emissiveIntensity: .55, roughness: .15, metalness: .1, transparent: true, opacity: .74, depthWrite: false });
    if (!C.orbS) { C.orbS = new T.SphereGeometry(.6, 20, 14); C.orbC = new T.SphereGeometry(.34, 12, 9); C.orbR = merge([new T.TorusGeometry(.92, .035, 6, 36), new T.TorusGeometry(.8, .025, 6, 36).rotateX(1.25).rotateY(.5), ...[0, 1, 2, 3, 4].map(i => new T.SphereGeometry(.07 - (i % 2) * .02, 6, 5).translate(Math.cos(i * 1.256) * .92, 0, Math.sin(i * 1.256) * .92))]); }
    const g = new T.Group(), shell = new T.Mesh(C.orbS, mat); shell.renderOrder = 2;
    const core = new T.Mesh(C.orbC, new T.MeshBasicMaterial({ color: 0xcdf4ff, transparent: true, opacity: .75, depthWrite: false })); core.renderOrder = 2;
    const ring = new T.Mesh(C.orbR, new T.MeshBasicMaterial({ color: 0xbfeaff, transparent: true, opacity: .55, depthWrite: false })); ring.renderOrder = 3; ring.rotation.x = 1.1;
    g.add(shell, core, ring);
    shell.onBeforeRender = () => { const tm = performance.now() / 1000; wt.offset.set(tm * .08, -tm * .16); ring.rotation.y = tm * 1.4; ring.rotation.z = Math.sin(tm * .9) * .35; core.scale.setScalar(1 + Math.sin(tm * 3.1) * .08); };
    g.userData = { mat }; return g;
  };

  /* 破雾掌: 半透明白蓝巨掌, 手指分节 + 指节 + 掌心金印; 尺度同原手写模型(掌 2.2×2.4, 指向 +y, 掌面朝 +z); userData.mat = 掌材质 */
  F.palmHand = function () {
    init();
    if (!C.palmG) {
      const L = [];
      const seg = (r0, r1, len, x, y, z, rz, rx) => { const q = new T.CylinderGeometry(r1, r0, len, 8, 1).translate(0, len / 2, 0); q.applyMatrix4(new T.Matrix4().makeRotationFromEuler(new T.Euler(rx || 0, 0, rz || 0))); q.translate(x, y, z); return q; };
      L.push(new T.SphereGeometry(1, 16, 12).scale(1.08, 1.12, .17));
      L.push(new T.SphereGeometry(1, 10, 8).scale(.62, .5, .2).translate(-.05, -.95, -.02));   // 腕
      // 四指三节: 指根在掌上缘, 略向掌心弯曲
      [[-.8, .6, 1.0], [-.27, .96, 1.35], [.27, .96, 1.25], [.8, .62, .95]].forEach(([x, y0, len], i) => {
        let px = x, py = y0 - .05, pz = 0, ang = (i - 1.5) * -.05; const ls = [len * .42, len * .33, len * .27], rs = [.2, .17, .15, .12];
        ls.forEach((l, k) => { const rx = .1 + k * .18; L.push(seg(rs[k], rs[k + 1], l, px, py, pz, ang, rx)); L.push(new T.SphereGeometry(rs[k + 1] * 1.05, 8, 6).translate(px - Math.sin(ang) * l, py + Math.cos(ang) * l * Math.cos(rx), pz + Math.sin(rx) * l)); px -= Math.sin(ang) * l; py += Math.cos(ang) * l * Math.cos(rx); pz += Math.sin(rx) * l; });
      });
      // 拇指(两节, 斜伸)
      { const t1 = seg(.24, .2, .55, .98, -.25, .02, -.95, .12); L.push(t1); L.push(seg(.2, .14, .5, 1.36, .15, .06, -.55, .25)); L.push(new T.SphereGeometry(.15, 8, 6).translate(1.62, .58, .12)); }
      C.palmG = merge(L); C.palmSeal = new T.PlaneGeometry(1.6, 1.6);
    }
    const mat = new T.MeshStandardMaterial({ color: 0xcfe8ff, emissive: 0x8cc4ff, emissiveIntensity: .45, transparent: true, opacity: .55, roughness: 1, depthWrite: false, side: T.DoubleSide });
    const g = new T.Group(), hand = new T.Mesh(C.palmG, mat); hand.renderOrder = 3;
    const seal = new T.Mesh(C.palmSeal, new T.MeshBasicMaterial({ map: sealTex(), transparent: true, depthWrite: false, opacity: .9, side: T.DoubleSide })); seal.position.set(0, .12, .2); seal.renderOrder = 4;
    g.add(hand, seal); seal.onBeforeRender = () => { seal.rotation.z = performance.now() / 1000 * .5; };
    g.userData = { mat }; return g;
  };

  F.mistPuff = function (radius) {
    init(); const R = radius === undefined ? 1 : radius;
    const mk = (c, e) => stdMat({ color: c, emissive: e, emissiveIntensity: .25, roughness: 1, metalness: 0, transparent: true, opacity: .5, side: T.DoubleSide, depthWrite: false });
    const hi = mk(0xf6faff, 0xd8e8f8), lo = mk(0xc4d6ea, 0x8aa4c4);
    const defs = [[0, .05, 0, .5, 1], [.45, -.02, .1, .36, 0], [-.42, -.02, .12, .38, 0], [.08, -.02, -.45, .34, 0], [-.12, .0, .5, .32, 0], [.3, .2, -.2, .3, 1], [-.25, .22, .2, .3, 1], [.55, .06, -.35, .22, 1], [-.55, .04, -.3, .24, 0]];
    const g = new T.Group(), ps = [];
    defs.forEach(([x, y, z, r, up], i) => {
      const m = new T.Mesh(C.puff, up ? hi : lo); m.scale.set(r, r * .62, r); m.position.set(x, y, z);
      m.userData = { b: m.position.clone(), r, ph: i * 1.9 }; m.renderOrder = 1; g.add(m); ps.push(m);
    });
    g.scale.setScalar(R);
    g.userData = {
      mat: hi, mat2: lo, puffs: ps,
      update(t) { for (const m of ps) { const u = m.userData, s = 1 + Math.sin(t * 1.1 + u.ph) * .07; m.position.set(u.b.x + Math.sin(t * .7 + u.ph) * .04, u.b.y + Math.sin(t * 1.6 + u.ph) * .035, u.b.z + Math.cos(t * .6 + u.ph) * .04); m.scale.set(u.r * s, u.r * .62 * (2 - s), u.r * s); } },
    };
    return g;
  };

  /* 黑煞真气(邪修防御法宝): 半透明黑紫球形罡气 + 绕身旋转的黑色气带 + 上升黑烟; 不使用加色光晕。
   * userData: update(t) 缓慢旋转/起伏; setFade(k) 淡入淡出(0..1); setPulse(v) 命中脉冲(emissive 瞬亮) */
  F.darkQi = function (radius) {
    init(); const R = radius === undefined ? 1.7 : radius;
    const mk = (c, e, ei, op, extra) => stdMat(Object.assign({ color: c, emissive: e, emissiveIntensity: ei, roughness: .9, metalness: 0, transparent: true, opacity: op, side: T.DoubleSide, depthWrite: false }, extra || {}));
    const sw = swirlTex(); const shell = mk(0xffffff, 0xffffff, .9, .5, { map: sw.map, emissiveMap: sw.emi }), vein = mk(0x1a0c22, 0x7a1020, .8, .3, { wireframe: true }), band = mk(0x07040b, 0x2a0610, .4, .55), smoke = mk(0x0a060e, 0x1a0408, .3, .5);
    const mats = [[shell, .5, .9], [vein, .3, .8], [band, .55, .4], [smoke, .5, .3]];
    const g = new T.Group();
    if (!C.qiShell) {
      C.qiShell = new T.SphereGeometry(1, 28, 18); C.qiVein = new T.IcosahedronGeometry(1.015, 2);
      C.qiBand = new T.TorusGeometry(1, .07, 6, 40); C.qiSmoke = new T.SphereGeometry(1, 8, 6);
    }
    const sh = new T.Mesh(C.qiShell, shell); sh.scale.setScalar(R); sh.renderOrder = 2; g.add(sh);
    sh.onBeforeRender = () => { const tm = performance.now() / 1000; sw.map.offset.set(tm * .06, tm * .11); sw.emi.offset.copy(sw.map.offset); };
    const vn = new T.Mesh(C.qiVein, vein); vn.scale.setScalar(R * 1.01); vn.renderOrder = 2; g.add(vn);
    const bands = [];
    for (let i = 0; i < 4; i++) {
      const pv = new T.Group(); pv.rotation.set(i * .8 + .3, i * 1.7, i * .5);
      const b = new T.Mesh(C.qiBand, band); b.scale.set(R * (.96 - i * .02), R * (.96 - i * .02), R * (1 + (i % 2) * .3)); b.rotation.x = Math.PI / 2; b.renderOrder = 3;
      pv.add(b); g.add(pv); bands.push({ pv, sp: (i % 2 ? 1 : -1) * (.5 + i * .17), ph: i * 1.3 });
    }
    const puffs = [];
    for (let i = 0; i < 9; i++) {
      const m = new T.Mesh(C.qiSmoke, smoke); const a = i / 9 * Math.PI * 2 * 1.618, rr = R * (.35 + .5 * ((i * 37 % 7) / 7));
      m.userData = { a, rr, ph: i * 1.1, sz: R * (.13 + .06 * ((i * 29 % 5) / 4)), sp: .35 + .1 * (i % 3) }; m.renderOrder = 3; g.add(m); puffs.push(m);
    }
    let fade = 1, pulse = 0;
    const apply = () => { for (const [m, op, ei] of mats) { m.opacity = op * fade; m.emissiveIntensity = ei + pulse * 3.2; } };
    g.userData = {
      mat: shell, mats: mats.map(x => x[0]),
      update(t) {
        sh.rotation.y = t * .15; vn.rotation.y = -t * .22; vn.rotation.x = t * .08;
        const br = 1 + Math.sin(t * 1.7) * .025; sh.scale.setScalar(R * br);
        for (const b of bands) { b.pv.rotation.y = t * b.sp + b.ph; b.pv.rotation.z += 0; b.pv.scale.setScalar(1 + Math.sin(t * 1.3 + b.ph) * .03); }
        for (const m of puffs) { const u = m.userData, k = ((t * u.sp + u.ph) % 1 + 1) % 1, a = u.a + t * .5; m.position.set(Math.cos(a) * u.rr * (1 - k * .3), -R * .6 + k * R * 1.5, Math.sin(a) * u.rr * (1 - k * .3)); m.scale.set(u.sz * (1 + k), u.sz * (1.6 + k * 1.4), u.sz * (1 + k)); }
      },
      setFade(k) { fade = k; apply(); },
      setPulse(v) { pulse = v; apply(); },
    };
    g.userData.setFade(1);
    return g;
  };

  /* ===================== 战斗特效(预算: 全部合并为 4 个常驻网格 + 少量环 sprite) =====================
   * QY.vfx.init(scene, camera)
   * QY.vfx.trail(key, pos, color, width)  每帧为飞行中的剑喂入当前位置 → 柔和渐隐的飘带(单网格, 非加色)
   * QY.vfx.impact(pos, color, size)       命中火花(拉丝线条)+ 冲击环
   * QY.vfx.update(dt, rainOn)             推进; rainOn=true 时显示「剑雨流光」(神识开启时的环境效果)
   */
  const V = window.QY.vfx = {};
  (function () {
    let scene = null, cam = null, ready = false;
    const NT = 40, MT = 16, LIFE = .5;                      // 飘带槽位 / 每条点数 / 寿命(秒)
    const NS = 96;                                          // 火花
    const NR = 150, NRS = 20;                               // 剑雨: 流光条 / 其中带剑的
    const NRING = 10;
    const tr = [], trMap = new Map(); let trMesh, trPos, trCol, trGeo;
    const sp = []; let spMesh, spPos, spCol, spGeo, spN = 0;
    const rn = []; let rnMesh, rnPos, rnCol, rnGeo, rnSwords = null, rainK = 0;
    const rings = []; let ringTex;
    const _qDown = new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, 0, 1), new THREE.Vector3(0, -1, 0)), _v = new THREE.Vector3(), _c = new THREE.Color(), _w = new THREE.Color(0xffffff), _m = new THREE.Matrix4(), _s = new THREE.Vector3(), _p = new THREE.Vector3();
    const quadIndex = (n, per) => { const idx = new Uint16Array(n * (per - 1) * 6); let k = 0; for (let s = 0; s < n; s++) for (let i = 0; i < per - 1; i++) { const a = (s * per + i) * 2; idx.set([a, a + 1, a + 3, a, a + 3, a + 2], k); k += 6; } return idx; };
    function mkRibbonMesh(n, per, order) {   // n 条, 每条 per 个点, 每点 2 顶点(左右)
      const geo = new THREE.BufferGeometry(), pos = new Float32Array(n * per * 2 * 3), col = new Float32Array(n * per * 2 * 4);
      geo.setAttribute('position', new THREE.BufferAttribute(pos, 3).setUsage(THREE.DynamicDrawUsage)); geo.setAttribute('color', new THREE.BufferAttribute(col, 4).setUsage(THREE.DynamicDrawUsage)); geo.setIndex(new THREE.BufferAttribute(quadIndex(n, per), 1));
      const mesh = new THREE.Mesh(geo, new THREE.MeshBasicMaterial({ vertexColors: true, transparent: true, depthWrite: false, side: THREE.DoubleSide }));
      mesh.frustumCulled = false; mesh.renderOrder = order; mesh.visible = false; mesh.userData.noStyle = true; mesh.userData.noOutline = true; scene.add(mesh); return { mesh, pos, col, geo };
    }
    function respawn(o, init) {
      const a = Math.random() * 6.283, d = 4 + Math.sqrt(Math.random()) * 34;
      o.x = Math.cos(a) * d; o.z = Math.sin(a) * d; o.y = init ? -18 + Math.random() * 58 : 32 + Math.random() * 10; o.sp = 24 + Math.random() * 14; o.len = o.sw ? 5 + Math.random() * 4 : 1.8 + Math.random() * 3.6; o.ph = Math.random();
    }
    V.init = function (sc, camera) {
      if (ready) return; scene = sc; cam = camera; ready = true;
      let r = mkRibbonMesh(NT, MT, 5); trMesh = r.mesh; trPos = r.pos; trCol = r.col; trGeo = r.geo;
      for (let i = 0; i < NT; i++) tr.push({ key: null, n: 0, x: new Float32Array(MT), y: new Float32Array(MT), z: new Float32Array(MT), a: new Float32Array(MT), c: new THREE.Color(), w: .1, fresh: false });
      r = mkRibbonMesh(NS, 2, 6); spMesh = r.mesh; spPos = r.pos; spCol = r.col; spGeo = r.geo;
      for (let i = 0; i < NS; i++) sp.push({ life: 0, max: 1, p: new THREE.Vector3(), v: new THREE.Vector3(), c: new THREE.Color(), w: .03 });
      r = mkRibbonMesh(NR, 2, 1); rnMesh = r.mesh; rnPos = r.pos; rnCol = r.col; rnGeo = r.geo;
      for (let i = 0; i < NR; i++) { const o = { x: 0, y: 0, z: 0, sp: 0, len: 0, ph: 0, sw: i < NRS }; respawn(o, true); rn.push(o); }
      // 剑雨里的小飞剑(一次实例化绘制)
      if (window.QY.fabao) { try { const g = window.QY.fabao.flySword(0x9ff0ff), bl = g.children[0]; rnSwords = new THREE.InstancedMesh(bl.geometry, new THREE.MeshBasicMaterial({ color: 0xcffaff, transparent: true, opacity: .8, depthWrite: false }), NRS); rnSwords.frustumCulled = false; rnSwords.visible = false; rnSwords.renderOrder = 2; rnSwords.userData.noStyle = true; rnSwords.userData.noOutline = true; scene.add(rnSwords); } catch (e) { rnSwords = null; } }
      // 冲击环贴图 + sprite 池
      const S = 128, c = document.createElement('canvas'); c.width = c.height = S; const g = c.getContext('2d'); const gr = g.createRadialGradient(S / 2, S / 2, S * .3, S / 2, S / 2, S * .48); gr.addColorStop(0, 'rgba(255,255,255,0)'); gr.addColorStop(.55, 'rgba(255,255,255,.95)'); gr.addColorStop(.72, 'rgba(255,255,255,.35)'); gr.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = gr; g.fillRect(0, 0, S, S);
      ringTex = new THREE.CanvasTexture(c); ringTex.encoding = THREE.sRGBEncoding;
      for (let i = 0; i < NRING; i++) { const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: ringTex, transparent: true, depthWrite: false, fog: false })); s.visible = false; s.userData.noStyle = true; scene.add(s); rings.push({ s, t: 0, max: .4, size: 2 }); }
    };
    /* ---- 飘带 ---- */
    V.trail = function (key, p, color, width) {
      if (!ready) return; let s = trMap.get(key);
      if (!s) {
        for (const q of tr) if (!q.key) { s = q; break; }
        if (!s) { let ob = tr[0]; for (const q of tr) if (q.a[0] > ob.a[0]) ob = q; trMap.delete(ob.key); s = ob; }
        s.key = key; s.n = 0; trMap.set(key, s);
      }
      s.fresh = true; s.w = width || .1; if (color !== undefined) s.c.set(color);
      const n = s.n;
      if (n && Math.hypot(p.x - s.x[0], p.y - s.y[0], p.z - s.z[0]) < .08) { s.x[0] = p.x; s.y[0] = p.y; s.z[0] = p.z; s.a[0] = 0; return; }
      const m = Math.min(n + 1, MT); for (let i = m - 1; i > 0; i--) { s.x[i] = s.x[i - 1]; s.y[i] = s.y[i - 1]; s.z[i] = s.z[i - 1]; s.a[i] = s.a[i - 1]; }
      s.x[0] = p.x; s.y[0] = p.y; s.z[0] = p.z; s.a[0] = 0; s.n = m;
    };
    /* ---- 命中: 拉丝火花 + 冲击环 ---- */
    V.impact = function (pos, color, size) {
      if (!ready) return; size = size || .5; _c.set(color === undefined ? 0xffffff : color);
      const n = Math.min(14, 4 + Math.round(size * 8));
      for (let i = 0; i < n; i++) {
        const s = sp[spN++ % NS]; s.life = s.max = .22 + Math.random() * .28; s.p.copy(pos);
        s.v.set(Math.random() * 2 - 1, Math.random() * 1.3 - .4, Math.random() * 2 - 1).normalize().multiplyScalar(5 + Math.random() * 9); s.c.copy(_c).lerp(_w, .45); s.w = .035 + Math.random() * .03;
      }
      if (size >= .55) { let r = null; for (const q of rings) if (q.t <= 0) { r = q; break; } if (!r) r = rings[0]; r.t = r.max = .32 + size * .12; r.size = 1.6 + size * 3.4; r.s.material.color.copy(_c); r.s.position.copy(pos); r.s.visible = true; r.s.scale.setScalar(.3); r.s.material.opacity = .9; }
    };
    const _sd = [0, 0, 0];
    const side = (px, py, pz, tx, ty, tz, w) => {   // 与视线、切线都垂直的方向 * w
      _v.set(px - cam.position.x, py - cam.position.y, pz - cam.position.z);
      const sx = ty * _v.z - tz * _v.y, sy = tz * _v.x - tx * _v.z, sz = tx * _v.y - ty * _v.x, l = Math.hypot(sx, sy, sz) || 1;
      _sd[0] = sx / l * w; _sd[1] = sy / l * w; _sd[2] = sz / l * w;
    };
    V.update = function (dt, rainOn) {
      if (!ready) return; dt = Math.min(dt, .05);
      // 飘带
      let act = 0;
      for (let si = 0; si < NT; si++) {
        const s = tr[si], base = si * MT * 2;
        if (s.key) {
          for (let i = 0; i < s.n; i++) s.a[i] += dt;
          while (s.n > 0 && s.a[s.n - 1] > LIFE) s.n--;
          if (s.n < 2 && !s.fresh) { trMap.delete(s.key); s.key = null; s.n = 0; }
          s.fresh = false;
        }
        if (s.key && s.n >= 2) {
          act++;
          for (let i = 0; i < MT; i++) {
            const ii = Math.min(i, s.n - 1), a = Math.max(0, ii - 1), b = Math.min(s.n - 1, ii + 1);
            const tx = s.x[a] - s.x[b], ty = s.y[a] - s.y[b], tz = s.z[a] - s.z[b], tl = Math.hypot(tx, ty, tz) || 1, k = 1 - Math.min(1, s.a[ii] / LIFE), live = i < s.n ? 1 : 0;
            side(s.x[ii], s.y[ii], s.z[ii], tx / tl, ty / tl, tz / tl, s.w * (.2 + .8 * k) * (i === 0 ? .5 : 1) * live);
            const o = (base + i * 2) * 3, c = (base + i * 2) * 4, al = live * Math.pow(k, 1.4) * .62, wh = Math.pow(k, 3) * .55;
            trPos[o] = s.x[ii] + _sd[0]; trPos[o + 1] = s.y[ii] + _sd[1]; trPos[o + 2] = s.z[ii] + _sd[2]; trPos[o + 3] = s.x[ii] - _sd[0]; trPos[o + 4] = s.y[ii] - _sd[1]; trPos[o + 5] = s.z[ii] - _sd[2];
            const r = s.c.r + (1 - s.c.r) * wh, g = s.c.g + (1 - s.c.g) * wh, bl = s.c.b + (1 - s.c.b) * wh;
            trCol[c] = trCol[c + 4] = r; trCol[c + 1] = trCol[c + 5] = g; trCol[c + 2] = trCol[c + 6] = bl; trCol[c + 3] = trCol[c + 7] = al;
          }
        } else { for (let i = 0; i < MT * 2; i++) { const o = (base + i) * 3, c = (base + i) * 4; trPos[o] = trPos[o + 1] = trPos[o + 2] = 0; trCol[c + 3] = 0; } }
      }
      trMesh.visible = act > 0; if (act > 0) { trGeo.attributes.position.needsUpdate = true; trGeo.attributes.color.needsUpdate = true; }
      // 火花: 每个火花 2 个点(头/尾)的细条带
      let sa = 0;
      for (let i = 0; i < NS; i++) {
        const s = sp[i], o = i * 2 * 2 * 3, c = i * 2 * 2 * 4;
        if (s.life > 0) {
          s.life -= dt; sa++; s.v.multiplyScalar(1 - dt * 3.2); s.v.y -= 9 * dt; s.p.addScaledVector(s.v, dt);
          const k = Math.max(0, s.life / s.max), sl = Math.hypot(s.v.x, s.v.y, s.v.z) || 1, ln = Math.min(.9, .06 * sl) * (.4 + .6 * k), tx = s.v.x / sl, ty = s.v.y / sl, tz = s.v.z / sl;
          side(s.p.x, s.p.y, s.p.z, tx, ty, tz, s.w * k);
          spPos[o] = s.p.x + _sd[0]; spPos[o + 1] = s.p.y + _sd[1]; spPos[o + 2] = s.p.z + _sd[2]; spPos[o + 3] = s.p.x - _sd[0]; spPos[o + 4] = s.p.y - _sd[1]; spPos[o + 5] = s.p.z - _sd[2];
          const qx = s.p.x - tx * ln, qy = s.p.y - ty * ln, qz = s.p.z - tz * ln;
          spPos[o + 6] = qx + _sd[0] * .25; spPos[o + 7] = qy + _sd[1] * .25; spPos[o + 8] = qz + _sd[2] * .25; spPos[o + 9] = qx - _sd[0] * .25; spPos[o + 10] = qy - _sd[1] * .25; spPos[o + 11] = qz - _sd[2] * .25;
          for (let j = 0; j < 4; j++) { spCol[c + j * 4] = s.c.r; spCol[c + j * 4 + 1] = s.c.g; spCol[c + j * 4 + 2] = s.c.b; spCol[c + j * 4 + 3] = j < 2 ? k * .95 : 0; }
        } else { for (let j = 0; j < 4; j++) spCol[c + j * 4 + 3] = 0; }
      }
      spMesh.visible = sa > 0; if (sa > 0) { spGeo.attributes.position.needsUpdate = true; spGeo.attributes.color.needsUpdate = true; }
      // 冲击环
      for (const r of rings) if (r.t > 0) { r.t -= dt; if (r.t <= 0) { r.s.visible = false; continue; } const k = 1 - r.t / r.max; r.s.scale.setScalar(r.size * (.15 + .85 * Math.sqrt(k))); r.s.material.opacity = (1 - k) * .85; }
      // 剑雨流光(神识开启)
      rainK += ((rainOn ? 1 : 0) - rainK) * (1 - Math.exp(-dt * 2.2));
      const on = rainK > .02; rnMesh.visible = on; if (rnSwords) rnSwords.visible = on;
      if (on) {
        const cx = cam.position.x, cy = cam.position.y, cz = cam.position.z; let si = 0;
        for (let i = 0; i < NR; i++) {
          const o = rn[i]; o.y -= o.sp * dt; if (o.y < -18) respawn(o, false);
          const px = cx + o.x, pz = cz + o.z, py = cy + o.y, dist = Math.hypot(o.x, o.z), al = rainK * Math.max(0, 1 - dist / 40) * (o.sw ? .85 : .5), v0 = i * 2 * 2 * 3, c0 = i * 2 * 2 * 4, w = o.sw ? .05 : .028;
          side(px, py, pz, 0, 1, 0, w);
          rnPos[v0] = px + _sd[0]; rnPos[v0 + 1] = py; rnPos[v0 + 2] = pz + _sd[2]; rnPos[v0 + 3] = px - _sd[0]; rnPos[v0 + 4] = py; rnPos[v0 + 5] = pz - _sd[2];
          rnPos[v0 + 6] = px + _sd[0] * .2; rnPos[v0 + 7] = py + o.len; rnPos[v0 + 8] = pz + _sd[2] * .2; rnPos[v0 + 9] = px - _sd[0] * .2; rnPos[v0 + 10] = py + o.len; rnPos[v0 + 11] = pz - _sd[2] * .2;
          for (let j = 0; j < 4; j++) { rnCol[c0 + j * 4] = .62; rnCol[c0 + j * 4 + 1] = .96; rnCol[c0 + j * 4 + 2] = 1; rnCol[c0 + j * 4 + 3] = j < 2 ? al : 0; }
          if (o.sw && rnSwords) { _p.set(px, py + .6, pz); _s.setScalar(.55 + o.ph * .35); _m.compose(_p, _qDown, _s); rnSwords.setMatrixAt(si++, _m); }
        }
        rnGeo.attributes.position.needsUpdate = true; rnGeo.attributes.color.needsUpdate = true;
        if (rnSwords) { rnSwords.instanceMatrix.needsUpdate = true; rnSwords.material.opacity = .85 * rainK; }
      }
    };
  })();

  window.QY.fabao = F;
})();
