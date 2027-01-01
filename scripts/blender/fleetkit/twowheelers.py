"""Blender 5.3 High-Craft 3D Motorcycles & Bicycles for GRIDROAM.

Builds 5 distinct motorcycles (Sport, Naked, Touring, Cruiser, Dirt) and 5 distinct bicycles
(City, Mountain, BMX, Road, Electric) with exact CycleFit steering/wheel/crank pivots:
  - Frame: pivot (0, 0, 0)         -> VehicleRig 'Chassis'
  - Fork:  pivot c.front           -> VehicleRig 'Fork' (steers around local Y / head axis)
  - Crank: pivot c.crank (bikes)   -> VehicleRig 'Crank' (pedals spin around local X)
"""
import math
from mathutils import Vector
from fk import M, PartBuilder, clear_scene, evaluate_and_export_fbx, lerp, smooth01

MOTO_STYLES = ("Sport", "Naked", "Touring", "Cruiser", "Dirt")
BIKE_STYLES = ("City", "Mountain", "BMX", "Road", "Electric")
ALL_CYCLES = BIKE_STYLES + MOTO_STYLES


class CycleBuilder(PartBuilder):
    """Reserve the dense tube sections for large exhausts and tank rails."""
    def __init__(self, lod, pivot):
        super().__init__(lod, pivot)
        self.compact_bevels = True

    def tube(self, points, radius, mat, segs=None, **options):
        if segs is None:
            segs = (10 if radius>.02 else 9) if self.hi else (6 if self.mid else 4)
        options.setdefault("samples_per_seg", 4)
        return super().tube(points, radius, mat, segs=segs, **options)


class CycleSpec:
    """Exact match to CycleFit(style, bars) in CoachMesh.Cycles.cs."""

    def __init__(self, style, bars=0):
        self.style = style
        self.bars = bars
        self.motor = style in MOTO_STYLES
        self.trail = style in ("Mountain", "Dirt")
        self.bmx = style == "BMX"
        self.cruiser = style == "Cruiser"
        self.sport = style == "Sport"
        self.naked = style == "Naked"
        self.touring = style == "Touring"
        self.dirt = style == "Dirt"
        self.city = style == "City"
        self.mountain = style == "Mountain"
        self.road = style == "Road"
        self.electric = style == "Electric"

        self.radius = 0.263 if self.bmx else (0.367 if self.trail else (0.324 if self.motor else 0.344))
        self.width = (
            (0.112 if self.trail else 0.147)
            if self.motor
            else (0.029 if self.road else (0.061 if (self.trail or self.bmx) else 0.044))
        )
        fz = (0.860 if self.cruiser else 0.727) if self.motor else (0.649 if self.trail else (0.490 if self.bmx else 0.563))
        rz = (-0.815 if self.cruiser else -0.724) if self.motor else (-0.453 if self.bmx else -0.525)
        self.front = Vector((0.0, self.radius, fz))
        self.rear = Vector((0.0, self.radius, rz))
        self.crank = Vector((0.0, 0.414 if self.motor else (0.291 if self.bmx else 0.317), -0.145 if self.motor else -0.084))
        self.crown = Vector((
            0.0,
            0.902 if self.motor else (0.697 if self.bmx else 0.858),
            fz - (0.365 if self.cruiser else (0.245 if self.motor else 0.144)),
        ))
        gx = (0.350 if self.motor else (0.213 if self.road else (0.326 if self.trail else 0.255))) + bars * 0.022
        gy = (1.019 if self.motor else 1.034) + (0.065 if bars == 1 else (-0.058 if bars == 2 else 0.0)) + (0.090 if self.cruiser else 0.0)
        gz = fz - (0.490 if self.cruiser else (0.345 if self.motor else 0.180))
        self.grip = Vector((gx, gy, gz))


def _fender_arc(pb, center, r_inner, half_w, deg_start, deg_end, mat, steps=12, drop_lip=0.018):
    """Builds a sculpted 3D curved wheel mudguard/fender with rolled side lips."""
    c = Vector(center)
    rings = []
    for i in range(steps + 1):
        a = math.radians(lerp(deg_start, deg_end, i / float(steps)))
        # a=0 is +Y top, +a sweeps forward toward +Z
        radial = Vector((0.0, math.cos(a), math.sin(a)))
        taper = 1.0 - 0.16 * ((2.0 * (i / float(steps)) - 1.0) ** 2)
        hw = half_w * taper
        p_top = c + radial * r_inner
        p_mid_l = c + radial * (r_inner - drop_lip * 0.35) + Vector((-hw * 0.82, 0, 0))
        p_lip_l = c + radial * (r_inner - drop_lip) + Vector((-hw, 0, 0))
        p_mid_r = c + radial * (r_inner - drop_lip * 0.35) + Vector((hw * 0.82, 0, 0))
        p_lip_r = c + radial * (r_inner - drop_lip) + Vector((hw, 0, 0))
        rings.append([p_lip_l, p_mid_l, p_top, p_mid_r, p_lip_r])
    pb.loft(rings, mat, auto_angle=48.0, outward_hint=lambda p: (p - c).normalized())


# ==============================================================================
# 1. STEERING FORK ASSEMBLY (Pivot = c.front)
# ==============================================================================

def build_cycle_fork(style, lod, bars=0, full_fender=False):
    c = CycleSpec(style, bars)
    pb = CycleBuilder(lod, pivot=c.front)
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)

    if c.motor:
        _build_moto_fork(pb, c)
    else:
        _build_bike_fork(pb, c, full_fender=full_fender)
    return pb


def _build_moto_fork(pb, c):
    leg_x = 0.104 if not c.dirt else 0.096
    upper_y = c.crown
    lower_clamp = c.crown - Vector((0.0, 0.135, -0.042))
    stanchion_mat = M.Chrome if c.cruiser else M.OhlinsGold
    slider_mat = M.Chrome if c.cruiser else (M.SatinBlack if (c.sport or c.naked) else M.Gunmetal)

    # CNC Upper & Lower Triple Clamps + Steering Stem
    pb.box(upper_y, (leg_x * 2.35, 0.026, 0.088), M.Alloy if not c.naked else M.SatinBlack, rot_deg=(-18, 0, 0), bevel=0.006 if pb.mid else 0.0)
    pb.box(lower_clamp, (leg_x * 2.40, 0.036, 0.095), M.Gunmetal, rot_deg=(-18, 0, 0), bevel=0.006 if pb.mid else 0.0)
    pb.cyl(lower_clamp - Vector((0, 0.02, 0)), upper_y + Vector((0, 0.03, 0)), 0.022, M.Steel, segs=10)

    # Telescopic USD / Classic Fork Legs + Axle Feet
    for s in (-1.0, 1.0):
        ax_p = c.front + Vector((s * leg_x, 0.0, 0.0))
        top_p = upper_y + Vector((s * leg_x, 0.015, 0.0))
        split_p = ax_p.lerp(top_p, 0.44 if not c.cruiser else 0.52)
        if c.cruiser:
            # Classic Harley/Indian polished chrome conventional lowers + beer-can upper fork shrouds
            pb.cyl(ax_p, split_p, 0.030, M.Chrome, segs=14 if pb.hi else 8)
            pb.cyl(split_p, top_p, 0.034, M.Chrome, r1=0.030, segs=14 if pb.hi else 8)
        else:
            # Upside-Down (USD) Ohlins fork: thick anodized upper outer tube + gold inner stanchion at bottom + CNC axle foot!
            pb.cyl(ax_p, split_p, 0.023, stanchion_mat, segs=14 if pb.hi else 8)
            pb.cyl(split_p - Vector((0, 0.01, 0)), top_p, 0.032, slider_mat, segs=16 if pb.hi else 8)
            pb.box(ax_p + Vector((0, 0.01, -0.012)), (0.046, 0.068, 0.064), M.Gunmetal, bevel=0.006 if pb.mid else 0.0)
            if c.dirt and pb.mid:
                # Dirt bike lower plastic fork guards protecting stanchions
                pb.box(ax_p.lerp(split_p, 0.52) + Vector((0, 0, 0.028)), (0.048, 0.24, 0.028), M.Paint, rot_deg=(-16, 0, 0), bevel=0.005)

    # Front Wheel Axle Bolt & Radial Brembo Brake Caliper(s)
    pb.cyl(c.front - Vector((leg_x + 0.016, 0, 0)), c.front + Vector((leg_x + 0.016, 0, 0)), 0.015, M.Alloy, segs=10)
    if pb.mid:
        cal_sides = (-1.0, 1.0) if (c.sport or c.naked or c.touring) else (-1.0,)
        for cs in cal_sides:
            pb.box(c.front + Vector((cs * 0.064, 0.072, -0.105)), (0.042, 0.102, 0.058),
                   M.BremboRed if c.sport else M.OhlinsGold, rot_deg=(-32, 0, 0), bevel=0.008)

    # Front Mudguard Fender
    if c.dirt:
        # High-mounted swept Motocross front fender under lower triple clamp (clearing front knobby tire cleanly by 12cm!)
        hi_c = c.front + Vector((0.0, 0.125, -0.04))
        _fender_arc(pb, hi_c, c.radius + 0.035, 0.075, -18.0, 36.0, M.Paint, steps=10 if pb.hi else 6, drop_lip=0.020)
    elif c.cruiser:
        # Deep valanced classic cruiser wraparound front fender with chrome spear
        _fender_arc(pb, c.front, c.radius + 0.026, c.width * 0.62, -62.0, 42.0, M.Paint, steps=14 if pb.hi else 8, drop_lip=0.048)
    else:
        # Sculpted sport/street tire-hugger fender + carbon fork-leg wings
        _fender_arc(pb, c.front, c.radius + 0.026, c.width * 0.58, -42.0, 34.0, M.Carbon if c.sport else M.Paint, steps=12 if pb.hi else 7, drop_lip=0.026)

    # Handlebars, Grips, Levers, Master Cylinders & Mirrors
    stem_top = upper_y + Vector((0.0, 0.026, -0.01))
    for s in (-1.0, 1.0):
        g = Vector((s * c.grip.x, c.grip.y, c.grip.z))
        if c.sport:
            # Racing clip-on bars mounted directly to upper fork tubes below top yoke!
            clamp_p = upper_y + Vector((s * leg_x, -0.018, 0.01))
            pb.cyl(clamp_p, g, 0.013, M.DarkMetal, segs=8)
        else:
            riser_p = stem_top + Vector((s * 0.055, 0.035, -0.01))
            pb.tube([stem_top, riser_p, Vector((s * c.grip.x * 0.55, g.y - 0.015, lerp(riser_p.z, g.z, 0.55))), g],
                    0.014, M.Chrome if c.cruiser else M.DarkMetal, smooth_path=True)
        # Rubber grip + alloy bar-end weight
        g_in = g - Vector((s * 0.058, -0.008, -0.012))
        g_out = g + Vector((s * 0.058, -0.008, -0.012))
        pb.cyl(g_in, g_out, 0.019, M.Rubber, segs=10 if pb.hi else 6)
        if pb.mid:
            pb.cyl(g_out, g_out + Vector((s * 0.016, 0, 0)), 0.017, M.Alloy, segs=8)
            # Brake & clutch levers
            lev_base = g_in + Vector((0, 0.005, 0.018))
            pb.box(lev_base, (0.032, 0.028, 0.032), M.SatinBlack, bevel=0.004)
            pb.tube([lev_base + Vector((0, 0, 0.015)), g + Vector((-s * 0.01, -0.012, 0.048)), g_out + Vector((0, -0.018, 0.036))],
                    0.0055, M.Alloy, smooth_path=True)

            if pb.hi:
                pb.tube([lev_base,g+Vector((-s*.16,-.034,.09)),upper_y,
                         lower_clamp+Vector((s*.095,0,0)),c.front+Vector((s*.068,.07,-.10))],
                        .004,M.Rubber,segs=4,samples_per_seg=3)
                pb.box(g_in,(.029,.044,.044),M.Gunmetal,bevel=.004)
                pb.box(g_in+Vector((0,.012,-.022)),(.018,.014,.009),M.BremboRed,bevel=0)
            if c.touring:
                pb.tube([g_out,g+Vector((0,.01,.074)),lev_base],.023,M.SatinBlack,segs=6)
            # Dirt handguards OR Street/Cruiser Rearview Mirrors
            if c.dirt:
                pb.box(g + Vector((0, 0.008, 0.058)), (0.13, 0.068, 0.022), M.Paint, rot_deg=(0, -14 * s, 0), bevel=0.006)
            elif not c.sport:  # Sport mirrors mount on front aerodynamic fairing!
                mir_p = g + Vector((s * 0.045, 0.145, 0.04))
                pb.tube([lev_base, mir_p - Vector((s * 0.03, 0.02, 0)), mir_p], 0.007, M.Chrome if c.cruiser else M.SatinBlack, smooth_path=True)
                pb.box(mir_p, (0.13, 0.078, 0.034), M.Chrome if c.cruiser else M.SatinBlack, rot_deg=(0, -12 * s, 6 * s), bevel=0.012)
                if pb.hi:
                    pb.box(mir_p - Vector((0, 0, 0.016)), (0.11, 0.062, 0.010), M.Chrome, rot_deg=(0, -12 * s, 6 * s), bevel=0.003)

    if c.dirt and pb.mid:
        # Renthal handlebar crossbar pad
        pb.cyl((-0.14, c.grip.y - 0.01, c.grip.z + 0.01), (0.14, c.grip.y - 0.01, c.grip.z + 0.01), 0.021, M.SatinBlack, segs=10)

    # Fork-Steered Headlights & Dash (for Naked, Cruiser, Dirt — Sport & Touring mount headlamps on fixed frame fairing!)
    if c.cruiser:
        # Classic deep parabolic chrome headlamp bucket + glowing round jewel lens
        lp = lower_clamp.lerp(upper_y, 0.58) + Vector((0.0, 0.01, 0.095))
        pb.cyl(lp - Vector((0, 0, 0.085)), lp + Vector((0, 0, 0.025)), 0.042, M.Chrome, r1=0.072, segs=18 if pb.hi else 10)
        pb.cyl(lp + Vector((0, 0, 0.018)), lp + Vector((0, 0, 0.038)), 0.086, M.Head, r1=0.076, segs=18 if pb.hi else 10)
    elif c.naked:
        # Aggressive angular Streetfighter insectoid LED headlight mask + TFT dash!
        lp = lower_clamp.lerp(upper_y, 0.50) + Vector((0.0, -0.01, 0.095))
        pb.box(lp, (0.23, 0.17, 0.11), M.Paint, taper_front=0.68, rot_deg=(14, 0, 0), bevel=0.018 if pb.mid else 0.0)
        pb.box(lp + Vector((0, -0.01, 0.052)), (0.18, 0.085, 0.032), M.Head, rot_deg=(14, 0, 0), bevel=0.008 if pb.mid else 0.0)
        if pb.mid:
            for s in (-1.0, 1.0):
                pb.box(lp + Vector((s * 0.082, 0.035, 0.054)), (0.048, 0.020, 0.020), M.Head, rot_deg=(14, -18 * s, -22 * s), bevel=0.003)
    elif c.dirt:
        # Enduro front number plate mask + compact LED Enduro lamp bar
        lp = lower_clamp.lerp(upper_y, 0.54) + Vector((0.0, 0.01, 0.075))
        pb.box(lp + Vector((0, 0.03, 0)), (0.22, 0.23, 0.045), M.Paint, taper_top=0.82, rot_deg=(-12, 0, 0), bevel=0.010 if pb.mid else 0.0)
        pb.box(lp - Vector((0, 0.035, -0.024)), (0.13, 0.058, 0.030), M.Head, rot_deg=(-12, 0, 0), bevel=0.005 if pb.mid else 0.0)

    if pb.mid and not (c.sport or c.touring):
        # Compact TFT / Analog Rider Gauge Cluster above top yoke
        dp = upper_y + Vector((0.0, 0.055, 0.045))
        pb.box(dp, (0.125, 0.024, 0.078), M.SatinBlack, rot_deg=(-36, 0, 0), bevel=0.005)
        if pb.hi:
            pb.box(dp + Vector((0, 0.010, -0.006)), (0.105, 0.008, 0.058), M.DashGlow, rot_deg=(-36, 0, 0), bevel=0.0)


def _build_bike_fork(pb, c, full_fender=False):
    leg_x = 0.060 if c.mountain else 0.050
    fork_crown = c.crown - Vector((0.0, 0.135, -0.032))
    stem_base = c.crown + Vector((0.0, 0.038, -0.008))

    # Steerer tube inside headtube + Fork Crown
    pb.cyl(fork_crown, stem_base, 0.016, M.DarkMetal, segs=10)
    if c.mountain:
        # MTB Suspension Fork Crown + Arch Brace + 36mm Kashima Gold Stanchions + Matte Black Lowers!
        pb.box(fork_crown, (leg_x * 2.45, 0.028, 0.058), M.SatinBlack, rot_deg=(-16, 0, 0), bevel=0.006 if pb.mid else 0.0)
        for s in (-1.0, 1.0):
            ax_p = c.front + Vector((s * leg_x, 0.0, 0.0))
            top_p = fork_crown + Vector((s * leg_x, -0.008, 0.0))
            mid_p = ax_p.lerp(top_p, 0.56)
            pb.cyl(ax_p, mid_p, 0.021, M.SatinBlack, segs=12 if pb.hi else 8)
            pb.cyl(mid_p, top_p, 0.017, M.OhlinsGold, segs=12 if pb.hi else 8)
            if pb.hi and s > 0:
                pb.cyl(top_p + Vector((0, 0.022, 0)), top_p + Vector((0, 0.032, 0)), 0.015, M.BremboRed, segs=8)
        if pb.mid:
            arch_p = c.front.lerp(fork_crown, 0.55) + Vector((0.0, 0.025, 0.038))
            pb.tube([
                c.front.lerp(fork_crown, 0.50) + Vector((-leg_x, 0, 0.01)),
                arch_p,
                c.front.lerp(fork_crown, 0.50) + Vector((leg_x, 0, 0.01)),
            ], 0.012, M.SatinBlack, smooth_path=True)
    else:
        # Sleek Bladed Aero Carbon Fork (Road/Electric) OR Curved Classic Steel Fork (City) OR Chromoly BMX Fork
        pb.box(fork_crown, (leg_x * 2.30, 0.026, 0.046), M.Paint, bevel=0.006 if pb.mid else 0.0)
        for s in (-1.0, 1.0):
            ax_p = c.front + Vector((s * leg_x, 0.0, 0.0))
            top_p = fork_crown + Vector((s * leg_x * 0.88, -0.008, 0.0))
            if c.road or c.electric:
                mid_p = ax_p.lerp(top_p, 0.5)
                pb.box(mid_p, (0.017, (top_p - ax_p).length, 0.038), M.Carbon if c.road else M.Paint,
                       rot_deg=(-math.degrees(math.atan2(ax_p.z - top_p.z, top_p.y - ax_p.y)), 0, 0), bevel=0.004 if pb.mid else 0.0)
            else:
                rake_mid = ax_p.lerp(top_p, 0.42) + Vector((0.0, -0.012, 0.016 if c.city else 0.0))
                pb.tube([top_p, rake_mid, ax_p], 0.015 if c.bmx else 0.013, M.Paint, smooth_path=True)
                if c.bmx and pb.mid:
                    # Front BMX Freestyle Stunt Pegs!
                    pb.cyl(ax_p, ax_p + Vector((s * 0.095, 0, 0)), 0.019, M.Steel, segs=10)

    pb.cyl(c.front-Vector((leg_x+.012,0,0)),c.front+Vector((leg_x+.012,0,0)),.009,M.Steel,segs=8)
    # Left-side Disc Brake Caliper
    if pb.mid:
        pb.box(c.front + Vector((-0.040, 0.046, -0.056)), (0.026, 0.052, 0.036), M.Gunmetal, rot_deg=(-30, 0, 0), bevel=0.004)

    # Front Mudguard Fender (standard on City & Electric, or optional full_fender)
    if c.city or c.electric or full_fender:
        f_mat = M.Paint if c.city else M.SatinBlack
        _fender_arc(pb, c.front, c.radius + 0.018, c.width * 0.78, -68.0, 32.0, f_mat, steps=12 if pb.hi else 6, drop_lip=0.014)
        if pb.hi:
            stay_end = c.front + Vector((0.0, -0.06, -c.radius - 0.015))
            for s in (-1.0, 1.0):
                pb.cyl(c.front + Vector((s * leg_x, 0, 0)), stay_end + Vector((s * c.width * 0.7, 0, 0)), 0.003, M.Alloy, segs=4)

    # Aheadset Stem + Style-Specific Bicycle Handlebars!
    stem_len = 0.045 if (c.mountain or c.bmx) else (0.095 if c.road else 0.070)
    bar_clamp = stem_base + Vector((0.0, 0.018 if c.city else 0.008, stem_len))
    pb.cyl(stem_base, bar_clamp, 0.017, M.SatinBlack if not c.city else M.Alloy, segs=10)

    for s in (-1.0, 1.0):
        g = Vector((s * c.grip.x, c.grip.y, c.grip.z))
        if c.road:
            # Authentic Pro Peloton Aero Drop-Handlebar + Ergonomic STI Brake/Shifter Hoods!
            top_shoulder = Vector((s * c.grip.x, bar_clamp.y, bar_clamp.z))
            hood_p = Vector((s * c.grip.x, bar_clamp.y - 0.008, bar_clamp.z + 0.088))
            drop_front = Vector((s * c.grip.x, bar_clamp.y - 0.072, bar_clamp.z + 0.112))
            drop_end = Vector((s * c.grip.x, bar_clamp.y - 0.128, bar_clamp.z - 0.018))
            pb.tube([bar_clamp, top_shoulder, hood_p, drop_front, drop_end], 0.0125, M.SatinBlack, smooth_path=True)
            if pb.mid:
                pb.box(hood_p + Vector((0, 0.022, 0.016)), (0.032, 0.058, 0.052), M.Rubber, rot_deg=(18, 0, 0), bevel=0.008)
                pb.box(hood_p + Vector((0, -0.042, 0.032)), (0.010, 0.082, 0.018), M.Carbon, rot_deg=(12, 0, 0), bevel=0.002)
        elif c.bmx:
            # Tall Chromoly 2-Piece BMX Bar with Welded Crossbar!
            bend_low = bar_clamp + Vector((s * 0.065, 0.0, 0.0))
            bend_high = Vector((s * (c.grip.x - 0.075), g.y, g.z + 0.005))
            pb.tube([bar_clamp, bend_low, bend_high, g], 0.012, M.SatinBlack, smooth_path=False)
            pb.cyl(g - Vector((s * 0.055, 0, 0)), g + Vector((s * 0.055, 0, 0)), 0.016, M.Rubber, segs=8)
        elif c.city:
            # Swept-Back Dutch North-Road Cruiser Bar + Stitched Brown Leather Grips
            mid_b = Vector((s * c.grip.x * 0.78, g.y + 0.01, bar_clamp.z + 0.02))
            pb.tube([bar_clamp, mid_b, g], 0.012, M.Chrome, smooth_path=True)
            pb.cyl(g - Vector((s * 0.01, 0, -0.045)), g + Vector((s * 0.018, 0, -0.065)), 0.0165, M.LeatherBrown, segs=10)
        else:
            # Wide MTB Riser / E-Bike Flat-Riser Handlebar + Lock-On Grips + Hydraulic Brake Levers
            pb.tube([bar_clamp, bar_clamp + Vector((s * 0.09, 0.014, -0.008)), g], 0.013, M.SatinBlack, smooth_path=True)
            pb.cyl(g - Vector((s * 0.055, 0, 0)), g + Vector((s * 0.058, 0, 0)), 0.0165, M.Rubber, segs=10)

        if pb.mid and not c.road:
            lev = g - Vector((s * 0.065, 0.008, -0.020))
            pb.tube([lev, lev + Vector((s * 0.05, -0.014, 0.032))], 0.0048, M.Alloy, smooth_path=False)

        if pb.hi:
            cable = hood_p if c.road else lev
            pb.tube([cable, bar_clamp+Vector((s*.102,-.08,.116)),fork_crown,
                     c.front+Vector((-.04,.046,-.056)) if s<0 else c.crown],
                    .0028,M.Rubber,segs=4,samples_per_seg=3)
            if not c.road:
                pb.cyl(g,lev,.009,M.Gunmetal,segs=5)
            if c.mountain:
                pb.box(lev+Vector((0,-.016,-.013)),(.045,.008,.036),M.SatinBlack,bevel=0)
    if c.city and pb.mid:
        # Wire basket mounted at the fork crown and stem.
        z = c.front.z+.062
        for h,f in [(.762,.78),(.943,1)]:
            pb.tube([(x*.174*f,h,z+d*.119*f) for x,d in [(-1,-1),(-1,1),(1,1),(1,-1)]],
                    .006,M.Alloy,segs=5,closed=True,smooth_path=False)
        for i in range(-3,4):
            x=.058*i
            pb.tube([(x,.943,z-.119),(x*.78,.762,z-.093),(x*.78,.762,z+.093),(x,.943,z+.119)],
                    .0035,M.Steel,segs=4,smooth_path=False)
        for side in (-1,1):
            pb.cyl(fork_crown,(side*.13,.762,z-.093),.007,M.Gunmetal,segs=5)
            pb.cyl(stem_base,(side*.168,.943,z-.119),.006,M.Gunmetal,segs=5)
        bell=bar_clamp+Vector((-.078,.024,.009))
        pb.cyl(bell-Vector((0,.021,0)),bell,.022,M.Chrome,r1=.012,segs=10)
    if c.bmx and pb.mid:
        pb.cyl((-0.155, c.grip.y - 0.078, c.grip.z + 0.004), (0.155, c.grip.y - 0.078, c.grip.z + 0.004), 0.009, M.SatinBlack, segs=8)

    # Front Bicycle Headlamp (Retro Chrome Dynamo Lamp on City, Halo E-Bike LED on Electric)
    if c.city:
        lp = fork_crown + Vector((0.0, 0.035, 0.058))
        pb.cyl(lp - Vector((0, 0, 0.035)), lp + Vector((0, 0, 0.015)), 0.018, M.Chrome, r1=0.028, segs=14 if pb.hi else 8)
        pb.cyl(lp + Vector((0, 0, 0.010)), lp + Vector((0, 0, 0.022)), 0.026, M.Head, segs=14 if pb.hi else 8)
    elif c.electric:
        lp = stem_base + Vector((0.0, -0.022, 0.042))
        pb.box(lp, (0.056, 0.042, 0.038), M.SatinBlack, bevel=0.008 if pb.mid else 0.0)
        pb.box(lp + Vector((0, 0, 0.016)), (0.046, 0.028, 0.012), M.Head, bevel=0.004 if pb.mid else 0.0)
        if pb.mid:
            # E-bike stem smart OLED computer screen!
            pb.box(bar_clamp + Vector((0, 0.024, -0.01)), (0.052, 0.012, 0.072), M.SatinBlack, rot_deg=(-22, 0, 0), bevel=0.003)
            pb.box(bar_clamp + Vector((0, 0.030, -0.01)), (0.042, 0.005, 0.058), M.DashGlow, rot_deg=(-22, 0, 0), bevel=0.0)


# ==============================================================================
# 2. BICYCLE CRANKSET & PEDALS (Pivot = c.crank)
# ==============================================================================

def build_bike_crank(style, lod):
    c = CycleSpec(style, 0)
    pb = CycleBuilder(lod, pivot=c.crank)
    b = c.crank
    crank_len = 0.152 if c.bmx else 0.168
    ring_r = 0.068 if c.bmx else (0.104 if c.road else 0.088)

    # Bottom-bracket steel spindle
    pb.cyl(b - Vector((0.072, 0, 0)), b + Vector((0.078, 0, 0)), 0.016, M.DarkMetal, segs=12 if pb.hi else 8)

    # Right-side (+X) 5-arm CNC Chainring Spider + Toothed Chainring Disc
    ring_x = b.x + 0.064
    pb.cyl((ring_x - 0.003, b.y, b.z), (ring_x + 0.003, b.y, b.z), ring_r, M.DarkMetal if not c.city else M.Alloy, segs=28 if pb.hi else 14)
    if pb.mid:
        pb.cyl((ring_x - 0.004, b.y, b.z), (ring_x + 0.004, b.y, b.z), ring_r * 0.78, M.SatinBlack, segs=20 if pb.hi else 10)
        for j in range(5):
            a = 2.0 * math.pi * j / 5.0
            pb.box((ring_x + 0.002, b.y + math.cos(a) * ring_r * 0.45, b.z + math.sin(a) * ring_r * 0.45),
                   (0.008, ring_r * 0.85, 0.018), M.Alloy, rot_deg=(math.degrees(a), 0, 0), bevel=0.002)

    if pb.hi:
        for j in range(24 if not c.bmx else 18):
            a=math.tau*j/(24 if not c.bmx else 18)
            pb.box((ring_x,b.y+ring_r*math.cos(a),b.z+ring_r*math.sin(a)),
                   (.005,.009,.006),M.Steel,rot_deg=(math.degrees(a),0,0),bevel=0)
    # Forged Left (-Z) & Right (+Z) 170mm Crank Arms + Platform Pedals!
    for s in (-1.0, 1.0):
        ax_end = b + Vector((s * 0.076, 0.0, 0.0))
        ped_in = ax_end + Vector((s * 0.008, 0.0, s * crank_len))
        arm_mid = (ax_end + ped_in) * 0.5
        pb.box(arm_mid, (0.016, 0.032, crank_len + 0.028), M.SatinBlack if not c.city else M.Alloy, bevel=0.004 if pb.mid else 0.0)
        ped_center = ped_in + Vector((s * 0.056, 0.0, 0.0))
        if pb.mid:
            pb.cyl(ped_in, ped_center + Vector((s * 0.035, 0, 0)), 0.007, M.Steel, segs=6)
        pb.box(ped_center, (0.088, 0.018, 0.092 if (c.mountain or c.bmx) else 0.074),
               M.Alloy if c.road else M.SatinBlack, bevel=0.004 if pb.mid else 0.0)
    return pb


# ==============================================================================
# 3. MAIN FRAME, ENGINE, TANK, FAIRING, SADDLE & DRIVETRAIN (Pivot = 0,0,0)
# ==============================================================================

def build_cycle_frame(style, lod, panniers=False, full_fender=False):
    c = CycleSpec(style, 0)
    pb = CycleBuilder(lod, pivot=(0.0, 0.0, 0.0))
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)
    pb.add_ao_proxy_cylinder_x(c.rear, c.radius, c.width * (1.29 if c.motor else 1.0))

    if c.motor:
        _build_moto_frame(pb, c, panniers=panniers)
    else:
        _build_bike_frame(pb, c, rack=panniers, full_fender=full_fender)
    return pb


def _sculpted_moto_tank(pb, c):
    """3D lofted + subdivided motorcycle fuel tank with knee-grip indentations & CNC filler cap."""
    if c.cruiser:
        # Wide classic teardrop Harley/Indian fuel tank sloping cleanly into low solo seat!
        stations = [
            (-0.18, 0.72, 0.07, 0.79),
            (-0.04, 0.73, 0.14, 0.85),
            (0.14, 0.75, 0.22, 0.92),
            (0.30, 0.78, 0.23, 0.95),
            (0.44, 0.82, 0.15, 0.93),
        ]
    elif c.dirt:
        # Slim high-clearance MX enduro fuel tank + sharp radiator shrouds
        stations = [
            (-0.08, 0.79, 0.065, 0.88),
            (0.06, 0.78, 0.115, 0.94),
            (0.22, 0.77, 0.145, 0.97),
            (0.36, 0.80, 0.125, 0.95),
        ]
    else:
        # Muscular sculpted superbike / streetfighter / adventure tank with rear knee recesses!
        w_max = 0.245 if c.touring else 0.225
        y_top = 0.995 if c.touring else 0.955
        stations = [
            (-0.16, 0.75, 0.085, 0.83),
            (-0.03, 0.74, 0.135, 0.90),   # sculpted knee-grip waist!
            (0.11, 0.73, w_max, y_top),
            (0.25, 0.75, w_max * 0.94, y_top - 0.01),
            (0.37, 0.80, 0.135, y_top - 0.06),
        ]

    rings = []
    for z, yb, hw, yt in stations:
        ym = lerp(yb, yt, 0.56)
        rings.append([
            Vector((0.0, yb, z)),
            Vector((-hw * 0.78, yb + 0.02, z)),
            Vector((-hw, ym, z)),
            Vector((-hw * 0.72, yt - 0.018, z)),
            Vector((0.0, yt, z)),
            Vector((hw * 0.72, yt - 0.018, z)),
            Vector((hw, ym, z)),
            Vector((hw * 0.78, yb + 0.02, z)),
        ])
    pb.loft(rings, M.Paint, closed_ring=True, cap_ends=True, subsurf=1 if pb.hi else 0, auto_angle=52.0)

    # CNC Aluminum Fuel Filler Cap + Rubber Tank Pad
    if pb.mid:
        cap_y = 1.00 if c.touring else (0.955 if not c.cruiser else 0.952)
        cap_z = 0.21 if not c.cruiser else 0.25
        pb.cyl((0.0, cap_y - 0.015, cap_z), (0.0, cap_y + 0.012, cap_z), 0.044, M.Alloy, segs=16 if pb.hi else 8)
        pb.cyl((0.0, cap_y - 0.010, cap_z), (0.0, cap_y + 0.015, cap_z), 0.026, M.SatinBlack, segs=12 if pb.hi else 8)


def _sculpted_moto_saddle_and_tail(pb, c):
    """Contoured rider + pillion saddle & sharp sculpted rear tail cowl + LED taillight."""
    if c.cruiser:
        # Deep scooped stitched brown leather solo cruiser saddle + sweeping valanced rear fender!
        s_rings = [
            (-0.48, 0.72, 0.16, 0.80),
            (-0.34, 0.69, 0.19, 0.76),
            (-0.20, 0.70, 0.13, 0.76),
            (-0.10, 0.73, 0.075, 0.78),
        ]
        rings = []
        for z, yb, hw, yt in s_rings:
            rings.append([
                Vector((0, yb, z)), Vector((-hw, lerp(yb, yt, 0.55), z)), Vector((-hw * 0.65, yt, z)),
                Vector((0, yt - 0.008, z)), Vector((hw * 0.65, yt, z)), Vector((hw, lerp(yb, yt, 0.55), z)),
            ])
        pb.loft(rings, M.LeatherBrown, closed_ring=True, cap_ends=True, subsurf=1 if pb.hi else 0)
        _fender_arc(pb, c.rear, c.radius + 0.028, c.width * 0.78, -58.0, 52.0, M.Paint, steps=14 if pb.hi else 8, drop_lip=0.052)
        # Rear fender tombstone chrome LED taillight
        tp = c.rear + Vector((0.0, math.cos(math.radians(-42)) * (c.radius + 0.042), math.sin(math.radians(-42)) * (c.radius + 0.042)))
        pb.box(tp, (0.088, 0.058, 0.048), M.Chrome, rot_deg=(-42, 0, 0), bevel=0.008 if pb.mid else 0.0)
        pb.box(tp - Vector((0, 0.004, 0.018)), (0.070, 0.042, 0.024), M.Tail, rot_deg=(-42, 0, 0), bevel=0.004 if pb.mid else 0.0)
        return

    if c.dirt:
        # Long grippy MX bench seat flowing from tank to high pointed MX rear fender!
        pb.box((0.0, 0.84, -0.24), (0.175, 0.085, 0.58), M.LeatherBlack, rot_deg=(5, 0, 0), bevel=0.024 if pb.mid else 0.0)
        tail_rings = [
            [Vector((-0.11, 0.81, -0.44)), Vector((0.0, 0.84, -0.44)), Vector((0.11, 0.81, -0.44))],
            [Vector((-0.095, 0.86, -0.68)), Vector((0.0, 0.89, -0.68)), Vector((0.095, 0.86, -0.68))],
            [Vector((-0.065, 0.90, -0.94)), Vector((0.0, 0.92, -0.94)), Vector((0.065, 0.90, -0.94))],
        ]
        pb.loft(tail_rings, M.Paint, outward_hint=(0.0, 1.0, 0.0))
        pb.box((0.0, 0.88, -0.89), (0.095, 0.032, 0.045), M.Tail, bevel=0.004 if pb.mid else 0.0)
        if pb.mid:
            for s in (-1.0, 1.0):
                pb.box((s * 0.135, 0.77, -0.48), (0.032, 0.16, 0.34), M.Paint, rot_deg=(8, -6 * s, 0), bevel=0.008)
        return

    # Sport / Naked / Touring Stepped Rider Saddle + Sculpted Upswept Tail Cowl + Tail-Tidy LED!
    pb.box((0.0, 0.79, -0.22), (0.27, 0.088, 0.36), M.LeatherBlack, rot_deg=(4, 0, 0), bevel=0.028 if pb.mid else 0.0)
    # Upswept sculpted painted tail unit
    tail_stations = [
        (-0.36, 0.76, 0.155, 0.85),
        (-0.54, 0.82, 0.145, 0.92),
        (-0.74, 0.88, 0.105, 0.95),
        (-0.88, 0.92, 0.055, 0.96),
    ]
    t_rings = []
    for z, yb, hw, yt in tail_stations:
        t_rings.append([
            Vector((0, yb, z)), Vector((-hw, lerp(yb, yt, 0.55), z)), Vector((-hw * 0.7, yt, z)),
            Vector((0, yt + 0.008, z)), Vector((hw * 0.7, yt, z)), Vector((hw, lerp(yb, yt, 0.55), z)),
        ])
    pb.loft(t_rings, M.Paint, closed_ring=True, cap_ends=True, subsurf=1 if pb.hi else 0)
    # Pillion pad
    pb.box((0.0, 0.925, -0.58), (0.21, 0.055, 0.26), M.LeatherBlack if not c.sport else M.Paint, rot_deg=(11, 0, 0), bevel=0.016 if pb.mid else 0.0)
    # Sharp LED Taillight + License Plate Tail-Tidy Bracket
    pb.box((0.0, 0.935, -0.885), (0.14, 0.036, 0.042), M.Tail, bevel=0.006 if pb.mid else 0.0)
    if pb.mid:
        pb.tube([(0.0, 0.913, -0.76), (0.0, 0.74, -0.88)], 0.012, M.SatinBlack, smooth_path=False)
        pb.box((0.0, 0.70, -0.90), (0.17, 0.13, 0.014), M.PlateWhite, rot_deg=(-24, 0, 0), bevel=0.002)
        for s in (-1.0, 1.0):
            pb.box((s * 0.11, 0.75, -0.88), (0.045, 0.018, 0.020), M.Amber, bevel=0.003)


def _build_moto_engine_and_exhaust(pb, c):
    """Style-authentic 3D mechanical engine, radiator, headers & exhaust mufflers!"""
    if c.cruiser:
        # Authentic 60-Degree Air-Cooled V-Twin Engine + Chrome Rocker Covers + Round Air Cleaner + Twin Chrome Shotgun Exhausts!
        pb.box((0.0, 0.39, 0.02), (0.24, 0.23, 0.34), M.DarkMetal, bevel=0.024 if pb.mid else 0.0)
        pb.cyl((-0.15, 0.37, -0.04), (-0.06, 0.37, -0.04), 0.115, M.Chrome, segs=18 if pb.hi else 10)  # Primary derby cover
        pb.cyl((0.10, 0.53, 0.03), (0.165, 0.53, 0.03), 0.088, M.Chrome, segs=16 if pb.hi else 10)     # Chrome air cleaner

        for cyl_pitch, cz_off in ((28.0, 0.10), (-30.0, -0.06)):
            rad = math.radians(cyl_pitch)
            dir_v = Vector((0.0, math.cos(rad), math.sin(rad)))
            base_p = Vector((0.0, 0.44, 0.02 + cz_off * 0.3))
            top_p = base_p + dir_v * 0.23
            pb.cyl(base_p, top_p, 0.082, M.DarkMetal, segs=14 if pb.hi else 8)
            if pb.mid:
                fins = 8 if pb.hi else 4
                for fi in range(fins):
                    fp = base_p.lerp(top_p, (fi + 0.5) / float(fins))
                    pb.cyl(fp - dir_v * 0.005, fp + dir_v * 0.005, 0.102, M.Alloy, segs=12 if pb.hi else 8)
            # Polished Chrome Rocker Box Head!
            pb.box(top_p + dir_v * 0.032, (0.175, 0.068, 0.165), M.Chrome, rot_deg=(cyl_pitch, 0, 0), bevel=0.014 if pb.mid else 0.0)

        # Twin Sweeping Chrome Shotgun Exhaust Pipes along right (+X) flank
        if pb.mid:
            pb.tube([(0.08, 0.58, 0.18), (0.17, 0.42, 0.25), (0.18, 0.26, 0.05), (0.19, 0.25, -0.84)], 0.028, M.Chrome, smooth_path=True)
            pb.tube([(0.08, 0.55, -0.10), (0.18, 0.36, -0.22), (0.19, 0.33, -0.82)], 0.028, M.Chrome, smooth_path=True)
            pb.cyl((0.19, 0.25, -0.42), (0.19, 0.25, -0.88), 0.042, M.Chrome, segs=14 if pb.hi else 8)
            pb.cyl((0.19, 0.33, -0.38), (0.19, 0.33, -0.86), 0.042, M.Chrome, segs=14 if pb.hi else 8)
        return

    # Crankcase, Gearbox, Clutch & Stator Covers + Front Curved Liquid-Cooling Radiator
    eng_w = 0.22 if c.dirt else (0.24 if c.sport else 0.30)
    pb.box((0.0, 0.43, 0.05), (eng_w, 0.27, 0.34), M.Gunmetal, bevel=0.024 if pb.mid else 0.0)
    pb.box((0.0, 0.58, 0.15), (eng_w * 0.92, 0.22, 0.20), M.DarkMetal, rot_deg=(20, 0, 0), bevel=0.016 if pb.mid else 0.0)
    if pb.mid:
        for s in (-1.0, 1.0):
            pb.cyl((s * (eng_w * 0.45), 0.40, 0.01), (s * (eng_w * 0.58), 0.40, 0.01), 0.095, M.Copper if c.naked else M.Titanium, segs=16 if pb.hi else 10)
        if c.touring:
            # Signature BMW GS Opposing Boxer Cylinder Heads protruding from left & right flanks!
            for s in (-1.0, 1.0):
                pb.cyl((s * 0.12, 0.46, 0.14), (s * 0.29, 0.46, 0.14), 0.096, M.Gunmetal, segs=14 if pb.hi else 8)
                pb.box((s * 0.30, 0.46, 0.14), (0.045, 0.16, 0.18), M.Alloy, bevel=0.010)
        if not c.dirt:
            # Curved front aluminum water/oil radiator behind front wheel
            pb.box((0.0, 0.56, 0.36), (0.34, 0.24, 0.042), M.DarkMetal, rot_deg=(18, 0, 0), bevel=0.006)

    # Exhaust Headers & Sculpted Silencer!
    if pb.mid:
        if c.dirt:
            # High-mounted MX header + right-side under-fender aluminum oval silencer
            pb.tube([(0.06, 0.56, 0.24), (0.13, 0.52, 0.32), (0.13, 0.55, -0.05), (0.14, 0.76, -0.46)], 0.024, M.Titanium, smooth_path=True)
            pb.cyl((0.14, 0.76, -0.46), (0.14, 0.82, -0.80), 0.048, M.Alloy, segs=12)
            pb.cyl((0.14, 0.82, -0.80), (0.14, 0.83, -0.84), 0.036, M.Carbon, segs=12)
        else:
            # 4-into-1 Hydroformed Titanium Header Pipes + Upswept Right-Side Hexagonal Carbon/Titanium Exhaust!
            hdr_n = 4 if (c.naked or (c.sport and pb.hi)) else 2
            for hi in range(hdr_n):
                hx = lerp(-0.11, 0.11, hi / max(1.0, float(hdr_n - 1)))
                pb.tube([
                    (hx, 0.58, 0.24),
                    (hx * 0.95, 0.42, 0.35),
                    (hx * 0.5 + 0.04, 0.23, 0.20),
                    (0.08, 0.22, -0.18),
                ], 0.019, M.Titanium, smooth_path=True)
            muf_a = Vector((0.15, 0.26, -0.22))
            muf_b = Vector((0.20, 0.47 if not c.touring else 0.56, -0.68))
            pb.tube([(0.08, 0.22, -0.18), muf_a, muf_a.lerp(muf_b, 0.32)], 0.028, M.Titanium, smooth_path=True)
            pb.cyl(muf_a.lerp(muf_b, 0.30), muf_b, 0.044, M.Carbon if c.sport else M.Titanium, r1=0.056, segs=6 if pb.hi else 8)
            pb.cyl(muf_b, muf_b + (muf_b - muf_a).normalized() * 0.055, 0.048, M.Carbon, r1=0.034, segs=6 if pb.hi else 8)


def _build_moto_fairings(pb, c, panniers=False):
    """Aerodynamic supersport fairing (Sport), tall adventure fairing + panniers (Touring), or trellis frame (Naked)."""
    head_top = c.crown - Vector((0.0, 0.015, 0.0))
    head_bot = c.crown - Vector((0.0, 0.145, -0.04))
    pb.cyl(head_bot, head_top, 0.034, M.DarkMetal, segs=12)

    if c.naked:
        # Signature Ducati Monster Exposed Red Tubular Trellis Frame + Sculpted Angular Streetfighter Shrouds!
        for s in (-1.0, 1.0):
            p_ht = head_top + Vector((s * 0.035, -0.02, 0))
            p_hb = head_bot + Vector((s * 0.038, 0.01, 0))
            p_mid = Vector((s * 0.135, 0.68, 0.06))
            p_piv = Vector((s * 0.125, 0.43, -0.14))
            pb.tube([p_ht, p_mid, p_piv], 0.016, M.BremboRed, smooth_path=False)
            pb.tube([p_hb, p_mid], 0.014, M.BremboRed, smooth_path=False)
            pb.tube([p_hb, Vector((s * 0.13, 0.56, 0.12)), p_piv], 0.014, M.BremboRed, smooth_path=False)
            # Sculpted 3D boomerang streetfighter tank/radiator shroud + lower chin belly spoiler
            sh_rings = [
                [Vector((s * 0.13, 0.56, 0.38)), Vector((s * 0.19, 0.69, 0.42)), Vector((s * 0.16, 0.81, 0.36))],
                [Vector((s * 0.16, 0.58, 0.24)), Vector((s * 0.22, 0.72, 0.26)), Vector((s * 0.20, 0.84, 0.22))],
                [Vector((s * 0.14, 0.66, 0.10)), Vector((s * 0.18, 0.76, 0.11)), Vector((s * 0.16, 0.83, 0.10))],
            ]
            pb.loft(sh_rings, M.Paint, subsurf=1 if pb.hi else 0, auto_angle=46.0, outward_hint=(s, 0.1, 0.2))
            if pb.mid:
                pb.box((s * 0.12, 0.23, 0.16), (0.045, 0.09, 0.34), M.SatinBlack, rot_deg=(8, 6 * s, -12 * s), bevel=0.008)

    elif c.dirt:
        # Slim Motocross Tank Radiator Wing Shrouds!
        for s in (-1.0, 1.0):
            sh_rings = [
                [Vector((s * 0.10, 0.64, 0.42)), Vector((s * 0.16, 0.76, 0.46)), Vector((s * 0.13, 0.88, 0.38))],
                [Vector((s * 0.13, 0.68, 0.24)), Vector((s * 0.17, 0.80, 0.25)), Vector((s * 0.15, 0.91, 0.22))],
                [Vector((s * 0.10, 0.75, 0.06)), Vector((s * 0.13, 0.82, 0.06)), Vector((s * 0.11, 0.88, 0.06))],
            ]
            pb.loft(sh_rings, M.Paint, subsurf=1 if pb.hi else 0, auto_angle=46.0, outward_hint=(s, 0.1, 0.15))

    elif c.sport or c.touring:
        # Fixed Frame-Mounted Aerodynamic Front Nose Cowl + Twin LED Headlamps + Bubble Windscreen (M.Glass)!
        nose_z = c.front.z + (0.035 if c.sport else -0.03)
        nose_y = 0.88 if c.sport else 0.98
        nose_w = 0.43 if c.sport else 0.45

        # Sculpted Subdivided Aerodynamic Nose Cowl
        n_rings = [
            [Vector((-0.07, nose_y - 0.05, nose_z + 0.08)), Vector((0.0, nose_y - 0.015, nose_z + 0.11)), Vector((0.07, nose_y - 0.05, nose_z + 0.08))],
            [Vector((-nose_w * 0.45, nose_y - 0.055, nose_z - 0.05)), Vector((0.0, nose_y + 0.05, nose_z - 0.02)), Vector((nose_w * 0.45, nose_y - 0.055, nose_z - 0.05))],
            [Vector((-nose_w * 0.52, nose_y + 0.01, nose_z - 0.23)), Vector((0.0, nose_y + 0.085, nose_z - 0.21)), Vector((nose_w * 0.52, nose_y + 0.01, nose_z - 0.23))],
        ]
        pb.loft(n_rings, M.Paint, subsurf=1 if pb.hi else 0, auto_angle=48.0, outward_hint=(0.0, 0.6, 0.8))
        # Central Ram-Air Intake (Sport) OR Compact Sharp Adventure Beak (Touring)
        if c.sport:
            pb.box((0.0, nose_y - 0.052, nose_z + 0.072), (0.082, 0.048, 0.055), M.DeepWell, bevel=0.006 if pb.mid else 0.0)
        else:
            pb.box((0.0, nose_y - 0.095, nose_z + 0.055), (0.17, 0.036, 0.19), M.Paint, taper_front=0.38, rot_deg=(14, 0, 0), bevel=0.010 if pb.mid else 0.0)

        # Twin Aggressive Narrow LED Projector Headlights (M.Head) — +yaw sweeps outer eyes backward along nose!
        for s in (-1.0, 1.0):
            pb.box((s * 0.132, nose_y - 0.024, nose_z + 0.018), (0.135, 0.046 if c.sport else 0.064, 0.055),
                   M.Head, rot_deg=(10, 22.0 * s, -10.0 * s if c.sport else -4.0 * s), bevel=0.008 if pb.mid else 0.0)

        # Curved Double-Bubble Clear Windscreen (M.Glass)
        ws_top_y = 1.22 if c.touring else 1.07
        ws_top_z = nose_z - (0.25 if c.touring else 0.28)
        ws_rings = []
        for h in (0.0, 0.5, 1.0):
            z = lerp(nose_z - 0.03, ws_top_z, h)
            y = lerp(nose_y + 0.04, ws_top_y, h)
            hw_w = lerp(0.155, 0.175 if c.touring else 0.135, h)
            ws_rings.append([
                Vector((-hw_w, y - 0.022, z - 0.02)),
                Vector((0.0, y + 0.016 * math.sin(math.pi * h), z + 0.02)),
                Vector((hw_w, y - 0.022, z - 0.02)),
            ])
        pb.loft(ws_rings, M.Glass, auto_angle=48.0, outward_hint=(0.0, 0.6, 0.8))

        # Sculpted Compound-Curved Catmull-Clark Supersport Fairings (Sport) OR Sculpted Adventure Cowls (Touring)
        for s in (-1.0, 1.0):
            if c.sport:
                f_rings = [
                    [Vector((s * 0.08, 0.22, 0.36)), Vector((s * 0.17, 0.48, 0.48)), Vector((s * 0.21, 0.72, 0.58)), Vector((s * 0.20, 0.87, 0.63))],
                    [Vector((s * 0.12, 0.20, 0.18)), Vector((s * 0.225, 0.50, 0.28)), Vector((s * 0.245, 0.72, 0.36)), Vector((s * 0.215, 0.86, 0.42))],
                    [Vector((s * 0.13, 0.20, -0.02)), Vector((s * 0.215, 0.48, 0.08)), Vector((s * 0.22, 0.68, 0.14)), Vector((s * 0.19, 0.82, 0.20))],
                    [Vector((s * 0.11, 0.22, -0.20)), Vector((s * 0.165, 0.45, -0.10)), Vector((s * 0.16, 0.64, -0.04)), Vector((s * 0.14, 0.76, 0.02))],
                ]
                pb.loft(f_rings, M.Paint, subsurf=1 if pb.hi else 0, auto_angle=48.0, outward_hint=(s, 0.1, 0.18))
                if pb.mid:
                    # MotoGP Carbon Downforce Aero Winglets + Fairing Mirrors + Lower Carbon Bellypan + Shark Gill Vent!
                    pb.box((s * 0.245, 0.76, 0.50), (0.10, 0.016, 0.14), M.Carbon, rot_deg=(12, 14.0 * s, -14.0 * s), bevel=0.004)
                    pb.box((s * 0.135, 0.215, 0.06), (0.045, 0.095, 0.50), M.Carbon, rot_deg=(0, 3.0 * s, -14.0 * s), bevel=0.006)
                    pb.box((s * 0.222, 0.58, 0.22), (0.025, 0.14, 0.12), M.DeepWell, rot_deg=(18, 8.0 * s, 0), bevel=0.004)
                    mp = Vector((s * 0.28, 1.01, nose_z - 0.12))
                    pb.tube([(s * 0.18, nose_y + 0.03, nose_z - 0.10), mp], 0.008, M.SatinBlack, smooth_path=False)
                    pb.box(mp, (0.125, 0.055, 0.038), M.Carbon, rot_deg=(0, 18.0 * s, 8.0 * s), bevel=0.008)
            else:
                adv_rings = [
                    [Vector((s * 0.13, 0.64, 0.52)), Vector((s * 0.21, 0.80, 0.54)), Vector((s * 0.19, 0.96, 0.48))],
                    [Vector((s * 0.17, 0.66, 0.34)), Vector((s * 0.24, 0.82, 0.36)), Vector((s * 0.22, 0.96, 0.32))],
                    [Vector((s * 0.14, 0.72, 0.14)), Vector((s * 0.19, 0.83, 0.16)), Vector((s * 0.17, 0.92, 0.15))],
                ]
                pb.loft(adv_rings, M.Paint, subsurf=1 if pb.hi else 0, auto_angle=46.0, outward_hint=(s, 0.15, 0.2))
                if pb.mid:
                    # Steel Adventure Engine Crash-Bars + Auxiliary LED Fog Lamps
                    pb.tube([(s * 0.12, 0.32, 0.26), (s * 0.29, 0.48, 0.28), (s * 0.25, 0.68, 0.24), (s * 0.12, 0.66, 0.14)],
                            0.013, M.Steel, smooth_path=True)
                    pb.cyl((s * 0.25, 0.71, 0.36), (s * 0.25, 0.71, 0.41), 0.025, M.Head, segs=10)

        # Glowing Full-Color TFT Dash inside the fairing cockpit!
        if pb.mid:
            pb.box((0.0, nose_y + 0.02, nose_z - 0.18), (0.145, 0.085, 0.024), M.SatinBlack, rot_deg=(-28, 0, 0), bevel=0.004)
            if pb.hi:
                pb.box((0.0, nose_y + 0.022, nose_z - 0.194), (0.125, 0.068, 0.008), M.DashGlow, rot_deg=(-28, 0, 0), bevel=0.0)

    # Under-Seat Subframe Side Covers & Trellis Subframe Struts (closes empty gap beneath rider saddle cleanly!)
    if not c.cruiser:
        for s in (-1.0, 1.0):
            pb.tube([
                Vector((s * 0.11, 0.46, -0.14)),
                Vector((s * 0.11, 0.75, -0.34)),
                Vector((s * 0.08, 0.86, -0.62)),
            ], 0.014, M.Gunmetal, smooth_path=False)
            sub_rings = [
                [Vector((s * 0.11, 0.56, -0.04)), Vector((s * 0.12, 0.74, -0.04))],
                [Vector((s * 0.11, 0.63, -0.22)), Vector((s * 0.125, 0.76, -0.22))],
                [Vector((s * 0.10, 0.74, -0.40)), Vector((s * 0.12, 0.80, -0.40))],
            ]
            pb.loft(sub_rings, M.SatinBlack, auto_angle=42.0, outward_hint=(s, 0.0, 0.0))

    if c.touring and pb.mid:
        pb.loft([[(s*w,y+dy,z) for s,dy in [(-1,0),(0,.036),(1,0)]]
                 for w,y,z in [(.145,.84,.51),(.125,.84,.78),(.086,.81,.94)]],
                M.Paint,outward_hint=(0,1,0))
    # Hard Adventure Side Pannier Cases (standard on Touring or optional panniers=True)
    if c.touring or panniers:
        for s in (-1.0, 1.0):
            pb.box((s * 0.265, 0.70, -0.60), (0.185, 0.32, 0.44), M.Alloy if c.touring else M.Carbon, bevel=0.018 if pb.mid else 0.0)
            if pb.mid:
                pb.box((s * 0.265, 0.84, -0.60), (0.192, 0.055, 0.45), M.SatinBlack, bevel=0.010)


def _build_moto_frame(pb, c, panniers=False):
    # 1. Twin-Spar Perimeter / Cradle Chassis Beams + Swingarm + Monoshock + Chain Drivetrain
    piv_z = -0.15
    piv_y = 0.42
    sw_w = 0.128

    for s in (-1.0, 1.0):
        # Twin-spar aluminum main frame beams (or steel cradle on Cruiser/Dirt)
        if not c.naked:
            pb.tube([
                c.crown - Vector((-s * 0.04, 0.08, 0.0)),
                Vector((s * 0.135, 0.68, 0.10)),
                Vector((s * sw_w, piv_y, piv_z)),
            ], 0.026 if (c.sport or c.touring) else 0.018, M.Gunmetal if not c.sport else M.Alloy, smooth_path=True)

        # Sculpted Aluminum Gullwing Rear Swingarm + Rear Axle Blocks
        ax_r = c.rear + Vector((s * sw_w, 0.0, 0.0))
        piv_p = Vector((s * sw_w, piv_y, piv_z))
        mid_sw = ax_r.lerp(piv_p, 0.52) + Vector((0.0, 0.025 if not c.cruiser else 0.0, 0.0))
        pb.box(mid_sw, (0.036, 0.072 if not c.cruiser else 0.048, (piv_p - ax_r).length + 0.04),
               M.SatinBlack if c.cruiser else M.Gunmetal,
               rot_deg=(-math.degrees(math.atan2(piv_p.y - ax_r.y, piv_p.z - ax_r.z)), 0, 0),
               bevel=0.008 if pb.mid else 0.0)

        # Rider Footpegs & Rearset Brackets
        if pb.mid:
            peg_z = -0.22 if c.sport else (0.28 if c.cruiser else -0.12)
            peg_y = 0.39 if c.sport else (0.30 if c.cruiser else 0.35)
            pb.cyl((s * 0.13, peg_y, peg_z), (s * 0.25, peg_y, peg_z), 0.013, M.Alloy, segs=8)

    if pb.mid:
        base = Vector((-.143,peg_y,peg_z))
        foot = base+Vector((-.032,-.078,-.246))
        pb.cyl(base,foot,.011,M.Steel,segs=6)
        pb.box(foot,(.05,.015,.061),M.DarkMetal,bevel=0)
        if c.touring:
            for sign in (-1,1):
                pb.tube([(sign*.09,.85,-.53),(sign*.14,.92,-.7),(sign*.14,.92,-.91),
                         (0,.92,-.91)],.011,M.Steel,segs=6,smooth_path=False)
    if pb.mid:
        # Continuous engine cradle and foot-rest carriers.
        for side in (-1,1):
            x=side*(.127 if c.dirt else .151)
            pb.tube([(side*.06,.79,c.crown.z),(x,.52,.288),(x,.245,.156),
                     (x,.242,-.12),(side*.10,.49,-.2),(side*.08,.70,-.31)],
                    .018,M.Chrome if c.cruiser else M.Gunmetal,segs=7,smooth_path=False)
            pb.cyl((x,.25,-.11),(side*.145,peg_y,peg_z),.014,M.Alloy,segs=5)
            if pb.hi:
                x=side*(.131 if c.dirt else (.144 if c.sport else .175))
                for i in range(8):
                    y=.40+.076*math.sin(i*math.pi/4)
                    z=.01+.076*math.cos(i*math.pi/4)
                    if not c.cruiser:
                        pb.cyl((x-side*.009,y,z),(x+side*.004,y,z),.006,M.Chrome,segs=6)
                if c.dirt:
                    for i in range(7):
                        pb.box((side*.107,.512+i*.021,.146),(.018,.009,.153),M.Alloy,bevel=0)
                if c.cruiser:
                    pb.cyl((side*.118,.46,-.16),(side*.12,.64,-.46),.021,M.Chrome,segs=8)
                    pb.cyl((side*.12,.64,-.46),(side*.12,.34,-.78),.024,M.Chrome,segs=8)
        if c.dirt:
            pb.cyl((0,.77,.51),(0,.846,.61),.023,M.SatinBlack,segs=6)
        if c.sport:
            for sign in (-1,1):
                for j in range(3):
                    pb.box((sign*.242,.49+j*.058,.146+j*.018),(.024,.022,.19),
                           M.Carbon,rot_deg=(-16,0,0),bevel=0)
    # Rear Axle + Rear Progressive Coilover Monoshock + Rear Hugger Fender + Chain & Sprocket
    pb.cyl(c.rear - Vector((sw_w + 0.02, 0, 0)), c.rear + Vector((sw_w + 0.02, 0, 0)), 0.015, M.Alloy, segs=10)
    if pb.mid:
        sh_bot = Vector((0.0, 0.38, -0.34))
        sh_top = Vector((0.0, 0.66, -0.20))
        pb.cyl(sh_bot, sh_top, 0.022, M.Alloy, segs=8)
        if pb.hi:
            for k in range(6):
                u = 0.15 + 0.12 * k
                pb.cyl(sh_bot.lerp(sh_top, u), sh_bot.lerp(sh_top, u + 0.06), 0.038, M.OhlinsGold if c.sport else M.BremboRed, segs=10)

        # Left-side (-X) Rear Sprocket + 3D Drive Chain + Rear Brake Caliper on Right (+X)
        sp_x = -0.102
        pb.cyl((sp_x - 0.004, c.rear.y, c.rear.z), (sp_x + 0.004, c.rear.y, c.rear.z), 0.112, M.Alloy, segs=24 if pb.hi else 12)
        fr_sp = Vector((sp_x, piv_y, piv_z + 0.04))
        rr_sp = Vector((sp_x, c.rear.y, c.rear.z))
        pb.box((fr_sp + rr_sp) * 0.5 + Vector((0, 0.088, 0)), (0.016, 0.016, (fr_sp - rr_sp).length), M.DarkMetal, rot_deg=(7, 0, 0), bevel=0.002)
        pb.box((fr_sp + rr_sp) * 0.5 - Vector((0, 0.084, 0)), (0.016, 0.016, (fr_sp - rr_sp).length), M.DarkMetal, rot_deg=(-5, 0, 0), bevel=0.002)
        pb.box(c.rear + Vector((0.068, 0.064, 0.088)), (0.036, 0.072, 0.052), M.OhlinsGold, rot_deg=(28, 0, 0), bevel=0.006)

        if not (c.cruiser or c.dirt):
            _fender_arc(pb, c.rear, c.radius + 0.025, c.width * 0.72, 18.0, 74.0, M.Carbon if c.sport else M.SatinBlack, steps=8, drop_lip=0.018)

    # 2. Sculpted Fuel Tank, Saddle/Tail, Engine/Exhaust & Style Fairings
    _sculpted_moto_tank(pb, c)
    _sculpted_moto_saddle_and_tail(pb, c)
    _build_moto_engine_and_exhaust(pb, c)
    _build_moto_fairings(pb, c, panniers=panniers)


def _build_bike_frame(pb, c, rack=False, full_fender=False):
    b = c.crank
    ht_top = c.crown + Vector((0.0, 0.012, -0.004))
    ht_bot = c.crown - Vector((0.0, 0.125, -0.030))

    saddle_y = 0.805 if c.bmx else (0.955 if c.road else 0.935)
    saddle_z = -0.205 if c.bmx else -0.228
    saddle = Vector((0.0, saddle_y, saddle_z))
    seat_cluster = Vector((0.0, 0.55 if c.bmx else (0.69 if c.mountain else 0.77), saddle_z + 0.048))

    r_main = 0.018 if c.road else (0.016 if c.bmx else (0.023 if c.mountain else 0.017))

    # 1. Headtube + Headset Cups + Bottom Bracket Shell
    pb.cyl(ht_bot, ht_top, 0.023 if not c.electric else 0.027, M.Paint, segs=14 if pb.hi else 8)
    if pb.mid:
        pb.cyl(ht_top, ht_top + Vector((0, 0.012, 0)), 0.025, M.SatinBlack, segs=12)
        pb.cyl(ht_bot - Vector((0, 0.010, 0)), ht_bot, 0.025, M.SatinBlack, segs=12)
    pb.cyl(b - Vector((0.038, 0, 0)), b + Vector((0.038, 0, 0)), 0.024, M.Paint if not c.electric else M.Gunmetal, segs=14 if pb.hi else 8)

    # 2. Front Triangle Frame Tubes (Hydroformed / Swan Step-Through / Integrated E-Bike Battery / Aero Road!)
    pb.cyl(b, seat_cluster, r_main * 0.92, M.Paint, segs=12 if pb.hi else 8)  # Seattube

    if c.city:
        # Graceful Dutch Swan Step-Through Twin Curved Tubes!
        pb.tube([ht_bot + Vector((0, 0.02, 0)), Vector((0.0, 0.44, 0.16)), b + Vector((0, 0.02, 0))], 0.018, M.Paint, smooth_path=True)
        pb.tube([ht_top - Vector((0, 0.04, 0)), Vector((0.0, 0.52, 0.14)), b + Vector((0, 0.11, -0.02))], 0.016, M.Paint, smooth_path=True)
    elif c.electric:
        # Oversized Hydroformed E-Bike Battery Downtube + Mid-Drive Electric Motor + Glowing LED Charge Bar!
        dt_mid = (b + ht_bot) * 0.5 + Vector((0, 0.02, 0.01))
        rot_dt = math.degrees(math.atan2(ht_bot.y - b.y, ht_bot.z - b.z))
        pb.box(dt_mid, (0.068, 0.078, (ht_bot - b).length), M.Paint, rot_deg=(-rot_dt, 0, 0), bevel=0.016 if pb.mid else 0.0)
        pb.box(dt_mid - Vector((0, 0.012, -0.008)), (0.056, 0.058, (ht_bot - b).length * 0.72), M.SatinBlack, rot_deg=(-rot_dt, 0, 0), bevel=0.010 if pb.mid else 0.0)
        if pb.hi:
            pb.box(dt_mid + Vector((0, 0.040, 0.02)), (0.014, 0.006, 0.16), M.DashGlow, rot_deg=(-rot_dt, 0, 0), bevel=0.0)
        # Sculpted Mid-Drive Bosch/Shimano Motor Housing around Bottom Bracket
        pb.box(b + Vector((0, -0.005, 0.022)), (0.108, 0.125, 0.175), M.Gunmetal, bevel=0.024 if pb.mid else 0.0)
        pb.tube([seat_cluster, ht_top - Vector((0, 0.03, 0))], 0.020, M.Paint, smooth_path=False)
    elif c.road:
        # Bladed Aero Kamm-Tail Carbon Road Downtube & Horizontal Aero Toptube!
        dt_mid = (b + ht_bot) * 0.5
        rot_dt = math.degrees(math.atan2(ht_bot.y - b.y, ht_bot.z - b.z))
        pb.box(dt_mid, (0.028, 0.052, (ht_bot - b).length), M.Paint, rot_deg=(-rot_dt, 0, 0), bevel=0.008 if pb.mid else 0.0)
        pb.tube([seat_cluster, ht_top - Vector((0, 0.022, 0))], 0.018, M.Paint, smooth_path=False)
        if pb.mid:
            # Downtube Carbon Bidon Cage + Sports Water Bottle
            bc_p = dt_mid + Vector((0, 0.048, -0.02))
            pb.cyl(bc_p - Vector((0, 0.05, 0.06)), bc_p + Vector((0, 0.05, 0.06)), 0.036, M.SatinBlack, segs=12)
    elif c.mountain:
        # Curved Hydroformed Enduro MTB Frame + Piggyback Air/Coil Rear Suspension Shock & Rocker Linkage!
        pb.tube([b + Vector((0, 0.01, 0.03)), Vector((0.0, 0.44, 0.18)), ht_bot + Vector((0, 0.015, 0))], 0.025, M.Paint, smooth_path=True)
        pb.tube([seat_cluster, Vector((0.0, 0.75, 0.12)), ht_top - Vector((0, 0.03, 0))], 0.021, M.Paint, smooth_path=True)
        if pb.mid:
            sh_low = b + Vector((0.0, 0.095, 0.095))
            sh_hi = seat_cluster + Vector((0.0, -0.055, 0.085))
            pb.cyl(sh_low, sh_hi, 0.021, M.SatinBlack, segs=10)
            pb.cyl(sh_low, sh_low.lerp(sh_hi, 0.55), 0.014, M.OhlinsGold, segs=10)
            pb.box(sh_hi, (0.048, 0.028, 0.095), M.DarkMetal, rot_deg=(-20, 0, 0), bevel=0.004)
    else:
        # BMX Chromoly Diamond Frame with Headtube Gusset
        pb.cyl(b, ht_bot + Vector((0, 0.015, 0)), 0.019, M.Paint, segs=10)
        pb.cyl(seat_cluster, ht_top - Vector((0, 0.025, 0)), 0.018, M.Paint, segs=10)

    if pb.mid:
        if c.bmx:
            pb.loft([[(x,.618,.221),(x,.679,.344),(x,.526,.299)] for x in (-.008,.008)],
                    M.Paint,closed_ring=True,cap_ends=True)
        pb.cyl(c.rear-Vector((.075,0,0)),c.rear+Vector((.075,0,0)),.009,M.Steel,segs=8)
        if pb.hi:
            for side in (-1,1):
                pb.cyl(c.rear+Vector((side*.058,0,0)),c.rear+Vector((side*.078,0,0)),.016,M.Gunmetal,segs=6)
            for y in (.012,.02,.028):
                pb.cyl(ht_bot+Vector((0,y,0)),ht_bot+Vector((0,y+.003,0)),.024,M.Alloy,segs=10)
            pb.cyl(seat_cluster,seat_cluster+Vector((0,.017,-.004)),.025,M.SatinBlack,segs=12)
            pb.cyl(seat_cluster+Vector((-.03,.01,-.021)),seat_cluster+Vector((.03,.01,-.021)),.006,M.Alloy,segs=6)
    # 3. Rear Triangle (Chainstays + Seatstays + Dropouts)
    ss_attach = seat_cluster - Vector((0.0, 0.075 if c.road else 0.015, 0.0))  # Aero dropped seatstays on Road!
    drop_x = 0.062
    for s in (-1.0, 1.0):
        ax_r = c.rear + Vector((s * drop_x, 0.0, 0.0))
        pb.tube([b + Vector((s * 0.036, 0, 0)), Vector((s * 0.055, lerp(b.y, ax_r.y, 0.5), lerp(b.z, ax_r.z, 0.5))), ax_r],
                0.013, M.Paint if not c.mountain else M.SatinBlack, smooth_path=True)
        pb.tube([ss_attach + Vector((s * 0.016, 0, 0)), ax_r + Vector((0, 0.012, 0))], 0.011, M.Paint, smooth_path=False)
        if c.bmx and pb.mid:
            # Rear BMX Stunt Pegs!
            pb.cyl(ax_r, ax_r + Vector((s * 0.098, 0, 0)), 0.019, M.Steel, segs=10)

    if c.electric:
        pb.cyl(c.rear-Vector((.03,0,0)),c.rear+Vector((.03,0,0)),.086,M.Gunmetal,segs=24 if pb.hi else 10)
    if pb.mid and (c.mountain or c.road):
        # Twin spring rails hug the bottle, with a stop against the down tube.
        for side in (-1,1):
            pb.tube([b+Vector((0,.088,.14)), b+Vector((side*.033,.155,.113)),
                     b+Vector((side*.033,.25,.218)),b+Vector((0,.227 if c.mountain else .254,.302))],
                    .004,M.Carbon,segs=4,smooth_path=False)
            if c.road:
                pb.tube([b+Vector((0,.135,-.030)), b+Vector((side*.033,.133,.046)),
                         b+Vector((side*.033,.287,.017)), b+Vector((0,.298,-.063))],
                        .004,M.Alloy,segs=4,smooth_path=False)
    # 4. Seatpost Collar, Seatpost & Ergonomic Sculpted Bicycle Saddle (Narrow Nose -> Flared Sit-Bone Wings!)
    if pb.mid:
        pb.cyl(seat_cluster - Vector((0, 0.008, 0)), seat_cluster + Vector((0, 0.016, 0)), r_main * 1.18, M.SatinBlack, segs=10)
    pb.cyl(seat_cluster, saddle - Vector((0, 0.018, 0)), 0.014, M.SatinBlack if not c.city else M.Chrome, segs=10)

    sad_mat = M.LeatherBrown if c.city else M.LeatherBlack
    sad_w = 0.105 if c.city else (0.074 if c.road else 0.085)
    sad_rings = [
        [Vector((0, saddle.y - 0.024, saddle.z - 0.130)), Vector((-sad_w, saddle.y + 0.004, saddle.z - 0.130)),
         Vector((0, saddle.y + 0.024, saddle.z - 0.130)), Vector((sad_w, saddle.y + 0.004, saddle.z - 0.130))],
        [Vector((0, saddle.y - 0.028, saddle.z - 0.045)), Vector((-sad_w * 0.80, saddle.y + 0.004, saddle.z - 0.045)),
         Vector((0, saddle.y + 0.020, saddle.z - 0.045)), Vector((sad_w * 0.80, saddle.y + 0.004, saddle.z - 0.045))],
        [Vector((0, saddle.y - 0.018, saddle.z + 0.065)), Vector((-0.028, saddle.y + 0.003, saddle.z + 0.065)),
         Vector((0, saddle.y + 0.016, saddle.z + 0.065)), Vector((0.028, saddle.y + 0.003, saddle.z + 0.065))],
        [Vector((0, saddle.y - 0.010, saddle.z + 0.140)), Vector((-0.018, saddle.y + 0.002, saddle.z + 0.140)),
         Vector((0, saddle.y + 0.012, saddle.z + 0.140)), Vector((0.018, saddle.y + 0.002, saddle.z + 0.140))],
    ]
    pb.loft(sad_rings, sad_mat, closed_ring=True, cap_ends=True, subsurf=1 if pb.hi else 0)
    if pb.mid:
        for s in (-1.0, 1.0):
            pb.tube([saddle + Vector((s * 0.032, -0.020, -0.095)), saddle + Vector((s * 0.016, -0.024, -0.01)), saddle + Vector((s * 0.012, -0.012, 0.085))],
                    0.0038, M.Chrome if c.city else M.Steel, smooth_path=True)
    if c.city and pb.hi:
        # Brooks-style twin chrome saddle springs!
        for s in (-1.0, 1.0):
            pb.cyl(saddle + Vector((s * 0.052, -0.048, -0.095)), saddle + Vector((s * 0.052, -0.008, -0.095)), 0.016, M.Chrome, segs=8)

    # 5. Rear Mudguard, Luggage Carrier Rack (City / Electric / Optional) & Tail Reflector / LED!
    if c.city or c.electric or full_fender:
        _fender_arc(pb, c.rear, c.radius + 0.018, c.width * 0.80, -76.0, 56.0, M.Paint if c.city else M.SatinBlack, steps=12 if pb.hi else 6, drop_lip=0.014)

    if c.city or c.electric or rack:
        rk_y = c.rear.y + c.radius + 0.055
        pb.box((0.0, rk_y, c.rear.z + 0.02), (0.145, 0.016, 0.34), M.Alloy if not c.city else M.Paint, bevel=0.005 if pb.mid else 0.0)
        if pb.mid:
            for s in (-1.0, 1.0):
                pb.cyl(c.rear + Vector((s * drop_x, 0.02, 0)), Vector((s * 0.068, rk_y, c.rear.z - 0.11)), 0.007, M.Alloy, segs=6)
                pb.cyl(seat_cluster - Vector((0, 0.04, 0)), Vector((s * 0.068, rk_y, c.rear.z + 0.16)), 0.007, M.Alloy, segs=6)
        pb.box((0.0, rk_y - 0.005, c.rear.z - 0.158), (0.058, 0.026, 0.020), M.Tail, bevel=0.004 if pb.mid else 0.0)
    else:
        pb.cyl(saddle-Vector((0,.055,0)),saddle-Vector((0,.055,.055)),.009,M.SatinBlack,segs=6)
        # Seatpost / Seatstay Red LED Safety Taillight
        pb.box(saddle - Vector((0.0, 0.055, 0.055)), (0.032, 0.048, 0.024), M.Tail, bevel=0.004 if pb.mid else 0.0)

    # 6. Multi-Speed Cassette, Rear Derailleur, Drive Chain & Left Rear Disc Brake Caliper
    if pb.mid:
        pb.box(c.rear + Vector((-0.042, 0.048, 0.052)), (0.026, 0.050, 0.036), M.Gunmetal, rot_deg=(28, 0, 0), bevel=0.004)
        cas_x = 0.052
        cas_r = 0.034 if c.bmx else (0.068 if c.mountain else 0.052)
        pb.cyl((cas_x - 0.012, c.rear.y, c.rear.z), (cas_x + 0.004, c.rear.y, c.rear.z), cas_r, M.Steel, r1=0.024, segs=20 if pb.hi else 10)
        if not c.bmx:
            # Rear Derailleur Cage & Jockey Pulley
            jock = Vector((cas_x + 0.008, c.rear.y - cas_r - 0.042, c.rear.z + 0.018))
            pb.box((Vector((cas_x + 0.008, c.rear.y, c.rear.z)) + jock) * 0.5, (0.014, 0.088, 0.028), M.SatinBlack, rot_deg=(18, 0, 0), bevel=0.003)
            pb.cyl(jock - Vector((0.006, 0, 0)), jock + Vector((0.006, 0, 0)), 0.018, M.DarkMetal, segs=8)
        # Upper & Lower Tensioned Bicycle Chain Runs
        ring_r = 0.068 if c.bmx else (0.104 if c.road else 0.088)
        fr_top = Vector((0.058, b.y + ring_r * 0.94, b.z))
        rr_top = Vector((cas_x, c.rear.y + cas_r * 0.88, c.rear.z))
        fr_bot = Vector((0.058, b.y - ring_r * 0.94, b.z))
        rr_bot = Vector((cas_x, c.rear.y - cas_r - (0.042 if not c.bmx else 0.0), c.rear.z))
        pb.tube([fr_top, rr_top], 0.0045, M.DarkMetal, segs=5, smooth_path=False)
        pb.tube([fr_bot, rr_bot, Vector((cas_x, c.rear.y - cas_r * 0.85, c.rear.z - 0.015))], 0.0045, M.DarkMetal, segs=5, smooth_path=False)
        if c.city:
            # Painted upper chain-guard cover on Dutch City Bike!
            cg_mid = (fr_top + rr_top) * 0.5 + Vector((0.012, 0.004, 0.0))
            pb.box(cg_mid, (0.026, 0.056, (fr_top - rr_top).length + 0.14), M.Paint, rot_deg=(6, 0, 0), bevel=0.008)


def build_cycle_luggage(style, lod):
    """Optional bolt-on pannier cases (motorcycles) or rear carrier rack (bicycles) for extra == 1 customization."""
    c = CycleSpec(style, 0)
    pb = PartBuilder(lod, pivot=(0.0, 0.0, 0.0))
    if c.motor:
        for s in (-1.0, 1.0):
            pb.box((s * 0.265, 0.70, -0.60), (0.18, 0.30, 0.42), M.Carbon, bevel=0.016 if pb.mid else 0.0)
    else:
        rk_y = c.rear.y + c.radius + 0.055
        pb.box((0.0, rk_y, c.rear.z + 0.02), (0.145, 0.016, 0.34), M.Alloy, bevel=0.004 if pb.mid else 0.0)
        if pb.mid:
            for s in (-1.0, 1.0):
                pb.cyl(c.rear + Vector((s * 0.062, 0.02, 0)), Vector((s * 0.068, rk_y, c.rear.z - 0.11)), 0.007, M.Alloy, segs=6)
    return pb


def export_cycle_style(style, out_folder):
    clear_scene()
    is_moto = style in MOTO_STYLES
    prefix = "Moto" if is_moto else "Bike"
    groups = {
        "Frame": [build_cycle_frame(style, l, panniers=False, full_fender=False) for l in range(3)],
        "Fork": [build_cycle_fork(style, l, bars=0, full_fender=False) for l in range(3)],
        "Luggage": [build_cycle_luggage(style, l) for l in range(3)],
    }
    if not is_moto:
        groups["Crank"] = [build_bike_crank(style, l) for l in range(3)]
    return evaluate_and_export_fbx(groups, f"{out_folder}/{prefix}_{style}.fbx", ao_dist=0.95, ground_ao=True)


def export_all_cycles(out_folder):
    report = {}
    for style in ALL_CYCLES:
        prefix = "Moto" if style in MOTO_STYLES else "Bike"
        report[f"{prefix}_{style}"] = export_cycle_style(style, out_folder)
    return report
