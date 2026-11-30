// 打包: node build.js  →  dist/ (可直接发给别人: 双击 start_game.bat 或 index.html, 不需要服务器/Python/联网) + dist.zip
const esbuild = require('esbuild'), fs = require('fs'), path = require('path');
const dist = path.join(__dirname, 'dist');
fs.mkdirSync(dist, { recursive: true }); for (const f of fs.readdirSync(dist)) fs.rmSync(path.join(dist, f), { recursive: true, force: true });
esbuild.buildSync({ entryPoints: ['src/main.js'], bundle: true, format: 'iife', outfile: 'dist/game.js', minify: true, target: ['es2020'], logLevel: 'info' });
// 内嵌模型(base64): 这样从 file:// 打开也能加载, 不触发浏览器的本地文件读取限制; 构建期把 >1024 的贴图缩小并去掉缩略图
const shrink = require('./tools/shrink-glb.js');
let out = 'window.QY_ASSETS = window.QY_ASSETS || {};\n';
const adir = path.join(__dirname, 'assets');
if (fs.existsSync(adir)) for (const f of fs.readdirSync(adir)) if (/\.(vrm|glb)$/i.test(f)) {
  const src = fs.readFileSync(path.join(adir, f)), small = shrink(src, { maxSize: 1024 });
  console.log(`模型 ${f}: ${(src.length / 1048576).toFixed(1)}MB -> ${(small.length / 1048576).toFixed(1)}MB`);
  out += `QY_ASSETS[${JSON.stringify(path.basename(f, path.extname(f)))}]="${small.toString('base64')}";\n`;
}
fs.writeFileSync(path.join(dist, 'assets.js'), out);
// 语音等静态文件
for (const d of ['audio']) { const s = path.join(__dirname, d), t = path.join(dist, d); if (fs.existsSync(s)) { fs.mkdirSync(t, { recursive: true }); for (const f of fs.readdirSync(s)) fs.copyFileSync(path.join(s, f), path.join(t, f)); } }
fs.copyFileSync(path.join(__dirname, 'index.html'), path.join(dist, 'index.html'));
// 批处理必须 CRLF
for (const f of ['start_game.bat', 'start_game_fullscreen.bat', 'start_game_kiosk.bat']) { const p = path.join(__dirname, f); if (fs.existsSync(p)) fs.writeFileSync(path.join(dist, f), fs.readFileSync(p, 'utf8').replace(/\r?\n/g, '\r\n')); }
if (fs.existsSync(path.join(__dirname, 'DIST_README.txt'))) fs.writeFileSync(path.join(dist, '玩前必读.txt'), '\uFEFF' + fs.readFileSync(path.join(__dirname, 'DIST_README.txt'), 'utf8').replace(/^\uFEFF/, '').replace(/\r?\n/g, '\r\n'));
let total = 0; for (const f of fs.readdirSync(dist, { recursive: true })) { const p = path.join(dist, f); if (fs.statSync(p).isFile()) total += fs.statSync(p).size; }
const n = require('./tools/zip.js')(dist, path.join(__dirname, 'dist.zip'));
console.log(`完成: dist/ ${(total / 1048576).toFixed(1)}MB; dist.zip ${(fs.statSync(path.join(__dirname, 'dist.zip')).size / 1048576).toFixed(1)}MB (${n} 个文件)`);
