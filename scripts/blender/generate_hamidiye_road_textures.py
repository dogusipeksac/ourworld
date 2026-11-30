#!/usr/bin/env python3
"""
Generates 4 seamless 512x512 photo-matched Sultanbeyli Hamidiye Mahallesi road & sidewalk
PBR textures directly inspired by our Jan 2026 / May 2022 Google Street View photos of
Petrol Yolu Cd., Hasan Sezai Sk., Sudan Sk., and Vişne Sk.:
  - hamidiye_asphalt_albedo.png / hamidiye_asphalt_normal.png
  - hamidiye_kilitparke_red_albedo.png / hamidiye_kilitparke_red_normal.png
"""
import math
import os
import struct
import zlib
import numpy as np


def save_png_rgb(path, arr):
    """Pure-stdlib RGB PNG encoder (uint8 HxWx3)."""
    h, w, _ = arr.shape
    raw = b"".join(b"\x00" + arr[y].tobytes() for y in range(h))

    def chunk(tag, data):
        return struct.pack("!I", len(data)) + tag + data + struct.pack("!I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    png = (
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", struct.pack("!IIBBBBB", w, h, 8, 2, 0, 0, 0))
        + chunk(b"IDAT", zlib.compress(raw, 6))
        + chunk(b"IEND", b"")
    )
    with open(path, "wb") as f:
        f.write(png)

OUT_DIR = "/Users/dogusipeksac/Desktop/Dogus Store Apps/Yayınlanacak/GRIDROAM/Assets/GRIDROAM/Resources/OurWorldTheme/Textures"
os.makedirs(OUT_DIR, exist_ok=True)
N = 512


def tile_value_noise(size, freq, seed):
    rng = np.random.default_rng(seed)
    grid = rng.random((freq, freq), dtype=np.float32)
    y = np.linspace(0, freq, size, endpoint=False)
    x = np.linspace(0, freq, size, endpoint=False)
    xi = np.floor(x).astype(np.int32) % freq
    yi = np.floor(y).astype(np.int32) % freq
    xf = (x - np.floor(x)).astype(np.float32)
    yf = (y - np.floor(y)).astype(np.float32)
    # Smoothstep
    u = xf * xf * (3.0 - 2.0 * xf)
    v = yf * yf * (3.0 - 2.0 * yf)
    x1 = (xi + 1) % freq
    y1 = (yi + 1) % freq
    c00 = grid[np.ix_(yi, xi)]
    c10 = grid[np.ix_(yi, x1)]
    c01 = grid[np.ix_(y1, xi)]
    c11 = grid[np.ix_(y1, x1)]
    top = c00 * (1.0 - u)[None, :] + c10 * u[None, :]
    bot = c01 * (1.0 - u)[None, :] + c11 * u[None, :]
    return top * (1.0 - v)[:, None] + bot * v[:, None]


def height_to_normal(h, strength=2.4):
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 0.5 * strength
    nz = np.ones_like(h, dtype=np.float32)
    ln = np.sqrt(dx * dx + dy * dy + nz * nz) + 1e-6
    nx = (-dx / ln) * 0.5 + 0.5
    ny = (-dy / ln) * 0.5 + 0.5
    nz = (nz / ln) * 0.5 + 0.5
    rgb = np.stack([nx, ny, nz], axis=-1)
    return np.clip(rgb * 255.0, 0, 255).astype(np.uint8)


def build_asphalt():
    # Sun-baked warm-grey Istanbul asphalt (matches 402 Petrol Yolu Cd., 38 Hasan Sezai Sk., 9 Vişne Sk.!)
    rng = np.random.default_rng(34925)
    n1 = tile_value_noise(N, 4, 101)
    n2 = tile_value_noise(N, 10, 102)
    n3 = tile_value_noise(N, 28, 103)
    n4 = tile_value_noise(N, 84, 104)
    # Fine crushed limestone & basalt stone aggregate speckle (real road grain!)
    pebble_fine = rng.normal(0.0, 0.038, (N, N)).astype(np.float32)
    pebble_med = tile_value_noise(N, 192, 105) - 0.5
    # Occasional lighter limestone aggregate flecks embedded in the bitumen
    flecks = (rng.random((N, N)) > 0.91).astype(np.float32) * 0.095 - (rng.random((N, N)) > 0.94).astype(np.float32) * 0.065

    # Broad sun-bleached patching + aggregate body (NO cartoonish contour rings!)
    base = 0.42 + (n1 - 0.5) * 0.075 + (n2 - 0.5) * 0.055 + (n3 - 0.5) * 0.038 + (n4 - 0.5) * 0.032 + pebble_med * 0.085 + pebble_fine + flecks

    # Subtle longitudinal tire-track wear darkening along U=0.28 and U=0.72 + faint center paving roller seam
    u = np.linspace(0, 1, N, endpoint=False)[None, :]
    wear = np.exp(-((u - 0.27) ** 2) / 0.011) + np.exp(-((u - 0.73) ** 2) / 0.011)
    base = base - wear * 0.048

    # Subtle longitudinal bitumen cold-joint seam near U=0.50 (wobbled slightly by noise)
    seam_wobble = (tile_value_noise(N, 6, 111)[:, 0:1] - 0.5) * 0.014
    seam = np.exp(-((u - 0.50 + seam_wobble) ** 2) / 0.000018) * (0.55 + 0.45 * n2)
    base = base - seam * 0.065

    # Warm sun-baked Sultanbeyli dusty mineral grey RGB
    r = np.clip((base * 1.025) * 255.0, 28, 225)
    g = np.clip((base * 1.000) * 255.0, 28, 225)
    b = np.clip((base * 0.965) * 255.0, 28, 225)
    alb = np.stack([r, g, b], axis=-1).astype(np.uint8)

    h = n3 * 0.16 + n4 * 0.28 + (pebble_med + 0.5) * 0.42 + pebble_fine * 2.2 - seam * 0.22
    nor = height_to_normal(h, strength=2.6)

    save_png_rgb(os.path.join(OUT_DIR, "hamidiye_asphalt_albedo.png"), alb)
    save_png_rgb(os.path.join(OUT_DIR, "hamidiye_asphalt_normal.png"), nor)
    print("Generated hamidiye_asphalt_albedo/normal.png")


def build_kilitparke_red():
    # Authentic Turkish angular notched interlocking "Kilit Taşı / Kilit Parke" (10 Sudan Sk., 9 Vişne Sk., 38 Hasan Sezai Sk.!)
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    cols = 10.0
    rows = 16.0
    u = (xx / N) * cols
    v = (yy / N) * rows

    row_i = np.floor(v)
    vf = v - row_i
    # Classic notched chevron / double-bevel interlocking Kilit Taşı side profile!
    zig = np.where(vf < 0.25, vf * 0.64,
          np.where(vf < 0.75, 0.16 - (vf - 0.25) * 0.64,
                   -0.16 + (vf - 0.75) * 0.64))
    u_shift = u + (row_i % 2) * 0.5 + zig
    col_i = np.floor(u_shift)
    uf = u_shift - col_i

    # Distance to paver seam (crisp beveled sandy mortar groove)
    edge_u = np.minimum(uf, 1.0 - uf)
    edge_v = np.minimum(vf, 1.0 - vf)
    edge = np.minimum(edge_u * 1.25, edge_v)
    grout = np.clip(1.0 - edge / 0.075, 0.0, 1.0)
    bevel = np.clip(edge / 0.13, 0.0, 1.0)

    # Organic per-brick deterministic color variation (terracotta-rose + occasional weathered grey bricks, NO diagonal banding!)
    c_wrap = np.mod(col_i, cols)
    r_wrap = np.mod(row_i, rows)
    h1 = np.sin(c_wrap * 127.1 + r_wrap * 311.7) * 43758.5453
    brick_var = h1 - np.floor(h1)
    h2 = np.sin(c_wrap * 269.5 + r_wrap * 183.3) * 19134.712
    brick_kind = h2 - np.floor(h2)
    # ~32% weathered concrete-grey stones & ~68% dusty Turkish terracotta-red stones (organic scatter!)
    grey_blend = np.where(brick_kind > 0.68, 0.88, 0.0).astype(np.float32)

    grit = tile_value_noise(N, 64, 202) * 0.075 + tile_value_noise(N, 192, 203) * 0.055
    macro = tile_value_noise(N, 6, 204) * 0.075

    # Dusty Turkish kilit taşı palette: muted sun-faded terracotta-rose + warm concrete-grey
    red_r = 0.64 + (brick_var - 0.5) * 0.08 + grit - macro
    red_g = 0.44 + (brick_var - 0.5) * 0.06 + grit - macro
    red_b = 0.39 + (brick_var - 0.5) * 0.05 + grit - macro

    gry_r = 0.61 + (brick_var - 0.5) * 0.07 + grit - macro
    gry_g = 0.59 + (brick_var - 0.5) * 0.07 + grit - macro
    gry_b = 0.55 + (brick_var - 0.5) * 0.06 + grit - macro

    r = red_r * (1.0 - grey_blend) + gry_r * grey_blend
    g = red_g * (1.0 - grey_blend) + gry_g * grey_blend
    b = red_b * (1.0 - grey_blend) + gry_b * grey_blend

    # Dusty sandy mortar joints
    r = r * (1.0 - grout) + 0.34 * grout
    g = g * (1.0 - grout) + 0.32 * grout
    b = b * (1.0 - grout) + 0.30 * grout

    alb = np.clip(np.stack([r, g, b], axis=-1) * 255.0, 15, 240).astype(np.uint8)
    h = bevel * 0.78 + grit * 2.1 - grout * 0.55
    nor = height_to_normal(h, strength=3.4)

    save_png_rgb(os.path.join(OUT_DIR, "hamidiye_kilitparke_red_albedo.png"), alb)
    save_png_rgb(os.path.join(OUT_DIR, "hamidiye_kilitparke_red_normal.png"), nor)
    print("Generated hamidiye_kilitparke_red_albedo/normal.png")


def build_concrete_slab():
    # Precast light-grey 40x40cm concrete boulevard sidewalk tiles visible in 365 & 402 Petrol Yolu Cd.!
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    tiles = 6.0
    u = (xx / N) * tiles
    v = (yy / N) * tiles
    ci = np.floor(u)
    ri = np.floor(v)
    uf = u - ci
    vf = v - ri

    # Outer tile joints + subtle inner 2x2 bevel grooves (classic Istanbul boulevard concrete slabs)
    edge_outer = np.minimum(np.minimum(uf, 1.0 - uf), np.minimum(vf, 1.0 - vf))
    grout_outer = np.clip(1.0 - edge_outer / 0.042, 0.0, 1.0)
    edge_inner = np.minimum(np.abs(uf - 0.5), np.abs(vf - 0.5))
    grout_inner = np.clip(1.0 - edge_inner / 0.018, 0.0, 1.0) * 0.45
    grout = np.clip(grout_outer + grout_inner, 0.0, 1.0)
    bevel = np.clip(edge_outer / 0.09, 0.0, 1.0)

    tile_hash = np.sin(ci * 17.31 + ri * 59.17) * 43758.5453
    tile_var = tile_hash - np.floor(tile_hash)
    grit = tile_value_noise(N, 48, 301) * 0.05 + tile_value_noise(N, 160, 302) * 0.05
    weather = tile_value_noise(N, 5, 303) * 0.07

    base = 0.72 + (tile_var - 0.5) * 0.05 + grit - weather
    r = base * 1.01
    g = base * 1.00
    b = base * 0.97

    # Subtle dusty grey seams
    r = r * (1.0 - grout) + 0.42 * grout
    g = g * (1.0 - grout) + 0.41 * grout
    b = b * (1.0 - grout) + 0.39 * grout

    alb = np.clip(np.stack([r, g, b], axis=-1) * 255.0, 20, 242).astype(np.uint8)
    h = bevel * 0.65 + grit * 2.0 - grout * 0.60
    nor = height_to_normal(h, strength=2.6)

    save_png_rgb(os.path.join(OUT_DIR, "hamidiye_concrete_slab_albedo.png"), alb)
    save_png_rgb(os.path.join(OUT_DIR, "hamidiye_concrete_slab_normal.png"), nor)
    print("Generated hamidiye_concrete_slab_albedo/normal.png")


if __name__ == "__main__":
    build_asphalt()
    build_kilitparke_red()
    build_concrete_slab()
