"""Residential window atlas + weathered plaster detail textures.

Run headless (Blender ships numpy):
  /Applications/Blender.app/Contents/MacOS/Blender -b -P scripts/blender/generate_facade_textures.py -- <out_dir> [preview.png]

Outputs (1024 px):
  facade_window_atlas_albedo.png    2x2 window variants (512 px cell = one 1.38 m window)
  facade_window_atlas_normal.png    OpenGL normal (frame raised, glass recessed, shutter slats)
  facade_window_atlas_emission.png  night interior glow mask (frames/shutters black)
  facade_plaster_weathered_albedo.png  seamless ~4.2 m stucco detail, near-neutral, tinted by material colour

Cells (u, v from bottom-left):  0 = (0,0) white PVC + lace curtains
                                 1 = (1,0) white PVC + roller shutter half down
                                 2 = (0,1) white PVC, bare glass, sky reflection
                                 3 = (1,1) bronze aluminium + heavy drapes
"""
import sys
import os
import numpy as np
import bpy

RES = 1024
C = 512
rng = np.random.default_rng(1130)


def periodic_noise(res_y, res_x, cy, cx, seed):
    g = np.random.default_rng(seed).random((cy, cx))
    ty = np.arange(res_y) / res_y * cy
    tx = np.arange(res_x) / res_x * cx
    iy0 = np.floor(ty).astype(int); fy = ty - iy0; fy = fy * fy * (3 - 2 * fy)
    ix0 = np.floor(tx).astype(int); fx = tx - ix0; fx = fx * fx * (3 - 2 * fx)
    iy1 = (iy0 + 1) % cy; iy0 %= cy
    ix1 = (ix0 + 1) % cx; ix0 %= cx
    a = g[np.ix_(iy0, ix0)]; b = g[np.ix_(iy0, ix1)]
    c = g[np.ix_(iy1, ix0)]; d = g[np.ix_(iy1, ix1)]
    fx = fx[None, :]; fy = fy[:, None]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def fbm(ry, rx, cy, cx, octaves, seed, gain=0.5):
    out = np.zeros((ry, rx)); amp = 1.0; tot = 0.0
    for o in range(octaves):
        out += periodic_noise(ry, rx, cy * 2 ** o, cx * 2 ** o, seed + 17 * o) * amp
        tot += amp; amp *= gain
    return out / tot


def ss(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def box(x, y, x0, y0, x1, y1, soft=1.5):
    """Soft rectangle mask in pixel space (y measured from cell top)."""
    return ss(x0 - soft, x0 + soft, x) * (1 - ss(x1 - soft, x1 + soft, x)) * \
        ss(y0 - soft, y0 + soft, y) * (1 - ss(y1 - soft, y1 + soft, y))


yy, xx = np.mgrid[0:C, 0:C].astype(np.float64)   # y = 0 at cell TOP


def glass_layer(seed, tint=(0.0, 0.0, 0.0)):
    """Daytime glass: sky reflection gradient over a dark interior with faint furniture."""
    t = yy / C
    sky = np.stack([0.50 - 0.18 * t, 0.57 - 0.20 * t, 0.64 - 0.20 * t], -1)
    interior = np.array([0.10, 0.10, 0.11]) * (0.75 + 0.6 * fbm(C, C, 3, 3, 3, seed))[..., None]
    refl = 0.55 - 0.35 * t + (fbm(C, C, 2, 6, 3, seed + 3) - 0.5) * 0.25
    # soft diagonal highlight streak
    diag = np.exp(-((xx - yy * 0.6 - C * 0.25) / 40.0) ** 2) * 0.18
    refl = np.clip(refl + diag, 0, 1)
    col = interior * (1 - refl[..., None]) + sky * refl[..., None]
    return np.clip(col + np.array(tint), 0, 1)


def curtain(x0, x1, base, folds, sheer, seed):
    """Vertical folded curtain colour + coverage between x0..x1 (pixels)."""
    w = max(x1 - x0, 1)
    phase = (xx - x0) / w * folds * 2 * np.pi
    shade = 0.88 + 0.12 * np.sin(phase + 0.7 * np.sin(yy / 90.0 + seed))
    col = np.array(base)[None, None, :] * shade[..., None]
    if sheer:  # lace: tiny periodic pattern
        lace = 0.965 + 0.035 * (np.sin(xx * 0.9) * np.sin(yy * 0.9) > 0.3)
        col = col * lace[..., None]
    cov = box(xx, yy, x0, -10, x1, C + 10, soft=6)
    return col, cov


def build_cell(kind):
    alb = np.zeros((C, C, 3)); hgt = np.zeros((C, C)); emi = np.zeros((C, C))
    reveal = 10                       # dark gap to plaster
    fw = 30                           # outer frame width
    if kind == 3:
        frame_col = np.array([0.30, 0.22, 0.16])
    else:
        frame_col = np.array([0.90, 0.89, 0.86])
    frame_col = frame_col * (0.96 + 0.06 * fbm(C, C, 8, 8, 2, 40 + kind))[..., None]

    # whole quad starts as frame
    alb[:] = frame_col
    hgt[:] = 1.0
    # reveal shadow (outer ring) — darker at top/left to fake recess depth
    ring = 1 - box(xx, yy, reveal, reveal, C - reveal, C - reveal, soft=3)
    shadow_tint = np.array([0.28, 0.27, 0.25])
    alb = alb * (1 - ring[..., None]) + shadow_tint * ring[..., None]
    hgt = hgt * (1 - ring) + 0.3 * ring

    top = reveal + fw
    if kind == 1:  # roller shutter box + slats
        box_h = 70
        sb = box(xx, yy, reveal, reveal, C - reveal, reveal + box_h, soft=2)
        alb = alb * (1 - sb[..., None]) + np.array([0.86, 0.84, 0.79]) * sb[..., None]
        top = reveal + box_h + 16

    # pane layout
    inner_x0, inner_x1 = reveal + fw, C - reveal - fw
    inner_y0, inner_y1 = top, C - reveal - fw - 6
    mull = 22
    panes = []
    if kind == 3:
        third = (inner_x1 - inner_x0) / 3
        for k in range(3):
            panes.append((inner_x0 + k * third + (mull / 2 if k else 0), inner_y0,
                          inner_x0 + (k + 1) * third - (mull / 2 if k < 2 else 0), inner_y1))
    else:
        mid = (inner_x0 + inner_x1) / 2
        panes = [(inner_x0, inner_y0, mid - mull / 2, inner_y1), (mid + mull / 2, inner_y0, inner_x1, inner_y1)]

    glass = glass_layer(70 + kind)
    for (x0, y0, x1, y1) in panes:
        # sash bevel: slightly darker inner edge line
        m = box(xx, yy, x0, y0, x1, y1, soft=1.2)
        edge = m * (1 - box(xx, yy, x0 + 5, y0 + 5, x1 - 5, y1 - 5, soft=1.5))
        g = glass.copy()
        e = np.full((C, C), 0.55) * (0.8 + 0.4 * fbm(C, C, 2, 2, 2, kind * 9 + int(x0)))
        if kind == 0:   # lace curtains, gathered to the sides
            w = x1 - x0
            for cx0, cx1 in ((x0, x0 + w * 0.62), (x1 - w * 0.30, x1)):
                ccol, cov = curtain(cx0, cx1, (0.86, 0.83, 0.74), 7, True, x0)
                cov = cov * 0.82
                g = g * (1 - cov[..., None]) + ccol * cov[..., None]
                e = e * (1 - cov) + 0.95 * cov
        elif kind == 1:  # sheer curtain behind, shutter slats down to ~45% of the pane
            ccol, cov = curtain(x0, x1, (0.88, 0.86, 0.80), 10, True, 3)
            cov = cov * 0.55
            g = g * (1 - cov[..., None]) + ccol * cov[..., None]
            e = e * (1 - cov) + 0.9 * cov
            stop = y0 + (y1 - y0) * 0.45
            sl = box(xx, yy, x0 - 3, y0 - 20, x1 + 3, stop, soft=1.5)
            slat = 0.80 + 0.14 * (np.sin((yy - y0) / 13.0 * 2 * np.pi) > -0.6)
            scol = np.array([0.84, 0.82, 0.77]) * slat[..., None]
            g = g * (1 - sl[..., None]) + scol * sl[..., None]
            e = e * (1 - sl)
            hgt = hgt * (1 - sl) + (0.55 + 0.1 * (slat - 0.8) / 0.14) * sl
        elif kind == 3:  # heavy drapes, partially open
            ccol, cov = curtain(x0, x0 + (x1 - x0) * 0.75, (0.42, 0.20, 0.17), 5, False, x0)
            g = g * (1 - cov[..., None]) + ccol * cov[..., None]
            e = e * (1 - cov) + 0.75 * cov
        alb = alb * (1 - m[..., None]) + g * m[..., None]
        alb = alb * (1 - edge[..., None] * 0.25)
        emi = emi * (1 - m) + e * m
        hgt = np.where(m > 0.5, np.minimum(hgt, 0.15 + 0.1 * (kind == 1)), hgt)
        if kind == 1:
            hgt = np.where((m > 0.5) & (yy < y0 + (y1 - y0) * 0.45), 0.55, hgt)

    # handle on the right sash
    if kind != 3:
        hx = (inner_x0 + inner_x1) / 2 + mull / 2 + 8
        hy = (inner_y0 + inner_y1) / 2
        hd = box(xx, yy, hx - 4, hy - 26, hx + 4, hy + 6, soft=1)
        alb = alb * (1 - hd[..., None]) + np.array([0.78, 0.78, 0.76]) * hd[..., None]
        hgt = np.maximum(hgt, hd * 1.15)

    # weathering: dirt in lower frame + streaks from corners
    dirt = ss(C * 0.84, C, yy) * 0.12 + (fbm(C, C, 6, 6, 3, 90 + kind) - 0.5) * 0.06
    streak = ss(0.6, 0.8, fbm(C, C, 1, 24, 2, 95 + kind)) * ss(C * 0.86, C, yy) * 0.05
    alb = alb * (1 - np.clip(dirt + streak, 0, 0.4)[..., None])
    return np.clip(alb, 0, 1), hgt, np.clip(emi, 0, 1)


def to_normal(h, strength):
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength
    gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength
    nx, ny, nz = -gx, gy, np.ones_like(gx)
    inv = 1 / np.sqrt(nx * nx + ny * ny + nz * nz)
    return np.stack([nx * inv, ny * inv, nz * inv], -1) * 0.5 + 0.5


# atlas assembly (numpy rows top->bottom; cell v=0 is the BOTTOM row of the image)
atlas_a = np.zeros((RES, RES, 3)); atlas_h = np.zeros((RES, RES)); atlas_e = np.zeros((RES, RES))
placement = {0: (1, 0), 1: (1, 1), 2: (0, 0), 3: (0, 1)}   # kind -> (row, col) in image space
for kind, (r, c) in placement.items():
    a, h, e = build_cell(kind)
    if kind == 2:
        e = e * 0.85
    atlas_a[r * C:(r + 1) * C, c * C:(c + 1) * C] = a
    atlas_h[r * C:(r + 1) * C, c * C:(c + 1) * C] = h
    atlas_e[r * C:(r + 1) * C, c * C:(c + 1) * C] = e

atlas_h = atlas_h + (fbm(RES, RES, 64, 64, 2, 7) - 0.5) * 0.03
atlas_n = to_normal(atlas_h, 6.0)
warm = np.array([1.0, 0.80, 0.52])
atlas_em = atlas_e[..., None] * warm

# ---- weathered plaster (seamless) ---------------------------------------
P = RES
blot = fbm(P, P, 3, 3, 4, 300)
grain = fbm(P, P, 160, 160, 2, 310)
fine = np.random.default_rng(311).random((P, P))
streaks = fbm(P, P, 2, 48, 3, 320)
streak_mask = ss(0.62, 0.88, streaks) * (0.4 + 0.6 * fbm(P, P, 4, 4, 2, 321))
val = 0.95 + (blot - 0.5) * 0.10 + (grain - 0.5) * 0.06 + (fine - 0.5) * 0.03 - streak_mask * 0.05

# patch repairs (wrap-aware soft rectangles)
pyy, pxx = np.mgrid[0:P, 0:P].astype(np.float64)
for k in range(6):
    cx, cy = rng.random() * P, rng.random() * P
    hw, hh = rng.uniform(40, 140), rng.uniform(30, 110)
    dx = np.abs(pxx - cx); dx = np.minimum(dx, P - dx)
    dy = np.abs(pyy - cy); dy = np.minimum(dy, P - dy)
    m = (1 - ss(hw - 8, hw + 8, dx)) * (1 - ss(hh - 8, hh + 8, dy))
    val += m * rng.uniform(-0.05, 0.05)

# hairline cracks: short random walks (wrapped)
crack = np.zeros((P, P))
for k in range(4):
    x, y = rng.random() * P, rng.random() * P
    ang = rng.uniform(0, 2 * np.pi)
    for s in range(int(rng.uniform(40, 110))):
        ang += rng.normal(0, 0.35)
        x = (x + np.cos(ang) * 1.5) % P
        y = (y + np.sin(ang) * 1.5) % P
        crack[int(y), int(x)] = 1
crack = np.maximum(crack, np.roll(crack, 1, 1) * 0.5)
val -= crack * 0.08
warm_tint = np.array([1.0, 0.985, 0.96])
plaster = np.clip(val[..., None] * warm_tint, 0, 1)


def save(arr, path):
    h, w, _ = arr.shape
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    img.colorspace_settings.name = "Non-Color"
    rgba = np.concatenate([arr, np.ones((h, w, 1))], -1)
    img.pixels.foreach_set(np.flipud(rgba).astype(np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
out = args[0] if args else os.getcwd()
os.makedirs(out, exist_ok=True)
save(atlas_a, os.path.join(out, "facade_window_atlas_albedo.png"))
save(atlas_n, os.path.join(out, "facade_window_atlas_normal.png"))
save(atlas_em, os.path.join(out, "facade_window_atlas_emission.png"))
save(plaster, os.path.join(out, "facade_plaster_weathered_albedo.png"))

if len(args) > 1:
    L = np.array([-0.4, 0.5, 0.77]); L /= np.linalg.norm(L)
    lit = np.clip(((atlas_n * 2 - 1) * L).sum(-1), 0, 1) * 0.8 + 0.3
    day = np.clip(atlas_a * lit[..., None], 0, 1)
    night = np.clip(atlas_a * 0.12 + atlas_em * 0.9, 0, 1)
    pl = np.clip(plaster * np.array([0.86, 0.68, 0.54]), 0, 1)
    prev = np.concatenate([day[::2, ::2], night[::2, ::2], pl[::2, ::2]], 1)
    save(prev, args[1])
print("FACADE_TEX_DONE", out)
