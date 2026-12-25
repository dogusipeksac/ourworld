"""Police car, motorcycle, farm tractor and bicycle, second generation.
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python scripts/blender/generate_vehicles_v2.py -- <output folder> [police moto tractor bicycle]
Nose at +y, z up. Part names, pivots, material names, rider pegs, grips and seat are what the game code reads: keep them."""
import math, os, sys
import bpy, bmesh
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); LIFE = os.path.join(HERE, '../../Assets/GRIDROAM/Resources/OurWorldLife')
import generate_cars_v2 as cars
V3 = Vector; pi = math.pi
COL = dict(OW_BikePaint=(.64, .13, .08, .22, .38), OW_Chrome=(.86, .88, .90, .14, .94), OW_SteelDark=(.16, .17, .19, .44, .7), OW_TireRubber=(.10, .10, .11, .86, 0), OW_LeatherDark=(.10, .07, .05, .45, 0), OW_HeadlightGlow=(1, .93, .74, .12, 0),
           OW_TailGlow=(.95, .12, .10, .16, 0), OW_TractorRed=(.76, .11, .09, .28, .18), OW_StoneWhite=(.92, .90, .85, .4, .04), OW_SafetyYellow=(.90, .70, .14, .3, .18))


def material(n, over=None):
    m = bpy.data.materials.get(n) or bpy.data.materials.new(n); c = (over or {}).get(n) or COL.get(n)
    if c:
        m.use_nodes = True; b = next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = (*c[:3], 1); b.inputs['Roughness'].default_value = c[3]; b.inputs['Metallic'].default_value = c[4]
    return m


def smooth(pts, n):
    """Catmull-Rom through the points, n pieces per span."""
    P = [V3(p) for p in pts]; out = []
    if n < 2 or len(P) < 3: return P
    for i in range(len(P) - 1):
        a, b, c, d = P[max(0, i - 1)], P[i], P[i + 1], P[min(len(P) - 1, i + 2)]
        for k in range(n): t = k / n; out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out + [P[-1]]


class B:
    """Closed solids only, so that the outside is never a guess."""
    Q = 1      # below 1: fewer sides on tubes and turned parts
    def __init__(s, name, mats, pivot=(0, 0, 0)): s.name, s.mats, s.pivot, s.bm, s.M = name, mats, V3(pivot), bmesh.new(), Matrix()

    def solid(s, rings, mat, loop=False, close=True):
        """rings: lists of points; loop joins the last ring to the first."""
        R = [[s.bm.verts.new(s.M @ V3(p)) for p in r] for r in rings]; n = len(R[0]); fs = []; m = s.mats.index(mat)
        for a, b in zip(R, R[1:] + ([R[0]] if loop else [])):
            for i in range(n if close else n - 1):
                q = [a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]]; fs.append(s.bm.faces.new(q))
        if not loop: fs += [s.bm.faces.new(R[0]), s.bm.faces.new(R[-1])]
        for f in fs: f.material_index = m; f.smooth = True
        bmesh.ops.recalc_face_normals(s.bm, faces=fs); return fs

    def body(s, st, mat, n=16, axis='y'):
        """Loft along y: stations (y, half width, z centre, up, down[, exponent[, x centre]])."""
        rings = []
        for q in st:
            y, w, z, up, dn = q[:5]; e = q[5] if len(q) > 5 else 2.3; x0 = q[6] if len(q) > 6 else 0; r = []
            for i in range(n): a = 2 * pi * (i + .5) / n; c, d = math.cos(a), math.sin(a); r.append((x0 + w * math.copysign(abs(c) ** (2 / e), c), y, z + (up if d > 0 else dn) * math.copysign(abs(d) ** (2 / e), d)))
            rings.append(r)
        return s.solid(rings, mat)

    def tube(s, pts, r, mat, seg=8, sub=0, flat=1):
        big = max(r) if isinstance(r, (list, tuple)) else r; seg = min(seg, 4 if big < .005 else 5 if big < .009 else 6 if big < .017 else 8 if big < .03 else seg); seg = max(4, round(seg * s.Q)); P = smooth(pts, min(sub, 3 if s.Q == 1 else 2)); N = len(P); r = r if isinstance(r, (list, tuple)) else [r] * 2; up = None; rings = []
        for i, p in enumerate(P):
            d = (P[min(i + 1, N - 1)] - P[max(0, i - 1)]).normalized()
            if up is None: up = V3((0, 0, 1)) if abs(d.z) < .9 else V3((0, 1, 0))
            a = d.cross(up).normalized(); up = a.cross(d).normalized(); t = i / (N - 1) * (len(r) - 1); k = min(int(t), len(r) - 2); q = r[k] + (r[k + 1] - r[k]) * (t - k); rings.append([p + a * math.cos(2 * pi * j / seg) * q * flat + up * math.sin(2 * pi * j / seg) * q for j in range(seg)])
        return s.solid(rings, mat)

    def lathe(s, prof, at, axis, mat, seg=20, loop=False, a0=0):
        """prof: (along axis, radius). loop: the profile itself is closed (tyres, rims)."""
        R_ = max(q[1] for q in prof); seg = min(seg, 6 if R_ < .012 else 8 if R_ < .024 else 10 if R_ < .035 else 14 if R_ < .06 else 18 if R_ < .11 else seg); seg = max(5, round(seg * s.Q)) if R_ < .3 else seg; ax = V3(axis).normalized(); u = ax.cross(V3((0, 0, 1)) if abs(ax.z) < .9 else V3((0, 1, 0))).normalized(); v = ax.cross(u); at = V3(at)
        return s.solid([[at + ax * h + (u * math.cos(a0 + 2 * pi * i / seg) + v * math.sin(a0 + 2 * pi * i / seg)) * max(r, .0004) for i in range(seg)] for h, r in prof], mat, loop)

    def box(s, c, size, mat, bevel=.006, rot=None, seg=1):
        r = bmesh.ops.create_cube(s.bm, size=1); fs = list({f for v in r['verts'] for f in v.link_faces}); bmesh.ops.transform(s.bm, matrix=s.M @ Matrix.Translation(V3(c)) @ (rot.to_4x4() if rot else Matrix()) @ Matrix.Diagonal((*size, 1)), verts=r['verts'])
        if bevel and sorted(size)[0] > .012 and sorted(size)[1] > .02: g = bmesh.ops.bevel(s.bm, geom=list({e for f in fs for e in f.edges}), offset=min(bevel, min(size) * .45), segments=seg, profile=.5, affect='EDGES'); fs = [f for f in set(g['faces']) | {f for f in fs if f.is_valid}]; fs = list({f for q in fs for v in q.verts for f in v.link_faces})
        for f in fs: f.material_index = s.mats.index(mat); f.smooth = True

    def slab(s, poly, x0, x1, mat, inset=.004):
        """Side view polygon (y, z) with a softened rim, from x0 to x1."""
        c = V3((0, sum(p[0] for p in poly) / len(poly), sum(p[1] for p in poly) / len(poly))); sg = 1 if x1 > x0 else -1; L = max((V3((0, *p)) - c).length for p in poly); k = 1 - inset / L * 1.6
        ring = lambda x, k: [(x, c.y + (p[0] - c.y) * k, c.z + (p[1] - c.z) * k) for p in poly]
        return s.solid([ring(x0, k), ring(x0 + sg * inset, 1), ring(x1 - sg * inset, 1), ring(x1, k)], mat)

    def fender(s, at, prof, a0, a1, mat, seg=16, th=.004):
        """Mudguard round the x axis. prof: (x, radius) from side to side; angles in degrees, 0 = forwards, 90 = up."""
        at = V3(at); sec = list(prof) + [(x * .97, r - th) for x, r in prof[::-1]]
        return s.solid([[at + V3((x, math.cos(a) * r, math.sin(a) * r)) for x, r in sec] for a in [math.radians(a0 + (a1 - a0) * i / seg) for i in range(seg + 1)]], mat)

    def sym(s, f):
        for g in (-1, 1): f(g)

    def done(s, over=None, deg=40, weight=True):
        bm = s.bm; bmesh.ops.transform(bm, matrix=Matrix.Translation(-s.pivot), verts=bm.verts); bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges); uv = bm.loops.layers.uv.verify(); bm.normal_update()
        for f in bm.faces:
            n = f.normal; a = (abs(n.x), abs(n.y), abs(n.z)); i = a.index(max(a))
            for l in f.loops: p = l.vert.co; l[uv].uv = ((p.y, p.z), (p.x, p.z), (p.x, p.y))[i]
        for e in bm.edges: e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(deg) and e.link_faces[0].material_index == e.link_faces[1].material_index
        bm.faces.sort(key=lambda f: f.material_index); used = sorted({f.material_index for f in bm.faces})
        for f in bm.faces: f.material_index = used.index(f.material_index)
        me = bpy.data.meshes.new(s.name + '_Mesh'); bm.to_mesh(me); bm.free(); [me.materials.append(material(s.mats[i], over)) for i in used]; o = bpy.data.objects.new(s.name, me); bpy.context.collection.objects.link(o); o.location = s.pivot
        bpy.context.view_layer.objects.active = o; m = o.modifiers.new('w', 'WEIGHTED_NORMAL'); m.keep_sharp = True; m.weight = 60; bpy.ops.object.modifier_apply(modifier='w'); return o


def rot(ax, deg): return Matrix.Rotation(math.radians(deg), 3, ax)


# ---------------------------------------------------------------------------------------------------------------- motorcycle
def moto():
    B.Q = .72
    P, C, D, R, L, H, T = MM = ['OW_BikePaint', 'OW_Chrome', 'OW_SteelDark', 'OW_TireRubber', 'OW_LeatherDark', 'OW_HeadlightGlow', 'OW_TailGlow']; F, K = (0, .73, .36), (0, -.73, .36)
    b = B('Frame', MM)
    # tank: narrow at the knees, broad shoulders, falling to the steering head
    b.body([(-.150, .070, .815, .030, .050, 2.2), (-.125, .100, .822, .060, .066, 2.2), (-.06, .118, .835, .098, .085, 2.3), (.03, .142, .845, .126, .098, 2.5), (.12, .176, .852, .142, .105, 2.7), (.21, .197, .855, .147, .108, 2.8), (.30, .190, .853, .140, .105, 2.7), (.37, .160, .848, .120, .094, 2.5), (.42, .115, .842, .088, .075, 2.3), (.445, .070, .838, .050, .045, 2.2)], P, 22)
    b.lathe([(-.01, .050), (.006, .050), (.010, .044), (.013, .036), (.020, .034), (.022, .028)], (0, .20, .998), (0, -.05, 1), C, 18)
    b.sym(lambda g: b.body([(-.085, .006, .815, .032, .045, 2.2, g * .121), (-.02, .012, .820, .046, .056, 2.4, g * .131), (.06, .010, .822, .046, .056, 2.4, g * .152), (.115, .004, .824, .034, .042, 2.2, g * .170)], R, 10))   # knee pads
    # seat with a dip for the rider and a raised pillion, rolled edge, tail
    b.body([(-.085, .075, .815, .028, .040, 2.6), (-.12, .098, .818, .042, .045, 2.8), (-.22, .128, .815, .050, .045, 3), (-.36, .146, .815, .052, .045, 3), (-.47, .142, .828, .058, .050, 3), (-.55, .135, .842, .062, .052, 3), (-.68, .120, .852, .056, .050, 3), (-.755, .094, .856, .038, .040, 2.8), (-.775, .070, .858, .016, .024, 2.4)], L, 18)
    b.sym(lambda g: b.tube([(g * .098, -.12, .800), (g * .142, -.30, .795), (g * .143, -.46, .806), (g * .126, -.62, .828), (g * .090, -.755, .842)], .0065, C, 6, 3))
    b.body([(-.40, .110, .772, .026, .030, 2.6), (-.52, .122, .782, .036, .036, 2.6), (-.68, .112, .802, .036, .040, 2.6), (-.82, .088, .825, .034, .036, 2.6), (-.90, .062, .842, .022, .024, 2.4)], P, 16)
    b.body([(-.885, .058, .838, .024, .026, 2.8), (-.915, .060, .838, .026, .028, 2.8), (-.935, .050, .838, .020, .022, 2.6)], T, 14); b.box((0, -.893, .838), (.134, .026, .066), D, .010)
    # frame: backbone, head, cradle, rear loop
    b.tube([(0, .50, .90), (0, .455, .715)], .034, D, 12); b.tube([(0, .46, .84), (0, .20, .80), (0, -.14, .755)], .024, D, 8, 2)
    def rails(g):
        b.tube([(g * .030, .455, .745), (g * .085, .36, .56), (g * .118, .285, .36), (g * .125, .20, .270), (g * .130, -.08, .262), (g * .134, -.19, .33), (g * .128, -.205, .52), (g * .110, -.17, .735)], .0165, D, 8, 3)
        b.tube([(g * .075, -.10, .760), (g * .110, -.36, .765), (g * .112, -.62, .790), (g * .080, -.80, .815)], .012, D, 6, 2); b.tube([(g * .125, -.20, .44), (g * .118, -.45, .765)], .011, D, 6)
        # swingarm, adjusters, shock with its spring
        b.tube([(g * .110, -.19, .355), (g * .118, -.42, .352), (g * .118, -.80, .360)], .023, D, 8, 0, .62); b.box((g * .118, -.775, .360), (.020, .075, .050), C, .005); b.lathe([(-.012, .016), (0, .022), (.012, .022), (.018, .014)], (g * .133, -.73, .36), (g, 0, 0), C, 8)
        a, z = V3((g * .150, -.655, .385)), V3((g * .138, -.455, .745)); d = z - a; b.tube([a, a + d * .52], .016, C, 8); b.tube([a + d * .5, z], .021, D, 10); b.lathe([(-.010, .017), (.010, .017)], a, (1, 0, 0), D, 8); b.lathe([(-.010, .017), (.010, .017)], z, (1, 0, 0), D, 8)
        for i in range(8): q = a + d * (.20 + .60 * i / 7); b.lathe([(-.0065, .021), (-.002, .0315), (.002, .0315), (.0065, .021)], q, d + V3((0, .06, 0)), C, 10)
        b.tube([(g * .125, -.12, .34), (g * .185, -.12, .34)], .012, D, 8); b.tube([(g * .185, -.12, .34), (g * .272, -.12, .34)], .0155, R, 8); b.lathe([(0, .019), (.006, .019)], (g * .268, -.12, .34), (g, 0, 0), C, 8)        # rider pegs: measured by the game
        b.tube([(g * .115, -.44, .47), (g * .190, -.44, .47)], .009, D, 6); b.tube([(g * .185, -.44, .47), (g * .245, -.44, .47)], .013, R, 6)
        b.slab([(-.13, .775), (-.36, .762), (-.42, .70), (-.33, .590), (-.18, .575), (-.12, .66)], g * .098, g * .138, P, .008); b.slab([(-.20, .715), (-.31, .706), (-.33, .675), (-.28, .635), (-.21, .632)], g * .134, g * .143, D, .003)
        # turn signals
        b.tube([(g * .07, -.84, .795), (g * .150, -.855, .790)], .0065, D, 6); b.lathe([(-.034, .012), (-.022, .026), (.006, .031), (.014, .031)], (g * .170, -.855, .790), (0, -1, 0), C, 12); b.lathe([(0, .028), (.008, .024), (.013, .010)], (g * .170, -.869, .790), (0, -1, 0), T, 12)
    b.sym(rails)
    b.lathe([(-.115, .020), (.115, .020)], (0, -.19, .355), (1, 0, 0), D, 8)
    # engine: crankcase, two finned cylinders leaning forward, head, covers
    b.slab([(.245, .285), (.255, .40), (.19, .475), (-.03, .490), (-.165, .455), (-.185, .33), (-.12, .272), (.12, .255)], -.112, .112, D, .014)
    lean = rot('X', -9); up = lean @ V3((0, 0, 1))
    for g in (-1, 1): b.lathe([(-.02, .048), (.17, .048)], V3((g * .054, .060, .480)), up, D, 12)
    for i in range(8): c = V3((0, .062, .492)) + up * (.0195 * i); w = .232 if i < 5 else .246; b.box(c, (w, .150 if i < 5 else .166, .0075), C if i % 2 == 0 else D, .002, lean)
    b.box(V3((0, .062, .492)) + up * .168, (.226, .150, .046), D, .010, lean); b.box(V3((0, .062, .492)) + up * .198, (.210, .118, .030), C, .012, lean, 2)
    def covers(g):
        b.lathe([(0, .100), (.020, .100), (.034, .090), (.042, .070), (.045, .040), (.046, .010)], (g * .112, .085 if g > 0 else .100, .372), (g, 0, 0), C, 24); b.lathe([(0, .036), (.012, .034), (.016, .026)], (g * .155, .085 if g > 0 else .100, .372), (g, 0, 0), D, 14)
        b.lathe([(0, .064), (.016, .064), (.028, .052), (.032, .030)], (g * .112, -.085, .385), (g, 0, 0), C if g > 0 else D, 18)
        for k in range(6): a = 2 * pi * k / 6 + .3; b.lathe([(0, .0065), (.007, .0065)], (g * .132, (.085 if g > 0 else .100) + math.cos(a) * .088, .372 + math.sin(a) * .088), (g, 0, 0), D, 6)
        # exhaust: header out of the head, silencer rising to the rear
        x = g * .058; b.lathe([(0, .030), (.010, .030)], V3((x, .138, .600)), (0, 1, .15), C, 12)
        b.tube([(x, .135, .600), (x, .195, .605), (g * .075, .262, .555), (g * .100, .300, .440), (g * .120, .285, .315), (g * .150, .200, .235), (g * .176, .06, .218), (g * .186, -.16, .226), (g * .194, -.30, .240)], .0205, C, 10, 4)
        a = V3((g * .194, -.27, .236)); d = V3((g * .014, -.60, .085)); b.lathe([(0, .021), (.02, .026), (.06, .040), (.12, .046), (.46, .049), (.56, .042), (.60, .034), (.602, .024), (.54, .022)], a, d, C, 16); b.lathe([(.09, .0485), (.10, .0505), (.115, .0485)], a, d, D, 16); b.box(a + d * .52 + V3((-g * .025, 0, .055)), (.014, .05, .075), D, .004)
        # carburettor and its filter
        b.lathe([(0, .026), (.05, .024), (.06, .032), (.115, .032), (.12, .026)], (g * .056, -.012, .612), (0, -1, .10), D, 12); b.lathe([(0, .036), (.055, .036), (.062, .030)], (g * .056, -.118, .622), (0, -1, .10), C, 14)
    b.sym(covers)
    b.box((0, .30, .52), (.050, .040, .12), D, .008); b.lathe([(-.045, .026), (.045, .026)], (0, .305, .655), (1, 0, 0), C, 12)          # rectifier, horn
    # chain run, guard, sprocket cover, stand, brake pedal
    b.tube([(-.082, -.135, .425), (-.082, -.73, .452)], .0085, D, 6, 0, .7); b.tube([(-.082, -.135, .325), (-.082, -.73, .268)], .0085, D, 6, 0, .7); b.slab([(-.20, .438), (-.20, .462), (-.55, .486), (-.80, .455), (-.80, .428), (-.55, .455)], -.100, -.070, C, .002)
    b.tube([(-.13, -.16, .27), (-.19, -.30, .22), (-.215, -.36, .218)], .010, D, 6); b.tube([(.13, -.05, .300), (.175, .05, .300), (.185, .13, .325)], .007, C, 6); b.box((.200, .135, .328), (.040, .028, .012), R, .004); b.tube([(-.13, -.02, .300), (-.170, .07, .305), (-.172, .13, .320)], .007, C, 6); b.tube([(-.172, .13, .320), (-.215, .13, .320)], .010, R, 6)
    # rear mudguard, plate
    prof = [(-.088, .372), (-.080, .392), (-.045, .404), (0, .408), (.045, .404), (.080, .392), (.088, .372)]; b.fender(K, prof, 60, 164, D, 14); b.box((0, -1.055, .570), (.175, .010, .115), D, .004, rot('X', 24)); b.box((0, -1.061, .570), (.155, .007, .095), C, .003, rot('X', 24)); b.tube([(0, -1.02, .66), (0, -1.045, .60)], .010, D, 6)
    frame = b.done()

    b = B('Fork', MM, F); f = V3(F); fv = V3((0, -.23, .58)).normalized()
    def leg(g):
        x = g * .105; b.tube([f + V3((x, 0, 0)) - fv * .018, f + V3((x, 0, 0)) + fv * .30], [.029, .030, .027], D, 12); b.lathe([(-.008, .034), (.012, .034)], f + V3((x, 0, 0)) + fv * .30, fv, C, 12); b.tube([f + V3((x, 0, 0)) + fv * .29, f + V3((x, 0, 0)) + fv * .645], .0205, C, 12); b.lathe([(0, .024), (.008, .024), (.012, .016)], f + V3((x, 0, 0)) + fv * .645, fv, C, 12)
        b.lathe([(-.030, .013), (-.026, .024), (.030, .024), (.036, .012)], f + V3((x, 0, 0)), (1, 0, 0), C, 10)
        # bars: the grip centre is measured by the game
        t = V3((g * .105, -.23, .58)); m, e = V3((g * .285, -.31, .70)), V3((g * .415, -.38, .69)); b.tube([f + V3((0, -.258, .665)), f + V3((g * .10, -.262, .672)), f + V3((g * .19, -.275, .700)), f + m], .0115, C, 8, 3); b.tube([f + m, f + e], .0175, R, 10); b.lathe([(0, .021), (.010, .021), (.013, .014)], f + e, e - m, C, 10); b.lathe([(-.006, .025), (.004, .025)], f + m, e - m, R, 10)
        b.box(f + m + V3((-g * .020, .006, .003)), (.048, .034, .038), D, .008, rot('Z', -g * 28)); b.tube([f + m + V3((-g * .010, .028, .002)), f + m + V3((g * .040, .052, -.004)), f + m + V3((g * .125, -.004, -.014))], [.008, .0065, .0055], C, 6, 2)
        s = f + m + V3((-g * .028, 0, .02)); q = s + V3((g * .075, .035, .155)); b.tube([s, s + V3((g * .02, .02, .08)), q], .0055, C, 6, 2); b.lathe([(-.016, .020), (-.010, .046), (.004, .054), (.010, .054)], q, (g * .12, -1, .05), D, 18); b.lathe([(.0095, .049), (.0115, .049)], q, (g * .12, -1, .05), C, 18)
        b.box(f + V3((g * .055, -.252, .640)), (.036, .040, .060), D, .008)
        b.tube([f + V3((g * .095, -.13, .455)), f + V3((g * .165, -.125, .450))], .0065, D, 6); b.lathe([(-.030, .012), (-.020, .026), (.006, .031), (.014, .031)], f + V3((g * .185, -.120, .450)), (0, 1, 0), C, 12); b.lathe([(0, .028), (.008, .024), (.013, .010)], f + V3((g * .185, -.106, .450)), (0, 1, 0), H, 12)
        gz = f + V3((g * .046, -.205, .655)); ax = V3((0, -.62, 1)); b.lathe([(-.055, .022), (-.045, .040), (0, .045), (.005, .045), (.008, .040)], gz, ax, C, 18); b.lathe([(.004, .038), (.0065, .038)], gz, ax, D, 18)
        b.box(f + V3((g * .085, -.075, .045)), (.034, .058, .085), D, .008); b.tube([f + V3((g * .078, -.10, .08)), f + V3((g * .070, -.16, .26)), f + V3((g * .05, -.22, .52))], .005, R, 5, 2)
    b.sym(leg)
    n = rot('X', 21.6)
    for d, w in ((.40, .245), (.622, .240)): b.box(f + fv * d + V3((0, -.012, 0)), (w, .070, .028), D, .010, n)
    b.tube([f + fv * .39 + V3((0, -.012, 0)), f + fv * .66 + V3((0, -.012, 0))], .022, D, 10)
    b.fender(F, [(-.068, .374), (-.060, .386), (-.030, .394), (0, .396), (.030, .394), (.060, .386), (.068, .374)], 46, 158, P, 16); b.sym(lambda g: b.tube([f + V3((g * .070, math.cos(1.75) * .376, math.sin(1.75) * .376)), f + V3((g * .100, -.055, .16))], .006, D, 6))
    c = f + V3((0, -.045, .487)); b.lathe([(-.105, .030), (-.095, .058), (-.060, .084), (-.010, .094), (.018, .096), (.020, .101), (.036, .101), (.040, .092)], c, (0, 1, 0), D, 24); b.lathe([(.017, .098), (.020, .103), (.036, .103), (.041, .096), (.041, .088)], c, (0, 1, 0), C, 24); b.lathe([(.034, .0905), (.046, .076), (.054, .046), (.057, .010)], c, (0, 1, 0), H, 20)
    b.sym(lambda g: b.box(f + V3((g * .099, -.095, .487)), (.008, .105, .034), D, .003))
    fork = b.done()

    def wheel(name, at, r, w, front):
        b = B(name, MM, at); s = .5 * w                                             # tyre: rounded crown, side walls down to the bead
        b.lathe([(-s * .52, r - .098), (-s * .90, r - .080), (-s, r - .052), (-s * .90, r - .026), (-s * .62, r - .009), (-s * .22, r - .001), (-s * .19, r - .006), (-s * .13, r - .006), (-s * .10, r), (s * .10, r), (s * .13, r - .006), (s * .19, r - .006), (s * .22, r - .001), (s * .62, r - .009), (s * .90, r - .026), (s, r - .052), (s * .90, r - .080), (s * .52, r - .098), (0, r - .100)], at, (1, 0, 0), R, 30, True)
        k = s * .60; b.lathe([(-k, r - .088), (-k - .004, r - .098), (-k * .85, r - .106), (-k * .5, r - .124), (k * .5, r - .124), (k * .85, r - .106), (k + .004, r - .098), (k, r - .088), (0, r - .096)], at, (1, 0, 0), D, 24, True)
        ri = r - .118
        for i in range(6):                                                          # paired cast spokes
            a = 2 * pi * i / 6; d, q = V3((0, math.cos(a), math.sin(a))), V3((0, -math.sin(a), math.cos(a)))
            for g in (-1, 1): p0, p1 = V3(at) + d * .040 + q * g * .012, V3(at) + d * ri + q * g * .036; b.tube([p0, (p0 + p1) / 2 + q * g * .001, p1], [.0135, .0105, .012], D, 6, 0, .75)
        b.lathe([(-.080, .020), (-.078, .034), (-.060, .040), (-.030, .048), (.030, .048), (.060, .040), (.078, .034), (.080, .020)], at, (1, 0, 0), D, 16)
        for g in ((-1, 1) if front else (1,)):
            rr = .150 if front else .118; x = g * (.066 if front else .062); b.lathe([(-.0025, rr - .042), (-.0025, rr), (.0025, rr), (.0025, rr - .042)], V3(at) + V3((x, 0, 0)), (1, 0, 0), C, 28, True)
            for i in range(5): a = 2 * pi * i / 5; d = V3((0, math.cos(a), math.sin(a))); b.tube([V3(at) + V3((x, 0, 0)) + d * .036, V3(at) + V3((x, 0, 0)) + d * (rr - .034)], [.010, .006], D, 5)
        if not front: b.lathe([(-.003, .070), (-.003, .092), (.003, .092), (.003, .070)], V3(at) + V3((-.082, 0, 0)), (1, 0, 0), C, 30, True); b.lathe([(-.006, .074), (.012, .060)], V3(at) + V3((-.082, 0, 0)), (1, 0, 0), D, 16)
        return b.done()
    return [frame, fork, wheel('Wheel_Front', F, .358, .108, True), wheel('Wheel_Rear', K, .360, .146, False)]


# ---------------------------------------------------------------------------------------------------------------- bicycle
def bicycle():
    B.Q = 1
    over = dict(OW_BikePaint=(.14, .44, .56, .26, .35), OW_LeatherDark=(.18, .11, .07, .48, 0)); P, C, R, L, H, T = MM = ['OW_BikePaint', 'OW_Chrome', 'OW_TireRubber', 'OW_LeatherDark', 'OW_HeadlightGlow', 'OW_TailGlow']
    F, K, BB = V3((0, .57, .34)), V3((0, -.55, .34)), V3((0, -.07, .36)); ht, hb, st = V3((0, .43, .87)), V3((0, .46, .73)), V3((0, -.24, .82)); b = B('Frame', MM)
    b.tube([BB, st], .0155, P, 10); b.tube([BB, hb + V3((0, -.004, .012))], .0185, P, 10); b.tube([st + V3((0, 0, -.03)), ht + V3((0, .002, -.018))], .0145, P, 10); b.tube([hb, ht], .0205, P, 12)
    for p, d, r in ((ht, ht - hb, .0225), (hb, hb - ht, .0225), (st, st - BB, .0185)): b.lathe([(-.018, r), (-.006, r + .0015), (.004, r + .0015), (.009, r - .004)], p, d, C, 14)
    b.lathe([(-.040, .024), (-.034, .0255), (.034, .0255), (.040, .024)], BB, (1, 0, 0), P, 14); b.lathe([(-.046, .012), (-.045, .021), (-.040, .021), (.040, .021), (.045, .021), (.046, .012)], BB, (1, 0, 0), C, 12)
    def side(g):
        b.tube([st + V3((g * .012, -.004, -.045)), st.lerp(K, .5) + V3((g * .040, 0, 0)), K + V3((g * .056, 0, .012))], [.0085, .0075, .0065], P, 8, 2); b.tube([BB + V3((g * .020, -.015, 0)), BB.lerp(K, .4) + V3((g * .036, 0, -.004)), K + V3((g * .056, .010, 0))], [.0105, .0090, .0075], P, 8, 2)
        b.box(K + V3((g * .056, .002, .004)), (.005, .040, .034), C, .002); b.lathe([(0, .012), (.008, .012), (.012, .007)], K + V3((g * .058, 0, 0)), (g, 0, 0), C, 8)
        b.tube([(g * .034, -.345, .728), (g * .062, -.37, .730), (g * .068, -.45, .730), (g * .068, -.70, .730), (g * .045, -.765, .730), (0, -.775, .730)], .0050, C, 6, 2); b.tube([K + V3((g * .062, -.004, .010)), (g * .068, -.66, .728)], .0045, C, 6); b.tube([K + V3((g * .062, .006, .010)), (g * .068, -.48, .728)], .0040, C, 6); b.tube([st + V3((g * .016, -.004, -.07)), (g * .034, -.345, .728)], .0045, C, 6)
        b.tube([(g * .026, -.38, .730), (g * .026, -.768, .730)], .0036, C, 5)
        b.tube([K + V3((g * .060, .012, .006)), K + V3((g * .044, math.cos(2.55) * .352, math.sin(2.55) * .352))], .0028, C, 5)
        for q in range(4): z = .928 + q * .0075; b.lathe([(-.0024, .010), (0, .0145), (.0024, .010)], (g * .042, -.330, z), (0, .1, 1), C, 8)              # saddle springs
        b.tube([(g * .042, -.330, .925), (g * .020, -.262, .925), (g * .008, -.19, .935), (g * .006, -.115, .948)], .0036, C, 5, 2)
    b.sym(side)
    for y in (-.46, -.60): b.tube([(-.068, y, .730), (.068, y, .730)], .0040, C, 6)
    b.fender(K, [(-.026, .346), (-.022, .353), (-.011, .357), (0, .358), (.011, .357), (.022, .353), (.026, .346)], 58, 204, P, 18, .0025)
    b.lathe([(0, .020), (.010, .021), (.014, .016), (.016, .006)], (0, -.782, .700), (0, -1, 0), T, 14); b.box((0, -.776, .700), (.060, .008, .052), C, .004)
    b.tube([st + V3((0, 0, -.02)), (0, -.262, .935)], .0115, C, 10); b.lathe([(-.012, .018), (.012, .018)], st + V3((0, .001, .006)), st - BB, C, 12); b.box((0, -.262, .932), (.034, .030, .020), C, .005)
    b.body([(-.405, .052, .972, .012, .016, 2.4), (-.390, .078, .974, .022, .026, 2.5), (-.345, .088, .972, .026, .028, 2.6), (-.290, .078, .968, .026, .026, 2.5), (-.235, .050, .966, .024, .024, 2.4), (-.18, .029, .968, .022, .022, 2.3), (-.125, .021, .970, .018, .020, 2.2), (-.105, .012, .968, .010, .012, 2.2)], L, 16)
    b.sym(lambda g: b.lathe([(0, .005), (.003, .004)], (g * .050, -.372, .996), (0, 0, 1), C, 8))
    b.slab([(-.020, .425), (.028, .400), (.030, .350), (-.010, .308), (-.10, .312), (-.56, .312), (-.585, .335), (-.565, .372), (-.30, .392)], .050, .060, P, .002)                                                    # chain guard
    b.tube([(-.040, -.055, .335), (-.075, -.02, .20), (-.090, .00, .125)], .0060, C, 6); b.lathe([(0, .014), (.03, .016), (.034, .010)], (-.052, .035, .70), (0, 1, .1), C, 10)
    b.lathe([(0, .030), (.012, .033), (.024, .031), (.028, .016), (.044, .014), (.046, .008)], BB.lerp(hb, .48) + V3((0, .012, .045)), hb - BB, C, 12); b.lathe([(-.15, .031), (-.145, .034), (-.02, .034), (.0, .030)], BB.lerp(hb, .48) + V3((0, .012, .045)), hb - BB, T, 14)
    for t in (.36, .47): p = BB.lerp(hb, t); b.box(p + V3((0, .004, .018)), (.030, .012, .030), C, .003)
    frame = b.done(over)
    b = B('Fork', MM, F); f = F; crown, top = V3((0, -.11, .39)), V3((0, -.14, .67))
    def blade(g):
        b.tube([f + V3((g * .054, 0, 0)), f + V3((g * .053, -.030, .10)), f + V3((g * .048, -.078, .26)), f + crown + V3((g * .036, 0, 0))], [.0075, .0105, .0125, .0135], P, 8, 2); b.box(f + V3((g * .054, .001, .004)), (.005, .026, .034), C, .002); b.lathe([(0, .012), (.008, .012), (.012, .007)], f + V3((g * .057, 0, 0)), (g, 0, 0), C, 8)
        m, e = V3((g * .18, -.17, .685)), V3((g * .28, -.25, .680)); b.tube([f + top + V3((0, .012, .012)), f + V3((g * .06, -.128, .690)), f + V3((g * .13, -.138, .694)), f + m], .0105, C, 8, 3); b.tube([f + m, f + e], [.0135, .0160, .0150], L, 10); b.lathe([(0, .0165), (.005, .0165), (.008, .010)], f + e, e - m, C, 10)
        b.box(f + m + V3((-g * .014, .012, -.003)), (.026, .020, .022), C, .004, rot('Z', -g * 38)); b.tube([f + m + V3((-g * .006, .026, -.004)), f + m + V3((g * .025, .030, -.008)), f + m + V3((g * .095, -.026, -.018))], .0042, C, 6, 2)
        b.tube([f + m + V3((-g * .015, .022, 0)), f + V3((g * .10, -.02, .62)), f + V3((g * .03, -.07, .50)), f + crown + V3((g * .02, .045, -.02))], .0026, R, 5, 3); b.tube([f + V3((g * .060, .004, .006)), f + V3((g * .044, math.cos(2.0) * .350, math.sin(2.0) * .350))], .0028, C, 5); b.box(f + crown + V3((g * .031, .034, -.052)), (.012, .012, .052), C, .003); b.box(f + crown + V3((g * .023, .034, -.070)), (.009, .040, .012), R, .002)
    b.sym(blade); b.tube([f + crown + V3((-.042, 0, 0)), f + crown + V3((.042, 0, 0))], .0165, P, 10); b.tube([f + crown + V3((0, .001, 0)), f + top + V3((0, 0, .008))], .0125, C, 10); b.lathe([(-.022, .017), (.012, .017), (.016, .010)], f + top + V3((0, 0, .002)), top - crown, C, 12); b.tube([f + top, f + top + V3((0, .012, .012))], .015, C, 10)
    b.fender(F, [(-.026, .346), (-.022, .353), (-.011, .357), (0, .358), (.011, .357), (.022, .353), (.026, .346)], 40, 160, P, 16, .0025)
    c = f + crown + V3((0, .070, .095)); b.lathe([(-.050, .010), (-.044, .024), (-.020, .034), (.006, .037), (.010, .039), (.016, .037)], c, (0, 1, 0), C, 18); b.lathe([(.013, .033), (.020, .026), (.024, .008)], c, (0, 1, 0), H, 16); b.tube([f + crown + V3((0, .006, .07)), c + V3((0, -.02, -.02))], .006, C, 6)
    b.lathe([(0, .021), (.004, .025), (.014, .022), (.020, .010)], f + V3((-.095, -.135, .700)), (0, 0, 1), C, 14); fork = b.done(over)
    def wheel(name, at):
        b = B(name, MM, at); b.lathe([(-.012, .296), (-.0205, .318), (-.014, .333), (0, .340), (.014, .333), (.0205, .318), (.012, .296)], at, (1, 0, 0), R, 34, True); b.lathe([(-.0125, .303), (-.0145, .290), (-.009, .280), (.009, .280), (.0145, .290), (.0125, .303)], at, (1, 0, 0), C, 34, True)
        b.lathe([(-.050, .010), (-.044, .015), (-.034, .015), (-.033, .027), (-.029, .027), (-.027, .016), (.027, .016), (.029, .027), (.033, .027), (.034, .015), (.044, .015), (.050, .010)], at, (1, 0, 0), C, 14)
        for i in range(28):                                                         # spokes leave the flange at a tangent
            g = 1 if i % 2 else -1; a = 2 * pi * i / 28; h = a + (.95 if i % 4 < 2 else -.95); b.tube([at + V3((g * .031, math.cos(h) * .024, math.sin(h) * .024)), at + V3((0, math.cos(a) * .283, math.sin(a) * .283))], .0016, C, 3)
        b.tube([at + V3((0, 0, -.284)), at + V3((0, 0, -.250))], .0035, R, 5)
        if name == 'Wheel_Rear':
            for q in range(3): b.lathe([(-.0015, .018), (-.0015, .040 - q * .006), (.0015, .040 - q * .006), (.0015, .018)], at + V3((.036 + q * .005, 0, 0)), (1, 0, 0), C, 18, True)
        return b.done(over)
    b = B('Crank', MM, BB); b.lathe([(-.0018, .070), (-.0018, .088), (.0018, .088), (.0018, .070)], BB + V3((.040, 0, 0)), (1, 0, 0), C, 32, True)
    for i in range(5): a = 2 * pi * i / 5; b.tube([BB + V3((.040, 0, 0)), BB + V3((.040, math.cos(a) * .074, math.sin(a) * .074))], [.012, .006], C, 5, 0, .5)
    for i in range(24): a = 2 * pi * i / 24; b.box(BB + V3((.040, math.cos(a) * .0895, math.sin(a) * .0895)), (.0032, .006, .008), C, 0, Matrix.Rotation(a, 3, 'X'))
    def arm(g):
        q = BB + V3((g * .145, g * .155, 0)); b.lathe([(0, .015), (.010, .015), (.014, .009)], BB + V3((g * .052, 0, 0)), (g, 0, 0), C, 10); b.tube([BB + V3((g * .056, 0, 0)), BB + V3((g * .068, g * .08, 0)), BB + V3((g * .074, g * .155, 0))], [.0125, .0095, .0105], C, 8, 0, .7); b.tube([BB + V3((g * .070, g * .155, 0)), q + V3((g * .044, 0, 0))], .006, C, 6)
        for s in (-1, 1): b.box(q + V3((0, s * .026, 0)), (.088, .018, .022), R, .004)
        for s in (-1, 1): b.box(q + V3((s * .042, 0, 0)), (.006, .066, .014), C, .002)
        b.box(q + V3((0, .036, 0)), (.030, .004, .010), T, .001); b.box(q + V3((0, -.036, 0)), (.030, .004, .010), T, .001)
    b.sym(arm); crank = b.done(over)
    return [frame, fork, wheel('Wheel_Front', F), wheel('Wheel_Rear', K), crank]


# ---------------------------------------------------------------------------------------------------------------- tractor
def tractor():
    B.Q = .8
    over = dict(OW_SteelDark=(.16, .17, .19, .44, .68), OW_TireRubber=(.11, .11, .12, .88, 0), OW_Chrome=(.84, .86, .88, .16, .92)); P, C, H, D, R, W, Y = MM = ['OW_TractorRed', 'OW_Chrome', 'OW_HeadlightGlow', 'OW_SteelDark', 'OW_TireRubber', 'OW_StoneWhite', 'OW_SafetyYellow']
    F, K = (1.26, .44), (-.58, .72); b = B('Chassis', MM)
    # bonnet: crowned top, flat cheeks, nose rounded in plan and side view
    top = lambda y: 1.60 - .018 * max(0, y - .2) - .02 * max(0, y - 1.2)
    b.body([(.18, .395, 1.23, top(.18) - 1.23, .17, 5.5), (.24, .402, 1.23, top(.24) - 1.23, .17, 5.5), (.70, .392, 1.23, top(.7) - 1.23, .17, 5.2), (1.20, .374, 1.22, top(1.2) - 1.22, .165, 5), (1.52, .356, 1.215, top(1.52) - 1.215, .16, 4.6), (1.64, .340, 1.21, .335, .155, 4.2), (1.70, .315, 1.205, .300, .14, 3.8), (1.725, .285, 1.20, .262, .12, 3.6)], P, 28)
    b.box((0, .92, top(.92) + .004), (.030, 1.30, .012), C, .004, rot('X', -1.2)); b.box((0, 1.60, top(1.6) - .010), (.040, .10, .030), C, .010, rot('X', -12))
    # grille: dark mouth, slats, surround, lamps set beside it
    b.body([(1.60, .262, 1.03, .400, .235, 5), (1.735, .256, 1.03, .385, .225, 5), (1.744, .240, 1.03, .365, .210, 5)], D, 24)
    for i in range(11): z = .855 + i * .050; b.box((0, 1.748, z), (.455 if i < 10 else .40, .012, .014), C, .004)
    b.box((0, 1.752, 1.10), (.022, .014, .56), C, .005); b.lathe([(0, .050), (.010, .050), (.016, .040)], (0, 1.752, 1.405), (0, 1, .1), C, 20); b.lathe([(.012, .038), (.018, .032)], (0, 1.752, 1.405), (0, 1, .1), P, 16)
    def cheek(g):
        x = g * .372
        b.slab([(.42, 1.06), (.44, 1.22), (1.46, 1.20), (1.50, 1.05), (1.46, .80), (1.10, .80), (1.02, .98), (.50, .98)], g * .345, g * .378, D, .006)                             # side screen
        for i in range(9): y = 1.02 + i * .050; b.box((g * .380, y, 1.02), (.010, .018, .36), P, .003, rot('Z', g * 24))
        b.box((g * .399, .80, 1.30), (.010, 1.04, .026), C, .004, rot('Z', g * 1.6)); b.box((g * .401, .56, 1.42), (.006, .34, .075), W, .002, rot('Z', g * 1.4))
        # lamp on the nose
        q = (g * .345, 1.655, 1.27); b.tube([(g * .30, 1.58, 1.20), (g * .34, 1.60, 1.22)], .018, D, 8); b.lathe([(-.10, .030), (-.085, .062), (-.03, .086), (.02, .092), (.026, .098), (.044, .098), (.050, .088)], (g * .420, 1.60, 1.22), (0, 1, 0), D, 20); b.lathe([(.024, .095), (.028, .100), (.044, .100), (.052, .090)], (g * .420, 1.60, 1.22), (0, 1, 0), C, 20); b.lathe([(.046, .087), (.060, .070), (.068, .040), (.071, .008)], (g * .420, 1.60, 1.22), (0, 1, 0), H, 18); b.tube([(g * .34, 1.56, 1.20), (g * .42, 1.56, 1.20)], .016, D, 8)
        # engine side: manifold / pump, plugs, pipes
        if g > 0:
            for i in range(4): b.tube([(g * .19, .62 + i * .16, .92), (g * .27, .62 + i * .16, .935), (g * .30, .62 + i * .16, .90)], .024, D, 8)
            b.tube([(g * .30, .56, .90), (g * .30, 1.16, .90)], .038, D, 10); b.lathe([(0, .055), (.02, .062), (.17, .062), (.19, .050)], (g * .30, .66, .60), (0, 0, 1), Y, 14)
        else:
            b.box((g * .28, .78, .80), (.13, .30, .15), D, .02, None, 2); b.lathe([(0, .050), (.13, .050), (.145, .040)], (g * .30, .52, .70), (0, 0, 1), C, 12); b.lathe([(-.10, .060), (-.09, .070), (.09, .070), (.10, .060)], (g * .295, 1.12, .74), (0, 1, 0), D, 14)
            for i in range(4): b.tube([(g * .30, .70 + i * .055, .875), (g * .31, .72 + i * .08, .95), (g * .22, .62 + i * .16, .985)], .006, C, 5, 2)
    b.sym(cheek)
    b.slab([(-.02, .56), (-.02, .98), (1.40, .98), (1.56, .90), (1.56, .56), (1.36, .50), (.34, .46)], -.19, .19, D, .02); b.box((0, .70, 1.03), (.30, 1.02, .12), D, .02)
    for i in range(6): b.box((0, .30 + i * .20, .52), (.42, .024, .07), D, .006)
    # front bolster, beam, stub axles, steering rods, weights
    b.box((0, 1.42, .66), (.34, .40, .26), D, .03, None, 2); b.slab([(1.18, .60), (1.34, .60), (1.32, .40), (1.20, .40)], -.30, .30, D, .02); b.box((0, 1.26, .46), (1.16, .10, .12), D, .018)
    b.lathe([(-.17, .040), (.12, .040)], (0, 1.26, .50), (0, 1, 0), C, 12); b.tube([(-.56, 1.10, .46), (.56, 1.10, .46)], .016, C, 8)
    def knuckle(g):
        b.lathe([(-.13, .040), (-.12, .050), (.10, .050), (.11, .036)], (g * .57, 1.26, .48), (0, 0, 1), D, 12); b.tube([(g * .56, 1.26, .44), (g * .70, 1.26, .44)], .032, D, 10); b.tube([(g * .57, 1.26, .575), (g * .56, 1.10, .46)], .016, D, 6); b.tube([(g * .30, .22, .84), (g * .40, .60, .70), (g * .50, 1.10, .50)], .016, C, 8, 2)
    b.sym(knuckle)
    b.box((0, 1.655, .66), (.62, .10, .10), D, .012)
    for i in range(6): x = -.25 + i * .10; b.slab([(1.69, .78), (1.80, .77), (1.84, .70), (1.83, .54), (1.77, .47), (1.70, .49)], x - .042, x + .042, D, .010)
    b.lathe([(-.03, .030), (.03, .030)], (0, 1.86, .62), (0, 0, 1), C, 10)
    # gearbox, rear axle trumpets, brake drums
    b.slab([(.06, .56), (.06, .98), (-.30, 1.02), (-.82, .98), (-.90, .84), (-.86, .52), (-.30, .46)], -.235, .235, D, .024)
    def axle(g):
        b.lathe([(0, .190), (.03, .190), (.06, .165), (.20, .125), (.34, .105), (.48, .105), (.50, .150), (.53, .150)], (g * .22, -.58, .72), (g, 0, 0), D, 18)
        for k in range(8): a = 2 * pi * k / 8; b.lathe([(0, .014), (.014, .014)], (g * .25, -.58 + math.cos(a) * .165, .72 + math.sin(a) * .165), (g, 0, 0), C, 6)
        # platform with tread bars, steps
        b.box((g * .42, -.12, .86), (.36, .74, .030), D, .008)
        for i in range(7): b.box((g * .42, -.42 + i * .10, .879), (.30, .022, .010), D, .003)
        b.box((g * .565, .07, .50), (.17, .26, .022), D, .005); b.sym(lambda s: b.box((g * .56, .07 + s * .12, .675), (.020, .020, .36), D, .004)); b.box((g * .565, .07, .70), (.15, .24, .018), D, .004)
        # wing: a sheet over the wheel, rolled outer lip, inner wall
        x0, x1 = g * .555, g * 1.085; at = (0, *K); a0, a1 = 18, 192
        arc = [math.radians(a0 + (a1 - a0) * i / 22) for i in range(23)]; sec = [(x0, .800), (g * .60, .818), (g * 1.035, .818), (g * 1.075, .806), (x1, .780), (g * 1.070, .778), (g * 1.062, .798), (g * 1.030, .806), (g * .60, .806), (g * .562, .790)]
        b.solid([[(x, K[0] + math.cos(a) * r, K[1] + math.sin(a) * r) for x, r in sec] for a in arc], P)
        wall = [(K[0] + math.cos(a) * .806, K[1] + math.sin(a) * .806) for a in arc[:19]]; b.slab(wall[::-1] + [(-.98, .90), (-.05, .90)], g * .555, g * .572, P, .003)
        b.tube([(g * .80, -.30, 1.505), (g * .80, -.31, 1.600), (g * .80, -.42, 1.640), (g * .80, -.62, 1.640), (g * .80, -.72, 1.600), (g * .80, -.735, 1.515)], .015, D, 8, 2)
        b.box((g * .97, .02, 1.330), (.13, .060, .080), D, .012); b.box((g * .97, .052, 1.330), (.105, .012, .058), H, .008); b.box((g * .97, -1.27, 1.215), (.15, .050, .090), D, .012); b.box((g * .97, -1.297, 1.215), (.125, .012, .066), H if False else P, .008); b.box((g * .80, -1.39, 1.02), (.10, .014, .10), C, .004)
        # posts, mirror, roof lamps
        b.tube([(g * .60, .06, .88), (g * .62, .06, 1.60), (g * .625, .02, 2.48)], .030, D, 10); b.tube([(g * .625, -.96, 1.34), (g * .625, -.95, 2.48)], .030, D, 10); b.box((g * .625, -.96, 1.34), (.11, .13, .020), D, .005); b.tube([(g * .625, .02, 2.47), (g * .625, -.95, 2.47)], .026, D, 8)
        b.tube([(g * .622, .04, 2.05), (g * .76, .12, 2.06), (g * .80, .12, 1.98)], .010, D, 6, 2); b.box((g * .82, .115, 1.95), (.13, .030, .22), D, .012, rot('Z', -g * 14)); b.box((g * .82, .098, 1.95), (.112, .008, .195), C, .006, rot('Z', -g * 14))
        b.lathe([(-.05, .030), (-.03, .052), (.02, .056), (.028, .050)], (g * .44, .215, 2.475), (0, 1, -.12), D, 14); b.lathe([(.026, .048), (.034, .034), (.037, .008)], (g * .44, .215, 2.475), (0, 1, -.12), H, 14)
    b.sym(axle)
    b.tube([(-.62, .02, 2.47), (.62, .02, 2.47)], .026, D, 8); b.tube([(-.62, -.95, 2.47), (.62, -.95, 2.47)], .026, D, 8)
    # roof: pressed panel with a drip rim and ribs
    rr = lambda w, y0, y1, z, e: [(math.copysign(abs(math.cos(a)) ** (2 / e), math.cos(a)) * w, (y0 + y1) / 2 + math.copysign(abs(math.sin(a)) ** (2 / e), math.sin(a)) * (y1 - y0) / 2, z) for a in [2 * pi * (i + .5) / 32 for i in range(32)]]
    b.solid([rr(.74, -1.09, .21, 2.500, 9), rr(.765, -1.115, .235, 2.506, 9), rr(.768, -1.118, .238, 2.535, 9), rr(.745, -1.095, .215, 2.566, 8), rr(.60, -.95, .07, 2.604, 7), rr(.46, -.80, -.08, 2.616, 6)], W)
    for x in (-.36, -.12, .12, .36): b.box((x, -.44, 2.614), (.05, .74, .014), W, .006)
    # dash, wheel, levers, pedals
    b.slab([(.20, 1.10), (.20, 1.60), (.14, 1.60), (-.02, 1.47), (.02, 1.10)], -.27, .27, D, .016); dash = V3((0, -.66, .76)).normalized()
    for x, r in ((-.15, .048), (0, .062), (.15, .048)): p = V3((x, .055, 1.535)); b.lathe([(-.01, r), (.010, r), (.014, r - .008)], p, dash, C, 16); b.lathe([(.0125, r - .008), (.0150, r - .008)], p, dash, W, 16); b.tube([p + dash * .016, p + dash * .016 + V3((r * .45, .3 * r, .3 * r))], .0025, P, 4)
    c = V3((0, -.22, 1.75)); ax = V3((0, -.743, .669)); b.tube([(0, .06, 1.40), c], .024, D, 10); b.lathe([(-.022, .225 - .015), (-.015, .225 + .010), (.012, .225 + .012), (.020, .225 - .008), (.0, .225 - .022)], c, ax, R, 30, True); b.lathe([(-.03, .045), (.01, .045), (.02, .030)], c, ax, D, 14); u = ax.cross(V3((1, 0, 0))).normalized()
    for k in range(3): a = 2 * pi * k / 3 + pi / 2; b.tube([c, c + (V3((1, 0, 0)) * math.cos(a) + u * math.sin(a)) * .215], .011, D, 6, 0, 1.4)
    for x, y, h, l in ((.13, -.16, .40, (.03, -.06)), (.335, -.46, .34, (.02, .07)), (.385, -.46, .30, (.02, .03)), (-.27, -.34, .30, (-.02, -.05))): p = V3((x, y, .95)); q = p + V3((l[0], l[1], h + .08)); b.tube([p, p.lerp(q, .5) + V3((0, .012, 0)), q], .009, C, 6, 2); b.lathe([(-.026, .010), (-.016, .022), (.010, .024), (.024, .012)], q, (0, 0, 1), R if x > 0 else P, 10)
    for x in (-.36, .30, .42): b.tube([(x, .20, 1.00), (x, .08, .985), (x, .05, 1.02)], .010, D, 6, 2); b.box((x, .055, 1.03), (.085, .020, .070), R, .006, rot('X', 35))
    # seat: spring frame, cushion and wrap-round back
    b.slab([(-.46, .98), (-.72, .98), (-.76, 1.24), (-.44, 1.24)], -.12, .12, D, .012)
    for i in range(4): b.lathe([(-.012, .050), (0, .062), (.012, .050)], (0, -.60, 1.09 + i * .034), (0, 0, 1), C, 12)
    b.body([(-.370, .185, 1.292, .022, .035, 3), (-.390, .225, 1.292, .044, .050, 3.4), (-.50, .245, 1.292, .052, .052, 3.6), (-.68, .240, 1.292, .046, .052, 3.6), (-.78, .215, 1.292, .040, .050, 3.2)], R, 20)
    b.M = Matrix.Translation((0, -.775, 1.33)) @ Matrix.Rotation(math.radians(-10), 4, 'X') @ Matrix.Rotation(pi / 2, 4, 'X'); b.body([(-.055, .165, .215, .205, .20, 3.4), (-.040, .205, .215, .225, .215, 3.6), (.02, .225, .215, .235, .225, 3.6), (.050, .200, .215, .215, .205, 3.4)], R, 20); b.M = Matrix(); b.sym(lambda g: b.body([(-.46, .026, 1.40, .034, .034, 2.8, g * .245), (-.60, .034, 1.42, .042, .044, 2.8, g * .245), (-.76, .030, 1.45, .050, .060, 2.8, g * .235)], R, 10))
    # silencer and stack
    e = (-.46, .92); b.tube([(-.24, .92, 1.14), (-.38, .92, 1.15), (-.455, .92, 1.21), (-.46, .92, 1.32)], .034, D, 10, 3); b.lathe([(0, .034), (.03, .062), (.05, .070), (.46, .070), (.49, .058), (.52, .038)], (*e, 1.30), (0, 0, 1), D, 18)
    for z in (1.40, 1.70): b.lathe([(0, .0715), (.004, .075), (.020, .075), (.024, .0715)], (*e, z), (0, 0, 1), C, 18)
    b.tube([(*e, 1.80), (*e, 2.42), (-.475, .92, 2.50), (-.515, .92, 2.57)], [.036, .036, .038], C, 12, 2); b.box((-.485, .92, 2.605), (.085, .080, .008), D, .003, rot('Y', 28)); b.lathe([(0, .030), (.09, .030), (.095, .058), (.16, .066), (.19, .058), (.20, .030)], (.27, .62, 1.55), (0, 0, 1), D, 16)
    # three-point hitch, drawbar, power take-off
    def arm(g):
        b.tube([(g * .27, -.78, .56), (g * .33, -1.00, .53), (g * .38, -1.34, .50)], .026, D, 8, 0, .6); b.lathe([(-.022, .040), (.022, .040)], (g * .38, -1.36, .50), (1, 0, 0), C, 12); b.tube([(g * .20, -.74, 1.02), (g * .27, -1.08, 1.00)], .026, D, 8, 0, .7); b.tube([(g * .27, -1.07, 1.00), (g * .345, -1.09, .53)], .015, C, 8); b.lathe([(-.05, .024), (.05, .024)], (g * .305, -1.08, .77), (g * .07, 0, -1), D, 8)
    b.sym(arm); b.tube([(0, -.86, .92), (0, -1.16, .86)], .017, C, 8); b.tube([(0, -.94, .905), (0, -1.08, .876)], .028, D, 8); b.box((0, -1.02, .44), (.10, .48, .035), D, .008); b.lathe([(-.03, .022), (.05, .022)], (0, -1.22, .45), (0, 0, 1), C, 8); b.lathe([(0, .080), (.03, .080), (.04, .060)], (0, -.87, .66), (0, -1, 0), D, 14); b.lathe([(0, .024), (.15, .024)], (0, -.90, .66), (0, -1, 0), C, 10)
    chassis = b.done(over, 38)

    def wheel(name, x, y, z, r, w, lug, n, rear):
        g = 1 if x > 0 else -1; at = V3((x, y, z)); b = B(name, MM, at); s = w / 2; t = r - lug; h = t - (.42 if rear else .245)   # h: side wall height
        ri = t - h; b.lathe([(-s * .74, ri), (-s * .97, ri + h * .18), (-s, ri + h * .50), (-s * .96, ri + h * .80), (-s * .80, t - .012), (-s * .4, t), (s * .4, t), (s * .80, t - .012), (s * .96, ri + h * .80), (s, ri + h * .50), (s * .97, ri + h * .18), (s * .74, ri), (0, ri - .01)], at, (1, 0, 0), R, 32, True)
        if rear:                                                                     # chevron bars that wrap over the shoulder, pointing the way it rolls
            for i in range(n):
                for q in (-1, 1):
                    a = 2 * pi * (i + (.5 if q > 0 else 0)) / n; P4 = []
                    for u, da, rr in ((.05, .13, r), (.45, .05, r), (.86, -.05, r - .006), (1.0, -.085, r - .050)):
                        for ww in (-1, 1): P4.append((u, a + da + ww * .030, rr))
                    ring = [[(at.x + q * s * u, at.y + math.cos(v) * k, at.z + math.sin(v) * k) for (u, v, k) in ((P4[j * 2]), (P4[j * 2 + 1]), (P4[j * 2 + 1][0], P4[j * 2 + 1][1] + .014, t - .02 - (.05 if j == 3 else 0)), (P4[j * 2][0], P4[j * 2][1] - .014, t - .02 - (.05 if j == 3 else 0)))] for j in range(4)]; b.solid(ring, R)
        else:
            for u in (-.66, -.24, .24, .66): b.lathe([(-s * .10, t - .012), (-s * .075, r - (.010 if abs(u) > .5 else 0)), (s * .075, r - (.010 if abs(u) > .5 else 0)), (s * .10, t - .012)], at + V3((u * s, 0, 0)), (1, 0, 0), R, 30, True)
        f = lambda v: g * v                                                          # rim: outer face towards the outside of the tractor
        o = s * .72; b.lathe([(f(o), ri + .012), (f(o + .012), ri + .004), (f(o), ri - .014), (f(o * .72), ri - .026), (f(-o * .72), ri - .026), (f(-o), ri - .014), (f(-o - .012), ri + .004), (f(-o), ri + .012), (0, ri - .002)], at, (1, 0, 0), Y, 26, True)
        d = o * .30; b.lathe([(f(d - .012), .05), (f(d - .012), ri - .020), (f(d + .004), ri - .020), (f(d + .010), ri * .82), (f(d + .055), ri * .62), (f(d + .055), ri * .40), (f(d + .030), .05)], at, (1, 0, 0), Y, 22)
        b.lathe([(f(d + .02), .115 if rear else .070), (f(d + .075), .105 if rear else .064), (f(d + .10), .075 if rear else .045), (f(d + .105), .02)], at, (1, 0, 0), D, 16)
        for k in range(8 if rear else 6): a = 2 * pi * k / (8 if rear else 6); q = ri * .51; b.lathe([(0, .016 if rear else .012), (g * .020, .015 if rear else .011)], at + V3((f(d + .052), math.cos(a) * q, math.sin(a) * q)), (1, 0, 0), D, 6)
        return b.done(over, 38)
    return [chassis, wheel('Wheel_FL', -.74, *F, .44, .24, .022, 0, False), wheel('Wheel_FR', .74, *F, .44, .24, .022, 0, False), wheel('Wheel_RL', -.88, *K, .72, .38, .045, 16, True), wheel('Wheel_RR', .88, *K, .72, .38, .045, 16, True)]


# ---------------------------------------------------------------------------------------------------------------- police car
BLUE, YEL, ALLEY = 'PoliceBlue', 'PoliceYellow', 'AlleyWhite'
class Police(cars.Car):
    def __init__(s): super().__init__('Car_Sedan'); s.slots = [cars.PAINT, cars.TRIM, cars.GLASS, cars.CHROME, cars.INTERIOR, cars.WHITE, BLUE, YEL, ALLEY]

    def livery(s):
        c = s.c; b = s.bm; at = lambda y, z: s.at_z(y, z)
        spans = [(.925, -.855)]                                                  # between the wheel arches
        for y0, y1 in spans:
            for z0, z1, m, off in ((.555, .765, BLUE, .0022), (.515, .540, YEL, .0022)):
                n = max(2, int(abs(y1 - y0) / .12))
                for sg in (1, -1):
                    prev = None; fs = []
                    for i in range(n + 1):
                        y = y0 + (y1 - y0) * i / n; row = []
                        for k in range(4): r, t = at(y, z0 + (z1 - z0) * k / 3); p, q = s.on(sg * r, t); row.append(b.verts.new(p + q * off))
                        if prev: fs += [s.face(b, (prev[k], row[k], row[k + 1], prev[k + 1]), m) for k in range(3)]
                        prev = row
                    s.outward([f for f in fs if f], s.normal(sg * at((y0 + y1) / 2, z0)[0], .5))
        tree = BVHTree.FromBMesh(b)
        for y0, y1, w, m in ((1.12, 1.92, .66, BLUE), (-1.57, -2.03, .66, BLUE)):   # bonnet and boot fields, laid on the sheet metal
            prev = None; n = 14; fs = []
            for i in range(n + 1):
                y = y0 + (y1 - y0) * i / n; k = w * (1 - .16 * i / n); row = [b.verts.new(tree.ray_cast(Vector((s.c['W'] * .895 * k * (j / 10 - 1), y, 1.3)), Vector((0, 0, -1)))[0] + Vector((0, 0, .0045))) for j in range(21)]
                if prev: fs += [s.face(b, (prev[j], row[j], row[j + 1], prev[j + 1]), m) for j in range(20)]
                prev = row
            s.outward([f for f in fs if f], Vector((0, 0, 1)))

    def shut_again(s):
        """Door gaps run over the coloured band."""
        for sg in (1, -1):
            for y, lean in s.c['doors']:
                if lean: continue
                s.line([(lambda pq: pq)(s.on(sg * s.at_z(y, z)[0], s.at_z(y, z)[1])) for z in [.50 + .285 * i / 8 for i in range(9)]], lift=.0034)

    def lightbar(s):
        tree = BVHTree.FromBMesh(s.bm); hit = lambda x, y: tree.ray_cast(Vector((x, y, 3)), Vector((0, 0, -1)))[0].z; y = -.17; z = hit(0, y); z = max(z, 1.40); s.bar = z
        for sg in (1, -1): s.box((sg * .50, y, (hit(sg * .50, y) + z) / 2 + .012), (.07, .16, max(.03, z - hit(sg * .50, y) + .03)), cars.TRIM, .008)
        s.box((0, y, z + .030), (1.20, .27, .026), cars.TRIM, .010); s.box((0, y, z + .080), (.22, .235, .078), cars.TRIM, .012); s.box((0, y + .118, z + .080), (.17, .008, .045), ALLEY, .004); s.box((0, y - .118, z + .080), (.17, .008, .045), ALLEY, .004)
        out = []
        for n, sg in (('StrobeBlue', 1), ('StrobeRed', -1)):
            q = B(n, [n]); st = [(.125, .108, .078), (.150, .118, .092), (.40, .118, .092), (.52, .108, .086), (.578, .082, .070), (.592, .050, .054)]; rings = []
            for x, d, h in st: rings.append([(sg * x, y + math.copysign(abs(math.cos(a)) ** .5, math.cos(a)) * d, z + .043 + (math.copysign(abs(math.sin(a)) ** .6, math.sin(a)) + 1) * .5 * h) for a in [2 * pi * (i + .5) / 14 for i in range(14)]])
            q.solid(rings, n); out.append(q.done({'StrobeBlue': (.08, .42, 1, .1, 0), 'StrobeRed': (1, .1, .1, .1, 0)}))
        return out

    def kit(s):
        """Push bar, spot lamp, aerials."""
        y = s.c['L'][1] + .035
        for sg in (1, -1): s.tube([(sg * .30, y - .10, .30), (sg * .30, y, .33), (sg * .30, y + .005, .60), (sg * .28, y - .015, .70)], .021, cars.TRIM, 8)
        for z in (.38, .60): s.tube([(-.30, y + .004, z), (.30, y + .004, z)], .017, cars.TRIM, 8)
        for sg in (1, -1): s.tube([(sg * .30, y, .56), (sg * .52, y - .045, .55), (sg * .56, y - .10, .46), (sg * .52, y - .05, .37), (sg * .30, y, .36)], .013, cars.TRIM, 6)
        z = 1.44; s.tube([(.30, -.78, z - .02), (.30, -.80, z + .10), (.30, -.88, z + .40)], .0055, cars.TRIM, 5); s.box((.30, -.78, z + .002), (.05, .05, .03), cars.TRIM, .008); s.tube([(-.30, -.78, z - .02), (-.30, -.80, z + .16)], .005, cars.TRIM, 5)


def police():
    c = Police(); probe, real = bmesh.new(), c.bm; c.bm = probe; probe.loops.layers.uv.new('UVMap'); c.ring = None; c.cabin(); probe.free(); c.bm = real
    k = c.cockpit(); c.shell(); c.cabin(); c.headliner(); c.lines(); c.details(); c.livery(); c.shut_again(); strobes = c.lightbar(); c.kit(); objs = c.finish(); print('cockpit faces', k)
    for n, v in ((cars.PAINT, (.94, .95, .96, .2, .1)), (BLUE, (.05, .22, .70, .2, .2)), (YEL, (.95, .82, .14, .3, 0)), (ALLEY, (1, .97, .9, .1, 0)), ('Headlight', (1, .96, .86, .1, 0)), ('Taillight', (.86, .06, .05, .15, 0))): material(n, {n: v})
    for o in objs[1:]: o.parent = None
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs]; bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join(); body = objs[0]; body.name = 'OW_PoliceCruiser'; body.data.name = 'OW_PoliceCruiser_Mesh'; me = body.data
    used = sorted({p.material_index for p in me.polygons}); names = [m.name for m in me.materials]; new = [used.index(p.material_index) for p in me.polygons]; me.materials.clear(); [me.materials.append(bpy.data.materials[names[i]]) for i in used]
    for p, i in zip(me.polygons, new): p.material_index = i
    cars.order_faces(me)
    # the four wheels of the present model, moved under the arches of the new body
    have = set(bpy.data.objects); mats = set(bpy.data.materials); bpy.ops.import_scene.fbx(filepath=os.path.join(LIFE, 'OW_PoliceCruiser.fbx')); new = [o for o in bpy.data.objects if o not in have]; out = [body, *strobes]
    for n, x, y in (('Wheel_FL', -.80, 1.38), ('Wheel_FR', .80, 1.38), ('Wheel_RL', -.80, -1.32), ('Wheel_RR', .80, -1.32)):
        o = next(q for q in new if q.name.split('.')[0] == n); W = o.matrix_world.copy(); o.parent = None; o.matrix_world = Matrix(); o.data.transform(W); P = [v.co for v in o.data.vertices]; mid = Vector([(min(p[i] for p in P) + max(p[i] for p in P)) / 2 for i in range(3)]); o.data.transform(Matrix.Translation(-mid)); o.location = (x, y, .345); o.name = n
        for s_ in o.material_slots: base = s_.material.name.split('.')[0]; s_.material = bpy.data.materials.get(base) or s_.material
        out.append(o); new.remove(o)
    for o in new: bpy.data.objects.remove(o)
    root = bpy.data.objects.new('OW_PoliceCruiser_Root', None); bpy.context.collection.objects.link(root)
    for o in out: o.parent = root
    return [root, *out]


JOBS = dict(police=('OW_PoliceCruiser', police), moto=('OW_Motorcycle', moto), tractor=('OW_FarmTractor', tractor), bicycle=('OW_Bicycle', bicycle))
if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--') + 1:]; out = os.path.abspath(a[0]); os.makedirs(out, exist_ok=True)
    for j in a[1:] or JOBS:
        bpy.ops.wm.read_factory_settings(use_empty=True); name, fn = JOBS[j]; objs = fn(); n = []
        for o in objs:
            if o.type == 'MESH': o.data.calc_loop_triangles(); n.append((o.name, len(o.data.loop_triangles)))
        print('VEHICLE', name, sum(q[1] for q in n), n); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, 'blend_sources', name.lower() + '_v2.blend'), compress=True)
        bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs]; bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.export_scene.fbx(filepath=os.path.join(out, name + '.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False)
