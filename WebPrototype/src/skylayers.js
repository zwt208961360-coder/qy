/* 云层与高空罡风: 参照真实大气分层(按 1 单位≈10 米缩放)
 *   低云(积云/层积云, 现实 <2km)     y  40~58   视线被云遮蔽(穿云时一片白)
 *   中云(高层云, 现实 2~6km)         y 100~118
 *   高云(卷云, 现实 6~12km)          y 165~182
 *   罡风(现实: 对流层顶急流 ~9-12km)  y ≥ 150 起, 越高越猛: 每秒损失气血 = 上限 × rate, rate 随高度递增
 *   高空风预警带: y 128~150 (风声渐起, 状态栏提示, 无伤害)
 * 视觉: 每层 2 张大平面(云纹 canvas 贴图, 随相机水平移动、缓慢漂移), 共 6 次绘制; 相机进入云层时全屏泛白。
 * 接口: QY.sky = { layers, windRate(y), layerAt(y), update(camera, playerY, dt, on), CEIL, WIND_Y, WARN_Y } */
(function () {
  const QY = (window.QY = window.QY || {}), T = window.THREE; if (!T) return;
  const LAYERS = [
    { name: '低云层', y0: 40, y1: 58, op: .85, scale: 1.0 },
    { name: '中云层', y0: 100, y1: 118, op: .7, scale: 1.6 },
    { name: '高云层', y0: 165, y1: 182, op: .5, scale: 2.4 },
  ];
  const S = (QY.sky = { layers: LAYERS, CEIL: 260, WARN_Y: 128, WIND_Y: 150, BASE: .006, on: true });
  S.windRate = function (y) {            // 每秒损失气血占上限的比例
    if (!S.on || y < S.WIND_Y) return 0;
    const h = (y - S.WIND_Y) / 40; return S.BASE * (1 + h * 2.2);       // 150m... 越高越快: 150:0.6%/s  190:1.9%/s  260:~3.5%/s
  };
  S.layerAt = function (y) { for (const L of LAYERS) if (y >= L.y0 && y <= L.y1) return L; return null; };
  S.zone = function (y) { return y >= S.WIND_Y ? 'wind' : y >= S.WARN_Y ? 'warn' : ''; };

  function cloudTex(seed) {
    const c = document.createElement('canvas'); c.width = c.height = 256; const g = c.getContext('2d');
    let s = seed; const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647;
    g.clearRect(0, 0, 256, 256);
    for (let i = 0; i < 90; i++) {       // 柔和云团, 四向环绕以便无缝平铺
      const x = rnd() * 256, y = rnd() * 256, r = 14 + rnd() * 46, a = .1 + rnd() * .22;
      for (const dx of [-256, 0, 256]) for (const dy of [-256, 0, 256]) {
        const gr = g.createRadialGradient(x + dx, y + dy, 0, x + dx, y + dy, r); gr.addColorStop(0, 'rgba(255,255,255,' + a + ')'); gr.addColorStop(1, 'rgba(255,255,255,0)');
        g.fillStyle = gr; g.fillRect(x + dx - r, y + dy - r, r * 2, r * 2);
      }
    }
    const t = new T.CanvasTexture(c); t.wrapS = t.wrapT = T.RepeatWrapping; return t;
  }
  let group = null, planes = [], ov = null, wov = null, st = null, camY = 0;
  function init(scene) {
    if (group) return; group = new T.Group(); group.name = 'skylayers'; group.userData.noStyle = true; group.userData.noOutline = true;
    const geo = new T.PlaneGeometry(2400, 2400);
    LAYERS.forEach((L, i) => {
      for (let k = 0; k < 2; k++) {
        const tex = cloudTex(1234 + i * 77 + k * 31); tex.repeat.set(4 / L.scale, 4 / L.scale);
        const m = new T.MeshBasicMaterial({ map: tex, transparent: true, opacity: L.op * (k ? .8 : 1), depthWrite: false, fog: true, side: T.DoubleSide });
        const p = new T.Mesh(geo, m); p.rotation.x = -Math.PI / 2; p.renderOrder = 2; p.frustumCulled = false; p.userData.L = L; p.userData.k = k; group.add(p); planes.push(p);
      }
    });
    scene.add(group);
    st = document.createElement('style');
    st.textContent = '#cloudov{position:fixed;inset:0;pointer-events:none;opacity:0;background:radial-gradient(ellipse at center,rgba(235,242,250,.75),rgba(215,226,240,.9));z-index:4;transition:opacity .2s}#windov{position:fixed;inset:0;pointer-events:none;opacity:0;z-index:4;background:repeating-linear-gradient(100deg,rgba(255,255,255,0) 0 38px,rgba(210,235,255,.22) 40px 42px),radial-gradient(ellipse at center,rgba(200,230,255,0) 40%,rgba(170,215,255,.45) 100%);animation:windmv .35s linear infinite}@keyframes windmv{to{background-position:-80px 0,0 0}}';
    document.head.appendChild(st);
    ov = document.createElement('div'); ov.id = 'cloudov'; document.body.appendChild(ov);
    wov = document.createElement('div'); wov.id = 'windov'; document.body.appendChild(wov);
  }
  S.attach = init;
  S.setVisible = function (v) { if (group) group.visible = !!v; if (!v) { if (ov) ov.style.opacity = 0; if (wov) wov.style.opacity = 0; } };
  S.update = function (camera, playerY, dt, active) {
    if (!group) return;
    group.visible = active && S.on;
    if (!group.visible) { ov.style.opacity = 0; wov.style.opacity = 0; return; }
    const cy = camera.position.y, t = performance.now() * 1e-5;
    for (const p of planes) {
      const L = p.userData.L, k = p.userData.k, y = k ? L.y0 : L.y1;
      p.position.set(camera.position.x, y, camera.position.z);
      const d = Math.abs(cy - y), fade = Math.min(1, d / 5);            // 贴近平面时淡出, 避免穿帧闪烁
      p.material.opacity = L.op * (k ? .8 : 1) * (.15 + .85 * fade);
      const tx = p.material.map; tx.offset.set((camera.position.x / 600 + t * (1 + k * .6) * L.scale) % 1, (camera.position.z / 600 + t * .4) % 1);
    }
    const inL = S.layerAt(cy);
    ov.style.opacity = inL ? .55 : 0;
    const z = S.zone(playerY);
    wov.style.opacity = z === 'wind' ? Math.min(1, .45 + (playerY - S.WIND_Y) / 100) : z === 'warn' ? .12 : 0;
  };
})();
