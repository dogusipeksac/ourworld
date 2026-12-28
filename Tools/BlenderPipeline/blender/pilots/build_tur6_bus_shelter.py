"""Tur 6 Asset 3/3 (Istanbul IETT Architectural Bus Stop Shelter): Prop_BusShelter.

Upgrades the primitive 216-tri / 2-LOD WorldKit bus shelter used across ALL 6 IETT bus stops
(including Selman Sk. · Evim No:48 `IETT_Stop_iett_stop_selman`, Kuzeyyaka & ParkingWorld):
  - Exact 1:1 WorldKit footprint & collider match:
      X: -2.50..+2.50 m (5.00 m wide)
      Y: -0.95..+0.97 m (1.92 m deep, back wall at -Y, open front toward +Y road)
      Z:  0.00..+2.56 m (2.56 m tall, grounded at Z=0 on IslandBusSystem BasePad)
  - Aligns cleanly with IslandBusSystem.cs solid colliders:
      PostL/PostR, BackGlass, BenchSeat (open front pedestrian walkway preserved!)
  - Strict 3-LOD mobile budgets (_LOD0 / _LOD1 / _LOD2, 1 shared WK_Shared material,
    1 draw call, 0 KB exclusive VRAM, full BVHTree ray-cast vertex AO):
      * Architectural cantilevered aluminum-steel canopy with recessed structural cross-ribs,
        drip edge gutter, authentic desaturated Istanbul IETT turquoise header band & 3000K
        warm-white recessed night LED soffit light bar,
      * Heavy flanged RAL 7016 powder-coated steel structural columns with bolted baseplates
        and overhead cantilever gussets,
      * Two framed tempered-glass rear windscreens with stainless spider-clamp brackets & lower
        splash-clearance gap, plus a slim left-end windbreak glass panel,
      * Ergonomic slatted teak-oak passenger bench (4 beveled seat slats, 3 backrest slats,
        cast-steel cantilevered legs & armrests matching Tur 2 Town_ParkBench language!),
      * Right-end illuminated City-Light Poster (CLP) transit map vitrine with warm night glow
        & subtle geometric Istanbul transit map graphic,
      * Integrated stainless municipal drop-chute litter bin mounted cleanly to the left-rear
        column inside the shelter footprint (zero sidewalk/walkway intrusion!).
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

from wk import K, Mat, PAINT, PMETAL, METAL, WOOD, WINDOW, EMIT, P
from build_tur3_selman_kit import run_one_asset


def build_bus_shelter_lod(lod):
    k = K(lod=lod, seed=60606)

    # Harmonized GRIDROAM Istanbul Street Furniture Palette (75/18/7 desaturated PBR values)
    anthracite = Mat(PMETAL, "#262B32")       # RAL 7016 structural columns, mullions & CLP casing
    steel_dark = Mat(PMETAL, "#383F48")       # Canopy fascia ribs, seat brackets & bin hood
    stainless  = Mat(METAL,  "#B8C0C8")       # Spider clamps, anchor bolts & municipal litter bin body
    iett_teal  = Mat(PMETAL, "#2A7A86")       # Authentic desaturated Istanbul IETT transit turquoise accent
    iett_gold  = Mat(PMETAL, "#C89836")       # Subtle IETT route header stripe accent
    teak_wood  = Mat(WOOD,   "#8B5E3C")       # Slatted teak timber bench (matches Tur 2 Town_ParkBench!)
    teak_dark  = Mat(WOOD,   "#6E482C")       # Subtle slat grain alternation
    glass_tint = Mat(WINDOW, "#6E8EA0")       # Architectural tempered transit windscreen glass
    soffit_wht = Mat(PAINT,  "#D8D6CF")       # Clean light underside ceiling panel reflecting LED wash
    warm_led   = Mat(EMIT,   "#FFE4B5")       # 3000K recessed canopy night LED strip
    clp_glow   = Mat(EMIT,   "#F2D7A4")       # Warm backlit City-Light Poster (CLP) transit vitrine
    map_navy   = Mat(PAINT,  "#2D4560")       # Stylized transit map sea/header blocks
    map_red    = Mat(PAINT,  "#A84438")       # Stylized transit route accent line
    map_cream  = Mat(PAINT,  "#E5DDD0")       # Stylized transit map card paper

    # ---- 1. Architectural Cantilevered Canopy Roof (exact bounds X=-2.50..+2.50, Y=-0.95..+0.97, Z=2.40..2.56) ----
    # Main upper deck + subtle pitched rain fascia
    k.span(-2.50, 2.50, -0.95, 0.95, 2.46, 2.56, anthracite, bevel=0.016 if k.hi else 0.0)
    # Recessed bright soffit ceiling pan (Z=2.42..2.46)
    k.span(-2.38, 2.38, -0.82, 0.84, 2.42, 2.46, soffit_wht, skip="u")
    # Front IETT Turquoise & Gold fascia header strip facing the street (+Y = +0.93..+0.97)
    k.span(-2.44, 2.44, 0.93, 0.97, 2.46, 2.545, iett_teal, bevel=0.004 if k.hi else 0.0, skip="b")
    if lod <= 1:
        k.span(-2.42, 2.42, 0.945, 0.974, 2.435, 2.462, iett_gold, skip="b")
        # Structural cross-ribs under canopy soffit (5 architectural rafters)
        for rx in (-2.38, -1.20, 0.0, 1.20, 2.38):
            k.span(rx - 0.035, rx + 0.035, -0.86, 0.86, 2.37, 2.43, steel_dark, skip="u")
        # Recessed continuous 3000K warm night LED ceiling strip
        k.span(-1.85, 1.85, -0.18, 0.06, 2.405, 2.426, warm_led, skip="u")

    # ---- 2. Flanged Structural Steel Columns + Bolted Anchor Baseplates + Canopy Gussets ----
    # Rear columns (x = -2.40, 0.0, +2.40 @ y = -0.82) & Front corner columns (x = -2.40, +2.40 @ y = +0.74)
    rear_xs = (-2.40, 0.0, 2.40)
    front_xs = (-2.40, 2.40)
    for x in rear_xs:
        k.span(x - 0.055, x + 0.055, -0.88, -0.76, 0.04, 2.44, anthracite, bevel=0.008 if k.hi else 0.0, skip="ud")
        # Bolted steel anchor baseplate flush at Z=0.00..0.045
        k.span(x - 0.095, x + 0.095, -0.92, -0.72, 0.00, 0.045, steel_dark, bevel=0.006 if k.hi else 0.0, skip="d")
        if k.hi:
            for bx in (-0.065, 0.065):
                for by in (-0.065, 0.065):
                    k.cyl((x + bx, -0.82 + by, 0.045), (x + bx, -0.82 + by, 0.060), 0.011, 0.011, 6, stainless)
    for x in front_xs:
        k.span(x - 0.048, x + 0.048, 0.69, 0.79, 0.04, 2.44, anthracite, bevel=0.008 if k.hi else 0.0, skip="ud")
        k.span(x - 0.088, x + 0.088, 0.65, 0.83, 0.00, 0.045, steel_dark, bevel=0.006 if k.hi else 0.0, skip="d")
        if lod <= 1:
            # Diagonal upper cantilever brace tying front & rear columns under canopy
            k.beam((x, -0.76, 2.18), (x, -0.34, 2.42), 0.045, 0.045, steel_dark)
            k.beam((x, 0.69, 2.22), (x, 0.34, 2.42), 0.045, 0.045, steel_dark)

    # ---- 3. Tempered Glass Rear Windscreens + Extruded Mullions + Stainless Spider Clamps ----
    for xa, xb in ((-2.34, -0.06), (0.06, 2.34)):
        # Double-sided architectural tempered glass pane (leaves 0.24m bottom sweep/drain gap!)
        q = [(xb, -0.82, 0.26), (xa, -0.82, 0.26), (xa, -0.82, 2.24), (xb, -0.82, 2.24)]
        k.face(q, glass_tint)
        k.face(q[::-1], glass_tint)
        # Upper & lower horizontal extruded transom rails
        k.span(xa, xb, -0.86, -0.78, 0.22, 0.28, anthracite, skip="lr")
        k.span(xa, xb, -0.86, -0.78, 2.22, 2.28, anthracite, skip="lr")
        if lod <= 1:
            # Mid-height safety visibility frosted/metal stripe & center vertical mullion bar
            mx = (xa + xb) * 0.5
            k.span(mx - 0.022, mx + 0.022, -0.845, -0.795, 0.26, 2.24, steel_dark, skip="ud")
            # Stainless glass spider-clamp discs at panel corners
            if k.hi:
                for sx in (xa + 0.14, xb - 0.14):
                    for sz in (0.44, 2.04):
                        k.cyl((sx, -0.855, sz), (sx, -0.785, sz), 0.028, 0.028, 8, stainless)

    # Left-side narrow windbreak glass bay (leaves front y=+0.30..+0.70 wide open for pedestrians!)
    if lod <= 1:
        q_l = [(-2.40, -0.74, 0.26), (-2.40, 0.24, 0.26), (-2.40, 0.24, 2.24), (-2.40, -0.74, 2.24)]
        k.face(q_l, glass_tint)
        k.face(q_l[::-1], glass_tint)
        k.span(-2.44, -2.36, -0.76, 0.26, 0.22, 0.28, anthracite)
        k.span(-2.44, -2.36, -0.76, 0.26, 2.22, 2.28, anthracite)
        k.span(-2.435, -2.365, 0.22, 0.28, 0.26, 2.24, steel_dark)

    # ---- 4. Ergonomic Slatted Teak-Oak Passenger Bench (aligns with IslandBusSystem BenchSeat collider!) ----
    # Collider sits at center (0, -0.25..0.45 in Unity), bench sits at x=-1.48..+1.48, y=-0.64..-0.20, z=0.0..0.92
    if lod <= 1:
        # 4 beveled timber seat slats (alternating subtle warm grain)
        for si in range(4):
            sy = -0.58 + si * 0.108
            k.span(-1.48, 1.48, sy, sy + 0.088, 0.44, 0.485, teak_wood if si % 2 == 0 else teak_dark, bevel=0.008 if k.hi else 0.0)
        # 3 angled backrest timber slats
        for bi in range(3):
            bz = 0.62 + bi * 0.115
            by = -0.64 - bi * 0.018
            k.span(-1.48, 1.48, by - 0.042, by, bz, bz + 0.092, teak_wood if bi % 2 == 0 else teak_dark, bevel=0.006 if k.hi else 0.0)
        # 3 heavy cantilevered steel bench frames + curved armrests (zero legs poking into walking lane!)
        for lx in (-1.22, 0.0, 1.22):
            k.span(lx - 0.032, lx + 0.032, -0.58, -0.46, 0.00, 0.45, anthracite, skip="ud")
            k.span(lx - 0.055, lx + 0.055, -0.62, -0.42, 0.00, 0.035, steel_dark, skip="d")
            # Cantilever seat-pan bracket & backrest spine
            k.span(lx - 0.026, lx + 0.026, -0.64, -0.22, 0.40, 0.445, steel_dark)
            k.span(lx - 0.024, lx + 0.024, -0.69, -0.63, 0.42, 0.92, steel_dark)
            # Armrest divider hoop (authentic Istanbul municipal bench!)
            if k.hi:
                k.span(lx - 0.022, lx + 0.022, -0.62, -0.26, 0.60, 0.632, anthracite, bevel=0.005)
                k.span(lx - 0.022, lx + 0.022, -0.30, -0.26, 0.46, 0.61, anthracite)
    else:
        # Clean LOD2 silhouette bench
        k.span(-1.48, 1.48, -0.60, -0.20, 0.43, 0.49, teak_wood)
        k.span(-1.48, 1.48, -0.70, -0.62, 0.62, 0.93, teak_wood)
        for lx in (-1.22, 1.22):
            k.span(lx - 0.035, lx + 0.035, -0.58, -0.44, 0.00, 0.44, anthracite)

    # ---- 5. Illuminated City-Light Poster (CLP) Transit Map Vitrine (right bay x=+2.26..+2.48) ----
    # Beveled anthracite lightbox cabinet (exact match to original right-bay footprint!)
    k.span(2.26, 2.48, -0.72, 0.64, 0.30, 2.18, anthracite, bevel=0.016 if k.hi else 0.0)
    # Recessed inner display bezel + warm backlit transit map panel on both inner (-X) & outer (+X) faces!
    for face_x, flip in ((2.256, True), (2.484, False)):
        q_p = [(face_x, -0.62, 0.42), (face_x, 0.54, 0.42), (face_x, 0.54, 2.06), (face_x, -0.62, 2.06)]
        k.face(q_p[::-1] if flip else q_p, clp_glow)
        if lod <= 1:
            # Subtle layered Istanbul transit map header & route graphic (slightly offset by 3mm, zero Z-fight)
            gx = face_x - 0.003 if flip else face_x + 0.003
            q_hdr = [(gx, -0.58, 1.80), (gx, 0.50, 1.80), (gx, 0.50, 2.02), (gx, -0.58, 2.02)]
            k.face(q_hdr[::-1] if flip else q_hdr, iett_teal)
            q_card = [(gx, -0.56, 0.52), (gx, 0.48, 0.52), (gx, 0.48, 1.74), (gx, -0.56, 1.74)]
            k.face(q_card[::-1] if flip else q_card, map_cream)
            if k.hi:
                gx2 = gx - 0.003 if flip else gx + 0.003
                # Stylized Bosphorus + transit corridor lines inside poster
                q_r1 = [(gx2, -0.48, 1.18), (gx2, 0.40, 1.18), (gx2, 0.40, 1.24), (gx2, -0.48, 1.24)]
                q_r2 = [(gx2, -0.42, 0.86), (gx2, 0.32, 0.86), (gx2, 0.32, 0.92), (gx2, -0.42, 0.92)]
                q_r3 = [(gx2, -0.10, 0.62), (gx2, 0.02, 0.62), (gx2, 0.02, 1.62), (gx2, -0.10, 1.62)]
                k.face(q_r1[::-1] if flip else q_r1, map_red)
                k.face(q_r2[::-1] if flip else q_r2, map_navy)
                k.face(q_r3[::-1] if flip else q_r3, iett_teal)

    # ---- 6. Integrated Municipal Stainless Litter Bin (tucked cleanly inside left-rear corner x=-2.08, y=-0.58) ----
    if lod <= 1:
        bx, by = -2.06, -0.56
        # Mounting bracket arm to left-rear column
        k.span(-2.36, bx - 0.14, by - 0.04, by + 0.04, 0.48, 0.58, anthracite)
        # Cylindrical perforated stainless municipal litter drum + rain dome hood + dark drop-chute opening
        k.cyl((bx, by, 0.18), (bx, by, 0.78), 0.175, 0.185, 12 if k.hi else 8, stainless)
        k.cyl((bx, by, 0.78), (bx, by, 0.82), 0.195, 0.195, 12 if k.hi else 8, anthracite)
        # Hood pillars & domed rain cap leaving front drop opening
        for hx in (-0.14, 0.14):
            k.span(bx + hx - 0.02, bx + hx + 0.02, by - 0.03, by + 0.03, 0.81, 0.98, anthracite)
        k.cyl((bx, by, 0.96), (bx, by, 1.03), 0.205, 0.12, 12 if k.hi else 8, steel_dark)
        if k.hi:
            # Subtle decorative collar bands around stainless bin
            k.cyl((bx, by, 0.24), (bx, by, 0.28), 0.188, 0.188, 12, steel_dark)
            k.cyl((bx, by, 0.68), (bx, by, 0.72), 0.192, 0.192, 12, iett_teal)

    ob = k.build(f"Prop_BusShelter_LOD{lod}", ao=0.55, ground=True, rays=16 if lod == 0 else 8)
    return ob, k.tris()


def main():
    res = run_one_asset(
        asset_id="prop_busShelter_iett",
        unity_name="Prop_BusShelter",
        category="environment",
        subtier="facade_module",
        wip_subdir="Props",
        export_subdir="Props",
        builder_fn=build_bus_shelter_lod,
        gameplay_dist=8.2,
        expected_dims=(5.00, 1.92, 2.56),
    )
    print("[TUR6 BUS SHELTER COMPLETE] Prop_BusShelter:", json.dumps({
        "status": res["qa_status"],
        "lods": res["lod_triangles"],
        "dims": res["dimensions_m"],
        "warnings": res["warnings"],
    }, indent=2))


if __name__ == "__main__":
    main()
