"""Tur 6 Asset 1/3 (Commercial Euro Panel Van / LCV): Coach_Van.

Implements the 6-Pillar GRIDROAM Gameplay-Camera Art Direction Standard on the untouched
commercial delivery van chassis (CoachStyle.Van / Vehicle_DeliveryVan_White / MunicipalService):
  - Preserves exact 1:1 Chassis.Of(CoachStyle.Van) physics & wheel-hub envelope:
      L=5.04, W=1.99, H=2.22, belt=1.180, rear=-2.47, front=1.96,
      roofRear=-2.33, roofFront=1.33, track=0.88, backAxle=-1.56, frontAxle=+1.58,
      radius=0.36, tyre=0.226 + Aero1 & Aero2 customization attachments.
  - Strict 3-LOD mobile budgets (LOD0 <= 9,800, LOD1 <= 4,400, LOD2 <= 1,100 tris,
    0 exclusive texture VRAM, Coachwork vertex-attribute shader):
      * Authentic contemporary Euro LCV front fascia: bold hexagonal commercial ribbed grille
        with satin-alloy horizontal crossbar & central badge, tall multi-projector vertical
        LED headlamps with DRL eyebrow, heavy matte-black commercial bumper with recessed
        windshield-cleaning foot steps, fog lamps & Turkish license plate,
      * Enclosed deep inner wheelhouses + rugged commercial wheel-arch & lower-flank protective
        cladding moldings + cab entry side steps,
      * Right-side (+X) sliding cargo door seam, exposed black sliding rail track & vertical
        commercial grab handle + heavy twin-glass dual-arm commercial wing mirrors,
      * 270-degree twin rear barn cargo doors with upper glazed windows, vertical center split,
        4 forged external barrel hinges, tall vertical corner LED taillight towers, reversing
        camera housing, high-mount 3rd brake light & ribbed steel rear loading bumper step,
      * Galvanized low-profile commercial roof utility rack rails & rear ladder roller bar.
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

WIP_DIR = os.path.join(REPO_ROOT, "Art", "_WIP", "Vehicles", "veh_coachVan_lcv")
EXPORT_FBX = os.path.join(REPO_ROOT, "Art", "_Exports", "Vehicles", "Coach_Van.fbx")
COLLECTION_NAME = "Tur6_Coach_Van"


class Tur6CommercialVanArchitect(CarArchitect):
    """Upgraded Coach_Van Euro commercial panel van tuned for 58-deg FOV gameplay readability."""

    def __init__(self, lod):
        super().__init__("Van", lod)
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
        pb.box((0.0, self.floor_y + 0.04, 0.0), (self.hw * 1.48, 0.08, self.c["L"] * 0.92), M.DeepWell, bevel=0.0)

        arch_n = 14 if pb.hi else (9 if pb.mid else 6)
        for side in (-1.0, 1.0):
            for ax in (self.axle_r, self.axle_f):
                outer_ring, inner_ring = [], []
                inner_x = side * max(0.36, self.track - self.tyre * 0.72)
                for i in range(arch_n + 1):
                    ang = math.pi * i / float(arch_n)
                    z = ax - math.cos(ang) * self.r_arch
                    y = self.r + math.sin(ang) * self.r_arch
                    p_lip = self.side_point(side, z, 0.0)
                    outer_ring.append(Vector((p_lip.x, max(self.floor_y, y - 0.004), z)))
                    inner_ring.append(Vector((inner_x, max(self.floor_y, y - 0.015), z)))
                pb.loft([outer_ring, inner_ring], M.DeepWell, auto_angle=50.0, outward_hint=(0.0, -1.0, 0.0))
                pb.box((inner_x, self.r + self.r_arch * 0.36, ax), (0.03, self.r_arch * 1.40, self.r_arch * 2.04), M.DeepWell, bevel=0.0)

                if pb.mid:
                    # Heavy commercial axle & shock damper inside wheelhouse
                    pb.cyl((side * 0.46, self.r - 0.05, ax), (side * self.track, self.r - 0.02, ax), 0.025, M.Gunmetal, segs=6)
                    pb.cyl((side * (self.track - 0.08), self.r + 0.04, ax),
                           (side * (self.track - 0.14), self.r + self.r_arch * 0.85, ax - 0.02), 0.023, M.Steel, segs=6)
                    # Rugged matte-black commercial wheel-arch cladding lip
                    flare_pts = []
                    fn = 10 if pb.hi else 6
                    for i in range(fn + 1):
                        ang = math.pi * i / float(fn)
                        z = ax - math.cos(ang) * (self.r_arch + 0.026)
                        y = self.r + math.sin(ang) * (self.r_arch + 0.026)
                        p = self.side_point(side, z, 0.0)
                        flare_pts.append((p.x + side * 0.014, max(self.floor_y + 0.02, y), z))
                    pb.tube(flare_pts, 0.028 if pb.hi else 0.024, M.SatinBlack, segs=6, smooth_path=False)

    def _build_front_face(self):
        pb = self.pb
        z_nose = self.hl + 0.028
        y_top = self.belt_y(self.hl)

        # 1. Euro LCV Commercial Hexagonal Grille (matte-black outer surround + horizontal slats + alloy bar)
        gw = self.hw * 0.98
        gh = 0.34
        gy = y_top - gh * 0.5 - 0.055
        gz = z_nose + 0.012

        pb.box((0.0, gy, gz - 0.010), (gw + 0.06, gh + 0.045, 0.056), M.SatinBlack, bevel=0.014)
        pb.box((0.0, gy, gz + 0.004), (gw, gh, 0.042), M.DeepWell, bevel=0.008)

        if pb.mid:
            # 3 horizontal dark commercial slats + 1 brushed-alloy signature upper bar + center badge
            for k_i in (-1, 0, 1):
                slat_mat = M.Alloy if k_i == 1 else M.Gunmetal
                pb.box((0.0, gy + k_i * 0.082, gz + 0.020), (gw * 0.95, 0.022, 0.018), slat_mat, bevel=0.004)
            pb.box((0.0, gy + 0.015, gz + 0.028), (0.16, 0.10, 0.024), M.SatinBlack, bevel=0.008)
            pb.box((0.0, gy + 0.015, gz + 0.036), (0.11, 0.054, 0.012), M.Chrome, bevel=0.003)

        # 2. Heavy-Duty Commercial Front Bumper + Recessed Windshield-Wash Foot Steps + Fog Lamps
        by = self.floor_y + 0.19
        pb.box((0.0, by, z_nose + 0.036), (self.hw * 1.94, 0.25, 0.155), M.SatinBlack, bevel=0.020 if pb.mid else 0.0)
        # Lower radiator air-dam intake + gray commercial scuff guard
        pb.box((0.0, by - 0.045, z_nose + 0.095), (gw * 0.88, 0.10, 0.045), M.DeepWell, bevel=0.006 if pb.mid else 0.0)
        pb.box((0.0, self.floor_y + 0.052, z_nose + 0.065), (self.hw * 1.18, 0.072, 0.11), M.Gunmetal, bevel=0.010 if pb.mid else 0.0)

        if pb.mid:
            # Authentic Euro van twin bumper step recesses + corner fog light housings
            for s in (-1.0, 1.0):
                pb.box((s * 0.56, by + 0.042, z_nose + 0.102), (0.24, 0.072, 0.032), M.DeepWell, bevel=0.005)
                fx = s * (self.hw * 0.78)
                pb.box((fx, by - 0.018, z_nose + 0.084), (0.19, 0.11, 0.045), M.DeepWell, bevel=0.008)
                pb.cyl((fx, by - 0.018, z_nose + 0.084), (fx, by - 0.018, z_nose + 0.114), 0.040, M.Head, segs=8)

        # 3. Tall Swept Euro LCV Multi-Projector LED Headlamps + Daytime Running Light Bar
        for s in (-1.0, 1.0):
            hx = s * (self.hw * 0.72)
            hy = y_top - 0.095
            pb.box((hx, hy, z_nose - 0.008), (0.37, 0.23, 0.12), M.SatinBlack, rot_deg=(0, -14 * s, 0), bevel=0.014 if pb.mid else 0.0)
            pb.box((hx, hy, z_nose + 0.022), (0.32, 0.19, 0.075), M.Head, rot_deg=(0, -14 * s, 0), bevel=0.010 if pb.mid else 0.0)
            if pb.mid:
                for p_off in (-0.070, 0.068):
                    pb.cyl((hx + p_off, hy - 0.015, z_nose + 0.030), (hx + p_off, hy - 0.015, z_nose + 0.064), 0.036, M.Chrome, segs=8)
                # Crisp white LED DRL brow along upper headlamp edge
                pb.box((hx, hy + 0.084, z_nose + 0.042), (0.32, 0.022, 0.024), M.Head, rot_deg=(0, -14 * s, 0), bevel=0.003)

        # Front Turkish License Plate
        pb.box((0.0, by + 0.060, z_nose + 0.112), (0.50, 0.11, 0.018), M.PlateWhite, bevel=0.003)
        pb.box((-0.215, by + 0.060, z_nose + 0.117), (0.055, 0.105, 0.010), M.PlateBlue, bevel=0.0)

    def _build_rear_face(self):
        pb = self.pb
        z_tail = -self.hl - 0.024
        y_belt = self.belt_y(-self.hl)
        y_roof = self.c["H"] - 0.06

        # 1. Tall Vertical Euro Van Corner LED Taillight Towers (unmistakable van rear!)
        for s in (-1.0, 1.0):
            tx = s * (self.hw * 0.83)
            ty = y_belt + 0.08
            pb.box((tx, ty, z_tail + 0.010), (0.19, 0.62, 0.10), M.SatinBlack, bevel=0.014 if pb.mid else 0.0)
            pb.box((tx, ty + 0.05, z_tail - 0.022), (0.145, 0.44, 0.055), M.Tail, bevel=0.008 if pb.mid else 0.0)
            pb.box((tx, ty - 0.21, z_tail - 0.024), (0.140, 0.11, 0.048), M.Reverse, bevel=0.006 if pb.mid else 0.0)

        # 2. 270-Degree Barn Cargo Door Hardware: 4 Forged Hinges, Center Split Seam, Grab Handle & Camera Pod
        pb.box((0.0, (self.floor_y + y_roof) * 0.50, z_tail - 0.008), (0.018, (y_roof - self.floor_y) * 0.88, 0.020), M.DeepWell, bevel=0.0)
        if pb.mid:
            for s in (-1.0, 1.0):
                for hz in (self.floor_y + 0.58, y_roof - 0.46):
                    pb.box((s * (self.hw * 0.91), hz, z_tail - 0.020), (0.072, 0.092, 0.052), M.SatinBlack, bevel=0.006)
            # Vertical rear barn-door handle on right leaf
            pb.box((0.14, y_belt - 0.24, z_tail - 0.024), (0.044, 0.175, 0.046), M.SatinBlack, bevel=0.006)
            # High-mount 3rd LED brake light + rear reversing camera housing above barn doors
            pb.box((0.0, y_roof - 0.04, z_tail - 0.016), (0.38, 0.056, 0.054), M.SatinBlack, bevel=0.008)
            pb.box((0.0, y_roof - 0.04, z_tail - 0.036), (0.30, 0.032, 0.024), M.Tail, bevel=0.003)

        # 3. Heavy Ribbed Steel Rear Loading Bumper Step + Recessed License Plate + Exhaust
        by = self.floor_y + 0.18
        pb.box((0.0, by, z_tail - 0.042), (self.hw * 1.94, 0.22, 0.175), M.SatinBlack, bevel=0.018 if pb.mid else 0.0)
        # Non-slip diamond-plate aluminum center loading step tread!
        pb.box((0.0, by + 0.105, z_tail - 0.055), (1.32, 0.022, 0.135), M.Alloy, bevel=0.004 if pb.mid else 0.0)
        # Rear License Plate on left barn door leaf (classic Euro LCV layout)
        pb.box((-0.38, y_belt - 0.32, z_tail - 0.016), (0.50, 0.11, 0.018), M.PlateWhite, bevel=0.003)
        pb.box((-0.595, y_belt - 0.32, z_tail - 0.020), (0.055, 0.105, 0.010), M.PlateBlue, bevel=0.0)
        if pb.mid:
            # Corner reflectors & under-bumper commercial exhaust tailpipe
            for s in (-1.0, 1.0):
                pb.box((s * (self.hw * 0.78), by + 0.01, z_tail - 0.125), (0.20, 0.036, 0.016), M.Tail, bevel=0.003)
            pb.cyl((-0.658, self.floor_y + 0.03, z_tail + 0.14), (-0.658, self.floor_y + 0.01, z_tail - 0.04), 0.044, M.Steel, segs=8)

    def _build_style_signatures(self):
        pb = self.pb

        # 0. Solid Volumetric High-Roof Steel Crown & Windshield Header (fixes single-sided roof culling!)
        rr = self.c["roofRear"]
        rf = self.c["roofFront"]
        rw = self.hw * self.roof_hw_factor() * 1.94
        rl = abs(rf - rr)
        rz = (rr + rf) * 0.5
        ry_cap = self.c["H"] - 0.022
        pb.box((0.0, ry_cap, rz), (rw, 0.048, rl), M.Paint, bevel=0.016 if pb.mid else 0.0)
        # Windshield upper rubber header trim & A-pillar cant-rail covers
        pb.box((0.0, ry_cap - 0.012, rf + 0.008), (rw * 0.98, 0.042, 0.048), M.SatinBlack, bevel=0.006 if pb.mid else 0.0)
        for s in (-1.0, 1.0):
            # Solid volumetric cant-rail roof edge moldings tying roof to flanks cleanly
            pb.box((s * (rw * 0.49), ry_cap - 0.012, rz), (0.042, 0.056, rl * 0.99), M.Paint, bevel=0.008 if pb.mid else 0.0)
            # Solid volumetric A-pillar windshield posts
            a_bot = self.deck_point(s * 0.92, self.c["front"])
            a_top = Vector((s * (rw * 0.48), ry_cap - 0.01, rf))
            pb.cyl(a_bot, a_top, 0.036, M.Paint, segs=6 if pb.mid else 5)

        if not pb.mid:
            return

        # 1. Heavy Commercial Side Body Rubbing Moldings (wide protective matte-black panels along both flanks!)
        y_clad = self.floor_y + 0.34
        z_mid = (self.axle_r + self.axle_f) * 0.5
        span_mid = (self.axle_f - self.axle_r) - 2.0 * self.r_arch - 0.08
        for s in (-1.0, 1.0):
            px = self.side_point(s, z_mid, 0.25).x + s * 0.014
            pb.box((px, y_clad, z_mid), (0.032, 0.23, span_mid), M.SatinBlack, bevel=0.006)
            # Cab entry step sill bar below front cab doors
            pb.box((px + s * 0.012, self.floor_y + 0.06, self.axle_f - 0.72), (0.068, 0.048, 0.78), M.Gunmetal, bevel=0.006)
            # Side orange/amber commercial marker lamps along lower flank
            if pb.hi:
                for mz in (-0.85, 0.15):
                    pb.box((px + s * 0.016, y_clad - 0.02, mz), (0.014, 0.028, 0.082), M.OhlinsGold, bevel=0.003)

        # 2. Prominent Sliding Cargo Door Rail Track + Vertical Sliding Handle on Right (+X) Flank
        rx = self.side_point(1.0, -0.30, 0.60).x + 0.018
        pb.box((rx, self.c["belt"] - 0.04, -0.82), (0.028, 0.042, 1.32), M.SatinBlack, bevel=0.004)
        pb.box((rx + 0.012, self.c["belt"] - 0.18, 0.28), (0.038, 0.165, 0.042), M.SatinBlack, bevel=0.006)
        # Vertical cargo-door shut line & fuel filler flap behind left cab door
        pb.box((rx - 0.006, self.c["belt"] + 0.20, 0.42), (0.014, 1.38, 0.014), M.DeepWell, bevel=0.0)
        lx = self.side_point(-1.0, 0.50, 0.40).x - 0.012
        pb.box((lx, self.c["belt"] - 0.34, 0.42), (0.018, 0.18, 0.16), M.SatinBlack, bevel=0.004)

        # 3. Galvanized Commercial Roof Utility Rack (2 longitudinal rails, 3 crossbars & rear ladder roller!)
        rr_rk = self.c["roofRear"] + 0.10
        rf_rk = self.c["roofFront"] - 0.24
        ry = self.c["H"] + 0.058
        rx_rack = self.hw * 0.68
        for s in (-1.0, 1.0):
            pb.cyl((s * rx_rack, ry, rr_rk), (s * rx_rack, ry, rf_rk), 0.020, M.Alloy, segs=8 if pb.hi else 6)
            for sz in (rr_rk + 0.14, (rr_rk + rf_rk) * 0.5, rf_rk - 0.14):
                pb.box((s * rx_rack, ry - 0.045, sz), (0.036, 0.095, 0.065), M.SatinBlack, bevel=0.004)
        # 3 heavy crossbars + rear galvanized loading roller bar
        for cz in (rr_rk + 0.18, (rr_rk + rf_rk) * 0.5, rf_rk - 0.18):
            pb.box((0.0, ry - 0.006, cz), (rx_rack * 2.02, 0.026, 0.046), M.Gunmetal, bevel=0.004)
        pb.cyl((-rx_rack * 0.94, ry + 0.012, rr_rk - 0.02), (rx_rack * 0.94, ry + 0.012, rr_rk - 0.02), 0.024, M.Chrome, segs=8 if pb.hi else 6)
        # Roof ventilation dome / spinning commercial air extractor vent
        pb.cyl((0.0, self.c["H"] - 0.01, -0.65), (0.0, self.c["H"] + 0.068, -0.65), 0.145, M.Alloy, r1=0.11, segs=10 if pb.hi else 6)


def main():
    os.makedirs(WIP_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(EXPORT_FBX), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    col = bpy.data.collections.new(COLLECTION_NAME)
    bpy.context.scene.collection.children.link(col)

    groups = {
        "Body":  [Tur6CommercialVanArchitect(l).build_all() for l in range(3)],
        "Aero1": [build_aero_kit("Van", l, level=1) for l in range(3)],
        "Aero2": [build_aero_kit("Van", l, level=2) for l in range(3)],
    }
    group_summary = bake_fleet_groups_to_collection(groups, col, ao_dist=1.50, ground_ao=True)

    assigned_objs, prev_mats = _assign_studio_pbr_preview_materials(col)
    try:
        render_info = studio_qa_render.render_qa_sheets(
            out_dir=WIP_DIR,
            front_axis="-Y",
            target_collection=COLLECTION_NAME,
            gameplay_distance_m=8.0,
        )
    finally:
        for ob in assigned_objs:
            ob.data.materials.clear()
        for pm in prev_mats:
            if pm.name in bpy.data.materials:
                bpy.data.materials.remove(pm)

    blend_path = os.path.join(WIP_DIR, "veh_coachVan_lcv.blend")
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
        raise RuntimeError(f"Coach_Van Blender QA FAILED: {qa_rep['errors']}")

    exp_info = export_fbx.export_asset_fbx(
        out_fbx_path=EXPORT_FBX,
        preset_name="fleet",
        target_collection=COLLECTION_NAME,
    )

    manifest = {
        "asset_id": "veh_coachVan_lcv",
        "target_unity_name": "Coach_Van",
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

    print("[TUR6 VAN COMPLETE] Coach_Van:", json.dumps({
        "status": qa_rep["status"],
        "lods": qa_rep["metrics"]["lod_triangles"],
        "dims": qa_rep["metrics"]["dimensions_m"],
        "warnings": qa_rep["warnings"],
    }, indent=2))


if __name__ == "__main__":
    main()
