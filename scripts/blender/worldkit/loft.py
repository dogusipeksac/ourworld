"""The real first floor of a walk-in house: stairs with a well cut through the ceiling, parquet, plastered walls whose windows look outside.
The flight (where the stairs stand) is shared with MultiStoryHouseInteriorSystem.cs, which owns the colliders and the furniture: change both."""
import contextlib, math
from wk import *

GROUND = .12      # top of the ground floor
HEAD = 2.6        # clear height upstairs
WIDTH = 1.1       # width of the flight
DRAW = True       # colliders.py turns it off: the game builds the ramp and the upper floor itself
CLOTH = ('#8FA7A0', '#B9876A', '#8B93AE')


class Flight:
    """along 'x' or 'y'; sign of the climb; start edge, centre line across and length on the floor; fy = top of the upper floor."""
    def __init__(self, along, sign, start, across, run, fy):
        self.along, self.sign, self.start, self.across, self.run, self.fy = along, sign, start, across, run, fy
        rise = fy - .09; self.open = min(1, max(0, (rise - 2.4) / rise - .45 / run))
        a, b = sorted((start + sign * run * self.open, start + sign * run)); h = WIDTH / 2 + .04
        self.well = (a, b, across - h, across + h) if along == 'x' else (across - h, across + h, a, b)

    def frame(self, k):
        rz = (0 if self.sign > 0 else 180) if self.along == 'x' else (90 if self.sign > 0 else -90)
        return k.at(*((self.start, self.across) if self.along == 'x' else (self.across, self.start)), 0, rz)

    def free_sides(self, x0, x1, y0, y1):
        """Sides of the flight (+1/-1 in its own frame) that do not lean on an outer wall."""
        lo, hi = (y0, y1) if self.along == 'x' else (x0, x1); flip = self.sign if self.along == 'x' else -self.sign
        return [s for s in (1, -1) if abs((hi if s * flip > 0 else lo) - self.across) > WIDTH / 2 + .45]


def around(k, x0, x1, y0, y1, hole, z, mat, up=True):
    """A floor or ceiling with a rectangular opening."""
    a, b, c, d = hole
    for q in ((x0, x1, y0, c), (x0, x1, d, y1), (x0, a, c, d), (b, x1, c, d)):
        if q[1] - q[0] < .01 or q[3] - q[2] < .01: continue
        p = [(q[0], q[2], z), (q[1], q[2], z), (q[1], q[3], z), (q[0], q[3], z)]; k.face(p if up else p[::-1], mat)


def ring(k, w, d, z0, z1, out, mat, cx=0, cy=0, t=.1):
    """Like K.band, but only the strip outside the wall: nothing runs through the rooms."""
    if not k.hi: return k.band(w, d, z0, z1, out, mat, cx, cy)
    a, b = w / 2 + out, d / 2 + out; i, j = w / 2 - t, d / 2 - t
    k.span(cx - a, cx + a, cy + j, cy + b, z0, z1, mat, skip=''); k.span(cx - a, cx + a, cy - b, cy - j, z0, z1, mat, skip='')
    k.span(cx - a, cx - i, cy - j, cy + j, z0, z1, mat, skip=''); k.span(cx + i, cx + a, cy - j, cy + j, z0, z1, mat, skip='')


@contextlib.contextmanager
def clear_glass(k, z0, z1):
    """Windows of this storey have no opaque pane: one looks out from inside and into the room from the street."""
    old = k.pane
    if k.hi: k.pane = lambda a, b, c, d, y, *r, **q: None if z0 < c < z1 else old(a, b, c, d, y, *r, **q)
    try: yield
    finally: k.pane = old


def curtain(k, x, z0, z1, w, mat):
    n = 5; xs = [x - w / 2 + w * i / n for i in range(n + 1)]
    for i in range(n):
        p = [(xs[i], .11 + .05 * (i % 2)), (xs[i + 1], .11 + .05 * ((i + 1) % 2))]; m = mat if i % 2 else mat.dark(.88)
        q = [(*p[1], z0), (*p[0], z0), (*p[0], z1), (*p[1], z1)]; k.face(q, m); k.face(q[::-1], m)


def loft(k, x0, x1, yb, yf, t, z1, inn, fl, wins, cloth=0, frame=None):
    """Everything one sees inside: stairs, well, floor, walls, ceiling. wins = {'f'|'b'|'l'|'r': [(u, v, w, h, style)]} in the outer facade frames."""
    if not (k.hi and DRAW): return
    fy, e = fl.fy, t + .04; xa, xb, ya, yb2 = x0 + e, x1 - e, yb + e, yf - e; cx, cy = (x0 + x1) / 2, (yb + yf) / 2; top = fy + HEAD
    wood, tread, white, cl = P.wood_l, P.wood, P.white, Mat(FABRIC, CLOTH[cloth])
    around(k, xa, xb, ya, yb2, fl.well, fy, wood)
    a, b, c, d = fl.well; lo = z1 - .1   # edge of the slab round the well
    k.face([(a, c, lo), (a, d, lo), (a, d, fy), (a, c, fy)], white); k.face([(b, d, lo), (b, c, lo), (b, c, fy), (b, d, fy)], white)
    k.face([(b, c, lo), (a, c, lo), (a, c, fy), (b, c, fy)], white); k.face([(a, d, lo), (b, d, lo), (b, d, fy), (a, d, fy)], white)
    # walls: the opening goes right through, the inner frame stands back to back with the outer one
    for s, (px, py, rz, L) in dict(f=(cx, yf - e, 180, x1 - x0 - 2 * e), b=(cx, yb + e, 0, x1 - x0 - 2 * e), l=(x0 + e, cy, -90, yf - yb - 2 * e), r=(x1 - e, cy, 90, yf - yb - 2 * e)).items():
        with k.at(px, py, 0, rz):
            q = [(-u, *r) for u, *r in wins.get(s, ())]
            k.wall(-L / 2, L / 2, fy, top, inn, [k.hole(*h[:4]) for h in q], reveal=e - .11)
            k.span(-L / 2, L / 2, 0, .02, fy, fy + .1, white, skip='bd')
            for u, v, w, h, st in q:
                full = v < fy + .3
                with clear_glass(k, fy, top): k.window(u, v, w, h, st, frame=frame, recess=e - .09, sill=False if full else P.white)
                rod = min(v + h + .1, top - .06); k.beam((u - w / 2 - .32, .14, rod), (u + w / 2 + .32, .14, rod), .025, .025, P.wood_d)
                for sx in (-1, 1): curtain(k, u + sx * (w / 2 + .1), fy + .04 if full else v - .22, rod, .36, cl)
    k.face([(xa, yb2, top), (xb, yb2, top), (xb, ya, top), (xa, ya, top)], inn)
    for q in ((cx - (xb - xa) * .25, cy), (cx + (xb - xa) * .25, cy)): k.cyl((*q, top - .02), (*q, top - .1), .06, .2, 12, P.lamp)
    # stairs
    R, n = fl.run, 16; h = fy - GROUND; hw = WIDTH / 2; free = fl.free_sides(x0, x1, yb, yf); z = lambda x: GROUND + h * x / R
    with fl.frame(k):
        for i in range(n):
            p0, p1 = R * i / n, R * (i + 1) / n; zt = GROUND + h * (i + .5) / n; zp = GROUND + h * max(0, i - .5) / n if i else GROUND
            k.span(p0 - .025, p1 + .01, -hw + .03, hw - .03, zt - .04, zt, tread, bevel=.008); k.span(p0, p0 + .018, -hw + .04, hw - .04, zp, zt - .04, white, skip='td')
        for s in (1, -1): k.beam((.02, s * (hw - .02), z(0) + .02), (R, s * (hw - .02), fy - .08), .04, .26, white)
        rail = .92
        def post(x, y, a, b): k.span(x - .045, x + .045, y - .045, y + .045, a, b, P.wood_d); k.span(x - .06, x + .06, y - .06, y + .06, b, b + .04, P.wood_d)
        for s in free:
            y = s * (hw - .02); post(.06, y, GROUND, GROUND + 1.02)
            k.beam((.06, y, z(.06) + rail), (R, y, fy + rail), .06, .05, P.wood_d)
            for i in range(1, 2 * n):
                x = R * i / (2 * n); k.span(x - .013, x + .013, y - .013, y + .013, z(x) + .06, z(x) + rail, white, skip='td')
        # balustrade round the well: open only where one arrives
        o = R * fl.open; g = hw + .08
        def guard(p, q):
            L = math.dist(p, q); k.beam((*p, fy + .95), (*q, fy + .95), .06, .05, P.wood_d); k.beam((*p, fy + .07), (*q, fy + .07), .05, .04, white)
            m = max(2, int(L / .13))
            for i in range(1, m): x, y = p[0] + (q[0] - p[0]) * i / m, p[1] + (q[1] - p[1]) * i / m; k.span(x - .013, x + .013, y - .013, y + .013, fy + .07, fy + .94, white, skip='td')
        ends = [(s if s in free else s * (hw + .02) / g) * g for s in (-1, 1)]
        guard((o - .06, ends[0]), (o - .06, ends[1])); [post(o - .06, y, fy, fy + 1.0) for y in ends]
        for s in free: guard((o - .06, s * g), (R, s * g)); post(R, s * g, fy, fy + 1.0)
