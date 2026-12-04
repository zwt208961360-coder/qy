"""凡人群众低模 (crowd LOD): 士兵/弓手/军官/百姓 + 战马 + 兵器.

Same conventions as body.py: Blender coords, Z up, faces -Y, character's LEFT is +X, metres.
Humans reuse Char's skeleton (setup_bones) unchanged so one set of procedural animations drives every humanoid.

 Mortal(P)  P['lod']='crowd' (body.Char(P) dispatches here), P['outfit'] in
            soldier / archer / officer / civ_m / civ_f / elder / child
 Horse(P)   P['kind']='horse'   own skeleton (body neck head legFL shinFL legFR shinFR legBL shinBL legBR shinBR tail)
 Weapon(P)  P['kind']='weapon', P['weapon'] in jian dao spear glaive bow shield_round shield_tower arrow
            one bone 'w' at the origin, every UV = WHITE_UV (pure vertex colour).

Recolour keys (runtime Look):  outer = armour plates / civilian outer jacket,  robe = robe / skirt / under-tunic /
trousers cloth,  trim = lacing, edging, plume, tassel, cape, horse caparison,  belt = belt / sash / caparison border.
"""
import math
from . import geom as G
from . import atlas as A
from .body import Char, TAU, deg
from .builder import Builder, WHITE_UV


def lerp(a, b, t): return a + (b - a) * t


def orient(B, f0, center=None):
    """make the faces added since index f0 point away from their centroid (outward, right-hand rule)."""
    F = B.F[f0:]
    if not F: return
    if center is None:
        idx = set(i for f in F for i in f); n = len(idx)
        center = (sum(B.V[i][0] for i in idx) / n, sum(B.V[i][1] for i in idx) / n, sum(B.V[i][2] for i in idx) / n)
    tot = 0.0
    for f in F:
        p0 = B.V[f[0]]; nn = (0.0, 0.0, 0.0)
        for k in range(1, len(f) - 1): nn = G.add(nn, G.cross(G.sub(B.V[f[k]], p0), G.sub(B.V[f[k + 1]], p0)))
        fc = (sum(B.V[i][0] for i in f) / len(f), sum(B.V[i][1] for i in f) / len(f), sum(B.V[i][2] for i in f) / len(f))
        tot += G.dot(nn, G.sub(fc, center))
    if tot < 0:
        for i in range(f0, len(B.F)):
            B.F[i] = tuple(reversed(B.F[i])); B.FUV[i] = tuple(reversed(B.FUV[i]))


# ====================================================================== humans
class Mortal(Char):
    def __init__(self, P):
        Char.__init__(self, P)
        self.lk = P.get('limb', 1.0)                   # limb thickness / hand size scale (children)
        self._rk = None
        hs = P.get('head_scale')
        if hs:
            f = self.sex == 'f'
            self.head_s = hs * (.965 if f else 1.0)
            self.head_c = (0, -.004, self.Z(1.52) + .145 * hs + (.004 if f else 0))
        hu = P.get('hunch', 0.0)
        if hu: self.head_c = (0, self.head_c[1] - .045 * hu, self.head_c[2] - .03 * hu)

    def setup_roles(self):
        Char.setup_roles(self)
        C = self.P['colors']; B = self.B
        def c(k, d): return C.get(k, d)
        B.role('plate', c('plate', (.11, .1, .1)), 'metal', 'outer')        # armour plates (lacquer)
        B.role('jacket', c('jacket', (.36, .38, .44)), 'cloth', 'outer')    # civilian outer jacket / robe
        B.role('robe', c('robe', (.4, .1, .1)), 'cloth', 'robe')            # under-tunic / skirt
        B.role('legs', c('legs', c('robe', (.5, .46, .4))), 'cloth', 'robe')  # trousers that follow the robe palette
        B.role('lace', c('lace', (.52, .12, .11)), 'silk', 'trim')          # lamellar lacing, edging
        B.role('plume', c('plume', (.6, .09, .07)), 'cloth', 'trim')        # 红缨 / plume
        B.role('cape', c('cape', (.42, .07, .07)), 'cloth', 'trim')
        B.role('wrap', c('wrap', (.7, .66, .58)), 'cloth', None)             # leg wraps
        B.role('leather', c('leather', (.26, .17, .1)), 'cloth', None)
        B.role('iron', c('iron', (.36, .36, .37)), 'metal', None)
        B.role('fletch', c('fletch', (.86, .84, .78)), 'cloth', None)
        B.role('headcloth', c('headcloth', (.14, .13, .12)), 'cloth', None)

    def robe_keys(self):
        if self._rk is None:
            keys = Char.robe_keys(self); fl = self.P.get('flare', 1.0); out = []
            for z, (a, bf, bb) in keys:
                t = G.smooth(1.0, .3, z); k = 1 + (fl - 1) * t; k2 = 1 + (fl - 1) * t * .6
                out.append((z, (a * k, bf * k2, bb * k2)))
            self._rk = out
        return self._rk

    # ------------------------------------------------------------------ helpers
    def w_panel(self, s):
        """armour skirt panel that belongs to one leg (no stretching across the front slit)."""
        def f(co): return self.w_skirt((s * max(abs(co[0]), .08), co[1], co[2]))
        return f

    def w_cape(self, co):
        t = G.smooth(self.Z(1.05), self.Z(1.3), co[2])
        return {'chest': t, 'body': 1 - t} if t < 1 else {'chest': 1.0}

    def shell(self, segs, N=20, fold=.05, weights=None):
        """segs: [(z_frac, off, role_of_band_above)] bottom->top; one closed grid hugging robe_point."""
        B = self.B; Z = self.Z; rows, roles = [], []
        for (z, off, r) in segs:
            rows.append([self.robe_point(TAU * j / N, Z(z), off, False) for j in range(N)]); roles.append(r)

        def shade(co):
            th = math.atan2(-co[1], co[0]); zz = co[2] / self.h
            return 1 + fold * math.sin(th * 5 + .7) * G.smooth(1.0, .3, zz)
        f0 = len(B.F)
        B.add_grid(rows, True, lambda fi, c: roles[fi // N], None, weights or self.w_robe, shade)
        orient(B, f0)

    def lamellar(self, surf, nrows, ncols, closed, weights, flare=.011, lace=.16, stripe=.07, plate='plate', lacer='lace'):
        """札甲: rows of plates; each row = lacing band + plate band (flaring out at its lower edge) + tuck step.
        surf(u, v, out): u 0 top .. 1 bottom, v 0..1 across, out = extra outward offset."""
        B = self.B; rows, rsh, froles = [], [], []
        cols = ncols if closed else ncols + 1
        for r in range(nrows):
            u0, u1 = r / nrows, (r + 1) / nrows; ul = u0 + (u1 - u0) * lace
            for (u, o, sh) in ((u0, 0.0, .7), (ul, .002, .84), (u1, flare, 1.14)):
                rows.append([surf(u, j / ncols, o) for j in range(cols)]); rsh.append(sh)
            froles += [lacer, plate, plate]
        froles = froles[:-1]
        f0 = len(B.F)
        base = B.add_grid(rows, closed, lambda fi, c: froles[fi // ncols], None, weights, None)
        orient(B, f0)
        for i in range(len(rows)):
            for j in range(cols):
                st = (1 + stripe if j % 2 else 1 - stripe) if rsh[i] > .8 else 1.0
                B.S[base + i * cols + j] *= rsh[i] * st
        return base

    def hand_frame(self, s):
        S, E, W, d = self.arm[s]
        Pn = G.norm((-s, 0, 0)); Pn = G.norm(G.sub(Pn, G.mul(d, G.dot(Pn, d))))
        Sd = G.norm(G.cross(d, Pn))
        if Sd[1] > 0: Sd = G.mul(Sd, -1)
        return W, d, Pn, Sd

    # ------------------------------------------------------------------ legs
    def build_legs_lo(self, boots='high'):
        B = self.B; Z = self.Z; lk = self.lk
        for s in (1, -1):
            nm = 'L' if s > 0 else 'R'
            hip = (s * .095 * self.w, 0, Z(.95)); knee = (s * .1 * self.w, -.01, Z(.5)); ank = (s * .102 * self.w, .0, Z(.1))
            path = [hip, G.lerp3(hip, knee, .5), G.add(knee, (0, 0, .04)), G.sub(knee, (0, 0, .04)), G.lerp3(knee, ank, .5), ank]
            rr = [.07, .062, .052, .05, .046, .04]
            kz = knee[2]

            def wl(co, nm=nm, kz=kz):
                t = G.smooth(kz + .05, kz - .05, co[2]); return {'leg' + nm: 1 - t, 'shin' + nm: t} if 0 < t < 1 else {('shin' if t >= 1 else 'leg') + nm: 1.0}
            f0 = len(B.F)
            B.add_tube(path, lambda t, rr=rr: rr[min(5, int(round(t * 5)))] * lk, 7, self.P.get('pants_role', 'pants'), wl, None, None, False, False)
            orient(B, f0)
            x = ank[0]
            if boots == 'high':
                top = Z(self.P.get('boot_top', .44))
                f0 = len(B.F)
                B.add_tube([(x, -.004, top), (x, .0, (top + .1) / 2), (x, .004, .1)], lambda t: (.054 - .006 * t) * lk, 8, 'boot', 'shin' + nm, lambda co: .9 + .1 * G.smooth(.1, .3, co[2]), None, False, False)
                B.add_tube([(x, -.004, top + .012), (x, -.004, top - .016)], .058 * lk, 8, 'leather', 'shin' + nm, None, None, False, False)
                orient(B, f0, (x, 0, (top + .1) / 2))
            elif boots == 'wrap':
                f0 = len(B.F)
                B.add_tube([(x, -.003, Z(.42)), (x, .0, Z(.26)), (x, .003, .08)], lambda t: (.05 - .008 * t) * lk, 7, 'wrap', 'shin' + nm, lambda co: .86 + .14 * abs(math.sin(co[2] * 70)), None, False, False)
                orient(B, f0, (x, 0, Z(.25)))
            # foot / shoe
            rows = []
            for (yy, zb, ht, ww) in ((.055, 0, .085, .034), (.02, 0, .095, .042), (-.06, 0, .066, .045), (-.15, 0, .042, .039), (-.2, .008, .024, .024)):
                rows.append([(x + math.cos(TAU * j / 8) * ww * lk, yy * lk, zb + ht * lk * .5 + math.sin(TAU * j / 8) * ht * lk * .5 + .006) for j in range(8)])
            f0 = len(B.F)
            B.add_grid(rows, True, lambda fi, c: 'sole' if c[2] < .012 else 'boot', None, 'shin' + nm, None, True, True)
            orient(B, f0)

    # ------------------------------------------------------------------ arms + hands
    def build_arms_lo(self, role='robe', bracer=False, flare=0.0, cuff=None):
        B = self.B; lk = self.lk
        for s in (1, -1):
            S, E, W, d = self.arm[s]; nm = 'L' if s > 0 else 'R'
            L1 = G.length(G.sub(E, S))
            dist = [-.035, .1, L1 - .035, L1 + .045, L1 + .15, L1 + .245]
            path = [G.add(S, G.mul(d, q)) for q in dist]
            n = len(path)

            def rad(t, fl=flare):
                return ((.056 - .012 * t + fl * t ** 2) * lk, (.052 - .01 * t + fl * .6 * t ** 2) * lk)
            f0 = len(B.F)
            B.add_tube(path, rad, 8, role, self.w_arm(s), lambda co: 1.0, None, False, False, twist_up=(0, -1, 0))
            orient(B, f0, None)
            if bracer:
                f0 = len(B.F)
                B.add_tube([G.add(W, G.mul(d, -.135)), G.add(W, G.mul(d, -.07)), G.add(W, G.mul(d, -.004))], lambda t: ((.05 + .004 * t) * lk, (.047 + .004 * t) * lk), 8, 'plate', self.w_arm(s),
                           lambda co: 1.0, None, False, True, twist_up=(0, -1, 0))
                B.add_tube([G.add(W, G.mul(d, -.14)), G.add(W, G.mul(d, -.125))], (.054 * lk, .051 * lk), 8, 'lace', self.w_arm(s), None, None, False, False, twist_up=(0, -1, 0))
                orient(B, f0, G.add(W, G.mul(d, -.07)))
            elif cuff:
                f0 = len(B.F)
                rr = rad(1.0)
                B.add_tube([G.add(W, G.mul(d, -.03)), G.add(W, G.mul(d, -.004))], (rr[0] + .003, rr[1] + .003), 8, cuff, self.w_arm(s), None, None, False, False, twist_up=(0, -1, 0))
                orient(B, f0, W)
            pose = self.P.get('hand_r' if s < 0 else 'hand_l', 'fist')
            self.hand_lo(s, pose)

    def hand_lo(self, s, pose):
        """mitten hand: palm block + curled finger mass + thumb nub (~55 verts). pose fist/grip or open/relaxed."""
        B = self.B; nm = 'L' if s > 0 else 'R'
        W, D, Pn, Sd = self.hand_frame(s)
        sc = (.92 if self.sex == 'f' else 1.0) * self.lk
        fist = pose in ('fist', 'grip')
        L = (.088 if fist else .1) * sc
        prof = [(-.05, .024, .019, 0), (.3, .031, .019, 0), (.62, .034, .02, .003 if fist else 0),
                (.86, .032, .03 if fist else .016, .011 if fist else .003), (1.0, .022, .022 if fist else .011, .012 if fist else .004)]
        if not fist: prof[3] = (.86, .029, .014, .004); prof.append((1.08, .016, .008, .006))
        rows = []
        for (t, ws, hp, cp) in prof:
            c = G.add(G.add(W, G.mul(D, L * t)), G.mul(Pn, cp * sc))
            rows.append([G.add(c, G.add(G.mul(Sd, math.cos(TAU * j / 8) * ws * sc), G.mul(Pn, math.sin(TAU * j / 8) * hp * sc))) for j in range(8)])

        def sh(co): return .92 + .1 * G.clamp(G.dot(G.sub(co, W), G.mul(Pn, -1)) / .02)
        f0 = len(B.F)
        B.add_grid(rows, True, 'skin', None, 'hand' + nm, sh, False, True)
        orient(B, f0)
        # thumb
        tb = G.add(G.add(G.add(W, G.mul(D, .022 * sc)), G.mul(Sd, .024 * sc)), G.mul(Pn, .008 * sc))
        if fist: dv = G.norm(G.add(G.add(G.mul(D, .7), G.mul(Pn, .55)), G.mul(Sd, -.25)))
        else: dv = G.norm(G.add(G.add(G.mul(D, .8), G.mul(Pn, .3)), G.mul(Sd, .25)))
        f0 = len(B.F)
        B.add_tube([tb, G.add(tb, G.mul(dv, .028 * sc)), G.add(tb, G.mul(dv, .05 * sc))], lambda t: (.013 - .004 * t) * sc, 6, 'skin', 'hand' + nm, None, None, False, True)
        orient(B, f0, G.add(tb, G.mul(dv, .025 * sc)))

    # ------------------------------------------------------------------ head
    def head_point_lo(self, th, ph):
        """smooth version of Char.head_point: skull, jaw, soft brow / nose / cheeks / chin (no detail finer than the grid)."""
        k = self.head_s; f = self.sex == 'f'
        rx, ryf, ryb, rz = .076, .094, .104, .118
        dx = math.sin(ph) * math.cos(th); dy = -math.sin(ph) * math.sin(th); dz = -math.cos(ph)
        x = rx * dx; y = (ryf if dy < 0 else ryb) * dy + .006; z = rz * dz
        jt = G.smooth(-.005, -.112, z)
        x *= 1 - (.30 if not f else .36) * jt
        if y > 0: y *= 1 - .5 * G.smooth(-.02, -.11, z)
        if y > 0 and z > -.03: y *= 1 + .05 * G.smooth(-.03, .06, z)
        front = G.clamp(-dy * 1.6); ax = abs(x)
        if front > 0:
            off = .004 * G.gauss(x * x, .03) * G.smooth(-.1, -.06, z)
            off += .006 * G.gauss((ax - .027) ** 2, .016) * G.gauss((z - .032) ** 2, .01)          # brow
            off -= .007 * G.gauss((ax - .03) ** 2, .013) * G.gauss((z - .012) ** 2, .01)           # sockets
            off += (.018 if not f else .015) * G.gauss(x * x, .011) * G.smooth(.03, .0, z) * G.smooth(-.052, -.036, z)   # nose
            off += .005 * G.gauss((ax - .047) ** 2, .013) * G.gauss((z + .002) ** 2, .013)         # cheekbones
            off += .004 * G.gauss(x * x, .016) * G.gauss((z + .058) ** 2, .009)                    # lips
            off += (.007 if not f else .005) * G.gauss(x * x, .018) * G.gauss((z + .094) ** 2, .011)   # chin
            y -= off * front
        if not f:
            x += math.copysign(.0075 * G.gauss((ax - .056) ** 2, .012) * G.gauss((z + .072) ** 2, .016), x)
        return (x * k, y * k, z * k)

    def head_rings(self):
        return [-.108, -.094, -.078, -.06, -.044, -.03, -.012, .008, .03, .056, .08, .1, .113]

    def build_head_lo(self, cols=16):
        B = self.B
        th, _ = self.head_grid(cols, 8)
        phs = [math.acos(G.clamp(-z / .118, -1, 1)) for z in self.head_rings()]
        rows = [[self.to_world(self.head_point_lo(a, p)) for a in th] for p in phs]
        verts = [p for r in rows for p in r]; R, N = len(rows), len(th); faces = []
        for i in range(R - 1):
            for j in range(N):
                j2 = (j + 1) % N; a, b, c, d = i * N + j, i * N + j2, (i + 1) * N + j2, (i + 1) * N + j
                faces.append((a, d, c, b))
        bot = len(verts); verts.append(self.to_world(self.head_point_lo(0, 0)))
        top = len(verts); verts.append(self.to_world(self.head_point_lo(0, math.pi)))
        for j in range(N):
            j2 = (j + 1) % N; faces.append((j2, j, bot)); faces.append(((R - 1) * N + j, (R - 1) * N + j2, top))
        hc = self.head_c
        uvs = [tuple(A.face_uv((verts[q][0] - hc[0]) / self.head_s, (verts[q][2] - hc[2]) / self.head_s) for q in fc) for fc in faces]
        f0 = len(B.F)
        B.add_mesh(verts, faces, 'face', uvs, 'head', None)
        orient(B, f0, hc)
        # neck
        nr = (.047 if self.sex != 'f' else .04) * self.P.get('neck', 1.0)
        f0 = len(B.F)
        B.add_tube([(0, .012, self.Z(1.45)), (0, .01, self.Z(1.53)), (hc[0], hc[1] + .006, hc[2] - .06 * self.head_s)], lambda t: (nr * (1 - .08 * t), nr * 1.05 * (1 - .08 * t)), 8, 'skin',
                   lambda co: {'head': G.smooth(self.Z(1.5), self.Z(1.56), co[2]), 'chest': 1 - G.smooth(self.Z(1.5), self.Z(1.56), co[2])}, None, None, False, False, twist_up=(0, -1, 0))
        orient(B, f0, (0, 0, self.Z(1.5)))

    def build_ears_lo(self):
        k = self.head_s
        for s in (1, -1):
            c = self.to_world((s * .074 * k, .012 * k, -.004 * k))
            f0 = len(self.B.F)
            self.ball(c, (.008 * k, .014 * k, .025 * k), 'skin', 'head', 3, 6)
            orient(self.B, f0)

    # ------------------------------------------------------------------ hair + headgear
    def hair_cap_lo(self, role='hair', thick=.009, puff=.008, cols=16, Nr=5, lift=0.0):
        B = self.B; ths = [math.pi / 2 + TAU * j / cols for j in range(cols)]; rows = []
        for i in range(Nr):
            t = i / (Nr - 1); ring = []
            for a in ths:
                zh = self.hairline(a) + lift
                ph0 = math.acos(G.clamp(-zh / .118, -1, 1)); p_ = ph0 + (math.pi - ph0) * (t ** .85)
                p = self.head_point_lo(a, min(p_, math.pi - 1e-3))
                rd = G.norm(G.sub(p, (0, .006 * self.head_s, -.01 * self.head_s)))
                ring.append(self.to_world(G.add(p, G.mul(rd, (thick * (.15 + .85 * G.smooth(0, .4, t)) + puff * t * t) * self.head_s))))
            rows.append(ring)
        f0 = len(B.F)
        if role == 'hair': B.add_grid(rows, True, role, lambda i, u, v: A.hair_uv(u * 9, 1 - v), 'head', None, False, True, flip=True)
        else: B.add_grid(rows, True, role, None, 'head', lambda co: .9 + .1 * math.sin(co[0] * 90 + co[2] * 40), False, True, flip=True)
        orient(B, f0, self.head_c)

    def bun_lo(self, c, r, role='hair'):
        rows = []
        k = self.head_s
        for i in range(6):
            ph = math.pi * i / 5
            rows.append([self.to_world((c[0] * k + r[0] * k * math.sin(ph) * math.cos(TAU * j / 8), c[1] * k + r[1] * k * math.sin(ph) * math.sin(TAU * j / 8), c[2] * k - r[2] * k * math.cos(ph))) for j in range(8)])
        f0 = len(self.B.F)
        self.B.add_grid(rows, True, role, (lambda i, u, v: A.hair_uv(u * 3 + v, .3 + .4 * v)) if role == 'hair' else None, 'head', None)
        orient(self.B, f0)

    def strand_lo(self, path, w0, w1, weights, role='hair', curl=.3, sd=None):
        sides = []
        for i in range(len(path)):
            T = G.norm(G.sub(path[min(i + 1, len(path) - 1)], path[max(i - 1, 0)]))
            s_ = sd if sd else G.norm(G.cross(T, (0, -1, 0)) if abs(T[1]) < .9 else (1, 0, 0))
            sides.append(G.norm(G.sub(s_, G.mul(T, G.dot(s_, T)))))
        uv = (lambda i, u, v: A.hair_uv(u * .6, v)) if role == 'hair' else None
        return self.B.add_ribbon(path, sides, lambda t: w0 + (w1 - w0) * t, role, weights, lambda co: 1.0, uv, curl=curl)

    def build_helmet(self, flaps=True, top='tassel', light=False):
        """兜鍪: domed iron helmet, raised brow band, 顿项 neck / cheek flaps (lamellar), finial + 红缨 or tall plume."""
        B = self.B; k = self.head_s; cols = 16
        ths = [math.pi / 2 + TAU * j / cols for j in range(cols)]

        def brim(a):
            d = abs(((math.degrees(a) - 90) + 180) % 360 - 180)
            return G.catmull([(0, .056), (50, .046), (95, .014), (180, -.012)], d)

        def P_(a, t, off):
            zb = brim(a); ph0 = math.acos(G.clamp(-zb / .118, -1, 1)); ph = ph0 + (math.pi - 1e-3 - ph0) * t
            p = self.head_point_lo(a, ph)
            rd = G.norm(G.sub(p, (0, .006 * k, -.02 * k)))
            q = G.add(p, G.mul(rd, off * k))
            return self.to_world((q[0], q[1], q[2] + .012 * k * t ** 2))
        hl = 1.0 if not light else .8
        rings = [(0.0, .03), (.13, .03), (.13, .02), (.4, .024 * hl + .002), (.68, .024 * hl), (.88, .02), (1.0, .015)]
        rows = [[P_(a, t, o) for a in ths] for (t, o) in rings]
        roles = ['metal', 'iron', 'plate', 'plate', 'plate', 'plate']
        f0 = len(B.F)
        base = B.add_grid(rows, True, lambda fi, c: roles[min(fi // cols, len(roles) - 1)], None, 'head', None, False, True)
        orient(B, f0, self.head_c)
        for i, (t, o) in enumerate(rings):            # vertical ribs: alternate panel shading on the dome
            for j in range(cols):
                if t >= .13 and o < .03: B.S[base + i * cols + j] *= (.86 if j % 2 else 1.08)
        # peak / brim visor at the front (light helmet: a narrow brim all round)
        if light:
            ring_in = [P_(a, 0.0, .028) for a in ths]
            ring_out = [G.add(p, G.mul(G.norm((p[0] - self.head_c[0], p[1] - self.head_c[1], 0)), .03 * k)) for p in ring_in]
            ring_out = [(p[0], p[1], p[2] - .012 * k) for p in ring_out]
            f0 = len(B.F); B.add_grid([ring_in, ring_out], True, 'iron', None, 'head', None); orient(B, f0, G.add(self.head_c, (0, 0, .2)))
        # finial
        tp = P_(0, 1.0, .015)
        f0 = len(B.F)
        B.add_tube([tp, G.add(tp, (0, 0, .03 * k)), G.add(tp, (0, 0, .045 * k))], lambda t: (.012 - .006 * t) * k, 6, 'metal', 'head', None, None, False, True)
        orient(B, f0, G.add(tp, (0, 0, .02 * k)))
        if top == 'tassel':
            c = G.add(tp, (0, 0, .045 * k)); rows = []
            for (dz, r) in ((.004, .004), (.0, .02), (-.022, .04), (-.045, .05), (-.06, .046)):
                rows.append([G.add(c, (r * k * math.cos(TAU * j / 10), r * k * math.sin(TAU * j / 10), dz * k)) for j in range(10)])
            f0 = len(B.F)
            B.add_grid(rows, True, 'plume', None, 'head', lambda co: .78 + .3 * abs(math.sin(math.atan2(co[1] - c[1], co[0] - c[0]) * 5)), True, False)
            orient(B, f0, G.add(c, (0, 0, -.03 * k)))
        elif top == 'plume':
            c = G.add(tp, (0, 0, .04 * k))
            path = [c, G.add(c, (0, .01 * k, .06 * k)), G.add(c, (0, .04 * k, .12 * k)), G.add(c, (0, .1 * k, .15 * k)), G.add(c, (0, .17 * k, .13 * k)), G.add(c, (0, .22 * k, .08 * k))]
            f0 = len(B.F)
            B.add_tube(path, lambda t: (.018 + .03 * math.sin(math.pi * min(1, t * 1.2)) ** .7) * k * (1 - .7 * t), 8, 'plume', 'head',
                       lambda co: .8 + .25 * abs(math.sin(co[0] * 160)), None, True, True, twist_up=(1, 0, 0))
            orient(B, f0, G.add(c, (0, .1 * k, .1 * k)))
        if flaps:
            # 顿项: lamellar flaps around back + sides, cheek guards forward to ~45deg off the face centre
            a0, a1 = deg(90 + 48), deg(90 + 360 - 48)

            def surf(u, v, o):
                a = lerp(a0, a1, v)
                d = abs(((math.degrees(a) - 90) + 180) % 360 - 180)
                zt = brim(a) - .004
                zbot = lerp(-.105, -.15, G.smooth(60, 120, d))
                p = self.head_point_lo(a, math.acos(G.clamp(-zt / .118, -1, 1)))
                rd = G.norm((p[0], p[1] - .006 * k, 0))
                q = G.add(p, G.mul(rd, (.026 + .045 * u ** 1.3 + o) * k))
                return self.to_world((q[0], q[1], lerp(zt, zbot, u) * k))
            self.lamellar(surf, 2, 12, False, 'head', flare=.01, plate='plate', lacer='lace')

    def build_headwrap(self, role='headcloth', knot=True, tails=True):
        """幞头/头巾: cloth wrapped over the hair, knot on top-back, two short tails hanging behind."""
        self.hair_cap_lo(role, thick=.014, puff=.016, lift=-.004)
        k = self.head_s
        if knot: self.bun_lo((0, .03, .118), (.034, .032, .03), role)
        if tails:
            for s in (1, -1):
                p0 = self.to_world((s * .012 * k, .1 * k, .02 * k))
                path = [G.add(p0, (s * .01 * t, .03 * t, -.13 * t * k)) for t in (0, .33, .66, 1)]
                self.strand_lo(path, .026 * k, .02 * k, self.w_hairback, role, .1, (1, 0, 0))

    def build_beard_lo(self):
        f0 = len(self.B.F)
        for t in (0, .25, .5, .75, 1):
            p0 = self.to_world(self.head_point_lo(deg(90 + (t - .5) * 56), .42))
            p0 = G.add(p0, (0, -.004, 0)); x = (t - .5) * .05
            L = .15 - abs(t - .5) * .1
            path = [G.add(p0, (x * .3 * q, -.014 * math.sin(q * 2), -L * q)) for q in (0, .33, .66, 1)]
            self.strand_lo(path, .028, .008, 'head', 'hair', .3, (1, 0, 0))
        for s in (1, -1):
            p0 = self.to_world((s * .004, -.104 * self.head_s, -.046 * self.head_s))
            self.strand_lo([G.add(p0, (s * .03 * q, .012 * q, -.03 * q * q)) for q in (0, .5, 1)], .008, .003, 'head', 'hair', .2)

    # ------------------------------------------------------------------ armour
    def build_cuirass(self, rows=6, top=1.425, bot=.985, under=.13, cols=24):
        Z = self.Z

        def surf(u, v, o):
            th = TAU * v
            zt = Z(top) - Z(under) * math.cos(th) ** 2
            return self.robe_point(th, lerp(zt, Z(bot), u), .016 + .008 * u + o, False)
        self.lamellar(surf, rows, cols, True, self.w_robe)

    def build_armour_skirt(self, z0=1.0, z1=.5, rows=4, gap=6):
        Z = self.Z
        for s in (1, -1):
            ta, tb = (deg(90 - gap), deg(-90 + gap)) if s > 0 else (deg(90 + gap), deg(270 - gap))

            def surf(u, v, o, ta=ta, tb=tb):
                return self.robe_point(lerp(ta, tb, v), lerp(Z(z0), Z(z1), u), .034 + .034 * u + o, False)
            self.lamellar(surf, rows, 10, False, self.w_panel(s))

    def build_pauldrons(self, rows=3):
        B = self.B
        for s in (1, -1):
            S, E, W, d = self.arm[s]
            out = G.norm(G.sub((s, 0, 0), G.mul(d, G.dot((s, 0, 0), d))))
            fr = G.norm(G.cross(d, out))
            if fr[1] > 0: fr = G.mul(fr, -1)

            def at(p, a, r, S=S, d=d, out=out, fr=fr):
                c = G.add(G.add(S, G.mul(d, p * self.h)), G.mul(out, .008))
                return G.add(c, G.add(G.mul(out, math.cos(a) * r), G.mul(fr, -math.sin(a) * r * .95)))

            def surf(u, v, o, at=at):
                return at(lerp(-.035, .17, u), lerp(-deg(118), deg(118), v), (.08 - .008 * u + o) * self.lk)
            self.lamellar(surf, rows, 8, False, self.w_arm(s))
            # dome cap over the shoulder top
            r0 = [at(-.035, lerp(-deg(118), deg(118), j / 8), .08 * self.lk) for j in range(9)]
            r1 = [G.add(at(-.06, lerp(-deg(100), deg(100), j / 8), .05 * self.lk), G.mul(out, -.012)) for j in range(9)]
            f0 = len(B.F); B.add_grid([r0, r1], False, 'plate', None, self.w_arm(s), .95); orient(B, f0, S)

    def build_belt_lo(self, z0, z1, off, buckle=True):
        B = self.B; Z = self.Z; N = 20
        rows = [[self.robe_point(TAU * j / N, Z(z), off, False) for j in range(N)] for z in (z0, (z0 + z1) / 2, z1)]
        f0 = len(B.F); B.add_grid(rows, True, 'belt', None, self.w_torso, lambda co: .95 + .08 * math.sin(co[2] * 300)); orient(B, f0)
        if buckle:
            c = self.robe_point(deg(90), Z((z0 + z1) / 2), off + .006, False)
            f0 = len(B.F)
            B.add_tube([G.add(c, (-.022, 0, 0)), G.add(c, (.022, 0, 0))], (.016, .006), 4, 'metal', self.w_torso, None, None, True, True, twist_up=(0, 0, 1))
            orient(B, f0, G.add(c, (0, .02, 0)))

    def build_mirrors(self):
        """明光甲 护心镜: two polished round discs on the chest + a vertical lacing strap and a cross strap."""
        B = self.B; Z = self.Z
        for s in (1, -1):
            th = deg(90 - s * 34)
            c, n = self.surf_frame(th, Z(1.31), .03)
            up = (0, 0, 1); sd = G.norm(G.cross(up, n)); u2 = G.cross(n, sd); rows = []
            for (rad, dep) in ((.0, .012), (.03, .009), (.052, .0), (.06, .0), (.062, -.012)):
                rows.append([G.add(G.add(c, G.mul(n, dep)), G.add(G.mul(sd, math.cos(TAU * j / 12) * rad), G.mul(u2, math.sin(TAU * j / 12) * rad))) for j in range(12)])
            f0 = len(B.F)
            B.add_grid(rows, True, lambda fi, cc: 'metal' if fi < 24 else 'lace', None, self.w_torso, lambda co, c=c: 1.15 - 2.5 * G.length(G.sub(co, c)))
            orient(B, f0, G.sub(c, G.mul(n, .05)))
        pts = [(deg(90), z) for z in (Z(1.47), Z(1.38), Z(1.25), Z(1.12), Z(1.02))]
        self.band_on_surface(pts, .03, .04, 'lace', None, None)
        pts = [(deg(a), Z(1.235)) for a in range(30, 160, 16)]
        self.band_on_surface(pts, .028, .036, 'lace', None, None)

    def build_cape_lo(self):
        B = self.B; Z = self.Z; rows = []
        for (z, half, by) in ((1.47, 64, .055), (1.32, 70, .075), (1.05, 74, .1), (.75, 77, .12), (.4, 80, .13)):
            rows.append([self.robe_point(deg(270 + (j / 8 - .5) * 2 * half), Z(z), by, False) for j in range(9)])
        f0 = len(B.F)
        B.add_grid(rows, False, 'cape', None, self.w_cape, lambda co: 1 + .1 * math.sin(math.atan2(co[1], co[0]) * 14))
        orient(B, f0, (0, 0, Z(1.0)))

    def build_quiver(self):
        """胡禄-style quiver on the back, opening over the right shoulder, five fletched arrows."""
        B = self.B; Z = self.Z
        b0 = (.08, .2, Z(.92)); b1 = (-.09, .225, Z(1.52))
        ax = G.norm(G.sub(b1, b0))
        f0 = len(B.F)
        B.add_tube([b0, G.lerp3(b0, b1, .1), G.lerp3(b0, b1, .9), b1], lambda t: (.04 + .008 * t, .036 + .006 * t), 8, lambda fi, c: 'lace' if fi < 8 else 'leather', 'chest',
                   lambda co: .85 + .15 * G.smooth(.15, .25, co[1]), None, True, False, twist_up=(0, 1, 0))
        orient(B, f0, G.lerp3(b0, b1, .5))
        f0 = len(B.F)
        B.add_tube([G.lerp3(b0, b1, .97), G.add(b1, G.mul(ax, .012))], .05, 8, 'metal', 'chest', None, None, False, False, twist_up=(0, 1, 0))
        orient(B, f0, G.lerp3(b0, b1, .95))
        side = G.norm(G.cross(ax, (0, 1, 0)))
        for i, (dx, dz) in enumerate(((0, 0), (.022, .01), (-.022, .006), (.012, -.016), (-.012, -.018))):
            r0 = G.add(G.add(b1, G.mul(side, dx)), G.mul(G.norm(G.cross(ax, side)), dz))
            dv = G.norm(G.add(ax, G.mul(side, dx * 3)))
            tip = G.add(r0, G.mul(dv, .1 + .01 * (i % 2)))
            B.add_tube([G.sub(r0, G.mul(dv, .02)), tip], .004, 4, 'wood', 'chest', None, None, False, True)
            for q in range(2):
                sd = G.norm(G.add(G.mul(side, math.cos(q * math.pi / 2 + i)), G.mul(G.cross(ax, side), math.sin(q * math.pi / 2 + i))))
                path = [G.add(r0, G.mul(dv, .03)), G.add(r0, G.mul(dv, .065)), G.add(r0, G.mul(dv, .095))]
                B.add_ribbon(path, sd, lambda t: .022 * (1 - .4 * t), 'fletch', 'chest', None, None)
        # strap across the chest (right hip -> left shoulder visible from the front)
        pts = [(deg(a), self.Z(z)) for a, z in ((-60, 1.5), (0, 1.44), (40, 1.38), (70, 1.28), (100, 1.17), (130, 1.06), (170, .98))]
        self.band_on_surface(pts, .03, .04, 'leather', None, None)

    # ------------------------------------------------------------------ civilian bits
    def build_cross_collar(self, off=.022, width=.045, role='trim'):
        h = self.h
        top = [(125, 1.06), (104, 1.25), (86, 1.34), (62, 1.43), (36, 1.48), (0, 1.505), (-60, 1.515), (-120, 1.515), (-180, 1.505),
               (-215, 1.47), (-240, 1.415), (-258, 1.35)]
        self.band_on_surface([(deg(a), z * h) for a, z in top], width * self.w, off, role, None, None)

    def build_sash_lo(self, z0=1.0, z1=1.07, off=.02, tails=True):
        B = self.B; Z = self.Z; N = 18
        rows = [[self.robe_point(TAU * j / N, Z(z), off, False) for j in range(N)] for z in (z0, (z0 + z1) / 2, z1)]
        f0 = len(B.F); B.add_grid(rows, True, 'belt', None, self.w_torso, None); orient(B, f0)
        if tails:
            kth = deg(66)
            for dth, L in ((-.1, .24), (.08, .19)):
                path = [self.surf_frame(kth + dth * t, Z(z0) - L * self.h * t, off + .01 + .012 * t)[0] for t in (0, .33, .66, 1)]
                self.strand_lo(path, .03, .024, self.w_skirt, 'belt', .15, None)

    # ------------------------------------------------------------------ assemble
    def build(self):
        P = self.P; o = P.get('outfit', 'soldier')
        if o in ('soldier', 'officer'):
            self.build_legs_lo('high')
            self.shell([(.41, 0, 'robe'), (.5, 0, 'robe'), (.7, 0, 'robe'), (.95, 0, 'robe'), (1.12, 0, 'robe'), (1.3, 0, 'robe'),
                        (1.4, 0, 'robe'), (1.445, 0, 'robe'), (1.475, 0, 'robe'), (1.5, 0, 'robe'), (1.515, 0, 'robe')])
            self.build_cuirass()
            self.build_armour_skirt()
            self.build_belt_lo(.965, 1.02, .042)
            self.build_pauldrons()
            if o == 'officer':
                self.build_mirrors(); self.build_cape_lo()
            self.build_arms_lo('robe', bracer=True)
            self.build_head_lo()
            self.build_helmet(True, 'plume' if o == 'officer' else 'tassel')
        elif o == 'archer':
            self.build_legs_lo('high')
            segs = [(.5, 0, 'robe'), (.58, 0, 'robe')]
            for i, z in enumerate((.66, .74, .82, .9)):
                segs.append((z, .004 * (i % 2 == 0), 'robe'))
            segs += [(.98, 0, 'robe'), (1.12, 0, 'robe'), (1.3, 0, 'robe'), (1.4, 0, 'robe'), (1.445, 0, 'robe'), (1.475, 0, 'robe'), (1.5, 0, 'robe'), (1.515, 0, 'robe')]
            self.shell(segs, fold=.03)
            self.build_cuirass(rows=5, top=1.4, bot=.99, under=.12, cols=20)
            self.build_belt_lo(.965, 1.02, .04)
            self.build_quiver()
            self.build_arms_lo('robe', bracer=True)
            self.build_head_lo()
            self.build_helmet(False, 'tassel', light=True)
        else:
            civ = dict(civ_m=('jacket', .6, 'wrap'), child=('jacket', .62, 'wrap'), civ_f=('jacket', .86, None), elder=('jacket', .1, None))[o]
            role, hem, legs = civ
            P.setdefault('pants_role', 'legs')
            self.build_legs_lo(legs or 'none')
            if o == 'civ_f':
                segs = [(.06, 0, 'robe'), (.2, 0, 'robe'), (.4, 0, 'robe'), (.6, 0, 'robe'), (.8, 0, 'robe'), (.86, 0, 'jacket'),
                        (.86, .012, 'jacket'), (.95, .012, 'jacket'), (1.06, .012, 'jacket'), (1.2, .012, 'jacket'), (1.32, .012, 'jacket'), (1.4, .012, 'jacket'),
                        (1.445, .01, 'jacket'), (1.475, .008, 'jacket'), (1.5, .004, 'jacket'), (1.515, 0, 'jacket')]
            else:
                zs = [z for z in (.1, .25, .42, .6, .75, .9) if z >= hem - 1e-6]
                segs = [(z, 0, role) for z in zs] + [(z, 0, role) for z in (1.04, 1.18, 1.3, 1.4, 1.445, 1.475, 1.5, 1.515)]
            self.shell(segs, fold=.06)
            self.build_cross_collar(.022 if o == 'civ_f' else .012)
            sz = (1.04, 1.1) if o == 'civ_f' else (.98, 1.04)
            self.build_sash_lo(sz[0], sz[1], .03 if o == 'civ_f' else .02)
            self.build_arms_lo(role, flare=P.get('sleeve_flare', 0.0), cuff=P.get('cuff'))
            self.build_head_lo()
            self.build_ears_lo()
            k = self.head_s
            if o == 'civ_m':
                self.build_headwrap()
            elif o == 'civ_f':
                self.hair_cap_lo()
                self.bun_lo((0, .06, .1), (.045, .04, .038))
                if P.get('kerchief'): self.hair_cap_lo('headcloth', thick=.016, puff=.012, lift=.03)
                B = self.B; c = self.to_world((0, .06 * k, .1 * k))
                f0 = len(B.F); B.add_tube([G.add(c, (-.065 * k, .0, .015 * k)), G.add(c, (.065 * k, -.0, .03 * k))], .004, 4, 'wood', 'head', None, None, True, True); orient(B, f0, c)
            elif o == 'elder':
                self.hair_cap_lo()
                self.bun_lo((0, .03, .122), (.026, .026, .028))
                self.bun_lo((0, .03, .112), (.032, .03, .016), 'headcloth')
                self.build_beard_lo()
            elif o == 'child':
                self.hair_cap_lo()
                for s in (1, -1): self.bun_lo((s * .055, .02, .105), (.03, .03, .03))
        return self.B


# ====================================================================== horse
class Horse:
    """war horse, faces -Y. Rest pose: standing square. Bones rotate about their local X to gallop."""

    def __init__(self, P):
        self.P = P; self.B = Builder(P['name']); B = self.B
        C = P.get('colors', {})
        def c(k, d): return C.get(k, d)
        B.role('coat', c('coat', (.34, .21, .13)), 'silk', None)
        B.role('points', c('points', (.1, .08, .07)), 'silk', None)
        B.role('mane', c('mane', (.07, .06, .06)), 'hair', None)
        B.role('hoof', c('hoof', (.17, .15, .13)), 'jade', None)
        B.role('eye', (.04, .03, .03), 'jade', None)
        B.role('muzzle', c('muzzle', (.16, .12, .1)), 'skin', None)
        B.role('leather', c('leather', (.2, .12, .07)), 'cloth', None)
        B.role('saddle', c('saddle', (.16, .1, .07)), 'silk', None)
        B.role('metal', c('metal', (.72, .6, .36)), 'metal', None)
        B.role('caparison', c('caparison', (.46, .08, .08)), 'cloth', 'trim')
        B.role('capborder', c('capborder', (.12, .1, .1)), 'silk', 'belt')
        B.role('plume', c('plume', (.62, .1, .08)), 'cloth', 'trim')
        self.bones()
        self.views = [('side', 90, 0, (900, 640)), ('34', 35, 0, (760, 640)), ('front', 0, 0, (520, 640)), ('back', 180, 0, (520, 640))]

    def bones(self):
        B = self.B
        B.bone('body', None, (0, 0, 0))
        B.bone('neck', 'body', (0, -.6, 1.36))
        B.bone('head', 'neck', (0, -1.02, 1.84))
        self.leg = {}
        for s, nm in ((1, 'L'), (-1, 'R')):
            hip_f = (s * .15, -.53, 1.08); knee_f = (s * .15, -.55, .56)
            hip_b = (s * .16, .52, 1.14); hock_b = (s * .155, .72, .55)
            B.bone('legF' + nm, 'body', hip_f); B.bone('shinF' + nm, 'legF' + nm, knee_f)
            B.bone('legB' + nm, 'body', hip_b); B.bone('shinB' + nm, 'legB' + nm, hock_b)
            self.leg[('F', s)] = (hip_f, knee_f); self.leg[('B', s)] = (hip_b, hock_b)
        B.bone('tail', 'body', (0, .83, 1.36))

    # barrel cross-section
    KEYS = [(-.86, 1.14, .1, .13, .12), (-.8, 1.16, .17, .22, .22), (-.68, 1.18, .22, .28, .27), (-.5, 1.18, .25, .3, .3), (-.25, 1.17, .27, .26, .3),
            (0.0, 1.17, .285, .25, .3), (.25, 1.19, .29, .27, .29), (.5, 1.22, .275, .28, .27), (.68, 1.21, .23, .26, .24), (.8, 1.17, .16, .2, .2), (.86, 1.14, .09, .13, .12)]

    def barrel(self, y, a, off=0.0):
        """a: 0 = left (+X), 90 = top, 180 = right, 270 = bottom."""
        k = [(q[0], q[1:]) for q in self.KEYS]
        zc, w, ht, hb = G.catmull(k, y)
        ca, sa = math.cos(a), math.sin(a)
        ex = math.copysign(abs(ca) ** .85, ca); ez = math.copysign(abs(sa) ** .9, sa)
        return (ex * (w + off), y, zc + ez * ((ht if sa > 0 else hb) + off))

    def build(self):
        B = self.B
        # ---- barrel
        ys = [q[0] for q in self.KEYS]
        rows = [[self.barrel(y, TAU * j / 16) for j in range(16)] for y in ys]
        f0 = len(B.F)
        B.add_grid(rows, True, 'coat', None, 'body', lambda co: .82 + .2 * G.smooth(.95, 1.35, co[2]), True, True)
        orient(B, f0, (0, 0, 1.17))
        # ---- legs
        for s in (1, -1):
            nm = 'L' if s > 0 else 'R'
            x = .15 * s
            pf = [(x, -.5, 1.14), (x * 1.02, -.56, .88), (x, -.55, .62), (x, -.545, .5), (x, -.54, .3), (x, -.535, .17), (x, -.56, .1), (x, -.585, .07)]
            rf = [.12, .085, .055, .05, .038, .046, .036, .04]
            x = .16 * s
            pb = [(x, .45, 1.2), (x * 1.04, .56, .95), (x, .66, .72), (x, .72, .56), (x, .71, .44), (x, .68, .24), (x, .675, .16), (x, .65, .1), (x, .625, .07)]
            rb = [.15, .12, .075, .055, .046, .04, .047, .037, .04]
            for (fb, path, rr) in (('F', pf, rf), ('B', pb, rb)):
                hip, knee = self.leg[(fb, s)]
                n = len(path)

                def wf(co, fb=fb, nm=nm, kz=knee[2]):
                    t = G.smooth(kz + .05, kz - .05, co[2])
                    if co[2] > 1.0:
                        u = G.smooth(1.0, 1.2, co[2]); return {'leg' + fb + nm: 1 - u, 'body': u} if u > 0 else {'leg' + fb + nm: 1.0}
                    return {'leg' + fb + nm: 1 - t, 'shin' + fb + nm: t} if 0 < t < 1 else {('shin' if t >= 1 else 'leg') + fb + nm: 1.0}
                f0 = len(B.F)
                B.add_tube(path, lambda t, rr=rr, n=n: rr[min(n - 1, int(round(t * (n - 1))))], 8, lambda fi, c: 'points' if c[2] < .42 else 'coat', wf,
                           lambda co: .8 + .2 * G.smooth(.2, .9, co[2]), None, False, False)
                orient(B, f0, None)
                hp = path[-1]
                f0 = len(B.F)
                B.add_tube([G.add(hp, (0, 0, .012)), (hp[0], hp[1] - .01, .03), (hp[0], hp[1] - .015, 0.0)], lambda t: .043 + .017 * t, 8, 'hoof', 'shin' + fb + nm, None, None, False, True)
                orient(B, f0, (hp[0], hp[1], .03))
        # ---- neck
        npath = [(0, -.55, 1.24), (0, -.72, 1.42), (0, -.86, 1.6), (0, -.97, 1.76), (0, -1.02, 1.86)]
        nr = [(.13, .25), (.115, .22), (.09, .16), (.075, .12), (.07, .1)]

        def wneck(co):
            t = G.smooth(-.6, -.75, co[1]); u = G.smooth(1.74, 1.86, co[2])
            if u > 0: return {'neck': 1 - u, 'head': u}
            return {'body': 1 - t, 'neck': t} if t < 1 else {'neck': 1.0}
        f0 = len(B.F)
        B.add_tube(npath, lambda t: nr[min(4, int(round(t * 4)))], 10, 'coat', wneck, None, None, False, False, twist_up=(1, 0, 0))
        orient(B, f0, None)
        # ---- head: poll -> muzzle, forward-down
        hpath = [(0, -1.0, 1.9), (0, -1.07, 1.8), (0, -1.18, 1.66), (0, -1.3, 1.53), (0, -1.39, 1.44), (0, -1.43, 1.4)]
        hr = [(.075, .085), (.1, .13), (.085, .11), (.068, .085), (.064, .075), (.045, .05)]
        f0 = len(B.F)
        B.add_tube(hpath, lambda t: hr[min(5, int(round(t * 5)))], 10, lambda fi, c: 'muzzle' if c[1] < -1.33 else 'coat', 'head',
                   lambda co: .85 + .15 * G.smooth(1.5, 1.8, co[2]), None, True, True, twist_up=(1, 0, 0))
        orient(B, f0, None)
        self.hpath, self.hr = hpath, hr
        for s in (1, -1):
            # ears
            f0 = len(B.F)
            B.add_tube([(s * .045, -1.0, 1.9), (s * .052, -.99, 1.97), (s * .056, -.985, 2.02)], lambda t: .022 * (1 - .85 * t), 6, 'coat', 'head', None, None, False, True)
            orient(B, f0, (s * .05, -.99, 1.96))
            # eyes
            f0 = len(B.F); self.ball((s * .088, -1.11, 1.75), (.016, .02, .016), 'eye', 'head'); orient(B, f0)
            # nostrils
            f0 = len(B.F); self.ball((s * .032, -1.43, 1.425), (.012, .012, .016), 'eye', 'head'); orient(B, f0)
        # ---- mane along the crest, falls to the right (-X); forelock
        for i in range(9):
            t = .08 + .86 * i / 8
            p = G.catmull([(k / 4, npath[k]) for k in range(5)], t)
            T = G.norm(G.sub(G.catmull([(k / 4, npath[k]) for k in range(5)], min(1, t + .05)), G.catmull([(k / 4, npath[k]) for k in range(5)], max(0, t - .05))))
            upn = G.norm((0, -T[2], T[1]))
            if upn[2] < 0: upn = G.mul(upn, -1)
            ry = G.catmull([(k / 4, nr[k][1]) for k in range(5)], t)
            crest = G.add(p, G.mul(upn, ry * .95))
            L = .2 - .06 * t
            path = [G.add(crest, (.01, 0, .02)), G.add(crest, (-.05, .02, .0)), G.add(crest, (-.09, .03, -L * .5)), G.add(crest, (-.105, .04, -L))]
            sd = T
            f0 = len(B.F)
            B.add_ribbon(path, sd, lambda q: .1 * (1 - .5 * q), 'mane', 'neck' if t < .9 else 'head', lambda co: .8 + .25 * abs(math.sin(co[1] * 90)),
                         lambda ii, u, v: A.hair_uv(u * .7 + i * .13, v), curl=.25)
        B.add_ribbon([(0, -1.0, 1.93), (0, -1.06, 1.9), (0, -1.1, 1.82)], (1, 0, 0), lambda q: .07 * (1 - .5 * q), 'mane', 'head', None, lambda ii, u, v: A.hair_uv(u * .5, v), curl=.3)
        # ---- tail
        tp = [(0, .83, 1.37), (0, .93, 1.33), (0, 1.0, 1.15), (0, 1.02, .9), (0, 1.0, .68), (0, .97, .52)]
        f0 = len(B.F)
        B.add_tube(tp, lambda t: .035 + .06 * math.sin(math.pi * min(1, t * 1.3)) ** .6 * (1 - .5 * t), 8, 'mane', lambda co: {'tail': 1.0} if co[1] > .86 else {'tail': .6, 'body': .4},
                   lambda co: .8 + .3 * abs(math.sin(math.atan2(co[1] - .95, co[0]) * 4)), lambda i, u, v: A.hair_uv(u * 2, v), False, True, twist_up=(1, 0, 0))
        orient(B, f0, (0, .98, 1.0))
        self.tack()
        return B

    def ball(self, c, r, role, w, rings=4, sides=8):
        rows = []
        for i in range(rings + 1):
            ph = math.pi * i / rings
            rows.append([(c[0] + r[0] * math.sin(ph) * math.cos(TAU * j / sides), c[1] + r[1] * math.sin(ph) * math.sin(TAU * j / sides), c[2] - r[2] * math.cos(ph)) for j in range(sides)])
        return self.B.add_grid(rows, True, role, None, w, None)

    def head_ring(self, t, off, n=10):
        pts = []
        P = G.catmull([(k / 5, self.hpath[k]) for k in range(6)], t)
        r = G.catmull([(k / 5, self.hr[k]) for k in range(6)], t)
        T = G.norm(G.sub(G.catmull([(k / 5, self.hpath[k]) for k in range(6)], min(1, t + .03)), G.catmull([(k / 5, self.hpath[k]) for k in range(6)], max(0, t - .03))))
        upn = G.norm((0, -T[2], T[1]))
        if upn[2] < 0: upn = G.mul(upn, -1)
        for j in range(n + 1):
            a = TAU * j / n
            pts.append(G.add(P, G.add((math.cos(a) * (r[0] + off), 0, 0), G.mul(upn, math.sin(a) * (r[1] + off)))))
        return pts

    def tack(self):
        """saddle cloth (caparison), saddle with high bows, girth, stirrups, breast strap, crupper, bridle + reins, throat tassel."""
        B = self.B
        # saddle cloth
        rows = []
        for y in (-.4, -.28, -.12, .05, .2, .32):
            rows.append([self.barrel(y, deg(lerp(-22, 202, j / 14)), .014) for j in range(15)])
        f0 = len(B.F)
        B.add_grid(rows, False, lambda fi, c: 'capborder' if (fi % 14 in (0, 13) or fi < 14 or fi >= 14 * 4) else 'caparison', None, 'body', None)
        orient(B, f0, (0, 0, 1.17))
        # saddle seat with front/rear bows
        rows = []
        for (y, lift) in ((-.33, .14), (-.28, .1), (-.2, .04), (-.05, .025), (.1, .03), (.18, .07), (.22, .1)):
            rows.append([G.add(self.barrel(y, deg(lerp(48, 132, j / 8)), .03), (0, 0, lift * (1 - .6 * abs(j / 8 - .5) * 2))) for j in range(9)])
        f0 = len(B.F)
        B.add_grid(rows, False, 'saddle', None, 'body', lambda co: .85 + .25 * G.smooth(1.45, 1.6, co[2]), )
        orient(B, f0, (0, -.05, 1.2))
        self.seat = G.add(self.barrel(-.05, deg(90), .03), (0, 0, .025))
        # girth band
        ring = [self.barrel(-.3, TAU * j / 16, .02) for j in range(17)]
        B.add_tube(ring, .022, 4, 'leather', 'body', None, None, False, False)
        # stirrups
        for s in (1, -1):
            top = self.barrel(-.12, deg(90 - s * 70), .03)
            bot = (s * .33, -.12, .86)
            B.add_ribbon([top, G.lerp3(top, bot, .5), bot], (0, 1, 0), .028, 'leather', 'body', None, None)
            ring = [(bot[0] + .045 * math.cos(TAU * j / 8), bot[1], bot[2] - .05 + .045 * math.sin(TAU * j / 8)) for j in range(9)]
            B.add_tube(ring, .007, 4, 'metal', 'body', None, None, False, False)
        # breast strap with a red tassel at the chest
        bp = [self.barrel(-.42, deg(140), .03)] + [self.barrel(y, deg(a), .03) for (y, a) in ((-.65, 200), (-.78, 245), (-.82, 270), (-.78, 295), (-.65, 340))] + [self.barrel(-.42, deg(40), .03)]
        B.add_tube(bp, .016, 4, 'leather', lambda co: {'body': 1.0}, None, None, False, False)
        c = self.barrel(-.82, deg(270), .04)
        rows = [[(c[0] + r * math.cos(TAU * j / 8), c[1] + r * .8 * math.sin(TAU * j / 8), c[2] + dz) for j in range(8)] for (dz, r) in ((0, .012), (-.03, .03), (-.1, .045), (-.14, .03))]
        f0 = len(B.F); B.add_grid(rows, True, 'plume', None, 'body', lambda co: .8 + .3 * abs(math.sin(math.atan2(co[1] - c[1], co[0]) * 5)), True, True); orient(B, f0)
        # crupper to the tail
        cp = [G.add(self.barrel(y, deg(90), .02), (0, 0, .0)) for y in (.22, .45, .65, .8)] + [(0, .86, 1.36)]
        B.add_tube(cp, .014, 4, 'leather', 'body', None, None, False, False)
        # bridle: headstall behind the ears, browband, noseband, cheek straps, bit rings, reins
        for (t, off) in ((.08, .012), (.74, .01)):
            B.add_tube(self.head_ring(t, off), .011, 4, 'leather', 'head', None, None, False, False)
        h0 = self.head_ring(.08, .012); h1 = self.head_ring(.74, .01)
        for j in (0, 5):
            B.add_tube([h0[j], G.lerp3(h0[j], h1[j], .5), h1[j]], .01, 4, 'leather', 'head', None, None, False, False)
        for s in (1, -1):
            bit = G.add(G.catmull([(k / 5, self.hpath[k]) for k in range(6)], .86), (s * .06, 0, -.03))
            ring = [(bit[0], bit[1] + .022 * math.cos(TAU * j / 8), bit[2] + .022 * math.sin(TAU * j / 8)) for j in range(9)]
            B.add_tube(ring, .005, 4, 'metal', 'head', None, None, False, False)
            hold = (s * .13, -.42, 1.56)
            mid = (s * .14, -.85, 1.5)
            B.add_tube([bit, G.lerp3(bit, mid, .5), mid, G.lerp3(mid, hold, .5), hold], .007, 4, 'leather', lambda co: {'head': 1.0} if co[1] < -.95 else ({'neck': 1.0} if co[1] < -.6 else {'body': 1.0}), None, None, False, False)


# ====================================================================== weapons
class Weapon:
    """weapon frame (Unity after export): grip at origin, axis +Z; blade edges +-X (dao edge +X);
    shields face +Z, top +Y; bow limbs +-Y, string on -Z side; arrow along +Z, nock at origin.
    In Blender coords (export U(p)=(-x, z, -y)): axis/tip = -Y, Unity +X edge = Blender -X, Unity +Y = Blender +Z."""

    def __init__(self, P):
        self.P = P; self.B = Builder(P['name']); B = self.B
        B.tex_name = 'm_weapons'
        C = P.get('colors', {})
        def c(k, d): return C.get(k, d)
        B.role('metal', c('metal', (.78, .79, .8)), 'metal', None)
        B.role('iron', c('iron', (.26, .26, .28)), 'metal', None)
        B.role('brass', c('brass', (.7, .56, .3)), 'metal', None)
        B.role('wood', c('wood', (.42, .28, .16)), 'cloth', None)
        B.role('wrap', c('wrap', (.12, .09, .08)), 'cloth', None)
        B.role('trim', c('trim', (.6, .09, .07)), 'cloth', 'trim')
        B.role('paint', c('paint', (.4, .09, .08)), 'cloth', 'robe')
        B.role('lacq', c('lacq', (.16, .07, .05)), 'silk', None)
        B.role('string', c('string', (.86, .82, .7)), 'cloth', None)
        B.role('fletch', c('fletch', (.88, .86, .8)), 'cloth', None)
        B.role('bone', c('bone', (.9, .86, .74)), 'jade', None)
        B.bone('w', None, (0, 0, 0))

    def tube(self, path, r, sides, role, cap0=True, cap1=True, shade=None, twist=None, center=None):
        f0 = len(self.B.F)
        self.B.add_tube(path, r, sides, role, 'w', shade, None, cap0, cap1, twist_up=twist)
        orient(self.B, f0, center)

    def blade(self, y0, y1, n, wf, tf, xo=lambda t: 0.0, single=False, role='metal', zo=0.0):
        """blade along y from y0 (base) to y1 (tip); width wf(t) half-width along X, thickness tf(t) half along Z.
        single: edge at -X (Unity +X), thick spine at +X."""
        rows = []
        for i in range(n):
            t = i / (n - 1); y = lerp(y0, y1, t); w = wf(t); th = tf(t); x0 = xo(t)
            if single:
                ring = [(x0 - w, y, zo), (x0 - w * .25, y, zo - th * .75), (x0 + w, y, zo - th), (x0 + w, y, zo + th), (x0 - w * .25, y, zo + th * .75)]
            else:
                ring = [(x0 + w, y, zo), (x0 + w * .3, y, zo - th * .8), (x0, y, zo - th), (x0 - w * .3, y, zo - th * .8), (x0 - w, y, zo), (x0 - w * .3, y, zo + th * .8), (x0, y, zo + th), (x0 + w * .3, y, zo + th * .8)]
            rows.append(ring)
        B = self.B; f0 = len(B.F)
        base = B.add_grid(rows, True, role, None, 'w', None, False, False)
        orient(B, f0, ((rows[0][0][0] + rows[0][2 if single else 4][0]) / 2, (y0 + y1) / 2, zo))
        N = len(rows[0])
        for i in range(n):
            for j in range(N):
                edge = (j == 0) or (not single and j == 4)
                B.S[base + i * N + j] *= 1.18 if edge else (.92 if j in ((2, 6) if not single else (2, 3)) else 1.0)

    def build(self):
        k = self.P['weapon']; getattr(self, 'w_' + k)()
        if k in ('bow', 'shield_round', 'shield_tower'):
            self.views = [('front', 0, 0, (520, 640)), ('side', 90, 0, (520, 640)), ('34', 35, 0, (520, 640))]
        else:
            self.views = [('flat', 0, -90, (360, 900)), ('side', 90, 0, (900, 300)), ('34', 30, -60, (520, 760))]
        return self.B

    # ---- swords
    def w_jian(self):
        self.tube([(0, .1, 0), (0, -.08, 0)], (.015, .013), 6, 'wrap')
        self.tube([(0, .1, 0), (0, .118, 0), (0, .128, 0)], lambda t: .019 - .008 * t, 6, 'brass')
        self.tube([(-.048, -.088, 0), (0, -.094, 0), (.048, -.088, 0)], lambda t: (.011, .02 - .006 * abs(t - .5) * 2), 6, 'brass', twist=(0, 0, 1))
        self.blade(-.095, -.73, 7, lambda t: .022 - .006 * t if t < .85 else (.0193 * (1 - (t - .85) / .15 * .98)), lambda t: .0045 * (1 - .4 * t))

    def w_dao(self):
        self.tube([(0, .1, 0), (0, -.07, 0)], (.016, .013), 6, 'wrap')
        ring = [(.0 + .026 * math.sin(TAU * j / 10), .133 - .026 * math.cos(TAU * j / 10), 0) for j in range(11)]
        self.B.add_tube(ring, .0055, 4, 'brass', 'w', None, None, False, False)
        self.tube([(0, -.07, 0), (0, -.085, 0)], (.04, .028), 8, 'brass', twist=(1, 0, 0))
        curve = lambda t: .05 * t * t
        self.blade(-.085, -.79, 9, lambda t: .019 if t < .82 else .019 * (1 - (t - .82) / .18 * .95), lambda t: .005 * (1 - .4 * t), lambda t: curve(t) + (0 if t < .82 else .017 * (t - .82) / .18), single=True)

    # ---- polearms (origin = rear hand, .45 m from the butt)
    def w_spear(self):
        self.tube([(0, .45, 0), (0, -1.0, 0), (0, -2.15, 0)], lambda t: .017 - .003 * t, 6, 'wood', shade=lambda co: .9 + .1 * math.sin(co[1] * 7))
        self.tube([(0, .46, 0), (0, .41, 0)], .019, 6, 'iron')
        self.tube([(0, -2.13, 0), (0, -2.2, 0), (0, -2.28, 0)], lambda t: .019 - .007 * t, 6, 'iron')
        self.blade(-2.28, -2.6, 7, lambda t: .034 * math.sin(math.pi * min(1, .25 + t * .85)) ** .8 if t < 1 else 0, lambda t: .006 * (1 - .5 * t))
        # red horse-hair tassel below the head
        rows = [[(r * math.cos(TAU * j / 10), y, r * math.sin(TAU * j / 10)) for j in range(10)] for (y, r) in ((-2.16, .02), (-2.12, .055), (-2.04, .072), (-1.98, .05))]
        f0 = len(self.B.F)
        self.B.add_grid(rows, True, 'trim', None, 'w', lambda co: .78 + .3 * abs(math.sin(math.atan2(co[2], co[0]) * 5)), True, True)
        orient(self.B, f0, (0, -2.07, 0))

    def w_glaive(self):
        self.tube([(0, .45, 0), (0, -.5, 0), (0, -1.3, 0)], lambda t: .02 - .002 * t, 6, 'wood', shade=lambda co: .9 + .1 * math.sin(co[1] * 7))
        self.tube([(0, .46, 0), (0, .38, 0)], lambda t: .022 - .008 * t * t, 6, 'iron')
        self.tube([(0, -1.18, 0), (0, -1.3, 0)], .022, 6, 'wrap')
        self.tube([(0, -1.3, 0), (0, -1.32, 0), (0, -1.335, 0)], lambda t: (.04, .03), 8, 'brass', twist=(1, 0, 0))
        curve = lambda t: .02 + .07 * t * t
        self.blade(-1.335, -1.85, 8, lambda t: (.042 + .02 * math.sin(math.pi * t * .9)) * (1 if t < .8 else 1 - (t - .8) / .2 * .9), lambda t: .007 * (1 - .4 * t), curve, single=True)
        # spine spike
        f0 = len(self.B.F)
        self.B.add_mesh([(.07, -1.48, -.004), (.07, -1.55, -.004), (.11, -1.46, 0), (.07, -1.48, .004), (.07, -1.55, .004)], [(0, 1, 2), (3, 2, 4), (0, 2, 3), (1, 4, 2)], 'metal', None, 'w', 1.05)
        rows = [[(r * math.cos(TAU * j / 8), y, r * math.sin(TAU * j / 8)) for j in range(8)] for (y, r) in ((-1.17, .024), (-1.12, .05), (-1.04, .06), (-1.0, .04))]
        f0 = len(self.B.F)
        self.B.add_grid(rows, True, 'trim', None, 'w', lambda co: .78 + .3 * abs(math.sin(math.atan2(co[2], co[0]) * 5)), True, True)
        orient(self.B, f0, (0, -1.08, 0))

    # ---- bow: grip at origin, limbs along +-Z (Unity +-Y), string at +Y (Unity -Z, toward the archer), back at -Y
    def w_bow(self):
        prof = [(0, 0.0), (.1, .004), (.22, .02), (.34, .05), (.44, .09), (.52, .135), (.56, .142), (.6, .118), (.65, .07)]   # (z, y) upper limb
        for s in (1, -1):
            path = [(0, y, s * z) for (z, y) in prof]
            self.tube(path, lambda t: (.017 - .006 * t, .011 - .002 * t) if t < .7 else (.011, .009), 6, lambda fi, c: 'lacq' if abs(c[2]) < .52 else 'wood', cap0=False, twist=(1, 0, 0), center=(0, .04, s * .3))
            # string bridge
            self.tube([(-.014, .142, s * .52), (.014, .142, s * .52)], .007, 4, 'bone', center=(0, .142, s * .52))
        self.tube([(0, -.005, -.07), (0, -.005, .07)], (.022, .02), 6, 'wrap', twist=(1, 0, 0))
        st = [(0, .07 + .003, .65), (0, .147, .53), (0, .15, 0), (0, .147, -.53), (0, .073, -.65)]
        self.B.add_tube(st, .0025, 4, 'string', 'w', None, None, False, False)

    def w_arrow(self):
        self.tube([(0, .0, 0), (0, -.72, 0)], .0045, 4, 'wood')
        self.tube([(0, .008, 0), (0, -.01, 0)], .0055, 4, 'bone')
        self.blade(-.72, -.8, 4, lambda t: .009 * math.sin(math.pi * min(1, .35 + t * .65)), lambda t: .002)
        for q in range(3):
            a = TAU * q / 3; sd = (math.cos(a), 0, math.sin(a))
            path = [(sd[0] * .002, -.02, sd[2] * .002), (sd[0] * .004, -.08, sd[2] * .004), (sd[0] * .003, -.14, sd[2] * .003)]
            self.B.add_ribbon(path, sd, lambda t: .022 * (1 - .45 * abs(t - .4)), 'fletch', 'w', None, None)

    # ---- shields: hand grip at origin, face toward -Y (Unity +Z), top +Z (Unity +Y)
    def w_shield_round(self):
        B = self.B; R = .31; N = 20
        def face(r): return -.07 - .045 * (1 - (r / R) ** 2)
        rings = [(.0, 'metal'), (.04, 'metal'), (.065, 'metal'), (.07, 'paint'), (.15, 'paint'), (.2, 'trim'), (.225, 'paint'), (.29, 'iron'), (R, 'iron')]
        rows = []; roles = []
        for (r, rl) in rings:
            y = face(r) - (.035 * (1 - (r / .07) ** 2) if r < .07 else 0)
            rows.append([(r * math.cos(TAU * j / N), y, r * math.sin(TAU * j / N)) for j in range(N)]); roles.append(rl)
        rows.append([(R * 1.01 * math.cos(TAU * j / N), -.045, R * 1.01 * math.sin(TAU * j / N)) for j in range(N)]); roles.append('iron')
        rows.append([(R * .97 * math.cos(TAU * j / N), -.035, R * .97 * math.sin(TAU * j / N)) for j in range(N)]); roles.append('wood')
        rows.append([(.05 * math.cos(TAU * j / N), -.035, .05 * math.sin(TAU * j / N)) for j in range(N)])
        f0 = len(B.F)
        base = B.add_grid(rows, True, lambda fi, c: roles[fi // N], None, 'w', None)
        orient(B, f0, (0, -.04, 0))
        for j in range(N): B.S[base + 8 * N + j] *= 1.1
        # horizontal grip bar behind the boss
        self.tube([(-.07, -.03, 0), (-.05, .0, 0), (.05, .0, 0), (.07, -.03, 0)], .014, 6, 'wrap', center=(0, -.01, 0))

    def w_shield_tower(self):
        B = self.B; W2, H0, H1 = .275, -.6, .55
        def surf(x, z, d): return (x, -.06 - .05 * (1 - (x / W2) ** 2) - d, z)
        nx, nz = 7, 9
        xs = [lerp(-W2, W2, i / (nx - 1)) for i in range(nx)]; zs = [lerp(H0, H1, i / (nz - 1)) for i in range(nz)]
        # front face (painted) + back (wood) as a closed slab: front grid, back grid, edges via a rim tube
        for (d, role) in ((0.0, 'paint'), (-.03, 'wood')):
            verts = [surf(x, z, d) for z in zs for x in xs]; faces = []
            for i in range(nz - 1):
                for j in range(nx - 1):
                    a = i * nx + j; faces.append((a, a + 1, a + 1 + nx, a + nx) if d == 0 else (a, a + nx, a + 1 + nx, a + 1))
            B.add_mesh(verts, faces, role, None, 'w', None)
        rim = [surf(x, H1, -.015) for x in xs] + [surf(W2, z, -.015) for z in reversed(zs[:-1])] + [surf(x, H0, -.015) for x in reversed(xs[:-1])] + [surf(-W2, z, -.015) for z in zs[1:]]
        B.add_tube(rim, .02, 4, 'iron', 'w', None, None, False, False)
        # painted beast face (兽面): brows, eyes, nose ridge, fanged mouth
        def on(x, z, d=.004): return surf(x, z, d)
        for s in (1, -1):
            B.add_ribbon([on(s * .04, .2), on(s * .11, .24), on(s * .19, .2)], (0, 0, 1), lambda t: .05 * (1 - .5 * t), 'trim', 'w', None, None)
            rows = [[on(s * .11 + .045 * math.cos(TAU * j / 10), .12 + .03 * math.sin(TAU * j / 10), .004 + .01 * k) for j in range(10)] for k in (0, 1)]
            B.add_grid(rows, True, 'bone', None, 'w', None, False, True)
            rows = [[on(s * .11 + .016 * math.cos(TAU * j / 8), .12 + .016 * math.sin(TAU * j / 8), .016) for j in range(8)]]
            B.add_grid(rows + [rows[0]], True, 'iron', None, 'w', None, False, True)
        B.add_ribbon([on(0, .08), on(0, -.04)], (1, 0, 0), .05, 'iron', 'w', None, None)
        B.add_ribbon([on(-.16, -.13), on(0, -.17), on(.16, -.13)], (0, 0, 1), .07, 'trim', 'w', None, None)
        for x in (-.1, -.035, .035, .1):
            B.add_mesh([on(x - .018, -.11, .008), on(x + .018, -.11, .008), on(x, -.18, .008)], [(0, 1, 2)], 'bone', None, 'w', None)
        # vertical grip behind
        self.tube([(0, -.02, -.1), (0, .0, -.08), (0, .0, .08), (0, -.02, .1)], .014, 6, 'wrap', center=(0, -.01, 0))
