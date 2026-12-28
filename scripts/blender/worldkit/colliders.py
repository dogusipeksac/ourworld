"""Simple collision boxes for every WorldKit model -> Resources/WorldKit/WK_Colliders.json (read by UniversalColliderCoverage).
Blender -b --factory-startup --python scripts/blender/worldkit/colliders.py
The body-height band (0.28-2.0 m) blocks; closed volumes are filled. Steps, plinths and decks below it get their own flat boxes, so feet stand on them.
--better [k n]: measures every model again (k of n parts) and only takes the new boxes where they leave less invisible wall.
Boxes are in Blender axes: x, y, z centre and size; the game maps them to parent local (x, z, y)."""
import glob, importlib, json, math, os, sys
W = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, W)
import bpy, numpy as np
import wk
for f in sorted(glob.glob(W + '/*.py')):
    n = os.path.basename(f)[:-3]
    if n not in ('wk', 'export', 'preview', 'world_docs', 'colliders', 'mesh_boxes', 'sea_wrecks'): importlib.import_module(n)
sys.modules['loft'].DRAW = False
LOW, HIGH, MAX, FOOT, RISE, CLIMB, HANG = .28, 2.0, 20, .025, .3, 1.4, .85


def samples(o, step, LOW=LOW, HIGH=HIGH):
    me = o.data; me.calc_loop_triangles(); v = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', v); v = v.reshape(-1, 3)
    out = [v]
    for t in me.loop_triangles:
        a, b, c = v[t.vertices[0]], v[t.vertices[1]], v[t.vertices[2]]
        if max(a[2], b[2], c[2]) < LOW or min(a[2], b[2], c[2]) > HIGH: continue
        n = int(min(160, math.ceil(max(np.linalg.norm(b - a), np.linalg.norm(c - a), np.linalg.norm(c - b)) / step)))
        if n < 2: continue
        i, j = np.meshgrid(np.arange(n + 1), np.arange(n + 1)); k = i + j <= n; i, j = i[k] / n, j[k] / n
        out.append(a + np.outer(i, b - a) + np.outer(j, c - a))
    return np.concatenate(out)


def rects(left, limit, floor):
    """Largest free rectangles (histogram method), biggest first."""
    nx, ny = left.shape; left = left.copy(); out = []
    while left.any() and len(out) < limit:
        best = (0,); h = np.zeros(ny, int)
        for x in range(nx):
            h = np.where(left[x], h + 1, 0); s = []
            for y in range(ny + 1):
                q = h[y] if y < ny else 0; e = y
                while s and s[-1][1] >= q:
                    e, hh = s.pop(); ar = hh * (y - e)
                    if ar > best[0]: best = (ar, x - hh + 1, x + 1, e, y)
                s.append((e, q))
        if best[0] < floor: break
        left[best[1]:best[2], best[3]:best[4]] = False; out.append(best[1:])
    return out


def steps(o):
    """-> (treads, ledges). Treads: from the ground up, every upward face no more than RISE above one already reached beside it.
    Ledges: the other flat tops below CLIMB (beds, counters, plinths) that need a jump."""
    me = o.data; me.calc_loop_triangles(); co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3); dim = co.max(0) - co.min(0)
    c = min(.2, max(.04, max(dim[0], dim[1]) / 160)); lo = co.min(0)[:2] - c; nx, ny = ((co.max(0)[:2] - lo) / c).astype(int) + 2
    ts = sorted((float(sum(co[v][2] for v in t.vertices)) / 3, t.index) for t in me.loop_triangles if t.normal.z > .9)
    ts = [x for x in ts if FOOT < x[0] <= CLIMB]; tiers = []; slope = {}
    for z, i in ts[:]:                                             # ramps: cut into thin slices
        h = [co[v][2] for v in me.loop_triangles[i].vertices]
        if max(h) - min(h) > .06: ts.remove((z, i)); [slope.setdefault(k, []).append(i) for k in range(int(min(h) / .06), int(max(h) / .06) + 1)]
    for z, i in ts:
        if tiers and z - tiers[-1][0] <= .03: tiers[-1][1].append((z, i))
        else: tiers.append((z, [(z, i)]))
    tiers = sorted([(z, g, None) for z, g in tiers] + [((k + .5) * .06, [((k + .5) * .06, i) for i in g], k) for k, g in slope.items() if FOOT < (k + .5) * .06 <= CLIMB], key=lambda t: t[0])
    res, high, reach = [], [], []                                            # reach: (height, cells grown by one) of the treads so far
    grow = lambda m: np.pad(m, 2)[2:-2, 2:-2] | sum(np.pad(m, 2)[2 + a:nx + 2 + a, 2 + b:ny + 2 + b] for a in (-2, -1, 0, 1, 2) for b in (-2, -1, 0, 1, 2)).astype(bool)
    for z, group, cut in tiers:
        on = np.zeros((nx, ny), bool)
        for _, i in group:
            a, b, d = (co[v] for v in me.loop_triangles[i].vertices); n = int(min(400, math.ceil(max(np.linalg.norm(b - a), np.linalg.norm(d - a), np.linalg.norm(d - b)) / (c * .7)))) + 1
            i, j = np.meshgrid(np.arange(n + 1), np.arange(n + 1)); k = i + j <= n; i, j = i[k] / n, j[k] / n; p = a + np.outer(i, b - a) + np.outer(j, d - a); p = p if cut is None else p[(p[:, 2] / .06).astype(int) == cut]; q = ((p[:, :2] - lo) / c).astype(int); on[q[:, 0], q[:, 1]] = True
        pad = np.pad(on, 1); shut = pad[1:-1, 1:-1] | (pad[:-2, 1:-1] & pad[2:, 1:-1]) | (pad[1:-1, :-2] & pad[1:-1, 2:]); top = float(np.median([h for h, _ in group]))   # joints between stones and planks are not holes
        near = np.ones((nx, ny), bool) if top <= RISE else None
        if near is None:
            near = np.zeros((nx, ny), bool)
            for h, m in reach:
                if top - RISE <= h < top: near |= m
        for x0, x1, y0, y1 in rects(shut, 16, max(3, min(.02 * shut.sum(), .08 / c ** 2))):
            walk = near[x0:x1, y0:y1].any()
            a = np.maximum([lo[0] + x0 * c, lo[1] + y0 * c], co.min(0)[:2]); b = np.minimum([lo[0] + x1 * c, lo[1] + y1 * c], co.max(0)[:2]); d = b - a
            if min(d) < (.07 if cut is None else .03) or d[0] * d[1] < .05: continue
            thick = .15 if not walk and top > HANG else top              # a high ledge is a plate: what stands under it has boxes of its own
            (res if walk else high).append([(a[0] + b[0]) / 2, (a[1] + b[1]) / 2, top - thick / 2, d[0], d[1], thick])
            if not walk: continue
            m = np.zeros((nx, ny), bool); m[x0:x1, y0:y1] = True; reach.append((top, grow(m)))
    big = lambda l, n: [b for b in l if b in sorted(l, key=lambda b: -b[3] * b[4])[:n]]
    return big(res, 28), big(high, 12)


def boxes(o):
    me = o.data; co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
    dim = co.max(0) - co.min(0); size = max(dim[0], dim[1])
    if dim[2] < .12 or max(dim) < .25: return []
    c = min(.5, max(.07, size / 40)); p = samples(o, c * .6); p = p[(p[:, 2] >= LOW - .02) & (p[:, 2] <= HIGH)]
    if len(p) == 0:      # low things (bench rail, planter, kerb stone): one box when they are more than a step high
        return [[*(co.max(0) + co.min(0)) / 2, *dim]] if dim[2] > .2 and co[:, 2].min() < .3 else []
    lo = co.min(0)[:2] - 1.5 * c; ij = ((p[:, :2] - lo) / c).astype(int); nx, ny = ((co.max(0)[:2] - lo) / c).astype(int) + 3
    every = np.zeros((nx, ny), bool); every[ij[:, 0], ij[:, 1]] = True
    foot = np.full((nx, ny), 9.); np.minimum.at(foot, (ij[:, 0], ij[:, 1]), p[:, 2])
    hang = every & (foot > HANG); occ = every & ~hang              # canopy edges, balconies: nothing stands under them, and they close no room
    out = np.zeros_like(occ); st = [(0, 0)]; out[0, 0] = True      # fill closed volumes
    while st:
        x, y = st.pop()
        for a, b in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= a < nx and 0 <= b < ny and not out[a, b] and not occ[a, b]: out[a, b] = True; st.append((a, b))
    solid = ~out; hang &= out; hz = np.zeros((nx, ny)); np.maximum.at(hz, (ij[:, 0], ij[:, 1]), p[:, 2])
    inner = solid & ~occ
    if inner.any():                                                # inside of a closed volume: a house, or only a basin / sand pit with a rim?
        a = samples(o, c * .6, -99, 99); k = ((a[:, :2] - lo) / c).astype(int); top = np.full((nx, ny), -9.); np.maximum.at(top, (k[:, 0], k[:, 1]), a[:, 2])
        for _ in range(2): q = np.pad(top, 1, constant_values=-9.); top = np.where(top > -9, top, np.maximum(np.minimum(q[2:, 1:-1], q[:-2, 1:-1]), np.minimum(q[1:-1, 2:], q[1:-1, :-2])))   # only gaps between two samples
        hz[inner] = np.where(top[inner] > HIGH - .12, HIGH, top[inner])   # (no surface at all: an open basin)
        solid &= ~(inner & (hz < LOW))
    total = solid.sum()
    if size < 1.6 and not hang.any() and total * c * c > .55 * dim[0] * dim[1]:
        return [[*(co.max(0) + co.min(0)) / 2, *dim]]              # compact thing: one box
    res = []
    for h0, h1 in ((1.2, 9), (.6, 1.2), (0, .6)):                  # tall, waist-high and step-high parts apart: a pier with bollards stays flat
        left = solid & (hz > h0) & (hz <= h1)
        while left.any() and len(res) < MAX:
            best = (0,); h = np.zeros(ny, int)                     # largest free rectangle (histogram method)
            for x in range(nx):
                h = np.where(left[x], h + 1, 0); s = []
                for y in range(ny + 1):
                    q = h[y] if y < ny else 0; e = y
                    while s and s[-1][1] >= q:
                        e, hh = s.pop(); ar = hh * (y - e)
                        if ar > best[0]: best = (ar, x - hh + 1, x + 1, e, y)
                    s.append((e, q))
            ar, x0, x1, y0, y1 = best
            if res and ar < max(1, total * .004): break
            left[x0:x1, y0:y1] = False
            m = (ij[:, 0] >= x0) & (ij[:, 0] < x1) & (ij[:, 1] >= y0) & (ij[:, 1] < y1); a = np.array([lo[0] + x0 * c, lo[1] + y0 * c]); b = np.array([lo[0] + x1 * c, lo[1] + y1 * c])
            a = np.maximum(a, co.min(0)[:2]); b = np.minimum(b, co.max(0)[:2]); top = hz[x0:x1, y0:y1].max()
            if m.any():                                            # shrink to the real surface at the rim
                q = p[m]; mn, mx = q[:, :2].min(0), q[:, :2].max(0); a = np.where(mn - a < c, mn, a); b = np.where(b - mx < c, mx, b)
            if top > HIGH - .12:                                   # goes on above the band: take the real height of that column
                k = (co[:, 0] >= a[0] - .02) & (co[:, 0] <= b[0] + .02) & (co[:, 1] >= a[1] - .02) & (co[:, 1] <= b[1] + .02); top = max(top, co[k][:, 2].max() if k.any() else top)
            z0 = max(0., co[:, 2].min()); d = np.maximum(b - a, .04); m2 = (a + b) / 2; res.append([m2[0], m2[1], (z0 + top) / 2, d[0], d[1], top - z0])
    for x0, x1, y0, y1 in rects(hang, 8, max(2, hang.sum() * .04)) if hang.any() else []:
        m = (ij[:, 0] >= x0) & (ij[:, 0] < x1) & (ij[:, 1] >= y0) & (ij[:, 1] < y1); q = p[m]; mn, mx = q.min(0), q.max(0)
        if mn[2] < 1.85: d = np.maximum(mx - mn, .04); res.append([*(mn + mx) / 2, *d])   # low enough for a head
    return res


def ghost(o, bx):
    """Square metres of box side at body height with nothing visible within 30 cm: that much invisible wall."""
    if not len(bx): return 0.
    g = .1; p = samples(o, .08, .1, 2.2); p = p[(p[:, 2] > .05) & (p[:, 2] < 2.2)]; lo = np.minimum(p.min(0) if len(p) else np.zeros(3), np.min([[b[i] - b[i + 3] / 2 for i in range(3)] for b in bx], 0)) - .6
    hi = np.maximum(p.max(0) if len(p) else np.zeros(3), np.max([[b[i] + b[i + 3] / 2 for i in range(3)] for b in bx], 0)) + .6; n = ((hi - lo) / g).astype(int) + 1
    if n.prod() > 6e7: return -1.
    v = np.zeros(n, bool); k = ((p - lo) / g).astype(int); v[k[:, 0], k[:, 1], k[:, 2]] = True
    for ax in range(3):
        for _ in range(3): q = np.moveaxis(v, ax, 0).copy(); w = q.copy(); w[1:] |= q[:-1]; w[:-1] |= q[1:]; v = np.moveaxis(w, 0, ax)
    bad = 0.
    for i, b in enumerate(bx):
        z = np.arange(max(.35, b[2] - b[5] / 2 + .02), min(1.8, b[2] + b[5] / 2), g)
        if not len(z): continue
        for ax in (0, 1):
            ot = 1 - ax; s = np.arange(b[ot] - b[ot + 3] / 2 + .03, b[ot] + b[ot + 3] / 2, g)
            if not len(s): continue
            for sg in (-1, 1):
                S, Z = np.meshgrid(s, z); q = np.zeros((S.size, 3)); q[:, ax] = b[ax] + sg * (b[ax + 3] / 2 + .005); q[:, ot] = S.ravel(); q[:, 2] = Z.ravel()
                free = np.ones(len(q), bool)
                for j, e in enumerate(bx):
                    if j != i: free &= ~((abs(q[:, 0] - e[0]) < e[3] / 2) & (abs(q[:, 1] - e[1]) < e[4] / 2) & (abs(q[:, 2] - e[2]) < e[5] / 2))
                k = ((q[free] - lo) / g).astype(int); bad += (~v[k[:, 0], k[:, 1], k[:, 2]]).sum() * g * g
    return float(bad)


def both(o):
    """Solid boxes, then the walked-on ones; -> (boxes, how many of them are steps). A low solid box that only repeats the treads is dropped."""
    bx = boxes(o); st, up = steps(o); g = (np.arange(12) + .5) / 12 - .5
    def part(b, by, low):                                          # share of the footprint of b under boxes that hold its top
        x, y = np.meshgrid(b[0] + g * b[3], b[1] + g * b[4]); on = np.zeros(x.shape, bool); top = b[2] + b[5] / 2
        for t in by:
            if t is not b and t[2] + t[5] / 2 >= top - low and t[2] - t[5] / 2 < top: on |= (abs(x - t[0]) <= t[3] / 2 + .02) & (abs(y - t[1]) <= t[4] / 2 + .02)
        return on.mean()
    flat = [b for b in bx if b[2] + b[5] / 2 <= CLIMB and b[2] - b[5] / 2 < .1 and part(b, st + up, .35) > .85 and part(b, st + up, .04) > .2 and max(t[5] for t in st + up) > b[5] - .06]
    bx = [b for b in bx if not any(b is f for f in flat)]; up = [b for b in up if part(b, bx, .03) < .8]; st = [b for b in st if part(b, [t for t in bx if min(t[3], t[4]) < 1.2], .03) < .9]   # the game drops wide filled boxes of halls you can enter, their floor stays
    return bx + up + st, len(st)


CUSTOM_BOXES = {
    'Land_BosphorusPylon': (
        [0.0, -8.45, 22.0, 2.7, 2.1, 44.0,
         0.0,  8.45, 22.0, 2.7, 2.1, 44.0,
         0.0,  0.0,  0.45, 4.1, 11.6, 0.9], 0),
    'Land_BridgeAnchorage': (
        [-8.45, 0.0, 2.82, 2.9, 12.2, 5.64,
          8.45, 0.0, 2.82, 2.9, 12.2, 5.64], 0),
    'Land_BridgePortalGantry': (
        [-7.58, 0.0, 3.2, 0.72, 0.84, 6.4,
          7.58, 0.0, 3.2, 0.72, 0.84, 6.4], 0),
}

if __name__ == '__main__':
    want = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    out = (os.environ.get('WORLDKIT_OUT') or os.path.abspath(W + '/../../../Assets/GRIDROAM/Resources/WorldKit')) + '/WK_Colliders.json'
    table = {m['n']: (m['b'], m.get('s', 0)) for m in json.load(open(out))['m']} if want and os.path.exists(out) else {}
    better = want[:1] == ['--better']; part = [int(x) for x in want[1:3]] if better else None; want = [] if better else want; log = []
    if better: table = {m['n']: (m['b'], m.get('s', 0)) for m in json.load(open(out))['m']}; out += '.part%d' % part[0]; change = {}
    for at, n in enumerate(wk.MODELS):
        if better and (at % part[1] != part[0] or n not in table or n.startswith(('City_', 'Land_AydosCastle')) or n in CUSTOM_BOXES): continue   # hand-made boxes
        if want and not any(n.startswith(x) for x in want): continue
        if n in CUSTOM_BOXES:
            table[n] = CUSTOM_BOXES[n]
            print('COL_CUSTOM', n, len(CUSTOM_BOXES[n][0]) // 6)
            continue
        if n.startswith(('Mall_', 'Pool_Deck', 'Home_Drawer', 'Home_Wardrobe', 'Home_Chest', 'Prop_StuntRamp', 'Item_', 'Tool_', 'Mod_', 'Road_', 'Interior_Ceiling', 'Interior_Window', 'Interior_Wall', 'Prop_PetBowl', 'Prop_WarningTriangle', 'Prop_TrashLitter', 'Prop_CrushedCan', 'Prop_Cardboard')): continue   # handheld, flush, or custom-collider pieces
        wk.clear(); o, _ = wk.make(n, only=0)[0]; b, k = both(o)
        if better:
            old = table[n][0]; old = [old[i:i + 6] for i in range(0, len(old), 6)]; g0, g1 = ghost(o, old), ghost(o, b)
            if g0 > .05 and g1 < g0 - .05: print('BETTER', n, f'{g0:.2f} -> {g1:.2f} m2, boxes {len(old)} -> {len(b)}'); change[n] = ([round(float(q), 3) for x in b for q in x], k)
            elif g0 > .3: print('STILL', n, f'{g0:.2f} (new {g1:.2f})')
            continue
        table[n] = ([round(float(q), 3) for x in b for q in x], k)
        print('COL', n, len(b), [round(float(q), 2) for q in o.dimensions])
    if better: table = change
    json.dump({'m': [{'n': n, 'b': table[n][0], 's': table[n][1]} for n in sorted(table)]}, open(out, 'w'), separators=(',', ':'))
