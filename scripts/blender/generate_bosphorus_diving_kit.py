"""GRIDROAM Bosphorus & Marmara Underwater Asset Kit — 10 authentic, 3-LOD mobile-budgeted Blender models:
  Fish (DiveCreature.shader: uv.x = 0 snout -> 1 tail, length 1.0 m scaled by species in Unity, snout +Y in Blender -> +Z in Unity):
    1. Sea_Fish_Lufer      (Istanbul Bluefish / Lüfer)
    2. Sea_Fish_Palamut    (Bosphorus Atlantic Bonito / Palamut)
    3. Sea_Fish_Istavrit   (Marmara Horse Mackerel / İstavrit)
    4. Sea_Fish_Kalkan     (Black Sea & Bosphorus Turbot / Kalkan — benthic flatfish)
  Benthic Fauna (DiveCreature.shader):
    5. Sea_Crab_Marmara    (Marmara Rock Crab — segmented carapace, claws & 8 legs)
    6. Sea_Starfish_Red    (Mediterranean / Marmara Red Starfish — 5 sculpted arms)
  Underwater Habitat & Discovery Pocket Props (DiveScenery.shader: uv.x = sway weight, uv.y = sway phase):
    7. Sea_ReefRock_Basalt (Layered Bosphorus basalt reef boulder with mussel/algae shelves)
    8. Sea_Kelp_Posidonia  (Waving Marmara Posidonia & ribbon kelp cluster)
    9. Sea_SunkenBoat_Taka (8.4 m sunken clinker-planked wooden Bosphorus Taka fishing boat — discovery landmark!)
   10. Sea_AmphoraCluster  (Cluster of 3 resting Greco-Roman/Byzantine two-handled terracotta amphorae)

Usage:
  BOSPHORUS_DIVE_OUT=/path/to/Resources/Diving/BosphorusKit \
    /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python scripts/blender/generate_bosphorus_diving_kit.py
"""
import bisect, math, os, sys, random
import bpy, bmesh
from mathutils import Vector, Matrix, noise

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_OUT = os.path.join(HERE, "../../Assets/GRIDROAM/Resources/Diving/BosphorusKit")
OUT = os.environ.get("BOSPHORUS_DIVE_OUT", DEFAULT_OUT)
BLEND_DIR = os.path.join(HERE, "blend_sources")
os.makedirs(OUT, exist_ok=True)
os.makedirs(BLEND_DIR, exist_ok=True)
TAU = math.tau


def clamp(v, a, b): return max(a, min(b, v))
def smooth(a, b, x): t = clamp((x - a) / max(1e-6, b - a), 0.0, 1.0); return t * t * (3.0 - 2.0 * t)
def mix(c0, c1, t): return tuple(a + (b - a) * t for a, b in zip(c0, c1))


def clear_scene():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m, do_unlink=True)
    for mat in list(bpy.data.materials): bpy.data.materials.remove(mat, do_unlink=True)


def make_mat(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bs = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if bs:
        vc = nt.nodes.new('ShaderNodeVertexColor')
        vc.layer_name = 'Col'
        nt.links.new(vc.outputs['Color'], bs.inputs['Base Color'])
        bs.inputs['Roughness'].default_value = 0.55
    return m


def add_loft(bm, rings, cap_start=True, cap_end=True):
    R = [[bm.verts.new(p) for p in r] for r in rings]
    n = len(R[0])
    for a, b in zip(R, R[1:]):
        for j in range(n):
            bm.faces.new((a[j], a[(j + 1) % n], b[(j + 1) % n], b[j]))
    if cap_start and len(R[0]) >= 3:
        bm.faces.new(R[0][::-1])
    if cap_end and len(R[-1]) >= 3:
        bm.faces.new(R[-1])
    return R


def add_tube(bm, pts, radii, segs=6, cap=True):
    if isinstance(radii, (int, float)): radii = [radii] * len(pts)
    rings = []
    for i, p in enumerate(pts):
        p = Vector(p)
        if i == 0: d = (Vector(pts[1]) - p).normalized()
        elif i == len(pts) - 1: d = (p - Vector(pts[-2])).normalized()
        else: d = (Vector(pts[i + 1]) - Vector(pts[i - 1])).normalized()
        ref = Vector((0, 0, 1)) if abs(d.z) < 0.92 else Vector((1, 0, 0))
        u = d.cross(ref).normalized()
        v = d.cross(u).normalized()
        rad = radii[i]
        rings.append([p + (u * math.cos(TAU * k / segs) + v * math.sin(TAU * k / segs)) * rad for k in range(segs)])
    return add_loft(bm, rings, cap, cap)


def add_fin_blade(bm, pts_root, pts_tip, thick, axis_normal):
    """Sculpted tapered fin with thickness along axis_normal."""
    an = Vector(axis_normal).normalized()
    n = len(pts_root)
    assert len(pts_tip) == n
    left_r, right_r, mid_t = [], [], []
    for i in range(n):
        t = i / max(1, n - 1)
        th = thick * (0.4 + 0.6 * math.sin(math.pi * t))
        pr = Vector(pts_root[i])
        pt = Vector(pts_tip[i])
        left_r.append(bm.verts.new(pr + an * th))
        right_r.append(bm.verts.new(pr - an * th))
        mid_t.append(bm.verts.new(pt))
    for i in range(n - 1):
        bm.faces.new((left_r[i], left_r[i + 1], mid_t[i + 1], mid_t[i]))
        bm.faces.new((right_r[i + 1], right_r[i], mid_t[i], mid_t[i + 1]))
    # Close leading & trailing root edges
    bm.faces.new((right_r[0], left_r[0], mid_t[0]))
    bm.faces.new((left_r[-1], right_r[-1], mid_t[-1]))


def paint_and_finish_bm(bm, name, color_fn, uv_fn, mat, smooth_shade=True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    bm.normal_update()
    col_layer = bm.loops.layers.color.new('Col')
    uv_layer = bm.loops.layers.uv.new('UVMap')
    for f in bm.faces:
        for lp in f.loops:
            v = lp.vert
            rgb = color_fn(v.co, v.normal)
            lp[col_layer] = (clamp(rgb[0], 0.01, 1.0), clamp(rgb[1], 0.01, 1.0), clamp(rgb[2], 0.01, 1.0), 1.0)
            lp[uv_layer].uv = uv_fn(v.co, v.normal)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    if smooth_shade:
        me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    me.materials.append(mat)
    me.update()
    obj = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(obj)
    return obj, len(me.polygons)


# =============================================================================
# 1..4: BOSPHORUS / MARMARA FISH MODELS (MarineLife-Grade Anatomical Sculpting)
#   Lufer (Bluefish), Palamut (Atlantic Bonito), Istavrit (Horse Mackerel),
#   Kalkan (Black Sea Turbot) — 3 monotonic LODs, DiveCreature.shader contract:
#   length ~1.0 m, snout +Y -> Unity +Z, dorsal +Z -> Unity +Y, uv.x 0..1 sway.
# =============================================================================
def ml_curve(P, n):
    """Catmull-Rom spline through 3D control points P with n segments."""
    P = [Vector(p) for p in P]
    Q = [P[0] * 2.0 - P[1]] + P + [P[-1] * 2.0 - P[-2]]
    out = []
    for i in range(n + 1):
        t = i / max(1, n) * (len(P) - 1)
        k = min(int(t), len(P) - 2)
        t -= k
        a, b, c, d = Q[k:k + 4]
        out.append(0.5 * (2.0 * b + (c - a) * t + (2.0 * a - 5.0 * b + 4.0 * c - d) * t * t + (3.0 * b - a - 3.0 * c + d) * t ** 3))
    return out


def ml_ell(bm, c, r, seg=14, ring=8, warp=None):
    c = Vector(c)
    rows = []
    for i in range(1, ring):
        v = math.pi * i / ring
        row = []
        for j in range(seg):
            a = TAU * j / seg
            d = Vector((math.sin(v) * math.cos(a), math.cos(v), math.sin(v) * math.sin(a)))
            q = Vector((d.x * r[0], d.y * r[1], d.z * r[2]))
            row.append(c + (warp(d, q) if warp else q))
        rows.append(row)
    add_loft(bm, rows, cap_start=True, cap_end=True)


def ml_pipe(bm, pts, rad, n=10, flat=1.0, ref=(0, 0, 1)):
    P = [Vector(p) for p in pts]
    rings = []
    for i, p in enumerate(P):
        d = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
        r = Vector(ref) if abs(d.dot(Vector(ref))) < 0.94 else Vector((0, 1, 0))
        a = d.cross(r).normalized()
        b = a.cross(d)
        w = rad(i / max(1, len(P) - 1)) if callable(rad) else rad
        rings.append([p + a * math.cos(TAU * j / n) * w + b * math.sin(TAU * j / n) * w * flat for j in range(n)])
    add_loft(bm, rings, cap_start=True, cap_end=True)


def ml_nz(p, f, o=0.0):
    return noise.noise(Vector((p.x * f + o, p.y * f, p.z * f)))


def ml_grain(c, p, u, k=0.08):
    f = ml_nz(p, 34.0) * k * 2.0 + (k * 0.65 if (int(u * 62.0) + int((p.z + 1.0) * 62.0)) & 1 else -k * 0.65)
    return tuple(clamp(v * (1.0 + f), 0.004, 0.99) for v in c)


def ml_add(bm, L, make, rgb_fn, sway_fn, outward=True):
    old_v = set(bm.verts)
    old_f = set(bm.faces)
    make()
    vs = [v for v in bm.verts if v not in old_v]
    fs = [f for f in bm.faces if f not in old_f]
    if outward and fs:
        bmesh.ops.recalc_face_normals(bm, faces=fs)
    bm.normal_update()
    for v in vs:
        col = rgb_fn(v.co, v.normal)
        v[L[0]] = (clamp(col[0], 0.004, 1.0), clamp(col[1], 0.004, 1.0), clamp(col[2], 0.004, 1.0), 1.0)
        v[L[1]] = clamp(sway_fn(v.co), 0.0, 1.05)
    return vs


def ml_finish_bm(bm, L, name, mat, smooth_shade=True):
    """Transfer per-vertex Col/sway layers to loop Col + UVMap matching DiveCreature.shader."""
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    bm.normal_update()
    col_layer = bm.loops.layers.color.new('Col')
    uv_layer = bm.loops.layers.uv.new('UVMap')
    vcol, vsway = L
    for f in bm.faces:
        for lp in f.loops:
            v = lp.vert
            lp[col_layer] = v[vcol]
            lp[uv_layer].uv = (v[vsway], 0.5)
    bm.verts.layers.float_color.remove(vcol)
    bm.verts.layers.float.remove(vsway)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    if smooth_shade:
        me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    me.materials.append(mat)
    me.update()
    obj = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(obj)
    return obj, len(me.polygons)


class MLBody:
    """MarineLife-grade Catmull-Rom lofted fish fuselage: prof entries = (y, top, bottom, half_width)."""
    def __init__(self, prof, rings=48, sides=24, e=0.90, z=0.0):
        q = ml_curve([(a, b, c) for a, b, c, _ in prof], rings)
        w = ml_curve([(a, d, 0.0) for a, _, _, d in prof], rings)
        self.y = [v.x for v in q]
        self.t = [max(0.0015, v.y) for v in q]
        self.b = [max(0.0015, v.z) for v in q]
        self.w = [max(0.0015, v.y) for v in w]
        self.n, self.e, self.z = sides, e, z
        self.neg = [-v for v in self.y]

    def at(self, y):
        i = max(1, min(len(self.y) - 1, bisect.bisect(self.neg, -y)))
        k = clamp((self.y[i - 1] - y) / max(1e-6, self.y[i - 1] - self.y[i]), 0.0, 1.0)
        f = lambda arr: arr[i - 1] + (arr[i] - arr[i - 1]) * k
        return f(self.t), f(self.b), f(self.w)

    def skin(self, side, y, h, out=1.0):
        t, b, w = self.at(y)
        return Vector((side * w * out * max(0.0, 1.0 - h * h) ** (self.e * 0.5), y, self.z + (t if h > 0 else b) * h * out))

    def make(self, bm):
        rings = []
        for y, t, b, w in zip(self.y, self.t, self.b, self.w):
            rings.append([
                (w * math.copysign(abs(math.sin(a)) ** self.e, math.sin(a)), y, self.z + (t if math.cos(a) > 0 else b) * math.cos(a))
                for a in [TAU * j / self.n for j in range(self.n)]
            ])
        add_loft(bm, rings, cap_start=True, cap_end=True)

    def paint(self, bm, L, tone, sway):
        def c(p, n):
            t, b, _ = self.at(p.y)
            z = p.z - self.z
            h = clamp(z / (t if z > 0 else b), -1.0, 1.0)
            return tone(p, clamp(0.5 - p.y, 0.0, 1.0), h)
        return ml_add(bm, L, lambda: self.make(bm), c, sway)


def ml_sheet(bm, L, root, tip, tone, rows=3, sway=None, notch=0.0):
    """Double-sided-safe rayed fin sheet (DiveCreature.shader has Cull Off)."""
    n = len(root)
    R = [Vector(p) for p in root]
    T = [Vector(p) for p in tip]
    g = []
    for i in range(n):
        s = i / max(1, n - 1)
        ray = (i % 2 == 0)
        row = []
        for j in range(rows + 1):
            t = j / rows
            k = t * (1.0 if ray else 1.0 - notch)
            p = R[i].lerp(T[i], k)
            v = bm.verts.new(p)
            c = tone(s, t, ray)
            v[L[0]] = (clamp(c[0], 0.004, 1.0), clamp(c[1], 0.004, 1.0), clamp(c[2], 0.004, 1.0), 1.0)
            v[L[1]] = clamp(sway(v.co), 0.0, 1.05)
            row.append(v)
        g.append(row)
    for a, b in zip(g, g[1:]):
        for j in range(rows):
            bm.faces.new((a[j], b[j], b[j + 1], a[j + 1]))


def ml_rays(a, b, d=0.78):
    return lambda s, t, r: tuple(v * (1.0 if r else d) for v in mix(a, b, smooth(0.1, 1.0, t)))


def ml_dorsal(bm, L, B, y0, y1, high, lean, tone, n, sway, notch=0.0, under=False, rows=3):
    sg = -1 if under else 1
    root, tip = [], []
    for i in range(2 * n + 1):
        s = i / (2 * n)
        y = y0 + (y1 - y0) * s
        t, b, _ = B.at(y)
        z = B.z + sg * (b if under else t) * 0.93
        h = max(0.004, high(s))
        root.append((0.0, y, z))
        tip.append((0.0, y - lean * h, z + sg * h))
    ml_sheet(bm, L, root, tip, tone, rows, sway, notch=notch)


def ml_tail(bm, L, B, y, size, fork, tone, n, sway, spread=1.0, long_=0.0, rows=4):
    t, b, _ = B.at(y)
    root, tip = [], []
    for i in range(2 * n + 1):
        s = i / n - 1.0
        k = abs(s)
        root.append((0.0, y + 0.012 * (1.0 - k), B.z + (t if s > 0 else b) * s * 0.95))
        l = size * (1.0 - fork * (1.0 - k ** 1.4)) if fork > 0 else size * (1.0 - 0.24 * k ** 2.4)
        tip.append((0.0, y - l - long_ * k ** 3, B.z + s * size * 0.82 * spread * (1.0 if fork > 0 else 0.9 + 0.1 * k)))
    ml_sheet(bm, L, root, tip, tone, rows, sway, notch=0.03)


def ml_pair(bm, L, at, length, width, down, back, tone, n, sway, out=0.55, round_=0.45, rows=3):
    for s in (-1, 1):
        root, tip = [], []
        a = Vector((s * at[0], at[1], at[2]))
        d = Vector((s * out, -back, -down)).normalized()
        o = Vector((s * 0.1, 0.35, -0.9))
        o = (o - d * o.dot(d)).normalized()
        for i in range(2 * n + 1):
            k = i / n - 1.0
            root.append(a + o * k * width * 0.28)
            tip.append(a + d * length * (1.0 - round_ * k * k) + o * k * width)
        ml_sheet(bm, L, root, tip, tone, rows, sway)


def ml_eyes(bm, L, B, y, h, r, iris, sway, lod=0):
    if lod >= 2:
        return
    seg = 12 if lod == 0 else 8
    rng = 7 if lod == 0 else 5
    for s in (-1, 1):
        c = B.skin(s, y, h, 1.0)
        ml_add(bm, L, lambda: ml_ell(bm, c - Vector((s * r * 0.32, 0, 0)), (r * 0.78, r, r), seg, rng), lambda p, n: iris, sway)
        ml_add(bm, L, lambda: ml_ell(bm, c + Vector((s * r * 0.14, 0, 0)), (r * 0.42, r * 0.62, r * 0.62), seg, rng), lambda p, n: (0.006, 0.007, 0.010), sway)
        if lod == 0:
            ml_add(bm, L, lambda: ml_ell(bm, c + Vector((s * r * 0.50, r * 0.20, r * 0.26)), (r * 0.08, r * 0.16, r * 0.16), 6, 4), lambda p, n: (0.88, 0.90, 0.90), sway)


def ml_line(bm, L, B, pts, r, rgb, sway, out=1.004):
    for s in (-1, 1):
        P = [B.skin(s, y, h, out) for y, h in pts]
        ml_add(bm, L, lambda: ml_pipe(bm, P, lambda t: r * math.sin(math.pi * min(1.0, 0.12 + t * 0.8)) + 0.0002, 5), lambda p, n: rgb, sway)


def ml_gill(bm, L, B, y, rgb, sway, r=0.0026, span=0.62, bow=0.036):
    ml_line(bm, L, B, [(y + bow * (1.0 - math.cos(math.pi * (i / 8.0 - 0.5))) - bow * 0.2, span - i / 8.0 * span * 1.9) for i in range(9)], r, rgb, sway)


def build_lufer_lod(lod, mat):
    """Istanbul Bluefish (Lüfer): sleek predatory hunter, iridescent blue-green back, gleaming silver flanks, two dorsals & strong forked tail."""
    bm = bmesh.new()
    L = (bm.verts.layers.float_color.new('Col'), bm.verts.layers.float.new('sway'))
    sway = lambda p: clamp(0.5 - p.y, 0.0, 1.0)
    rings, sides = (44, 22, 10)[lod], (22, 12, 8)[lod]
    prof = [
        (0.50, 0.007, 0.010, 0.007), (0.47, 0.028, 0.026, 0.019), (0.41, 0.056, 0.048, 0.035),
        (0.32, 0.088, 0.072, 0.052), (0.20, 0.106, 0.088, 0.062), (0.04, 0.108, 0.092, 0.064),
        (-0.12, 0.092, 0.078, 0.052), (-0.25, 0.060, 0.052, 0.032), (-0.34, 0.030, 0.028, 0.016),
        (-0.39, 0.024, 0.022, 0.010),
    ]
    B = MLBody(prof, rings, sides, e=0.88)
    back, teal, silver, belly = (0.038, 0.165, 0.235), (0.14, 0.34, 0.42), (0.58, 0.67, 0.72), (0.86, 0.89, 0.88)
    def tone(p, u, h):
        c = mix(mix(belly, silver, smooth(-0.62, -0.05, h)), teal, smooth(0.10, 0.45, h + ml_nz(p, 11.0) * 0.12))
        c = mix(c, back, smooth(0.42, 0.82, h))
        return ml_grain(c, p, u, 0.07)
    B.paint(bm, L, tone, sway)
    f_d = ml_rays((0.12, 0.22, 0.26), (0.30, 0.38, 0.40), 0.76)
    f_t = ml_rays((0.10, 0.20, 0.26), (0.20, 0.28, 0.34), 0.74)
    f_p = ml_rays((0.28, 0.36, 0.40), (0.52, 0.58, 0.60), 0.78)
    fn_r = (3, 2, 1)[lod]
    # First spiny dorsal + longer second dorsal + opposing anal + deeply forked tail
    ml_dorsal(bm, L, B, 0.21, 0.04, lambda s: 0.062 * smooth(-0.05, 0.22, s) * (1.0 - 0.65 * s), 0.55, f_d, (8, 5, 3)[lod], sway, notch=0.22, rows=fn_r)
    ml_dorsal(bm, L, B, 0.01, -0.24, lambda s: 0.076 * smooth(-0.08, 0.16, s) * (1.0 - 0.58 * s), 0.60, f_d, (12, 6, 3)[lod], sway, notch=0.06, rows=fn_r)
    ml_dorsal(bm, L, B, -0.02, -0.24, lambda s: 0.066 * smooth(-0.08, 0.18, s) * (1.0 - 0.55 * s), 0.60, f_p, (10, 5, 3)[lod], sway, under=True, rows=fn_r)
    ml_tail(bm, L, B, -0.385, 0.155, 0.64, f_t, (9, 5, 3)[lod], sway, spread=1.18, long_=0.025, rows=(4, 2, 1)[lod])
    if lod < 2:
        ml_pair(bm, L, (0.054, 0.22, -0.024), 0.135, 0.032, 0.28, 1.0, f_p, (6, 4, 2)[lod], sway, out=0.42, rows=fn_r)
        ml_pair(bm, L, (0.022, 0.18, -0.082), 0.075, 0.022, 0.78, 0.85, f_p, (4, 3, 2)[lod], sway, out=0.25, rows=2)
    ml_eyes(bm, L, B, 0.375, 0.34, 0.021, (0.82, 0.74, 0.36), sway, lod)
    if lod == 0:
        ml_gill(bm, L, B, 0.255, (0.08, 0.16, 0.22), sway, 0.0026, 0.62, 0.042)
        ml_line(bm, L, B, [(0.495 - 0.016 * i, -0.04 - 0.06 * i) for i in range(7)], 0.0028, (0.03, 0.05, 0.07), sway)
    return ml_finish_bm(bm, L, f"Sea_Fish_Lufer_LOD{lod}", mat, smooth_shade=True)


def build_palamut_lod(lod, mat):
    """Bosphorus Atlantic Bonito (Palamut): muscular tuna-like spindle body, oblique dark-navy dorsal stripes, dorsal/ventral finlets & lunate crescent tail."""
    bm = bmesh.new()
    L = (bm.verts.layers.float_color.new('Col'), bm.verts.layers.float.new('sway'))
    sway = lambda p: clamp(0.5 - p.y, 0.0, 1.0)
    rings, sides = (46, 22, 10)[lod], (24, 12, 8)[lod]
    prof = [
        (0.50, 0.006, 0.006, 0.006), (0.46, 0.034, 0.030, 0.028), (0.39, 0.072, 0.064, 0.056),
        (0.28, 0.106, 0.096, 0.080), (0.14, 0.120, 0.110, 0.090), (-0.02, 0.114, 0.104, 0.084),
        (-0.16, 0.086, 0.078, 0.060), (-0.28, 0.048, 0.044, 0.032), (-0.36, 0.022, 0.020, 0.018),
        (-0.40, 0.017, 0.016, 0.014),
    ]
    B = MLBody(prof, rings, sides, e=0.94)
    navy, steel_b, silver, belly = (0.028, 0.075, 0.210), (0.16, 0.30, 0.46), (0.58, 0.66, 0.74), (0.90, 0.92, 0.92)
    def tone(p, u, h):
        c = mix(mix(belly, silver, smooth(-0.55, 0.05, h)), steel_b, smooth(0.08, 0.48, h))
        c = mix(c, navy, smooth(0.45, 0.85, h))
        # Iconic oblique Atlantic Bonito dark-indigo dorsal stripes
        if h > 0.04 and 0.18 < u < 0.86:
            stripe = smooth(0.22, 0.72, math.sin(p.y * 54.0 + h * 11.5))
            c = mix(c, (0.020, 0.045, 0.135), 0.74 * stripe * smooth(0.04, 0.28, h))
        return ml_grain(c, p, u, 0.06)
    B.paint(bm, L, tone, sway)
    f_dk = ml_rays((0.06, 0.10, 0.20), (0.16, 0.22, 0.34), 0.74)
    f_sv = ml_rays((0.24, 0.30, 0.40), (0.44, 0.50, 0.58), 0.78)
    fn_r = (3, 2, 1)[lod]
    # Long sweeping bonito first dorsal + triangular second dorsal + anal + lunate sickle tail
    ml_dorsal(bm, L, B, 0.23, -0.02, lambda s: 0.088 * smooth(-0.04, 0.14, s) * (1.0 - 0.78 * s) + 0.008, 0.50, f_dk, (11, 6, 3)[lod], sway, notch=0.12, rows=fn_r)
    ml_dorsal(bm, L, B, -0.05, -0.15, lambda s: 0.072 * smooth(-0.08, 0.20, s) * (1.0 - 0.75 * s), 0.65, f_dk, (6, 4, 2)[lod], sway, rows=fn_r)
    ml_dorsal(bm, L, B, -0.07, -0.17, lambda s: 0.064 * smooth(-0.08, 0.20, s) * (1.0 - 0.75 * s), 0.65, f_sv, (6, 4, 2)[lod], sway, under=True, rows=fn_r)
    ml_tail(bm, L, B, -0.395, 0.165, 0.78, f_dk, (10, 5, 3)[lod], sway, spread=1.36, long_=0.032, rows=(4, 2, 1)[lod])
    # Sculpted dorsal & ventral tuna/bonito finlets along the caudal peduncle (LOD0)
    if lod == 0:
        for i in range(6):
            yf = -0.175 - i * 0.032
            hf = 0.022 * (1.0 - 0.08 * i)
            ml_dorsal(bm, L, B, yf, yf - 0.018, lambda s, h=hf: h * (1.0 - 0.5 * s), 0.6, f_dk, 2, sway, rows=1)
            ml_dorsal(bm, L, B, yf - 0.008, yf - 0.025, lambda s, h=hf: h * 0.9 * (1.0 - 0.5 * s), 0.6, f_sv, 2, sway, under=True, rows=1)
    if lod < 2:
        ml_pair(bm, L, (0.076, 0.21, -0.018), 0.140, 0.028, 0.26, 1.0, f_dk, (6, 4, 2)[lod], sway, out=0.45, rows=fn_r)
        ml_pair(bm, L, (0.028, 0.19, -0.098), 0.070, 0.020, 0.75, 0.85, f_sv, (4, 3, 2)[lod], sway, out=0.25, rows=2)
    ml_eyes(bm, L, B, 0.372, 0.22, 0.022, (0.86, 0.80, 0.42), sway, lod)
    if lod == 0:
        ml_gill(bm, L, B, 0.240, (0.04, 0.08, 0.18), sway, 0.0028, 0.64, 0.046)
        ml_line(bm, L, B, [(0.494 - 0.015 * i, -0.02 - 0.05 * i) for i in range(6)], 0.0026, (0.02, 0.04, 0.08), sway)
    return ml_finish_bm(bm, L, f"Sea_Fish_Palamut_LOD{lod}", mat, smooth_shade=True)


def build_istavrit_lod(lod, mat):
    """Marmara Horse Mackerel (İstavrit): slender gleaming schooling silver fish, olive-gold dorsal tint, opercular dark spot & deeply forked tail."""
    bm = bmesh.new()
    L = (bm.verts.layers.float_color.new('Col'), bm.verts.layers.float.new('sway'))
    sway = lambda p: clamp(0.5 - p.y, 0.0, 1.0)
    rings, sides = (42, 20, 10)[lod], (20, 12, 8)[lod]
    prof = [
        (0.50, 0.005, 0.005, 0.005), (0.46, 0.024, 0.022, 0.016), (0.39, 0.048, 0.044, 0.030),
        (0.28, 0.072, 0.066, 0.044), (0.14, 0.082, 0.076, 0.049), (-0.04, 0.078, 0.072, 0.046),
        (-0.18, 0.058, 0.054, 0.032), (-0.30, 0.032, 0.030, 0.017), (-0.37, 0.017, 0.016, 0.009),
        (-0.405, 0.014, 0.013, 0.007),
    ]
    B = MLBody(prof, rings, sides, e=0.88)
    olive, gold_g, silver, belly = (0.075, 0.185, 0.165), (0.42, 0.54, 0.44), (0.68, 0.74, 0.77), (0.91, 0.93, 0.92)
    def tone(p, u, h):
        c = mix(mix(belly, silver, smooth(-0.55, -0.05, h)), gold_g, smooth(0.18, 0.48, h))
        c = mix(c, olive, smooth(0.42, 0.80, h))
        # Signature dark opercular spot of Mediterranean Horse Mackerel
        if 0.21 < u < 0.29 and 0.02 < h < 0.42:
            d = math.hypot((u - 0.25) * 18.0, (h - 0.22) * 4.5)
            c = mix((0.03, 0.05, 0.06), c, smooth(0.45, 0.95, d))
        return ml_grain(c, p, u, 0.06)
    B.paint(bm, L, tone, sway)
    f_d = ml_rays((0.18, 0.26, 0.22), (0.40, 0.46, 0.40), 0.78)
    f_t = ml_rays((0.16, 0.24, 0.20), (0.36, 0.42, 0.34), 0.76)
    f_p = ml_rays((0.46, 0.52, 0.50), (0.68, 0.72, 0.70), 0.80)
    fn_r = (3, 2, 1)[lod]
    ml_dorsal(bm, L, B, 0.19, 0.05, lambda s: 0.062 * smooth(-0.05, 0.20, s) * (1.0 - 0.78 * s), 0.52, f_d, (7, 4, 2)[lod], sway, notch=0.15, rows=fn_r)
    ml_dorsal(bm, L, B, 0.02, -0.28, lambda s: 0.044 * smooth(-0.05, 0.12, s) * (1.0 - 0.65 * s) + 0.008, 0.55, f_d, (13, 6, 3)[lod], sway, rows=fn_r)
    ml_dorsal(bm, L, B, -0.02, -0.28, lambda s: 0.040 * smooth(-0.05, 0.15, s) * (1.0 - 0.65 * s) + 0.007, 0.55, f_p, (11, 5, 3)[lod], sway, under=True, rows=fn_r)
    ml_tail(bm, L, B, -0.40, 0.135, 0.72, f_t, (9, 5, 3)[lod], sway, spread=1.18, long_=0.022, rows=(4, 2, 1)[lod])
    if lod < 2:
        ml_pair(bm, L, (0.042, 0.21, -0.015), 0.145, 0.024, 0.22, 1.0, f_p, (6, 4, 2)[lod], sway, out=0.40, rows=fn_r)
        ml_pair(bm, L, (0.018, 0.17, -0.068), 0.062, 0.018, 0.76, 0.85, f_p, (4, 3, 2)[lod], sway, out=0.22, rows=2)
    ml_eyes(bm, L, B, 0.378, 0.24, 0.023, (0.86, 0.86, 0.68), sway, lod)
    if lod == 0:
        ml_gill(bm, L, B, 0.260, (0.10, 0.18, 0.16), sway, 0.0022, 0.66, 0.036)
        ml_line(bm, L, B, [(0.495 - 0.014 * i, -0.03 - 0.05 * i) for i in range(6)], 0.0022, (0.05, 0.08, 0.08), sway)
        # Signature lateral scute ridge along posterior flank
        ml_line(bm, L, B, [(0.04 - 0.042 * i, 0.02) for i in range(10)], 0.0024, (0.48, 0.56, 0.52), sway, out=1.018)
    return ml_finish_bm(bm, L, f"Sea_Fish_Istavrit_LOD{lod}", mat, smooth_shade=True)


def build_kalkan_lod(lod, mat):
    """Black Sea & Bosphorus Turbot (Kalkan): MarineLife-grade wide sculpted flatfish with rayed circumferential fin fringe, bony dorsal tubercles & twin dorsal eyes."""
    bm = bmesh.new()
    L = (bm.verts.layers.float_color.new('Col'), bm.verts.layers.float.new('sway'))
    edge = lambda a: (
        0.295 * math.copysign(abs(math.cos(a)) ** 1.10, math.cos(a)),
        0.06 + (0.37 if math.sin(a) > 0 else 0.35) * math.copysign(abs(math.sin(a)) ** 1.10, math.sin(a))
    )
    sand, dark, pale = (0.32, 0.23, 0.13), (0.090, 0.062, 0.038), (0.64, 0.53, 0.35)
    sway = lambda p: clamp(0.18 + 0.80 * max(0.0, 0.5 - p.y) * 0.8, 0.0, 1.0)
    def tone(p, n):
        if n.z < -0.1 and p.z < 0.024:
            return (0.82, 0.78, 0.72)
        k = noise.voronoi(Vector((p.x * 11.0, p.y * 11.0, 2.0)))[0][0]
        c = mix(dark, sand, smooth(0.12, 0.42, k + ml_nz(p, 24.0) * 0.2))
        c = mix(c, pale, 0.72 * smooth(0.32, 0.58, ml_nz(p, 17.0, 5.0)))
        return ml_grain(c, p, p.x + 0.5, 0.09)

    # Sculpted domed flatfish disc body
    d_rings, d_sides = (10, 6, 4)[lod], (44, 24, 12)[lod]
    def make_disc():
        for top in (1, -1):
            g = []
            for i in range(d_rings + 1):
                q = i / d_rings
                row = []
                for j in range(d_sides):
                    a = TAU * j / d_sides
                    e = edge(a)
                    th = 0.044 * (1.0 - q ** 2.4) + 0.003
                    row.append(bm.verts.new((e[0] * q, e[1] * q + 0.03 * (1.0 - q), 0.026 + (th if top > 0 else -th * 0.45))))
                    if i == 0:
                        row = row * d_sides
                        break
                g.append(row)
            for i in range(d_rings):
                for j in range(d_sides):
                    f = [g[i][j], g[i + 1][j], g[i + 1][(j + 1) % d_sides], g[i][(j + 1) % d_sides]]
                    f = f[:3] if i == 0 else f
                    bm.faces.new(f if top > 0 else f[::-1])
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0004)

    ml_add(bm, L, make_disc, tone, sway)

    # Rayed continuous dorsal/anal fin fringe around both sides + fan tail
    f_col = lambda s, t, r: tuple(v * (1.10 if r else 0.72) * (1.45 if (int(s * 26) % 3 == 0 and t > 0.5) else 1.0) for v in mix(sand, pale, 0.32 * t))
    n_fr = (44, 20, 8)[lod]
    fr_rows = (3, 2, 1)[lod]
    for s in (-1, 1):
        root = [edge(math.pi / 2.0 - s * (0.42 + 2.30 * i / n_fr)) for i in range(n_fr + 1)]
        r_pts = [(x * 0.92, 0.06 + (y - 0.06) * 0.95, 0.028) for x, y in root]
        t_pts = [(x + s * 0.086 * (math.sin(math.pi * min(1.0, i / n_fr * 0.9 + 0.08)) ** 0.7), y - 0.028, 0.020) for i, (x, y) in enumerate(root)]
        ml_sheet(bm, L, r_pts, t_pts, f_col, fr_rows, sway, notch=0.12)
    # Caudal peduncle + sculpted fan tail
    ml_add(bm, L, lambda: ml_ell(bm, (0.0, -0.295, 0.026), (0.052, 0.076, 0.016), (12, 8, 6)[lod], (7, 5, 4)[lod]), tone, sway)
    n_tl = (16, 8, 4)[lod]
    t_root = [(0.045 * (2.0 * i / n_tl - 1.0), -0.350, 0.026) for i in range(n_tl + 1)]
    t_tip = [(x * 2.55, -0.485 + 0.032 * (x / 0.045) ** 2, 0.022) for x, _, _ in t_root]
    ml_sheet(bm, L, t_root, t_tip, f_col, (3, 2, 1)[lod], sway, notch=0.05)

    # Iconic Kalkan bony dorsal tubercles ("kalkan düğmeleri") & raised periscopic twin eyes
    if lod == 0:
        for i in range(34):
            a = i * 2.399
            q = 0.20 + 0.68 * math.sqrt((i + 0.5) / 34.0)
            e = edge(a)
            c = Vector((e[0] * q, e[1] * q + 0.03 * (1.0 - q), 0.026 + 0.044 * (1.0 - q ** 2.4)))
            r = 0.0068 + 0.005 * ((i * 0.37) % 1.0)
            ml_add(bm, L, lambda c=c, r=r: ml_pipe(bm, [c - Vector((0, 0, 0.003)), c + Vector((0, 0, r * 0.9))], lambda t, r=r: r * (1.0 - t) + 0.0008, 5), lambda p, n: mix(pale, dark, 0.35), sway)
    if lod < 2:
        es, er = (10, 7) if lod == 0 else (6, 4)
        for ex, ey in ((0.052, 0.325), (-0.030, 0.338)):
            c = Vector((ex, ey, 0.053))
            ml_add(bm, L, lambda c=c: ml_ell(bm, c, (0.022, 0.025, 0.017), es, er), lambda p, n: mix(sand, dark, 0.40), sway)
            ml_add(bm, L, lambda c=c: ml_ell(bm, c + Vector((0, 0.004, 0.009)), (0.014, 0.0155, 0.010), es, er), lambda p, n: (0.62, 0.48, 0.16), sway)
            ml_add(bm, L, lambda c=c: ml_ell(bm, c + Vector((0, 0.006, 0.016)), (0.0072, 0.0086, 0.005), 8, 5), lambda p, n: (0.006, 0.006, 0.008), sway)
    if lod == 0:
        ml_add(bm, L, lambda: ml_pipe(bm, ml_curve([(0.035, 0.420, 0.030), (0.058, 0.398, 0.041), (0.068, 0.366, 0.045)], 7), lambda t: 0.0048 * (1.0 - t) + 0.0015, 5), lambda p, n: (0.05, 0.03, 0.02), sway)
    return ml_finish_bm(bm, L, f"Sea_Fish_Kalkan_LOD{lod}", mat, smooth_shade=True)


def build_fish_lod(name, lod, mat):
    if name == "Sea_Fish_Lufer":    return build_lufer_lod(lod, mat)
    if name == "Sea_Fish_Palamut":  return build_palamut_lod(lod, mat)
    if name == "Sea_Fish_Istavrit": return build_istavrit_lod(lod, mat)
    if name == "Sea_Fish_Kalkan":   return build_kalkan_lod(lod, mat)
    raise ValueError(f"Unknown fish species: {name}")


# =============================================================================
# 5..6: BENTHIC FAUNA (MarineLife-Grade Sea_Crab_Marmara & Sea_Starfish_Red)
# =============================================================================
def build_crab_lod(lod, mat):
    """Marmara Rock Crab (MarineLife-grade): grooved hexagonal carapace with serrated anterolateral teeth,
    stalked eyes, antennae, heavy asymmetric serrated crusher/cutter claws & 8 multi-jointed walking legs."""
    bm = bmesh.new()
    L = (bm.verts.layers.float_color.new('Col'), bm.verts.layers.float.new('sway'))
    sway = lambda p: clamp(max(0.0, math.hypot(p.x, p.y) - 0.14) * 1.45, 0.0, 0.55)

    shell_dk = (0.34, 0.10, 0.06)
    shell_md = (0.58, 0.22, 0.11)
    shell_hi = (0.76, 0.42, 0.20)
    cream    = (0.82, 0.72, 0.56)
    tip_dk   = (0.08, 0.05, 0.04)

    def coat(p, n):
        k = noise.noise(p * 24.0) * 0.5 + 0.5
        m = noise.noise(p * 10.0 + Vector((2.0, 1.0, 0.0))) * 0.5 + 0.5
        c = mix(shell_dk, shell_md, smooth(0.22, 0.75, m))
        c = mix(c, shell_hi, 0.65 * smooth(0.58, 0.85, k) * smooth(0.0, 0.8, n.z))
        # Warm cream-sand underside apron
        return mix(cream, c, smooth(-0.15, 0.35, n.z) * smooth(0.015, 0.060, p.z))

    # Sculpted hexagonal-oval rock-crab carapace with anatomical cardiac/branchial lobes
    seg_c, rng_c = (28, 16, 10)[lod], (14, 9, 6)[lod]
    def cara_warp(d, q):
        # Wider front shoulders, tapered rear apron, subtle H-shaped carapace sulcus grooves
        shoulder = 1.0 + 0.16 * smooth(-0.1, 0.6, d.y) - 0.18 * smooth(-0.2, -0.9, d.y)
        ridge = 0.008 * math.cos(d.x * 5.2) * smooth(0.1, 0.9, d.z)
        groove = -0.007 * math.exp(-((d.y - 0.08) * 6.0) ** 2) * smooth(0.2, 0.9, d.z)
        return Vector((q.x * shoulder, q.y, q.z * (1.0 if d.z > 0 else 0.68) + ridge + groove))
    ml_add(bm, L, lambda: ml_ell(bm, (0.0, -0.01, 0.068), (0.195, 0.152, 0.070), seg_c, rng_c, cara_warp), coat, lambda p: 0.0)

    # Serrated anterolateral carapace rim teeth + frontal rostrum spines (LOD0 & LOD1)
    if lod < 2:
        for s in (-1, 1):
            for i in range(4 if lod == 0 else 2):
                a = 0.28 + i * 0.26
                px, py = s * (0.175 * math.sin(a) + 0.04), 0.125 * math.cos(a) + 0.01
                ml_add(bm, L, lambda px=px, py=py, s=s: ml_pipe(bm, [(px, py, 0.072), (px + s * 0.022, py + 0.018, 0.075)], lambda t: 0.011 * (1.0 - t) + 0.0015, 5), lambda p, n: mix(shell_hi, cream, 0.35), lambda p: 0.0)

    # Stalked glossy eyes + delicate front antennae
    if lod < 2:
        for s in (-1, 1):
            ml_add(bm, L, lambda s=s: ml_pipe(bm, [(s * 0.046, 0.128, 0.084), (s * 0.056, 0.162, 0.114)], lambda t: 0.0085 * (1.0 - 0.2 * t), 7 if lod == 0 else 5), coat, lambda p: 0.0)
            ml_add(bm, L, lambda s=s: ml_ell(bm, (s * 0.058, 0.168, 0.120), (0.012, 0.013, 0.012), 10 if lod == 0 else 6, 6 if lod == 0 else 4), lambda p, n: (0.010, 0.012, 0.016), lambda p: 0.0)
            if lod == 0:
                ml_add(bm, L, lambda s=s: ml_pipe(bm, ml_curve([(s * 0.022, 0.142, 0.078), (s * 0.055, 0.195, 0.088), (s * 0.105, 0.228, 0.082)], 8), lambda t: 0.0038 * (1.0 - t) + 0.0008, 4), lambda p, n: shell_hi, sway)

    # Heavy asymmetric articulated chelipeds (right crusher claw slightly larger than left cutter)
    c_segs = (10, 6, 5)[lod]
    for s in (-1, 1):
        big = 1.06 if s > 0 else 0.90
        arm_pts = ml_curve([(s * 0.135, 0.085, 0.056), (s * 0.225, 0.140, 0.052), (s * 0.255, 0.215, 0.058), (s * 0.205, 0.275, 0.062)], (10, 6, 4)[lod])
        ml_add(bm, L, lambda pts=arm_pts, big=big: ml_pipe(bm, pts, lambda t, b=big: (0.024 + 0.012 * math.sin(math.pi * min(1.0, t * 1.1))) * b, c_segs), coat, sway)
        # Sculpted swollen manus (claw palm) + curved serrated fixed & movable pincer fingers with dark tips
        palm = Vector((s * 0.185, 0.295, 0.060))
        def palm_warp(d, q, s=s, big=big):
            taper = smooth(-1.0, -0.25, d.y) * (1.0 - 0.55 * smooth(0.15, 1.0, d.y))
            return Vector((q.x * big * (0.65 + 0.35 * taper) - s * 0.012 * d.y, q.y * big, q.z * big))
        ml_add(bm, L, lambda palm=palm, s=s, big=big: ml_ell(bm, palm, (0.044, 0.066, 0.036), (14, 8, 6)[lod], (10, 6, 4)[lod], lambda d, q: palm_warp(d, q, s, big)), coat, sway)
        # Fixed outer finger & articulated inner dactyl pincer
        f_out = ml_curve([palm + Vector((s * 0.012, 0.032, -0.008)), palm + Vector((s * 0.004, 0.072, -0.012)), palm + Vector((-s * 0.042, 0.095, -0.008))], (7, 4, 3)[lod])
        f_in  = ml_curve([palm + Vector((-s * 0.024, 0.028, 0.014)), palm + Vector((-s * 0.056, 0.062, 0.016)), palm + Vector((-s * 0.052, 0.092, 0.004))], (7, 4, 3)[lod])
        pincer_col = lambda p, n, palm=palm: mix(shell_hi, tip_dk, smooth(0.055, 0.095, (p - palm).length))
        ml_add(bm, L, lambda pts=f_out, big=big: ml_pipe(bm, pts, lambda t, b=big: (0.020 * (1.0 - t * 0.78) + 0.003) * b, (8, 5, 4)[lod]), pincer_col, sway)
        ml_add(bm, L, lambda pts=f_in, big=big: ml_pipe(bm, pts, lambda t, b=big: (0.018 * (1.0 - t * 0.78) + 0.003) * b, (8, 5, 4)[lod]), pincer_col, sway)
        if lod == 0:
            # Small ivory crusher teeth inside the pincer gap
            for q in range(3):
                tp = palm + Vector((-s * (0.012 + q * 0.010), 0.052 + q * 0.012, 0.002))
                ml_add(bm, L, lambda tp=tp: ml_ell(bm, tp, (0.005, 0.006, 0.005), 6, 4), lambda p, n: cream, sway)

    # 4 pairs of sculpted, jointed, arched walking legs (all 4 pairs on LOD0/1, 3 on LOD2)
    n_legs = (4, 4, 3)[lod]
    l_segs = (8, 5, 4)[lod]
    l_steps = (12, 7, 4)[lod]
    for s in (-1, 1):
        for i in range(n_legs):
            t = i / max(1, n_legs - 1)
            y0 = 0.055 - t * 0.165
            k = 1.0 - 0.12 * abs(t - 0.35)
            # Swept arch: coxa -> high merus knee -> carpus -> curved dactyl claw touching seabed (z=0.002)
            lpts = ml_curve([
                (s * 0.155, y0, 0.052),
                (s * 0.255 * k, y0 + 0.018 - 0.032 * t, 0.095),
                (s * 0.325 * k, y0 - 0.018 - 0.058 * t, 0.058),
                (s * 0.365 * k, y0 - 0.045 - 0.082 * t, 0.003),
            ], l_steps)
            rad_fn = lambda u: 0.019 * (1.0 - u * 0.78) + 0.0038 * (abs(u - 0.34) < 0.07) + 0.0028 * (abs(u - 0.66) < 0.07) + 0.002
            leg_col = lambda p, n: mix(mix(shell_md, shell_hi, smooth(-0.2, 0.5, noise.noise(p * 26.0))), tip_dk, smooth(0.032, 0.005, p.z))
            ml_add(bm, L, lambda pts=lpts: ml_pipe(bm, pts, rad_fn, l_segs), leg_col, sway)

    return ml_finish_bm(bm, L, f"Sea_Crab_Marmara_LOD{lod}", mat, smooth_shade=True)


def build_starfish_lod(lod, mat):
    bm = bmesh.new()
    # Central disc
    bmesh.ops.create_icosphere(bm, subdivisions=(2, 1, 0)[lod], radius=0.06,
                               matrix=Matrix.Translation((0, 0, 0.026)) @ Matrix.Diagonal((1.1, 1.1, 0.5, 1.0)))
    segs = (6, 5, 4)[lod]
    steps = (6, 4, 3)[lod]
    for i in range(5):
        a = TAU * i / 5.0
        ca, sa = math.cos(a), math.sin(a)
        pts = []
        rads = []
        for s in range(steps + 1):
            t = s / steps
            r = 0.035 + t * 0.16
            bend = math.sin(t * math.pi + i) * 0.012
            z = 0.028 * (1.0 - 0.55 * t) + 0.005 * math.sin(t * math.pi)
            pts.append((ca * r - sa * bend, sa * r + ca * bend, z))
            rads.append(0.032 * (1.0 - 0.78 * t) + 0.004)
        add_tube(bm, pts, rads, segs)

    def color_fn(co, nn):
        r = math.hypot(co.x, co.y)
        nv = noise.noise(co * 36.0)
        c = mix((0.78, 0.22, 0.14), (0.92, 0.42, 0.18), smooth(0.04, 0.18, r))
        if nv > 0.25: c = mix(c, (0.96, 0.78, 0.52), 0.35)
        return c

    return paint_and_finish_bm(bm, f"Sea_Starfish_Red_LOD{lod}", color_fn, lambda co, nn: (0.0, 0.0), mat, smooth_shade=True)


# =============================================================================
# 7..10: BOSPHORUS REEF ROCK, POSIDONIA KELP, SUNKEN TAKA BOAT, AMPHORA CLUSTER
# =============================================================================
def build_reef_rock_lod(lod, mat):
    """Living Bosphorus volcanic basalt reef formation (~4.5 x 3.4 x 2.1 m): crisp fractured basalt rock
    ledges, exposed stepped hexagonal basalt columns, sunlit warm mineral shelves, localized Marmara
    algae tufts, Mediterranean mussel beds, terracotta tube sponges & branching crimson sea-fan coral."""
    bm = bmesh.new()
    L = (bm.verts.layers.float_color.new('Col'), bm.verts.layers.float.new('sway'))
    still = lambda p: 0.0

    def rock_color(co, nn):
        n1 = noise.noise(co * 1.25)
        n2 = noise.noise(co * 3.6 + Vector((2.3, 0.7, 1.4)))
        n3 = noise.noise(co * 6.8 + Vector((1.1, 4.2, 0.5)))
        # Crisp volcanic slate basalt -> warm sunlit Mediterranean limestone/sandstone ledges
        strata = 0.5 + 0.5 * math.sin(co.z * 7.5 + n1 * 2.0)
        basalt_dk = (0.28, 0.32, 0.37)
        basalt_md = (0.48, 0.50, 0.48)
        sand_top  = (0.68, 0.63, 0.52)
        c = mix(basalt_dk, basalt_md, smooth(-0.35, 0.42, n1))
        # Sunlit mineral silt & coralline limestone dusting on horizontal ledges
        c = mix(c, sand_top, (0.58 * smooth(0.45, 0.90, nn.z) + 0.28 * strata) * smooth(-0.2, 0.5, n2))
        # Localized emerald-olive Marmara algae patches (not blanketing the entire rock!)
        algae = smooth(0.55, 0.92, nn.z) * smooth(0.10, 0.52, noise.noise(co * 2.4 + Vector((4.0, 1.5, 2.0))))
        c = mix(c, (0.22, 0.46, 0.22), algae * 0.75)
        # Pale barnacle / calcareous encrustation flecks along ridges
        barnacle = smooth(0.35, 0.72, n3) * smooth(0.20, 0.80, co.z)
        c = mix(c, (0.76, 0.73, 0.64), barnacle * 0.35)
        # Dark blue-violet mussel beds on vertical shaded flanks
        mussel = smooth(0.30, 0.68, noise.noise(co * 4.2)) * (1.0 - abs(nn.z)) * smooth(0.05, 0.85, co.z)
        c = mix(c, (0.16, 0.20, 0.28), mussel * 0.52)
        # Gentle seabed contact darkening
        ao = clamp(0.74 + 0.30 * smooth(-0.10, 0.90, co.z), 0.68, 1.06)
        return tuple(clamp(v * ao, 0.06, 0.96) for v in c)

    # 1. Fractured stratified basalt reef core (crisp ridged multifractal + stepped cleavage ledges)
    sub_main = (3, 2, 1)[lod]
    lobes = [
        ((0.00,  0.00, 0.72), (1.58, 1.28, 0.96), 1.0, sub_main),
        ((1.22, -0.45, 0.46), (1.02, 0.84, 0.64), 2.7, sub_main),
        ((-1.18, 0.48, 0.44), (0.98, 0.82, 0.60), 4.3, sub_main),
        ((-0.38, -0.88, 0.36), (0.86, 0.76, 0.48), 6.9, max(1, sub_main - 1)),
    ]
    if lod == 2:
        lobes = lobes[:3]
    for center, scale, seed, sub in lobes:
        def make_lobe(center=center, scale=scale, seed=seed, sub=sub):
            ret = bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
            for v in ret["verts"]:
                p = v.co
                # Sharp ridged rock planes + stepped basalt strata ledges (reads as stone, not blobby cushion!)
                n1 = noise.noise(p * 1.65 + Vector((seed, seed * 0.7, 0.0)))
                ridge = 1.0 - abs(noise.noise(p * 2.8 + Vector((0.0, seed, seed * 1.3))))
                step_z = round(p.z * 4.5) / 4.5
                pz = p.z * 0.74 + step_z * 0.26
                disp = 0.92 + 0.22 * n1 + 0.16 * (ridge - 0.5)
                v.co = Vector((
                    center[0] + p.x * scale[0] * disp,
                    center[1] + p.y * scale[1] * disp,
                    max(-0.22, center[2] + pz * scale[2] * disp)
                ))
        ml_add(bm, L, make_lobe, rock_color, still)

    # 2. Iconic exposed Bosphorus hexagonal basalt columns stepping around the reef crest & flanks
    if lod < 2:
        cols = [
            # (cx, cy, radius, height, tilt_x, tilt_y, sides)
            (-0.35,  0.18, 0.46, 1.88,  0.04, -0.03, 6),
            ( 0.26,  0.34, 0.42, 1.62,  0.08,  0.05, 6),
            (-0.88, -0.22, 0.40, 1.34, -0.09, -0.04, 6),
            ( 1.48,  0.36, 0.44, 1.12,  0.14,  0.06, 6),
            ( 1.72, -0.22, 0.36, 0.84,  0.16, -0.08, 6),
            (-1.58,  0.12, 0.40, 0.96, -0.15,  0.05, 6),
            ( 0.42, -1.16, 0.42, 0.88,  0.05, -0.12, 6),
            (-0.96, -0.92, 0.34, 0.74, -0.10, -0.10, 6),
        ]
        if lod == 1:
            cols = cols[:5]
        for cx, cy, rad, ch, tx, ty, ns in cols:
            def make_col(cx=cx, cy=cy, rad=rad, ch=ch, tx=tx, ty=ty, ns=ns):
                rings = []
                ang0 = (cx * 1.7 + cy * 2.3)
                for rz, rr in [(-0.22, rad * 1.14), (ch * 0.48, rad * 1.00), (ch * 0.94, rad * 0.92), (ch, rad * 0.76)]:
                    rings.append([(cx + tx * rz + rr * math.cos(TAU * j / ns + ang0),
                                   cy + ty * rz + rr * math.sin(TAU * j / ns + ang0), rz) for j in range(ns)])
                add_loft(bm, rings, cap_start=True, cap_end=True)
            ml_add(bm, L, make_col, rock_color, still)

    # Split sharp geological rock edges (>32 deg) BEFORE adding soft organic sponges so rock has crisp faceted stone planes!
    bm.normal_update()
    sharp_edges = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(32.0)]
    if sharp_edges:
        bmesh.ops.split_edges(bm, edges=sharp_edges)

    # 3. Living Mediterranean reef flora & fauna (tall terracotta/gold tube sponges, crimson sea-fan coral, mussel beds)
    if lod < 2:
        sponges = [
            ((0.28, 0.32, 1.56), (0.86, 0.36, 0.20), (0.98, 0.70, 0.34)),
            ((-0.92, -0.20, 1.28), (0.80, 0.50, 0.18), (0.96, 0.78, 0.38)),
            ((1.44, 0.34, 1.06), (0.76, 0.24, 0.30), (0.94, 0.52, 0.46)),
        ]
        s_segs = 8 if lod == 0 else 5
        for si, (base_pos, c_lo, c_hi) in enumerate(sponges):
            if lod == 1 and si == 2:
                continue
            for ti, (ox, oy, th, tr, lean) in enumerate([(0.0, 0.0, 0.56, 0.088, 0.07), (0.14, -0.07, 0.44, 0.072, 0.12), (-0.11, 0.09, 0.36, 0.062, -0.09)]):
                if lod == 1 and ti == 2:
                    continue
                bx, by, bz = base_pos[0] + ox, base_pos[1] + oy, base_pos[2]
                pts = [(bx, by, bz - 0.08), (bx + lean * 0.4, by + lean * 0.2, bz + th * 0.52), (bx + lean, by + lean * 0.5, bz + th)]
                ml_add(bm, L, lambda pts=pts, tr=tr: ml_pipe(bm, pts, lambda t, r=tr: r * (0.70 + 0.42 * math.sin(t * math.pi * 0.78)), s_segs),
                       lambda p, n, bz=bz, th=th, c_lo=c_lo, c_hi=c_hi: mix(c_lo, c_hi, smooth(bz, bz + th, p.z)),
                       lambda p, bz=bz, th=th: 0.04 * smooth(bz, bz + th, p.z))

    if lod == 0:
        # Branching Mediterranean coral antlers on the top basalt column (-0.35, 0.18, 1.84)
        for bi in range(5):
            a = TAU * bi / 5.0 + 0.3
            dx, dy = math.cos(a), math.sin(a)
            p0 = Vector((-0.35, 0.18, 1.80))
            p1 = p0 + Vector((dx * 0.16, dy * 0.16, 0.24))
            p2 = p1 + Vector((dx * 0.18, dy * 0.18, 0.26))
            p3 = p1 + Vector((-dy * 0.14 + dx * 0.08, dx * 0.14 + dy * 0.08, 0.20))
            c_col = lambda p, n: mix((0.72, 0.20, 0.24), (0.96, 0.56, 0.44), smooth(1.80, 2.30, p.z))
            c_sway = lambda p: 0.05 * smooth(1.80, 2.30, p.z)
            ml_add(bm, L, lambda p0=p0, p1=p1, p2=p2: ml_pipe(bm, [p0, p1, p2], lambda t: 0.038 * (1.0 - 0.65 * t), 6), c_col, c_sway)
            ml_add(bm, L, lambda p1=p1, p3=p3: ml_pipe(bm, [p1, p3], lambda t: 0.026 * (1.0 - 0.62 * t), 5), c_col, c_sway)
        # Sculpted dark Mediterranean mussel clusters clinging to lower rock ledges
        for mx, my, mz in ((1.02, -0.82, 0.48), (-0.72, -0.86, 0.54), (0.58, -1.08, 0.84)):
            for j in range(6):
                a = TAU * j / 6.0
                ml_add(bm, L, lambda mx=mx, my=my, mz=mz, a=a: ml_ell(bm, (mx + 0.11 * math.cos(a), my + 0.11 * math.sin(a), mz + 0.04 * (j % 2)), (0.052, 0.088, 0.040), 6, 4),
                       lambda p, n: mix((0.12, 0.16, 0.26), (0.28, 0.32, 0.44), smooth(0.0, 0.8, n.z)), still)

    return ml_finish_bm(bm, L, f"Sea_ReefRock_Basalt_LOD{lod}", mat, smooth_shade=True)


def build_kelp_lod(lod, mat):
    bm = bmesh.new()
    rng = random.Random(1453)
    n_blades = (18, 9, 4)[lod]
    segs_h = (5, 3, 2)[lod]
    for b in range(n_blades):
        ang = TAU * b / n_blades + rng.uniform(-0.22, 0.22)
        rad = rng.uniform(0.08, 0.68)
        bx, by = math.cos(ang) * rad, math.sin(ang) * rad
        h = rng.uniform(0.95, 1.85)
        w0 = rng.uniform(0.055, 0.095)
        lean_ang = ang + rng.uniform(-0.6, 0.6)
        side = Vector((-math.sin(lean_ang), math.cos(lean_ang), 0.0))
        fwd = Vector((math.cos(lean_ang), math.sin(lean_ang), 0.0))
        prev = None
        for s in range(segs_h + 1):
            t = s / segs_h
            curv = math.sin(t * math.pi * 0.85) * 0.24 + t * t * 0.18
            w = w0 * (1.0 - 0.78 * (t ** 1.4))
            cpos = Vector((bx, by, t * h)) + fwd * curv + side * (math.sin(t * 4.0 + b) * 0.04)
            vL = bm.verts.new(cpos - side * w)
            vR = bm.verts.new(cpos + side * w)
            if prev is not None:
                bm.faces.new((prev[0], prev[1], vR, vL))
            prev = (vL, vR)

    def color_fn(co, nn):
        t = clamp(co.z / 1.75, 0.0, 1.0)
        nv = noise.noise(co * 2.5)
        return mix((0.14, 0.26, 0.11), mix((0.30, 0.48, 0.18), (0.44, 0.50, 0.20), smooth(-0.2, 0.4, nv)), t)

    def uv_fn(co, nn):
        t = clamp(co.z / 1.75, 0.0, 1.0)
        # uv.x = DiveScenery sway amplitude, uv.y = per-blade phase
        return (0.16 * (t * t), (co.x * 1.7 + co.y * 1.3))

    return paint_and_finish_bm(bm, f"Sea_Kelp_Posidonia_LOD{lod}", color_fn, uv_fn, mat, smooth_shade=True)


def build_sunken_taka_lod(lod, mat):
    """8.4 m sunken wooden Bosphorus Taka fishing boat resting canted on the seabed with broken gunwale, ribs & wheelhouse."""
    bm = bmesh.new()
    rng = random.Random(1923)
    L = 8.4
    stations = (16, 9, 5)[lod]
    girth_steps = (7, 5, 3)[lod]

    def hull_pt(s, g, inset=0.0):
        # s in [-1..1] stern..bow, g in [0..1] keel..gunwale
        beam = 1.62 * (clamp(1.0 - abs(s + 0.05) ** 2.3, 0.0, 1.0) ** 0.58)
        sheer = 1.28 + 0.52 * (s * s) + (0.28 if s > 0 else 0.08) * (s * s)
        a = g * math.pi * 0.5
        x = max(0.0, (math.sin(a) ** 0.72) * beam - inset)
        z = (1.0 - math.cos(a)) * sheer + inset * 0.35
        y = s * (L * 0.5)
        return (x, y, z)

    # Outer & inner hull planking with a dramatic starboard hull breach amidships!
    for side in (-1.0, 1.0):
        for i in range(stations):
            s0 = -1.0 + 2.0 * i / stations
            s1 = -1.0 + 2.0 * (i + 1) / stations
            for j in range(girth_steps):
                # Starboard midships breach (iconic dive-through / inspection opening)
                if side > 0 and 0.35 * stations <= i <= 0.62 * stations and j >= girth_steps - 2:
                    continue
                g0 = j / girth_steps
                g1 = (j + 1) / girth_steps
                p00 = hull_pt(s0, g0); p10 = hull_pt(s1, g0)
                p11 = hull_pt(s1, g1); p01 = hull_pt(s0, g1)
                q = [(p[0] * side, p[1], p[2]) for p in (p00, p10, p11, p01)]
                verts = [bm.verts.new(v) for v in (q if side > 0 else q[::-1])]
                bm.faces.new(verts)
                if lod < 2:
                    # Inner plank thickness so wreck is solid from inside too
                    q2 = [(hull_pt(s, g, 0.09)[0] * side, hull_pt(s, g, 0.09)[1], hull_pt(s, g, 0.09)[2]) for s, g in ((s0, g0), (s1, g0), (s1, g1), (s0, g1))]
                    verts2 = [bm.verts.new(v) for v in (q2[::-1] if side > 0 else q2)]
                    bm.faces.new(verts2)

    # Keel timber & proud curved Taka stempost
    add_tube(bm, [(0, -L * 0.48, 0.05), (0, 0, 0.02), (0, L * 0.45, 0.16), (0, L * 0.51, 1.35), (0, L * 0.53, 2.25)],
             [0.12, 0.13, 0.12, 0.10, 0.07], (6, 4, 4)[lod])

    # Internal wooden hull ribs (exposed cleanly at the breach!)
    n_ribs = (9, 5, 0)[lod]
    for i in range(1, n_ribs + 1):
        s = -0.82 + 1.64 * i / (n_ribs + 1)
        for side in (-1.0, 1.0):
            pts = []
            for k in range(5):
                g = k / 4.0
                px, py, pz = hull_pt(s, g, 0.11)
                pts.append((px * side, py, pz + 0.03))
            add_tube(bm, pts, 0.055, 4)

    # Aft deck planks + ruined timber wheelhouse frame
    def add_box(center, size):
        bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation(center) @ Matrix.Diagonal((*size, 1.0)))

    add_box((0.0, -2.55, 1.22), (2.45, 2.55, 0.12))  # aft deck
    add_box((0.0, 2.65, 1.48), (1.95, 2.10, 0.12))   # fore deck
    # Collapsed wheelhouse posts & canted roof slab
    for sx in (-0.82, 0.82):
        for sy in (-3.05, -1.55):
            add_tube(bm, [(sx, sy, 1.25), (sx * 0.94, sy, 2.68)], 0.065, 4)
    add_box((0.0, -2.30, 2.72), (1.92, 1.80, 0.10))
    # Broken mast lying across gunwale onto sand
    add_tube(bm, [(0.0, 0.65, 0.25), (0.35, 1.05, 2.15), (1.85, 1.95, 1.65)], [0.09, 0.07, 0.045], (6, 4, 4)[lod])
    # Rudder blade at stern
    if lod < 2:
        add_box((0.0, -L * 0.50, 0.65), (0.09, 0.58, 0.95))

    # Tilt the Taka organically (18 deg list, 5 deg bow pitch, sunk slightly into seabed sand)
    rot_m = Matrix.Translation((0, 0, -0.22)) @ Matrix.Rotation(math.radians(17.0), 4, 'Y') @ Matrix.Rotation(math.radians(-4.5), 4, 'X')
    bmesh.ops.transform(bm, matrix=rot_m, verts=bm.verts)

    def color_fn(co, nn):
        nv = noise.noise(co * 1.1)
        wood_aged = mix((0.36, 0.25, 0.16), (0.50, 0.36, 0.22), smooth(-0.3, 0.4, nv))
        # Faded Bosphorus turquoise/blue paint band near gunwale
        paint_band = smooth(0.85, 1.25, co.z) * smooth(1.85, 1.45, co.z) * smooth(-0.1, 0.35, noise.noise(co * 2.2))
        c = mix(wood_aged, (0.20, 0.44, 0.50), paint_band * 0.65)
        # Green marine algae & barnacle encrustation on upward surfaces
        algae = smooth(0.35, 0.80, nn.z) * smooth(-0.15, 0.30, noise.noise(co * 2.8 + Vector((3, 5, 1))))
        c = mix(c, (0.24, 0.34, 0.19), algae * 0.68)
        return tuple(v * clamp(0.65 + 0.38 * smooth(-0.2, 1.2, co.z), 0.52, 1.05) for v in c)

    return paint_and_finish_bm(bm, f"Sea_SunkenBoat_Taka_LOD{lod}", color_fn, lambda co, nn: (0.0, 0.0), mat, smooth_shade=False)


def build_amphora_cluster_lod(lod, mat):
    """Cluster of 3 authentic Marmara/Byzantine two-handled terracotta amphorae nestled in sand."""
    bm = bmesh.new()
    segs = (12, 8, 6)[lod]
    placements = [
        ((0.0, 0.0, 0.42), (16, 12, 20), 1.05),
        ((0.52, -0.28, 0.24), (78, -20, 48), 0.92),
        ((-0.44, 0.30, 0.22), (84, 15, -130), 0.88),
    ]
    if lod == 2: placements = placements[:2]

    prof = [
        (0.015, -0.44), (0.055, -0.36), (0.145, -0.14), (0.175, 0.06),
        (0.135, 0.22), (0.060, 0.31), (0.052, 0.44), (0.078, 0.48), (0.042, 0.46)
    ]
    for pos, rot_deg, sc in placements:
        m = Matrix.Translation(pos) @ Matrix.Rotation(math.radians(rot_deg[2]), 4, 'Z') @ Matrix.Rotation(math.radians(rot_deg[0]), 4, 'X') @ Matrix.Rotation(math.radians(rot_deg[1]), 4, 'Y') @ Matrix.Scale(sc, 4)
        rings = []
        for r, z in prof:
            rings.append([m @ Vector((r * math.cos(TAU * k / segs), r * math.sin(TAU * k / segs), z)) for k in range(segs)])
        add_loft(bm, rings, cap_start=True, cap_end=True)
        if lod < 2:
            for sx in (-1, 1):
                hpts = [m @ Vector(p) for p in ((sx * 0.055, 0, 0.42), (sx * 0.155, 0, 0.38), (sx * 0.145, 0, 0.18))]
                add_tube(bm, hpts, 0.018 * sc, 5 if lod == 0 else 4)

    def color_fn(co, nn):
        nv = noise.noise(co * 4.5)
        terra = mix((0.62, 0.34, 0.22), (0.78, 0.46, 0.30), smooth(-0.3, 0.4, nv))
        patina = smooth(0.25, 0.75, nn.z) * smooth(-0.1, 0.35, noise.noise(co * 6.0 + Vector((2, 7, 1))))
        return mix(terra, (0.42, 0.44, 0.32), patina * 0.6)

    return paint_and_finish_bm(bm, f"Sea_AmphoraCluster_LOD{lod}", color_fn, lambda co, nn: (0.0, 0.0), mat, smooth_shade=True)


def export_asset(name, build_fn):
    clear_scene()
    mat = make_mat("DiveKit_VertexColor")
    objs = []
    counts = []
    for lod in (0, 1, 2):
        o, tris = build_fn(lod, mat)
        objs.append(o)
        counts.append(tris)
    assert counts[0] > counts[1] > counts[2] > 0, f"Non-monotonic LODs for {name}: {counts}"
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLEND_DIR, f"bosphorus_{name.lower()}.blend"), compress=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    fbx_path = os.path.join(OUT, f"{name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='Z',
        axis_up='Y',
        bake_space_transform=True,
        mesh_smooth_type='OFF',
        colors_type='LINEAR',
        add_leaf_bones=False,
        bake_anim=False,
    )
    print(f"EXP_DIVE {name} {counts}")
    return counts


def main():
    assets = [
        ("Sea_Fish_Lufer",      lambda lod, m: build_fish_lod("Sea_Fish_Lufer", lod, m)),
        ("Sea_Fish_Palamut",    lambda lod, m: build_fish_lod("Sea_Fish_Palamut", lod, m)),
        ("Sea_Fish_Istavrit",   lambda lod, m: build_fish_lod("Sea_Fish_Istavrit", lod, m)),
        ("Sea_Fish_Kalkan",     lambda lod, m: build_fish_lod("Sea_Fish_Kalkan", lod, m)),
        ("Sea_Crab_Marmara",    build_crab_lod),
        ("Sea_Starfish_Red",    build_starfish_lod),
        ("Sea_ReefRock_Basalt", build_reef_rock_lod),
        ("Sea_Kelp_Posidonia",  build_kelp_lod),
        ("Sea_SunkenBoat_Taka", build_sunken_taka_lod),
        ("Sea_AmphoraCluster",  build_amphora_cluster_lod),
    ]
    want = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for name, fn in assets:
        if want and not any(name.startswith(w) for w in want):
            continue
        export_asset(name, fn)


if __name__ == "__main__":
    main()
