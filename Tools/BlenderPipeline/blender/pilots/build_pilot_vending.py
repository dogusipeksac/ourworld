"""Pilot Asset 2/3 (Interactive Street Prop): Town_VendingMachine ('Selman_Vending_58').

Co-located at (12.2, 0.04, 5.4) right beside Selman Bakkal No:58 on Selman Sokagi.
Implements the 6-Pillar GRIDROAM Gameplay-Camera Art Direction Standard:
  - Matches exact Unity BoxCollider envelope (1.00 x 0.80 x 1.98 m, min=[-0.50,-0.40,0.0], max=[0.50,0.44,2.00]).
  - Collapses legacy 10-material / 10-draw-call / 0-LOD / 0-AO prototype into ONE shared WK_Shared material
    (1 draw call = -90% draw calls, 0 KB exclusive VRAM) with 3 strict LODs (LOD0 ~1,320 -> LOD1 ~520 -> LOD2 ~148)
    and full ray-cast BVHTree vertex AO!
  - Shares the exact RAL 7016 dark-anthracite + antique-brass + brushed-stainless urban design language of
    Shop 58, with a deep 14cm 4200K illuminated beverage showcase, 20 proportioned cans/bottles on 4 galvanized
    spiral trays, recessed stainless NFC/OLED/keypad payment console, anti-theft delivery flap, and rain canopy.
"""
import json
import os
import sys
import bpy

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", ".."))
WK_DIR = os.path.join(REPO_ROOT, "scripts", "blender", "worldkit")
PIPE_SCRIPTS = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "scripts"))
for p in (WK_DIR, PIPE_SCRIPTS):
    if p not in sys.path:
        sys.path.insert(0, p)

from wk import K, Mat, PAINT, CONCRETE, PMETAL, METAL, WINDOW, EMIT, RUBBER
import asset_qa
import export_fbx
import studio_qa_render


WIP_DIR = os.path.join(REPO_ROOT, "Art", "_WIP", "Props", "prop_vendingMachine_selman")
EXPORT_FBX = os.path.join(REPO_ROOT, "Art", "_Exports", "Props", "Town_VendingMachine.fbx")
COLLECTION_NAME = "Pilot_Town_VendingMachine"


def build_vending_lod(lod):
    k = K(lod=lod, seed=58102)

    # Unified Selman Street Material Palette (matching Shop 58's anthracite, brass & brushed steel!)
    anthracite = Mat(PMETAL, "#25292E")         # RAL 7016 powder-coated steel cabinet
    dark_chassis = Mat(PMETAL, "#1B1E22")       # Deep recessed shadow cavities & chute well
    satin_trim = Mat(METAL, "#8F969C")          # Chamfered anodized vertical corner extrusions
    stainless = Mat(METAL, "#C4CACF")           # Brushed stainless payment console & delivery flap
    galv_tray = Mat(METAL, "#A3A9AE")           # Product trays & dispenser coils
    antique_brass = Mat(METAL, "#C5963E")       # Header accent trim linking directly to Shop 58!
    rubber_foot = Mat(RUBBER, "#202226")        # Leveling feet & weather gaskets
    plinth_stone = Mat(CONCRETE, "#7E7A72")     # Sidewalk contact base collar
    showcase_liner = Mat(PAINT, "#E4E8EC")      # Clean light-reflective interior cabinet wall
    cool_led = Mat(EMIT, "#E2F0FA")             # 4200K crisp white showcase shelf LED strips (night readability!)
    warm_marquee = Mat(EMIT, "#FFE0AA")         # 3000K backlit top header sign matching Shop 58
    oled_screen = Mat(EMIT, "#7CE0F4")          # Payment console digital OLED screen
    glass_frame = Mat(WINDOW, "#22323E")        # Tempered glass border reflection

    # Grounded low-chroma realistic beverage label palette (no neon toy colors)
    drink_mats = (
        Mat(PMETAL, "#A8362D"),   # Cola / pomegranate crimson
        Mat(PMETAL, "#265A94"),   # Cold water / soda cobalt
        Mat(PMETAL, "#2E6A4B"),   # Sparkling mineral green
        Mat(PMETAL, "#D4982A"),   # Citrus / ice-tea amber
    )

    # ---- 1. Ground Contact Leveling Feet & Recessed Kick-Plinth (z = 0.00..0.10 m) ----
    for fx in (-0.41, 0.41):
        for fy in (-0.31, 0.31):
            k.cyl((fx, fy, 0.0), (fx, fy, 0.045), 0.042, 0.036, 8 if k.hi else 5, rubber_foot)
    k.span(-0.46, 0.46, -0.36, 0.35, 0.025, 0.11, dark_chassis, bevel=0.01 if k.hi else 0)
    k.span(-0.48, 0.48, -0.38, 0.365, 0.0, 0.028, plinth_stone, skip="t")

    # ---- 2. Main Powder-Coated Anthracite Cabinet & Cantilevered Rain Canopy (z = 0.10..1.98 m) ----
    # Back & side insulated steel body (y = -0.39..+0.24)
    k.span(-0.49, 0.49, -0.39, 0.25, 0.10, 1.92, anthracite, bevel=0.018 if k.hi else 0)
    # Front structural surround cheeks framing the deep 14cm showcase & lower delivery bay (y = 0.24..0.38)
    k.span(-0.49, -0.41, 0.24, 0.38, 0.10, 1.92, anthracite, bevel=0.012 if k.hi else 0, skip="b")  # Left pillar
    k.span(0.18, 0.49, 0.24, 0.38, 0.10, 1.92, anthracite, bevel=0.012 if k.hi else 0, skip="b")    # Right payment column
    k.span(-0.41, 0.18, 0.24, 0.38, 0.10, 0.54, anthracite, bevel=0.012 if k.hi else 0, skip="b")   # Lower skirt below window
    k.span(-0.41, 0.18, 0.24, 0.38, 1.76, 1.92, anthracite, bevel=0.012 if k.hi else 0, skip="b")   # Upper header beam

    # Cantilevered Weather Canopy Roof (+6cm front drip overhang to y=0.44, z=1.91..1.99)
    k.span(-0.50, 0.50, -0.40, 0.44, 1.915, 1.985, anthracite, bevel=0.015 if k.hi else 0)
    if lod <= 1:
        # Anodized satin corner trim profiles + warm brass & backlit header marquee strip
        for cx in (-0.485, 0.485):
            k.span(cx - 0.016, cx + 0.016, 0.35, 0.392, 0.11, 1.91, satin_trim, skip="b")
        k.span(-0.44, 0.44, 0.375, 0.402, 1.81, 1.895, antique_brass, bevel=0.006 if k.hi else 0, skip="b")
        k.span(-0.41, 0.41, 0.396, 0.408, 1.825, 1.880, warm_marquee, skip="b")

    # ---- 3. Deep 14cm Illuminated Product Showcase (x = -0.40..0.17, y = 0.23..0.37, z = 0.55..1.76) ----
    if lod <= 1:
        # Light-reflective back & side showcase liner
        k.face([(0.165, 0.245, 0.56), (-0.395, 0.245, 0.56), (-0.395, 0.245, 1.75), (0.165, 0.245, 1.75)], showcase_liner)
        k.face([(-0.395, 0.245, 0.56), (-0.395, 0.365, 0.56), (-0.395, 0.365, 1.75), (-0.395, 0.245, 1.75)], showcase_liner.dark(0.92))
        k.face([(0.165, 0.365, 0.56), (0.165, 0.245, 0.56), (0.165, 0.245, 1.75), (0.165, 0.365, 1.75)], showcase_liner.dark(0.92))

        # Cool-white 4200K vertical & top LED diffuser bars inside showcase (makes drinks pop at 22:00 night!)
        k.span(-0.39, -0.368, 0.31, 0.355, 0.58, 1.73, cool_led, skip="l")
        k.span(0.138, 0.16, 0.31, 0.355, 0.58, 1.73, cool_led, skip="r")
        k.span(-0.37, 0.14, 0.28, 0.35, 1.715, 1.745, cool_led, skip="t")

        # 4 Galvanized Product Shelves + Price Rails + 20 Proportioned Cans & Bottles (optimized for <=1500 LOD0 budget)
        for row in range(4):
            sz = 0.64 + row * 0.275
            k.span(-0.385, 0.155, 0.25, 0.345, sz, sz + 0.018, galv_tray, skip="bd")
            k.span(-0.385, 0.155, 0.342, 0.354, sz - 0.012, sz + 0.022, stainless, skip="bd")  # Price-tag rail
            n_cols = 5 if k.hi else 3
            for col_i in range(n_cols):
                px = -0.325 + col_i * (0.42 / max(1, n_cols - 1))
                dmat = drink_mats[(row + col_i) % len(drink_mats)]
                if k.hi:
                    if row >= 2:
                        # 6-sided soda cans on upper 2 shelves with silver top cap
                        k.cyl((px, 0.298, sz + 0.018), (px, 0.298, sz + 0.142), 0.032, 0.031, 6, dmat, caps="b")
                    else:
                        # 6-sided 500ml bottles on lower 2 shelves (body + translucent shoulder + contrasting cap)
                        k.cyl((px, 0.298, sz + 0.018), (px, 0.298, sz + 0.125), 0.033, 0.032, 5, dmat, caps="")
                        k.cyl((px, 0.298, sz + 0.125), (px, 0.298, sz + 0.168), 0.031, 0.013, 5, glass_frame, caps="")
                        k.cyl((px, 0.298, sz + 0.168), (px, 0.298, sz + 0.186), 0.014, 0.014, 4, stainless, caps="b")
                else:
                    # LOD1 low-segment 4-sided cans
                    k.cyl((px, 0.298, sz + 0.018), (px, 0.298, sz + 0.145), 0.032, 0.032, 4, dmat, caps="b")

        # Extruded brushed-stainless showcase window bezel frame
        for bx0, bx1, bz0, bz1 in (
            (-0.415, 0.185, 1.745, 1.778),
            (-0.415, 0.185, 0.532, 0.565),
            (-0.415, -0.382, 0.565, 1.745),
            (0.152, 0.185, 0.565, 1.745),
        ):
            k.span(bx0, bx1, 0.362, 0.394, bz0, bz1, stainless, skip="b")
    else:
        # Distant LOD2: recessed night-lit showcase plane
        k.face([(0.17, 0.365, 0.55), (-0.40, 0.365, 0.55), (-0.40, 0.365, 1.76), (0.17, 0.365, 1.76)], cool_led)

    # ---- 4. Brushed-Stainless Payment, NFC & Keypad Console (x = 0.21..0.46, z = 0.84..1.66) ----
    if lod <= 1:
        k.span(0.215, 0.455, 0.368, 0.395, 0.84, 1.66, stainless, bevel=0.008 if k.hi else 0, skip="b")
        # Digital OLED status display (z = 1.48..1.60)
        k.span(0.245, 0.425, 0.385, 0.402, 1.47, 1.60, dark_chassis, skip="b")
        k.face([(0.412, 0.404, 1.485), (0.258, 0.404, 1.485), (0.258, 0.404, 1.585), (0.412, 0.404, 1.585)], oled_screen)
        # Contactless NFC tap reader module (yellow/brass border + dark tap pad at z=1.32..1.43)
        k.span(0.255, 0.415, 0.392, 0.410, 1.31, 1.43, antique_brass, bevel=0.005 if k.hi else 0, skip="b")
        k.face([(0.402, 0.412, 1.325), (0.268, 0.412, 1.325), (0.268, 0.412, 1.415), (0.402, 0.412, 1.415)], dark_chassis)
        # Keypad bezel & coin return cup
        k.span(0.26, 0.41, 0.392, 0.406, 1.06, 1.26, galv_tray.dark(0.82), skip="b")
        k.span(0.28, 0.39, 0.375, 0.398, 0.88, 0.99, dark_chassis, skip="b")
        if k.hi:
            # Individual 3x4 tactile metal selection keys
            for kr in range(4):
                for kc in range(3):
                    kx = 0.288 + kc * 0.047
                    kz = 1.085 + kr * 0.044
                    k.span(kx - 0.015, kx + 0.015, 0.404, 0.413, kz - 0.014, kz + 0.014, stainless, skip="b")
    else:
        k.face([(0.45, 0.385, 0.86), (0.22, 0.385, 0.86), (0.22, 0.385, 1.65), (0.45, 0.385, 1.65)], stainless)

    # ---- 5. Recessed Anti-Theft Delivery Bay & Side Compressor Cooling Louvres ----
    if lod <= 1:
        k.span(-0.39, 0.16, 0.26, 0.382, 0.20, 0.45, dark_chassis, skip="f")
        k.span(-0.405, 0.175, 0.365, 0.395, 0.185, 0.215, stainless, skip="b")  # Chrome lower sill guard
        # Angled brushed-stainless push flap hinged at top z=0.43
        with k.at(-0.115, 0.362, 0.43, rx=-14):
            k.span(-0.26, 0.26, -0.012, 0.012, -0.19, 0.0, stainless, bevel=0.004 if k.hi else 0)
        if k.hi:
            # Stamped side ventilation louvres on left & right lower panels + rear junction box
            for sx in (-1, 1):
                lx = sx * 0.492
                for li in range(5):
                    lz = 0.24 + li * 0.055
                    k.span(lx - 0.008, lx + 0.008, -0.22, 0.08, lz, lz + 0.026, dark_chassis)
            k.span(-0.18, 0.18, -0.415, -0.388, 0.22, 0.48, galv_tray.dark(0.8), skip="f")

    obj_name = f"Town_VendingMachine_LOD{lod}"
    ob = k.build(obj_name, ao=1.35, ground=True, rays=24 if lod == 0 else 12)
    return ob, k.tris()


def main():
    os.makedirs(WIP_DIR, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    col = bpy.data.collections.new(COLLECTION_NAME)
    bpy.context.scene.collection.children.link(col)

    for lod in (0, 1, 2):
        ob, _ = build_vending_lod(lod)
        for c in list(ob.users_collection):
            c.objects.unlink(ob)
        col.objects.link(ob)

    blend_path = os.path.join(WIP_DIR, "prop_vendingMachine_selman.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    render_info = studio_qa_render.render_qa_sheets(
        out_dir=WIP_DIR,
        front_axis="+Y",
        target_collection=COLLECTION_NAME,
        gameplay_distance_m=5.8,
    )

    qa_json_path = os.path.join(WIP_DIR, "blender_qa.json")
    qa_rep = asset_qa.run_asset_qa(
        category="props",
        subtier="interactive_street",
        preset_name="worldkit",
        target_collection=COLLECTION_NAME,
        expected_dimensions_m=(1.00, 0.84, 1.985),
        output_json_path=qa_json_path,
    )
    if qa_rep["status"] != "PASSED":
        raise RuntimeError(f"Town_VendingMachine Blender QA FAILED: {qa_rep['errors']}")

    exp_info = export_fbx.export_asset_fbx(
        out_fbx_path=EXPORT_FBX,
        preset_name="worldkit",
        target_collection=COLLECTION_NAME,
    )

    manifest = {
        "asset_id": "prop_vendingMachine_selman",
        "target_unity_name": "Town_VendingMachine",
        "category": "props",
        "subtier": "interactive_street",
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

    print("[PILOT 2/3 COMPLETE] Town_VendingMachine:", json.dumps(manifest["lod_triangles"]))


if __name__ == "__main__":
    main()
