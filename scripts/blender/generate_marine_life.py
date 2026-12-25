"""Dolphin, shark, whale, turtle, octopus, lobster, swordfish and jellyfish for the dive and the open sea: one skin each, fins grown out of the body, painted in vertex colour.
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python scripts/blender/generate_marine_life.py -- [preview folder]
Length 1; snout at y +.5, tail at y -.5, z up (Unity: z forward, y up). uv.x runs 0 (snout) to 1 (tail) for the swim wave."""
import math, os, sys
import bpy, bmesh
import numpy as np
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, "../../Assets/GRIDROAM/Resources/MarineLife"); os.makedirs(OUT, exist_ok=True)
Y = lambda u: .5 - .86 * u

BODY = dict(
    Dolphin=dict(u=[0, .03, .07, .10, .15, .22, .32, .45, .6, .75, .88, 1], top=[.003, .008, .012, .036, .060, .078, .090, .090, .070, .046, .027, .014],
                 bot=[.007, .015, .019, .030, .050, .069, .082, .084, .064, .040, .023, .013], wid=[.007, .013, .017, .036, .056, .070, .079, .077, .056, .032, .014, .008]),
    Shark=dict(u=[0, .04, .10, .18, .28, .40, .55, .70, .85, .95, 1], top=[.004, .024, .046, .067, .082, .088, .074, .050, .027, .018, .017],
               bot=[.006, .022, .043, .066, .084, .088, .072, .046, .024, .015, .014], wid=[.005, .029, .051, .067, .077, .078, .062, .040, .022, .018, .012]),
    Whale=dict(u=[0, .05, .12, .22, .34, .48, .62, .76, .90, 1], top=[.006, .020, .032, .050, .070, .080, .070, .046, .026, .014],
               bot=[.014, .044, .076, .101, .110, .100, .074, .046, .024, .013], wid=[.014, .050, .074, .091, .098, .092, .070, .044, .022, .011]))


def at(sp, key, u):
    """Smooth (Catmull-Rom) read of a profile."""
    b = BODY[sp]; U, V = b['u'], b[key]; i = max(0, min(len(U) - 2, next((k for k in range(len(U) - 1) if u <= U[k + 1]), len(U) - 2)))
    t = (u - U[i]) / (U[i + 1] - U[i]); p0, p1, p2, p3 = V[max(0, i - 1)], V[i], V[i + 1], V[min(len(V) - 1, i + 2)]
    return max(.002, .5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))


def loft(bm, rings):
    R = [[bm.verts.new(p) for p in r] for r in rings]; n = len(R[0])
    for a, b in zip(R, R[1:]):
        for j in range(n): bm.faces.new((a[j], a[(j + 1) % n], b[(j + 1) % n], b[j]))
    bm.faces.new(R[0][::-1]); bm.faces.new(R[-1])


def fin(bm, root, tip, c0, c1, thick, flat, bow=.0, knob=0, back=.25):
    """Aerofoil plate from root to tip (leading edges); chord runs towards the tail, `flat` is the thin direction."""
    root, tip, flat = Vector(root), Vector(tip), Vector(flat).normalized(); rings = []
    for i in range(13):
        t = i / 12; le = root.lerp(tip, t) + Vector((0, bow * math.sin(math.pi * t), 0)); c = (c0 + (c1 - c0) * t) * (1 - .82 * t ** 6) * (1 - back * math.sin(math.pi * t))
        if knob: le.y += knob * math.sin(t * 40) * (1 - t * .3)
        th = thick * (1 - .75 * t); ring = []
        for s, x in ((1, 0), (1, .06), (1, .2), (1, .45), (1, .8), (1, 1), (-1, .8), (-1, .45), (-1, .2), (-1, .06)):
            h = th * 2.6 * (math.sqrt(max(x, 0)) * .55 - .55 * x + .02) * s; ring.append(le + Vector((0, -c * x, 0)) + flat * h)
        rings.append(ring)
    loft(bm, rings)


def build(sp):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    bm = bmesh.new(); rings = []; N = 32
    for i in range(73):
        u = i / 72; w, tp, bt = at(sp, 'wid', u), at(sp, 'top', u), at(sp, 'bot', u); r = []
        for j in range(N):
            a = 2 * math.pi * j / N; ca, sa = math.cos(a), math.sin(a); e = .92 if sp != 'Whale' else .85
            r.append((w * math.copysign(abs(sa) ** e, sa), Y(u), (tp if ca > 0 else bt) * math.copysign(abs(ca) ** e, ca)))
        rings.append(r)
    loft(bm, rings); bm.verts.ensure_lookup_table(); body = bm.verts.layers.int.new('body'); [v.__setitem__(body, 1) for v in bm.verts]; X = (1, 0, 0); Z = (0, 0, 1)
    if sp == 'Dolphin':
        fin(bm, (0, Y(.40), .075), (0, Y(.555), .172), .125, .03, .011, X, .012)
        for s in (-1, 1):
            fin(bm, (s * .045, Y(.27), -.045), (s * .150, Y(.40), -.105), .07, .022, .009, (s * .45, 0, 1), .018)
            fin(bm, (s * .002, Y(.955), 0), (s * .125, -.452, .004), .068, .018, .009, Z, .022)
    elif sp == 'Shark':
        fin(bm, (0, Y(.37), .072), (0, Y(.52), .195), .135, .035, .011, X, .014); fin(bm, (0, Y(.80), .030), (0, Y(.845), .052), .03, .012, .005, X)
        fin(bm, (0, Y(.93), .004), (0, -.478, .150), .075, .028, .010, X, -.006); fin(bm, (0, Y(.93), -.004), (0, -.445, -.105), .065, .022, .009, X, -.004); fin(bm, (0, Y(.83), -.022), (0, Y(.87), -.042), .025, .01, .004, X)
        for s in (-1, 1):
            fin(bm, (s * .05, Y(.27), -.050), (s * .205, Y(.45), -.098), .105, .03, .011, (s * .3, 0, 1), .016); fin(bm, (s * .025, Y(.66), -.042), (s * .070, Y(.73), -.066), .05, .018, .006, (s * .3, 0, 1))
    else:
        fin(bm, (0, Y(.66), .055), (0, Y(.745), .088), .085, .02, .010, X, .01)
        for s in (-1, 1):
            fin(bm, (s * .075, Y(.27), -.060), (s * .270, Y(.52), -.130), .070, .030, .012, (s * .4, 0, 1), .020, knob=.0035)
            fin(bm, (s * .002, Y(.955), 0), (s * .170, -.455, .006), .085, .018, .010, Z, .026, knob=.0015)
        for i in range(26):                                                      # tubercles on the snout and jaw
            u = .03 + .15 * ((i * .618) % 1); s = (-1, 1)[i % 2]; z = (.8, .45, -.35)[i % 3]; w = at(sp, 'wid', u); p = (s * w * math.sqrt(1 - z * z) * .97, Y(u), (at(sp, 'top', u) if z > 0 else at(sp, 'bot', u)) * z)
            bmesh.ops.create_icosphere(bm, subdivisions=1, radius=.0052, matrix=__import__('mathutils').Matrix.Translation(p))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(sp); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(sp, me); bpy.context.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True)
    return o


def smooth(a, b, x): t = max(0, min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t)
def mix(a, b, t): return tuple(p + (q - p) * t for p, q in zip(a, b))


def paint(sp, p, n, body):
    """Linear albedo of a skin point."""
    x, y, z = p; u = (.5 - y) / .86; q = Vector((abs(x), y, z)); fine = noise.noise(q * 30); wide = noise.noise(q * 11)
    h = z / (at(sp, 'top', min(1, u)) if z > 0 else at(sp, 'bot', min(1, u)))
    if sp == 'Dolphin':
        back, flank, belly = (.055, .075, .095), (.19, .225, .25), (.60, .60, .57); line = .30 - .55 * smooth(.30, .52, u) + .5 * smooth(.6, .9, u) + wide * .12
        c = mix(flank, back, smooth(line, line + .28, h)) if body else back; c = mix(c, belly, smooth(-.30, -.62, h + wide * .08)) if body else c
        if .07 < u < .30 and body: c = mix(c, back, .8 * (1 - smooth(.02, .09, abs(h - .10 + (u - .12) * 1.6)))) # stripe from eye to flipper
    elif sp == 'Shark':
        back, belly = (.085, .10, .11), (.62, .62, .59); line = -.12 + .10 * math.sin(u * 17) * smooth(.1, .3, u) + wide * .10 + fine * .05
        c = mix(belly, back, smooth(line - .05, line + .05, h)) if body else (mix(back, belly, smooth(.1, .4, -n.z)) if abs(x) > .05 else back)
        if abs(x) > .175 and n.z < 0: c = (.05, .055, .06)
    else:
        back, belly = (.040, .052, .062), (.44, .45, .44); c = mix(back, belly, smooth(-.45, -.95, h + wide * .5) * (1 - smooth(.55, .8, u))) if body else back
        if not body and abs(x) > .08 and u < .7: c = mix((.36, .37, .37), back, smooth(-.1, .5, n.z + wide * .9))
        c = mix(c, (.30, .31, .30), .5 * smooth(.25, .75, fine + wide * .5))
    k = 1 + .22 * fine + .16 * wide; return tuple(max(.004, v * k) for v in c)


def finish(o, sp):
    me = o.data; bvh = BVHTree.FromPolygons([v.co for v in me.vertices], [p.vertices[:] for p in me.polygons if me.attributes['body'].data[p.vertices[0]].value]); bm = bmesh.new(); bm.from_mesh(me); col = bm.verts.layers.float_color.new('Col')
    bm.normal_update()
    for v in bm.verts: v[col] = (*paint(sp, v.co, v.normal, v[bm.verts.layers.int['body']]), 1)

    def skin(s, u, h):                                                            # point on the skin at height h (-1..1)
        z = h * at(sp, 'top' if h > 0 else 'bot', u); hit = bvh.ray_cast(Vector((s * .4, Y(u), z)), Vector((-s, 0, 0))); return (hit[0], hit[1]) if hit[0] else (Vector((s * at(sp, 'wid', u), Y(u), z)), Vector((s, 0, 0)))

    def strip(s, pts, w, rgb, lift=.0006):
        """Thin dark line lying on the skin: mouth, gills, throat grooves."""
        P = [skin(s, u, h) for u, h in pts]; prev = None
        for i, (p, n) in enumerate(P):
            d = (P[min(i + 1, len(P) - 1)][0] - P[max(i - 1, 0)][0]).normalized(); side = d.cross(n).normalized(); k = w * math.sin(math.pi * (i + .6) / (len(P) + .2)); a, b = bm.verts.new(p + n * lift + side * k), bm.verts.new(p + n * lift - side * k); a[col] = b[col] = (*rgb, 1)
            if prev:
                f = bm.faces.new((prev[0], a, b, prev[1])); f.normal_update()
                if f.normal.dot(n) < 0: f.normal_flip()
            prev = (a, b)

    def ball(c, r, rgb):
        for v in bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=7, radius=r)['verts']: v.co += c; v[col] = (*rgb, 1)

    dark = (.018, .018, .02); eye = dict(Dolphin=(.135, .02, .0062), Shark=(.075, .22, .0062), Whale=(.185, -.18, .0052))[sp]
    for s in (-1, 1):
        p, n = skin(s, eye[0], eye[1]); ball(p - n * eye[2] * .35, eye[2], (.012, .012, .014)); ball(p + n * eye[2] * .55 + Vector((0, eye[2] * .25, eye[2] * .3)), eye[2] * .2, (.8, .8, .8))
        if sp == 'Dolphin': strip(s, [(.006 + .115 * t, -.10 - .10 * math.sin(math.pi * t) + .10 * t * t) for t in np.linspace(0, 1, 14)], .0011, dark)
        elif sp == 'Shark':
            strip(s, [(.055 + .095 * t, -.92 + .42 * t ** 1.5) for t in np.linspace(0, 1, 12)], .0026, dark)
            for g in range(5): strip(s, [(.205 + g * .017 + .006 * math.sin(math.pi * t), .30 - .75 * t) for t in np.linspace(0, 1, 8)], .0013, (.03, .032, .035))
        else:
            strip(s, [(.004 + .19 * t, .10 - .22 * t - .25 * smooth(.75, 1, t)) for t in np.linspace(0, 1, 16)], .0022, dark)
            for g in range(6): strip(s, [(.05 + .40 * t, -.42 - .095 * g) for t in np.linspace(0, 1, 18)], .0013, (.025, .028, .03))
    uv = bm.loops.layers.uv.new('UVMap')
    for f in bm.faces:
        f.smooth = True
        for l in f.loops: l[uv].uv = (.5 - l.vert.co.y, 0)
    bm.to_mesh(me); bm.free(); me.attributes.remove(me.attributes['body']); me.calc_loop_triangles(); return len(me.loop_triangles)


def turtle():
    """Sea turtle: carapace with real scutes, shaped head, four flippers with their pivot at the shoulder."""
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    skin, pale, dark = (.15, .165, .085), (.50, .47, .30), (.055, .06, .035); cell = lambda v, w: min(v % w, w - v % w); parts = []

    def make(name, fn):
        bm = bmesh.new(); col = bm.verts.layers.float_color.new('Col'); fn(bm, col); uv = bm.loops.layers.uv.new('UVMap')
        for f in bm.faces: f.smooth = True
        me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); parts.append(o)

    def body(bm, col):
        R, S = 30, 56
        for top in (True, False):
            G = []
            for i in range(R + 1):
                q = i / R; row = []
                for j in range(S):
                    a = 2 * math.pi * j / S; c, s = math.cos(a), math.sin(a); k = 1 + (.018 * abs(math.sin(a * 11 / 1)) if q > .93 else 0); x, y = c * q * .37 * k * (1 - .10 * max(0, -s)), s * q * (.50 if s < 0 else .43) * k
                    e = min(.105 - abs(x), cell(y, .175)) if abs(x) < .105 else min((q - .83) * .4, cell(a * .4, .115)) if q > .83 else min(abs(x) - .105, (.83 - q) * .4, cell(y + .085, .20)); e = max(0, e); n = noise.noise(Vector((x * 22, y * 22, 3))); f = noise.noise(Vector((x * 70, y * 25, 9)))
                    if top: z = .185 * math.sqrt(max(0, 1 - q ** 2.3)) - .015 - .009 * (1 - smooth(0, .014, e)) + .012 * (1 - smooth(0, .03, abs(x))); C = mix((.30, .25, .13), mix((.13, .085, .035), (.055, .035, .018), smooth(.0, .09, e + n * .03)), smooth(.004, .016, e)); C = mix(C, (.33, .20, .07), .45 * smooth(.15, .5, f) * smooth(.01, .03, e))
                    else: z = -.015 - .075 * (1 - q ** 3); C = mix((.55, .50, .32), (.38, .34, .20), smooth(.1, .5, n) + .6 * (1 - smooth(0, .012, min(abs(x), cell(y, .16)))))
                    v = bm.verts.new((x, y, z)); v[col] = (*C, 1); row.append(v)
                    if i == 0: row = [v] * S; break
                G.append(row)
            for i in range(R):
                for j in range(S):
                    q = [G[i][j], G[i + 1][j], G[i + 1][(j + 1) % S], G[i][(j + 1) % S]]; q = q[:3] if i == 0 else q; bm.faces.new(q if top else q[::-1])
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0008)
        rings = []; P = [(.30, .02, .070, .055), (.42, .0, .080, .066), (.48, .008, .072, .062), (.53, .018, .078, .070), (.58, .026, .083, .078), (.63, .024, .076, .072), (.675, .012, .055, .055), (.705, -.002, .032, .036), (.722, -.014, .010, .014)]   # y, z, half width, half height
        for y, z, w, h in P: rings.append([(w * math.sin(b) * (1 - .15 * max(0, -math.cos(b))), y, z + h * math.cos(b)) for b in [2 * math.pi * j / 18 for j in range(18)]])
        had = set(bm.verts); loft(bm, rings)
        for v in [v for v in bm.verts if v not in had]: x, y, z = v.co; w = noise.voronoi(Vector((x * 34, y * 34, z * 34)))[0]; C = mix(pale, mix(dark, skin, .4 + n_(v.co)), smooth(.05, .22, w[1] - w[0])) if y > .5 else mix(skin, pale, .5 * smooth(.2, -.05, z)); C = mix(C, pale, smooth(-.015, -.05, z)); v[col] = (*mix(C, (.10, .085, .05), smooth(.69, .70, y)), 1)
        for s in (-1, 1):
            for c, rr, C in (((s * .066, .625, .044), .0155, (.010, .010, .010)), ((s * .0785, .632, .050), .0032, (.8, .8, .8))):
                for v in bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=8, radius=rr)['verts']: v.co += Vector(c); v[col] = (*C, 1)
        rings = [[(.028 * k * math.sin(b), -.46 - .11 * t, -.02 + .018 * k * math.cos(b)) for b in [2 * math.pi * j / 8 for j in range(8)]] for t, k in ((0, 1), (.5, .7), (1, .15))]; had = set(bm.verts); loft(bm, rings)
        for v in [v for v in bm.verts if v not in had]: v[col] = (*skin, 1)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    n_ = lambda p: noise.noise(p * 26) * .5

    def flipper(s, front):
        def f(bm, col):
            if front: fin(bm, (s * -.03, .075, 0), (s * .50, -.22, -.03), .17, .045, .020, (0, 0, 1), .075, back=-.10)
            else: fin(bm, (s * -.02, .06, 0), (s * .19, -.20, -.02), .13, .06, .016, (0, 0, 1), .02, back=-.35)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if abs(e.verts[0].co.y - e.verts[1].co.y) > .02], cuts=1, use_grid_fill=True)
            for v in bm.verts: w = noise.voronoi(Vector((v.co.x * 30, v.co.y * 30, 1)))[0]; C = mix(pale, mix(dark, skin, .3 + n_(v.co)), smooth(.04, .20, w[1] - w[0])); v[col] = (*(mix(C, pale, .75) if v.co.z < -.004 - abs(v.co.x) * .06 else C), 1)
        return f
    make('Turtle', body)
    for i, (s, front) in enumerate(((-1, True), (1, True), (-1, False), (1, False))): make(f'Flipper{i}', flipper(s, front))
    print('SEA Turtle', sum(len(p.vertices) - 2 for o in parts for p in o.data.polygons), 'tris'); return parts


# ---------------------------------------------------------------- octopus, lobster, swordfish, jellyfish
# uv.x is the share of the swim wave: distance from the snout for the swordfish, looseness (arm tips, tentacle ends) for the others.
def creature(name, fn):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    bm = bmesh.new(); L = (bm.verts.layers.float_color.new('Col'), bm.verts.layers.float.new('sway')); fn(bm, L); uv = bm.loops.layers.uv.new('UVMap')
    for f in bm.faces:
        f.smooth = True
        for l in f.loops: l[uv].uv = (l.vert[L[1]], 0)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    print('SEA', name, sum(len(p.vertices) - 2 for p in me.polygons), 'tris'); return o


def add(bm, L, make, rgb, sway=lambda p: 0., outward=True):
    """Runs a builder and paints what it added; rgb and sway are read per point."""
    old = set(bm.verts); of = set(bm.faces); make(); vs = [v for v in bm.verts if v not in old]; fs = [f for f in bm.faces if f not in of]
    if outward: bmesh.ops.recalc_face_normals(bm, faces=fs)
    bm.normal_update()
    for v in vs: v[L[0]] = (*[max(.003, c) for c in rgb(v.co, v.normal)], 1); v[L[1]] = sway(v.co)
    return vs


def pipe(bm, pts, rad, n=8, flat=1.0, ref=(0, 0, 1)):
    P = [Vector(p) for p in pts]; rings = []
    for i, p in enumerate(P):
        d = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized(); r = Vector(ref) if abs(d.dot(Vector(ref))) < .95 else Vector((0, 1, 0)); a = d.cross(r).normalized(); b = a.cross(d); w = rad(i / (len(P) - 1)) if callable(rad) else rad
        rings.append([p + a * math.cos(q) * w + b * math.sin(q) * w * flat for q in [2 * math.pi * j / n for j in range(n)]])
    loft(bm, rings)


def ell(bm, c, r, seg=12, ring=8, warp=None):
    c = Vector(c); rows = []
    for i in range(1, ring):
        v = math.pi * i / ring; row = []
        for j in range(seg): a = 2 * math.pi * j / seg; d = Vector((math.sin(v) * math.cos(a), math.cos(v), math.sin(v) * math.sin(a))); q = Vector((d.x * r[0], d.y * r[1], d.z * r[2])); row.append(c + (warp(d, q) if warp else q))
        rows.append(row)
    loft(bm, rows)


def curve(P, n):
    """Catmull-Rom through the points."""
    P = [Vector(p) for p in P]; Q = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]; out = []
    for i in range(n + 1):
        t = i / n * (len(P) - 1); k = min(int(t), len(P) - 2); t -= k; a, b, c, d = Q[k:k + 4]; out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out


def octopus(bm, L):
    rust, sand, pale = (.36, .085, .045), (.52, .22, .12), (.70, .48, .36)
    def skin(p, n): w = noise.voronoi(Vector(p) * 34)[0]; k = noise.noise(p * 9) * .5 + .5; c = mix(rust, sand, smooth(.25, .75, k)); c = mix(tuple(x * .45 for x in rust), c, smooth(.02, .16, w[1] - w[0])); c = mix(c, pale, .7 * smooth(.62, .8, noise.noise(p * 21 + Vector((4, 1, 2))) * .5 + .5)); return mix(c, pale, .8 * smooth(-.35, -.8, n.z)) if p.z < .1 else c
    bump = lambda d, q: q * (1 + .035 * noise.noise(d * 5) + .025 * max(0, noise.noise(d * 13)))
    def mantle(d, q): q = bump(d, q); q.z += .035 * (1 - d.y) * .5 - .02; q.x *= 1 - .22 * smooth(.2, 1, d.y); return q
    add(bm, L, lambda: ell(bm, (0, -.145, .175), (.112, .185, .108), 24, 16, mantle), skin); add(bm, L, lambda: ell(bm, (0, .035, .130), (.082, .085, .072), 22, 14, bump), skin)
    for s in (-1, 1):
        add(bm, L, lambda: ell(bm, (s * .056, .062, .178), (.030, .034, .032), 14, 10), skin); add(bm, L, lambda: ell(bm, (s * .069, .070, .188), (.019, .021, .019), 12, 8), lambda p, n: (.72, .55, .22)); add(bm, L, lambda: ell(bm, (s * .0835, .074, .192), (.0065, .013, .0052), 10, 6), lambda p, n: (.008, .008, .008))
    add(bm, L, lambda: pipe(bm, curve([(.05, .0, .10), (.085, .03, .085), (.115, .075, .085)], 6), lambda t: .020 - .006 * t, 10), skin)
    for i in range(8):
        an = (i + .5) * math.pi / 4; d = Vector((math.sin(an), math.cos(an), 0)); e = Vector((d.y, -d.x, 0)) * (1 if i % 2 else -1); w = .03 * math.sin(i * 2.3)
        P = curve([d * .035 + Vector((0, 0, .085)), d * .13 + Vector((0, 0, .050 + w)), d * .25 + e * .035 + Vector((0, 0, .026 + abs(w) * .6)), d * .345 + e * .10 + Vector((0, 0, .020)), d * .385 + e * .185 + Vector((0, 0, .034)), d * .345 + e * .245 + Vector((0, 0, .062)), d * .285 + e * .235 + Vector((0, 0, .074))], 20)
        R = lambda t: .034 * (1 - t) ** .8 + .0035; far = lambda p: .5 * smooth(.12, .46, Vector((p.x, p.y, 0)).length)
        add(bm, L, lambda: pipe(bm, P, R, 9, .85), skin, far)
        for k in range(2, 18):   # two rows of suckers below
            t = k / 20; q = P[k]; g = (P[k + 1] - P[k - 1]).normalized(); sd = g.cross(Vector((0, 0, 1))).normalized(); r = R(t) * .30
            c = q + sd * R(t) * .42 * (1 if k % 2 else -1) + Vector((0, 0, -R(t) * .80)); f = lambda: loft(bm, [[c + Vector((r * m * math.cos(a), r * m * math.sin(a), h)) for a in [2 * math.pi * j / 6 for j in range(5)]] for m, h in ((.9, r * .5), (1.0, -r * .3), (.45, -r * .1))]); add(bm, L, f, lambda p, n: pale, far)
        # web to the next arm
        a2 = an + math.pi / 4; G = []
        for u in range(6):
            row = []
            for v in range(7): b = an + (a2 - an) * v / 6; r = .05 + (.115 - .055 * math.sin(math.pi * v / 6)) * u / 5; row.append(bm.verts.new((math.sin(b) * r, math.cos(b) * r, .098 - .052 * u / 5 + .010 * math.sin(math.pi * v / 6))))
            G.append(row)
        web = [bm.faces.new((G[u][v], G[u + 1][v], G[u + 1][v + 1], G[u][v + 1])) for u in range(5) for v in range(6)]; bm.normal_update()
        for f in web:
            if f.normal.z < 0: f.normal_flip()
        for row in G:
            for v in row: v[L[0]] = (*mix(skin(v.co, Vector((0, 0, 1))), pale, .15), 1)


def lobster(bm, L):
    shell, edge, blue, leg = (.20, .030, .018), (.50, .14, .045), (.035, .045, .085), (.42, .12, .05)
    def coat(p, n): k = noise.noise(p * 24) * .5 + .5; c = mix(shell, blue, .55 * smooth(.45, .8, noise.noise(p * 8) * .5 + .5) * smooth(.0, .8, n.z)); c = mix(c, edge, .75 * smooth(.66, .82, k)); return mix(c, edge, .8 * smooth(-.1, -.7, n.z))
    prof = [(.285, .010, .010, .080), (.262, .020, .020, .080), (.225, .040, .036, .078), (.17, .054, .050, .076), (.10, .062, .058, .075), (.03, .063, .058, .074), (-.03, .058, .053, .072), (-.055, .050, .045, .070)]   # y, half width, half height, z
    def body():
        n = 20; Q = curve([(w, h, z) for _, w, h, z in prof], 21); Yy = curve([(y, 0, 0) for y, *_ in prof], 21)
        loft(bm, [[(q.x * math.sin(b) * (1 - .10 * abs(math.cos(b))), yy.x, q.z + q.y * math.cos(b) * (1 if math.cos(b) > 0 else .72) + (.006 * max(0, 1 - abs(math.sin(b)) * 5) if math.cos(b) > 0 else 0) - (.007 if abs(yy.x - .055 - .03 * abs(math.sin(b))) < .008 and math.cos(b) > -.2 else 0)) for b in [2 * math.pi * j / n for j in range(n)]] for q, yy in zip(Q, Yy)])
    add(bm, L, body, coat); add(bm, L, lambda: pipe(bm, [(0, .24, .112), (0, .29, .112), (0, .335, .120)], lambda t: .011 * (1 - t) + .001, 6), coat)
    for s in (-1, 1): [add(bm, L, lambda: pipe(bm, [(s * (.018 + .010 * i), .245 - .028 * i, .112 + .002 * i), (s * (.021 + .011 * i), .272 - .028 * i, .124)], lambda t: .005 * (1 - t) + .0006, 5), coat) for i in range(3)]
    for i in range(6):   # tail plates overlapping like tiles
        y0 = -.045 - i * .052; w = .054 - i * .0045; h = .047 - i * .0042; z = .068 - i * .0045
        def seg():
            n = 18; loft(bm, [[(w * k * math.sin(b), y0 + dy, z + h * k * math.cos(b) * (1 if math.cos(b) > 0 else .6)) for b in [2 * math.pi * j / n for j in range(n)]] for dy, k in ((.012, .86), (.004, .97), (-.020, 1.03), (-.052, 1.06), (-.058, 1.02), (-.056, .90))])
        add(bm, L, seg, lambda p, n: mix(coat(p, n), edge, .8 * smooth(y0 - .040, y0 - .054, p.y)), lambda p: .02)
        for s in (-1, 1): add(bm, L, lambda: pipe(bm, [(s * w * .95, y0 - .018, z - h * .1), (s * w * 1.13, y0 - .040, z - h * .75), (s * w * 1.08, y0 - .058, z - h * 1.2)], lambda t: .012 * (1 - t) + .001, 6, .5), coat)
    for i in range(-2, 3):
        a = i * .42; c = Vector((math.sin(a) * .058, -.375 - math.cos(a) * .046, .040)); dr = Vector((math.sin(a), -math.cos(a), -.06))
        def fan(d, q): return dr * (d.y * .062) + Vector((dr.y, -dr.x, 0)) * (d.x * .026) * (1 - .35 * d.y * -1 if d.y > 0 else 1) + Vector((0, 0, 1)) * d.z * .0055
        add(bm, L, lambda: ell(bm, c, (1, 1, 1), 12, 8, fan), lambda p, n: mix(coat(p, n), edge, smooth(.03, .055, (p - c).length)), lambda p: .06)
    for s in (-1, 1):
        big = 1.0 if s > 0 else .84; ph = Vector((s * .118, .325, .072))
        add(bm, L, lambda: pipe(bm, curve([(s * .045, .185, .062), (s * .098, .205, .070), (s * .128, .245, .078), (s * .120, .300, .074)], 10), lambda t: .015 + .008 * math.sin(math.pi * min(1, t * 1.1)), 10), coat)
        def claw(d, q): k = smooth(-1, -.3, d.y) * (1 - .62 * smooth(.05, 1, d.y)); return Vector((d.x * .040 * k * big + s * .006 * d.y, (d.y * .078 + .040) * big, d.z * .024 * (.5 + .5 * k)))
        add(bm, L, lambda: ell(bm, ph, (1, 1, 1), 16, 14, claw), lambda p, n: mix(coat(p, n), edge, smooth(.03, .10, p.y - ph.y)))
        th = ph + Vector((-s * .030, .030, .002)); add(bm, L, lambda: pipe(bm, curve([th, th + Vector((-s * .020, .030, 0)) * big, th + Vector((-s * .016, .066, 0)) * big, th + Vector((s * .008, .094, 0)) * big], 8), lambda t: .0145 * (1 - t ** 2) + .002, 8), lambda p, n: mix(coat(p, n), edge, .4))
        tip = ph + Vector((s * .004, .112 * big, 0)); [add(bm, L, lambda: ell(bm, th + Vector((-s * .008 + s * .006 * q, .024 + q * .014, 0)) * big, (.0042, .0050, .0045), 6, 4), lambda p, n: (.62, .48, .32)) for q in range(5)]
        add(bm, L, lambda: pipe(bm, curve([(s * .024, .262, .092), (s * .060, .335, .135), (s * .150, .435, .185), (s * .260, .490, .190), (s * .345, .470, .165)], 20), lambda t: .0058 * (1 - t) + .0011, 6), lambda p, n: mix(edge, shell, .5 + .5 * math.sin(p.y * 190)), lambda p: .12 * smooth(.28, .5, p.y))
        for q in (0, 1): add(bm, L, lambda: pipe(bm, curve([(s * .012, .280, .092), (s * (.024 + q * .012), .330, .108 + q * .012), (s * (.040 + q * .030), .372, .112 + q * .028)], 8), lambda t: .0028 * (1 - t) + .0006, 4), lambda p, n: edge)
        add(bm, L, lambda: pipe(bm, [(s * .020, .258, .098), (s * .030, .270, .112)], .0055, 8), coat); add(bm, L, lambda: ell(bm, (s * .032, .274, .116), (.0092, .0092, .0092), 10, 8), lambda p, n: (.008, .008, .010))
        for i in range(4):
            y = .140 - i * .048; k = 1 - .06 * i; add(bm, L, lambda: pipe(bm, curve([(s * .045, y, .052), (s * .098 * k, y + .018 - .014 * i, .082), (s * .150 * k, y + .024 - .030 * i, .060), (s * .178 * k, y + .026 - .042 * i, .004)], 12), lambda t: .0098 * (1 - t * .8) + .0022 * (abs(t - .36) < .05) + .0014 * (abs(t - .68) < .05), 7), lambda p, n: mix(leg, shell, .5 + .5 * noise.noise(p * 30)))


def swordfish(bm, L):
    top, flank, belly = (.022, .036, .070), (.20, .245, .29), (.56, .58, .58); al = lambda p: .5 - p.y
    U = [.205, .185, .15, .10, .04, -.03, -.11, -.20, -.29, -.36, -.41, -.435]; T = [.013, .032, .053, .071, .084, .086, .076, .057, .036, .021, .014, .012]; B = [.014, .028, .045, .062, .074, .077, .068, .050, .031, .018, .012, .011]; W = [.013, .024, .037, .049, .057, .058, .051, .038, .024, .015, .013, .010]
    Q = curve(list(zip(U, T, B)), 44); K = curve([(u, w, 0) for u, w in zip(U, W)], 44); n = 24
    def hue(p, nn): f = noise.noise(p * 26) * .5; h = p.z / .08; return tuple(v * (1 + .18 * f) for v in mix(mix(belly, flank, smooth(-.65, -.05, h + f * .12)), top, smooth(.0, .42, h + f * .10)))
    add(bm, L, lambda: loft(bm, [[(k.y * math.copysign(abs(math.sin(b)) ** .92, math.sin(b)), q.x, (q.y if math.cos(b) > 0 else q.z) * math.cos(b)) for b in [2 * math.pi * j / n for j in range(n)]] for q, k in zip(Q, K)]), hue, al)
    add(bm, L, lambda: pipe(bm, [(0, .16, .008), (0, .215, .006), (0, .26, .008), (0, .33, .011), (0, .42, .013), (0, .499, .014)], lambda t: .030 * (1 - t) ** 2.2 + .0085 * (1 - t) + .0012, 12, .48), lambda p, nn: mix(top, flank, .5 * smooth(.2, -.6, nn.z)), al); add(bm, L, lambda: pipe(bm, [(0, .13, -.026), (0, .19, -.018), (0, .235, -.008)], lambda t: .024 * (1 - t) + .001, 10, .5), hue, al)
    dk = lambda p, nn: mix(top, flank, .25 * smooth(.1, .3, abs(p.z))); X = (1, 0, 0); Z = (0, 0, 1)
    add(bm, L, lambda: fin(bm, (0, .115, .066), (0, -.030, .230), .120, .020, .0085, X, .030), dk, al); add(bm, L, lambda: fin(bm, (0, -.330, .024), (0, -.362, .052), .032, .012, .004, X), dk, al)
    add(bm, L, lambda: fin(bm, (0, -.165, -.052), (0, -.268, -.142), .075, .016, .007, X, .014), dk, al); add(bm, L, lambda: fin(bm, (0, -.340, -.022), (0, -.366, -.044), .026, .010, .004, X), dk, al)
    for q in (-1, 1): add(bm, L, lambda: fin(bm, (0, -.392, q * -.004), (0, -.488, q * .188), .056, .012, .0085, X, .022), dk, al); add(bm, L, lambda: fin(bm, (q * .008, -.355, 0), (q * .032, -.392, 0), .062, .026, .005, Z), dk, al); add(bm, L, lambda: fin(bm, (q * .044, .095, -.040), (q * .125, -.035, -.128), .044, .010, .006, (q * .6, 0, 1), .022), dk, al)
    for q in (-1, 1): add(bm, L, lambda: ell(bm, (q * .0300, .158, .016), (.0085, .0165, .0165), 14, 8), lambda p, nn: (.42, .46, .48), al); add(bm, L, lambda: ell(bm, (q * .0362, .159, .016), (.0045, .0105, .0105), 12, 6), lambda p, nn: (.008, .009, .014), al); add(bm, L, lambda: ell(bm, (q * .0402, .162, .021), (.0012, .0024, .0024), 6, 4), lambda p, nn: (.8, .8, .8), al)
    for q in (-1, 1): add(bm, L, lambda: pipe(bm, [(q * (.0475 - .0 * i) * (1 + .02 * i), .098 + .012 * math.sin(math.pi * i / 6), .036 - .013 * i) for i in range(7)], lambda t: .0022 * math.sin(math.pi * t) + .0002, 5), lambda p, nn: (.02, .03, .05), al)


def jelly(bm, L):
    """Bell and trailing parts in greys near white; the game tints it."""
    n = 40; P = curve([(.004, .165, 0), (.075, .158, 0), (.140, .126, 0), (.185, .070, 0), (.208, .005, 0), (.206, -.040, 0), (.188, -.052, 0), (.172, -.020, 0), (.150, .040, 0), (.090, .092, 0), (.012, .108, 0)], 26)
    def bell(): loft(bm, [[(p.x * math.cos(a) * (1 + .035 * math.cos(16 * a) * smooth(.10, -.05, p.y) * (p.x > .15)), p.x * math.sin(a) * (1 + .035 * math.cos(16 * a) * smooth(.10, -.05, p.y) * (p.x > .15)), p.y) for a in [2 * math.pi * j / n for j in range(n)]] for p in P])
    def tone(p, nn): r = math.hypot(p.x, p.y); a = math.atan2(p.y, p.x); k = .55 + .30 * smooth(.02, .20, r); k *= 1 - .30 * smooth(.86, 1, abs(math.cos(8 * a))) * smooth(.04, .10, r); g = .55 * smooth(.052, .026, abs(r - .070) + .030 * abs(math.sin(2 * a))) if p.z > .10 else 0; c = (k, k * .93, k); return mix(mix(c, (.95, .92, .95), .7 * smooth(-.02, -.045, p.z)), (.95, .45, .62), g)
    add(bm, L, bell, tone, lambda p: 0.)
    for i in range(20):
        a = 2 * math.pi * i / 20 + .1; l = .62 + .34 * ((i * .618) % 1); e = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-e.y, e.x, 0)); w = lambda t: e * (.196 - .05 * t + .022 * math.sin(t * 7 + i)) + s * .026 * math.sin(t * 9 + i * 2) + Vector((0, 0, -.045 - l * t)); add(bm, L, lambda: pipe(bm, [w(t / 12) for t in range(13)], lambda t: .0050 * (1 - t) + .0011, 4), lambda p, nn: (.80, .70, .82), lambda p: .6 * smooth(-.05, -.95, p.z) ** 1.5)
    for i in range(4):   # frilled mouth arms
        a = math.pi / 2 * i + .4; e = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-e.y, e.x, 0)); G = []
        for j in range(25): t = j / 24; c = e * (.030 + .040 * math.sin(t * 3)) + s * .02 * math.sin(t * 5 + i) + Vector((0, 0, .095 - .72 * t)); b = (.040 * math.sin(math.pi * min(1, t * 1.15 + .12)) + .004); G.append([bm.verts.new(c + s * b * q + e * (.016 * math.sin(j * 1.9 + q * 2) * abs(q))) for q in (-1, -.4, .4, 1)])
        for A, B_ in zip(G, G[1:]): [bm.faces.new((A[q], B_[q], B_[q + 1], A[q + 1])) for q in range(3)]
        for j, row in enumerate(G):
            for q, v in zip((-1, -.4, .4, 1), row): v[L[0]] = (*((.95, .82, .90) if abs(q) == 1 else (.72, .52, .66)), 1); v[L[1]] = .5 * (j / 24) ** 1.5


EXTRA = dict(Octopus=octopus, Lobster=lobster, Swordfish=swordfish, Jellyfish=jelly)
sys.path.insert(0, HERE); import marine_fish                                     # seventeen more fish
EXTRA.update(marine_fish.species(globals()))


def write(objs, name):
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, 'blend_sources', f'marine_{name.lower()}.blend'), compress=True); bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + '.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='OFF', colors_type='LINEAR', add_leaf_bones=False, bake_anim=False)


args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []; prev = args[0] if args else None
for sp in args[1:] or [*BODY, 'Turtle', *EXTRA]:
    if sp == 'Turtle':
        T = turtle(); write(T, sp); o = T[0]
        for q, P in zip(T[1:], ((-.27, .26, -.02), (.27, .26, -.02), (-.20, -.34, -.02), (.20, -.34, -.02))): q.location = P
    elif sp in EXTRA: o = creature(sp, EXTRA[sp]); write([o], sp)
    else: o = build(sp); t = finish(o, sp); print('SEA', sp, t, 'tris'); write([o], sp)
    if prev:
        s = bpy.context.scene; s.render.engine = 'BLENDER_EEVEE'; m = bpy.data.materials.new('p'); nt = m.node_tree or (setattr(m, 'use_nodes', True) or m.node_tree); a = nt.nodes.new('ShaderNodeVertexColor'); a.layer_name = 'Col'; bs = next(q for q in nt.nodes if q.type == 'BSDF_PRINCIPLED'); bs.inputs['Roughness'].default_value = .4; nt.links.new(a.outputs[0], bs.inputs['Base Color']); [q.data.materials.append(m) for q in (T if sp == 'Turtle' else [o])]
        w = s.world or bpy.data.worlds.new('w'); s.world = w; w.use_nodes = True; bg = next(q for q in w.node_tree.nodes if q.type == 'BACKGROUND'); bg.inputs[0].default_value = (.25, .45, .55, 1); bg.inputs[1].default_value = .9
        l = bpy.data.objects.new('L', bpy.data.lights.new('L', 'SUN')); l.data.energy = 3; l.rotation_euler = (.5, .4, .3); s.collection.objects.link(l)
        c = bpy.data.objects.new('C', bpy.data.cameras.new('C')); s.collection.objects.link(c); s.camera = c; c.data.lens = 60; s.view_settings.view_transform = 'Standard'; s.render.resolution_x = 900; s.render.resolution_y = 420
        for i, d in enumerate(((1, .35, .18), (.8, .6, -.45)) if sp not in ('Turtle', 'Turbot', 'Stingray', 'Manta') else ((.6, .7, .7), (.8, .6, -.35))): d = Vector(d).normalized(); c.location = d * (3.2 if sp == 'Turtle' else 2.5 if sp in ('Lionfish', 'Seahorse', 'Manta', 'Sunfish', 'Butterflyfish') else 1.75); c.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); s.render.filepath = f'{prev}/{sp}_{i}.png'; bpy.ops.render.render(write_still=True)
