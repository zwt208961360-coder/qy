"""
法宝模型(原创设计, 半写实国漫修仙风): 用 fb.MB 在 Unity 坐标里搭网格, 导出 FBX + 渲预览。
用法: python items.py [id ...]      (不给 id = 全部; 纯 Python, 不需要 Blender; 在 Blender 里 -b --python items.py -- id 也能跑)
各件的轴向/原点与游戏代码约定一致:
  sword_*      原点在护手(剑格)中心, 剑尖 +z, 剑身长 ~1.04 (代码再按 1 / 1.3 / 1.7 缩放)
  jade_shield  真实尺寸(直径 1.7), 盾面法线 = +y (对应原圆柱的 y 轴)
  qi_shell     半径 .5 的球(对应原 Sphere 基本体)
  water_orb    半径 ~.3 (原 .55 直径球 + .85 光晕)
  mana_orb     半径 .5 (原 Sphere 基本体)
  pestle       中心原点, 沿 z, 全长 ~2.0
  finger_lotus 中心原点, 花开向 +z
  xindeng_lamp 底面原点, y 向上, 高 ~1.75 (TownKit 心灯 s=1)
  yudeng_lamp  灯体中心原点, y 向上, 高 ~.55
"""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import importlib, fb
importlib.reload(fb)
from fb import MB, V, Vec, Vector, Mat3, lerp, lerpc, smooth01, vnoise

# ------------------------------------------------------------------ 调色板 (RGB 代码值, A=材质遮罩)
STEEL_EDGE = (0.90, 0.95, 1.00, 0.50)
STEEL_FLAT = (0.58, 0.67, 0.78, 0.44)
STEEL_RIDGE = (0.80, 0.87, 0.95, 0.50)
DARK_EDGE = (0.82, 0.86, 0.92, 0.50)
DARK_FLAT = (0.20, 0.23, 0.30, 0.42)
DARK_RIDGE = (0.36, 0.40, 0.48, 0.48)
RUNE_CYAN = (0.12, 0.55, 0.95, 1.00)      # 自发光 ×2.6 后才是亮青, 这里写暗一些才不发白
RUNE_GOLD = (0.85, 0.45, 0.10, 1.00)
GOLD = (0.90, 0.70, 0.32, 0.46)
GOLD_HI = (1.00, 0.86, 0.50, 0.48)
GOLD_D = (0.58, 0.42, 0.17, 0.40)
BRONZE = (0.45, 0.34, 0.20, 0.34)
PATINA = (0.30, 0.42, 0.36, 0.18)
JADE = (0.30, 0.76, 0.60, 0.30)
JADE_GLOW = (0.45, 1.00, 0.80, 0.62)
SILK_A = (0.10, 0.14, 0.24, 0.02)
SILK_B = (0.18, 0.25, 0.38, 0.05)
CRIMSON_A = (0.42, 0.07, 0.07, 0.02)
CRIMSON_B = (0.60, 0.13, 0.11, 0.05)
STONE = (0.40, 0.39, 0.37, 0.03)
LACQUER = (0.10, 0.08, 0.11, 0.20)


def C(c, k=1.0, a=None):
    return (c[0] * k, c[1] * k, c[2] * k, c[3] if a is None else a)


# ================================================================== 剑
def blade_sec(w, t, z):
    pts = [(w, 0), (w * .55, t * .45), (w * .1, t * .92), (0, t), (-w * .1, t * .92), (-w * .55, t * .45),
           (-w, 0), (-w * .55, -t * .45), (-w * .1, -t * .92), (0, -t), (w * .1, -t * .92), (w * .55, -t * .45)]
    return [V(x, y, z) for (x, y) in pts]


EDGE_F, FLAT_F, RIDGE_F = {0, 5, 6, 11}, {1, 4, 7, 10}, {2, 3, 8, 9}


def blade(mb, L, w0, w1, t0, t1, tip, runes, pal, rune_col, n_body=9):
    """剑身: 菱形带脊截面放样; runes=[(z0,z1)] 剑脊上的发光铭纹段。pal=(刃, 从, 脊)。"""
    zt = L - tip
    zs = set(round(z, 4) for z in [lerp(0.0, zt, i / n_body) for i in range(n_body + 1)])
    for a, b in runes:
        zs.add(round(a, 4)); zs.add(round(b, 4))
    zs = sorted(z for z in zs if z <= zt)
    tips = [0.18, 0.38, 0.56, 0.72, 0.85, 0.94]
    rings = []
    for z in zs:
        k = z / zt
        rings.append(blade_sec(lerp(w0, w1, k), lerp(t0, t1, k), z))
    for u in tips:
        z = zt + u * tip
        wk = (1 - u ** 1.7) ** .8
        rings.append(blade_sec(w1 * wk, t1 * (1 - u ** 2.2 * .7), z))
    rings.append([V(0, 0, L)])
    allz = zs + [zt + u * tip for u in tips] + [L]
    edge, flat, ridge = pal

    def col(i, j, p):
        zm = (allz[i] + allz[min(i + 1, len(allz) - 1)]) * .5
        if j in RIDGE_F:
            for a, b in runes:
                if a <= zm <= b:
                    return rune_col
            return ridge
        if j in EDGE_F:
            # 刃口越近剑尖越亮
            return lerpc(edge, (1, 1, 1, .5), smooth01((p.z - .6 * L) / (.4 * L)) * .4)
        # 剑从: 淡淡的云纹锻痕
        n = vnoise(p.x * 60, p.z * 9, 3.1)
        return lerpc(flat, C(flat, 1.18), smooth01((n - .35) * 2.2))
    mb.loft(rings, col, "solid", flat=True)


def sword_aura(mb, L, w, col):
    """剑芒: 剑身周围十字两片加色光带(中间亮, 向外与两端渐隐)。"""
    n = 10
    for plane in (0, 1):
        rings = []
        for i in range(n + 1):
            z = lerp(.04, L * 1.04, i / n)
            ww = w * (2.6 if plane == 0 else 1.2) * (1 - (i / n) ** 3 * .6)
            if plane == 0: rings.append([V(-ww, 0, z), V(0, 0, z), V(ww, 0, z)])
            else: rings.append([V(0, -ww, z), V(0, 0, z), V(0, ww, z)])

        def cf(i, j, p, plane=plane):
            zk = p.z / (L * 1.04)
            along = smooth01(zk / .15) * (1 - smooth01((zk - .75) / .25))
            off = abs(p.x if plane == 0 else p.y)
            core = 1 - min(1, off / (w * (2.6 if plane == 0 else 1.2) + 1e-6))
            return (col[0], col[1], col[2], .32 * along * core ** 1.5)
        mb.loft(rings, cf, "glow", closed=False)


def cloud_guard_outline(W=.118, z0=-.03, z1=.042):
    R = [(0.0, z0), (0.035, z0), (0.066, z0 + .008), (0.092, z0 + .022), (0.110, z0 + .040), (W, z0 + .060), (0.112, z0 + .076),
         (0.098, z0 + .082), (0.086, z0 + .075), (0.084, z0 + .062), (0.074, z0 + .052), (0.055, z0 + .052), (0.040, z0 + .06), (0.026, z1 - .002)]
    L = [(-x, z) for (x, z) in reversed(R[1:])]
    return R + [(0.0, z1)] + L


def moon_guard_outline():
    # 月牙护手: 两翼向剑尖方向弯起的新月, 中间一枚圆台
    R = [(0.0, -0.034), (0.04, -0.036), (0.08, -0.026), (0.115, -0.004), (0.135, 0.028), (0.14, 0.062), (0.128, 0.07),
         (0.118, 0.046), (0.1, 0.022), (0.07, 0.008), (0.045, 0.012), (0.03, 0.03)]
    L = [(-x, z) for (x, z) in reversed(R[1:])]
    return R + [(0.0, 0.034)] + L


def jade_dot(mb, y, r, h, col=JADE_GLOW, bezel=GOLD_HI, seg=10):
    s = 1 if y > 0 else -1
    mb.lathe([(r * 1.25, y), (r * 1.2, y + s * h * .3), (r, y + s * h * .35)], lambda i, j, p: bezel, "solid", seg=seg, axis="y")
    mb.lathe([(r, y + s * h * .35), (r * .8, y + s * h * .8), (0, y + s * h)], lambda i, j, p: col, "solid", seg=seg, axis="y")


def grip(mb, z0, z1, rx, ry, pal_a, pal_b, n=10):
    rings = []
    for i in range(n + 1):
        z = lerp(z0, z1, i / n); k = i / n
        waist = 1 - .1 * math.sin(k * math.pi)
        ring = []
        for j in range(8):
            a = j * math.pi / 4 + math.pi / 8
            ring.append(V(math.cos(a) * rx * waist, math.sin(a) * ry * waist, z))
        rings.append(ring)
    mb.loft(rings, lambda i, j, p: pal_a if (i + j) % 2 == 0 else pal_b, "solid", axis_pts=[V(0, 0, lerp(z0, z1, i / n)) for i in range(n + 1)], flat=False)


def sword_qingyun():
    mb = MB("sword_qingyun")
    L = 1.04
    runes = [(.06, .19), (.215, .3), (.325, .37), (.395, .42)]
    blade(mb, L, .041, .034, .0135, .011, .17, runes, (STEEL_EDGE, STEEL_FLAT, STEEL_RIDGE), RUNE_CYAN)
    # 云纹剑格(金) + 两面玉珠
    mb.extrude_outline([(x * .8, z) for (x, z) in cloud_guard_outline()], -.02, .02, lambda p, k: GOLD if k == "cap" else GOLD_D, "solid", bevel=.006)
    jade_dot(mb, .022, .013, .012)
    jade_dot(mb, -.022, .013, .012)
    # 握柄: 青缎缠柄 + 金箍
    mb.lathe([(.024, -.026), (.026, -.034), (.022, -.04)], lambda i, j, p: GOLD, "solid", seg=10)
    grip(mb, -.038, -.19, .0165, .02, SILK_A, SILK_B)
    # 剑首: 云头金首 + 玉心
    mb.lathe([(.021, -.188), (.028, -.196), (.031, -.212), (.024, -.224), (.029, -.236), (.022, -.25), (.012, -.257)],
             lambda i, j, p: GOLD if i % 2 == 0 else GOLD_D, "solid", seg=10)
    mb.lathe([(.012, -.257), (.008, -.262), (0, -.264)], lambda i, j, p: JADE_GLOW, "solid", seg=10)
    sword_aura(mb, L, .036, (.45, .85, 1.0))
    return mb.export()


def sword_guard():
    mb = MB("sword_guard")
    L = 1.02
    stars = [(.10 + k * .075, .10 + k * .075 + .016) for k in range(7)]
    blade(mb, L, .048, .04, .015, .012, .15, stars, (DARK_EDGE, DARK_FLAT, DARK_RIDGE), RUNE_GOLD, n_body=8)
    mb.extrude_outline([(x * .85, z) for (x, z) in moon_guard_outline()], -.024, .024, lambda p, k: GOLD if k == "side" else BRONZE, "solid", bevel=.007)
    jade_dot(mb, .026, .017, .014, col=(1.0, 0.5, 0.25, 0.66))
    jade_dot(mb, -.026, .017, .014, col=(1.0, 0.5, 0.25, 0.66))
    mb.lathe([(.027, -.03), (.03, -.04), (.025, -.047)], lambda i, j, p: GOLD, "solid", seg=10)
    grip(mb, -.045, -.2, .018, .022, CRIMSON_A, CRIMSON_B)
    # 环首 + 小剑穗结
    mb.lathe([(.024, -.198), (.03, -.206), (.026, -.214)], lambda i, j, p: GOLD, "solid", seg=10)
    ring = []
    for i in range(13):
        a = i / 12 * 2 * math.pi
        c = V(0, math.sin(a) * .045, -.255 + math.cos(a) * .04 - .0)
        ring.append(c)
    rings = []
    for i, c in enumerate(ring):
        a = i / 12 * 2 * math.pi
        nrm = V(0, math.sin(a), math.cos(a))
        rings.append([c + nrm * .01 * math.cos(b) + V(.01 * math.sin(b), 0, 0) for b in [k * math.pi / 3 for k in range(6)]])
    mb.loft(rings, lambda i, j, p: GOLD if j % 3 else GOLD_HI, "solid", axis_pts=ring)
    mb.lathe([(.0, -.3), (.012, -.302), (.014, -.312), (.008, -.322), (0, -.326)], lambda i, j, p: CRIMSON_B, "solid", seg=8)
    sword_aura(mb, L, .04, (1.0, .75, .4))
    return mb.export()


# ================================================================== 玉盾
def jade_shield():
    mb = MB("jade_shield")
    seg = 24
    up = [(0.0, .074), (.06, .071), (.105, .058), (.122, .044), (.148, .046), (.19, .046), (.205, .038), (.40, .044), (.56, .040),
          (.585, .030), (.612, .038), (.74, .034), (.78, .030)]
    prof = up + [(r, -h) for (r, h) in reversed(up)]
    rr = [r for (r, h) in prof]

    def jcol(i, j, p):
        r = math.hypot(p.x, p.z)
        n = vnoise(p.x * 7, p.z * 7, p.y * 3) * .6 + vnoise(p.x * 19, p.z * 19, 1.7) * .4
        base = lerpc((0.50, 0.88, 0.72, 0.32), (0.14, 0.52, 0.40, 0.30), smooth01(r / .8))
        base = lerpc(base, (0.06, 0.34, 0.26, 0.28), smooth01((n - .45) * 3) * .6)
        ra, rb = rr[i], rr[min(i + 1, len(rr) - 1)]
        # 内圈符文环(发光): 剖面第 4 段(.148~.19)的上下两面, 环向隔段
        if abs(ra - .148) < 1e-4 and abs(rb - .19) < 1e-4 or abs(ra - .19) < 1e-4 and abs(rb - .148) < 1e-4:
            return (0.50, 1.0, 0.85, 1.0) if j % 3 != 2 else (0.3, 0.75, 0.6, 0.6)
        # 中心玉钮: 微亮
        if ra < .11 and rb < .13:
            return lerpc(base, (0.55, 1.0, 0.85, 0.7), .8)
        # 外沿凹槽: 细金线
        if .58 < ra < .62 and .58 < rb < .62:
            return GOLD_HI
        return base
    mb.lathe(prof, jcol, "jade", seg=seg, axis="y")
    # 金包边
    rim = [(.78, .030), (.815, .032), (.85, .02), (.862, 0), (.85, -.02), (.815, -.032), (.78, -.030)]
    mb.lathe(rim, lambda i, j, p: GOLD if i in (1, 4) else GOLD_HI if i in (2, 3) else GOLD_D, "solid", seg=seg, axis="y")
    # 八朵如意云头
    head = [(-.03, .842), (-.05, .872), (-.044, .9), (-.02, .914), (0, .902), (.02, .914), (.044, .9), (.05, .872), (.03, .842)]
    for k in range(8):
        a = k * math.pi / 4 + math.pi / 8
        ca, sa = math.cos(a), math.sin(a)
        ol = [(x * ca + z * sa, -x * sa + z * ca) for (x, z) in head]
        mb.extrude_outline(ol, -.018, .018, lambda p, kk: GOLD if kk == "cap" else GOLD_D, "solid", bevel=.004)
    return mb.export(sharp_deg=50)


# ================================================================== 球/壳
def icosphere(mb, c, r, sub, slot, colfn, scale=(1, 1, 1)):
    mb.icosphere(c, r, sub, slot, colfn, scale)


def qi_shell():
    mb = MB("qi_shell")
    icosphere(mb, V(0, 0, 0), .5, 3, "shell_qi", lambda p: (1, 1, 1, 1))
    return mb.export(sharp_deg=80)


def ribbon(mb, pts, width_fn, colfn, slot="glow", up=V(0, 1, 0)):
    rings = []
    for i, p in enumerate(pts):
        a = pts[max(0, i - 1)]; b = pts[min(len(pts) - 1, i + 1)]
        t = (b - a).normalized()
        side = t.cross(up).normalized() if abs(t.dot(up)) < .95 else t.cross(V(1, 0, 0)).normalized()
        w = width_fn(i / (len(pts) - 1))
        rings.append([p - side * w, p, p + side * w])
    mb.loft(rings, lambda i, j, p, n=len(pts): colfn(i / (n - 1), p), slot, closed=False)


def water_orb():
    mb = MB("water_orb")
    icosphere(mb, V(0, 0, 0), .3, 2, "shell_water", lambda p: (1, 1, 1, 1))
    icosphere(mb, V(0, 0, 0), .05, 1, "glow", lambda p: (0.55, 0.85, 1.0, 0.55))
    # 珠内两股回旋水流(细, 中段亮两端隐)
    for k in range(2):
        pts = []
        for i in range(15):
            t = i / 14; a = t * math.pi * 2.4 + k * math.pi
            r = .19 * math.sin(t * math.pi) ** .7 + .015
            pts.append(V(math.cos(a) * r, (t - .5) * .36 * (1 if k == 0 else -1), math.sin(a) * r))
        ribbon(mb, pts, lambda t: .014 * math.sin(t * math.pi) + .003,
               lambda t, p: (0.35, 0.75, 1.0, .5 * math.sin(t * math.pi)), up=V(0, 0, 1))
    return mb.export(sharp_deg=80)


def band_ring(mb, r, w, tilt, seg, colfn, slot="glow"):
    m = Mat3.rot(tilt[0], "X") @ Mat3.rot(tilt[1], "Z")
    rings = []
    for j in range(seg + 1):
        a = j / seg * 2 * math.pi
        d = V(math.cos(a), 0, math.sin(a))
        rings.append([m @ (d * (r - w)), m @ (d * r), m @ (d * (r + w))])
    def cf(i, j, p):
        c = colfn(i, 1)
        e = max(0.0, 1 - abs(p.length - r) / w)
        return (c[0], c[1], c[2], c[3] * e)
    mb.loft(rings, cf, slot, closed=False)


def mana_orb():
    mb = MB("mana_orb")
    icosphere(mb, V(0, 0, 0), .5, 2, "shell_mana", lambda p: (1, 1, 1, 1))
    icosphere(mb, V(0, 0, 0), .12, 1, "glow", lambda p: (0.9, 0.95, 1.0, 0.45))
    # 两道符环(虚线, 中线亮、两边隐)
    band_ring(mb, .64, .02, (70, 15), 28, lambda i, j: (1.0, 0.92, 0.7, (.5 if i % 4 != 3 else .05) * (1.0 if j == 1 else .0)))
    band_ring(mb, .58, .014, (-60, -25), 24, lambda i, j: (0.85, 0.95, 1.0, (.45 if i % 3 != 2 else .05) * (1.0 if j == 1 else .0)))
    return mb.export(sharp_deg=80)


# ================================================================== 金刚杵
def prong(mb, pts, r0, r1, col, sides=5):
    rings = []
    for i, p in enumerate(pts):
        a = pts[max(0, i - 1)]; b = pts[min(len(pts) - 1, i + 1)]
        t = (b - a).normalized()
        u = t.cross(V(0, 1, 0)); u = u.normalized() if u.length > 1e-4 else V(1, 0, 0)
        w = t.cross(u).normalized()
        r = lerp(r0, r1, i / (len(pts) - 1))
        if i == len(pts) - 1:
            rings.append([p]); continue
        rings.append([p + (u * math.cos(k * 2 * math.pi / sides) + w * math.sin(k * 2 * math.pi / sides)) * r for k in range(sides)])
    mb.loft(rings, lambda i, j, p: col(i / (len(pts) - 1)), "solid", axis_pts=pts)


def pestle():
    mb = MB("pestle")
    half = [(.07, 0.0), (.066, .03), (.05, .055), (.056, .066), (.056, .088), (.044, .098),
            (.068, .125), (.084, .165), (.078, .205), (.05, .232), (.064, .246), (.064, .262), (.046, .272),
            (.062, .30), (.074, .335), (.05, .375), (.036, .392)]
    prof = [(r, -h) for (r, h) in reversed(half)] + half[1:]
    hs = [h for (r, h) in prof]

    def gcol(i, j, p):
        ha, hb = abs(hs[i]), abs(hs[min(i + 1, len(hs) - 1)])
        hm = (ha + hb) * .5
        if .066 <= hm <= .088: return RUNE_GOLD if j % 2 == 0 else GOLD_HI  # 握环: 发光梵文带
        if .1 <= hm <= .232:  # 莲瓣: 每瓣中亮边暗
            return GOLD_HI if j % 2 == 0 else GOLD_D
        if hm < .05: return lerpc(GOLD, (0.95, 0.55, 0.25, 0.6), .5)  # 中珠: 赤金微光
        return GOLD if (i % 2 == 0) else GOLD_D
    mb.lathe(prof, gcol, "solid", seg=10, axis="z")
    for e in (-1, 1):
        # 中股
        mb.lathe([(.036, e * .39), (.03, e * .6), (.022, e * .8), (.034, e * .86), (.0, e * 1.0)] if e > 0 else
                 [(.0, -1.0), (.034, -.86), (.022, -.8), (.03, -.6), (.036, -.39)],
                 lambda i, j, p: GOLD_HI if j % 2 == 0 else GOLD, "solid", seg=6, axis="z")
        # 四股外爪: 由摩竭口探出, 外鼓后收拢于中股尖下
        for k in range(4):
            a = k * math.pi / 2 + math.pi / 4
            d = V(math.cos(a), math.sin(a), 0)
            pts = []
            for i in range(8):
                t = i / 7
                rad = lerp(.045, .03, t) + .14 * math.sin(t * math.pi) ** 1.2
                h = lerp(.38, .86, t)
                pts.append(d * rad + V(0, 0, e * h))
            prong(mb, pts, .02, .006, lambda t: lerpc(GOLD, GOLD_HI, t), sides=5)
    # 金光: 杵身外十字两片加色光带(中段最亮, 两端渐隐), 战斗中远看也有一道金芒
    n = 12
    for plane in (0, 1):
        rings = []
        for i in range(n + 1):
            z = lerp(-1.04, 1.04, i / n)
            ww = .24 * (1 - (abs(z) / 1.04) ** 2 * .55)
            rings.append([V(-ww, 0, z), V(0, 0, z), V(ww, 0, z)] if plane == 0 else [V(0, -ww, z), V(0, 0, z), V(0, ww, z)])

        def acol(i, j, p, plane=plane):
            along = 1 - smooth01((abs(p.z) - .55) / .5)
            off = abs(p.x if plane == 0 else p.y)
            core = 1 - min(1, off / .24)
            return (1.0, 0.68, 0.25, .34 * along * core ** 1.6)
        mb.loft(rings, acol, "glow", closed=False)
    return mb.export(sharp_deg=40)


# ================================================================== 拈花指
def petal(mb, ang, tilt, L, W, cup, base_r, z0, colfn, slot="glow", nu=4):
    ca, sa = math.cos(ang), math.sin(ang)
    out, side = V(ca, sa, 0), V(-sa, ca, 0)
    rings = []
    for i in range(nu + 1):
        u = i / nu
        w = W * math.sin(min(1, u * 1.15) * math.pi * .92) * (1 - u ** 4)
        el = math.radians(tilt) * (1 - .35 * u)
        rr = base_r + L * u * math.cos(el)
        zz = z0 + L * u * math.sin(el) + L * .25 * u * u
        c = out * rr + V(0, 0, zz)
        if i == nu:
            rings.append([out * (base_r + L * math.cos(el)) + V(0, 0, z0 + L * math.sin(el) + L * .3)]); continue
        rings.append([c + side * (-w) + V(0, 0, cup * w / W * .6), c, c + side * w + V(0, 0, cup * w / W * .6)])
    mb.loft(rings, lambda i, j, p: colfn(i / nu, p), slot, closed=False)


def petal2(mb, ang, tilt, L, W, base_r, z0, colfn, nu=5, cup=.35):
    """实体莲瓣(花开向 +z, 双面): 宽圆瓣身 + 尖瓣尖, 瓣尖上翘; 正反两面各一层, 法线分别朝内/朝外。"""
    ca, sa = math.cos(ang), math.sin(ang)
    out, side = V(ca, sa, 0), V(-sa, ca, 0)
    th = W * .1
    for face in (1, -1):
        rings, ax = [], []
        for i in range(nu + 1):
            u = i / nu
            el = math.radians(tilt) + u * u * .7          # 越往瓣尖越上翘
            d = out * math.cos(el) + V(0, 0, math.sin(el))
            nin = out * -math.sin(el) + V(0, 0, math.cos(el))    # 瓣内侧法线(朝花心/上方)
            c = out * base_r + V(0, 0, z0) + d * (L * u) - nin * (th if face < 0 else 0)
            ax.append(c - nin * 3 * face)
            if i == nu:
                rings.append([c]); continue
            w = W * math.sin(min(1.0, u * 1.25 + .12) * math.pi * .78) * (1 - u ** 3 * .85) + .003
            cupv = nin * cup * w          # 瓣缘上卷: 瓣成浅勺形
            rings.append([c - side * w + cupv, c, c + side * w + cupv])
        mb.loft(rings, (lambda i, j, p, face=face: colfn(i / nu, face)), "solid", closed=False, axis_pts=ax)


def finger_lotus():
    mb = MB("finger_lotus")
    # 小而清楚的一朵莲: 外 6 瓣(平展, 白里透粉) + 内 6 瓣(半合, 更暖); 实体瓣(轮廓清楚), 只微自发光; 花心一点金
    def ocol(u, face):
        c = lerpc((0.40, 0.30, 0.20, 0.80), (0.42, 0.22, 0.28, 0.80), smooth01(u))
        return c if face > 0 else C(c, .7, .76)
    def icol(u, face):
        c = lerpc((0.46, 0.36, 0.20, 0.82), (0.46, 0.28, 0.30, 0.82), smooth01(u))
        return c if face > 0 else C(c, .75, .78)
    for k in range(6):
        petal2(mb, k * math.pi / 3, 18, .15, .06, .03, -.03, ocol)
    for k in range(6):
        petal2(mb, k * math.pi / 3 + math.pi / 6, 52, .11, .048, .02, -.015, icol, nu=4)
    # 莲蓬(金, 微光) + 一圈花蕊点
    mb.lathe([(0, .03), (.026, .028), (.03, .012), (.022, -.01), (0, -.02)],
             lambda i, j, p: (0.50, 0.38, 0.12, 0.72) if i < 2 else (0.62, 0.48, 0.20, 0.44), "solid", seg=10, axis="z")
    # 柔光晕: 一片朝 +z 的加色圆片(中心亮、外缘透明), 只是托底的光, 不再层层叠加
    ring = [[V(0, 0, -.02)]]
    for rr in (.06, .14, .22):
        ring.append([V(math.cos(a) * rr, math.sin(a) * rr, -.035) for a in [k * math.pi / 6 for k in range(12)]])
    mb.loft(ring, lambda i, j, p: (1.0, 0.72, 0.45, .32 * max(0.0, 1 - math.hypot(p.x, p.y) / .22) ** 2), "glow", closed=True, axis_pts=[V(0, 0, -5)] * 4)
    return mb.export(sharp_deg=70)


# ================================================================== 心灯
def lobe_b(p, lobes, a0=0.0):
    """绕 y 轴的花瓣相位: 瓣心 1, 瓣缝 0。"""
    ph = ((math.atan2(p.z, p.x) - a0) * lobes / (2 * math.pi)) % 1.0
    return math.sin(math.pi * ph)


def lobed(mb, prof, lobes, colfn, slot="solid", per=6, a0=0.0, axis_dy=0.0):
    """莲瓣形回转体(y 轴): prof=[(r, h, amp, lift)], 每圈半径按瓣相位起伏(amp), 瓣心高度偏移(lift, 瓣尖上翘/下垂)。"""
    n = lobes * per
    rings, ax = [], []
    for (r, h, amp, lift) in prof:
        ring = []
        for j in range(n):
            a = a0 + j * 2 * math.pi / n
            b = math.sin(math.pi * (j % per) / per) ** .8
            rr = r * (1 + amp * (b - .5))
            ring.append(V(math.cos(a) * rr, h + lift * b, math.sin(a) * rr))
        rings.append(ring if r > 1e-7 else [V(0, h, 0)])
        ax.append(V(0, h + axis_dy, 0))
    return mb.loft(rings, colfn, slot, closed=True, axis_pts=ax)


def lathe_y(mb, prof, colfn, slot="solid", seg=16, away_dy=0.0):
    """y 轴回转, 朝向参考点 = 轴上 (0, h+away_dy, 0): away_dy<0 法线朝上(碗内), >0 朝下(碗底)。"""
    rings, ax = [], []
    for (r, h) in prof:
        rings.append([V(math.cos(j * 2 * math.pi / seg) * r, h, math.sin(j * 2 * math.pi / seg) * r) for j in range(seg)] if r > 1e-7 else [V(0, h, 0)])
        ax.append(V(0, h + away_dy, 0))
    return mb.loft(rings, colfn, slot, closed=True, axis_pts=ax)


def xindeng_lamp(dmg=False):
    """佛前长明灯(立式): 六角石座 → 覆莲铜座 → 细灯柱(宝珠节) → 仰莲托 → 浅口灯盏(油面) → 灯芯与火焰。"""
    mb = MB("xindeng_lamp_dmg" if dmg else "xindeng_lamp")

    def soot(c, p):      # 半毁: 烟熏斑驳
        if not dmg: return c
        k = vnoise(p.x * 7 + 3, p.y * 7, p.z * 7)
        return C(c, .45 + .4 * k) if k < .6 else c
    # 六角石座
    mb.lathe([(.0, 0), (.5, 0), (.5, .08), (.46, .11), (.38, .11), (.38, .16), (0, .16)],
             lambda i, j, p: soot(C(STONE, .85 + .15 * (i % 2)), p), "solid", seg=6, axis="y", a0=math.pi / 6, flat=True)
    # 覆莲铜座: 八瓣向下覆盖, 瓣心金、瓣缝铜绿
    def fcol(i, j, p):
        b = lobe_b(p, 8)
        c = lerpc(lerpc(BRONZE, PATINA, .45), GOLD, smooth01(b * 1.3 - .1))
        if i == 0: c = lerpc(c, GOLD_HI, .4 * b)       # 瓣尖翻边一道亮金
        return soot(c, p)
    lobed(mb, [(.33, .165, .22, -.01), (.37, .2, .16, 0), (.34, .27, .10, 0), (.26, .33, .05, 0), (.15, .38, .0, 0), (.09, .41, 0, 0)],
          8, fcol, per=6)
    # 灯柱 + 两节宝珠
    stem = [(.09, .41), (.055, .46), (.045, .6), (.08, .66), (.085, .7), (.045, .76), (.04, .9), (.07, .95), (.075, .99), (.04, 1.04),
            (.036, 1.1), (.06, 1.15)]
    def scol(i, j, p):
        y = p.y
        if .64 < y < .72 or .93 < y < 1.0: return soot(GOLD_HI, p)
        return soot(lerpc(BRONZE, PATINA, .2 + .25 * vnoise(p.x * 30, y * 20, p.z * 30)), p)
    mb.lathe(stem, scol, "solid", seg=10, axis="y")
    # 仰莲托: 十二瓣向上外翻, 托住灯盏(瓣尖略翘出盏沿)
    def ucol(i, j, p):
        b = lobe_b(p, 12, math.pi / 12)
        c = lerpc(GOLD_D, GOLD, smooth01(b * 1.4 - .2))
        if i >= 2: c = lerpc(c, (0.95, 0.62, 0.42, 0.42), .35 * b)      # 瓣尖一抹赤金
        return soot(c, p)
    lobed(mb, [(.06, 1.14, 0, 0), (.13, 1.2, .12, 0), (.2, 1.27, .2, .01), (.26, 1.32, .26, .04)], 12, ucol, per=4, a0=math.pi / 12)
    # 浅口灯盏: 外壁(朝下) + 卷沿 + 内壁/油面(朝上)
    lathe_y(mb, [(.08, 1.27), (.2, 1.30), (.31, 1.355), (.37, 1.405)], lambda i, j, p: soot(GOLD, p), "solid", seg=20, away_dy=3)
    lathe_y(mb, [(.37, 1.405), (.385, 1.425), (.37, 1.44), (.35, 1.438)], lambda i, j, p: soot(GOLD_HI, p), "solid", seg=20, away_dy=-3)
    def ocol(i, j, p):
        r = math.hypot(p.x, p.z)
        if r > .3: return soot(GOLD_D, p)
        return soot(lerpc((0.42, 0.24, 0.07, 0.64), (0.16, 0.09, 0.04, 0.3), smooth01(r / .3)), p)     # 油面: 中心被灯焰映亮
    lathe_y(mb, [(.35, 1.438), (.3, 1.41), (.18, 1.40), (0, 1.398)], ocol, "solid", seg=20, away_dy=-3)
    # 灯芯 + 焰(外焰暖橙渐隐, 内焰亮黄); 半毁时焰苗缩小
    fk = .55 if dmg else 1.0
    def fl(prof): return [(r * fk, 1.40 + (h - 1.40) * fk) for (r, h) in prof]
    mb.lathe([(.012, 1.398), (.01, 1.45), (0, 1.48)], lambda i, j, p: (0.15, 0.1, 0.05, 0.0), "solid", seg=6, axis="y")
    mb.lathe(fl([(0, 1.41), (.065, 1.47), (.085, 1.56), (.062, 1.67), (.026, 1.77), (0, 1.84)]),
             lambda i, j, p: (1.0, 0.5, 0.15, .4 * (1 - i / 6)), "glow", seg=10, axis="y")
    mb.lathe(fl([(0, 1.43), (.034, 1.48), (.046, 1.56), (.03, 1.65), (0, 1.72)]),
             lambda i, j, p: (1.0, 0.85, 0.5, .85), "glow", seg=8, axis="y")
    return mb.export(sharp_deg=45)


def xindeng_lamp_old(dmg=False):
    mb = MB("xindeng_lamp_dmg" if dmg else "xindeng_lamp")
    # 六角石座(两层)
    mb.lathe([(.0, 0), (.6, 0), (.6, .1), (.54, .13), (.44, .13), (.44, .2), (.40, .22), (0, .22)],
             lambda i, j, p: C(STONE, .85 + .15 * (i % 2)), "solid", seg=6, axis="y", a0=math.pi / 6, flat=True)
    # 覆莲铜座
    prof = [(.38, .22), (.40, .25), (.36, .31), (.30, .36), (.22, .40), (.14, .42), (.10, .45)]
    mb.lathe(prof, lambda i, j, p: lerpc(BRONZE, GOLD_HI, .55) if j % 2 == 0 else lerpc(BRONZE, PATINA, .4), "solid", seg=16, axis="y")
    # 灯柱 + 三节宝珠
    stem = [(.10, .45), (.06, .5), (.05, .62), (.085, .68), (.09, .72), (.05, .78), (.045, .9), (.075, .95), (.08, .99), (.045, 1.04),
            (.04, 1.1), (.06, 1.14), (.08, 1.17), (.07, 1.2)]
    def scol(i, j, p):
        y = p.y
        if .66 < y < .74 or .93 < y < 1.0: return GOLD_HI
        return lerpc(BRONZE, PATINA, .25 + .25 * vnoise(p.x * 30, y * 20, p.z * 30))
    mb.lathe(stem, scol, "solid", seg=12, axis="y")
    # 灯盏: 托盘 + 两层仰莲瓣
    mb.lathe([(.07, 1.2), (.16, 1.25), (.3, 1.33), (.36, 1.40), (.34, 1.42), (.30, 1.41), (.0, 1.40)],
             lambda i, j, p: GOLD if i < 3 else (0.35, 0.22, 0.08, 0.6), "solid", seg=16, axis="y")
    for layer, (n, L, tilt, r0, y0, off) in enumerate(((12, .30, 38, .2, 1.27, 0), (12, .26, 62, .17, 1.31, math.pi / 12))):
        for k in range(n):
            if dmg and (k * 7 + layer * 3) % 4 == 0: continue      # 半毁: 崩掉几片莲瓣
            a = k * 2 * math.pi / n + off
            for side in (1, -1):
                lotus_petal3(mb, a, tilt, L, .12 if layer == 0 else .1, r0, y0, side,
                             lambda u, p, layer=layer: C(lerpc(GOLD if layer == 0 else GOLD_HI, (1.0, 0.62, 0.48, 0.4), u ** 2 * .7), .55 if dmg and vnoise(p.x * 9, p.y * 9, p.z * 9) > .5 else 1))
    # 灯芯 + 焰(两层发光); 半毁时焰苗缩小
    fk = .55 if dmg else 1.0
    def fl(prof): return [(r * fk, 1.42 + (h - 1.42) * fk) for (r, h) in prof]
    mb.lathe([(.012, 1.40), (.01, 1.47), (0, 1.5)], lambda i, j, p: (0.15, 0.1, 0.05, 0.0), "solid", seg=6, axis="y")
    mb.lathe(fl([(0, 1.42), (.075, 1.5), (.1, 1.62), (.072, 1.76), (.03, 1.88), (0, 1.96)]),
             lambda i, j, p: (1.0, 0.5, 0.15, .4 * (1 - i / 6)), "glow", seg=10, axis="y")
    mb.lathe(fl([(0, 1.45), (.038, 1.5), (.052, 1.6), (.034, 1.7), (0, 1.79)]),
             lambda i, j, p: (1.0, 0.85, 0.5, .85), "glow", seg=8, axis="y")
    return mb.export(sharp_deg=45)


def xindeng_lamp_dmg():
    return xindeng_lamp(True)


def lotus_petal3(mb, ang, tilt, L, W, base_r, y0, side, colfn, nu=4):
    """立体莲瓣(y 向上): side=1 上表面, -1 下表面(略向内收, 形成厚度)。"""
    ca, sa = math.cos(ang), math.sin(ang)
    out, tang = V(ca, 0, sa), V(-sa, 0, ca)
    th = .012 if side < 0 else 0
    rings = []
    for i in range(nu + 1):
        u = i / nu
        w = W * math.sin(min(1, u * 1.1) * math.pi * .9) * (1 - u ** 5) + .004
        el = math.radians(tilt) + u * .5
        c = out * (base_r + L * u * math.cos(el)) + V(0, y0 + L * u * math.sin(el) - th, 0)
        if i == nu:
            rings.append([out * (base_r + L * math.cos(el)) + V(0, y0 + L * math.sin(el) + .03, 0)]); continue
        cupv = -out * .03 * (w / W)
        rings.append([c - tang * w + cupv + V(0, .01 * w / W, 0), c, c + tang * w + cupv + V(0, .01 * w / W, 0)])
    ax = [out * base_r * 0.0 + V(0, y0 + (1 if side > 0 else -1) * 5, 0)] * (nu + 1)
    if side > 0:
        ax = [V(0, y0 + 2.0, 0) - out * 1.0] * (nu + 1)
    else:
        ax = [V(0, y0 - 2.0, 0) + out * 1.0] * (nu + 1)
    vs = mb.loft(rings, lambda i, j, p: colfn(i / nu, p) if side > 0 else C(colfn(i / nu, p), .7), "solid", closed=False, axis_pts=ax)


# ================================================================== 羽灯
def feather(mb, root, d, up, L, W, curl, colfn, n=6):
    d = d.normalized(); side = d.cross(up).normalized(); nrm = side.cross(d).normalized()
    rings = []
    for i in range(n + 1):
        u = i / n
        p = root + d * L * u + nrm * curl * L * u * u
        w = W * math.sin(min(1.0, .15 + u) * math.pi * .95) ** .7 * (1 - u ** 6)
        if i == n:
            rings.append([p]); continue
        rings.append([p - side * w + nrm * w * .25, p, p + side * w * .8 + nrm * w * .2])
    mb.loft(rings, lambda i, j, p: colfn(i / n, j), "solid", closed=False)
    # 背面
    rings2 = [[q - nrm * .004 for q in r] for r in rings]
    mb.loft(rings2, lambda i, j, p: C(colfn(i / n, j), .8), "solid", closed=False,
            axis_pts=[r[0] + nrm * 1.0 for r in rings2])


def yudeng_lamp():
    mb = MB("yudeng_lamp")
    # 灯体: 六面, 窄棱(漆木) + 宽面(发光的羽纹灯纸)
    angs = []
    for k in range(6):
        b = k * math.pi / 3
        angs += [b - .07, b + .07]
    ys = [-.17, -.14, -.05, .05, .14, .17]
    rs = [.10, .135, .15, .15, .135, .10]
    rings = [[V(math.cos(a) * r, y, math.sin(a) * r) for a in angs] for (y, r) in zip(ys, rs)]

    def bcol(i, j, p):
        if j % 2 == 0 or i == 0 or i == len(ys) - 2: return LACQUER if j % 2 == 0 else (0.25, 0.32, 0.45, 0.4)
        n = vnoise(p.x * 40, p.y * 25, p.z * 40)
        # 灯纸: 微微自发光的冷蓝, 竖向渐亮(灯焰在中下部)
        k = 1 - abs(p.y + .01) / .17
        return lerpc((0.06, 0.16, 0.40, 0.62), (0.16, 0.38, 0.80, 0.74), max(0, min(1, k * .8 + n * .3)))
    mb.loft(rings, bcol, "solid", axis_pts=[V(0, y, 0) for y in ys])
    # 顶盖(攒尖) + 宝珠 + 提环
    mb.lathe([(.10, .17), (.17, .19), (.16, .205), (.09, .23), (.04, .26), (.03, .275), (0, .28)],
             lambda i, j, p: LACQUER if i != 1 else (0.55, 0.65, 0.8, 0.5), "solid", seg=6, axis="y", a0=0.0, flat=True)
    mb.lathe([(0, .275), (.022, .29), (.022, .31), (0, .33)], lambda i, j, p: (0.6, 0.85, 1.0, 0.85), "solid", seg=8, axis="y")
    # 底座
    mb.lathe([(.10, -.17), (.12, -.19), (.08, -.215), (.03, -.23), (0, -.235)], lambda i, j, p: LACQUER if i % 2 else (0.55, 0.65, 0.8, 0.5),
             "solid", seg=6, axis="y", flat=True)
    # 顶上三根翎羽(向后上方弯), 底下三根垂羽
    def fcol(u, j):
        base = lerpc((0.92, 0.96, 1.0, 0.1), (0.25, 0.45, 0.95, 0.2), u)
        if u > .7: return lerpc(base, (0.45, 0.75, 1.0, 0.85), (u - .7) / .3)
        if j == 1: return base
        return C(base, .92)
    for k, a in enumerate((-.5, 0, .5)):
        d = V(math.sin(a) * .7, 1.1, -.45)
        feather(mb, V(math.sin(a) * .03, .27, -.02), d, V(0, 0, 1), .36 - abs(a) * .12, .045, -.3, fcol)
    for k in range(3):
        a = k * 2 * math.pi / 3 + .4
        d = V(math.cos(a) * .25, -1, math.sin(a) * .25)
        feather(mb, V(math.cos(a) * .03, -.23, math.sin(a) * .03), d, V(math.cos(a + 1.57), 0, math.sin(a + 1.57)), .2, .028, .25, fcol, n=5)
    # 灯心(从灯纸透出的光晕, 加色)
    icosphere(mb, V(0, 0, 0), .11, 1, "glow", lambda p: (0.5, 0.8, 1.0, 0.35))
    return mb.export(sharp_deg=45)


ITEMS = {
    "sword_qingyun": sword_qingyun, "sword_guard": sword_guard, "jade_shield": jade_shield, "qi_shell": qi_shell,
    "water_orb": water_orb, "mana_orb": mana_orb, "pestle": pestle, "finger_lotus": finger_lotus,
    "xindeng_lamp": xindeng_lamp, "xindeng_lamp_dmg": xindeng_lamp_dmg, "yudeng_lamp": yudeng_lamp,
}

def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    ids = [a for a in argv if a in ITEMS] or list(ITEMS)
    for i in ids:
        ITEMS[i]()


if __name__ == "__main__":
    main()
