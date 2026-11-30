/* 开发者面板: 按 F2 开关。数值(境界/法宝/功法位/杂项)实时修改; 台词(剧情+战斗喊话)编辑/试听; 运行时调试。
 * 修改保存在浏览器 localStorage(键 qy_dev_tune / qy_dev_lines), 下次打开自动套用; 可导出/导入 JSON。 */
(function () {
  const QY = window.QY, T = QY.tune; if (!T) return;
  const $ = (t, p = {}, kids = []) => { const e = Object.assign(document.createElement(t), p); for (const k of [].concat(kids)) e.append(k); return e; };
  const LS = { get(k) { try { return JSON.parse(localStorage.getItem(k) || 'null'); } catch (e) { return null; } }, set(k, v) { try { localStorage.setItem(k, JSON.stringify(v)); } catch (e) {} } };
  const GROUPS = Object.assign({ REALMS: T.REALMS, STAGES: T.STAGES, FABAO: T.FABAO, SLOTS: T.SLOTS, MISC: T.MISC }, T.SKY ? { SKY: T.SKY } : {});
  const DEF = JSON.parse(JSON.stringify(GROUPS));
  const flat = (o, p = '', out = {}) => { for (const k in o) { const v = o[k], q = p ? p + '.' + k : k; if (typeof v === 'number') out[q] = v; else if (v && typeof v === 'object') flat(v, q, out); } return out; };
  const setPath = (path, v) => { const ks = path.split('.'); let o = GROUPS; for (let i = 0; i < ks.length - 1; i++) { o = o[ks[i]]; if (!o) return; } o[ks[ks.length - 1]] = v; };
  const getPath = (path, root = GROUPS) => path.split('.').reduce((o, k) => o && o[k], root);
  let tune = LS.get('qy_dev_tune') || {};
  const applyTune = () => { for (const p in tune) setPath(p, tune[p]); T.apply(); };
  applyTune();

  /* ---------- 台词: 原地修改数组(游戏里的剧情数组是同一批对象) ---------- */
  const LINES = { story1: T.L1, story2: T.L2 };
  const origLines = JSON.stringify(LINES);
  function fill(obj, k, arr) { if (!obj[k]) obj[k] = []; const d = obj[k]; d.length = 0; for (const l of arr) d.push([l[0], l[1]]); }
  const saved = LS.get('qy_dev_lines');
  if (saved) for (const f in saved) { const dst = LINES[f]; if (!dst) continue; for (const k in saved[f]) { if (k === 'barks') { dst.barks = dst.barks || {}; for (const b in saved[f].barks) fill(dst.barks, b, saved[f].barks[b]); } else if (Array.isArray(saved[f][k])) fill(dst, k, saved[f][k]); } }
  const saveLines = () => LS.set('qy_dev_lines', JSON.parse(JSON.stringify(LINES)));

  /* ---------- UI ---------- */
  const css = $('style', { textContent: `
#devpanel{position:fixed;top:0;right:0;width:430px;height:100%;background:rgba(12,16,24,.94);color:#dfe6ee;font:12px/1.5 system-ui,'Microsoft YaHei',sans-serif;z-index:99999;display:none;flex-direction:column;border-left:1px solid #34506a}
#devpanel *{box-sizing:border-box}
#devpanel .bar{display:flex;gap:4px;padding:6px;background:#0a0e15;align-items:center}
#devpanel .bar b{flex:1;color:#e8c97a}
#devpanel button{background:#24384c;color:#dfe6ee;border:1px solid #3f5d78;border-radius:3px;padding:3px 8px;cursor:pointer;font:inherit}
#devpanel button:hover{background:#34506a}#devpanel button.on{background:#3a6a8f}
#devpanel .body{flex:1;overflow:auto;padding:6px 8px}
#devpanel input,#devpanel textarea,#devpanel select{background:#0d141d;color:#dfe6ee;border:1px solid #34506a;border-radius:3px;font:inherit;padding:2px 4px}
#devpanel .row{display:flex;align-items:center;gap:6px;margin:2px 0;flex-wrap:wrap}
#devpanel .row label{flex:1;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
#devpanel .row input[type=number]{width:90px}
#devpanel .row.chg label{color:#ffd36a}
#devpanel h4{margin:10px 0 4px;color:#8fc4e8;border-bottom:1px solid #26384a}
#devpanel .line{display:flex;gap:4px;margin:2px 0}
#devpanel .line input.who{width:64px}#devpanel .line input.tx{flex:1}
#devpanel small{color:#8aa}` });
  const panel = $('div', { id: 'devpanel' });
  const body = $('div', { className: 'body' });
  const tabs = {}; let curTab = 'tune';
  const bar = $('div', { className: 'bar' }, [$('b', { textContent: '开发面板 (F2)' })]);
  for (const [k, n] of [['tune', '数值'], ['lines', '台词'], ['cheat', '调试']]) { const b = $('button', { textContent: n, onclick: () => { curTab = k; render(); } }); tabs[k] = b; bar.append(b); }
  bar.append($('button', { textContent: '×', onclick: () => toggle(false) }));
  panel.append(bar, body); document.head.append(css); document.body.append(panel);

  function toggle(on) {
    on = on === undefined ? panel.style.display !== 'flex' : on; panel.style.display = on ? 'flex' : 'none';
    if (on) { try { document.exitPointerLock(); } catch (e) {} render(); }
  }
  addEventListener('keydown', e => { if (e.code === 'F2') { e.preventDefault(); toggle(); } }, true);

  const download = (name, obj) => { const a = $('a', { href: URL.createObjectURL(new Blob([JSON.stringify(obj, null, 2)], { type: 'application/json' })), download: name }); a.click(); setTimeout(() => URL.revokeObjectURL(a.href), 2000); };
  const pickFile = cb => { const i = $('input', { type: 'file', accept: '.json', onchange: () => { const f = i.files[0]; if (!f) return; f.text().then(t => { try { cb(JSON.parse(t)); } catch (e) { alert('JSON 解析失败: ' + e.message); } }); } }); i.click(); };

  function render() {
    for (const k in tabs) tabs[k].className = k === curTab ? 'on' : '';
    body.textContent = '';
    ({ tune: renderTune, lines: renderLines, cheat: renderCheat })[curTab]();
  }

  function renderTune() {
    const q = $('input', { placeholder: '过滤, 如 sword / hp', style: 'width:100%;margin-bottom:4px' });
    const list = $('div');
    const tools = $('div', { className: 'row' }, [
      $('button', { textContent: '导出', onclick: () => download('tune.json', tune) }),
      $('button', { textContent: '导入', onclick: () => pickFile(o => { for (const p in tune) setPath(p, getPath(p, DEF)); tune = o; LS.set('qy_dev_tune', tune); applyTune(); render(); }) }),
      $('button', { textContent: '全部恢复', onclick: () => { for (const p in tune) setPath(p, getPath(p, DEF)); tune = {}; LS.set('qy_dev_tune', tune); T.apply(); render(); } }),
      $('small', { textContent: '改动自动保存在本机' })]);
    const draw = () => {
      list.textContent = ''; const f = q.value.trim().toLowerCase(); let last = '';
      const cur = flat(GROUPS);
      for (const p in cur) {
        if (f && !p.toLowerCase().includes(f)) continue;
        const g = p.split('.').slice(0, 2).join('.'); if (g !== last) { list.append($('h4', { textContent: g })); last = g; }
        const def = getPath(p, DEF), changed = cur[p] !== def;
        const inp = $('input', { type: 'number', step: 'any', value: cur[p], onchange: () => {
          const v = parseFloat(inp.value); if (isNaN(v)) return; setPath(p, v);
          if (v === def) delete tune[p]; else tune[p] = v; LS.set('qy_dev_tune', tune); T.apply(); row.className = 'row' + (v !== def ? ' chg' : ''); } });
        const row = $('div', { className: 'row' + (changed ? ' chg' : '') }, [$('label', { textContent: p.split('.').slice(2).join('.') || p, title: p + '  默认 ' + def }), inp,
          $('button', { textContent: '↺', title: '恢复默认', onclick: () => { setPath(p, def); delete tune[p]; LS.set('qy_dev_tune', tune); T.apply(); draw(); } })]);
        list.append(row);
      }
    };
    q.oninput = draw;
    body.append(tools, q, list, $('small', { textContent: 'REALMS 下标: 0凡人 1筑基 2结丹 3元婴 4阳神。已有角色立刻按新数值重算(气血按比例保留)。' })); draw();
  }

  function renderLines() {
    const files = Object.keys(LINES), sel = $('select', {}, files.map(f => $('option', { value: f, textContent: f })));
    const list = $('div');
    const tools = $('div', { className: 'row' }, [sel,
      $('button', { textContent: '导出', onclick: () => download(sel.value + '_lines.json', LINES[sel.value]) }),
      $('button', { textContent: '导入', onclick: () => pickFile(o => { const d = LINES[sel.value]; for (const k in o) { if (k === 'barks') { d.barks = d.barks || {}; for (const b in o.barks) fill(d.barks, b, o.barks[b]); } else if (Array.isArray(o[k])) fill(d, k, o[k]); } saveLines(); draw(); }) }),
      $('button', { textContent: '全部恢复', onclick: () => { const o = JSON.parse(origLines); for (const f in o) { const d = LINES[f]; for (const k in o[f]) { if (k === 'barks') { d.barks = d.barks || {}; for (const b in o[f].barks) fill(d.barks, b, o[f].barks[b]); } else if (Array.isArray(o[f][k])) fill(d, k, o[f][k]); } } LS.set('qy_dev_lines', null); draw(); } })]);
    sel.onchange = () => draw();
    function section(title, arr) {
      const wrap = $('div', {}, [$('h4', { textContent: title })]), rows = $('div');
      const redraw = () => { rows.textContent = ''; arr.forEach((l, i) => rows.append(row(l, i))); };
      const row = (l, i) => $('div', { className: 'line' }, [
        $('input', { className: 'who', value: l[0], placeholder: '说话人', oninput: ev => { l[0] = ev.target.value; saveLines(); } }),
        $('input', { className: 'tx', value: l[1], oninput: ev => { l[1] = ev.target.value; saveLines(); } }),
        $('button', { textContent: '▶', title: '显示并试听(没有预生成配音则只显示)', onclick: () => T.bark(l[0] || '', l[1], true) }),
        $('button', { textContent: '×', onclick: () => { arr.splice(i, 1); saveLines(); redraw(); } })]);
      wrap.append(rows, $('button', { textContent: '+ 一句', onclick: () => { arr.push([arr.length ? arr[arr.length - 1][0] : '', '']); saveLines(); redraw(); } })); redraw(); return wrap;
    }
    function draw() {
      list.textContent = ''; const d = LINES[sel.value];
      for (const k in d) if (k !== 'barks' && Array.isArray(d[k])) list.append(section(k, d[k]));
      for (const b in d.barks || {}) list.append(section('barks.' + b, d.barks[b]));
    }
    body.append(tools, $('small', { textContent: '改台词立即生效并保存在本机。新台词没有预生成配音: 定稿后导出 JSON 放回 src 再运行 python tools/gen_voice.py。' }), list); draw();
  }

  function renderCheat() {
    const P = T.P, g = window.__g, btn = (t, f) => $('button', { textContent: t, onclick: () => { f(); render(); } });
    body.append(
      $('h4', { textContent: '主角' }),
      $('div', { className: 'row' }, [btn('回满气血法力', () => T.refill()), btn('无敌: ' + (T.god ? '开' : '关'), () => { T.god = !T.god; })]),
      $('div', { className: 'row' }, ['凡人', '筑基', '结丹', '元婴', '阳神'].map((n, i) => btn(n, () => T.setRealm(i, P.stage)))),
      $('div', { className: 'row' }, ['初期', '中期', '后期', '圆满'].map((n, i) => btn(n, () => T.setRealm(P.realm, i)))),
      $('h4', { textContent: '画风' }),
      $('div', { className: 'row' }, [btn('风格(F4): ' + (QY.style && QY.style.on ? '开' : '关'), () => QY.style && QY.style.enable(!QY.style.on)), btn('描边/暗角等级: ' + (QY.style ? QY.style.q : '-'), () => QY.style && QY.style.setQuality((QY.style.q + 1) % 3))]),
      $('h4', { textContent: '场景/战斗' }),
      $('div', { className: 'row' }, [btn('加载广场', () => g.loadScene('plaza')), btn('加载云海', () => g.loadScene('cloud'))]),
      $('div', { className: 'row' }, [btn('第二章(云海群战)', () => g.startChapter2())]),
      $('small', { textContent: '演武场里 O 键开群战、U 键切场景。' }));
  }
})();
