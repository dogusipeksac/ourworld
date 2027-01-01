"""Istanbul street set: the neighbourhood fountain that is the quality reference of the art direction, and the
street pieces that used to be untextured spheres and boxes (OW_* files of generate_istanbul_theme_and_wildlife.py).
Each one keeps the origin, footprint, front (+y) and working height of the file it replaces."""
import math, random
from mathutils import Vector
from wk import *
from landmarks import TAU, ring, lead
from faith import pointed, crescent
mar = Mat(MARBLE, '#DDD8CC'); mar_d = Mat(MARBLE, '#C9C3B5'); lst = Mat(STONE, '#CFC4AC'); lst_d = Mat(STONE, '#B3A88F'); foot_ = Mat(STONE, '#9A917D')
verd = Mat(COPPER, '#73917F'); verd_d = Mat(COPPER, '#5C7868'); brass = Mat(METAL, '#B08A3E'); brass_d = Mat(METAL, '#86672D'); wet = Mat(MARBLE, '#8E9388'); water = Mat(PAINT, '#56777A')
soffit = Mat(WOOD, '#6B4A31'); iron = P.iron; damp = '#6F7558'


def tone(k, m, s=.05): return m.of(shade(m.col, 1 + k.rng.uniform(-s, s)))


def ashlar(k, u0, u1, v0, v1, mat, course=.34, block=.58, joint=.013, holes=(), phase=0, soil=.9):
    """Cut stone in real courses: every block is a pillow with chamfered joints and its own tone, soiled towards the ground.
    holes: (u0, u1, v0, v1) left free. Far LODs get one quad."""
    if not k.hi:
        spans = [(u0, u1)]
        for a, b, c, d in holes: spans = [(u0, a), (b, u1)]
        for a, b in spans: k.face([(b, 0, v0), (a, 0, v0), (a, 0, v1), (b, 0, v1)], mat)
        for a, b, c, d in holes:
            if d < v1 - .01: k.face([(b, 0, d), (a, 0, d), (a, 0, v1), (b, 0, v1)], mat)
            if c > v0 + .01: k.face([(b, 0, v0), (a, 0, v0), (a, 0, c), (b, 0, c)], mat)
        return
    n = max(1, round((v1 - v0) / course)); h = (v1 - v0) / n; g = mat.of(shade(mat.col, .46))
    for r in range(n):
        z0, z1 = v0 + r * h, v0 + (r + 1) * h; runs = [(u0, u1)]
        for a, b, c, d in holes:
            if c < z1 - .02 and d > z0 + .02: runs = [q for p, s in runs for q in ((p, min(s, a)), (max(p, b), s)) if q[1] - q[0] > .02]
        for a, b in runs:
            m = max(1, round((b - a) / block)); cuts = [a + (b - a) * i / m for i in range(m + 1)]
            if m > 1 and (r + phase) % 2: w = (b - a) / m; cuts = [a] + [a + w * (i + .5) for i in range(m)] + [b]
            for p, q in zip(cuts, cuts[1:]):
                t = tone(k, mat, .065); e, y = joint, joint * .9
                def c(z): f = max(0, min(1, z / soil)); return mix(mix(t.col, damp, .46), t.col, f ** .7)
                O = [(q, -y, z0), (p, -y, z0), (p, -y, z1), (q, -y, z1)]; I = [(q - e, 0, z0 + e), (p + e, 0, z0 + e), (p + e, 0, z1 - e), (q - e, 0, z1 - e)]
                k.face(I, t, cols=[c(z0), c(z0), c(z1), c(z1)])
                for i in range(4): j = (i + 1) % 4; k.face([O[i], O[j], I[j], I[i]], g, cols=[shade(c(O[w_][2]), .66) for w_ in (i, j)] + [c(O[w_][2]) for w_ in (j, i)])


def moulding(k, w, d, prof, mat, cx=0, cy=0, top=True):
    """Profiled string course around a w x d block. prof: [(projection, z)] from bottom to top; mitred corners, smooth curve."""
    P_ = prof if k.hi else [prof[0], prof[len(prof) // 2], prof[-1]] if k.lod == 1 else [prof[0], prof[-1]]
    R = lambda o, z: [(cx - w / 2 - o, cy - d / 2 - o, z), (cx + w / 2 + o, cy - d / 2 - o, z), (cx + w / 2 + o, cy + d / 2 + o, z), (cx - w / 2 - o, cy + d / 2 + o, z)]
    for (a, z0), (b, z1) in zip(P_, P_[1:]):
        A, B = R(a, z0), R(b, z1)
        for i in range(4): j = (i + 1) % 4; k.face([A[i], A[j], B[j], B[i]], mat)
    if top: k.face(R(*P_[-1]), mat)


def cyma(o0, z0, o1, z1, n=4):
    """S-curve between two offsets."""
    return [(o0 + (o1 - o0) * (.5 - .5 * math.cos(math.pi * i / n)), z0 + (z1 - z0) * i / n) for i in range(n + 1)]


def niche(k, hw, zb, zs, rise, depth, u0, u1, ztop, face_m, back_m, arch_m, n=12):
    """Pointed-arch recess in a wall slab at y = 0: u0..u1 wide, top at ztop; arch ring of alternating voussoirs in front."""
    n = n if k.hi else 6 if k.lod == 1 else 4; A = [(x, zs + z) for x, z in pointed(hw, rise, n)]
    for (xa, za), (xb, zb_) in zip(A, A[1:]): k.face([(xa, 0, za), (xb, 0, zb_), (xb, 0, ztop), (xa, 0, ztop)], face_m, flat=True); k.face([(xa, 0, za), (xa, -depth, za), (xb, -depth, zb_), (xb, 0, zb_)], back_m.dark(.94))
    k.face(([(hw, -depth, zb)] + [(x, -depth, z) for x, z in A] + [(-hw, -depth, zb)])[::-1], back_m)
    for s in (1, -1):
        q = [(s * hw, 0, zb), (s * hw, -depth, zb), (s * hw, -depth, zs), (s * hw, 0, zs)]; k.face(q if s > 0 else q[::-1], back_m.dark(.96))
        a, b = sorted((s * hw, u1 if s > 0 else u0)); k.face([(b, 0, zs), (a, 0, zs), (a, 0, ztop), (b, 0, ztop)], face_m, flat=True)
    if k.far: return
    w, y = .105, .022; C = A; R = (hw * hw + rise * rise) / (2 * hw); c0 = R - hw; top = math.acos(min(1, c0 / (R + w))); h = len(C) // 2
    O = [((R + w) * math.cos(top * i / h) - c0, zs + (R + w) * math.sin(top * i / h)) for i in range(h + 1)]; O += [(-x, z) for x, z in O[-2::-1]]
    for i in range(len(C) - 1):
        m = arch_m[i % 2]; a, b, c, d = C[i], C[i + 1], O[i + 1], O[i]; k.face([(a[0], y, a[1]), (b[0], y, b[1]), (c[0], y, c[1]), (d[0], y, d[1])][::-1], m)
        k.face([(d[0], y, d[1]), (c[0], y, c[1]), (c[0], 0, c[1]), (d[0], 0, d[1])][::-1], m.dark(.9)); k.face([(a[0], 0, a[1]), (b[0], 0, b[1]), (b[0], y, b[1]), (a[0], y, a[1])][::-1], m.dark(.9))


def tap(k, u, y, z):
    """Ottoman lever tap: rosette, turned barrel, butterfly key, drooping spout with its mouth .18 in front and .05 below."""
    if k.far: return
    with k.at(u, y, z, rx=-90):
        k.lathe([(.062, 0), (.062, .008), (.050, .016), (.030, .020), (.026, .030)], 14, brass, crease=35)
        k.lathe([(.020, .02), (.020, .05), (.028, .058), (.028, .070), (.019, .078), (.018, .125), (.024, .132), (.024, .146), (0, .150)], 12, brass, crease=35)
    k.tube([(u, y + .125, z), (u, y + .160, z - .004), (u, y + .178, z - .020), (u, y + .180, z - .050)], [.015, .0145, .013, .0135], 10, brass)
    k.lathe_at(u, y + .066, z + .015, [(.011, 0), (.011, .030), (.016, .036), (.010, .046), (0, .050)], 8, brass, crease=35)
    if k.hi:
        for s in (-1, 1): k.lathe_at(u + s * .026, y + .066, z + .046, [(.007, -.008), (.013, 0), (.007, .009), (0, .011)], 6, brass_d, crease=60); k.beam((u, y + .066, z + .046), (u + s * .030, y + .066, z + .046), .010, .008, brass_d)


def rosette(k, u, y, z, r, mat, n=8):
    """Carved flower in low relief."""
    if not k.hi: return
    for i in range(n):
        a, h = TAU * i / n, TAU / n * .46; tip = (u + r * math.cos(a), y + .004, z + r * math.sin(a)); m = (u + r * .58 * math.cos(a), y + .020, z + r * .58 * math.sin(a)); c = (u, y + .010, z)
        for s in (-1, 1): e = (u + r * .66 * math.cos(a + s * h), y + .003, z + r * .66 * math.sin(a + s * h)); q = [c, e, tip, m] if s < 0 else [c, m, tip, e]; k.face([q[0], q[1], q[2]][::-1], mat); k.face([q[0], q[2], q[3]][::-1], mat)
    with k.at(u, y, z, rx=-90): k.lathe([(r * .24, .004), (r * .20, .022), (0, .030)], 8, mat)


def octa(r, z): return [(r * math.cos(TAU * i / 8 + math.pi / 8), r * math.sin(TAU * i / 8 + math.pi / 8), z) for i in range(8)]


_FONT = []


def text(k, u, v, w, h, y, mat, words):
    """Flat cut lettering (Inter, OFL) centred on (u, v), height h, no wider than w, readable from +y."""
    import bpy, os
    if not _FONT: _FONT.append(bpy.data.fonts.load(os.path.join(bpy.utils.resource_path('LOCAL'), 'datafiles', 'fonts', 'Inter.woff2')))
    c = bpy.data.curves.new('_t', 'FONT'); c.font = _FONT[0]; c.body = words; c.resolution_u = 1; c.offset = .012; o = bpy.data.objects.new('_t', c); me = o.to_mesh()
    xs = [p.co.x for p in me.vertices]; cap = .73; s = min(h / cap, w / (max(xs) - min(xs))); mid = (max(xs) + min(xs)) / 2
    for f in me.polygons:
        q = [me.vertices[i].co for i in f.vertices]; q = [(u - (p.x - mid) * s, y, v + (p.y - cap / 2) * s) for p in q]
        n = (Vector(q[1]) - Vector(q[0])).cross(Vector(q[2]) - Vector(q[0])); k.face(q if n.y > 0 else q[::-1], mat)
    o.to_mesh_clear(); bpy.data.objects.remove(o); bpy.data.curves.remove(c)


@model('Street_Fountain', cat='landmark', lods=3, ao=.9)
def fountain(k):
    """Neighbourhood fountain: cut limestone body, marble front with a pointed niche, two brass taps over a deep trough, inscription,
    moulded cornice, timber eave and a weathered copper dome. Spout mouths at x +-.28, y .80, z 1.11; water at z .60."""
    W, D, H = 1.60, 1.16, 2.52; hw, hd = W / 2, D / 2; f = math.pi / 8
    # ground: worn paving ring, two steps
    if k.far:
        k.lathe([(1.46, 0), (1.42, .20)], 8, foot_, smooth=False, start=f); k.face(octa(1.42, .20), lst_d)
    else:
        k.lathe([(1.78, 0), (1.74, .035), (1.46, .035)], 8, foot_.dark(.86), smooth=False, start=f)
        for r, z0, z1, m in ((1.47, .03, .125, foot_), (1.33, .125, .225, lst_d)):
            e = .016; k.lathe([(r, z0), (r, z1 - e), (r - e, z1), (r - .22, z1)], 8, m, smooth=False, start=f)
        k.face(octa(1.14, .225), lst_d)
    # body
    z0 = .225
    k.span(-hw - .05, hw + .05, -hd - .05, hd + .05, z0, z0 + .16, foot_, bevel=.025, skip='d'); b0 = z0 + .16
    for s, L in (('l', D), ('r', D), ('b', W)):
        with k.side(s, W, D)[0]:
            if s == 'b' and not k.far: ashlar(k, -L / 2, L / 2, b0, 1.46, lst, holes=[(-.42, .42, b0, 1.46)]); niche(k, .42, b0, 1.46, .48, .07, -L / 2, L / 2, H, lst, mar_d, (lst_d, mar_d), 10); rosette(k, 0, -.07, 1.52, .15, mar)
            else: ashlar(k, -L / 2, L / 2, b0, H, lst, phase=s == 'r')
    # the front: marble slab with the niche
    fy = hd + .05
    with k.at(0, fy, 0):
        k.span(-hw + .10, hw - .10, -.05, 0, b0, H - .02, mar, skip='fbd') if not k.far else None
        for s in (-1, 1):
            a, b = sorted((s * .50, s * (hw - .10))); k.face([(b, 0, b0), (a, 0, b0), (a, 0, 1.47), (b, 0, 1.47)], mar, cols=[mix(mar.col, damp, .34)] * 2 + [mar.col] * 2)
            if k.hi:   # sunk panels beside the niche
                c, d = a + .045, b - .045
                for p, q, r, t in ((c, d, .62, .625), (c, d, 1.395, 1.40)): k.span(p, q, 0, .012, r, t, mar_d, skip='b')
                for p, q in ((c, c + .008), (d - .008, d)): k.span(p, q, 0, .012, .62, 1.40, mar_d, skip='b')
        niche(k, .50, b0, 1.47, .56, .17, -hw + .10, hw - .10, H - .02, mar, mar, (lst_d, mar), 14)
        # mirror stone: framed slab, cypress relief, water stain under the taps
        if not k.far:
            k.face([(.43, -.158, .70), (-.43, -.158, .70), (-.43, -.158, 1.02), (.43, -.158, 1.02)], mar, cols=[shade(wet.col, .84)] * 2 + [mar.col] * 2)
        if k.hi:
            for a, b, c, d in ((-.45, .45, 1.29, 1.315), (-.45, -.425, .70, 1.29), (.425, .45, .70, 1.29)): k.span(a, b, -.17, -.145, c, d, mar_d, bevel=.006, skip='b')
            rosette(k, 0, -.168, 1.63, .145, mar_d, 10)
            C = [(0, .76), (.032, .80), (.046, .89), (.034, 1.03), (.014, 1.15), (0, 1.22)]
            for (a, za), (b, zb) in zip(C, C[1:]):
                for s in (-1, 1):
                    q = [(0, -.138, za), (s * a, -.157, za), (s * b, -.157, zb), (0, -.138, zb)]; q = [p for i, p in enumerate(q) if i == 0 or (Vector(p) - Vector(q[i - 1])).length > 1e-5]; k.face(q if s < 0 else q[::-1], mar_d)
    # taps reach over the trough (spout mouth y .80)
    for s in (-1, 1):
        if not k.far: k.span(s * .28 - .085, s * .28 + .085, fy - .165, fy - .01, 1.075, 1.245, mar_d, bevel=.014, skip='b')
        tap(k, s * .28, fy - .01, 1.16)
    # trough with real depth
    tx, t0, t1, tz = .68, fy - .02, 1.13, .68; th = .085
    if k.far:
        k.span(-tx, tx, t0, t1, z0 - .1, tz, mar, skip='db', top=water)
    else:
        b = .018
        k.span(-tx + .03, tx - .03, t0, t1 - .03, z0 - .195, z0 - .02, mar_d, skip='db')
        R = lambda o, z: [(-tx + o, t0, z), (tx - o, t0, z), (tx - o, t1 - o, z), (-tx + o, t1 - o, z)]
        prof = [(.035, .20), (.035, .25), (.0, .29), (.022, .33), (.022, .575), (.0, .605), (-.012, .625), (-.012, .655), (.004, .680), (.060, .684), (.078, .672), (.088, .645), (.100, .40)] if k.hi else [(.03, .20), (.02, .575), (-.012, .625), (-.012, .68), (.08, .68), (.100, .40)]
        for (a, za), (c_, zc) in zip(prof, prof[1:]):
            A, B = R(a, za), R(c_, zc); m = mar; lo = lambda z: mix(mar.col, damp, .5 * max(0, min(1, (.55 - z) / .35))) if z < .60 or a < .07 else shade(wet.col, .8)
            for i in (1, 2, 3): j = (i + 1) % 4; k.face([A[i], A[j], B[j], B[i]], m, cols=[lo(za), lo(za), lo(zc), lo(zc)])
        k.face([(tx - .1, t0, .6), (-tx + .1, t0, .6), (-tx + .1, t0, .684), (tx - .1, t0, .684)], wet)
        k.face(R(.090, .60), water); k.face([(tx - .07, t0 - .02, .684), (tx - .07, t0 + .03, .684), (-tx + .07, t0 + .03, .684), (-tx + .07, t0 - .02, .684)], mar)
        if k.hi:   # carved front of the trough
            for a, b_ in ((-.60, -.22), (-.19, .19), (.22, .60)):
                for p, q, r, t in ((a, b_, .365, .375), (a, b_, .535, .545), (a, a + .01, .375, .535), (b_ - .01, b_, .375, .535)): k.span(p, q, t1 - .024, t1 - .010, r, t, mar_d, skip='b')
            rosette(k, 0, t1 - .022, .455, .062, mar_d); rosette(k, -.41, t1 - .022, .455, .05, mar_d); rosette(k, .41, t1 - .022, .455, .05, mar_d)
    # stone seat at the back, where the old collision box already stands
    if not k.far:
        k.span(-.52, .52, -.93, -hd - .04, .55, .63, mar_d, bevel=.016, skip='f'); [k.span(s * .40 - .07, s * .40 + .07, -.88, -hd - .04, .225, .55, lst_d, bevel=.012, skip='fdt') for s in (-1, 1)]
    # corner colonnettes
    for sx in (-1, 1):
        x, y = sx * (hw - .005), fy + .005
        if k.far: k.cyl((x, y, b0), (x, y, H), .07, .07, 6, mar_d, caps=''); continue
        k.lathe_at(x, y, 0, [(.098, b0 - .0), (.100, b0 + .05), (.082, b0 + .07), (.092, b0 + .095), (.066, b0 + .125), (.064, 1.3), (.060, 2.08), (.072, 2.10), (.072, 2.125), (.062, 2.14), (.070, 2.20), (.098, 2.29), (.104, 2.31)], 14, mar, crease=42)
        k.box((x, y, 2.335), (.225, .225, .05), mar_d, bevel=.010)
        k.span(x - .095, x + .095, y - .095, y + .095, 2.36, H, mar_d, skip='td')
    # inscription: framed marble, gilded letters
    with k.at(0, fy, 0):
        z = 2.245
        if k.far: k.span(-.56, .56, 0, .02, z - .12, z + .12, mar_d, skip='b')
        else:
            k.face([(.55, .006, z - .115), (-.55, .006, z - .115), (-.55, .006, z + .115), (.55, .006, z + .115)], Mat(MARBLE, '#3F5148'))
            for a, b, c, d in ((-.60, .60, z + .11, z + .15), (-.60, .60, z - .15, z - .11), (-.60, -.56, z - .11, z + .11), (.56, .60, z - .11, z + .11)): k.span(a, b, 0, .034, c, d, mar_d, bevel=.009, skip='b')
            text(k, 0, z, .86, .088, .014, Mat(METAL, '#C7A350'), 'SU GİBİ AZİZ OL') if k.hi else k.face([(.46, .010, z - .03), (-.46, .010, z - .03), (-.46, .010, z + .035), (.46, .010, z + .035)], Mat(METAL, '#8E7C4A'))
    # cornice, eave
    moulding(k, W, D, [(.03, H - .03), (.05, H), (.05, H + .03)] + cyma(.06, H + .035, .15, H + .125) + [(.165, H + .13), (.165, H + .165)], mar_d)
    if k.hi:
        for s, L, o in (('f', W, 0), ('b', W, 0), ('l', D, 0), ('r', D, 0)):   # dentils
            with k.side(s, W, D)[0]:
                m = int(L / .115)
                for i in range(m): u = -L / 2 + L * (i + .5) / m; k.span(u - .03, u + .03, .04, .098, H + .032, H + .082, mar, skip='bt')
    ex, ey, ez = 1.15, .97, H + .165; A = [(-ex, -ey), (ex, -ey), (ex, ey), (-ex, ey)]; I = [(-hw - .1, -hd - .1), (hw + .1, -hd - .1), (hw + .1, hd + .1), (-hw - .1, hd + .1)]
    for i in range(4):
        j = (i + 1) % 4; k.face([(*A[j], ez + .07), (*A[i], ez + .07), (*I[i], ez), (*I[j], ez)], soffit); k.face([(*A[i], ez + .07), (*A[j], ez + .07), (*A[j], ez + .125), (*A[i], ez + .125)], soffit.dark(.72))
        if k.hi:
            a, b, c, d = Vector((*A[i], ez + .062)), Vector((*A[j], ez + .062)), Vector((*I[i], ez - .006)), Vector((*I[j], ez - .006)); m = 9 if i % 2 == 0 else 8
            for q in range(1, m): t = q / m; k.beam(a.lerp(b, t), c.lerp(d, t), .030, .030, soffit.dark(.84), caps=False)
    # copper skirt: rolled edge, slow curve from the rectangle to the drum
    N = 32 if k.hi else 16 if k.lod == 1 else 8
    def rect(t):
        a = TAU * t + math.pi / 4 * 0; c, s = math.cos(a), math.sin(a); q = min((ex + .03) / max(abs(c), 1e-6), (ey + .03) / max(abs(s), 1e-6)); return Vector((c * q, s * q))
    corner = math.atan2(ey, ex); ts = sorted({*[i / N for i in range(N)], *[((math.pi * p + q * corner) / TAU) % 1 for p in (0, 1) for q in (-1, 1)]}); dr = .80; zt = ez + .125; G = []
    st = [0, .12, .45, 1] if k.hi else [0, 1]
    for g in st:
        row = []
        for t in ts: a = rect(t); d = Vector((math.cos(TAU * t), math.sin(TAU * t))) * dr; p = a.lerp(d, g); row.append((p.x, p.y, zt + .018 + .17 * g ** 1.7))
        G.append(row)
    rim = [(x * .985, y * .985, zt - .035) for x, y, _ in G[0]]
    for A_, B_ in zip([rim] + G, G):
        for i in range(len(ts)): j = (i + 1) % len(ts); k.face([A_[i], A_[j], B_[j], B_[i]], verd_d)
    zd = zt + .175
    # drum and dome: pointed Ottoman profile, standing seams, gilded finial
    k.lathe([(dr + .03, zd - .02), (dr + .03, zd + .02), (.745, zd + .04), (.745, zd + .17), (.775, zd + .19), (.80, zd + .215), (.80, zd + .245), (.765, zd + .26)], N, mar_d, crease=35)
    R_, hd_, zz = .765, .66, zd + .255; st = 12 if k.hi else 6 if k.lod == 1 else 4
    prof = [(R_ * math.cos(t) ** .94, zz + hd_ * math.sin(t) ** 1.02) for t in [math.pi / 2 * i / st for i in range(st)]] + [(0, zz + hd_ + .025)]
    k.lathe(prof, N, verd, crease=60)
    if k.hi:
        for i in range(16):
            with k.at(0, 0, 0, 360 * i / 16):
                q = prof[:-1]
                for (r0, h0), (r1, h1) in zip(q, q[1:]):
                    a, b = max(.004, .012 * r0 / R_), max(.004, .012 * r1 / R_); o = .013
                    nr = Vector((h1 - h0, r0 - r1)).normalized(); p0, p1 = Vector((r0, h0)) + nr * o, Vector((r1, h1)) + nr * o
                    for s in (-1, 1): z_ = [(s * a, r0 - .002, h0), (0, p0.x, p0.y), (0, p1.x, p1.y), (s * b, r1 - .002, h1)]; k.face(z_ if s > 0 else z_[::-1], verd_d)
    zf = zz + hd_ + .005; k.lathe_at(0, 0, zf, [(.085, 0), (.070, .022), (.026, .05), (.022, .08), (.060, .125), (.022, .172), (.020, .195), (.042, .225), (.016, .262), (.010, .32)], 12 if k.hi else 6, brass, crease=50)
    if not k.far: crescent(k, 0, 0, zf + .31, .062)


# ------------------------------------------------------------------ tea garden, cart, planter, lantern, awning
oak = Mat(WOOD, '#8C6A47'); oak_d = Mat(WOOD, '#5F452E'); cane = Mat(FABRIC, '#B79A6B'); cream = Mat(FABRIC, '#E6DCC6'); canvas = Mat(FABRIC, '#A85F45', 2); steel_ = Mat(METAL, '#A8ACAE'); tea_ = Mat(PAINT, '#8A2F14'); china = Mat(PAINT, '#E8E4DA')


def tulip_glass(k, x, y, z):
    """Saucer and waisted tea glass."""
    if not k.hi: return
    k.lathe_at(x, y, z, [(.026, 0), (.050, .007), (.052, .010), (.020, .006), (0, .006)], 12, china, crease=40)
    k.lathe_at(x, y, z + .006, [(.018, 0), (.024, .012), (.019, .036), (.025, .066), (.0, .066)], 10, tea_); k.lathe_at(x, y, z + .072, [(.0255, -.006), (.028, .014), (.026, .014), (.024, -.004)], 10, Mat(PAINT, '#C9CFC8'), crease=30)


def bistro_chair(k, x, y, rz):
    """Bent-metal cafe chair with a caned seat; seat top .46, back towards local -y."""
    with k.at(x, y, 0, rz):
        n = 12 if k.hi else 8
        k.lathe([(.205, .435), (.215, .445), (.215, .462), (.200, .472), (0, .478)], n, oak, crease=30); k.lathe([(.165, .4795), (0, .4815)], n, cane)
        for sx in (-1, 1):
            k.tube([(sx * .17, .14, .44), (sx * .185, .17, .22), (sx * .20, .20, 0)], .0125, 6, iron)
            k.tube([(sx * .205, -.235, 0), (sx * .185, -.175, .42), (sx * .180, -.200, .66), (sx * .135, -.215, .84), (0, -.220, .90)], .0125, 6, iron)
        if k.hi: k.lathe_at(0, 0, .22, [(.170, 0), (.178, .004), (.178, .012), (.170, .016)], 12, iron, crease=30); k.tube([(-.12, -.196, .48), (-.10, -.208, .70), (0, -.214, .78), (.10, -.208, .70), (.12, -.196, .48)], .008, 5, iron)
        k.beam((-.165, -.206, .70), (.165, -.206, .70), .012, .045, oak)


@model('Street_TeaSet', cat='street', lods=3, ao=.9)
def teaset(k):
    """Marble-topped tea garden table with market umbrella and two chairs at x +-.88 (seat .48). Canopy = tint slot 2."""
    if k.far:
        k.cyl((0, 0, 0), (0, 0, 2.7), .05, .04, 4, oak, caps=''); k.cyl((0, 0, .70), (0, 0, .76), .55, .55, 8, mar); k.lathe([(1.36, 2.28), (0, 2.82)], 8, canvas, smooth=False); k.lathe([(0, 2.78), (1.36, 2.26)], 8, canvas.dark(.6), smooth=False); [k.box((s * .88, 0, .3), (.38, .38, .36), oak) for s in (-1, 1)]; return
    N = 24 if k.hi else 12
    k.lathe([(.50, .722), (.545, .728), (.552, .742), (.552, .756), (.540, .768), (0, .768)], N, mar, crease=42); k.lathe([(0, .720), (.50, .722)], N, iron, crease=30)
    k.lathe([(.29, 0), (.29, .018), (.23, .034), (.07, .062), (.045, .10), (.040, .30), (.055, .33), (.040, .36), (.036, .62), (.075, .69), (.17, .72)], 16 if k.hi else 8, iron, crease=45)
    tulip_glass(k, .20, .16, .768); tulip_glass(k, -.20, -.16, .768)
    if k.hi:
        k.lathe_at(-.12, .18, .768, [(.050, 0), (.056, .03), (.044, .045), (.0, .05)], 10, china)   # sugar bowl
        k.lathe_at(.19, -.17, .768, [(.062, 0), (.060, .012), (.045, .020), (0, .022)], 12, Mat(METAL, '#9DA3A6'))
    k.cyl((0, 0, .70), (0, 0, 2.74), .024, .021, 10, oak); k.lathe_at(0, 0, 2.72, [(.030, 0), (.032, .03), (.016, .05), (.024, .075), (0, .10)], 10, brass)
    R, z0, z1, n = 1.34, 2.26, 2.72, 8; A = [(R * math.cos(TAU * i / n), R * math.sin(TAU * i / n)) for i in range(n)]; seg = 3 if k.hi else 1
    def sag(t): return z0 + (z1 - z0) * (t ** 1.18)
    for i in range(n):
        (x0, y0), (x1, y1) = A[i], A[(i + 1) % n]
        for q in range(seg):
            t0, t1 = q / seg, (q + 1) / seg; a = (x0 * (1 - t0), y0 * (1 - t0), sag(t0)); b = (x1 * (1 - t0), y1 * (1 - t0), sag(t0)); c = (x1 * (1 - t1), y1 * (1 - t1), sag(t1)); d = (x0 * (1 - t1), y0 * (1 - t1), sag(t1)); f = [a, b, c, d] if t1 < .999 else [a, b, c]
            k.face(f, canvas); k.face([(x, y, z - .012) for x, y, z in f][::-1], canvas.dark(.62))
        m = ((x0 + x1) / 2, (y0 + y1) / 2); drop = .15   # valance with a scalloped hem
        H = [(x0, y0, z0 - drop * .72), (x0 * .72 + x1 * .28, y0 * .72 + y1 * .28, z0 - drop), (m[0], m[1], z0 - drop * 1.02), (x0 * .28 + x1 * .72, y0 * .28 + y1 * .72, z0 - drop), (x1, y1, z0 - drop * .72)] if k.hi else [(x0, y0, z0 - drop), (x1, y1, z0 - drop)]
        k.face(H + [(x1, y1, z0), (x0, y0, z0)], cream); k.face((H + [(x1, y1, z0), (x0, y0, z0)])[::-1], cream.dark(.7))
        if k.hi: [k.beam((x0 * (1 - a), y0 * (1 - a), sag(a) - .030), (x0 * (1 - b), y0 * (1 - b), sag(b) - .030), .012, .016, oak, caps=False) for a, b in ((.03, .5), (.5, .94))]; k.beam((x0 * .50, y0 * .50, sag(.5) - .035), (0, 0, 2.06), .010, .014, oak, caps=False)
    if k.hi: k.lathe_at(0, 0, 2.02, [(.030, 0), (.040, .01), (.040, .05), (.030, .06)], 10, brass_d, crease=30)
    for s in (-1, 1): bistro_chair(k, s * .88, 0, 90 if s > 0 else -90)


def simit_ring(k, x, y, z, r=.085, c='#A8642A', tilt=0, rz=0):
    if not k.hi: return k.lathe_at(x, y, z, [(r + .02, 0), (r, .035), (r * .5, .02)], 6, Mat(FABRIC, c))
    with k.at(x, y, z, rz, rx=tilt): k.lathe([(r - .022, .014), (r + .022, .014), (r, .038), (r - .022, .014)], 9, Mat(FABRIC, c), crease=180)


@model('Street_SimitCart', cat='street', lods=3, ao=.8)
def simitcart(k):
    """Three-wheeled simit cart, long side x, 1.5 x .86 m, canopy top 1.95, push bar at +x."""
    red = Mat(PMETAL, '#93352B'); red_d = Mat(PMETAL, '#6E2720'); cr = Mat(PMETAL, '#E3D9C2')
    if k.far:
        k.span(-.70, .70, -.38, .38, .42, .98, red); k.span(-.66, .66, -.34, .34, .98, 1.62, Mat(FABRIC, '#B88348')); k.span(-.78, .78, -.46, .46, 1.66, 1.80, red_d); [k.cyl((-.34, s * .42, .33), (-.34, s * .38, .33), .33, .33, 7, iron) for s in (-1, 1)]; return
    k.span(-.70, .70, -.38, .38, .44, .96, red, bevel=.022)
    for s in (0, 180):   # raised cream panels with a red field and lettering
        with k.at(0, 0, 0, s):
            for a, b, c, d in ((-.63, .63, .515, .530), (-.63, .63, .870, .885), (-.63, -.615, .53, .87), (.615, .63, .53, .87)): k.span(a, b, .378, .390, c, d, cr, skip='b')
            text(k, 0, .765, .90, .105, .386, cr, 'TAZE SİMİT') if k.hi else k.face([(.44, .385, .72), (-.44, .385, .72), (-.44, .385, .81), (.44, .385, .81)], cr)
    k.span(-.76, .76, -.43, .43, .96, .995, steel_, bevel=.010)
    for y in (-.425, .425):   # spoked wheels
        with k.at(-.34, y, .335, rx=-90):
            k.lathe([(.318, -.018), (.335, -.012), (.335, .012), (.318, .018), (.318, -.018)], 18 if k.hi else 10, P.rubber, crease=40); k.lathe([(.290, -.014), (.318, -.014), (.318, .014), (.290, .014), (.290, -.014)], 18 if k.hi else 10, red, crease=40); k.lathe([(.045, -.035), (.045, .035), (.030, .045), (0, .045)], 10, brass, crease=40)
            for i in range(10 if k.hi else 5): a = TAU * i / (10 if k.hi else 5); k.beam((.04 * math.cos(a), .04 * math.sin(a), 0), (.295 * math.cos(a), .295 * math.sin(a), 0), .016, .014, red, caps=False)
    k.beam((-.34, -.42, .335), (-.34, .42, .335), .035, .035, iron)
    for s in (-1, 1): k.beam((-.34, s * .30, .335), (-.34, s * .30, .45), .05, .05, iron); k.tube([(.56, s * .28, .45), (.56, s * .28, .06), (.56, s * .28, .0)], .018, 8, iron)
    for s in (-1, 1): k.tube([(.66, s * .30, .84), (.86, s * .30, .88), (1.03, s * .30, .94), (1.07, s * .26, .95)], .016, 8, brass)
    k.cyl((1.07, -.28, .95), (1.07, .28, .95), .021, .021, 10, oak_d)
    for x in (-.66, .66):
        for y in (-.36, .36): k.cyl((x, y, .99), (x, y, 1.66), .014, .014, 8, brass, caps='')
    if k.hi:
        for y in (-.36, .36): k.beam((-.66, y, 1.60), (.66, y, 1.60), .014, .014, brass, caps=False); k.beam((-.66, y, 1.13), (.66, y, 1.13), .012, .012, brass, caps=False)
    k.span(-.63, .63, -.32, .32, 1.315, 1.335, oak, skip=''); tones = ('#A8642A', '#B87434', '#9A5722')
    for z, rows in ((.997, 2 if k.hi else 1), (1.337, 2 if k.hi else 1)):
        for i in range(5 if k.hi else 3):
            for j in range(2):
                x = -.48 + .96 * i / (4 if k.hi else 2); y = (-.15, .15)[j]
                for q in range(rows): simit_ring(k, x + k.rng.uniform(-.015, .015), y + k.rng.uniform(-.015, .015), z + q * .032, .078, tones[(i + j + q) % 3], k.rng.uniform(-7, 7), k.rng.uniform(0, 90))
    n = 9 if k.hi else 5; L = .84; W_ = .50   # barrel canopy, striped along x, with a hem
    arc = [(-W_ + 2 * W_ * i / 8, 1.70 + .22 * math.sin(math.pi * i / 8)) for i in range(9)] if k.hi else [(-W_, 1.70), (-W_ * .5, 1.86), (W_ * .5, 1.86), (W_, 1.70)]
    for i in range(n):
        x0, x1 = -L + 2 * L * i / n, -L + 2 * L * (i + 1) / n; m = Mat(FABRIC, '#A33F33', 2) if i % 2 == 0 else cream
        for (y0, z0), (y1, z1) in zip(arc, arc[1:]): q = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z1), (x0, y1, z1)]; k.face(q, m); k.face([(a, b, c - .012) for a, b, c in q][::-1], m.dark(.6))
        for y, s in ((-W_, 1), (W_, -1)):
            xm = (x0 + x1) / 2; q = [(x0, y, 1.62), (xm, y, 1.585), (x1, y, 1.62), (x1, y, 1.70), (x0, y, 1.70)]; k.face(q[::s], m); k.face(q[::-s], m.dark(.7))
    for s in (-1, 1): q = [(s * L, y, z) for y, z in arc]; k.face(q[::1 if s < 0 else -1][::-1], cream); k.face([(x - s * .01, y, z) for x, y, z in q][::1 if s < 0 else -1], cream.dark(.7))


@model('Street_FlowerTrough', cat='street', lods=3, ao=.8)
def trough(k):
    """Cast travertine trough 1.72 x .76 m, rim .60, planted with shrubs and seasonal flowers."""
    t = Mat(STONE, '#C4B79E'); t_d = Mat(STONE, '#A3967D')
    if k.far: k.span(-.84, .84, -.36, .36, 0, .58, t, skip='d'); k.span(-.74, .74, -.27, .27, .58, .84, P.leaf, skip='d'); return
    for s in (-1, 1): k.span(s * .58 - .12, s * .58 + .12, -.30, .30, 0, .07, t_d, skip='td')
    prof = [(0.0, .06), (.012, .10), (.035, .46), (.030, .49), (.055, .515), (.055, .575), (.045, .59)]
    moulding(k, 1.60, .64, prof, t, top=False); a, b = .80 + .045, .32 + .045; i, j = .72, .24
    for q in ([(-a, -b), (a, -b), (i, -j), (-i, -j)], [(a, -b), (a, b), (i, j), (i, -j)], [(a, b), (-a, b), (-i, j), (i, j)], [(-a, b), (-a, -b), (-i, -j), (-i, j)]): k.face([(x, y, .59) for x, y in q], t)
    for q in ([(-i, -j), (i, -j)], [(i, -j), (i, j)], [(i, j), (-i, j)], [(-i, j), (-i, -j)]): k.face([(*q[1], .59), (*q[0], .59), (*q[0], .53), (*q[1], .53)][::-1], t_d)
    k.face([(-i, -j, .54), (i, -j, .54), (i, j, .54), (-i, j, .54)], P.soil)
    if k.hi:
        for s in (0, 180):
            with k.at(0, 0, 0, s):
                for u in (-.40, .40):
                    for c, d, e, f in ((u - .30, u + .30, .17, .18), (u - .30, u + .30, .40, .41), (u - .30, u - .29, .18, .40), (u + .29, u + .30, .18, .40)): k.span(c, d, .30, .368, e, f, t_d, skip='b')
    for q in range(6):   # leafy mounds, tall in the middle, each with its own green
        x = -.57 + 1.14 * q / 5; y = (-.06, .06)[q % 2]; h = .18 + .05 * math.sin(math.pi * q / 5)
        with k.at(x, y, .56 + h * .45, 50 * q, s=.5): k.blob((0, 0, 0), (.38, .36, h * 2), (P.leaf_d, P.leaf, P.leaf_l, P.leaf)[q % 4], 1, .11, seed=q + 11)
    cols = ('#B04A40', '#D2A544', '#BE6A7C', '#E6DCCB'); n = 30 if k.hi else 12
    for q in range(n):
        x = -.66 + 1.32 * (q + .5) / n; y = (-.15, .03, .17)[q % 3] + k.rng.uniform(-.03, .03); g = (x + .60) / 1.20 * 6; z = .57 + (.17 + .07 * math.sin(math.pi * max(0, min(1, (x + .6) / 1.2)))) * (1.36 - abs(y) * 2.6) + k.rng.uniform(.0, .035); c = Mat(FABRIC, cols[(q * 4 // n)])
        w = k.rng.uniform(.030, .040) if k.hi else .055; m = 6 if k.hi else 4; h0 = k.rng.uniform(0, 1)
        if k.hi: k.beam((x, y, z - .12), (x, y, z), .007, .007, P.leaf_l, caps=False)
        R_ = [(x + w * (1 if p % 2 == 0 else .62) * math.cos(TAU * p / (m * 2) + h0), y + w * (1 if p % 2 == 0 else .62) * math.sin(TAU * p / (m * 2) + h0), z + (.010 if p % 2 == 0 else .004)) for p in range(m * 2)]
        for p in range(m * 2): u, v = R_[p], R_[(p + 1) % (m * 2)]; k.face([(x, y, z), u, v], c, cols=[shade(c.col, .72), c.col, c.col]); k.hi and k.face([(x, y, z - .012), v, u], c.dark(.8))
        if k.hi: k.lathe_at(x, y, z + .001, [(.009, 0), (0, .009)], 5, Mat(FABRIC, '#D9B348'))


@model('Street_Lantern', cat='street', lods=2, ao=.3)
def lantern(k):
    """Hanging brass lantern .22 x .52 m: glazed hexagonal body, domed vent, ring."""
    f = math.pi / 6; n = 6; g = Mat(EMIT, '#F3D8A0')
    k.lathe([(0, .0), (.045, .006), (.085, .03), (.092, .05), (.080, .062)], 14, brass, crease=40); k.lathe([(.072, .06), (.082, .30)], n, g, smooth=False, start=f)
    for i in range(n): a = TAU * i / n + f; k.beam((.076 * math.cos(a), .076 * math.sin(a), .058), (.087 * math.cos(a), .087 * math.sin(a), .305), .010, .010, brass_d, caps=False)
    if k.hi: k.lathe([(.083, .175), (.086, .175), (.086, .184), (.083, .184)], n, brass_d, smooth=False, start=f)
    k.lathe([(.085, .298), (.108, .302), (.108, .312), (.070, .345), (.060, .375), (.040, .385), (.040, .405), (.046, .410), (.026, .432), (.010, .442), (0, .444)], 16, brass, crease=40)
    if k.hi: k.tube([(.028 * math.cos(TAU * i / 12), 0, .472 + .032 * math.sin(TAU * i / 12)) for i in range(13)], .005, 6, brass_d, caps=False)


@model('Street_Tente', cat='street', lods=3, ao=.9)
def tente(k):
    """Folding-arm shop awning 3.8 m wide, wall at y 0, out to y 1.44; drops .75. Stripe = tint slot 2."""
    W_ = 1.88; n = 12 if k.hi else 6; c2 = Mat(FABRIC, '#9C3F35', 2)
    if k.far: k.face([(W_, 1.42, -.16), (-W_, 1.42, -.16), (-W_, 0, .34), (W_, 0, .34)], c2); k.face([(-W_, 1.42, -.17), (W_, 1.42, -.17), (W_, 0, .33), (-W_, 0, .33)], c2.dark(.6)); k.face([(W_, 1.42, -.33), (-W_, 1.42, -.33), (-W_, 1.42, -.16), (W_, 1.42, -.16)], cream); return
    k.span(-W_ - .02, W_ + .02, 0, .15, .28, .40, Mat(PMETAL, '#D9D3C4'), bevel=.02, skip='b')
    P_ = [(.10, .335), (.50, .215), (.95, .055), (1.40, -.13)] if k.hi else [(.10, .335), (1.40, -.13)]
    for i in range(n):
        x0, x1 = -W_ + 2 * W_ * i / n, -W_ + 2 * W_ * (i + 1) / n; m = c2 if i % 2 == 0 else cream
        for (y0, z0), (y1, z1) in zip(P_, P_[1:]): q = [(x1, y1, z1), (x0, y1, z1), (x0, y0, z0), (x1, y0, z0)]; k.face(q, m); k.face([(a, b, c - .010) for a, b, c in q][::-1], m.dark(.62))
        xm = (x0 + x1) / 2; q = [(x1, 1.425, -.30), (xm, 1.425, -.345), (x0, 1.425, -.30), (x0, 1.425, -.13), (x1, 1.425, -.13)]; k.face(q, m); k.face([(a, b - .008, c) for a, b, c in q][::-1], m.dark(.66))
    k.beam((-W_, 1.405, -.135), (W_, 1.405, -.135), .045, .045, Mat(PMETAL, '#D9D3C4'))
    for s in (-1, 1): k.tube([(s * 1.35, .12, .22), (s * .95, .80, .01), (s * 1.35, 1.38, -.17)], .018, 6, Mat(PMETAL, '#C9C3B4')); k.box((s * 1.35, .06, .22), (.10, .12, .16), Mat(PMETAL, '#C9C3B4'))


# ------------------------------------------------------------------ metro entrance, wash gantry, springboard
granite = Mat(STONE, '#9C978D'); granite_d = Mat(STONE, '#77736B'); inox = Mat(METAL, '#AEB3B5'); glass_ = Mat(WINDOW, '#2B3A42'); m_red = Mat(PMETAL, '#A3352E'); ytact = Mat(CONCRETE, '#C9A13E'); led = Mat(EMIT, '#FFF0D2')


def pane2(k, q, m=glass_):
    """A sheet of glass seen from both sides."""
    k.face(q, m, seed=.15); k.face([tuple(p) for p in q][::-1], m, seed=.15)


@model('Street_MetroEntrance', cat='landmark', lods=3, ao=1.6)
def metro(k):
    """Glass-vaulted metro head house, 11.6 x 6.6 m, open at the front: lift doors and ticket machines in the back wall, totem at (-7.4, 2.2)."""
    n = 10 if k.hi else 6 if k.lod == 1 else 4
    arc = []
    for i in range(n + 1): a = math.radians(155 - 130 * i / n); arc.append((math.cos(a) * 3.55, 3.05 + math.sin(a) * 1.68))   # back (-y) to front
    X = (-5.5, -2.75, 0, 2.75, 5.5)
    # vault
    for (y0, z0), (y1, z1) in zip(arc, arc[1:]): pane2(k, [(-5.68, y0, z0 + .09), (5.68, y0, z0 + .09), (5.68, y1, z1 + .09), (-5.68, y1, z1 + .09)])
    if k.far:
        k.span(-5.55, 5.55, -3.15, -2.89, 0, 3.1, granite_d, skip='d'); [k.span(-5.88, 5.88, y - .12, y + .12, 3.6, 4.1, m_red) for y in (3.22, -3.22)]; [k.beam((x, 2.95, 0), (x, 2.95, 3.7), .2, .2, P.dark, caps=False) for x in (-5.5, 5.5)]
        k.face([(5.6, 3.1, .03), (-5.6, 3.1, .03), (-5.6, -3, .03), (5.6, -3, .03)][::-1], granite); k.span(-7.69, -7.11, 1.98, 2.42, 0, 5.6, P.dark, skip='d'); k.span(-8.3, -6.5, 1.95, 2.45, 5.6, 7.3, m_red); return
    for x in X:
        if k.hi: k.tube([(x, y, z) for y, z in arc], .070, 8, inox)
        else: [k.beam((x, *p), (x, *q), .13, .13, inox, caps=False) for p, q in zip(arc, arc[1:])]
        if abs(x) > .5:
            for y in (2.95, -2.95):
                k.lathe_at(x, y, 0, [(.24, .03), (.24, .07), (.13, .10), (.125, .14), (.100, 3.62), (.15, 3.70), (.15, 3.78)], 14 if k.hi else 7, P.dark, crease=40)
                if k.hi: k.beam((x, y, 3.05), (x, y * .74, 4.05), .07, .07, inox)
    for i, (y, z) in enumerate(arc):
        if i % (2 if k.hi else 3) == 0: k.beam((-5.70, y, z + .05), (5.70, y, z + .05), .07, .06, inox)
    for s, y in ((1, 3.22), (-1, -3.22)):   # fascia with a shadow gap, name on the front
        k.span(-5.88, 5.88, y - .11, y + .11, 3.60, 4.14, m_red, bevel=.025); k.span(-5.92, 5.92, y - .14, y + .14, 4.14, 4.20, P.dark); k.span(-5.92, 5.92, y - .13, y + .13, 3.55, 3.60, P.dark)
    for y, z in ((2.86, 3.52), (0, 4.58)): k.span(-5.2, 5.2, y - .05, y + .05, z - .03, z + .02, led)
    # floor: granite slabs, tactile strip
    k.span(-5.6, 5.6, -3.05, 3.05, 0, .030, granite, skip='d')
    if k.hi:
        for i in range(1, 10): x = -5.6 + 11.2 * i / 10; k.face([(x - .006, -2.9, .0315), (x + .006, -2.9, .0315), (x + .006, 2.5, .0315), (x - .006, 2.5, .0315)], granite_d)
        for y in (-1.8, -.6, .6, 1.8): k.face([(-5.6, y - .006, .0315), (5.6, y - .006, .0315), (5.6, y + .006, .0315), (-5.6, y + .006, .0315)], granite_d)
    k.span(-4.6, 4.6, 2.52, 2.82, .030, .036, ytact, skip='d')
    if k.hi:
        for i in range(30): x = -4.5 + 9.0 * i / 29; k.span(x - .03, x + .03, 2.55, 2.79, .036, .044, ytact, skip='d')
    # back wall, portal lining, lifts, ticket machines, map
    k.span(-5.55, 5.55, -3.15, -2.92, .03, 3.10, granite_d, skip='d'); k.span(-5.60, 5.60, -3.18, -2.89, 3.10, 3.18, inox); k.span(-5.55, 5.55, -2.92, -2.90, .03, .20, P.dark, skip='bd')
    with k.at(0, -2.92, 0):
        m = 8
        for i in range(m):   # cladding panels
            a = -5.5 + 11.0 * i / m; b = a + 11.0 / m; k.span(a + .012, b - .012, 0, .022, .22, 3.04, tone(k, Mat(CONCRETE, '#BDB6A8'), .03), bevel=.008 if k.hi else 0, skip='b')
        for u in (-1.25, 1.25):
            for a, b, c, d in ((u - .78, u + .78, 2.36, 2.52), (u - .78, u - .62, .03, 2.36), (u + .62, u + .78, .03, 2.36)): k.span(a, b, .02, .12, c, d, inox, bevel=.012 if k.hi else 0, skip='b')
            for s in (-1, 1): a, b = sorted((u + s * .008, u + s * .62)); k.span(a, b, .022, .05, .03, 2.36, Mat(METAL, '#8C9294'), skip='b')
            k.span(u - .20, u + .20, .12, .135, 2.40, 2.48, led, skip='b')
        k.span(-.10, .10, .022, .045, 1.05, 1.38, inox, skip='b')
        for u in (-4.45, -3.45):   # ticket machines
            k.span(u - .36, u + .36, .02, .46, .03, 1.78, m_red, bevel=.03 if k.hi else 0, skip='bd'); k.span(u - .30, u + .30, .455, .470, .86, 1.66, P.dark, skip='b'); k.span(u - .22, u + .22, .470, .475, 1.16, 1.56, Mat(EMIT, '#9FC0CC'), skip='b')
            if k.hi: k.span(u - .14, u + .14, .46, .50, .60, .70, inox, skip='b'); k.span(u + .10, u + .22, .470, .482, .94, 1.08, inox, skip='b')
        k.span(3.10, 4.90, .02, .07, 1.00, 2.20, inox, skip='b'); k.face([(4.84, .072, 1.06), (3.16, .072, 1.06), (3.16, .072, 2.14), (4.84, .072, 2.14)], P.white)
        if k.hi:   # line map
            for c, q in (('#A3352E', [(3.3, 1.3), (3.9, 1.7), (4.7, 1.8)]), ('#2F5F86', [(3.3, 1.9), (4.0, 1.5), (4.7, 1.3)]), ('#4C7A52', [(3.5, 1.15), (3.95, 1.62), (4.1, 2.05)])):
                for (a, b), (d, e) in zip(q, q[1:]): k.beam((a, .078, b), (d, .078, e), .03, .012, Mat(PAINT, c))
                for a, b in q: k.box((a, .084, b), (.06, .014, .06), P.dark)
    # side windbreaks
    for s in (-1, 1):
        x = s * 5.25; k.span(x - .17, x + .17, -2.90, 2.78, .03, .42, granite, bevel=.02 if k.hi else 0, skip='d'); k.beam((x, -2.9, 1.66), (x, 2.78, 1.66), .07, .06, inox)
        for i in range(4): y0 = -2.88 + 5.64 * i / 4; y1 = y0 + 5.64 / 4; pane2(k, [(x, y0 + .05, .44), (x, y1 - .05, .44), (x, y1 - .05, 1.62), (x, y0 + .05, 1.62)])
        for i in range(5): y = -2.88 + 5.64 * i / 4; k.beam((x, y, .42), (x, y, 1.66), .05, .06, inox, caps=False)
    # totem
    with k.at(-7.4, 2.2, 0):
        k.span(-.52, .52, -.42, .42, 0, .34, granite, bevel=.03, skip='d'); k.span(-.27, .27, -.17, .17, .34, 5.55, P.dark, bevel=.03 if k.hi else 0, skip='d')
        for s in (-1, 1): k.span(s * .285 - .02, s * .285 + .02, -.13, .13, .40, 5.5, inox, skip='d')
        k.span(-.92, .92, -.22, .22, 5.50, 7.30, m_red, bevel=.05); [k.span(-.97, .97, -.25, .25, a, b, P.dark, bevel=.015) for a, b in ((5.44, 5.52), (7.28, 7.36))]
        for r_ in (0, 180):
            with k.at(0, 0, 0, r_):
                k.span(-.18, .18, .17, .178, 2.2, 3.9, Mat(PAINT, '#C9C6BC'), skip='b')


brush_b = Mat(FABRIC, '#2F6E86'); brush_r = Mat(FABRIC, '#9C3A33')


@model('Wash_Gantry', cat='building', lods=3, ao=1.2)
def wash_gantry(k):
    """Drive-through wash portal: tiled pillars, service door, water arch, sign beam. Pillars x +-2.35, beam 3.32..4.04; rollers are separate."""
    tile_w = Mat(CONCRETE, '#D2CFC6'); teal = Mat(PMETAL, '#3C7F80')
    for s in (-1, 1):
        x = s * 2.35
        k.span(x - .33, x + .33, -.72, .72, 0, .30, P.plinth, bevel=.02 if k.hi else 0, skip='d'); k.span(x - .29, x + .29, -.675, .675, .30, 3.34, tile_w, bevel=.03 if k.hi else 0, skip='dt')
        if k.far: continue
        k.span(x - .295, x + .295, -.68, .68, 1.30, 1.42, teal)
        for i in range(3): z = .36 + i * .30; k.span(x - .298, x + .298, -.683, .683, z, z + .012, tile_w.dark(.72)) if k.hi else None
        in_ = -s   # inner face: spray bar, guide rail
        xi = x + in_ * .31
        for y in (-.48, .48): k.cyl((xi, y, .35), (xi, y, 3.25), .022, .022, 7, inox, caps='')
        if k.hi:
            for y in (-.48, .48):
                for z in (.6, 1.0, 1.4, 1.8, 2.2, 2.6, 3.0): k.beam((xi, y, z), (xi + in_ * .06, y, z), .024, .024, brass_d)
            for z in (.45, 2.7): k.box((xi, 0, z), (.10, .30, .12), P.dark, bevel=.01)
            with k.at(x + s * .29, 0, 0, -90 * s):   # service cabinet on the outer face
                k.span(-.36, .36, 0, .05, .42, 1.20, P.galv, bevel=.012, skip='b'); k.span(-.30, .30, .05, .056, .48, 1.14, P.dark, skip='b'); k.span(.20, .24, .056, .075, .74, .88, inox, skip='b')
        # detergent drum in a cage
        y, xo = .25, s * 2.88; k.lathe_at(xo, y, 0, [(.20, .02), (.215, .05), (.215, .34), (.225, .36), (.225, .38), (.215, .40), (.215, .70), (.20, .74), (.05, .75), (.05, .78), (0, .78)], 14 if k.hi else 8, Mat(PMETAL, '#3A6A8C') if s < 0 else Mat(PMETAL, '#C09238'), crease=40)
        if k.hi: k.tube([(xo, y, .78), (xo, y, .95), (x + s * .29, y - .05, 1.05)], .014, 6, P.rubber)
    k.span(-2.74, 2.74, -.76, .76, 3.34, 4.02, teal, bevel=.05 if not k.far else 0); k.span(-2.80, 2.80, -.81, .81, 4.00, 4.06, P.dark)
    if k.far: return
    for y in (-.5, .5): k.cyl((-2.06, y, 3.28), (2.06, y, 3.28), .022, .022, 7, inox)
    if k.hi:
        for i in range(9): x = -1.8 + 3.6 * i / 8; [k.beam((x, y, 3.28), (x, y, 3.20), .024, .024, brass_d) for y in (-.5, .5)]
    for r_ in (0, 180):
        with k.at(0, 0, 0, r_): k.span(-2.45, 2.45, .76, .775, 3.42, 3.46, led, skip='b'); k.span(-2.45, 2.45, .76, .775, 3.90, 3.94, led, skip='b')


def bristles(k, L, r):
    """A spinning wash brush along z, centred at the origin: fringed discs in two colours."""
    n = 18 if k.hi else 10; m = int(L / .135) if k.hi else 4
    k.cyl((0, 0, -L / 2 - .12), (0, 0, L / 2 + .12), .065, .065, 10, inox)
    for i in range(m):
        z = -L / 2 + L * (i + .5) / m; h = L / m * .56; c = brush_b if i % 3 else brush_r; R = [(r * (1 if q % 2 == 0 else .93)) for q in range(n * 2)]
        A = [(R[q] * math.cos(TAU * q / (2 * n)), R[q] * math.sin(TAU * q / (2 * n))) for q in range(2 * n)]
        for q in range(2 * n):
            (x0, y0), (x1, y1) = A[q], A[(q + 1) % (2 * n)]; k.face([(x0, y0, z - h * .35), (x1, y1, z - h * .35), (x1, y1, z + h * .35), (x0, y0, z + h * .35)], c)
            if k.hi or i in (0, m - 1): k.face([(0, 0, z + h), (x0, y0, z + h * .35), (x1, y1, z + h * .35)], c, cols=[shade(c.col, .45), c.col, c.col]); k.face([(0, 0, z - h), (x1, y1, z - h * .35), (x0, y0, z - h * .35)], c, cols=[shade(c.col, .45), c.col, c.col])


@model('Wash_BrushSide', cat='building', lods=2, ao=.5, ground=False)
def brush_side(k): bristles(k, 2.10, .46)


@model('Wash_BrushTop', cat='building', lods=2, ao=.5, ground=False)
def brush_top(k):
    with k.at(0, 0, 0, 0, 90): bristles(k, 3.00, .42)


@model('Sport_Springboard', cat='sport', lods=3, ao=.8)
def springboard(k):
    """Diving springboard .92 x 3.8 m: concrete stand, steps, adjustable fulcrum, rails. Board top 1.15, tip at y 2.35."""
    bl = Mat(PAINT, '#D9DAD4'); aqua = Mat(RUBBER, '#4E8C92')
    if k.far: k.span(-.43, .43, -1.22, .12, 0, .94, P.slab, skip='d'); k.span(-.28, .28, -.80, 2.35, 1.09, 1.155, bl, top=aqua); return
    k.span(-.46, .46, -1.25, .16, 0, .10, P.plinth, bevel=.015, skip='d'); k.span(-.42, .42, -1.20, .11, .10, .88, P.slab, bevel=.025, skip='d'); k.span(-.46, .46, -1.24, .15, .88, .945, Mat(STONE, '#B9B2A2'), bevel=.015)
    k.span(-.40, .40, -1.18, .09, .945, .952, aqua, skip='d')
    k.cyl((-.34, .02, 1.02), (.34, .02, 1.02), .060, .060, 14 if k.hi else 8, P.rubber); [k.box((s * .34, .02, .99), (.05, .20, .12), inox, bevel=.01) for s in (-1, 1)]; k.span(-.26, .26, -.84, -.70, .95, 1.088, inox, bevel=.01)
    # board: tapered plank with grip surface and a dark tip line
    S = [(-.84, 1.088, 1.128), (.02, 1.084, 1.138), (1.2, 1.100, 1.146), (2.35, 1.116, 1.148)]
    for (y0, a0, b0), (y1, a1, b1) in zip(S, S[1:]):
        k.face([(-.255, y0, b0), (.255, y0, b0), (.255, y1, b1), (-.255, y1, b1)], bl); k.face([(.255, y0, a0), (-.255, y0, a0), (-.255, y1, a1), (.255, y1, a1)], bl.dark(.7)); k.face([(-.225, y0 + .01, b0 + .004), (.225, y0 + .01, b0 + .004), (.225, y1 - .01, b1 + .004), (-.225, y1 - .01, b1 + .004)], aqua)
        k.face([(.255, y0, a0), (.255, y1, a1), (.255, y1, b1), (.255, y0, b0)], bl.dark(.85)); k.face([(-.255, y1, a1), (-.255, y0, a0), (-.255, y0, b0), (-.255, y1, b1)], bl.dark(.85))
    k.face([(.255, 2.35, 1.116), (-.255, 2.35, 1.116), (-.255, 2.35, 1.148), (.255, 2.35, 1.148)], m_red); k.face([(-.255, -.84, 1.088), (.255, -.84, 1.088), (.255, -.84, 1.128), (-.255, -.84, 1.128)], bl)
    for s in (-1, 1):
        k.tube([(s * .38, -1.14, .94), (s * .38, -1.14, 1.72), (s * .38, -1.08, 1.84), (s * .38, -.96, 1.88), (s * .38, -.10, 1.88), (s * .38, .02, 1.84), (s * .38, .06, 1.72), (s * .38, .06, .94)], .020, 8 if k.hi else 5, inox); k.beam((s * .38, -1.14, 1.42), (s * .38, .06, 1.42), .026, .026, inox, caps=False)
        k.tube([(s * .30, -1.40, 0), (s * .30, -1.24, .92)], .018, 6, inox)
    for i, z in enumerate((.25, .50, .75)): k.span(-.30, .30, -1.43 + i * .05, -1.24 + i * .03, z - .02, z + .02, Mat(METAL, '#8D9294'), bevel=.008 if k.hi else 0)


# ------------------------------------------------------------------ traffic signals (TrafficSignalNetwork puts the live lenses in front)
sig = Mat(PMETAL, '#1E2124'); mast_ = Mat(METAL, '#8E9698'); band_ = Mat(PAINT, '#D2A233')


def hood(k, z, r, y0, L):
    """Round sun visor over one lens, open at the bottom."""
    n = 10 if k.hi else 5; A = [math.radians(-28 + 236 * i / n) for i in range(n + 1)]
    for a, b in zip(A, A[1:]):
        p = lambda t, q, y: (q * math.cos(t), y, z + q * math.sin(t)); la = L * (.55 + .45 * max(0, math.sin(a))); lb = L * (.55 + .45 * max(0, math.sin(b)))
        k.face([p(a, r, y0), p(a, r, y0 + la), p(b, r, y0 + lb), p(b, r, y0)][::-1], sig); k.face([p(a, r - .008, y0), p(a, r - .008, y0 + la), p(b, r - .008, y0 + lb), p(b, r - .008, y0)], sig.dark(.7))


@model('Signal_Head', cat='street', lods=3, ao=.3, ground=False)
def signal_head(k):
    """Vehicle signal .42 x 1.22 x .34, centred; lens seats at z +-.36 and 0, y .18; white-edged backing board."""
    if k.far: k.span(-.28, .28, -.165, -.115, -.68, .68, P.white); k.span(-.21, .21, -.17, .17, -.61, .61, sig); return
    k.span(-.28, .28, -.165, -.140, -.68, .68, P.white, bevel=.008); k.span(-.245, .245, -.141, -.115, -.645, .645, sig, bevel=.006, skip='b')
    for z in (-.36, 0, .36):
        k.span(-.20, .20, -.17, .155, z - .176, z + .176, sig, bevel=.028 if k.hi else .0)
        k.at(0, .155, z, rx=-90).lathe([(.166, 0), (.166, .014), (.146, .018), (.146, .004), (0, .002)], 16 if k.hi else 8, sig, crease=40); k.x = k.stack.pop()
        hood(k, z, .160, .165, .25)
    if k.hi: k.cyl((0, -.02, .53), (0, -.02, .64), .035, .035, 8, sig); k.cyl((0, -.02, -.60), (0, -.02, -.53), .035, .035, 8, sig); [k.box((s * .20, -.03, z), (.016, .05, .05), mast_) for s in (1,) for z in (-.48, -.24, .12, .24, .48)]


@model('Signal_Ped', cat='street', lods=3, ao=.3, ground=False)
def signal_ped(k):
    """Pedestrian signal .32 x .64 x .24, centred; lens seats at z +-.14, y .13."""
    if k.far: k.span(-.16, .16, -.12, .12, -.32, .32, sig); return
    for z in (-.15, .15):
        k.span(-.155, .155, -.12, .105, z - .145, z + .145, sig, bevel=.024 if k.hi else 0)
        k.at(0, .105, z * .14 / .15, rx=-90).lathe([(.128, 0), (.128, .012), (.110, .016), (.110, .004), (0, .002)], 14 if k.hi else 7, sig, crease=40); k.x = k.stack.pop()
        hood(k, z * .14 / .15, .124, .112, .17)
    if k.hi: k.box((0, -.13, 0), (.10, .06, .16), mast_, bevel=.01)


@model('Signal_Mast', cat='street', lods=3, ao=.6)
def signal_mast(k):
    """Tapered steel column 5.3 m with a cantilever arm 2.65 m towards +y at z 5.20; flange, hatch, two reflective bands."""
    n = 14 if k.hi else 8 if k.lod == 1 else 5
    if k.far: k.cyl((0, 0, 0), (0, 0, 5.3), .10, .07, n, mast_, caps=''); k.beam((0, 0, 5.20), (0, 2.65, 5.20), .11, .11, mast_); return
    k.span(-.24, .24, -.24, .24, 0, .09, P.slab, bevel=.015 if k.hi else 0, skip='d'); k.span(-.17, .17, -.17, .17, .09, .115, mast_, bevel=.004 if k.hi else 0, skip='d')
    if k.hi: [k.cyl((x, y, .115), (x, y, .165), .017, .017, 6, mast_.dark(.7)) for x in (-.13, .13) for y in (-.13, .13)]
    k.lathe([(.125, .115), (.110, .20), (.100, .24), (.098, 1.2), (.086, 3.2), (.074, 5.24), (.080, 5.25), (.080, 5.30), (.03, 5.34), (0, 5.345)], n, mast_, crease=40)
    for z, h in ((.95, .22), (1.50, .18)): k.lathe([(.101, z - h / 2), (.1035, z - h / 2), (.1025, z + h / 2), (.099, z + h / 2)], n, band_, crease=30)
    if k.hi: k.span(-.045, .045, .07, .108, .42, .72, mast_.dark(.82), bevel=.006, skip='b'); k.cyl((0, .10, .57), (0, .114, .57), .012, .012, 6, P.dark)
    a = [(0, .02, 4.86), (0, .16, 5.06), (0, .42, 5.17), (0, .80, 5.205), (0, 2.66, 5.215)] if k.hi else [(0, .02, 4.95), (0, .5, 5.19), (0, 2.66, 5.215)]
    k.tube(a, .050, 10 if k.hi else 5, mast_); k.beam((0, .05, 5.215), (0, .85, 5.215), .045, .045, mast_, caps=False)
    k.beam((0, 2.30, 5.05), (0, 2.30, 5.27), .07, .11, mast_.dark(.8))


@model('Signal_CrossSign', cat='street', lods=2, ao=.2, ground=False)
def cross_sign(k):
    """Blue pedestrian-crossing plate .54 m, centred, white triangle with a walking figure."""
    bl = Mat(PMETAL, '#2B5C8C'); w = P.white
    k.span(-.27, .27, -.012, .006, -.27, .27, w, bevel=.004 if k.hi else 0); k.span(-.255, .255, .006, .010, -.255, .255, bl, skip='b')
    k.face([(.215, .013, -.165), (-.215, .013, -.165), (0, .013, .205)], w)
    if k.hi:
        y = .016; f = lambda q: k.face([(a, y, b) for a, b in q], sig)
        f([(.022 * math.cos(TAU * i / 8), .088 + .022 * math.sin(TAU * i / 8)) for i in range(8)][::-1]); f([(.028, .058), (.022, -.035), (-.022, -.035), (-.026, .058)])
        f([(.020, -.035), (.062, -.125), (.036, -.125), (-.004, -.035)]); f([(.004, -.035), (-.040, -.125), (-.066, -.125), (-.022, -.035)]); f([(.028, .056), (.070, -.005), (.054, -.012), (.018, .036)]); f([(-.018, .036), (-.058, -.006), (-.072, .004), (-.026, .056)])
        [k.box((0, -.03, z), (.10, .05, .03), mast_) for z in (-.15, .15)]


@model('Dist_Kitabe', cat='sign', lods=2, ao=.3, ground=False)
def kitabe(k):
    """Mosque inscription slab 5.9 x .92 m, centred, front +y: dark green marble in a limestone frame with a gilded fillet."""
    w, h, t = 2.95, .46, .11
    k.span(-w + t, w - t, -.02, .045, -h + t, h - t, Mat(MARBLE, '#33463C'), skip='b')
    for a, b, c, d in ((-w, w, h - t, h), (-w, w, -h, -h + t), (-w, -w + t, -h + t, h - t), (w - t, w, -h + t, h - t)): k.span(a, b, -.02, .095, c, d, lst, bevel=.022 if k.hi else 0, skip='b')
    if k.hi:
        g, i = Mat(METAL, '#B8923F'), .022
        for a, b, c, d in ((-w + t, w - t, h - t - i, h - t), (-w + t, w - t, -h + t, -h + t + i), (-w + t, -w + t + i, -h + t, h - t), (w - t - i, w - t, -h + t, h - t)): k.span(a, b, .045, .062, c, d, g, skip='b')
        for s in (-1, 1): rosette(k, s * (w - t - .22), .046, 0, .13, g)


@model('Sign_StreetPole', cat='sign', lods=2, ao=.3)
def street_pole(k):
    """Galvanised sign post, 3.2 m, base flange and cap."""
    n = 10 if k.hi else 5; k.lathe([(.085, 0), (.085, .012), (.048, .018), (.046, .07), (.032, .09), (.030, 3.17), (.036, 3.175), (.030, 3.20), (0, 3.21)], n, P.galv, crease=40)
    if k.hi: [k.cyl((.064 * math.cos(a), .064 * math.sin(a), .012), (.064 * math.cos(a), .064 * math.sin(a), .030), .009, .009, 6, P.galv.dark(.7)) for a in (.8, 2.37, 3.94, 5.5)]; [k.box((0, 0, z), (.10, .072, .030), P.galv.dark(.85), bevel=.006) for z in (2.84, 3.06)]


@model('Sign_StreetPlate', cat='sign', lods=2, ao=.2, ground=False)
def street_plate(k):
    """Two-sided enamel street-name plate 2.0 x .42 m, centred; text planes at y +-.05."""
    red = Mat(PAINT, '#A5342E'); k.span(-1.02, 1.02, -.040, .040, -.215, .215, P.white, bevel=.012 if k.hi else 0)
    for s in (0, 180):
        with k.at(0, 0, 0, s):
            k.span(-.995, .995, .040, .0425, -.190, .190, red, skip='b')
            if k.hi:
                for a, b, c, d in ((-.965, .965, .158, .166), (-.965, .965, -.166, -.158), (-.965, -.957, -.158, .158), (.957, .965, -.158, .158)): k.face([(b, .0440, c), (a, .0440, c), (a, .0440, d), (b, .0440, d)], P.white)
