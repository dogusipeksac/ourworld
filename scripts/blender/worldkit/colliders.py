"""Simple collision boxes for every WorldKit model -> Resources/WorldKit/WK_Colliders.json (read by UniversalColliderCoverage).
Blender -b --factory-startup --python scripts/blender/worldkit/colliders.py
Only the body-height band counts (0.28-2.0 m), so nobody bumps into a roof, a beam or a kerb; closed volumes are filled.
Boxes are in Blender axes: x, y, z centre and size; the game maps them to parent local (x, z, y)."""
import glob, importlib, json, math, os, sys
W = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, W)
import bpy, numpy as np
import wk
for f in sorted(glob.glob(W + '/*.py')):
    n = os.path.basename(f)[:-3]
    if n not in ('wk', 'export', 'preview', 'world_docs', 'colliders'): importlib.import_module(n)
LOW, HIGH, MAX = .28, 2.0, 12


def samples(o, step):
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


def boxes(o):
    me = o.data; co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
    dim = co.max(0) - co.min(0); size = max(dim[0], dim[1])
    if dim[2] < .12 or max(dim) < .25: return []
    c = min(.5, max(.07, size / 40)); p = samples(o, c * .6); p = p[(p[:, 2] >= LOW - .02) & (p[:, 2] <= HIGH)]
    if len(p) == 0:      # low things (bench rail, planter, kerb stone): one box when they are more than a step high
        return [[*(co.max(0) + co.min(0)) / 2, *dim]] if dim[2] > .2 and co[:, 2].min() < .3 else []
    lo = co.min(0)[:2] - 1.5 * c; ij = ((p[:, :2] - lo) / c).astype(int); nx, ny = ((co.max(0)[:2] - lo) / c).astype(int) + 3
    occ = np.zeros((nx, ny), bool); occ[ij[:, 0], ij[:, 1]] = True
    out = np.zeros_like(occ); st = [(0, 0)]; out[0, 0] = True      # fill closed volumes
    while st:
        x, y = st.pop()
        for a, b in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= a < nx and 0 <= b < ny and not out[a, b] and not occ[a, b]: out[a, b] = True; st.append((a, b))
    solid = ~out; total = solid.sum(); hz = np.zeros((nx, ny)); np.maximum.at(hz, (ij[:, 0], ij[:, 1]), p[:, 2])
    hz[solid & (hz == 0)] = HIGH                                   # inside of a closed volume whose top is above the band
    if size < 1.6 and total * c * c > .55 * dim[0] * dim[1]:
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
    return res


if __name__ == '__main__':
    want = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    out = (os.environ.get('WORLDKIT_OUT') or os.path.abspath(W + '/../../../Assets/GRIDROAM/Resources/WorldKit')) + '/WK_Colliders.json'
    table = {m['n']: m['b'] for m in json.load(open(out))['m']} if want and os.path.exists(out) else {}
    for n in wk.MODELS:
        if want and not any(n.startswith(x) for x in want): continue
        if n.startswith(('Mall_', 'Pool_Deck', 'Home_Drawer', 'Home_Wardrobe', 'Home_Chest', 'Prop_StuntRamp')): continue   # the game code gives these their own boxes
        wk.clear(); o, _ = wk.make(n, only=0)[0]; b = boxes(o); table[n] = [round(float(q), 3) for x in b for q in x]
        print('COL', n, len(b), [round(float(q), 2) for q in o.dimensions])
    json.dump({'m': [{'n': n, 'b': table[n]} for n in sorted(table)]}, open(out, 'w'), separators=(',', ':'))
