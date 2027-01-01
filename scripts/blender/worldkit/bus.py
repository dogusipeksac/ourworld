"""City bus (hollow cabin, glass stays a separate transparent part in the game) and the small street-seller props.
x / y equal the local x / z of the game object; +y is the front of the bus."""
import math
from wk import *
yel = Mat(PMETAL, '#E3B02F'); yel_d = Mat(PMETAL, '#B98A1E'); turq = Mat(PMETAL, '#1F8C9C'); chr_ = Mat(PMETAL, '#2A2E33'); inw = Mat(PMETAL, '#C9CCC8'); flo = Mat(RUBBER, '#4A4E54'); seat = Mat(FABRIC, '#2C5F93'); seat_d = Mat(FABRIC, '#234B74')
pole = Mat(PAINT, '#E8B92E'); whi = Mat(PMETAL, '#DDE0DF'); amb = Mat(EMIT, '#F2A33A'); led = Mat(EMIT, '#FFF3DA')
ARCH = (3.15, -2.75); AR = .66


def two(k, q, a, b):
    k.face(q, a); k.face(q[::-1], b)


def flank(k, s, doors):
    """One long side below the windows: wheel openings are cut as arcs, doors as full gaps."""
    n = 8 if k.hi else 4; ys = {-4.78, 4.72}
    for c in ARCH: ys |= {c + AR * math.cos(math.pi * i / n) for i in range(n + 1)}
    for a, b in doors: ys |= {a, b}
    ys = sorted(ys); low = lambda y: max([.42] + [.52 + math.sqrt(max(0, AR * AR - (y - c) ** 2)) if abs(y - c) < AR + 1e-6 else .42 for c in ARCH])
    P_ = ((.42, 1.27), (.72, 1.30), (1.60, 1.30))
    X = lambda z: 1.27 + .03 * min(1, max(0, (z - .42) / .3))
    for a, b in zip(ys, ys[1:]):
        m = (a + b) / 2
        if any(p <= m <= q for p, q in doors) or b - a < 1e-5: continue
        za, zb = low(a + 1e-5), low(b - 1e-5); q = [(s * X(za), a, za), (s * X(zb), b, zb), (s * 1.30, b, 1.60), (s * 1.30, a, 1.60)]
        q = q if s > 0 else q[::-1]; k.face(q, yel)
        i = [(s * 1.2, a, max(za, .69)), (s * 1.2, b, max(zb, .69)), (s * 1.2, b, 1.60), (s * 1.2, a, 1.60)]; k.face(i[::-1] if s > 0 else i, inw)
        t = [(s * 1.30, a, 1.60), (s * 1.30, b, 1.60), (s * 1.2, b, 1.62), (s * 1.2, a, 1.62)]; k.face(t if s > 0 else t[::-1], chr_)
        if any(abs(m - c) < AR for c in ARCH):   # rubber lip and inner wheel house
            w = [(s * X(za), a, za), (s * .92, a, za), (s * .92, b, zb), (s * X(zb), b, zb)]; k.face(w if s > 0 else w[::-1], chr_)
            if k.hi: k.beam((s * 1.31, a, za + .02), (s * 1.31, b, zb + .02), .035, .07, chr_, caps=False)
    for c in ARCH: k.box((s * .9, c, .86), (.04, AR * 2, .66), chr_)
    run = []; a = -4.78
    for p, q in sorted(doors): run.append((a, p)); a = q
    run.append((a, 4.72))
    for a, b in run:
        if b - a > .2:
            k.span(*sorted((s * 1.295, s * 1.318)), a, b, 1.46, 1.59, turq, skip='')
            for p, q in ((a, b),):
                cuts = [(c - AR, c + AR) for c in ARCH if p < c < q]; e = p
                for u, v in cuts + [(q, q)]:
                    if u - e > .1: k.span(*sorted((s * 1.28, s * 1.325)), e, u, .66, .76, chr_)
                    e = v
    for a, b in doors:
        for e in (a, b): k.span(*sorted((s * 1.2, s * 1.31)), e - .045, e + .045, .5, 2.8, chr_)
        k.span(*sorted((s * .95, s * 1.31)), a, b, .42, .58, chr_); k.span(*sorted((s * 1.24, s * 1.315)), a, b, .545, .585, pole)
    if k.hi:
        for y in (-4.4, -1.7, 1.5): k.span(*sorted((s * 1.3, s * 1.318)), y - .06, y + .06, .84, .88, amb)


def ringz(k, lo, hi, mat):
    n = len(lo); [k.face([lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i]], mat) for i in range(n)]


@model('Bus_Body', cat='vehicle', ao=1.0)
def bus(k):
    k.span(-1.2, 1.2, -4.95, 4.9, .43, .69, flo); doorsR = [(-.99, .29), (3.05, 4.19)]
    k.cyl((-1.1, 3.15, .52), (1.1, 3.15, .52), .1, .1, 6, chr_); k.cyl((-1.1, -2.75, .52), (1.1, -2.75, .52), .1, .1, 6, chr_)
    flank(k, 1, doorsR); flank(k, -1, [])
    # nose: three loops with rounded corners
    def nose(z, y, y0=4.72): return [(1.30, y0, z), (1.24, y - .2, z), (1.02, y - .03, z), (0, y, z), (-1.02, y - .03, z), (-1.24, y - .2, z), (-1.30, y0, z)]
    L = [nose(.42, 5.06), nose(.8, 5.12), nose(1.2, 5.1), nose(1.6, 5.03)]
    for a, b in zip(L, L[1:]):
        for i in range(6): q = [a[i], a[i + 1], b[i + 1], b[i]]; two(k, q, yel, inw)
    T = nose(2.8, 4.84, 4.62)
    for i in (0, 5): two(k, [L[-1][i], L[-1][i + 1], T[i + 1], T[i]], chr_, chr_)   # corner posts
    k.face([L[-1][1], L[-1][2], T[2], T[1]], chr_); k.face([L[-1][4], L[-1][5], T[5], T[4]], chr_)
    k.span(-1.06, 1.06, 4.9, 5.05, 1.55, 1.62, chr_)
    # bumper, grille, lamps, plate
    bp = [(1.30, 4.6), (1.27, 5.02), (1.05, 5.2), (0, 5.25), (-1.05, 5.2), (-1.27, 5.02), (-1.30, 4.6)]; k.prism(bp, .40, .73, chr_, bottom=True)
    k.span(-.74, .74, 5.06, 5.15, .82, 1.14, chr_, bevel=.03); [k.span(-.68, .68, 5.13, 5.175, z, z + .035, P.chrome) for z in (.88, .97, 1.06)]
    for s in (-1, 1):
        with k.at(s * 1.0, 5.07, .97, rz=-s * 14): k.span(-.24, .24, -.06, .06, -.14, .15, chr_, bevel=.04); k.span(-.2, .2, .04, .075, -.09, .04, led, bevel=.02); k.span(-.21, .21, .04, .08, .07, .1, led)
        k.span(s * .98 - .11, s * .98 + .11, 5.18, 5.235, .53, .61, amb)
        k.tube([(s * 1.24, 4.72, 2.62), (s * 1.46, 4.96, 2.6), (s * 1.5, 5.0, 2.44)], .025, 5, chr_); k.box((s * 1.5, 5.0, 2.16), (.2, .13, .5), chr_, bevel=.04); k.span(s * 1.5 - .075, s * 1.5 + .075, 4.925, 4.934, 1.96, 2.36, P.glass)
        k.beam((s * .1, 5.02, 1.64), (s * .82, 4.99, 1.78), .03, .02, chr_); k.beam((s * .4, 5.03, 1.72), (s * .95, 4.93, 2.18), .02, .02, chr_)
    for y, q in ((5.26, 1), (-5.13, -1)): z = .60 if q > 0 else .68; k.span(-.29, .29, *sorted((y - .02 * q, y + .012 * q)), z - .07, z + .07, P.white); k.span(-.29, -.225, *sorted((y, y + .016 * q)), z - .07, z + .07, P.blue)
    # tail: closed wall with engine grille, glass opening above
    B = [[(-1.30, -4.78, z), (-1.22, y + .08, z), (-1.0, y, z), (1.0, y, z), (1.22, y + .08, z), (1.30, -4.78, z)] for z, y in ((.42, -5.04), (1.60, -5.07), (2.12, -5.05), (2.8, -5.0))]
    for j in range(3):
        for i in range(5):
            if j == 2 and i == 2: continue
            two(k, [B[j][i], B[j][i + 1], B[j + 1][i + 1], B[j + 1][i]], yel if j < 2 else chr_, inw)
    k.prism([(-1.30, -4.6), (-1.26, -5.02), (-1.0, -5.16), (1.0, -5.16), (1.26, -5.02), (1.30, -4.6)], .40, .70, chr_, bottom=True)
    k.span(-.86, .86, -5.1, -5.04, .84, 1.42, chr_, bevel=.02); [k.span(-.8, .8, -5.13, -5.08, .89 + i * .1, .93 + i * .1, yel_d, skip='f') for i in range(5)]
    [k.span(s * 1.02 - .16, s * 1.02 + .16, -5.105, -5.02, .86, 1.62, chr_, bevel=.03) for s in (-1, 1)]
    # window posts, cant rail and the rounded roof
    for s in (-1, 1):
        ps = [-4.72, -3.3, -1.85, -.99, .29, 1.6, 3.05, 4.19, 4.62] if s > 0 else [-4.72, -3.3, -1.85, -.4, 1.05, 2.5, 3.6, 4.62]
        for y in ps: k.span(*sorted((s * 1.2, s * 1.292)), y - .05, y + .05, 1.58, 2.82, chr_, skip='bt')
        k.span(*sorted((s * 1.19, s * 1.292)), -4.75, 4.68, 2.72, 2.82, chr_)
        if k.hi and s < 0: [k.span(-1.288, -1.25, a + .06, b - .06, 2.44, 2.47, chr_) for a, b in zip(ps[:-2], ps[1:-1])]
    prof = [(1.30, 2.8), (1.30, 2.96), (1.22, 3.1), (1.02, 3.17), (0, 3.2), (-1.02, 3.17), (-1.22, 3.1), (-1.30, 2.96), (-1.30, 2.8)]
    E = [(-5.05, .95, -.04), (-4.95, 1, 0), (4.72, 1, 0), (4.98, .94, -.05)]
    sec = [[(x * f, y, max(2.78, z + d)) for x, z in prof] for y, f, d in E]
    for a, b in zip(sec, sec[1:]):
        for i in range(len(prof) - 1): k.face([a[i], b[i], b[i + 1], a[i + 1]][::1], yel if i in (0, 1, 6, 7) else whi)
    k.face(sec[-1][::1][::-1] if False else sec[-1], yel); k.face(sec[0][::-1], yel)
    k.span(-1.2, 1.2, -4.95, 4.8, 2.79, 2.83, inw); k.span(-.27, .27, -4.4, 4.0, 2.755, 2.79, led)
    k.span(-1.06, 1.06, 4.9, 4.988, 2.72, 3.07, chr_, bevel=.02); k.span(-.5, .5, -5.11, -5.0, 2.76, 3.04, chr_)
    for y in (1.75, -2.15):
        k.span(-.8, .8, y - 1.18, y + 1.18, 3.15, 3.4, whi, bevel=.07); k.span(-.6, .6, y - .9, y + .9, 3.4, 3.42, chr_, skip='d')
        if k.hi: [k.lathe_at(0, y + o, 3.42, [(.3, 0), (.3, .03), (.24, .03), (.06, .015), (0, .02)], 10, whi) for o in (-.45, .45)]
    k.box((0, 3.6, 3.2), (.6, .6, .08), whi, bevel=.02)
    # cabin
    for y in (-4.1, -3.1, -2.1, -1.1, .7, 1.7, 2.7):
        for s in (-1, 1):
            if s > 0 and not (y < -1.2 or y > .5): continue
            x = s * .82; k.span(x - .29, x + .29, y - .24, y + .24, 1.0, 1.11, seat, bevel=.03 if k.hi else 0); k.beam((x, y - .2, 1.08), (x, y - .29, 1.8), .56, .08, seat_d, up=(0, 1, 0)); k.span(x - .22, x + .22, y - .15, y + .12, .69, 1.0, chr_, skip='td')
            if k.hi: k.tube([(x - .24, y - .28, 1.74), (x - .24, y - .31, 1.88), (x + .24, y - .31, 1.88), (x + .24, y - .28, 1.74)], .018, 4, pole)
    for s in (-1, 1):
        k.tube([(s * .48, -4.3, 2.66), (s * .48, 3.0, 2.66)], .02, 5, pole)
        for y in (-3.4, -1.35, .7, 2.75): k.tube([(s * .48, y, .69), (s * .48, y, 2.78)], .02, 5 if k.hi else 3, pole)
        if k.hi: [k.span(s * .48 - .01, s * .48 + .01, y - .05, y + .05, 2.42, 2.64, chr_) for y in (-2.8, -2.0, -.6, .1, 1.4, 2.1)]
    k.span(-.99, -.45, 3.37, 3.87, 1.06, 1.18, chr_, bevel=.03); k.beam((-.72, 3.42, 1.16), (-.72, 3.32, 1.96), .5, .1, chr_, up=(0, 1, 0)); k.span(-.9, -.54, 3.45, 3.8, .69, 1.06, chr_, skip='td')
    k.prism([(-1.18, 4.18), (.42, 4.18), (.42, 4.76), (-1.18, 4.76)], 1.3, 1.62, chr_); k.span(-1.18, .42, 4.5, 4.86, .69, 1.35, chr_); k.beam((-.98, 4.34, 1.67), (-.46, 4.34, 1.67), .13, .1, chr_); k.span(-.94, -.5, 4.27, 4.29, 1.63, 1.72, turq)
    k.span(-1.2, -.42, 3.2, 3.24, .69, 1.9, turq); k.tube([(.66, 3.68, .69), (.66, 3.68, 1.52)], .025, 5, pole); k.box((.66, 3.68, 1.62), (.18, .14, .24), turq, bevel=.02)


@model('Bus_Wheel', cat='vehicle', lods=2)
def bwheel(k):
    """Axle along x, outer face at +x."""
    n = 20 if k.hi else 10
    with k.at(ry=90): k.lathe([(.3, -.26), (.47, -.26), (.52, -.21), (.52, .0), (.48, .05), (.33, .05), (.31, .02), (.3, -.06), (.16, -.02), (.15, .05), (.08, .07), (0, .07)], n, P.rubber, crease=40)
    with k.at(ry=90): k.lathe([(.325, .052), (.3, .055), (.285, -.045), (.165, -.012), (.155, .056), (.08, .076), (0, .078)], n, P.galv, crease=35)
    if k.hi: [k.cyl((.0, .235 * math.cos(a), .235 * math.sin(a)), (.012, .235 * math.cos(a), .235 * math.sin(a)), .035, .03, 5, chr_, caps='b') for a in [math.tau * i / 8 for i in range(8)]]


@model('Street_SimitTable', cat='street')
def stable(k):
    """Side table of the simit seller: barrel table with teapot, glasses and a small stack of simit."""
    k.lathe([(.17, 0), (.21, .12), (.225, .42), (.21, .74), (.18, .86), (0, .86)], 14 if k.hi else 8, P.wood); [k.lathe_at(0, 0, z, [(r, 0), (r + .012, .005), (r + .012, .045), (r, .05)], 14 if k.hi else 8, P.dark) for z, r in ((.1, .207), (.66, .216))]
    k.lathe_at(0, 0, .86, [(.27, 0), (.29, .015), (.29, .04), (0, .04)], 14 if k.hi else 8, P.wood_d)
    k.lathe_at(-.08, -.05, .9, [(.06, 0), (.085, .03), (.08, .09), (.045, .12), (.05, .13), (.02, .16), (.015, .18), (0, .185)], 10, P.chrome)
    if k.hi:
        k.tube([(-.01, -.05, .95), (.06, -.05, 1.0), (.08, -.05, 1.03)], .01, 4, P.chrome); k.tube([(-.15, -.05, .93), (-.2, -.05, .97), (-.16, -.05, 1.02)], .008, 4, P.dark)
        for i, (x, y) in enumerate(((.09, .1), (.16, .02), (.02, .15))): glass(k, x, y, .9)


def glass(k, x, y, z): k.lathe_at(x, y, z, [(.05, 0), (.05, .008), (.02, .01)], 8, P.white); k.lathe_at(x, y, z + .008, [(.024, 0), (.018, .035), (.028, .075), (.022, .072), (0, .068)], 8, Mat(PMETAL, '#9A3B1C'))


@model('Food_Simit', cat='prop', lods=1)
def simit(k):
    m, n = 12, 5; R, r = .062, .02; c = (Mat(WOOD, '#B06A2C'), Mat(WOOD, '#8F4F1E'))
    V = [[((R + r * math.cos(math.tau * j / n)) * math.cos(math.tau * i / m), (R + r * math.cos(math.tau * j / n)) * math.sin(math.tau * i / m), .02 + r * .9 * math.sin(math.tau * j / n) + .003 * (i % 2)) for j in range(n)] for i in range(m)]
    for i in range(m):
        for j in range(n): k.face([V[i][j], V[(i + 1) % m][j], V[(i + 1) % m][(j + 1) % n], V[i][(j + 1) % n]], c[i % 2])


@model('Food_Tea', cat='prop', lods=1)
def tea(k): glass(k, 0, 0, 0)


@model('Food_Ayran', cat='prop', lods=1)
def ayran(k): k.lathe([(.03, 0), (.04, .12), (.043, .125), (.0, .127)], 9, P.white); k.lathe([(.0345, .045), (.0385, .095)], 9, P.blue)


@model('Food_Cheese', cat='prop', lods=2, ao=0.35)
def cheese(k):
    """Artisan Turkish breakfast cheese board: chamfered walnut paddle, aged golden kaşar wedge with rind,
    two creamy beyaz peynir slabs, black Gemlik olives, cherry tomato halves, parsley sprig & cheese knife."""
    kasar = Mat(PAINT, '#EBC454')
    rind  = Mat(PAINT, '#C48B2B')
    eye_m = Mat(PAINT, '#C69934')
    feta  = Mat(PAINT, '#F5F2E8')
    olive = Mat(PAINT, '#1C1B22')
    tom   = Mat(PAINT, '#CC3228')
    herb  = Mat(LEAF,  '#3F7E34')
    board = Mat(WOOD,  '#6E4628')

    # Chamfered walnut serving board + paddle grip handle (z = 0 .. 0.012 m)
    k.span(-.074, .074, -.054, .054, 0, .011, board, bevel=.004 if k.hi else 0)
    k.span(.070, .106, -.016, .016, .001, .010, board.dark(.92), bevel=.003 if k.hi else 0)

    # Sculpted golden aged kaşar wedge with curved outer waxed rind (arc-extruded pie slice!)
    n_arc = 7 if k.hi else 4
    ox, oy = -.052, -.036
    rad = .074
    a0, a1 = 0.06, 0.96
    arc_pts = [(ox + rad * math.cos(a0 + (a1 - a0) * i / n_arc), oy + rad * math.sin(a0 + (a1 - a0) * i / n_arc)) for i in range(n_arc + 1)]
    poly = [(ox, oy)] + arc_pts
    z0, z1 = .011, .052
    # Bottom, top, cut faces & curved waxed rind back
    k.face([(*p, z1) for p in poly], kasar)
    k.face([(*p, z0) for p in poly][::-1], kasar.dark(.85))
    for i in range(len(poly)):
        a, b = poly[i], poly[(i + 1) % len(poly)]
        is_rind = (1 <= i <= n_arc)
        k.face([(*a, z0), (*b, z0), (*b, z1), (*a, z1)], rind if is_rind else kasar.dark(.96))
    # Subtle golden rind top trim rim & cheese dimples on LOD0
    if k.hi:
        for ex, ey, ez, er in ((-.022, -.026, .034, .006), (-.004, -.020, .025, .005), (-.032, -.004, .038, .0055), (-.018, .008, .051, .005)):
            k.blob((ex, ey, ez), er, eye_m, 1, 0, seed=int(abs(ex * 900)))

    # Two stacked creamy beyaz peynir (Turkish white feta) blocks beside the kaşar wedge
    with k.at(.032, .016, .011, -12):
        k.box((0, 0, .012), (.046, .034, .024), feta, bevel=.003 if k.hi else 0)
    with k.at(.022, .024, .034, 6):
        k.box((0, 0, .009), (.038, .028, .018), feta.dark(.97), bevel=.0025 if k.hi else 0)

    # Garnishes: glossy black Gemlik olives, cherry tomatoes, parsley sprig & cheese knife
    for i, (gx, gy) in enumerate(((.044, -.024), (.056, -.010), (.030, -.032))):
        k.blob((gx, gy, .019), (.009, .011, .008), olive, 1, 0, seed=i + 1)
    if k.hi:
        for i, (tx, ty) in enumerate(((-.054, .028), (-.036, .036))):
            k.blob((tx, ty, .021), (.012, .012, .010), tom, 1, 0, seed=i + 10)
        for i, (lx, ly, rz) in enumerate(((.004, .034, 20), (-.008, .038, -35), (.014, .040, 55))):
            with k.at(lx, ly, .014, rz):
                k.box((0, 0, .003), (.016, .010, .004), herb, bevel=.002)
        # Sleek brushed-chrome cheese knife with wooden handle resting along the front edge
        with k.at(.015, -.044, .013, 4):
            k.box((-.022, 0, .002), (.052, .011, .0025), P.chrome)
            k.box((.022, 0, .004), (.036, .009, .008), P.wood, bevel=.003)


@model('Street_BuskSet', cat='street')
def busk(k):
    """Rug, stool, tip hat, baglama and microphone stand (same spots as the old primitives)."""
    rug, cream = Mat(FABRIC, '#8E2A33'), Mat(FABRIC, '#D9C39A'); k.span(-.9, .9, -.3, .9, 0, .015, rug); [k.span(-a, a, .3 - b, .3 + b, .015, .017 + i * .001, m, skip='d') for i, (a, b, m) in enumerate(((.8, .5, cream), (.74, .44, rug), (.3, .2, cream), (.24, .15, rug)))]
    if k.hi: [k.span(s * .9 - .03, s * .9 + .03, y, y + .03, 0, .01, cream, skip='d') for s in (-1, 1) for y in [-.28 + .12 * i for i in range(10)]]
    k.lathe_at(0, 0, .44, [(.19, 0), (.21, .02), (.21, .05), (.17, .07), (0, .07)], 12, seat); [k.beam((.09 * math.cos(a), .09 * math.sin(a), .45), (.19 * math.cos(a), .19 * math.sin(a), .0), .035, .035, P.wood_d) for a in (.8, 2.37, 3.94, 5.5)]
    k.lathe_at(.55, .75, .015, [(.11, .14), (.1, .13), (.1, .02), (.0, .015)], 12, P.dark); k.lathe_at(.55, .75, .015, [(.1, 0), (.12, .1), (.125, .13), (.19, .14), (.185, .15), (.11, .14)], 12, chr_); k.lathe_at(.55, .75, .135, [(.127, 0), (.127, .03)], 12, rug)
    if k.hi: [k.cyl((.55 + x, .75 + y, .035), (.55 + x, .75 + y, .05), .025, .025, 7, P.gold) for x, y in ((.03, .02), (-.04, .03), (0, -.04))]
    with k.at(-.42, .05, .34, ry=-18): k.blob((0, 0, 0), (.14, .09, .19), Mat(WOOD, '#8C5426'), 2, 0, seed=1); k.face([(-.1, .083, -.1), (.1, .083, -.1), (.1, .083, .1), (-.1, .083, .1)][::-1], Mat(WOOD, '#D2A366')); k.beam((0, .04, .14), (0, .02, .82), .035, .03, P.wood_d); k.beam((0, .02, .8), (0, -.03, .93), .05, .025, P.wood_d); [k.beam((s * .025, .0, .86 + i * .03), (s * .055, .0, .86 + i * .03), .01, .01, P.white) for s in (-1, 1) for i in range(2)]
    k.lathe_at(.8, -.2, 0, [(.15, 0), (.15, .02), (.03, .035), (0, .035)], 12, chr_); k.tube([(.8, -.2, .03), (.8, -.2, 1.16)], .013, 5, P.chrome); k.beam((.8, -.2, 1.14), (.68, -.06, 1.24), .025, .025, chr_); k.cyl((.68, -.06, 1.24), (.6, .03, 1.27), .02, .034, 8, P.galv)


@model('Bus_Door', cat='vehicle', lods=1)
def bdoor(k):
    """Double folding door frame, 1.28 long (y) and 2.18 high, centred on the origin; the glass is a separate part."""
    for a, b in ((-.64, -.02), (.02, .64)):
        for y in (a + .035, b - .035): k.span(-.035, .035, y - .035, y + .035, -1.09, 1.09, chr_)
        for z in (-1.045, 1.045): k.span(-.035, .035, a, b, z - .045, z + .045, chr_)
        k.span(-.03, .03, a + .06, b - .06, -1.0, -.66, yel)
        y = b - .12 if a < 0 else a + .12; k.tube([(.03, y, -.35), (.07, y, -.3), (.07, y, .3), (.03, y, .35)], .014, 4, pole)
    k.span(-.012, .012, -.02, .02, -1.09, 1.09, P.rubber)


@model('Bus_Steer', cat='vehicle', lods=1)
def bsteer(k):
    pts = [(.23 * math.cos(math.tau * i / 16), .23 * math.sin(math.tau * i / 16), 0) for i in range(17)]; k.tube(pts, .018, 5, P.rubber, caps=False)
    k.lathe_at(0, 0, -.05, [(.08, 0), (.08, .05), (0, .065)], 10, chr_); [k.beam((0, 0, -.02), (.22 * math.cos(a), .22 * math.sin(a), 0), .045, .018, P.galv) for a in (0, math.pi, -math.pi / 2)]; k.cyl((0, 0, -.4), (0, 0, -.04), .03, .03, 6, chr_)
