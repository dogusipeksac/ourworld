"""Landmarks and plaza pieces of the west shore, marina, fairground and lookout.
Placed with WorldKit.Place, so x / y here equal the local x / z of the C# builders."""
import math
from wk import *
from buildings import PV, PC
TAU = 2 * math.pi
lead = Mat(PMETAL, '#6E7A82'); lime = Mat(STONE, '#D8CDB6'); lime2 = Mat(STONE, '#C4B596'); marble = Mat(STONE, '#E4DFD2'); dk = Mat(PAINT, '#2A2B2C'); bronze = Mat(METAL, '#6B5138'); gild = P.gold
white = PV('#EAE6DA'); red = Mat(PMETAL, '#B23A2E'); deck = Mat(WOOD, '#9B744C'); deck_d = Mat(WOOD, '#7C5A3A'); steel = Mat(PMETAL, '#5D666D')


def ring(k, n, r, start=0):
    for i in range(n):
        a = TAU * i / n + start; yield i, a, r * math.cos(a), r * math.sin(a), math.degrees(a) - 90


def arch_win(k, w, h, y=.0, fr=None, glass=None, depth=.14, n=5, sill=True):
    """Round-headed opening on the current facade frame (x centred, sill at z 0), framed and slightly recessed look."""
    g = glass or P.glass; f = fr or lime; n = n if k.hi else 3; r = w / 2
    arc = lambda R: [(R * math.cos(math.pi * i / n), h - r + R * math.sin(math.pi * i / n)) for i in range(n + 1)]
    o, q = arc(r + .16), arc(r)
    O = [(r + .16, 0)] + o + [(-r - .16, 0)]; I = [(r, 0)] + q + [(-r, 0)]; rich = k.hi and depth >= .2; pop = depth if rich else .05
    for i in range(len(O) - 1): k.face([(O[i][0], y + pop, O[i][1]), (O[i + 1][0], y + pop, O[i + 1][1]), (I[i + 1][0], y + pop, I[i + 1][1]), (I[i][0], y + pop, I[i][1])][::-1], f)
    if rich:
        for i in range(len(O) - 1): k.face([(O[i][0], y, O[i][1]), (O[i + 1][0], y, O[i + 1][1]), (O[i + 1][0], y + pop, O[i + 1][1]), (O[i][0], y + pop, O[i][1])], f); k.face([(I[i + 1][0], y, I[i + 1][1]), (I[i][0], y, I[i][1]), (I[i][0], y + pop, I[i][1]), (I[i + 1][0], y + pop, I[i + 1][1])], f.dark(.8))
    if k.hi and sill: k.span(-r - .24, r + .24, y, y + .16, -.14, 0, f, skip='bd')
    k.face([(p[0], y + (.02 if rich else .035), p[1]) for p in I][::-1], g, seed=k.rng.random())


def dome(k, r, h, n, mat, z=0, ribs=True, fin=True, drum=0, dm=None):
    """Lead dome with a drum, raised ribs and a gilded finial."""
    st = (7 if r > 6 else 4 if r > 3 else 3) if k.hi else 3
    if drum and r < 5: k.lathe([(r * 1.06, z), (r * 1.06, z + drum + .16), (r, z + drum + .16)], n, dm or lime, smooth=True, crease=30)
    elif drum: k.lathe([(r * 1.04, z), (r * 1.04, z + drum), (r * 1.1, z + drum), (r * 1.1, z + drum + .16), (r, z + drum + .16)], n, dm or lime, smooth=True, crease=30)
    z += drum + (.16 if drum else 0); k.lathe([(r * math.cos(t), z + h * math.sin(t)) for t in [math.pi / 2 * i / st for i in range(st)]] + [(0, z + h)], n, mat)
    if ribs and k.hi:
        m = n // 2
        for i, a, x, y, rz in ring(k, m, 1):
            q = [(r * 1.012 * math.cos(t), z + h * 1.012 * math.sin(t)) for t in [math.pi / 2 * j / 5 for j in range(5)] + [1.5]]
            for (r0, z0), (r1, z1) in zip(q, q[1:]):
                with k.at(0, 0, 0, rz): w0, w1 = .05 * r ** .5, .05 * r ** .5 * max(.3, r1 / r); k.face([(w0, r0, z0), (-w0, r0, z0), (-w1, r1, z1), (w1, r1, z1)], mat.dark(1.18))
    if fin: k.lathe_at(0, 0, z + h - .05, [(r * .05, 0), (r * .05, r * .08), (r * .1, r * .14), (r * .04, r * .2), (r * .07, r * .26), (.0, r * .42)], 6, gild)


@model('Land_GalataTower', cat='landmark', lods=3, ao=3)
def galata(k):
    n = 24 if k.hi else 14; s1, s2 = Mat(STONE, '#B9A78A'), Mat(STONE, '#A8967A')
    if k.far:
        k.lathe([(6.0, 0), (5.25, 1.5), (4.95, 19.4), (5.95, 21.35), (4.45, 21.35), (4.45, 25.4)], 10, s1, crease=30)
        k.lathe([(5.35, 25.4), (.25, 33.2), (0, 35.2)], 10, lead, crease=30)
        return
    k.lathe([(6.0, 0), (6.0, .5), (5.6, .5), (5.5, 1.4), (5.25, 1.5)], n, s2, crease=30)
    k.lathe([(5.25, 1.5), (5.1, 8.2), (5.0, 15.6)], n, s1); k.lathe([(5.0, 15.6), (5.3, 15.75), (5.3, 16.1), (5.0, 16.25), (4.95, 19.4)], n, s1, crease=35)
    # corbelled gallery
    k.lathe([(4.95, 19.4), (5.25, 19.8), (5.25, 20.1), (5.75, 20.9), (5.95, 21.0), (5.95, 21.35), (4.5, 21.35)], n, lime, crease=30)
    k.lathe([(4.45, 21.35), (4.45, 25.0), (4.9, 25.15), (4.9, 25.5)], n, s1, crease=30); k.lathe([(5.3, 25.35), (5.35, 25.55), (3.4, 29.0), (.35, 33.0), (0, 33.2)], n, lead, crease=30); k.lathe([(4.8, 25.3), (5.3, 25.35)], n, lead.dark(.6))
    k.lathe_at(0, 0, 33.0, [(.3, 0), (.18, .3), (.32, .7), (.1, 1.0), (.2, 1.3), (0, 2.2)], 8, gild)
    k.lathe([(5.86, 22.36), (5.86, 22.46), (5.78, 22.46)], n, P.iron, crease=20)
    for i, a, x, y, rz in ring(k, 24 if k.hi else 0, 5.84): k.beam((x, y, 21.3), (x, y, 22.4), .06, .06, P.iron, caps=False)
    for i, a, x, y, rz in ring(k, 14, 4.45, .1):
        with k.at(x, y, 22.0, rz): arch_win(k, .95, 2.35, -.05, lime, depth=.16, n=4)
    if k.hi:
        for i, a, x, y, rz in ring(k, 24, 4.95, .13):
            with k.at(x, y, 19.75, rz): k.span(-.16, .16, -.1, .75, .5, 1.05, lime2, skip='b'); k.span(-.13, .13, -.1, .4, 0, .5, lime2, skip='b')
    for z, m, r in ((4.6, 6, 5.18), (8.4, 6, 5.1), (12.2, 6, 5.05), (17.0, 12, 4.98)):
        for i, a, x, y, rz in ring(k, m, r, .26 if m == 6 else .13):
            with k.at(x, y, z, rz): arch_win(k, .7 if m == 6 else .9, 1.5 if m == 6 else 1.7, -.05, lime2, n=4)
    with k.at(0, 5.35, 0):   # entrance porch
        k.span(-1.9, 1.9, 0, 1.2, 0, .3, lime2); k.span(-1.6, 1.6, -.4, .7, .3, 4.2, lime); k.face([(1.9, .95, 4.2), (-1.9, .95, 4.2), (0, .95, 5.2)], lime)
        for sx in (-1, 1): q = [(0, 1.0, 5.3), (0, -.4, 5.3), (sx * 2.05, -.4, 4.2), (sx * 2.05, 1.0, 4.2)]; k.face(q if sx < 0 else q[::-1], lead)
        with k.at(0, .7, .3): arch_win(k, 1.5, 3.1, 0, lime2, P.wood_d, .2)


@model('Land_KizKulesi', cat='landmark', lods=3, ao=2.5)
def kiz(k):
    rk = Mat(STONE, '#8D857A')
    if k.far:
        k.prism([(9.2 * math.cos(TAU * i / 8), 9.2 * math.sin(TAU * i / 8)) for i in range(8)], -2.4, 1.3, lime2, P.slab)
        k.span(-6.5, 6.5, -6.5, 6.5, 1.25, 4.4, PV('#E3DAC6'), skip='d', top=P.tile)
        k.span(-2.8, 2.8, -2.8, 2.8, 4.4, 14.9, white, skip='d')
        k.lathe([(2.15, 14.9), (2.15, 18.2)], 8, white)
        dome(k, 2.35, 2.9, 8, lead, z=18.2, ribs=False, fin=False)
        return
    k.prism([(9.2 * math.cos(a) * (1 + .07 * math.sin(3 * a)), 9.2 * math.sin(a) * (1 + .07 * math.cos(2 * a))) for a in [TAU * i / 16 for i in range(16)]], -2.4, 1.3, lime2, P.slab)
    for i, a, x, y, rz in ring(k, 18 if k.hi else 9, 9.6, .1): k.blob((x, y, -.1 + .3 * math.sin(i * 2.1)), (1.5 + .4 * math.sin(i * 5), 1.3, 1.0), rk, 1, .2, seed=i)
    # bastion courtyard: battered walls, tiled lean-to roof all round, corner turrets
    B = 6.5; w1 = PV('#E3DAC6')
    for s in 'fblr':
        ctx, L = k.side(s, 13, 13)
        with ctx:
            ws = [(u, 1.0 + 1.3, .8, 1.1, 'pvc1') for u in (-4.4, -2.2, 2.2, 4.4)]
            k.wall(-6.5, 6.5, 1.25, 4.4, w1, [k.hole(*q[:4]) for q in ws]); [k.window(*q, frame=P.wood, trim=lime2) for q in ws]; k.span(-6.6, 6.6, 0, .16, 1.25, 1.75, lime2, skip='bd')
            if s == 'f':
                with k.at(0, .02, 1.3): arch_win(k, 1.5, 2.5, 0, lime, P.wood_d, .22)
            q = [(6.95, .5, 4.35), (-6.95, .5, 4.35), (-3.6, -2.9, 5.7), (3.6, -2.9, 5.7)]; k.face(q, P.tile); k.face([(-6.95, .5, 4.2), (6.95, .5, 4.2), (6.5, 0, 4.4), (-6.5, 0, 4.4)], P.wood_d); k.face([(6.95, .5, 4.2), (-6.95, .5, 4.2), (-6.95, .5, 4.36), (6.95, .5, 4.36)], P.wood)
    # tower
    for z0, z1, h, m in ((5.0, 9.4, 3.0, white), (9.4, 14.2, 2.7, white)):
        for s in 'fblr':
            ctx, L = k.side(s, h * 2, h * 2)
            with ctx:
                k.wall(-h, h, z0, z1, m); k.span(-h - .12, h + .12, 0, .14, z1 - .2, z1, lime, skip='b')
                for u in (-1.25, 1.25):
                    with k.at(u, .0, z0 + 1.4): arch_win(k, .85, 2.0, 0, lime2)
    k.lathe([(3.1, 14.1), (3.6, 14.6), (3.6, 14.95), (2.2, 14.95)], 16, lime, crease=30)
    with k.at(0, 0, 0): k.rail_run([(-2.5, -2.5), (2.5, -2.5), (2.5, 2.5), (-2.5, 2.5), (-2.5, -2.5)], 14.95, .9, P.iron, gap=.4)
    k.lathe([(2.1, 14.95), (2.05, 18.2)], 16, white)
    for i, a, x, y, rz in ring(k, 8, 2.07, .2):
        with k.at(x, y, 15.4, rz): arch_win(k, .8, 2.2, -.04, lime2, P.lamp if i % 2 else P.glass, n=4)
    with k.at(0, 0, 18.2): dome(k, 2.35, 2.9, 16, lead, drum=.3)
    k.beam((0, 0, 21.6), (0, 0, 24.8), .12, .12, P.white); k.face([(0, 0, 24.6), (0, -1.5, 24.5), (0, -1.5, 23.7), (0, 0, 23.8)], P.red); k.face([(0, 0, 23.8), (0, -1.5, 23.7), (0, -1.5, 24.5), (0, 0, 24.6)], P.red)
    for sx in (-1, 1):
        for sy in (-1, 1): k.lathe_at(sx * 6.4, sy * 6.4, 1.2, [(.95, 0), (.9, 3.4), (1.05, 3.5), (1.05, 3.8), (.0, 5.2)], 10, lime, crease=30)
    k.span(-1.4, 1.4, 8.0, 12.0, -.4, 1.1, deck_d); [k.cyl((x, 11.4, -2), (x, 11.4, 1.7), .16, .16, 6, P.wood_d) for x in (-1.2, 1.2)]


def minaret(k, x, y, h, r=.95):
    with k.at(x, y, 0):
        k.span(-1.35, 1.35, -1.35, 1.35, 0, 3.6, lime, skip='d'); k.lathe([(1.45, 3.6), (r, 5.0), (r * .95, h * .56), (r * 1.55, h * .59), (r * 1.6, h * .62), (r * .88, h * .62), (r * .84, h * .74), (r * 1.4, h * .77), (r * 1.45, h * .80), (r * .78, h * .80), (r * .76, h * .885)], 8, lime, crease=35)
        k.lathe([(r * 1.0, h * .884), (0, h * 1.002)], 8, lead)
        for z, q in ((h * .62, 1.55), (h * .80, 1.4)): k.lathe([(r * q, z), (r * q, z + .8)], 8, marble, crease=20)
        k.lathe_at(0, 0, h - .1, [(.1, 0), (.18, .35), (.07, .6), (0, 1.3)], 6, gild)


@model('Land_BlueMosque', cat='landmark', lods=3, ao=3)
def mosque(k):
    H = 9.0; W = 28
    if k.far:
        k.span(-14, 14, -14, 14, 0, H, lime, skip='d', top=lead)
        k.span(-10.6, 10.6, -10.6, 10.6, H, 11.6, lime, skip='d', top=lead)
        dome(k, 8.3, 7.6, 10, lead, z=13.5, drum=1.8, ribs=False, fin=False)
        for x, y in ((-15, -15), (-15, 15), (0, -16), (0, 16), (15, -15), (15, 15)):
            k.cyl((x, y, 0), (x, y, 27.0), 1.0, .75, 5, lime, caps='')
            k.cyl((x, y, 27.0), (x, y, 30.8), .85, .02, 5, lead, caps='')
        return
    for s in 'fblr':
        ctx, L = k.side(s, W, W)
        with ctx:
            k.wall(-14, 14, 0, H, lime); k.span(-14.15, 14.15, 0, .2, 0, 1.0, lime2, skip='bd'); k.span(-14.2, 14.2, 0, .25, H - .35, H, lime2, skip='b'); k.span(-14.1, 14.1, 0, .1, 4.7, 4.95, marble, skip='b')
            for i in range(7):
                u = -11.4 + i * 3.8
                if not (s == 'f' and i == 3):
                    with k.at(u, 0, 1.6): arch_win(k, 1.3, 2.6, 0, marble, n=3, sill=False)
                with k.at(u, 0, 5.5): arch_win(k, 1.1, 2.4, 0, marble, Mat(WINDOW, '#2E4C60'), n=3, sill=False)
                if i < 6: k.span(u + 1.72, u + 2.08, 0, .28, 1.0, H - .35, lime2, skip='bd')
            if s == 'f':   # monumental portal
                k.span(-2.9, 2.9, 0, 1.5, 0, 8.0, marble, skip='b'); k.span(-3.2, 3.2, 0, 1.75, 8.0, 8.4, lime2, skip='b'); k.span(-3.6, 3.6, 1.5, 4.2, 0, .3, lime2); k.span(-3.2, 3.2, 1.5, 3.6, .3, .55, marble)
                with k.at(0, 1.5, .55): arch_win(k, 3.4, 6.2, 0, lime2, P.wood_d, .3, 8)
                with k.at(0, 1.6, .6): k.span(-1.0, 1.0, 0, .1, 0, 3.0, P.green, skip='b')
    k.span(-14, 14, -14, 14, H - .1, H, lead, skip='d')
    # stepped mass, half domes and the great dome
    k.span(-10.6, 10.6, -10.6, 10.6, H, 11.6, lime, skip='d', top=lead)
    for s in 'fblr':
        ctx, L = k.side(s, 21.2, 21.2)
        with ctx:
            for i in range(5):
                with k.at(-7.2 + i * 3.6, 0, H + .35): arch_win(k, 1.1, 1.8, 0, marble, n=3, sill=False)
    for i, (x, y) in enumerate(((9.0, 0), (-9.0, 0), (0, 9.0), (0, -9.0))):
        with k.at(x, y, 10.6): dome(k, 4.6, 3.5, 12, lead, fin=False, drum=.6, ribs=False)
    for x in (-1, 1):
        for y in (-1, 1):
            with k.at(x * 8.9, y * 8.9, 11.6): dome(k, 1.75, 1.5, 8, lead, drum=.8, ribs=False, fin=False)
            with k.at(x * 12.4, y * 12.4, H): dome(k, 1.45, 1.1, 8, lead, drum=.4, ribs=False, fin=False)
            k.lathe_at(x * 7.0, y * 7.0, 11.6, [(1.0, 0), (1.0, 3.6), (1.15, 3.7), (0, 5.0)], 6, lime, crease=30)
    k.lathe([(8.2, 11.6), (8.2, 13.4), (8.5, 13.5), (8.5, 13.8)], 24, lime, crease=30)
    for i, a, x, y, rz in ring(k, 20 if k.hi else 10, 8.2):
        with k.at(x, y, 11.95, rz): arch_win(k, .85, 1.35, -.05, marble, n=3, sill=False)
    with k.at(0, 0, 13.7): dome(k, 8.3, 7.6, 18, lead)
    for x, y in ((-15, -15), (-15, 15), (0, -16), (0, 16), (15, -15), (15, 15)): minaret(k, x, y, 30.5)


@model('Land_Obelisk', cat='landmark', lods=2)
def obelisk(k):
    g = Mat(STONE, '#B08D74')
    k.span(-1.8, 1.8, -1.8, 1.8, 0, .4, lime2, bevel=.05); k.span(-1.5, 1.5, -1.5, 1.5, .4, 2.0, lime, bevel=.05); k.span(-1.7, 1.7, -1.7, 1.7, 2.0, 2.4, lime2, bevel=.06); [k.box((x, y, 2.55), (.3, .3, .3), bronze) for x in (-.55, .55) for y in (-.55, .55)]
    a, b = .8, .5; z0, z1, z2 = 2.7, 14.6, 15.6; A = [(-a, -a), (a, -a), (a, a), (-a, a)]; B = [(-b, -b), (b, -b), (b, b), (-b, b)]
    for i in range(4):
        j = (i + 1) % 4; k.face([(*A[i], z0), (*A[j], z0), (*B[j], z1), (*B[i], z1)], g); k.face([(*B[i], z1), (*B[j], z1), (0, 0, z2)], g.dark(1.1))
    k.face([(*p, z0) for p in A[::-1]], g)
    if k.hi:   # carved glyph column on every face
        for s in range(4):
            with k.at(0, 0, 0, rz=90 * s):
                for i in range(9):
                    z = 3.6 + i * 1.18; y = a + (b - a) * (z - z0) / (z1 - z0) + .012; w = .18 + .1 * ((i * 7 + s) % 3); k.face([(w, y, z), (-w, y, z), (-w * .7, y - .012, z + .42), (w * .7, y - .012, z + .42)], g.dark(.62)); k.face([(.1, y - .014, z + .55), (-.1, y - .014, z + .55), (-.1, y - .024, z + .85), (.1, y - .024, z + .85)], g.dark(.62))


@model('Land_ClockTowerCoast', cat='landmark', lods=3, ao=2.4)
def dolma(k):
    if k.far:
        k.span(-3.6, 3.6, -3.6, 3.6, 0, .66, lime2, skip='d')
        for z0, z1, h in ((.66, 6.8, 2.5), (6.8, 12.2, 2.05), (12.2, 17.4, 1.7), (17.4, 21.8, 1.4)):
            k.span(-h, h, -h, h, z0, z1, marble, skip='d')
        dome(k, 1.35, 1.7, 8, lead, z=21.8, ribs=False, fin=False)
        return
    for i, e in enumerate((3.9, 3.6, 3.3)): k.span(-e, e, -e, e, i * .22, i * .22 + .22, lime2)
    T = ((.66, 6.6, 2.5, 3.0), (7.0, 12.0, 2.05, 2.7), (12.4, 17.2, 1.7, 2.6), (17.6, 21.4, 1.4, 0))
    for n, (z0, z1, h, ah) in enumerate(T):
        for s in 'fblr':
            ctx, L = k.side(s, h * 2, h * 2)
            with ctx:
                k.wall(-h, h, z0, z1, marble if n % 2 else lime); k.span(-h - .35, h + .35, -.3, .35, z1, z1 + .2, marble, skip='b'); k.span(-h - .2, h + .2, -.2, .2, z1 + .2, z1 + .4, lime, skip='b')
                if ah:
                    with k.at(0, 0, z0 + .7): arch_win(k, h * .75, ah + 1.0, 0, marble, P.wood_d if n == 0 else P.glass, .2)
                    if k.hi: [k.lathe_at(sx * (h - .22), .16, z0, [(.24, 0), (.24, .25), (.16, .35), (.14, z1 - z0 - .4), (.24, z1 - z0 - .15), (.24, z1 - z0)], 8, marble) for sx in (-1, 1)]
                else:
                    with k.at(0, 0, z0 + 2.0, rx=-90): k.lathe([(1.12, 0), (1.12, .16), (.98, .16)], 18, gild, crease=20); k.lathe([(.98, .13), (0, .13)], 18, Mat(EMIT, '#F6E7BF'))
                    for a, l in ((60, .5), (-30, .75)): r = math.radians(a); k.beam((0, .16, z0 + 2.0), (math.sin(r) * l, .16, z0 + 2.0 + math.cos(r) * l), .07, .02, P.iron)
    with k.at(0, 0, 21.8): dome(k, 1.35, 1.7, 12, lead, drum=.3)


def beast(k, m):
    k.blob((0, 0, 2.55), (1.25, .62, .72), m, 2, .03, shade_low=.8); k.blob((.85, 0, 2.75), (.75, .6, .72), m, 2, .03, shade_low=.8); k.blob((-.95, 0, 2.6), (.55, .55, .6), m, 2, .03, shade_low=.8)
    k.tube([(1.2, 0, 2.95), (1.65, 0, 2.75), (1.95, 0, 2.35)], [.42, .34, .24], 8, m); k.blob((1.95, 0, 2.3), (.34, .24, .27), m, 1, .04)
    for sy in (-1, 1): k.tube([(1.78, sy * .15, 2.66), (1.85, sy * .45, 2.82), (2.15, sy * .52, 3.12)], [.075, .06, .015], 6, gild); k.blob((1.68, sy * .32, 2.6), (.09, .17, .07), m, 1, 0)
    for x, sy, dx in ((1.05, 1, .25), (.8, -1, -.15), (-1.0, 1, -.3), (-.8, -1, .15)): k.tube([(x, sy * .32, 2.35), (x + dx * .6, sy * .34, 1.85), (x + dx, sy * .34, 1.36)], [.24, .13, .11], 7, m)
    k.tube([(-1.45, 0, 2.95), (-1.75, .1, 2.8), (-1.85, .15, 2.2)], [.06, .045, .07], 5, m)


def plinth(k, w, d, h, m=lime, c=lime2):
    k.span(-w / 2 - .3, w / 2 + .3, -d / 2 - .3, d / 2 + .3, 0, .22, c, bevel=.04); k.span(-w / 2, w / 2, -d / 2, d / 2, .22, .42, c); k.span(-w / 2 + .2, w / 2 - .2, -d / 2 + .2, d / 2 - .2, .42, h - .2, m, skip='td'); k.span(-w / 2 + .05, w / 2 - .05, -d / 2 + .05, d / 2 - .05, h - .2, h, c, bevel=.04)


@model('Land_BullStatue', cat='landmark')
def bull(k): plinth(k, 4.6, 3.0, 1.3); beast(k, bronze); k.span(-.8, .8, 1.32, 1.36, .62, .95, bronze.dark(1.3), skip='b')


@model('Land_EagleMonument', cat='landmark')
def eagle(k):
    m = Mat(METAL, '#3A3D42'); plinth(k, 4.0, 4.0, 1.8, marble, P.dark); k.blob((0, 0, 1.95), (.8, .9, .35), P.rock, 1, .14)
    k.tube([(-.35, 0, 2.2), (0, 0, 2.7), (.3, 0, 3.3), (.45, 0, 3.75)], [.3, .5, .42, .22], 9, m); k.blob((.55, 0, 3.95), (.27, .2, .22), marble, 1, .02); k.tube([(.74, 0, 3.98), (.95, 0, 3.92), (1.0, 0, 3.78)], [.09, .06, .01], 6, gild)
    k.face([(-.3, -.25, 2.35), (-.3, .25, 2.35), (-1.2, .5, 1.95), (-1.2, -.5, 1.95)], marble); k.face([(-1.2, -.5, 1.95), (-1.2, .5, 1.95), (-.3, .25, 2.35), (-.3, -.25, 2.35)], marble)
    for sy in (-1, 1):   # raised wings: three overlapping feather rows
        for j, (l, dz) in enumerate(((2.6, 0), (2.1, -.32), (1.5, -.6))):
            c = m if j < 2 else marble; n = 5 if k.hi else 2
            for i in range(n):
                t0, t1 = i / n, (i + 1) / n; f = lambda t, o: (.12 - .25 * t - o * .5, sy * (.35 + l * t), 3.25 + dz + 1.35 * math.sin(t * 1.5) - o * (.55 + .3 * t)); q = [f(t0, 0), f(t1, 0), f(t1 - .02, 1), f(t0 + .02, 1)]; k.face(q, c); k.face(q[::-1], c)
    for sy in (-.2, .2): k.tube([(.05, sy, 2.45), (.1, sy, 2.15)], [.14, .08], 6, gild)


@model('Land_PoolRim', cat='street')
def pool(k):
    for s in 'fblr':
        with k.side(s, 11.9, 11.9)[0]: k.span(-5.95, 5.95, -.7, 0, 0, .4, lime, skip='bd'); k.span(-6.03, 6.03, -.75, .08, .4, .52, marble, bevel=.03); k.face([(-5.25, -.7, -.05), (5.25, -.7, -.05), (5.25, -.7, .4), (-5.25, -.7, .4)], Mat(PAINT, '#4F8A92'))
    k.lathe([(1.5, 0), (1.5, .3), (.5, .5), (.35, 1.1), (1.7, 1.45), (1.75, 1.6), (1.6, 1.6), (.3, 1.4), (.22, 2.2), (.85, 2.45), (.88, 2.55), (.1, 2.5), (.12, 2.9), (0, 3.1)], 16, marble, crease=35)


@model('Land_Lighthouse', cat='landmark', lods=3)
def light(k):
    if k.far:
        k.prism([(3.5 * math.cos(TAU * (i + .5) / 6), 3.5 * math.sin(TAU * (i + .5) / 6)) for i in range(6)], 0, 1.2, lime2, P.slab)
        k.lathe([(2.15, 1.2), (1.3, 12.8), (1.9, 13.15)], 8, white)
        k.lathe([(.98, 13.15), (.98, 14.5)], 6, P.lamp, smooth=False)
        k.lathe([(1.25, 14.5), (0, 16.0)], 6, red)
        return
    k.prism([(3.5 * math.cos(TAU * (i + .5) / 8), 3.5 * math.sin(TAU * (i + .5) / 8)) for i in range(8)], 0, 1.2, lime2, P.slab); n = 18 if k.hi else 10; R = lambda z: 2.15 - .85 * (z - 1.2) / 11.4; zs = [1.2 + 1.9 * i for i in range(7)]
    k.lathe([(R(z), z, white if i % 2 == 0 else Mat(PLASTER, '#B4392C')) for i, z in enumerate(zs)], n, white); k.lathe([(1.3, 12.5), (1.75, 12.9), (1.95, 12.95), (1.95, 13.15), (1.0, 13.15)], n, white, crease=30)
    [k.beam((1.88 * math.cos(a), 1.88 * math.sin(a), 13.1), (1.88 * math.cos(a), 1.88 * math.sin(a), 14.0), .05, .05, P.iron, caps=False) for i, a, *_ in ring(k, 12 if k.hi else 0, 1)]; k.lathe([(1.9, 13.95), (1.9, 14.03), (1.84, 14.03)], n, P.iron, crease=20)
    k.lathe([(.98, 13.15), (.98, 14.5)], 10, P.lamp, smooth=False); [k.beam((1.0 * math.cos(a), 1.0 * math.sin(a), 13.15), (1.0 * math.cos(a), 1.0 * math.sin(a), 14.5), .06, .06, red, caps=False) for i, a, *_ in ring(k, 10 if k.hi else 0, 1)]
    k.lathe([(1.0, 14.48), (1.3, 14.5), (1.25, 14.65), (.5, 15.3), (.14, 15.5), (.2, 15.75), (0, 16.1)], 14, red, crease=35)
    with k.at(0, 2.13, 1.2): k.door(0, 1.0, 2.1, P.wood_d, glass=False, recess=-.02, canopy=None)
    for z in (4.6, 8.4):
        with k.at(0, R(z) - .03, z): arch_win(k, .6, 1.2, 0, lime, n=4)
    if k.hi: [k.beam((x, .0, .0), (x, .0, .0), .1, .1, P.iron) for x in ()]


@model('Land_BazaarWing', cat='landmark', lods=3, ao=2.4)
def bazaar(k):
    """44 x 11 m vaulted bazaar hall; shop arcade faces +y, five lead domes on top."""
    if k.far:
        k.span(-22, 22, -5.5, 5.5, 0, 7.2, lime, skip='d', top=lead)
        for x in range(-2, 3):
            with k.at(x * 8.5, 0, 7.2): dome(k, 3.3, 2.0, 8, lead, drum=.45, ribs=False, fin=False)
        return
    for s in 'fblr':
        ctx, L = k.side(s, 44, 11)
        with ctx:
            k.wall(-L / 2, L / 2, 0, 7.2, lime); k.span(-L / 2 - .1, L / 2 + .1, 0, .16, 0, .7, lime2, skip='bd'); k.span(-L / 2 - .25, L / 2 + .25, 0, .3, 6.95, 7.25, lime2, skip='b')
            n = 10 if s in 'fb' else 2
            for i in range(n):
                u = -L / 2 + L * (i + .5) / n
                with k.at(u, 0, 5.05): arch_win(k, 1.1, 1.6, 0, marble, n=3, sill=s == 'f')
                if s != 'f':
                    with k.at(u, 0, 1.5): arch_win(k, 1.3, 2.6, 0, lime2, n=4)
            if s == 'f':
                cols = ('#8F3B2E', '#2B6C78', '#B98232', '#5A6B3A', '#6A4467')
                for i in range(10):
                    u = -L / 2 + L * (i + .5) / 10; c = cols[i % 5]
                    with k.at(u, 0, .05): arch_win(k, 3.1, 4.1, 0, lime2, P.shop if i % 3 else dk, .3, 6)
                    k.span(u - 1.5, u + 1.5, .06, .9, 0, .85, P.wood_d, skip='bd'); k.face([(u + 1.5, .95, .85), (u - 1.5, .95, .85), (u - 1.5, .2, 1.25), (u + 1.5, .2, 1.25)], P.wood)
                    for sx in ((-1.02, -.34, .34, 1.02) if k.hi else (0,)):   # spice mounds, lamps, rolls of cloth
                        q = Mat(PAINT, ('#C9782C', '#B8412F', '#D9B348', '#7C8B3C', '#8E5A7A')[(i + int(sx * 3)) % 5]); k.lathe_at(u + sx, .58, .95, [(.3, 0), (.3, .12), (0, .42)], 6, q, crease=20) if i % 2 else k.box((u + sx, .55, 1.2), (.5, .5, .34), q)
                    m = Mat(FABRIC, c); k.face([(u + 1.7, 1.7, 3.0), (u - 1.7, 1.7, 3.0), (u - 1.7, .3, 3.6), (u + 1.7, .3, 3.6)], m); k.face([(u - 1.7, 1.7, 3.0), (u + 1.7, 1.7, 3.0), (u + 1.7, .3, 3.6), (u - 1.7, .3, 3.6)], m.dark(.6)); k.face([(u + 1.7, 1.7, 2.78), (u - 1.7, 1.7, 2.78), (u - 1.7, 1.7, 3.0), (u + 1.7, 1.7, 3.0)], m.dark(1.15))
                    if k.hi:
                        for x in (-.8, .8): k.beam((u + x, 1.0, 3.25), (u + x, 1.0, 2.75), .02, .02, P.iron, caps=False); k.lathe_at(u + x, 1.0, 2.35, [(0, 0), (.15, .2), (.05, .4)], 5, Mat(EMIT, ('#F2B45A', '#7FC4C0', '#E88A6A')[(i + (x > 0)) % 3]))
    k.span(-22, 22, -5.5, 5.5, 7.1, 7.2, lead, skip='d')
    for x in range(-2, 3):
        with k.at(x * 8.5, 0, 7.2): dome(k, 3.3, 2.0, 12, lead, drum=.45)
    for x in range(-2, 2):
        for y in (-3.6, 3.6):
            with k.at(x * 8.5 + 4.25, y, 7.2): dome(k, 1.3, .9, 7, lead, drum=.25, ribs=False, fin=False)


@model('Land_BazaarGate', cat='landmark')
def gate(k):
    """Portal across the +-9.8 m wide east entrance; passage runs along x."""
    for sy in (-1, 1): k.span(-1.6, 1.6, sy * 7.2 - 2.6, sy * 7.2 + 2.6, 0, 9.0, lime, skip='td'); k.span(-1.8, 1.8, sy * 7.2 - 2.8, sy * 7.2 + 2.8, 0, .9, lime2); k.span(-1.9, 1.9, sy * 7.2 - 2.9, sy * 7.2 + 2.9, 9.0, 9.4, lime2)
    n = 10 if k.hi else 5; r = 4.6; z0 = 3.6; f = lambda i: (-r * math.cos(math.pi * i / n), z0 + r * .8 * math.sin(math.pi * i / n))
    for i in range(n):
        (y0, a), (y1, b) = f(i), f(i + 1)
        k.face([(1.7, y0, a), (1.7, y1, b), (1.7, y1, 9.4), (1.7, y0, 9.4)], lime); k.face([(-1.7, y1, b), (-1.7, y0, a), (-1.7, y0, 9.4), (-1.7, y1, 9.4)], lime); k.face([(-1.7, y0, a), (-1.7, y1, b), (1.7, y1, b), (1.7, y0, a)], marble.dark(.8))
        if k.hi: k.face([(1.78, y0, a), (1.78, y1, b), (1.78, y1 * 1.1, b + (b - z0) * .12 + .15), (1.78, y0 * 1.1, a + (a - z0) * .12 + .15)], marble if i % 2 else Mat(STONE, '#A4513F'))
    k.span(-1.9, 1.9, -4.7, 4.7, 9.4, 9.8, lime2); k.face([(1.7, -4.4, 9.8), (1.7, 4.4, 9.8), (1.7, 0, 11.6)], lime); k.face([(-1.7, 4.4, 9.8), (-1.7, -4.4, 9.8), (-1.7, 0, 11.6)], lime)
    for sy in (-1, 1): q = [(1.95, 0, 11.75), (-1.95, 0, 11.75), (-1.95, sy * 4.8, 9.8), (1.95, sy * 4.8, 9.8)]; k.face(q if sy < 0 else q[::-1], lead)
    with k.at(1.72, 0, 0, rz=-90):
        k.span(-3.4, 3.4, 0, .1, 7.7, 8.8, Mat(PMETAL, '#7A2C24'), bevel=.02, skip='b'); k.lettering(0, 8.25, 5.8, .55, .12, gild, 'KAPALI ÇARŞI')
        for sx in (-7.2, 7.2):
            with k.at(sx, -.1, 1.6): arch_win(k, 2.2, 4.6, 0, marble, Mat(PAINT, '#3F6E78'), .24)
            k.lathe_at(sx, -1.7, 9.4, [(1.7, 0), (1.7, .5), (1.2, 1.4), (0, 1.9)], 12, lead, crease=40)


@model('Land_PierPavilion', cat='landmark', lods=3)
def pav(k):
    """Neo-classical pier pavilion 10 x 11 m, front and back glazed."""
    if k.far:
        k.span(-4.7, 4.7, -5.2, 5.2, 0, 4.85, white, skip='d')
        k.hip(9.4, 10.4, 4.85, 1.0, .6, Mat(TILE, '#4F8583'), fascia=.2)
        dome(k, 2.7, 1.8, 8, lead, z=6.2, drum=1.2, ribs=False, fin=False)
        return
    for s in 'fblr':
        ctx, L = k.side(s, 9.4, 10.4)
        with ctx:
            k.wall(-L / 2, L / 2, 0, 4.7, white); n = 5; k.span(-L / 2 - .1, L / 2 + .1, 0, .12, 0, .5, lime2, skip='bd'); k.span(-L / 2 - .3, L / 2 + .3, 0, .35, 4.55, 4.85, marble, skip='b')
            for i in range(n):
                u = -L / 2 + L * (i + .5) / n
                with k.at(u, 0, .55 if i != 2 else .1): arch_win(k, 1.25, 2.9 if i != 2 else 3.35, 0, Mat(PLASTER, '#4F9694'), P.glass if i != 2 else P.wood_d)
                if i < n - 1: k.span(u + L / n / 2 - .13, u + L / n / 2 + .13, 0, .16, .5, 4.55, marble, skip='bd')
    k.hip(9.4, 10.4, 4.85, 1.0, .6, Mat(TILE, '#4F8583'), fascia=.2)
    k.prism([(2.5 * math.cos(TAU * (i + .5) / 8), 2.5 * math.sin(TAU * (i + .5) / 8)) for i in range(8)], 5.0, 6.4, white, lead)
    for i, a, x, y, rz in ring(k, 8, 2.32):
        with k.at(x, y, 5.75, rz): k.pane(-.6, .6, 0, .5, .01)
    with k.at(0, 0, 6.4): dome(k, 2.7, 1.8, 16, lead, drum=.05)


@model('Land_PierHall', cat='building', lods=3)
def hall(k):
    """Ferry terminal 11 x 10 m with a deep canopy."""
    b = PC('#1F5F86')
    if k.far:
        k.span(-5.3, 5.3, -4.8, 4.8, 0, 4.6, white, skip='d')
        k.hip(10.6, 9.6, 4.6, 1.5, 1.0, P.tile, soffit=P.white, fascia=.2)
        k.span(-.9, .9, -.9, .9, 5.7, 7.3, white); k.lathe([(1.35, 7.3), (0, 8.6)], 4, P.tile, start=math.pi / 4, smooth=False)
        return
    for s in 'fblr':
        ctx, L = k.side(s, 10.6, 9.6)
        with ctx:
            ws = [(u, 1.0, 1.9, 2.0, 'pvc2') for u in ((-3.4, 3.4) if s in 'fb' else (-3, 0, 3))]; k.wall(-L / 2, L / 2, 0, 4.6, white, [k.hole(*q[:4]) for q in ws] + ([(-1.4, 1.4, .05, 2.9)] if s in 'fb' else [])); [k.window(*q, frame=P.white, trim=b) for q in ws]; k.span(-L / 2 - .05, L / 2 + .05, 0, .06, 0, .7, b, skip='b') if s in 'lr' else None
            if s in 'fb': k.door(0, 2.8, 2.85, b, v=.05, leafs=2); k.span(-3.2, 3.2, 0, .14, 3.4, 4.15, b, bevel=.02, skip='b'); k.lettering(0, 3.78, 3.6, .42, .15, P.white, 'İSKELE')
    k.hip(10.6, 9.6, 4.6, 1.5, 1.0, P.tile, soffit=P.white, fascia=.2); k.span(-.9, .9, -.9, .9, 5.7, 7.2, white); [k.span(-1.0 - e, 1.0 + e, -1.0 - e, 1.0 + e, 7.2 + e * .0, 7.35, b) for e in (.1,)]; k.lathe([(1.35, 7.35), (0, 8.6)], 4, P.tile, start=math.pi / 4, smooth=False)


@model('Fair_Stage', cat='fair', lods=3, ao=2.5)
def stage(k):
    st = P.galv
    if k.far:
        k.span(-6.05, 6.05, -9.05, 9.05, 0, 1.1, Mat(PAINT, '#2C3036'), skip='d', top=deck_d)
        for x in (-5.5, 5.5):
            for y in (-8.4, 8.4): k.beam((x, y, 1.1), (x, y, 7.6), .4, .4, st, caps=False)
        k.span(-6.2, 6.2, -9.2, 9.2, 7.6, 9.4, Mat(FABRIC, '#8E3B6B'))
        k.span(5.0, 5.2, -7.6, 7.6, 1.3, 7.2, Mat(FABRIC, '#26313F'))
        return
    k.span(-6, 6, -9, 9, 0, .95, Mat(PAINT, '#2C3036'), skip='d'); k.span(-6.05, 6.05, -9.05, 9.05, .95, 1.1, deck_d)
    for x in (-5.5, 5.5):
        for y in (-8.4, 8.4): truss(k, (x, y, 1.1), (x, y, 7.6), .5, st); k.span(x - .45, x + .45, y - .45, y + .45, 1.1, 1.2, P.dark)
    for y in (-8.4, 8.4): truss(k, (-5.5, y, 7.6), (5.5, y, 7.6), .5, st)
    for x in (-5.5, 5.5): truss(k, (x, -8.4, 7.6), (x, 8.4, 7.6), .5, st)
    n = 8 if k.hi else 4   # vaulted fabric roof
    for i in range(n):
        a0, a1 = math.pi * i / n, math.pi * (i + 1) / n; p = lambda a: (-6.2 * math.cos(a), 8.0 + 1.9 * math.sin(a)); (x0, z0), (x1, z1) = p(a0), p(a1); m = Mat(FABRIC, '#8E3B6B' if i % 2 else '#E8DFCB')
        k.face([(x0, 9.2, z0), (x0, -9.2, z0), (x1, -9.2, z1), (x1, 9.2, z1)], m); k.face([(x1, 9.2, z1 - .05), (x1, -9.2, z1 - .05), (x0, -9.2, z0 - .05), (x0, 9.2, z0 - .05)], m.dark(.6))
    k.span(5.0, 5.2, -7.6, 7.6, 1.3, 7.2, Mat(FABRIC, '#26313F')); [k.span(4.9, 5.0, y - 1.5, y + 1.5, 2.6, 5.8, Mat(EMIT, c), skip='r') for y, c in ((-4, '#5AA8B8'), (0, '#E3B04B'), (4, '#C65A6E'))]
    for y in (-7.4, 7.4): [k.box((-4.6, y, 1.65 + i * 1.05), (1.1, 1.0, 1.0), P.dark, bevel=.05) for i in range(3)]; [k.lathe_at(0, 0, 0, [(0, 0)], 3, P.dark) for _ in ()]
    if k.hi:
        for y in (-6, -3.6, -1.2, 1.2, 3.6, 6): k.beam((-5.5, y, 7.3), (-5.2, y, 6.9), .3, .3, P.dark); k.box((-5.16, y, 6.82), (.12, .22, .22), Mat(EMIT, '#FFE2AE'))
        for y in (-4.5, 4.5): k.box((-3.6, y, 1.3), (.8, 1.1, .4), P.dark, bevel=.04)
        k.beam((-3.2, 0, 1.1), (-3.2, 0, 2.6), .04, .04, P.dark); k.box((-3.2, 0, 2.65), (.1, .1, .18), P.chrome)
    for i in range(4): k.span(-7.6 + i * .4, -6.0, -1.6, 1.6, i * .26, i * .26 + .26, P.dark)


def truss(k, a, b, w, m):
    a, b = Vector(a), Vector(b); d = (b - a); L = d.length; d.normalize(); u = Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((1, 0, 0)); r = d.cross(u).normalized() * w / 2; u = r.cross(d).normalized() * w / 2
    if not k.hi: k.beam(a, b, w * .8, w * .8, Mat(m.cls, mix(m.col, '#7f8a90', .5)), caps=False); return
    c = [r + u, r - u, -r - u, -r + u]; [k.beam(a + q, b + q, .07, .07, m, caps=False) for q in c]; n = max(2, int(L / (w * 1.7)))
    for i in range(n):
        for j in range(4):
            p, q = (c[j], c[(j + 1) % 4]) if i % 2 else (c[(j + 1) % 4], c[j]); k.beam(a + d * L * i / n + p, a + d * L * (i + 1) / n + q, .035, .035, m, caps=False)


@model('Fair_Stall', cat='fair', lods=3)
def stall(k):
    """Festival stall 4.2 x 2.4 m with a striped tent roof (tint slot 2)."""
    a = Mat(FABRIC, '#B8362B', 2); cr = Mat(FABRIC, '#EFE8D8')
    if k.far:
        k.span(-2.1, 2.1, -1.2, 1.2, 0, 1.06, P.wood_l, skip='d')
        [k.beam((x, y, 0), (x, y, 2.5), .08, .08, P.wood_d, caps=False) for x in (-2.02, 2.02) for y in (-1.12, 1.12)]
        W2, D2, z0, z1 = 2.45, 1.6, 2.5, 3.55; per = [(-W2, D2), (W2, D2), (W2, -D2), (-W2, -D2)]
        for i in range(4):
            p0, p1 = per[i], per[(i + 1) % 4]; k.face([(*p1, z0), (*p0, z0), (0, 0, z1)], a if i % 2 == 0 else cr)
        return
    k.span(-2.1, 2.1, -1.2, 1.2, 0, .12, deck_d, skip='d')
    for s, L in (('f', 4.2), ('l', 2.4), ('r', 2.4)):
        with k.side(s, 4.2, 2.4)[0]: k.span(-L / 2, L / 2, -.35 if s == 'f' else -.08, 0, .12, 1.0, P.wood_l, skip='d'); k.span(-L / 2 - .08, L / 2 + .08, -.5 if s == 'f' else -.12, .12, 1.0, 1.08, P.wood, bevel=.02); [k.span(-L / 2 + .1 + i * (L - .2) / 6, -L / 2 + .14 + i * (L - .2) / 6, 0, .012, .15, .98, P.wood_d, skip='bd') for i in range(7)] if k.hi else None
    k.span(-2.1, 2.1, -1.2, -1.14, .12, 2.5, cr)
    for x in (-2.02, 2.02):
        for y in (-1.12, 1.12): k.span(x - .05, x + .05, y - .05, y + .05, 0, 2.6, P.wood_d, skip='d')
    W2, D2, z0, z1 = 2.45, 1.6, 2.5, 3.55; per = [(-W2, D2), (W2, D2), (W2, -D2), (-W2, -D2)]; idx = 0
    for i in range(4):
        (x0, y0), (x1, y1) = per[i], per[(i + 1) % 4]; n = (8 if i % 2 == 0 else 5) if k.hi else 1
        for j in range(n):
            q = [(x0 + (x1 - x0) * t, y0 + (y1 - y0) * t) for t in (j / n, (j + 1) / n)]; m = a if idx % 2 == 0 else cr; idx += 1
            k.face([(*q[1], z0), (*q[0], z0), (0, 0, z1)], m); k.face([(*q[0], z0), (*q[1], z0), (0, 0, z1)], m.dark(.6)); k.face([(*q[1], z0 - .26), (*q[0], z0 - .26), (*q[0], z0), (*q[1], z0)], m); k.face([(*q[0], z0 - .26), (*q[1], z0 - .26), (*q[1], z0), (*q[0], z0)], m.dark(.7))
    k.lathe_at(0, 0, z1 - .05, [(.06, 0), (.1, .12), (0, .3)], 6, P.gold)
    if k.hi:
        for i in range(6): k.box((-1.6 + i * .62, .95, 1.22), (.42, .36, .24), Mat(PAINT, ('#C9782C', '#B8412F', '#D9B348', '#6E8B4A', '#D9A0A0', '#7FA6B0')[i]), bevel=.05)
        for i in range(7): x = -2.1 + i * .7; k.box((x, 1.66, 2.2), (.09, .09, .11), P.lamp)
        for z in (1.5, 2.0): k.span(-1.8, 1.8, -1.14, -.85, z, z + .05, P.wood); [k.box((-1.5 + i * .6, -1.0, z + .17), (.3, .22, .24), Mat(PAINT, ('#5E8FA8', '#C98A4B', '#B8595B')[i % 3])) for i in range(6)]


@model('Fair_WheelBase', cat='fair', lods=3)
def wbase(k):
    m = Mat(PMETAL, '#E4DFD2')
    if k.far:
        k.span(-4.4, 4.4, -3.3, 3.3, 0, .35, P.concrete, skip='d')
        for y in (-1, 1):
            for x in (-3.5, 3.5): k.beam((x, y * 2.6, .3), (0, y * 1.35, 13.5), .55, .45, m, caps=False)
        k.cyl((0, -1.4, 13.5), (0, 1.4, 13.5), .3, .3, 6, P.dark)
        return
    k.span(-4.4, 4.4, -3.3, 3.3, 0, .3, P.concrete, bevel=.05)
    for y in (-1, 1):
        for x in (-3.5, 3.5): k.beam((x, y * 2.6, .3), (0, y * 1.35, 13.5), .55, .45, m); k.box((x, y * 2.6, .42), (1.0, 1.0, .25), P.dark)
        k.beam((-1.95, y * 2.05, 6.2), (1.95, y * 2.05, 6.2), .3, .3, m); k.beam((-2.7, y * 2.3, 3.3), (1.0, y * 1.7, 9.6), .16, .16, m); k.beam((2.7, y * 2.3, 3.3), (-1.0, y * 1.7, 9.6), .16, .16, m)
        with k.at(0, y * 1.35, 13.5, rx=-90 * y): k.lathe([(.95, -.1), (.95, .3), (.5, .5), (0, .5)], 14 if k.hi else 8, red, crease=30)
    k.cyl((0, -1.4, 13.5), (0, 1.4, 13.5), .3, .3, 8 if k.hi else 6, P.dark)
    # boarding platform and ticket booth
    k.span(-2.4, 2.4, -1.4, 1.4, .3, 1.15, deck_d); [k.span(2.4 + i * .4, 2.8 + i * .4, -1.2, 1.2, .3, .95 - i * .22, deck) for i in range(3)]; k.rail_run([(-2.3, 1.3), (2.3, 1.3)], 1.15, .9, m); k.rail_run([(-2.3, -1.3), (2.3, -1.3)], 1.15, .9, m)


@model('Fair_WheelRing', cat='fair', lods=3)
def wring(k):
    """Spinning ring in the x / z plane, 10.5 m radius, twelve gondolas."""
    m = Mat(PMETAL, '#E4DFD2'); R = 10.5; cols = ('#B8362B', '#2B8583', '#D9A032', '#6B4C8A')
    if k.far:
        n = 12; c = lambda i, r, y: (r * math.cos(TAU * i / n), y, r * math.sin(TAU * i / n))
        for y in (-.75, .75): [k.beam(c(i, R, y), c(i + 1, R, y), .24, .24, m, caps=False, up=(0, 1, 0)) for i in range(n)]
        for i in range(6): a = TAU * i / 6; k.beam((-R * math.cos(a), 0, -R * math.sin(a)), (R * math.cos(a), 0, R * math.sin(a)), .18, .18, m, caps=False, up=(0, 1, 0))
        for i in range(12): a = TAU * i / 12; k.box((R * math.cos(a), 0, R * math.sin(a) - .75), (1.3, 1.3, 1.4), Mat(PMETAL, cols[i % 4]))
        return
    n = 24 if k.hi else 12
    c = lambda i, r, y: (r * math.cos(TAU * i / n), y, r * math.sin(TAU * i / n))
    for y in (-.75, .75):
        for r in ((R, 8.2) if k.hi else (R,)): [k.beam(c(i, r, y), c(i + 1, r, y), .16, .16, m, caps=False, up=(0, 1, 0)) for i in range(n)]
        for i in range(12): a = TAU * i / 12; k.beam((.5 * math.cos(a), y, .5 * math.sin(a)), (R * math.cos(a), y, R * math.sin(a)), .1, .1, m, caps=False, up=(0, 1, 0))
        if k.hi: [k.beam(c(i, 8.2, y), c(i + 1, R, y) if i % 2 else c(i - 1 + 2, R, y), .06, .06, m, caps=False, up=(0, 1, 0)) for i in range(n)]
    with k.at(0, 0, 0, rx=-90): k.lathe([(0, -.95), (.85, -.95), (.85, .95), (0, .95)], 14 if k.hi else 8, red, crease=20)
    for i in range(12):
        a = TAU * i / 12; g = Mat(PMETAL, cols[i % 4])
        with k.at(R * math.cos(a), 0, R * math.sin(a)):
            k.beam((0, -.8, 0), (0, .8, 0), .12, .12, P.dark); k.lathe_at(0, 0, -1.45, [(.35, 0), (.78, .12), (.85, .75), (.8, .8)], 10 if k.hi else 6, g, crease=40); k.lathe_at(0, 0, -.3, [(.92, 0), (.9, .08), (0, .42)], 10 if k.hi else 6, g.dark(1.12), crease=40); k.lathe_at(0, 0, -.72, [(.74, 0), (.0, .0)], 8 if k.hi else 5, dk)
            if k.hi: [k.beam((.76 * math.cos(q), .76 * math.sin(q), -.7), (.76 * math.cos(q), .76 * math.sin(q), -.25), .05, .05, P.white, caps=False) for q in [TAU * j / 5 for j in range(5)]]
    if k.hi: [k.box(c(i, R + .12, 0), (.14, .14, .14), P.lamp) for i in range(24)]


@model('Look_Tower', cat='landmark', lods=3)
def look(k):
    """Timber lookout 5.6 m square, deck top at 4.33; stair climbs from -x exactly on the collider steps."""
    p = deck_d
    if k.far:
        for sx in (-2.4, 2.4):
            for sy in (-2.4, 2.4): k.span(sx - .19, sx + .19, sy - .19, sy + .19, 0, 7.0, p, skip='d')
        k.span(-2.85, 2.85, -2.85, 2.85, 3.95, 4.33, deck)
        k.hip(5.4, 5.4, 6.95, 1.5, .55, P.tile, soffit=deck, fascia=.16)
        k.beam((-10.5, 0, 0), (-2.85, 0, 4.1), 2.1, .28, deck)
        return
    for sx in (-2.4, 2.4):
        for sy in (-2.4, 2.4): k.span(sx - .19, sx + .19, sy - .19, sy + .19, 0, 7.0, p, bevel=.03, skip='d'); k.span(sx - .32, sx + .32, sy - .32, sy + .32, 0, .35, P.concrete, bevel=.04)
    for s in 'fbr':
        with k.side(s, 4.8, 4.8)[0]: k.beam((-2.3, -.02, .5), (2.3, -.02, 3.8), .14, .1, p); k.beam((2.3, -.1, .5), (-2.3, -.1, 3.8), .14, .1, p)
    k.span(-2.8, 2.8, -2.8, 2.8, 3.95, 4.18, p); n = 14 if k.hi else 1
    for i in range(n): a, b = -2.85 + 5.7 * i / n, -2.85 + 5.7 * (i + 1) / n; k.span(a + .02, b - .02, -2.85, 2.85, 4.18, 4.33, deck if i % 3 else deck.dark(1.1), skip='d')
    for q in (((2.7, -2.7), (2.7, 2.7)), ((2.7, 2.7), (-2.7, 2.7)), ((-2.7, -2.7), (2.7, -2.7)), ((-2.7, 2.7), (-2.7, 1.15)), ((-2.7, -1.15), (-2.7, -2.7))):
        (x0, y0), (x1, y1) = q; k.beam((x0, y0, 5.35), (x1, y1, 5.35), .12, .1, p); k.beam((x0, y0, 4.85), (x1, y1, 4.85), .06, .08, p); L = math.hypot(x1 - x0, y1 - y0); m = max(1, int(L / 1.3)); [k.span(x - .05, x + .05, y - .05, y + .05, 4.33, 5.32, p, skip='td') for x, y in [(x0 + (x1 - x0) * i / m, y0 + (y1 - y0) * i / m) for i in range(m + 1)]]
    k.hip(5.4, 5.4, 6.95, 1.5, .55, P.tile, soffit=deck, fascia=.16); k.lathe_at(0, 0, 8.4, [(.1, 0), (.14, .15), (0, .5)], 6, P.gold)
    for st in range(14): x = -2.8 - (14 - st) * .55; z = (st + 1) / 14 * 4.1 - .15; k.span(x - .31, x + .31, -1.05, 1.05, z + .03, z + .13, deck)
    for sy in (-1.08, 1.08):
        k.beam((-10.6, sy, -.05), (-2.85, sy, 4.0), .1, .32, p); k.beam((-10.4, sy, 1.15), (-2.8, sy, 5.2), .09, .09, p); [k.beam((-10.3 + i * 1.5, sy, .1 + i * .78), (-10.3 + i * 1.5, sy, 1.2 + i * .8), .08, .08, p, caps=False) for i in range(6)]


@model('Prop_PicnicTable', cat='street', lods=3)
def picnic(k):
    if k.far: k.box((0, 0, .81), (2.4, 1.1, .08), deck); [k.box((0, y, .47), (2.4, .32, .07), deck) for y in (-.85, .85)]; return
    for i in range(4 if k.hi else 1): w = 1.1 / (4 if k.hi else 1); y = -.55 + w * (i + .5); k.box((0, y, .81), (2.4, w - .03, .07), deck if i % 2 else deck.dark(1.08))
    for y in (-.85, .85): k.box((0, y, .47), (2.4, .32, .07), deck)
    for x in (-.85, .85):
        for s in (-1, 1): k.beam((x, s * .85, 0), (x, s * .22, .77), .09, .09, deck_d)
        k.beam((x, -.95, .4), (x, .95, .4), .09, .1, deck_d); k.beam((x, -.5, .74), (x, .5, .74), .09, .08, deck_d)


@model('Prop_Campfire', cat='street', lods=3)
def fire(k):
    if k.far:
        k.lathe([(1.15, 0), (1.15, .22), (0, .14)], 7, P.rock)
        k.lathe_at(0, 0, .20, [(.3, 0), (0, .82)], 5, Mat(EMIT, '#F08A2C'))
        return
    for i, a, x, y, rz in ring(k, 9 if k.hi else 6, 1.1): k.lathe_at(x, y, 0, [(.26, 0), (.30, .15), (.20, .28), (0, .32)], 6 if k.hi else 5, P.rock)
    k.lathe([(.95, .02), (0, .06)], 10 if k.hi else 6, Mat(SOIL, '#2A2522')); [k.beam((.55 * math.cos(a), .55 * math.sin(a), .1), (-.12 * math.cos(a), -.12 * math.sin(a), .7), .13, .13, P.wood_d) for i, a, *_ in ring(k, 5 if k.hi else 3, 1)]
    for r, h, c in ((.3, .85, '#F08A2C'), (.17, .6, '#FFD36A')): k.lathe_at(.02, 0, .25, [(r * .6, 0), (r, h * .3), (r * .45, h * .7), (0, h)], 6 if k.hi else 4, Mat(EMIT, c))


@model('Prop_Parasol', cat='street', lods=3)
def parasol(k):
    """Cafe table, two stools and an octagonal parasol (tint slot 2)."""
    a = Mat(FABRIC, '#2B8583', 2); r = 1.55
    if k.far:
        k.cyl((0, 0, 0), (0, 0, 2.75), .05, .04, 4, P.wood_l, caps='')
        k.lathe([(.72, .72), (.72, .78), (0, .78)], 6, Mat(PAINT, '#E6E0D2'))
        n = 6
        for i in range(n):
            t0, t1 = TAU * i / n, TAU * (i + 1) / n; p, q = (r * math.cos(t0), r * math.sin(t0)), (r * math.cos(t1), r * math.sin(t1)); m = a if i % 2 else Mat(FABRIC, '#EFE8D8'); k.face([(*p, 2.35), (*q, 2.35), (0, 0, 2.85)], m)
        return
    k.lathe([(.42, 0), (.42, .05), (.06, .1), (.05, .7), (.72, .72), (.72, .78), (0, .78)], 12 if k.hi else 8, Mat(PAINT, '#E6E0D2'), crease=30); k.beam((0, 0, .7), (0, 0, 2.75), .05, .05, P.wood_l, caps=False); n = 8
    for i in range(n):
        t0, t1 = TAU * i / n, TAU * (i + 1) / n; p, q = (r * math.cos(t0), r * math.sin(t0)), (r * math.cos(t1), r * math.sin(t1)); m = a if i % 2 else Mat(FABRIC, '#EFE8D8'); k.face([(*p, 2.35), (*q, 2.35), (0, 0, 2.85)], m); k.face([(*q, 2.35), (*p, 2.35), (0, 0, 2.85)], m.dark(.6)); k.face([(*p, 2.18), (*q, 2.18), (*q, 2.35), (*p, 2.35)], m); k.face([(*q, 2.18), (*p, 2.18), (*p, 2.35), (*q, 2.35)], m.dark(.6))
    for x, y in ((1.0, .1), (-1.0, -.1)): k.span(x - .2, x + .2, y - .2, y + .2, .42, .47, P.wood_l, bevel=.02); [k.beam((x + sx * .16, y + sy * .16, .43), (x + sx * .2, y + sy * .2, 0), .035, .035, P.dark, caps=False) for sx in (-1, 1) for sy in (-1, 1)]


@model('Prop_Sailboat', cat='vehicle')
def boat(k):
    h = Mat(PMETAL, '#ECE8DE'); st = [(-3.4, .95, .5), (-1.4, 1.22, .55), (.8, 1.15, .6), (2.6, .68, .72), (3.9, .06, .88)]; stripe = Mat(PMETAL, '#23506F', 2)
    for (y0, w0, z0), (y1, w1, z1) in zip(st, st[1:]):
        for s in (-1, 1):
            for (a, b, m) in ((0, .55, h), (.55, .75, stripe), (.75, 1, h)):
                f = lambda w, z, t: (s * w * (.55 + .45 * t ** .5), -.35 + (z + .35) * t); q = [(f(w0, z0, a)[0], y0, f(w0, z0, a)[1]), (f(w1, z1, a)[0], y1, f(w1, z1, a)[1]), (f(w1, z1, b)[0], y1, f(w1, z1, b)[1]), (f(w0, z0, b)[0], y0, f(w0, z0, b)[1])]; k.face(q if s < 0 else q[::-1], m) if False else k.face(q[::-1] if s < 0 else q, m)
        k.face([(-w0, y0, z0 - .06), (w0, y0, z0 - .06), (w1, y1, z1 - .06), (-w1, y1, z1 - .06)], deck)
        [k.beam((s * w0, y0, z0), (s * w1, y1, z1), .08, .08, P.wood, caps=False) for s in (-1, 1)]
    k.face([(.52, -3.4, -.35), (-.52, -3.4, -.35), (-.95, -3.4, .5), (.95, -3.4, .5)], h) if False else k.face([(-.52, -3.4, -.35), (.52, -3.4, -.35), (.95, -3.4, .5), (-.95, -3.4, .5)], h)
    k.span(-.62, .62, -1.1, 1.5, .5, 1.0, h, bevel=.1, skip='d'); [k.face([(sx * .63, -.7, .68), (sx * .63, 1.1, .68), (sx * .63, 1.1, .88), (sx * .63, -.7, .88)][::sx], P.glass) for sx in (-1, 1)]; k.span(-.6, .6, -2.9, -1.3, .3, .5, deck_d)
    k.beam((0, .5, .9), (0, .5, 7.4), .1, .1, P.chrome); k.beam((0, .5, 1.75), (0, -2.7, 1.7), .08, .08, P.chrome); sail = Mat(FABRIC, '#EFE9DA'); n = 5 if k.hi else 2
    def tri(P0, P1, P2, bel):   # luff bottom, luff top, clew; belly gives the sail its wind
        for i in range(n):
            t0, t1 = i / n, (i + 1) / n; g = lambda t, u: tuple(P0[j] + (P1[j] - P0[j]) * t + (P2[j] - P0[j]) * u * (1 - t) + (bel * math.sin(math.pi * u) * (1 - t) if j == 0 else 0) for j in range(3))
            for u0, u1 in ((0, .5), (.5, 1)): q = [g(t0, u0), g(t0, u1), g(t1, u1), g(t1, u0)]; k.face(q, sail); k.face(q[::-1], sail)
    tri((0, .42, 1.85), (0, .45, 7.2), (0, -2.6, 1.8), .35); tri((0, .7, 1.6), (0, .6, 6.4), (0, 3.6, 1.1), .3); k.beam((0, 3.85, .85), (0, .5, 6.9), .02, .02, P.chrome, caps=False); k.beam((0, -3.3, .5), (0, .5, 7.3), .02, .02, P.chrome, caps=False)
    k.beam((0, -3.42, -.2), (0, -3.5, .75), .06, .3, P.wood_d)


@model('Ind_Workshop', cat='industrial')
def workshop(k):
    """15 x 10 m trade hangar: brick base, corrugated upper wall, shutter, office door, sawtooth light strip."""
    c = Mat(PMETAL, '#8FA0A6', 1); w, d = 15, 10
    for s in 'fblr':
        ctx, L = k.side(s, w, d)
        with ctx:
            op = [(-4.6, 1.2, 0, 4.2)] if s == 'f' else []; ws = [(4.6, 1.3, 2.2, 1.3, 'pvc2')] if s == 'f' else [(u, 3.6, 2.4, 1.0, 'pvc3') for u in ((-4.5, 0, 4.5) if s == 'b' else (-2.4, 2.4))]
            k.wall(-L / 2, L / 2, 0, 6.0, c, op + [k.hole(*q[:4]) for q in ws]); [k.window(*q, frame=P.dark) for q in ws]
            for a, b in (((-L / 2 - .06, -4.6), (1.2, L / 2 + .06)) if s == 'f' else ((-L / 2 - .06, L / 2 + .06),)): k.span(a, b, 0, .1, 0, 1.05, P.brick, skip='bd')
            if k.hi:
                n = int(L / .5); [k.span(x - .05, x + .05, 0, .05, 1.05, 5.9, c.dark(.86), skip='bd') for x in [-L / 2 + .25 + i * .5 for i in range(n)] if not any(a - .1 < x < b + .1 for a, b, *_ in (op + [k.hole(*q[:4]) for q in ws]))]
            if s == 'f':
                k.shutter(-1.7, 5.8, 4.2, P.galv); k.span(-4.8, 1.4, 0, .12, 4.2, 4.45, P.yellow, skip='b'); k.door(2.5, 1.0, 2.1, P.dark); k.span(-4.4, 4.4, .02, .2, 4.75, 5.65, Mat(PMETAL, '#B0762C', 2), bevel=.03); k.lettering(0, 5.2, 5.4, .5, .21, P.white, 'OTO SANAYİ'); k.span(-5.0, -4.6, 0, .2, 0, 1.2, P.yellow, skip='bd'); k.span(1.2, 1.6, 0, .2, 0, 1.2, P.yellow, skip='bd')
    k.gable(w, d, 6.0, 1.3, .35, Mat(PMETAL, '#6E7F86'), c, verge=.3)
    for x in (-4.5, 0, 4.5): k.lathe_at(x, 0, 7.2, [(.35, 0), (.35, .3), (.55, .4), (.5, .75), (0, .9)], 10, P.galv, crease=30)
    if k.hi: k.ac(6.6, 3.2) if 0 else None; [k.lathe_at(-6.7 + i * .72, 5.55, 0, [(.32, 0), (.32, .22), (.16, .22), (.16, .02)], 10, P.rubber, crease=20) for i in range(2)]


@model('Track_Gantry', cat='street')
def gantry(k):
    for x in (-6.2, 6.2): truss(k, (x, 0, 0), (x, 0, 5.4), .5, P.galv); k.span(x - .7, x + .7, -.7, .7, 0, .35, P.concrete, bevel=.05)
    truss(k, (-6.2, 0, 5.4), (6.2, 0, 5.4), .5, P.galv); k.span(-5.6, 5.6, -.34, .34, 4.95, 6.05, P.dark, bevel=.04)
    n = 14
    for s in (0, 180):
        with k.at(0, 0, 0, rz=s):
            for i in range(n):
                for j in range(2): x = -5.4 + 10.8 * i / n; k.face([(x + 10.8 / n, .355, 4.99 + j * .13), (x, .355, 4.99 + j * .13), (x, .355, 5.12 + j * .13), (x + 10.8 / n, .355, 5.12 + j * .13)], P.white if (i + j) % 2 else dk)
            k.lettering(0, 5.65, 3.4, .5, .36, P.white, 'START'); [k.box((x, .4, 5.65), (.36, .1, .36), Mat(EMIT, '#E25440')) for x in (-4.4, -3.7, 3.7, 4.4)]


@model('Street_HighwayGantry', cat='street', lods=3)
def hgantry(k):
    """Overhead sign across a 16.4 m road running along x; signs face +x and -x."""
    g = Mat(PMETAL, '#1E6B45'); b = Mat(PMETAL, '#22588F')
    if k.far:
        for y in (-8.2, 8.2): k.cyl((0, y, 0), (0, y, 7.6), .22, .16, 4, P.galv, caps='')
        k.beam((0, -8.2, 7.0), (0, 8.2, 7.0), .5, .5, P.galv, caps=False)
        k.span(-.4, .4, -6.4, -.8, 5.7, 7.7, g); k.span(-.4, .4, .7, 5.7, 5.7, 7.7, b)
        return
    for y in (-8.2, 8.2): k.cyl((0, y, 0), (0, y, 7.6), .22, .16, 8 if k.hi else 5, P.galv); k.span(-.5, .5, y - .5, y + .5, 0, .4, P.concrete, bevel=.05)
    truss(k, (0, -8.2, 7.0), (0, 8.2, 7.0), .6, P.galv)
    for s in (0, 180):
        with k.at(0, 0, 0, rz=s + 90):
            for u, w, m, t in ((-3.6, 5.6, g, 'BATI YAKASI'), (3.2, 5.0, b, 'KÖPRÜ')):
                k.span(u - w / 2, u + w / 2, .34, .42, 5.7, 7.7, m, bevel=.02)
                if k.hi: [k.span(u - w / 2 + a, u + w / 2 - a, .42, .43, 5.7 + c, 5.74 + c, P.white, skip='b') for a, c in ((.12, .1), (.12, 1.84))]; k.lettering(u, 6.95, w - .9, .55, .435, P.white, t); k.beam((u, .44, 5.95), (u, .44, 6.45), .1, .02, P.white); k.face([(u + .24, .45, 6.16), (u - .24, .45, 6.16), (u, .45, 5.86)], P.white)


def _plaza(name, w, d, cell=4.0, tone=0):
    @model(name, cat='ground', lods=1, ground=False)
    def fn(k):
        A = [Mat(STONE, c) for c in (('#B9AE9B', '#B0A591', '#BFB5A3'), ('#A9A49A', '#A09B91', '#B1ACA2'))[tone]]; band = Mat(STONE, '#8B8172'); nx, ny = max(2, round(w / cell)), max(2, round(d / cell)); z = .24
        for s in 'fblr':
            ctx, L = k.side(s, w, d)
            with ctx: k.span(-L / 2 - .1, L / 2 + .1, -.5, .1, 0, z + .02, band, skip='bd')
        k.face([(-w / 2 + .4, -d / 2 + .4, z - .004), (w / 2 - .4, -d / 2 + .4, z - .004), (w / 2 - .4, d / 2 - .4, z - .004), (-w / 2 + .4, d / 2 - .4, z - .004)], band)
        W, D = w - 1.0, d - 1.0
        for i in range(nx):
            for j in range(ny):
                x0, x1 = -W / 2 + W * i / nx + .14, -W / 2 + W * (i + 1) / nx - .14; y0, y1 = -D / 2 + D * j / ny + .14, -D / 2 + D * (j + 1) / ny - .14; m = A[(i * 7 + j * 5 + (i * j) % 3) % 3]
                if (i + j) % 2: k.face([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], m)
                else: cx, cy = (x0 + x1) / 2, (y0 + y1) / 2; q = [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)]; [k.face([q[e], q[(e + 1) % 4], (cx, cy, z)], A[(e + i) % 2]) for e in range(4)]


for _n, _w, _d, _t in (('Plaza_44x44', 44, 44, 0), ('Plaza_68x96', 68, 96, 1), ('Plaza_82x82', 82, 82, 0), ('Plaza_38x46', 38, 46, 1), ('Plaza_54x44', 54, 44, 0), ('Plaza_28x110', 28, 110, 1), ('Plaza_32x64', 32, 64, 0), ('Plaza_54x48', 54, 48, 1), ('Plaza_26x22', 26, 22, 0)): _plaza(_n, _w, _d, tone=_t)


def _deck(name, w, d, piles=True):
    @model(name, cat='ground')
    def fn(k):
        n = int(w / .6) if k.hi else max(1, int(w / 6))
        for i in range(n): a, b = -w / 2 + w * i / n, -w / 2 + w * (i + 1) / n; k.span(a + .015, b - .015, -d / 2, d / 2, .16, .3, deck.dark(1 + .1 * math.sin(i * 2.7)), skip='d' if k.hi else 'dlr')
        [k.span(-w / 2, w / 2, y - .12, y + .12, -.1, .16, deck_d, skip='t') for y in (-d / 2 + .3, 0, d / 2 - .3)]
        if piles: [k.cyl((x, sy * (d / 2 - .1), -2.4), (x, sy * (d / 2 - .1), .85), .17, .15, 7, P.wood_d) for x in [-w / 2 + .6 + i * (w - 1.2) / max(1, round(w / 5)) for i in range(max(1, round(w / 5)) + 1)] for sy in (-1, 1)]


_deck('Pier_36x7', 36, 7.5); _deck('Pier_28x5', 28, 5.2); _deck('Boardwalk_74x7', 74, 7.5, False)


@model('Pier_Stone26', cat='ground')
def pstone(k):
    k.span(-13, 13, -6, 6, -2.2, .38, lime2, skip='d'); k.span(-13.1, 13.1, -6.1, 6.1, .38, .5, lime, bevel=.04); [k.lathe_at(x, sy * 5.6, .5, [(.24, 0), (.18, .1), (.15, .35), (.27, .45), (.2, .58), (0, .6)], 8, P.iron) for x in (-11, -4, 4, 11) for sy in (-1, 1)]
    [k.lathe_at(x, sy * 6.12, -.6, [(.1, 0), (.36, .12), (.36, .5), (.1, .62)], 8, P.rubber) for x in (-9, 0, 9) for sy in (-1, 1)]


@model('Nat_Islet', cat='nature', lods=3, ao=8)
def islet(k):
    """Distant rocky islet, 1 unit wide masses scaled by the caller (about 40 m). Mobile-budgeted crag mesh."""
    segs, rings = (44, 18) if k.hi else (24, 10) if k.lod == 1 else (12, 5)
    k.crag(20, 15.5, 11, seed=4, segs=segs, rings=rings)
    if k.far: return
    rg = __import__('random').Random(11)
    for i in range(12 if k.hi else 5):                                  # shrubs on the ledges
        x, y = rg.uniform(-11, 11), rg.uniform(-8, 8); z = k.crag_height(x, y); r = rg.uniform(.5, 1.15)
        if z > 3: k.blob((x, y, z + r * .25), (r, r, r * .72), P.leaf_d if i % 2 else P.leaf, 0, .2, seed=i)
    for i, (x, y, r) in enumerate(((18.5, 7, 2.6), (-19, 5, 2.2), (14, -13, 3.0), (-15, -11.5, 2.4), (3, 16.5, 2.0))):
        k.blob((x, y, .1), (r, r * .8, r * .75), Mat(STONE, '#6F6A62'), 0, .2, seed=i + 3)


@model('Land_CastleWatchtower', cat='landmark', ao=2.6)
def watchtower(k):
    """Medieval ashlar stone watchtower for Aydos Castle, radius 2.35 m, nominal parapet height 8.0 m."""
    n = 16 if k.hi else 10
    s_base = Mat(STONE, '#9A8E7A'); s_wall = Mat(STONE, '#B4A68E'); s_trim = Mat(STONE, '#C8BCA4')
    # Flared battered stone plinth + tapered cylindrical masonry shaft + stone belt courses
    k.lathe([(2.56, 0), (2.52, .55), (2.36, 1.15), (2.28, 3.90), (2.34, 3.96), (2.34, 4.14), (2.24, 4.20), (2.18, 7.10)], n, s_wall, crease=32)
    k.lathe([(2.58, 0), (2.54, .58), (2.38, 1.16)], n, s_base, crease=30)
    # Corbelled machicolation crown & parapet walk floor at z = 7.65
    k.lathe([(2.18, 7.10), (2.36, 7.35), (2.54, 7.58), (2.58, 7.82), (2.05, 7.82), (2.05, 7.62), (0, 7.62)], n, s_trim, crease=32)
    k.lathe([(2.04, 7.63), (0, 7.63)], n, deck_d)
    if k.hi:
        # Stone corbel brackets around the crown
        for i, a, x, y, rz in ring(k, 16, 2.22):
            with k.at(x, y, 6.95, rz): k.span(-.14, .14, -.08, .32, 0, .62, s_base, skip='b')
        # Narrow recessed arrow-slit embrasures (mazgal) at two staggered tiers
        for z0, off in ((2.45, 0), (5.05, math.pi / 4)):
            for i, a, x, y, rz in ring(k, 4, 2.26, off):
                with k.at(x, y, z0, rz):
                    k.span(-.22, .22, -.12, .06, -.08, 1.18, s_trim, skip='b')
                    k.span(-.07, .07, -.14, .08, .06, 1.04, dk, skip='b')
    # Crenellated stone merlons around the circular battlement
    merlons = 10 if k.hi else 6
    for i, a, x, y, rz in ring(k, merlons, 2.34):
        with k.at(x, y, 7.82, rz):
            k.span(-.44, .44, -.22, .22, 0, .78, s_wall, bevel=.03, skip='d')
            k.span(-.47, .47, -.25, .25, .74, .84, s_trim, bevel=.02)
    # Central conical timber-and-slate sentinel roof turret
    k.lathe([(1.15, 7.63), (1.12, 9.15)], 10 if k.hi else 6, s_base)
    k.lathe([(1.42, 9.08), (1.45, 9.18), (.06, 10.75), (0, 10.80)], 12 if k.hi else 6, P.slate, crease=30)
    k.lathe_at(0, 0, 10.76, [(.07, 0), (.11, .14), (.03, .30), (0, .55)], 6, bronze)
