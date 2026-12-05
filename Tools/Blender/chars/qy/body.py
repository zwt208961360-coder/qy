"""Parametric 修仙 character: head/face, hair styles, layered hanfu (inner robe, outer robe, cross collar,
sash, cords, jade pendant), wide or narrow sleeves, hands (剑指 right / relaxed left), trousers + cloud boots,
plus optional monk kasaya, hood + mantle, rain hat (斗笠), over-coat (大氅), mask, beard.

Blender coords: Z up, character faces -Y, character's LEFT is +X.  Units: metres.
Skeleton (heads):   body(root) chest head  armL foreL handL  armR foreR handR  legL shinL  legR shinR
"""
import math
from . import geom as G
from . import atlas as A
from .builder import Builder

TAU = math.pi * 2


def deg(a): return a * math.pi / 180


class Char:
    def __new__(cls, P=None, *a, **k):
        # P['lod']='crowd' -> cheap mortal body (qy/mortal.py); everything else builds exactly as before
        if cls is Char and P is not None and P.get('lod') == 'crowd':
            from .mortal import Mortal
            return super().__new__(Mortal)
        return super().__new__(cls)

    def __init__(self, P):
        self.P = P
        self.sex = P.get('sex', 'm')
        f = self.sex == 'f'
        self.h = P.get('height', 1.0) * (0.95 if f else 1.0)     # vertical scale
        self.w = P.get('width', 1.0) * (0.9 if f else 1.0)       # lateral scale
        self.B = Builder(P['name'])
        self.B.tex_name = P['name']
        self.setup_roles()
        self.setup_bones()

    # ================================================================== basics
    def Z(self, z): return z * self.h

    def setup_roles(self):
        C = self.P['colors']; B = self.B
        def c(k, d): return C.get(k, d)
        B.role('outer', c('outer', (.36, .45, .52)), 'cloth', 'robe')
        B.role('inner', c('inner', (.9, .89, .85)), 'cloth', None)
        B.role('trim', c('trim', (.78, .82, .84)), 'silk', 'trim')
        B.role('belt', c('belt', (.1, .12, .15)), 'silk', 'belt')
        B.role('cord', c('cord', (.6, .64, .66)), 'silk', 'trim')
        B.role('pants', c('pants', (.72, .72, .7)), 'cloth', None)
        B.role('boot', c('boot', (.07, .07, .08)), 'cloth', None)
        B.role('sole', c('sole', (.85, .84, .8)), 'cloth', None)
        B.role('skin', c('skin', (.94, .8, .7)), 'skin', None)
        B.role('face', (1, 1, 1), 'skin', None)
        B.role('hair', c('hair', (.2, .2, .23)), 'hair', 'hair')
        B.role('jade', c('jade', (.55, .82, .7)), 'jade', None)
        B.role('metal', c('metal', (.8, .78, .72)), 'metal', None)
        B.role('cloak', c('cloak', c('outer', (.3, .3, .3))), 'cloth', 'outer')
        B.role('kasaya', c('kasaya', (.55, .2, .12)), 'cloth', None)
        B.role('straw', c('straw', (.58, .48, .32)), 'cloth', None)
        B.role('veil', c('veil', (.06, .05, .06)), 'silk', None)
        B.role('wood', c('wood', (.55, .4, .25)), 'cloth', None)
        B.role('mask', c('mask', (.08, .07, .08)), 'cloth', None)
        B.role('beads', c('beads', (.3, .17, .1)), 'jade', None)

    def setup_bones(self):
        B = self.B; Z = self.Z; w = self.w
        B.bone('body', None, (0, 0, 0))
        B.bone('chest', 'body', (0, 0, Z(1.10)))
        B.bone('head', 'chest', (0, 0, Z(1.52)))
        self.arm = {}
        for s, nm in ((1, 'L'), (-1, 'R')):
            S = (s * .185 * w, 0, Z(1.43))
            d = G.norm((s * .13, -.025, -1))
            E = G.add(S, G.mul(d, .29 * self.h)); W = G.add(E, G.mul(d, .255 * self.h))
            B.bone('arm' + nm, 'chest', S); B.bone('fore' + nm, 'arm' + nm, E); B.bone('hand' + nm, 'fore' + nm, W)
            B.bone('slv' + nm, 'fore' + nm, E)          # sleeve drape: kept upright by the runtime (gravity), cuff blends to it
            self.arm[s] = (S, E, W, d)
            hip = (s * .095 * w, 0, Z(.93)); knee = (s * .10 * w, -.01, Z(.5))
            B.bone('leg' + nm, 'body', hip); B.bone('shin' + nm, 'leg' + nm, knee)
        # 袍摆前/后片(精致人物): 运行时前片随「最靠前的大腿」前顶, 后片随「最靠后的大腿 + 小腿后踢」后扬(ActorView.CharModel.cs HemUpdate)。
        # 凡人群众(lod=crowd)保持 15 根骨(烘焙动画贴图的骨数固定), 不加。
        self.hem = self.P.get('lod') != 'crowd'
        if self.hem:
            B.bone('hemF', 'body', (0, 0, Z(.93))); B.bone('hemB', 'body', (0, 0, Z(.93)))
        f = self.sex == 'f'
        self.head_c = (0, -.004, Z(1.665) if not f else Z(1.665) + .004)
        self.head_s = .965 if f else 1.0

    # ------------------------------------------------------------------ weights
    def w_skirt(self, co):
        x, y, z = co; Z = self.Z
        t = G.smooth(Z(.97), Z(.40), z) * .88
        wl = 1 / (1 + math.exp(-x / .035))
        if getattr(self, 'hem', False):
            # 前片/后片挂 hemF/hemB(按方位角 cos² 分配), 两侧仍跟各自的腿。前后片在大腿中段(Z .62)就全权跟随,
            # 否则前腿抬起时大腿会顶穿袍子前面(袍面只转了一部分角度)。
            r2 = x * x + y * y + 1e-9; cf = y * y / r2 if y < 0 else 0.0; cb = y * y / r2 if y > 0 else 0.0      # 面朝 -Y
            th = G.smooth(Z(1.0), Z(.62), z); sd = (1 - cf - cb) * t
            d = {'body': max(0.0, 1 - th * (cf + cb) - sd)}
            if th * cf > 0: d['hemF'] = th * cf
            if th * cb > 0: d['hemB'] = th * cb
            if sd > 0: d['legL'] = sd * wl; d['legR'] = sd * (1 - wl)
        else:
            d = {'body': 1 - t}
            if t > 0: d['legL'] = t * wl; d['legR'] = t * (1 - wl)
        top = G.smooth(Z(1.0), Z(1.12), z)
        if top > 0: d['chest'] = top * d.pop('body')
        return d

    def w_torso(self, co):
        z = co[2]; t = G.smooth(self.Z(1.0), self.Z(1.1), z)
        return {'chest': t, 'body': 1 - t} if t < 1 else {'chest': 1.0}

    def w_robe(self, co):
        return self.w_skirt(co) if co[2] < self.Z(1.02) else self.w_torso(co)

    def w_arm(self, s, drape=0.0):
        S, E, W, d = self.arm[s]; nm = 'L' if s > 0 else 'R'
        L1 = G.length(G.sub(E, S)); L2 = G.length(G.sub(W, E))
        def f(co):
            p = G.dot(G.sub(co, S), d)
            sh = G.smooth(.13, -.02, p) * .55
            el = G.smooth(L1 - .07, L1 + .06, p)
            r = {'arm' + nm: (1 - sh) * (1 - el), 'fore' + nm: (1 - sh) * el}
            if sh > 0: r['chest'] = sh
            if drape > 0:
                g = drape * G.smooth(L1 + .02, L1 + L2 + .08, p)
                if g > 0: r['slv' + nm] = r['fore' + nm] * g; r['fore' + nm] *= 1 - g
            return r
        return f

    # ================================================================== torso surface
    def robe_keys(self):
        f = self.sex == 'f'; k = self.P.get('bulk', 1.0)
        # (z, a=half width, bf=front depth, bb=back depth)
        keys = [(1.515, .062, .053, .06), (1.49, .08, .068, .074), (1.468, .128, .086, .092), (1.442, .168, .106, .108),
                (1.415, .205, .122, .118), (1.36, .2, .13, .124), (1.28, .188, .13, .12), (1.18, .172, .118, .114),
                (1.10, .163, .11, .11), (1.04, .168, .114, .118), (.96, .188, .13, .14), (.80, .203, .145, .15),
                (.55, .22, .158, .164), (.30, .238, .172, .178), (.08, .256, .19, .19)]
        if f:
            keys = [(1.515, .056, .048, .055), (1.49, .072, .062, .068), (1.468, .115, .08, .085), (1.442, .165, .1, .1),
                    (1.415, .186, .114, .108), (1.36, .18, .13, .112), (1.29, .172, .138, .11), (1.2, .155, .118, .104),
                    (1.12, .142, .1, .1), (1.05, .15, .105, .11), (.96, .175, .124, .136), (.80, .192, .14, .148),
                    (.55, .212, .155, .162), (.30, .232, .17, .176), (.06, .252, .19, .19)]
        out = []
        for (z, a, bf, bb) in keys:
            kk = k if z < 1.45 else 1.0
            out.append((z, (a * self.w * kk, bf * kk * (1 if z > 1.1 else self.P.get('skirt', 1.0)), bb * kk * (1 if z > 1.1 else self.P.get('skirt', 1.0)))))
        out.sort(key=lambda q: q[0])
        return out

    def robe_point(self, th, z, off=0.0, fold=True):
        keys = self.robe_keys()
        zz = z / self.h
        a, bf, bb = G.catmull(keys, zz)
        n = 2.5 if zz > 1.05 else 2.2
        x, y = G.superellipse(th, a + off, bf + off, bb + off, n)
        if fold and zz < 1.0:
            amp = .011 * G.smooth(1.0, .1, zz) * self.P.get('folds', 1.0)
            f = math.sin(th * 7 + 1.3) * .6 + math.sin(th * 11 + .4) * .4
            r = math.hypot(x, y) + 1e-9
            x += x / r * amp * f; y += y / r * amp * f
        return (x, y, z)

    def fold_shade(self, th, z):
        zz = z / self.h
        if zz >= 1.0: return 1.0
        f = math.sin(th * 7 + 1.3) * .6 + math.sin(th * 11 + .4) * .4
        return 1 + .10 * f * G.smooth(1.0, .2, zz)

    def collar_z(self, th):
        """z of the lapel edge for the visible V (front); None outside the opening."""
        d = math.degrees(th) % 360
        if 30 <= d <= 90: return G.catmull([(30, 1.485), (60, 1.43), (90, 1.31)], d) * self.h
        if 90 < d <= 150: return G.catmull([(90, 1.33), (100, 1.365), (120, 1.43), (150, 1.485)], d) * self.h
        return None

    def v_opening(self, z):
        """(thL, thR) radians of the V opening at height z (collar_z inverted); both = front below the V."""
        def inv(a, b):          # collar_z monotonic on [a,b] degrees
            za, zb = self.collar_z(deg(a)), self.collar_z(deg(b))
            lo, hi = (a, b)
            if (z - za) * (z - zb) > 0: return a if abs(z - za) < abs(z - zb) else b
            for _ in range(30):
                m = (lo + hi) / 2; zm = self.collar_z(deg(m))
                if (zm - z) * (za - z) > 0: lo = m
                else: hi = m
            return (lo + hi) / 2
        L = inv(30.001, 89.999); R = inv(90.001, 149.999)
        if z <= self.collar_z(deg(89.999)): L = 90
        if z <= self.collar_z(deg(90.001)): R = 90
        return deg(L), deg(R)

    # ================================================================== robe
    def build_robe(self):
        B = self.B; Z = self.Z
        hem = self.P.get('hem', .08)
        zs = [hem] + [z for z in (.14, .22, .32, .44, .56, .68, .8, .9, .98, 1.04, 1.1, 1.16, 1.22, 1.28, 1.33, 1.37, 1.40, 1.425, 1.442, 1.458, 1.474, 1.49, 1.503, 1.515) if z > hem + .04]
        # 每圈 = Ni 列内衫(V 领开口 thL..thR) + No 列外袍(thR..thL+2π); 开口边界正好落在顶点上 → 领口不再有锯齿台阶。
        # V 底以下 thL=thR=前中, 内衫列退化为零宽。
        Ni, No = 8, 32; N = Ni + No
        rows = []
        for z in zs:
            thL, thR = self.v_opening(Z(z))
            ths = [thL + (thR - thL) * k / Ni for k in range(Ni)] + [thR + (thL + TAU - thR) * k / No for k in range(No)]
            rows.append([self.robe_point(th, Z(z)) for th in ths])
        kas = self.P.get('kasaya')

        def role(fi, cen):
            x, y, z = cen
            if z < Z(hem + .06): return 'trim' if self.P.get('hem_trim', True) else 'outer'
            return 'inner' if fi % N < Ni else 'outer'

        def shade(co):
            th = math.atan2(-co[1], co[0]); return self.fold_shade(th, co[2])

        def uv(i, u, v): return A.weave_uv(u * 6, (i % 2) * .5 + .25)
        B.add_grid(rows, True, role, uv, self.w_robe, shade)
        # inner robe hem peeking below the outer
        if .06 < hem < .3:
            rows = []
            for z in (.035, .1, .2, .32):
                rows.append([self.robe_point(TAU * j / 40, Z(z), -.02, False) for j in range(40)])
            B.add_grid(rows, True, 'inner', None, self.w_skirt, .95)
        self.build_collar()
        self.build_sash()

    def surf_frame(self, th, z, off):
        p = self.robe_point(th, z, off, False)
        pa = self.robe_point(th + .01, z, off, False); pz = self.robe_point(th, z + .01, off, False)
        tu = G.norm(G.sub(pa, p)); tz = G.norm(G.sub(pz, p))
        n = G.norm(G.cross(tz, tu))
        if G.dot(n, (p[0], p[1], 0)) < 0: n = G.mul(n, -1)
        return p, n

    def band_on_surface(self, pts_thz, width, off, role, uvf=None, piping=None):
        """pts_thz: list of (theta, z) -> ribbon lying on the robe surface."""
        B = self.B
        path, nrm = [], []
        for th, z in pts_thz:
            p, n = self.surf_frame(th, z, off); path.append(p); nrm.append(n)
        rows, Ls = [], [0.0]
        for i in range(1, len(path)): Ls.append(Ls[-1] + G.length(G.sub(path[i], path[i - 1])))
        for i, p in enumerate(path):
            T = G.norm(G.sub(path[min(i + 1, len(path) - 1)], path[max(i - 1, 0)]))
            sd = G.norm(G.cross(nrm[i], T))
            row = []
            for k in (-.5, -.25, 0, .25, .5):
                q = G.add(p, G.mul(sd, k * width)); q = G.add(q, G.mul(nrm[i], .0025 * (1 - 4 * k * k)))
                row.append(q)
            rows.append(row)
        Ltot = Ls[-1]

        def uv(i, u, v):
            if uvf: return uvf(Ls[min(int(round(v * (len(Ls) - 1))), len(Ls) - 1)], u)
            return A.WHITE_UV
        B.add_grid(rows, False, role, uv if uvf else None, self.w_robe, None)
        if piping:
            for edge in (-.5, .5):
                pp = []
                for i, p in enumerate(path):
                    T = G.norm(G.sub(path[min(i + 1, len(path) - 1)], path[max(i - 1, 0)]))
                    sd = G.norm(G.cross(nrm[i], T)); pp.append(G.add(G.add(p, G.mul(sd, edge * width)), G.mul(nrm[i], .002)))
                B.add_tube(pp, .0028, 3, piping, self.w_robe, None, None, False, False)

    def build_collar(self):
        h = self.h; P = self.P
        top = [(125, 1.075), (116, 1.15), (104, 1.25), (90, 1.32), (72, 1.39), (52, 1.445), (32, 1.482), (10, 1.5), (-30, 1.51), (-90, 1.515),
               (-150, 1.51), (-190, 1.5), (-212, 1.482), (-235, 1.44), (-250, 1.39), (-262, 1.34)]
        pts = []
        for i in range(len(top) - 1):
            (a0, z0), (a1, z1) = top[i], top[i + 1]
            for k in range(3):
                t = k / 3; pts.append((deg(a0 + (a1 - a0) * t), (z0 + (z1 - z0) * t) * h))
        pts.append((deg(top[-1][0]), top[-1][1] * h))
        trimuv = lambda L, u: A.trim_uv(L * 4.0, u)
        self.band_on_surface(pts, .05 * self.w, .009, 'trim', trimuv, 'belt')
        # inner white collar just inside the outer collar near the neck
        inner = [(70, 1.425), (50, 1.465), (30, 1.492), (0, 1.508), (-90, 1.52), (-180, 1.508), (-210, 1.492), (-230, 1.465), (-250, 1.425)]
        pts = []
        for i in range(len(inner) - 1):
            (a0, z0), (a1, z1) = inner[i], inner[i + 1]
            for k in range(3):
                t = k / 3; pts.append((deg(a0 + (a1 - a0) * t), (z0 + (z1 - z0) * t) * h))
        pts.append((deg(inner[-1][0]), inner[-1][1] * h))
        if self.P.get('inner_band'): self.band_on_surface(pts, .022 * self.w, .005, 'inner', None, None)

    def build_sash(self):
        B = self.B; Z = self.Z; N = 24; ths = [TAU * j / N for j in range(N)]
        z0, z1 = Z(self.P.get('sash_lo', 1.0)), Z(self.P.get('sash_hi', 1.13))
        rows = []
        for z in (z0, (z0 + z1) / 2, z1):
            rows.append([self.robe_point(th, z, .013, False) for th in ths])
        B.add_grid(rows, True, 'belt', lambda i, u, v: A.weave_uv(u * 8, v), self.w_torso, None)
        for z in (z0, z1):
            ring = [self.robe_point(th, z, .015, False) for th in ths] + [self.robe_point(0, z, .015, False)]
            B.add_tube(ring, .004, 4, 'trim', self.w_torso, None, None, False, False)
        # silk cord around the sash, knot front-left, two hanging tails with tassels
        zc = (z0 + z1) / 2
        ring = [self.robe_point(th, zc, .02, False) for th in ths] + [self.robe_point(0, zc, .02, False)]
        B.add_tube(ring, .0045, 4, 'cord', self.w_torso, None, None, False, False)
        kth = deg(72); kp, kn = self.surf_frame(kth, zc, .026)
        self.ball(kp, (.016, .012, .014), 'cord', self.w_torso)
        for i, (dth, L) in enumerate(((-.12, .42), (.05, .34))):
            path = []
            for k in range(8):
                t = k / 7; z = zc - L * self.h * t
                p, n = self.surf_frame(kth + dth * t, z, .03 + .012 * t)
                path.append(p)
            B.add_tube(path, .0042, 5, 'cord', self.w_skirt, None, None, False, False)
            self.tassel(path[-1], .07, 'cord')
        if self.P.get('pendant', True):
            pth = deg(self.P.get('pendant_th', 52)); path = []
            for k in range(6):
                t = k / 5; p, n = self.surf_frame(pth, z0 - Z(.16) * t, .024 + .01 * t); path.append(p)
            B.add_tube(path, .003, 4, 'cord', self.w_skirt, None, None, False, False)
            c, n = self.surf_frame(pth, z0 - Z(.16) - .03, .034)
            self.disc(c, n, .03, .011, 'jade')
            self.ball(G.add(c, (0, 0, -.038)), (.008, .008, .009), 'cord', self.w_skirt)
            self.tassel(G.add(c, (0, 0, -.042)), .09, 'cord')

    # ================================================================== small parts
    def ball(self, c, r, role, weights, rings=5, sides=8, shade=None):
        rows = []
        for i in range(rings + 1):
            ph = math.pi * i / rings
            rows.append([(c[0] + r[0] * math.sin(ph) * math.cos(TAU * j / sides), c[1] + r[1] * math.sin(ph) * math.sin(TAU * j / sides), c[2] - r[2] * math.cos(ph)) for j in range(sides)])
        return self.B.add_grid(rows, True, role, None, weights, shade)

    def tassel(self, top, L, role):
        rows = []
        for k, (dz, r) in enumerate(((0, .006), (-.012, .011), (-.02, .008), (-L * .5, .012), (-L, .016))):
            rows.append([(top[0] + r * math.cos(TAU * j / 8), top[1] + r * math.sin(TAU * j / 8), top[2] + dz) for j in range(8)])
        self.B.add_grid(rows, True, role, None, self.w_skirt, lambda co: .8 + .2 * G.smooth(top[2] - L, top[2], co[2]), cap1=False, cap0=True)

    def disc(self, c, n, R, r, role):
        """bi (jade disc) facing n."""
        up = (0, 0, 1); sd = G.norm(G.cross(up, n)); up2 = G.cross(n, sd); rows = []
        N = 14
        for (rad, dep) in ((r, .004), (R, .004), (R, -.004), (r, -.004)):
            rows.append([G.add(G.add(c, G.mul(n, dep)), G.add(G.mul(sd, math.cos(TAU * j / N) * rad), G.mul(up2, math.sin(TAU * j / N) * rad))) for j in range(N)])
        rows.append(rows[0])
        self.B.add_grid(rows, True, role, None, self.w_skirt, None)

    # ================================================================== arms + hands
    def build_arms(self):
        B = self.B; P = self.P
        wide = P.get('sleeve', 'wide')
        for s in (1, -1):
            S, E, W, d = self.arm[s]; nm = 'L' if s > 0 else 'R'
            start = G.add(S, G.mul(d, -.035)); end = G.add(W, G.mul(d, .07 if wide != 'narrow' else -.01))
            n = 14; path = [G.lerp3(start, end, i / (n - 1)) for i in range(n)]
            front = (0, -1, 0)
            if wide == 'wide':
                k = P.get('sleeve_w', 1.0)
                def rad(t, k=k): return (.058 + .09 * k * t ** 1.7, .05 + .028 * t)            # (front-back, side)
            elif wide == 'mid':
                def rad(t): return (.056 + .058 * t ** 1.4, .05 + .022 * t)
            else:
                def rad(t): return (.054 - .012 * t, .05 - .01 * t)
            # sleeve drapes: the hanging belly sits below/behind the arm axis
            def shift(t): return G.mul(G.norm((0, .5, -.6)), .0 if wide == 'narrow' else .045 * t ** 2)
            path2 = [G.add(p, shift(i / (n - 1))) for i, p in enumerate(path)]
            wf = self.w_arm(s, self.P.get('drape', .6) if wide != 'narrow' else 0.0)

            def role(fi, cen, end=end, d=d):
                return 'trim' if G.dot(G.sub(cen, end), d) > -.045 else 'outer'

            def sh(co, start=start, d=d):
                p = G.dot(G.sub(co, start), d)
                return 1 + .07 * math.sin(p * 40 + co[1] * 30)
            B.add_tube(path2, rad, 12, role if wide != 'narrow' else 'outer', wf, sh, lambda i, u, v: A.trim_uv(u * 5, .5) if v > .9 else A.WHITE_UV, cap0=False, cap1=False, twist_up=front)
            if wide != 'narrow':
                # lining inside the cuff (inner colour)
                lp = path2[-4:]
                B.add_tube(lp, lambda t: (rad(.8 + .2 * t)[0] - .006, rad(.8 + .2 * t)[1] - .006), 14, 'inner', wf, .8, None, False, False, twist_up=front)
                # inner robe's narrow white cuff at the wrist
                B.add_tube([G.add(W, G.mul(d, -.09)), G.add(W, G.mul(d, .005))], (.038, .036), 10, 'inner', self.w_arm(s), None, None, False, False, twist_up=front)
            else:
                # bracer (护腕) on narrow sleeves
                B.add_tube([G.add(W, G.mul(d, -.12)), G.add(W, G.mul(d, -.065)), G.add(W, G.mul(d, -.005))], lambda t: (.043 + .004 * t, .041 + .004 * t), 10, 'belt', wf, None, None, False, True, twist_up=front)
                B.add_tube([G.add(W, G.mul(d, -.125)), G.add(W, G.mul(d, -.115))], (.047, .045), 10, 'trim', wf, None, None, False, False, twist_up=front)
            self.build_hand(s, P.get('hand_r', 'sword') if s < 0 else P.get('hand_l', 'grip'))

    def build_hand(self, s, pose, frame=None, bone=None):
        B = self.B; nm = 'L' if s > 0 else 'R'
        sc = .92 if self.sex == 'f' else 1.0
        if frame is None:
            S, E, W, d = self.arm[s]
            D = d; Pn = G.norm((-s, 0, 0)); Pn = G.norm(G.sub(Pn, G.mul(D, G.dot(Pn, D))))
            Sd = G.norm(G.cross(D, Pn))
            if Sd[1] > 0: Sd = G.mul(Sd, -1)          # thumb side faces front
        else:
            W, D, Pn, Sd = frame
        wb = bone or ('hand' + nm)
        # 第三人称也用精细手(掌部放样 + 指节起伏 + 圆指尖), 不再是 6 棱管子拼的手; 段数比第一人称略少
        self.build_hand_hq(W, D, Pn, Sd, pose, wb, M=14, fsides=8, fsub=2)

    # ================================================================== legs + boots
    def build_legs(self):
        B = self.B; Z = self.Z
        for s in (1, -1):
            nm = 'L' if s > 0 else 'R'
            hip = (s * .095 * self.w, 0, Z(.95)); knee = (s * .1 * self.w, -.01, Z(.5)); ank = (s * .102 * self.w, .0, Z(.1))
            B.add_tube([hip, G.lerp3(hip, knee, .5), knee], lambda t: .072 - .02 * t, 8, 'pants', 'leg' + nm, None, None, False, False)
            B.add_tube([knee, G.lerp3(knee, ank, .5), ank], lambda t: .052 - .012 * t, 8, 'pants', 'shin' + nm, None, None, False, False)
            top = Z(self.P.get('boot_top', .3))
            B.add_tube([(ank[0], .002, top), (ank[0], .004, (top + .09) / 2), (ank[0], .006, .09)], lambda t: .05 - .004 * t, 10, 'boot', 'shin' + nm, None, None, False, False)
            B.add_tube([(ank[0], .006, top + .005), (ank[0], .006, top - .012)], .054, 10, 'trim', 'shin' + nm, None, None, False, False)
            # foot: loft from heel to upturned cloud toe
            rows = []
            for (yy, zb, ht, ww) in ((.06, .0, .075, .036), (.03, .0, .09, .045), (-.04, .0, .065, .048), (-.12, .0, .048, .044), (-.18, .006, .036, .034), (-.215, .02, .02, .018)):
                ring = []
                for j in range(10):
                    a = TAU * j / 10; cx, cz = math.cos(a), math.sin(a)
                    ring.append((ank[0] + cx * ww, yy, zb + ht * .5 + cz * ht * .5 + .012))
                rows.append(ring)
            B.add_grid(rows, True, 'boot', None, 'shin' + nm, None, True, True)
            rows = [[(ank[0] + math.cos(TAU * j / 10) * ww * 1.06, yy, .012 + math.sin(TAU * j / 10) * .012) for j in range(10)] for (yy, ww) in ((.065, .036), (.0, .047), (-.12, .046), (-.2, .03))]
            B.add_grid(rows, True, 'sole', None, 'shin' + nm, None, True, True)

    # ================================================================== head
    def head_point(self, th, ph, female=False, raw=False):
        """th: around (90deg = front), ph: 0 bottom .. pi top. returns head-local point."""
        k = self.head_s
        rx, ryf, ryb, rz = .076, .094, .104, .118
        dx = math.sin(ph) * math.cos(th); dy = -math.sin(ph) * math.sin(th); dz = -math.cos(ph)
        x = rx * dx; y = (ryf if dy < 0 else ryb) * dy + .006; z = rz * dz
        if raw: return (x * k, y * k, z * k)
        f = female
        # jaw / chin taper
        jt = G.smooth(-.005, -.112, z)
        x *= 1 - (.30 if not f else .36) * jt
        if y > 0: y *= 1 - .5 * G.smooth(-.02, -.11, z)
        # cranium fuller at back-top
        if y > 0 and z > -.03: y *= 1 + .05 * G.smooth(-.03, .06, z)
        front = G.clamp(-dy * 1.6)
        ax = abs(x)
        if front > 0:
            off = 0.0
            # flatten face plane slightly and round the sides
            off += .004 * G.gauss(x * x, .03) * G.smooth(-.1, -.06, z)
            bsc = .75 if f else 1.0
            off += .0085 * bsc * G.gauss((ax - .027) ** 2, .017) * G.gauss((z - .031) ** 2, .0065)               # brow ridge
            off += .003 * bsc * G.gauss(x * x, .012) * G.gauss((z - .026) ** 2, .006)                             # glabella
            off -= .0125 * G.gauss((ax - .030) ** 2, .0115) * G.gauss((z - .012) ** 2, .0085)                     # eye sockets
            off -= .003 * G.gauss((ax - .016) ** 2, .005) * G.gauss((z - .012) ** 2, .006)                        # inner corner depth
            off += .0038 * G.gauss((ax - .031) ** 2, .009) * G.gauss((z - .009) ** 2, .005)                      # eyeball bulge
            # nose: higher, narrower bridge, defined tip
            nz = G.catmull([(-.046, 0), (-.042, .01), (-.036, .0235), (-.029, .0245), (-.016, .0175), (.0, .0115), (.012, .0085), (.024, .004), (.032, 0)], z) if -.046 < z < .032 else 0
            nw = G.catmull([(-.046, .0105), (-.036, .0088), (-.024, .0058), (-.008, .0046), (.012, .0048), (.032, .0065)], z) if -.046 < z < .032 else .01
            nsc = .85 if f else 1.0
            off += nz * nsc * G.gauss(x * x, nw)
            off += .006 * nsc * G.gauss((ax - .0118) ** 2, .0052) * G.gauss((z + .038) ** 2, .0045)           # alae
            off -= .0018 * G.gauss((ax - .0145) ** 2, .003) * G.gauss((z + .033) ** 2, .006)                    # alar groove
            off += .0065 * G.gauss((ax - .047) ** 2, .012) * G.gauss((z + .002) ** 2, .012)                     # cheekbones
            if not f: off -= .0035 * G.gauss((ax - .046) ** 2, .009) * G.gauss((z + .04) ** 2, .012)            # under-cheekbone plane
            off -= .0012 * G.gauss(x * x, .0018) * G.gauss((z + .047) ** 2, .004)                               # philtrum groove
            # mouth
            lip = 1.25 if f else 1.0
            off += .0075 * lip * G.gauss(x * x, .015) * G.gauss((z + .051) ** 2, .0055)                          # upper lip
            off += .0065 * lip * G.gauss(x * x, .012) * G.gauss((z + .064) ** 2, .005)                           # lower lip
            off -= .0025 * G.gauss(x * x, .016) * G.gauss((z + .0575) ** 2, .0018)
            off -= .003 * G.gauss(x * x, .012) * G.gauss((z + .075) ** 2, .005)                                  # mentolabial fold
            off += (.0085 if not f else .006) * G.gauss(x * x, .018) * G.gauss((z + .094) ** 2, .011)           # chin
            y -= off * front
        if not f:
            jaw = G.gauss((ax - .056) ** 2, .012) * G.gauss((z + .072) ** 2, .016)
            x += math.copysign(.0075 * jaw, x)
        return (x * k, y * k, z * k)

    def to_world(self, p):
        c = self.head_c; return (p[0] + c[0], p[1] + c[1], p[2] + c[2])

    def head_grid(self, cols=40, rows=32):
        th = []
        for j in range(cols):
            u = j / cols - .5
            th.append(math.pi / 2 + TAU * (u - .5 * math.sin(TAU * u) / TAU))
        ph = []
        for i in range(rows + 1):
            t = i / rows
            ph.append(math.pi * (t - .09 * math.sin(TAU * t) / TAU * 2.2))
        return th, ph

    def build_head(self):
        B = self.B; f = self.sex == 'f'
        th, ph = self.head_grid()
        rows = [[self.to_world(self.head_point(a, p, f)) for a in th] for p in ph[1:-1]]
        bald = self.P.get('hair') == 'bald'
        def uvf(fi, c, li, rows=rows):
            return None
        verts = [p for r in rows for p in r]
        R, N = len(rows), len(th); faces = []; fuv = []
        hc = self.head_c

        def uvp(p):
            return A.face_uv((p[0] - hc[0]) / self.head_s, (p[2] - hc[2]) / self.head_s)
        for i in range(R - 1):
            for j in range(N):
                j2 = (j + 1) % N
                a, b, c, d = i * N + j, i * N + j2, (i + 1) * N + j2, (i + 1) * N + j
                faces.append((a, d, c, b))
        bot = len(verts); verts.append(self.to_world(self.head_point(0, 0, f)))
        top = len(verts); verts.append(self.to_world(self.head_point(0, math.pi, f)))
        for j in range(N):
            j2 = (j + 1) % N
            faces.append((j2, j, bot)); faces.append(((R - 1) * N + j, (R - 1) * N + j2, top))
        uvs = [tuple(uvp(verts[k]) for k in fc) for fc in faces]
        B.add_mesh(verts, faces, 'face', uvs, 'head', None)
        # neck
        nr = .047 if not f else .04
        B.add_tube([(0, .012, self.Z(1.45)), (0, .01, self.Z(1.53)), (0, .006, self.head_c[2] - .06)], lambda t: (nr * (1 - .08 * t), nr * 1.05 * (1 - .08 * t)), 12, 'skin', lambda co: {'head': G.smooth(self.Z(1.5), self.Z(1.56), co[2]), 'chest': 1 - G.smooth(self.Z(1.5), self.Z(1.56), co[2])}, None, None, False, False, twist_up=(0, -1, 0))
        # ears
        self.build_ears()

    def build_ears(self):
        """耳: 外轮廓(耳轮)卷边 + 对耳轮 + 耳甲凹陷 + 耳垂; 从侧面看是一枚略后倾的 C 形。"""
        B = self.B; k = self.head_s; M = 12
        # outline in the ear plane: (fwd, up) — fwd>0 toward the face. top wider, lobe narrow
        def outline(a):
            ca, sa = math.cos(a), math.sin(a)
            fw = .0125 * ca * (1 - .25 * max(0, -sa)); up = .029 * sa if sa > 0 else .031 * sa
            if sa < 0: fw -= .003 * (-sa)        # lobe tucks toward the back
            return (fw - up * .22, up)           # top leans back ~12°
        prof = [(-.15, -.004, .92), (0.0, .0055, 1.0), (.1, .0068, .93), (.2, .004, .86), (.38, .0058, .76), (.55, .0052, .62), (.75, .0015, .48), (.9, -.0005, .3), (1.0, -.001, 0.0)]
        for s in (1, -1):
            c = self.to_world((s * .072 * k, .014 * k, .0 * k))
            cen = (-.002, -.006)          # concha centre (fwd, up), slightly forward-low
            rows = []
            for (v, out, sc) in prof:
                ring = []
                for j in range(M):
                    a = TAU * j / M
                    fw, up = outline(a)
                    fw = cen[0] + (fw - cen[0]) * sc if v >= 0 else fw * .9; up = cen[1] + (up - cen[1]) * sc if v >= 0 else up * .9
                    flare = .0022 * G.clamp(-fw / .012) if v >= 0 else 0      # back edge stands off the skull
                    ring.append((c[0] + s * (out + flare) * k, c[1] - fw * k, c[2] + up * k))
                rows.append(ring)
            def shade(co, c=c, s=s):
                d = abs(co[0] - c[0]) / k
                return .78 + .22 * G.smooth(.0005, .0055, d)
            B.add_grid(rows, True, 'skin', None, 'head', shade, False, True)

    # ================================================================== hair
    def hairline(self, th):
        """head-local z of hairline at angle th (deg, 90 = front)."""
        d = (math.degrees(th) - 90) % 360
        if d > 180: d -= 360
        ad = abs(d)
        keys = [(0, .066), (20, .062), (45, .05), (62, .036), (72, .018), (80, -.006), (87, -.004), (95, .03), (108, .036), (124, -.01), (150, -.058), (180, -.072)]   # 鬓角下垂到耳前, 耳上留出
        if self.P.get('hair') == 'bald': keys = [(0, .08), (60, .05), (100, .02), (180, -.02)]
        return G.catmull(keys, ad)

    def build_hair_cap(self, role='hair', thick=.0085, top_puff=.008):
        B = self.B; f = self.sex == 'f'
        cols = 36; ths = [math.pi / 2 + TAU * j / cols for j in range(cols)]
        rows = []
        Nr = 11
        for i in range(Nr):
            t = i / (Nr - 1); ring = []
            for a in ths:
                zh = self.hairline(a)
                ph0 = math.acos(G.clamp(-zh / .118, -1, 1))
                p_ = ph0 + (math.pi - ph0) * (t ** .85)
                p = self.head_point(a, min(p_, math.pi - 1e-3), f)
                cen = (0, .006, -.01)
                rd = G.norm(G.sub(p, cen))
                th_ = thick * (.1 + .9 * G.smooth(0, .4, t)) + top_puff * t * t      # 发际处贴头皮, 往上才有厚度
                q = G.add(p, G.mul(rd, th_))
                ring.append(self.to_world(q))
            rows.append(ring)

        def uv(i, u, v): return A.hair_uv(u * 9, 1 - v)

        def sh(co):
            return 1.0
        B.add_grid(rows, True, role, uv, 'head', sh, False, True, flip=True)

    def strand(self, path, w0, w1, weights, sd=None, role='hair', curl=.35):
        sides = []
        for i in range(len(path)):
            T = G.norm(G.sub(path[min(i + 1, len(path) - 1)], path[max(i - 1, 0)]))
            s = sd if sd else G.norm(G.cross(T, (0, -1, 0)) if abs(T[1]) < .9 else (1, 0, 0))
            s = G.norm(G.sub(s, G.mul(T, G.dot(s, T)))); sides.append(s)
        return self.B.add_ribbon(path, sides, lambda t: w0 + (w1 - w0) * t, role, weights, lambda co: 1.0, lambda i, u, v: A.hair_uv(u * .6 + (len(path) % 7) * .13, v), curl=curl)

    def bun(self, c, r, role='hair', twist=8):
        rows = []
        for i in range(9):
            ph = math.pi * i / 8
            ring = []
            for j in range(14):
                a = TAU * j / 14
                rr = 1 + .08 * math.sin(a * 3 + ph * 4)
                ring.append(self.to_world((c[0] + r[0] * math.sin(ph) * math.cos(a) * rr, c[1] + r[1] * math.sin(ph) * math.sin(a) * rr, c[2] - r[2] * math.cos(ph))))
            rows.append(ring)
        self.B.add_grid(rows, True, role, lambda i, u, v: A.hair_uv(u * 4 + v * 2, .3 + .4 * v), 'head', None)

    def build_hair(self):
        st = self.P.get('hair', 'guan_long'); B = self.B; f = self.sex == 'f'
        if st == 'bald':
            return
        if st == 'hood':
            self.build_hair_cap(thick=.006, top_puff=.0)
            return
        self.build_hair_cap()
        hs = self.head_s
        bun_c = (0, .028, .124) if st != 'female' else (0, .05, .118)
        if st in ('guan_long', 'bun_band', 'guan', 'elder_crown', 'ponytail', 'female'):
            r = (.03, .03, .032) if st != 'female' else (.042, .036, .034)
            self.bun(bun_c, r)
        if st in ('guan_long', 'guan'):
            # jade/silver crown (玉冠) around the bun + hairpin
            c = bun_c; rows = []
            for k, (dz, rr) in enumerate(((-.022, .034), (-.004, .036), (.01, .036))):
                ring = []
                for j in range(16):
                    a = TAU * j / 16; front = max(0, -math.sin(a))
                    hz = dz + (.016 * front ** 3 if k == 2 else 0)
                    ring.append(self.to_world((c[0] + rr * math.cos(a), c[1] + rr * math.sin(a), c[2] + hz)))
                rows.append(ring)
            B.add_grid(rows, True, 'jade' if self.P.get('guan_jade', True) else 'metal', None, 'head', None)
            ring = [self.to_world((c[0] + .037 * math.cos(TAU * j / 16), c[1] + .037 * math.sin(TAU * j / 16), c[2] - .02)) for j in range(17)]
            B.add_tube(ring, .0035, 5, 'metal', 'head', None, None, False, False)
            B.add_tube([self.to_world((-.075, c[1] + .002, c[2] + .006)), self.to_world((.075, c[1] + .002, c[2] + .006))], .0032, 6, 'metal', 'head', None, None, True, True)
            self.ball(self.to_world((.078, c[1] + .002, c[2] + .006)), (.007, .007, .007), 'jade', 'head')
        if st == 'elder_crown':
            c = bun_c; rows = []
            for k, (dz, rx, ry) in enumerate(((-.02, .036, .03), (.03, .04, .028), (.07, .045, .026))):
                rows.append([self.to_world((c[0] + rx * math.cos(TAU * j / 12), c[1] + ry * math.sin(TAU * j / 12), c[2] + dz)) for j in range(12)])
            B.add_grid(rows, True, 'metal', None, 'head', None, False, True)
            B.add_tube([self.to_world((-.08, c[1], c[2] + .03)), self.to_world((.08, c[1], c[2] + .03))], .0035, 6, 'jade', 'head', None, None, True, True)
        if st == 'bun_band':
            c = bun_c
            ring = [self.to_world((c[0] + .032 * math.cos(TAU * j / 14), c[1] + .032 * math.sin(TAU * j / 14), c[2] - .012)) for j in range(15)]
            B.add_tube(ring, .007, 6, 'trim', 'head', None, None, False, False)
            for s in (1, -1):    # ribbon tails
                p0 = (s * .01, c[1] + .03, c[2] - .012)
                path = [self.to_world(G.add(p0, (s * .01 * t, .03 * t, -.17 * t * t - .02 * t))) for t in (0, .2, .4, .6, .8, 1)]
                self.strand(path, .014, .01, 'head', (1, 0, 0), 'trim', .1)
        # front locks (鬓发)
        for s in (1, -1):
            self.side_lock(s, f)
        if st != 'hood': self.wisps(f)
        # long hair down the back
        if st in ('guan_long', 'female', 'elder_crown', 'ponytail'):
            if st == 'ponytail':
                c = bun_c; z_end = .82 if not f else .8
                for k in range(7):
                    a = (k - 3) * .014
                    pts = [self.to_world((a + .0, c[1] + .03, c[2])), self.to_world((a * 1.5, c[1] + .07, c[2] - .05)), self.to_world((a * 2, .14, -.12))]
                    pts += [(a * 3, .17, self.Z(1.38)), (a * 3.4, .18, self.Z(1.25)), (a * 3.6, .175, self.Z(1.12))]
                    path = G.resample(G.bezier(pts[0], pts[1], pts[2], pts[3], 8) + pts[4:], 10)
                    self.strand(path, .036, .012, self.w_hairback, None, 'hair', .5)
            else:
                n = 13 if not f else 15
                zend0 = self.Z(1.16 if not f else .92)
                for k in range(n):
                    t = k / (n - 1); a = deg(205 + 130 * t)
                    zend = zend0 - .05 * math.sin(math.pi * t) + .025 * ((k * 7) % 3 - 1)
                    lay = k % 2
                    zt = -.02 if not lay else -.045
                    p0 = self.head_point(a, math.acos(G.clamp(-zt / .118, -1, 1)), f)
                    p0 = G.add(p0, G.mul(G.norm((p0[0], p0[1] - .006, 0)), .01))
                    x0 = p0[0]; xe = x0 * (1.4 if not f else 2.1)
                    w0 = self.to_world(p0)
                    # path hugs the back of the robe
                    pts = [w0]
                    for zz in [w0[2] - .06, self.Z(1.52), self.Z(1.45), self.Z(1.38)] + [zend + (self.Z(1.38) - zend) * (1 - q / 4) for q in range(1, 5)]:
                        if zz > self.Z(1.47):
                            yb = w0[1] + .015 + self.P.get('hair_off', 0.0) * .7
                        else:
                            _, bb = self.robe_back(zz, x0)
                            yb = bb + .02 + .006 * lay + self.P.get('hair_off', 0.0)
                        frac = G.clamp((w0[2] - zz) / (w0[2] - zend))
                        pts.append((x0 + (xe - x0) * frac, yb, zz))
                    path = G.resample(pts, 8)
                    wd = .052 if not f else .056
                    self.strand(path, wd, wd * .45, self.w_hairback, None, 'hair', .45)
        if st == 'female':
            # hairpins (步摇): pin + dangling jade drops
            c = bun_c
            for s, ang in ((1, 25), (-1, -30)):
                a0 = self.to_world((s * .01, c[1] - .01, c[2] + .02)); a1 = self.to_world((s * .085, c[1] - .02, c[2] + .045))
                B.add_tube([a0, a1], .0028, 5, 'metal', 'head', None, None, True, True)
                self.ball(a1, (.009, .009, .009), 'jade', 'head')
                for q in range(2):
                    top = G.add(a1, (s * .006 * q, 0, -.006))
                    B.add_tube([top, G.add(top, (0, 0, -.05 - .02 * q))], .0012, 4, 'metal', 'head', None, None, False, False)
                    self.ball(G.add(top, (0, 0, -.055 - .02 * q)), (.0045, .0045, .007), 'jade', 'head')
            # flower/ribbon band around bun
            ring = [self.to_world((c[0] + .043 * math.cos(TAU * j / 14), c[1] + .037 * math.sin(TAU * j / 14), c[2] - .02)) for j in range(15)]
            B.add_tube(ring, .0055, 6, 'trim', 'head', None, None, False, False)

    def side_lock(self, s, f):
        """鬓发: 从太阳穴发际线起, 贴着颊侧、耳前垂下; 男到下颌下, 女顺重力落到锁骨/胸前(贴着衣面), 越往下越细。"""
        k = self.head_s
        pts = []
        Nq = 7
        th0 = deg(90 - s * 50); zh0 = self.hairline(th0) - .004
        for q in range(Nq + 1):
            t = q / Nq; z = zh0 + (-.088 - zh0) * t
            th = deg(90 - s * (50 + 20 * t))
            p = self.head_point(th, math.acos(G.clamp(-z / .118, -1, 1)), f)
            r = G.norm((p[0], p[1] - .006, 0))
            pts.append(self.to_world(G.add(p, G.mul(r, .0045 + .004 * t))))
        P1 = pts[-1]
        if not f:
            for zz in (-.11, -.13, -.15):
                pts.append((P1[0] + s * .002, P1[1] - .002, self.head_c[2] + zz * k))
        else:
            ztop = P1[2]; zend = self.Z(1.33)
            for q in range(1, 9):
                zz = ztop + (zend - ztop) * q / 8
                x = P1[0] * (1 + .25 * q / 8)
                y = P1[1]
                if zz < self.Z(1.53):
                    ry = self.robe_front(zz, x)
                    y = min(y, ry - .013)
                pts.append((x, y, zz))
        # smooth the kink where the lock meets the collar
        sm = [pts[0]] + [G.lerp3(G.lerp3(pts[i - 1], pts[i + 1], .5), pts[i], .5) for i in range(1, len(pts) - 1)] + [pts[-1]]
        path = G.resample(sm, 14 if f else 11)
        n = len(path); sides = []
        hc = self.head_c
        for i, p in enumerate(path):
            T = G.norm(G.sub(path[min(i + 1, n - 1)], path[max(i - 1, 0)]))
            r = G.norm((p[0] - hc[0], p[1] - hc[1] - .02, 0))
            sd = G.norm(G.cross(T, r)); sides.append(sd)
        w0 = .024 if f else .018
        wts = self.w_hairback if f else 'head'
        self.B.add_ribbon(path, sides, lambda t: w0 * (1 - t) ** .75 + .0025, 'hair', wts, lambda co: 1.0,
                          lambda i, u, v: A.hair_uv(u * .5 + (.3 if s > 0 else .7), v), curl=.22)

    def robe_front(self, z, x):
        best = None
        for j in range(40):
            p = self.robe_point(deg(25 + 130 * j / 39), z, 0, False)
            if best is None or abs(p[0] - x) < abs(best[0] - x): best = p
        return best[1]

    def wisps(self, f):
        """发际线上几缕碎发, 打破额前硬边。"""
        for a_deg, L, drift in ((33, .02, .9), (-36, .018, -.8)) + (((10, .014, .4),) if f else ()):
            th = deg(90 + a_deg); zh = self.hairline(th)
            pts = []
            for q in range(6):
                t = q / 5; z = zh + .006 - (L + .006) * t
                thq = th + deg(drift * 9 * t * t)
                p = self.head_point(thq, math.acos(G.clamp(-z / .118, -1, 1)), f)
                r = G.norm((p[0], p[1] - .006, 0))
                pts.append(self.to_world(G.add(p, G.mul(r, .0028 + .0012 * t))))
            n = len(pts); sides = []
            for i, p in enumerate(pts):
                T = G.norm(G.sub(pts[min(i + 1, n - 1)], pts[max(i - 1, 0)]))
                r = G.norm((p[0] - self.head_c[0], p[1] - self.head_c[1], 0))
                sides.append(G.norm(G.cross(T, r)))
            self.B.add_ribbon(pts, sides, lambda t: .004 * (1 - t) + .0006, 'hair', 'head', lambda co: 1.0,
                              lambda i, u, v: A.hair_uv(u * .2 + .4, .3 + .5 * v), curl=.1)

    def w_hairback(self, co):
        t = G.smooth(self.Z(1.62), self.Z(1.5), co[2])
        return {'head': 1 - t, 'chest': t} if t > 0 else {'head': 1.0}

    def robe_back(self, z, x):
        """back surface y at height z for lateral position x (approx)."""
        best = None
        for k in range(48):
            th = deg(200 + 140 * k / 47); p = self.robe_point(th, z, 0, False)
            if best is None or abs(p[0] - x) < abs(best[0] - x): best = p
        return best[0], best[1]

    # ================================================================== extras
    def build_beard(self):
        B = self.B; f = False
        for k in range(7):
            t = k / 6; x = (t - .5) * .05
            p0 = self.to_world(self.head_point(deg(90 + (t - .5) * 50), .45, f))
            p0 = G.add(p0, (0, -.004, 0))
            L = .16 - abs(t - .5) * .12
            path = [G.add(p0, (x * .3 * q, -.012 * math.sin(q * 2), -L * q)) for q in (0, .2, .4, .6, .8, 1)]
            self.strand(path, .02, .006, 'head', (1, 0, 0), 'hair', .3)
        for s in (1, -1):      # moustache
            p0 = self.to_world((s * .004, -.106, -.046))
            path = [G.add(p0, (s * .03 * q, .01 * q, -.025 * q * q)) for q in (0, .25, .5, .75, 1)]
            self.strand(path, .007, .003, 'head', None, 'hair', .2)

    def build_kasaya(self):
        B = self.B; Z = self.Z; N = 40
        ths = [TAU * j / N for j in range(N + 1)]
        def kline(th): return Z(1.30) + Z(.17) * math.cos(th)
        zs = [Z(z) for z in (.42, .55, .7, .85, .95, 1.0)]
        rows = []
        for z in zs + [None] * 8:
            pass
        rows = []
        for i in range(15):
            t = i / 14
            ring = []
            for th in ths[:-1]:
                zt = kline(th); zb = Z(.42 + .04 * math.sin(th * 2))
                z = zb + (zt - zb) * t
                off = .03 if z > Z(1.0) else .022
                ring.append(self.robe_point(th, z, off, True))
            rows.append(ring)

        def shade(co):
            th = math.atan2(-co[1], co[0]); s = th * .2 / .2
            gx = abs(math.sin(th * 9)); gz = abs(math.sin(co[2] * 22))
            return .78 + .22 * min(1, min(gx, gz) * 6)
        B.add_grid(rows, True, 'kasaya', None, self.w_robe, shade)
        # edge band along the diagonal
        pts = [(th, kline(th)) for th in ths]
        path = [self.robe_point(th, z, .034, False) for th, z in pts]
        B.add_tube(path, .009, 5, 'trim', self.w_robe, None, None, False, False)
        # gold ring clasp at left chest
        c, n = self.surf_frame(deg(55), Z(1.38), .04)
        self.disc(c, n, .022, .014, 'metal')
        # big prayer beads
        for k in range(24):
            a = TAU * k / 24; front = max(0.0, math.sin(a))
            pr, nr = self.surf_frame(a, Z(1.47) - Z(.21) * front ** 1.6, .036)
            big = k == 6
            r = .024 if big else .016
            self.ball(pr, (r, r, r), 'metal' if big else 'beads', 'chest', 4, 7)

    def build_hood(self):
        B = self.B; f = self.sex == 'f'
        cols = 30; rows = []
        for i in range(12):
            t = i / 11; ph = deg(28) + (math.pi - deg(28)) * t
            ring = []
            for j in range(cols + 1):
                a = deg(128 + (360 - 76) * j / cols)          # leave front opening 52..128 deg
                p = self.head_point(a, min(ph, math.pi - 1e-3), f, raw=True)
                cen = (0, .01, 0); rd = G.norm(G.sub(p, cen))
                q = G.add(p, G.mul(rd, .03 + .01 * (1 - t)))
                if t < .25:   # flare down onto shoulders
                    q = G.add(q, G.mul((rd[0], rd[1], 0), .06 * (.25 - t) * 4))
                    q = (q[0], q[1], q[2] - .04 * (.25 - t) * 4)
                ring.append(self.to_world(q))
            rows.append(ring)
        tip = rows[-1]
        B.add_grid(rows, False, 'cloak', None, 'head', None, False, False)
        # mantle over the shoulders
        Z = self.Z; N = 36; mr = []
        for (z, off) in ((1.5, .012), (1.475, .03), (1.45, .045), (1.41, .055), (1.35, .062), (1.29, .066)):
            mr.append([self.robe_point(TAU * j / N, Z(z) + .012 * math.sin(TAU * j / N * 5), off, False) for j in range(N)])
        B.add_grid(mr, True, lambda fi, c: 'trim' if c[2] < Z(1.30) else 'cloak', None, 'chest', None)

    def build_mask(self):
        """cloth veil over the lower face."""
        B = self.B; f = self.sex == 'f'; rows = []
        for i in range(8):
            t = i / 7; ph = deg(8) + deg(78) * t
            ring = []
            for j in range(15):
                a = deg(20 + 140 * j / 14)
                p = self.head_point(a, ph, f)
                rd = G.norm(G.sub(p, (0, .006, -.01)))
                ring.append(self.to_world(G.add(p, G.mul(rd, .004 + .006 * (1 - t)))))
            rows.append(ring)
        B.add_grid(rows, False, 'mask', None, 'head', None)

    def build_douli(self):
        """conical rain hat with a gauze veil at the back and sides."""
        B = self.B; N = 28; c = (0, .01, .1)
        rows = []
        for (r, z) in ((.002, .21), (.06, .175), (.14, .13), (.22, .09), (.27, .07)):
            rows.append([self.to_world((c[0] + r * math.cos(TAU * j / N), c[1] + r * math.sin(TAU * j / N), z)) for j in range(N)])
        B.add_grid(rows, True, 'straw', None, 'head', lambda co: .85 + .15 * abs(math.sin(math.atan2(co[1] - self.head_c[1], co[0]) * 14)))
        ring = [self.to_world((.272 * math.cos(TAU * j / N), c[1] + .272 * math.sin(TAU * j / N), .068)) for j in range(N + 1)]
        B.add_tube(ring, .006, 5, 'belt', 'head', None, None, False, False)
        if not self.P.get('veil'): return
        rows = []
        for k, dz in enumerate((0, -.08, -.16, -.22)):
            ring = []
            for j in range(23):
                a = deg(165 + 210 * j / 22)
                rr = .265 - .01 * k
                ring.append(self.to_world((rr * math.cos(a), c[1] + rr * math.sin(a), .068 + dz + .01 * math.sin(a * 9))))
            rows.append(ring)
        B.add_grid(rows, False, 'veil', None, 'head', lambda co: .9 + .1 * math.sin(co[0] * 80))

    def build_overcoat(self):
        """long open coat (大氅) over everything, standing collar."""
        B = self.B; Z = self.Z; N = 36; rows = []
        zs = [.05, .2, .4, .6, .8, .95, 1.06, 1.16, 1.26, 1.34, 1.4, 1.44, 1.47, 1.5, 1.545]
        for z in zs:
            ring = []
            for j in range(N + 1):
                a = deg(112 + (360 - 44) * j / N)
                off = .028 + (.03 * G.smooth(1.0, .1, z)) + (.02 if z > 1.38 else 0)
                ring.append(self.robe_point(a, Z(z), off, True))
            rows.append(ring)
        def role(fi, cen):
            th = (math.degrees(math.atan2(-cen[1], cen[0])) - 90) % 360
            return 'trim' if (th < 30 or th > 330 or cen[2] < Z(.12)) else 'cloak'
        B.add_grid(rows, False, role, lambda i, u, v: A.trim_uv(v * 12, u * 3 % 1), self.w_robe, lambda co: self.fold_shade(math.atan2(-co[1], co[0]) + .5, co[2]))

    def build_cape(self):
        B = self.B; Z = self.Z; rows = []
        for (z, a, by) in ((1.46, .17, .02), (1.3, .21, .05), (1.0, .24, .08), (.7, .26, .1), (.48, .27, .11)):
            ring = []
            for j in range(13):
                t = j / 12 - .5; th = deg(270 + t * 150)
                p = self.robe_point(th, Z(z), by, z < 1.0)
                ring.append(p)
            rows.append(ring)
        B.add_grid(rows, False, lambda fi, c: 'trim' if c[2] < Z(.52) else 'cloak', None, self.w_robe, None)

    # ================================================================== puppet
    def build_puppet(self):
        """wooden training puppet: jointed segments, all 'wood'."""
        B = self.B; Z = self.Z
        def seg(a, b, r0, r1, bone):
            B.add_tube([a, G.lerp3(a, b, .5), b], lambda t: r0 + (r1 - r0) * t, 8, 'wood', bone, lambda co: .9 + .1 * math.sin(co[2] * 60 + co[0] * 30), None, True, True)
        def joint(c, r, bone): self.ball(c, (r, r, r), 'wood', bone, 4, 8, .8)
        seg((0, 0, Z(.98)), (0, 0, Z(1.42)), .13, .16, 'chest')
        B.add_tube([(0, 0, Z(1.12)), (0, 0, Z(1.24))], .175, 10, 'belt', 'chest', None, None, False, False)
        seg((0, 0, Z(.92)), (0, 0, Z(1.0)), .14, .12, 'body')
        joint((0, 0, Z(1.5)), .05, 'head')
        self.ball(self.to_world((0, 0, .0)), (.085, .09, .11), 'wood', 'head', 8, 12, lambda co: .9 + .1 * math.sin(co[2] * 90))
        B.add_tube([self.to_world((0, -.088, .015)), self.to_world((0, -.1, .015))], .03, 8, 'mask', 'head', None, None, True, True)   # painted visor band
        for s in (1, -1):
            nm = 'L' if s > 0 else 'R'; S, E, W, d = self.arm[s]
            joint(S, .05, 'arm' + nm); seg(S, E, .045, .04, 'arm' + nm); joint(E, .04, 'fore' + nm); seg(E, W, .038, .032, 'fore' + nm)
            self.ball(G.add(W, G.mul(d, .06)), (.04, .03, .05), 'wood', 'hand' + nm, 4, 8)
            hip = (s * .095, 0, Z(.93)); knee = (s * .1, -.01, Z(.5)); ank = (s * .1, 0, Z(.08))
            joint(hip, .06, 'leg' + nm); seg(hip, knee, .06, .048, 'leg' + nm); joint(knee, .048, 'shin' + nm); seg(knee, ank, .045, .038, 'shin' + nm)
            B.add_tube([(s * .1, .05, .03), (s * .1, -.17, .03)], (.04, .03), 8, 'wood', 'shin' + nm, None, None, True, True, twist_up=(0, 0, 1))

    # ================================================================== first-person arm
    def build_fp_arm(self):
        """右手剑指 + 前臂袖, LP.Hand convention after export: wrist at origin, fingers +Z(unity), palm -Y, thumb -X.
        Blender frame for that: D=(0,-1,0), palm=(0,0,-1), thumb=(1,0,0)."""
        B = Builder(self.P['name'] + '_fp'); B.roles = self.B.roles; B.role_idx = self.B.role_idx
        B.bone('hand', None, (0, 0, 0))
        keep = self.B; self.B = B
        W = (0, 0, 0); D = (0, -1, 0); Pn = (0, 0, -1); Sd = (1, 0, 0)
        self.build_hand_hq(W, D, Pn, Sd, self.P.get('hand_r', 'sword'), 'hand')
        back = G.mul(D, -1)
        wide = self.P.get('sleeve', 'wide')

        def loft(dists, rad, M, role, uv, shade, fold=0.0, phase=0.0, tilt=0.0):
            """rings around the forearm axis (back direction) at the given distances; rad(t)->(r_sd, r_pn)."""
            rows = []
            for k, dd in enumerate(dists):
                t = k / (len(dists) - 1); r1, r2 = rad(t); ring = []
                for j in range(M):
                    a = TAU * j / M; f = 1 + fold * math.sin(5 * a + phase + 3 * t) * (.4 + .6 * t)
                    c = G.mul(back, dd + tilt * math.sin(a) * (1 - t))
                    ring.append(G.add(c, G.add(G.mul(Sd, math.cos(a) * r1 * f), G.mul(Pn, math.sin(a) * r2 * f))))
                rows.append(ring)
            B.add_grid(rows, True, role, uv, 'hand', shade)

        weave = lambda i, u, v: A.weave_uv(u * 3, .1 + .8 * v)
        if wide == 'narrow':
            loft([.012, .03, .1, .22, .36], lambda t: (.04 + .006 * t, .036 + .006 * t), 18, 'belt', weave, lambda co: .82 + .18 * G.smooth(.0, .05, co[1]), .03, 1.0)
            loft([.0, .022], lambda t: (.0415, .0375), 18, 'trim', lambda i, u, v: A.trim_uv(u * 3, v), None)
            loft([.06, .072], lambda t: (.0425, .0385), 18, 'trim', lambda i, u, v: A.trim_uv(u * 3, v), None)
        else:
            # 内衫袖口: 白色细布, 微褶, 腕口压一道滚边; 内壁暗面
            loft([.0, .025, .06, .1, .14, .19], lambda t: (.034 + .007 * math.sin(math.pi * min(1, t * 1.2)), .031 + .006 * math.sin(math.pi * min(1, t * 1.2))), 20, 'inner', weave,
                 lambda co: (.86 + .14 * G.smooth(.0, .03, co[1])) * (1 - .25 * G.smooth(.11, .17, co[1])), .1, .7)
            loft([-.004, .016], lambda t: (.0375, .0345), 20, 'trim', lambda i, u, v: A.trim_uv(u * 3, v), None)
            loft([.0, .03], lambda t: (.031, .028), 20, 'inner', None, .5)
            # 外袍宽袖: 抬手掐诀时顺重力滑向肘部, 袖口斜垂, 大褶; 袖口织锦滚边 + 内衬
            c0 = .13
            loft([c0, c0 + .028, c0 + .07, c0 + .16, c0 + .3, c0 + .46], lambda t: (.088 - .03 * t, .074 - .016 * t), 24,
                 lambda fi, c: 'trim' if fi < 24 else 'outer', lambda i, u, v: A.trim_uv(u * 5, .1 + .8 * v * 5) if i == 0 else A.weave_uv(u * 5, .1 + .8 * v),
                 lambda co: .78 + .22 * G.smooth(c0 + .4, c0 + .05, co[1]), .07, .4, .03)
            loft([c0 + .004, c0 + .07], lambda t: (.08 - .01 * t, .067 - .008 * t), 24, 'inner', None, .62, .03, .4, .03)
        self.B = keep
        return B

    def build_hand_hq(self, W, D, Pn, Sd, pose, wb, M=16, fsides=12, fsub=3):
        """精细手(第一人称与第三人称共用): 掌部放样(大鱼际/小鱼际/指节隆起), 指节粗细起伏, 指尖圆, 指甲提亮, 关节掌侧压暗。
        pose: sword 剑指 / palm 立掌 / grip 握剑 / fist 握拳 / relaxed 自然。左右手的 (Sd, Pn, D) 手性相反, 掌部网格按手性翻面。"""
        B = self.B; sc = .92 if self.sex == 'f' else 1.0
        mirror = G.dot(G.cross(Sd, Pn), D) > 0
        Lp = .09 * sc; g1 = lambda x: math.exp(-x * x)
        # (横向偏移, 三节长, 根部半径): 指头比旧版粗一些、短一些, 四指并起来与掌宽齐平
        fingers = [(.0255, (.042, .025, .019), .0100), (.0085, (.047, .028, .021), .0104),
                   (-.0090, (.044, .026, .020), .0099), (-.0255, (.034, .021, .017), .0088)]

        def spline(path, radii, sub=fsub):
            """Catmull-Rom 细分控制点: 关节处弯成小圆弧而不是折角(折角处管子会捏扁/开口, 看起来有棱有角)。返回 (点, 半径, 原控制点序号)。"""
            n = len(path); P2, R2, K2 = [], [], []
            for k in range(n - 1):
                p0, p1, p2, p3 = path[max(k - 1, 0)], path[k], path[k + 1], path[min(k + 2, n - 1)]
                for s_ in range(sub):
                    t = s_ / sub; t2, t3 = t * t, t * t * t
                    q = tuple(.5 * ((2 * p1[c]) + (-p0[c] + p2[c]) * t + (2 * p0[c] - 5 * p1[c] + 4 * p2[c] - p3[c]) * t2 + (-p0[c] + 3 * p1[c] - 3 * p2[c] + p3[c]) * t3) for c in range(3))
                    P2.append(q); R2.append(radii[k] + (radii[k + 1] - radii[k]) * t); K2.append(k + t)
            P2.append(path[-1]); R2.append(radii[-1]); K2.append(n - 1)
            return P2, R2, K2

        rows = []
        for t in (-.45, -.2, 0, .2, .4, .6, .75, .86, .93, .98, 1.02, 1.06):
            c = G.add(W, G.mul(D, Lp * t))
            if t < 0: wsd, hpn = sc * .027, sc * (.02 + .004 * t)
            else: wsd, hpn = sc * (.026 + .016 * G.smooth(-.05, .75, t)), sc * (.018 - .004 * min(t, 1.0))
            if t > .8:                                                                       # 指根处按椭圆收圆, 不留平切口/方角
                u = min(1.0, (t - .8) / .27); wsd *= math.sqrt(max(0.0, 1 - .5 * u * u)); hpn *= math.sqrt(max(0.0, 1 - .82 * u * u))
            ring = []
            for j in range(M):
                a = TAU * j / M; ca, sa = math.cos(a), math.sin(a)
                ex = math.copysign(abs(ca) ** .88, ca); ey = math.copysign(abs(sa) ** .92, sa)
                rs, rp = wsd * ex, hpn * ey
                bump = 0.0
                if t >= 0:
                    bump += .0095 * sc * g1((a - deg(38)) / .6) * g1((t - .28) / .25)        # 大鱼际(拇指根)
                    bump += .004 * sc * g1((a - deg(142)) / .5) * g1((t - .45) / .3)         # 小鱼际
                    if .82 < t <= 1.0 and sa < -.2:
                        for (o, _, _) in fingers: bump += .0036 * sc * g1((rs - o * sc) / .0065)  # 指节
                p = G.add(c, G.add(G.mul(Sd, rs + ca * bump), G.mul(Pn, rp + sa * bump)))
                ring.append(p)
            rows.append(ring)
        palm_back = G.mul(Pn, -1)
        B.add_grid(rows, True, 'skin', lambda i, u, v: A.tint_uv((.5 if i >= 9 else .35 if i == 8 else .22 if i == 7 else .12) * (1 - math.sin(TAU * u)) / 2 + .05, (1 - math.sin(TAU * u)) / 2), wb, lambda co: .93 + .1 * G.clamp(G.dot(co, palm_back) / .02), False, True, mirror)
        for i, (off, Ls, r) in enumerate(fingers):
            base = G.add(G.add(W, G.mul(D, Lp * .93)), G.mul(Sd, off * sc))
            if pose == 'sword': ang = (0, 4, 4) if i < 2 else (78, 96, 62)
            elif pose == 'palm': ang = (2, 4, 2)
            elif pose == 'grip': ang = (50 + i * 5, 74 + i * 3, 48)      # 握剑柄: 四指环握, 指尖回扣到掌侧
            elif pose == 'fist': ang = (84, 98, 64)
            else: ang = (18 + i * 6, 26 + i * 5, 16)
            path, radii, a, p = [base], [r * 1.08], 0, base
            prof = ((.5, .95), (1.0, .93), (.5, .86), (1.0, .86), (.5, .8), (.85, .77))
            dirv = D
            for k in range(3):
                a += ang[k]; dirv = G.add(G.mul(D, math.cos(deg(a))), G.mul(Pn, math.sin(deg(a))))
                if i >= 2 and pose == 'sword': dirv = G.norm(G.add(dirv, G.mul(Sd, .1)))
                if pose in ('grip', 'fist', 'relaxed'): dirv = G.norm(G.add(dirv, G.mul(Sd, .05 * (1.5 - i))))      # 指尖略向中指收拢
                for fr, rr in prof[k * 2:k * 2 + 2]:
                    path.append(G.add(p, G.mul(dirv, Ls[k] * sc * fr))); radii.append(r * rr)
                p = G.add(p, G.mul(dirv, Ls[k] * sc))
            # 圆指尖(半球收口)
            path.append(G.add(p, G.mul(dirv, .0045 * sc))); radii.append(r * .66)
            path.append(G.add(p, G.mul(dirv, .0075 * sc))); radii.append(r * .4)
            path.append(G.add(p, G.mul(dirv, .0088 * sc))); radii.append(r * .12)
            tip = path[-4]; nail_dir = G.mul(Pn, -1); joints = path[2:-4:2]
            if (i >= 2 and pose == 'sword') or pose in ('grip', 'fist'):
                nail_dir = G.norm(G.cross(dirv, Sd)); nail_dir = nail_dir if G.dot(nail_dir, G.mul(Pn, -1)) > -.2 else G.mul(nail_dir, -1)
            sp, sr, sk = spline(path, radii)

            def fshade(co, tip=tip, nail_dir=nail_dir, joints=joints, r=r):
                d = G.sub(co, tip); s = 1.0
                if G.length(d) < .012 * sc and G.dot(d, nail_dir) > .35 * r: s = 1.1         # 指甲
                for q in joints:                                                             # 关节掌侧褶
                    e = G.sub(co, q)
                    if G.length(e) < .0055 and G.dot(e, Pn) > .3 * r: s = min(s, .88)
                return s
            nn = len(sp)
            B.add_tube(sp, lambda t, rd=sr, n=nn: (rd[int(round(t * (n - 1)))] * sc * .86, rd[int(round(t * (n - 1)))] * sc), fsides, 'skin', wb, fshade,
                       lambda i, u, v, sk=sk: A.tint_uv(.85 if sk[i] >= 6 else (.12 + .5 * (1 - math.cos(TAU * u)) / 2 if abs(sk[i] - round(sk[i] / 2) * 2) < .34 and sk[i] < 5 else .12), (1 - math.cos(TAU * u)) / 2), False, True, twist_up=Pn)
        tb = G.add(G.add(G.add(W, G.mul(D, .016 * sc)), G.mul(Sd, .026 * sc)), G.mul(Pn, .010 * sc))
        if pose == 'sword': dirs = [G.norm(G.add(G.add(G.mul(D, .7), G.mul(Sd, .45)), G.mul(Pn, .55))), G.norm(G.add(G.add(G.mul(D, .55), G.mul(Sd, -.25)), G.mul(Pn, .8))), G.norm(G.add(G.mul(D, .25), G.mul(Sd, -.9)))]
        elif pose in ('grip', 'fist'): dirs = [G.norm(G.add(G.add(G.mul(D, .72), G.mul(Sd, .4)), G.mul(Pn, .58))), G.norm(G.add(G.add(G.mul(D, .62), G.mul(Sd, -.12)), G.mul(Pn, .78))), G.norm(G.add(G.add(G.mul(D, .45), G.mul(Sd, -.8)), G.mul(Pn, .4)))]
        else: dirs = [G.norm(G.add(G.add(G.mul(D, .75), G.mul(Sd, .45)), G.mul(Pn, .35))), G.norm(G.add(G.mul(D, .85), G.mul(Pn, .5))), G.norm(G.add(G.mul(D, .7), G.mul(Pn, .7)))]
        # 拇指: 根部粗(并入大鱼际), 三节逐渐收细, 圆指尖
        path, radii, p = [tb], [.0165], tb
        for k, (L, rs) in enumerate(((.044, (.0152, .0128)), (.031, (.0118, .0112)), (.024, (.0106, .0096)))):
            path.append(G.add(p, G.mul(dirs[k], L * sc * .5))); radii.append(rs[0])
            p = G.add(p, G.mul(dirs[k], L * sc)); path.append(p); radii.append(rs[1])
        path.append(G.add(p, G.mul(dirs[2], .0045 * sc))); radii.append(.0068)
        path.append(G.add(p, G.mul(dirs[2], .0078 * sc))); radii.append(.0042)
        path.append(G.add(p, G.mul(dirs[2], .0092 * sc))); radii.append(.0012)
        sp, sr, sk = spline(path, radii); nn = len(sp)
        B.add_tube(sp, lambda t, rd=sr, n=nn: (rd[int(round(t * (n - 1)))] * sc * .88, rd[int(round(t * (n - 1)))] * sc), fsides, 'skin', wb, None,
                   lambda i, u, v, sk=sk: A.tint_uv(.8 if sk[i] >= 6 else (.4 if 1.66 < sk[i] < 4.34 and abs(sk[i] - round(sk[i] / 2) * 2) < .34 else .15), (1 - math.cos(TAU * u)) / 2), False, True, twist_up=Pn)

    # ================================================================== assemble
    def build(self):
        P = self.P
        if P.get('kind') == 'puppet':
            self.build_puppet(); return self.B
        self.build_legs()
        self.build_robe()
        if P.get('kasaya'): self.build_kasaya()
        if P.get('overcoat'): self.build_overcoat()
        if P.get('cape'): self.build_cape()
        self.build_arms()
        self.build_head()
        self.build_hair()
        if P.get('beard'): self.build_beard()
        if P.get('hood'): self.build_hood()
        if P.get('mask'): self.build_mask()
        if P.get('douli'): self.build_douli()
        return self.B
