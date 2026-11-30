/* VRM(VRoid) 人物接入
 * 做法: 手写骨架(rig.js)继续负责全部动作逻辑(走/跑/出招/举盾/腾空倾斜…), VRM 模型只做"跟随者":
 * 每帧读取手写骨架各关节的旋转, 换算成 VRM 骨骼的世界朝向并写入(对 T 字静止姿势、非单位静止旋转都适用)。
 * 模型数据来自 QY_ASSETS(打包时内嵌 base64), 不依赖网络/本地服务器, 直接双击即可运行。
 * 同一个模型只解析一次, 每次 QY.makeRigAuto 都用 SkeletonUtils.clone 得到独立实例(可多人同屏)。
 * 加载失败或没有模型文件(如 'senior'/'villain' 资源缺失)时自动退回手写人物。
 */
import { clone as cloneSkinned } from 'three/examples/jsm/utils/SkeletonUtils.js';
(function () {
'use strict';
const T = THREE, QY = window.QY = window.QY || {};
const b64ToBuf = s => { const bin = atob(s), u = new Uint8Array(bin.length); for (let i = 0; i < bin.length; i++) u[i] = bin.charCodeAt(i); return u.buffer; };
const HUMAN = ['hips', 'spine', 'chest', 'upperChest', 'neck', 'head', 'leftUpperArm', 'leftLowerArm', 'leftHand', 'rightUpperArm', 'rightLowerArm', 'rightHand',
  'leftUpperLeg', 'leftLowerLeg', 'leftFoot', 'rightUpperLeg', 'rightLowerLeg', 'rightFoot'];
const FING = ['Index', 'Middle', 'Ring', 'Little'], FJ = ['Proximal', 'Intermediate', 'Distal'];
const cache = {};
// 解析一次: 得到 { scene(原件, 不直接显示), idx: {骨骼名: 在 traverse 序列中的下标} }
function loadModel(name) {
  if (cache[name]) return cache[name];
  return cache[name] = new Promise(res => {
    const d = window.QY_ASSETS && window.QY_ASSETS[name]; if (!d || !window.GLTFLoader) { res(null); return; }
    try {
      new window.GLTFLoader().parse(b64ToBuf(d), '', async g => {
        try {
          const json = g.parser.json, hb = json.extensions && json.extensions.VRMC_vrm && json.extensions.VRMC_vrm.humanoid && json.extensions.VRMC_vrm.humanoid.humanBones;
          if (!hb) { console.warn('不是 VRM 1.0 人形模型, 跳过', name); res(null); return; }
          const order = []; g.scene.traverse(o => order.push(o));
          const idx = {};
          for (const k in hb) { const o = await g.parser.getDependency('node', hb[k].node); const i = order.indexOf(o); if (i >= 0) idx[k] = i; }
          res({ scene: g.scene, idx });
        } catch (e) { console.warn('VRM 解析失败', name, e); res(null); }
      }, e => { console.warn('VRM 加载失败', name, e); res(null); });
    } catch (e) { console.warn(e); res(null); }
  });
}
const AX = { x: new T.Vector3(1, 0, 0), y: new T.Vector3(0, 1, 0), z: new T.Vector3(0, 0, 1) };
const qa = (ax, a) => new T.Quaternion().setFromAxisAngle(AX[ax], a);
const HANG = 78 * Math.PI / 180;                       // 手臂自然下垂, 略外展 12°
const R_HANG_L = qa('z', -HANG), R_HANG_R = qa('z', HANG);   // 左臂(+x 侧) / 右臂(-x 侧)
// 可在控制台调的手型参数
const TUNE = QY.vrmTune = Object.assign({ spreadIdx: .25, spreadMid: -.25, thumbY: .5, thumbZ: 0, swordCurl: .02, otherCurl: .3 }, QY.vrmTune);

function buildFollower(model, proc, o) {
  const scene = cloneSkinned(model.scene), holder = new T.Group(); holder.add(scene);
  const order = []; scene.traverse(c => order.push(c));
  const get = k => model.idx[k] != null ? order[model.idx[k]] : null;
  scene.traverse(c => { if (c.isMesh || c.isSkinnedMesh) { c.frustumCulled = false; c.castShadow = true; c.receiveShadow = false; } });
  const B = {}; HUMAN.forEach(k => B[k] = get(k));
  if (!B.hips || !B.head || !B.leftUpperArm || !B.leftLowerArm || !B.leftHand || !B.rightHand) { console.warn('VRM 缺少关键骨骼'); return null; }
  const ps = o.scale || 1;
  // 缩放到统一身高并让脚落在原点(用骨骼求身高, 不受 T 姿势手臂宽度影响)
  scene.updateMatrixWorld(true);
  const box = new T.Box3().setFromObject(scene), h = box.max.y - box.min.y, s = (o.height || 1.72) * ps / Math.max(h, 1e-3);
  scene.scale.setScalar(s); scene.position.y = -box.min.y * s; scene.updateMatrixWorld(true);
  const rest = new Map(), _wq = new T.Quaternion();
  scene.traverse(c => { if (c === scene || c.isMesh || c.isSkinnedMesh) return; c.getWorldQuaternion(_wq); rest.set(c, { q: c.quaternion.clone(), wq: _wq.clone(), p: c.position.clone() }); });
  // 手: 挂锚点(飞剑从这里飞出); aR(+x 侧)对应 VRM 左手; 指尖锚点放在左手中指末端
  const mkAnchor = bone => { const a = new T.Object3D(); bone.add(a); return a; };
  const cuffR = mkAnchor(B.leftHand), cuffL = mkAnchor(B.rightHand), tipR = mkAnchor(B.leftHand);
  const mid3 = get('leftMiddleDistal');
  if (mid3) { tipR.removeFromParent(); mid3.add(tipR); const d = mid3.position.clone().applyQuaternion(mid3.quaternion.clone().invert()).normalize(); tipR.position.copy(d.multiplyScalar(.02 / Math.max(1e-6, 1))); }
  // 手指/拇指/发丝: 额外局部旋转(预先分配)
  const extras = new Map(), targets = new Map(), pool = [];
  const fingers = [];
  for (const side of ['left', 'right']) for (const f of FING) for (const j of FJ) { const bone = get(side + f + j); if (bone) { fingers.push({ bone, side, f, j, sign: side === 'left' ? -1 : 1, sword: side === 'left' }); extras.set(bone, new T.Quaternion()); } }
  const thumbs = []; for (const side of ['left', 'right']) for (const j of ['Metacarpal', 'Proximal', 'Distal']) { const b = get(side + 'Thumb' + j); if (b) { thumbs.push({ bone: b, side, j }); extras.set(b, new T.Quaternion()); } }
  const sec = []; scene.traverse(c => { if (/^J_Sec_Hair/.test(c.name) && rest.has(c)) { sec.push({ bone: c, ph: [...c.name].reduce((a, ch) => a + ch.charCodeAt(0), 0) % 628 / 100 }); extras.set(c, new T.Quaternion()); } });
  const tmp = new T.Quaternion(), chain = new T.Quaternion(), qs = new T.Quaternion(), qe = new T.Quaternion(), qth = new T.Quaternion(), qkn = new T.Quaternion(), qf = new T.Quaternion(), qg = new T.Quaternion();
  const getQ = d => pool[d] || (pool[d] = new T.Quaternion());
  const setTarget = (bone, q) => { let t = targets.get(bone); if (!t) targets.set(bone, t = new T.Quaternion()); t.copy(q); };
  const mulRest = (q, bone) => tmp.copy(q).multiply(rest.get(bone).wq);
  const mulHangRest = (q, hang, bone) => tmp.copy(q).multiply(hang).multiply(rest.get(bone).wq);
  function solve(node, parentW, depth) {
    for (let i = 0; i < node.children.length; i++) {
      const c = node.children[i], r = rest.get(c); if (!r) continue;
      const w = getQ(depth), t = targets.get(c);
      if (t) { c.quaternion.copy(parentW).invert().multiply(t); w.copy(t); }
      else { c.quaternion.copy(r.q); const ex = extras.get(c); if (ex) c.quaternion.multiply(ex); w.copy(parentW).multiply(c.quaternion); }
      solve(c, w, depth + 1);
    }
  }
  const idQ = new T.Quaternion(), P = proc.parts, restHipsPos = rest.get(B.hips).p.clone();
  holder.rotation.order = 'YXZ';
  let tt = Math.random() * 10;
  function apply(dt, st) {
    tt += dt;
    // —— 躯干 ——
    chain.copy(P.body.quaternion).multiply(P.torso.quaternion);
    setTarget(B.hips, mulRest(P.body.quaternion, B.hips));
    setTarget(B.chest, mulRest(chain, B.chest));
    tmp.copy(chain).multiply(P.head.quaternion); setTarget(B.head, tmp.multiply(rest.get(B.head).wq));
    // —— 手臂 / 腿: aR(+x)→左臂, aL(-x)→右臂 ——
    for (let n = 0; n < 2; n++) {
      const left = n === 0, side = left ? 'left' : 'right', arm = left ? P.aR : P.aL, hang = left ? R_HANG_L : R_HANG_R, leg = left ? P.lR : P.lL;
      qs.copy(chain).multiply(arm.sh.quaternion); qe.copy(qs).multiply(arm.el.quaternion);
      setTarget(B[side + 'UpperArm'], mulHangRest(qs, hang, B[side + 'UpperArm']));
      setTarget(B[side + 'LowerArm'], mulHangRest(qe, hang, B[side + 'LowerArm']));
      setTarget(B[side + 'Hand'], mulHangRest(qe, hang, B[side + 'Hand']));
      qth.copy(P.body.quaternion).multiply(leg.th.quaternion); qkn.copy(qth).multiply(leg.kn.quaternion);
      setTarget(B[side + 'UpperLeg'], mulRest(qth, B[side + 'UpperLeg']));
      setTarget(B[side + 'LowerLeg'], mulRest(qkn, B[side + 'LowerLeg']));
      if (B[side + 'Foot']) { tmp.copy(qkn).multiply(leg.ft.quaternion); setTarget(B[side + 'Foot'], tmp.multiply(rest.get(B[side + 'Foot']).wq)); }
    }
    // —— 手指: 左手(剑指手)食指中指并拢伸直, 其余收拢; 另一只手放松微曲 ——
    for (let i = 0; i < fingers.length; i++) {
      const fg = fingers[i], ring = fg.f === 'Ring' || fg.f === 'Little';
      const curl = fg.sword ? (ring ? (fg.j === 'Proximal' ? 1.35 : fg.j === 'Intermediate' ? 1.5 : .9) : TUNE.swordCurl + (fg.f === 'Middle' ? .03 : 0)) : (TUNE.otherCurl + (fg.f === 'Little' ? .15 : 0)) * (fg.j === 'Proximal' ? 1 : 1.2);
      const ex = extras.get(fg.bone); ex.setFromAxisAngle(AX.z, fg.sign * curl);
      if (fg.sword && fg.j === 'Proximal' && (fg.f === 'Index' || fg.f === 'Middle')) { qf.setFromAxisAngle(AX.y, fg.f === 'Index' ? TUNE.spreadIdx : TUNE.spreadMid); ex.multiply(qf); }
    }
    for (let i = 0; i < thumbs.length; i++) { const th = thumbs[i], k = th.side === 'left' ? 1 : -1; extras.get(th.bone).setFromAxisAngle(AX.y, k * (th.side === 'left' ? TUNE.thumbY : .15)); if (th.side === 'left' && TUNE.thumbZ) { qg.setFromAxisAngle(AX.z, TUNE.thumbZ); extras.get(th.bone).multiply(qg); } }
    // —— 发丝随动(简化弹簧): 静止时轻晃, 移动时向后飘 ——
    const sp = Math.min(1, (st.speed || 0) / 9);
    for (let i = 0; i < sec.length; i++) {
      const sc = sec[i], a = (Math.sin(tt * 1.7 + sc.ph) * (.035 + .05 * sp) + .12 * sp) * .5, b = Math.sin(tt * 1.3 + sc.ph * 1.7) * .04 * .5;
      const sa = Math.sin(a), ca = Math.cos(a), sb = Math.sin(b), cb = Math.cos(b);
      extras.get(sc.bone).set(sa * cb, -sa * sb, ca * sb, ca * cb);   // = Rx(2a)·Rz(2b)
    }
    // —— 髋部起伏 ——
    B.hips.position.set(restHipsPos.x, restHipsPos.y + (P.body.position.y - .92) * ps / s, restHipsPos.z);
    solve(scene, idQ, 0);
    // 倒地/倾斜: 跟随手写骨架的根节点
    holder.rotation.set(proc.root.rotation.x, 0, proc.root.rotation.z); holder.position.y = proc.root.position.y;
  }
  return { holder, apply, cuffR, cuffL, tipR, head: B.head, dispose() { holder.removeFromParent(); } };
}

// 带自动换装的人物: 先显示手写人物, VRM 加载完成后换成 VRM; 没有模型文件时一直用手写人物
QY.makeRigAuto = function (assetName, procOpts, vrmOpts) {
  const proc = QY.makeRig(procOpts), W = { root: new T.Group(), proc, vrm: null, active: proc };
  W.root.add(proc.root);
  Object.defineProperties(W, {
    tipR: { get: () => W.active.tipR }, cuffR: { get: () => W.active.cuffR }, cuffL: { get: () => W.active.cuffL }, head: { get: () => W.active.head },
    lean: { get: () => proc.lean },
  });
  W.update = function (dt, s) { proc.root.position.set(0, 0, 0); proc.update(dt, s); if (W.vrm) W.vrm.apply(dt, s); };
  const useVRM = /[?&]vrm=1/.test(location.search) || (function () { try { return localStorage.getItem('qy_vrm') === '1'; } catch (e) { return false; } })();   // 默认用手写人物(VRM 外观不满意); ?vrm=1 可切回
  if (assetName && useVRM) loadModel(assetName).then(m => {
    if (!m) return; const f = buildFollower(m, proc, Object.assign({ scale: (procOpts && procOpts.scale) || 1 }, vrmOpts));
    if (f) { W.vrm = f; W.active = f; proc.root.visible = false; W.root.add(f.holder); if (QY.style) QY.style.apply(f.holder, { kind: 'char' }); }
  });
  return W;
};
})();
