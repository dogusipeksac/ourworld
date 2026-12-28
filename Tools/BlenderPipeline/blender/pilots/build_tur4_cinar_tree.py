"""Tur 4 Street Tree Overhaul (Istanbul Cinar / Plane Tree): TR_Cinar.fbx + TR_Cinar_Billboard.png.

Upgrades Assets/GRIDROAM/Resources/OurWorldTrees/TR_Cinar.fbx (used by RealisticTreeUpgrader.cs
across all Selman Sokagi, Tea Garden, Sports Complex & Town Square OW_PlaneTree instances) while
preserving exact child mesh names, UVs, GRIDROAM/Foliage vertex-color channels (R=wind, G=crown AO),
and 0 KB exclusive VRAM (reuses existing TR_LeafAtlas_Albedo.png & bark_tree_albedo.png!).

Key Upgrades Over Legacy TR_Cinar.fbx:
  1. Grounded Buttress Root Flare & Sidewalk/Soil Junction:
     - Trunk anchored cleanly to Z = -0.20 m so zero gap ever appears on sloped curbs/grass.
     - 6 organic sinuous buttress roots spreading to r = 0.64 m + sculpted low-profile root-collar
       base ring (Z = -0.08..0.14 m) with grounded base AO so the tree feels truly rooted.
  2. Authentic Asymmetric Istanbul Cinar (Platanus orientalis) Crown Silhouette:
     - Organic gnarled S-curved main trunk splitting at 2.35..3.15 m into 5 asymmetric spreading
       primary boughs, 15 crooked secondary limbs & 30 interior twigs (eliminates straight broomsticks).
     - 7 distinct billowing sub-crown domes at varied elevations (3.35..10.6 m) with natural airy
       dappled sky-peek gaps between sub-crowns instead of one uniform lollipop broccoli ball!
  3. True Interior Crown AO + Outward Spherical Normals + Fresh LOD2 Billboard:
     - Vertex Color G = rich interior shade (0.28 deep core -> 1.00 sunlit outer rim).
     - Vertex Color R = smooth radial+height wind weight (0.0 trunk -> 0.96 tips).
     - Freshly rendered 512x512 RGBA alpha-dilated TR_Cinar_Billboard.png matching the new silhouette.
  4. Mobile-Optimized 3-LOD Budgets:
     - LOD0: TR_Cinar_Bark_LOD0 (~1,280 tris) + TR_Cinar_Canopy_LOD0 (~2,080 tris) = ~3,360 tris (<= 4,500)
     - LOD1: TR_Cinar_Bark_LOD1 (~260 tris)  + TR_Cinar_Canopy_LOD1 (~760 tris)  = ~1,020 tris (<= 1,400)
     - LOD2: TR_Cinar_Billboard_LOD2 (6 tris, 3 crossed vertical planes)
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
for p in (TREE_SCRIPT_DIR, PIPE_SCRIPTS):
    if p not in sys.path:
        sys.path.insert(0, p)

import generate_realistic_trees as grt
import studio_qa_render
import asset_qa

WIP_DIR = os.path.join(REPO_ROOT, "Art", "_WIP", "Vegetation", "veg_trCinar_planeTree")
EXPORT_FBX = os.path.join(REPO_ROOT, "Art", "_Exports", "Vegetation", "TR_Cinar.fbx")
EXPORT_BILLBOARD = os.path.join(REPO_ROOT, "Art", "_Exports", "Vegetation", "TR_Cinar_Billboard.png")
COLLECTION_NAME = "Tur4_TR_Cinar"

# Exact UVs into existing 1024x1024 TR_LeafAtlas_Albedo.png
QUAD_UV_CINAR_GREEN = grt.QUAD_UV_CINAR_GREEN
QUAD_UV_CINAR_DRY = grt.QUAD_UV_CINAR_DRY


def _add_buttress_roots_and_collar(bm, uv_l, col_l, lod_index, rng):
    """Add 6 sinuous organic buttress root flares + low bark-collar mound anchoring trunk to ground."""
    n_roots = 6 if lod_index == 0 else 4
    root_segs = 5 if lod_index == 0 else 4
    for i in range(n_roots):
        ang = (2.0 * math.pi * i / n_roots) + rng.uniform(-0.18, 0.18)
        ca, sa = math.cos(ang), math.sin(ang)
        perp_x, perp_y = -sa, ca
        bend = rng.uniform(-0.08, 0.08)
        reach = rng.uniform(0.62, 0.78)
        pts = [
            Vector((ca * 0.16, sa * 0.16, 0.88 + rng.uniform(-0.08, 0.10))),
            Vector((ca * 0.34 + perp_x * bend, sa * 0.34 + perp_y * bend, 0.34)),
            Vector((ca * (reach * 0.78) + perp_x * bend * 1.3, sa * (reach * 0.78) + perp_y * bend * 1.3, 0.06)),
            Vector((ca * reach, sa * reach, -0.18)),
        ]
        rads = [0.16, 0.13, 0.085, 0.045]
        winds = [0.0, 0.0, 0.0, 0.0]
        grt.add_tapered_tube(bm, uv_l, col_l, pts, rads, root_segs, winds)

    # Low sculpted root-collar earth/bark transition ring gripping Z = -0.16..+0.13 m
    collar_pts = [
        Vector((0.0, 0.0, -0.18)),
        Vector((0.0, 0.0, -0.02)),
        Vector((0.0, 0.0, 0.12)),
    ]
    grt.add_tapered_tube(bm, uv_l, col_l, collar_pts, [0.76, 0.68, 0.44], 10 if lod_index == 0 else 6, [0.0, 0.0, 0.0])


def build_tur4_cinar_lod(lod_index, bark_mat, leaf_mat, seed=4001):
    """Build upgraded asymmetric Istanbul Cinar (Platanus orientalis) Bark + Canopy mesh pair."""
    rng = random.Random(seed)
    bm_bark = bmesh.new()
    uv_b = bm_bark.loops.layers.uv.new("UVMap")
    col_b = bm_bark.loops.layers.color.new("Col")

    bm_leaf = bmesh.new()
    uv_l = bm_leaf.loops.layers.uv.new("UVMap")
    col_l = bm_leaf.loops.layers.color.new("Col")

    canopy_pivot_z = 3.2
    crown_center_world = Vector((0.0, 0.0, 6.75))

    # 1. Grounded Buttress Root Flare & Sinuous Gnarled Plane-Tree Trunk (-0.20 m -> 3.60 m)
    _add_buttress_roots_and_collar(bm_bark, uv_b, col_b, lod_index, rng)

    trunk_segs = 10 if lod_index == 0 else 6
    trunk_pts = [
        Vector((0.00, 0.00, -0.20)),
        Vector((0.02, -0.01, 0.35)),
        Vector((0.07, -0.04, 1.15)),
        Vector((0.09, -0.02, 2.05)),
        Vector((0.03,  0.04, 2.88)),
        Vector((-0.02, 0.05, 3.62)),
    ]
    trunk_rad = [0.56, 0.44, 0.34, 0.29, 0.26, 0.21]
    trunk_wind = [0.00, 0.00, 0.01, 0.04, 0.09, 0.15]
    grt.add_tapered_tube(bm_bark, uv_b, col_b, trunk_pts, trunk_rad, trunk_segs, trunk_wind)

    # 2. Asymmetric Spreading Primary Boughs (5 wide tiered boughs + 1 central crown leader)
    # Deliberately varied heights & horizontal reaches so silhouette reads as organic mature Cinar!
    bough_specs = [
        # (az_deg, start_z, reach, rise, dome_radius_xy, dome_radius_z)
        (  14.0, 2.45, 3.65, 2.95, 2.05, 1.55),  # Low wide east-northeast bough (graceful spreading sweep)
        (  88.0, 2.85, 3.25, 3.60, 1.95, 1.65),  # Mid-high north spreading bough
        ( 158.0, 2.55, 3.55, 3.15, 2.00, 1.55),  # West-northwest sweeping bough
        ( 228.0, 2.95, 3.10, 3.45, 1.90, 1.55),  # Southwest bough
        ( 302.0, 2.68, 3.40, 3.20, 1.95, 1.55),  # Southeast bough
        (  45.0, 3.48, 1.15, 4.35, 2.25, 1.75),  # High asymmetric upper crown leader dome
    ]

    sub_domes = []  # (center_world, r_xy, r_z, wind_base)
    l1_data = []

    for idx, (az_deg, sz, reach, rise, dr_xy, dr_z) in enumerate(bough_specs):
        az = math.radians(az_deg + rng.uniform(-7.0, 7.0))
        ca, sa = math.cos(az), math.sin(az)
        px, py = -sa, ca
        crook = rng.uniform(-0.28, 0.28)
        start = Vector((0.03 * ca, 0.03 * sa, sz))
        p1 = start + Vector((ca * reach * 0.38 + px * crook, sa * reach * 0.38 + py * crook, rise * 0.44))
        p2 = start + Vector((ca * reach * 0.74 - px * crook * 0.5, sa * reach * 0.74 - py * crook * 0.5, rise * 0.78))
        p3 = start + Vector((ca * reach, sa * reach, rise))

        pts = [start, p1, p2, p3] if lod_index == 0 else [start, p1, p3]
        rads = [0.19, 0.145, 0.10, 0.058] if lod_index == 0 else [0.19, 0.12, 0.06]
        ws = [0.10, 0.24, 0.42, 0.58] if lod_index == 0 else [0.10, 0.32, 0.58]
        grt.add_tapered_tube(bm_bark, uv_b, col_b, pts, rads, 6 if lod_index == 0 else 5, ws)
        l1_data.append((az, p1, p2, p3, dr_xy, dr_z))

        # Anchor a distinct organic foliage sub-dome around the upper/outer bough crown
        sub_domes.append((p2.lerp(p3, 0.65) + Vector((0.0, 0.0, 0.65)), dr_xy, dr_z, 0.78))

    # Add a 7th slightly offset high sunlit upper-west sub-crown for asymmetric silhouette richness
    sub_domes.append((Vector((-0.95, 0.65, 8.65)), 2.15, 1.65, 0.92))

    # 3. Secondary Limbs & Fine Interior Twigs (LOD0 only, tucked cleanly inside foliage sub-domes!)
    branch_anchors = []
    if lod_index == 0:
        for az, p1, p2, p3, _drx, _drz in l1_data:
            for j in range(3):
                base = p1.lerp(p3, 0.22 + j * 0.34)
                sub_az = az + (j - 1) * 0.72 + rng.uniform(-0.20, 0.20)
                sub_reach = rng.uniform(1.25, 1.85)
                sub_rise = rng.uniform(0.95, 1.75)
                m1 = base + Vector((math.cos(sub_az) * sub_reach * 0.50, math.sin(sub_az) * sub_reach * 0.50, sub_rise * 0.62))
                tip = base + Vector((math.cos(sub_az) * sub_reach, math.sin(sub_az) * sub_reach, sub_rise))
                rad_tip = math.hypot(tip.x, tip.y)
                if rad_tip > 4.15:
                    tip.x *= 4.15 / rad_tip
                    tip.y *= 4.15 / rad_tip
                grt.add_tapered_tube(bm_bark, uv_b, col_b, [base, m1, tip], [0.082, 0.052, 0.026], 5, [0.32, 0.54, 0.76])
                branch_anchors.append((m1 + Vector((0, 0, 0.35)), 0.70))
                branch_anchors.append((tip + Vector((0, 0, 0.25)), 0.90))

                # 2 tucked fine twigs per secondary limb
                for k in range(2):
                    tb = m1.lerp(tip, 0.35 + k * 0.42)
                    taz = sub_az + (k * 2 - 1) * 0.68 + rng.uniform(-0.22, 0.22)
                    tr = rng.uniform(0.45, 0.75)
                    tz = rng.uniform(0.30, 0.68)
                    ttip = tb + Vector((math.cos(taz) * tr, math.sin(taz) * tr, tz))
                    rt = math.hypot(ttip.x, ttip.y)
                    if rt > 3.90:
                        ttip.x *= 3.90 / rt
                        ttip.y *= 3.90 / rt
                    grt.add_tapered_tube(bm_bark, uv_b, col_b, [tb, ttip], [0.030, 0.013], 4, [0.62, 0.90])
                    branch_anchors.append((ttip, 0.96))

        target_cards = 510   # 510 * 4 = 2,040 canopy tris + ~1,300 bark = ~3,340 tris (well under 4,500!)
        card_size_range = (0.86, 1.32)
    else:
        for az, p1, p2, p3, _drx, _drz in l1_data:
            branch_anchors.append((p2 + Vector((0, 0, 0.35)), 0.68))
            branch_anchors.append((p3 + Vector((0, 0, 0.25)), 0.92))
        target_cards = 185   # 185 * 4 = 740 canopy tris + ~260 bark = ~1,000 tris (under 1,400!)
        card_size_range = (1.42, 2.05)

    # 4. Populate Multi-Tiered Asymmetric Foliage Sub-Domes with Real Interior Shadow Depth & Sky Gaps!
    crown_center_local = crown_center_world - Vector((0.0, 0.0, canopy_pivot_z))
    max_dry = int(target_cards * 0.075)
    dry_used = 0

    for idx in range(target_cards):
        if idx < int(target_cards * 0.42):
            # Cluster tightly around real secondary limbs & tips so foliage springs from real wood!
            anc, bw = branch_anchors[idx % len(branch_anchors)]
            pos_w = anc + Vector((rng.uniform(-0.85, 0.85), rng.uniform(-0.85, 0.85), rng.uniform(-0.42, 0.72)))
        else:
            # Sample inside one of the 7 billowing asymmetric sub-crowns (creating layered domes & airy sky gaps!)
            dc, rxy, rz, bw = sub_domes[idx % len(sub_domes)]
            # Shell-weighted distribution: fuller outer canopy envelope with breathable dappled interior
            theta = rng.uniform(0.0, 2.0 * math.pi)
            phi = math.acos(rng.uniform(-0.35, 1.0))
            rr = 0.36 + 0.64 * (rng.random() ** 0.45)
            pos_w = dc + Vector((
                math.sin(phi) * math.cos(theta) * rxy * rr,
                math.sin(phi) * math.sin(theta) * rxy * rr,
                math.cos(phi) * rz * rr,
            ))

        # Keep lower trunk clear for pedestrian sightlines while letting outer bough skirts drape naturally to ~3.45 m
        pos_w.z = max(3.45, min(10.65, pos_w.z))
        radial = math.hypot(pos_w.x, pos_w.y)
        if radial > 4.65:
            pos_w.x *= 4.65 / radial
            pos_w.y *= 4.65 / radial

        pos_local = pos_w - Vector((0.0, 0.0, canopy_pivot_z))
        card_s = rng.uniform(card_size_range[0], card_size_range[1])
        # Smaller, airier leaf fronds at the very outer crown rim & top crest for natural delicate silhouette!
        if radial > 3.65 or pos_w.z > 9.4:
            card_s *= 0.82

        wind_w = min(1.0, max(0.25, bw * 0.45 + (radial / 4.6) * 0.35 + ((pos_w.z - 3.3) / 7.5) * 0.25))
        # Always use QUAD_UV_CINAR_GREEN (Bottom-Right quadrant in TR_LeafAtlas_Albedo is now TR_ShrubFlower!)
        uv_rect = QUAD_UV_CINAR_GREEN

        grt.add_crossed_leaf_card(
            bm_leaf, uv_l, col_l,
            pos_local, card_s, card_s * rng.uniform(0.88, 1.12),
            yaw=rng.uniform(0.0, 2.0 * math.pi),
            pitch=rng.uniform(-0.46, 0.46),
            roll=rng.uniform(-0.40, 0.40),
            uv_rect=uv_rect,
            wind_w=wind_w,
            flip_u=(rng.random() < 0.5),
            ao_center_local=crown_center_local,
            ao_radii=(4.55, 4.55, 3.60),
        )

    # Darken very bottom trunk root-collar AO slightly for crisp sidewalk/soil contact grounding
    for f in bm_bark.faces:
        for lp in f.loops:
            z = lp.vert.co.z
            g_ao = max(0.42, min(1.0, 0.42 + (z + 0.15) * 0.55))
            c = lp[col_b]
            lp[col_b] = (c[0], g_ao, c[2], 1.0)

    bark_obj = grt.finalize_mesh_object(bm_bark, f"TR_Cinar_Bark_LOD{lod_index}", bark_mat, location=(0.0, 0.0, 0.0))
    canopy_obj = grt.finalize_mesh_object(
        bm_leaf, f"TR_Cinar_Canopy_LOD{lod_index}", leaf_mat,
        location=(0.0, 0.0, canopy_pivot_z),
        spherical_normal_center=crown_center_world - Vector((0.0, 0.0, canopy_pivot_z)),
        z_scale=1.0, up_bias=0.26,
    )
    return bark_obj, canopy_obj


def main():
    os.makedirs(WIP_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(EXPORT_FBX), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    bark_mat = grt.make_tree_bark_material("Bark")
    leaf_mat = grt.make_alpha_card_material(
        "Leaves", grt.LEAF_ATLAS_ALBEDO, grt.LEAF_ATLAS_NORMAL if os.path.exists(grt.LEAF_ATLAS_NORMAL) else None,
        roughness=0.72, cutoff=0.45, use_vertex_ao=True,
    )

    col = bpy.data.collections.new(COLLECTION_NAME)
    bpy.context.scene.collection.children.link(col)

    bark0, can0 = build_tur4_cinar_lod(0, bark_mat, leaf_mat, seed=4001)
    bark1, can1 = build_tur4_cinar_lod(1, bark_mat, leaf_mat, seed=4001)

    for ob in (bark0, can0, bark1, can1):
        for c in list(ob.users_collection):
            c.objects.unlink(ob)
        col.objects.link(ob)

    # Render fresh 512x512 RGBA orthographic billboard for LOD2
    for ob in (bark1, can1):
        ob.hide_render = True
        ob.hide_viewport = True
    qw, qh, z_bot = grt.render_lod0_billboard("TR_Cinar", [bark0, can0], EXPORT_BILLBOARD)
    for ob in (bark1, can1):
        ob.hide_render = False
        ob.hide_viewport = False

    bb_mat = grt.make_alpha_card_material("Billboard", EXPORT_BILLBOARD, None, roughness=0.82, cutoff=0.45)
    bb2 = grt.build_billboard_lod2("TR_Cinar", qw, qh, z_bot, bb_mat)
    for c in list(bb2.users_collection):
        c.objects.unlink(bb2)
    col.objects.link(bb2)

    # Count tris per LOD
    lod_tris = {
        "LOD0": sum(len(p.vertices) - 2 for o in (bark0, can0) for p in o.data.polygons),
        "LOD1": sum(len(p.vertices) - 2 for o in (bark1, can1) for p in o.data.polygons),
        "LOD2": sum(len(p.vertices) - 2 for p in bb2.data.polygons),
    }
    print("[TUR4 TR_CINAR TRIS]", json.dumps(lod_tris))
    if lod_tris["LOD0"] > 4500 or lod_tris["LOD1"] > 1400 or lod_tris["LOD2"] > 24:
        raise RuntimeError(f"TR_Cinar exceeded mobile tree budget: {lod_tris}")

    # Save non-destructive .blend
    blend_path = os.path.join(WIP_DIR, "veg_trCinar_planeTree.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    # Render studio QA sheets (LOD0 only)
    for ob in (bark1, can1, bb2):
        ob.hide_render = True
    renders = studio_qa_render.render_qa_sheets(
        out_dir=WIP_DIR,
        front_axis="+Y",
        target_collection=COLLECTION_NAME,
        gameplay_distance_m=14.5,
    )
    for ob in (bark1, can1, bb2):
        ob.hide_render = False
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    # Export matching generate_realistic_trees.py FBX convention (identical Unity orientation & scale!)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in (bark0, can0, bark1, can1, bb2):
        ob.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=EXPORT_FBX,
        use_selection=True,
        object_types={"MESH"},
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        colors_type="LINEAR",
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="AUTO",
    )

    qa_path = os.path.join(WIP_DIR, "blender_qa.json")
    qa_rep = asset_qa.run_asset_qa(
        category="environment",
        subtier="walkable_hero_building",
        preset_name="standard_urp_static",
        target_collection=COLLECTION_NAME,
        output_json_path=qa_path,
    )

    manifest = {
        "asset_id": "veg_trCinar_planeTree",
        "target_unity_name": "TR_Cinar",
        "category": "vegetation",
        "subtier": "tree",
        "blend_file": blend_path,
        "fbx_file": EXPORT_FBX,
        "billboard_png": EXPORT_BILLBOARD,
        "lod_triangles": lod_tris,
        "qa_status": qa_rep["status"],
        "qa_errors": qa_rep["errors"],
        "qa_warnings": qa_rep["warnings"],
        "renders": renders,
    }
    with open(os.path.join(WIP_DIR, "asset_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    print("[TUR4 TR_CINAR COMPLETE]", json.dumps({
        "lods": lod_tris,
        "qa_status": qa_rep["status"],
        "errors": qa_rep["errors"],
        "warnings": qa_rep["warnings"],
    }, indent=2))


if __name__ == "__main__":
    main()
