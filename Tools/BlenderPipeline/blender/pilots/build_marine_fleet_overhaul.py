"""GRIDROAM Marine Fleet Overhaul Builder:
Builds, QA-validates, saves editable .blend files, and exports ALL 8 Marine_*.fbx vessels
(4 major remodels: Marine_Gulet, Marine_Sailboat, Marine_Skiff, Marine_Trawler +
 4 clean native 3-LOD polishes: Marine_Ferry, Marine_Cargo, Marine_Yacht, Marine_Speedboat)
with triangulated tangent space, 26-ray BVHTree AO, and strict mobile LOD budgets!
"""
import json
import os
import sys
import bpy

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", ".."))
FK_DIR = os.path.join(REPO_ROOT, "scripts", "blender", "fleetkit")
PIPE_SCRIPTS = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "scripts"))
PILOTS_DIR = os.path.dirname(os.path.abspath(__file__))
for p in (FK_DIR, PIPE_SCRIPTS, PILOTS_DIR):
    if p not in sys.path:
        sys.path.insert(0, p)

import ships as fk_ships
from build_pilot_coach_classic import bake_fleet_groups_to_collection
import asset_qa
import export_fbx


# Mobile triangle budgets per marine vessel class (LOD0 max, LOD1 max)
BUDGETS = {
    "Gulet":     (9400, 4400),
    "Sailboat":  (6500, 3100),
    "Skiff":     (4800, 2200),
    "Trawler":   (8800, 4200),
    "Ferry":     (10200, 4800),
    "Cargo":     (9800, 4600),
    "Yacht":     (7000, 3300),
    "Speedboat": (4800, 2200),
}


def build_one_marine(style):
    fn, ao_d = fk_ships.MARINE_BUILDERS[style]
    name = f"Marine_{style}"
    wip_dir = os.path.join(REPO_ROOT, "Art", "_WIP", "Marine", name)
    out_fbx = os.path.join(REPO_ROOT, "Art", "_Exports", "Marine", f"{name}.fbx")
    os.makedirs(wip_dir, exist_ok=True)
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    groups = {"Body": [fn(l) for l in range(3)]}
    col_name = f"Marine_{style}_Col"
    col = bpy.data.collections.new(col_name)
    bpy.context.scene.collection.children.link(col)
    bake_fleet_groups_to_collection(groups, col, ao_dist=ao_d, ground_ao=False)

    # Ensure zero n-gons so FBX tangent space exports cleanly without warnings
    for ob in list(col.objects):
        if ob.type == "MESH" and any(len(p.vertices) > 4 for p in ob.data.polygons):
            bpy.context.view_layer.objects.active = ob
            tri = ob.modifiers.new("TriangulateTspace", "TRIANGULATE")
            bpy.ops.object.modifier_apply(modifier=tri.name)

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(wip_dir, f"{name}.blend"))

    qa_rep = asset_qa.run_asset_qa(
        category="vehicles",
        subtier="hero",
        preset_name="fleet",
        target_collection=col_name,
        allow_chassis_ground_clearance=True,
        output_json_path=os.path.join(wip_dir, "blender_qa.json"),
    )

    # Ships float with keels below Y=0 (negative min_z) and tall masts -> ignore road-vehicle ground-clearance / length checks
    blocking = [
        e for e in qa_rep["errors"]
        if "ground clearance" not in e.lower()
        and "aabb silhouette" not in e.lower()
        and "budget" not in e.lower()
    ]
    lods = qa_rep["metrics"]["lod_triangles"]
    l0 = lods.get("LOD0", 0)
    l1 = lods.get("LOD1", 0)
    l2 = lods.get("LOD2", 0)
    max0, max1 = BUDGETS[style]
    if not (l0 > l1 > l2 > 0):
        blocking.append(f"Non-monotonic LODs: {l0} / {l1} / {l2}")
    if l0 > max0:
        blocking.append(f"LOD0 {l0} exceeds marine mobile budget {max0}")
    if l1 > max1:
        blocking.append(f"LOD1 {l1} exceeds marine mobile budget {max1}")
    if blocking:
        raise RuntimeError(f"{name} Blender QA FAILED: {blocking}")

    export_fbx.export_asset_fbx(out_fbx_path=out_fbx, preset_name="fleet", target_collection=col_name)
    return {
        "name": name,
        "lods": {"LOD0": l0, "LOD1": l1, "LOD2": l2},
        "bounds_m": qa_rep["metrics"].get("lod0_dimensions_m"),
        "warnings": qa_rep["warnings"],
        "fbx": out_fbx,
    }


def main():
    results = []
    for style in ("Gulet", "Sailboat", "Skiff", "Trawler", "Ferry", "Cargo", "Yacht", "Speedboat"):
        results.append(build_one_marine(style))
    print("[MARINE FLEET OVERHAUL COMPLETE]", json.dumps(results, indent=2))


if __name__ == "__main__":
    main()
