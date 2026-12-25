"""Wrecks and sunken finds (sea.py, cat='wreck') -> Assets/GRIDROAM/Resources/Diving/Wrecks for the dive shader.
Blender -b --factory-startup --python scripts/blender/worldkit/sea_wrecks.py -- [name prefixes...]
The dive shader reads linear vertex colour and uses uv.x as sway, so colours are converted, shaded by their occlusion and overgrown here, and uv is zero."""
import os, sys
W = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, W)
import bpy
from mathutils import Vector, noise
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
import wk, sea
OUT = os.environ.get('WRECKS_OUT') or os.path.abspath(W + '/../../../Assets/GRIDROAM/Resources/Diving/Wrecks'); os.makedirs(OUT, exist_ok=True)
want = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
lin = lambda c: c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4
ALGAE, CRUST, SAND = [tuple(map(lin, wk.rgb(c))) for c in ('#5E6B3A', '#8E6A62', '#A79A7A')]
for name, d in wk.MODELS.items():
    if d['cat'] != 'wreck' or want and not any(name.startswith(p) for p in want): continue
    (o, tris), = wk.make(name); me = o.data; big = name.startswith('Wreck_'); col = me.color_attributes['Col']; nr = me.corner_normals
    for li, l in enumerate(me.loops):
        p = me.vertices[l.vertex_index].co; r, g, b, a = col.data[li].color; c = [lin(q) for q in (r, g, b)]; q = p * (.55 if big else 5)
        n = noise.noise(q) * .6 + noise.noise(q * 2.7 + Vector((7, 3, 1))) * .4; up = max(0, nr[li].vector.z)
        grow = max(0, min(1, (n + .12 + .3 * up) * (1.5 if big else .7))) * (.8 if big else .35); crust = max(0, min(1, (noise.noise(q * 1.6 + Vector((31, 5, 9))) - .15) * 2.2)) * (.7 if big else .25)
        for i in range(3): c[i] = c[i] + (ALGAE[i] - c[i]) * grow; c[i] = c[i] + (CRUST[i] - c[i]) * crust; c[i] = c[i] + (SAND[i] - c[i]) * (max(0, 1 - p.z / .5) * .45 if big else 0); c[i] *= .35 + .65 * a
        col.data[li].color = (*c, 1)
    for u in list(me.uv_layers): 
        for q in u.data: q.uv = (0, 0)
    me.uv_layers.remove(me.uv_layers[1])
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + '.fbx'), use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='Z', axis_up='Y', bake_space_transform=True, use_mesh_modifiers=False, mesh_smooth_type='OFF', colors_type='LINEAR', add_leaf_bones=False, bake_anim=False)
    print('WRECK', name, tris)
