"""GRIDROAM Night Package 3 — Remaining Istanbul Trees (2 species) + Street Animals (Dog & Cat) + Core NPCs (4 archetypes):
  1. TR_Selvi.fbx + TR_Selvi_Billboard.png          (Mediterranean Cypress w/ grounded buttress collar, organic flame crown, 3 LODs)
  2. TR_FistikCami.fbx + TR_FistikCami_Billboard.png(Istanbul Stone Pine w/ grounded buttress roots, iconic umbrella crown, 3 LODs)
  3. OW_StreetDog.fbx                               (Preserves 65-bone AnimalArmature + all 11 animation clips; 7,800 -> ~2,500 tris, Anatolian PBR)
  4. OW_StreetCat.fbx                               (Preserves 8-bone CatArmature + all 4 animation clips; 4,372 -> ~1,900 tris, Istanbul tabby PBR)
  5. Character_CasualMale / CasualFemale / Shopkeeper / Worker (Resources/OurWorldCharacters/):
     Preserves exact Part_* hierarchy & material slot names; slashes ~19,500 -> ~3,800 tris (-80% mobile GPU!) + harmonized PBR.
"""
import json
import math
import os
import random
import sys
import bpy
import bmesh
from mathutils import Vector

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", ".."))
TREE_SCRIPT_DIR = os.path.join(REPO_ROOT, "scripts", "blender")
PIPE_SCRIPTS = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "scripts"))
PILOTS_DIR = os.path.dirname(os.path.abspath(__file__))
for p in (TREE_SCRIPT_DIR, PIPE_SCRIPTS, PILOTS_DIR):
    if p not in sys.path:
        sys.path.insert(0, p)

import generate_realistic_trees as grt
from build_tur4_cinar_tree import _add_buttress_roots_and_collar


# ==============================================================================
# 1. VEGETATION: TR_Selvi (Mediterranean Cypress) & TR_FistikCami (Stone Pine)
# ==============================================================================
def _build_grounded_selvi_lod(lod_index, bark_mat, leaf_mat, seed=6201):
    """Upgraded Mediterranean Cypress: grounded root flare + tapered organic flame silhouette + interior crown AO."""
    rng = random.Random(seed)
    bm_bark = bmesh.new()
    uv_b = bm_bark.loops.layers.uv.new("UVMap")
    col_b = bm_bark.loops.layers.color.new("Col")

    bm_leaf = bmesh.new()
    uv_l = bm_leaf.loops.layers.uv.new("UVMap")
    col_l = bm_leaf.loops.layers.color.new("Col")

    # Grounded cypress root collar & subtle sinuous vertical trunk (Z = -0.20..9.2 m)
    n_roots = 5 if lod_index == 0 else 4
    for i in range(n_roots):
        ang = 2.0 * math.pi * i / n_roots + rng.uniform(-0.2, 0.2)
        ca, sa = math.cos(ang), math.sin(ang)
        pts = [Vector((ca * 0.08, sa * 0.08, 0.55)), Vector((ca * 0.22, sa * 0.22, 0.14)), Vector((ca * 0.34, sa * 0.34, -0.18))]
        grt.add_tapered_tube(bm_bark, uv_b, col_b, pts, [0.10, 0.07, 0.035], 4, [0.0, 0.0, 0.0])
    grt.add_tapered_tube(bm_bark, uv_b, col_b, [Vector((0, 0, -0.20)), Vector((0, 0, 0.06))], [0.36, 0.26], 8 if lod_index == 0 else 6, [0.0, 0.0])

    trunk_pts = [
        Vector((0.0, 0.0, -0.18)),
        Vector((0.04, -0.02, 1.4)),
        Vector((-0.05, 0.04, 3.6)),
        Vector((0.03, 0.02, 6.2)),
        Vector((-0.02, -0.02, 8.8)),
        Vector((0.0, 0.0, 9.7)),
    ]
    trunk_rads = [0.22, 0.17, 0.13, 0.09, 0.045, 0.015]
    trunk_winds = [0.0, 0.04, 0.18, 0.42, 0.72, 0.90]
    grt.add_tapered_tube(bm_bark, uv_b, col_b, trunk_pts, trunk_rads, 7 if lod_index == 0 else 5, trunk_winds)

    # Organic layered flame-column foliage clusters (asymmetric cypress wisps from Z=1.35 to Z=10.3 m!)
    tiers = 11 if lod_index == 0 else 6
    canopy_pivot_z = 5.4
    for ti in range(tiers):
        t = ti / float(max(1, tiers - 1))
        z = 1.45 + t * 8.55
        # Iconic cypress flame profile: swells around t=0.28, narrows gracefully to pointed tip!
        prof = math.sin(math.pow(max(0.02, 1.0 - t), 0.72) * math.pi * 0.88)
        r_ring = max(0.14, 0.98 * prof)
        n_cl = (6 if t < 0.72 else 3) if lod_index == 0 else (3 if t < 0.72 else 2)
        for ci in range(n_cl):
            ang = 2.0 * math.pi * ci / n_cl + ti * 0.73 + rng.uniform(-0.22, 0.22)
            rad = r_ring * rng.uniform(0.58, 0.95)
            pos = Vector((math.cos(ang) * rad, math.sin(ang) * rad, z + rng.uniform(-0.24, 0.24) - canopy_pivot_z))
            sz = (0.95 + 0.38 * prof) if lod_index == 0 else (1.28 + 0.42 * prof)
            wind = min(0.95, 0.10 + 0.82 * t)
            grt.add_crossed_leaf_card(
                bm_leaf, uv_l, col_l, pos, sz * 0.92, sz * 1.25,
                yaw=ang + rng.uniform(-0.4, 0.4), pitch=rng.uniform(-0.22, 0.22), roll=rng.uniform(-0.18, 0.18),
                uv_rect=grt.QUAD_UV_SELVI, wind_w=wind, flip_u=(ci % 2 == 1),
                ao_center_local=Vector((0.0, 0.0, 0.0)), ao_radii=(1.05, 1.05, 4.8),
            )

    bark_obj = grt.finalize_mesh_object(bm_bark, f"TR_Selvi_Bark_LOD{lod_index}", bark_mat, location=(0.0, 0.0, 0.0))
    canopy_obj = grt.finalize_mesh_object(
        bm_leaf, f"TR_Selvi_Canopy_LOD{lod_index}", leaf_mat, location=(0.0, 0.0, canopy_pivot_z),
        spherical_normal_center=Vector((0.0, 0.0, 0.4)), z_scale=0.35, up_bias=0.22,
    )
    return bark_obj, canopy_obj


def _build_grounded_fistik_cami_lod(lod_index, bark_mat, leaf_mat, seed=6202):
    """Upgraded Mediterranean Stone Pine (Fistik Cami): grounded buttress roots, tall red-bark trunk & iconic umbrella crown!"""
    rng = random.Random(seed)
    bm_bark = bmesh.new()
    uv_b = bm_bark.loops.layers.uv.new("UVMap")
    col_b = bm_bark.loops.layers.color.new("Col")

    bm_leaf = bmesh.new()
    uv_l = bm_leaf.loops.layers.uv.new("UVMap")
    col_l = bm_leaf.loops.layers.color.new("Col")

    _add_buttress_roots_and_collar(bm_bark, uv_b, col_b, lod_index, rng)

    # Tall gnarled Mediterranean stone pine trunk rising cleanly to high umbrella fork (Z=4.4..5.4 m)
    trunk_pts = [
        Vector((0.0, 0.0, -0.18)),
        Vector((0.08, -0.05, 1.45)),
        Vector((-0.09, 0.08, 3.10)),
        Vector((0.06, 0.12, 4.65)),
        Vector((0.02, 0.05, 5.55)),
    ]
    grt.add_tapered_tube(bm_bark, uv_b, col_b, trunk_pts, [0.38, 0.30, 0.25, 0.21, 0.16], 8 if lod_index == 0 else 5, [0.0, 0.02, 0.08, 0.16, 0.24])

    canopy_pivot_z = 6.8
    # 6 spreading umbrella primary limbs radiating into a wide flat-bottomed dome (R ~ 3.4 m, Z = 5.6..9.1 m!)
    n_limbs = 6 if lod_index == 0 else 5
    sub_domes = [(Vector((0.0, 0.0, 8.25)), 1.95, 1.05)]  # central upper cap
    for i in range(n_limbs):
        ang = 2.0 * math.pi * i / n_limbs + rng.uniform(-0.20, 0.20)
        ca, sa = math.cos(ang), math.sin(ang)
        fork_z = 4.45 + rng.uniform(-0.25, 0.55)
        reach = rng.uniform(2.65, 3.45)
        tip_z = rng.uniform(6.45, 7.55)
        p0 = Vector((0.02, 0.04, fork_z))
        p1 = Vector((ca * reach * 0.45, sa * reach * 0.45, fork_z + (tip_z - fork_z) * 0.55))
        p2 = Vector((ca * reach, sa * reach, tip_z))
        grt.add_tapered_tube(bm_bark, uv_b, col_b, [p0, p1, p2], [0.15, 0.10, 0.045], 6 if lod_index == 0 else 4, [0.18, 0.42, 0.70])
        sub_domes.append((p2 + Vector((0, 0, 0.42)), rng.uniform(1.45, 1.85), rng.uniform(0.72, 0.96)))

        if lod_index == 0:
            for side in (-1.0, 1.0):
                sa2 = ang + side * 0.48
                sp2 = p1 + Vector((math.cos(sa2) * 1.15, math.sin(sa2) * 1.15, 0.85))
                grt.add_tapered_tube(bm_bark, uv_b, col_b, [p1, sp2], [0.075, 0.030], 4, [0.42, 0.72])

    # Billowing continuous Mediterranean umbrella pine foliage domes (tightly hugging branch tips, zero floating tufts!)
    per_dome = 15 if lod_index == 0 else 7
    for c_world, r_xy, r_z in sub_domes:
        for _ in range(per_dome):
            a = rng.uniform(0.0, 2.0 * math.pi)
            d = math.pow(rng.uniform(0.05, 0.72), 0.75)
            dz = rng.uniform(-0.36, 0.92) * r_z * (1.0 - 0.30 * d)
            p = Vector((c_world.x + math.cos(a) * r_xy * d, c_world.y + math.sin(a) * r_xy * d, c_world.z + dz - canopy_pivot_z))
            sz = (1.68 + rng.uniform(-0.18, 0.26)) if lod_index == 0 else 2.25
            wind = min(0.95, 0.25 + 0.65 * d)
            grt.add_crossed_leaf_card(
                bm_leaf, uv_l, col_l, p, sz * 1.18, sz * 0.96,
                yaw=a + rng.uniform(-0.5, 0.5), pitch=rng.uniform(-0.24, 0.24), roll=rng.uniform(-0.20, 0.20),
                uv_rect=grt.QUAD_UV_PINE, wind_w=wind, flip_u=(rng.random() < 0.5),
                ao_center_local=Vector((0.0, 0.0, 0.3)), ao_radii=(4.0, 4.0, 1.8),
            )

    bark_obj = grt.finalize_mesh_object(bm_bark, f"TR_FistikCami_Bark_LOD{lod_index}", bark_mat, location=(0.0, 0.0, 0.0))
    canopy_obj = grt.finalize_mesh_object(
        bm_leaf, f"TR_FistikCami_Canopy_LOD{lod_index}", leaf_mat, location=(0.0, 0.0, canopy_pivot_z),
        spherical_normal_center=Vector((0.0, 0.0, 0.4)), z_scale=1.15, up_bias=0.30,
    )
    return bark_obj, canopy_obj


def export_tree_species(sp_name, builder_fn, max_lod0, max_lod1):
    wip_dir = os.path.join(REPO_ROOT, "Art", "_WIP", "Vegetation", f"veg_{sp_name.lower()}")
    out_fbx = os.path.join(REPO_ROOT, "Art", "_Exports", "Vegetation", f"{sp_name}.fbx")
    out_bb = os.path.join(REPO_ROOT, "Art", "_Exports", "Vegetation", f"{sp_name}_Billboard.png")
    os.makedirs(wip_dir, exist_ok=True)
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    bark_mat = grt.make_tree_bark_material("Bark")
    leaf_mat = grt.make_alpha_card_material(
        "Leaves", grt.LEAF_ATLAS_ALBEDO,
        grt.LEAF_ATLAS_NORMAL if os.path.exists(grt.LEAF_ATLAS_NORMAL) else None,
        roughness=0.72, cutoff=0.45, use_vertex_ao=True,
    )
    col = bpy.data.collections.new(f"Night_{sp_name}")
    bpy.context.scene.collection.children.link(col)

    b0, c0 = builder_fn(0, bark_mat, leaf_mat)
    b1, c1 = builder_fn(1, bark_mat, leaf_mat)
    for ob in (b0, c0, b1, c1):
        for uc in list(ob.users_collection):
            uc.objects.unlink(ob)
        col.objects.link(ob)

    for ob in (b1, c1):
        ob.hide_render = True
        ob.hide_viewport = True
    qw, qh, z_bot = grt.render_lod0_billboard(sp_name, [b0, c0], out_bb)
    for ob in (b1, c1):
        ob.hide_render = False
        ob.hide_viewport = False

    bb_mat = grt.make_alpha_card_material("Billboard", out_bb, None, roughness=0.82, cutoff=0.45)
    bb2 = grt.build_billboard_lod2(sp_name, qw, qh, z_bot, bb_mat)
    for uc in list(bb2.users_collection):
        uc.objects.unlink(bb2)
    col.objects.link(bb2)

    lod_tris = {
        "LOD0": sum(len(p.vertices) - 2 for o in (b0, c0) for p in o.data.polygons),
        "LOD1": sum(len(p.vertices) - 2 for o in (b1, c1) for p in o.data.polygons),
        "LOD2": sum(len(p.vertices) - 2 for p in bb2.data.polygons),
    }
    if lod_tris["LOD0"] > max_lod0 or lod_tris["LOD1"] > max_lod1:
        raise RuntimeError(f"{sp_name} exceeded mobile tree budget: {lod_tris}")

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(wip_dir, f"{sp_name}.blend"))
    bpy.ops.object.select_all(action="DESELECT")
    for ob in (b0, c0, b1, c1, bb2):
        ob.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx, use_selection=True, object_types={"MESH"},
        global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", bake_space_transform=False,
        use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=True,
        colors_type="LINEAR", add_leaf_bones=False, bake_anim=False, path_mode="AUTO",
    )
    return {"name": sp_name, "lods": lod_tris, "fbx": out_fbx, "billboard": out_bb}


# ==============================================================================
# 2. RIGGED STREET ANIMALS (OW_StreetDog & OW_StreetCat — Preserve 100% Rig & Clips!)
# ==============================================================================
def _set_principled(mat, rgba, roughness=0.80, metallic=0.0):
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf is None:
        nt.nodes.clear()
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    bsdf.inputs["Base Color"].default_value = rgba
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic


def optimize_rigged_animal(rel_src, out_name, decimate_ratio, mat_palette):
    src_path = os.path.join(REPO_ROOT, "Assets", "GRIDROAM", rel_src)
    wip_dir = os.path.join(REPO_ROOT, "Art", "_WIP", "Animals", out_name)
    out_fbx = os.path.join(REPO_ROOT, "Art", "_Exports", "Animals", f"{out_name}.fbx")
    os.makedirs(wip_dir, exist_ok=True)
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src_path)

    before_tris = 0
    after_tris = 0
    bones = 0
    actions = len(bpy.data.actions)
    for ob in bpy.data.objects:
        if ob.type == "ARMATURE":
            bones = len(ob.data.bones)
        elif ob.type == "MESH":
            before_tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
            bpy.context.view_layer.objects.active = ob
            # Add Decimate ABOVE Armature modifier so skin weights & 65/8 bones stay 100% intact!
            dec = ob.modifiers.new("MobileDecimate", "DECIMATE")
            dec.ratio = decimate_ratio
            dec.use_collapse_triangulate = True
            # Move decimate before armature so applying only bakes rest-pose mesh cleanly
            while ob.modifiers[0] != dec:
                bpy.ops.object.modifier_move_up(modifier=dec.name)
            bpy.ops.object.modifier_apply(modifier=dec.name)
            # Smooth shading for organic fur contours
            for p in ob.data.polygons:
                p.use_smooth = True
            after_tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
            # Harmonize PBR fur/eye/nose roughness & desaturated realistic tones
            for idx, m in enumerate(ob.data.materials):
                if m and m.name in mat_palette:
                    rgba, rough, met = mat_palette[m.name]
                    _set_principled(m, rgba, rough, met)

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(wip_dir, f"{out_name}.blend"))
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        global_scale=1.0,
        apply_unit_scale=True,
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=0.25,
        path_mode="AUTO",
    )
    return {
        "name": out_name,
        "bones": bones,
        "actions": actions,
        "before_tris": before_tris,
        "after_tris": after_tris,
        "fbx": out_fbx,
    }


# ==============================================================================
# 3. FREQUENT NEIGHBORHOOD NPCS (Preserve exact Part_* names & Material Slots!)
# ==============================================================================
NPC_PBR_STYLE = {
    "CharSkin":     ((0.76, 0.56, 0.43, 1.0), 0.64, 0.0),
    "CharHair":     ((0.14, 0.10, 0.08, 1.0), 0.52, 0.0),
    "CharShirt":    ((0.36, 0.44, 0.52, 1.0), 0.86, 0.0),
    "CharPants":    ((0.20, 0.24, 0.30, 1.0), 0.88, 0.0),
    "CharBelt":     ((0.18, 0.12, 0.09, 1.0), 0.52, 0.0),
    "CharBuckle":   ((0.74, 0.76, 0.78, 1.0), 0.28, 0.85),
    "CharShoes":    ((0.16, 0.14, 0.13, 1.0), 0.50, 0.0),
    "CharShoeSole": ((0.80, 0.79, 0.76, 1.0), 0.84, 0.0),
    "CharEyeWhite": ((0.88, 0.87, 0.85, 1.0), 0.18, 0.0),
    "CharEyeIris":  ((0.20, 0.14, 0.09, 1.0), 0.14, 0.0),
    "CharLips":     ((0.60, 0.36, 0.32, 1.0), 0.48, 0.0),
}


def optimize_npc_character(char_name):
    src_path = os.path.join(REPO_ROOT, "Assets", "GRIDROAM", "Resources", "OurWorldCharacters", f"{char_name}.fbx")
    wip_dir = os.path.join(REPO_ROOT, "Art", "_WIP", "Characters", char_name)
    out_fbx = os.path.join(REPO_ROOT, "Art", "_Exports", "Characters", f"{char_name}.fbx")
    os.makedirs(wip_dir, exist_ok=True)
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src_path)

    before_tris, after_tris = 0, 0
    parts = 0
    for ob in bpy.data.objects:
        if ob.type != "MESH":
            continue
        parts += 1
        t0 = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        before_tris += t0
        bpy.context.view_layer.objects.active = ob
        # Decimate bloated parts aggressively while keeping smaller limbs crisp!
        if "Head" in ob.name and t0 > 1800:
            ratio = 1350.0 / float(t0)
        elif t0 > 900:
            ratio = 480.0 / float(t0)
        elif t0 > 450:
            ratio = 0.65
        else:
            ratio = 1.0
        if ratio < 0.98:
            dec = ob.modifiers.new("NpcDecimate", "DECIMATE")
            dec.ratio = max(0.12, min(0.95, ratio))
            dec.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=dec.name)
        for p in ob.data.polygons:
            p.use_smooth = True
        after_tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
        for m in ob.data.materials:
            if m and m.name in NPC_PBR_STYLE:
                rgba, rough, met = NPC_PBR_STYLE[m.name]
                _set_principled(m, rgba, rough, met)

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(wip_dir, f"{char_name}.blend"))
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={"MESH"},
        global_scale=1.0,
        apply_unit_scale=True,
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="AUTO",
    )
    return {
        "name": char_name,
        "parts": parts,
        "before_tris": before_tris,
        "after_tris": after_tris,
        "fbx": out_fbx,
    }


def main():
    report = {"trees": [], "animals": [], "npcs": []}

    # 1. Trees (remaining 2 Istanbul species -> 100% of RealisticTreeUpgrader!)
    report["trees"].append(export_tree_species("TR_Selvi", _build_grounded_selvi_lod, max_lod0=2500, max_lod1=800))
    report["trees"].append(export_tree_species("TR_FistikCami", _build_grounded_fistik_cami_lod, max_lod0=3500, max_lod1=1100))

    # 2. Street Animals (preserve exact 65-bone Dog & 8-bone Cat armatures + all animations!)
    dog_palette = {
        "Material":     ((0.68, 0.50, 0.30, 1.0), 0.82, 0.0),  # Anatolian warm golden coat
        "Material.001": ((0.82, 0.72, 0.56, 1.0), 0.84, 0.0),  # Soft cream chest/belly/muzzle
        "Material.002": ((0.14, 0.11, 0.09, 1.0), 0.36, 0.0),  # Moist dark nose & eye rims
        "Material.003": ((0.28, 0.17, 0.09, 1.0), 0.18, 0.0),  # Warm amber-brown eyes
        "Material.004": ((0.48, 0.33, 0.19, 1.0), 0.84, 0.0),  # Darker ear tips & saddle coat
        "Material.006": ((0.72, 0.42, 0.40, 1.0), 0.42, 0.0),  # Tongue/inner mouth
    }
    cat_palette = {
        "CatFurPrimary": ((0.68, 0.43, 0.24, 1.0), 0.84, 0.0),  # Warm Istanbul ginger tabby coat
        "CatFurBelly":   ((0.86, 0.82, 0.75, 1.0), 0.86, 0.0),  # Cream chest & paws
        "CatFurAccent":  ((0.46, 0.27, 0.14, 1.0), 0.84, 0.0),  # Deeper tabby stripe accent
        "CatPinkNose":   ((0.76, 0.48, 0.46, 1.0), 0.45, 0.0),  # Soft nose pad
        "CatAmberEye":   ((0.72, 0.54, 0.16, 1.0), 0.14, 0.0),  # Glossy amber feline iris
        "AnimalPupil":   ((0.04, 0.04, 0.04, 1.0), 0.10, 0.0),  # Crisp dark pupil
    }
    report["animals"].append(optimize_rigged_animal("Resources/OurWorldLife/OW_StreetDog.fbx", "OW_StreetDog", 0.34, dog_palette))
    report["animals"].append(optimize_rigged_animal("Resources/OurWorldLife/OW_StreetCat.fbx", "OW_StreetCat", 0.44, cat_palette))

    # 3. Core Neighborhood NPCs (4 high-frequency archetypes -> -80% mobile tris + harmonized PBR!)
    for cname in ("Character_CasualMale", "Character_CasualFemale", "Character_Shopkeeper", "Character_Worker"):
        report["npcs"].append(optimize_npc_character(cname))

    print("[NIGHT PKG3 TREES+ANIMALS+NPCS COMPLETE]", json.dumps(report, indent=2))


if __name__ == "__main__":
    main()
