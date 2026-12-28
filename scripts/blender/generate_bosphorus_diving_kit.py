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
import math, os, sys, random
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
# 1..4: BOSPHORUS / MARMARA FISH MODELS (Lufer, Palamut, Istavrit, Kalkan)
# =============================================================================
FISH_PROFILES = {
    # Lufer (Bluefish): predatory, sleek silver-blue back, prominent forked tail & dorsal fins
    "Sea_Fish_Lufer": dict(
        u=[0.0, 0.05, 0.14, 0.28, 0.45, 0.65, 0.82, 0.94, 1.0],
        top=[0.006, 0.036, 0.068, 0.098, 0.104, 0.084, 0.044, 0.022, 0.014],
        bot=[0.008, 0.032, 0.062, 0.088, 0.092, 0.072, 0.036, 0.020, 0.014],
        wid=[0.006, 0.026, 0.048, 0.062, 0.064, 0.048, 0.024, 0.013, 0.008],
        back=(0.08, 0.24, 0.34), flank=(0.56, 0.66, 0.72), belly=(0.86, 0.88, 0.86),
        fin_col=(0.24, 0.34, 0.38), stripes=False, tail_h=0.145, dorsal_h=0.075, flat=False,
    ),
    # Palamut (Atlantic Bonito): plump torpedo body, dark oblique back stripes, lunate tuna tail
    "Sea_Fish_Palamut": dict(
        u=[0.0, 0.06, 0.16, 0.30, 0.48, 0.68, 0.84, 0.94, 1.0],
        top=[0.005, 0.042, 0.086, 0.116, 0.118, 0.088, 0.042, 0.018, 0.012],
        bot=[0.006, 0.038, 0.078, 0.106, 0.108, 0.080, 0.038, 0.018, 0.012],
        wid=[0.006, 0.034, 0.066, 0.086, 0.088, 0.062, 0.028, 0.014, 0.009],
        back=(0.07, 0.15, 0.28), flank=(0.54, 0.62, 0.70), belly=(0.88, 0.90, 0.90),
        fin_col=(0.14, 0.20, 0.30), stripes=True, tail_h=0.165, dorsal_h=0.082, flat=False,
    ),
    # Istavrit (Horse Mackerel): slender schooling baitfish, olive-steel back, bright silver sides
    "Sea_Fish_Istavrit": dict(
        u=[0.0, 0.06, 0.16, 0.30, 0.48, 0.68, 0.85, 0.95, 1.0],
        top=[0.004, 0.028, 0.056, 0.078, 0.080, 0.064, 0.032, 0.016, 0.010],
        bot=[0.005, 0.026, 0.052, 0.072, 0.074, 0.058, 0.030, 0.015, 0.010],
        wid=[0.004, 0.022, 0.040, 0.050, 0.050, 0.036, 0.018, 0.010, 0.006],
        back=(0.14, 0.24, 0.22), flank=(0.66, 0.72, 0.74), belly=(0.90, 0.92, 0.90),
        fin_col=(0.32, 0.38, 0.36), stripes=False, tail_h=0.125, dorsal_h=0.060, flat=False,
    ),
    # Kalkan (Black Sea Turbot): wide diamond benthic flatfish camouflaged for sand
    "Sea_Fish_Kalkan": dict(
        u=[0.0, 0.08, 0.22, 0.42, 0.62, 0.78, 0.90, 0.96, 1.0],
        top=[0.006, 0.024, 0.042, 0.052, 0.048, 0.034, 0.018, 0.012, 0.009],
        bot=[0.005, 0.016, 0.024, 0.028, 0.026, 0.020, 0.012, 0.009, 0.008],
        wid=[0.018, 0.14, 0.29, 0.38, 0.34, 0.22, 0.095, 0.042, 0.026],
        back=(0.34, 0.30, 0.22), flank=(0.44, 0.38, 0.28), belly=(0.82, 0.80, 0.75),
        fin_col=(0.36, 0.32, 0.24), stripes=False, tail_h=0.08, dorsal_h=0.02, flat=True,
    ),
}


def interp_profile(U, V, u):
    for i in range(len(U) - 1):
        if u <= U[i + 1]:
            t = (u - U[i]) / max(1e-6, U[i + 1] - U[i])
            return V[i] + (V[i + 1] - V[i]) * t
    return V[-1]


def build_fish_lod(name, lod, mat):
    cfg = FISH_PROFILES[name]
    bm = bmesh.new()
    # LOD resolution: LOD0 crisp anatomical silhouette, LOD1 medium, LOD2 ultra-lean mobile
    n_len = (18, 10, 6)[lod]
    n_ring = (14, 8, 6)[lod]
    y_of = lambda u: 0.50 - 0.84 * u

    rings = []
    for i in range(n_len + 1):
        u = i / n_len
        w = interp_profile(cfg["u"], cfg["wid"], u)
        tp = interp_profile(cfg["u"], cfg["top"], u)
        bt = interp_profile(cfg["u"], cfg["bot"], u)
        ring = []
        for j in range(n_ring):
            a = TAU * j / n_ring
            ca, sa = math.cos(a), math.sin(a)
            x = w * math.copysign(abs(sa) ** 0.90, sa)
            z = (tp if ca >= 0 else bt) * math.copysign(abs(ca) ** 0.90, ca)
            ring.append((x, y_of(u), z))
        rings.append(ring)
    add_loft(bm, rings, cap_start=True, cap_end=True)

    # Forked / lunate caudal tail fin
    th = cfg["tail_h"]
    if cfg["flat"]:
        # Rounded fan tail + lateral fringe on turbot
        r_pts = [(-0.025, y_of(0.95), 0), (0.0, y_of(0.98), 0), (0.025, y_of(0.95), 0)]
        t_pts = [(-0.075, -0.49, 0), (0.0, -0.52, 0), (0.075, -0.49, 0)]
        add_fin_blade(bm, r_pts, t_pts, 0.008, (0, 0, 1))
        if lod < 2:
            for sx in (-1, 1):
                fr_r = [(sx * interp_profile(cfg["u"], cfg["wid"], u) * 0.95, y_of(u), 0.004) for u in (0.15, 0.35, 0.55, 0.78)]
                fr_t = [(sx * (interp_profile(cfg["u"], cfg["wid"], u) + 0.048), y_of(u) - 0.015, 0.002) for u in (0.15, 0.35, 0.55, 0.78)]
                add_fin_blade(bm, fr_r, fr_t, 0.006, (0, 0, 1))
    else:
        # Vertical forked tail
        r_pts = [(0, y_of(0.93), 0.020), (0, y_of(0.98), 0.0), (0, y_of(0.93), -0.020)]
        t_pts = [(0, -0.50, th), (0, -0.42, 0.0), (0, -0.50, -th * 0.92)]
        add_fin_blade(bm, r_pts, t_pts, 0.008, (1, 0, 0))
        # Dorsal fin
        dh = cfg["dorsal_h"]
        d_root = [(0, y_of(u), interp_profile(cfg["u"], cfg["top"], u) * 0.92) for u in (0.28, 0.44, 0.62)]
        d_tip = [(0, y_of(0.36), interp_profile(cfg["u"], cfg["top"], 0.36) + dh),
                 (0, y_of(0.52), interp_profile(cfg["u"], cfg["top"], 0.52) + dh * 0.78),
                 (0, y_of(0.68), interp_profile(cfg["u"], cfg["top"], 0.68) + dh * 0.25)]
        add_fin_blade(bm, d_root, d_tip, 0.006, (1, 0, 0))
        if lod < 2:
            # Pectoral fins (left & right)
            for sx in (-1, 1):
                w0 = interp_profile(cfg["u"], cfg["wid"], 0.24)
                p_r = [(sx * w0 * 0.85, y_of(0.22), -0.018), (sx * w0 * 0.82, y_of(0.31), -0.028)]
                p_t = [(sx * (w0 + 0.095), y_of(0.36), -0.055), (sx * (w0 + 0.055), y_of(0.42), -0.050)]
                add_fin_blade(bm, p_r, p_t, 0.005, (0, 0, 1))
            # Anal fin
            a_r = [(0, y_of(0.62), -interp_profile(cfg["u"], cfg["bot"], 0.62) * 0.92),
                   (0, y_of(0.78), -interp_profile(cfg["u"], cfg["bot"], 0.78) * 0.92)]
            a_t = [(0, y_of(0.68), -interp_profile(cfg["u"], cfg["bot"], 0.68) - dh * 0.55),
                   (0, y_of(0.82), -interp_profile(cfg["u"], cfg["bot"], 0.82) - dh * 0.22)]
            add_fin_blade(bm, a_r, a_t, 0.005, (1, 0, 0))
        if lod == 0:
            # Sculpted eyes (subtle dark iris with silver rim)
            ew = interp_profile(cfg["u"], cfg["wid"], 0.11)
            for sx in (-1, 1):
                bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.012,
                                           matrix=Matrix.Translation((sx * ew * 0.88, y_of(0.11), 0.016)))

    def color_fn(co, nn):
        u = clamp((0.50 - co.y) / 0.96, 0.0, 1.0)
        nval = noise.noise(Vector((abs(co.x) * 14.0, co.y * 14.0, co.z * 14.0)))
        if cfg["flat"]:
            if co.z < -0.002:
                return cfg["belly"]
            mottle = smooth(-0.3, 0.45, nval)
            c = mix(cfg["back"], cfg["flank"], mottle)
            # Small sandy speckles characteristic of Black Sea turbot
            sp = noise.noise(co * 42.0)
            if sp > 0.35: c = mix(c, (0.62, 0.56, 0.42), 0.55)
            return c
        # Eye dark spot near snout
        if 0.07 < u < 0.15 and abs(co.x) > 0.014 and 0.002 < co.z < 0.032:
            if abs(co.y - y_of(0.11)) < 0.016 and abs(co.z - 0.016) < 0.016:
                return (0.04, 0.05, 0.07)
        tp = interp_profile(cfg["u"], cfg["top"], min(1.0, u))
        bt = interp_profile(cfg["u"], cfg["bot"], min(1.0, u))
        h = co.z / max(0.01, tp if co.z >= 0 else bt)
        c = mix(cfg["flank"], cfg["back"], smooth(0.15, 0.65, h + nval * 0.08))
        c = mix(c, cfg["belly"], smooth(-0.15, -0.70, h))
        if cfg["stripes"] and h > 0.15 and 0.15 < u < 0.82:
            band = math.sin((u * 38.0 - h * 5.0))
            if band > 0.35: c = mix(c, (0.04, 0.09, 0.18), 0.65)
        if u > 0.88 or abs(h) > 1.05:
            c = mix(c, cfg["fin_col"], 0.6)
        return tuple(clamp(v * (0.94 + 0.10 * nval), 0.02, 0.98) for v in c)

    def uv_fn(co, nn):
        u = clamp((0.50 - co.y) / 1.0, 0.0, 1.0)
        return (u, 0.5)

    return paint_and_finish_bm(bm, f"{name}_LOD{lod}", color_fn, uv_fn, mat, smooth_shade=True)


# =============================================================================
# 5..6: BENTHIC FAUNA (Sea_Crab_Marmara, Sea_Starfish_Red)
# =============================================================================
def build_crab_lod(lod, mat):
    bm = bmesh.new()
    # Wide flattened oval carapace
    sub = (2, 1, 0)[lod]
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=0.16,
                               matrix=Matrix.Translation((0, 0, 0.065)) @ Matrix.Diagonal((1.25, 0.92, 0.44, 1.0)))
    # Two front pincer arms & claws
    segs = (6, 4, 4)[lod]
    for sx in (-1, 1):
        add_tube(bm, [(sx * 0.14, 0.09, 0.055), (sx * 0.24, 0.18, 0.05), (sx * 0.19, 0.29, 0.06)], [0.026, 0.032, 0.040], segs)
        if lod < 2:
            add_tube(bm, [(sx * 0.19, 0.29, 0.06), (sx * 0.12, 0.35, 0.07)], [0.022, 0.008], 4)
            add_tube(bm, [(sx * 0.19, 0.29, 0.05), (sx * 0.14, 0.34, 0.035)], [0.018, 0.007], 4)
    # 4 pairs of walking legs (LOD0: 4 pairs, LOD1: 3 pairs, LOD2: 2 pairs)
    n_legs = (4, 3, 2)[lod]
    for sx in (-1, 1):
        for i in range(n_legs):
            t = i / max(1, n_legs - 1)
            y0 = 0.05 - t * 0.16
            add_tube(bm, [(sx * 0.16, y0, 0.05), (sx * 0.28, y0 - 0.03, 0.075), (sx * 0.34, y0 - 0.07, 0.005)], [0.016, 0.013, 0.006], segs)
    if lod == 0:
        for sx in (-1, 1):
            add_tube(bm, [(sx * 0.045, 0.135, 0.085), (sx * 0.052, 0.165, 0.115)], [0.008, 0.009], 5)

    def color_fn(co, nn):
        nv = noise.noise(co * 22.0)
        top = mix((0.46, 0.18, 0.12), (0.64, 0.30, 0.16), smooth(-0.3, 0.4, nv))
        return mix((0.76, 0.64, 0.48), top, smooth(0.02, 0.07, co.z))

    def uv_fn(co, nn):
        # Gentle leg wiggle via uv.x proportional to distance from center
        return (clamp(math.hypot(co.x, co.y) * 1.4, 0.0, 0.6), 0.2)

    return paint_and_finish_bm(bm, f"Sea_Crab_Marmara_LOD{lod}", color_fn, uv_fn, mat, smooth_shade=True)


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
    bm = bmesh.new()
    sub = (3, 2, 1)[lod]
    # Layered terraced basalt reef formation (~3.8 x 3.2 x 2.1 m) with overhanging shelf
    specs = [
        ((0.0, 0.0, 0.72), (1.85, 1.50, 0.92), 1.0),
        ((1.10, -0.55, 0.48), (1.15, 0.95, 0.62), 2.3),
        ((-1.05, 0.62, 0.44), (1.05, 0.90, 0.56), 4.1),
    ]
    if lod == 2: specs = specs[:2]
    for center, scale, seed in specs:
        ret = bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
        for v in ret["verts"]:
            p = v.co
            n1 = noise.noise(p * 1.6 + Vector((seed, seed * 0.7, 0.0)))
            n2 = noise.noise(p * 3.8 + Vector((0.0, seed, seed)))
            # Stratified basalt ledges
            terrace = math.sin(p.z * 7.0) * 0.08
            disp = 1.0 + 0.28 * n1 + 0.11 * n2 + terrace
            v.co = Vector((
                center[0] + p.x * scale[0] * disp,
                center[1] + p.y * scale[1] * disp,
                max(-0.18, center[2] + p.z * scale[2] * disp)
            ))

    def color_fn(co, nn):
        nv = noise.noise(co * 1.4)
        base = mix((0.22, 0.24, 0.25), (0.38, 0.36, 0.32), smooth(-0.3, 0.4, nv))
        # Green-olive Marmara algae on upward-facing shelves
        moss = smooth(0.45, 0.85, nn.z) * smooth(-0.1, 0.35, noise.noise(co * 2.4 + Vector((4, 1, 2))))
        c = mix(base, (0.24, 0.36, 0.18), moss * 0.75)
        # Dark mussel clusters on mid flanks
        mussel = smooth(0.25, 0.65, noise.noise(co * 5.0)) * (1.0 - abs(nn.z))
        c = mix(c, (0.10, 0.12, 0.16), mussel * 0.55)
        # Ground AO darkening near seabed
        return tuple(v * clamp(0.68 + 0.34 * smooth(0.0, 0.8, co.z), 0.55, 1.05) for v in c)

    return paint_and_finish_bm(bm, f"Sea_ReefRock_Basalt_LOD{lod}", color_fn, lambda co, nn: (0.0, 0.0), mat, smooth_shade=False)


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
    for name, fn in assets:
        export_asset(name, fn)


if __name__ == "__main__":
    main()
