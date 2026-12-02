"""Realistic, seamless 'kilit parke' sidewalk paver textures (albedo + OpenGL normal).

Run headless (Blender ships numpy):
  /Applications/Blender.app/Contents/MacOS/Blender -b -P scripts/blender/generate_kilit_parke_textures.py -- <out_dir> [preview.png]

Writes hamidiye_kilitparke_red_albedo.png / _normal.png into <out_dir>.
One tile = 90-degree herringbone of 2:1 pavers (~20 x 10 cm at the 0.42 uv/m sidewalk scale).
Weathered look: muted grey/terracotta mix, per-paver tone + tilt, sandy dirty joints,
rounded/chipped edges, gum spots and soft grime blotches. Everything wraps seamlessly.
"""
import sys
import os
import numpy as np
import bpy

RES = 1024
TILE_CM = 238.0                # 1 / 0.42 uv per metre
JOINT = 0.30                   # half joint width (cm)
BEVEL = 0.75                   # chamfer width (cm)
rng = np.random.default_rng(20261130)


def periodic_noise(res, cells, seed):
    g = np.random.default_rng(seed).random((cells, cells))
    t = np.arange(res) / res * cells
    i0 = np.floor(t).astype(int)
    f = t - i0
    f = f * f * (3 - 2 * f)
    i1 = (i0 + 1) % cells
    i0 %= cells
    a = g[np.ix_(i0, i0)]
    b = g[np.ix_(i0, i1)]
    c = g[np.ix_(i1, i0)]
    d = g[np.ix_(i1, i1)]
    fx = f[None, :]
    fy = f[:, None]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def fbm(res, base_cells, octaves, seed, gain=0.5):
    out = np.zeros((res, res))
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        out += periodic_noise(res, base_cells * (2 ** o), seed + o * 101) * amp
        tot += amp
        amp *= gain
    return out / tot


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


# ---- paver layout: 90 deg herringbone, 2:1 pavers on a 24x24 half-paver grid ----
CELLS = 24                     # must be a multiple of 4 for a seamless repeat
CELL = TILE_CM / CELLS         # ~9.9 cm
py, px = np.mgrid[0:RES, 0:RES].astype(np.float64)
cu = (px + 0.5) / RES * CELLS
cv = (py + 0.5) / RES * CELLS
ci = np.floor(cu).astype(int)
cj = np.floor(cv).astype(int)
s4 = (ci - cj) % 4
horiz = s4 <= 1
ai = np.where(s4 == 1, ci - 1, ci)
aj = np.where(s4 == 2, cj - 1, cj)
# local coords inside the paver (cell units): horizontal 2x1, vertical 1x2
lx = np.where(horiz, cu - ai, cu - ci)
ly = np.where(horiz, cv - cj, cv - aj)
sx = np.where(horiz, 2.0, 1.0)
sy = np.where(horiz, 1.0, 2.0)
pid = (aj % CELLS) * CELLS + (ai % CELLS) + np.where(horiz, 0, CELLS * CELLS)
n_pavers = 2 * CELLS * CELLS
lu = lx / sx
lv = ly / sy

# per-paver random attributes
p_tone = rng.normal(0.0, 1.0, n_pavers)
p_red = rng.random(n_pavers) < 0.18
p_tilt_u = rng.normal(0, 0.06, n_pavers)
p_tilt_v = rng.normal(0, 0.06, n_pavers)
p_sink = rng.normal(0, 0.05, n_pavers)
p_round = rng.uniform(0.35, 1.1, n_pavers)
p_dirty = rng.random(n_pavers)

# rounded-rectangle signed distance (cm, positive inside)
hx = sx * CELL * 0.5 - JOINT
hy = sy * CELL * 0.5 - JOINT
qx = np.abs((lu - 0.5) * sx * CELL)
qy = np.abs((lv - 0.5) * sy * CELL)
r = p_round[pid]
dx = qx - (hx - r)
dy = qy - (hy - r)
outside = np.hypot(np.maximum(dx, 0), np.maximum(dy, 0)) + np.minimum(np.maximum(dx, dy), 0)
sd = r - outside  # >0 inside paver

# chipped corners / edges: erode edge with noise
chip = fbm(RES, 64, 2, 77) - 0.5
sd_chip = sd - np.maximum(chip - 0.12, 0) * 1.1

paver = smoothstep(0.0, 0.25, sd_chip)                 # coverage mask
bevel = smoothstep(0.0, BEVEL, sd_chip)                # chamfer profile

# ---- height --------------------------------------------------------------
grain = fbm(RES, 128, 3, 11)
macro = fbm(RES, 4, 4, 23)
tilt = p_tilt_u[pid] * (lu - 0.5) + p_tilt_v[pid] * (lv - 0.5) + p_sink[pid]
height = bevel * (1.0 + tilt) + (grain - 0.5) * 0.05 * paver
height += (1 - paver) * (fbm(RES, 96, 2, 31) - 0.5) * 0.15  # sand in joints

# ---- albedo (sRGB, 0..1) -------------------------------------------------
grey = np.array([0.56, 0.55, 0.53])
grey_alt = np.array([0.61, 0.60, 0.575])
terra = np.array([0.50, 0.36, 0.30])
base = np.where(p_red[pid][..., None], terra, np.where((p_tone[pid] > 0.6)[..., None], grey_alt, grey))
tone = 1.0 + p_tone[pid] * 0.045
hue = rng.normal(0, 0.004, (n_pavers, 3))[pid]
alb = base * tone[..., None] + hue

# concrete aggregate speckle
speck = fbm(RES, 256, 2, 41)
alb *= (0.90 + speck * 0.20)[..., None]
fine = np.random.default_rng(5).random((RES, RES))
alb *= (0.97 + fine * 0.06)[..., None]

# large-scale discoloration / grime
alb *= (0.84 + macro * 0.26)[..., None]
grime = smoothstep(0.55, 0.80, fbm(RES, 6, 4, 57))
alb = alb * (1 - grime[..., None] * 0.22) + np.array([0.20, 0.18, 0.15]) * grime[..., None] * 0.10

# dirt accumulating near edges, more on "dirty" pavers
edge_dirt = (1 - smoothstep(0.2, 2.2, sd)) * (0.35 + 0.65 * p_dirty[pid])
alb *= (1 - edge_dirt * 0.22)[..., None]

# worn, slightly lighter top surface on raised pavers
alb *= (1 + np.clip(tilt, -0.1, 0.1) * 0.6)[..., None]

# joints: dark sandy dirt with a hint of moss
joint_col = np.array([0.36, 0.33, 0.29]) * (0.8 + fbm(RES, 128, 2, 61) * 0.45)[..., None]
moss = smoothstep(0.68, 0.85, fbm(RES, 12, 3, 63))
joint_col = joint_col * (1 - moss[..., None] * 0.5) + np.array([0.20, 0.24, 0.13]) * moss[..., None] * 0.5
alb = alb * paver[..., None] + joint_col * (1 - paver[..., None])

# gum spots and small oil stains (wrap-aware)
def stamp_spots(img, count, rmin, rmax, col, strength, seed):
    g = np.random.default_rng(seed)
    for _ in range(count):
        cx, cy = g.random() * RES, g.random() * RES
        rad = g.uniform(rmin, rmax)
        ddx = np.abs(px - cx)
        ddy = np.abs(py - cy)
        ddx = np.minimum(ddx, RES - ddx)
        ddy = np.minimum(ddy, RES - ddy)
        d = np.hypot(ddx, ddy * g.uniform(0.7, 1.3))
        m = (1 - smoothstep(rad * 0.6, rad, d)) * strength * g.uniform(0.6, 1.0)
        img[:] = img * (1 - m[..., None]) + np.array(col) * m[..., None]

stamp_spots(alb, 26, 2.0, 4.5, [0.22, 0.21, 0.20], 0.75, 91)     # gum
stamp_spots(alb, 7, 18, 46, [0.16, 0.15, 0.14], 0.28, 93)        # oil / water marks

alb = np.clip(alb, 0, 1)

# ---- normal (OpenGL, +Y up) ---------------------------------------------
strength = 7.0
gx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
gy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5 * strength
nz = np.ones_like(gx)
nx, ny = -gx, gy  # image rows grow downward in numpy; Blender writes bottom-up below
inv = 1 / np.sqrt(nx * nx + ny * ny + nz * nz)
nrm = np.stack([nx * inv, ny * inv, nz * inv], axis=-1) * 0.5 + 0.5


def save(arr, path):
    h, w, _ = arr.shape
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    img.colorspace_settings.name = "Non-Color"
    rgba = np.concatenate([arr, np.ones((h, w, 1))], axis=-1)
    img.pixels.foreach_set(np.flipud(rgba).astype(np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
out_dir = args[0] if args else os.getcwd()
os.makedirs(out_dir, exist_ok=True)
save(alb, os.path.join(out_dir, "hamidiye_kilitparke_red_albedo.png"))
save(nrm, os.path.join(out_dir, "hamidiye_kilitparke_red_normal.png"))

if len(args) > 1:
    # simple lit 2x2 preview to judge tiling + relief
    L = np.array([-0.45, 0.55, 0.70])
    L /= np.linalg.norm(L)
    n = nrm * 2 - 1
    lit = np.clip((n * L).sum(-1), 0, 1) * 0.85 + 0.25
    shaded = np.clip(alb * lit[..., None], 0, 1)
    tiled = np.tile(shaded, (2, 2, 1))[::2, ::2]
    save(tiled, args[1])
print("KILIT_PARKE_DONE", out_dir)
