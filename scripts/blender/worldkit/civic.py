"""District buildings, civic pieces, market / playground / garden items and the race circuits."""
import math
from wk import *
from buildings import PV, PC, fac
from landmarks import arch_win, dome, truss, lead, marble, lime, lime2
TAU = math.tau
trim = PC('#EFEADD'); trav = Mat(STONE, '#DDD2BC'); trav_d = Mat(STONE, '#B8AA90'); pmw = Mat(PMETAL, '#E6E5DF'); dk = P.dark; blue = Mat(PMETAL, '#2C6E9E'); yel = Mat(PMETAL, '#DDA32C'); red = Mat(PMETAL, '#C04334'); grn = Mat(PMETAL, '#3E8A55'); wood = Mat(WOOD, '#8A6240'); wood_l = Mat(WOOD, '#B08455'); water = Mat(WINDOW, '#2F7F92')


def slats(k, x0, x1, y, z, n, w, m, t=.045): [k.span(x0, x1, y - w * n / 2 + i * w + .012, y - w * n / 2 + (i + 1) * w - .012, z - t, z, m) for i in range(n)]


def apt(name, style, n):
    """District block 15 x 11 m with shops; n storeys, top at 3.8 + 3.1 (n-1). Wall tint 1, awning tint 2."""
    @model(name, cat='building', lods=3, ao=2.6)
    def fn(k):
        w, d, G = 15.0, 11.0, 3.8; H = G + 3.1 * (n - 1); wm = PV('#E2D3B6'); wm = Mat(PLASTER, '#E2D3B6', 1); acc = Mat(PMETAL, '#2B8583', 2)
        with k.side('f', w, d)[0]:
            L_ = k.lettering; k.lettering = lambda *a, **q: None   # the builder writes the shop name here
            k.shopfront(3.9, 6.6, G - .1, dk, Mat(FABRIC, '#2B8583', 2), door_at=.2, base=P.stone, sign_h=.7); k.lettering = L_; k.shopfront(-4.3, 5.8, G - .1, acc, None, door_at=.7, base=P.stone, sign_h=.7)
            k.door(-.4, 1.4, 2.5, P.wood_d, v=.05, step=False, leafs=2); k.wall(-1.4, .6, 0, G - .1, wm, [(-1.1, .3, .05, 2.55)]); [k.span(x - .16, x + .16, -.3, .1, 0, G - .1, P.stone, skip='b') for x in (-7.34, 7.34)]; k.wall(-w / 2, w / 2, G - .1, G, trim)
            if k.hi:
                k.box((-.4, .09, 2.75), (.24, .12, .16), P.lamp)
                k.span(-w / 2 - .08, w / 2 + .08, 0, .14, G - .04, G + .08, trim, skip='bd')
        fl = [G + 3.1 * i for i in range(n - 1)]
        ws = {}
        if style == 'A': ws['f'] = [(u, z + .8, 1.5, 1.6, 'pvc2') for u in (-5.6, 5.6) for z in fl] + [(u, z + .12, 1.9, 2.25, 'pvc2', dict(sill=False)) for u in (-2.0, 2.0) for z in fl]
        elif style == 'B': ws['f'] = [(u, z + .8, 1.4, 1.6, 'pvc2') for u in (-1.6, 1.6) for z in fl] + [(u, z + .12, 1.9, 2.25, 'pvc2', dict(sill=False)) for u in (-5.2, 5.2) for z in fl]
        else: ws['f'] = [(u, z + .75, 2.3, 1.55, 'pvc2') for u in (-5.4, -2.7, 2.7, 5.4) for z in fl] + [(0, z + .75, 1.1, 1.55, 'pvc1') for z in fl]
        bal = {'A': lambda k, L: [k.balcony(0, z + .08, 6.4, 1.2, 'mixed' if i % 2 else 'iron') for i, z in enumerate(fl)], 'B': lambda k, L: [k.balcony(u, z + .08, 3.4, 1.15, 'solid', body=trim) for z in fl for u in (-5.2, 5.2)], 'C': lambda k, L: [k.span(-7.0, 7.0, 0, .12, z + .5, z + .7, trim, skip='b') for z in fl] + [k.span(-.95, .95, 0, .3, G, H - .1, acc, skip='b')] if False else [k.span(-7.0, 7.0, 0, .1, z + .48, z + .66, trim, skip='b') for z in fl]}[style]
        fac(k, 'f', w, d, G, H, wm, ws['f'], extra=bal)
        for s in 'lr': fac(k, s, w, d, 0, H, wm, [(u, z + .9, 1.2, 1.4, 'pvc2') for u in (-3.2, 3.2) for z in fl] + ([(0, z + .9, .8, .9, 'pvc1') for z in fl]), extra=lambda k, L: (k.downpipe(-L / 2 + .3, .1, H), k.ac(1.3, G + 1.0) if k.hi else None))
        fac(k, 'b', w, d, 0, H, wm, [(u, z + .9, 1.4, 1.4, 'pvc2') for u in (-5, 5) for z in fl] + [(u, z + .12, 1.6, 2.2, 'pvc2', dict(sill=False)) for u in (-1.7, 1.7) for z in fl], doors=[(0, 1.1, 2.2, dk, dict(step=True))], extra=lambda k, L: [k.balcony(0, z + .08, 5.4, 1.1, 'iron') for z in fl])
        for s in 'lrb':
            if not k.far:
                with k.side(s, w, d)[0]: L = w if s == 'b' else d; k.span(-L / 2 - .06, L / 2 + .06, 0, .07, 0, .55, P.plinth, skip='b')
        k.band(w, d, G - .08, G + .1, .09, trim); [k.band(w, d, z - .06, z + .07, .05, trim) for z in fl[1:] if style != 'C']
        if style == 'C':
            k.flat_roof(w, d, H, wm, trim)
            if not k.far: k.span(1.5, 4.5, -3.0, -.4, H, H + 2.4, trim, skip='d'); k.span(1.3, 4.7, -3.2, -.2, H + 2.4, H + 2.55, P.slab)
            if k.hi: [(k.face([(x - .5, 1.0, H + .3), (x + .5, 1.0, H + .3), (x + .5, .1, H + 1.1), (x - .5, .1, H + 1.1)][::-1], P.glass), k.cyl((x - .6, 0, H + 1.2), (x + .6, 0, H + 1.2), .22, .22, 8, P.chrome)) for x in (-4.5, -2.8)]
        else: k.band(w, d, H - .1, H + .12, .16, trim); k.hip(w, d, H, 2.3, .6, P.tile if style == 'A' else P.tile_old, soffit=P.white); k.chimney(3.4, -1.8, H + 1.2, 1.5); k.chimney(-4.0, 1.6, H + .9, 1.5) if k.hi else None
    return fn


for _s in 'ABC':
    for _n in (4, 5): apt('Dist_Apt%s%d' % (_s, _n), _s, _n)


@model('Dist_CivicHall', cat='building', lods=3, ao=3)
def hall(k):
    """Town hall 26 x 13 x 13 m, portico to +y."""
    w, d, H = 26, 13, 13; fr = dk
    for s in 'fblr':
        with k.side(s, w, d)[0]:
            L = w if s in 'fb' else d; us = [-10.6, -7.8, 7.8, 10.6] if s == 'f' else [-10.6, -7.4, -4.2, 0, 4.2, 7.4, 10.6] if s == 'b' else [-4, 0, 4]
            hs = [(u, z, 1.7, 2.1) for u in us for z in (1.5, 5.4, 9.3)]
            k.wall(-L / 2, L / 2, 0, H, trav, [k.hole(*q) for q in hs] + ([(-5.3, 5.3, .3, 12.0)] if s == 'f' else [])); [k.window(*q, 'pvc2', frame=fr, trim=marble) for q in hs]
            if not k.far:
                k.span(-L / 2 - .15, L / 2 + .15, 0, .18, 0, 1.0, trav_d, skip='bd'); [k.span(-L / 2 - .08, L / 2 + .08, 0, .1, z, z + .22, marble, skip='b') for z in (4.6, 8.5)] if s != 'f' else [k.span(*sorted((q * 5.5, q * 13.08)), 0, .1, z, z + .22, marble, skip='b') for z in (4.6, 8.5) for q in (-1, 1)]
            if k.hi and s != 'f': [k.span(u - .18, u + .18, 0, .14, 1.0, H - .4, marble, skip='bd') for u in ([-L / 2 + .3, L / 2 - .3] + ([-2.1, 2.1] if L == d else [-9, -5.8, -2.1, 2.1, 5.8, 9]))]
            if s == 'f':   # glass atrium between two pylons
                if k.far:
                    k.pane(-5.3, 5.3, .35, 12.0, .02)
                else:
                    k.pane(-5.3, 5.3, 3.9, 12.0, -.3); [k.pane(a, b, .35, 3.5, -.3) for a, b in ((-5.3, -1.6), (-1.5, 1.5), (1.6, 5.3))]; k.span(-5.3, 5.3, -.32, -.05, 3.5, 3.9, dk); [k.span(-5.3 + i * 1.325 - .04, -5.3 + i * 1.325 + .04, -.3, -.12, .3, 12.0, P.galv, skip='bdt') for i in range(1, 8)]; [k.span(-5.3, 5.3, -.3, -.14, z, z + .07, P.galv, skip='b') for z in (5.9, 7.9, 9.9)] if k.hi else None; [k.span(*sorted((q * 5.3, q * 6.1)), 0, .45, 0, H + .5, marble, skip='bd') for q in (-1, 1)]; [k.box((x, -.1, 1.4), (.06, .1, .7), P.chrome) for x in (-.15, .15)]
                    if k.hi:
                        for q in (-1, 1): k.box((q * 5.7, .52, 2.65), (.18, .18, .34), P.lamp)
    k.band(w, d, H, H + .55, .5, marble, bevel=.06); k.flat_roof(w, d, H + .5, trav_d, marble, h=.7)
    if not k.far: k.span(-4, 4, -3, 2, H + .5, H + 2.6, trav, skip='d'); k.span(-4.3, 4.3, -3.3, 2.3, H + 2.6, H + 2.8, marble)
    if k.hi: [k.box((x, -3.5, H + 1.1), (1.6, 1.4, 1.2), P.galv, bevel=.05) for x in (-8, 8)]
    # portico and steps
    k.span(-6.6, 6.6, 6.5, 9.8, 0, .16, P.slab, skip='d'); k.span(-6.0, 6.0, 6.5, 9.5, 3.4, 3.85, marble, bevel=.05)
    if not k.far:
        k.span(-6.2, 6.2, 6.5, 9.4, .16, .3, marble, skip='d'); k.span(-5.8, 5.8, 6.7, 9.3, 3.32, 3.4, P.white)
        [k.span(x - .5, x + .5, 8, 8.3, 3.27, 3.33, P.lamp) for x in (-3.2, 0, 3.2)]
    for x in (-4.8, -1.8, 1.8, 4.8):
        if k.far: k.cyl((x, 8.9, .16), (x, 8.9, 3.4), .27, .25, 5, marble, caps='')
        else: k.lathe_at(x, 8.9, .3, [(.36, 0), (.36, .14), (.27, .2), (.24, 2.8), (.34, 2.95), (.36, 3.1)], 12 if k.hi else 8, marble, crease=35)


@model('Dist_Mosque', cat='landmark', lods=3, ao=3)
def dmosque(k):
    """Neighbourhood mosque: hall 16 x 16 x 9.6, portico to +y, minarets at (+-8.8, 7.8)."""
    H, W = 8.6, 16
    for s in 'fblr':
        with k.side(s, W, W)[0]:
            k.wall(-8, 8, 0, H, trav)
            if not k.far:
                k.span(-8.14, 8.14, 0, .18, 0, .95, lime2, skip='bd'); k.span(-8.18, 8.18, 0, .24, H - .32, H, lime2, skip='b'); k.span(-8.08, 8.08, 0, .10, 4.48, 4.72, marble, skip='b')
            if k.hi:
                for u in (-7.75, -4.35, -1.45, 1.45, 4.35, 7.75):
                    if not (s == 'f' and abs(u) < 2.5):
                        k.span(u - .18, u + .18, 0, .14, .95, H - .32, lime2, skip='bd')
            if k.far:
                for i in (0, 2, 4):
                    u = -5.8 + i * 2.9
                    k.pane(u - .5, u + .5, 1.6, 3.8, .03); k.pane(u - .45, u + .45, 5.4, 7.1, .03)
            else:
                for i in range(5):
                    u = -5.8 + i * 2.9
                    if not (s == 'f' and 0 < i < 4):
                        with k.at(u, 0, 1.4): arch_win(k, 1.24, 2.45, 0, marble, depth=.22, n=5 if k.hi else 4)
                    with k.at(u, 0, 5.3): arch_win(k, .98, 1.95, 0, marble, Mat(WINDOW, '#2B565E'), depth=.18, n=4, sill=True)
            if s == 'f' and not k.far:
                # Carved Ottoman marble portal (taçkapı) framing the double walnut sanctuary doors
                k.span(-2.15, 2.15, 0, .34, 0, 4.48, marble, skip='bd')
                k.span(-2.35, 2.35, 0, .44, 4.22, 4.52, lime2, bevel=.03, skip='b')
                with k.at(0, .18, .28): arch_win(k, 2.45, 3.65, 0, lime2, P.wood_d, .24, 6 if k.hi else 4, sill=False)
                if k.hi:
                    k.span(-.06, .06, .20, .32, .28, 3.1, P.gold, skip='b')
                    [k.lathe_at(sx * .32, .32, 1.45, [(.045, 0), (.055, .03), (.02, .05), (0, .05)], 6, P.gold) for sx in (-1, 1)]
                    [k.box((sx * 2.45, .28, 2.75), (.18, .18, .32), P.lamp) for sx in (-1, 1)]
    k.span(-8, 8, -8, 8, H - .1, H, lead, skip='d'); k.span(-6.6, 6.6, -6.6, 6.6, H, 10.0, trav, skip='d', top=lead)
    if not k.far:
        for s in 'fblr':
            with k.side(s, 13.2, 13.2)[0]: k.span(-6.68, 6.68, 0, .14, 9.78, 10.02, lime2, skip='b')
        for x in (-1, 1):
            for y in (-1, 1):
                with k.at(x * 6.7, y * 6.7, H): dome(k, 1.38, 1.15, 10 if k.hi else 7, lead, drum=.52, ribs=k.hi, fin=True)
    dome(k, 5.75, 4.25, 18 if k.hi else 12 if k.lod == 1 else 8, lead, z=10.0, drum=.95, ribs=k.hi, fin=not k.far)
    if k.hi:
        for i in range(12):
            with k.at(0, 0, 0, i * 30):
                k.span(-.42, .42, 5.88, 6.04, 10.10, 10.84, marble, skip='bd')
                k.span(-.28, .28, 5.95, 6.07, 10.18, 10.76, P.glass, skip='bd')
    # portico (son cemaat yeri): 4 marble columns with brass rings, 3 arches with iron tie-rods, 3 lead domes with gilded finials
    k.span(-7.25, 7.25, 8, 11.95, 0, .14, P.slab, skip='d')
    if not k.far: k.span(-6.95, 6.95, 8, 11.65, .14, .28, marble, skip='d')
    xs = (-6.4, -2.15, 2.15, 6.4)
    if k.far:
        k.span(-6.78, 6.78, 8, 11.55, 4.4, 4.84, lime2)
        for x in (-6.4, 6.4): k.cyl((x, 11.1, .14), (x, 11.1, 4.5), .25, .24, 5, marble, caps='')
    else:
        for x in xs:
            k.lathe_at(x, 11.1, .28, [(.38, 0), (.36, .18), (.23, .26), (.21, 2.62), (.32, 2.86), (.38, 3.05)], 10 if k.hi else 6, marble, crease=35)
            if k.hi:
                for zc in (.54, 2.82): k.lathe_at(x, 11.1, zc, [(.245, 0), (.245, .055)], 8, P.gold)
        for y, s in ((11.1, 1),):
            for a, b in zip(xs, xs[1:]):
                r = (b - a) / 2 - .2; c = (a + b) / 2; n = 8 if k.hi else 4; p = [(c + r * math.cos(math.pi * i / n), 3.33 + .98 * math.sin(math.pi * i / n)) for i in range(n + 1)]
                if k.hi: k.beam((a + .22, y, 3.36), (b - .22, y, 3.36), .045, .045, dk, caps=False)
                for idx, ((x0, z0), (x1, z1)) in enumerate(zip(p, p[1:])):
                    vm = marble if idx % 2 == 0 else trav_d
                    for q in (1, -1): f = [(x0, y + q * .27, z0), (x1, y + q * .27, z1), (x1, y + q * .27, 4.76), (x0, y + q * .27, 4.76)]; k.face(f if q > 0 else f[::-1], trav)
                    k.face([(x0, y + .27, z0), (x0, y - .27, z0), (x1, y - .27, z1), (x1, y + .27, z1)], vm)
            [k.span(x - .24, x + .24, y - .29, y + .29, 3.33, 4.76, marble, skip='td') for x in xs]
        k.span(-6.78, 6.78, 8, 11.55, 4.6, 4.84, lime2, bevel=.04); [k.span(*sorted((q * 6.2, q * 6.62)), 8, 11.1, 3.9, 4.6, trav, skip='td') for q in (-1, 1)]
        for x in (-4.27, 0, 4.27):
            with k.at(x, 9.7, 4.84): dome(k, 1.48, 1.12, 10 if k.hi else 7, lead, drum=.22, ribs=False, fin=True)
    for x in (-8.8, 8.8):   # twin classical Ottoman minarets with pabuç chamfer and corbelled şerefe balconies, 24.4 m
        with k.at(x, 7.8, 0):
            if k.far:
                k.span(-.98, .98, -.98, .98, 0, 4.0, trav, skip='d')
                k.cyl((0, 0, 4.0), (0, 0, 21.1), .62, .48, 6, marble, caps='')
                k.cyl((0, 0, 21.05), (0, 0, 24.2), .52, 0.01, 6, lead, caps='')
            else:
                k.span(-1.04, 1.04, -1.04, 1.04, 0, .95, lime2, skip='d')
                k.span(-.96, .96, -.96, .96, .95, 4.0, trav, skip='d')
                k.span(-1.02, 1.02, -1.02, 1.02, 3.85, 4.08, marble, bevel=.03)
                n = 12 if k.hi else 7
                k.lathe([(1.06, 4.08), (.74, 5.25), (.64, 5.55), (.62, 5.72), (.59, 14.8), (.78, 15.2), (1.08, 15.62), (1.08, 15.78), (.55, 15.78), (.51, 19.8), (.68, 20.15), (.86, 20.42), (.86, 20.56), (.48, 20.56), (.46, 21.1)], n, marble, crease=32)
                k.lathe([(.52, 21.08), (.04, 24.0), (0, 24.05)], n, lead)
                k.lathe([(1.08, 15.78), (1.08, 16.58), (.98, 16.58), (.98, 15.78)], n, lime2, crease=30)
                k.lathe([(.86, 20.56), (.86, 21.15), (.78, 21.15), (.78, 20.56)], n, lime2, crease=30)
                if k.hi:
                    for i in range(8):
                        with k.at(0, 0, 0, i * 45): k.span(-.09, .09, .62, 1.02, 15.25, 15.62, lime2, skip='b')
                k.lathe_at(0, 0, 24.0, [(.09, 0), (.15, .22), (.05, .44), (.11, .62), (.04, .78), (0, 1.15)], 6, P.gold)
                k.span(-.22, .22, .50, .61, 15.78, 17.5, P.wood_d, skip='b')


@model('Dist_School', cat='building', lods=3, ao=2.8)
def school(k):
    """Primary school 24 x 11 m, three storeys, entrance block to +y."""
    w, d, H = 24, 11, 9.6; wm = Mat(PLASTER, '#E7D7AE', 1); c2 = Mat(PLASTER, '#B5533F'); fl = (.0, 3.1, 6.2)
    for s in 'fblr':
        L = w if s in 'fb' else d
        us = [q * u for u in (4.6, 7.4, 10.2) for q in (-1, 1)] if s == 'f' else [-10.2 + i * 3.4 for i in range(7)] if s == 'b' else [-3.2, 0, 3.2]
        ws = [(u, z + 1.05, 2.1 if s in 'fb' else 1.5, 1.6, 'pvc2') for u in us for z in fl if not (s == 'b' and abs(u) < .1 and z == 0)]
        fac(k, s, w, d, 0, H, wm, ws, doors=[(0, 1.8, 2.3, dk, dict(leafs=2))] if s == 'b' else [], extra=(lambda k, L: [k.span(-L / 2 - .02, L / 2 + .02, 0, .06, z + .78, z + 1.0, c2, skip='b') for z in fl[1:]]) if not k.far else None)
        if not k.far:
            with k.side(s, w, d)[0]: k.span(-L / 2 - .08, L / 2 + .08, 0, .1, 0, .7, P.plinth, skip='bd')
    # entrance block
    with k.at(0, 5.5, 0):
        for s in 'flr':
            with k.side(s, 6.8, 2.4)[0]:
                L = 6.8 if s == 'f' else 2.4; k.wall(-L / 2, L / 2, 0, H + .5, c2, [(-1.7, 1.7, .3, 3.1), (-2.2, 2.2, 6.6, 8.8)] if s == 'f' else [])
                if s == 'f': k.door(0, 3.4, 2.8, dk, v=.3, leafs=3, step=False); k.window(0, 6.6, 4.4, 2.2, 'pvc2', trim=trim); ([k.span(x - .12, x + .12, 0, .12, 4.0, H + .3, trim, skip='bd') for x in (-3.1, 3.1)] if not k.far else None)
        if not k.far:
            k.span(-3.5, 3.5, -1.3, 1.3, H + .5, H + .75, trim, bevel=.04)
            k.span(-3.4, 3.4, 1.2, 3.4, 0, .15, P.slab, skip='d'); k.span(-3.0, 3.0, 1.2, 2.8, .15, .3, P.slab, skip='d'); k.span(-2.6, 2.6, 1.2, 2.9, 3.4, 3.6, trim, bevel=.03); [k.cyl((x, 2.6, .3), (x, 2.6, 3.4), .08, .08, 8, P.galv) for x in (-2.3, 2.3)]
            if k.hi: [k.box((x, 2.92, 3.5), (.18, .10, .12), P.lamp) for x in (-1.6, 1.6)]
    k.band(w, d, H - .12, H + .1, .15, trim); k.hip(w, d, H, 2.3, .7, P.tile, soffit=P.white); k.chimney(7, -2, H + 1.2, 1.4); k.chimney(-7, -2, H + 1.2, 1.4)


@model('Dist_Arch', cat='street', lods=3, ao=1.6)
def darch(k):
    """Neighbourhood gateway over a 12 m road; both panels carry the text of the builder. Tint slot 2 = panel colour."""
    a = Mat(PMETAL, '#2C6E9E', 2)
    for x in (-6.3, 6.3):
        if k.far:
            k.span(x - .48, x + .48, -.48, .48, 0, 1.6, trav, skip='d')
            k.span(x - .24, x + .24, -.24, .24, 1.6, 5.2, dk, skip='td')
        else:
            k.span(x - .6, x + .6, -.6, .6, 0, .55, trav_d, bevel=.05, skip='d'); k.span(x - .42, x + .42, -.42, .42, .55, 1.5, trav, skip='td'); k.span(x - .48, x + .48, -.48, .48, 1.5, 1.64, trav_d, bevel=.03)
            [k.beam((x + q * .2, r * .2, 1.6), (x + q * .2, r * .2, 5.2), .12, .12, dk, caps=False) for q in (-1, 1) for r in (-1, 1)]; [k.span(x - .26, x + .26, -.26, .26, z, z + .08, dk) for z in (2.6, 3.6, 4.6)] if k.hi else None
    n = 14 if k.hi else 6 if k.lod == 1 else 3; t = [i / n for i in range(n + 1)]; top = lambda u: 5.98 + .55 * math.sin(math.pi * u)
    for s in (-1, 1):
        for u, v in zip(t, t[1:]): x0, x1 = -6.8 + 13.6 * u, -6.8 + 13.6 * v; q = [(x0, s * .24, 4.72), (x1, s * .24, 4.72), (x1, s * .24, top(v)), (x0, s * .24, top(u))]; k.face(q if s < 0 else q[::-1], a)
        k.face([(s * 6.8, .24, 4.72), (s * 6.8, .24, 5.98), (s * 6.8, -.24, 5.98), (s * 6.8, -.24, 4.72)][::-s], dk)
    if not k.far:
        for u, v in zip(t, t[1:]): x0, x1 = -6.8 + 13.6 * u, -6.8 + 13.6 * v; k.beam((x0, 0, top(u) + .04), (x1, 0, top(v) + .04), .6, .1, pmw)
        k.beam((-6.85, 0, 4.7), (6.85, 0, 4.7), .6, .1, pmw); [k.lathe_at(x, 0, 6.0, [(.2, 0), (.2, .12), (.12, .2), (.22, .42), (.14, .62), (0, .66)], 8, P.gold) for x in (-6.55, 6.55)]
    [k.box((x, y, 4.6), (.5, .14, .1), P.lamp) for x in (-4, 0, 4) for y in (-.3, .3)] if k.hi else None


@model('Dist_Fountain', cat='landmark', lods=3, ao=1.4)
def dfount(k):
    """Plaza fountain, basin radius 4.4; the jets of the builder stand at radius 1.15."""
    n = 8; N = 24 if k.hi else 12 if k.lod == 1 else 8
    k.lathe([(4.75, 0), (4.75, .14), (4.45, .14), (4.4, .7), (4.55, .74), (4.55, .88), (4.0, .88), (3.95, .5), (0, .5)] if not k.far else [(4.55, 0), (4.55, .88), (3.95, .88), (3.95, .72)], N, trav, crease=25); k.lathe([(3.96, .72), (0, .72)], N, water)
    if k.far:
        k.lathe([(1.5, .72), (.45, 1.8), (1.35, 2.05), (.3, 2.65), (.75, 2.84), (0, 3.4)], 7, marble, crease=35)
    else:
        k.lathe([(1.7, .5), (1.6, .95), (1.45, 1.0), (.5, 1.1), (.38, 1.6), (.5, 1.75), (1.35, 1.95), (1.42, 2.08), (1.3, 2.08), (.3, 1.95), (.22, 2.5), (.3, 2.6), (.75, 2.75), (.78, 2.84), (.12, 2.8), (.1, 3.1), (.2, 3.25), (0, 3.45)], N if k.hi else 10, marble, crease=35); k.lathe([(1.3, 2.05), (.2, 2.05)], 12, water)
    if k.hi:
        for i in range(n):
            with k.at(0, 0, 0, i * 360 / n):
                k.span(-.22, .22, 4.38, 4.62, .14, .92, trav_d, bevel=.03)
                k.lathe_at(0, 1.15, .72, [(.055, 0), (.045, .12), (0, .14)], 6, P.gold)


@model('Dist_Stall', cat='street', lods=3, ao=1.4)
def dstall(k):
    """Weekly market stall 5.6 m; canopy = tint 2, produce varies by place."""
    [k.beam((x, y, 0), (x, y, 2.45), .06, .06, P.galv, caps=False) for x in ((-2.8, 2.8) if k.far else (-2.8, 0, 2.8)) for y in (-1.2, 1.2)]
    n = 12 if k.hi else 6 if k.lod == 1 else 2
    for i in range(n):
        x0, x1 = -3.1 + 6.2 * i / n, -3.1 + 6.2 * (i + 1) / n; m = Mat(FABRIC, '#B8412F', 2) if i % 2 == 0 else Mat(FABRIC, '#EFE8D8')
        for s in (1, -1):
            q = [(x1, s * 1.6, 2.35), (x0, s * 1.6, 2.35), (x0, 0, 2.95), (x1, 0, 2.95)][::s]; k.face(q, m)
            if not k.far: k.face(q[::-1], m.dark(.6)); q = [(x1, s * 1.6, 2.12), (x0, s * 1.6, 2.12), (x0, s * 1.6, 2.35), (x1, s * 1.6, 2.35)][::s]; k.face(q, m); k.face(q[::-1], m.dark(.6))
    cl = Mat(FABRIC, '#4E7A5A'); k.face([(-2.8, .8, .86), (2.8, .8, .86), (2.8, -.8, 1.12), (-2.8, -.8, 1.12)], wood_l); [k.face(q, cl) for q in ([(2.8, .8, .1), (-2.8, .8, .1), (-2.8, .8, .87), (2.8, .8, .87)], [(-2.8, -.8, .1), (2.8, -.8, .1), (2.8, -.8, 1.12), (-2.8, -.8, 1.12)], [(2.8, -.8, .1), (2.8, .8, .1), (2.8, .8, .87), (2.8, -.8, 1.12)], [(-2.8, .8, .1), (-2.8, -.8, .1), (-2.8, -.8, 1.12), (-2.8, .8, .87)])]
    if k.far:
        k.span(-2.7, 2.7, -.7, .7, .96, 1.24, Mat(PAINT, '#C96832'), skip='d')
        return
    cols = ('#C9432F', '#D98A2B', '#7C9B3C', '#D9B938', '#7A4A78', '#B8412F', '#E0913A', '#5F8A3E')
    for i in range(8):
        x = -2.42 + i * .69
        for j, y in enumerate((.38, -.38)):
            c = Mat(PAINT, cols[(i * 3 + j * 5) % 8]); z = .97 + (.13 if j else 0); k.span(x - .31, x + .31, y - .34, y + .34, z - .02, z + .13, wood, skip='d')
            if k.hi: [k.lathe_at(x + a * .14, y + b * .15, z + .1, [(.14, 0), (.12, .09), (0, .15)], 5, c) for a in (-1, 1) for b in (-1, 1)]
            else: k.span(x - .27, x + .27, y - .3, y + .3, z + .1, z + .2, c, skip='d')
    k.box((-1.4, -.2, 1.75), (.3, .26, .1), P.galv); k.beam((-1.4, 0, 2.9), (-1.4, -.1, 1.8), .02, .02, dk, caps=False)


@model('Dist_TeaKiosk', cat='street', lods=3, ao=1.4)
def tkiosk(k):
    """Open kiosk 3.2 x 1.8 m with counter; roof fascia at 2.66 carries the sign (front +y). Tint slot 2."""
    a = Mat(PMETAL, '#2B8583', 2)
    if k.far:
        k.span(-1.62, 1.62, -.92, .92, 0, 1.14, a, skip='d', top=wood_l)
        k.span(-1.58, 1.58, -.9, -.8, 1.14, 2.5, a, skip='td')
        k.span(-1.82, 1.82, -1.15, 1.22, 2.46, 2.86, dk)
        k.hip(3.5, 2.2, 2.86, .5, .1, P.tile_old)
        return
    k.span(-1.62, 1.62, -.92, .92, 0, .12, P.slab, skip='d'); k.span(-1.58, 1.58, .5, .88, .12, 1.08, a, bevel=.02, skip='d'); k.span(-1.7, 1.7, .4, 1.0, 1.08, 1.16, wood_l, bevel=.02)
    [k.span(-1.45 + i * .725, -.85 + i * .725 + .0, .88, .9, .3, .95, wood, skip='b') for i in range(4)]; k.span(-1.58, 1.58, -.9, -.8, .12, 2.5, a, skip='td'); [k.span(*sorted((s * 1.5, s * 1.58)), -.8, .5, .12, 1.0, a, skip='td') for s in (-1, 1)]
    [k.span(x - .06, x + .06, y - .06, y + .06, .12, 2.5, dk, skip='td') for x in (-1.5, 1.5) for y in (-.82, .82)]; k.span(-1.8, 1.8, -1.15, 1.2, 2.46, 2.86, dk, bevel=.04); k.span(-1.84, 1.84, 1.2, 1.23, 2.48, 2.84, a, skip='b'); k.hip(3.5, 2.2, 2.86, .5, .1, P.tile_old)
    [k.span(-1.4, 1.4, -.8, -.5, z, z + .04, wood_l) for z in (1.3, 1.8)]; [k.lathe_at(-1.2 + i * .27, -.64, z, [(.07, 0), (.07, .16), (.03, .22), (0, .28)], 6, Mat(PAINT, ('#B8412F', '#D9A32C', '#3E7F63')[(i + j) % 3])) for i in range(10 if k.hi else 0) for j, z in enumerate((1.34, 1.84))]
    k.lathe_at(-.95, .66, 1.16, [(.17, 0), (.2, .3), (.13, .45), (.05, .5), (.05, .58), (0, .6)], 10, P.chrome); [k.lathe_at(-.5 + i * .16, .72, 1.16, [(.04, 0), (.055, .11), (0, .11)], 6, P.white) for i in range(4 if k.hi else 0)]; k.box((.95, .68, 1.3), (.55, .4, .28), P.glass, bevel=.02); k.box((0, 0, 2.42), (1.2, .2, .06), P.lamp)


@model('Dist_Playground', cat='street', lods=3, ao=1.4)
def dplay(k):
    """Swing set (x -3.2..0.4), slide tower at (3.4, 0) with chute to +y, seesaw at (0.8, 3.2)."""
    rb = Mat(RUBBER, '#9C5A48'); rb2 = Mat(RUBBER, '#4F7D8A'); k.span(-4.2, 5.0, -1.9, 4.6, 0, .03, rb, skip='d')
    if not k.far: k.lathe_at(-1.4, 0, .03, [(1.5, 0), (1.5, .004), (0, .004)], 16 if k.hi else 8, rb2); k.lathe_at(3.4, 3.7, .03, [(1.0, 0), (1.0, .004), (0, .004)], 14 if k.hi else 8, rb2)
    for x in (-3.2, .4): [k.beam((x, y, 0), (x, 0, 2.8), .1, .1, blue) for y in (-1.0, 1.0)]; (k.beam((x, -.5, 1.4), (x, .5, 1.4), .06, .06, blue) if not k.far else None)
    k.beam((-3.35, 0, 2.8), (.55, 0, 2.8), .11, .11, blue)
    if not k.far:
        for x, m in ((-2.1, red), (-.7, yel)): k.box((x, 0, .62), (.5, .24, .05), m, bevel=.015); [k.beam((x + q, 0, .62), (x + q, 0, 2.76), .025, .025, P.galv, caps=False) for q in (-.22, .22)]; [k.box((x + q, 0, 2.76), (.08, .14, .1), dk) for q in (-.22, .22)] if k.hi else None
    for x in (2.7, 4.1):
        for y in (-.7, .7): k.beam((x, y, 0), (x, y, 2.75), .12, .12, blue)
    k.span(2.66, 4.14, -.74, .74, 1.42, 1.52, wood_l); m = red
    k.lathe_at(3.4, 0, 2.7, [(1.3, 0), (.08, .8), (0, .8)], 4, m, start=math.pi / 4, smooth=False)
    if not k.far:
        k.lathe_at(3.4, 0, 2.7, [(0, .02), (1.28, .0)], 4, m.dark(.6), start=math.pi / 4, smooth=False)
        for a, b in (((2.7, -.7), (2.7, .7)), ((4.1, -.7), (4.1, .7))): k.face([(a[0], a[1], 1.55), (b[0], b[1], 1.55), (b[0], b[1], 2.1), (a[0], a[1], 2.1)], yel); k.face([(b[0], b[1], 1.55), (a[0], a[1], 1.55), (a[0], a[1], 2.1), (b[0], b[1], 2.1)], yel)
        [k.beam((x, -.95, 0), (x, -.72, 2.1), .05, .05, yel) for x in (3.05, 3.75)]; [k.beam((3.05, -.95 + .11 * i, .28 * i), (3.75, -.95 + .11 * i, .28 * i), .05, .05, yel) for i in range(1, 6)]
    ch = [(.7, 1.5), (3.6, .28)] if k.far else [(.7, 1.5), (1.2, 1.38), (2.6, .55), (3.1, .32), (3.6, .28)]
    for (y0, z0), (y1, z1) in zip(ch, ch[1:]):
        q = [(3.78, y0, z0), (3.78, y1, z1), (3.02, y1, z1), (3.02, y0, z0)]; k.face(q, red)
        if not k.far: k.face(q[::-1], red.dark(.6)); [k.beam((x, y0, z0 + .1), (x, y1, z1 + .1), .05, .24, red) for x in (3.0, 3.8)]
    if not k.far:
        k.beam((3.4, 3.3, 0), (3.4, 3.3, .28), .08, .5, dk)
        k.lathe_at(.8, 3.2, 0, [(.3, 0), (.26, .06), (.1, .12), (.1, .5), (.16, .56), (0, .64)], 10 if k.hi else 6, dk)
        with k.at(.8, 3.2, .66, 0, ry=-9): k.beam((-1.7, 0, 0), (1.7, 0, 0), .16, .1, grn); [k.box((q * 1.5, 0, .09), (.42, .3, .06), yel, bevel=.02) for q in (-1, 1)]; ([k.tube([(q * 1.15, -.18, .05), (q * 1.15, -.18, .32), (q * 1.15, .18, .32), (q * 1.15, .18, .05)], .02, 5, dk) for q in (-1, 1)] if k.hi else None)


@model('Dist_Sandbox', cat='street', lods=3)
def dsand(k):
    s = Mat(SOIL, '#D9BE86')
    if k.far:
        k.span(-2.45, 2.45, -2.45, 2.45, 0, .36, wood, skip='d', top=s)
        return
    [k.span(*q, 0, .36, wood, bevel=.03, skip='d') for q in ((-2.45, 2.45, 2.24, 2.46), (-2.45, 2.45, -2.46, -2.24), (-2.46, -2.24, -2.24, 2.24), (2.24, 2.46, -2.24, 2.24))]
    if k.hi:
        [k.face([(x, y, z(x, y)), (x + 1.12, y, z(x + 1.12, y)), (x + 1.12, y + 1.12, z(x + 1.12, y + 1.12)), (x, y + 1.12, z(x, y + 1.12))], s) for z in (lambda x, y: .22 + .035 * math.sin(x * 2.3 + y) * math.cos(y * 1.7),) for x in (-2.24, -1.12, 0, 1.12) for y in (-2.24, -1.12, 0, 1.12)]
        [k.span(x - .3, x + .3, y - .3, y + .3, .36, .42, wood_l, bevel=.02) for x, y in ((-2.2, -2.2), (2.2, 2.2), (2.2, -2.2), (-2.2, 2.2))]; k.lathe_at(.9, .5, .22, [(.1, 0), (.14, .2), (.12, .2), (.09, .04), (0, .04)], 8, red); k.lathe_at(-.5, .9, .2, [(.3, 0), (.18, .2), (.16, .28), (0, .3)], 8, s); k.beam((.4, -.7, .24), (.75, -.5, .27), .06, .03, yel)
    else:
        k.face([(-2.24, -2.24, .22), (2.24, -2.24, .22), (2.24, 2.24, .22), (-2.24, 2.24, .22)], s)


@model('Dist_Fitness', cat='street', lods=3)
def dfit(k):
    """Outdoor gym: pull-up bar x -2.2..0, stepper at 2.2."""
    if k.far:
        for x in (-2.2, 0): k.cyl((x, 0, 0), (x, 0, 2.5), .06, .06, 4, blue, caps='')
        k.beam((-2.2, 0, 2.38), (0, 0, 2.38), .04, .04, P.chrome, caps=False)
        k.cyl((2.2, 0, .05), (2.2, 0, 1.55), .07, .07, 4, yel, caps='')
        k.span(1.5, 2.9, -.5, .7, 0, .06, dk, skip='d')
        return
    for x in (-2.2, 0): k.cyl((x, 0, 0), (x, 0, 2.5), .06, .06, 8 if k.hi else 5, blue); (k.lathe_at(x, 0, 0, [(.16, 0), (.16, .03), (.07, .06)], 8, dk), k.lathe_at(x, 0, 2.5, [(.07, 0), (0, .07)], 8, yel)) if k.hi else None
    k.cyl((-2.2, 0, 2.38), (0, 0, 2.38), .025, .025, 6 if k.hi else 4, P.chrome); k.cyl((-2.2, 0, 1.2), (0, 0, 1.2), .025, .025, 6 if k.hi else 4, P.chrome); [k.beam((-2.2 + s * 2.2, 0, 1.75), (-2.2 + s * 2.2, .55, 1.75), .05, .05, yel) for s in (0, 1)]
    k.span(1.5, 2.9, -.5, .7, 0, .05, dk, bevel=.01); k.cyl((2.2, 0, .05), (2.2, 0, 1.55), .07, .07, 8 if k.hi else 5, yel)
    if k.hi: [k.tube([(2.2, .02, 1.2), (2.2 + q * .22, .3, 1.35), (2.2 + q * .3, .34, 1.7)], .022, 5, blue) for q in (-1, 1)]
    [k.beam((2.2 + q * .18, -.1, .9), (2.2 + q * .2, .35, .25), .05, .05, blue) for q in (-1, 1)]; [k.box((2.2 + q * .2, .4, .24), (.16, .4, .05), dk, bevel=.015) for q in (-1, 1)]; k.box((2.2, .06, 1.62), (.3, .05, .2), P.white, bevel=.01)


@model('Dist_Pergola', cat='street', lods=3, ao=1.6)
def dperg(k):
    """Park shelter: posts at (+-2.1, +-1.5), roof top about 3.4."""
    if not k.far: k.span(-2.5, 2.5, -1.9, 1.9, -.03, .02, trav_d, skip='d')
    for x in (-2.1, 2.1):
        for y in (-1.5, 1.5):
            if not k.far: k.span(x - .2, x + .2, y - .2, y + .2, 0, .3, trav, bevel=.03, skip='d')
            k.beam((x, y, .3 if not k.far else 0), (x, y, 2.7), .18, .18, wood)
            if not k.far: k.beam((x, y, 2.1), (x - math.copysign(.6, x), y, 2.68), .1, .1, wood)
            if k.hi: k.beam((x, y, 2.1), (x, y - math.copysign(.6, y), 2.68), .1, .1, wood)
    if not k.far:
        [k.beam((-2.5, y, 2.75), (2.5, y, 2.75), .14, .2, wood) for y in (-1.5, 1.5)]; [k.beam((x, -1.9, 2.9), (x, 1.9, 2.9), .1, .14, wood) for x in (-2.1, 0, 2.1)]
    if k.hi: k.box((0, 0, 2.86), (.22, .22, .12), P.lamp)
    k.hip(4.6, 3.4, 2.94, .75, .3, P.tile, soffit=wood_l)


@model('Dist_Goal', cat='street', lods=3)
def dgoal(k):
    """Small football goal, mouth 3.8 x 2.3 along y, net toward +x."""
    w = P.white
    if k.far:
        [k.beam((0, y, 0), (0, y, 2.28), .10, .10, w, caps=False) for y in (-1.9, 1.9)]
        k.beam((0, -1.96, 2.28), (0, 1.96, 2.28), .10, .10, w, caps=False)
        k.beam((1.0, -1.9, .04), (1.0, 1.9, .04), .06, .06, P.galv, caps=False)
        return
    [k.cyl((0, y, 0), (0, y, 2.28), .06, .06, 8 if k.hi else 5, w) for y in (-1.9, 1.9)]; k.cyl((0, -1.96, 2.28), (0, 1.96, 2.28), .06, .06, 8 if k.hi else 5, w); [k.tube([(0, y, 2.28), (.45, y, 2.2), (1.0, y, .04), (0, y, .04)], .03, 5 if k.hi else 3, P.galv) for y in (-1.9, 1.9)]; k.beam((1.0, -1.9, .04), (1.0, 1.9, .04), .05, .05, P.galv)
    if k.hi:
        n = Mat(FABRIC, '#C9CCC8'); s = lambda a, b: (k.beam(a, b, .014, .014, n, caps=False))
        [s((.45, y, 2.2), (1.0, y, .05)) for y in (-1.5, -1.1, -.7, -.3, .1, .5, .9, 1.3, 1.7)]; [s((.45 + .55 * t, -1.9, 2.2 - 2.15 * t), (.45 + .55 * t, 1.9, 2.2 - 2.15 * t)) for t in (0, .2, .4, .6, .8)]; [s((0, y, z), (.45 + .55 * (2.2 - z) / 2.15, y, z)) for y in (-1.9, 1.9) for z in (.5, .95, 1.4, 1.85)]


@model('Dist_Hoop', cat='street', lods=3)
def dhoop(k):
    if k.far:
        k.beam((0, 0, 0), (0, 0, 3.0), .16, .16, blue, caps=False)
        k.span(-.9, .9, .4, .46, 2.75, 3.85, P.white)
        return
    k.span(-.4, .4, -.5, .4, 0, .16, P.concrete, bevel=.03, skip='d'); k.beam((0, 0, .16), (0, 0, 3.0), .16, .16, blue); k.beam((0, 0, 2.95), (0, .4, 3.35), .14, .14, blue); k.beam((0, 0, 2.3), (0, .4, 2.95), .07, .07, blue); k.span(-.9, .9, .4, .46, 2.75, 3.85, P.white, bevel=.02)
    if k.hi: [k.span(*q, .46, .47, *z, red, skip='b') for q, z in (((-.3, .3), (3.0, 3.05)), ((-.3, .3), (3.4, 3.45)), ((-.3, -.25), (3.0, 3.45)), ((.25, .3), (3.0, 3.45)), ((-.86, .86), (2.79, 2.84)), ((-.86, .86), (3.77, 3.82)))]
    k.tube([(.23 * math.cos(TAU * i / 12), .76 + .23 * math.sin(TAU * i / 12), 2.98) for i in range(13)], .018, 5 if k.hi else 3, Mat(PMETAL, '#D9642A')); k.beam((0, .46, 2.98), (0, .55, 2.98), .1, .04, dk)
    if k.hi: [k.beam((.22 * math.cos(TAU * i / 10), .76 + .22 * math.sin(TAU * i / 10), 2.97), (.13 * math.cos(TAU * (i + .5) / 10), .76 + .13 * math.sin(TAU * (i + .5) / 10), 2.58), .012, .012, P.white, caps=False) for i in range(10)]


@model('Dist_FuelCanopy', cat='building', ao=2)
def dfuel(k):
    """Fuel canopy 14 x 8.5 m, underside 4.45, pump island in the middle; sign on +y."""
    k.span(-7, 7, -4.25, 4.25, 4.5, 5.12, pmw, bevel=.04); [k.span(-7.03, 7.03, *sorted((s * 4.25, s * 4.3)), 4.56, 5.04, red, skip='b') for s in (-1, 1)]; [k.span(*sorted((s * 7.0, s * 7.05)), -4.2, 4.2, 4.56, 5.04, red, skip='b') for s in (-1, 1)]
    for x in (-5.2, 5.2): k.span(x - .45, x + .45, -.45, .45, 0, .3, P.concrete, bevel=.04, skip='d'); k.span(x - .22, x + .22, -.22, .22, .3, 4.5, pmw, skip='td'); k.span(x - .24, x + .24, -.24, .24, .3, 1.3, red, skip='td')
    [k.span(x - .7, x + .7, y - .25, y + .25, 4.44, 4.5, P.lamp) for x in (-3.4, 0, 3.4) for y in (-2, 2)]; k.span(-1.7, 1.7, -.65, .65, 0, .16, P.concrete, bevel=.05, skip='d'); [k.lathe_at(x, 0, .16, [(.09, 0), (.09, .85), (0, .9)], 8, yel) for x in (-1.45, 1.45)]
    k.span(-.5, .5, -.32, .32, .16, 1.75, pmw, bevel=.04); k.span(-.52, .52, -.34, .34, 1.4, 1.95, red, bevel=.04)
    for s in (-1, 1): k.face([(-.3, s * .345, 1.5), (.3, s * .345, 1.5), (.3, s * .345, 1.8), (-.3, s * .345, 1.8)][::-s], Mat(EMIT, '#7FC8B8')); k.span(-.36, .36, *sorted((s * .32, s * .335)), .4, 1.2, dk, skip='b'); [k.box((x, s * .4, 1.05), (.1, .12, .26), c, bevel=.02) for x, c in ((-.2, grn), (.2, dk))]; [k.tube([(x, s * .4, .95), (x + .1, s * .52, .5), (x + .3, s * .42, .45), (x + .32, s * .36, 1.3)], .02, 5, P.rubber) for x in ((-.2, .2) if k.hi else ())]
    k.box((2.3, .0, .5), (.5, .5, 1.0), dk, bevel=.04)


@model('Dist_Board', cat='sign', lods=1)
def dboard(k): k.span(-3.8, 3.8, -.08, .1, -.67, .67, Mat(PMETAL, '#2C6E9E', 2), bevel=.03); [k.span(-3.72, 3.72, -.095, -.08, z, z + .05, P.gold, skip='f') for z in (-.6, .55)]; [k.span(*sorted((s * 3.67, s * 3.72)), -.095, -.08, -.6, .6, P.gold, skip='f') for s in (-1, 1)]


@model('Dist_Flag', cat='sign', lods=2)
def dflag(k):
    """Waving flag cloth 1.85 x 1.15 hung at x 0, centre z 0; star and crescent on both faces."""
    r = Mat(FABRIC, '#C4252B'); w = Mat(FABRIC, '#F2EFE8'); f = lambda x: .09 * math.sin(x * 3.6) * min(1, x * 1.4); n = 8 if k.hi else 3
    for i in range(n): a, b = .04 + 1.85 * i / n, .04 + 1.85 * (i + 1) / n; q = [(a, f(a), -.575), (b, f(b), -.575), (b, f(b), .575), (a, f(a), .575)]; k.face(q, r); k.face(q[::-1], r)
    if k.hi:
        for s in (-1, 1):
            P2 = lambda x, z: (x, f(x) + s * .012, z); m = 12; c0, r0, c1, r1 = .66, .29, .73, .232
            for i in range(m):
                t0, t1 = math.radians(28 + 304 * i / m), math.radians(28 + 304 * (i + 1) / m); u = lambda t: P2(c0 + r0 * math.cos(t), r0 * math.sin(t)); v = lambda t: P2(c1 + r1 * math.cos(t), r1 * math.sin(t)); q = [u(t0), u(t1), v(t1), v(t0)]; k.face(q[::s], w); k.face(q[::-s], w)
            st = [(1.1 + (.145 if i % 2 == 0 else .057) * math.cos(math.pi + math.pi * i / 5), (.145 if i % 2 == 0 else .057) * math.sin(math.pi + math.pi * i / 5)) for i in range(10)]; [k.face([P2(1.1, 0), P2(*st[i]), P2(*st[(i + 1) % 10])][::-s], w) for i in range(10)]
    k.beam((.0, 0, -.6), (0, 0, .6), .03, .03, P.white)


@model('Dist_Pole', cat='street', lods=1)
def dpole(k): k.lathe([(.3, 0), (.3, .16), (.12, .22), (.075, .4), (.045, 8.0), (.045, 8.0)], 8, P.white, crease=30); k.lathe_at(0, 0, 7.98, [(.05, 0), (.09, .08), (0, .18)], 8, P.gold)


# ---------------------------------------------------------------- gardens and parks
@model('Park_Gazebo', cat='street', lods=3, ao=1.8)
def gazebo(k):
    """Lakeside gazebo 4.8 m square, table and two benches."""
    if k.far:
        k.span(-2.4, 2.4, -2.4, 2.4, 0, .2, wood_l, skip='d')
        for x in (-2.1, 2.1):
            for y in (-2.1, 2.1): k.beam((x, y, .2), (x, y, 2.95), .17, .17, wood, caps=False)
        k.lathe([(3.95, 2.98), (0, 4.9)], 4, P.tile, start=math.pi / 4, smooth=False)
        return
    k.span(-2.4, 2.4, -2.4, 2.4, 0, .2, wood_l, skip='d'); [k.span(-2.4 + i * .4 - .008, -2.4 + i * .4 + .008, -2.38, 2.38, .2, .203, wood.dark(.6), skip='dfblr') for i in range(1, 12)] if k.hi else None; k.span(-2.45, 2.45, -2.45, 2.45, .02, .14, wood, skip='td')
    for x in (-2.1, 2.1):
        for y in (-2.1, 2.1): k.beam((x, y, .2), (x, y, 2.9), .17, .17, wood); [k.beam((x, y, 2.3), (x - math.copysign(.6, x) * a, y - math.copysign(.6, y) * (1 - a), 2.88), .09, .09, wood) for a in (0, 1)]
    for s in 'blr':
        with k.side(s, 4.2, 4.2)[0]: k.rail_run([(-2.1, 0), (2.1, 0)], .2, .85, wood, gap=.34)
    for y in (-2.1, 2.1): k.beam((-2.4, y, 2.95), (2.4, y, 2.95), .14, .18, wood); k.beam((y, -2.4, 2.95), (y, 2.4, 2.95), .14, .18, wood)
    n = 8 if 0 else 4; k.lathe([(3.95, 2.98), (1.1, 4.0), (1.1, 4.0)], 4, P.tile, start=math.pi / 4, smooth=False); k.lathe([(.9, 4.0), (.9, 4.3)], 4, wood_l, start=math.pi / 4, smooth=False); k.lathe([(1.35, 4.28), (0, 4.95)], 4, P.tile, start=math.pi / 4, smooth=False); k.lathe([(0, 3.02), (3.9, 2.96)], 4, wood_l.dark(.7), start=math.pi / 4, smooth=False); k.lathe_at(0, 0, 4.9, [(.08, 0), (.13, .12), (0, .4)], 6, wood)
    slats(k, -.8, .8, 0, .78, 5, .2, wood_l); [k.beam((x, -.35, .2), (x, .35, .72), .08, .08, wood) for x in (-.6, .6)]; [k.beam((x, .35, .2), (x, -.35, .72), .08, .08, wood) for x in (-.6, .6)]
    for y in (-1.2, 1.2): slats(k, -.95, .95, y, .51, 3, .15, wood_l); [k.beam((x, y, .2), (x, y, .47), .36, .08, wood, up=(1, 0, 0)) for x in (-.75, .75)]


@model('Park_FlowerBed', cat='nature', lods=3, ao=1.2)
def fbed(k):
    """Stone planter 3.6 x 1.2 m full of flowers (mobile-budgeted botanical clusters)."""
    if k.far:
        k.span(-1.84, 1.84, -.64, .64, 0, .36, trav, skip='d')
        k.span(-1.65, 1.65, -.46, .46, .34, .58, P.leaf, skip='d')
        return
    k.span(-1.8, 1.8, -.6, .6, 0, .3, trav_d, skip='td'); k.span(-1.86, 1.86, -.66, -.46, .26, .36, trav, bevel=.02 if k.hi else 0); k.span(-1.86, 1.86, .46, .66, .26, .36, trav, bevel=.02 if k.hi else 0); [k.span(*sorted((s * 1.66, s * 1.86)), -.46, .46, .26, .36, trav) for s in (-1, 1)]; k.face([(-1.7, -.5, .3), (1.7, -.5, .3), (1.7, .5, .3), (-1.7, .5, .3)], P.soil)
    cols = ('#D8574A', '#E9B43C', '#A867B0', '#F0E6D8', '#E07C9A')
    N = 7 if k.hi else 4
    for i in range(N):
        x = -1.45 + 2.9 * i / (N - 1); y = .2 * math.sin(i * 2.4); r = .3 + .05 * math.sin(i * 1.7); k.blob((x, y, .42), (r, r * .9, r * .62), P.leaf_l if i % 3 else P.leaf, 0, .18, seed=i)
        if k.hi: [k.lathe_at(x + .15 * math.cos(a + i), y + .15 * math.sin(a + i), .5 + .04 * j, [(.02, 0), (.085, .05), (0, .075)], 5, Mat(PAINT, cols[(i // 2 + j) % 5])) for j, a in enumerate((0, 3.1))]
        else: k.span(x - .14, x + .14, y - .12, y + .12, .52, .60, Mat(PAINT, cols[i % 5]), skip='d')


@model('Park_LanternPost', cat='street', lods=3)
def lpost(k):
    """Timber lantern post: hook over z 0.65 at 4.25; the glowing bulb of the builder hangs at 4.0."""
    if k.far:
        k.beam((0, 0, 0), (0, 0, 4.4), .14, .14, wood, caps=False)
        k.beam((0, 0, 4.28), (0, .78, 4.28), .09, .11, wood, caps=False)
        k.box((0, .65, 3.98), (.28, .28, .32), dk)
        return
    k.span(-.17, .17, -.17, .17, 0, .3, trav, bevel=.03 if k.hi else 0, skip='d'); k.beam((0, 0, .3), (0, 0, 4.4), .14, .14, wood); k.lathe_at(0, 0, 4.4, [(.11, 0), (0, .12)], 4, wood, start=math.pi / 4, smooth=False); k.beam((0, -.12, 4.28), (0, .82, 4.28), .09, .11, wood); k.beam((0, .06, 3.75), (0, .5, 4.24), .07, .08, wood)
    k.beam((0, .65, 4.2), (0, .65, 4.3), .03, .03, dk); k.lathe_at(0, .65, 4.14, [(.2, 0), (.05, .1), (0, .1)], 6, dk, crease=20)
    if k.hi: [k.beam((.17 * math.cos(TAU * i / 6), .65 + .17 * math.sin(TAU * i / 6), 3.84), (.17 * math.cos(TAU * i / 6), .65 + .17 * math.sin(TAU * i / 6), 4.15), .02, .02, dk, caps=False) for i in range(6)]
    k.lathe_at(0, .65, 3.8, [(0, 0), (.18, 0), (.18, .05), (0, .05)], 6, dk, crease=20)


@model('Park_Sign', cat='sign', lods=1)
def psg(k): [k.beam((x, .04, 0), (x, .04, 2.5), .1, .1, wood) for x in (-1.1, 1.1)]; [k.lathe_at(x, .04, 2.5, [(.075, 0), (0, .09)], 4, wood, start=math.pi / 4, smooth=False) for x in (-1.1, 1.1)]; k.span(-1.45, 1.45, -.055, -.005, 1.66, 2.34, Mat(PMETAL, '#2B8583', 2), bevel=.02); [k.span(-1.4, 1.4, -.063, -.055, z, z + .03, P.white, skip='f') for z in (1.7, 2.27)]


@model('Park_Board', cat='sign', lods=1)
def pbd(k): [k.beam((x, 0, 0), (x, 0, 2.25), .14, .14, wood) for x in (-1.1, 1.1)]; k.span(-1.05, 1.05, -.05, .05, .95, 2.12, wood_l, bevel=.01); [k.span(-1.1, 1.1, -.08, .08, z, z + .09, wood) for z in (.9, 2.1)]; k.span(-.8, .8, -.066, -.05, 1.12, 2.0, Mat(PAINT, '#EDE3C8'), skip='f'); [k.face([(q * 1.45, y, 2.2) if 1 else 0 for y in (0,)] + [], wood) for q in ()]; [k.face([(1.4, s * .42, 2.26), (-1.4, s * .42, 2.26), (-1.4, 0, 2.55), (1.4, 0, 2.55)][::s], P.tile_old) for s in (-1, 1)]; k.face([(-1.4, -.42, 2.26), (-1.4, .42, 2.26), (1.4, .42, 2.26), (1.4, -.42, 2.26)], wood); [k.face([(s * 1.4, -.42, 2.26), (s * 1.4, .42, 2.26), (s * 1.4, 0, 2.55)][::s], wood) for s in (-1, 1)]


@model('Park_Picket', cat='farm', lods=2)
def picket(k):
    """Low white garden fence, 1.2 m bay along y."""
    w = Mat(WOOD, '#E8E4D8')
    if not k.hi:
        k.span(-.05, .05, -.6, -.5, 0, .95, w, skip='d')
        k.span(-.03, .02, -.55, .6, .12, .78, w, skip='d')
        return
    k.span(-.05, .05, -.6, -.5, 0, .95, w, skip='d'); [k.span(-.045, -.015, -.6, .6, z, z + .07, w) for z in (.24, .62)]
    for i in range(6): y = -.42 + i * .19; k.span(-.01, .015, y - .05, y + .05, .08, .76, w, skip='td'); k.face([(.015, y - .05, .76), (.015, y + .05, .76), (.015, y, .85)], w); k.face([(-.01, y + .05, .76), (-.01, y - .05, .76), (-.01, y, .85)], w)


@model('Farm_Arch', cat='farm', lods=3, ao=1.6)
def farch(k):
    """Entrance over a road along x: posts at y +-4.8, sign faces -x."""
    for y in (-4.8, 4.8):
        k.span(-.5, .5, y - .5, y + .5, 0, .9, P.rock, bevel=.08, skip='d')
        if k.far:
            k.beam((0, y, .9), (0, y, 4.75), .35, .32, wood, caps=False)
        else:
            [k.beam((x, y, .9), (x, y, 4.75), .2, .24, wood) for x in (-.16, .16)]
            k.beam((0, y, 3.3), (0, y - math.copysign(1.3, y), 4.5), .16, .18, wood)
            if k.hi:
                k.span(-.54, .54, y - .54, y + .54, .9, 1.0, P.slab, bevel=.02)
                k.box((-.42, y, 2.65), (.20, .20, .30), P.lamp)
    k.beam((0, -5.7, 4.6), (0, 5.7, 4.6), .3, .32, wood, caps=not k.far)
    k.span(-.36, -.26, -3.8, 3.8, 4.2, 5.24, Mat(WOOD, '#8E3B32'), bevel=.03)
    if not k.far:
        k.beam((0, -5.3, 5.35), (0, 5.3, 5.35), .22, .2, wood); [k.beam((0, y, 4.7), (0, y, 5.35), .14, .14, wood) for y in (-4.8, 4.8)]
        [k.span(-.372, -.36, -3.72, 3.72, z, z + .06, P.white, skip='r') for z in (4.27, 5.11)]
    [k.face([(s * .8, -5.9, 5.42), (s * .8, 5.9, 5.42), (0, 5.9, 5.85), (0, -5.9, 5.85)][::s], P.tile_old) for s in (-1, 1)]
    if not k.far:
        k.face([(-.8, 5.9, 5.42), (.8, 5.9, 5.42), (.8, -5.9, 5.42), (-.8, -5.9, 5.42)], wood); [k.face([(-.8, s * 5.9, 5.42), (.8, s * 5.9, 5.42), (0, s * 5.9, 5.85)][::-s], wood) for s in (-1, 1)]


# ---------------------------------------------------------------- circuits
@model('Race_Pit', cat='building', lods=3, ao=2.6)
def pit(k):
    """Pit building 33.6 x 9.6 m, three open garages to +y, race office on the roof."""
    W, D, H = 33.6, 9.6, 4.9; wm = PV('#DAD8D0'); acc = Mat(PMETAL, '#B8362B', 2)
    if k.far:
        k.span(-17.0, 17.0, -4.8, 4.8, 0, H + .3, wm, skip='d')
        k.span(-17.0, 17.0, 4.8, 5.05, H - .62, H, acc, skip='b')
        k.span(-9.5, 9.5, -4.4, 2.0, H + .3, H + 3.4, wm, skip='d')
        return
    k.span(-19.8, 19.8, -6.9, 11.5, 0, .07, P.concrete, skip='d'); [k.span(-19.8 + i * 4.4 - .02, -19.8 + i * 4.4 + .02, -6.9, 11.5, .07, .074, P.plinth, skip='dfblr') for i in range(1, 9)]
    for s in 'blr':
        L = W if s == 'b' else D
        with k.side(s, W, D)[0]:
            hs = [(-14 + i * 4, 3.0, 1.8, .9) for i in range(8)] if s == 'b' else [(0, 2.2, 1.8, 1.2)]; k.wall(-L / 2, L / 2, 0, H, wm, [k.hole(*q) for q in hs]); [k.window(*q, 'pvc2', frame=dk) for q in hs]; k.span(-L / 2 - .06, L / 2 + .06, 0, .08, 0, .7, dk, skip='bd')
    inn = PV('#C9CCCB'); X, Y = 16.55, 4.55
    k.face([(-X, 4.0, H - .4), (X, 4.0, H - .4), (X, -Y, H - .4), (-X, -Y, H - .4)][::1], P.white); k.face([(X, -Y, .07), (-X, -Y, .07), (-X, -Y, H), (X, -Y, H)], inn)
    [k.face([(s * X, -Y, .07), (s * X, Y, .07), (s * X, Y, H), (s * X, -Y, H)][::s], inn) for s in (-1, 1)] if 0 else [k.span(*sorted((s * 16.5, s * 16.6)), -Y, Y, .07, H, inn, skip='td') for s in (-1, 1)]
    for x in (-5.6, 5.6): k.span(x - .12, x + .12, -Y, 4.1, .07, H - .4, inn, skip='td')
    for i, x in enumerate((-16.8, -5.6, 5.6, 16.8)): k.span(x - .38, x + .38, 4.1, 4.9, 0, H - .5, dk, skip='d'); k.span(x - .4, x + .4, 4.88, 4.92, .5, 1.5, acc, skip='b')
    k.span(-17.2, 17.2, 4.0, 5.0, H - .75, H + .15, dk, bevel=.04); k.span(-17.0, 17.0, 5.0, 5.05, H - .62, H - .02, acc, skip='b')
    for i in range(3):
        x = -11.2 + i * 11.2; k.span(x - 4.9, x + 4.9, 4.15, 4.35, H - 1.35, H - .75, P.galv); k.lettering(x, H - .32, 2.6, .36, 5.07, P.white, 'PIT %d' % (i + 1)) if 0 else None
        k.lettering(x, H - .32, 2.4, .36, 5.07, P.white, ('PIT 3', 'PIT 2', 'PIT 1')[i])
        k.span(x - 3.6, x - 1.2, -4.5, -3.9, .07, 1.0, acc, bevel=.02); k.span(x - 3.7, x - 1.1, -4.52, -3.8, 1.0, 1.06, P.galv); k.span(x + .2, x + 3.4, -4.52, -4.44, 1.3, 2.7, dk); [k.lathe_at(x + 4.2, -3.9 + j * .0, .07 + j * .27, [(.17, 0), (.34, 0), (.36, .13), (.34, .26), (.17, .26)], 12 if k.hi else 7, P.rubber, crease=35) for j in range(4)]; [k.span(x - 1.4 + j * 2.0, x - .4 + j * 2.0, -1, 1, H - .46, H - .41, P.lamp) for j in range(2)]
        [k.span(x + q - .06, x + q + .06, 1.0, 9.6, .07, .076, yel, skip='dfblr') for q in (-2.2, 2.2)]
    k.span(-17.1, 17.1, -5.1, 5.1, H + .1, H + .35, dk); k.flat_roof(W, D, H + .3, P.plinth, dk, h=.35)
    # office floor with glass front and terrace
    z = H + .35; k.span(-9.5, 9.5, -4.4, 1.6, z, z + 3.0, wm, skip='d'); k.pane(-9.2, 9.2, z + .4, z + 2.6, 1.61) if 0 else None
    with k.at(0, 1.62, 0): k.pane(-9.2, 9.2, z + .35, z + 2.6, 0); [k.span(-9.2 + i * 2.3 - .04, -9.2 + i * 2.3 + .04, 0, .08, z + .3, z + 2.65, dk, skip='b') for i in range(9)]
    k.span(-10.2, 10.2, -5.0, 3.0, z + 3.0, z + 3.25, dk, bevel=.04); k.span(-10.1, 10.1, 3.0, 3.03, z + 3.03, z + 3.2, acc, skip='b'); k.rail_run([(-16.6, 4.7), (16.6, 4.7)], z, 1.0, P.galv, gap=.6)


@model('Race_Stand', cat='building', lods=3, ao=2)
def stand(k):
    """Grandstand 22 m; tier heights match the seated spectators (seat tops .82, 1.44, 2.06)."""
    c = P.concrete; st = P.galv
    if k.far:
        k.span(-11, 11, -3.2, 3.6, 0, 2.2, c, skip='d')
        k.span(-11.4, 11.4, -3.6, 4.0, 5.0, 5.9, Mat(PMETAL, '#C7CDD0'))
        k.span(-11.45, 11.45, 3.95, 4.05, 5.5, 6.0, Mat(PMETAL, '#B8362B', 2))
        return
    k.span(-11, 11, -3.2, 3.6, 0, .36, c, bevel=.03, skip='d'); cols = (Mat(PMETAL, '#2C6E9E'), pmw, red)
    for t in range(3):
        s = .82 + t * .62; z = 1.65 - t * 1.45; f = .36 if t == 0 else s - .46
        if t: k.span(-10.4, 10.4, z - .45, z + .85, f - .16, f, c); k.span(-10.4, 10.4, z + .8, z + .85, .36, f - .16, P.plinth, skip='td')
        n = 26 if k.hi else 1; g = 20.4 / n
        for i in range(n):
            x = -10.2 + g * (i + .5)
            if k.hi: m = cols[(i // 9 + t) % 3]; k.span(x - .3, x + .3, z - .26, z + .26, s - .08, s, m, skip='d'); k.face([(x - .3, z - .24, s), (x + .3, z - .24, s), (x + .3, z - .32, s + .42), (x - .3, z - .32, s + .42)][::-1], m); k.face([(x - .3, z - .24, s), (x + .3, z - .24, s), (x + .3, z - .32, s + .42), (x - .3, z - .32, s + .42)], m.dark(.8))
            else: k.span(-10.2, 10.2, z - .3, z + .26, s - .08, s + .02, cols[0]); k.span(-10.2, 10.2, z - .32, z - .24, s, s + .42, cols[0])
        k.span(-10.3, 10.3, z - .12, z + .06, f, s - .08, st, skip='td')
    k.span(-11, 11, -3.2, -2.95, .36, 3.2, PV('#D5D0C2'), skip='d'); k.rail_run([(-10.8, 3.4), (10.8, 3.4)], .36, .95, st, gap=.9)
    for x in (-10.1, -3.4, 3.4, 10.1): k.beam((x, -2.75, .36), (x, -2.75, 5.0), .22, .26, dk); k.beam((x, -3.1, 4.9), (x, 3.7, 5.65), .16, .24, dk); k.beam((x, -2.7, 3.6), (x, -.6, 5.05), .1, .12, dk)
    n = 22 if k.hi else 2; rf = Mat(PMETAL, '#C7CDD0')
    for i in range(n): x0, x1 = -11.4 + 22.8 * i / n, -11.4 + 22.8 * (i + 1) / n; m = rf if i % 2 else rf.dark(.9); q = [(x0, -3.6, 5.05), (x1, -3.6, 5.05), (x1, 4.0, 5.88), (x0, 4.0, 5.88)]; k.face(q, m); k.face([(a, b, c_ - .05) for a, b, c_ in q][::-1], m.dark(.6))
    k.span(-11.45, 11.45, 3.95, 4.05, 5.5, 6.0, Mat(PMETAL, '#B8362B', 2)); k.span(-11.45, 11.45, -3.68, -3.58, 4.9, 5.1, dk)


@model('Race_Flood', cat='street', lods=3, ao=1.4)
def flood(k):
    """Floodlight mast 14.6 m, lamps look to +y."""
    if k.far:
        k.beam((0, 0, 0), (0, 0, 13.6), .48, .48, P.galv, caps=False)
        k.span(-1.85, 1.85, -.2, .16, 13.4, 15.0, dk)
        k.face([(1.7, .17, 13.6), (-1.7, .17, 13.6), (-1.7, .17, 14.8), (1.7, .17, 14.8)], P.lamp)
        return
    k.span(-.8, .8, -.8, .8, 0, .9, P.concrete, bevel=.08, skip='d'); truss(k, (0, 0, .9), (0, 0, 13.6), .55, P.galv); k.span(-1.9, 1.9, -.25, -.1, 13.2, 15.0, dk) if not k.hi else [k.beam((-1.9, -.1, z), (1.9, -.1, z), .1, .1, dk) for z in (13.4, 14.2, 15.0)]; [k.beam((x, -.1, 13.4), (x, -.1, 15.0), .09, .09, dk) for x in (-1.8, 0, 1.8)]
    for i in range(4):
        for j in range(2):
            with k.at(-1.35 + i * .9, .12, 13.8 + j * .85, 0, rx=-24): k.span(-.36, .36, -.12, .1, -.3, .3, dk, bevel=.04 if k.hi else 0); k.face([(.3, .105, -.24), (-.3, .105, -.24), (-.3, .105, .24), (.3, .105, .24)], P.lamp)
    k.span(-1.0, 1.0, -.9, -.2, 12.5, 12.58, P.galv); k.rail_run([(-1.0, -.25), (-1.0, -.9), (1.0, -.9), (1.0, -.25)], 12.58, .9, P.galv, bars=False)


@model('Race_Kiosk', cat='street')
def rkiosk(k):
    """Race registration desk with a results board."""
    a = Mat(PMETAL, '#B8362B', 2); k.span(-1.2, 1.2, -.8, .8, 0, .14, P.slab, bevel=.03, skip='d'); k.span(-.9, .9, -.45, .45, .14, 1.02, dk, bevel=.03, skip='d'); k.span(-.8, .8, .45, .47, .28, .9, a, skip='b'); k.span(-1.0, 1.0, -.55, .58, 1.02, 1.1, P.white, bevel=.02)
    [k.beam((x, -.5, .14), (x, -.5, 3.1), .08, .08, P.galv) for x in (-.95, .95)]; k.span(-1.2, 1.2, -.58, -.42, 2.25, 3.05, dk, bevel=.03); [k.face([(1.05, -.415, 2.78 - i * .2), (-1.05, -.415, 2.78 - i * .2), (-1.05, -.415, 2.9 - i * .2), (1.05, -.415, 2.9 - i * .2)], Mat(EMIT, c)) for i, c in enumerate(('#E8C15A', '#6FC3A8', '#6FC3A8'))]; k.span(-1.2, 1.2, -.6, .7, 3.1, 3.18, a)
    k.box((.45, .05, 1.3), (.42, .06, .32), dk, bevel=.02); k.face([(.63, .085, 1.17), (.27, .085, 1.17), (.27, .085, 1.43), (.63, .085, 1.43)], Mat(EMIT, '#5BC4B4')); k.lathe_at(-.5, .1, 1.1, [(.13, 0), (.15, .1), (.14, .22), (.06, .29), (0, .3)], 10, red); k.box((-.05, .2, 1.115), (.3, .2, .03), P.white)


@model('Race_Gantry', cat='street', lods=3, ao=1.4)
def rgantry(k):
    """Start bridge scaled along x by the builder (nominal half span 7.85); light pods x -2.8..2.8 on -y at 5.05."""
    S = 7.85
    if k.far:
        for x in (-S, S): k.beam((x, 0, 0), (x, 0, 6.2), .55, .55, dk, caps=False)
        k.span(-S, S, -.36, .36, 5.4, 6.5, dk)
        return
    for x in (-S, S): k.span(x - .6, x + .6, -.6, .6, 0, .7, P.concrete, bevel=.06, skip='d'); truss(k, (x, 0, .7), (x, 0, 6.2), .5, dk)
    truss(k, (-S, 0, 6.15), (S, 0, 6.15), .5, dk); k.span(-S + .4, S - .4, -.34, .34, 5.5, 6.5, dk, bevel=.04)
    n = 24 if k.hi else 12; a = Mat(PMETAL, '#B8362B', 2)
    for s in (-1, 1):
        for i in range(n):
            for j in range(2): x0, x1 = -S + .4 + (2 * S - .8) * i / n, -S + .4 + (2 * S - .8) * (i + 1) / n; z = 5.52 + j * .13; q = [(x0, s * .345, z), (x1, s * .345, z), (x1, s * .345, z + .13), (x0, s * .345, z + .13)]; k.face(q if s < 0 else q[::-1], P.white if (i + j) % 2 else Mat(PAINT, '#26282A'))
        k.span(-S + .4, S - .4, *sorted((s * .34, s * .36)), 6.38, 6.5, a)
    with k.at(0, 0, 0, 180): k.lettering(0, 6.08, 5.0, .4, .352, P.white, 'START  FINISH')
    k.lettering(0, 6.08, 5.0, .4, .352, P.white, 'START  FINISH')
    for i in range(5): x = -2.8 + i * 1.4; k.span(x - .36, x + .36, -.5, -.22, 4.6, 5.5, dk, bevel=.04); k.span(x - .3, x + .3, -.62, -.5, 5.32, 5.36, dk)
    m = 12
    for i in range(m):
        for j in range(2): x0, x1 = -6 + i, -5 + i; y = -.6 + j * .6; k.face([(x0, y, .012), (x1, y, .012), (x1, y + .6, .012), (x0, y + .6, .012)], P.white if (i + j) % 2 else Mat(PAINT, '#26282A'))


# ---------------------------------------------------------------- open sea
@model('Sea_Keeper', cat='building')
def keeper(k):
    """Lighthouse keeper's house 7 x 5 m on a stone base."""
    wm = PV('#EFEBE0'); k.span(-3.7, 3.7, -2.7, 2.7, 0, 1.1, trav_d, bevel=.06, skip='d')
    with k.at(0, 0, 1.1):
        for s in 'fblr':
            L = 7 if s in 'fb' else 5; ws = [(u, .9, 1.0, 1.2, 'pvc2') for u in ((-2.2, 2.2) if s in 'fb' else (0,))]; fac(k, s, 7, 5, 0, 3.0, wm, ws, doors=[(0, 1.0, 2.1, P.blue, {})] if s == 'f' else [], frame=P.white)
        k.hip(7, 5, 3.0, 1.6, .4, P.tile, soffit=P.white); k.chimney(1.8, -.8, 3.6, 1.3)


@model('Sea_Buoy', cat='street', lods=3)
def buoy(k):
    a = Mat(PMETAL, '#C04334', 2)
    if k.far:
        k.lathe([(0, -.4), (1.2, .1), (0, .6)], 6, a)
        k.cyl((0, 0, .55), (0, 0, 2.4), .35, .15, 5, a, caps='')
        return
    k.lathe([(0, -.45), (.9, -.45), (1.2, -.1), (1.2, .25), (.95, .5), (.3, .6), (0, .6)], 14 if k.hi else 8, a, crease=30); k.lathe([(1.23, -.05), (1.23, .15)], 14 if k.hi else 8, P.white)
    [k.beam((.5 * math.cos(TAU * i / 4), .5 * math.sin(TAU * i / 4), .5), (.2 * math.cos(TAU * i / 4), .2 * math.sin(TAU * i / 4), 2.2), .07, .07, a) for i in range(4)]; k.lathe_at(0, 0, 2.2, [(.32, 0), (.32, .06), (.12, .08), (.12, .3), (0, .36)], 8 if k.hi else 5, P.lamp, crease=20); k.lathe_at(0, 0, 1.3, [(.34, 0), (.34, .04), (0, .04)], 8 if k.hi else 5, a)


@model('Shop_Fishmonger', cat='building', lods=3, ao=2.2)
def fishmonger(k):
    """Lakeside fishmonger pavilion 7.2 x 5.2 m, front +y: stone plinth, timber & tile stall, striped awning, stainless iced counter."""
    nv = Mat(PMETAL, '#1B3E63'); aw_b = Mat(FABRIC, '#1E4D7B'); aw_w = Mat(FABRIC, '#F2EFE6'); ice = Mat(PAINT, '#D9EEF5'); tile_w = Mat(TILE, '#ECEFEA')
    if k.far:
        k.span(-3.6, 3.6, -2.6, 2.6, 0, .14, trav, skip='d')
        k.span(-3.4, 3.4, -2.26, -2.04, .14, 3.06, trav, skip='d')
        k.span(-2.45, 2.45, .42, 1.68, .14, 1.02, tile_w, skip='d', top=ice)
        with k.at(0, -.30, 0): k.hip(7.2, 4.1, 3.18, .88, .24, P.tile, soffit=wood_l)
        k.span(-3.32, 3.32, 1.74, 1.98, 3.10, 3.82, nv)
        k.face([(-3.45, 1.40, 3.04), (3.45, 1.40, 3.04), (3.45, 3.02, 2.58), (-3.45, 3.02, 2.58)][::-1], aw_b)
        return
    # Cut-stone quay deck & curbed border
    k.span(-3.6, 3.6, -2.6, 2.6, 0, .11, trav, bevel=.02, skip='d')
    k.span(-3.66, 3.66, -2.66, 2.66, 0, .08, trav_d, skip='td')
    # Rear stone masonry wall with white ceramic prep backsplash + oak side walls & timber posts
    k.span(-3.4, 3.4, -2.26, -2.04, .11, 3.06, trav, bevel=.02, skip='d')
    k.span(-3.18, 3.18, -2.04, -2.01, .85, 2.15, tile_w, skip='b')
    for sx in (-1, 1):
        k.span(*sorted((sx * 3.18, sx * 3.40)), -2.24, 1.35, .11, 3.06, wood, bevel=.02, skip='d')
        k.beam((sx * 3.24, 1.32, .11), (sx * 3.24, 1.32, 3.06), .16, .16, wood_l)
        if k.hi: k.beam((sx * 3.24, 1.32, 2.35), (sx * 3.24, .55, 3.02), .10, .10, wood)
    # Overhanging timber cornice + pitched terracotta hipped roof
    k.span(-3.72, 3.72, -2.45, 1.85, 3.02, 3.18, wood, bevel=.03)
    k.hip(7.3, 4.15, 3.18, .92, .22, P.tile, soffit=wood_l) if False else None
    with k.at(0, -.30, 0): k.hip(7.2, 4.1, 3.18, .88, .24, P.tile, soffit=wood_l)
    # Navy & cream striped coastal awning sloping over the front counter (y 1.38 .. 3.05)
    n_st = 9 if k.hi else 5
    for i in range(n_st):
        x0, x1 = -3.45 + 6.90 * i / n_st, -3.45 + 6.90 * (i + 1) / n_st
        m = aw_b if i % 2 == 0 else aw_w
        q = [(x0, 1.40, 3.04), (x1, 1.40, 3.04), (x1, 3.02, 2.58), (x0, 3.02, 2.58)]
        k.face(q[::-1], m); k.face(q, m.dark(.78))
        v = [(x0, 3.02, 2.58), (x1, 3.02, 2.58), (x1, 3.02, 2.42), (x0, 3.02, 2.42)]
        k.face(v[::-1], m); k.face(v, m.dark(.75))
    [k.beam((sx * 3.30, 1.38, 2.15), (sx * 3.30, 2.95, 2.56), .045, .045, P.iron, caps=False) for sx in (-1, 1)]
    # Illuminated sign header aligned with FishmongerShopSystem text at (0, 2.02, 3.46)
    k.span(-3.32, 3.32, 1.74, 1.98, 3.10, 3.82, nv, bevel=.03)
    k.span(-3.38, 3.38, 1.71, 2.01, 3.80, 3.88, P.gold, bevel=.015)
    k.span(-3.20, 3.20, 1.90, 2.00, 3.03, 3.10, P.lamp)
    # Stainless-steel & tiled refrigerated fish display counter + slanted crushed-ice bed
    k.span(-2.42, 2.42, .44, 1.66, .11, .96, tile_w, bevel=.02, skip='d')
    k.span(-2.45, 2.45, .42, 1.68, .11, .24, P.galv, skip='td')
    k.span(-2.48, 2.48, .38, 1.72, .94, 1.03, P.chrome, bevel=.018)
    # Sneeze-guard glass rail along front customer edge
    if k.hi:
        k.pane(-2.36, 2.36, 1.03, 1.34, 1.66)
        [k.cyl((x, 1.66, 1.03), (x, 1.66, 1.36), .018, .018, 6, P.chrome) for x in (-2.36, -.78, .78, 2.36)]
    # Slanted crushed-ice bed matching _iceBedRoot
    with k.at(0, 1.06, 1.03, rx=-8):
        k.span(-2.22, 2.22, -.52, .52, -.03, .05, ice, bevel=.02)
    # Rear prep shelves, stacked wooden fish crates, brass dial scale, lifebuoy
    [k.span(-2.8, 2.8, -2.02, -1.68, z, z + .05, wood_l) for z in (1.15, 1.68)]
    for cx, cy, rz in ((-2.35, -1.35, 8), (2.35, -1.35, -6), (-2.32, -1.34, -4)):
        z0 = .60 if rz == -4 else .11
        with k.at(cx, cy, z0, rz):
            k.span(-.46, .46, -.31, .31, 0, .48, wood_l, bevel=.015, skip='td')
            k.span(-.42, .42, -.27, .27, .04, .32, ice if rz != -6 else wood.dark(.7), skip='d')
    # Mechanical counter scale at (1.85, 0.78, 1.08)
    k.span(1.67, 2.03, .61, .95, 1.03, 1.16, P.chrome, bevel=.015)
    k.cyl((1.85, .78, 1.16), (1.85, .78, 1.36), .03, .025, 8, P.chrome)
    k.lathe_at(1.85, .78, 1.36, [(.15, 0), (.18, .035), (.16, .04), (0, .01)], 12 if k.hi else 6, P.gold)
    if k.hi:
        [k.span(x - .4, x + .4, -.3, -.1, 2.92, 2.98, P.lamp) for x in (-1.6, 1.6)]
        with k.at(3.41, -.3, 1.75, ry=90):
            k.lathe([(.24, -.04), (.36, -.04), (.38, 0), (.36, .04), (.24, .04), (.24, -.04)], 14, Mat(PMETAL, '#D9642A'))
