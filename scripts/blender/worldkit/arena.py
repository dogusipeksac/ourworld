"""Tactical arena in a sandstone town. x / y equal the unscaled local x / z of TacticalArenaMap (62 x 52 m)."""
import math
from wk import *
from buildings import PV
TAU = math.tau
sand = Mat(PLASTER, '#D8C29A'); sand_d = Mat(PLASTER, '#C4AB82'); sand_l = Mat(PLASTER, '#E6D6B6'); st = Mat(STONE, '#B9A88A'); st_d = Mat(STONE, '#9C8B70'); steel = Mat(PMETAL, '#3B444C'); tim = Mat(WOOD, '#7A5C3E'); tim_l = Mat(WOOD, '#A98257'); door = Mat(PMETAL, '#4E6F6B'); yel = Mat(PMETAL, '#D9A032'); con = Mat(CONCRETE, '#A9A79E'); con_l = Mat(CONCRETE, '#BDBAB0'); gun = Mat(PMETAL, '#566057')


def sandwall(k, L, H, m, t=.42, patches=0, seed=0, z0=0):
    """Plastered wall on a stone base along x, both faces, with exposed-brick patches and a coping."""
    k.span(-L / 2, L / 2, -t, t, z0, H, m, skip='d'); k.span(-L / 2 - .03, L / 2 + .03, -t - .09, t + .09, z0, z0 + .55, st, bevel=.03, skip='d'); k.span(-L / 2 - .05, L / 2 + .05, -t - .1, t + .1, H, H + .2, st, bevel=.03)
    for i in range(patches):   # plaster fallen off: stepped brick courses with a ragged outline
        u = -L / 2 + L * (i + .5) / patches + math.sin(seed + i * 2.1) * 1.1; v = .62 + (i * 7 + seed) % 4 * .5
        for s in (-1, 1):
            for j in range(5):
                a = (.62, .95, .8, .5, .22)[j] * (1 + .2 * math.sin(i * 3 + seed)); o = .16 * math.sin(j * 2.6 + i + seed); y = s * (t + .012); q = [(u + o - a, y, v + j * .2), (u + o + a, y, v + j * .2), (u + o + a, y, v + j * .2 + .2), (u + o - a, y, v + j * .2 + .2)]; k.face(q if s < 0 else q[::-1], P.brick)


@model('Arena_Walls', cat='special', ao=1.4)
def awalls(k):
    H = 5.3
    for x, y, rz, L, n, sd in ((0, -26.3, 0, 62.8, 9, 1), (31.3, 0, 90, 52.8, 7, 2), (-31.3, 0, 90, 52.8, 7, 5), (-17.6, 26.3, 0, 27.6, 4, 3), (17.6, 26.3, 0, 27.6, 4, 7)):
        with k.at(x, y, 0, rz):
            sandwall(k, L, H, sand if rz == 0 else sand_l, .38, n, sd); m = max(2, round(L / 7.5))
            for i in range(m + 1):   # buttress piers
                u = -L / 2 + .3 + (L - .6) * i / m; k.span(u - .42, u + .42, -.56, .56, 0, 4.2, sand_d, skip='td'); [k.face([(u - .42, s * .56, 4.2), (u + .42, s * .56, 4.2), (u + .42, s * .38, 4.75), (u - .42, s * .38, 4.75)][::-s], st) for s in (-1, 1)]; k.span(u - .5, u + .5, -.64, .64, 0, .6, st_d, bevel=.03, skip='d')
    for sx in (-10.5, 10.5):   # lane walls and the connector arch
        for sy in (-7.8, 7.8):
            with k.at(sx, sy, 0, 90): sandwall(k, 8.4, 3.9, sand_l, .42, 2, int(sx + sy))
        with k.at(sx, 0, 0, 90):
            r = 3.0; n = 12 if k.hi else 7; pts = [(r * math.cos(math.pi * i / n), .95 + 2.25 * math.sin(math.pi * i / n)) for i in range(n + 1)]
            for i in range(n):
                (a, za), (b, zb) = pts[i], pts[i + 1]
                for s in (-1, 1): q = [(a, s * .46, za), (b, s * .46, zb), (b, s * .46, 4.15), (a, s * .46, 4.15)]; k.face(q[::-s] if 0 else (q if s > 0 else q[::-1]), sand_l)
                k.face([(a, .46, za), (a, -.46, za), (b, -.46, zb), (b, .46, zb)], sand_d)
                mx, mz = (a + b) / 2, (za + zb) / 2; ang = math.atan2(mz - .95, mx); k.beam((mx - .02 * math.cos(ang), 0, mz + .05), (mx + .5 * math.cos(ang), 0, mz + .5 * math.sin(ang)), 1.06, math.dist(pts[i], pts[i + 1]) * .96, st if i % 2 else st_d) if k.hi else None
            for s in (-1, 1): k.span(*sorted((s * 3.0, s * 3.62)), -.5, .5, 0, 4.15, sand_l, skip='td'); k.span(*sorted((s * 2.92, s * 3.7)), -.58, .58, 0, 1.0, st, bevel=.04, skip='d')
            k.span(-3.7, 3.7, -.58, .58, 4.15, 4.33, st, bevel=.03); [k.face([(-4, s * .95, 4.3), (4, s * .95, 4.3), (4, 0, 4.72), (-4, 0, 4.72)][::s if 1 else 1] if s < 0 else [(4, .95, 4.3), (-4, .95, 4.3), (-4, 0, 4.72), (4, 0, 4.72)], P.tile_old) for s in (-1, 1)]; [k.face([(s * 4, -.95, 4.3), (s * 4, .95, 4.3), (s * 4, 0, 4.72)][::s], sand_d) for s in (-1, 1)]; k.face([(-4, -.95, 4.3), (-4, .95, 4.3), (4, .95, 4.3), (4, -.95, 4.3)], tim)
    [k.span(*sorted((s * 3.3, s * 3.55)), -18.4, 18.4, 0, .07, st, skip='d') for s in (-1, 1)]
    # middle door frame
    [k.span(x - .2, x + .2, -.5, .5, 0, 4.3, tim, skip='d') for x in (-6.75, 6.75)]; k.span(-7.0, 7.0, -.46, .46, 3.95, 4.36, tim, bevel=.03); [k.beam((s * 6.6, 0, 3.0), (s * 5.6, 0, 3.95), .2, .24, tim) for s in (-1, 1)]; [k.span(*sorted((s * 6.95, s * 10.1)), -.32, .32, 0, 3.7, sand_d, skip='d') for s in (-1, 1)]; [k.span(*sorted((s * 6.95, s * 10.1)), -.4, .4, 3.7, 3.86, st, bevel=.03) for s in (-1, 1)]


@model('Arena_Door', cat='special', lods=1)
def adoor(k):
    """Leaf of the middle double door, 4.6 x 3.9."""
    k.span(-2.3, 2.3, -.1, .1, .06, 3.88, door, bevel=.02)
    for s in (-1, 1):
        [k.span(-2.3, 2.3, *sorted((s * .1, s * .16)), z, z + .22, door.dark(.8)) for z in (.1, 1.85, 3.62)]; [k.span(x - .11, x + .11, *sorted((s * .1, s * .16)), .1, 3.84, door.dark(.8)) for x in (-2.18, 0, 2.18)]; [k.beam((a, s * .13, .35), (b, s * .13, 1.85), .14, .05, door.dark(.72)) for a, b in ((-2.1, -.1), (2.1, .1))]
        k.span(-1.7, -.4, *sorted((s * .1, s * .112)), 2.4, 3.3, Mat(PMETAL, '#8E6A48')); k.span(.5, 1.3, *sorted((s * .1, s * .112)), .5, 1.2, Mat(PMETAL, '#7C4F38')); k.span(1.95, 2.1, *sorted((s * .16, s * .24)), 1.7, 2.3, steel)


@model('Arena_SiteA', cat='special', ao=1.4)
def sitea(k):
    """Raised platform: centre (-20, 9), 14.4 x 9 x 1.157 m with ramps at both ends."""
    X, Y, w, l, h = -20, 9, 7.2, 4.5, 1.25 / 1.08
    k.span(X - w, X + w, Y - l, Y + l, 0, h - .1, sand_d, skip='td'); k.span(X - w - .1, X + w + .1, Y - l - .1, Y + l + .1, h - .16, h, st, bevel=.03, top=con_l); k.span(X - w - .08, X + w + .08, Y - l - .08, Y + l + .08, 0, .28, st_d, bevel=.03, skip='d')
    for s in 'fblr':
        with k.at(X, Y, 0), k.side(s, 2 * w, 2 * l)[0]:
            L = w if s in 'fb' else l; n = 6 if s in 'fb' else 4; [k.span(-L + 2 * L * i / n - .16, -L + 2 * L * i / n + .16, 0, .07, .28, h - .16, st, skip='bd') for i in range(n + 1) if not (s in 'fb' and abs(-L + 2 * L * i / n) < 3.4)]
    for i in range(1, 6): k.span(X - w + 2 * w * i / 6 - .02, X - w + 2 * w * i / 6 + .02, Y - l, Y + l, h, h + .004, st_d, skip='dfblr')
    k.span(X - w, X + w, Y - .02, Y + .02, h, h + .004, st_d, skip='dfblr')
    for s in (-1, 1):
        y0, y1 = Y + s * l, Y + s * (l + 6)
        k.face([(X + 3.2, y0, h), (X + 3.2, y1, .01), (X - 3.2, y1, .01), (X - 3.2, y0, h)][::s], con_l)
        n = 9
        for i in range(1, n): t = i / n; y = y0 + (y1 - y0) * t; z = h * (1 - t) + .008; k.box((X, y, z), (5.8, .07, .03), con)
        for sx in (-1, 1):
            x0, x1 = sorted((X + sx * 3.2, X + sx * 3.42)); a, b = sorted((y0, y1)); hi = lambda y: h * (1 - abs(y - y0) / 6) + .17
            for x, f in ((x0, 1), (x1, -1)): q = [(x, a, 0), (x, b, 0), (x, b, hi(b)), (x, a, hi(a))]; k.face(q[::-f], sand_d)
            k.face([(x0, a, hi(a)), (x1, a, hi(a)), (x1, b, hi(b)), (x0, b, hi(b))], st); k.face([(x0, y1, 0), (x1, y1, 0), (x1, y1, .17), (x0, y1, .17)][::-s if 1 else 1], st)
    for x in (-24.8, -15.2):
        k.rail_run([(x - 2.1, Y - l + .12), (x + 2.1, Y - l + .12)], h, .92, steel, bars=False); k.span(x - 2.05, x + 2.05, Y - l + .06, Y - l + .18, h + .12, h + .72, gun, bevel=.02); [k.span(u - .1, u + .1, Y - l + .05, Y - l + .19, h + .14, h + .7, yel) for u in (x - 1.5, x + 1.5)]


@model('Arena_SiteB', cat='special', ao=2)
def siteb(k):
    """Open steel shed over bombsite B."""
    k.span(12, 28, 3, 15, .0, .025, con, skip='d'); [k.span(12 + i * 4 - .02, 12 + i * 4 + .02, 3, 15, .025, .03, st_d, skip='dfblr') for i in range(1, 4)]
    rf = Mat(PMETAL, '#7C5A48'); x0, x1, y0, y1 = 13.6, 29.3, 3.7, 16.3
    for x in (14.0, 28.8):
        for y in (4.2, 15.8): k.span(x - .34, x + .34, y - .34, y + .34, 0, .5, con, bevel=.05, skip='d'); k.span(x - .16, x + .16, y - .17, y + .17, .5, 4.5, gun, skip='d'); k.span(x - .16, x + .16, y - .185, y + .185, .5, 1.3, yel, skip='d'); s = 1 if y < 10 else -1; k.beam((x, y, 3.5), (x, y + s * 1.0, 4.45), .1, .12, gun)
    for y in (4.2, 10, 15.8):
        k.beam((x0, y, 4.45), (x1, y, 4.45), .14, .14, gun); k.beam((x0, y, 4.75), (21.45, y, 5.55), .12, .14, gun); k.beam((21.45, y, 5.55), (x1, y, 4.75), .12, .14, gun)
        if k.hi: [k.beam((x0 + (x1 - x0) * a, y, 4.48), (x0 + (x1 - x0) * b, y, 4.75 + .8 * (1 - abs(b - .5) * 2)), .07, .07, gun, caps=False) for a, b in ((.17, .3), (.33, .3), (.33, .5), (.67, .5), (.67, .7), (.83, .7))]
    for x in (14.0, 28.8): k.beam((x, y0, 4.55), (x, y1, 4.55), .12, .16, gun)
    e = .45
    for s in (-1, 1):
        a = x0 - e if s < 0 else x1 + e; za = 4.75 - e * .1; n = 16 if k.hi else 1
        for i in range(n):
            u0, u1 = y0 - .5 + (y1 - y0 + 1) * i / n, y0 - .5 + (y1 - y0 + 1) * (i + .55) / n if n > 1 else y1 + .5; u2 = y0 - .5 + (y1 - y0 + 1) * (i + 1) / n
            q = lambda p, r, d: [(a, p, za + d), (a, r, za + d), (21.45, r, 5.72 + d), (21.45, p, 5.72 + d)][::s]
            k.face(q(u0, u1, .05), rf); k.face(q(u1, u2, 0), rf.dark(.8)) if n > 1 else None
        k.face([(a, y0 - .5, za - .03), (a, y1 + .5, za - .03), (21.45, y1 + .5, 5.68), (21.45, y0 - .5, 5.68)][::-s], rf.dark(.5))
    k.span(21.25, 21.65, y0 - .52, y1 + .52, 5.72, 5.84, rf)


@model('Arena_Lamp', cat='special', lods=1)
def alamp(k): k.span(-2.1, 2.1, -.16, .16, -.02, .08, steel, bevel=.015); k.face([(-2.0, .12, -.025), (2.0, .12, -.025), (2.0, -.12, -.025), (-2.0, -.12, -.025)], P.lamp); [k.beam((x, 0, .06), (x, 0, .4), .02, .02, steel, caps=False) for x in (-1.6, 1.6)]


@model('Arena_Crate', cat='street')
def acrate(k):
    """1.3 m military crate, origin at the floor."""
    k.span(-.6, .6, -.6, .6, .05, 1.25, tim_l)
    for s in 'fblr':
        with k.side(s, 1.2, 1.2)[0]: [k.span(-.65 if s in 'fb' else -.6, .65 if s in 'fb' else .6, 0, .05, z, z + .15, tim, skip='b') for z in (0.02, 1.13)]; [k.span(x - .07, x + .07, 0, .05, .17, 1.13, tim, skip='btd') for x in (-.53, .53)]; k.beam((-.46, .022, .2), (.46, .022, 1.1), .14, .04, tim, up=(0, 1, 0)); k.span(-.2, .2, .0, .008, .98, 1.08, P.dark, skip='b') if k.hi else None
    for y in (-.53, .53): k.span(-.65, .65, y - .08, y + .08, 1.25, 1.3, tim)
    [k.span(x - .07, x + .07, -.45, .45, 1.25, 1.29, tim) for x in (-.55, 0, .55)] if k.hi else None


@model('Arena_Pallet', cat='street', lods=1)
def pallet(k): [k.span(x - .05, x + .05, -.57, .57, 0, .09, tim) for x in (-.5, 0, .5)]; [k.span(-.57, .57, y - .06, y + .06, .09, .115, tim_l) for y in (-.51, -.31, -.1, .1, .31, .51)]


@model('Arena_Spool', cat='street')
def spool(k):
    for z in (0, .9): k.lathe([(0, z), (.52, z), (.52, z + .07), (0, z + .07)], 16 if k.hi else 10, tim_l, crease=30); k.lathe([(.12, z + .07 if z else 0), (.12, z + .1), (0, z + .1)], 8, steel, crease=30) if z else None
    k.lathe([(.3, .07)] + [(.3 + .03 * (i % 2), .07 + .83 * i / 8) for i in range(1, 8)] + [(.3, .9)], 14 if k.hi else 8, P.dark); k.tube([(.3, .1, .3), (.45, .3, .1), (.75, .25, .02), (.9, -.05, .02)], .025, 5, P.dark)


@model('Arena_Jersey', cat='street')
def jersey(k):
    p = [(-.39, 0), (-.39, .16), (-.2, .55), (-.13, 1.44), (.13, 1.44), (.2, .55), (.39, .16), (.39, 0)]; L = 1.4
    for i in range(7): a, b = p[i], p[i + 1]; k.face([(L, a[0], a[1]), (-L, a[0], a[1]), (-L, b[0], b[1]), (L, b[0], b[1])][::-1], con_l)
    [k.face([(s * L, y, z) for y, z in p][::-s if 1 else 1], con_l) for s in (-1, 1)]
    for s in (-1, 1):
        for i in range(6): u = -1.3 + i * .45; q = [(u, s * .158, 1.12), (u + .22, s * .158, 1.12), (u + .34, s * .146, 1.3), (u + .12, s * .146, 1.3)]; k.face(q if s < 0 else q[::-1], yel if i % 2 else P.dark)
        [k.span(x - .16, x + .16, *sorted((s * .385, s * .4)), .0, .1, P.dark) for x in (-.8, .8)]
    [k.tube([(x - .1, 0, 1.42), (x - .1, 0, 1.53), (x + .1, 0, 1.53), (x + .1, 0, 1.42)], .018, 5, steel) for x in (-.8, .8)]


@model('Arena_Sandbags', cat='street')
def bags(k):
    """Sandbag wall 2.4 m long, 1.05 m high."""
    c = [Mat(FABRIC, x) for x in ('#B09B70', '#A48F66', '#BBA77D')]
    for r in range(4):
        n = 4 if r % 2 == 0 else 3; w = 2.4 / 4
        for i in range(n):
            for d in ((-.17, .17) if r < 2 else (0,)):
                x = -1.2 + (i + .5 + (.5 if r % 2 else 0)) * w
                with k.at(x, d + .02 * math.sin(i * 3 + r), .135 + r * .255, 4 * math.sin(i * 5 + r * 3)): k.box((0, 0, 0), (w * .98, .38 if r < 2 else .46, .27), c[(i + r) % 3], bevel=.085 if k.hi else 0)


@model('Arena_Container', cat='industrial')
def cont(k):
    """Shipping container 5.0 x 2.7 x 2.5 (x, z, y); tint slot 1."""
    m = Mat(PMETAL, '#4F6B52', 1); f = m.dark(.8); X, Y, H = 2.5, 1.25, 2.7
    for s in (-1, 1):
        n = 20 if k.hi else 0
        if n:
            for i in range(n):
                a, b = -X + .15 + (2 * X - .3) * i / n, -X + .15 + (2 * X - .3) * (i + 1) / n; o0, o1 = (0, 0) if i % 4 == 0 else (0, .05) if i % 4 == 1 else (.05, .05) if i % 4 == 2 else (.05, 0); q = [(a, s * (Y - .02 - o0), .16), (b, s * (Y - .02 - o1), .16), (b, s * (Y - .02 - o1), H - .12), (a, s * (Y - .02 - o0), H - .12)]; k.face(q[::1] if s < 0 else q[::-1], m)
        else: q = [(-X, s * (Y - .03), .16), (X, s * (Y - .03), .16), (X, s * (Y - .03), H - .12), (-X, s * (Y - .03), H - .12)]; k.face(q if s < 0 else q[::-1], m)
        k.beam((-X, s * (Y - .06), .1), (X, s * (Y - .06), .1), .12, .17, f); k.beam((-X, s * (Y - .06), H - .07), (X, s * (Y - .06), H - .07), .12, .13, f)
    [k.span(x - .08, x + .08, y - .08, y + .08, 0, H, f, bevel=.01) for x in (-X + .08, X - .08) for y in (-Y + .08, Y - .08)]; [k.box((x, y, z), (.19, .19, .13), P.dark) for x in (-X + .08, X - .08) for y in (-Y + .08, Y - .08) for z in (.065, H - .065)]
    k.face([(-X, -Y + .05, H - .03), (X, -Y + .05, H - .03), (X, Y - .05, H - .03), (-X, Y - .05, H - .03)], m); [k.beam((-X + .4 + i * .7, -Y + .1, H - .02), (-X + .4 + i * .7, Y - .1, H - .02), .2, .03, f, caps=False) for i in range(7 if k.hi else 0)]
    for s in (-1, 1): k.span(*sorted((s * (X - .06), s * (X - .01))), -Y + .12, Y - .12, .14, H - .12, m); k.span(*sorted((s * (X - .06), s * (X + .005))), -Y + .1, Y - .1, .04, .16, f); k.span(*sorted((s * (X - .06), s * (X + .005))), -Y + .1, Y - .1, H - .14, H - .02, f)
    [k.beam((X + .03, y, .12), (X + .03, y, H - .1), .035, .035, P.galv) for y in (-.75, -.25, .25, .75)]; [k.box((X + .05, y, 1.15), (.05, .28, .05), P.galv) for y in (-.62, .62)]; k.span(X - .012, X + .004, -.01, .01, .16, H - .14, P.dark)
    for s in (-1, 1): k.span(-1.9, -.7, *sorted((s * (Y - .03), s * (Y - .012))), 1.75, 2.15, P.white)


@model('Arena_Van', cat='vehicle')
def avan(k):
    """Burnt-out armoured van used as cover; nose to +y."""
    m = Mat(PMETAL, '#5B6A5A'); d = m.dark(.75); g = P.glass
    def sec(y, zb, zt, wb, wt, ch=.12): return [(-wb, y, zb), (-wb, y, zb + .5), (-wt, y, zt - ch), (-wt + ch, y, zt), (wt - ch, y, zt), (wt, y, zt - ch), (wb, y, zb + .5), (wb, y, zb)]
    S = [sec(-2.3, .5, 1.95, 1.0, .92), sec(1.55, .5, 1.98, 1.05, .94), sec(2.25, .5, 1.42, 1.04, .9), sec(3.2, .52, 1.22, .98, .84), sec(3.28, .55, 1.0, .92, .84)]
    for a, b in zip(S, S[1:]):
        for i in range(7): k.face([a[i], a[i + 1], b[i + 1], b[i]], m if i not in (3,) else d)
    k.face(S[0][::-1], m); k.face(S[-1], m); k.face([S[0][0], S[1][0], S[1][-1], S[0][-1]], P.dark)
    k.face([(-.8, 1.62, 1.93), (-.86, 2.2, 1.47), (.86, 2.2, 1.47), (.8, 1.62, 1.93)], g)
    for s in (-1, 1):
        q = [(s * 1.03, .55, 1.32), (s * 1.03, 1.75, 1.32), (s * .965, 1.5, 1.83), (s * .965, .55, 1.83)]; k.face(q[::s], g); [k.face([(s * 1.03, y, 1.35), (s * 1.03, y + .7, 1.35), (s * .97, y + .7, 1.7), (s * .97, y, 1.7)][::s], P.dark) for y in (-1.8, -.7)]
        k.span(*sorted((s * 1.05, s * 1.075)), .4, .43, .6, 1.8, P.dark); k.span(*sorted((s * 1.05, s * 1.08)), .5, .7, 1.12, 1.17, P.dark); k.box((s * 1.2, 1.75, 1.45), (.2, .1, .26), P.dark, bevel=.02)
        for y in (-1.45, 2.2):
            with k.at(s * .95, y, .42, ry=90): k.lathe([(.22, -.13), (.4, -.13), (.42, -.08), (.42, .08), (.4, .13), (.22, .13)], 14 if k.hi else 8, P.rubber, crease=40); k.lathe([(.22, s * .1), (.1, s * .05), (0, s * .07)][::1], 10, P.galv)
            k.tube([(s * 1.03, y + .5 * math.cos(math.pi * i / 6), .42 + .5 * math.sin(math.pi * i / 6)) for i in range(7)], .05, 5, d)
        k.box((s * .7, 3.26, .85), (.26, .06, .18), P.lamp, bevel=.02); k.box((s * .85, -2.31, 1.0), (.16, .05, .3), P.red)
    k.span(-1.02, 1.02, 3.24, 3.42, .4, .66, P.dark, bevel=.04); k.span(-1.0, 1.0, -2.45, -2.3, .4, .62, P.dark, bevel=.03); [k.span(x - .03, x + .03, 3.4, 3.47, .4, 1.12, P.dark) for x in (-.4, .4)]; k.span(-.5, .5, 3.27, 3.3, .72, .95, P.dark); k.span(-.02, .02, -2.33, -2.3, .7, 1.85, d)
    [k.beam((-.85, y, 2.05), (.85, y, 2.05), .05, .05, steel) for y in (-1.9, -.9, .1, 1.1)]; [k.beam((x, -2.0, 2.08), (x, 1.2, 2.08), .05, .05, steel) for x in (-.8, .8)]; k.box((-.3, -.9, 2.22), (.7, 1.0, .28), tim_l, bevel=.02); k.box((.4, .3, 2.2), (.4, .6, .22), Mat(FABRIC, '#8A7B55'), bevel=.07)


@model('Arena_Awning', cat='street', lods=1)
def aawn(k):
    """Cloth canopy 6.4 x 2.2 m hung on a wall (wall side -y); tint slot 2, origin at the middle of the cloth."""
    c = Mat(FABRIC, '#A8342A', 2); w = Mat(FABRIC, '#E9DFC6'); n = 10; hw = 3.2
    prof = [(-1.1, .42), (-.4, .12), (.4, -.08), (1.1, -.2)]
    for i in range(n):
        a, b = -hw + 2 * hw * i / n, -hw + 2 * hw * (i + 1) / n; m = c if i % 2 == 0 else w
        for (y0, z0), (y1, z1) in zip(prof, prof[1:]): q = [(b, y0, z0), (a, y0, z0), (a, y1, z1), (b, y1, z1)]; k.face(q, m); k.face([(x, y, z - .015) for x, y, z in q][::-1], m.dark(.62))
        q = [(b, 1.1, -.2), (a, 1.1, -.2), (a, 1.12, -.42), ((a + b) / 2, 1.12, -.5), (b, 1.12, -.42)]; k.face(q, m); k.face(q[::-1], m.dark(.62))
    [k.beam((x, -1.12, -.75), (x, 1.05, -.26), .05, .05, tim) for x in (-2.8, 0, 2.8)]; k.beam((-hw, 1.08, -.23), (hw, 1.08, -.23), .06, .06, tim)


@model('Arena_Pergola', cat='street', lods=1)
def aperg(k):
    """Pergola over A long: centre at origin, 9.6 x 8.4 m, z 0 is the beam underside."""
    [k.beam((x, -4.2, .1), (x, 4.2, .1), .2, .22, tim) for x in (-4.6, 4.6)]; [k.beam((-5.0, -3.9 + i * .98, .28), (5.0, -3.9 + i * .98, .28), .12, .18, tim_l) for i in range(9)]; [k.box((x, y, -.15), (.3, .22, .34), st) for x in (-4.6, 4.6) for y in (-3.9, 3.9)]
    for i, (a, b) in enumerate(((-3.9, -1.9), (-.9, 1.05))): q = [(-3.2 + i * 2, a, .39), (1.6 + i * 1.4, a, .39), (1.6 + i * 1.4, b, .39), (-3.2 + i * 2, b, .39)]; m = Mat(FABRIC, ('#C98A3C', '#8E3B32')[i]); k.face(q, m); k.face(q[::-1], m.dark(.6))


@model('Arena_Tower', cat='special', ao=2)
def atower(k):
    """Timber and steel lookout in the corner; lamp mount at 7.65."""
    k.span(-1.25, 1.25, -1.25, 1.25, 0, .7, st, bevel=.06, skip='d')
    [k.beam((x * 1.0, y * 1.0, .7), (x * .95, y * .95, 8.0), .2, .2, tim) for x in (-1, 1) for y in (-1, 1)]
    for s in 'fblr':
        with k.side(s, 2.0, 2.0)[0]: [k.beam((-.95, -.02, z), (.95, -.02, z + 2.5), .08, .1, tim_l) for z in (.9, 3.5)]; k.beam((-.98, 0, 3.45), (.98, 0, 3.45), .1, .14, tim); k.span(-1.4, 1.4, .3, .4, 6.3, 7.2, gun, bevel=.02); k.span(-1.4, 1.4, .4, .42, 6.62, 6.8, yel, skip='b')
    k.span(-1.42, 1.42, -1.42, 1.42, 6.1, 6.3, tim_l, bevel=.03); r = Mat(PMETAL, '#7C5A48'); k.lathe([(2.35, 7.95), (.2, 8.75), (0, 8.75)], 4, r, start=math.pi / 4, smooth=False); k.face([(-1.66, -1.66, 7.95), (-1.66, 1.66, 7.95), (1.66, 1.66, 7.95), (1.66, -1.66, 7.95)], tim)
    k.box((0, 0, 7.65), (1.6, .6, .3), steel, bevel=.04); [k.face([(-.7, s * .305, 7.53), (.7, s * .305, 7.53), (.7, s * .305, 7.77), (-.7, s * .305, 7.77)][::-s], P.lamp) for s in (-1, 1)]


def skyhouse(name, wm, w, variant):
    @model(name, cat='building', lods=3, ao=2)
    def fn(k):
        """Upper storeys behind the arena wall; w x 4.5 x 4.5 m, face +y.
        Detailed on ALL 4 facades (corner quoins, shuttered windows, balconies, rooftop chimneys/tanks/pergola)."""
        d, h = 4.5, 4.5
        fr = Mat(WOOD, ('#4E6F6B', '#6B4B33', '#3F6078')[variant])
        us = (-w * .31, 0, w * .31)
        if k.far:
            k.span(-w / 2, w / 2, -d / 2, d / 2, 0, h, wm, skip='d')
            k.span(-w / 2, w / 2, -d / 2, d / 2, -.28, 0, tim)
            if variant == 1:
                k.span(-w / 2 - .12, w / 2 + .12, -d / 2 - .12, d / 2 + .12, h, h + .85, wm)
            else:
                k.hip(w, d, h, 1.15, .42, P.tile_old if variant else P.tile)
            return

        # All 4 walls carry windows, stringcourses & Mediterranean sandstone trim (no blank sides or backs!)
        for s in 'fblr':
            L = w if s in 'fb' else d
            with k.side(s, w, d)[0]:
                if s == 'f':
                    hs = [(u, 1.48 if (u or variant == 1) else .92, 1.12, 1.62 if (u or variant == 1) else 2.18) for u in us]
                elif s == 'b':
                    hs = [(-w * .26, 1.65, 1.05, 1.45), (w * .26, 1.65, 1.05, 1.45)]
                else:
                    hs = [(0.0, 1.55, 1.08, 1.55)]
                k.wall(-L / 2, L / 2, 0, h, wm, [k.hole(*q) for q in hs])
                # Molded lower sandstone belt course + upper eaves cornice band
                k.span(-L / 2 - .08, L / 2 + .08, 0, .095, .48, .68, st, bevel=.015 if k.hi else 0, skip='b')
                k.span(-L / 2 - .10, L / 2 + .10, 0, .12, h - .22, h, st_d, bevel=.015 if k.hi else 0, skip='b')
                for u, v, ww, hh in hs:
                    k.window(u, v, ww, hh, 'pvc2', frame=fr, trim=st)
                    # Deep projecting stone sill + timber lintel beam over every window
                    k.span(u - ww / 2 - .12, u + ww / 2 + .12, 0, .14, v - .11, v, st_d, skip='b')
                    k.span(u - ww / 2 - .14, u + ww / 2 + .14, 0, .11, v + hh, v + hh + .14, tim, skip='b')
                    if variant != 1:
                        # Louvered wooden side shutters flanking front & side windows
                        for sx in (-1, 1):
                            k.span(u + sx * (ww / 2 + .28) - .24, u + sx * (ww / 2 + .28) + .24, .02, .075, v, v + hh, fr, bevel=.008 if k.hi else 0)
                            if k.hi:
                                k.span(u + sx * (ww / 2 + .28) - .18, u + sx * (ww / 2 + .28) + .18, .072, .086, v + .14, v + hh - .14, fr.dark(.78))
                    elif k.hi:
                        # Sloped terracotta sun-hood canopy on limestone HouseB windows
                        k.face([(u - .74, .02, v + hh + .26), (u + .74, .02, v + hh + .26), (u + .74, .46, v + hh + .08), (u - .74, .46, v + hh + .08)], P.tile_old)
                        for sx in (-1, 1):
                            k.beam((u + sx * .62, .02, v + hh - .12), (u + sx * .62, .40, v + hh + .09), .05, .05, tim)
                # Front wrought-iron balcony (HouseA) or wooden Turkish cumba bay projection (HouseC)
                if s == 'f' and variant == 0:
                    k.balcony(0, .82, 2.6, .88, 'iron')
                elif s == 'f' and variant == 2:
                    # Sculpted projecting Turkish wooden cumba bay window with front & side panes, timber mullions & corbels
                    k.span(-1.38, 1.38, 0, .74, .74, 3.42, wm.dark(.94), bevel=.02 if k.hi else 0, skip='b')
                    k.span(-1.46, 1.46, 0, .84, 3.40, 3.58, tim, bevel=.018 if k.hi else 0)
                    k.span(-1.44, 1.44, 0, .80, .64, .76, tim, bevel=.015 if k.hi else 0)
                    for xc in (-1.18, -.42, .42, 1.18):
                        k.beam((xc, .04, .12), (xc, .70, .72), .12, .14, tim)
                    # Front bay twin casement windows protruding cleanly in front of y = 0.74
                    with k.at(0, .745, 0):
                        for bx in (-.58, .58):
                            k.span(bx - .46, bx + .46, -.02, .05, 1.38, 2.94, fr, bevel=.008 if k.hi else 0)
                            k.face([(bx + .38, .054, 1.46), (bx - .38, .054, 1.46), (bx - .38, .054, 2.86), (bx + .38, .054, 2.86)], P.glass)
                            k.span(bx - .025, bx + .025, .04, .068, 1.44, 2.88, fr)
                            k.span(bx - .40, bx + .40, .04, .068, 2.32, 2.38, fr)
                        k.span(-1.18, 1.18, -.02, .12, 1.28, 1.38, st_d)
                        k.span(-1.18, 1.18, -.02, .10, 2.94, 3.06, tim)
                    # Side bay narrow windows on left & right flanks of the cumba
                    if k.hi:
                        for sx in (-1, 1):
                            x0, x1 = sorted((sx * 1.37, sx * 1.41))
                            k.span(x0, x1, .16, .58, 1.42, 2.86, fr)
                            q = [(sx * 1.415, .22, 1.50), (sx * 1.415, .52, 1.50), (sx * 1.415, .52, 2.78), (sx * 1.415, .22, 2.78)]
                            k.face(q if sx > 0 else q[::-1], P.glass)
                # Wall-mounted AC units & utility detail on side/front walls
                if s == 'f' and variant == 2:
                    k.ac(w * .42, 1.0)
                elif s == 'r' and k.hi:
                    k.ac(1.15, 1.15)
                # Corner stone quoins along vertical edges (LOD0)
                if k.hi:
                    for i in range(6):
                        zq = .75 + i * .60
                        for sx in (-1, 1):
                            qlen = .42 if i % 2 == 0 else .26
                            x0, x1 = sorted((sx * (L / 2 + .02), sx * (L / 2 - qlen)))
                            k.span(x0, x1, 0, .055, zq, zq + .28, st_d, skip='b')

        # Jettied timber floor slab & diagonal knee-brace struts anchoring behind the arena wall
        k.span(-w / 2 - .06, w / 2 + .06, -d / 2 - .06, d / 2 + .06, -.30, 0, tim, bevel=.02 if k.hi else 0)
        for i in range(5):
            x = -w / 2 + .35 + (w - .70) * i / 4
            k.beam((x, -d / 2 + .15, -.30), (x, 1.5, -3.0), .20, .24, tim)
            k.span(x - .12, x + .12, 1.4, 1.75, -3.3, -.28, tim, skip='t')

        # Rich variant rooftops (terraced parapet + pergola + water tank OR tiled hipped roofs + brick chimneys + aerials)
        if variant == 1:
            k.span(-w / 2 - .14, w / 2 + .14, -d / 2 - .14, d / 2 + .14, h, h + .18, st, bevel=.03)
            # Crenellated parapet wall with sandstone coping cap
            for q in ((-w / 2, w / 2, d / 2 - .22, d / 2), (-w / 2, w / 2, -d / 2, -d / 2 + .22),
                      (-w / 2, -w / 2 + .22, -d / 2, d / 2), (w / 2 - .22, w / 2, -d / 2, d / 2)):
                k.span(*q, h + .18, h + .86, wm, skip='d')
                k.span(q[0] - .03, q[1] + .03, q[2] - .03, q[3] + .03, h + .86, h + .96, st_d, bevel=.015 if k.hi else 0)
            # Galvanized rooftop water tank on steel frame + timber shade pergola + TV aerial
            for sx in (-.48, .48):
                for sy in (-.48, .48):
                    k.beam((-w * .30 + sx, sy, h + .18), (-w * .30 + sx, sy, h + .58), .06, .06, steel, caps=False)
            k.lathe_at(-w * .30, 0, h + .56, [(.58, 0), (.60, .06), (.60, 1.25), (.50, 1.40), (.18, 1.46), (0, 1.48)], 12 if k.hi else 8, P.galv, crease=30)
            # Rooftop wooden shade pergola on the right terrace
            for px in (w * .08, w * .38):
                for py in (-1.4, 1.4):
                    k.beam((px, py, h + .18), (px, py, h + 2.25), .10, .10, tim, caps=False)
            for py in (-1.4, 1.4):
                k.beam((w * .05, py, h + 2.26), (w * .41, py, h + 2.26), .12, .12, tim)
            for i in range(6 if k.hi else 3):
                rx = w * .08 + (w * .30) * i / max(1, (5 if k.hi else 2))
                k.beam((rx, -1.65, h + 2.38), (rx, 1.65, h + 2.38), .07, .09, tim_l)
            # Rooftop satellite dish & antenna mast
            k.tube([(w * .36, -1.1, h + .18), (w * .36, -1.1, h + 2.65)], .03, 5, P.dark)
            k.span(w * .36 - .52, w * .36 + .52, -1.12, -1.08, h + 2.25, h + 2.30, P.dark)
            if k.hi:
                k.span(w * .36 - .36, w * .36 + .36, -1.12, -1.08, h + 2.48, h + 2.52, P.dark)
        else:
            # Pitched terracotta hip roof with brick chimney stack, clay cap & roof timber eaves detail
            k.hip(w, d, h, 1.22, .44, P.tile_old if variant else P.tile, soffit=tim)
            cx = (w * .24) if variant == 0 else (-w * .26)
            k.span(cx - .38, cx + .38, -.38, .38, h + .35, h + 2.05, P.brick, bevel=.02 if k.hi else 0, skip='d')
            k.span(cx - .46, cx + .46, -.46, .46, h + 2.05, h + 2.18, st, bevel=.015 if k.hi else 0)
            if k.hi:
                k.lathe_at(cx, 0, h + 2.18, [(.18, 0), (.16, .28), (.22, .32), (0, .34)], 8, P.tile, crease=30)
                # Decorative timber eaves rafter tails along front & back overhang
                for i in range(9):
                    rx = -w / 2 + .5 + (w - 1.0) * i / 8
                    for sy in (-1, 1):
                        k.box((rx, sy * (d / 2 + .22), h - .08), (.09, .42, .12), tim)
                # Rooftop TV mast on HouseC
                if variant == 2:
                    k.tube([(w * .28, .2, h + .55), (w * .28, .2, h + 2.45)], .026, 5, steel)
                    k.span(w * .28 - .42, w * .28 + .42, .18, .22, h + 2.20, h + 2.24, P.galv)
    return fn


skyhouse('Arena_HouseA', PV('#DDB67E'), 11.5, 0); skyhouse('Arena_HouseB', PV('#E9DCC0'), 11.0, 1); skyhouse('Arena_HouseC', PV('#C98F74'), 11.5, 2)


@model('Arena_Palace', cat='special', ao=2)
def palace(k):
    """Domed tower behind the north wall; base at 5.4 m in the arena."""
    for s in 'fblr':
        with k.side(s, 4.4, 4.4)[0]:
            k.wall(-2.2, 2.2, -.4, 7.1, sand, [k.hole(u, 4.2, .75, 1.7) for u in (-1.1, 0, 1.1)] + [k.hole(0, 1.0, .9, 1.5)]); [k.pane(u - .375, u + .375, 4.2, 5.9, -.14) for u in (-1.1, 0, 1.1)]; k.window(0, 1.0, .9, 1.5, 'pvc2', frame=tim, trim=st); k.span(-1.75, 1.75, 0, .1, 5.95, 6.12, st, skip='b'); k.span(-1.75, 1.75, 0, .14, 4.02, 4.18, st, skip='b'); k.span(-2.26, 2.26, 0, .07, 3.0, 3.2, st, skip='b'); [k.span(u - .1, u + .1, 0, .09, 4.18, 5.95, st, skip='b') for u in (-.55, .55, -1.62, 1.62)]
    k.span(-2.5, 2.5, -2.5, 2.5, 7.1, 7.45, st, bevel=.08)
    for sx in (-1, 1):
        for sy in (-1, 1): k.span(sx * 2.2 - .2, sx * 2.2 + .2, sy * 2.2 - .2, sy * 2.2 + .2, 7.45, 8.2, sand_l); k.lathe_at(sx * 2.2, sy * 2.2, 8.2, [(.26, 0), (.2, .2), (0, .42)], 8, P.gold)
    n = 16 if k.hi else 10; k.lathe([(1.85, 7.45), (1.85, 8.35), (1.95, 8.4), (1.95, 8.55), (1.8, 8.55)], n, sand_l, crease=30); teal = Mat(TILE, '#3E7F80')
    k.lathe([(1.8 * math.cos(t), 8.55 + 1.75 * math.sin(t)) for t in [math.pi / 2 * i / 6 for i in range(6)]] + [(.12, 10.35), (.05, 10.5), (.14, 10.65), (0, 11.2)], n, teal); [k.beam((1.86 * math.cos(TAU * i / 8), 1.86 * math.sin(TAU * i / 8), 7.6), (1.86 * math.cos(TAU * i / 8), 1.86 * math.sin(TAU * i / 8), 8.3), .5, .04, P.glass) for i in range(8)] if k.hi else None


@model('Arena_Comms', cat='street', lods=1)
def comms(k): k.box((0, 0, .19), (.66, .52, .38), gun, bevel=.03); k.face([(-.22, .265, .1), (-.22, .265, .28), (.05, .265, .28), (.05, .265, .1)], Mat(EMIT, '#5BC4B4')); k.beam((0, -.05, .38), (0, -.05, .62), .06, .06, steel); k.at(0, 0, .72, 0).__enter__(); k.lathe([(0, -.08), (.2, -.03), (.34, .06), (.36, .07), (.33, .08), (0, .0)], 14, con_l); k.beam((0, 0, 0), (0, 0, .28), .02, .02, steel)


@model('Arena_Scar', cat='street', lods=1)
def scar(k):
    s = Mat(PAINT, '#4B4238'); k.face([(1.15 * math.cos(TAU * i / 14) * (1 + .14 * math.sin(i * 3.1)), 1.1 * math.sin(TAU * i / 14) * (1 + .14 * math.cos(i * 2.3)), .012) for i in range(14)], s); k.face([(.7 * math.cos(TAU * i / 11) * (1 + .2 * math.sin(i * 2.1)), .7 * math.sin(TAU * i / 11), .018) for i in range(11)], Mat(PAINT, '#2B2622'))
    b = Mat(METAL, '#5B4A3E'); k.lathe_at(-.35, .2, 0, [(.31, 0), (.3, .3), (.33, .33), (.3, .36), (.28, .66), (.33, .7), (.29, .98), (.26, .98), (.26, .15), (0, .15)], 12, b, crease=40); k.beam((.1, -.45, .06), (1.0, .05, .1), .22, .05, tim.dark(.6)); k.beam((.0, .65, .05), (.65, .2, .2), .2, .05, tim.dark(.5)); [k.blob((x, y, .05), (r, r * .8, r * .7), st_d, 1, .2, seed=i) for i, (x, y, r) in enumerate(((.7, .6, .13), (-.8, -.3, .16), (.2, -.8, .1), (-.2, .85, .11)))]


@model('Arena_Sign', cat='sign', lods=1)
def asign(k): k.span(-1.33, 1.33, 0, .05, -.33, .33, Mat(PMETAL, '#2B353D'), bevel=.015); k.span(-1.3, 1.3, -.006, .0, -.3, -.24, yel, skip='f'); k.span(-1.3, 1.3, -.006, 0, .25, .3, yel, skip='f'); [k.span(x - .04, x + .04, .05, .09, -.2, .2, steel) for x in (-1.0, 1.0)]


@model('Arena_BombPad', cat='sign', lods=1)
def bpad(k):
    """Painted bombsite: hatched square border and a plant circle; r = 4.4."""
    r = 4.4; y = Mat(PAINT, '#D9A72E'); d = Mat(PAINT, '#33363A')
    for rz in (0, 90, 180, 270):
        with k.at(0, 0, 0, rz):
            n = 20
            for i in range(n): a, b = -r + 2 * r * i / n, -r + 2 * r * (i + 1) / n; o = .14; k.face([(a, r - .28, .012), (b, r - .28, .012), (min(r, b + o), r, .012), (min(r, a + o), r, .012)], y if i % 2 else d)
    N = 24
    for i in range(N):
        t0, t1 = TAU * i / N, TAU * (i + 1) / N; p = lambda t, q: (q * math.cos(t), q * math.sin(t), .013); k.face([p(t0, 1.55), p(t0, 1.75), p(t1, 1.75), p(t1, 1.55)], y); k.face([p(t0, 0), p(t0, 1.55), p(t1, 1.55)], d)
    for i in range(4):
        with k.at(0, 0, 0, i * 90 + 45): k.face([(-.1, 1.9, .013), (.1, 1.9, .013), (.1, 2.6, .013), (-.1, 2.6, .013)], y)


@model('Arena_Gate', cat='special', ao=2)
def agate(k):
    """Entrance gatehouse at z 0 (opening x -3.8..3.8), sign panel faces +y."""
    for s in (-1, 1):
        x = s * 4.7; k.span(x - .9, x + .9, -.9, .9, 0, 1.0, st, bevel=.06, skip='d'); k.span(x - .72, x + .72, -.72, .72, 1.0, 5.6, sand, skip='td'); [k.span(x + a * .72 - .12, x + a * .72 + .12, b * .72 - .12, b * .72 + .12, 1.0 + i * .46, 1.24 + i * .46, st_d, skip='td') for a in (-1, 1) for b in (-1, 1) for i in range(10)] if k.hi else None; k.span(x - .85, x + .85, -.85, .85, 5.6, 5.95, st, bevel=.05); k.span(x - .65, x + .65, -.65, .65, 5.95, 6.5, sand_d); k.lathe_at(x, 0, 6.5, [(1.08, 0), (0, .75)], 4, P.tile_old, start=math.pi / 4, smooth=False)
        with k.at(x, .72, 0): k.span(-.32, .32, 0, .05, 2.2, 3.5, P.dark, skip='b'); k.box((0, .16, 4.1), (.2, .26, .3), P.lamp, bevel=.02); k.box((0, .16, 4.28), (.26, .32, .05), steel)
        k.lathe_at(s * 3.4, 2.55, 0, [(.2, 0), (.2, .1), (.14, .12), (.14, .8), (.16, .82), (.16, .92), (0, .98)], 10, steel, crease=35); k.lathe_at(s * 3.4, 2.55, .5, [(.146, 0), (.146, .2)], 10, yel); a, b = sorted((s * 3.7, s * 3.95)); k.span(a, b, -.3, .3, 0, 4.4, gun, skip='d')
    k.span(-3.95, 3.95, -.32, .32, 4.3, 5.95, gun, bevel=.03); [k.span(-3.95, 3.95, -.4, .4, z, z + .14, steel) for z in (4.28, 5.85)]
    k.span(-4.1, 4.1, .4, .56, 4.42, 6.0, Mat(PMETAL, '#1F2A33'), bevel=.03); k.span(-4.0, 4.0, .56, .575, 5.86, 5.93, yel, skip='b'); k.span(-4.0, 4.0, .56, .575, 4.49, 4.56, yel, skip='b')
    k.span(-3.9, 3.9, .3, 1.7, 4.16, 4.28, steel, bevel=.02); k.span(-3.9, 3.9, 1.68, 1.74, 4.12, 4.32, yel); [k.span(x - .5, x + .5, .75, 1.05, 4.11, 4.16, P.lamp) for x in (-2.4, 2.4)]; [k.beam((x, .4, 5.7), (x, 1.6, 4.28), .04, .04, steel, caps=False) for x in (-3.4, 3.4)]
    k.face([(-4.1, -2, .045), (4.1, -2, .045), (4.1, 2.4, .045), (-4.1, 2.4, .045)], st_d); k.span(-3.55, 3.55, .17, .33, .045, .06, yel, skip='dfblr'); k.span(-2.2, 2.2, 1.45, 2.25, .045, .056, Mat(PMETAL, '#1F2A33'), skip='dfblr')
