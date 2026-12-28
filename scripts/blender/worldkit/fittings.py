"""One-material versions of older multi-material FBX: balconies, waste container, shop and home fittings. Same names, footprint and front (+y) as the originals."""
import math
from wk import *
from buildings import PV, PC
from landmarks import TAU
from props import atm, simit, goods
from street import card, steel
wht = Mat(PMETAL, '#E4E4DF'); shell = Mat(PAINT, '#EDEBE5'); oak = Mat(WOOD, '#8A5A34'); scr = Mat(EMIT, '#5FA8B4'); drk = Mat(PMETAL, '#262A2E'); blue_ = Mat(PMETAL, '#1F5E9C'); redm = Mat(PMETAL, '#B0342A')


@model('Istanbul_ATM', cat='street')
def iatm(k): atm(k)


@model('Istanbul_SimitCart', cat='street', lods=3)
def isimit(k):
    if k.far:
        k.span(-.42, .42, -.62, .62, .35, 1.35, redm)
        k.span(-.48, .48, -.70, .70, 1.65, 1.92, redm)
        return
    with k.at(rz=-90, s=.8): simit(k)


# ------------------------------------------------------------------ balconies (wall plane y = 0, slab top z = 0)
def flowers(k, x, y, z, w):
    k.span(x - w / 2, x + w / 2, y - .1, y + .1, z, z + .16, P.tile, bevel=.015); n = max(2, int(w / .2)) if k.hi else 2
    for i in range(n): u = x - w / 2 + w * (i + .5) / n; k.blob((u, y, z + .2), (w / n * .6, .11, .1), P.leaf, 0, .1, seed=i); k.lathe_at(u, y + .02, z + .27, [(.045, 0), (.05, .03), (0, .06)], 5, Mat(FABRIC, '#C9453C' if i % 2 else '#D9B348')) if k.hi else None


def backs(k, wx=-.7, dx=.55):
    """Window and door casing standing on the facade."""
    for x, w, z0, z1 in ((wx, 1.2, .72, 2.12), (dx, .86, .02, 2.16)):
        k.span(x - w / 2 - .05, x + w / 2 + .05, 0, .035, z0 - .05, z1 + .05, P.pvc, skip='b'); card(k, x, .037, (z0 + z1) / 2, w - .08, z1 - z0 - .08, P.glass); k.span(x - w / 2, x + w / 2, .03, .055, z1 - .5, z1 - .44, P.pvc, skip='b')
        if w > 1: k.span(x - .035, x + .035, .03, .058, z0, z1, P.pvc, skip='b'); k.span(x - w / 2 - .1, x + w / 2 + .1, 0, .12, z0 - .11, z0 - .05, P.slab)
        else: k.span(x - w / 2 + .04, x + w / 2 - .04, .03, .05, z0, z0 + .62, P.pvc, skip='b'); k.span(x - w / 2 + .06, x - w / 2 + .09, .05, .09, .98, 1.12, drk)


def slabs(k, w, d): k.span(-w, w, 0, d, -.17, 0, P.slab, bevel=.03); k.span(-w + .1, w - .1, 0, d - .1, -.24, -.17, P.plinth, skip='t')


@model('Sultanbeyli_Balcony_ClassicIron', cat='building', lods=3)
def b_iron(k):
    if k.far:
        slabs(k, 1.5, 1.2)
        k.span(-1.44, 1.44, 1.10, 1.18, .94, 1.02, P.iron)
        for x in (-1.44, 1.44): k.span(x - .04, x + .04, 0, 1.14, 0, 1.02, P.iron, skip='d')
        card(k, -.7, .03, 1.42, 1.15, 1.35, P.glass); card(k, .55, .03, 1.08, .82, 2.1, P.glass)
        return
    slabs(k, 1.5, 1.2); backs(k); k.rail_run([(-1.44, 0), (-1.44, 1.14), (1.44, 1.14), (1.44, 0)], 0, 1.02, P.iron); flowers(k, 0, 1.2, .82, .9)
    with k.at(1.2, 0, 1.55): k.ac(0, .3, .02)
    k.lathe_at(-.35, .6, 0, [(.16, 0), (.16, .02), (.025, .05), (.025, .62), (.26, .64), (.26, .67), (0, .67)], 8 if k.hi else 5, P.wood_l); k.span(-.98, -.62, .45, .81, .4, .44, wht); k.beam((-.98, .47, .44), (-1.04, .47, .84), .03, .03, wht); k.beam((-.98, .79, .44), (-1.04, .79, .84), .03, .03, wht); k.span(-1.05, -1.0, .45, .81, .66, .84, wht); [k.beam((x, y, 0), (x, y, .4), .03, .03, wht, caps=False) for x in (-.95, -.65) for y in (.48, .78)]


@model('Sultanbeyli_Balcony_CamBalkon', cat='building', lods=3)
def b_glass(k):
    g = Mat(WINDOW, '#2A3F4E')
    if k.far:
        slabs(k, 1.6, 1.2); k.span(-1.72, 1.72, 0, 1.28, 2.52, 2.72, P.slab)
        k.face([(1.54, 1.13, 0), (-1.54, 1.13, 0), (-1.54, 1.13, 2.52), (1.54, 1.13, 2.52)], g)
        for s in (-1, 1): k.face([(s * 1.54, 0, 0), (s * 1.54, 1.13, 0), (s * 1.54, 1.13, 2.52), (s * 1.54, 0, 2.52)][::(1 if s > 0 else -1)], g)
        return
    slabs(k, 1.6, 1.2); backs(k); k.span(-1.72, 1.72, 0, 1.28, 2.52, 2.72, P.slab, bevel=.03 if k.hi else 0); k.span(-1.62, 1.62, 1.08, 1.18, 2.44, 2.52, drk)
    def sheet(p, q, z0, z1): k.face([(*q, z0), (*p, z0), (*p, z1), (*q, z1)], g); k.face([(*p, z0), (*q, z0), (*q, z1), (*p, z1)], g)
    for i in range(3): a, b = -1.52 + i * 1.013, -1.52 + (i + 1) * 1.013; sheet((a + .03, 1.13), (b - .03, 1.13), .1, .98)
    for x in (-1.52, 1.52): sheet((x, .05), (x, 1.08), .1, .98)
    k.rail_run([(-1.52, 0), (-1.52, 1.13), (1.52, 1.13), (1.52, 0)], 0, 1.02, P.chrome, bars=False); sheet((-1.52, .05), (-1.52, 1.1), 1.06, 2.44); [k.beam((x, 1.13, 1.0), (x, 1.13, 2.46), .05, .05, drk, caps=False) for x in (-1.52, 1.52)]
    for i in range(3 if k.hi else 1): sheet((1.0 + i * .14, .72 + (i % 2) * .4), (1.14 + i * .14, 1.1 - (i % 2) * .4), 1.06, 2.42)
    k.span(-1.1, -.2, .5, .95, .4, .46, oak, bevel=.01 if k.hi else 0); [k.beam((x, y, 0), (x, y, .4), .05, .05, oak, caps=False) for x in (-1.05, -.25) for y in (.55, .9)]; k.lathe_at(1.15, .5, 0, [(.13, 0), (.17, .3), (0, .3)], 8 if k.hi else 5, P.tile); k.blob((1.15, .5, .55), (.25, .25, .28), P.leaf, 1 if k.hi else 0, .2)


@model('Sultanbeyli_Balcony_MasonryCorner', cat='building', lods=3)
def b_wall(k):
    w = PV('#DDD6C8')
    if k.far:
        slabs(k, 1.4, 1.2)
        for q in ((-1.4, 1.4, 1.08, 1.2), (-1.4, -1.28, 0, 1.08), (1.28, 1.4, 0, 1.08)): k.span(*q, 0, .84, w, skip='d')
        card(k, -.7, .03, 1.42, 1.15, 1.35, P.glass); card(k, .55, .03, 1.08, .82, 2.1, P.glass)
        return
    slabs(k, 1.4, 1.2); backs(k)
    for q in ((-1.4, 1.4, 1.08, 1.2), (-1.4, -1.28, 0, 1.08), (1.28, 1.4, 0, 1.08)): k.span(*q, 0, .78, w, skip='d')
    k.span(-1.44, 1.44, 1.04, 1.24, .78, .84, P.slab, bevel=.015); [k.span(s * 1.34 - .1, s * 1.34 + .1, 0, 1.04, .78, .84, P.slab) for s in (-1, 1)]; k.span(-1.42, 1.42, 1.2, 1.22, .3, .36, P.slab); k.rail_run([(-1.34, .1), (-1.34, 1.14), (1.34, 1.14), (1.34, .1)], .84, .22, P.chrome, bars=False); flowers(k, -.35, 1.12, .84, .56); flowers(k, .6, 1.12, .84, .56)
    k.beam((1.34, 1.1, .8), (1.42, 1.2, 1.3), .04, .04, P.galv)
    with k.at(1.44, 1.2, 1.28, rx=-62, rz=-25): n = 14 if k.hi else 8; k.lathe([(0, .0), (.2, .03), (.36, .11)], n, wht); k.lathe([(.355, .115), (.2, .04), (0, .012)], n, wht.dark(.9)); k.beam((.0, -.3, .06), (0, 0, .34), .02, .02, P.galv); k.box((0, 0, .34), (.06, .06, .08), drk)


@model('Sultanbeyli_Dumpster', cat='street')
def dump(k):
    """1.1 m3 city waste container with hinged lid."""
    g = Mat(METAL, '#7F8A86'); r = Mat(PMETAL, '#2F6B4A'); b0, b1 = (.58, .36), (.68, .47)
    for (x0, y0), (x1, y1), (X0, Y0), (X1, Y1) in [((-b0[0], b0[1]), (b0[0], b0[1]), (-b1[0], b1[1]), (b1[0], b1[1])), ((b0[0], b0[1]), (b0[0], -b0[1]), (b1[0], b1[1]), (b1[0], -b1[1])), ((b0[0], -b0[1]), (-b0[0], -b0[1]), (b1[0], -b1[1]), (-b1[0], -b1[1])), ((-b0[0], -b0[1]), (-b0[0], b0[1]), (-b1[0], -b1[1]), (-b1[0], b1[1]))]: k.face([(x1, y1, .2), (x0, y0, .2), (X0, Y0, 1.08), (X1, Y1, 1.08)], g)
    k.face([(-.58, -.36, .2), (-.58, .36, .2), (.58, .36, .2), (.58, -.36, .2)], g.dark(.6)); k.span(-.72, .72, -.51, .51, 1.06, 1.13, g.dark(.85), bevel=.02)
    for i in range(5 if k.hi else 0): x = -.44 + i * .22; [k.beam((x, s * .375, .26), (x * 1.12, s * .478, 1.04), .05, .03, g.dark(.9), caps=False) for s in (-1, 1)]
    n = 5 if k.hi else 3; arc = lambda t: (-.5 + t * 1.02, 1.13 + .15 * math.sin(math.pi * (t * .8 + .12)))
    for i in range(n): (y0, z0), (y1, z1) = arc(i / n), arc((i + 1) / n); k.face([(-.7, y0, z0), (.7, y0, z0), (.7, y1, z1), (-.7, y1, z1)], r)
    for s in (-1, 1): q = [(s * .7, *arc(i / n)) for i in range(n + 1)] + [(s * .7, .52, 1.12), (s * .7, -.5, 1.12)]; k.face(q if s < 0 else q[::-1], r.dark(.85)); k.beam((s * .74, -.2, .92), (s * .74, .2, .92), .035, .05, drk); k.span(s * .69 - .03, s * .69 + .03, .36, .49, .5, 1.0, redm)
    k.span(-.7, .7, .5, .53, 1.1, 1.17, r.dark(.8)); k.beam((-.3, .55, 1.15), (.3, .55, 1.15), .03, .03, drk)
    for x in (-.48, .48):
        for y in (-.28, .28): k.cyl((x - .03, y, .085), (x + .03, y, .085), .085, .085, 10 if k.hi else 6, P.rubber); k.beam((x, y, .1), (x, y, .22), .07, .04, P.galv)
    card(k, 0, .468, .68, .34, .26, P.white); card(k, 0, .473, .68, .22, .05, P.green)


# ------------------------------------------------------------------ shop fittings
@model('Interior_DrinkFridge', cat='interior', lods=3)
def fridge(k):
    if k.far:
        k.span(-.46, .46, -.38, .38, 0, 2.04, wht, skip='d')
        card(k, 0, .385, 1.88, .88, .26, redm); card(k, 0, .385, .96, .82, 1.48, Mat(EMIT, '#C9DCE2'))
        return
    k.span(-.46, .46, -.38, .26, .08, 2.04, wht, bevel=.03, skip='d'); k.span(-.42, .42, -.34, .28, 0, .08, drk, skip='td'); k.span(-.45, .45, .26, .39, 1.76, 2.02, redm, bevel=.02)
    if k.hi: k.lettering(0, 1.89, .74, .15, .393, P.white, 'SOĞUK')
    card(k, 0, .262, .97, .84, 1.5, Mat(EMIT, '#C9DCE2'))
    for j in range(4): z = .3 + j * .36; k.span(-.42, .42, .262, .33, z - .03, z, P.galv, skip='b'); [k.lathe_at(-.33 + i * .165, .3, z, [(.045, 0), (.045, .16), (.018, .21), (.018, .24), (0, .24)], 5, Mat(PAINT, goods[(i // 2 + j * 3) % 8])) for i in range(5 if k.hi else 0)]; card(k, 0, .331, z + .11, .74, .2, Mat(PAINT, goods[(j * 3) % 8])) if not k.hi else None
    for x in (-.43, .43): k.span(x - .025, x + .025, .26, .38, .16, 1.74, drk)
    k.span(-.43, .43, .26, .38, .14, .2, drk); k.span(-.43, .43, .26, .38, 1.7, 1.75, drk); k.span(.36, .39, .38, .42, .8, 1.2, P.chrome); [k.span(-.36, .36, .28, .285, .02 + i * .02, .03 + i * .02, P.galv) for i in range(2)]


@model('Interior_MarketCounter', cat='interior', lods=3)
def counter(k):
    if k.far:
        k.span(-.96, .96, -.3, .32, 0, .94, oak, skip='d'); k.span(-1.0, 1.0, -.35, .37, .94, 1.0, P.slab)
        k.span(-.68, -.34, -.18, .12, 1.0, 1.36, drk); k.span(.42, .94, -.22, .22, 1.0, 1.26, P.wood_d)
        return
    k.span(-.96, .96, -.3, .3, .08, .94, oak, bevel=.015 if k.hi else 0, skip='d'); k.span(-.92, .92, -.26, .27, 0, .08, drk, skip='td'); k.span(-1.0, 1.0, -.35, .37, .94, 1.0, P.slab, bevel=.015 if k.hi else 0)
    for i in range(4 if k.hi else 1): card(k, (-.72 + i * .48) if k.hi else 0, .303, .5, .42 if k.hi else 1.84, .72, oak.of('#A87444')); (k.span(-.93 + i * .48, -.51 + i * .48, .3, .315, .8, .84, P.wood_d) if k.hi else None)
    k.span(.42, .94, -.22, .22, 1.0, 1.05, P.wood_d); [k.beam((.45 + .46 * a, -.22, 1.05), (.45 + .46 * a, .22, 1.05), .03, .2, P.wood_d) for a in (0, 1)]; k.beam((.45, .22, 1.08), (.91, .22, 1.08), .03, .14, P.wood_d); [k.beam((.52 + i * .08, -.15, 1.12 + (i % 2) * .05), (.56 + i * .08, .18, 1.26 + (i % 2) * .04), .075, .07, Mat(PAINT, '#C98A3E')) for i in range(5 if k.hi else 2)]
    k.span(.0, .28, -.14, .16, 1.0, 1.06, wht, bevel=.01 if k.hi else 0); k.span(.02, .26, -.12, .14, 1.06, 1.08, P.chrome); card(k, .14, .163, 1.03, .12, .035, scr); k.span(-.7, -.32, -.2, .16, 1.0, 1.12, drk, bevel=.02 if k.hi else 0); k.face([(-.36, .1, 1.12), (-.66, .1, 1.12), (-.66, -.06, 1.2), (-.36, -.06, 1.2)], P.galv); k.span(-.68, -.36, -.17, -.13, 1.16, 1.37, drk); card(k, -.52, -.127, 1.27, .28, .16, scr)


@model('Market_KasaBandi', cat='interior', lods=3)
def kasa(k):
    if k.far:
        k.span(-1.05, 1.05, -.4, .4, 0, .86, blue_, skip='d'); k.span(-1.09, 1.09, -.45, .45, .86, .93, P.galv)
        k.span(-.87, -.53, -.22, -.16, 1.0, 1.52, drk); k.span(1.12, 1.5, -.22, .22, 0, .52, redm, skip='d')
        return
    k.span(-1.05, 1.05, -.4, .4, .08, .86, blue_, bevel=.02 if k.hi else 0, skip='d'); k.span(-1.0, 1.0, -.36, .36, 0, .08, drk, skip='td'); k.span(-1.09, 1.09, -.45, .45, .86, .93, P.galv, bevel=.012 if k.hi else 0); k.span(-.05, 1.0, -.3, .22, .93, .945, P.rubber); [k.span(-.02 + i * .17, 0 + i * .17, -.3, .22, .945, .948, drk) for i in range(6 if k.hi else 0)]; k.span(-.05, 1.05, .24, .28, .93, 1.02, P.chrome); card(k, 0, .403, .47, 1.96, .12, P.white); card(k, 0, .403, .3, 1.96, .06, redm)
    k.face([(-.1, .1, .95), (-.32, .1, .95), (-.32, -.14, .95), (-.1, -.14, .95)], P.glass); k.span(-.95, -.45, -.26, .14, .93, 1.03, drk, bevel=.015 if k.hi else 0); [k.span(-.9 + i * .1, -.83 + i * .1, -.02 + j * .06, .02 + j * .06, 1.03, 1.045, P.white) for i in range(4) for j in range(2 if k.hi else 0)]; k.beam((-.7, -.2, 1.03), (-.7, -.2, 1.28), .04, .04, steel); k.span(-.87, -.53, -.22, -.17, 1.25, 1.52, drk, bevel=.01 if k.hi else 0); card(k, -.7, -.165, 1.385, .3, .22, scr); q = [(-.87, -.225, 1.27), (-.53, -.225, 1.27), (-.53, -.225, 1.5), (-.87, -.225, 1.5)]; k.face(q, scr)
    k.span(1.12, 1.5, -.22, .22, .02, .52, redm, bevel=.02 if k.hi else 0, skip='t'); k.span(1.15, 1.47, -.19, .19, .44, .46, redm.dark(.5)); [k.span(1.14, 1.48, .2 - .42 * s, .24 - .44 * s, .5, .54, redm) for s in (0, 1)]


@model('Market_SarkuteriDolabi', cat='interior', lods=3)
def sarku(k):
    if k.far:
        k.span(-1.0, 1.0, -.42, .42, 0, .82, wht, skip='d'); card(k, 0, .425, .42, 1.9, .16, redm)
        k.span(-1.02, 1.02, -.42, .24, .82, 1.38, wht)
        return
    k.span(-1.0, 1.0, -.42, .42, .1, .78, wht, bevel=.02 if k.hi else 0, skip='d'); k.span(-.96, .96, -.38, .36, 0, .1, drk, skip='td'); card(k, 0, .423, .4, 1.9, .14, redm)
    if k.hi: k.lettering(0, .6, 1.3, .12, .426, blue_, 'ŞARKÜTERİ')
    k.span(-1.0, 1.0, -.42, -.36, .78, 1.38, wht); k.span(-.96, .96, -.36, .4, .78, .82, P.chrome)
    for x in (-1.02, 1.02):   # end panels follow the slope of the glass
        o = [(-.44, .72), (.44, .72), (.44, .84), (.07, 1.36), (-.44, 1.36)]; L, R = [(x - .02, *p) for p in o], [(x + .02, *p) for p in o]; k.face(R, wht); k.face(L[::-1], wht)
        for i in range(1, 4): p, q = i, i + 1; k.face([L[p], L[q], R[q], R[p]], wht)
        k.face([L[0], L[1], R[1], R[0]], wht)
    k.span(-1.04, 1.04, -.44, .04, 1.34, 1.4, wht, bevel=.012 if k.hi else 0); g = [(1.0, .42, .82), (-1.0, .42, .82), (-1.0, .06, 1.34), (1.0, .06, 1.34)]
    for i, (c, r) in enumerate((('#B0483C', 1), ('#E3C566', 0), ('#C9776A', 1), ('#EFE6C8', 0), ('#8E3A34', 1), ('#E9D27E', 0))):
        x = -.8 + i * .32
        if r: [k.cyl((x - .1 + j * .1, -.2, .87), (x - .1 + j * .1, .22, .87), .045, .045, 6, Mat(PAINT, c)) for j in range(3 if k.hi else 1)]
        else: k.span(x - .12, x + .12, -.18, .2, .82, .94, Mat(PAINT, c), bevel=.02 if k.hi else 0)
        if k.hi: card(k, x, .33, .87, .1, .06, P.white)
    k.span(-.98, .98, -.34, -.02, 1.08, 1.1, P.chrome); [k.span(-.8 + i * .4 - .13, -.8 + i * .4 + .13, -.28, -.06, 1.1, 1.2, Mat(PAINT, goods[(i * 3 + 1) % 8]), bevel=.015 if k.hi else 0) for i in range(5 if k.hi else 2)]; [k.beam((x, .42, .82), (x, .05, 1.34), .02, .02, P.chrome, caps=False) for x in (-.99, 0, .99)]; k.beam((-.98, 0, 1.32), (.98, 0, 1.32), .05, .03, P.lamp)


@model('Market_DondurmaDolabi', cat='interior', lods=3)
def dondurma(k):
    if k.far:
        k.span(-.7, .7, -.36, .37, 0, .86, wht, skip='d'); card(k, 0, .375, .48, 1.32, .52, blue_)
        k.span(-.72, .72, -.37, .4, .86, .91, steel)
        return
    k.span(-.7, .7, -.35, .36, .08, .84, wht, bevel=.03 if k.hi else 0, skip='d'); k.span(-.66, .66, -.3, .32, 0, .08, drk, skip='td'); card(k, 0, .363, .46, 1.32, .5, blue_); card(k, 0, .366, .72, 1.32, .05, redm)
    if k.hi: k.lettering(0, .48, 1.05, .2, .37, P.white, 'DONDURMA')
    k.span(-.72, .72, -.37, .4, .84, .9, steel, bevel=.015 if k.hi else 0)
    for x0, x1 in ((-.67, -.02), (.02, .67)): k.face([(x0, -.32, .905), (x1, -.32, .905), (x1, .35, .905), (x0, .35, .905)], Mat(EMIT, '#A9CDD8')); [k.span(x0 + .04 + i * .15, x0 + .16 + i * .15, -.27 + j * .2, -.11 + j * .2, .905, .91, Mat(PAINT, goods[(i * 2 + j * 3) % 8])) for i in range(4 if k.hi else 0) for j in range(3)]; k.span((x0 + x1) / 2 - .1, (x0 + x1) / 2 + .1, .3, .33, .905, .93, P.chrome)


# ------------------------------------------------------------------ home fittings
@model('Interior_Wardrobe', cat='interior', lods=3)
def ward(k):
    if k.far:
        k.span(-.84, .84, -.28, .29, 0, 2.08, oak, skip='d')
        card(k, 0, .295, 1.05, .44, 1.76, Mat(METAL, '#A9BAC2'))
        return
    k.span(-.82, .82, -.28, .26, .08, 2.02, oak, bevel=.012, skip='d'); k.span(-.78, .78, -.25, .24, 0, .08, P.wood_d, skip='td'); k.span(-.86, .86, -.29, .34, 2.02, 2.1, oak, bevel=.02)
    for x, m in ((-.545, shell), (0, P.glass), (.545, shell)): k.span(x - .265, x + .265, .26, .29, .12, 1.98, shell if m is shell else P.wood_d, bevel=.008, skip='b'); (k.span(x - .19, x + .19, .29, .298, .22, 1.0, shell.dark(.93)), k.span(x - .19, x + .19, .29, .298, 1.1, 1.88, shell.dark(.93))) if m is shell and k.hi else (card(k, 0, .293, 1.05, .44, 1.76, Mat(METAL, '#A9BAC2')) if m is not shell else None)
    [k.beam((x, .315, .95), (x, .315, 1.2), .025, .03, P.chrome) for x in (-.33, .33)]


@model('Interior_TvUnitVitrin', cat='interior', lods=3)
def tvu(k):
    if k.far:
        k.span(-.92, .92, -.22, .24, 0, .50, oak, skip='d')
        k.span(-.64, .64, -.03, .03, .62, 1.36, drk); card(k, 0, .034, .99, 1.2, .66, Mat(METAL, '#33424C'))
        k.span(1.04, 1.56, -.21, .22, 0, 1.82, oak, skip='d')
        return
    k.span(-.9, .9, -.2, .22, .06, .46, oak, bevel=.012, skip='d'); k.span(-.86, .86, -.17, .18, 0, .06, drk, skip='td'); k.span(-.93, .93, -.23, .26, .46, .5, P.wood_d, bevel=.01); [k.span(x - .27, x + .27, .22, .24, .1, .42, shell, bevel=.006, skip='b') for x in (-.58, .58)]; [k.span(x - .06, x + .06, .24, .262, .37, .39, P.chrome) for x in (-.58, .58)]; k.span(-.24, .24, .2, .222, .12, .42, P.wood_d); k.span(-.18, .18, .222, .23, .3, .36, drk)
    k.span(-.24, .24, -.1, .1, .5, .52, drk); k.span(-.05, .05, -.03, .02, .52, .64, drk); k.span(-.64, .64, -.03, .03, .62, 1.36, drk, bevel=.012); card(k, 0, .033, .99, 1.2, .66, Mat(METAL, '#33424C'))
    k.span(1.05, 1.55, -.2, .2, .06, 1.8, oak, bevel=.012, skip='d'); k.span(1.03, 1.57, -.22, .24, 1.78, 1.84, P.wood_d); k.span(1.08, 1.52, .2, .225, .1, .66, shell, bevel=.006, skip='b'); card(k, 1.3, .204, 1.23, .42, 1.02, P.wood_d); [k.span(1.09, 1.51, .2, .23, z, z + .02, oak) for z in (.72, 1.06, 1.4, 1.74)]
    if k.hi: [k.lathe_at(1.18 + i * .12, .225, .74 + j * .34, [(.03, 0), (.045, .12), (0, .13)], 5, Mat(PAINT, goods[(i * 3 + j) % 8])) for i in range(3) for j in range(3)]


@model('Interior_TurkishKitchen', cat='interior')
def kitchen(k):
    k.span(-1.3, .6, -.3, .3, .1, .86, shell, bevel=.01, skip='d'); k.span(-1.28, .58, -.27, .25, 0, .1, drk, skip='td'); k.span(-1.33, .63, -.32, .36, .86, .91, P.slab.of('#5C6066'), bevel=.012)
    for i in range(4): x = -1.07 + i * .475; k.span(x - .22, x + .22, .3, .318, .14, .66, shell, bevel=.006, skip='b'); k.span(x - .22, x + .22, .3, .318, .68, .84, shell, bevel=.006, skip='b'); k.span(x - .07, x + .07, .318, .335, .6, .62, P.chrome); k.span(x - .07, x + .07, .318, .335, .78, .8, P.chrome)
    k.span(-.02, .5, -.24, .24, .91, .925, drk); [k.lathe_at(.12 + a * .26, -.1 + b * .22, .925, [(.075, 0), (.075, .015), (0, .015)], 8, P.galv) for a in (0, 1) for b in (0, 1)]; k.lathe_at(.12, .12, .94, [(.08, 0), (.09, .1), (.05, .15), (.02, .19), (0, .2)], 8, P.chrome); k.span(-1.1, -.56, -.2, .2, .912, .918, P.chrome); k.span(-1.04, -.62, -.15, .15, .918, .92, P.galv.dark(.6)); k.tube([(-.83, -.22, .91), (-.83, -.22, 1.16), (-.83, -.12, 1.2), (-.83, -.02, 1.14)], .016, 5 if k.hi else 3, P.chrome)
    k.span(-1.3, .6, -.32, .02, 1.42, 1.98, oak, bevel=.01); [k.span(-1.07 + i * .475 - .225, -1.07 + i * .475 + .225, .02, .036, 1.45, 1.95, oak.of('#A87444'), bevel=.006, skip='b') for i in range(4)]; card(k, -.35, -.315, 1.16, 1.88, .5, Mat(TILEFLOOR, '#D8D4C6') if 'TILEFLOOR' in globals() else shell)
    k.span(.78, 1.5, -.32, .32, .04, 1.96, wht, bevel=.03); k.span(.8, 1.48, .32, .36, .08, 1.22, wht, bevel=.015, skip='b'); k.span(.8, 1.48, .32, .36, 1.26, 1.93, wht, bevel=.015, skip='b'); [k.beam((.86, .39, a), (.86, .39, b), .025, .03, P.chrome) for a, b in ((.75, 1.15), (1.33, 1.62))]


@model('Interior_BathroomSet', cat='interior')
def bath(k):
    c = Mat(PAINT, '#F1F0EC'); n = 12 if k.hi else 8
    with k.at(.72, 0, 0): k.lathe_at(0, .1, 0, [(.13, 0), (.12, .14), (.2, .36), (.21, .4), (.15, .41), (.12, .3), (0, .26)], n, c); k.lathe_at(0, .1, .4, [(.215, 0), (.215, .035), (0, .04)], n, c.dark(.96)); k.span(-.2, .2, -.28, -.1, .36, .8, c, bevel=.03); k.span(-.21, .21, -.29, -.09, .8, .84, c, bevel=.01); k.span(-.04, .04, -.2, -.15, .84, .855, P.chrome)
    k.span(-.34, .38, -.26, .24, .1, .78, oak, bevel=.01, skip='d'); [k.span(x - .165, x + .165, .24, .255, .14, .74, shell, bevel=.006, skip='b') for x in (-.155, .195)]; k.span(-.37, .41, -.29, .3, .78, .86, c, bevel=.02); k.lathe_at(.02, .03, .86, [(.23, 0), (.22, .012), (.16, -.02), (0, -.04)], n, c.dark(.93)); k.tube([(.02, -.2, .86), (.02, -.2, 1.02), (.02, -.08, 1.02)], .015, 4, P.chrome); k.span(-.3, .34, -.3, -.27, 1.22, 1.94, P.wood_d, bevel=.01); card(k, .02, -.267, 1.58, .58, .66, Mat(METAL, '#B4C6CE'))
    k.span(-1.1, -.5, -.28, .28, .03, .86, c, bevel=.025); card(k, -.8, .283, .78, .54, .1, steel); [k.lathe_at(0, 0, 0, [(0, 0)], 3, c) for _ in ()]
    with k.at(-.8, .28, .42, rx=-90): k.lathe([(.2, 0), (.2, .03), (.16, .045), (.14, .02), (0, .01)], n, P.chrome); k.lathe([(.14, .025), (0, .05)], n, P.glass)
    card(k, -.62, .287, .78, .1, .05, scr)


@model('Interior_GarageTools', cat='interior')
def gtools(k):
    k.span(-.92, -.16, -.28, .26, .08, .96, redm, bevel=.02, skip='d'); k.span(-.95, -.13, -.31, .29, .96, 1.0, drk, bevel=.01); [k.span(-.88, -.2, .26, .28, .12 + i * .165, .26 + i * .165, redm.dark(1.12), bevel=.006, skip='b') for i in range(5)]; [k.span(-.8, -.28, .28, .305, .21 + i * .165, .23 + i * .165, P.chrome) for i in range(5)]; [k.cyl((x - .02, y, .05), (x + .02, y, .05), .05, .05, 6, P.rubber) for x in (-.84, -.24) for y in (-.22, .2)]
    k.span(-.84, -.62, -.1, .08, 1.0, 1.26, blue_, bevel=.02); k.span(-.52, -.36, -.12, .1, 1.0, 1.24, P.yellow, bevel=.02); k.lathe_at(-.44, 0, 1.24, [(.04, 0), (.03, .04), (0, .05)], 6, drk)
    n = 14 if k.hi else 8; k.lathe_at(.55, -.02, 0, [(.29, 0), (.3, .02), (.29, .28), (.31, .31), (.29, .34), (.29, .56), (.31, .59), (.29, .62), (.3, .88), (.3, .9), (.27, .9), (.26, .87), (0, .87)], n, steel, crease=30); k.lathe_at(.55, .12, .87, [(.05, 0), (.05, .025), (0, .025)], 6, P.chrome); k.span(-.02, .42, .42, .68, .02, .2, blue_, bevel=.025); k.span(.08, .32, .5, .6, .2, .25, drk); k.beam((.02, -.2, .02), (.02, -.28, 1.1), .03, .03, P.wood_l); k.beam((-.03, -.3, 1.08), (.07, -.3, 1.12), .06, .06, P.chrome)


@model('Interior_KombiDisplay', cat='interior')
def kombi(k):
    k.span(-1.05, 1.05, -.2, -.14, .07, 1.98, blue_, bevel=.012); k.span(-1.05, 1.05, -.21, -.12, 1.86, 1.98, P.white); k.span(-.92, -.42, -.14, .12, 1.0, 1.72, wht, bevel=.03); card(k, -.67, .123, 1.13, .36, .14, drk); card(k, -.72, .126, 1.14, .16, .07, scr); k.lathe_at(-.54, .126, 1.12, [(0, 0)] and [(.02, 0), (.02, .01), (0, .01)], 6, P.chrome); k.cyl((-.67, 0, 1.72), (-.67, 0, 2.1), .05, .05, 8, P.galv); [k.tube([(-.82 + i * .1, 0, 1.0), (-.82 + i * .1, 0, .62), (-.82 + i * .1, -.13, .56)], .014, 4, Mat(METAL, '#B06A3C')) for i in range(4)]
    k.span(-.2, .9, -.13, .0, .3, .86, wht.dark(.9)); m = 11 if k.hi else 5; [k.span(-.2 + 1.1 * i / m + .012, -.2 + 1.1 * (i + 1) / m - .012, 0, .045, .32, .84, wht, bevel=.008 if k.hi else 0, skip='b') for i in range(m)]; k.span(-.22, .92, -.12, .03, .85, .88, wht); [k.cyl((.0 + i * .24, -.1, 1.02), (.0 + i * .24, -.1, 1.8), .035, .035, 8 if k.hi else 5, (P.galv, wht, P.galv, wht)[i]) for i in range(4)]; [k.span(-.08, .8, -.14, -.05, z, z + .03, drk) for z in (1.14, 1.64)]


# ------------------------------------------------------------------ outer dress of older walk-in houses, pool gate, wash apron
def awin(k, u, v, w, h, y=0, lit=0):
    """Window applied on a flat wall: casing, sash, sill (front +y)."""
    f = P.pvc; k.span(u - w / 2 - .09, u + w / 2 + .09, y - .02, y + .05, v - .09, v + h + .12, trim_, skip='b'); card(k, u, y + .053, v + h / 2, w, h, P.glass)
    if k.hi:
        for a, b, c, d in ((u - w / 2, u - w / 2 + .06, v, v + h), (u + w / 2 - .06, u + w / 2, v, v + h), (u - .03, u + .03, v, v + h), (u - w / 2, u + w / 2, v, v + .06), (u - w / 2, u + w / 2, v + h - .06, v + h)): k.span(a, b, y + .04, y + .085, c, d, f, skip='b')
    k.span(u - w / 2 - .14, u + w / 2 + .14, y - .02, y + .15, v - .15, v - .08, P.slab)


trim_ = Mat(PAINT, '#E6DFCF')


@model('Home_Dress', cat='house', lods=3, ao=1.6)
def home(k):
    """Roof, bay window, window casings, plinth and door case around a plain 11 x 10 x 6.1 m house shell; the walls themselves stay paintable."""
    W, D, H = 11.0, 10.0, 6.1
    wm = PV('#E2DACA', 0)
    if k.far:
        k.gable(W, D, H, 1.95, .6, P.tile, wm, soffit=P.wood_d)
        with k.at(0, D / 2, 0):
            k.span(-1.85, 1.85, -.02, .88, 3.24, 5.62, P.wood, skip='b')
            k.span(-.96, .96, -.02, .12, 0, 2.48, trim_, skip='b')
        k.chimney(-3.0, -1.7, H + .9, 1.6, .7)
        return
    for s in 'fblr':
        with k.side(s, W, D)[0]:
            L = W if s in 'fb' else D
            if s == 'f': [k.span(*sorted((x * .86, x * (L / 2 + .06))), -.02, .06, 0, .5, P.plinth, skip='b') for x in (-1, 1)]
            else: k.span(-L / 2 - .06, L / 2 + .06, -.02, .06, 0, .5, P.plinth, skip='b')
            k.span(-L / 2 - .05, L / 2 + .05, -.02, .05, 3.12, 3.28, trim_, skip='b'); k.span(-L / 2 - .08, L / 2 + .08, -.02, .1, H - .2, H, trim_, skip='b')
            if s == 'f': [awin(k, u, v, 1.05, 1.25) for u, v in ((-2.85, 1.05), (2.85, 1.05), (-3.6, 3.75), (3.6, 3.75))]
            elif s == 'b': [awin(k, u, v, 1.2, 1.3) for u in (-3.3, 0, 3.3) for v in (1.05, 3.8)]
            else: [awin(k, u, v, 1.1, 1.3) for u in (-2.6, 2.6) for v in (1.05, 3.8)]; k.downpipe(-L / 2 + .25, .1, H, .1)
    wm = PV('#E2DACA', 0); k.gable(W, D, H, 1.95, .6, P.tile, wm, soffit=P.wood_d)
    with k.at(0, D / 2, 0):   # projecting bay (cumba)
        k.span(-1.85, 1.85, -.02, .84, 3.36, 5.52, P.wood, skip='bt'); k.span(-1.92, 1.92, -.02, .92, 3.22, 3.38, P.wood_d, bevel=.02); k.span(-1.95, 1.95, -.02, .96, 5.5, 5.64, P.wood_d, bevel=.02); [awin(k, u, 3.95, .74, 1.2, .84) for u in (-1.12, 0, 1.12)]
        for i in range(5 if k.hi else 0): x = -1.68 + i * .84; k.span(x - .03, x + .03, .83, .87, 3.4, 5.5, P.wood_d, skip='b')
        for x in (-1.5, 0, 1.5): k.beam((x, .02, 2.62), (x, .78, 3.24), .13, .13, P.wood_d)
        for x in (-.86, .86): k.span(x - .08, x + .08, -.02, .08, 0, 2.36, trim_, skip='b')
        k.span(-.98, .98, -.02, .12, 2.36, 2.5, trim_); k.span(-1.1, 1.1, 0, .5, 0, .035, P.slab, skip='d')
    k.chimney(-3.0, -1.7, H + .9, 1.6, .7)


@model('Pool_Gate', cat='street')
def pgate(k):
    """Entrance arch of the open pool: posts at +-2.45, name board 5.35 x .58 at z 2.85."""
    for x in (-2.45, 2.45): k.span(x - .2, x + .2, -.2, .2, 0, .14, P.concrete, bevel=.03); k.cyl((x, 0, .1), (x, 0, 3.24), .09, .075, 10 if k.hi else 6, P.white); k.lathe_at(x, 0, 3.24, [(.12, 0), (.12, .05), (.04, .08), (.09, .16), (0, .26)], 8, P.chrome); k.tube([(x, 0, 2.05), (x * .93, 0, 2.4), (x * .8, 0, 2.55)], .03, 4, P.white)
    k.span(-2.68, 2.68, -.1, .1, 2.56, 3.14, blue_, bevel=.04); k.span(-2.72, 2.72, -.085, .085, 2.5, 2.57, P.white); n = 12 if k.hi else 6; pts = [(-2.45 + 4.9 * i / n, 0, 3.16 + .5 * math.sin(math.pi * i / n)) for i in range(n + 1)]; k.tube(pts, .035, 5 if k.hi else 3, P.white); [k.beam(pts[i], (pts[i][0], 0, 3.13), .025, .025, P.white, caps=False) for i in range(2, n - 1, 2)]


@model('Wash_Apron', cat='road', lods=1)
def apron(k):
    """Wash bay floor 7.6 x 12.6 m: concrete slabs with joints, grated channel and guide lines."""
    c = Mat(CONCRETE, '#7F7E78'); k.span(-3.8, 3.8, -6.3, 6.3, -.05, .03, c.dark(.6), skip='d')
    for i in range(3):
        for j in range(4): x, y = -3.8 + i * 2.533, -6.3 + j * 3.15; k.face([(x + .02, y + .02, .05), (x + 2.513, y + .02, .05), (x + 2.513, y + 3.13, .05), (x + .02, y + 3.13, .05)], c.dark(1.0 - .06 * ((i + j * 2) % 3)))
    k.face([(-1.75, 2.3, .054), (1.75, 2.3, .054), (1.75, 2.9, .054), (-1.75, 2.9, .054)], P.dark); [k.span(-1.7 + i * .29, -1.58 + i * .29, 2.34, 2.86, .054, .066, P.galv, skip='d') for i in range(12)]
    for x in (-1.6, 1.6): k.face([(x - .06, -6.0, .055), (x + .06, -6.0, .055), (x + .06, 6.0, .055), (x - .06, 6.0, .055)], P.yellow)
