"""Renders the UI icons: Blender -b -P render.py -- <outdir> [names...]. 256 px (cars and weapons 512x256), transparent."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *
import kit
from icons import ICONS

a = sys.argv[sys.argv.index('--') + 1:]; out = a[0]; only = a[1:]; os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
sc.render.engine = 'CYCLES'; sc.cycles.samples = 48; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 6; sc.render.film_transparent = True
try:
    pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'METAL'; pr.get_devices(); [setattr(d, 'use', True) for d in pr.devices]; sc.cycles.device = 'GPU'
except Exception as e: print('CPU', e)
sc.view_settings.view_transform = 'Standard'; sc.view_settings.look = 'None'; sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'
w = sc.world = bpy.data.worlds.new('w'); w.use_nodes = True; bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.72, .82, 1, 1); bg.inputs[1].default_value = .55


def area(loc, size, power, col):
    l = bpy.data.lights.new('l', 'AREA'); l.size = size; l.energy = power; l.color = col; o = bpy.data.objects.new('l', l); o.location = loc; o.rotation_euler = (-Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(o)
area((-3.2, -4.2, 4.6), 2.6, 330, (1, .95, .88)); area((4.2, -2.4, 1.2), 3, 90, (.75, .86, 1)); area((1.5, 4, 3.4), 2, 260, (1, 1, 1))
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'
el = math.radians(16); view = Vector((0, -math.cos(el), math.sin(el))); cam.location = view * 10; cam.rotation_euler = (-view).to_track_quat('-Z', 'Y').to_euler(); up = cam.rotation_euler.to_matrix() @ Vector((0, 1, 0))

for name, (fn, yaw, pitch, wide) in ICONS.items():
    if only and name not in only: continue
    kit.parts.clear(); fn(); obs = list(kit.parts); bpy.context.view_layer.update()
    R = Euler((math.radians(pitch), 0, math.radians(yaw))).to_matrix().to_4x4()
    for o in obs: o.matrix_world = R @ o.matrix_world
    bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); xs, ys = [], []
    for o in obs:
        e = o.evaluated_get(dg); me = e.to_mesh()
        for v in me.vertices: p = e.matrix_world @ v.co; xs.append(p.x); ys.append(p.dot(up))
        e.to_mesh_clear()
    W, H = max(xs) - min(xs), max(ys) - min(ys); asp = 2 if wide else 1; cx, cy = (max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2
    sc.render.resolution_x, sc.render.resolution_y = 256 * asp, 256; cam.data.ortho_scale = max(W / .94, H / .94 * asp)
    cam.location = view * 10 + Vector((cx, 0, 0)) + up * cy
    sc.render.filepath = os.path.join(out, name + '.png'); bpy.ops.render.render(write_still=True)
    for o in obs: bpy.data.objects.remove(o, do_unlink=True)
print('rendered')
