"""Tileable masonry for the runtime-built surfaces: cut stone paving, granite setts, ashlar wall, brick.
Real measures decide the layout, so a material only has to know how many metres one repeat covers (METRES below).
Run: Blender -b --factory-startup --python scripts/blender/textures/gen_masonry.py   (needs only numpy + bpy image saving)"""
import os
import bpy
import numpy as np

OUT = os.path.join(os.path.dirname(__file__), '../../../Assets/GRIDROAM/Resources/OurWorldTheme/Textures')
N = 1024
METRES = dict(gr_paving=3.0, gr_sett=2.0, gr_ashlar=3.0, gr_brick=2.0)
rng = np.random.default_rng(1881)
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)


def noise(cells, beta=1.6):
    """Periodic fractal noise, about `cells` blobs per tile, normalised to -1..1."""
    f = np.fft.fft2(rng.standard_normal((N, N))); k = np.fft.fftfreq(N) * N; r = np.hypot(*np.meshgrid(k, k)); r[0, 0] = 1
    a = np.where(r < cells, (r / cells) ** 2, (r / cells) ** -beta); a[0, 0] = 0
    z = np.real(np.fft.ifft2(f * a)); return (z / (np.abs(z).max() + 1e-9)).astype(np.float32)


def blocks(rows, widths, jitter_px=1.0, bond=None):
    """Running-bond layout. rows: heights in px; widths(r): block widths in px for row r. Returns id map, distance to the joint, local u, v (-1..1)."""
    wob = noise(40) * jitter_px; wob2 = noise(40) * jitter_px
    Y = (yy + wob) % N; X = (xx + wob2) % N
    ids = np.zeros((N, N), np.int32); d = np.full((N, N), 1e3, np.float32); U = np.zeros((N, N), np.float32); V = np.zeros((N, N), np.float32)
    top = 0.0; n = 0
    for r, h in enumerate(rows):
        w = widths(r); off = bond(r) if bond else rng.uniform(0, N); m_r = (Y >= top) & (Y < top + h); x = (X - off) % N; a = 0.0
        for q in w:
            m = m_r & (x >= a) & (x < a + q); n += 1; ids[m] = n
            e = np.minimum(np.minimum(x - a, a + q - x), np.minimum(Y - top, top + h - Y)); d[m] = e[m]; U[m] = ((x - a) / q * 2 - 1)[m]; V[m] = ((Y - top) / h * 2 - 1)[m]; a += q
        top += h
    return ids, d, U, V, n


def split(total, lo, hi):
    """Random lengths between lo and hi that add up to total."""
    w = []
    while sum(w) < total - hi: w.append(rng.uniform(lo, hi))
    w.append(total - sum(w))
    if w[-1] < lo: w[-2] += w.pop()
    return np.array(w) * (total / sum(w))


def save(name, rgb_, height, strength, joint=None):
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * strength; dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * strength
    # image rows run upwards in Blender pixels, so +y is already +green (OpenGL)
    nrm = np.dstack([-dx, -dy, np.ones_like(dx)]); nrm /= np.linalg.norm(nrm, axis=2, keepdims=True)
    for suffix, px in (('albedo', np.clip(rgb_, 0, 1)), ('normal', nrm * .5 + .5)):
        im = bpy.data.images.new(name + suffix, N, N); im.colorspace_settings.name = 'Non-Color'; im.pixels.foreach_set(np.dstack([px, np.ones((N, N))]).astype(np.float32).ravel())
        im.file_format = 'JPEG'; im.filepath_raw = os.path.abspath(f'{OUT}/{name}_{suffix}.jpg'); im.save(quality=93); print('SAVED', im.filepath_raw)


def tint(base, *fields):
    c = np.ones((N, N, 3), np.float32) * np.array(base, np.float32)
    for f, col in fields: c *= 1 + f[..., None] * np.array(col, np.float32)
    return c


def sstep(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def paving():
    px = N / METRES['gr_paving']; ids, d, U, V, n = blocks([N / 5] * 5, lambda r: split(N, .55 * px, 1.15 * px), .8)
    tone = rng.uniform(-1, 1, n + 1)[ids]; warm = rng.uniform(-1, 1, n + 1)[ids]; stone = sstep(1.3, 3.4, d); fine = noise(190, 1.0); mid = noise(22); big = noise(3.2)
    pit = sstep(.34, .55, noise(120, 2.2)); worn = sstep(0, 26, d)
    c = tint((.735, .700, .635), (tone, (.055, .055, .055)), (warm, (.018, .0, -.030)), (fine, (.07, .07, .07)), (mid, (.085, .09, .10)), (big, (.07, .07, .075)), (pit, (-.20, -.21, -.22)), (1 - worn, (-.085, -.09, -.10)))
    joint = np.array((.400, .375, .330)) * (1 + fine[..., None] * .2); c = joint * (1 - stone[..., None]) + c * stone[..., None]
    save('gr_paving', c, sstep(0, 5, d) * 1.0 + fine * .06 - pit * .16 + tone * .05 * stone, 1.5)


def sett():
    R = 19; ids, d, U, V, n = blocks([N / R] * R, lambda r: split(N, N / 21, N / 14), 2.2)
    tone = rng.uniform(-1, 1, n + 1)[ids]; warm = rng.uniform(-1, 1, n + 1)[ids]; stone = sstep(1.8, 5.5, d); fine = noise(200, 1.0); mid = noise(30); big = noise(3)
    dome = np.clip(1 - (np.abs(U) ** 3 + np.abs(V) ** 3) * .5, 0, 1)
    c = tint((.520, .505, .480), (tone, (.16, .16, .165)), (warm, (.045, .0, -.05)), (fine, (.13, .13, .13)), (mid, (.07, .07, .07)), (big, (.08, .08, .09)), (1 - dome, (-.16, -.17, -.18)))
    joint = np.array((.310, .285, .245)) * (1 + fine[..., None] * .3); moss = sstep(.1, .5, big + mid * .4)[..., None]; joint = joint * (1 - moss) + np.array((.285, .310, .195)) * moss
    c = joint * (1 - stone[..., None]) + c * stone[..., None]
    save('gr_sett', c, stone * (.55 + dome * .9) + fine * .10 + tone * .12 * stone, 2.1)


def ashlar():
    px = N / METRES['gr_ashlar']; h = np.array([.34, .28, .38, .30, .36, .28, .34, .32, .40]) * px
    ids, d, U, V, n = blocks(list(h), lambda r: split(N, .36 * px, .82 * px), 1.6)
    tone = rng.uniform(-1, 1, n + 1)[ids]; warm = rng.uniform(-1, 1, n + 1)[ids]; stone = sstep(1.6, 5.0, d); fine = noise(170, 1.0); mid = noise(26); big = noise(2.6); chisel = noise(70, 1.3); streak = np.roll(noise(8), 50, 0).mean(0, keepdims=True) * 3
    c = tint((.735, .680, .585), (tone, (.085, .085, .085)), (warm, (.025, .0, -.045)), (fine, (.09, .09, .09)), (mid, (.10, .105, .115)), (big, (.09, .095, .10)), (chisel, (.05, .05, .05)), (1 - sstep(0, 18, d), (-.07, -.075, -.08)), (streak * np.ones((N, N)), (.05, .05, .05)))
    joint = np.array((.545, .505, .435)) * (1 + fine[..., None] * .2); c = joint * (1 - stone[..., None]) + c * stone[..., None]
    save('gr_ashlar', c, stone * 1.5 + chisel * .55 + fine * .16 + tone * .25 * stone, 1.5)


def brick():
    R = 26; ids, d, U, V, n = blocks([N / R] * R, lambda r: np.full(8, N / 8), 1.0, bond=lambda r: (r % 2) * N / 16)
    tone = rng.uniform(-1, 1, n + 1)[ids]; burnt = (rng.uniform(0, 1, n + 1) > .88)[ids].astype(np.float32); stone = sstep(2.0, 3.8, d); fine = noise(210, .9); mid = noise(30); big = noise(3)
    c = tint((.640, .405, .320), (tone, (.10, .12, .13)), (burnt, (-.13, -.13, -.10)), (fine, (.11, .11, .11)), (mid, (.07, .07, .07)), (big, (.07, .07, .07)))
    joint = np.array((.655, .625, .570)) * (1 + fine[..., None] * .14); c = joint * (1 - stone[..., None]) + c * stone[..., None]
    save('gr_brick', c, stone * 1.0 + fine * .14 + tone * .10 * stone, 1.5)


paving(); sett(); ashlar(); brick()
