"""City fabric: apartment archetypes used for the 820 street-network buildings and the district blocks.
Nominal footprint 10.4 x 8.4 m, storey 3.1 m; the game stretches width/depth by at most +-20 % and tints the walls.
A central balconies, B projecting bay, C ribbon windows with flat roof, D corner balconies with flat roof, E old timber-trim house."""
from wk import *
from buildings import fac, grid, PV, PC

W, D, F0 = 10.4, 8.4, 3.35
TOP = {2: 7.0, 3: 10.1, 4: 13.2, 5: 16.3}
trim = PC('#EFEADD')


def storeys(n): return [F0 + i * (TOP[n] - F0) / (n - 1) for i in range(n - 1)]


def ground(k, shop, wall, acc, w=W):
    """Front ground floor: two shops, or an entrance between two windows."""
    if shop:
        h = F0 - .1
        k.shopfront(2.45, 4.6, h, acc, Mat(FABRIC, acc.col, 2), door_at=.25, base=P.stone); k.shopfront(-3.15, 3.3, h, P.dark, None, door_at=.6, base=P.stone)
        k.door(-.65, 1.15, 2.4, P.wood_d, v=.05, step=False); k.wall(-1.5, .15, 0, h, wall, [(-1.225, -.075, .05, 2.45)])
        for x in (-w / 2 + .16, w / 2 - .16): k.span(x - .16, x + .16, -.3, .1, 0, h, P.stone, skip='b')
        k.wall(-w / 2, w / 2, h, F0, trim)
    else:
        ws = [(u, 1.1, 1.6, 1.45, 'pvc2') for u in (-3.3, 3.3)]; k.wall(-w / 2, w / 2, 0, F0, wall, [k.hole(*q[:4]) for q in ws] + [(-.8, .8, .1, 2.5)])
        [k.window(*q, trim=trim) for q in ws]; k.door(0, 1.6, 2.4, P.wood_d, v=.1, leafs=2, canopy=P.slab)


def rest(k, n, wall, z0=0, back='balcony', frame=None):
    fl = storeys(n); top = TOP[n]
    for s in 'lr': fac(k, s, W, D, z0, top, wall, [(u, z + .95, 1.15, 1.4, 'pvc2') for u in (-2.3, 2.3) for z in fl], extra=lambda k, L: k.downpipe(-L / 2 + .25, .1, top), frame=frame)
    wn = [(u, z + .95, 1.3, 1.4, 'pvc2') for u in (-3.6, 3.6) for z in fl] + [(0, z + .12, 1.5, 2.25, 'pvc2', dict(sill=False)) for z in fl] + [(-3.0, 1.2, 1.3, 1.2, 'pvc2')]
    fac(k, 'b', W, D, z0, top, wall, wn, doors=[(1.4, 1.0, 2.15, P.dark, dict(step=True))], frame=frame, extra=lambda k, L: [k.balcony(0, z + .08, 2.7, 1.0, back) for z in fl] if back else None)


def plinth(k, shop):
    for s in 'lrb':
        ctx, L = k.side(s, W, D)
        with ctx: k.span(-L / 2 - .05, L / 2 + .05, 0, .06, 0, .5, P.plinth, skip='b')
    if not shop:
        with k.side('f', W, D)[0]: [k.span(a, b, 0, .06, 0, .5, P.plinth, skip='b') for a, b in ((-W / 2 - .05, -.95), (.95, W / 2 + .05))]


def belts(k, zs, sides='flrb', out=.07, h=.16, mat=None):
    for s in sides:
        ctx, L = k.side(s, W, D)
        with ctx: [k.span(-L / 2 - out, L / 2 + out, 0, out, z - h / 2, z + h / 2, mat or trim, skip='b') for z in zs]


def style_a(k, n, shop):
    wall, acc = PV('#E4DCCB', 1), Mat(PMETAL, '#8E2F28', 2); fl = storeys(n); top = TOP[n]
    with k.side('f', W, D)[0]:
        ground(k, shop, wall, acc)
        ws = [(u, z + .9, 1.45, 1.5, 'pvc2t') for z in fl for u in (-3.6, 3.6)] + [(0, z + .12, 2.0, 2.3, 'pvc3', dict(sill=False)) for z in fl]
        k.wall(-W / 2, W / 2, F0, top, wall, [k.hole(*q[:4]) for q in ws]); [k.window(*q[:5], trim=trim, **(q[5] if len(q) > 5 else {})) for q in ws]
        [k.balcony(0, z + .08, 3.7, 1.15, 'iron' if i % 2 else 'mixed', body=trim) for i, z in enumerate(fl)]
        k.ac(2.35, fl[-1] + .25)
    rest(k, n, wall); plinth(k, shop); belts(k, fl)
    k.band(W, D, top - .2, top, .16, trim); k.hip(W, D, top, 1.75, .45, P.tile, fascia=.16); k.chimney(2.2, -1.2, top + .8, 1.2)


def style_b(k, n, shop):
    wall, bay, acc = PV('#DCCDB6', 1), PC('#F0EBDF'), Mat(PMETAL, '#255F7E', 2); fl = storeys(n); top = TOP[n]
    with k.side('f', W, D)[0]:
        ground(k, shop, wall, acc)
        ws = [(-3.4, z + .12, 1.7, 2.3, 'pvc2t', dict(sill=False)) for z in fl] + [(-.9, z + .95, 1.1, 1.4, 'pvc1t') for z in fl]
        k.wall(-W / 2, W / 2, F0, top, wall, [k.hole(*q[:4]) for q in ws]); [k.window(*q[:5], trim=trim, **(q[5] if len(q) > 5 else {})) for q in ws]
        [k.balcony(-3.4, z + .08, 3.0, 1.1, 'iron') for z in fl]
        # cantilevered bay (cikma) with its own colour and console brackets
        with k.at(2.45, .45, 0):
            bw, bd = 4.6, .9
            for s, L in (('f', bw), ('l', bd), ('r', bd)):
                with k.side(s, bw, bd)[0]:
                    ws = [(u, z + .85, 1.5, 1.6, 'pvc2t') for z in fl for u in (-1.12, 1.12)] if s == 'f' else []
                    k.wall(-L / 2, L / 2, F0 + .05, top, bay, [k.hole(*q[:4]) for q in ws]); [k.window(*q) for q in ws]
                    if s == 'f': [k.span(-bw / 2 + .2, bw / 2 - .2, 0, .05, z + .18, z + .66, Mat(PLASTER, '#B98C70', 2), skip='b') for z in fl]
            k.face([(-bw / 2, -bd / 2, F0 + .05), (-bw / 2, bd / 2, F0 + .05), (bw / 2, bd / 2, F0 + .05), (bw / 2, -bd / 2, F0 + .05)], bay.dark(.75))
            [k.beam((x, -bd / 2, F0 - .5), (x, bd / 2 - .1, F0 + .02), .16, .18, trim, caps=False) for x in (-1.9, 1.9)]
            k.span(-bw / 2 - .08, bw / 2 + .08, -bd / 2, bd / 2 + .08, top - .12, top + .02, trim, skip='b')
    rest(k, n, wall, back='solid'); plinth(k, shop); belts(k, fl[:1], 'lrb')
    k.band(W, D, top - .2, top, .14, trim); k.hip(W, D, top, 1.9, .55, P.tile_old, fascia=.16); k.chimney(-2.4, .6, top + .9, 1.1)


def style_c(k, n, shop):
    wall, acc, fr = PV('#D3D3CE', 1), Mat(PMETAL, '#2E6B57', 2), P.dark; fl = storeys(n); top = TOP[n]
    with k.side('f', W, D)[0]:
        ground(k, shop, wall, acc)
        ws = [(1.5, z + .85, 5.6, 1.55, 'pvc3') for z in fl] + [(-3.55, z + .12, 1.8, 2.28, 'pvc2', dict(sill=False)) for z in fl]
        k.wall(-W / 2, W / 2, F0, top, wall, [k.hole(*q[:4]) for q in ws]); [k.window(*q[:5], frame=fr, sill=(q[5]['sill'] if len(q) > 5 else True)) for q in ws]
        for z in fl:
            k.span(-1.4, 4.4, 0, .09, z + .16, z + .74, Mat(WOOD, '#9A7350'), skip='b'); k.span(-1.5, 4.5, 0, .4, z + 2.44, z + 2.56, trim, skip='b'); k.balcony(-3.55, z + .08, 2.7, 1.05, 'glass')
        for x in (-1.5, 4.5): k.span(x - .09, x + .09, 0, .4, F0 + .1, fl[-1] + 2.56, trim, skip='bd')
    rest(k, n, wall, back='mixed', frame=fr); plinth(k, shop)
    k.flat_roof(W + .1, D + .1, top - .05, P.concrete, wall, h=.55); k.span(-3.2, -.6, -2.6, .4, top, top + 1.75, wall.dark(.92), skip='d'); k.span(-3.35, -.45, -2.75, .55, top + 1.75, top + 1.88, P.slab)
    if k.hi:   # solar water heaters
        for x in (1.6, 3.6):
            k.face([(x + .8, .4, top + .35), (x - .8, .4, top + .35), (x - .8, -.8, top + 1.25), (x + .8, -.8, top + 1.25)], Mat(PAINT, '#22324A')); k.face([(x - .8, .4, top + .33), (x + .8, .4, top + .33), (x + .8, -.8, top + 1.23), (x - .8, -.8, top + 1.23)], P.galv)
            k.cyl((x - .85, -.9, top + 1.45), (x + .85, -.9, top + 1.45), .24, .24, 8, P.chrome); [k.beam((x + q, -.85, top), (x + q, -.85, top + 1.3), .05, .05, P.galv, caps=False) for q in (-.7, .7)]


def style_d(k, n, shop):
    wall, acc, br = PV('#C9A890', 1), Mat(PMETAL, '#B0762C', 2), P.brick; fl = storeys(n); top = TOP[n]
    with k.side('f', W, D)[0]:
        ground(k, shop, wall, acc)
        ws = [(u, z + .12, 1.9, 2.28, 'pvc2t', dict(sill=False)) for z in fl for u in (-3.55, 3.55)] + [(u, z + .9, 1.05, 1.5, 'pvc1t') for z in fl for u in (-.75, .75)]
        k.wall(-W / 2, W / 2, F0, top, wall, [k.hole(*q[:4]) for q in ws]); [k.window(*q[:5], **(q[5] if len(q) > 5 else {})) for q in ws]
        # brick stair strip up the middle, balconies at both corners
        for x in (-1.55, 1.55): k.span(x - .13, x + .13, 0, .2, F0, top + .5, trim, skip='bd')
        for i, z in enumerate(fl): k.span(-1.42, 1.42, 0, .05, z - .05, z + .78, br, skip='b')
        [k.balcony(u, z + .08, 3.0, 1.15, 'solid', body=trim if (i + (u > 0)) % 2 else Mat(PLASTER, '#A9765A', 2)) for i, z in enumerate(fl) for u in (-3.55, 3.55)]
    rest(k, n, wall); plinth(k, shop); belts(k, fl[:1], 'lrb')
    k.flat_roof(W + .1, D + .1, top - .05, P.concrete, trim, h=.5); k.span(-1.3, 1.3, -1.6, 1.4, top, top + 1.9, br, skip='d'); k.span(-1.5, 1.5, -1.8, 1.6, top + 1.9, top + 2.03, P.slab)
    if k.hi: k.lathe_at(3.4, -2.2, top, [(.6, .15), (.65, .3), (.65, 1.1), (.5, 1.3), (.2, 1.38), (.2, 1.46), (0, 1.46)], 10, Mat(PAINT, '#C9CDCB')); k.beam((-3.6, -2.4, top), (-3.6, -2.4, top + 2.4), .05, .05, P.galv, caps=False); [k.beam((-3.6 - w, -2.4, top + h), (-3.6 + w, -2.4, top + h), .03, .03, P.galv, caps=False) for w, h in ((.7, 2.3), (.5, 2.05))]


def style_e(k, n, shop):
    wall, acc, wd = PV('#C7D0CC', 1), Mat(PMETAL, '#5B3A24', 2), P.wood; fl = storeys(n); top = TOP[n]
    with k.side('f', W, D)[0]:
        ground(k, shop, wall, acc)
        ws = [(u, z + .85, 1.2, 1.7, 'pvc1t') for z in fl for u in (-4.1, -2.1, 2.1, 4.1)]
        k.wall(-W / 2, W / 2, F0, top, wall, [k.hole(*q[:4]) for q in ws]); [k.window(*q, frame=trim, trim=wd) for q in ws]
        # central timber oriel
        with k.at(0, .5, 0):
            bw, bd = 2.7, 1.0; z1 = top - .25
            for s, L in (('f', bw), ('l', bd), ('r', bd)):
                with k.side(s, bw, bd)[0]:
                    w1 = [(u, z + .8, .95, 1.75, 'pvc1t') for z in fl for u in (-.65, .65)] if s == 'f' else [(0, z + .8, .55, 1.75, 'pvc1t') for z in fl]
                    k.wall(-L / 2, L / 2, F0 + .15, z1, wd, [k.hole(*q[:4]) for q in w1]); [k.window(*q, frame=trim, recess=.1, sill=False) for q in w1]; [k.span(-L / 2 - .05, L / 2 + .05, 0, .06, z + .62, z + .74, trim, skip='b') for z in fl]
            k.face([(-bw / 2, -.5, F0 + .15), (-bw / 2, .5, F0 + .15), (bw / 2, .5, F0 + .15), (bw / 2, -.5, F0 + .15)], P.wood_d); k.span(-bw / 2 - .12, bw / 2 + .12, -.5, .62, z1, z1 + .14, P.wood_d, skip='b')
            [k.beam((x, -.48, F0 - .55), (x, .4, F0 + .12), .13, .15, P.wood_d, caps=False) for x in (-1.1, 1.1)]
        for x in (-W / 2 + .1, W / 2 - .1): k.span(x - .12, x + .12, 0, .06, F0, top, trim, skip='bd')
    rest(k, n, wall, back='iron'); plinth(k, shop); belts(k, fl)
    k.hip(W, D, top, 2.0, .75, P.tile, soffit=wd, fascia=.14); k.chimney(2.8, -1.4, top + .8, 1.4)


for _n in (2, 3, 4, 5):
    for _s, _fn in zip('ABCDE', (style_a, style_b, style_c, style_d, style_e)):
        for _shop in ((False, True) if _n > 2 else (False,)):
            model(f'City_{_n}{_s}{"S" if _shop else ""}', cat='city', ao=1.8)(lambda k, fn=_fn, n=_n, sh=_shop: fn(k, n, sh))
