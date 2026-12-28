"""GRIDROAM Preset-Driven Non-Destructive Blender 5.3 -> Unity FBX Exporter.

Supports the 4 empirically verified GRIDROAM FBX presets from Tools/BlenderPipeline/config/pipeline.json:
  - worldkit            (+Y front, +Z up -> axis_forward='Z',  axis_up='Y', bake_space_transform=True)
  - fleet               (u2b coords      -> axis_forward='-Z', axis_up='Y', bake_space_transform=False)
  - standard_urp_static (+Y front, +Z up -> axis_forward='Z',  axis_up='Y', bake_space_transform=True, FACE smooth, tspace)
  - rigged_skeletal     (Armature + Mesh -> axis_forward='-Z', axis_up='Y', bake_space_transform=False, FBX_SCALE_NONE)

Can be imported as a module (`export_asset_fbx(...)`) or executed via Blender CLI (`-- --preset worldkit --out ...`).
Never mutates open user scene state: restores selection, active object, and visibility in `try/finally`.
"""
import argparse
import json
import os
import sys
import bpy


PIPELINE_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DEFAULT_CONFIG_PATH = os.path.join(PIPELINE_ROOT, "config", "pipeline.json")


def load_pipeline_config(config_path=None):
    path = config_path or DEFAULT_CONFIG_PATH
    with open(path, "r", encoding="utf-8") as f:
        return json.load(f)


def _resolve_target_objects(target_collection=None, target_objects=None, allowed_types=None):
    allowed = set(allowed_types or ("MESH", "ARMATURE"))
    if target_objects:
        names = set(target_objects) if isinstance(target_objects, (list, tuple, set)) else {
            s.strip() for s in str(target_objects).split(",") if s.strip()
        }
        objs = [bpy.data.objects[n] for n in sorted(names) if n in bpy.data.objects]
    elif target_collection:
        col = bpy.data.collections.get(target_collection)
        if col is None:
            raise ValueError(f"Export target collection '{target_collection}' not found.")
        objs = list(col.all_objects)
    else:
        objs = [
            o for o in bpy.context.scene.objects
            if not o.name.startswith("_QA_") and not (o.users_collection and any(c.name.startswith("_QA_") for c in o.users_collection))
        ]
    filtered = [o for o in objs if o.type in allowed and not o.name.startswith("_QA_")]
    filtered.sort(key=lambda o: o.name)
    return filtered


def _order_mesh_faces_by_material(mesh):
    """Ensures polygon indices are grouped deterministically by material_index when >1 material slots exist."""
    if len(mesh.materials) <= 1 or len(mesh.polygons) <= 1:
        return False
    mats = [p.material_index for p in mesh.polygons]
    if mats == sorted(mats):
        return False
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.faces.sort(key=lambda f: f.material_index)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    return True


def export_asset_fbx(
    out_fbx_path,
    preset_name="worldkit",
    target_collection=None,
    target_objects=None,
    config_path=None,
):
    cfg = load_pipeline_config(config_path)
    presets = cfg.get("export_presets", {})
    if preset_name not in presets:
        raise ValueError(f"Unknown FBX export preset '{preset_name}'. Valid presets: {sorted(presets.keys())}")

    preset = presets[preset_name]
    fbx_cfg = dict(preset["fbx_settings"])
    order_by_mat = bool(fbx_cfg.pop("order_faces_by_material", False))
    obj_types = set(fbx_cfg.get("object_types", ["MESH"]))
    fbx_cfg["object_types"] = obj_types

    targets = _resolve_target_objects(target_collection, target_objects, obj_types)
    if not targets:
        raise RuntimeError(
            f"No exportable objects of types {sorted(obj_types)} found for preset '{preset_name}' "
            f"(collection={target_collection!r}, objects={target_objects!r})."
        )

    has_armature = any(o.type == "ARMATURE" for o in targets)
    if has_armature and fbx_cfg.get("bake_space_transform", False):
        raise ValueError(
            f"Refusing to export armature with bake_space_transform=True in preset '{preset_name}': "
            "this corrupts bone axes in Unity."
        )

    prev_selected = [o for o in bpy.context.scene.objects if o.select_get()]
    prev_active = bpy.context.view_layer.objects.active
    prev_hide = {o: (o.hide_viewport, o.hide_get()) for o in targets}

    try:
        if order_by_mat:
            for o in targets:
                if o.type == "MESH" and o.data is not None:
                    _order_mesh_faces_by_material(o.data)

        for o in bpy.context.scene.objects:
            o.select_set(False)

        for o in targets:
            o.hide_viewport = False
            o.hide_set(False)
            o.select_set(True)

        bpy.context.view_layer.objects.active = targets[0]
        os.makedirs(os.path.dirname(os.path.abspath(out_fbx_path)), exist_ok=True)

        valid_props = set(bpy.ops.export_scene.fbx.get_rna_type().properties.keys())
        kwargs = {"filepath": os.path.abspath(out_fbx_path)}
        for k, v in fbx_cfg.items():
            if k in valid_props:
                kwargs[k] = v

        result = bpy.ops.export_scene.fbx(**kwargs)
        if "FINISHED" not in result:
            raise RuntimeError(f"Blender FBX export operator returned {result} for {out_fbx_path}")

        return {
            "status": "EXPORTED",
            "filepath": os.path.abspath(out_fbx_path),
            "preset": preset_name,
            "exported_objects": [o.name for o in targets],
            "file_size_bytes": os.path.getsize(os.path.abspath(out_fbx_path)),
        }
    finally:
        for o in bpy.context.scene.objects:
            o.select_set(False)
        for o, (hv, hg) in prev_hide.items():
            if o.name in bpy.data.objects:
                o.hide_viewport = hv
                o.hide_set(hg)
        for o in prev_selected:
            if o.name in bpy.data.objects:
                o.select_set(True)
        if prev_active and prev_active.name in bpy.data.objects:
            bpy.context.view_layer.objects.active = prev_active


def _cli_main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser(description="GRIDROAM preset-driven FBX exporter")
    ap.add_argument("--out", required=True, help="Output .fbx file path")
    ap.add_argument("--preset", default="worldkit", help="Export preset name in pipeline.json")
    ap.add_argument("--collection", default=os.environ.get("EXPORT_TARGET_COLLECTION"), help="Target collection name")
    ap.add_argument("--objects", default=os.environ.get("EXPORT_TARGET_OBJECTS"), help="Comma-separated object names")
    ap.add_argument("--config", default=None, help="Optional pipeline.json override")
    args = ap.parse_args(argv)
    info = export_asset_fbx(
        out_fbx_path=args.out,
        preset_name=args.preset,
        target_collection=args.collection,
        target_objects=args.objects,
        config_path=args.config,
    )
    print(json.dumps(info, indent=2))


if __name__ == "__main__":
    _cli_main()
