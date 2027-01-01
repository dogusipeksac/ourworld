"""WorldKit core: a small modelling library for the GRIDROAM world art pass.

Conventions (Blender, Z up, metres): the front of a model faces +Y, the origin is on the ground.
Every model exports one mesh per LOD with ONE material (Resources/WorldKit/WK_Shared):
vertex colour RGB = albedo in sRGB, A = ray-cast ambient occlusion, UV0 = metres,
UV1 = (surface class, tint slot or window seed).
"""
import math, os, random
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

PAINT, PLASTER, CONCRETE, STONE, BRICK, TILE, WOOD, PMETAL, METAL, WINDOW, EMIT, FABRIC, RUBBER, LEAF, SHOP, SOIL, MARBLE, COPPER = range(18)
MODELS = {}


def model(name, cat='building', lods=2, ao=2.2, **meta):
    def deco(fn):
        MODELS[name] = dict(fn=fn, cat=cat, lods=lods, ao=ao, **meta)
        return fn
    return deco


def rgb(c):
    if isinstance(c, str):
        c = c.lstrip('#'); return tuple(int(c[i:i + 2], 16) / 255 for i in (0, 2, 4))
    return tuple(c)


def shade(c, f):
    return tuple(max(0, min(1, x * f)) for x in rgb(c))


def mix(a, b, t):
    a, b = rgb(a), rgb(b); return tuple(x + (y - x) * t for x, y in zip(a, b))


class Mat:
    __slots__ = ('cls', 'col', 'tint')

    def __init__(self, cls, col, tint=0): self.cls, self.col, self.tint = cls, rgb(col), tint
    def dark(self, f=.8): return Mat(self.cls, shade(self.col, f), 0)
    def of(self, col): return Mat(self.cls, col, self.tint)


# ---- shared palette (WORLD_ART_BIBLE.md) ------------------------------------------------------
class P:
    white = Mat(PAINT, '#E9E6DD'); pvc = Mat(PAINT, '#EFEEEA'); dark = Mat(PMETAL, '#2E3236'); iron = Mat(PMETAL, '#24282C')
    concrete = Mat(CONCRETE, '#A9A59B'); plinth = Mat(CONCRETE, '#8C877D'); slab = Mat(CONCRETE, '#B9B4A8'); stone = Mat(STONE, '#C9BFA9')
    tile = Mat(TILE, '#A8634D'); tile_old = Mat(TILE, '#8E5A4C'); slate = Mat(TILE, '#5B6470'); brick = Mat(BRICK, '#A0644F')
    wood = Mat(WOOD, '#8A5A34'); wood_d = Mat(WOOD, '#573822'); wood_l = Mat(WOOD, '#B98B58'); galv = Mat(METAL, '#A4AAAE'); chrome = Mat(METAL, '#C9CED2')
    gold = Mat(METAL, '#C79A3C'); rubber = Mat(RUBBER, '#23252A'); asphalt = Mat(RUBBER, '#54555A'); glass = Mat(WINDOW, '#1D2A35'); shop = Mat(SHOP, '#22303A')
    red = Mat(PMETAL, '#B8362B'); blue = Mat(PMETAL, '#255F9E'); green = Mat(PMETAL, '#2F6B4A'); yellow = Mat(PMETAL, '#DDA32C'); teal = Mat(PMETAL, '#2B8583')
    lamp = Mat(EMIT, '#FFE2AE'); leaf = Mat(LEAF, '#557D3A'); leaf_d = Mat(LEAF, '#3F632F'); leaf_l = Mat(LEAF, '#7A9A48'); bark = Mat(WOOD, '#6B503A'); soil = Mat(SOIL, '#6A5038')
    rock = Mat(STONE, '#8E8A80'); awn = Mat(FABRIC, '#B8362B', 2)


WORDS = ('MARKET', 'BAKKAL', 'MANAV', 'FIRIN', 'KASAP', 'KAFE', 'BERBER', 'TERZI', 'NALBUR', 'PASTANE', 'LOKANTA', 'KITAPEVI', 'EMLAK', 'KURUYEMIS', 'TUHAFIYE', 'OPTIK')


def _glyphs():
    L, R, M = 0, 1, .5; g = {}
    seg = {'l': (L, 0, L, 1), 'r': (R, 0, R, 1), 'm': (M, 0, M, 1), 't': (L, 1, R, 1), 'b': (L, 0, R, 0), 'c': (L, M, R, M), 'L': (L, M, L, 1), 'R': (R, M, R, 1), 'q': (L, 0, L, M), 'p': (R, 0, R, M), 'k': (L, M, R, 1), 'K': (L, M, R, 0), 'n': (L, 1, R, 0), 'z': (L, 0, R, 1), 'v': (L, 1, M, 0), 'V': (M, 0, R, 1), 'a': (L, 0, M, 1), 'A': (M, 1, R, 0), 'e': (.22, .36, .78, .36), 'x': (L, 1, M, .45), 'X': (M, .45, R, 1), 'y': (M, 0, M, .45), 'g': (M, M, R, M), 'i': (M, 0, M, 1), 'd': (.5, -.22, .3, -.1), 'o': (.42, 1.2, .58, 1.2), 'u': (.25, 1.2, .3, 1.2), 'U': (.7, 1.2, .75, 1.2)}
    for c, q in dict(A='aAe', B='lrtbc', C='ltb', D='lrtb', E='ltbc', F='ltc', G='ltbpg', H='lrc', I='i', J='rbq', K='lkK', L='lb', M='lrxX', N='lrn', O='lrtb', P='lRtc', R='lRtcK', S='tLcpb', T='tm', U='lrb', V='vV', Y='xXy', Z='tzb', S2='tLcpb').items(): g[c] = [seg[k] for k in q]
    g['Ş'] = g['S'] + [seg['d']]; g['Ç'] = g['C'] + [seg['d']]; g['İ'] = g['I'] + [seg['o']]; g['Ü'] = g['U'] + [seg['u'], seg['U']]; g['Ö'] = g['O'] + [seg['u'], seg['U']]; g['Ğ'] = g['G'] + [(.3, 1.2, .7, 1.2)]; g['&'] = g['S']; g['-'] = [seg['c']]
    g['D'] = [(0, 0, 0, 1), (0, 1, .6, 1), (.6, 1, 1, .7), (1, .7, 1, .3), (1, .3, .6, 0), (.6, 0, 0, 0)]
    for c, q in {'0': 'lrtb', '1': 'i', '2': 'tRcqb', '3': 'trbc', '4': 'Lcr', '5': 'tLcpb', '6': 'ltbcp', '7': 'tr', '8': 'lrtbc', '9': 'Lrtcb'}.items(): g[c] = [seg[k] for k in q]
    return g


GLYPH = _glyphs()


class K:
    """Mesh accumulator with a transform stack and a current level of detail."""

    def __init__(self, lod=0, seed=1):
        self.lod, self.rng = lod, random.Random(seed)
        self.v, self.f, self.m, self.uv, self.sm = [], [], [], [], []; self.vc = {}   # face index -> colour per corner (organic surfaces)
        self.x = Matrix.Identity(4); self.stack = []; self.wall_h = 9

    # transforms
    def push(self, m): self.stack.append(self.x); self.x = self.x @ m; return self
    def at(self, x=0, y=0, z=0, rz=0, ry=0, rx=0, s=1):
        m = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(rz), 4, 'Z') @ Matrix.Rotation(math.radians(ry), 4, 'Y') @ Matrix.Rotation(math.radians(rx), 4, 'X')
        if s != 1: m = m @ (Matrix.Diagonal((*s, 1)) if isinstance(s, (tuple, list)) else Matrix.Scale(s, 4))
        return self.push(m)
    def __enter__(self): return self
    def __exit__(self, *a): self.x = self.stack.pop()

    @property
    def hi(self): return self.lod == 0

    @property
    def far(self): return self.lod >= 2

    # raw faces; winding is counter clockwise seen from outside
    def face(self, pts, mat, uv=None, smooth=None, seed=None, flat=False, cols=None):
        pts = [Vector(p) for p in pts]
        w = [self.x @ p for p in pts]
        if self.x.determinant() < 0: w.reverse(); pts.reverse(); uv = uv[::-1] if uv else None; cols = cols[::-1] if cols else None
        n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
        if n.length < 1e-10 and len(pts) > 3: n = (pts[2] - pts[0]).cross(pts[3] - pts[0])
        if n.length < 1e-10: return
        i = len(self.v); self.v += w; self.f.append(tuple(range(i, i + len(w))))
        if uv is None:
            n.normalize()
            if abs(n.z) > .8: uv = [(p.x, p.y) for p in pts]
            elif abs(n.x) > abs(n.y): uv = [(p.y, p.z / max(.3, math.hypot(n.x, n.y))) for p in pts]
            else: uv = [(p.x, p.z / max(.3, math.hypot(n.x, n.y))) for p in pts]
        if cols: self.vc[len(self.f) - 1] = cols
        self.uv.append(uv); self.m.append((mat, seed, flat)); self.sm.append(smooth)

    def box(self, c, s, mat, bevel=0, skip='', top=None):
        """Axis aligned box by centre and size. skip: any of l r f b t d (d = bottom). Chamfered when bevel > 0 (LOD0)."""
        x, y, z = c; a, b, h = s[0] / 2, s[1] / 2, s[2] / 2
        if bevel and self.hi:
            e = min(bevel, a * .9, b * .9, h * .9)
            def ring(z0, i): return [(x - a + i, y - b, z0), (x + a - i, y - b, z0), (x + a, y - b + i, z0), (x + a, y + b - i, z0), (x + a - i, y + b, z0), (x - a + i, y + b, z0), (x - a, y + b - i, z0), (x - a, y - b + i, z0)]
            def inset(z0): return [(x - a + e, y - b + e, z0)] * 2 + [(x + a - e, y - b + e, z0)] * 2 + [(x + a - e, y + b - e, z0)] * 2 + [(x - a + e, y + b - e, z0)] * 2
            lo, hi = ring(z - h, e), ring(z + h - e, e); tp = inset(z + h)
            for i in range(8):
                j = (i + 1) % 8
                self.face([lo[i], lo[j], hi[j], hi[i]], mat)
                if tp[i] == tp[j]: self.face([hi[i], hi[j], tp[j]], top or mat)
                else: self.face([hi[i], hi[j], tp[j], tp[i]], top or mat)
            self.face([tp[0], tp[2], tp[4], tp[6]], top or mat)
            if 'd' not in skip: self.face(lo[::-1], mat)
            return
        p = [(x - a, y - b, z - h), (x + a, y - b, z - h), (x + a, y + b, z - h), (x - a, y + b, z - h), (x - a, y - b, z + h), (x + a, y - b, z + h), (x + a, y + b, z + h), (x - a, y + b, z + h)]
        for k, q in (('b', (0, 1, 5, 4)), ('r', (1, 2, 6, 5)), ('f', (2, 3, 7, 6)), ('l', (3, 0, 4, 7)), ('t', (4, 5, 6, 7)), ('d', (3, 2, 1, 0))):
            if k not in skip: self.face([p[i] for i in q], (top or mat) if k == 't' else mat)

    def span(self, x0, x1, y0, y1, z0, z1, mat, bevel=0, skip='', top=None):
        self.box(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), mat, bevel, skip, top)

    def beam(self, a, b, w, h, mat, caps=True, up=(0, 0, 1)):
        a, b = Vector(a), Vector(b); d = (b - a).normalized(); u = Vector(up)
        if abs(d.dot(u)) > .98: u = Vector((0, 1, 0))
        r = d.cross(u).normalized() * w / 2; u = r.cross(d).normalized() * h / 2
        A = [a - r - u, a + r - u, a + r + u, a - r + u]; B = [q + b - a for q in A]
        for i in range(4):
            j = (i + 1) % 4; self.face([A[j], A[i], B[i], B[j]], mat)
        if caps: self.face(A, mat); self.face(B[::-1], mat)

    def cyl(self, a, b, r0, r1, n, mat, caps='ab', smooth=True, start=0.0):
        if self.lod: n = max(4, n * 2 // (3 if self.lod == 1 else 5))
        a, b = Vector(a), Vector(b); d = (b - a).normalized(); L = (b - a).length
        u = Vector((1, 0, 0)) if abs(d.x) < .9 else Vector((0, 1, 0))
        s = d.cross(u).normalized(); t = d.cross(s).normalized()
        dirs = [s * math.cos(2 * math.pi * (i / n) + start) + t * math.sin(2 * math.pi * (i / n) + start) for i in range(n)]
        A = [a + q * r0 for q in dirs]; B = [b + q * r1 for q in dirs]; c = 2 * math.pi * max(r0, r1)
        for i in range(n):
            j = (i + 1) % n; uv = [(c * i / n, 0), (c * (i + 1) / n, 0), (c * (i + 1) / n, L), (c * i / n, L)]
            sl = (r0 - r1) / max(L, 1e-6)
            nn = [(self.x.to_3x3() @ (dirs[q] + d * sl)).normalized() for q in (i, j, j, i)] if smooth else None
            if r1 < 1e-5: self.face([A[i], A[j], b], mat, uv[:3], nn and nn[:3])
            elif r0 < 1e-5: self.face([a, B[j], B[i]], mat, [uv[0], uv[2], uv[3]], nn and [nn[0], nn[2], nn[3]])
            else: self.face([A[i], A[j], B[j], B[i]], mat, uv, nn)
        if 'a' in caps and r0 > 1e-5: self.face(A[::-1], mat)
        if 'b' in caps and r1 > 1e-5: self.face(B, mat)

    def lathe(self, prof, n, mat, smooth=True, ribs=0, start=0.0, crease=50):
        """prof: [(radius, z)] from bottom to top, or (radius, z, Mat)."""
        if self.lod: n = max(5, n * 2 // (3 if self.lod == 1 else 5))
        cs = [(math.cos(2 * math.pi * i / n + start), math.sin(2 * math.pi * i / n + start)) for i in range(n)]
        seg = []
        for q in range(len(prof) - 1):
            (r0, z0), (r1, z1) = prof[q][:2], prof[q + 1][:2]; L = math.hypot(r1 - r0, z1 - z0) or 1e-6
            seg.append(((z1 - z0) / L, -(r1 - r0) / L))
        def nrm(q, end):
            a = seg[q]; o = q + 1 if end else q - 1
            if 0 <= o < len(seg):
                b = seg[o]
                if a[0] * b[0] + a[1] * b[1] > math.cos(math.radians(crease)): return ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
            return a
        m3 = self.x.to_3x3()
        for q in range(len(prof) - 1):
            (r0, z0), (r1, z1) = prof[q][:2], prof[q + 1][:2]; mm = prof[q][2] if len(prof[q]) > 2 else mat
            n0, n1 = nrm(q, 0), nrm(q, 1); L = math.hypot(r1 - r0, z1 - z0)
            for i in range(n):
                j = (i + 1) % n; c, d = cs[i], cs[j]; k = 2 * math.pi * max(r0, r1) / n
                pts = [(c[0] * r0, c[1] * r0, z0), (d[0] * r0, d[1] * r0, z0), (d[0] * r1, d[1] * r1, z1), (c[0] * r1, c[1] * r1, z1)]
                ns = [m3 @ Vector((c[0] * n0[0], c[1] * n0[0], n0[1])), m3 @ Vector((d[0] * n0[0], d[1] * n0[0], n0[1])), m3 @ Vector((d[0] * n1[0], d[1] * n1[0], n1[1])), m3 @ Vector((c[0] * n1[0], c[1] * n1[0], n1[1]))]
                uv = [(k * i, 0), (k * (i + 1), 0), (k * (i + 1), L), (k * i, L)]
                keep = [0, 1, 2, 3]
                if r0 < 1e-5: keep = [0, 2, 3]
                elif r1 < 1e-5: keep = [0, 1, 2]
                self.face([pts[w] for w in keep], mm, [uv[w] for w in keep], [ns[w].normalized() for w in keep] if smooth else None)

    def lathe_at(self, x, y, z, prof, n, mat, **kw):
        with self.at(x, y, z): self.lathe(prof, n, mat, **kw)

    def tube(self, pts, r, n, mat, caps=True):
        if self.lod: n = max(3, n * 2 // (3 if self.lod == 1 else 5))
        if self.far and len(pts) > 3:
            pts = [pts[0], pts[len(pts) // 2], pts[-1]]
            if isinstance(r, (list, tuple)): r = [r[0], r[len(r) // 2], r[-1]]
        pts = [Vector(p) for p in pts]; rings = []; ref = None
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            if ref is None: ref = Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((1, 0, 0))
            s = d.cross(ref).normalized(); t = d.cross(s).normalized(); ref = s.cross(d)
            rr = r[i] if isinstance(r, (list, tuple)) else r
            rings.append([(p + (s * math.cos(2 * math.pi * q / n) + t * math.sin(2 * math.pi * q / n)) * rr, s * math.cos(2 * math.pi * q / n) + t * math.sin(2 * math.pi * q / n)) for q in range(n)])
        L = 0; m3 = self.x.to_3x3()
        for i in range(len(pts) - 1):
            l = (pts[i + 1] - pts[i]).length
            for q in range(n):
                w = (q + 1) % n; A, B = rings[i], rings[i + 1]
                self.face([A[q][0], A[w][0], B[w][0], B[q][0]], mat, [(q * .1, L), (q * .1 + .1, L), (q * .1 + .1, L + l), (q * .1, L + l)], [(m3 @ e).normalized() for e in (A[q][1], A[w][1], B[w][1], B[q][1])])
            L += l
        if caps: self.face([e[0] for e in rings[0]][::-1], mat); self.face([e[0] for e in rings[-1]], mat)

    def prism(self, poly, z0, z1, mat, top=None, bottom=False):
        """Vertical extrusion of a CCW polygon (list of x, y)."""
        n = len(poly)
        for i in range(n):
            a, b = poly[i], poly[(i + 1) % n]; self.face([(*a, z0), (*b, z0), (*b, z1), (*a, z1)], mat)
        self.face([(*p, z1) for p in poly], top or mat)
        if bottom: self.face([(*p, z0) for p in poly][::-1], mat)

    def blob(self, c, r, mat, sub=1, jitter=.16, squash=1.0, shade_low=.72, seed=0):
        """Irregular leafy / rocky mass from a jittered icosphere with a darker underside."""
        if jitter > 0 and mat.cls in (LEAF, STONE): return self.organic(c, r, mat, sub, jitter, squash, shade_low, seed)
        import bmesh
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=max(1, sub if self.hi else sub - 1), radius=1)
        rg = random.Random(seed * 7919 + 13); c = Vector(c); rr = r if isinstance(r, (tuple, list)) else (r, r, r * squash)
        for v in bm.verts:
            v.co *= 1 + rg.uniform(-jitter, jitter); v.co = Vector((v.co.x * rr[0], v.co.y * rr[1], v.co.z * rr[2]))
        bm.normal_update(); m3 = self.x.to_3x3().inverted().transposed(); soft = mat.cls in (LEAF, METAL)
        for f in bm.faces:
            zc = f.calc_center_median().z / rr[2]; col = shade(mat.col, shade_low + (1.12 - shade_low) * (zc * .5 + .5) + rg.uniform(-.05, .05))
            self.face([c + v.co for v in f.verts], Mat(mat.cls, col, mat.tint), None, [(m3 @ (v.normal * .75 + f.normal * .25)).normalized() for v in f.verts] if soft else None)
        bm.free()

    def organic(self, c, r, mat, sub=1, jitter=.16, squash=1.0, shade_low=.72, seed=0):
        """Foliage and boulders: a smooth lumpy body from coherent noise; near foliage also carries real little leaves."""
        import bmesh
        from mathutils import noise
        leaf = mat.cls == LEAF; c = Vector(c); rr = r if isinstance(r, (tuple, list)) else (r, r, r * squash); big = max(rr)
        n = max(1, min(sub, 2) + (1 if big > .16 else 0)) if self.hi else max(1, sub - (0 if big > .5 else 1))
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=n, radius=1); rg = random.Random(seed * 7919 + 13); off = Vector((seed * 3.7 + 1.3, seed * 1.9, seed * 5.1))
        for v in bm.verts:
            d = v.co.normalized(); w = noise.noise(d * 1.4 + off) + .5 * noise.noise(d * 3.1 + off) + (0 if leaf else .3 * abs(noise.noise(d * 5.0 + off)))
            v.co = d * (1 + jitter * 1.7 * w); v.co = Vector((v.co.x * rr[0], v.co.y * rr[1], v.co.z * rr[2]))
        bm.normal_update(); m3 = self.x.to_3x3().inverted().transposed(); keep = 1 if leaf else .86
        def tone(v): m = v.co; return shade(mat.col, shade_low + (1.12 - shade_low) * (m.z / rr[2] * .5 + .5) + .22 * noise.noise(m * (2.2 / big) + off) + (.16 * noise.noise(m * (6 / big) + off)))
        for f in bm.faces: self.face([c + v.co for v in f.verts], mat, None, [(m3 @ (v.normal * keep + f.normal * (1 - keep))).normalized() for v in f.verts], cols=[tone(v) for v in f.verts])
        if leaf and self.hi and big > .16:
            faces = [f for f in bm.faces if f.normal.z > -.55]; L = min(.13, max(.05, big * .24))
            for q in range(int(min(170, 240 * big)) if big > .24 else 16):
                f = rg.choice(faces); a, b = sorted((rg.random(), rg.random())); v = f.verts; p = v[0].co * a + v[1].co * (b - a) + v[2].co * (1 - b); nn = f.normal
                t = Vector((rg.uniform(-1, 1), rg.uniform(-1, 1), rg.uniform(-.7, .5))); t = (t - nn * t.dot(nn)).normalized() if t.length > .1 else nn.orthogonal(); o = (t + nn * rg.uniform(.35, 1.0)).normalized(); s = nn.cross(o).normalized(); l = L * rg.uniform(.7, 1.25)
                pts = [p - nn * L * .1, p + o * l * .5 - s * l * .3, p + o * l, p + o * l * .5 + s * l * .3]; up = (m3 @ (nn * .8 + Vector((0, 0, .5)))).normalized()
                col = Mat(LEAF, shade(mat.col, .95 + .28 * (p.z / rr[2] * .5 + .5) + rg.uniform(-.14, .16)), mat.tint)
                self.face([c + x for x in pts], col, None, [up] * 4, cols=[shade(col.col, .8), col.col, shade(col.col, 1.12), col.col])
        bm.free()

    def crag(self, rx, ry, h, seed=0, rock='#8C857A', moss='#5F7A48', base=-2.0, segs=92, rings=36):
        """Sea rock as one eroded mass: ridges, ledges and gullies, wet dark foot, growth where it is flat enough to hold soil."""
        from mathutils import noise
        if not self.hi: segs, rings = segs // 2, rings // 2
        off = Vector((seed * 11.3, seed * 4.7, seed * 2.9)); rg = random.Random(seed + 5)
        def height(x, y):
            u, v = x / rx, y / ry; p = Vector((u * 1.5, v * 1.5, 0)) + off; d = math.hypot(u, v); edge = 1 + .20 * noise.noise(Vector((math.cos(math.atan2(v, u)) * 1.3, math.sin(math.atan2(v, u)) * 1.3, 3)) + off)
            t = max(0, 1 - (d / edge) ** 2.4); ridge = 1 - abs(noise.noise(p * 1.25)) * 1.9; big_ = .62 + .55 * noise.noise(p * .8 + Vector((7, 1, 0)))
            z = h * t ** .62 * max(.12, big_ * .62 + ridge * .42) + h * .13 * (1 - 2.4 * abs(noise.noise(p * 3.1))) * min(1, t * 3) + h * .06 * (1 - 2.4 * abs(noise.noise(p * 7.5))) * min(1, t * 4)
            step = h * .115; k = z / step; f = k - math.floor(k); return base + (h * .0 - base) * min(1, t * 5) + (math.floor(k) + (f * f * (3 - 2 * f)) * .55 + f * .45) * step
        grid = []
        for i in range(rings + 1):
            q = (i / rings) ** .8; row = []
            for j in range(segs):
                a = 2 * math.pi * (j + .5 * (i % 2)) / segs; x, y = rx * 1.12 * q * math.cos(a), ry * 1.12 * q * math.sin(a); row.append(Vector((x, y, height(x, y))))
            grid.append(row)
        nor = [[Vector() for _ in range(segs)] for _ in range(rings + 1)]; tris = []
        for i in range(rings):
            for j in range(segs):
                j2 = (j + 1) % segs; s = i % 2; A, B, C, D = (i, j), (i + 1, j), (i + 1, j2), (i, j2)
                for t in (((A, B, D), (D, B, C)) if not s else ((A, B, C), (A, C, D))):
                    p = [grid[a][b] for a, b in t]; n = (p[1] - p[0]).cross(p[2] - p[0])
                    if i == 0 and n.length < 1e-6: continue
                    tris.append((t, n.normalized() if n.length > 1e-9 else Vector((0, 0, 1))))
                    for a, b in t: nor[a][b] += n
        top = sum((nor[0][j] for j in range(segs)), Vector())
        for j in range(segs): nor[0][j] = top
        m3 = self.x.to_3x3().inverted().transposed()
        for t, n in tris:
            p = [grid[a][b] for a, b in t]; m = (p[0] + p[1] + p[2]) / 3; vn = [nor[a][b].normalized() for a, b in t]; green = 0; cols = []
            for q, qn in zip(p, vn):
                w = noise.noise(q * (6 / rx) + off); g2 = noise.noise(q * (17 / rx) + off); crack = max(0, 1 - abs(noise.noise(Vector((q.x * 14 / rx, q.y * 14 / rx, q.z * 5 / rx)) + off)) * 9); c = shade(rock, (.96 + .26 * w + .20 * g2 + .13 * math.sin(q.z * 26 / h + 3 * w) + .12 * qn.z) * (1 - .38 * crack))
                a = max(0, min(1, (qn.z - .72 + .25 * w) * 5)) * max(0, min(1, (q.z / h - .16) * 6)); green += a / 3; c = mix(c, shade(moss, .95 + .4 * g2), a)
                k = max(0, min(1, q.z / (h * (.13 + .04 * w)))); cols.append(mix(shade(rock, .40), c, k * k * (3 - 2 * k)))     # wet and weed-dark at the waterline
            self.face(p, Mat(LEAF if green > .6 else STONE, rock), None, [(m3 @ (q * .74 + n * .26)).normalized() for q in vn], cols=cols)
        self.crag_height = height

    # ---- architecture: a facade frame has x along the wall, y outwards, z up ------------------
    def side(self, which, w, d, cx=0, cy=0, z=0):
        """Enter the frame of one side of a w x d footprint centred on (cx, cy). Returns (context, length)."""
        o = {'f': (cx, cy + d / 2, 0, w), 'b': (cx, cy - d / 2, 180, w), 'l': (cx - w / 2, cy, 90, d), 'r': (cx + w / 2, cy, -90, d)}[which]
        return self.at(o[0], o[1], z, o[2]), o[3]

    def wall(self, u0, u1, v0, v1, mat, holes=(), reveal=.16, rmat=None, split=None):
        """Wall with real rectangular openings (u0, u1, v0, v1) and their reveals."""
        def q(a, b, c, d): self.face([(b, 0, c), (a, 0, c), (a, 0, d), (b, 0, d)], mat, flat=True)
        holes = [h for h in holes if h[1] > u0 and h[0] < u1] if self.hi else []
        us = sorted({u0, u1, *[min(max(h[0], u0), u1) for h in holes], *[min(max(h[1], u0), u1) for h in holes]})
        for a, b in zip(us, us[1:]):
            c = v0; m = (a + b) / 2
            for h in sorted((h for h in holes if h[0] < m < h[1]), key=lambda h: h[2]):
                if h[2] > c + 1e-4: q(a, b, c, h[2])
                c = max(c, h[3])
            if c < v1 - 1e-4: q(a, b, c, v1)
        r = rmat or mat.dark(.86)
        if reveal:
            for a, b, c, d in holes:
                e = -reveal
                self.face([(a, e, c), (a, 0, c), (a, 0, d), (a, e, d)], r); self.face([(b, 0, c), (b, e, c), (b, e, d), (b, 0, d)], r)   # all four look into the opening
                self.face([(a, e, d), (a, 0, d), (b, 0, d), (b, e, d)], r)
                if c > v0 + 1e-4: self.face([(a, 0, c), (a, e, c), (b, e, c), (b, 0, c)], r)

    def pane(self, a, b, c, d, y, mat=None, seed=None):
        self.face([(b, y, c), (a, y, c), (a, y, d), (b, y, d)], mat or P.glass, [(1, 0), (0, 0), (0, 1), (1, 1)], seed=self.rng.random() if seed is None else seed)

    def window(self, u, v, w, h, style='pvc2', frame=None, sill=True, trim=None, recess=.16, sash=.07):
        """Window centred on u with its bottom at v. Style pvc1/pvc2/pvc3 = number of lights, 't' adds a transom, 'french' reaches the floor."""
        fr = frame or P.pvc; a, b, c, d = u - w / 2, u + w / 2, v, v + h
        if self.far:
            self.pane(a, b, c, d, .018)
            return
        if not self.hi:
            y = .015
            self.face([(b, y, c), (a, y, c), (a, y, d), (b, y, d)], fr)
            self.pane(a + sash, b - sash, c + sash, d - sash, y + .012)
            if trim and self.lod == 1: self.span(a - .12, b + .12, 0, .06, d, d + .14, trim, skip='bd')
            return
        y = -recess + .05
        def bar(a0, b0, c0, d0): self.face([(b0, y, c0), (a0, y, c0), (a0, y, d0), (b0, y, d0)], fr)
        bar(a, b, c, c + sash); bar(a, b, d - sash, d); bar(a, a + sash, c + sash, d - sash); bar(b - sash, b, c + sash, d - sash)
        n = 3 if '3' in style else 2 if '2' in style else 1
        for i in range(1, n):
            m = a + (b - a) * i / n; bar(m - sash * .55, m + sash * .55, c + sash, d - sash)
        if 't' in style: bar(a + sash, b - sash, c + h * .70 - sash * .4, c + h * .70 + sash * .4)
        self.pane(a + sash * .5, b - sash * .5, c + sash * .5, d - sash * .5, y - .035)
        if sill: self.span(a - .09, b + .09, -recess + .05, .09, c - .07, c, sill if isinstance(sill, Mat) else P.slab, skip='b')
        if trim:
            t = .11; o = .045
            self.span(a - t, a, 0, o, c, d + t, trim, skip='bd'); self.span(b, b + t, 0, o, c, d + t, trim, skip='bd'); self.span(a, b, 0, o, d, d + t, trim, skip='blr')

    def hole(self, u, v, w, h): return (u - w / 2, u + w / 2, v, v + h)

    def door(self, u, w, h, mat, v=0, recess=.22, glass=True, frame=None, step=True, canopy=None, leafs=1):
        fr = frame or P.dark; a, b = u - w / 2, u + w / 2; y = -recess + .05 if self.hi else .015
        if self.far:
            self.face([(b, .018, v), (a, .018, v), (a, .018, v + h), (b, .018, v + h)], mat)
            return
        self.face([(b, y, v), (a, y, v), (a, y, v + h), (b, y, v + h)], fr)
        lw = (w - .10 * (leafs + 1)) / leafs
        for i in range(leafs):
            c = a + .10 + i * (lw + .10); e = c + lw; z = y + .03
            self.face([(e, z, v + .04), (c, z, v + .04), (c, z, v + h - .12), (e, z, v + h - .12)], mat)
            if glass: self.pane(c + .13, e - .13, v + h * .45, v + h - .26, z + .012)
            if self.hi:
                self.span(c + .13, e - .13, z, z + .025, v + .22, v + h * .38, mat.dark(1.12), skip='bd')
                hx = e - .12 if i == 0 else c + .12; self.span(hx - .02, hx + .02, z, z + .06, v + .95, v + 1.15, P.chrome, skip='b')
        if step: self.span(a - .18, b + .18, 0, .42, v - .02 if v > .1 else 0, v + .06 if v > .1 else .12, P.slab, skip='bd')
        if canopy: self.span(a - .28, b + .28, 0, .85, v + h + .14, v + h + .24, canopy, bevel=.03, skip='')

    def balcony(self, u, v, w, d, kind='iron', slab=None, rail=None, body=None):
        """Balcony slab with its top at height v. kind: iron | solid | glass | mixed"""
        s = slab or P.slab; r = rail or P.iron; a, b = u - w / 2, u + w / 2
        if self.far:
            self.span(a, b, 0, d, v - .16, v, s, skip='bd')
            if kind in ('solid', 'mixed'):
                m = body or P.white; hh = 1.0 if kind == 'solid' else .55
                self.face([(b, d, v), (a, d, v), (a, d, v + hh), (b, d, v + hh)], m)
            return
        self.span(a, b, 0, d, v - .16, v, s, bevel=.03, skip='b' if not self.hi else '')
        H = 1.0
        if kind == 'solid' or kind == 'mixed':
            t = .10; hh = H if kind == 'solid' else .55; m = body or P.white
            for q in ((a, b, d - t, d), (a, a + t, 0, d - t), (b - t, b, 0, d - t)): self.span(*q, v, v + hh, m, skip='d')
            if self.hi: self.span(a - .03, b + .03, d - t - .03, d + .03, v + hh, v + hh + .05, s, skip='d')
            if kind == 'mixed': self.rail_run([(a + .05, 0), (a + .05, d - .05), (b - .05, d - .05), (b - .05, 0)], v + hh, H - hh, r, bars=False)
        elif kind == 'glass':
            g = Mat(PAINT, '#7E9BA6')
            for q in (((a, d), (b, d)), ((a, 0), (a, d)), ((b, d), (b, 0))):
                p0, p1 = q; self.face([(*p1, v + .08), (*p0, v + .08), (*p0, v + H - .05), (*p1, v + H - .05)], g); self.face([(*p0, v + .08), (*p1, v + .08), (*p1, v + H - .05), (*p0, v + H - .05)], g)
            self.rail_run([(a, 0), (a, d), (b, d), (b, 0)], v, H, P.chrome, bars=False)
        else: self.rail_run([(a + .04, 0), (a + .04, d - .04), (b - .04, d - .04), (b - .04, 0)], v, H, r)

    def rail_run(self, pts, z, h, mat, bars=True, gap=.24):
        """Railing along a 2D path. Bars are double sided strips so a balcony stays inside the budget."""
        if self.far: return
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            L = math.hypot(x1 - x0, y1 - y0)
            self.beam((x0, y0, z + h), (x1, y1, z + h), .05, .05, mat, caps=False)
            if not self.hi:
                if bars:
                    g = Mat(mat.cls, mix(mat.col, '#8d8f90', .45))
                    self.face([(x0, y0, z + .1), (x1, y1, z + .1), (x1, y1, z + h * .55), (x0, y0, z + h * .55)], g); self.face([(x1, y1, z + .1), (x0, y0, z + .1), (x0, y0, z + h * .55), (x1, y1, z + h * .55)], g)
                continue
            self.beam((x0, y0, z + .10), (x1, y1, z + .10), .03, .03, mat, caps=False)
            if bars:
                n = max(2, int(L / gap)); dx, dy = (x1 - x0) / L * .014, (y1 - y0) / L * .014
                for i in range(1, n):
                    x, y = x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n
                    q = [(x - dx, y - dy, z + .1), (x + dx, y + dy, z + .1), (x + dx, y + dy, z + h), (x - dx, y - dy, z + h)]
                    self.face(q, mat); self.face(q[::-1], mat)
            self.beam((x0, y0, z), (x0, y0, z + h), .045, .045, mat, caps=False)

    def shopfront(self, u, w, h, sign=None, awn=None, frame=None, door_at=.72, v=0, recess=.30, sign_h=.62, plinth=.42, awn_d=1.05, base=None):
        """Glazed shop bay: stall riser, display window, recessed door, fascia sign and awning."""
        fr = frame or P.dark; a, b = u - w / 2, u + w / 2; top = v + h - sign_h; y = -recess + .06 if self.hi else .015
        if self.far:
            self.pane(a, b, v + plinth * .5, top, .018, P.shop)
            if sign: self.face([(b, .06, top + .04), (a, .06, top + .04), (a, .06, v + h), (b, .06, v + h)], sign)
            if awn:
                z1, z0 = top + .02, top - .42
                self.face([(b, awn_d, z0), (a, awn_d, z0), (a, .02, z1), (b, .02, z1)], awn)
            return
        dw = min(1.0, w * .36); dc = a + w * door_at; dl, dr = dc - dw / 2, dc + dw / 2
        self.face([(b, y, v), (a, y, v), (a, y, top), (b, y, top)], fr)
        for (p, q) in ((a, dl), (dr, b)):
            if q - p < .3: continue
            self.pane(p + .07, q - .07, v + plinth, top - .08, y + .012, P.shop)
            if self.hi: self.span(p, q, y, y + .10, v, v + plinth - .02, base or P.plinth, skip='bd')
            if self.hi and q - p > 1.7: m = (p + q) / 2; self.span(m - .03, m + .03, y, y + .05, v + plinth, top - .08, fr, skip='btd')
        self.pane(dl + .1, dr - .1, v + .3, top - .18, y + .02, P.shop)
        if self.hi: self.span(dr - .17, dr - .13, y, y + .09, v + .95, v + 1.35, P.chrome, skip='b')
        if sign:
            self.span(a, b, 0, .14, top + .04, v + h, sign, bevel=.02, skip='b')
            if self.hi: self.lettering(u, top + .04 + (sign_h - .04) * .5, w * .62, sign_h * .34, .15, Mat(PAINT, '#F4EBD6'))
        if awn:
            z1, z0 = top + .02, top - .42; d = awn_d; n = max(3, int(w / .42)) if self.hi else 1
            for i in range(n):
                p, q = a + w * i / n, a + w * (i + 1) / n; m = awn if i % 2 == 0 else Mat(FABRIC, '#EFE8D8')
                self.face([(q, d, z0), (p, d, z0), (p, .02, z1), (q, .02, z1)], m); self.face([(p, d, z0), (q, d, z0), (q, .02, z1), (p, .02, z1)], m.dark(.55))
                self.face([(q, d, z0 - .17), (p, d, z0 - .17), (p, d, z0), (q, d, z0)], m); self.face([(p, d, z0 - .17), (q, d, z0 - .17), (q, d, z0), (p, d, z0)], m.dark(.6))
            if self.hi:
                for x in (a + .05, b - .05): self.beam((x, .05, z0 - .05), (x, d - .02, z0 - .02), .03, .03, P.iron)

    def lettering(self, u, v, w, h, y, mat, text=None):
        """Raised stroke lettering that fits into w x h; without a text a generic shop word is picked."""
        text = text or self.rng.choice(WORDS); adv = [.42 if c == ' ' else .66 if c in 'Iİ1' else .95 for c in text]
        k = min(1.0, w / (sum(adv) * h * .92)); hh = h * (.6 + .4 * k); cw = hh * .92 * k; x = u + sum(adv) * cw / 2
        for c, ad in zip(text, adv):
            gw = cw * (ad - .2)
            for (x0, z0, x1, z1) in GLYPH.get(c, ()):
                p, q = Vector((x - x0 * gw, y, v - hh / 2 + z0 * hh)), Vector((x - x1 * gw, y, v - hh / 2 + z1 * hh)); d = (q - p).normalized(); t = hh * .075
                n = Vector((-d.z, 0, d.x)) * t; e = d * t * (.9 if abs(d.x) < .1 or abs(d.z) < .1 else .3); f = [p - e - n, q + e - n, q + e + n, p - e + n]
                nn = (f[1] - f[0]).cross(f[2] - f[0]); self.face(f if nn.y > 0 else f[::-1], mat)
            x -= ad * cw

    def shutter(self, u, w, h, mat, v=0, recess=.18):
        a, b = u - w / 2, u + w / 2; y = -recess + .05 if self.hi else .015
        if self.far:
            self.face([(b, .018, v), (a, .018, v), (a, .018, v + h), (b, .018, v + h)], mat)
            return
        n = 9 if self.hi else 1
        for i in range(n):
            z0, z1 = v + h * i / n, v + h * (i + 1) / n
            self.face([(b, y, z0), (a, y, z0), (a, y + (.035 if self.hi else 0), z1), (b, y + (.035 if self.hi else 0), z1)], mat)
        self.span(a - .05, b + .05, y, .10, v + h - .02, v + h + .22, mat.dark(.8), skip='b')

    def band(self, w, d, z0, z1, out, mat, cx=0, cy=0, bevel=0):
        """Horizontal string course / cornice around a footprint."""
        if self.far and (z1 - z0) < .28: return
        a, b = w / 2 + out, d / 2 + out
        self.span(cx - a, cx + a, cy - b, cy + b, z0, z1, mat, bevel=bevel, skip='' if out > .12 else 'd')

    def hip(self, w, d, z, rise, eave, mat, cx=0, cy=0, soffit=None, fascia=.16, ridge=True):
        """Hipped roof with overhang, fascia, soffit and ridge caps. w is the long side when w >= d."""
        a, b = w / 2 + eave, d / 2 + eave; f = fascia; s = soffit or P.white
        with self.at(cx, cy, z):
            if not self.far:
                self.face([(-a, -b, 0), (-a, b, 0), (a, b, 0), (a, -b, 0)], s)
                for p, q in (((-a, -b), (a, -b)), ((a, -b), (a, b)), ((a, b), (-a, b)), ((-a, b), (-a, -b))): self.face([(*p, 0), (*q, 0), (*q, f), (*p, f)], s)
            if w >= d: r0, r1 = (-(a - b), 0), (a - b, 0)
            else: r0, r1 = (0, -(b - a)), (0, b - a)
            T = f + rise; e = .05; A, B = a + e, b + e; c = [(-A, -B, f), (A, -B, f), (A, B, f), (-A, B, f)]; R0, R1 = (*r0, T), (*r1, T)
            sl = math.hypot(min(a, b), rise)
            def slope(p, along):
                L = [(q[0] if along == 'x' else q[1]) for q in p]; return [(l, (q[2] - f) / max(rise, .01) * sl) for l, q in zip(L, p)]
            faces = [([c[0], c[1], R1, R0], 'x'), ([c[2], c[3], R0, R1], 'x'), ([c[1], c[2], R1], 'y'), ([c[3], c[0], R0], 'y')] if w >= d else [([c[0], c[1], R0], 'x'), ([c[2], c[3], R1], 'x'), ([c[1], c[2], R1, R0], 'y'), ([c[3], c[0], R0, R1], 'y')]
            for p, al in faces: self.face(p, mat, slope(p, al))
            if not self.far:
                for p, q in ((c[0], c[1]), (c[1], c[2]), (c[2], c[3]), (c[3], c[0])): self.face([(q[0] * .985, q[1] * .985, f - .03), (p[0] * .985, p[1] * .985, f - .03), p, q], mat.dark(.7))
            if ridge and self.hi:
                m = mat.dark(.82); up = .03
                for p, q in ((R0, R1), (c[0], R0), (c[3], R0) if w >= d else (c[1], R0), (c[1], R1) if w >= d else (c[3], R1), (c[2], R1)):
                    p, q = Vector(p), Vector(q)
                    if (p - q).length > .1: self.beam(p + Vector((0, 0, up)), q + Vector((0, 0, up)), .20, .10, m, caps=False)

    def gable(self, w, d, z, rise, eave, mat, wallmat, cx=0, cy=0, soffit=None, verge=.3):
        """Gabled roof, ridge along x."""
        a, b = w / 2 + verge, d / 2 + eave; s = soffit or P.wood_d; t = .14; dz = rise * eave / (d / 2)
        with self.at(cx, cy, z):
            for sx, r in ((1, 0), (-1, 1)):
                p = [(sx * w / 2, -d / 2, 0), (sx * w / 2, d / 2, 0), (sx * w / 2, 0, rise)]; self.face(p if sx > 0 else p[::-1], wallmat)
            sl = math.hypot(b, rise + dz)
            for sy in (1, -1):
                e = (sy * b, -dz); lo = [(a, e[0], e[1] + t), (-a, e[0], e[1] + t)]; hi = [(-a, 0, rise + t), (a, 0, rise + t)]
                q = lo + hi; uv = [(a, 0), (-a, 0), (-a, sl), (a, sl)]
                self.face(q if sy > 0 else q[::-1], mat, uv if sy > 0 else uv[::-1])
                if not self.far:
                    q = [(x, y, zz - t) for x, y, zz in q]; self.face(q[::-1] if sy > 0 else q, s)
                    q = [(a, e[0], e[1]), (-a, e[0], e[1]), (-a, e[0], e[1] + t), (a, e[0], e[1] + t)]; self.face(q if sy > 0 else q[::-1], mat.dark(.7))
                    for sx in (1, -1):
                        q = [(sx * a, e[0], e[1]), (sx * a, 0, rise), (sx * a, 0, rise + t), (sx * a, e[0], e[1] + t)]; self.face(q if sx * sy < 0 else q[::-1], s)
            if self.hi: self.beam((-a, 0, rise + t + .03), (a, 0, rise + t + .03), .22, .11, mat.dark(.82))

    def flat_roof(self, w, d, z, mat, par, h=.55, t=.18, cx=0, cy=0, cop=None):
        """Flat roof with a parapet, coping and gravel surface."""
        a, b = w / 2, d / 2; c = cop or P.slab
        with self.at(cx, cy, z):
            self.face([(-a, -b, .04), (a, -b, .04), (a, b, .04), (-a, b, .04)], mat)
            if self.far:
                self.span(-a, a, -b, b, 0, h, par, skip='dt')
                return
            for q in ((-a, a, b - t, b), (-a, a, -b, -b + t), (-a, -a + t, -b + t, b - t), (a - t, a, -b + t, b - t)): self.span(*q, 0, h, par, skip='dt');
            o = .05
            for q in ((-a - o, a + o, b - t - o, b + o), (-a - o, a + o, -b - o, -b + t + o), (-a - o, -a + t + o, -b + t + o, b - t - o), (a - t - o, a + o, -b + t + o, b - t - o)): self.span(*q, h, h + .08, c, skip='')

    def chimney(self, x, y, z, h=1.2, s=.55, mat=None):
        if self.far: return
        m = mat or P.brick; self.span(x - s / 2, x + s / 2, y - s / 2, y + s / 2, z, z + h, m, skip='d'); self.span(x - s / 2 - .07, x + s / 2 + .07, y - s / 2 - .07, y + s / 2 + .07, z + h, z + h + .10, P.slab)
        if self.hi:
            for q in (-.13, .13): self.cyl((x + q, y, z + h + .1), (x + q, y, z + h + .36), .08, .07, 6, P.tile_old, caps='b')

    def ac(self, u, v, y=0):
        """Split air conditioner outdoor unit on wall brackets."""
        if self.far: return
        self.span(u - .4, u + .4, y + .06, y + .34, v, v + .55, P.white, bevel=.03, skip='')
        if self.hi:
            with self.at(u + .10, y + .345, v + .275, rx=-90): self.lathe([(.21, 0), (.21, .012), (0, .012)], 10, P.dark, smooth=False)
            for s in (-.3, .3): self.beam((u + s, y, v - .04), (u + s, y + .36, v - .04), .04, .05, P.galv)
            self.tube([(u - .4, y + .15, v + .1), (u - .5, y + .05, v), (u - .5, y + .03, v - .6)], .018, 4, P.white, caps=False)

    def downpipe(self, u, z0, z1, y=.07, mat=None):
        if self.far: return
        m = mat or P.galv; self.cyl((u, y, z0), (u, y, z1), .05, .05, 6, m, caps='')
        if self.hi:
            for z in (z0 + .6, (z0 + z1) / 2, z1 - .5): self.span(u - .08, u + .08, 0, .13, z, z + .05, m, skip='b')

    # ---- finish -------------------------------------------------------------------------------
    def tris(self): return sum(len(f) - 2 for f in self.f)

    def build(self, name, ao=2.2, ground=True, rays=20):
        polys = [list(f) for f in self.f]
        bvh = BVHTree.FromPolygons([tuple(v) for v in self.v], polys, epsilon=0)
        rg = random.Random(5); hemi = []
        for i in range(rays):
            z = math.sqrt((i + .5) / rays); a = i * 2.39996; s = math.sqrt(1 - z * z); hemi.append((s * math.cos(a), s * math.sin(a), z))
        cache = {}
        nrm = []
        for f, sm in zip(self.f, self.sm):
            p = [self.v[i] for i in f]; n = (p[1] - p[0]).cross(p[2] - p[0])
            if n.length < 1e-12 and len(p) > 3: n = (p[2] - p[0]).cross(p[3] - p[0])
            nrm.append(n.normalized())
        me = bpy.data.meshes.new(name); me.from_pydata([tuple(v) for v in self.v], [], polys)
        col = me.color_attributes.new('Col', 'FLOAT_COLOR', 'CORNER'); u0 = me.uv_layers.new(name='UV0'); u1 = me.uv_layers.new(name='UV1')
        loops = []; li = 0; colv, uv0v, uv1v = [], [], []
        for fi, (f, (mat, seed, flat), uv, sm, fn) in enumerate(zip(self.f, self.m, self.uv, self.sm, nrm)):
            vc = self.vc.get(fi)
            cen = sum((self.v[i] for i in f), Vector()) / len(f)
            for k, i in enumerate(f):
                p = self.v[i]; nn = sm[k] if sm else fn; n = nn if vc and sm else fn; key = (round(p.x, 2), round(p.y, 2), round(p.z, 2), round(n.x, 1), round(n.y, 1), round(n.z, 1), flat)
                a = cache.get(key)
                if a is None:
                    if mat.cls == EMIT: a = 1.0
                    elif flat: a = min(1, .82 + .18 * p.z / max(self.wall_h, 1))   # linear in height, so neighbouring wall strips always match
                    else:
                        t = n.orthogonal().normalized(); b = n.cross(t); o = p + (cen - p) * min(.45, .22 / max((cen - p).length, 1e-4)) + n * .015; occ = 0
                        for hx, hy, hz in hemi:
                            d = t * hx + b * hy + n * hz; hit = bvh.ray_cast(o, d, ao)
                            dist = hit[3] if hit[0] is not None else ao
                            if ground and d.z < -1e-3: dist = min(dist, max(0, o.z) / -d.z)
                            occ += 1 - min(1, dist / ao) ** .7
                        a = max(.28, 1 - occ / len(hemi) * .92)
                    cache[key] = a
                loops.append(tuple(nn)); colv += [*(vc[k] if vc else mat.col), a]; uv0v += list(uv[k]); uv1v += [mat.cls, seed if seed is not None else mat.tint]
        col.data.foreach_set('color', colv); u0.data.foreach_set('uv', uv0v); u1.data.foreach_set('uv', uv1v)
        me.normals_split_custom_set(loops); me.materials.append(preview_material()); me.update()
        o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o


def preview_material():
    m = bpy.data.materials.get('WK_Shared')
    if m: return m
    m = bpy.data.materials.new('WK_Shared'); m.use_nodes = True; nt = m.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    vc = nt.nodes.new('ShaderNodeVertexColor'); vc.layer_name = 'Col'; g = nt.nodes.new('ShaderNodeGamma'); g.inputs[1].default_value = 2.2
    mul = nt.nodes.new('ShaderNodeMix'); mul.data_type = 'RGBA'; mul.blend_type = 'MULTIPLY'; mul.inputs[0].default_value = 1
    ins = [i for i in mul.inputs if i.type == 'RGBA']; out = next(o for o in mul.outputs if o.type == 'RGBA')
    nt.links.new(vc.outputs[0], g.inputs[0]); nt.links.new(g.outputs[0], ins[0]); nt.links.new(vc.outputs[1], ins[1]); nt.links.new(out, b.inputs['Base Color']); b.inputs['Roughness'].default_value = .75
    return m


def clear():
    for o in list(bpy.data.objects):
        if o.name.startswith('WKM_') or '_LOD' in o.name: bpy.data.objects.remove(o)
    for m in list(bpy.data.meshes):
        if not m.users: bpy.data.meshes.remove(m)


def make(name, offset=(0, 0, 0), only=None):
    import zlib
    d = MODELS[name]; res = []
    for lod in range(d['lods']):
        if only is not None and lod != only: continue
        k = K(lod, zlib.crc32(name.encode())); d['fn'](k)
        o = k.build(f'{name}_LOD{lod}' if d['lods'] > 1 else f'{name}_LOD0', ao=d['ao'], ground=d.get('ground', True)); o.location = offset; res.append((o, k.tris()))
    return res


def export(name, folder):
    clear(); res = make(name); bpy.ops.object.select_all(action='DESELECT')
    for o, _ in res: o.select_set(True)
    bpy.context.view_layer.objects.active = res[0][0]; os.makedirs(folder, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, name + '.fbx'), use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=False, mesh_smooth_type='OFF', colors_type='LINEAR', add_leaf_bones=False, bake_anim=False)
    return [t for _, t in res]
