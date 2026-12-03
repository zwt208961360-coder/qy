"""Pure-python geometry helpers for the character pipeline (Blender coords: Z up, character faces -Y,
character's LEFT is +X). No bpy here so it can be unit-tested in any python with mathutils or plain tuples."""
import math

def v(x, y, z): return (float(x), float(y), float(z))
def add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def mul(a, k): return (a[0] * k, a[1] * k, a[2] * k)
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def length(a): return math.sqrt(dot(a, a))
def norm(a):
    l = length(a)
    return (a[0] / l, a[1] / l, a[2] / l) if l > 1e-12 else (0.0, 0.0, 1.0)
def lerp(a, b, t): return a + (b - a) * t
def lerp3(a, b, t): return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t)
def clamp(x, a=0.0, b=1.0): return a if x < a else b if x > b else x
def smooth(e0, e1, x):
    if e1 == e0: return 0.0 if x < e0 else 1.0
    t = clamp((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t)
def gauss(d2, s): return math.exp(-d2 / (2 * s * s))

def catmull(pts, t):
    """pts: list of (key, value-tuple-or-float) sorted by key; returns smoothly interpolated value at t (monotone-ish)."""
    keys = [p[0] for p in pts]
    if t <= keys[0]: return pts[0][1]
    if t >= keys[-1]: return pts[-1][1]
    i = 0
    while keys[i + 1] < t: i += 1
    k0, k1 = keys[i], keys[i + 1]; u = (t - k0) / (k1 - k0)
    def g(j): return pts[max(0, min(len(pts) - 1, j))][1]
    p0, p1, p2, p3 = g(i - 1), g(i), g(i + 1), g(i + 2)
    def cr(a, b, c, d):
        # centripetal-free uniform CR with clamped tangents to avoid overshoot
        m1 = (c - a) * .5; m2 = (d - b) * .5
        lo, hi = min(b, c), max(b, c)
        u2, u3 = u * u, u * u * u
        r = (2 * u3 - 3 * u2 + 1) * b + (u3 - 2 * u2 + u) * m1 + (-2 * u3 + 3 * u2) * c + (u3 - u2) * m2
        span = hi - lo
        return max(lo - span * .15, min(hi + span * .15, r))
    if isinstance(p1, (int, float)): return cr(p0, p1, p2, p3)
    return tuple(cr(p0[q], p1[q], p2[q], p3[q]) for q in range(len(p1)))

def superellipse(theta, a, bf, bb, n=2.0):
    """theta: 0 = +X (char left), 90deg = front (-Y), 180 = right (-X), 270 = back (+Y)."""
    c, s = math.cos(theta), math.sin(theta)
    e = 2.0 / n
    x = a * math.copysign(abs(c) ** e, c)
    sy = math.copysign(abs(s) ** e, s)
    y = -(bf if s > 0 else bb) * sy
    return x, y

def frames(path):
    """parallel transport frames along a polyline: returns list of (T, N, B)."""
    n = len(path); out = []
    T = norm(sub(path[1], path[0]))
    up = (0, 0, 1) if abs(T[2]) < .9 else (0, 1, 0)
    N = norm(cross(up, T)); B = cross(T, N)
    for i in range(n):
        if i == 0: t = norm(sub(path[1], path[0]))
        elif i == n - 1: t = norm(sub(path[-1], path[-2]))
        else: t = norm(sub(path[i + 1], path[i - 1]))
        # rotate N to stay perpendicular to t
        N = norm(sub(N, mul(t, dot(N, t))))
        B = cross(t, N)
        out.append((t, N, B))
    return out

def bezier(p0, p1, p2, p3, n):
    pts = []
    for i in range(n):
        t = i / (n - 1); u = 1 - t
        pts.append(tuple(u * u * u * p0[k] + 3 * u * u * t * p1[k] + 3 * u * t * t * p2[k] + t * t * t * p3[k] for k in range(3)))
    return pts

def resample(path, n):
    """resample polyline to n points evenly by arc length."""
    d = [0.0]
    for i in range(1, len(path)): d.append(d[-1] + length(sub(path[i], path[i - 1])))
    L = d[-1]; out = []; j = 0
    for i in range(n):
        s = L * i / (n - 1)
        while j < len(d) - 2 and d[j + 1] < s: j += 1
        seg = d[j + 1] - d[j]; t = 0 if seg < 1e-9 else (s - d[j]) / seg
        out.append(lerp3(path[j], path[j + 1], t))
    return out
