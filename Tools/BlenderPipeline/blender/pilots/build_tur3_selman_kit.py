"""Tur 3 Selman Sokagi Cohesion Kit (2 Adjacent Facades + 1 Street Prop).

Brings the two most visible buildings flanking Shop 58 and the street-side municipal
planters into the exact 6-Pillar GRIDROAM Gameplay-Camera Art Direction Standard
(Tools/BlenderPipeline/ART_DIRECTION_STANDARD.md):

  1. Sultanbeyli_Garage73_LilacGate  ("OTO TAMIR · NO:73" — immediate east neighbor of Shop 58)
     - Exact walk-in hollow garage shell (x=-3.2..3.2, y=-5.7..0.55, z=0..3.42, doorW=3.80, doorH=2.65)
     - High-contrast framed signboard backplate at y=0.822 (1.8 cm behind Unity 3D text at y=0.84!)
       with overhanging linear night light hood (3000K warm_emit)
     - Corrugated galvanized roller-shutter drum & jamb tracks, cut-basalt subasman plinth,
       travertine pilasters, safety bumper bollards, terracotta eave eyebrow, gutter & downpipe,
       stone-capped piers with warm lanterns framing the desaturated heritage-lilac double courtyard
       gate (x=3.32..6.38) and upgraded left stone-coped garden wall (x=-6.40..-3.25).

  2. Sultanbeyli_PinkApartman  (Selman_No63_Backdrop_PinkApt — directly behind Shop 58)
     - Exact 8.4 x 8.8 x 9.9 m footprint + 1.35 m hipped roof so Unity west balconies at x=+4.20
       attach flush with zero floating or clipping.
     - Desaturated Istanbul warm rose-terracotta plaster, cut-stone plinth, crisp floor stringcourses,
       corner travertine pilasters, deeply recessed multi-pane windows with limestone sills & subtle
       nighttime interior glow, hooded double-leaf timber entrance with intercom, downpipes, AC units,
       brick chimney, and authentic Turkish rooftop solar water-heater tank.

  3. Prop_Planter  (Replaces the 14 cartoonish OW_FlowerPlanter boxes along Selman Sokagi)
     - Exact 1.62 x 0.80 x 0.72 m footprint matching IslandThemeOverhaul BoxCollider.
     - Carved Turkish travertine/limestone trough on recessed dark-basalt shadow plinth, beveled
       coping rim, RAL 7016 anthracite corner straps with rivets, dark organic soil, and sculpted
       Mediterranean boxwood/rosemary foliage mounds (zero neon Easter-egg colors).

All 3 assets export 3 strict LODs (_LOD0, _LOD1, _LOD2) with ONE shared WK_Shared material
(1 draw call, 0 KB exclusive VRAM) and full BVHTree ray-cast vertex AO.
"""
import json
import math
import os
import sys
import bpy

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", ".."))
WK_DIR = os.path.join(REPO_ROOT, "scripts", "blender", "worldkit")
PIPE_SCRIPTS = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "scripts"))
for p in (WK_DIR, PIPE_SCRIPTS):
    if p not in sys.path:
        sys.path.insert(0, p)

import wk
from wk import (
    K, Mat, PAINT, PLASTER, CONCRETE, STONE, BRICK, TILE, WOOD,
    PMETAL, METAL, WINDOW, EMIT, FABRIC, LEAF, SOIL, P,
)
from buildings import fac, PV, PC
from houses import shell, garden_wall
import asset_qa
import export_fbx
import studio_qa_render


# ==============================================================================
# 1. SULTANBEYLI GARAGE 73 LILAC GATE ("OTO TAMIR · NO:73")
# ==============================================================================

def build_garage73_lod(lod):
    k = K(lod=lod, seed=73073)

    # Harmonized 75/18/7 Istanbul Neighborhood Palette (matches Shop 58!)
    wall_clay = Mat(PLASTER, "#BD897E", 1)       # Desaturated dusty terracotta-clay workshop stucco
    cream_stone = Mat(STONE, "#EAE2D0")          # Travertine pilasters, coping & lintel trim
    cut_plinth = Mat(STONE, "#847F75")           # Cut basalt/limestone subasman plinth
    plinth_cap = Mat(STONE, "#C4B9A4")           # Chamfered plinth drip cap
    anthracite = Mat(PMETAL, "#25292E")          # RAL 7016 anodized frames, sign casing & gate hardware
    galv_steel = Mat(METAL, "#9EA5AA")           # Roller-shutter hood, tracks, gutter & downpipe
    galv_dark = Mat(METAL, "#7E858B")            # Recessed shutter slats & grate
    lilac_gate = Mat(PMETAL, "#8B819E")          # Desaturated heritage-lilac powder-coated steel gate
    lilac_dark = Mat(PMETAL, "#6A627B")          # Gate stiles, rails & recessed kick-panel
    safety_yel = Mat(PMETAL, "#CCA038")          # Desaturated workshop bumper-guard yellow
    roof_tile = Mat(TILE, "#A25D46")             # Terracotta front eave accent tiles
    sign_cream = Mat(PAINT, "#EFE7D6")           # Crisp light backplate behind dark "OTO TAMIR · NO:73" text
    warm_emit = Mat(EMIT, "#FFE0AA")             # 3000K warm night sign trough, bay pelmet & pier lanterns
    interior_wall = Mat(PLASTER, "#B8B2A6")      # Lived-in concrete-plaster workshop interior
    interior_floor = Mat(CONCRETE, "#928E85")    # Workshop concrete slab floor

    # ---- 1. Walk-in Hollow Garage Room (Exact collider & doorway match: x=-3.2..3.2, y=-5.7..0.55) ----
    if lod <= 1:
        shell(
            k, -3.2, 3.2, -5.7, 0.55, 3.42, 0.22,
            wall_clay, interior_wall,
            0.0, 3.80, 2.65,
            wins=(),
            side=[(0.0, 1.68, 1.62, 0.92, "pvc2", dict(frame=anthracite))],
            back=[(0.0, 1.68, 1.62, 0.92, "pvc2", dict(frame=anthracite))],
            floor=interior_floor,
            casing=anthracite,
            ftrim=cream_stone,
        )
        if lod == 1:
            e = 0.26
            xa, xb, ya, yb2 = -3.2 + e, 3.2 - e, -5.7 + e, 0.55 - e
            k.face([(-3.2, -5.7, 0.12), (3.2, -5.7, 0.12), (3.2, 0.55, 0.12), (-3.2, 0.55, 0.12)], interior_floor)
            k.face([(xa, ya, 3.32), (xb, ya, 3.32), (xb, yb2, 3.32), (xa, yb2, 3.32)], interior_wall)
    else:
        k.span(-3.2, 3.2, -5.7, 0.55, 0.0, 3.42, wall_clay, skip="d")
        k.face([(1.90, 0.565, 0.04), (-1.90, 0.565, 0.04), (-1.90, 0.565, 2.68), (1.90, 0.565, 2.68)], anthracite)

    # ---- 2. Cut-Stone Subasman Plinth, Corner Travertine Pilasters & Safety Bumpers ----
    for xa, xb in ((-3.26, -1.94), (1.94, 3.26)):
        k.span(xa, xb, 0.53, 0.62, 0.0, 0.46, cut_plinth, bevel=0.014 if k.hi else 0, skip="bd")
        k.span(xa - 0.015, xb + 0.015, 0.53, 0.64, 0.46, 0.52, plinth_cap, bevel=0.01 if k.hi else 0, skip="b")
    # Side & rear plinth wraps
    k.span(-3.26, -3.18, -5.76, 0.60, 0.0, 0.46, cut_plinth, skip="rd")
    k.span(3.18, 3.26, -5.76, 0.60, 0.0, 0.46, cut_plinth, skip="ld")
    k.span(-3.26, 3.26, -5.76, -5.68, 0.0, 0.46, cut_plinth, skip="fd")

    # Corner travertine pilasters (x = +-3.14) & bay-flanking workshop piers (x = +-2.52)
    for px in (-3.14, 3.14):
        k.span(px - 0.14, px + 0.14, 0.52, 0.63, 0.52, 3.38, cream_stone, bevel=0.014 if k.hi else 0, skip="bd")
    for px in (-2.42, 2.42):
        k.span(px - 0.16, px + 0.16, 0.54, 0.64, 0.84, 3.38, cream_stone, bevel=0.012 if k.hi else 0, skip="bd")
        # Concrete & steel safety bumper guard at lower bay corners (yellow + anthracite hazard bands)
        k.span(px - 0.19, px + 0.19, 0.54, 0.69, 0.0, 0.84, safety_yel, bevel=0.015 if k.hi else 0, skip="bd")
        if lod <= 1:
            for bz in (0.14, 0.42, 0.68):
                k.span(px - 0.196, px + 0.196, 0.64, 0.698, bz, bz + 0.09, anthracite, skip="b")

    # ---- 3. Galvanized Steel Roller-Shutter Housing, Jamb Tracks & Workshop Threshold ----
    # Shutter tracks along door jambs (x = +-1.94)
    if lod <= 1:
        for sx in (-1.94, 1.94):
            k.span(sx - 0.06, sx + 0.06, 0.54, 0.66, 0.04, 2.70, galv_steel, skip="bd")
        # Rolled shutter box directly over doorway (z=2.66..2.88, below signboard!)
        k.span(-2.06, 2.06, 0.55, 0.84, 2.66, 2.90, galv_steel, bevel=0.018 if k.hi else 0, skip="b")
        if k.hi:
            # 3 horizontal corrugated shutter slats tucked under lintel + bottom rubber seal bar
            for si in range(3):
                sz = 2.47 + si * 0.062
                k.span(-1.90, 1.90, 0.57, 0.635, sz, sz + 0.048, galv_dark if si % 2 else galv_steel, skip="b")
            k.span(-1.90, 1.90, 0.56, 0.65, 2.43, 2.47, anthracite, skip="b")
            # Steel workshop drainage trench grate across garage threshold
            k.span(-1.90, 1.90, 0.55, 0.88, 0.0, 0.025, galv_dark, skip="d")
            for gx in range(-7, 8):
                k.span(gx * 0.24 - 0.025, gx * 0.24 + 0.025, 0.57, 0.86, 0.025, 0.033, anthracite, skip="d")
        # Warm 3000K interior bay soffit light strip just inside the lintel
        k.span(-1.60, 1.60, 0.42, 0.50, 2.58, 2.64, warm_emit)

    # ---- 4. Framed High-Contrast Signboard Behind Unity 3D Text "OTO TAMIR · NO:73" ----
    # Scene text sits at Blender (x=0.0, y=0.84, z=3.08), width ~3.8m, height ~0.34m!
    # Put cream sign face at y=0.822 (1.8 cm behind text!) so text is razor-sharp with ZERO Z-fighting!
    k.span(-2.14, 2.14, 0.55, 0.822, 2.90, 3.30, sign_cream, bevel=0.012 if k.hi else 0, skip="b")
    # Anthracite outer signboard casing rails
    k.span(-2.18, 2.18, 0.72, 0.836, 3.27, 3.33, anthracite, skip="b")
    k.span(-2.18, 2.18, 0.72, 0.836, 2.88, 2.93, anthracite, skip="b")
    for sx in (-2.18, 2.14):
        k.span(sx, sx + 0.04, 0.72, 0.836, 2.88, 3.33, anthracite, skip="b")
    if lod <= 1:
        # Overhanging sign illumination hood + continuous 3000K warm LED wash bar
        k.span(-2.12, 2.12, 0.82, 1.06, 3.33, 3.38, anthracite, bevel=0.008 if k.hi else 0, skip="b")
        k.span(-1.98, 1.98, 0.89, 1.01, 3.305, 3.332, warm_emit)

    # ---- 5. Flat Parapet Roof, Moulded Cornice, Terracotta Front Eave & Utility Details ----
    k.flat_roof(6.58, 6.42, 3.40, P.concrete, wall_clay.dark(0.98), h=0.44, t=0.18, cx=0.0, cy=-2.575, cop=cream_stone)
    k.band(6.54, 6.38, 3.34, 3.46, 0.11, cream_stone, cx=0.0, cy=-2.575, bevel=0.014 if k.hi else 0)
    # Terracotta tiled pent-eave eyebrow matching Shop 58 across the front parapet
    e0, e1 = -3.32, 3.32
    k.face([(e1, 0.94, 3.45), (e0, 0.94, 3.45), (e0, 0.56, 3.74), (e1, 0.56, 3.74)], roof_tile)
    k.face([(e0, 0.94, 3.45), (e1, 0.94, 3.45), (e1, 0.94, 3.39), (e0, 0.94, 3.39)], cream_stone)
    k.face([(e0, 0.94, 3.39), (e1, 0.94, 3.39), (e1, 0.56, 3.50), (e0, 0.56, 3.50)], cream_stone.dark(0.85))
    if k.hi:
        for ri in range(11):
            rx = e0 + (e1 - e0) * ri / 10.0
            k.beam((rx, 0.58, 3.74), (rx, 0.94, 3.46), 0.042, 0.026, roof_tile.dark(0.88), caps=False)

    if lod <= 1:
        # Galvanized front rain gutter + clamped downpipe at x=-3.18
        k.cyl((-3.34, 0.96, 3.41), (3.34, 0.96, 3.41), 0.042, 0.042, 8, galv_steel)
        k.box((-3.18, 0.74, 3.28), (0.14, 0.14, 0.16), galv_steel)
        k.cyl((-3.18, 0.68, 3.20), (-3.18, 0.68, 0.12), 0.042, 0.042, 8, galv_steel, caps="")
        if k.hi:
            k.cyl((-3.18, 0.68, 0.12), (-3.18, 0.80, 0.04), 0.042, 0.038, 8, galv_steel)
            for cz in (0.70, 1.55, 2.40):
                k.span(-3.24, -3.12, 0.58, 0.73, cz, cz + 0.04, anthracite, skip="b")
            # Electrical panel & compressor vent on west side wall + split AC on east side wall
            k.span(2.68, 2.94, 0.55, 0.67, 1.38, 1.76, galv_steel.dark(0.92), bevel=0.01, skip="b")
            k.span(2.77, 2.85, 0.672, 0.678, 1.44, 1.52, safety_yel, skip="b")
            with k.at(3.20, -2.60, 0.0, rz=90):
                k.ac(0.0, 2.45, y=0.0)

    # ---- 6. Iconic Desaturated Lilac Courtyard Double Gate (x = 3.32..6.38, y = 0.45) ----
    # Matches Unity AddLocalBoxCollider(center=(4.85, 0.88, 0.45), size=(3.1, 1.76, 0.24))
    gy = 0.45
    for px in (3.28, 6.42):
        k.span(px - 0.17, px + 0.17, gy - 0.18, gy + 0.18, 0.0, 0.46, cut_plinth, skip="d")
        k.span(px - 0.15, px + 0.15, gy - 0.15, gy + 0.15, 0.46, 1.92, wall_clay, skip="d")
        k.span(px - 0.20, px + 0.20, gy - 0.20, gy + 0.20, 1.92, 2.02, cream_stone, bevel=0.012 if k.hi else 0)
        if lod <= 1:
            k.span(px - 0.06, px + 0.06, gy - 0.06, gy + 0.06, 2.02, 2.07, anthracite, skip="d")
            k.span(px - 0.075, px + 0.075, gy - 0.075, gy + 0.075, 2.07, 2.22, warm_emit)
            k.span(px - 0.095, px + 0.095, gy - 0.095, gy + 0.095, 2.22, 2.27, anthracite)

    for leaf_idx, (ga, gb) in enumerate(((3.44, 4.82), (4.88, 6.26))):
        # Outer welded tubular frame stiles & top/mid/bottom rails
        for sx in (ga, gb):
            k.span(sx - 0.028, sx + 0.028, gy - 0.032, gy + 0.032, 0.08, 1.80, lilac_dark)
        for rz0, rz1 in ((0.08, 0.14), (0.88, 0.94), (1.74, 1.80)):
            k.span(ga, gb, gy - 0.028, gy + 0.028, rz0, rz1, lilac_dark)
        # Solid sheet-steel lower kick panel with recessed pressed ribs
        k.span(ga + 0.03, gb - 0.03, gy - 0.018, gy + 0.018, 0.14, 0.88, lilac_gate)
        if lod <= 1:
            # Upper vertical picket bars
            n_bars = 6 if k.hi else 3
            for bi in range(1, n_bars):
                bx = ga + (gb - ga) * bi / n_bars
                k.span(bx - 0.012, bx + 0.012, gy - 0.012, gy + 0.012, 0.94, 1.82, lilac_dark)
            if k.hi:
                # 3 embossed vertical louver ribs on lower kick panel + anthracite latch box
                for ri in range(3):
                    rx = ga + 0.24 + ri * 0.42
                    k.span(rx, rx + 0.18, gy - 0.024, gy + 0.024, 0.24, 0.78, lilac_gate.dark(1.09))
                if leaf_idx == 0:
                    k.span(gb - 0.08, gb + 0.02, gy - 0.042, gy + 0.042, 0.94, 1.12, anthracite)

    # ---- 7. Left Stone-Coped Courtyard Garden Wall (x = -6.40..-3.25, y = 0.45) ----
    k.span(-6.40, -3.25, gy - 0.16, gy + 0.16, 0.0, 0.46, cut_plinth, skip="d")
    k.span(-6.40, -3.25, gy - 0.14, gy + 0.14, 0.46, 1.92, wall_clay, skip="d")
    k.span(-6.44, -3.22, gy - 0.20, gy + 0.20, 1.92, 2.02, cream_stone, bevel=0.012 if k.hi else 0)
    for px in (-6.26, -4.82):
        k.span(px - 0.19, px + 0.19, gy - 0.19, gy + 0.19, 0.0, 2.12, wall_clay.dark(1.04), skip="d")
        k.box((px, gy, 2.17), (0.48, 0.48, 0.10), cream_stone, bevel=0.012 if k.hi else 0)

    ob = k.build(f"Sultanbeyli_Garage73_LilacGate_LOD{lod}", ao=2.3, ground=True, rays=22 if lod == 0 else 12)
    return ob, k.tris()


# ==============================================================================
# 2. SULTANBEYLI PINK APARTMAN (Backdrop Building Directly Behind Shop 58)
# ==============================================================================

def build_pink_apartman_lod(lod):
    k = K(lod=lod, seed=63063)

    # Exact footprint w=8.4, d=8.8, h=9.9 so mounted scene balconies at local x=+4.20 align flush!
    w, d, h = 8.4, 8.8, 9.9
    wall_rose = Mat(PLASTER, "#C79E9B", 1)       # Desaturated Istanbul warm rose-terracotta plaster
    wall_band = Mat(PLASTER, "#B08280", 1)       # Deeper terracotta-rose spandrel panel between floors
    cream_stone = Mat(STONE, "#EAE2D0")          # Travertine cornices, pilasters & window trim
    cut_plinth = Mat(STONE, "#868177")           # Rusticated subasman plinth
    anthracite = Mat(PMETAL, "#2A2E33")          # Balcony rails, AC brackets & solar frame
    pvc_warm = Mat(PAINT, "#EBE7DF")             # Warm off-white double-glazed window frames
    oak_door = Mat(WOOD, "#583924")              # Double-leaf dark oak apartment entrance door
    brass_hw = Mat(METAL, "#C5963E")             # Door pull bars & intercom panel
    galv_steel = Mat(METAL, "#A4AAAE")           # Downpipes, gutters & solar water tank
    roof_tile = Mat(TILE, "#945949")             # Weathered Istanbul terracotta roof tiles
    warm_emit = Mat(EMIT, "#FFE0AA")             # 3000K warm entrance porch soffit & stair-well glow
    solar_glass = Mat(WINDOW, "#1C2A36")         # Solar collector glass panel

    fz = (1.12, 4.22, 7.32)

    # ---- 1. Four Architectural Facades with Deep Recessed Windows ----
    def front_extra(k_in, L):
        # Terracotta spandrel relief panels under upper-floor triple living-room windows
        for z in fz[1:]:
            k_in.span(-1.72, 0.92, 0.0, 0.085, z - 0.62, z - 0.12, wall_band, bevel=0.01 if k_in.hi else 0, skip="b")
        # Corner travertine pilasters flanking front facade
        for px in (-L / 2 + 0.16, L / 2 - 0.16):
            k_in.span(px - 0.16, px + 0.16, 0.0, 0.09, 0.52, h - 0.10, cream_stone, skip="bd")
        # Entrance canopy warm soffit light & brass intercom panel beside door (u=-0.4)
        if lod <= 1:
            k_in.span(-1.15, 0.35, 0.18, 0.72, 2.38, 2.43, warm_emit)
            k_in.span(0.46, 0.64, 0.0, 0.045, 1.32, 1.62, brass_hw, skip="b")
            # Warm lit stairwell vertical slit window above entrance canopy (visible at night!)
            for sz in (3.75, 6.85):
                k_in.span(-2.12, -1.86, 0.0, 0.055, sz, sz + 0.42, anthracite, skip="b")
                k_in.span(-2.08, -1.90, 0.055, 0.068, sz + 0.04, sz + 0.38, warm_emit, skip="b")

    fac(
        k, "f", w, d, 0.52, h, wall_rose,
        [(u, z, 1.24, 1.46, "pvc2") for u in (2.62, -2.90) for z in fz]
        + [(-0.40, z, 2.26, 1.46, "pvc3t") for z in fz[1:]],
        doors=[(-0.40, 1.54, 2.38, oak_door, dict(v=0.06, leafs=2, canopy=cream_stone))],
        frame=pvc_warm,
        trim=cream_stone,
        extra=front_extra,
    )

    for s in ("l", "r"):
        def side_extra(k_in, L, side_tag=s):
            for px in (-L / 2 + 0.16, L / 2 - 0.16):
                k_in.span(px - 0.16, px + 0.16, 0.0, 0.08, 0.52, h - 0.10, cream_stone, skip="bd")
            if lod <= 1:
                k_in.downpipe(-L / 2 + 0.32, 0.08, h - 0.05)
            if k_in.hi and side_tag == "r":
                # Two lived-in split-AC condensers on the east/visible side facade
                k_in.ac(0.20, 4.10, y=0.0)
                k_in.ac(-0.35, 7.20, y=0.0)

        fac(
            k, s, w, d, 0.52, h, wall_rose,
            [(u, z, 1.24, 1.42, "pvc2") for u in (-2.58, 2.58) for z in fz],
            frame=pvc_warm,
            trim=cream_stone,
            extra=side_extra,
        )

    fac(
        k, "b", w, d, 0.52, h, wall_rose,
        [(u, z, 1.30, 1.42, "pvc2") for u in (-2.62, 2.62) for z in fz]
        + [(0.0, z - 0.85, 1.42, 2.22, "pvc2t", dict(sill=False)) for z in fz[1:]],
        frame=pvc_warm,
        trim=cream_stone,
        extra=lambda k_in, L: [k_in.balcony(0.0, z - 0.90, 2.65, 1.02, "iron") for z in fz[1:]],
    )

    # ---- 2. Cut-Stone Subasman Plinth, Floor Stringcourses & Stepped Roof Cornice ----
    k.band(w, d, 0.0, 0.46, 0.075, cut_plinth, bevel=0.012 if k.hi else 0)
    k.band(w, d, 0.46, 0.54, 0.095, cream_stone, bevel=0.010 if k.hi else 0)
    for z in (3.40, 6.50):
        k.band(w, d, z, z + 0.16, 0.075, cream_stone, bevel=0.010 if k.hi else 0)
    k.band(w, d, h - 0.14, h + 0.10, 0.22, cream_stone, bevel=0.015 if k.hi else 0)

    # ---- 3. Hipped Terracotta Roof, Brick Chimney & Authentic Turkish Rooftop Solar Heater ----
    k.hip(w, d, h + 0.10, 1.35, 0.40, roof_tile, fascia=0.16)
    k.chimney(1.85, 1.25, h + 0.58, 1.42)

    if lod <= 1:
        # Rooftop solar water-heater tank + angled collector panel on south-facing roof slope!
        # Classic Istanbul skyline detail visible behind Shop 58!
        sx, sy, sz = -1.35, 1.55, h + 0.72
        k.cyl((sx - 0.72, sy - 0.22, sz + 0.62), (sx + 0.72, sy - 0.22, sz + 0.62), 0.21, 0.21, 10 if k.hi else 6, galv_steel)
        # Galvanized tripod support struts
        for dx in (-0.56, 0.56):
            k.beam((sx + dx, sy - 0.22, sz + 0.44), (sx + dx, sy - 0.22, sz - 0.10), 0.036, 0.036, anthracite, caps=False)
            k.beam((sx + dx, sy + 0.62, sz + 0.04), (sx + dx, sy + 0.62, sz - 0.34), 0.036, 0.036, anthracite, caps=False)
        # Sloped flat-plate collector box
        k.face(
            [(sx + 0.68, sy + 0.72, sz + 0.08), (sx - 0.68, sy + 0.72, sz + 0.08),
             (sx - 0.68, sy - 0.12, sz + 0.54), (sx + 0.68, sy - 0.12, sz + 0.54)],
            solar_glass,
        )
        if k.hi:
            k.beam((sx - 0.70, sy + 0.72, sz + 0.06), (sx + 0.70, sy + 0.72, sz + 0.06), 0.045, 0.045, anthracite)
            k.beam((sx - 0.70, sy - 0.12, sz + 0.53), (sx + 0.70, sy - 0.12, sz + 0.53), 0.045, 0.045, anthracite)

    ob = k.build(f"Sultanbeyli_PinkApartman_LOD{lod}", ao=2.4, ground=True, rays=20 if lod == 0 else 10)
    return ob, k.tris()


# ==============================================================================
# 3. PROP PLANTER (Architectural Istanbul Limestone & Anthracite Municipal Planter)
# ==============================================================================

def build_planter_lod(lod):
    k = K(lod=lod, seed=58105)

    # Exact 1.62 x 0.80 x 0.72 m footprint matching IslandThemeOverhaul BoxCollider!
    travertine = Mat(STONE, "#CBC2B0")           # Warm Istanbul travertine concrete-stone trough
    trav_dark = Mat(STONE, "#B5AC9A")            # Recessed trough side coffer panels
    basalt_base = Mat(STONE, "#5B5852")          # Shadow-gap dark basalt plinth foot (0..0.09 m)
    coping_stone = Mat(STONE, "#DDD5C4")         # Chamfered top coping ledge (0.40..0.47 m)
    anthracite = Mat(PMETAL, "#25292E")          # RAL 7016 corner straps & tie-bands (matches Bench/ATM/Shop 58!)
    galv_bolt = Mat(METAL, "#AFB5BA")            # Galvanized corner strap rivets
    soil_dark = Mat(SOIL, "#4A3A2B")             # Rich damp potting soil
    leaf_mid = Mat(LEAF, "#4A6C39")              # Mediterranean boxwood / rosemary foliage
    leaf_dark = Mat(LEAF, "#39562C")             # Shaded lower foliage clusters
    leaf_hi = Mat(LEAF, "#618247")               # Sunlit young shoots
    bloom_cream = Mat(FABRIC, "#DFD4BC")         # Subtle muted cream lavender/olive buds (NO neon colors!)
    bloom_terra = Mat(FABRIC, "#B05C49")         # Subtle terracotta geranium buds

    # ---- 1. Recessed Basalt Foot Plinth (0.00..0.09 m) ----
    k.span(-0.74, 0.74, -0.33, 0.33, 0.0, 0.09, basalt_base, skip="td")

    # ---- 2. Main Architectural Stone Planter Trough (0.09..0.41 m) ----
    k.span(-0.78, 0.78, -0.37, 0.37, 0.09, 0.41, travertine, skip="td")
    # Recessed horizontal coffer inset bands on front/back faces (gives strong shadow relief at 4.6 m!)
    if lod <= 1:
        k.span(-0.62, 0.62, 0.368, 0.382, 0.14, 0.35, trav_dark, skip="b")
        k.span(-0.62, 0.62, -0.382, -0.368, 0.14, 0.35, trav_dark, skip="f")

    # ---- 3. Overhanging Chamfered Coping Rim (0.41..0.47 m) & Inner Soil Bed ----
    # Build hollow rim walls so soil sits 4 cm recessed inside the stone coping (skip hidden faces!)
    rim_z0, rim_z1 = 0.41, 0.475
    k.span(-0.81, 0.81, 0.28, 0.40, rim_z0, rim_z1, coping_stone, skip="d")
    k.span(-0.81, 0.81, -0.40, -0.28, rim_z0, rim_z1, coping_stone, skip="d")
    k.span(-0.81, -0.69, -0.28, 0.28, rim_z0, rim_z1, coping_stone, skip="fb d")
    k.span(0.69, 0.81, -0.28, 0.28, rim_z0, rim_z1, coping_stone, skip="fb d")
    # Recessed dark soil bed at z = 0.425
    k.face([(-0.70, -0.29, 0.425), (0.70, -0.29, 0.425), (0.70, 0.29, 0.425), (-0.70, 0.29, 0.425)], soil_dark)

    # ---- 4. RAL 7016 Anthracite Corner Straps (Shared Street Furniture Motif) ----
    if lod <= 1:
        for sx in (-0.785, 0.785):
            for sy in (-0.375, 0.375):
                k.span(sx - 0.026, sx + 0.026, sy - 0.026, sy + 0.026, 0.085, 0.415, anthracite, skip="td")

    # ---- 5. Layered Sculptural Mediterranean Boxwood / Rosemary Foliage (z = 0.42..0.72 m) ----
    if k.hi:
        # 3 overlapping sculpted organic shrub cushions (sub=0 + WK leaf cards -> ~590 tris total, under 650!)
        shrub_specs = (
            (-0.44,  0.01, 0.56, (0.31, 0.24, 0.145), leaf_dark, 0, 11),
            ( 0.00, -0.02, 0.59, (0.34, 0.25, 0.160), leaf_mid,  0, 12),
            ( 0.44,  0.01, 0.56, (0.31, 0.24, 0.145), leaf_hi,   0, 13),
        )
        for cx, cy, cz, rad, mat, sub_lvl, sd in shrub_specs:
            k.blob((cx, cy, cz), rad, mat, sub=sub_lvl, jitter=0.14, seed=sd)
        # Subtle muted botanical buds nested into the crown
        for idx, (bx, by, bz) in enumerate(((-0.36, 0.05, 0.68), (0.36, -0.04, 0.69))):
            bm = bloom_terra if idx % 2 == 0 else bloom_cream
            k.span(bx - 0.036, bx + 0.036, by - 0.030, by + 0.030, bz - 0.021, bz + 0.021, bm, skip="d")
    elif lod == 1:
        for cx, mat, sd in ((-0.42, leaf_dark, 21), (0.0, leaf_mid, 22), (0.42, leaf_hi, 23)):
            k.blob((cx, 0.0, 0.57), (0.31, 0.25, 0.15), mat, sub=0, jitter=0.10, seed=sd)
    else:
        # LOD2 ultra-low-poly faceted hedge crown
        k.span(-0.68, 0.68, -0.25, 0.25, 0.45, 0.68, leaf_mid)
        k.span(-0.56, 0.56, -0.18, 0.18, 0.68, 0.72, leaf_hi)

    ob = k.build(f"Prop_Planter_LOD{lod}", ao=0.55, ground=True, rays=18 if lod == 0 else 10)
    return ob, k.tris()


# ==============================================================================
# RUNNER: BUILD, QA, STUDIO RENDER & EXPORT ALL 3 ASSETS
# ==============================================================================

def run_one_asset(asset_id, unity_name, category, subtier, wip_subdir, export_subdir,
                  builder_fn, gameplay_dist, expected_dims=None):
    wip_dir = os.path.join(REPO_ROOT, "Art", "_WIP", wip_subdir, asset_id)
    export_fbx_path = os.path.join(REPO_ROOT, "Art", "_Exports", export_subdir, f"{unity_name}.fbx")
    col_name = f"Tur3_{unity_name}"

    os.makedirs(wip_dir, exist_ok=True)
    os.makedirs(os.path.dirname(export_fbx_path), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    col = bpy.data.collections.new(col_name)
    bpy.context.scene.collection.children.link(col)

    lod_objs = []
    for lod in (0, 1, 2):
        ob, _tris = builder_fn(lod)
        for c in list(ob.users_collection):
            c.objects.unlink(ob)
        col.objects.link(ob)
        lod_objs.append(ob)

    blend_path = os.path.join(wip_dir, f"{asset_id}.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    for o in lod_objs:
        o.hide_render = not o.name.endswith("_LOD0")
    renders = studio_qa_render.render_qa_sheets(
        out_dir=wip_dir,
        front_axis="+Y",
        target_collection=col_name,
        gameplay_distance_m=gameplay_dist,
    )
    for o in lod_objs:
        o.hide_render = False
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    qa_path = os.path.join(wip_dir, "blender_qa.json")
    qa_kwargs = dict(
        category=category,
        subtier=subtier,
        preset_name="worldkit",
        target_collection=col_name,
        output_json_path=qa_path,
    )
    if expected_dims is not None:
        qa_kwargs["expected_dimensions_m"] = expected_dims
    qa_rep = asset_qa.run_asset_qa(**qa_kwargs)
    if qa_rep["status"] != "PASSED":
        raise RuntimeError(f"{unity_name} Blender QA FAILED: {qa_rep['errors']}")

    exp_info = export_fbx.export_asset_fbx(
        out_fbx_path=export_fbx_path,
        preset_name="worldkit",
        target_collection=col_name,
    )

    manifest = {
        "asset_id": asset_id,
        "target_unity_name": unity_name,
        "category": category,
        "subtier": subtier,
        "export_preset": "worldkit",
        "shader_family": "GRIDROAM/WorldKit",
        "blend_file": blend_path,
        "fbx_file": export_fbx_path,
        "qa_status": qa_rep["status"],
        "errors": qa_rep["errors"],
        "warnings": qa_rep["warnings"],
        "lod_triangles": qa_rep["metrics"]["lod_triangles"],
        "dimensions_m": qa_rep["metrics"]["dimensions_m"],
        "bounds_min_m": qa_rep["metrics"]["bounds_min_m"],
        "bounds_max_m": qa_rep["metrics"]["bounds_max_m"],
        "lod0_draw_calls": qa_rep["metrics"]["lod0_draw_calls"],
        "renders": renders,
        "export_info": exp_info,
    }
    with open(os.path.join(wip_dir, "asset_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)

    print(f"[TUR3 SELMAN COMPLETE] {unity_name}:", json.dumps({
        "status": qa_rep["status"],
        "lods": qa_rep["metrics"]["lod_triangles"],
        "dims": qa_rep["metrics"]["dimensions_m"],
        "warnings": qa_rep["warnings"],
    }))
    return manifest


def main():
    only = None
    if "--only" in sys.argv:
        idx = sys.argv.index("--only")
        if idx + 1 < len(sys.argv):
            only = sys.argv[idx + 1].lower()

    results = []
    if only in (None, "garage73"):
        results.append(run_one_asset(
            asset_id="env_garage73_selman",
            unity_name="Sultanbeyli_Garage73_LilacGate",
            category="environment",
            subtier="walkable_hero_building",
            wip_subdir="Environment",
            export_subdir="Environment",
            builder_fn=build_garage73_lod,
            gameplay_dist=13.0,
        ))
    if only in (None, "pink"):
        results.append(run_one_asset(
            asset_id="env_pinkApartman_selman",
            unity_name="Sultanbeyli_PinkApartman",
            category="environment",
            subtier="walkable_hero_building",
            wip_subdir="Environment",
            export_subdir="Environment",
            builder_fn=build_pink_apartman_lod,
            gameplay_dist=16.5,
        ))
    if only in (None, "planter"):
        results.append(run_one_asset(
            asset_id="prop_planter_selman",
            unity_name="Prop_Planter",
            category="props",
            subtier="street_furniture",
            wip_subdir="Props",
            export_subdir="Props",
            builder_fn=build_planter_lod,
            gameplay_dist=3.8,
            expected_dims=(1.62, 0.80, 0.72),
        ))
    print("[TUR3 SELMAN KIT SUMMARY]", json.dumps([
        {"name": r["target_unity_name"], "status": r["qa_status"], "lods": r["lod_triangles"]}
        for r in results
    ], indent=2))


if __name__ == "__main__":
    main()
