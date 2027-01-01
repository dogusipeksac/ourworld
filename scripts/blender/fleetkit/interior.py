"""High-Craft Parametric Automotive Interior Builder for GRIDROAM (Blender 5.3).

Strictly preserves every car's exterior bodywork, glass, wheels, origin, scale, and Chassis.Of(style) envelope.
Computes exact inner cabin boundaries directly from CarArchitect's exterior surface functions (side_point,
roof_point, deck_point, belt_y, floor_y) so zero interior geometry ever protrudes through outer panels or glass,
and zero holes or exterior backfaces are ever visible from inside the cabin.

Supports progressive 3-stage authoring & multi-angle visual verification:
  stage=1: Ergonomic layout blockout (37cm steering wheel, 50cm seats, shared -0.38m driver axis, 175cm clearances)
  stage=2: Sculpted curved main forms (lofted dash, bolstered seats, contoured door cards, carpet tub, headliner, pillars)
  stage=3: Full production cockpit details & multi-material finishes (gauges, infotainment, 4 vents, glovebox,
           steering wheel spokes/buttons + stalks, shifter/cupholders/armrest/climate, door handles/switches/speakers,
           3 sport pedals, rearview mirror, sun visors, seatbelts, red contrast stitching & brushed aluminum trim).

Supports optional `part_groups_out` dict so editable master .blend files keep every interior component as a
separate, clearly named Blender object (with INT_SteeringWheel pivoted on its own rotation axis!).
"""
import math
from mathutils import Euler, Matrix, Vector
from fk import M, PartBuilder, lerp, smooth01


# Real-world interior ergonomics constants
DRIVER_AXIS_X = -0.38       # Shared axis for driver seat, 37cm steering wheel, instrument cluster & brake pedal
PASSENGER_AXIS_X = 0.38
STEERING_WHEEL_RADIUS_STD = 0.185   # 37.0 cm diameter
STEERING_WHEEL_RADIUS_SPORT = 0.180 # 36.0 cm diameter on tight GT/Coupe cockpits
STEERING_TILT_DEG = 24.0
SEAT_WIDTH_M = 0.50         # 50 cm real-world front bucket seat width


class CabinMetrics:
    """Extracts exact watertight inner cabin envelope from an untouched CarArchitect exterior."""

    def __init__(self, arch):
        self.arch = arch
        c = arch.c
        self.c = c
        self.hw = arch.hw
        self.H = arch.H
        self.floor_y = arch.floor_y
        self.carpet_y = arch.floor_y + 0.085  # Top of molded cabin floor carpet

        # Longitudinal cabin bounds strictly inside exterior windshield cowl & rear glass sill
        self.z_fw = c["front"] - 0.015        # Front firewall / toe-board top
        self.z_back = c["rear"] + 0.055       # Rear bulkhead / parcel shelf rear edge
        if arch.van:
            # Van has full cargo bulkhead behind front cab seats!
            self.z_back = max(c["rear"] + 0.12, 0.02)
        elif arch.pickup:
            self.z_back = c["rear"] + 0.065

        # Dashboard & steering wheel coordinates (exact match with VehicleOccupants.GetSteeringWheelSpec!)
        self.dash_z = c["front"] - 0.28
        self.dash_y = c["belt"] - 0.08
        self.sw_center = Vector((DRIVER_AXIS_X, self.dash_y + 0.07, self.dash_z - 0.30))
        self.sw_radius = STEERING_WHEEL_RADIUS_SPORT if arch.gt else STEERING_WHEEL_RADIUS_STD
        self.sw_tilt = math.radians(STEERING_TILT_DEG)

        # Ergonomic front seat placement for a 175 cm driver:
        #   - Cushion top allows thighs to clear bottom of 37 cm steering wheel & head to clear headliner
        #   - Backrest sits ~0.50 m behind steering wheel center for natural ~130 deg arm bend
        low_sport = arch.gt or arch.coupe
        self.seat_y = (
            min(0.64, max(0.20, arch.H - 1.04))
            if low_sport
            else min(0.66, max(0.28, arch.H - 0.99))
        )
        # Ensure seat base always clears molded floor carpet with real rail height (>= 0.07m)
        self.seat_y = max(self.seat_y, self.carpet_y + 0.075)
        base_seat_z = 0.84 if arch.van else (0.14 if arch.pickup else (-0.06 if arch.gt else -0.22))
        self.seat_z = max(base_seat_z - 0.04, min(self.sw_center.z - 0.44, self.sw_center.z - 0.50))

        # Rear bench seat placement on 4-door / SUV / Compact models (with comfortable knee room)
        self.has_rear_bench = (not arch.sport) and (not arch.van) and (not arch.pickup) and ((self.seat_z - self.z_back) > 0.78)
        if self.has_rear_bench:
            self.rear_seat_z = max(self.z_back + 0.38, self.seat_z - 0.82)
            self.rear_seat_y = self.seat_y + 0.025
        else:
            self.rear_seat_z = self.z_back + 0.25
            self.rear_seat_y = self.seat_y

        # Pedal plane in front footwell (ergonomic ~0.82-0.88m forward of H-point)
        self.pedal_z = self.dash_z + 0.14
        self.pedal_y = self.carpet_y + 0.14

    def inner_side_x(self, side, z, y_norm=0.55, margin=0.072):
        """Exact safe inner cabin wall X coordinate strictly inside exterior body flank at (z, y_norm)."""
        v = 0.14 + 0.82 * max(0.0, min(1.0, y_norm))
        ext_x = abs(self.arch.side_point(side, z, v).x)
        # Also clamp against wheel-arch tub protrusion at front/rear wheel wells
        for ax in (self.arch.axle_r, self.arch.axle_f):
            dz = abs(z - ax)
            if dz < self.arch.r_arch * 1.05:
                well_in = max(0.36, self.arch.track - self.arch.tyre * 0.78)
                blend = 1.0 - smooth01((dz - self.arch.r_arch * 0.72) / (self.arch.r_arch * 0.33))
                ext_x = min(ext_x, lerp(ext_x, well_in + margin, blend))
        return side * max(0.56, ext_x - margin)

    def inner_belt_y(self, z):
        return self.arch.belt_y(z) - 0.018

    def inner_roof_pt(self, x_norm, t, inset_y=0.026, scale_x=0.955):
        p = self.arch.roof_point(x_norm * scale_x, t)
        return Vector((p.x, p.y - inset_y, p.z))

    def inner_side_glass_pt(self, side, t_long, h_vert, inset_x=0.030):
        z_sill = lerp(self.c["rear"], self.c["front"], t_long)
        sill = self.arch.side_point(side, z_sill, 1.0)
        top = self.arch.roof_point(side, t_long)
        bulge = side * (0.026 * math.sin(math.pi * h_vert) - inset_x)
        return sill.lerp(top, h_vert) + Vector((bulge, -0.016 * h_vert, 0.0))


class _TaggedRouter:
    """Routes geometry either into CarArchitect's shared PartBuilder (for Unity FBX) OR into named per-part
    PartBuilders (for the editable multi-object master .blend file where every part is a separate object!)."""

    def __init__(self, shared_pb, lod, named_parts=None):
        self.shared_pb = shared_pb
        self.lod = lod
        self.named_parts = named_parts  # dict: name -> PartBuilder

    def for_part(self, name, pivot=(0.0, 0.0, 0.0)):
        if self.named_parts is None:
            return self.shared_pb
        pb = self.named_parts.get(name)
        if pb is None:
            pb = PartBuilder(self.lod, pivot=pivot)
            self.named_parts[name] = pb
        return pb


# ==============================================================================
# STAGE 1: ERGONOMIC LAYOUT & PROPORTION BLOCKOUT
# ==============================================================================
def _build_stage1_blockout(m, router):
    """Simple clean masses verifying exact 175cm ergonomics, 37cm wheel, 50cm seats & zero exterior bleed."""
    pb = router.for_part("INT_CarpetFloor")
    z0, z1 = m.z_back, m.z_fw
    w_fl = abs(m.inner_side_x(1.0, 0.0, 0.15, margin=0.085)) * 2.0
    pb.box((0.0, m.carpet_y - 0.02, (z0 + z1) * 0.5), (w_fl, 0.04, z1 - z0), M.IntCarpet, bevel=0.0)
    # Firewall toe-board
    pb.box((0.0, (m.carpet_y + m.dash_y) * 0.5, z1 - 0.04), (w_fl * 0.94, m.dash_y - m.carpet_y, 0.06), M.IntCarpet, rot_deg=(-22, 0, 0), bevel=0.0)

    # Headliner blockout
    pb = router.for_part("INT_Headliner")
    rings = []
    for j in range(5):
        t = j / 4.0
        rings.append([m.inner_roof_pt(xn, t) for xn in (-1.0, -0.5, 0.0, 0.5, 1.0)])
    pb.loft(rings, M.IntHeadliner, auto_angle=45.0, outward_hint=(0.0, -1.0, 0.0))

    # Door inner cards blockout
    for side, tag in ((-1.0, "INT_DoorPanel_L"), (1.0, "INT_DoorPanel_R")):
        pb = router.for_part(tag)
        w_rings = []
        for k in range(5):
            zk = lerp(z0, z1, k / 4.0)
            y_top = m.inner_belt_y(zk)
            w_rings.append([
                Vector((m.inner_side_x(side, zk, 0.12, 0.08), m.carpet_y, zk)),
                Vector((m.inner_side_x(side, zk, 0.55, 0.075), lerp(m.carpet_y, y_top, 0.52), zk)),
                Vector((m.inner_side_x(side, zk, 0.96, 0.068), y_top, zk)),
            ])
        pb.loft(w_rings, M.IntMattePlastic, auto_angle=42.0, outward_hint=(-side, 0.15, 0.0))

    # Dashboard + Instrument Hood + Screen blockout
    pb = router.for_part("INT_Dashboard")
    dw = abs(m.inner_side_x(1.0, m.dash_z, 0.85, 0.072)) * 2.0
    pb.box((0.0, m.dash_y, m.dash_z), (dw, 0.24, 0.44), M.IntMattePlastic, bevel=0.025)
    pb.box((DRIVER_AXIS_X, m.dash_y + 0.135, m.dash_z - 0.07), (0.34, 0.11, 0.20), M.IntMattePlastic, bevel=0.015)
    pb.box((0.02, m.dash_y + 0.115, m.dash_z - 0.19), (0.24, 0.135, 0.025), M.IntScreenBase, rot_deg=(-12, -5, 0), bevel=0.005)

    # Center console blockout connecting smoothly into lower dashboard
    pb = router.for_part("INT_CenterConsole")
    cz0 = m.seat_z - 0.28
    cz1 = m.dash_z - 0.08
    pb.box((0.0, (m.carpet_y + m.seat_y + 0.18) * 0.5, (cz0 + cz1) * 0.5),
           (0.24, (m.seat_y + 0.18) - m.carpet_y, cz1 - cz0), M.IntMattePlastic, bevel=0.018)

    # Steering wheel (exact 37cm diameter on DRIVER_AXIS_X)
    pb = router.for_part("INT_SteeringWheel", pivot=tuple(m.sw_center))
    ring_pts = []
    for i in range(20):
        a = 2.0 * math.pi * i / 20.0
        dy = math.cos(a) * m.sw_radius
        dx = math.sin(a) * m.sw_radius
        ring_pts.append(m.sw_center + Vector((dx, dy * math.cos(m.sw_tilt), dy * math.sin(m.sw_tilt))))
    pb.tube(ring_pts, 0.017, M.IntLeather, segs=8, closed=True, smooth_path=False)
    pb.cyl(m.sw_center - Vector((0, 0.01, 0.02)), m.sw_center + Vector((0, -0.02, 0.03)), 0.056, M.IntMattePlastic, segs=12)

    # Front 50cm seats (grounded on seat pedestals!)
    for side, tag in ((-1.0, "INT_Seat_FrontL"), (1.0, "INT_Seat_FrontR")):
        pb = router.for_part(tag)
        sx = side * abs(DRIVER_AXIS_X)
        pb.box((sx, (m.carpet_y + m.seat_y) * 0.5, m.seat_z), (0.38, max(0.05, m.seat_y - m.carpet_y), 0.42), M.DarkMetal, bevel=0.005)
        pb.box((sx, m.seat_y + 0.05, m.seat_z + 0.04), (SEAT_WIDTH_M, 0.12, 0.50), M.IntLeather, rot_deg=(6, 0, 0), bevel=0.025)
        pb.box((sx, m.seat_y + 0.34, m.seat_z - 0.21), (SEAT_WIDTH_M - 0.02, 0.58, 0.13), M.IntLeather, rot_deg=(-15, 0, 0), bevel=0.025)
        pb.box((sx, m.seat_y + 0.70, m.seat_z - 0.30), (0.22, 0.17, 0.10), M.IntLeather, rot_deg=(-8, 0, 0), bevel=0.022)

    # Rear bench blockout
    if m.has_rear_bench:
        pb = router.for_part("INT_Seat_RearBench")
        rw = abs(m.inner_side_x(1.0, m.rear_seat_z, 0.45, 0.09)) * 2.0
        pb.box((0.0, (m.carpet_y + m.rear_seat_y) * 0.5, m.rear_seat_z), (rw * 0.94, max(0.06, m.rear_seat_y - m.carpet_y), 0.44), M.IntCarpet, bevel=0.0)
        pb.box((0.0, m.rear_seat_y + 0.05, m.rear_seat_z + 0.03), (rw, 0.13, 0.48), M.IntLeather, rot_deg=(5, 0, 0), bevel=0.025)
        pb.box((0.0, m.rear_seat_y + 0.34, m.rear_seat_z - 0.19), (rw * 0.96, 0.54, 0.13), M.IntLeather, rot_deg=(-15, 0, 0), bevel=0.025)

    # Pedals blockout on driver axis
    pb = router.for_part("INT_Pedals")
    for px, pw, ph in ((-0.50, 0.06, 0.13), (DRIVER_AXIS_X, 0.08, 0.075), (-0.26, 0.05, 0.12)):
        pb.box((px, m.pedal_y, m.pedal_z), (pw, ph, 0.02), M.IntBrushedAlu, rot_deg=(-28, 0, 0), bevel=0.004)


# ==============================================================================
# STAGE 2 & 3 HELPERS: SCULPTED AUTOMOTIVE SURFACES (ZERO FLAT BOXES!)
# ==============================================================================
def _build_carpet_and_bulkheads(m, router, hi):
    """Molded carpet floor pan, sculpted transmission tunnel, raked front firewall, kick panels & rear bulkhead."""
    pb = router.for_part("INT_CarpetFloor")
    z0, z1 = m.z_back, m.z_fw
    nz = 7 if hi else 4
    tun_hw = 0.135
    tun_h = 0.135 if not m.arch.van else 0.085

    # Continuous lofted cabin carpet floor with raised central transmission tunnel!
    floor_rings = []
    for j in range(nz + 1):
        u = j / float(nz)
        z = lerp(z0 - 0.03, z1 + 0.03, u)
        # Toe-board curves smoothly upward at front firewall (last 2 stations!)
        toe_rise = 0.24 * (smooth01((u - 0.78) / 0.22) ** 1.30)
        # Slight rear heel-pan step under rear bench
        rear_step = 0.05 * (1.0 - smooth01(u / 0.18)) if m.has_rear_bench else 0.0
        y_base = m.carpet_y + toe_rise + rear_step
        xL = m.inner_side_x(-1.0, z, 0.12, margin=0.055)
        xR = m.inner_side_x(1.0, z, 0.12, margin=0.055)
        th = tun_h * (1.0 - 0.35 * smooth01((u - 0.84) / 0.16))
        floor_rings.append([
            Vector((xL, y_base + 0.075, z)),            # Left rocker sill tuck (seals kick-panel corner!)
            Vector((xL + 0.045, y_base, z)),            # Left footwell floor
            Vector((-tun_hw - 0.04, y_base, z)),        # Tunnel left foot
            Vector((-tun_hw * 0.72, y_base + th, z)),   # Tunnel left crown
            Vector((tun_hw * 0.72, y_base + th, z)),    # Tunnel right crown
            Vector((tun_hw + 0.04, y_base, z)),         # Tunnel right foot
            Vector((xR - 0.045, y_base, z)),            # Right footwell floor
            Vector((xR, y_base + 0.075, z)),            # Right rocker sill tuck
        ])
    pb.loft(floor_rings, M.IntCarpet, auto_angle=44.0, outward_hint=(0.0, 1.0, 0.0))

    # Sealed front firewall bulkhead + outer footwell kick corners rising straight into cowl/under-dash (ZERO daylight holes!)
    fw_y0 = m.carpet_y - 0.01
    fw_y1 = m.arch.belt_y(z1) + 0.03
    fw_xL0 = m.inner_side_x(-1.0, z1, 0.18, margin=0.046)
    fw_xR0 = m.inner_side_x(1.0, z1, 0.18, margin=0.046)
    fw_xL1 = m.inner_side_x(-1.0, z1, 0.96, margin=0.044)
    fw_xR1 = m.inner_side_x(1.0, z1, 0.96, margin=0.044)
    pb.loft([
        [Vector((fw_xL0, fw_y0, z1 + 0.01)), Vector((0.0, fw_y0, z1 + 0.04)), Vector((fw_xR0, fw_y0, z1 + 0.01))],
        [Vector((fw_xL0, fw_y0 + 0.24, z1 + 0.02)), Vector((0.0, fw_y0 + 0.24, z1 + 0.05)), Vector((fw_xR0, fw_y0 + 0.24, z1 + 0.02))],
        [Vector((fw_xL1, fw_y1, z1 + 0.01)), Vector((0.0, fw_y1, z1 + 0.04)), Vector((fw_xR1, fw_y1, z1 + 0.01))],
    ], M.IntLowerPlastic, auto_angle=40.0, outward_hint=(0.0, 0.15, -1.0))

    # Sealed rear cabin bulkhead & parcel shelf behind rear seats (blocks trunk / exterior backfaces!)
    rb_y0 = m.carpet_y + 0.04
    rb_y1 = m.inner_belt_y(z0) + 0.010
    rb_xL0 = m.inner_side_x(-1.0, z0, 0.30, margin=0.072)
    rb_xR0 = m.inner_side_x( 1.0, z0, 0.30, margin=0.072)
    rb_xL1 = m.inner_side_x(-1.0, z0, 0.98, margin=0.088)
    rb_xR1 = m.inner_side_x( 1.0, z0, 0.98, margin=0.088)
    pb.loft([
        [Vector((rb_xL0, rb_y0, z0)), Vector((0.0, rb_y0, z0)), Vector((rb_xR0, rb_y0, z0))],
        [Vector((rb_xL1, rb_y1, z0)), Vector((0.0, rb_y1, z0)), Vector((rb_xR1, rb_y1, z0))],
    ], M.IntLowerPlastic if (m.arch.van or m.arch.pickup) else M.IntCarpet, auto_angle=40.0, outward_hint=(0.0, 0.1, 1.0))

    # Rear parcel shelf (sedan/coupe/executive) cleanly closing rear window lower lip
    if not (m.arch.van or m.arch.pickup or m.arch.utility or m.arch.compact):
        ps_z1 = min(m.rear_seat_z - 0.14 if m.has_rear_bench else m.seat_z - 0.25, z0 + 0.36)
        if ps_z1 > z0 + 0.06:
            ps_xL0 = m.inner_side_x(-1.0, z0 - 0.03, 0.98, margin=0.095)
            ps_xR0 = m.inner_side_x( 1.0, z0 - 0.03, 0.98, margin=0.095)
            ps_xL1 = m.inner_side_x(-1.0, ps_z1,     0.98, margin=0.085)
            ps_xR1 = m.inner_side_x( 1.0, ps_z1,     0.98, margin=0.085)
            pb.loft([
                [Vector((ps_xL0, rb_y1, z0 - 0.03)), Vector((0.0, rb_y1 + 0.01, z0 - 0.03)), Vector((ps_xR0, rb_y1, z0 - 0.03))],
                [Vector((ps_xL1, rb_y1 - 0.02, ps_z1)), Vector((0.0, rb_y1 - 0.01, ps_z1)), Vector((ps_xR1, rb_y1 - 0.02, ps_z1))],
            ], M.IntCarpet, auto_angle=40.0, outward_hint=(0.0, 1.0, 0.0))

    # Sculpted driver & front passenger carpeted floor mats with subtle red edging (LOD0)
    if hi:
        mat_z = (m.seat_z + 0.22 + m.pedal_z - 0.08) * 0.5
        mat_len = max(0.32, (m.pedal_z - 0.06) - (m.seat_z + 0.20))
        for side in (-1.0, 1.0):
            mx = side * 0.42
            pb.box((mx, m.carpet_y + 0.008, mat_z), (0.40, 0.012, mat_len), M.IntLeatherInsert, bevel=0.004)
            # Subtle heel-pad wear plate on driver's floor mat
            if side < 0:
                pb.box((DRIVER_AXIS_X + 0.02, m.carpet_y + 0.015, mat_z + mat_len * 0.18), (0.20, 0.006, 0.14), M.Rubber, bevel=0.002)


def _build_headliner_and_pillars(m, router, hi, stage):
    """Curved light-grey woven headliner + inner A/B/C pillar trims sealing every upper cabin edge."""
    pb_h = router.for_part("INT_Headliner")
    nt = 6 if hi else 3
    nx = 6 if hi else 4
    xs = [-1.0 + 2.0 * i / float(nx) for i in range(nx + 1)]
    hl_rings = []
    for j in range(nt + 1):
        t = j / float(nt)
        row = []
        for xn in xs:
            p = m.inner_roof_pt(xn, t, inset_y=0.028, scale_x=0.965)
            # Subtle recessed headliner dish in center for realistic interior headroom contour
            dish = 0.008 * (1.0 - xn * xn) * math.sin(math.pi * t)
            row.append(Vector((p.x, p.y + dish, p.z)))
        hl_rings.append(row)
    pb_h.loft(hl_rings, M.IntHeadliner, auto_angle=46.0, outward_hint=(0.0, -1.0, 0.0))

    # Front overhead map-light / sunglasses dome console embedded cleanly in headliner (Stage 3)
    if stage >= 3 and hi:
        dome_p = m.inner_roof_pt(0.0, 0.82, inset_y=0.032)
        pb_h.box((0.0, dome_p.y - 0.008, dome_p.z), (0.17, 0.024, 0.12), M.IntMattePlastic, rot_deg=(-5, 0, 0), bevel=0.006)
        for lx in (-0.048, 0.048):
            pb_h.box((lx, dome_p.y - 0.019, dome_p.z + 0.01), (0.042, 0.006, 0.032), M.IntButtonGlow, bevel=0.0)

    # Inner A-Pillar, B-Pillar, C-Pillar & Upper Roof Cantrail Claddings
    # Built as wide contoured interior trims matching exterior pillar silhouettes (ZERO blue exterior backfaces visible!)
    pb_p = router.for_part("INT_Pillars")
    for side in (-1.0, 1.0):
        # 1. Wide sculpted inner A-pillar cladding following exact exterior A-pillar slant from dash corner to roof header
        ap_rings = []
        n_ap = 5 if hi else 3
        for k in range(n_ap + 1):
            h = k / float(n_ap)
            # Covers full exterior A-pillar interior face (side-window edge -> corner -> windshield outer -> windshield inner)
            p_side_back = m.inner_side_glass_pt(side, 0.942, h, inset_x=0.024)
            p_side = m.inner_side_glass_pt(side, 1.000, h, inset_x=0.008)
            p_ws_out = m.arch.deck_point(side * 0.975, m.c["front"] + 0.012).lerp(
                m.inner_roof_pt(side * 0.995, 1.000, inset_y=0.012, scale_x=0.996), h
            )
            p_ws_edge = m.arch.deck_point(side * 0.91, m.c["front"] - 0.01).lerp(
                m.inner_roof_pt(side * 0.94, 0.992, inset_y=0.022, scale_x=0.985), h
            )
            p_ws_in = m.arch.deck_point(side * 0.84, m.c["front"] - 0.03).lerp(
                m.inner_roof_pt(side * 0.85, 0.982, inset_y=0.028, scale_x=0.975), h
            )
            ap_rings.append([
                p_side_back + Vector((-side * 0.010, -0.006, -0.010)),
                p_side + Vector((-side * 0.002, -0.004, 0.000)),
                p_ws_out + Vector((-side * 0.002, -0.006, 0.000)),
                p_ws_edge + Vector((-side * 0.008, -0.012, -0.012)),
                p_ws_in + Vector((0.0, -0.014, -0.016)),
            ])
        pb_p.loft(ap_rings, M.IntHeadliner, auto_angle=50.0, outward_hint=(-side * 0.7, -0.25, -0.65))

        # 2. Inner upper cantrail / roof-side bolster linking A -> B -> C along top window edge (hides exterior roof lip!)
        cr_rings = []
        n_cr = 6 if hi else 3
        for j in range(n_cr + 1):
            t = j / float(n_cr)
            p_out = m.inner_side_glass_pt(side, t, 0.98, inset_x=0.016)
            p_mid = m.inner_roof_pt(side * 0.98, t, inset_y=0.034, scale_x=0.985)
            p_in = m.inner_roof_pt(side * 0.88, t, inset_y=0.028, scale_x=0.965)
            cr_rings.append([p_out + Vector((0, -0.024, 0)), p_mid, p_in])
        pb_p.loft(cr_rings, M.IntHeadliner, auto_angle=44.0, outward_hint=(-side * 0.7, -0.7, 0.0))

        # 3. Inner B-pillar lower (matte dark plastic) + upper (light headliner trim) from floor sill up into cantrail
        if not m.arch.gt:
            b_t = 0.55 if m.arch.pickup else (0.69 if m.arch.van else (0.44 if m.arch.coupe else 0.49))
            z_b = lerp(m.c["rear"], m.c["front"], b_t)
            bp_hw = 0.056
            # Lower dark B-pillar (floor -> belt)
            bp_lo_rings = []
            for frac in (0.0, 0.5, 1.0):
                yb = lerp(m.carpet_y + 0.02, m.inner_belt_y(z_b) + 0.01, frac)
                xb = m.inner_side_x(side, z_b, lerp(0.12, 0.94, frac), 0.056)
                bp_lo_rings.append([
                    Vector((xb, yb, z_b - bp_hw)),
                    Vector((xb - side * 0.028, yb, z_b - bp_hw * 0.65)),
                    Vector((xb - side * 0.028, yb, z_b + bp_hw * 0.65)),
                    Vector((xb, yb, z_b + bp_hw)),
                ])
            pb_p.loft(bp_lo_rings, M.IntLowerPlastic, auto_angle=42.0, outward_hint=(-side, 0.0, 0.0))
            # Upper light-grey B-pillar (belt -> roof cantrail)
            bp_hi_rings = []
            for frac in (0.0, 0.5, 1.0):
                p_ctr = m.inner_side_glass_pt(side, b_t, frac, inset_x=0.020)
                hw_u = lerp(bp_hw * 0.92, bp_hw * 0.72, frac)
                bp_hi_rings.append([
                    p_ctr + Vector((0.0, 0.0, -hw_u)),
                    p_ctr + Vector((-side * 0.028, 0.0, -hw_u * 0.62)),
                    p_ctr + Vector((-side * 0.028, 0.0,  hw_u * 0.62)),
                    p_ctr + Vector((0.0, 0.0,  hw_u)),
                ])
            pb_p.loft(bp_hi_rings, M.IntHeadliner, auto_angle=42.0, outward_hint=(-side, 0.0, 0.0))

        # 4. Wide sculpted inner C-pillar sail panel completely covering exterior rear quarter pillar & rear glass side frame!
        c_rings = []
        n_cp = 5 if hi else 3
        for k in range(n_cp + 1):
            h = k / float(n_cp)
            p_fwd = m.inner_side_glass_pt(side, 0.14, h, inset_x=0.022)
            p_mid = m.inner_side_glass_pt(side, 0.04, h, inset_x=0.018)
            p_rear = m.arch.deck_point(side * 0.91, m.c["rear"] + 0.02).lerp(
                m.inner_roof_pt(side * 0.94, 0.01, inset_y=0.024, scale_x=0.98), h
            )
            p_in = m.arch.deck_point(side * 0.80, m.c["rear"] + 0.04).lerp(
                m.inner_roof_pt(side * 0.82, 0.02, inset_y=0.028, scale_x=0.96), h
            )
            c_rings.append([
                p_fwd + Vector((-side * 0.016, -0.008, 0.0)),
                p_mid + Vector((-side * 0.010, -0.008, 0.0)),
                p_rear + Vector((-side * 0.010, -0.010, 0.015)),
                p_in + Vector((0.0, -0.012, 0.018)),
            ])
        pb_p.loft(c_rings, M.IntHeadliner, auto_angle=44.0, outward_hint=(-side * 0.65, -0.20, 0.72))


def _build_door_panels(m, router, hi, stage):
    """Sculpted curved inner door cards + stitched armrests + chrome handles + switch pods + circular speakers."""
    z0, z1 = m.z_back, m.z_fw
    nz = 7 if hi else 4

    for side, tag in ((-1.0, "INT_DoorPanel_L"), (1.0, "INT_DoorPanel_R")):
        pb = router.for_part(tag)

        # 1. Contoured full-length inner cabin sidewall / door card (curves smoothly from floor sill up to window seal!)
        rings = []
        for j in range(nz + 1):
            z = lerp(z0 - 0.02, z1 + 0.03, j / float(nz))
            y_bot = m.carpet_y - 0.015
            y_top = m.arch.belt_y(z) + 0.005
            h_span = max(0.32, y_top - y_bot)
            # Inward ergonomic door sculpt: lower map-pocket recess -> mid armrest swell -> upper leather shoulder bolster -> tucked rubber window lip
            x0 = m.inner_side_x(side, z, 0.08, margin=0.056)
            x1 = m.inner_side_x(side, z, 0.32, margin=0.058) - side * 0.014
            x2 = m.inner_side_x(side, z, 0.62, margin=0.062) - side * 0.034  # Sculpted mid door card fullness
            x3 = m.inner_side_x(side, z, 0.90, margin=0.060) - side * 0.026  # Upper padded shoulder bolster
            x4 = m.inner_side_x(side, z, 0.99, margin=0.036)                 # Window belt rubber seal return (hides exterior blue sill!)
            rings.append([
                Vector((x0, y_bot, z)),
                Vector((x1, y_bot + h_span * 0.28, z)),
                Vector((x2, y_bot + h_span * 0.60, z)),
                Vector((x3, y_bot + h_span * 0.90, z)),
                Vector((x4, y_top, z)),
            ])
        pb.loft(rings, M.IntMattePlastic, auto_angle=44.0, outward_hint=(-side, 0.12, 0.0))

        # Matte black rubber inner window waist seal strip along top of door card (eliminates exterior paint sliver!)
        if hi:
            seal_pts = [
                Vector((m.inner_side_x(side, lerp(z0, z1, j / 6.0), 0.99, margin=0.042),
                        m.arch.belt_y(lerp(z0, z1, j / 6.0)) + 0.004,
                        lerp(z0, z1, j / 6.0)))
                for j in range(7)
            ]
            pb.tube(seal_pts, 0.012, M.Rubber, segs=6, smooth_path=False)

        # 2. Padded black-leather upper door shoulder pad + sculpted ergonomic front armrest!
        arm_z0 = m.seat_z - 0.14
        arm_z1 = m.dash_z - 0.10
        arm_cz = (arm_z0 + arm_z1) * 0.5
        arm_len = max(0.34, arm_z1 - arm_z0)
        arm_y = m.seat_y + 0.24
        x_card = m.inner_side_x(side, arm_cz, 0.58, margin=0.072) - side * 0.032

        # Soft leather upper insert band along front door
        pb.box((x_card - side * 0.010, arm_y + 0.135, arm_cz), (0.024, 0.13, arm_len + 0.10), M.IntLeather, bevel=0.009)
        # Contoured armrest bolster projecting gently inward toward elbow
        pb.box((x_card - side * 0.036, arm_y, arm_cz), (0.072, 0.052, arm_len), M.IntLeather, rot_deg=(3, 0, -4 * side), bevel=0.016)
        # Lower door grab/map-pocket ledge
        pb.box((x_card - side * 0.020, m.carpet_y + 0.14, arm_cz + 0.02), (0.044, 0.11, arm_len * 0.92), M.IntLowerPlastic, bevel=0.010)

        if stage < 3 or not hi:
            continue

        # 3. Stage 3 Door Details: Red armrest stitching, aluminum upper trim strip, recessed chrome door release,
        #    piano-black window switch pod & circular lower-front door speaker grille!
        pb.box((x_card - side * 0.068, arm_y + 0.022, arm_cz), (0.004, 0.004, arm_len - 0.05), M.IntStitchRed, bevel=0.0)
        pb.box((x_card - side * 0.022, arm_y + 0.195, arm_cz + 0.03), (0.010, 0.013, arm_len + 0.08), M.IntBrushedAlu, bevel=0.0)

        # Recessed door release housing + brushed aluminum pull handle
        hdl_z = arm_z1 - 0.08
        hdl_y = arm_y + 0.125
        pb.box((x_card - side * 0.018, hdl_y, hdl_z), (0.022, 0.052, 0.115), M.IntPianoBlack, bevel=0.004)
        pb.box((x_card - side * 0.028, hdl_y, hdl_z - 0.005), (0.014, 0.018, 0.082), M.IntBrushedAlu, rot_deg=(0, 8 * side, 0), bevel=0.0)

        # Ergonomic angled window-switch panel on front of armrest (4 switches on driver door, 1 on passenger door)
        sw_z = arm_z1 - 0.09
        pb.box((x_card - side * 0.044, arm_y + 0.028, sw_z), (0.044, 0.016, 0.135), M.IntPianoBlack, rot_deg=(12, 0, -5 * side), bevel=0.004)
        sw_offsets = (-0.036, -0.014, 0.010, 0.032) if side < 0 else (0.0,)
        for oz in sw_offsets:
            pb.box((x_card - side * 0.044, arm_y + 0.036, sw_z + oz), (0.018, 0.009, 0.014), M.IntBrushedAlu, rot_deg=(12, 0, 0), bevel=0.0)

        # Lower-front circular door speaker grille with brushed aluminum trim ring
        spk_z = arm_z1 + 0.04
        spk_y = m.carpet_y + 0.165
        x_spk = m.inner_side_x(side, spk_z, 0.25, margin=0.068) - side * 0.022
        pb.cyl((x_spk, spk_y, spk_z), (x_spk - side * 0.014, spk_y, spk_z), 0.074, M.IntBrushedAlu, segs=16)
        pb.cyl((x_spk - side * 0.004, spk_y, spk_z), (x_spk - side * 0.017, spk_y, spk_z), 0.064, M.IntLeatherInsert, segs=16)


def _build_dashboard(m, router, hi, stage):
    """Curved multi-layer dashboard, driver gauge hood + twin dials, floating multimedia screen, 4 vents & glovebox."""
    pb = router.for_part("INT_Dashboard")
    z_front = m.z_fw - 0.01
    z_back = m.dash_z - 0.19
    y_top = m.dash_y + 0.105
    y_mid = m.dash_y - 0.015
    y_bot = m.dash_y - 0.155

    # 1. Sculpted wraparound multi-section dashboard (curved plan bow + soft-touch upper brow + recessed mid band + tucked lower knee bolster!)
    nx = 10 if hi else 6
    xs = [-1.0 + 2.0 * i / float(nx) for i in range(nx + 1)]
    half_w_f = abs(m.inner_side_x(1.0, z_front, 0.96, margin=0.078))
    half_w_b = abs(m.inner_side_x(1.0, z_back, 0.94, margin=0.082))

    dash_rings = []
    # 8 smooth cross-section stations (rolled upper leather-style brow with soft radiused bevels -> sculpted mid fascia -> smooth tucked knee bolster!)
    prof = [
        (z_front + 0.01, y_top - 0.014, half_w_f,                         0.010),  # Windshield base defrost cowl
        (z_back + 0.16,  y_top + 0.014, lerp(half_w_b, half_w_f, 0.48),   0.022),  # Soft curved upper dash deck
        (z_back + 0.025, y_top + 0.008, half_w_b,                         0.034),  # Upper brow shoulder bevel
        (z_back,         y_top - 0.008, half_w_b,                         0.036),  # Rolled front overhanging brow nose
        (z_back + 0.012, y_top - 0.026, half_w_b,                         0.033),  # Under-brow shadow crease
        (z_back + 0.024, y_mid,         half_w_b,                         0.030),  # Sculpted mid fascia
        (z_back + 0.088, y_bot + 0.022, half_w_b * 0.97,                  0.018),  # Smooth rounded lower knee bolster
        (z_front - 0.01, y_bot + 0.005, half_w_f * 0.96,                  0.008),  # Underside cleanly closed into firewall!
    ]
    for pz, py, hw_p, bow in prof:
        row = []
        for xn in xs:
            u = abs(xn)
            # Subtle cockpit wraparound curve: curves gently back toward driver & passenger on outer edges!
            wrap_z = -bow * (u * u) + 0.018 * (1.0 - u * u)
            # Gentle rise over driver instrument area (-0.65 < xn < -0.15)
            brow_lift = 0.012 * math.exp(-((xn + 0.44) / 0.24) ** 2) if py > y_mid else 0.0
            row.append(Vector((xn * hw_p, py + brow_lift, pz + wrap_z)))
        dash_rings.append(row)
    pb.loft(dash_rings, M.IntMattePlastic, auto_angle=52.0, outward_hint=(0.0, 0.35, -1.0))

    # Full-width brushed aluminum + piano-black mid-dash trim accent bar (creates sharp premium material break!)
    if hi:
        bar_pts = []
        for i in range(9):
            xn = -0.94 + 1.88 * i / 8.0
            u = abs(xn)
            bar_pts.append((xn * half_w_b, y_mid + 0.022, z_back + 0.006 - 0.032 * u * u + 0.016 * (1.0 - u * u)))
        pb.tube(bar_pts, 0.016 if m.arch.classic else .009, M.LeatherBrown if m.arch.classic else M.IntBrushedAlu, segs=6, smooth_path=False)
        # Subtle refined crimson leather stitching crease along upper dash brow!
        if stage >= 3:
            st_pts = [(p[0], y_top - 0.003, p[2] - 0.011) for p in bar_pts]
            pb.tube(st_pts, 0.0024, M.IntStitchRed, segs=4, smooth_path=False)

    # 2. Driver Instrument Cluster Hood & Deep Dual-Dial Binnacle (centered EXACTLY on DRIVER_AXIS_X = -0.38!)
    pb_ic = router.for_part("INT_InstrumentCluster")
    ic_z = z_back + 0.055
    ic_y = y_top + 0.048
    # Sculpted curved eyebrow canopy hood over dials (lofted arch, NOT a box!)
    hood_rings = []
    n_arch = 8 if hi else 5
    for dz_h, r_h in ((0.10, 0.165), (-0.01, 0.172), (-0.09, 0.160)):
        row = []
        for k in range(n_arch + 1):
            ang = lerp(-0.08 * math.pi, 1.08 * math.pi, k / float(n_arch))
            hx = DRIVER_AXIS_X - math.cos(ang) * r_h
            hy = (y_top - 0.012) + math.sin(ang) * 0.125
            row.append(Vector((hx, hy, ic_z + dz_h)))
        hood_rings.append(row)
    pb_ic.loft(hood_rings, M.IntLeather, auto_angle=44.0, outward_hint=(0.0, 0.85, -0.35))
    # Dark recessed instrument backplate facing driver
    pb_ic.box((DRIVER_AXIS_X, ic_y - 0.005, ic_z + 0.025), (0.30, 0.105, 0.018), M.IntPianoBlack, rot_deg=(14, 0, 0), bevel=0.003)

    if stage >= 3 and hi:
        # Twin recessed brushed-aluminum tachometer & speedometer bezel rings + DEEP DARK dial faces + bright ticks + red needles + center MID TFT!
        for dx_d, needle_deg in ((-0.088, 36.0), (0.088, -46.0)):
            dc = Vector((DRIVER_AXIS_X + dx_d, ic_y - 0.004, ic_z + 0.012))
            # Outer brushed-aluminum bezel sits slightly BEHIND the dark dial cap (so bezel frames it cleanly instead of covering it!)
            pb_ic.cyl(dc + Vector((0, 0, 0.006)), dc - Vector((0, 0, 0.010)), 0.049, M.IntBrushedAlu, segs=18)
            # Deep dark OLED dial face protruding 2mm in front of bezel ring
            pb_ic.cyl(dc + Vector((0, 0, 0.002)), dc - Vector((0, 0, 0.0125)), 0.043, M.IntPianoBlack, segs=16)
            # Glowing white gauge scale ticks along top arc (9 -> 12 -> 3 o'clock)
            for ti in range(7):
                ta = math.radians(lerp(135.0, -45.0, ti / 6.0))
                tmat = M.IntGaugeNeedle if (dx_d < 0 and ti >= 5) else M.IntButtonGlow
                pb_ic.box((dc.x + math.cos(ta) * 0.034, dc.y + math.sin(ta) * 0.034, dc.z - 0.0145),
                          (0.0032, 0.0075, 0.002), tmat, rot_deg=(0, 0, math.degrees(ta) - 90.0), bevel=0.0)
            # Crisp glowing orange-red gauge needle + aluminum center hub pin
            pb_ic.box((dc.x, dc.y + 0.007, dc.z - 0.016), (0.0042, 0.033, 0.0025), M.IntGaugeNeedle, rot_deg=(0, 0, needle_deg), bevel=0.0)
            pb_ic.cyl(dc + Vector((0, 0, -0.012)), dc + Vector((0, 0, -0.0185)), 0.0075, M.IntBrushedAlu, segs=8)
        # Central digital trip/gear TFT display between dials
        pb_ic.box((DRIVER_AXIS_X, ic_y - 0.004, ic_z + 0.006), (0.068, 0.062, 0.006), M.IntScreenBase, rot_deg=(10, 0, 0), bevel=0.0)
        pb_ic.box((DRIVER_AXIS_X, ic_y + 0.010, ic_z + 0.001), (0.050, 0.012, 0.003), M.IntScreenUi, rot_deg=(10, 0, 0), bevel=0.0)
        pb_ic.box((DRIVER_AXIS_X, ic_y - 0.012, ic_z + 0.001), (0.038, 0.008, 0.003), M.IntButtonGlow, rot_deg=(10, 0, 0), bevel=0.0)

    # 3. Floating Widescreen Multimedia / Infotainment Display (slightly canted toward driver, grounded on OEM pedestal!)
    pb_inf = router.for_part("INT_Infotainment")
    scr_pos = Vector((0.02, y_top + 0.042, z_back + 0.020))
    # Keep UI layers parallel to the glass, including the wide passenger display.
    scr_rot = (0,0,0)
    if m.arch.exec_:
        pb_inf.box(scr_pos+Vector((.296,0,.01)),(.32,.145,.025),M.IntPianoBlack,bevel=.006)
        pb_inf.box(scr_pos+Vector((.296,0,-.005)),(.297,.121,.01),M.IntScreenBase,bevel=0)
        for i in range(8):
            pb_inf.box(scr_pos+Vector((.192+i*.03,0,-.012)),(.018,.09-.019*(i%4),.005),M.IntScreenUi,bevel=0)
    if m.arch.patrol:
        radio=Vector((.224,y_mid-.039,z_back-.048))
        pb_inf.box(radio,(.19,.084,.121),M.SatinBlack,bevel=.008)
        pb_inf.box(radio+Vector((0,.012,-.062)),(.116,.022,.006),M.DashGlow,bevel=0)
        for i in range(5):
            pb_inf.box(radio+Vector((.026*(i-2),-.018,-.063)),(.016,.013,.009),M.IntButtonGlow,bevel=0)
        pb_inf.tube([radio,radio+Vector((.12,-.18,-.07)),radio+Vector((.17,0,-.02))],.005,M.Rubber,segs=5)
        pb_inf.box(radio+Vector((.17,.02,-.02)),(.054,.097,.043),M.Rubber,bevel=.01)
    # Brushed aluminum outer slim bezel + piano-black frame + backlit dark screen + grounded pedestal stand
    pb_inf.box(scr_pos + Vector((0, 0, 0.010)), (0.275, 0.145, 0.020), M.IntBrushedAlu, rot_deg=scr_rot, bevel=0.005)
    pb_inf.box(scr_pos, (0.264, 0.136, 0.016), M.IntPianoBlack, rot_deg=scr_rot, bevel=0.004)
    pb_inf.box(scr_pos + Vector((0, 0, -0.009)), (0.242, 0.114, 0.005), M.IntScreenBase, rot_deg=scr_rot, bevel=0.0)
    # Sculpted pedestal stand anchoring display cleanly into upper dashboard (always present in Stage 2 & 3!)
    pb_inf.box(scr_pos + Vector((0, -0.068, 0.022)), (0.145, 0.062, 0.048), M.IntPianoBlack, bevel=0.006)
    if stage >= 3 and hi:
        # Subtle navigation map route card + status bar graphics on the backlit screen
        pb_inf.box(scr_pos + Vector((-0.038, 0.008, -0.012)), (0.140, 0.072, 0.003), M.IntScreenUi, rot_deg=scr_rot, bevel=0.0)
        pb_inf.box(scr_pos + Vector((0.074, 0.022, -0.012)), (0.062, 0.022, 0.003), M.IntButtonGlow, rot_deg=scr_rot, bevel=0.0)
        pb_inf.box(scr_pos + Vector((0.074, -0.014, -0.012)), (0.062, 0.032, 0.003), M.IntScreenUi, rot_deg=scr_rot, bevel=0.0)

    if stage < 3 or not hi:
        return

    # 4. Four Recessed Louvered Air Vents (Left outer, Center-Left, Center-Right, Right outer)
    pb_v = router.for_part("INT_AirVents")
    vent_specs = [
        (-half_w_b + 0.105, y_mid + 0.058, z_back - 0.018, 0.105, 0.052, -10.0),
        (-0.075,            y_mid + 0.042, z_back + 0.012, 0.105, 0.044, -2.0),
        ( 0.095,            y_mid + 0.042, z_back + 0.012, 0.105, 0.044,  2.0),
        ( half_w_b - 0.105, y_mid + 0.058, z_back - 0.018, 0.105, 0.052,  10.0),
    ]
    for vx, vy, vz, vw, vh, vyaw in vent_specs:
        pb_v.box((vx, vy, vz), (vw + 0.014, vh + 0.014, 0.022), M.IntBrushedAlu, rot_deg=(0, vyaw, 0), bevel=0.003)
        pb_v.box((vx, vy, vz - 0.006), (vw, vh, 0.018), M.DeepWell, rot_deg=(0, vyaw, 0), bevel=0.0)
        for lv in (-1, 0, 1):
            pb_v.box((vx, vy + lv * (vh * 0.25), vz - 0.012), (vw * 0.92, 0.0045, 0.012), M.IntPianoBlack, rot_deg=(0, vyaw, 0), bevel=0.0)
        pb_v.box((vx, vy, vz - 0.016), (0.014, 0.011, 0.008), M.IntBrushedAlu, rot_deg=(0, vyaw, 0), bevel=0.0)

    # 5. Passenger Glovebox Door flush with lower dashboard fascia + Recessed Panel Seam + Brushed Aluminum Handle
    pb_g = router.for_part("INT_Glovebox")
    gx = half_w_b * 0.56
    gw = min(0.44, half_w_b * 0.68)
    gy = lerp(y_bot + 0.024, y_mid, 0.46)
    gz = lerp(z_back + 0.088, z_back + 0.024, 0.46) - 0.010
    gb_pitch = 19.0
    pb_g.box((gx, gy, gz + 0.005), (gw + 0.012, 0.128, 0.014), M.DeepWell, rot_deg=(gb_pitch, 4, 0), bevel=0.0)
    pb_g.box((gx, gy, gz), (gw, 0.118, 0.016), M.IntMattePlastic, rot_deg=(gb_pitch, 4, 0), bevel=0.005)
    pb_g.box((gx - gw * 0.28, gy + 0.036, gz - 0.016), (0.072, 0.015, 0.010), M.IntBrushedAlu, rot_deg=(gb_pitch, 4, 0), bevel=0.0)


def _build_steering_and_stalks(m, router, hi, stage, include_wheel=True):
    """Steering column shroud, twin turn-signal & wiper stalks behind wheel, and (optionally) 37cm sculpted
    steering wheel with its pivot placed EXACTLY on its own rotation axis."""
    # 1. Stationary steering column + plastic steering column shroud + twin turn-signal & wiper stalks
    pb_col = router.for_part("INT_SteeringColumn_Stalks")
    tilt = m.sw_tilt
    # Axis vector pointing forward-down along column shaft into dashboard
    col_dir = Vector((0.0, -math.sin(tilt), math.cos(tilt))).normalized()
    col_up = Vector((0.0, math.cos(tilt), math.sin(tilt))).normalized()
    col_start = m.sw_center + col_dir * 0.045
    col_end = m.sw_center + col_dir * 0.26

    # Sculpted tapered column shroud (connects cleanly into dash under cluster!)
    pb_col.cyl(col_start, col_end, 0.048, M.IntMattePlastic, r1=0.062, segs=12 if hi else 8)
    pb_col.cyl(m.sw_center + col_dir * 0.012, col_start + col_dir * 0.01, 0.026, M.DarkMetal, segs=10 if hi else 6)

    if stage >= 3 and hi:
        # Left turn-signal/headlight stalk & Right windshield-wiper stalk angled cleanly at 10 & 2 o'clock behind the wheel rim!
        stalk_base = m.sw_center + col_dir * 0.068
        for side in (-1.0, 1.0):
            s0 = stalk_base + Vector((side * 0.040, 0.012, 0.0))
            s1 = stalk_base + Vector((side * 0.162, 0.062, -0.006))
            pb_col.cyl(s0, s1, 0.0072, M.IntMattePlastic, r1=0.0092, segs=8)
            # Ribbed rotary collar & brushed tip ring on each stalk
            pb_col.cyl(s0.lerp(s1, 0.72), s1 + Vector((side * 0.016, 0.006, 0.0)), 0.0112, M.IntPianoBlack, segs=8)
            pb_col.cyl(s0.lerp(s1, 0.68), s0.lerp(s1, 0.74), 0.0118, M.IntBrushedAlu, segs=8)
        # Engine Start/Stop glowing aluminum ring button on right side of steering column
        btn_p = Vector((DRIVER_AXIS_X + 0.165, m.dash_y - 0.005, m.dash_z - 0.175))
        pb_col.cyl(btn_p + Vector((0, 0, 0.01)), btn_p - Vector((0, 0, 0.006)), 0.017, M.IntBrushedAlu, segs=12)
        pb_col.cyl(btn_p + Vector((0, 0, 0.004)), btn_p - Vector((0, 0, 0.009)), 0.012, M.IntStitchRed, segs=10)

    if include_wheel:
        _build_steering_wheel_geom(m, router.for_part("INT_SteeringWheel", pivot=tuple(m.sw_center)), hi, stage)


def _build_steering_wheel_geom(m, pb_sw, hi, stage):
    """2. Detailed 37cm Sculpted 3-Spoke Steering Wheel (pivot EXACTLY at sw_center on rotation axis!)."""
    tilt = m.sw_tilt
    col_dir = Vector((0.0, -math.sin(tilt), math.cos(tilt))).normalized()
    col_up = Vector((0.0, math.cos(tilt), math.sin(tilt))).normalized()
    r_sw = m.sw_radius
    n_rim = 24 if hi else 12
    ring_pts = []
    for i in range(n_rim):
        a = 2.0 * math.pi * i / float(n_rim)
        # Subtle sport flat-bottom contour at 6-o'clock (cos(a) < -0.78) on Coupe/GT, full round on Classic/Executive/SUV
        dx = math.sin(a) * r_sw
        dy = math.cos(a) * r_sw
        if (m.arch.sport or m.arch.compact) and dy < -r_sw * 0.84:
            dy = -r_sw * 0.84
        ring_pts.append(m.sw_center + Vector((dx, 0.0, 0.0)) + col_up * dy)
    pb_sw.tube(ring_pts, 0.0165, M.IntLeather, segs=8 if hi else 6, closed=True, smooth_path=False)

    # Central contoured leather airbag horn boss + chrome emblem ring
    pb_sw.cyl(m.sw_center - col_dir * 0.022, m.sw_center + col_dir * 0.032, 0.056, M.IntLeather, r1=0.048, segs=16 if hi else 10)
    if stage >= 3 and hi:
        # Refined crimson 12-o'clock top-center leather alignment band
        top_p = m.sw_center + col_up * r_sw
        pb_sw.cyl(top_p - Vector((0.009, 0, 0)), top_p + Vector((0.009, 0, 0)), 0.0174, M.IntStitchRed, segs=8)
        # Subtle crimson inner grip contrast stitching ring (refined 2mm thread!)
        st_pts = [m.sw_center + Vector((math.sin(2*math.pi*i/18) * (r_sw - 0.016), 0, 0)) + col_up * (math.cos(2*math.pi*i/18) * (r_sw - 0.016)) for i in range(18)]
        pb_sw.tube(st_pts, 0.0020, M.IntStitchRed, segs=4, closed=True, smooth_path=False)
        # Brushed aluminum center logo ring + gloss black badge
        pb_sw.cyl(m.sw_center - col_dir * 0.026, m.sw_center - col_dir * 0.021, 0.023, M.IntBrushedAlu, segs=14)
        pb_sw.cyl(m.sw_center - col_dir * 0.027, m.sw_center - col_dir * 0.022, 0.017, M.IntPianoBlack, segs=12)

        # 3 Sculpted Brushed-Aluminum Spokes (9 o'clock, 3 o'clock & twin split 6 o'clock!) + Multifunction Button Pods
        for side in (-1.0, 1.0):
            sp_in = m.sw_center + Vector((side * 0.045, 0, 0)) + col_dir * 0.008
            sp_out = m.sw_center + Vector((side * (r_sw - 0.008), 0, 0)) - col_up * 0.006
            pb_sw.cyl(sp_in, sp_out, 0.0135, M.IntBrushedAlu, r1=0.0105, segs=6)
            # Piano-black thumb multifunction switch pod + backlit white control pips
            pod_c = sp_in.lerp(sp_out, 0.52) - col_dir * 0.010
            pb_sw.box(pod_c, (0.044, 0.032, 0.014), M.IntPianoBlack, rot_deg=(-STEERING_TILT_DEG, 0, 0), bevel=0.003)
            for bx in (-0.011, 0.011):
                pb_sw.box(pod_c + Vector((bx, 0, 0)) - col_dir * 0.007, (0.009, 0.008, 0.004), M.IntButtonGlow, rot_deg=(-STEERING_TILT_DEG, 0, 0), bevel=0.0)
            # Aluminum shift paddles tucked neatly behind 9:30 / 2:30 spokes
            pad_c = sp_in.lerp(sp_out, 0.68) + col_dir * 0.022 + col_up * 0.020
            pb_sw.box(pad_c, (0.024, 0.054, 0.007), M.IntBrushedAlu, rot_deg=(-STEERING_TILT_DEG, 0, -8 * side), bevel=0.0)

        # Split sporty 6-o'clock bottom double spoke
        for side in (-1.0, 1.0):
            b_in = m.sw_center + Vector((side * 0.024, 0, 0)) - col_up * 0.042 + col_dir * 0.008
            b_out = m.sw_center + Vector((side * 0.018, 0, 0)) - col_up * (r_sw * (0.83 if (m.arch.sport or m.arch.compact) else 0.96))
            pb_sw.cyl(b_in, b_out, 0.010, M.IntBrushedAlu, r1=0.009, segs=6)


def build_steering_wheel_part(arch, stage=3):
    """Builds ONLY the 37cm sculpted steering wheel in a standalone PartBuilder (for Steer_L*_Trim prefix so
    traffic/display cars render it statically while drivable SedanVehicleController rotates OW_SteeringWheel cleanly!)."""
    pb = PartBuilder(arch.lod)
    m = CabinMetrics(arch)
    if arch.lod >= 2:
        pb.cyl(m.sw_center, m.sw_center+Vector((0,0,.022)),m.sw_radius,M.LeatherBlack,segs=8)
        return pb
    _build_steering_wheel_geom(m, pb, arch.lod == 0, stage)
    return pb


def _build_center_console(m, router, hi, stage):
    """Continuous waterfall center console: angled HVAC fascia, rotary dials, shifter w/ leather boot,
    dual recessed cupholders, electronic parking brake, and padded stitched armrest lid."""
    pb = router.for_part("INT_CenterConsole")
    z_rear = m.seat_z - 0.30
    z_mid = m.seat_z + 0.24
    z_dash = m.dash_z - 0.11
    y_floor = m.carpet_y + 0.08
    y_top_rear = m.seat_y + 0.23
    y_top_mid = m.seat_y + 0.18
    y_dash_join = m.dash_y - 0.015

    # 1. Sculpted lofted waterfall center console spine connecting rear armrest -> shifter deck -> mid dashboard smoothly!
    hw_r, hw_m, hw_f = 0.125, 0.132, 0.126
    spine_rings = [
        # Closed rear end facing back seat
        [Vector((-hw_r, y_floor, z_rear)), Vector((-hw_r * 0.92, y_top_rear, z_rear)),
         Vector((hw_r * 0.92, y_top_rear, z_rear)), Vector((hw_r, y_floor, z_rear))],
        # Front of armrest / cupholder transition
        [Vector((-hw_m, y_floor, m.seat_z + 0.05)), Vector((-hw_m * 0.94, y_top_mid, m.seat_z + 0.05)),
         Vector((hw_m * 0.94, y_top_mid, m.seat_z + 0.05)), Vector((hw_m, y_floor, m.seat_z + 0.05))],
        # Shifter deck front
        [Vector((-hw_m, y_floor, z_mid)), Vector((-hw_m * 0.94, y_top_mid + 0.015, z_mid)),
         Vector((hw_m * 0.94, y_top_mid + 0.015, z_mid)), Vector((hw_m, y_floor, z_mid))],
        # Mid waterfall curve sweeping upward
        [Vector((-hw_f * 1.02, y_floor + 0.02, lerp(z_mid, z_dash, 0.52))),
         Vector((-hw_f * 0.94, lerp(y_top_mid + 0.015, y_dash_join, 0.45), lerp(z_mid, z_dash, 0.52))),
         Vector((hw_f * 0.94, lerp(y_top_mid + 0.015, y_dash_join, 0.45), lerp(z_mid, z_dash, 0.52))),
         Vector((hw_f * 1.02, y_floor + 0.02, lerp(z_mid, z_dash, 0.52)))],
        # Waterfall top joining cleanly into mid-dashboard recess!
        [Vector((-hw_f, y_floor + 0.06, z_dash + 0.05)), Vector((-hw_f * 0.94, y_dash_join, z_dash)),
         Vector((hw_f * 0.94, y_dash_join, z_dash)), Vector((hw_f, y_floor + 0.06, z_dash + 0.05))],
    ]
    pb.loft(spine_rings, M.IntMattePlastic, auto_angle=38.0, outward_hint=(0.0, 0.5, 0.0))
    # Sculpted leather-wrapped side knee pads framing the waterfall console!
    if hi:
        for side in (-1.0, 1.0):
            kp_pts = [
                Vector((side * 0.128, y_top_mid - 0.01, z_mid - 0.04)),
                Vector((side * 0.130, lerp(y_top_mid, y_dash_join, 0.48), lerp(z_mid, z_dash, 0.48))),
                Vector((side * 0.126, y_dash_join - 0.03, z_dash + 0.01)),
            ]
            pb.tube(kp_pts, 0.018, M.IntLeather, segs=8, smooth_path=False)

    # Piano-black glossy top trim deck framing shifter & cupholders + twin brushed-aluminum side rails!
    deck_cz = (m.seat_z + 0.04 + z_mid) * 0.5
    deck_len = max(0.24, z_mid - (m.seat_z + 0.04))
    pb.box((0.0, y_top_mid + 0.008, deck_cz), (0.215, 0.016, deck_len), M.IntPianoBlack, bevel=0.004)
    if hi:
        for side in (-1.0, 1.0):
            pb.box((side * 0.114, y_top_mid + 0.010, deck_cz), (0.010, 0.013, deck_len + 0.02), M.IntBrushedAlu, bevel=0.0)

    # 2. Padded leather center armrest lid with subtle panel reveal & red contrast stitching
    pb_arm = router.for_part("INT_Armrest")
    arm_cz = (z_rear + (m.seat_z + 0.02)) * 0.5
    arm_len = max(0.22, (m.seat_z + 0.02) - z_rear)
    pb_arm.box((0.0, y_top_rear + 0.016, arm_cz), (0.225, 0.046, arm_len), M.IntLeather, bevel=0.016)
    if stage >= 3 and hi:
        for side in (-1.0, 1.0):
            pb_arm.box((side * 0.095, y_top_rear + 0.036, arm_cz), (0.0035, 0.0035, arm_len - 0.04), M.IntStitchRed, bevel=0.0)
        # Rear-seat AC vents on back of center console (visible in rear-seat view!)
        pb_arm.box((0.0, (y_floor + y_top_rear) * 0.5 + 0.03, z_rear - 0.006), (0.145, 0.068, 0.014), M.IntPianoBlack, bevel=0.0)
        pb_arm.box((0.0, (y_floor + y_top_rear) * 0.5 + 0.03, z_rear - 0.012), (0.125, 0.048, 0.008), M.DeepWell, bevel=0.0)

    if stage < 3 or not hi:
        return

    # 3. Sculpted Gear Shifter (brushed bezel + leather stitched gaiter boot + aluminum shaft + ergonomic leather/alu shift knob!)
    pb_sh = router.for_part("INT_GearShifter")
    sh_z = z_mid - 0.075
    sh_y = y_top_mid + 0.016
    pb_sh.box((0.0, sh_y, sh_z), (0.105, 0.012, 0.115), M.IntBrushedAlu, bevel=0.003)
    # Tapered stitched leather boot
    pb_sh.cyl((0.0, sh_y + 0.004, sh_z), (0.0, sh_y + 0.078, sh_z - 0.008), 0.044, M.IntLeather, r1=0.016, segs=12)
    # Brushed steel shaft + ergonomic contoured shift knob
    pb_sh.cyl((0.0, sh_y + 0.072, sh_z - 0.008), (0.0, sh_y + 0.112, sh_z - 0.014), 0.009, M.IntBrushedAlu, segs=10)
    pb_sh.cyl((0.0, sh_y + 0.106, sh_z - 0.014), (0.0, sh_y + 0.150, sh_z - 0.020), 0.021, M.IntLeather, r1=0.024, segs=14)
    pb_sh.cyl((0.0, sh_y + 0.148, sh_z - 0.020), (0.0, sh_y + 0.156, sh_z - 0.021), 0.022, M.IntBrushedAlu, segs=14)
    # Drive-mode rotary dial & electronic parking brake toggle beside shifter
    pb_sh.cyl((-0.072, sh_y + 0.004, sh_z - 0.032), (-0.072, sh_y + 0.018, sh_z - 0.032), 0.018, M.IntBrushedAlu, segs=12)
    pb_sh.box((0.068, sh_y + 0.010, sh_z - 0.035), (0.024, 0.014, 0.030), M.IntPianoBlack, rot_deg=(15, 0, 0), bevel=0.0)

    # 4. Dual Recessed Cupholders with Brushed Aluminum Bezel Rings
    pb_cup = router.for_part("INT_CupHolders")
    cup_z = m.seat_z + 0.095
    for cx in (-0.046, 0.046):
        pb_cup.cyl((cx, y_top_mid + 0.014, cup_z), (cx, y_top_mid + 0.020, cup_z), 0.041, M.IntBrushedAlu, segs=14)
        pb_cup.cyl((cx, y_top_mid + 0.015, cup_z), (cx, y_top_mid + 0.021, cup_z), 0.035, M.DeepWell, segs=14)

    # 5. Flush Angled Climate Control (HVAC) Panel lying EXACTLY along the waterfall console slope!
    wf_p0 = Vector((0.0, y_top_mid + 0.015, z_mid))
    wf_p1 = Vector((0.0, y_dash_join, z_dash))
    wf_vec = wf_p1 - wf_p0
    wf_len = max(0.08, wf_vec.length)
    wf_tan = wf_vec / wf_len
    # Outward normal of waterfall face points UP and BACK (-Z, +Y) toward driver!
    wf_nrm = Vector((0.0, wf_tan.z, -wf_tan.y)).normalized()
    # Local box +Y aligns with wf_tan (up the slope), local -Z aligns with wf_nrm (facing driver)!
    # In Unity Euler (+X pitch rotates +Y toward +Z, -Z toward +Y -> matches slope when pitch = 90 - slope_deg!)
    slope_deg = math.degrees(math.atan2(wf_tan.y, wf_tan.z))
    hvac_pitch = 90.0 - slope_deg
    hvac_c = wf_p0.lerp(wf_p1, 0.56) + wf_nrm * 0.008
    pb.box(hvac_c, (0.215, 0.092, 0.016), M.IntPianoBlack, rot_deg=(hvac_pitch, 0, 0), bevel=0.003)
    for dx_k in (-0.066, 0.066):
        kp = hvac_c + Vector((dx_k, 0.0, 0.0)) + wf_nrm * 0.005
        pb.cyl(kp - wf_nrm * 0.004, kp + wf_nrm * 0.014, 0.018, M.IntBrushedAlu, segs=12)
        pb.cyl(kp + wf_nrm * 0.010, kp + wf_nrm * 0.016, 0.013, M.IntPianoBlack, segs=10)
    # Row of 5 flush backlit HVAC & red hazard buttons
    for bi in range(-2, 3):
        bmat = M.IntStitchRed if bi == 0 else M.IntButtonGlow
        bp = hvac_c + Vector((bi * 0.022, 0.0, 0.0)) + wf_tan * 0.024 + wf_nrm * 0.010
        pb.box(bp, (0.014, 0.009, 0.005), bmat, rot_deg=(hvac_pitch, 0, 0), bevel=0.0)


def _build_sculpted_bucket_seat(pb, sx, seat_y, seat_z, carpet_y, hi, stage):
    """Builds a real contoured 50cm automotive bucket seat: steel floor rails + sculpted dish cushion with
    thigh & side bolsters + lumbar-curved backrest with wing bolsters + twin chrome headrest posts +
    ergonomic headrest + red contrast stitching! ZERO flat boxes."""
    # 1. Grounded seat pedestal & dual steel slide rails bolted cleanly onto carpet floor!
    rail_h = max(0.045, seat_y - carpet_y + 0.015)
    for rx in (-0.175, 0.175):
        pb.box((sx + rx, carpet_y + rail_h * 0.5, seat_z - 0.02), (0.036, rail_h, 0.44), M.DarkMetal, bevel=0.004)
    pb.box((sx, carpet_y + rail_h * 0.72, seat_z - 0.04), (0.34, 0.032, 0.34), M.IntLowerPlastic, bevel=0.006)

    # 2. Contoured 50cm Seat Cushion (multi-station loft with raised side thigh bolsters & sunken center pad!)
    cush_stations = [
        # (z_off, y_off, hw_total, bolster_raise)
        (-0.22, -0.008, 0.242, 0.042),
        (-0.08,  0.004, 0.250, 0.052),
        ( 0.10,  0.024, 0.250, 0.048),
        ( 0.24,  0.042, 0.244, 0.032),
        ( 0.28,  0.015, 0.232, 0.012),  # Rolled front waterfall thigh lip!
    ] if hi else [
        (-0.22, -0.006, 0.245, 0.038),
        ( 0.04,  0.016, 0.250, 0.046),
        ( 0.27,  0.032, 0.238, 0.020),
    ]
    c_rings = []
    for zo, yo, hw, bh in cush_stations:
        yb = seat_y + yo
        z = seat_z + zo
        c_rings.append([
            Vector((sx - hw,        yb + 0.015, z)),
            Vector((sx - hw * 0.96, yb + 0.095 + bh, z)),  # Left side bolster peak
            Vector((sx - hw * 0.56, yb + 0.090, z)),       # Left bolster-to-center crease
            Vector((sx,             yb + 0.086, z)),       # Center seat pad dish
            Vector((sx + hw * 0.56, yb + 0.090, z)),       # Right bolster-to-center crease
            Vector((sx + hw * 0.96, yb + 0.095 + bh, z)),  # Right side bolster peak
            Vector((sx + hw,        yb + 0.015, z)),
            Vector((sx + hw * 0.85, yb - 0.010, z)),       # Underside pan
            Vector((sx - hw * 0.85, yb - 0.010, z)),
        ])
    pb.loft(c_rings, M.IntLeather, closed_ring=True, cap_ends=True, auto_angle=44.0, outward_hint=None)

    # Contoured darker perforated center insert panel conforming EXACTLY to the cushion loft dish!
    if hi:
        ins_c_rings = []
        for zo, yo, hw, _ in cush_stations[:4]:
            yb = seat_y + yo + 0.091
            z = seat_z + zo
            ihw = hw * 0.50
            ins_c_rings.append([
                Vector((sx - ihw, yb + 0.002, z)),
                Vector((sx,       yb + 0.000, z)),
                Vector((sx + ihw, yb + 0.002, z)),
            ])
        pb.loft(ins_c_rings, M.IntLeatherInsert, auto_angle=44.0, outward_hint=(0.0, 1.0, 0.0))

    # 3. Lumbar-Curved Sculpted Backrest with Pronounced Lateral Wing Bolsters & Smooth Rounded Seatback Shell!
    recline = math.radians(15.0)
    back_base = Vector((sx, seat_y + 0.09, seat_z - 0.18))
    b_up = Vector((0.0, math.cos(recline), -math.sin(recline)))
    b_fwd = Vector((0.0, math.sin(recline), math.cos(recline)))

    back_stations = [
        # (h_along_back, hw, side_wing_fwd, lumbar_fwd, thickness)
        (0.00, 0.245, 0.068, 0.010, 0.115),
        (0.14, 0.252, 0.088, 0.028, 0.120),  # Lumbar support curve + deep hip/rib wings!
        (0.32, 0.248, 0.082, 0.012, 0.112),  # Mid-back lateral bolsters
        (0.48, 0.232, 0.056, 0.004, 0.102),  # Tapered sporty shoulder wings
        (0.58, 0.185, 0.025, 0.016, 0.088),  # Rounded upper shoulder cap
    ] if hi else [
        (0.00, 0.245, 0.060, 0.010, 0.112),
        (0.28, 0.248, 0.078, 0.020, 0.114),
        (0.58, 0.188, 0.024, 0.014, 0.088),
    ]
    b_rings = []
    for hb, hw, wing, lumb, th in back_stations:
        c_p = back_base + b_up * hb
        b_rings.append([
            c_p + Vector((-hw, 0, 0)) + b_fwd * (wing * 0.40),
            c_p + Vector((-hw * 0.94, 0, 0)) + b_fwd * (wing + 0.02),   # Left bolster ridge
            c_p + Vector((-hw * 0.54, 0, 0)) + b_fwd * (lumb + 0.015),  # Left inner seam
            c_p + b_fwd * (lumb + 0.022),                               # Center lumbar curve
            c_p + Vector(( hw * 0.54, 0, 0)) + b_fwd * (lumb + 0.015),  # Right inner seam
            c_p + Vector(( hw * 0.94, 0, 0)) + b_fwd * (wing + 0.02),   # Right bolster ridge
            c_p + Vector(( hw, 0, 0)) + b_fwd * (wing * 0.40),
            c_p + Vector(( hw * 0.92, 0, 0)) - b_fwd * (th * 0.62),     # Smooth rounded rear seatback shell (5 pts!)
            c_p + Vector(( hw * 0.55, 0, 0)) - b_fwd * (th * 0.96),
            c_p - b_fwd * (th + 0.008),
            c_p + Vector((-hw * 0.55, 0, 0)) - b_fwd * (th * 0.96),
            c_p + Vector((-hw * 0.92, 0, 0)) - b_fwd * (th * 0.62),
        ])
    pb.loft(b_rings, M.IntLeather, closed_ring=True, cap_ends=True, auto_angle=52.0, outward_hint=None)

    # Contoured perforated center backrest insert + rear map-pocket pouch + red contrast bolster stitching (Stage 3)
    if hi:
        # Rear seatback hard trim pocket (visible from rear seat!)
        pkt_c = back_base + b_up * 0.19 - b_fwd * 0.122
        pb.box(pkt_c, (0.31, 0.21, 0.018), M.IntLeatherInsert, rot_deg=(-15, 0, 0), bevel=0.007)
        if stage >= 3:
            ins_b_rings = []
            for hb, hw, _, lumb, _ in back_stations[:4]:
                c_p = back_base + b_up * hb
                ihw = hw * 0.48
                ins_b_rings.append([
                    c_p + Vector((-ihw, 0, 0)) + b_fwd * (lumb + 0.020),
                    c_p + b_fwd * (lumb + 0.026),
                    c_p + Vector(( ihw, 0, 0)) + b_fwd * (lumb + 0.020),
                ])
            pb.loft(ins_b_rings, M.IntLeatherInsert, auto_angle=44.0, outward_hint=(0.0, 0.25, 1.0))
            for sd in (-1.0, 1.0):
                # Refined crimson stitching along backrest side bolsters
                st_b = [back_base + b_up * h + Vector((sd * hw * 0.88, 0, 0)) + b_fwd * (wing + 0.022)
                        for h, hw, wing, _, _ in back_stations]
                pb.tube(st_b, 0.0026, M.IntStitchRed, segs=4, smooth_path=False)
                # Refined crimson stitching along cushion side bolsters
                st_c = [Vector((sx + sd * hw * 0.90, seat_y + yo + 0.096 + bh, seat_z + zo))
                        for zo, yo, hw, bh in cush_stations[:4]]
                pb.tube(st_c, 0.0026, M.IntStitchRed, segs=4, smooth_path=False)

    # 4. Twin Chrome Headrest Guide Posts + Sculpted Ergonomic Headrest
    hr_base = back_base + b_up * 0.56
    hr_top = hr_base + b_up * 0.075
    for px in (-0.058, 0.058):
        pb.cyl(hr_base + Vector((px, 0, 0)) - b_fwd * 0.015, hr_top + Vector((px, 0, 0)) - b_fwd * 0.012, 0.007, M.Chrome, segs=8 if hi else 6)
    hr_c = hr_top + b_up * 0.078 + b_fwd * 0.004
    pb.box(hr_c, (0.225, 0.165, 0.098), M.IntLeather, rot_deg=(-8, 0, 0), taper_top=0.86, bevel=0.026)


def _build_seats(m, router, hi, stage):
    """Sculpted 50cm front bucket seats + contoured rear bench seat with 3 sculpted headrests & center fold armrest."""
    _build_sculpted_bucket_seat(router.for_part("INT_Seat_FrontL"), DRIVER_AXIS_X, m.seat_y, m.seat_z, m.carpet_y, hi, stage)
    _build_sculpted_bucket_seat(router.for_part("INT_Seat_FrontR"), PASSENGER_AXIS_X, m.seat_y, m.seat_z, m.carpet_y, hi, stage)

    if not m.has_rear_bench:
        return

    pb = router.for_part("INT_Seat_RearBench")
    rz = m.rear_seat_z
    ry = m.rear_seat_y
    rw_half = abs(m.inner_side_x(1.0, rz, 0.45, margin=0.085))

    # Solid lower rear seat riser base bolted to carpet floor
    riser_h = max(0.06, ry - m.carpet_y + 0.01)
    pb.box((0.0, m.carpet_y + riser_h * 0.5, rz - 0.02), (rw_half * 1.92, riser_h, 0.42), M.IntCarpet, bevel=0.0)

    # Contoured 3-passenger rear bench cushion (sculpted left/right bolstered buckets + raised center)
    nx_r = 10 if hi else 6
    c_rings = []
    for zo, yo in ((-0.20, -0.010), (0.02, 0.010), (0.22, 0.032), (0.26, 0.004)):
        row = []
        for i in range(nx_r + 1):
            xn = -1.0 + 2.0 * i / float(nx_r)
            x = xn * rw_half
            # Subtle twin outboard passenger seat scallops at |xn| ~ 0.60
            scallop = -0.018 * (math.exp(-((abs(xn) - 0.58) / 0.22) ** 2))
            bolster = 0.022 * (abs(xn) ** 4)
            row.append(Vector((x, ry + 0.095 + yo + scallop + bolster, rz + zo)))
        c_rings.append(row)
    pb.loft(c_rings, M.IntLeather, auto_angle=44.0, outward_hint=(0.0, 1.0, 0.15))
    # Front vertical cushion apron closing the base cleanly
    pb.box((0.0, ry + 0.045, rz + 0.24), (rw_half * 1.96, 0.10, 0.05), M.IntLeather, bevel=0.014)

    # Contoured reclined rear backrest + center fold-down armrest seam + outboard headrests!
    rb_c = Vector((0.0, ry + 0.34, rz - 0.20))
    pb.box(rb_c, (rw_half * 1.94, 0.52, 0.13), M.IntLeather, rot_deg=(-15, 0, 0), bevel=0.028)
    if hi:
        # Center fold-down rear armrest panel + outboard perforated leather inserts & red stitching
        pb.box((0.0, ry + 0.28, rz - 0.145), (0.24, 0.34, 0.045), M.IntLeatherInsert, rot_deg=(-15, 0, 0), bevel=0.010)
        for side in (-1.0, 1.0):
            ox = side * rw_half * 0.60
            pb.box((ox, ry + 0.33, rz - 0.140), (0.32, 0.36, 0.016), M.IntLeatherInsert, rot_deg=(-15, 0, 0), bevel=0.005)
            if stage >= 3:
                pb.box((ox - side * 0.18, ry + 0.33, rz - 0.134), (0.005, 0.36, 0.005), M.IntStitchRed, rot_deg=(-15, 0, 0), bevel=0.0)
                pb.box((ox + side * 0.18, ry + 0.33, rz - 0.134), (0.005, 0.36, 0.005), M.IntStitchRed, rot_deg=(-15, 0, 0), bevel=0.0)
            # Rear outboard sculpted headrests on chrome posts
            hr_y = min(m.inner_roof_pt(side * 0.55, 0.18).y - 0.11, ry + 0.65)
            hr_z = rz - 0.27
            for px in (-0.05, 0.05):
                pb.cyl((ox + px, ry + 0.56, hr_z + 0.01), (ox + px, hr_y - 0.03, hr_z), 0.006, M.Chrome, segs=6)
            pb.box((ox, hr_y, hr_z), (0.21, 0.14, 0.09), M.IntLeather, rot_deg=(-10, 0, 0), taper_top=0.88, bevel=0.022)


def _build_pedals_mirror_visors_belts(m, router, hi, stage):
    """3 Sport pedals (dead-pedal/clutch, brake, accelerator), interior rearview mirror on stalk,
    dual folding sun visors with clips, and B-pillar diagonal seatbelts with metal latches."""
    # 1. Pedals in Driver Footwell (centered on DRIVER_AXIS_X = -0.38!)
    pb_ped = router.for_part("INT_Pedals")
    py = m.pedal_y
    pz = m.pedal_z
    # Clutch / Footrest (-0.50), Brake (-0.38, wider), Accelerator (-0.26, tall floor/organ-hinged)
    pedal_list = [
        (-0.50, py + 0.01, pz + 0.01, 0.058, 0.095, -24.0, True),
        (DRIVER_AXIS_X, py + 0.015, pz - 0.01, 0.088, 0.068, -22.0, True),
        (-0.255, py - 0.015, pz + 0.025, 0.048, 0.125, -34.0, False),
    ]
    for px, y_p, z_p, pw, ph, pitch, top_hung in pedal_list:
        # Steel lever arm connecting pedal pad up into under-dash cowl (never floating!)
        if top_hung:
            pb_ped.cyl((px, y_p + 0.01, z_p + 0.015), (px, y_p + 0.21, z_p + 0.05), 0.0085, M.DarkMetal, segs=6)
        else:
            pb_ped.cyl((px, m.carpet_y + 0.01, z_p + 0.03), (px, y_p + 0.04, z_p + 0.01), 0.008, M.DarkMetal, segs=6)
        # Brushed aluminum sport pedal pad with rubber grip strips
        pb_ped.box((px, y_p, z_p), (pw, ph, 0.014), M.IntBrushedAlu, rot_deg=(pitch, 0, 0), bevel=0.0)
        if stage >= 3 and hi:
            for ri in (-1, 0, 1):
                pb_ped.box((px, y_p + ri * (ph * 0.24), z_p - 0.008), (pw * 0.72, 0.009, 0.004), M.Rubber, rot_deg=(pitch, 0, 0), bevel=0.0)

    # 2. Interior Rearview Mirror mounted to upper windshield header on articulated stalk
    pb_mir = router.for_part("INT_RearviewMirror")
    ws_top = m.inner_roof_pt(0.0, 0.96, inset_y=0.028)
    mir_pos = Vector((0.0, ws_top.y - 0.095, ws_top.z + 0.045))
    pb_mir.cyl((0.0, ws_top.y + 0.005, ws_top.z + 0.085), mir_pos + Vector((0, 0.018, 0.015)), 0.010, M.IntMattePlastic, segs=8 if hi else 6)
    pb_mir.box(mir_pos, (0.215, 0.056, 0.024), M.IntMattePlastic, rot_deg=(4, 0, 0), bevel=0.008)
    pb_mir.box(mir_pos + Vector((0, 0, -0.012)), (0.200, 0.044, 0.005), M.IntMirrorGlass, rot_deg=(4, 0, 0), bevel=0.0)

    # 3. Dual Sculpted Sun Visors tucked cleanly along upper front headliner with retention clips
    pb_vis = router.for_part("INT_SunVisors")
    for side in (-1.0, 1.0):
        vx = side * min(0.37, abs(m.inner_roof_pt(side * 0.88, 0.95).x) - 0.16)
        vp = m.inner_roof_pt(vx / max(0.3, m.hw * m.arch.roof_hw_factor()), 0.92, inset_y=0.048)
        pb_vis.box((vx, vp.y, vp.z), (0.31, 0.018, 0.115), M.IntHeadliner, rot_deg=(-14, 0, -3 * side), bevel=0.006)
        if stage >= 3 and hi:
            # Outer pivot bracket & inner visor retention clip
            pb_vis.cyl((vx + side * 0.145, vp.y + 0.028, vp.z + 0.04), (vx + side * 0.145, vp.y, vp.z + 0.04), 0.007, M.IntMattePlastic, segs=6)
            pb_vis.box((vx - side * 0.135, vp.y + 0.018, vp.z + 0.03), (0.018, 0.022, 0.020), M.IntMattePlastic, bevel=0.0)

    # 4. Front Seatbelts (B-pillar shoulder D-ring -> taut webbing strap -> lower anchor + red-button console buckle!)
    if stage >= 3 and hi:
        pb_sb = router.for_part("INT_Seatbelts")
        b_t = 0.55 if m.arch.pickup else (0.69 if m.arch.van else (0.44 if m.arch.coupe else 0.49))
        z_b = lerp(m.c["rear"], m.c["front"], b_t)
        belt_y_b = m.arch.belt_y(z_b)
        for side in (-1.0, 1.0):
            sx = side * abs(DRIVER_AXIS_X)
            y_sh = min(m.inner_roof_pt(side * 0.85, b_t).y - 0.14, m.seat_y + 0.62)
            # Follow actual inward upper B-pillar tumblehome above the beltline so D-ring never pokes glass!
            if y_sh > belt_y_b:
                h_sh = max(0.0, min(0.88, (y_sh - belt_y_b) / max(0.20, m.H - belt_y_b)))
                p_top = m.inner_side_glass_pt(side, b_t, h_sh, inset_x=0.056)
                p_top = Vector((p_top.x, y_sh, z_b))
            else:
                p_top = Vector((m.inner_side_x(side, z_b, 0.88, margin=0.095), y_sh, z_b))
            x_bot = m.inner_side_x(side, z_b, 0.20, margin=0.085)
            p_bot = Vector((x_bot, m.carpet_y + 0.10, z_b - 0.02))
            # Brushed aluminum D-ring anchor loop on B-pillar
            pb_sb.box(p_top, (0.014, 0.044, 0.052), M.IntBrushedAlu, bevel=0.0)
            # Flat woven seatbelt strap hugging B-pillar from D-ring to floor retractor
            strap_v = p_top - p_bot
            tilt_z = math.degrees(math.atan2(strap_v.x, max(0.1, strap_v.y)))
            pb_sb.box(p_top.lerp(p_bot, 0.5), (0.008, strap_v.length, 0.044), M.IntSeatbelt, rot_deg=(0, 0, -tilt_z), bevel=0.0)
            # Brushed steel tongue latch resting along strap
            pb_sb.box(p_top.lerp(p_bot, 0.42) - Vector((side * 0.010, 0, 0)), (0.012, 0.048, 0.036), M.IntBrushedAlu, bevel=0.0)
            # Inboard seat-side buckle receiver with classic red RELEASE button beside center console!
            bk_p = Vector((sx - side * 0.255, m.seat_y + 0.135, m.seat_z - 0.09))
            pb_sb.box(bk_p, (0.026, 0.068, 0.044), M.IntPianoBlack, rot_deg=(12, 0, 0), bevel=0.0)
            pb_sb.box(bk_p + Vector((0, 0.035, 0.006)), (0.020, 0.012, 0.024), M.IntStitchRed, rot_deg=(12, 0, 0), bevel=0.0)


# ==============================================================================
# PUBLIC ENTRY POINT
# ==============================================================================
def build_car_interior(arch, stage=3, named_parts=None, include_steering_wheel=True):
    """Builds the complete interior for any CarArchitect style (Classic, Compact, Executive, Coupe, GT,
    Utility, Pickup, Van, Patrol) without touching any exterior vertex, scale, origin, or wheel hub."""
    m = CabinMetrics(arch)
    router = _TaggedRouter(arch.pb, arch.lod, named_parts=named_parts)
    hi = arch.pb.hi

    if stage == 1:
        _build_stage1_blockout(m, router)
        return m

    # Stage 2 (sculpted main forms) & Stage 3 (full details + materials)
    _build_carpet_and_bulkheads(m, router, hi)
    _build_headliner_and_pillars(m, router, hi, stage)
    _build_door_panels(m, router, hi, stage)
    _build_dashboard(m, router, hi, stage)
    _build_steering_and_stalks(m, router, hi, stage, include_wheel=include_steering_wheel)
    _build_center_console(m, router, hi, stage)
    _build_seats(m, router, hi, stage)
    _build_pedals_mirror_visors_belts(m, router, hi, stage)
    return m
