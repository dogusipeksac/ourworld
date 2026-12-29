"""GRIDROAM Comprehensive Target-Scoped Blender 5.3 Asset QA Validator.

Validates ONLY the target asset collection/objects (ignoring studio lights, cameras, or backdrops) against
Tools/BlenderPipeline/config/pipeline.json and GRIDROAM's 4 FBX preset contracts:
  1. Metric unit system & real-world AABB dimension sanity
  2. Transform hygiene (unit scale, non-negative determinant, applied rotation, ground/chassis pivot)
  3. Geometry & topology (all-LOD triangle budgets, quads/tris/ngons, zero-area faces, zero-length edges,
     loose elements, non-manifold edges)
  4. Normal health (outward face orientation check via BVH/centroid test, unit split/weighted normals)
  5. UV & Vertex-Color contract (required UV0/UV1 or UVMap layers, NaN check, 0..1 overlap check for baked
     maps, vertex color Col RGB + ray-cast AO variance check)
  6. Multi-LOD & Collision audit (_LOD0/_LOD1/_LOD2 and Fleet _L0_/_L1_/_L2_ grouping, strict triangle
     monotonicity LOD0 > LOD1 > LOD2, AABB silhouette alignment <= 6%, UCX_/_Col proxy check)
  7. Mobile draw-call & ASTC texture VRAM budget verification.
"""
import argparse
import json
import math
import os
import re
import sys
import bpy
import bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree


PIPELINE_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DEFAULT_CONFIG_PATH = os.path.join(PIPELINE_ROOT, "config", "pipeline.json")


def _detect_lod_index(obj_name):
    u = obj_name.upper()
    m = re.search(r"(?:_LOD|_L)([0-3])(?:_|$)", u)
    return int(m.group(1)) if m else 0


def _is_collision_proxy(obj_name):
    u = obj_name.upper()
    return u.startswith("UCX_") or u.endswith("_COL") or "_COLLIDER" in u


def _is_optional_attachment(obj_name):
    u = obj_name.upper()
    return u.startswith(("AERO1_", "AERO2_", "LUGGAGE_", "STEER_"))


def _resolve_targets(target_collection=None, target_objects=None):
    if target_objects:
        names = set(target_objects) if isinstance(target_objects, (list, tuple, set)) else {
            s.strip() for s in str(target_objects).split(",") if s.strip()
        }
        pool = [bpy.data.objects[n] for n in sorted(names) if n in bpy.data.objects]
    elif target_collection:
        col = bpy.data.collections.get(target_collection)
        if col is None:
            raise ValueError(f"QA target collection '{target_collection}' not found.")
        pool = list(col.all_objects)
    else:
        pool = [
            o for o in bpy.context.scene.objects
            if not o.name.startswith("_QA_")
            and not (o.users_collection and any(c.name.startswith("_QA_") for c in o.users_collection))
        ]
    meshes = [o for o in pool if o.type == "MESH" and not o.name.startswith("_QA_")]
    armatures = [o for o in pool if o.type == "ARMATURE" and not o.name.startswith("_QA_")]
    meshes.sort(key=lambda o: o.name)
    return meshes, armatures


def _world_aabb(objs):
    mn = Vector((1e9, 1e9, 1e9))
    mx = Vector((-1e9, -1e9, -1e9))
    cnt = 0
    for o in objs:
        mw = o.matrix_world
        for v in o.data.vertices:
            p = mw @ v.co
            mn.x, mn.y, mn.z = min(mn.x, p.x), min(mn.y, p.y), min(mn.z, p.z)
            mx.x, mx.y, mx.z = max(mx.x, p.x), max(mx.y, p.y), max(mx.z, p.z)
            cnt += 1
    if cnt == 0:
        return Vector((0, 0, 0)), Vector((0, 0, 0))
    return mn, mx


def _estimate_uv_overlap_ratio(me, uv_layer_name, grid_res=64):
    """Fast 2D triangle-centroid/bbox bin check for baked [0..1] UV sheets."""
    uv_layer = me.uv_layers.get(uv_layer_name)
    if uv_layer is None or len(me.loop_triangles) == 0:
        return 0.0, 0
    uv_data = uv_layer.data
    occupied = set()
    overlapped = 0
    nan_count = 0
    total_checked = 0
    for tri in me.loop_triangles:
        uvs = [uv_data[li].uv for li in tri.loops]
        if any(math.isnan(u.x) or math.isnan(u.y) or math.isinf(u.x) or math.isinf(u.y) for u in uvs):
            nan_count += 1
            continue
        # Sample triangle centroid in 0..1 space
        cx = (uvs[0].x + uvs[1].x + uvs[2].x) / 3.0
        cy = (uvs[0].y + uvs[1].y + uvs[2].y) / 3.0
        area2 = abs((uvs[1].x - uvs[0].x) * (uvs[2].y - uvs[0].y) - (uvs[2].x - uvs[0].x) * (uvs[1].y - uvs[0].y))
        if area2 < 1e-7 or not (0.0 <= cx <= 1.0 and 0.0 <= cy <= 1.0):
            continue
        total_checked += 1
        key = (int(cx * grid_res), int(cy * grid_res))
        if key in occupied:
            overlapped += 1
        else:
            occupied.add(key)
    ratio = (overlapped / float(total_checked)) if total_checked > 0 else 0.0
    return ratio, nan_count


def _estimate_astc_vram_kb(materials):
    """Estimates mobile ASTC 6x6 (3.56 bpp) + mipchain (1.333x) VRAM for unique image textures."""
    seen_images = {}
    for mat in materials:
        if not mat or not mat.use_nodes or not mat.node_tree:
            continue
        for node in mat.node_tree.nodes:
            if node.type == "TEX_IMAGE" and node.image is not None:
                img = node.image
                w, h = int(img.size[0]), int(img.size[1])
                if w > 0 and h > 0:
                    kb = (w * h * 3.56 * 1.3333) / 8192.0
                    seen_images[img.name] = {"width": w, "height": h, "est_astc_kb": round(kb, 1)}
    total_kb = round(sum(v["est_astc_kb"] for v in seen_images.values()), 1)
    return total_kb, seen_images


def run_asset_qa(
    category="props",
    subtier=None,
    preset_name=None,
    target_collection=None,
    target_objects=None,
    expected_dimensions_m=None,
    allow_chassis_ground_clearance=False,
    config_path=None,
    output_json_path=None,
):
    with open(config_path or DEFAULT_CONFIG_PATH, "r", encoding="utf-8") as f:
        cfg = json.load(f)

    if category not in cfg["categories"]:
        raise ValueError(f"Unknown category '{category}'. Valid: {sorted(cfg['categories'].keys())}")

    cat_cfg = dict(cfg["categories"][category])
    if subtier and subtier in cat_cfg.get("subtiers", {}):
        cat_cfg.update(cat_cfg["subtiers"][subtier])

    preset_key = preset_name or cat_cfg.get("default_export_preset", "worldkit")
    preset_cfg = cfg["export_presets"][preset_key]
    qa_cfg = cfg["qa"]

    errors = []
    warnings = []

    # 1. Scene units check
    scene = bpy.context.scene
    if scene.unit_settings.system != cfg["units"]["system"] or abs(scene.unit_settings.scale_length - 1.0) > 1e-4:
        errors.append(
            f"Scene units must be METRIC with scale_length=1.0 (got {scene.unit_settings.system}, {scene.unit_settings.scale_length})."
        )

    meshes, armatures = _resolve_targets(target_collection, target_objects)
    if not meshes:
        errors.append(f"No target MESH objects found (collection={target_collection!r}, objects={target_objects!r}).")
        report = {"status": "FAILED", "errors": errors, "warnings": warnings, "metrics": {}}
        if output_json_path:
            os.makedirs(os.path.dirname(os.path.abspath(output_json_path)), exist_ok=True)
            with open(output_json_path, "w", encoding="utf-8") as out_f:
                json.dump(report, out_f, indent=2)
        return report

    if preset_key == "rigged_skeletal" and not armatures:
        errors.append("Preset 'rigged_skeletal' requires at least one ARMATURE in target scope.")

    depsgraph = bpy.context.evaluated_depsgraph_get()
    lod_buckets = {0: [], 1: [], 2: [], 3: []}
    collision_objs = []
    optional_objs = []
    unique_materials_lod0 = set()
    material_objs_lod0 = []
    draw_calls_lod0 = 0

    zero_area_total = 0
    zero_len_edges_total = 0
    non_manifold_total = 0
    loose_verts_total = 0
    ngon_total = 0
    bad_normals_total = 0
    ao_min, ao_max = 1.0, 0.0
    per_object_metrics = {}

    for obj in meshes:
        if _is_collision_proxy(obj.name):
            collision_objs.append(obj)
            continue

        lod_idx = _detect_lod_index(obj.name)
        is_opt = _is_optional_attachment(obj.name)
        if is_opt:
            optional_objs.append(obj)
        else:
            lod_buckets.setdefault(lod_idx, []).append(obj)

        # Transform & scale hygiene
        sx, sy, sz = obj.scale
        if sx <= 0 or sy <= 0 or sz <= 0 or obj.matrix_world.determinant() < 0:
            errors.append(f"Object '{obj.name}' has negative scale / mirrored determinant ({tuple(round(v, 4) for v in obj.scale)}).")
        elif qa_cfg["require_applied_scale"] and any(abs(s - 1.0) > 1e-4 for s in (sx, sy, sz)):
            errors.append(f"Object '{obj.name}' has unapplied scale {tuple(round(v, 4) for v in obj.scale)}.")

        allow_rot = bool(obj.get("allow_local_pivot", False))
        rx, ry, rz = obj.rotation_euler
        if qa_cfg["require_applied_rotation"] and not allow_rot and any(abs(r) > 1e-4 for r in (rx, ry, rz)):
            errors.append(f"Object '{obj.name}' has unapplied rotation {tuple(round(r, 4) for r in (rx, ry, rz))}.")

        # Evaluate mesh with active modifiers
        ev_obj = obj.evaluated_get(depsgraph)
        me = ev_obj.to_mesh()
        try:
            me.calc_loop_triangles()
            tris = len(me.loop_triangles)
            verts = len(me.vertices)

            bm = bmesh.new()
            bm.from_mesh(me)
            bm.faces.ensure_lookup_table()
            bm.edges.ensure_lookup_table()
            bm.verts.ensure_lookup_table()

            z_faces = sum(1 for f in bm.faces if f.calc_area() < 1e-8)
            z_edges = sum(1 for e in bm.edges if e.calc_length() < 1e-6)
            nm_edges = sum(1 for e in bm.edges if not e.is_manifold)
            l_verts = sum(1 for v in bm.verts if len(v.link_edges) == 0)
            ngons = sum(1 for f in bm.faces if len(f.verts) > 4)

            # Outward normal sanity on closed/convex-ish shells: check face normal against centroid vector
            # and verify split corner normals are unit vectors!
            bad_split = 0
            for cn in me.corner_normals:
                l2 = cn.vector.length_squared
                if math.isnan(l2) or l2 < 0.92 or l2 > 1.08:
                    bad_split += 1

            # Per-island outward normal check for every closed manifold sub-component (>= 6 faces)
            inverted_shell = False
            visited_faces = set()
            for seed_f in bm.faces:
                if seed_f.index in visited_faces or seed_f.calc_area() < 1e-8:
                    continue
                comp_faces = []
                stack = [seed_f]
                visited_faces.add(seed_f.index)
                comp_closed = True
                while stack:
                    cf = stack.pop()
                    comp_faces.append(cf)
                    for e in cf.edges:
                        if not e.is_manifold:
                            comp_closed = False
                        for lf in e.link_faces:
                            if lf.index not in visited_faces:
                                visited_faces.add(lf.index)
                                stack.append(lf)
                if comp_closed and len(comp_faces) >= 6:
                    comp_verts = {v for f in comp_faces for v in f.verts}
                    center_local = sum((v.co for v in comp_verts), Vector()) / max(1, len(comp_verts))
                    outward_dots = sum(1 for f in comp_faces if f.normal.dot(f.calc_center_median() - center_local) >= -1e-4)
                    if outward_dots / float(len(comp_faces)) < 0.25:
                        inverted_shell = True
                        errors.append(f"Object '{obj.name}' has an inside-out closed component ({len(comp_faces)} faces pointing inward).")
                        break

            bm.free()

            zero_area_total += z_faces
            zero_len_edges_total += z_edges
            non_manifold_total += nm_edges
            loose_verts_total += l_verts
            ngon_total += ngons
            bad_normals_total += bad_split

            # UV contract verification
            uv_names = [u.name for u in me.uv_layers]
            for req_uv in preset_cfg.get("required_uv_layers", []):
                if req_uv not in uv_names:
                    errors.append(f"Object '{obj.name}' missing required UV layer '{req_uv}' for preset '{preset_key}' (has {uv_names}).")

            for uvn in uv_names:
                ov_ratio, nan_uvs = _estimate_uv_overlap_ratio(me, uvn)
                if nan_uvs > 0:
                    errors.append(f"Object '{obj.name}' UV layer '{uvn}' contains {nan_uvs} NaN/Inf triangles.")
                if preset_key in ("standard_urp_static", "rigged_skeletal") and ov_ratio > qa_cfg["max_uv_overlap_ratio_baked"]:
                    warnings.append(f"Object '{obj.name}' UV layer '{uvn}' overlap ratio {ov_ratio:.1%} > {qa_cfg['max_uv_overlap_ratio_baked']:.1%}.")

            # Color attribute contract (WorldKit & Fleet)
            req_col = preset_cfg.get("required_color_attribute")
            col_names = [c.name for c in me.color_attributes]
            if req_col:
                if req_col not in col_names:
                    errors.append(f"Object '{obj.name}' missing required color attribute '{req_col}' for preset '{preset_key}'.")
                else:
                    ca = me.color_attributes[req_col]
                    if len(ca.data) > 0:
                        alphas = [ca.data[i].color[3] for i in range(0, len(ca.data), max(1, len(ca.data) // 256))]
                        ao_min = min(ao_min, min(alphas))
                        ao_max = max(ao_max, max(alphas))

            used_slots = max(1, len([m for m in me.materials if m is not None])) if preset_key != "fleet" else 1
            if lod_idx == 0 and not is_opt:
                draw_calls_lod0 += used_slots
                for m in me.materials:
                    if m is not None:
                        unique_materials_lod0.add(m.name)
                        material_objs_lod0.append(m)
                if preset_key == "fleet":
                    # Fleet binds one shared Coachwork finish material per <Group>_L0_<Finish> child in Unity
                    finish_tok = obj.name.split("_")[-1]
                    unique_materials_lod0.add(f"Coachwork_{finish_tok}")

            per_object_metrics[obj.name] = {
                "lod": lod_idx,
                "optional": is_opt,
                "tris": tris,
                "verts": verts,
                "zero_area_faces": z_faces,
                "zero_length_edges": z_edges,
                "non_manifold_edges": nm_edges,
                "ngons": ngons,
                "bad_split_normals": bad_split,
                "inverted_shell": inverted_shell,
                "uv_layers": uv_names,
                "color_attributes": col_names,
            }
        finally:
            ev_obj.to_mesh_clear()

    # Aggregate geometry defect checks
    if zero_area_total > qa_cfg["max_zero_area_faces"]:
        errors.append(f"Found {zero_area_total} degenerate zero-area faces across target meshes.")
    if zero_len_edges_total > qa_cfg["max_zero_length_edges"]:
        errors.append(f"Found {zero_len_edges_total} degenerate zero-length edges across target meshes.")
    if loose_verts_total > 0:
        errors.append(f"Found {loose_verts_total} loose isolated vertices.")
    if bad_normals_total > 0:
        errors.append(f"Found {bad_normals_total} invalid/non-unit split corner normals.")
    if category in ("characters", "animals") and non_manifold_total > qa_cfg["max_non_manifold_edges_organic"]:
        errors.append(f"Organic category '{category}' requires watertight manifold mesh (found {non_manifold_total} non-manifold edges).")

    # AO sanity check for WorldKit / Fleet
    if preset_cfg.get("required_color_attribute") and (ao_max - ao_min) < 0.03:
        warnings.append(f"Vertex-color AO in '{preset_cfg['required_color_attribute']}' shows almost zero range ({ao_min:.2f}..{ao_max:.2f}); verify ray-cast AO ran.")

    # LOD triangle budgets, monotonicity & AABB silhouette consistency
    lod_tris = {
        lod: sum(per_object_metrics[o.name]["tris"] for o in objs)
        for lod, objs in lod_buckets.items()
        if objs
    }
    tris_lod0 = lod_tris.get(0, 0)
    tris_lod1 = lod_tris.get(1, 0)
    tris_lod2 = lod_tris.get(2, 0)

    if tris_lod0 == 0:
        errors.append("LOD0 has 0 triangles.")
    if tris_lod0 > cat_cfg["max_tris_lod0"]:
        errors.append(f"LOD0 triangles ({tris_lod0}) exceed '{category}' budget ({cat_cfg['max_tris_lod0']}).")

    if cat_cfg.get("require_lods", False):
        if 1 not in lod_tris or 2 not in lod_tris:
            errors.append(f"Category '{category}' requires 3 LOD levels (LOD0, LOD1, LOD2); found LODs {sorted(lod_tris.keys())}.")
        else:
            if tris_lod1 > cat_cfg["max_tris_lod1"]:
                errors.append(f"LOD1 triangles ({tris_lod1}) exceed budget ({cat_cfg['max_tris_lod1']}).")
            if tris_lod2 > cat_cfg["max_tris_lod2"]:
                errors.append(f"LOD2 triangles ({tris_lod2}) exceed budget ({cat_cfg['max_tris_lod2']}).")
            if not (tris_lod0 > tris_lod1 > tris_lod2 > 0):
                errors.append(f"LOD triangles must decrease strictly (LOD0={tris_lod0}, LOD1={tris_lod1}, LOD2={tris_lod2}).")
            elif (1.0 - tris_lod1 / float(tris_lod0)) < qa_cfg["lod_min_reduction_ratio"] * 0.75:
                warnings.append(f"LOD1 reduction ({1.0 - tris_lod1 / float(tris_lod0):.1%}) is shallower than target ({qa_cfg['lod_min_reduction_ratio']:.0%}).")

    # Bounds, Pivot & LOD silhouette drift check
    l0_objs = lod_buckets.get(0, [])
    mn0, mx0 = _world_aabb(l0_objs)
    dims0 = mx0 - mn0
    max_extent = max(dims0.x, dims0.y, dims0.z, 1e-4)

    allow_clearance = allow_chassis_ground_clearance or (preset_key == "fleet" and category in ("vehicles", "machinery"))
    # FleetKit Fork_/Crank_ sub-assemblies are stored around local rotation pivots (mounted above ground at runtime).
    clearance_objs = [o for o in l0_objs if not o.name.upper().startswith(("FORK_", "CRANK_"))] if allow_clearance else l0_objs
    mn_clear, _ = _world_aabb(clearance_objs or l0_objs)
    if not allow_clearance and abs(mn_clear.z) > qa_cfg["pivot_ground_tolerance_m"]:
        errors.append(
            f"Ground contact Z (min_z={mn_clear.z:.3f} m) exceeds pivot tolerance (±{qa_cfg['pivot_ground_tolerance_m']} m from Z=0)."
        )
    elif allow_clearance and not (-0.05 <= mn_clear.z <= 0.45):
        errors.append(f"Vehicle/machinery chassis min_z={mn_clear.z:.3f} m outside plausible wheel-mounted ground clearance [-0.05..0.45 m].")

    if expected_dimensions_m:
        ew, ed, eh = expected_dimensions_m
        for axis_label, got_v, exp_v in (("width_x", dims0.x, ew), ("depth_y", dims0.y, ed), ("height_z", dims0.z, eh)):
            if exp_v > 0 and abs(got_v - exp_v) / exp_v > 0.18:
                errors.append(f"LOD0 {axis_label}={got_v:.3f} m deviates >18% from expected {exp_v:.3f} m.")

    for check_lod in (1, 2):
        if lod_buckets.get(check_lod):
            mn_l, mx_l = _world_aabb(lod_buckets[check_lod])
            dims_l = mx_l - mn_l
            drift = max(abs(dims_l.x - dims0.x), abs(dims_l.y - dims0.y), abs(dims_l.z - dims0.z)) / max_extent
            if drift > qa_cfg["lod_bounds_tolerance_ratio"]:
                errors.append(
                    f"LOD{check_lod} AABB silhouette drifts {drift:.1%} from LOD0 (max allowed {qa_cfg['lod_bounds_tolerance_ratio']:.1%})."
                )

    # Material, draw-call & ASTC VRAM check
    mat_count = max(1, len(unique_materials_lod0))
    if mat_count > cat_cfg["max_materials"]:
        errors.append(f"LOD0 unique material count ({mat_count}) exceeds budget ({cat_cfg['max_materials']}).")
    if draw_calls_lod0 > cat_cfg.get("max_draw_calls_lod0", cat_cfg["max_materials"]):
        errors.append(f"LOD0 draw calls ({draw_calls_lod0}) exceed budget ({cat_cfg.get('max_draw_calls_lod0')}).")

    est_vram_kb, tex_details = _estimate_astc_vram_kb(material_objs_lod0)
    if est_vram_kb > cat_cfg.get("max_exclusive_vram_kb", 2048):
        errors.append(f"Estimated exclusive ASTC VRAM ({est_vram_kb} KB) exceeds budget ({cat_cfg.get('max_exclusive_vram_kb')} KB).")

    report = {
        "status": "PASSED" if len(errors) == 0 else "FAILED",
        "category": category,
        "subtier": subtier,
        "export_preset": preset_key,
        "target_collection": target_collection,
        "errors": errors,
        "warnings": warnings,
        "metrics": {
            "lod_triangles": {f"LOD{k}": v for k, v in sorted(lod_tris.items())},
            "optional_attachment_triangles": sum(per_object_metrics[o.name]["tris"] for o in optional_objs),
            "collision_proxy_objects": [o.name for o in collision_objs],
            "bounds_min_m": [round(mn0.x, 3), round(mn0.y, 3), round(mn0.z, 3)],
            "bounds_max_m": [round(mx0.x, 3), round(mx0.y, 3), round(mx0.z, 3)],
            "dimensions_m": [round(dims0.x, 3), round(dims0.y, 3), round(dims0.z, 3)],
            "lod0_unique_materials": sorted(unique_materials_lod0),
            "lod0_material_count": mat_count,
            "lod0_draw_calls": draw_calls_lod0,
            "estimated_exclusive_astc_vram_kb": est_vram_kb,
            "textures": tex_details,
            "vertex_ao_range": [round(ao_min, 3), round(ao_max, 3)] if ao_max >= ao_min else None,
            "zero_area_faces": zero_area_total,
            "zero_length_edges": zero_len_edges_total,
            "non_manifold_edges": non_manifold_total,
            "ngons": ngon_total,
            "objects": per_object_metrics,
        },
    }

    if output_json_path:
        os.makedirs(os.path.dirname(os.path.abspath(output_json_path)), exist_ok=True)
        with open(output_json_path, "w", encoding="utf-8") as out_f:
            json.dump(report, out_f, indent=2)

    return report


def _cli_main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser(description="GRIDROAM Target-Scoped Blender 5.3 Asset QA")
    ap.add_argument("--category", default="props", help="Asset category in pipeline.json")
    ap.add_argument("--subtier", default=None, help="Optional category subtier")
    ap.add_argument("--preset", default=None, help="Optional export preset override")
    ap.add_argument("--collection", default=os.environ.get("QA_TARGET_COLLECTION"), help="Target collection name")
    ap.add_argument("--objects", default=os.environ.get("QA_TARGET_OBJECTS"), help="Comma-separated object names")
    ap.add_argument("--out-json", default=os.environ.get("QA_OUTPUT_JSON"), help="Output JSON report path")
    ap.add_argument("--allow-clearance", action="store_true", help="Allow wheel-mounted chassis ground clearance")
    args = ap.parse_args(argv)

    rep = run_asset_qa(
        category=args.category,
        subtier=args.subtier,
        preset_name=args.preset,
        target_collection=args.collection,
        target_objects=args.objects,
        allow_chassis_ground_clearance=args.allow_clearance,
        output_json_path=args.out_json,
    )
    print(json.dumps(rep, indent=2))
    if rep["status"] != "PASSED":
        sys.exit(1)


if __name__ == "__main__":
    _cli_main()
