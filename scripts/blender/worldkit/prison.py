"""Prison compound. x / y equal local x / z of PrisonSystem's compound root."""
import math
from wk import *
from farm import deck_d
TAU = math.tau
con = Mat(CONCRETE, '#A7A69E'); cd = Mat(CONCRETE, '#7F807B'); steel = Mat(PMETAL, '#3A4248'); blue = Mat(PMETAL, '#2C5170'); wire = Mat(METAL, '#A9AFB2'); bar = Mat(PMETAL, '#2E3438')


def wire_run(k, a, b, inx, iny, step=3.6):
    """Bent brackets and three strands leaning to the yard."""
    L = math.dist(a, b); n = max(1, round(L / step))
    at = lambda t, o, z: (a[0] + (b[0] - a[0]) * t + inx * o, a[1] + (b[1] - a[1]) * t + iny * o, z)
    for i in range(n + 1): k.beam(at(i / n, 0, 4.3), at(i / n, .42, 4.92), .05, .05, steel)
    for o, z in ((.1, 4.46), (.26, 4.69), (.41, 4.9)): k.beam(at(0, o, z), at(1, o, z), .022, .022, wire, caps=False)


@model('Prison_Walls', cat='special', ao=.7)
def walls(k):
    """Panel walls between piers, coping, wire, gate with slatted leaves; gate opening on +x, z -3.5..3.5."""
    def run(a, b, ax, inner):   # ax: 0 along x at y=c, 1 along y at x=c
        c = inner[0]; s = inner[1]; n = max(1, round((b - a) / 4.0)); st = (b - a) / n
        box = (lambda u0, u1, o0, o1, z0, z1, m, **q: k.span(u0, u1, *sorted((c + s * o0, c + s * o1)), z0, z1, m, **q)) if ax == 0 else (lambda u0, u1, o0, o1, z0, z1, m, **q: k.span(*sorted((c + s * o0, c + s * o1)), u0, u1, z0, z1, m, **q))
        for i in range(n):
            u = a + i * st
            for j, (z0, z1) in enumerate(((.45, 2.28), (2.32, 4.15))): box(u + .02, u + st - .02, -.18, .18, z0, z1, con.dark(.94 + .06 * ((i * 3 + j * 2) % 3) / 2), skip='d')
        box(a, b, -.12, .12, .4, 4.15, cd.dark(.7), skip='td'); box(a, b, -.3, .3, 0, .45, cd, skip='d'); box(a, b, -.33, .33, 4.15, 4.32, cd, bevel=.03)
        for i in range(n + 1): u = a + i * st; box(max(a, u - .24), min(b, u + .24), -.27, .3, .45, 4.15, cd, skip='td')
    run(-14.2, 14.2, 0, (13.0, -1)); run(-14.2, 14.2, 0, (-13.0, 1)); run(-13.0, 13.0, 1, (-14.0, 1)); run(3.75, 13.0, 1, (14.0, -1)); run(-13.0, -3.75, 1, (14.0, -1))
    wire_run(k, (-12, 13), (12, 13), 0, -1); wire_run(k, (-12, -13), (12, -13), 0, 1); wire_run(k, (-14, -11.5), (-14, 11.5), 1, 0); wire_run(k, (14, 4.6), (14, 11.5), -1, 0); wire_run(k, (14, -11.5), (14, -4.6), -1, 0)
    for s in (-1, 1): k.span(13.5, 14.5, s * 4 - .5, s * 4 + .5, 0, 5.0, con, bevel=.05, skip='d'); k.span(13.42, 14.58, s * 4 - .58, s * 4 + .58, 5.0, 5.18, cd, bevel=.03); k.span(13.44, 14.56, s * 4 - .56, s * 4 + .56, 0, .6, cd, skip='d'); k.box((14.53, s * 4, 2.6), (.1, .3, .42), P.lamp)
    k.span(13.6, 14.42, -3.6, 3.6, 3.78, 4.92, con, bevel=.03); k.span(13.55, 14.5, -3.6, 3.6, 4.92, 5.04, cd); k.span(14.42, 14.5, -3.3, 3.3, 3.95, 4.8, blue, bevel=.02)
    for s in (-1, 1):
        a, b = sorted((s * .04, s * 3.46)); [k.span(13.93, 14.07, a, b, z, z + .13, steel) for z in (.18, 1.8, 3.5)]; [k.span(13.92, 14.08, y - .06, y + .06, .1, 3.68, steel) for y in (a + .06, b - .06)]
        n = 11 if k.hi else 7; [k.beam((14, a + (b - a) * (i + .5) / n, .3), (14, a + (b - a) * (i + .5) / n, 3.55), .07, .07, bar, caps=False) for i in range(n)]; k.span(13.96, 14.04, a + .1, b - .1, .3, 1.8, steel.dark(1.2))
    k.box((14.1, -.25, 1.95), (.12, .3, .3), P.yellow, bevel=.02); k.cyl((14.05, 0, 5.04), (14.05, 0, 5.12), .16, .16, 10, P.dark); k.lathe_at(14.05, 0, 5.12, [(.12, 0), (.12, .16), (.07, .24), (0, .26)], 10, Mat(EMIT, '#E0402E'))


@model('Prison_Tower', cat='special', ao=2.4)
def tower(k):
    k.span(-1.3, 1.3, -1.3, 1.3, 0, .9, cd, bevel=.08, skip='d')
    k.prism([(-1.0, -.72), (-.72, -1.0), (.72, -1.0), (1.0, -.72), (1.0, .72), (.72, 1.0), (-.72, 1.0), (-1.0, .72)], .9, 6.1, con); [k.span(-1.03, 1.03, -.7, .7, z, z + .06, cd, skip='td') for z in (2.6, 4.35)]; [k.span(-.7, .7, -1.03, 1.03, z, z + .06, cd, skip='td') for z in (2.6, 4.35)]
    for s in 'fblr':
        with k.side(s, 2.0, 2.0)[0]: k.span(-.16, .16, 0, .03, 3.2, 3.95, P.dark, skip='b'); k.beam((-.7, .02, 5.35), (-.7, .6, 6.1), .16, .16, cd); k.beam((.7, .02, 5.35), (.7, .6, 6.1), .16, .16, cd)
    k.span(-1.65, 1.65, -1.65, 1.65, 6.1, 6.34, cd, bevel=.04)
    k.rail_run([(-1.58, -1.58), (1.58, -1.58), (1.58, 1.58), (-1.58, 1.58), (-1.58, -1.58)], 6.34, .95, steel)
    for s in 'fblr':
        with k.side(s, 2.2, 2.2)[0]:
            k.wall(-1.1, 1.1, 6.34, 8.05, blue, [k.hole(0, 7.2, 1.85, .72)]); k.window(0, 7.2, 1.85, .72, 'pvc3', frame=steel)
    k.span(-1.55, 1.55, -1.55, 1.55, 8.05, 8.2, steel, bevel=.03); k.lathe([(2.1, 8.2), (.35, 8.75), (0, 8.75)], 4, blue, start=math.pi / 4, smooth=False); k.beam((0, 0, 8.7), (0, 0, 9.7), .05, .05, steel)
    with k.at(0, 1.35, 8.35): k.cyl((0, 0, 0), (0, .3, -.08), .16, .22, 10, steel); k.cyl((0, .3, -.08), (0, .31, -.082), .2, .2, 10, P.lamp)


@model('Prison_CellBlock', cat='special', ao=2.4)
def cell(k):
    """A block, centre (-8.9, 0); open barred front at x -5.05, door gap |z| < 1.15 left for the sliding door."""
    x0, x1, y0, y1 = -12.88, -5.0, -4.38, 4.38; pl = Mat(PLASTER, '#CFCBBB'); low = Mat(PAINT, '#7E9489'); cx = (x0 + x1) / 2
    k.span(x0 + .1, x1 + .1, y0 + .1, y1 - .1, 0, .14, P.concrete, skip='d')
    for c, rz, L, inner in (((cx, y1), 0, x1 - x0, 0), ((cx, y0), 180, x1 - x0, 0), ((x0, 0), 90, y1 - y0, 1)):
        with k.at(c[0], c[1], 0, rz):
            w = [(0, 2.2, 1.7, .72, 'pvc3')] if inner else [(-1.8, 2.3, 1.1, .55, 'pvc2'), (1.8, 2.3, 1.1, .55, 'pvc2')]
            k.wall(-L / 2, L / 2, 0, 3.5, pl, [k.hole(*q[:4]) for q in w]); [k.window(*q, frame=steel) for q in w]; k.span(-L / 2 - .04, L / 2 + .04, 0, .07, 0, .55, cd, skip='bd')
            for u, v, ww, hh, _ in w: [k.beam((u - ww / 2 + ww * (i + .5) / 5, .05, v - .03), (u - ww / 2 + ww * (i + .5) / 5, .05, v + hh + .03), .035, .035, bar, caps=False) for i in range(5)]
            with k.at(0, -.35, 0, 180): H = L / 2 - .35; k.wall(-H, H, .14, 3.43, pl, [k.hole(-q[0], *q[1:4]) for q in w], reveal=.12); k.span(-H, H, 0, .015, .14, 1.35, low, skip='bd'); k.span(-H, H, 0, .02, 1.35, 1.4, cd, skip='bd'); [k.window(-q[0], *q[1:], frame=steel) for q in w]
    for s in (-1, 1): k.span(x1 - .1, x1 + .02, s * 4.2 - .18, s * 4.2 + .18, 0, 3.5, cd, skip='td')
    k.face([(x0, y0, 3.43), (x0, y1, 3.43), (x1, y1, 3.43), (x1, y0, 3.43)], Mat(PLASTER, '#D9D6CB')); k.span(x0 - .3, x1 + .3, y0 - .3, y1 + .3, 3.43, 3.77, cd, bevel=.04); k.span(x0 - .34, x1 + .34, y0 - .34, y1 + .34, 3.77, 3.92, blue, bevel=.03); k.span(-11.2, -9.8, -.9, .5, 3.92, 4.6, P.galv, bevel=.05); k.tube([(-8, 2, 3.9), (-8, 2, 4.7)], .12, 8, P.galv)
    k.span(-5.0, -3.0, -4.5, 4.5, 3.34, 3.46, steel, bevel=.02); [k.beam((-4.98, y, 2.65), (-3.3, y, 3.32), .08, .08, steel) for y in (-4, -1.45, 1.45, 4)]
    k.span(-5.15, -4.95, -4.2, 4.2, 3.2, 3.42, steel)
    for s in (-1, 1): [k.span(-5.12, -4.98, *sorted((s * 1.2, s * 4.1)), z, z + .1, steel) for z in (.14, 1.62)]; [k.beam((-5.05, s * (1.24 + i * .286), .16), (-5.05, s * (1.24 + i * .286), 3.22), .06, .06, bar, caps=False) for i in range(11)]
    k.span(-9.3, -8.3, -.17, .17, 3.34, 3.42, P.lamp)
    # bunk, steel sink and toilet, desk, stool, shelf
    g = Mat(PMETAL, '#5E7480'); mt = Mat(FABRIC, '#D8D3C4'); bl = Mat(FABRIC, '#53697A')
    for z in (.42, 1.65): k.span(-12.25, -10.15, 2.35, 3.37, z - .05, z + .04, g); k.span(-12.2, -10.2, 2.4, 3.32, z + .04, z + .2, mt, bevel=.04); k.span(-12.12, -11.72, 2.5, 3.2, z + .2, z + .3, P.white, bevel=.045); k.span(-11.5, -10.18, 2.38, 3.34, z + .06, z + .235, bl, bevel=.03)
    [k.span(x - .035, x + .035, y - .035, y + .035, .14, 2.1, g, skip='d') for x in (-12.22, -10.18) for y in (2.38, 3.34)]; [k.beam((-10.14, y, .2), (-10.14, y, 1.9), .03, .03, g) for y in (2.45, 2.8)]; [k.beam((-10.14, 2.45, .55 + i * .3), (-10.14, 2.8, .55 + i * .3), .03, .03, g) for i in range(4)]
    k.lathe_at(-11.95, -2.95, .14, [(.16, 0), (.18, .2), (.27, .38), (.27, .42), (.2, .42), (.12, .25), (0, .22)], 12, P.chrome); k.span(-12.5, -12.2, -3.2, -2.7, .14, 1.05, P.chrome, bevel=.03); k.span(-12.5, -11.9, -2.2, -1.6, .76, .98, P.chrome, bevel=.03); k.span(-12.42, -11.98, -2.12, -1.68, .981, .985, P.dark, skip='dfblr'); k.span(-12.5, -12.2, -2.0, -1.8, .14, .76, P.chrome); k.span(-12.5, -12.47, -2.12, -1.68, 1.28, 1.8, Mat(METAL, '#C9D2D6'))
    k.span(-8.35, -6.85, -3.95, -3.2, .76, .82, P.wood_l, bevel=.01); [k.span(x - .03, x + .03, -3.9, -3.25, .14, .76, g) for x in (-8.25, -6.95)]; k.lathe_at(-7.6, -2.75, .14, [(.2, 0), (.05, .04), (.05, .36), (.21, .38), (.21, .43), (0, .43)], 10, g); k.span(-8.25, -6.95, -4.02, -3.76, 1.7, 1.75, P.wood_l)
    for i in range(6): k.span(-8.1 + i * .09, -8.03 + i * .09, -3.98, -3.8, 1.75, 1.95 + .03 * (i % 3), Mat(PAINT, ('#8C3A32', '#35607A', '#C79C4A')[i % 3]))
    k.box((-7.3, -3.55, .84), (.3, .22, .03), P.white); k.lathe_at(-7.9, -3.6, .82, [(.04, 0), (.04, .1), (.03, .1), (0, .02)], 8, blue)


@model('Prison_CellDoor', cat='special', lods=1)
def cdoor(k):
    [k.span(-.06, .06, -1.15, 1.15, z, z + .11, steel) for z in (.16, 1.5, 3.12)]; [k.span(-.055, .055, y - .05, y + .05, .16, 3.2, steel) for y in (-1.1, 1.1)]; [k.beam((0, y * .22, .2), (0, y * .22, 3.15), .055, .055, bar, caps=False) for y in range(-4, 5)]; k.box((.03, -.95, 1.35), (.18, .26, .36), P.yellow, bevel=.02); k.box((.13, -.95, 1.38), (.02, .06, .1), P.dark); [k.cyl((-.03, y, 3.27), (.03, y, 3.27), .07, .07, 8, P.dark) for y in (-.8, .8)]


@model('Prison_Yard', cat='special', lods=1, ao=2)
def yard(k):
    """Slab, driveway, walkway, court with hoop, pull-up bars and fountain."""
    g = Mat(CONCRETE, '#8B8B85'); a = Mat(CONCRETE, '#54575A')
    k.span(-14.2, 14.2, -13.2, 13.2, -.02, .1, a, skip='dfblr', top=a)
    for x in range(-12, 14, 4): k.span(x - .025, x + .025, -12.7, 12.7, .1, .104, cd, skip='dfblr')
    for y in range(-8, 12, 4): k.span(-13.7, 13.7, y - .025, y + .025, .1, .104, cd, skip='dfblr')
    k.span(13.2, 49, -3.6, 3.6, -.02, .055, a, skip='d'); [k.span(13.6, 49, s * 3.7 - .1, s * 3.7 + .1, 0, .14, P.slab, skip='d') for s in (-1, 1)]; [k.span(16 + i * 4, 18 + i * 4, -.07, .07, .055, .06, P.white, skip='dfblr') for i in range(8)]
    k.span(-5.0, -2.0, -6.3, 6.3, .1, .13, g, skip='d'); [k.span(-2.05, -1.95, -6.3 + i * 1.8, -5.4 + i * 1.8, .1, .134, P.yellow, skip='d') for i in range(7)]
    c = Mat(PAINT, '#4E6F63'); w = P.white; k.span(2.2, 11.4, 2.1, 10.3, .1, .112, c, skip='dfblr'); ln = lambda x0, x1, y0, y1: k.span(x0, x1, y0, y1, .112, .117, w, skip='dfblr'); ln(2.3, 11.3, 2.2, 2.27); ln(2.3, 11.3, 10.13, 10.2); ln(2.3, 2.37, 2.2, 10.2); ln(11.23, 11.3, 2.2, 10.2); ln(7.2, 11.3, 5.0, 5.07); ln(7.2, 11.3, 7.33, 7.4); ln(7.2, 7.27, 5.0, 7.4)
    for i in range(12):
        t0, t1 = [math.pi / 2 + math.pi * j / 12 for j in (i, i + 1)]; p = lambda t, r: (7.2 + r * math.cos(t), 6.2 + r * math.sin(t), .115); k.face([p(t0, 1.17), p(t0, 1.24), p(t1, 1.24), p(t1, 1.17)], w)
    k.span(11.15, 11.65, 5.95, 6.45, .1, .22, P.concrete, bevel=.03); k.cyl((11.4, 6.2, .2), (11.4, 6.2, 2.9), .09, .08, 10, steel); k.beam((11.4, 6.2, 2.85), (11.02, 6.2, 3.1), .1, .1, steel); k.span(10.95, 11.02, 5.35, 7.05, 2.6, 3.72, P.white, bevel=.01); [k.span(10.94, 10.95, y0, y1, z0, z1, P.red, skip='r') for y0, y1, z0, z1 in ((5.9, 6.5, 2.78, 2.83), (5.9, 6.5, 3.2, 3.25), (5.9, 5.95, 2.8, 3.22), (6.45, 6.5, 2.8, 3.22))]
    k.tube([(10.62 + .24 * math.cos(TAU * i / 10), 6.2 + .24 * math.sin(TAU * i / 10), 2.8) for i in range(11)], .018, 5, P.red); [k.beam((10.62 + .24 * math.cos(t), 6.2 + .24 * math.sin(t), 2.79), (10.62 + .13 * math.cos(t + .5), 6.2 + .13 * math.sin(t + .5), 2.4), .012, .012, w, caps=False) for t in [TAU * i / 10 for i in range(10)]]; k.box((10.9, 6.2, 2.8), (.14, .14, .05), P.red)
    [k.cyl((x, -7.8, .1), (x, -7.8, h), .055, .055, 8, blue) for x, h in ((-1.4, 2.5), (.8, 2.5), (2.6, 1.5))]; k.cyl((-1.45, -7.8, 2.42), (.85, -7.8, 2.42), .025, .025, 6, P.chrome); k.cyl((.8, -7.8, 1.4), (2.6, -7.8, 1.4), .025, .025, 6, P.chrome); [k.lathe_at(x, -7.8, .1, [(.16, 0), (.12, .05), (.06, .06)], 8, P.concrete) for x in (-1.4, .8, 2.6)]
    k.span(-1.7, -.7, 8.45, 9.15, .1, .9, P.stone, bevel=.05); k.span(-1.76, -.64, 8.36, 9.24, .9, 1.0, P.slab, bevel=.03); k.lathe_at(-1.2, 8.72, 1.0, [(.26, 0), (.26, .03), (.2, .03), (.05, .005), (0, .005)], 12, P.chrome); k.tube([(-1.2, 9.05, 1.0), (-1.2, 9.05, 1.22), (-1.2, 8.88, 1.2)], .025, 6, P.chrome)


@model('Prison_Trash', cat='special', lods=1)
def trash(k):
    b = Mat(RUBBER, '#2B3036'); [(k.blob((x, y, .2 * s), (.26 * s, .24 * s, .23 * s), b, 1, .14, seed=i), k.lathe_at(x, y, .38 * s, [(.05, 0), (.03, .05), (.08, .12)], 6, b)) for i, (x, y, s) in enumerate(((-.27, .1, 1.05), (.28, -.15, .85)))]; k.box((.05, .38, .07), (.46, .3, .12), Mat(PAINT, '#B98F5F'), bevel=.01); k.cyl((.42, .3, .05), (.5, .42, .05), .035, .035, 7, P.blue); k.cyl((-.5, -.25, .03), (-.38, -.3, .03), .03, .03, 7, P.red); k.span(-.1, .2, -.5, -.3, 0, .012, P.white)


@model('Prison_Grime', cat='special', lods=1)
def grime(k):
    """Painted scrawl on the yard wall (face at y -1.13) with bucket and brush."""
    [k.face([(x + r * math.cos(TAU * i / 9) * (1 + .3 * math.sin(i * 2.3 + x)), -1.2, z + r * .6 * math.sin(TAU * i / 9) * (1 + .3 * math.cos(i * 1.7))) for i in range(9)], Mat(PAINT, c)) for x, z, r, c in ((-.45, 1.3, .7, '#5E564A'), (.5, 1.05, .55, '#6B6354'))]; [k.beam((x0, -1.19, z0), (x1, -1.19, z1), .02, .07, Mat(PAINT, '#A8342A')) for x0, z0, x1, z1 in ((-.8, 1.0, -.6, 1.6), (-.6, 1.6, -.35, 1.0), (-.1, 1.6, -.1, 1.0), (-.1, 1.0, .25, 1.0), (.45, 1.0, .75, 1.55), (.75, 1.0, .45, 1.55))]
    k.lathe_at(.45, -.35, 0, [(.13, 0), (.18, .34), (.16, .34), (.12, .05), (0, .05)], 10, blue); k.lathe_at(.45, -.35, .27, [(.155, 0), (0, 0)], 10, Mat(WINDOW, '#7FA7B5')); k.tube([(.28, -.35, .33), (.45, -.35, .52), (.62, -.35, .33)], .01, 4, P.galv); k.beam((.1, -.5, .02), (-.35, -1.0, 1.15), .035, .035, P.wood_l); k.box((.1, -.5, .05), (.3, .1, .07), P.wood)
