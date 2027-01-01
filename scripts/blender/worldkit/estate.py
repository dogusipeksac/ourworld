"""The three houses the player can buy, their veranda and garden pool. Body 8.2 x 6.4 m, front door at the middle of +y."""
import math
from wk import *
from buildings import PV, PC, fac, quoins

W, D = 8.2, 6.4
log = Mat(WOOD, '#8C6645'); log_d = Mat(WOOD, '#5E4430'); rub = Mat(STONE, '#A39A88'); rub_l = Mat(STONE, '#C9BEA6'); white = PC('#E9E6DE'); anth = Mat(PMETAL, '#3A3F45')


def base(k, m, h=.5, out=.06):
    if not k.far: k.band(W, D, 0, h, out, m)


@model('Estate_Cabin', cat='building', lods=3, ao=2.0)
def cabin(k):
    """Lake cabin: log walls on a rubble base, gabled tile roof, porch on posts, stone chimney."""
    H = 3.0; fr = Mat(WOOD, '#D8CDB8')
    F = [(-2.5, 1.0, 1.5, 1.35, 'pvc2'), (2.5, 1.0, 1.5, 1.35, 'pvc2')]
    fac(k, 'f', W, D, 0, H, log, F, doors=[(0, 1.25, 2.25, Mat(WOOD, '#4F6B57'), dict(frame=fr))], frame=fr, trim=fr)
    for s in 'lr': fac(k, s, W, D, 0, H, log, [(-1.4, 1.1, 1.2, 1.2, 'pvc2'), (1.4, 1.1, 1.2, 1.2, 'pvc2')], frame=fr, trim=fr)
    fac(k, 'b', W, D, 0, H, log, [(-2.3, 1.1, 1.3, 1.2, 'pvc2'), (2.3, 1.1, 1.3, 1.2, 'pvc2')], doors=[(0, 1.0, 2.15, log_d, dict(frame=fr, glass=False))], frame=fr, trim=fr)
    base(k, rub, .42)
    k.gable(W, D, H, 1.95, .55, P.tile_old, log, soffit=log_d, verge=.5)
    if k.hi:
        # round logs, broken at the openings; notched ends at the corners
        for s, L, gaps in (('f', W, [(-3.4, -1.6), (-.8, .8), (1.6, 3.4)]), ('b', W, [(-3.1, -1.5), (-.7, .7), (1.5, 3.1)]), ('l', D, [(-2.15, -.65), (.65, 2.15)]), ('r', D, [(-2.15, -.65), (.65, 2.15)])):
            with k.side(s, W, D)[0]:
                for i in range(9):
                    z = .58 + i * .28; xs = [-L / 2 - .16]
                    if z < 2.6:
                        for a, b in gaps: xs += [a, b]
                    xs.append(L / 2 + .16)
                    for a, b in zip(xs[::2], xs[1::2]): k.span(a, b, 0, .055, z - .115, z + .115, log.dark(.94 + .05 * (i % 3)), bevel=.04, skip='b')
        for sx in (-1, 1):
            with k.at(sx * (W / 2 + .001), 0, H, -90 * sx): k.span(-.35, .35, 0, .05, .55, 1.15, fr, skip='b'); k.span(-.27, .27, .05, .06, .63, 1.07, log_d, skip='b')
    if not k.far:
        # porch roof on two posts in front of the door, above the veranda that the player can buy
        for x in (-1.6, 1.6): k.beam((x, D / 2 + 1.15, 0), (x, D / 2 + 1.15, 2.55), .14, .14, log_d); k.beam((x, D / 2 + 1.25, 2.55), (x, D / 2, 2.95), .10, .14, log_d)
        k.beam((-1.85, D / 2 + 1.15, 2.58), (1.85, D / 2 + 1.15, 2.58), .14, .16, log_d)
        q = [(1.95, D / 2 + 1.4, 2.62), (-1.95, D / 2 + 1.4, 2.62), (-1.95, D / 2, 3.08), (1.95, D / 2, 3.08)]; k.face(q, P.tile_old, [(1.95, 0), (-1.95, 0), (-1.95, 1.5), (1.95, 1.5)]); k.face([(x, y, z - .07) for x, y, z in q][::-1], log_d)
        k.face([(1.95, D / 2 + 1.4, 2.55), (-1.95, D / 2 + 1.4, 2.55), (-1.95, D / 2 + 1.4, 2.62), (1.95, D / 2 + 1.4, 2.62)], log_d)
        k.span(W / 2, W / 2 + .7, -.55, .55, 0, 3.6, rub, skip='ld'); k.span(W / 2 + .1, W / 2 + .62, -.36, .36, 3.6, 5.6, rub, skip='d'); k.span(W / 2 + .03, W / 2 + .69, -.43, .43, 5.6, 5.72, P.slab)


@model('Estate_Residence', cat='building', lods=3, ao=2.2)
def residence(k):
    """Two-storey modern house: white render, a dark clad frame round the upper storey, floor-high glass, glass balcony, flat roof."""
    H = 5.5; G = 2.85
    fac(k, 'f', W, D, 0, H, white, [(-2.55, .55, 2.2, 1.95, 'pvc2'), (2.55, .55, 2.2, 1.95, 'pvc2'), (-2.3, 3.4, 2.1, 1.75, 'pvc2'), (0, 2.98, 1.7, 2.2, 'pvc2', dict(sill=False)), (2.3, 3.4, 2.1, 1.75, 'pvc2')], doors=[(0, 1.25, 2.3, Mat(WOOD, '#7A5A3E'), dict(frame=anth, canopy=None))], frame=anth)
    for s in 'lr': fac(k, s, W, D, 0, H, white, [(-1.5, .9, 1.3, 1.45, 'pvc2'), (1.5, .9, 1.3, 1.45, 'pvc2'), (-1.5, 3.6, 1.3, 1.45, 'pvc2'), (1.5, 3.6, .8, 1.45, 'pvc1')], frame=anth, extra=lambda k, L: (k.downpipe(-L / 2 + .25, .1, H, mat=anth), k.ac(0, 3.3)) if k.hi else None)
    fac(k, 'b', W, D, 0, H, white, [(-2.4, .9, 1.6, 1.45, 'pvc2'), (2.4, .9, 1.6, 1.45, 'pvc2'), (-2.4, 3.6, 1.6, 1.45, 'pvc2'), (0, 3.9, .7, .9, 'pvc1'), (2.4, 3.6, 1.6, 1.45, 'pvc2')], doors=[(0, 1.05, 2.15, anth, {})], frame=anth)
    base(k, Mat(STONE, '#77746E'), .4, .05)
    with k.side('f', W, D)[0]:
        k.balcony(0, 2.96, 5.6, 1.35, 'glass')
        if not k.far:
            for a, b, c, d in ((-W / 2, -W / 2 + .28, G - .1, H), (W / 2 - .28, W / 2, G - .1, H), (-W / 2 + .28, W / 2 - .28, H - .28, H)): k.span(a, b, 0, .34, c, d, anth, skip='b')
            for s in (-1, 1): k.span(s * 1.12 - .30, s * 1.12 + .30, 0, .05, .12, 2.6, Mat(WOOD, '#8A6748'), skip='bd')
        if k.hi:
            for s in (-1, 1):
                for i in range(6): k.span(s * 1.12 - .28 + i * .1, s * 1.12 - .22 + i * .1, .05, .075, .14, 2.58, Mat(WOOD, '#9B7652'), skip='b')
                k.box((s * 1.0, .12, 2.05), (.10, .12, .26), P.lamp)
            k.box((.95, .03, 1.45), (.14, .05, .22), P.chrome)
    k.flat_roof(W, D, H, P.slab, white, h=.45, cop=anth)
    if not k.far: k.span(1.4, 3.2, -2.0, -.6, H, H + 1.0, white, skip='d'); k.span(1.3, 3.3, -2.1, -.5, H + 1.0, H + 1.1, anth)
    if k.hi:
        for x in (-2.6, -1.3): k.face([(x + .5, -.1, H + .25), (x - .5, -.1, H + .25), (x - .5, -1.3, H + 1.0), (x + .5, -1.3, H + 1.0)][::-1], P.glass); k.beam((x, -1.3, H), (x, -1.3, H + .98), .05, .05, P.galv)


@model('Estate_Villa', cat='building', lods=3, ao=2.2)
def villa(k):
    """Hilltop villa: cut-stone ground floor, cream upper storey with shutters, balcony on stone columns, hipped tile roof."""
    H = 6.0; G = 3.0; cream = PC('#EBE1CB'); sh = Mat(WOOD, '#5B7468'); tr = Mat(STONE, '#D9CFB9'); y1 = D / 2 + 1.5
    fl = [(-2.6, .95, 1.5, 1.55, 'pvc2'), (2.6, .95, 1.5, 1.55, 'pvc2')]; up = [(-2.9, 3.85, 1.15, 1.45, 'pvc2'), (2.9, 3.85, 1.15, 1.45, 'pvc2')]
    def shutters(us, v, w, h):
        if k.far: return
        for u in us:
            for s in (-1, 1):
                a = u + s * (w / 2 + .32); k.span(a - .28, a + .28, .0, .05, v - .02, v + h + .02, sh, skip='b')
                if k.hi: [k.span(a - .22, a + .22, .05, .065, v + .08 + i * .17, v + .18 + i * .17, sh.dark(.85), skip='b') for i in range(int((h - .1) / .17))]
    fac(k, 'f', W, D, 0, G, rub_l, fl, doors=[(0, 1.35, 2.35, Mat(WOOD, '#6A4A33'), dict(leafs=2))], trim=tr)
    fac(k, 'f', W, D, G, H, cream, up + [(0, 3.12, 1.8, 2.2, 'pvc2', dict(sill=False))], trim=tr, extra=lambda k, L: shutters((-2.9, 2.9), 3.85, 1.15, 1.45))
    for s in 'lr':
        fac(k, s, W, D, 0, G, rub_l, [(-1.5, 1.0, 1.1, 1.4, 'pvc2'), (1.5, 1.0, 1.1, 1.4, 'pvc2')], trim=tr)
        fac(k, s, W, D, G, H, cream, [(-1.5, 3.85, 1.05, 1.4, 'pvc2'), (1.5, 3.85, 1.05, 1.4, 'pvc2')], trim=tr, extra=lambda k, L: (shutters((-1.5, 1.5), 3.85, 1.05, 1.4), k.downpipe(-L / 2 + .2, .1, H, mat=Mat(COPPER, '#8A5B3C')) if k.hi else None))
    fac(k, 'b', W, D, 0, G, rub_l, [(-2.4, 1.0, 1.3, 1.4, 'pvc2'), (2.4, 1.0, 1.3, 1.4, 'pvc2')], doors=[(0, 1.05, 2.2, sh, {})], trim=tr)
    fac(k, 'b', W, D, G, H, cream, [(-2.4, 3.85, 1.2, 1.4, 'pvc2'), (0, 4.1, .8, 1.0, 'pvc1'), (2.4, 3.85, 1.2, 1.4, 'pvc2')], trim=tr, extra=lambda k, L: shutters((-2.4, 2.4), 3.85, 1.2, 1.4))
    base(k, rub, .5, .08); k.band(W, D, G - .1, G + .08, .08, tr); k.band(W, D, H - .18, H, .12, tr); quoins(k, W, D, .5, G - .1, tr)
    with k.side('f', W, D)[0]: k.balcony(0, 3.1, 4.2, 1.5, 'iron', slab=tr)
    if not k.far:
        for x in (-1.9, 1.9):
            n = 12 if k.hi else 6
            with k.at(x, y1 - .22, 0): k.lathe([(.21, 0), (.21, .16), (.15, .22), (.14, 1.3), (.125, 2.62), (.17, 2.7), (.20, 2.78), (.20, 2.94), (0, 2.94)], n, tr)
    k.hip(W, D, H, 1.9, .6, P.tile, soffit=P.wood_d); k.chimney(2.2, -1.2, H + .9, 1.4, mat=rub_l)


@model('Estate_Deck', cat='street', lods=3, ao=.6)
def deck(k):
    """Veranda 6.8 x 2.6 m, 20 cm high, with two lantern posts at its front corners."""
    bd = Mat(WOOD, '#8F7355'); k.span(-3.4, 3.4, -1.3, 1.3, 0, .17, bd.dark(.55), skip='d' if k.far else 'dt')
    if k.far: k.face([(-3.4, -1.3, .2), (3.4, -1.3, .2), (3.4, 1.3, .2), (-3.4, 1.3, .2)], bd)
    else:
        n = 18 if k.hi else 6; s = 2.6 / n
        for i in range(n): k.span(-3.42, 3.42, -1.3 + i * s + .006, -1.3 + (i + 1) * s - .006, .165, .2, bd.dark(.93 + .05 * (i * 7 % 3)), skip='d')
    for x in (-3.0, 3.0):
        with k.at(x, .8, .2):
            k.beam((0, 0, 0), (0, 0, 1.06), .09, .09, anth, caps=False)
            if k.far: k.span(-.12, .12, -.12, .12, 1.06, 1.46, P.lamp); continue
            k.span(-.13, .13, -.13, .13, 1.06, 1.10, anth); k.span(-.095, .095, -.095, .095, 1.10, 1.40, P.lamp, skip='dt'); k.lathe([(.20, 1.40), (.17, 1.43), (.04, 1.54), (0, 1.58)], 4, anth, start=math.pi / 4, smooth=False)
            if k.hi: [k.beam((a * .11, b * .11, 1.10), (a * .11, b * .11, 1.41), .022, .022, anth, caps=False) for a in (-1, 1) for b in (-1, 1)]


@model('Estate_PoolRim', cat='street', lods=2, ao=.5)
def rim(k):
    """Raised garden pool 3.8 x 4.8 m, water opening 3.2 x 4.2; the water itself is a separate surface at 30 cm."""
    st = Mat(STONE, '#CFC6B2'); ti = Mat(PAINT, '#5E98A3'); a, b = 1.9, 2.4
    for q in ((-a, a, b - .3, b), (-a, a, -b, -b + .3), (-a, -a + .3, -b + .3, b - .3), (a - .3, a, -b + .3, b - .3)): k.span(*q, 0, .30, rub, skip='dt')
    for q in ((-a - .05, a + .05, b - .32, b + .05), (-a - .05, a + .05, -b - .05, -b + .32), (-a - .05, -a + .32, -b + .32, b - .32), (a - .32, a + .05, -b + .32, b - .32)): k.span(*q, .30, .37, st, bevel=.02 if k.hi else 0, skip='d')
    k.face([(-1.6, -2.1, .03), (1.6, -2.1, .03), (1.6, 2.1, .03), (-1.6, 2.1, .03)], ti)
    if k.hi:
        for x in (1.05, 1.5): k.tube([(x, -2.35, .36), (x, -2.35, .78), (x, -2.15, .92), (x, -1.9, .78), (x, -1.85, .1)], .022, 6, P.chrome)
