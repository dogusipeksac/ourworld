"""Ships, wrecks, sunken finds and beach furniture.

Ships: bow at +y, waterline at z 0. Models with cat='wreck' lie on the sea bed under the dive shader (DiveScenery): they are exported by
sea_wrecks.py into Resources/Diving/Wrecks with growth on them, not into the shared kit."""
import math
from mathutils import Vector
from wk import *

TAU = math.tau
white = Mat(PMETAL, '#E9E6DC'); navy = Mat(PMETAL, '#1F3247'); boot = Mat(PMETAL, '#8A3327'); deck = Mat(WOOD, '#A9845A'); teak = Mat(WOOD, '#8C5B33'); steel = Mat(PMETAL, '#6E767B'); glass = Mat(WINDOW, '#26394A'); orange = Mat(PMETAL, '#D9672B')
rust = Mat(METAL, '#7C4A2E'); rust_d = Mat(METAL, '#54331F'); rust_l = Mat(METAL, '#9A6540'); sail = Mat(FABRIC, '#EFE9DA'); rope = Mat(FABRIC, '#C9B78F'); brass = Mat(METAL, '#B98A3A'); bronze = Mat(METAL, '#7F6B3C')


def out(k, pts, mat, away, sm=None):
    """Face that always looks away from a point, whatever order the corners come in."""
    p = [Vector(q) for q in pts]; q = []; s = []
    for i, a in enumerate(p):
        if not q or (a - q[-1]).length > 1e-4: q.append(a); s.append(sm[i] if sm else None)
    if len(q) > 2 and (q[0] - q[-1]).length < 1e-4: q.pop(); s.pop()
    if len(q) < 3: return
    n = (q[1] - q[0]).cross(q[2] - q[0]); c = sum(q, Vector()) / len(q)
    if n.length < 1e-9 and len(q) > 3: n = (q[2] - q[0]).cross(q[3] - q[0])
    if n.dot(c - Vector(away)) < 0: q.reverse(); s.reverse()
    k.face(q, mat, smooth=s if sm else None)


def hull(k, st, bands, dk, full=.5, wale=None, holes=None, inner=None, ends=True):
    """Lofted hull. st: (y, half beam, deck z, keel z) from stern to bow; bands: (z from, material) upwards. full: belly shape, smaller = boxier."""
    def at(u, t):   # u station (float), t 0 keel .. 1 gunwale
        i = min(len(st) - 2, max(0, int(u))); f = u - i; a, b = st[i], st[i + 1]; pp = st[max(0, i - 1)]; nn = st[min(len(st) - 1, i + 2)]
        h = lambda j: .5 * (2 * a[j] + (b[j] - pp[j]) * f + (2 * pp[j] - 5 * a[j] + 4 * b[j] - nn[j]) * f * f + (3 * a[j] - pp[j] - 3 * b[j] + nn[j]) * f ** 3)
        w = max(.02, h(1)); dz = h(2); kz = h(3); e = full + .5 * max(0, u / (len(st) - 1) - .6)
        return Vector((w * math.sin(min(1, t * 1.02) * math.pi / 2) ** e, h(0), kz + (dz - kz) * t))
    per = 3 if k.hi else 1; nu = (len(st) - 1) * per; edge = [z for z, _ in bands[1:]]; cut = 3 if k.hi else 1; dzk = [(at(i / per, 0).z, at(i / per, 1).z) for i in range(nu + 1)]
    def rows(i):    # the colour bands follow the grid: a number is a height, a text is metres below the gunwale
        kz, dz = dzk[i]; e = [0]
        for z in edge: e.append(min(.985, max(e[-1] + .01, ((dz - float(z) if isinstance(z, str) else z) - kz) / (dz - kz))))
        e.append(1); return [a + (b - a) * j / c for (a, b), c in zip(zip(e, e[1:]), [cut] + [cut] * (len(e) - 3) + [cut if len(edge) < 2 else 1]) for j in range(c)] + [1]
    R = [rows(i) for i in range(nu + 1)]; ms = [m for (_, m), c in zip(bands, [cut] * (len(bands) - 1) + [cut if len(edge) < 2 else 1]) for _ in range(c)]
    for s in (1, -1):
        P_ = lambda i, t: (lambda v: Vector((v.x * s, v.y, v.z)))(at(i / per, t))
        def nrm(i, t):
            i0, i1, t0, t1 = max(0, i - 1), min(nu, i + 1), max(0, t - .06), min(1, t + .06); n = (P_(i1, t) - P_(i0, t)).cross(P_(i, t1) - P_(i, t0))
            if n.length < 1e-6: n = Vector((s, 0, 0))
            n.normalize(); return n if n.x * s >= -.2 and n.dot(Vector((s, 0, -.3))) > 0 or n.x * s > 0 else -n
        for i in range(nu):
            for j, m in enumerate(ms):
                a0, a1, b0, b1 = R[i][j], R[i][j + 1], R[i + 1][j], R[i + 1][j + 1]; q = [P_(i, a0), P_(i + 1, b0), P_(i + 1, b1), P_(i, a1)]; z = sum(p.z for p in q) / 4; y = sum(p.y for p in q) / 4
                if holes and holes(s, y, z): continue
                out(k, q, m, (0, y, z + .4), [nrm(i, a0), nrm(i + 1, b0), nrm(i + 1, b1), nrm(i, a1)])
                if inner: out(k, [p - Vector((s * .06, 0, 0)) for p in q], inner, (s * 99, y, z))
        if wale:
            [k.beam(P_(i, 1), P_(i + 1, 1), wale[1], wale[2], wale[0], caps=False) for i in range(nu)]
    for i in range(nu):
        a, b = at(i / per, 1), at((i + 1) / per, 1)
        if dk: out(k, [(-a.x, a.y, a.z - .08), (a.x, a.y, a.z - .08), (b.x, b.y, b.z - .08), (-b.x, b.y, b.z - .08)], dk, (0, a.y, a.z - 9))
    if ends:        # transom
        for j, m in enumerate(ms):
            a, b = at(0, R[0][j]), at(0, R[0][j + 1]); z = (a.z + b.z) / 2; out(k, [(-a.x, a.y, a.z), (a.x, a.y, a.z), (b.x, b.y, b.z), (-b.x, b.y, b.z)], m, (0, a.y + 9, z))
    return lambda y, t=1: min((at(u / 20, t) for u in range((len(st) - 1) * 20 + 1)), key=lambda p: abs(p.y - y))


def house(k, w, y0, y1, z0, z1, mat, win=None, roof=None, rake=0, step=1.5, over=.12, back=True):
    """Deckhouse w wide (half), windows all round between win=(z0, z1); rake leans the front window wall back."""
    p = [(-w, y0), (w, y0), (w, y1), (-w, y1)]; T = lambda q, f=1: (q[0], q[1] - (rake * f if q[1] == y1 else 0))
    for i in range(4):
        a, b = p[i], p[(i + 1) % 4]; A, B = T(a), T(b); out(k, [(*a, z0), (*b, z0), (*B, z1), (*A, z1)], mat, (0, (y0 + y1) / 2, z0))
        if not win or (i == 0 and not back): continue
        L = math.dist(a, b); n = max(1, round(L / step)) if k.hi else 1; o = Vector((b[1] - a[1], a[0] - b[0], 0)).normalized() * .025
        for j in range(n):
            f0, f1 = (j + .1) / n, (j + .9) / n; q = []
            for f, z in ((f0, win[0]), (f1, win[0]), (f1, win[1]), (f0, win[1])):
                g = (z - z0) / (z1 - z0); a2, b2 = T(a, g), T(b, g); q.append(Vector((a2[0] + (b2[0] - a2[0]) * f, a2[1] + (b2[1] - a2[1]) * f, z)) + o)
            out(k, q, glass, (0, (y0 + y1) / 2, win[0]))
    k.span(-w - over, w + over, y0 - over, y1 - rake + over * 2, z1, z1 + .1, roof or mat, bevel=.03)


def ring(k, x, y, z, r, mat, rx=0, ry=0, t=.07):
    with k.at(x, y, z, rx=rx, ry=ry): k.lathe([(r - t, -t * .6), (r, -t), (r + t, 0), (r, t), (r - t, t * .6), (r - t, -t * .6)], 14, mat)


# ------------------------------------------------------------------------------------------------ ships
@model('Ship_Cargo', cat='vehicle', ao=3, lods=3)
def cargo(k):
    """Coaster of 52 m with containers, two deck cranes and the bridge aft."""
    H = hull(k, [(-25, 3.2, 3.6, -1.2), (-22, 4.5, 3.4, -2), (-12, 4.9, 3.1, -2.2), (4, 4.9, 3.1, -2.2), (15, 4.5, 3.3, -2.2), (21, 2.9, 4.1, -2.1), (26, .15, 5.2, -.6)], [(-3, boot), (.35, navy)], Mat(PMETAL, '#7A3B2E'), .28, (white, .16, .3))
    k.span(-3.6, 3.6, -9.5, 16, 3.0, 4.0, steel, bevel=.05)
    cols = ['#B2442F', '#2E6C8E', '#D19A34', '#4A7A54', '#8A8F92', '#A35A2A', '#27506B', '#C9C4B6']
    for r, y in enumerate((-8.2, -1.9, 4.4, 10.7)):
        for c in range(3):
            for h in range([3, 2, 3, 1][r] - (c == 1 and r == 2)):
                m = Mat(PMETAL, cols[(r * 5 + c * 3 + h * 2) % 8]); x = (c - 1) * 2.42; z = 4.02 + h * 2.45; k.span(x - 1.17, x + 1.17, y - .3, y + 5.8, z, z + 2.4, m, bevel=.04)
                if k.hi: [k.span(x + s * 1.17 - .03, x + s * 1.17 + .03, y + j * .56, y + j * .56 + .22, z + .2, z + 2.2, m.dark(.82), skip='d') for s in (-1, 1) if (c - 1) * s >= 0 for j in range(10)]
    house(k, 4.1, -22, -11.2, 3.3, 5.9, white, (4.3, 5.1), step=1.8); house(k, 3.7, -21, -11.8, 6.0, 8.5, white, (6.9, 7.7), step=1.8); house(k, 3.4, -19.5, -12.2, 8.6, 11.0, white, (9.4, 10.4), rake=.3, step=1.1)
    k.span(-4.7, 4.7, -14.8, -12.4, 8.5, 8.65, white)
    with k.at(0, -20.2, 8.5): k.lathe([(1.15, 0), (1.05, 1.9)], 14, navy); k.lathe([(1.07, 1.9), (1.03, 2.7)], 14, orange); k.lathe([(1.02, 2.7), (.98, 3.3), (.8, 3.3), (.8, 2.9), (0, 2.9)], 14, P.dark, crease=30)
    k.beam((0, -15, 11), (0, -15.3, 15.2), .2, .2, white); k.beam((-1.5, -15.1, 13.4), (1.5, -15.1, 13.4), .1, .1, white); k.box((0, -15.2, 14.2), (1.7, .16, .16), white); k.box((0, -15.3, 15.3), (.24, .24, .24), P.lamp)
    for y in (-2.4, 10.2):
        k.cyl((-3.95, y, 3), (-3.95, y, 11.4), .38, .3, 10, orange); k.beam((-3.95, y, 10.6), (2.4, y + .1, 13.8), .34, .4, orange); k.beam((-3.95, y, 11.4), (2.2, y, 13.9), .06, .06, P.dark, caps=False); k.box((-3.95, y - .5, 9.4), (.9, .9, 1.2), white)
    k.beam((0, 21.5, 4), (0, 21.3, 9), .2, .2, white)
    if k.hi:
        k.rail_run([(-4.6, -22), (-4.8, -10), (-4.8, 13)], 3.15, .95, white, gap=1.4); k.rail_run([(4.8, 13), (4.8, -10), (4.6, -22)], 3.15, .95, white, gap=1.4); [k.rail_run([(-4.6, y, ), (4.6, y)], 8.65, .9, white, gap=1.1) for y in (-12.45,)]
        for s in (-1, 1):
            k.blob((s * 4.3, -17, 7.4), (.62, 1.9, .55), orange, 1, 0); [k.beam((s * 3.7, -17 + e, 8.4), (s * 4.5, -17 + e, 8.5), .1, .1, white) for e in (-1.3, 1.3)]
            q = H(21.5, .62); k.beam((s * (q.x + .1), q.y, q.z + .5), (s * (q.x + .12), q.y, q.z - .8), .16, .16, P.dark); k.beam((s * (q.x + .1), q.y - .5, q.z - .6), (s * (q.x + .1), q.y + .5, q.z - .6), .16, .16, P.dark)
        [k.cyl((x, 17.8, 3.6), (x, 17.8, 4.5), .3, .34, 8, P.dark) for x in (-1, 1)]


@model('Ship_Gulet', cat='vehicle', ao=2.4)
def gulet(k):
    """Wooden Bodrum gulet, 23 m, two masts with furled sails and a sun roof."""
    H = hull(k, [(-10, 1.7, 1.9, -.2), (-8, 2.5, 1.7, -.9), (-3, 2.95, 1.45, -1.2), (3, 2.8, 1.5, -1.2), (7, 1.9, 1.85, -1), (10.6, .1, 2.6, .2)], [(-2, boot), (.12, white), (.3, teak), ('.3', Mat(WOOD, '#6E4426'))], deck, .55, (white, .12, .14))
    house(k, 1.75, -3.6, 3.6, 1.4, 2.55, teak, (1.75, 2.25), deck, step=1.1); house(k, 1.35, -6.6, -4, 1.4, 3.3, teak, (2.2, 2.95), white, rake=.2, step=.9)
    for y, h in ((4.3, 14), (-3.7, 11.5)):
        k.cyl((0, y, 1.4), (0, y - .15, h), .15, .08, 8, teak); k.beam((0, y - .1, 3.6), (0, y - 4.6, 3.7), .14, .14, teak); k.cyl((0, y - .3, 3.86), (0, y - 4.5, 3.95), .2, .15, 7, sail)
        [k.beam((0, y - .13, h - .4), (s * 2.7, y - .6, 1.6), .025, .025, P.dark, caps=False) for s in (-1, 1)]; k.beam((-.9, y - .1, h * .68), (.9, y - .1, h * .68), .07, .07, teak)
    k.beam((0, 9.6, 2.35), (0, 13.4, 3.4), .2, .16, teak); k.beam((0, 13.2, 3.4), (0, 4.2, 13.6), .025, .025, P.dark, caps=False); k.cyl((0, 12.4, 3.6), (0, 6.2, 11), .14, .05, 6, sail); k.beam((0, -3.85, 11.3), (0, -9.8, 2.1), .025, .025, P.dark, caps=False)
    k.span(-1.9, 1.9, -9.4, -6.2, 3.7, 3.76, sail); [k.beam((x, y, 1.6), (x, y, 3.7), .06, .06, P.chrome) for x in (-1.8, 1.8) for y in (-9.3, -6.3)]
    k.beam((0, -9.9, 2), (0, -10.9, 4.2), .05, .05, white); k.face([(0, -10.1, 3.1), (0, -11.5, 2.9), (0, -11.8, 3.8), (0, -10.65, 4.0)], P.red); k.face([(0, -10.65, 4.0), (0, -11.8, 3.8), (0, -11.5, 2.9), (0, -10.1, 3.1)], P.red)
    k.span(-1.2, 1.2, -9.2, -8.5, 1.8, 2.15, Mat(FABRIC, '#2F6F8C')); k.span(-1.2, -.7, -9.2, -7, 1.8, 2.15, Mat(FABRIC, '#2F6F8C')); k.box((.2, -7.7, 2.3), (.9, 1.1, .08), teak)
    if k.hi:
        P1 = [H(y) for y in (-8, -4, 0, 4, 7.6)]; [k.rail_run([(s * (p.x - .06), p.y) for p in P1], 1.75, .7, P.chrome, gap=1.1) for s in (-1, 1)]
        [k.box((x, y, 2.72), (.62, 1.8, .14), Mat(FABRIC, '#D8E4E6'), bevel=.05) for x in (-1.1, 0, 1.1) for y in (.2, 2.4)]; [ring(k, s * 1.82, -2.6, 2.05, .3, orange, ry=90) for s in (-1, 1)]
        with k.at(0, -7.1, 1.6): ring(k, 0, .35, .85, .33, teak, rx=80, t=.03); k.cyl((0, .3, 0), (0, .3, .85), .07, .07, 6, teak)


@model('Ship_Yacht', cat='vehicle', ao=2.2)
def yacht(k):
    """Motor yacht, 17 m."""
    gel = Mat(PMETAL, '#F2F1EC')
    H = hull(k, [(-8, 2.0, 1.25, -.5), (-5, 2.3, 1.35, -.8), (0, 2.35, 1.6, -.9), (4.5, 1.8, 1.95, -.7), (8.6, .08, 2.35, .5)], [(-2, navy), (.18, gel), ('.42', Mat(PMETAL, '#2B3E50')), ('.2', gel)], deck, .42, (P.chrome, .05, .05))
    house(k, 1.75, -4, 3.4, 1.35, 3.0, gel, (1.95, 2.75), rake=1.5, step=3.8, over=.16); house(k, 1.4, -2.9, 1.1, 3.1, 3.75, gel, (3.3, 3.68), rake=.7, step=3, over=.02)
    k.span(-1.5, 1.5, -3.2, -.6, 4.75, 4.85, gel, bevel=.03); [k.beam((s * 1.35, -3, 3.1), (s * 1.35, -2.6, 4.75), .12, .3, gel) for s in (-1, 1)]; k.lathe_at(0, -1.7, 4.85, [(.42, 0), (.42, .16), (.2, .3), (0, .32)], 12, white)
    k.span(-1.9, 1.9, -9.0, -7.8, .3, .42, teak); k.span(-1.5, 1.5, -7.3, -6.6, 1.3, 1.75, Mat(FABRIC, '#D9D3C4'), bevel=.05); k.span(-1.1, 1.1, 3.9, 5.7, 1.85, 2.05, Mat(FABRIC, '#D9D3C4'), bevel=.05)
    if k.hi:
        P1 = [H(y) for y in (.5, 3, 5.4, 7.6)]; [k.rail_run([(s * (p.x - .05), p.y) for p in P1], 1.85, .62, P.chrome, gap=1.2) for s in (-1, 1)]; k.beam((0, -7.9, 1.3), (0, -8.6, 2.6), .04, .04, white); [k.face(q, P.red) for q in ([(0, -8.1, 1.9), (0, -9.1, 1.8), (0, -9.3, 2.4), (0, -8.5, 2.5)], [(0, -8.5, 2.5), (0, -9.3, 2.4), (0, -9.1, 1.8), (0, -8.1, 1.9)])]
        [k.cyl((s * 2.45, y, .5), (s * 2.45, y, 1.15), .13, .13, 8, white) for s in (-1, 1) for y in (-4, -.5)]


def trawler_(k, old=False):
    a = (lambda new, o: o if old else new); hb = Mat(PMETAL, '#2A6A93'); hole = (lambda s, y, z: s > 0 and -3.4 < y < -.6 and z < .75 and not (y < -2.6 and z > .3) or s < 0 and 2.2 < y < 3.4 and .1 < z < .8) if old else None
    H = hull(k, [(-6.4, 1.6, 1.35, -.5), (-4.5, 2.05, 1.2, -.9), (0, 2.25, 1.2, -1.1), (3.6, 1.8, 1.6, -1), (6.8, .1, 2.5, .1)], [(-2, a(boot, rust_d)), (.1, a(white, rust)), (.3, a(hb, rust_l)), ('.18', a(white, rust))], a(deck, rust_d), .45, (a(white, rust_d), .1, .16), hole, rust_d if old else None)
    house(k, 1.2, -.6, 2.0, 1.2, 3.5, a(white, Mat(METAL, '#A39A86')), None if old else (2.35, 3.1), a(hb, rust), rake=.15, step=.8)
    if old: [out(k, [(x - .3, 2.02 - .1, 2.4), (x + .3, 2.02 - .1, 2.4), (x + .3, 1.96 - .08, 3.05), (x - .3, 1.96 - .08, 3.05)], P.dark, (0, 0, 2.5)) for x in (-.75, 0, .75)]; [out(k, [(s * 1.215, y - .3, 2.4), (s * 1.215, y + .3, 2.4), (s * 1.215, y + .3, 3.05), (s * 1.215, y - .3, 3.05)], P.dark, (0, y, 2.5)) for s in (-1, 1) for y in (0, 1)]
    m = a(orange, rust); k.beam((0, 1, 3.5), (.0 if not old else .5, .8, 6.2), .12, .12, a(white, rust_d))
    for s in (-1, 1): k.beam((s * 1.35, -5.1, 1.2), (s * 1.1, -5.3, 4.3), .16, .16, m)
    k.beam((-1.15, -5.3, 4.3), (1.15, -5.3, 4.3), .16, .16, m); k.beam((0, 1, 5.6), (0, -5.2, 4.3), .04, .04, P.dark, caps=False) if not old else None
    with k.at(0, -3.4, 1.75, ry=90): k.lathe([(0, -1.05), (.62, -1.05), (.62, -.97), (.36, -.97), (.4, 0), (.36, .97), (.62, .97), (.62, 1.05), (0, 1.05)], 12, a(steel, rust), crease=20)
    if not old: k.cyl((-.85, -3.4, 1.75), (.85, -3.4, 1.75), .52, .52, 10, Mat(FABRIC, '#2E7A5B'))
    if k.hi and not old:
        [k.box((x, y, 1.42), (.62, .42, .3), Mat(PAINT, c), bevel=.02) for x, y, c in ((-1.2, -1.6, '#3F78A8'), (-1.2, -1.6 - .5, '#C8553A'), (1.25, -1.5, '#3F78A8'), (1.2, 2.7, '#D9A53A'))]; [ring(k, s * 1.25, .4, 1.85, .28, orange, ry=90) for s in (-1, 1)]; [ring(k, s * 2.28, y, .75, .26, P.rubber, ry=90, t=.1) for s in (-1, 1) for y in (-3, 0)]
        P1 = [H(y) for y in (2.4, 4.4, 6)]; [k.rail_run([(s * (p.x - .05), p.y) for p in P1], 1.7, .65, white, gap=.8) for s in (-1, 1)]
    elif k.hi and old:
        # Weathered storm-wreck details: exposed hull ribs in breach, broken bulwark rails, rusted lifebuoy & spilled timber crates
        [k.beam((2.05, y, -.35), (2.18, y, .82), .08, .10, rust_d) for y in (-3.1, -2.3, -1.5, -.8)]
        ring(k, -1.24, .35, 1.82, .27, rust_l, ry=90)
        k.beam((.5, .8, 6.1), (-1.1, -5.25, 4.25), .03, .03, rust_d, caps=False)
        with k.at(-.95, -2.1, 1.34, 22): k.box((0, 0, 0), (.58, .40, .26), P.wood_d, bevel=.02)
        P1 = [H(y) for y in (2.4, 4.4)]; [k.rail_run([(s * (p.x - .05), p.y) for p in P1], 1.68, .58, rust_d, gap=.9) for s in (-1, 1)]


@model('Ship_Trawler', cat='vehicle')
def trawler(k): trawler_(k)


@model('Ship_Aground', cat='vehicle')
def aground(k):
    """The rusted trawler that a storm threw on the beach: stove in at the waterline, wheelhouse windows gone."""
    trawler_(k, True)


@model('Ship_Rowboat', cat='vehicle')
def rowboat(k):
    in_ = Mat(WOOD, '#A97B4B'); H = hull(k, [(-2.0, .55, .52, 0), (-1, .74, .46, -.16), (.4, .74, .48, -.18), (1.4, .48, .58, -.12), (2.2, .04, .76, .14)], [(-1, Mat(PMETAL, '#2C6E94', 2)), (.18, white), ('.13', Mat(PMETAL, '#C2452F', 2))], None, .6, (teak, .07, .06), None, in_)
    k.face([(-.27, -1.9, .1), (.27, -1.9, .1), (.34, -.6, .1), (.34, .5, .1), (.16, 1.3, .1), (-.16, 1.3, .1), (-.34, .5, .1), (-.34, -.6, .1)], in_); [k.span(-w, w, y - .13, y + .13, .3, .35, teak) for y, w in ((-1.45, .55), (-.2, .64), (1.0, .48))]
    for s in (-1, 1): k.beam((s * .42, -1.7, .42), (s * .2, .9, .47), .04, .04, P.wood_l); k.box((s * .19, 1.1, .48), (.14, .5, .03), P.wood_l)


# ------------------------------------------------------------------------------------------------ beach
@model('Beach_Lounger', cat='street', lods=3)
def lounger(k):
    f = Mat(WOOD, '#C49A66'); c = Mat(FABRIC, '#EDE7D8', 2); s_ = Mat(FABRIC, '#3E86A0', 2)
    if k.far:
        k.span(-.31, .31, -.95, .32, .28, .41, c, skip='d')
        with k.at(0, .3, .37, rx=34): k.span(-.30, .30, 0, .72, -.04, .05, c, skip='d')
        [k.span(-.31, .31, y - .04, y + .04, 0, .28, f, skip='td') for y in (-.8, .6)]
        return
    for x in (-.31, .31): k.beam((x, -.95, .3), (x, .95, .3), .05, .07, f); [k.beam((x, y, 0), (x, y, .3), .05, .05, f) for y in (-.8, .6)]
    k.span(-.29, .29, -.95, .3, .33, .41, c, bevel=.03)
    with k.at(0, .3, .37, rx=34): k.span(-.29, .29, 0, .72, -.04, .04, c, bevel=.03); k.span(-.2, .2, .48, .68, .04, .11, s_, bevel=.03); [k.beam((x, 0, -.06), (x, .74, -.06), .05, .05, f) for x in (-.31, .31)]
    [k.span(-.292, .292, y, y + .1, .335, .416, s_) for y in (-.7, -.25)]; k.beam((-.31, .78, .3), (-.31, .78, .7), .04, .04, f); k.beam((.31, .78, .3), (.31, .78, .7), .04, .04, f)


@model('Beach_Towel', cat='street', lods=2)
def towel(k):
    a, b = Mat(FABRIC, '#D95F45', 2), Mat(FABRIC, '#F1ECE0')
    if not k.hi:
        k.span(-.45, .45, -.95, .95, 0, .022, a, skip='d'); k.box((-.2, .78, .08), (.36, .22, .12), b)
        return
    for i in range(9): k.span(-.45, .45, -.95 + i * .211, -.95 + (i + 1) * .211, 0, .02 + .006 * (i % 2), a if i % 2 else b, skip='d')
    k.box((-.2, .78, .08), (.36, .22, .12), b, bevel=.04); k.box((.62, .5, .13), (.3, .2, .26), Mat(FABRIC, '#C9A56A'), bevel=.05); k.tube([(.5, .5, .25), (.55, .5, .42), (.69, .5, .42), (.74, .5, .25)], .012, 4, P.wood_d)


@model('Beach_Tower', cat='street', lods=3)
def tower(k):
    """Lifeguard tower, seat deck at 2 m, ladder in front."""
    w = Mat(WOOD, '#E5DFD0'); r = Mat(WOOD, '#C23F2E')
    if k.far:
        [k.beam((x * 1.1, y * 1.0, 0), (x * .9, y * .85, 4.0), .14, .14, w, caps=False) for x in (-1, 1) for y in (-1, 1)]
        k.span(-1.1, 1.1, -1, 1.15, 2, 2.15, w); k.span(-.95, .95, -.95, .9, 2.1, 3.9, r)
        k.span(-1.25, 1.25, -1.2, 1.2, 3.95, 4.45, r)
        return
    for x in (-1, 1):
        for y in (-1, 1): k.beam((x * 1.15, y * 1.05, 0), (x * .9, y * .85, 2), .13, .13, w)
        if k.hi: k.beam((x * 1.1, -1, .4), (x * .93, .85, 1.85), .06, .1, w)
        k.beam((x * .9, .85, 2), (x * .9, .85, 4), .1, .1, w); k.beam((x * .9, -.85, 2), (x * .9, -.85, 4.2), .1, .1, w)
    k.span(-1.1, 1.1, -1, 1.15, 2, 2.1, w); k.span(-.9, .9, -.9, -.8, 2.1, 3.9, r); [k.span(*sorted((s * .86, s * .94)), -.85, .4, 2.1, 2.95, r) for s in (-1, 1)]
    [out(k, q, r, (0, 0, 3)) for q in ([(-1.25, -1.2, 3.95), (1.25, -1.2, 3.95), (1.25, 0, 4.6), (-1.25, 0, 4.6)], [(-1.25, 1.2, 3.95), (1.25, 1.2, 3.95), (1.25, 0, 4.6), (-1.25, 0, 4.6)])]
    if k.hi:
        [out(k, q, w, (0, 0, 9)) for q in ([(-1.25, -1.2, 3.93), (1.25, -1.2, 3.93), (1.25, 0, 4.58), (-1.25, 0, 4.58)], [(-1.25, 1.2, 3.93), (1.25, 1.2, 3.93), (1.25, 0, 4.58), (-1.25, 0, 4.58)])]
        k.span(-.5, .5, -.6, 0, 2.5, 2.58, w); k.span(-.5, .5, -.65, -.58, 2.5, 3.2, w); [k.beam((x, y, 2.1), (x, y, 2.5), .06, .06, w) for x in (-.45, .45) for y in (-.55, -.05)]
        [k.beam((-.35, 1.9 - .8 * t, 2.1 * t), (.35, 1.9 - .8 * t, 2.1 * t), .05, .05, w) for t in (.15, .33, .51, .69, .87)]
        ring(k, 1.0, .1, 2.6, .27, orange, ry=90)
    for x in (-.35, .35): k.beam((x, 1.9, 0), (x, 1.1, 2.1), .07, .07, w)
    k.beam((-1.1, -1, 3.9), (-1.1, -1, 5.7), .05, .05, w); [k.face(q, P.red) for q in ([(-1.1, -1, 5.1), (-1.1, -.1, 5.2), (-1.1, -.1, 5.6), (-1.1, -1, 5.65)], [(-1.1, -1, 5.65), (-1.1, -.1, 5.6), (-1.1, -.1, 5.2), (-1.1, -1, 5.1)])]


@model('Beach_Cabin', cat='street', lods=3)
def cabin(k):
    """Three striped changing cabins in a row."""
    if k.far:
        k.span(-2.4, 2.4, -.78, .78, 0, 2.3, Mat(WOOD, '#E8DFCF'), skip='d')
        k.span(-2.45, 2.45, -.85, .85, 2.3, 2.8, Mat(WOOD, '#3E86A0'))
        return
    for i, c in enumerate(('#3E86A0', '#D2573F', '#D9A53A')):
        with k.at((i - 1) * 1.6):
            m, w = Mat(WOOD, c), Mat(WOOD, '#F0EBDF')
            if k.hi:
                for s in range(10): x = -.75 + s * .15; k.span(x, x + .15, .7, .75, .1, 2.25, m if s % 2 else w, skip='lr') if not 2 <= s <= 7 else k.span(x, x + .15, .66, .7, .15, 2.0, m if s % 2 else w, skip='lr')
                k.cyl((.32, .7, 1.05), (.32, .76, 1.05), .035, .035, 6, P.gold)
            else:
                k.span(-.75, .75, .66, .74, .1, 2.25, m, skip='b')
            k.span(-.75, .75, -.75, .66, .1, 2.25, w, skip='f'); k.span(-.45, .45, .66, .75, 2.0, 2.25, w); k.span(-.8, .8, -.8, .8, 0, .1, P.wood)
            for s in (-1, 1): out(k, [(0, -.9, 2.85), (0, .92, 2.85), (s * .9, .92, 2.2), (s * .9, -.9, 2.2)], m, (0, 0, 0)); (out(k, [(0, -.9, 2.8), (0, .92, 2.8), (s * .9, .92, 2.15), (s * .9, -.9, 2.15)], w, (0, 0, 9)) if k.hi else None)
            out(k, [(-.8, .75, 2.25), (.8, .75, 2.25), (0, .75, 2.8)], w, (0, 0, 2.3)); out(k, [(-.8, -.75, 2.25), (.8, -.75, 2.25), (0, -.75, 2.8)], w, (0, 0, 2.3))


@model('Beach_Bar', cat='street', lods=3)
def bar(k):
    """Beach snack bar, 4.4 x 3 m, counter to +y."""
    w = Mat(WOOD, '#D9C6A0'); t = Mat(FABRIC, '#B99A5B'); b = Mat(WOOD, '#3E86A0', 2)
    if k.far:
        k.span(-2.2, 2.2, -1.5, 1.5, 0, 1.12, b, skip='d'); k.span(-2.1, 2.1, -1.4, -1.2, 1.1, 2.6, w)
        k.lathe_at(0, 0, 2.5, [(3.2, 0), (.3, 1.5)], 4, t, start=math.pi / 4, smooth=False)
        return
    k.span(-2.2, 2.2, -1.5, 1.5, 0, .14, P.wood); k.span(-2.1, 2.1, 1.0, 1.4, .14, 1.05, b); k.span(-2.25, 2.25, .9, 1.55, 1.05, 1.13, P.wood_l, bevel=.02); k.span(-2.1, 2.1, -1.4, -1.3, .14, 2.6, w); [k.span(*sorted((s * 2.0, s * 2.1)), -1.4, .9, .14, 1.5, w) for s in (-1, 1)]
    [k.cyl((x, y, .14), (x, y, 2.7), .08, .08, 8 if k.hi else 5, P.wood_l) for x in (-2.05, 2.05) for y in (-1.35, 1.35)]
    for i in range(3 if k.hi else 1):          # thatch in layers
        e, z, tz = 3.1 - i * .75 if k.hi else 3.1, 2.5 + i * .42, 3.1 + i * .42 if k.hi else 4.0; q = e * .62; f = .55 if k.hi else .1
        for s in (-1, 1): out(k, [(-e, s * q, z), (e, s * q, z), (e * f, s * q * f, tz), (-e * f, s * q * f, tz)], t.dark(.85 + .12 * i), (0, 0, 0)); out(k, [(s * e, -q, z), (s * e, q, z), (s * e * f, q * f, tz), (s * e * f, -q * f, tz)], t.dark(.8 + .12 * i), (0, 0, 0))
        k.face([(-e, q, z), (e, q, z), (e, -q, z), (-e, -q, z)], P.wood_d)
        if i == (2 if k.hi else 0): k.face([(-e * f, -q * f, tz), (e * f, -q * f, tz), (e * f, q * f, tz), (-e * f, q * f, tz)], t)
    k.span(-1.9, 1.9, -1.3, -1.05, 1.5, 1.56, P.wood_l); k.span(-1.9, 1.9, -1.3, -1.05, 2.0, 2.06, P.wood_l); k.span(.9, 1.8, -1.25, -.6, .14, 1.9, Mat(PMETAL, '#E4E7E6'))
    if k.hi:
        cs = ('#C8452F', '#3F8A56', '#D9A53A', '#3E78A8', '#E6E0D0'); [k.cyl((-1.8 + i * .2, -1.17, z), (-1.8 + i * .2, -1.17, z + .26), .045, .03, 6, Mat(PMETAL, cs[(i * 3 + int(z)) % 5])) for i in range(13) for z in (1.56, 2.06)]
        k.box((-1.4, 1.2, 1.3), (.5, .4, .34), P.chrome, bevel=.03); [k.lathe_at(x, 1.25, 1.13, [(.05, 0), (.07, .2), (.06, .2), (.04, .03), (0, .03)], 8, Mat(PMETAL, c)) for x, c in ((.2, '#D9A53A'), (.45, '#C8452F'), (.9, '#3F8A56'))]
        for x in (-1.3, 0, 1.3): k.cyl((x, 2.15, 0), (x, 2.15, .72), .04, .04, 6, P.chrome); k.cyl((x, 2.15, .72), (x, 2.15, .8), .2, .2, 10, P.wood)
        k.box((0, 1.1, 2.44), (.9, .14, .08), P.lamp)
    with k.at(0, 1.62, 2.3): k.span(-1.15, 1.15, -.03, .03, -.22, .22, Mat(WOOD, '#F0EBDF'), bevel=.02); (k.lettering(0, 0, 1.9, .28, .04, Mat(WOOD, '#C23F2E'), 'KAFE') if k.hi else None)


@model('Beach_Buoys', cat='street', lods=2, ground=False)
def buoys(k):
    """10 m of the swimming line, along x at the water surface."""
    n = 11 if k.hi else 6; seg = 8 if k.hi else 4
    [k.cyl((x - .17, 0, .02), (x + .17, 0, .02), .13, .13, seg, orange if i % 2 else white) for i, x in enumerate([-4.7 + 9.4 * j / max(1, n - 1) for j in range(n)])]; k.beam((-5, 0, 0), (5, 0, 0), .03, .03, rope, caps=False)


@model('Beach_Ring', cat='street', lods=2, ground=False)
def swim_ring(k):
    """Swimming ring lying flat."""
    n, m = (16, 8) if k.hi else (8, 5); a, b = Mat(RUBBER, '#E4573D', 2), Mat(RUBBER, '#F3EEE2'); f = lambda i, j: Vector(((.36 + .13 * math.cos(TAU * j / m)) * math.cos(TAU * i / n), (.36 + .13 * math.cos(TAU * j / m)) * math.sin(TAU * i / n), .1 + .12 * math.sin(TAU * j / m))); g = lambda i, j: Vector((math.cos(TAU * j / m) * math.cos(TAU * i / n), math.cos(TAU * j / m) * math.sin(TAU * i / n), math.sin(TAU * j / m)))
    [k.face([f(i, j), f(i + 1, j), f(i + 1, j + 1), f(i, j + 1)], a if i // 2 % 2 else b, smooth=[g(i, j), g(i + 1, j), g(i + 1, j + 1), g(i, j + 1)]) for i in range(n) for j in range(m)]


@model('Beach_Castle', cat='street', lods=2)
def castle(k):
    s = Mat(SOIL, '#CDB483')
    if not k.hi:
        k.lathe([(1.0, 0), (.85, .1), (0, .12)], 8, s); k.span(-.45, .45, -.45, .45, .08, .58, s, skip='d'); k.lathe_at(0, 0, .4, [(.2, 0), (.16, .5), (0, .52)], 6, s)
        return
    k.lathe([(1.0, 0), (.85, .1), (0, .12)], 14, s); k.span(-.32, .32, -.32, .32, .08, .42, s, bevel=.04)
    for x in (-.42, .42):
        for y in (-.42, .42): k.lathe_at(x, y, .06, [(.19, 0), (.15, .5), (.19, .52), (.19, .6), (0, .6)], 8, s)
    k.lathe_at(0, 0, .4, [(.2, 0), (.16, .4), (.2, .42), (.2, .52), (0, .52)], 8, s); k.beam((0, 0, .9), (0, 0, 1.2), .015, .015, P.wood); k.face([(0, 0, 1.2), (.18, 0, 1.13), (0, 0, 1.06)], P.red); k.face([(0, 0, 1.06), (.18, 0, 1.13), (0, 0, 1.2)], P.red)
    k.lathe_at(.95, .5, 0, [(.11, 0), (.15, .24), (.13, .24), (.1, .03), (0, .03)], 10, Mat(PMETAL, '#3E86A0', 2)); k.beam((-.95, .3, .03), (-.75, .62, .05), .03, .03, P.yellow); k.box((-.68, .74, .04), (.13, .18, .03), P.yellow)


@model('Beach_Pedalo', cat='vehicle', lods=3, ground=False)
def pedalo(k):
    """Two-seat pedal boat, waterline at z 0."""
    a, b = Mat(PMETAL, '#E3B23C', 2), Mat(PMETAL, '#F1EEE4')
    if k.far:
        k.span(-.85, .85, -1.5, 1.6, -.12, .38, a); k.span(-.52, .52, -.85, -.3, .38, .95, b)
        return
    for s in (-1, 1):
        with k.at(s * .62): hull(k, [(-1.5, .24, .34, -.1), (-.8, .28, .34, -.18), (.8, .28, .34, -.18), (1.7, .05, .46, .1)], [(-1, b), (.12, a)], a, .5)
    k.span(-.55, .55, -1.2, .9, .24, .36, b, bevel=.03)
    for s in (-1, 1): k.span(s * .3 - .22, s * .3 + .22, -.75, -.3, .36, .55, a, bevel=.04); k.span(s * .3 - .22, s * .3 + .22, -.85, -.73, .4, 1.0, a, bevel=.04); ([k.beam((s * .3 - .1, .45 + .1 * q, .52 - .1 * q), (s * .3 + .1, .45 + .1 * q, .52 - .1 * q), .05, .05, P.dark) for q in (-1, 1)] if k.hi else None)
    k.span(-.3, .3, -1.5, -1.0, .2, .62, b, bevel=.06); k.beam((0, .1, .36), (0, .22, .85), .04, .04, P.chrome); k.box((0, .24, .87), (.3, .05, .05), P.dark)


# ------------------------------------------------------------------------------------------------ on the sea bed
def growth(k, pts, r=.5):
    for i, (x, y, z) in enumerate(pts): k.blob((x, y, z), (r * (.6 + .5 * k.rng.random()), r * (.6 + .5 * k.rng.random()), r * (.35 + .4 * k.rng.random())), Mat(STONE, ('#A45A48', '#8C7A3E', '#6E7F4A', '#8A4F66')[i % 4]), 1, .3, seed=i)


@model('Wreck_Steamer', cat='wreck', lods=1, ao=2.5)
def steamer(k):
    """36 m passenger steamer that broke in two: the stern sits upright, the bow lies over on its side."""
    st = [(-17, 1.6, 2.6, .5), (-14.5, 2.9, 2.4, -.2), (-7, 3.4, 2.1, -.6), (0, 3.5, 2.1, -.6), (7, 3.2, 2.3, -.6), (12, 2.0, 2.8, -.4), (17, .1, 3.7, .4)]
    torn = lambda s, y, z: y > -1.6 + 1.4 * math.sin(z * 3.1 + s) or (s > 0 and -9 < y < -6 and z < .9 + .4 * math.sin(y * 4))
    with k.at(0, -3.5, .4, rx=-4, ry=5):
        s0 = [q for q in st if q[0] <= 0]; hull(k, s0, [(-9, rust_d), (.3, rust), (1.6, rust_l)], None, .4, None, torn, rust_d)
        for y0, y1, x0, x1 in ((-15.4, -10.2, -2.6, 2.6), (-10.2, -7.6, -3.2, -.9), (-7.6, -4.6, -3.2, 3.2), (-4.6, -2.2, .4, 3.2)): k.span(x0, x1, y0, y1, 2.02, 2.14, Mat(WOOD, '#5E4B36'))
        for x in (-2.2, 2.2):       # deckhouse with door and window openings
            k.beam((x, -14, 2.1), (x, -4.8, 2.1), .12, .3, rust); k.beam((x, -14, 4.5), (x, -5.6, 4.5), .12, .3, rust_l); [k.span(x - .06, x + .06, y - .35, y + .35, 2.1, 4.5, rust) for y in (-13.6, -11.9, -10.2, -8.5, -6.8)]; k.span(x - .05, x + .05, -13.8, -7, 2.1, 3.1, rust)
        for y in (-14, -9.4): k.span(-2.2, -.7, y - .05, y + .05, 2.1, 4.5, rust); k.span(.7, 2.2, y - .05, y + .05, 2.1, 4.5, rust); k.span(-.7, .7, y - .05, y + .05, 4.0, 4.5, rust)
        k.span(-2.5, 2.5, -14.4, -8.2, 4.5, 4.62, rust_l); [k.beam((-2.4, y, 4.55), (2.4, y, 4.5), .1, .14, rust_d) for y in (-7.4, -6.4, -5.6)]
        with k.at(.2, -8.8, 4.5, ry=14): k.lathe([(1.0, 0), (.95, 3.1), (.82, 3.1), (.86, 0)], 14, rust); k.lathe([(1.02, 1.9), (1.0, 2.5)], 14, Mat(METAL, '#A9823C'))
        k.beam((0, -15.2, 2.2), (.8, -15.6, 7.4), .2, .2, rust_d)
        with k.at(0, -17.3, .3, rx=90): [k.box((.55 * math.cos(a), .55 * math.sin(a), 0), (.34 + .5 * abs(math.cos(a)), .34 + .5 * abs(math.sin(a)), .1), bronze, bevel=.04) for a in (0, TAU / 4, TAU / 2, TAU * 3 / 4)]; k.lathe([(0, -.2), (.2, -.2), (.16, .25), (0, .3)], 10, bronze)
        [k.beam((s * 3.3 * .97, y, -.2), (s * 3.45, y, 2.2), .12, .16, rust_d) for s in (-1, 1) for y in (-12, -9.5, -7, -4.5, -2.4)]
        [k.rail_run([(s * 2.7, -15), (s * 3.25, -11), (s * 3.35, -4.5)], 2.15, .95, rust_d, gap=1.0) for s in (-1, 1)]; growth(k, [(2.9, -12, 2.3), (-2.3, -7, 4.6), (.8, -10, 4.7), (-3.2, -4, 1.9), (1.8, -6, 2.3), (3.3, -8.4, 1.0), (-1.5, -13, 4.7), (0, -4.5, 2.2)], .7)
    torn2 = lambda s, y, z: y < 1.8 + 1.5 * math.sin(z * 2.7 + 2 * s) or (s < 0 and 6.5 < y < 8.6 and .4 < z < 1.6)
    with k.at(4.2, 3.0, 1.55, rz=-24, ry=58, rx=3):
        s1 = [q for q in st if q[0] >= 0]; hull(k, s1, [(-9, rust_d), (.3, rust), (1.6, rust_l)], None, .4, None, torn2, rust_d, ends=False)
        k.span(-2.4, 2.4, 6.4, 11.5, 2.2, 2.32, Mat(WOOD, '#5E4B36')); [k.beam((-3.0 + .12 * y, y, 2.25), (3.0 - .12 * y, y, 2.25), .14, .2, rust_d) for y in (2.6, 4, 5.4)]; k.beam((0, 8, 2.3), (.4, 7.4, 9.6), .22, .22, rust_d); k.beam((0, 8, 5.2), (-.2, 3, 7.6), .16, .16, rust_d)
        [k.cyl((x, 12.3, 2.5), (x, 12.3, 3.2), .22, .26, 8, rust) for x in (-.7, .7)]; growth(k, [(2.5, 9, 2.4), (-2.0, 7, 2.4), (1.0, 12, 2.9), (3.1, 6, 1.4)], .7)
    for x, y, a in ((-3.2, 1.2, 20), (-1.2, 3.4, 75), (1.2, .6, -35), (-5.2, -2.6, 50)):    # plates on the sand between the halves
        with k.at(x, y, .15, rz=a, rx=8): k.span(-1.1, 1.1, -.7, .7, -.04, .05, rust_l)
    with k.at(-4.6, 2.6, .55, rx=80, rz=30): k.lathe([(.55, -1.3), (.62, -1.2), (.62, 1.2), (.55, 1.3), (0, 1.3)], 12, rust_d)   # boiler


@model('Wreck_Plane', cat='wreck', lods=1, ao=2)
def plane(k):
    """Twin-engined mail plane on its belly, 17 m span, port wing tip broken off."""
    sk = Mat(METAL, '#8F9A9C'); sd = Mat(METAL, '#5F6A6E'); st = Mat(METAL, '#B5643C')
    sec = [(-7, .12, 1.5), (-5.4, .45, 1.35), (-2.5, .85, 1.1), (0, 1.02, 1.0), (2.6, 1.0, 1.0), (4.2, .8, .95), (5.3, .45, .85), (5.8, .06, .8)]; n = 16
    for (y0, r0, z0), (y1, r1, z1) in zip(sec, sec[1:]):
        for j in range(n):
            a0, a1 = TAU * j / n, TAU * (j + 1) / n; up = math.sin((a0 + a1) / 2)
            if y0 == -2.5 and up > .5 and j in (3, 4): continue                                    # torn skin on the back
            m = glass if (y0 in (2.6, 4.2) and up > .3) else st if abs(up) < .2 and y0 < 4 else sk if up > -.3 else sd
            q = [(r0 * math.cos(a0), y0, z0 + r0 * math.sin(a0) * 1.08), (r0 * math.cos(a1), y0, z0 + r0 * math.sin(a1) * 1.08), (r1 * math.cos(a1), y1, z1 + r1 * math.sin(a1) * 1.08), (r1 * math.cos(a0), y1, z1 + r1 * math.sin(a0) * 1.08)]; g = lambda a: Vector((math.cos(a), 0, math.sin(a)))
            out(k, q, m, (0, (y0 + y1) / 2, (z0 + z1) / 2), [g(a0), g(a1), g(a1), g(a0)])
            if m is glass: k.beam(q[1], q[2], .06, .06, sd, caps=False)
        for s in (-1, 1):
            if -4 < y0 < 2 and r1 > .8: [k.box((s * (r0 + r1) / 2 * 1.0, y0 + .5 + i * .85, z0 + .3), (.08, .4, .4), P.dark, bevel=.03) for i in range(3) if y0 + .5 + i * .85 < y1]
    def wing(k, p0, p1, c0, c1, t0, t1, m, edge=None):
        for i in range(4):
            f0, f1 = i / 4, (i + 1) / 4; pr = lambda f: math.sin(math.pi * f ** .6)
            for s in (-1, 1): out(k, [Vector(p0) + Vector((0, c0 * (.5 - f0), s * t0 * pr(f0))), Vector(p0) + Vector((0, c0 * (.5 - f1), s * t0 * pr(f1))), Vector(p1) + Vector((0, c1 * (.5 - f1), s * t1 * pr(f1))), Vector(p1) + Vector((0, c1 * (.5 - f0), s * t1 * pr(f0)))], m if s > 0 else sd, (Vector(p0) + Vector(p1)) / 2)
    wing(k, (.6, 1.2, .75), (8.4, .6, 1.3), 2.7, 1.2, .2, .08, sk); wing(k, (-.6, 1.2, .75), (-5.2, .85, .95), 2.7, 1.8, .2, .12, sk); [k.beam((-5.1, y, .95), (-5.9 - .3 * (j % 2), y - .1, .9), .06, .1, sd) for j, y in enumerate((.2, .6, 1.0, 1.4))]
    with k.at(-8.1, 2.0, .12, rz=38, rx=6): wing(k, (1.2, 0, 0), (-1.8, 0, .1), 1.7, 1.1, .1, .06, sk)
    for s in (-1, 1): wing(k, (s * .15, -6.2, 1.6), (s * 2.7, -6.4, 1.7), 1.4, .8, .07, .04, sk)
    q = [(0, -5.5, 1.7), (0, -6.4, 3.4), (0, -7.3, 3.4), (0, -7.3, 1.6)]; [out(k, [(x, y, z) for _, y, z in q], st, (-x * 20, -6.5, 2)) for x in (-.06, .06)]; k.beam((0, -6.4, 3.4), (0, -5.5, 1.7), .12, .08, st, caps=False); k.beam((0, -7.3, 3.4), (0, -7.3, 1.6), .12, .05, st, caps=False)
    for x, bent in ((2.9, 1), (-2.9, 0)):
        k.cyl((x, .4, .95), (x, 2.7, .9), .42, .56, 12, sk); k.cyl((x, 2.7, .9), (x, 2.95, .9), .56, .42, 12, st); k.cyl((x, 2.95, .9), (x, 3.3, .9), .16, .05, 8, sd); [k.beam((x, 3.1, .9), (x + 1.25 * math.cos(a), 3.1 - .35 * bent, .9 + 1.25 * math.sin(a)), .2, .05, P.dark, up=(0, 1, 0)) for a in (.5, .5 + TAU / 3, .5 + 2 * TAU / 3) if .9 + 1.25 * math.sin(a) > 0]
    growth(k, [(1.6, 1.3, 1.0), (5.2, .8, 1.25), (-3.6, 1, 1.05), (.3, -1.0, 2.1), (-.4, -5, 1.8), (6.9, .7, 1.3)], .45)


@model('Wreck_Submarine', cat='wreck', lods=1, ao=2.5)
def submarine(k):
    """31 m submarine, listing, with an open hatch and torn casing."""
    sec = [(-15.5, .25, 1.5), (-13, .95, 1.6), (-8.5, 1.75, 1.8), (-2, 2.05, 1.9), (5, 2.05, 1.9), (10.5, 1.65, 1.85), (14, .9, 1.75), (15.6, .15, 1.7)]; n = 18; g = lambda a: Vector((math.cos(a), 0, math.sin(a)))
    with k.at(0, 0, -.3, ry=11, rx=-2):
        for i, ((y0, r0, z0), (y1, r1, z1)) in enumerate(zip(sec, sec[1:])):
            for e in range(3):
                f0, f1 = e / 3, (e + 1) / 3; Y0, Y1, R0, R1, Z0, Z1 = y0 + (y1 - y0) * f0, y0 + (y1 - y0) * f1, r0 + (r1 - r0) * f0, r0 + (r1 - r0) * f1, z0 + (z1 - z0) * f0, z0 + (z1 - z0) * f1
                for j in range(n):
                    a0, a1 = TAU * j / n, TAU * (j + 1) / n
                    if i == 4 and e in (0, 1) and j in (0, 1, 2): continue                       # mine hole on the side
                    m = rust_d if math.sin((a0 + a1) / 2) < -.35 else (rust if (i * 3 + e + j // 5) % 4 else Mat(METAL, '#5D6660')); out(k, [(R0 * math.cos(a0), Y0, Z0 + R0 * math.sin(a0)), (R0 * math.cos(a1), Y0, Z0 + R0 * math.sin(a1)), (R1 * math.cos(a1), Y1, Z1 + R1 * math.sin(a1)), (R1 * math.cos(a0), Y1, Z1 + R1 * math.sin(a0))], m, (0, (Y0 + Y1) / 2, Z0), [g(a0), g(a1), g(a1), g(a0)])
        for a in (0, .35, .7): k.beam((2.0 * math.cos(a), 5.2, 1.9 + 2 * math.sin(a)), (2.4 * math.cos(a), 6.4 + a, 1.9 + 2.5 * math.sin(a)), .5, .04, rust_l)
        [k.beam((1.7 * math.cos(a), y, 1.9 + 1.7 * math.sin(a)), (1.7 * math.cos(a + .5), y, 1.9 + 1.7 * math.sin(a + .5)), .1, .1, rust_d) for y in (5.6, 6.6, 7.6) for a in (-.3, .2, .7)]
        for y0, y1 in ((-11, -4.4), (-3.8, 1.2), (1.8, 4.6), (7.2, 12)): k.span(-.75, .75, y0, y1, 3.8, 4.0, Mat(METAL, '#5D6660'), bevel=.04)
        poly = [(-.35, -3.2), (.35, -3.2), (.85, -1.6), (.85, .8), (.4, 1.9), (-.4, 1.9), (-.85, .8), (-.85, -1.6)]; k.prism(poly, 3.8, 6.2, rust, rust_l); k.prism([(x * 1.08, y * 1.05) for x, y in poly], 6.05, 6.25, rust_d, rust_d)
        k.cyl((0, .2, 6.2), (0, .2, 9.4), .12, .09, 8, P.dark); k.box((0, .28, 9.35), (.2, .3, .24), P.dark); k.cyl((.35, -.6, 6.2), (.6, -1.0, 8.4), .06, .05, 6, rust_d); k.rail_run([(-.8, -1.6), (-.8, .8)], 6.25, .8, rust_d, gap=.6)
        k.lathe_at(0, 9, 3.98, [(.5, 0), (.5, .18), (.4, .18), (.4, .02), (0, .02)], 12, rust_l); 
        with k.at(0, 8.5, 4.2, rx=62): k.lathe([(0, -.05), (.46, -.05), (.46, .05), (0, .12)], 12, rust_l)
        k.cyl((0, 3.4, 4), (0, 3.4, 4.7), .3, .22, 10, rust_d); k.cyl((0, 3.1, 4.85), (0, 6.0, 5.2), .11, .08, 8, rust_d); k.box((0, 3.2, 4.85), (.4, .8, .35), rust_d, bevel=.04)
        for s in (-1, 1): k.box((s * 1.5, -13.2, 1.6), (2.2, 1.0, .1), rust, bevel=.03); k.box((s * 1.7, 11.8, 2.3), (1.6, .9, .1), rust, bevel=.03)
        k.box((0, -14.2, 2.6), (.1, 1.4, 2.0), rust, bevel=.03); k.box((0, -14.6, .6), (.1, 1.0, 1.4), rust_d, bevel=.03)
        for s in (-1, 1):
            with k.at(s * .8, -14.7, 1.2, rx=90): [k.box((.35 * math.cos(a), .35 * math.sin(a), 0), (.2 + .4 * abs(math.cos(a)), .2 + .4 * abs(math.sin(a)), .06), bronze) for a in (0, TAU / 4, TAU / 2, TAU * 3 / 4)]
        k.beam((0, 15.2, 2.2), (0, .9, 7.8), .03, .03, P.dark, caps=False); growth(k, [(.9, -7, 3.8), (-.6, 9.6, 4.0), (.4, -2.6, 6.3), (-1.7, 2, 2.9), (1.2, 10.8, 3.2), (-.8, -10, 3.6), (1.5, -1, 3.4)], .6)


def relic(name):
    return model('Relic_' + name, cat='wreck', lods=1, ao=.8)


@relic('Bell')
def r_bell(k): k.lathe([(.3, 0), (.29, .05), (.22, .14), (.18, .32), (.12, .42), (0, .45)], 16, brass); k.lathe([(.27, .0), (.2, .13), (.16, .3), (0, .4)][::-1], 16, brass.dark(.5)); k.cyl((0, 0, -.02), (0, 0, .2), .05, .02, 8, bronze); k.tube([(-.08, 0, .44), (-.07, 0, .56), (.07, 0, .56), (.08, 0, .44)], .025, 6, bronze)
@relic('Helm')
def r_helm(k):
    with k.at(0, 0, .5, rx=68):
        ring(k, 0, 0, 0, .36, P.wood, t=.04); ring(k, 0, 0, 0, .1, brass, t=.05)
        for i in range(8): a = TAU * i / 8; k.cyl((.1 * math.cos(a), .1 * math.sin(a), 0), (.42 * math.cos(a), .42 * math.sin(a), 0), .022, .022, 6, P.wood_l); k.cyl((.42 * math.cos(a), .42 * math.sin(a), 0), (.54 * math.cos(a), .54 * math.sin(a), 0), .02, .032, 6, P.wood)
@relic('DiverHelmet')
def r_dive(k):
    k.lathe([(.3, 0), (.33, .04), (.27, .12), (.18, .18)], 16, brass); k.lathe([(.17, .17), (.25, .28), (.26, .42), (.2, .56), (.08, .63), (0, .64)], 16, brass)
    for a in (90, 205, -25):
        with k.at(0, 0, .39, rz=a - 90): k.cyl((0, .2, 0), (0, .29, 0), .12, .12, 12, bronze); k.cyl((0, .28, 0), (0, .3, 0), .085, .085, 12, glass); [k.beam((x, .305, -.09), (x, .305, .09), .012, .012, brass) for x in (-.04, .04)]
    [k.box((.29 * math.cos(TAU * i / 8), .29 * math.sin(TAU * i / 8), .07), (.04, .04, .05), bronze) for i in range(8)]
@relic('Compass')
def r_comp(k): k.box((0, 0, .1), (.44, .44, .2), P.wood, bevel=.02); k.lathe_at(0, 0, .2, [(.18, 0), (.18, .04), (.15, .05), (.15, .02), (0, .02)], 16, brass); k.lathe_at(0, 0, .215, [(.148, 0), (0, .004)], 16, white); k.beam((-.11, 0, .235), (0, 0, .235), .03, .008, P.red); k.beam((0, 0, .235), (.11, 0, .235), .03, .008, P.dark); [k.box((x * .2, y * .2, .1), (.06, .06, .21), brass) for x in (-1, 1) for y in (-1, 1)]
@relic('Anchor')
def r_anch(k):
    with k.at(0, 0, .28, rx=27, rz=20):
        k.beam((0, -.5, 0), (0, .8, 0), .1, .08, rust_d); k.beam((-.42, .55, 0), (.42, .55, 0), .07, .07, rust_d); ring(k, 0, .92, 0, .1, rust, t=.025); k.tube([(-.55, -.12, 0), (-.42, -.4, 0), (0, -.56, 0), (.42, -.4, 0), (.55, -.12, 0)], .055, 6, rust_d); [k.beam((s * .5, -.2, 0), (s * .6, .02, 0), .22, .05, rust_d, up=(0, 0, 1)) for s in (-1, 1)]
@relic('Cannon')
def r_can(k):
    with k.at(0, 0, .3, rx=-82): k.lathe([(0, -.95), (.07, -.93), (.05, -.85), (.2, -.78), (.21, -.7), (.18, -.66), (.17, -.1), (.19, -.08), (.19, -.02), (.16, 0), (.12, .75), (.16, .82), (.16, .9), (.07, .9), (.07, .7), (0, .7)], 14, rust_d, crease=30); k.cyl((-.32, 0, -.05), (.32, 0, -.05), .055, .055, 8, rust_d)
    k.box((0, -.25, .1), (.5, .7, .2), P.wood_d, bevel=.03)
@relic('Bottle')
def r_bot(k):
    gl = Mat(PMETAL, '#3F7A5A')
    with k.at(0, 0, .12, rx=78, rz=25): k.lathe([(0, -.25), (.1, -.25), (.11, -.2), (.11, .06), (.045, .17), (.04, .3), (.052, .3), (.052, .33), (0, .33)], 12, gl); k.cyl((0, 0, .32), (0, 0, .39), .035, .038, 8, P.wood_l)
@relic('Lantern')
def r_lan(k): k.lathe([(.17, 0), (.17, .06), (.12, .09), (.12, .1)], 12, brass); k.lathe([(.1, .1), (.13, .2), (.1, .32)], 12, P.lamp); k.lathe([(.14, .32), (.12, .38), (.06, .44), (.06, .5), (0, .5)], 12, brass); [k.beam((.15 * math.cos(a), .15 * math.sin(a), .06), (.14 * math.cos(a), .14 * math.sin(a), .34), .015, .015, brass) for a in (0, TAU / 4, TAU / 2, TAU * 3 / 4)]; k.tube([(-.13, 0, .36), (-.11, 0, .62), (.11, 0, .62), (.13, 0, .36)], .01, 4, bronze)
@relic('Telescope')
def r_tel(k):
    with k.at(0, 0, .09, rx=84, rz=-30): [k.cyl((0, 0, a), (0, 0, b), r, r, 12, m) for a, b, r, m in ((-.42, -.05, .075, Mat(WOOD, '#5A3420')), (-.46, -.4, .085, brass), (-.08, .0, .083, brass), (0, .28, .058, brass), (.28, .52, .042, brass), (.5, .56, .055, bronze))]
@relic('Telegraph')
def r_teleg(k):
    k.lathe([(.22, 0), (.2, .05), (.07, .12), (.06, .62), (.09, .66)], 12, brass)
    with k.at(0, 0, .84, rx=90): k.lathe([(0, -.09), (.2, -.09), (.22, -.05), (.22, .05), (.2, .09), (0, .09)], 16, brass, crease=30); [k.cyl((0, 0, z), (0, 0, z * 1.05), .17, .17, 16, white) for z in (-.092, .092)]
    k.beam((0, .11, .84), (.12, .11, 1.12), .035, .02, bronze); k.cyl((.12, .06, 1.14), (.12, .16, 1.14), .03, .03, 6, P.wood)
@relic('Porthole')
def r_port(k):
    with k.at(0, 0, .28, rx=70): k.lathe([(.2, -.03), (.3, -.03), (.3, .03), (.2, .05), (.2, -.03)], 18, brass, crease=30); k.cyl((0, 0, -.005), (0, 0, .01), .2, .2, 18, glass); [k.cyl((.25 * math.cos(TAU * i / 8), .25 * math.sin(TAU * i / 8), .03), (.25 * math.cos(TAU * i / 8), .25 * math.sin(TAU * i / 8), .055), .022, .022, 6, bronze) for i in range(8)]
@relic('Capital')
def r_cap(k):
    m = Mat(STONE, '#CFC8B8')
    with k.at(0, 0, .02, rx=9): k.lathe([(.26, 0), (.26, .42), (.31, .46), (.31, .52), (.36, .6)], 16, m, ribs=0); k.span(-.42, .42, -.42, .42, .66, .78, m, bevel=.02); [k.cyl((sx * .33, -.38, .6), (sx * .33, .38, .6), .11, .11, 10, m) for sx in (-1, 1)]; k.span(-.3, .3, -.36, .36, .56, .67, m)
