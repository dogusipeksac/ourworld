"""GRIDROAM Night Package 1 — 4 Untouched Core Fleet Vehicles (3 LODs each, Coachwork PBR):
  1. Coach_Patrol.fbx  (Istanbul Police Cruiser — push-bar, StrobeRed/StrobeBlue LED lightbar, A-pillar spotlights, antennas)
  2. Coach_Compact.fbx (Contemporary Euro 5-Door Urban Hatchback — honeycomb grille, rear roof wing, diffuser)
  3. Moto_Cruiser.fbx  (Heritage V-Twin Chrome & Leather Cruiser — valanced fenders, teardrop tank, twin shotgun pipes)
  4. Bike_Road.fbx     (Carbon Aero Road Racer — wrapped drop bars with STI hoods, exact CrankRadius=0.15m 2x drivetrain)

Preserves 100% of existing Chassis.Of(...) / CycleSpec(...) pivots, WheelCollider envelopes,
Aero1/Aero2/Luggage attachments, StrobeRed/StrobeBlue police siren meshes, and BicycleController crank contract.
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
from build_pilot_coach_classic import bake_fleet_groups_to_collection, _assign_studio_pbr_preview_materials
from build_pilot_twowheelers import _crisp_part_builder, _assign_preview_mats, build_upgraded_moto_wheel, build_upgraded_bike_wheel
import asset_qa
import export_fbx


def _apply_crisp_bevel_guard(arch, lod):
    orig = arch.pb.add_bmesh

    def _wrapped(bm, mat, smooth=True, auto_angle=42.0, bevel=0.0, bevel_segs=1,
                 subsurf=0, weighted_normals=False, mirror_x=False, recalc_normals=True):
        segs = 1 if bevel > 0.0 else bevel_segs
        if lod >= 1 and bevel < 0.014:
            bevel = 0.0
        return orig(bm, mat, smooth=smooth, auto_angle=auto_angle, bevel=bevel,
                    bevel_segs=segs, subsurf=subsurf, weighted_normals=weighted_normals,
                    mirror_x=mirror_x, recalc_normals=recalc_normals)

    arch.pb.add_bmesh = _wrapped


# ==============================================================================
# 1. COACH_PATROL (Istanbul Police Interceptor Sedan)
# ==============================================================================
class NightPatrolArchitect(CarArchitect):
    def __init__(self, lod):
        super().__init__("Patrol", lod)
        _apply_crisp_bevel_guard(self, lod)

    def _build_underbody_and_wheel_wells(self):
        pb = self.pb
        pb.box((0.0, self.floor_y + 0.04, 0.0), (self.hw * 1.48, 0.08, self.c["L"] * 0.90), M.DeepWell, bevel=0.0)
        arch_n = 14 if pb.hi else (9 if pb.mid else 6)
        for side in (-1.0, 1.0):
            for ax in (self.axle_r, self.axle_f):
                outer_ring, inner_ring = [], []
                inner_x = side * max(0.32, self.track - self.tyre * 0.72)
                for i in range(arch_n + 1):
                    ang = math.pi * i / float(arch_n)
                    z = ax - math.cos(ang) * self.r_arch
                    y = self.r + math.sin(ang) * self.r_arch
                    p_lip = self.side_point(side, z, 0.0)
                    outer_ring.append(Vector((p_lip.x, max(self.floor_y, y - 0.004), z)))
                    inner_ring.append(Vector((inner_x, max(self.floor_y, y - 0.015), z)))
                pb.loft([outer_ring, inner_ring], M.DeepWell, auto_angle=50.0, outward_hint=(0.0, -1.0, 0.0))
                pb.box((inner_x, self.r + self.r_arch * 0.34, ax), (0.03, self.r_arch * 1.38, self.r_arch * 2.04), M.DeepWell, bevel=0.0)
                if pb.mid:
                    pb.cyl((side * 0.44, self.r - 0.04, ax), (side * self.track, self.r - 0.01, ax), 0.022, M.Gunmetal, segs=6)

    def _build_front_face(self):
        pb = self.pb
        z_nose = self.hl + 0.028
        y_top = self.belt_y(self.hl)
        gw, gh = self.hw * 0.94, 0.25
        gy, gz = y_top - gh * 0.5 - 0.045, z_nose + 0.010

        # Sculpted interceptor grille + chrome surround + horizontal slats
        pb.box((0.0, gy, gz - 0.010), (gw + 0.05, gh + 0.04, 0.05), M.Chrome, bevel=0.012)
        pb.box((0.0, gy, gz + 0.004), (gw, gh, 0.04), M.DeepWell, bevel=0.006)
        if pb.mid:
            for k_i in (-1, 0, 1):
                pb.box((0.0, gy + k_i * 0.058, gz + 0.018), (gw * 0.94, 0.016, 0.016), M.Gunmetal, bevel=0.003)
            pb.box((0.0, gy, gz + 0.024), (0.12, 0.075, 0.020), M.Chrome, bevel=0.005)

        # Lower front splitter & fog intakes
        by = self.floor_y + 0.14
        pb.box((0.0, by, z_nose + 0.028), (self.hw * 1.88, 0.17, 0.12), M.SatinBlack, bevel=0.016 if pb.mid else 0.0)
        pb.box((0.0, by, z_nose + 0.088), (0.50, 0.105, 0.016), M.PlateWhite, bevel=0.003)
        pb.box((-0.215, by, z_nose + 0.094), (0.055, 0.100, 0.008), M.PlateBlue, bevel=0.0)

        # Heavy-Duty Matte-Black Steel Police Push-Bumper / Ram Bar (uprights kept on LOD2 to preserve AABB!)
        for s in (-1.0, 1.0):
            pb.box((s * 0.36, by + 0.14, z_nose + 0.115), (0.058, 0.44, 0.115), M.SatinBlack, bevel=0.008 if pb.mid else 0.0)
        if pb.mid:
            for s in (-1.0, 1.0):
                pb.box((s * 0.36, by + 0.14, z_nose + 0.172), (0.046, 0.36, 0.022), M.Rubber, bevel=0.004)
            pb.cyl((-0.38, by + 0.30, z_nose + 0.135), (0.38, by + 0.30, z_nose + 0.135), 0.024, M.SatinBlack, segs=8)
            pb.cyl((-0.38, by + 0.04, z_nose + 0.135), (0.38, by + 0.04, z_nose + 0.135), 0.024, M.SatinBlack, segs=8)
            # Grille-mounted red/blue pursuit strobe LEDs!
            pb.box((-0.18, gy + 0.01, z_nose + 0.145), (0.11, 0.036, 0.024), M.StrobeRed, bevel=0.003)
            pb.box(( 0.18, gy + 0.01, z_nose + 0.145), (0.11, 0.036, 0.024), M.StrobeBlue, bevel=0.003)

        # Multi-projector LED pursuit headlights
        for s in (-1.0, 1.0):
            hx = s * (self.hw * 0.72)
            hy = y_top - 0.075
            pb.box((hx, hy, z_nose - 0.006), (0.38, 0.155, 0.11), M.SatinBlack, rot_deg=(0, -14 * s, 0), bevel=0.012 if pb.mid else 0.0)
            pb.box((hx, hy, z_nose + 0.020), (0.34, 0.125, 0.068), M.Head, rot_deg=(0, -14 * s, 0), bevel=0.008 if pb.mid else 0.0)
            if pb.mid:
                for p_off in (-0.068, 0.068):
                    pb.cyl((hx + p_off, hy, z_nose + 0.028), (hx + p_off, hy, z_nose + 0.056), 0.032, M.Chrome, segs=8)

    def _build_rear_face(self):
        # Keep Coach_Patrol strictly <= 7 draw calls (Paint, Glass, Trim, Head, Tail, Red, Blue)
        # by using M.Head (cool white) for rear backup lenses instead of an 8th Reverse slot.
        pb = self.pb
        z_tail = -self.hl - 0.024
        y_belt = self.belt_y(-self.hl)
        for s in (-1.0, 1.0):
            tx = s * (self.hw * 0.68)
            ty = y_belt - 0.08
            pb.box((tx, ty, z_tail + 0.008), (0.44, 0.14, 0.09), M.SatinBlack, bevel=0.012 if pb.mid else 0.0)
            pb.box((tx, ty + 0.015, z_tail - 0.020), (0.38, 0.082, 0.045), M.Tail, bevel=0.006 if pb.mid else 0.0)
            pb.box((tx - s * 0.06, ty - 0.038, z_tail - 0.022), (0.14, 0.032, 0.036), M.Head, bevel=0.004 if pb.mid else 0.0)
        by = self.floor_y + 0.15
        pb.box((0.0, by, z_tail - 0.032), (self.hw * 1.88, 0.17, 0.12), M.SatinBlack, bevel=0.016 if pb.mid else 0.0)
        pb.box((0.0, by + 0.16, z_tail - 0.014), (0.50, 0.105, 0.016), M.PlateWhite, bevel=0.003)
        pb.box((-0.215, by + 0.16, z_tail - 0.018), (0.055, 0.100, 0.008), M.PlateBlue, bevel=0.000)
        if pb.mid:
            for s in (-1.0, 1.0):
                pb.cyl((s * 0.56, self.floor_y + 0.08, z_tail + 0.06), (s * 0.56, self.floor_y + 0.08, z_tail - 0.07), 0.038, M.Chrome, segs=8)

    def _build_style_signatures(self):
        pb = self.pb
        # Aerodynamic Low-Profile Roof Police LED Lightbar (keeps exact M.StrobeRed / M.StrobeBlue for VehicleRig siren logic!)
        rp = self.roof_point(0.0, 0.54)
        ly = rp.y + 0.065
        lz = rp.z
        # Anodized aluminum mounting feet + center speaker/controller pod
        pb.box((0.0, ly - 0.028, lz), (1.16, 0.030, 0.20), M.SatinBlack, bevel=0.006 if pb.mid else 0.0)
        pb.box((0.0, ly + 0.018, lz), (0.24, 0.075, 0.22), M.Alloy, bevel=0.010 if pb.mid else 0.0)
        # Left RED & Right BLUE strobe LED domes (preserved across LOD0/1/2!)
        pb.box((-0.38, ly + 0.020, lz), (0.48, 0.078, 0.21), M.StrobeRed, bevel=0.012 if pb.mid else 0.0)
        pb.box(( 0.38, ly + 0.020, lz), (0.48, 0.078, 0.21), M.StrobeBlue, bevel=0.012 if pb.mid else 0.0)
        if not pb.mid:
            # Keep mirror width silhouette on LOD2 so AABB width matches LOD0 within < 2%
            for s in (-1.0, 1.0):
                pb.box((s * (self.hw + 0.14), self.belt_y(self.c["front"] - 0.24) + 0.06, self.c["front"] - 0.24),
                       (0.10, 0.07, 0.07), M.SatinBlack, bevel=0.0)

        if pb.mid:
            # Dual A-pillar tactical police spotlights + rear trunk VHF whip antennas + subtle trunk lip spoiler
            for s in (-1.0, 1.0):
                sp = self.deck_point(s * 0.90, self.c["front"] - 0.08) + Vector((s * 0.055, 0.12, 0.0))
                pb.cyl(sp - Vector((0, 0, 0.055)), sp + Vector((0, 0, 0.025)), 0.048, M.SatinBlack, r1=0.058, segs=8)
                pb.cyl(sp + Vector((0, 0, 0.022)), sp + Vector((0, 0, 0.036)), 0.052, M.Head, segs=8)
                # Twin rear trunk comms antennas (kept compact <= roof lightbar height so LOD2 AABB never drifts!)
                ant_b = Vector((s * 0.42, self.belt_y(-self.hl + 0.28) + 0.02, -self.hl + 0.28))
                pb.cyl(ant_b, ant_b + Vector((0, 0.34, -0.04)), 0.005, M.SatinBlack, segs=4)
            # Crisp trunk deck pursuit lip spoiler
            pb.box((0.0, self.belt_y(-self.hl + 0.06) + 0.03, -self.hl + 0.06), (self.hw * 1.56, 0.038, 0.11), M.SatinBlack, bevel=0.006)


# ==============================================================================
# 2. COACH_COMPACT (Modern Euro 5-Door Urban Hatchback)
# ==============================================================================
class NightCompactArchitect(CarArchitect):
    def __init__(self, lod):
        super().__init__("Compact", lod)
        _apply_crisp_bevel_guard(self, lod)

    def _build_underbody_and_wheel_wells(self):
        pb = self.pb
        pb.box((0.0, self.floor_y + 0.04, 0.0), (self.hw * 1.46, 0.08, self.c["L"] * 0.88), M.DeepWell, bevel=0.0)
        arch_n = 14 if pb.hi else (9 if pb.mid else 6)
        for side in (-1.0, 1.0):
            for ax in (self.axle_r, self.axle_f):
                outer_ring, inner_ring = [], []
                inner_x = side * max(0.32, self.track - self.tyre * 0.72)
                for i in range(arch_n + 1):
                    ang = math.pi * i / float(arch_n)
                    z = ax - math.cos(ang) * self.r_arch
                    y = self.r + math.sin(ang) * self.r_arch
                    p_lip = self.side_point(side, z, 0.0)
                    outer_ring.append(Vector((p_lip.x, max(self.floor_y, y - 0.004), z)))
                    inner_ring.append(Vector((inner_x, max(self.floor_y, y - 0.015), z)))
                pb.loft([outer_ring, inner_ring], M.DeepWell, auto_angle=50.0, outward_hint=(0.0, -1.0, 0.0))
                pb.box((inner_x, self.r + self.r_arch * 0.34, ax), (0.03, self.r_arch * 1.38, self.r_arch * 2.04), M.DeepWell, bevel=0.0)

    def _build_front_face(self):
        pb = self.pb
        z_nose = self.hl + 0.025
        y_top = self.belt_y(self.hl)
        # Wide modern Euro hatchback upper slot grille + large lower sport honeycomb air dam
        gw, gh = self.hw * 0.88, 0.14
        gy, gz = y_top - 0.10, z_nose + 0.012
        pb.box((0.0, gy, gz - 0.008), (gw + 0.04, gh + 0.03, 0.045), M.SatinBlack, bevel=0.010)
        pb.box((0.0, gy, gz + 0.008), (gw * 0.94, 0.022, 0.016), M.Chrome, bevel=0.003)
        pb.box((0.0, gy, gz + 0.018), (0.11, 0.085, 0.020), M.Chrome, bevel=0.006)

        by = self.floor_y + 0.145
        pb.box((0.0, by, z_nose + 0.026), (self.hw * 1.84, 0.17, 0.115), M.SatinBlack, bevel=0.016 if pb.mid else 0.0)
        pb.box((0.0, by, z_nose + 0.072), (self.hw * 1.24, 0.11, 0.040), M.DeepWell, bevel=0.006 if pb.mid else 0.0)
        pb.box((0.0, by + 0.03, z_nose + 0.088), (0.48, 0.105, 0.016), M.PlateWhite, bevel=0.003)
        pb.box((-0.205, by + 0.03, z_nose + 0.094), (0.052, 0.100, 0.008), M.PlateBlue, bevel=0.0)

        # Sharp swept-back LED hatchback headlamps + corner fog pods
        for s in (-1.0, 1.0):
            hx = s * (self.hw * 0.69)
            hy = y_top - 0.072
            pb.box((hx, hy, z_nose - 0.008), (0.36, 0.145, 0.11), M.SatinBlack, rot_deg=(0, -18 * s, 5 * s), bevel=0.012 if pb.mid else 0.0)
            pb.box((hx, hy, z_nose + 0.018), (0.32, 0.115, 0.068), M.Head, rot_deg=(0, -18 * s, 5 * s), bevel=0.008 if pb.mid else 0.0)
            if pb.mid:
                pb.cyl((hx + s * 0.04, hy, z_nose + 0.026), (hx + s * 0.04, hy, z_nose + 0.052), 0.030, M.Chrome, segs=8)
                pb.box((s * self.hw * 0.76, by, z_nose + 0.066), (0.16, 0.075, 0.036), M.DeepWell, bevel=0.006)
                pb.cyl((s * self.hw * 0.76, by, z_nose + 0.068), (s * self.hw * 0.76, by, z_nose + 0.090), 0.028, M.Head, segs=6)

    def _build_rear_face(self):
        # Keep Coach_Patrol strictly <= 7 draw calls (Paint, Glass, Trim, Head, Tail, Red, Blue)
        # by using M.Head (cool white) for rear backup lenses instead of an 8th Reverse slot.
        pb = self.pb
        z_tail = -self.hl - 0.024
        y_belt = self.belt_y(-self.hl)
        for s in (-1.0, 1.0):
            tx = s * (self.hw * 0.68)
            ty = y_belt - 0.08
            pb.box((tx, ty, z_tail + 0.008), (0.44, 0.14, 0.09), M.SatinBlack, bevel=0.012 if pb.mid else 0.0)
            pb.box((tx, ty + 0.015, z_tail - 0.020), (0.38, 0.082, 0.045), M.Tail, bevel=0.006 if pb.mid else 0.0)
            pb.box((tx - s * 0.06, ty - 0.038, z_tail - 0.022), (0.14, 0.032, 0.036), M.Head, bevel=0.004 if pb.mid else 0.0)
        by = self.floor_y + 0.15
        pb.box((0.0, by, z_tail - 0.032), (self.hw * 1.88, 0.17, 0.12), M.SatinBlack, bevel=0.016 if pb.mid else 0.0)
        pb.box((0.0, by + 0.16, z_tail - 0.014), (0.50, 0.105, 0.016), M.PlateWhite, bevel=0.003)
        pb.box((-0.215, by + 0.16, z_tail - 0.018), (0.055, 0.100, 0.008), M.PlateBlue, bevel=0.000)
        if pb.mid:
            for s in (-1.0, 1.0):
                pb.cyl((s * 0.56, self.floor_y + 0.08, z_tail + 0.06), (s * 0.56, self.floor_y + 0.08, z_tail - 0.07), 0.038, M.Chrome, segs=8)

    def _build_style_signatures(self):
        pb = self.pb
        # Sculpted Rear Hatchback Roof Wing Spoiler + High-Mount 3rd LED Brake Light
        rp = self.roof_point(0.0, 0.0)
        pb.box(rp + Vector((0.0, -0.006, -0.095)), (self.hw * 1.46, 0.044, 0.21), M.Paint, rot_deg=(-8, 0, 0), bevel=0.008 if pb.mid else 0.0)
        pb.box(rp + Vector((0.0, -0.014, -0.195)), (0.32, 0.018, 0.018), M.Tail, bevel=0.002)
        if not pb.mid:
            for s in (-1.0, 1.0):
                pb.box((s * (self.hw + 0.14), self.belt_y(self.c["front"] - 0.24) + 0.06, self.c["front"] - 0.24),
                       (0.10, 0.07, 0.07), M.SatinBlack, bevel=0.0)
        if pb.mid:
            # Shark-fin roof antenna + black lower rocker sill skirts + twin chrome rear exhaust tips + rear diffuser
            p_ant = self.roof_point(0.0, 0.18)
            pb.box(p_ant + Vector((0.0, 0.032, 0.0)), (0.026, 0.064, 0.14), M.SatinBlack, rot_deg=(-22, 0, 0), bevel=0.005)
            z_mid = (self.axle_r + self.axle_f) * 0.5
            span_mid = (self.axle_f - self.axle_r) - 2.0 * self.r_arch - 0.06
            for s in (-1.0, 1.0):
                px = self.side_point(s, z_mid, 0.08).x + s * 0.010
                pb.box((px, self.floor_y + 0.06, z_mid), (0.032, 0.082, span_mid), M.SatinBlack, bevel=0.005)
            # Rear sport diffuser valance + dual chrome tailpipes
            pb.box((0.0, self.floor_y + 0.12, -self.hl - 0.030), (self.hw * 1.50, 0.14, 0.08), M.SatinBlack, bevel=0.010)
            for s in (-1.0, 1.0):
                pb.cyl((s * 0.44, self.floor_y + 0.09, -self.hl + 0.04), (s * 0.44, self.floor_y + 0.09, -self.hl - 0.075), 0.036, M.Chrome, segs=8)


# ==============================================================================
# 3. MOTO_CRUISER (Heritage V-Twin Chrome & Stitched Leather Cruiser)
# ==============================================================================
def build_night_cruiser_fork(lod):
    c = tw.CycleSpec("Cruiser", 0)
    pb = _crisp_part_builder(lod, pivot=c.front)
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)

    leg_x = 0.106
    upper_y = c.crown
    lower_clamp = c.crown - Vector((0.0, 0.140, -0.048))
    f_segs = 10 if pb.hi else (6 if pb.mid else 5)

    # Polished chrome triple trees + steerer
    pb.box(upper_y, (leg_x * 2.40, 0.028, 0.092), M.Chrome, rot_deg=(-24, 0, 0), bevel=0.006 if pb.hi else 0.0)
    pb.box(lower_clamp, (leg_x * 2.45, 0.038, 0.098), M.Chrome, rot_deg=(-24, 0, 0), bevel=0.006 if pb.hi else 0.0)
    pb.cyl(lower_clamp - Vector((0, 0.02, 0)), upper_y + Vector((0, 0.03, 0)), 0.022, M.Chrome, segs=6)

    # Classic chrome fork legs + upper beer-can shrouds + single front disc caliper
    for s in (-1.0, 1.0):
        ax_p = c.front + Vector((s * leg_x, 0.0, 0.0))
        top_p = upper_y + Vector((s * leg_x, 0.018, 0.0))
        split_p = ax_p.lerp(top_p, 0.50)
        pb.cyl(ax_p, split_p, 0.030, M.Chrome, segs=f_segs)
        pb.cyl(split_p, top_p, 0.036, M.Chrome, r1=0.032, segs=f_segs)
    pb.cyl(c.front - Vector((leg_x + 0.016, 0, 0)), c.front + Vector((leg_x + 0.016, 0, 0)), 0.015, M.Chrome, segs=6)
    if pb.mid:
        pb.box(c.front + Vector((-0.064, 0.070, -0.100)), (0.040, 0.096, 0.056), M.Gunmetal, rot_deg=(-28, 0, 0), bevel=0.006 if pb.hi else 0.0)

    # Deep valanced classic cruiser front fender (kept across all LODs for AABB!)
    tw._fender_arc(pb, c.front, c.radius + 0.026, c.width * 0.62, -60.0, 42.0, M.Paint, steps=10 if pb.hi else (6 if pb.mid else 4), drop_lip=0.048)

    # Wide swept chrome cruiser handlebars, risers, grips, levers & round chrome mirrors
    stem_top = upper_y + Vector((0.0, 0.038, -0.012))
    for s in (-1.0, 1.0):
        g = Vector((s * c.grip.x, c.grip.y, c.grip.z))
        riser = stem_top + Vector((s * 0.055, 0.055, -0.015))
        pb.tube([stem_top, riser, Vector((s * c.grip.x * 0.56, g.y - 0.010, lerp(riser.z, g.z, 0.55))), g],
                0.015, M.Chrome, segs=6 if pb.hi else 5, smooth_path=False)
        g_in = g - Vector((s * 0.062, -0.006, -0.014))
        g_out = g + Vector((s * 0.062, -0.006, -0.014))
        pb.cyl(g_in, g_out, 0.020, M.LeatherBrown, segs=8 if pb.hi else 5)
        if pb.mid:
            pb.cyl(g_out, g_out + Vector((s * 0.018, 0, 0)), 0.019, M.Chrome, segs=6)
            mir_p = g + Vector((s * 0.045, 0.145, 0.03))
            pb.cyl(g_in + Vector((0, 0.01, 0.01)), mir_p, 0.0065, M.Chrome, segs=4)
            pb.cyl(mir_p - Vector((0, 0, 0.016)), mir_p + Vector((0, 0, 0.018)), 0.054, M.Chrome, segs=8 if pb.hi else 6)

    # Classic deep parabolic chrome headlamp bucket + warm jewel LED lens + twin chrome passing lamps
    lp = lower_clamp.lerp(upper_y, 0.58) + Vector((0.0, 0.012, 0.095))
    pb.cyl(lp - Vector((0, 0, 0.088)), lp + Vector((0, 0, 0.024)), 0.044, M.Chrome, r1=0.076, segs=12 if pb.hi else 8)
    pb.cyl(lp + Vector((0, 0, 0.018)), lp + Vector((0, 0, 0.038)), 0.088, M.Head, r1=0.078, segs=12 if pb.hi else 8)
    if pb.mid:
        for s in (-1.0, 1.0):
            pl = lp + Vector((s * 0.155, -0.020, -0.012))
            pb.cyl(pl - Vector((0, 0, 0.048)), pl + Vector((0, 0, 0.015)), 0.028, M.Chrome, r1=0.042, segs=8)
            pb.cyl(pl + Vector((0, 0, 0.012)), pl + Vector((0, 0, 0.024)), 0.044, M.Head, segs=8)

    return pb


def build_night_cruiser_frame(lod):
    c = tw.CycleSpec("Cruiser", 0)
    pb = _crisp_part_builder(lod, pivot=(0.0, 0.0, 0.0))
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)
    pb.add_ao_proxy_cylinder_x(c.rear, c.radius, c.width)

    head_top = c.crown - Vector((0.0, 0.040, 0.035))
    head_bot = c.crown - Vector((0.0, 0.175, 0.005))
    piv = Vector((0.0, 0.36, -0.26))

    # Double-cradle classic tubular steel frame + chrome highway crash bars
    pb.cyl(head_bot, head_top, 0.034, M.SatinBlack, segs=6)
    pb.cyl(head_top, Vector((0.0, 0.68, -0.22)), 0.026, M.SatinBlack, segs=6)
    for s in (-1.0, 1.0):
        pb.tube([
            head_bot + Vector((s * 0.03, 0, 0)),
            Vector((s * 0.125, 0.25, 0.36)),
            Vector((s * 0.130, 0.22, -0.24)),
            piv + Vector((s * 0.120, 0, 0)),
        ], 0.018, M.SatinBlack, segs=5, smooth_path=False)
        # Rear swingarm & twin chrome cruiser coil-over shocks!
        pb.cyl(piv + Vector((s * 0.118, 0, 0)), c.rear + Vector((s * 0.125, 0, 0)), 0.022, M.SatinBlack, segs=5)
        pb.cyl(c.rear + Vector((s * 0.132, 0.06, 0.04)), Vector((s * 0.125, 0.64, -0.44)), 0.026, M.Chrome, segs=8 if pb.hi else 5)
        if pb.mid:
            # Chrome highway engine guard hoop & forward-control floorboards
            pb.tube([Vector((s * 0.12, 0.26, 0.34)), Vector((s * 0.32, 0.30, 0.30)), Vector((s * 0.31, 0.56, 0.34)), Vector((s * 0.08, 0.62, 0.36))],
                    0.015, M.Chrome, segs=6, smooth_path=False)
            pb.box((s * 0.24, 0.28, 0.22), (0.095, 0.022, 0.22), M.Chrome, bevel=0.004 if pb.hi else 0.0)

    # Iconic Air-Cooled 45-Degree V-Twin Engine + Finned Cylinders + Chrome Rocker Covers + Teardrop Air Cleaner!
    pb.box((0.0, 0.35, 0.02), (0.26, 0.21, 0.36), M.Gunmetal, bevel=0.014 if pb.hi else 0.0)
    # Front & Rear V-Twin angled cylinders
    pb.cyl((0.0, 0.42, 0.06), (0.0, 0.72, 0.20), 0.082, M.SatinBlack, r1=0.088, segs=10 if pb.hi else 6)
    pb.cyl((0.0, 0.42, -0.02), (0.0, 0.72, -0.16), 0.082, M.SatinBlack, r1=0.088, segs=10 if pb.hi else 6)
    pb.box((0.0, 0.73, 0.205), (0.175, 0.056, 0.165), M.Chrome, rot_deg=(24, 0, 0), bevel=0.010 if pb.hi else 0.0)
    pb.box((0.0, 0.73, -0.165), (0.175, 0.056, 0.165), M.Chrome, rot_deg=(-24, 0, 0), bevel=0.010 if pb.hi else 0.0)
    if pb.mid:
        # Teardrop chrome air cleaner (+X right side) & primary belt cover (-X left side)
        pb.cyl((0.125, 0.56, 0.02), (0.195, 0.56, 0.02), 0.082, M.Chrome, r1=0.072, segs=10 if pb.hi else 6)
        pb.box((-0.145, 0.36, -0.06), (0.065, 0.165, 0.44), M.Chrome, bevel=0.016 if pb.hi else 0.0)
        # Dual staggered chrome shotgun exhaust pipes running cleanly along +X right side!
        pb.tube([Vector((0.06, 0.62, 0.22)), Vector((0.20, 0.50, 0.22)), Vector((0.21, 0.24, 0.06)), Vector((0.21, 0.24, -0.84))],
                0.026, M.Chrome, segs=8 if pb.hi else 5, smooth_path=False)
        pb.tube([Vector((0.06, 0.60, -0.14)), Vector((0.20, 0.44, -0.18)), Vector((0.21, 0.34, -0.34)), Vector((0.21, 0.34, -0.88))],
                0.026, M.Chrome, segs=8 if pb.hi else 5, smooth_path=False)

    # Sculpted Teardrop Fuel Tank + Stitched Brown Leather Solo Saddle + Deep Valanced Rear Fender & Tombstone LED Tail!
    tw._sculpted_moto_tank(pb, c)
    tw._sculpted_moto_saddle_and_tail(pb, c)

    # Rear axle & belt pulley
    pb.cyl(c.rear - Vector((0.14, 0, 0)), c.rear + Vector((0.14, 0, 0)), 0.015, M.Chrome, segs=6)
    return pb


# ==============================================================================
# 4. BIKE_ROAD (Carbon Aero Road Bicycle — Exact CrankRadius = 0.15 m Contract!)
# ==============================================================================
def build_night_road_fork(lod):
    c = tw.CycleSpec("Road", 0)
    pb = _crisp_part_builder(lod, pivot=c.front)
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)

    leg_x = 0.048
    crown = c.crown - Vector((0.0, 0.125, -0.028))
    stem_top = c.crown + Vector((0.0, 0.045, -0.010))
    stem_fwd = Vector((0.0, c.grip.y + 0.018, c.grip.z + 0.068))
    f_segs = 8 if pb.hi else 5

    # Bladed carbon aero fork legs + crown + integrated stem
    pb.cyl(crown, stem_top, 0.015, M.Carbon, segs=f_segs)
    pb.box(crown, (leg_x * 2.35, 0.028, 0.052), M.Paint, bevel=0.004 if pb.hi else 0.0)
    for s in (-1.0, 1.0):
        pb.cyl(c.front + Vector((s * leg_x, 0, 0)), crown + Vector((s * leg_x, 0, 0)), 0.014, M.Paint, r1=0.019, segs=f_segs)
    pb.cyl(stem_top, stem_fwd, 0.017, M.Carbon, segs=6)

    # Authentic Road Drop Handlebars (flat aero top -> forward reach -> curved lower drops + STI brake/shift hoods!)
    for s in (-1.0, 1.0):
        top_out = Vector((s * c.grip.x, stem_fwd.y, stem_fwd.z))
        hood = Vector((s * c.grip.x, stem_fwd.y + 0.010, stem_fwd.z + 0.088))
        drop_bot = Vector((s * c.grip.x, stem_fwd.y - 0.115, stem_fwd.z + 0.062))
        drop_end = Vector((s * c.grip.x, stem_fwd.y - 0.125, stem_fwd.z - 0.055))
        pb.tube([stem_fwd, top_out, hood, drop_bot, drop_end], 0.013, M.SatinBlack, segs=6 if pb.hi else 5, smooth_path=False)
        if pb.mid:
            # Ergonomic rubber STI brake/shift hoods + curved brake lever blades
            pb.box(hood + Vector((0, 0.036, 0.008)), (0.034, 0.082, 0.044), M.Rubber, rot_deg=(18, 0, 0), bevel=0.005 if pb.hi else 0.0)
            pb.cyl(hood + Vector((0, 0.025, 0.024)), drop_bot + Vector((0, 0.030, 0.024)), 0.006, M.Alloy, segs=4)

    # Compact aero front LED light + front caliper brake under fork crown
    pb.box(stem_fwd + Vector((0, -0.024, 0.036)), (0.044, 0.026, 0.054), M.SatinBlack, bevel=0.004 if pb.hi else 0.0)
    pb.cyl(stem_fwd + Vector((0, -0.024, 0.058)), stem_fwd + Vector((0, -0.024, 0.068)), 0.011, M.Head, segs=6)
    pb.cyl(c.front - Vector((leg_x + 0.010, 0, 0)), c.front + Vector((leg_x + 0.010, 0, 0)), 0.009, M.Alloy, segs=5)
    return pb


def build_night_road_crank(lod):
    c = tw.CycleSpec("Road", 0)
    pb = _crisp_part_builder(lod, pivot=c.crank)
    b = c.crank
    crank_len = 0.150  # Exact match to BicycleController.CrankRadius = 0.15f!
    ring_r = 0.102     # 52T Road Aero Chainring!

    pb.cyl(b - Vector((0.072, 0, 0)), b + Vector((0.078, 0, 0)), 0.015, M.DarkMetal, segs=8 if pb.hi else 6)
    ring_x = b.x + 0.058
    if pb.mid:
        pb.lathe_x((0.0, b.y, b.z), [
            (ring_r * 0.68, ring_x - 0.003), (ring_r, ring_x - 0.003),
            (ring_r, ring_x + 0.003), (ring_r * 0.68, ring_x + 0.003),
        ], M.SatinBlack, segs=20 if pb.hi else 12, auto_angle=35.0)
        for j in range(4):
            a = math.pi * 0.25 + 2.0 * math.pi * j / 4.0
            pb.cyl((ring_x, b.y + math.cos(a) * 0.018, b.z + math.sin(a) * 0.018),
                   (ring_x, b.y + math.cos(a) * (ring_r * 0.74), b.z + math.sin(a) * (ring_r * 0.74)),
                   0.011, M.Gunmetal, segs=4)
    else:
        pb.cyl((ring_x - 0.003, b.y, b.z), (ring_x + 0.003, b.y, b.z), ring_r, M.SatinBlack, segs=8)

    for s in (-1.0, 1.0):
        ax_end = b + Vector((s * 0.076, 0.0, 0.0))
        ped_in = b + Vector((s * 0.088, 0.0, s * crank_len))
        ped_out = b + Vector((s * 0.175, 0.0, s * crank_len))
        pb.box((ax_end + ped_in) * 0.5, (0.012, 0.028, crank_len + 0.022), M.Carbon, bevel=0.002 if pb.hi else 0.0)
        pb.cyl(ped_in, ped_out, 0.006, M.Steel, segs=5)
        # Slim clipless road pedals centered near X = +-0.155, Z = +-0.15
        pb.box(b + Vector((s * 0.150, 0.0, s * crank_len)), (0.068, 0.014, 0.082), M.SatinBlack, bevel=0.002 if pb.hi else 0.0)
    return pb


def build_night_road_frame(lod):
    c = tw.CycleSpec("Road", 0)
    pb = _crisp_part_builder(lod, pivot=(0.0, 0.0, 0.0))
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)
    pb.add_ao_proxy_cylinder_x(c.rear, c.radius, c.width)

    b = c.crank
    ht_top = c.crown + Vector((0.0, 0.028, -0.010))
    ht_bot = c.crown - Vector((0.0, 0.115, -0.026))
    seat_top = Vector((0.0, 0.790, -0.175))
    saddle = Vector((0.0, 0.960, -0.215))
    fr_segs = 8 if pb.hi else 5

    # Classic Aero Carbon Road Diamond Main Triangle + Dropped Seatstays (modern Pinarello/Tarmac look!)
    pb.cyl(ht_bot, ht_top, 0.022, M.Paint, segs=fr_segs)
    pb.cyl(b - Vector((0.042, 0, 0)), b + Vector((0.042, 0, 0)), 0.025, M.Paint, segs=fr_segs)
    pb.cyl(ht_bot, b, 0.025, M.Paint, r1=0.026, segs=fr_segs)
    pb.cyl(ht_top - Vector((0, 0.012, 0.004)), seat_top - Vector((0, 0.015, 0)), 0.019, M.Paint, segs=fr_segs)
    pb.cyl(b, seat_top, 0.020, M.Paint, segs=fr_segs)

    drop_x = 0.058
    stay_join = seat_top - Vector((0.0, 0.115, -0.022))  # modern aero dropped seatstays!
    for s in (-1.0, 1.0):
        rear_ax = c.rear + Vector((s * drop_x, 0, 0))
        pb.cyl(b + Vector((s * 0.036, 0, 0)), rear_ax, 0.013, M.Paint, r1=0.010, segs=5)
        pb.cyl(stay_join + Vector((s * 0.016, 0, 0)), rear_ax, 0.010, M.Paint, r1=0.0085, segs=5)

    # Aero carbon seatpost + razor-slim racing saddle + compact red aero LED tail lamp
    pb.cyl(seat_top, saddle - Vector((0, 0.018, 0)), 0.014, M.Carbon, segs=6)
    pb.box(saddle + Vector((0, 0, -0.020)), (0.132, 0.026, 0.145), M.LeatherBlack, bevel=0.006 if pb.hi else 0.0)
    pb.box(saddle + Vector((0, 0.002, 0.072)), (0.052, 0.022, 0.115), M.LeatherBlack, bevel=0.005 if pb.hi else 0.0)
    pb.box(saddle + Vector((0.0, -0.045, -0.068)), (0.026, 0.048, 0.022), M.Tail, bevel=0.002)

    if pb.mid:
        # Compact 11-speed road cassette, short-cage derailleur, chain & hydration bottle
        cas_x, cas_r = 0.044, 0.058
        pb.cyl((cas_x - 0.014, c.rear.y, c.rear.z), (cas_x + 0.004, c.rear.y, c.rear.z), cas_r, M.Alloy, r1=0.024, segs=12 if pb.hi else 8)
        jock = Vector((cas_x + 0.006, c.rear.y - cas_r - 0.034, c.rear.z + 0.010))
        pb.box((Vector((cas_x + 0.006, c.rear.y, c.rear.z)) + jock) * 0.5, (0.014, 0.075, 0.024), M.SatinBlack, bevel=0.0)
        pb.tube([Vector((0.058, b.y + 0.095, b.z)), Vector((cas_x, c.rear.y + cas_r * 0.86, c.rear.z))], 0.0042, M.Steel, segs=4, smooth_path=False)
        pb.tube([Vector((0.058, b.y - 0.095, b.z)), jock], 0.0042, M.Steel, segs=4, smooth_path=False)
        # Water bottle on downtube
        p0 = b.lerp(ht_bot, 0.36) + Vector((0, 0.048, -0.018))
        p1 = b.lerp(ht_bot, 0.66) + Vector((0, 0.048, -0.018))
        pb.cyl(p0, p1, 0.032, M.PlateWhite, segs=8)
        pb.cyl(p1, p1 + (p1 - p0).normalized() * 0.022, 0.022, M.SatinBlack, segs=8)

    return pb


def _export_one_fleet(name, subtier, wip_subdir, groups_fn, ao_dist=1.45):
    wip_dir = os.path.join(REPO_ROOT, "Art", "_WIP", "Vehicles", wip_subdir)
    out_fbx = os.path.join(REPO_ROOT, "Art", "_Exports", "Vehicles", f"{name}.fbx")
    os.makedirs(wip_dir, exist_ok=True)
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    groups = groups_fn()
    col_name = f"Night_{name}"
    col = bpy.data.collections.new(col_name)
    bpy.context.scene.collection.children.link(col)
    bake_fleet_groups_to_collection(groups, col, ao_dist=ao_dist, ground_ao=True)

    blend_path = os.path.join(wip_dir, f"{wip_subdir}.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    qa_rep = asset_qa.run_asset_qa(
        category="vehicles",
        subtier=subtier,
        preset_name="fleet",
        target_collection=col_name,
        allow_chassis_ground_clearance=True,
        output_json_path=os.path.join(wip_dir, "blender_qa.json"),
    )
    if qa_rep["status"] != "PASSED":
        raise RuntimeError(f"{name} Blender QA FAILED: {qa_rep['errors']}")

    export_fbx.export_asset_fbx(out_fbx_path=out_fbx, preset_name="fleet", target_collection=col_name)
    return {
        "name": name,
        "status": qa_rep["status"],
        "lods": qa_rep["metrics"]["lod_triangles"],
        "dims": qa_rep["metrics"]["dimensions_m"],
        "warnings": qa_rep["warnings"],
        "fbx": out_fbx,
    }


def main():
    summary = []
    # 1. Coach_Patrol
    summary.append(_export_one_fleet(
        "Coach_Patrol", "hero", "veh_coachPatrol_police",
        lambda: {"Body": [NightPatrolArchitect(l).build_all() for l in range(3)]},
        ao_dist=1.45,
    ))
    # 2. Coach_Compact
    summary.append(_export_one_fleet(
        "Coach_Compact", "hero", "veh_coachCompact_hatch",
        lambda: {
            "Body": [NightCompactArchitect(l).build_all() for l in range(3)],
            "Aero1": [build_aero_kit("Compact", l, level=1) for l in range(3)],
            "Aero2": [build_aero_kit("Compact", l, level=2) for l in range(3)],
        },
        ao_dist=1.40,
    ))
    # 3. Moto_Cruiser
    summary.append(_export_one_fleet(
        "Moto_Cruiser", "two_wheeler", "veh_motoCruiser_vtwin",
        lambda: {
            "Frame": [build_night_cruiser_frame(l) for l in range(3)],
            "Fork": [build_night_cruiser_fork(l) for l in range(3)],
            "Luggage": [tw.build_cycle_luggage("Cruiser", l) for l in range(3)],
        },
        ao_dist=1.10,
    ))
    # 4. Bike_Road
    summary.append(_export_one_fleet(
        "Bike_Road", "two_wheeler", "veh_bikeRoad_aero",
        lambda: {
            "Frame": [build_night_road_frame(l) for l in range(3)],
            "Fork": [build_night_road_fork(l) for l in range(3)],
            "Crank": [build_night_road_crank(l) for l in range(3)],
            "Luggage": [tw.build_cycle_luggage("Road", l) for l in range(3)],
        },
        ao_dist=0.95,
    ))

    print("[NIGHT PKG1 FLEET COMPLETE]", json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
