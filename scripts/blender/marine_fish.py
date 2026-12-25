"""Seventeen more fish for generate_marine_life.py: one skin each, ray fins with their rays, vertex colour.
Same convention: length about 1, snout at +y, z up; uv.x is the share of the swim wave."""
import math, bisect
from mathutils import Vector, noise


def species(G):
    add, pipe, ell, curve, loft, smooth, mix = (G[k] for k in ('add', 'pipe', 'ell', 'curve', 'loft', 'smooth', 'mix'))
    al = lambda p: .5 - p.y
    nz = lambda p, f, o=0.: noise.noise(Vector((p.x * f + o, p.y * f, p.z * f)))
    sin, cos, pi = math.sin, math.cos, math.pi

    class Body:
        """Loft through (y, top, bottom, half width); knows where its skin is."""
        def __init__(s, prof, rings=58, sides=24, e=.92, z=0.):
            q = curve([(a, b, c) for a, b, c, _ in prof], rings); w = curve([(a, d, 0) for a, _, _, d in prof], rings)
            s.y = [v.x for v in q]; s.t = [max(.0015, v.y) for v in q]; s.b = [max(.0015, v.z) for v in q]; s.w = [max(.0015, v.y) for v in w]; s.n, s.e, s.z = sides, e, z; s.neg = [-v for v in s.y]

        def at(s, y):
            i = max(1, min(len(s.y) - 1, bisect.bisect(s.neg, -y))); k = max(0, min(1, (s.y[i - 1] - y) / max(1e-6, s.y[i - 1] - s.y[i]))); f = lambda a: a[i - 1] + (a[i] - a[i - 1]) * k
            return f(s.t), f(s.b), f(s.w)

        def skin(s, side, y, h, out=1.):
            t, b, w = s.at(y); return Vector((side * w * out * max(0, 1 - h * h) ** (s.e / 2), y, s.z + (t if h > 0 else b) * h * out))

        def make(s, bm):
            loft(bm, [[(w * math.copysign(abs(sin(a)) ** s.e, sin(a)), y, s.z + (t if cos(a) > 0 else b) * cos(a)) for a in [2 * pi * j / s.n for j in range(s.n)]] for y, t, b, w in zip(s.y, s.t, s.b, s.w)])

        def paint(s, bm, L, tone, sway=al):
            """tone(p, u, h, side): u 0 at the snout, h -1 belly .. 1 back."""
            def c(p, n):
                t, b, w = s.at(p.y); z = p.z - s.z; h = max(-1, min(1, z / (t if z > 0 else b))); return tone(p, .5 - p.y, h)
            return add(bm, L, lambda: s.make(bm), c, sway)

    def sheet(bm, L, root, tip, tone, rows=4, sway=al, bow=None, notch=0., rays=None):
        """Fin skin between two edges; every other line is a ray. tone(s, t, ray) with t 0 at the body and 1 at the edge."""
        n = len(root); R = [Vector(p) for p in root]; T = [Vector(p) for p in tip]; g = []
        for i in range(n):
            s = i / (n - 1); ray = i % 2 == 0; row = []
            for j in range(rows + 1):
                t = j / rows; k = t * (1 if ray else 1 - notch); p = R[i].lerp(T[i], k)
                if bow: p = p + Vector(bow(s, t))
                v = bm.verts.new(p); c = tone(s, t, ray); v[L[0]] = (*[max(.003, x) for x in c], 1); v[L[1]] = sway(v.co); row.append(v)
            g.append(row)
        for a, b in zip(g, g[1:]):
            for j in range(rows): bm.faces.new((a[j], b[j], b[j + 1], a[j + 1]))

    def rays(a, b, d=.80): return lambda s, t, r: tuple(v * (1 if r else d) for v in mix(a, b, smooth(.1, 1, t)))

    def dorsal(bm, L, B, y0, y1, high, lean, tone, n=20, notch=.0, under=False, rows=4):
        """Fin along the back (or below); high(s) is its height, lean how far the tips lie behind."""
        sg = -1 if under else 1; root, tip = [], []
        for i in range(2 * n + 1):
            s = i / (2 * n); y = y0 + (y1 - y0) * s; t, b, _ = B.at(y); z = B.z + sg * (b if under else t) * .93; h = max(.004, high(s)); root.append((0, y, z)); tip.append((0, y - lean * h, z + sg * h))
        sheet(bm, L, root, tip, tone, rows, notch=notch)

    def tail(bm, L, B, y, size, fork, tone, n=11, long=0., spread=1., point=1.):
        """fork 0 round, 1 deeply forked; long stretches the lobes."""
        t, b, _ = B.at(y); root, tip = [], []
        for i in range(2 * n + 1):
            s = i / n - 1; k = abs(s); root.append((0, y + .012 * (1 - k), B.z + (t if s > 0 else b) * s * .95))
            l = size * (1 - fork * (1 - k ** 1.4)) if fork > 0 else size * (1 - .24 * k ** 2.4); tip.append((0, y - l - long * k ** 3, B.z + s * size * .82 * spread * (1 if fork > 0 else .9 + .1 * k) * point))
        sheet(bm, L, root, tip, tone, 5, notch=.03)

    def pair(bm, L, at, length, width, down, back, tone, n=7, out=.6, round_=.5, sway=al, notch=0., rows=4):
        """Pectoral or pelvic pair: a fan from a short root."""
        for s in (-1, 1):
            root, tip = [], []; a = Vector((s * at[0], at[1], at[2])); d = Vector((s * out, -back, -down)).normalized(); o = Vector((s * .1, .35, -.9)); o = (o - d * o.dot(d)).normalized()
            for i in range(2 * n + 1):
                k = i / n - 1; root.append(a + o * k * width * .28); tip.append(a + d * length * (1 - round_ * k * k) + o * k * width)
            sheet(bm, L, root, tip, tone, rows, sway, notch=notch)

    def eyes(bm, L, B, y, h, r, iris, pupil=(.006, .007, .010), sway=al, out=1.):
        for s in (-1, 1):
            c = B.skin(s, y, h, out); add(bm, L, lambda: ell(bm, c - Vector((s * r * .35, 0, 0)), (r * .75, r, r), 14, 8), lambda p, n: iris, sway)
            add(bm, L, lambda: ell(bm, c + Vector((s * r * .12, 0, 0)), (r * .40, r * .62, r * .62), 14, 9), lambda p, n: pupil, sway)
            add(bm, L, lambda: ell(bm, c + Vector((s * r * .50, r * .20, r * .26)), (r * .07, r * .15, r * .15), 6, 4), lambda p, n: (.85, .85, .85), sway)

    def line(bm, L, B, pts, r, rgb, sway=al, out=1.004):
        """Thin dark line on both flanks: mouth and gill cover. pts are (y, h)."""
        for s in (-1, 1):
            P = [B.skin(s, y, h, out) for y, h in pts]; add(bm, L, lambda: pipe(bm, P, lambda t: r * sin(pi * min(1, .12 + t * .8)) + .0002, 5), lambda p, n: rgb, sway)

    def gill(bm, L, B, y, rgb, r=.0024, span=.62, bow=.035): line(bm, L, B, [(y + bow * (1 - cos(pi * (i / 8 - .5))) - bow * .2, span - i / 8 * span * 1.9) for i in range(9)], r, rgb)

    def grain(c, p, u, k=.10): f = nz(p, 34) * k * 2 + (k * .7 if (int(u * 62) + int((p.z + 1) * 62)) & 1 else -k * .7); return tuple(v * (1 + f) for v in c)

    # ------------------------------------------------------------------ catchable
    def garfish(bm, L):
        B = Body([(.235, .014, .013, .009), (.215, .021, .020, .014), (.17, .026, .026, .018), (.08, .029, .031, .021), (-.05, .030, .033, .022), (-.2, .027, .030, .019), (-.31, .020, .022, .013), (-.385, .012, .012, .007), (-.41, .011, .011, .005)], 60, 20)
        back, blue, silver = (.030, .125, .120), (.10, .30, .34), (.66, .70, .70)
        B.paint(bm, L, lambda p, u, h: grain(mix(mix(silver, blue, smooth(-.05, .30, h)), back, smooth(.30, .55, h)), p, u, .06))
        bill = lambda p, n: mix((.35, .45, .42), back, smooth(-.4, .6, n.z))
        add(bm, L, lambda: pipe(bm, [(0, .20, .006), (0, .30, .004), (0, .40, .004), (0, .475, .006)], lambda t: .013 * (1 - t) ** 1.5 + .0022, 10, .7), bill, al); add(bm, L, lambda: pipe(bm, [(0, .20, -.007), (0, .30, -.0045), (0, .42, -.002), (0, .50, .002)], lambda t: .012 * (1 - t) ** 1.5 + .0020, 10, .7), lambda p, n: (.45, .52, .48), al)
        f = rays((.10, .22, .20), (.30, .42, .38)); hi = lambda s: .052 * (1 - s) ** 1.2 * smooth(-.08, .10, s) + .009
        dorsal(bm, L, B, -.21, -.37, hi, .55, f, 12); dorsal(bm, L, B, -.19, -.365, hi, .55, f, 12, under=True); tail(bm, L, B, -.405, .095, .62, f)
        pair(bm, L, (.017, .175, -.002), .055, .014, .15, 1., f, 5, .35); pair(bm, L, (.008, -.07, -.028), .035, .012, .7, .8, f, 4, .3)
        eyes(bm, L, B, .196, .25, .0125, (.72, .74, .60)); gill(bm, L, B, .155, (.10, .20, .20), .0014, .7, .018)

    def bream_red(bm, L):
        B = Body([(.5, .006, .006, .005), (.485, .028, .022, .018), (.45, .066, .042, .034), (.39, .116, .070, .052), (.30, .158, .100, .064), (.19, .172, .118, .068), (.06, .156, .118, .062), (-.08, .118, .096, .048), (-.20, .074, .062, .030), (-.29, .042, .038, .017), (-.345, .036, .034, .011)], 62, 32, .9)
        red, rose, silver = (.52, .085, .070), (.78, .30, .24), (.88, .70, .64)
        def tone(p, u, h):
            c = mix(mix(silver, rose, smooth(-.7, .05, h)), red, smooth(.1, .8, h)); q = noise.voronoi(Vector((0, p.y * 30, p.z * 30)))[0][0]
            if h > .05 and u > .2: c = mix((.14, .36, .78), c, smooth(.10, .22, q))
            return grain(mix(c, red, .35 * smooth(.17, .08, u)), p, u, .08)
        B.paint(bm, L, tone); f = rays((.74, .22, .17), (.90, .40, .28))
        dorsal(bm, L, B, .20, -.24, lambda s: .072 * smooth(0, .12, s) * (1 - .35 * s) * (1 if s < .55 else .92), .45, f, 21, .16); dorsal(bm, L, B, -.07, -.235, lambda s: .055 * smooth(-.1, .2, s) * (1 - .45 * s), .5, f, 9, .1, True)
        tail(bm, L, B, -.34, .165, .52, rays((.66, .16, .13), (.80, .26, .20))); pair(bm, L, (.060, .215, -.035), .19, .032, .35, 1., f, 7, .30, .3); pair(bm, L, (.022, .16, -.112), .085, .030, .8, .7, f, 5, .2)
        eyes(bm, L, B, .375, .42, .0265, (.80, .62, .34)); gill(bm, L, B, .245, (.36, .06, .06), .0030, .60, .045); line(bm, L, B, [(.492 - .012 * i, -.10 - .10 * i) for i in range(6)], .0028, (.25, .04, .04))

    def barracuda(bm, L):
        B = Body([(.50, .005, .010, .006), (.47, .013, .020, .013), (.42, .023, .030, .019), (.34, .036, .040, .027), (.24, .049, .049, .035), (.10, .056, .056, .040), (-.05, .055, .055, .039), (-.18, .046, .046, .031), (-.28, .034, .034, .021), (-.355, .026, .026, .012), (-.385, .027, .027, .008)], 66, 22)
        back, silver, white = (.045, .080, .085), (.46, .54, .56), (.80, .83, .82)
        def tone(p, u, h):
            c = mix(mix(white, silver, smooth(-.6, .1, h)), back, smooth(.25, .75, h)); bar = smooth(.25, .8, sin(p.y * 74 + 3.4 * abs(h - .25)))
            return grain(mix(c, back, .62 * bar * smooth(-.25, .1, h) * smooth(.16, .24, u) * smooth(.88, .80, u)), p, u, .07)
        B.paint(bm, L, tone); f = rays((.09, .12, .12), (.17, .20, .19))
        dorsal(bm, L, B, .085, -.02, lambda s: .066 * smooth(-.05, .15, s) * (1 - .8 * s), .7, f, 6, .22); dorsal(bm, L, B, -.165, -.265, lambda s: .070 * smooth(-.15, .15, s) * (1 - .75 * s), .75, f, 8); dorsal(bm, L, B, -.175, -.27, lambda s: .066 * smooth(-.15, .15, s) * (1 - .75 * s), .75, f, 8, under=True)
        tail(bm, L, B, -.38, .125, .62, rays((.07, .10, .10), (.10, .12, .12)), spread=1.05); pair(bm, L, (.034, .205, -.012), .078, .020, .30, 1., f, 5, .35); pair(bm, L, (.015, .09, -.053), .055, .018, .8, .8, f, 4, .25)
        eyes(bm, L, B, .335, .42, .0165, (.72, .66, .40)); gill(bm, L, B, .235, (.10, .14, .14), .0022, .7, .035); line(bm, L, B, [(.498 - .016 * i, .04 - .045 * i) for i in range(8)], .0030, (.03, .035, .035))
        for s in (-1, 1):
            for i in range(6): q = B.skin(s, .487 - .018 * i, .03 - .05 * i); add(bm, L, lambda: pipe(bm, [q + Vector((0, 0, .004)), q + Vector((s * .001, .001, -.006))], lambda t: .0022 * (1 - t) + .0003, 4), lambda p, n: (.88, .88, .82), al)

    def mahi(bm, L):
        B = Body([(.5, .030, .012, .010), (.49, .066, .030, .021), (.465, .098, .046, .030), (.42, .124, .060, .038), (.34, .132, .076, .043), (.22, .118, .084, .043), (.06, .096, .078, .038), (-.10, .073, .062, .030), (-.24, .048, .042, .020), (-.33, .027, .025, .012), (-.375, .021, .020, .008)], 66, 24, .88)
        teal, green, gold, blue = (.015, .16, .24), (.12, .42, .20), (.90, .66, .08), (.03, .20, .62)
        def tone(p, u, h):
            c = mix(mix(gold, green, smooth(-.15, .40, h + nz(p, 9) * .25)), teal, smooth(.45, .85, h)); q = noise.voronoi(Vector((0, p.y * 27, p.z * 27)))[0][0]
            return grain(mix(blue, c, smooth(.13, .24, q)) if h < .75 else c, p, u, .07)
        B.paint(bm, L, tone); f = rays((.03, .22, .48), (.04, .34, .66), .72)
        dorsal(bm, L, B, .42, -.315, lambda s: .100 * smooth(-.04, .14, s) * (1 - .55 * s) + .006, .55, f, 30, .05); dorsal(bm, L, B, .02, -.32, lambda s: .046 * smooth(-.1, .1, s) * (1 - .5 * s) + .005, .6, rays((.60, .52, .12), (.40, .55, .30)), 16, .05, True)
        tail(bm, L, B, -.37, .13, .80, rays((.55, .52, .10), (.75, .62, .10)), spread=1.35, long=.03); pair(bm, L, (.040, .275, -.020), .120, .026, .25, 1., rays((.55, .55, .20), (.20, .45, .50)), 6, .40, .4); pair(bm, L, (.014, .24, -.080), .090, .020, .75, .8, f, 5, .2)
        eyes(bm, L, B, .415, .12, .0145, (.86, .72, .28)); gill(bm, L, B, .30, (.05, .22, .18), .0026, .62, .045); line(bm, L, B, [(.497 - .014 * i, -.18 - .06 * i) for i in range(6)], .0028, (.05, .12, .08))

    def disc(edge, thick, zc, rings=11, sides=52):
        """Flat body: edge(a) gives the rim point, thick(q) the height above and below."""
        def make(bm):
            for top in (1, -1):
                g = []
                for i in range(rings + 1):
                    q = i / rings; row = []
                    for j in range(sides):
                        a = 2 * pi * j / sides; e = edge(a); row.append(bm.verts.new((e[0] * q, e[1] * q + zc[0] * (1 - q), zc[1] + (thick(q, a) if top > 0 else -thick(q, a) * .45))))
                        if i == 0: row = row * sides; break
                    g.append(row)
                for i in range(rings):
                    for j in range(sides):
                        f = [g[i][j], g[i + 1][j], g[i + 1][(j + 1) % sides], g[i][(j + 1) % sides]]; f = f[:3] if i == 0 else f; bm.faces.new(f if top > 0 else f[::-1])
            G['bmesh'].ops.remove_doubles(bm, verts=bm.verts, dist=.0004)
        return make

    def turbot(bm, L):
        """Lies on its side: both eyes on top, a fringe of fins all round."""
        edge = lambda a: (.285 * math.copysign(abs(cos(a)) ** 1.10, cos(a)), .06 + (.36 if sin(a) > 0 else .34) * math.copysign(abs(sin(a)) ** 1.10, sin(a)))
        sand, dark, pale = (.30, .20, .10), (.075, .050, .028), (.62, .50, .32); flat = lambda p: .20 + .8 * max(0, .5 - p.y) * .8
        def tone(p, n):
            if n.z < -.1 and p.z < .024: return (.80, .76, .70)
            k = noise.voronoi(Vector((p.x * 11, p.y * 11, 2)))[0][0]; c = mix(dark, sand, smooth(.12, .42, k + nz(p, 24) * .2)); c = mix(c, pale, .75 * smooth(.35, .6, nz(p, 17, 5))); return grain(c, p, p.x + .5, .10)
        add(bm, L, lambda: disc(edge, lambda q, a: .042 * (1 - q ** 2.4) + .003, (.03, .026))(bm), tone, flat)
        f = lambda s, t, r: tuple(v * (1.1 if r else .72) * (1.5 if (int(s * 26) % 3 == 0 and t > .5) else 1) for v in mix(sand, pale, .3 * t))
        for s in (-1, 1):
            root = [edge(pi / 2 - s * (.42 + 2.30 * i / 56)) for i in range(57)]; sheet(bm, L, [(x * .92, .06 + (y - .06) * .95, .028) for x, y in root], [(x + s * .082 * sin(pi * min(1, i / 56 * .9 + .08)) ** .7, y - .028, .020) for i, (x, y) in enumerate(root)], f, 3, flat, notch=.12)
        add(bm, L, lambda: ell(bm, (0, -.29, .026), (.050, .075, .016), 14, 8), tone, flat)
        root = [(x * .044, -.345, .026) for x in [i / 9 - 1 for i in range(19)]]; sheet(bm, L, root, [(x * 2.5, -.475 + .03 * (x / .044) ** 2, .022) for x, _, _ in root], f, 4, flat, notch=.05)
        for i in range(46):                                                       # the stony knobs that name it in Turkish
            a = i * 2.399; q = .20 + .70 * math.sqrt((i + .5) / 46); e = edge(a); c = Vector((e[0] * q, e[1] * q + .03 * (1 - q), .026 + .042 * (1 - q ** 2.4))); r = .0065 + .005 * ((i * .37) % 1); add(bm, L, lambda: pipe(bm, [c - Vector((0, 0, .003)), c + Vector((0, 0, r * .9))], lambda t: r * (1 - t) + .0006, 6), lambda p, n: mix(pale, dark, .35), flat)
        for x, y in ((.050, .325), (-.030, .335)):
            c = Vector((x, y, .052)); add(bm, L, lambda: ell(bm, c, (.021, .024, .016), 12, 8), lambda p, n: mix(sand, dark, .4), flat); add(bm, L, lambda: ell(bm, c + Vector((0, .004, .009)), (.0135, .0150, .0095), 12, 7), lambda p, n: (.55, .42, .14), flat); add(bm, L, lambda: ell(bm, c + Vector((0, .006, .0155)), (.0070, .0085, .0048), 10, 5), lambda p, n: (.006, .006, .008), flat)
        add(bm, L, lambda: pipe(bm, curve([(.035, .412, .030), (.058, .392, .040), (.066, .362, .044)], 8), lambda t: .0048 * (1 - t) + .0015, 6), lambda p, n: (.05, .03, .02), flat)

    def scorpion(bm, L):
        B = Body([(.5, .008, .010, .010), (.485, .036, .034, .040), (.44, .080, .064, .072), (.37, .122, .088, .094), (.27, .138, .100, .098), (.15, .134, .100, .086), (.0, .112, .088, .064), (-.14, .080, .064, .042), (-.25, .052, .044, .025), (-.31, .046, .040, .017)], 56, 24, .86)
        rust, dark, cream = (.42, .085, .040), (.085, .022, .016), (.72, .42, .28)
        def tone(p, u, h):
            k = nz(p, 9, 3) + .5 * nz(p, 22); c = mix(rust, dark, smooth(.0, .32, k)); c = mix(c, cream, .85 * smooth(.12, .42, nz(p, 13, 9))); return grain(mix(c, cream, .7 * smooth(-.45, -.95, h)), p, u, .13)
        B.paint(bm, L, tone); f = lambda s, t, r: tuple(v * (1.15 if r else .70) for v in mix(rust, mix(dark, cream, .5 + .5 * sin(t * 17 + s * 9)), .62))
        dorsal(bm, L, B, .235, -.055, lambda s: .118 * smooth(-.12, .16, s) * (1 - .50 * s), .35, f, 11, .42); dorsal(bm, L, B, -.065, -.235, lambda s: .100 * smooth(-.2, .25, s) * (1 - .4 * s), .45, f, 9, .06); dorsal(bm, L, B, -.05, -.20, lambda s: .085 * smooth(-.2, .25, s) * (1 - .5 * s), .5, f, 7, .12, True)
        tail(bm, L, B, -.305, .165, 0, f, 10, spread=.75); pair(bm, L, (.082, .175, -.035), .205, .115, .25, .72, f, 11, .72, .28, notch=.12); pair(bm, L, (.040, .16, -.092), .115, .045, .6, .8, f, 6, .35, notch=.1)
        eyes(bm, L, B, .372, .74, .0290, (.72, .34, .10)); gill(bm, L, B, .200, dark, .0036, .5, .05); line(bm, L, B, [(.494 - .019 * i, -.05 - .07 * i) for i in range(8)], .0048, dark)
        for s in (-1, 1):
            for y, h, l in ((.385, .97, .052), (.330, .98, .040), (.300, .62, .034), (.255, .35, .040), (.265, .02, .036), (.44, .55, .024), (.40, -.62, .034), (.34, -.75, .030)):
                q = B.skin(s, y, h); d = Vector((s * .75, -.55, .5 * h + .25)).normalized(); add(bm, L, lambda: pipe(bm, [q - d * .008, q + d * l * .5, q + d * l + Vector((0, 0, .006))], lambda t: .0085 * (1 - t) + .0008, 6), lambda p, n: mix(rust, cream, .4), al)

    def moray(bm, L):
        way = lambda y: Vector((.030 * sin((.5 - y) * 9.5), y, 0)) * 1.
        n = 84; prof = curve([(.0, .010, .010), (.03, .026, .020), (.075, .040, .027), (.13, .050, .030), (.22, .052, .029), (.40, .047, .026), (.60, .038, .020), (.80, .024, .012), (.94, .010, .005), (1., .002, .002)], n); far = lambda p: .55 + 1.05 * max(0, .42 - p.y)
        brown, gold = (.075, .038, .018), (.78, .52, .10)
        def tone(p, nn): k = noise.voronoi(Vector((p.x * 9, p.y * 17, p.z * 17)))[0]; c = mix(gold, brown, smooth(.05, .16, k[1] - k[0])); c = mix(c, gold, .5 * smooth(.25, .5, nz(p, 30, 2))); return grain(c, p, .5 - p.y, .08)
        def body(): loft(bm, [[way(.5 - q.x) + Vector((q.z * sin(a), 0, q.y * cos(a) * (1 if cos(a) > 0 else .80))) for a in [2 * pi * j / 18 for j in range(18)]] for q in prof])
        add(bm, L, body, tone, far)
        root, top, low, lo2 = [], [], [], []
        for i in range(89):
            u = .13 + .865 * i / 88; q = next(v for v in prof if v.x >= u); c = way(.5 - u); h = .040 * smooth(0, .12, i / 88) * (1 - .55 * i / 88); root.append(c + Vector((0, 0, q.y * .92))); top.append(c + Vector((0, -.012, q.y + h)))
            if u > .45: g = h * .55 * smooth(.45, .55, u); low.append(c - Vector((0, 0, q.y * .74))); lo2.append(c + Vector((0, -.010, -q.y * .8 - g)))
        f = lambda s, t, r: tuple(v * (1 if r else .75) for v in (mix(brown, gold, .35 + .3 * sin(s * 80)) if t < .85 else (.80, .66, .30)))
        sheet(bm, L, root, top, f, 3, far); sheet(bm, L, low, lo2, f, 2, far)
        add(bm, L, lambda: pipe(bm, curve([way(.40) + Vector((0, 0, -.026)), way(.455) + Vector((0, 0, -.036)), way(.490) + Vector((0, .004, -.030))], 8), lambda t: .0175 * (1 - t ** 2.5) + .003, 12, .7), tone, far)          # lower jaw, a little open
        add(bm, L, lambda: ell(bm, way(.455) + Vector((0, 0, -.018)), (.0165, .036, .009), 12, 6), lambda p, nn: (.40, .10, .08), far)
        for s in (-1, 1):
            c = way(.445) + Vector((s * .0205, 0, .018)); add(bm, L, lambda: ell(bm, c, (.0060, .0092, .0092), 12, 7), lambda p, nn: (.86, .78, .45), far); add(bm, L, lambda: ell(bm, c + Vector((s * .0034, .001, 0)), (.0036, .0056, .0056), 10, 6), lambda p, nn: (.006, .006, .008), far)
            add(bm, L, lambda: pipe(bm, [way(.492) + Vector((s * .008, 0, .012)), way(.500) + Vector((s * .011, .010, .019))], lambda t: .0030 * (1 - t) + .001, 6), lambda p, nn: gold, far); add(bm, L, lambda: ell(bm, way(.355) + Vector((s * .0275, 0, -.004)), (.003, .0085, .0065), 8, 5), lambda p, nn: (.02, .012, .008), far)
            for i in range(6): q = way(.488 - .009 * i) + Vector((s * (.006 + .0022 * i), 0, -.014)); add(bm, L, lambda: pipe(bm, [q, q + Vector((0, 0, -.009))], lambda t: .0018 * (1 - t) + .0002, 4), lambda p, nn: (.90, .88, .80), far)

    def lionfish(bm, L):
        B = Body([(.42, .008, .008, .008), (.405, .032, .026, .024), (.36, .064, .048, .044), (.29, .094, .072, .056), (.18, .110, .088, .058), (.05, .100, .084, .050), (-.08, .076, .066, .036), (-.17, .052, .046, .022), (-.225, .044, .040, .014)], 72, 26, .9)
        wine, cream = (.30, .035, .025), (.86, .74, .62)
        def tone(p, u, h): k = sin(p.y * 118 + 5 * h * (p.y - .1) + 2.2 * nz(p, 7)) ; j = sin(p.y * 52 + 1.2) * .35; return grain(mix(wine, cream, smooth(-.05, .30, k + j - .25)), p, u, .05)
        B.paint(bm, L, tone); band = lambda s, t, r: mix(wine, cream, smooth(-.1, .35, sin(t * 26 + s * 3)))
        def spine(a, b, sag=.02): add(bm, L, lambda: pipe(bm, curve([a, (Vector(a) + Vector(b)) / 2 + Vector((0, 0, sag)), b], 10), lambda t: .0050 * (1 - t) + .0010, 5), lambda p, n: mix(wine, cream, smooth(-.1, .3, sin((p - Vector(a)).length * 120))), lambda p: al(p) * .5)
        for i in range(12):                                                        # long free spines on the back, each with its own strip of skin
            y = .235 - i * .024; t = B.at(y)[0] * .95; l = .215 * sin(pi * (.22 + .62 * i / 11)) + .02; a = Vector((0, y, t)); b = a + Vector((.012 * (-1) ** i, -.30 * l, l)); spine(a, b, .0)
            sheet(bm, L, [a + (b - a) * (k / 6) for k in range(7)], [a + (b - a) * (k / 6) + Vector((0, -.026 * sin(pi * min(1, k / 6 + .10)), 0)) for k in range(7)], lambda s, t, r: mix(wine, (.70, .30, .18), .5 + .3 * sin(s * 20)), 1)
        for s in (-1, 1):                                                          # the great fans at the sides
            c = B.skin(s, .175, -.15); fan = []
            for i in range(13):
                g = -1.05 + 2.05 * i / 12; l = .335 * (1 - .30 * abs(g - .1) ** 1.6); d = Vector((s * .80, -.45 - .25 * abs(g), sin(g) * .95)).normalized(); fan.append((c + Vector((0, -.004 * i, .030 * (g))), c + d * l)); spine(*fan[-1], .012)
            root = []; tip = []
            for i in range(25): a, b = fan[i // 2], fan[min(12, (i + 1) // 2)]; m = (Vector(a[0]) + Vector(b[0])) / 2; root.append(m); tip.append(m + ((Vector(a[1]) + Vector(b[1])) / 2 - m) * (.90 if i % 2 == 0 else .62))
            sheet(bm, L, root, tip, lambda q, t, r: mix(mix(wine, cream, .45 + .4 * sin(t * 24)), (.62, .22, .14), .35), 6, lambda p: al(p) * .5)
            q = B.skin(s, .335, .88); add(bm, L, lambda: pipe(bm, [q, q + Vector((s * .012, .010, .036)), q + Vector((s * .024, .004, .068))], lambda t: .0050 * (1 - t) + .001, 5), band and (lambda p, n: mix(wine, cream, .4)), al)
            for i in range(3): q = B.skin(s, .405 - .02 * i, -.60 - .1 * i); add(bm, L, lambda: pipe(bm, [q, q + Vector((s * .008, .012, -.030))], lambda t: .0040 * (1 - t) + .001, 5), lambda p, n: mix(wine, cream, .5), al)
        spot = lambda s, t, r: mix((.80, .70, .55), wine, .85 * smooth(.35, .7, sin(s * 40) * sin(t * 15)))
        dorsal(bm, L, B, -.065, -.19, lambda s: .115 * smooth(-.25, .3, s) * (1 - .35 * s), .55, spot, 9, .04); dorsal(bm, L, B, -.05, -.185, lambda s: .110 * smooth(-.25, .3, s) * (1 - .35 * s), .55, spot, 8, .04, True); tail(bm, L, B, -.22, .205, 0, spot, 10, spread=.62); pair(bm, L, (.030, .16, -.082), .165, .045, .85, .45, band, 7, .30)
        eyes(bm, L, B, .325, .55, .0190, (.62, .20, .10)); line(bm, L, B, [(.416 - .012 * i, -.12 - .08 * i) for i in range(6)], .0028, wine)

    # ------------------------------------------------------------------ reef scenery
    def parrot(bm, L):
        B = Body([(.5, .020, .018, .014), (.485, .044, .036, .026), (.44, .082, .062, .042), (.36, .116, .090, .056), (.24, .134, .110, .064), (.08, .132, .112, .062), (-.08, .112, .096, .050), (-.21, .080, .070, .034), (-.30, .054, .050, .020), (-.35, .048, .046, .013)], 70, 34, .9)
        teal, blue, pink, lime = (.02, .42, .40), (.03, .22, .55), (.82, .22, .30), (.42, .66, .18)
        def tone(p, u, h):
            i = int(p.y * 34 + 40); j = p.z * 34 + (.5 if i & 1 else 0); d = math.hypot((p.y * 34 + 40) % 1 - .5, j % 1 - .5); c = mix(mix(lime, teal, smooth(-.7, -.1, h)), blue, smooth(.35, .95, h)); c = mix(c, pink, .85 * smooth(.38, .62, d)) if u > .20 else c
            if u <= .21: c = mix(c, pink, .9 * smooth(.32, .7, sin(h * 7 + u * 26)))
            return grain(c, p, u, .05)
        B.paint(bm, L, tone); f = lambda s, t, r: tuple(v * (1 if r else .82) for v in (blue if t > .82 or t < .14 else mix(pink, (.88, .46, .22), t)))
        dorsal(bm, L, B, .245, -.265, lambda s: .062 * smooth(-.02, .10, s) * smooth(1.06, .92, s) + .006, .35, f, 24, .04); dorsal(bm, L, B, -.05, -.26, lambda s: .052 * smooth(-.05, .15, s) + .004, .4, f, 10, .04, True); tail(bm, L, B, -.345, .150, .22, lambda s, t, r: tuple(v * (1 if r else .8) for v in (blue if abs(s - .5) > .42 or t > .88 else mix(teal, pink, .7 * smooth(.2, .6, sin(t * 9))))), spread=.95)
        pair(bm, L, (.058, .205, -.010), .135, .046, .15, 1., f, 7, .55, .35); pair(bm, L, (.024, .16, -.104), .080, .026, .8, .7, f, 5, .2)
        add(bm, L, lambda: ell(bm, (0, .495, .004), (.0145, .017, .0155), 14, 8), lambda p, n: (.80, .84, .74), al); add(bm, L, lambda: ell(bm, (0, .490, -.012), (.0135, .015, .0105), 12, 7), lambda p, n: (.72, .78, .68), al)
        eyes(bm, L, B, .395, .46, .0170, (.90, .50, .18)); gill(bm, L, B, .270, (.02, .16, .30), .0024, .6, .045)

    def clown(bm, L):
        B = Body([(.47, .012, .012, .012), (.455, .040, .034, .030), (.41, .084, .066, .054), (.33, .130, .100, .072), (.21, .158, .124, .080), (.06, .156, .126, .076), (-.09, .128, .106, .060), (-.20, .092, .080, .040), (-.27, .066, .060, .025), (-.30, .062, .058, .018)], 90, 38, .92)
        fire, white, black = (.86, .19, .012), (.90, .90, .88), (.012, .010, .010); bands = ((.265, .034, .02), (.035, .040, -.06), (-.245, .022, 0))
        def edge(p, h):
            best = 1.
            for y, w, b in bands: d = abs(p.y - y - b * (1 - h * h) * -1) - w; best = min(best, d)
            return best
        def tone(p, u, h): d = edge(p, h); return grain(mix(white, mix(black, fire, smooth(.007, .016, d)), smooth(-.006, .001, d)), p, u, .04)
        B.paint(bm, L, tone); f = lambda s, t, r: tuple(v * (1 if r else .85) for v in mix(fire, black, smooth(.74, .84, t)))
        dorsal(bm, L, B, .225, -.005, lambda s: .070 * smooth(-.08, .2, s) * (1 - .25 * s), .35, f, 10, .06); dorsal(bm, L, B, -.02, -.215, lambda s: .098 * smooth(-.15, .3, s) * smooth(1.25, .7, s), .5, f, 9); dorsal(bm, L, B, -.02, -.205, lambda s: .084 * smooth(-.15, .3, s) * smooth(1.25, .7, s), .5, f, 8, under=True)
        tail(bm, L, B, -.295, .185, 0, f, 10, spread=.80); pair(bm, L, (.074, .165, -.035), .150, .078, .15, .85, f, 9, .60, .30); pair(bm, L, (.030, .16, -.116), .115, .036, .8, .6, f, 5, .2)
        eyes(bm, L, B, .385, .36, .0235, (.72, .28, .05)); line(bm, L, B, [(.466 - .010 * i, -.12 - .10 * i) for i in range(5)], .0030, (.30, .05, .01))

    def tang(bm, L):
        B = Body([(.48, .010, .010, .008), (.465, .038, .034, .018), (.42, .092, .076, .032), (.34, .152, .126, .044), (.22, .192, .162, .050), (.06, .194, .166, .048), (-.10, .156, .138, .038), (-.22, .092, .086, .024), (-.29, .048, .046, .014), (-.325, .040, .038, .010)], 78, 42, .86)
        blue, black, yellow = (.012, .075, .72), (.006, .008, .020), (.95, .70, .02)
        def tone(p, u, h):
            c = blue; y, z = p.y, p.z; loop = abs(math.hypot((y + .02) / 1.0, (z - .070) / .46) - .205); top = smooth(.075, .105, z + .10 * (y + .1)); c = mix(c, black, top * smooth(.36, .32, y))
            c = mix(c, black, smooth(.042, .026, loop) * smooth(.02, .035, z) * smooth(.30, .24, y)); c = mix(c, blue, smooth(.125, .100, math.hypot(y - .055, (z - .060) * 1.9)) * smooth(-.01, .01, .145 - abs(y - .055)))
            tl = smooth(.052, .036, abs(z) + max(0, y + .10) * .55) * smooth(-.09, -.16, y); return grain(mix(c, yellow, tl), p, u, .04)
        B.paint(bm, L, tone); f = lambda s, t, r: tuple(v * (1 if r else .8) for v in (black if t > .84 else mix((.012, .06, .50), blue, t)))
        dorsal(bm, L, B, .29, -.255, lambda s: .060 * smooth(-.02, .12, s) * smooth(1.04, .93, s) + .005, .35, f, 26, .03); dorsal(bm, L, B, .10, -.255, lambda s: .054 * smooth(-.02, .15, s) * smooth(1.04, .93, s) + .005, .35, f, 18, .03, True)
        tail(bm, L, B, -.32, .175, .30, lambda s, t, r: tuple(v * (1 if r else .85) for v in (black if abs(s - .5) > .43 else yellow)), spread=1.0); pair(bm, L, (.046, .205, .000), .140, .045, .10, .9, lambda s, t, r: tuple(v * (1 if r else .85) for v in mix(blue, yellow, smooth(.45, .6, t))), 7, .60, .35); pair(bm, L, (.014, .20, -.150), .085, .020, .85, .5, f, 4, .15)
        eyes(bm, L, B, .372, .48, .0160, (.50, .42, .20)); gill(bm, L, B, .285, (.006, .03, .30), .0020, .42, .04)
        for s in (-1, 1): add(bm, L, lambda: pipe(bm, [(s * .012, -.275, 0), (s * .020, -.262, 0), (s * .018, -.240, 0)], lambda t: .0040 * (1 - t) + .001, 5), lambda p, n: (.92, .88, .70), al)

    def butterfly(bm, L):
        B = Body([(.48, .008, .008, .007), (.45, .018, .016, .012), (.405, .044, .036, .019), (.35, .108, .080, .028), (.26, .184, .146, .038), (.13, .232, .192, .043), (-.01, .224, .190, .041), (-.14, .164, .144, .031), (-.23, .078, .072, .019), (-.275, .046, .044, .012), (-.30, .043, .042, .009)], 72, 28, .84)
        yellow, white, black = (.94, .62, .02), (.88, .88, .84), (.010, .010, .012)
        def tone(p, u, h):
            c = mix(white, yellow, smooth(.12, -.10, p.y + .30 * p.z)); d = abs(sin((p.y * .9 + p.z * .8) * 62)); c = mix(c, (.24, .26, .28), .55 * smooth(.30, .10, d) * smooth(-.02, .06, p.y + .30 * p.z) * smooth(.30, .26, p.y))
            c = mix(black, c, smooth(.022, .031, abs(p.y - .345 - .02 * h))); c = mix(black, c, smooth(.024, .034, abs(p.y + .185 + .10 * p.z))); return grain(c, p, u, .035)
        B.paint(bm, L, tone); f = lambda s, t, r: tuple(v * (1 if r else .86) for v in (black if .78 < t < .90 else white if t > .9 else yellow))
        dorsal(bm, L, B, .20, -.235, lambda s: .080 * smooth(-.06, .25, s) * smooth(1.10, .80, s) + .004, .55, f, 22, .10); dorsal(bm, L, B, .02, -.235, lambda s: .078 * smooth(-.06, .30, s) * smooth(1.10, .80, s) + .004, .55, f, 14, .05, True)
        tail(bm, L, B, -.295, .130, .06, lambda s, t, r: tuple(v * (1 if r else .86) for v in (black if .60 < t < .72 else white if t > .72 else yellow)), spread=.9); pair(bm, L, (.040, .175, -.025), .110, .038, .15, .9, rays(yellow, (.9, .85, .6)), 6, .60, .35); pair(bm, L, (.012, .15, -.178), .110, .020, .85, .5, rays(white, yellow), 4, .12)
        eyes(bm, L, B, .350, .22, .0165, (.10, .08, .05)); gill(bm, L, B, .265, (.55, .50, .40), .0018, .38, .03)

    def puffer(bm, L):
        B = Body([(.44, .022, .020, .022), (.425, .046, .042, .046), (.38, .088, .096, .094), (.30, .122, .158, .138), (.18, .138, .196, .160), (.04, .132, .190, .152), (-.09, .104, .136, .112), (-.19, .068, .072, .060), (-.27, .044, .042, .030), (-.32, .038, .036, .020)], 56, 28, 1.)
        olive, dark, white = (.42, .30, .11), (.060, .042, .022), (.88, .86, .78)
        def tone(p, u, h): k = noise.voronoi(Vector((p.x * 15, p.y * 15, p.z * 15)))[0][0]; c = mix(dark, olive, smooth(.20, .34, k)); return grain(mix(white, c, smooth(-.22, .10, h + nz(p, 10) * .2)), p, u, .05)
        B.paint(bm, L, tone); f = rays((.62, .46, .16), (.80, .66, .30))
        dorsal(bm, L, B, -.12, -.20, lambda s: .085 * smooth(-.4, .3, s) * smooth(1.3, .6, s), .7, f, 6); dorsal(bm, L, B, -.13, -.205, lambda s: .075 * smooth(-.4, .3, s) * smooth(1.3, .6, s), .7, f, 5, under=True); tail(bm, L, B, -.315, .165, 0, f, 9, spread=.62); pair(bm, L, (.142, .115, -.010), .105, .062, .05, .60, f, 8, .75, .25)
        eyes(bm, L, B, .335, .50, .0290, (.86, .66, .20)); add(bm, L, lambda: ell(bm, (0, .447, .001), (.018, .012, .013), 12, 7), lambda p, n: (.85, .80, .68), al); add(bm, L, lambda: ell(bm, (0, .456, .000), (.013, .006, .0035), 10, 5), lambda p, n: (.10, .05, .04), al)
        for i in range(120):                                                       # short thorns all over
            u = .10 + .50 * (i + .5) / 120; a = i * 2.39996; h = cos(a); q = B.skin(1 if sin(a) > 0 else -1, .5 - u, h * .98); t, b, w = B.at(.5 - u); d = Vector((q.x / w ** 2, 0, q.z / (t if h > 0 else b) ** 2)).normalized() + Vector((0, -.35, 0)); add(bm, L, lambda: pipe(bm, [q - d * .003, q + d * .019], lambda t: .0040 * (1 - t) + .0004, 4), lambda p, n: (.86, .80, .60), al)

    def seahorse(bm, L):
        """Stands upright: z is up as in life, snout to +y."""
        gold, dark, pale = (.80, .42, .06), (.32, .12, .02), (.95, .75, .35); C = curve([(0, .030, .335), (0, -.020, .300), (0, -.038, .235), (0, .000, .160), (0, .038, .080), (0, .040, -.010), (0, .008, -.090), (0, -.022, -.170), (0, -.020, -.255), (0, .018, -.325), (0, .066, -.345), (0, .092, -.310), (0, .074, -.275), (0, .050, -.290)], 78); m = len(C) - 1; sw = lambda p: .30 * smooth(-.05, -.35, p.z)
        R = curve([(0, .036, 0), (.10, .028, 0), (.20, .042, 0), (.32, .064, 0), (.42, .066, 0), (.52, .046, 0), (.62, .031, 0), (.75, .021, 0), (.88, .012, 0), (1, .005, 0)], 78)
        tone = lambda p, n: grain(mix(mix(gold, dark, .75 * smooth(.1, .5, nz(p, 13, 4))), pale, .6 * smooth(-.1, .9, n.y) * smooth(.24, .16, p.z)), p, p.z, .07)
        def body():
            rings = []
            for i, p in enumerate(C):
                d = (C[min(m, i + 1)] - C[max(0, i - 1)]).normalized(); a = Vector((1, 0, 0)); b = d.cross(a); w = R[i].y * (1.10 if i % 3 == 0 else .95); rings.append([p + a * cos(q) * w * .72 * (1.12 if j % 2 == 0 else .94) + b * sin(q) * w * (1.12 if j % 2 == 0 else .94) for j, q in enumerate([2 * pi * j / 14 for j in range(14)])])
            loft(bm, rings)
        add(bm, L, body, tone, sw); add(bm, L, lambda: ell(bm, (0, .046, .338), (.034, .058, .042), 18, 12), tone); add(bm, L, lambda: pipe(bm, [(0, .080, .334), (0, .120, .322), (0, .165, .310), (0, .180, .307)], lambda t: .0165 - .006 * sin(pi * t) + .002 * t, 12), tone); add(bm, L, lambda: ell(bm, (0, .182, .306), (.0085, .005, .0095), 10, 5), lambda p, n: dark)
        for x, y, z, l in ((0, .025, .372, .050), (.012, .010, .368, .040), (-.012, .010, .368, .040), (0, -.006, .358, .042), (.020, .062, .366, .022), (-.020, .062, .366, .022)): add(bm, L, lambda: pipe(bm, [(x, y, z), (x * 1.6, y - .010, z + l)], lambda t: .0080 * (1 - t) + .0012, 6), lambda p, n: mix(gold, dark, .4))
        for s in (-1, 1):
            c = Vector((s * .030, .064, .346)); add(bm, L, lambda: ell(bm, c, (.0085, .0125, .0125), 12, 7), lambda p, n: (.92, .82, .50)); add(bm, L, lambda: ell(bm, c + Vector((s * .005, .001, 0)), (.0045, .0072, .0072), 10, 6), lambda p, n: (.006, .006, .008))
            r = [Vector((s * .026, -.004 + .004 * i, .275 - .008 * i)) for i in range(9)]; sheet(bm, L, r, [p + Vector((s * .040, -.028, .012 - .004 * i)) for i, p in enumerate(r)], rays(pale, (.95, .85, .6)), 3, lambda p: .3)
            for i in range(9, 60, 6): p = C[i]; d = (C[i + 1] - C[i - 1]).normalized(); b = d.cross(Vector((1, 0, 0))); q = p + Vector((s * R[i].y * .55, 0, 0)) - b * R[i].y * .75 * (1 if b.y > 0 else -1); add(bm, L, lambda: pipe(bm, [q, q + (q - p).normalized() * .016], lambda t: .0055 * (1 - t) + .0008, 5), lambda p, n: dark, sw)
        r = [Vector((0, -.030 + .058 * smooth(0, 1, i / 16) - .036, .130 - .110 * i / 16)) for i in range(17)]; sheet(bm, L, r, [p + Vector((0, -.078 * sin(pi * (i / 16 * .8 + .12)), -.006)) for i, p in enumerate(r)], rays(pale, gold), 4, lambda p: .5)

    def flat_ray(bm, L, manta):
        """Wings beat: the wave share grows with the distance from the middle."""
        far = lambda p: min(1.25, abs(p.x) * (1.55 if manta else 1.9)) + .12
        if manta:
            back, mark, white = (.018, .024, .036), (.46, .48, .50), (.86, .87, .86); P = curve([(0, .255, 0), (.075, .262, 0), (.14, .225, 0), (.26, .160, 0), (.42, .062, 0), (.58, -.060, 0), (.655, -.150, 0), (.560, -.128, 0), (.40, -.092, 0), (.24, -.112, 0), (.12, -.175, 0), (.045, -.215, 0), (0, -.222, 0)], 48); hump = lambda x, y, q: .064 * max(0, 1 - q ** 1.6) * math.exp(-(x * 3.4) ** 2) + .012 * (1 - q) + .0025
        else:
            back, mark, white = (.26, .17, .085), (.07, .045, .025), (.82, .78, .72); P = curve([(0, .400, 0), (.05, .372, 0), (.14, .300, 0), (.25, .190, 0), (.335, .060, 0), (.325, -.020, 0), (.26, -.100, 0), (.17, -.165, 0), (.09, -.205, 0), (.04, -.220, 0), (0, -.222, 0)], 48); hump = lambda x, y, q: .050 * max(0, 1 - q ** 1.7) * math.exp(-(x * 3.0) ** 2) + .010 * (1 - q) + .0025
        rim = [(p.x, p.y) for p in P] + [(-p.x, p.y) for p in P[-2:0:-1]]; k = len(rim); cy = .02 if manta else .06
        def body():
            for top in (1, -1):
                g = []
                for i in range(13):
                    q = i / 12; row = []
                    for x, y in rim:
                        X, Y = x * q, cy + (y - cy) * q; h = hump(X, Y, q); row.append(bm.verts.new((X, Y, h if top > 0 else -h * .55)))
                        if i == 0: row = row * k; break
                    g.append(row)
                for i in range(12):
                    for j in range(k): f = [g[i][j], g[i][(j + 1) % k], g[i + 1][(j + 1) % k], g[i + 1][j]] if i else [g[0][0], g[1][(j + 1) % k], g[1][j]]; bm.faces.new(f if top < 0 else f[::-1])
            G['bmesh'].ops.remove_doubles(bm, verts=bm.verts, dist=.0003)
        def tone(p, n):
            if n.z < 0:
                c = white
                if manta: c = mix(c, back, smooth(.30, .52, abs(p.x) + .4 * max(0, -p.y))); c = mix(c, back, .8 * smooth(.62, .8, nz(p, 14) + .5) * smooth(.12, -.05, p.y))
                for i in range(5): c = mix((.25, .20, .20), c, smooth(.003, .008, abs(p.y - .150 + .030 * i - .25 * (abs(p.x) - .06) ** 2)) if .035 < abs(p.x) < .095 else 1)
                return c
            if manta: return grain(mix(back, mark, .85 * smooth(.055, .02, abs(p.y - .150 - .10 * abs(p.x) + .35 * max(0, abs(p.x) - .16))) * smooth(.30, .22, abs(p.x)) * smooth(.04, .09, abs(p.x))), p, p.x + .5, .07)
            e = noise.voronoi(Vector((p.x * 13, p.y * 13, 1)))[0][0]; c = mix(mark, back, smooth(.12, .28, e)); return grain(mix(c, (.58, .44, .26), .6 * smooth(.2, .5, nz(p, 21, 7))), p, p.x + .5, .09)
        add(bm, L, body, tone, far); dk = lambda p, n: mix(back, mark, .3)
        l = .30 if manta else .40; add(bm, L, lambda: pipe(bm, curve([(0, -.19, .010), (0, -.19 - l * .4, .012), (0, -.19 - l, .004)], 14), lambda t: (.0085 if manta else .0150) * (1 - t) + .0014, 8), dk, lambda p: .12)
        for s in (-1, 1):
            if manta:
                add(bm, L, lambda: pipe(bm, curve([(s * .098, .235, .0), (s * .112, .285, -.006), (s * .100, .335, -.020), (s * .082, .362, -.034)], 10), lambda t: .021 * (1 - t) ** .7 + .003, 10, .42, (1, 0, 0)), lambda p, n: mix(back, white, .6 * smooth(.2, -.4, n.x * s)), lambda p: .12)
                c = Vector((s * .128, .215, .004)); add(bm, L, lambda: ell(bm, c, (.013, .017, .013), 12, 7), dk, lambda p: .12); add(bm, L, lambda: ell(bm, c + Vector((s * .009, .004, .001)), (.0055, .0085, .0075), 10, 6), lambda p, n: (.004, .004, .006), lambda p: .12)
            else:
                c = Vector((s * .052, .215, .048)); add(bm, L, lambda: ell(bm, c, (.019, .024, .017), 12, 8), dk, lambda p: .12); add(bm, L, lambda: ell(bm, c + Vector((s * .010, .008, .005)), (.0095, .0120, .0095), 10, 6), lambda p, n: (.60, .48, .16), lambda p: .12); add(bm, L, lambda: ell(bm, c + Vector((s * .016, .011, .007)), (.0050, .0070, .0060), 8, 5), lambda p, n: (.006, .006, .008), lambda p: .12); add(bm, L, lambda: ell(bm, c + Vector((s * .006, -.036, -.004)), (.012, .010, .006), 8, 5), lambda p, n: (.02, .014, .010), lambda p: .12)
                r = [Vector((s * .030, -.185 - .006 * i, .004)) for i in range(9)]; sheet(bm, L, r, [p + Vector((s * (.085 - .007 * abs(i - 3)), -.040, -.002)) for i, p in enumerate(r)], rays(back, mark), 3, lambda p: .14)
        if manta: add(bm, L, lambda: ell(bm, (0, .252, -.004), (.088, .012, .015), 18, 7), lambda p, n: (.03, .03, .035), lambda p: .12); add(bm, L, lambda: G['fin'](bm, (0, -.150, .018), (0, -.215, .058), .055, .014, .006, (1, 0, 0)), lambda p, n: back, lambda p: .12)
        else:
            for i in range(15): y = .15 - i * .027 if i < 10 else -.21 - (i - 10) * .05; z = .056 * math.exp(-((y - .06) * 3.6) ** 2) + .008; add(bm, L, lambda: pipe(bm, [(0, y, z - .004), (0, y - .010, z + .015)], lambda t: .0055 * (1 - t) + .0006, 5), lambda p, n: (.70, .60, .42), lambda p: .12)

    def sunfish(bm, L):
        B = Body([(.42, .018, .016, .016), (.405, .056, .050, .034), (.35, .130, .118, .062), (.25, .208, .196, .084), (.11, .256, .246, .092), (-.04, .258, .250, .082), (-.17, .234, .228, .056), (-.25, .214, .208, .030), (-.275, .206, .200, .016)], 60, 30, .84)
        steel, pale, dark = (.20, .25, .29), (.62, .66, .66), (.085, .11, .135)
        def tone(p, u, h): k = nz(p, 8, 2) + .5 * nz(p, 20); c = mix(mix(pale, steel, smooth(-.55, .25, h)), dark, smooth(.35, 1, h)); return grain(mix(c, pale, .6 * smooth(.12, .42, k)), p, u, .09)
        quiet = lambda p: .04 + .35 * max(0, .1 - p.y) + .9 * max(0, abs(p.z) - .22); B.paint(bm, L, tone, quiet)
        for sg in (1, -1):                                                          # the two tall oars it swims with
            root, tip = [], []
            for i in range(19): s = i / 18; y = -.085 - .150 * s; root.append((0, y, sg * (.250 - .03 * s))); tip.append((0, -.175 - .085 * s, sg * (.250 + .270 * sin(pi * (.30 + .50 * s)) ** .8)))
            sheet(bm, L, root, tip, rays(dark, steel, .88), 7, quiet)
        n = 27; root = [(0, -.262 - .012 * cos(pi * (i / (n - 1) - .5)), -.198 + .400 * i / (n - 1)) for i in range(n)]; sheet(bm, L, root, [(0, -.330 - .020 * sin(i * pi / 3) - .040 * sin(pi * i / (n - 1)), p[2] * 1.02) for i, p in enumerate(root)], rays(steel, pale, .85), 4, quiet)
        pair(bm, L, (.085, .115, -.005), .080, .040, -.25, .8, rays(dark, steel), 6, .55, .3, quiet); eyes(bm, L, B, .300, .24, .0190, (.70, .70, .62), sway=quiet)
        add(bm, L, lambda: ell(bm, (0, .422, .0), (.020, .014, .020), 14, 8), lambda p, nn: (.70, .70, .66), quiet); add(bm, L, lambda: ell(bm, (0, .434, .0), (.012, .005, .011), 10, 5), lambda p, nn: (.10, .06, .06), quiet)
        for s in (-1, 1): c = B.skin(s, .185, .04); add(bm, L, lambda: ell(bm, c, (.004, .010, .017), 8, 6), lambda p, nn: dark, quiet)

    return dict(Garfish=garfish, RedBream=bream_red, Barracuda=barracuda, Mahi=mahi, Turbot=turbot, Scorpionfish=scorpion, Moray=moray, Lionfish=lionfish,
                Parrotfish=parrot, Clownfish=clown, BlueTang=tang, Butterflyfish=butterfly, Pufferfish=puffer, Seahorse=seahorse, Stingray=lambda bm, L: flat_ray(bm, L, False), Manta=lambda bm, L: flat_ray(bm, L, True), Sunfish=sunfish)
