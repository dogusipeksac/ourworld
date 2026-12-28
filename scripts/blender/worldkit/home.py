"""Home and shop interiors with soft furniture. Same names, footprint, seat heights and front (+y) as the older FBX they replace.
OW_Home* are placed by HomeDecorManager through OurWorldModelLibrary.KitModels."""
import math
from mathutils import Vector, noise
from wk import *
from landmarks import TAU
from buildings import PV
from props import goods
from street import card, steel
oak = Mat(WOOD, '#8A5A34'); oak_l = Mat(WOOD, '#A87848'); wal = Mat(WOOD, '#5A3A26'); shell = Mat(PAINT, '#EDEBE5'); wht = Mat(PMETAL, '#E4E4DF'); drk = Mat(PMETAL, '#262A2E'); china = Mat(PAINT, '#F3F0E8'); brass = Mat(METAL, '#B98E3E'); scr = Mat(EMIT, '#5FA8B4')
teal = Mat(FABRIC, '#2F6A69'); cream = Mat(FABRIC, '#D9CDB4'); must = Mat(FABRIC, '#C08A32'); brick_ = Mat(FABRIC, '#9A3B2E'); linen = Mat(FABRIC, '#ECE7DA'); blue = Mat(FABRIC, '#4B6C8C'); tea_ = Mat(PAINT, '#8C2A16'); papers = Mat(PAINT, '#F1EDE2')


def soft(k, c, s, mat, r=.06, puff=.02, seam=.80, seed=0, skip='', rz=0, ry=0, rx=0, cloth=.004):
    """Upholstered block: rounded edges, filled faces, worn lighter tops and dark seams. c centre, s size, puff how far the filling pushes each face out."""
    h = [q / 2 for q in s]; off = Vector((seed * 3.1, seed * 1.7, seed * 5.3)); V = {}; F = []
    def lines(a):
        b = max(.0, 1 - min(r, h[a] * .98) / h[a]); return [-1, -b, 0, b, 1] if k.hi and h[a] > .05 else [-1, -b, b, 1] if k.hi or k.lod == 1 else [-1, 1]
    def shape(q):
        p = Vector([q[i] * h[i] for i in range(3)]); lim = [max(0, x - min(r, x * .98)) for x in h]; a = Vector([max(-lim[i], min(lim[i], p[i])) for i in range(3)]); d = p - a
        if d.length > 1e-6: d = Vector([d[i] / max(1e-6, h[i] - lim[i]) for i in range(3)]).normalized(); p = a + Vector([d[i] * (h[i] - lim[i]) for i in range(3)])
        for i in range(3):
            u, v = [q[j] for j in range(3) if j != i]
            if abs(q[i]) > .999: p[i] += math.copysign(puff * (1 - u * u) * (1 - v * v), q[i])
        if cloth and k.hi: p += Vector((noise.noise(p * 5 + off), noise.noise(p * 5 + off * 2), noise.noise(p * 4 + off * 3))) * cloth * 2
        return p
    L = [lines(i) for i in range(3)]
    for ax, name in ((0, 'lr'), (1, 'bf'), (2, 'dt')):
        u, v = [i for i in range(3) if i != ax]
        for sg in (-1, 1):
            if name[(sg + 1) // 2] in skip: continue
            for i in range(len(L[u]) - 1):
                for j in range(len(L[v]) - 1):
                    ids = []
                    for a, b in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                        q = [0, 0, 0]; q[ax] = sg; q[u] = L[u][a]; q[v] = L[v][b]; key = tuple(round(x, 4) for x in q); V.setdefault(key, shape(q)); ids.append(key)
                    n = (V[ids[1]] - V[ids[0]]).cross(V[ids[2]] - V[ids[0]])
                    F.append(ids if n[ax] * sg > 0 else ids[::-1])
    N = {q: Vector() for q in V}
    for f in F:
        n = (V[f[2]] - V[f[0]]).cross(V[f[3]] - V[f[1]])
        for q in f: N[q] += n
    def tone(q):
        e = sorted(abs(x) for x in q)[1]; return shade(mat.col, (1.07 if q[2] > .9 else 1.0) * (seam + (1 - seam) * min(1, (1 - e) * 5 + (.5 if q[2] > .9 else 0))) + .10 * noise.noise(V[q] * 7 + off))
    with k.at(*c, rz, ry, rx):
        m3 = k.x.to_3x3().inverted().transposed()
        for f in F: k.face([V[q] for q in f], mat, None, [(m3 @ N[q]).normalized() for q in f], cols=[tone(q) for q in f])


def pillow(k, c, w, mat, rx=-14, rz=0, seed=0, t=.13, h=None):
    """Loose cushion: thin at the welt, full in the middle, with a contrasting welt."""
    h = h or w; n = 6 if k.hi else 4
    P = lambda u, v, s: Vector((u * w / 2 * (1 - .07 * (1 - v * v)), s * t / 2 * ((1 - u ** 4) * (1 - v ** 4)) ** .5, v * h / 2 * (1 - .07 * (1 - u * u))))
    with k.at(*c, rz, 0, rx):
        m3 = k.x.to_3x3().inverted().transposed()
        for s in (-1, 1):
            G = [[P(-1 + 2 * i / n, -1 + 2 * j / n, s) for j in range(n + 1)] for i in range(n + 1)]
            def nrm(i, j): a = G[min(n, i + 1)][j] - G[max(0, i - 1)][j]; b = G[i][min(n, j + 1)] - G[i][max(0, j - 1)]; q = a.cross(b) * -s; return (m3 @ q).normalized()
            for i in range(n):
                for j in range(n):
                    q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; q = q[::-1] if s > 0 else q; k.face([G[a][b] for a, b in q], mat, None, [nrm(a, b) for a, b in q], cols=[shade(mat.col, .80 + .24 * min(1, 3 * min(a, n - a, b, n - b) / n) + .08 * noise.noise(G[a][b] * 9 + Vector((seed, 0, 0)))) for a, b in q])
        if k.hi: k.tube([P(u, v, 0) for u, v in ((-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1))], .006, 3, mat.dark(.62), caps=False)


def leg(k, x, y, h, mat=wal, r=.022, lean=(0, 0)): k.cyl((x + lean[0], y + lean[1], 0), (x, y, h), r * .62, r, 8 if k.hi else 5, mat, caps='')


def glass_tea(k, x, y, z):
    """Tulip glass on its saucer."""
    n = 10 if k.hi else 6; k.lathe_at(x, y, z, [(.020, 0), (.044, .006), (.046, .009), (.026, .006), (0, .006)], n, china); k.lathe_at(x, y, z + .007, [(.017, 0), (.021, .010), (.016, .034), (.019, .054)], n, tea_, crease=70); k.lathe_at(x, y, z + .007, [(.019, .054), (.023, .070)], n, Mat(PAINT, '#C9D2D0'), crease=70); k.lathe_at(x, y, z + .007, [(.019, .055), (0, .055)], n, tea_.dark(.8))
    if k.hi: k.beam((x + .030, y - .02, z + .012), (x + .036, y + .028, z + .012), .004, .002, steel)


def caydanlik(k, x, y, z, s=1.0):
    """Double teapot: kettle below, brewing pot on top."""
    n = 14 if k.hi else 8; m = Mat(METAL, '#C4C8CA')
    with k.at(x, y, z, 30, s=s):
        k.lathe([(.060, 0), (.082, .010), (.088, .050), (.074, .095), (.056, .108), (.058, .114)], n, m, crease=60); k.lathe([(.050, .114), (.060, .122), (.062, .152), (.048, .186), (.034, .194), (.040, .198), (.030, .208), (.0, .213)], n, m, crease=60); k.lathe_at(0, 0, .212, [(.008, 0), (.012, .010), (.0, .020)], 6, drk)
        k.tube([(.078, 0, .035), (.105, 0, .060), (.122, 0, .092)], [.014, .010, .007], 6 if k.hi else 4, m); k.tube([(.055, 0, .145), (.078, 0, .165), (.090, 0, .185)], [.010, .008, .006], 6 if k.hi else 4, m)
        k.tube([(-.076, 0, .088), (-.118, 0, .085), (-.122, 0, .040), (-.086, 0, .028)], .0075, 5 if k.hi else 3, drk); k.tube([(-.050, 0, .184), (-.090, 0, .180), (-.092, 0, .148), (-.060, 0, .138)], .0065, 5 if k.hi else 3, drk)


def table_top(k, w, d, z, t, mat, bev=.010): k.box((0, 0, z - t / 2), (w, d, t), mat, bevel=bev)


@model('Interior_TurkishSofaL', cat='interior', ao=.8)
def sofa(k):
    """Three seats and a chaise on the +x side; seat top .49, open towards +y."""
    k.span(-1.24, 1.24, -.40, .40, .11, .30, teal.dark(.78), bevel=.02, skip='t'); k.span(.56, 1.28, .38, 1.24, .11, .30, teal.dark(.78), bevel=.02, skip='t')
    for x, y in ((-1.18, -.34), (1.2, -.34), (-1.18, .34), (.63, 1.17), (1.22, 1.17)): leg(k, x, y, .12, oak, .026)
    for i, x in enumerate((-.82, 0, .82)):
        if x < .5: soft(k, (x, .06, .385), (.80, .76, .20), teal, .055, .022, seed=i)
        soft(k, (x, -.205, .70), (.79, .22, .46), teal, .085, .035, seed=i + 5, rx=9)
    soft(k, (.92, .47, .385), (.76, 1.60, .20), teal, .055, .022, seed=9); soft(k, (0, -.375, .57), (2.62, .155, .70), teal, .06, .008, seed=3, skip='d')
    for x in (-1.29, 1.29): soft(k, (x, .02, .425), (.165, .88, .46), teal, .065, .012, seed=x > 0, skip='d')
    pillow(k, (-1.0, -.02, .665), .40, brick_, -20, 14, 1); pillow(k, (.06, -.03, .660), .38, must, -18, -8, 2); pillow(k, (.98, -.02, .665), .40, cream, -20, -16, 3); pillow(k, (.72, .02, .635), .30, brick_.of('#7E8C6A'), -26, 10, 4, .11)
    if k.hi:   # knitted throw over the chaise end
        for i in range(7): x0 = .60 + i * .094; k.face([(x0, 1.00, .519), (x0 + .094, 1.00, .519), (x0 + .094, 1.275, .512), (x0, 1.275, .512)], cream if i % 2 else must.of('#CDB48A')); k.face([(x0 + .094, 1.318, .29), (x0, 1.318, .29), (x0, 1.275, .512), (x0 + .094, 1.275, .512)], cream if i % 2 else must.of('#CDB48A'))


@model('Interior_TurkishTeaTable', cat='interior', lods=3, ao=.6)
def teatable(k):
    z = .465
    if k.far:
        k.box((0, 0, z - .017), (1.15, .68, .034), oak)
        k.box((0, 0, .175), (1.0, .54, .020), wal)
        for x in (-.515, .515):
            for y in (-.285, .285): k.cyl((x, y, 0), (x, y, .432), .020, .025, 4, wal, caps='')
        return
    table_top(k, 1.15, .68, z, .034, oak, .012); k.span(-.50, .50, -.27, .27, .395, .432, wal, skip='t'); k.box((0, 0, .175), (1.0, .54, .020), wal, bevel=.006)
    for x in (-.515, .515):
        for y in (-.285, .285): k.cyl((x * 1.015, y * 1.02, 0), (x, y, .432), .017, .027, 6 if k.hi else 4, wal, caps='')
    n = 14 if k.hi else 8; m = Mat(METAL, '#C2C6C6'); k.lathe_at(-.12, .02, z, [(.205, 0), (.234, .014), (.200, .004), (0, .004)], n, m, crease=35)
    if k.hi: [k.tube([(-.12 + s * .222, -.03, z + .014), (-.12 + s * .258, -.02, z + .026), (-.12 + s * .258, .06, z + .026), (-.12 + s * .222, .07, z + .014)], .005, 3, m, caps=False) for s in (-1, 1)]
    caydanlik(k, -.19, .06, z + .004)
    for x, y in ((-.02, .115), (.02, -.02), (-.075, -.125), (.30, .10)): glass_tea(k, x, y, z + (.004 if x < .1 else 0))
    if k.hi:
        k.lathe_at(-.235, -.105, z + .004, [(.024, 0), (.031, .024), (.0, .034)], 6, china)
    k.lathe_at(.33, -.12, z, [(.070, 0), (.120, .014), (.080, .006), (0, .006)], 10 if k.hi else 7, china, crease=35)
    for i in range(5 if k.hi else 2): a = i * 2.4; r = .025 + .05 * (i % 3) / 2; k.lathe_at(.33 + r * math.cos(a), -.12 + r * math.sin(a), z + .007, [(.026, 0), (.026, .010), (0, .017)], 5, Mat(PAINT, ('#C98B45', '#B8743A', '#D6A25C')[i % 3]))
    k.box((-.36, .02, .197), (.22, .30, .022), papers.of('#A34A36'), bevel=.003); k.box((-.35, .03, .216), (.20, .27, .016), papers.of('#3D5F78'), bevel=.003); k.box((.34, -.02, .190), (.24, .32, .010), papers)


@model('Interior_TurkishRugKilim', cat='interior', lods=3, ao=.4)
def kilim(k):
    """Woven flat rug: hooked medallions between running-dog borders; mobile-budget mesh."""
    W, D = 2.80, 1.95; col = dict(r='#8E2F27', n='#2C3E58', c='#D8C8A6', o='#B9762F', g='#5E6B4A', d='#5B211C')
    if k.far:
        k.span(-W / 2, W / 2, -D / 2, D / 2, 0, .016, Mat(FABRIC, col['r']), skip='d')
        k.face([(-W * .35, -D * .32, .018), (W * .35, -D * .32, .018), (W * .35, D * .32, .018), (-W * .35, D * .32, .018)], Mat(FABRIC, col['n']))
        return
    nx, ny = (28, 20) if k.hi else (14, 10); cw, cd = W / nx, D / ny
    def motif(i, j):
        u, v = (i + .5) / nx * 56, (j + .5) / ny * 39; a, b = min(u, 56 - u), min(v, 39 - v); e = min(a, b)
        if e < 1.5: return 'd'
        if e < 2.5: return 'c'
        if e < 5.5: t = (u if b < a else v); return 'c' if abs((t % 4) - 2) > (e - 2) * .62 else 'n'
        if e < 6.5: return 'o'
        if e < 7.5: return 'd'
        x = abs(((u - 7) % 14) - 7); y = abs(v - 19.5); q = x + y * .78
        if q < 1.8: return 'o'
        if q < 3.4: return 'c'
        if q < 5.2: return 'n'
        if q < 6.2: return 'c'
        if q < 7.6: return 'g' if int((u - 7) // 14) % 2 else 'o'
        if q < 8.4: return 'd'
        w = abs((u % 7) - 3.5) + abs((v % 6) - 3); return 'c' if w < 1.1 else 'o' if w < 1.9 else 'r'
    for j in range(ny):
        i = 0; y0 = -D / 2 + j * cd
        while i < nx:
            m = motif(i, j); q = i
            while q < nx and motif(q, j) == m: q += 1
            x0, x1 = -W / 2 + i * cw, -W / 2 + q * cw; f = lambda x, y: .017 + (.003 * noise.noise(Vector((x * 1.6, y * 1.6, 1))) if k.hi else 0); s = .94 + .10 * ((j * 7 + i * 3) % 5) / 5
            k.face([(x0, y0, f(x0, y0)), (x1, y0, f(x1, y0)), (x1, y0 + cd, f(x1, y0 + cd)), (x0, y0 + cd, f(x0, y0 + cd))], Mat(FABRIC, shade(col[m], s)), None, [Vector((0, 0, 1))] * 4); i = q
    for a, b in (((-W / 2, -D / 2), (W / 2, -D / 2)), ((W / 2, -D / 2), (W / 2, D / 2)), ((W / 2, D / 2), (-W / 2, D / 2)), ((-W / 2, D / 2), (-W / 2, -D / 2))): k.face([(*a, 0), (*b, 0), (*b, .017), (*a, .017)], Mat(FABRIC, col['d']))
    n = 18 if k.hi else 4
    for s in (-1, 1):
        for i in range(n): y = -D / 2 + D * (i + .5) / n; w = D / n * .36; q = [(s * W / 2, y - w, .012), (s * (W / 2 + .075), y - w * .7, .004), (s * (W / 2 + .078), y + w * .7, .004), (s * W / 2, y + w, .012)]; k.face(q if s > 0 else q[::-1], Mat(FABRIC, '#D8CBAE'))


def chair(k, x, y, rz):
    """Dining chair, seat top .47, back towards -y of its own frame."""
    with k.at(x, y, 0, rz):
        if k.far:
            k.box((0, 0, .44), (.42, .42, .06), cream)
            k.box((0, -.21, .76), (.38, .05, .42), wal)
            [k.span(sx * .18 - .02, sx * .18 + .02, sy * .18 - .02, sy * .18 + .02, 0, .42, wal, skip='td') for sx in (-1, 1) for sy in (-1, 1)]
            return
        for sx in (-1, 1): k.cyl((sx * .185, .185, 0), (sx * .180, .165, .43), .014, .020, 6 if k.hi else 4, wal, caps=''); k.tube([(sx * .185, -.235, 0), (sx * .182, -.180, .42), (sx * .178, -.205, .72), (sx * .168, -.245, .99)], [.014, .020, .018, .013], 5 if k.hi else 4, wal)
        k.span(-.20, .20, -.19, .19, .385, .425, wal, skip='t')
        if k.hi: soft(k, (0, 0, .447), (.43, .42, .055), cream, .024, .010, seed=x)
        else: k.box((0, 0, .447), (.42, .41, .055), cream)
        for i, z in enumerate((.66, .80, .93) if k.hi else (.70, .91)): yy = -.20 - .05 * max(0, z - .70) / .28; h = .045 if i < 2 else .085; k.beam((-.176, yy, z), (.176, yy, z), .018, h, wal, caps=False)


@model('Interior_DiningSet', cat='interior', lods=3, ao=.8)
def dining(k):
    """Table 1.56 x .90 at .78 and four chairs on the long sides."""
    z = .78
    if k.far:
        k.box((0, 0, z - .018), (1.56, .90, .036), oak_l)
        for x in (-.68, .68):
            for y in (-.36, .36): k.span(x - .03, x + .03, y - .03, y + .03, 0, .74, wal, skip='td')
        for x in (-.42, .42): chair(k, x, -.545, 0); chair(k, x, .545, 180)
        return
    table_top(k, 1.56, .90, z, .036, oak_l, .012); k.span(-.68, .68, -.36, .36, .665, .744, wal, skip='td')
    for x in (-.68, .68):
        for y in (-.36, .36): k.cyl((x * 1.02, y * 1.03, 0), (x, y, .744), .022, .036, 7 if k.hi else 5, wal, caps='')
    for x in (-.42, .42): chair(k, x, -.545, 0); chair(k, x, .545, 180)
    k.span(-.62, .62, -.16, .16, z, z + .003, linen, skip='d'); [k.span(s * .60 - .012, s * .60 + .012, -.16, .16, z + .003, z + .004, brick_, skip='d') for s in (-1, 1)]
    n = 10 if k.hi else 6; k.lathe_at(0, 0, z + .003, [(.055, 0), (.155, .062), (.172, .078), (.120, .044), (0, .022)], n, china, crease=60)
    if k.hi:
        for i, (a, r, c) in enumerate(((0, .075, '#C24E2E'), (1.5, .078, '#D8932E'), (3.1, .074, '#B7B94A'), (4.6, .076, '#C24E2E'), (0, 0, '#D8932E'))): k.lathe_at(r * math.cos(a), r * math.sin(a), z + (.052 if i < 4 else .090), [(.024, 0), (.040, .032), (.028, .062), (0, .070)], 6, Mat(PAINT, c))
    for x in (-.42, .42):
        for s in (-1, 1):
            k.lathe_at(x, s * .29, z, [(.060, 0), (.108, .012), (.070, .005), (0, .005)], n, china, crease=35)
            if k.hi: k.lathe_at(x + .16, s * .22, z, [(.022, 0), (.028, .092), (.021, .008), (0, .008)], 6, Mat(PAINT, '#C6D2D3'), crease=60); k.beam((x - .135, s * .22, z + .004), (x - .135, s * .38, z + .004), .010, .004, steel)


@model('Interior_StudyDesk', cat='interior', lods=3, ao=.8)
def desk(k):
    """Desk 1.36 x .66 with drawers at +x; the user sits on the +y side."""
    z = .77
    if k.far:
        k.box((0, 0, z - .016), (1.36, .66, .032), oak)
        k.span(.23, .65, -.29, .29, 0, .74, shell, skip='d')
        k.span(-.64, -.60, -.28, .28, 0, .74, drk, skip='d')
        k.box((-.12, -.185, 1.065), (.62, .03, .37), drk)
        k.box((-.12, .53, .46), (.46, .46, .08), teal); k.box((-.12, .74, .78), (.44, .07, .44), teal)
        return
    k.box((0, 0, z - .016), (1.36, .66, .032), oak, bevel=.008); k.span(.23, .65, -.29, .29, .05, .735, shell, bevel=.006, skip='td'); k.span(.25, .63, -.27, .27, 0, .05, drk, skip='td')
    for i, (a, b) in enumerate(((.57, .715), (.41, .555), (.08, .395))): k.span(.245, .635, .29, .306, a, b, shell.dark(.97), bevel=.005, skip='b'); k.span(.38, .50, .306, .320, b - .035, b - .022, steel)
    for y in (-.265, .265): k.beam((-.62, y, 0), (-.62, y, .738), .035, .035, drk)
    k.beam((-.62, -.265, .03), (-.62, .265, .03), .035, .03, drk, caps=False); k.beam((-.62, -.265, .70), (.23, -.265, .70), .02, .06, drk, caps=False)
    # monitor, keyboard, mouse on a mat, lamp, books, mug
    k.box((-.12, -.185, 1.065), (.62, .022, .37), drk, bevel=.006); k.box((-.12, -.200, 1.06), (.30, .02, .20), drk, bevel=.008); k.face([(.18, -.1735, .895), (-.42, -.1735, .895), (-.42, -.1735, 1.238), (.18, -.1735, 1.238)], Mat(EMIT, '#3E6F86'))
    if k.hi:   # what is on the screen: an open window with text and a side bar
        q = lambda a, b, c, d, m: k.face([(b, -.1722, c), (a, -.1722, c), (a, -.1722, d), (b, -.1722, d)], m); q(-.40, -.02, .93, 1.21, Mat(EMIT, '#E8ECEA')); q(-.40, -.02, 1.19, 1.21, Mat(EMIT, '#28536B')); q(.01, .16, 1.05, 1.20, Mat(EMIT, '#D8A24A')); q(.01, .16, .93, 1.03, Mat(EMIT, '#6FA07C'))
    k.beam((-.12, -.20, .78), (-.12, -.20, 1.0), .04, .022, drk); k.box((-.12, -.17, .776), (.24, .17, .010), drk, bevel=.004); k.box((-.12, .10, .7715), (.62, .27, .003), Mat(FABRIC, '#3A3F45')); k.box((-.17, .09, .782), (.40, .125, .014), drk, bevel=.004)
    if k.hi:
        [k.box((-.17, .05 + j * .027, .7915), (.37, .019, .006), Mat(PAINT, '#4B5056')) for j in range(4)]
    k.box((.11, .09, .783), (.056, .090, .028), Mat(PAINT, '#2C3034'), bevel=.010)
    k.lathe_at(.55, -.20, z, [(.075, 0), (.075, .012), (.012, .018)], 9 if k.hi else 6, drk); k.tube([(.55, -.20, .785), (.58, -.22, 1.00), (.44, -.16, 1.17)], .008, 4 if k.hi else 3, drk)
    with k.at(.42, -.15, 1.165, 20, -25): k.lathe([(.072, -.075), (.066, -.06), (.030, .0), (0, .014)], 9 if k.hi else 6, Mat(PMETAL, '#B0442F')); k.lathe([(0, -.060), (.064, -.066)], 9 if k.hi else 6, Mat(EMIT, '#FFE6B4'))
    for i, (w, c, a) in enumerate(((.20, '#9B3A2C', 4), (.19, '#31567A', -5), (.17, '#C2A057', 8))):
        with k.at(.40, .11, z + .002 + i * .032, a): k.box((0, 0, .015), (w, .145, .030), Mat(PAINT, c), bevel=.003); k.box((.004, .003, .015), (w - .004, .145, .022), papers)
    k.lathe_at(-.52, .02, z, [(.036, 0), (.038, .092), (.032, .070), (0, .070)], 8 if k.hi else 5, Mat(PAINT, '#3E6E6A'), crease=40)
    # swivel chair, seat .50, turned to the desk
    with k.at(-.12, .53, 0):
        for i in range(5): a = TAU * i / 5 + .3; x, y = .235 * math.cos(a), .235 * math.sin(a); k.beam((0, 0, .085), (x, y, .062), .034, .024, drk); k.cyl((x - .014 * math.sin(a), y + .014 * math.cos(a), .026), (x + .014 * math.sin(a), y - .014 * math.cos(a), .026), .026, .026, 6 if k.hi else 4, P.rubber)
        k.cyl((0, 0, .07), (0, 0, .42), .030, .022, 6 if k.hi else 4, drk); k.span(-.12, .12, -.12, .12, .405, .430, drk, bevel=.01)
        if k.hi: soft(k, (0, -.01, .465), (.47, .46, .080), teal, .036, .014, seed=2); soft(k, (0, .222, .80), (.44, .070, .46), teal, .034, .016, seed=4, rx=-7)
        else: k.box((0, -.01, .465), (.46, .45, .080), teal); k.box((0, .222, .80), (.44, .070, .46), teal)
        k.tube([(0, .12, .42), (0, .235, .45), (0, .255, .62)], .018, 4 if k.hi else 3, drk)
        for s in (-1, 1): k.tube([(s * .20, .05, .42), (s * .268, .04, .46), (s * .268, .02, .64)], .012, 4 if k.hi else 3, drk); k.box((s * .268, .0, .652), (.052, .24, .026), drk, bevel=.010)


@model('Interior_BedroomSet', cat='interior', ao=.9)
def bed(k):
    """Double bed, head at -y, with two bedside tables and lamps. Mattress top .59."""
    k.span(-.86, .86, -.98, 1.02, .13, .34, oak, bevel=.014, skip='t'); [leg(k, x, y, .14, wal, .034) for x in (-.80, .80) for y in (-.92, .96)]
    k.span(-.90, .90, -1.05, -.97, .12, 1.20, wal, bevel=.016); [soft(k, (-.60 + i * .40, -.955, .86), (.39, .07, .58), cream.dark(.92), .030, .020, seed=i) for i in range(4)]
    soft(k, (0, .02, .445), (1.66, 1.94, .24), linen, .055, .010, skip='d')
    # duvet: folds as height, hanging over both sides and the foot
    nx, ny = (16, 13) if k.hi else (6, 5); XS = [-.905] + [-.85 + 1.70 * i / (nx - 2) for i in range(nx - 1)] + [.905]; YS = [-.40 + 1.41 * j / (ny - 1) for j in range(ny)] + [1.075]
    def q(i, j):
        v = j / ny; x, y = XS[i], YS[j]; e = max(0, abs(x) - .85) / .055; g = max(0, y - 1.01) / .065; dr = max(e, g); z = .598 + .018 * noise.noise(Vector((x * 3.2, y * 2.6, 2))) + .014 * math.sin(x * 9 + 3 * noise.noise(Vector((x, y * 2, 5)))) * (1 - v * .5) - .27 * dr ** 1.5
        if j == 0: z -= .035
        return Vector((x * (1 - .012 * dr), y, z))
    G = [[q(i, j) for j in range(ny + 1)] for i in range(nx + 1)]; m3 = k.x.to_3x3()
    def nr(i, j): return ((G[min(nx, i + 1)][j] - G[max(0, i - 1)][j]).cross(G[i][min(ny, j + 1)] - G[i][max(0, j - 1)])).normalized()
    for i in range(nx):
        for j in range(ny):
            ids = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; m = linen if j < max(1, ny // 8) else blue; k.face([G[a][b] for a, b in ids], m, None, [nr(a, b) for a, b in ids], cols=[shade(m.col, .90 + 6 * (G[a][b].z - .598) * (G[a][b].z > .5) + .05 * ((a + b) % 2) * (m is blue)) for a, b in ids])
    for x, s in ((-.42, 1), (.42, 2)): soft(k, (x, -.70, .655), (.66, .40, .135), linen, .062, .030, seed=s, rx=8); soft(k, (x * .92, -.55, .700), (.50, .32, .115), blue.dark(.85) if s == 1 else blue.of('#6E88A2'), .055, .028, seed=s + 3, rx=22)
    for s in (-1, 1):
        x = s * 1.22; k.span(x - .23, x + .23, -.95, -.53, .13, .54, oak, bevel=.010); k.box((x, -.74, .55), (.49, .45, .022), wal, bevel=.006); [k.span(x - .205, x + .205, -.53, -.514, a, b, shell, bevel=.005, skip='b') for a, b in ((.16, .335), (.35, .525))]; [k.lathe_at(x, -.514, z, [(0, 0)] and [(.012, -.012), (.012, .012)], 6, brass) for z in (.25, .44)]; [leg(k, x + a * .19, -.74 + b * .17, .14, wal, .018) for a in (-1, 1) for b in (-1, 1)]
        n = 18 if k.hi else 8; k.lathe_at(x, -.78, .56, [(.062, 0), (.064, .012), (.022, .022), (.034, .055), (.046, .085), (.034, .125), (.012, .150), (.010, .185)], n, china.of('#C9BFA6') if s < 0 else china.of('#9FB0AE'), crease=60); k.lathe_at(x, -.78, .735, [(.135, 0), (.092, .165)], n, Mat(EMIT, '#F6DCA6'), crease=80); k.lathe_at(x, -.78, .735, [(.092, .165), (.0, .160)], n, Mat(EMIT, '#FFEFC9'))
    with k.at(-1.13, -.64, .561, 14): k.box((0, 0, .013), (.13, .19, .026), Mat(PAINT, '#7A3B2C'), bevel=.003); k.box((.004, 0, .013), (.128, .184, .018), papers)
    glass_tea(k, 1.32, -.62, .561)


def pack(k, x, y, z, w, d, h, c, kind, seed):
    """One article on a shelf: bottle, can, jar, carton or bag (mobile-budget)."""
    m = Mat(PAINT, c); lab = Mat(PAINT, mix(c, '#F3EBD6', .75)); n = 6 if k.hi else 4; r = w / 2
    if kind == 'bottle': k.lathe_at(x, y, z, [(r, 0), (r, h * .60), (r * .38, h * .84), (r * .38, h), (0, h)], n, m, crease=45)
    elif kind == 'can': k.lathe_at(x, y, z, [(r, 0), (r, h), (0, h)], n, m, crease=35)
    elif kind == 'jar': k.lathe_at(x, y, z, [(r, 0), (r, h * .76), (r * .80, h * .82)], n, m, crease=60); k.lathe_at(x, y, z, [(r * .84, h * .82), (r * .84, h), (0, h)], n, Mat(METAL, '#C9A24A' if seed % 2 else '#B33A2C'), crease=35)
    elif kind == 'bag': k.box((x, y, z + h * .44), (w * .94, d * .70, h * .86), m); k.span(x - w * .32, x + w * .32, y + d * .355, y + d * .365, z + h * .28, z + h * .62, lab, skip='b')
    else: k.box((x, y, z + h / 2), (w * .95, d, h), m); k.span(x - w * .34, x + w * .34, y + d / 2, y + d / 2 + .002, z + h * .30, z + h * .72, lab, skip='b')


@model('Interior_MarketShelf', cat='interior', lods=3, ao=.6)
def gondola(k):
    """Shop shelf 1.92 x .51 x 1.84, stocked by kind: water and soda, tins, jars, cartons and bags."""
    if k.far:
        k.span(-.95, .95, -.245, .24, 0, 1.84, wht, skip='d')
        k.span(-.95, .95, -.04, .248, 1.795, 1.84, Mat(PMETAL, '#A8342A'))
        for j, z in enumerate((.26, .74, 1.18, 1.60)):
            k.face([(.90, .244, z - .12), (-.90, .244, z - .12), (-.90, .244, z + .14), (.90, .244, z + .14)], Mat(PAINT, ('#8FB9C4', '#A6372B', '#4C7A56', '#D1A33A')[j]))
        return
    k.span(-.95, .95, -.245, -.215, .04, 1.84, wht, bevel=.004); [k.box((x, .0, .92), (.035, .49, 1.84), wht.dark(.86), bevel=.004) for x in (-.94, .94)]; k.span(-.92, .92, -.21, .235, 0, .13, wht.dark(.80), skip='td')
    k.span(-.95, .95, -.04, .245, 1.795, 1.84, Mat(PMETAL, '#A8342A'), bevel=.004); import random; rg = random.Random(12)
    rows = ((.13, (('bottle', .11, .30, ('#8FB9C4', '#B7D3D6')), ('bottle', .105, .29, ('#A8432E', '#33241F')), ('carton', .16, .24, ('#C9A13B', '#9C4A2D')), ('bag', .20, .27, ('#D8CBA8', '#B9A67A')))),
            (.62, (('can', .095, .12, ('#A6372B', '#3D6B48')), ('jar', .10, .135, ('#8C3A22', '#B7802F')), ('can', .095, .16, ('#2F5C86', '#C7A33E')), ('carton', .12, .22, ('#E3D9BE', '#5E88A3')))),
            (1.06, (('carton', .14, .25, ('#4C7A56', '#B24A33')), ('carton', .115, .21, ('#C98E36', '#7A3F6B')), ('jar', .10, .15, ('#C9A25A', '#6B3B22')), ('bag', .17, .24, ('#A33C31', '#D2A443')))),
            (1.48, (('bag', .18, .25, ('#D1A33A', '#B4452F')), ('can', .09, .125, ('#7E4A9A', '#C4572E')), ('carton', .13, .19, ('#EDE4CC', '#3E6E87')), ('bottle', .09, .24, ('#C5A23C', '#7E9A3E')))))
    for z, kinds in rows:
        if z > .2: k.span(-.92, .92, -.21, .23, z - .028, z, wht, bevel=.003); k.face([(.92, .232, z - .034), (-.92, .232, z - .034), (-.92, .246, z + .004), (.92, .246, z + .004)], Mat(PAINT, '#D8B83C'))
        elif k.hi: k.face([(.92, .236, .08), (-.92, .236, .08), (-.92, .240, .125), (.92, .240, .125)], Mat(PAINT, '#D8B83C'))
        if k.hi:
            x = -.90
            for q, (kind, w, h, cs) in enumerate(kinds):
                end = -.90 + (q + 1) * .45; j = 0
                while x + w < end + .01:
                    c = cs[0 if (j // 2) % 2 == 0 else 1]; gap = rg.random() < .07
                    if not gap:
                        pack(k, x + w / 2, .15 - rg.random() * .012, z, w * .95, min(.16, w * 1.2), h, shade(c, .95 + rg.random() * .1), kind, j)
                    x += w + .010; j += 1
                k.span(-.90 + q * .45 + .01, end - .01, -.18, .02, z, z + h * .92, Mat(PAINT, shade(cs[0], .72)), skip='db')
                x = end
        else:
            for q, (kind, w, h, cs) in enumerate(kinds):
                x0 = -.90 + q * .45 + .01; x1 = x0 + .43
                k.span(x0, x1, -.14, .20, z, z + h, Mat(PAINT, cs[0]), skip='db')


@model('Interior_PlumberBench', cat='interior', lods=3, ao=.8)
def bench(k):
    """Fitter's workbench 1.80 x .75, top .89, tools and pipes on it."""
    st = Mat(PMETAL, '#37587A'); red = Mat(PMETAL, '#A93226')
    if k.far:
        k.box((0, 0, .862), (1.80, .75, .055), oak)
        k.box((0, 0, .255), (1.70, .64, .03), P.galv)
        for x in (-.84, .84): [k.span(x - .03, x + .03, y - .03, y + .03, 0, .835, st, skip='td') for y in (-.31, .31)]
        k.box((-.52, -.06, .99), (.50, .25, .20), red)
        k.box((.62, .22, .98), (.20, .20, .18), Mat(PMETAL, '#2F4A66'))
        return
    [k.box((0, y, .862), (1.80, .245, .055), oak.of(c), bevel=.006 if k.hi else 0) for y, c in ((-.25, '#8A6240'), (0, '#946A45'), (.25, '#835B3A'))]
    for x in (-.84, .84):
        for y in (-.31, .31): k.beam((x, y, 0), (x, y, .835), .055, .055, st); k.box((x, y, .006), (.09, .09, .012), st)
        k.beam((x, -.31, .22), (x, .31, .22), .045, .045, st, caps=False)
    for y in (-.31, .31): k.beam((-.84, y, .80), (.84, y, .80), .03, .065, st, caps=False)
    k.box((0, 0, .255), (1.70, .64, .022), P.galv, bevel=.004 if k.hi else 0); n = 12 if k.hi else 5
    for i, y in enumerate((-.23, -.155, -.08, -.005) if k.hi else (-.18, -.04)): k.cyl((-.83 + .03 * i, y, .303), (.80 + .02 * (i % 2), y, .303), .033, .033, n, wht if i % 2 == 0 else Mat(PAINT, '#C77B3A'))
    if k.hi:
        for i in range(4): k.tube([(.45 + (.15 - .012 * i) * math.cos(TAU * j / 14), .12 + (.15 - .012 * i) * math.sin(TAU * j / 14), .280 + i * .020) for j in range(15)], .009, 5, Mat(METAL, '#B0683C'), caps=False)
    z = .89   # toolbox with cantilever lid, vice, wrench, fittings, tray
    k.box((-.52, -.06, z + .085), (.50, .25, .17), red, bevel=.010 if k.hi else 0); k.face([(-.28, .065, z + .17), (-.76, .065, z + .17), (-.76, -.03, z + .245), (-.28, -.03, z + .245)], red); k.face([(-.76, -.185, z + .17), (-.28, -.185, z + .17), (-.28, -.09, z + .245), (-.76, -.09, z + .245)], red); k.span(-.76, -.28, -.09, -.03, z + .235, z + .247, red.dark(.8)); [k.face(([(s * .24 - .52, -.185, z + .17), (s * .24 - .52, .065, z + .17), (s * .24 - .52, -.03, z + .245), (s * .24 - .52, -.09, z + .245)])[::s], red.dark(.9)) for s in (-1, 1)]
    if k.hi: k.tube([(-.64, -.06, z + .245), (-.63, -.06, z + .30), (-.41, -.06, z + .30), (-.40, -.06, z + .245)], .010, 5, P.chrome); [k.box((x, .070, z + .15), (.045, .012, .045), P.chrome, bevel=.004) for x in (-.66, -.38)]
    cast = Mat(PMETAL, '#2F4A66'); k.box((.62, .20, z + .025), (.20, .20, .05), cast, bevel=.012 if k.hi else 0); k.box((.62, .22, z + .095), (.13, .15, .10), cast, bevel=.018 if k.hi else 0); k.box((.62, .20, z + .165), (.17, .055, .055), cast, bevel=.010 if k.hi else 0); k.box((.62, .285, z + .165), (.17, .055, .055), cast, bevel=.010 if k.hi else 0)
    if k.hi: [k.box((.62, y, z + .180), (.16, .010, .040), P.galv) for y in (.230, .252)]; k.cyl((.62, .31, z + .11), (.62, .42, z + .11), .014, .014, 8, P.chrome); k.cyl((.52, .41, z + .11), (.72, .41, z + .11), .007, .007, 6, P.chrome)
    if k.hi:
        with k.at(.20, .15, z + .014, 24): k.box((-.05, 0, 0), (.26, .030, .020), red, bevel=.006); k.box((.105, .010, 0), (.075, .070, .024), steel, bevel=.008); k.box((.135, -.030, 0), (.030, .050, .022), steel, bevel=.006)
        with k.at(.02, -.16, z + .012, -12): k.cyl((-.13, 0, 0), (.02, 0, 0), .013, .013, 8, Mat(PAINT, '#C9862C')); k.cyl((.02, 0, 0), (.16, 0, 0), .005, .005, 6, steel)
    k.span(.26, .56, -.30, -.08, z, z + .045, P.galv, skip='t'); k.face([(.265, -.295, z + .012), (.555, -.295, z + .012), (.555, -.085, z + .012), (.265, -.085, z + .012)], drk)
    if k.hi:
        for i in range(9): x, y = .30 + .055 * (i % 5), -.25 + .10 * (i // 5) + .02 * (i % 2); k.cyl((x - .016, y, z + .032), (x + .016, y + .01, z + .032), .017, .017, 6, brass if i % 3 else Mat(METAL, '#B0683C'))
    k.lathe_at(-.10, .25, z, [(.040, 0), (.042, .006), (.042, .085), (.024, .100), (.024, .120), (0, .122)], n, Mat(PAINT, '#3C6E54'), crease=35); k.lathe_at(-.20, .27, z, [(.034, 0), (.034, .070), (0, .072)], n, Mat(PAINT, '#C9B23C'), crease=35)


# ------------------------------------------------------------------ things the player buys for the home
@model('OW_HomeLuxurySofaSet', cat='interior', ao=.9)
def lux(k):
    """Corner sofa with its chaise on -x, rug and brass coffee table. Sofa -1.40..1.40 by -.95..; rug to y 1.5."""
    v = Mat(FABRIC, '#2B5F63'); nx, ny = (30, 23) if k.hi else (12, 9); W, D = 3.0, 2.34
    for i in range(nx):                                                       # rug: concentric border and lattice, woven in the mesh
        for j in range(ny):
            u, w = (i + .5) / nx * 30, (j + .5) / ny * 23; e = min(u, 30 - u, w, 23 - w); t = abs((u % 6) - 3) + abs((w - 11.5) % 6 - 3); c = '#7C2E27' if e < 1 else '#D9CBAE' if e < 2 else '#2E4457' if e < 3 else '#D9CBAE' if t < 1.2 else '#A34A34' if t < 2.4 else '#8A3029' if t < 4 else '#C08A45'
            x, y = -W / 2 + W * i / nx, -.87 + D * j / ny; k.face([(x, y, .018), (x + W / nx, y, .018), (x + W / nx, y + D / ny, .018), (x, y + D / ny, .018)], Mat(FABRIC, shade(c, .95 + .1 * ((i * 5 + j * 3) % 4) / 4)))
    for a, b in (((-1.5, -.87), (1.5, -.87)), ((1.5, -.87), (1.5, 1.47)), ((1.5, 1.47), (-1.5, 1.47)), ((-1.5, 1.47), (-1.5, -.87))): k.face([(*a, 0), (*b, 0), (*b, .018), (*a, .018)], Mat(FABRIC, '#7C2E27'))
    k.span(-1.36, 1.36, -.92, -.12, .15, .29, wal, bevel=.014, skip='t'); k.span(-1.36, -.50, -.14, .92, .15, .29, wal, bevel=.014, skip='t'); [k.cyl((x * .995, y, .0), (x, y, .16), .012, .020, 8 if k.hi else 5, brass, caps='') for x, y in ((-1.28, -.85), (1.28, -.85), (1.28, -.20), (-1.28, .84), (-.58, .84), (-.50, -.20))]
    soft(k, (0, -.855, .585), (2.76, .17, .62), v, .07, .008, seed=1, skip='d'); soft(k, (1.29, -.50, .47), (.20, .86, .44), v, .085, .012, seed=2, skip='d'); soft(k, (-1.30, .03, .47), (.18, 1.86, .44), v, .080, .010, seed=3, skip='d')
    soft(k, (-.805, .03, .395), (.80, 1.72, .22), v, .065, .026, seed=4); soft(k, (0, -.44, .395), (.78, .78, .22), v, .065, .026, seed=5); soft(k, (.79, -.44, .395), (.78, .78, .22), v, .065, .026, seed=6)
    for i, x in enumerate((-.80, 0, .79)): soft(k, (x, -.665, .70), (.78, .22, .42), v, .095, .040, seed=7 + i, rx=10)
    pillow(k, (1.05, -.50, .67), .42, must, -20, -18, 1); pillow(k, (.55, -.53, .665), .40, cream, -18, 6, 2); pillow(k, (-.56, -.53, .665), .40, cream, -18, -6, 3); pillow(k, (-1.08, -.49, .67), .42, must, -20, 18, 4)
    # coffee table: walnut top on a brass frame, tray, glasses, book
    x0, y0, z = .46, .64, .44; k.box((x0, y0, z - .016), (1.14, .66, .032), wal, bevel=.010); [k.beam((x0 + a * .50, y0 + b * .26, 0), (x0 + a * .50, y0 + b * .26, z - .032), .022, .022, brass) for a in (-1, 1) for b in (-1, 1)]; [k.beam((x0 - .50, y0 + b * .26, .18), (x0 + .50, y0 + b * .26, .18), .018, .018, brass, caps=False) for b in (-1, 1)]; k.box((x0, y0, .19), (1.0, .52, .012), Mat(PAINT, '#9FB2B3'), bevel=.003)
    n = 24 if k.hi else 10; k.lathe_at(x0, y0, z, [(.205, 0), (.228, .014), (.220, .016), (.200, .004), (0, .004)], n, brass, crease=35); caydanlik(k, x0 - .05, y0 + .05, z + .004, .95); [glass_tea(k, x0 + x, y0 + y, z + .004) for x, y in ((.10, -.03), (.03, -.12), (.12, .09))]
    with k.at(x0 + .40, y0 - .10, z, 12): k.box((0, 0, .015), (.17, .24, .03), Mat(PAINT, '#3A5F73'), bevel=.004); k.box((.004, 0, .015), (.168, .232, .022), papers)


@model('OW_HomeMediaAndConsole', cat='interior', ao=.8)
def media(k):
    k.box((0, 0, .335), (2.14, .48, .50), oak_l, bevel=.012); k.span(-1.03, 1.03, -.20, .20, .02, .085, drk, skip='td')
    for i in range(4): x = -.785 + i * .523; m = oak_l.dark(.94) if i in (0, 3) else drk; k.span(x - .25, x + .25, .24, .256, .115, .555, m, bevel=.005, skip='b'); [k.span(x - .245 + j * .035, x - .225 + j * .035, .256, .266, .125, .545, oak_l, skip='b') for j in range(14)] if k.hi and i in (0, 3) else None
    k.box((0, -.05, .597), (.52, .24, .014), drk, bevel=.004); k.beam((0, -.075, .60), (0, -.075, .80), .12, .03, drk); k.box((0, -.05, 1.18), (1.68, .045, .96), drk, bevel=.010); k.box((0, -.085, 1.10), (.80, .04, .50), drk, bevel=.012)
    X, Z0, Z1, y = .822, .722, 1.642, -.026; hor = .42; N = 12 if k.hi else 4                                   # a sunset over the sea is on
    for i in range(N): a, b = i / N, (i + 1) / N; c = mix('#22465E', '#E2905A', min(1, a / hor)) if a < hor else mix('#F0B46A', '#36557E', (a - hor) / (1 - hor)); za, zb = Z0 + (Z1 - Z0) * a, Z0 + (Z1 - Z0) * b; k.face([(X, y, za), (-X, y, za), (-X, y, zb), (X, y, zb)], Mat(EMIT, c))
    if k.hi: zc = Z0 + (Z1 - Z0) * hor; k.face([(-.18 + .085 * math.cos(math.pi * i / 8), y + .001, zc + .085 * math.sin(math.pi * i / 8)) for i in range(9)][::-1], Mat(EMIT, '#FFF0C2')); [k.face([(-.18 + w, y + .001, zc - d - .006), (-.18 - w, y + .001, zc - d - .006), (-.18 - w, y + .001, zc - d), (-.18 + w, y + .001, zc - d)], Mat(EMIT, '#FFD79A')) for d, w in ((.03, .07), (.06, .05), (.10, .08), (.15, .045), (.21, .06))]; k.face([(.80, y + .001, zc), (.18, y + .001, zc), (.40, y + .001, zc + .10), (.58, y + .001, zc + .06), (.80, y + .001, zc + .15)], Mat(EMIT, '#2B3F57'))
    # console with a pad, sound bar, plant, floor speaker, floor lamp
    k.box((-.64, .02, .745), (.10, .26, .30), wht, bevel=.020); k.box((-.64, .02, .745), (.058, .264, .27), drk, bevel=.008); k.box((.02, .13, .615), (.98, .085, .055), drk, bevel=.012); k.blob((-.42, .14, .612), (.075, .045, .024), Mat(PAINT, '#E8E6E0'), 2, 0, 1); [k.blob((-.42 + s * .055, .165, .604), (.024, .04, .02), Mat(PAINT, '#E8E6E0'), 1, 0, 1) for s in (-1, 1)]
    k.lathe_at(.90, .02, .585, [(.055, 0), (.075, .10), (.070, .11), (0, .10)], 12 if k.hi else 6, china); k.blob((.90, .02, .78), (.13, .12, .13), P.leaf, 2 if k.hi else 1, .22, seed=4)
    for x in (-1.22,):
        k.box((x, 0, .54), (.23, .25, 1.05), drk, bevel=.012); k.box((x, 0, .015), (.29, .31, .02), drk)
        for z, r in ((.30, .080), (.52, .080), (.86, .038)):
            with k.at(x, .1255, z, rx=-90): n = 18 if k.hi else 8; k.lathe([(r, 0), (r, .006), (r * .9, .007), (r * .45, -.012), (r * .3, .002), (0, .006)], n, Mat(PAINT, '#3A3E42'), crease=60); k.lathe([(r * 1.10, .0), (r * 1.10, .008), (r, .008)], n, P.galv, crease=30)
    n = 20 if k.hi else 9; k.lathe_at(1.30, 0, 0, [(.165, 0), (.165, .016), (.020, .030)], n, brass, crease=35); k.cyl((1.30, 0, .02), (1.30, 0, 1.62), .013, .011, 8 if k.hi else 5, brass); k.lathe_at(1.30, 0, 1.55, [(.27, 0), (.185, .34)], n, Mat(EMIT, '#F3D7A0'), crease=80); k.lathe_at(1.30, 0, 1.55, [(.185, .34), (0, .33)], n, Mat(EMIT, '#FFEBC0'))


@model('OW_HomeAquariumAndPlant', cat='interior', ao=.8)
def aqua(k):
    """Planted tank on its cabinet and an olive tree in a pot. The two fish (Home_AquaFish) are placed by the game."""
    k.box((-.42, 0, .445), (1.14, .45, .77), wal, bevel=.012); k.span(-.96, .12, -.19, .19, 0, .06, drk, skip='td'); [k.span(x - .272, x + .272, .225, .241, .09, .80, wal.dark(1.18), bevel=.006, skip='b') for x in (-.70, -.14)]; [k.beam((x, .252, .50), (x, .252, .62), .014, .014, brass) for x in (-.46, -.38)]
    x0, x1, y0, y1, z0, z1 = -.955, .115, -.195, .195, .845, 1.395; w = lambda z: Mat(EMIT, mix('#174B5B', '#3F93A2', z))
    N = 5 if k.hi else 1                                                       # back and sides of the water seen from inside, light falling from above
    for i in range(N):
        a, b = z0 + (z1 - .03 - z0) * i / N, z0 + (z1 - .03 - z0) * (i + 1) / N; m = w((i + .5) / N); k.face([(x1, y0, a), (x0, y0, a), (x0, y0, b), (x1, y0, b)], m); k.face([(x0, y1, a), (x0, y0, a), (x0, y0, b), (x0, y1, b)], m.dark(.85)); k.face([(x1, y0, a), (x1, y1, a), (x1, y1, b), (x1, y0, b)], m.dark(.85)); k.face([(x0, y0, a), (x1, y0, a), (x1, y0, b), (x0, y0, b)][::1], drk); k.face([(x0, y0, a), (x0, y1, a), (x0, y1, b), (x0, y0, b)][::1], Mat(EMIT, '#2E7583')); k.face([(x1, y1, a), (x1, y0, a), (x1, y0, b), (x1, y1, b)][::1], Mat(EMIT, '#2E7583'))
    sand = Mat(PAINT, '#C8B58A'); k.face([(x0, y0, z0 + .055), (x1, y0, z0 + .055), (x1, y1, z0 + .035), (x0, y1, z0 + .035)], sand); k.face([(x1, y1, z0), (x0, y1, z0), (x0, y1, z0 + .035), (x1, y1, z0 + .035)], sand.dark(.8)); k.face([(x0, y1, z1 - .035), (x1, y1, z1 - .035), (x1, y0, z1 - .035), (x0, y0, z1 - .035)][::-1], Mat(EMIT, '#BFE6E8'))
    for x, y in ((x0, y1), (x1, y1), (x0, y0), (x1, y0)): k.beam((x, y, z0), (x, y, z1), .014, .014, drk, caps=False)
    k.box((-.42, 0, .838), (1.12, .43, .016), drk, bevel=.004); k.box((-.42, 0, 1.425), (1.12, .43, .06), drk, bevel=.012); k.beam((x0, y1, z1), (x1, y1, z1), .014, .014, drk, caps=False)
    if k.hi:
        for i in range(15):   # plants, stones, driftwood
            x = x0 + .07 + ((i * .618) % 1) * .94; y = -.12 + .13 * (i % 3) / 2; h = .12 + .22 * ((i * .37) % 1); c = Mat(LEAF, ('#4F8A3C', '#6FA046', '#8A4C3A')[i % 3]); base = Vector((x, y, z0 + .045))
            for q in range(3): a = q * 2.1 + i; d = Vector((math.cos(a), math.sin(a) * .5, 0)) * .018; p = [base - d * .3, base + d * .3 + Vector((0, 0, h * .55)) + d, base + Vector((0, 0, h)) + d * 2.2, base + d + Vector((0, 0, h * .5)) - d * .4]; k.face(p, c); k.face(p[::-1], c)
        [k.blob((x, y, z0 + .05), r, P.rock, 1, .2, .75, seed=i) for i, (x, y, r) in enumerate(((-.72, -.03, .065), (-.62, .03, .04), (-.14, -.04, .055), (-.05, .04, .035)))]; k.tube([(-.70, -.05, z0 + .05), (-.55, -.02, z0 + .14), (-.40, .02, z0 + .17), (-.30, -.03, z0 + .28)], [.022, .020, .014, .006], 6, P.bark)
    n = 18 if k.hi else 9; k.lathe_at(.68, 0, 0, [(.155, 0), (.165, .02), (.235, .40), (.255, .40), (.260, .455), (.240, .455), (.232, .42), (0, .42)], n, P.tile, crease=40); k.lathe_at(.68, 0, .42, [(.232, 0), (.10, .012), (0, .014)], n, P.soil)
    k.tube([(.68, 0, .41), (.665, .01, .62), (.70, -.01, .82), (.67, .0, 1.04)], [.030, .024, .022, .015], 7 if k.hi else 4, P.bark); [k.tube([(.69, 0, .84), (.69 + x * .5, y * .5, z - .14), (.69 + x, y, z)], [.014, .011, .005], 5 if k.hi else 3, P.bark) for x, y, z in ((-.16, .08, 1.12), (.17, -.07, 1.08), (.04, .13, 1.22))]
    olive = Mat(LEAF, '#76875A'); [k.blob((x, y, z), r, olive.of(c), 2 if k.hi else 1, .24, .86, seed=i + 3) for i, (x, y, z, r, c) in enumerate(((.66, .02, 1.30, .24, '#76875A'), (.50, .09, 1.20, .16, '#6A7B50'), (.86, -.08, 1.16, .17, '#808F62'), (.76, .08, 1.42, .15, '#84936A')))]


@model('Home_AquaFish', cat='interior', lods=2, ao=0.2, ground=False)
def fish(k):
    """Small aquarium fish, nose at +x, tinted by the caller."""
    n = 10 if k.hi else 6; st = [(.085, .002, .003), (.070, .010, .018), (.040, .017, .034), (.005, .018, .040), (-.030, .012, .030), (-.058, .005, .014)]; c = '#D9A52E'; body = PV(c)
    R = [[Vector((x, w * math.cos(TAU * i / n), h * math.sin(TAU * i / n))) for i in range(n)] for x, w, h in st]
    for q, (A, B) in enumerate(zip(R, R[1:])):
        for i in range(n): j = (i + 1) % n; m = Mat(PAINT, '#F1EADB') if q == 1 else body; k.face([A[i], A[j], B[j], B[i]][::-1], m, None, [Vector((0, p.y * 3, p.z)).normalized() for p in (B[i], B[j], A[j], A[i])])
    def fin(p, col): k.face(p, Mat(PAINT, col)); k.face(p[::-1], Mat(PAINT, col))
    fin([(-.055, 0, .012), (-.055, 0, -.012), (-.098, 0, -.036), (-.086, 0, 0), (-.098, 0, .036)], '#E6BE57'); fin([(.030, 0, .034), (-.030, 0, .028), (-.048, 0, .052), (.0, 0, .058)], '#E6BE57'); fin([(.010, 0, -.036), (-.020, 0, -.052), (-.035, 0, -.026)], '#E6BE57'); [k.blob((.062, s * .0125, .007), .0042, drk, 1, 0) for s in (-1, 1)]


@model('OW_HomeBackyardMangal', cat='interior', ao=1.6)
def mangal(k):
    """Pergola on a deck with a charcoal grill, a table with two benches and a samovar."""
    n = 15 if k.hi else 5
    for i in range(n): y = -2.1 + 4.2 * (i + .5) / n; k.box((0, y, .135), (4.6, 4.2 / n - .016, .05), oak_l.of(('#A98257', '#9C764D', '#B18B60')[i % 3]), bevel=.004)
    k.span(-2.28, 2.28, -2.08, 2.08, 0, .11, wal, skip='td')
    for x in (-2.05, 2.05):
        for y in (-1.85, 1.85):
            k.box((x, y, 1.45), (.15, .15, 2.62), wal, bevel=.012); k.box((x, y, .20), (.20, .20, .08), wal.dark(.8), bevel=.01); sx, sy = -math.copysign(1, x), -math.copysign(1, y); k.beam((x, y, 2.25), (x + sx * .48, y, 2.72), .07, .09, wal, caps=False); k.beam((x, y, 2.25), (x, y + sy * .48, 2.72), .07, .09, wal, caps=False)
    for x in (-2.05, 2.05): k.box((x, 0, 2.77), (.09, 4.5, .16), wal, bevel=.008)
    m = 13 if k.hi else 5; [k.box((-2.35 + 4.7 * i / (m - 1), 0, 2.90), (.055, 4.6, .12), oak, bevel=.006) for i in range(m)]; [k.box((0, -2.1 + 4.2 * i / 8, 2.975), (4.9, .045, .035), oak_l) for i in range(9)] if k.hi else None
    for i in range(6 if k.hi else 3): t = i / 5; k.blob((-2.05 + t * 1.5, 1.85 - .15 * (i % 2), 2.93 + .05 * (i % 2)), (.34, .26, .13), P.leaf if i % 2 else P.leaf_d, 1, .25, seed=i)
    k.tube([(-2.16, 1.93, .16), (-2.20, 1.90, 1.0), (-2.10, 1.98, 1.9), (-2.05, 1.86, 2.9)], .022, 5 if k.hi else 3, P.bark)
    # grill: sheet-metal trough, coals, grate with skewers, tool rail, side board
    g = Mat(PMETAL, '#2A2D30'); x0, x1, y0, y1, a, b = -1.67, -.63, .17, .73, .78, .985
    [k.beam((x, y, .16), (x + (.05 if x < -1.2 else -.05), y + (.03 if y < .4 else -.03), .80), .035, .035, g) for x in (-1.63, -.67) for y in (.21, .69)]; k.box((-1.15, .45, .36), (.90, .44, .018), g); k.box((-1.15, .45, .79), (1.0, .54, .03), g, bevel=.006)
    for s, L, c in (('f', x1 - x0, y1), ('b', x1 - x0, y0)): k.box((-1.15, c, (a + b) / 2), (L, .022, b - a), g, bevel=.004)
    for x in (x0, x1): k.box((x, .45, (a + b) / 2), (.022, y1 - y0, b - a), g, bevel=.004)
    k.face([(x0, y0, .895), (x1, y0, .895), (x1, y1, .895), (x0, y1, .895)], Mat(EMIT, '#6A1F0E')); import random; rg = random.Random(3)
    for i in range(34 if k.hi else 8): x, y = rg.uniform(x0 + .05, x1 - .05), rg.uniform(y0 + .05, y1 - .05); hot = i % 3; k.blob((x, y, .905), rg.uniform(.022, .038), Mat(EMIT, ('#F2682A', '#C23A14', '#F79A3C')[i % 3]) if hot else Mat(SOIL, '#5B5652'), 1, .0 if hot else .2, .8, seed=i)
    [k.beam((x0 + .03 + i * .046, y0, 1.0), (x0 + .03 + i * .046, y1, 1.0), .006, .006, steel, caps=False) for i in range(22 if k.hi else 0)]; [k.beam((x0, y, 1.0), (x1, y, 1.0), .010, .008, steel, caps=False) for y in (y0 + .02, y1 - .02)]
    for i in range(5 if k.hi else 3):   # şiş: skewers with meat, pepper and tomato
        x = -1.52 + i * .13; k.beam((x, .10, 1.018), (x, .86, 1.018), .007, .003, steel); [k.box((x, .27 + j * .062, 1.02), (.040, .052, .030), Mat(PAINT, ('#7A3A22', '#8B4527', '#4F7A34', '#7A3A22', '#A8341F', '#8B4527', '#7A3A22')[j]), bevel=.008) for j in range(7)]
    k.box((-.98, .45, 1.012), (.30, .40, .006), g); [k.blob((-1.06 + .16 * (i % 2), .36 + .17 * (i // 2), 1.03), (.055, .075, .020), Mat(PAINT, '#A9552C'), 1, .0, 1) for i in range(4)]
    k.beam((x0 - .02, .82, .93), (x1 + .02, .82, .93), .016, .016, steel); [k.beam((x, .82, .92), (x, .84, .58), .012, .006, steel) for x in (-1.5, -1.38, -1.26)] if k.hi else None; k.box((-.44, .45, .94), (.34, .50, .028), oak_l, bevel=.006); k.lathe_at(-.42, .42, .954, [(.075, 0), (.115, .012), (.118, .016), (0, .008)], 14 if k.hi else 7, china, crease=35); [k.blob((-.45 + .05 * i, .42 + .03 * (i % 2), .978), .028, Mat(PAINT, ('#B3341F', '#4E7D33', '#D8D2BE')[i % 3]), 1, 0, .9) for i in range(3)]
    # table with benches
    for i in range(5): k.box((.78, -.42 + i * .21, .785), (1.56, .196, .038), oak_l.of(('#A98257', '#B18B60')[i % 2]), bevel=.006)
    for x in (.22, 1.34): k.beam((x, -.95, .16), (x, -.22, .77), .055, .085, wal, caps=False); k.beam((x, .95, .16), (x, .22, .77), .055, .085, wal, caps=False); k.box((x, 0, .44), (.05, 1.86, .085), wal, bevel=.006); k.box((x, 0, .735), (.05, .96, .07), wal, bevel=.006)
    for s in (-1, 1): [k.box((.78, s * (.72 + .20 * j), .50), (1.56, .185, .038), oak_l.of('#A27B51'), bevel=.006) for j in (0, 1)]
    z = .804; N = 18 if k.hi else 9; br = Mat(METAL, '#C08F42'); k.lathe_at(1.12, .12, z, [(.105, 0), (.110, .014), (.060, .030), (.055, .055), (.085, .085), (.125, .150), (.132, .230), (.120, .290), (.080, .320), (.084, .330), (.050, .340), (.050, .385), (.072, .392), (.072, .402), (0, .404)], N, br, crease=55); k.tube([(1.12, .245, z + .13), (1.12, .30, z + .13), (1.12, .305, z + .10)], .009, 5 if k.hi else 3, br); k.beam((1.10, .285, z + .155), (1.14, .285, z + .155), .010, .008, wal); [k.tube([(1.12 + s * .128, .12, z + .26), (1.12 + s * .175, .12, z + .27), (1.12 + s * .175, .12, z + .19), (1.12 + s * .130, .12, z + .19)], .008, 5 if k.hi else 3, wal, caps=False) for s in (-1, 1)]
    k.lathe_at(1.12, .12, z + .404, [(.050, 0), (.072, .030), (.068, .062), (.036, .084), (.026, .088), (0, .104)], N, china, crease=60); k.tube([(1.185, .12, z + .43), (1.215, .12, z + .455), (1.228, .12, z + .478)], [.010, .008, .006], 5 if k.hi else 3, china)
    [glass_tea(k, x, y, z) for x, y in ((.92, -.28), (.62, -.30), (.58, .30), (.98, .36))]; k.lathe_at(.50, .0, z, [(.10, 0), (.150, .040), (.156, .044), (.110, .012), (0, .010)], N, china, crease=45); [k.blob((.50 + .06 * math.cos(i * 1.3), .06 * math.sin(i * 1.3), z + .045), .036, Mat(PAINT, ('#B3341F', '#5C8A3C', '#C9C4A6')[i % 3]), 1, 0, .85) for i in range(5)]
    with k.at(.72, .02, z, 20): k.box((0, 0, .010), (.30, .19, .020), oak, bevel=.005); k.box((-.02, 0, .045), (.22, .10, .055), Mat(PAINT, '#B9803F'), bevel=.022)


# ------------------------------------------------------------------ architectural interior fixtures & tea chair
@model('Interior_CeilingLamp', cat='interior', lods=3, ao=0.4, ground=False)
def ceiling_lamp(k):
    """Brushed-brass & warm opal-glass semi-flush ceiling pendant; pivot at z=0 against ceiling."""
    gl = Mat(EMIT, '#FFE8BA')
    if k.far:
        k.lathe_at(0, 0, -.06, [(.04, 0), (.20, -.12), (0, -.24)], 5, gl)
        return
    n = 16 if k.hi else 8
    k.lathe_at(0, 0, 0, [(0, 0), (.11, 0), (.11, -.028), (.035, -.036), (.022, -.12)], n, brass, crease=40)
    k.lathe_at(0, 0, -.11, [(.04, 0), (.19, -.055), (.21, -.115), (.15, -.185), (.06, -.215), (0, -.22)], n, gl)
    if k.hi: k.lathe_at(0, 0, -.33, [(.045, 0), (.022, -.018), (0, -.022)], 8, brass)


@model('Interior_WindowCurtain', cat='interior', lods=3, ao=0.5)
def window_curtain(k):
    """1.85 m window curtain assembly: brushed brass rod, sheer white tulle (tül), and pleated linen side drapes."""
    rod_z = 2.28; sheer = Mat(FABRIC, '#F4F1E8'); drape = Mat(FABRIC, '#C8B89E', 2)
    if k.far:
        k.face([(-.58, .04, .18), (.58, .04, .18), (.58, .04, rod_z - .02), (-.58, .04, rod_z - .02)], sheer)
        for sx in (-1, 1):
            xa, xb = (sx * .52, sx * .90) if sx > 0 else (sx * .90, sx * .52)
            k.face([(xa, .07, .03), (xb, .07, .03), (xb, .07, rod_z + .01), (xa, .07, rod_z + .01)], drape)
        return
    k.cyl((-.98, .055, rod_z), (.98, .055, rod_z), .012, .012, 8 if k.hi else 5, brass)
    if k.hi: [k.blob((sx * 1.0, .055, rod_z), .024, brass, 1, 0) for sx in (-1, 1)]
    [k.beam((sx * .72, 0, rod_z), (sx * .72, .06, rod_z), .014, .014, brass) for sx in (-1, 1)]
    # Sheer inner tulle panel with subtle vertical folds
    nf = 14 if k.hi else 4
    for i in range(nf):
        x0, x1 = -.58 + 1.16 * i / nf, -.58 + 1.16 * (i + 1) / nf
        y0, y1 = .035 + .012 * math.sin(i * 1.9), .035 + .012 * math.sin((i + 1) * 1.9)
        q = [(x0, y0, .18), (x1, y1, .18), (x1, y1, rod_z - .02), (x0, y0, rod_z - .02)]
        k.face(q, sheer); k.face(q[::-1], sheer.dark(.92))
    # Pleated side drapes left and right
    pf = 7 if k.hi else 3
    for sx in (-1, 1):
        for i in range(pf):
            u0, u1 = i / pf, (i + 1) / pf
            x0 = sx * (.52 + .38 * u0); x1 = sx * (.52 + .38 * u1)
            xa, xb = (x0, x1) if sx > 0 else (x1, x0)
            ya = .065 + .022 * math.sin(i * 2.4); yb = .065 + .022 * math.sin((i + 1) * 2.4)
            q = [(xa, ya, .03), (xb, yb, .03), (xb, yb, rod_z + .01), (xa, ya, rod_z + .01)]
            k.face(q, drape); k.face(q[::-1], drape.dark(.86))


@model('Interior_WallSwitchSet', cat='interior', lods=2, ao=0.3, ground=False)
def wall_switch_set(k):
    """Flush European twin light switch at z=1.12 m and grounded twin electrical outlet at z=0.32 m against wall y=0."""
    pl = Mat(PAINT, '#F3F1EC'); fr = Mat(PAINT, '#DCD8CE')
    if not k.hi:
        k.box((0, .006, 1.12), (.086, .012, .086), fr)
        k.box((0, .007, .32), (.148, .014, .084), fr)
        return
    # Double rocker light switch at standing hand height 1.12 m
    k.box((0, .006, 1.12), (.086, .012, .086), fr, bevel=.004)
    for sx in (-.018, .018):
        with k.at(sx, .013, 1.12, rx=5): k.box((0, 0, 0), (.028, .008, .054), pl, bevel=.002)
    # Twin Schuko wall socket near baseboard at 0.32 m
    k.box((0, .007, .32), (.148, .014, .084), fr, bevel=.004)
    for sx in (-.036, .036):
        with k.at(sx, .014, .32, rx=-90): k.lathe([(.021, 0), (.021, -.005), (0, -.005)], 10, pl.dark(.88))
        [k.cyl((sx + px, .010, .32), (sx + px, .016, .32), .0025, .0025, 5, drk) for px in (-.009, .009)]


@model('Interior_AcousticPiano', cat='interior', ao=0.9)
def acoustic_piano(k):
    """Polished mahogany upright acoustic piano (1.48 x 0.60 x 1.18 m) with 88 keys, brass pedals, sheet music & cushioned bench."""
    mah = Mat(WOOD, '#4A2419'); mah_l = Mat(WOOD, '#633224'); iv = Mat(PAINT, '#F6F3EA'); eb = Mat(PAINT, '#1C1E22')
    # Main upright soundboard cabinet & plinth
    k.span(-.74, .74, -.28, .08, 0, 1.18, mah, bevel=.016, skip='d')
    k.span(-.76, .76, -.30, .10, 1.16, 1.21, mah_l, bevel=.012)
    k.span(-.75, .75, -.29, .14, 0, .08, mah.dark(.82), bevel=.008, skip='d')
    # Cheek blocks, keybed & 88 sculpted white/black keys
    k.span(-.72, .72, .06, .31, .68, .75, mah, bevel=.010)
    for sx in (-1, 1):
        k.span(*sorted((sx * .67, sx * .73)), .06, .31, .75, .86, mah_l, bevel=.008)
        k.beam((sx * .69, .26, .08), (sx * .69, .26, .68), .055, .055, mah)
    if k.hi:
        nw = 26
        for i in range(nw):
            x = -.64 + 1.28 * (i + .5) / nw
            k.box((x, .20, .758), (1.28 / nw - .003, .16, .018), iv, bevel=.002)
            if (i % 7) not in (2, 6) and i < nw - 1:
                k.box((x + .64 / nw, .16, .772), (.024, .095, .018), eb, bevel=.002)
    else:
        k.box((0, .20, .758), (1.28, .16, .018), iv); k.box((0, .16, .772), (1.22, .09, .016), eb)
    # Recessed front panel mouldings, music stand & open score, 3 brass pedals
    for z0, z1 in ((.14, .62), (.84, 1.10)):
        k.span(-.62, .62, .08, .098, z0, z1, mah_l, bevel=.006, skip='b')
    with k.at(0, .105, .92, rx=-12):
        k.box((0, 0, 0), (.52, .016, .22), mah_l, bevel=.004)
        for sx in (-.12, .12): k.box((sx, .012, .01), (.21, .008, .24), papers, bevel=.002)
    for px in (-.09, 0, .09): k.beam((px, .06, .05), (px, .15, .04), .022, .014, brass)
    # Matching cushioned piano bench at y = +0.58
    with k.at(0, .58, 0):
        k.span(-.38, .38, -.17, .17, .39, .45, mah, skip='t')
        soft(k, (0, 0, .475), (.78, .36, .065), Mat(FABRIC, '#2C2320'), .025, .010, seed=6)
        [leg(k, sx * .34, sy * .13, .40, mah, .022) for sx in (-1, 1) for sy in (-1, 1)]


@model('Interior_ArtEasel', cat='interior', ao=0.6)
def art_easel(k):
    """Beechwood A-frame artist studio easel with stretched Bosphorus sunset canvas, palette & brushes."""
    bch = Mat(WOOD, '#C49A64'); bch_d = Mat(WOOD, '#9E7646')
    for sx in (-1, 1): k.beam((sx * .31, .16, 0), (sx * .07, -.04, 1.66), .036, .036, bch)
    k.beam((0, -.42, 0), (0, -.05, 1.56), .036, .036, bch_d)
    k.beam((0, .10, .38), (0, -.03, 1.74), .042, .032, bch_d)
    k.box((0, .08, .66), (.68, .085, .038), bch, bevel=.005)
    k.box((0, -.02, 1.44), (.16, .065, .036), bch_d, bevel=.004)
    # Stretched linen canvas tilted with the easel mast
    with k.at(0, .055, 1.05, rx=-8):
        k.box((0, 0, 0), (.62, .028, .76), linen, bevel=.004)
        for i, (z0, z1, col) in enumerate(((-.35, -.08, '#264E68'), (-.08, .08, '#E69A58'), (.08, .35, '#5C82A6'))):
            k.face([(.29, .016, z0), (-.29, .016, z0), (-.29, .016, z1), (.29, .016, z1)], Mat(PAINT, col))
    if k.hi:
        k.lathe_at(.22, .10, .68, [(.028, 0), (.032, .07), (0, .07)], 8, china)
        [k.beam((.22, .10, .74), (.22 + dx, .11, .87), .005, .005, wal) for dx in (-.018, 0, .016)]


@model('Prop_TeaChair', cat='street', lods=3, ao=0.6)
def tea_chair(k):
    """Turkish tea-garden bentwood & wrought-iron chair; seat top at 0.47 m matching seated tea guests."""
    ir = Mat(PMETAL, '#242C30')
    if k.far:
        k.box((0, 0, .45), (.44, .38, .05), oak_l); k.box((0, -.21, .76), (.40, .04, .28), oak)
        [k.span(sx * .19 - .02, sx * .19 + .02, sy * .18 - .02, sy * .18 + .02, 0, .43, ir, skip='td') for sx in (-1, 1) for sy in (-1, 1)]
        return
    for sx in (-1, 1):
        k.cyl((sx * .195, .185, 0), (sx * .185, .175, .44), .016, .018, 8 if k.hi else 5, ir)
        k.tube([(sx * .195, -.20, 0), (sx * .188, -.185, .44), (sx * .192, -.215, .88)], .017, 7 if k.hi else 4, ir)
    k.tube([(-.192, -.215, .88), (0, -.23, .92), (.192, -.215, .88)], .016, 6 if k.hi else 4, ir)
    k.span(-.21, .21, -.19, .19, .41, .44, ir, skip='t')
    # Warm slatted oak seat (top = 0.47 m) + curved backrest slats
    ns = 4 if k.hi else 1
    for i in range(ns):
        y0 = -.185 + .37 * (i + .5) / ns
        k.box((0, y0, .455), (.45, .37 / ns - .012, .030), oak_l, bevel=.005)
    for zc, h in ((.63, .085), (.79, .125)):
        pts = [(-.19, -.195), (-.09, -.218), (.09, -.218), (.19, -.195)]
        [k.beam((*a, zc), (*b, zc), .018, h, oak, caps=False) for a, b in zip(pts, pts[1:])]
