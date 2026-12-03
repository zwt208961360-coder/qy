"""Per-character 1024x1024 texture atlas painted with numpy (no image assets needed).

Layout (v up, rows tile horizontally because the texture wraps):
  u 0-.5,  v .5-1   : face (front projection of the head, see FACE_* below)
  u .5-1,  v .5-1   : plain white (everything else samples WHITE_UV)
  v .26-.49  full   : hair strands (u tiles)
  v .135-.24 full   : trim band embroidery (cloud scrolls), u tiles
  v .01-.12  full   : soft cloth weave, u tiles
"""
import math
import numpy as np

S = 1024
WHITE_UV = (0.80, 0.80)
FACE_W = 0.085                     # head-local half width covered by the face square
FACE_Z0, FACE_Z1 = -0.135, 0.115   # head-local z range
HAIR_V = (0.27, 0.48)
TRIM_V = (0.14, 0.235)
WEAVE_V = (0.02, 0.11)
TINT = (0.53, 0.97, 0.53, 0.66)    # u0, u1, v0, v1 of the hand-skin tint block (inside the white region, away from WHITE_UV)


def tint_uv(warm, back):
    """warm 0..1 (knuckles/tips redder), back 0 palm .. 1 back of hand (slightly darker)."""
    w = min(max(warm, 0), 1); b = min(max(back, 0), 1)
    return (TINT[0] + .01 + (TINT[1] - TINT[0] - .02) * w, TINT[2] + .01 + (TINT[3] - TINT[2] - .02) * b)


def face_uv(x, z):
    """head-local (x right=char left, z up) -> atlas uv, clamped inside the face square."""
    u = (min(max(x, -FACE_W), FACE_W) + FACE_W) / (2 * FACE_W) * .5
    v = .5 + (min(max(z, FACE_Z0), FACE_Z1) - FACE_Z0) / (FACE_Z1 - FACE_Z0) * .5
    return (min(max(u, .004), .492), min(max(v, .508), .996))


def hair_uv(u, t):
    """u: across strands (any value, tiles), t: 0 root .. 1 tip."""
    return (u, HAIR_V[0] + (HAIR_V[1] - HAIR_V[0]) * min(max(t, 0), 1))


def trim_uv(u, t):
    return (u, TRIM_V[0] + (TRIM_V[1] - TRIM_V[0]) * min(max(t, 0), 1))


def weave_uv(u, t):
    return (u, WEAVE_V[0] + (WEAVE_V[1] - WEAVE_V[0]) * min(max(t, 0), 1))


class Canvas:
    def __init__(self):
        self.img = np.ones((S, S, 3), np.float32)

    # ------------------------------------------------------------ face space helpers
    def face_grid(self):
        n = S // 2
        u = (np.arange(n) + .5) / n; v = (np.arange(n) + .5) / n
        X = -FACE_W + u * 2 * FACE_W; Z = FACE_Z0 + v * (FACE_Z1 - FACE_Z0)
        return np.meshgrid(X, Z)          # arrays [row(z), col(x)]

    def face_view(self):
        return self.img[S // 2:, :S // 2]

    @staticmethod
    def blend(dst, mask, col, a=1.0):
        m = np.clip(mask * a, 0, 1)[..., None]
        dst[...] = dst * (1 - m) + np.array(col, np.float32)[None, None, :] * m

    @staticmethod
    def stroke_mask(X, Z, pts, widths, soft=0.0006):
        m = np.zeros_like(X)
        for i in range(len(pts) - 1):
            ax, az = pts[i]; bx, bz = pts[i + 1]; w0, w1 = widths[i], widths[i + 1]
            dx, dz = bx - ax, bz - az; L2 = dx * dx + dz * dz + 1e-12
            t = np.clip(((X - ax) * dx + (Z - az) * dz) / L2, 0, 1)
            d = np.hypot(X - (ax + t * dx), Z - (az + t * dz)); w = (w0 + (w1 - w0) * t) * .5
            m = np.maximum(m, np.clip((w - d) / soft + .5, 0, 1))
        return m

    @staticmethod
    def ellipse(X, Z, cx, cz, rx, rz, soft=.3):
        d = np.sqrt(((X - cx) / rx) ** 2 + ((Z - cz) / rz) ** 2)
        return np.clip((1 - d) / soft, 0, 1)

    # ------------------------------------------------------------ face
    def paint_face(self, skin, sex='m', brow='sword', lips=None, age=0.0, eye_col=(.2, .13, .09), makeup=0.0, bald=False):
        X, Z = self.face_grid(); F = self.face_view()
        F[...] = np.array(skin, np.float32)
        sk = np.array(skin, np.float32)
        shade = sk * np.array([.86, .78, .78]); warm = sk * np.array([1.0, .86, .84])
        # soft modelling: temples, under-cheekbone, jaw, eye sockets (geometry does most of it)
        for sx in (-1, 1):
            self.blend(F, self.ellipse(X, Z, sx * .062, .03, .03, .05, 1.0), shade, .22)
            self.blend(F, self.ellipse(X, Z, sx * .05, -.045, .022, .03, 1.0), shade, .14)
            self.blend(F, self.ellipse(X, Z, sx * .03, .003, .022, .012, 1.0), sk * np.array([.88, .8, .8]), .25)   # under-eye/socket
            self.blend(F, self.ellipse(X, Z, sx * .042, -.018, .02, .015, 1.0), warm, .25 + makeup * .45)          # cheek warmth
        self.blend(F, self.ellipse(X, Z, 0, -.072, .03, .016, 1.0), warm, .25)                                      # chin
        # 立体感: 眼窝上缘阴影、鼻侧阴影、颧骨高光、下颌线、额/鼻梁高光(克制, 不上妆感)
        hi = np.minimum(sk * 1.07, 1)
        for sx in (-1, 1):
            self.blend(F, self.ellipse(X, Z, sx * .031, .0185, .017, .0065, 1.0), sk * np.array([.8, .72, .72]), .32)      # upper orbit
            self.blend(F, self.ellipse(X, Z, sx * .016, .006, .006, .012, 1.0), sk * np.array([.8, .72, .72]), .3)          # inner corner / nose root
            self.blend(F, self.stroke_mask(X, Z, [(sx * .0125, .0), (sx * .0135, -.02), (sx * .016, -.033)], [.003, .0035, .004], .003), sk * .78, .3)   # nose side
            self.blend(F, self.ellipse(X, Z, sx * .047, -.004, .014, .008, 1.0), hi, .35)                                     # cheekbone light
            self.blend(F, self.ellipse(X, Z, sx * .062, -.07, .02, .03, 1.0), shade, .3 if sex == 'm' else .18)            # jaw side
            self.blend(F, self.ellipse(X, Z, sx * .025, -.098, .03, .012, 1.0), shade, .22)                                  # under jaw
        self.blend(F, self.stroke_mask(X, Z, [(0, .016), (0, -.005), (0, -.026)], [.0028, .0024, .003], .002), hi, .45)    # nose bridge light
        self.blend(F, self.ellipse(X, Z, 0, .06, .03, .03, 1.0), hi, .25)                                                    # forehead light
        self.blend(F, self.ellipse(X, Z, 0, -.044, .006, .0045, 1.0), sk * .8, .3)                                           # under-nose shadow
        dark = (.07, .055, .055)
        for sx in (-1, 1):
            ex, ez = sx * .031, .010
            hw = .0138 if sex == 'm' else .0145
            hu, hl = (.0058, .0040) if sex == 'm' else (.0066, .0044)
            # almond: param s across the eye (0 inner, 1 outer); outer corner lifted
            s = np.clip((X * sx - (ex * sx - hw)) / (2 * hw), 0, 1)
            lift = .0022 * s
            up = ez + lift + hu * np.sin(np.pi * s ** .9) ** .8
            lo = ez + lift * .6 - hl * np.sin(np.pi * s ** 1.1) ** .9
            inside = ((X * sx > ex * sx - hw) & (X * sx < ex * sx + hw)).astype(np.float32)
            em = inside * np.clip((up - Z) / .0006, 0, 1) * np.clip((Z - lo) / .0006, 0, 1)
            self.blend(F, em, (.8, .77, .74))
            # iris + pupil (clipped by lids)
            ic = (ex + sx * .0006, ez + .0012)
            ir = self.ellipse(X, Z, ic[0], ic[1], .006, .0062, .12) * em
            iris = np.array(eye_col, np.float32)
            self.blend(F, ir, iris)
            self.blend(F, self.ellipse(X, Z, ic[0], ic[1] - .0022, .0036, .0028, 1.0) * em, iris * 1.9, .5)        # lit lower iris
            self.blend(F, self.ellipse(X, Z, ic[0], ic[1], .0023, .0024, .2) * em, (.03, .02, .02))
            self.blend(F, (1 - self.ellipse(X, Z, ic[0], ic[1], .0056, .0058, .25)) * ir, (.05, .035, .03), .7)  # limbal ring
            self.blend(F, self.ellipse(X, Z, ic[0] - sx * .0018, ic[1] + .0022, .0011, .0011, .3) * em, (1, 1, 1), .9)
            self.blend(F, np.clip((up - Z) / .0016, 0, 1) * np.clip((Z - (up - .0026)) / .0005, 0, 1) * em, (.3, .25, .25), .55)   # lid shadow on eyeball
            # upper lash line with a small wing
            xs = np.linspace(ex - sx * hw * .98, ex + sx * hw * 1.0, 14)
            pts = []; ws = []
            for k, xx in enumerate(xs):
                ss = k / (len(xs) - 1); pts.append((xx, ez + .0022 * ss + hu * math.sin(math.pi * ss ** .9) ** .8 + .0003)); ws.append(.0014 + .0019 * ss ** 1.2)
            wing = (ex + sx * (hw + .0032), ez + .0022 + .0024 if sex == 'f' else ez + .0022 + .0012)
            pts.append(wing); ws.append(.0003)
            self.blend(F, self.stroke_mask(X, Z, pts, ws, .0004), dark, .95)
            # double-lid crease
            cp = [(x0, z0 + .0034 + .0004 * k / 13) for k, (x0, z0) in enumerate(pts[1:13])]
            self.blend(F, self.stroke_mask(X, Z, cp, [.0005] * len(cp), .0005), sk * .72, .55)
            # lower lid
            lp = []
            for k in range(10):
                ss = .15 + .8 * k / 9; xx = ex - sx * hw + sx * 2 * hw * ss
                lp.append((xx, ez + .0013 * ss - hl * math.sin(math.pi * ss ** 1.1) ** .9 - .0004))
            self.blend(F, self.stroke_mask(X, Z, lp, [.0004] * 10, .0004), sk * .62, .5)
            # brows
            if not bald or True:
                bc = (.1, .08, .075) if age < .5 else (.62, .6, .58)
                if brow == 'sword':
                    bp = [(sx * .010, .0225), (sx * .02, .0262), (sx * .032, .0298), (sx * .044, .0305), (sx * .053, .0272)]
                    bw = [.0042, .0046, .0038, .0026, .0009]
                elif brow == 'willow':
                    bp = [(sx * .011, .0235), (sx * .021, .0272), (sx * .033, .0292), (sx * .044, .0286), (sx * .052, .0258)]
                    bw = [.0024, .0026, .0022, .0015, .0005]
                else:  # 'thick' / elder long brows
                    bp = [(sx * .010, .022), (sx * .022, .027), (sx * .035, .028), (sx * .048, .024), (sx * .06, .012)]
                    bw = [.0046, .005, .0045, .0034, .0012]
                m = self.stroke_mask(X, Z, bp, bw, .0005)
                hairy = .7 + .3 * np.clip(np.sin(X * 4200 * sx + Z * 2600) * 1.4, -1, 1)       # 眉毛逐根走向
                self.blend(F, self.stroke_mask(X, Z, bp, [w * 1.5 for w in bw], .0015), sk * .82, .35)   # soft brow shadow
                self.blend(F, m * hairy, bc, .97)
        # nose
        for sx in (-1, 1):
            self.blend(F, self.stroke_mask(X, Z, [(sx * .0085, .004), (sx * .0092, -.02), (sx * .011, -.034)], [.004, .005, .006], .003), sk * .8, .25)
            self.blend(F, self.ellipse(X, Z, sx * .0066, -.0405, .0028, .0015, .5), sk * .45, .75)
            self.blend(F, self.ellipse(X, Z, sx * .0105, -.037, .0035, .004, 1.0), sk * .82, .35)
        self.blend(F, self.ellipse(X, Z, 0, -.033, .004, .003, 1.0), np.minimum(sk * 1.08, 1), .5)
        self.blend(F, self.ellipse(X, Z, 0, -.046, .0035, .0035, 1.0), sk * .86, .35)           # philtrum
        # lips
        lc = np.array(lips if lips else ((.72, .48, .44) if sex == 'm' else (.78, .4, .4)), np.float32)
        mw = .0205 if sex == 'm' else .0185; mz = -.0575
        s = np.clip((X + mw) / (2 * mw), 0, 1)
        up_t = mz + (.0042 if sex == 'm' else .005) * np.sin(np.pi * s) ** .7 - .0011 * np.exp(-((X) / .0035) ** 2)
        lo_t = mz - (.0048 if sex == 'm' else .0058) * np.sin(np.pi * s) ** .8
        inside = (np.abs(X) < mw).astype(np.float32)
        lipm = inside * np.clip((up_t - Z) / .0008, 0, 1) * np.clip((Z - lo_t) / .0008, 0, 1)
        self.blend(F, lipm, lc, .7 if sex == 'm' else .9)
        self.blend(F, lipm * self.ellipse(X, Z, 0, mz - .0025, .009, .0018, 1.0), np.minimum(lc * 1.25, 1), .35)
        self.blend(F, self.stroke_mask(X, Z, [(-mw, mz + .0003), (-mw * .5, mz - .0002), (0, mz + .0001), (mw * .5, mz - .0002), (mw, mz + .0003)], [.0006, .0009, .001, .0009, .0006], .0005), lc * .45, .85)
        self.blend(F, self.ellipse(X, Z, 0, mz - .011, .012, .0035, 1.0), sk * .86, .3)         # under-lip shadow
        if age > .5:      # elder wrinkles: nasolabial + forehead
            for sx in (-1, 1):
                self.blend(F, self.stroke_mask(X, Z, [(sx * .013, -.036), (sx * .021, -.05), (sx * .025, -.064)], [.0008, .001, .0006], .001), sk * .7, .6)
                self.blend(F, self.stroke_mask(X, Z, [(sx * .046, .006), (sx * .052, .0)], [.0005, .0004], .0006), sk * .7, .5)
            for k in range(3):
                zz = .047 + k * .007
                self.blend(F, self.stroke_mask(X, Z, [(-.035, zz), (0, zz + .002), (.035, zz)], [.0006] * 3, .0008), sk * .78, .4)
        if bald:          # ordination marks
            pass

    def paint_hairline(self, hairline_z, hair_col, skin):
        """柔和发际: 发际线下 ~7mm 内皮肤渐渐透出发色, 叠细密的发丝走向; hairline_z(th_rad)->head-local z (90deg = front)."""
        X, Z = self.face_grid(); F = self.face_view()
        xs = X[0]
        zh = np.array([hairline_z(math.pi / 2 - math.asin(max(-1.0, min(1.0, x / .076)))) for x in xs], np.float32)[None, :]
        d = zh - Z                                                     # >0 below the hairline
        band = np.clip(1 - d / .007, 0, 1) * (d > -.004) * np.clip((.066 - np.abs(X)) / .01, 0, 1)   # 侧面 uv 被夹到边缘列, 不画
        rng = np.random.RandomState(7)
        streak = np.zeros_like(X)
        for _ in range(14):
            f = rng.randint(1500, 4200); ph = rng.rand() * 6.28; tilt = (rng.rand() - .5) * 600
            streak += np.sin(X * f + Z * tilt + ph)
        streak = np.clip(.5 + streak / 8, 0, 1)
        a = band ** 1.6 * (.35 + .65 * streak)
        col = np.array(skin, np.float32) * .35 + np.array(hair_col, np.float32) * .65 * .45
        self.blend(F, a, col, .85)

    def paint_tint(self):
        """手部肤色调: white 区里一块 u=暖度(指节/指尖偏红) v=掌心→手背(略暗)。顶点色仍是肤色, 这里只做乘子。"""
        u0, u1, v0, v1 = int(TINT[0] * S), int(TINT[1] * S), int(TINT[2] * S), int(TINT[3] * S)
        w = np.linspace(0, 1, u1 - u0)[None, :]; b = np.linspace(0, 1, v1 - v0)[:, None]
        r = 1.0 - .03 * b
        g = (1.0 - .13 * w) * (1 - .06 * b)
        bl = (1.0 - .16 * w) * (1 - .07 * b)
        self.img[v0:v1, u0:u1, 0] = r * np.ones_like(w); self.img[v0:v1, u0:u1, 1] = g; self.img[v0:v1, u0:u1, 2] = bl

    # ------------------------------------------------------------ strips
    def paint_hair(self, seed=3, dark=False):
        v0, v1 = int(HAIR_V[0] * S) - 6, int(HAIR_V[1] * S) + 6
        u = np.arange(S) / S; t = (np.arange(v1 - v0) / (v1 - v0))[:, None]
        rng = np.random.RandomState(seed)
        val = np.zeros(S, np.float32)
        for k in range(60):
            f = rng.randint(6, 180); ph = rng.rand() * 6.283; a = rng.rand() / (1 + f * .02)
            val += a * np.sin(2 * np.pi * f * u + ph)
        val = (val - val.min()) / (val.max() - val.min())
        if not dark:
            fine = .82 + .18 * val[None, :]
            streak = .92 + .08 * np.sin(2 * np.pi * 3 * u[None, :] + t * 2.0)
            g = np.clip(fine * streak * (1 - .12 * t ** 2), 0, 1)
            self.img[v0:v1, :, :] = g[..., None]; return
        # 深色发: 顶点色是"高光色", 贴图压暗 → 发束分缕(缕间暗缝) + 一圈断续的高光带 + 冷暖细微差
        ph = np.zeros(S, np.float32)
        for k in range(6):
            ph += rng.rand() * .5 * np.sin(2 * np.pi * rng.randint(1, 5) * u + rng.rand() * 6.283)
        clump = np.abs(np.sin(np.pi * (22 * u + ph))) ** .45                       # 0 in the gaps between clumps
        clump = clump[None, :] * (1 - .25 * t * np.abs(np.sin(np.pi * (44 * u + ph * 1.7)))[None, :])  # clumps split toward tips
        fine = val[None, :]
        base = (.2 + .22 * fine + .18 * clump) * (1 - .25 * t ** 2)
        wob = .025 * np.sin(2 * np.pi * (5 * u[None, :] + ph[None, :] * .3)) + .02 * np.sin(2 * np.pi * 11 * u[None, :])
        band = np.exp(-((t - (.3 + wob)) / .065) ** 2) * (.35 + .65 * fine) * clump
        band2 = np.exp(-((t - (.62 + wob)) / .05) ** 2) * .4 * fine * clump
        g = np.clip(base + (1 - base) * (band * .85 + band2), 0, 1)
        warm = (np.sin(2 * np.pi * 7 * u + ph * 2) * .5 + .5)[None, :]
        self.img[v0:v1, :, 0] = np.clip(g * (1 + .07 * warm), 0, 1)
        self.img[v0:v1, :, 1] = g
        self.img[v0:v1, :, 2] = np.clip(g * (1.06 - .07 * warm), 0, 1)

    def paint_trim(self):
        v0, v1 = int(TRIM_V[0] * S) - 4, int(TRIM_V[1] * S) + 4
        H = v1 - v0
        X, Y = np.meshgrid(np.arange(S, dtype=np.float32), np.arange(H, dtype=np.float32))
        band = np.ones((H, S, 3), np.float32)
        y = Y / H
        edge = ((np.abs(y - .14) < .045) | (np.abs(y - .86) < .045)).astype(np.float32)
        self.blend(band, edge, (.62, .6, .6), .9)
        P = 128.0
        lx = np.mod(X, P) / P
        side = np.floor(X / P) % 2
        # cloud scroll: spiral on alternating sides of the band centre
        cx = .5; cy = np.where(side == 0, .5, .5)
        dx = (lx - cx) * 2.2; dy = (y - cy) * 2.6 * np.where(side == 0, 1, -1)
        r = np.sqrt(dx * dx + dy * dy); th = np.arctan2(dy, dx)
        spiral = np.abs(np.mod(r * 18 - th / np.pi * 1.0 + 100, 2.0) - 1.0)
        mask = np.clip((.28 - spiral) / .12, 0, 1) * (r < .62) * (y > .24) * (y < .76)
        conn = (np.abs(y - .5) < .035) * ((lx < .2) | (lx > .8))
        self.blend(band, np.maximum(mask, conn.astype(np.float32)), (.66, .64, .64), .85)
        self.img[v0:v1, :, :] = band

    def paint_weave(self):
        v0, v1 = int(WEAVE_V[0] * S) - 4, int(WEAVE_V[1] * S) + 4
        u = np.arange(S) / S; t = np.arange(v1 - v0) / (v1 - v0)
        U, T = np.meshgrid(u, t)
        # 细布: 斜纹 + 经纬 + 竹节纱(粗细不匀) + 大块晕染; u 方向用整数频率保证平铺
        g = (.935 + .028 * np.sin(2 * np.pi * (192 * U + 14 * T))
             + .018 * np.sin(2 * np.pi * 256 * U) * np.sin(2 * np.pi * 30 * T)
             + .016 * (np.sin(2 * np.pi * 37 * U + 1.1) * np.sin(2 * np.pi * 7 * T + .4) + np.sin(2 * np.pi * 61 * U + 2.3) * np.sin(2 * np.pi * 5 * T + 1.9))
             + .022 * np.sin(2 * np.pi * 5 * U + 2.1 * T) * np.sin(2 * np.pi * 3 * U + 1.0))
        self.img[v0:v1, :, :] = np.clip(g, 0, 1)[..., None]

    def save(self, path):
        from .preview import write_png
        write_png(path, self.img[::-1])        # PNG rows are top-down, atlas row 0 is v=0 (bottom)
