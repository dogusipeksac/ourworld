"""Everyday objects, all 24 ShopPropVisual store/carried items, all 7 auto-service hand tools,
pet companion props, job/event items, and car customization add-on parts."""
import math
from wk import *

TAU = math.tau
pet_blue = Mat(WINDOW, '#7CC4E8')
lbl_blue = Mat(PAINT, '#1B6EC2')
foil = Mat(METAL, '#D4D9DF')
china = Mat(PAINT, '#F5F2EA')
crust = Mat(PAINT, '#C47B2B')
crumb = Mat(PAINT, '#DFB06A')
brass = Mat(METAL, '#C89E3C')
velvet = Mat(FABRIC, '#1A233B')
carbon = Mat(PMETAL, '#1C1F24')


# ==============================================================================
# 1. ALL 24 SHOP & CARRIED PROPS (PlayerShoppingCart.ShopPropVisual)
# ==============================================================================
@model('Item_WaterBottle', cat='interior', lods=2, ao=0.4)
def item_water(k):
    n = 14 if k.hi else 8
    k.lathe([(.036, 0), (.042, .008), (.042, .085), (.038, .095), (.042, .105), (.042, .175), (.020, .225), (.017, .242)], n, pet_blue, crease=45)
    k.lathe([(.043, .092), (.043, .148)], n, lbl_blue)
    k.lathe([(.020, .240), (.020, .262), (0, .263)], n, lbl_blue, crease=35)


@model('Item_AyranCup', cat='interior', lods=2, ao=0.4)
def item_ayran(k):
    n = 14 if k.hi else 8; cup = Mat(PAINT, '#F4F6F8'); grn = Mat(PAINT, '#2E9458')
    k.lathe([(.032, 0), (.044, .142), (.048, .148), (.048, .152)], n, cup, crease=40)
    k.lathe([(.037, .052), (.042, .108)], n, grn)
    k.lathe([(.049, .152), (0, .155)], n, foil)


@model('Item_EnergyDrink', cat='interior', lods=2, ao=0.4)
def item_energy(k):
    n = 14 if k.hi else 8; body = Mat(PMETAL, '#182236'); neon = Mat(EMIT, '#38E07C')
    k.lathe([(.028, 0), (.034, .010), (.034, .178), (.029, .194), (.028, .198)], n, body, crease=40)
    k.lathe([(.0348, .072), (.0348, .126)], n, neon)
    k.lathe([(.028, .198), (0, .196)], n, foil)


@model('Item_TurkishTea', cat='interior', lods=2, ao=0.4)
def item_tea(k):
    n = 14 if k.hi else 8; tea = Mat(PAINT, '#8E2610'); rim = Mat(WINDOW, '#DCE8EC')
    k.lathe([(.035, 0), (.068, .008), (.072, .013), (.045, .007), (0, .007)], n, china)
    k.lathe([(.025, .008), (.032, .026), (.023, .068), (.030, .102)], n, tea)
    k.lathe([(.030, .102), (.035, .124), (.033, .125), (.028, .102)], n, rim)
    k.lathe([(.029, .102), (0, .102)], n, tea.dark(.8))
    if k.hi:
        k.span(-.056, -.036, -.01, .01, .009, .021, china)
        k.beam((.042, -.035, .014), (.052, .040, .015), .006, .003, P.chrome)


@model('Item_TurkishCoffee', cat='interior', lods=2, ao=0.4)
def item_coffee(k):
    n = 14 if k.hi else 8; foam = Mat(PAINT, '#5A351E')
    k.lathe([(.036, 0), (.068, .009), (.072, .014), (.042, .007), (0, .007)], n, china)
    k.lathe([(.026, .008), (.038, .035), (.041, .092), (.038, .092), (.035, .082)], n, china, crease=45)
    k.lathe([(.0418, .068), (.0418, .082)], n, brass)
    k.lathe([(.037, .086), (0, .088)], n, foam)
    k.tube([(.038, 0, .076), (.060, 0, .078), (.060, 0, .038), (.035, 0, .032)], .0055, 5 if k.hi else 3, brass, caps=False)


@model('Item_IceCreamCone', cat='interior', lods=2, ao=0.4)
def item_icecream(k):
    n = 12 if k.hi else 7; cone = Mat(PAINT, '#CFA05A'); van = Mat(PAINT, '#FAF2E1'); strw = Mat(PAINT, '#E87E90'); pist = Mat(PAINT, '#8FBF6A')
    k.lathe([(.005, 0), (.036, .145), (.039, .152), (0, .145)], n, cone, crease=40)
    k.blob((-.006, 0, .178), (.046, .046, .042), van, 2 if k.hi else 1, .06, seed=1)
    k.blob((.012, .006, .222), (.038, .038, .036), strw, 2 if k.hi else 1, .06, seed=2)
    if k.hi: k.blob((-.012, -.008, .248), (.026, .026, .024), pist, 1, .05, seed=3)


@model('Item_Simit', cat='interior', lods=2, ao=0.5)
def item_simit(k):
    """Braided golden sesame Turkish simit ring."""
    n, m = (20, 8) if k.hi else (10, 5)
    R, r = .074, .022
    for i in range(n):
        a0, a1 = TAU * i / n, TAU * (i + 1) / n
        tw0, tw1 = .003 * math.sin(6 * a0), .003 * math.sin(6 * a1)
        c = crust if i % 2 == 0 else crust.dark(.88)
        for j in range(m):
            b0, b1 = TAU * j / m, TAU * (j + 1) / m
            def pt(a, b, tw):
                rr = R + (r + tw) * math.cos(b)
                return (rr * math.cos(a), rr * math.sin(a), r + .003 + (r * .82) * math.sin(b))
            k.face([pt(a0, b0, tw0), pt(a1, b0, tw1), pt(a1, b1, tw1), pt(a0, b1, tw0)], c)


@model('Item_ToastSandwich', cat='interior', lods=2, ao=0.4)
def item_toast(k):
    chs = Mat(PAINT, '#F0BE3A'); sucuk = Mat(PAINT, '#9E2E24')
    k.box((0, 0, .010), (.21, .16, .016), china, bevel=.004)
    with k.at(0, 0, .018, 8):
        k.box((0, 0, .014), (.165, .125, .026), crust, bevel=.008)
        k.box((0, 0, .031), (.172, .132, .010), chs, bevel=.004)
        k.box((0, 0, .038), (.150, .110, .008), sucuk, bevel=.003)
        k.box((0, 0, .054), (.165, .125, .026), crust.dark(.94), bevel=.008)
        if k.hi:
            for x in (-.05, -.016, .018, .052):
                k.span(x - .005, x + .005, -.056, .056, .066, .0685, crust.dark(.62), skip='d')


@model('Item_CheeseOlives', cat='interior', lods=2, ao=0.5)
def item_cheese_olives(k):
    feta = Mat(PAINT, '#F5F2E6'); olv = Mat(PAINT, '#201F24'); tom = Mat(PAINT, '#C9382B')
    k.lathe([(.085, 0), (.115, .014), (.120, .020), (.090, .008), (0, .008)], 16 if k.hi else 8, china)
    k.box((-.035, .005, .038), (.082, .076, .056), feta, bevel=.006)
    k.box((-.010, -.035, .028), (.065, .042, .036), feta.dark(.96), bevel=.005)
    for ox, oy in ((.045, .028), (.065, -.005), (.035, -.032), (.060, .048), (.022, .052)):
        k.blob((ox, oy, .022), (.017, .013, .013), olv, 1, 0, seed=int(ox * 100))
    k.blob((-.055, -.045, .026), (.026, .024, .018), tom, 1, 0, seed=7)


@model('Item_FreshFruit', cat='interior', lods=2, ao=0.6)
def item_fruit(k):
    org = Mat(PAINT, '#E87E1E'); apl = Mat(PAINT, '#C42B24'); grn = Mat(PAINT, '#7FB03C')
    k.span(-.115, .115, -.092, .092, 0, .062, P.wood_l, bevel=.006, skip='t')
    k.face([(-.10, -.08, .022), (.10, -.08, .022), (.10, .08, .022), (-.10, .08, .022)], P.wood)
    fruits = ((-.055, -.035, .058, org), (.0, -.038, .058, apl), (.056, -.032, .058, grn),
              (-.048, .034, .058, apl), (.010, .036, .058, org), (.060, .032, .058, apl),
              (-.022, .0, .102, org), (.030, .004, .100, grn))
    for i, (fx, fy, fz, fm) in enumerate(fruits):
        k.blob((fx, fy, fz), .034, fm, 2 if k.hi else 1, .04, seed=i)


@model('Item_BreadLoaf', cat='interior', lods=2, ao=0.4)
def item_bread(k):
    """Turkish bakery somun ekmek with pointed ends and golden scored slash."""
    st = [(-.14, .014, .014), (-.10, .046, .044), (-.04, .064, .058), (.04, .064, .058), (.10, .046, .044), (.14, .014, .014)]
    n = 12 if k.hi else 6
    rings = [[(x, w * math.cos(TAU * i / n), .036 + h * math.sin(TAU * i / n) * (.55 if math.sin(TAU * i / n) < 0 else 1.0)) for i in range(n)] for x, w, h in st]
    for A, B in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            m = crumb if (2 <= i <= 3 and k.hi) else crust
            k.face([A[i], B[i], B[j], A[j]], m)


@model('Item_RunningShoes', cat='interior', lods=2, ao=0.5)
def item_shoes(k):
    up_m = Mat(FABRIC, '#1E7CA6'); sole_m = Mat(RUBBER, '#F2F4F6'); acc = Mat(PAINT, '#E86A2A')
    for sx, dy, rz in ((-.068, -.01, 4), (.068, .012, -5)):
        with k.at(sx, dy, 0, rz):
            k.box((0, 0, .015), (.088, .245, .028), sole_m, bevel=.010)
            k.box((0, -.025, .054), (.080, .165, .058), up_m, bevel=.018)
            k.box((0, .055, .038), (.076, .095, .034), up_m, bevel=.014)
            k.span(-.042, .042, -.04, .02, .042, .062, acc)
            if k.hi:
                for ly in (.005, .025, .045): k.span(-.028, .028, ly - .004, ly + .004, .072, .080, sole_m)


@model('Item_JacketFolded', cat='interior', lods=2, ao=0.5)
def item_jacket(k):
    """Neatly folded street jacket; tint slot 1 drives the jacket colour from PlayerFootController."""
    jkt = Mat(FABRIC, '#2B689C', 1); rib = Mat(FABRIC, '#22262C')
    k.box((0, 0, .032), (.27, .23, .058), jkt, bevel=.018)
    k.box((0, .01, .074), (.25, .20, .036), jkt, bevel=.015)
    # Folded sleeves, ribbed collar & metallic zipper track
    for sx in (-1, 1):
        with k.at(sx * .085, .015, .096, -sx * 14): k.box((0, 0, 0), (.075, .17, .026), jkt, bevel=.010)
    k.box((0, -.078, .105), (.14, .065, .032), rib, bevel=.010)
    k.span(-.007, .007, -.05, .105, .091, .096, P.chrome)


@model('Item_TurboKit', cat='interior', lods=2, ao=0.6)
def item_turbo(k):
    """Twin-scroll billet turbocharger housing with red anodized compressor inlet & braided oil line."""
    comp = Mat(METAL, '#C8CFD6'); exh = Mat(METAL, '#6E5A4F'); red_a = Mat(PMETAL, '#C42824'); hose = Mat(RUBBER, '#255E9C')
    n = 16 if k.hi else 8
    k.span(-.11, .11, -.07, .07, 0, .016, P.dark, bevel=.004)
    with k.at(-.035, 0, .105, ry=90):
        k.lathe([(.035, -.02), (.082, -.02), (.088, .015), (.082, .048), (.038, .048)], n, comp, crease=35)
        k.lathe([(.046, .048), (.052, .072), (.042, .072), (.036, .048)], n, red_a, crease=35)
    with k.at(.045, 0, .105, ry=90):
        k.lathe([(.032, -.035), (.074, -.035), (.078, 0), (.072, .032), (.032, .032)], n, exh, crease=35)
    k.cyl((-.02, 0, .105), (.04, 0, .105), .036, .036, 10, P.dark)
    k.span(.02, .09, -.035, .035, .016, .042, exh, bevel=.004)
    if k.hi: k.tube([(.0, .02, .14), (.02, .06, .165), (.06, .05, .12)], .008, 6, hose)


@model('Item_FuelCan', cat='interior', lods=2, ao=0.5)
def item_fuelcan(k):
    red_c = Mat(PMETAL, '#C42520'); sp = Mat(PAINT, '#E6BE28')
    k.box((0, 0, .135), (.21, .135, .265), red_c, bevel=.022)
    if k.hi:
        for sx in (-1, 1):
            k.beam((-.06, sx * .069, .05), (.06, sx * .069, .21), .014, .012, red_c.dark(.84))
            k.beam((.06, sx * .069, .05), (-.06, sx * .069, .21), .014, .012, red_c.dark(.84))
    k.tube([(-.075, 0, .26), (-.065, 0, .308), (.035, 0, .308), (.045, 0, .26)], .015, 6 if k.hi else 4, red_c)
    k.cyl((.068, 0, .26), (.115, 0, .335), .020, .013, 8, sp)
    k.lathe_at(.065, 0, .258, [(.026, 0), (.026, .018), (0, .02)], 8, P.dark)


@model('Item_Sunglasses', cat='interior', lods=2, ao=0.4)
def item_sunglasses(k):
    lens = Mat(WINDOW, '#141E2E')
    k.lathe([(.072, 0), (.068, .016), (.014, .022), (.011, .125)], 12 if k.hi else 6, P.dark, crease=35)
    for sx in (-1, 1):
        k.box((sx * .058, .035, .138), (.086, .010, .054), lens, bevel=.012)
        k.box((sx * .058, .035, .138), (.092, .006, .058), brass, bevel=.013)
        k.beam((sx * .102, .035, .148), (sx * .100, -.115, .132), .006, .008, brass)
    k.beam((-.018, .036, .145), (.018, .036, .145), .006, .006, brass)
    k.beam((-.095, .036, .166), (.095, .036, .166), .005, .005, brass)


@model('Item_Wristwatch', cat='interior', lods=2, ao=0.5)
def item_wristwatch(k):
    dial = Mat(PMETAL, '#122E54')
    k.box((0, 0, .042), (.155, .155, .082), velvet, bevel=.022)
    with k.at(0, .008, .092, rx=-22):
        k.tube([(.0, -.052, -.02), (.0, -.058, .015), (.0, 0, .038), (.0, .058, .015), (.0, .052, -.02)], .016, 6, P.chrome)
        k.lathe_at(0, 0, .032, [(.046, 0), (.048, .016), (.042, .020), (0, .020)], 16 if k.hi else 8, P.chrome, crease=35)
        k.lathe_at(0, 0, .051, [(.038, 0), (0, .002)], 16 if k.hi else 8, dial)
        if k.hi:
            k.beam((0, 0, .054), (.018, .014, .054), .004, .002, brass)
            k.beam((0, 0, .054), (-.008, .026, .054), .003, .002, P.white)


@model('Item_StreetCap', cat='interior', lods=2, ao=0.4)
def item_cap(k):
    nv = Mat(FABRIC, '#1A3A6E')
    k.blob((0, -.015, .058), (.108, .118, .092), nv, 2 if k.hi else 1, .03, seed=2)
    k.span(-.115, .115, -.138, .11, 0, .014, Mat(PAINT, '#14161A'), skip='td') if False else None
    # Curved stitched visor bill toward +y
    nv_d = nv.dark(.88)
    pts_l = [(-.088, .065, .032), (-.076, .172, .014), (0, .192, .018), (.076, .172, .014), (.088, .065, .032)]
    pts_u = [(-.092, .055, .048), (0, .072, .056), (.092, .055, .048)]
    k.face([pts_u[0], pts_u[1], pts_l[2], pts_l[1], pts_l[0]][::-1], nv_d)
    k.face([pts_u[1], pts_u[2], pts_l[4], pts_l[3], pts_l[2]][::-1], nv_d)
    k.face([pts_u[0], pts_l[0], pts_l[1], pts_l[2], pts_u[1]], nv.dark(.72))
    k.face([pts_u[1], pts_l[2], pts_l[3], pts_l[4], pts_u[2]], nv.dark(.72))
    k.blob((0, -.015, .148), .012, brass, 1, 0)
    k.box((0, .098, .088), (.052, .010, .026), brass, bevel=.003)


@model('Item_PerfumeBottle', cat='interior', lods=2, ao=0.4)
def item_perfume(k):
    glass = Mat(WINDOW, '#B66AC4')
    k.box((0, 0, .078), (.108, .064, .152), glass, bevel=.016)
    k.box((0, .033, .082), (.068, .005, .064), china, bevel=.002)
    k.lathe_at(0, 0, .154, [(.018, 0), (.018, .024), (.026, .028), (.026, .062), (0, .064)], 12 if k.hi else 6, brass, crease=35)


@model('Item_TechGadget', cat='interior', lods=2, ao=0.4)
def item_gadget(k):
    body = Mat(PMETAL, '#1C222B'); scr = Mat(EMIT, '#24B6C9')
    k.box((0, -.01, .012), (.14, .10, .020), body.dark(.8), bevel=.005)
    with k.at(0, .005, .072, rx=-22):
        k.box((0, 0, 0), (.235, .018, .145), body, bevel=.010)
        k.face([(.094, .010, -.058), (-.094, .010, -.058), (-.094, .010, .058), (.094, .010, .058)], scr)
        if k.hi:
            for sx in (-1, 1):
                with k.at(sx * .104, .010, .022, rx=90): k.lathe([(.009, 0), (0, .005)], 8, P.dark)


@model('Item_MedicineBox', cat='interior', lods=2, ao=0.4)
def item_medicine(k):
    red_m = Mat(PAINT, '#D4282C')
    k.box((0, 0, .062), (.185, .096, .122), P.white, bevel=.008)
    k.span(-.093, .093, -.049, .049, .096, .114, red_m)
    for fb in (-1, 1):
        y = fb * .049
        k.span(-.034, .034, *sorted((y, y + fb * .003)), .046, .064, red_m)
        k.span(-.009, .009, *sorted((y, y + fb * .003)), .021, .089, red_m)


@model('Item_PorcelainSet', cat='interior', lods=2, ao=0.5)
def item_porcelain(k):
    n = 16 if k.hi else 8
    k.lathe([(.105, 0), (.132, .012), (.136, .018), (.108, .007), (0, .007)], n, china)
    k.lathe_at(-.035, -.005, .008, [(.042, 0), (.066, .045), (.064, .095), (.038, .122), (.042, .128), (.022, .145), (0, .155)], n, china, crease=40)
    k.lathe_at(-.035, -.005, .008, [(.0655, .072), (.0655, .084)], n, brass)
    k.tube([(.025, -.005, .055), (.056, -.005, .085), (.068, -.005, .115)], [.012, .009, .006], 6 if k.hi else 4, china)
    k.tube([(-.094, -.005, .105), (-.122, -.005, .098), (-.120, -.005, .048), (-.092, -.005, .038)], .0065, 5 if k.hi else 3, brass, caps=False)
    k.lathe_at(.068, .028, .008, [(.022, 0), (.034, .052), (.031, .052), (.020, .006), (0, .006)], 12 if k.hi else 6, china)


@model('Item_BookStack', cat='interior', lods=2, ao=0.5)
def item_books(k):
    books = ((.22, .16, .038, '#234B8A', 0), (.205, .15, .035, '#A82E2E', 7), (.19, .14, .032, '#2B6E52', -6), (.175, .13, .028, '#C8962E', 4))
    z = 0
    for w, d, h, col, rz in books:
        with k.at(0, 0, z, rz):
            c = Mat(PAINT, col)
            k.box((0, 0, h / 2), (w, d, h), c, bevel=.004)
            k.box((.005, .004, h / 2), (w - .008, d - .006, h - .008), china)
        z += h


@model('Item_MealTray', cat='interior', lods=2, ao=0.5)
def item_mealtray(k):
    tray = Mat(PAINT, '#C42824'); bun = Mat(PAINT, '#D18B3E'); meat = Mat(PAINT, '#592B18'); let = Mat(PAINT, '#5BA33A'); fry = Mat(PAINT, '#E6B83A')
    k.span(-.145, .145, -.105, .105, 0, .018, tray, bevel=.006, skip='t')
    k.face([(-.132, -.092, .008), (.132, -.092, .008), (.132, .092, .008), (-.132, .092, .008)], china)
    # Sesame burger + cup with straw + golden fries carton
    n = 14 if k.hi else 7
    k.lathe_at(-.048, -.005, .008, [(.052, 0), (.056, .020), (0, .022)], n, bun)
    k.lathe_at(-.048, -.005, .028, [(.058, 0), (.058, .016), (0, .016)], n, meat)
    k.lathe_at(-.048, -.005, .043, [(.060, 0), (.056, .007), (0, .007)], n, let)
    k.lathe_at(-.048, -.005, .048, [(.056, 0), (.052, .026), (.028, .042), (0, .045)], n, bun)
    k.lathe_at(.082, -.028, .008, [(.024, 0), (.033, .115), (.035, .120), (0, .120)], 12 if k.hi else 6, china)
    k.lathe_at(.082, -.028, .008, [(.028, .045), (.031, .085)], 12 if k.hi else 6, tray)
    k.cyl((.082, -.028, .12), (.094, -.018, .165), .0035, .0035, 5, tray)
    k.box((.068, .052, .032), (.058, .038, .048), tray, bevel=.004)
    if k.hi:
        for i in range(6): k.box((.048 + i * .008, .052 + (i % 2) * .005, .062), (.007, .007, .038), fry)


# ==============================================================================
# 2. ALL 7 AUTO-SERVICE & CAR-WASH WORKSHOP HAND TOOLS (ServiceTools.cs)
#    ground=False -> grip stays at (0,0,0); forward barrel/shaft along +Y (= Unity +Z)
# ==============================================================================
@model('Tool_PressureLance', cat='interior', lods=2, ao=0.4, ground=False)
def tool_water(k):
    """High-pressure car-wash trigger gun & stainless lance; grip at (0,0,0), nozzle tip at y = +0.43."""
    grp = P.rubber; blu = Mat(PMETAL, '#1E6BB8')
    k.beam((0, -.03, -.105), (0, .005, .035), .036, .044, grp)
    k.box((0, .025, .035), (.042, .165, .052), blu, bevel=.010)
    k.beam((0, .035, -.035), (0, .055, .012), .012, .016, P.red)  # safety trigger
    k.tube([(0, -.02, -.105), (0, -.05, -.145)], .013, 6, grp)
    k.cyl((0, .105, .035), (0, .395, .012), .011, .009, 8 if k.hi else 5, P.chrome)
    with k.at(0, .395, .012, rx=-90):
        k.lathe([(.013, 0), (.020, .012), (.018, .035), (0, .035)], 10 if k.hi else 6, brass)


@model('Tool_FoamCannon', cat='interior', lods=2, ao=0.4, ground=False)
def tool_foam(k):
    """Snow-foam lance with translucent detergent reservoir bottle; grip at (0,0,0), nozzle tip at y = +0.43."""
    tool_water(k)
    bot = Mat(PAINT, '#EBF3F5')
    k.lathe_at(0, .18, .042, [(.018, 0), (.020, .022), (.052, .042), (.052, .145), (.042, .160), (0, .162)], 12 if k.hi else 6, bot, crease=35)
    k.lathe_at(0, .18, .026, [(.024, 0), (.024, .022), (0, .022)], 10, brass)


@model('Tool_SprayGun', cat='interior', lods=2, ao=0.4, ground=False)
def tool_paint(k):
    """HVLP automotive gravity-feed paint spray gun; grip at (0,0,0), air-cap nozzle at y = +0.16."""
    al = P.chrome; ano = Mat(PMETAL, '#1D68B8'); cup = Mat(PAINT, '#F2F3F0')
    k.beam((0, -.018, -.105), (0, .008, .025), .030, .040, al)
    k.box((0, .045, .032), (.034, .155, .044), al, bevel=.008)
    k.beam((0, .048, -.035), (0, .058, .022), .008, .018, ano)
    # Regulator knob at rear & air gauge at heel
    k.cyl((0, -.045, .032), (0, -.028, .032), .015, .015, 8, ano)
    k.cyl((0, -.018, -.125), (0, -.018, -.105), .016, .016, 8, brass)
    # Top white nylon gravity paint cup
    k.lathe_at(0, .052, .054, [(.014, 0), (.016, .022), (.048, .048), (.054, .142), (.058, .146), (.058, .156), (0, .158)], 14 if k.hi else 7, cup, crease=35)
    # Anodized blue air-cap horns ending at y = +0.16
    with k.at(0, .122, .032, rx=-90):
        k.lathe([(.022, 0), (.022, .022), (.016, .038), (0, .038)], 10, ano)
    for sx in (-.014, .014): k.box((sx, .152, .032), (.007, .016, .014), brass)


@model('Tool_ObdScanner', cat='interior', lods=2, ao=0.4, ground=False)
def tool_scanner(k):
    """Ruggedized OBD-II diagnostic tablet tilted for two-hand / single-hand inspection around (0,0,0)."""
    org = Mat(RUBBER, '#D95D24'); scr = Mat(EMIT, '#249EB8')
    with k.at(0, 0, 0, rx=28):
        k.box((0, 0, 0), (.182, .042, .245), org, bevel=.014)
        k.box((0, .003, 0), (.158, .044, .222), P.dark, bevel=.008)
        k.face([(.068, .026, -.022), (-.068, .026, -.022), (-.068, .026, .092), (.068, .026, .092)], scr)
        for i in range(-1, 2):
            k.box((i * .042, .025, -.072), (.028, .008, .020), org if i == 0 else P.galv, bevel=.003)
        k.cyl((0, 0, .122), (0, 0, .185), .011, .009, 6, P.rubber)


@model('Tool_WorkLamp', cat='interior', lods=2, ao=0.4, ground=False)
def tool_worklamp(k):
    """Cordless mechanic's COB LED inspection bar light; ergonomic grip at (0,0,0)."""
    yel = Mat(PMETAL, '#E0A428'); cob = Mat(EMIT, '#FFF2CC')
    with k.at(0, 0, 0, rx=20):
        k.cyl((0, 0, -.10), (0, 0, .03), .022, .024, 10 if k.hi else 6, P.rubber)
        k.box((0, 0, .135), (.046, .030, .21), yel, bevel=.008)
        k.box((0, -.004, .135), (.038, .028, .19), P.dark, bevel=.005)
        k.face([(.014, .016, .055), (-.014, .016, .055), (-.014, .016, .215), (.014, .016, .215)], cob)
        k.tube([(0, 0, .24), (0, -.015, .275), (.018, -.015, .265)], .004, 5, P.chrome)


@model('Tool_PolisherPad', cat='interior', lods=2, ao=0.4, ground=False)
def tool_pad(k):
    """Microfiber / wool detailing polisher pad with ergonomic palm backing dome; buffing face at +Y."""
    wool = Mat(FABRIC, '#F4EFE2'); back = Mat(PMETAL, '#C42B24')
    n = 16 if k.hi else 8
    with k.at(0, -.035, 0, rx=90):
        k.lathe([(.086, 0), (.088, .038), (.082, .045), (0, .045)], n, wool)
        k.lathe([(.080, 0), (.076, -.014), (.052, -.038), (0, -.042)], n, back)
    with k.at(0, -.072, 0, rx=90):
        k.lathe([(.044, 0), (.048, -.022), (.032, -.036), (0, -.038)], n, P.rubber)


@model('Tool_RatchetWrench', cat='interior', lods=2, ao=0.4, ground=False)
def tool_ratchet(k):
    """Forged chrome-vanadium reversible socket ratchet wrench; grip at (0,0,0), 17mm socket at y = +0.31."""
    k.cyl((0, -.115, 0), (0, .065, 0), .020, .022, 10 if k.hi else 6, P.rubber)
    k.cyl((0, .045, 0), (0, .070, 0), .023, .023, 10 if k.hi else 6, P.red)
    k.beam((0, .070, 0), (0, .295, 0), .022, .013, P.chrome)
    k.lathe_at(0, .310, -.016, [(.032, 0), (.034, .034), (0, .036)], 12 if k.hi else 6, P.chrome)
    k.box((0, .302, .023), (.014, .024, .008), P.dark, bevel=.002)
    # 6-point chrome socket pointing down (-Z = Unity -Y? Wait: in ServiceTools line 144-145, socket points -u = -Y in Unity = -Z in Blender!)
    k.lathe_at(0, .310, -.092, [(.019, 0), (.020, .052), (.023, .056), (.023, .078), (0, .078)], 10 if k.hi else 6, P.chrome, crease=35)


# ==============================================================================
# 3. PET COMPANION, STREET EVENT, COURIER & SANITATION PROPS
# ==============================================================================
@model('Prop_PetDoghouse', cat='street', ao=1.4, lods=2)
def pet_doghouse(k):
    """Timber A-frame doghouse (0.95 x 1.15 m) with shingled gable roof, arched doorway, bone plaque & cushion."""
    w_wall = Mat(WOOD, '#B5814E'); w_trim = Mat(WOOD, '#6E4726'); roof_m = Mat(TILE, '#8E382C')
    k.span(-.48, .48, -.58, .58, 0, .08, w_trim, bevel=.015, skip='d')
    for s in 'blr':
        with k.side(s, .88, 1.04)[0]:
            L = .88 if s == 'b' else 1.04
            k.wall(-L / 2, L / 2, .08, .66, w_wall)
    with k.side('f', .88, 1.04)[0]:
        k.wall(-.44, .44, .08, .66, w_wall, [(-.19, .19, .08, .54)])
        k.span(-.22, .22, 0, .025, .52, .58, w_trim, bevel=.008)
        k.box((0, .025, .64), (.28, .02, .09), Mat(WOOD, '#EDE5D2'), bevel=.006)
    # Pitched roof + cushion inside
    for sx in (-1, 1):
        q = [(0, -.64, 1.02), (0, .64, 1.02), (sx * .58, .64, .62), (sx * .58, -.64, .62)]
        k.face(q if sx > 0 else q[::-1], roof_m)
        k.face([(a, b, c - .035) for a, b, c in q][::-1 if sx > 0 else 1], w_trim)
    for sy in (-1, 1):
        pts = [(-.44, sy * .52, .66), (.44, sy * .52, .66), (0, sy * .52, .985)]
        k.face(pts if sy < 0 else pts[::-1], w_wall)
    k.box((0, -.05, .105), (.62, .76, .05), Mat(FABRIC, '#3A6B7C'), bevel=.02)


@model('Prop_PetBowl', cat='street', lods=1, ao=0.3)
def pet_bowl(k):
    """Stainless non-slip pet food & water twin feeder bowl."""
    n = 14
    k.lathe([(.145, 0), (.125, .068), (.108, .068), (.095, .016), (0, .016)], n, Mat(PMETAL, '#2E7DA8'), crease=35)
    k.lathe([(.098, .036), (0, .042)], n, Mat(PAINT, '#7A4F2B'))


@model('Item_PizzaBox', cat='interior', lods=1, ao=0.3)
def item_pizzabox(k):
    """Corrugated kraft courier pizza carton (0.38 x 0.38 x 0.055 m) with Italian pizzeria crest."""
    kraft = Mat(PAINT, '#E3CCA4'); red_p = Mat(PAINT, '#C42824'); grn_p = Mat(PAINT, '#2E7D47')
    k.box((0, 0, .026), (.38, .38, .052), kraft, bevel=.006)
    k.span(-.194, .194, -.194, .194, .038, .054, kraft.dark(.95), bevel=.004, skip='d')
    k.lathe_at(0, 0, .054, [(.105, 0), (0, .002)], 12, red_p)
    k.lathe_at(0, 0, .055, [(.072, 0), (0, .002)], 12, china)
    k.span(-.14, .14, -.022, .022, .054, .0565, grn_p)


@model('Item_FirstAidCase', cat='interior', lods=2, ao=0.4)
def item_firstaid(k):
    """Hard-shell emergency pharmacy courier case with red crescent/cross emblem & carry handle."""
    red_e = Mat(PMETAL, '#C92828')
    k.box((0, 0, .095), (.34, .14, .19), P.white, bevel=.018)
    k.span(-.172, .172, -.012, .012, .008, .182, P.galv)
    k.tube([(-.065, 0, .19), (-.055, 0, .235), (.055, 0, .235), (.065, 0, .19)], .011, 6, P.dark)
    for fb in (-1, 1):
        y = fb * .072
        with k.at(0, y, .095, rx=-90 * fb): k.lathe([(.052, 0), (0, .003)], 12, red_e)
        k.span(-.032, .032, *sorted((y, y + fb * .005)), .085, .105, P.white)
        k.span(-.010, .010, *sorted((y, y + fb * .005)), .063, .127, P.white)


@model('Prop_WarningTriangle', cat='street', lods=1, ao=0.3)
def warning_triangle(k):
    """Fold-out roadside reflective hazard warning triangle on weighted rubber cross-legs."""
    refl = Mat(EMIT, '#FF4B1F'); inner = Mat(PAINT, '#F5A623')
    k.box((0, 0, .014), (.44, .08, .024), P.rubber, bevel=.005)
    k.box((0, 0, .014), (.08, .38, .022), P.rubber, bevel=.005)
    tri = [(-.22, .04), (.22, .04), (0, .42)]
    for i in range(3):
        a, b = tri[i], tri[(i + 1) % 3]
        k.beam((a[0], 0, a[1]), (b[0], 0, b[1]), .038, .016, refl)
    itri = [(-.14, .09), (.14, .09), (0, .33)]
    for i in range(3):
        a, b = itri[i], itri[(i + 1) % 3]
        k.beam((a[0], 0, a[1]), (b[0], 0, b[1]), .020, .012, inner)


@model('Prop_TrashLitterBag', cat='street', lods=1, ao=0.5)
def prop_litter_bag(k):
    """Knotted black polyethylene rubbish sack resting naturally on pavement."""
    sack = Mat(RUBBER, '#1D2126'); tie = Mat(PAINT, '#C93B2B')
    k.blob((0, 0, .11), (.16, .14, .12), sack, 2, .18, seed=4)
    k.lathe_at(0, 0, .205, [(.045, 0), (.022, .025), (.052, .068), (0, .055)], 8, sack)
    k.lathe_at(0, 0, .222, [(.028, 0), (.028, .014)], 8, tie)


@model('Prop_CrushedCan', cat='street', lods=1, ao=0.3)
def prop_crushed_can(k):
    """Dented aluminium soda can lying on its side."""
    can = Mat(PMETAL, '#C93028')
    with k.at(0, 0, .032, 18, rx=88):
        k.lathe([(.031, -.06), (.034, -.04), (.024, -.005), (.027, .015), (.034, .045), (.030, .06), (0, .058)], 10, can, crease=35)
        k.lathe([(.030, -.06), (0, -.058)], 10, foil)


@model('Prop_CardboardCarton', cat='street', lods=1, ao=0.4)
def prop_carton(k):
    """Collapsed corrugated cardboard parcel box with packing tape."""
    cb = Mat(PAINT, '#B98E5A'); tape = Mat(PAINT, '#D6BA86')
    with k.at(0, 0, .032, 14):
        k.box((0, 0, 0), (.30, .23, .062), cb, bevel=.006)
        with k.at(-.07, 0, .034, ry=-12): k.box((0, 0, 0), (.14, .22, .008), cb.dark(.94))
        with k.at(.075, 0, .036, ry=9): k.box((0, 0, 0), (.14, .22, .008), cb.dark(1.04))
        k.span(-.022, .022, -.112, .112, .032, .042, tape)


# ==============================================================================
# 4. AUTOMOTIVE CUSTOMIZATION ADD-ONS (SedanVehicleController.cs, ground=False)
# ==============================================================================
@model('Mod_AeroSplitter', cat='vehicle', lods=2, ao=0.4, ground=False)
def mod_splitter(k):
    """Sculpted carbon-fibre front bumper splitter lip with side aero dive-canards & stainless tie-struts."""
    pts = [(-.86, -.12), (-.62, .08), (0, .13), (.62, .08), (.86, -.12), (.82, -.22), (0, -.14), (-.82, -.22)]
    k.prism(pts, -.022, .016, carbon, carbon)
    for sx in (-1, 1):
        # Vertical endplate winglets
        q = [(sx * .85, -.20, -.02), (sx * .87, .02, -.02), (sx * .89, -.06, .085), (sx * .85, -.22, .075)]
        k.face(q if sx > 0 else q[::-1], carbon); k.face(q[::-1 if sx > 0 else 1], carbon)
        k.cyl((sx * .38, .08, .016), (sx * .38, -.02, .105), .007, .007, 6, P.chrome)


@model('Mod_SideSkirt', cat='vehicle', lods=2, ao=0.4, ground=False)
def mod_skirt(k):
    """Sculpted carbon-fibre rocker side-skirt blade (2.32 m along Y) with rear shark-fin winglet."""
    k.box((0, 0, 0), (.095, 2.32, .048), carbon, bevel=.010)
    k.box((.018, 0, -.022), (.075, 2.36, .016), carbon.dark(.88), bevel=.004)
    for sx in (-1, 1):
        q = [(sx * .048, -1.16, -.02), (sx * .055, -.88, -.02), (sx * .062, -1.08, .095)]
        k.face(q, carbon); k.face(q[::-1], carbon)


@model('Mod_DualExhaust', cat='vehicle', lods=2, ao=0.4, ground=False)
def mod_exhaust(k):
    """Quad-tip polished chrome & burnt-titanium sport exhaust assembly (pair at x = +-0.52 m, rear toward -Y)."""
    burnt = Mat(METAL, '#5C6E9E'); inner = Mat(PAINT, '#111315')
    n = 14 if k.hi else 8
    for sx in (-1, 1):
        k.box((sx * .50, .14, .01), (.24, .18, .09), P.galv, bevel=.018)
        for dx in (-.058, .058):
            xc = sx * .50 + dx
            with k.at(xc, .05, 0, rx=90): k.lathe([(.044, 0), (.046, .14), (.042, .165)], n, P.chrome)
            with k.at(xc, -.09, 0, rx=90): k.lathe([(.046, 0), (.044, .035)], n, burnt)
            with k.at(xc, -.115, 0, rx=90): k.lathe([(.038, 0), (0, .01)], n, inner)


@model('Mod_HoodCrest', cat='vehicle', lods=1, ao=0.3, ground=False)
def mod_crest(k):
    """Sculpted gilded luxury hood ornament: laurel plinth + winged three-star emblem."""
    k.lathe([(.044, 0), (.040, .012), (.016, .020), (.012, .036)], 12, P.gold, crease=35)
    k.tube([(.048 * math.cos(TAU * i / 16), 0, .078 + .048 * math.sin(TAU * i / 16)) for i in range(17)], .0045, 5, P.gold)
    for a in (90, 210, 330):
        rad = math.radians(a)
        k.beam((0, 0, .078), (.044 * math.cos(rad), 0, .078 + .044 * math.sin(rad)), .008, .005, P.gold)


@model('Street_BuskSet', cat='street', lods=2, ao=0.6)
def street_busk_set(k):
    """Street musician busking kit: spruce/mahogany acoustic guitar on stand, tweed amp & open velvet tip case."""
    tweed = Mat(FABRIC, '#B99252'); sp = Mat(WOOD, '#D49E5A'); mah = Mat(WOOD, '#61331F'); case_m = Mat(RUBBER, '#202328')
    # Tweed busking amplifier at (-0.22, -0.05)
    k.box((-.24, -.05, .21), (.38, .24, .42), tweed, bevel=.016)
    k.face([(-.07, .072, .05), (-.41, .072, .05), (-.41, .072, .34), (-.07, .072, .34)], Mat(FABRIC, '#3A2E24'))
    k.tube([(-.30, -.05, .42), (-.29, -.05, .46), (-.19, -.05, .46), (-.18, -.05, .42)], .010, 5, P.dark)
    # Acoustic guitar tilted on A-frame stand at (+0.24, -0.02)
    for sx in (-1, 1): k.beam((.24 + sx * .14, .12, 0), (.24 + sx * .03, -.08, .48), .016, .016, P.dark)
    with k.at(.24, .02, .44, rx=-14):
        k.lathe_at(0, 0, -.14, [(.18, -.045), (.18, .045), (0, .045)], 14 if k.hi else 8, mah)
        with k.at(0, 0, -.14, rx=90):
            k.lathe([(.17, 0), (.175, .048), (0, .048)], 14 if k.hi else 8, sp)
        with k.at(0, 0, .06, rx=90):
            k.lathe([(.135, 0), (.14, .046), (0, .046)], 12 if k.hi else 7, sp)
            k.lathe([(.048, .049), (0, .049)], 10, P.dark)
        k.box((0, .025, .36), (.052, .024, .44), mah, bevel=.005)
        k.box((0, .022, .62), (.075, .018, .12), mah, bevel=.004)
    # Open guitar tip case with scattered coins & banknotes in front (+y)
    k.span(-.22, .22, .22, .48, 0, .045, case_m, bevel=.01, skip='t')
    k.face([(-.20, .24, .018), (.20, .24, .018), (.20, .46, .018), (-.20, .46, .018)], Mat(FABRIC, '#7A1F28'))
    if k.hi:
        for cx, cy in ((-.08, .32), (.04, .36), (.11, .30), (-.02, .40)):
            k.box((cx, cy, .024), (.07, .035, .006), Mat(PAINT, '#5FA076'))
            k.lathe_at(cx + .04, cy - .02, .022, [(.014, 0), (0, .003)], 6, P.gold)
