"""Street furniture and small stands that the game code used to assemble from plain boxes. x / y equal local x / z; fronts face +y."""
import math
from wk import *
from buildings import PV, PC
from landmarks import TAU, deck, deck_d
from props import goods
acc = Mat(PMETAL, '#B8362B', 2); fab = Mat(FABRIC, '#B8362B', 2); cream_f = Mat(FABRIC, '#EFE8D8'); steel = Mat(PMETAL, '#3B4146'); steel_l = Mat(PMETAL, '#7C868C')


def card(k, x, y, z, w, h, mat, s=1):
    """Flat upright panel, s=1 faces +y, -1 faces -y."""
    q = [(x + w / 2, y, z - h / 2), (x - w / 2, y, z - h / 2), (x - w / 2, y, z + h / 2), (x + w / 2, y, z + h / 2)]; k.face(q if s > 0 else q[::-1], mat)


def awning(k, x0, x1, ya, za, yb, zb, n, val=.2):
    """Striped cloth from the back line (ya, za) to the front line (yb, zb) with a scalloped valance."""
    w = (x1 - x0) / n
    for i in range(n):
        a, b = x0 + i * w, x0 + (i + 1) * w; m = fab if i % 2 == 0 else cream_f; q = [(b, yb, zb), (a, yb, zb), (a, ya, za), (b, ya, za)][::-1]
        q = [(a, yb, zb), (b, yb, zb), (b, ya, za), (a, ya, za)]; q = q if yb < ya else q[::-1]; k.face(q, m); k.face(q[::-1], m.dark(.6))
        if val: v = [(b, yb, zb - val), (a, yb, zb - val), (a, yb, zb), (b, yb, zb)]; k.face(v, m); k.face(v[::-1], m.dark(.6))


@model('Prop_VendorStall', cat='street', lods=3)
def vendor(k):
    """2.55 x 0.95 m counter with a canopy; the name text of the game sits on the board at y .84, z 2.64."""
    if k.far:
        k.span(-1.24, 1.24, -.44, .44, 0, 1.02, P.wood, skip='d')
        [k.beam((x, -.34, 0), (x, -.34, 2.86), .07, .07, steel, caps=False) for x in (-1.12, 1.12)]
        awning(k, -1.36, 1.36, -.62, 2.92, .84, 2.84, 2, 0); k.span(-1.32, 1.32, .76, .825, 2.42, 2.86, P.dark)
        return
    k.span(-1.2, 1.2, -.42, .40, .1, .95, P.wood, bevel=.02); k.span(-1.14, 1.14, -.38, .34, 0, .1, P.dark, skip='td'); k.span(-1.28, 1.28, -.48, .48, .95, 1.02, P.wood_l, bevel=.02)
    for i in range(4 if k.hi else 0): card(k, -.87 + i * .58, .405, .53, .5, .66, P.wood_d)
    for x in (-1.12, 1.12): k.beam((x, -.34, 0), (x, -.34, 2.86), .07, .07, steel); k.beam((x, -.34, 2.05), (x, .45, 2.6), .045, .045, steel, caps=False); k.beam((x, -.34, 2.84), (x, .8, 2.62), .05, .05, steel, caps=False)
    awning(k, -1.36, 1.36, -.62, 2.92, .84, 2.84, 8 if k.hi else 4, 0); awning(k, -1.36, 1.36, -.62, 2.92, -.66, 2.9, 8 if k.hi else 4, .16); k.span(-1.32, 1.32, .76, .825, 2.42, 2.86, P.dark, bevel=.015)
    for i, x in enumerate((-.86, -.3, .28, .84)):
        k.span(x - .23, x + .23, -.3, .3, 1.02, 1.12, P.wood_l, skip='d')
        if k.hi: [k.lathe_at(x + a * .12, b * .15, 1.1, [(.095, 0), (.08, .07), (0, .1)], 5, Mat(FABRIC, goods[(i * 2) % 8])) for a in (-1, 1) for b in (-1, 1)]


@model('Prop_MetroTotem', cat='street', lods=3)
def metro(k):
    b = Mat(PMETAL, '#1E2A38')
    if k.far: k.span(-.38, .38, -.22, .22, 0, 2.6, b, skip='d'); k.span(-.56, .56, -.26, .26, 2.6, 3.14, P.red); return
    k.span(-.5, .5, -.34, .34, 0, .12, P.concrete, bevel=.03); k.span(-.375, .375, -.22, .22, .12, 2.6, b, bevel=.04, skip='d'); k.span(-.56, .56, -.26, .26, 2.6, 3.14, P.red, bevel=.05)
    for s in (1, -1):
        for a in range(12 if k.hi else 6): N = 12 if k.hi else 6; t0, t1 = TAU * a / N, TAU * (a + 1) / N; q = [(0, s * .265, 2.87), (.2 * math.cos(t0), s * .265, 2.87 + .2 * math.sin(t0)), (.2 * math.cos(t1), s * .265, 2.87 + .2 * math.sin(t1))]; k.face(q[::-1] if s > 0 else q, P.white)
        with k.at(rz=0 if s > 0 else 180):
            if k.hi: k.lettering(0, 2.87, .24, .24, .275, P.red, 'M')
            card(k, 0, .226, 1.98, .56, .8, Mat(EMIT, '#BFD8E6')); k.face([(.2, .232, 1.7), (.16, .232, 1.7), (.16, .232, 2.3), (.2, .232, 2.3)], P.red); [card(k, .18, .236, 1.72 + i * .14, .09, .05, P.white) for i in range(5 if k.hi else 0)]; [card(k, -.06, .234, 1.72 + i * .14, .26, .035, steel) for i in range(5 if k.hi else 0)]; k.span(-.28, .28, .22, .3, .92, 1.34, P.galv, bevel=.02); card(k, -.06, .305, 1.2, .3, .16, Mat(EMIT, '#8FD0B8')); card(k, .17, .305, 1.2, .08, .14, P.dark); card(k, 0, .305, 1.0, .34, .05, P.dark); card(k, 0, .226, .5, .5, .14, P.red)


@model('Prop_DolmusSign', cat='street', lods=3)
def dolmus(k):
    if k.far: k.cyl((0, 0, 0), (0, 0, 2.2), .055, .055, 4, steel, caps=''); k.span(-.74, .74, -.05, .05, 2.18, 2.98, P.blue); return
    k.lathe([(.24, 0), (.24, .06), (.09, .1), (.055, .3), (.055, 2.2)], 8 if k.hi else 5, steel); k.span(-.74, .74, -.05, .05, 2.18, 2.92, P.blue, bevel=.03); k.span(-.6, .6, -.07, .07, 2.92, 3.05, P.yellow, bevel=.025)
    for r in (0, 180):
        with k.at(rz=r):
            if k.hi: k.lettering(0, 2.66, 1.2, .26, .055, P.white, 'DOLMUŞ'); k.lettering(0, 2.34, .9, .13, .055, P.yellow, 'DURAK')
    k.span(-.26, .26, .05, .09, 1.2, 1.8, P.white, bevel=.01); [card(k, 0, .095, 1.3 + i * .1, .38, .03, steel) for i in range(5 if k.hi else 0)]


@model('Prop_FireBarrel', cat='street', lods=3)
def barrel(k):
    r = Mat(METAL, '#7A4B33')
    if k.far: k.cyl((0, 0, 0), (0, 0, 1.0), .29, .29, 6, r, top=Mat(EMIT, '#E8742A')) if False else k.lathe([(.29, 0), (.29, 1.0), (0, 1.0)], 6, r); return
    n = 14 if k.hi else 8; k.lathe([(.28, 0), (.3, .02), (.29, .3), (.31, .33), (.29, .36), (.29, .62), (.31, .65), (.29, .68), (.3, .98), (.31, 1.0), (.27, 1.0), (.26, .8)], n, r, crease=30); k.lathe([(.26, .84), (0, .9)], n, Mat(EMIT, '#E8742A'), smooth=False)
    for i in range(6 if k.hi else 3): a = TAU * i / (6 if k.hi else 3); k.beam((.1 * math.cos(a), .1 * math.sin(a), .82), (.24 * math.cos(a + .6), .24 * math.sin(a + .6), 1.14), .06, .06, P.wood_d)
    for i in range(6 if k.hi else 0): a = TAU * i / 6; c, s = math.cos(a), math.sin(a); k.face([(c * .302 + s * .05, s * .302 - c * .05, .12), (c * .302 - s * .05, s * .302 + c * .05, .12), (c * .302 - s * .05, s * .302 + c * .05, .22), (c * .302 + s * .05, s * .302 - c * .05, .22)][::-1], Mat(EMIT, '#C9541E'))


@model('Biz_Pavilion', cat='building')
def pavilion(k):
    """Player-owned shop: deck 6.4 x 5.2, shop 5.8 x 2.6 at the back, counter in front. Awning, sign and door take the brand colour."""
    w = PV('#E9E1CE'); k.span(-3.2, 3.2, -2.6, 2.6, 0, .16, P.slab, bevel=.03, skip='d')
    for i in range(9 if k.hi else 0): k.span(-3.1, 3.1, .2 + i * .265, .2 + i * .265 + .235, .16, .185, deck if i % 2 else deck_d, skip='d')
    with k.at(0, -1.25, .16):
        for s, L, D in (('f', 5.8, 2.5), ('b', 5.8, 2.5), ('l', 2.5, 5.8), ('r', 2.5, 5.8)):
            with k.side(s, 5.8, 2.5)[0]:
                if s == 'f': k.wall(-2.9, 2.9, 0, 3.1, w, holes=[(-2.6, 2.6, 0, 2.4)]); k.shopfront(0, 5.2, 2.4, None, frame=P.dark)
                elif s == 'b': k.wall(-2.9, 2.9, 0, 3.1, w, holes=[k.hole(-1.6, 0, .95, 2.1), k.hole(1.0, 1.4, 1.2, .8)]); k.door(-1.6, .95, 2.1, P.wood_d, glass=False); k.window(1.0, 1.4, 1.2, .8, 'pvc2')
                else: k.wall(-1.25, 1.25, 0, 3.1, w, holes=[k.hole(0, 1.0, 1.1, 1.1)]); k.window(0, 1.0, 1.1, 1.1, 'pvc2')
        k.flat_roof(5.8, 2.5, 3.1, P.concrete, w, h=.4, cop=P.white); k.band(5.8, 2.5, 0, .3, .03, P.plinth); k.box((1.6, -.2, 3.4), (.9, .7, .5), P.galv, bevel=.04)
    k.span(-2.9, 2.9, 0, .1, 2.72, 3.36, acc, bevel=.02); awning(k, -3.0, 3.0, .08, 2.78, 1.62, 2.3, 12, .2)
    for x in (-2.95, 2.95): k.beam((x, .08, 2.2), (x, 1.6, 2.32), .045, .045, steel)
    k.span(-1.9, 1.9, .56, 1.22, .18, 1.08, P.wood, bevel=.02, skip='d'); k.span(-1.98, 1.98, .5, 1.3, 1.08, 1.15, P.wood_l, bevel=.02); [card(k, -1.42 + i * .95, 1.225, .62, .8, .62, acc if i % 2 else P.wood_d) for i in range(4)]
    k.span(-1.5, -1.0, .7, 1.05, 1.15, 1.45, P.dark, bevel=.03); k.span(.5, 1.5, .68, 1.1, 1.15, 1.42, P.shop); [k.lathe_at(-.5 + i * .24, .9, 1.15, [(.07, 0), (.09, .16), (0, .17)], 7, Mat(PAINT, goods[i * 2])) for i in range(3 if k.hi else 0)]


@model('Biz_Table', cat='street', lods=3)
def table(k):
    if k.far:
        k.lathe([(.30, 0), (.06, .08), (.06, .58), (.56, .62), (0, .62)], 6, P.wood_l)
        for s in (-1, 1): k.box((s * .88, 0, .44), (.42, .42, .05), acc); k.box((s * 1.1, 0, .72), (.04, .42, .32), acc)
        return
    k.lathe([(.3, 0), (.3, .03), (.05, .07), (.05, .58), (.12, .62)], 8 if k.hi else 6, P.iron); k.lathe([(.55, .58), (.57, .6), (.55, .63), (0, .63)], 12 if k.hi else 7, P.wood_l, crease=25)
    for s in (-1, 1):
        k.box((s * .86, 0, .44), (.42, .42, .04), acc); k.beam((s * 1.06, -.19, .44), (s * 1.12, -.19, .86), .03, .03, P.iron); k.beam((s * 1.06, .19, .44), (s * 1.12, .19, .86), .03, .03, P.iron); k.box((s * 1.11, 0, .78), (.03, .42, .16), acc); [k.beam((s * .86 + a * .18, b * .18, 0), (s * .86 + a * .17, b * .17, .43), .03, .03, P.iron, caps=False) for a in (-1, 1) for b in (-1, 1)]


@model('Prop_StopTotem', cat='street')
def totem(k):
    k.lathe([(.16, 0), (.16, .05), (.055, .1), (.055, 2.0)], 8, steel); k.span(-.4, .4, -.07, .07, 2.2, 3.1, P.blue, bevel=.035); k.span(-.36, .36, -.075, .075, 1.92, 2.2, P.yellow, bevel=.025)
    for r in (0, 180):
        with k.at(rz=r): card(k, 0, .073, 2.74, .5, .5, P.white); k.lettering(0, 2.74, .34, .36, .078, P.blue, 'D'); k.lettering(0, 2.06, .56, .16, .08, P.dark, 'OTOBÜS'); k.span(-.22, .22, .05, .08, 1.05, 1.6, P.white, bevel=.01); [card(k, 0, .084, 1.14 + i * .1, .32, .03, steel) for i in range(4 if k.hi else 0)]


@model('Prop_PayKiosk', cat='street', lods=3)
def pay(k):
    t = P.teal
    if k.far: k.span(-.28, .28, -.25, .22, 0, 1.44, t, skip='d'); k.span(-.36, .36, -.3, .34, 1.62, 1.7, P.white); return
    k.span(-.34, .34, -.34, .34, 0, .1, P.concrete, bevel=.02); k.span(-.27, .27, -.24, .2, .1, 1.3, t, bevel=.035, skip='d'); k.face([(.24, .205, .98), (-.24, .205, .98), (-.24, .1, 1.42), (.24, .1, 1.42)], P.dark); k.span(-.27, .27, -.24, .1, 1.3, 1.44, t, bevel=.03); k.face([(.24, .1, 1.42), (-.24, .1, 1.42), (-.24, .205, .98), (.24, .205, .98)], P.dark)
    k.span(-.36, .36, -.3, .34, 1.62, 1.7, P.white, bevel=.03); [k.beam((x, -.2, 1.4), (x, -.2, 1.62), .05, .05, steel, caps=False) for x in (-.2, .2)]; k.face([(.17, .2, 1.1), (-.17, .2, 1.1), (-.17, .15, 1.32), (.17, .15, 1.32)], Mat(EMIT, '#9FE0D2')); card(k, -.1, .206, .84, .16, .04, P.chrome); card(k, .12, .206, .84, .1, .14, P.yellow); card(k, 0, .206, .45, .34, .34, P.white)
    if k.hi: k.lettering(0, .45, .2, .2, .21, P.teal, 'TL')


@model('Prop_ParkourPad', cat='street', lods=3)
def pad(k):
    """2.85 m platform, top at +.16: steel frame, plank deck, coloured edge."""
    a = 1.425
    if k.far: k.span(-a, a, -a, a, -.16, .16, steel_l, top=deck); return
    k.span(-a, a, -a, a, -.16, .11, steel_l, bevel=.03); n = 7 if k.hi else 1; w = 2.5 / n
    for i in range(n): k.span(-1.25, 1.25, -1.25 + i * w + .012, -1.25 + (i + 1) * w - .012, .11, .16, deck if i % 2 else deck_d, skip='d')
    for x0, x1, y0, y1 in ((-a, a, 1.26, a), (-a, a, -a, -1.26), (1.26, a, -1.26, 1.26), (-a, -1.26, -1.26, 1.26)): k.span(x0, x1, y0, y1, .1, .16, acc, skip='d')
    [k.beam((-a, s * .7, -.2), (a, s * .7, -.2), .12, .1, steel_l) for s in (-1, 1)]


@model('Prop_ParkourPost', cat='street', lods=3)
def ppost(k):
    """Architectural steel truss support column (0.28 x 0.28 x 1.0 m, scaled vertically by ParkourAndPhotoQuestManager).
    Vertical steel flanges and channel ribs stay crisp under any Y scale factor."""
    if k.far:
        k.span(-.125, .125, -.125, .125, 0, 1.0, steel_l, skip='td')
        return
    # Slim anchor baseplate & top mounting capital flange
    k.span(-.155, .155, -.155, .155, .000, .024, steel, bevel=.006 if k.hi else 0, skip='d')
    k.span(-.155, .155, -.155, .155, .976, 1.000, steel, bevel=.006 if k.hi else 0, skip='t')
    # Recessed dark steel core column
    k.span(-.086, .086, -.086, .086, .022, .978, P.dark, skip='td')
    # 4 chamfered projecting galvanized corner L-chords (structural H/box-truss silhouette)
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, x1 = sorted((sx * .072, sx * .136))
            y0, y1 = sorted((sy * .072, sy * .136))
            k.span(x0, x1, y0, y1, .022, .978, steel_l, bevel=.008 if k.hi else 0, skip='td')
    # High-vis safety-yellow vertical guide ribs nestled cleanly inside all 4 recessed channels
    for s in (-1, 1):
        k.span(-.026, .026, *sorted((s * .084, s * .102)), .024, .976, P.yellow, skip='td')
        k.span(*sorted((s * .084, s * .102)), -.026, .026, .024, .976, P.yellow, skip='td')
    # Intermediate steel collar tie-bands (adds industrial detail without excessive stretch distortion)
    if k.hi:
        for zc in (.33, .67):
            k.span(-.144, .144, -.144, .144, zc - .014, zc + .014, steel, bevel=.004)
            # Small bolted corner gusset plates
            for sx in (-1, 1):
                for sy in (-1, 1):
                    k.box((sx * .142, sy * .142, zc), (.020, .020, .042), P.galv)


@model('Prop_ParkourStart', cat='street', lods=3)
def pstart(k):
    if k.far: k.cyl((0, 0, 0), (0, 0, 2.2), .11, .10, 4, steel, caps=''); k.span(-.78, .78, -.06, .06, 2.2, 2.9, P.yellow); return
    k.lathe([(.26, 0), (.26, .08), (.11, .14), (.1, 2.2)], 10 if k.hi else 6, steel); k.lathe([(.104, .8), (.104, 1.0)], 10 if k.hi else 6, P.yellow)
    k.span(-.78, .78, -.06, .06, 2.2, 2.9, P.yellow, bevel=.03); k.span(-.7, .7, -.068, .068, 2.28, 2.82, P.dark, bevel=.01)
    if k.hi:
        for r in (0, 180):
            with k.at(rz=r): k.lettering(0, 2.55, 1.16, .3, .073, P.yellow, 'PARKUR')


@model('Prop_StreetSign', cat='street', lods=3)
def ssign(k):
    if k.far:
        k.cyl((0, 0, 0), (0, 0, 3.04), .035, .03, 4, P.galv, caps='')
        k.span(-.84, .84, -.02, .02, 2.62, 3.02, P.red)
        return
    k.lathe([(.09, 0), (.09, .05), (.03, .08), (.028, 3.04), (.045, 3.06), (0, 3.1)], 8 if k.hi else 5, P.galv); k.span(-.84, .84, -.018, .018, 2.62, 3.02, P.white); k.span(-.81, .81, -.022, .022, 2.65, 2.99, P.red); [k.span(x - .03, x + .03, -.05, .05, 2.6, 2.66, P.galv) for x in (0,)]


@model('Prop_RoadLamp', cat='street', lods=3)
def rlamp(k):
    """6 m road light, arm toward +y, light point at y 1.24, z 5.7."""
    if k.far:
        k.cyl((0, 0, 0), (0, 0, 5.4), .10, .05, 4, P.galv, caps='')
        k.beam((0, 0, 5.4), (0, 1.25, 5.84), .05, .05, P.galv, caps=False)
        k.box((0, 1.28, 5.84), (.26, .52, .10), steel)
        k.face([(-.11, 1.12, 5.785), (-.11, 1.46, 5.785), (.11, 1.46, 5.785), (.11, 1.12, 5.785)], P.lamp)
        return
    n = 8 if k.hi else 5; k.lathe([(.2, 0), (.2, .07), (.12, .12), (.12, .62), (.075, .7), (.05, 5.3)], n, P.galv, crease=30); k.tube([(0, 0, 5.28), (0, .1, 5.64), (0, .42, 5.84), (0, .98, 5.87)], .04, 6 if k.hi else 4, P.galv); k.span(-.045, .045, .118, .128, .3, .52, steel)
    k.prism([(-.09, .92), (.09, .92), (.16, 1.16), (.15, 1.5), (.08, 1.56), (-.08, 1.56), (-.15, 1.5), (-.16, 1.16)], 5.79, 5.9, steel, bottom=True); k.face([(-.11, 1.12, 5.785), (-.11, 1.46, 5.785), (.11, 1.46, 5.785), (.11, 1.12, 5.785)], P.lamp)


@model('Prop_FloodMast', cat='street', lods=3)
def fmast(k):
    if k.far: k.cyl((0, 0, 0), (0, 0, 8.7), .15, .07, 4, P.galv, caps=''); k.box((0, .2, 8.6), (1.6, .18, .34), steel); return
    n = 8 if k.hi else 5; k.span(-.3, .3, -.3, .3, 0, .14, P.concrete, bevel=.03); k.lathe([(.16, .14), (.15, .9), (.075, 8.7), (0, 8.74)], n, P.galv); k.beam((-.85, .1, 8.6), (.85, .1, 8.6), .09, .09, P.galv)
    for x in (-.52, .52):
        with k.at(x, .26, 8.6, rx=-28): k.span(-.24, .24, -.08, .08, -.17, .17, steel, bevel=.03); card(k, 0, .083, 0, .4, .26, P.lamp)
        k.beam((x, .1, 8.6), (x, .22, 8.6), .05, .05, steel)
    if k.hi: [k.beam((-.16, -.12, z), (.16, -.12, z), .025, .025, steel) for z in [2.4 + i * .5 for i in range(11)]]


@model('Prop_FestoonPost', cat='street', lods=1)
def fpost(k): k.lathe([(.11, 0), (.11, .05), (.055, .1), (.045, 3.2), (.07, 3.24), (0, 3.34)], 6, P.iron); k.tube([(0, 0, 3.0), (.02, .02, 3.12), (.0, .0, 3.2)], .02, 3, P.iron)


@model('Park_PlotFrame', cat='nature', lods=1)
def plot(k):
    for s in (1, -1):
        for z, c in ((0, P.wood), (.14, P.wood_l)): k.span(-1.22, 1.22, s * .96 - .05, s * .96 + .05, z, z + .135, c, bevel=.012); k.span(s * 1.16 - .05, s * 1.16 + .05, -.91, .91, z, z + .135, c, bevel=.012)
        for t in (1, -1): k.span(s * 1.09 - .05, s * 1.09 + .05, t * .87 - .05, t * .87 + .05, 0, .34, P.wood_d, skip='d')


@model('Prop_DispatchKiosk', cat='street', lods=3)
def dispatch(k):
    if k.far: k.span(-.45, .45, -.3, .3, 0, 1.2, P.dark, skip='d'); k.span(-.98, .98, -.05, .05, 1.85, 2.45, acc); return
    k.span(-.45, .45, -.3, .3, 0, 1.12, P.dark, bevel=.03); k.span(-.5, .5, -.36, .36, 1.12, 1.2, acc, bevel=.02); [k.beam((x, 0, 1.2), (x, 0, 2.4), .06, .06, steel, caps=False) for x in (-.4, .4)]; k.span(-.98, .98, -.045, .045, 1.85, 2.45, acc, bevel=.025); k.span(-.92, .92, -.052, .052, 1.9, 2.4, Mat(PAINT, '#EDE6D6'))
    for r in (0, 180):
        with k.at(rz=r): card(k, 0, .306, .62, .66, .66, steel); card(k, 0, .312, .74, .5, .28, Mat(EMIT, '#A9D6DE')); card(k, 0, .312, .44, .5, .05, acc)


@model('Prop_ValetDesk', cat='street', lods=3)
def valet(k):
    """VIP valet stand, front toward -y (the text of the game sits at y -1.03, z 2.42)."""
    d = Mat(WOOD, '#5B3A26'); m = Mat(FABRIC, '#7E1A24')
    if k.far: k.span(-.56, .56, -.38, .38, 0, 1.28, d, skip='d'); k.hip(2.4, 1.96, 2.65, .5, .06, m, fascia=.05, ridge=False); return
    k.span(-1.22, 1.22, -1.02, 1.02, 0, .12, P.stone, bevel=.03); k.span(-.52, .52, -.34, .34, .12, 1.2, d, bevel=.025, skip='d'); k.span(-.61, .61, -.43, .43, 1.2, 1.28, P.stone, bevel=.02); card(k, 0, -.345, .62, .84, .74, d.dark(.8), -1); k.span(-.47, .47, -.365, -.34, .9, .95, P.gold)
    for x in (-1.06, 1.06):
        for y in (-.82, .82): k.beam((x, y, .12), (x, y, 2.62), .07, .07, P.dark); (k.lathe_at(x, y, .12, [(.09, 0), (.09, .06), (.05, .09)], 6, P.gold) if k.hi else None)
    k.span(-1.23, 1.23, -.99, .99, 2.6, 2.7, P.dark, bevel=.02); k.hip(2.4, 1.96, 2.7, .5, .06, m, fascia=.05, ridge=False); k.lathe_at(0, 0, 3.16, [(.05, 0), (.07, .06), (0, .16)], 6, P.gold)
    k.span(-1.12, 1.12, -1.0, -.92, 2.17, 2.67, P.gold, bevel=.02); k.span(-1.08, 1.08, -1.012, -.93, 2.21, 2.63, P.dark); k.span(-.4, .4, .5, .62, 1.38, 2.04, d, bevel=.02); [k.beam((x, .56, .12), (x, .56, 1.4), .05, .05, P.dark, caps=False) for x in (-.34, .34)]
    [k.span(-.28 + (i % 5) * .13, -.24 + (i % 5) * .13, .485, .5, 1.5 + i // 5 * .24, 1.6 + i // 5 * .24, P.gold) for i in range(10 if k.hi else 0)]; k.lathe_at(.3, 0, 1.28, [(.09, 0), (.08, .05), (.02, .08), (0, .11)], 8 if k.hi else 5, P.gold)


@model('Prop_Stanchion', cat='street')
def stan(k): k.lathe([(.15, 0), (.15, .02), (.05, .06), (.024, .1), (.024, .88), (.045, .9), (.05, .94), (0, .98)], 8 if k.hi else 5, P.gold, crease=30)


@model('Prop_Lounger', cat='street', lods=3)
def lounge(k):
    """Sun lounger, head at -y; seat height .38."""
    if k.far: k.span(-.34, .34, -.94, .92, .26, .40, fab, skip='d'); return
    for s in (-1, 1): k.beam((s * .34, -.94, .3), (s * .34, .94, .3), .05, .06, P.white); [k.beam((s * .34, y, 0), (s * .34, y, .28), .045, .05, P.white) for y in (-.8, .8)]
    k.span(-.33, .33, -.42, .92, .31, .385, fab, bevel=.02); k.beam((0, -.42, .35), (0, -.98, .74), .66, .07, fab)
    if k.hi:
        for y in (-.1, .3, .65): k.span(-.334, .334, y - .05, y + .05, .312, .39, cream_f, skip='d')
        k.beam((0, -.8, .66), (0, -.97, .78), .5, .07, cream_f)


@model('Prop_Lifeguard', cat='street', lods=3)
def guard(k):
    if k.far: k.span(-.44, .44, -.44, .44, 0, 1.52, P.white, top=P.red); return
    for x in (-1, 1):
        for y in (-1, 1): k.beam((x * .44, y * .44, 0), (x * .34, y * .34, 1.44), .08, .08, P.white)
        k.beam((x * .41, -.4, .5), (x * .41, .4, .5), .05, .07, P.white, caps=False); k.beam((x * .37, -.3, 1.9), (x * .37, .34, 1.9), .06, .05, P.white); k.beam((x * .37, .32, 1.5), (x * .37, .32, 1.9), .05, .05, P.white)
    k.span(-.43, .43, -.4, .4, 1.43, 1.52, P.red, bevel=.02); [k.beam((-.42, -.36 - i * .02, 1.66 + i * .2), (.42, -.36 - i * .02, 1.66 + i * .2), .04, .16, P.white) for i in range(3 if k.hi else 1)]; [k.beam((-.4, .46 - i * .05, .25 + i * .3), (.4, .46 - i * .05, .25 + i * .3), .05, .05, P.white) for i in range(4 if k.hi else 2)]
    if k.hi:
        n = 10
        for i in range(n): a, b = TAU * i / n, TAU * (i + 1) / n; k.tube([(.5, .25 * math.cos(a), 1.12 + .25 * math.sin(a)), (.5, .25 * math.cos(b), 1.12 + .25 * math.sin(b))], .055, 5, P.red if i % 5 < 3 else P.white, caps=False)


@model('Prop_StuntRamp', cat='street', lods=3)
def ramp(k):
    """4.4 x 10.2 m launch deck rising toward +y on an arc that leaves the road flat and ends at 19.5 degrees; the game builds its collider from the same numbers (GtaSandboxActivities.RampTop)."""
    y0, y1 = -6.6, 3.6; R = (y1 - y0) / math.sin(math.radians(19.5)); top = lambda y: .01 + R - math.sqrt(R * R - (y - y0) ** 2); z1 = top(y1)
    d = Mat(PMETAL, '#4A5157'); n = 12 if k.hi else 6 if k.lod == 1 else 3; ys = [y0 + (y1 - y0) * i / n for i in range(n + 1)]
    k.face([(2.2, y1, 0), (-2.2, y1, 0), (-2.2, y1, z1), (2.2, y1, z1)], d.dark(.6))
    for i in range(n):
        p, q = ys[i], ys[i + 1]; k.face([(-1.98, p, top(p)), (1.98, p, top(p)), (1.98, q, top(q)), (-1.98, q, top(q))], d if i % 2 else d.dark(.85))
        for x in (-1, 1):
            w = [(x * 2.2, p, 0), (x * 2.2, q, 0), (x * 2.2, q, top(q)), (x * 2.2, p, top(p))]; k.face(w if x > 0 else w[::-1], d.dark(.75))
            if not k.far: k.beam((x * 2.09, p, top(p) + .02), (x * 2.09, q, top(q) + .02), .22, .1, P.dark if i % 2 else P.yellow, caps=i in (0, n - 1))
    if k.far: return
    for x in (-1, 1):
        for y in (-1.4, .4, 2.1): k.beam((x * 2.24, y, 0), (x * 2.24, y, top(y) - .05), .1, .06, P.galv)
    k.span(-1.98, 1.98, y1 - .3, y1 + .03, z1 - .06, z1 + .015, Mat(EMIT, '#F2A33A'))
    for i in range(4): y = -4.4 + i * 1.9; [k.face([(sx * .02, y + .42, top(y + .42) + .02), (sx * .02, y + .16, top(y + .16) + .02), (sx * .7, y - .3, top(y - .3) + .02), (sx * .7, y - .04, top(y - .04) + .02)][::1 if sx < 0 else -1][::-1], P.yellow) for sx in (-1, 1)]


@model('Prop_SpeedCam', cat='street', lods=3)
def scam(k):
    if k.far: k.cyl((0, 0, 0), (0, 0, 3.5), .09, .08, 4, P.galv, caps=''); k.span(-.29, .29, -.22, .2, 3.5, 4.24, P.yellow); return
    k.span(-.22, .22, -.22, .22, 0, .1, P.concrete, bevel=.02); k.lathe([(.1, .1), (.085, 3.5)], 8 if k.hi else 5, P.galv); k.span(-.29, .29, -.22, .2, 3.5, 4.2, P.yellow, bevel=.045); k.span(-.33, .33, -.26, .32, 4.2, 4.26, P.dark, bevel=.015); card(k, 0, .204, 3.86, .46, .5, P.dark); k.cyl((0, .2, 3.95), (0, .27, 3.95), .11, .13, 10 if k.hi else 6, steel, caps='b'); k.cyl((0, .262, 3.95), (0, .274, 3.95), .095, .095, 10 if k.hi else 6, P.glass, caps='b'); card(k, 0, .21, 3.68, .34, .09, Mat(EMIT, '#E8EEF2')); k.span(-.1, .1, .085, .16, 1.1, 1.5, P.galv, bevel=.01)


@model('Prop_NoticeBoard', cat='street', lods=3)
def notice(k):
    if k.far:
        [k.beam((x, 0, 0), (x, 0, 1.86), .09, .09, P.wood_d, caps=False) for x in (-.5, .5)]
        k.span(-.56, .56, -.06, .06, .98, 1.88, P.wood)
        return
    for x in (-.5, .5): k.beam((x, 0, 0), (x, 0, 1.86), .09, .09, P.wood_d); k.span(x - .1, x + .1, -.1, .1, 0, .08, P.concrete, skip='d')
    k.span(-.52, .52, -.045, .03, .98, 1.78, P.wood, bevel=.015); card(k, 0, .034, 1.38, .9, .66, Mat(FABRIC, '#B99463'))
    for y, s in ((-.24, 1), (.24, -1)): q = [(-.68, y, 1.8), (.68, y, 1.8), (.68, 0, 1.98), (-.68, 0, 1.98)]; q = q if s > 0 else q[::-1]; k.face(q, P.tile); (k.face(q[::-1], P.wood_d) if k.hi else None)
    for i, (x, z, w, h, c) in enumerate(((-.26, 1.46, .28, .38, '#EFEADC'), (.08, 1.52, .26, .3, '#DCE6EA'), (.32, 1.34, .2, .34, '#EED98C'), (-.02, 1.2, .24, .22, '#EFEADC'), (-.3, 1.17, .22, .14, '#D8B7A6'))): card(k, x, .04, z, w, h, Mat(PAINT, c)); [card(k, x, .043, z + h * .3 - j * .06, w * .7, .02, steel) for j in range(3 if k.hi else 0)]


@model('Street_AvenueLamp', cat='street', lods=3)
def avenue_lamp(k):
    """Galvanised avenue light. Same light point as the old model: y 1.5, z 6.07 (the night light and its glow sit there)."""
    g = Mat(PMETAL, '#8D9498')
    if k.far:
        k.cyl((0, 0, 0), (0, 0, 5.55), .10, .05, 4, g, caps='')
        k.beam((0, 0, 5.55), (0, 1.35, 6.13), .05, .05, g, caps=False)
        k.box((0, 1.45, 6.13), (.26, .58, .08), g.dark(.62))
        k.face([(-.1, 1.3, 6.09), (-.1, 1.7, 6.09), (.1, 1.7, 6.09), (.1, 1.3, 6.09)], P.lamp)
        return
    n = 10 if k.hi else 6
    k.span(-.21, .21, -.21, .21, 0, .035, g.dark(.8), bevel=.01, skip='d')
    k.lathe([(.115, .03), (.115, .95), (.085, 1.02), (.052, 5.5)], n, g, crease=30)
    k.tube([(0, 0, 5.46), (0, .05, 5.78), (0, .24, 6.0), (0, .6, 6.1), (0, 1.18, 6.13)], [.05, .046, .042, .036, .032], 8 if k.hi else 5, g)
    k.prism([(-.045, 1.08), (.045, 1.08), (.135, 1.28), (.14, 1.62), (.09, 1.76), (-.09, 1.76), (-.14, 1.62), (-.135, 1.28)], 6.095, 6.17, g.dark(.62), bottom=True)
    k.face([(-.1, 1.3, 6.09), (-.1, 1.7, 6.09), (.1, 1.7, 6.09), (.1, 1.3, 6.09)], P.lamp)
    if k.hi:
        k.span(-.05, .05, .108, .12, .32, .62, g.dark(.7), skip='b')
        [k.cyl((x, y, .03), (x, y, .065), .02, .02, 5, P.galv) for x in (-.16, .16) for y in (-.16, .16)]
        [k.span(x - .008, x + .008, 1.3, 1.66, 6.17, 6.2, g.dark(.5), skip='d') for x in (-.08, -.04, 0, .04, .08)]


@model('Street_Pylon', cat='street', lods=3)
def pylon(k):
    """28.8 m lattice pylon, arms along x. Wires hang at x 5.1 / z 17.95 and x 4.0 / z 22.45, as on the old model."""
    st = Mat(PMETAL, '#7E8689'); ins = Mat(PAINT, '#5E3A2C'); w = .13
    def half(z): return 3.2 + (.72 - 3.2) * min(1, z / 24.5)
    if k.far:
        for sx in (-1, 1):
            for sy in (-1, 1): k.beam((sx * 3.2, sy * 3.2, 0), (sx * .72, sy * .72, 24.5), .24, .24, st, caps=False); k.beam((sx * .72, sy * .72, 24.5), (0, 0, 28.8), .16, .16, st, caps=False)
        for z, reach in ((18.95, 5.6), (23.4, 4.4)): k.beam((-reach, 0, z), (reach, 0, z), .24, .24, st, caps=False)
        return
    zs = [0, 4.6, 8.6, 12.0, 14.9, 17.4, 19.6, 21.6, 23.2, 24.5]
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.span(sx * 3.2 - .45, sx * 3.2 + .45, sy * 3.2 - .45, sy * 3.2 + .45, 0, .35, P.concrete, bevel=.04, skip='d')
            k.beam((sx * 3.2, sy * 3.2, .3), (sx * .72, sy * .72, 24.5), w * 1.5, w * 1.5, st, caps=False); k.beam((sx * .72, sy * .72, 24.5), (0, 0, 28.8), w, w, st, caps=False)
    levels = list(zip(zs, zs[1:])) if k.hi else [(0, 8.6), (8.6, 14.9), (14.9, 19.6), (19.6, 24.5)]
    for z0, z1 in levels:
        a, b = half(z0), half(z1); c, d = max(z0, .35), z1; t = w * .7
        for p, q in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
            k.beam((p[0] * a, p[1] * a, c), (q[0] * b, q[1] * b, d), t, t, st, caps=False); k.beam((q[0] * a, q[1] * a, c), (p[0] * b, p[1] * b, d), t, t, st, caps=False)
            k.beam((p[0] * b, p[1] * b, d), (q[0] * b, q[1] * b, d), t, t, st, caps=False)
    for z, reach, wx in ((18.95, 5.6, 5.1), (23.4, 4.4, 4.0)):
        h, h2 = half(z), half(z + 1.0)
        for s in (-1, 1):
            tip = (s * reach, 0, z + .1)
            for y in (-1, 1):
                k.beam((s * h, y * h, z), tip, w, w, st, caps=False); k.beam((s * h2, y * h2, z + 1.0), tip, w * .8, w * .8, st, caps=False)
                if k.hi:
                    m = lambda t, up: ((s * (h + (reach - h) * t)), y * h * (1 - t), z + (1.0 - .9 * t if up else .1 * t))
                    [k.beam(m(t, i % 2), m(t + .25, not i % 2), .06, .06, st, caps=False) for i, t in enumerate((0, .25, .5, .75))]
            k.lathe_at(s * wx, 0, z - 1.0, [(.03, 0)] + [(r, .12 * i + o) for i in range(8 if k.hi else 2) for r, o in ((.11, .02), (.04, .07))] + [(.03, 1.05)], 7 if k.hi else 4, ins)
    if k.hi:
        q = [(-.35, 3.05, 2.6), (.35, 3.05, 2.6), (.35, 3.05, 3.2), (-.35, 3.05, 3.2)]; k.face(q[::-1], P.yellow); k.face(q, st)   # danger plate
