"""Tur 5 Vehicle Overhaul 1/2 (Modern Luxury-Rugged Urban SUV): Coach_Utility.

Implements the 6-Pillar GRIDROAM Gameplay-Camera Art Direction Standard on the untouched
SUV chassis (CoachStyle.Utility / Vehicle_SUV_Charcoal):
  - Preserves exact 1:1 Chassis.Of(CoachStyle.Utility) physics & wheel-hub envelope:
      L=4.62, W=1.98, H=1.79, belt=1.090, rear=-2.22, front=1.23,
      roofRear=-1.85, roofFront=0.54, track=0.88, backAxle=-1.38, frontAxle=+1.42,
      radius=0.38, tyre=0.248 + Aero1 & Aero2 customization attachments.
  - Strict 3-LOD mobile budgets (LOD0 <= 9,800, LOD1 <= 4,400, LOD2 <= 1,100 tris,
    0 exclusive texture VRAM, Coachwork vertex-attribute shader):
      * Bold sculpted hexagonal modern SUV radiator grille with brushed-alloy horizontal
        louvers, deep dark honeycomb recess & alloy center badge,
      * Sculpted front bumper with brushed-aluminum angled skid plate, deep side air-curtain
        intakes with recessed LED fog lamps & split-beam multi-projector LED headlights,
      * Flared matte-black SUV wheel-arch cladding around all 4 R=0.38 arches (cleanly
        framing wheels & red brake calipers!), satin-alloy running boards, real DeepWell
        4-door/hood/tailgate shut-lines & chrome DLO greenhouse surrounds,
      * Flush panoramic dark glass roof, elevated satin-alloy roof rails with twin crossbars,
        sculpted rear roof spoiler with high-mount 3rd LED brake lamp, full-width wraparound
        LED taillight bar + reverse lamps, rear alloy skid diffuser & twin hollow exhaust tips.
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
from build_pilot_coach_classic import bake_fleet_groups_to_collection, _assign_studio_pbr_preview_materials
import asset_qa
import export_fbx
import studio_qa_render

WIP_DIR = os.path.join(REPO_ROOT, "Art", "_WIP", "Vehicles", "veh_coachUtility_suv")
EXPORT_FBX = os.path.join(REPO_ROOT, "Art", "_Exports", "Vehicles", "Coach_Utility.fbx")
COLLECTION_NAME = "Tur5_Coach_Utility"


class Tur5UtilitySuvArchitect(CarArchitect):
    """Upgraded Coach_Utility urban SUV tuned for 58-deg FOV gameplay readability & mobile budgets."""

    def __init__(self, lod):
        super().__init__("Utility", lod)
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
        pb.box((0.0, self.floor_y + 0.04, 0.0), (self.hw * 1.46, 0.08, self.c["L"] * 0.90), M.DeepWell, bevel=0.0)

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

                if pb.mid:
                    # Control arm + suspension strut inside wheel arch
                    pb.cyl((side * 0.44, self.r - 0.05, ax), (side * self.track, self.r - 0.02, ax), 0.024, M.Gunmetal, segs=6)
                    pb.cyl((side * (self.track - 0.09), self.r + 0.04, ax),
                           (side * (self.track - 0.16), self.r + self.r_arch * 0.85, ax - 0.02), 0.023, M.Steel, segs=6)
                    # Sculpted matte-black SUV wheel-arch protective cladding (unmistakable SUV silhouette!)
                    flare_pts = []
                    fn = 10 if pb.hi else 6
                    for i in range(fn + 1):
                        ang = math.pi * i / float(fn)
                        z = ax - math.cos(ang) * (self.r_arch + 0.030)
                        y = self.r + math.sin(ang) * (self.r_arch + 0.030)
                        p = self.side_point(side, z, 0.0)
                        flare_pts.append((p.x + side * 0.018, max(self.floor_y + 0.02, y), z))
                    pb.tube(flare_pts, 0.032 if pb.hi else 0.028, M.SatinBlack, segs=6, smooth_path=False)

    def _build_front_face(self):
        pb = self.pb
        z_nose = self.hl + 0.032
        y_top = self.belt_y(self.hl)

        # 1. Bold Sculpted Modern SUV Grille (satin-alloy outer surround + dark recessed mesh + twin bars)
        gw = self.hw * 0.96
        gh = 0.31
        gy = y_top - gh * 0.5 - 0.05
        gz = z_nose + 0.014

        pb.box((0.0, gy, gz - 0.012), (gw + 0.065, gh + 0.050, 0.058), M.Alloy, bevel=0.014)
        pb.box((0.0, gy, gz + 0.002), (gw, gh, 0.044), M.DeepWell, bevel=0.008)

        if pb.mid:
            # 3 crisp sculpted horizontal satin-alloy grille louvers + central emblem medallion
            for k_i in (-1, 0, 1):
                pb.box((0.0, gy + k_i * 0.072, gz + 0.020), (gw * 0.95, 0.022, 0.020), M.Alloy, bevel=0.004)
            pb.box((0.0, gy, gz + 0.028), (0.16, 0.095, 0.024), M.SatinBlack, bevel=0.008)
            pb.box((0.0, gy, gz + 0.036), (0.11, 0.048, 0.012), M.Chrome, bevel=0.004)

            # Lower radiator intake + angled side brake-cooling air curtains with LED fog lamps
            low_y = self.floor_y + 0.135
            pb.box((0.0, low_y, z_nose - 0.008), (gw * 1.08, 0.105, 0.046), M.DeepWell, bevel=0.008)
            for side in (-1.0, 1.0):
                ix = side * self.hw * 0.66
                iz = self.hl + self.sweep_dz(0.66, self.hl) + 0.015
                pb.box((ix, low_y + 0.042, iz), (0.28, 0.145, 0.050), M.SatinBlack, rot_deg=(0, 16.0 * side, 0), bevel=0.010)
                if pb.hi:
                    pb.cyl((ix, low_y + 0.042, iz + 0.008), (ix, low_y + 0.042, iz + 0.028), 0.036, M.Head, segs=8)

        # 2. Wraparound Split-Beam Multi-Projector SUV LED Headlamps (M.Head + M.Amber)
        for side in (-1.0, 1.0):
            hx = side * self.hw * 0.67
            hy = y_top - 0.098
            hz = self.hl + self.sweep_dz(abs(hx) / self.hw, self.hl) + 0.016
            yaw = 18.0 * side
            lw, lh = 0.40, 0.155
            pb.box((hx, hy, hz - 0.012), (lw, lh, 0.068), M.SatinBlack, rot_deg=(5.0, yaw, -2.5 * side), bevel=0.014)
            if pb.mid:
                pb.box((hx, hy - lh * 0.04, hz + 0.004), (lw * 0.88, lh * 0.66, 0.042), M.Chrome, rot_deg=(5.0, yaw, -2.5 * side), bevel=0.006)
            # Signature LED eyebrow DRL + twin LED projector lenses + corner amber turn signal
            pb.box((hx, hy + lh * 0.30, hz + 0.018), (lw * 0.92, lh * 0.22, 0.024), M.Head, rot_deg=(5.0, yaw, -2.5 * side), bevel=0.004)
            pb.box((hx - side * lw * 0.10, hy - lh * 0.08, hz + 0.016), (lw * 0.58, lh * 0.44, 0.026), M.Head, rot_deg=(5.0, yaw, -2.5 * side), bevel=0.006)
            if pb.mid:
                for p_off in (-0.08, 0.07):
                    px = hx + side * p_off * math.cos(math.radians(18.0))
                    pz = hz + 0.016 - p_off * math.sin(math.radians(18.0))
                    pb.cyl((px, hy - lh * 0.08, pz + 0.006), (px, hy - lh * 0.08, pz + 0.025), 0.026, M.Head, segs=8)
                ax_p = Vector((hx + side * lw * 0.39 * math.cos(math.radians(18.0)), hy - lh * 0.22,
                               hz + 0.008 - lw * 0.39 * math.sin(math.radians(18.0))))
                pb.box(ax_p, (0.068, 0.030, 0.024), M.Amber, rot_deg=(5.0, yaw, -2.5 * side), bevel=0.003)

        # 3. Sculpted Lower Front Satin-Black Bumper Cladding + Brushed-Alloy Skid Plate + License Plate
        if pb.mid:
            pb.box((0.0, self.floor_y + 0.09, z_nose + 0.012), (self.hw * 1.76, 0.145, 0.095), M.SatinBlack, bevel=0.014)
            pb.box((0.0, self.floor_y + 0.065, z_nose + 0.022), (gw * 1.08, 0.135, 0.105), M.Alloy, rot_deg=(-20, 0, 0), bevel=0.010)
            self._license_plate((0.0, self.floor_y + 0.20, z_nose + 0.036), front=True)

    def _build_rear_face(self):
        pb = self.pb
        z_tail = -self.hl - 0.028
        y_top = self.belt_y(-self.hl)

        # 1. Wraparound Sculpted LED Taillamps + Full-Width Smoked Lightbar + Reverse Lamps
        for side in (-1.0, 1.0):
            tx = side * self.hw * 0.68
            ty = y_top - 0.125
            tz = -self.hl + self.sweep_dz(0.68, -self.hl) - 0.014
            tw, th = 0.45, 0.145
            yaw = -15.0 * side
            pb.box((tx, ty, tz + 0.014), (tw, th, 0.058), M.SatinBlack, rot_deg=(0, yaw, 0), bevel=0.012)
            pb.box((tx, ty + 0.018, tz - 0.012), (tw * 0.92, th * 0.56, 0.026), M.Tail, rot_deg=(0, yaw, 0), bevel=0.006)
            if pb.mid:
                pb.box((tx - side * tw * 0.22, ty - th * 0.28, tz - 0.014), (0.135, 0.032, 0.024), M.Reverse, rot_deg=(0, yaw, 0), bevel=0.003)

        if pb.mid:
            # Connected contemporary SUV rear LED lightbar + chrome tailgate trim bar
            pb.box((0.0, y_top - 0.108, z_tail - 0.006), (self.hw * 1.12, 0.028, 0.024), M.Tail, bevel=0.004)
            pb.box((0.0, y_top - 0.155, z_tail - 0.005), (self.hw * 0.96, 0.020, 0.018), M.Alloy, bevel=0.003)

            # Rear matte-black bumper cladding + angled brushed-alloy skid diffuser + twin hollow chrome exhausts
            pb.box((0.0, self.floor_y + 0.085, z_tail + 0.006), (self.hw * 1.72, 0.155, 0.090), M.SatinBlack, bevel=0.014)
            pb.box((0.0, self.floor_y + 0.062, z_tail - 0.006), (self.hw * 1.06, 0.115, 0.085), M.Alloy, rot_deg=(16, 0, 0), bevel=0.010)

            ex_y = self.floor_y + 0.068
            for ex in (-0.658, 0.658):
                ez = -self.hl + self.sweep_dz(abs(ex) / self.hw, -self.hl) - 0.058
                pb.cyl((ex, ex_y, ez + 0.18), (ex, ex_y, ez), 0.042, M.Chrome, segs=10 if pb.hi else 6)
                if pb.hi:
                    pb.cyl((ex, ex_y, ez + 0.02), (ex, ex_y, ez - 0.003), 0.032, M.DeepWell, segs=8)

            self._license_plate((0.0, y_top - 0.28, z_tail - 0.012), front=False)

    def _build_side_hardware(self):
        super()._build_side_hardware()
        pb = self.pb
        if not pb.mid:
            return

        # 1. Brushed-Alloy Side Running Boards + Matte-Black Lower Door Cladding
        sk_z0 = self.axle_r + self.r_arch + 0.05
        sk_z1 = self.axle_f - self.r_arch - 0.05
        sk_cz = (sk_z0 + sk_z1) * 0.5
        sk_len = sk_z1 - sk_z0
        for side in (-1.0, 1.0):
            pb.box((side * (self.hw * 0.96), self.floor_y + 0.055, sk_cz), (0.095, 0.018, sk_len - 0.04), M.Alloy, bevel=0.004)
            pb.box((side * (self.hw * 0.94), self.floor_y + 0.145, sk_cz), (0.042, 0.115, sk_len + 0.04), M.SatinBlack, bevel=0.006)

        # 2. Chrome Lower Window Beltline Molding + DeepWell 4-Door, Tailgate & Hood Panel Shut-Lines!
        if pb.hi:
            for side in (-1.0, 1.0):
                # Satin-chrome lower daylight-opening (DLO) belt trim
                dlo_pts = [self.side_point(side, z, 0.98) + Vector((side * 0.008, 0.0, 0.0)) for z in (-1.75, -0.82, 0.12, 1.02)]
                pb.tube(dlo_pts, 0.009, M.Chrome, segs=4, smooth_path=False)
                # Front door front seam (z=+0.95), B-pillar mid seam (z=+0.05), rear door seam (z=-0.88)
                for z_seam in (0.95, 0.05, -0.88):
                    pts = [self.side_point(side, z_seam, t) + Vector((side * 0.003, 0.0, 0.0)) for t in (0.12, 0.42, 0.72, 0.98)]
                    pb.tube(pts, 0.0065, M.DeepWell, segs=4, smooth_path=False)
                # Hood shut-line
                pts_h = [self.deck_point(side * 0.84, z) + Vector((0.0, 0.003, 0.0)) for z in (1.23, 1.58, 1.94, 2.20)]
                pb.tube(pts_h, 0.006, M.DeepWell, segs=4, smooth_path=False)

    def _build_style_signatures(self):
        pb = self.pb
        if not pb.mid:
            return
        # 1. Elevated Brushed-Alloy SUV Roof Rails + Twin Aero Crossbars!
        for side in (-1.0, 1.0):
            p_r = self.roof_point(side * 0.80, 0.06)
            p_f = self.roof_point(side * 0.80, 0.90)
            pb.tube([
                p_r,
                p_r + Vector((0.0, 0.060, 0.08)),
                p_f + Vector((0.0, 0.060, -0.08)),
                p_f,
            ], 0.019, M.Alloy, segs=6, smooth_path=False)
        if pb.hi:
            for t_bar in (0.24, 0.72):
                pl = self.roof_point(-0.80, t_bar) + Vector((0.0, 0.060, 0.0))
                pr = self.roof_point( 0.80, t_bar) + Vector((0.0, 0.060, 0.0))
                pb.box((0.0, pl.y, pl.z), (abs(pr.x - pl.x), 0.020, 0.056), M.SatinBlack, bevel=0.004)
        # 2. Flush Dark Panoramic Glass Roof Panel
        p0 = self.roof_point(0.0, 0.22)
        p1 = self.roof_point(0.0, 0.82)
        pb.box((0.0, (p0.y + p1.y) * 0.5 + 0.004, (p0.z + p1.z) * 0.5),
               (self.hw * self.roof_hw_factor() * 1.30, 0.012, abs(p1.z - p0.z)), M.SatinBlack, bevel=0.004)
        # 3. Sculpted Rear Roof Spoiler + High-Mount 3rd LED Brake Lamp!
        rp = self.roof_point(0.0, 0.0)
        pb.box(rp + Vector((0.0, -0.010, -0.095)), (self.hw * 1.44, 0.042, 0.21), M.Paint, rot_deg=(-7, 0, 0), bevel=0.008)
        pb.box(rp + Vector((0.0, -0.018, -0.195)), (0.34, 0.018, 0.018), M.Tail, bevel=0.002)


def main():
    os.makedirs(WIP_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(EXPORT_FBX), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    col = bpy.data.collections.new(COLLECTION_NAME)
    bpy.context.scene.collection.children.link(col)

    groups = {
        "Body": [Tur5UtilitySuvArchitect(l).build_all() for l in range(3)],
        "Aero1": [build_aero_kit("Utility", l, level=1) for l in range(3)],
        "Aero2": [build_aero_kit("Utility", l, level=2) for l in range(3)],
    }
    group_summary = bake_fleet_groups_to_collection(groups, col, ao_dist=1.50, ground_ao=True)

    assigned_objs, prev_mats = _assign_studio_pbr_preview_materials(col)
    try:
        render_info = studio_qa_render.render_qa_sheets(
            out_dir=WIP_DIR,
            front_axis="-Y",
            target_collection=COLLECTION_NAME,
            gameplay_distance_m=7.2,
        )
    finally:
        for ob in assigned_objs:
            ob.data.materials.clear()
        for pm in prev_mats:
            if pm.name in bpy.data.materials:
                bpy.data.materials.remove(pm)

    blend_path = os.path.join(WIP_DIR, "veh_coachUtility_suv.blend")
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
        raise RuntimeError(f"Coach_Utility Blender QA FAILED: {qa_rep['errors']}")

    exp_info = export_fbx.export_asset_fbx(
        out_fbx_path=EXPORT_FBX,
        preset_name="fleet",
        target_collection=COLLECTION_NAME,
    )

    manifest = {
        "asset_id": "veh_coachUtility_suv",
        "target_unity_name": "Coach_Utility",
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
        "lod0_draw_calls": qa_rep["metrics"]["lod0_draw_calls"],
        "render_sheets": render_info,
        "export_info": exp_info,
        "qa_status": qa_rep["status"],
        "warnings": qa_rep["warnings"],
    }
    with open(os.path.join(WIP_DIR, "asset_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)

    print("[TUR5 SUV COMPLETE] Coach_Utility:", json.dumps({
        "status": qa_rep["status"],
        "lods": qa_rep["metrics"]["lod_triangles"],
        "dims": qa_rep["metrics"]["dimensions_m"],
        "warnings": qa_rep["warnings"],
    }, indent=2))


if __name__ == "__main__":
    main()
