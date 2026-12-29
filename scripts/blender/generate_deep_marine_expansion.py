"""GRIDROAM Deep Sea & Marine Life Expansion — 8 high-detail Blender 5.3 marine species
+ Special Twin-Cylinder 1-Hour Pro Scuba Tank + 256x256 transparent UI icons + studio QA sheet.

Matches scripts/blender/marine_fish.py & generate_marine_life.py exact shader contract:
  - Length ~1.0 m, snout at +Y (+0.5), tail at -Y (-0.5), dorsal +Z in Blender
    (exports axis_forward='Z', axis_up='Y', bake_space_transform=True -> Unity +Z snout, +Y up)
  - Vertex colour 'Col' (LINEAR), UVMap uv.x = swim wave share (0 snout -> 1 tail, or wing-span for EagleRay; 0 for rigid Tank)
  - Clean outward normals, smooth shading, zero loose verts, audited tri counts.

Usage:
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python scripts/blender/generate_deep_marine_expansion.py -- [preview_dir]
"""
import bisect
import math
import os
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix, noise

HERE = os.path.dirname(os.path.abspath(__file__))
MARINE_OUT = os.path.join(HERE, "../../Assets/GRIDROAM/Resources/MarineLife")
DIVE_OUT = os.path.join(HERE, "../../Assets/GRIDROAM/Resources/Diving")
ICON_OUT = os.path.join(HERE, "../../Assets/GRIDROAM/Resources/UI/Items")
BLEND_DIR = os.path.join(HERE, "blend_sources")
for _d in (MARINE_OUT, DIVE_OUT, ICON_OUT, BLEND_DIR):
    os.makedirs(_d, exist_ok=True)

sin, cos, pi, tau = math.sin, math.cos, math.pi, math.tau


def clamp(v, a, b):
    return max(a, min(b, v))


def smooth(a, b, x):
    d = b - a
    if abs(d) < 1e-6:
        return 0.0 if x < a else 1.0
    t = clamp((x - a) / d, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def mix(a, b, t):
    return tuple(p + (q - p) * t for p, q in zip(a, b))


def nz(p, f, o=0.0):
    return noise.noise(Vector((p.x * f + o, p.y * f, p.z * f)))


def grain(c, p, u, k=0.08):
    f = nz(p, 34.0) * k * 2.0 + (k * 0.65 if (int(u * 62.0) + int((p.z + 1.0) * 62.0)) & 1 else -k * 0.65)
    return tuple(clamp(v * (1.0 + f), 0.004, 0.99) for v in c)


def curve(P, n):
    """Catmull-Rom spline through control points P with n output segments."""
    P = [Vector(p) for p in P]
    Q = [P[0] * 2.0 - P[1]] + P + [P[-1] * 2.0 - P[-2]]
    out = []
    for i in range(n + 1):
        t = i / n * (len(P) - 1)
        k = min(int(t), len(P) - 2)
        t -= k
        a, b, c, d = Q[k:k + 4]
        out.append(0.5 * (2.0 * b + (c - a) * t + (2.0 * a - 5.0 * b + 4.0 * c - d) * t * t + (3.0 * b - a - 3.0 * c + d) * t ** 3))
    return out


def loft(bm, rings, cap_start=True, cap_end=True):
    R = [[bm.verts.new(p) for p in r] for r in rings]
    n = len(R[0])
    for a, b in zip(R, R[1:]):
        for j in range(n):
            bm.faces.new((a[j], a[(j + 1) % n], b[(j + 1) % n], b[j]))
    if cap_start:
        bm.faces.new(R[0][::-1])
    if cap_end:
        bm.faces.new(R[-1])


def pipe(bm, pts, rad, n=10, flat=1.0, ref=(0, 0, 1)):
    P = [Vector(p) for p in pts]
    rings = []
    for i, p in enumerate(P):
        d = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
        r = Vector(ref) if abs(d.dot(Vector(ref))) < 0.95 else Vector((0, 1, 0))
        a = d.cross(r).normalized()
        b = a.cross(d)
        w = rad(i / max(1, len(P) - 1)) if callable(rad) else rad
        rings.append([p + a * cos(tau * j / n) * w + b * sin(tau * j / n) * w * flat for j in range(n)])
    loft(bm, rings)


def ell(bm, c, r, seg=14, ring=8, warp=None):
    c = Vector(c)
    rows = []
    for i in range(1, ring):
        v = pi * i / ring
        row = []
        for j in range(seg):
            a = tau * j / seg
            d = Vector((sin(v) * cos(a), cos(v), sin(v) * sin(a)))
            q = Vector((d.x * r[0], d.y * r[1], d.z * r[2]))
            row.append(c + (warp(d, q) if warp else q))
        rows.append(row)
    loft(bm, rows)


def aerofoil_fin(bm, root, tip, c0, c1, thick, flat, bow=0.0, back=0.25):
    """Smooth aerofoil-section fin for sharks / pelagic predators."""
    root, tip, flat = Vector(root), Vector(tip), Vector(flat).normalized()
    rings = []
    for i in range(13):
        t = i / 12.0
        le = root.lerp(tip, t) + Vector((0.0, bow * sin(pi * t), 0.0))
        c = (c0 + (c1 - c0) * t) * (1.0 - 0.82 * (t ** 6)) * (1.0 - back * sin(pi * t))
        th = thick * (1.0 - 0.72 * t)
        ring = []
        for s, x in ((1, 0), (1, 0.06), (1, 0.2), (1, 0.45), (1, 0.8), (1, 1.0), (-1, 0.8), (-1, 0.45), (-1, 0.2), (-1, 0.06)):
            h = th * 2.6 * (math.sqrt(max(x, 0.0)) * 0.55 - 0.55 * x + 0.02) * s
            ring.append(le + Vector((0.0, -c * x, 0.0)) + flat * h)
        rings.append(ring)
    loft(bm, rings)


al = lambda p: clamp(0.5 - p.y, 0.0, 1.05)


def add(bm, L, make, rgb, sway=al, outward=True):
    old = set(bm.verts)
    of = set(bm.faces)
    make()
    vs = [v for v in bm.verts if v not in old]
    fs = [f for f in bm.faces if f not in of]
    if outward and fs:
        bmesh.ops.recalc_face_normals(bm, faces=fs)
    bm.normal_update()
    for v in vs:
        col = rgb(v.co, v.normal)
        v[L[0]] = (clamp(col[0], 0.004, 1.0), clamp(col[1], 0.004, 1.0), clamp(col[2], 0.004, 1.0), 1.0)
        v[L[1]] = sway(v.co)
    return vs


class Body:
    """Smooth Catmull-Rom lofted fish fuselage: prof entries = (y, top, bottom, half_width)."""
    def __init__(self, prof, rings=60, sides=26, e=0.90, z=0.0):
        q = curve([(a, b, c) for a, b, c, _ in prof], rings)
        w = curve([(a, d, 0.0) for a, _, _, d in prof], rings)
        self.y = [v.x for v in q]
        self.t = [max(0.0015, v.y) for v in q]
        self.b = [max(0.0015, v.z) for v in q]
        self.w = [max(0.0015, v.y) for v in w]
        self.n, self.e, self.z = sides, e, z
        self.neg = [-v for v in self.y]

    def at(self, y):
        i = max(1, min(len(self.y) - 1, bisect.bisect(self.neg, -y)))
        k = clamp((self.y[i - 1] - y) / max(1e-6, self.y[i - 1] - self.y[i]), 0.0, 1.0)
        f = lambda arr: arr[i - 1] + (arr[i] - arr[i - 1]) * k
        return f(self.t), f(self.b), f(self.w)

    def skin(self, side, y, h, out=1.0):
        t, b, w = self.at(y)
        return Vector((side * w * out * max(0.0, 1.0 - h * h) ** (self.e * 0.5), y, self.z + (t if h > 0 else b) * h * out))

    def make(self, bm):
        rings = []
        for y, t, b, w in zip(self.y, self.t, self.b, self.w):
            rings.append([
                (w * math.copysign(abs(sin(a)) ** self.e, sin(a)), y, self.z + (t if cos(a) > 0 else b) * cos(a))
                for a in [tau * j / self.n for j in range(self.n)]
            ])
        loft(bm, rings)

    def paint(self, bm, L, tone, sway=al):
        def c(p, n):
            t, b, _ = self.at(p.y)
            z = p.z - self.z
            h = clamp(z / (t if z > 0 else b), -1.0, 1.0)
            return tone(p, 0.5 - p.y, h)
        return add(bm, L, lambda: self.make(bm), c, sway)


def sheet(bm, L, root, tip, tone, rows=4, sway=al, bow=None, notch=0.0):
    n = len(root)
    R = [Vector(p) for p in root]
    T = [Vector(p) for p in tip]
    g = []
    for i in range(n):
        s = i / max(1, n - 1)
        ray = (i % 2 == 0)
        row = []
        for j in range(rows + 1):
            t = j / rows
            k = t * (1.0 if ray else 1.0 - notch)
            p = R[i].lerp(T[i], k)
            if bow:
                p = p + Vector(bow(s, t))
            v = bm.verts.new(p)
            c = tone(s, t, ray)
            v[L[0]] = (clamp(c[0], 0.004, 1.0), clamp(c[1], 0.004, 1.0), clamp(c[2], 0.004, 1.0), 1.0)
            v[L[1]] = sway(v.co)
            row.append(v)
        g.append(row)
    for a, b in zip(g, g[1:]):
        for j in range(rows):
            bm.faces.new((a[j], b[j], b[j + 1], a[j + 1]))


def rays(a, b, d=0.80):
    return lambda s, t, r: tuple(v * (1.0 if r else d) for v in mix(a, b, smooth(0.1, 1.0, t)))


def dorsal(bm, L, B, y0, y1, high, lean, tone, n=18, notch=0.0, under=False, rows=4):
    sg = -1 if under else 1
    root, tip = [], []
    for i in range(2 * n + 1):
        s = i / (2 * n)
        y = y0 + (y1 - y0) * s
        t, b, _ = B.at(y)
        z = B.z + sg * (b if under else t) * 0.93
        h = max(0.004, high(s))
        root.append((0.0, y, z))
        tip.append((0.0, y - lean * h, z + sg * h))
    sheet(bm, L, root, tip, tone, rows, notch=notch)


def tail(bm, L, B, y, size, fork, tone, n=12, long=0.0, spread=1.0, point=1.0):
    t, b, _ = B.at(y)
    root, tip = [], []
    for i in range(2 * n + 1):
        s = i / n - 1.0
        k = abs(s)
        root.append((0.0, y + 0.012 * (1.0 - k), B.z + (t if s > 0 else b) * s * 0.95))
        l = size * (1.0 - fork * (1.0 - k ** 1.4)) if fork > 0 else size * (1.0 - 0.24 * k ** 2.4)
        tip.append((0.0, y - l - long * (k ** 3), B.z + s * size * 0.82 * spread * (1.0 if fork > 0 else 0.9 + 0.1 * k) * point))
    sheet(bm, L, root, tip, tone, 5, notch=0.03)


def pair(bm, L, at, length, width, down, back, tone, n=7, out=0.6, round_=0.5, sway=al, notch=0.0, rows=4):
    for s in (-1, 1):
        root, tip = [], []
        a = Vector((s * at[0], at[1], at[2]))
        d = Vector((s * out, -back, -down)).normalized()
        o = Vector((s * 0.1, 0.35, -0.9))
        o = (o - d * o.dot(d)).normalized()
        for i in range(2 * n + 1):
            k = i / n - 1.0
            root.append(a + o * k * width * 0.28)
            tip.append(a + d * length * (1.0 - round_ * k * k) + o * k * width)
        sheet(bm, L, root, tip, tone, rows, sway, notch=notch)


def eyes(bm, L, B, y, h, r, iris, pupil=(0.006, 0.007, 0.010), sway=al, out=1.0):
    for s in (-1, 1):
        c = B.skin(s, y, h, out)
        add(bm, L, lambda: ell(bm, c - Vector((s * r * 0.35, 0.0, 0.0)), (r * 0.75, r, r), 14, 8), lambda p, n: iris, sway)
        add(bm, L, lambda: ell(bm, c + Vector((s * r * 0.12, 0.0, 0.0)), (r * 0.40, r * 0.62, r * 0.62), 14, 9), lambda p, n: pupil, sway)
        add(bm, L, lambda: ell(bm, c + Vector((s * r * 0.50, r * 0.20, r * 0.26)), (r * 0.07, r * 0.15, r * 0.15), 6, 4), lambda p, n: (0.86, 0.88, 0.90), sway)


def skin_line(bm, L, B, pts, r, rgb, sway=al, out=1.004):
    for s in (-1, 1):
        P = [B.skin(s, y, h, out) for y, h in pts]
        add(bm, L, lambda: pipe(bm, P, lambda t: r * sin(pi * min(1.0, 0.12 + t * 0.8)) + 0.0002, 5), lambda p, n: rgb, sway)


def gill(bm, L, B, y, rgb, r=0.0026, span=0.62, bow=0.038):
    skin_line(bm, L, B, [(y + bow * (1.0 - cos(pi * (i / 8.0 - 0.5))) - bow * 0.2, span - i / 8.0 * span * 1.9) for i in range(9)], r, rgb)


# =============================================================================
# 1. GIANT BLUEFIN TUNA (Dev Mavi Orkinos) — Pelagic Powerhouse (1.8 - 2.8 m)
# =============================================================================
def build_giant_tuna(bm, L):
    B = Body([
        (0.50, 0.006, 0.006, 0.006),
        (0.47, 0.032, 0.028, 0.024),
        (0.41, 0.068, 0.058, 0.050),
        (0.32, 0.108, 0.094, 0.078),
        (0.18, 0.136, 0.122, 0.098),
        (0.02, 0.138, 0.126, 0.100),
        (-0.14, 0.112, 0.102, 0.078),
        (-0.27, 0.066, 0.060, 0.044),
        (-0.36, 0.028, 0.026, 0.020),
        (-0.415, 0.017, 0.016, 0.013),
    ], rings=64, sides=28, e=0.92)
    navy, steel, silver, belly = (0.018, 0.048, 0.155), (0.14, 0.28, 0.44), (0.62, 0.69, 0.74), (0.88, 0.90, 0.90)

    def tone(p, u, h):
        c = mix(mix(belly, silver, smooth(-0.62, 0.02, h)), steel, smooth(0.08, 0.44, h))
        c = mix(c, navy, smooth(0.38, 0.80, h))
        # Subtle shimmering vertical silver flank bars
        if -0.35 < h < 0.25 and 0.25 < u < 0.82:
            bar = 0.5 + 0.5 * sin(p.y * 92.0 + nz(p, 8.0) * 1.6)
            c = mix(c, (0.78, 0.84, 0.88), 0.22 * bar * smooth(0.25, 0.0, h))
        return grain(c, p, u, 0.065)

    B.paint(bm, L, tone)
    dark_fin = rays((0.035, 0.070, 0.140), (0.09, 0.15, 0.24))
    gold_fin = rays((0.76, 0.58, 0.06), (0.94, 0.78, 0.12), 0.84)
    # 1st spiny dorsal + 2nd tall falcate dorsal + falcate anal
    dorsal(bm, L, B, 0.21, -0.02, lambda s: 0.078 * smooth(0.0, 0.14, s) * (1.0 - 0.76 * s), 0.48, dark_fin, 14, 0.10)
    dorsal(bm, L, B, -0.04, -0.15, lambda s: 0.118 * smooth(-0.08, 0.18, s) * (1.0 - 0.80 * s), 0.78, rays((0.18, 0.26, 0.34), (0.82, 0.66, 0.14)), 10)
    dorsal(bm, L, B, -0.06, -0.17, lambda s: 0.106 * smooth(-0.08, 0.18, s) * (1.0 - 0.82 * s), 0.78, rays((0.26, 0.32, 0.36), (0.86, 0.70, 0.14)), 10, under=True)
    # Signature yellow dorsal & ventral tuna finlets along caudal peduncle!
    for idx in range(8):
        fy = -0.175 - idx * 0.024
        fh = 0.024 * (1.0 - 0.45 * abs(idx / 7.0 - 0.4))
        dorsal(bm, L, B, fy, fy - 0.015, lambda s, h=fh: h * sin(pi * clamp(s, 0.08, 0.92)), 0.85, gold_fin, 2, rows=2)
        if idx < 7:
            dorsal(bm, L, B, fy - 0.008, fy - 0.022, lambda s, h=fh * 0.92: h * sin(pi * clamp(s, 0.08, 0.92)), 0.85, gold_fin, 2, under=True, rows=2)
    # Sweeping crescent lunate tail + lateral peduncle keels
    tail(bm, L, B, -0.408, 0.145, 0.82, dark_fin, n=13, long=0.028, spread=1.45)
    for sx in (-1, 1):
        add(bm, L, lambda: aerofoil_fin(bm, (sx * 0.012, -0.34, 0.0), (sx * 0.036, -0.395, 0.0), 0.065, 0.024, 0.005, (0, 0, 1)), lambda p, n: (0.04, 0.07, 0.12))
    # Sickle pectorals & pelvics
    pair(bm, L, (0.082, 0.22, -0.025), 0.195, 0.036, 0.22, 1.0, dark_fin, 7, 0.44, 0.35)
    pair(bm, L, (0.026, 0.17, -0.112), 0.078, 0.024, 0.82, 0.78, rays((0.28, 0.36, 0.42), (0.62, 0.68, 0.72)), 4, 0.22)
    eyes(bm, L, B, 0.388, 0.22, 0.019, (0.82, 0.78, 0.52))
    gill(bm, L, B, 0.245, (0.05, 0.10, 0.16), 0.0032, 0.66, 0.048)
    skin_line(bm, L, B, [(0.495 - 0.016 * i, -0.06 - 0.07 * i) for i in range(7)], 0.0030, (0.04, 0.07, 0.12))


# =============================================================================
# 2. GIANT DUSKY GROUPER (Dev Kaya Orfozu) — Heavy Reef Predator (1.3 - 2.0 m)
# =============================================================================
def build_giant_grouper(bm, L):
    B = Body([
        (0.50, 0.012, 0.018, 0.018),
        (0.47, 0.046, 0.052, 0.052),
        (0.41, 0.090, 0.084, 0.088),
        (0.31, 0.132, 0.114, 0.112),
        (0.18, 0.152, 0.130, 0.116),
        (0.02, 0.146, 0.126, 0.102),
        (-0.13, 0.118, 0.102, 0.076),
        (-0.24, 0.080, 0.070, 0.048),
        (-0.32, 0.058, 0.052, 0.030),
        (-0.355, 0.054, 0.048, 0.022),
    ], rings=60, sides=28, e=0.88)
    crimson, umber, gold_spot, cream = (0.42, 0.10, 0.065), (0.16, 0.075, 0.048), (0.78, 0.56, 0.22), (0.76, 0.64, 0.48)

    def tone(p, u, h):
        m = noise.voronoi(Vector((p.x * 11.0, p.y * 11.0, p.z * 11.0)))[0][0]
        c = mix(umber, crimson, smooth(0.12, 0.42, m + nz(p, 14.0) * 0.18))
        # Characteristic dusky grouper golden-cream leopard mottling along flanks
        spot = smooth(0.32, 0.56, nz(p, 16.0, 5.0)) * smooth(-0.3, 0.5, h)
        c = mix(c, gold_spot, 0.62 * spot)
        c = mix(c, cream, smooth(-0.38, -0.92, h))
        return grain(c, p, u, 0.11)

    B.paint(bm, L, tone)
    fin_tone = lambda s, t, r: tuple(v * (1.05 if r else 0.78) for v in (mix(umber, crimson, 0.55) if t < 0.86 else (0.90, 0.76, 0.42)))
    # Heavy notched spiny dorsal seamlessly joining broad rounded soft dorsal + rounded anal
    dorsal(bm, L, B, 0.25, -0.03, lambda s: 0.082 * smooth(0.0, 0.12, s) * (1.0 - 0.16 * s), 0.36, fin_tone, 13, 0.24)
    dorsal(bm, L, B, -0.015, -0.255, lambda s: 0.098 * smooth(-0.08, 0.20, s) * smooth(1.12, 0.72, s), 0.48, fin_tone, 12, 0.04)
    dorsal(bm, L, B, -0.05, -0.245, lambda s: 0.086 * smooth(-0.10, 0.24, s) * smooth(1.10, 0.70, s), 0.50, fin_tone, 9, 0.05, under=True)
    # Broad rounded paddle caudal tail with crisp pale rim
    tail(bm, L, B, -0.35, 0.165, 0.0, fin_tone, n=12, spread=0.84)
    # Wide muscular pectoral paddles & stout pelvics
    pair(bm, L, (0.100, 0.20, -0.040), 0.185, 0.078, 0.26, 0.78, fin_tone, 9, 0.62, 0.30)
    pair(bm, L, (0.042, 0.17, -0.118), 0.115, 0.042, 0.74, 0.72, fin_tone, 6, 0.32)
    # Heavy protruding lower jaw lip
    add(bm, L, lambda: pipe(bm, [(0.0, 0.44, -0.036), (0.0, 0.485, -0.022), (0.0, 0.506, -0.008)], lambda t: 0.036 * (1.0 - 0.45 * t), 12, 0.58), lambda p, n: mix(umber, cream, 0.25))
    eyes(bm, L, B, 0.382, 0.52, 0.025, (0.86, 0.62, 0.14))
    gill(bm, L, B, 0.215, (0.08, 0.03, 0.02), 0.0040, 0.58, 0.055)
    skin_line(bm, L, B, [(0.494 - 0.022 * i, -0.08 - 0.08 * i) for i in range(8)], 0.0046, (0.06, 0.02, 0.015))


# =============================================================================
# 3. GREATER AMBERJACK (Büyük Akya / Sarıkuyruk) — Sleek Trophy Predator (1.3 - 2.1 m)
# =============================================================================
def build_amberjack(bm, L):
    B = Body([
        (0.50, 0.006, 0.006, 0.006),
        (0.47, 0.030, 0.026, 0.020),
        (0.41, 0.066, 0.052, 0.038),
        (0.32, 0.102, 0.080, 0.054),
        (0.18, 0.120, 0.098, 0.064),
        (0.02, 0.116, 0.096, 0.060),
        (-0.14, 0.092, 0.078, 0.044),
        (-0.26, 0.056, 0.048, 0.026),
        (-0.34, 0.028, 0.026, 0.014),
        (-0.385, 0.022, 0.020, 0.010),
    ], rings=64, sides=26, e=0.90)
    bronze, amber, silver, white = (0.18, 0.24, 0.16), (0.82, 0.60, 0.14), (0.68, 0.72, 0.74), (0.90, 0.91, 0.89)

    def tone(p, u, h):
        c = mix(mix(white, silver, smooth(-0.65, -0.05, h)), bronze, smooth(0.18, 0.72, h))
        # Iconic amber-gold horizontal flank stripe from gill to tail
        stripe = smooth(0.24, 0.04, abs(h - 0.08)) * smooth(0.16, 0.28, u)
        c = mix(c, amber, 0.72 * stripe)
        # Signature dark amberjack diagonal eye-band from snout through eye to dorsal nape
        band_d = abs((h - 0.15) - (u - 0.10) * 3.8)
        if 0.02 < u < 0.26 and h > -0.10:
            c = mix(c, (0.16, 0.11, 0.04), 0.78 * smooth(0.18, 0.05, band_d))
        return grain(c, p, u, 0.07)

    B.paint(bm, L, tone)
    f_amber = rays((0.52, 0.36, 0.10), (0.84, 0.64, 0.18))
    f_dors = rays((0.20, 0.24, 0.18), (0.58, 0.46, 0.16))
    dorsal(bm, L, B, 0.22, 0.08, lambda s: 0.048 * smooth(0.0, 0.16, s) * (1.0 - 0.60 * s), 0.50, f_dors, 8, 0.18)
    dorsal(bm, L, B, 0.06, -0.28, lambda s: (0.095 * math.exp(-s * 4.5) + 0.026) * smooth(-0.04, 0.08, s) * (1.0 - 0.35 * s), 0.62, f_dors, 22, 0.04)
    dorsal(bm, L, B, -0.02, -0.28, lambda s: (0.078 * math.exp(-s * 4.2) + 0.022) * smooth(-0.04, 0.10, s) * (1.0 - 0.35 * s), 0.62, f_amber, 16, 0.04, under=True)
    tail(bm, L, B, -0.38, 0.155, 0.76, f_amber, n=12, long=0.022, spread=1.30)
    pair(bm, L, (0.054, 0.23, -0.024), 0.155, 0.032, 0.26, 0.96, f_amber, 7, 0.38, 0.32)
    pair(bm, L, (0.022, 0.18, -0.092), 0.088, 0.026, 0.80, 0.72, rays((0.68, 0.62, 0.42), (0.86, 0.74, 0.38)), 5, 0.22)
    eyes(bm, L, B, 0.392, 0.28, 0.0185, (0.84, 0.66, 0.22))
    gill(bm, L, B, 0.255, (0.12, 0.14, 0.10), 0.0028, 0.62, 0.045)
    skin_line(bm, L, B, [(0.494 - 0.015 * i, -0.08 - 0.08 * i) for i in range(6)], 0.0028, (0.10, 0.10, 0.08))


# =============================================================================
# 4. COMMON DENTEX (Sinarit) — Aegean/Marmara Electric-Blue Reef Predator (0.85 - 1.30 m)
# =============================================================================
def build_dentex(bm, L):
    B = Body([
        (0.50, 0.008, 0.008, 0.007),
        (0.48, 0.040, 0.028, 0.022),
        (0.44, 0.088, 0.052, 0.038),
        (0.37, 0.136, 0.078, 0.054),
        (0.26, 0.168, 0.104, 0.064),
        (0.13, 0.164, 0.112, 0.064),
        (-0.02, 0.138, 0.104, 0.054),
        (-0.16, 0.098, 0.078, 0.038),
        (-0.27, 0.054, 0.046, 0.022),
        (-0.34, 0.038, 0.036, 0.013),
    ], rings=62, sides=28, e=0.88)
    cobalt, rose_silver, pearl = (0.12, 0.22, 0.56), (0.66, 0.58, 0.68), (0.88, 0.86, 0.88)

    def tone(p, u, h):
        c = mix(mix(pearl, rose_silver, smooth(-0.68, 0.08, h)), cobalt, smooth(0.18, 0.82, h))
        # Electric sapphire scale flecks characteristic of live underwater Sinarit!
        q = noise.voronoi(Vector((0.0, p.y * 34.0, p.z * 34.0)))[0][0]
        if h > 0.0 and u > 0.14:
            c = mix((0.10, 0.52, 0.96), c, smooth(0.09, 0.22, q))
        # Subtle rosy-gold blush over forehead & cheeks
        if u < 0.24 and h > -0.15:
            c = mix(c, (0.76, 0.42, 0.48), 0.35 * smooth(0.24, 0.08, u))
        return grain(c, p, u, 0.075)

    B.paint(bm, L, tone)
    f_rose = rays((0.52, 0.32, 0.46), (0.82, 0.52, 0.58))
    f_blue = rays((0.18, 0.32, 0.62), (0.68, 0.44, 0.54))
    dorsal(bm, L, B, 0.24, -0.24, lambda s: 0.078 * smooth(0.0, 0.10, s) * (1.0 - 0.32 * s), 0.42, f_blue, 20, 0.18)
    dorsal(bm, L, B, -0.06, -0.24, lambda s: 0.060 * smooth(-0.08, 0.18, s) * (1.0 - 0.45 * s), 0.50, f_rose, 9, 0.08, under=True)
    tail(bm, L, B, -0.335, 0.168, 0.58, rays((0.46, 0.22, 0.34), (0.80, 0.42, 0.48)), n=12, spread=1.08)
    pair(bm, L, (0.058, 0.21, -0.036), 0.195, 0.032, 0.32, 1.0, f_rose, 7, 0.32, 0.32)
    pair(bm, L, (0.022, 0.16, -0.106), 0.090, 0.028, 0.80, 0.72, f_rose, 5, 0.22)
    eyes(bm, L, B, 0.378, 0.42, 0.024, (0.86, 0.72, 0.28))
    gill(bm, L, B, 0.242, (0.20, 0.18, 0.36), 0.0030, 0.60, 0.044)
    skin_line(bm, L, B, [(0.492 - 0.013 * i, -0.12 - 0.09 * i) for i in range(6)], 0.0030, (0.22, 0.10, 0.14))
    # Signature Dentex canine teeth near the front of the jaw
    for sx in (-1, 1):
        for i in range(3):
            q = B.skin(sx, 0.486 - 0.010 * i, -0.10 - 0.06 * i)
            add(bm, L, lambda q=q, sx=sx: pipe(bm, [q + Vector((0, 0, 0.003)), q + Vector((sx * 0.001, 0.002, -0.007))], lambda t: 0.0024 * (1.0 - t) + 0.0004, 4), lambda p, n: (0.92, 0.90, 0.84))


# =============================================================================
# 5. ATLANTIC SAILFISH (Yelken Balığı) — Towering Cobalt Sail Giant (2.3 - 3.2 m)
# =============================================================================
def build_sailfish(bm, L):
    B = Body([
        (0.24, 0.010, 0.010, 0.009),
        (0.21, 0.028, 0.024, 0.020),
        (0.16, 0.052, 0.042, 0.032),
        (0.08, 0.072, 0.060, 0.042),
        (-0.02, 0.076, 0.066, 0.044),
        (-0.14, 0.066, 0.056, 0.036),
        (-0.26, 0.044, 0.038, 0.022),
        (-0.35, 0.024, 0.022, 0.013),
        (-0.415, 0.014, 0.013, 0.009),
    ], rings=60, sides=24, e=0.88)
    cobalt, azure, silver, belly = (0.020, 0.065, 0.24), (0.08, 0.30, 0.62), (0.64, 0.72, 0.78), (0.90, 0.92, 0.92)

    def tone(p, u, h):
        c = mix(mix(belly, silver, smooth(-0.62, -0.02, h)), azure, smooth(0.05, 0.45, h))
        c = mix(c, cobalt, smooth(0.45, 0.82, h))
        # Electric turquoise vertical dotted bars along flanks
        if -0.25 < h < 0.45 and 0.32 < u < 0.84:
            col_b = smooth(0.45, 0.88, sin(p.y * 85.0)) * smooth(0.2, 0.8, sin(p.z * 110.0))
            c = mix(c, (0.18, 0.74, 0.96), 0.58 * col_b)
        return grain(c, p, u, 0.06)

    B.paint(bm, L, tone)
    # Long needle spear bill (+0.20 -> +0.50) + sharp lower jaw
    add(bm, L, lambda: pipe(bm, [(0, 0.19, 0.007), (0, 0.26, 0.007), (0, 0.36, 0.009), (0, 0.498, 0.012)], lambda t: 0.022 * ((1.0 - t) ** 2.0) + 0.006 * (1.0 - t) + 0.0014, 10, 0.55), lambda p, n: mix(cobalt, silver, 0.4 * smooth(0.2, -0.6, n.z)))
    add(bm, L, lambda: pipe(bm, [(0, 0.16, -0.020), (0, 0.23, -0.012), (0, 0.29, -0.004)], lambda t: 0.016 * (1.0 - t) + 0.0012, 8, 0.55), lambda p, n: silver)

    # ICONIC TOWERING SPOTTED ROYAL-BLUE SAIL FIN!
    def sail_tone(s, t, r):
        base = mix((0.025, 0.09, 0.36), (0.08, 0.34, 0.78), smooth(0.05, 0.85, t))
        # Dark midnight-sapphire polka spots across the translucent sail
        sp = sin(s * 54.0) * sin(t * 24.0 + s * 10.0)
        if sp > 0.52 and 0.18 < t < 0.90:
            base = (0.012, 0.022, 0.085)
        return tuple(v * (1.05 if r else 0.78) for v in base)

    dorsal(bm, L, B, 0.135, -0.255,
           lambda s: (0.245 * sin(pi * clamp(s * 0.86 + 0.12, 0.04, 0.98)) ** 0.75 + 0.032 * sin(pi * s * 2.0)) * smooth(-0.02, 0.06, s),
           0.26, sail_tone, n=28, notch=0.04, rows=6)
    # Small 2nd dorsal + twin anal fins
    dk = rays(cobalt, azure)
    dorsal(bm, L, B, -0.285, -0.345, lambda s: 0.036 * (1.0 - 0.55 * s), 0.55, dk, 5, rows=3)
    dorsal(bm, L, B, -0.145, -0.245, lambda s: 0.062 * smooth(-0.06, 0.18, s) * (1.0 - 0.70 * s), 0.65, dk, 8, under=True)
    dorsal(bm, L, B, -0.295, -0.350, lambda s: 0.032 * (1.0 - 0.55 * s), 0.55, dk, 5, under=True, rows=3)
    # Huge sweeping crescent tail
    tail(bm, L, B, -0.410, 0.155, 0.86, dk, n=13, long=0.032, spread=1.55)
    # Scythe pectorals + extra-long dramatic trailing pelvic ribbons!
    pair(bm, L, (0.036, 0.105, -0.026), 0.165, 0.024, 0.34, 0.95, dk, 6, 0.46, 0.35)
    pair(bm, L, (0.012, 0.095, -0.056), 0.240, 0.016, 0.55, 0.92, rays((0.03, 0.10, 0.30), (0.10, 0.35, 0.72)), 5, 0.18, 0.20)
    eyes(bm, L, B, 0.182, 0.26, 0.0145, (0.72, 0.80, 0.86))
    gill(bm, L, B, 0.105, cobalt, 0.0022, 0.64, 0.032)


# =============================================================================
# 6. GILT-HEAD SEA BREAM (Altın Çipura) — Mediterranean Coastal Icon (0.45 - 0.75 m)
# =============================================================================
def build_sea_bream(bm, L):
    B = Body([
        (0.50, 0.007, 0.007, 0.006),
        (0.48, 0.034, 0.026, 0.020),
        (0.44, 0.078, 0.050, 0.036),
        (0.37, 0.126, 0.080, 0.050),
        (0.25, 0.164, 0.112, 0.060),
        (0.11, 0.166, 0.122, 0.060),
        (-0.04, 0.142, 0.110, 0.050),
        (-0.18, 0.096, 0.080, 0.034),
        (-0.28, 0.052, 0.046, 0.018),
        (-0.345, 0.038, 0.036, 0.012),
    ], rings=60, sides=28, e=0.88)
    steel, silver, pearl, gold = (0.24, 0.30, 0.36), (0.72, 0.76, 0.79), (0.90, 0.92, 0.92), (0.96, 0.74, 0.10)

    def tone(p, u, h):
        c = mix(mix(pearl, silver, smooth(-0.62, 0.04, h)), steel, smooth(0.24, 0.82, h))
        # Iconic bright GOLD brow bar between the eyes (gives "Altın Çipura" its name!)
        if 0.06 < u < 0.16 and h > 0.34:
            bar = smooth(0.05, 0.09, u) * smooth(0.16, 0.12, u) * smooth(0.32, 0.55, h)
            c = mix(c, gold, 0.92 * bar)
        # Signature black + faint orange shoulder blotch behind gill cover
        d_spot = math.hypot((u - 0.25) * 4.5, (h - 0.30) * 3.0)
        if d_spot < 0.32:
            c = mix(c, (0.04, 0.05, 0.06), smooth(0.26, 0.10, d_spot))
        # Subtle warm golden cheek tint on operculum
        if 0.14 < u < 0.25 and -0.25 < h < 0.25:
            c = mix(c, (0.86, 0.66, 0.32), 0.30 * smooth(0.25, 0.18, u))
        return grain(c, p, u, 0.065)

    B.paint(bm, L, tone)
    f_sil = rays((0.40, 0.44, 0.48), (0.76, 0.78, 0.76))
    f_tail = lambda s, t, r: tuple(v * (1.02 if r else 0.82) for v in (mix((0.46, 0.50, 0.54), (0.06, 0.08, 0.10), smooth(0.75, 0.95, t))))
    dorsal(bm, L, B, 0.22, -0.24, lambda s: 0.068 * smooth(0.0, 0.12, s) * (1.0 - 0.34 * s), 0.42, f_sil, 19, 0.14)
    dorsal(bm, L, B, -0.06, -0.24, lambda s: 0.052 * smooth(-0.10, 0.20, s) * (1.0 - 0.45 * s), 0.48, f_sil, 9, 0.08, under=True)
    tail(bm, L, B, -0.34, 0.165, 0.56, f_tail, n=12, spread=1.06)
    pair(bm, L, (0.054, 0.21, -0.032), 0.185, 0.030, 0.30, 1.0, rays((0.62, 0.62, 0.52), (0.82, 0.76, 0.54)), 7, 0.32, 0.32)
    pair(bm, L, (0.020, 0.16, -0.108), 0.082, 0.026, 0.80, 0.70, f_sil, 5, 0.20)
    eyes(bm, L, B, 0.382, 0.36, 0.023, (0.88, 0.74, 0.28))
    gill(bm, L, B, 0.248, (0.18, 0.22, 0.26), 0.0028, 0.60, 0.044)
    skin_line(bm, L, B, [(0.492 - 0.012 * i, -0.12 - 0.10 * i) for i in range(5)], 0.0026, (0.20, 0.22, 0.24))


# =============================================================================
# 7. SPOTTED EAGLE RAY (Benekli Kartal Vatozu) — Sweeping Winged Giant (2.2 - 2.9 m)
# =============================================================================
def build_eagle_ray(bm, L):
    # Wings flap smoothly in DiveCreature vertex shader (_Vertical = 1) via uv.x growing along wingspan!
    wing_sway = lambda p: min(1.22, abs(p.x) * 1.65) + 0.10
    back, spot_col, white = (0.055, 0.082, 0.145), (0.84, 0.88, 0.90), (0.90, 0.91, 0.90)
    P = curve([
        (0.0, 0.310, 0.0),
        (0.055, 0.280, 0.0),
        (0.145, 0.205, 0.0),
        (0.305, 0.105, 0.0),
        (0.490, 0.005, 0.0),
        (0.615, -0.075, 0.0),
        (0.510, -0.115, 0.0),
        (0.335, -0.135, 0.0),
        (0.185, -0.178, 0.0),
        (0.080, -0.225, 0.0),
        (0.0, -0.240, 0.0),
    ], 48)
    rim = [(p.x, p.y) for p in P] + [(-p.x, p.y) for p in P[-2:0:-1]]
    k = len(rim)
    cy = 0.03
    hump = lambda x, y, q: 0.068 * max(0.0, 1.0 - q ** 1.5) * math.exp(-(x * 3.8) ** 2) + 0.013 * (1.0 - q) + 0.0025

    def body_make():
        for top in (1, -1):
            g = []
            for i in range(13):
                q = i / 12.0
                row = []
                for x, y in rim:
                    X, Y = x * q, cy + (y - cy) * q
                    h = hump(X, Y, q)
                    row.append(bm.verts.new((X, Y, h if top > 0 else -h * 0.52)))
                    if i == 0:
                        row = row * k
                        break
                g.append(row)
            for i in range(12):
                for j in range(k):
                    f = [g[i][j], g[i][(j + 1) % k], g[i + 1][(j + 1) % k], g[i + 1][j]] if i else [g[0][0], g[1][(j + 1) % k], g[1][j]]
                    bm.faces.new(f if top < 0 else f[::-1])
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0003)

    def tone(p, n):
        if n.z < -0.05:
            c = white
            # Dark underside wingtip border + 5 pairs of ventral gill slits
            c = mix(c, back, smooth(0.42, 0.58, abs(p.x) + 0.25 * max(0.0, -p.y)))
            for gi in range(5):
                if 0.032 < abs(p.x) < 0.088:
                    c = mix((0.28, 0.24, 0.26), c, smooth(0.003, 0.007, abs(p.y - 0.140 + 0.026 * gi)))
            return c
        # Iconic Spotted Eagle Ray white rings & dots scattered across deep indigo wings!
        v_d = noise.voronoi(Vector((p.x * 20.0, p.y * 20.0, 1.5)))[0][0]
        ring = smooth(0.24, 0.13, abs(v_d - 0.20)) + smooth(0.12, 0.05, v_d) * 0.8
        mask = smooth(0.26, 0.16, p.y) * smooth(0.58, 0.48, abs(p.x))
        c = mix(back, spot_col, clamp(ring * mask * 0.92, 0.0, 0.92))
        return grain(c, p, p.x + 0.5, 0.05)

    add(bm, L, body_make, tone, wing_sway)
    # Protruding duck-bill cephalic head & snout (signature Eagle Ray silhouette!)
    add(bm, L, lambda: ell(bm, (0.0, 0.340, 0.024), (0.068, 0.118, 0.044), 18, 10),
        lambda p, n: white if n.z < -0.15 else mix(back, (0.10, 0.14, 0.22), 0.35), lambda p: 0.08)
    # Raised lateral eyes on both sides of the protruding head
    for sx in (-1, 1):
        ec = Vector((sx * 0.058, 0.305, 0.046))
        add(bm, L, lambda ec=ec: ell(bm, ec, (0.015, 0.020, 0.015), 12, 7), lambda p, n: back, lambda p: 0.08)
        add(bm, L, lambda ec=ec, sx=sx: ell(bm, ec + Vector((sx * 0.009, 0.004, 0.003)), (0.007, 0.011, 0.010), 10, 6), lambda p, n: (0.78, 0.68, 0.28), lambda p: 0.08)
        add(bm, L, lambda ec=ec, sx=sx: ell(bm, ec + Vector((sx * 0.014, 0.005, 0.004)), (0.004, 0.006, 0.006), 8, 5), lambda p, n: (0.006, 0.006, 0.008), lambda p: 0.08)
        # Pelvic claspers / rear lobes
        r_pts = [Vector((sx * 0.026, -0.205 - 0.008 * i, 0.004)) for i in range(8)]
        sheet(bm, L, r_pts, [p + Vector((sx * (0.082 - 0.006 * abs(i - 3)), -0.042, -0.002)) for i, p in enumerate(r_pts)],
              rays(back, (0.14, 0.18, 0.26)), 3, lambda p: 0.14)
    # Small dorsal fin at tail root + extra-long graceful whip tail!
    add(bm, L, lambda: aerofoil_fin(bm, (0.0, -0.205, 0.016), (0.0, -0.260, 0.062), 0.052, 0.012, 0.006, (1, 0, 0)), lambda p, n: back, lambda p: 0.12)
    add(bm, L, lambda: pipe(bm, curve([(0, -0.22, 0.010), (0, -0.38, 0.014), (0, -0.56, 0.006), (0, -0.76, -0.004)], 18),
                            lambda t: 0.012 * (1.0 - t) ** 1.3 + 0.0014, 8), lambda p, n: (0.04, 0.06, 0.10), lambda p: 0.12 + 0.45 * clamp((-0.22 - p.y) / 0.55, 0.0, 1.0))


# =============================================================================
# 8. GREAT HAMMERHEAD SHARK (Çekiç Başlı Köpekbalığı) — Iconic Deep Giant (3.2 - 4.2 m)
# =============================================================================
def build_hammerhead(bm, L):
    B = Body([
        (0.48, 0.010, 0.008, 0.018),
        (0.44, 0.024, 0.022, 0.042),
        (0.36, 0.048, 0.044, 0.056),
        (0.24, 0.072, 0.066, 0.068),
        (0.10, 0.084, 0.076, 0.072),
        (-0.06, 0.076, 0.068, 0.060),
        (-0.22, 0.052, 0.046, 0.040),
        (-0.34, 0.030, 0.026, 0.022),
        (-0.42, 0.018, 0.015, 0.014),
    ], rings=66, sides=28, e=0.90)
    slate, flank, white = (0.14, 0.17, 0.18), (0.28, 0.31, 0.33), (0.86, 0.87, 0.85)

    def tone(p, u, h):
        line = -0.14 + 0.08 * sin(u * 15.0) + nz(p, 10.0) * 0.08
        c = mix(white, mix(flank, slate, smooth(0.12, 0.58, h)), smooth(line - 0.08, line + 0.08, h))
        return grain(c, p, u, 0.06)

    B.paint(bm, L, tone)
    # SIGNATURE SCULPTED T-SHAPED CEPHALOFOIL ("HAMMER" HEAD)!
    def build_hammer():
        h_rings = []
        n_x = 24
        for i in range(n_x + 1):
            s = -1.0 + 2.0 * i / n_x  # -1 left wingtip .. +1 right wingtip
            ax = abs(s)
            x = s * 0.168
            # Swept back toward wingtips with subtle medial notch (classic Great Hammerhead profile!)
            y_center = 0.455 - 0.042 * (ax ** 1.45) - 0.010 * math.exp(-(ax * 6.0) ** 2)
            chord = 0.054 * (1.0 - 0.36 * (ax ** 1.6)) + 0.010 * math.exp(-(ax * 4.0) ** 2)
            thick = 0.021 * (1.0 - 0.52 * (ax ** 1.3))
            ring = []
            for j in range(16):
                a = tau * j / 16
                ring.append((x, y_center + cos(a) * chord, 0.004 + sin(a) * thick * (1.0 if sin(a) > 0 else 0.72)))
            h_rings.append(ring)
        loft(bm, h_rings)

    add(bm, L, build_hammer, lambda p, n: white if n.z < -0.18 else mix(flank, slate, smooth(-0.1, 0.6, n.z)))
    # Eyes placed RIGHT on the outer hammer wingtips!
    for sx in (-1, 1):
        ec = Vector((sx * 0.167, 0.415, 0.005))
        add(bm, L, lambda ec=ec: ell(bm, ec, (0.009, 0.012, 0.011), 12, 7), lambda p, n: (0.76, 0.70, 0.42))
        add(bm, L, lambda ec=ec, sx=sx: ell(bm, ec + Vector((sx * 0.005, 0.002, 0.0)), (0.005, 0.007, 0.007), 10, 6), lambda p, n: (0.006, 0.006, 0.008))
        add(bm, L, lambda ec=ec, sx=sx: ell(bm, ec + Vector((sx * 0.009, 0.004, 0.003)), (0.002, 0.0025, 0.0025), 6, 4), lambda p, n: (0.90, 0.90, 0.92))

    # Towering Great Hammerhead sickle 1st dorsal fin + 2nd dorsal + anal + sweeping pectorals + heterocercal tail!
    fin_col = lambda p, n: mix(slate, white, 0.5 * smooth(0.15, 0.55, -n.z)) if abs(p.x) > 0.04 else slate
    add(bm, L, lambda: aerofoil_fin(bm, (0, 0.17, 0.072), (0, -0.025, 0.258), 0.128, 0.022, 0.010, (1, 0, 0), 0.032), fin_col)
    add(bm, L, lambda: aerofoil_fin(bm, (0, -0.24, 0.036), (0, -0.315, 0.095), 0.056, 0.015, 0.006, (1, 0, 0), 0.010), fin_col)
    add(bm, L, lambda: aerofoil_fin(bm, (0, -0.25, -0.032), (0, -0.320, -0.088), 0.052, 0.014, 0.006, (1, 0, 0), 0.010), fin_col)
    # Long upper shark tail lobe + shorter lower lobe
    add(bm, L, lambda: aerofoil_fin(bm, (0, -0.385, 0.005), (0, -0.525, 0.195), 0.078, 0.024, 0.010, (1, 0, 0), -0.010), fin_col)
    add(bm, L, lambda: aerofoil_fin(bm, (0, -0.385, -0.005), (0, -0.455, -0.118), 0.064, 0.018, 0.009, (1, 0, 0), -0.005), fin_col)
    for sx in (-1, 1):
        add(bm, L, lambda sx=sx: aerofoil_fin(bm, (sx * 0.046, 0.22, -0.046), (sx * 0.225, 0.055, -0.098), 0.105, 0.026, 0.010, (sx * 0.28, 0, 1), 0.020), fin_col)
        add(bm, L, lambda sx=sx: aerofoil_fin(bm, (sx * 0.024, -0.08, -0.052), (sx * 0.082, -0.155, -0.082), 0.056, 0.018, 0.006, (sx * 0.30, 0, 1)), fin_col)
    # 5 shark gill slits on each flank
    for g in range(5):
        gy = 0.295 - g * 0.018
        skin_line(bm, L, B, [(gy + 0.004 * sin(pi * t), 0.24 - 0.68 * t) for t in [i / 6.0 for i in range(7)]], 0.0018, (0.04, 0.045, 0.05))
    # Crescent ventral mouth underneath
    skin_line(bm, L, B, [(0.390 - 0.032 * t, -0.92 + 0.36 * (t ** 1.4)) for t in [i / 6.0 for i in range(7)]], 0.0028, (0.04, 0.035, 0.04))


# =============================================================================
# 9. SPECIAL 1-HOUR PRO SCUBA TANK (Wearable Twin Titanium-Gold Cylinders + Manifold + Gauge)
# Positioned directly in Unity Spine bone local space (in Blender: +Y forward, +Z up -> Unity +Z forward, +Y up):
# So tank sits on diver's back at Blender y = -0.225 (Unity z = -0.225), z in [0.00 .. 0.56] (Unity y in [0.00 .. 0.56]).
# uv.x = 0 everywhere so DiveCreature swim wave never deforms the rigid scuba cylinders!
# =============================================================================
def build_special_scuba_tank(bm, L):
    zero = lambda p: 0.0
    gold_ti = (0.78, 0.56, 0.09)
    gold_hi = (0.94, 0.76, 0.24)
    rubber = (0.045, 0.050, 0.062)
    steel = (0.68, 0.73, 0.78)
    brass = (0.74, 0.54, 0.14)
    cyan_led = (0.08, 0.86, 0.98)
    slate_bcd = (0.07, 0.10, 0.15)

    def add_lathe(cx, cy, cz, prof, segs, col_fn):
        rings = []
        for r, h in prof:
            r = max(0.0008, r)
            rings.append([(cx + r * cos(tau * j / segs), cy + r * sin(tau * j / segs), cz + h) for j in range(segs)])
        add(bm, L, lambda: loft(bm, rings), col_fn, zero)

    def add_bevel_box(center, size, col, bev=0.006):
        def _mk():
            ret = bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation(center) @ Matrix.Diagonal((*size, 1.0)))
            edges = list({e for v in ret["verts"] for e in v.link_edges})
            bmesh.ops.bevel(bm, geom=edges, offset=bev, segments=2, affect='EDGES', clamp_overlap=True)
        add(bm, L, _mk, lambda p, n: col, zero)

    # 1. Twin side-by-side high-pressure titanium-gold cylinders (1-hour pro capacity!)
    # Extra z-rings around z=0.33..0.40 give razor-sharp black + glowing cyan technical band stripes!
    cyl_prof = [
        (0.002, 0.000), (0.066, 0.004), (0.074, 0.025), (0.074, 0.072),  # protective rubber boot
        (0.070, 0.076), (0.070, 0.200), (0.070, 0.326),
        (0.071, 0.330), (0.071, 0.348), (0.0715, 0.352), (0.0715, 0.372), (0.071, 0.376), (0.071, 0.394),  # black + cyan pro dive band
        (0.070, 0.398), (0.070, 0.415), (0.065, 0.440), (0.051, 0.470),  # brushed gold titanium dome shoulder
        (0.026, 0.488), (0.020, 0.494), (0.020, 0.525), (0.002, 0.528),  # chrome tank neck
    ]
    for sx in (-0.082, 0.082):
        def cyl_col(p, n, sx=sx):
            if p.z < 0.089:
                return rubber
            if p.z > 0.500:
                return steel
            # Black & cyan technical dive band stripe around upper barrel (p.z = cz(0.015) + h)
            if 0.343 < p.z < 0.411:
                return cyan_led if 0.365 < p.z < 0.389 else rubber
            # Subtle brushed metallic shading on deep titanium-gold cylinder
            sh = 0.85 + 0.18 * clamp(n.z * 0.4 + abs(n.x) * 0.5, 0.0, 1.0)
            return tuple(clamp(v * sh, 0.02, 0.99) for v in mix(gold_ti, gold_hi, smooth(0.38, 0.48, p.z)))
        add_lathe(sx, -0.228, 0.015, cyl_prof, 24, cyl_col)

        # Dual DIN brass valve heads + ridged black handwheel knobs on top
        add_bevel_box((sx, -0.228, 0.552), (0.044, 0.044, 0.044), brass, 0.005)
        add_lathe(sx + (0.040 if sx > 0 else -0.040), -0.228, 0.552,
                  [(0.002, -0.018), (0.022, -0.016), (0.024, 0.0), (0.022, 0.016), (0.002, 0.018)],
                  14, lambda p, n: rubber)

    # 2. Heavy stainless H-manifold isolation bridge & center isolator knob linking both cylinders
    add(bm, L, lambda: pipe(bm, [(-0.082, -0.228, 0.552), (0.0, -0.228, 0.552), (0.082, -0.228, 0.552)], 0.014, 12), lambda p, n: steel, zero)
    add_lathe(0.0, -0.228, 0.552, [(0.002, 0.010), (0.016, 0.014), (0.020, 0.032), (0.018, 0.050), (0.002, 0.054)], 14, lambda p, n: cyan_led if p.z > 0.592 else rubber)

    # 3. Stainless twin-tank clamp bands + ergonomic BCD backplate
    for bz in (0.165, 0.345):
        add_bevel_box((0.0, -0.228, bz), (0.318, 0.036, 0.030), steel, 0.004)
    add_bevel_box((0.0, -0.148, 0.255), (0.275, 0.030, 0.380), slate_bcd, 0.008)
    # Recessed glowing cyan dive-computer strip on backplate top
    add_bevel_box((0.0, -0.165, 0.405), (0.110, 0.014, 0.038), cyan_led, 0.003)

    # 4. Padded shoulder harness straps wrapping naturally over Deniz's shoulders + waist cinch belt
    for sx in (-1.0, 1.0):
        strap = curve([
            (sx * 0.108, -0.145, 0.435),
            (sx * 0.124, -0.075, 0.495),
            (sx * 0.126,  0.045, 0.482),
            (sx * 0.128,  0.132, 0.355),
            (sx * 0.132,  0.122, 0.125),
            (sx * 0.125, -0.025, 0.095),
            (sx * 0.112, -0.142, 0.105),
        ], 18)
        add(bm, L, lambda strap=strap: pipe(bm, strap, 0.019, 8, 0.52, ref=(1, 0, 0)), lambda p, n: rubber, zero)
        # Anodized gold chest D-ring clips
        add_bevel_box((sx * 0.128, 0.140, 0.320), (0.028, 0.016, 0.024), gold_ti, 0.003)

    # 5. Curved braided regulator & pressure-gauge hoses sweeping forward from manifold
    hose_r = curve([(0.082, -0.215, 0.555), (0.145, -0.160, 0.565), (0.162, -0.020, 0.525), (0.145, 0.090, 0.440)], 14)
    add(bm, L, lambda: pipe(bm, hose_r, 0.010, 8), lambda p, n: (0.08, 0.09, 0.11), zero)
    hose_l = curve([(-0.082, -0.215, 0.555), (-0.155, -0.165, 0.520), (-0.168, -0.100, 0.340), (-0.155, -0.020, 0.215)], 14)
    add(bm, L, lambda: pipe(bm, hose_l, 0.009, 8), lambda p, n: (0.08, 0.09, 0.11), zero)
    # Submersible Pressure Gauge (SPG) console dangling cleanly on left hip hose with glowing cyan dial
    add_bevel_box((-0.155, -0.015, 0.185), (0.034, 0.044, 0.068), rubber, 0.005)
    add_bevel_box((-0.155,  0.008, 0.188), (0.024, 0.006, 0.042), cyan_led, 0.002)


# =============================================================================
# EXPORT, QA VALIDATION & STUDIO PREVIEW / UI ICON RENDERER
# =============================================================================
def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m, do_unlink=True)
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat, do_unlink=True)


def build_creature_obj(name, fn):
    clear_scene()
    bm = bmesh.new()
    L = (bm.verts.layers.float_color.new('Col'), bm.verts.layers.float.new('sway'))
    fn(bm, L)
    # Clean QA: remove loose verts/edges and ensure valid UVs & smooth normals
    loose_v = [v for v in bm.verts if not v.link_faces]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context='VERTS')
    uv = bm.loops.layers.uv.new('UVMap')
    for f in bm.faces:
        f.smooth = True
        for lp in f.loops:
            lp[uv].uv = (lp.vert[L[1]], 0.5)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.calc_loop_triangles()
    tris = len(me.loop_triangles)
    obj = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(obj)
    dims = obj.dimensions
    print(f"QA_BUILD {name}: tris={tris} dims=({dims.x:.3f},{dims.y:.3f},{dims.z:.3f}) verts={len(me.vertices)}")
    return obj, tris


def export_fbx_and_blend(obj, name, out_dir, blend_prefix):
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLEND_DIR, f"{blend_prefix}_{name.lower()}.blend"), compress=True)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    fbx_path = os.path.join(out_dir, f"{name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='Z',
        axis_up='Y',
        bake_space_transform=True,
        mesh_smooth_type='OFF',
        colors_type='LINEAR',
        add_leaf_bones=False,
        bake_anim=False,
    )
    print(f"EXP_OK {name} -> {fbx_path} ({os.path.getsize(fbx_path)} bytes)")
    return fbx_path


def render_preview(obj, name, out_png, res=(720, 400), transparent=False, cam_dir=(1.0, 0.34, 0.20), dist=1.85, bg_col=(0.14, 0.36, 0.48, 1.0)):
    s = bpy.context.scene
    s.render.engine = 'BLENDER_EEVEE'
    s.render.film_transparent = transparent
    s.render.image_settings.file_format = 'PNG'
    s.render.image_settings.color_mode = 'RGBA' if transparent else 'RGB'
    s.render.resolution_x, s.render.resolution_y = res
    s.view_settings.view_transform = 'Standard'

    m = bpy.data.materials.new(f"Mat_{name}")
    m.use_nodes = True
    nt = m.node_tree
    vc = nt.nodes.new('ShaderNodeVertexColor')
    vc.layer_name = 'Col'
    bs = next(q for q in nt.nodes if q.type == 'BSDF_PRINCIPLED')
    bs.inputs['Roughness'].default_value = 0.34 if name == 'SpecialScubaTank' else 0.40
    bs.inputs['Metallic'].default_value = 0.35 if name == 'SpecialScubaTank' else 0.05
    nt.links.new(vc.outputs['Color'], bs.inputs['Base Color'])
    obj.data.materials.clear()
    obj.data.materials.append(m)

    w = s.world or bpy.data.worlds.new('World')
    s.world = w
    w.use_nodes = True
    bg = next(q for q in w.node_tree.nodes if q.type == 'BACKGROUND')
    bg.inputs[0].default_value = bg_col
    bg.inputs[1].default_value = 1.1

    # Key + rim studio lights
    l1 = bpy.data.objects.new('KeySun', bpy.data.lights.new('KeySun', 'SUN'))
    l1.data.energy = 3.2
    l1.rotation_euler = (0.55, 0.38, 0.42)
    s.collection.objects.link(l1)

    l2 = bpy.data.objects.new('RimSun', bpy.data.lights.new('RimSun', 'SUN'))
    l2.data.energy = 1.5
    l2.data.color = (0.75, 0.92, 1.0)
    l2.rotation_euler = (-0.5, -0.6, 2.5)
    s.collection.objects.link(l2)

    # Frame object center accurately
    bb = [obj.matrix_world @ Vector(b) for b in obj.bound_box]
    center = sum(bb, Vector()) / 8.0
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam'))
    s.collection.objects.link(cam)
    s.camera = cam
    cam.data.lens = 58
    d = Vector(cam_dir).normalized()
    cam.location = center + d * dist
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()

    s.render.filepath = out_png
    bpy.ops.render.render(write_still=True)


def main():
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    prev_dir = args[0] if args else None
    if prev_dir:
        os.makedirs(prev_dir, exist_ok=True)

    species_specs = [
        ("GiantTuna",    build_giant_tuna,    (1.0, 0.34, 0.18), 1.85, None),
        ("GiantGrouper", build_giant_grouper, (1.0, 0.36, 0.20), 1.75, None),
        ("Amberjack",    build_amberjack,     (1.0, 0.34, 0.18), 1.85, "FishAmberjack"),
        ("Dentex",       build_dentex,        (1.0, 0.34, 0.18), 1.78, "FishDentex"),
        ("Sailfish",     build_sailfish,      (1.0, 0.32, 0.16), 2.15, "FishSailfish"),
        ("SeaBream",     build_sea_bream,     (1.0, 0.34, 0.18), 1.75, None),
        ("EagleRay",     build_eagle_ray,     (0.55, 0.65, 0.85), 2.55, None),
        ("Hammerhead",   build_hammerhead,    (0.85, 0.50, 0.45), 2.05, None),
    ]

    for name, fn, cdir, cdist, icon_name in species_specs:
        obj, _ = build_creature_obj(name, fn)
        export_fbx_and_blend(obj, name, MARINE_OUT, "marine")
        if prev_dir:
            render_preview(obj, name, os.path.join(prev_dir, f"{name}.png"), res=(720, 400), transparent=False, cam_dir=cdir, dist=cdist)
        if icon_name:
            # Crisp 256x256 transparent RGBA UI sprite matching existing Fish*.png icons with clean padding!
            render_preview(obj, name, os.path.join(ICON_OUT, f"{icon_name}.png"), res=(256, 256), transparent=True, cam_dir=(1.0, 0.22, 0.14), dist=cdist * 1.08)

    # 9. Special Twin-Cylinder 1-Hour Pro Scuba Tank (wearable back rig + UI icon!)
    tank_obj, _ = build_creature_obj("SpecialScubaTank", build_special_scuba_tank)
    export_fbx_and_blend(tank_obj, "SpecialScubaTank", DIVE_OUT, "diving")
    if prev_dir:
        render_preview(tank_obj, "SpecialScubaTank", os.path.join(prev_dir, "SpecialScubaTank.png"),
                       res=(720, 400), transparent=False, cam_dir=(0.68, -0.95, 0.30), dist=1.72, bg_col=(0.12, 0.22, 0.30, 1.0))
    render_preview(tank_obj, "SpecialScubaTank", os.path.join(ICON_OUT, "DiveSpecialTank.png"),
                   res=(256, 256), transparent=True, cam_dir=(0.62, -0.95, 0.25), dist=1.34)


if __name__ == "__main__":
    main()
