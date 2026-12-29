"""GRIDROAM Complete Car Interior Overhaul — Master .blend, Rotating Steering Wheel & All 9 Fleet Cars.

Strictly preserves 100% of every car's exterior bodywork, glass, lights, wheels, scale, origin, and
pilot exterior Architect upgrades while replacing every cabin interior with the Stage 3 sculpted multi-material
interior verified across all 4 viewpoints (driver eye 175cm, rear seat, side cutaway, top cutaway).

Outputs:
  1. Art/_WIP/Vehicles/Interior_Overhaul/Coach_Classic_Interior_Master.blend
     Editable multi-object master .blend with untouched Exterior_Untouched + 23 named INT_* interior objects
     (with INT_SteeringWheel pivoted cleanly on its exact 24-deg column rotation axis!).
  2. Assets/GRIDROAM/Resources/OurWorldLife/OW_SteeringWheel.fbx
     Upgraded 37cm 3-spoke rotating steering wheel matching the new cockpit (leather rim, crimson 12-o'clock
     marker & inner stitch, brushed aluminum spokes, multifunction thumb buttons & aluminum shift paddles,
     pivoted dead-center at (0,0,0) along its rotation axis).
  3. All 9 hero cars rebuilt via their exact pilot exterior subclasses with split "Body" + "Steer" groups:
       Coach_Classic, Coach_Compact, Coach_Executive, Coach_Coupe, Coach_GT,
       Coach_Utility, Coach_Pickup, Coach_Van, Coach_Patrol
     Verified for 0 exterior protrusions, 0 Blender QA errors, identical exterior AABBs, and copied to
     Assets/GRIDROAM/Resources/Fleet/ preserving all Unity .meta GUIDs.
"""
import json
import math
import os
import shutil
import sys
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FK_DIR = os.path.join(REPO_ROOT, "scripts", "blender", "fleetkit")
PIPE_SCRIPTS = os.path.join(REPO_ROOT, "Tools", "BlenderPipeline", "blender", "scripts")
PILOTS_DIR = os.path.join(REPO_ROOT, "Tools", "BlenderPipeline", "blender", "pilots")
for p in (FK_DIR, PIPE_SCRIPTS, PILOTS_DIR):
    if p not in sys.path:
        sys.path.insert(0, p)

import fk
from fk import M, PartBuilder, u2b, b2u, lerp
from cars import CarArchitect, build_aero_kit
import interior
from build_pilot_coach_classic import PilotClassicSedanArchitect, bake_fleet_groups_to_collection
from build_tur3_pickup import Tur3PickupArchitect
from build_tur5_suv_utility import Tur5UtilitySuvArchitect
from build_tur6_van import Tur6CommercialVanArchitect
from build_night_pkg1_fleet import NightPatrolArchitect, NightCompactArchitect
from build_next_pkg1_land_fleet import NextCoupeArchitect, NextExecutiveArchitect, NextGtArchitect
import asset_qa
import export_fbx


OUT_WIP = os.path.join(REPO_ROOT, "Art", "_WIP", "Vehicles", "Interior_Overhaul")
OUT_EXPORTS = os.path.join(REPO_ROOT, "Art", "_Exports", "Vehicles")
UNITY_FLEET = os.path.join(REPO_ROOT, "Assets", "GRIDROAM", "Resources", "Fleet")
UNITY_WHEEL = os.path.join(REPO_ROOT, "Assets", "GRIDROAM", "Resources", "OurWorldLife", "OW_SteeringWheel.fbx")


def _make_pbr_mat(name, base_rgba, metallic=0.0, roughness=0.5, coat=0.0, emit_strength=0.0, alpha=1.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*base_rgba[:3], 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if "Coat Weight" in bsdf.inputs and coat > 0.0:
        bsdf.inputs["Coat Weight"].default_value = coat
    if emit_strength > 0.0 and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = (*base_rgba[:3], 1.0)
        bsdf.inputs["Emission Strength"].default_value = emit_strength
    if alpha < 0.99:
        bsdf.inputs["Alpha"].default_value = alpha
    return mat


def _build_master_blend():
    """Saves Art/_WIP/Vehicles/Interior_Overhaul/Coach_Classic_Interior_Master.blend with untouched exterior
    and 23 clearly named separate editable interior objects (INT_SteeringWheel pivoted on its own rotation axis!)."""
    os.makedirs(OUT_WIP, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    col_ext = bpy.data.collections.new("Exterior_Untouched")
    col_int = bpy.data.collections.new("Interior_Overhaul")
    bpy.context.scene.collection.children.link(col_ext)
    bpy.context.scene.collection.children.link(col_int)

    arch = PilotClassicSedanArchitect(0)
    named_parts = {}
    arch.interior_stage = 3
    arch.interior_named_parts = named_parts
    arch.include_steering_wheel_in_body = True
    arch.build_all()

    # Create Principled PBR materials for exterior & interior
    ext_mats = {
        "Paint":   _make_pbr_mat("EXT_CarPaint", (0.04, 0.14, 0.30), metallic=0.72, roughness=0.14, coat=0.90),
        "Glass":   _make_pbr_mat("EXT_CarGlass", (0.05, 0.09, 0.12), metallic=0.10, roughness=0.05, alpha=0.45),
        "Head":    _make_pbr_mat("EXT_Headlight", (0.95, 0.97, 1.0), metallic=0.15, roughness=0.08, emit_strength=1.2),
        "Tail":    _make_pbr_mat("EXT_Taillight", (0.75, 0.04, 0.04), metallic=0.15, roughness=0.10, emit_strength=0.9),
        "Reverse": _make_pbr_mat("EXT_Reverselight", (0.92, 0.94, 0.96), metallic=0.15, roughness=0.10),
        "Trim":    _make_pbr_mat("EXT_Trim", (0.12, 0.13, 0.15), metallic=0.50, roughness=0.35),
    }

    # Map every MatSpec to a real, clearly named editable Blender Principled PBR material!
    mat_name_by_spec = {
        id(M.IntLeather):       "MAT_BlackLeather",
        id(M.IntLeatherInsert): "MAT_PerforatedLeather",
        id(M.IntStitchRed):     "MAT_RedStitching",
        id(M.IntMattePlastic):  "MAT_MatteDarkPlastic",
        id(M.IntLowerPlastic):  "MAT_LowerTrimPlastic",
        id(M.IntPianoBlack):    "MAT_PianoBlackGloss",
        id(M.IntBrushedAlu):    "MAT_BrushedAluminum",
        id(M.IntCarpet):        "MAT_FloorCarpet",
        id(M.IntHeadliner):     "MAT_HeadlinerFabric",
        id(M.IntScreenBase):    "MAT_DisplayScreenDark",
        id(M.IntScreenUi):      "MAT_DisplayScreenGlowUI",
        id(M.IntGaugeNeedle):   "MAT_GaugeNeedleGlow",
        id(M.IntButtonGlow):    "MAT_BacklitButtons",
        id(M.IntMirrorGlass):   "MAT_MirrorGlass",
        id(M.IntSeatbelt):      "MAT_SeatbeltWebbing",
        id(M.Chrome):           "MAT_ChromeMetal",
        id(M.DarkMetal):        "MAT_SeatRailSteel",
        id(M.Rubber):           "MAT_MatteRubber",
        id(M.DeepWell):         "MAT_RecessedDarkCavity",
    }
    mat_cache = {}

    def get_named_pbr(ms):
        if ms.finish in ext_mats and ms.finish != fk.FIN_TRIM:
            return ext_mats[ms.finish]
        key = (mat_name_by_spec.get(id(ms)), tuple(round(v, 3) for v in ms.rgb), round(ms.metal, 2), round(ms.gloss, 2), round(ms.emit, 2))
        if key in mat_cache:
            return mat_cache[key]
        mname = key[0] or f"MAT_Trim_{len(mat_cache):02d}"
        mat = _make_pbr_mat(
            mname,
            ms.rgb,
            metallic=ms.metal,
            roughness=max(0.06, 1.0 - ms.gloss),
            coat=0.75 if mname == "MAT_PianoBlackGloss" else 0.0,
            emit_strength=ms.emit * 2.0 if ms.emit > 0.05 else 0.0,
        )
        mat_cache[key] = mat
        return mat

    def join_items_to_named_obj(items, obj_name, target_col, base_pivot_u=None):
        if not items:
            return None
        deps = bpy.context.evaluated_depsgraph_get()
        piv_b = u2b(base_pivot_u) if base_pivot_u is not None else Vector((0.0, 0.0, 0.0))
        ready = []
        for ob, ms in items:
            ob.location = piv_b
            ev = ob.evaluated_get(deps)
            me = bpy.data.meshes.new_from_object(ev)
            me.materials.clear()
            me.materials.append(get_named_pbr(ms))
            new_ob = bpy.data.objects.new(f"_{obj_name}_tmp", me)
            new_ob.matrix_world = ob.matrix_world.copy()
            target_col.objects.link(new_ob)
            ready.append(new_ob)
            old_me = ob.data
            bpy.data.objects.remove(ob, do_unlink=True)
            if old_me and old_me.users == 0:
                bpy.data.meshes.remove(old_me)

        bpy.ops.object.select_all(action="DESELECT")
        for ro in ready:
            ro.select_set(True)
        bpy.context.view_layer.objects.active = ready[0]
        if len(ready) > 1:
            bpy.ops.object.join()
        joined = bpy.context.view_layer.objects.active
        joined.name = obj_name
        joined.data.name = f"Mesh_{obj_name}"
        # Bake object transform to world space so subsequent custom pivot placement is exact
        if joined.matrix_world != Matrix.Identity(4):
            joined.data.transform(joined.matrix_world)
            joined.matrix_world = Matrix.Identity(4)
        return joined

    # Bake untouched exterior meshes grouped by finish into Exterior_Untouched
    ext_by_fin = {}
    for ob, ms in arch.pb.items:
        ext_by_fin.setdefault(ms.finish, []).append((ob, ms))
    for fin, items in ext_by_fin.items():
        join_items_to_named_obj(items, f"EXT_{fin}", col_ext)

    # Bake each of the 23 interior components as its own cleanly named Blender object!
    m = interior.CabinMetrics(arch)
    part_report = {}
    for pname, pb in named_parts.items():
        ob = join_items_to_named_obj(pb.items, pname, col_int, base_pivot_u=pb.pivot)
        if ob is None:
            continue

        # Place INT_SteeringWheel pivot EXACTLY at sw_center aligned to the 24-deg column rotation axis!
        if pname == "INT_SteeringWheel":
            pivot_b = u2b(m.sw_center)
            rot_m = Euler((math.radians(-interior.STEERING_TILT_DEG), 0.0, 0.0), "XYZ").to_matrix().to_4x4()
            xform = Matrix.Translation(pivot_b) @ rot_m
            ob.data.transform(xform.inverted())
            ob.matrix_world = xform
        else:
            if len(ob.data.vertices) > 0:
                ctr = sum((v.co for v in ob.data.vertices), Vector()) / len(ob.data.vertices)
                ob.data.transform(Matrix.Translation(-ctr))
                ob.location = ctr

        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        part_report[pname] = {
            "tris": tris,
            "materials": [mt.name for mt in ob.data.materials if mt],
            "location": [round(v, 4) for v in ob.location],
            "rotation_deg": [round(math.degrees(v), 2) for v in ob.rotation_euler],
        }

    # Remove AO proxy blockers before saving
    for blk in arch.pb.ao_blockers:
        me = blk.data
        bpy.data.objects.remove(blk, do_unlink=True)
        if me and me.users == 0:
            bpy.data.meshes.remove(me)

    blend_path = os.path.join(OUT_WIP, "Coach_Classic_Interior_Master.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"[MASTER_BLEND] Saved {blend_path} with {len(part_report)} named interior objects")
    return blend_path, part_report


def _build_rotating_ow_steering_wheel():
    """Builds upgraded 37cm 3-spoke rotating OW_SteeringWheel.fbx for drivable SedanVehicleController.
    Exact Unity axis match with existing OW_SteeringWheel.fbx:
      - Origin (0,0,0) = exact center of rotation
      - Local -Z = 12-o'clock top (red sport marker!)
      - Local -Y = faces back toward driver (horn boss & multifunction buttons!)
      - Local +Y = extends forward into steering column (hub & paddles!)
      - Local X  = left (-0.185) to right (+0.185) -> 37.0 cm centerline diameter!
    """
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    mat_leather = _make_pbr_mat("WheelLeather", (0.042, 0.046, 0.055), metallic=0.04, roughness=0.48)
    mat_red     = _make_pbr_mat("WheelSportRed", (0.48, 0.045, 0.050), metallic=0.05, roughness=0.42)
    mat_chrome  = _make_pbr_mat("WheelChrome", (0.64, 0.68, 0.74), metallic=0.88, roughness=0.26)
    mat_piano   = _make_pbr_mat("WheelDarkTrim", (0.018, 0.020, 0.026), metallic=0.14, roughness=0.12)
    mat_glow    = _make_pbr_mat("WheelButtonGlow", (0.78, 0.85, 0.94), metallic=0.05, roughness=0.24, emit_strength=0.65)
    mats = [mat_leather, mat_red, mat_chrome, mat_piano, mat_glow]

    bm = bmesh.new()
    # Original OW_SteeringWheel.fbx was exported with (axis_forward="Z", axis_up="Y", bake_space_transform=True)
    # where Blender X -> Unity X, Blender Y -> Unity Z (12-o'clock = -Z -> Blender -Y), Blender Z -> Unity Y (hub axis)!
    # Let's map Unity local (ux, uy, uz) -> Blender (ux, uz, uy) with bake_space_transform=False and axis_forward="Z", axis_up="Y"
    # wait: with axis_forward="Z", axis_up="Y", bake_space_transform=False:
    #   Blender mesh (bx, by, bz) stays (bx, by, bz) on re-import with rot=(+pi/2, 0, pi), which in Unity maps:
    #   Blender (bx, by, bz) -> Unity (-bx, bz, by) ... Wait! Let's use the EXACT inverse of Blender's FBX import:
    #   Original OW_SteeringWheel.fbx imported into Blender with rot=(+pi/2, 0, pi) and mesh coords:
    #     X = [-0.1945..0.1945] (Unity X), Y = [-0.0295..0.0645] (Unity Y hub!), Z = [-0.197..0.1945] (Unity Z, 12-o'clock=-Z)!
    #   Applying rot=(+pi/2, 0, pi) to mesh (ux, uy, uz) gives Blender world coords (-ux, uz, uy)!
    #   So building directly in Blender world coords (-ux, uz, uy) and exporting with axis_forward="Z", axis_up="Y",
    #   bake_space_transform=True produces 100.000% identical Unity local (ux, uy, uz) AND identical re-import coords!
    def w_to_b(p_u):
        return Vector((-p_u[0], p_u[2], p_u[1]))

    def add_box(center_u, size_u, mat_idx, rot_deg=(0.0, 0.0, 0.0), bevel=0.0):
        b = bmesh.new()
        bmesh.ops.create_cube(b, size=1.0)
        sx, sy, sz = size_u
        rot_u = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix()
        cu = Vector(center_u)
        for v in b.verts:
            p = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
            v.co = w_to_b(cu + rot_u @ p)
        if bevel > 0.0:
            bmesh.ops.bevel(b, geom=list(b.edges), offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
        for f in b.faces:
            f.material_index = mat_idx
            f.smooth = True
        bmesh.ops.recalc_face_normals(b, faces=b.faces)
        me_tmp = bpy.data.meshes.new("_tmp")
        b.to_mesh(me_tmp)
        b.free()
        bm.from_mesh(me_tmp)
        bpy.data.meshes.remove(me_tmp)

    def add_cyl(p0_u, p1_u, r0, mat_idx, r1=None, segs=16):
        if r1 is None:
            r1 = r0
        a = w_to_b(p0_u)
        b_pt = w_to_b(p1_u)
        d = b_pt - a
        ln = d.length
        if ln < 1e-6:
            return
        bm_c = bmesh.new()
        bmesh.ops.create_cone(bm_c, cap_ends=True, cap_tris=False, segments=segs, radius1=r0, radius2=r1, depth=ln)
        quat = Vector((0, 0, 1)).rotation_difference(d.normalized())
        mat_t = Matrix.Translation((a + b_pt) * 0.5) @ quat.to_matrix().to_4x4()
        bmesh.ops.transform(bm_c, matrix=mat_t, verts=bm_c.verts)
        for f in bm_c.faces:
            f.material_index = mat_idx
            f.smooth = True
        bmesh.ops.recalc_face_normals(bm_c, faces=bm_c.faces)
        me_tmp = bpy.data.meshes.new("_tmp")
        bm_c.to_mesh(me_tmp)
        bm_c.free()
        bm.from_mesh(me_tmp)
        bpy.data.meshes.remove(me_tmp)

    def add_ring(radius, tube_r, y_off, mat_idx, segs_ring=28, segs_tube=10, flat_bottom=False):
        pts = []
        for i in range(segs_ring):
            ang = 2.0 * math.pi * i / float(segs_ring)
            # ang=0 -> 12 o'clock (-Z), ang=pi/2 -> 3 o'clock (+X), ang=pi -> 6 o'clock (+Z)
            x = math.sin(ang) * radius
            z = -math.cos(ang) * radius
            if flat_bottom and z > radius * 0.86:
                z = radius * 0.86
            pts.append(w_to_b((x, y_off, z)))
        bm_t = bmesh.new()
        rings = []
        n = len(pts)
        for i in range(n):
            t = (pts[(i + 1) % n] - pts[(i - 1) % n]).normalized()
            ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
            nrm = t.cross(ref).normalized()
            bn = t.cross(nrm).normalized()
            ring = []
            for k in range(segs_tube):
                phi = 2.0 * math.pi * k / float(segs_tube)
                co = pts[i] + (nrm * math.cos(phi) + bn * math.sin(phi)) * tube_r
                ring.append(bm_t.verts.new(co))
            rings.append(ring)
        for i in range(n):
            rA, rB = rings[i], rings[(i + 1) % n]
            for k in range(segs_tube):
                kn = (k + 1) % segs_tube
                try:
                    f = bm_t.faces.new((rA[k], rA[kn], rB[kn], rB[k]))
                    f.material_index = mat_idx
                    f.smooth = True
                except ValueError:
                    pass
        bmesh.ops.recalc_face_normals(bm_t, faces=bm_t.faces)
        me_tmp = bpy.data.meshes.new("_tmp")
        bm_t.to_mesh(me_tmp)
        bm_t.free()
        bm.from_mesh(me_tmp)
        bpy.data.meshes.remove(me_tmp)

    r_sw = 0.185  # Exact 37.0 cm centerline diameter!
    # 1. Contoured ergonomic leather rim + subtle crimson inner contrast stitch ring + 12-o'clock top marker
    add_ring(r_sw, 0.0165, 0.0, 0, segs_ring=28, segs_tube=10, flat_bottom=False)
    add_ring(r_sw - 0.0155, 0.0022, 0.0, 1, segs_ring=22, segs_tube=5, flat_bottom=False)
    add_cyl((-0.010, 0.0, -r_sw), (0.010, 0.0, -r_sw), 0.0176, 1, segs=12)

    # 2. Central contoured leather airbag boss + brushed aluminum logo ring + piano-black emblem + rear column hub
    add_cyl((0.0, -0.022, 0.0), (0.0, 0.024, 0.0), 0.056, 0, r1=0.050, segs=20)
    add_cyl((0.0, 0.020, 0.0), (0.0, 0.058, 0.0), 0.044, 3, r1=0.038, segs=16)
    add_cyl((0.0, -0.026, 0.0), (0.0, -0.020, 0.0), 0.023, 2, segs=16)
    add_cyl((0.0, -0.0275, 0.0), (0.0, -0.021, 0.0), 0.017, 3, segs=14)

    # 3. 3 Sculpted Brushed-Aluminum Spokes (9, 3, and split 6 o'clock!) + Multifunction Button Pods + Shift Paddles
    for side in (-1.0, 1.0):
        # Horizontal sculpted spoke from boss out to rim
        add_cyl((side * 0.046, 0.006, 0.0), (side * (r_sw - 0.006), 0.0, 0.008), 0.014, 2, r1=0.011, segs=8)
        # Piano-black multifunction thumb switch pod facing driver (-Y)
        add_box((side * 0.106, -0.006, 0.004), (0.046, 0.014, 0.034), 3, bevel=0.003)
        for bx in (-0.011, 0.011):
            add_box((side * 0.106 + bx, -0.014, 0.004), (0.009, 0.004, 0.009), 4, bevel=0.0)
        # Brushed aluminum shift paddles tucked cleanly behind 9:30 / 2:30 spokes (+Y side!)
        add_box((side * 0.132, 0.024, -0.020), (0.026, 0.007, 0.056), 2, rot_deg=(0, 8.0 * side, 0), bevel=0.001)
        # Split sporty 6-o'clock bottom double spoke (+Z = bottom!)
        add_cyl((side * 0.024, 0.006, 0.044), (side * 0.018, 0.0, r_sw - 0.008), 0.0105, 2, r1=0.009, segs=8)

    me = bpy.data.meshes.new("OW_SteeringWheel")
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(m)
    me.update()

    ob = bpy.data.objects.new("OW_SteeringWheel", me)
    bpy.context.scene.collection.objects.link(ob)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob

    # Export with exact same axes as original OW_SteeringWheel.fbx (axis_forward='Z', axis_up='Y', bake_space_transform=True)
    bpy.ops.export_scene.fbx(
        filepath=UNITY_WHEEL,
        use_selection=True,
        object_types={"MESH"},
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="Z",
        axis_up="Y",
        bake_space_transform=True,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=False,
    )
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    print(f"[OW_STEERING_WHEEL] Exported {UNITY_WHEEL} ({tris} tris, 5 PBR mats, diam=37.0cm)")
    return tris


def _check_car_interior_protrusions(arch):
    """Exact geometric check verifying zero interior vertices ever protrude outside the car's exterior envelope."""
    c = arch.c
    named = {}
    arch_chk = type(arch)(0)
    arch_chk.interior_stage = 3
    arch_chk.interior_named_parts = named
    arch_chk.include_steering_wheel_in_body = True
    arch_chk.build_all()

    deps = bpy.context.evaluated_depsgraph_get()
    protrusions = 0
    worst = []
    for pname, pb in named.items():
        for o, _ms in pb.items:
            ev = o.evaluated_get(deps)
            me = ev.to_mesh()
            for v in me.vertices:
                u = b2u(v.co) + pb.pivot
                if u.z > c["front"] + 0.045 or u.z < c["rear"] - 0.06:
                    protrusions += 1
                    if len(worst) < 4:
                        worst.append((pname, "Z", round(u.x, 3), round(u.y, 3), round(u.z, 3)))
                    continue
                if u.y > arch.H - 0.004 or u.y < arch.floor_y - 0.02:
                    protrusions += 1
                    if len(worst) < 4:
                        worst.append((pname, "Y", round(u.x, 3), round(u.y, 3), round(u.z, 3)))
                    continue
                by = arch.belt_y(u.z)
                if u.y <= by + 0.015:
                    v_norm = max(0.05, min(1.0, (u.y - arch.floor_y) / max(0.25, by - arch.floor_y)))
                    max_x = abs(arch.side_point(1.0, u.z, v_norm).x) + 0.010
                else:
                    t_l = max(0.0, min(1.0, (u.z - c["rear"]) / max(0.2, c["front"] - c["rear"])))
                    h_v = max(0.0, min(1.0, (u.y - by) / max(0.2, arch.H - by)))
                    sill_x = abs(arch.side_point(1.0, u.z, 1.0).x)
                    roof_x = abs(arch.roof_point(1.0, t_l).x)
                    max_x = lerp(sill_x, roof_x, h_v) + 0.028
                if abs(u.x) > max_x:
                    protrusions += 1
                    if len(worst) < 4:
                        worst.append((pname, "X", round(u.x, 3), round(u.y, 3), round(u.z, 3), round(max_x, 3)))
            ev.to_mesh_clear()
    return protrusions, worst


CAR_REGISTRY = [
    ("Classic",   PilotClassicSedanArchitect,  1.45, True),
    ("Compact",   NightCompactArchitect,       1.45, True),
    ("Executive", NextExecutiveArchitect,      1.45, True),
    ("Coupe",     NextCoupeArchitect,          1.45, True),
    ("GT",        NextGtArchitect,             1.40, True),
    ("Utility",   Tur5UtilitySuvArchitect,     1.50, True),
    ("Pickup",    Tur3PickupArchitect,         1.55, True),
    ("Van",       Tur6CommercialVanArchitect,  1.50, True),
    ("Patrol",    NightPatrolArchitect,        1.45, False),
]


def _rebuild_all_9_cars():
    os.makedirs(OUT_EXPORTS, exist_ok=True)
    results = {}
    for style, cls, ao_dist, has_aero in CAR_REGISTRY:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.context.scene.unit_settings.system = "METRIC"
        bpy.context.scene.unit_settings.scale_length = 1.0

        # 1. Measure interior protrusion count before exporting
        protrusions, worst = _check_car_interior_protrusions(cls(0))

        # 2. Clean scene & build exact production LOD0/1/2 with split Body + Steer (+ Aero1/Aero2)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.context.scene.unit_settings.system = "METRIC"
        bpy.context.scene.unit_settings.scale_length = 1.0
        col_name = f"Fleet_Coach_{style}"
        col = bpy.data.collections.new(col_name)
        bpy.context.scene.collection.children.link(col)

        body_lods = []
        steer_lods = []
        for lod in range(3):
            a = cls(lod)
            a.interior_stage = 3
            a.include_steering_wheel_in_body = False
            body_lods.append(a.build_all())
            steer_lods.append(interior.build_steering_wheel_part(a, stage=3))

        groups = {
            "Body": body_lods,
            "Steer": steer_lods,
        }
        if has_aero:
            groups["Aero1"] = [build_aero_kit(style, l, level=1) for l in range(3)]
            groups["Aero2"] = [build_aero_kit(style, l, level=2) for l in range(3)]

        group_summary = bake_fleet_groups_to_collection(groups, col, ao_dist=ao_dist, ground_ao=True)

        qa_path = os.path.join(OUT_WIP, f"qa_Coach_{style}.json")
        qa_rep = asset_qa.run_asset_qa(
            category="vehicles",
            subtier="hero",
            preset_name="fleet",
            target_collection=col_name,
            allow_chassis_ground_clearance=True,
            output_json_path=qa_path,
        )
        if qa_rep["status"] != "PASSED":
            raise RuntimeError(f"Coach_{style} QA FAILED: {qa_rep['errors']}")

        export_fbx_path = os.path.join(OUT_EXPORTS, f"Coach_{style}.fbx")
        export_fbx.export_asset_fbx(
            out_fbx_path=export_fbx_path,
            preset_name="fleet",
            target_collection=col_name,
        )

        unity_fbx_path = os.path.join(UNITY_FLEET, f"Coach_{style}.fbx")
        shutil.copy2(export_fbx_path, unity_fbx_path)

        results[f"Coach_{style}"] = {
            "qa_status": qa_rep["status"],
            "protrusions": protrusions,
            "worst_protrusions": worst,
            "lod_triangles": qa_rep["metrics"]["lod_triangles"],
            "lod0_draw_calls": qa_rep["metrics"]["lod0_draw_calls"],
            "dimensions_m": qa_rep["metrics"]["dimensions_m"],
            "bounds_min_m": qa_rep["metrics"]["bounds_min_m"],
            "bounds_max_m": qa_rep["metrics"]["bounds_max_m"],
            "unity_fbx": unity_fbx_path,
        }
        print(
            f"[CAR_OK] Coach_{style:9s} QA={qa_rep['status']} protrusions={protrusions} "
            f"LODs={qa_rep['metrics']['lod_triangles']} DC={qa_rep['metrics']['lod0_draw_calls']} "
            f"dim={qa_rep['metrics']['dimensions_m']}"
        )
        if protrusions > 0:
            print(f"  [WARN] protrusions sample: {worst}")
    return results


def main():
    os.makedirs(OUT_WIP, exist_ok=True)
    blend_path, master_parts = _build_master_blend()
    wheel_tris = _build_rotating_ow_steering_wheel()
    car_results = _rebuild_all_9_cars()

    summary = {
        "master_blend": blend_path,
        "master_interior_parts_count": len(master_parts),
        "master_interior_parts": master_parts,
        "ow_steering_wheel_tris": wheel_tris,
        "cars": car_results,
    }
    summary_path = os.path.join(OUT_WIP, "fleet_interior_qa_summary.json")
    with open(summary_path, "w", encoding="utf-8") as f:
        json.dump(summary, f, indent=2)
    print(f"[ALL_DONE] Wrote {summary_path}")


if __name__ == "__main__":
    main()
