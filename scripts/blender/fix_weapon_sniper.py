"""Fixes the floating/detached bipod mount on Assets/GRIDROAM/Resources/OurWorldLife/OW_Weapon_Sniper.fbx.
Welds a machined Harris/Picatinny bipod swivel yoke & forend clamp saddle onto Part_Bipod so both bipod legs
connect solidly to Sniper_Chassis's forend (y = 0.020..0.036, x = -0.026..+0.026, z = 0.375..0.418) while
preserving all object names, hierarchy, local pivots, materials, and Unity .meta GUIDs."""
import os
import bpy
import bmesh

FBX_PATH = os.path.abspath(os.path.join(os.path.dirname(__file__), '../../Assets/GRIDROAM/Resources/OurWorldLife/OW_Weapon_Sniper.fbx'))

bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete()
bpy.ops.import_scene.fbx(filepath=FBX_PATH)

bipod = bpy.data.objects['Part_Bipod']
me = bipod.data

# Find GunMetalDark / BluedSteel material index on Part_Bipod
mat_idx = 0
for idx, m in enumerate(me.materials):
    if m and ('GunMetal' in m.name or 'BluedSteel' in m.name):
        mat_idx = idx
        break

bm = bmesh.new()
bm.from_mesh(me)

# Part_Bipod is at local (0.0, 0.012, 0.395) inside Sniper_Chassis.
# Sniper_Chassis forend bottom sits at Sniper local y = 0.020..0.036 (which is Part_Bipod local y = +0.008..+0.024),
# width x = -0.024..+0.024, and Part_Bipod leg pivots sit at Part_Bipod local x = +-0.088, y = 0.000, z = 0.000.
def add_box(cx, cy, cz, sx, sy, sz):
    hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
    pts = [
        (cx - hx, cy - hy, cz - hz), (cx + hx, cy - hy, cz - hz),
        (cx + hx, cy + hy, cz - hz), (cx - hx, cy + hy, cz - hz),
        (cx - hx, cy - hy, cz + hz), (cx + hx, cy - hy, cz + hz),
        (cx + hx, cy + hy, cz + hz), (cx - hx, cy + hy, cz + hz),
    ]
    vs = [bm.verts.new(p) for p in pts]
    faces = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    for f in faces:
        face = bm.faces.new([vs[i] for i in f])
        face.material_index = mat_idx

# 1. Forged horizontal bipod yoke crossbar spanning left-to-right leg hinge pivots (-0.090 .. +0.090)
add_box(0.0, 0.001, 0.001, 0.184, 0.012, 0.022)
# 2. Angled gusset arms rising from outer leg pivots into the central forend saddle
add_box(-0.046, 0.007, 0.001, 0.068, 0.012, 0.020)
add_box( 0.046, 0.007, 0.001, 0.068, 0.012, 0.020)
# 3. Central Picatinny forend clamp saddle embracing Sniper_Chassis forend (Part_Bipod y = +0.004..+0.024 -> Sniper y = 0.016..0.036)
add_box(0.0, 0.014, -0.004, 0.052, 0.022, 0.038)
# 4. Thumbscrew tension knob under the swivel saddle
add_box(0.0, -0.008, -0.002, 0.018, 0.012, 0.018)

bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(me)
bm.free()
me.update()

bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(
    filepath=FBX_PATH,
    use_selection=True,
    object_types={'MESH', 'EMPTY'},
    apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z',
    axis_up='Y',
    bake_space_transform=False,
    use_mesh_modifiers=True,
    mesh_smooth_type='FACE',
    add_leaf_bones=False,
    bake_anim=False,
)
print('FIXED OW_Weapon_Sniper.fbx -> Part_Bipod verts:', len(me.vertices), 'polys:', len(me.polygons))
