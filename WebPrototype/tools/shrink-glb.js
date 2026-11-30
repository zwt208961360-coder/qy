// 构建期缩减 glb/vrm 体积: 把超过 maxSize 的 PNG 贴图下采样(盒式滤波), 缩略图(Thumbnail)换成 1x1, 然后重新打包 GLB。
// 依赖 pngjs(纯 JS, 轻量): npm install pngjs   (缺少时返回原始数据, 不影响构建)
let PNG = null; try { PNG = require('pngjs').PNG; } catch (e) { try { PNG = require(require('path').join(__dirname, '../../../node_modules/pngjs')).PNG; } catch (e2) { } }

function downscale(png, f) {            // 整数倍盒式下采样
  const w = png.width / f | 0, h = png.height / f | 0, out = new PNG({ width: w, height: h });
  const s = png.data, d = out.data, n = f * f;
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    let r = 0, g = 0, b = 0, a = 0;
    for (let j = 0; j < f; j++) for (let i = 0; i < f; i++) { const p = ((y * f + j) * png.width + x * f + i) * 4; const al = s[p + 3]; r += s[p] * al; g += s[p + 1] * al; b += s[p + 2] * al; a += al; }
    const o = (y * w + x) * 4; if (a > 0) { d[o] = r / a; d[o + 1] = g / a; d[o + 2] = b / a; } d[o + 3] = a / n;
  }
  return out;
}
module.exports = function shrinkGlb(buf, opt) {
  opt = Object.assign({ maxSize: 1024 }, opt);
  if (!PNG || buf.readUInt32LE(0) !== 0x46546c67) return buf;
  const jl = buf.readUInt32LE(12), json = JSON.parse(buf.slice(20, 20 + jl).toString('utf8'));
  const binStart = 20 + jl + 8, bin = buf.slice(binStart, binStart + buf.readUInt32LE(20 + jl));
  const replaced = new Map();   // bufferView -> Buffer
  (json.images || []).forEach(im => {
    if (im.bufferView == null || im.mimeType !== 'image/png') return;
    const bv = json.bufferViews[im.bufferView], d = bin.slice(bv.byteOffset || 0, (bv.byteOffset || 0) + bv.byteLength);
    try {
      if (/thumbnail/i.test(im.name || '')) { const t = new PNG({ width: 1, height: 1 }); replaced.set(im.bufferView, PNG.sync.write(t)); return; }
      const png = PNG.sync.read(d), m = Math.max(png.width, png.height);
      if (m <= opt.maxSize) return;
      const f = Math.round(m / opt.maxSize);
      replaced.set(im.bufferView, PNG.sync.write(downscale(png, f), { deflateLevel: 9 }));
    } catch (e) { console.warn('贴图缩小失败(保持原样):', im.name, e.message); }
  });
  if (!replaced.size) return buf;
  const parts = []; let off = 0;
  json.bufferViews.forEach((bv, i) => {
    const d = replaced.get(i) || bin.slice(bv.byteOffset || 0, (bv.byteOffset || 0) + bv.byteLength);
    const pad = (4 - off % 4) % 4; if (pad) { parts.push(Buffer.alloc(pad)); off += pad; }
    bv.byteOffset = off; bv.byteLength = d.length; parts.push(d); off += d.length;
  });
  const pad = (4 - off % 4) % 4; if (pad) { parts.push(Buffer.alloc(pad)); off += pad; }
  json.buffers[0].byteLength = off;
  let js = Buffer.from(JSON.stringify(json), 'utf8'); const jp = (4 - js.length % 4) % 4; js = Buffer.concat([js, Buffer.alloc(jp, 0x20)]);
  const body = Buffer.concat(parts), total = 12 + 8 + js.length + 8 + body.length, out = Buffer.alloc(total);
  out.writeUInt32LE(0x46546c67, 0); out.writeUInt32LE(2, 4); out.writeUInt32LE(total, 8);
  out.writeUInt32LE(js.length, 12); out.writeUInt32LE(0x4e4f534a, 16); js.copy(out, 20);
  const bo = 20 + js.length; out.writeUInt32LE(body.length, bo); out.writeUInt32LE(0x004e4942, bo + 4); body.copy(out, bo + 8);
  return out;
};
