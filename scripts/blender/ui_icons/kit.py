"""Small modelling kit for the UI icons: every icon is built from soft bevelled shapes in a -1..1 box, facing -Y."""
import bpy, math
from mathutils import Vector, Matrix, Euler

COL = dict(white='#F4F1EA', cream='#F2DFBE', black='#23262E', dark='#3A404C', grey='#8F98A6', steel='#C3CBD6', silver='#DDE3EA', gold='#FFC02E', brass='#D99A2B',
           red='#E5382F', dred='#A3201F', orange='#FF8A1F', yellow='#FFD23D', green='#3DB54A', dgreen='#237A35', olive='#66793C', teal='#17B8A6', sky='#4DB8F2', blue='#2674DB',
           navy='#1F3D73', purple='#8A55D9', pink='#F26A9B', brown='#8A5230', dbrown='#57321F', wood='#B87840', tan='#D9A066', crust='#D98A35', skin='#F0B98D', choc='#5B3420',
           sand='#E3C48D', leaf='#58B947', mint='#8EDDB6', lilac='#C5A6F0', gun='#4B525E', gun2='#6D7683')
_mats, parts = {}, []


def lin(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return [(v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4) for v in c]


def mat(c, rough=.38, metal=0., glass=0., glow=0.):
    h = COL.get(c, c); key = (h, rough, metal, glass, glow)
    if key in _mats: return _mats[key]
    m = bpy.data.materials.new(str(key)); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); rgb = (*lin(h), 1)
    b.inputs['Base Color'].default_value = rgb; b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal
    b.inputs['Coat Weight'].default_value = .35 if metal < .5 else .1; b.inputs['Coat Roughness'].default_value = .12
    if glass: b.inputs['Alpha'].default_value = 1 - glass
    if glow: b.inputs['Emission Color'].default_value = rgb; b.inputs['Emission Strength'].default_value = glow
    _mats[key] = m; return m


def M(c, rough=.38, **k): return mat(c, rough, **k)
def metal(c='steel', rough=.24): return mat(c, rough, .85)


def _add(me, m, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), bevel=0., seg=4, smooth=True, sub=0):
    o = bpy.data.objects.new('p', me); bpy.context.scene.collection.objects.link(o)
    o.location = loc; o.rotation_euler = [math.radians(a) for a in rot]; o.scale = scale
    me.materials.clear(); me.materials.append(mat(m) if isinstance(m, str) else m)
    if smooth:
        for p in me.polygons: p.use_smooth = True
    if bevel:
        b = o.modifiers.new('b', 'BEVEL'); b.width = bevel; b.segments = seg; b.limit_method = 'ANGLE'; b.angle_limit = math.radians(32); b.harden_normals = True
    if sub:
        s = o.modifiers.new('s', 'SUBSURF'); s.levels = s.render_levels = sub
    parts.append(o); return o


def mesh(v, f):
    me = bpy.data.meshes.new('m'); me.from_pydata([tuple(p) for p in v], [], f); me.validate(); me.update(); return me


def box(c, s, m, bevel=.05, rot=(0, 0, 0)):
    x, y, z = (q / 2 for q in s)
    v = [(-x, -y, -z), (x, -y, -z), (x, y, -z), (-x, y, -z), (-x, -y, z), (x, -y, z), (x, y, z), (-x, y, z)]
    return _add(mesh(v, [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]), m, c, rot, bevel=min(bevel, min(s) * .49))


def ball(c, r, m, s=(1, 1, 1), rot=(0, 0, 0)):
    n, k = 40, 24; v, f = [(0, 0, 1)], []
    for i in range(1, k):
        a = math.pi * i / k
        v += [(math.sin(a) * math.cos(2 * math.pi * j / n), math.sin(a) * math.sin(2 * math.pi * j / n), math.cos(a)) for j in range(n)]
    v.append((0, 0, -1)); L = len(v) - 1
    f += [(0, 1 + j, 1 + (j + 1) % n) for j in range(n)] + [(L, L - n + (j + 1) % n, L - n + j) for j in range(n)]
    f += [(1 + i * n + j, 1 + (i + 1) * n + j, 1 + (i + 1) * n + (j + 1) % n, 1 + i * n + (j + 1) % n) for i in range(k - 2) for j in range(n)]
    return _add(mesh(v, f), m, c, rot, [r * q for q in s])


def soft(pr, k=7):
    """Rounds an open lathe profile (Catmull-Rom)."""
    q = [pr[0]] + list(pr) + [pr[-1]]; o = []
    for i in range(len(pr) - 1):
        a, b, c, d = (Vector(v) for v in q[i:i + 4])
        for t in (j / k for j in range(k)):
            v = .5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3); o.append((max(v.x, 0), v.y))
    return o + [pr[-1]]


def lathe(pr, m, c=(0, 0, 0), rot=(0, 0, 0), n=56, bevel=0., s=(1, 1, 1)):
    """Turned shape: pr is [(radius, z), ...] from bottom to top."""
    v, f, idx = [], [], []
    for r, z in pr:
        if r < 1e-4: idx.append([len(v)] * n); v.append((0, 0, z))
        else: idx.append(list(range(len(v), len(v) + n))); v += [(r * math.cos(2 * math.pi * j / n), r * math.sin(2 * math.pi * j / n), z) for j in range(n)]
    for a, b in zip(idx, idx[1:]):
        for j in range(n):
            q = [a[j], a[(j + 1) % n], b[(j + 1) % n], b[j]]; q = [x for i, x in enumerate(q) if x not in q[:i]]
            if len(q) > 2: f.append(q)
    if pr[0][0] > 1e-4: f.append(idx[0][::-1])
    if pr[-1][0] > 1e-4: f.append(idx[-1])
    return _add(mesh(v, f), m, c, rot, s, bevel=bevel)


def cyl(c, r, h, m, rot=(0, 0, 0), bevel=.03, r2=None, n=56): return lathe([(r, -h / 2), (r if r2 is None else r2, h / 2)], m, c, rot, n, bevel)
def disc(c, r, d, m, bevel=.03, rot=(0, 0, 0)): return cyl(c, r, d, m, (90 + rot[0], rot[1], rot[2]), bevel)


def torus(c, R, r, m, rot=(90, 0, 0), arc=360, s=(1, 1, 1)):
    n, k = 72, 20; full = arc >= 360; v, f = [], []; N = n if full else n + 1
    for i in range(N):
        a = math.radians(arc) * i / n
        v += [((R + r * math.cos(2 * math.pi * j / k)) * math.cos(a), (R + r * math.cos(2 * math.pi * j / k)) * math.sin(a), r * math.sin(2 * math.pi * j / k)) for j in range(k)]
    for i in range(n):
        p, q = i * k, ((i + 1) % N) * k
        f += [(p + j, q + j, q + (j + 1) % k, p + (j + 1) % k) for j in range(k)]
    if not full: f += [tuple(range(k))[::-1], tuple(range((N - 1) * k, N * k))]
    return _add(mesh(v, f), m, c, rot, s)


def smooth_loop(p, k=6):
    """Rounds a closed 2D outline (Catmull-Rom)."""
    o, n = [], len(p)
    for i in range(n):
        a, b, c, d = (Vector(p[(i + j) % n]) for j in (-1, 0, 1, 2))
        for t in (q / k for q in range(k)):
            o.append(tuple(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)))
    return o


def plate(p, d, m, y=0., bevel=.04, rot=(0, 0, 0), c=(0, 0, 0), soft=False, seg=4):
    """Extruded 2D outline in the XZ plane, d deep, front at y - d/2."""
    if soft: p = smooth_loop(p)
    area = sum(p[i][0] * p[(i + 1) % len(p)][1] - p[(i + 1) % len(p)][0] * p[i][1] for i in range(len(p)))
    if area < 0: p = p[::-1]
    n = len(p); v = [(x, y - d / 2, z) for x, z in p] + [(x, y + d / 2, z) for x, z in p]
    f = [tuple(range(n)), tuple(range(n, 2 * n))[::-1]] + [(i, i + n, (i + 1) % n + n, (i + 1) % n) for i in range(n)]
    return _add(mesh(v, f), m, c, rot, bevel=bevel, seg=seg)


def tube(p, r, m, c=(0, 0, 0), k=8, closed=False):
    """Round pipe through 3D points."""
    cu = bpy.data.curves.new('c', 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = r; cu.bevel_resolution = 6; cu.use_fill_caps = True; cu.resolution_u = k
    s = cu.splines.new('BEZIER'); s.bezier_points.add(len(p) - 1); s.use_cyclic_u = closed
    for b, q in zip(s.bezier_points, p): b.co = q; b.handle_left_type = b.handle_right_type = 'AUTO'
    o = bpy.data.objects.new('t', cu); bpy.context.scene.collection.objects.link(o); o.location = c
    cu.materials.append(mat(m) if isinstance(m, str) else m); parts.append(o); return o


def rod(a, b, r, m, r2=None, bevel=.02):
    a, b = Vector(a), Vector(b); d = b - a; q = d.to_track_quat('Z', 'Y').to_euler()
    return cyl((a + b) / 2, r, d.length, m, [math.degrees(x) for x in q], bevel, r2)


def ring_pts(n, R, r=None, a0=90):
    r = R if r is None else r
    return [((R if i % 2 == 0 else r) * math.cos(math.radians(a0 + 360 * i / n)), (R if i % 2 == 0 else r) * math.sin(math.radians(a0 + 360 * i / n))) for i in range(n)]


def star(c, R, d, m, bevel=.05): return plate([(x + c[0], z + c[2]) for x, z in ring_pts(10, R, R * .5)], d, m, c[1], bevel)


def rrect(x0, z0, x1, z1, r, k=6):
    o = []
    for cx, cz, a in ((x1 - r, z1 - r, 0), (x0 + r, z1 - r, 90), (x0 + r, z0 + r, 180), (x1 - r, z0 + r, 270)):
        o += [(cx + r * math.cos(math.radians(a + 90 * i / k)), cz + r * math.sin(math.radians(a + 90 * i / k))) for i in range(k + 1)]
    return o


def heart(R=1., k=48):
    o = []
    for i in range(k):
        t = 2 * math.pi * i / k; o.append((R * 16 * math.sin(t) ** 3 / 17, R * (13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)) / 17 + .1 * R))
    return o


def group(fn, loc=(0, 0, 0), rot=(0, 0, 0), s=1.):
    """Builds a sub-model and moves it as one piece."""
    n = len(parts); fn(); T = Matrix.Translation(loc) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4() @ Matrix.Scale(s, 4)
    bpy.context.view_layer.update()
    for o in parts[n:]: o.matrix_world = T @ o.matrix_world
