"""Hz. Osman mosque (shell you walk into, its furnishing, the ablution fountain) and Aydos castle.
Sizes follow the colliders of OurWorldPrototypeSetup.Kuzeyyaka.cs and KuzeyyakaDistrictsBuilder.cs: x / y here are local x / z there."""
import math
from mathutils import Vector
from wk import *
from landmarks import TAU, ring, arch_win, lead, lime, lime2, marble, gild
from street import card
rose = Mat(STONE, '#B98A74'); plaster = Mat(PLASTER, '#EFE8DA'); navy = Mat(PAINT, '#1F4468'); turq = Mat(PAINT, '#3C8C93'); coral = Mat(PAINT, '#A5402F'); cream = Mat(PAINT, '#EDE3CC'); green = Mat(PAINT, '#1F5A40'); gold = Mat(PAINT, '#C49A44'); walnut = Mat(WOOD, '#5E3D27'); walnut_l = Mat(WOOD, '#7E5535'); water = Mat(PAINT, '#5E98A2'); lamp = Mat(EMIT, '#FFE2A8'); brassm = Mat(METAL, '#B98E3E')


def pointed(r, rise, n):
    """Half-width r, crown height rise: (x, z) from +r over the crown to -r."""
    R = (r * r + rise * rise) / (2 * r); c = R - r; top = math.atan2(rise, c); h = max(1, n // 2); a = [(R * math.cos(top * i / h) - c, R * math.sin(top * i / h)) for i in range(h + 1)]; a[-1] = (0, rise)
    return a + [(-x, z) for x, z in a[-2::-1]]


def arcade(k, x, r, zs, rise, z1, t, mat, n=10, x0=None, x1=None, stripe=None, ends=False):
    """Wall strip with one pointed arch cut out of its foot: centre x, half-width r, springing zs, top z1, thickness t around y 0."""
    n = n if k.hi else 4; A = [(x + a, zs + b) for a, b in pointed(r, rise, n)]; h = t / 2; a0 = x - r if x0 is None else x0; b0 = x + r if x1 is None else x1
    for i in range(len(A) - 1):
        (xa, za), (xb, zb) = A[i], A[i + 1]; m = stripe if stripe and i % 2 else mat; w = .30 if stripe else 0
        for y, f in ((h, 0), (-h, 1)):
            q = [(xa, y, za), (xa, y, z1), (xb, y, z1), (xb, y, zb)]; k.face(q[::-1] if not f else q, mat)
            if stripe and k.hi:
                ca = Vector((xa - x, 0, za - zs)).normalized() if abs(xa - x) > .01 else Vector((0, 0, 1)); cb = Vector((xb - x, 0, zb - zs)).normalized() if abs(xb - x) > .01 else Vector((0, 0, 1)); e = -.012 if f else .012; q = [Vector((xa, y + e, za)), Vector((xa, y + e, za)) + ca * w, Vector((xb, y + e, zb)) + cb * w, Vector((xb, y + e, zb))]; k.face(q[::-1] if not f else q, m)
        k.face([(xa, -h, za), (xa, h, za), (xb, h, zb), (xb, -h, zb)][::-1], (m if stripe else mat).dark(.92))
    for a, b in ((a0, x - r), (x + r, b0)):
        if b - a > .005: k.span(a, b, -h, h, zs, z1, mat, skip='' if ends else 't')


def column(k, x, y, z0, z1, r, mat=marble, cap=None):
    """Column with base and a stalactite capital whose square abacus ends at z1."""
    c = cap or mat; n = 14 if k.hi else 7; H = r * 2.4; k.box((x, y, z0 + r * .25), (r * 3.0, r * 3.0, r * .5), c, bevel=.012); k.lathe_at(x, y, z0 + r * .5, [(r * 1.4, 0), (r * 1.42, r * .25), (r * 1.1, r * .5), (r * 1.18, r * .7), (r, r * .9)], n, brassm if cap is None else c, crease=40)
    k.lathe_at(x, y, 0, [(r, z0 + r * 1.4), (r * .90, z1 - H)], n, mat); k.lathe_at(x, y, z1 - H, [(r * 1.05, -.02), (r * 1.05, .04)], n, brassm, crease=20)
    if k.hi:
        for i in range(3): q = .95 + .28 * i; z = z1 - H + .04 + (H - .14) * i / 3; k.lathe_at(x, y, z, [(r * q, 0), (r * (q + .30), (H - .14) / 3)], 8, c.dark(1 - .05 * (i % 2)), smooth=False, start=math.pi / 8 * (i % 2)); k.lathe_at(x, y, z, [(r * (q + .30), (H - .14) / 3), (0, (H - .14) / 3)], 8, c, smooth=False, start=math.pi / 8 * (i % 2))
    else: k.lathe_at(x, y, z1 - H + .04, [(r * .95, 0), (r * 1.7, H - .14)], 8, c)
    k.box((x, y, z1 - .05), (r * 3.5, r * 3.5, .10), c)


def leaded(k, r, h, z, n, seams=True, fin=True):
    """Lead dome with rolled seams and overlapping courses, gilded finial (alem) on top."""
    st = (9 if r > 4 else 5) if k.hi else 4; P = [(r * math.cos(t), z + h * math.sin(t)) for t in [math.pi / 2 * i / st for i in range(st)]] + [(0, z + h)]; k.lathe([(r * 1.05, z - .10), (r * 1.06, z)] + P, n, lead, crease=40)
    if seams and k.hi:
        m = n; w = .030 * r ** .5
        for i, a, x, y, rz in ring(k, m, 1):
            q = [((r + .03) * math.cos(t), z + (h + .03) * math.sin(t)) for t in [math.pi / 2 * j / st for j in range(st)]]
            with k.at(0, 0, 0, rz):
                for (r0, z0), (r1, z1) in zip(q, q[1:]): f = max(.35, r1 / r); g = max(.35, r0 / r); k.face([(w * g, r0, z0), (-w * g, r0, z0), (-w * f, r1, z1), (w * f, r1, z1)], lead.dark(1.22))
    if fin: k.lathe_at(0, 0, z + h - .04, [(r * .045 + .03, 0), (r * .04 + .02, r * .07), (r * .06 + .05, r * .12 + .06), (r * .02 + .02, r * .17 + .12), (r * .035 + .03, r * .21 + .18), (.012, r * .25 + .24), (.012, r * .25 + .44)], 10 if k.hi else 5, gild); crescent(k, 0, 0, z + h + r * .25 + .40, .06 + r * .022)


def crescent(k, x, y, z, r):
    n = 10 if k.hi else 5
    with k.at(x, y, z + r):
        a = [math.radians(-250 + 320 * i / n) + math.radians(20) for i in range(n + 1)]; o = [(r * math.cos(t), r * math.sin(t)) for t in a]; i_ = [(r * .72 * math.cos(t), r * .72 * math.sin(t) + r * .22) for t in a]
        for s in (-1, 1):
            for j in range(n): q = [(o[j][0], s * r * .12, o[j][1]), (o[j + 1][0], s * r * .12, o[j + 1][1]), (i_[j + 1][0], s * r * .12, i_[j + 1][1]), (i_[j][0], s * r * .12, i_[j][1])]; k.face(q[::-1] if s > 0 else q, gild); 
        for j in range(n): k.face([(o[j][0], -r * .12, o[j][1]), (o[j][0], r * .12, o[j][1]), (o[j + 1][0], r * .12, o[j + 1][1]), (o[j + 1][0], -r * .12, o[j + 1][1])][::-1], gild)


def grille(k, u, z, w, h, y=0):
    """Lower mosque window: marble case, iron bars with knots, pointed relieving arch above."""
    k.face([(u + w / 2, y + .02, z), (u - w / 2, y + .02, z), (u - w / 2, y + .02, z + h), (u + w / 2, y + .02, z + h)], P.glass); b = .15
    for a, c, d, e in ((u - w / 2 - b, u - w / 2, z - b, z + h + b), (u + w / 2, u + w / 2 + b, z - b, z + h + b), (u - w / 2, u + w / 2, z + h, z + h + b), (u - w / 2, u + w / 2, z - b, z)): k.span(a, c, y - .01, y + .13, d, e, marble, skip='b')
    if k.hi:
        for i in range(1, 5): k.beam((u - w / 2 + w * i / 5, y + .07, z), (u - w / 2 + w * i / 5, y + .07, z + h), .022, .022, P.iron, caps=False)
        for i in range(1, 7): k.beam((u - w / 2, y + .07, z + h * i / 7), (u + w / 2, y + .07, z + h * i / 7), .022, .022, P.iron, caps=False)
    A = pointed(w / 2 + b, .55, 8 if k.hi else 4); k.face([(u + a, y + .03, z + h + b + .06 + c) for a, c in A], turq if k.hi else lime2)
    for (a, c), (d, e) in zip(A, A[1:]): k.beam((u + a, y + .05, z + h + b + .06 + c), (u + d, y + .05, z + h + b + .06 + e), .10, .10, lime2, caps=False, up=(0, 1, 0))


def stained(k, u, z, w, h, y=0, lit=0):
    """Round-headed upper window. Inside: coloured lights in a plaster tracery."""
    with k.at(u, y, z): arch_win(k, w, h, 0, marble if not lit else cream, Mat(WINDOW, '#2E4C60') if not lit else Mat(EMIT, '#8FB4BF'), depth=.10, n=8, sill=not lit)
    if lit and k.hi:
        c = ('#C2473A', '#D9A83E', '#3E7FA8', '#4E9A6B')
        for i in range(3):
            for j in range(int((h - w / 2) / .34)): card(k, u + (i - 1) * w * .30, y + .055, z + .20 + j * .34, w * .22, .24, Mat(EMIT, c[(i + j * 2) % 4]))
        with k.at(u, y + .055, z + h - w / 2): k.face([(w * .30 * math.cos(TAU * i / 8), 0, w * .30 * math.sin(TAU * i / 8)) for i in range(8)][::-1], Mat(EMIT, c[0]))


def minaret(k, x, y):
    n = 16 if k.hi else 8; r = .86
    with k.at(x, y, 0):
        k.span(-1.24, 1.24, -1.24, 1.24, 0, .5, lime2, bevel=.03, skip='d'); k.span(-1.17, 1.17, -1.17, 1.17, .5, 4.3, lime, skip='d'); k.span(-1.24, 1.24, -1.24, 1.24, 4.3, 4.52, lime2, bevel=.03)
        for s in 'fblr':
            with k.side(s, 2.34, 2.34)[0]: A = pointed(.62, .7, 8 if k.hi else 4); k.face([(.62, .015, 1.0)] + [(a, .015, 3.0 + c) for a, c in A] + [(-.62, .015, 1.0)], lime.dark(.90)); [k.beam((a, .02, 3.0 + c), (d, .02, 3.0 + e), .07, .07, lime2, caps=False, up=(0, 1, 0)) for (a, c), (d, e) in zip(A, A[1:])] if k.hi else None
        B = [(math.sqrt(2) * 1.17 * .98, 4.5)] ; k.lathe([(1.50, 4.5), (1.02, 6.0), (1.04, 6.02), (1.04, 6.22), (r + .06, 6.34)], 8, lime, smooth=False, start=math.pi / 8)
        def shaft(r0, z0, z1): k.lathe([(r0, z0), (r0 * .97, z1)], n, lime, smooth=False); [k.cyl((r0 * 1.0 * math.cos(a), r0 * 1.0 * math.sin(a), z0), (r0 * .97 * math.cos(a), r0 * .97 * math.sin(a), z1), .045, .043, 4, lime2, caps='') for a in [TAU * i / n for i in range(n)]] if k.hi else None
        shaft(r, 6.3, 12.6); shaft(r * .93, 14.2, 17.4); shaft(r * .86, 19.0, 21.9)
        for z, q in ((13.4, 1.0), (18.2, .93)):   # gallery: four rings of stalactites, pierced marble balustrade
            c = r * q; k.lathe([(c + .06, z - .92), (c + .06, z - .80)], n, lime2, crease=20)
            for i in range(4 if k.hi else 1): st = 4 if k.hi else 1; a, b = c + .04 + .56 * i / st, c + .04 + .56 * (i + 1) / st; k.lathe([(a, z - .80 + .74 * i / st), (b - .03, z - .80 + .74 * (i + .8) / st), (b, z - .80 + .74 * (i + 1) / st)], n, lime.dark(.97 - .07 * (i % 2)), smooth=False, start=(i % 2) * math.pi / n)
            R = c + .64; k.lathe([(c + .60, z - .06), (R, z - .06), (R, z + .06), (c, z + .06)], n, lime2, crease=20); k.lathe([(R - .06, z + .06), (R - .06, z + .90), (R + .0, z + .92), (R + .0, z + 1.0), (R - .14, z + 1.0), (R - .14, z + .06)], n, marble, crease=20)
            if k.hi:
                for i, a, px, py, rz in ring(k, n, (R - .055) * math.cos(math.pi / n), math.pi / n):
                    with k.at(px, py, z + .48, rz): w = (R - .06) * math.sin(math.pi / n) * .62; k.face([(w * math.cos(TAU * j / 6), .004, .27 * math.sin(TAU * j / 6)) for j in range(6)][::-1], lime2.dark(.55))
            with k.at(0, c * .97 + .012, z + .06): card(k, 0, 0, .85, .55, 1.6, walnut)
            for i in range(8 if k.hi else 0): a = TAU * i / 8; k.lathe_at((R - .07) * math.cos(a), (R - .07) * math.sin(a), z + 1.0, [(.03, 0), (.055, .06), (0, .12)], 4, lamp)
        k.lathe([(.80, 21.9), (.96, 22.02), (.96, 22.14)], n, lime2, crease=20); k.lathe([(1.0, 22.10), (.98, 22.2), (.52, 24.3), (.10, 26.3), (0, 26.35)], n, lead, crease=60); k.lathe_at(0, 0, 26.2, [(.05, 0), (.13, .16), (.05, .32), (.09, .46), (.03, .58), (.025, .95)], 8 if k.hi else 5, gild); crescent(k, 0, 0, 27.08, .20)


@model('Sultanbeyli_HzOsmanCamii', cat='landmark', ao=3)
def camii(k):
    """Single-dome mosque: walls 16 x 16 x 6.6 (inner face at 7.55), open portal 3.2 x 3.6 at +y, three-bay portico, two minarets."""
    H, W = 6.6, 16.0; door = [(-1.6, 1.6, .0, 3.6)]
    k.face([(-7.6, -7.6, .14), (7.6, -7.6, .14), (7.6, 7.6, .14), (-7.6, 7.6, .14)], marble); k.face([(-1.6, 7.5, .14), (1.6, 7.5, .14), (1.6, 8.0, .14), (-1.6, 8.0, .14)], marble)
    for s in 'fblr':
        ctx, L = k.side(s, W, W); f = s == 'f'
        with ctx:
            k.wall(-8, 8, 0, H, lime, holes=door if f else (), reveal=.45, rmat=marble)
            if f and not k.hi: k.face([(1.6, .02, .1), (-1.6, .02, .1), (-1.6, .02, 3.6), (1.6, .02, 3.6)], P.dark)
            for a, b in ((-8.12, -1.95), (1.95, 8.12)) if f else ((-8.12, 8.12),): k.span(a, b, -.02, .12, 0, .75, lime2, skip='bd'); k.span(a, b, -.02, .16, .75, .85, marble, skip='b')
            k.span(-8.06, 8.06, -.02, .07, 3.72, 3.86, lime2, skip='b') if not f else None; k.span(-8.18, 8.18, -.02, .18, H - .42, H - .30, lime2, skip='b'); k.span(-8.30, 8.30, -.02, .30, H - .30, H, marble, skip='b')
            if k.hi:   # stalactite cornice
                for i in range(40): u = -7.9 + i * 15.8 / 39; k.span(u - .11, u + .11, 0, .22, H - .52, H - .40, lime2, skip='bt')
            us = (-5.3, 5.3) if f else (-5.0, 0, 5.0)
            for u in us: grille(k, u, 1.35, 1.15, 1.75)
            if not f: [stained(k, u, 4.25, .80, 1.55) for u in (-5.6, -2.8, 0, 2.8, 5.6)]
            else: [stained(k, u, 4.2, .1, .1) for u in ()]
            for u in (-7.75, 7.75): k.span(u - .33, u + .33, -.02, .13, .85, H - .42, lime2, skip='bdt')
            if f:   # portal: marble case, joggled voussoirs, stalactite hood, name board
                for q in (-1, 1): a, b = sorted((q * 1.6, q * 2.15)); k.span(a, b, -.02, .22, 0, 3.6, marble, skip='bd'); k.span(*sorted((q * 1.98, q * 2.12)), .20, .27, .3, 5.0, gold, skip='b')
                k.span(-2.35, 2.35, -.02, .24, 3.6, 5.25, marble, skip='b'); k.span(-2.48, 2.48, -.02, .32, 5.25, 5.38, lime2, skip='b')
                m = 13
                for i in range(m): u = -1.6 + 3.2 * (i + .5) / m; k.span(u - .118, u + .118, .23, .25, 3.62, 4.02, rose if i % 2 else marble, skip='b')
                k.span(-1.98, 1.98, .235, .262, 4.12, 4.80, gold, skip='b'); k.span(-1.92, 1.92, .25, .285, 4.18, 4.74, cream, skip='b') if False else k.span(-1.92, 1.92, .24, .268, 4.18, 4.74, cream, skip='b')
        # inner face of the same wall
        ctx, L = k.side(s, W, W)
        with ctx:
            with k.at(0, -.45, 0, 180):
                k.wall(-7.55, 7.55, .14, 6.56, plaster, holes=door if f else (), reveal=0)
                if f and not k.hi: k.face([(1.6, .01, .14), (-1.6, .01, .14), (-1.6, .01, 3.6), (1.6, .01, 3.6)], P.dark)
                run = ((-7.55, -1.75), (1.75, 7.55)) if f else ((-7.55, 7.55),)
                for a, b in run:   # tiled dado: white ground, blue sprays, turquoise border
                    k.span(a, b, 0, .035, .14, .34, marble, skip='bd'); k.face([(b, .012, .34), (a, .012, .34), (a, .012, 1.12), (b, .012, 1.12)], cream); k.span(a, b, 0, .03, 1.12, 1.24, turq, skip='b'); k.span(a, b, 0, .03, .34, .42, navy, skip='b')
                    m = int((b - a) / .56)
                    for i in range(m if k.hi else 0):
                        u = a + (b - a) * (i + .5) / m; k.face([(u + .15 * math.cos(TAU * j / 8), .020, .77 + .19 * math.sin(TAU * j / 8)) for j in range(8)][::-1], navy); k.face([(u + .075 * math.cos(TAU * j / 6), .026, .77 + .095 * math.sin(TAU * j / 6)) for j in range(6)][::-1], coral)
                        for q in (-1, 1): c = u + q * .27; k.face([(c + .06, .020, .77), (c, .020, .60), (c - .06, .020, .77), (c, .020, .94)], turq)
                for u in us:
                    if not (s == 'b' and u == 0): grille_in(k, -u, 1.45, 1.05, 1.60)   # the mihrab stands there
                for u in (-5.6, -2.8, 0, 2.8, 5.6) if not f else (-5.6, -2.8, 2.8, 5.6): stained(k, u, 4.2, .80, 1.55, .0, 1)
                k.span(-7.55, 7.55, 0, .03, 3.72, 4.02, green, skip='b'); [k.span(-7.55, 7.55, 0, .04, z, z + .035, gold, skip='b') for z in (3.68, 4.02)]
                if k.hi: script(k, -7.2, 7.2, 3.87, .034, gold)
                k.span(-7.55, 7.55, 0, .16, 6.22, 6.56, cream, skip='bt'); k.span(-7.55, 7.55, .10, .19, 6.22, 6.28, gold, skip='b')
    if k.hi:   # leaves of the open door
        for q in (-1, 1): a, b = sorted((q * 1.62, q * 1.70)); k.span(a, b, 6.05, 7.52, .17, 3.55, walnut, bevel=.01); [k.span(*sorted((q * 1.60, q * 1.62)), 6.20, 7.37, z, z + .9, walnut_l, skip='r' if q > 0 else 'l') for z in (.4, 1.45, 2.5)]
    # ceiling with its circular opening, four columns and arches below the drum
    n = 32 if k.hi else 16; R = 5.2; C = [(math.cos(TAU * i / n), math.sin(TAU * i / n)) for i in range(n)]
    for i in range(n):
        a, b = C[i], C[(i + 1) % n]; e = lambda c: (c[0] * 7.55 / max(abs(c[0]), abs(c[1])), c[1] * 7.55 / max(abs(c[0]), abs(c[1]))); k.face([(a[0] * R, a[1] * R, 6.55), (b[0] * R, b[1] * R, 6.55), (*e(b), 6.55), (*e(a), 6.55)], plaster)
    for x in (-1, 1):
        for y in (-1, 1):
            column(k, x * 3.8, y * 3.8, .16, 4.9, .27, marble); k.box((x * 3.8, y * 3.8, 5.72), (.62, .62, 1.66), plaster); k.lathe_at(x * 6.15, y * 6.15, 6.50, [(0, 0), (.86, 0)], 20 if k.hi else 8, green) if False else k.lathe_at(x * 6.15, y * 6.15, 6.50, [(0, .0), (.80, .0), (.92, .05)][::1], 20 if k.hi else 8, green)
    for rz in (0, 90, 180, 270):
        with k.at(0, 0, 0, rz):
            with k.at(0, 3.8, 0): arcade(k, 0, 3.49, 4.9, 1.45, 6.55, .56, plaster, 14, stripe=coral if k.hi else None)
    B = 8.35; D = [(math.cos(t), math.sin(t)) for t in [math.pi / 2 * i / 10 for i in range(10)]]; h = 4.35; pal = [coral, cream, plaster, plaster, plaster, cream, turq, navy, gold]
    prof = [(0, B + h, navy), (.55, B + h - .025, gold), (.62, B + h - .03, navy), (1.35, B + h - .15, coral), (1.45, B + h - .17, cream)] + [(R * c, B + h * s, m) for (c, s), m in zip(D[:9][::-1], [plaster, plaster, plaster, plaster, plaster, cream, turq, coral, navy])] + [(R, B - .02, gold), (R - .06, B - .06, cream), (R - .06, B - .22, gold), (R, B - .26, plaster), (R, 6.86, gold), (R, 6.80, green), (R, 6.55, plaster)]
    k.lathe(prof, n, plaster, crease=50)
    for i, a, x, y, rz in ring(k, 16 if k.hi else 8, R * math.cos(math.pi / n) - .01, math.pi / n if k.hi else math.pi / n):
        with k.at(x, y, 7.0, rz + 180): stained(k, 0, 0, .62, 1.05, .0, 1 if k.hi else 0)
    for i, a, x, y, rz in ring(k, 16 if k.hi else 0, 1):   # painted sprays climbing the dome
        with k.at(0, 0, 0, rz):
            for t, w in ((.42, .34), (.66, .26), (.88, .18)): c, s = R * math.cos(t) - .03, B + h * math.sin(t) - .02; ty, tz = -R * math.sin(t), h * math.cos(t); L = math.hypot(ty, tz); ty, tz = ty / L, tz / L; k.face([(w * math.cos(TAU * j / 8), c + w * 1.35 * math.sin(TAU * j / 8) * ty, s + w * 1.35 * math.sin(TAU * j / 8) * tz) for j in range(8)], (navy, coral, turq)[i % 3 if t < .6 else (i + 1) % 3])
    # roof, drum and dome
    k.span(-8.12, 8.12, -8.12, 8.12, H, H + .22, lead, skip='d'); N = 32 if k.hi else 16; k.lathe([(6.35, H + .2), (6.35, H + .5), (6.02, H + .62), (6.02, 8.35), (6.22, 8.42), (6.22, 8.56), (5.95, 8.62)], N, lime, crease=30)
    for i, a, x, y, rz in ring(k, 16, 6.02 * math.cos(math.pi / N), math.pi / 16):
        with k.at(x, y, 7.28, rz): arch_win(k, .72, .98, 0, marble, Mat(WINDOW, '#2E4C60'), .10, 6, sill=False)
        if k.hi:
            with k.at(0, 0, 0, rz + 11.25): k.span(-.17, .17, 5.9, 6.22, H + .55, 8.36, lime2, bevel=.01, skip='db'); k.lathe_at(0, 6.08, 8.56, [(.20, 0), (.16, .14), (0, .32)], 6, lead)
    leaded(k, 5.95, 4.75, 8.62, N)
    for x in (-1, 1):
        for y in (-1, 1):
            with k.at(x * 6.75, y * 6.75, H + .2): k.lathe([(.98, 0), (.98, .75), (1.06, .80), (1.06, .90)], 8, lime, smooth=False, start=math.pi / 8); leaded(k, .98, .92, .90, 16 if k.hi else 8, seams=False)
    # portico
    y0 = 10.25; k.span(-7.1, 7.1, 8.0, 10.75, 0, .14, marble, bevel=.02, skip='d'); k.span(-3.0, 3.0, 10.7, 11.15, 0, .07, marble, skip='d'); zt = 4.95
    for x in (-6.2, -2.2, 2.2, 6.2):
        column(k, x, y0, .14, 3.35, .20, marble)
        with k.at(x, 9.13, 0, 90): arcade(k, 0, .92, 3.35, .95, zt, .34, lime, 8, stripe=rose)
        k.span(x - .20, x + .20, y0 - .20, y0 + .20, 3.35, zt, lime, skip='dt'); k.span(x - .2, x + .2, 8.0, 8.22, 2.9, zt, lime, skip='bt')
        if k.hi: k.beam((x, 8.2, 3.42), (x, y0, 3.42), .035, .035, P.iron, caps=False)
    for x, r in ((-4.2, 1.8), (0, 2.0), (4.2, 1.8)):
        with k.at(x, y0, 0): arcade(k, 0, r, 3.35, 1.30, zt, .40, lime, 12, stripe=rose); k.beam((-r, 0, 3.42), (r, 0, 3.42), .035, .035, P.iron, caps=False) if k.hi else None
        k.lathe_at(x, 9.13, 0, [(0, 5.75), (.6, 5.70), (1.05, 5.45), (1.22, 5.02), (1.22, zt)], 20 if k.hi else 8, plaster); q = 20 if k.hi else 8
        for i in range(q):
            a, b = [(math.cos(TAU * j / q), math.sin(TAU * j / q)) for j in (i, i + 1)]; hx = r + .0; e = lambda c: (max(-hx, min(hx, c[0] * 3)), max(-.93, min(.93, c[1] * 3))); k.face([(x + a[0] * 1.22 * min(1, 1), 9.13 + a[1] * .93, zt), (x + b[0] * 1.22, 9.13 + b[1] * .93, zt), (x + e(b)[0], 9.13 + e(b)[1], zt), (x + e(a)[0], 9.13 + e(a)[1], zt)], plaster)
        with k.at(x, 9.15, 0): k.lathe([(1.52, 5.4), (1.52, 5.72), (1.58, 5.78)], 8 if not k.hi else 16, lime, smooth=False); leaded(k, 1.48, 1.08, 5.82, 16 if k.hi else 8, seams=False)
    k.span(-6.62, 6.62, 8.0, 10.62, 5.12, 5.42, lead, skip='db'); k.span(-6.62, 6.62, 8.0, 10.58, zt, 5.14, lime2, skip='dtb')
    if k.hi: [k.span(-6.5 + i * .342, -6.5 + i * .342 + .19, 10.5, 10.66, 5.02, 5.14, marble, skip='bt') for i in range(38)]
    minaret(k, -9.25, 6.95); minaret(k, 9.25, 6.95)


def grille_in(k, u, z, w, h):
    """The lower windows from the inside: deep plaster case, daylight, wooden shutters folded back."""
    k.face([(u + w / 2, .02, z), (u - w / 2, .02, z), (u - w / 2, .02, z + h), (u + w / 2, .02, z + h)], Mat(EMIT, '#B9CDD0'))
    for a, c, d, e in ((u - w / 2 - .10, u - w / 2, z - .1, z + h + .1), (u + w / 2, u + w / 2 + .10, z - .1, z + h + .1), (u - w / 2, u + w / 2, z + h, z + h + .1), (u - w / 2, u + w / 2, z - .1, z)): k.span(a, c, 0, .07, d, e, walnut, skip='b')
    if k.hi: k.beam((u, .035, z), (u, .035, z + h), .05, .04, walnut_l, caps=False); [k.beam((u - w / 2, .035, z + h * i / 3), (u + w / 2, .035, z + h * i / 3), .035, .03, walnut_l, caps=False) for i in (1, 2)]; [k.box((u + s * (w / 2 + .32), .045, z + h / 2), (.42, .035, h), walnut_l, bevel=.006) for s in (-1, 1)]


def script(k, a, b, z, y, mat):
    """Gilded scroll of tendrils and leaves (ornament only, deliberately no lettering)."""
    n = max(2, round((b - a) / .30)); p = (b - a) / n; H = .055
    f = lambda pts: k.face([(u, y, w) for u, w in pts], mat)
    for i in range(n):
        s = 1 if i % 2 else -1; q = [(a + p * (i + j / 4), z + s * H * math.sin(math.pi * j / 4)) for j in range(5)]
        for (u0, w0), (u1, w1) in zip(q, q[1:]): f([(u1, w1 - .008), (u0, w0 - .008), (u0, w0 + .008), (u1, w1 + .008)])
        u = a + p * (i + .5); w = z - s * .020; f([(u + .055, w), (u, w - .028), (u - .055, w), (u, w + .028)]); u = a + p * i; f([(u + .016, z), (u, z - .10 * .6), (u - .016, z), (u, z + .10 * .6)])


@model('Mosque_InteriorProps', cat='interior', lods=3, ao=1.6)
def props(k):
    """Carpet, mihrab, minber, lectern, chandelier, shoe racks and reading stands inside the mosque."""
    g, g2 = Mat(FABRIC, '#1F5C46'), Mat(FABRIC, '#2A6E54'); line = Mat(FABRIC, '#C9A95C'); z = .175
    if k.far:
        k.face([(-7.5, -7.45, z), (7.5, -7.45, z), (7.5, 7.45, z), (-7.5, 7.45, z)], g)
        k.span(-1.45, 1.45, -7.52, -6.96, .16, 4.12, marble, skip='d')
        k.span(-5.24, -4.36, -7.25, -4.15, .16, 2.4, walnut, skip='d')
        k.lathe([(2.35, 4.0), (2.45, 4.12), (2.35, 4.12)], 10, brassm)
        return
    m = 11                                                                                     # carpet: prayer rows, each place with its own niche
    for j in range(m):
        y0, y1 = -7.45 + j * 14.9 / m, -7.45 + (j + 1) * 14.9 / m; k.face([(-7.5, y0, z), (7.5, y0, z), (7.5, y1, z), (-7.5, y1, z)], g if j % 2 else g2); k.face([(-7.5, y1 - .09, z + .002), (7.5, y1 - .09, z + .002), (7.5, y1 - .02, z + .002), (-7.5, y1 - .02, z + .002)], line)
        for i in range(20 if k.hi else 0):
            x = -7.5 + 15 * (i + .5) / 20; q = [(x - .27, y1 - .16), (x - .27, y0 + .55)] ; k.face([(x - .27, y1 - .16, z + .002), (x - .27, y0 + .42, z + .002), (x, y0 + .16, z + .002), (x + .27, y0 + .42, z + .002), (x + .27, y1 - .16, z + .002)], line); k.face([(x - .245, y1 - .185, z + .004), (x - .245, y0 + .43, z + .004), (x, y0 + .195, z + .004), (x + .245, y0 + .43, z + .004), (x + .245, y1 - .185, z + .004)], g2 if j % 2 else g)
    for a, b in (((-7.5, 7.45), (7.5, 7.45)),): k.face([(b[0], b[1], .14), (a[0], a[1], .14), (a[0], a[1], z), (b[0], b[1], z)], g)
    # mihrab
    with k.at(0, -7.52, .16):
        n = 12 if k.hi else 6; r = .72; zs = 2.0; A = pointed(r, .95, n); yb = .56
        with k.at(0, yb / 2, 0): arcade(k, 0, r, zs, .95, 3.95, yb, marble, n, x0=-1.45, x1=1.45)
        for s in (-1, 1): a, b = sorted((s * r, s * 1.45)); k.span(a, b, 0, yb, 0, zs, marble, skip='bdt'); k.lathe_at(s * (r + .13), yb + .02, 0, [(.10, 0), (.10, .10), (.065, .16), (.06, 1.85), (.10, 1.92), (.10, 2.02), (0, 2.02)], 10 if k.hi else 5, green); k.span(*sorted((s * 1.18, s * 1.40)), yb, yb + .03, .1, 3.8, turq, skip='b'); [k.span(*sorted((s * q, s * (q + .025))), yb, yb + .045, .1, 3.8, gold, skip='b') for q in (1.15, 1.40)]
        for i in range(n):   # curved niche with a radiating hood
            t0, t1 = math.pi * i / n, math.pi * (i + 1) / n; p = lambda t: (r * math.cos(t), yb - .50 * math.sin(t)); (xa, ya), (xb, yb2) = p(t0), p(t1); k.face([(xa, ya, 0), (xb, yb2, 0), (xb, yb2, zs), (xa, ya, zs)], navy if i % 2 else turq) ; tip = (0, yb - .06, zs + .95); mid = lambda t: (r * .62 * math.cos(t), yb - .34 * math.sin(t) - .03, zs + .62); k.face([(xa, ya, zs), (xb, yb2, zs), mid(t1), mid(t0)], cream if i % 2 else gold); k.face([mid(t0), mid(t1), tip], cream if i % 2 else turq)
        k.span(-.72, .72, .04, .56, .0, .02, marble, skip='d'); k.span(-1.55, 1.55, 0, yb + .10, 3.95, 4.12, marble, bevel=.02, skip='b'); k.span(-1.05, 1.05, yb, yb + .03, 3.20, 3.72, green, skip='b')
        if k.hi: script(k, -.95, .85, 3.46, yb + .035, gold); [k.face([(a, yb + .02, 4.12), (a - .24, yb + .02, 4.12), (a - .12, yb + .02, 4.46)], gold) for a in [1.5 - i * .25 for i in range(12)]]
        with k.at(0, .20, 4.12): k.lathe([(.32, 0), (.25, .16), (0, .30)], 12, marble)
        for s in (-1, 1): k.lathe_at(s * 1.75, .55, 0, [(.20, 0), (.20, .06), (.05, .14), (.04, .70), (.10, .80), (.10, .84), (.055, .86), (0, .87)], 12 if k.hi else 6, brassm if True else gild); k.lathe_at(s * 1.75, .55, .86, [(.052, 0), (.050, .70), (0, .72)], 10 if k.hi else 5, cream)
    # minber: stair with a side panel, gate and canopy, rising towards the mihrab wall
    x0, x1, ya, yb = -5.24, -4.36, -4.15, -7.25; st = 9; dz = .235
    for i in range(st): y1 = ya - i * .27; k.span(x0 + .06, x1 - .06, y1 - .27, y1, .16, .16 + dz * (i + 1), marble if i % 2 else marble.dark(.97), skip='dlrb'); k.span(x0 + .18, x1 - .18, y1 - .25, y1 - .005, .16 + dz * (i + 1), .172 + dz * (i + 1), Mat(FABRIC, '#8E2F2A'), skip='d')
    top = .16 + dz * st; ye = ya - .27 * st; k.span(x0 + .06, x1 - .06, yb, ye, top - .10, top, marble)
    for x, s in ((x0, -1), (x1, 1)):
        P_ = [(ya, .16), (ya, .16 + .55), (ye, top + .62), (yb, top + .62), (yb, .16)]; q = [(x, y, zz) for y, zz in P_]; k.face(q if s > 0 else q[::-1], walnut); w = x - s * .06; q = [(w, y, zz) for y, zz in P_]; k.face(q[::-1] if s > 0 else q, walnut)
        for (a, b), (c, d) in zip(P_[1:], P_[2:4]): k.beam((x - s * .03, a, b + .02), (x - s * .03, c, d + .02), .10, .06, walnut_l)
        if k.hi:   # kündekâri panels: stars in lozenges
            for i in range(7):
                for j in range(5):
                    y, zz = ya - .28 - i * .42, .50 + j * .42; lim = .16 + .55 + (ya - y - .2) * (top + .07 - .16) / (ya - ye) if y - .2 > ye else top + .62
                    if zz + .20 > lim - .08: continue
                    q = [(x + s * .012, y + .17 * math.cos(TAU * t / 8) * (1 if t % 2 else .62), zz + .17 * math.sin(TAU * t / 8) * (1 if t % 2 else .62)) for t in range(8)]; k.face(q if s > 0 else q[::-1], walnut_l); q = [(x + s * .016, y + .05 * math.cos(TAU * t / 6), zz + .05 * math.sin(TAU * t / 6)) for t in range(6)]; k.face(q if s > 0 else q[::-1], gold)
        k.box((x - s * .05, ya + .04, 1.40), (.11, .11, 2.48), walnut, bevel=.01); [k.box((x - s * .05, y, top + 1.32), (.08, .08, 1.45), walnut_l, bevel=.008) for y in (ye - .02, yb + .05)]
    xm = (x0 + x1) / 2
    with k.at(xm, ya + .04, 0): arcade(k, 0, .36, 1.95, .42, 2.64, .10, walnut, 8, x0=-.44, x1=.44); k.span(-.52, .52, -.08, .08, 2.64, 2.74, walnut_l, bevel=.01); [k.face(q, gold) for q in ([(.40, .06, 2.74), (-.40, .06, 2.74), (0, .06, 3.02)], [(-.40, -.06, 2.74), (.40, -.06, 2.74), (0, -.06, 3.02)])]
    ym = (ye + yb) / 2; k.box((xm, ym, top + 2.10), (.98, .74, .12), walnut, bevel=.01); k.lathe_at(xm, ym, top + 2.16, [(.50, 0), (.36, .22), (.09, 1.12), (0, 1.15)], 8, green, smooth=False, start=math.pi / 8); k.lathe_at(xm, ym, top + 3.28, [(.04, 0), (.08, .10), (.02, .22), (.0, .34)], 8, gild)
    # preacher's seat
    with k.at(4.80, -5.3, .16):
        [k.box((a * .44, b * .44, .62), (.09, .09, 1.24), walnut, bevel=.008) for a in (-1, 1) for b in (-1, 1)]; k.box((0, 0, .62), (.90, .90, .07), walnut_l, bevel=.008); k.box((0, 0, .68), (.78, .78, .06), Mat(FABRIC, '#8E2F2A'), bevel=.02); [k.box((s * .44, 0, .95), (.05, .82, .52), walnut_l, bevel=.008) for s in (-1, 1)]; k.box((0, -.44, 1.05), (.82, .05, .74), walnut_l, bevel=.008); [k.box(c, d, walnut_l, bevel=.008) for c, d in (((0, .44, .32), (.82, .05, .56)), ((.44, 0, .32), (.05, .82, .56)), ((-.44, 0, .32), (.05, .82, .56)))]
        [k.box((-.18, .62 + .20 * i, .10 + .16 * (1 - i)), (.46, .20, .20 + .0 * i), walnut, bevel=.008) for i in range(2)]
        if k.hi: [k.face([(a + .16 * math.cos(TAU * t / 8) * (1 if t % 2 else .6), .468, .32 + .16 * math.sin(TAU * t / 8) * (1 if t % 2 else .6)) for t in range(8)][::-1], gold) for a in (-.22, .22)]
    # chandelier: two rings of glass lamps on chains
    n = 40 if k.hi else 16; k.cyl((0, 0, 4.9), (0, 0, 12.5), .018, .018, 5 if k.hi else 3, brassm, caps=''); k.lathe_at(0, 0, 4.55, [(0, 0), (.16, .10), (.22, .26), (.08, .42), (0, .46)], 14 if k.hi else 7, brassm)
    for r, zz, c in ((2.4, 4.0, 24), (1.35, 4.7, 12)):
        k.lathe([(r - .05, zz), (r + .05, zz), (r + .06, zz + .11), (r - .05, zz + .11), (r - .05, zz)], n, brassm, crease=30); [k.tube([(r * math.cos(a), r * math.sin(a), zz + .1), (.10 * math.cos(a), .10 * math.sin(a), 5.5)], .010, 3, brassm, caps=False) for a in [TAU * i / 6 for i in range(6)]]
        for i in range(c if k.hi else c // 2): a = TAU * i / (c if k.hi else c // 2); k.lathe_at(r * math.cos(a), r * math.sin(a), zz - .16, [(0, 0), (.045, .03), (.060, .10), (.045, .17)], 8 if k.hi else 5, lamp)
    # shoe racks by the door, reading stands with books
    for s in (-1, 1):
        with k.at(s * 3.6, 7.22, .16):
            [k.box((x, 0, .60), (.05, .42, 1.20), walnut, bevel=.006) for x in (-1.2, -.4, .4, 1.2)]; [k.box((0, 0, q), (2.44, .42, .04), walnut_l, bevel=.004) for q in (.06, .42, .78, 1.18)]; k.face([(-1.2, .20, .06), (-1.2, .20, 1.18), (1.2, .20, 1.18), (1.2, .20, .06)][::1], walnut)
            if k.hi:
                for i in range(12):
                    if (i * 7) % 5 == 0: continue
                    x, q = -1.08 + (i % 6) * .40, .08 + .36 * (i // 6); c = Mat(PAINT, ('#2B2A2C', '#5B3A28', '#7C7F84', '#2F3E55')[i % 4]); [k.blob((x + e * .055, -.02, q + .045), (.042, .13, .045), c, 1, 0, 1) for e in (-1, 1)]
        with k.at(s * 2.3, -6.4, .18, s * 12):
            for q in (-1, 1): k.face([(q * .20, -.10, .34), (q * .20, .10, .34), (-q * .14, .10, 0), (-q * .14, -.10, 0)], walnut_l); k.face([(q * .20, -.10, .34), (q * .20, .10, .34), (-q * .14, .10, 0), (-q * .14, -.10, 0)][::-1], walnut_l)
            for q in (-1, 1): v = [(0, -.13, .24), (0, .13, .24), (q * .21, .13, .365), (q * .21, -.13, .365)]; k.face(v if q < 0 else v[::-1], cream)


@model('Mosque_Sadirvan', cat='landmark', lods=3, ao=1.4)
def sadirvan(k):
    """Octagonal ablution fountain: stepped base, panelled basin with taps, eight columns, arches and a lead dome."""
    f = math.pi / 8; O = lambda r: [(r * math.cos(TAU * i / 8 + f), r * math.sin(TAU * i / 8 + f)) for i in range(8)]; ap = math.cos(f)
    if k.far:
        k.prism(O(2.65), 0, .20, marble)
        k.prism(O(1.60), .20, 1.15, marble, water)
        for i in range(8): a = TAU * i / 8 + f; k.cyl((2.18 * math.cos(a), 2.18 * math.sin(a), .20), (2.18 * math.cos(a), 2.18 * math.sin(a), 3.22), .10, .10, 4, marble, caps='')
        k.lathe([(3.0, 3.22), (1.85, 3.74), (1.82, 4.12), (0, 5.22)], 8, lead, smooth=False, start=f)
        return
    k.prism(O(2.75), 0, .10, lime2); k.prism(O(2.58), .10, .20, marble); k.lathe([(1.98, .20), (1.98, .26), (1.86, .26), (1.84, .205)], 8, marble, smooth=False, start=f); k.lathe([(1.62, .20), (1.62, .34), (1.52, .38), (1.52, 1.02), (1.66, 1.06), (1.66, 1.16), (1.40, 1.16), (1.38, .96)], 8, marble, smooth=False, start=f); k.face([(x, y, .98) for x, y in O(1.40)], water)
    n = 18 if k.hi else 8; k.lathe([(.20, .9), (.13, 1.0), (.10, 1.35), (.16, 1.42), (.62, 1.56), (.66, 1.60), (.52, 1.58), (0, 1.54)], n, marble, crease=40); k.lathe([(0, 1.565), (.55, 1.59)][::-1], n, water); k.lathe_at(0, 0, 1.55, [(.05, 0), (.03, .14), (.08, .20), (0, .30)], 10 if k.hi else 5, brassm)
    for i in range(8):
        rz = math.degrees(TAU * i / 8 + TAU / 8) - 90 
        with k.at(0, 0, 0, rz):
            y = 1.52 * ap
            if k.hi:
                A = pointed(.34, .22, 8); k.face([(.34, y + .012, .44)] + [(a, y + .012, .72 + c) for a, c in A] + [(-.34, y + .012, .44)], marble.dark(.90)); [k.beam((a, y + .02, .72 + c), (d, y + .02, .72 + e), .035, .035, gold, caps=False, up=(0, 1, 0)) for (a, c), (d, e) in zip(A, A[1:])]; k.lathe_at(0, y + .02, .62, [(0, 0)] and [(.05, -.012), (.05, .012)], 8, brassm)
                k.cyl((0, y, .72), (0, y + .13, .72), .020, .016, 8, brassm); k.cyl((0, y + .12, .73), (0, y + .125, .65), .016, .013, 8, brassm); k.beam((-.05, y + .07, .765), (.05, y + .07, .765), .018, .014, brassm); k.beam((0, y + .07, .73), (0, y + .07, .765), .016, .016, brassm)
            k.lathe_at(0, 2.02, .20, [(.13, 0), (.11, .06), (.14, .28), (.16, .32), (0, .33)], 12 if k.hi else 6, marble, crease=40)
            c = 2.18 * ap; hw = 2.18 * math.sin(f)
            with k.at(0, c, 0): arcade(k, 0, hw - .13, 2.36, .62, 3.22, .20, marble, 8, x0=-hw - .03, x1=hw + .03, stripe=rose); k.span(-hw - .06, hw + .06, -.14, .14, 3.20, 3.34, lime2, skip='t'); k.beam((-hw, 0, 2.40), (hw, 0, 2.40), .022, .022, P.iron, caps=False) if k.hi else None
        a = TAU * i / 8 + f; column(k, 2.18 * math.cos(a), 2.18 * math.sin(a), .20, 2.36, .095, marble)
    k.lathe([(2.10, 3.26), (2.98, 3.20)][::1], 8, walnut_l, smooth=False, start=f); k.lathe([(2.10, 3.27), (2.98, 3.21)][::-1], 8, walnut_l, smooth=False, start=f) if False else None
    k.lathe([(2.98, 3.20), (3.02, 3.28), (1.92, 3.72)], 8, lead, smooth=False, start=f); k.lathe([(1.84, 3.70), (1.84, 3.98), (1.95, 4.02), (1.95, 4.12), (1.80, 4.14)], 20 if k.hi else 10, lime, crease=30); leaded(k, 1.82, 1.10, 4.12, 20 if k.hi else 10); k.lathe([(0, 4.6), (1.2, 4.2), (1.75, 3.6), (2.1, 3.3)], 16 if k.hi else 8, cream)


# ------------------------------------------------------------------ Aydos castle
wallc = Mat(STONE, '#A89C85'); wall2 = Mat(STONE, '#94886F'); wall3 = Mat(STONE, '#B9AE97'); bk = Mat(BRICK, '#9C5F46'); dark = Mat(PAINT, '#1C1A18'); oakd = Mat(WOOD, '#5C4029'); slit_ = Mat(STONE, '#847965')


def slit(k, u, z, y=0, h=1.15):
    card(k, u, y + .012, z + h / 2, .15, h, dark); card(k, u, y + .012, z + h * .62, .42, .13, dark)
    if k.hi: [k.span(a, b, y - .02, y + .06, c, d, slit_, skip='b') for a, b, c, d in ((u - .36, u - .075, z - .12, z + h * .55), (u + .075, u + .36, z - .12, z + h * .55), (u - .36, u - .075, z + h * .70, z + h + .14), (u + .075, u + .36, z + h * .70, z + h + .14), (u - .5, u + .5, z + h + .14, z + h + .32), (u - .42, u + .42, z - .26, z - .12))]


def merlons(k, a, b, z, y0, y1, seed=0, w=.86, gap=.62, h=.95):
    n = max(1, round((b - a + gap) / (w + gap))); p = (b - a + gap) / n
    for i in range(n):
        u = a + i * p; q = (math.sin(seed * 7 + i * 12.9) * 43758.5) % 1; hh = h * (1 if q > .22 else .62 if q > .08 else .38); m = (wallc, wall2, wall3)[int(q * 97) % 3]; k.span(u, u + p - gap, y0, y1, z, z + hh, m, bevel=.03 if k.hi else 0, skip='d')
        if q > .22: k.face([(u + p - gap + .05, y1 + .05, z + hh), (u - .05, y1 + .05, z + hh), (u - .05, (y0 + y1) / 2, z + hh + .20), (u + p - gap + .05, (y0 + y1) / 2, z + hh + .20)][::1], wall3); k.face([(u - .05, y0 - .05, z + hh), (u + p - gap + .05, y0 - .05, z + hh), (u + p - gap + .05, (y0 + y1) / 2, z + hh + .20), (u - .05, (y0 + y1) / 2, z + hh + .20)], wall3); [k.face(([(x, y1 + .05, z + hh), (x, (y0 + y1) / 2, z + hh + .20), (x, y0 - .05, z + hh)])[::s], wall3) for x, s in ((u - .05, 1), (u + p - gap + .05, -1))]


def tower(k, x, y, r, z0, z1, n, seed, start=0., roof=None):
    """Round (or eight-sided) tower: battered foot, brick courses, corbelled fighting gallery."""
    fl = n == 8; N = n if k.hi or fl else 10
    with k.at(x, y, 0):
        kw = dict(smooth=not fl, start=start, crease=30); zc = z1 - 1.55; L = lambda p, m=wallc: k.lathe(p, N, m, **kw); L([(r * 1.20, z0), (r * 1.02, z0 + 2.4)], wall2); L([(r * 1.02, z0 + 2.4), (r * 1.06, z0 + 2.46), (r * 1.06, z0 + 2.62), (r, z0 + 2.68)], wall3); zz = z0 + 2.68; b = 0
        while zz < zc - .05:
            e = min(zc, zz + 1.35); L([(r, zz), (r, e - (.26 if e < zc else 0))]); 
            if e < zc: L([(r, e - .26), (r + .012, e - .25), (r + .012, e - .01), (r, e)], bk)
            zz = e
        m = 16 if k.hi else 0; R = r + .34
        for i, a, px, py, rz in ring(k, m, 1):   # corbels
            with k.at(0, 0, 0, rz): c = r * (math.cos(math.pi / 8) if fl else .985); k.span(-.13, .13, c, c + .16, zc - .62, zc - .32, wall3, skip='bt'); k.span(-.13, .13, c, c + .38, zc - .32, zc + .02, wall3, skip='bt')
        L([(r, zc), (R, zc), (R, zc + .75), (R - .5, zc + .75), (R - .5, zc + .25), (0, zc + .25)], wallc); q = 8 if fl else 9
        for i, a, px, py, rz in ring(k, q, 1, math.pi / 8 * 0 + (math.pi / 4 if fl else 0)):
            with k.at(0, 0, 0, rz): c = R * (math.cos(math.pi / 8) if fl else .97); w = R * .27; merlons(k, -w, w, zc + .75, c - .46, c - .02, seed + i, w=2 * w, gap=.01, h=.80)
        for i in range(4):
            for zz in (z0 + 3.6, z0 + 5.6) if z1 - z0 > 8.5 else (z0 + 3.6,):
                with k.at(0, 0, 0, i * 90 + (0 if fl else 45) + (45 if zz > z0 + 4 else 0)): slit(k, 0, zz, r * (math.cos(math.pi / 8) if fl else .985), .95)
        if roof:
            for i in range(8): a = TAU * i / 8 + math.pi / 8; k.beam((r * .74 * math.cos(a), r * .74 * math.sin(a), zc + .2), (r * .74 * math.cos(a), r * .74 * math.sin(a), z1 + .75), .16, .16, oakd)
            k.lathe([(r * 1.22, z1 + .62), (r * 1.24, z1 + .70), (r * .62, z1 + 1.75), (.0, roof)], 16 if k.hi else 8, P.tile, crease=60); k.lathe([(0, z1 + 1.4), (r * 1.22, z1 + .62)], 16 if k.hi else 8, oakd); k.lathe_at(0, 0, roof - .12, [(.07, 0), (.14, .16), (.03, .34), (0, .62)], 8, gild)


@model('Land_AydosCastle', cat='landmark', lods=3, ao=3)
def castle(k):
    """Fortress court 21 x 19 (wall centre lines), open gate at -x; standing level 3.05."""
    z0, z1 = 3.05, 7.5; T = 1.6
    if k.far:
        for q in ((-10.5, 10.5, 8.7, 10.3), (-10.5, 10.5, -10.3, -8.7), (9.7, 11.3, -9.5, 9.5), (-11.3, -9.7, -9.5, -2.95), (-11.3, -9.7, 2.95, 9.5)):
            k.span(*q, 1.85, z1 + .6, wallc, skip='d')
        for tx, ty, tr, tz in ((10.5, 9.5, 2.4, 12.1), (10.5, -9.5, 2.35, 11.2), (-10.5, 9.5, 2.1, 10.5), (-10.5, -9.5, 2.1, 10.1)):
            k.cyl((tx, ty, 1.82), (tx, ty, tz), tr * 1.1, tr, 8, wallc)
        k.lathe_at(10.5, -9.5, 11.2, [(2.7, 0), (0, 3.4)], 8, P.tile)
        return
    def run(s, a, b, seed):
        with k.side(s, 22.6, 20.6)[0]:
            for y, r in ((0, 0), (-T, 180)):
                with k.at(0, y, 0, r):
                    u0, u1 = (a, b) if r == 0 else (-b, -a); zz = z0; h = (1.55, .24, 1.15, .24, z1 - z0 - 3.18)
                    for i, q in enumerate(h): k.wall(u0, u1, zz, zz + q, bk if i % 2 else wallc); zz += q
            k.face([(b, .42, z0 - 1.2), (a, .42, z0 - 1.2), (a, 0, z0 + 1.5), (b, 0, z0 + 1.5)], wall2); k.span(a, b, -.02, .08, z0 + 1.48, z0 + 1.62, wall3, skip='b'); k.face([(b, 0, z1), (a, 0, z1), (a, -T, z1), (b, -T, z1)], wall3); k.span(a, b, -.58, .10, z1 - .16, z1 + .30, wallc, bevel=.02 if k.hi else 0); merlons(k, a + .1, b - .1, z1 + .30, -.52, .04, seed); k.span(a, b, -T - .04, -T + .22, z1 - .10, z1 + .16, wall3, bevel=.02 if k.hi else 0)
            for i in range(int((b - a) / 3.4)): u = a + (i + .5) * (b - a) / int((b - a) / 3.4); slit(k, u, z0 + 2.2)
            if b - a > 12: [(k.prism([(u - .55, 0), (u + .55, 0), (u + .45, .95), (u - .45, .95)][::1], z0 - 1.2, z0 + 2.5, wall2), k.face([(u + .45, .95, z0 + 2.5), (u - .45, .95, z0 + 2.5), (u - .55, -.02, z0 + 3.3), (u + .55, -.02, z0 + 3.3)], wall3)) for u in (-4.6, 0, 4.6)]
    run('f', -9.2, 9.2, 1); run('b', -9.2, 9.2, 2); run('r', -7.9, 7.9, 3)
    with k.side('l', 22.6, 20.6)[0]: pass
    run('l', -9.3, -2.95, 4); run('l', 2.95, 9.3, 5)
    tower(k, 10.5, 9.5, 2.35, 1.82, 12.1, 20, 1); tower(k, 10.5, -9.5, 2.30, 1.82, 10.9, 8, 2, math.pi / 8, roof=14.6); tower(k, -10.5, 9.5, 2.05, 1.82, 10.5, 18, 3); tower(k, -10.5, -9.5, 2.05, 1.82, 10.1, 18, 4)
    # gatehouse: two square piers, pointed gate arch in brick and stone, raised portcullis, open oak leaves
    with k.at(-10.5, 0, 0, 90):
        for s in (-1, 1): a, b = sorted((s * 2.70, s * 3.75)); k.span(a, b, -1.15, 1.15, z0 - 1.2, 9.1, wallc, skip='dt'); k.span(a - .06, b + .06, -1.21, 1.21, z0 - 1.2, z0 + .5, wall2, bevel=.03, skip='d'); [k.span(a - .015, b + .015, -1.165, 1.165, q, q + .24, bk, skip='dt') for q in (4.7, 6.2, 8.4)]
        arcade(k, 0, 2.70, 4.75, 2.35, 9.1, 2.1, wallc, 18, stripe=bk); k.span(-3.85, 3.85, -1.25, 1.25, 9.05, 9.32, wall3, bevel=.03); merlons(k, -3.75, 3.75, 9.32, .55, 1.12, 7); merlons(k, -3.75, 3.75, 9.32, -1.12, -.55, 8); [k.span(-3.4 + i * .62, -3.4 + i * .62 + .26, 1.05, 1.27, 8.72, 9.06, wall3, skip='bt') for i in range(12)] if k.hi else None
        if k.hi:
            for i in range(11): u = -2.4 + i * .48; zb = 5.75; k.beam((u, .55, zb), (u, .55, 7.6), .07, .07, P.iron); k.lathe_at(u, .55, zb - .22, [(0, 0), (.05, .22)], 4, P.iron)
            [k.beam((-2.6, .55, q), (2.6, .55, q), .07, .05, P.iron, caps=False) for q in (5.95, 6.45, 6.95)]
        for s in (-1, 1):
            with k.at(s * 2.62, -1.0, 0, s * 78):
                w = 2.35; a, b = (0, w) if s < 0 else (-w, 0); k.span(a, b, -.07, .07, 3.12, 6.0, oakd, bevel=.012)
                if k.hi: [k.span(a + .02, b - .02, y0, y1, q, q + .13, P.iron) for q in (3.5, 4.5, 5.5) for y0, y1 in ((.07, .09), (-.09, -.07))]; [k.blob((a + (i + .5) * w / 7, y, q + .065), .035, P.iron, 1, 0) for i in range(7) for q in (3.5, 4.5, 5.5) for y in (.09, -.09)]
        k.span(-2.7, 2.7, -1.05, 1.15, 3.0, 3.10, wall2, skip='d'); [(k.beam((s * 3.25, 1.15, 5.55), (s * 3.25, 1.50, 5.62), .04, .04, P.iron), k.lathe_at(s * 3.25, 1.50, 5.55, [(.03, 0), (.10, .20), (.09, .26), (0, .22)], 8, P.iron), k.blob((s * 3.25, 1.50, 5.92), (.08, .08, .16), Mat(EMIT, '#FFB552'), 1, .15, 1)) for s in (-1, 1)]
