"""WorldKit stylized replacements for the 8 PolyHaven photoreal prop scans (Sheet 19).

Each model preserves the exact real-world envelope and upright pivot of the PolyHaven scan it
replaces while upgrading it to the shared single-material WK_Shared vertex-color + ray-cast AO
+ 3-LOD standard (zero rust, zero grime, zero graffiti, zero duplicate side-by-side meshes).

The other 4 PolyHaven scans (flood_lights_1k, metal_trash_can_1k, painted_wooden_bench_1k,
street_lamp_01_1k) are aliased directly in WorldKitSceneSwap.cs to existing WorldKit models
(Work_FloodLight, Street_TrashCan, Prop_Bench, Street_Lamp).
"""
import math
from wk import *
from street import card, steel, steel_l

TAU = math.tau

# Clean stylized WorldKit prop palette (WORLD_ART_BIBLE.md)
crimson    = Mat(PMETAL, '#C22B24', 2)
crimson_hi = Mat(PMETAL, '#D63A32', 2)
cream_band = Mat(PAINT,  '#EFECE3')
refl_white = Mat(PAINT,  '#F2F4F6')
refl_red   = Mat(PAINT,  '#CE2E26')
conc_clean = Mat(CONCRETE, '#BCB8AE')
conc_dark  = Mat(CONCRETE, '#98948A')
brass      = Mat(METAL,  '#C99E3C')
galv_clean = Mat(METAL,  '#B2B9BF')
galv_rib   = Mat(METAL,  '#9EA6AD')
teal_shop  = Mat(PMETAL, '#2A7874', 2)
teal_dark  = Mat(PMETAL, '#215E5B', 2)
navy_hull  = Mat(PMETAL, '#28333D')
antifoul   = Mat(PMETAL, '#8E2B25')
tyre_tread = Mat(RUBBER, '#202328')
tyre_wall  = Mat(RUBBER, '#2C3037')
oak_warm   = Mat(WOOD,   '#9C6B3E')
oak_light  = Mat(WOOD,   '#B88654')
oak_dark   = Mat(WOOD,   '#6F4928')
mat_liner  = Mat(RUBBER, '#25282E')


# ------------------------------------------------------------------ 1. Barrel_01_1k (0.564 x 0.564 x 0.880 m)
@model('Barrel_01_1k', cat='industrial', lods=3, ao=1.0)
def barrel_01(k):
    """Clean 200 L industrial crimson steel oil drum with cream center band, rolling hoops & top bungs."""
    n = 18 if k.hi else 10 if k.lod == 1 else 6
    if k.far:
        k.lathe([(.278, 0, crimson), (.280, .30, cream_band), (.280, .58, crimson), (.278, .88, crimson), (0, .88, crimson)], n, crimson, crease=32)
        return
    # Sculpted drum body with top/bottom chimes, twin stiffening hoops and cream identification band
    prof = [
        (.266, .000, P.dark),
        (.281, .006, P.dark),
        (.281, .026, crimson),
        (.272, .042, crimson),
        (.272, .275, crimson),
        (.283, .290, crimson_hi),
        (.283, .310, crimson_hi),
        (.272, .325, cream_band),
        (.272, .555, cream_band),
        (.283, .570, crimson_hi),
        (.283, .590, crimson_hi),
        (.272, .605, crimson),
        (.272, .845, crimson),
        (.282, .860, P.dark),
        (.282, .880, P.dark),
        (.262, .880, crimson.dark(.85)),
        (.258, .856, crimson.dark(.85)),
        (.000, .856, crimson.dark(.85)),
    ]
    k.lathe(prof, n, crimson, crease=28)
    # Top 2-inch & 3/4-inch bung caps + subtle recessed lid bead
    bn = 10 if k.hi else 6
    k.lathe_at(.135, .04, .856, [(.036, 0), (.036, .016), (.028, .022), (0, .022)], bn, P.chrome, crease=30)
    k.lathe_at(-.130, -.03, .856, [(.022, 0), (.022, .014), (.016, .019), (0, .019)], bn, brass, crease=30)
    if k.hi:
        # Clean industrial diamond hazard placards on both +Y and -Y of the cream band (outward wound)
        for sy in (1, -1):
            yc = sy * .274
            d1 = [(0, yc, .375), (-sy * .068, yc, .440), (0, yc, .505), (sy * .068, yc, .440)]
            d2 = [(0, yc + sy * .002, .392), (-sy * .050, yc + sy * .002, .440), (0, yc + sy * .002, .488), (sy * .050, yc + sy * .002, .440)]
            d3 = [(0, yc + sy * .004, .405), (-sy * .037, yc + sy * .004, .440), (0, yc + sy * .004, .475), (sy * .037, yc + sy * .004, .440)]
            k.face(d1, P.yellow)
            k.face(d2, P.dark)
            k.face(d3, P.yellow)


# ------------------------------------------------------------------ 2. concrete_road_barrier_1k (1.544 x 0.635 x 0.833 m)
@model('concrete_road_barrier_1k', cat='street', lods=3, ao=1.1)
def concrete_road_barrier(k):
    """Clean sculpted Turkish highway New Jersey concrete barrier with red/white reflective chevron band."""
    L = .772  # 1.544 m total length along X
    # Classic New Jersey cross-section in (y, z): width 0.634 m at base, 0.176 m at top, height 0.833 m
    if k.far:
        prof = [(-.316, 0), (-.316, .12), (-.155, .36), (-.090, .833), (.090, .833), (.155, .36), (.316, .12), (.316, 0)]
        for i in range(len(prof) - 1):
            a, b = prof[i], prof[i + 1]
            k.face([(L, a[0], a[1]), (-L, a[0], a[1]), (-L, b[0], b[1]), (L, b[0], b[1])][::-1], conc_clean)
        for s in (-1, 1):
            k.face([(s * L, y, z) for y, z in prof][::-s], conc_dark)
        for s in (-1, 1):
            k.face([(-.66, s * .115, .64), (.66, s * .115, .64), (.66, s * .100, .77), (-.66, s * .100, .77)][::s], refl_red)
        return

    # Chamfered main body (end chamfers on LOD0 for crisp stone/concrete silhouette)
    prof = [
        (-.317, .000),
        (-.317, .115),
        (-.168, .310),
        (-.105, .805),
        (-.084, .833),
        ( .084, .833),
        ( .105, .805),
        ( .168, .310),
        ( .317, .115),
        ( .317, .000),
    ]
    ch = .026 if k.hi else 0.0
    Li = L - ch
    # Main extruded length
    for i in range(len(prof) - 1):
        a, b = prof[i], prof[i + 1]
        m = conc_dark if (i in (0, 8)) else conc_clean
        k.face([(Li, a[0], a[1]), (-Li, a[0], a[1]), (-Li, b[0], b[1]), (Li, b[0], b[1])][::-1], m)
    # Beveled end collars & caps
    if k.hi:
        prof_end = [(y * .94, z * .985 if z > .05 else z) for y, z in prof]
        for s in (-1, 1):
            x_in, x_out = s * Li, s * L
            for i in range(len(prof) - 1):
                a0, b0 = prof[i], prof[i + 1]
                a1, b1 = prof_end[i], prof_end[i + 1]
                q = [(x_in, a0[0], a0[1]), (x_in, b0[0], b0[1]), (x_out, b1[0], b1[1]), (x_out, a1[0], a1[1])]
                k.face(q if s > 0 else q[::-1], conc_dark)
            k.face([(x_out, y, z) for y, z in prof_end][::-s], conc_dark)
    else:
        for s in (-1, 1):
            k.face([(s * L, y, z) for y, z in prof][::-s], conc_dark)
    # Bottom closure
    k.face([(-Li, -.317, 0), (Li, -.317, 0), (Li, .317, 0), (-Li, .317, 0)], conc_dark)

    # Recessed forklift base slots + interlocking end-key ribs
    for x in (-.42, .42):
        for s in (-1, 1):
            k.span(x - .11, x + .11, *sorted((s * .315, s * .322)), .005, .092, P.dark)
    # Twin galvanized steel crane lifting loops along the top crest
    for x in (-.46, .46):
        k.tube([(x - .055, 0, .818), (x - .050, 0, .852), (x + .050, 0, .852), (x + .055, 0, .818)], .010, 6 if k.hi else 4, steel, caps=False)

    # Crisp red-and-white reflective highway chevron band along both sloped upper faces
    # Sloped face interpolates from (y=0.168, z=0.310) to (y=0.105, z=0.805)
    def y_at(z):
        t = (z - .310) / (.805 - .310)
        return .168 + (.105 - .168) * t + .005
    z0, z1 = .605, .745
    y0, y1 = y_at(z0), y_at(z1)
    n_seg = 6 if k.hi else 4
    w_seg = 1.32 / n_seg
    for s in (-1, 1):
        for i in range(n_seg):
            xa = -.66 + i * w_seg
            xb = xa + w_seg
            mat = refl_red if i % 2 == 0 else refl_white
            q = [(xa, s * y0, z0), (xb, s * y0, z0), (xb, s * y1, z1), (xa, s * y1, z1)]
            k.face(q if s < 0 else q[::-1], mat)


# ------------------------------------------------------------------ 3. fire_hydrant_1k (0.30 x 0.30 x 0.800 m, single & centered)
@model('fire_hydrant_1k', cat='street', lods=3, ao=1.0)
def fire_hydrant(k):
    """Single clean Turkish crimson municipal cast-iron fire hydrant centered at origin (replaces twin PolyHaven mesh)."""
    n = 16 if k.hi else 10 if k.lod == 1 else 6
    if k.far:
        k.lathe([(.145, 0, crimson), (.135, .06, crimson), (.105, .54, refl_white), (.105, .60, crimson), (.115, .72, crimson), (.030, .80, brass), (0, .80, brass)], n, crimson, crease=35)
        k.cyl((-.15, 0, .50), (.15, 0, .50), .045, .045, 5, brass)
        return

    # Cast-iron flanged base, fluted hydrant barrel, reflective white municipal band, domed ribbed bonnet & pentagon nut
    prof = [
        (.148, .000, crimson.dark(.82)),
        (.148, .042, crimson.dark(.82)),
        (.122, .058, crimson),
        (.112, .085, crimson),
        (.100, .120, crimson),
        (.098, .380, crimson),
        (.114, .400, crimson_hi),
        (.114, .422, crimson_hi),
        (.106, .435, crimson),
        (.106, .545, refl_white),
        (.109, .548, refl_white),
        (.109, .602, refl_white),
        (.106, .605, crimson),
        (.126, .635, crimson_hi),
        (.126, .662, crimson_hi),
        (.104, .675, crimson),
        (.096, .718, crimson),
        (.064, .752, crimson),
        (.026, .762, brass),
        (.026, .798, brass),
        (.000, .800, brass),
    ]
    k.lathe(prof, n, crimson, crease=30)

    # Twin side 2.5" hose outlets (X axis) with brass/galvanized pentagon caps
    for sx in (-1, 1):
        with k.at(sx * .095, 0, .505, ry=sx * 90):
            k.lathe([(.044, 0, crimson), (.044, .038, crimson), (.048, .044, brass), (.048, .056, brass), (.018, .062, P.chrome), (.018, .072, P.chrome), (0, .073, P.chrome)], 10 if k.hi else 6, brass, crease=28)

    # Front main 4" steamer nozzle (+Y axis)
    with k.at(0, .092, .485, rx=-90):
        k.lathe([(.058, 0, crimson), (.058, .042, crimson), (.063, .048, brass), (.063, .062, brass), (.022, .068, P.chrome), (.022, .080, P.chrome), (0, .081, P.chrome)], 12 if k.hi else 6, brass, crease=28)

    if k.hi:
        # 6 hex flange bolts around the ground plate + 6 collar bolts under the bonnet
        for i in range(6):
            a = TAU * i / 6
            c, s = math.cos(a), math.sin(a)
            k.lathe_at(c * .130, s * .130, .042, [(.013, 0), (.013, .016), (0, .017)], 6, P.galv, smooth=False)
            k.lathe_at(c * .115, s * .115, .662, [(.010, 0), (.010, .014), (0, .015)], 6, P.galv, smooth=False)
        # 4 decorative cast-iron vertical barrel ribs
        for i in range(4):
            a = TAU * i / 4 + math.pi / 4
            k.cyl((math.cos(a) * .099, math.sin(a) * .099, .10), (math.cos(a) * .099, math.sin(a) * .099, .39), .010, .010, 5, crimson_hi, caps='')


# ------------------------------------------------------------------ 4. ocean_buoy_1k (1.06 x 0.96 x 2.65 m, z = -0.80 .. +1.85 m)
@model('ocean_buoy_1k', cat='street', lods=3, ao=1.2, ground=False)
def ocean_buoy(k):
    """Clean maritime red-and-white navigation channel buoy matching exact PolyHaven draft/freeboard."""
    n = 16 if k.hi else 10 if k.lod == 1 else 6
    if k.far:
        k.lathe([(0, -.80, antifoul), (.22, -.20, antifoul), (.50, .12, crimson), (.46, .38, crimson), (0, .42, crimson)], n, crimson, crease=32)
        k.cyl((0, 0, .38), (0, 0, 1.54), .24, .12, 4, crimson, caps='')
        k.lathe_at(0, 0, 1.54, [(.14, 0), (.11, .28), (0, .31)], 6, P.lamp)
        return

    # Counterweight ballast keel + flared flotation collar + white waterline identification stripe
    hull_prof = [
        (.000, -.805, antifoul),
        (.165, -.760, antifoul),
        (.175, -.640, antifoul),
        (.105, -.520, navy_hull),
        (.145, -.160, navy_hull),
        (.480, -.040, crimson),
        (.515,  .060, refl_white),
        (.515,  .185, refl_white),
        (.495,  .215, crimson),
        (.460,  .340, crimson),
        (.410,  .385, crimson_hi),
        (.000,  .405, crimson_hi),
    ]
    k.lathe(hull_prof, n, crimson, crease=30)

    # 4-leg tubular steel lattice daymark tower (z = 0.37 .. 1.52 m)
    r_bot, r_top = .295, .145
    z_bot, z_top = .37, 1.52
    leg_r = .024 if k.hi else .028
    for i in range(4):
        a = TAU * i / 4 + math.pi / 4
        b = TAU * ((i + 1) % 4) / 4 + math.pi / 4
        p0 = (r_bot * math.cos(a), r_bot * math.sin(a), z_bot)
        p1 = (r_top * math.cos(a), r_top * math.sin(a), z_top)
        k.cyl(p0, p1, leg_r, leg_r * .85, 6 if k.hi else 4, crimson)
        # Mid-height ring + cross braces
        zm = .94
        rm = (r_bot + r_top) * .5
        q0 = (rm * math.cos(a), rm * math.sin(a), zm)
        q1 = (rm * math.cos(b), rm * math.sin(b), zm)
        k.cyl(q0, q1, .016, .016, 5 if k.hi else 4, refl_white, caps='')
        if k.hi:
            p0b = (r_bot * math.cos(b), r_bot * math.sin(b), z_bot + .08)
            p1b = (r_top * math.cos(b), r_top * math.sin(b), z_top - .06)
            k.beam(p0, q1, .016, .016, crimson, caps=False)
            k.beam(q0, p1b, .016, .016, crimson, caps=False)

    # Lantern gallery deck + galvanized radar reflector collar + glowing warm maritime beacon
    k.lathe_at(0, 0, 1.50, [(.21, 0), (.22, .045), (.18, .055), (0, .055)], 12 if k.hi else 6, galv_clean, crease=28)
    k.lathe_at(0, 0, 1.555, [(.095, 0, P.dark), (.095, .055, P.dark), (.082, .062, P.lamp), (.082, .225, P.lamp), (.105, .235, crimson), (.080, .275, crimson), (.020, .290, P.chrome), (0, .295, P.chrome)], 12 if k.hi else 6, P.lamp, crease=28)
    if k.hi:
        # 2 mooring lifting eyes on the float deck
        for sx in (-1, 1):
            k.tube([(sx * .46, -.04, .34), (sx * .52, -.04, .42), (sx * .52, .04, .42), (sx * .46, .04, .34)], .014, 5, galv_clean, caps=False)
        # Solar panel plate on the tower mid-section
        k.box((0, .22, 1.16), (.18, .03, .22), navy_hull, bevel=.006)
        card(k, 0, .238, 1.16, .15, .18, Mat(WINDOW, '#1C3F66'), 1)


# ------------------------------------------------------------------ 5. old_tyre_1k (0.600 x 0.165 x 0.600 m, centered at origin)
@model('old_tyre_1k', cat='industrial', lods=3, ao=0.7, ground=False)
def old_tyre(k):
    """Clean stylized automotive rubber tyre with sculpted rain grooves & shoulder tread blocks (exact PolyHaven bounds)."""
    n = 24 if k.hi else 12 if k.lod == 1 else 8
    # Standing upright with axle along Y (matches PolyHaven x=-0.3..0.3, y=-0.083..0.083, z=-0.3..0.3)
    with k.at(0, 0, 0, rx=90):
        if k.far:
            prof = [
                (.180, -.072, tyre_wall), (.265, -.082, tyre_wall), (.298, -.068, tyre_tread),
                (.298,  .068, tyre_tread), (.265,  .082, tyre_wall), (.180,  .072, tyre_wall),
                (.172,  .000, tyre_tread), (.180, -.072, tyre_wall),
            ]
            k.lathe(prof, n, tyre_tread, crease=35)
            return

        # Full closed cross-section around the tyre carcass with 3 circumferential tread grooves
        prof = [
            (.182, -.068, tyre_wall),
            (.225, -.082, tyre_wall),
            (.268, -.082, tyre_wall),
            (.294, -.068, tyre_tread),
            (.299, -.058, tyre_tread),
            (.299, -.036, tyre_tread),
            (.289, -.032, P.dark),      # outer rain channel
            (.289, -.024, P.dark),
            (.300, -.020, tyre_tread),
            (.300, -.005, tyre_tread),
            (.289, -.002, P.dark),      # center rain channel
            (.289,  .002, P.dark),
            (.300,  .005, tyre_tread),
            (.300,  .020, tyre_tread),
            (.289,  .024, P.dark),      # inner rain channel
            (.289,  .032, P.dark),
            (.299,  .036, tyre_tread),
            (.299,  .058, tyre_tread),
            (.294,  .068, tyre_tread),
            (.268,  .082, tyre_wall),
            (.225,  .082, tyre_wall),
            (.182,  .068, tyre_wall),
            (.174,  .058, tyre_tread),
            (.176,  .000, tyre_tread),
            (.174, -.058, tyre_tread),
            (.182, -.068, tyre_wall),
        ]
        k.lathe(prof, n, tyre_tread, crease=28)

        # Raised shoulder tread lugs on LOD0 for crisp silhouette & shadow catch
        if k.hi:
            for i in range(18):
                a = TAU * i / 18
                with k.at(0, 0, 0, rz=math.degrees(a)):
                    for sy in (-1, 1):
                        k.box((.295, 0, sy * .050), (.014, .042, .026), tyre_wall.dark(.85))


# ------------------------------------------------------------------ 6. rollershutter_door_1k (1.44 x 0.28 x 2.40 m, single & clean)
@model('rollershutter_door_1k', cat='building', lods=3, ao=1.2)
def rollershutter_door(k):
    """Clean galvanized commercial storefront roller shutter door with overhead hood box (ZERO graffiti).
    Exterior front faces -Y (hood projects forward to y = -0.28, matching PolyHaven y = -0.299..0.001)."""
    W = .72  # 1.44 m wide, z = 0 .. 2.40 m, y = -0.28 .. 0.00
    if k.far:
        k.span(-W, W, -.28, .00, 2.04, 2.40, galv_clean)
        k.span(-W + .02, W - .02, -.15, -.03, 0, 2.04, galv_rib, skip='d')
        return

    # Overhead coiled-shutter drum hood box (z = 2.04 .. 2.40 m, overhangs forward to y = -0.28)
    k.span(-W, W, -.28, .00, 2.06, 2.40, galv_clean, bevel=.018)
    k.span(-W - .016, W + .016, -.290, .008, 2.02, 2.07, steel, bevel=.008)
    if k.hi:
        # Clean top housing fascia trim & subtle recessed stiffening ribs on -Y front
        k.span(-W + .02, W - .02, -.288, -.274, 2.34, 2.38, steel, bevel=.004)
        for z in (2.15, 2.25):
            k.span(-W + .03, W - .03, -.286, -.276, z - .010, z + .010, galv_rib.dark(.82))

    # Vertical heavy charcoal steel side guide channels (left & right jambs)
    for sx in (-1, 1):
        x0, x1 = sorted((sx * (W - .085), sx * W))
        k.span(x0, x1, -.19, -.01, 0, 2.04, steel, bevel=.010, skip='d')
        k.span(*sorted((sx * (W - .100), sx * (W - .068))), -.16, -.03, 0, 2.03, P.dark, skip='d')

    # Solid recessed dark shadow core between slats (prevents light leaks and gives deep slat contrast!)
    k.span(-W + .075, W - .075, -.115, -.055, .03, 2.03, galv_rib.dark(.62), skip='d')

    # Bold interlocking horizontal corrugated galvanized steel slats (readable on BOTH -Y front and +Y back!)
    n_slats = 15 if k.hi else 7
    z_start, z_end = .13, 2.00
    sh = (z_end - z_start) / n_slats
    for i in range(n_slats):
        za = z_start + i * sh + .006
        zb = z_start + (i + 1) * sh - .012
        zm = (za + zb) * .5
        m_main = galv_clean if i % 2 == 0 else galv_clean.dark(.94)
        # Main slat body protruding forward (-Y) & cleanly back (+Y)
        k.span(-W + .080, W - .080, -.142, -.042, za, zb, m_main, bevel=.008 if k.hi else 0)
        if k.hi:
            # Crisp raised center corrugation crown along exterior (-Y) face
            k.span(-W + .084, W - .084, -.156, -.138, zm - .018, zm + .018, galv_clean.dark(1.06), bevel=.005)

    # Weighted bottom T-bar, black rubber floor seal, bold chrome pull handles & central brass cylinder lock
    k.span(-W + .070, W - .070, -.165, -.035, .000, .034, P.rubber, skip='d')
    k.span(-W + .072, W - .072, -.168, -.032, .034, .128, steel, bevel=.010)
    for sx in (-1, 1):
        # Twin bold chrome pull handles on bottom rail (-Y front)
        k.span(sx * .34 - .085, sx * .34 + .085, -.198, -.162, .062, .096, P.chrome, bevel=.006)
        k.span(sx * .34 - .065, sx * .34 + .065, -.188, -.162, .068, .090, P.dark)
    # Central dark-steel lock housing + brass cylinder key escutcheon on exterior (-Y)
    k.span(-.068, .068, -.175, -.135, .24, .37, steel, bevel=.006)
    k.span(-.032, .032, -.184, -.168, .275, .335, brass, bevel=.005)


# ------------------------------------------------------------------ 7. tool_cart_1k (1.26 x 0.75 x 0.96 m)
@model('tool_cart_1k', cat='industrial', lods=3, ao=1.0)
def tool_cart(k):
    """Clean workshop teal/slate 2-tier rolling mechanic's service trolley with castors, drawer & push bar."""
    # Exact PolyHaven envelope: x = -0.635..+0.615 (1.25 m), y = -0.37..+0.38 (0.75 m), z = 0..0.965 m
    if k.far:
        k.span(-.54, .56, -.35, .35, .17, .26, teal_shop)
        k.span(-.54, .56, -.35, .35, .74, .87, teal_shop)
        for x in (-.50, .52):
            for y in (-.32, .32):
                k.span(x - .025, x + .025, y - .025, y + .025, .15, .85, steel, skip='td')
                k.cyl((x, y - .025, .065), (x, y + .025, .065), .065, .065, 6, P.rubber)
        return

    # 4 rubber swivel castor wheels + steel forks + mounting plates (z = 0 .. 0.175 m)
    wn = 12 if k.hi else 7
    for x in (-.46, .48):
        for y in (-.28, .28):
            k.cyl((x, y - .026, .066), (x, y + .026, .066), .066, .066, wn, P.rubber)
            k.cyl((x, y - .030, .066), (x, y + .030, .066), .028, .028, 8 if k.hi else 5, P.galv)
            k.span(x - .036, x + .036, y - .042, y + .042, .066, .162, steel, bevel=.006)
            k.span(x - .052, x + .052, y - .052, y + .052, .158, .176, P.dark)

    # 4 vertical L-profile steel corner posts
    for x in (-.52, .54):
        for y in (-.34, .34):
            k.span(x - .024, x + .024, y - .024, y + .024, .175, .865, teal_dark, bevel=.006)

    # Lower & upper raised-lip workshop trays with dark non-slip rubber liners
    def tray(z_base, lip_h):
        k.span(-.545, .565, -.365, .365, z_base, z_base + .026, teal_shop, bevel=.008)
        # 4 perimeter raised lip walls
        k.span(-.545, .565, .342, .368, z_base + .020, z_base + lip_h, teal_shop, bevel=.006)
        k.span(-.545, .565, -.368, -.342, z_base + .020, z_base + lip_h, teal_shop, bevel=.006)
        k.span(-.548, -.522, -.345, .345, z_base + .020, z_base + lip_h, teal_shop, bevel=.006)
        k.span(.542, .568, -.345, .345, z_base + .020, z_base + lip_h, teal_shop, bevel=.006)
        # Rubber anti-slip floor mat inside tray
        k.span(-.515, .535, -.335, .335, z_base + .026, z_base + .035, mat_liner, skip='d')

    tray(.175, .085)
    tray(.775, .095)

    # Under-top sliding red mechanic's drawer (z = 0.635 .. 0.772 m)
    k.span(-.48, .50, -.32, .32, .635, .772, crimson, bevel=.010)
    k.span(-.22, .24, .320, .348, .695, .722, P.chrome, bevel=.005)
    k.span(-.22, .24, -.348, -.320, .695, .722, P.chrome, bevel=.005)

    # Curved tubular chrome push handle on the -X end (reaches x = -0.64 m, z = 0.96 m)
    for sy in (-1, 1):
        k.tube([(-.545, sy * .29, .845), (-.620, sy * .29, .920), (-.638, sy * .29, .945)], .016, 8 if k.hi else 5, P.chrome, caps=False)
    k.cyl((-.638, -.305, .945), (-.638, .305, .945), .018, .018, 10 if k.hi else 6, P.dark)

    # Clean workshop props resting neatly on trays (LOD0)
    if k.hi:
        # Parts organizer case & 2 oil/spray bottles on lower shelf
        k.box((-.20, .02, .265), (.34, .24, .11), P.dark, bevel=.012)
        k.span(-.34, -.06, -.08, .12, .315, .326, P.yellow, bevel=.004)
        k.lathe_at(.28, -.10, .210, [(.038, 0, P.blue), (.038, .17, P.blue), (.024, .21, P.white), (0, .22, P.white)], 10, P.blue, crease=30)
        k.lathe_at(.38, -.06, .210, [(.036, 0, crimson), (.036, .16, crimson), (.022, .20, P.dark), (0, .21, P.dark)], 10, crimson, crease=30)
        # Side tool holster strip on +X end
        k.span(.568, .612, -.24, .24, .79, .86, steel, bevel=.006)
        # Neat wrench & socket rail on top tray liner
        k.box((.18, .05, .824), (.32, .12, .028), crimson, bevel=.005)
        k.beam((-.34, -.12, .818), (-.06, -.02, .818), .022, .010, P.chrome)
        k.beam((-.30, .14, .818), (-.04, .18, .818), .026, .012, P.chrome)


# ------------------------------------------------------------------ 8. wooden_crate_01_1k (0.824 x 0.408 x 0.350 m)
@model('wooden_crate_01_1k', cat='street', lods=3, ao=0.8)
def wooden_crate_01(k):
    """Clean beveled warm oak cargo/courier chest with forged-iron brackets, side handles & brass latch."""
    # Exact PolyHaven envelope: x = -0.412..+0.412 (0.824 m), y = -0.204..+0.204 (0.408 m), z = 0..0.350 m
    if k.far:
        k.span(-.375, .375, -.196, .196, .000, .305, oak_warm, skip='d')
        k.span(-.382, .382, -.200, .200, .305, .348, oak_light)
        return

    # Base hardwood skids (lift chest 18 mm off ground for crisp AO contact shadow)
    for x in (-.31, 0, .31):
        k.span(x - .038, x + .038, -.190, .190, .000, .020, oak_dark, bevel=.004, skip='d')

    # Main recessed planked chest body (z = 0.020 .. 0.300 m)
    k.span(-.362, .362, -.186, .186, .020, .300, oak_warm, bevel=.008)
    # Perimeter framing battens around front/back (+Y/-Y) and left/right (+X/-X) walls
    for sy in (-1, 1):
        y0, y1 = sorted((sy * .184, sy * .202))
        # Bottom & top horizontal rails
        k.span(-.374, .374, y0, y1, .022, .062, oak_light, bevel=.005)
        k.span(-.374, .374, y0, y1, .260, .298, oak_light, bevel=.005)
        # Left, center & right vertical stiles
        for x in (-.354, 0, .354):
            k.span(x - .022, x + .022, y0, y1, .060, .262, oak_light, bevel=.005)
        # Horizontal tongue-and-groove plank seams on LOD0
        if k.hi:
            for zp in (.115, .170, .225):
                k.span(-.335, .335, *sorted((sy * .184, sy * .191)), zp - .004, zp + .004, oak_dark)

    for sx in (-1, 1):
        x0, x1 = sorted((sx * .360, sx * .378))
        k.span(x0, x1, -.198, .198, .022, .062, oak_light, bevel=.005)
        k.span(x0, x1, -.198, .198, .260, .298, oak_light, bevel=.005)
        for y in (-.176, .176):
            k.span(x0, x1, y - .022, y + .022, .060, .262, oak_light, bevel=.005)

    # Fitted beveled hinged timber lid (z = 0.298 .. 0.350 m)
    k.span(-.382, .382, -.204, .204, .298, .348, oak_light, bevel=.012)
    if k.hi:
        # Lid decorative cross straps & plank grooves
        for x in (-.24, .24):
            k.span(x - .022, x + .022, -.205, .205, .342, .352, P.iron, bevel=.003)

    # Forged dark-iron L-corner reinforcement brackets (all 4 corners, bottom & top)
    for sx in (-1, 1):
        for sy in (-1, 1):
            for z0, z1 in ((.020, .068), (.254, .300)):
                k.span(*sorted((sx * .332, sx * .382)), *sorted((sy * .180, sy * .206)), z0, z1, P.iron, bevel=.003)
                k.span(*sorted((sx * .358, sx * .382)), *sorted((sy * .152, sy * .206)), z0, z1, P.iron, bevel=.003)

    # Forged-iron side carrying handles extending cleanly to x = ±0.412 m
    for sx in (-1, 1):
        k.span(*sorted((sx * .374, sx * .392)), -.062, .062, .168, .212, P.iron, bevel=.004)
        k.tube([(sx * .386, -.044, .188), (sx * .408, -.044, .135), (sx * .408, .044, .135), (sx * .386, .044, .188)], .008, 6 if k.hi else 4, P.iron, caps=False)

    # Front brass/iron toggle hasp latch (on both -Y matching PolyHaven and subtle +Y hinge tabs)
    k.span(-.024, .024, -.212, -.198, .245, .332, brass, bevel=.004)
    k.span(-.016, .016, -.216, -.204, .258, .282, P.iron, bevel=.003)
    if k.hi:
        # Rear lid iron hinges on +Y
        for x in (-.24, .24):
            k.span(x - .018, x + .018, .196, .210, .272, .326, P.iron, bevel=.003)
