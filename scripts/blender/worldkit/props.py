"""Street furniture, boats, tram, walk-in shop building and shop fittings. x / y equal the local x / z of the C# code; fronts face +y."""
import math
from wk import *
from buildings import PV, PC
from landmarks import ring, arch_win, truss, TAU, lead, deck, deck_d, red, white
teal = Mat(PMETAL, '#2B8583'); navy = Mat(PMETAL, '#1F3F63'); cream = PC('#E9E1CE'); goods = ('#C9782C', '#B8412F', '#D9B348', '#6E8B4A', '#4F86A6', '#D9A0A0', '#7A5C94', '#E6DFD0')


@model('Prop_Bench', cat='street', lods=3)
def bench(k):
    if k.far:
        k.box((0, .02, .45), (1.85, .46, .06), deck)
        k.box((0, -.25, .74), (1.85, .05, .34), deck)
        [k.span(x - .04, x + .04, -.22, .20, 0, .43, P.iron, skip='td') for x in (-.72, .72)]
        return
    for x in (-.72, .72):
        k.beam((x, .2, 0), (x, .16, .43), .05, .07, P.iron); k.beam((x, -.24, 0), (x, -.17, .43), .05, .07, P.iron); k.beam((x, -.2, .41), (x, .24, .41), .05, .05, P.iron); k.beam((x, -.2, .42), (x, -.32, .9), .05, .05, P.iron)
        if k.hi:
            k.span(x - .055, x + .055, .14, .26, 0, .028, P.iron, skip='d'); k.span(x - .055, x + .055, -.29, -.18, 0, .028, P.iron, skip='d')
        k.tube([(x, .22, .42), (x, .23, .62), (x, -.02, .66), (x, -.24, .62)], .022, 5 if k.hi else 3, P.iron)
    n = 4 if k.hi else 1
    for i in range(n): d = .46 / n; k.box((0, -.17 + d * (i + .5), .455), (1.85, d - .02, .045), deck if i % 2 else deck.dark(1.08))
    for i in range(3 if k.hi else 1): z = .58 + i * .13 if k.hi else .72; k.beam((-.92, -.215 - i * .036, z), (.92, -.215 - i * .036, z), .035, .1 if k.hi else .34, deck)


@model('Prop_QuayLamp', cat='street', lods=3)
def qlamp(k):
    if k.far:
        k.cyl((0, 0, 0), (0, 0, 3.95), .12, .05, 5, P.iron, caps='')
        k.beam((-.55, 0, 3.84), (.55, 0, 3.84), .05, .05, P.iron, caps=False)
        for x, z in ((-.55, 3.9), (.55, 3.9), (0, 4.0)): k.box((x, 0, z + .2), (.24, .24, .36), Mat(EMIT, '#FFE1A6'))
        return
    k.lathe([(.26, 0), (.26, .12), (.18, .2), (.15, .62), (.19, .68), (.1, .8), (.065, 3.6), (.1, 3.66), (.05, 3.74), (.05, 3.95)], 8 if k.hi else 6, P.iron)
    if k.hi: k.lathe([(.11, 2.2), (.11, 2.28)], 8, P.gold)
    k.tube([(-.55, 0, 3.86), (-.3, 0, 3.72), (0, 0, 3.8), (.3, 0, 3.72), (.55, 0, 3.86)], .028, 5, P.iron)
    for x, z in ((-.55, 3.9), (.55, 3.9), (0, 4.0)): k.lathe_at(x, 0, z, [(.05, 0), (.13, .06), (.18, .38)], 6, Mat(EMIT, '#FFE1A6'), smooth=False); k.lathe_at(x, 0, z + .37, [(.21, 0), (.1, .12), (.03, .16), (0, .26)], 6, P.iron, smooth=False)


@model('Prop_Bollard', cat='street', lods=3)
def bol(k):
    if k.far:
        k.lathe([(.20, 0), (.18, .44), (0, .48)], 5, P.iron)
        return
    k.lathe([(.24, 0), (.24, .06), (.17, .1), (.15, .26), (.25, .34), (.24, .42), (.12, .47), (0, .48)], 10 if k.hi else 6, P.iron)
    if k.hi:
        k.lathe([(.256, .345), (.256, .385)], 10, Mat(EMIT, '#F2C96B'))


@model('Prop_Kiosk', cat='street', lods=3)
def kiosk(k):
    """Vendor cart / info stand 1.5 x 0.9 m with canopy (tint slot 2)."""
    b = Mat(PMETAL, '#2B8583', 2)
    if k.far:
        k.span(-.74, .74, -.42, .42, .16, 1.05, b)
        for s in (1, -1): q = [(.92, .66 * s, 2.08), (-.92, .66 * s, 2.08), (-.92, 0, 2.42), (.92, 0, 2.42)]; k.face(q if s > 0 else q[::-1], Mat(FABRIC, '#2B8583', 2))
        return
    k.span(-.7, .7, -.38, .38, .22, .98, b, bevel=.03); k.span(-.78, .78, -.46, .5, .98, 1.05, P.wood_l, bevel=.02)
    for s in (1, -1):
        for i in range(3 if k.hi else 0): x = -.44 + i * .44; k.face([(x + .18 * s, .385 * s, .34), (x - .18 * s, .385 * s, .34), (x - .18 * s, .385 * s, .86), (x + .18 * s, .385 * s, .86)], P.white)
    for x in (-.52, .52):
        k.cyl((x, -.43, .2), (x, -.37, .2), .2, .2, 10 if k.hi else 6, P.dark); k.cyl((x, .37, .2), (x, .43, .2), .2, .2, 10 if k.hi else 6, P.dark)
    for x in (-.68, .68):
        for y in (-.36, .36): k.beam((x, y, 1.05), (x, y, 2.12), .04, .04, P.white, caps=False)
    n = 6 if k.hi else 4; W = .92; D = .66
    for i in range(n):
        x0, x1 = -W + 2 * W * i / n, -W + 2 * W * (i + 1) / n; m = Mat(FABRIC, '#2B8583', 2) if i % 2 else Mat(FABRIC, '#EFE8D8')
        for s in (1, -1): q = [(x1, D * s, 2.08), (x0, D * s, 2.08), (x0, 0, 2.42), (x1, 0, 2.42)]; q = q if s > 0 else q[::-1]; k.face(q, m); k.face(q[::-1], m.dark(.6)); v = [(x1, D * s, 1.92), (x0, D * s, 1.92), (x0, D * s, 2.08), (x1, D * s, 2.08)]; v = v if s > 0 else v[::-1]; k.face(v, m); k.face(v[::-1], m.dark(.7))
    if k.hi:
        k.lathe_at(-.42, .05, 1.05, [(.13, 0), (.15, .2), (.1, .3), (.03, .32), (.03, .37), (0, .38)], 8, P.chrome); [k.lathe_at(-.1 + i * .13, .2, 1.05, [(.04, 0), (.05, .1), (0, .1)], 6, P.white) for i in range(3)]; k.box((.45, 0, 1.17), (.34, .4, .22), Mat(PAINT, '#C98A4B'), bevel=.04)


@model('Prop_ATM', cat='street', lods=3)
def atm(k):
    """360-degree detailed modern Istanbul bank ATM kiosk (1.0 x 0.85 x 2.15 m, screen faces +y).
    Also drives WorldKit Istanbul_ATM via fittings.py."""
    b = navy
    b_hi = Mat(PMETAL, '#275382')
    canopy = Mat(PMETAL, '#1D7E84')
    cyan_scr = Mat(EMIT, '#58D6CE')
    sign_glow = Mat(EMIT, '#3490D6')
    grn_led = Mat(EMIT, '#56DC7E')
    if k.far:
        k.span(-.48, .48, -.38, .34, 0, 1.72, b, skip='d')
        k.span(-.52, .52, -.40, .52, 1.72, 2.14, canopy)
        k.face([(.34, .345, 1.18), (-.34, .345, 1.18), (-.34, .345, 1.58), (.34, .345, 1.58)], cyan_scr)
        return
    # Heavy charcoal base plinth + main bevelled bank kiosk chassis
    k.span(-.50, .50, -.40, .42, 0, .14, P.dark, bevel=.015, skip='d')
    k.span(-.46, .46, -.37, .30, .14, 1.74, b, bevel=.032, skip='d')
    # Wrap-around teal accent collar band & overhanging illuminated bank canopy hood (reads cleanly from all 4 sides!)
    k.span(-.485, .485, -.385, .36, 1.66, 1.74, canopy, bevel=.012)
    k.span(-.52, .52, -.40, .52, 1.74, 2.14, b_hi, bevel=.028)
    k.span(-.53, .53, -.41, .53, 2.08, 2.15, canopy, bevel=.012)
    # Illuminated front ATM header lightbox + 3D lettering + side canopy accent light strips
    k.span(-.46, .46, .48, .535, 1.79, 2.05, sign_glow, bevel=.015)
    if k.hi:
        k.lettering(0, 1.92, .68, .22, .540, P.white, 'ATM')
    for sx in (-1, 1):
        # Side illuminated canopy bars + brushed chrome vertical corner trim strips (no blank blue sides!)
        k.span(*sorted((sx * .505, sx * .530)), -.28, .44, 1.84, 2.00, canopy, bevel=.006)
        k.span(*sorted((sx * .452, sx * .472)), -.28, .22, .20, 1.62, b_hi, bevel=.008)
        k.span(*sorted((sx * .460, sx * .476)), -.22, .16, 1.38, 1.46, canopy)
        for ys in (-.34, .26):
            k.span(*sorted((sx * .448, sx * .470)), ys - .025, ys + .025, .14, 1.66, P.galv)
    # Rear technician maintenance door, brushed steel frame, lock & cooling louvers (no blank back box!)
    k.span(-.34, .34, -.382, -.366, .22, 1.30, b.dark(.84), bevel=.008)
    k.span(-.36, .36, -.376, -.366, .20, 1.32, P.galv)
    k.span(.22, .28, -.390, -.376, .74, .88, P.chrome, bevel=.004)
    for i in range(4 if k.hi else 2):
        zl = 1.40 + i * .055
        k.span(-.32, .32, -.384, -.368, zl, zl + .024, P.dark)

    # Front architectural privacy side wings flanking the interactive console (+Y face)
    for sx in (-1, 1):
        k.span(sx * .42 - .042, sx * .42 + .042, .30, .44, .14, 1.66, b_hi, bevel=.012)
        k.span(sx * .42 - .024, sx * .42 + .024, .42, .455, .94, 1.62, canopy, bevel=.006)

    # Brushed stainless fascia surround + recessed screen bezel + glowing bank display
    k.span(-.38, .38, .29, .325, .88, 1.64, P.galv, bevel=.010)
    k.span(-.34, .08, .315, .342, 1.16, 1.58, P.dark, bevel=.008)
    k.face([(.05, .345, 1.20), (-.31, .345, 1.20), (-.31, .345, 1.54), (.05, .345, 1.54)], cyan_scr)
    if k.hi:
        # Screen UI header bar + 4+4 flanking stainless function keys
        k.face([(.05, .348, 1.48), (-.31, .348, 1.48), (-.31, .348, 1.54), (.05, .348, 1.54)], b_hi)
        for j in range(4):
            zb = 1.24 + j * .068
            for xb in (-.335, .075):
                k.box((xb, .346, zb), (.028, .016, .030), P.chrome)

    # Right column on fascia: green glowing contactless/card slot + receipt printer slot
    k.span(.13, .34, .32, .358, 1.40, 1.47, grn_led, bevel=.006)
    k.span(.16, .31, .350, .368, 1.425, 1.445, P.dark)
    k.span(.13, .34, .32, .352, 1.24, 1.34, P.chrome, bevel=.005)
    k.span(.16, .31, .346, .360, 1.28, 1.30, P.dark)
    # Mini overhead security camera dome under canopy + warm downlight bar
    k.beam((-.38, .44, 1.73), (.38, .44, 1.73), .05, .025, P.lamp)
    if k.hi:
        k.lathe_at(0, .35, 1.62, [(.045, 0), (.042, -.025), (.028, -.042), (0, -.048)], 10, P.dark)

    # Sloped stainless PIN keypad shelf + sculpted keypad + lower cash dispenser bay
    k.span(-.37, .37, .30, .52, .86, .92, P.chrome, bevel=.012)
    k.face([(.36, .52, .92), (-.36, .52, .92), (-.36, .32, 1.12), (.36, .32, 1.12)], P.galv)
    if k.hi:
        # 3x4 PIN keypad + colored Cancel/Clear/Enter keys
        for i in range(3):
            for j in range(4):
                k.box((-.22 + i * .062, .475 - j * .036, .955 + j * .036), (.042, .026, .016), P.dark)
        for j, cm in enumerate((P.red, P.yellow, grn_led)):
            k.box((.01, .465 - j * .042, .965 + j * .042), (.052, .028, .018), cm)
    # Cash dispenser recessed pocket + lower front cabinet service panel
    k.span(-.34, .34, .30, .335, .64, .79, P.dark, bevel=.008)
    k.span(-.24, .24, .325, .365, .69, .74, P.chrome, bevel=.005)
    k.span(-.34, .34, .30, .318, .22, .58, b.dark(.86), bevel=.006)


@model('Prop_SimitCart', cat='street', lods=3)
def simit(k):
    r = Mat(PMETAL, '#A8342A')
    if k.far:
        k.span(-.72, .72, -.42, .42, .50, 1.02, r)
        k.span(-.68, .68, -.36, .36, 1.02, 1.72, Mat(PAINT, '#C9843C'))
        for s in (1, -1): q = [(.86, .58 * s, 1.74), (-.86, .58 * s, 1.74), (-.86, 0, 2.06), (.86, 0, 2.06)]; k.face(q if s > 0 else q[::-1], Mat(FABRIC, '#A8342A'))
        [k.cyl((-.3, s * .46, .36), (-.3, s * .42, .36), .35, .35, 6, P.dark) for s in (-1, 1)]
        return
    k.span(-.72, .72, -.4, .4, .5, .98, r, bevel=.03); [k.span(-.6, .6, s * .4 - .012, s * .4 + .012, .6, .88, P.gold) for s in (-1, 1)]; [k.span(-.56, .56, s * .4 - .018, s * .4 + .018, .63, .85, r) for s in (-1, 1)]; k.span(-.76, .76, -.45, .45, .98, 1.03, P.chrome)
    if k.hi: k.lettering(0, .74, 1.0, .18, .42, P.gold, 'SIMIT')
    for y in (-.46, .46):
        with k.at(-.3, y, .36, rx=-90): k.lathe([(.36, -.02), (.36, .02), (.3, .02), (.3, -.02), (.36, -.02)], 12 if k.hi else 7, P.dark, crease=20); [k.beam((0, 0, 0), (.32 * math.cos(a), .32 * math.sin(a), 0), .02, .02, P.wood, caps=False) for i, a, *_ in ring(k, 6 if k.hi else 4, 1)]
    k.beam((.6, 0, .5), (.6, 0, 0), .06, .06, P.dark); [k.beam((.72, y, .9), (1.05, y, 1.0), .035, .035, P.wood_d) for y in (-.3, .3)]; k.beam((1.05, -.34, 1.0), (1.05, .34, 1.0), .04, .04, P.wood_d)
    for x in (-.7, .7): [k.beam((x, y, 1.03), (x, y, 1.72), .03, .03, P.gold, caps=False) for y in (-.38, .38)]
    for z in (1.05, 1.36): k.span(-.68, .68, -.36, .36, z, z + .025, P.wood_l)
    for z in (1.1, 1.41):   # simit rings stacked on the shelves
        for i in range(4 if k.hi else 1): x = -.46 + i * .31; k.lathe_at(x if k.hi else 0, .12, z - .02, [(.05, .02), (.09, .055), (.12, .02), (.09, 0)], 6, Mat(PAINT, '#B9742E')) if k.hi else k.box((0, 0, z + .05), (1.1, .5, .1), Mat(PAINT, '#B9742E')); k.lathe_at(x, -.14, z - .02, [(.05, .02), (.09, .055), (.12, .02), (.09, 0)], 6, Mat(PAINT, '#C9843C')) if k.hi else None
    n = 6
    for i in range(n):
        x0, x1 = -.86 + 1.72 * i / n, -.86 + 1.72 * (i + 1) / n; m = Mat(FABRIC, '#A8342A' if i % 2 else '#EFE8D8')
        for s in (1, -1): q = [(x1, .58 * s, 1.74), (x0, .58 * s, 1.74), (x0, 0, 2.06), (x1, 0, 2.06)]; q = q if s > 0 else q[::-1]; k.face(q, m); k.face(q[::-1], m.dark(.6))


@model('Prop_Planter', cat='street')
def planter(k):
    """Square tree planter 1.9 m with seat edge; soil top stays open for the tree."""
    for s in 'fblr':
        with k.side(s, 1.86, 1.86)[0]: k.face([(.93, 0, 0), (-.93, 0, 0), (-.93, 0, .42), (.93, 0, .42)], P.stone); k.span(-.98, .98, -.24, .05, .42, .5, deck, bevel=.015); k.face([(.7, -.24, .3), (-.7, -.24, .3), (-.7, -.24, .5), (.7, -.24, .5)][::-1], P.stone) if False else None
    k.face([(-.72, -.72, .4), (.72, -.72, .4), (.72, .72, .4), (-.72, .72, .4)], P.soil)
    if k.hi: [k.blob((.45 * math.cos(a), .45 * math.sin(a), .47), (.2, .2, .13), P.leaf_d if i % 2 else P.leaf, 1, .2, seed=i) for i, a, *_ in ring(k, 6, 1, .3)]


@model('Vehicle_Ferry', cat='vehicle', ao=2)
def ferry(k):
    """City ferry, 27 m; bow at +y, waterline at z 0."""
    ph = Mat(PMETAL, '#E9E4D6'); nv = Mat(PMETAL, '#22303F'); rd = Mat(PMETAL, '#8E2F28'); yl = Mat(PMETAL, '#D9A52E'); gl = Mat(WINDOW, '#26394A'); tk = Mat(WOOD, '#A8825A')
    st = [(-12.6, 1.5, 1.35), (-11.4, 2.5, 1.35), (-8, 3.15, 1.3), (0, 3.3, 1.3), (6, 3.0, 1.35), (9.5, 2.1, 1.6), (12, 1.0, 1.95), (13.6, .1, 2.2)]
    for (y0, w0, t0), (y1, w1, t1) in zip(st, st[1:]):
        for s in (-1, 1):
            for a, b, m in ((-.7, .12, rd), (.12, .78, nv), (.78, 1, ph)):
                f = lambda w, t, u: (s * w * (.78 + .22 * max(0, u)), t * u if u > 0 else u); p = [(*(lambda q: (q[0], y0, q[1]))(f(w0, t0, a)),), (*(lambda q: (q[0], y1, q[1]))(f(w1, t1, a)),), (*(lambda q: (q[0], y1, q[1]))(f(w1, t1, b)),), (*(lambda q: (q[0], y0, q[1]))(f(w0, t0, b)),)]; k.face(p if s > 0 else p[::-1], m)
            k.beam((s * w0, y0, t0), (s * w1, y1, t1), .14, .1, tk, caps=False)
        k.face([(-w0, y0, t0 - .02), (w0, y0, t0 - .02), (w1, y1, t1 - .02), (-w1, y1, t1 - .02)], tk)
    k.face([(-1.17, -12.6, -.7), (1.17, -12.6, -.7), (1.5, -12.6, 1.35), (-1.5, -12.6, 1.35)], nv)
    def saloon(w, y0, y1, z0, z1, n, over):   # glazed deckhouse with a rounded front
        poly = [(-w, y0), (w, y0), (w, y1 - 1.1), (w * .72, y1), (-w * .72, y1), (-w, y1 - 1.1)]
        for (ax, ay), (bx, by) in zip(poly, poly[1:] + poly[:1]):
            L = math.hypot(bx - ax, by - ay); rz = math.degrees(math.atan2(by - ay, bx - ax)) + 180; c = max(1, round(L / 1.5)); zs = z0 + .85; ze = z1 - .4
            with k.at((ax + bx) / 2, (ay + by) / 2, 0, rz):
                hs = [(-L / 2 + L * i / c + .16, -L / 2 + L * (i + 1) / c - .16, zs, ze) for i in range(c)]; k.wall(-L / 2, L / 2, z0, z1, ph, hs if k.hi else (), reveal=.06); [k.pane(*q, -.05 if k.hi else .02, gl) for q in hs]; k.span(-L / 2, L / 2, 0, .04, zs - .2, zs - .1, nv, skip='bd') if k.hi else None
        q = [(x * over, y + (over - 1) * 4 * (1 if y > 0 else -1), 0) for x, y in poly]; k.prism([(x, y) for x, y, _ in q], z1, z1 + .14, ph, tk, bottom=True)
    saloon(2.75, -9.6, 7.0, 1.3, 3.45, 10, 1.14); saloon(2.35, -7.2, 4.6, 3.59, 5.55, 8, 1.12); saloon(1.7, 1.6, 4.3, 5.69, 7.0, 3, 1.16)
    if k.hi:
        k.rail_run([(-2.95, -10.0), (-2.95, 6.0), (-2.0, 7.5), (2.0, 7.5), (2.95, 6.0), (2.95, -10.0), (-2.95, -10.0)], 3.59, .85, P.white, gap=.9); k.rail_run([(-2.45, 1.4), (-2.45, -7.6), (2.45, -7.6), (2.45, 1.4)], 5.69, .85, P.white, gap=.9)
        for s in (-1, 1):
            for y in (-6.2, -3.2):   # lifeboats on davits
                with k.at(s * 2.3, y, 5.95): k.lathe_at(0, 0, 0, [(0, 0)], 3, ph) if 0 else None; k.blob((0, 0, .15), (.42, 1.15, .34), Mat(PMETAL, '#D9722E'), 1, 0); k.box((0, 0, .32), (.7, 1.7, .08), P.white)
                [k.beam((s * 1.95, y + e, 5.6), (s * 2.3, y + e, 6.6), .06, .06, P.white) for e in (-.8, .8)]
            for y in (-8.3, 5.2):
                with k.at(s * 3.0, y, 4.05, ry=90): k.lathe([(.18, -.04), (.33, -.04), (.33, .05), (.18, .05), (.18, -.04)], 10, Mat(PMETAL, '#D9722E'))
        for y in (-6.5, -5.2, -3.9, -2.6): k.box((0, y, 5.9), (2.6, .4, .06), tk); k.box((0, y - .2, 6.1), (2.6, .05, .36), tk)
    with k.at(0, -.9, 5.6, rx=8):
        k.lathe([(.78, 0), (.72, 1.6)], 14, yl); k.lathe([(.74, 1.6), (.73, 2.05)], 14, rd); k.lathe([(.72, 2.05), (.7, 2.6), (.58, 2.6), (.56, 2.2), (0, 2.2)], 14, P.dark, crease=30)
    k.beam((0, 2.6, 7.1), (0, 2.3, 10.2), .12, .12, P.white); k.beam((-1.1, 2.4, 9.0), (1.1, 2.4, 9.0), .07, .07, P.white); k.box((0, 2.3, 10.25), (.2, .2, .2), P.lamp); k.box((0, 3.3, 7.5), (1.4, .16, .14), P.white); k.box((1.75, 3.6, 6.7), (.12, .3, .2), Mat(EMIT, '#4FD07A')); k.box((-1.75, 3.6, 6.7), (.12, .3, .2), Mat(EMIT, '#E25440'))


@model('Vehicle_Tram', cat='vehicle', lods=3, ao=1.8)
def tram(k):
    """Nostalgic tram 2.3 x 8.6 m running along y, rail top at z 0."""
    r = Mat(PMETAL, '#A62B26'); c = Mat(PMETAL, '#EDE5D0'); gl = Mat(WINDOW, '#2C4150')
    if k.far:
        k.span(-1.1, 1.1, -4.3, 4.3, .45, 1.32, r)
        k.span(-1.1, 1.1, -3.3, 3.3, 1.32, 2.55, c)
        k.span(-1.18, 1.18, -4.35, 4.35, 2.55, 2.88, c)
        k.span(-.55, .55, -2.8, 2.8, 2.88, 3.08, r)
        return
    k.span(-.95, .95, -3.3, 3.3, .28, .55, P.dark); [k.cyl((sx * .78, y, .3), (sx * .92, y, .3), .3, .3, 10, P.galv) for sx in (-1, 1) for y in (-1.5, 1.5)]
    for s, L in (('f', 2.2), ('b', 2.2), ('l', 6.6), ('r', 6.6)):
        ctx, _ = k.side(s, 2.2, 6.6 if s in 'lr' else 6.6)
        with ctx:
            L = 6.6 if s in 'lr' else 2.2; n = 7 if s in 'lr' else 3; hs = [(-L / 2 + L * i / n + .07, -L / 2 + L * (i + 1) / n - .07, 1.45, 2.3) for i in range(n)]
            k.wall(-L / 2, L / 2, .5, 1.3, r); k.wall(-L / 2, L / 2, 1.3, 2.55, c, hs if k.hi else (), reveal=.06); [k.pane(*q, -.05 if k.hi else .015, gl) for q in hs]; k.span(-L / 2, L / 2, 0, .03, 1.24, 1.32, P.gold, skip='bd'); k.span(-L / 2, L / 2, 0, .03, .62, .67, P.gold, skip='bd') if k.hi else None
    for s in (0, 180):   # open platforms
        with k.at(0, 0, 0, rz=s):
            k.span(-1.05, 1.05, 3.3, 4.3, .42, .52, deck_d); k.lathe_at(0, 0, 0, [(0, 0)], 3, r) if 0 else None
            q = [(1.05, 3.4), (1.05, 3.85), (.7, 4.28), (-.7, 4.28), (-1.05, 3.85), (-1.05, 3.4)]
            for (x0, y0), (x1, y1) in zip(q[1:4], q[2:5]): k.face([(x0, y0, .5), (x1, y1, .5), (x1, y1, 1.32), (x0, y0, 1.32)], r); k.face([(x1, y1, .52), (x0, y0, .52), (x0, y0, 1.32), (x1, y1, 1.32)], r.dark(.6)); k.beam((x0, y0, 1.34), (x1, y1, 1.34), .07, .05, P.gold)
            [k.beam((x, y, 1.3), (x, y, 2.6), .05, .05, r) for x, y in (q[1], q[2], q[3], q[4])]; k.box((0, 4.34, .95), (.26, .08, .26), P.lamp, bevel=.03); k.box((0, 4.25, .42), (1.7, .14, .16), P.dark); k.span(-.5, .5, 4.2, 4.32, 2.42, 2.66, P.dark); k.lettering(0, 2.54, .8, .16, 4.33, P.white, 'TUNEL')
    n = 8 if k.hi else 4
    prof = [(-1.2, 2.55), (-1.0, 2.75), (-.6, 2.86), (.6, 2.86), (1.0, 2.75), (1.2, 2.55)]
    for (x0, z0), (x1, z1) in zip(prof, prof[1:]): k.face([(x0, 4.35, z0), (x0, -4.35, z0), (x1, -4.35, z1), (x1, 4.35, z1)], c)
    for s in (1, -1): q = [(x, 4.35 * s, z) for x, z in prof]; k.face(q[::-1] if s < 0 else q, c) if False else k.face(q if s > 0 else q[::-1], c)
    k.face([(1.2, 4.35, 2.55), (1.2, -4.35, 2.55), (-1.2, -4.35, 2.55), (-1.2, 4.35, 2.55)], c.dark(.6)); k.span(-.55, .55, -2.8, 2.8, 2.86, 3.06, r, bevel=.03); k.beam((0, -.9, 3.05), (0, .5, 3.75), .07, .07, P.dark); k.beam((-.5, .5, 3.78), (.5, .5, 3.78), .06, .05, P.dark)


def district(name, up):
    """Walk-in district shop: 11 x 9 m, open 3.6 m doorway, storeys above. Fits the colliders of the shop builder."""
    @model(name, cat='building', lods=3, ao=2.6)
    def fn(k):
        w, d, G = 11.0, 9.0, 4.0; wm = Mat(PLASTER, '#E6DAC2', 1); br = Mat(PMETAL, '#2B8583', 2); inn = PV('#EDE7DA'); t = trim
        for s, L in (('b', w), ('l', d), ('r', d)):
            with k.side(s, w, d)[0]:
                k.wall(-L / 2, L / 2, 0, G, wm)
                if not k.far: k.span(-L / 2 - .05, L / 2 + .05, 0, .07, 0, .55, P.plinth, skip='bd')
        with k.side('f', w, d)[0]:
            if k.far:
                k.pane(-5.35, 5.35, .4, 3.4, -.04, P.shop)
                k.face([(5.5, .15, 3.4), (-5.5, .15, 3.4), (-5.5, .15, 4.35), (5.5, .15, 4.35)], br)
                k.face([(5.5, 1.5, 2.95), (-5.5, 1.5, 2.95), (-5.5, .1, 3.52), (5.5, .1, 3.52)], Mat(FABRIC, '#2B8583', 2))
            else:
                for a, b in ((-5.5, -5.35), (-1.95, -1.8), (1.8, 1.95), (5.35, 5.5)): k.span(a, b, -.3, .0, 0, 3.4, P.dark, skip='d')
                for a, b in ((-5.35, -1.95), (1.95, 5.35)):
                    k.span(a, b, -.26, -.02, 0, .5, P.stone, skip='d'); k.span(a, b, -.2, -.08, 2.85, 2.92, P.dark); k.span((a + b) / 2 - .03, (a + b) / 2 + .03, -.2, -.08, .5, 3.4, P.dark)
                    k.pane(a, b, .5, 3.4, -.12, P.shop)
                    k.face([(a, -.16, .5), (b, -.16, .5), (b, -.16, 3.4), (a, -.16, 3.4)], P.shop)
                k.span(-5.5, 5.5, -.3, .0, 3.4, G, br, skip='t'); k.span(-5.35, 5.35, 0, .2, 3.62, 4.4, br, bevel=.03); k.span(-5.25, 5.25, .2, .215, 3.7, 4.32, P.dark, skip='b')
                N = 14 if k.hi else 6
                for i in range(N):
                    x0, x1 = -5.5 + 11 * i / N, -5.5 + 11 * (i + 1) / N; m = Mat(FABRIC, '#2B8583', 2) if i % 2 else Mat(FABRIC, '#EFE8D8')
                    q = [(x1, 1.55, 2.95), (x0, 1.55, 2.95), (x0, .1, 3.52), (x1, .1, 3.52)]; k.face(q, m); k.face(q[::-1], m.dark(.6)); v = [(x1, 1.55, 2.72), (x0, 1.55, 2.72), (x0, 1.55, 2.95), (x1, 1.55, 2.95)]; k.face(v, m); k.face(v[::-1], m.dark(.7))
        # interior shell (kept intact on LOD0 & LOD1 so player walks in seamlessly; skipped at far LOD2)
        if not k.far:
            fl = Mat(STONE, '#D6CFC0'); k.face([(-5.4, -4.4, .165), (5.4, -4.4, .165), (5.4, 4.4, .165), (-5.4, 4.4, .165)], fl); k.span(-1.8, 1.8, 4.35, 4.75, 0, .15, P.slab)
            X, Y = 5.2, 4.2; k.face([(-X, 4.2, G - .15), (X, 4.2, G - .15), (X, -Y, G - .15), (-X, -Y, G - .15)], inn)
            for q in ([(-X, -Y), (X, -Y)], [(-X, Y), (-X, -Y)], [(X, -Y), (X, Y)]): (x0, y0), (x1, y1) = q; k.face([(x1, y1, .16), (x0, y0, .16), (x0, y0, G - .15), (x1, y1, G - .15)], inn)
            [k.span(x - .6, x + .6, y - .08, y + .08, G - .22, G - .16, P.lamp) for x in (-2.4, 2.4) for y in (-1.6, 1.6)]
        k.band(w, d, G - .02, G + .2, .16, t)
        H = up * 3.1; ww, dd = w + .1, d + .1
        for s in 'fblr':
            ctx, L = k.side(s, ww, dd)
            with ctx:
                hs = []
                for f in range(up):
                    v = G + .2 + f * 3.1
                    if s == 'f': hs += [(-3.4, v + .75, 1.5, 1.6, 'pvc2'), (3.4, v + .75, 1.5, 1.6, 'pvc2'), (0, v + .1, 1.7, 2.25, 'pvc2')]
                    elif s == 'b': hs += [(u, v + .85, 1.3, 1.4, 'pvc2') for u in (-3.6, 0, 3.6)]
                    else: hs += [(u, v + .85, 1.2, 1.4, 'pvc2') for u in (-2.3, 2.1)]
                k.wall(-L / 2, L / 2, G, G + H, wm, [k.hole(*q[:4]) for q in hs]); [k.window(*q, frame=P.white if s != 'f' or i % 3 != 2 else P.wood, trim=t if s == 'f' else None) for i, q in enumerate(hs)]
                if s == 'f': [k.balcony(0, G + .2 + f * 3.1, 3.3, 1.05, 'iron') for f in range(up)]
                if s in 'lr' and k.hi: k.downpipe(-L / 2 + .3, .3, G + H); k.ac(1.0, G + 1.0)
        [k.band(ww, dd, G + f * 3.1 - .02, G + f * 3.1 + .16, .1, t) for f in range(1, up)]
        k.hip(ww, dd, G + H, 2.0, .5, P.tile_old if up % 2 else P.tile, soffit=P.white); k.chimney(2.4, -1.6, G + H + .9, 1.5)


from houses import trim
for _u in (1, 2, 3): district('District_Shop%d' % (_u + 1), _u)


@model('Prop_ShopShelf', cat='interior', lods=3)
def shelf(k):
    """Stocked shelf 5.2 m long (along y), 0.75 deep; goods face +x."""
    b = P.white
    if k.far:
        k.span(-.36, .30, -2.6, 2.6, 0, 2.1, Mat(PAINT, '#C89864'), skip='d')
        return
    k.span(-.36, -.31, -2.6, 2.6, 0, 2.1, Mat(PAINT, '#D8D2C4'), skip='d')
    for y in (-2.6, -.87, .87, 2.6): k.span(-.36, .36, y - .03, y + .03, 0, 2.1, b, skip='d')
    c = 0
    for j, z in enumerate((.1, .62, 1.12, 1.6)):
        D = .36 - j * .05; k.span(-.31, D, -2.6, 2.6, z, z + .04, b); k.span(D, D + .015, -2.6, 2.6, z - .02, z + .06, red)
        for i in range(3):
            y = -2.5 + i * 1.73
            while y < -2.5 + i * 1.73 + (1.45 if k.hi else 1.0):
                w = (.2 + .11 * (c * 7 % 4)) if k.hi else 1.6; h = .2 + .07 * (c * 5 % 4) if k.hi else .3; m = Mat(PAINT, goods[(c * 3 + j) % 8]); cy = min(y + w / 2, -2.5 + i * 1.73 + 1.6 - w / 2); (k.lathe_at(0, cy, z + .04, [(w * .42, 0), (w * .42, h * .7), (w * .16, h), (0, h)], 6, m) if c % 4 == 1 and k.hi else k.box((D * .3, cy, z + .04 + h / 2), (.34, w - .03, h), m)); y += w; c += 1


@model('Prop_ShopCounter', cat='interior', lods=3)
def counter(k):
    if k.far: k.span(-2.15, 2.15, -.46, .46, 0, 1.1, P.wood_l, skip='d', top=P.stone); return
    k.span(-2.1, 2.1, -.42, .42, .06, 1.02, P.wood_l, skip='d'); k.span(-2.0, 2.0, -.38, .38, 0, .06, P.dark); k.span(-2.2, 2.2, -.52, .52, 1.02, 1.1, P.stone, bevel=.02); [k.span(-2.05 + i * .41, -2.02 + i * .41, .42, .435, .1, 1.0, P.wood_d, skip='b') for i in range(11 if k.hi else 0)]
    k.beam((1.0, 0, 1.1), (1.0, 0, 1.26), .08, .08, P.dark); k.box((1.0, .02, 1.4), (.42, .05, .32), P.dark, bevel=.02); k.box((1.0, -.01, 1.4), (.36, .02, .26), Mat(EMIT, '#5BC4B4')); k.box((1.0, -.1, 1.14), (.4, .34, .08), P.dark, bevel=.02)
    k.span(-1.6, -.4, -.3, .3, 1.1, 1.14, P.chrome); k.span(-1.6, -.4, .28, .3, 1.14, 1.5, P.glass); [k.lathe_at(-1.4 + i * .27, .02, 1.14, [(.09, 0), (.1, .08), (0, .13)], 6, Mat(PAINT, goods[i])) for i in range(4 if k.hi else 0)]


@model('Prop_BusShelter', cat='street')
def shelter(k):
    """5 x 1.8 m shelter, back at -y."""
    f = P.dark; k.span(-2.5, 2.5, -.95, .95, 2.42, 2.56, f, bevel=.03); k.span(-2.42, 2.42, .93, .97, 2.44, 2.54, teal)
    for x in (-2.4, 0, 2.4): k.span(x - .05, x + .05, -.88, -.78, 0, 2.42, f, skip='td')
    for x in (-2.4, 2.4): k.span(x - .05, x + .05, .7, .8, 0, 2.42, f, skip='td')
    for a, b in ((-2.35, -.05), (.05, 2.35)): q = [(b, -.82, .3), (a, -.82, .3), (a, -.82, 2.2), (b, -.82, 2.2)]; k.face(q, P.glass); k.face(q[::-1], P.glass); [k.beam((a, -.82, z), (b, -.82, z), .05, .05, f, caps=False) for z in (.28, 2.22)]
    k.box((0, -.42, .46), (3.0, .42, .05), deck); k.box((0, -.68, .82), (3.0, .05, .28), deck); [k.beam((x, -.4, 0), (x, -.4, .44), .06, .3, f) for x in (-1.2, 1.2)]
    k.span(2.3, 2.42, -.7, .6, .35, 2.1, f, bevel=.02); q = [(2.295, .5, .45), (2.295, -.6, .45), (2.295, -.6, 2.0), (2.295, .5, 2.0)]; k.face(q[::-1], Mat(EMIT, '#D9A868')); k.face([(2.29, .3, 1.2), (2.29, -.4, 1.2), (2.29, -.4, 1.75), (2.29, .3, 1.75)][::-1], Mat(PAINT, '#B8412F'))


@model('Prop_Umbrella', cat='street', lods=3)
def umb(k):
    if k.far:
        k.cyl((0, 0, 0), (0, 0, 2.3), .03, .03, 4, P.white, caps='')
        k.lathe_at(0, 0, 2.0, [(1.15, 0), (0, .42)], 6, Mat(FABRIC, '#D9722E', 2), smooth=False)
        return
    k.cyl((0, 0, 0), (0, 0, 2.3), .03, .03, 6 if k.hi else 4, P.white); n = 10 if k.hi else 6; r = 1.15
    for i in range(n):
        t0, t1 = TAU * i / n, TAU * (i + 1) / n; m = Mat(FABRIC, '#D9722E', 2) if i % 2 else Mat(FABRIC, '#EFE8D8'); p, q = [(r * math.cos(t), r * math.sin(t)) for t in (t0, t1)]; u, v = [(x * .55, y * .55) for x, y in (p, q)]
        for f in ([(*p, 2.0), (*q, 2.0), (*v, 2.3), (*u, 2.3)], [(*u, 2.3), (*v, 2.3), (0, 0, 2.42)]): k.face(f, m); (k.face(f[::-1], m.dark(.6)) if k.hi else None)


@model('Prop_Cone', cat='street')
def cone(k): o = Mat(PMETAL, '#D9642A'); k.span(-.18, .18, -.18, .18, 0, .035, P.rubber, bevel=.01); k.lathe([(.135, .035), (.105, .2)], 10, o); k.lathe([(.105, .2), (.08, .34)], 10, P.white); k.lathe([(.08, .34), (.03, .6), (0, .6)], 10, o, crease=30)


@model('Prop_ParkSign', cat='street', lods=3)
def psign(k):
    """Pay sign: pole, blue board at 2.45, meter at 1.05. Front is -y (matches the text of the builder)."""
    if k.far: k.cyl((0, 0, 0), (0, 0, 1.9), .045, .045, 4, P.galv, caps=''); k.span(-.55, .55, -.03, .03, 1.86, 3.04, Mat(PMETAL, '#1F5C9C')); return
    k.cyl((0, 0, 0), (0, 0, 1.9), .045, .045, 8 if k.hi else 5, P.galv); k.span(-.55, .55, -.03, .03, 1.86, 3.04, Mat(PMETAL, '#1F5C9C'), bevel=.02); [k.span(-.51, .51, s * .031 - .002, s * .031 + .002, 1.9, 1.93, P.white) for s in (-1, 1)]
    k.span(-.17, .17, -.24, -.05, .8, 1.32, P.dark, bevel=.03); k.face([(-.11, -.245, 1.12), (.11, -.245, 1.12), (.11, -.245, 1.26), (-.11, -.245, 1.26)], Mat(EMIT, '#7FC8B8')); k.face([(-.04, -.245, .92), (.04, -.245, .92), (.04, -.245, .96), (-.04, -.245, .96)], P.chrome); k.lathe([(.16, 0), (.16, .05), (.05, .1)], 8 if k.hi else 5, P.dark)


@model('Bld_Hotel', cat='building', lods=3, ao=2.6)
def hotel(k):
    """Boutique hotel 20 x 5 x 10.4 m; front is -y in the parking lot, modelled facing +y and turned by the builder."""
    w, d, H = 20, 5, 10.4; wm = PV('#E7DCC6'); st = P.stone; fr = P.wood_d
    if k.far:
        k.span(-w / 2, w / 2, -d / 2, d / 2, 0, H, wm, skip='td')
        k.hip(w, d, H, 1.7, .6, P.tile, soffit=P.white, fascia=.2)
        k.span(-3.5, 3.5, 2.5, 7.1, 2.95, 3.32, navy)
        return
    for s in 'fblr':
        ctx, L = k.side(s, w, d)
        with ctx:
            hs = []; bal = []
            for f in range(3):
                for i in range(8 if s in 'fb' else 1):
                    u = -8.4 + i * 2.4 if s in 'fb' else 0
                    if s == 'f' and f == 0 and i in (3, 4): continue
                    if s == 'f' and f and i in (0, 3, 4, 7): hs.append((u, f * 3.3 + .35, 1.4, 2.25, 'pvc2')); bal.append((u, f * 3.3 + .3))
                    else: hs.append((u, f * 3.3 + 1.1, 1.3, 1.6, 'pvc2'))
            dh = [(-1.7, 1.7, 0, 2.75)] if s == 'f' else []
            k.wall(-L / 2, L / 2, 0, H, wm, [k.hole(*q[:4]) for q in hs] + dh); [k.window(*q, frame=fr, trim=st) for q in hs]; k.span(-L / 2 - .06, L / 2 + .06, 0, .08, 0, .5, P.plinth, skip='bd') if s != 'f' else [k.span(a, b, 0, .08, 0, .5, P.plinth, skip='bd') for a, b in ((-10.06, -1.8), (1.8, 10.06))]
            if s == 'f': k.door(0, 3.3, 2.7, fr, leafs=3); [k.balcony(u, v, 2.0, .8, 'iron') for u, v in bal]; k.span(-3.4, 3.4, 0, .12, 3.02, 3.0 + .0 + .1, st) if False else None
    for f in (1, 2): k.band(w, d, f * 3.3 + .02, f * 3.3 + .2, .1, st)
    k.hip(w, d, H, 1.7, .6, P.tile, soffit=P.white, fascia=.2); n = 7
    k.span(-3.5, 3.5, .0 + 2.5, 7.1, 2.95, 3.15, navy, bevel=.03); k.span(-3.4, 3.4, 7.1, 7.14, 2.9, 3.35, navy); [k.lathe_at(x, 6.8, 0, [(.2, 0), (.2, .15), (.09, .25), (.09, 2.75), (.16, 2.95)], 8, P.white) for x in (-3.2, 3.2)]; k.span(-1.4, 1.4, 2.5, 6.6, .01, .03, Mat(FABRIC, '#8E2F33')); [k.lathe_at(x, 3.0, 0, [(.28, 0), (.34, .5), (.28, .5), (0, .45)], 8, P.tile_old) for x in (-2.2, 2.2)]; [k.blob((x, 3.0, .85), (.36, .36, .5), P.leaf_d, 1, .15) for x in (-2.2, 2.2)]


@model('Bld_Booth', cat='building')
def booth(k):
    """Attendant hut 2.2 x 2.6 m, big window to +x."""
    b = PC('#DDE2DE'); a = Mat(PMETAL, '#1F5C9C')
    for s, L in (('f', 2.2), ('b', 2.2), ('l', 2.6), ('r', 2.6)):
        ctx, L = k.side(s, 2.2, 2.6)
        with ctx:
            big = s in 'lr'; ws = [(0, 1.0, 1.8 if big else 1.2, 1.05, 'pvc2')] if s != 'b' else []; k.wall(-L / 2, L / 2, 0, 2.4, b, [k.hole(*q[:4]) for q in ws]); [k.window(*q, frame=P.dark) for q in ws]; k.span(-L / 2, L / 2, 0, .02, .55, .75, a, skip='bd')
            if s == 'b': k.door(0, .85, 2.05, a)
    k.span(-1.35, 1.35, -1.55, 1.55, 2.4, 2.56, P.dark, bevel=.04); k.box((0, 0, 2.62), (.8, .6, .14), P.galv)


@model('Tree_Bush', cat='nature')
def bush(k): [k.blob((x, y, z), r, P.leaf_d.of(c), 1, .2, seed=i) for i, (x, y, z, r, c) in enumerate(((0, 0, .5, (.7, .65, .6), '#55703A'), (.5, .25, .4, (.5, .5, .45), '#64803F'), (-.45, -.2, .38, (.5, .45, .42), '#4B6434')))]


@model('Prop_Binocular', cat='street')
def bino(k):
    b = Mat(PMETAL, '#2B5F72'); k.lathe([(.3, 0), (.3, .06), (.12, .12), (.08, .3), (.07, 1.05), (.12, 1.1)], 10, P.iron); k.box((0, 0, 1.22), (.3, .34, .26), b, bevel=.05); k.box((0, -.02, 1.38), (.18, .3, .08), b, bevel=.03)
    for x in (-.1, .1): k.cyl((x, .1, 1.24), (x, .34, 1.26), .075, .095, 10, b); k.cyl((x, .335, 1.26), (x, .345, 1.26), .075, .075, 10, P.glass); k.cyl((x, -.16, 1.23), (x, -.28, 1.22), .05, .04, 8, P.rubber)
    k.box((.17, .05, 1.2), (.05, .1, .14), P.chrome); [k.beam((s * .15, 0, 1.2), (s * .3, -.1, 1.12), .03, .03, P.chrome) for s in (-1, 1)]; k.span(-.45, .45, -.45, .1, 0, .12, P.slab)


@model('Fair_PrizeWheel', cat='fair')
def prize(k):
    c = [Mat(PMETAL, x) for x in ('#B8362B', '#E6DCC4', '#2B8583', '#D9A032', '#6B4C8A', '#E6DCC4', '#3F7391', '#C9782C')]; k.span(-.9, .9, -.4, .4, 0, .14, P.wood_d, bevel=.03); [k.beam((s * .7, -.05, .1), (s * .1, -.05, 1.7), .12, .12, P.wood) for s in (-1, 1)]; k.beam((-.45, -.05, .75), (.45, -.05, .75), .1, .1, P.wood)
    n = 16; r = .92
    for i in range(n): t0, t1 = TAU * i / n, TAU * (i + 1) / n; q = [(0, .08, 1.7), (r * math.cos(t0), .08, 1.7 + r * math.sin(t0)), (r * math.cos(t1), .08, 1.7 + r * math.sin(t1))]; k.face(q[::-1], c[i % 8]); k.face([(x, 0, z) for x, y, z in q], P.wood); k.beam((r * math.cos(t0), .04, 1.7 + r * math.sin(t0)), (r * math.cos(t1), .04, 1.7 + r * math.sin(t1)), .07, .12, P.gold, caps=False, up=(0, 1, 0)); k.box((r * math.cos(t0), .13, 1.7 + r * math.sin(t0)), (.06, .06, .06), P.lamp) if k.hi else None
    k.cyl((0, .06, 1.7), (0, .16, 1.7), .13, .1, 10, P.gold); k.face([(.1, .16, 2.8), (-.1, .16, 2.8), (0, .16, 2.52)], P.red); k.span(-.62, .62, .0, .1, 2.8, 3.12, P.red, bevel=.03); k.lettering(0, 2.96, 1.0, .2, .11, P.white, 'ŞANS')


@model('Prop_ArrivalLuggage', cat='street')
def arrival_luggage(k):
    """Deniz's homecoming hard-surface leather suitcase, brass clasps and canvas duffel bag for the cinematic prologue."""
    leather = Mat(FABRIC, '#6E4126')
    leather_dark = Mat(FABRIC, '#462716')
    strap = Mat(FABRIC, '#2C2119')
    duffel = Mat(FABRIC, '#244A52', 1)
    # Upright vintage hard-shell suitcase (0.58 x 0.24 x 0.42 m) slightly angled
    with k.at(-.18, -.03, 0, rz=14):
        k.box((0, 0, .22), (.58, .23, .40), leather, bevel=.035)
        k.box((0, 0, .22), (.60, .035, .415), leather_dark, bevel=.01)
        for sx in (-.21, .21):
            k.box((sx, 0, .22), (.045, .248, .418), strap, bevel=.008)
            if k.hi:
                k.box((sx, .126, .27), (.06, .022, .055), P.gold, bevel=.006)
        if k.hi:
            for sx in (-.27, .27):
                for sz in (.045, .395):
                    k.box((sx, 0, sz), (.055, .246, .055), P.gold, bevel=.01)
            k.tube([(-.09, 0, .42), (-.08, 0, .485), (.08, 0, .485), (.09, 0, .42)], .016, 5, leather_dark)
            k.box((.12, .125, .33), (.085, .012, .055), P.white, bevel=.003)
    # Rolled canvas travel duffel resting beside the suitcase
    with k.at(.25, .07, 0, rz=-24):
        k.cyl((-.24, 0, .145), (.24, 0, .145), .145, .145, 12 if k.hi else 8, duffel)
        for sx in (-.245, .245):
            k.cyl((sx - .012, 0, .145), (sx + .012, 0, .145), .138, .138, 10 if k.hi else 6, leather_dark)
        for sx in (-.12, .12):
            k.cyl((sx - .022, 0, .145), (sx + .022, 0, .145), .153, .153, 10 if k.hi else 6, strap)
        if k.hi:
            k.tube([(-.11, .04, .28), (-.05, .06, .35), (.05, .06, .35), (.11, .04, .28)], .015, 5, strap)
            k.box((0, .148, .18), (.07, .016, .04), P.gold, bevel=.004)

