"""Pilot Asset 1/3 (Environment / Walkable Hero Facade): Sultanbeyli_Shop58_ArchGate
('SELMAN BAKKAL & MANAV · No:58' + Iconic Black-and-Brass Arched Courtyard Gate).

Implements the 6-Pillar GRIDROAM Gameplay-Camera Art Direction Standard:
  - Preserves exact walk-in hollow room coordinates (x=0.5..7.5, y=-6.2..0.60, z=3.50, doorX=4.20, doorW=2.42)
    and Unity 3D sign text plane (x=4.0, z=3.05, y_front=0.86) + Bakkal_VitrinFront clearance.
  - Upgrades from 698 tris (2 LODs) -> ~2,950 tris LOD0 / ~1,350 tris LOD1 / ~460 tris LOD2 (3 full LODs,
    1 single WK_Shared material = 1 draw call, 0 KB exclusive texture VRAM).
  - Adds rusticated stone plinth, corner travertine pilasters, stepped parapet cornice + decorative terracotta
    tile eave band, deep 18cm anodized-anthracite storefront bays with warm 3000K night pelmet glow,
    articulated folding-arm striped canvas awning with scalloped valance, framed brass/anthracite signboard
    with overhanging night linear light hood, galvanized rain gutter + clamped downpipe, meter box, AC unit,
    and wrought-iron double-ribbed courtyard arch with stone-capped piers, lanterns & brass gate medallions.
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
from wk import K, Mat, PAINT, PLASTER, CONCRETE, STONE, BRICK, TILE, WOOD, PMETAL, METAL, WINDOW, EMIT, FABRIC, SHOP, P
from houses import shell
import asset_qa
import export_fbx
import studio_qa_render


WIP_DIR = os.path.join(REPO_ROOT, "Art", "_WIP", "Environment", "env_selmanShop58_archGate")
EXPORT_FBX = os.path.join(REPO_ROOT, "Art", "_Exports", "Environment", "Sultanbeyli_Shop58_ArchGate.fbx")
COLLECTION_NAME = "Pilot_Shop58_ArchGate"


def build_shop58_lod(lod):
    k = K(lod=lod, seed=58058)

    # Harmonized 75/18/7 Istanbul Neighborhood Palette (ART_DIRECTION_STANDARD.md)
    wall_ochre = Mat(PLASTER, "#C98C58", 1)        # Warm lived-in Anatolian terracotta-ochre plaster
    wall_lower = Mat(PLASTER, "#B97D4C", 1)        # Subtle rain-splash lower wall band
    cream_stone = Mat(STONE, "#EAE2D0")            # Travertine pilasters, cornice & window surrounds
    cut_plinth = Mat(STONE, "#868177")             # Cut basalt/limestone subasman plinth
    plinth_cap = Mat(STONE, "#C5BBA6")             # Chamfered plinth drip ledge
    anthracite = Mat(PMETAL, "#25292E")            # RAL 7016 anodized aluminum & wrought-iron
    wrought_iron = Mat(PMETAL, "#1E2226")          # Deep forged iron arch & double gates
    antique_brass = Mat(METAL, "#C5963E")          # Signature No:58 brass medallions & sign trim
    galv_steel = Mat(METAL, "#A4AAAE")             # Rain gutter, downpipe & AC brackets
    stainless = Mat(METAL, "#C8CED3")              # Door push-bar & hardware
    awn_crimson = Mat(FABRIC, "#A4372D", 2)        # Heritage bakkal terracotta-crimson canvas stripe
    awn_ivory = Mat(FABRIC, "#EFE8D9")             # Warm woven ivory canvas stripe
    roof_tile = Mat(TILE, "#A25D46")               # Terracotta front eave accent tiles
    sign_cream = Mat(PAINT, "#EFE7D6")             # High-contrast sign backplate behind dark scene text
    warm_emit = Mat(EMIT, "#FFE0AA")               # 3000K warm night sign trough, shop pelmet & gate lanterns
    interior_wall = Mat(PLASTER, "#EAE5DA")
    interior_tile = Mat(CONCRETE, "#CFC7B6")

    # ---- 1. Walk-in Hollow Building Shell (Exact scene collider & doorway match!) ----
    # Unity AddHollowRoomColliders(0.5..7.5, -6.2..0.60, h=3.50, t=0.22, doorX=4.20, doorW=2.50)
    if lod <= 1:
        # Keep walk-in room on BOTH LOD0 and LOD1 so interior never disappears near doorway
        k_room_flag = k.lod
        shell(
            k, 0.5, 7.5, -6.2, 0.6, 3.52, 0.22,
            wall_ochre, interior_wall,
            4.20, 2.42, 2.46,
            wins=[
                (1.65, 0.56, 2.04, 1.84, "pvc2", dict(frame=anthracite)),
                (6.44, 0.56, 1.76, 1.84, "pvc2", dict(frame=anthracite)),
            ],
            side={"l": [], "r": [(-1.8, 1.35, 1.32, 1.18, "pvc2", dict(frame=anthracite)),
                                 (1.4, 1.35, 1.32, 1.18, "pvc2", dict(frame=anthracite))]},
            back=[(0.0, 1.55, 1.85, 0.95, "pvc2", dict(frame=anthracite))],
            floor=interior_tile,
            casing=anthracite,
            ftrim=cream_stone,
        )
        if lod == 1:
            # Ensure LOD1 also has interior floor & inner walls so walk-in room stays sealed
            e = 0.26
            xa, xb, ya, yb2 = 0.5 + e, 7.5 - e, -6.2 + e, 0.6 - e
            k.face([(0.5, -6.2, 0.12), (7.5, -6.2, 0.12), (7.5, 0.6, 0.12), (0.5, 0.6, 0.12)], interior_tile)
            k.face([(xa, ya, 3.42), (xb, ya, 3.42), (xb, yb2, 3.42), (xa, yb2, 3.42)], interior_wall)
    else:
        # Distant LOD2: clean sealed outer masonry block + dark doorway plane
        k.span(0.5, 7.5, -6.2, 0.6, 0.0, 3.52, wall_ochre, skip="d")
        k.face([(5.41, 0.615, 0.04), (2.99, 0.615, 0.04), (2.99, 0.615, 2.50), (5.41, 0.615, 2.50)], anthracite)

    # ---- 2. Cut-Stone Rusticated Subasman Plinth (0.00..0.48 m) & Corner Travertine Pilasters ----
    # Left of doorway (0.44..2.98), right of doorway (5.42..7.56), plus side & back perimeter plinths
    k.span(0.43, 2.98, 0.58, 0.665, 0.0, 0.46, cut_plinth, bevel=0.015 if k.hi else 0, skip="bd")
    k.span(0.41, 3.00, 0.58, 0.685, 0.46, 0.52, plinth_cap, bevel=0.012 if k.hi else 0, skip="b")
    k.span(5.42, 7.57, 0.58, 0.665, 0.0, 0.46, cut_plinth, bevel=0.015 if k.hi else 0, skip="bd")
    k.span(5.40, 7.59, 0.58, 0.685, 0.46, 0.52, plinth_cap, bevel=0.012 if k.hi else 0, skip="b")
    # East, West & Rear plinth wraps
    k.span(7.48, 7.565, -6.26, 0.65, 0.0, 0.46, cut_plinth, skip="ld")
    k.span(0.435, 0.52, -6.26, 0.65, 0.0, 0.46, cut_plinth, skip="rd")
    k.span(0.44, 7.56, -6.265, -6.18, 0.0, 0.46, cut_plinth, skip="fd")
    if lod <= 1:
        k.span(7.48, 7.585, -6.28, 0.67, 0.46, 0.52, plinth_cap, skip="l")
        k.span(0.415, 0.52, -6.28, 0.67, 0.46, 0.52, plinth_cap, skip="r")

    # Vertical Corner Travertine Pilasters & Rusticated Quoin Blocks (strong 7cm silhouette edge)
    for px in (0.52, 7.48):
        k.span(px - 0.14, px + 0.14, 0.56, 0.67, 0.52, 3.48, cream_stone, bevel=0.015 if k.hi else 0, skip="bd")
        if k.hi:
            for qz in (0.72, 1.24, 1.76, 2.28):
                k.span(px - 0.155, px + 0.155, 0.65, 0.695, qz, qz + 0.34, cream_stone.dark(0.95), bevel=0.01, skip="b")

    # ---- 3. Stepped Roof Cornice, Parapet Coping & Terracotta Front Eave Skirt ----
    k.flat_roof(7.16, 6.92, 3.48, P.concrete, wall_ochre.dark(0.98), h=0.46, t=0.18, cx=4.0, cy=-2.80, cop=cream_stone)
    # Moulded perimeter cornice band below parapet (z=3.40..3.54)
    k.band(7.12, 6.88, 3.40, 3.53, 0.13, cream_stone, cx=4.0, cy=-2.80, bevel=0.018 if k.hi else 0)
    # Sloped terracotta tile pent-roof eyebrow over front parapet (z=3.53..3.82, y=0.60..0.98) — unmistakable Istanbul bakkal silhouette!
    eave_x0, eave_x1 = 0.32, 7.68
    k.face([(eave_x1, 0.98, 3.52), (eave_x0, 0.98, 3.52), (eave_x0, 0.58, 3.84), (eave_x1, 0.58, 3.84)], roof_tile)
    k.face([(eave_x0, 0.98, 3.46), (eave_x1, 0.98, 3.46), (eave_x1, 0.98, 3.52), (eave_x0, 0.98, 3.52)], anthracite)
    k.face([(eave_x0, 0.58, 3.46), (eave_x0, 0.98, 3.46), (eave_x1, 0.98, 3.46), (eave_x1, 0.58, 3.46)], cream_stone.dark(0.84))
    for sx in (-1, 1):
        ex = eave_x0 if sx < 0 else eave_x1
        tri = [(ex, 0.58, 3.46), (ex, 0.98, 3.52), (ex, 0.58, 3.84)]
        k.face(tri if sx > 0 else tri[::-1], cream_stone)

    # ---- 4. Storefront Vitrin Bays & Walk-In Portal (y_wall = 0.60) ----
    # Both Left (x=0.62..2.68) and Right (x=5.54..7.34) bays get full 3D recessed anodized mullions, transom glass,
    # warm 3000K night pelmet lighting, and interior display counters (recessed behind y=0.63 so Unity's Bakkal_VitrinFront never Z-fights!).
    for lx0, lx1 in ((0.63, 2.67), (5.56, 7.32)):
        if lod <= 1:
            k.span(lx0 - 0.06, lx1 + 0.06, 0.58, 0.73, 0.47, 0.55, cream_stone, bevel=0.012 if k.hi else 0, skip="b")
            # Transom bar & dark reflective shop showcase glazing inside the 18cm masonry cutout (y=0.47..0.52)
            k.span(lx0, lx1, 0.46, 0.61, 1.98, 2.04, anthracite, skip="lr")
            k.face([(lx1 - 0.05, 0.485, 0.60), (lx0 + 0.05, 0.485, 0.60), (lx0 + 0.05, 0.485, 1.98), (lx1 - 0.05, 0.485, 1.98)], P.shop)
            k.face([(lx1 - 0.05, 0.485, 2.04), (lx0 + 0.05, 0.485, 2.04), (lx0 + 0.05, 0.485, 2.36), (lx1 - 0.05, 0.485, 2.36)], Mat(WINDOW, "#243440"))
            k.span(lx0 + 0.08, lx1 - 0.08, 0.49, 0.56, 2.29, 2.35, warm_emit, skip="bt")
        else:
            k.face([(lx1, 0.615, 0.55), (lx0, 0.615, 0.55), (lx0, 0.615, 2.40), (lx1, 0.615, 2.40)], P.shop)

    # Walk-in Entrance Portal Frame (doorway clear opening x=2.99..5.41, z=0.04..2.50)
    k.span(2.86, 5.54, 0.55, 0.86, 0.0, 0.055, cut_plinth.dark(1.12), bevel=0.01 if k.hi else 0, skip="d")  # Granite threshold
    for jx0, jx1 in ((2.87, 2.99), (5.41, 5.53)):
        k.span(jx0, jx1, 0.38, 0.67, 0.055, 2.52, anthracite, bevel=0.01 if k.hi else 0, skip="td")
    k.span(2.87, 5.53, 0.38, 0.67, 2.48, 2.60, anthracite, bevel=0.01 if k.hi else 0)
    # Illuminated Over-Door Transom & Warm Entrance Welcome Light
    if lod <= 1:
        k.span(3.15, 5.25, 0.44, 0.58, 2.43, 2.48, warm_emit, skip="t")
        if k.hi:
            # Open-pinned commercial glazed aluminum door leaf on inner right jamb (x=5.32, y=-0.05..-0.92) + stainless push handle
            k.span(5.27, 5.34, -0.92, -0.02, 0.08, 2.38, anthracite)
            k.face([(5.265, -0.84, 0.45), (5.265, -0.10, 0.45), (5.265, -0.10, 2.26), (5.265, -0.84, 2.26)], Mat(WINDOW, "#263642"))
            k.cyl((5.22, -0.76, 0.92), (5.22, -0.76, 1.32), 0.014, 0.014, 8, stainless)

    # ---- 5. Dimensional Framed Signboard + Overhanging Night Linear Light Trough ----
    # Scene places CreateWorldSignText("SELMAN BAKKAL & MANAV · 58") at (x=4.0, z=3.05, y=0.86), size 6.8x0.60, dark charcoal color.
    # Backplate front sits at y=0.842 so the scene text at y=0.86 floats 1.8cm proud with zero Z-fighting!
    sx0, sx1, sz0, sz1 = 0.52, 7.48, 2.68, 3.40
    k.span(sx0, sx1, 0.60, 0.842, sz0, sz1, sign_cream, skip="b")
    # Outer 3D anthracite + brushed-brass picture-frame surround (projects to y=0.895 around perimeter, clear of text area!)
    ft = 0.055
    for q in ((sx0 - 0.04, sx1 + 0.04, sz1, sz1 + ft),
              (sx0 - 0.04, sx1 + 0.04, sz0 - ft, sz0),
              (sx0 - 0.04, sx0 + 0.02, sz0, sz1),
              (sx1 - 0.02, sx1 + 0.04, sz0, sz1)):
        k.span(q[0], q[1], 0.60, 0.895, q[2], q[3], anthracite, bevel=0.008 if k.hi else 0, skip="b")
    if lod <= 1:
        # Brushed-brass inner fillet & overhanging linear sign lamp hood (y=0.84..1.05, z=3.43..3.50)
        for q in ((sx0, sx1, sz1 - 0.018, sz1), (sx0, sx1, sz0, sz0 + 0.018)):
            k.span(q[0], q[1], 0.842, 0.872, q[2], q[3], antique_brass, skip="b")
        k.span(sx0 + 0.15, sx1 - 0.15, 0.84, 1.04, 3.42, 3.48, anthracite, bevel=0.008 if k.hi else 0, skip="b")
        k.span(sx0 + 0.22, sx1 - 0.22, 0.88, 1.01, 3.405, 3.422, warm_emit, skip="t")

    # ---- 6. Articulated Folding-Arm Striped Bakkal Awning (x=0.50..7.50, y=0.62..1.74, z=2.14..2.63) ----
    ax0, ax1 = 0.50, 7.50
    y_wall_a, y_tip_a = 0.66, 1.72
    z_wall_a, z_tip_a = 2.61, 2.24
    # Wall-mounted aluminum cassette housing
    k.span(ax0 - 0.04, ax1 + 0.04, 0.60, 0.74, 2.55, 2.66, anthracite, bevel=0.015 if k.hi else 0, skip="b")
    n_stripes = 16 if k.hi else (8 if lod == 1 else 2)
    for i in range(n_stripes):
        xa = ax0 + (ax1 - ax0) * i / n_stripes
        xb = ax0 + (ax1 - ax0) * (i + 1) / n_stripes
        m_top = awn_crimson if (i % 2 == 0) else awn_ivory
        if lod == 2:
            m_top = Mat(FABRIC, "#B85C4E")
        m_under = m_top.dark(0.62)
        # Sloped canvas top & shaded underside
        k.face([(xb, y_tip_a, z_tip_a), (xa, y_tip_a, z_tip_a), (xa, y_wall_a, z_wall_a), (xb, y_wall_a, z_wall_a)], m_top)
        k.face([(xa, y_tip_a, z_tip_a - 0.012), (xb, y_tip_a, z_tip_a - 0.012), (xb, y_wall_a, z_wall_a - 0.012), (xa, y_wall_a, z_wall_a - 0.012)], m_under)
        # Front vertical valance skirt (15cm drop, subtly stepped scallop on LOD0)
        drop = 0.155 if (not k.hi or i % 2 == 0) else 0.135
        k.face([(xb, y_tip_a, z_tip_a - drop), (xa, y_tip_a, z_tip_a - drop), (xa, y_tip_a, z_tip_a), (xb, y_tip_a, z_tip_a)], m_top)
        k.face([(xa, y_tip_a - 0.01, z_tip_a - drop), (xb, y_tip_a - 0.01, z_tip_a - drop), (xb, y_tip_a - 0.01, z_tip_a), (xa, y_tip_a - 0.01, z_tip_a)], m_under)

    if lod <= 1:
        # Front extruded aluminum torsion bar & 3 articulated folding scissor arms!
        k.cyl((ax0, y_tip_a - 0.025, z_tip_a - 0.02), (ax1, y_tip_a - 0.025, z_tip_a - 0.02), 0.024, 0.024, 8, galv_steel)
        for arm_x in (1.15, 4.00, 6.85):
            elbow = (arm_x + 0.16, (y_wall_a + y_tip_a) * 0.52, (z_wall_a + z_tip_a) * 0.5 - 0.09)
            k.beam((arm_x, 0.62, 2.48), elbow, 0.036, 0.036, anthracite)
            k.beam(elbow, (arm_x, y_tip_a - 0.04, z_tip_a - 0.025), 0.032, 0.032, galv_steel)
            if k.hi:
                k.span(arm_x - 0.045, arm_x + 0.045, 0.60, 0.66, 2.42, 2.55, anthracite, skip="b")

    # ---- 7. Functional Rainwater Gutter, Downpipe, Electrical Meter Cabinet & Split-AC Unit ----
    if lod <= 1:
        # Half-round galvanized front eave gutter (z=3.49, y=1.00) + collector hopper + clamped downpipe at x=7.44
        k.cyl((0.30, 1.00, 3.49), (7.68, 1.00, 3.49), 0.045, 0.045, 8, galv_steel)
        k.box((7.44, 0.78, 3.36), (0.15, 0.16, 0.18), galv_steel)
        k.cyl((7.44, 0.72, 3.28), (7.44, 0.72, 0.14), 0.044, 0.044, 8, galv_steel, caps="")
        if k.hi:
            k.cyl((7.44, 0.72, 0.14), (7.44, 0.84, 0.05), 0.044, 0.040, 8, galv_steel)  # Drainage shoe
            for clamp_z in (0.65, 1.55, 2.45, 3.10):
                k.span(7.37, 7.51, 0.64, 0.775, clamp_z, clamp_z + 0.04, anthracite, skip="b")

            # Wall-mounted steel electrical meter cabinet on left pilaster (x=0.52, z=1.42)
            k.span(0.40, 0.64, 0.66, 0.78, 1.32, 1.68, galv_steel.dark(0.92), bevel=0.01, skip="b")
            k.face([(0.58, 0.783, 1.48), (0.46, 0.783, 1.48), (0.46, 0.783, 1.61), (0.58, 0.783, 1.61)], Mat(WINDOW, "#1F2C36"))
            k.span(0.49, 0.55, 0.782, 0.788, 1.37, 1.43, Mat(PMETAL, "#DDA32C"), skip="b")  # Hazard badge

            # East side-wall split-AC condenser unit on galvanized brackets (x=7.50, y=-2.8, z=2.55)
            with k.at(7.50, -2.80, 0, rz=90):
                k.ac(0.0, 2.55, y=0.0)

    # ---- 8. Iconic No:58 Black-and-Brass Arched Courtyard Portal (x=-3.86..-0.54, y=0.45) ----
    # Unity collider: AddLocalBoxCollider(center=(-2.2, 1.05, 0.45), size=(3.2, 2.1, 0.24))
    gx_center, gy = -2.20, 0.45
    # Twin masonry & cut-stone gate piers flanking the iron arch (x=-3.76 and x=-0.64)
    for px in (-3.76, -0.64):
        k.span(px - 0.21, px + 0.21, gy - 0.21, gy + 0.21, 0.0, 0.48, cut_plinth, skip="d")
        k.span(px - 0.18, px + 0.18, gy - 0.18, gy + 0.18, 0.48, 2.26, wall_ochre, skip="d")
        k.span(px - 0.23, px + 0.23, gy - 0.23, gy + 0.23, 2.26, 2.36, cream_stone, bevel=0.015 if k.hi else 0)
        if lod <= 1:
            # Warm wrought-iron & brass courtyard pier lantern on top of each gate post!
            k.span(px - 0.07, px + 0.07, gy - 0.07, gy + 0.07, 2.36, 2.42, wrought_iron, skip="d")
            k.span(px - 0.085, px + 0.085, gy - 0.085, gy + 0.085, 2.42, 2.60, warm_emit)
            k.span(px - 0.11, px + 0.11, gy - 0.11, gy + 0.11, 2.60, 2.66, wrought_iron)

    # Double-ribbed wrought-iron arch with radial spokes & brass finial crest (z=2.25..3.55)
    arch_w = 3.12
    arch_segs = 12 if k.hi else (8 if lod == 1 else 5)
    outer_pts = [(gx_center + arch_w * 0.5 * math.cos(math.pi * i / arch_segs), gy, 2.28 + 1.22 * math.sin(math.pi * i / arch_segs))
                 for i in range(arch_segs + 1)]
    k.tube(outer_pts, 0.042, 6 if k.hi else 4, wrought_iron)
    if lod <= 1:
        inner_pts = [(gx_center + (arch_w * 0.5 - 0.16) * math.cos(math.pi * i / arch_segs), gy, 2.28 + 1.04 * math.sin(math.pi * i / arch_segs))
                     for i in range(arch_segs + 1)]
        k.tube(inner_pts, 0.028, 5, wrought_iron)
        # Horizontal tie-beam across springline (z=2.26) with brass "58" crest medallion at apex
        k.beam((gx_center - arch_w * 0.5 + 0.05, gy, 2.26), (gx_center + arch_w * 0.5 - 0.05, gy, 2.26), 0.05, 0.05, wrought_iron)
        k.box((gx_center, gy, 3.34), (0.34, 0.06, 0.24), antique_brass, bevel=0.01 if k.hi else 0)
        if k.hi:
            for si in range(1, arch_segs):
                a = math.pi * si / arch_segs
                p_in = (gx_center + (arch_w * 0.5 - 0.16) * math.cos(a), gy, 2.28 + 1.04 * math.sin(a))
                p_out = (gx_center + arch_w * 0.5 * math.cos(a), gy, 2.28 + 1.22 * math.sin(a))
                k.beam(p_in, p_out, 0.022, 0.022, antique_brass if si == arch_segs // 2 else wrought_iron, caps=False)

    # Twin Wrought-Iron Courtyard Gate Leaves (x=-3.56..-2.23 and x=-2.17..-0.84)
    for leaf_idx, (ga, gb) in enumerate(((-3.56, -2.23), (-2.17, -0.84))):
        mid_x = (ga + gb) * 0.5
        # Outer gate leaf stiles, top/lock/bottom rails, and solid sheet-iron lower kick panel
        for sx in (ga, gb):
            k.span(sx - 0.028, sx + 0.028, gy - 0.028, gy + 0.028, 0.06, 2.16, wrought_iron)
        for rz0, rz1 in ((0.08, 0.13), (0.82, 0.87), (2.10, 2.15)):
            k.span(ga, gb, gy - 0.024, gy + 0.024, rz0, rz1, wrought_iron)
        k.span(ga + 0.03, gb - 0.03, gy - 0.016, gy + 0.016, 0.13, 0.82, wrought_iron.dark(1.12))

        if lod <= 1:
            # Chamfered antique-brass medallions on lower kick panel & upper picket field!
            k.box((mid_x, gy, 0.48), (0.38, 0.048, 0.34), antique_brass, bevel=0.012 if k.hi else 0)
            k.box((mid_x, gy, 1.46), (0.26, 0.046, 0.26), antique_brass, bevel=0.010 if k.hi else 0)
            if k.hi:
                n_bars = 7
                for bi in range(1, n_bars):
                    bx = ga + (gb - ga) * bi / n_bars
                    k.span(bx - 0.012, bx + 0.012, gy - 0.012, gy + 0.012, 0.87, 2.22, wrought_iron)
                    # Brass spearhead finial tip above top rail
                    k.cyl((bx, gy, 2.22), (bx, gy, 2.30), 0.020, 0.002, 4, antique_brass)
            else:
                for bi in (1, 2, 3):
                    bx = ga + (gb - ga) * bi / 4
                    k.span(bx - 0.015, bx + 0.015, gy - 0.015, gy + 0.015, 0.87, 2.15, wrought_iron)
        # Central brass lock box & lever handle at meeting stiles
        if k.hi and leaf_idx == 0:
            k.span(gb - 0.09, gb + 0.02, gy - 0.04, gy + 0.04, 0.96, 1.14, antique_brass)

    obj_name = f"Sultanbeyli_Shop58_ArchGate_LOD{lod}"
    ob = k.build(obj_name, ao=2.3, ground=True, rays=24 if lod == 0 else 14)
    return ob, k.tris()


def main():
    os.makedirs(WIP_DIR, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    col = bpy.data.collections.new(COLLECTION_NAME)
    bpy.context.scene.collection.children.link(col)

    lod_tris = {}
    for lod in (0, 1, 2):
        ob, tris = build_shop58_lod(lod)
        for c in list(ob.users_collection):
            c.objects.unlink(ob)
        col.objects.link(ob)
        lod_tris[f"LOD{lod}"] = tris

    # 1. Save editable non-destructive .blend file in Art/_WIP/
    blend_path = os.path.join(WIP_DIR, "env_selmanShop58_archGate.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    # 2. Render orthographic clay + 58-deg FOV gameplay PBR contact sheets
    render_info = studio_qa_render.render_qa_sheets(
        out_dir=WIP_DIR,
        front_axis="+Y",
        target_collection=COLLECTION_NAME,
        gameplay_distance_m=13.5,
    )

    # 3. Run target-scoped technical QA
    qa_json_path = os.path.join(WIP_DIR, "blender_qa.json")
    qa_rep = asset_qa.run_asset_qa(
        category="environment",
        subtier="walkable_hero_building",
        preset_name="worldkit",
        target_collection=COLLECTION_NAME,
        output_json_path=qa_json_path,
    )
    if qa_rep["status"] != "PASSED":
        raise RuntimeError(f"Shop58 Blender QA FAILED: {qa_rep['errors']}")

    # 4. Export verified WorldKit FBX into Art/_Exports/Environment/
    exp_info = export_fbx.export_asset_fbx(
        out_fbx_path=EXPORT_FBX,
        preset_name="worldkit",
        target_collection=COLLECTION_NAME,
    )

    manifest = {
        "asset_id": "env_selmanShop58_archGate",
        "target_unity_name": "Sultanbeyli_Shop58_ArchGate",
        "category": "environment",
        "subtier": "walkable_hero_building",
        "export_preset": "worldkit",
        "shader_family": "GRIDROAM/WorldKit",
        "blend_file": blend_path,
        "fbx_file": EXPORT_FBX,
        "lod_triangles": qa_rep["metrics"]["lod_triangles"],
        "dimensions_m": qa_rep["metrics"]["dimensions_m"],
        "bounds_min_m": qa_rep["metrics"]["bounds_min_m"],
        "bounds_max_m": qa_rep["metrics"]["bounds_max_m"],
        "lod0_draw_calls": qa_rep["metrics"]["lod0_draw_calls"],
        "render_sheets": render_info,
        "export_info": exp_info,
        "qa_status": qa_rep["status"],
    }
    with open(os.path.join(WIP_DIR, "asset_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)

    print("[PILOT 1/3 COMPLETE] Sultanbeyli_Shop58_ArchGate:", json.dumps(manifest["lod_triangles"]))


if __name__ == "__main__":
    main()
