"""GRIDROAM Non-Destructive Studio Orthographic Clay & Gameplay-Camera PBR QA Renderer.

Produces two 2x2 contact sheets (1600x1200 PNG) without mutating the user's scene:
  1. qa_clay_ortho.png   : Front Ortho, Right Side Ortho, Rear Ortho, and 3/4 Perspective Neutral Clay
                           (uses view_layer.material_override so real materials are untouched!).
  2. qa_pbr_gameplay.png : 3/4 Hero PBR, Focal Close-Up PBR, Actual GRIDROAM 58-deg FOV Gameplay Camera
                           Distance render, and 3/4 Clay + Charcoal Wireframe topology overlay.

Automatically hides _LOD1/_LOD2 (and Fleet _L1_/_L2_ + optional Aero1/Aero2 bodykits) during LOD0 visual
renders so stacked LOD meshes at the origin never Z-fight, then restores exact scene state in `finally`.
"""
import argparse
import json
import math
import os
import sys
import tempfile
import bpy
from mathutils import Vector


def _is_secondary_lod_or_kit(name):
    u = name.upper()
    if any(tok in u for tok in ("_LOD1", "_LOD2", "_LOD3", "_L1_", "_L2_", "_L3_")):
        return True
    if u.startswith(("UCX_", "AERO1_", "AERO2_")) or u.endswith("_COL"):
        return True
    return False


def _collect_lod0_targets(target_collection=None, target_objects=None):
    if target_objects:
        names = set(target_objects) if isinstance(target_objects, (list, tuple, set)) else {
            s.strip() for s in str(target_objects).split(",") if s.strip()
        }
        pool = [bpy.data.objects[n] for n in sorted(names) if n in bpy.data.objects]
    elif target_collection:
        col = bpy.data.collections.get(target_collection)
        if col is None:
            raise ValueError(f"QA render collection '{target_collection}' not found.")
        pool = list(col.all_objects)
    else:
        pool = [o for o in bpy.context.scene.objects if not o.name.startswith("_QA_")]

    meshes = [o for o in pool if o.type == "MESH" and not o.name.startswith("_QA_")]
    lod0 = [o for o in meshes if not _is_secondary_lod_or_kit(o.name)]
    return lod0 if lod0 else meshes, meshes


def _compute_world_bounds(objs):
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))
    count = 0
    for o in objs:
        if o.type != "MESH" or o.data is None:
            continue
        mw = o.matrix_world
        for v in o.data.vertices:
            p = mw @ v.co
            min_v.x = min(min_v.x, p.x)
            min_v.y = min(min_v.y, p.y)
            min_v.z = min(min_v.z, p.z)
            max_v.x = max(max_v.x, p.x)
            max_v.y = max(max_v.y, p.y)
            max_v.z = max(max_v.z, p.z)
            count += 1
    if count == 0:
        return Vector((-0.5, -0.5, 0.0)), Vector((0.5, 0.5, 1.0))
    return min_v, max_v


def _make_clay_material(name="_QA_MatteClay", base_rgba=(0.56, 0.54, 0.50, 1.0), roughness=0.72):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf:
        bsdf.inputs["Base Color"].default_value = base_rgba
        bsdf.inputs["Roughness"].default_value = roughness
        if "Metallic" in bsdf.inputs:
            bsdf.inputs["Metallic"].default_value = 0.0
    return mat


def _make_wire_material(name="_QA_WireCharcoal"):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (0.04, 0.05, 0.06, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.45
    return mat


def _aim_camera(cam_obj, eye, target):
    cam_obj.location = Vector(eye)
    direction = Vector(target) - Vector(eye)
    if direction.length_squared < 1e-9:
        direction = Vector((0.0, -1.0, 0.0))
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def _compose_2x2_png(tile_paths, out_path, tile_w, tile_h):
    """Composites 4 equal PNG tiles [top-left, top-right, bottom-left, bottom-right] into one 2x2 PNG using bpy.data.images."""
    out_w, out_h = tile_w * 2, tile_h * 2
    canvas = [0.10, 0.11, 0.13, 1.0] * (out_w * out_h)
    loaded = []
    try:
        for tp in tile_paths:
            img = bpy.data.images.load(tp, check_existing=False)
            loaded.append(img)

        offsets = [
            (0, tile_h),       # top-left (Blender image origin is bottom-left!)
            (tile_w, tile_h),  # top-right
            (0, 0),            # bottom-left
            (tile_w, 0),       # bottom-right
        ]
        for img, (ox, oy) in zip(loaded, offsets):
            px = list(img.pixels)
            iw, ih = img.size[0], img.size[1]
            copy_w = min(iw, tile_w)
            copy_h = min(ih, tile_h)
            for row in range(copy_h):
                src_start = row * iw * 4
                dst_start = ((oy + row) * out_w + ox) * 4
                canvas[dst_start:dst_start + copy_w * 4] = px[src_start:src_start + copy_w * 4]

        # Draw 2px crisp divider crosshairs so tiles read cleanly
        border_px = [0.22, 0.24, 0.28, 1.0]
        for y in range(out_h):
            for x in (tile_w - 1, tile_w):
                idx = (y * out_w + x) * 4
                canvas[idx:idx + 4] = border_px
        for y in (tile_h - 1, tile_h):
            for x in range(out_w):
                idx = (y * out_w + x) * 4
                canvas[idx:idx + 4] = border_px

        os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
        comp = bpy.data.images.new("_QA_CompositeSheet", width=out_w, height=out_h, alpha=True)
        comp.pixels.foreach_set(canvas)
        comp.filepath_raw = os.path.abspath(out_path)
        comp.file_format = "PNG"
        comp.save()
        bpy.data.images.remove(comp)
    finally:
        for img in loaded:
            if img.name in bpy.data.images:
                bpy.data.images.remove(img)


def render_qa_sheets(
    out_dir,
    front_axis="+Y",
    target_collection=None,
    target_objects=None,
    tile_w=800,
    tile_h=600,
    gameplay_distance_m=None,
):
    """Renders qa_clay_ortho.png and qa_pbr_gameplay.png into out_dir without altering scene state."""
    scene = bpy.context.scene
    view_layer = bpy.context.view_layer
    lod0_objs, all_target_meshes = _collect_lod0_targets(target_collection, target_objects)
    if not lod0_objs:
        raise RuntimeError("No target mesh objects found for studio_qa_render.")

    # Snapshot full scene state for strict non-destructive restoration
    saved = {
        "camera": scene.camera,
        "engine": scene.render.engine,
        "res_x": scene.render.resolution_x,
        "res_y": scene.render.resolution_y,
        "res_pct": scene.render.resolution_percentage,
        "filepath": scene.render.filepath,
        "file_format": scene.render.image_settings.file_format,
        "color_mode": scene.render.image_settings.color_mode,
        "film_transparent": scene.render.film_transparent,
        "mat_override": view_layer.material_override,
        "world": scene.world,
        "hide_render": {o.name: o.hide_render for o in scene.objects},
        "camera_name": scene.camera.name if scene.camera else None,
        "world_name": scene.world.name if scene.world else None,
    }

    tmp_col = bpy.data.collections.new("_QA_STUDIO_TMP")
    tmp_col_name = tmp_col.name
    scene.collection.children.link(tmp_col)
    created_obj_names = []
    created_mesh_names = []
    created_light_names = []
    created_cam_names = []
    created_mat_names = []
    created_world_names = []

    try:
        # Hide non-LOD0 meshes & unrelated scene objects during isolated studio render
        lod0_set = set(lod0_objs)
        for o in scene.objects:
            if o.users_collection and tmp_col in o.users_collection:
                continue
            o.hide_render = o not in lod0_set

        mn, mx = _compute_world_bounds(lod0_objs)
        center = (mn + mx) * 0.5
        size = mx - mn
        span_xy = max(size.x, size.y, 0.4)
        max_dim = max(size.x, size.y, size.z, 0.5)

        # Forward direction in Blender (+Y for WorldKit/Props/Environment; -Y for Fleet u2b / Rigged)
        fwd = Vector((0.0, 1.0, 0.0)) if front_axis == "+Y" else Vector((0.0, -1.0, 0.0))
        right = Vector((1.0, 0.0, 0.0)) if front_axis == "+Y" else Vector((-1.0, 0.0, 0.0))
        up = Vector((0.0, 0.0, 1.0))

        # Neutral studio ground catcher disc & soft studio world lighting
        world = bpy.data.worlds.new("_QA_StudioWorld")
        created_world_names.append(world.name)
        world.use_nodes = True
        bg = next((n for n in world.node_tree.nodes if n.type == "BACKGROUND"), None)
        if bg:
            bg.inputs[0].default_value = (0.17, 0.19, 0.22, 1.0)
            bg.inputs[1].default_value = 0.85
        scene.world = world

        ground_me = bpy.data.meshes.new("_QA_GroundMesh")
        created_mesh_names.append(ground_me.name)
        gr = max_dim * 2.6
        gz = mn.z - 0.004
        ground_me.from_pydata(
            [(center.x - gr, center.y - gr, gz), (center.x + gr, center.y - gr, gz),
             (center.x + gr, center.y + gr, gz), (center.x - gr, center.y + gr, gz)],
            [], [(0, 1, 2, 3)]
        )
        ground_mat = _make_clay_material("_QA_GroundMat", base_rgba=(0.20, 0.21, 0.24, 1.0), roughness=0.88)
        created_mat_names.append(ground_mat.name)
        ground_me.materials.append(ground_mat)
        ground_ob = bpy.data.objects.new("_QA_Ground", ground_me)
        tmp_col.objects.link(ground_ob)
        created_obj_names.append(ground_ob.name)

        # Calibrated 3-point neutral studio lighting (Key sun + Cool sky fill + Rim)
        key_specs = [
            ("_QA_KeySun", "SUN", 3.4, (1.0, 0.97, 0.92), center + fwd * max_dim * 2.0 + right * max_dim * 1.4 + up * max_dim * 2.4),
            ("_QA_FillSun", "SUN", 1.15, (0.82, 0.89, 1.0), center + fwd * max_dim * 1.5 - right * max_dim * 2.1 + up * max_dim * 1.3),
            ("_QA_RimSun", "SUN", 1.45, (0.95, 0.96, 1.0), center - fwd * max_dim * 2.2 - right * max_dim * 0.8 + up * max_dim * 1.9),
        ]
        for lname, ltype, energy, col_rgb, lpos in key_specs:
            ld = bpy.data.lights.new(lname, type=ltype)
            ld.energy = energy
            ld.color = col_rgb
            if hasattr(ld, "angle"):
                ld.angle = math.radians(4.5)
            created_light_names.append(ld.name)
            lo = bpy.data.objects.new(lname, ld)
            tmp_col.objects.link(lo)
            created_obj_names.append(lo.name)
            _aim_camera(lo, lpos, center)

        cam_data = bpy.data.cameras.new("_QA_Camera")
        cam_data.clip_start = 0.04
        cam_data.clip_end = max(500.0, max_dim * 30.0)
        created_cam_names.append(cam_data.name)
        cam_obj = bpy.data.objects.new("_QA_Camera", cam_data)
        tmp_col.objects.link(cam_obj)
        created_obj_names.append(cam_obj.name)
        scene.camera = cam_obj

        # Use EEVEE in Blender 5.3 for fast, deterministic PBR + shadow studio QA
        avail_engines = {e.identifier for e in scene.render.bl_rna.properties["engine"].enum_items}
        scene.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in avail_engines else (
            "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in avail_engines else "CYCLES"
        )
        scene.render.resolution_x = tile_w
        scene.render.resolution_y = tile_h
        scene.render.resolution_percentage = 100
        scene.render.film_transparent = False
        scene.render.image_settings.file_format = "PNG"
        scene.render.image_settings.color_mode = "RGBA"

        clay_mat = _make_clay_material("_QA_MatteClay", base_rgba=(0.60, 0.58, 0.55, 1.0), roughness=0.68)
        wire_mat = _make_wire_material("_QA_WireCharcoal")
        created_mat_names.extend([clay_mat.name, wire_mat.name])

        aspect = float(tile_w) / float(tile_h)
        dist = max_dim * 2.4

        def set_ortho(view_w, view_h):
            cam_data.type = "ORTHO"
            cam_data.ortho_scale = max(view_w, view_h * aspect) * 1.24

        def set_persp(fov_deg=45.0):
            cam_data.type = "PERSP"
            cam_data.lens_unit = "FOV"
            cam_data.angle = math.radians(fov_deg)

        with tempfile.TemporaryDirectory(prefix="gridroam_qa_") as tmpdir:
            # ---------------- SHEET 1: Orthographic + 3/4 Neutral Clay ----------------
            view_layer.material_override = clay_mat
            clay_tiles = []

            # Tile 1: True Front Orthographic
            set_ortho(size.x, size.z)
            _aim_camera(cam_obj, center + fwd * dist, center)
            p1 = os.path.join(tmpdir, "c1_front_ortho.png")
            scene.render.filepath = p1
            bpy.ops.render.render(write_still=True)
            clay_tiles.append(p1)

            # Tile 2: True Right Side Orthographic
            set_ortho(size.y, size.z)
            _aim_camera(cam_obj, center + right * dist, center)
            p2 = os.path.join(tmpdir, "c2_right_ortho.png")
            scene.render.filepath = p2
            bpy.ops.render.render(write_still=True)
            clay_tiles.append(p2)

            # Tile 3: True Rear Orthographic
            set_ortho(size.x, size.z)
            _aim_camera(cam_obj, center - fwd * dist, center)
            p3 = os.path.join(tmpdir, "c3_rear_ortho.png")
            scene.render.filepath = p3
            bpy.ops.render.render(write_still=True)
            clay_tiles.append(p3)

            # Tile 4: 3/4 Perspective Clay (bevel/silhouette readability check)
            set_persp(42.0)
            q_dir = (fwd * 0.80 + right * 0.62 + up * 0.36).normalized()
            _aim_camera(cam_obj, center + q_dir * (max_dim * 1.62), center + up * (size.z * 0.03))
            p4 = os.path.join(tmpdir, "c4_3q_clay.png")
            scene.render.filepath = p4
            bpy.ops.render.render(write_still=True)
            clay_tiles.append(p4)

            clay_sheet_path = os.path.join(out_dir, "qa_clay_ortho.png")
            _compose_2x2_png(clay_tiles, clay_sheet_path, tile_w, tile_h)

            # ---------------- SHEET 2: PBR + Focal + 58-deg Gameplay Camera + Wireframe ----------------
            view_layer.material_override = None
            pbr_tiles = []

            # Ensure Fleet / vertex-color objects without material slots get a temporary vertex-color PBR preview material!
            temp_assigned = []
            fleet_prev_mat = bpy.data.materials.new("_QA_VertexColPreview")
            created_mat_names.append(fleet_prev_mat.name)
            fleet_prev_mat.use_nodes = True
            nt = fleet_prev_mat.node_tree
            bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
            vc_node = nt.nodes.new("ShaderNodeVertexColor")
            vc_node.layer_name = "Col"
            mul_node = nt.nodes.new("ShaderNodeMix")
            mul_node.data_type = "RGBA"
            mul_node.blend_type = "MULTIPLY"
            mul_node.inputs[0].default_value = 1.0
            rgba_in = [i for i in mul_node.inputs if i.type == "RGBA"]
            rgba_out = next(o for o in mul_node.outputs if o.type == "RGBA")
            nt.links.new(vc_node.outputs["Color"], rgba_in[0])
            nt.links.new(vc_node.outputs["Alpha"], rgba_in[1])
            nt.links.new(rgba_out, bsdf.inputs["Base Color"])
            bsdf.inputs["Roughness"].default_value = 0.28
            bsdf.inputs["Metallic"].default_value = 0.35

            for o in lod0_objs:
                if len(o.data.materials) == 0 and len(o.data.color_attributes) > 0:
                    o.data.materials.append(fleet_prev_mat)
                    temp_assigned.append(o)

            try:
                # Tile 1: 3/4 Hero PBR
                set_persp(42.0)
                _aim_camera(cam_obj, center + q_dir * (max_dim * 1.62), center + up * (size.z * 0.03))
                b1 = os.path.join(tmpdir, "p1_3q_pbr.png")
                scene.render.filepath = b1
                bpy.ops.render.render(write_still=True)
                pbr_tiles.append(b1)

                # Tile 2: Front-Quarter Focal Close-Up PBR
                set_persp(38.0)
                focal_target = Vector((center.x, center.y, mn.z + size.z * 0.48)) + fwd * (span_xy * 0.18)
                focal_dir = (fwd * 0.88 + right * 0.36 + up * 0.16).normalized()
                _aim_camera(cam_obj, focal_target + focal_dir * (max_dim * 0.92), focal_target)
                b2 = os.path.join(tmpdir, "p2_closeup_pbr.png")
                scene.render.filepath = b2
                bpy.ops.render.render(write_still=True)
                pbr_tiles.append(b2)

                # Tile 3: Actual GRIDROAM Third-Person Gameplay Camera (58-deg FOV, 15-deg pitch, realistic street distance)
                set_persp(58.0)
                gp_dist = gameplay_distance_m or max(6.2, min(16.5, max_dim * 1.75 + 3.2))
                pitch_rad = math.radians(15.0)
                gp_dir = ((fwd * 0.82 + right * 0.57).normalized() * math.cos(pitch_rad) + up * math.sin(pitch_rad)).normalized()
                gp_look = Vector((center.x, center.y, mn.z + min(1.85, size.z * 0.48)))
                _aim_camera(cam_obj, gp_look + gp_dir * gp_dist, gp_look)
                b3 = os.path.join(tmpdir, "p3_gameplay_58fov.png")
                scene.render.filepath = b3
                bpy.ops.render.render(write_still=True)
                pbr_tiles.append(b3)
            finally:
                for o in temp_assigned:
                    o.data.materials.clear()

            # Tile 4: 3/4 Clay + Wireframe Topology Overlay
            view_layer.material_override = None
            wire_clones = []
            orig_mats = {}
            try:
                for o in lod0_objs:
                    orig_mats[o] = list(o.data.materials)
                    o.data.materials.clear()
                    o.data.materials.append(clay_mat)

                    w_me = o.data.copy()
                    created_mesh_names.append(w_me.name)
                    w_me.materials.clear()
                    w_me.materials.append(wire_mat)
                    w_ob = bpy.data.objects.new(f"_QA_Wire_{o.name}", w_me)
                    w_ob.matrix_world = o.matrix_world.copy()
                    mod = w_ob.modifiers.new("QAWire", type="WIREFRAME")
                    mod.thickness = max(0.0025, min(0.018, max_dim * 0.0022))
                    mod.use_replace = True
                    mod.use_even_offset = False
                    tmp_col.objects.link(w_ob)
                    created_obj_names.append(w_ob.name)
                    wire_clones.append(w_ob.name)

                set_persp(42.0)
                _aim_camera(cam_obj, center + q_dir * (max_dim * 1.62), center + up * (size.z * 0.03))
                b4 = os.path.join(tmpdir, "p4_wire_topology.png")
                scene.render.filepath = b4
                bpy.ops.render.render(write_still=True)
                pbr_tiles.append(b4)
            finally:
                for o, mats in orig_mats.items():
                    o.data.materials.clear()
                    for m in mats:
                        o.data.materials.append(m)
                for wn in wire_clones:
                    if wn in bpy.data.objects:
                        bpy.data.objects.remove(bpy.data.objects[wn], do_unlink=True)

            pbr_sheet_path = os.path.join(out_dir, "qa_pbr_gameplay.png")
            _compose_2x2_png(pbr_tiles, pbr_sheet_path, tile_w, tile_h)

        return {
            "status": "RENDERED",
            "clay_ortho_sheet": os.path.abspath(clay_sheet_path),
            "pbr_gameplay_sheet": os.path.abspath(pbr_sheet_path),
            "lod0_objects_rendered": [o.name for o in lod0_objs],
            "bounds_min_m": [round(v, 3) for v in mn],
            "bounds_max_m": [round(v, 3) for v in mx],
            "dimensions_m": [round(v, 3) for v in size],
        }
    finally:
        # Strict full restoration of scene state & purge of temporary studio blocks
        view_layer.material_override = saved["mat_override"]
        scene.camera = bpy.data.objects.get(saved["camera_name"]) if saved["camera_name"] else None
        scene.render.engine = saved["engine"]
        scene.render.resolution_x = saved["res_x"]
        scene.render.resolution_y = saved["res_y"]
        scene.render.resolution_percentage = saved["res_pct"]
        scene.render.filepath = saved["filepath"]
        scene.render.image_settings.file_format = saved["file_format"]
        scene.render.image_settings.color_mode = saved["color_mode"]
        scene.render.film_transparent = saved["film_transparent"]
        scene.world = bpy.data.worlds.get(saved["world_name"]) if saved["world_name"] else None

        for oname, hr in saved["hide_render"].items():
            if oname in bpy.data.objects:
                bpy.data.objects[oname].hide_render = hr

        for oname in created_obj_names:
            if oname in bpy.data.objects:
                bpy.data.objects.remove(bpy.data.objects[oname], do_unlink=True)
        if tmp_col_name in bpy.data.collections:
            bpy.data.collections.remove(bpy.data.collections[tmp_col_name])
        for mname in created_mesh_names:
            if mname in bpy.data.meshes:
                bpy.data.meshes.remove(bpy.data.meshes[mname])
        for lname in created_light_names:
            if lname in bpy.data.lights:
                bpy.data.lights.remove(bpy.data.lights[lname])
        for cname in created_cam_names:
            if cname in bpy.data.cameras:
                bpy.data.cameras.remove(bpy.data.cameras[cname])
        for matname in created_mat_names:
            if matname in bpy.data.materials:
                bpy.data.materials.remove(bpy.data.materials[matname])
        for wname in created_world_names:
            if wname in bpy.data.worlds:
                bpy.data.worlds.remove(bpy.data.worlds[wname])


def _cli_main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser(description="GRIDROAM Studio Orthographic Clay & Gameplay PBR QA Renderer")
    ap.add_argument("--out-dir", required=True, help="Directory for qa_clay_ortho.png & qa_pbr_gameplay.png")
    ap.add_argument("--front-axis", default="+Y", choices=["+Y", "-Y"], help="Asset forward axis in Blender")
    ap.add_argument("--collection", default=os.environ.get("QA_RENDER_COLLECTION"), help="Target collection")
    ap.add_argument("--objects", default=os.environ.get("QA_RENDER_OBJECTS"), help="Comma-separated object names")
    ap.add_argument("--gameplay-dist", type=float, default=None, help="Optional gameplay camera distance (m)")
    args = ap.parse_args(argv)
    res = render_qa_sheets(
        out_dir=args.out_dir,
        front_axis=args.front_axis,
        target_collection=args.collection,
        target_objects=args.objects,
        gameplay_distance_m=args.gameplay_dist,
    )
    print(json.dumps(res, indent=2))


if __name__ == "__main__":
    _cli_main()
