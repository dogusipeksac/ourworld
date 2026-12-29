"""
GRIDROAM Realism Overhaul — Blender Hard-Surface Remodeling Script (Scene-FileID Safe!)
Upgrades Istanbul_WaterJug.fbx, Istanbul_ATM.fbx, and Gas_FuelPump.fbx IN PLACE while preserving
the EXACT original Blender object & mesh data-block names so all pre-baked scene FileID references
in GRIDROAM_GarageHarbor_Test.unity upgrade automatically with ZERO missing meshes!
Also exports 3-LOD variants under Assets/GRIDROAM/Art/Models/Blender/LODs/ for runtime/prefab use.
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector, Matrix

REPO = "/Users/dogusipeksac/Desktop/Dogus Store Apps/Yayınlanacak/GRIDROAM"
OUT_FBX_DIR = os.path.join(REPO, "Assets/GRIDROAM/Art/Models/Blender")
OUT_LOD_DIR = os.path.join(OUT_FBX_DIR, "LODs")
SRC_BLEND_DIR = os.path.join(REPO, "Tools/Blender/Sources")
os.makedirs(OUT_LOD_DIR, exist_ok=True)
os.makedirs(SRC_BLEND_DIR, exist_ok=True)


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, rgba, metallic=0.0, roughness=0.45, emission=None):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if emission is not None and "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = emission
            bsdf.inputs["Emission Strength"].default_value = 1.6
    return mat


def finalize_mesh(obj, mesh_name):
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.02)
    bpy.ops.object.mode_set(mode="OBJECT")
    for p in obj.data.polygons:
        p.use_smooth = True
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    obj.data.name = mesh_name
    obj.select_set(False)
    return obj


def create_box_obj(name, center, size, mat, bevel_w=0.008, segments=2):
    mesh = bpy.data.meshes.new(name + "_tmp")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    bm = bmesh.new()
    m = Matrix.Translation(center) @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    bmesh.ops.create_cube(bm, size=1.0, matrix=m)
    if bevel_w > 0.0005 and segments > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel_w, segments=segments, affect="EDGES", clamp_overlap=True)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    return obj


def create_lathe_obj(name, profile_rz, radial_segs, mat, close_bottom=False, close_top=False):
    mesh = bpy.data.meshes.new(name + "_tmp")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    bm = bmesh.new()
    rings = []
    for r, z in profile_rz:
        ring = []
        for s in range(radial_segs):
            ang = (2.0 * math.pi * s) / radial_segs
            ring.append(bm.verts.new((math.cos(ang) * r, math.sin(ang) * r, z)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(radial_segs):
            sn = (s + 1) % radial_segs
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
    if close_bottom and rings:
        bc = bm.verts.new((0.0, 0.0, profile_rz[0][1] + 0.006))
        for s in range(radial_segs):
            bm.faces.new((rings[0][(s + 1) % radial_segs], rings[0][s], bc))
    if close_top and rings:
        tc = bm.verts.new((0.0, 0.0, profile_rz[-1][1]))
        for s in range(radial_segs):
            bm.faces.new((rings[-1][s], rings[-1][(s + 1) % radial_segs], tc))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    return obj


def create_tube(name, pts, radius, radial_segs, mat):
    mesh = bpy.data.meshes.new(name + "_tmp")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    bm = bmesh.new()
    rings = []
    n = len(pts)
    for idx, p in enumerate(pts):
        p = Vector(p)
        tan = (Vector(pts[1]) - p).normalized() if idx == 0 else ((p - Vector(pts[idx - 1])).normalized() if idx == n - 1 else (Vector(pts[idx + 1]) - Vector(pts[idx - 1])).normalized())
        up = Vector((0, 0, 1)) if abs(tan.z) < 0.92 else Vector((1, 0, 0))
        side = tan.cross(up).normalized()
        norm = side.cross(tan).normalized()
        ring = [bm.verts.new(p + (side * math.cos(2 * math.pi * s / radial_segs) + norm * math.sin(2 * math.pi * s / radial_segs)) * radius) for s in range(radial_segs)]
        rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(radial_segs):
            sn = (s + 1) % radial_segs
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    return obj


def join_parts(parts, obj_name, mesh_name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    res = bpy.context.active_object
    res.name = obj_name
    return finalize_mesh(res, mesh_name)


def export_fbx(filepath, blend_name=None):
    if blend_name:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SRC_BLEND_DIR, blend_name))
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=False,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        bake_anim=False,
    )
    total = 0
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.data.calc_loop_triangles()
            total += len(o.data.loop_triangles)
    print(f"[EXPORTED] {os.path.basename(filepath)} -> {total} tris across {len([o for o in bpy.data.objects if o.type=='MESH'])} meshes")


# =============================================================================
# 1. ISTANBUL 19L DAMACANA (Preserves exact scene FileIDs: Cylinder..Cylinder.005)
# =============================================================================
def build_damacana():
    reset_scene()
    m_water = make_mat("Water", (0.58, 0.84, 0.96, 1.0), metallic=0.05, roughness=0.08)
    m_cap = make_mat("CobaltBlue", (0.06, 0.28, 0.72, 1.0), metallic=0.0, roughness=0.32)

    # 1. Damacana_Body (mesh="Cylinder"): sculpted base + main ribbed body + hollow ergonomic side handle
    body_prof = [
        (0.118, 0.000), (0.132, 0.008), (0.139, 0.024), (0.140, 0.075),
        (0.131, 0.088), (0.131, 0.104), (0.140, 0.116), (0.140, 0.172),
        (0.130, 0.184), (0.130, 0.204), (0.140, 0.216), (0.140, 0.276),
        (0.131, 0.288), (0.131, 0.304), (0.139, 0.316),
    ]
    handle_pts = [
        (0.122, 0.0, 0.352), (0.152, 0.0, 0.338), (0.158, 0.0, 0.285),
        (0.156, 0.0, 0.228), (0.148, 0.0, 0.192), (0.126, 0.0, 0.180),
    ]
    p_body = [
        create_lathe_obj("b0", body_prof, 24, m_water, close_bottom=True, close_top=False),
        create_tube("h0", handle_pts, 0.0115, 10, m_water),
    ]
    join_parts(p_body, "Damacana_Body", "Cylinder")

    # 2. Damacana_Ring1 (mesh="Cylinder.001"): sculpted lower structural reinforcement rib collar
    r1_prof = [(0.138, 0.122), (0.143, 0.130), (0.143, 0.144), (0.138, 0.152)]
    join_parts([create_lathe_obj("r1", r1_prof, 24, m_water)], "Damacana_Ring1", "Cylinder.001")

    # 3. Damacana_Ring2 (mesh="Cylinder.002"): sculpted upper structural reinforcement rib collar
    r2_prof = [(0.138, 0.226), (0.143, 0.234), (0.143, 0.248), (0.138, 0.256)]
    join_parts([create_lathe_obj("r2", r2_prof, 24, m_water)], "Damacana_Ring2", "Cylinder.002")

    # 4. Damacana_Shoulder (mesh="Cylinder.003"): smooth tapered dome shoulder
    sh_prof = [(0.139, 0.314), (0.135, 0.342), (0.124, 0.372), (0.102, 0.400), (0.072, 0.424), (0.044, 0.442)]
    join_parts([create_lathe_obj("sh", sh_prof, 24, m_water)], "Damacana_Shoulder", "Cylinder.003")

    # 5. Damacana_Neck (mesh="Cylinder.004"): beveled neck + anti-slip carry collar ring
    nk_prof = [(0.044, 0.440), (0.031, 0.452), (0.031, 0.474), (0.0365, 0.478), (0.0365, 0.486), (0.030, 0.490), (0.029, 0.500)]
    join_parts([create_lathe_obj("nk", nk_prof, 20, m_water)], "Damacana_Neck", "Cylinder.004")

    # 6. Damacana_Cap (mesh="Cylinder.005"): ribbed blue tamper-evident seal cap
    cp_prof = [(0.032, 0.485), (0.0335, 0.492), (0.033, 0.514), (0.030, 0.520), (0.020, 0.521)]
    join_parts([create_lathe_obj("cp", cp_prof, 20, m_cap, close_bottom=False, close_top=True)], "Damacana_Cap", "Cylinder.005")

    export_fbx(os.path.join(OUT_FBX_DIR, "Istanbul_WaterJug.fbx"), "Istanbul_WaterJug.blend")

    # Also build standalone 3-LOD variant for future/runtime spawns
    reset_scene()
    m_water = make_mat("Water", (0.58, 0.84, 0.96, 1.0), metallic=0.05, roughness=0.08)
    m_cap = make_mat("CobaltBlue", (0.06, 0.28, 0.72, 1.0), metallic=0.0, roughness=0.32)
    full_prof = body_prof + sh_prof[1:] + nk_prof[1:]
    for lod_name, segs, h_segs in [("Damacana_LOD0", 24, 8), ("Damacana_LOD1", 14, 6), ("Damacana_LOD2", 8, 0)]:
        parts = [create_lathe_obj("b", full_prof, segs, m_water, True, False), create_lathe_obj("c", cp_prof, max(8, segs // 2), m_cap, False, True)]
        if h_segs > 0:
            parts.append(create_tube("h", handle_pts, 0.0115, h_segs, m_water))
        join_parts(parts, lod_name, lod_name)
    export_fbx(os.path.join(OUT_LOD_DIR, "Istanbul_WaterJug_LOD.fbx"))


# =============================================================================
# 2. ISTANBUL STREET ATM (Preserves exact scene FileIDs: Cube..Cube.009)
# =============================================================================
def build_atm():
    reset_scene()
    m_teal = make_mat("AccentTeal", (0.08, 0.54, 0.58, 1.0), metallic=0.18, roughness=0.34)
    m_chrome = make_mat("Chrome", (0.86, 0.88, 0.90, 1.0), metallic=0.95, roughness=0.18)
    m_cobalt = make_mat("CobaltBlue", (0.09, 0.24, 0.48, 1.0), metallic=0.20, roughness=0.36)
    m_screen = make_mat("LitScreen", (0.28, 0.68, 0.95, 1.0), metallic=0.05, roughness=0.12, emission=(0.35, 0.72, 1.0, 1.0))
    m_dark = make_mat("TrimDark", (0.14, 0.15, 0.17, 1.0), metallic=0.35, roughness=0.45)

    # Exact 10 original object + mesh names from HEAD:
    join_parts([
        create_box_obj("cab", (0, -0.02, 1.08), (0.96, 0.66, 1.94), m_cobalt, 0.014, 2),
        create_box_obj("wl", (-0.51, 0.14, 1.12), (0.09, 0.94, 2.00), m_cobalt, 0.010, 2),
        create_box_obj("wr", (0.51, 0.14, 1.12), (0.09, 0.94, 2.00), m_cobalt, 0.010, 2),
    ], "ATM_Body", "Cube")

    join_parts([
        create_box_obj("pl", (0, 0.02, 0.06), (1.08, 0.82, 0.12), m_dark, 0.012, 2),
        create_box_obj("v0", (0, 0.315, 0.26), (0.56, 0.018, 0.018), m_dark, 0.002, 1),
        create_box_obj("v1", (0, 0.315, 0.31), (0.56, 0.018, 0.018), m_dark, 0.002, 1),
        create_box_obj("v2", (0, 0.315, 0.36), (0.56, 0.018, 0.018), m_dark, 0.002, 1),
    ], "ATM_BasePlinth", "Cube.001")

    join_parts([
        create_box_obj("can", (0, 0.16, 2.13), (1.12, 1.02, 0.18), m_teal, 0.012, 2),
        create_box_obj("bar", (0, 0.318, 0.45), (0.82, 0.022, 0.055), m_teal, 0.004, 1),
    ], "ATM_TopCanopy", "Cube.002")

    join_parts([
        create_box_obj("sgn", (0, 0.65, 2.13), (0.94, 0.04, 0.11), m_screen, 0.004, 1),
    ], "ATM_SignStrip", "Cube.003")

    fas_parts = [
        create_box_obj("fas", (0, 0.31, 1.48), (0.84, 0.06, 0.64), m_chrome, 0.008, 2),
        create_box_obj("vis", (-0.06, 0.39, 1.69), (0.48, 0.12, 0.024), m_chrome, 0.004, 1),
        create_box_obj("rcp", (0.28, 0.352, 1.38), (0.11, 0.03, 0.045), m_chrome, 0.003, 1),
    ]
    for row in range(4):
        bz = 1.39 + row * 0.072
        fas_parts.append(create_box_obj(f"bl{row}", (-0.31, 0.35, bz), (0.028, 0.024, 0.022), m_chrome, 0.002, 1))
        fas_parts.append(create_box_obj(f"br{row}", (0.18, 0.35, bz), (0.028, 0.024, 0.022), m_chrome, 0.002, 1))
    join_parts(fas_parts, "ATM_Fascia", "Cube.004")

    join_parts([
        create_box_obj("scr", (-0.06, 0.348, 1.50), (0.44, 0.02, 0.34), m_screen, 0.0, 0),
    ], "ATM_Screen", "Cube.005")

    join_parts([
        create_box_obj("shf", (0, 0.40, 1.04), (0.84, 0.26, 0.14), m_dark, 0.010, 2),
        create_box_obj("pgl", (-0.23, 0.44, 1.15), (0.016, 0.17, 0.075), m_dark, 0.003, 1),
        create_box_obj("pgr", (0.03, 0.44, 1.15), (0.016, 0.17, 0.075), m_dark, 0.003, 1),
    ], "ATM_KeypadShelf", "Cube.006")

    join_parts([
        create_box_obj("kpd", (-0.10, 0.44, 1.115), (0.24, 0.16, 0.018), m_chrome, 0.003, 1),
    ], "ATM_Keypad", "Cube.007")

    join_parts([
        create_box_obj("crd", (0.28, 0.358, 1.52), (0.12, 0.05, 0.09), m_teal, 0.004, 1),
        create_box_obj("nfc", (0.24, 0.44, 1.115), (0.12, 0.12, 0.014), m_teal, 0.003, 1),
    ], "ATM_CardSlot", "Cube.008")

    join_parts([
        create_box_obj("csh", (-0.04, 0.335, 0.85), (0.38, 0.05, 0.11), m_dark, 0.005, 1),
        create_box_obj("lip", (-0.04, 0.362, 0.82), (0.34, 0.025, 0.02), m_dark, 0.003, 1),
    ], "ATM_CashSlot", "Cube.009")

    export_fbx(os.path.join(OUT_FBX_DIR, "Istanbul_ATM.fbx"), "Istanbul_ATM.blend")


# =============================================================================
# 3. GAS FUEL PUMP (Preserves exact scene FileID: Gas_FuelPump / Pump_Plinth_Mesh)
# =============================================================================
def build_fuel_pump():
    reset_scene()
    m_teal = make_mat("AccentTeal", (0.08, 0.56, 0.54, 1.0), metallic=0.22, roughness=0.34)
    m_chrome = make_mat("Chrome", (0.88, 0.90, 0.92, 1.0), metallic=0.96, roughness=0.16)
    m_conc = make_mat("Concrete", (0.72, 0.71, 0.68, 1.0), metallic=0.0, roughness=0.78)
    m_screen = make_mat("LitScreen", (0.20, 0.85, 0.55, 1.0), metallic=0.05, roughness=0.15, emission=(0.25, 0.85, 0.52, 1.0))
    m_stone = make_mat("StoneTrim", (0.84, 0.84, 0.82, 1.0), metallic=0.05, roughness=0.45)
    m_dark = make_mat("TrimDark", (0.14, 0.15, 0.17, 1.0), metallic=0.35, roughness=0.48)
    m_rubber = make_mat("WheelRubber", (0.10, 0.10, 0.11, 1.0), metallic=0.0, roughness=0.72)

    parts = [
        create_box_obj("isl", (0, 0, 0.075), (1.38, 0.70, 0.15), m_conc, 0.012, 2),
        create_box_obj("low", (0, 0, 0.56), (0.94, 0.50, 0.84), m_stone, 0.010, 2),
        create_box_obj("kck", (0, 0, 0.18), (0.96, 0.52, 0.07), m_dark, 0.004, 1),
        create_box_obj("cl", (-0.54, 0, 1.08), (0.12, 0.44, 1.88), m_teal, 0.010, 2),
        create_box_obj("cr", (0.54, 0, 1.08), (0.12, 0.44, 1.88), m_teal, 0.010, 2),
        create_box_obj("top", (0, 0, 1.98), (1.26, 0.54, 0.22), m_teal, 0.010, 2),
        create_box_obj("trm", (0, 0, 1.86), (1.28, 0.56, 0.03), m_chrome, 0.004, 1),
        create_box_obj("mtr", (0, 0, 1.46), (0.92, 0.44, 0.56), m_dark, 0.010, 2),
        create_box_obj("sf", (0, 0.225, 1.50), (0.72, 0.02, 0.30), m_screen, 0.0, 0),
        create_box_obj("sb", (0, -0.225, 1.50), (0.72, 0.02, 0.30), m_screen, 0.0, 0),
        create_box_obj("fp", (0, 0.255, 0.58), (0.78, 0.018, 0.64), m_stone, 0.005, 1),
        create_box_obj("bp", (0, -0.255, 0.58), (0.78, 0.018, 0.64), m_stone, 0.005, 1),
    ]
    for side_y in (-0.23, 0.23):
        for b_i in range(4):
            parts.append(create_box_obj(f"g{side_y}_{b_i}", (-0.27 + b_i * 0.18, side_y, 1.27), (0.12, 0.025, 0.08), m_chrome if b_i % 2 == 0 else m_teal, 0.003, 1))
    for sx in (-1.0, 1.0):
        parts.append(create_box_obj(f"bt{sx}", (sx * 0.47, 0.10, 1.04), (0.10, 0.14, 0.24), m_dark, 0.005, 1))
        parts.append(create_box_obj(f"nz{sx}", (sx * 0.50, 0.10, 1.06), (0.06, 0.11, 0.16), m_chrome, 0.004, 1))
        hose_pts = [(sx * 0.56, 0.08, 1.76), (sx * 0.64, 0.10, 1.40), (sx * 0.66, 0.11, 0.96), (sx * 0.63, 0.10, 0.66), (sx * 0.56, 0.10, 0.64), (sx * 0.51, 0.10, 0.84), (sx * 0.50, 0.10, 0.98)]
        parts.append(create_tube(f"hs{sx}", hose_pts, 0.017, 10, m_rubber))
    for cx in (-0.64, 0.64):
        for cy in (-0.29, 0.29):
            parts.append(create_box_obj(f"bl{cx}_{cy}", (cx, cy, 0.24), (0.06, 0.06, 0.18), m_chrome, 0.004, 1))

    join_parts(parts, "Gas_FuelPump", "Pump_Plinth_Mesh")
    export_fbx(os.path.join(OUT_FBX_DIR, "Gas_FuelPump.fbx"), "Gas_FuelPump.blend")


if __name__ == "__main__":
    build_damacana()
    build_atm()
    build_fuel_pump()
    print("=== ALL 3 SCENE-COMPATIBLE BLENDER PROPS REMODELED ===")
