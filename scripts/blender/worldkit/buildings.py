"""Hamidiye avenue buildings: same footprint, height, entrance and front axis as the FBX they replace."""
import math
from wk import *

PV = lambda c, t=0: Mat(PLASTER, c, t)
PC = lambda c, t=0: Mat(PAINT, c, t)


def fac(k, side, w, d, z0, z1, mat, wins=(), cx=0, cy=0, doors=(), extra=None, frame=None, trim=None, sill=True):
    """One facade: wins = (u, v, w, h, style[, kwargs]); doors = (u, w, h, mat[, kwargs]); extra(k, L) runs in the facade frame."""
    ctx, L = k.side(side, w, d, cx, cy)
    with ctx:
        holes = [k.hole(*q[:4]) for q in wins] + [k.hole(q[0], (q[4] if len(q) > 4 else {}).get('v', 0), q[1], q[2]) for q in doors]
        k.wall(-L / 2, L / 2, z0, z1, mat, holes)
        for q in wins:
            kw = dict(frame=frame, trim=trim, sill=sill); kw.update(q[5] if len(q) > 5 else {}); k.window(q[0], q[1], q[2], q[3], q[4], **kw)
        for q in doors: k.door(q[0], q[1], q[2], q[3], **(q[4] if len(q) > 4 else {}))
        if extra: extra(k, L)


def grid(us, vs, w, h, style='pvc2', **kw): return [(u, v, w, h, style, kw) for v in vs for u in us]


def quoins(k, w, d, z0, z1, mat, cx=0, cy=0, step=.62):
    if not k.hi: return
    n = int((z1 - z0) / step)
    for sx in (-1, 1):
        for i in range(n):
            a = .42 if i % 2 else .28
            k.box((cx + sx * (w / 2 - a / 2 + .03), cy + d / 2 + .02, z0 + step * (i + .5)), (a, .08, step - .06), mat, skip='bdt' if i else 'bd')


@model('Hamidiye_FatihCommercialBlock', lods=3)
def fatih(k):
    w, d, g, top = 14.4, 9.6, 3.45, 13.45; f = (top - g) / 3
    peach, cream, trim = PV('#D8B8A2', 1), PV('#EDE3CE'), PC('#F3ECDD'); fl = [g + i * f for i in range(3)]
    if k.far:
        k.span(-w / 2, w / 2, -d / 2, d / 2, 0, g, P.stone, skip='td')
        k.span(-w / 2, w / 2, -d / 2, d / 2, g, top, peach, skip='td')
        k.span(-w / 2, -w / 2 + 4.8, d / 2 - .1, d / 2 + .5, g, top, cream, skip='b')
        k.hip(w, d, top, 2.65, .5, P.tile, soffit=PC('#E8DDC8'), fascia=.2)
        k.chimney(3.9, -1.6, top + 1.2, 1.9)
        return
    # ground floor: three shops between stone piers
    with k.side('f', w, d)[0]:
        for i, (s, a) in enumerate(((Mat(PMETAL, '#1F4F86'), Mat(FABRIC, '#27609B')), (Mat(PMETAL, '#8C6A1E'), Mat(FABRIC, '#D49A2C')), (Mat(PMETAL, '#8E2A22'), Mat(FABRIC, '#B8362B')))):
            k.shopfront((i - 1) * 4.55, 4.15, g - .12, s, a, base=P.stone, door_at=(.75, .5, .25)[i])
        for x in (-6.975, -2.275, 2.275, 6.975): k.span(x - .235, x + .235, -.3, .12, 0, g - .1, P.stone, bevel=.03, skip='b' if 1 else '')
        k.wall(-w / 2, w / 2, g - .12, g, trim)
        # upper floors, with the cream bay cantilevered over the pavement
        bay = [(-6.1, -2.55)]
        wl = [(u, z + .95, 1.35, 1.5, 'pvc2') for z in fl for u in (.1, 6.0)] + [(3.05, z + .12, 1.7, 2.35, 'pvc2t', dict(sill=False)) for z in fl]
        k.wall(-2.4, w / 2, g, top, peach, [k.hole(*q[:4]) for q in wl])
        for q in wl: k.window(*q[:5], trim=trim, **(q[5] if len(q) > 5 else {}))
        for z in fl: k.balcony(3.05, z + .08, 3.7, 1.1, 'iron')
    bw = 4.8; bx = 4.8  # facade x runs with world x on the front side
    with k.at(-w / 2 + bw / 2, d / 2 - .4, 0):
        bd = 1.8
        for side in ('f', 'l', 'r'):
            ctx, L = k.side(side, bw, bd)
            with ctx:
                ws = [(u, z + .85, 1.25, 1.65, 'pvc2t') for z in fl for u in ((-1.35, 1.35) if side == 'f' else ())]
                k.wall(-L / 2, L / 2, g + .02, top, cream, [k.hole(*q[:4]) for q in ws])
                for q in ws: k.window(*q, trim=trim)
                if side == 'f' and k.hi:
                    for z in fl: k.span(-2.0, 2.0, 0, .05, z + .28, z + .68, PV('#DDBFA9'), skip='b')
        k.face([(-bw / 2, -bd / 2, g + .02), (-bw / 2, bd / 2, g + .02), (bw / 2, bd / 2, g + .02), (bw / 2, -bd / 2, g + .02)], cream.dark(.8))
        if k.hi:
            for x in (-1.9, 0, 1.9): k.prism([(x - .12, .5), (x + .12, .5), (x + .12, .9), (x - .12, .9)], g - .35, g + .02, trim)
        k.span(-bw / 2 - .1, bw / 2 + .1, -.2, bd / 2 + .1, top - .02, top + .1, trim)
    side = grid((-3.35, 3.35), [z + .95 for z in fl], 1.25, 1.45, 'pvc2')
    for s in 'lr':
        fac(k, s, w, d, .7, top, peach, side, trim=None, extra=lambda k, L: (k.downpipe(-L / 2 + .35, .1, top), k.ac(1.65 if s == 'l' else -1.65, 1.95)))
    back = [(u, z + .95, 1.3, 1.4, 'pvc2') for z in fl for u in (-5.6, 5.6)] + [(u, z + .15, 1.5, 2.3, 'pvc2t', dict(sill=False)) for z in fl for u in (-2.6, 2.6)] + [(0, z - .55, .9, 1.2, 'pvc1') for z in fl]
    def be(k, L):
        for z in fl:
            for u in (-2.6, 2.6): k.balcony(u, z + .1, 2.5, 1.0, 'solid', body=trim)
        k.downpipe(L / 2 - .3, .1, top); k.downpipe(-L / 2 + .3, .1, top)
    fac(k, 'b', w, d, .7, top, peach, back, doors=[(0, 1.3, 2.3, P.green, dict(canopy=P.slab))] if 0 else (), extra=be)
    k.band(w, d, 0, .7, .07, P.stone); k.band(w, d, g - .08, g + .10, .10, trim) if 0 else None
    for s in 'lrb':
        with k.side(s, w, d)[0] as _:
            L = d if s in 'lr' else w
            for z in fl: k.span(-L / 2, L / 2, 0, .07, z - .08, z + .10, trim, skip='b')
    k.band(w, d, top - .28, top, .16, trim)
    k.hip(w, d, top, 2.65, .5, P.tile, soffit=PC('#E8DDC8'), fascia=.2); k.chimney(3.9, -1.6, top + 1.2, 1.9); k.chimney(-2.8, 1.5, top + 1.3, 1.7, .5)
    if k.hi: k.box((0.6, -2.6, top + 1.7), (1.0, 1.1, .1), P.dark)


@model('Hamidiye_AziziyeShopBlock', lods=3)
def aziziye(k):
    w, d, g, top = 13.5, 9.1, 3.95, 12.35; f = (top - g) / 3; fl = [g + i * f for i in range(3)]
    wall, red, trim = PV('#E9E2D2', 1), PV('#A8604E', 2), PC('#F4F0E6')
    if k.far:
        k.span(-w / 2, w / 2, -d / 2, d / 2, 0, g, wall.dark(.92), skip='td')
        k.span(-w / 2, w / 2, -d / 2, d / 2, g, top, wall, skip='td')
        for z in fl: k.span(-w / 2 - .04, w / 2 + .04, d / 2, d / 2 + .12, z + .1, z + .78, red, skip='b')
        k.hip(w, d, top, 2.05, .5, P.tile_old, fascia=.2)
        return
    with k.side('f', w, d)[0]:
        k.shopfront(3.1, 6.6, g - .1, Mat(PMETAL, '#1E5A9A'), None, frame=P.blue, base=P.blue, door_at=.5, sign_h=.8)
        k.shopfront(-3.45, 6.0, g - .1, Mat(PMETAL, '#2B2F33'), Mat(FABRIC, '#2F6B4A'), door_at=.2, sign_h=.8)
        for x in (-6.6, -.3, 6.6): k.span(x - .16, x + .16, -.3, .16, 0, g - .1, wall.dark(.92), bevel=.03, skip='b')
        k.wall(-w / 2, w / 2, g - .1, g, trim)
        us = (-4.35, 0, 4.35); ws = [(u, z + .95, 3.25, 1.45, 'pvc3') for z in fl for u in us]
        k.wall(-w / 2, w / 2, g, top, wall, [k.hole(*q[:4]) for q in ws])
        for q in ws: k.window(*q)
        for z in fl:   # continuous terracotta spandrels and thin fins give the horizontal 70s look
            k.span(-w / 2 - .02, w / 2 + .02, 0, .14, z + .10, z + .78, red, skip='b'); k.span(-w / 2 - .05, w / 2 + .05, 0, .24, z + .78, z + .88, trim, skip='b')
        if k.hi:
            for u in (-2.17, 2.17, -6.45, 6.45): k.span(u - .11, u + .11, 0, .26, g, top, trim, skip='bd')
    for s in 'lr':
        fac(k, s, w, d, .6, top, wall, grid((-3.2, 3.2), [z + .95 for z in fl], 1.3, 1.45), extra=lambda k, L: (k.downpipe(L / 2 - .3, .1, top), k.ac(2.0, 1.9)))
    def be(k, L):
        for z in fl:
            k.balcony(0, z + .1, 4.6, 1.05, 'mixed', body=red)
        k.downpipe(-L / 2 + .3, .1, top)
    fac(k, 'b', w, d, .6, top, wall, [(u, z + .95, 1.5, 1.4, 'pvc2') for z in fl for u in (-5.0, 5.0)] + [(u, z + .15, 1.4, 2.25, 'pvc2t', dict(sill=False)) for z in fl for u in (-1.3, 1.3)] + [(-3.2, 1.3, 1.2, 1.0, 'pvc2')], doors=[(3.4, 1.1, 2.25, P.dark)], extra=be)
    k.band(w, d, 0, .6, .06, P.plinth)
    for s in 'lrb':
        ctx, L = k.side(s, w, d)
        with ctx:
            for z in fl: k.span(-L / 2, L / 2, 0, .05, z - .02, z + .12, red, skip='b')
    k.band(w, d, top - .2, top, .18, trim)
    k.hip(w, d, top, 2.05, .5, P.tile_old, fascia=.2); k.chimney(-3.2, -1.2, top + .9, 1.5)
    if k.hi:
        for x in (2.2, 3.6): k.box((x, 1.9, top + 1.25), (.9, 1.0, .08), P.dark)


@model('Hamidiye_EyyubiBufeBlock', lods=3)
def eyyubi(k):
    w, d, g, top = 13.4, 7.7, 3.2, 6.05
    wall, trim = PV('#E6DECD', 1), PC('#F2ECDF'); brick = P.brick
    if k.far:
        k.span(-w / 2, w / 2, -d / 2, d / 2, 0, top, wall, skip='td')
        k.span(-2.7, 1.5, d / 2, d / 2 + .12, g, top, brick, skip='b')
        k.hip(w, d, top, 1.95, .45, P.tile, fascia=.18)
        k.span(w / 2, 12.2, 3.36, 3.6, 0, 1.6, wall.dark(.95), skip='d')
        return
    with k.side('f', w, d)[0]:
        # kiosk on one side, roller shutter workshop next to it
        k.shopfront(-.6, 4.0, g - .05, P.red, Mat(FABRIC, '#B8362B'), door_at=.78, base=brick, sign_h=.6)
        k.shutter(-4.75, 3.3, 2.75, Mat(PMETAL, '#8FAFC2'))
        gw = [(4.6, 1.0, 1.7, 1.35, 'pvc2')]
        k.wall(1.4, w / 2, .5, g, wall, [k.hole(*q[:4]) for q in gw]); [k.window(*q, trim=trim) for q in gw]
        k.wall(-w / 2, -2.6, 0, g, wall, [(-6.4, -3.1, 0, 2.75)]); k.wall(-2.6, 1.4, g - .05, g, wall)
        up = [(-4.7, g + .75, 1.55, 1.5, 'pvc2'), (-.6, g + .75, 1.7, 1.5, 'pvc2t'), (4.6, g + .75, 1.7, 1.5, 'pvc2')]
        k.wall(-w / 2, -2.7, g, top, wall, [k.hole(*up[0][:4])]); k.wall(1.5, w / 2, g, top, wall, [k.hole(*up[2][:4])])
        with k.at(0, .12, 0): k.wall(-2.7, 1.5, g, top, brick, [k.hole(*up[1][:4])]); k.window(*up[1], trim=trim)
        for x in (-2.7, 1.5): k.span(x - .08, x + .08, 0, .22, g, top, trim, skip='bd')
        [k.window(*q, trim=trim) for q in (up[0], up[2])]
        k.span(-w / 2 - .03, w / 2 + .03, 0, .16, g - .06, g + .1, trim, skip='b')
        k.ac(2.6, g + .2)
    for s in 'lr': fac(k, s, w, d, .5, top, wall, [(-1.9, g + .75, 1.3, 1.45, 'pvc2'), (1.9, g + .75, 1.3, 1.45, 'pvc2')] + ([(0, 1.05, 1.2, 1.2, 'pvc2')] if s == 'l' else []), extra=lambda k, L: k.downpipe(-L / 2 + .3, .1, top))
    fac(k, 'b', w, d, .5, top, wall, grid((-4.4, -.4), [g + .75], 1.5, 1.45) + [(3.6, g + .1, 1.6, 2.25, 'pvc2t', dict(sill=False)), (-4.4, 1.05, 1.5, 1.3, 'pvc2')], doors=[(1.0, 1.05, 2.2, P.green, dict(canopy=P.slab))], extra=lambda k, L: k.balcony(3.6, g + .06, 2.9, 1.1, 'iron'))
    k.band(w, d, 0, .5, .06, P.plinth); k.band(w, d, top - .18, top, .14, trim)
    k.hip(w, d, top, 1.95, .45, P.tile, fascia=.18); k.chimney(1.8, -1.2, top + .8, 1.5)
    # garden wall with the blue iron gate
    for a, b in ((w / 2, 6.92), (8.7, 12.2)):
        if b - a < .1: continue
        k.span(a, b, 3.36, 3.6, 0, 1.55, wall.dark(.95), skip='d'); k.span(a - .02, b + .04, 3.3, 3.66, 1.55, 1.66, P.slab)
    for x in (6.95, 8.68, 12.05): k.span(x - .17, x + .17, 3.3, 3.66, 0, 1.95, trim, bevel=.03, skip='d'); k.box((x, 3.48, 2.0), (.44, .46, .10), P.slab)
    with k.at(0, 3.48, 0):
        k.rail_run([(7.12, 0), (7.82, 0)], .05, 1.7, P.blue); k.rail_run([(7.86, 0), (8.5, 0)], .05, 1.7, P.blue)
        if k.hi: k.face([(8.5, .02, .15), (7.12, .02, .15), (7.12, .02, .7), (8.5, .02, .7)], P.blue); k.face([(7.12, -.02, .15), (8.5, -.02, .15), (8.5, -.02, .7), (7.12, -.02, .7)], P.blue)


@model('Hamidiye_MursitTrafoAndGreyApt', lods=3)
def mursit(k):
    cx, w, d, top = 3.6, 10.4, 8.6, 9.35; f = 3.0; fl = [.45 + i * f for i in range(3)]
    wall, dark, trim = PV('#B4BABC', 1), PV('#6F7E88'), PC('#EEF0EE')
    if k.far:
        k.span(cx - w / 2, cx + w / 2, -d / 2, d / 2, 0, top, wall, skip='td')
        k.span(cx - 1.2, cx + 1.2, d / 2, d / 2 + .16, .45, top, dark, skip='b')
        k.hip(w, d, top, 1.45, .4, P.slate, cx=cx, fascia=.18)
        k.span(-7.95, -3.65, -2.05, 2.05, 0, 4.05, PV('#D8D3C4'), skip='d')
        k.gable(4.3, 4.1, 4.05, .75, .35, P.slate, PV('#D8D3C4'), cx=-5.8)
        return
    us = (-3.45, 0, 3.45)
    def fe(k, L):
        k.span(-1.15, 1.15, 0, .10, 3.2, top - .25, dark, skip='b')
        for z in fl[1:]: k.span(-L / 2, L / 2, 0, .06, z - .16, z + .02, trim, skip='b')
    wins = [(u, z + .85, 1.65, 1.5, 'pvc2') for z in fl for u in us if not (z == fl[0] and u == 0)]
    ctx, L = k.side('f', w, d, cx)
    with ctx:
        cw = [q for q in wins if q[0] == 0]; ow = [q for q in wins if q[0]]
        k.wall(-L / 2, -1.2, .45, top, wall, [k.hole(*q[:4]) for q in ow]); k.wall(1.2, L / 2, .45, top, wall, [k.hole(*q[:4]) for q in ow])
        with k.at(0, .16, 0):
            k.wall(-1.2, 1.2, .45, top, dark, [k.hole(*q[:4]) for q in cw] + [k.hole(0, .45, 1.5, 2.3)]); [k.window(*q, trim=trim) for q in cw]
            k.door(0, 1.5, 2.3, P.dark, v=.45, leafs=2, step=False)
        for sx in (-1, 1): k.face([(sx * 1.2, .16, .45), (sx * 1.2, 0, .45), (sx * 1.2, 0, top), (sx * 1.2, .16, top)][::-sx], dark)
        [k.window(*q, trim=trim) for q in ow]
        for z in fl[1:]:
            for a, b in ((-L / 2, -1.2), (1.2, L / 2)): k.span(a, b, 0, .07, z - .16, z + .02, trim, skip='b')
        k.span(-1.4, 1.4, 0, 1.25, 2.95, 3.08, P.slab, bevel=.03); [k.span(-1.3 - .15 * i, 1.3 + .15 * i, 0, 1.0 + .3 * i, .30 - .15 * i, .45 - .15 * i, P.slab, skip='bd') for i in range(3)]
    for s in 'lr': fac(k, s, w, d, .45, top, wall, grid((-2.5, 2.5), [z + .85 for z in fl], 1.3, 1.45), cx=cx, trim=None, extra=lambda k, L: (k.downpipe(L / 2 - .3, .1, top), [k.span(-L / 2, L / 2, 0, .06, z - .16, z + .02, trim, skip='b') for z in fl[1:]]))
    fac(k, 'b', w, d, .45, top, wall, grid((-3.4, 3.4), [z + .85 for z in fl], 1.5, 1.45) + [(0, z + .1, 1.5, 2.25, 'pvc2t', dict(sill=False)) for z in fl[1:]], cx=cx, doors=[(0, 1.1, 2.1, P.dark, dict(v=.45, step=False))], extra=lambda k, L: [k.balcony(0, z + .05, 3.0, 1.1, 'iron') for z in fl[2:]])
    k.band(w, d, 0, .45, .07, P.plinth, cx); k.band(w, d, top - .22, top, .2, trim, cx)
    k.hip(w, d, top, 1.45, .4, P.slate, cx=cx, fascia=.18); k.chimney(cx + 2.2, -1.2, top + .5, 1.3, mat=P.concrete)
    # transformer kiosk: louvred steel doors, hazard plate, insulators
    x0, x1 = -7.95, -3.65; y = 2.05; xc = (x0 + x1) / 2; kz = 1.1; kt = 4.05; kw = x1 - x0; kd = 4.1
    k.span(x0 - .5, x1 + .5, -2.55, 2.55, 0, kz - .35, P.concrete, bevel=.04, skip='d'); k.span(x0 - .25, x1 + .25, -2.3, 2.3, kz - .35, kz, P.slab, skip='d')
    for i in range(3): k.span(xc - 1.2, xc + 1.2, 2.5, 3.3 - .27 * i, .25 * i, .25 * (i + 1), P.slab, skip='db')
    kwall = PV('#D8D3C4'); k.span(x0, x1, -y, y, kz, kt, kwall, skip='td')
    with k.side('f', kw, kd, xc)[0]:
        for sx in (-1, 1):
            k.span(sx * .82 - .78, sx * .82 + .78, 0, .06, kz + .05, kz + 2.3, P.green, skip='b')
            if k.hi:
                for i in range(6): k.face([(sx * .82 + .6, .12, kz + 1.45 + i * .11), (sx * .82 - .6, .12, kz + 1.45 + i * .11), (sx * .82 - .6, .065, kz + 1.54 + i * .11), (sx * .82 + .6, .065, kz + 1.54 + i * .11)], P.green.dark(.7))
        k.face([(.22, .075, kz + .95), (-.22, .075, kz + .95), (0, .075, kz + 1.32)], P.yellow); k.face([(1.05, .075, kz + .9), (.62, .075, kz + .9), (.62, .075, kz + 1.2), (1.05, .075, kz + 1.2)], P.pvc)
    k.gable(kw, kd, kt, .75, .35, P.slate, kwall, cx=xc, soffit=P.white, verge=.35)
    if k.hi:
        for x in (-6.8, -5.8, -4.8): k.lathe_at(x, -1.1, kt + .75, [(.06, 0), (.13, .08), (.06, .16), (.13, .24), (.06, .32), (.04, .5), (0, .5)], 8, P.wood_d)


@model('Hamidiye_PetrolYoluBrandaBlock', lods=3)
def petrol(k):
    w, d, g, top = 11.3, 9.3, 3.65, 12.6; f = (top - g) / 3; fl = [g + i * f for i in range(3)]
    wall, trim, acc = PV('#C9C2B2', 1), PC('#EDE9DF'), PV('#8E6D55', 2)
    if k.far:
        k.span(-w / 2, w / 2, -d / 2, d / 2, 0, top, wall, skip='td')
        k.span(-4.35, 5.05, d / 2, d / 2 + 1.0, g - .9, g - .1, Mat(FABRIC, '#D9792E'))
        k.hip(w, d, top, 1.75, .35, P.slate, fascia=.2)
        return
    with k.side('f', w, d)[0]:
        k.shopfront(.35, 9.4, g - .1, Mat(PMETAL, '#C4672A'), Mat(FABRIC, '#D9792E'), door_at=.5, sign_h=.75, awn_d=1.15, v=.0, plinth=.75)
        for x in (-5.35, 5.35): k.span(x - .3, x + .3, -.3, .14, 0, g - .1, P.stone, bevel=.03, skip='b')
        k.wall(-w / 2, w / 2, g - .1, g, trim)
        # wide glazed stair-side bay framed in brown brick panels, ordinary rooms beside it
        big = [(2.05, z + .75, 4.2, 1.75, 'pvc3t', dict(frame=P.dark)) for z in fl]; sm = [(-3.55, z + .95, 1.7, 1.5, 'pvc2') for z in fl]
        k.wall(-w / 2, w / 2, g, top, wall, [k.hole(*q[:4]) for q in big + sm]); [k.window(*q[:5], frame=q[5]['frame'], sill=False) for q in big]; [k.window(*q, trim=trim) for q in sm]
        for z in fl:
            k.span(-.2, 4.3, 0, .1, z + .12, z + .70, acc, skip='b')
            k.span(-.3, 4.4, 0, .22, z + 2.52, z + 2.64, trim, skip='b')
        for x in (-.28, 4.38): k.span(x - .1, x + .1, 0, .22, g, top - .2, trim, skip='bd')
        k.ac(-5.0, g + f + .7); k.ac(-5.0, g + 2 * f + .7)
        for i in range(3): k.span(-5.6 + .1 * i, 5.6 - .1 * i, .1, 1.5 - .45 * i, .15 * i, .15 * (i + 1), P.slab, skip='bd')
    for s in 'lr': fac(k, s, w, d, .6, top, wall, grid((-3.3, 3.3), [z + .95 for z in fl], 1.25, 1.45), extra=lambda k, L: (k.downpipe(-L / 2 + .3, .1, top), [k.span(-L / 2, L / 2, 0, .05, z - .08, z + .1, trim, skip='b') for z in fl]))
    fac(k, 'b', w, d, .6, top, wall, grid((-4.2, 4.2), [z + .95 for z in fl], 1.5, 1.45) + [(0, z + .12, 1.8, 2.3, 'pvc2t', dict(sill=False)) for z in fl], doors=[(2.4, 1.2, 2.25, P.dark)], extra=lambda k, L: [k.balcony(0, z + .08, 3.6, 1.1, 'mixed', body=acc) for z in fl])
    k.band(w, d, 0, .6, .07, P.stone); k.band(w, d, top - .25, top, .2, trim)
    k.hip(w, d, top, 1.75, .35, P.slate, fascia=.2)
    k.span(-1.2, 1.2, -1.9, .3, top + .8, top + 2.45, wall.dark(.92), skip='d'); k.span(-1.4, 1.4, -2.1, .5, top + 2.45, top + 2.6, P.slab)


@model('Hamidiye_SeyyidKutupApt', lods=3)
def seyyid(k):
    w, d, b0, top = 12.6, 9.2, 1.55, 10.55; f = 3.0; fl = [b0 + i * f for i in range(3)]
    wall, trim, base = PV('#DCCDA6', 1), PC('#F3EEDF'), P.stone
    if k.far:
        k.span(-w / 2, w / 2, -d / 2, d / 2, 0, b0, base, skip='td')
        k.span(-w / 2, w / 2, -d / 2, d / 2, b0, top, wall, skip='td')
        k.hip(w, d, top, 2.05, .4, P.tile_old, fascia=.2)
        return
    us = (-4.75, -1.95, 1.95, 4.75)
    with k.side('f', w, d)[0]:
        bs = [(u, .45, 1.5, .75, 'pvc2', dict(sill=False)) for u in (-4.75, -2.3, 2.3, 4.75)]
        k.wall(-w / 2, w / 2, 0, b0, base, [k.hole(*q[:4]) for q in bs] + [k.hole(0, .3, 1.7, 1.3)]); [k.window(*q[:5], sill=False) for q in bs]
        if k.hi:
            for q in bs:
                for i in range(6): x = q[0] - .62 + i * .25; k.face([(x + .015, .02, .42), (x - .015, .02, .42), (x - .015, .02, 1.2), (x + .015, .02, 1.2)], P.iron)
        ws = [(u, z + .8, 1.35, 1.6, 'pvc2t') for z in fl for u in us] + [(0, z + .7, 1.1, 1.7, 'pvc1') for z in fl[1:]]
        k.wall(-w / 2, w / 2, b0, top, wall, [k.hole(*q[:4]) for q in ws] + [k.hole(0, b0, 1.7, 1.15)]); [k.window(*q, trim=trim) for q in ws]
        k.door(0, 1.7, 2.4, P.wood_d, v=.3, leafs=2, step=False); k.span(-1.25, 1.25, 0, 1.3, 2.82, 2.96, trim, bevel=.03)
        for sx in (-1, 1): k.span(sx * 1.05 - .14, sx * 1.05 + .14, 0, .16, 0, 2.82, trim, skip='bd')
        for i in range(2): k.span(-1.4, 1.4, 0, 1.15 - .4 * i, .15 * i, .15 * (i + 1), P.slab, skip='bd')
        for z in fl[1:]: k.span(-w / 2, w / 2, 0, .09, z - .10, z + .08, trim, skip='b')
        if k.hi:
            for u in us:
                for z in fl: k.span(u - .72, u + .72, 0, .035, z + .28, z + .62, wall.dark(.86), skip='bd')
    for s in 'lr': fac(k, s, w, d, b0, top, wall, grid((-3.2, 3.2), [z + .8 for z in fl], 1.25, 1.55), trim=None, extra=lambda k, L: (k.downpipe(L / 2 - .3, .1, top), k.wall(-L / 2, L / 2, 0, b0, base), [k.span(-L / 2, L / 2, 0, .07, z - .1, z + .08, trim, skip='b') for z in fl[1:]]))
    def be(k, L):
        k.wall(-L / 2, L / 2, 0, b0, base)
        for z in fl:
            for u in (-3.0, 3.0): k.balcony(u, z + .06, 2.9, 1.1, 'solid' if z == fl[0] else 'iron', body=wall)
    fac(k, 'b', w, d, b0, top, wall, [(u, z + .1, 1.6, 2.3, 'pvc2t', dict(sill=False)) for z in fl for u in (-3.0, 3.0)] + [(u, z + .85, 1.0, 1.3, 'pvc1') for z in fl for u in (-5.3, 0, 5.3)], extra=be)
    quoins(k, w, d, b0 + .1, top - .4, trim)
    k.band(w, d, b0 - .1, b0 + .1, .10, trim) if 0 else None
    for s in 'flrb':
        ctx, L = k.side(s, w, d)
        with ctx:
            if s != 'f': k.span(-L / 2 - .08, L / 2 + .08, 0, .10, b0 - .1, b0 + .08, trim, skip='b')
            else: [k.span(a, b, 0, .10, b0 - .1, b0 + .08, trim, skip='b') for a, b in ((-L / 2 - .08, -1.2), (1.2, L / 2 + .08))]
    k.band(w, d, top - .32, top, .22, trim); k.hip(w, d, top, 2.05, .4, P.tile_old, fascia=.2); k.chimney(-3.0, .9, top + .9, 1.4)


@model('Hamidiye_ZubeydeBlueHouse', lods=3)
def zubeyde(k):
    w, d, top = 9.5, 8.7, 9.2; f = 3.05; fl = [.05 + i * f for i in range(3)]
    wall, wood, trim = PV('#A9C0C8', 1), Mat(WOOD, '#8A5A34', 0), PC('#F1EEE4')
    if k.far:
        k.span(-w / 2, w / 2, -d / 2, d / 2, 0, top, wall, skip='td')
        k.span(-3.6, 3.6, d / 2, d / 2 + .85, fl[1], top - .3, wood, skip='b')
        k.hip(w, d, top, 2.2, .75, P.tile, soffit=P.wood, fascia=.16)
        return
    with k.side('f', w, d)[0]:
        gw = [(2.55, 1.05, 2.2, 1.45, 'pvc2', dict(frame=P.wood))]; gw2 = [(-3.0, 1.05, 1.5, 1.45, 'pvc2', dict(frame=P.wood))]
        k.wall(-w / 2, w / 2, .5, fl[1], wall, [k.hole(*q[:4]) for q in gw + gw2] + [(-1.35, .15, .5, 2.5)]); [k.window(*q[:5], frame=P.wood, trim=trim) for q in gw + gw2]
        k.door(-.6, 1.5, 2.45, P.wood_d, v=.06, leafs=1, canopy=P.wood); k.wall(-w / 2, w / 2, fl[1], top, wall)
        # timber oriel (cumba) over two floors, carried on brackets
        with k.at(0, 0, 0):
            cw, cd, z0, z1 = 7.2, .85, fl[1] + .02, top - .35
            for zz, n in ((fl[1] + .1, 5), (fl[2] + .1, 5)):
                h0, h1 = zz + .78, zz + 2.35
                with k.at(0, cd, 0):
                    ws = [((i - (n - 1) / 2) * (cw / n), h0, cw / n - .28, h1 - h0, 'pvc1t') for i in range(n)]
                    k.wall(-cw / 2, cw / 2, zz - .1, zz + 2.95, wood if zz > fl[2] else trim, [k.hole(*q[:4]) for q in ws]); [k.window(*q, frame=trim if zz > fl[2] else P.wood, recess=.1, sill=False) for q in ws]
                    if k.hi:
                        for q in ws: k.span(q[0] - q[2] / 2 + .05, q[0] + q[2] / 2 - .05, 0, .03, zz + .1, h0 - .12, (wood if zz > fl[2] else trim).dark(.86), skip='bd')
                    k.span(-cw / 2 - .04, cw / 2 + .04, 0, .09, h0 - .1, h0, trim if zz > fl[2] else P.wood, skip='b')
                for sx in (-1, 1):
                    m = wood if zz > fl[2] else trim
                    with k.at(sx * cw / 2, cd / 2, 0, -90 * sx): k.wall(-cd / 2, cd / 2, zz - .1, zz + 2.95, m, [k.hole(0, h0, .5, h1 - h0)]); k.window(0, h0, .5, h1 - h0, 'pvc1t', frame=trim if zz > fl[2] else P.wood, recess=.1, sill=False)
            k.face([(-cw / 2, 0, z0 - .02), (-cw / 2, cd, z0 - .02), (cw / 2, cd, z0 - .02), (cw / 2, 0, z0 - .02)], P.wood_d)
            k.span(-cw / 2 - .1, cw / 2 + .1, 0, cd + .1, fl[2] - .1, fl[2] + .04, P.wood_d, skip='b')
            for x in (-3.3, -1.75, 1.0, 3.3): k.beam((x, .02, z0 - .85), (x, cd - .08, z0 - .06), .14, .16, P.wood_d, caps=False)
    side = grid((-2.4, 2.4), [fl[1] + .95, fl[2] + .95], 1.15, 1.45)
    for s in 'lr': fac(k, s, w, d, .5, top, wall, side + [(2.4, 1.1, 1.15, 1.3, 'pvc2')], trim=trim, extra=lambda k, L: k.downpipe(-L / 2 + .25, .1, top))
    fac(k, 'b', w, d, .5, top, wall, grid((-3.1, 0, 3.1), [z + .95 for z in fl[1:]], 1.2, 1.45) + [(3.1, 1.1, 1.2, 1.3, 'pvc2')], doors=[(-1.2, 1.05, 2.2, P.wood_d, dict(canopy=P.wood))], trim=trim)
    k.band(w, d, 0, .5, .06, P.stone)
    k.hip(w, d, top, 2.2, .75, P.tile, soffit=P.wood, fascia=.16); k.chimney(-2.0, -1.2, top + 1.0, 1.7)


@model('Hamidiye_FatihSaatKulesi', cat='landmark', lods=3)
def saat(k):
    st, tr, dk = Mat(STONE, '#D8CDB5'), Mat(STONE, '#EFE8D8'), Mat(STONE, '#B4A68A')
    if k.far:
        k.lathe([(3.3, 0), (2.6, .51), (0, .51)], 8, dk, smooth=False)
        k.span(-1.65, 1.65, -1.65, 1.65, .51, 5.62, st, skip='d')
        k.span(-1.45, 1.45, -1.45, 1.45, 5.62, 9.46, tr, skip='d')
        k.lathe([(1.35, 9.46), (.5, 10.4), (0, 11.2)], 8, Mat(METAL, '#6E8B86'))
        return
    n = 24 if k.hi else 12
    for i, (r, z) in enumerate(((3.3, 0), (2.95, .17), (2.6, .34))): k.lathe([(r, z), (r, z + .13), (r - .04, z + .17), (0, z + .17)], n, dk if i % 2 else st, smooth=False)
    if k.hi:
        for i in range(8): a = math.pi / 8 + i * math.pi / 4; k.at(3.08 * math.cos(a), 3.08 * math.sin(a), .17); k.lathe([(.13, 0), (.13, .4), (.08, .45), (.11, .56), (.06, .68), (0, .7)], 8, tr); k.__exit__()
    b = 3.3; z0, z1 = .51, 5.3
    k.span(-b / 2 - .2, b / 2 + .2, -b / 2 - .2, b / 2 + .2, z0, z0 + .55, dk, bevel=.05, skip='d')
    for s in 'fblr':
        with k.side(s, b, b)[0]:
            op = (-.78, .78, z0 + .55, z0 + 3.0); k.wall(-b / 2, b / 2, z0 + .55, z1, st, [op], reveal=.35)
            # pointed-arch head built as a proud surround
            r = .78; arc = [(-r + r * 2 * t, z0 + 3.0 + .75 * math.sin(math.pi * t) ** .8) for t in [i / 8 for i in range(9)]]
            for (x0, h0), (x1, h1) in zip(arc, arc[1:]):
                k.face([(x1, .02, z0 + 3.0), (x0, .02, z0 + 3.0), (x0, .02, h0), (x1, .02, h1)], P.iron.dark(.7)); k.face([(x1, .09, h1), (x0, .09, h0), (x0 * 1.22, .09, h0 + .2), (x1 * 1.22, .09, h1 + .2)], tr); k.face([(x1 * 1.22, .09, h1 + .2), (x0 * 1.22, .09, h0 + .2), (x0 * 1.22, 0, h0 + .2), (x1 * 1.22, 0, h1 + .2)], tr)
            for sx in (-1, 1): k.span(sx * .87 - .09, sx * .87 + .09, 0, .09, z0 + .55, z0 + 3.0, tr, skip='bd')
            k.pane(op[0], op[1], op[2], op[3], -.3)
            if k.hi:
                for i in range(6): x = -.65 + i * .26; k.face([(x + .02, -.1, op[2]), (x - .02, -.1, op[2]), (x - .02, -.1, op[3]), (x + .02, -.1, op[3])], P.iron)
                for h in (1.4, 2.6): k.face([(.78, -.09, h), (-.78, -.09, h), (-.78, -.09, h + .05), (.78, -.09, h + .05)], P.iron)
            for sx in (-1, 1): k.span(sx * (b / 2 - .16) - .18, sx * (b / 2 - .16) + .18, 0, .08, z0 + .55, z1, tr, skip='bd')
            k.span(-.62, .62, 0, .05, z1 - .62, z1 - .18, tr, skip='b')
    k.span(-1.95, 1.95, -1.95, 1.95, z1, z1 + .16, tr); k.span(-2.12, 2.12, -2.12, 2.12, z1 + .16, z1 + .32, tr, bevel=.05)
    # open lantern stage: eight engaged columns around a solid core so nothing floats
    q0 = z1 + .32; q1 = q0 + 2.05; k.span(-1.55, 1.55, -1.55, 1.55, q0, q0 + .22, dk); k.span(-.72, .72, -.72, .72, q0 + .22, q1, st, skip='td')
    for x, y in ((-1.2, -1.2), (0, -1.25), (1.2, -1.2), (1.25, 0), (1.2, 1.2), (0, 1.25), (-1.2, 1.2), (-1.25, 0)):
        with k.at(x, y, q0 + .22): k.lathe([(.21, 0), (.21, .1), (.15, .16), (.13, q1 - q0 - .5), (.2, q1 - q0 - .34), (.22, q1 - q0 - .22)], 10, tr)
    k.span(-1.6, 1.6, -1.6, 1.6, q1, q1 + .24, tr, bevel=.04)
    c0 = q1 + .24; c1 = c0 + 1.55; k.span(-1.38, 1.38, -1.38, 1.38, c0, c1, st, skip='td')
    for s in 'fblr':
        with k.side(s, 2.76, 2.76)[0]:
            with k.at(0, .02, (c0 + c1) / 2, rx=-90):
                k.lathe([(.66, 0), (.66, .10), (.56, .12)], 20, P.gold); k.lathe([(.56, .06), (0, .06)], 20, Mat(EMIT, '#EFE6CC'), smooth=False)
            y = .09; zc = (c0 + c1) / 2
            if k.hi:
                for i in range(12):
                    a = i * math.pi / 6; r0, r1 = .43, .52; t = .018; p, q = (math.cos(a), math.sin(a)); k.face([(p * r1 - q * t, y, zc + q * r1 + p * t), (p * r1 + q * t, y, zc + q * r1 - p * t), (p * r0 + q * t, y, zc + q * r0 - p * t), (p * r0 - q * t, y, zc + q * r0 + p * t)][::-1], P.dark)
            for a, l, t in ((math.radians(60), .30, .03), (math.radians(-30), .44, .02)):
                p, q = math.cos(a), math.sin(a); k.face([(p * l, y + .01, zc + q * l), (q * t, y + .01, zc - p * t), (-p * .08, y + .01, zc - q * .08), (-q * t, y + .01, zc + p * t)], P.dark); k.face([(p * l, y + .01, zc + q * l), (-q * t, y + .01, zc + p * t), (-p * .08, y + .01, zc - q * .08), (q * t, y + .01, zc - p * t)], P.dark)
            for sx in (-1, 1): k.span(sx * 1.24 - .14, sx * 1.24 + .14, 0, .06, c0, c1, tr, skip='bd')
    k.span(-1.65, 1.65, -1.65, 1.65, c1, c1 + .2, tr, bevel=.05)
    with k.at(0, 0, c1 + .2): k.lathe([(1.35, 0), (1.32, .12), (1.2, .42), (.92, .75), (.5, .98), (.16, 1.1), (.1, 1.16)], 16, Mat(METAL, '#6E8B86')); k.lathe([(.1, 1.12), (.16, 1.22), (.07, 1.32), (.11, 1.4), (.03, 1.5), (.0, 1.72)], 8, P.gold)


@model('Hamidiye_AtaturkHighwayGuardrail', cat='infrastructure', ao=.8)
def guard(k):
    g = Mat(METAL, '#AEB4B8'); prof = [(.06, .82), (.085, .77), (.03, .71), (.03, .65), (.085, .59), (.06, .54)]
    for (y0, z0), (y1, z1) in zip(prof, prof[1:]):
        k.face([(6, y0, z0), (-6, y0, z0), (-6, y1, z1), (6, y1, z1)][::-1], g); k.face([(-6, y0 - .012, z0), (6, y0 - .012, z0), (6, y1 - .012, z1), (-6, y1 - .012, z1)][::-1], g.dark(.7))
    for i in range(7 if k.hi else 4):
        x = -5.7 + i * (1.9 if k.hi else 3.8); k.span(x - .06, x + .06, -.15, -.03, 0, .84, P.galv, skip='d'); 
        if k.hi: k.span(x - .05, x + .05, -.03, .035, .6, .76, P.dark, skip='bf'); k.face([(x + .05, .09, .65), (x - .05, .09, .65), (x - .05, .09, .72), (x + .05, .09, .72)], Mat(EMIT, '#C2571F') if i % 2 else P.white)
