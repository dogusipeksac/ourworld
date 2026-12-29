import os
import math
import bpy
import bmesh
from mathutils import Vector, Matrix

OUT_DIR = "/Users/dogusipeksac/Desktop/Dogus Store Apps/Yayınlanacak/GRIDROAM/Assets/GRIDROAM/Resources/OurWorldLife"
PREVIEW_PATH = "/Users/dogusipeksac/.gemini/antigravity/brain/f896e2a8-f412-4ff5-992e-9a5bdbdf511b/scratch/construction_gear_preview.png"
os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(os.path.dirname(PREVIEW_PATH), exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, rgba, roughness=0.45, metallic=0.0):
    m = bpy.data.materials.new(name=name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = rgba
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    return m


def finalize_mesh(obj, auto_smooth=True):
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                loop[uv_layer].uv = (co.x * 2.5 + 0.5, co.y * 2.5 + 0.5)
            elif ax >= ay:
                loop[uv_layer].uv = (co.y * 2.5 + 0.5, co.z * 2.5 + 0.5)
            else:
                loop[uv_layer].uv = (co.x * 2.5 + 0.5, co.z * 2.5 + 0.5)
    bm.to_mesh(mesh)
    bm.free()
    if auto_smooth:
        for p in mesh.polygons:
            p.use_smooth = True
    mesh.update()
    obj.select_set(False)


def export_fbx(objs, filepath):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        global_scale=1.0,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='Z',
        axis_up='Y',
        bake_space_transform=True,
        mesh_smooth_type='FACE',
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='AUTO',
    )


def build_hardhat():
    """Industrial ribbed safety hard hat sized identically to OW_PoliceCap (+Y forward brim, +Z up)."""
    clear_scene()
    m_shell = make_mat("GearFabric", (0.96, 0.72, 0.04, 1.0), roughness=0.28, metallic=0.02)
    m_trim = make_mat("GearAccent", (0.16, 0.17, 0.19, 1.0), roughness=0.58, metallic=0.05)

    bm = bmesh.new()
    # Ellipsoidal dome shell (slightly elongated front-to-back along Y, matching human cranium)
    rings = 10
    segs = 24
    rx, ry, rz = 0.128, 0.146, 0.122
    verts = []
    for r in range(rings + 1):
        t = r / rings
        phi = t * (math.pi * 0.5)
        cos_p = math.cos(phi)
        sin_p = math.sin(phi)
        ring_v = []
        for s in range(segs):
            ang = (s / segs) * math.tau
            cx = math.cos(ang)
            sy = math.sin(ang)
            x = cx * rx * cos_p
            y = sy * ry * cos_p
            z = sin_p * rz
            # Subtle central reinforcing crown ridge along Y
            ridge = max(0.0, 1.0 - abs(x) / 0.036) * 0.014 * (sin_p ** 0.7) * (0.4 + 0.6 * cos_p)
            # Side stiffening ribs
            side_rib = max(0.0, 1.0 - abs(abs(x) - 0.058) / 0.018) * 0.006 * sin_p * cos_p
            # Slightly swept downward back rim
            back_drop = -0.012 * max(0.0, -sy) * (1.0 - t)
            v = bm.verts.new((x, y, z + ridge + side_rib + back_drop))
            ring_v.append(v)
        verts.append(ring_v)

    for r in range(rings):
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((verts[r][s], verts[r][sn], verts[r + 1][sn], verts[r + 1][s]))
    # Cap top
    top_center = bm.verts.new((0.0, 0.0, rz + 0.012))
    for s in range(segs):
        sn = (s + 1) % segs
        bm.faces.new((verts[rings][s], verts[rings][sn], top_center))

    # Flared outer rain-gutter brim + extended front visor (+Y forward!)
    outer_ring = []
    for s in range(segs):
        ang = (s / segs) * math.tau
        cx = math.cos(ang)
        sy = math.sin(ang)
        front_ext = max(0.0, sy) ** 1.6 * 0.052
        flange = 0.014 + front_ext
        x = cx * (rx + flange * 0.65)
        y = sy * (ry + flange)
        z = -0.010 - front_ext * 0.24 - 0.012 * max(0.0, -sy)
        outer_ring.append(bm.verts.new((x, y, z)))
    for s in range(segs):
        sn = (s + 1) % segs
        bm.faces.new((outer_ring[s], outer_ring[sn], verts[0][sn], verts[0][s]))

    # Add physical shell thickness (solidify via inward offset for clean underside)
    mesh = bpy.data.meshes.new("OW_HardHat")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("OW_HardHat", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(m_shell)
    obj.data.materials.append(m_trim)

    mod = obj.modifiers.new("Solidify", 'SOLIDIFY')
    mod.thickness = 0.008
    mod.offset = -1.0
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier="Solidify")

    # Inner dark headband rim
    bm2 = bmesh.new()
    bmesh.ops.create_cone(
        bm2, cap_ends=False, cap_tris=False, segments=20,
        radius1=0.114, radius2=0.116, depth=0.026,
        matrix=Matrix.Translation((0.0, -0.004, 0.004)) @ Matrix.Diagonal((1.0, 1.12, 1.0, 1.0))
    )
    for f in bm2.faces:
        f.material_index = 1
    bm_comb = bmesh.new()
    bm_comb.from_mesh(obj.data)
    me_band = bpy.data.meshes.new("tmp_band")
    bm2.to_mesh(me_band)
    bm2.free()
    bm_comb.from_mesh(me_band)
    bpy.data.meshes.remove(me_band)
    bm_comb.to_mesh(obj.data)
    bm_comb.free()

    finalize_mesh(obj)
    export_fbx([obj], os.path.join(OUT_DIR, "OW_HardHat.fbx"))
    return len(obj.data.polygons)


def build_safety_vest():
    """Contoured high-visibility construction safety vest tailored to Mixamo UpperChest."""
    clear_scene()
    m_vest = make_mat("GearFabric", (0.98, 0.42, 0.04, 1.0), roughness=0.68, metallic=0.0)
    m_refl = make_mat("GearAccent", (0.86, 0.90, 0.92, 1.0), roughness=0.22, metallic=0.55)
    m_trim = make_mat("TrimDark", (0.14, 0.15, 0.17, 1.0), roughness=0.72, metallic=0.0)

    bm = bmesh.new()
    # Contoured slim athletic torso shell tailored cleanly to Mixamo UpperChest
    segs = 24
    # (z, rx, ry_front, ry_back, mat_band)
    levels = [
        (-0.185, 0.148, 0.114, 0.106, 0),
        (-0.130, 0.150, 0.118, 0.108, 1),  # Lower reflective strip
        (-0.095, 0.152, 0.120, 0.110, 0),
        (-0.035, 0.156, 0.124, 0.112, 1),  # Mid reflective strip
        (0.000,  0.158, 0.126, 0.114, 0),
        (0.085,  0.155, 0.122, 0.112, 0),
        (0.150,  0.144, 0.108, 0.100, 0),
        (0.195,  0.124, 0.088, 0.084, 0),
    ]
    rings = []
    for z, rx, ryf, ryb, _ in levels:
        ring = []
        for s in range(segs):
            ang = (s / segs) * math.tau
            cx = math.cos(ang)
            sy = math.sin(ang)
            ry = ryf if sy >= 0 else ryb
            # Slight boxy athletic chest contour
            x = cx * rx * (1.0 + 0.06 * abs(sy))
            y = sy * ry
            # Armhole scoop on sides for upper rings
            z_adj = z
            if z > 0.06 and abs(cx) > 0.72:
                x *= 0.90
            # V-neck cutout in front (+Y) at top
            if z > 0.11 and sy > 0.55 and abs(cx) < 0.42:
                z_adj -= 0.055 * (1.0 - abs(cx) / 0.42) * ((z - 0.11) / 0.095)
            ring.append(bm.verts.new((x, y, z_adj)))
        rings.append(ring)

    for r in range(len(levels) - 1):
        is_refl_band = levels[r][4] == 1
        for s in range(segs):
            sn = (s + 1) % segs
            f = bm.faces.new((rings[r][s], rings[r][sn], rings[r + 1][sn], rings[r + 1][s]))
            # Vertical shoulder reflective stripes on chest & back (crisp narrow bands)
            mid_x = 0.5 * (rings[r][s].co.x + rings[r][sn].co.x)
            is_vert_stripe = (0.068 < abs(mid_x) < 0.098) and (levels[r][0] >= 0.0)
            # Center zipper dark trim
            is_zip = abs(mid_x) < 0.014 and rings[r][s].co.y > 0.07
            if is_zip:
                f.material_index = 2
            elif is_refl_band or is_vert_stripe:
                f.material_index = 1
            else:
                f.material_index = 0

    mesh = bpy.data.meshes.new("OW_SafetyVest")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("OW_SafetyVest", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(m_vest)
    obj.data.materials.append(m_refl)
    obj.data.materials.append(m_trim)

    mod = obj.modifiers.new("Solidify", 'SOLIDIFY')
    mod.thickness = 0.010
    mod.offset = -1.0
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier="Solidify")

    finalize_mesh(obj)
    export_fbx([obj], os.path.join(OUT_DIR, "OW_SafetyVest.fbx"))
    return len(obj.data.polygons)


def build_hammer():
    """Realistic carpenter claw hammer (origin at palm grip, shaft extends along +Z, head strikes +Y)."""
    clear_scene()
    m_wood = make_mat("OW_TimberOak", (0.72, 0.52, 0.30, 1.0), roughness=0.58, metallic=0.0)
    m_grip = make_mat("TrimDark", (0.14, 0.14, 0.15, 1.0), roughness=0.82, metallic=0.0)
    m_steel = make_mat("HammerSteel", (0.36, 0.38, 0.42, 1.0), roughness=0.30, metallic=0.88)

    bm = bmesh.new()
    # Sculpted oval hickory handle along Z (-0.08m butt to +0.28m head)
    segs = 12
    profile = [
        (-0.095, 0.018, 0.024, 1),
        (-0.070, 0.019, 0.025, 1),
        (-0.020, 0.016, 0.021, 1),
        (0.045,  0.015, 0.019, 1),
        (0.055,  0.014, 0.018, 0),
        (0.140,  0.013, 0.017, 0),
        (0.220,  0.014, 0.019, 0),
        (0.275,  0.015, 0.022, 0),
    ]
    rings = []
    for z, rx, ry, _ in profile:
        ring = [bm.verts.new((math.cos(s / segs * math.tau) * rx, math.sin(s / segs * math.tau) * ry, z)) for s in range(segs)]
        rings.append(ring)
    for r in range(len(profile) - 1):
        mi = profile[r][3]
        for s in range(segs):
            sn = (s + 1) % segs
            f = bm.faces.new((rings[r][s], rings[r][sn], rings[r + 1][sn], rings[r + 1][s]))
            f.material_index = mi
    bm.faces.new(list(reversed(rings[0]))).material_index = 1
    bm.faces.new(rings[-1]).material_index = 0

    # Forged steel hammer head center collar at z = 0.275
    ret = bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((0.0, 0.0, 0.275)) @ Matrix.Diagonal((0.036, 0.054, 0.036, 1.0)))
    for v in ret["verts"]:
        for f in v.link_faces:
            f.material_index = 2

    # Cylindrical neck + striking face along +Y
    ret2 = bmesh.ops.create_cone(
        bm, cap_ends=True, cap_tris=False, segments=12,
        radius1=0.016, radius2=0.018, depth=0.048,
        matrix=Matrix.Translation((0.0, 0.048, 0.275)) @ Matrix.Rotation(math.radians(-90), 4, 'X')
    )
    for v in ret2["verts"]:
        for f in v.link_faces:
            f.material_index = 2

    # Curved split claw along -Y
    for side in (-1.0, 1.0):
        pts = [
            (side * 0.010, -0.025, 0.278, 0.008, 0.014),
            (side * 0.011, -0.052, 0.270, 0.007, 0.010),
            (side * 0.012, -0.072, 0.254, 0.005, 0.006),
            (side * 0.012, -0.082, 0.238, 0.003, 0.003),
        ]
        crings = []
        for x, y, z, hw, hh in pts:
            crings.append([
                bm.verts.new((x - hw, y, z - hh)),
                bm.verts.new((x + hw, y, z - hh)),
                bm.verts.new((x + hw, y, z + hh)),
                bm.verts.new((x - hw, y, z + hh)),
            ])
        for i in range(len(crings) - 1):
            for k in range(4):
                kn = (k + 1) % 4
                f = bm.faces.new((crings[i][k], crings[i][kn], crings[i + 1][kn], crings[i + 1][k]))
                f.material_index = 2
        bm.faces.new(crings[-1]).material_index = 2

    mesh = bpy.data.meshes.new("OW_BuilderHammer")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("OW_BuilderHammer", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(m_wood)
    obj.data.materials.append(m_grip)
    obj.data.materials.append(m_steel)

    finalize_mesh(obj)
    export_fbx([obj], os.path.join(OUT_DIR, "OW_BuilderHammer.fbx"))
    return len(obj.data.polygons)


def build_timber_plank():
    """Realistic beveled construction lumber bundle (2 strapped timber boards carried by builders)."""
    clear_scene()
    m_wood = make_mat("OW_TimberOak", (0.76, 0.58, 0.36, 1.0), roughness=0.62, metallic=0.0)
    m_strap = make_mat("TrimDark", (0.16, 0.17, 0.19, 1.0), roughness=0.45, metallic=0.65)

    bm = bmesh.new()
    # Two stacked construction planks along X (1.18m wide, carried across both hands!)
    for iz, off_z in enumerate((-0.024, 0.024)):
        ret = bmesh.ops.create_cube(
            bm, size=1.0,
            matrix=Matrix.Translation((0.0, 0.0, off_z)) @ Matrix.Diagonal((1.18, 0.145, 0.042, 1.0))
        )
        edges = list({e for v in ret["verts"] for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=0.005, segments=1, affect='EDGES', clamp_overlap=True)
    for f in bm.faces:
        f.material_index = 0

    # Two dark steel binding straps around the lumber bundle
    for sx in (-0.32, 0.32):
        ret = bmesh.ops.create_cube(
            bm, size=1.0,
            matrix=Matrix.Translation((sx, 0.0, 0.0)) @ Matrix.Diagonal((0.022, 0.152, 0.096, 1.0))
        )
        for v in ret["verts"]:
            for f in v.link_faces:
                f.material_index = 1

    mesh = bpy.data.meshes.new("OW_TimberPlank")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("OW_TimberPlank", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(m_wood)
    obj.data.materials.append(m_strap)

    finalize_mesh(obj, auto_smooth=False)
    export_fbx([obj], os.path.join(OUT_DIR, "OW_TimberPlank.fbx"))
    return len(obj.data.polygons)


def render_studio_preview():
    clear_scene()
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 1200
    scene.render.resolution_y = 600
    scene.render.filepath = PREVIEW_PATH
    scene.world = bpy.data.worlds.new("Studio")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (0.09, 0.11, 0.14, 1.0)
    bg.inputs[1].default_value = 0.8

    placements = [
        ("OW_HardHat", (-0.52, 0.0, 0.08), (0.0, 0.0, -0.4), 1.35),
        ("OW_SafetyVest", (-0.12, 0.0, 0.10), (0.0, 0.0, -0.35), 1.0),
        ("OW_BuilderHammer", (0.24, 0.0, 0.02), (0.2, 0.0, 0.4), 1.3),
        ("OW_TimberPlank", (0.58, 0.0, 0.08), (0.3, 0.4, 0.8), 0.35),
    ]
    for name, pos, rot, sc in placements:
        bpy.ops.import_scene.fbx(filepath=os.path.join(OUT_DIR, name + ".fbx"))
        for o in bpy.context.selected_objects:
            o.location = pos
            o.rotation_euler = rot
            o.scale = (sc, sc, sc)

    light_data = bpy.data.lights.new("Key", type='AREA')
    light_data.energy = 120
    light_data.size = 2.0
    light = bpy.data.objects.new("Key", light_data)
    light.location = (1.2, -1.8, 1.6)
    light.rotation_euler = (math.radians(55), 0, math.radians(32))
    bpy.context.collection.objects.link(light)

    fill_data = bpy.data.lights.new("Fill", type='AREA')
    fill_data.energy = 45
    fill_data.size = 2.5
    fill = bpy.data.objects.new("Fill", fill_data)
    fill.location = (-1.6, -1.2, 1.0)
    fill.rotation_euler = (math.radians(65), 0, math.radians(-50))
    bpy.context.collection.objects.link(fill)

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 48
    cam = bpy.data.objects.new("Cam", cam_data)
    cam.location = (0.05, -1.45, 0.42)
    cam.rotation_euler = (math.radians(78), 0, 0)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    p1 = build_hardhat()
    p2 = build_safety_vest()
    p3 = build_hammer()
    p4 = build_timber_plank()
    print(f"Exported construction gear: HardHat={p1}p SafetyVest={p2}p Hammer={p3}p TimberPlank={p4}p")
    render_studio_preview()
    print("Preview saved:", PREVIEW_PATH)
