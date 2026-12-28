"""GRIDROAM Next Rounds — Package 3: Non-Selman District Buildings (3) + Walk-In Home Interiors (4) + Road/Curb Props (2):
  District Buildings (Non-Selman — Fatih, Eyyubi, Kadife, Petrol Yolu, Parks):
    1. Dist_FuelCanopy            (Petrol station architectural canopy w/ illuminated fascia, steel columns & recessed LED downlights)
    2. Dist_TeaKiosk              (Neighborhood Turkish tea garden kiosk w/ hipped eaves, striped awning, counter & warm glow)
    3. Hamidiye_EyyubiBufeBlock   (Eyyubi Cd. 2-story commercial bufe block w/ stone plinth, cornice, recessed windows & storefront)
  Walk-In Home Interiors (Matching Selman 48, House 66 & District Apartments):
    4. Interior_TurkishKitchen    (Modular Turkish kitchen w/ marble countertop, upper/lower cabinets, sink, chrome tap, stove & hood)
    5. Interior_BathroomSet       (Modern bathroom vanity w/ ceramic basin, backlit mirror cabinet, mixer tap, toilet & shower screen)
    6. Interior_BedroomSet        (Upholstered headboard double bed, layered duvet/pillows, twin walnut nightstands & warm bedside lamps)
    7. Interior_TurkishSofaL      (Tailored modern L-sectional sofa w/ throw pillows, walnut legs & crisp cushions)
  Road & Sidewalk Transition Infrastructure:
    8. Hamidiye_AtaturkHighwayGuardrail (Galvanized W-beam steel highway guardrail w/ I-beam posts & amber/white retro-reflectors)
    9. Prop_WheelStop             (Chamfered precast concrete parking curb wheel-stop w/ yellow/anthracite safety stripes & bolts)

All 9 export 3 strict LODs (_LOD0/_LOD1/_LOD2), ONE shared WK_Shared material (1 draw call, 0 KB exclusive VRAM),
full BVHTree ray-cast vertex AO, and exact 1:1 original footprint preservation.
"""
import json
import os
import sys
import bpy

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", ".."))
WK_DIR = os.path.join(REPO_ROOT, "scripts", "blender", "worldkit")
PIPE_SCRIPTS = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "scripts"))
PILOTS_DIR = os.path.dirname(os.path.abspath(__file__))
for p in (WK_DIR, PIPE_SCRIPTS, PILOTS_DIR):
    if p not in sys.path:
        sys.path.insert(0, p)

from wk import K, Mat, PAINT, PLASTER, CONCRETE, STONE, BRICK, TILE, WOOD, PMETAL, METAL, WINDOW, EMIT, FABRIC, P
from build_night_pkg2_worldkit import _export_worldkit

# Unified GRIDROAM Desaturated PBR Palette
ANTHRACITE = Mat(PMETAL, "#262B32")
STEEL_DARK = Mat(PMETAL, "#3A414B")
GALV_STEEL = Mat(METAL,  "#A8B0B8")
CHROME     = Mat(METAL,  "#CFD6DD")
FUEL_RED   = Mat(PMETAL, "#B6392E")
FUEL_GOLD  = Mat(PMETAL, "#D4A338")
IETT_TEAL  = Mat(PMETAL, "#2A7A86")
CREAM_WALL = Mat(PLASTER, "#E6DEC8", 1)
OCHRE_WALL = Mat(PLASTER, "#CFA67A", 1)
STONE_BASE = Mat(STONE,  "#827D74")
STONE_CAP  = Mat(STONE,  "#C8BEAA")
TERRACOTTA = Mat(TILE,   "#A35C44")
MARBLE     = Mat(STONE,  "#E4E0D8")
CERAMIC    = Mat(PAINT,  "#EAECEB")
WALNUT     = Mat(WOOD,   "#6E482C")
OAK_WOOD   = Mat(WOOD,   "#9A6F4A")
LINEN_SOFA = Mat(FABRIC, "#6E767E")
CUSH_WARM  = Mat(FABRIC, "#B87A56")
CUSH_CREAM = Mat(FABRIC, "#DFD6C5")
DUVET_BLU  = Mat(FABRIC, "#526D82")
AWN_GREEN  = Mat(FABRIC, "#2F6649")
GLASS_WIN  = Mat(WINDOW, "#6E8EA0")
WARM_LED   = Mat(EMIT,   "#FFE4B2")
WHITE_LED  = Mat(EMIT,   "#F2F6FA")
CONC_CURB  = Mat(CONCRETE, "#9A968E")


# ==============================================================================
# 1. DIST_FUELCANOPY (Exact bounds: X -7.05..+7.05, Y -4.30..+4.30, Z 0.0..5.12)
# ==============================================================================
def build_fuel_canopy_lod(lod):
    k = K(lod=lod, seed=7101)
    # Main cantilevered fascia canopy deck (Z=4.35..5.12)
    k.span(-7.05, 7.05, -4.30, 4.30, 4.42, 5.06, CERAMIC, bevel=0.04 if k.hi else 0.0)
    k.span(-7.05, 7.05, -4.30, 4.30, 5.04, 5.12, ANTHRACITE)
    # Brand red & gold horizontal architectural fascia bands wrapping all 4 edges
    k.span(-7.07, 7.07, -4.32, 4.32, 4.54, 4.94, FUEL_RED)
    if lod <= 1:
        k.span(-7.08, 7.08, -4.33, 4.33, 4.44, 4.54, FUEL_GOLD)
        # Bright soffit ceiling pan + 8 recessed canopy LED flood panels (glows cleanly at night!)
        k.span(-6.75, 6.75, -4.00, 4.00, 4.36, 4.42, CERAMIC, skip="u")
        for lx in (-4.8, -1.6, 1.6, 4.8):
            for ly in (-2.0, 2.0):
                k.span(lx - 0.55, lx + 0.55, ly - 0.35, ly + 0.35, 4.32, 4.365, WHITE_LED, skip="u")
    # 4 heavy architectural steel canopy columns on concrete pump island bumper plinths!
    for cx in (-3.6, 3.6):
        for cy in (-1.8, 1.8):
            k.span(cx - 0.42, cx + 0.42, cy - 0.55, cy + 0.55, 0.00, 0.24, CONC_CURB, bevel=0.02 if k.hi else 0.0, skip="d")
            k.span(cx - 0.26, cx + 0.26, cy - 0.26, cy + 0.26, 0.24, 4.40, ANTHRACITE, bevel=0.015 if k.hi else 0.0, skip="ud")
            if lod <= 1:
                # Safety yellow bumper collar & red upper column accent collar
                k.span(cx - 0.29, cx + 0.29, cy - 0.29, cy + 0.29, 0.26, 0.82, FUEL_GOLD)
                k.span(cx - 0.28, cx + 0.28, cy - 0.28, cy + 0.28, 3.85, 4.18, FUEL_RED)

    ob = k.build(f"Dist_FuelCanopy_LOD{lod}", ao=0.55, ground=True, rays=12 if lod == 0 else 8)
    return ob, k.tris()


# ==============================================================================
# 2. DIST_TEAKIOSK (Exact bounds: X -1.98..+1.98, Y -1.33..+1.33, Z 0.0..3.60)
# ==============================================================================
def build_tea_kiosk_lod(lod):
    k = K(lod=lod, seed=7102)
    # Stone plinth + timber-clad octagonal/rectangular Turkish tea garden pavilion (Z=0..2.75)
    k.span(-1.82, 1.82, -1.16, 1.16, 0.00, 0.26, STONE_BASE, bevel=0.015 if k.hi else 0.0, skip="d")
    k.span(-1.76, 1.76, -1.10, 1.10, 0.26, 2.74, CREAM_WALL, skip="d")
    # Timber corner pilasters & lower wood wainscot paneling
    for sx in (-1.74, 1.74):
        for sy in (-1.08, 1.08):
            k.span(sx - 0.08, sx + 0.08, sy - 0.08, sy + 0.08, 0.26, 2.78, WALNUT)
    k.span(-1.79, 1.79, -1.13, 1.13, 0.26, 1.08, OAK_WOOD, bevel=0.01 if k.hi else 0.0)
    # Serving counter ledge & warm lit tea window (+Y front)
    k.span(-1.38, 1.38, 1.08, 1.32, 1.02, 1.10, MARBLE, bevel=0.012 if k.hi else 0.0)
    k.span(-1.26, 1.26, 1.06, 1.12, 1.10, 2.18, GLASS_WIN)
    if lod <= 1:
        k.span(-1.18, 1.18, 0.96, 1.06, 2.02, 2.14, WARM_LED)
        # Striped canvas awning over serving window
        for si in range(6):
            ax0 = -1.44 + si * 0.48
            k.span(ax0, ax0 + 0.48, 1.10, 1.33, 2.24, 2.48, AWN_GREEN if si % 2 == 0 else CUSH_CREAM)
        # Side display windows
        for sx in (-1.78, 1.78):
            k.span(sx - 0.03, sx + 0.03, -0.56, 0.56, 1.12, 2.10, GLASS_WIN)
    # Overhanging pitched terracotta pavilion roof (Z=2.74..3.60, X=-1.98..+1.98, Y=-1.33..+1.33)
    k.span(-1.98, 1.98, -1.33, 1.33, 2.74, 2.90, WALNUT, bevel=0.015 if k.hi else 0.0)
    k.span(-1.68, 1.68, -1.04, 1.04, 2.90, 3.24, TERRACOTTA, bevel=0.02 if k.hi else 0.0)
    k.span(-1.10, 1.10, -0.62, 0.62, 3.24, 3.54, TERRACOTTA, bevel=0.02 if k.hi else 0.0)
    k.span(-0.22, 0.22, -0.18, 0.18, 3.54, 3.60, FUEL_GOLD)

    ob = k.build(f"Dist_TeaKiosk_LOD{lod}", ao=0.55, ground=True, rays=12 if lod == 0 else 8)
    return ob, k.tris()


# ==============================================================================
# 3. HAMIDIYE_EYYUBIBUFEBLOCK (Exact bounds: X -7.28..+12.27, Y -4.95..+4.90, Z 0.0..8.71)
# ==============================================================================
def build_eyyubi_bufe_block_lod(lod):
    k = K(lod=lod, seed=7103)
    # Main 2-story Anatolian commercial neighborhood block (X=-7.20..+12.20, Y=-4.85..+4.60, Z=0..7.65)
    k.span(-7.20, 12.20, -4.85, 4.60, 0.00, 0.58, STONE_BASE, skip="d")
    k.span(-7.15, 12.15, -4.80, 4.55, 0.58, 7.62, OCHRE_WALL, skip="d")
    # Horizontal floor stringcourses & cornice bands (kat silmesi)
    k.span(-7.26, 12.26, -4.92, 4.68, 3.52, 3.74, STONE_CAP)
    k.span(-7.28, 12.27, -4.95, 4.72, 7.52, 7.78, STONE_CAP)
    # Pitched hipped terracotta roof (Z=7.78..8.71) + brick chimneys
    k.span(-7.10, 12.10, -4.75, 4.50, 7.78, 8.26, TERRACOTTA)
    k.span(-5.90, 10.90, -3.55, 3.30, 8.26, 8.71, TERRACOTTA)

    # Ground-floor Eyyubi Bufe storefront bays (+Y front = 4.55..4.90) + upper recessed apartment windows
    bay_xs = (-4.8, -1.0, 2.8, 6.6, 10.0)
    for bx in bay_xs:
        # Upper floor recessed PVC window + stone sill
        k.span(bx - 0.85, bx + 0.85, 4.48, 4.64, 4.65, 6.25, ANTHRACITE)
        k.span(bx - 0.76, bx + 0.76, 4.52, 4.66, 4.72, 6.18, GLASS_WIN)
        k.span(bx - 0.94, bx + 0.94, 4.55, 4.74, 4.55, 4.66, STONE_CAP)
        # Rear elevation windows (-Y)
        k.span(bx - 0.78, bx + 0.78, -4.86, -4.74, 4.72, 6.18, GLASS_WIN)
        if lod <= 1:
            # Ground-floor shopfront glazed display bay + canopy fascia + warm shop sign trough!
            k.span(bx - 1.25, bx + 1.25, 4.46, 4.62, 0.58, 2.82, ANTHRACITE)
            k.span(bx - 1.15, bx + 1.15, 4.50, 4.64, 0.68, 2.74, GLASS_WIN)
            k.span(bx - 1.35, bx + 1.35, 4.55, 4.90, 2.86, 3.38, IETT_TEAL if bx < 4.0 else FUEL_RED)
            k.span(bx - 1.22, bx + 1.22, 4.86, 4.91, 2.98, 3.26, CREAM_WALL)
            if k.hi:
                k.span(bx - 1.10, bx + 1.10, 4.62, 4.86, 2.82, 2.86, WARM_LED)
                # Window mullion + French balcony iron rail
                k.span(bx - 0.03, bx + 0.03, 4.58, 4.68, 4.72, 6.18, ANTHRACITE)
                k.span(bx - 0.88, bx + 0.88, 4.68, 4.76, 5.10, 5.16, ANTHRACITE)

    ob = k.build(f"Hamidiye_EyyubiBufeBlock_LOD{lod}", ao=0.55, ground=True, rays=10 if lod == 0 else 6)
    return ob, k.tris()


# ==============================================================================
# 4. INTERIOR_TURKISHKITCHEN (Exact bounds: X -1.33..+1.50, Y -0.32..+0.40, Z 0.0..1.98)
# ==============================================================================
def build_kitchen_lod(lod):
    k = K(lod=lod, seed=7104)
    # Recessed toe-kick + lower timber kitchen cabinetry (X=-1.33..+1.50, Y=-0.32..+0.34, Z=0..0.88)
    k.span(-1.30, 1.48, -0.30, 0.28, 0.00, 0.09, ANTHRACITE, skip="d")
    k.span(-1.33, 1.50, -0.32, 0.34, 0.09, 0.86, OAK_WOOD, bevel=0.010 if k.hi else 0.0)
    # Polished Turkish marble countertop (Z=0.86..0.92) + tiled backsplash (Z=0.92..1.42)
    k.span(-1.33, 1.50, -0.32, 0.38, 0.86, 0.92, MARBLE, bevel=0.008 if k.hi else 0.0)
    k.span(-1.33, 1.50, -0.32, -0.27, 0.92, 1.44, CERAMIC)
    # Upper wall cabinets (Z=1.40..1.98) flanking stainless range hood
    k.span(-1.33, -0.18, -0.32, 0.06, 1.40, 1.98, CERAMIC, bevel=0.010 if k.hi else 0.0)
    k.span( 0.56,  1.50, -0.32, 0.06, 1.40, 1.98, CERAMIC, bevel=0.010 if k.hi else 0.0)
    # Stainless extractor chimney hood (X=-0.16..+0.54)
    k.span(-0.16, 0.54, -0.32, 0.22, 1.50, 1.62, GALV_STEEL, bevel=0.008 if k.hi else 0.0)
    k.span( 0.04, 0.34, -0.32, -0.06, 1.62, 1.98, GALV_STEEL)

    if lod <= 1:
        # 4-burner black glass stovetop + brushed steel oven door beneath hood
        k.span(-0.12, 0.50, -0.22, 0.28, 0.92, 0.945, ANTHRACITE)
        k.span(-0.10, 0.48, 0.33, 0.38, 0.16, 0.78, ANTHRACITE)
        k.span(-0.04, 0.42, 0.36, 0.40, 0.70, 0.74, CHROME)
        # Stainless recessed kitchen sink + goose-neck chrome faucet on left (-0.82)
        k.span(-1.12, -0.48, -0.20, 0.24, 0.915, 0.935, CHROME)
        k.span(-1.04, -0.56, -0.14, 0.18, 0.922, 0.938, STEEL_DARK)
        k.cyl((-0.80, -0.22, 0.92), (-0.80, -0.22, 1.16), 0.018, 0.016, 6, CHROME)
        k.cyl((-0.80, -0.22, 1.16), (-0.80, -0.06, 1.12), 0.014, 0.012, 6, CHROME)
        # Cabinet brushed-chrome handles + warm under-cabinet LED task strip!
        for hx in (-1.05, -0.52, 0.85, 1.24):
            k.span(hx - 0.08, hx + 0.08, 0.34, 0.37, 0.76, 0.79, CHROME)
            k.span(hx - 0.08, hx + 0.08, 0.06, 0.09, 1.48, 1.51, CHROME)
        k.span(-1.24, -0.26, -0.26, -0.18, 1.385, 1.405, WARM_LED)
        k.span( 0.64,  1.40, -0.26, -0.18, 1.385, 1.405, WARM_LED)

    ob = k.build(f"Interior_TurkishKitchen_LOD{lod}", ao=0.55, ground=True, rays=12 if lod == 0 else 8)
    return ob, k.tris()


# ==============================================================================
# 5. INTERIOR_BATHROOMSET (Exact bounds: X -1.10..+0.94, Y -0.30..+0.33, Z 0.0..1.94)
# ==============================================================================
def build_bathroom_lod(lod):
    k = K(lod=lod, seed=7105)
    # Floating walnut bathroom vanity + integrated ceramic basin (X=-0.22..+0.94)
    k.span(-0.20, 0.94, -0.30, 0.28, 0.24, 0.80, WALNUT, bevel=0.010 if k.hi else 0.0)
    k.span(-0.22, 0.94, -0.30, 0.32, 0.80, 0.88, CERAMIC, bevel=0.012 if k.hi else 0.0)
    # Backlit rectangular vanity mirror cabinet (Z=1.08..1.94)
    k.span(-0.16, 0.88, -0.30, -0.22, 1.08, 1.94, ANTHRACITE, bevel=0.008 if k.hi else 0.0)
    k.span(-0.12, 0.84, -0.22, -0.20, 1.12, 1.90, GLASS_WIN)
    # Modern floor-standing ceramic WC toilet on left (X=-1.10..-0.54)
    k.span(-1.04, -0.60, -0.30, -0.10, 0.00, 0.84, CERAMIC, bevel=0.014 if k.hi else 0.0, skip="d")
    k.cyl((-0.82, 0.06, 0.00), (-0.82, 0.06, 0.42), 0.20, 0.22, 10 if k.hi else 6, CERAMIC)
    k.span(-1.02, -0.62, -0.12, 0.30, 0.41, 0.46, CERAMIC, bevel=0.012 if k.hi else 0.0)

    if lod <= 1:
        # Chrome basin mixer faucet + vanity drawer pulls + warm LED vanity sconce + toilet flush button
        k.cyl((0.36, -0.18, 0.88), (0.36, -0.18, 1.02), 0.018, 0.016, 6, CHROME)
        k.cyl((0.36, -0.18, 1.00), (0.36, -0.05, 0.98), 0.014, 0.012, 6, CHROME)
        k.span(-0.08, 0.80, -0.26, -0.18, 1.90, 1.94, WARM_LED)
        k.span(0.10, 0.62, 0.28, 0.32, 0.66, 0.69, CHROME)
        k.span(0.10, 0.62, 0.28, 0.32, 0.38, 0.41, CHROME)
        k.span(-0.88, -0.76, -0.22, -0.14, 0.84, 0.86, CHROME)

    ob = k.build(f"Interior_BathroomSet_LOD{lod}", ao=0.55, ground=True, rays=12 if lod == 0 else 8)
    return ob, k.tris()


# ==============================================================================
# 6. INTERIOR_BEDROOMSET (Exact bounds: X -1.47..+1.46, Y -1.05..+1.08, Z 0.0..1.20)
# ==============================================================================
def build_bedroom_lod(lod):
    k = K(lod=lod, seed=7106)
    # Walnut platform bed frame + upholstered tufted headboard (X=-0.92..+0.92, Y=-1.05..+1.08)
    k.span(-0.92, 0.92, -1.05, -0.92, 0.00, 1.20, WALNUT, bevel=0.016 if k.hi else 0.0, skip="d")
    k.span(-0.86, 0.86, -0.94, -0.86, 0.46, 1.14, LINEN_SOFA, bevel=0.020 if k.hi else 0.0)
    k.span(-0.90, 0.90, -0.94, 1.08, 0.14, 0.34, WALNUT, bevel=0.014 if k.hi else 0.0)
    for lx in (-0.82, 0.82):
        for ly in (-0.84, 0.98):
            k.span(lx - 0.04, lx + 0.04, ly - 0.04, ly + 0.04, 0.00, 0.15, WALNUT, skip="d")
    # Plush mattress + folded duvet cover + twin pillows!
    k.span(-0.84, 0.84, -0.88, 1.02, 0.34, 0.56, CUSH_CREAM, bevel=0.028 if k.hi else 0.0)
    k.span(-0.86, 0.86, -0.32, 1.04, 0.38, 0.60, DUVET_BLU, bevel=0.032 if k.hi else 0.0)
    for px in (-0.42, 0.42):
        k.span(px - 0.34, px + 0.34, -0.82, -0.44, 0.56, 0.72, CUSH_CREAM, bevel=0.034 if k.hi else 0.0)
    # Twin walnut bedside nightstands & warm table lamps (X = -1.47..-0.98 and +0.98..+1.46)
    for sx in (-1.22, 1.22):
        k.span(sx - 0.24, sx + 0.24, -1.02, -0.56, 0.00, 0.54, WALNUT, bevel=0.012 if k.hi else 0.0, skip="d")
        if lod <= 1:
            k.span(sx - 0.16, sx + 0.16, -0.56, -0.53, 0.36, 0.39, CHROME)
            k.cyl((sx, -0.80, 0.54), (sx, -0.80, 0.72), 0.055, 0.028, 8 if k.hi else 6, ANTHRACITE)
            k.cyl((sx, -0.80, 0.70), (sx, -0.80, 0.94), 0.125, 0.095, 8 if k.hi else 6, WARM_LED)

    ob = k.build(f"Interior_BedroomSet_LOD{lod}", ao=0.55, ground=True, rays=12 if lod == 0 else 8)
    return ob, k.tris()


# ==============================================================================
# 7. INTERIOR_TURKISHSOFAL (Exact bounds: X -1.39..+1.38, Y -0.46..+1.32, Z 0.0..0.97)
# ==============================================================================
def build_sofal_lod(lod):
    k = K(lod=lod, seed=7107)
    # Tapered walnut plinth legs (Z=0..0.14)
    for lx, ly in ((-1.30, -0.38), (1.30, -0.38), (-1.30, 0.34), (0.50, 0.34), (0.52, 1.24), (1.30, 1.24)):
        k.cyl((lx, ly, 0.00), (lx, ly, 0.14), 0.028, 0.036, 6, WALNUT)
    # Main horizontal sofa base + right-side chaise lounge return (Y=-0.46..+1.32)
    k.span(-1.39, 1.38, -0.46, 0.42, 0.14, 0.36, LINEN_SOFA, bevel=0.022 if k.hi else 0.0)
    k.span( 0.44, 1.38,  0.40, 1.32, 0.14, 0.36, LINEN_SOFA, bevel=0.022 if k.hi else 0.0)
    # Rear backrest & sculpted left/right armrests (Z=0.34..0.88)
    k.span(-1.39, 1.38, -0.46, -0.24, 0.34, 0.88, LINEN_SOFA, bevel=0.026 if k.hi else 0.0)
    k.span(-1.39, -1.16, -0.46, 0.42, 0.34, 0.68, LINEN_SOFA, bevel=0.024 if k.hi else 0.0)
    k.span( 1.16,  1.38, -0.46, 0.42, 0.34, 0.68, LINEN_SOFA, bevel=0.024 if k.hi else 0.0)
    # Plush segmented seat cushions & back pillows (Z=0.36..0.97)
    for cx0, cx1 in ((-1.14, -0.36), (-0.34, 0.44)):
        k.span(cx0, cx1, -0.24, 0.42, 0.36, 0.50, LINEN_SOFA, bevel=0.026 if k.hi else 0.0)
        k.span(cx0 + 0.02, cx1 - 0.02, -0.26, -0.08, 0.50, 0.96, LINEN_SOFA, bevel=0.030 if k.hi else 0.0)
    # Chaise cushion + backrest pillow
    k.span(0.46, 1.16, -0.24, 1.32, 0.36, 0.50, LINEN_SOFA, bevel=0.026 if k.hi else 0.0)
    k.span(0.46, 1.14, -0.26, -0.08, 0.50, 0.96, LINEN_SOFA, bevel=0.030 if k.hi else 0.0)
    if lod <= 1:
        # Warm terracotta & cream accent throw pillows!
        k.span(-1.12, -0.78, -0.12, 0.06, 0.50, 0.84, CUSH_WARM, bevel=0.026 if k.hi else 0.0)
        k.span( 0.80,  1.12, -0.12, 0.06, 0.50, 0.84, CUSH_CREAM, bevel=0.026 if k.hi else 0.0)

    ob = k.build(f"Interior_TurkishSofaL_LOD{lod}", ao=0.55, ground=True, rays=12 if lod == 0 else 8)
    return ob, k.tris()


# ==============================================================================
# 8. HAMIDIYE_ATATURKHIGHWAYGUARDRAIL (Exact bounds: X -6.0..+6.0, Y -0.15..+0.09, Z 0.0..0.84)
# ==============================================================================
def build_guardrail_lod(lod):
    k = K(lod=lod, seed=7108)
    # 5 galvanized I-beam steel road posts (X = -5.4, -2.7, 0.0, +2.7, +5.4, Z=0..0.84)
    for px in (-5.4, -2.7, 0.0, 2.7, 5.4):
        k.span(px - 0.05, px + 0.05, -0.15, -0.03, 0.00, 0.84, STEEL_DARK, skip="d")
        if lod <= 1:
            # Spacer blockout & amber/white retro-reflector road delineator tab!
            k.span(px - 0.05, px + 0.05, -0.04, 0.02, 0.46, 0.78, GALV_STEEL)
            k.span(px - 0.03, px + 0.03, 0.04, 0.085, 0.72, 0.82, FUEL_GOLD if px >= 0 else WHITE_LED)
    # Corrugated galvanized W-beam crash rail (X=-6.0..+6.0, Z=0.44..0.78)
    k.span(-6.0, 6.0, 0.01, 0.075, 0.45, 0.77, GALV_STEEL, bevel=0.008 if k.hi else 0.0)
    if lod <= 1:
        # Upper & lower W-beam corrugated crest flutes
        k.span(-6.0, 6.0, 0.06, 0.090, 0.66, 0.75, GALV_STEEL)
        k.span(-6.0, 6.0, 0.06, 0.090, 0.47, 0.56, GALV_STEEL)

    ob = k.build(f"Hamidiye_AtaturkHighwayGuardrail_LOD{lod}", ao=0.55, ground=True, rays=10 if lod == 0 else 6)
    return ob, k.tris()


# ==============================================================================
# 9. PROP_WHEELSTOP (Exact bounds: X -0.80..+0.80, Y -0.08..+0.08, Z 0.0..0.10)
# ==============================================================================
def build_wheel_stop_lod(lod):
    k = K(lod=lod, seed=7109)
    # Chamfered precast concrete parking curb wheel-stop with reflective yellow/anthracite safety bands
    k.span(-0.80, 0.80, -0.08, 0.08, 0.00, 0.075, CONC_CURB, bevel=0.012 if k.hi else 0.0, skip="d")
    k.span(-0.76, 0.76, -0.06, 0.06, 0.068, 0.100, CONC_CURB, bevel=0.008 if k.hi else 0.0, skip="d")
    if lod <= 1:
        for sx in (-0.52, 0.0, 0.52):
            k.span(sx - 0.12, sx + 0.12, -0.066, 0.066, 0.066, 0.102, FUEL_GOLD)
        for bx in (-0.64, 0.64):
            k.cyl((bx, 0.0, 0.095), (bx, 0.0, 0.103), 0.016, 0.016, 6, ANTHRACITE)

    ob = k.build(f"Prop_WheelStop_LOD{lod}", ao=0.55, ground=True, rays=10 if lod == 0 else 6)
    return ob, k.tris()


def main():
    summary = [
        _export_worldkit("Dist_FuelCanopy", "env_distFuelCanopy", "environment", "walkable_hero_building", "Environment", "Environment", build_fuel_canopy_lod),
        _export_worldkit("Dist_TeaKiosk", "env_distTeaKiosk", "environment", "facade_module", "Environment", "Environment", build_tea_kiosk_lod),
        _export_worldkit("Hamidiye_EyyubiBufeBlock", "env_eyyubiBufeBlock", "environment", "walkable_hero_building", "Environment", "Environment", build_eyyubi_bufe_block_lod),
        _export_worldkit("Interior_TurkishKitchen", "int_turkishKitchen", "props", "hero", "Props", "Props", build_kitchen_lod),
        _export_worldkit("Interior_BathroomSet", "int_bathroomSet", "props", "hero", "Props", "Props", build_bathroom_lod),
        _export_worldkit("Interior_BedroomSet", "int_bedroomSet", "props", "hero", "Props", "Props", build_bedroom_lod),
        _export_worldkit("Interior_TurkishSofaL", "int_turkishSofaL", "props", "hero", "Props", "Props", build_sofal_lod),
        _export_worldkit("Hamidiye_AtaturkHighwayGuardrail", "prop_highwayGuardrail", "props", "hero", "Props", "Props", build_guardrail_lod),
        _export_worldkit("Prop_WheelStop", "prop_wheelStop", "props", "small_decor", "Props", "Props", build_wheel_stop_lod),
    ]
    print("[NEXT PKG3 DISTRICT+INTERIORS+ROADS COMPLETE]", json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
