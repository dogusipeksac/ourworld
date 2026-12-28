"""Bosphorus suspension bridge architecture, urban street infrastructure, and sports complex kits."""
import math
from wk import *

TAU = math.tau
br_steel = Mat(PMETAL, '#89939C')
br_steel_d = Mat(PMETAL, '#68727B')
br_gran = Mat(STONE, '#AEA698')
br_gran_wet = Mat(STONE, '#736E64')
br_conc = Mat(CONCRETE, '#9E9B93')
br_sign = Mat(PMETAL, '#166842')
cast_iron = Mat(METAL, '#3A3E42')


def _cutwater_caisson(k, yc, z0, z1, hx, hy, mat, cap_mat=None):
    """Granite pier caisson with pointed hydrodynamic cutwater noses at +-x."""
    poly = [(-hx, 0), (-hx * .64, -hy), (hx * .64, -hy), (hx, 0), (hx * .64, hy), (-hx * .64, hy)]
    with k.at(0, yc, 0):
        k.prism(poly, z0, z1, mat, cap_mat or mat)


@model('Land_BosphorusPylon', cat='landmark', ao=3, lods=3, ground=False)
def bosphorus_pylon(k):
    """43.6 m tapered steel Bosphorus suspension bridge tower with -2.55 m seabed granite cutwater caissons,
    three haunched portal cross-beams, maintenance catwalks, cast-steel cable saddles and ICAO red beacons.
    Bridge roadway runs along X through y in [-7.4..+7.4]; legs stand at y = +-8.45 (origin z=0 at sea level)."""
    if k.far:
        for sy in (-1, 1):
            yc = sy * 8.45
            k.span(-4.2, 4.2, yc - 2.3, yc + 2.3, -2.55, 2.4, br_gran, skip='d')
            k.beam((0, yc, 2.4), (0, yc, 43.8), 2.7, 2.1, br_steel, caps=False)
        for z0, z1 in ((6.2, 7.8), (24.8, 26.5), (40.3, 42.1)):
            k.span(-1.1, 1.1, -7.6, 7.6, z0, z1, br_steel)
        return
    # 1. Submerged & splash-zone granite cutwater caissons grounded at z = -2.55 m seabed
    for sy in (-1, 1):
        yc = sy * 8.45
        _cutwater_caisson(k, yc, -2.55, 0.55, 4.35, 2.35, br_gran_wet)
        _cutwater_caisson(k, yc, 0.55, 2.10, 4.15, 2.20, br_gran)
        _cutwater_caisson(k, yc, 2.10, 2.42, 4.32, 2.34, P.stone)
    # Low granite tie-beam linking both pier caissons at splash zone
    k.span(-2.15, 2.15, -6.5, 6.5, -2.55, 1.15, br_gran_wet, skip='d')
    k.span(-2.30, 2.30, -6.5, 6.5, 1.15, 1.42, br_gran, bevel=.05)

    # 2. Smoothly tapered octagonal/chamfered hollow steel pylon legs (z = 2.42 .. 43.45 m)
    tiers = 8 if k.hi else 3
    z_bot, z_top = 2.42, 43.45
    for sy in (-1, 1):
        yc = sy * 8.45
        for i in range(tiers):
            t0, t1 = i / tiers, (i + 1) / tiers
            za, zb = z_bot + (z_top - z_bot) * t0, z_bot + (z_top - z_bot) * t1
            wx0, wx1 = 1.62 - .54 * t0, 1.62 - .54 * t1
            wy0, wy1 = 1.34 - .38 * t0, 1.34 - .38 * t1
            ch0, ch1 = .28 * (1 - .3 * t0), .28 * (1 - .3 * t1)
            def octo(wx, wy, ch, z):
                return [(-wx, yc - wy + ch, z), (-wx + ch, yc - wy, z), (wx - ch, yc - wy, z), (wx, yc - wy + ch, z),
                        (wx, yc + wy - ch, z), (wx - ch, yc + wy, z), (-wx + ch, yc + wy, z), (-wx, yc + wy - ch, z)]
            ra, rb = octo(wx0, wy0, ch0, za), octo(wx1, wy1, ch1, zb)
            for j in range(8):
                jn = (j + 1) % 8
                k.face([ra[j], ra[jn], rb[jn], rb[j]], br_steel if j % 2 == 0 else br_steel.dark(.94))
            if k.hi and i > 0:
                # Horizontal steel weld diaphragm collar rib
                k.span(-wx0 - .06, wx0 + .06, yc - wy0 - .06, yc + wy0 + .06, za - .05, za + .05, br_steel_d, skip='td')
        # Steel anchor base plate & inspection door at foot of tower leg
        k.span(-1.82, 1.82, yc - 1.54, yc + 1.54, 2.42, 2.72, br_steel_d, bevel=.04)
        if k.hi:
            k.span(-.42, .42, yc - sy * 1.38, yc - sy * 1.30, 2.75, 4.75, P.dark)

    # 3. Three haunched steel portal cross-girders (under-deck z=6.20..7.78 cradling 7.80m soffit, mid z=24.8..26.5, crown z=40.3..42.1)
    portals = ((6.20, 7.78, 1.32, False), (24.80, 26.45, 1.04, True), (40.30, 42.05, .94, True))
    for z0, z1, hx, lit in portals:
        k.span(-hx, hx, -7.55, 7.55, z0, z1, br_steel, bevel=.05)
        k.span(-hx - .06, hx + .06, -7.55, 7.55, z1 - .14, z1 + .04, br_steel_d)
        k.span(-hx - .06, hx + .06, -7.55, 7.55, z0 - .04, z0 + .12, br_steel_d)
        # Tapered portal corner haunches tying seamlessly into the legs
        for sy in (-1, 1):
            y_in, y_leg = sy * 5.2, sy * 7.45
            y_lo, y_hi = sorted((y_in, y_leg))
            for sx in (-1, 1):
                pts = [(sx * (hx * .94), y_in, z0), (sx * (hx * .94), y_leg, z0), (sx * (hx * .94), y_leg, z0 - 1.35)]
                k.face(pts if sx * sy > 0 else pts[::-1], br_steel_d)
            q_bot = [(-hx * .94, y_in, z0), (hx * .94, y_in, z0), (hx * .94, y_leg, z0 - 1.35), (-hx * .94, y_leg, z0 - 1.35)]
            k.face(q_bot if sy < 0 else q_bot[::-1], br_steel_d)
        if k.hi and lit:
            k.rail_run([(-hx + .1, -7.2), (-hx + .1, 7.2)], z1 + .04, .95, P.galv, gap=1.6)
            k.rail_run([(hx - .1, 7.2), (hx - .1, -7.2)], z1 + .04, .95, P.galv, gap=1.6)
            for sx in (-1, 1):
                k.span(*sorted((sx * hx, sx * (hx + .08))), -7.2, 7.2, (z0 + z1) * .5 - .07, (z0 + z1) * .5 + .07, Mat(EMIT, '#FFD699'))

    # 4. Cast-steel main cable saddles at z = 43.45..44.35 m + aviation warning beacons
    for sy in (-1, 1):
        yc = sy * 8.45
        k.span(-1.25, 1.25, yc - 1.12, yc + 1.12, 43.45, 43.78, br_steel_d, bevel=.04)
        # Curved grooved cable saddle cradle along X
        k.span(-1.35, 1.35, yc - .52, yc + .52, 43.78, 44.32, cast_iron, bevel=.08)
        if k.hi:
            k.rail_run([(-1.15, yc - 1.02), (1.15, yc - 1.02), (1.15, yc + 1.02), (-1.15, yc + 1.02), (-1.15, yc - 1.02)], 43.78, .92, P.galv, gap=.8)
        k.cyl((0, yc + sy * .72, 43.78), (0, yc + sy * .72, 45.15), .055, .04, 6, P.galv)
        k.lathe_at(0, yc + sy * .72, 45.12, [(.14, 0), (.16, .16), (.08, .28), (0, .30)], 8, Mat(EMIT, '#FF2E24'))


@model('Land_BridgeAnchorage', cat='landmark', ao=2.4, lods=2, ground=False)
def bridge_anchorage(k):
    """Monumental twin battered concrete gravity cable anchorage chambers flanking the 14.5 m roadway at x = +-8.45 m.
    Leaves x in [-7.10..+7.10] completely clear at road level (z >= -0.05); front (+y) faces toward the bridge towers."""
    for sy in (-1, 1):
        xc = sy * 8.45
        k.span(xc - 1.50, xc + 1.50, -6.2, 6.2, -2.20, .85, br_gran_wet, skip='d')
        k.span(xc - 1.55, xc + 1.55, -6.25, 6.25, .85, 1.15, br_gran, bevel=.04)
        poly = [(-1.42, -6.0), (1.42, -6.0), (1.24, 6.0), (-1.24, 6.0)]
        with k.at(xc, 0, 0):
            k.prism(poly, 1.15, 5.35, br_conc, br_conc)
            k.span(-1.38, 1.38, -6.1, 6.1, 5.30, 5.64, P.stone, bevel=.04)
            # Angled cast-iron cable splay hood & collar pitched +35 deg upward toward the 44 m pylon saddles
            with k.at(0, 4.40, 4.75, rx=35):
                k.span(-.90, .90, -.85, 1.45, -.68, .68, br_steel_d, bevel=.05)
                k.cyl((0, .20, 0), (0, 2.05, 0), .46, .42, 10 if k.hi else 6, cast_iron)
                k.cyl((0, 1.92, 0), (0, 2.12, 0), .52, .50, 10 if k.hi else 6, br_steel_d)
            if k.hi:
                k.span(-.48, .48, -6.06, -5.96, 1.15, 3.10, P.dark)


@model('Land_BridgePortalGantry', cat='street', ao=1.6, lods=3)
def bridge_gantry(k):
    """Galvanized 3D tubular space-frame highway sign & HGS/ANPR toll gantry spanning the 14.8 m 4-lane bridge deck."""
    S = 7.58; H = 5.65
    if k.far:
        for sx in (-1, 1): k.beam((sx * S, 0, 0), (sx * S, 0, H + .8), .35, .5, P.galv, caps=False)
        k.beam((-S, 0, H + .35), (S, 0, H + .35), .65, .75, P.galv, caps=False)
        for xc in (-3.45, 3.45): k.span(xc - 2.75, xc + 2.75, -.38, .38, H - .22, H + 1.12, br_sign)
        return
    for sx in (-1, 1):
        x = sx * S
        k.span(x - .36, x + .36, -.42, .42, 0, .42, br_conc, bevel=.04, skip='d')
        for dy in (-.24, .24):
            k.cyl((x, dy, .42), (x, dy, H + .85), .10, .09, 8 if k.hi else 5, P.galv)
        if k.hi:
            for zc in (1.4, 2.8, 4.2, 5.6):
                k.beam((x, -.24, zc), (x, .24, zc + .65), .05, .05, P.galv, caps=False)
                k.beam((x, .24, zc), (x, -.24, zc + .65), .05, .05, P.galv, caps=False)
    # 3D triangular overhead space-frame truss beam
    chords = ((0, -.30, H), (0, .30, H), (0, 0, H + .82))
    for _, cy, cz in chords:
        k.cyl((-S, cy, cz), (S, cy, cz), .085, .085, 8 if k.hi else 5, P.galv)
    nb = 16 if k.hi else 6
    for i in range(nb):
        xa, xb = -S + 2 * S * i / nb, -S + 2 * S * (i + 1) / nb
        xm = (xa + xb) * .5
        if k.hi:
            for sy in (-1, 1):
                k.beam((xa, sy * .30, H), (xm, 0, H + .82), .045, .045, P.galv, caps=False)
                k.beam((xm, 0, H + .82), (xb, sy * .30, H), .045, .045, P.galv, caps=False)
            k.beam((xa, -.30, H), (xb, .30, H), .04, .04, P.galv, caps=False)
    # Dual Turkish green motorway overhead direction panels + white reflective borders + HGS/ANPR pods
    for xc in (-3.45, 3.45):
        k.span(xc - 2.75, xc + 2.75, -.38, .38, H - .22, H + 1.12, br_sign, bevel=.03)
        for fb in (-1, 1):
            yf = fb * .39
            k.span(xc - 2.65, xc + 2.65, *sorted((yf, yf + fb * .012)), H - .14, H - .08, P.white)
            k.span(xc - 2.65, xc + 2.65, *sorted((yf, yf + fb * .012)), H + .98, H + 1.04, P.white)
    if k.hi:
        for lane_x in (-4.8, -1.7, 1.7, 4.8):
            k.box((lane_x, .42, H - .38), (.34, .28, .22), P.dark, bevel=.02)
            k.box((lane_x, -.42, H - .38), (.34, .28, .22), P.dark, bevel=.02)
            with k.at(lane_x, .57, H - .38, rx=90):
                k.lathe([(.07, 0), (.07, .03), (0, .03)], 8, Mat(EMIT, '#4BE08A'))


# ------------------------------------------------------------------ urban street & sidewalk details
@model('Road_ManholeCover', cat='street', lods=3, ao=0.3)
def manhole_cover(k):
    """Flush municipal cast-iron manhole frame and waffle lid (diameter 0.78 m, height 0.018 m)."""
    if k.far:
        k.lathe([(.41, 0), (.40, .016), (0, .018)], 6, cast_iron, crease=35)
        return
    n = 16 if k.hi else 9
    k.lathe([(.41, 0), (.40, .014), (.34, .016), (.34, .008), (0, .008)], n, cast_iron, crease=35)
    k.lathe([(.332, .008), (.332, .017), (0, .018)], n, cast_iron.dark(1.12), crease=35)
    if k.hi:
        for i in range(-2, 3):
            w = math.sqrt(max(.01, .29 ** 2 - (i * .10) ** 2))
            k.span(-w, w, i * .10 - .014, i * .10 + .014, .017, .021, cast_iron, skip='d')
            k.span(i * .10 - .014, i * .10 + .014, -w, w, .017, .021, cast_iron, skip='d')
        for sx in (-1, 1):
            k.span(sx * .26 - .025, sx * .26 + .025, -.025, .025, .018, .022, Mat(PAINT, '#15171A'), skip='d')


@model('Road_StormDrain', cat='street', lods=3, ao=0.4)
def storm_drain(k):
    """Curb-side ductile-iron storm drain grate (0.82 x 0.46 m) with dark recessed catch-basin cavity."""
    if k.far:
        k.span(-.41, .41, -.23, .23, 0, .016, cast_iron, skip='d')
        return
    k.span(-.41, .41, -.23, .23, 0, .016, cast_iron, bevel=.006, skip='td')
    k.face([(-.35, -.18, .003), (.35, -.18, .003), (.35, .18, .003), (-.35, .18, .003)], Mat(PAINT, '#0D0F12'))
    for y in (-.205, .205): k.span(-.41, .41, y - .025, y + .025, 0, .018, cast_iron, skip='d')
    for x in (-.385, .385): k.span(x - .025, x + .025, -.18, .18, 0, .018, cast_iron, skip='d')
    bars = 7 if k.hi else 4
    for i in range(bars):
        xc = -.30 + (.60 * i / max(1, bars - 1))
        k.span(xc - .018, xc + .018, -.18, .18, .006, .018, cast_iron.dark(1.12), skip='d')
    if k.hi:
        k.span(-.36, .36, -.016, .016, .006, .017, cast_iron, skip='d')


@model('Road_AsphaltPatch', cat='street', lods=1, ao=0.2)
def asphalt_patch(k):
    """Weathered dark utility-cut asphalt repair patch (2.6 x 1.45 m) with shiny tar-sealed perimeter."""
    tar = Mat(RUBBER, '#2A2C30'); patch = Mat(RUBBER, '#3D4046')
    k.span(-1.32, 1.32, -.74, .74, 0, .006, tar, skip='d')
    k.span(-1.24, 1.24, -.66, .66, .004, .010, patch, skip='d')


@model('Road_TactileRamp', cat='street', lods=1, ao=0.3)
def tactile_ramp(k):
    """Accessible sidewalk curb ramp (1.40 x 0.96 m) with yellow blister tactile warning tiles."""
    yel = Mat(STONE, '#D9A72E')
    k.prism([(-.70, -.48), (.70, -.48), (.70, .48), (-.70, .48)], 0, .035, P.concrete, P.concrete)
    k.span(-.56, .56, -.28, .28, .034, .044, yel, bevel=.004, skip='d')
    for ix in range(-4, 5):
        for iy in (-2, 0, 2):
            k.lathe_at(ix * .11, iy * .09, .044, [(.024, 0), (.018, .006), (0, .006)], 6, yel.dark(1.08))


# ------------------------------------------------------------------ sports complex kit
@model('Sport_Bleacher3Tier', cat='street', ao=1.8, lods=3)
def sport_bleacher(k):
    """Galvanized steel 3-tier spectator bleacher (9.2 m wide), front +y, oak seat planks & rear/side guardrails."""
    W = 9.2; hw = W / 2
    if k.far:
        for tier in range(3): k.box((0, .76 - tier * .76, .46 + tier * .44), (W, .46, .08), P.wood_l)
        for x in (-4.1, 0, 4.1): k.beam((x, -1.02, 0), (x, -1.02, 1.45), .10, .10, P.galv, caps=False)
        k.beam((-hw, -1.05, 2.15), (hw, -1.05, 2.15), .07, .07, P.galv, caps=False)
        return
    for x in (-4.1, -2.05, 0, 2.05, 4.1):
        k.beam((x, -1.05, 0), (x, 1.05, 0), .08, .06, P.galv)
        k.beam((x, -1.02, 0), (x, -1.02, 1.38), .08, .08, P.galv)
        k.beam((x, .96, .38), (x, -1.02, 1.38), .07, .09, P.galv)
    for tier in range(3):
        yc = .76 - tier * .76
        zc = .46 + tier * .44
        k.box((0, yc, zc), (W, .46, .065), P.wood_l, bevel=.012)
        if tier > 0:
            k.box((0, yc + .38, zc - .22), (W - .1, .30, .038), P.galv, bevel=.006)
        for x in (-4.1, -2.05, 0, 2.05, 4.1):
            k.beam((x, yc, 0), (x, yc, zc - .03), .065, .065, P.galv)
    k.rail_run([(-hw, -.30), (-hw, -1.05), (hw, -1.05), (hw, -.30)], 1.34, .82, P.galv, gap=1.15)


@model('Sport_TeamDugout', cat='street', ao=1.6, lods=3)
def sport_dugout(k):
    """Pro football team dugout shelter (3.8 m wide), front +y, curved roof & 6 bucket seats (tint 2 = team colour)."""
    tm = Mat(PMETAL, '#B8362B', 2); frame = P.dark; poly_glass = P.glass
    if k.far:
        k.span(-1.95, 1.95, -.68, .68, 0, .08, P.concrete, skip='d')
        k.span(-1.86, 1.86, -.62, -.54, .08, 2.10, poly_glass, skip='d')
        k.span(-1.90, 1.90, -.58, .62, 2.08, 2.24, tm)
        k.span(-1.75, 1.75, -.42, .05, .36, .95, tm)
        return
    k.span(-1.95, 1.95, -.68, .68, 0, .07, P.concrete, bevel=.02, skip='d')
    # Curved rear/overhead frame ribs
    curve = [(-.58, .07), (-.62, 1.15), (-.52, 1.78), (-.12, 2.12), (.56, 2.18)]
    for x in (-1.85, 0, 1.85):
        for a, b in zip(curve, curve[1:]):
            k.beam((x, a[0], a[1]), (x, b[0], b[1]), .065, .065, frame)
    for a, b in zip(curve, curve[1:]):
        q = [(-1.86, a[0], a[1]), (1.86, a[0], a[1]), (1.86, b[0], b[1]), (-1.86, b[0], b[1])]
        m = tm if b[1] > 1.8 else poly_glass
        k.face(q, m); k.face(q[::-1], m.dark(.85))
    k.span(-1.90, 1.90, .52, .62, 2.10, 2.24, tm, bevel=.015)
    # 6 molded bucket team seats
    k.beam((-1.78, -.22, .38), (1.78, -.22, .38), .06, .06, frame)
    n_s = 6 if k.hi else 3
    for i in range(n_s):
        xc = -1.48 + 2.96 * i / max(1, n_s - 1)
        k.box((xc, -.16, .44), (.42, .40, .06), tm, bevel=.018)
        with k.at(xc, -.34, .66, rx=-10):
            k.box((0, 0, 0), (.40, .06, .44), tm, bevel=.018)


@model('Sport_BallRack', cat='street', ao=0.8, lods=2)
def sport_ball_rack(k):
    """Two-tier tubular steel basketball rack holding 6 orange leather basketballs."""
    bball = Mat(RUBBER, '#D95D24')
    for sx in (-.68, .68):
        for sy in (-.22, .22):
            k.cyl((sx, sy, .06), (sx, sy, .98), .022, .022, 7 if k.hi else 5, P.iron)
        k.cyl((sx, -.24, .06), (sx, .24, .06), .022, .022, 6, P.iron)
        for sy in (-.22, .22):
            k.cyl((sx - .02, sy, .035), (sx + .02, sy, .035), .035, .035, 7, P.rubber)
    for zc in (.34, .78):
        for sy in (-.13, .13):
            k.cyl((-.68, sy, zc), (.68, sy, zc), .018, .018, 6, P.iron)
        for bx in (-.40, 0, .40):
            k.blob((bx, 0, zc + .115), .122, bball, 2 if k.hi else 1, 0, 1, 1, int((bx + 1) * 10 + zc * 10))
