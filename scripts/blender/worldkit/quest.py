"""Objects of the neighbourhood story missions and the car showroom. x / y equal the local -x / z of their builders."""
import math
from wk import *
from streetscape import text

pine = Mat(WOOD, '#A98558'); pine_d = Mat(WOOD, '#7E603E'); anth = Mat(PMETAL, '#33393F'); pale = Mat(STONE, '#CFCBC2')


def slatted(k, cx, cy, z, w, d, h, m):
    """Wooden crate: slats with gaps on four sides, corner battens, lid boards."""
    with k.at(cx, cy, z):
        if k.far or k.lod: k.span(-w / 2, w / 2, -d / 2, d / 2, 0, h, m, skip='d'); return
        n = max(3, round(h / .085)); s = h / n; k.span(-w / 2 + .012, w / 2 - .012, -d / 2 + .012, d / 2 - .012, .01, h - .012, m.dark(.35), skip='d')
        for i in range(n): c = m.dark(.9 + .06 * (i * 5 % 3)); k.span(-w / 2, w / 2, -d / 2, d / 2, i * s + .006, (i + 1) * s - .006, c, skip='td')
        for x in (-1, 1):
            for y in (-1, 1): k.box((x * (w / 2 - .018), y * (d / 2 + .006), h / 2), (.045, .016, h), m.dark(.8), skip='d'); k.box((x * (w / 2 + .006), y * (d / 2 - .018), h / 2), (.016, .045, h), m.dark(.8), skip='d')
        q = max(3, round(d / .11)); t = d / q
        for i in range(q): k.span(-w / 2 - .006, w / 2 + .006, -d / 2 + i * t + .004, -d / 2 + (i + 1) * t - .004, h - .012, h + .006, m.dark(.94 + .05 * (i % 2)), skip='d')


@model('Quest_Crates', cat='street', lods=2, ao=.35)
def crates(k):
    """Goods for the mission: three wooden crates strapped to a pallet, 1.0 x .84 m."""
    if k.hi:
        for y in (-.36, 0, .36): k.span(-.50, .50, y - .05, y + .05, 0, .07, pine_d, skip='d')
        for i in range(6): k.span(-.50 + i * .176, -.50 + i * .176 + .12, -.42, .42, .07, .092, pine.dark(.92 + .05 * (i % 2)), skip='')
    else: k.span(-.5, .5, -.42, .42, 0, .092, pine, skip='d')
    slatted(k, .22, 0, .092, .44, .62, .32, pine); slatted(k, -.24, -.02, .092, .42, .58, .28, pine.dark(.92)); slatted(k, .02, 0, .42, .50, .46, .22, pine.dark(1.04))
    st = Mat(FABRIC, '#3E6A96')
    for y in (-.13, .13):
        pts = [(.455, .10), (.455, .425), (.29, .43), (.29, .655), (-.25, .655), (-.25, .43), (-.465, .385), (-.465, .10)]
        for (x0, z0), (x1, z1) in zip(pts, pts[1:]): k.beam((x0, y, z0), (x1, y, z1), .035, .008, st, caps=False)
    if k.hi: k.box((.1, .13, .668), (.07, .05, .02), P.galv, bevel=.004); text(k, .22, .27, .34, .07, .3135, pine_d.dark(.6), 'GIDA')


@model('Quest_Bundle', cat='street', lods=2, ao=.25)
def bundle(k):
    """Velvet bundle (bohca) knotted on top with a gold cord."""
    v = Mat(FABRIC, '#7A2E3E'); n = 22 if k.hi else 10; cord = Mat(FABRIC, '#C9A14A')
    k.lathe([(0, 0), (.21, .0), (.265, .05), (.275, .12), (.25, .20), (.19, .27), (.10, .325), (.045, .355), (.04, .38)], n, v, ribs=.035 if k.hi else 0, crease=80)
    k.lathe([(.046, .352), (.058, .364), (.046, .378)], 10, cord)
    for i, a in enumerate((20, 115, 200, 290)):   # the four corners of the cloth
        r = math.radians(a); d = (math.cos(r), math.sin(r)); s = (-d[1], d[0]); L = .17 + .02 * (i % 2)
        a0 = [(d[0] * .03 + s[0] * q, d[1] * .03 + s[1] * q, .375) for q in (-.03, .03)]; m0 = [(d[0] * L * .55 + s[0] * q, d[1] * L * .55 + s[1] * q, .445) for q in (-.065, .065)]; e0 = (d[0] * L, d[1] * L, .395)
        for f in ([a0[0], a0[1], m0[1], m0[0]], [m0[0], m0[1], e0]): k.face(f, v); k.face(f[::-1], v.dark(.75))
    if k.hi:
        for a in (0, 90): 
            with k.at(0, 0, 0, a): k.tube([(-.215, 0, .005), (-.282, 0, .12), (-.255, 0, .20), (-.105, 0, .33), (0, 0, .362), (.105, 0, .33), (.255, 0, .20), (.282, 0, .12), (.215, 0, .005)], .009, 5, cord, caps=False)


@model('Quest_Toolbox', cat='street', lods=2, ao=.25)
def toolbox(k):
    """Steel cantilever toolbox .58 x .30 m with handle and two latches."""
    r = Mat(PMETAL, '#A8372C'); b = .012 if k.hi else 0
    k.span(-.29, .29, -.15, .15, .01, .19, r, bevel=b); k.span(-.295, .295, -.155, .155, .195, .235, r.dark(.85), bevel=b / 2)
    if k.far: return
    for sy in (-1, 1): q = [(.295, sy * .155, .235), (-.295, sy * .155, .235), (-.285, sy * .07, .30), (.285, sy * .07, .30)]; k.face(q if sy > 0 else q[::-1], r)
    for sx in (-1, 1): q = [(sx * .295, -.155, .235), (sx * .295, .155, .235), (sx * .285, .07, .30), (sx * .285, -.07, .30)]; k.face(q if sx > 0 else q[::-1], r)
    k.face([(-.285, -.07, .30), (.285, -.07, .30), (.285, .07, .30), (-.285, .07, .30)], r)
    for x in (-.17, .17): k.span(x - .012, x + .012, -.014, .014, .30, .375, P.galv)
    k.cyl((-.20, 0, .38), (.20, 0, .38), .014, .014, 8 if k.hi else 5, P.rubber)
    if k.hi:
        for s in (-1, 1):
            for x in (-.16, .16): k.box((x, s * .158, .205), (.045, .014, .075), P.chrome, bevel=.003); k.box((x, s * .167, .215), (.028, .008, .03), P.galv)
            k.box((s * .293, 0, .12), (.01, .10, .05), P.galv); text(k, 0, .095, .30, .055, .1535, Mat(PAINT, '#E9E2D2'), 'USTA') if s > 0 else None
        for x in (-.24, .24):
            for y in (-.11, .11): k.cyl((x, y, 0), (x, y, .012), .016, .016, 6, P.rubber)


@model('Quest_Ledger', cat='street', lods=2, ao=.25)
def ledger(k):
    """The grocer's credit ledger with a pen and reading glasses on an upturned crate."""
    slatted(k, 0, 0, 0, .62, .48, .42, pine)
    lea = Mat(FABRIC, '#4C2A24'); pg = Mat(PAINT, '#EDE4CC')
    with k.at(0, 0, .427, 12):
        k.span(-.17, .17, -.22, .22, 0, .008, lea); k.span(-.155, .16, -.208, .208, .008, .045, pg, skip='d'); k.span(-.17, .17, -.22, .22, .045, .055, lea, bevel=.003 if k.hi else 0); k.span(-.176, -.155, -.22, .22, .0, .055, lea.dark(.8))
        if k.hi:
            k.span(-.10, .12, .02, .10, .055, .0565, pg, skip='d')
            for y in (-.14, .14): k.span(-.178, -.13, y - .012, y + .012, -.001, .057, P.gold, skip='d')
            for x in (-.155, .155):
                for y in (-.205, .205): k.box((x, y, .056), (.03, .03, .004), P.gold)
            k.cyl((.02, -.17, .063), (.11, -.02, .063), .006, .005, 6, Mat(PAINT, '#28446B')); k.cyl((.11, -.02, .063), (.118, -.007, .063), .004, .001, 5, P.gold)


@model('Biz_Showroom', cat='building', lods=3, ao=2.0)
def showroom(k):
    """Open car showroom 24.5 x 13.5 m; visitors enter from -y. Floating roof on steel columns, glazed back wall, four round display floors."""
    con = Mat(CONCRETE, '#8F8C85'); ter = Mat(MARBLE, '#D8D4CA'); teal = Mat(PMETAL, '#2F8580'); warm = Mat(EMIT, '#FFE6BE'); oak = Mat(WOOD, '#A27A50'); stl = Mat(PMETAL, '#C6C9CA')
    k.span(-14, 14, -15.5, 6.5, -.01, .05, con, skip='d')
    k.span(-12.25, 12.25, -5.25, 8.25, .05, .14, ter, skip='d')
    if k.hi:
        for i in range(1, 7): x = -14 + i * 4; k.span(x - .012, x + .012, -15.45, -5.3, .05, .0515, con.dark(.6), skip='dlrfb')
        for y in (-12.1, -8.7): k.span(-13.95, 13.95, y - .012, y + .012, .05, .0515, con.dark(.6), skip='dlrfb')
        k.span(-12.25, 12.25, -5.27, -5.19, .05, .143, anth, skip='d')
    # roof: slab with a raised edge, teal fascia, light line under it
    k.span(-12.6, 12.6, -5.6, 8.6, 4.60, 5.02, stl, bevel=.03 if k.hi else 0); k.span(-12.66, 12.66, -5.66, 8.66, 4.74, 4.96, teal, skip='td')
    if not k.far:
        k.span(-12.3, 12.3, -5.3, 8.3, 4.52, 4.60, Mat(PAINT, '#E6E3DB'), skip='t')
        k.span(-12.45, 12.45, -5.70, -5.66, 4.66, 4.71, warm)
        for x in (-9.2, -3.2, 3.2, 9.2):
            for y in (-.6, 3.6): k.span(x - 1.5, x + 1.5, y - .09, y + .09, 4.49, 4.525, warm, skip='t')
        if k.hi:
            for x in (-6.2, 0, 6.2): k.span(x - .05, x + .05, -5.2, 7.8, 4.40, 4.52, anth, skip='t')
            for x, y in ((-7, 3), (6, 4.5)): k.span(x - .8, x + .8, y - .55, y + .55, 5.02, 5.75, P.galv, bevel=.03, skip='d'); k.lathe_at(x, y, 5.75, [(.36, 0), (.36, .05), (0, .05)], 14, P.dark)
            k.beam((-12.4, 8.5, 0), (-12.4, 8.5, 4.6), .10, .10, P.galv)
    # back wall: low plinth, mullioned glazing between solid piers, oak feature panel
    k.span(-12.1, 12.1, 7.93, 8.28, .14, .55, pale, skip='d'); k.span(-12.1, 12.1, 7.93, 8.28, 4.15, 4.60, pale, skip='t')
    for a, b in ((-12.1, -10.6), (10.6, 12.1)): k.span(a, b, 7.93, 8.28, .55, 4.15, pale, skip='td')
    for a, b in ((-10.6, -2.2), (2.2, 10.6)):
        n = 4 if k.far else 6; s = (b - a) / 6
        for y, q in ((8.00, 1), (8.21, -1)):
            f = [(a, y, .55), (b, y, .55), (b, y, 4.15), (a, y, 4.15)]; k.face(f if q > 0 else f[::-1], P.glass, [(0, 0), (1, 0), (1, 1), (0, 1)])
        if not k.far:
            for i in range(7): k.span(a + i * s - .035, a + i * s + .035, 7.95, 8.26, .55, 4.15, anth, skip='td')
            k.span(a, b, 7.95, 8.26, 3.05, 3.12, anth, skip='lr')
    k.span(-2.2, 2.2, 7.86, 8.28, .55, 4.15, oak, skip='td')
    if k.hi:
        for i in range(15): x = -2.1 + i * .3; k.span(x - .09, x + .09, 7.82, 7.86, .55, 4.15, oak.dark(.9 + .06 * (i % 3)), skip='ftd')
    for x in (-11.6, 0, 11.6):
        for y in (-4.8, 7.6):
            if x == 0 and y < 0: continue
            if k.far: k.box((x, y, 2.35), (.3, .3, 4.5), stl, skip='td')
            else: k.cyl((x, y, .14), (x, y, 4.54), .15, .15, 16 if k.hi else 8, stl, caps=''); k.lathe_at(x, y, .14, [(.27, 0), (.27, .03), (.17, .07)], 16, anth); k.lathe_at(x, y, 4.38, [(.15, 0), (.25, .12), (.25, .15)], 16, anth)
    # display floors; their tops stay at the height of the old turntables (.26)
    for x in (-9.2, -3.2, 3.2, 9.2):
        n = 48 if k.hi else 20
        k.lathe_at(x, 1.8, 0, [(2.38, .14), (2.38, .19, warm), (2.38, .205, anth), (2.30, .26, anth), (0, .26, anth)] if not k.far else [(2.38, .14), (2.38, .26), (0, .26)], n, anth, crease=25)
        if not k.far: k.beam((x - .55, -1.25, .14), (x - .55, -1.25, .5), .05, .05, stl); k.beam((x + .55, -1.25, .14), (x + .55, -1.25, .5), .05, .05, stl); k.span(x - .725, x + .725, -1.29, -1.21, .295, 1.145, anth, bevel=.015 if k.hi else 0, skip='')
    # roof sign, text comes from the builder
    k.span(-6.8, 6.8, -5.49, -5.21, 5.125, 6.375, anth, bevel=.02 if k.hi else 0)
    if not k.far:
        k.span(-6.9, 6.9, -5.51, -5.19, 6.375, 6.43, teal); [k.beam((x, -5.2, 5.5), (x, -4.2, 5.02), .05, .05, P.galv) for x in (-5.5, 0, 5.5)]
    # sales desk
    k.span(-1.4, 1.4, -2.42, -1.55, .14, 1.02, oak, skip='d'); k.span(-1.47, 1.47, -2.50, -1.50, 1.02, 1.07, ter, bevel=.01 if k.hi else 0)
    if k.hi:
        k.span(-1.41, 1.41, -2.435, -2.42, .24, .28, warm, skip='fd'); [k.span(-1.35 + i * .225, -1.35 + i * .225 + .19, -2.445, -2.42, .32, .96, oak.dark(.9 + .05 * (i % 3)), skip='f') for i in range(12)]
        k.box((.65, -1.85, 1.075), (.24, .18, .012), anth); k.beam((.65, -1.85, 1.08), (.65, -1.85, 1.22), .03, .03, anth); k.box((.65, -1.88, 1.36), (.56, .03, .34), anth, bevel=.008); k.face([(.91, -1.862, 1.21), (.39, -1.862, 1.21), (.39, -1.862, 1.51), (.91, -1.862, 1.51)], Mat(EMIT, '#9FC6D8'))
        k.box((-.7, -1.95, 1.085), (.30, .22, .02), P.white); k.lathe_at(-1.15, -1.9, 1.07, [(.05, 0), (.065, .10), (0, .10)], 10, P.white)
