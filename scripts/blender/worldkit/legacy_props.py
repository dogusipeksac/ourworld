"""WorldKit replacements for the remaining legacy Blender FBXs (Sheet 20).

Every model preserves the exact origin, footprint, height and Unity facing axis of the legacy FBX
it replaces so WorldKitSceneSwap swaps them 1:1 with zero collider or placement drift, while
bringing them onto the shared single-material WK_Shared PBR/AO/LOD standard.
"""
import math
from wk import *
from street import card, steel, steel_l

TAU = math.tau
trav = Mat(STONE, '#DDD5C4')
trav_d = Mat(STONE, '#BFB6A4')
marble = Mat(STONE, '#ECE8DE')
water_m = Mat(WINDOW, '#2A7A8C')
navy = Mat(PMETAL, '#1E3F6B')
ptt_yel = Mat(PMETAL, '#E4AE26')
pet_blue = Mat(WINDOW, '#6FBCE0')
cobalt = Mat(PMETAL, '#1D5BB5')
creosote = Mat(WOOD, '#4F3A2A')
porcelain = Mat(PAINT, '#EFECE6')
terracotta = Mat(FABRIC, '#B83C2E', 2)
cream_fab = Mat(FABRIC, '#EFE8D8')


# ------------------------------------------------------------------ 1. Gas_FuelPump (1.38 x 0.70 x 2.09 m, symmetric)
@model('Gas_FuelPump', cat='street', lods=3, ao=1.4)
def gas_fuel_pump(k):
    """Turkish petrol station multi-fuel dispenser (double-sided, exact 1.38 x 0.70 x 2.09 m)."""
    body_w = Mat(PMETAL, '#ECEAE2')
    red_b = Mat(PMETAL, '#C22B24', 2)
    grn_n = Mat(PMETAL, '#25824B')
    scr = Mat(EMIT, '#78D4B8')
    if k.far:
        k.span(-.68, .68, -.34, .34, 0, .14, P.concrete, skip='d')
        k.span(-.54, .54, -.26, .26, .14, 1.68, body_w, skip='d')
        k.span(-.64, .64, -.32, .32, 1.68, 2.08, red_b)
        return
    # Chamfered concrete island base + dark bumper skirt
    k.span(-.68, .68, -.34, .34, 0, .13, P.concrete, bevel=.035, skip='d')
    k.span(-.56, .56, -.28, .28, .13, .22, P.dark, bevel=.015, skip='d')
    # Central dispenser housing (lower cabinet + upper digital meter head)
    k.span(-.42, .42, -.24, .24, .22, 1.12, body_w, bevel=.025, skip='d')
    k.span(-.44, .44, -.25, .25, 1.12, 1.68, P.dark, bevel=.02)
    # Brushed steel side structural frame columns framing the pump body
    for sx in (-1, 1):
        k.span(sx * .52 - .075, sx * .52 + .075, -.22, .22, .18, 1.72, P.galv, bevel=.02, skip='d')
        # Outer hose-guard side bar
        k.cyl((sx * .63, -.16, .14), (sx * .63, -.16, 1.70), .022, .022, 8 if k.hi else 5, P.chrome)
        k.cyl((sx * .63, .16, .14), (sx * .63, .16, 1.70), .022, .022, 8 if k.hi else 5, P.chrome)
    # Top brand canopy crown (z = 1.68 .. 2.09 m) with illuminated price fascia stripe
    k.span(-.64, .64, -.31, .31, 1.68, 2.08, red_b, bevel=.035)
    k.span(-.60, .60, -.325, .325, 1.94, 2.01, P.yellow, bevel=.008)
    # Double-sided meter screens, card keypad & fuel nozzles on BOTH +y and -y
    for sy in (1, -1):
        y_face = sy * .253
        card(k, 0, y_face, 1.44, .68, .40, scr, sy)
        card(k, 0, y_face + sy * .004, 1.56, .62, .06, P.dark, sy)
        card(k, 0, y_face + sy * .004, 1.32, .62, .04, P.dark, sy)
        # Grade selector strip (95 Kurşunsuz / Motorin / LPG)
        for ix, cm in ((-.22, grn_n), (0, P.dark), (.22, P.blue)):
            k.span(ix - .08, ix + .08, *sorted((sy * .24, sy * .265)), 1.00, 1.10, cm, bevel=.006)
        # Lower maintenance panel seam + stripe
        card(k, 0, sy * .243, .62, .68, .58, body_w.dark(.94), sy)
        card(k, 0, sy * .246, .34, .74, .09, red_b, sy)
        if k.hi:
            # Keypad + receipt printer
            k.span(-.34, -.16, *sorted((sy * .24, sy * .268)), .78, .94, steel, bevel=.006)
            k.span(.16, .34, *sorted((sy * .24, sy * .268)), .80, .92, P.chrome, bevel=.005)
    # Dual fuel nozzle holsters + curved rubber hoses on left (-x) and right (+x) sides
    for sx, nmat in ((-1, grn_n), (1, P.dark)):
        # Recessed chrome boot
        k.span(sx * .46 - .03, sx * .46 + .03, -.14, .14, .88, 1.24, steel, bevel=.01)
        # Nozzle handle & spout tucked into boot
        k.box((sx * .49, 0, 1.06), (.07, .12, .22), nmat, bevel=.014)
        k.cyl((sx * .49, 0, 1.16), (sx * .46, 0, 1.32), .016, .012, 8 if k.hi else 5, P.chrome)
        # Draped rubber delivery hose rising to the high hose-retractor elbow
        hose_pts = [
            (sx * .52, .0, .96),
            (sx * .60, .06, .62),
            (sx * .64, .02, .44),
            (sx * .66, -.04, .68),
            (sx * .62, -.02, 1.48),
            (sx * .54, .0, 1.66),
        ]
        k.tube(hose_pts, .022, 8 if k.hi else 5, P.rubber)


# ------------------------------------------------------------------ 2. Town_Fountain (6.64 x 6.64 x 3.56 m)
@model('Town_Fountain', cat='landmark', lods=3, ao=1.6)
def town_fountain(k):
    """Sculpted Istanbul meydan 3-tier travertine & marble plaza fountain (radius 3.32 m, height 3.56 m)."""
    N = 24 if k.hi else 12 if k.lod == 1 else 8
    # Stepped travertine outer basin (r = 3.32 m, rim top z = 0.78 m)
    basin_prof = (
        [(3.32, 0), (3.32, .14), (3.12, .14), (3.08, .66), (3.20, .70), (3.20, .80), (2.78, .80), (2.74, .46), (0, .46)]
        if not k.far else
        [(3.30, 0), (3.20, .80), (2.78, .80), (2.78, .66)]
    )
    k.lathe(basin_prof, N, trav, crease=28)
    k.lathe([(2.78, .66), (0, .66)], N, water_m)
    # 3-tier sculpted marble central pedestal + catch bowls + finial (z = 0.46 .. 3.56 m)
    if k.far:
        k.lathe([(1.15, .66), (.42, 1.65), (1.18, 1.88), (.28, 2.58), (.68, 2.78), (0, 3.56)], 8, marble, crease=35)
        return
    tier_prof = [
        (1.18, .46), (1.12, .86), (.98, .92), (.46, 1.02), (.36, 1.50), (.48, 1.66),
        (1.14, 1.82), (1.20, 1.94), (1.10, 1.94), (.32, 1.82), (.26, 2.42), (.34, 2.52),
        (.68, 2.66), (.72, 2.76), (.64, 2.76), (.16, 2.68), (.13, 3.04), (.22, 3.22), (.08, 3.38), (0, 3.56)
    ]
    k.lathe(tier_prof, N if k.hi else 12, marble, crease=35)
    # Water disks in upper two catch bowls
    k.lathe([(1.10, 1.91), (.26, 1.91)], 14 if k.hi else 8, water_m)
    k.lathe([(.64, 2.73), (.14, 2.73)], 12 if k.hi else 6, water_m)
    if k.hi:
        # 8 carved stone coping pilasters around the outer rim + brass water jet nozzles
        for i in range(8):
            with k.at(0, 0, 0, i * 45):
                k.span(-.20, .20, 3.04, 3.26, .14, .84, trav_d, bevel=.025)
                k.lathe_at(0, 1.75, .66, [(.045, 0), (.038, .12), (0, .14)], 8, P.gold)
                k.lathe_at(0, .86, 1.91, [(.032, 0), (.026, .08), (0, .10)], 6, P.gold)


# ------------------------------------------------------------------ 3. Market_ManavReyonu (2.20 x 0.92 x 2.15 m, front +Y)
@model('Market_ManavReyonu', cat='street', lods=3, ao=1.2)
def market_manav(k):
    """Turkish mahalle greengrocer display stand with striped awning, wooden crates & smooth produce."""
    produce = (
        ('#C93228', .055),  # domates
        ('#E87E1E', .058),  # portakal
        ('#E4C22C', .048),  # limon
        ('#4F8C38', .052),  # yeşil biber / elma
        ('#B82C26', .054),  # kırmızı elma
        ('#5A3468', .058),  # patlıcan
    )
    if k.far:
        k.span(-1.08, 1.08, -.42, .42, 0, .96, P.wood, skip='d')
        for x in (-1.04, 1.04):
            k.beam((x, -.36, .96), (x, -.36, 2.08), .05, .05, steel, caps=False)
        k.face([(1.10, .46, 1.82), (-1.10, .46, 1.82), (-1.10, -.44, 2.14), (1.10, -.44, 2.14)], terracotta)
        return
    # Base slatted cabinet (z = 0 .. 0.84 m)
    k.span(-1.04, 1.04, -.40, .36, 0, .08, P.wood_d, skip='td')
    k.span(-1.06, 1.06, -.42, .38, .08, .78, P.wood, bevel=.02, skip='d')
    if k.hi:
        for i in range(6):
            cx = -.85 + i * .34
            card(k, cx, .384, .44, .28, .58, P.wood_d, 1)
    # Angled lower & upper produce deck shelves (sloping toward shopper at +y)
    # Lower deck (y = -0.34 .. +0.44, z = 0.94 back -> 0.78 front)
    k.face([(-1.08, .44, .78), (1.08, .44, .78), (1.08, -.34, .96), (-1.08, -.34, .96)], P.wood_l)
    k.span(-1.08, 1.08, .41, .46, .76, .88, P.wood_d, bevel=.01)
    # Rear upright steel canopy frame & upper spice/crate shelf
    for x in (-1.04, 1.04):
        k.cyl((x, -.38, .76), (x, -.38, 2.08), .028, .028, 8 if k.hi else 5, steel)
        k.beam((x, -.38, 1.24), (x, .24, 1.12), .035, .035, steel, caps=False)
        k.beam((x, -.38, 2.08), (x, .44, 1.82), .035, .035, steel, caps=False)
        k.beam((x, -.38, 1.62), (x, .16, 1.90), .028, .028, steel, caps=False)
    k.beam((-1.04, -.38, 2.08), (1.04, -.38, 2.08), .036, .036, steel)
    k.beam((-1.04, .44, 1.82), (1.04, .44, 1.82), .032, .032, steel)
    # Upper tier shelf
    k.face([(-1.02, .22, 1.12), (1.02, .22, 1.12), (1.02, -.34, 1.28), (-1.02, -.34, 1.28)], P.wood_l)
    k.span(-1.04, 1.04, .20, .25, 1.10, 1.20, P.wood_d, bevel=.008)
    # 6 lower wooden produce crates + 5 upper crates filled with smooth fruit/veg mounds
    for i in range(6):
        cx = -.88 + i * .352
        col, rad = produce[i % len(produce)]
        pm = Mat(PAINT, col)
        k.span(cx - .155, cx + .155, -.28, .38, .80, .94, P.wood_l, bevel=.008, skip='d')
        if k.hi:
            for ix in (-.085, 0, .085):
                for iy in (-.18, -.02, .14, .28):
                    z0 = .93 + (.14 - iy) * .18
                    k.blob((cx + ix, iy, z0), (rad, rad, rad * .86), pm, 1, .07, seed=i * 17 + int((ix + iy) * 100))
            # White price card clipped to front rail
            card(k, cx, .464, .82, .13, .08, P.white, 1)
        else:
            k.span(cx - .13, cx + .13, -.24, .34, .92, 1.02, pm, skip='d')
    for i in range(5):
        cx = -.78 + i * .39
        col, rad = produce[(i + 2) % len(produce)]
        pm = Mat(PAINT, col)
        k.span(cx - .165, cx + .165, -.30, .18, 1.18, 1.32, P.wood_l, bevel=.008, skip='d')
        if k.hi:
            for ix in (-.09, 0, .09):
                for iy in (-.18, -.02, .10):
                    z0 = 1.31 + (.08 - iy) * .20
                    k.blob((cx + ix, iy, z0), (rad * .92, rad * .92, rad * .82), pm, 1, .07, seed=50 + i * 19 + int((ix + iy) * 100))
        else:
            k.span(cx - .14, cx + .14, -.26, .14, 1.30, 1.39, pm, skip='d')
    # Striped scalloped fabric awning (z = 1.82 front .. 2.15 back)
    stripes = 10 if k.hi else 4
    for i in range(stripes):
        x0 = -1.10 + 2.20 * i / stripes
        x1 = -1.10 + 2.20 * (i + 1) / stripes
        fm = terracotta if i % 2 == 0 else cream_fab
        q = [(x1, .47, 1.82), (x0, .47, 1.82), (x0, -.45, 2.15), (x1, -.45, 2.15)]
        k.face(q, fm); k.face(q[::-1], fm.dark(.62))
        # Front hanging valance skirt
        v = [(x1, .47, 1.66), (x0, .47, 1.66), (x0, .47, 1.82), (x1, .47, 1.82)]
        k.face(v, fm); k.face(v[::-1], fm.dark(.65))
    # Hanging metal spring scale on LOD0
    if k.hi:
        k.cyl((.62, .18, 1.56), (.62, .18, 1.92), .010, .010, 6, P.chrome)
        k.lathe_at(.62, .18, 1.48, [(.11, .03), (.08, 0), (0, 0)], 10, P.galv)


# ------------------------------------------------------------------ 4. Sultanbeyli_SpeedBumpSign (0.84 x 0.08 x 2.66 m, front +Y)
@model('Sultanbeyli_SpeedBumpSign', cat='street', lods=3, ao=0.6)
def speed_bump_sign(k):
    """Turkish T-13a 'Kasisli Yol' triangular warning traffic sign (0.84 x 0.08 x 2.66 m, front +Y)."""
    red_s = Mat(PMETAL, '#C82222')
    wht_s = Mat(PAINT, '#F3F2EC')
    if k.far:
        k.cyl((0, 0, 0), (0, 0, 2.48), .038, .034, 5, P.galv, caps='')
        k.face([(.42, .04, 1.92), (-.42, .04, 1.92), (0, .04, 2.65)], red_s)
        k.face([(-.42, .02, 1.92), (.42, .02, 1.92), (0, .02, 2.65)], P.galv)
        return
    # Ground anchor concrete collar + smooth galvanized tubular post
    n = 12 if k.hi else 6
    k.lathe([(.11, 0), (.11, .06), (.055, .10)], n, P.concrete, crease=30)
    k.lathe([(.040, .08), (.036, 2.54), (.042, 2.56), (0, 2.59)], n, P.galv, crease=30)
    # Rear steel U-bolt mounting clamps
    for zc in (2.06, 2.34):
        k.span(-.075, .075, -.03, .035, zc - .022, zc + .022, steel, bevel=.005)
    # Thick beveled triangular metal sign plate (outer red reflective border, y = 0.025..0.045)
    y0, y1 = .024, .044
    tri_out = [(-.42, 1.92), (.42, 1.92), (0, 2.66)]
    tri_in  = [(-.31, 1.99), (.31, 1.99), (0, 2.53)]
    # Front red face, back galvanized face & extruded metal edge thickness
    k.face([(tri_out[1][0], y1, tri_out[1][1]), (tri_out[0][0], y1, tri_out[0][1]), (tri_out[2][0], y1, tri_out[2][1])], red_s)
    k.face([(tri_out[0][0], y0, tri_out[0][1]), (tri_out[1][0], y0, tri_out[1][1]), (tri_out[2][0], y0, tri_out[2][1])], P.galv.dark(.85))
    for i in range(3):
        a, b = tri_out[i], tri_out[(i + 1) % 3]
        k.face([(a[0], y0, a[1]), (a[0], y1, a[1]), (b[0], y1, b[1]), (b[0], y0, b[1])], P.galv)
    # White reflective inner triangle
    k.face([(tri_in[1][0], y1 + .004, tri_in[1][1]), (tri_in[0][0], y1 + .004, tri_in[0][1]), (tri_in[2][0], y1 + .004, tri_in[2][1])], wht_s)
    # Crisp raised black speed-bump pictogram (flat baseline + rounded speed-bump hump in center)
    yp = y1 + .008
    k.span(-.21, .21, y1 + .003, yp, 2.04, 2.075, P.dark)
    # Smooth arched double-hump / central kasis silhouette
    seg = 10 if k.hi else 5
    for hx in (-.075, .075):
        pts = [(hx - .085 + .17 * i / seg, yp, 2.075 + .085 * math.sin(math.pi * i / seg)) for i in range(seg + 1)]
        for i in range(seg):
            p0, p1 = pts[i], pts[i + 1]
            k.face([(p1[0], yp, 2.075), (p0[0], yp, 2.075), p0, p1], P.dark)


# ------------------------------------------------------------------ 5. Istanbul_FootballGoal (3.52 x 1.35 x 2.16 m, net at +Y -> Unity -Z!)
@model('Istanbul_FootballGoal', cat='street', lods=3, ao=0.8)
def football_goal(k):
    """Neighborhood mini-pitch football goal (3.52 x 2.16 m mouth at y=0, net extending to +y=1.29 -> Unity -Z)."""
    W = 1.71; H = 2.10; D_top = .52; D_bot = 1.24
    w = P.white; rd = P.red; net = Mat(FABRIC, '#DDDCD6')
    if k.far:
        for sx in (-1, 1):
            k.cyl((sx * W, 0, 0), (sx * W, 0, H), .055, .055, 6, w)
        k.cyl((-W - .05, 0, H), (W + .05, 0, H), .055, .055, 6, w)
        k.beam((-W, D_bot, .04), (W, D_bot, .04), .05, .05, P.galv, caps=False)
        return
    n = 10 if k.hi else 6
    # Front tubular goalposts + crossbar + corner elbow sleeves
    for sx in (-1, 1):
        k.cyl((sx * W, 0, 0), (sx * W, 0, H), .052, .052, n, w)
        # Subtle red painted upper-post band (matches Turkish street goal look)
        k.cyl((sx * W, 0, H - .32), (sx * W, 0, H - .12), .055, .055, n, rd)
        # Ground socket flange
        k.lathe_at(sx * W, 0, 0, [(.09, 0), (.09, .03), (.056, .06)], n, steel)
        # Rear curved galvanized steel net-support frame (top bar -> sloped back -> ground skid)
        k.tube([(sx * W, 0, H), (sx * W, D_top, H - .04), (sx * W, D_bot, .04), (sx * W, 0, .04)], .028, 8 if k.hi else 5, P.galv)
        # Diagonal side stiffener strut
        k.beam((sx * W, 0, .95), (sx * W, D_bot * .72, .04), .024, .024, P.galv, caps=False)
    k.cyl((-W - .05, 0, H), (W + .05, 0, H), .052, .052, n, w)
    k.cyl((-W, D_top, H - .04), (W, D_top, H - .04), .024, .024, 6, P.galv)
    k.cyl((-W, D_bot, .04), (W, D_bot, .04), .030, .030, 6, P.galv)
    # Taut braided white football net (back wall, roof, and left/right triangles)
    cols = 14 if k.hi else 7
    rows = 8 if k.hi else 4
    t_beam = .012 if k.hi else .015
    for i in range(1, cols):
        x = -W + 2 * W * i / cols
        k.beam((x, 0, H), (x, D_top, H - .04), t_beam, t_beam, net, caps=False)
        k.beam((x, D_top, H - .04), (x, D_bot, .04), t_beam, t_beam, net, caps=False)
    for j in range(1, rows):
        u = j / rows
        y = D_top + (D_bot - D_top) * u
        z = (H - .04) * (1 - u) + .04 * u
        k.beam((-W, y, z), (W, y, z), t_beam, t_beam, net, caps=False)
        for sx in (-1, 1):
            k.beam((sx * W, 0, z), (sx * W, y, z), t_beam, t_beam, net, caps=False)
    if k.hi:
        for i in range(1, 5):
            y_r = D_top * i / 5
            k.beam((-W, y_r, H - .04 * i / 5), (W, y_r, H - .04 * i / 5), t_beam, t_beam, net, caps=False)
        for sx in (-1, 1):
            for j in range(1, 5):
                yb = D_bot * j / 5
                ztop = H - .04 if yb <= D_top else (H - .04) * (1 - (yb - D_top) / (D_bot - D_top))
                k.beam((sx * W, yb, .04), (sx * W, yb, max(.08, ztop)), t_beam, t_beam, net, caps=False)


# ------------------------------------------------------------------ 6. Istanbul_WaterJug (0.31 x 0.29 x 0.52 m, handle at -X to match root_rz=0)
@model('Istanbul_WaterJug', cat='street', lods=3, ao=0.5)
def water_jug(k):
    """19L Turkish polycarbonate 'Damacana' water carboy with molded side handle & blue tamper cap."""
    n = 18 if k.hi else 10 if k.lod == 1 else 7
    if k.far:
        k.lathe([(.135, 0), (.140, .34), (.040, .46), (.035, .52), (0, .52)], 7, pet_blue, crease=40)
        return
    # Ribbed polycarbonate body + smooth shoulder + neck
    prof = [
        (.122, 0), (.138, .016), (.140, .115),
        (.131, .128), (.140, .142), (.140, .225),
        (.131, .238), (.140, .252), (.140, .325),
        (.124, .372), (.072, .418), (.036, .450),
        (.036, .486), (.041, .492), (.036, .496)
    ]
    k.lathe(prof, n, pet_blue, crease=45)
    # Crisp white-and-blue spring water band label
    k.lathe([(.142, .152), (.142, .218)], n, P.white)
    k.lathe([(.143, .165), (.143, .185)], n, cobalt)
    # Cobalt blue sealed tamper cap
    k.lathe([(.038, .488), (.038, .518), (.032, .522), (0, .522)], n, cobalt, crease=35)
    # Molded ergonomic side carry handle (at -x to align with root_rz=0 legacy FBX)
    k.tube([(-.132, 0, .295), (-.165, 0, .282), (-.168, 0, .185), (-.132, 0, .165)], .014, 7 if k.hi else 4, pet_blue)


# ------------------------------------------------------------------ 7. Sultanbeyli_PowerPole_Steel (1.45 x 0.42 x 8.80 m)
@model('Sultanbeyli_PowerPole_Steel', cat='street', lods=3, ao=1.6)
def power_pole_steel(k):
    """Turkish galvanized steel lattice street utility pole (8.80 m, wire cross-arm at z=8.35 m)."""
    st = Mat(PMETAL, '#7D858A')
    st_d = Mat(PMETAL, '#5E666B')
    if k.far:
        k.beam((0, 0, 0), (0, 0, 8.75), .30, .26, st, caps=False)
        k.beam((-.72, 0, 8.32), (.72, 0, 8.32), .10, .10, st, caps=False)
        return
    # Chamfered concrete plinth base
    k.span(-.22, .22, -.20, .20, 0, .48, P.concrete, bevel=.03, skip='d')
    # Four tapered corner lattice chords (base +-0.17 -> top +-0.09)
    hx0, hy0, hx1, hy1 = .17, .15, .085, .085
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.beam((sx * hx0, sy * hy0, .46), (sx * hx1, sy * hy1, 8.78), .042, .042, st, caps=False)
    # Lattice X-bracing bays up the mast
    bays = 10 if k.hi else 5
    for i in range(bays):
        t0, t1 = i / bays, (i + 1) / bays
        z0, z1 = .48 + 8.20 * t0, .48 + 8.20 * t1
        x0, y0 = hx0 + (hx1 - hx0) * t0, hy0 + (hy1 - hy0) * t0
        x1, y1 = hx0 + (hx1 - hx0) * t1, hy0 + (hy1 - hy0) * t1
        for sy in (-1, 1):
            k.beam((-x0, sy * y0, z0), (x1, sy * y1, z1), .024, .024, st_d, caps=False)
            k.beam((x0, sy * y0, z0), (-x1, sy * y1, z1), .024, .024, st_d, caps=False)
        for sx in (-1, 1):
            k.beam((sx * x0, -y0, z0), (sx * x1, y1, z1), .024, .024, st_d, caps=False)
            k.beam((sx * x0, y0, z0), (sx * x1, -y1, z1), .024, .024, st_d, caps=False)
        if k.hi:
            k.beam((-x1, -y1, z1), (x1, -y1, z1), .024, .024, st_d, caps=False)
            k.beam((-x1, y1, z1), (x1, y1, z1), .024, .024, st_d, caps=False)
    # Top steel cap + double cross-arm with diagonal stays at z = 8.22..8.36 m
    k.span(-.11, .11, -.11, .11, 8.74, 8.80, st_d)
    for dy in (-.08, .08):
        k.span(-.73, .73, dy - .03, dy + .03, 8.24, 8.35, st_d, bevel=.008)
    for sx in (-1, 1):
        k.beam((sx * .10, 0, 7.62), (sx * .56, 0, 8.25), .030, .030, st_d, caps=False)
    # 3 ribbed porcelain pin insulators aligned with wire Z/X spacing
    for ix in (-.62, 0, .62):
        k.cyl((ix, 0, 8.35), (ix, 0, 8.48), .016, .016, 6, steel)
        k.lathe_at(ix, 0, 8.46, [(.055, 0), (.062, .03), (.035, .06), (.058, .09), (.042, .14), (0, .16)], 10 if k.hi else 6, porcelain, crease=35)
    # Yellow hazard band + utility junction box at eye level
    if k.hi:
        k.span(-.16, .16, -.15, .15, 2.15, 2.48, P.yellow)
        k.span(-.14, .14, .13, .21, 1.55, 1.98, P.galv, bevel=.012)


# ------------------------------------------------------------------ 8. Sultanbeyli_PowerPole_Wood (1.35 x 0.28 x 8.70 m)
@model('Sultanbeyli_PowerPole_Wood', cat='street', lods=3, ao=1.4)
def power_pole_wood(k):
    """Creosote-treated timber neighborhood utility pole (8.70 m, insulators at z=7.65 & 8.35 m)."""
    if k.far:
        k.cyl((0, 0, 0), (0, 0, 8.68), .14, .095, 5, creosote, caps='b')
        k.beam((-.66, 0, 8.24), (.66, 0, 8.24), .08, .08, steel, caps=False)
        return
    n = 12 if k.hi else 6
    # Concrete base boot + steel clamp collar + smooth tapered timber trunk
    k.lathe([(.14, 0), (.14, .35), (.13, .42)], n, P.concrete, crease=30)
    k.lathe([(.135, .36), (.125, 2.5), (.105, 6.0), (.092, 8.62)], n, creosote, crease=35)
    k.lathe([(.102, 8.60), (.098, 8.65), (0, 8.70)], n, P.galv, crease=25)
    # Steel mounting bands around upper timber
    for zb in (7.10, 7.62, 8.22):
        k.lathe([(.106, zb - .03), (.106, zb + .03)], n, steel)
    # Main upper steel cross-arm + lower secondary cross-arm + angled steel braces
    k.span(-.68, .68, -.09, .09, 8.18, 8.28, steel, bevel=.008)
    k.span(-.52, .52, -.07, .07, 7.58, 7.66, steel, bevel=.006)
    for sx in (-1, 1):
        k.beam((sx * .09, 0, 7.72), (sx * .48, 0, 8.20), .026, .026, steel, caps=False)
    # Porcelain pin insulators
    for ix in (-.58, 0, .58):
        k.cyl((ix, 0, 8.28), (ix, 0, 8.38), .015, .015, 6, P.galv)
        k.lathe_at(ix, 0, 8.36, [(.052, 0), (.058, .03), (.034, .06), (.054, .09), (.038, .14), (0, .16)], 8 if k.hi else 5, porcelain, crease=35)
    if k.hi:
        for ix in (-.42, .42):
            k.lathe_at(ix, 0, 7.66, [(.040, 0), (.044, .03), (.030, .08), (0, .10)], 6, porcelain)


# ------------------------------------------------------------------ 9. Town_Mailbox (0.44 x 0.44 x 1.55 m, front +Y)
@model('Town_Mailbox', cat='street', lods=3, ao=0.8)
def town_mailbox(k):
    """Turkish street postbox on cast-iron pedestal (0.44 x 0.44 x 1.55 m, mail slot facing +Y)."""
    if k.far:
        k.cyl((0, 0, 0), (0, 0, .92), .10, .07, 6, P.iron)
        k.span(-.21, .21, -.18, .22, .92, 1.54, navy)
        return
    n = 12 if k.hi else 6
    # Cast-iron fluted pedestal & anchor flange
    k.lathe([(.19, 0), (.19, .05), (.14, .10), (.085, .20), (.072, .86), (.12, .92)], n, P.iron, crease=30)
    # Postbox cabinet with curved barrel-vaulted crown roof (z = 0.92 .. 1.55 m)
    k.span(-.21, .21, -.18, .20, .92, 1.38, navy, bevel=.025, skip='t')
    # Smooth arched vaulted hood (cyl along Y)
    with k.at(0, .01, 1.38, rx=90):
        k.cyl((0, 0, -.20), (0, 0, .20), .21, .21, 14 if k.hi else 8, navy)
    # Front rain visor brow over recessed letter slot (+Y)
    k.span(-.19, .19, .19, .25, 1.32, 1.37, navy.dark(.85), bevel=.008)
    k.span(-.15, .15, .185, .215, 1.24, 1.31, P.dark)
    k.span(-.14, .14, .205, .224, 1.28, 1.31, ptt_yel, bevel=.004)  # brass/yellow mail flap
    # Yellow PTT stripe + white pickup schedule plate
    card(k, 0, .204, 1.13, .34, .09, ptt_yel, 1)
    card(k, 0, .204, 1.00, .24, .11, P.white, 1)
    if k.hi:
        k.lettering(0, 1.13, .22, .06, .208, navy, 'PTT')
        k.span(-.18, .18, -.19, -.175, .96, 1.34, navy.dark(.82))  # rear service door


# ------------------------------------------------------------------ 10. Street_Lamp (0.43 x 1.65 x 5.17 m, arm at -Y to match root_rz=0!)
@model('Street_Lamp', cat='street', lods=3, ao=1.2)
def street_lamp(k):
    """Dark-graphite curved swan-neck municipal streetlamp (5.17 m; arm toward -Y -> Unity +Z)."""
    g = Mat(PMETAL, '#353A40')
    g_l = Mat(PMETAL, '#586068')
    if k.far:
        k.cyl((0, 0, 0), (0, 0, 4.65), .10, .05, 5, g, caps='')
        k.beam((0, 0, 4.65), (0, -1.25, 5.10), .05, .05, g, caps=False)
        k.box((0, -1.24, 5.10), (.26, .48, .10), g_l)
        return
    n = 10 if k.hi else 6
    # Anchor base + fluted lower pedestal + tapered shaft
    k.lathe([(.21, 0), (.21, .05), (.15, .10), (.14, .75), (.095, .84), (.056, 4.52)], n, g, crease=30)
    if k.hi:
        k.span(-.045, .045, -.148, -.136, .28, .58, g_l, skip='f')
        for sx in (-.16, .16):
            for sy in (-.16, .16):
                k.cyl((sx, sy, .04), (sx, sy, .075), .018, .018, 5, P.galv)
    # Curved cantilevered swan-neck arm toward -Y (reaches y = -1.42 m, z = 5.15 m)
    k.tube([(0, 0, 4.48), (0, -.08, 4.82), (0, -.32, 5.04), (0, -.74, 5.13), (0, -1.08, 5.13)],
           [.054, .048, .042, .036, .032], 8 if k.hi else 5, g)
    # Sculpted modern luminaire housing + warm glowing underside LED panel
    k.prism([(-.05, -.96), (.05, -.96), (.14, -1.16), (.14, -1.38), (.08, -1.43), (-.08, -1.43), (-.14, -1.38), (-.14, -1.16)],
            5.06, 5.16, g_l, bottom=True)
    k.face([(-.10, -1.36, 5.056), (.10, -1.36, 5.056), (.10, -1.12, 5.056), (-.10, -1.12, 5.056)], P.lamp)
    if k.hi:
        for fx in (-.07, -.035, 0, .035, .07):
            k.span(fx - .007, fx + .007, -1.36, -1.12, 5.16, 5.185, g, skip='d')


# ------------------------------------------------------------------ 11. Street_TrashCan (0.50 x 0.46 x 0.91 m)
@model('Street_TrashCan', cat='street', lods=3, ao=0.8)
def street_trash_can(k):
    """Istanbul municipal steel & oak-slat cylindrical litter bin with domed rain hood (0.91 m)."""
    teal_m = Mat(PMETAL, '#276468')
    if k.far:
        k.lathe([(.22, 0), (.23, .64), (.20, .78), (.24, .82), (0, .91)], 7, teal_m, crease=30)
        return
    n = 14 if k.hi else 8
    # Cast-iron base ring + dark inner waste drum
    k.lathe([(.23, 0), (.23, .05), (.20, .08)], n, P.iron, crease=28)
    k.lathe([(.195, .07), (.205, .64), (.190, .64), (.190, .58)], n, P.dark, crease=30)
    # Two horizontal brushed chrome tension rings
    for zr in (.18, .54):
        k.lathe([(.226, zr - .018), (.226, zr + .018)], n, P.chrome)
    # Vertical oak/teal cladding slats around cylinder
    slats = 12 if k.hi else 8
    for i in range(slats):
        a = TAU * i / slats
        with k.at(0, 0, 0, math.degrees(a)):
            k.span(-.036, .036, .198, .222, .08, .63, teal_m if i % 2 == 0 else P.wood, bevel=.005 if k.hi else 0)
    # Twin side hood-support struts + smooth domed cast-iron canopy lid (z = 0.78 .. 0.91 m)
    for sx in (-1, 1):
        k.span(sx * .21 - .022, sx * .21 + .022, -.025, .025, .60, .80, P.iron, bevel=.004)
    k.lathe([(.245, .78), (.245, .805), (.21, .845), (.13, .89), (.06, .908), (0, .91)], n, P.iron, crease=35)
    # Brass cigarette stubber plate on crown
    if k.hi:
        k.lathe([(.075, .906), (.075, .915), (0, .916)], 8, P.chrome)


# ------------------------------------------------------------------ 12. Traffic_Light_Pole (X=[-0.24..1.31], Y=[-0.34..0.23], Z=[0..5.52])
@model('Traffic_Light_Pole', cat='street', lods=3, ao=1.2)
def traffic_light_pole(k):
    """Galvanized cantilever traffic signal mast with 3-aspect hooded housing aligned to live bulbs."""
    if k.far:
        k.cyl((0, 0, 0), (0, 0, 5.48), .12, .08, 6, P.galv, caps='b')
        k.beam((0, 0, 5.20), (1.28, 0, 5.20), .12, .12, P.galv, caps=False)
        k.span(.82, 1.28, -.16, .16, 4.24, 5.30, P.dark)
        return
    n = 12 if k.hi else 6
    # Anchor flange + tapered steel pole
    k.lathe([(.23, 0), (.23, .06), (.15, .12), (.135, .85), (.105, 5.46), (.115, 5.48), (0, 5.52)], n, P.galv, crease=30)
    # Cantilever overhead arm reaching x = 1.28 m at z = 5.22 m + gusset brace
    k.cyl((0, 0, 5.22), (1.26, 0, 5.22), .070, .055, 8 if k.hi else 5, P.galv)
    k.beam((.08, 0, 4.72), (.68, 0, 5.20), .055, .055, P.galv, caps=False)
    # 3-aspect black traffic signal box centered at x = 1.05 m (bulbs sit at z = 4.45, 4.75, 5.05, y = +0.15)
    k.span(.86, 1.24, -.16, .10, 4.26, 5.26, P.dark, bevel=.025)
    # High-visibility Turkish white reflective backing plate behind signal box
    k.span(.80, 1.30, -.18, -.15, 4.20, 5.32, P.white, bevel=.012)
    # 3 recessed dark lens wells + curved top sun-visors facing +Y (Unity -Z)
    for zl in (4.45, 4.75, 5.05):
        with k.at(1.05, .10, zl, rx=-90):
            k.lathe([(.115, 0), (.115, .02), (.095, .02), (.095, .005)], 12 if k.hi else 6, steel)
        # Curved upper visor hood over each lens
        segs = 8 if k.hi else 4
        r_v = .118
        for i in range(segs):
            a0 = math.pi * i / segs
            a1 = math.pi * (i + 1) / segs
            x0, z0 = 1.05 + r_v * math.cos(a0), zl + r_v * math.sin(a0)
            x1, z1 = 1.05 + r_v * math.cos(a1), zl + r_v * math.sin(a1)
            q = [(x1, .10, z1), (x0, .10, z0), (x0, .23, z0 - .02), (x1, .23, z1 - .02)]
            k.face(q, P.dark); k.face(q[::-1], P.dark.dark(.7))
    # Pole access hatch on LOD0
    if k.hi:
        k.span(-.05, .05, .125, .142, .45, .82, steel, skip='b')


# ------------------------------------------------------------------ 13. Work_FloodLight (0.76 x 0.70 x 2.16 m, front +Y)
@model('Work_FloodLight', cat='street', lods=3, ao=0.9)
def work_flood_light(k):
    """Portable jobsite telescoping tripod dual LED work floodlight (2.15 m, facing +Y)."""
    yel_s = Mat(PMETAL, '#E8AE1E')
    if k.far:
        for i in range(3):
            a = TAU * i / 3 + .3
            k.beam((.36 * math.cos(a), .36 * math.sin(a), 0), (0, 0, .95), .035, .035, P.dark, caps=False)
        k.cyl((0, 0, .75), (0, 0, 1.90), .028, .022, 5, P.chrome)
        k.span(-.32, .32, -.06, .12, 1.88, 2.14, yel_s)
        return
    # Folding steel tripod legs + rubber feet + central sliding collar & struts
    for i in range(3):
        a = TAU * i / 3 + .35
        fx, fy = .37 * math.cos(a), .37 * math.sin(a)
        k.beam((fx, fy, .02), (0, 0, .96), .032, .032, P.dark)
        k.lathe_at(fx, fy, 0, [(.032, 0), (.028, .04), (0, .045)], 6, P.rubber)
        k.beam((fx * .56, fy * .56, .42), (0, 0, .58), .018, .018, steel, caps=False)
    k.lathe_at(0, 0, .54, [(.052, 0), (.052, .09), (.036, .10)], 10 if k.hi else 6, yel_s)
    k.lathe_at(0, 0, .92, [(.052, 0), (.052, .10), (.034, .12)], 10 if k.hi else 6, yel_s)
    # Telescoping chrome vertical column with clamp rings
    k.cyl((0, 0, .58), (0, 0, 1.42), .026, .026, 10 if k.hi else 6, P.dark)
    k.cyl((0, 0, 1.40), (0, 0, 1.88), .019, .019, 10 if k.hi else 6, P.chrome)
    k.lathe_at(0, 0, 1.38, [(.038, 0), (.038, .07), (.026, .08)], 8, yel_s)
    # Safety-yellow T-bar crossbar + foam carry handle
    k.span(-.32, .32, -.035, .035, 1.84, 1.91, yel_s, bevel=.012)
    # Twin tilted work-floodlight housings facing +Y
    for sx in (-.19, .19):
        k.beam((sx, 0, 1.90), (sx, 0, 1.98), .026, .026, P.dark)
        with k.at(sx, .02, 2.04, rx=-12):
            k.box((0, -.03, 0), (.24, .11, .19), yel_s, bevel=.018)
            k.span(-.105, .105, .022, .038, -.08, .08, P.dark)
            card(k, 0, .040, 0, .185, .135, P.lamp, 1)
            if k.hi:
                # Rear cooling fins + black protective cage bars
                for iz in (-.05, 0, .05):
                    k.span(-.09, .09, -.095, -.082, iz - .007, iz + .007, P.dark)
                for ix in (-.06, 0, .06):
                    k.beam((ix, .046, -.075), (ix, .046, .075), .006, .006, P.iron, caps=False)


# ------------------------------------------------------------------ 14. Shipping_Container (3.22 x 8.52 x 3.00 m, long along Y = Unity Z)
@model('Shipping_Container', cat='street', lods=3, ao=2.2)
def shipping_container(k):
    """Full-size corrugated steel ISO cargo container (3.22 x 8.52 x 3.00 m, tint slot 2)."""
    body = Mat(PMETAL, '#A84232', 2)
    body_d = Mat(PMETAL, '#8A3326', 2)
    frame = Mat(PMETAL, '#7A2C21', 2)
    hx, hy, H = 1.60, 4.25, 3.00
    if k.far:
        k.span(-hx, hx, -hy, hy, 0, H, body, skip='d')
        return
    # Heavy steel corner posts, top/bottom structural rails & cast twist-lock corner blocks
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.span(sx * hx - .14 * (sx > 0), sx * hx + .14 * (sx < 0),
                   sy * hy - .16 * (sy > 0), sy * hy + .16 * (sy < 0),
                   0, H, frame, skip='d')
            for zb in (0, H - .18):
                k.span(sx * hx - .16 * (sx > 0), sx * hx + .16 * (sx < 0),
                       sy * hy - .18 * (sy > 0), sy * hy + .18 * (sy < 0),
                       zb, zb + .18, P.dark)
    # Top & bottom longitudinal side headers and end headers
    for sx in (-1, 1):
        x0, x1 = (hx - .14, hx) if sx > 0 else (-hx, -hx + .14)
        k.span(x0, x1, -hy + .16, hy - .16, 0, .18, frame, skip='d')
        k.span(x0, x1, -hy + .16, hy - .16, H - .18, H, frame)
    for sy in (-1, 1):
        y0, y1 = (hy - .16, hy) if sy > 0 else (-hy, -hy + .16)
        k.span(-hx + .14, hx - .14, y0, y1, 0, .18, frame, skip='d')
        k.span(-hx + .14, hx - .14, y0, y1, H - .18, H, frame)
    # Inner core box recessed slightly inside the outer rails
    k.span(-hx + .09, hx - .09, -hy + .10, hy - .10, .16, H - .10, body_d, skip='d')
    # Corrugated vertical steel side wall ribs & roof ribs
    n_side = 22 if k.hi else 10
    for i in range(n_side):
        yc = -hy + .34 + (2 * hy - .68) * i / max(1, n_side - 1)
        for sx in (-1, 1):
            x0, x1 = (hx - .10, hx - .02) if sx > 0 else (-hx + .02, -hx + .10)
            k.span(x0, x1, yc - .09, yc + .09, .18, H - .18, body, skip='td')
        k.span(-hx + .16, hx - .16, yc - .08, yc + .08, H - .10, H - .02, body, skip='d')
    # Closed rear wall (-Y) corrugation
    n_end = 8 if k.hi else 4
    for i in range(n_end):
        xc = -hx + .30 + (2 * hx - .60) * i / max(1, n_end - 1)
        k.span(xc - .08, xc + .08, -hy + .02, -hy + .10, .18, H - .18, body, skip='td')
    # Front double cargo doors (+Y) with dark rubber gasket seams & 4 chrome cam-locking rods
    k.span(-.03, .03, hy - .11, hy - .06, .18, H - .18, P.rubber)
    for sx in (-1, 1):
        k.span(sx * .06 if sx > 0 else -hx + .18, hx - .18 if sx > 0 else sx * .06,
               hy - .10, hy - .04, .22, H - .22, body, bevel=.012 if k.hi else 0)
        for rx in (sx * .46, sx * 1.08):
            k.cyl((rx, hy - .015, .20), (rx, hy - .015, H - .20), .022, .022, 6 if k.hi else 4, P.chrome)
            if k.hi:
                k.span(rx - .05, rx + .05, hy - .04, hy + .01, 1.15, 1.24, P.dark)
    # Forklift pockets in lower sill on LOD0
    if k.hi:
        for sx in (-1, 1):
            for yf in (-1.05, 1.05):
                card(k, sx * (hx + .004), yf, .09, .34, .11, P.dark, sx) if False else k.span(
                    sx * (hx - .02) if sx > 0 else -hx - .004,
                    hx + .004 if sx > 0 else -hx + .02,
                    yf - .17, yf + .17, .03, .14, P.dark)
