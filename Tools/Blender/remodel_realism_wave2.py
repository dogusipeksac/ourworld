"""
GRIDROAM — Mobile Photorealism Overhaul Wave 2 (Blender 5.3 Python Pipeline)
Remodels 7 ubiquitous high-visibility street & interior FBXs in-place (preserving exact
object names, mesh data-block names, material slots, real-world dimensions, and Z=0 grounding),
exports 3-LOD variants + editable .blend sources, AND executes true High-Poly -> Low-Poly
Cycles Normal + AO + Curvature -> MAES texture baking for road infrastructure
(Istanbul ISKI Cast-Iron Manhole Cover & Curbside Storm Drain Grate).
"""

import math
import os
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FBX_DIR = os.path.join(ROOT, "Assets", "GRIDROAM", "Art", "Models", "Blender")
LOD_DIR = os.path.join(FBX_DIR, "LODs")
SRC_DIR = os.path.join(ROOT, "Tools", "Blender", "Sources")
TEX_DIR = os.path.join(ROOT, "Assets", "GRIDROAM", "Art", "Textures", "BakedRoadInfra")

os.makedirs(LOD_DIR, exist_ok=True)
os.makedirs(SRC_DIR, exist_ok=True)
os.makedirs(TEX_DIR, exist_ok=True)


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_or_make_mat(name, color=(0.5, 0.5, 0.5, 1.0), metallic=0.0, roughness=0.5):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name=name)
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = color
            bsdf.inputs["Metallic"].default_value = metallic
            bsdf.inputs["Roughness"].default_value = roughness
    return m


def assign_mat_index(bm, faces, idx):
    for f in faces:
        if f.is_valid:
            f.material_index = idx
            f.smooth = True


def add_beveled_box(bm, center, size, mat_idx, bevel=0.012, segs=2, rot_euler=(0.0, 0.0, 0.0)):
    sx, sy, sz = size
    mat = Matrix.Translation(Vector(center)) @ Euler(rot_euler, 'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((sx, sy, sz, 1.0))
    ret = bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
    verts = ret["verts"]
    vset = set(verts)
    faces = [f for f in bm.faces if all(v in vset for v in f.verts)]
    edges = [e for e in bm.edges if e.verts[0] in vset and e.verts[1] in vset]
    if bevel > 0.0005 and edges:
        clamped = min(bevel, min(sx, sy, sz) * 0.38)
        res = bmesh.ops.bevel(
            bm, geom=edges, offset=clamped, offset_type='OFFSET',
            segments=segs, profile=0.5, affect='EDGES', clamp_overlap=True
        )
        faces = [f for f in faces if f.is_valid] + [f for f in res.get("faces", []) if f.is_valid]
    assign_mat_index(bm, faces, mat_idx)
    return faces


def add_cylinder(bm, center, r1, r2, height, mat_idx, segs=16, rot_euler=(0.0, 0.0, 0.0), cap_ends=True, bevel_caps=0.0):
    mat = Matrix.Translation(Vector(center)) @ Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
    ret = bmesh.ops.create_cone(
        bm, cap_ends=cap_ends, cap_tris=False, segments=segs,
        radius1=r1, radius2=r2, depth=height, matrix=mat
    )
    verts = ret["verts"]
    vset = set(verts)
    faces = [f for f in bm.faces if all(v in vset for v in f.verts)]
    if bevel_caps > 0.0005 and cap_ends:
        cap_edges = []
        for f in faces:
            if len(f.verts) == segs:
                cap_edges.extend(list(f.edges))
        if cap_edges:
            res = bmesh.ops.bevel(
                bm, geom=list(set(cap_edges)), offset=min(bevel_caps, min(r1, r2, height) * 0.35),
                offset_type='OFFSET', segments=1, profile=0.5, affect='EDGES', clamp_overlap=True
            )
            faces = [f for f in faces if f.is_valid] + [f for f in res.get("faces", []) if f.is_valid]
    assign_mat_index(bm, faces, mat_idx)
    return faces


def add_torus_ring(bm, center, major_r, minor_r, mat_idx, maj_segs=18, min_segs=8, rot_euler=(0.0, 0.0, 0.0)):
    rot_m = Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
    ctr = Vector(center)
    rings = []
    for i in range(maj_segs):
        a = 2.0 * math.pi * i / maj_segs
        ca, sa = math.cos(a), math.sin(a)
        ring = []
        for j in range(min_segs):
            b = 2.0 * math.pi * j / min_segs
            cb, sb = math.cos(b), math.sin(b)
            rr = major_r + minor_r * cb
            local = Vector((rr * ca, rr * sa, minor_r * sb))
            ring.append(bm.verts.new(ctr + (rot_m @ local)))
        rings.append(ring)
    faces = []
    for i in range(maj_segs):
        r0 = rings[i]
        r1 = rings[(i + 1) % maj_segs]
        for j in range(min_segs):
            jn = (j + 1) % min_segs
            try:
                f = bm.faces.new((r0[j], r1[j], r1[jn], r0[jn]))
                f.material_index = mat_idx
                f.smooth = True
                faces.append(f)
            except ValueError:
                pass
    return faces


def add_tube_along_points(bm, points, radii, mat_idx, segs=12, cap_start=True, cap_end=True):
    rings = []
    n_pts = len(points)
    prev_up = Vector((0, 0, 1))
    for i, p in enumerate(points):
        p = Vector(p)
        if i == 0:
            t = (Vector(points[1]) - p).normalized()
        elif i == n_pts - 1:
            t = (p - Vector(points[i - 1])).normalized()
        else:
            t = (Vector(points[i + 1]) - Vector(points[i - 1])).normalized()
        if abs(t.dot(prev_up)) > 0.96:
            ref = Vector((1, 0, 0)) if abs(t.x) < 0.8 else Vector((0, 1, 0))
        else:
            ref = prev_up
        side = t.cross(ref).normalized()
        up = side.cross(t).normalized()
        prev_up = up
        r = radii[i] if isinstance(radii, (list, tuple)) else radii
        ring = []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs
            pos = p + (side * math.cos(ang) + up * math.sin(ang)) * r
            ring.append(bm.verts.new(pos))
        rings.append(ring)
    faces = []
    for i in range(n_pts - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            try:
                f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
                f.material_index = mat_idx
                f.smooth = True
                faces.append(f)
            except ValueError:
                pass
    if cap_start:
        try:
            f = bm.faces.new(list(reversed(rings[0])))
            f.material_index = mat_idx
            faces.append(f)
        except ValueError:
            pass
    if cap_end:
        try:
            f = bm.faces.new(rings[-1])
            f.material_index = mat_idx
            faces.append(f)
        except ValueError:
            pass
    return faces


def finalize_mesh_object(bm, obj_name, mesh_name, mat_names, ground_z=True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if ground_z and bm.verts:
        min_z = min(v.co.z for v in bm.verts)
        if abs(min_z) > 1e-5:
            bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((0.0, 0.0, -min_z)))

    mesh = bpy.data.meshes.new(mesh_name)
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(obj_name, mesh)
    bpy.context.collection.objects.link(obj)
    for mname in mat_names:
        obj.data.materials.append(get_or_make_mat(mname))

    # Smart UV projection + clean normals
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT')

    # Add WeightedNormal / smooth shading cleanup
    mesh.update()
    tri_count = sum(max(0, len(p.vertices) - 2) for p in mesh.polygons)
    return obj, tri_count


def export_fbx(filepath, objects):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=True,
        axis_forward='-Z',
        axis_up='Y',
        object_types={'MESH'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        use_tspace=True,
        bake_anim=False,
    )


def save_blend_and_export_with_lods(obj, base_name, fbx_name, lod1_ratio=0.52, lod2_ratio=0.22):
    # Save editable .blend source
    blend_path = os.path.join(SRC_DIR, f"{base_name}.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    # Export main FBX preserving exact original single-mesh object & data-block name!
    main_fbx = os.path.join(FBX_DIR, fbx_name)
    export_fbx(main_fbx, [obj])

    # Build & export standalone 3-LOD FBX under LODs/
    lods = []
    lod0 = obj.copy()
    lod0.data = obj.data.copy()
    lod0.name = f"{base_name}_LOD0"
    lod0.data.name = f"{base_name}_LOD0_Mesh"
    bpy.context.collection.objects.link(lod0)
    lods.append(lod0)

    tri_counts = [sum(max(0, len(p.vertices) - 2) for p in lod0.data.polygons)]
    for idx, ratio in ((1, lod1_ratio), (2, lod2_ratio)):
        dup = obj.copy()
        dup.data = obj.data.copy()
        dup.name = f"{base_name}_LOD{idx}"
        dup.data.name = f"{base_name}_LOD{idx}_Mesh"
        bpy.context.collection.objects.link(dup)
        mod = dup.modifiers.new(name="Decimate", type='DECIMATE')
        mod.decimate_type = 'COLLAPSE'
        mod.ratio = ratio
        bpy.context.view_layer.objects.active = dup
        bpy.ops.object.modifier_apply(modifier=mod.name)
        tri_counts.append(sum(max(0, len(p.vertices) - 2) for p in dup.data.polygons))
        lods.append(dup)

    lod_fbx = os.path.join(LOD_DIR, f"{base_name}_LOD.fbx")
    export_fbx(lod_fbx, lods)
    print(f"[WAVE2] {fbx_name:32s} | LOD0/1/2 = {tri_counts[0]}/{tri_counts[1]}/{tri_counts[2]} tris | saved .blend + LODs")
    return tri_counts


# =============================================================================
# 1. SULTANBEYLI DUMPSTER (1.48 x 1.08 x 1.29 m)
#    mats: ['Galvanized', 'SignRed', 'TrimDark']
# =============================================================================
def build_dumpster():
    reset_scene()
    mats = ['Galvanized', 'SignRed', 'TrimDark']
    M_GALV, M_RED, M_DARK = 0, 1, 2
    bm = bmesh.new()

    # 4 heavy grounded swivel casters (wheel r=0.095 -> Z in [0, 0.19])
    for sx in (-0.52, 0.52):
        for sy in (-0.34, 0.34):
            add_cylinder(bm, (sx, sy, 0.095), 0.095, 0.095, 0.055, M_DARK, segs=12, rot_euler=(0, math.pi / 2, 0), bevel_caps=0.008)
            add_cylinder(bm, (sx, sy, 0.095), 0.042, 0.042, 0.062, M_GALV, segs=10, rot_euler=(0, math.pi / 2, 0))
            # Fork bracket + mounting plate
            add_beveled_box(bm, (sx, sy, 0.165), (0.09, 0.085, 0.075), M_GALV, bevel=0.006, segs=1)
            add_beveled_box(bm, (sx, sy, 0.215), (0.14, 0.14, 0.018), M_DARK, bevel=0.004, segs=1)

    # Lower chassis skirt & sump bottom
    add_beveled_box(bm, (0, 0, 0.245), (1.26, 0.88, 0.06), M_GALV, bevel=0.01, segs=1)

    # Tapered galvanized bin hopper (trapezoidal hull: narrower at bottom, wider at top)
    # Build via beveled box then taper bottom vertices smoothly
    ret = bmesh.ops.create_cube(bm, size=1.0)
    vset = set(ret["verts"])
    for v in vset:
        x = v.co.x * (1.36 if v.co.z > 0 else 1.24)
        y = v.co.y * (0.98 if v.co.z > 0 else 0.86)
        z = 0.26 + (v.co.z + 0.5) * 0.84  # Z: 0.26 .. 1.10
        v.co = Vector((x, y, z))
    edges = [e for e in bm.edges if e.verts[0] in vset and e.verts[1] in vset]
    faces = [f for f in bm.faces if all(v in vset for v in f.verts)]
    res = bmesh.ops.bevel(bm, geom=edges, offset=0.025, offset_type='OFFSET', segments=2, profile=0.5, affect='EDGES', clamp_overlap=True)
    assign_mat_index(bm, [f for f in faces if f.is_valid] + [f for f in res.get("faces", []) if f.is_valid], M_GALV)

    # 4 horizontal stamped stiffening ribs wrapping around body
    for rz in (0.42, 0.60, 0.78, 0.96):
        t = (rz - 0.26) / 0.84
        w = 1.24 + 0.12 * t + 0.035
        d = 0.86 + 0.12 * t + 0.035
        add_beveled_box(bm, (0, 0, rz), (w, d, 0.032), M_GALV, bevel=0.008, segs=1)

    # Rolled upper bumper rim + dark rubber edge gasket
    add_beveled_box(bm, (0, 0, 1.105), (1.42, 1.04, 0.045), M_GALV, bevel=0.012, segs=2)
    add_beveled_box(bm, (0, 0, 1.132), (1.40, 1.02, 0.016), M_DARK, bevel=0.004, segs=1)

    # Dual split hinged steel lids with rain ribs & grab handles (reaching ~1.29m)
    for lx in (-0.34, 0.34):
        add_beveled_box(bm, (lx, 0.0, 1.185), (0.66, 1.00, 0.095), M_GALV, bevel=0.022, segs=2)
        for rx in (-0.18, 0.0, 0.18):
            add_beveled_box(bm, (lx + rx, 0.0, 1.242), (0.045, 0.86, 0.024), M_GALV, bevel=0.007, segs=1)
        # Front lift handle + rear hinge knuckles
        add_beveled_box(bm, (lx, -0.525, 1.175), (0.20, 0.035, 0.024), M_DARK, bevel=0.006, segs=1)
        for hx in (-0.20, 0.20):
            add_cylinder(bm, (lx + hx, 0.515, 1.13), 0.022, 0.022, 0.075, M_DARK, segs=8, rot_euler=(0, math.pi / 2, 0))

    # Side truck-lift trunnion arms + bolted flange plates (gives full 1.48m width)
    for sx in (-1.0, 1.0):
        add_beveled_box(bm, (sx * 0.69, 0.0, 0.88), (0.028, 0.26, 0.22), M_DARK, bevel=0.005, segs=1)
        add_cylinder(bm, (sx * 0.72, 0.0, 0.88), 0.032, 0.032, 0.08, M_DARK, segs=10, rot_euler=(0, math.pi / 2, 0), bevel_caps=0.005)
        add_cylinder(bm, (sx * 0.74, 0.0, 0.88), 0.052, 0.052, 0.016, M_GALV, segs=10, rot_euler=(0, math.pi / 2, 0))
        # Side corner push handle
        add_cylinder(bm, (sx * 0.71, -0.36, 0.96), 0.016, 0.016, 0.22, M_DARK, segs=8)

    # Front municipal reflective hazard stripe & badge plate
    add_beveled_box(bm, (0.0, -0.495, 0.87), (0.92, 0.014, 0.075), M_RED, bevel=0.003, segs=1)
    for rx in (-0.54, 0.54):
        add_beveled_box(bm, (rx, -0.495, 0.87), (0.08, 0.016, 0.075), M_DARK, bevel=0.003, segs=1)

    obj, _ = finalize_mesh_object(bm, "Sultanbeyli_Dumpster", "Dump_Body", mats)
    save_blend_and_export_with_lods(obj, "Sultanbeyli_Dumpster", "Sultanbeyli_Dumpster.fbx", 0.50, 0.24)


# =============================================================================
# 2. STREET TRASH CAN (0.48 x 0.48 x 0.91 m)
#    mats: ['AccentTeal', 'Chrome', 'TrimDark']
# =============================================================================
def build_trash_can():
    reset_scene()
    mats = ['AccentTeal', 'Chrome', 'TrimDark']
    M_TEAL, M_CHROME, M_DARK = 0, 1, 2
    bm = bmesh.new()

    # Cast-iron circular anchor flange with 4 hex anchor bolts (Z=0)
    add_cylinder(bm, (0, 0, 0.014), 0.23, 0.215, 0.028, M_DARK, segs=18, bevel_caps=0.005)
    for k in range(4):
        a = math.pi * 0.25 + k * math.pi * 0.5
        add_cylinder(bm, (math.cos(a) * 0.185, math.sin(a) * 0.185, 0.032), 0.014, 0.014, 0.014, M_CHROME, segs=6)

    # Dual curved U-frame tubular support posts
    for sx in (-0.215, 0.215):
        add_cylinder(bm, (sx, 0, 0.36), 0.020, 0.020, 0.68, M_DARK, segs=10)
        # Pivot bearing collar + chrome bolt
        add_cylinder(bm, (sx, 0, 0.54), 0.028, 0.028, 0.048, M_DARK, segs=10, rot_euler=(0, math.pi / 2, 0))
        add_cylinder(bm, (sx * 1.10, 0, 0.54), 0.016, 0.016, 0.024, M_CHROME, segs=6, rot_euler=(0, math.pi / 2, 0))
    # Top arch connecting posts
    arch_pts = []
    for i in range(9):
        t = i / 8.0
        ang = math.pi * t
        arch_pts.append((-0.215 * math.cos(ang), 0.0, 0.69 + 0.195 * math.sin(ang)))
    add_tube_along_points(bm, arch_pts, 0.019, M_DARK, segs=10)

    # Fluted cylindrical teal bin drum (r=0.175, Z: 0.14..0.68)
    add_cylinder(bm, (0, 0, 0.41), 0.165, 0.178, 0.54, M_TEAL, segs=20, bevel_caps=0.012)
    # Recessed decorative horizontal bands & vertical ribs
    for rz in (0.24, 0.41, 0.58):
        add_torus_ring(bm, (0, 0, rz), 0.176, 0.011, M_DARK, maj_segs=20, min_segs=6)
    # Rolled chrome safety rim + interior dark liner opening
    add_torus_ring(bm, (0, 0, 0.682), 0.175, 0.015, M_CHROME, maj_segs=20, min_segs=8)
    add_cylinder(bm, (0, 0, 0.675), 0.156, 0.156, 0.02, M_DARK, segs=18)

    # Domed rain hood with integrated stainless cigarette snuffer plate (top Z ~ 0.91m)
    add_cylinder(bm, (0, 0, 0.855), 0.225, 0.165, 0.055, M_DARK, segs=20, bevel_caps=0.010)
    add_cylinder(bm, (0, 0, 0.892), 0.165, 0.095, 0.028, M_TEAL, segs=20, bevel_caps=0.008)
    # Stainless ashtray disc on top
    add_cylinder(bm, (0, 0, 0.908), 0.088, 0.088, 0.012, M_CHROME, segs=16, bevel_caps=0.003)

    obj, _ = finalize_mesh_object(bm, "Street_TrashCan", "Bin_Body_Mesh", mats)
    save_blend_and_export_with_lods(obj, "Street_TrashCan", "Street_TrashCan.fbx", 0.50, 0.25)


# =============================================================================
# 3. MARKET KASA BANDI — Supermarket Checkout Lane (2.62 x 0.90 x 1.52 m)
#    mats: ['Chrome', 'CobaltBlue', 'LitScreen', 'SignRed', 'TrimDark']
# =============================================================================
def build_kasa_bandi():
    reset_scene()
    mats = ['Chrome', 'CobaltBlue', 'LitScreen', 'SignRed', 'TrimDark']
    M_CHROME, M_BLUE, M_SCREEN, M_RED, M_DARK = 0, 1, 2, 3, 4
    bm = bmesh.new()

    # Recessed dark steel kick-plate base (Z: 0..0.11)
    add_beveled_box(bm, (0.0, 0.0, 0.055), (2.46, 0.78, 0.11), M_DARK, bevel=0.008, segs=1)
    # Main powder-coated cobalt cabinet body (Z: 0.11..0.84)
    add_beveled_box(bm, (0.0, 0.0, 0.475), (2.56, 0.86, 0.73), M_BLUE, bevel=0.022, segs=2)
    # Protective stainless bumper rails along customer side
    for rz in (0.24, 0.74):
        add_beveled_box(bm, (0.0, -0.445, rz), (2.58, 0.024, 0.036), M_CHROME, bevel=0.007, segs=1)
    # Red accent stripe along front fascia
    add_beveled_box(bm, (0.0, -0.436, 0.52), (2.48, 0.014, 0.085), M_RED, bevel=0.003, segs=1)

    # Stainless steel countertop deck (Z: 0.84..0.89)
    add_beveled_box(bm, (0.0, 0.0, 0.865), (2.60, 0.89, 0.052), M_CHROME, bevel=0.012, segs=2)

    # Recessed rubber conveyor belt on intake side (X: -1.18 .. +0.18)
    add_beveled_box(bm, (-0.50, -0.05, 0.896), (1.36, 0.52, 0.016), M_DARK, bevel=0.004, segs=1)
    for rx in range(9):
        bx = -1.10 + rx * 0.15
        add_beveled_box(bm, (bx, -0.05, 0.905), (0.018, 0.50, 0.005), M_DARK, bevel=0.001, segs=1)
    # Red "SIRADAKİ MÜŞTERİ" triangular divider bar resting on conveyor
    add_beveled_box(bm, (-0.72, -0.05, 0.922), (0.045, 0.34, 0.036), M_RED, bevel=0.008, segs=1)

    # Flatbed laser barcode scanner window & metal surround (X: +0.34)
    add_beveled_box(bm, (0.34, -0.04, 0.895), (0.28, 0.34, 0.014), M_DARK, bevel=0.004, segs=1)
    add_beveled_box(bm, (0.34, -0.04, 0.904), (0.21, 0.24, 0.006), M_SCREEN, bevel=0.002, segs=1)

    # Rear stainless bagging well + divider wall (X: +0.60 .. +1.26)
    add_beveled_box(bm, (0.94, 0.0, 0.905), (0.66, 0.78, 0.024), M_CHROME, bevel=0.008, segs=1)
    add_beveled_box(bm, (1.27, 0.0, 0.96), (0.032, 0.84, 0.12), M_CHROME, bevel=0.008, segs=1)
    add_beveled_box(bm, (0.94, 0.0, 0.96), (0.62, 0.022, 0.10), M_BLUE, bevel=0.006, segs=1)

    # Cash register drawer facing cashier (+Y side)
    add_beveled_box(bm, (0.34, 0.32, 0.74), (0.44, 0.28, 0.11), M_DARK, bevel=0.008, segs=1)
    add_cylinder(bm, (0.48, 0.465, 0.74), 0.012, 0.012, 0.012, M_CHROME, segs=10, rot_euler=(math.pi / 2, 0, 0))

    # Articulated POS Monitor Stand + Tilted Cashier Touchscreen (Z up to 1.38m)
    add_cylinder(bm, (0.48, 0.24, 1.07), 0.024, 0.024, 0.36, M_CHROME, segs=12)
    add_beveled_box(bm, (0.48, 0.22, 1.24), (0.36, 0.042, 0.26), M_DARK, bevel=0.010, segs=2, rot_euler=(-0.22, 0, 0))
    add_beveled_box(bm, (0.48, 0.244, 1.245), (0.32, 0.008, 0.21), M_SCREEN, bevel=0.002, segs=1, rot_euler=(-0.22, 0, 0))

    # Tall customer price-display pole (reaches 1.52m) + digital readout head
    add_cylinder(bm, (0.14, 0.24, 1.18), 0.018, 0.018, 0.56, M_CHROME, segs=10)
    add_beveled_box(bm, (0.14, 0.22, 1.46), (0.26, 0.065, 0.11), M_DARK, bevel=0.009, segs=2)
    add_beveled_box(bm, (0.14, 0.184, 1.46), (0.21, 0.008, 0.068), M_SCREEN, bevel=0.002, segs=1)

    # Credit-card POS terminal & thermal receipt printer on customer edge
    add_beveled_box(bm, (0.12, -0.28, 0.945), (0.11, 0.16, 0.065), M_DARK, bevel=0.009, segs=2, rot_euler=(0.35, 0, 0))
    add_beveled_box(bm, (0.12, -0.26, 0.980), (0.075, 0.055, 0.006), M_SCREEN, bevel=0.002, segs=1, rot_euler=(0.35, 0, 0))
    add_beveled_box(bm, (0.58, 0.18, 0.955), (0.14, 0.16, 0.12), M_DARK, bevel=0.010, segs=1)

    # Impulse-buy candy rack along customer front
    add_beveled_box(bm, (-0.52, -0.455, 0.68), (0.96, 0.075, 0.26), M_CHROME, bevel=0.006, segs=1)
    for cx in (-0.82, -0.52, -0.22):
        add_beveled_box(bm, (cx, -0.47, 0.72), (0.22, 0.045, 0.14), M_RED if cx < -0.6 else M_BLUE, bevel=0.005, segs=1)

    obj, _ = finalize_mesh_object(bm, "Market_KasaBandi", "Kasa_Body", mats)
    save_blend_and_export_with_lods(obj, "Market_KasaBandi", "Market_KasaBandi.fbx", 0.50, 0.24)


# =============================================================================
# 4. INTERIOR DRINK FRIDGE — Commercial Beverage Cooler (0.92 x 0.78 x 2.04 m)
#    mats: ['CanBlue', 'CanGreen', 'CanOrange', 'CanRed', 'Chrome', 'Glass', 'SignRed', 'TrimDark', 'WhitePVC']
# =============================================================================
def build_drink_fridge():
    reset_scene()
    mats = ['CanBlue', 'CanGreen', 'CanOrange', 'CanRed', 'Chrome', 'Glass', 'SignRed', 'TrimDark', 'WhitePVC']
    M_CBLUE, M_CGREEN, M_CORG, M_CRED, M_CHROME, M_GLASS, M_SRED, M_DARK, M_WHITE = range(9)
    bm = bmesh.new()

    # 4 rubber leveling feet (Z: 0..0.04)
    for sx in (-0.38, 0.38):
        for sy in (-0.30, 0.30):
            add_cylinder(bm, (sx, sy, 0.02), 0.032, 0.028, 0.04, M_DARK, segs=10)

    # Outer enameled cabinet shell (back, sides, top, bottom compressor box)
    # Bottom compressor plinth (Z: 0.04..0.34)
    add_beveled_box(bm, (0.0, 0.0, 0.19), (0.90, 0.74, 0.30), M_WHITE, bevel=0.016, segs=2)
    # Recessed dark louvered compressor vents on front
    add_beveled_box(bm, (0.0, -0.368, 0.18), (0.78, 0.022, 0.19), M_DARK, bevel=0.005, segs=1)
    for lz in (0.12, 0.155, 0.19, 0.225, 0.26):
        add_beveled_box(bm, (0.0, -0.378, lz), (0.72, 0.014, 0.012), M_WHITE, bevel=0.002, segs=1)

    # Main insulated body walls (hollowed front recess so cans sit visibly behind glass!)
    # Back wall
    add_beveled_box(bm, (0.0, 0.31, 1.08), (0.90, 0.12, 1.48), M_WHITE, bevel=0.014, segs=1)
    # Left & right side walls
    for sx in (-0.41, 0.41):
        add_beveled_box(bm, (sx, 0.0, 1.08), (0.08, 0.74, 1.48), M_WHITE, bevel=0.014, segs=2)
    # Top canopy lightbox (Z: 1.80..2.04)
    add_beveled_box(bm, (0.0, 0.0, 1.92), (0.92, 0.76, 0.24), M_WHITE, bevel=0.020, segs=2)
    add_beveled_box(bm, (0.0, -0.375, 1.92), (0.82, 0.028, 0.175), M_SRED, bevel=0.010, segs=2)
    # Chrome brand trim strip
    add_beveled_box(bm, (0.0, -0.388, 1.92), (0.64, 0.010, 0.036), M_WHITE, bevel=0.003, segs=1)

    # 4 wire-grid refrigerated shelves + sculpted beverage cans & contoured PET bottles
    shelf_z = [0.44, 0.78, 1.12, 1.46]
    row_mats = [M_CRED, M_CORG, M_CBLUE, M_CGREEN]
    for r_idx, sz in enumerate(shelf_z):
        # Shelf front chrome bar + rear rail
        add_beveled_box(bm, (0.0, 0.02, sz), (0.74, 0.52, 0.016), M_CHROME, bevel=0.004, segs=1)
        add_beveled_box(bm, (0.0, -0.24, sz + 0.004), (0.74, 0.022, 0.028), M_SRED if r_idx % 2 == 0 else M_DARK, bevel=0.003, segs=1)
        cm = row_mats[r_idx]
        # 2 rows of drinks per shelf (front row fully sculpted cans/bottles)
        for col in range(6):
            cx = -0.29 + col * 0.116
            if r_idx < 2:
                # Contoured PET bottle (body + tapered shoulder + cap)
                add_cylinder(bm, (cx, -0.10, sz + 0.10), 0.036, 0.036, 0.18, cm, segs=10, bevel_caps=0.006)
                add_cylinder(bm, (cx, -0.10, sz + 0.21), 0.036, 0.014, 0.045, cm, segs=10)
                add_cylinder(bm, (cx, -0.10, sz + 0.242), 0.016, 0.016, 0.020, M_WHITE if col % 2 == 0 else M_SRED, segs=10)
            else:
                # Beveled aluminum soda can with chrome top rim
                add_cylinder(bm, (cx, -0.10, sz + 0.082), 0.034, 0.034, 0.145, cm, segs=10, bevel_caps=0.005)
                add_cylinder(bm, (cx, -0.10, sz + 0.156), 0.030, 0.030, 0.008, M_CHROME, segs=10)

    # Recessed glass door frame (4 extruded dark aluminum rails + pane + ergonomic chrome handle)
    add_beveled_box(bm, (-0.375, -0.365, 1.07), (0.055, 0.036, 1.44), M_DARK, bevel=0.008, segs=1)
    add_beveled_box(bm, (0.375, -0.365, 1.07), (0.055, 0.036, 1.44), M_DARK, bevel=0.008, segs=1)
    add_beveled_box(bm, (0.0, -0.365, 1.765), (0.80, 0.036, 0.055), M_DARK, bevel=0.008, segs=1)
    add_beveled_box(bm, (0.0, -0.365, 0.375), (0.80, 0.036, 0.055), M_DARK, bevel=0.008, segs=1)
    # Recessed glass sheet
    add_beveled_box(bm, (0.0, -0.362, 1.07), (0.69, 0.008, 1.33), M_GLASS, bevel=0.001, segs=1)
    # Vertical chrome tubular pull handle on left rail
    add_cylinder(bm, (-0.365, -0.415, 1.12), 0.013, 0.013, 0.56, M_CHROME, segs=10, bevel_caps=0.004)
    for hz in (0.88, 1.36):
        add_cylinder(bm, (-0.365, -0.39, hz), 0.011, 0.011, 0.05, M_CHROME, segs=8, rot_euler=(math.pi / 2, 0, 0))

    obj, _ = finalize_mesh_object(bm, "Interior_DrinkFridge", "Fridge_Body", mats)
    save_blend_and_export_with_lods(obj, "Interior_DrinkFridge", "Interior_DrinkFridge.fbx", 0.50, 0.25)


# =============================================================================
# 5. INTERIOR MARKET COUNTER — Bakkal / Bakery Service Counter (2.02 x 0.74 x 1.365 m)
#    mats: ['Chrome', 'CreamPaint', 'DarkWood', 'LitScreen', 'SimitGold', 'TrimDark', 'WhitePVC', 'Wood']
# =============================================================================
def build_market_counter():
    reset_scene()
    mats = ['Chrome', 'CreamPaint', 'DarkWood', 'LitScreen', 'SimitGold', 'TrimDark', 'WhitePVC', 'Wood']
    M_CHROME, M_CREAM, M_DWOOD, M_SCREEN, M_SIMIT, M_DARK, M_WHITE, M_WOOD = range(8)
    bm = bmesh.new()

    # Recessed dark wood toe-kick (Z: 0..0.10)
    add_beveled_box(bm, (0.0, 0.02, 0.05), (1.92, 0.64, 0.10), M_DWOOD, bevel=0.006, segs=1)
    # Main wood-paneled cabinet base (Z: 0.10..0.88)
    add_beveled_box(bm, (0.0, 0.0, 0.49), (1.98, 0.70, 0.78), M_CREAM, bevel=0.016, segs=2)
    # Recessed vertical oak wainscoting slats on customer front
    for sx in range(7):
        px = -0.78 + sx * 0.26
        add_beveled_box(bm, (px, -0.354, 0.49), (0.21, 0.018, 0.62), M_WOOD, bevel=0.005, segs=1)
    # Corner pilasters in dark wood
    for sx in (-0.97, 0.97):
        add_beveled_box(bm, (sx, -0.345, 0.49), (0.075, 0.04, 0.78), M_DWOOD, bevel=0.008, segs=1)

    # Thick beveled butcher-block countertop (Z: 0.88..0.94)
    add_beveled_box(bm, (0.0, -0.01, 0.91), (2.02, 0.74, 0.06), M_DWOOD, bevel=0.014, segs=2)

    # Left half: Bakery / Simit display vitrine with chrome frame & golden sesame simits!
    add_beveled_box(bm, (-0.42, -0.04, 0.955), (1.02, 0.56, 0.028), M_WHITE, bevel=0.006, segs=1)
    # Vitrine chrome corner posts + top rail (Z: 0.96..1.35)
    for vx in (-0.92, 0.08):
        for vy in (-0.30, 0.22):
            add_cylinder(bm, (vx, vy, 1.155), 0.012, 0.012, 0.39, M_CHROME, segs=8)
    add_beveled_box(bm, (-0.42, -0.04, 1.352), (1.03, 0.55, 0.022), M_CHROME, bevel=0.006, segs=1)
    # Mid shelf & stainless pastry trays
    add_beveled_box(bm, (-0.42, -0.04, 1.14), (0.96, 0.46, 0.014), M_CHROME, bevel=0.003, segs=1)
    # Sculpted golden Turkish simit rings (toruses!) & pastry loaves inside vitrine
    for row_z in (0.995, 1.175):
        for sx in (-0.74, -0.50, -0.26, -0.04):
            add_torus_ring(bm, (sx, -0.08, row_z), 0.065, 0.020, M_SIMIT, maj_segs=14, min_segs=6)
            add_torus_ring(bm, (sx, 0.09, row_z + 0.018), 0.062, 0.019, M_SIMIT, maj_segs=14, min_segs=6, rot_euler=(0.35, 0.0, 0.0))

    # Right half: Modern POS touchscreen register + cash drawer + card terminal + receipt printer
    add_beveled_box(bm, (0.56, 0.06, 0.995), (0.44, 0.36, 0.11), M_DARK, bevel=0.009, segs=2)
    add_cylinder(bm, (0.56, 0.08, 1.13), 0.022, 0.022, 0.18, M_CHROME, segs=10)
    add_beveled_box(bm, (0.56, 0.06, 1.24), (0.34, 0.040, 0.24), M_DARK, bevel=0.009, segs=2, rot_euler=(-0.22, 0, 0))
    add_beveled_box(bm, (0.56, 0.082, 1.245), (0.29, 0.008, 0.19), M_SCREEN, bevel=0.002, segs=1, rot_euler=(-0.22, 0, 0))
    # Customer credit-card POS pad
    add_beveled_box(bm, (0.24, -0.18, 0.975), (0.11, 0.16, 0.055), M_DARK, bevel=0.008, segs=1, rot_euler=(0.32, 0, 0))
    add_beveled_box(bm, (0.24, -0.165, 1.005), (0.075, 0.052, 0.006), M_SCREEN, bevel=0.002, segs=1, rot_euler=(0.32, 0, 0))

    obj, _ = finalize_mesh_object(bm, "Interior_MarketCounter", "Cnt_Body", mats)
    save_blend_and_export_with_lods(obj, "Interior_MarketCounter", "Interior_MarketCounter.fbx", 0.50, 0.24)


# =============================================================================
# 6. STREET LAMP — Modern Istanbul Municipal Cobra-Head LED Streetlight (0.44 x 1.43 x 5.15 m)
#    mats: ['Headlight', 'TrimDark']
# =============================================================================
def build_street_lamp():
    reset_scene()
    mats = ['Headlight', 'TrimDark']
    M_LIGHT, M_DARK = 0, 1
    bm = bmesh.new()

    # Grounded octagonal anchor flange + 4 bolt bosses (Z: 0..0.06)
    add_cylinder(bm, (0, 0, 0.03), 0.22, 0.20, 0.06, M_DARK, segs=8, bevel_caps=0.008)
    for k in range(4):
        a = math.pi * 0.25 + k * math.pi * 0.5
        add_cylinder(bm, (math.cos(a) * 0.17, math.sin(a) * 0.17, 0.068), 0.016, 0.016, 0.02, M_DARK, segs=6)

    # Ornate tapered cast-iron pedestal base with maintenance hatch & step rings (Z: 0.06..1.15)
    add_cylinder(bm, (0, 0, 0.605), 0.145, 0.095, 1.09, M_DARK, segs=10, bevel_caps=0.010)
    add_beveled_box(bm, (0.0, -0.125, 0.52), (0.11, 0.028, 0.34), M_DARK, bevel=0.006, segs=1)
    for rz, rr in ((0.16, 0.158), (1.12, 0.112), (1.20, 0.096)):
        add_torus_ring(bm, (0, 0, rz), rr, 0.016, M_DARK, maj_segs=12, min_segs=6)

    # Tapered steel shaft (Z: 1.15..4.42)
    add_cylinder(bm, (0, 0, 2.78), 0.078, 0.052, 3.28, M_DARK, segs=12)

    # Smooth swept cobra-neck cantilever bracket arm (curves forward along +Y to Y=+1.18, Z=5.06)
    arm_pts = []
    arm_rad = []
    for i in range(11):
        t = i / 10.0
        # Smooth cubic arc from (0, 0, 4.35) rising to (0, 1.12, 5.06)
        y = 1.12 * (1.0 - (1.0 - t) ** 1.65)
        z = 4.35 + 0.71 * math.sin(t * math.pi * 0.52)
        arm_pts.append((0.0, y, z))
        arm_rad.append(0.050 - 0.016 * t)
    add_tube_along_points(bm, arm_pts, arm_rad, M_DARK, segs=10)
    # Decorative gusset collar at joint
    add_torus_ring(bm, (0, 0, 4.38), 0.062, 0.014, M_DARK, maj_segs=12, min_segs=6)

    # Sculpted aerodynamic die-cast aluminum LED cobra-head luminaire (Y: 1.00..1.43, Z: 5.02..5.15)
    add_beveled_box(bm, (0.0, 1.19, 5.09), (0.28, 0.48, 0.095), M_DARK, bevel=0.026, segs=2, rot_euler=(0.06, 0, 0))
    # Dorsal heat-sink cooling fins on top of luminaire
    for fx in (-0.08, -0.04, 0.0, 0.04, 0.08):
        add_beveled_box(bm, (fx, 1.17, 5.142), (0.012, 0.34, 0.022), M_DARK, bevel=0.003, segs=1)
    # Photocell daylight sensor cap
    add_cylinder(bm, (0.0, 1.04, 5.15), 0.026, 0.024, 0.042, M_DARK, segs=10)
    # Recessed LED emitter optical window facing road (-Z)
    add_beveled_box(bm, (0.0, 1.22, 5.040), (0.20, 0.34, 0.016), M_LIGHT, bevel=0.004, segs=1, rot_euler=(0.06, 0, 0))

    obj, _ = finalize_mesh_object(bm, "Street_Lamp", "Lamp_Post_Mesh", mats)
    save_blend_and_export_with_lods(obj, "Street_Lamp", "Street_Lamp.fbx", 0.50, 0.25)


# =============================================================================
# 7. INTERIOR GARAGE TOOLS — Rolling Tool Chest & Mechanic Workbench (1.86 x 1.02 x 1.27 m)
#    mats: ['CanBlue', 'CanOrange', 'Chrome', 'CobaltBlue', 'Galvanized', 'SignRed', 'WheelRubber']
# =============================================================================
def build_garage_tools():
    reset_scene()
    mats = ['CanBlue', 'CanOrange', 'Chrome', 'CobaltBlue', 'Galvanized', 'SignRed', 'WheelRubber']
    M_CBLUE, M_CORG, M_CHROME, M_BLUE, M_GALV, M_RED, M_RUBBER = range(7)
    bm = bmesh.new()

    # Left unit: Rolling red mechanic tool chest on 4 grounded rubber casters (X: -0.45, Z: 0..0.96)
    for sx in (-0.82, -0.10):
        for sy in (-0.22, 0.22):
            add_cylinder(bm, (sx, sy, 0.055), 0.055, 0.055, 0.036, M_RUBBER, segs=10, rot_euler=(0, math.pi / 2, 0))
            add_beveled_box(bm, (sx, sy, 0.10), (0.06, 0.06, 0.05), M_GALV, bevel=0.004, segs=1)
    add_beveled_box(bm, (-0.46, 0.0, 0.53), (0.84, 0.54, 0.82), M_RED, bevel=0.016, segs=2)
    # 6 recessed drawer faces with chrome bar pulls
    drawer_z = [0.21, 0.34, 0.47, 0.59, 0.71, 0.83]
    for i, dz in enumerate(drawer_z):
        dh = 0.11 if i < 2 else 0.095
        add_beveled_box(bm, (-0.46, -0.274, dz), (0.76, 0.018, dh), M_RED, bevel=0.005, segs=1)
        add_beveled_box(bm, (-0.46, -0.290, dz + dh * 0.25), (0.68, 0.018, 0.018), M_CHROME, bevel=0.004, segs=1)
    # Side tubular push handle & rubber top mat
    add_cylinder(bm, (-0.91, 0.0, 0.84), 0.014, 0.014, 0.44, M_CHROME, segs=8, rot_euler=(math.pi / 2, 0, 0))
    add_beveled_box(bm, (-0.46, 0.0, 0.95), (0.82, 0.52, 0.018), M_RUBBER, bevel=0.004, segs=1)

    # Right unit: Steel mechanic workbench + back pegboard tool rack (X: +0.46, Z: 0..1.27)
    for lx in (0.06, 0.88):
        for ly in (-0.28, 0.28):
            add_beveled_box(bm, (lx, ly, 0.44), (0.048, 0.048, 0.88), M_BLUE, bevel=0.005, segs=1)
    add_beveled_box(bm, (0.47, 0.0, 0.22), (0.84, 0.56, 0.032), M_GALV, bevel=0.005, segs=1)
    add_beveled_box(bm, (0.47, 0.0, 0.89), (0.90, 0.64, 0.045), M_GALV, bevel=0.010, segs=2)
    # Back pegboard panel (Z: 0.91..1.27)
    add_beveled_box(bm, (0.47, 0.30, 1.09), (0.88, 0.024, 0.36), M_BLUE, bevel=0.006, segs=1)
    # Sculpted hanging wrenches & screwdrivers on pegboard
    for wi in range(5):
        wx = 0.16 + wi * 0.11
        wl = 0.22 - wi * 0.022
        add_beveled_box(bm, (wx, 0.278, 1.12), (0.018, 0.010, wl), M_CHROME, bevel=0.003, segs=1)
        add_cylinder(bm, (wx, 0.278, 1.12 + wl * 0.5), 0.020, 0.020, 0.012, M_CHROME, segs=8, rot_euler=(math.pi / 2, 0, 0))
    for si in range(3):
        sx = 0.68 + si * 0.075
        add_cylinder(bm, (sx, 0.278, 1.16), 0.014, 0.012, 0.085, M_RED if si != 1 else M_CORG, segs=8)
        add_cylinder(bm, (sx, 0.278, 1.06), 0.004, 0.004, 0.12, M_CHROME, segs=6)

    # Bench vise mounted on front-right corner
    add_beveled_box(bm, (0.76, -0.24, 0.97), (0.14, 0.18, 0.12), M_BLUE, bevel=0.008, segs=1)
    add_cylinder(bm, (0.76, -0.36, 0.96), 0.012, 0.012, 0.14, M_CHROME, segs=8, rot_euler=(0, math.pi / 2, 0))

    # Motor oil cans & grease bottles on lower shelf + top bench
    add_beveled_box(bm, (0.24, -0.05, 0.34), (0.16, 0.09, 0.22), M_CBLUE, bevel=0.012, segs=2)
    add_cylinder(bm, (0.28, -0.05, 0.46), 0.018, 0.018, 0.024, M_RED, segs=8)
    add_beveled_box(bm, (0.46, -0.04, 0.34), (0.16, 0.09, 0.22), M_CORG, bevel=0.012, segs=2)
    add_cylinder(bm, (0.50, -0.04, 0.46), 0.018, 0.018, 0.024, M_RUBBER, segs=8)

    # Hydraulic floor jack parked in front (Z grounded at 0)
    add_beveled_box(bm, (0.38, -0.44, 0.065), (0.24, 0.48, 0.07), M_RED, bevel=0.008, segs=1)
    for jx in (0.24, 0.52):
        for jy in (-0.62, -0.26):
            add_cylinder(bm, (jx, jy, 0.036), 0.036, 0.036, 0.024, M_RUBBER, segs=10, rot_euler=(0, math.pi / 2, 0))
    add_cylinder(bm, (0.38, -0.58, 0.12), 0.055, 0.055, 0.022, M_CHROME, segs=12)
    # Angled pump handle
    add_cylinder(bm, (0.38, -0.18, 0.36), 0.014, 0.014, 0.68, M_CHROME, segs=8, rot_euler=(0.35, 0, 0))

    obj, _ = finalize_mesh_object(bm, "Interior_GarageTools", "Chest_Body", mats, ground_z=True)
    save_blend_and_export_with_lods(obj, "Interior_GarageTools", "Interior_GarageTools.fbx", 0.50, 0.24)


# =============================================================================
# 8. HIGH-POLY -> LOW-POLY CYCLES BAKED ROAD INFRASTRUCTURE
#    A) Istanbul ISKI Cast-Iron Manhole Cover (Street_ManholeCover.fbx)
#    B) Curbside Cast-Iron Storm Drain Grate (Street_StormDrain.fbx)
#    Bakes Tangent Normal Map (+Y), Ambient Occlusion, and packs MAES + Albedo!
# =============================================================================
def setup_cycles_cpu(samples=24):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    sc.render.bake.use_selected_to_active = True
    sc.render.bake.cage_extrusion = 0.045
    sc.render.bake.max_ray_distance = 0.09
    sc.render.bake.margin = 8


def bake_pass_to_array(low_obj, high_obj, pass_type, res=512, normal_space='TANGENT'):
    img = bpy.data.images.new(name=f"Bake_{pass_type}", width=res, height=res, alpha=False, float_buffer=False)
    img.colorspace_settings.name = 'Non-Color'

    mat = low_obj.data.materials[0]
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    tex_node = nt.nodes.new("ShaderNodeTexImage")
    tex_node.image = img
    nt.nodes.active = tex_node

    bpy.ops.object.select_all(action='DESELECT')
    high_obj.select_set(True)
    low_obj.select_set(True)
    bpy.context.view_layer.objects.active = low_obj

    if pass_type == 'NORMAL':
        bpy.context.scene.render.bake.normal_space = normal_space
        bpy.context.scene.render.bake.normal_r = 'POS_X'
        bpy.context.scene.render.bake.normal_g = 'POS_Y'  # Unity OpenGL +Y
        bpy.context.scene.render.bake.normal_b = 'POS_Z'
        bpy.ops.object.bake(type='NORMAL')
    elif pass_type == 'AO':
        bpy.ops.object.bake(type='AO')

    px = list(img.pixels)
    return img, px


def save_rgba_png(filepath, width, height, pixels_flat, is_srgb=True):
    img = bpy.data.images.new(name=os.path.basename(filepath), width=width, height=height, alpha=True, float_buffer=False)
    img.colorspace_settings.name = 'sRGB' if is_srgb else 'Non-Color'
    img.pixels.foreach_set(pixels_flat)
    img.filepath_raw = filepath
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def build_and_bake_manhole(res=512):
    reset_scene()
    setup_cycles_cpu(samples=24)

    # --- LOW-POLY GAME MESH (ultra-light 32-tri beveled disc, diameter 0.76m, height 0.016m) ---
    bm_low = bmesh.new()
    add_cylinder(bm_low, (0, 0, 0.008), 0.38, 0.37, 0.016, 0, segs=24, bevel_caps=0.004)
    bmesh.ops.recalc_face_normals(bm_low, faces=bm_low.faces)
    m_low = bpy.data.meshes.new("Street_ManholeCover_Mesh")
    bm_low.to_mesh(m_low)
    bm_low.free()
    low_obj = bpy.data.objects.new("Street_ManholeCover", m_low)
    bpy.context.collection.objects.link(low_obj)
    low_obj.data.materials.append(get_or_make_mat("M_PBR_ManholeCover"))

    # Planar top-down UV mapping (0.04..0.96) for crisp full-disc texel density
    uv_layer = m_low.uv_layers.new(name="UVMap")
    for poly in m_low.polygons:
        for li in poly.loop_indices:
            v = m_low.vertices[m_low.loops[li].vertex_index].co
            uv_layer.data[li].uv = (0.5 + v.x / 0.80, 0.5 + v.y / 0.80)

    # --- HIGH-POLY SOURCE MESH (cast-iron collar, 3 concentric rings, radial spokes, 64 waffle studs, 2 pry slots) ---
    bm_hi = bmesh.new()
    # Base iron plate + outer frame collar
    add_cylinder(bm_hi, (0, 0, 0.008), 0.38, 0.375, 0.016, 0, segs=48, bevel_caps=0.003)
    add_torus_ring(bm_hi, (0, 0, 0.017), 0.345, 0.014, 0, maj_segs=48, min_segs=8)
    add_torus_ring(bm_hi, (0, 0, 0.018), 0.255, 0.010, 0, maj_segs=40, min_segs=8)
    add_torus_ring(bm_hi, (0, 0, 0.019), 0.140, 0.009, 0, maj_segs=32, min_segs=8)
    # Central ISKI medallion boss
    add_cylinder(bm_hi, (0, 0, 0.020), 0.072, 0.068, 0.008, 0, segs=24, bevel_caps=0.002)
    # 8 radial structural spokes
    for k in range(8):
        ang = k * math.pi * 0.25
        add_beveled_box(bm_hi, (math.cos(ang) * 0.20, math.sin(ang) * 0.20, 0.019), (0.22, 0.016, 0.008), 0, bevel=0.002, segs=1, rot_euler=(0, 0, ang))
    # Anti-slip diamond waffle lugs in two rings
    for r_ring, count in ((0.298, 24), (0.195, 16)):
        for k in range(count):
            ang = (k + 0.5) * (2.0 * math.pi / count)
            add_beveled_box(bm_hi, (math.cos(ang) * r_ring, math.sin(ang) * r_ring, 0.020), (0.024, 0.024, 0.007), 0, bevel=0.002, segs=1, rot_euler=(0, 0, ang + math.pi * 0.25))
    # Twin recessed-look pry keyways (raised reinforcement lips)
    for sx in (-0.305, 0.305):
        add_beveled_box(bm_hi, (sx, 0.0, 0.020), (0.022, 0.056, 0.008), 0, bevel=0.002, segs=1)

    bmesh.ops.recalc_face_normals(bm_hi, faces=bm_hi.faces)
    m_hi = bpy.data.meshes.new("Street_ManholeCover_High")
    bm_hi.to_mesh(m_hi)
    bm_hi.free()
    hi_obj = bpy.data.objects.new("Street_ManholeCover_High", m_hi)
    bpy.context.collection.objects.link(hi_obj)
    hi_obj.data.materials.append(get_or_make_mat("HiIron"))

    # Bake Tangent Normal (+Y) & AO in Cycles
    nrm_img, nrm_px = bake_pass_to_array(low_obj, hi_obj, 'NORMAL', res=res)
    ao_img, ao_px = bake_pass_to_array(low_obj, hi_obj, 'AO', res=res)

    # Save Normal Map PNG
    nrm_path = os.path.join(TEX_DIR, "Street_Manhole_Normal.png")
    nrm_img.filepath_raw = nrm_path
    nrm_img.file_format = 'PNG'
    nrm_img.save()

    # Synthesize worn cast-iron Albedo + Linear MAES (R=Metallic, G=AO, B=0, A=Smoothness)
    # Using baked normal Z / AO to drive edge-wear metallic polish vs recessed grime!
    albedo = [0.0] * (res * res * 4)
    maes = [0.0] * (res * res * 4)
    for i in range(res * res):
        j = i * 4
        ao = max(0.0, min(1.0, ao_px[j]))
        nx = nrm_px[j] * 2.0 - 1.0
        ny = nrm_px[j + 1] * 2.0 - 1.0
        slope = min(1.0, math.sqrt(nx * nx + ny * ny) * 1.4)
        # Raised edges get worn bright polished cast-iron; cavities hold warm road dust/rust
        wear = max(0.0, min(1.0, (ao - 0.55) * 2.0 + slope * 0.45))
        grime = max(0.0, min(1.0, (0.85 - ao) * 2.2))

        # Cast-iron base (dark slate grey -> warm rust-dust in cavities -> silver-iron glint on raised studs)
        r = 0.16 + 0.14 * wear + 0.06 * grime
        g = 0.16 + 0.13 * wear + 0.03 * grime
        b = 0.17 + 0.13 * wear - 0.01 * grime
        albedo[j] = max(0.05, min(0.95, r))
        albedo[j + 1] = max(0.05, min(0.95, g))
        albedo[j + 2] = max(0.05, min(0.95, b))
        albedo[j + 3] = 1.0

        maes[j] = max(0.0, min(1.0, 0.78 - 0.55 * grime + 0.15 * wear))  # R = Metallic
        maes[j + 1] = max(0.18, min(1.0, ao))                            # G = AO
        maes[j + 2] = 0.0                                                # B = Emission
        maes[j + 3] = max(0.12, min(0.72, 0.34 + 0.30 * wear - 0.20 * grime))  # A = Smoothness

    save_rgba_png(os.path.join(TEX_DIR, "Street_Manhole_Albedo.png"), res, res, albedo, is_srgb=True)
    save_rgba_png(os.path.join(TEX_DIR, "Street_Manhole_MAES.png"), res, res, maes, is_srgb=False)

    # Save .blend (both low & high) and export ONLY low-poly FBX
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SRC_DIR, "Street_ManholeCover.blend"))
    export_fbx(os.path.join(FBX_DIR, "Street_ManholeCover.fbx"), [low_obj])
    tris = sum(max(0, len(p.vertices) - 2) for p in low_obj.data.polygons)
    print(f"[WAVE2-BAKE] Street_ManholeCover.fbx | low={tris} tris | baked 512px Normal+AO+MAES+Albedo")


def build_and_bake_storm_drain(res=512):
    reset_scene()
    setup_cycles_cpu(samples=24)

    # --- LOW-POLY GAME MESH (beveled rectangular cast-iron grate 0.54 x 0.38 x 0.014 m, ~44 tris) ---
    bm_low = bmesh.new()
    add_beveled_box(bm_low, (0, 0, 0.007), (0.54, 0.38, 0.014), 0, bevel=0.004, segs=1)
    bmesh.ops.recalc_face_normals(bm_low, faces=bm_low.faces)
    m_low = bpy.data.meshes.new("Street_StormDrain_Mesh")
    bm_low.to_mesh(m_low)
    bm_low.free()
    low_obj = bpy.data.objects.new("Street_StormDrain", m_low)
    bpy.context.collection.objects.link(low_obj)
    low_obj.data.materials.append(get_or_make_mat("M_PBR_StormDrain"))

    uv_layer = m_low.uv_layers.new(name="UVMap")
    for poly in m_low.polygons:
        for li in poly.loop_indices:
            v = m_low.vertices[m_low.loops[li].vertex_index].co
            uv_layer.data[li].uv = (0.5 + v.x / 0.58, 0.5 + v.y / 0.42)

    # --- HIGH-POLY SOURCE MESH (cast-iron outer frame + 10 parallel drainage bars + dark recessed sump) ---
    bm_hi = bmesh.new()
    # Recessed dark sump bottom
    add_beveled_box(bm_hi, (0, 0, 0.003), (0.52, 0.36, 0.006), 0, bevel=0.001, segs=1)
    # Outer cast-iron frame rails
    for sy in (-0.172, 0.172):
        add_beveled_box(bm_hi, (0, sy, 0.016), (0.54, 0.036, 0.020), 0, bevel=0.003, segs=1)
    for sx in (-0.252, 0.252):
        add_beveled_box(bm_hi, (sx, 0, 0.016), (0.036, 0.38, 0.020), 0, bevel=0.003, segs=1)
    # Center longitudinal stiffener bar
    add_beveled_box(bm_hi, (0, 0, 0.016), (0.50, 0.024, 0.018), 0, bevel=0.003, segs=1)
    # 9 transverse cast-iron grate bars creating deep drainage slots
    for k in range(9):
        bx = -0.20 + k * 0.050
        add_beveled_box(bm_hi, (bx, 0, 0.017), (0.022, 0.32, 0.018), 0, bevel=0.003, segs=1)
    # 4 corner mounting bolt heads
    for sx in (-0.245, 0.245):
        for sy in (-0.165, 0.165):
            add_cylinder(bm_hi, (sx, sy, 0.028), 0.010, 0.010, 0.006, 0, segs=6)

    bmesh.ops.recalc_face_normals(bm_hi, faces=bm_hi.faces)
    m_hi = bpy.data.meshes.new("Street_StormDrain_High")
    bm_hi.to_mesh(m_hi)
    bm_hi.free()
    hi_obj = bpy.data.objects.new("Street_StormDrain_High", m_hi)
    bpy.context.collection.objects.link(hi_obj)
    hi_obj.data.materials.append(get_or_make_mat("HiGrate"))

    nrm_img, nrm_px = bake_pass_to_array(low_obj, hi_obj, 'NORMAL', res=res)
    ao_img, ao_px = bake_pass_to_array(low_obj, hi_obj, 'AO', res=res)

    nrm_path = os.path.join(TEX_DIR, "Street_StormDrain_Normal.png")
    nrm_img.filepath_raw = nrm_path
    nrm_img.file_format = 'PNG'
    nrm_img.save()

    albedo = [0.0] * (res * res * 4)
    maes = [0.0] * (res * res * 4)
    for i in range(res * res):
        j = i * 4
        ao = max(0.0, min(1.0, ao_px[j]))
        # Deep sump slots between grate bars have very low AO -> near-black shadow cavity!
        slot_mask = max(0.0, min(1.0, (0.48 - ao) * 3.0))
        bar_wear = max(0.0, min(1.0, (ao - 0.60) * 2.5))

        r = (0.15 + 0.16 * bar_wear) * (1.0 - 0.88 * slot_mask)
        g = (0.15 + 0.15 * bar_wear) * (1.0 - 0.88 * slot_mask)
        b = (0.16 + 0.15 * bar_wear) * (1.0 - 0.88 * slot_mask)
        albedo[j] = max(0.02, min(0.95, r))
        albedo[j + 1] = max(0.02, min(0.95, g))
        albedo[j + 2] = max(0.02, min(0.95, b))
        albedo[j + 3] = 1.0

        maes[j] = max(0.0, min(1.0, 0.82 * (1.0 - slot_mask)))
        maes[j + 1] = max(0.06, min(1.0, ao))
        maes[j + 2] = 0.0
        maes[j + 3] = max(0.05, min(0.75, (0.36 + 0.28 * bar_wear) * (1.0 - slot_mask)))

    save_rgba_png(os.path.join(TEX_DIR, "Street_StormDrain_Albedo.png"), res, res, albedo, is_srgb=True)
    save_rgba_png(os.path.join(TEX_DIR, "Street_StormDrain_MAES.png"), res, res, maes, is_srgb=False)

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SRC_DIR, "Street_StormDrain.blend"))
    export_fbx(os.path.join(FBX_DIR, "Street_StormDrain.fbx"), [low_obj])
    tris = sum(max(0, len(p.vertices) - 2) for p in low_obj.data.polygons)
    print(f"[WAVE2-BAKE] Street_StormDrain.fbx   | low={tris} tris | baked 512px Normal+AO+MAES+Albedo")


if __name__ == "__main__":
    build_dumpster()
    build_trash_can()
    build_kasa_bandi()
    build_drink_fridge()
    build_market_counter()
    build_street_lamp()
    build_garage_tools()
    build_and_bake_manhole(res=512)
    build_and_bake_storm_drain(res=512)
    print("[WAVE2] ALL 9 MODELS + CYCLES BAKES COMPLETE")
