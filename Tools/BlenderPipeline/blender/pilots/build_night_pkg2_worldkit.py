"""GRIDROAM Night Package 2 — 5 High-Impact WorldKit Assets (Buildings + Interiors + Street Props):
  1. Prop_StopTotem          (Companion IETT digital transit arrival totem @ all 6+ bus stops)
  2. Sultanbeyli_Dumpster    (Galvanized steel municipal wheelie dumpster @ every neighborhood street)
  3. Interior_MarketCounter  (Walk-in Bakkal / Market checkout counter w/ stainless deck, POS & impulse rack)
  4. Interior_GarageTools    (Garage 73 mechanic tool cabinet, pegboard wrench rack, vise & worklamp)
  5. Sultanbeyli_RustGarage63(Walk-in Selman neighborhood workshop garage #63 — stone plinth, corrugated roof, steel doors)

All 5 export 3 strict LODs (_LOD0/_LOD1/_LOD2), ONE shared WK_Shared material (1 draw call,
0 KB exclusive VRAM), full BVHTree ray-cast vertex AO, and exact 1:1 original footprint/collider preservation.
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

from wk import K, Mat, PAINT, PLASTER, CONCRETE, STONE, BRICK, TILE, WOOD, PMETAL, METAL, WINDOW, EMIT, P
from houses import shell
from buildings import PV
import asset_qa
import export_fbx


# Shared desaturated GRIDROAM Neighborhood PBR Materials
ANTHRACITE = Mat(PMETAL, "#262B32")
STEEL_DARK = Mat(PMETAL, "#3B424C")
GALV_STEEL = Mat(METAL,  "#A3AAB0")
GALV_DARK  = Mat(METAL,  "#7D848B")
STAINLESS  = Mat(METAL,  "#C2C9D0")
IETT_TEAL  = Mat(PMETAL, "#2A7A86")
IETT_BLUE  = Mat(PMETAL, "#25588A")
IETT_GOLD  = Mat(PMETAL, "#CFA036")
DUMP_GREEN = Mat(PMETAL, "#346446")
TOOL_RED   = Mat(PMETAL, "#A6342C")
WARM_WOOD  = Mat(WOOD,   "#8D6240")
DARK_WOOD  = Mat(WOOD,   "#68462C")
CREAM_CARD = Mat(PAINT,  "#EAE4D6")
WARM_LED   = Mat(EMIT,   "#FFE2AD")
LED_AMBER  = Mat(EMIT,   "#F2B854")
SCREEN_BLU = Mat(EMIT,   "#7AB8D4")
RUBBER_BLK = Mat(PMETAL, "#1C1E22")


# ==============================================================================
# 1. PROP_STOPTOTEM (Exact bounds: X -0.40..+0.40, Y -0.16..+0.16, Z 0.0..3.10)
# ==============================================================================
def build_stop_totem_lod(lod):
    k = K(lod=lod, seed=6101)
    # Bolted octagonal concrete/steel pedestal & flanged mast (Z=0..2.12)
    k.cyl((0, 0, 0.00), (0, 0, 0.06), 0.16, 0.15, 8, ANTHRACITE)
    k.cyl((0, 0, 0.06), (0, 0, 0.14), 0.11, 0.075, 8, STEEL_DARK)
    k.cyl((0, 0, 0.14), (0, 0, 2.10), 0.056, 0.052, 8 if k.hi else 6, GALV_STEEL)
    if k.hi:
        # Collar flange & mid-pole route schedule box mounting brackets
        k.cyl((0, 0, 0.14), (0, 0, 0.18), 0.088, 0.088, 8, ANTHRACITE)
        k.cyl((0, 0, 1.88), (0, 0, 1.94), 0.078, 0.078, 8, ANTHRACITE)

    # Upper IETT Transit Sign Head (Z=2.16..3.10, X=-0.40..+0.40, Y=-0.09..+0.09)
    k.span(-0.40, 0.40, -0.09, 0.09, 2.18, 3.10, IETT_BLUE, bevel=0.022 if k.hi else 0.0)
    # Lower yellow/gold route header collar (Z=1.92..2.18)
    k.span(-0.37, 0.37, -0.095, 0.095, 1.92, 2.18, IETT_GOLD, bevel=0.015 if k.hi else 0.0)
    # Top slim rain visor cap
    k.span(-0.40, 0.40, -0.11, 0.11, 3.06, 3.10, ANTHRACITE)

    # Both front (+Y) & back (-Y) transit plaque graphics + digital LED arrival display!
    for sy in (1.0, -1.0):
        fy = sy * 0.094
        q_d = [(-0.24, fy, 2.48), (0.24, fy, 2.48), (0.24, fy, 2.98), (-0.24, fy, 2.98)]
        k.face(q_d if sy > 0 else q_d[::-1], CREAM_CARD)
        if lod <= 1:
            # Crisp 'D' transit emblem geometry on plaque
            dy = sy * 0.098
            k.span(-0.14, -0.08, min(fy, dy), max(fy, dy) + sy * 0.004, 2.56, 2.90, IETT_BLUE)
            k.span(-0.14, 0.08, min(fy, dy), max(fy, dy) + sy * 0.004, 2.84, 2.90, IETT_BLUE)
            k.span(-0.14, 0.08, min(fy, dy), max(fy, dy) + sy * 0.004, 2.56, 2.62, IETT_BLUE)
            k.span(0.06, 0.12, min(fy, dy), max(fy, dy) + sy * 0.004, 2.60, 2.86, IETT_BLUE)
            # Illuminated LED bus arrival ticker screen on lower gold band!
            k.span(-0.28, 0.28, sy * 0.092, sy * 0.105, 1.98, 2.11, ANTHRACITE)
            k.span(-0.24, 0.24, sy * 0.102, sy * 0.110, 2.01, 2.08, LED_AMBER)

    # Eye-level timetable & route map showcase box (Z=1.05..1.66)
    k.span(-0.24, 0.24, -0.10, 0.10, 1.04, 1.66, ANTHRACITE, bevel=0.012 if k.hi else 0.0)
    for sy in (1.0, -1.0):
        k.span(-0.20, 0.20, sy * 0.098, sy * 0.108, 1.09, 1.61, CREAM_CARD)
        if k.hi:
            k.span(-0.18, 0.18, sy * 0.108, sy * 0.112, 1.52, 1.58, IETT_TEAL)
            for row in range(3):
                rz = 1.16 + row * 0.11
                k.span(-0.16, 0.16, sy * 0.108, sy * 0.112, rz, rz + 0.032, STEEL_DARK)

    ob = k.build(f"Prop_StopTotem_LOD{lod}", ao=0.55, ground=True, rays=14 if lod == 0 else 8)
    return ob, k.tris()


# ==============================================================================
# 2. SULTANBEYLI_DUMPSTER (Exact bounds: X -0.758..+0.757, Y -0.51..+0.565, Z 0.0..1.277)
# ==============================================================================
def build_dumpster_lod(lod):
    k = K(lod=lod, seed=6102)
    # 4 heavy industrial swivel caster wheels grounded cleanly at Z=0.00..0.16
    for wx in (-0.54, 0.54):
        for wy in (-0.34, 0.34):
            k.cyl((wx - 0.028, wy, 0.078), (wx + 0.028, wy, 0.078), 0.078, 0.078, 8 if k.hi else 6, RUBBER_BLK)
            if lod <= 1:
                k.span(wx - 0.042, wx + 0.042, wy - 0.042, wy + 0.042, 0.13, 0.19, STEEL_DARK)

    # Galvanized steel tapered dumpster body (Z=0.18..1.04) with vertical structural reinforcement ribs!
    k.span(-0.68, 0.68, -0.46, 0.46, 0.18, 1.02, GALV_STEEL, bevel=0.018 if k.hi else 0.0)
    # Upper rolled rim collar lip
    k.span(-0.72, 0.72, -0.50, 0.50, 0.98, 1.05, GALV_DARK, bevel=0.012 if k.hi else 0.0)
    if lod <= 1:
        # Corrugated vertical steel pressing ribs along front & back walls
        for rx in (-0.52, -0.26, 0.0, 0.26, 0.52):
            k.span(rx - 0.032, rx + 0.032, -0.485, 0.485, 0.24, 0.96, GALV_DARK)
        # Side hydraulic truck-lift trunnion arms & grab handles (X = +-0.755)
        for sx in (-1.0, 1.0):
            k.cyl((sx * 0.68, 0.0, 0.76), (sx * 0.755, 0.0, 0.76), 0.028, 0.028, 6, ANTHRACITE)
            k.span(sx * 0.68, sx * 0.74, -0.34, 0.34, 0.84, 0.90, ANTHRACITE)
        # Subtle reflective yellow/red municipal corner hazard stripes on front corners
        for sx in (-1.0, 1.0):
            k.span(sx * 0.54, sx * 0.66, 0.465, 0.478, 0.76, 0.88, IETT_GOLD)

    # Domed desaturated green municipal hinged lid (Z=1.05..1.275) + front grab lip & hinge bar
    k.span(-0.70, 0.70, -0.49, 0.51, 1.05, 1.17, DUMP_GREEN, bevel=0.024 if k.hi else 0.0)
    k.span(-0.62, 0.62, -0.40, 0.42, 1.15, 1.275, DUMP_GREEN, bevel=0.028 if k.hi else 0.0)
    if lod <= 1:
        k.span(-0.34, 0.34, 0.50, 0.56, 1.06, 1.11, ANTHRACITE, bevel=0.008 if k.hi else 0.0)
        k.cyl((-0.66, -0.49, 1.06), (0.66, -0.49, 1.06), 0.022, 0.022, 6, ANTHRACITE)

    ob = k.build(f"Sultanbeyli_Dumpster_LOD{lod}", ao=0.55, ground=True, rays=14 if lod == 0 else 8)
    return ob, k.tris()


# ==============================================================================
# 3. INTERIOR_MARKETCOUNTER (Exact bounds: X -1.0..+1.0, Y -0.35..+0.37, Z 0.0..1.37)
# ==============================================================================
def build_market_counter_lod(lod):
    k = K(lod=lod, seed=6103)
    # Recessed dark kick-toe plinth + main warm timber slatted counter cabinet (Z=0..0.90)
    k.span(-0.98, 0.98, -0.32, 0.32, 0.00, 0.09, ANTHRACITE, skip="d")
    k.span(-1.00, 1.00, -0.35, 0.35, 0.09, 0.88, WARM_WOOD, bevel=0.012 if k.hi else 0.0)
    # Brushed stainless steel & black conveyor belt checkout countertop (Z=0.88..0.94)
    k.span(-1.00, 1.00, -0.35, 0.37, 0.88, 0.94, STAINLESS, bevel=0.010 if k.hi else 0.0)
    if lod <= 1:
        # Dark rubber checkout conveyor belt strip + metal divider bar
        k.span(-0.88, 0.10, -0.22, 0.24, 0.935, 0.955, RUBBER_BLK)
        k.span(0.10, 0.24, -0.22, 0.24, 0.938, 0.952, STEEL_DARK)
        # Vertical customer-side wood accent slats + lower impulse snack shelf!
        for sx in (-0.82, -0.58, -0.34, -0.10, 0.14, 0.38, 0.62, 0.82):
            k.span(sx - 0.025, sx + 0.025, 0.345, 0.368, 0.12, 0.86, DARK_WOOD)
        # Glass sneeze/hygiene divider + POS Touchscreen Register + Cash Drawer + Card Terminal
        k.span(0.32, 0.84, -0.24, 0.16, 0.94, 1.05, ANTHRACITE, bevel=0.008 if k.hi else 0.0)
        k.span(0.50, 0.66, -0.08, 0.04, 1.05, 1.18, STEEL_DARK)
        # Tilted POS touchscreen display (Z=1.14..1.37) + bright checkout screen
        k.span(0.38, 0.78, -0.06, 0.02, 1.15, 1.37, ANTHRACITE, bevel=0.008 if k.hi else 0.0)
        k.span(0.41, 0.75, -0.072, -0.056, 1.18, 1.34, SCREEN_BLU)
        # Customer mini-price readout pole & card payment terminal
        k.span(0.22, 0.30, 0.14, 0.24, 0.94, 1.04, STEEL_DARK)
        k.span(0.23, 0.29, 0.16, 0.22, 1.04, 1.06, SCREEN_BLU)
    else:
        # Clean LOD2 silhouette POS tower
        k.span(0.34, 0.82, -0.20, 0.16, 0.94, 1.37, ANTHRACITE)

    ob = k.build(f"Interior_MarketCounter_LOD{lod}", ao=0.55, ground=True, rays=14 if lod == 0 else 8)
    return ob, k.tris()


# ==============================================================================
# 4. INTERIOR_GARAGETOOLS (Exact bounds: X -0.95..+0.86, Y -0.33..+0.68, Z 0.0..1.29)
# ==============================================================================
def build_garage_tools_lod(lod):
    k = K(lod=lod, seed=6104)
    # Heavy industrial red rolling mechanic tool cabinet (X=-0.92..+0.12, Y=-0.32..+0.32, Z=0.0..0.94)
    for cx in (-0.84, 0.04):
        for cy in (-0.24, 0.24):
            k.cyl((cx - 0.02, cy, 0.045), (cx + 0.02, cy, 0.045), 0.045, 0.045, 6, RUBBER_BLK)
    k.span(-0.92, 0.12, -0.32, 0.32, 0.09, 0.90, TOOL_RED, bevel=0.014 if k.hi else 0.0)
    # Butcher-block oak workbench top + stainless edge trim
    k.span(-0.95, 0.86, -0.33, 0.35, 0.90, 0.96, WARM_WOOD, bevel=0.010 if k.hi else 0.0)
    # Right side steel workbench legs & lower oil/parts shelf (X=+0.12..+0.84)
    for lx in (0.16, 0.80):
        for ly in (-0.28, 0.28):
            k.span(lx - 0.03, lx + 0.03, ly - 0.03, ly + 0.03, 0.00, 0.90, ANTHRACITE)
    k.span(0.14, 0.84, -0.30, 0.30, 0.22, 0.26, STEEL_DARK)

    # Rear steel pegboard tool wall (Z=0.96..1.29, Y=-0.33..-0.28)
    k.span(-0.92, 0.84, -0.33, -0.27, 0.96, 1.29, ANTHRACITE, bevel=0.008 if k.hi else 0.0)

    if lod <= 1:
        # 5 brushed-aluminum mechanic drawer handles on red cabinet
        for di in range(5):
            dz = 0.16 + di * 0.145
            k.span(-0.84, 0.04, 0.315, 0.342, dz, dz + 0.028, STAINLESS)
            k.span(-0.86, 0.06, 0.312, 0.324, dz - 0.04, dz - 0.03, ANTHRACITE)
        # Cast-iron bench vise bolted to right bench front corner
        k.span(0.56, 0.78, 0.18, 0.38, 0.96, 1.09, IETT_BLUE, bevel=0.008 if k.hi else 0.0)
        k.cyl((0.52, 0.38, 1.02), (0.82, 0.38, 1.02), 0.014, 0.014, 6, STAINLESS)
        # Hanging wrenches on pegboard + motor oil cans on lower shelf + shop stool/creeper front footprint (+Y=0.68)
        for wx in (-0.72, -0.58, -0.44, -0.30, -0.16, 0.02):
            k.span(wx - 0.014, wx + 0.014, -0.27, -0.24, 1.02, 1.22, STAINLESS)
        # Motor oil jugs on lower shelf
        for ox, mat in ((0.28, IETT_GOLD), (0.48, IETT_BLUE), (0.68, TOOL_RED)):
            k.span(ox - 0.07, ox + 0.07, -0.10, 0.10, 0.26, 0.54, mat, bevel=0.008 if k.hi else 0.0)
        # Compact rolling mechanic shop stool in front (matching original Y max = 0.68!)
        k.cyl((0.46, 0.50, 0.00), (0.46, 0.50, 0.44), 0.028, 0.028, 6, STEEL_DARK)
        k.cyl((0.46, 0.50, 0.44), (0.46, 0.50, 0.50), 0.175, 0.175, 10 if k.hi else 6, RUBBER_BLK)
        k.cyl((0.46, 0.50, 0.04), (0.46, 0.50, 0.07), 0.18, 0.18, 8, ANTHRACITE)
        # Warm LED worklamp bar atop pegboard
        k.span(-0.55, 0.45, -0.27, -0.16, 1.26, 1.29, ANTHRACITE)
        k.span(-0.48, 0.38, -0.24, -0.19, 1.245, 1.265, WARM_LED)
    else:
        k.cyl((0.46, 0.50, 0.00), (0.46, 0.50, 0.50), 0.175, 0.175, 6, RUBBER_BLK)

    ob = k.build(f"Interior_GarageTools_LOD{lod}", ao=0.55, ground=True, rays=14 if lod == 0 else 8)
    return ob, k.tris()


# ==============================================================================
# 5. SULTANBEYLI_RUSTGARAGE63 (Walk-in Neighborhood Workshop Garage #63 — Exact bounds!)
# ==============================================================================
def build_rust_garage63_lod(lod):
    k = K(lod=lod, seed=6105)
    wall_stucco = Mat(PLASTER, "#AFA090", 1)
    brick_rust  = Mat(BRICK,   "#8D624F")
    plinth_stn  = Mat(STONE,   "#7C776E")
    rust_steel  = Mat(PMETAL,  "#6E4B3E")
    rust_trim   = Mat(PMETAL,  "#4F352C")
    concrete_fl = Mat(CONCRETE, "#908C83")
    int_wall    = Mat(PLASTER, "#B5AFA4")

    # Walk-in hollow garage room (exact original shell: x=-2.8..2.8, y=-4.8..0.4, z=0..3.3, doorW=3.2, doorH=2.65!)
    if lod <= 1:
        shell(
            k, -2.8, 2.8, -4.8, 0.4, 3.3, 0.18,
            wall_stucco, int_wall,
            0.0, 3.2, 2.65,
            wins=(),
            side=[(-1.3, 1.9, 1.3, 0.8, "pvc2", dict(frame=ANTHRACITE)),
                  ( 1.3, 1.9, 1.3, 0.8, "pvc2", dict(frame=ANTHRACITE))],
            back=[(0.0, 1.9, 1.6, 0.8, "pvc2", dict(frame=ANTHRACITE))],
            floor=concrete_fl,
            casing=rust_steel,
            ftrim=plinth_stn,
        )
    else:
        k.span(-2.8, 2.8, -4.8, 0.4, 0.0, 3.3, wall_stucco, skip="d")
        k.face([(1.6, 0.42, 0.04), (-1.6, 0.42, 0.04), (-1.6, 0.42, 2.65), (1.6, 0.42, 2.65)], ANTHRACITE)

    # Cut-stone subasman plinth & corner masonry quoins
    for xa, xb in ((-2.86, -1.64), (1.64, 2.86)):
        k.span(xa, xb, 0.38, 0.46, 0.0, 0.48, plinth_stn, bevel=0.012 if k.hi else 0.0, skip="bd")
    k.span(-2.86, -2.78, -4.86, 0.46, 0.0, 0.48, plinth_stn, skip="rd")
    k.span(2.78, 2.86, -4.86, 0.46, 0.0, 0.48, plinth_stn, skip="ld")

    # Corrugated galvanized mono-pitch workshop roof on exposed timber purlins (Z=3.34..3.77)
    n_corr = 12 if k.hi else (6 if lod == 1 else 3)
    for i in range(n_corr):
        x0 = -3.15 + 6.30 * i / n_corr
        x1 = -3.15 + 6.30 * (i + 1) / n_corr
        m = GALV_STEEL if i % 2 == 0 else GALV_DARK
        a, b = (0.045, 0.0) if i % 2 == 0 else (0.0, 0.045)
        k.face([(x0, -5.2, 3.38 + a), (x1, -5.2, 3.38 + b), (x1, 0.95, 3.72 + b), (x0, 0.95, 3.72 + a)], m)
    # Front roof fascia beam, soffit deck & brick gable filler triangles
    k.span(-3.15, 3.15, 0.84, 0.96, 3.44, 3.74, rust_steel, bevel=0.010 if k.hi else 0.0)
    k.span(-3.00, 3.00, -5.10, 0.84, 3.28, 3.40, DARK_WOOD)
    k.face([(-2.8, 0.4, 3.3), (-2.8, 0.4, 3.64), (-2.8, -4.8, 3.3)], brick_rust)
    k.face([( 2.8, 0.4, 3.3), ( 2.8, -4.8, 3.3), ( 2.8, 0.4, 3.64)], brick_rust)

    # Swung-open ribbed sheet-steel workshop double doors with diagonal bracing + warm entrance sconce!
    for sx in (-1.0, 1.0):
        with k.at(sx * 1.95, 1.05, 0.0, rz=sx * -20.0):
            k.span(-0.035, 0.035, -0.72, 0.72, 0.05, 2.62, rust_steel, bevel=0.008 if k.hi else 0.0)
            if lod <= 1:
                for rz in (0.14, 1.32, 2.50):
                    k.span(-0.052, 0.052, -0.72, 0.72, rz, rz + 0.08, rust_trim)
                for ry in (-0.70, 0.64):
                    k.span(-0.052, 0.052, ry, ry + 0.06, 0.05, 2.62, rust_trim)
                # Steel hinges
                for hz in (0.45, 2.15):
                    k.cyl((0.0, -0.72, hz), (0.0, -0.72, hz + 0.14), 0.028, 0.028, 6, ANTHRACITE)

    # Right courtyard boundary masonry wall & weathered iron gate (matching original X max = +6.68, Y = 0.2..1.74!)
    k.span(2.80, 6.68, -0.10, 0.24, 0.0, 1.85, wall_stucco, bevel=0.012 if k.hi else 0.0, skip="d")
    k.span(2.78, 6.70, -0.14, 0.28, 1.85, 1.96, plinth_stn, bevel=0.010 if k.hi else 0.0)
    if lod <= 1:
        # Warm workshop entrance lamp above garage doorway + galvanized downpipe
        k.span(-0.35, 0.35, 0.42, 0.68, 2.88, 2.94, ANTHRACITE)
        k.span(-0.28, 0.28, 0.46, 0.62, 2.85, 2.89, WARM_LED)
        k.cyl((-2.88, 0.46, 0.05), (-2.88, 0.46, 3.44), 0.042, 0.042, 6, GALV_STEEL)

    ob = k.build(f"Sultanbeyli_RustGarage63_LOD{lod}", ao=0.55, ground=True, rays=14 if lod == 0 else 8)
    return ob, k.tris()


def _export_worldkit(unity_name, asset_id, category, subtier, wip_sub, exp_sub, builder_fn, expected_dims=None):
    wip_dir = os.path.join(REPO_ROOT, "Art", "_WIP", wip_sub, asset_id)
    out_fbx = os.path.join(REPO_ROOT, "Art", "_Exports", exp_sub, f"{unity_name}.fbx")
    os.makedirs(wip_dir, exist_ok=True)
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    col_name = f"Night_{unity_name}"
    col = bpy.data.collections.new(col_name)
    bpy.context.scene.collection.children.link(col)

    for lod in (0, 1, 2):
        ob, _tris = builder_fn(lod)
        for c in list(ob.users_collection):
            c.objects.unlink(ob)
        col.objects.link(ob)

    blend_path = os.path.join(wip_dir, f"{asset_id}.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    qa_kwargs = dict(
        category=category,
        subtier=subtier,
        preset_name="worldkit",
        target_collection=col_name,
        output_json_path=os.path.join(wip_dir, "blender_qa.json"),
    )
    if expected_dims is not None:
        qa_kwargs["expected_dimensions_m"] = expected_dims
    qa_rep = asset_qa.run_asset_qa(**qa_kwargs)
    if qa_rep["status"] != "PASSED":
        raise RuntimeError(f"{unity_name} Blender QA FAILED: {qa_rep['errors']}")

    export_fbx.export_asset_fbx(out_fbx_path=out_fbx, preset_name="worldkit", target_collection=col_name)
    return {
        "name": unity_name,
        "status": qa_rep["status"],
        "lods": qa_rep["metrics"]["lod_triangles"],
        "dims": qa_rep["metrics"]["dimensions_m"],
        "warnings": qa_rep["warnings"],
        "fbx": out_fbx,
    }


def main():
    summary = [
        _export_worldkit("Prop_StopTotem", "prop_stopTotem_iett", "props", "hero", "Props", "Props",
                         build_stop_totem_lod, expected_dims=(0.80, 0.32, 3.10)),
        _export_worldkit("Sultanbeyli_Dumpster", "prop_dumpster_municipal", "props", "hero", "Props", "Props",
                         build_dumpster_lod, expected_dims=(1.51, 1.07, 1.28)),
        _export_worldkit("Interior_MarketCounter", "int_marketCounter_bakkal", "props", "hero", "Props", "Props",
                         build_market_counter_lod, expected_dims=(2.00, 0.72, 1.37)),
        _export_worldkit("Interior_GarageTools", "int_garageTools_workbench", "props", "hero", "Props", "Props",
                         build_garage_tools_lod, expected_dims=(1.81, 1.01, 1.29)),
        _export_worldkit("Sultanbeyli_RustGarage63", "env_rustGarage63_selman", "environment", "walkable_hero_building", "Environment", "Environment",
                         build_rust_garage63_lod),
    ]
    print("[NIGHT PKG2 WORLDKIT COMPLETE]", json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
