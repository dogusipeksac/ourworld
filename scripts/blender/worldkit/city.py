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
        if k.hi:
            k.span(-w / 2 - .06, w / 2 + .06, 0, .14, h - .02, F0 + .06, trim, skip='bd')
            k.box((-.65, .09, 2.58), (.18, .10, .14), P.lamp)
        k.wall(-w / 2, w / 2, h, F0, trim)
    else:
        ws = [(u, 1.1, 1.6, 1.45, 'pvc2') for u in (-3.3, 3.3)]; k.wall(-w / 2, w / 2, 0, F0, wall, [k.hole(*q[:4]) for q in ws] + [(-.8, .8, .1, 2.5)])
        [k.window(*q, trim=trim) for q in ws]; k.door(0, 1.6, 2.4, P.wood_d, v=.1, leafs=2, canopy=P.slab)
        if k.hi:
            for sx in (-1, 1): k.box((sx * 1.02, .08, 2.22), (.11, .12, .20), P.lamp)
            k.span(-w / 2 - .05, w / 2 + .05, 0, .10, F0 - .08, F0 + .06, trim, skip='bd')


def grille(k, u, v, w, h):
    """Painted iron bars in front of a ground-floor window (the usual guard on Istanbul side streets)."""
    a, b = u - w / 2 - .05, u + w / 2 + .05; n = max(4, int(w / .15))
    for z in (v + .10, v + h - .10): k.beam((a, .075, z), (b, .075, z), .024, .018, P.iron, caps=False)
    for i in range(n + 1): x = a + (b - a) * i / n; k.beam((x, .075, v - .03), (x, .075, v + h + .03), .016, .016, P.iron, caps=False)
    for x in (a, b):
        for z in (v + .10, v + h - .10): k.beam((x, 0, z), (x, .075, z), .02, .02, P.iron, caps=False)


def rest(k, n, wall, z0=0, back='balcony', frame=None):
    fl = storeys(n); top = TOP[n]; G = [(u, 1.25, 1.15, 1.2, 'pvc2') for u in (-2.3, 2.3)]
    def side_extra(k, L):
        k.downpipe(-L / 2 + .25, .1, top)
        if not k.hi: return
        for q in G: grille(k, *q[:4])
        c = P.rubber; x = L / 2 - .32   # telephone and aerial cables down the corner, with a junction box
        k.beam((x, .02, 2.0), (x, .02, top - .4), .022, .022, c, caps=False); k.beam((x + .07, .02, 2.6), (x + .07, .02, top - .9), .016, .016, c, caps=False); k.span(x - .14, x + .16, 0, .09, 1.62, 2.02, P.galv, bevel=.012, skip='b')
        for z in fl[1:]: k.beam((x, .02, z + .30), (2.95, .02, z + .24), .014, .014, c, caps=False)
    for s in 'lr': fac(k, s, W, D, z0, top, wall, G + [(u, z + .95, 1.15, 1.4, 'pvc2') for u in (-2.3, 2.3) for z in fl] + [(0, z + 1.50, .55, .75, 'pvc1') for z in fl], extra=side_extra, frame=frame, trim=trim if k.hi else None)
    wn = [(u, z + .95, 1.3, 1.4, 'pvc2') for u in (-3.6, 3.6) for z in fl] + [(0, z + .12, 1.5, 2.25, 'pvc2', dict(sill=False)) for z in fl] + [(-3.0, 1.2, 1.3, 1.2, 'pvc2')]
    fac(k, 'b', W, D, z0, top, wall, wn, doors=[(1.4, 1.0, 2.15, P.dark, dict(step=True))], frame=frame, extra=lambda k, L: ([k.balcony(0, z + .08, 2.7, 1.0, back) for z in fl] if back else None, grille(k, -3.0, 1.2, 1.3, 1.2) if k.hi else None))


def plinth(k, shop):
    if k.far: return
    for s in 'lrb':
        ctx, L = k.side(s, W, D)
        with ctx:
            k.span(-L / 2 - .05, L / 2 + .05, 0, .06, 0, .5, P.plinth, skip='b')
            if k.hi: k.span(-L / 2 - .07, L / 2 + .07, 0, .09, .5, .56, P.slab, skip='bd')
    if not shop:
        with k.side('f', W, D)[0]:
            for a, b in ((-W / 2 - .05, -.95), (.95, W / 2 + .05)):
                k.span(a, b, 0, .06, 0, .5, P.plinth, skip='b')
                if k.hi: k.span(a - .02, b + .02, 0, .09, .5, .56, P.slab, skip='bd')


def belts(k, zs, sides='flrb', out=.07, h=.16, mat=None):
    if k.far: return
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


# ---- signs of life: everything here is LOD0 only and never touches the collision boxes ----------
CLOTH = ['#C9CED6', '#8FA7BF', '#B65B4C', '#E6E0D0', '#5B6E86', '#C7A25A', '#7F9A7C', '#D9B7B0']
BALCONY = dict(A=[(0, 3.7, 1.15)], B=[(-3.4, 3.0, 1.1)], C=[(-3.55, 2.7, 1.05)], D=[(-3.55, 3.0, 1.15), (3.55, 3.0, 1.15)], E=[])


def dish(k, u, y, v):
    """Satellite dish on a short wall arm, looking up and out."""
    k.beam((u, y, v), (u, y + .28, v), .04, .04, P.galv, caps=False)
    with k.at(u, y + .3, v + .1, rx=-58): k.lathe([(0, .0), (.2, .03), (.36, .11)], 7, P.white); k.lathe([(.36, .11), (.2, .02), (0, -.01)][::-1], 7, P.white.dark(.8)); k.beam((0, -.3, .06), (0, 0, .42), .02, .02, P.galv, caps=False)


def laundry(k, rng, a, b, y, z):
    k.beam((a, y, z), (b, y, z), .012, .012, P.white, caps=False); u = a + .15
    while u < b - .3:
        w, h = rng.uniform(.26, .5), rng.uniform(.4, .8); m = Mat(FABRIC, rng.choice(CLOTH)); w = min(w, b - .08 - u); sag = rng.uniform(-.03, .05)
        q = [(u, y, z), (u + w, y, z), (u + w - .02, y + sag, z - h), (u + .02, y + sag, z - h)]; k.face(q, m); k.face(q[::-1], m.dark(.8)); u += w + rng.uniform(.04, .22)


def planter(k, rng, u, y, z, w=.8):
    k.span(u - w / 2, u + w / 2, y - .09, y + .09, z, z + .17, P.tile_old, skip='d')
    for i in range(3):
        x = u - w / 2 + (i + .5) * w / 3; r = rng.uniform(.10, .14); k.lathe_at(x, y, z + .15, [(r * .7, 0), (r, r * .9), (0, r * 1.8)], 5, rng.choice((P.leaf, P.leaf_d, P.leaf_l)))


def closed_in(k, u, w, d, v, h):
    """A balcony that the owner glazed later: white frames from the parapet up to the slab above."""
    fr = P.pvc; a, b = u - w / 2, u + w / 2; z0, z1 = v + 1.0, v + h
    for (p, q, n) in (((b, d - .05), (a, d - .05), 4), ((a, d - .05), (a, .02), 1), ((b, .02), (b, d - .05), 1)):
        k.face([(*p, z0), (*q, z0), (*q, z1), (*p, z1)], P.glass, seed=.3)
        for i in range(n + 1):
            t = i / n; x, y = p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t; k.beam((x, y, z0), (x, y, z1), .06, .08, fr, caps=False)
        for z in (z0 + .03, z1 - .03): k.beam((*p, z), (*q, z), .06, .07, fr, caps=False, up=(0, 0, 1))


def lived_in(k, n, letter, shop):
    if not k.hi: return
    import random; rng = random.Random(f'{n}{letter}{shop}'); fl = storeys(n); top = TOP[n]; hip = letter in 'ABE'
    with k.side('f', W, D)[0]:
        for u, w, d in BALCONY[letter]:
            for i, z in enumerate(fl):
                r = rng.random(); v = z + .08; head = 2.72 if i < len(fl) - 1 else 2.6
                if r < .26 and letter in 'AD': closed_in(k, u, w - .06, d, v, head)
                elif r < .46: laundry(k, rng, u - w / 2 + .15, u + w / 2 - .15, d + .10, v + 1.02)
                elif r < .74: [planter(k, rng, u + q, d + .12, v + .78) for q in (-w / 4, w / 4)]
                if rng.random() < .3: dish(k, u + w / 2 - .2, d - .05, v + 1.15)
        if not shop: k.span(1.0, 1.22, 0, .05, 1.35, 1.75, P.galv, skip='b')   # doorbells
        k.span(-W / 2 + .3, -W / 2 + .85, 0, .16, .7, 1.5, P.galv, bevel=.02, skip='b') if not shop else None
    for s in 'lrb':
        ctx, L = k.side(s, W, D)
        with ctx:
            for z in fl:
                for u in ((-.95, .95) if s != 'b' else (-1.9, 1.9)):
                    r = rng.random()
                    if r < .34: k.ac(u, z + 1.05)
                    elif r < .42: dish(k, u, 0, z + 1.6)
            if s == 'l':                                   # natural gas riser with a branch to every flat
                g = Mat(PMETAL, '#D9A928'); x = 1.35; k.cyl((x, .07, .9), (x, .07, fl[-1] + .8), .022, .022, 5, g, caps='')
                k.span(x - .22, x + .22, 0, .2, .35, .95, P.galv, bevel=.02, skip='b'); [k.beam((x, .07, z + .5), (x + .55, .07, z + .5), .035, .035, g, caps=False) for z in fl]
    if hip:                                                # eaves gutter and the two front downpipes
        e = dict(A=.45, B=.55, E=.75)[letter]; a, b, z = W / 2 + e + .07, D / 2 + e + .07, top + .1
        for p, q in (((-a, b), (a, b)), ((a, -b), (-a, -b)), ((a, b), (a, -b)), ((-a, -b), (-a, b))): k.beam((*p, z), (*q, z), .12, .1, P.galv.dark(.8), caps=False)
        k.lathe_at(-1.2, .8, top + 1.5, [(.03, 0), (.03, 1.5), (0, 1.5)], 5, P.galv); [k.beam((-1.2 - w, .8, top + h), (-1.2 + w, .8, top + h), .025, .025, P.galv, caps=False) for w, h in ((.6, 2.9), (.45, 2.7), (.3, 2.5))]
    else:
        for x in (-4.2, -3.4, 4.3): 
            with k.at(x, 3.2, top + .15): k.beam((0, 0, 0), (0, 0, .5), .05, .05, P.galv, caps=False); dish(k, 0, 0, .5)


for _n in (2, 3, 4, 5):
    for _s, _fn in zip('ABCDE', (style_a, style_b, style_c, style_d, style_e)):
        for _shop in ((False, True) if _n > 2 else (False,)):
            model(f'City_{_n}{_s}{"S" if _shop else ""}', cat='city', lods=3, ao=1.8)(lambda k, fn=_fn, n=_n, sh=_shop, s=_s: (fn(k, n, sh), lived_in(k, n, s, sh)))
