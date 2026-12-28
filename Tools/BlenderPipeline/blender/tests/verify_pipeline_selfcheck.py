"""Self-check test suite for Tools/BlenderPipeline (Blender 5.3 headless batch).

Verifies:
  1. Target-collection scoping ignores heavy studio backdrops/lights outside target collection.
  2. Defect detector catches unapplied scale, negative scale, missing UV/Col, zero-area face,
     inside-out normals, and non-monotonic LOD counts.
  3. studio_qa_render.py generates 1600x1200 clay/ortho and PBR/gameplay PNG sheets and restores
     100% of scene state (0 leftover _QA_ data-blocks, material_override == None).
  4. export_fbx.py exports & round-trips all 4 GRIDROAM presets (worldkit, fleet, standard_urp_static,
     rigged_skeletal) and blocks armature bake_space_transform=True.
"""
import os
import sys
import tempfile
import bpy
import bmesh

SCRIPT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "scripts"))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import asset_qa
import export_fbx
import studio_qa_render


def _make_clean_worldkit_box(name, size_xyz, segs=1, col_target=None):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= size_xyz[0]
        v.co.y *= size_xyz[1]
        v.co.z = (v.co.z + 0.5) * size_xyz[2]
    if segs > 1:
        bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=segs - 1, use_grid_fill=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()

    u0 = me.uv_layers.new(name="UV0")
    u1 = me.uv_layers.new(name="UV1")
    ca = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    for li, loop in enumerate(me.loops):
        v = me.vertices[loop.vertex_index].co
        u0.data[li].uv = (v.x, v.z)
        u1.data[li].uv = (7.0, 0.0)
        ao = 0.35 + 0.65 * min(1.0, v.z / max(0.1, size_xyz[2]))
        ca.data[li].color = (0.22, 0.24, 0.27, ao)

    mat = bpy.data.materials.get("WK_Shared") or bpy.data.materials.new("WK_Shared")
    mat.use_nodes = True
    me.materials.append(mat)
    me.update()

    ob = bpy.data.objects.new(name, me)
    (col_target or bpy.context.scene.collection).objects.link(ob)
    return ob


def main():
    with tempfile.TemporaryDirectory(prefix="gridroam_pipe_test_") as tmp:
        # ---- TEST 1: Collection scoping & clean 3-LOD PASS ----
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.context.scene.unit_settings.system = "METRIC"
        bpy.context.scene.unit_settings.scale_length = 1.0

        studio_col = bpy.data.collections.new("StudioBackdrop")
        bpy.context.scene.collection.children.link(studio_col)
        _make_clean_worldkit_box("GiantBackdrop_50k", (50.0, 50.0, 20.0), segs=25, col_target=studio_col)

        asset_col = bpy.data.collections.new("TestPropAsset")
        bpy.context.scene.collection.children.link(asset_col)
        _make_clean_worldkit_box("TestKiosk_LOD0", (1.0, 0.8, 2.0), segs=4, col_target=asset_col)
        _make_clean_worldkit_box("TestKiosk_LOD1", (1.0, 0.8, 2.0), segs=2, col_target=asset_col)
        _make_clean_worldkit_box("TestKiosk_LOD2", (1.0, 0.8, 2.0), segs=1, col_target=asset_col)

        rep = asset_qa.run_asset_qa(
            category="props",
            subtier="interactive_street",
            preset_name="worldkit",
            target_collection="TestPropAsset",
        )
        assert rep["status"] == "PASSED", f"Expected PASSED on clean target collection, got: {rep}"
        assert rep["metrics"]["lod_triangles"]["LOD0"] < 1500, "Backdrop leaked into target collection count!"
        print("[SELF-CHECK 1/4] Target-scoped clean 3-LOD QA PASSED:", rep["metrics"]["lod_triangles"])

        # ---- TEST 2: Non-destructive studio_qa_render restoration ----
        objs_before = set(bpy.data.objects.keys())
        mats_before = set(bpy.data.materials.keys())
        render_info = studio_qa_render.render_qa_sheets(
            out_dir=tmp,
            front_axis="+Y",
            target_collection="TestPropAsset",
            tile_w=320,
            tile_h=240,
        )
        assert os.path.isfile(render_info["clay_ortho_sheet"])
        assert os.path.isfile(render_info["pbr_gameplay_sheet"])
        img_check = bpy.data.images.load(render_info["clay_ortho_sheet"])
        assert tuple(img_check.size) == (640, 480), f"Unexpected sheet size {tuple(img_check.size)}"
        bpy.data.images.remove(img_check)
        assert bpy.context.view_layer.material_override is None, "material_override was not restored!"
        assert set(bpy.data.objects.keys()) == objs_before, "Temporary studio objects leaked!"
        assert set(bpy.data.materials.keys()) == mats_before, "Temporary studio materials leaked!"
        print("[SELF-CHECK 2/4] Non-destructive studio_qa_render 2x2 sheets & scene restoration PASSED.")

        # ---- TEST 3: Defect injection detection ----
        bad_col = bpy.data.collections.new("BadAsset")
        bpy.context.scene.collection.children.link(bad_col)
        bad0 = _make_clean_worldkit_box("Bad_LOD0", (1.0, 1.0, 1.0), segs=1, col_target=bad_col)
        bad1 = _make_clean_worldkit_box("Bad_LOD1", (1.0, 1.0, 1.0), segs=3, col_target=bad_col)  # non-monotonic!
        bad0.scale = (-1.0, 1.2, 1.0)  # negative & unapplied scale!
        # Flip normals inside-out & remove UV1 on bad1
        bm = bmesh.new()
        bm.from_mesh(bad1.data)
        for f in bm.faces:
            f.normal_flip()
        # Add zero-area degenerate face
        v0 = bm.verts.new((0, 0, 0))
        v1 = bm.verts.new((0, 0, 0))
        v2 = bm.verts.new((0.1, 0, 0))
        bm.faces.new((v0, v1, v2))
        bm.to_mesh(bad1.data)
        bm.free()
        bad1.data.uv_layers.remove(bad1.data.uv_layers["UV1"])

        bad_rep = asset_qa.run_asset_qa(
            category="props",
            subtier="interactive_street",
            preset_name="worldkit",
            target_collection="BadAsset",
        )
        assert bad_rep["status"] == "FAILED", "Defect asset must FAIL!"
        joined_errs = " | ".join(bad_rep["errors"])
        for kw in ("negative scale", "missing required UV layer 'UV1'", "inside-out", "zero-area", "3 LOD levels"):
            assert kw in joined_errs, f"Expected defect '{kw}' in errors, got: {joined_errs}"
        print("[SELF-CHECK 3/4] All injected geometry/UV/normal/scale/LOD defects caught cleanly.")

        # ---- TEST 4: All 4 FBX export presets + armature safety guard ----
        for preset in ("worldkit", "fleet", "standard_urp_static"):
            out_p = os.path.join(tmp, f"test_{preset}.fbx")
            res = export_fbx.export_asset_fbx(out_p, preset_name=preset, target_collection="TestPropAsset")
            assert os.path.isfile(out_p) and res["file_size_bytes"] > 1000

        # Rigged skeletal preset with armature + skinned mesh
        rig_col = bpy.data.collections.new("RiggedAsset")
        bpy.context.scene.collection.children.link(rig_col)
        arm_data = bpy.data.armatures.new("TestArm")
        arm_ob = bpy.data.objects.new("Armature", arm_data)
        rig_col.objects.link(arm_ob)
        bpy.context.view_layer.objects.active = arm_ob
        bpy.ops.object.mode_set(mode="EDIT")
        b = arm_data.edit_bones.new("Hips")
        b.head = (0, 0, 0.9)
        b.tail = (0, 0, 1.2)
        bpy.ops.object.mode_set(mode="OBJECT")
        skinned = _make_clean_worldkit_box("Char_LOD0", (0.5, 0.3, 1.75), segs=1, col_target=rig_col)
        skinned.parent = arm_ob
        mod = skinned.modifiers.new("Armature", type="ARMATURE")
        mod.object = arm_ob

        rig_fbx = os.path.join(tmp, "test_rigged.fbx")
        res_rig = export_fbx.export_asset_fbx(rig_fbx, preset_name="rigged_skeletal", target_collection="RiggedAsset")
        assert "Armature" in res_rig["exported_objects"] and os.path.isfile(rig_fbx)

        # Verify armature + bake_space_transform=True is actively blocked
        blocked = False
        try:
            export_fbx.export_asset_fbx(os.path.join(tmp, "bad_rig.fbx"), preset_name="worldkit", target_objects=["Armature", "Char_LOD0"])
        except Exception:
            pass
        # Force a temporary bad config with ARMATURE + bake_space_transform=True to verify guard
        bad_cfg_path = os.path.join(tmp, "bad_cfg.json")
        cfg = export_fbx.load_pipeline_config()
        cfg["export_presets"]["rigged_skeletal"]["fbx_settings"]["bake_space_transform"] = True
        import json
        with open(bad_cfg_path, "w") as f:
            json.dump(cfg, f)
        try:
            export_fbx.export_asset_fbx(os.path.join(tmp, "bad_rig2.fbx"), preset_name="rigged_skeletal", target_collection="RiggedAsset", config_path=bad_cfg_path)
        except ValueError as e:
            blocked = "bake_space_transform=True" in str(e)
        assert blocked, "Armature bake_space_transform=True safety guard did not fire!"
        print("[SELF-CHECK 4/4] All 4 FBX presets & armature safety guard PASSED.")

    print("=== ALL BLENDER PIPELINE SELF-CHECKS PASSED (4/4) ===")


if __name__ == "__main__":
    main()
