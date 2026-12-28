"""Tur 2 Street Prop Fix & Upgrade: Istanbul_ATM ('Selman_ATM_1' beside Selman_Vending_58).

Resolves the glowing backwards neon-blue night ATM defect and upgrades Istanbul_ATM to the
6-Pillar GRIDROAM Gameplay-Camera Art Direction Standard:
  - Oriented with banking interface facing -Y in Blender so after WorldKit FBX export (axis_forward='Z',
    bake_space_transform=True) its front faces +Z in Unity, matching the legacy 10-part Istanbul_ATM.fbx
    child transform contract and facing straight SOUTH onto Selman Sokagi!
  - Replaces solid navy-blue box + giant 40cm neon-blue EMIT slab (2 LODs) with a cohesive RAL 7016
    dark-anthracite + brushed-stainless + antique-brass banking kiosk (3 full LODs: LOD0 <= 1,200,
    LOD1 <= 550, LOD2 <= 200 tris, 1 WK_Shared draw call, 0 KB exclusive VRAM, ray-cast BVHTree AO).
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


WIP_DIR = os.path.join(REPO_ROOT, "Art", "_WIP", "Props", "prop_istanbulAtm_selman")
EXPORT_FBX = os.path.join(REPO_ROOT, "Art", "_Exports", "Props", "Istanbul_ATM.fbx")
COLLECTION_NAME = "Pilot_Istanbul_ATM"


def build_atm_lod(lod):
    k = K(lod=lod, seed=58101)

    # Build in canonical +Y-front coordinates first, then rotate 180 deg around Z via k.at(rz=180)
    # so the exported mesh faces -Y in Blender (+Z in Unity -> street-facing on Selman_ATM_1!).
    anthracite = Mat(PMETAL, "#25292E")         # RAL 7016 powder-coated steel vault cabinet
    dark_recess = Mat(PMETAL, "#1A1D21")        # Deep anti-skimming shadow alcove & slots
    satin_trim = Mat(METAL, "#8E959B")          # Chamfered anodized vertical corner extrusions
    stainless = Mat(METAL, "#C5CBD0")           # Brushed stainless banking fascia & PIN shelf
    antique_brass = Mat(METAL, "#C5963E")       # Warm brass accent linking to Shop 58 & Vending!
    plinth_stone = Mat(CONCRETE, "#7E7A72")     # Sidewalk concrete/basalt anchor base
    rubber_gasket = Mat(RUBBER, "#202226")      # Tactile keypad buttons & base seal
    glass_bezel = Mat(WINDOW, "#1F2D38")        # Anti-glare tempered display glass surround
    ui_screen = Mat(EMIT, "#9AD6E6")            # Balanced neutral-cool LCD banking screen (no neon blowout!)
    card_led = Mat(EMIT, "#6FD89C")             # Subtle emerald EMV card-throat guide LED
    warm_downlight = Mat(EMIT, "#FFE0AA")       # 3000K warm alcove task downlight & slim header sign

    with k.at(0.0, 0.0, 0.0, rz=180):
        # ---- 1. Ground Contact Plinth & Recessed Toe-Kick (z = 0.00..0.12 m) ----
        k.span(-0.50, 0.50, -0.40, 0.38, 0.0, 0.045, plinth_stone, bevel=0.01 if k.hi else 0, skip="d")
        k.span(-0.47, 0.47, -0.37, 0.35, 0.045, 0.12, dark_recess, skip="td")

        # ---- 2. Lower Steel Safe Vault & Main Anthracite Housing (z = 0.12..2.08 m) ----
        # Rear & side main body (y = -0.38..+0.22)
        k.span(-0.49, 0.49, -0.38, 0.23, 0.12, 2.00, anthracite, bevel=0.018 if k.hi else 0, skip="d")
        # Lower armored safe door panel on front (z = 0.12..0.86, y = 0.22..0.35)
        k.span(-0.49, 0.49, 0.22, 0.35, 0.12, 0.86, anthracite, bevel=0.014 if k.hi else 0, skip="bd")
        if lod <= 1:
            # Recessed stainless safe-door seam & plinthkick plate
            k.span(-0.38, 0.38, 0.345, 0.362, 0.18, 0.78, dark_recess, skip="b")
            k.span(-0.36, 0.36, 0.355, 0.366, 0.20, 0.76, anthracite.dark(0.92), bevel=0.006 if k.hi else 0, skip="b")

        # Side privacy cheek wings framing the 16cm deep banking alcove (z = 0.86..1.98, y = 0.22..0.40)
        k.span(-0.49, -0.38, 0.22, 0.40, 0.86, 2.00, anthracite, bevel=0.014 if k.hi else 0, skip="bd")
        k.span(0.38, 0.49, 0.22, 0.40, 0.86, 2.00, anthracite, bevel=0.014 if k.hi else 0, skip="bd")

        # Cantilevered weather canopy hood (+8cm front overhang to y = 0.46, z = 1.98..2.09)
        k.span(-0.50, 0.50, -0.39, 0.46, 1.99, 2.08, anthracite, bevel=0.016 if k.hi else 0)

        if lod <= 1:
            # Anodized satin corner extrusions matching Town_VendingMachine right beside it!
            for cx in (-0.485, 0.485):
                k.span(cx - 0.016, cx + 0.016, 0.34, 0.406, 0.13, 1.99, satin_trim, skip="b")

        # ---- 3. Upper Architectural Fascia & Warm Task Downlight (z = 1.72..1.99 m) ----
        k.span(-0.38, 0.38, 0.22, 0.39, 1.72, 1.99, anthracite, bevel=0.01 if k.hi else 0, skip="b")
        if lod <= 1:
            # Slim antique-brass frame + warm-lit ATM marquee ribbon (replaces huge neon-blue slab!)
            k.span(-0.34, 0.34, 0.382, 0.408, 1.79, 1.93, antique_brass, bevel=0.006 if k.hi else 0, skip="b")
            k.span(-0.315, 0.315, 0.402, 0.414, 1.81, 1.91, warm_downlight, skip="b")
            if k.hi:
                k.lettering(0.0, 1.86, 0.34, 0.068, 0.418, anthracite, "ATM")
            # Warm 3000K recessed alcove downlight under canopy soffit illuminating keypad
            k.span(-0.30, 0.30, 0.30, 0.38, 1.705, 1.722, warm_downlight, skip="t")

        # ---- 4. Brushed-Stainless Banking Console, Angled PIN Shelf & LCD Screen (z = 0.86..1.72 m) ----
        # Projecting ergonomic stainless PIN-pad counter (z = 0.86..0.95, y = 0.22..0.47)
        k.span(-0.38, 0.38, 0.22, 0.47, 0.86, 0.94, stainless, bevel=0.012 if k.hi else 0, skip="b")
        # Sloped brushed-stainless upper console backplate (z = 0.94..1.72, y = 0.23..0.28)
        k.span(-0.38, 0.38, 0.21, 0.275, 0.94, 1.72, stainless, skip="b")

        if lod <= 1:
            # Recessed anti-glare 15" display bezel + balanced LCD banking screen (left-center x = -0.31..0.11)
            k.span(-0.32, 0.12, 0.255, 0.292, 1.16, 1.54, glass_bezel, bevel=0.008 if k.hi else 0, skip="b")
            k.face([(0.09, 0.295, 1.19), (-0.29, 0.295, 1.19), (-0.29, 0.295, 1.51), (0.09, 0.295, 1.51)], ui_screen)

            # Right-hand transaction module: EMV card reader with emerald throat + NFC contactless pad + receipt slot
            k.span(0.16, 0.33, 0.26, 0.302, 1.16, 1.54, dark_recess, bevel=0.006 if k.hi else 0, skip="b")
            k.span(0.19, 0.30, 0.295, 0.316, 1.32, 1.38, card_led, skip="b")        # Illuminated card slot
            k.span(0.19, 0.30, 0.295, 0.308, 1.44, 1.47, satin_trim, skip="b")      # Receipt printer lip
            k.span(0.19, 0.30, 0.295, 0.310, 1.19, 1.27, glass_bezel, skip="b")     # NFC tap reader

            # Motorized cash dispenser shutter below screen (x = -0.28..0.10, z = 0.99..1.09)
            k.span(-0.28, 0.10, 0.26, 0.295, 0.98, 1.09, dark_recess, skip="b")
            k.span(-0.25, 0.07, 0.282, 0.298, 1.00, 1.06, satin_trim, skip="b")

            # Recessed anti-skimming PIN pad shield & tactile keypad on stainless counter
            k.span(-0.20, 0.08, 0.32, 0.44, 0.94, 0.965, dark_recess, skip="bd")
            if k.hi:
                # Privacy PIN hood side shields + 4x3 keypad matrix + pinhole security camera
                k.span(-0.21, -0.185, 0.31, 0.44, 0.94, 1.01, satin_trim, skip="bd")
                k.span(0.065, 0.09, 0.31, 0.44, 0.94, 1.01, satin_trim, skip="bd")
                for r_i in range(3):
                    for c_i in range(4):
                        bx = -0.15 + c_i * 0.058
                        by = 0.35 + r_i * 0.030
                        bmat = antique_brass if c_i == 3 and r_i == 1 else (card_led if c_i == 3 and r_i == 2 else rubber_gasket)
                        k.box((bx, by, 0.970), (0.040, 0.022, 0.012), bmat)
                # Pinhole camera dome in upper stainless brow
                k.cyl((0.0, 0.275, 1.63), (0.0, 0.292, 1.63), 0.018, 0.014, 8, glass_bezel)
        else:
            # LOD2 distant clean screen & fascia silhouette
            k.face([(0.10, 0.285, 1.18), (-0.30, 0.285, 1.18), (-0.30, 0.285, 1.52), (0.10, 0.285, 1.52)], ui_screen)
            k.span(-0.32, 0.32, 0.38, 0.405, 1.80, 1.92, warm_downlight, skip="b")

    return k.build("Istanbul_ATM_LOD%d" % lod, ao=0.55)


def main():
    os.makedirs(WIP_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(EXPORT_FBX), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0

    col = bpy.data.collections.new(COLLECTION_NAME)
    scene.collection.children.link(col)

    lod_objs = []
    for lod in (0, 1, 2):
        obj = build_atm_lod(lod)
        for c in list(obj.users_collection):
            c.objects.unlink(obj)
        col.objects.link(obj)
        lod_objs.append(obj)

    blend_path = os.path.join(WIP_DIR, "prop_istanbulAtm_selman.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    for o in lod_objs:
        o.hide_render = not o.name.endswith("_LOD0")
    renders = studio_qa_render.render_qa_sheets(
        out_dir=WIP_DIR,
        front_axis="-Y",
        target_collection=COLLECTION_NAME,
        gameplay_distance_m=4.6,
    )
    for o in lod_objs:
        o.hide_render = False
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    qa_path = os.path.join(WIP_DIR, "blender_qa.json")
    qa_report = asset_qa.run_asset_qa(
        category="props",
        subtier="interactive_street",
        preset_name="worldkit",
        target_collection=COLLECTION_NAME,
        expected_dimensions_m=(1.00, 0.86, 2.08),
        output_json_path=qa_path,
    )
    if qa_report["status"] != "PASSED":
        raise RuntimeError(f"Istanbul_ATM Blender QA FAILED: {qa_report['errors']}")

    exp_res = export_fbx.export_asset_fbx(
        out_fbx_path=EXPORT_FBX,
        preset_name="worldkit",
        target_collection=COLLECTION_NAME,
    )

    manifest = {
        "asset_id": "prop_istanbulAtm_selman",
        "target_unity_name": "Istanbul_ATM",
        "category": "props",
        "subtier": "interactive_street",
        "export_preset": "worldkit",
        "shader_family": "GRIDROAM/WorldKit",
        "blend_file": blend_path,
        "fbx_file": EXPORT_FBX,
        "renders": renders,
        "qa_status": qa_report["status"],
        "lod_triangles": qa_report["metrics"].get("lod_triangles", {}),
        "dimensions_m": qa_report["metrics"].get("dimensions_m", []),
        "export_result": exp_res,
    }
    with open(os.path.join(WIP_DIR, "asset_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)

    print("[PILOT ATM SUMMARY]", json.dumps({
        "status": qa_report["status"],
        "errors": qa_report["errors"],
        "warnings": qa_report["warnings"],
        "lods": qa_report["metrics"].get("lod_triangles"),
    }, indent=2))


if __name__ == "__main__":
    main()
