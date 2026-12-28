"""Tur 3 Vehicle Overhaul (Double-Cab Utility / Off-Road Pickup): Coach_Pickup.

Implements the 6-Pillar GRIDROAM Gameplay-Camera Art Direction Standard on an untouched
pickup/commercial chassis ('Cinarli Pickup Sport' / TownCarWhitePickup / Car_No48_DrivewayPickup):
  - Preserves exact 1:1 Chassis.Of(CoachStyle.Pickup) physics & wheel-hub envelope:
      L=5.00, W=1.98, H=1.82, belt=1.140, rear=-0.68, front=1.34,
      roofRear=-0.53, roofFront=0.63, track=0.87, backAxle=-1.56, frontAxle=+1.56,
      radius=0.37, tyre=0.256 + Aero1 & Aero2 customization attachments.
  - Rebalances triangle density for 58-deg FOV gameplay camera readability (6-8 m distance)
    while staying cleanly under mobile hero vehicle budgets (LOD0 <= 9,800, LOD1 <= 4,500, LOD2 <= 1,100):
      * Sculpted modern hexagonal double-cab pickup grille with recessed honeycomb well,
        twin gunmetal crossbars, alloy emblem bar & 3 crisp amber pre-runner clearance LEDs,
      * Heavy-duty steel/gunmetal front bumper with angled brushed-aluminum skid plate,
        twin BremboRed forged recovery hooks, recessed LED fog lamps & C-clamp DRL jewel headlights,
      * Flared matte-black off-road wheel-arch overfenders on all 4 corners + tubular aluminum
        treadplate running-board side steps with chassis mounting brackets,
      * Crisp DeepWell 4-door double-cab, hood, and cargo-bedside shut-lines + satin-alloy roof rails
        + dual-arm towing wing mirrors with chrome mirror glass,
      * Ribbed steel cargo bedliner with inner wheel tubs, top rail caps, stainless side cargo tie-down
        rails, tubular off-road chase roll-bar with overhead LED auxiliary bar & high-mount 3rd brake lamp,
      * Stamped tailgate with horizontal character rib, handle recess, vertical C-clamp LED taillight
        towers (M.Tail) + reverse lamps (M.Reverse), corner-step rear bumper with Class-III tow hitch
        receiver, and twin hollow chrome exhaust tailpipes.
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
PILOTS_DIR = os.path.dirname(__file__)
for p in (FK_DIR, PIPE_SCRIPTS, PILOTS_DIR):
    if p not in sys.path:
        sys.path.insert(0, p)

from fk import M, lerp
from cars import CarArchitect, build_aero_kit
from build_pilot_coach_classic import bake_fleet_groups_to_collection, _assign_studio_pbr_preview_materials
import asset_qa
import export_fbx
import studio_qa_render


WIP_DIR = os.path.join(REPO_ROOT, "Art", "_WIP", "Vehicles", "veh_coachPickup")
EXPORT_FBX = os.path.join(REPO_ROOT, "Art", "_Exports", "Vehicles", "Coach_Pickup.fbx")
COLLECTION_NAME = "Tur3_Coach_Pickup"


class Tur3PickupArchitect(CarArchitect):
    """Upgraded Coach_Pickup builder tuned for 58-deg FOV gameplay-camera readability & mobile budgets."""

    def __init__(self, lod):
        super().__init__("Pickup", lod)
        orig_add_bmesh = self.pb.add_bmesh

        def _crisp_add_bmesh(bm, mat, smooth=True, auto_angle=42.0, bevel=0.0, bevel_segs=1,
                             subsurf=0, weighted_normals=False, mirror_x=False, recalc_normals=True):
            segs = 1 if bevel > 0.0 else bevel_segs
            if lod >= 1 and bevel < 0.014:
                bevel = 0.0
            return orig_add_bmesh(bm, mat, smooth=smooth, auto_angle=auto_angle, bevel=bevel,
                                  bevel_segs=segs, subsurf=subsurf, weighted_normals=weighted_normals,
                                  mirror_x=mirror_x, recalc_normals=recalc_normals)

        self.pb.add_bmesh = _crisp_add_bmesh

    def _build_underbody_and_wheel_wells(self):
        pb = self.pb
        # Sealed chassis frame & transfer-case skid tray
        pb.box((0.0, self.floor_y + 0.04, 0.0), (self.hw * 1.46, 0.08, self.c["L"] * 0.90), M.DeepWell, bevel=0.0)
        if pb.mid:
            # Ladder-frame side rails visible underneath high-clearance pickup rocker panels
            for side in (-1.0, 1.0):
                pb.box((side * 0.44, self.floor_y + 0.01, -0.04), (0.09, 0.09, self.c["L"] * 0.80), M.DarkMetal, bevel=0.0)

        arch_n = 14 if pb.hi else (9 if pb.mid else 6)
        for side in (-1.0, 1.0):
            for ax in (self.axle_r, self.axle_f):
                outer_ring, inner_ring = [], []
                inner_x = side * max(0.34, self.track - self.tyre * 0.74)
                for i in range(arch_n + 1):
                    ang = math.pi * i / float(arch_n)
                    z = ax - math.cos(ang) * self.r_arch
                    y = self.r + math.sin(ang) * self.r_arch
                    p_lip = self.side_point(side, z, 0.0)
                    outer_ring.append(Vector((p_lip.x, max(self.floor_y, y - 0.004), z)))
                    inner_ring.append(Vector((inner_x, max(self.floor_y, y - 0.015), z)))
                pb.loft([outer_ring, inner_ring], M.DeepWell, auto_angle=50.0, outward_hint=(0.0, -1.0, 0.0))
                pb.box((inner_x, self.r + self.r_arch * 0.34, ax), (0.03, self.r_arch * 1.38, self.r_arch * 2.04), M.DeepWell, bevel=0.0)

                # Visible off-road control arms, heavy coilover shock & red progressive spring (front) / leaf pack (rear)
                if pb.mid:
                    pb.cyl((side * 0.44, self.r - 0.05, ax), (side * self.track, self.r - 0.02, ax), 0.026, M.Gunmetal, segs=6)
                    top_strut = (side * (self.track - 0.16), self.r + self.r_arch * 0.86, ax - 0.02)
                    bot_strut = (side * (self.track - 0.09), self.r + 0.04, ax)
                    pb.cyl(bot_strut, top_strut, 0.025, M.Steel, segs=6)
                    if pb.hi:
                        for k_i in range(4):
                            u = 0.24 + 0.15 * k_i
                            p0 = Vector(bot_strut).lerp(Vector(top_strut), u)
                            p1 = Vector(bot_strut).lerp(Vector(top_strut), u + 0.075)
                            pb.cyl(p0, p1, 0.042, M.BremboRed, segs=6)

                # Flared Matte-Black Off-Road Wheel-Arch Overfenders (unmistakable pickup silhouette!)
                if pb.mid:
                    flare_pts = []
                    fn = 10 if pb.hi else 6
                    for i in range(fn + 1):
                        ang = math.pi * i / float(fn)
                        z = ax - math.cos(ang) * (self.r_arch + 0.035)
                        y = self.r + math.sin(ang) * (self.r_arch + 0.035)
                        p = self.side_point(side, z, 0.0)
                        flare_pts.append((p.x + side * 0.024, max(self.floor_y + 0.02, y), z))
                    pb.tube(flare_pts, 0.038 if pb.hi else 0.034, M.SatinBlack, segs=6, smooth_path=False)

    def _build_pickup_bed(self, xs):
        pb = self.pb
        z_back = -self.hl + 0.04
        z_cab = self.c["rear"] - 0.03
        bed_floor_y = self.floor_y + 0.32
        inner_hw = self.hw * 0.74
        top_y = self.belt_y(-1.5)

        # 1. Stamped Exterior Tailgate with Sculpted Horizontal Character Rib (M.Paint)
        tg_rings = []
        for t in (0.0, 0.28, 0.56, 0.86, 1.0):
            y = lerp(self.floor_y + 0.24, self.belt_y(-self.hl), t)
            row = []
            for xn in xs:
                edge = self.side_point(1.0, -self.hl, 0.24 + 0.76 * t)
                recess = -0.018 if (0.34 < t < 0.78 and abs(xn) < 0.74) else 0.0
                dz = self.sweep_dz(xn, -self.hl) + recess
                row.append(Vector((xn * edge.x, y, -self.hl + dz)))
            tg_rings.append(row)
        pb.loft(tg_rings, M.Paint, auto_angle=38.0, outward_hint=(0.0, 0.0, -1.0))

        # Satin-black tailgate top spoiler lip & recessed tailgate latch handle
        pb.box((0.0, self.belt_y(-self.hl) + 0.010, -self.hl + 0.015), (self.hw * 1.56, 0.030, 0.068), M.SatinBlack, bevel=0.008)
        if pb.mid:
            pb.box((0.0, self.belt_y(-self.hl) - 0.13, -self.hl - 0.016), (0.24, 0.088, 0.024), M.DeepWell, bevel=0.006)
            pb.box((0.0, self.belt_y(-self.hl) - 0.12, -self.hl - 0.028), (0.17, 0.036, 0.020), M.SatinBlack, bevel=0.005)
            # Subtle brushed-alloy center badge bar across stamped tailgate recess
            pb.box((0.0, self.belt_y(-self.hl) - 0.25, -self.hl - 0.018), (0.64, 0.030, 0.014), M.Alloy, bevel=0.003)

        # 2. Inner Ribbed Cargo Bedliner, Inner Walls, Bedrail Caps & Wheel Tubs
        pb.box((0.0, bed_floor_y - 0.03, (z_back + z_cab) * 0.5), (inner_hw * 2.04, 0.06, z_cab - z_back + 0.06), M.DarkMetal, bevel=0.004)
        if pb.hi:
            for r_i in range(-4, 5):
                pb.box((r_i * 0.145, bed_floor_y + 0.008, (z_back + z_cab) * 0.5),
                       (0.058, 0.016, z_cab - z_back - 0.12), M.SatinBlack, bevel=0.0)
        for side in (-1.0, 1.0):
            pb.box((side * (inner_hw + 0.02), (bed_floor_y + top_y) * 0.5, (z_back + z_cab) * 0.5),
                   (0.05, top_y - bed_floor_y, z_cab - z_back), M.SatinBlack, bevel=0.004)
            pb.box((side * (self.hw * 0.85), top_y + 0.014, (z_back + z_cab) * 0.5),
                   (0.16, 0.032, z_cab - z_back + 0.04), M.SatinBlack, bevel=0.006)
            pb.cyl((side * (inner_hw - 0.14), bed_floor_y + 0.02, self.axle_r),
                   (side * (inner_hw + 0.03), bed_floor_y + 0.02, self.axle_r), 0.34, M.SatinBlack, segs=12 if pb.hi else 8)
            # Stainless side cargo tie-down rails along bedside tops (readable from gameplay camera!)
            if pb.mid:
                rail_x = side * (self.hw * 0.85)
                pb.cyl((rail_x, top_y + 0.068, z_back + 0.18), (rail_x, top_y + 0.068, z_cab - 0.92), 0.014, M.Alloy, segs=6)
                for tz in (z_back + 0.22, z_cab - 0.95):
                    pb.cyl((rail_x, top_y + 0.022, tz), (rail_x, top_y + 0.068, tz), 0.014, M.SatinBlack, segs=6)

        pb.box((0.0, (bed_floor_y + self.belt_y(z_cab)) * 0.5, z_cab), (self.hw * 1.76, self.belt_y(z_cab) - bed_floor_y + 0.04, 0.07), M.Paint, bevel=0.006)
        pb.box((0.0, (bed_floor_y + self.belt_y(-self.hl)) * 0.5, z_back + 0.03), (inner_hw * 2.0, self.belt_y(-self.hl) - bed_floor_y, 0.05), M.SatinBlack, bevel=0.004)

        # 3. Tubular Off-Road Sports Roll-Bar / Chase Rack + High-Mount 3rd LED Brake Lamp!
        if pb.mid:
            rb_y0 = self.belt_y(z_cab) + 0.02
            rb_y1 = self.H - 0.02
            pb.tube([
                (-inner_hw * 0.92, rb_y0, z_cab - 0.10),
                (-self.hw * 0.69, rb_y1, z_cab - 0.06),
                (self.hw * 0.69, rb_y1, z_cab - 0.06),
                (inner_hw * 0.92, rb_y0, z_cab - 0.10),
            ], 0.036, M.SatinBlack, segs=8 if pb.hi else 6, smooth_path=False)
            for side in (-1.0, 1.0):
                pb.tube([
                    (side * self.hw * 0.66, rb_y1 - 0.03, z_cab - 0.08),
                    (side * inner_hw * 0.90, rb_y0, z_cab - 0.92),
                ], 0.029, M.SatinBlack, segs=8 if pb.hi else 6, smooth_path=False)
                if pb.hi:
                    # Perforated gunmetal side gusset brace between roll-bar hoop and bed rail
                    pb.box((side * (inner_hw * 0.90), rb_y0 + 0.16, z_cab - 0.36),
                           (0.024, 0.24, 0.44), M.Gunmetal, rot_deg=(-28, 0, 0), bevel=0.005)
            # High-mount 3rd brake light housing on roll-bar crossbar (visible at night from rear chase cam!)
            pb.box((0.0, rb_y1 + 0.022, z_cab - 0.075), (0.34, 0.044, 0.062), M.SatinBlack, bevel=0.006)
            pb.box((0.0, rb_y1 + 0.022, z_cab - 0.104), (0.28, 0.024, 0.016), M.Tail, bevel=0.003)

    def _build_front_face(self):
        pb = self.pb
        z_nose = self.hl + 0.032
        y_top = self.belt_y(self.hl)

        # 1. Bold Sculpted Hexagonal Pickup Grille + Honeycomb Recessed Well + Twin Crossbars + 3 Amber LEDs
        gw = self.hw * 1.12
        gh = 0.33
        gy = y_top - gh * 0.5 - 0.05
        gz = z_nose + 0.014

        pb.box((0.0, gy, gz - 0.012), (gw + 0.07, gh + 0.055, 0.060), M.Gunmetal, bevel=0.016)
        pb.box((0.0, gy, gz + 0.002), (gw, gh, 0.044), M.DeepWell, bevel=0.008)

        if pb.mid:
            # Twin bold sculpted horizontal crossbars + brushed-alloy center crest bar
            for bar_y in (-0.052, 0.052):
                pb.box((0.0, gy + bar_y, gz + 0.022), (gw * 0.96, 0.042, 0.024), M.Gunmetal, bevel=0.006)
            pb.box((0.0, gy, gz + 0.028), (0.34, 0.084, 0.024), M.SatinBlack, bevel=0.008)
            pb.box((0.0, gy, gz + 0.036), (0.26, 0.036, 0.014), M.Alloy, bevel=0.004)
            # 3 crisp glowing amber pre-runner clearance markers along upper grille lip
            for mx in (-0.20, 0.0, 0.20):
                pb.box((mx, gy + gh * 0.39, gz + 0.024), (0.058, 0.022, 0.018), M.Amber, bevel=0.003)

            # Lower radiator cooling air-dam & recessed fog lamp bezels
            low_y = self.floor_y + 0.14
            pb.box((0.0, low_y, z_nose - 0.008), (gw * 1.06, 0.11, 0.046), M.DeepWell, bevel=0.008)
            for side in (-1.0, 1.0):
                ix = side * self.hw * 0.67
                iz = self.hl + self.sweep_dz(0.67, self.hl) + 0.018
                pb.box((ix, low_y + 0.045, iz), (0.28, 0.145, 0.052), M.SatinBlack, rot_deg=(0, 16.0 * side, 0), bevel=0.010)
                if pb.hi:
                    pb.cyl((ix, low_y + 0.045, iz + 0.008), (ix, low_y + 0.045, iz + 0.028), 0.038, M.Head, segs=8)

        # 2. Wraparound C-Clamp Multi-Projector Pickup LED Headlamps (M.Head)
        for side in (-1.0, 1.0):
            hx = side * self.hw * 0.68
            hy = y_top - 0.105
            hz = self.hl + self.sweep_dz(abs(hx) / self.hw, self.hl) + 0.016
            yaw = 18.0 * side
            lw, lh = 0.38, 0.185
            pb.box((hx, hy, hz - 0.012), (lw, lh, 0.068), M.SatinBlack, rot_deg=(4.0, yaw, -2.0 * side), bevel=0.014)
            if pb.mid:
                pb.box((hx, hy, hz + 0.004), (lw * 0.88, lh * 0.72, 0.042), M.Chrome, rot_deg=(4.0, yaw, -2.0 * side), bevel=0.006)
            # Signature C-clamp LED DRL (top, bottom & outer vertical bar) + twin stacked projector lenses!
            pb.box((hx, hy + lh * 0.34, hz + 0.018), (lw * 0.90, lh * 0.18, 0.024), M.Head, rot_deg=(4.0, yaw, -2.0 * side), bevel=0.004)
            pb.box((hx, hy - lh * 0.34, hz + 0.018), (lw * 0.90, lh * 0.16, 0.024), M.Head, rot_deg=(4.0, yaw, -2.0 * side), bevel=0.004)
            pb.box((hx - side * lw * 0.08, hy, hz + 0.016), (lw * 0.56, lh * 0.44, 0.026), M.Head, rot_deg=(4.0, yaw, -2.0 * side), bevel=0.006)
            if pb.mid:
                for py_off in (-0.036, 0.036):
                    pb.cyl((hx - side * 0.04, hy + py_off, hz + 0.006),
                           (hx - side * 0.04, hy + py_off, hz + 0.026), 0.026, M.Head, segs=8)
                ax_p = Vector((hx + side * lw * 0.38 * math.cos(math.radians(18.0)), hy - lh * 0.14,
                               hz + 0.008 - lw * 0.38 * math.sin(math.radians(18.0))))
                pb.box(ax_p, (0.064, 0.042, 0.024), M.Amber, rot_deg=(4.0, yaw, -2.0 * side), bevel=0.003)

        # 3. Heavy-Duty Off-Road Steel Front Bumper, Brushed-Alloy Skid Plate & Twin Red Recovery Hooks
        if pb.mid:
            pb.box((0.0, self.floor_y + 0.095, z_nose + 0.024), (self.hw * 1.82, 0.175, 0.125), M.Gunmetal, bevel=0.016)
            # Angled front skid plate with stamped stiffening ribs
            pb.box((0.0, self.floor_y + 0.025, z_nose + 0.006), (0.94, 0.14, 0.14), M.Alloy, rot_deg=(-24, 0, 0), bevel=0.010)
            if pb.hi:
                for side in (-1.0, 1.0):
                    # Forged BremboRed front recovery tow hooks
                    pb.box((side * 0.42, self.floor_y + 0.085, z_nose + 0.088), (0.044, 0.058, 0.072), M.BremboRed, bevel=0.008)
            self._license_plate((0.0, self.floor_y + 0.22, z_nose + 0.042), front=True)

    def _build_rear_face(self):
        pb = self.pb
        z_tail = -self.hl - 0.028
        y_top = self.belt_y(-self.hl)

        # 1. Tall Sculpted Vertical C-Clamp Pickup LED Taillight Towers (M.Tail + M.Reverse)
        for side in (-1.0, 1.0):
            tx = side * (self.hw * 0.875)
            ty = y_top - 0.24
            tz = -self.hl + self.sweep_dz(0.875, -self.hl) - 0.010
            th = 0.40
            pb.box((tx, ty, tz + 0.012), (0.14, th, 0.060), M.SatinBlack, rot_deg=(0, -12.0 * side, 0), bevel=0.012)
            pb.box((tx, ty + 0.035, tz - 0.013), (0.112, th * 0.72, 0.026), M.Tail, rot_deg=(0, -12.0 * side, 0), bevel=0.006)
            if pb.mid:
                pb.box((tx, ty - th * 0.33, tz - 0.014), (0.098, 0.064, 0.024), M.Reverse, rot_deg=(0, -12.0 * side, 0), bevel=0.004)

        # 2. Heavy-Duty Corner-Step Rear Bumper, Class-III Tow Hitch Receiver & Twin Hollow Exhaust Tips
        if pb.mid:
            by = self.floor_y + 0.08
            pb.box((0.0, by, z_tail - 0.018), (self.hw * 1.84, 0.145, 0.125), M.Gunmetal, bevel=0.014)
            # Top anti-slip rubber step pad across rear bumper
            pb.box((0.0, by + 0.074, z_tail - 0.024), (self.hw * 1.66, 0.016, 0.095), M.Rubber, bevel=0.004)
            # Recessed Class-III square steel tow-hitch receiver + safety chain loops under center bumper!
            pb.box((0.0, by - 0.075, z_tail - 0.015), (0.48, 0.055, 0.075), M.DarkMetal, bevel=0.006)
            pb.box((0.0, by - 0.088, z_tail - 0.052), (0.082, 0.082, 0.088), M.SatinBlack, bevel=0.006)
            pb.box((0.0, by - 0.088, z_tail - 0.094), (0.054, 0.054, 0.016), M.DeepWell, bevel=0.0)

            ex_y = self.floor_y + 0.062
            for ex in (-0.658, 0.658):
                ez = -self.hl + self.sweep_dz(abs(ex) / self.hw, -self.hl) - 0.062
                pb.cyl((ex, ex_y, ez + 0.18), (ex, ex_y, ez), 0.042, M.Chrome, segs=10 if pb.hi else 6)
                if pb.hi:
                    pb.cyl((ex, ex_y, ez + 0.02), (ex, ex_y, ez - 0.003), 0.032, M.DeepWell, segs=8)

            self._license_plate((0.0, self.floor_y + 0.19, z_tail - 0.026), front=False)

    def _build_side_hardware(self):
        # First keep base mirrors & door handles, then enrich running boards, roof rails & panel shut-lines!
        super()._build_side_hardware()
        pb = self.pb
        if not pb.mid:
            return

        # 1. Upgraded Tubular Aluminum Treadplate Running Boards + Chassis Support Brackets
        sk_z0 = self.axle_r + self.r_arch + 0.06
        sk_z1 = self.axle_f - self.r_arch - 0.06
        sk_cz = (sk_z0 + sk_z1) * 0.5
        sk_len = sk_z1 - sk_z0
        for side in (-1.0, 1.0):
            rx = side * (self.hw * 0.965)
            pb.box((rx, self.floor_y + 0.052, sk_cz), (0.095, 0.016, sk_len - 0.06), M.Alloy, bevel=0.004)
            if pb.hi:
                for bz in (sk_z0 + 0.18, sk_cz, sk_z1 - 0.18):
                    pb.box((side * (self.hw * 0.80), self.floor_y + 0.02, bz), (0.28, 0.032, 0.065), M.SatinBlack, bevel=0.0)

        # 2. Satin-Alloy Cab Roof Rails (gives double-cab pickup balanced height & silhouette)
        for side in (-1.0, 1.0):
            p_r = self.roof_point(side * 0.80, 0.08)
            p_f = self.roof_point(side * 0.80, 0.90)
            pb.tube([
                p_r,
                p_r + Vector((0.0, 0.052, 0.06)),
                p_f + Vector((0.0, 0.052, -0.06)),
                p_f,
            ], 0.017, M.Alloy, segs=6, smooth_path=False)

        # 3. Real 3D DeepWell Door, Cab-to-Bed & Hood Panel Shut-Lines (carves shadow lines at 6-8 m!)
        if pb.hi:
            for side in (-1.0, 1.0):
                # Front door front seam (z=+1.06), B-pillar mid seam (z=+0.12), cab-to-bed separation gap (z=-0.68)!
                for z_seam, thick in ((1.06, 0.007), (0.12, 0.007), (-0.68, 0.016)):
                    pts = [self.side_point(side, z_seam, t) + Vector((side * 0.003, 0.0, 0.0)) for t in (0.06, 0.35, 0.68, 0.98)]
                    pb.tube(pts, thick, M.DeepWell, segs=4, smooth_path=False)
                # Horizontal lower bodyside protective molding rub-strip along doors
                pts_rub = [self.side_point(side, z, 0.24) + Vector((side * 0.008, 0.0, 0.0)) for z in (-0.62, 0.12, 0.98)]
                pb.tube(pts_rub, 0.016, M.SatinBlack, segs=4, smooth_path=False)
            # Hood side shut-lines
            for side in (-1.0, 1.0):
                pts_h = [self.deck_point(side * 0.84, z) + Vector((0.0, 0.003, 0.0)) for z in (1.34, 1.72, 2.12, 2.38)]
                pb.tube(pts_h, 0.006, M.DeepWell, segs=4, smooth_path=False)


def main():
    os.makedirs(WIP_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(EXPORT_FBX), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    col = bpy.data.collections.new(COLLECTION_NAME)
    bpy.context.scene.collection.children.link(col)

    groups = {
        "Body": [Tur3PickupArchitect(l).build_all() for l in range(3)],
        "Aero1": [build_aero_kit("Pickup", l, level=1) for l in range(3)],
        "Aero2": [build_aero_kit("Pickup", l, level=2) for l in range(3)],
    }
    group_summary = bake_fleet_groups_to_collection(groups, col, ao_dist=1.55, ground_ao=True)

    # Render studio sheets with deep automotive clearcoat preview materials, then strip preview slots!
    assigned_objs, prev_mats = _assign_studio_pbr_preview_materials(col)
    try:
        render_info = studio_qa_render.render_qa_sheets(
            out_dir=WIP_DIR,
            front_axis="-Y",
            target_collection=COLLECTION_NAME,
            gameplay_distance_m=7.4,
        )
    finally:
        for ob in assigned_objs:
            ob.data.materials.clear()
        for pm in prev_mats:
            if pm.name in bpy.data.materials:
                bpy.data.materials.remove(pm)

    blend_path = os.path.join(WIP_DIR, "veh_coachPickup.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    qa_json_path = os.path.join(WIP_DIR, "blender_qa.json")
    qa_rep = asset_qa.run_asset_qa(
        category="vehicles",
        subtier="hero",
        preset_name="fleet",
        target_collection=COLLECTION_NAME,
        allow_chassis_ground_clearance=True,
        output_json_path=qa_json_path,
    )
    if qa_rep["status"] != "PASSED":
        raise RuntimeError(f"Coach_Pickup Blender QA FAILED: {qa_rep['errors']}")

    exp_info = export_fbx.export_asset_fbx(
        out_fbx_path=EXPORT_FBX,
        preset_name="fleet",
        target_collection=COLLECTION_NAME,
    )

    manifest = {
        "asset_id": "veh_coachPickup",
        "target_unity_name": "Coach_Pickup",
        "category": "vehicles",
        "subtier": "hero",
        "export_preset": "fleet",
        "shader_family": "GRIDROAM/Coachwork",
        "blend_file": blend_path,
        "fbx_file": EXPORT_FBX,
        "lod_triangles": qa_rep["metrics"]["lod_triangles"],
        "optional_attachment_triangles": qa_rep["metrics"]["optional_attachment_triangles"],
        "group_summary": group_summary,
        "dimensions_m": qa_rep["metrics"]["dimensions_m"],
        "bounds_min_m": qa_rep["metrics"]["bounds_min_m"],
        "bounds_max_m": qa_rep["metrics"]["bounds_max_m"],
        "lod0_draw_calls": qa_rep["metrics"]["lod0_draw_calls"],
        "render_sheets": render_info,
        "export_info": exp_info,
        "qa_status": qa_rep["status"],
        "warnings": qa_rep["warnings"],
    }
    with open(os.path.join(WIP_DIR, "asset_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)

    print("[TUR3 PICKUP COMPLETE] Coach_Pickup:", json.dumps({
        "status": qa_rep["status"],
        "lods": qa_rep["metrics"]["lod_triangles"],
        "dims": qa_rep["metrics"]["dimensions_m"],
        "warnings": qa_rep["warnings"],
    }, indent=2))


if __name__ == "__main__":
    main()
