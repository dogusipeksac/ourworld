"""Atlaspark interior: one family of shop fittings (oak, travertine, black steel, brass) for the stores, food court, cinema, arcade and roof terrace.
Slot 1 takes the brand colour of the store. Fronts face +y; tops keep the heights the goods stand on."""
import math
from wk import *
from buildings import PV, PC
TAU = math.tau
bk = Mat(PMETAL, '#2A2D31'); br = P.gold; st = Mat(STONE, '#D8CDB8'); st_d = Mat(STONE, '#B3A68F'); oak = P.wood_l; oak_d = P.wood; wh = Mat(PAINT, '#EDEAE2'); led = Mat(EMIT, '#FFE2AE'); cy = Mat(EMIT, '#6CC9C4'); soil = P.soil
brand = Mat(PAINT, '#B8362B', 1); brandf = Mat(FABRIC, '#B8362B', 1); mir = Mat(WINDOW, '#8FA6AE'); gl = Mat(SHOP, '#5E7F88'); water = Mat(PMETAL, '#3F9DB3'); skin = Mat(PAINT, '#E3D9C9')
G = ['#C8473A', '#E0A93B', '#3E7CA8', '#4E8B57', '#E8DFCB', '#7A5288', '#D9773A', '#2F8D8A']


def n_(k, a, b): return a if k.hi else b


def both(k, q, m): k.face(q, m); k.face(q[::-1], m)


def row(k, x0, x1, y0, y1, z, hs, seed=0, wmin=.14, round_=.3, mats=G, cls=PAINT):
    """A row of packets, tins and bottles along x; one block for the far LOD."""
    if not k.hi: k.span(x0, x1, y0, y1, z, z + sum(hs) / 2, Mat(cls, mats[seed % len(mats)]), skip='db'); return
    x = x0; i = seed * 3
    while x < x1 - .06:
        w = min(wmin * (1 + (i * 7 % 4) * .28), x1 - x); h = hs[0] + (hs[1] - hs[0]) * ((i * 5 % 7) / 6); m = Mat(cls, mats[(i * 3 + seed) % len(mats)])
        if (i * 11 % 10) / 10 < round_: k.lathe_at(x + w / 2, (y0 + y1) / 2, z, [(w * .42, 0), (w * .42, h * .68), (w * .17, h * .86), (w * .17, h), (0, h)], 6, m)
        else: k.span(x, x + w * .92, y0, y1, z, z + h, m, skip='db')
        x += w; i += 1


def plinth(k, w, d, h=.1): k.span(-w / 2 + .05, w / 2 - .05, -d / 2 + .05, d / 2 - .05, 0, h, bk, skip='td')


# ---------------------------------------------------------------- counters
@model('Mall_Counter', cat='interior', lods=3, ao=1.4)
def counter(k):
    """Till counter 4.4 x 0.92, worktop at 1.11; brand coloured front."""
    if k.far:
        k.span(-2.2, 2.2, -.42, .46, 0, 1.05, oak, skip='dt')
        k.span(-2.14, 2.14, .46, .47, .16, .98, brand, skip='b')
        k.span(-2.27, 2.27, -.52, .54, 1.05, 1.11, st)
        k.box((1.1, 0, 1.40), (.44, .06, .34), bk)
        return
    plinth(k, 4.4, .92); k.span(-2.2, 2.2, -.4, .42, .1, 1.05, oak, skip='dt'); k.span(-2.12, 2.12, .42, .46, .18, .98, brand, bevel=.012, skip='b'); k.span(-2.27, 2.27, -.52, .54, 1.05, 1.11, st, bevel=.02)
    k.span(-2.12, 2.12, .455, .47, .52, .55, br, skip='b'); k.span(-2.1, 2.1, .4, .47, .1, .13, led, skip='db')
    for x in (-2.2, 2.2): k.span(x - .04, x + .04, -.42, .47, .1, 1.05, bk, skip='dt')
    if k.hi: [k.span(x - .012, x + .012, .455, .468, .18, .98, brand.dark(.7), skip='b') for x in (-1.06, 0, 1.06)]
    k.beam((1.1, 0, 1.11), (1.1, 0, 1.3), .07, .05, bk); k.box((1.1, .0, 1.43), (.44, .04, .3), bk, bevel=.012); k.face([(.92, -.022, 1.31), (1.28, -.022, 1.31), (1.28, -.022, 1.55), (.92, -.022, 1.55)], cy); k.face([(1.2, .022, 1.36), (1.0, .022, 1.36), (1.0, .022, 1.5), (1.2, .022, 1.5)], led)
    k.box((1.1, -.2, 1.13), (.42, .16, .03), bk); k.box((.62, .1, 1.16), (.12, .2, .09), bk, bevel=.015); k.span(-.5, .3, -.1, .28, 1.11, 1.118, bk, skip='d')


@model('Mall_InfoDesk', cat='interior', ao=1.6)
def info(k):
    w = 3.6; n = n_(k, 12, 6); r = [(1.8 * math.cos(math.pi * i / n), -.35 + 1.0 * math.sin(math.pi * i / n)) for i in range(n + 1)]
    inn = [(x * .74, -.35 + (y + .35) * .5) for x, y in r]
    k.prism(r + inn[::-1], .1, 1.06, oak); k.prism([(x * 1.04, y + (.05 if y > -.3 else 0)) for x, y in r] + [(x * .96, y) for x, y in inn[::-1]], 1.06, 1.13, st, bottom=True); k.prism([(x * .96, y - .03) for x, y in r] + inn[::-1], 0, .1, bk)
    for (x0, y0), (x1, y1) in zip(r, r[1:]): k.beam((x0 * 1.012, y0 + .012, .5), (x1 * 1.012, y1 + .012, .5), .03, .05, br, caps=False); k.beam((x0 * 1.0, y0, .13), (x1 * 1.0, y1, .13), .03, .03, led, caps=False)
    if k.hi:
        for i in range(1, 24): a = math.pi * i / 24; x, y = 1.812 * math.cos(a), -.35 + 1.012 * math.sin(a); k.beam((x, y, .16), (x, y, 1.04), .03, .03, oak_d, caps=False)
    for x in (-1.28, 1.28): k.cyl((x, -.2, 1.1), (x, -.2, 2.62), .035, .035, 8, br)
    k.span(-1.4, 1.4, -.24, -.16, 2.1, 2.6, bk, bevel=.02); k.span(-1.4, 1.4, -.165, -.15, 2.1, 2.13, br, skip='b')
    for x in (-.75, .75): k.box((x, -.0, 1.33), (.4, .03, .27), bk, bevel=.01); k.box((x, -.02, 1.15), (.18, .14, .03), bk); k.face([(x - .17, -.017, 1.22), (x + .17, -.017, 1.22), (x + .17, -.017, 1.44), (x - .17, -.017, 1.44)], cy)
    k.lathe_at(0, .3, 1.13, [(.09, 0), (.11, .12), (.08, .2), (0, .2)], 8, st_d); k.blob((0, .3, 1.42), (.18, .18, .16), P.leaf, 1, .2)


@model('Mall_FoodKiosk', cat='interior', ao=1.6)
def food(k):
    """Dessert kiosk 2.8 x 1.25 with a glazed display and a hanging sign board."""
    plinth(k, 2.8, 1.2); k.span(-1.4, 1.4, -.6, .5, .1, 1.0, wh, skip='dt'); k.span(-1.34, 1.34, .5, .54, .16, .94, brand, bevel=.012, skip='b'); k.span(-1.48, 1.48, -.66, .62, 1.0, 1.08, st, bevel=.02); k.span(-1.34, 1.34, .535, .55, .5, .53, br, skip='b')
    k.span(-1.2, .3, .05, .5, 1.08, 1.12, br); k.face([(.3, .5, 1.12), (-1.2, .5, 1.12), (-1.2, .34, 1.46), (.3, .34, 1.46)], gl); k.span(-1.2, .3, .02, .36, 1.46, 1.49, br)
    for x in (-1.2, .3): k.face([(x, .05, 1.12), (x, .5, 1.12), (x, .34, 1.46), (x, .05, 1.46)][::(1 if x > 0 else -1)], gl)
    k.box((.85, -.1, 1.28), (.5, .4, .4), bk, bevel=.03); k.lathe_at(.72, -.1, 1.48, [(.14, 0), (.14, .05), (0, .07)], 10, P.chrome); k.lathe_at(1.0, -.1, 1.48, [(.14, 0), (.14, .05), (0, .07)], 10, P.chrome)
    for x in (-1.36, 1.36): k.cyl((x, -.5, 1.05), (x, -.5, 2.75), .035, .035, 8, bk)
    k.span(-1.55, 1.55, -.75, .75, 2.72, 2.82, bk, bevel=.02); k.span(-1.55, 1.55, -.06, .0, 2.1, 2.6, bk, bevel=.02)
    [k.beam((x, -.03, 2.6), (x, -.03, 2.72), .03, .03, bk) for x in (-1.2, 1.2)]; n = n_(k, 10, 2)
    for i in range(n): a, b = -1.55 + 3.1 * i / n, -1.55 + 3.1 * (i + 1) / n; both(k, [(b, .76, 2.5), (a, .76, 2.5), (a, .74, 2.76), (b, .74, 2.76)], brandf if i % 2 else Mat(FABRIC, '#EFE8D8'))


@model('Mall_RoofKiosk', cat='interior', lods=3, ao=2)
def roofk(k):
    """Terrace restaurant 4.6 m wide: counter, grill wall with menu, timber canopy and fascia (sign plane y 0.75, z 3.08)."""
    if k.far:
        k.span(-2.3, 2.3, -.5, .52, 0, 1.08, oak, skip='dt'); k.span(-2.4, 2.4, -.62, .64, 1.08, 1.17, st)
        k.span(-2.4, 2.4, -1.74, -1.56, 0, 2.95, Mat(TILE, '#E8E2D4'), skip='d')
        k.span(-2.55, 2.55, -1.85, .74, 2.82, 3.38, brand)
        return
    plinth(k, 4.6, 1.1); k.span(-2.3, 2.3, -.5, .5, .1, 1.08, oak, skip='dt'); k.span(-2.22, 2.22, .5, .55, .18, 1.0, brand, bevel=.012, skip='b'); k.span(-2.4, 2.4, -.62, .64, 1.08, 1.17, st, bevel=.02); k.span(-2.22, 2.22, .545, .56, .56, .59, br, skip='b')
    k.span(-2.4, 2.4, -1.74, -1.56, 0, 2.95, Mat(TILE, '#E8E2D4'), skip='d'); k.span(-2.4, 2.4, -1.56, -1.0, .0, .9, P.galv, bevel=.02, skip='d'); k.span(-2.42, 2.42, -1.58, -.98, .9, .94, P.chrome)
    k.span(-1.85, 1.85, -1.56, -1.5, 1.62, 2.5, bk, bevel=.02)
    for i in range(3): x = 1.2 - i * 1.2; k.face([(x + .52, -1.495, 1.7), (x - .52, -1.495, 1.7), (x - .52, -1.495, 2.42), (x + .52, -1.495, 2.42)], led if i != 1 else brand); [k.span(x - .4, x + .4 - .2 * (j % 2), -1.495, -1.488, 1.8 + j * .13, 1.84 + j * .13, bk if i != 1 else wh, skip='b') for j in range(4 if k.hi else 0)]
    k.span(-2.0, -.7, -1.5, -1.05, .94, 1.12, bk, bevel=.02); k.span(-1.9, -.8, -1.45, -1.1, 1.12, 1.13, Mat(EMIT, '#E8762E'), skip='d'); [k.beam((-1.9 + i * .22, -1.46, 1.16), (-1.9 + i * .22, -1.06, 1.16), .02, .02, P.chrome) for i in range(6 if k.hi else 0)]
    k.lathe_at(1.2, -1.28, .94, [(.2, 0), (.22, .26), (.16, .3), (0, .3)], 10, P.chrome); k.lathe_at(1.75, -1.28, .94, [(.14, 0), (.14, .34), (0, .36)], 10, P.chrome)
    for x in (-2.36, 2.36): k.span(x - .06, x + .06, .46, .58, 1.17, 2.9, bk, skip='td'); k.beam((x, .52, 2.4), (x, -.1, 2.96), .06, .06, bk)
    k.span(-2.55, 2.55, -1.85, .72, 2.95, 3.05, oak_d, bevel=.02)
    for i in range(n_(k, 9, 0)): x = -2.3 + i * .575; k.span(x - .04, x + .04, -1.7, .62, 2.85, 2.95, oak, skip='t')
    k.span(-2.55, 2.55, .58, .74, 2.8, 3.36, brand, bevel=.02); k.span(-2.57, 2.57, .57, .76, 2.75, 2.8, br); k.span(-2.57, 2.57, .57, .76, 3.36, 3.4, bk)
    for x in (-1.4, 0, 1.4): k.lathe_at(x, -.1, 2.3, [(.17, 0), (.05, .2), (0, .2)], 10, bk); k.beam((x, -.1, 2.5), (x, -.1, 2.95), .02, .02, bk); k.lathe_at(x, -.1, 2.24, [(0, 0), (.06, .04), (0, .08)], 6, led)


@model('Mall_LoungeBar', cat='interior', ao=2)
def lounge(k):
    """Terrace bar 7.4 x 1.35, worktop 1.2; sign plane y -0.38, z 3.25."""
    plinth(k, 7.4, 1.3); k.span(-3.7, 3.7, -.6, .6, .1, 1.12, oak_d, skip='dt'); k.span(-3.8, 3.8, -.72, .78, 1.12, 1.2, st, bevel=.02); n = n_(k, 26, 0)
    for i in range(n): x = -3.6 + 7.2 * i / max(1, n - 1); k.beam((x, .615, .14), (x, .615, 1.1), .06, .05, oak if i % 2 else oak_d, caps=False)
    k.span(-3.7, 3.7, .6, .66, .24, .28, br); k.span(-3.66, 3.66, .62, .68, 1.07, 1.1, led)
    for x in (-3.7, 3.7): k.span(x - .06, x + .06, -.62, -.5, 1.2, 3.62, bk, skip='td')
    k.span(-4.0, 4.0, -.7, -.41, 2.89, 3.61, bk, bevel=.025); k.span(-4.0, 4.0, -.42, -.4, 2.86, 2.9, br); k.span(-3.9, 3.9, -.6, -.5, 2.8, 2.88, led)
    for z in (1.72, 2.2): k.span(-3.2, 3.2, -.68, -.44, z, z + .035, oak); row(k, -3.1, 3.1, -.62, -.5, z + .035, (.18, .34), 2, .27, .8)
    for x in (-3.0, -1.0, 1.0, 3.0): k.beam((x, -.56, 1.2), (x, -.56, 2.89), .03, .03, br, caps=False)
    for x in (-3.3, 3.35): k.box((x, -.2, 1.42), (.55, .5, .44), P.chrome, bevel=.03); k.span(x - .2, x + .2, .05, .12, 1.26, 1.3, bk)


# ---------------------------------------------------------------- shelves, tables, show cases (long side along y, like the old boxes)
@model('Mall_Gondola', cat='interior', ao=1.2)
def gondola(k):
    """Double sided grocery shelf 0.95 x 3.2 x 1.9."""
    k.span(-.46, .46, -1.58, 1.58, 0, .14, bk, skip='d'); k.span(-.03, .03, -1.58, 1.58, .14, 1.86, wh, skip='d'); k.span(-.3, .3, -1.6, 1.6, 1.8, 1.9, brand, bevel=.02)
    for y in (-1.6, 1.6): k.span(-.4, .4, y - .02, y + .02, .1, 1.8, wh, skip='d')
    for s in (-1, 1):
        for j, z in enumerate((.14, .58, 1.0, 1.4)):
            d = .44 - j * .045; k.span(*sorted((s * .03, s * d)), -1.56, 1.56, z, z + .03, wh); k.span(*sorted((s * d, s * (d + .014))), -1.56, 1.56, z - .02, z + .05, brand, skip='d')
            with k.at(0, 0, 0, rz=-90 * s): row(k, -1.52, 1.52, .1, d - .03, z + .03, (.2, .32), j + (3 if s > 0 else 0), .23, .2)


@model('Mall_Stand', cat='interior', ao=1.1)
def stand(k):
    """Low goods table 0.8 x 3.0, top at 0.90, with a stocked shelf below."""
    for x in (-.35, .35):
        for y in (-1.42, 0, 1.42): k.span(x - .025, x + .025, y - .025, y + .025, 0, .82, bk, skip='td')
    k.span(-.4, .4, -1.5, 1.5, .82, .9, oak, bevel=.015); k.span(-.36, .36, -1.45, 1.45, .2, .24, oak_d); k.span(-.41, .41, -1.51, 1.51, .815, .835, br, skip='td')
    for y in ((-.95, -.35, .35, .95) if k.hi else (0,)): w = .27 if k.hi else 1.3; k.span(-.3, .3, y - w, y + w, .24, .56, Mat(WOOD, '#A87C4C'), skip='dt', bevel=0); k.span(-.27, .27, y - w + .03, y + w - .03, .5, .54, Mat(FABRIC, G[int(abs(y) * 10) % 8]), skip='d')


@model('Mall_ClothTable', cat='interior', lods=3, ao=1.1)
def ctable(k):
    """Folded clothes table 0.9 x 3.8, top 0.90: brand coloured panel ends and stacks on the lower shelf."""
    if k.far:
        k.span(-.44, .44, -1.9, 1.9, .83, .9, wh)
        for y in (-1.84, 1.84): k.span(-.4, .4, y - .04, y + .04, 0, .83, oak, skip='td')
        k.span(-.32, .32, -1.6, 1.6, .14, .76, Mat(FABRIC, G[1]), skip='d')
        return
    for y in (-1.86, 0, 1.86): k.span(-.4, .4, y - .03, y + .03, 0, .83, oak, skip='td')
    k.span(-.44, .44, -1.9, 1.9, .83, .9, wh, bevel=.015); k.span(-.38, .38, -1.84, 1.84, .1, .14, oak); k.span(-.38, .38, -1.84, 1.84, .46, .49, oak)
    for z in (.14, .49):
        for i in range(8 if k.hi else 2):
            y = -1.6 + i * (.457 if k.hi else 3.2); w = .17 if k.hi else .2; c = G[(i * 3 + int(z * 10)) % 8]
            for j in range(3 if k.hi else 1): k.span(-.3, .3, y - w, y + w, z + j * .085, z + .08 + j * .085, Mat(FABRIC, G[(i * 3 + j * 2 + int(z * 10)) % 8]), bevel=0, skip='d')


@model('Mall_Rack', cat='interior', lods=3, ao=1.1)
def rack(k):
    """Wall rail with hanging clothes, 0.55 x 3.6, 1.75 high; clothes hang free on both sides."""
    if k.far:
        for y in (-1.76, 1.76): k.span(-.04, .04, y - .04, y + .04, 0, 1.72, bk, skip='d')
        k.span(-.24, .24, -1.68, 1.68, .65, 1.62, Mat(FABRIC, '#33475E'))
        k.span(-.22, .22, -1.74, 1.74, .22, .26, oak)
        return
    for y in (-1.76, 1.76): k.beam((0, y, 0), (0, y, 1.72), .05, .05, bk); k.span(-.26, .26, y - .03, y + .03, 0, .05, bk)
    k.cyl((0, -1.8, 1.7), (0, 1.8, 1.7), .022, .022, 6, br); k.span(-.22, .22, -1.74, 1.74, .22, .26, oak); n = n_(k, 20, 6)
    for i in range(n):
        y = -1.62 + 3.24 * i / (n - 1); m = Mat(FABRIC, [G[2], G[7], G[0], '#33475E', '#D8C7A3', G[3]][i // max(1, n // 6) % 6]); L = .95 if i // max(1, n // 6) % 2 else .78; t = .05 if k.hi else .2
        q = [(-.25, .0), (-.24, -.16), (-.2, -L), (.2, -L), (.24, -.16), (.25, .0), (.08, .07), (-.08, .07)]; q = [(x, 1.56 + z) for x, z in q]
        k.face([(x, y + t, z) for x, z in q][::-1], m); k.face([(x, y - t, z) for x, z in q], m); [k.face([(a[0], y - t, a[1]), (b[0], y - t, b[1]), (b[0], y + t, b[1]), (a[0], y + t, a[1])][::-1], m) for a, b in zip(q, q[1:] + q[:1])]
        if k.hi: k.beam((0, y, 1.62), (0, y, 1.7), .012, .012, P.chrome, caps=False)
    for i in range(5 if k.hi else 1): k.span(-.17, .17, -1.5 + i * .72, -1.2 + i * .72, .26, .4, Mat(PAINT, G[i]), skip='d')


@model('Mall_WallShelf', cat='interior', lods=3, ao=1.2)
def wshelf(k):
    """Wall unit 2.6 m along y, 0.6 deep, 2.2 high; front +x. Brand crown, stocked glass shelves with light strips."""
    if k.far:
        k.span(-.3, .28, -1.3, 1.3, 0, 1.98, wh, skip='d')
        k.span(-.3, .3, -1.32, 1.32, 1.98, 2.2, brand)
        for j, z in enumerate((.55, 1.0, 1.45)):
            k.face([(.29, -1.24, z - .12), (.29, 1.24, z - .12), (.29, 1.24, z + .14), (.29, -1.24, z + .14)], Mat(PAINT, G[j * 2]))
        return
    k.span(-.3, -.26, -1.3, 1.3, 0, 2.2, wh, skip='d'); k.span(-.3, .28, -1.3, 1.3, 0, .4, wh, skip='d', bevel=0); k.span(-.3, .3, -1.32, 1.32, 1.98, 2.2, brand, bevel=.02); k.span(.28, .295, -1.28, 1.28, .19, .21, br, skip='b')
    for y in (-1.3, 0, 1.3): k.span(-.28, .22, y - .02, y + .02, .4, 1.98, wh, skip='d')
    for j, z in enumerate((.4, .8, 1.2, 1.6)):
        if j: k.span(-.26, .2, -1.28, 1.28, z, z + .02, P.chrome)
        k.span(-.26, -.24, -1.27, 1.27, z + .36, z + .375, led, skip='b')
        with k.at(0, 0, 0, rz=-90): [row(k, a, b, -.14, .1, z + .02, (.13, .27), j * 2 + i, .17, .45) for i, (a, b) in enumerate(((-1.24, -.05), (.05, 1.24)))]


@model('Mall_ShoeWall', cat='interior', ao=1.2)
def shoes(k):
    """Shoe wall 2.6 m along y, front +x."""
    k.span(-.3, -.24, -1.3, 1.3, 0, 2.2, oak, skip='d'); k.span(-.3, .3, -1.32, 1.32, 2.06, 2.2, brand, bevel=.02); k.span(-.3, .3, -1.3, 1.3, 0, .16, bk, skip='d')
    for y in (-1.3, 1.3): k.span(-.28, .26, y - .025, y + .025, .16, 2.06, oak, skip='d')
    for j in range(5):
        z = .16 + j * .38; k.span(-.24, .24, -1.27, 1.27, z, z + .025, wh); k.span(-.24, -.225, -1.27, 1.27, z + .33, z + .345, led, skip='b')
        for i in range(6 if k.hi else 2):
            y = -1.06 + i * (.424 if k.hi else 2.1); m = Mat(FABRIC, G[(i * 3 + j * 5) % 8]); w = 1 if k.hi else 2
            for s in ((-.065, .065) if k.hi else (0,)):
                k.span(-.12, .2, y + s - .05 * w, y + s + .05 * w, z + .025, z + .06, wh, skip='d'); k.span(-.12, .18, y + s - .045 * w, y + s + .045 * w, z + .06, z + .11, m, skip='db'); k.span(-.12, .02, y + s - .042 * w, y + s + .042 * w, z + .11, z + .18, m, skip='db')


@model('Mall_Showcase', cat='interior', ao=1.1)
def case(k):
    """Glass jewellery case 1.55 x 0.84, top 0.99; front +y."""
    plinth(k, 1.55, .84); k.span(-.77, .77, -.42, .42, .08, .62, oak_d, skip='d'); k.span(-.7, .7, .42, .435, .16, .54, brand, bevel=.008, skip='b'); k.span(-.72, .72, -.37, .37, .62, .66, Mat(FABRIC, '#F0E6D4'), skip='d')
    for x in (-.76, .76): [k.beam((x, y, .62), (x, y, .97), .025, .025, br, caps=False) for y in (-.41, .41)]
    for y in (-.41, .41): k.face([(.75, y, .64), (-.75, y, .64), (-.75, y, .96), (.75, y, .96)][::(1 if y > 0 else -1)], gl)
    for x in (-.76, .76): k.face([(x, -.4, .64), (x, .4, .64), (x, .4, .96), (x, -.4, .96)][::(1 if x > 0 else -1)], gl)
    k.span(-.78, .78, -.43, .43, .955, .99, brand, bevel=.008); k.span(-.79, .79, -.44, .44, .95, .965, br, skip='td')


@model('Mall_TechTable', cat='interior', ao=1.1)
def tech(k):
    """Device table 1.35 x 2.2, top 1.03; tablets and phones lie in a frame round the free middle."""
    for y in (-.95, .95): k.span(-.6, .6, y - .06, y + .06, 0, .95, oak, skip='td')
    k.span(-.68, .68, -1.1, 1.1, .95, 1.03, wh, bevel=.02); k.span(-.6, .6, -.89, .89, .3, .34, oak); k.span(-.69, .69, -1.11, 1.11, .945, .96, brand, skip='td')
    for i in range(4 if k.hi else 0):
        y = -.78 + i * .52
        for s in (-1, 1): k.span(s * .5 - .09, s * .5 + .09, y - .13, y + .13, 1.03, 1.042, bk, skip='d'); k.face([(s * .5 - .078, y - .115, 1.044), (s * .5 + .078, y - .115, 1.044), (s * .5 + .078, y + .115, 1.044), (s * .5 - .078, y + .115, 1.044)], cy if (i + s) % 2 else Mat(EMIT, '#7F9BD8'))
    for i in range(4 if k.hi else 1): y = -.7 + i * .46; k.span(-.42, .42, y - (.17 if k.hi else -0), y + (.17 if k.hi else 1.4), .34, .58, Mat(PAINT, ['#E8E4DA', '#33475E', G[1], G[7]][i]), skip='d')


@model('Mall_WallTV', cat='interior', ao=0.8)
def tv(k):
    """TV 2.55 along y, front +x, centre at z 0."""
    k.span(-.05, .035, -1.27, 1.27, -.73, .73, bk, bevel=.015); q = [(.037, -1.22, -.67), (.037, 1.22, -.67), (.037, 1.22, .67), (.037, -1.22, .67)]; k.face(q, Mat(EMIT, '#3E6FA0'))
    k.face([(.04, -1.22, -.67), (.04, 1.22, -.67), (.04, 1.22, -.2), (.04, .5, .1), (.04, 0, -.18), (.04, -.6, .22), (.04, -1.22, -.1)], Mat(EMIT, '#2F6A5A')); n = n_(k, 12, 6); k.face([(.041, .75 + .17 * math.cos(TAU * i / n), .36 + .17 * math.sin(TAU * i / n)) for i in range(n)], led)


@model('Mall_ChinaTable', cat='interior', ao=1.1)
def china(k):
    """Porcelain table 1.25 x 2.3, top 0.96, brand coloured cloth runner, plates and bowls round the free middle."""
    for x in (-.5, .5): [k.lathe_at(x, y, 0, [(.05, 0), (.035, .3), (.06, .7), (.06, .88)], n_(k, 8, 5), oak_d) for y in (-1.0, 1.0)]
    k.span(-.62, .62, -1.15, 1.15, .88, .955, oak, bevel=.018); k.span(-.22, .22, -1.17, 1.17, .953, .96, brandf); [k.face([(-.22 * s, s * 1.17, .7), (.22 * s, s * 1.17, .7), (.22 * s, s * 1.17, .955), (-.22 * s, s * 1.17, .955)][::-1], brandf) for s in (-1, 1)]
    k.span(-.5, .5, -1.0, 1.0, .26, .3, oak)
    for i in range(4 if k.hi else 0): s = -1 if i % 2 else 1; y = -.8 + i * .53; k.lathe_at(s * .44, y, .955, [(.05, 0), (.13, .015), (.14, .025), (0, .02)], 10, wh); k.lathe_at(s * .44, y, .975, [(.03, 0), (.075, .05), (.06, .05), (0, .03)], 8, Mat(PAINT, G[(i * 2) % 8]))
    for i in range(5): y = -.8 + i * .4; k.lathe_at(-.2 + .4 * (i % 2), y, .3, [(.12, 0), (.17, .16), (.1, .24), (0, .24)], n_(k, 8, 5), Mat(PAINT, ['#EDE7DA', '#D8A4A0', '#8FA9B8', '#EDE7DA', '#C79A3C'][i]))


@model('Mall_Bookcase', cat='interior', ao=1.2)
def books(k):
    """Bookcase 3.6 x 0.55 x 2.3, front +y."""
    w = P.wood_d; k.span(-1.8, 1.8, -.27, -.22, 0, 2.3, w, skip='d'); k.span(-1.84, 1.84, -.28, .3, 2.2, 2.3, w, bevel=.02); k.span(-1.8, 1.8, -.25, .25, 0, .12, w, skip='d'); k.span(-1.8, 1.8, .28, .305, 2.21, 2.24, br, skip='b')
    for x in (-1.8, -.6, .6, 1.8): k.span(x - .025, x + .025, -.24, .26, .1, 2.2, w, skip='td')
    for j in range(5):
        z = .12 + j * .415; k.span(-1.78, 1.78, -.22, .24, z, z + .03, w)
        for i in range(3):
            a = -1.76 + i * 1.2; full = 1.12 if (i + j) % 3 else .8; row(k, a, a + full, -.12, .14, z + .03, (.22, .33), i * 3 + j, .07 if k.hi else .3, 0)
            if full < 1 and k.hi: k.span(a + .86, a + 1.1, -.1, .16, z + .03, z + .09, Mat(PAINT, G[(i + j) % 8]), skip='d'); k.span(a + .88, a + 1.08, -.08, .14, z + .09, z + .14, Mat(PAINT, G[(i + j + 3) % 8]), skip='d')


@model('Mall_BookTable', cat='interior', ao=1.1)
def btable(k):
    """Book table 2.8 x 0.96, top 0.92: record crates below."""
    for x in (-1.32, 1.32): k.span(x - .05, x + .05, -.44, .44, 0, .85, oak_d, skip='td')
    k.span(-1.4, 1.4, -.48, .48, .85, .92, oak, bevel=.015); k.span(-1.27, 1.27, -.4, .4, .16, .2, oak_d)
    for i in range(4):
        x = -.93 + i * .62; k.span(x - .27, x + .27, -.36, .36, .2, .48, Mat(WOOD, '#A87C4C'), skip='dt')
        for j in range(6 if k.hi else 1): y = -.3 + j * .11; k.span(x - .24, x + .24, y, y + (.03 if k.hi else .6), .24, .56, Mat(PAINT, G[(i * 2 + j) % 8]), skip='d')


@model('Mall_Cooler', cat='interior', ao=1.4)
def cooler(k):
    """Wall of glass door fridges 8.8 x 0.4 x 2.5, front +y."""
    k.span(-4.4, 4.4, -.2, -.14, 0, 2.5, wh, skip='d'); k.span(-4.4, 4.4, -.2, .2, 0, .22, bk, skip='d'); k.span(-4.42, 4.42, -.2, .24, 2.16, 2.5, brand, bevel=.02); n = 8
    for i in range(n + 1): x = -4.4 + 8.8 * i / n; k.span(x - .035, x + .035, -.16, .2, .22, 2.16, bk, skip='td')
    for i in range(n):
        a = -4.4 + 1.1 * i + .05; k.span(a, a + 1.0, .17, .19, .22, .26, P.chrome); k.span(a, a + 1.0, .17, .19, 2.12, 2.16, P.chrome)
        if k.hi: k.span(a + .06, a + .09, .2, .25, .8, 1.5, P.chrome)
        k.span(a, a + 1.0, -.13, -.11, 2.05, 2.12, led)
        for j, z in enumerate((.26, .74, 1.2, 1.64)): k.span(a, a + 1.0, -.14, .12, z, z + .02, P.chrome); row(k, a + .04, a + .98, -.08, .08, z + .02, (.2, .34), i + j * 3, .2, .35)


@model('Mall_Vanity', cat='interior', lods=3, ao=1)
def vanity(k):
    """Low goods cabinet 0.78 x 2.2, top 0.92, drawers and brand edge on both long sides."""
    if k.far:
        k.span(-.37, .37, -1.08, 1.08, 0, .84, wh, skip='d')
        k.span(-.39, .39, -1.1, 1.1, .84, .92, st)
        return
    k.span(-.33, .33, -1.04, 1.04, 0, .1, bk, skip='td'); k.span(-.37, .37, -1.08, 1.08, .1, .84, wh, skip='td'); k.span(-.39, .39, -1.1, 1.1, .84, .92, st, bevel=.015 if k.hi else 0); k.span(-.385, .385, -1.095, 1.095, .815, .84, brand, skip='td')
    for s in (-1, 1):
        for i in range(3 if k.hi else 1):
            y = (-.7 + i * .7) if k.hi else 0
            hw = .33 if k.hi else 1.02
            for z0, z1 in ((.14, .46), (.49, .79)):
                k.span(*sorted((s * .37, s * .385)), y - hw, y + hw, z0, z1, oak, bevel=0, skip='d')
                if k.hi: k.span(*sorted((s * .385, s * .405)), y - .1, y + .1, z1 - .07, z1 - .045, br, skip='')


@model('Mall_GatePost', cat='interior', lods=3, ao=.8)
def gpost(k):
    """Goods alarm post 1.56 high, 0.34 deep along y; the lamp strip itself stays in the game."""
    if k.far:
        k.span(-.07, .07, -.15, .15, 0, 1.54, bk, skip='d')
        k.span(-.08, .08, -.12, .12, 1.02, 1.12, brand)
        return
    k.span(-.1, .1, -.19, .19, 0, .05, P.chrome, bevel=.012); k.span(-.07, .07, -.15, .15, .05, .14, bk, bevel=.012); n = n_(k, 6, 3); p = [(-.13, .1)] + [(-.13 * math.cos(math.pi * i / n), 1.4 + .15 * math.sin(math.pi * i / n)) for i in range(n + 1)] + [(.13, .1)]
    for a, b in zip(p, p[1:]): k.beam((0, a[0], a[1]), (0, b[0], b[1]), .07, .05, bk)
    for x, sg in ((.012, 1), (-.012, -1)): q = [(x, a, b) for a, b in p]; k.face(q[::-1] if sg > 0 else q, gl)
    k.span(-.05, .05, -.11, .11, 1.02, 1.12, brand)


# ---------------------------------------------------------------- open pool of the sports complex
@model('Pool_Deck', cat='street', ao=2)
def pdeck(k):
    """Sun deck 22 x 15.6 m round a 14 x 8.4 m basin, top 1.38; stairs at +y with cheek walls and rails, ladders, starting blocks. Old colliders stay."""
    H = 1.38; w1 = Mat(STONE, '#CDBFA6'); sl = Mat(STONE, '#DACFBB'); jt = Mat(STONE, '#9C907B'); tl = Mat(TILE, '#3F9DB3'); cap = Mat(STONE, '#E8E2D4'); navy = Mat(PMETAL, '#2C5C94')
    for s in 'fblr':
        ctx, L = k.side(s, 22, 15.6)
        with ctx:
            k.wall(-L / 2, L / 2, 0, H - .1, w1); k.span(-L / 2 - .06, L / 2 + .06, 0, .06, 0, .22, jt, skip='bd'); k.span(-L / 2 - .1, L / 2 + .1, 0, .1, H - .12, H - .005, cap, skip='b'); n = int(L / 2.6)
            for i in range(n + 1): u = -L / 2 + L * i / n; k.span(u - .16, u + .16, 0, .07, .22, H - .12, sl, skip='bdt')
            k.span(-L / 2, L / 2, 0, .02, .62, .74, tl, skip='b')
            if k.hi:
                for i in range(n):
                    u = -L / 2 + L * (i + .5) / n
                    if s != 'f' or abs(u) > 2.8: k.span(u - .18, u + .18, 0, .05, .9, 1.02, bk, skip='b'); k.span(u - .14, u + .14, .05, .055, .92, .98, led, skip='b')
    for (x0, x1, y0, y1, nx, ny) in ((-11, 11, 4.2, 7.8, 11, 2), (-11, 11, -7.8, -4.2, 11, 2), (-11, -7, -4.2, 4.2, 2, 4), (7, 11, -4.2, 4.2, 2, 4)):
        k.face([(x0, y0, H - .008), (x1, y0, H - .008), (x1, y1, H - .008), (x0, y1, H - .008)], jt)
        if not k.hi: nx = ny = 1
        for i in range(nx):
            for j in range(ny): a, b, c, d = x0 + (x1 - x0) * i / nx + .02, x0 + (x1 - x0) * (i + 1) / nx - .02, y0 + (y1 - y0) * j / ny + .02, y0 + (y1 - y0) * (j + 1) / ny - .02; k.face([(a, c, H), (b, c, H), (b, d, H), (a, d, H)], sl if (i + j) % 3 else sl.dark(.94))
    for q in ((-7.3, 7.3, 4.17, 4.5), (-7.3, 7.3, -4.5, -4.17), (-7.3, -6.97, -4.17, 4.17), (6.97, 7.3, -4.17, 4.17)): k.span(*q, H - .02, H + .05, cap, bevel=.02, skip='')
    for q in ((-7.5, 7.5, 4.52, 4.72), (-7.5, 7.5, -4.72, -4.52), (-7.72, -7.52, -4.7, 4.7), (7.52, 7.72, -4.7, 4.7)): k.span(*q, H, H + .006, Mat(PMETAL, '#6B7075'), skip='d')
    for s in range(6):
        h = (s + 1) * H / 6; y = 10.35 - s * .44; k.span(-2.1, 2.1, y - .23, y + .23, 0, h - .05, w1, skip='d' if s else 'd'); k.span(-2.12, 2.12, y - .23, y + .25, h - .05, h, sl, bevel=.012); k.span(-2.0, 2.0, y + .17, y + .2, h, h + .004, tl, skip='d')
    for x in (-2.15, 2.15):
        k.face([(x + math.copysign(.17, x), 10.75, 0), (x + math.copysign(.17, x), 7.8, 0), (x + math.copysign(.17, x), 7.8, H), (x + math.copysign(.17, x), 10.75, .3)][::(-1 if x > 0 else 1)], w1); k.face([(x - .17, 10.75, 0), (x + .17, 10.75, 0), (x + .17, 10.75, .3), (x - .17, 10.75, .3)][::-1], w1); i = x - math.copysign(.03, x); k.face([(i, 10.75, 0), (i, 7.8, 0), (i, 7.8, H), (i, 10.75, .3)][::(1 if x > 0 else -1)], w1)
        k.beam((x, 10.78, .33), (x, 7.8, H + .03), .4, .07, cap); k.tube([(x, 10.6, .36), (x, 10.6, 1.18), (x, 10.4, 1.26), (x, 7.95, 2.26), (x, 7.7, 2.3), (x, 7.7, H)], .03, 6, P.chrome); k.beam((x, 9.2, .95), (x, 9.2, 1.72), .04, .04, P.chrome)
    for x, y, rz in ((6.98, 2.2, 90), (3.5, -4.18, 0)):
        with k.at(x, y, 0, rz=rz):
            for u in (-.26, .26): k.tube([(u, .1, .3), (u, .1, 1.7), (u, .02, 1.98), (u, -.2, 2.08), (u, -.5, 1.95), (u, -.56, H)], .024, 6, P.chrome)
            for i in range(4): k.span(-.26, .26, .06, .16, .36 + i * .28, .39 + i * .28, P.chrome)
    for i, y in enumerate((-1.9, 1.9)):
        k.span(-7.72, -7.2, y - .26, y + .26, H, H + .4, cap, bevel=.03, skip='d'); k.face([(-7.73, y + .15, H + .1), (-7.73, y - .15, H + .1), (-7.73, y - .15, H + .34), (-7.73, y + .15, H + .34)], navy); k.beam((-7.68, y, H + .455), (-6.98, y, H + .455), .62, .07, navy); k.span(-7.6, -7.05, y - .27, y + .27, H + .49, H + .503, bk, skip='d')


# ---------------------------------------------------------------- small shop pieces
@model('Mall_Mannequin', cat='interior', lods=3, ao=.8)
def mann(k):
    """Dressed dummy on a round plinth: slot 1 = top, trousers from the accent slot."""
    if k.far:
        tr = Mat(FABRIC, '#3A4658', 2)
        k.lathe_at(0, 0, 0, [(.33, 0), (.33, .14), (0, .14)], 6, st)
        k.span(-.16, .16, -.10, .10, .14, .92, tr, skip='d')
        k.span(-.22, .22, -.11, .11, .92, 1.50, brandf)
        k.box((0, 0, 1.69), (.16, .16, .24), skin)
        return
    n = n_(k, 14, 8); k.lathe_at(0, 0, 0, [(.33, 0), (.33, .12), (.31, .14), (0, .14)], n, st); k.lathe_at(0, 0, .1, [(.335, 0), (.335, .025)], n, br); m = n_(k, 8, 6); tr = Mat(FABRIC, '#3A4658', 2); top = brandf
    for s in (-1, 1):
        k.tube([(s * .1, .02, .2), (s * .105, 0, .55), (s * .095, 0, .92)], .066, m, tr); k.span(s * .1 - .045, s * .1 + .045, -.07, .17, .14, .21, bk, bevel=.015)
        k.tube([(s * .2, 0, 1.42), (s * .27, -.02, 1.16), (s * .25, .07, .93)], .046, m, top); k.blob((s * .25, .09, .88), (.04, .05, .06), skin, 0, 0)
    with k.at(s=1): k.x = k.x @ Matrix.Diagonal((1, .62, 1, 1)); k.lathe([(.15, .86), (.17, .95), (.145, 1.12), (.19, 1.34), (.2, 1.42), (.1, 1.5), (.055, 1.53)], n_(k, 12, 8), top)
    k.lathe_at(0, 0, 1.48, [(.05, 0), (.045, .1)], m, skin); k.lathe_at(0, .01, 1.56, [(0, 0), (.06, .02), (.085, .12), (.08, .2), (.045, .26), (0, .275)], n_(k, 10, 6), skin)


@model('Mall_Mirror', cat='interior', ao=.6)
def mirror(k):
    """Wall mirror 1.1 x 1.95 along y, front +x, centre at z 0."""
    k.span(-.04, .03, -.55, .55, -.97, .97, br, bevel=.02); k.face([(.034, -.49, -.91), (.034, .49, -.91), (.034, .49, .91), (.034, -.49, .91)], mir)


@model('Mall_Espresso', cat='interior', ao=.6)
def esp(k):
    """Two group espresso machine with grinder and cups, 0.85 x 0.45 x 0.5."""
    k.span(-.4, .2, -.2, .2, .04, .4, P.chrome, bevel=.03); k.span(-.4, .2, .2, .3, .03, .07, bk); k.span(-.42, .22, -.22, .24, .36, .42, bk, bevel=.015); [k.span(x - .02, x + .02, -.18, .18, 0, .04, bk) for x in (-.36, .16)]
    for x in (-.24, .04): k.cyl((x, .24, .36), (x, .24, .26), .045, .045, 8, bk); k.beam((x, .26, .25), (x, .42, .23), .025, .025, P.wood_d); k.lathe_at(x, .25, .07, [(.03, 0), (.04, .06), (0, .06)], 6, wh)
    for i in range(6 if k.hi else 0): k.lathe_at(-.33 + i * .09, -.05, .42, [(.03, 0), (.04, .06), (.034, .06), (0, .02)], 6, wh)
    k.span(.27, .43, -.14, .1, 0, .3, bk, bevel=.02); k.lathe_at(.35, -.02, .3, [(.05, 0), (.09, .16), (.09, .18), (0, .19)], 8, Mat(PAINT, '#6B4A33'))


@model('Mall_Pastry', cat='interior', ao=.6)
def pastry(k):
    """Glazed cake case 1.05 x 0.45 x 0.46, front +y."""
    k.span(-.52, .52, -.22, .22, 0, .05, bk, bevel=.01); k.span(-.52, .52, -.22, .12, .43, .46, br); k.span(-.52, .52, -.22, -.2, .05, .43, wh); k.hi or k.face([(.5, .21, .05), (-.5, .21, .05), (-.5, .11, .43), (.5, .11, .43)], gl)
    for x in (-.51, .51): k.beam((x, .21, .05), (x, .11, .44), .02, .02, br)
    for z in (.05, .24): k.span(-.5, .5, -.2, .12, z, z + .012, P.chrome); [k.lathe_at(-.4 + i * .2, -.03, z + .012, [(.07, 0), (.075, .05), (.03, .09), (0, .09)], 7, Mat(PAINT, ['#D9A25E', '#6E4326', '#E9C6C2', '#E8DFCB', '#C8473A'][i])) for i in range(5 if k.hi else 0)]


@model('Mall_Popcorn', cat='interior', ao=.7)
def popcorn(k):
    """Red popcorn cart top 0.95 x 0.72 x 0.95."""
    r = Mat(PMETAL, '#B8362B'); k.span(-.46, .46, -.34, .34, 0, .16, r, bevel=.02); k.span(-.48, .48, -.36, .36, .68, .8, r, bevel=.02); k.span(-.42, .42, -.3, .3, .16, .34, Mat(PAINT, '#F0DFA8'), skip='d'); [k.blob((-.28 + i * .19, .12 * (-1) ** i, .36), (.13, .13, .09), Mat(PAINT, '#F5E8BC'), 0, .3, seed=i) for i in range(4)]
    for x in (-.44, .44): [k.beam((x, y, .16), (x, y, .68), .03, .03, br, caps=False) for y in (-.32, .32)]
    k.lathe_at(0, 0, .44, [(.08, 0), (.16, .04), (.16, .16), (0, .18)], 10, P.chrome); k.beam((0, 0, .6), (0, 0, .68), .03, .03, bk); k.lettering(0, .74, .7, .09, .365, Mat(EMIT, '#FFE2AE'), 'POPCORN'); k.span(-.38, .38, -.26, .26, .665, .68, led, skip='t')


# ---------------------------------------------------------------- seating
@model('Mall_Table', cat='interior', lods=3, ao=1)
def table(k):
    """Food court table, top 0.82, 1.38 square with rounded corners."""
    if k.far:
        k.span(-.68, .68, -.68, .68, .77, .82, oak)
        k.span(-.06, .06, -.06, .06, .02, .77, bk, skip='td')
        k.span(-.32, .32, -.32, .32, 0, .03, bk, skip='d')
        return
    n = n_(k, 4, 1); p = []
    for q, (cx, cy_) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        for i in range(n + 1): a = TAU / 4 * q + TAU / 4 * i / n; p.append((cx * .52 + .17 * math.cos(a), cy_ * .52 + .17 * math.sin(a)))
    k.prism(p, .775, .82, oak, bottom=True); k.prism([(x * 1.012, y * 1.012) for x, y in p], .765, .785, br, bottom=True); k.lathe_at(0, 0, 0, [(.33, 0), (.33, .025), (.08, .07), (.05, .12), (.05, .7), (.16, .765)], n_(k, 12, 7), bk)


@model('Mall_Chair', cat='interior', lods=3, ao=.8)
def chair(k):
    """Shell chair in the brand colour, seat 0.48, front +y."""
    if k.far:
        k.span(-.24, .24, -.22, .24, .42, .48, brand)
        k.span(-.24, .24, -.28, -.22, .46, .88, brand)
        for s in (-1, 1): [k.span(s * .19 - .02, s * .19 + .02, y * .19 - .02, y * .19 + .02, 0, .42, oak_d, skip='td') for y in (-1, 1)]
        return
    for s in (-1, 1): [k.beam((s * .17, y * .15, .44), (s * .22, y * .22, 0), .032, .032, oak_d) for y in (-1, 1)]
    k.span(-.25, .25, -.22, .25, .42, .48, brand, bevel=.02); n = 6 if k.hi else 2
    def P_(i, z): t = -1 + 2 * i / n; return (t * (.255 - .03 * z), -.24 + .07 * t * t - .1 * z, .46 + .42 * z)
    for i in range(n): q = [P_(i, 0), P_(i + 1, 0), P_(i + 1, 1), P_(i, 1)]; k.face(q[::-1], brand); r = [(x, y - .025, z) for x, y, z in q]; k.face(r, brand); k.face([q[3], r[3], r[2], q[2]][::-1], brand.dark(1.1))
    for i in (0, n): a, b = P_(i, 0), P_(i, 1); both(k, [a, b, (b[0], b[1] - .025, b[2]), (a[0], a[1] - .025, a[2])], brand)


@model('Mall_Bench', cat='interior', lods=3, ao=1)
def bench(k):
    """Oak slat bench 2.2 m, seat 0.51, back at -y."""
    if k.far:
        k.span(-1.1, 1.1, -.28, .28, .45, .51, oak)
        k.span(-1.1, 1.1, -.36, -.30, .58, .98, oak)
        for x in (-.88, .88): k.span(x - .04, x + .04, -.26, .26, 0, .45, bk, skip='td')
        return
    for i in range(5 if k.hi else 2): y = (-.24 + i * .125) if k.hi else (-.14 + i * .28); hw = .052 if k.hi else .12; k.span(-1.1, 1.1, y - hw, y + hw, .46, .51, oak, bevel=.008 if k.hi else 0)
    for i in range(3 if k.hi else 1): z = (.62 + i * .15) if k.hi else .78; hh = .11 if k.hi else .36; k.beam((-1.1, -.3 - i * .025, z), (1.1, -.3 - i * .025, z), .03, hh, oak)
    for x in (-.88, .88): k.beam((x, .26, .44), (x, .26, 0), .05, .05, bk); k.beam((x, -.28, 1.02), (x, -.22, 0), .05, .05, bk); k.beam((x, -.26, .435), (x, .28, .435), .05, .05, bk); k.beam((x, .3, .7), (x, -.3, .7), .06, .04, oak_d); k.beam((x, .27, .7), (x, .27, .46), .04, .04, bk)


@model('Mall_Planter', cat='interior', lods=3, ao=1.4)
def planter(k):
    """Travertine planter 1.45 with an indoor olive tree, 2.9 high (mobile-budgeted canopy)."""
    if k.far:
        k.span(-.72, .72, -.72, .72, 0, .68, st, skip='d')
        k.span(-.06, .06, -.06, .06, .66, 1.95, P.bark, skip='td')
        k.blob((0, 0, 2.28), (.76, .74, .58), P.leaf, 0, .18, seed=0)
        return
    k.span(-.72, .72, -.72, .72, 0, .66, st, bevel=.04 if k.hi else 0, skip='d'); k.span(-.735, .735, -.735, .735, .56, .6, br, skip='td'); k.span(-.66, .66, -.66, .66, .66, .68, st_d, skip='d'); k.span(-.6, .6, -.6, .6, .67, .69, soil, skip='d')
    k.tube([(0, 0, .6), (.05, .02, 1.1), (-.02, .04, 1.55), (.03, 0, 1.95)], .06, n_(k, 7, 5), P.bark); [k.tube([(-.01, .03, 1.5), (a * .5, b * .5, 1.95)], .032, 5 if k.hi else 4, P.bark) for a, b in ((-.8, .3), (.7, -.5))]
    for i, (x, y, z, r) in enumerate(((0, 0, 2.4, .56), (-.42, .22, 2.08, .42), (.42, -.26, 2.12, .44), (.18, .4, 2.2, .36), (-.25, -.38, 2.3, .38))):
        k.blob((x, y, z), (r, r, r * .8), [P.leaf, P.leaf_l, P.leaf][i % 3], 0, .22, seed=i)
    for i in range(4 if k.hi else 2): a = TAU * i / (4 if k.hi else 2); k.blob((.42 * math.cos(a), .42 * math.sin(a), .75), (.2, .2, .14), P.leaf_d if i % 2 else P.leaf, 0, .22, seed=i + 9)


@model('Mall_RoofPlanter', cat='interior', lods=3, ao=1.4)
def rplanter(k):
    if k.far:
        k.span(-.8, .8, -.8, .8, 0, .70, st, skip='d')
        k.blob((0, 0, 1.12), (.72, .72, .48), P.leaf, 0, .18, seed=0)
        return
    k.span(-.8, .8, -.8, .8, 0, .66, st, bevel=.04 if k.hi else 0, skip='d'); k.span(-.84, .84, -.84, .84, .6, .7, st_d, bevel=.02 if k.hi else 0); k.span(-.7, .7, -.7, .7, .69, .71, soil, skip='d')
    for i, (x, y, r) in enumerate(((0, 0, .55), (-.4, .35, .38), (.42, .3, .36), (.35, -.4, .4), (-.38, -.36, .37))):
        k.blob((x, y, .7 + r * .75), (r, r, r * .85), [P.leaf, P.leaf_d, P.leaf_l][i % 3], 0, .22, seed=i)
    for i in range(6 if k.hi else 0): a = TAU * i / 6; k.lathe_at(.62 * math.cos(a), .62 * math.sin(a), .8 + .1 * (i % 3), [(.02, 0), (.06, .04), (0, .08)], 5, Mat(FABRIC, ['#E8D7DF', '#C8473A', '#D9B348'][i % 3]))


@model('Mall_CinemaSeat', cat='interior', lods=3, ao=.9)
def cseat(k):
    """Plush seat, cushion top 0.53, front +y."""
    r = Mat(FABRIC, '#8E2430')
    if k.far:
        k.span(-.42, .42, -.28, .38, .28, .53, r)
        k.span(-.38, .38, -.42, -.26, .52, 1.24, r)
        [k.span(x - .05, x + .05, -.30, .30, 0, .62, bk, skip='d') for x in (-.42, .42)]
        return
    k.span(-.36, .36, -.24, .38, .36, .53, r, bevel=.04 if k.hi else 0); k.span(-.4, .4, -.26, .34, .28, .36, bk); [k.span(x - .05, x + .05, -.32, .32, 0, .62, bk, bevel=.015 if k.hi else 0) for x in (-.42, .42)]
    for i, x in enumerate((-.24, 0, .24)): k.beam((x, -.3, .5), (x, -.4, 1.2), .235, .13, r)
    k.beam((-.24, -.42, 1.25), (.24, -.42, 1.25), .13, .16, r.dark(1.15)); [k.span(x - .06, x + .06, -.3, .34, .62, .67, oak_d, bevel=.012 if k.hi else 0) for x in (-.42, .42)]
    if k.hi: k.lathe_at(.42, .26, .67, [(.045, 0), (.045, .02), (.035, .02), (0, .005)], 8, bk)


@model('Mall_Screen', cat='interior', ao=1.2)
def screen(k):
    """Cinema screen surround 13.2 x 3.35 centred on z 0 with curtains; the lit screen itself stays in the game."""
    for z in (-1.6, 1.6): k.span(-6.6, 6.6, -.08, .1, z - .08, z + .08, bk, bevel=.02)
    for x in (-6.45, 6.45): k.span(x - .15, x + .15, -.08, .1, -1.52, 1.52, bk)
    r = Mat(FABRIC, '#7E1F2B'); n = n_(k, 10, 3)
    for s in (-1, 1):
        for i in range(n): x = s * (6.7 + .12 * i * (10 / n) * .9); k.cyl((x, .1, -2.05), (x, .1, 1.75), .075 * 10 / n, .06 * 10 / n, n_(k, 6, 4), r if i % 2 else r.dark(.8), caps='')
    k.span(-8.1, 8.1, -.02, .26, 1.68, 2.0, r.dark(.85), bevel=.03); k.span(-8.1, 8.1, .25, .275, 1.68, 1.72, br, skip='b')


@model('Mall_Arcade', cat='interior', lods=3, ao=1)
def arcade(k):
    """Arcade cabinet 1.15 x 1.05 x 2.1, front +y; side art in the slot 1 colour."""
    if k.far:
        k.span(-.56, .56, -.50, .42, 0, 2.1, brand, skip='d')
        k.face([(.44, .425, 1.20), (-.44, .425, 1.20), (-.44, .425, 1.72), (.44, .425, 1.72)], Mat(EMIT, '#2E5E8E'))
        k.face([(.48, .425, 1.82), (-.48, .425, 1.82), (-.48, .425, 2.08), (.48, .425, 2.08)], Mat(EMIT, '#E8A23C'))
        return
    pf = [(-.5, 0), (.4, 0), (.4, .82), (.62, .92), (.62, 1.02), (.28, 1.16), (.16, 1.72), (.42, 1.8), (.42, 2.1), (-.5, 2.1)]
    for s in (-1, 1):
        x = s * .56; o = [(x, y, z) for y, z in pf]; k.face(o if s > 0 else o[::-1], brand); i = [(x - s * .06, y, z) for y, z in pf]; k.face(i[::-1] if s > 0 else i, bk)
        for (a, b), (c, d) in zip(zip(o, i), list(zip(o, i))[1:] + [(o[0], i[0])]): k.face([a, b, d, c] if s < 0 else [c, d, b, a], Mat(PMETAL, '#D9B348'))
        if k.hi: xx = x + s * .004; q = [(xx, -.42, .5), (xx, .3, .95), (xx, .1, 1.25), (xx, -.42, .85)]; k.face(q if s > 0 else q[::-1], Mat(PAINT, '#E0A93B')); q = [(xx, -.42, .95), (xx, .06, 1.35), (xx, .06, 1.6), (xx, -.42, 1.25)]; k.face(q if s > 0 else q[::-1], Mat(PAINT, '#EDE6D6'))
    def p(a, b, m): k.face([(.5, a[0], a[1]), (-.5, a[0], a[1]), (-.5, b[0], b[1]), (.5, b[0], b[1])], m)
    p((.38, 0), (.38, .82), bk); p((.38, .82), (.6, .92), bk); p((.6, .92), (.6, 1.02), bk); p((.6, 1.02), (.26, 1.16), Mat(PMETAL, '#3A3F47')); p((.26, 1.16), (.14, 1.72), bk); p((.14, 1.72), (.4, 1.8), bk); p((.4, 1.8), (.4, 2.1), Mat(EMIT, '#E8A23C')); k.span(-.5, .5, -.5, .4, 2.07, 2.1, bk); k.face([(-.5, -.49, 0), (.5, -.49, 0), (.5, -.49, 2.1), (-.5, -.49, 2.1)], bk)
    def on(t, u, e=.006): y, z = .26 + (.14 - .26) * t, 1.16 + .56 * t; return (u, y + e, z)
    k.face([on(.1, .42), on(.1, -.42), on(.92, -.42), on(.92, .42)], Mat(EMIT, '#2E5E8E')); k.face([on(.1, .42, .01), on(.1, -.42, .01), on(.36, -.42, .01), on(.36, .42, .01)], Mat(EMIT, '#3F9A6A'))
    if k.hi:
        k.face([on(.1, .12, .014), on(.1, -.12, .014), on(.36, -.02, .014), on(.36, .02, .014)], Mat(EMIT, '#C9CED2')); k.face([on(.6, .3, .012), on(.6, .12, .012), on(.8, .12, .012), on(.8, .3, .012)], Mat(EMIT, '#FFD36A')); k.lettering(0, 1.95, .8, .16, .405, bk, 'NEŞE')
        for i, c in enumerate(('#C8473A', '#E0A93B', '#4E8B57')): k.lathe_at(-.1 - i * .12, .44, 1.08, [(.04, 0), (.04, .03), (0, .04)], 7, Mat(PMETAL, c))
        k.beam((.25, .44, 1.06), (.25, .44, 1.2), .02, .02, P.chrome); k.blob((.25, .44, 1.22), (.04, .04, .04), Mat(PMETAL, '#C8473A'), 1, 0)
        for x in (-.15, .15): k.span(x - .07, x + .07, .38, .4, .42, .62, P.chrome); k.span(x - .012, x + .012, .4, .405, .5, .57, bk)


@model('Mall_AirHockey', cat='interior', ao=1)
def hockey(k):
    """Air hockey table 2.8 x 1.35, playfield 0.92."""
    for x in (-1.0, 1.0): k.span(x - .2, x + .2, -.4, .4, 0, .6, bk, bevel=.03, skip='t')
    k.span(-1.4, 1.4, -.67, .67, .56, .86, brand, bevel=.03); k.span(-1.27, 1.27, -.54, .54, .86, .9, Mat(PAINT, '#E8F0F0'), skip='d')
    for q in ((-1.4, 1.4, .55, .67), (-1.4, 1.4, -.67, -.55), (-1.4, -1.27, -.55, .55), (1.27, 1.4, -.55, .55)): k.span(*q, .86, .97, bk, bevel=.015, skip='d')
    r = Mat(PAINT, '#C8473A'); k.span(-.02, .02, -.54, .54, .9, .903, r, skip='d'); n = n_(k, 14, 8)
    for i in range(n): a, b = TAU * i / n, TAU * (i + 1) / n; k.face([(.2 * math.cos(a), .2 * math.sin(a), .903), (.2 * math.cos(b), .2 * math.sin(b), .903), (.23 * math.cos(b), .23 * math.sin(b), .903), (.23 * math.cos(a), .23 * math.sin(a), .903)][::-1], r)
    for x, c in ((-.8, '#C8473A'), (.75, '#3E7CA8')): k.lathe_at(x, .1 if x > 0 else -.15, .9, [(.09, 0), (.09, .025), (.035, .035), (.035, .09), (0, .095)], 10, Mat(PMETAL, c))
    k.lathe_at(.2, -.25, .9, [(.05, 0), (.05, .015), (0, .015)], 10, bk); [k.beam((0, s * .62, .97), (0, s * .62, 1.75), .05, .05, bk) for s in (-1, 1)]; k.span(-.35, .35, -.66, .66, 1.75, 1.95, bk, bevel=.02); [k.face([(s * .352, -s * .5, 1.79), (s * .352, s * .5, 1.79), (s * .352, s * .5, 1.91), (s * .352, -s * .5, 1.91)], Mat(EMIT, '#E8604A')) for s in (-1, 1)]


# ---------------------------------------------------------------- atrium and terrace
@model('Mall_Fountain', cat='interior', ao=1.8)
def fountain(k):
    n = n_(k, 32, 14); k.lathe_at(0, 0, 0, [(2.3, 0), (2.3, .1), (2.12, .14), (2.12, .5), (2.2, .54), (2.2, .64), (1.92, .64), (1.9, .52)], n, st); k.lathe_at(0, 0, .3, [(2.135, 0), (2.135, .04)], n, br); k.lathe_at(0, 0, .52, [(1.92, 0), (0, 0)], n, water)
    m = n_(k, 20, 10); k.lathe_at(0, 0, .5, [(.62, 0), (.5, .16), (.24, .3), (.2, .7), (.34, .86), (.98, 1.02), (1.04, 1.1), (.96, 1.1), (.9, 1.05)], m, st); k.lathe_at(0, 0, 1.56, [(.94, 0), (0, 0)], m, water)
    k.lathe_at(0, 0, 1.54, [(.14, 0), (.1, .3), (.16, .4), (.44, .48), (.47, .53), (.4, .53), (0, .5)], n_(k, 14, 8), st); k.lathe_at(0, 0, 2.05, [(.1, 0), (.05, .12), (.09, .2), (0, .32)], 8, br)
    for i in range(12 if k.hi else 0): a = TAU * i / 12; c, s = math.cos(a), math.sin(a); w = .05; k.face([(1.03 * c + w * s, 1.03 * s - w * c, 1.58), (1.03 * c - w * s, 1.03 * s + w * c, 1.58), (1.2 * c - w * s, 1.2 * s + w * c, .53), (1.2 * c + w * s, 1.2 * s - w * c, .53)][::-1], Mat(PMETAL, '#A9D3DB')); k.lathe_at(1.55 * c, 1.55 * s, .52, [(.07, 0), (.07, .02), (0, .03)], 6, led)


@model('Mall_FountainJet', cat='interior', lods=1, ao=.6)
def jet(k):
    """Turning ring of water jets; pivot 0.65 above the floor."""
    w = Mat(PMETAL, '#BFE0E6')
    for i in range(8): a = TAU * i / 8; c, s = math.cos(a), math.sin(a); k.tube([(c * .3, s * .3, 1.42), (c * .5, s * .5, 1.72), (c * .72, s * .72, 1.6), (c * .84, s * .84, 1.0)], .018, 4, w, caps=False)


@model('Mall_Column', cat='interior', lods=3, ao=1.2)
def column(k):
    """One storey (4.6 m) of the atrium column."""
    if k.far:
        k.span(-.38, .38, -.38, .38, 0, .7, st, skip='d')
        k.cyl((0, 0, .7), (0, 0, 4.5), .28, .28, 6, Mat(PMETAL, '#4A4E52'), caps='')
        k.span(-.43, .43, -.43, .43, 4.46, 4.6, st, skip='t')
        return
    n = n_(k, 16, 8); k.span(-.38, .38, -.38, .38, 0, .7, st, bevel=.03, skip='d'); k.lathe_at(0, 0, .7, [(.36, 0), (.36, .06), (.29, .1), (.27, .12), (.27, 3.5), (.31, 3.56), (.36, 3.66), (.36, 3.74), (.42, 3.86)], n, Mat(PMETAL, '#4A4E52')); k.lathe_at(0, 0, .74, [(.375, 0), (.375, .04)], n, br); k.lathe_at(0, 0, 4.2, [(.3, 0), (.38, .1), (.38, .16)], n, br); k.span(-.43, .43, -.43, .43, 4.5, 4.6, st, skip='t')
    for i in range(8 if k.hi else 0): a = TAU * i / 8; k.beam((.275 * math.cos(a), .275 * math.sin(a), .85), (.275 * math.cos(a), .275 * math.sin(a), 4.15), .02, .02, Mat(PMETAL, '#5E6368'), caps=False)


@model('Mall_Chandelier', cat='interior', ao=.8)
def chand(k):
    """Three brass rings on wires; z 0 = lowest ring (12.9 m in the hall), hangs from 9.4."""
    k.beam((0, 0, 0), (0, 0, 9.4), .05, .05, bk, caps=False); k.lathe_at(0, 0, 9.3, [(0, 0), (.4, .05), (.55, .16), (0, .16)], n_(k, 14, 8), br)
    for z, r, n in ((3.9, 2.45, 24), (1.9, 1.75, 20), (0, 1.1, 14)):
        n = n if k.hi else n // 2
        for i in range(n):
            a, b = TAU * i / n, TAU * (i + 1) / n; k.beam((r * math.cos(a), r * math.sin(a), z), (r * math.cos(b), r * math.sin(b), z), .09, .14, br, caps=False); k.beam(((r - .06) * math.cos(a), (r - .06) * math.sin(a), z), ((r - .06) * math.cos(b), (r - .06) * math.sin(b), z), .03, .09, led, caps=False)
            if i % 2 == 0 and k.hi: k.lathe_at(r * math.cos(a), r * math.sin(a), z - .62, [(0, 0), (.055, .12), (.035, .5), (0, .55)], 5, led)
        for i in range(4): a = TAU * i / 4; k.beam((r * math.cos(a), r * math.sin(a), z), (r * .15 * math.cos(a), r * .15 * math.sin(a), 9.35), .02, .02, bk, caps=False)


@model('Mall_Escalator', cat='interior', lods=3, ao=1)
def esc(k):
    """Escalator along +y, 13.04 m long, pivot in the middle of the slope: truss, steps, glass-side skirts, handrails and comb plates."""
    L = 13.04 / 2
    if k.far:
        k.span(-1.08, 1.08, -L - .25, L + .25, -.34, .06, Mat(PMETAL, '#4A4E52'))
        for s in (-1, 1): k.span(s * 1.04 - .07, s * 1.04 + .07, -L - .15, L + .15, 1.02, 1.12, bk)
        return
    k.span(-1.08, 1.08, -L - .27, L + .27, -.34, -.06, Mat(PMETAL, '#4A4E52'), bevel=0); k.span(-.8, .8, -L - .1, L + .1, -.06, .0, Mat(PMETAL, '#6B7075'), skip='d'); n = n_(k, 44, 0)
    for i in range(n): y = -L + .5 + (2 * L - 1) * i / (n - 1); k.span(-.78, .78, y - .11, y + .09, .0, .035, Mat(PMETAL, '#3E4246') if i % 2 else Mat(PMETAL, '#565B60'), skip='d'); k.span(-.78, .78, y + .09, y + .12, .0, .04, Mat(PMETAL, '#D9B348'), skip='d')
    for s in (-1, 1):
        k.span(*sorted((s * .8, s * 1.1)), -L - .2, L + .2, -.06, .12, P.chrome, bevel=.02, skip='d'); k.span(s * 1.04 - .07, s * 1.04 + .07, -L - .15, L + .15, 1.04, 1.12, bk, bevel=.025); k.span(s * 1.04 - .04, s * 1.04 + .04, -L - .1, L + .1, .99, 1.04, P.chrome, skip='t')
        for y in (-L - .1, L + .1): k.beam((s * 1.04, y, .1), (s * 1.04, y, 1.04), .06, .1, P.chrome)
        k.span(*sorted((s * .795, s * .81)), -L, L, .04, .06, led, skip='td')
    for y in (-L - .1, L + .1): k.span(-.8, .8, y - .3, y + .3, -.02, .045, P.chrome)


@model('Mall_Cabin', cat='interior', ao=1.4)
def cabin(k):
    """Glass lift cabin: floor, roof, corner posts, brass rails, console. Glass stays in the game. Open side +y."""
    k.span(-1.27, 1.27, -1.18, 1.18, .02, .16, br, bevel=.015); k.span(-1.2, 1.2, -1.1, 1.1, .155, .165, st, skip='d'); k.span(-1.27, 1.27, -1.18, 1.18, 2.62, 2.84, bk, bevel=.03); k.span(-.95, .95, -.85, .85, 2.6, 2.625, led, skip='t')
    for x in (-1.2, 1.2): [k.span(x - .04, x + .04, y - .04, y + .04, .16, 2.62, bk, skip='td') for y in (-1.12, 1.12)]
    for a, b in (((-1.12, -1.05), (1.12, -1.05)), ((-1.13, -1.05), (-1.13, .95)), ((1.13, -1.05), (1.13, .4))): k.beam((*a, .96), (*b, .96), .05, .05, br); k.beam((*a, .3), (*b, .3), .03, .1, bk)
    k.span(1.08, 1.17, .56, .88, .92, 1.68, bk, bevel=.015); k.face([(1.078, .84, 1.44), (1.078, .6, 1.44), (1.078, .6, 1.62), (1.078, .84, 1.62)], cy); [k.box((1.075, .72 + (.05 if i % 2 else -.05), 1.0 + (i // 2) * .12), (.02, .055, .055), led) for i in range(6 if k.hi else 0)]


@model('Mall_CallPanel', cat='interior', lods=1, ao=.5)
def panel(k):
    """Lift call post: centre of the plate at z 1.25, front +y."""
    k.span(-.12, .12, -.05, .05, 0, .94, bk, skip='td'); k.lathe_at(0, 0, 0, [(.2, 0), (.2, .03), (0, .05)], 10, P.chrome); k.span(-.18, .18, -.08, .08, .92, 1.58, bk, bevel=.02); k.span(-.15, .15, .08, .088, .98, 1.52, P.chrome, skip='b'); k.span(-.1, .1, .088, .095, 1.36, 1.47, cy, skip='b')
    for z, m in ((1.24, led), (1.1, br)): k.span(-.045, .045, .088, .1, z - .045, z + .045, m, skip='b')


@model('Mall_Pergola', cat='interior', ao=2)
def perg(k):
    """Terrace pergola 7 x 10.6, 3.2 high."""
    for x in (-3.2, 3.2):
        for y in (-5.0, 5.0): k.span(x - .11, x + .11, y - .11, y + .11, .1, 2.86, oak, bevel=.012, skip='td'); k.span(x - .16, x + .16, y - .16, y + .16, 0, .22, bk, bevel=.015); [k.beam((x, y, 2.3), (x, y - math.copysign(.6, y), 2.88), .1, .1, oak), k.beam((x, y, 2.3), (x - math.copysign(.6, x), y, 2.88), .1, .1, oak)]
        k.beam((x, -5.4, 2.96), (x, 5.4, 2.96), .14, .22, oak)
    n = n_(k, 15, 11)
    for i in range(n): y = -5.1 + 10.2 * i / (n - 1); k.beam((-3.6, y, 3.14), (3.6, y, 3.14), .08, .16, oak_d)
    for x in (-1.2, 1.2):
        k.tube([(x, -5.0, 2.96), (x, -2.5, 2.72), (x, 0, 2.98), (x, 2.5, 2.72), (x, 5.0, 2.96)], .012, 4, bk, caps=False)
        for i in range(9 if k.hi else 0): t = i / 8; y = -4.6 + 9.2 * t; k.blob((x, y, 2.96 - .24 * abs(math.sin(math.pi * 2 * t)) - .07), (.05, .05, .06), led, 0, 0)


@model('Mall_Binoculars', cat='interior', ao=.8)
def bino(k):
    """Coin binoculars, eye line 1.55, look to +y."""
    k.lathe_at(0, 0, 0, [(.26, 0), (.26, .05), (.09, .12), (.075, .2), (.075, 1.1), (.12, 1.16), (0, 1.2)], n_(k, 12, 7), bk); k.span(-.06, .06, -.05, .05, 1.16, 1.34, br); b = Mat(PMETAL, '#C79A3C'); k.span(-.2, .2, -.18, .16, 1.34, 1.62, b, bevel=.05)
    for x in (-.1, .1): k.cyl((x, .14, 1.48), (x, .38, 1.48), .085, .1, n_(k, 10, 6), b); k.cyl((x, .38, 1.48), (x, .385, 1.48), .08, .08, n_(k, 10, 6), mir); k.cyl((x, -.18, 1.5), (x, -.28, 1.5), .05, .06, 8, bk)
    k.span(-.1, .1, -.19, -.18, 1.36, 1.42, bk); k.beam((-.2, -.05, 1.44), (-.34, -.12, 1.4), .03, .03, bk); k.beam((.2, -.05, 1.44), (.34, -.12, 1.4), .03, .03, bk)


# ---------------------------------------------------------------- store front frame (one per width) and fitting booth
def front(w):
    def f(k):
        """Shop front: brand fascia, steel frame round the glass, pilasters. y 0 = glass line; opening 3.5 m."""
        a = w / 2; d = 1.75 if a > 2.6 else a - .85
        if k.far:
            k.span(-a - .05, a + .05, -.04, .22, 3.16, 4.24, brand, skip='b')
            for s in (-1, 1):
                k.span(s * a - .11, s * a + .11, -.1, .16, 0, 3.16, st, skip='td')
                p, q = sorted((s * d, s * a)); k.span(p, q, -.08, .1, 0, .34, bk, skip='d')
            return
        k.span(-a - .05, a + .05, -.04, .2, 3.2, 4.2, brand, bevel=.02 if k.hi else 0, skip='b'); k.span(-a - .06, a + .06, -.05, .25, 4.2, 4.26, bk); k.span(-a - .06, a + .06, -.05, .24, 3.12, 3.2, br); k.span(-a, a, .06, .18, 3.09, 3.12, led)
        for s in (-1, 1):
            k.span(s * a - .1, s * a + .1, -.1, .16, 0, 3.12, st, bevel=.012 if k.hi else 0, skip='td'); k.span(s * a - .13, s * a + .13, -.12, .19, 0, .3, st_d, skip='d'); k.span(s * d - .05, s * d + .05, -.07, .09, 0, 3.12, bk, skip='td')
            p, q = sorted((s * d, s * a)); k.span(p, q, -.08, .1, 0, .3, bk, skip='d'); k.span(p, q, -.05, .07, .3, .36, br); k.span(p, q, -.05, .07, 2.52, 2.58, bk)
            m = int((a - d) / 1.5)
            for i in range(1, m + 1): x = p + (q - p) * i / (m + 1); k.span(x - .025, x + .025, -.05, .07, .3, 3.12, bk, skip='td')
        for x in ((-a * .7, -a * .35, a * .35, a * .7) if k.hi else ()): k.beam((x, .2, 4.12), (x, .55, 4.16), .03, .03, bk); k.span(x - .16, x + .16, .5, .6, 4.1, 4.18, bk, skip=''); k.span(x - .14, x + .14, .51, .59, 4.085, 4.1, led, skip='t')
    return f


for _w, _n in ((11, '110'), (9, '90'), (8.2, '82'), (19.6, '196')): model('Mall_Front' + _n, cat='interior', lods=3, ao=1)(front(_w))


@model('Mall_FloorOak', cat='interior', lods=1, ao=.3)
def oakfloor(k):
    """Oak boards 11 x 6.4 with staggered joints, top at z 0.05."""
    k.span(-5.44, 5.44, -3.14, 3.14, 0, .045, oak_d.dark(.55), skip='d'); n = 16; h = 6.28 / n; c = 0
    for j in range(n):
        x = -5.44; L = 1.1 + .9 * (j * 7 % 5) / 4
        while x < 5.43:
            e = min(5.44, x + L); e = 5.44 if 5.44 - e < .4 else e; y = -3.14 + j * h; m = oak.dark((.62, .7, .66, .74)[(c * 5 + j) % 4]); k.face([(x + .008, y + .008, .05), (e - .008, y + .008, .05), (e - .008, y + h - .008, .05), (x + .008, y + h - .008, .05)], m); x = e; L = 2.6; c += 1


@model('Mall_BackWall', cat='interior', lods=3, ao=1.4)
def backwall(k):
    """Store back wall 10.9 x 4.1: plaster, oak slats behind the till, brand band and light line. Front +y."""
    if k.far:
        k.span(-5.44, 5.44, -.06, .0, 0, 4.1, Mat(PLASTER, '#E4DDCF'), skip='d')
        k.span(-5.44, 5.44, 0, .05, 3.0, 3.5, brand, skip='b')
        k.span(-2.6, 2.6, 0, .04, .16, 2.95, oak, skip='bdt')
        return
    k.span(-5.44, 5.44, -.06, .0, 0, 4.1, Mat(PLASTER, '#E4DDCF'), skip='d'); k.span(-5.44, 5.44, 0, .03, 0, .16, bk, skip='bd'); k.span(-5.44, 5.44, 0, .05, 3.0, 3.5, brand, bevel=.012, skip='b'); k.span(-5.44, 5.44, 0, .06, 2.95, 3.0, br, skip='b'); k.span(-5.3, 5.3, .0, .03, 3.52, 3.56, led, skip='b')
    k.span(-2.6, 2.6, 0, .03, .16, 2.95, oak_d.dark(.8), skip='bdt'); n = n_(k, 22, 0)
    for i in range(n): x = -2.5 + 5.0 * i / (n - 1); k.span(x - .06, x + .06, .03, .07, .16, 2.95, oak, skip='bdt')
    for s in (-1, 1):
        a, b = sorted((s * 3.0, s * 5.1)); k.span(a, b, 0, .04, .9, 2.6, oak_d, bevel=.012, skip='b'); k.span(a + .08, b - .08, .04, .05, .98, 2.52, wh, skip='b'); k.span(a + .3, b - .3, .05, .056, 1.3, 2.2, brand, skip='b'); k.span(a + .55, b - .55, .056, .062, 1.68, 1.82, wh, skip='b')


@model('Mall_FittingBooth', cat='interior', ao=1.4)
def booth(k):
    """Fitting room 2.2 x 1.9 x 2.76, open to +y, curtain drawn aside, mirror, stool, hooks."""
    k.span(-1.1, 1.1, -.95, .95, 0, .07, oak, skip='d')
    for x in (-1.06, 1.06): k.span(x - .045, x + .045, -.95, .95, .07, 2.76, wh, skip='d'); k.span(x - .055, x + .055, .88, .97, .07, 2.76, oak_d, skip='d')
    k.span(-1.06, 1.06, -.96, -.88, .07, 2.76, wh, skip='d'); k.span(-1.12, 1.12, .86, .98, 2.52, 2.8, brand, bevel=.015); k.span(-1.1, 1.1, -.95, .9, 2.74, 2.8, wh); k.span(-.7, .7, -.5, .5, 2.72, 2.745, led, skip='t')
    k.cyl((-1.0, .8, 2.46), (1.0, .8, 2.46), .02, .02, 6, br); n = n_(k, 6, 2)
    for s in (-1, 1):
        for i in range(n): x = s * (.97 - .42 * i / n); k.cyl((x, .8, .1), (x, .8, 2.44), .05 * 6 / n, .035 * 6 / n, n_(k, 6, 4), brandf, caps='')
    k.span(-.58, .58, -.88, -.83, .25, 2.34, br, bevel=.012); k.face([(.52, -.826, .31), (-.52, -.826, .31), (-.52, -.826, 2.28), (.52, -.826, 2.28)], mir); [k.span(x - .03, x + .03, -.87, -.82, .35, 2.24, led, skip='b') for x in (-.68, .68)]
    k.lathe_at(.68, -.1, .07, [(.2, 0), (.16, .04), (.16, .34), (.23, .36), (.23, .44), (0, .46)], n_(k, 12, 7), brandf); k.beam((-1.0, -.5, 1.65), (-1.0, .3, 1.65), .03, .08, oak_d); [k.beam((-.99, -.4 + i * .3, 1.64), (-.9, -.4 + i * .3, 1.68), .02, .02, br) for i in range(3)]


# ---------------------------------------------------------------- things to search in locked houses
@model('Home_Drawer', cat='interior', lods=3, ao=.8)
def drawer(k):
    """Chest of drawers 0.55 x 0.42 x 0.76, front +y."""
    w = Mat(WOOD, '#7A4E2E')
    if k.far:
        k.span(-.28, .28, -.21, .22, 0, .76, w, skip='d')
        return
    [k.beam((x, y, 0), (x, y, .1), .045, .045, w.dark(.7)) for x in (-.23, .23) for y in (-.16, .16)]; k.span(-.27, .27, -.21, .2, .09, .72, w, skip=''); k.span(-.29, .29, -.22, .23, .72, .76, w.dark(1.12), bevel=.012 if k.hi else 0)
    for i in range(3): z = .12 + i * .2; k.span(-.245, .245, .2, .218, z, z + .18, w.dark(1.15), bevel=.006 if k.hi else 0, skip='b'); [k.span(x - .035, x + .035, .218, .238, z + .1, z + .118, br) for x in ((-.12, .12) if k.hi else (0,))]
    if k.hi: k.lathe_at(-.14, 0, .76, [(.05, 0), (.065, .07), (.03, .13), (.04, .16), (0, .16)], 8, Mat(PAINT, '#8FA9B8')); k.span(.04, .2, -.05, -.03, .77, .95, br); k.face([(.185, -.028, .785), (.055, -.028, .785), (.055, -.028, .935), (.185, -.028, .935)], Mat(PAINT, '#E8DFCB'))


@model('Home_Wardrobe', cat='interior', lods=3, ao=1)
def ward(k):
    """Two door wardrobe 0.75 x 0.45 x 1.7, front +y."""
    w = Mat(WOOD, '#8A5F3C')
    if k.far:
        k.span(-.38, .38, -.225, .24, 0, 1.70, w, skip='d')
        return
    k.span(-.36, .36, -.21, .2, 0, .08, w.dark(.6), skip='d'); k.span(-.375, .375, -.225, .2, .08, 1.64, w); k.span(-.4, .4, -.23, .25, 1.64, 1.7, w.dark(1.15), bevel=.015 if k.hi else 0)
    for s in (-1, 1):
        p, q = sorted((s * .008, s * .355)); k.span(p, q, .2, .222, .1, 1.62, w.dark(1.12), bevel=.006 if k.hi else 0, skip='b')
        if k.hi: [k.span(p + .06, q - .06, .222, .23, z0, z1, w.dark(.9), bevel=.004, skip='b') for z0, z1 in ((.17, .74), (.82, 1.54))]
        k.span(s * .045 - .01, s * .045 + .01, .222, .25, .78, .94, br)


@model('Home_Chest', cat='interior', lods=3, ao=.7)
def chest(k):
    """Steel strong box 0.5 x 0.36 x 0.34, front +y."""
    m = Mat(PMETAL, '#4C545C')
    if k.far:
        k.span(-.25, .25, -.18, .19, 0, .34, m, skip='d')
        return
    k.span(-.25, .25, -.18, .18, .03, .34, m, bevel=.015 if k.hi else 0); [k.span(x - .03, x + .03, y - .03, y + .03, 0, .03, bk) for x in (-.2, .2) for y in (-.13, .13)]; k.span(-.21, .21, .18, .195, .07, .3, m.dark(1.2), bevel=.006 if k.hi else 0, skip='b')
    with k.at(.06, .195, .19, rx=-90): k.lathe([(.05, 0), (.045, .02), (.02, .025), (0, .025)], n_(k, 10, 6), P.chrome, smooth=False)
    k.span(-.13, -.09, .195, .22, .13, .25, P.chrome)
    if k.hi: [k.span(.215, .25, .15, .2, z, z + .05, bk) for z in (.09, .23)]
