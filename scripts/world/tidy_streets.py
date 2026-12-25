#!/usr/bin/env python3
"""Cleans the street map once, offline: one street per road, ends that meet, nothing loose in the grass, no house on asphalt.

tidy_streets.py <raw layout.json> <out.json> [aerial folder of the "aerial" bot] [preview.png]
The aerial pictures (160 m tiles) say where a street may be extended: over grass and asphalt only.
"""
import json, math, os, re, sys, collections
RAW, OUT = sys.argv[1:3]
AIR = sys.argv[3] if len(sys.argv) > 3 else None
PNG = sys.argv[4] if len(sys.argv) > 4 else None
WEST = -465.0
CX, CZ, RX, RZ = -275.0, 0.0, 845.0, 540.0
# Roads that are not in the map file come from the game's own list (IslandRoads.cs): (ax, az, bx, bz, width)
SRC = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/GRIDROAM/Scripts/World/IslandRoads.cs')
FIXED = [tuple(float(v) for v in m) for m in re.findall(r'new Road\(' + r',\s*'.join([r'\s*(-?[\d.]+)f'] * 5), open(SRC, encoding='utf-8').read())]

def coast(x, z):
    dx, dz = x - CX, z - CZ; a = math.atan2(dz, dx); o = math.sin(a*3+.4)*9 + math.cos(a*5-.7)*5
    rx, rz = RX+o, RZ+o*.65; nx, nz = abs(dx)/rx, abs(dz)/rz
    return ((nx**2.5+nz**2.5)**.4-1)*(rz+(rx-rz)*(nx/(nx+nz+1e-4)))
def cove(x, z): return math.hypot(max(abs(x+394)-38, 0), max(abs(z+390.5)-26.3, 0))

class Road:
    def __init__(s, name, ax, az, bx, bz, w, typ, fixed=False): s.name, s.a, s.b, s.w, s.typ, s.fixed = name, (ax, az), (bx, bz), w, typ, fixed
    @property
    def L(s): return math.hypot(s.b[0]-s.a[0], s.b[1]-s.a[1])
    @property
    def d(s): L = s.L or 1; return ((s.b[0]-s.a[0])/L, (s.b[1]-s.a[1])/L)
    def at(s, t): d = s.d; return (s.a[0]+d[0]*t, s.a[1]+d[1]*t)
    def proj(s, p): d = s.d; v = (p[0]-s.a[0], p[1]-s.a[1]); return v[0]*d[0]+v[1]*d[1], -v[0]*d[1]+v[1]*d[0]
    def dist(s, p): t, _ = s.proj(p); q = s.at(min(max(t, 0), s.L)); return math.hypot(p[0]-q[0], p[1]-q[1])
def angle(a, b): return math.degrees(math.acos(min(1, abs(a.d[0]*b.d[0]+a.d[1]*b.d[1]))))
def cross(p, d, r):
    """Distance along p+d*t to the centre line of r, and where on r; None when parallel."""
    e = r.d; k = d[0]*e[1]-d[1]*e[0]
    if abs(k) < .2: return None
    v = (r.a[0]-p[0], r.a[1]-p[1]); return (v[0]*e[1]-v[1]*e[0])/k, (v[0]*d[1]-v[1]*d[0])/k

raw = json.load(open(RAW)); roads = [Road('', *f, 0, True) for f in FIXED]; old = []
for s in raw['segments']:
    if min(s['x0'], s['x1']) < WEST or coast(s['x0'], s['z0']) > -30 or coast(s['x1'], s['z1']) > -30: continue
    r = Road(s['name'], s['x0'], s['z0'], s['x1'], s['z1'], s['width'], s['roadType']); n = max(1, int(r.L)); run = []
    for i in range(n+2):
        free = i <= n and cove(*r.at(r.L*i/n)) > r.w*.5+3.5
        if free: run.append(r.at(r.L*i/n))
        elif len(run) > 8: old.append(Road(r.name, *run[0], *run[-1], r.w, r.typ)); run = []
        else: run = []

# --- what stands on the ground -------------------------------------------------------------
tiles = {}
if AIR:
    from PIL import Image
    for f in os.listdir(AIR):
        x, z = map(int, f[:-4].split('_')); tiles[x, z] = Image.open(os.path.join(AIR, f)).convert('RGB').resize((160, 160), Image.BOX).load()
def ground(x, z):
    """g grass, a asphalt, s something else, ? not photographed."""
    tx = round((x+920)/160)*160-920; tz = round((z+360)/160)*160-360; t = tiles.get((tx, tz))
    if t is None: return '?'
    r, g, b = t[min(159, max(0, int(x-tx+80))), min(159, max(0, int(80-(z-tz))))]
    if g > b+14 and g > r-14: return 'g'
    return 'a' if max(r, g, b) < 92 and max(r, g, b)-min(r, g, b) < 24 else 's'
def clear(p, q, w, skip):
    L = math.hypot(q[0]-p[0], q[1]-p[1]); bad = 0; n = 0
    if L < .5: return True
    d = ((q[0]-p[0])/L, (q[1]-p[1])/L)
    for i in range(1, int(L)):
        for k in range(-int(w/2+1), int(w/2+2)):
            x, z = p[0]+d[0]*i-d[1]*k, p[1]+d[1]*i+d[0]*k
            if any(r.dist((x, z)) < r.w/2+3.8 for r in skip): continue
            n += 1; bad += ground(x, z) == 's'
    return bad <= n*.03

# --- 1. one street per road: the smaller of two that run on top of each other goes ----------
kept = list(roads)
for r in sorted(old, key=lambda r: (r.typ != 0, r.typ == 3, -r.L)):
    n = max(2, int(r.L)); run = []; out = []
    near = [k for k in kept if angle(k, r) < 20 and min(k.dist(r.a), k.dist(r.b), k.dist(r.at(r.L/2)), r.dist(k.a), r.dist(k.b)) < 16]
    for i in range(n+2):
        ok = False
        if i <= n:
            p = r.at(r.L*i/n); ok = True
            for k in near:
                t, lat = k.proj(p)
                if 1.5 < t < k.L-1.5 and abs(lat) < (k.w+r.w)/2+3.2: ok = False; break
        if ok: run.append(p)
        else:
            if len(run) > 1: out.append((run[0], run[-1]))
            run = []
    for a, b in out:
        q = Road(r.name, *a, *b, r.w, r.typ)
        if q.L >= (4 if q.L > r.L-1.5 else 12): kept.append(q)
roads = kept

# --- 2. ends that nearly meet, meet; ends that stick out are cut back ------------------------
def touching(r, p, me=.7): return [k for k in roads if k is not r and k.dist(p) < me]
def settle(reach):
    done = 0
    for r in roads:
        if r.fixed: continue
        for end in (0, 1):
            p = r.b if end else r.a; o = r.a if end else r.b
            if touching(r, p): continue
            L = r.L; d = ((p[0]-o[0])/L, (p[1]-o[1])/L); best = None
            for k in roads:
                if k is r: continue
                c = cross(p, d, k)
                if c and -min(14, L-12) < c[0] < reach and -1 < c[1] < k.L+1:
                    q = (p[0]+d[0]*c[0], p[1]+d[1]*c[0])
                    if c[0] > 6 and not clear(p, q, r.w, [r, k]): continue
                    cost = abs(c[0])*(1 if c[0] >= 0 else .8)
                    if best is None or cost < best[0]: best = (cost, q)
                t, lat = k.proj(p); t = min(max(t, 0), k.L); q = k.at(t); D = math.hypot(q[0]-p[0], q[1]-p[1])
                if D < min(reach, 14) and (best is None or D*1.6+2 < best[0]):
                    v = Road('', *o, *q, 1, 0)
                    if angle(v, r) < 24 and v.d[0]*d[0]+v.d[1]*d[1] > 0: best = (D*1.6+2, q)
            if best:
                if end: r.b = best[1]
                else: r.a = best[1]
                done += 1
    return done
moved = settle(12)+settle(30)+settle(60)

# --- 3. nothing loose: dead stubs and streets without a way in go ----------------------------
def knots(r):
    """Places along r where another road meets it."""
    t = []
    for k in roads:
        if k is r: continue
        c = cross(r.a, r.d, k)
        if c and -.7 < c[0] < r.L+.7 and -.7 < c[1] < k.L+.7: t.append(c[0]); continue
        for p in (k.a, k.b):
            if r.dist(p) < .8: t.append(min(max(r.proj(p)[0], 0), r.L))
        for q, v in ((r.a, 0), (r.b, r.L)):
            if k.dist(q) < .8: t.append(v)
    return sorted(t)
dropped = 0
def prune():
    global roads, dropped
    for _ in range(12):
        before = len(roads)
        group = {id(r): i for i, r in enumerate(roads)}
        def find(i):
            while link[i] != i: i = link[i]
            return i
        link = list(range(len(roads))); index = {id(r): i for i, r in enumerate(roads)}
        for i, r in enumerate(roads):
            for j in range(i):
                k = roads[j]; c = cross(r.a, r.d, k)
                if (c and -.8 < c[0] < r.L+.8 and -.8 < c[1] < k.L+.8) or min(r.dist(k.a), r.dist(k.b), k.dist(r.a), k.dist(r.b)) < .9: link[find(i)] = find(j)
        size = collections.Counter(find(i) for i in range(len(roads))); main = size.most_common(1)[0][0]
        keep = []
        for i, r in enumerate(roads):
            if r.fixed: keep.append(r); continue
            if find(i) != main: dropped += 1; continue
            t = knots(r)
            if not t or (r.L < 26 and (t[0] > 2 and t[-1] >= r.L-2 or t[-1] < r.L-2 and t[0] <= 2)): dropped += 1; continue
            if t[0] > 1 and t[0] < 16: r.a = r.at(t[0]); t = [v-t[0] for v in t]
            if r.L-t[-1] > 1 and r.L-t[-1] < 16: r.b = r.at(t[-1])
            keep.append(r)
        roads = keep
        if len(roads) == before: break
prune()
# A dead end that leads to no house leads nowhere.
while True:
    idle = [r for r in roads if not r.fixed and not (touching(r, r.a, 1) and touching(r, r.b, 1))
            and sum(r.dist((h['x'], h['z'])) < r.w/2+16 for h in raw['buildings']) < 3]
    if not idle: break
    dropped += len(idle); roads = [r for r in roads if r not in idle]; prune()

# --- 4. houses step off the asphalt -----------------------------------------------------------
def corners(b, x, z, m):
    a = math.radians(b['yaw']); c, s = math.cos(a), math.sin(a)
    for u in (-1, -.5, 0, .5, 1):
        for v in (-1, -.5, 0, .5, 1):
            X, Z = u*(b['w']/2+m), v*(b['d']/2+m); yield x+c*X+s*Z, z-s*X+c*Z
def on_road(b, x, z): return any(k.dist((x, z)) < k.w/2+16 and any(k.dist(p) < k.w/2+2.6 for p in corners(b, x, z, 0)) for k in roads)
def hits(b, x, z, others): return any(math.hypot(o['x']-x, o['z']-z) < (math.hypot(b['w'], b['d'])+math.hypot(o['w'], o['d']))/2+.8 for o in others if o is not b)
houses = [b for b in raw['buildings'] if b['x']-max(b['w'], b['d'])/2 >= WEST and coast(b['x'], b['z']) <= -30]; good = []; shifted = lost = lonely = 0
for b in houses:
    if min(k.dist((b['x'], b['z']))-k.w/2 for k in roads) > 24: lonely += 1; continue
    if on_road(b, b['x'], b['z']):
        for step in [q*.5 for q in range(1, 25)]:
            spot = next(((x, z) for x, z in ((b['x']+math.cos(h)*step, b['z']+math.sin(h)*step) for h in [math.radians(15*i) for i in range(24)])
                         if not on_road(b, x, z) and not hits(b, x, z, houses) and ground(x, z) in 'g?'), None)
            if spot: break
        if not spot: lost += 1; continue
        b['x'], b['z'] = round(spot[0], 2), round(spot[1], 2); shifted += 1
    good.append(b)

mine = [r for r in roads if not r.fixed]
raw['segments'] = [dict(name=r.name, x0=round(r.a[0], 2), z0=round(r.a[1], 2), x1=round(r.b[0], 2), z1=round(r.b[1], 2), width=r.w, isMajor=r.typ <= 2, roadType=r.typ) for r in mine]
raw['buildings'] = good
longest = {}
for r in mine:
    if r.name not in longest or r.L > longest[r.name].L: longest[r.name] = r
signs = []
for s in raw['streetSigns']:
    r = longest.get(s['name'])
    if r is None: continue
    d = r.d; o = r.w/2+1.2
    spots = [(p[0]-d[1]*o*k, p[1]+d[0]*o*k) for t in (.5, .4, .6, .3, .7, .2, .8) for k in (1, -1) for p in [r.at(r.L*t)]]
    q = next((q for q in spots if all(k.dist(q) > k.w/2+.8 for k in roads)), spots[0])
    s.update(x=round(q[0], 2), z=round(q[1], 2), yaw=round(math.degrees(math.atan2(d[0], d[1])), 1)); signs.append(s)
raw['streetSigns'] = signs
raw['citizenRoutes'] = [c for c in raw['citizenRoutes'] if any(k.dist((c['ax'], c['az'])) < 9 and k.dist((c['bx'], c['bz'])) < 9 for k in mine)]
json.dump(raw, open(OUT, 'w'), ensure_ascii=False, separators=(',', ':'))
print(f'{len(old)} streets on the island -> {len(mine)}; {moved} ends joined, {dropped} loose pieces out; houses {len(houses)} -> {len(good)} ({shifted} moved, {lost} had no room, {lonely} without a street); signs {len(signs)}, walks {len(raw["citizenRoutes"])}')
if PNG:
    from PIL import ImageDraw
    k = 2; X0, Z1 = -500, 460; im = Image.new('RGB', (960*k, 900*k), (70, 90, 60)); D = ImageDraw.Draw(im); P = lambda p: ((p[0]-X0)*k, (Z1-p[1])*k)
    for b in good: D.polygon([P(q) for q in (lambda c: [c[0], c[4], c[24], c[20]])(list(corners(b, b['x'], b['z'], 0)))], fill=(190, 120, 100))
    for r in roads: D.line([P(r.a), P(r.b)], fill=(40, 40, 40) if r.fixed else [(120, 60, 160), (60, 60, 160), (40, 110, 140), (90, 90, 90)][r.typ], width=int(r.w*k))
    for r in mine:
        for p in (r.a, r.b):
            if not touching(r, p, 1): x, y = P(p); D.ellipse([x-6, y-6, x+6, y+6], fill=(255, 60, 40))
    im.save(PNG)
