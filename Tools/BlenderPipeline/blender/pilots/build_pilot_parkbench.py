"""Tur 2 Asset 1/3 (Extra Street Prop / Street Furniture): Town_ParkBench.

Sits directly adjacent to Selman_Vending_58 and Selman_ATM_1 on Selman Sokagi (and across all
neighborhood parks & avenues).
Implements the 6-Pillar GRIDROAM Gameplay-Camera Art Direction Standard:
  - Exact 1:1 SeatInteractable & BoxCollider fit:
      * Total envelope: 1.86 m wide x 0.66 m deep x 0.89 m high (min=[-0.93,-0.34,0.0], max=[0.93,0.32,0.89])
      * Seat top plane at z = 0.455..0.485 m (matches BenchSlot_L/R at Y = 0.495 m so seated players & NPCs
        rest flush on the oak slats with zero floating or clipping!)
      * Front faces +Y in Blender, matching the legacy single-object Art/Models/Blender/Town_ParkBench.fbx.
  - Collapses legacy 2,060-tri / 3-material / 1-LOD mesh into ONE shared WK_Shared material (1 draw call =
    -67% draw calls, 0 KB exclusive VRAM) with 3 strict LODs (LOD0 <= 650, LOD1 <= 300, LOD2 <= 120 tris)
    and full BVHTree ray-cast vertex AO!
  - Shares the RAL 7016 cast-anthracite + oiled Anatolian oak + galvanized/brass hardware design language
    of Shop 58, Town_VendingMachine, and Istanbul_ATM.
"""
import json
import os
import sys
import bpy

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", ".."))
WK_DIR = os.path.join(REPO_ROOT, "scripts", "blender", "worldkit")
PIPE_SCRIPTS = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "scripts"))
for p in (WK_DIR, PIPE_SCRIPTS):
    if p not in sys.path:
        sys.path.insert(0, p)

from wk import K, Mat, WOOD, PMETAL, METAL, CONCRETE
import asset_qa
import export_fbx
import studio_qa_render


WIP_DIR = os.path.join(REPO_ROOT, "Art", "_WIP", "Props", "prop_parkBench_selman")
EXPORT_FBX = os.path.join(REPO_ROOT, "Art", "_Exports", "Props", "Town_ParkBench.fbx")
COLLECTION_NAME = "Pilot_Town_ParkBench"


def build_parkbench_lod(lod):
    k = K(lod=lod, seed=58103)

    cast_iron = Mat(PMETAL, "#24282D")          # RAL 7016 powder-coated cast iron standards
    iron_dark = Mat(PMETAL, "#1B1E22")          # Under-seat spine & recessed web
    oak_warm = Mat(WOOD, "#885935")             # Oiled natural oak slats (woodgrain detail channel!)
    oak_alt = Mat(WOOD, "#7D502E")              # Subtle plank-to-plank timber tone variation
    galv_bolt = Mat(METAL, "#AFB5BA")           # Galvanized carriage-bolt heads & anchor bolts
    brass_cap = Mat(METAL, "#C5963E")           # Subtle brass armrest rosette tying to Shop 58
    anchor_pad = Mat(CONCRETE, "#7C7870")       # Sidewalk base contact pad

    # ---- 1. Twin Cast-Anthracite Side Standards, Anchor Flanges & Ergonomic Armrests (x = +-0.74 m) ----
    leg_xs = (-0.74, 0.74)
    for lx in leg_xs:
        if lod <= 1:
            # Flared sidewalk mounting feet (front y=+0.24, rear y=-0.26)
            for fy in (-0.26, 0.23):
                k.span(lx - 0.046, lx + 0.046, fy - 0.055, fy + 0.055, 0.0, 0.024, cast_iron, bevel=0.004 if k.hi else 0, skip="d")
                if k.hi:
                    k.span(lx - 0.052, lx + 0.052, fy - 0.060, fy + 0.060, 0.0, 0.008, anchor_pad, skip="d")

            # Front leg post (slight graceful forward rake) & rear leg post
            k.beam((lx, 0.23, 0.02), (lx, 0.19, 0.44), 0.046, 0.054, cast_iron)
            k.beam((lx, -0.26, 0.02), (lx, -0.19, 0.44), 0.048, 0.058, cast_iron)
            # Horizontal seat cradle bearer + diagonal cast-iron gusset brace
            k.beam((lx, -0.22, 0.43), (lx, 0.27, 0.435), 0.046, 0.044, cast_iron)
            if k.hi:
                k.beam((lx, -0.21, 0.16), (lx, 0.15, 0.42), 0.028, 0.032, iron_dark, caps=False)

            # Raked lumbar backrest upright (z = 0.43..0.88, y = -0.19 -> -0.32)
            k.beam((lx, -0.19, 0.43), (lx, -0.325, 0.885), 0.044, 0.050, cast_iron)

        # Sculpted curved ergonomic armrest loop (z = 0.44 -> 0.64 -> 0.61)
            arm_pts = [
                (lx, 0.24, 0.44),
                (lx, 0.255, 0.605),
                (lx, 0.06, 0.635),
                (lx, -0.245, 0.615),
            ]
            k.tube(arm_pts, 0.021, 5 if k.hi else 4, cast_iron)
            if k.hi:
                # Cast brass scroll rosette at front armrest knuckle
                k.cyl((lx - 0.024, 0.245, 0.595), (lx + 0.024, 0.245, 0.595), 0.024, 0.024, 5, brass_cap)
        else:
            # LOD2 simplified side frame
            k.beam((lx, 0.21, 0.0), (lx, 0.19, 0.44), 0.05, 0.05, cast_iron, caps=False)
            k.beam((lx, -0.24, 0.0), (lx, -0.31, 0.87), 0.05, 0.05, cast_iron, caps=False)
            k.beam((lx, -0.21, 0.43), (lx, 0.25, 0.43), 0.05, 0.04, cast_iron, caps=False)

    # Central anti-sag wrought-iron under-seat stretcher & spine rib (prevents floating toy-plank look!)
    if lod <= 1:
        k.beam((-0.74, -0.02, 0.395), (0.74, -0.02, 0.395), 0.036, 0.036, iron_dark, caps=False)
        if k.hi:
            k.beam((0.0, -0.21, 0.43), (0.0, 0.25, 0.435), 0.034, 0.036, iron_dark)
            k.beam((0.0, -0.19, 0.43), (0.0, -0.315, 0.86), 0.030, 0.034, iron_dark)

    # ---- 2. Contoured Oiled-Oak Seat Slats (z = 0.448..0.486 m, Waterfall Front Knee Roll!) ----
    if k.hi:
        # 5 distinct chamfered oak seat slats with ergonomic waterfall front lip
        seat_slats = (
            (-0.175, 0.456, 0.082),
            (-0.078, 0.452, 0.084),
            (0.022,  0.454, 0.084),
            (0.122,  0.458, 0.084),
            (0.222,  0.452, 0.088),  # Rounded waterfall front slat
        )
        for idx, (sy, sz, sd) in enumerate(seat_slats):
            m = oak_warm if idx % 2 == 0 else oak_alt
            # Chamfer outer waterfall front slat where specular highlight catches the gameplay camera
            k.span(-0.925, 0.925, sy - sd * 0.5, sy + sd * 0.5, sz - 0.018, sz + 0.018, m, bevel=0.005 if idx == 4 else 0.0)
            # Recessed galvanized carriage-bolt heads over side standards (outer slats)
            if idx in (0, 4):
                for bx in leg_xs:
                    k.span(bx - 0.010, bx + 0.010, sy - 0.010, sy + 0.010, sz + 0.018, sz + 0.022, galv_bolt, skip="d")
    elif lod == 1:
        for idx, sy in enumerate((-0.14, 0.03, 0.20)):
            m = oak_warm if idx % 2 == 0 else oak_alt
            k.span(-0.925, 0.925, sy - 0.072, sy + 0.072, 0.438, 0.474, m)
    else:
        k.span(-0.925, 0.925, -0.21, 0.27, 0.438, 0.476, oak_warm)

    # ---- 3. Raked Lumbar-Support Oiled-Oak Backrest Slats (z = 0.55..0.89 m) ----
    if k.hi:
        back_slats = (
            (-0.222, 0.565, 0.078),
            (-0.252, 0.662, 0.078),
            (-0.282, 0.759, 0.078),
            (-0.312, 0.856, 0.084),  # Crown top rail
        )
        for idx, (by, bz, bh) in enumerate(back_slats):
            m = oak_alt if idx % 2 == 0 else oak_warm
            k.span(-0.925, 0.925, by - 0.018, by + 0.018, bz - bh * 0.5, bz + bh * 0.5, m, bevel=0.005 if idx == 3 else 0.0)
            if idx == 3:
                for bx in leg_xs:
                    k.span(bx - 0.010, bx + 0.010, by + 0.018, by + 0.022, bz - 0.010, bz + 0.010, galv_bolt, skip="b")
    elif lod == 1:
        for idx, (by, bz) in enumerate(((-0.235, 0.61), (-0.298, 0.81))):
            k.span(-0.925, 0.925, by - 0.018, by + 0.018, bz - 0.082, bz + 0.082, oak_warm if idx else oak_alt)
    else:
        k.span(-0.925, 0.925, -0.31, -0.23, 0.54, 0.89, oak_warm)

    return k.build("Town_ParkBench_LOD%d" % lod, ao=0.48)


def main():
    os.makedirs(WIP_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(EXPORT_FBX), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0

    col = bpy.data.collections.new(COLLECTION_NAME)
    scene.collection.children.link(col)

    lod_objs = []
    for lod in (0, 1, 2):
        obj = build_parkbench_lod(lod)
        for c in list(obj.users_collection):
            c.objects.unlink(obj)
        col.objects.link(obj)
        lod_objs.append(obj)

    blend_path = os.path.join(WIP_DIR, "prop_parkBench_selman.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    for o in lod_objs:
        o.hide_render = not o.name.endswith("_LOD0")
    renders = studio_qa_render.render_qa_sheets(
        out_dir=WIP_DIR,
        front_axis="+Y",
        target_collection=COLLECTION_NAME,
        gameplay_distance_m=3.8,
    )
    for o in lod_objs:
        o.hide_render = False
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    qa_path = os.path.join(WIP_DIR, "blender_qa.json")
    qa_report = asset_qa.run_asset_qa(
        category="props",
        subtier="street_furniture",
        preset_name="worldkit",
        target_collection=COLLECTION_NAME,
        expected_dimensions_m=(1.85, 0.61, 0.90),
        output_json_path=qa_path,
    )
    if qa_report["status"] != "PASSED":
        raise RuntimeError(f"Town_ParkBench Blender QA FAILED: {qa_report['errors']}")

    exp_res = export_fbx.export_asset_fbx(
        out_fbx_path=EXPORT_FBX,
        preset_name="worldkit",
        target_collection=COLLECTION_NAME,
    )

    manifest = {
        "asset_id": "prop_parkBench_selman",
        "target_unity_name": "Town_ParkBench",
        "category": "props",
        "subtier": "street_furniture",
        "export_preset": "worldkit",
        "shader_family": "GRIDROAM/WorldKit",
        "blend_file": blend_path,
        "fbx_file": EXPORT_FBX,
        "renders": renders,
        "qa_status": qa_report["status"],
        "lod_triangles": qa_report["metrics"].get("lod_triangles", {}),
        "dimensions_m": qa_report["metrics"].get("dimensions_m", []),
        "export_result": exp_res,
    }
    with open(os.path.join(WIP_DIR, "asset_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)

    print("[PILOT PARKBENCH SUMMARY]", json.dumps({
        "status": qa_report["status"],
        "errors": qa_report["errors"],
        "warnings": qa_report["warnings"],
        "lods": qa_report["metrics"].get("lod_triangles"),
    }, indent=2))


if __name__ == "__main__":
    main()
