// 用法: set QY_DEBUG=--remote-debugging-port=9333 后运行 start_game.bat, 再 node tools/cdp-check.js [端口]
// 通过 DevTools 协议检查: 页面已加载、无脚本/跨域错误、VRM 已载入、窗口为独立应用窗口(非标签页)
const port = process.argv[2] || 9333;
(async () => {
  const list = await (await fetch(`http://127.0.0.1:${port}/json`)).json();
  const pg = list.find(t => t.type === 'page' && /index\.html/.test(t.url)); if (!pg) { console.log('没有找到游戏页面', list.map(t => t.url)); process.exit(1); }
  const ws = new WebSocket(pg.webSocketDebuggerUrl); let id = 0; const pend = {}, errs = [];
  const send = (method, params) => new Promise(r => { pend[++id] = r; ws.send(JSON.stringify({ id, method, params })); });
  ws.onmessage = m => { const d = JSON.parse(m.data); if (d.id && pend[d.id]) pend[d.id](d.result); else if (d.method === 'Runtime.exceptionThrown') errs.push(d.params.exceptionDetails.text + ' ' + (d.params.exceptionDetails.exception && d.params.exceptionDetails.exception.description)); else if (d.method === 'Runtime.consoleAPICalled' && d.params.type === 'error') errs.push(d.params.args.map(a => a.value || a.description).join(' ')); else if (d.method === 'Log.entryAdded' && d.params.entry.level === 'error') errs.push(d.params.entry.text + ' ' + d.params.entry.url); };
  await new Promise(r => ws.onopen = r); await send('Runtime.enable'); await send('Log.enable');
  const ev = async e => (await send('Runtime.evaluate', { expression: e, awaitPromise: true, returnByValue: true })).result.value;
  console.log('title:', await ev('document.title'), '| url:', await ev('location.href'));
  console.log('QY_ASSETS:', await ev('Object.keys(window.QY_ASSETS||{}).join()'), '| __g:', await ev('!!window.__g'));
  await ev(`document.getElementById('freeBtn').click(); new Promise(r=>setTimeout(r,5000))`);
  console.log('VRM 已载入:', await ev('!!(window.__g && __g.playerRig && __g.playerRig.vrm)'));
  const w = await send('Browser.getWindowForTarget', { targetId: pg.id }); console.log('window bounds:', JSON.stringify(w && w.bounds));
  console.log('innerSize', await ev('innerWidth+"x"+innerHeight'), 'outerSize', await ev('outerWidth+"x"+outerHeight'), '(独立应用窗口: 两者高度仅差标题栏)');
  console.log(errs.length ? '错误:\n' + errs.join('\n') : '无控制台/脚本错误'); ws.close(); process.exit(0);
})().catch(e => { console.error(e); process.exit(1); });
