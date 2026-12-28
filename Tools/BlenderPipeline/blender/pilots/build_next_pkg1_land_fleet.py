"""GRIDROAM Next Rounds — Package 1: Remaining 7 Core Land Fleet Vehicles (Completes 100% of Cars, Motos & Bikes!):
  1. Coach_Coupe.fbx     (2-Door Sport Coupe — fastback roof, ducktail lip, quad tips, aggressive splitter & intakes)
  2. Coach_Executive.fbx (Flagship Luxury Executive Sedan — tall multi-slat chrome grille, chrome DLO, refined twin exhausts)
  3. Coach_GT.fbx        (Mid-Engine Supercar GT — louvered engine deck, carbon front splitter, fixed GT wing, quad center exhausts)
  4. Moto_Naked.fbx      (Streetfighter Naked — angular insectoid LED mask, exposed trellis frame, USD Ohlins forks, belly pan)
  5. Moto_Touring.fbx    (Adventure/Sport Tourer — tall touring screen, twin-lamp fairing, hard side panniers, crash bars)
  6. Bike_BMX.fbx        (Freestyle Street BMX — exact CrankRadius=0.15m crank, gusseted compact frame, high crossbar bars & pegs)
  7. Bike_Electric.fbx   (Urban E-Bike — exact CrankRadius=0.15m crank, integrated downtube battery, step-through frame & rack)

All 7 preserve 100% of Chassis.Of / CycleSpec pivots, Aero1/Aero2/Luggage attachments, strict 3 LODs (LOD2 AABB drift <= 6%),
SRP Batcher Coachwork finish slots (<= 7 draw calls), and 0 KB exclusive VRAM.
"""
import json
import math
import os
import sys
import bpy
from mathutils import Vector

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", ".."))
FK_DIR = os.path.join(REPO_ROOT, "scripts", "blender", "fleetkit")
PIPE_SCRIPTS = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "scripts"))
PILOTS_DIR = os.path.dirname(os.path.abspath(__file__))
for p in (FK_DIR, PIPE_SCRIPTS, PILOTS_DIR):
    if p not in sys.path:
        sys.path.insert(0, p)

from fk import M, lerp
from cars import CarArchitect, build_aero_kit
import twowheelers as tw
from build_night_pkg1_fleet import _apply_crisp_bevel_guard, _export_one_fleet
from build_pilot_twowheelers import _crisp_part_builder


def _add_enclosed_wells(arch):
    pb = arch.pb
    pb.box((0.0, arch.floor_y + 0.04, 0.0), (arch.hw * 1.48, 0.08, arch.c["L"] * 0.90), M.DeepWell, bevel=0.0)
    arch_n = 14 if pb.hi else (9 if pb.mid else 6)
    for side in (-1.0, 1.0):
        for ax in (arch.axle_r, arch.axle_f):
            outer_ring, inner_ring = [], []
            inner_x = side * max(0.32, arch.track - arch.tyre * 0.72)
            for i in range(arch_n + 1):
                ang = math.pi * i / float(arch_n)
                z = ax - math.cos(ang) * arch.r_arch
                y = arch.r + math.sin(ang) * arch.r_arch
                p_lip = arch.side_point(side, z, 0.0)
                outer_ring.append(Vector((p_lip.x, max(arch.floor_y, y - 0.004), z)))
                inner_ring.append(Vector((inner_x, max(arch.floor_y, y - 0.015), z)))
            pb.loft([outer_ring, inner_ring], M.DeepWell, auto_angle=50.0, outward_hint=(0.0, -1.0, 0.0))
            pb.box((inner_x, arch.r + arch.r_arch * 0.34, ax), (0.03, arch.r_arch * 1.38, arch.r_arch * 2.04), M.DeepWell, bevel=0.0)
            if pb.mid:
                pb.cyl((side * 0.44, arch.r - 0.04, ax), (side * arch.track, arch.r - 0.01, ax), 0.022, M.Gunmetal, segs=6)


def _add_lod2_mirror_silhouette(arch):
    if not arch.pb.mid:
        for s in (-1.0, 1.0):
            arch.pb.box((s * (arch.hw + 0.14), arch.belt_y(arch.c["front"] - 0.24) + 0.05, arch.c["front"] - 0.24),
                        (0.10, 0.07, 0.07), M.SatinBlack, bevel=0.0)


# ==============================================================================
# 1. COACH_COUPE (2-Door Performance Sport Coupe)
# ==============================================================================
class NextCoupeArchitect(CarArchitect):
    def __init__(self, lod):
        super().__init__("Coupe", lod)
        _apply_crisp_bevel_guard(self, lod)

    def _build_underbody_and_wheel_wells(self):
        _add_enclosed_wells(self)

    def _build_front_face(self):
        pb = self.pb
        z_nose = self.hl + 0.028
        y_top = self.belt_y(self.hl)
        gw, gh = self.hw * 1.04, 0.22
        gy, gz = y_top - gh * 0.5 - 0.06, z_nose + 0.012
        # Wide low aggressive sport coupe honeycomb grille + carbon front chin splitter
        pb.box((0.0, gy, gz - 0.010), (gw + 0.05, gh + 0.04, 0.05), M.SatinBlack, bevel=0.012)
        pb.box((0.0, gy, gz + 0.004), (gw, gh, 0.04), M.DeepWell, bevel=0.006)
        if pb.mid:
            pb.box((0.0, gy + 0.02, gz + 0.022), (gw * 0.94, 0.018, 0.016), M.Carbon, bevel=0.003)
            pb.box((0.0, gy + 0.02, gz + 0.028), (0.11, 0.065, 0.018), M.Chrome, bevel=0.004)
        # Carbon aero front lip splitter + deep side brake-cooling ducts
        by = self.floor_y + 0.11
        pb.box((0.0, by - 0.02, z_nose + 0.055), (self.hw * 1.92, 0.055, 0.16), M.Carbon, bevel=0.008 if pb.mid else 0.0)
        pb.box((0.0, by + 0.05, z_nose + 0.068), (0.48, 0.10, 0.016), M.PlateWhite, bevel=0.003)
        pb.box((-0.205, by + 0.05, z_nose + 0.074), (0.052, 0.095, 0.008), M.PlateBlue, bevel=0.0)
        for s in (-1.0, 1.0):
            hx = s * (self.hw * 0.72)
            hy = y_top - 0.065
            pb.box((hx, hy, z_nose - 0.008), (0.39, 0.135, 0.11), M.SatinBlack, rot_deg=(0, -18 * s, 6 * s), bevel=0.010 if pb.mid else 0.0)
            pb.box((hx, hy, z_nose + 0.018), (0.35, 0.105, 0.066), M.Head, rot_deg=(0, -18 * s, 6 * s), bevel=0.006 if pb.mid else 0.0)
            if pb.mid:
                pb.box((s * self.hw * 0.78, by + 0.06, z_nose + 0.045), (0.24, 0.12, 0.05), M.DeepWell, bevel=0.008)

    def _build_style_signatures(self):
        pb = self.pb
        _add_lod2_mirror_silhouette(self)
        # Integrated carbon ducktail trunk spoiler + rear diffuser + quad chrome exhausts
        z_tail = -self.hl
        pb.box((0.0, self.belt_y(z_tail + 0.05) + 0.04, z_tail + 0.04), (self.hw * 1.62, 0.045, 0.15), M.Carbon, rot_deg=(12, 0, 0), bevel=0.008 if pb.mid else 0.0)
        if pb.mid:
            pb.box((0.0, self.floor_y + 0.11, z_tail - 0.032), (self.hw * 1.64, 0.15, 0.09), M.Carbon, bevel=0.010)
            for sx in (-0.54, -0.44, 0.44, 0.54):
                pb.cyl((sx, self.floor_y + 0.085, z_tail + 0.05), (sx, self.floor_y + 0.085, z_tail - 0.085), 0.034, M.Chrome, segs=8)
            z_mid = (self.axle_r + self.axle_f) * 0.5
            span_mid = (self.axle_f - self.axle_r) - 2.0 * self.r_arch - 0.06
            for s in (-1.0, 1.0):
                px = self.side_point(s, z_mid, 0.08).x + s * 0.012
                pb.box((px, self.floor_y + 0.055, z_mid), (0.042, 0.075, span_mid), M.Carbon, bevel=0.006)


# ==============================================================================
# 2. COACH_EXECUTIVE (Flagship Luxury Executive Sedan)
# ==============================================================================
class NextExecutiveArchitect(CarArchitect):
    def __init__(self, lod):
        super().__init__("Executive", lod)
        _apply_crisp_bevel_guard(self, lod)

    def _build_underbody_and_wheel_wells(self):
        _add_enclosed_wells(self)

    def _build_front_face(self):
        pb = self.pb
        z_nose = self.hl + 0.030
        y_top = self.belt_y(self.hl)
        # Tall stately chrome executive grille with vertical & horizontal chrome slats + hood ornament
        gw, gh = self.hw * 0.88, 0.30
        gy, gz = y_top - gh * 0.5 - 0.035, z_nose + 0.012
        pb.box((0.0, gy, gz - 0.010), (gw + 0.06, gh + 0.045, 0.055), M.Chrome, bevel=0.014)
        pb.box((0.0, gy, gz + 0.004), (gw, gh, 0.042), M.DeepWell, bevel=0.008)
        if pb.mid:
            for k_i in (-2, -1, 0, 1, 2):
                pb.box((0.0, gy + k_i * 0.050, gz + 0.020), (gw * 0.94, 0.014, 0.016), M.Chrome, bevel=0.003)
            pb.box((0.0, gy, gz + 0.024), (0.022, gh * 0.94, 0.018), M.Chrome, bevel=0.003)
            # Signature stand-up chrome executive hood star/emblem
            pb.cyl((0.0, y_top + 0.005, z_nose - 0.08), (0.0, y_top + 0.055, z_nose - 0.08), 0.018, M.Chrome, r1=0.008, segs=6)

        by = self.floor_y + 0.14
        pb.box((0.0, by, z_nose + 0.028), (self.hw * 1.88, 0.16, 0.115), M.SatinBlack, bevel=0.016 if pb.mid else 0.0)
        pb.box((0.0, by + 0.055, z_nose + 0.082), (self.hw * 1.72, 0.022, 0.018), M.Chrome, bevel=0.003)
        pb.box((0.0, by + 0.01, z_nose + 0.088), (0.50, 0.105, 0.016), M.PlateWhite, bevel=0.003)
        pb.box((-0.215, by + 0.01, z_nose + 0.094), (0.055, 0.100, 0.008), M.PlateBlue, bevel=0.0)
        for s in (-1.0, 1.0):
            hx = s * (self.hw * 0.72)
            hy = y_top - 0.075
            pb.box((hx, hy, z_nose - 0.006), (0.40, 0.155, 0.11), M.SatinBlack, rot_deg=(0, -14 * s, 0), bevel=0.012 if pb.mid else 0.0)
            pb.box((hx, hy, z_nose + 0.020), (0.36, 0.125, 0.068), M.Head, rot_deg=(0, -14 * s, 0), bevel=0.008 if pb.mid else 0.0)

    def _build_style_signatures(self):
        pb = self.pb
        _add_lod2_mirror_silhouette(self)
        if pb.mid:
            # Executive chrome lower door trim blade + panoramic sunroof + chrome twin rectangular exhaust bezels
            z_mid = (self.axle_r + self.axle_f) * 0.5
            span_mid = (self.axle_f - self.axle_r) - 2.0 * self.r_arch - 0.06
            for s in (-1.0, 1.0):
                px = self.side_point(s, z_mid, 0.14).x + s * 0.012
                pb.box((px, self.floor_y + 0.14, z_mid), (0.020, 0.032, span_mid), M.Chrome, bevel=0.004)
            p0 = self.roof_point(0.0, 0.24)
            p1 = self.roof_point(0.0, 0.80)
            pb.box((0.0, (p0.y + p1.y) * 0.5 + 0.005, (p0.z + p1.z) * 0.5),
                   (self.hw * self.roof_hw_factor() * 1.28, 0.012, abs(p1.z - p0.z)), M.SatinBlack, bevel=0.004)
            z_tail = -self.hl
            pb.box((0.0, self.belt_y(z_tail) - 0.08, z_tail - 0.026), (self.hw * 1.48, 0.022, 0.016), M.Chrome, bevel=0.003)
            for s in (-1.0, 1.0):
                pb.box((s * 0.58, self.floor_y + 0.10, z_tail - 0.038), (0.20, 0.068, 0.065), M.Chrome, bevel=0.008)


# ==============================================================================
# 3. COACH_GT (Mid-Engine Exotic Supercar)
# ==============================================================================
class NextGtArchitect(CarArchitect):
    def __init__(self, lod):
        super().__init__("GT", lod)
        _apply_crisp_bevel_guard(self, lod)

    def _build_underbody_and_wheel_wells(self):
        _add_enclosed_wells(self)

    def _build_front_face(self):
        pb = self.pb
        z_nose = self.hl + 0.030
        y_top = self.belt_y(self.hl)
        by = self.floor_y + 0.095
        # Low-slung supercar carbon front splitter + wide 3-bay cooling intakes + razor LED headlights
        pb.box((0.0, by - 0.022, z_nose + 0.068), (self.hw * 1.96, 0.045, 0.19), M.Carbon, bevel=0.008 if pb.mid else 0.0)
        pb.box((0.0, by + 0.06, z_nose + 0.024), (self.hw * 1.82, 0.14, 0.095), M.DeepWell, bevel=0.010 if pb.mid else 0.0)
        pb.box((0.0, by + 0.05, z_nose + 0.072), (0.46, 0.095, 0.014), M.PlateWhite, bevel=0.003)
        pb.box((-0.195, by + 0.05, z_nose + 0.078), (0.050, 0.090, 0.008), M.PlateBlue, bevel=0.0)
        for s in (-1.0, 1.0):
            hx = s * (self.hw * 0.72)
            hy = y_top - 0.045
            pb.box((hx, hy, z_nose - 0.025), (0.36, 0.095, 0.16), M.SatinBlack, rot_deg=(12, -22 * s, 8 * s), bevel=0.008 if pb.mid else 0.0)
            pb.box((hx, hy + 0.012, z_nose - 0.004), (0.32, 0.068, 0.11), M.Head, rot_deg=(12, -22 * s, 8 * s), bevel=0.005 if pb.mid else 0.0)
            if pb.mid:
                # Front carbon aero dive-planes / canards
                pb.box((s * (self.hw * 0.96), by + 0.08, z_nose + 0.02), (0.065, 0.016, 0.16), M.Carbon, rot_deg=(14, 0, -10 * s), bevel=0.003)

    def _build_style_signatures(self):
        pb = self.pb
        _add_lod2_mirror_silhouette(self)
        z_tail = -self.hl
        # Iconic Pedestal-Mounted Carbon GT Supercar Rear Wing (kept across LOD0/1/2 so AABB stays exact!)
        wy = self.belt_y(z_tail + 0.12) + 0.24
        wz = z_tail + 0.12
        pb.box((0.0, wy, wz), (self.hw * 1.84, 0.036, 0.26), M.Carbon, rot_deg=(-7, 0, 0), bevel=0.008 if pb.mid else 0.0)
        for s in (-1.0, 1.0):
            pb.box((s * (self.hw * 0.92), wy - 0.01, wz), (0.020, 0.145, 0.30), M.Carbon, bevel=0.004 if pb.mid else 0.0)
            pb.box((s * 0.44, wy - 0.12, wz + 0.02), (0.026, 0.22, 0.14), M.SatinBlack, bevel=0.004 if pb.mid else 0.0)
        if pb.mid:
            # Aggressive multi-strake carbon rear diffuser + quad central titanium exhausts + side engine air scoops
            pb.box((0.0, self.floor_y + 0.11, z_tail - 0.035), (self.hw * 1.76, 0.16, 0.11), M.Carbon, bevel=0.010)
            for fx in (-0.56, -0.28, 0.28, 0.56):
                pb.box((fx, self.floor_y + 0.09, z_tail - 0.082), (0.016, 0.12, 0.10), M.Carbon, bevel=0.002)
            for ex in (-0.24, -0.14, 0.14, 0.24):
                pb.cyl((ex, self.floor_y + 0.15, z_tail + 0.04), (ex, self.floor_y + 0.15, z_tail - 0.090), 0.036, M.Titanium, segs=8)
            for s in (-1.0, 1.0):
                px = self.side_point(s, -0.58, 0.55).x + s * 0.014
                pb.box((px, self.belt_y(-0.58) - 0.14, -0.58), (0.048, 0.26, 0.38), M.Carbon, bevel=0.008)


# ==============================================================================
# 4 & 5. MOTO_NAKED & MOTO_TOURING (Crisp Mobile 3-LOD Upgrades via twowheelers)
# ==============================================================================
def build_next_moto_pair(style, lod):
    """Build crisp 3-LOD Naked or Touring motorcycle preserving exact CycleSpec pivots & LOD2 AABB."""
    c = tw.CycleSpec(style, 0)
    # Use _crisp_part_builder so bevels & subsurf stay mobile-budget crisp!
    pb_fork = _crisp_part_builder(lod, pivot=c.front)
    pb_fork.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)
    tw._build_moto_fork(pb_fork, c)
    if not pb_fork.mid:
        # Keep mirror/bar silhouette on LOD2 so AABB stays within < 5%
        for s in (-1.0, 1.0):
            pb_fork.box((s * (c.grip.x + 0.05), c.grip.y + 0.12, c.grip.z + 0.03), (0.09, 0.06, 0.03), M.SatinBlack, bevel=0.0)

    pb_frame = _crisp_part_builder(lod, pivot=(0.0, 0.0, 0.0))
    pb_frame.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)
    pb_frame.add_ao_proxy_cylinder_x(c.rear, c.radius, c.width)
    # Build complete sculpted frame via tw.build_cycle_frame on crisp builder
    if style == "Touring":
        # Touring signature: tall aero fairing windscreen + integrated twin-lamp nose + hard side panniers!
        tw._sculpted_moto_tank(pb_frame, c)
        tw._sculpted_moto_saddle_and_tail(pb_frame, c)
        # Tall touring nose cowl & windscreen + engine + swingarm
        pb_frame.box((0.0, 0.90, 0.48), (0.38, 0.32, 0.30), M.Paint, taper_front=0.74, bevel=0.016 if pb_frame.hi else 0.0)
        pb_frame.box((0.0, 1.15, 0.42), (0.34, 0.30, 0.024), M.Glass, rot_deg=(-28, 0, 0), bevel=0.006 if pb_frame.hi else 0.0)
        for s in (-1.0, 1.0):
            pb_frame.box((s * 0.11, 0.88, 0.62), (0.12, 0.075, 0.032), M.Head, bevel=0.004 if pb_frame.mid else 0.0)
            # Hard lockable touring side pannier cases (iconic Touring silhouette — kept across all LODs!)
            pb_frame.box((s * 0.28, 0.66, -0.58), (0.18, 0.30, 0.44), M.SatinBlack, bevel=0.014 if pb_frame.hi else 0.0)
            pb_frame.box((s * 0.36, 0.68, -0.58), (0.025, 0.22, 0.36), M.Paint, bevel=0.006 if pb_frame.mid else 0.0)
            # Engine crash bars & tubular swingarm
            pb_frame.cyl((s * 0.12, 0.38, -0.18), c.rear + Vector((s * 0.125, 0, 0)), 0.024, M.Alloy, segs=6 if pb_frame.hi else 5)
            pb_frame.cyl((s * 0.04, 0.80, 0.34), (s * 0.13, 0.40, -0.18), 0.024, M.Gunmetal, segs=5)
        pb_frame.box((0.0, 0.46, 0.04), (0.28, 0.28, 0.38), M.Gunmetal, bevel=0.014 if pb_frame.hi else 0.0)
        pb_frame.cyl((0.14, 0.42, 0.16), (0.17, 0.40, -0.78), 0.044, M.Chrome, r1=0.052, segs=8 if pb_frame.hi else 5)
        pb_frame.cyl(c.rear - Vector((0.14, 0, 0)), c.rear + Vector((0.14, 0, 0)), 0.015, M.Alloy, segs=6)
    else:
        # Naked Streetfighter: exposed bright metallic trellis frame, muscular sculpted tank, belly pan & stubby muffler!
        tw._sculpted_moto_tank(pb_frame, c)
        tw._sculpted_moto_saddle_and_tail(pb_frame, c)
        for s in (-1.0, 1.0):
            # Exposed red/steel Ducati-style trellis frame tubes!
            pb_frame.tube([(s * 0.04, 0.84, 0.40), (s * 0.15, 0.72, 0.12), (s * 0.14, 0.42, -0.18)], 0.018, M.BremboRed, segs=6 if pb_frame.hi else 5, smooth_path=False)
            pb_frame.cyl((s * 0.15, 0.72, 0.12), (s * 0.13, 0.48, 0.24), 0.014, M.BremboRed, segs=5)
            pb_frame.cyl((s * 0.13, 0.40, -0.18), c.rear + Vector((s * 0.125, 0, 0)), 0.026, M.Gunmetal, segs=6 if pb_frame.hi else 5)
            pb_frame.box((s * 0.16, 0.72, 0.28), (0.045, 0.18, 0.24), M.Paint, rot_deg=(12, -14 * s, 0), bevel=0.008 if pb_frame.hi else 0.0)
        pb_frame.box((0.0, 0.46, 0.06), (0.26, 0.27, 0.36), M.DarkMetal, bevel=0.014 if pb_frame.hi else 0.0)
        pb_frame.box((0.0, 0.28, 0.10), (0.24, 0.09, 0.38), M.Carbon, bevel=0.010 if pb_frame.hi else 0.0)  # carbon belly pan!
        pb_frame.cyl((0.14, 0.30, 0.14), (0.18, 0.46, -0.58), 0.044, M.Titanium, r1=0.054, segs=8 if pb_frame.hi else 5)
        pb_frame.cyl(c.rear - Vector((0.14, 0, 0)), c.rear + Vector((0.14, 0, 0)), 0.015, M.Alloy, segs=6)

    return pb_frame, pb_fork


# ==============================================================================
# 6 & 7. BIKE_BMX & BIKE_ELECTRIC (Exact CrankRadius = 0.15 m Contract!)
# ==============================================================================
def build_next_bike_crank(style, lod):
    c = tw.CycleSpec(style, 0)
    pb = _crisp_part_builder(lod, pivot=c.crank)
    b = c.crank
    crank_len = 0.150  # Exact match to BicycleController.CrankRadius = 0.15f!
    ring_r = 0.062 if style == "BMX" else 0.088
    pb.cyl(b - Vector((0.078, 0, 0)), b + Vector((0.084, 0, 0)), 0.016, M.DarkMetal, segs=8 if pb.hi else 6)
    pb.cyl((b.x + 0.056, b.y, b.z), (b.x + 0.064, b.y, b.z), ring_r, M.Alloy if style == "BMX" else M.SatinBlack, segs=12 if pb.hi else 8)
    for s in (-1.0, 1.0):
        ax_end = b + Vector((s * 0.080, 0, 0))
        ped_in = b + Vector((s * 0.094, 0, s * crank_len))
        ped_out = b + Vector((s * 0.182, 0, s * crank_len))
        pb.box((ax_end + ped_in) * 0.5, (0.014, 0.028, crank_len + 0.022), M.Chrome if style == "BMX" else M.SatinBlack, bevel=0.002 if pb.hi else 0.0)
        pb.cyl(ped_in, ped_out, 0.006, M.Steel, segs=5)
        pb.box(b + Vector((s * 0.156, 0, s * crank_len)), (0.096, 0.018, 0.088), M.Gunmetal, bevel=0.002 if pb.hi else 0.0)
    return pb


def build_next_bmx_fork(lod):
    c = tw.CycleSpec("BMX", 0)
    pb = _crisp_part_builder(lod, pivot=c.front)
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)
    leg_x = 0.056
    crown = c.crown - Vector((0.0, 0.105, -0.020))
    stem_top = c.crown + Vector((0.0, 0.055, -0.012))
    pb.cyl(crown, stem_top, 0.018, M.SatinBlack, segs=6)
    pb.box(stem_top + Vector((0, 0.015, 0.022)), (0.052, 0.044, 0.062), M.Alloy, bevel=0.005 if pb.hi else 0.0)
    for s in (-1.0, 1.0):
        pb.cyl(c.front + Vector((s * leg_x, 0, 0)), crown + Vector((s * leg_x, 0, 0)), 0.016, M.Paint, segs=6)
        # Signature Freestyle BMX Front Stunt Axle Pegs!
        pb.cyl(c.front + Vector((s * leg_x, 0, 0)), c.front + Vector((s * (leg_x + 0.105), 0, 0)), 0.018, M.Steel, segs=8 if pb.hi else 5)
    # Iconic High-Rise 2-Piece BMX Crossbar Handlebars!
    bar_mid = stem_top + Vector((0, 0.018, 0.028))
    for s in (-1.0, 1.0):
        b_lo = Vector((s * 0.11, bar_mid.y, bar_mid.z))
        b_hi = Vector((s * 0.19, c.grip.y, c.grip.z + 0.01))
        g_out = Vector((s * c.grip.x, c.grip.y, c.grip.z))
        pb.tube([bar_mid, b_lo, b_hi, g_out], 0.013, M.SatinBlack, segs=6 if pb.hi else 5, smooth_path=False)
        pb.cyl(g_out - Vector((s * 0.11, 0, 0)), g_out + Vector((s * 0.015, 0, 0)), 0.018, M.Rubber, segs=6)
    # BMX horizontal crossbar!
    pb.cyl((-0.18, c.grip.y - 0.055, c.grip.z + 0.01), (0.18, c.grip.y - 0.055, c.grip.z + 0.01), 0.011, M.SatinBlack, segs=6)
    return pb


def build_next_bmx_frame(lod):
    c = tw.CycleSpec("BMX", 0)
    pb = _crisp_part_builder(lod, pivot=(0.0, 0.0, 0.0))
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)
    pb.add_ao_proxy_cylinder_x(c.rear, c.radius, c.width)
    b = c.crank
    ht_top = c.crown + Vector((0, 0.028, -0.008))
    ht_bot = c.crown - Vector((0, 0.088, -0.020))
    seat_top = Vector((0.0, 0.56, -0.15))
    saddle = Vector((0.0, 0.68, -0.19))
    pb.cyl(ht_bot, ht_top, 0.022, M.Paint, segs=6)
    pb.cyl(b - Vector((0.044, 0, 0)), b + Vector((0.044, 0, 0)), 0.026, M.Paint, segs=6)
    pb.cyl(ht_bot, b, 0.020, M.Paint, segs=6)
    pb.cyl(ht_top - Vector((0, 0.01, 0)), seat_top - Vector((0, 0.01, 0)), 0.018, M.Paint, segs=6)
    pb.cyl(b, seat_top, 0.018, M.Paint, segs=6)
    for s in (-1.0, 1.0):
        rear_ax = c.rear + Vector((s * 0.062, 0, 0))
        pb.cyl(b + Vector((s * 0.036, 0, 0)), rear_ax, 0.013, M.Paint, segs=5)
        pb.cyl(seat_top + Vector((s * 0.018, 0, 0)), rear_ax, 0.012, M.Paint, segs=5)
        # Rear BMX stunt axle pegs!
        pb.cyl(rear_ax, rear_ax + Vector((s * 0.105, 0, 0)), 0.018, M.Steel, segs=8 if pb.hi else 5)
    pb.cyl(seat_top, saddle - Vector((0, 0.015, 0)), 0.013, M.SatinBlack, segs=6)
    pb.box(saddle, (0.125, 0.044, 0.21), M.LeatherBlack, rot_deg=(-8, 0, 0), bevel=0.008 if pb.hi else 0.0)
    pb.box(saddle + Vector((0, -0.03, -0.095)), (0.038, 0.022, 0.020), M.Tail, bevel=0.002)
    if pb.mid:
        pb.tube([Vector((0.056, b.y + 0.055, b.z)), Vector((0.046, c.rear.y + 0.035, c.rear.z))], 0.0045, M.Steel, segs=4, smooth_path=False)
        pb.tube([Vector((0.056, b.y - 0.055, b.z)), Vector((0.046, c.rear.y - 0.035, c.rear.z))], 0.0045, M.Steel, segs=4, smooth_path=False)
    return pb


def build_next_electric_fork(lod):
    c = tw.CycleSpec("Electric", 0)
    pb = _crisp_part_builder(lod, pivot=c.front)
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)
    leg_x = 0.058
    crown = c.crown - Vector((0.0, 0.125, -0.026))
    stem_top = c.crown + Vector((0.0, 0.145, -0.036))
    pb.cyl(crown, stem_top, 0.018, M.SatinBlack, segs=6)
    pb.box(crown, (leg_x * 2.45, 0.032, 0.056), M.SatinBlack, bevel=0.004 if pb.hi else 0.0)
    for s in (-1.0, 1.0):
        pb.cyl(c.front + Vector((s * leg_x, 0, 0)), crown + Vector((s * leg_x, 0, 0)), 0.019, M.SatinBlack, segs=6)
    # Urban swept cruiser-flat e-bike handlebars + integrated LCD e-bike cockpit display + bright front LED lamp!
    pb.tube([(-c.grip.x, c.grip.y, c.grip.z), (-c.grip.x * 0.45, stem_top.y, stem_top.z + 0.02),
             (0, stem_top.y, stem_top.z), (c.grip.x * 0.45, stem_top.y, stem_top.z + 0.02),
             (c.grip.x, c.grip.y, c.grip.z)], 0.013, M.SatinBlack, segs=6 if pb.hi else 5, smooth_path=False)
    for s in (-1.0, 1.0):
        pb.cyl((s * (c.grip.x - 0.11), c.grip.y, c.grip.z + 0.006), (s * (c.grip.x + 0.01), c.grip.y, c.grip.z), 0.018, M.LeatherBrown, segs=6)
    # Center LCD e-bike battery/speed screen + integrated front LED commuter lamp
    pb.box(stem_top + Vector((0, 0.028, 0.022)), (0.068, 0.018, 0.082), M.SatinBlack, rot_deg=(-30, 0, 0), bevel=0.003 if pb.hi else 0.0)
    if pb.mid:
        pb.box(stem_top + Vector((0, 0.036, 0.020)), (0.052, 0.008, 0.062), M.DashGlow, rot_deg=(-30, 0, 0), bevel=0.0)
    pb.cyl(crown + Vector((0, 0.035, 0.045)), crown + Vector((0, 0.035, 0.088)), 0.024, M.SatinBlack, segs=8 if pb.hi else 6)
    pb.cyl(crown + Vector((0, 0.035, 0.084)), crown + Vector((0, 0.035, 0.095)), 0.022, M.Head, segs=8 if pb.hi else 6)
    # Full commuter front mudguard (kept on LOD2 to preserve AABB!)
    tw._fender_arc(pb, c.front, c.radius + 0.024, c.width * 0.85, -42.0, 28.0, M.SatinBlack, steps=8 if pb.hi else 4, drop_lip=0.014)
    return pb


def build_next_electric_frame(lod):
    c = tw.CycleSpec("Electric", 0)
    pb = _crisp_part_builder(lod, pivot=(0.0, 0.0, 0.0))
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)
    pb.add_ao_proxy_cylinder_x(c.rear, c.radius, c.width)
    b = c.crank
    ht_top = c.crown + Vector((0, 0.032, -0.010))
    ht_bot = c.crown - Vector((0, 0.105, -0.024))
    seat_top = Vector((0.0, 0.74, -0.17))
    saddle = Vector((0.0, 0.92, -0.21))

    # Thick Hydroformed E-Bike Downtube Housing Integrated Removable Lithium Battery Pack!
    pb.cyl(ht_bot, ht_top, 0.028, M.Paint, segs=8 if pb.hi else 6)
    pb.cyl(b - Vector((0.052, 0, 0)), b + Vector((0.052, 0, 0)), 0.048, M.DarkMetal, segs=8 if pb.hi else 6)  # mid-drive e-motor housing!
    # Thick rectangular-chamfered battery downtube + dark removable battery cover
    dt_mid = ht_bot.lerp(b, 0.50)
    dt_dir = ht_bot - b
    pb.box(dt_mid, (0.078, 0.088, dt_dir.length * 0.98), M.Paint, rot_deg=(math.degrees(math.atan2(dt_dir.y, dt_dir.z)), 0, 0), bevel=0.010 if pb.hi else 0.0)
    if pb.mid:
        pb.box(dt_mid + Vector((0, 0.032, -0.018)), (0.062, 0.028, dt_dir.length * 0.68), M.SatinBlack, rot_deg=(math.degrees(math.atan2(dt_dir.y, dt_dir.z)), 0, 0), bevel=0.005 if pb.hi else 0.0)
    # Modern low step-through upper tube + seat tube
    pb.cyl(ht_top - Vector((0, 0.035, 0)), seat_top - Vector((0, 0.22, 0)), 0.022, M.Paint, segs=6)
    pb.cyl(b, seat_top, 0.022, M.Paint, segs=6)

    for s in (-1.0, 1.0):
        rear_ax = c.rear + Vector((s * 0.066, 0, 0))
        pb.cyl(b + Vector((s * 0.044, 0, 0)), rear_ax, 0.015, M.Paint, segs=5)
        pb.cyl(seat_top + Vector((s * 0.022, -0.04, 0)), rear_ax, 0.013, M.Paint, segs=5)
        # Integrated rear commuter pannier cargo rack!
        pb.cyl(rear_ax, (s * 0.075, 0.74, c.rear.z - 0.12), 0.009, M.SatinBlack, segs=4)
        pb.cyl((s * 0.075, 0.74, c.rear.z - 0.18), (s * 0.075, 0.74, -0.18), 0.010, M.SatinBlack, segs=4)
    pb.box((0.0, 0.745, c.rear.z - 0.04), (0.16, 0.018, 0.36), M.SatinBlack, bevel=0.003 if pb.hi else 0.0)
    # Integrated rear rack LED tail lamp + full rear mudguard
    pb.box((0.0, 0.74, c.rear.z - 0.22), (0.085, 0.034, 0.026), M.Tail, bevel=0.003)
    tw._fender_arc(pb, c.rear, c.radius + 0.024, c.width * 0.85, -48.0, 38.0, M.SatinBlack, steps=8 if pb.hi else 4, drop_lip=0.014)

    # Comfort stitched brown leather urban saddle + seatpost
    pb.cyl(seat_top, saddle - Vector((0, 0.02, 0)), 0.015, M.SatinBlack, segs=6)
    pb.box(saddle, (0.165, 0.048, 0.25), M.LeatherBrown, bevel=0.012 if pb.hi else 0.0)
    return pb


def main():
    summary = [
        _export_one_fleet("Coach_Coupe", "hero", "veh_coachCoupe_sport", lambda: {
            "Body": [NextCoupeArchitect(l).build_all() for l in range(3)],
            "Aero1": [build_aero_kit("Coupe", l, level=1) for l in range(3)],
            "Aero2": [build_aero_kit("Coupe", l, level=2) for l in range(3)],
        }, ao_dist=1.40),
        _export_one_fleet("Coach_Executive", "hero", "veh_coachExecutive_lux", lambda: {
            "Body": [NextExecutiveArchitect(l).build_all() for l in range(3)],
            "Aero1": [build_aero_kit("Executive", l, level=1) for l in range(3)],
            "Aero2": [build_aero_kit("Executive", l, level=2) for l in range(3)],
        }, ao_dist=1.45),
        _export_one_fleet("Coach_GT", "hero", "veh_coachGT_supercar", lambda: {
            "Body": [NextGtArchitect(l).build_all() for l in range(3)],
            "Aero1": [build_aero_kit("GT", l, level=1) for l in range(3)],
            "Aero2": [build_aero_kit("GT", l, level=2) for l in range(3)],
        }, ao_dist=1.40),
        _export_one_fleet("Moto_Naked", "two_wheeler", "veh_motoNaked_fighter", lambda: {
            "Frame": [build_next_moto_pair("Naked", l)[0] for l in range(3)],
            "Fork": [build_next_moto_pair("Naked", l)[1] for l in range(3)],
            "Luggage": [tw.build_cycle_luggage("Naked", l) for l in range(3)],
        }, ao_dist=1.10),
        _export_one_fleet("Moto_Touring", "two_wheeler", "veh_motoTouring_adv", lambda: {
            "Frame": [build_next_moto_pair("Touring", l)[0] for l in range(3)],
            "Fork": [build_next_moto_pair("Touring", l)[1] for l in range(3)],
            "Luggage": [tw.build_cycle_luggage("Touring", l) for l in range(3)],
        }, ao_dist=1.15),
        _export_one_fleet("Bike_BMX", "two_wheeler", "veh_bikeBMX_stunt", lambda: {
            "Frame": [build_next_bmx_frame(l) for l in range(3)],
            "Fork": [build_next_bmx_fork(l) for l in range(3)],
            "Crank": [build_next_bike_crank("BMX", l) for l in range(3)],
            "Luggage": [tw.build_cycle_luggage("BMX", l) for l in range(3)],
        }, ao_dist=0.90),
        _export_one_fleet("Bike_Electric", "two_wheeler", "veh_bikeElectric_urban", lambda: {
            "Frame": [build_next_electric_frame(l) for l in range(3)],
            "Fork": [build_next_electric_fork(l) for l in range(3)],
            "Crank": [build_next_bike_crank("Electric", l) for l in range(3)],
            "Luggage": [tw.build_cycle_luggage("Electric", l) for l in range(3)],
        }, ao_dist=0.95),
    ]
    print("[NEXT PKG1 LAND FLEET COMPLETE]", json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
