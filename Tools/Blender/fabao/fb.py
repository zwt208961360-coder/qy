"""
法宝建模小库 —— 纯 Python(不依赖 bpy), 既能用普通 python 跑, 也能在 Blender 里跑(blender -b --python items.py)。
  * 几何按 Unity 坐标书写: x 右, y 上, z 前(剑尖方向); 单位米。
  * 输出: ASCII FBX 7.4 (Models/Fabao/<id>.fbx), Unity 端 FabaoBankBuilder 自动导入并登记到 Resources/FabaoBank.asset。
  * 用法: python items.py [id ...]   预览: AutoShot 指令 "fabao <id,id|all> <距离>" 在镜头前摆展台截图(cmd/run.sh)。

顶点色约定(与 Qingyun/Fabao shader 对应):
  RGB = 固有色(按"代码里的颜色值"书写, 原样进 Unity)
  A   = 0..0.5 金属度(0 哑光, 0.5 镜面), 0.5..1 自发光(1 = 满亮)
材质槽名 = Unity 端共享材质名: solid / jade / glow / shell_water / shell_mana / shell_qi / shell_flame / shell_ghost
"""
import math, os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT_FBX = os.path.join(ROOT, "UnityProject", "Assets", "_Qingyun", "Models", "Fabao")
OUT_PREV = os.path.join(HERE, "previews")


# ------------------------------------------------------------------ 向量 / 矩阵(够用即可)
class Vec:
    __slots__ = ("x", "y", "z")

    def __init__(self, x=0.0, y=0.0, z=0.0):
        self.x, self.y, self.z = float(x), float(y), float(z)

    def __add__(s, o): return Vec(s.x + o.x, s.y + o.y, s.z + o.z)
    def __sub__(s, o): return Vec(s.x - o.x, s.y - o.y, s.z - o.z)
    def __mul__(s, k): return Vec(s.x * k, s.y * k, s.z * k)
    __rmul__ = __mul__
    def __truediv__(s, k): return Vec(s.x / k, s.y / k, s.z / k)
    def __neg__(s): return Vec(-s.x, -s.y, -s.z)
    def __iter__(s): return iter((s.x, s.y, s.z))
    def __getitem__(s, i): return (s.x, s.y, s.z)[i]
    def __repr__(s): return "Vec(%.3f,%.3f,%.3f)" % (s.x, s.y, s.z)
    def dot(s, o): return s.x * o.x + s.y * o.y + s.z * o.z
    def cross(s, o): return Vec(s.y * o.z - s.z * o.y, s.z * o.x - s.x * o.z, s.x * o.y - s.y * o.x)
    @property
    def length(s): return math.sqrt(s.x * s.x + s.y * s.y + s.z * s.z)
    def normalized(s):
        L = s.length
        return Vec(s.x / L, s.y / L, s.z / L) if L > 1e-12 else Vec(0, 0, 0)


def V(x, y, z): return Vec(x, y, z)


def Vector(t=(0, 0, 0)): return Vec(*t)


class Mat3:
    def __init__(self, r):
        self.r = r

    @staticmethod
    def rot(deg, axis):
        a = math.radians(deg); c, s = math.cos(a), math.sin(a)
        if axis == "X": return Mat3([[1, 0, 0], [0, c, -s], [0, s, c]])
        if axis == "Y": return Mat3([[c, 0, s], [0, 1, 0], [-s, 0, c]])
        return Mat3([[c, -s, 0], [s, c, 0], [0, 0, 1]])

    def __matmul__(self, o):
        if isinstance(o, Mat3):
            return Mat3([[sum(self.r[i][k] * o.r[k][j] for k in range(3)) for j in range(3)] for i in range(3)])
        return Vec(*(self.r[i][0] * o.x + self.r[i][1] * o.y + self.r[i][2] * o.z for i in range(3)))


# ------------------------------------------------------------------ 小工具
def lerp(a, b, t): return a + (b - a) * t
def lerpc(a, b, t): return tuple(a[i] + (b[i] - a[i]) * t for i in range(len(a)))
def smooth01(t):
    t = max(0.0, min(1.0, t)); return t * t * (3 - 2 * t)


def hash3(x, y, z):
    h = math.sin(x * 127.1 + y * 311.7 + z * 74.7) * 43758.5453
    return h - math.floor(h)


def vnoise(x, y, z):
    xi, yi, zi = math.floor(x), math.floor(y), math.floor(z)
    u, v, w = smooth01(x - xi), smooth01(y - yi), smooth01(z - zi)
    def h(a, b, c): return hash3(xi + a, yi + b, zi + c)
    x00 = lerp(h(0, 0, 0), h(1, 0, 0), u); x10 = lerp(h(0, 1, 0), h(1, 1, 0), u)
    x01 = lerp(h(0, 0, 1), h(1, 0, 1), u); x11 = lerp(h(0, 1, 1), h(1, 1, 1), u)
    return lerp(lerp(x00, x10, v), lerp(x01, x11, v), w)


def newell(pts):
    n = Vec()
    for i in range(len(pts)):
        a, b = pts[i], pts[(i + 1) % len(pts)]
        n = n + Vec((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y))
    return n


# ------------------------------------------------------------------ 网格构建器
class MB:
    def __init__(self, name):
        self.name = name
        self.P = []            # 顶点位置
        self.F = []            # (顶点索引[], 面角颜色[], 槽号, flat)
        self.slots = []

    def slot(self, s):
        if s not in self.slots: self.slots.append(s)
        return self.slots.index(s)

    def v(self, p):
        self.P.append(Vec(p.x, p.y, p.z)); return len(self.P) - 1

    def face(self, vs, cols, slot="solid", away=None, flat=False):
        vv, cc = [], []
        for i, x in enumerate(vs):
            if vv and vv[-1] == x: continue
            vv.append(x); cc.append(cols[i] if isinstance(cols, list) else cols)
        if len(vv) > 2 and vv[0] == vv[-1]: vv.pop(); cc.pop()
        if len(vv) < 3: return None
        pts = [self.P[i] for i in vv]
        n = newell(pts)
        if n.length < 1e-14: return None
        if away is not None:
            ctr = sum(pts, Vec()) / len(pts)
            # Newell 法线 = cross(b-a, c-a) = Unity 正面法线; 要求朝外(背离 away)
            if n.dot(ctr - away) < 0:
                vv.reverse(); cc.reverse()
        cc = [tuple(c) + ((0.0,) if len(c) == 3 else ()) for c in cc]
        self.F.append((vv, cc, self.slot(slot), flat))
        return len(self.F) - 1

    # ---------------------------------------------------------------- 放样
    def loft(self, rings, colfn, slot="solid", closed=True, axis_pts=None, flat=False):
        """rings: [[Vec...]...]; 单点 ring 视为收尖。colfn(段号 i, 面号 j, 面角位置 p) -> RGBA。"""
        vs = [[self.v(p) for p in r] for r in rings]
        cen = axis_pts or [sum(r, Vec()) / len(r) for r in rings]
        for i in range(len(rings) - 1):
            a, b = rings[i], rings[i + 1]; va, vb = vs[i], vs[i + 1]
            n = max(len(a), len(b)); rng = n if closed else n - 1
            for j in range(rng):
                j2 = (j + 1) % n
                ia, ia2 = (min(j, len(a) - 1), min(j2, len(a) - 1)) if len(a) > 1 else (0, 0)
                ib, ib2 = (min(j, len(b) - 1), min(j2, len(b) - 1)) if len(b) > 1 else (0, 0)
                pts = [a[ia], a[ia2], b[ib2], b[ib]]
                cols = [colfn(i, j, p) for p in pts]
                self.face([va[ia], va[ia2], vb[ib2], vb[ib]], cols, slot, away=(cen[i] + cen[i + 1]) * .5, flat=flat)
        return vs

    def lathe(self, prof, colfn, slot="solid", seg=16, axis="z", origin=None, a0=0.0, flat=False):
        """绕轴旋转剖面 prof=[(r, h)]; r=0 收成一点。colfn(i 剖面段, j 环向面, p)。"""
        origin = origin or Vec()
        rings, cens = [], []
        for (r, h) in prof:
            ring = []
            for j in range(seg):
                a = a0 + j * 2 * math.pi / seg
                ca, sa = math.cos(a) * r, math.sin(a) * r
                p = V(ca, sa, h) if axis == "z" else V(ca, h, sa) if axis == "y" else V(h, ca, sa)
                ring.append(origin + p)
            rings.append(ring if r > 1e-7 else [ring[0]])
            cens.append(origin + (V(0, 0, h) if axis == "z" else V(0, h, 0) if axis == "y" else V(h, 0, 0)))
        return self.loft(rings, colfn, slot, closed=True, axis_pts=cens, flat=flat)

    def extrude_outline(self, outline, y0, y1, colfn, slot="solid", plane="xz", bevel=0.0, side_flat=True):
        """平面轮廓(2D 点)挤出成厚片: plane='xz' 轮廓在 x-z 平面、厚度沿 y。bevel: 两面各沿轮廓法向内缩一圈做倒角。colfn(p, 'cap'|'side')。"""
        def P(q, h):
            if plane == "xz": return V(q[0], h, q[1])
            if plane == "xy": return V(q[0], q[1], h)
            return V(h, q[0], q[1])
        n = len(outline)
        area = sum(outline[i][0] * outline[(i + 1) % n][1] - outline[(i + 1) % n][0] * outline[i][1] for i in range(n))
        sgn = 1.0 if area > 0 else -1.0
        def enorm(i):
            a, b = outline[i % n], outline[(i + 1) % n]
            dx, dz = b[0] - a[0], b[1] - a[1]; L = math.hypot(dx, dz) or 1
            return (dz / L * sgn, -dx / L * sgn)
        def inset(i, d):
            q = outline[i]
            if d <= 0: return q
            n0, n1 = enorm(i - 1), enorm(i)
            nx, nz = n0[0] + n1[0], n0[1] + n1[1]; L = math.hypot(nx, nz) or 1
            k = d / max(.35, (nx * n1[0] + nz * n1[1]) / L)
            return (q[0] - nx / L * k, q[1] - nz / L * k)
        if bevel > 0:
            rings = [[P(inset(i, bevel), y0) for i in range(n)], [P(outline[i], y0 + bevel) for i in range(n)],
                     [P(outline[i], y1 - bevel) for i in range(n)], [P(inset(i, bevel), y1) for i in range(n)]]
        else:
            rings = [[P(q, y0) for q in outline], [P(q, y1) for q in outline]]
        vs = [[self.v(p) for p in r] for r in rings]
        hs = [y0, y0 + bevel, y1 - bevel, y1] if bevel > 0 else [y0, y1]
        for i in range(len(rings) - 1):
            for j in range(n):
                j2 = (j + 1) % n
                pts = [rings[i][j], rings[i][j2], rings[i + 1][j2], rings[i + 1][j]]
                # 侧面朝外: 参照点 = 该边向内偏一点
                en = enorm(j); mid = ((outline[j][0] + outline[j2][0]) * .5 - en[0] * .05, (outline[j][1] + outline[j2][1]) * .5 - en[1] * .05)
                ref = P(mid, (hs[i] + hs[i + 1]) * .5)
                self.face([vs[i][j], vs[i][j2], vs[i + 1][j2], vs[i + 1][j]], [colfn(p, "side") for p in pts], slot, away=ref, flat=side_flat)
        ym = (y0 + y1) * .5
        cx = sum(q[0] for q in outline) / n; cz = sum(q[1] for q in outline) / n
        for vr, pr, h in ((vs[0], rings[0], y0), (vs[-1], rings[-1], y1)):
            ref = P((cx, cz), ym + (h - ym) * -10)   # 法线朝外 = 远离另一面
            self.face(list(vr), [colfn(p, "cap") for p in pr], slot, away=ref, flat=True)
        return vs

    def icosphere(self, c, r, sub, slot, colfn, scale=(1, 1, 1)):
        t = (1 + 5 ** .5) / 2
        verts = [V(-1, t, 0), V(1, t, 0), V(-1, -t, 0), V(1, -t, 0), V(0, -1, t), V(0, 1, t), V(0, -1, -t), V(0, 1, -t),
                 V(t, 0, -1), V(t, 0, 1), V(-t, 0, -1), V(-t, 0, 1)]
        verts = [p.normalized() for p in verts]
        faces = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
                 (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
        for _ in range(sub):
            cache = {}; nf = []
            def mid(a, b):
                k = (min(a, b), max(a, b))
                if k not in cache:
                    verts.append(((verts[a] + verts[b]) * .5).normalized()); cache[k] = len(verts) - 1
                return cache[k]
            for (a, b, cc) in faces:
                ab, bc, ca = mid(a, b), mid(b, cc), mid(cc, a)
                nf += [(a, ab, ca), (b, bc, ab), (cc, ca, bc), (ab, bc, ca)]
            faces = nf
        idx = [self.v(c + V(p.x * r * scale[0], p.y * r * scale[1], p.z * r * scale[2])) for p in verts]
        for f in faces:
            pts = [self.P[idx[k]] for k in f]
            self.face([idx[k] for k in f], [colfn(p - c) for p in pts], slot, away=c)

    # ---------------------------------------------------------------- 输出
    def finish(self, sharp_deg=38.0):
        """三角化 + 计算面角法线(同槽、非 flat、夹角 < sharp_deg 的相邻面平滑)。返回 (P, tris[(i,j,k)], N[3 per tri], C[3 per tri], slot per tri)。"""
        tris, tcol, tslot, tflat = [], [], [], []
        for (vv, cc, s, flat) in self.F:
            for (a, b, c) in triangulate([self.P[i] for i in vv]):
                tris.append((vv[a], vv[b], vv[c])); tcol.append((cc[a], cc[b], cc[c])); tslot.append(s); tflat.append(flat)
        fn = []
        for (a, b, c) in tris:
            n = (self.P[b] - self.P[a]).cross(self.P[c] - self.P[a])   # Unity 正面(顺时针)的法线
            fn.append(n)
        adj = {}
        for ti, t in enumerate(tris):
            for v in t: adj.setdefault(v, []).append(ti)
        cos_t = math.cos(math.radians(sharp_deg))
        N = []
        for ti, t in enumerate(tris):
            n0 = fn[ti].normalized(); out = []
            for v in t:
                if tflat[ti]: out.append(n0); continue
                acc = Vec()
                for tj in adj[v]:
                    if tflat[tj] or tslot[tj] != tslot[ti]: continue
                    nj = fn[tj]
                    if nj.normalized().dot(n0) >= cos_t: acc = acc + nj
                out.append(acc.normalized() if acc.length > 1e-12 else n0)
            N.append(out)
        print("[fabao] %s: %d tris, %d verts, slots=%s" % (self.name, len(tris), len(self.P), self.slots))
        return tris, N, tcol, tslot

    def export(self, sharp_deg=38.0, name=None):
        tris, N, C, S = self.finish(sharp_deg)
        name = name or self.name
        os.makedirs(OUT_FBX, exist_ok=True)
        path = os.path.join(OUT_FBX, name + ".fbx")
        write_fbx(path, name, self.P, tris, N, C, S, self.slots)
        return path


def triangulate(pts):
    n = len(pts)
    if n == 3: return [(0, 1, 2)]
    if n == 4:
        d02 = (pts[0] - pts[2]).length; d13 = (pts[1] - pts[3]).length
        return [(0, 1, 2), (0, 2, 3)] if d02 <= d13 else [(0, 1, 3), (1, 2, 3)]
    # 耳切(投影到面法线平面)
    nrm = -newell(pts)
    ax = max(range(3), key=lambda k: abs(nrm[k]))
    u, w = [(1, 2), (2, 0), (0, 1)][ax]
    sg = 1 if nrm[ax] > 0 else -1
    p2 = [(p[u], p[w]) for p in pts]
    idx = list(range(n)); out = []
    def cross2(o, a, b): return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    area = sum(p2[i][0] * p2[(i + 1) % n][1] - p2[(i + 1) % n][0] * p2[i][1] for i in range(n))
    ccw = area > 0
    guard = 0
    while len(idx) > 3 and guard < 10000:
        guard += 1; found = False
        for k in range(len(idx)):
            i0, i1, i2 = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            c = cross2(p2[i0], p2[i1], p2[i2])
            if (c > 0) != ccw or abs(c) < 1e-14: continue
            ok = True
            for j in idx:
                if j in (i0, i1, i2): continue
                a1 = cross2(p2[i0], p2[i1], p2[j]); a2 = cross2(p2[i1], p2[i2], p2[j]); a3 = cross2(p2[i2], p2[i0], p2[j])
                if ccw and a1 >= 0 and a2 >= 0 and a3 >= 0 or (not ccw) and a1 <= 0 and a2 <= 0 and a3 <= 0: ok = False; break
            if ok:
                out.append((i0, i1, i2)); idx.pop(k); found = True; break
        if not found:
            out.append((idx[0], idx[1], idx[2])); idx.pop(1)
    out.append(tuple(idx))
    return out


# ------------------------------------------------------------------ ASCII FBX 7.4 写出
def _arr(vals, per_line=24, fmt="%.6g"):
    s = [fmt % v for v in vals]
    return ",".join(s)


def write_fbx(path, name, P, tris, N, C, S, slots):
    """Unity 左手坐标 → FBX 右手(Y 上): z 取反并反转绕序(实测 Unity 导入时再把 z 取反、绕序翻回); 单位米(UnitScaleFactor=100)。"""
    pos = []
    for p in P: pos += [p.x, p.y, -p.z]      # 实测: Unity(bakeAxisConversion) 导入本文件时取反 z
    pvi, nrm, col, mat = [], [], [], []
    for ti, (a, b, c) in enumerate(tris):
        order = (0, 2, 1)
        vs = (a, b, c)
        for k, o in enumerate(order):
            vi = vs[o]
            pvi.append(vi if k < 2 else -(vi + 1))
            n = N[ti][o]; nrm += [n.x, n.y, -n.z]
            cc = C[ti][o]; col += [max(0.0, min(1.0, x)) for x in cc[:4]]
        mat.append(S[ti])
    gid, mid = 1000001, 2000001
    matids = [3000001 + i for i in range(len(slots))]
    L = []
    w = L.append
    w("; FBX 7.4.0 project file")
    w("; generated by Tools/Blender/fabao/fb.py")
    w("FBXHeaderExtension:  {\n\tFBXHeaderVersion: 1003\n\tFBXVersion: 7400\n\tCreator: \"qingyun fabao fb.py\"\n}")
    w("GlobalSettings:  {\n\tVersion: 1000\n\tProperties70:  {")
    for k, v in (("UpAxis", 1), ("UpAxisSign", 1), ("FrontAxis", 2), ("FrontAxisSign", 1), ("CoordAxis", 0), ("CoordAxisSign", 1),
                 ("OriginalUpAxis", 1), ("OriginalUpAxisSign", 1)):
        w("\t\tP: \"%s\", \"int\", \"Integer\", \"\",%d" % (k, v))
    w("\t\tP: \"UnitScaleFactor\", \"double\", \"Number\", \"\",100")
    w("\t\tP: \"OriginalUnitScaleFactor\", \"double\", \"Number\", \"\",100")
    w("\t}\n}")
    w("Definitions:  {\n\tVersion: 100\n\tCount: %d" % (2 + len(slots)))
    w("\tObjectType: \"Model\" {\n\t\tCount: 1\n\t}")
    w("\tObjectType: \"Geometry\" {\n\t\tCount: 1\n\t}")
    w("\tObjectType: \"Material\" {\n\t\tCount: %d\n\t}" % len(slots))
    w("}")
    w("Objects:  {")
    w("\tGeometry: %d, \"Geometry::%s\", \"Mesh\" {" % (gid, name))
    w("\t\tVertices: *%d {\n\t\t\ta: %s\n\t\t} " % (len(pos), _arr(pos)))
    w("\t\tPolygonVertexIndex: *%d {\n\t\t\ta: %s\n\t\t} " % (len(pvi), ",".join(str(i) for i in pvi)))
    w("\t\tGeometryVersion: 124")
    w("\t\tLayerElementNormal: 0 {\n\t\t\tVersion: 101\n\t\t\tName: \"\"\n\t\t\tMappingInformationType: \"ByPolygonVertex\"\n\t\t\tReferenceInformationType: \"Direct\"")
    w("\t\t\tNormals: *%d {\n\t\t\t\ta: %s\n\t\t\t} \n\t\t}" % (len(nrm), _arr(nrm)))
    w("\t\tLayerElementColor: 0 {\n\t\t\tVersion: 101\n\t\t\tName: \"Col\"\n\t\t\tMappingInformationType: \"ByPolygonVertex\"\n\t\t\tReferenceInformationType: \"Direct\"")
    w("\t\t\tColors: *%d {\n\t\t\t\ta: %s\n\t\t\t} \n\t\t}" % (len(col), _arr(col, fmt="%.4f")))
    w("\t\tLayerElementMaterial: 0 {\n\t\t\tVersion: 101\n\t\t\tName: \"\"\n\t\t\tMappingInformationType: \"ByPolygon\"\n\t\t\tReferenceInformationType: \"IndexToDirect\"")
    w("\t\t\tMaterials: *%d {\n\t\t\t\ta: %s\n\t\t\t} \n\t\t}" % (len(mat), ",".join(str(m) for m in mat)))
    w("\t\tLayer: 0 {\n\t\t\tVersion: 100")
    for t in ("LayerElementNormal", "LayerElementColor", "LayerElementMaterial"):
        w("\t\t\tLayerElement:  {\n\t\t\t\tType: \"%s\"\n\t\t\t\tTypedIndex: 0\n\t\t\t}" % t)
    w("\t\t}\n\t}")
    w("\tModel: %d, \"Model::%s\", \"Mesh\" {\n\t\tVersion: 232\n\t\tProperties70:  {" % (mid, name))
    w("\t\t\tP: \"Lcl Translation\", \"Lcl Translation\", \"\", \"A\",0,0,0")
    w("\t\t\tP: \"Lcl Rotation\", \"Lcl Rotation\", \"\", \"A\",0,0,0")
    w("\t\t\tP: \"Lcl Scaling\", \"Lcl Scaling\", \"\", \"A\",1,1,1")
    w("\t\t}\n\t\tShading: T\n\t\tCulling: \"CullingOff\"\n\t}")
    for i, s in enumerate(slots):
        w("\tMaterial: %d, \"Material::%s\", \"\" {\n\t\tVersion: 102\n\t\tShadingModel: \"phong\"\n\t\tMultiLayer: 0\n\t\tProperties70:  {" % (matids[i], s))
        w("\t\t\tP: \"DiffuseColor\", \"Color\", \"\", \"A\",0.8,0.8,0.8\n\t\t}\n\t}")
    w("}")
    w("Connections:  {")
    w("\tC: \"OO\",%d,0" % mid)
    w("\tC: \"OO\",%d,%d" % (gid, mid))
    for m in matids: w("\tC: \"OO\",%d,%d" % (m, mid))
    w("}")
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(L) + "\n")
    print("[fabao] wrote", path)
