"""Tiny numpy software rasteriser so previews work without Blender (soft wrap lighting, texture, z-buffer).
Approximates the in-game Qingyun/Char shader closely enough to iterate on shapes and colours."""
import math, zlib, struct
import numpy as np
from . import geom as G


def write_png(path, rgb):
    """rgb: float array [h, w, 3] in 0..1, row 0 = TOP."""
    h, w, _ = rgb.shape
    a = (np.clip(rgb, 0, 1) * 255 + .5).astype(np.uint8)
    raw = b''.join(b'\x00' + a[y].tobytes() for y in range(h))
    def chunk(t, d): return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    png = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 2, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 6)) + chunk(b'IEND', b'')
    with open(path, 'wb') as f: f.write(png)


def render(B, tex, path, yaw=0.0, size=(520, 760), focus=None, span=None, pitch=0.0):
    """tex: atlas float [S,S,3] (row 0 = v 0 i.e. bottom). yaw rotates the model (deg)."""
    W, H = size
    V = np.array(B.V, np.float64); N = np.array(B.normals(), np.float64)
    cy, sy = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    R = np.array([[cy, -sy, 0], [sy, cy, 0], [0, 0, 1]])
    cp, sp = math.cos(math.radians(pitch)), math.sin(math.radians(pitch))
    Rp = np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]])
    R = Rp @ R
    V = V @ R.T; N = N @ R.T
    if focus is None: focus = (0, 0, .95)
    if span is None: span = 2.0
    sc = H / span
    sx = (V[:, 0] - focus[0]) * sc + W / 2
    sy_ = H / 2 - (V[:, 2] - focus[2]) * sc
    depth = V[:, 1]                       # camera looks along +Y (model faces -Y)
    zb = np.full((H, W), 1e9); img = np.zeros((H, W, 3))
    bg = np.linspace(.78, .62, H)[:, None, None] * np.array([.86, .9, .95])[None, None, :]
    img[:] = bg
    L = G.norm((-.45, -.75, .55)); L2 = G.norm((.6, .3, .2))
    cols = []
    S = tex.shape[0]
    roles = B.roles
    from .builder import MTYPE
    for fi, tri, uvs in B.tris():
        i0, i1, i2 = tri
        xs = np.array([sx[i0], sx[i1], sx[i2]]); ys = np.array([sy_[i0], sy_[i1], sy_[i2]])
        x0, x1 = int(max(0, math.floor(xs.min()))), int(min(W - 1, math.ceil(xs.max())))
        y0, y1 = int(max(0, math.floor(ys.min()))), int(min(H - 1, math.ceil(ys.max())))
        if x1 < x0 or y1 < y0: continue
        den = (ys[1] - ys[2]) * (xs[0] - xs[2]) + (xs[2] - xs[1]) * (ys[0] - ys[2])
        if abs(den) < 1e-9: continue
        px, py = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
        a = ((ys[1] - ys[2]) * (px - xs[2]) + (xs[2] - xs[1]) * (py - ys[2])) / den
        b = ((ys[2] - ys[0]) * (px - xs[2]) + (xs[0] - xs[2]) * (py - ys[2])) / den
        c = 1 - a - b
        m = (a >= -1e-4) & (b >= -1e-4) & (c >= -1e-4)
        if not m.any(): continue
        z = a * depth[i0] + b * depth[i1] + c * depth[i2]
        sub = zb[y0:y1 + 1, x0:x1 + 1]
        m &= z < sub
        if not m.any(): continue
        n = a[..., None] * N[i0] + b[..., None] * N[i1] + c[..., None] * N[i2]
        n /= np.linalg.norm(n, axis=-1, keepdims=True) + 1e-9
        flip = n[..., 1] > 0          # back faces (double sided): flip toward camera
        n[flip] *= -1
        u = a * uvs[0][0] + b * uvs[1][0] + c * uvs[2][0]; v = a * uvs[0][1] + b * uvs[1][1] + c * uvs[2][1]
        tu = (np.mod(u, 1) * (S - 1)).astype(int); tv = (np.clip(v, 0, 1) * (S - 1)).astype(int)
        tc = tex[tv, tu]
        role = roles[B.FR[fi]]; base = np.array(role[1])
        shd = a * B.S[i0] + b * B.S[i1] + c * B.S[i2]
        col = tc * base[None, None, :] * shd[..., None]
        mt = role[2]
        wrap = .5 if mt == 'skin' else .3
        nl = np.clip(((n @ np.array(L)) + wrap) / (1 + wrap), 0, 1)
        nl2 = np.clip(n @ np.array(L2), 0, 1)
        lit = col * (.28 + .85 * nl[..., None]) + col * nl2[..., None] * .18
        lit += np.array([.18, .22, .28]) * (1 - np.abs(n[..., 1]))[..., None] ** 3 * .5
        if mt == 'skin': lit = lit * np.array([1.02, 1.0, .98])
        sub_img = img[y0:y1 + 1, x0:x1 + 1]
        sub_img[m] = lit[m]; sub[m] = z[m]
    if path: write_png(path, img)
    return img
