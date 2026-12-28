"""Farm yard and car-service buildings. x / y equal the local x / z of AgroYard / BusinessSite / OwnCarBay; open side faces +y."""
import math
from wk import *
from buildings import PV, PC
from landmarks import ring, TAU, deck, deck_d
clad = Mat(WOOD, '#8E6D4A'); clad_d = Mat(WOOD, '#6B4F35'); roofm = Mat(PMETAL, '#6B7880'); galv = P.galv; straw = Mat(SOIL, '#C9A95C')


def boards(k, L, z0, z1, m, step=.5, holes=()):
    if k.hi:
        n = max(2, round(L / step)); [k.span(x - .035, x + .035, 0, .04, z0, z1, m, skip='bd') for x in [-L / 2 + L * i / n for i in range(n + 1)] if not any(a - .05 < x < b + .05 for a, b in holes)]


def open_hall(k, w, l, h, wall, roof, tr, gate, gh, rise, plinth=P.concrete, wins=True, floor=P.concrete, ver=None, leaf=None):
    """Hollow hall: solid walls with thickness, real gate opening at +y, gable roof with its ridge along y."""
    g = gate / 2; t = .2
    for s, L in (('f', w), ('b', w), ('l', l), ('r', l)):
        with k.side(s, w, l)[0]:
            ws = [(u, h * .52, 1.1, .8, 'pvc2') for u in ((-l * .25, l * .25) if s in 'lr' else ())] if wins else []
            k.wall(-L / 2, L / 2, 0, h, wall, [k.hole(*q[:4]) for q in ws] + ([(-g, g, 0, gh)] if s == 'f' else [])); [k.window(*q, frame=tr) for q in ws]
            if not k.far:
                for a, b in (((-L / 2 - .05, -g), (g, L / 2 + .05)) if s == 'f' else ((-L / 2 - .05, L / 2 + .05),)): k.span(a, b, 0, .06, 0, .4, plinth, skip='bd')
                boards(k, L, .4, h - .02, ver or wall.dark(.86), holes=[(-g, g)] if s == 'f' else [(q[0] - .6, q[0] + .6) for q in ws])
                [k.span(e - .1, e + .1, 0, .07, .3, h, tr, skip='bd') for e in (-L / 2 + .04, L / 2 - .04)]
            if s == 'f':   # trimmed gate with two braced leaves folded open against the wall
                if k.far:
                    k.face([(g, .02, 0), (-g, .02, 0), (-g, .02, gh), (g, .02, gh)], P.dark)
                else:
                    [k.span(a, b, 0, .1, 0, gh, tr, skip='bd') for a, b in ((-g - .16, -g), (g, g + .16))]; k.span(-g - .16, g + .16, 0, .12, gh, gh + .18, tr, skip='b'); lw = min(g, (w - gate) / 2 - .22)
                    if lw > .5:
                        for sx in (-1, 1):
                            a, b = sorted((sx * (g + .17), sx * (g + .17 + lw))); m = leaf or wall; k.span(a, b, .1, .17, .08, gh, m, skip='b')
                            if k.hi: [k.span(a, b, .17, .2, z, z + .13, tr, skip='b') for z in (.08, gh * .5 - .06, gh - .13)]; [k.span(x, x + .12, .17, .2, .08, gh, tr, skip='b') for x in (a, b - .12)]; k.beam((a + .1, .19, .2), (b - .1, .19, gh * .5), .11, .02, tr, up=(0, 1, 0)); k.beam((b - .1, .19, gh * .5), (a + .1, .19, gh - .1), .11, .02, tr, up=(0, 1, 0))
                    k.span(-g, g, -.3, .35, 0, .05, P.slab)
                    if k.hi: k.box((0, .20, gh + .32), (.26, .16, .14), P.lamp)
    with k.at(0, 0, 0, rz=90): k.gable(l, w, h, rise, .4, roof, wall, verge=.4)
    if k.hi:   # inside faces
        x, y = w / 2 - t, l / 2 - t; m = wall.dark(.8)
        for (px, py, rz, L) in ((0, -y, 0, 2 * x), (-x, 0, -90, 2 * y), (x, 0, 90, 2 * y), (0, y, 180, 2 * x)):
            with k.at(px, py, 0, rz): k.wall(-L / 2, L / 2, 0, h, m, [(-g, g, 0, gh)] if rz == 180 else [], reveal=0)
        for s in (-1, 1): k.face([(s * g, y, 0), (s * g, l / 2, 0), (s * g, l / 2, gh), (s * g, y, gh)][::s], tr)
        k.face([(-g, l / 2, gh), (g, l / 2, gh), (g, y, gh), (-g, y, gh)][::-1], tr); [k.beam((-x, yy, h), (x, yy, h), .16, .2, clad_d) for yy in (-l * .25, l * .25)]
    if not k.far: k.face([(-w / 2 + .05, -l / 2 + .05, .06), (w / 2 - .05, -l / 2 + .05, .06), (w / 2 - .05, l / 2, .06), (-w / 2 + .05, l / 2, .06)], floor)


@model('Farm_Warehouse', cat='farm', lods=3, ao=3)
def ware(k): open_hall(k, 11, 8, 4.6, Mat(PMETAL, '#B9B29B'), roofm, P.dark, 4.2, 3.6, 2.4, plinth=P.brick)
@model('Farm_FeedStore', cat='farm', lods=3, ao=3)
def feed(k): open_hall(k, 5, 6, 3.6, clad, roofm, P.wood_d, 2.5, 3.1, 1.2, wins=False)
@model('Farm_Workshop', cat='farm', lods=3, ao=3)
def fwork(k):
    open_hall(k, 9, 9, 4.6, Mat(PMETAL, '#6F8591'), Mat(PMETAL, '#4B565D'), P.dark, 4.2, 3.6, 2.16, plinth=P.brick)
    if k.hi: workbench(k, 0, -3.85, 6.3)
@model('Farm_MilkStore', cat='farm', lods=3, ao=3)
def milk(k):
    open_hall(k, 6, 6, 3.4, Mat(PMETAL, '#E2E6E4'), Mat(PMETAL, '#3F6E8C'), Mat(PMETAL, '#3F6E8C'), 3.0, 2.9, 1.44, floor=P.stone)
@model('Farm_Barn', cat='farm', lods=3, ao=3)
def barn(k):
    r = Mat(WOOD, '#8E2F26'); open_hall(k, 9, 10, 6, r, Mat(PMETAL, '#43484C'), P.white, 4.2, 3.6, 2.16, plinth=P.stone, leaf=r)
    if not k.far:
        with k.at(0, 5, 0):   # hay loft door, hoist beam and cupola
            k.span(-.75, .75, 0, .08, 4.5, 5.9, P.white, skip='b'); k.span(-.62, .62, .06, .1, 4.62, 5.78, r, skip='b'); k.beam((-.6, .11, 4.66), (.6, .11, 5.74), .1, .02, P.white, up=(0, 1, 0)); k.beam((.6, .11, 4.66), (-.6, .11, 5.74), .1, .02, P.white, up=(0, 1, 0)); k.beam((0, -.4, 7.35), (0, 1.1, 7.35), .16, .2, clad_d)
        k.span(-.7, .7, -.7, .7, 7.6, 8.9, P.white, skip='d')
        for s in 'fblr':
            with k.side(s, 1.4, 1.4)[0]: [k.face([(.5, .02, z), (-.5, .02, z), (-.5, .05, z + .13), (.5, .05, z + .13)], P.dark) for z in (8.2, 8.38, 8.56)]
        k.lathe([(1.15, 8.9), (0, 9.9)], 4, Mat(PMETAL, '#43484C'), start=math.pi / 4, smooth=False); k.beam((0, 0, 9.8), (0, 0, 10.6), .05, .05, P.iron); k.beam((-.45, 0, 10.35), (.45, 0, 10.35), .04, .12, P.iron)


def workbench(k, x, y, w):
    k.box((x, y + .1, .92), (w, .75, .09), P.wood_l, bevel=.015); [k.span(a - .05, a + .05, y - .2, y + .4, 0, .88, P.dark, skip='d') for a in (x - w / 2 + .15, x, x + w / 2 - .15)]; k.box((x, y + .1, .3), (w - .3, .6, .05), P.wood); k.span(x - w * .45, x + w * .45, y - .3, y - .25, 1.3, 2.5, Mat(PAINT, '#35556B'))
    for i in range(10): u = x - w * .4 + i * w * .088; L = .35 + .16 * (i % 3); k.beam((u, y - .22, 2.35), (u, y - .22, 2.35 - L), .05, .03, P.chrome); k.box((u, y - .22, 2.35 - L), (.12, .05, .1), P.wood if i % 2 else P.red)
    [k.box((x - w * .35 + i * w * .17, y + .08, 1.06), (.34, .3, .2), Mat(PMETAL, ('#A8342A', '#2B5F8C', '#D9A52E')[i % 3]), bevel=.02) for i in range(4)]


def house(name, lvl):
    @model(name, cat='farm', lods=3, ao=2.4)
    def fn(k):
        w, l, h = 9, 8, 4.2 * (1 + .06 * (lvl - 1)); wm = PV('#E9E0CB' if lvl > 1 else '#D9CBAE'); tr = P.wood_d; sh = Mat(WOOD, '#3F6B5C')
        for s in 'fblr':
            ctx, L = k.side(s, w, l)
            with ctx:
                ws = [(u, 1.25, 1.35, 1.5, 'pvc2') for u in ((-2.9, 2.9) if s == 'f' else (-2.4, 2.4))]; k.wall(-L / 2, L / 2, 0, h, wm, [k.hole(*q[:4]) for q in ws] + ([(-.6, .6, .2, 2.5)] if s == 'f' else [])); [k.window(*q, frame=P.white, trim=tr) for q in ws]
                if not k.far:
                    k.span(-L / 2 - .1, L / 2 + .1, 0, .12, 0, .45, P.stone, skip='bd') if s != 'f' else [k.span(a, b, 0, .12, 0, .45, P.stone, skip='bd') for a, b in ((-L / 2 - .1, -.75), (.75, L / 2 + .1))]
                    for q in ws:
                        for sx in (-1, 1):
                            a = q[0] + sx * 1.0; k.span(a - .26, a + .26, .03, .08, q[1], q[1] + q[3], sh, skip='b')
                            if k.hi: [k.span(a - .2, a + .2, .08, .1, q[1] + .12 + i * .27, q[1] + .3 + i * .27, sh.dark(1.2), skip='b') for i in range(5)]
                        if s == 'f':
                            k.span(q[0] - .72, q[0] + .72, .12, .42, .92, 1.14, P.wood, bevel=.02)
                            if k.hi: [k.lathe_at(q[0] - .50 + i * .25, .27, 1.14, [(.10, 0), (.13, .11), (0, .20)], 5, P.leaf if i % 2 else Mat(LEAF, ('#C0453E', '#D9A93A')[i // 2 % 2])) for i in range(5)]
                if s == 'f':
                    k.door(0, 1.2, 2.3, P.wood, v=.2, step=False)
                    if not k.far: k.span(-1.1, 1.1, 0, 1.1, 0, .2, P.stone, bevel=.03, skip='d'); k.box((.95, .1, 2.35), (.14, .18, .26), P.lamp)
        with k.at(0, 0, 0, rz=90): k.gable(l, w, h, 2.2, .5, P.tile, wm, verge=.45)
        if not k.far:
            for s in (1, -1):
                with k.at(0, s * l / 2, h + .55, rz=0 if s > 0 else 180): k.span(-.5, .5, 0, .06, -.05, .85, tr, skip='b'); k.pane(-.4, .4, .05, .75, .07)
        k.chimney(w * .28, -l * .2, h + .7, 2.0, .7, P.brick)
        if lvl > 1:   # veranda
            k.span(-3.2, 3.2, 4.0, 6.4, .0, .18, deck_d, skip='d'); q = [(3.4, 6.6, 2.75), (-3.4, 6.6, 2.75), (-3.4, 4.0, 3.45), (3.4, 4.0, 3.45)]; k.face(q, P.tile)
            if not k.far:
                [k.span(x - .08, x + .08, 6.12, 6.28, .18, 2.75, P.white, skip='d') for x in (-2.95, -1.0, 1.0, 2.95)]; k.face([(x, y, z - .12) for x, y, z in q][::-1], P.wood_l); k.span(-3.4, 3.4, 6.55, 6.62, 2.58, 2.78, P.white); [k.rail_run([(a, 6.2), (b, 6.2)], .18, .9, P.white) for a, b in ((-2.95, -1.0), (1.0, 2.95))]; k.box((-2.2, 5.0, .5), (1.2, .5, .08), deck); k.box((-2.2, 4.75, .85), (1.2, .06, .4), deck)


house('Farm_House', 1); house('Farm_House2', 2)


@model('Farm_Silo', cat='farm', lods=3)
def silo(k):
    """Corrugated grain bin, radius 1.9, eave 8 m."""
    m = Mat(METAL, '#B9BFC2'); n = 20 if k.hi else 12 if k.lod == 1 else 7
    if not k.far: k.lathe([(2.25, 0), (2.25, .22), (0, .22)], n, P.concrete, crease=30)
    prof = []; q = 18 if k.hi else 1
    for i in range(q): z = .22 + 7.78 * i / q; prof += [(1.9, z, m), (1.86, z + 7.78 / q * .5, m.dark(.86))]
    k.lathe(prof + [(1.9, 8.0, m)] if not k.far else [(1.9, 0, m), (1.9, 8.0, m)], n, m, crease=70); k.lathe([(2.05, 7.9), (2.05, 8.02), (.4, 9.25), (.4, 9.5), (.5, 9.5), (.0, 9.7)] if not k.far else [(2.05, 8.0), (0, 9.6)], n, m.dark(1.08), crease=20)
    if k.hi:
        for i, a, x, y, rz in ring(k, 10, 1.92, .15): k.beam((x, y, .3), (x, y, 7.95), .07, .05, m.dark(.75), caps=False)
        for i, a, x, y, rz in ring(k, 10, 2.03): k.beam((x, y, 8.04), (.42 * math.cos(a), .42 * math.sin(a), 9.27), .05, .04, m, caps=False)
    if not k.far:
        for x in (-.24, .24): k.beam((x, 2.08, .5), (x, 2.08, 8.3), .045, .045, P.yellow, caps=False)
        [k.beam((-.24, 2.08, .7 + i * .38), (.24, 2.08, .7 + i * .38), .035, .035, P.yellow, caps=False) for i in range(20 if k.hi else 0)]
        if k.hi: [k.tube([(.42 * math.cos(t), 2.1 + .42 * math.sin(t), z) for t in [math.pi * j / 5 for j in range(6)]], .018, 4, P.yellow) for z in (2.8, 4.2, 5.6, 7.0)]
        k.tube([(1.3, 1.5, 2.2), (1.55, 2.1, 1.5), (1.6, 2.3, .8)], .15, 8, P.dark); k.span(-1.4, -.6, 1.55, 1.95, .35, 1.5, P.galv, bevel=.03)


@model('Farm_Tank', cat='farm', lods=3)
def tank(k):
    m = Mat(PMETAL, '#3F7391')
    if k.far:
        k.lathe([(1.72, 0), (1.72, 4.2), (1.2, 4.7), (0, 5.0)], 7, m, crease=35)
        return
    k.prism([(2.2 * math.cos(TAU * (i + .5) / 8), 2.2 * math.sin(TAU * (i + .5) / 8)) for i in range(8)], 0, .22, P.concrete); k.lathe([(1.72, .2), (1.72, .5), (1.66, .55), (1.66, 1.7), (1.72, 1.75), (1.72, 1.9), (1.66, 1.95), (1.66, 3.1), (1.72, 3.15), (1.72, 3.3), (1.66, 3.35), (1.66, 4.1), (1.82, 4.2), (1.3, 4.65), (.42, 4.85), (.42, 5.0), (0, 5.0)], 20 if k.hi else 10, m, crease=35)
    k.tube([(1.5, -.7, .75), (1.95, -.85, .75), (1.95, -.85, .3)], .08, 7, P.galv); k.cyl((1.95, -.97, .82), (1.95, -.73, .82), .13, .13, 8, P.red); [k.beam((x, 1.8, .2), (x, 1.8, 4.6), .045, .045, galv, caps=False) for x in (-.22, .22)]; [k.beam((-.22, 1.8, .5 + i * .38), (.22, 1.8, .5 + i * .38), .035, .035, galv, caps=False) for i in range(11 if k.hi else 0)]


def shed(name, w, l, h, coop):
    @model(name, cat='farm', lods=3, ao=2.6)
    def fn(k):
        wm = clad if not coop else Mat(WOOD, '#A9875E'); tr = clad_d if not coop else P.white
        for s, L in (('b', w), ('l', l), ('r', l)):
            with k.side(s, w, l)[0]:
                ws = [(u, h * .55, 1.0 if not coop else .7, .5, 'pvc2') for u in ((-l * .22, l * .22) if s != 'b' else (-w * .3, w * .3))]; dr = [(-.7, .7, 0, 2.05)] if s == 'b' and h > 2.3 else []
                k.wall(-L / 2, L / 2, 0, h, wm, [k.hole(*q[:4]) for q in ws] + dr); [k.window(*q, frame=tr) for q in ws]
                if not k.far:
                    [k.span(a, b, 0, .06, 0, .35, P.stone, skip='bd') for a, b in (((-L / 2 - .04, -.8), (.8, L / 2 + .04)) if dr else ((-L / 2 - .04, L / 2 + .04),))]
                    boards(k, L, .35, h, wm.dark(.84), holes=[(q[0] - q[2] / 2, q[0] + q[2] / 2) for q in ws] + [(-.7, .7)] * bool(dr)); [k.span(a, a + .12, 0, .07, 0, 2.05, tr, skip='bd') for a in ((-.82, .7) if dr else ())]; k.span(-.82, .82, 0, .08, 2.05, 2.2, tr, skip='b') if dr else None
        X, Y = w / 2 - .1, l / 2 - .1
        if k.hi:
            for (px, py, rz, L) in ((0, -Y, 0, 2 * X), (-X, 0, -90, 2 * Y), (X, 0, 90, 2 * Y)):
                with k.at(px, py, 0, rz): k.wall(-L / 2, L / 2, 0, h, wm.dark(.78), [(-.7, .7, 0, 2.05)] if rz == 0 and h > 2.3 else [], reveal=0)
            k.box((0, l / 2 + .14, h - .06), (.22, .14, .14), P.lamp)
        for x in ((-w * .5 + .1, w * .5 - .1) if k.far else (-w * .5 + .1, -w * .18, w * .18, w * .5 - .1)):
            k.span(x - .1, x + .1, l / 2 - .1, l / 2 + .1, 0, h, tr, skip='td')
            if not k.far: k.span(x - .17, x + .17, l / 2 - .17, l / 2 + .17, 0, .25, P.concrete, skip='d')
        if not k.far:
            for x, s in ((-w * .18, 1), (-w * .18, -1), (w * .18, 1), (w * .18, -1)): k.beam((x, l / 2, h - .8), (x + s * .7, l / 2, h - .05), .1, .1, tr)
        k.span(-w / 2, w / 2, l / 2 - .09, l / 2 + .09, h - .2, h, tr)
        with k.at(0, 0, 0, rz=90): k.gable(l, w, h, w * .16, .45, P.tile if not coop else Mat(PMETAL, '#8C3B30'), wm, verge=.4)
        if not k.far:
            k.face([(-w / 2 + .05, -l / 2 + .05, .04), (w / 2 - .05, -l / 2 + .05, .04), (w / 2 - .05, l / 2, .04), (-w / 2 + .05, l / 2, .04)], P.concrete); k.face([(-w / 2 + .25, -l / 2 + .25, .11), (w / 2 - .25, -l / 2 + .25, .11), (w / 2 - .25, l / 2 - .65, .09), (-w / 2 + .25, l / 2 - .65, .09)], straw)


for _n, _w, _l, _h, _c in (('cow_shed', 11, 9, 4.4, 0), ('sheep_shelter', 9, 8, 3.4, 0), ('goat_shelter', 8, 7, 3.2, 0), ('pig_pen', 8, 7, 3, 0), ('stable', 10, 8, 4.4, 0), ('chicken_coop', 7, 6, 3, 1), ('rabbit_hutch', 6, 4, 2.2, 1)): shed('Farm_' + _n, _w, _l, _h, _c)


@model('Farm_Trough', cat='farm', lods=3)
def trough(k):
    m = P.wood_l
    if k.far:
        k.span(-1.32, 1.32, -.34, .34, .12, .50, m, skip='d')
        [k.span(x - .06, x + .06, -.3, .3, 0, .14, P.wood_d, skip='td') for x in (-1.05, 1.05)]
        return
    [k.beam((x, s * .34, 0), (x, -s * .1, .5), .07, .07, P.wood_d) for x in (-1.05, 1.05) for s in (-1, 1)]
    for s in (-1, 1):
        q = [(1.3, s * .22, .14), (-1.3, s * .22, .14), (-1.3, s * .36, .5), (1.3, s * .36, .5)]; k.face(q[::s], m); k.face([(x, y - s * .05, z + .02) for x, y, z in q][::-s], m.dark(.75))
        if k.hi: k.beam((-1.32, s * .34, .5), (1.32, s * .34, .5), .09, .05, m)
    for s in (-1, 1): k.span(s * 1.3 - .03, s * 1.3 + .03, -.36, .36, .12, .54, P.wood)
    k.box((0, 0, .14), (2.6, .44, .04), m)
    if k.hi:
        k.face([(-1.24, -.26, .36), (1.24, -.26, .36), (1.24, .26, .36), (-1.24, .26, .36)], straw)
        [k.span(x - .025, x + .025, -.36, .36, .13, .51, P.iron, skip='d') for x in (-.65, 0, .65)]


@model('Farm_WaterTrough', cat='farm', lods=3)
def wtrough(k):
    m = galv
    if k.far:
        k.span(-.90, .90, -.34, .34, .10, .50, m, skip='d', top=Mat(WINDOW, '#2F7F92'))
        return
    [k.span(x - .06, x + .06, -.3, .3, 0, .12, P.concrete) for x in (-.6, .6)]
    for s in (-1, 1):
        q = [(.88, s * .27, .1), (-.88, s * .27, .1), (-.9, s * .34, .5), (.9, s * .34, .5)]; k.face(q[::s], m); k.face([(x, y - s * .03, z) for x, y, z in q][::-s], m.dark(.6))
        e = [(s * .88, -.27, .1), (s * .88, .27, .1), (s * .9, .34, .5), (s * .9, -.34, .5)]; k.face(e[::s], m); k.face([(x - s * .03, y, z) for x, y, z in e][::-s], m.dark(.6))
        if k.hi: k.beam((-.92, s * .34, .5), (.92, s * .34, .5), .05, .04, m); k.beam((s * .91, -.36, .5), (s * .91, .36, .5), .05, .04, m)
    k.face([(-.86, -.30, .40), (.86, -.30, .40), (.86, .30, .40), (-.86, .30, .40)], Mat(WINDOW, '#2F7F92'))
    if k.hi: k.tube([(.8, -.5, 0), (.8, -.5, .75), (.8, -.2, .78), (.8, -.15, .62)], .03, 6, P.dark)


@model('Farm_Rail', cat='farm', lods=3)
def rail(k):
    """Fence bay 2.4 m along y with one post at the start; caller scales y to fit."""
    m = Mat(WOOD, '#8A6A48'); k.span(-.065, .065, -1.265, -1.135, 0, 1.18, m, skip='td')
    if k.hi: k.lathe_at(0, -1.2, 1.18, [(.1, 0), (0, .1)], 4, m, start=math.pi / 4, smooth=False)
    rails = ((.38, .02), (.72, -.015), (1.04, .01)) if not k.far else ((.52, 0), (1.02, 0))
    [k.beam((.075, -1.24, z), (.075, 1.24, z + dz), .035, .12, m.dark(1.06), caps=k.hi) for z, dz in rails]


@model('Farm_PastureGate', cat='farm', lods=3)
def pgate(k):
    """2.3 m gate swinging from x 0."""
    m = Mat(WOOD, '#8A6A48')
    if k.far:
        k.span(-.17, -.03, -.08, .08, 0, 1.35, m, skip='d')
        [k.beam((0, 0, z), (2.3, 0, z), .05, .1, m, caps=False) for z in (.45, 1.05)]
        return
    [k.beam((0, 0, z), (2.3, 0, z), .05, .1, m, caps=k.hi) for z in ((.3, .55, .82, 1.12) if k.hi else (.35, .75, 1.12))]
    [k.span(x - .05, x + .05, -.04, .04, .2, 1.22, m) for x in (.05, 2.25)]; k.beam((.1, .045, .3), (2.2, .045, 1.12), .04, .09, m.dark(.85), caps=k.hi)
    if k.hi:
        k.box((0, 0, .4), (.12, .1, .06), P.iron); k.box((0, 0, 1.0), (.12, .1, .06), P.iron); k.box((2.28, .04, .92), (.10, .06, .08), P.iron)
    k.span(-.17, -.03, -.08, .08, 0, 1.35, m)


@model('Farm_Gate', cat='farm', lods=3)
def fgate(k):
    """Yard entrance; opening along x, posts at +-4.1, board text goes on the -y side. Preserves 3.35m tractor clearance."""
    for x in (-4.1, 4.1):
        if k.far:
            k.span(x - .46, x + .46, -.46, .46, 0, 1.1, P.stone, skip='d')
            k.cyl((x, 0, 1.1), (x, 0, 4.35), .19, .17, 5, clad_d, caps='')
        else:
            k.span(x - .48, x + .48, -.48, .48, 0, 1.02, P.stone, bevel=.05, skip='d')
            k.span(x - .54, x + .54, -.54, .54, 1.02, 1.16, P.slab, bevel=.03)
            k.cyl((x, 0, 1.14), (x, 0, 4.38), .20, .18, 10 if k.hi else 6, clad_d)
            k.beam((x, 0, 2.55), (x * .76, 0, 3.32), .15, .15, clad_d)
            if k.hi:
                # Stone plinth courses + iron lantern bracket & warm lantern
                k.span(x - .50, x + .50, -.50, .50, .46, .52, P.stone.dark(.82), skip='d')
                k.beam((x, -.18, 2.52), (x, -.42, 2.52), .05, .05, P.iron)
                k.box((x, -.38, 2.30), (.20, .20, .32), P.lamp)
                k.lathe_at(x, -.38, 2.46, [(.18, 0), (.05, .14), (0, .18)], 6, P.iron, smooth=False)
                k.box((x, -.38, 2.13), (.18, .18, .04), P.iron)
            else:
                k.box((x, -.32, 2.3), (.20, .20, .32), P.lamp)
    # Main crossbeam & framed sign board (readable -y side)
    k.cyl((-4.85, 0, 3.35), (4.85, 0, 3.35), .17, .17, 9 if k.hi else 5, clad_d)
    k.span(-2.5, 2.5, -.06, .06, 3.42, 4.28, P.wood_l, bevel=.03)
    if not k.far:
        [k.span(-2.58, 2.58, -.09, .09, z, z + .09, clad_d) for z in (3.40, 4.24)]
        [k.span(sx * 2.52 - .06, sx * 2.52 + .06, -.09, .09, 3.42, 4.30, clad_d) for sx in (-1, 1)]
        if k.hi:
            # King post, timber rafters & tie beam supporting the gabled tile canopy
            k.beam((-4.5, 0, 4.32), (4.5, 0, 4.32), .22, .16, clad_d)
            k.beam((0, 0, 4.32), (0, 0, 4.92), .16, .16, clad_d)
            for sx in (-1, 1):
                k.beam((sx * 1.4, 0, 4.32), (sx * 1.4, 0, 4.72), .12, .12, clad_d)
            for rx in (-4.1, -2.05, 0, 2.05, 4.1):
                k.beam((rx, -.82, 4.34), (rx, 0, 4.96), .09, .10, clad_d, caps=False)
                k.beam((rx, .82, 4.34), (rx, 0, 4.96), .09, .10, clad_d, caps=False)
    # Real pitched terracotta gable canopy over the entrance arch (ridge along X)
    k.gable(9.2, 1.32, 4.34, .66, .28, P.tile, clad, verge=.35)


@model('Farm_Office', cat='farm', lods=3)
def office(k):
    """Roofed farm reception kiosk & notice board; readable side is -y (z 1.12..2.38)."""
    # Grounded stone base pad + timber uprights
    if not k.far:
        k.span(-1.38, 1.38, -.48, .54, 0, .08, P.stone, bevel=.02, skip='d')
    [k.span(x - .08, x + .08, .17, .33, .08 if not k.far else 0, 2.58, clad_d, skip='d') for x in (-1.18, 1.18)]
    if not k.far:
        [k.beam((x, .25, 2.05), (x - math.copysign(.42, x), .25, 2.52), .08, .08, clad_d, caps=False) for x in (-1.18, 1.18)]
    # Notice board frame (-y face unobstructed at y=0.19)
    k.span(-1.08, 1.08, .19, .26, 1.12, 2.38, P.wood_l)
    if not k.far:
        [k.span(-1.14, 1.14, .16, .29, z, z + .08, clad_d) for z in (1.06, 2.36)]
        [k.span(x - .05, x + .05, .16, .29, 1.06, 2.44, clad_d) for x in (-1.10, 1.10)]
    # Real pitched tiled shelter roof with rafters & warm overhead lantern
    with k.at(0, .20, 0):
        k.gable(2.55, 1.18, 2.52, .42, .22, P.tile, clad, verge=.24)
    if k.hi:
        k.beam((0, .20, 2.46), (0, -.32, 2.46), .04, .04, P.iron)
        k.box((0, -.32, 2.40), (.24, .16, .10), P.lamp)
    # Reception desk with side panels, ledger book, clipboard & farm bell
    k.span(-.78, .78, -.32, .25, .90, .98, P.wood_l, bevel=.02)
    [k.span(x - .06, x + .06, -.26, .22, .08 if not k.far else 0, .90, clad_d, skip='td') for x in (-.66, .66)]
    k.span(-.66, .66, .10, .16, .28, .90, clad)
    if not k.far:
        k.span(-.66, .66, -.22, .12, .36, .41, P.wood)
        k.box((-.30, -.06, 1.005), (.42, .30, .035), P.white, bevel=.005)
        k.box((.36, -.02, 1.045), (.24, .18, .12), Mat(PMETAL, '#2B5F8C'), bevel=.015)
        if k.hi:
            k.lathe_at(.08, -.12, .98, [(.055, 0), (.052, .025), (.02, .045), (0, .055)], 8, P.gold)
            k.lathe_at(.56, -.12, .98, [(.038, 0), (.042, .10), (.035, .10)], 7, P.brick)


@model('Farm_Well', cat='farm', lods=3)
def well(k):
    n = 14 if k.hi else 9 if k.lod == 1 else 6
    if not k.far:
        k.lathe([(1.28, 0), (1.28, .05), (1.02, .06)], n, P.slab, crease=30)
    k.lathe([(1.0, 0), (.98, .72), (1.06, .76), (1.06, .9), (.72, .9), (.72, .3)] if not k.far else [(1.02, 0), (1.02, .9), (.72, .9)], n, P.stone, crease=30)
    k.lathe([(.72, .6), (0, .6)], n, Mat(WINDOW, '#2F5A66'))
    if k.hi:
        for j in range(3):
            for i, a, x, y, rz in ring(k, 9, .985, j * .35):
                with k.at(x, y, .06 + j * .23, rz): k.span(-.28, .28, 0, .055, 0, .20, P.stone.dark(.86 + .09 * ((i * 5 + j) % 4)), skip='b')
    [k.span(x - .07, x + .07, -.07, .07, .9, 2.35, clad_d, skip='td') for x in (-.88, .88)]
    if not k.far:
        [k.beam((x, 0, 1.88), (x - math.copysign(.32, x), 0, 2.30), .07, .07, clad_d, caps=False) for x in (-.88, .88)]
        k.cyl((-1.05, 0, 1.75), (1.05, 0, 1.75), .09, .09, 8 if k.hi else 5, clad)
        k.tube([(1.05, 0, 1.75), (1.12, 0, 1.75), (1.12, 0, 1.5), (1.25, 0, 1.5)], .025, 5, P.iron)
        k.beam((.1, 0, 1.75), (.1, 0, 1.15), .025, .025, straw, caps=False)
        k.lathe_at(.1, 0, .88, [(.12, 0), (.16, .26), (.14, .26), (.11, .04), (0, .04)], 9 if k.hi else 6, P.wood)
        if k.hi: k.cyl((-.25, 0, 1.75), (.25, 0, 1.75), .105, .105, 8, straw)
    k.gable(2.0, 1.4, 2.3, .55, .22, P.tile, clad, verge=.25)


@model('Farm_Crate', cat='farm', lods=3)
def crate(k):
    m = P.wood_l
    if k.far:
        k.span(-.5, .5, -.36, .36, 0, .44, m, skip='d', top=Mat(PAINT, '#B5552E'))
        return
    k.span(-.5, .5, -.36, .36, .02, .06, m)
    for s, L in (('f', 1.0), ('b', 1.0), ('l', .72), ('r', .72)):
        with k.side(s, 1.0, .72)[0]: [k.span(-L / 2, L / 2, -.03, 0, z, z + .11, m, skip='') for z in ((.05, .19, .33) if k.hi else (.05, .33))]
    [k.span(x - .04, x + .04, y - .04, y + .04, 0, .46, P.wood) for x in (-.45, .45) for y in (-.31, .31)]; k.face([(-.46, -.33, .34), (.46, -.33, .34), (.46, .33, .34), (-.46, .33, .34)], Mat(PAINT, '#B5552E'))
    if k.hi: [k.lathe_at(-.32 + .21 * (i % 4), -.18 + .18 * (i // 4), .33, [(.08, 0), (.11, .07), (.08, .14), (0, .16)], 6, Mat(PAINT, ('#C0533A', '#D08A35', '#7F9A45')[i * 5 % 3])) for i in range(12)]


@model('Farm_Bale', cat='farm', lods=3)
def bale(k):
    k.box((0, 0, .24), (.95, .9, .47), straw, bevel=.05, skip='d' if k.far else '')
    if not k.far: [k.span(x - .012, x + .012, -.46, .46, 0, .485, P.wood_d, skip='d') for x in (-.25, .25)]


@model('Farm_Vat', cat='farm', lods=3)
def vat(k):
    m = P.chrome
    if k.far:
        k.lathe([(.64, .22), (.64, 1.8), (0, 2.08)], 7, m)
        return
    [k.beam((.5 * math.cos(a), .5 * math.sin(a), 0), (.5 * math.cos(a), .5 * math.sin(a), .35), .07, .07, m) for a in (.8, 2.4, 3.9, 5.5)]; k.lathe([(0, .22), (.5, .3), (.64, .42), (.64, 1.75), (.6, 1.8), (.3, 2.02), (.3, 2.08), (0, 2.1)], 16 if k.hi else 9, m); k.lathe([(.655, .95), (.655, 1.05)], 16 if k.hi else 9, m.dark(.7))
    if k.hi: k.tube([(0, .6, .5), (0, .8, .5), (0, .8, .38)], .05, 6, m); k.box((.0, .66, 1.3), (.26, .06, .3), P.dark, bevel=.01); k.box((0, .7, 1.34), (.16, .01, .12), Mat(EMIT, '#5BC4B4'))


@model('Farm_GreenhouseFrame', cat='farm', lods=3)
def ghouse(k):
    """Frame and planting tables for the 10 x 7 x 4 m greenhouse; glass panes stay in the builder. Door at -y."""
    f = Mat(PMETAL, '#DDE3E0'); w, l, h = 10, 7, 4; W = 2.2; n = 6 if not k.far else 3
    for s, L in (('b', w), ('f', w), ('l', l), ('r', l)):
        with k.side(s, w, l)[0]:
            for a, b in (((-w / 2, -1), (1, w / 2)) if s == 'b' else ((-L / 2, L / 2),)):
                k.span(a - .05, b + .05, -.08, .08, 0, .45, P.brick, skip='d')
                if not k.far: k.span(a - .06, b + .06, -.1, .1, .45, .52, P.slab); k.span(a, b, -.04, .04, 1.3, 1.36, f)
            k.span(-L / 2, L / 2, -.05, .05, W - .05, W + .05, f)
    for i in range(n):
        y = -l / 2 + l * i / (n - 1)
        for s in (-1, 1): k.span(s * w / 2 - .045, s * w / 2 + .045, y - .045, y + .045, .5, W, f, skip='td'); k.beam((s * w / 2, y, W), (0, y, h), .08, .08, f, caps=False)
        if 0 < i < n - 1 and k.hi: k.beam((-w / 2, y, W), (w / 2, y, W), .05, .05, f, caps=False)
    if not k.far:
        for y in (-l / 2, l / 2):
            for x in (-3, -1, 1, 3): k.span(x - .04, x + .04, y - .04, y + .04, .4 if abs(x) != 1 or y > 0 else 0, W + (h - W) * (1 - abs(x) / 5), f, skip='td')
        [k.beam((s * 2.5, -l / 2, h - (h - W) / 2 + .03), (s * 2.5, l / 2, h - (h - W) / 2 + .03), .06, .06, f, caps=False) for s in (-1, 1)]
    k.span(-.08, .08, -l / 2 - .05, l / 2 + .05, h - .04, h + .08, f)
    if k.far: return
    for x in (-3.4, 0, 3.4):   # planting tables with mobile-budget seedling rows
        a, b = (-2.9, 2.7) if x else (-1.6, 2.7); k.span(x - .7, x + .7, a, b, .72, .8, P.wood_l); k.span(x - .7, x + .7, a, b, .8, .92, P.wood, top=P.soil)
        [k.span(x + sx * .6 - .04, x + sx * .6 + .04, y - .04, y + .04, 0, .72, P.dark, skip='td') for sx in (-1, 1) for y in (a + .2, b - .2)]
        if k.hi:
            m = int((b - a) / .72)
            for i in range(m):
                for sx in (-1, 1):
                    px, py = x + sx * .34, a + .36 + i * .72
                    lm = (P.leaf, P.leaf_l, P.leaf_d)[(i + int(abs(x))) % 3]
                    k.lathe_at(px, py, .92, [(.11, 0), (.20, .12), (.15, .24), (0, .30)], 5, lm)
        else:
            k.span(x - .58, x + .58, a + .12, b - .12, .92, 1.12, P.leaf, skip='d')


def service(name, wash, bays):
    """Four-bay service building shell, 4 bays of the given pitch; closed bays have shutters."""
    @model(name, cat='industrial', lods=3, ao=3)
    def fn(k):
        p = PITCH; w = 4 * p + .8; d0, d1 = -4.55, 3.9; wm = Mat(PLASTER, '#DCE4E4' if wash else '#DDD0B8'); ac = Mat(PMETAL, '#2B7F9C' if wash else '#B5562B'); base = Mat(TILE, '#4F8CA3') if wash else P.brick; dk = P.dark; H = 4.0
        if k.far:
            k.span(-w / 2 - .15, w / 2 + .15, d0, d1, 0, H, wm, skip='d')
            W2 = w / 2 + .4; k.span(-W2, W2, d0 - .35, 4.55, H, H + .86, ac)
            return
        with k.at(0, d0, 0, 180):
            ws = [((i - 1.5) * p, 2.5, 2.2, .8, 'pvc3') for i in range(4)]; k.wall(-w / 2, w / 2, 0, H, wm, [k.hole(*q[:4]) for q in ws]); [k.window(*q, frame=dk) for q in ws]; k.span(-w / 2, w / 2, 0, .06, 0, .9, base, skip='bd')
        for s in (-1, 1):
            with k.at(s * (w / 2 + .15), (d0 + d1) / 2, 0, -90 * s): L = d1 - d0; k.wall(-L / 2, L / 2, 0, H, wm); k.span(-L / 2, L / 2, 0, .05, 0, .9, base, skip='bd'); k.span(L / 2 - .4, L / 2, 0, .06, 0, H, dk, skip='bd') if s < 0 else k.span(-L / 2, -L / 2 + .4, 0, .06, 0, H, dk, skip='bd')
            x = s * (w / 2 - .15); q = [(x, d0 + .15, .05), (x, d1, .05), (x, d1, H), (x, d0 + .15, H)]; k.face(q if s > 0 else q[::-1], Mat(PLASTER, '#E9E6DC')); e = [(x, d1, 0), (s * (w / 2 + .15), d1, 0), (s * (w / 2 + .15), d1, H), (x, d1, H)]; k.face(e[::-1] if s > 0 else e, dk)
        y = d0 + .3; inn = Mat(PLASTER, '#E9E6DC'); tl = Mat(TILE, '#8FB8C6') if wash else Mat(PAINT, '#5E7480')
        k.face([(w / 2, y, .05), (-w / 2, y, .05), (-w / 2, y, H), (w / 2, y, H)], inn); k.span(-w / 2 + .15, w / 2 - .15, y, y + .03, .05, 1.5, tl, skip='bd'); k.face([(-w / 2, d1, H - .06), (w / 2, d1, H - .06), (w / 2, y, H - .06), (-w / 2, y, H - .06)], Mat(PAINT, '#D9DAD6'))
        [k.span(-w / 2, w / 2, yy - .08, yy + .08, H - .35, H - .06, dk, skip='') for yy in (-2, .8)] if k.hi else None
        k.face([(-w / 2, d0, .055), (w / 2, d0, .055), (w / 2, d1 + .2, .055), (-w / 2, d1 + .2, .055)], Mat(CONCRETE, '#8F9492'))
        W2 = w / 2 + .4; k.span(-W2, W2, d0 - .35, 4.5, H, H + .24, dk, bevel=.03); k.span(-W2, W2, 4.4, 4.62, 3.86, 4.86, ac, bevel=.04); k.span(-W2 + .1, W2 - .1, 4.62, 4.64, 3.92, 3.97, P.white, skip='b'); k.span(-W2 + .1, W2 - .1, 4.62, 4.64, 4.74, 4.79, P.white, skip='b')
        [k.lathe_at(x, -2, H + .24, [(.3, 0), (.3, .35), (.5, .42), (.46, .7), (0, .85)], 10 if k.hi else 6, galv, crease=30) for x in (-p * 1.2, p * 1.2)]; k.box((p * .1, -1.6, H + .6), (1.6, 1.1, .75), galv, bevel=.05)
        for i in range(4):
            x = (i - 1.5) * p
            if i: k.span(x - p / 2 - .13, x - p / 2 + .13, 3.66, 3.94, 0, H, dk, bevel=.02, skip='td'); k.span(x - p / 2 - .16, x - p / 2 + .16, 3.62, 3.98, 0, .9, P.yellow, skip='td')
            if i >= bays:
                with k.at(x, 3.86, 0): k.shutter(0, p - .28, 3.5, galv, recess=0); k.span(-p / 2 + .1, p / 2 - .1, -.05, .14, 3.5, 3.86, dk)
                q = [(x - p / 2 + .1, 3.78, 0), (x + p / 2 - .1, 3.78, 0), (x + p / 2 - .1, 3.78, 3.5), (x - p / 2 + .1, 3.78, 3.5)]; k.face(q, galv.dark(.6))
            else:
                [k.span(x + s * (p / 2 - .42) - .04, x + s * (p / 2 - .42) + .04, -3.3, 3.7, .056, .062, P.white, skip='dfblr') for s in (-1, 1)]; k.span(x - .07, x + .07, -1.5, 1.5, H - .16, H - .08, P.lamp); k.span(x - p / 2 + .1, x + p / 2 - .1, 3.72, 3.95, 3.5, 3.86, galv)
                if wash: k.span(x - .13, x + .13, -2.5, 2.5, .056, .066, dk, skip='dfblr')
                else: [k.span(x + s * .75 - .2, x + s * .75 + .2, -2, 2, .056, .1, P.yellow, bevel=.02) for s in (-1, 1)]


PITCH = 4.1
for _w in (0, 1):
    for _b in (0, 1, 2, 3, 4): service('Service_%s%d' % ('Wash' if _w else 'Repair', _b), _w, _b)


@model('Service_ToolChest', cat='industrial', lods=3)
def chest(k):
    """Roller cabinet 0.9 x 0.45, front +y (tint slot 2)."""
    r = Mat(PMETAL, '#A8342A', 2)
    if k.far: k.span(-.43, .43, -.22, .22, .06, 1.02, r, skip='d'); return
    k.span(-.42, .42, -.21, .21, .12, .98, r, bevel=.02); k.span(-.44, .44, -.23, .23, .98, 1.02, P.rubber); [k.span(-.38, .38, .21, .225, .17 + i * .16, .3 + i * .16, r, skip='b') for i in range(5)]; [k.beam((-.3, .24, .27 + i * .16), (.3, .24, .27 + i * .16), .02, .02, P.chrome) for i in range(5 if k.hi else 0)]; [k.cyl((x - .02, y, .06), (x + .02, y, .06), .06, .06, 8 if k.hi else 5, P.dark) for x in (-.34, .34) for y in (-.15, .15)]; k.box((-.15, 0, 1.07), (.34, .2, .1), P.dark, bevel=.02)


@model('Service_Bench', cat='industrial', lods=3)
def sbench(k):
    if k.far: k.box((0, 0, .92), (1.9, .75, .09), P.wood_l); k.span(-.9, .9, -.4, -.34, 1.3, 2.5, Mat(PAINT, '#35556B')); [k.span(a - .05, a + .05, -.3, .3, 0, .88, P.dark, skip='td') for a in (-.8, .8)]; return
    if k.hi: workbench(k, 0, -.1, 1.9)
    else:
        k.box((0, 0, .92), (1.9, .75, .09), P.wood_l); [k.span(a - .05, a + .05, -.3, .3, 0, .88, P.dark, skip='d') for a in (-.8, 0, .8)]; k.box((0, 0, .3), (1.6, .6, .05), P.wood); k.span(-.85, .85, -.4, -.35, 1.3, 2.5, Mat(PAINT, '#35556B'))


@model('Service_Counter', cat='industrial', lods=3)
def scounter(k):
    c = Mat(PMETAL, '#2B7F9C', 2)
    if k.far: k.span(-.74, .74, -.28, .28, 0, 1.06, P.wood_l, skip='d'); k.face([(1.15, .9, 2.5), (-1.15, .9, 2.5), (-1.15, -.85, 2.85), (1.15, -.85, 2.85)], Mat(FABRIC, '#2B7F9C', 2)); return
    k.span(-.7, .7, -.25, .25, .06, 1.0, P.wood_l, skip='d'); k.span(-.66, .66, -.2, .2, 0, .06, P.dark); k.span(-.78, .78, -.32, .32, 1.0, 1.06, P.dark, bevel=.015); k.box((.35, 0, 1.22), (.4, .05, .3), P.dark, bevel=.015); k.span(-.7, .7, .25, .27, .4, .7, c, skip='b')
    [k.cyl((x, -.75, 0), (x, -.75, 2.7), .04, .04, 7 if k.hi else 5, P.dark) for x in (-1, 1)]; q = [(1.15, .9, 2.5), (-1.15, .9, 2.5), (-1.15, -.85, 2.85), (1.15, -.85, 2.85)]; m = Mat(FABRIC, '#2B7F9C', 2); k.face(q, m); k.face(q[::-1], m.dark(.6)); k.face([(1.15, .9, 2.3), (-1.15, .9, 2.3), (-1.15, .9, 2.5), (1.15, .9, 2.5)], m); k.face([(-1.15, .9, 2.3), (1.15, .9, 2.3), (1.15, .9, 2.5), (-1.15, .9, 2.5)], m.dark(.7)); [k.beam((x, -.75, 2.68), (x, .85, 2.45), .035, .035, P.dark) for x in (-1, 1)]


@model('Service_OwnBay', cat='industrial', lods=3, ao=3)
def ownbay(k):
    """Open garage 8.8 x 11 m; car enters from -y, wall at the back and on the +x side."""
    wm = PV('#DDD3BC'); dk = P.dark; H = 4.2
    if k.far:
        k.span(-4.4, 4.4, 5.45, 5.75, 0, H, wm, skip='d'); k.span(4.15, 4.45, -4.05, 5.5, 0, H, wm, skip='d')
        k.span(-4.75, 4.75, -4.85, 6.05, H, H + .45, roofm)
        k.span(-4.75, 4.75, -5.0, -4.8, H - .1, H + .78, Mat(PMETAL, '#23303B'))
        [k.span(x - .16, x + .16, -4.36, -4.04, 0, H, dk, skip='td') for x in (-4.2, 4.2)]
        return
    with k.at(0, 5.75, 0): k.wall(-4.4, 4.4, 0, H, wm, [k.hole(*q[:4]) for q in ((-2.2, 2.6, 1.6, .8), (2.2, 2.6, 1.6, .8))]); [k.window(u, 2.6, 1.6, .8, 'pvc2', frame=dk) for u in (-2.2, 2.2)]; k.span(-4.4, 4.4, 0, .06, 0, .9, P.brick, skip='bd')
    with k.at(4.45, .75, 0, -90): k.wall(-5.0, 5.0, 0, H, wm); k.span(-5.0, 5.0, 0, .06, 0, .9, P.brick, skip='bd')
    a = Mat(PLASTER, '#E9E6DC'); k.face([(4.4, 5.45, .05), (-4.4, 5.45, .05), (-4.4, 5.45, H), (4.4, 5.45, H)], a); k.face([(4.15, -4.05, .05), (4.15, 5.45, .05), (4.15, 5.45, H), (4.15, -4.05, H)], a); k.span(-4.3, 4.15, 5.42, 5.45, .05, 1.4, Mat(PAINT, '#5E7480'), skip='f') ; k.face([(4.15, -4.05, 0), (4.45, -4.05, 0), (4.45, -4.05, H), (4.15, -4.05, H)], dk); k.face([(-4.4, 5.75, 0), (-4.4, 5.45, 0), (-4.4, 5.45, H), (-4.4, 5.75, H)][::-1], wm)
    for x, y in ((-4.2, -4.2), (4.2, -4.2)): k.span(x - .15, x + .15, y - .15, y + .15, 0, H, dk, bevel=.02, skip='td'); k.span(x - .19, x + .19, y - .19, y + .19, 0, 1.0, P.yellow, skip='td')
    k.beam((-4.2, -4.2, H - .15), (-4.2, 5.5, H - .15), .16, .3, dk); [k.beam((-4.2, y, H - .12), (4.3, y, H - .12), .12, .24, dk) for y in (-1.6, 1.4)] if k.hi else None
    k.span(-4.7, 4.7, -4.8, 6.0, H, H + .1, dk); k.face([(-4.75, -4.85, H + .12), (4.75, -4.85, H + .12), (4.75, 6.05, H + .5), (-4.75, 6.05, H + .5)], roofm); k.face([(4.75, 6.05, H), (-4.75, 6.05, H), (-4.75, 6.05, H + .5), (4.75, 6.05, H + .5)], roofm.dark(.7)); [k.face([(s * 4.75, -4.85, H), (s * 4.75, 6.05, H), (s * 4.75, 6.05, H + .5), (s * 4.75, -4.85, H + .12)][::s], roofm.dark(.7)) for s in (-1, 1)]
    k.span(-4.75, 4.75, -5.0, -4.8, H - .1, H + .78, Mat(PMETAL, '#23303B'), bevel=.03); [k.span(-4.65, 4.65, -5.02, -5.0, z, z + .05, P.yellow, skip='f') for z in (H - .03, H + .67)]; k.face([(-4.4, -5.2, .06), (4.4, -5.2, .06), (4.4, 5.7, .06), (-4.4, 5.7, .06)], Mat(CONCRETE, '#8F9492')); k.span(-1.7, 1.7, 1.12, 1.28, H - .08, H - .02, P.lamp)
    if k.hi: [k.span(-1.5, 1.5, y - .07, y + .07, H - .08, H - .02, P.lamp) for y in (-2.4, 3.6)]
    [k.span(x - .06, x + .06, -5, 3, .061, .068, P.yellow, skip='dfblr') for x in (-1.55, 1.55)]; k.span(-1.8, 1.8, -3.0, -2.8, .061, .07, dk, skip='dfblr')


@model('Service_LiftFrame', cat='industrial', lods=3)
def liftf(k):
    b = Mat(PMETAL, '#2B5F9C')
    if k.far:
        [k.span(x - .16, x + .16, -.18, .18, .06, 3.5, b, skip='d') for x in (-2.55, 2.55)]
        k.span(-2.7, 2.7, -.14, .14, 3.42, 3.62, b)
        return
    [k.span(x - .36, x + .36, -.45, .45, .06, .1, P.dark) for x in (-2.55, 2.55)]
    for s in (-1, 1): x = s * 2.55; k.span(x - .14, x + .14, -.17, .17, .1, 3.5, b, bevel=.02); k.span(x - s * .16 - .02, x - s * .16 + .02, -.08, .08, .2, 3.3, P.chrome); k.span(x - .16, x + .16, -.19, .19, .1, .7, P.yellow)
    k.span(-2.7, 2.7, -.14, .14, 3.42, 3.62, b, bevel=.02); k.box((-2.5, -.26, 1.35), (.2, .14, .34), P.yellow, bevel=.02)
    if k.hi: k.box((-2.5, -.34, 1.42), (.05, .03, .05), P.red); k.box((-2.5, -.34, 1.3), (.05, .03, .05), Mat(EMIT, '#5BD07A')); k.box((2.75, 0, 2.0), (.16, .26, .5), P.dark, bevel=.02)


@model('Service_LiftCarriage', cat='industrial', lods=3)
def liftc(k):
    if k.far:
        for s in (-1, 1): k.span(s * 2.36 - .11, s * 2.36 + .11, -.22, .22, 0, .62, P.dark); [k.beam((s * 2.3, z * .12, .08), (s * .92, z * .95, .08), .14, .09, P.yellow, caps=False) for z in (-1, 1)]
        return
    for s in (-1, 1):
        k.span(s * 2.36 - .11, s * 2.36 + .11, -.22, .22, 0, .62, P.dark, bevel=.02)
        for z in (-1, 1): a, b = Vector((s * 2.3, z * .12, .08)), Vector((s * .92, z * .95, .08)); m = a.lerp(b, .55); k.beam(a, m, .16, .1, P.yellow); k.beam(m, b, .11, .07, P.yellow.dark(.85)); k.lathe_at(s * .92, z * .95, .06, [(.05, 0), (.05, .06), (.11, .07), (.11, .12), (0, .12)], 10 if k.hi else 6, P.rubber, crease=30)


@model('Service_Balancer', cat='industrial', lods=3)
def balan(k):
    b = Mat(PMETAL, '#2B5F9C')
    if k.far: k.span(-.36, .36, -.26, .26, 0, .92, b, skip='d'); k.box((.1, .12, 1.2), (.5, .08, .4), P.dark); return
    k.span(-.35, .35, -.25, .25, 0, .85, b, bevel=.04); k.span(-.38, .38, -.28, .28, .85, .92, P.dark, bevel=.02); k.box((.1, .12, 1.2), (.5, .08, .4), P.dark, bevel=.02); k.box((.1, .07, 1.2), (.42, .01, .32), Mat(EMIT, '#5BC4B4')); k.cyl((0, -.2, .7), (0, -.5, .7), .04, .04, 8 if k.hi else 5, P.chrome); tyre(k, 0, -.42, .7, .34, .22)
def tyre(k, x, y, z, r, w):
    with k.at(x, y, z, rx=90): k.lathe([(r * .55, -w / 2), (r * .92, -w / 2), (r, -w * .32), (r, w * .32), (r * .92, w / 2), (r * .55, w / 2)], 16 if k.hi else 9, P.rubber); k.lathe([(r * .55, w * .3), (r * .2, w * .12), (0, w * .2)], 10 if k.hi else 6, P.galv); k.lathe([(0, -w * .2), (r * .55, -w * .3)], 10 if k.hi else 6, P.galv)


@model('Service_Compressor', cat='industrial', lods=3)
def comp(k):
    r = Mat(PMETAL, '#A8342A')
    if k.far: k.cyl((0, -.5, .42), (0, .5, .42), .24, .24, 6, r); k.box((0, .1, .78), (.3, .34, .22), P.dark); return
    k.cyl((0, -.5, .42), (0, .5, .42), .24, .24, 14 if k.hi else 8, r); [k.beam((x, y, 0), (x * .7, y, .3), .05, .05, P.dark) for x in (-.2, .2) for y in (-.35, .35)]; k.box((0, .1, .78), (.3, .34, .22), P.dark, bevel=.03); k.cyl((0, -.3, .78), (0, -.08, .78), .13, .13, 10 if k.hi else 6, P.galv); k.cyl((.17, .1, .8), (.22, .1, .8), .17, .17, 12 if k.hi else 6, P.dark); (k.tube([(0, .3, .8), (0, .45, .75), (0, .45, .6)], .02, 5, P.gold) if k.hi else None)


@model('Service_Drum', cat='industrial', lods=3)
def drum(k):
    m = Mat(PMETAL, '#2F5D4A', 2)
    if k.far: k.cyl((0, 0, 0), (0, 0, .88), .28, .28, 6, m); return
    k.lathe([(.29, 0), (.29, .03), (.275, .05), (.275, .29), (.29, .31), (.275, .33), (.275, .57), (.29, .59), (.275, .61), (.275, .85), (.29, .88), (.27, .88), (.27, .86), (0, .86)], 14 if k.hi else 8, m, crease=30)
    if k.hi: k.cyl((.15, 0, .86), (.15, 0, .89), .04, .04, 6, P.dark)


@model('Service_TyreStack', cat='industrial', lods=3)
def tstack(k):
    if k.far: k.cyl((0, 0, 0), (0, 0, .69), .32, .32, 6, P.rubber); return
    [k.lathe_at(.02 * (-1) ** i, .015 * i, i * .23, [(.18, .02), (.29, 0), (.32, .05), (.32, .17), (.29, .22), (.18, .2), (.17, .11), (.18, .02)], 14 if k.hi else 7, P.rubber) for i in range(3)]


@model('Service_Washer', cat='industrial', lods=3)
def washer(k):
    y = P.yellow
    if k.far: k.span(-.3, .3, -.2, .2, .15, .72, y); return
    k.span(-.3, .3, -.2, .2, .18, .68, y, bevel=.05); k.span(-.26, .26, -.21, .21, .3, .5, P.dark); [k.cyl((s * .32, .1, .15), (s * .38, .1, .15), .15, .15, 10 if k.hi else 6, P.rubber) for s in (-1, 1)]; k.tube([(-.24, .18, .5), (-.24, .26, .95), (.24, .26, .95), (.24, .18, .5)], .025, 6 if k.hi else 4, P.dark)
    with k.at(0, .05, .88, ry=90): k.lathe([(.08, -.12), (.2, -.12), (.2, -.09), (.13, -.09), (.13, .09), (.2, .09), (.2, .12), (.08, .12)], 12 if k.hi else 6, P.rubber, crease=30)


@model('Service_Shelf', cat='industrial', lods=3)
def pshelf(k):
    """Wall-mounted garage parts rack with stocked oil cans and spare filter boxes."""
    if k.far:
        k.span(-1.2, 1.2, -.2, .2, 1.35, 2.75, P.dark)
        return
    [k.span(-1.2, 1.2, -.2, .2, 1.48 + i * .55, 1.52 + i * .55, P.galv) for i in range(3)]
    [k.span(x - .025, x + .025, -.2, .2, 1.3, 2.75, P.dark) for x in (-1.2, 1.2)]
    k.span(-1.2, 1.2, .18, .2, 1.4, 2.75, P.dark)
    if k.hi:
        cols = ('#B8362B', '#2B5F9C', '#DDA32C', '#2F6B4A', '#D9722E')
        for j, z in enumerate((1.52, 2.07)):
            for i in range(6):
                x = -.95 + i * .38; m = Mat(PMETAL, cols[(i + j * 2) % 5])
                if (i + j) % 2 == 0: k.box((x, 0, z + .14), (.22, .16, .28), m, bevel=.012)
                else: k.lathe_at(x, 0, z, [(.075, 0), (.075, .24), (.03, .28), (0, .28)], 6, m)


@model('Service_Brush', cat='industrial')
def brush(k):
    a = Mat(FABRIC, '#2B7F9C'); b = Mat(FABRIC, '#E6E0D2'); k.cyl((0, 0, -1.2), (0, 0, 1.2), .1, .1, 8, P.chrome)
    for i in range(12 if k.hi else 6):
        n = 12 if k.hi else 6; t0, t1 = TAU * i / n, TAU * (i + .8) / n; m = a if i % 2 else b; q = [(.1 * math.cos(t0), .1 * math.sin(t0)), (.36 * math.cos(t1), .36 * math.sin(t1))]; f = [(*q[0], -1.1), (*q[1], -1.1), (*q[1], 1.1), (*q[0], 1.1)]; k.face(f, m); k.face(f[::-1], m.dark(.7))


# --- Small farm and service parts ---------------------------------------------------------------------------------------
@model('Farm_Plate', cat='farm', lods=1)
def plate(k): k.span(-.5, .5, -.02, .02, -.2, .2, clad_d); k.span(-.5, .5, .02, .035, -.2, -.165, P.wood_l, skip='b'); k.span(-.5, .5, .02, .035, .165, .2, P.wood_l, skip='b')


@model('Farm_Post', cat='farm', lods=1)
def fpost(k): m = Mat(WOOD, '#8A6A48'); k.span(-.065, .065, -.065, .065, 0, 1.18, m, skip='td'); k.lathe([(.1, 1.18), (0, 1.28)], 4, m, start=math.pi / 4, smooth=False)


@model('Farm_Nest', cat='farm', lods=1)
def nest(k):
    """Nest box 1.0 x 0.6 (scaled in x), open front +y, straw at .66."""
    w = Mat(WOOD, '#C09A6A'); k.span(-.5, .5, -.3, .3, .32, .37, w); k.span(-.5, .5, -.3, -.26, .37, 1.02, w); [k.span(x - .035, x + .035, -.3, .3, .37, .95, w) for x in (-.465, .465)]; k.span(-.5, .5, .26, .3, .37, .55, w.dark(.85)); k.span(-.43, .43, -.26, .26, .37, .66, straw, skip='dfblr'); k.face([(-.54, .36, .92), (.54, .36, .92), (.54, -.32, 1.12), (-.54, -.32, 1.12)][::-1], clad_d); k.face([(-.54, .36, .92), (.54, .36, .92), (.54, -.32, 1.12), (-.54, -.32, 1.12)], clad_d); [k.span(x - .03, x + .03, -.25, -.19, 0, .32, clad_d, skip='td') for x in (-.42, .42)]


@model('Farm_Perch', cat='farm', lods=1)
def perch(k): [k.cyl((-.5, .2 + z * .4, z), (.5, .2 + z * .4, z), .035, .035, 6, Mat(WOOD, '#C09A6A')) for z in (.55, 1.0, 1.5)]; [k.beam((x, .3, 0), (x, .85, 1.65), .02, .07, clad_d) for x in (-.42, .42)]


@model('Farm_Stall', cat='farm', lods=1)
def stall(k): m = Mat(WOOD, '#C09A6A'); [k.span(-.05, .05, y - .06, y + .06, 0, 1.2, clad_d, skip='d') for y in (-1.94, 0, 1.94)]; [k.span(-.025, .025, -1.95, 1.95, z, z + .2, m, skip='') for z in (.18, .44, .7, .96)]


@model('Farm_GrowLamp', cat='farm', lods=1)
def glamp(k): k.span(-.5, .5, -.09, .09, 0, .06, P.white); k.face([(-.49, .075, -.005), (.49, .075, -.005), (.49, -.075, -.005), (-.49, -.075, -.005)], Mat(EMIT, '#FF9AE0')); [k.beam((x, 0, .05), (x, 0, .45), .015, .015, P.dark, caps=False) for x in (-.4, .4)]


@model('Farm_Heater', cat='farm', lods=3)
def heater(k):
    r = Mat(PMETAL, '#B5562B'); k.span(-.33, .33, -.24, .24, .1, .95, r, bevel=.03, skip='d' if k.far else '')
    if not k.far:
        [k.span(-.25, .25, .24, .255, .3 + i * .1, .35 + i * .1, P.dark, skip='b') for i in range(5 if k.hi else 2)]
        [k.span(x - .04, x + .04, -.2, .2, 0, .1, P.dark, skip='t') for x in (-.26, .26)]
        k.tube([(0, -.05, .9), (0, -.05, 1.5), (0, -.3, 1.7)], .07, 8 if k.hi else 5, P.galv)


@model('Site_Scaffold', cat='farm')
def scaf(k):
    """Stackable scaffold bay: 2 m along y, 0.8 m deep in x, 2 m high; deck at the top."""
    s = Mat(METAL, '#9FA6A8'); [k.beam((x, y, 0), (x, y, 2.0), .05, .05, s, caps=False) for x in (-.4, .4) for y in (-1, 1)]; k.span(-.4, .4, -1, 1, 1.93, 1.98, P.wood_l); [k.beam((x, -1, 1.9), (x, 1, 1.9), .045, .045, s, caps=False) for x in (-.4, .4)]; k.beam((-.4, -1, .95), (-.4, 1, .95), .04, .04, s, caps=False); k.beam((.42, -1, .05), (.42, 1, 1.88), .035, .035, P.yellow, caps=False); [k.beam((-.4, y, 1.0), (.4, y, 1.0), .035, .035, s, caps=False) for y in (-1, 1)]; [k.box((x, y, .02), (.16, .16, .03), P.dark) for x in (-.4, .4) for y in (-1, 1)]


@model('Site_Bricks', cat='farm')
def brk(k):
    [k.span(-.6, .6, y - .06, y + .06, 0, .1, P.wood_d) for y in (-.35, 0, .35)]; k.span(-.62, .62, -.42, .42, .1, .14, P.wood_l)
    for i in range(3): k.span(-.56 + .02 * i, .56 - .05 * i, -.38, .38 - .02 * i, .14 + i * .17, .3 + i * .17, P.brick, bevel=.012)
    k.span(-.1, .3, -.2, .02, .65, .75, P.brick, bevel=.01); k.lathe_at(.95, .1, 0, [(.13, 0), (.17, .3), (.15, .3), (.12, .05), (0, .05)], 9, P.dark)


@model('Service_Diag', cat='industrial', lods=1)
def diag(k): k.box((0, 0, .29), (.48, .05, .34), P.dark, bevel=.015); k.face([(.21, .027, .15), (-.21, .027, .15), (-.21, .027, .43), (.21, .027, .43)], Mat(EMIT, '#4FB6B0')); k.span(-.04, .04, -.03, .02, .02, .14, P.dark); k.span(-.14, .14, -.09, .09, 0, .025, P.dark); k.span(-.2, .2, .14, .28, 0, .03, P.dark)


@model('Service_HoseReel', cat='industrial', lods=1)
def hreel(k):
    k.span(-.14, .14, -.12, -.08, -.18, .18, P.galv); k.cyl((0, -.08, 0), (0, .12, 0), .04, .04, 6, P.galv)
    for y in (-.07, .1): k.cyl((0, y, 0), (0, y + .02, 0), .23, .23, 12, P.red)
    k.cyl((0, -.05, 0), (0, .1, 0), .18, .18, 12, P.rubber); k.tube([(.18, .02, 0), (.19, .02, -.5), (.16, .04, -.9), (.05, .06, -.95)], .02, 5, P.rubber)


@model('Service_PartBox', cat='industrial', lods=1)
def pbox(k): c = Mat(PAINT, '#C79C68', 1); k.span(-.13, .13, -.14, .14, -.12, .12, c, bevel=.006); k.span(-.03, .03, -.143, .143, -.121, .123, Mat(PAINT, '#E8DCC0')); k.span(-.1, .1, -.146, -.14, -.07, .02, P.white, skip='f')


@model('Service_Extinguisher', cat='industrial', lods=1)
def ext(k): k.lathe([(.075, 0), (.08, .03), (.08, .36), (.04, .43), (.03, .48), (0, .48)], 9, P.red); k.box((0, .03, .5), (.04, .14, .04), P.dark); k.tube([(0, .06, .48), (.1, .06, .4), (.1, .05, .15)], .014, 5, P.rubber)


@model('Prop_LotLamp', cat='street', lods=3)
def llamp(k):
    if k.far: k.cyl((0, 0, 0), (0, 0, 4.75), .09, .05, 4, P.dark, caps=''); k.box((0, -.72, 4.87), (.3, .62, .09), P.dark); k.face([(-.11, -.48, 4.82), (.11, -.48, 4.82), (.11, -.97, 4.82), (-.11, -.97, 4.82)], P.lamp); return
    k.lathe([(.17, 0), (.17, .1), (.09, .16), (.075, .9), (.05, 4.7), (0, 4.75)], 8 if k.hi else 5, P.dark); k.beam((0, .02, 4.68), (0, -.62, 4.86), .07, .07, P.dark); k.box((0, -.72, 4.87), (.3, .62, .09), P.dark, bevel=.025); k.face([(-.11, -.48, 4.82), (.11, -.48, 4.82), (.11, -.97, 4.82), (-.11, -.97, 4.82)], P.lamp)


@model('Prop_WheelStop', cat='street', lods=1)
def wstop(k): k.prism([(-.8, -.08), (.8, -.08), (.8, .08), (-.8, .08)], 0, .06, P.concrete); k.span(-.78, .78, -.055, .055, .06, .1, P.yellow, bevel=.015); [k.span(x - .12, x + .12, -.057, .057, .062, .101, P.dark, skip='d') for x in (-.45, 0, .45)]
