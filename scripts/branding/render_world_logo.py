"""Renders the "Bizim Dünyamız" emblem: our island as a small planet, built from the game's own models (WorldKit houses,
clock tower and lighthouse, game cars and trees) and lit like a golden hour in the game.

Blender -b --factory-startup --python scripts/branding/render_world_logo.py -- <out.png> [size] [samples]
Writes a square picture with a transparent background; generate_app_icon.py puts it on the icon background."""
import glob, importlib, math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, '..', '..')); W = os.path.join(ROOT, 'scripts/blender/worldkit'); sys.path.insert(0, W)
import bpy
from mathutils import Euler, Matrix, Vector, noise
import wk
for f in sorted(glob.glob(W + '/*.py')):
    n = os.path.basename(f)[:-3]
    if n not in ('wk', 'export', 'preview', 'world_docs', 'colliders'): importlib.import_module(n)
a = sys.argv[sys.argv.index('--') + 1:]; OUT = os.path.abspath(a[0]); SIZE = int(a[1]) if len(a) > 1 else 512; SPP = int(a[2]) if len(a) > 2 else 48
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene; R = 10.0; STAND = Matrix(); LOW = 0.


def mat(name, col, rough=.6, metal=0., bump=0., bscale=8., emit=None, coat=0.):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal; b.inputs['Coat Weight'].default_value = coat
    if emit: b.inputs['Emission Color'].default_value = (*emit[:3], 1); b.inputs['Emission Strength'].default_value = emit[3]
    if bump:
        t = nt.nodes.new('ShaderNodeTexNoise'); t.inputs['Scale'].default_value = bscale; t.inputs['Detail'].default_value = 6
        c = nt.nodes.new('ShaderNodeTexCoord'); nt.links.new(c.outputs['Object'], t.inputs['Vector']); k = nt.nodes.new('ShaderNodeBump'); k.inputs['Strength'].default_value = bump; k.inputs['Distance'].default_value = .12
        nt.links.new(next(o for o in t.outputs if o.type == 'VALUE'), k.inputs['Height']); nt.links.new(k.outputs[0], b.inputs['Normal'])
    return m


GRASS, SAND, ROCK = (.10, .23, .035), (.72, .50, .26), (.20, .15, .11)


def dirv(lon, lat):
    """lon to the right, lat up from the point that faces the camera."""
    lo, la = math.radians(lon), math.radians(lat); return Vector((math.sin(lo) * math.cos(la), -math.cos(lo) * math.cos(la), math.sin(la)))


def coast(d):
    """>0 land, <0 sea. The upper half is the island, the sea comes in at the front."""
    lat = math.degrees(math.asin(max(-1, min(1, d.z)))); n = noise.fractal(d * 2.1 + Vector((3.1, 1.7, 5.3)), .8, 2.1, 4)
    return (lat - COAST) / 16 + n * .85


def planet():
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=8 if SIZE > 600 else 7, radius=1); o = bpy.context.object; o.name = 'Land'; me = o.data; col = me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT')
    for i, v in enumerate(me.vertices):
        d = v.co.normalized(); h = coast(d); up = min(1, max(0, h / .22)); rough = noise.fractal(d * 14, .9, 2, 3) * .035
        v.co = d * (R + (-.55 if h < -.25 else -.10 + max(h, -.25) * 1.4 if h < .1 else .05 + .16 * up + rough * up))
        g = Vector(GRASS) * (1 + noise.fractal(d * 5, 1, 2, 3) * .55); s = Vector(SAND); t = min(1, max(0, (h - .16) / .10)); c = s.lerp(g, t); col.data[i].color = (*c, 1)
    m = mat('Land', GRASS, .92, bump=.35, bscale=26); nt = m.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); vc = nt.nodes.new('ShaderNodeVertexColor'); vc.layer_name = 'Col'; nt.links.new(vc.outputs[0], b.inputs['Base Color'])
    me.materials.append(m); [setattr(p, 'use_smooth', True) for p in me.polygons]
    bpy.ops.mesh.primitive_uv_sphere_add(segments=256, ring_count=128, radius=R); s = bpy.context.object; s.name = 'Sea'; bpy.ops.object.shade_smooth()
    m = mat('Sea', (.004, .16, .24), .08, bump=.8, bscale=1.6, coat=.6); nt = m.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    # turquoise shallows along the coast, deep blue further out
    vcol = s.data.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT')
    for i, v in enumerate(s.data.vertices):
        h = coast(v.co.normalized()); t = min(1, max(0, (h + 1.0) / 1.0)) ** 1.8; foam = max(0, 1 - abs(h + .055) / .05) * (.5 + .5 * noise.noise(v.co * 3.2)); c = Vector((.004, .085, .19)).lerp(Vector((.02, .46, .46)), t).lerp(Vector((.85, .93, .92)), min(1, foam)); vcol.data[i].color = (*c, 1)
    vc = nt.nodes.new('ShaderNodeVertexColor'); vc.layer_name = 'Col'; nt.links.new(vc.outputs[0], b.inputs['Base Color']); s.data.materials.append(m)


def stand(objs, lon, lat, scale, turn=0, sink=.0, lift=0.):
    d = dirv(lon, lat); up = d; right = Vector((0, 0, 1)).cross(up) if abs(up.z) < .99 else Vector((1, 0, 0)); right.normalize(); fw = up.cross(right)     # model front (+Y) looks away; turn=180 faces us
    M = Matrix((right, fw, up)).transposed().to_4x4(); M = Matrix.Translation(d * (R + .17 - sink + lift)) @ M @ Matrix.Rotation(math.radians(turn), 4, 'Z') @ Matrix.Scale(scale, 4)
    global STAND; STAND = M
    for o in objs: o.matrix_world = M @ o.matrix_world


def kit(name, *p, **k): o = wk.make(name, only=0)[0][0]; o.name = name + str(len(bpy.data.objects)); bpy.context.view_layer.update(); stand([o], *p, **k); return o


def fbx(path, *p, tint=None, **k):
    was = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT, 'Assets/GRIDROAM', path)); new = [o for o in bpy.data.objects if o not in was]; bpy.context.view_layer.update()
    keep = [o for o in new if o.type == 'MESH' and not any(x in o.name for x in ('LOD1', 'LOD2', 'LOD3', 'Collider', 'COL_'))]; lo = min((o.matrix_world @ Vector(c)).z for o in keep for c in o.bound_box)
    global LOW; LOW = lo
    for o in keep: M = o.matrix_world.copy(); o.parent = None; o.matrix_world = Matrix.Translation((0, 0, -lo)) @ M
    if tint:
        for o in keep:
            for sl in o.material_slots: sl.material = BARK if any(x in (sl.material.name if sl.material else '').lower() for x in ('bark', 'trunk', 'wood')) else LEAF
    for o in new:
        if o not in keep: bpy.data.objects.remove(o)
    bpy.context.view_layer.update(); stand(keep, *p, **k); return keep



def car(path, *p, axle=(.78, 1.32, -1.36), **k):
    """The game car with its four wheels and a clean red paint."""
    path = 'Art/Models/Blender/' + path; body = fbx(path, *p, **k)
    for o in body:
        for m in [x.material for x in o.material_slots if x.material]:
            b = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None) if m.node_tree else None
            if b and m.name.startswith('BodyPaint'): b.inputs['Base Color'].default_value = (.62, .012, .012, 1); b.inputs['Roughness'].default_value = .22; b.inputs['Coat Weight'].default_value = 1; b.inputs['Metallic'].default_value = 0
            if b and m.name.startswith('Headlight'): b.inputs['Emission Color'].default_value = (1, .85, .55, 1); b.inputs['Emission Strength'].default_value = 6
    for x in (-axle[0], axle[0]):
        for y in axle[1:]:
            was = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT, 'Assets/GRIDROAM/Art/Models/Blender/Car_Wheel.fbx')); bpy.context.view_layer.update()
            for o in set(bpy.data.objects) - was: o.matrix_world = STAND @ Matrix.Translation((x, y, .34 - LOW)) @ (Matrix.Rotation(math.pi, 4, 'Z') if x < 0 else Matrix()) @ o.matrix_world


def road(points, width=1.25):
    """Asphalt ribbon with kerbs and a dashed centre line, laid on the planet."""
    P = []
    for i in range(len(points) - 1):
        p0, p1, p2, p3 = points[max(i - 1, 0)], points[i], points[i + 1], points[min(i + 2, len(points) - 1)]
        for j in range(24): t = j / 24; P.append(tuple(.5 * (2 * p1[q] + (p2[q] - p0[q]) * t + (2 * p0[q] - 5 * p1[q] + 4 * p2[q] - p3[q]) * t * t + (3 * p1[q] - p0[q] - 3 * p2[q] + p3[q]) * t ** 3) for q in (0, 1)))
    D = [dirv(*p) for p in P]

    def strip(a0, a1, h, m, keep=lambda i: True):
        v, f = [], []
        for i, d in enumerate(D):
            t = (D[min(i + 1, len(D) - 1)] - D[max(i - 1, 0)]).normalized(); s = t.cross(d).normalized(); v += [(d * (R + h) + s * a0), (d * (R + h) + s * a1), (d * (R + h - .35) + s * a0), (d * (R + h - .35) + s * a1)]
        for i in range(len(D) - 1):
            if keep(i): q = i * 4; f += [(q, q + 1, q + 5, q + 4), (q + 1, q + 3, q + 7, q + 5), (q + 2, q, q + 4, q + 6)]
        me = bpy.data.meshes.new('Road'); me.from_pydata(v, [], f); me.materials.append(m); me.validate(); o = bpy.data.objects.new('Road', me); sc.collection.objects.link(o); bpy.context.view_layer.objects.active = o
        b = __import__('bmesh').new(); b.from_mesh(me); __import__('bmesh').ops.recalc_face_normals(b, faces=b.faces); b.to_mesh(me); b.free()
    w = width / 2; strip(-w - .14, -w, .31, KERB); strip(w, w + .14, .31, KERB); strip(-w, w, .27, ASPH); strip(-.045, .045, .285, LINE, lambda i: i % 8 < 4)


COAST = 13
ASPH = mat('Asphalt', (.035, .037, .042), .85, bump=.25, bscale=60); KERB = mat('Kerb', (.55, .52, .47), .8); LINE = mat('Line', (.95, .92, .82), .6)
LEAF = mat('Leaf', (.14, .36, .045), .75, bump=.4, bscale=9); BARK = mat('Bark', (.16, .08, .04), .9)
exec(open(os.path.join(HERE, 'world_logo_layout.py')).read())

wk.preview_material().use_backface_culling = False
b = next(n for n in wk.preview_material().node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value = .55

# light: low warm sun from the left, soft sky, cool rim from behind
def sun(name, rot, e, col, ang=1.5): l = bpy.data.lights.new(name, 'SUN'); l.energy = e; l.color = col; l.angle = math.radians(ang); o = bpy.data.objects.new(name, l); o.rotation_euler = Euler([math.radians(x) for x in rot]); sc.collection.objects.link(o)
sun('Key', (52, 0, -38), 4.6, (1, .80, .56)); sun('Rim', (-68, 0, 25), 2.6, (.55, .78, 1), 6)
sc.world = bpy.data.worlds.new('W'); sc.world.use_nodes = True; bg = next(n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.50, .66, .92, 1); bg.inputs[1].default_value = .75
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 85; e = math.radians(CAM_ELEV); tgt = Vector((0, 0, CAM_Z)); d = Vector((0, -math.cos(e), math.sin(e))); cam.location = tgt + d * CAM_DIST; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.data.clip_end = 500
r = sc.render; r.engine = 'CYCLES'; r.resolution_x = r.resolution_y = SIZE; r.film_transparent = True; r.image_settings.file_format = 'PNG'; r.image_settings.color_mode = 'RGBA'; r.filepath = OUT
c = sc.cycles; c.samples = SPP; c.use_denoising = True; c.max_bounces = 6
try:
    p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'METAL'; p.get_devices(); [setattr(x, 'use', True) for x in p.devices]; c.device = 'GPU'
except Exception as x: print('CPU render:', x)
sc.view_settings.view_transform = 'AgX'
try: sc.view_settings.look = 'AgX - Medium High Contrast'
except TypeError: pass
sc.view_settings.exposure = .35
bpy.ops.render.render(write_still=True); print('LOGO', OUT)
