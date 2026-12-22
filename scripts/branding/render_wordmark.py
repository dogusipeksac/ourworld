"""Renders the two-line 3D wordmark that stands next to the planet emblem.
Blender -b --factory-startup --python scripts/branding/render_wordmark.py -- out.png "BİZİM" "DÜNYAMIZ" """
import math, os, sys
import bpy
from mathutils import Vector
out, one, two = sys.argv[sys.argv.index('--') + 1:][:3]; out = os.path.abspath(out)
FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets/GRIDROAM/Resources/UI/Fonts/Sora-Bold.ttf')
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene; font = bpy.data.fonts.load(os.path.abspath(FONT))


def mat(name, col, rough, coat=1.):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Coat Weight'].default_value = coat; return m


NAVY, CREAM, GOLD = mat('Navy', (.006, .022, .055), .35), mat('Cream', (.93, .86, .70), .32), mat('Gold', (.98, .43, .025), .28)


def word(text, size, y, m):
    for grow, z, depth, mt in ((.052, -.16, .16, NAVY), (.012, .0, .10, m)):
        c = bpy.data.curves.new(text, 'FONT'); c.body = text; c.font = font; c.size = size; c.extrude = depth; c.bevel_depth = .022; c.bevel_resolution = 3; c.offset = grow - .022 if m is mt else grow; c.space_character = 1.06; c.materials.append(mt)
        o = bpy.data.objects.new(text, c); o.location = (0, y, z); sc.collection.objects.link(o)


word(one, 1.0, 1.32, CREAM); word(two, 1.5, 0, GOLD); bpy.context.view_layer.update()
bb = [o.matrix_world @ Vector(c) for o in bpy.data.objects for c in o.bound_box]; lo = [min(v[i] for v in bb) for i in (0, 1)]; hi = [max(v[i] for v in bb) for i in (0, 1)]
w, h = hi[0] - lo[0] + .3, hi[1] - lo[1] + .3
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); cam.data.type = 'ORTHO'; cam.data.ortho_scale = w; sc.collection.objects.link(cam); sc.camera = cam; t = math.radians(9); mid = Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, 0)); cam.location = mid + Vector((0, -math.sin(t), math.cos(t))) * 20; cam.rotation_euler = (t, 0, 0)
for rot, e, col in (((38, -30, 0), 3.4, (1, .86, .68)), ((-50, 25, 0), 1.2, (.6, .8, 1))):
    l = bpy.data.lights.new('S', 'SUN'); l.energy = e; l.color = col; l.angle = .2; o = bpy.data.objects.new('S', l); o.rotation_euler = [math.radians(x) for x in rot]; sc.collection.objects.link(o)
sc.world = bpy.data.worlds.new('W'); sc.world.use_nodes = True; bg = next(n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.7, .8, 1, 1); bg.inputs[1].default_value = .8
r = sc.render; r.engine = 'CYCLES'; r.resolution_x = 1400; r.resolution_y = int(1400 * h / w); r.film_transparent = True; r.image_settings.file_format = 'PNG'; r.image_settings.color_mode = 'RGBA'; r.filepath = out; sc.cycles.samples = 64; sc.cycles.use_denoising = True; sc.view_settings.view_transform = 'Standard'
bpy.ops.render.render(write_still=True); print('WORDMARK', out)
