"""Renders GTA-style cinematic main menu & prologue 3D Cycles art from GRIDROAM's own 3D assets and hard-surface props.

Run:
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python scripts/blender/cinematic_menu/render_gta_menu_art.py

Outputs (with mobile ASTC Unity Sprite .meta files):
  Assets/GRIDROAM/Resources/UI/CinematicMenu/gta_wordmark_tr.png
  Assets/GRIDROAM/Resources/UI/CinematicMenu/gta_wordmark_en.png
  Assets/GRIDROAM/Resources/UI/CinematicMenu/dossier_sedan_dusk.png
  Assets/GRIDROAM/Resources/UI/CinematicMenu/badge_compass_key.png
"""
import hashlib
import math
import os
import sys

import bpy
from mathutils import Euler, Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "GRIDROAM", "Resources", "UI", "CinematicMenu")
FONT_PATH = os.path.join(ROOT, "Assets", "GRIDROAM", "Resources", "UI", "Fonts", "Sora-Bold.ttf")
MODELS_DIR = os.path.join(ROOT, "Assets", "GRIDROAM", "Art", "Models", "Blender")

os.makedirs(OUT_DIR, exist_ok=True)


def srgb_to_lin(hex_str):
    h = hex_str.lstrip("#")
    vals = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return tuple((v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) for v in vals)


def setup_cycles(res_x, res_y, samples=56, transparent=True, world_col=(0.03, 0.05, 0.09), world_strength=0.65):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 6
    try:
        pr = bpy.context.preferences.addons["cycles"].preferences
        pr.compute_device_type = "METAL"
        pr.get_devices()
        for d in pr.devices:
            d.use = True
        sc.cycles.device = "GPU"
    except Exception as exc:
        print("Cycles GPU fallback to CPU:", exc)

    sc.render.resolution_x = res_x
    sc.render.resolution_y = res_y
    sc.render.film_transparent = transparent
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA" if transparent else "RGB"
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "Medium High Contrast"

    w = bpy.data.worlds.new("GTAWorld")
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (*world_col, 1.0)
    bg.inputs[1].default_value = world_strength
    sc.world = w
    return sc


def make_pbr_mat(name, hex_col, rough=0.32, metal=0.0, coat=0.25, emit_hex=None, emit_strength=0.0, bump_strength=0.0, bump_scale=24.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    rgb = srgb_to_lin(hex_col)
    bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Coat Weight"].default_value = coat
    bsdf.inputs["Coat Roughness"].default_value = 0.12
    if emit_hex and emit_strength > 0.0:
        er = srgb_to_lin(emit_hex)
        bsdf.inputs["Emission Color"].default_value = (*er, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emit_strength
    if bump_strength > 0.0:
        tc = nt.nodes.new("ShaderNodeTexCoord")
        noise = nt.nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = bump_scale
        noise.inputs["Detail"].default_value = 6.0
        bump = nt.nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = bump_strength
        bump.inputs["Distance"].default_value = 0.04
        nt.links.new(tc.outputs["Object"], noise.inputs["Vector"])
        nt.links.new(noise.outputs["Fac"], bump.inputs["Height"])
        nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    return m


def add_area_light(sc, name, loc, target, size, power, hex_col):
    ldata = bpy.data.lights.new(name, "AREA")
    ldata.size = size
    ldata.energy = power
    ldata.color = srgb_to_lin(hex_col)
    lobj = bpy.data.objects.new(name, ldata)
    lobj.location = loc
    direction = Vector(target) - Vector(loc)
    lobj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(lobj)
    return lobj


def add_bevel_box(sc, name, loc, dims, mat, bevel_w=0.03, rot_deg=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
    ob = bpy.context.active_object
    ob.name = name
    ob.scale = dims
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    ob.rotation_euler = [math.radians(a) for a in rot_deg]
    ob.data.materials.append(mat)
    for p in ob.data.polygons:
        p.use_smooth = True
    bev = ob.modifiers.new("Bevel", "BEVEL")
    bev.width = bevel_w
    bev.segments = 4
    bev.limit_method = "ANGLE"
    bev.angle_limit = math.radians(30)
    bev.harden_normals = True
    wn = ob.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
    wn.keep_sharp = True
    return ob


def build_compass_emblem(sc, center, scale, mat_obsidian, mat_gold, mat_teal_glow, mat_steel):
    cx, cy, cz = center
    # Outer bevelled octagonal/circular brass bezel
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=0.92 * scale, depth=0.18 * scale, location=(cx, cy, cz))
    ring = bpy.context.active_object
    ring.data.materials.append(mat_obsidian)
    for p in ring.data.polygons:
        p.use_smooth = True
    b = ring.modifiers.new("B", "BEVEL")
    b.width = 0.035 * scale
    b.segments = 3
    b.harden_normals = True

    bpy.ops.mesh.primitive_torus_add(
        major_radius=0.84 * scale, minor_radius=0.075 * scale,
        major_segments=64, minor_segments=20, location=(cx, cy, cz + 0.08 * scale))
    tor = bpy.context.active_object
    tor.data.materials.append(mat_gold)
    for p in tor.data.polygons:
        p.use_smooth = True

    # 4 cardinal 3D diamond compass needles + 4 minor steel needles
    for i in range(8):
        ang = math.radians(i * 45.0)
        major = (i % 2 == 0)
        length = (0.76 if major else 0.48) * scale
        half_w = (0.15 if major else 0.09) * scale
        top_z = cz + (0.24 if major else 0.17) * scale
        base_z = cz + 0.07 * scale
        verts = [
            (0.0, 0.0, top_z),
            (0.0, length, base_z + 0.02 * scale),
            (half_w, half_w * 0.65, base_z),
            (-half_w, half_w * 0.65, base_z),
        ]
        faces = [(0, 2, 1), (0, 1, 3), (0, 3, 2), (1, 2, 3)]
        me = bpy.data.meshes.new(f"CompassPoint_{i}")
        me.from_pydata(verts, [], faces)
        me.update()
        ob = bpy.data.objects.new(f"CompassPoint_{i}", me)
        ob.location = (cx, cy, 0.0)
        ob.rotation_euler = (0.0, 0.0, ang)
        ob.data.materials.append(mat_gold if (i == 0 or major) else mat_steel)
        sc.collection.objects.link(ob)

    # Glowing Bosphorus-teal core jewel
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=0.17 * scale, location=(cx, cy, cz + 0.18 * scale))
    core = bpy.context.active_object
    core.scale = (1.0, 1.0, 0.6)
    core.data.materials.append(mat_teal_glow)
    for p in core.data.polygons:
        p.use_smooth = True


def render_gta_wordmark(line1, line2, out_path):
    sc = setup_cycles(1120, 320, samples=56, transparent=True, world_col=(0.06, 0.10, 0.16), world_strength=0.45)
    font = bpy.data.fonts.load(FONT_PATH)

    mat_obsidian = make_pbr_mat("Obsidian", "#090F18", rough=0.26, metal=0.65, coat=0.7)
    mat_silver = make_pbr_mat("PlatinumCream", "#F5EFE2", rough=0.20, metal=0.35, coat=0.85)
    mat_gold = make_pbr_mat("BrushedGold", "#F5A623", rough=0.22, metal=0.88, coat=0.65)
    mat_steel = make_pbr_mat("BrushedSteel", "#8FA4BA", rough=0.28, metal=0.85, coat=0.4)
    mat_teal = make_pbr_mat("TealCore", "#1EE3CF", rough=0.15, metal=0.1, emit_hex="#1EE3CF", emit_strength=3.2)

    def add_3d_word(text, size, x, y, front_mat):
        for offset, z_pos, extrude_d, bev_d, mat_use in (
            (0.044, -0.15, 0.16, 0.022, mat_obsidian),
            (0.004, 0.00, 0.10, 0.018, front_mat),
        ):
            cu = bpy.data.curves.new(f"Txt_{text}", "FONT")
            cu.body = text
            cu.font = font
            cu.size = size
            cu.extrude = extrude_d
            cu.bevel_depth = bev_d
            cu.bevel_resolution = 4
            cu.offset = offset
            cu.space_character = 1.05
            cu.materials.append(mat_use)
            ob = bpy.data.objects.new(f"Word_{text}", cu)
            ob.location = (x, y, z_pos)
            sc.collection.objects.link(ob)

    build_compass_emblem(sc, center=(-0.92, 0.62, 0.0), scale=1.08,
                         mat_obsidian=mat_obsidian, mat_gold=mat_gold,
                         mat_teal_glow=mat_teal, mat_steel=mat_steel)

    # Sharp horizontal GTA rule bar next to upper line
    add_bevel_box(sc, "GoldRule", (2.65, 1.34, -0.02), (2.3, 0.085, 0.09), mat_gold, bevel_w=0.02)

    add_3d_word(line1, 0.88, 0.22, 1.06, mat_silver)
    add_3d_word(line2, 1.38, 0.18, -0.26, mat_gold)

    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in bpy.data.objects if o.type in ("MESH", "FONT", "CURVE") for c in o.bound_box]
    min_x, max_x = min(p.x for p in pts), max(p.x for p in pts)
    min_y, max_y = min(p.y for p in pts), max(p.y for p in pts)
    mid_x, mid_y = (min_x + max_x) * 0.5, (min_y + max_y) * 0.5
    span_w = (max_x - min_x) + 0.48
    span_h = (max_y - min_y) + 0.44

    cam_data = bpy.data.cameras.new("WordCam")
    cam_data.type = "ORTHO"
    aspect = 1120.0 / 320.0
    cam_data.ortho_scale = max(span_w, span_h * aspect)
    cam = bpy.data.objects.new("WordCam", cam_data)
    tilt = math.radians(7.5)
    cam.location = (mid_x, mid_y - math.sin(tilt) * 18.0, math.cos(tilt) * 18.0)
    cam.rotation_euler = (tilt, 0.0, 0.0)
    sc.collection.objects.link(cam)
    sc.camera = cam

    add_area_light(sc, "KeyGold", (mid_x - 5.0, mid_y - 6.0, 9.5), (mid_x, mid_y, 0.0), 5.5, 680.0, "#FFE4B5")
    add_area_light(sc, "RimTeal", (mid_x + 6.5, mid_y + 5.5, 6.0), (mid_x, mid_y, 0.0), 4.5, 420.0, "#6CE5FF")
    add_area_light(sc, "TopSpec", (mid_x, mid_y + 2.5, 11.0), (mid_x, mid_y, 0.0), 6.0, 380.0, "#FFFFFF")

    sc.render.filepath = out_path
    bpy.ops.render.render(write_still=True)
    print("Rendered GTA wordmark:", out_path)


def render_compass_key_badge(out_path):
    sc = setup_cycles(256, 256, samples=56, transparent=True, world_col=(0.05, 0.09, 0.14), world_strength=0.55)
    mat_obsidian = make_pbr_mat("FobBody", "#151B24", rough=0.28, metal=0.25, coat=0.5)
    mat_chrome = make_pbr_mat("Chrome", "#DCE4EE", rough=0.16, metal=0.95, coat=0.4)
    mat_gold = make_pbr_mat("Gold", "#F5B030", rough=0.20, metal=0.92, coat=0.6)
    mat_teal = make_pbr_mat("TealLed", "#1EE3CF", rough=0.15, metal=0.05, emit_hex="#1EE3CF", emit_strength=4.5)

    # Hard-surface Car Keyfob (angled left)
    add_bevel_box(sc, "KeyFob", (-0.34, 0.06, 0.16), (0.52, 0.84, 0.20), mat_obsidian, bevel_w=0.06, rot_deg=(12, -14, 24))
    add_bevel_box(sc, "KeyBlade", (-0.56, 0.56, 0.28), (0.13, 0.48, 0.045), mat_chrome, bevel_w=0.012, rot_deg=(12, -14, 24))
    add_bevel_box(sc, "FobLed", (-0.28, 0.22, 0.27), (0.18, 0.08, 0.04), mat_teal, bevel_w=0.015, rot_deg=(12, -14, 24))

    # Brass keyring torus
    bpy.ops.mesh.primitive_torus_add(major_radius=0.20, minor_radius=0.032, location=(-0.18, -0.38, 0.08))
    kr = bpy.context.active_object
    kr.rotation_euler = (math.radians(18), math.radians(-10), 0)
    kr.data.materials.append(mat_gold)

    # 3D Compass + Gold Lira stack on right
    build_compass_emblem(sc, center=(0.36, -0.06, 0.08), scale=0.62,
                         mat_obsidian=mat_obsidian, mat_gold=mat_gold,
                         mat_teal_glow=mat_teal, mat_steel=mat_chrome)

    for idx, (cx, cy, cz) in enumerate(((-0.02, -0.52, 0.04), (-0.04, -0.50, 0.12), (-0.01, -0.51, 0.20))):
        bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=0.22, depth=0.068, location=(cx, cy, cz))
        coin = bpy.context.active_object
        coin.data.materials.append(mat_gold)
        for p in coin.data.polygons:
            p.use_smooth = True
        b = coin.modifiers.new("B", "BEVEL")
        b.width = 0.014
        b.segments = 3

    cam_data = bpy.data.cameras.new("BadgeCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = 2.15
    cam = bpy.data.objects.new("BadgeCam", cam_data)
    cam.location = (0.0, -3.6, 4.4)
    cam.rotation_euler = (Vector((0.0, -0.05, 0.12)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(cam)
    sc.camera = cam

    add_area_light(sc, "Key", (-2.8, -3.4, 4.5), (0, 0, 0.1), 2.8, 280.0, "#FFE5B8")
    add_area_light(sc, "Rim", (3.0, 2.4, 3.6), (0, 0, 0.1), 2.5, 210.0, "#6EE7FF")
    add_area_light(sc, "Fill", (1.2, -3.2, 2.0), (0, 0, 0.1), 3.0, 95.0, "#FFFFFF")

    sc.render.filepath = out_path
    bpy.ops.render.render(write_still=True)
    print("Rendered Compass & Key badge:", out_path)


def import_clean_fbx(fbx_name, ground_snap=True):
    path = os.path.join(MODELS_DIR, fbx_name)
    if not os.path.exists(path):
        return [], 0.0
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    added = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    keep = [
        o for o in added
        if o.type == "MESH" and not any(tag in o.name for tag in ("LOD1", "LOD2", "LOD3", "Collider", "COL_"))
    ]
    low_z = 0.0
    if keep:
        low_z = min((o.matrix_world @ Vector(c)).z for o in keep for c in o.bound_box)
        for o in keep:
            mw = o.matrix_world.copy()
            o.parent = None
            o.matrix_world = (Matrix.Translation((0.0, 0.0, -low_z)) @ mw) if ground_snap else mw
    for o in added:
        if o not in keep:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.context.view_layer.update()
    return keep, low_z


def render_dossier_sedan_dusk(out_path):
    sc = setup_cycles(640, 360, samples=64, transparent=False, world_col=(0.045, 0.075, 0.13), world_strength=0.95)

    # Wet Istanbul dusk asphalt reflection stage
    mat_asphalt = make_pbr_mat("WetAsphalt", "#131820", rough=0.14, metal=0.05, coat=0.65, bump_strength=0.20, bump_scale=55.0)
    bpy.ops.mesh.primitive_plane_add(size=80.0, location=(0.0, 0.0, 0.0))
    ground = bpy.context.active_object
    ground.data.materials.append(mat_asphalt)

    # Sidewalk & warm Istanbul mahalle dusk skyline blocks + glowing windows
    mat_curb = make_pbr_mat("StoneCurb", "#484F5A", rough=0.58, bump_strength=0.18, bump_scale=30.0)
    add_bevel_box(sc, "Curb", (0.0, 4.4, 0.09), (30.0, 3.8, 0.18), mat_curb, bevel_w=0.025)

    mat_wall = make_pbr_mat("DuskFacade", "#222A38", rough=0.72)
    mat_roof = make_pbr_mat("DuskRoof", "#3A2322", rough=0.65)
    mat_win_warm = make_pbr_mat("WarmWindow", "#FFD28A", rough=0.2, emit_hex="#FFA94D", emit_strength=7.5)
    for bx, by, bw, bh in ((-5.8, 8.8, 4.6, 5.4), (0.2, 9.6, 5.2, 6.6), (6.4, 9.2, 4.8, 5.8)):
        add_bevel_box(sc, "Bld", (bx, by, bh * 0.5), (bw, 3.4, bh), mat_wall, bevel_w=0.04)
        add_bevel_box(sc, "Roof", (bx, by, bh + 0.18), (bw + 0.35, 3.7, 0.32), mat_roof, bevel_w=0.03)
        for wx in (-1.1, 1.1):
            for wz in (2.1, 4.1):
                if wz < bh - 0.8:
                    add_bevel_box(sc, "Win", (bx + wx, by - 1.71, wz), (0.85, 0.05, 1.05), mat_win_warm, bevel_w=0.01)

    # Warm glowing streetlamp bokeh pillars in dusk background
    mat_iron = make_pbr_mat("LampIron", "#1D232B", rough=0.42, metal=0.75)
    mat_lamp = make_pbr_mat("LampGlow", "#FFD384", rough=0.15, emit_hex="#FFB84D", emit_strength=18.0)
    mat_teal_sign = make_pbr_mat("TealNeon", "#24D8C6", rough=0.15, emit_hex="#24D8C6", emit_strength=9.5)
    for lx, ly in ((-4.2, 3.2), (3.4, 3.4), (7.6, 4.0)):
        bpy.ops.mesh.primitive_cylinder_add(radius=0.055, depth=3.8, location=(lx, ly, 1.9))
        pole = bpy.context.active_object
        pole.data.materials.append(mat_iron)
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.19, location=(lx, ly - 0.15, 3.82))
        bulb = bpy.context.active_object
        bulb.data.materials.append(mat_lamp)
    add_bevel_box(sc, "DistantShopSign", (-4.8, 6.95, 2.55), (2.1, 0.16, 0.50), mat_teal_sign, bevel_w=0.03, rot_deg=(0, 0, -6))

    # Import Grandfather's Sedan with true ride height (sill sits 0.19m above asphalt so wheels tuck cleanly in arches)
    car_parts, car_low_z = import_clean_fbx("Car_Sedan.fbx", ground_snap=True)
    ride_lift = 0.19
    car_xform = Matrix.Translation((0.15, 0.35, 0.0)) @ Matrix.Rotation(math.radians(-146.0), 4, "Z")
    for o in car_parts:
        o.matrix_world = car_xform @ Matrix.Translation((0.0, 0.0, ride_lift)) @ o.matrix_world
        for slot in o.material_slots:
            m = slot.material
            if not m or not m.node_tree:
                continue
            bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if not bsdf:
                continue
            nm = m.name.lower()
            if "body" in nm or "paint" in nm:
                bsdf.inputs["Base Color"].default_value = (*srgb_to_lin("#8E151C"), 1.0)
                bsdf.inputs["Roughness"].default_value = 0.16
                bsdf.inputs["Metallic"].default_value = 0.38
                bsdf.inputs["Coat Weight"].default_value = 1.0
            elif "glass" in nm or "window" in nm:
                bsdf.inputs["Base Color"].default_value = (*srgb_to_lin("#0F1824"), 1.0)
                bsdf.inputs["Roughness"].default_value = 0.06
            elif "headlight" in nm or "light" in nm:
                bsdf.inputs["Emission Color"].default_value = (*srgb_to_lin("#FFE09E"), 1.0)
                bsdf.inputs["Emission Strength"].default_value = 16.0

    for wx in (-0.78, 0.78):
        for wy in (1.32, -1.36):
            wheels, _ = import_clean_fbx("Car_Wheel.fbx", ground_snap=False)
            turn = Matrix.Rotation(math.radians(16.0 if wy > 0 else 0.0), 4, "Z")
            flip = Matrix.Rotation(math.pi, 4, "Z") if wx < 0 else Matrix.Identity(4)
            for w in wheels:
                w.matrix_world = car_xform @ Matrix.Translation((wx, wy, 0.33)) @ turn @ flip @ w.matrix_world
                for slot in w.material_slots:
                    wm = slot.material
                    if not wm or not wm.node_tree:
                        continue
                    wbsdf = next((n for n in wm.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                    if wbsdf and ("tire" in wm.name.lower() or "rubber" in wm.name.lower()):
                        wbsdf.inputs["Base Color"].default_value = (*srgb_to_lin("#191C22"), 1.0)
                        wbsdf.inputs["Roughness"].default_value = 0.55

    # Import Deniz's freshly exported 3D Arrival Luggage upright beside the car on the wet asphalt
    lug_path = os.path.join(ROOT, "Assets", "GRIDROAM", "Resources", "WorldKit", "Prop_ArrivalLuggage.fbx")
    if os.path.exists(lug_path):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=lug_path)
        added_lug = [o for o in bpy.data.objects if o not in before]
        bpy.context.view_layer.update()
        lug_objs = [o for o in added_lug if o.type == "MESH" and "LOD0" in o.name]
        mat_leather = make_pbr_mat("LuggageLeather", "#7A4525", rough=0.38, coat=0.3)
        for lo in lug_objs:
            mw = lo.matrix_world.copy()
            lo.parent = None
            lo.data.materials.clear()
            lo.data.materials.append(mat_leather)
            lo.matrix_world = Matrix.Translation((-1.95, -0.85, 0.0)) @ Matrix.Rotation(math.radians(28.0), 4, "Z") @ Matrix.Scale(1.05, 4) @ mw
        for o in added_lug:
            if o not in lug_objs:
                bpy.data.objects.remove(o, do_unlink=True)

    # Low-angle cinematic 40mm lens framing the full hero sedan & arrival luggage
    cam_data = bpy.data.cameras.new("DossierCam")
    cam_data.lens = 40.0
    cam_data.dof.use_dof = True
    cam_data.dof.focus_distance = 5.1
    cam_data.dof.aperture_fstop = 3.2
    cam = bpy.data.objects.new("DossierCam", cam_data)
    cam.location = (-2.55, -4.85, 1.18)
    target = Vector((-0.15, 0.30, 0.78))
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(cam)
    sc.camera = cam

    add_area_light(sc, "SunsetKey", (-5.5, -3.8, 3.6), (-0.2, 0.2, 0.8), 3.8, 560.0, "#FFB25E")
    add_area_light(sc, "BosphorusRim", (5.0, 3.8, 3.2), (0.1, 0.3, 0.9), 4.2, 440.0, "#46D6FF")
    add_area_light(sc, "HoodSpec", (-0.2, -2.0, 4.4), (0.1, 0.2, 0.8), 3.4, 210.0, "#FFF3DC")

    sc.render.filepath = out_path
    bpy.ops.render.render(write_still=True)
    print("Rendered GTA Dossier Sedan Dusk:", out_path)


META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
  isReadable: 0
  maxTextureSize: {max_size}
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: {alpha}
  textureType: 8
  textureShape: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: iPhone
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: 49
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 1
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Android
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: 49
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 1
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

FOLDER_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def write_meta(path, alpha=1, max_size=1024):
    meta_path = path + ".meta"
    if os.path.exists(meta_path):
        return
    rel = os.path.relpath(path, ROOT).replace("\\", "/")
    guid = hashlib.md5(rel.encode("utf-8")).hexdigest()
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(META_TEMPLATE.format(guid=guid, alpha=alpha, max_size=max_size))


def ensure_folder_meta(folder_path):
    meta_path = folder_path.rstrip("/\\") + ".meta"
    if os.path.exists(meta_path):
        return
    rel = os.path.relpath(folder_path, ROOT).replace("\\", "/")
    guid = hashlib.md5(rel.encode("utf-8")).hexdigest()
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(FOLDER_META_TEMPLATE.format(guid=guid))


def main():
    ensure_folder_meta(OUT_DIR)
    tr_path = os.path.join(OUT_DIR, "gta_wordmark_tr.png")
    en_path = os.path.join(OUT_DIR, "gta_wordmark_en.png")
    dossier_path = os.path.join(OUT_DIR, "dossier_sedan_dusk.png")
    badge_path = os.path.join(OUT_DIR, "badge_compass_key.png")

    render_gta_wordmark("BİZİM", "DÜNYAMIZ", tr_path)
    write_meta(tr_path, alpha=1, max_size=1024)

    render_gta_wordmark("OUR", "WORLD", en_path)
    write_meta(en_path, alpha=1, max_size=1024)

    render_dossier_sedan_dusk(dossier_path)
    write_meta(dossier_path, alpha=0, max_size=512)

    render_compass_key_badge(badge_path)
    write_meta(badge_path, alpha=1, max_size=512)

    print("ALL CINEMATIC BLENDER ASSETS COMPLETE")


if __name__ == "__main__":
    main()
