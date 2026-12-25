"""Car bodies, second generation: one analytic skin per car (sheet metal, cut wheel arches, sealed windows, shut lines).
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python scripts/blender/generate_cars_v2.py -- <output folder> [names]
Keeps what the game relies on: object names, material slot order, the light children, axle positions and the cockpit of
generate_gridroam_models.py. Nose at +y, z up, wheels are separate models."""
import math, os, sys
import bpy, bmesh
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import generate_gridroam_models as old

PAINT, TRIM, GLASS, CHROME, INTERIOR, WHITE, RUBBER = 'BodyPaint', 'TrimDark', 'Glass', 'Chrome', 'InteriorDark', 'ReverseLight', 'WheelRubber'
# top: height of the shoulder along the car. gh: windscreen foot, roof front, roof rear, rear foot, belt, roof, half width at belt and roof
CARS = dict(
    Car_Sedan=dict(old='build_car_sedan', L=(-2.23, 2.21), W=.92, sill=.21, axles=(1.38, -1.32), r=.395, az=.35, top=[(-2.23, .93), (-1.7, .965), (-1.2, .955), (0, .93), (.9, .915), (1.5, .85), (2.0, .755), (2.21, .70)],
                   gh=(1.02, .34, -.86, -1.52, .93, 1.425, .815, .60), pillars=[(-.33, .035)], c=(.20, .20), doors=[(.72, .0), (-.33, .0), (-1.06, .3)], hood=(1.0, 2.02), deck=(-1.5, -2.08)),
    Car_Hatchback=dict(old='build_car_hatchback', L=(-1.93, 1.93), W=.885, sill=.21, axles=(1.22, -1.22), r=.375, az=.34, top=[(-1.93, .92), (-1.5, .965), (0, .93), (.8, .905), (1.3, .845), (1.75, .75), (1.93, .69)],
                       gh=(.94, .28, -1.42, -1.80, .92, 1.43, .785, .60), pillars=[(-.36, .035)], c=(.30, .17), doors=[(.62, 0), (-.36, 0), (-.98, .3)], hood=(.92, 1.76), deck=None),
    Car_SportsCoupe=dict(old='build_car_sports_coupe', L=(-2.18, 2.2), W=.945, sill=.17, axles=(1.34, -1.30), r=.39, az=.34, top=[(-2.18, .86), (-1.6, .885), (-1.1, .865), (-.4, .845), (.7, .825), (1.35, .815), (1.9, .69), (2.2, .60)],
                         gh=(.98, .16, -.58, -1.66, .845, 1.255, .80, .56), pillars=[], c=(.60, .30), doors=[(.62, 0), (-.72, 0)], hood=(.95, 1.98), deck=(-1.68, -2.06)),
    Car_SUV=dict(old='build_car_suv', L=(-2.32, 2.34), W=.955, sill=.30, axles=(1.42, -1.38), r=.44, az=.41, top=[(-2.32, 1.08), (-1.8, 1.13), (0, 1.11), (1.0, 1.10), (1.6, 1.045), (2.1, .965), (2.34, .90)],
                 gh=(1.24, .60, -2.0, -2.24, 1.10, 1.80, .86, .70), pillars=[(-.26, .035), (-1.20, .04)], c=(.22, .16), doors=[(.86, 0), (-.26, 0), (-1.06, .34)], hood=(1.22, 2.14), deck=None),
    Car_Pickup=dict(old='build_car_pickup', L=(-2.52, 2.52), W=.95, sill=.31, axles=(1.56, -1.56), r=.43, az=.40, top=[(-2.52, 1.03), (-.5, 1.05), (.9, 1.04), (1.5, .99), (2.2, .90), (2.52, .84)],
                    gh=(1.22, .56, -.20, -.36, 1.04, 1.625, .84, .68), pillars=[], c=(.12, .10), doors=[(.92, 0), (-.28, 0)], hood=(1.2, 2.32), deck=None, bed=(-2.27, -.50)),
    Car_DeliveryVan=dict(old='build_car_delivery_van', L=(-2.55, 2.52), W=.965, sill=.28, axles=(1.58, -1.56), r=.42, az=.38, top=[(-2.55, 1.08), (0, 1.08), (1.5, 1.07), (1.9, 1.00), (2.3, .90), (2.52, .83)],
                         gh=(2.0, 1.14, -2.37, -2.45, 1.06, 2.16, .90, .80), pillars=[(.52, .05)], c=(.0, .0), doors=[(1.10, 0), (.52, 0), (-.70, 0)], hood=(1.98, 2.34), deck=None, van=True))


def curve(pts, x):
    """Smooth monotone-ish read through points."""
    pts = sorted(pts); n = len(pts); i = max(0, min(n - 2, sum(p[0] <= x for p in pts) - 1)); (x0, y0), (x1, y1) = pts[i], pts[i + 1]
    m = lambda k: 0 if k in (0, n - 1) else (pts[k + 1][1] - pts[k - 1][1]) / (pts[k + 1][0] - pts[k - 1][0])
    h = x1 - x0; t = max(0, min(1, (x - x0) / h)); return (2 * t ** 3 - 3 * t * t + 1) * y0 + (t ** 3 - 2 * t * t + t) * h * m(i) + (3 * t * t - 2 * t ** 3) * y1 + (t ** 3 - t * t) * h * m(i + 1)


class Car:
    def __init__(self, name):
        self.name, self.c = name, CARS[name]; self.bm = bmesh.new(); self.uv = self.bm.loops.layers.uv.new('UVMap'); self.lights = dict(Car_Headlights=bmesh.new(), Car_Taillights=bmesh.new(), Car_ReverseLights=bmesh.new())
        self.slots = [PAINT, TRIM, GLASS, CHROME] + ([RUBBER] if name == 'Car_SUV' else []) + [INTERIOR, WHITE]; self.d = .46 if not self.c.get('van') else .34; self.e = 2.7

    # ---- the skin: r 0..1 nose (centre to corner), 1..2 flank, 2..3 tail (corner to centre); negative r mirrors to -x. t 0 sill .. 1 shoulder
    def ends(self, t):
        c = self.c; soft = .6 if c.get('van') or self.name in ('Car_SUV', 'Car_Pickup') else 1
        return c['L'][1] + soft * curve([(0, -.10), (.12, -.03), (.32, 0), (.5, -.006), (.56, -.025), (.8, -.06), (.94, -.12), (1, -.17)], t), c['L'][0] - soft * curve([(0, -.10), (.14, -.02), (.34, 0), (.5, -.008), (.56, -.03), (.85, -.05), (1, -.10)], t)

    def skin(self, r, t):
        s = -1 if r < 0 else 1; r = abs(r); c = self.c; hi, lo = self.ends(t); d, e = self.d, self.e
        w = c['W'] * curve([(0, .945), (.10, .975), (.30, .995), (.52, 1), (.66, .992), (.74, .975), (.90, .955), (.96, .93), (1, .895)], t)
        if r <= 1: a = r * math.pi / 2; x, y = w * math.sin(a) ** (2 / e), hi - d * (1 - max(0, math.cos(a)) ** (2 / e))
        elif r >= 2: a = (3 - r) * math.pi / 2; x, y = w * max(0, math.sin(a)) ** (2 / e), lo + d * (1 - max(0, math.cos(a)) ** (2 / e))
        else: x, y = w, hi - d + (r - 1) * (lo - hi + 2 * d)
        flare = sum(math.exp(-((y - q) / .42) ** 2) for q in c['axles']) * .016 * math.sin(math.pi * min(1, t / .8)); x += flare * min(1, x / w * 1.0) ** 6
        return Vector((s * x, y, c['sill'] + t * (curve(c['top'], y) - c['sill'])))

    def flank(self, y, t): hi, lo = self.ends(t); return 1 + (hi - self.d - y) / (hi - lo - 2 * self.d)

    def at_z(self, y, z):
        """Skin parameters of the flank point with this y and z."""
        a, b = 0, 1
        for _ in range(18):
            t = (a + b) / 2; q = self.skin(self.flank(y, t), t)
            if q.z < z: a = t
            else: b = t
        return self.flank(y, a), a

    def normal(self, r, t):
        k = .01; p = lambda a, b: self.skin(a, min(1, max(0, b))); n = (p(r + k, t) - p(r - k, t)).cross(p(r, t + k) - p(r, t - k)); q = self.skin(r, t)
        if abs(r) < .02: n = p(.02, t + k) - p(.02, t - k); n = Vector((0, n.z, -n.y))
        n.normalize(); return n if n.dot(q - Vector((0, max(-1.2, min(1.2, q.y)), q.z))) >= 0 else -n

    def lid(self, s, y):
        """Bonnet and boot: s -1..1 across, y along."""
        hi, lo = self.ends(1); d, e = self.d, self.e; W = self.c['W'] * .895; a = abs(s); front, back = hi - d * (1 - max(0, 1 - a ** e) ** (1 / e)), lo + d * (1 - max(0, 1 - a ** e) ** (1 / e)); y = max(back, min(front, y)); z = curve(self.c['top'], y)
        crown = .045 * (1 - a ** 2.4) * min(1, max(0, (hi - y) * 4)) * min(1, max(0, (y - lo) * 4)) + (.012 * math.exp(-((a - .52) / .10) ** 2) * min(1, max(0, (hi - y) * 2)) if y > 0 else 0); return Vector((s * W, y, z + crown))

    # ---- builders
    def face(self, bm, vs, mat):
        try: f = bm.faces.new(vs)
        except ValueError: return None
        f.material_index = self.slots.index(mat) if bm is self.bm else 0; f.smooth = True; return f

    def plate(self, bm, r0, r1, lo, hi, mat, off=.006, n=8, m=2, pow_=.0, both=True):
        """Raised panel that follows the skin. lo/hi: heights t, or functions of 0..1 along it."""
        F = lambda q, x: q(x) if callable(q) else q
        for sg in ((1, -1) if both else (1,)):
            top, base = [], []
            for i in range(n + 1):
                x = i / n; r = r0 + (r1 - r0) * x; end = 1 - pow_ * (abs(2 * x - 1) ** 6); a, b = F(lo, x), F(hi, x); mid, h = (a + b) / 2, (b - a) / 2 * end; T = [mid + h * (2 * j / m - 1) for j in range(m + 1)]
                P = [(self.skin(sg * r, t), self.normal(sg * r, t)) for t in T]; top.append([bm.verts.new(p + q * off) for p, q in P]); base.append((bm.verts.new(P[0][0] - P[0][1] * .004), bm.verts.new(P[-1][0] - P[-1][1] * .004)))
            fs = []
            for i in range(n):
                for j in range(m): fs.append(self.face(bm, (top[i][j], top[i + 1][j], top[i + 1][j + 1], top[i][j + 1]), mat))
                fs.append(self.face(bm, (base[i][0], base[i + 1][0], top[i + 1][0], top[i][0]), mat)); fs.append(self.face(bm, (top[i][-1], top[i + 1][-1], base[i + 1][1], base[i][1]), mat))
            for i in (0, n): fs.append(self.face(bm, [base[i][0], *top[i], base[i][1]], mat))
            self.outward([f for f in fs if f], self.normal(sg * (r0 + r1) / 2, F(lo, .5)))

    def outward(self, fs, n):
        fs[0].normal_update()
        for f in fs: f.normal_update()
        s = sum(f.normal.dot(n) * f.calc_area() for f in fs)
        if s < 0:
            for f in fs: f.normal_flip()

    def line(self, pts, w=.0045, mat=TRIM, lift=.0012, cut=None):
        """Shut line: a dark ribbon on the metal. pts: (point, normal)."""
        prev = None
        for i, (p, n) in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)][0] - pts[max(0, i - 1)][0]).normalized(); q = d.cross(n).normalized(); a, b = self.bm.verts.new(p + n * lift + q * w), self.bm.verts.new(p + n * lift - q * w)
            if prev:
                f = self.face(self.bm, (prev[0], a, b, prev[1]), mat)
                if f:
                    f.normal_update()
                    if f.normal.dot(n) < 0: f.normal_flip()
            prev = (a, b)

    def on(self, r, t): return self.skin(r, t), self.normal(r, t)

    def box(self, c, size, mat, bevel=.012, rot=None, bm=None):
        bm = bm or self.bm; r = bmesh.ops.create_cube(bm, size=1); vs = r['verts']; M = Matrix.Translation(Vector(c)) @ (rot or Matrix()) @ Matrix.Diagonal((*size, 1)); bmesh.ops.transform(bm, matrix=M, verts=vs); fs = list({f for v in vs for f in v.link_faces})
        if bevel: g = bmesh.ops.bevel(bm, geom=list({e for f in fs for e in f.edges}), offset=min(bevel, min(size) * .45), segments=2 if bevel >= .02 else 1, profile=.6, affect='EDGES'); fs = list({f for v in g['verts'] for f in v.link_faces} | {f for f in fs if f.is_valid})
        for f in fs: f.material_index = self.slots.index(mat) if bm is self.bm else 0; f.smooth = True

    def tube(self, pts, r, mat, seg=6):
        pts = [Vector(p) for p in pts]; prev = None
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(0, i - 1)]).normalized(); a = d.cross(Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((1, 0, 0))).normalized(); b = d.cross(a); ring = [self.bm.verts.new(p + (a * math.cos(q) + b * math.sin(q)) * r) for q in [2 * math.pi * k / seg for k in range(seg)]]
            if prev:
                for k in range(seg):
                    f = self.face(self.bm, (prev[k], prev[(k + 1) % seg], ring[(k + 1) % seg], ring[k]), mat); f.normal_update()
                    if f.normal.dot(f.calc_center_median() - (p + pts[i - 1]) / 2) < 0: f.normal_flip()
            else: self.face(self.bm, ring[::-1], mat)
            prev = ring
        self.face(self.bm, prev, mat)

    # ---- parts
    def shell(self):
        c = self.c; b = bmesh.new(); van = c.get('van'); NF, NS = 8, 16; R = [i / NF for i in range(NF)] + [1 + i / NS for i in range(NS)] + [2 + i / NF for i in range(NF + 1)]; T = [0, .09, .2, .34, .52, .66, .8, .9, .96, 1]
        ring = [r for r in R] + [-r for r in R[-2:0:-1]]; grid = [[b.verts.new(self.skin(r, t)) for r in ring] for t in T]; n = len(ring)
        for i in range(len(T) - 1):
            for j in range(n): f = b.faces.new((grid[i][j], grid[i][(j + 1) % n], grid[i + 1][(j + 1) % n], grid[i + 1][j])); f.material_index = 1 if i == 0 else 0
        b.faces.new(grid[0][::-1]).material_index = 1
        # lid: strips from the nose half ring to the tail half ring, by equal x
        top = grid[-1]; half = len(R); L = top[:half]; Rr = [top[0]] + top[:half - 2:-1]; nose = [(L[i], Rr[i]) for i in range(NF + NS + NF + 1)]
        cols = [.80, .50, 0]; prev = None
        for i in range(half):
            lv, rv = L[i], Rr[i] if i < half else None; row = [lv]
            if lv is not rv and i not in (0, half - 1):
                S = lv.co.x / (c['W'] * .895); row += [b.verts.new(self.lid(S * k, lv.co.y) if S > .05 else lv.co) for k in cols] + [b.verts.new(self.lid(-S * k, lv.co.y)) for k in cols[-2::-1]] + [rv]
            if prev:
                if len(prev) == 1: [b.faces.new((prev[0], row[k], row[k + 1])) for k in range(len(row) - 1)]
                elif len(row) == 1: [b.faces.new((prev[k], row[0], prev[k + 1])) for k in range(len(prev) - 1)]
                else: [b.faces.new((prev[k], row[k], row[k + 1], prev[k + 1])) for k in range(len(row) - 1)]
            prev = row
        bmesh.ops.recalc_face_normals(b, faces=b.faces); me = bpy.data.meshes.new('shell'); b.to_mesh(me); b.free(); o = bpy.data.objects.new('shell', me); bpy.context.collection.objects.link(o); me.materials.append(bpy.data.materials.new('a')); me.materials.append(bpy.data.materials.new('b'))
        cut = bmesh.new()                                                            # wheel arches, and the load bed of the pickup
        for y in c['axles']:
            for s in (-1, 1):
                bmesh.ops.create_cone(cut, cap_ends=True, segments=32, radius1=c['r'], radius2=c['r'], depth=.72, matrix=Matrix.Translation((s * .92, y, c['az'])) @ Matrix.Rotation(math.pi / 2, 4, 'Y'))
        if 'bed' in c:
            y0, y1 = c['bed']; bmesh.ops.create_cube(cut, size=1, matrix=Matrix.Translation((0, (y0 + y1) / 2, 1.06)) @ Matrix.Diagonal((c['W'] * 1.62, y1 - y0, .86, 1)))
        for f in cut.faces: f.material_index = 1
        cm = bpy.data.meshes.new('cut'); cut.to_mesh(cm); cut.free(); cm.materials.append(me.materials[0]); cm.materials.append(me.materials[1]); co = bpy.data.objects.new('cut', cm); bpy.context.collection.objects.link(co)
        m = o.modifiers.new('b', 'BOOLEAN'); m.object = co; m.operation = 'DIFFERENCE'; m.solver = 'EXACT'; m.use_self = True; bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier='b')
        b = bmesh.new(); b.from_mesh(o.data)
        dead = [f for f in b.faces if f.material_index == 0 and f.normal.z > .5 and c['gh'][3] + (.30 if c['deck'] else .12) < f.calc_center_median().y < c['gh'][0] - .16 and abs(f.calc_center_median().x) < c['gh'][6] - .05 and f.calc_center_median().z > c['gh'][4] - .06]   # hidden under the cabin
        bmesh.ops.delete(b, geom=dead, context='FACES'); self.bed_faces = [i for i, f in enumerate(b.faces)]
        b.verts.index_update(); V = [self.bm.verts.new(v.co) for v in b.verts]
        for f in b.faces:
            g = self.face(self.bm, [V[v.index] for v in f.verts], TRIM if f.material_index else PAINT)
        b.free(); bpy.data.objects.remove(o); bpy.data.objects.remove(co)
        for y in c['axles']:                                                         # rolled arch lips
            for s in (-1, 1):
                prev = None
                for i in range(19):
                    a = math.radians(-8 + 196 * i / 18); ring = []
                    for rr, out in ((c['r'] - .004, -.05), (c['r'] - .004, .006), (c['r'] + .008, .012), (c['r'] + .026, .009), (c['r'] + .040, -.001)):
                        z = c['az'] + rr * math.sin(a); r, t = self.at_z(y + rr * math.cos(a), max(c['sill'] + .002, z)); p = self.skin(r, t); ring.append(self.bm.verts.new((s * (p.x + out), y + rr * math.cos(a), max(c['sill'] - .004, z))))
                    if prev: self.outward([q for q in [self.face(self.bm, (prev[k], prev[k + 1], ring[k + 1], ring[k]), PAINT if not self.name in ('Car_SUV', 'Car_Pickup') else TRIM) for k in range(4)] if q], Vector((s, 0, -.2 * math.sin(a))))
                    prev = ring

    def cabin(self):
        c = self.c; f0, f1, r1, r0, zb, zr, wb, wr = c['gh']; zb -= .035; van = c.get('van'); d = .20 if not van else .16
        T = [0, .10, .32, .55, .76, .895, .955, 1]; FS = [0, .30, .58, .80, .90, .965]; cp = c['c']; e = 2.4
        def ring(t):
            k = t + .04 * math.sin(math.pi * t); w = wb + (wr - wb) * t + .028 * math.sin(math.pi * t) - (.022 if t == 1 else .006 if t > .95 else 0); z = zb + (zr - zb) * (t if t < .95 else .955 if t < 1 else .985); yf, yr = f0 + (f1 - f0) * k, r0 + (r1 - r0) * k; P = []
            for s in FS: P.append((s * w, yf - d * (1 - (1 - s ** e) ** (1 / e)), z))
            a, b = yf - d, yr + d * .8; P.append((w, a, z)); q = a - .045; end = b + cp[0] + (cp[1] - cp[0]) * t; P.append((w, q, z)); ys = []
            for y, h in c['pillars']: ys += [y + h, y - h]
            if not c['pillars'] and end < q - 1: ys = []
            P += [(w, min(q - .02 * (i + 1), y), z) for i, y in enumerate(ys)]
            if van: end = b + .3
            P.append((w, end, z)); P.append((w, b, z))
            for s in FS[::-1]: P.append((s * w, yr + d * .8 * (1 - (1 - s ** e) ** (1 / e)), z))
            return P
        self.walls = []; rows = [ring(t) for t in T]; n = len(rows[0]); nf = len(FS); V = {}; panes = {}
        for sg in (1, -1):
            for i, row in enumerate(rows):
                for j, p in enumerate(row): V[sg, i, j] = V[1, i, j] if sg < 0 and p[0] == 0 else self.bm.verts.new((p[0] * sg, p[1], p[2]))
            side = list(range(nf + 1, n - nf - 2))                                     # columns that carry side glass (every other one is a pillar)
            for i in range(len(T) - 1):
                for j in range(n - 1):
                    q = (V[sg, i, j], V[sg, i, j + 1], V[sg, i + 1, j + 1], V[sg, i + 1, j]); win = 1 <= i <= 4; key = None
                    if win and j < 4: key = 'front'
                    elif win and j >= n - 5 and not van: key = 'back'
                    elif win and j in side and (j - side[0]) % 2 == 0 and not (van and j > side[0]): key = (sg, j)
                    pillar = win and j in side and (j - side[0]) % 2 == 1 and not van
                    f = self.face(self.bm, q[::-1] if sg > 0 else q, GLASS if key else TRIM if pillar else PAINT)
                    self.walls.append(f)
                    if key: panes.setdefault(key, []).append(f)
        # roof: quads between the windscreen edge and the tail edge
        top = len(T) - 1; mid = list(range(nf, n - nf)); m = len(mid)
        def roof(s, j):
            """s: column of FS (nf = roof edge); j: 0..m-1 from front to back."""
            a, b = Vector(rows[top][s] if s < nf else rows[top][nf]), Vector(rows[top][n - 1 - s] if s < nf else rows[top][n - nf - 1]); sy = [rows[top][k][1] for k in mid]; v = (sy[0] - sy[j]) / (sy[0] - sy[-1]); p = a.lerp(b, v); u = (FS + [1])[s]
            p.z += .040 * (1 - u ** 2.2) * min(1, math.sin(math.pi * min(1, max(0, .06 + v * .88))) * 1.7) + .015 * math.sin(math.pi * v); return p
        for sg in (1, -1):
            G = {}
            for s in range(nf + 1):
                for j in range(m):
                    if s == nf: G[s, j] = V[sg, top, mid[j]]
                    elif j == 0: G[s, j] = V[sg, top, s]
                    elif j == m - 1: G[s, j] = V[sg, top, n - 1 - s]
                    elif s == 0 and sg < 0: G[s, j] = self._ridge[j]
                    else: G[s, j] = self.bm.verts.new(Vector((sg, 1, 1)) * roof(s, j))
            self._ridge = {j: G[0, j] for j in range(m)}
            fs = [self.face(self.bm, (G[s, j], G[s + 1, j], G[s + 1, j + 1], G[s, j + 1]), PAINT) for s in range(nf) for j in range(m - 1)]; self.outward([f for f in fs if f], Vector((0, 0, 1)))
        # lining: the inside of every pillar and rail, seen in first person
        paint = [f for f in self.walls if f and f.is_valid and f.material_index in (0, 1) and f.calc_center_median().z > c['gh'][4] - .02]
        new = bmesh.ops.duplicate(self.bm, geom=paint)['geom']; nv = [g for g in new if isinstance(g, bmesh.types.BMVert)]; mid_y = (f1 + r1) / 2
        for v in nv: v.co.x -= math.copysign(.022, v.co.x) if abs(v.co.x) > .03 else 0; v.co.y += -.02 if v.co.y > mid_y else .02
        for f in new:
            if isinstance(f, bmesh.types.BMFace): f.normal_flip(); f.material_index = self.slots.index(INTERIOR)
        for fs in panes.values():
            fs = [f for f in fs if f and f.is_valid]; g = bmesh.ops.inset_region(self.bm, faces=fs, thickness=.013, depth=-.005, use_even_offset=True, use_boundary=True)
            for f in g['faces']: f.material_index = self.slots.index(TRIM)
        self.ring, self.T = ring, T

    def lines(self):
        c = self.c; low = .13
        for sg in (1, -1):
            for y, lean in c['doors']:
                P = []
                for i in range(15):
                    t = low + (.985 - low) * i / 14; yy = y
                    if lean: q = self.skin(self.flank(y, t), t).z; dy = c['axles'][1]; rr = c['r'] + .055; dz = q - c['az']; yy = max(y, dy + math.sqrt(max(0, rr * rr - dz * dz))) if abs(dz) < rr else y
                    P.append(self.on(sg * self.flank(yy, t), t))
                self.line(P)
            ys = [d[0] for d in c['doors']]; end = ys[-1] if not c['doors'][-1][1] else c['axles'][1] + c['r'] + .06
            self.line([self.on(sg * self.flank(ys[0] + (end - ys[0]) * i / 12, low), low) for i in range(13)])
            hy = [(a + b) / 2 for a, b in zip(ys, ys[1:])]
            for a, b in zip(ys, ys[1:]):                                              # handles
                y = b + .17 if not c.get('van') or a > 1 else b + .2; r = self.flank(y, .80); p, q = self.on(sg * r, .80); self.box(p + q * .004, (.02, .20, .045), TRIM, .008); self.box(p + q * .022, (.018, .185, .026), PAINT if self.name != 'Car_DeliveryVan' else TRIM, .008)
            if c['hood']:
                y0, y1 = c['hood']; W = c['W'] * .895; N = lambda s, y: (self.lid(s, y), Vector((0, 0, 1)))
                self.line([N(sg * (.90 - .10 * (i / 12) ** 3), y0 + (y1 - y0) * i / 12) for i in range(13)], lift=.003); self.line([N(sg * .80 * i / 8, y1 + .055 * (1 - (i / 8) ** 2)) for i in range(9)], lift=.004)
            if c['deck']:
                y0, y1 = c['deck']; N = lambda s, y: (self.lid(s, y), Vector((0, 0, 1))); self.line([N(sg * .84, y0 + (y1 - y0) * i / 8) for i in range(9)], lift=.003)
            if not c.get('bed'):                                                         # boot lid or tailgate on the tail
                self.line([self.on(sg * 2.44, .40 + .58 * i / 8) for i in range(9)]); self.line([self.on(sg * (2.44 + .56 * i / 6), .40) for i in range(7)])
            else: self.line([self.on(sg * 2.36, .30 + .68 * i / 8) for i in range(9)])
        if c.get('van'):                                                                  # sliding door, its rail and the rear doors
            for sg in (1, -1):
                for y in (.52, -.70): self.line([(Vector((sg * (self.gx(z) + .001), y, z)), Vector((sg, 0, 0))) for z in [1.06 + .96 * i / 6 for i in range(7)]])
                self.line([self.on(sg * self.flank(-.72 - 1.2 * i / 8, .93), .93) for i in range(9)], w=.012)
            self.line([(Vector((0, self.gy(z) - .001, z)), Vector((0, -1, 0))) for z in [1.05 + .98 * i / 6 for i in range(7)]])

    def gx(self, z): zb, zr = self.c['gh'][4] - .035, self.c['gh'][5]; return self.ring(max(0, min(.94, (z - zb) / (zr - zb))))[8][0]
    def gy(self, z): zb, zr = self.c['gh'][4] - .035, self.c['gh'][5]; return self.ring(max(0, min(.94, (z - zb) / (zr - zb))))[-1][1]

    def details(self):
        c = self.c; n = self.name; b = self.bm; H, L_, R_ = self.lights['Car_Headlights'], self.lights['Car_Taillights'], self.lights['Car_ReverseLights']; tall = n in ('Car_SUV', 'Car_Pickup', 'Car_DeliveryVan')
        # lamps
        r0, r1 = (.36, .93) if n != 'Car_SportsCoupe' else (.40, .98); lo, hi = (lambda x: .655 + .055 * x, lambda x: .80 + .035 * x) if not tall else (lambda x: .66 + .02 * x, lambda x: .84 + .01 * x)
        self.plate(b, r0, r1, lambda x: lo(x) - .012, lambda x: hi(x) + .012, TRIM, .004, 8, 1, .25); self.plate(b, r0 + .28, r1 - .03, lambda x: lo(.3 + .7 * x) + .008, lambda x: hi(.3 + .7 * x) - .008, GLASS, .007, 5, 1, .3)
        self.plate(H, r0 + .02, r0 + .27, lambda x: lo(.4 * x) + .008, lambda x: hi(.4 * x) - .008, WHITE, .009, 5, 1, .3); self.plate(H, r0 + .30, r1 - .05, lambda x: lo(.3 + .7 * x) + .012, lambda x: lo(.3 + .7 * x) + .034, WHITE, .009, 5, 1, .3)
        a, z = (2.10, 2.55) if not tall else (2.14, 2.36); lo, hi = (lambda x: .70 - .0 * x, lambda x: .85 - .02 * x) if not tall else (lambda x: .60, lambda x: .90)
        self.plate(b, a - .01, z + .01, lambda x: lo(x) - .014, lambda x: hi(x) + .014, TRIM, .004, 7, 1, .25); k = .72; self.plate(L_, a, a + (z - a) * k, lo, hi, WHITE, .010, 6, 1, .2); self.plate(R_, a + (z - a) * (k + .04), z, lo, hi, WHITE, .010, 3, 1, .2)
        # face: grille, intake, plate, badge
        g0, g1 = (.62, .80) if not tall else (.58, .84)
        if n == 'Car_SportsCoupe': self.plate(b, -.62, .62, lambda x: .16, lambda x: .42, TRIM, .013, 10, 3, .35, both=False); [self.plate(b, .70, .90, .18, .40, TRIM, .005, 4, 1, .3)]
        else:
            self.plate(b, -.33, .33, lambda x: g0 - .015, lambda x: g1 + .012, CHROME, .006, 8, 1, .12, both=False); self.plate(b, -.315, .315, g0, g1, TRIM, .010, 8, 1, .12, both=False)
            for i in range(1, 4 if not tall else 5): t = g0 + (g1 - g0) * i / (4 if not tall else 5); self.plate(b, -.30, .30, t - .008, t + .008, CHROME if n in ('Car_Sedan', 'Car_Pickup') else TRIM, .017, 6, 1, 0, both=False)
            self.plate(b, -.50, .50, .13, .34, TRIM, .013, 10, 3, .3, both=False); self.plate(b, .66, .86, .16, .33, TRIM, .005, 4, 1, .3); self.plate(H, .72, .80, .20, .28, WHITE, .009, 3, 1, .3)
        p, q = self.on(0, .72 if n != 'Car_SportsCoupe' else .70)
        ring = bmesh.ops.create_cone(b, cap_ends=True, segments=16, radius1=.048, radius2=.042, depth=.014, matrix=Matrix.Translation(p + q * .022) @ q.to_track_quat('Z', 'Y').to_matrix().to_4x4()); [setattr(f, 'material_index', self.slots.index(CHROME)) for v in ring['verts'] for f in v.link_faces]
        for s, t in ((0, .44 if n != 'Car_SportsCoupe' else .5), (3, .60 if n not in ('Car_Pickup',) else .22)):
            p, q = self.on(s, t); self.box(p + q * .012, (.54, .018, .125), TRIM, .004); self.box(p + q * .018, (.52, .018, .108), WHITE, .003)
        self.plate(b, 2.35, 3.0, .10, .30, TRIM, .013, 8, 3, .1)                    # rear valance, left and right half
        if n == 'Car_Sedan': self.plate(b, 2.60, 3.0, .775, .80, CHROME, .008, 5, 1, 0)
        for x in ((-.52, .52) if n in ('Car_SportsCoupe',) else (-.5,)):
            y = c['L'][0] + .02; self.tube([(x, y + .22, .265), (x, y - .015, .265)], .038 if n == 'Car_SportsCoupe' else .028, CHROME, 10)
        # mirrors, wipers, aerial
        f0, zb, wb = c['gh'][0], c['gh'][4], c['gh'][6]; my = f0 - .36 if not c.get('van') else 1.56; k = 1.5 if c.get('van') else 1.1 if tall else 1
        for sg in (1, -1):
            x = sg * (wb + .005); self.box((x + sg * .055, my, zb + .055), (.14, .05, .035), TRIM, .012); M = Matrix.Rotation(sg * .12, 4, 'Z'); cx = Vector((x + sg * .165, my + .01, zb + .10 * k)); self.box(cx, (.175, .10, .115 * k), PAINT if not c.get('van') else TRIM, .035, M); self.box(cx + Vector((0, -.052, 0)), (.145, .012, .09 * k), CHROME, .004, M)
        for x0, x1 in ((-.60, -.05), (.02, .57)):
            t = .13; R = self.ring(.12); g = lambda x, t: self.windscreen(x, t); self.tube([g(x0, .10) + Vector((0, .012, .004)), g(x1, .15) + Vector((0, .012, .004))], .007, TRIM, 4)
        roofz = c['gh'][5] + .03; ry = c['gh'][2]
        if not c.get('van') and n != 'Car_Pickup': self.box((0, ry + .20, roofz + .012), (.030, .13, .045), PAINT, .012, Matrix.Rotation(-.12, 4, 'X'))
        # model specials
        if n == 'Car_Hatchback': self.box((0, ry - .03, c['gh'][5] - .012), (1.10, .24, .035), PAINT, .014, Matrix.Rotation(.10, 4, 'X'))
        if n == 'Car_SportsCoupe':
            for x in (-.50, .50): self.box((x, -1.95, .97), (.03, .13, .17), TRIM, .008)
            self.box((0, -1.99, 1.06), (1.52, .25, .03), PAINT, .012, Matrix.Rotation(.08, 4, 'X')); [self.box((x, -1.99, 1.05), (.018, .28, .11), TRIM, .006) for x in (-.765, .765)]
            for x in (-.33, .33): P = self.lid(x / (c['W'] * .895), 1.30); self.box(P + Vector((0, 0, .001)), (.24, .13, .010), TRIM, .004, Matrix.Rotation(-.10, 4, 'X'))
            for sg in (1, -1): y = -.86; p, q = self.on(sg * self.flank(y, .60), .60); self.box(p, (.018, .22, .15), TRIM, .008)
            self.plate(b, -.80, .80, .015, .075, TRIM, .045, 12, 1, 0, both=False)
        if n == 'Car_SUV':
            for sg in (1, -1): self.tube([(sg * .60, .42, roofz - .03), (sg * .60, .32, roofz + .045), (sg * .60, -1.70, roofz + .045), (sg * .60, -1.82, roofz - .03)], .017, CHROME, 6)
            y = c['L'][0] - .05; M = Matrix.Translation((0, y - .065, 1.00)) @ Matrix.Rotation(math.pi / 2, 4, 'X')
            for r, h, m in ((.345, .19, RUBBER), (.315, .20, TRIM), (.235, .215, CHROME)):
                g = bmesh.ops.create_cone(b, cap_ends=True, segments=24, radius1=r, radius2=r, depth=h, matrix=M)['verts']; fs = {f for v in g for f in v.link_faces}
                for f in fs: f.material_index = self.slots.index(m)
                bmesh.ops.bevel(b, geom=[e for e in {e for f in fs for e in f.edges} if len(e.link_faces) == 2 and e.calc_face_angle(0) > 1], offset=.03 if m == RUBBER else .012, segments=2, affect='EDGES', material=-1)
            for sg in (1, -1): self.tube([(sg * .93, .92, .30), (sg * .97, .84, .29), (sg * .97, -.80, .29), (sg * .93, -.88, .30)], .035, TRIM, 8)
        if n == 'Car_Pickup':
            y0, y1 = c['bed']; W = c['W']
            for i in range(9): self.box((-.62 + i * .155, (y0 + y1) / 2, .636), (.075, y1 - y0 - .04, .014), TRIM, .004)
            for sg in (1, -1): self.box((sg * (W * .855), (y0 + y1) / 2, 1.055), (.105, y1 - y0 - .06, .022), TRIM, .008); self.box((sg * .70, c['axles'][1], .75), (.16, .86, .25), TRIM, .06)
            self.tube([(-.70, y1 - .10, 1.05), (-.66, y1 - .06, 1.60), (-.58, y1 - .05, 1.665), (.58, y1 - .05, 1.665), (.66, y1 - .06, 1.60), (.70, y1 - .10, 1.05)], .028, TRIM, 8)
            for sg in (1, -1): self.tube([(sg * .93, .95, .32), (sg * .97, .87, .31), (sg * .97, -.36, .31), (sg * .93, -.44, .32)], .035, TRIM, 8)
        if c.get('van'):
            for sg in (1, -1): self.plate(b, self.flank(1.10, .42), self.flank(-1.05, .42), .37, .47, TRIM, .010, 10, 1, .15)

    def windscreen(self, x, t):
        P = self.ring(t)[:6]; ax = abs(x)
        for a, b in zip(P, P[1:]):
            if a[0] <= ax <= b[0]: k = (ax - a[0]) / (b[0] - a[0]); return Vector((x, a[1] + (b[1] - a[1]) * k, a[2]))
        return Vector((x, P[-1][1], P[-1][2]))

    def cockpit(self):
        """Seats, dash and gauges of the first-generation car: the first-person view depends on them."""
        old.reset_scene(); mats = old.get_common_materials(); o = getattr(old, self.c['old'])(mats); me = o.data; names = [m.name for m in me.materials]; b = bmesh.new(); b.from_mesh(me); b.transform(o.matrix_world); seen = set(); c = self.c; f0, f1, r1, r0, zb, zr, wb, wr = c['gh']; keep = 0
        for f in b.faces:
            if f in seen: continue
            isl, stack = [], [f]; seen.add(f)
            while stack:
                q = stack.pop(); isl.append(q)
                for e in q.edges:
                    for g in e.link_faces:
                        if g not in seen: seen.add(g); stack.append(g)
            vs = {v for q in isl for v in q.verts}; X = max(abs(v.co.x) for v in vs); Y = [v.co.y for v in vs]; Z = [v.co.z for v in vs]; mat = names[isl[0].material_index]; inside = lambda v: self.inside(v.co)
            if mat not in (INTERIOR, CHROME, TRIM, WHITE) or min(Z) < .33 and mat != INTERIOR or min(Y) < r0 or max(Y) > f0 or X > .80: continue
            if max(Z) - min(Z) < .06 and X > .5 and max(Y) - min(Y) > .8 and min(Z) > zb + .2: continue      # old headliner; the new roof has its own
            if (mat != INTERIOR or min(Z) > zb + .12) and not all(inside(v) for v in vs): continue
            M = {}
            for v in vs:
                p = v.co.copy()
                if p.z > zb: lim = self.width(p.z) - .05; p.x = max(-lim, min(lim, p.x)); p.z = min(p.z, zr - .03); p.y = min(p.y, self.windscreen(p.x, max(0, min(.94, (p.z - zb + .035) / (zr - zb + .035)))).y - .05)
                else: p.x = max(-c['W'] * .86, min(c['W'] * .86, p.x))
                M[v] = self.bm.verts.new(p)
            for q in isl: g = self.face(self.bm, [M[v] for v in q.verts], names[q.material_index]); keep += 1
        b.free(); old.reset_scene(); return keep

    def width(self, z): zb, zr = self.c['gh'][4] - .035, self.c['gh'][5]; return self.ring(max(0, min(.94, (z - zb) / (zr - zb))))[8][0]
    def inside(self, p):
        f0, f1, r1, r0, zb, zr, wb, wr = self.c['gh']; t = max(0, min(1, (p.z - zb) / (zr - zb))); return abs(p.x) < wb + (wr - wb) * t - .03 and r0 + (r1 - r0) * t + .05 < p.y < f0 + (f1 - f0) * t - .06 and p.z < zr - .02 and p.z > .33

    def headliner(self):
        P = self.ring(.93); q = [(x * .97, y - (.03 if i < 7 else -.03), z - .012) for i, (x, y, z) in enumerate(P)]; vs = [self.bm.verts.new(p) for p in q] + [self.bm.verts.new((-x, y, z)) for x, y, z in q[-2:0:-1]]; f = self.face(self.bm, vs, INTERIOR); f.normal_update()
        if f.normal.z > 0: f.normal_flip()

    def finish(self):
        old.get_common_materials()                                                       # named colours travel in the FBX; the library reads them
        def mesh(bm, name, slots):
            uv = bm.loops.layers.uv.verify(); bm.normal_update()
            for f in bm.faces:
                n = f.normal; a = (abs(n.x), abs(n.y), abs(n.z)); i = a.index(max(a))
                for l in f.loops: p = l.vert.co; l[uv].uv = ((p.y, p.z), (p.x, p.z), (p.x, p.y))[i]
            for e in bm.edges: e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(38) and e.link_faces[0].material_index == e.link_faces[1].material_index
            bm.faces.sort(key=lambda f: f.material_index)                                 # Unity numbers submeshes by first use
            me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); [me.materials.append(bpy.data.materials.get(s) or bpy.data.materials.new(s)) for s in slots]; o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
            bpy.context.view_layer.objects.active = o; m = o.modifiers.new('w', 'WEIGHTED_NORMAL'); m.keep_sharp = True; m.weight = 60; bpy.ops.object.modifier_apply(modifier='w'); me.calc_loop_triangles(); return o
        body = mesh(self.bm, self.name, self.slots); out = [body]
        for n, s in (('Car_Headlights', 'Headlight'), ('Car_Taillights', 'Taillight'), ('Car_ReverseLights', 'ReverseLight')): o = mesh(self.lights[n], n, [s]); o.parent = body; out.append(o)
        return out


def build(name):
    c = Car(name); c.ring = None; probe = bmesh.new(); real = c.bm; c.bm = probe; probe.loops.layers.uv.new('UVMap'); c.cabin(); probe.free(); c.bm = real   # the ring function is needed first
    k = c.cockpit(); c.shell(); c.cabin(); c.headliner(); c.lines(); c.details(); return c.finish(), k


def order_faces(me):
    """Sort polygons by material slot and keep their corner normals."""
    b = bmesh.new(); n = [tuple(c.vector) for c in me.corner_normals]; b.from_mesh(me); k = b.loops.layers.float_vector.new('n')
    for f in b.faces:
        for l in f.loops: l[k] = n[l.index]
    b.faces.sort(key=lambda f: f.material_index); b.to_mesh(me); b.free(); a = me.attributes['n']; v = [tuple(d.vector) for d in a.data]; me.attributes.remove(a); me.normals_split_custom_set(v)


def customer_car(objs):
    """The workshop customer's car: the sedan body and its lamps as one mesh inside the existing model, wheels untouched."""
    path = os.path.join(HERE, '../../Assets/GRIDROAM/Resources/OurWorldLife/OW_CustomerCar.fbx'); have = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=path); new = [o for o in bpy.data.objects if o not in have]
    host = next(o for o in new if o.type == 'MESH' and not o.name.startswith('Wheel')); slots = [m.name.split('.')[0] for m in host.data.materials]; b = bmesh.new(); inv = host.matrix_world.inverted()
    host.data.materials.clear(); [host.data.materials.append(bpy.data.materials.get(n) or bpy.data.materials.new(n)) for n in slots]; bpy.ops.object.select_all(action='DESELECT')
    copies = []
    for o in objs:
        k = o.copy(); k.data = o.data.copy(); k.parent = None; bpy.context.collection.objects.link(k); k.select_set(True); copies.append(k)
    bpy.context.view_layer.objects.active = copies[0]; bpy.ops.object.join(); j = copies[0]; me = j.data; idx = [slots.index(m.name.split('.')[0]) for m in me.materials]; P = [idx[p.material_index] for p in me.polygons]; me.transform(inv); me.materials.clear(); [me.materials.append(m) for m in host.data.materials]
    for p, i in zip(me.polygons, P): p.material_index = i
    name = host.data.name; host.data.name = 'old'; host.data = me; me.name = name; bpy.data.objects.remove(j)
    order_faces(me); W = {o: o.matrix_world.copy() for o in new}                      # stand the parts up again: the file stores them lying on their back
    for o in new:
        if o.type == 'EMPTY': o.matrix_world = Matrix(); continue
        o.data.transform(W[o].to_3x3().to_4x4()); o.matrix_parent_inverse = Matrix(); o.matrix_basis = Matrix.Translation(W[o].translation); bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in new]
    for o in new:
        for s in o.material_slots:
            if s.material.name[-4:-3] == '.' and bpy.data.materials.get(s.material.name[:-4]): s.material = bpy.data.materials[s.material.name[:-4]]
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, 'OW_CustomerCar.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False)


if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--') + 1:]; out = os.path.abspath(a[0]); os.makedirs(out, exist_ok=True)
    for n in a[1:] or CARS:
        objs, k = build(n); print('CAR', n, 'tris', [len(o.data.loop_triangles) for o in objs], 'cockpit faces', k)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, 'blend_sources', n.lower() + '_v2.blend'), compress=True)
        bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs]; bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.export_scene.fbx(filepath=os.path.join(out, n + '.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False)
        if n == 'Car_Sedan': customer_car(objs)
