"""Selman Sokagi houses. The walk-in shell (room size, door opening, floor height) is identical to the original
hollow FBX so furniture, colliders and doors keep working; everything outside is remodelled."""
import math
from wk import *
from buildings import fac, grid, PV, PC
from loft import Flight, around, clear_glass, loft, ring

LILAC = Mat(PMETAL, '#9A8FB0'); TURQ = Mat(PMETAL, '#5E9C93'); MESH = Mat(PMETAL, '#33553E'); SHRUB = Mat(LEAF, '#4C6E38'); VINE = Mat(LEAF, '#6B8A3E')
trim = PC('#F1ECE0')


def bars(k, u, v, w, h, mat, belly=.0):
    if not k.hi: return
    n = max(3, int(w / .24))
    for i in range(n + 1): x = u - w / 2 + w * i / n; k.span(x - .011, x + .011, .07, .092, v - .02, v + h + .02, mat, skip='td')
    for z in (v + .12, v + h * .5, v + h - .12): k.span(u - w / 2 - .02, u + w / 2 + .02, .06, .08, z - .012, z + .012, mat, skip='b')


def shell(k, x0, x1, yb, yf, z1, t, ext, inn, dx, dw, dh, wins=(), side=(), back=(), z0=.04, leaf=None, floor=None, frame=None, casing=None, ftrim=None, well=None):
    """Hollow walk-in storey. Coordinates are world x / y; facade windows are given in world x too."""
    w, d = x1 - x0, yf - yb; cx, cy = (x0 + x1) / 2, (yb + yf) / 2; H = z1 - z0
    U = lambda x: x - cx   # the front frame of side('f') runs along +x
    fr = [(U(q[0]), *q[1:]) for q in wins]
    with k.side('f', w, d, cx, cy)[0]:
        k.wall(-w / 2, w / 2, 0, z1, ext, [k.hole(*q[:4]) for q in fr] + [(U(dx) - dw / 2, U(dx) + dw / 2, 0 if k.hi else 0, z0 + dh)], reveal=.18)
        for q in fr:
            kw = dict(q[5]) if len(q) > 5 else {}; b = kw.pop('bars', None); k.window(*q[:5], frame=kw.get('frame', frame), trim=ftrim, recess=.15); 
            if b: bars(k, *q[:4], b)
        c = casing or trim; a, b = U(dx) - dw / 2, U(dx) + dw / 2
        for q in ((a - .12, a), (b, b + .12)): k.span(*q, 0, .06, .1, z0 + dh, c, skip='bd')
        k.span(a - .12, b + .12, 0, .08, z0 + dh, z0 + dh + .14, c, skip='b'); k.span(a - .2, b + .2, 0, .5, 0, .07, P.slab, skip='bd')
        if not k.hi: k.face([(b, .012, 0), (a, .012, 0), (a, .012, z0 + dh), (b, .012, z0 + dh)], Mat(PAINT, '#3A3128'))
    for s in 'lr': fac(k, s, w, d, 0, z1, ext, side[s] if isinstance(side, dict) else side, cx, cy, frame=frame, trim=ftrim)
    fac(k, 'b', w, d, 0, z1, ext, back, cx, cy, frame=frame, trim=ftrim)
    k.wall_done = True
    if k.hi:
        fl = floor or P.wood_l; e = t + .04; xa, xb, ya, yb2 = x0 + e, x1 - e, yb + e, yf - e
        k.face([(x0, yb, z0 + .08), (x1, yb, z0 + .08), (x1, yf, z0 + .08), (x0, yf, z0 + .08)], fl); around(k, xa, xb, ya, yb2, well or (xa, xa, ya, ya), z1 - .1, inn, up=False)
        for (px, py, rz, L) in ((cx, yf - e, 180, w - 2 * e), (cx, yb + e, 0, w - 2 * e), (x0 + e, cy, -90, d - 2 * e), (x1 - e, cy, 90, d - 2 * e)):
            with k.at(px, py, 0, rz):
                hs = [(-(U(dx)) - dw / 2, -(U(dx)) + dw / 2, z0, z0 + dh)] if rz == 180 else []; k.wall(-L / 2, L / 2, z0 + .08, z1 - .1, inn, hs, reveal=0)
        # reveal of the doorway through the full wall thickness
        a, b, y0, y1, zt = dx - dw / 2, dx + dw / 2, yf - e, yf - .17, z0 + dh; m = P.wood_d
        k.face([(a, y1, z0), (a, y0, z0), (a, y0, zt), (a, y1, zt)], m); k.face([(b, y0, z0), (b, y1, z0), (b, y1, zt), (b, y0, zt)], m); k.face([(a, y1, zt), (a, y0, zt), (b, y0, zt), (b, y1, zt)], m)
        if leaf:
            with k.at(b - .10, yf - .58, 0): k.span(-.035, .035, -.46, .46, z0 + .06, z0 + dh - .03, leaf); [k.span(-.05, .05, -.33, .33, z0 + a0, z0 + a1, leaf.dark(1.15), skip='td') for a0, a1 in ((.3, .95), (1.15, 2.0))]; k.span(-.09, .09, .34, .4, z0 + 1.0, z0 + 1.06, P.chrome)


def upper(k, x0, x1, yb, yf, z0, z1, ext, front, side=(), back=(), bands=(), frame=None, ftrim=trim, extra=None, fl=None):
    """fl: the first of these storeys is a real room (loft.py); its windows are open to the inside."""
    w, d = x1 - x0, yf - yb; cx, cy = (x0 + x1) / 2, (yb + yf) / 2
    lim = (fl.fy, fl.fy + 2.5) if fl else (0, 0)
    with clear_glass(k, *lim):
        fac(k, 'f', w, d, z0, z1, ext, [(q[0] - cx, *q[1:]) for q in front], cx, cy, frame=frame, trim=ftrim, extra=extra)
        for s in 'lr': fac(k, s, w, d, z0, z1, ext, side[s] if isinstance(side, dict) else side, cx, cy, frame=frame, extra=lambda k, L: k.downpipe(-L / 2 + .25, .1, z1))
        fac(k, 'b', w, d, z0, z1, ext, back, cx, cy, frame=frame)
    for z in bands: (ring if fl and z < fl.fy + 2.6 else K.band)(k, w, d, z - .09, z + .09, .06, trim, cx, cy)


def rooms(wins, z0, z1):
    """The windows of one storey, as loft() wants them."""
    return [tuple(q[:5]) for q in wins if z0 < q[1] < z1]


def garden_wall(k, x0, x1, y, h, mat, t=.26, piers=True):
    k.span(x0, x1, y - t / 2, y + t / 2, 0, h, mat, skip='d'); k.span(x0 - .02, x1 + .02, y - t / 2 - .04, y + t / 2 + .04, h, h + .07, P.slab)
    k.span(x0, x1, y - t / 2 - .02, y + t / 2 + .02, 0, .22, P.plinth, skip='d')
    if piers:
        for x in (x0 + .17, x1 - .17): k.span(x - .19, x + .19, y - .19, y + .19, 0, h + .2, mat.dark(1.05), skip='d'); k.box((x, y, h + .25), (.48, .48, .1), P.slab)


def fence(k, x0, x1, y, h, mat, curb=.44):
    k.span(x0, x1, y - .13, y + .13, 0, curb, P.concrete, skip='d')
    with k.at(0, y, 0): k.rail_run([(x0 + .05, 0), (x1 - .05, 0)], curb, h - curb, mat); k.span(x1 - .07, x1 - .02, -.03, .03, curb, h + .04, mat, skip='d')


def hedge(k, x0, x1, y, h, seed=1, r=.42):
    n = max(2, int((x1 - x0) / (r * 1.5))); 
    for i in range(n): x = x0 + (x1 - x0) * (i + .5) / n; k.blob((x, y, h * .52), ((x1 - x0) / n * .72, r, h * .54), SHRUB if i % 2 else SHRUB.of('#587B40'), 1, .13, seed=seed + i)


def arch(k, x, y, w, z0, rise, mat, r=.03, vine=False):
    pts = [(x + w / 2, y, 0), (x + w / 2, y, z0)] + [(x + w / 2 * math.cos(a), y, z0 + rise * math.sin(a)) for a in [math.pi * i / 8 for i in range(1, 8)]] + [(x - w / 2, y, z0), (x - w / 2, y, 0)]
    k.tube(pts, r, 5, mat)
    if vine and k.hi:
        # a climber that wraps the whole arch and thins out down the posts
        rg = __import__('random').Random(int(w * 100)); run = [(pts[0][0], y, z0 * .35)] + pts[1:-1] + [(pts[-1][0], y, z0 * .35)]; i = 0
        for a, b in zip(run, run[1:]):
            n = max(1, round(math.dist(a, b) / .2))
            for j in range(n):
                t = (j + .5) / n; z = a[2] + (b[2] - a[2]) * t; q = rg.uniform(.15, .22) * (.7 if z < z0 * .7 else 1.05); i += 1
                k.blob((a[0] + (b[0] - a[0]) * t + rg.uniform(-.05, .05), y + rg.uniform(-.06, .06), z), (q * 1.1, q, q * 1.15), (VINE, SHRUB, VINE.of('#5E7D38'))[i % 3], 0, .24, seed=i)


def planter(k, u, v, w, y=.11):
    if not k.hi: return
    k.span(u - w / 2, u + w / 2, y, y + .2, v, v + .18, Mat(PAINT, '#9C5A40'), skip='b')
    n = max(2, int(w / .28))
    for i in range(n): x = u - w / 2 + w * (i + .5) / n; k.blob((x, y + .1, v + .26), .14, VINE, 1, .2, seed=i); k.box((x, y + .15, v + .36), (.08, .08, .08), Mat(PAINT, ('#C6483B', '#D98A9A', '#E3B341')[i % 3]))


@model('Sultanbeyli_HalfBrickHouse', cat='house')
def half_brick(k):
    gr, br = PV('#B9B4A9'), P.brick
    shell(k, -4.6, 4.6, -6.8, .8, 3.5, .24, gr, PV('#E8E2D2'), -2.8, 1.45, 2.35, [(2.9, 1.28, 1.3, 1.35, 'pvc2'), (.4, 1.28, 2.05, 1.35, 'pvc3')], [(-1.8, 1.28, 1.2, 1.3, 'pvc2'), (1.9, 1.28, 1.2, 1.3, 'pvc2')], [(2.3, 1.28, 1.4, 1.3, 'pvc2'), (-2.0, 1.28, 1.4, 1.3, 'pvc2')], leaf=P.wood_d)
    # unfinished storey: concrete frame, hollow-brick infill, two finished openings and one boarded up
    z0, z1 = 3.5, 6.2
    up = lambda s: [(q, 4.2, 1.35, 1.4, 'pvc2', dict(frame=P.wood)) for q in s]
    upper(k, -4.5, 4.5, -6.7, .7, z0, z1, br, up((2.8, .4, -2.6)), up((-1.9, 1.9)), up((-2.4, 2.4)), frame=P.wood, ftrim=None)
    for s in 'fblr':
        ctx, L = k.side(s, 9.2, 7.6, 0, -3)
        with ctx:
            for x in (-L / 2 + .17, L / 2 - .17, *((-1.1, 1.6) if s in 'fb' else (0,))): k.span(x - .17, x + .17, -.1, 0.0, z0, z1, P.concrete, skip='bd')
            k.span(-L / 2, L / 2, -.1, .04, z0 - .12, z0 + .16, P.concrete, skip='b')
    with k.at(0, .8, 0):
        for r in (38, -38):
            with k.at(-2.6, .02, 4.9, ry=r): k.span(-.85, .85, 0, .05, -.08, .08, P.wood_l)
    k.span(-4.8, 4.8, -7.0, 1.0, z1, z1 + .22, P.concrete, bevel=.03)
    if k.hi:   # starter bars and the water tank say "one more floor is coming"
        for x in (-4.4, -1.1, 1.6, 4.4):
            for y in (.6, -3.0, -6.6):
                for o in (-.07, .07): k.beam((x + o, y, z1 + .2), (x + o * 1.4, y + o, z1 + .85), .025, .025, Mat(METAL, '#7A5240'), caps=False)
    with k.at(2.6, -4.6, z1 + .22): k.lathe([(.55, .25), (.6, .4), (.6, 1.15), (.45, 1.35), (.18, 1.42), (.18, 1.5), (0, 1.5)], 12, Mat(PAINT, '#C8CCCB')); k.span(-.6, .6, -.6, .6, 0, .25, P.concrete, skip='d')
    k.span(-4.35, -3.9, .8, .84, 1.45, 1.67, P.red, skip='b')
    for x, z, m in ((3.75, 3.62, P.galv), (4.35, 3.4, P.white)):
        with k.at(x, 1.12, z, rx=-65, ry=-12): k.lathe([(0, 0), (.22, .05), (.38, .15)], 12, m); k.lathe([(.38, .15), (.22, .04), (0, -.01)][::1], 12, m.dark(.8)) if 0 else None; k.beam((0, 0, .02), (0, -.12, .4), .02, .02, P.dark)
        k.beam((x, .8, z - .1), (x, 1.12, z), .05, .05, P.galv)


@model('Sultanbeyli_CoralHouse', cat='house')
def coral(k):
    w = PV('#C98E84', 1)
    shell(k, -3.8, 3.8, -5.8, 1.0, 3.55, .22, w, PV('#EAE3D3'), -2.4, 1.4, 2.35, [(2.1, 1.35, 1.55, 1.4, 'pvc2t'), (-.3, 1.35, 1.35, 1.4, 'pvc2t', dict(bars=P.iron))], [(-1.6, 1.35, 1.15, 1.3, 'pvc2'), (1.6, 1.35, 1.15, 1.3, 'pvc2')], [(-1.8, 1.35, 1.3, 1.3, 'pvc2'), (1.8, 1.6, .8, .8, 'pvc1')], leaf=P.wood_d, ftrim=trim)
    k.band(7.6, 6.8, .0, .42, .05, P.stone, 0, -2.4); k.band(7.6, 6.8, 3.3, 3.5, .1, trim, 0, -2.4)
    k.hip(7.6, 6.8, 3.52, 1.25, .5, P.tile, 0, -2.4, soffit=P.wood, fascia=.14); k.chimney(1.4, -3.6, 4.1, 1.0)
    # tiled porch canopy on timber brackets
    with k.at(-2.4, 1.0, 0):
        k.face([(1.05, 1.0, 2.62), (-1.05, 1.0, 2.62), (-1.05, 0, 2.98), (1.05, 0, 2.98)], P.tile); k.face([(-1.05, 1.0, 2.56), (1.05, 1.0, 2.56), (1.05, 0, 2.92), (-1.05, 0, 2.92)], P.wood); k.span(-1.05, 1.05, .97, 1.03, 2.5, 2.64, P.wood_d)
        for x in (-.9, .9): k.beam((x, .02, 2.05), (x, .85, 2.6), .08, .1, P.wood_d, caps=False)
    with k.at(0, 1.0, 0): k.ac(.92, .62); planter(k, 2.1, 1.1, 1.3)


@model('Sultanbeyli_RustGarage63', cat='house')
def rust(k):
    w = Mat(BRICK, '#8E6552'); st = Mat(PMETAL, '#7A5647')
    shell(k, -2.8, 2.8, -4.8, .4, 3.3, .18, PV('#A9998A'), PV('#B4AEA2'), 0, 3.2, 2.65, (), [(-1.3, 1.9, 1.3, .8, 'pvc2', dict(frame=P.dark)), (1.3, 1.9, 1.3, .8, 'pvc2', dict(frame=P.dark))], [(0, 1.9, 1.6, .8, 'pvc2')], floor=P.concrete, casing=st)
    k.band(5.6, 5.2, 0, .5, .05, P.plinth, 0, -2.2) if 0 else None
    # corrugated mono-pitch roof on purlins
    n = 14 if k.hi else 3
    for i in range(n):
        x0, x1 = -3.15 + 6.3 * i / n, -3.15 + 6.3 * (i + 1) / n; m = P.galv if i % 2 else P.galv.dark(.86); a, b = (.05, 0) if i % 2 else (0, .05)
        k.face([(x0, -5.2, 3.38 + a), (x1, -5.2, 3.38 + b), (x1, .95, 3.72 + b), (x0, .95, 3.72 + a)], m)
    k.span(-3.15, 3.15, .82, .95, 3.42, 3.72, st); k.span(-3.0, 3.0, -5.1, .8, 3.28, 3.4, P.wood_d)
    k.face([(-2.8, .4, 3.3), (-2.8, .4, 3.62), (-2.8, -4.8, 3.3)], w); k.face([(2.8, .4, 3.3), (2.8, -4.8, 3.3), (2.8, .4, 3.62)], w)
    for sx in (-1, 1):   # swung-open sheet steel doors with a welded frame
        with k.at(sx * 1.95, 1.05, 0, rz=sx * -20):
            k.span(-.03, .03, -.72, .72, .06, 2.6, st)
            if k.hi:
                for q in (-.68, 0, .68): k.span(-.05, .05, q - .035, q + .035, .06, 2.6, st.dark(.75), skip='d')
                for z in (.12, 1.3, 2.52): k.span(-.055, .055, -.7, .7, z - .035, z + .035, st.dark(.75))
    for a, b in ((3.12, 4.9), (4.98, 6.68)):   # peeling turquoise yard gate
        k.span(a, b, .27, .33, .15, 1.65, TURQ); [k.span(x - .04, x + .04, .23, .37, .05, 1.7, TURQ.dark(.8), skip='d') for x in (a + .04, (a + b) / 2, b - .04)]; [k.span(a, b, .24, .36, z - .04, z + .04, TURQ.dark(.8)) for z in (.2, 1.62)]


@model('Sultanbeyli_House81_Rose', cat='house')
def rose(k):
    w = PV('#CFA9A6', 1)
    shell(k, -4.6, 4.6, -8.6, -.4, 3.25, .24, w, PV('#EAE3D3'), 0, 1.5, 2.35, [(2.7, 1.08, 1.75, 1.35, 'pvc2', dict(bars=P.white)), (-2.7, 1.08, 1.75, 1.35, 'pvc2', dict(bars=P.white))], [(-2.1, 1.08, 1.2, 1.3, 'pvc2'), (2.1, 1.08, 1.2, 1.3, 'pvc2')], [(-2.4, 1.08, 1.3, 1.3, 'pvc2'), (2.4, 1.08, 1.3, 1.3, 'pvc2')], leaf=P.wood_d, ftrim=trim)
    upper(k, -4.6, 4.6, -8.6, -.4, 3.25, 6.35, w, [(2.6, 4.1, 1.85, 1.4, 'pvc2t'), (-2.6, 4.1, 1.85, 1.4, 'pvc2t'), (0, 3.45, 1.5, 2.25, 'pvc2t', dict(sill=False))], [(-2.6, 4.1, 1.2, 1.35, 'pvc2'), (2.6, 4.1, 1.2, 1.35, 'pvc2')], [(-2.4, 4.1, 1.3, 1.35, 'pvc2'), (2.4, 4.1, 1.3, 1.35, 'pvc2'), (0, 4.4, .8, .9, 'pvc1')], bands=(3.25,))
    with k.at(0, -.4, 0): k.balcony(0, 3.4, 2.9, 1.1, 'iron', rail=P.white); [k.beam((x, .02, 2.55), (x, .9, 3.2), .09, .1, trim, caps=False) for x in (-1.25, 1.25)]; planter(k, 2.6, 3.82, 1.6); planter(k, -2.6, 3.82, 1.6)
    k.band(9.2, 8.2, 0, .45, .05, P.stone, 0, -4.5) if 0 else None
    k.hip(9.2, 8.2, 6.35, 1.75, .55, P.tile, 0, -4.5, fascia=.16); k.chimney(-2.4, -5.4, 7.0, 1.2)
    # garden shed under a tiled lean-to
    k.span(-8.6, -4.95, -3.0, 2.2, 0, 2.35, P.brick, skip='dt'); k.face([(-8.85, -3.2, 2.35), (-4.75, -3.2, 2.85), (-4.75, 2.45, 2.85), (-8.85, 2.45, 2.35)], P.tile_old); k.face([(-8.85, 2.45, 2.27), (-4.75, 2.45, 2.77), (-4.75, -3.2, 2.77), (-8.85, -3.2, 2.27)], P.wood_d)
    k.face([(-4.75, 2.45, 2.77), (-8.85, 2.45, 2.27), (-8.85, 2.45, 2.35), (-4.75, 2.45, 2.85)], P.wood); k.face([(-8.6, 2.2, 2.3), (-4.95, 2.2, 2.3), (-4.95, 2.2, 2.8)][::-1], P.brick)
    k.face([(-8.85, -3.2, 2.35), (-8.85, 2.45, 2.35), (-8.85, 2.45, 2.27), (-8.85, -3.2, 2.27)], P.wood)
    with k.at(-6.8, 2.2, 0): k.door(.4, .95, 2.0, P.wood, glass=False, recess=.02); k.window(-1.0, 1.1, .8, .7, 'pvc1', recess=.0, frame=P.wood) if not k.hi else k.span(-1.4, -.6, 0, .04, 1.1, 1.8, P.wood_d, skip='b')
    for x in (-4.2, -2.2, 2.2, 4.2): k.span(x - .1, x + .1, 3.5, 3.7, 0, 1.24, P.concrete, bevel=.03, skip='d'); k.box((x, 3.6, 1.28), (.28, .28, .08), P.slab)
    with k.at(0, 3.6, 0): k.rail_run([(-4.1, 0), (-2.3, 0)], .15, .95, P.white); k.rail_run([(2.3, 0), (4.1, 0)], .15, .95, P.white)


@model('Sultanbeyli_PeachCornerHouse', cat='house')
def peach(k):
    w = PV('#D9BBA6', 1)
    shell(k, -4.7, 4.7, -6.1, 1.1, 3.65, .24, w, PV('#EAE3D3'), 0, 1.5, 2.35, [(2.8, 1.35, 1.95, 1.45, 'pvc3t', dict(bars=P.iron)), (-2.8, 1.35, 1.95, 1.45, 'pvc3t', dict(bars=P.iron))], [(-1.9, 1.35, 1.2, 1.35, 'pvc2'), (1.9, 1.35, 1.2, 1.35, 'pvc2')], [(-2.6, 1.35, 1.4, 1.35, 'pvc2'), (2.6, 1.35, 1.4, 1.35, 'pvc2')], leaf=P.wood_d, ftrim=trim)
    k.band(9.4, 7.2, 3.42, 3.62, .1, trim, 0, -2.5); k.hip(9.4, 7.2, 3.62, 1.4, .55, P.tile, 0, -2.5, soffit=P.wood, fascia=.15)
    for s in 'fblr':
        ctx, L = k.side(s, 9.4, 7.2, 0, -2.5)
        with ctx: [k.span(a, b, 0, .06, 0, .7, P.stone, skip='bd') for a, b in (((-L / 2 - .05, -.9), (.9, L / 2 + .05)) if s == 'f' else ((-L / 2, L / 2),))]
    # porch: two posts carrying a small tiled gable
    with k.at(0, 1.1, 0):
        for x in (-1.15, 1.15): k.span(x - .1, x + .1, 1.15, 1.35, 0, 2.6, trim, bevel=.03, skip='dt')
        k.span(-1.3, 1.3, 0, 1.4, 2.6, 2.74, P.wood)
        for sx in (-1, 1): q = [(0, 1.6, 3.35), (0, 0, 3.35), (sx * 1.55, 0, 2.7), (sx * 1.55, 1.6, 2.7)]; k.face(q if sx < 0 else q[::-1], P.tile)
        k.face([(1.3, 1.4, 2.74), (-1.3, 1.4, 2.74), (0, 1.4, 3.28)], w); k.span(-1.4, 1.4, 0, 1.6, 0, .1, P.slab, skip='d')
    k.chimney(2.4, -3.8, 4.2, 1.0)


@model('Sultanbeyli_BlueApartman81', cat='house')
def blue81(k):
    w, w2 = PV('#A3B6C4', 1), PV('#B9C7D0')
    shell(k, -4.4, 4.4, -7.3, .9, 3.25, .24, w, PV('#EAE3D3'), 0, 1.6, 2.35, [(2.7, 1.12, 1.45, 1.3, 'pvc2', dict(bars=P.iron)), (-2.7, 1.12, 1.45, 1.3, 'pvc2', dict(bars=P.iron))], [(-2.2, 1.12, 1.2, 1.3, 'pvc2'), (2.2, 1.12, 1.2, 1.3, 'pvc2')], [(-2.2, 1.12, 1.3, 1.3, 'pvc2'), (2.2, 1.12, 1.3, 1.3, 'pvc2')], leaf=P.dark, ftrim=trim)
    upper(k, -4.4, 4.4, -7.3, .9, 3.25, 6.45, w, [(-2.5, 4.0, 1.65, 1.4, 'pvc2t'), (1.0, 3.42, 1.5, 2.25, 'pvc2t', dict(sill=False)), (2.7, 4.0, 1.2, 1.4, 'pvc2')], [(-2.3, 4.05, 1.2, 1.35, 'pvc2'), (2.3, 4.05, 1.2, 1.35, 'pvc2')], [(-2.4, 4.05, 1.3, 1.35, 'pvc2'), (2.4, 4.05, 1.3, 1.35, 'pvc2')], bands=(3.25,))
    with k.at(0, .9, 0): k.balcony(1.6, 3.38, 4.2, 1.25, 'mixed', body=trim); k.ac(-4.0, 3.9) if 0 else None
    # set-back top floor opening on a roof terrace
    k.flat_roof(8.8, 8.2, 6.4, P.concrete, w, h=.62, cx=0, cy=-3.2); upper(k, -4.0, 4.0, -7.1, -.75, 6.4, 9.2, w2, [(2.2, 7.2, 1.35, 1.3, 'pvc2'), (-.4, 6.5, 1.6, 2.2, 'pvc2t', dict(sill=False)), (-2.6, 7.2, 1.35, 1.3, 'pvc2')], [(0, 7.2, 1.3, 1.3, 'pvc2')], [(-2, 7.2, 1.3, 1.3, 'pvc2'), (2, 7.2, 1.3, 1.3, 'pvc2')])
    k.span(-4.3, 4.3, -7.4, -.25, 9.2, 9.42, trim, bevel=.04); k.chimney(-2.4, -5.0, 9.4, .9, mat=P.concrete)
    if k.hi: k.face([(3.6, -.2, 8.6), (-1.4, -.2, 8.6), (-1.4, -.75, 8.95), (3.6, -.75, 8.95)], Mat(FABRIC, '#C4B28E')) if 0 else None
    garden_wall(k, 2.8, 6.2, 4.2, 1.95, PV('#E2DCCD')); garden_wall(k, -6.9, -2.7, 4.2, 1.95, PV('#E2DCCD'))
    for x in (2.65, -2.55):   # open wrought-iron double gate
        with k.at(x, 4.2, 0, rz=-90): k.rail_run([(0, 0), (1.95, 0)], .08, 2.1, P.iron); k.span(.05, 1.9, -.02, .02, .15, .9, P.iron)


@model('Sultanbeyli_House66South_Hafsa', cat='house')
def hafsa(k):
    p, c, b = PV('#D9BBA6', 1), PV('#E8E1D2'), Mat(PLASTER, '#3F73A3')
    shell(k, -2.2, 5.6, -6, .8, 3.15, .22, p, PV('#EAE3D3'), .55, 1.45, 2.3, [(3.3, 1.14, 1.75, 1.3, 'pvc2', dict(bars=P.blue)), (-1.15, 1.14, 1.35, 1.3, 'pvc2', dict(bars=P.blue))], {'l': [], 'r': [(-1.8, 1.14, 1.2, 1.3, 'pvc2'), (1.8, 1.14, 1.2, 1.3, 'pvc2')]}, [(-1.9, 1.14, 1.3, 1.3, 'pvc2'), (1.9, 1.14, 1.3, 1.3, 'pvc2')], leaf=P.blue, ftrim=trim, casing=P.blue)
    upper(k, -2.2, 5.6, -6, .8, 3.15, 6.25, c, [(3.4, 4.0, 1.75, 1.35, 'pvc2t'), (-.9, 4.0, 1.35, 1.35, 'pvc2t'), (1.2, 4.0, .9, 1.35, 'pvc1t')], [(-1.7, 4.0, 1.2, 1.35, 'pvc2'), (1.7, 4.0, 1.2, 1.35, 'pvc2')], [(-1.9, 4.0, 1.3, 1.35, 'pvc2'), (1.9, 4.0, 1.3, 1.35, 'pvc2')], bands=(3.15,))
    k.hip(7.8, 6.8, 6.25, 1.05, .45, P.tile, 1.7, -2.6, fascia=.16); k.chimney(3.4, -3.8, 6.6, 1.0)
    garden_wall(k, 2.1, 5.5, 1.35, .95, p); hedge(k, 3.35, 5.6, 1.45, 1.85, 4, .3)
    shell(k, -8.6, -3.8, -4.6, .6, 3.1, .2, b, PV('#E6E8E6'), -6.2, 2.4, 2.35, (), {'l': [(0, 1.5, 1.3, .9, 'pvc2')], 'r': []}, [(0, 1.5, 1.6, .9, 'pvc2')], floor=P.concrete, casing=P.dark)
    k.flat_roof(4.9, 5.3, 3.08, P.concrete, b.dark(.95), h=.28, cx=-6.2, cy=-2.0)
    with k.at(-6.2, .6, 0):
        k.span(-2.3, 2.3, 0, .16, 2.52, 3.12, Mat(PMETAL, '#D9B04A'), bevel=.02); k.lettering(0, 2.82, 3.4, .28, .17, Mat(PAINT, '#22476B'), 'TESISAT')
        for x in (-2.35, 2.35): k.span(x - .035, x + .035, -.05, .02, 3.1, 4.2, MESH, skip='d')
        with k.at(0, -.02, 0): k.rail_run([(-2.35, 0), (2.35, 0)], 3.3, .9, MESH)
        if k.hi:   # plumber's stock: pipes and a water heater beside the door
            for i in range(4): k.cyl((1.7 + i * .12, .22, .02), (1.75 + i * .12, .08, 2.2), .045, .045, 6, (P.galv, Mat(PAINT, '#C9743B'), P.white, P.galv)[i])


# Where the stairs stand: free of the furniture of the ground floor (checked by -botMode rooms). Same numbers in MultiStoryHouseInteriorSystem.cs.
YELLOW = Flight('x', 1, -1.14, 2.26, 4.4, 3.30)
MODERN = Flight('x', 1, -1.27, 2.46, 4.4, 3.35)
SELMAN = Flight('x', 1, -.94, -.05, 4.1, 3.40)


@model('Sultanbeyli_YellowApartman', cat='building')
def yellow(k):
    w, o = PV('#DCCB9C', 1), PV('#BD8557', 2)
    fz = [1.08 + i * 3.05 for i in range(3)]
    shell(k, -5.3, 5.3, -4.9, 4.9, 3.25, .26, w, PV('#EAE3D3'), 0, 1.6, 2.35, [(3, fz[0], 1.55, 1.4, 'pvc2'), (-3, fz[0], 1.55, 1.4, 'pvc2')], [(-2.9, fz[0], 1.25, 1.35, 'pvc2'), (2.9, fz[0], 1.25, 1.35, 'pvc2')], [(-3, fz[0], 1.4, 1.35, 'pvc2'), (3, fz[0], 1.4, 1.35, 'pvc2')], leaf=P.wood_d, well=YELLOW.well)
    def fe(k, L):
        for x in (-3, 3):
            for a, b in ((-1.1, -.86), (.86, 1.1)): k.span(x + a, x + b, 0, .16, 3.3, 9.45, trim, skip='bd')
            for z in (3.4, 6.55): k.span(x - .86, x + .86, 0, .06, z, z + .72, o, skip='b')
        k.span(-1.25, 1.25, 0, 1.2, 2.62, 2.76, P.slab, bevel=.03)
    fr = [(x, z, 1.55, 1.45, 'pvc2t') for x in (-3, 3) for z in fz[1:]] + [(0, z - .72, 1.4, 2.2, 'pvc2t', dict(sill=False)) for z in fz[1:]]
    sd = [(u, z, 1.25, 1.35, 'pvc2') for u in (-3.3, 3.3) for z in fz[1:]] + [(0, z + .2, .8, .8, 'pvc1') for z in fz[1:]]; bk = [(u, z, 1.4, 1.35, 'pvc2') for u in (-3.4, 0, 3.4) for z in fz[1:]]
    upper(k, -5.3, 5.3, -4.9, 4.9, 3.25, 9.62, w, fr, sd, bk, bands=(3.25, 6.3), extra=fe, fl=YELLOW)
    lv = (3.3, 5.9); loft(k, -5.3, 5.3, -4.9, 4.9, .26, 3.25, PV('#EAE0CB'), YELLOW, dict(f=rooms(fr, *lv), l=rooms(sd, *lv), r=rooms(sd, *lv), b=rooms(bk, *lv)), cloth=1)
    with k.at(0, 4.9, 0): [k.balcony(0, z - .72, 3.0, 1.1, 'iron') for z in fz[1:]]
    k.band(10.6, 9.8, 9.45, 9.65, .2, trim); k.hip(10.6, 9.8, 9.65, 1.5, .4, P.tile_old, fascia=.16); k.chimney(2.6, -1.6, 10.2, 1.2)


@model('Sultanbeyli_ModernApartman', cat='building')
def modern(k):
    w, g, wd = PV('#E6E3DA', 1), PV('#6E7F62', 2), Mat(WOOD, '#9A7350')
    fz = [1.1 + i * 3.05 for i in range(4)]
    shell(k, -5.9, 5.9, -5.1, 5.1, 3.3, .26, PV('#8D8F8C'), PV('#ECEAE4'), 0, 1.7, 2.4, [(3.2, 1.0, 2.6, 1.5, 'pvc2', dict(frame=P.dark)), (-3.2, 1.0, 2.6, 1.5, 'pvc2', dict(frame=P.dark))], [(-3, 1.1, 1.3, 1.4, 'pvc2'), (3, 1.1, 1.3, 1.4, 'pvc2')], [(-3.4, 1.1, 1.5, 1.4, 'pvc2'), (3.4, 1.1, 1.5, 1.4, 'pvc2')], leaf=P.dark, frame=P.dark, casing=P.dark, well=MODERN.well)
    def fe(k, L):
        k.span(1.5, 4.9, 0, .30, 3.3, 12.6, g, skip='bd') if not k.hi else None
        for z in fz[1:]: k.span(-1.2, .9, 0, .05, z - .1, z + 1.6, wd, skip='b') if 0 else None
        k.span(-1.3, 1.3, 0, 1.3, 2.7, 2.84, P.dark, bevel=.03)
    # frame on the right is a projecting olive box, balconies on the left are glazed
    fr = [(-3.2, z - .7, 2.4, 2.25, 'pvc3', dict(sill=False)) for z in fz[1:]] + [(-.15, z + .1, .9, 1.4, 'pvc1') for z in fz[1:]] + [(3.2, fz[1], 2.2, 1.5, 'pvc2', dict(sill=False))]
    sd = [(u, z, 1.3, 1.4, 'pvc2') for u in (-3.3, 3.3) for z in fz[1:]] + [(0, z + .2, .9, .9, 'pvc1') for z in fz[1:]]; bk = [(u, z, 1.5, 1.4, 'pvc2') for u in (-3.6, 0, 3.6) for z in fz[1:]]
    upper(k, -5.9, 5.9, -5.1, 5.1, 3.3, 12.6, w, fr, sd, bk, frame=P.dark, ftrim=None, extra=None, fl=MODERN)
    lv = (3.35, 6.0); loft(k, -5.9, 5.9, -5.1, 5.1, .26, 3.3, PV('#E9E7E1'), MODERN, dict(f=rooms(fr, *lv), l=rooms(sd, *lv), r=rooms(sd, *lv), b=rooms(bk, *lv)), cloth=0, frame=P.dark)
    with k.at(3.2, 5.1 + .35, 0):
        k.wall(-1.75, 1.75, 3.3, 12.4, g, [k.hole(0, z, 2.2, 1.5) for z in fz[1:]])
        with clear_glass(k, MODERN.fy, 6.0): [k.window(0, z, 2.2, 1.5, 'pvc2', frame=P.dark) for z in fz[1:]]
        for sx in (-1, 1): k.face([(sx * 1.75, -.35, 3.3), (sx * 1.75, 0, 3.3), (sx * 1.75, 0, 12.4), (sx * 1.75, -.35, 12.4)][::sx], g)
        k.face([(-1.75, -.35, 3.3), (-1.75, 0, 3.3), (1.75, 0, 3.3), (1.75, -.35, 3.3)], g.dark(.7)); k.face([(1.75, -.35, 12.4), (1.75, 0, 12.4), (-1.75, 0, 12.4), (-1.75, -.35, 12.4)], g)
    with k.at(0, 5.1, 0):
        [k.balcony(-3.2, z - .72, 3.5, 1.15, 'glass') for z in fz[1:]]; k.span(-1.3, 1.3, 0, 1.3, 2.7, 2.84, P.dark, bevel=.03)
    k.flat_roof(11.8, 10.2, 12.55, P.concrete, w, h=.4); k.span(-2.4, .6, -2.6, .8, 12.55, 14.0, w.dark(.92), skip='d'); k.span(-2.6, .8, -2.8, 1.0, 14.0, 14.15, P.slab)
    if k.hi: [k.span(2.4 + i * 1.3, 3.5 + i * 1.3, -2.2, -1.0, 12.6, 13.3, P.galv, bevel=.04) for i in range(2)]


@model('Sultanbeyli_GreyPinkHouse46', cat='house')
def greypink(k):
    c, p, g = PV('#E3DDCF'), PV('#C9A0A0', 2), PV('#B5B2AA', 1)
    shell(k, -4.5, 4.5, -6.5, .8, 3.1, .24, c, PV('#EAE3D3'), -1.6, 1.4, 2.3, [(1.2, 1.02, 1.4, 1.3, 'pvc2', dict(bars=P.iron)), (3.3, 1.02, 1.2, 1.3, 'pvc2', dict(bars=P.iron))], [(-2.0, 1.02, 1.2, 1.3, 'pvc2'), (2.0, 1.02, 1.2, 1.3, 'pvc2')], [(-2.2, 1.02, 1.3, 1.3, 'pvc2'), (2.2, 1.02, 1.3, 1.3, 'pvc2')], leaf=P.blue, ftrim=trim, casing=P.blue)
    fz = (4.45, 7.45)
    upper(k, -4.5, 4.5, -6.5, .8, 3.1, 9.5, g, [(2.4, z, 1.85, 1.4, 'pvc2t') for z in fz] + [(-1.8, z - .75, 2.3, 2.2, 'pvc3t', dict(sill=False)) for z in fz], [(u, z, 1.2, 1.35, 'pvc2') for u in (-2.2, 2.2) for z in fz], [(u, z, 1.3, 1.35, 'pvc2') for u in (-2.3, 2.3) for z in fz])
    for z, h in ((3.1, .95), (6.2, .35)):
        for s in 'flrb':
            ctx, L = k.side(s, 9, 7.3, 0, -2.85)
            with ctx: k.span(-L / 2 - .05, L / 2 + .05, 0, .06, z, z + h, p, skip='b'); k.span(-L / 2 - .09, L / 2 + .09, 0, .1, z - .06, z + .06, trim, skip='b')
    with k.at(0, .8, 0): k.balcony(-1.8, 3.68, 3.4, 1.1, 'solid', body=p); k.balcony(-1.8, 6.68, 3.4, 1.1, 'iron'); planter(k, 2.4, 4.18, 1.6); k.ac(4.0, 6.6) if 0 else None
    k.hip(9, 7.3, 9.5, 1.35, .45, P.tile, 0, -2.85, fascia=.16); k.chimney(1.8, -4.2, 9.9, 1.2)
    arch(k, 3.1, 2.55, 2.9, 1.9, 1.0, P.iron, vine=True)


@model('Sultanbeyli_CornerShop95', cat='house')
def shop95(k):
    w = PV('#C48A80', 1)
    shell(k, -4.2, 4.2, -5.6, .8, 3.35, .22, w, PV('#EAE3D3'), .8, 2.2, 2.4, [(3.0, .75, 1.7, 1.7, 'pvc2t', dict(frame=P.wood))], [(-1.6, 1.2, 1.3, 1.35, 'pvc2'), (1.6, 1.2, 1.3, 1.35, 'pvc2')], [(0, 1.5, 1.4, .9, 'pvc2')], leaf=P.dark, casing=P.wood)
    k.band(8.4, 6.4, 3.15, 3.33, .1, trim, 0, -2.4); k.hip(8.4, 6.4, 3.33, 1.25, .45, P.tile, 0, -2.4, soffit=P.wood, fascia=.14); k.chimney(-2.6, -3.4, 3.7, 1.2)
    with k.at(0, .8, 0):
        k.span(-2.6 - .5, -2.6 + .5, 0, .06, .06, 2.2, P.dark, skip='b'); k.span(-3.2, -2.0, 0, .1, 2.2, 2.32, trim, skip='b'); k.span(-2.2, -2.14, .06, .12, 1.0, 1.15, P.chrome)
        k.span(-1.36, -.84, 0, .04, 2.34, 2.56, P.red, skip='b')
        k.span(-.6, 4.1, 0, .14, 2.62, 3.1, Mat(PMETAL, '#6E2F28'), bevel=.02); k.lettering(1.75, 2.86, 3.0, .24, .15, Mat(PAINT, '#F0E2C0'), 'BAKKAL')
        n = 10 if k.hi else 1
        for i in range(n): a, b = -.6 + 4.7 * i / n, -.6 + 4.7 * (i + 1) / n; m = P.awn if i % 2 == 0 else Mat(FABRIC, '#EFE8D8'); k.face([(b, 1.3, 2.22), (a, 1.3, 2.22), (a, .14, 2.62), (b, .14, 2.62)], m); k.face([(a, 1.3, 2.22), (b, 1.3, 2.22), (b, .14, 2.62), (a, .14, 2.62)], m.dark(.55)); k.face([(b, 1.3, 2.08), (a, 1.3, 2.08), (a, 1.3, 2.22), (b, 1.3, 2.22)], m)
    k.span(-8.9, -4.3, -4, .8, 0, 2.1, P.brick, skip='dt'); k.span(-9.05, -4.15, -4.15, .95, 2.1, 2.26, P.concrete, bevel=.03)
    with k.at(-6.6, .8, 0): k.door(-.9, 1.0, 1.95, P.wood, glass=False, recess=.02); k.span(.5, 1.7, 0, .05, 1.1, 1.7, P.wood_d, skip='b'); k.span(.45, 1.75, 0, .08, 1.02, 1.1, P.slab, skip='b')


@model('Sultanbeyli_WhiteVillaEast', cat='house')
def villa(k):
    w = PV('#ECE9E1', 1); gr = P.green
    fz = (1.08, 4.12)
    shell(k, -5.2, 5.2, -6.4, 1.2, 3.25, .24, w, PV('#EAE3D3'), 0, 1.6, 2.35, [(2.9, fz[0], 1.65, 1.45, 'pvc2t'), (-2.9, fz[0], 1.65, 1.45, 'pvc2t')], [(-2.0, fz[0], 1.25, 1.4, 'pvc2'), (2.0, fz[0], 1.25, 1.4, 'pvc2')], [(-2.9, fz[0], 1.4, 1.4, 'pvc2'), (2.9, fz[0], 1.4, 1.4, 'pvc2')], leaf=P.wood_d, ftrim=P.stone, casing=P.stone)
    upper(k, -5.2, 5.2, -6.4, 1.2, 3.25, 6.4, w, [(2.9, fz[1], 1.65, 1.45, 'pvc2t'), (-2.9, fz[1], 1.65, 1.45, 'pvc2t'), (0, 3.45, 1.7, 2.3, 'pvc2t', dict(sill=False))], [(-2.0, fz[1], 1.25, 1.4, 'pvc2'), (2.0, fz[1], 1.25, 1.4, 'pvc2')], [(-2.9, fz[1], 1.4, 1.4, 'pvc2'), (0, fz[1], 1.4, 1.4, 'pvc2'), (2.9, fz[1], 1.4, 1.4, 'pvc2')], ftrim=P.stone)
    k.band(10.4, 7.6, 3.18, 3.34, .07, P.stone, 0, -2.6)
    with k.at(0, 1.2, 0):
        for z in fz:   # louvred green shutters give the villa its character
            for u in (-2.9, 2.9):
                for sx in (-1, 1): x = u + sx * 1.17; k.span(x - .3, x + .3, 0, .05, z - .02, z + 1.48, gr, skip='b'); [k.span(x - .24, x + .24, .05, .065, z + .12 + i * .2, z + .2 + i * .2, gr.dark(.75), skip='b') for i in range(7)] if k.hi else None
        k.balcony(0, 3.4, 3.6, 1.35, 'iron', rail=P.white); [k.lathe_at(x, 1.15, 0, [(.2, 0), (.2, .12), (.14, .2), (.12, 2.95), (.19, 3.1), (.19, 3.24)], 10, P.stone) for x in (-1.5, 1.5)]; k.span(-1.9, 1.9, 0, 1.5, 0, .12, P.slab, skip='d')
    k.hip(10.4, 7.6, 6.4, 1.6, .55, P.tile, 0, -2.6, fascia=.16); k.chimney(-3.0, -3.8, 6.9, 1.3)
    garden_wall(k, 1.7, 5.9, 4.1, 1.35, w); garden_wall(k, -5.9, -1.7, 4.1, 1.35, w)
    with k.at(0, 4.1, 0): k.rail_run([(-5.5, 0), (-2.1, 0)], 1.42, .42, P.iron); k.rail_run([(2.1, 0), (5.5, 0)], 1.42, .42, P.iron)


@model('Sultanbeyli_House66_Yellow', cat='house')
def h66(k):
    w = PV('#DCC88F', 1)
    shell(k, -2.2, 4.2, -6, .4, 3.45, .22, w, PV('#EAE3D3'), -.75, 1.4, 2.35, [(2.2, 1.35, 1.75, 1.4, 'pvc2t', dict(bars=P.iron))], [(-1.6, 1.35, 1.2, 1.35, 'pvc2')], [(1, 1.35, 1.4, 1.35, 'pvc2')], leaf=P.wood_d, ftrim=trim)
    upper(k, -4.0, 4.2, -6.1, .5, 3.45, 6.65, w, [(2.6, 4.45, 1.65, 1.4, 'pvc2t'), (.3, 4.8, .65, .9, 'pvc1'), (-2.2, 4.45, 1.85, 1.4, 'pvc3t')], [(-1.7, 4.45, 1.2, 1.35, 'pvc2'), (1.7, 4.45, 1.2, 1.35, 'pvc2')], [(-2, 4.45, 1.3, 1.35, 'pvc2'), (2, 4.45, 1.3, 1.35, 'pvc2')])
    k.face([(-4, -6.1, 3.45), (-4, .5, 3.45), (4.2, .5, 3.45), (4.2, -6.1, 3.45)], w.dark(.75)); k.band(8.2, 6.6, 3.4, 3.6, .06, trim, .1, -2.8)
    k.span(-4.0, -2.2, -6.0, -2.8, 0, 3.5, w, skip='dt'); [k.beam((x, .42, 2.75), (x, .42, 3.45), .16, .16, trim) for x in ()]
    for y in (-2.6, .25): k.span(-3.95, -3.7, y - .12, y + .12, 0, 3.45, trim, bevel=.03, skip='dt')
    k.hip(8.2, 6.6, 6.65, 1.2, .5, P.tile, .1, -2.8, fascia=.16); k.chimney(2.0, -4.0, 7.0, 1.1)
    k.span(.25, .77, .4, .44, 2.34, 2.56, P.red, skip='b')
    fence(k, -.1, 5.3, 3.1, 1.9, MESH); fence(k, -7.4, -2.2, 3.1, 1.9, MESH); hedge(k, 2.6, 5.2, 2.75, 1.5, 8, .28)
    arch(k, -5.6, 1.95, 2.7, 1.9, 1.1, P.wood_d, .05, vine=True)


@model('Sultanbeyli_Garage73_LilacGate', cat='house')
def g73(k):
    w = PV('#C48A80', 1)
    shell(k, -3.2, 3.2, -5.7, .55, 3.4, .22, w, PV('#B4AEA2'), 0, 3.8, 2.65, (), [(0, 1.7, 1.6, .9, 'pvc2', dict(frame=P.dark))], [(0, 1.7, 1.6, .9, 'pvc2')], floor=P.concrete, casing=P.galv)
    k.flat_roof(6.6, 6.45, 3.38, P.concrete, w.dark(1.03), h=.42, cy=-2.58, cop=Mat(PAINT, '#C98B4A'))
    k.span(-2.05, 2.05, .56, .92, 2.74, 3.14, P.galv, bevel=.04)
    if k.hi: [k.span(-1.9, 1.9, .60, .64, 2.5 + i * .09, 2.56 + i * .09, P.galv.dark(.85)) for i in range(2)]
    for x in (-2.55, 2.55): k.span(x - .18, x + .18, .55, .64, 0, 3.4, trim, skip='bd'); k.span(x - .2, x + .2, .55, .67, 0, .8, P.yellow, skip='bd')
    for a, b in ((3.32, 4.82), (4.88, 6.38)):
        k.span(a, b, .42, .48, .12, 1.7, LILAC); [k.span(x - .04, x + .04, .38, .52, .05, 1.82, LILAC.dark(.78), skip='d') for x in (a + .04, b - .04)]
        if k.hi: [k.span(a + .14 + i * .32, a + .34 + i * .32, .48, .5, .35, 1.5, LILAC.dark(1.1), skip='b') for i in range(4)]
    garden_wall(k, -6.4, -3.25, .45, 1.95, w)


@model('Sultanbeyli_Shop58_ArchGate', cat='house')
def s58(k):
    w = PV('#C98B55', 1); go = P.gold
    shell(k, .5, 7.5, -6.2, .6, 3.5, .22, w, PV('#E6E8E6'), 4.2, 2.4, 2.45, (), {'l': [], 'r': [(-1.6, 1.5, 1.3, 1.1, 'pvc2'), (1.6, 1.5, 1.3, 1.1, 'pvc2')]}, [(0, 1.7, 1.8, .9, 'pvc2')], floor=Mat(PAINT, '#CFC8B8'), casing=P.dark)
    k.flat_roof(7.1, 6.9, 3.45, P.concrete, w.dark(1.02), h=.45, cx=4.0, cy=-2.8)
    with k.at(4.0, .6, 0):
        k.span(-3.6, 3.6, 0, .2, 2.62, 3.5, Mat(PMETAL, '#EDE6D4'), bevel=.03)   # the scene writes the shop name on this board
        k.span(-3.3, -1.38, 0, .05, .5, 2.5, P.dark, skip='b'); k.pane(-3.22, -1.46, .58, 2.42, .06, P.shop); k.span(-3.35, -1.33, 0, .12, .05, .5, P.stone, skip='bd'); k.span(1.65, 3.3, 0, .05, .5, 2.5, P.dark, skip='b'); k.pane(1.73, 3.22, .58, 2.42, .06, P.shop); k.span(1.6, 3.35, 0, .12, .05, .5, P.stone, skip='bd')
        n = 14 if k.hi else 1
        for i in range(n): a, b = -3.5 + 7 * i / n, -3.5 + 7 * (i + 1) / n; m = P.green.of('#3B7A55') if i % 2 == 0 else Mat(FABRIC, '#EFE8D8'); k.face([(b, 1.3, 2.3), (a, 1.3, 2.3), (a, .2, 2.66), (b, .2, 2.66)], m); k.face([(a, 1.3, 2.3), (b, 1.3, 2.3), (b, .2, 2.66), (a, .2, 2.66)], m.dark(.55)); k.face([(b, 1.3, 2.14), (a, 1.3, 2.14), (a, 1.3, 2.3), (b, 1.3, 2.3)], m)
    # ornate double gate below an iron arch
    arch(k, -2.2, .45, 3.24, 2.25, 1.25, P.iron, .045); 
    for a, b in ((-3.72, -2.23), (-2.17, -.68)):
        with k.at(0, .45, 0): k.rail_run([(a, 0), (b, 0)], .08, 2.0, P.iron, gap=.2); k.span(a, b, -.025, .025, .1, .85, P.iron)
        if k.hi: k.box(((a + b) / 2, .5, .5), (.42, .05, .42), go); k.box(((a + b) / 2, .47, 1.35), (.3, .05, .3), go)


@model('Sultanbeyli_Selman48_House', cat='house', ao=2.0)
def s48(k):
    sg, rd = PV('#A9B596', 1), PV('#A2503F')
    x0, x1, yb, yf, z1, rise = -4.2, 4.6, -6.4, .8, 3.35, 1.7
    shell(k, x0, x1, yb, yf, z1, .24, sg, PV('#EAE3D3'), -2.65, 1.35, 2.35, [(2.4, 1.2, 2.0, 1.45, 'pvc3t', dict(bars=P.white)), (-.5, 1.3, 1.1, 1.35, 'pvc2t')], [(-1.8, 1.27, 1.25, 1.35, 'pvc2t'), (1.6, 1.27, 1.25, 1.35, 'pvc2t')], [(-2, 1.3, 1.3, 1.3, 'pvc2'), (2, 1.3, 1.3, 1.3, 'pvc2')], leaf=P.teal, ftrim=trim, casing=P.wood, well=SELMAN.well)
    fz, zr = SELMAN.fy + .95, 6.3
    fr = [(2.4, fz, 2.0, 1.45, 'pvc3t'), (-.5, fz, 1.1, 1.45, 'pvc2t'), (-2.65, fz, 1.1, 1.45, 'pvc2t')]; sd = [(-1.8, fz, 1.25, 1.35, 'pvc2t'), (1.6, fz, 1.25, 1.35, 'pvc2t')]; bk = [(-2, fz, 1.3, 1.35, 'pvc2'), (2, fz, 1.3, 1.35, 'pvc2')]
    upper(k, x0, x1, yb, yf, z1, zr, sg, fr, sd, bk, bands=(z1,), fl=SELMAN)
    mx = (x0 + x1) / 2; loft(k, x0, x1, yb, yf, .24, z1, PV('#EFE6D2'), SELMAN, dict(f=[(q[0] - mx, *q[1:]) for q in fr], l=sd, r=sd, b=bk), cloth=2)
    # red half of the two-tone front
    with k.at(0, yf, 0):
        for q in ((.55, 1.28, .0, zr), (3.52, 4.62, 0, zr)): k.span(q[0], q[1], 0, .035, q[2], q[3], rd, skip='bd')
        for q in ((0, 1.1), (2.78, fz - .1), (fz + 1.58, zr)): k.span(1.28, 3.52, 0, .035, *q, rd, skip='bd')
        k.span(.48, .62, 0, .08, 0, zr, trim, skip='bd')
    k.span(x1, x1 + .02, yb, yf + .035, 0, .9, rd, skip='ld')
    cx = (x0 + x1) / 2; hw = (x1 - x0) / 2
    # gable faces the street: ridge runs front to back
    e = .5; za = zr + rise; ze = zr - e * rise / hw; t = .16; ov = .55
    for y, s in ((yf, 1), (yb, -1)):
        q = [(x1, y, zr), (x0, y, zr), (cx, y, za)]; k.face(q if s > 0 else q[::-1], P.wood if s > 0 else sg)
        if s > 0:
            with k.at(cx, y, 0):
                k.span(-hw, hw, 0, .08, zr - .08, zr + .1, trim, skip='b'); k.span(-.45, .45, 0, .05, zr + .35, zr + 1.0, trim, skip='b'); k.pane(-.37, .37, zr + .42, zr + .93, .06)
                if k.hi:
                    for i in range(-7, 8):
                        x = i * .55; h = rise * (1 - abs(x) / hw) - .05
                        if h > .15 and abs(x) > .5: k.span(x - .02, x + .02, 0, .03, zr + .1, zr + h, P.wood_d, skip='bd')
    for sx in (-1, 1):
        xe = cx + sx * (hw + e); y0, y1 = yb - ov, yf + ov; sl = math.hypot(hw + e, za - ze)
        q = [(xe, y0, ze + t), (xe, y1, ze + t), (cx, y1, za + t), (cx, y0, za + t)]; uv = [(y0, 0), (y1, 0), (y1, sl), (y0, sl)]
        k.face(q if sx > 0 else q[::-1], P.tile, uv if sx > 0 else uv[::-1]); u = [(p[0], p[1], p[2] - t) for p in q]; k.face(u[::-1] if sx > 0 else u, P.wood)
        q = [(xe, y0, ze), (xe, y1, ze), (xe, y1, ze + t), (xe, y0, ze + t)]; k.face(q if sx > 0 else q[::-1], P.tile.dark(.7))
        for y, s in ((y1, 1), (y0, -1)): q = [(xe, y, ze - .06), (cx, y, za - .06), (cx, y, za + t), (xe, y, ze + t)]; k.face(q if sx * s > 0 else q[::-1], trim)
    k.beam((cx, yb - ov, za + t + .03), (cx, yf + ov, za + t + .03), .24, .12, P.tile.dark(.82)); k.chimney(cx + 2.0, -4.2, zr + .85, 1.3)
    k.span(-4.12, -3.96, .85, 1.25, 0, 3.0, P.wood, skip='dt') if 0 else None
    # vine pergola
    for x in (-2.8, .8, 4.4): k.span(x - .06, x + .06, 3.24, 3.36, 0, 2.72, P.wood_d, skip='d')
    k.span(-3.1, 4.7, 3.22, 3.38, 2.68, 2.84, P.wood); [k.span(x - .04, x + .04, .85, 3.7, 2.84, 2.94, P.wood_d) for x in ((-2.9, -1.7, -.5, .7, 1.9, 3.1, 4.3) if k.hi else (-2.5, 1, 4))]
    for i, (x, y) in enumerate(((-2.2, 2.0), (-.9, 2.7), (.5, 1.8), (1.8, 2.6), (3.2, 1.9), (4.0, 2.9))): k.blob((x, y, 3.02), (.95, .85, .24), VINE if i % 2 else VINE.of('#5E7D38'), 1, .22, seed=i)
    if k.hi: k.tube([(4.4, 3.3, 0), (4.5, 3.2, 1.2), (4.3, 3.35, 2.2), (4.1, 3.0, 2.95)], .05, 5, P.bark)
    # street wall with the light-blue railing, pillar and double driveway gate
    fb = Mat(PMETAL, '#7FA9C4'); k.span(-1.8, 4.6, 3.41, 3.69, 0, .9, P.stone, skip='d'); k.span(-1.84, 4.6, 3.37, 3.73, .9, .97, P.slab)
    for x in (-1.75, 4.65): k.span(x - .23, x + .23, 3.32, 3.78, 0, 2.05, trim, bevel=.04, skip='d'); k.box((x, 3.55, 2.1), (.56, .56, .1), P.slab)
    with k.at(0, 3.55, 0): k.rail_run([(-1.5, 0), (4.4, 0)], .97, .9, fb); [k.rail_run([(a, 0), (b, 0)], .1, 1.7, fb, gap=.28) for a, b in ((-8.72, -6.64), (-6.56, -4.48))]
    for x in (-4.35, -8.85): k.cyl((x, 3.55, 0), (x, 3.55, 1.95), .11, .11, 8, fb); k.blob((x, 3.55, 2.02), .14, fb, 1, 0) if 0 else None
    if k.hi:
        for x in (-5.55, -7.65):
            with k.at(x, 3.6, 1.0, rx=-90): k.lathe([(.27, 0), (.27, .03), (0, .03)], 14, P.white, smooth=False); 
            with k.at(x, 3.635, 1.0): k.span(.05, .11, 0, .012, -.16, .16, P.red, skip='b'); k.span(-.1, .11, 0, .012, .1, .16, P.red, skip='b'); k.span(-.1, .05, 0, .012, -.02, .04, P.red, skip='b'); k.span(-.1, -.05, 0, .012, .0, .12, P.red, skip='b')
    garden = P.concrete; k.span(-9.1, -8.8, -3.4, 3.4, 0, 1.4, garden, skip='d'); k.span(-9.14, -8.76, -3.44, 3.44, 1.4, 1.47, P.slab)
    hedge(k, 2.4, 4.2, 2.35, 1.2, 3, .5)


@model('Sultanbeyli_PinkApartman', cat='building')
def pink(k):
    w, d, h = 8.4, 8.8, 9.9; wl = PV('#D2B3B4', 1); fz = (1.1, 4.2, 7.3)
    fac(k, 'f', w, d, .5, h, wl, [(u, z, 1.2, 1.45, 'pvc2') for u in (2.6, -2.9) for z in fz] + [(-.4, z, 2.25, 1.45, 'pvc3t') for z in fz[1:]], doors=[(-.4, 1.5, 2.35, P.wood_d, dict(v=.05, leafs=2, canopy=P.slab))], trim=trim, extra=lambda k, L: [k.span(-1.75, .95, 0, .1, z - .62, z - .1, PV('#B98C8E'), skip='b') for z in fz[1:]])
    for s in 'lr': fac(k, s, w, d, .5, h, wl, [(u, z, 1.2, 1.4, 'pvc2') for u in (-2.6, 2.6) for z in fz], extra=lambda k, L: k.downpipe(-L / 2 + .3, .1, h))
    fac(k, 'b', w, d, .5, h, wl, [(u, z, 1.3, 1.4, 'pvc2') for u in (-2.6, 2.6) for z in fz] + [(0, z - .85, 1.4, 2.2, 'pvc2t', dict(sill=False)) for z in fz[1:]], extra=lambda k, L: [k.balcony(0, z - .9, 2.6, 1, 'iron') for z in fz[1:]])
    k.band(w, d, 0, .5, .06, P.stone); [k.band(w, d, z, z + .16, .06, trim) for z in (3.42, 6.52)]; k.band(w, d, h - .1, h + .1, .2, trim)
    k.hip(w, d, h + .1, 1.35, .35, P.tile_old, fascia=.14); k.chimney(1.8, 1.2, h + .6, 1.4)


@model('Sultanbeyli_MahalleApartman', cat='building')
def mahalle(k):
    w, d, g, h = 9.8, 9.6, 3.4, 10.2; wl = PV('#DDD8CC', 1); fz = (g + .95, g + 4.3)
    with k.side('f', w, d)[0]:
        k.shopfront(0, 9.0, g - .1, Mat(PMETAL, '#24506E'), Mat(FABRIC, '#2E6E8E'), door_at=.5); [k.span(x - .2, x + .2, -.3, .1, 0, g, P.stone, skip='b') for x in (-4.7, 4.7)]
        ws = [(u, z, 1.3, 1.5, 'pvc2') for u in (-3.6, 3.6) for z in fz] + [(0, z - .85, 1.8, 2.3, 'pvc2t', dict(sill=False)) for z in fz]
        k.wall(-w / 2, w / 2, g - .1, h, wl, [k.hole(*q[:4]) for q in ws]); [k.window(*q[:5], trim=trim, **(q[5] if len(q) > 5 else {})) for q in ws]; [k.balcony(0, z - .88, 3.6, 1.1, 'mixed', body=PV('#8FA3AC')) for z in fz]
    for s in 'lrb': fac(k, s, w, d, .5, h, wl, [(u, z, 1.3, 1.4, 'pvc2') for u in (-2.8, 2.8) for z in (1.1, *fz)], extra=lambda k, L: k.downpipe(-L / 2 + .3, .1, h))
    k.band(w, d, 0, .5, .06, P.stone); k.band(w, d, h - .1, h + .1, .2, trim); k.hip(w, d, h + .1, 1.2, .4, P.tile, fascia=.16); k.chimney(2, -1, h + .6, 1.2)


@model('Sultanbeyli_BrickConstruction', cat='building')
def brickc(k):
    w, d = 11.8, 9.8; c = P.concrete; fl = [i * 3.05 for i in range(4)]
    for i, z in enumerate(fl[1:]): k.span(-w / 2 - .4, w / 2 + .4, -d / 2 - .4, d / 2 + .4, z - .2, z, c, bevel=.03)
    for s in 'fblr':
        ctx, L = k.side(s, w, d)
        with ctx:
            n = 4 if s in 'fb' else 3; b = (L - .4) / n
            for f in range(3):
                z0, z1 = fl[f], fl[f + 1] - .2
                for i in range(n):
                    u = -L / 2 + .2 + b * (i + .5); op = (u - .7, u + .7, z0 + .95, z0 + 2.35) if (i + f) % 3 or s != 'f' else (u - .6, u + .6, z0, z0 + 2.3)
                    if f == 2 and (i + len(s)) % 4 == 1: continue   # a bay still open to the frame
                    k.wall(u - b / 2 + .17, u + b / 2 - .17, z0, z1, P.brick, [op], reveal=.2); k.face([(op[1], -.2, op[2]), (op[0], -.2, op[2]), (op[0], -.2, op[3]), (op[1], -.2, op[3])], Mat(PAINT, '#2B2723'))
                    if op[2] > z0: k.span(op[0] - .1, op[1] + .1, -.15, .05, op[2] - .07, op[2], c, skip='b')
                for i in range(n + 1): x = -L / 2 + .2 + b * i; k.span(x - .18, x + .18, -.32, .04, z0, z1, c, skip='td')
    z = fl[3]; [[k.beam((x + a, y + b, z), (x + a * 1.3, y + b * 1.3, z + 1.0), .025, .025, Mat(METAL, '#7A5240'), caps=False) for a in (-.1, .1) for b in (-.1, .1)] for x in (-5.7, -1.9, 1.9, 5.7) for y in (-4.7, 0, 4.7)] if k.hi else None
    for i in range(3): k.span(-4.6, -2.6, 1.0 + i * .02, 2.2, z + i * .28, z + .26 + i * .28, P.brick)
    k.span(1.5, 4.5, -3, -1.2, z, z + .35, P.wood_l); [k.beam((1.5 + i * .5, -3.3, z + .4), (1.8 + i * .5, -.6, z + .45), .1, .08, P.wood) for i in range(6)]
    if k.hi:   # scaffold on the street face
        y = d / 2 + 1.0
        for x in (-5.4, -1.8, 1.8, 5.4): k.beam((x, y, 0), (x, y, 7.6), .06, .06, P.galv, caps=False); [k.beam((x, y, h), (x, d / 2, h), .05, .05, P.galv, caps=False) for h in (2.6, 5.6)]
        for h in (2.6, 5.6): k.span(-5.5, 5.5, y - .75, y - .05, h, h + .06, P.wood_l); k.beam((-5.4, y, h + 1), (5.4, y, h + 1), .05, .05, P.galv, caps=False)
        k.beam((-5.4, y, .1), (-1.8, y, 5.6), .05, .05, P.galv, caps=False); k.beam((5.4, y, .1), (1.8, y, 5.6), .05, .05, P.galv, caps=False)
