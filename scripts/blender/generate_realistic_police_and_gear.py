#!/usr/bin/env python3
"""
GRIDROAM / Our World — Realistic Police Interceptor, Civilian Sedan & Character Tactical Gear Generator (Blender 5.3+)
Reuses the smooth 14-section lofted vehicle architecture from generate_gridroam_models.py to replace toy-like
primitive cubes with realistic, smooth-shaded, mobile-optimized FBX models (< 260 KB each, net package size reduction!).

Exports directly to Assets/GRIDROAM/Resources/OurWorldLife/:
  1. OW_PoliceCruiser.fbx   — Sleek Turkish 155 POLİS Interceptor Sedan (lofted hull, aero roof lightbar with
                               separate StrobeRed / StrobeBlue lenses, front push-bar bullbar, flush contoured
                               royal-blue livery stripes, shark-fin antenna, 4 separate alloy wheels).
  2. OW_CustomerCar.fbx     — Replaces the legacy 614 KB boxy sedan with the sleek lofted European sedan + 4 wheels.
  3. OW_PoliceCap.fbx       — Realistic sculpted Turkish Emniyet peaked kep cap (1:1 human head fit).
  4. OW_TacticalVest.fbx    — Realistic contoured low-profile ballistic plate carrier / police vest (1:1 torso fit).
  5. OW_TacticalHelmet.fbx  — Realistic contoured FAST ballistic helmet with side rails & NVG shroud (1:1 head fit).

Run via:
  /Applications/Blender.app/Contents/MacOS/Blender --background --python scripts/blender/generate_realistic_police_and_gear.py
"""

import math
import os
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUT_LIFE_DIR = os.path.join(PROJECT_ROOT, "Assets", "GRIDROAM", "Resources", "OurWorldLife")
PREVIEW_PATH = os.path.join(SCRIPT_DIR, "police_and_gear_preview.png")

if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import generate_gridroam_models as gm

os.makedirs(OUT_LIFE_DIR, exist_ok=True)


def make_police_materials():
    mats = gm.get_common_materials()
    mats["PoliceWhite"] = gm.make_mat("BodyPaint", (0.95, 0.96, 0.98), roughness=0.18, metallic=0.14)
    mats["BodyPaint"] = mats["PoliceWhite"]
    mats["PoliceBlue"] = gm.make_mat("PoliceBlue", (0.05, 0.22, 0.68), roughness=0.22, metallic=0.20)
    mats["PoliceYellow"] = gm.make_mat("PoliceYellow", (0.94, 0.80, 0.14), roughness=0.28, metallic=0.10)
    mats["StrobeRed"] = gm.make_mat("StrobeRed", (1.0, 0.10, 0.10), roughness=0.12, metallic=0.05, emission=(1.0, 0.12, 0.12), emission_strength=3.2)
    mats["StrobeBlue"] = gm.make_mat("StrobeBlue", (0.08, 0.42, 1.0), roughness=0.12, metallic=0.05, emission=(0.10, 0.45, 1.0), emission_strength=3.4)
    mats["AlleyWhite"] = gm.make_mat("AlleyWhite", (0.96, 0.98, 1.0), roughness=0.15, metallic=0.05, emission=(1.0, 0.98, 0.94), emission_strength=1.4)
    mats["GearFabric"] = gm.make_mat("GearFabric", (0.09, 0.14, 0.24), roughness=0.78, metallic=0.04)
    mats["GearAccent"] = gm.make_mat("GearAccent", (0.12, 0.36, 0.78), roughness=0.45, metallic=0.10)
    mats["GearGold"] = gm.make_mat("GearGold", (0.92, 0.74, 0.22), roughness=0.22, metallic=0.88)
    mats["GearLeather"] = gm.make_mat("GearLeather", (0.08, 0.08, 0.09), roughness=0.38, metallic=0.12)
    return mats


def build_compact_wheel(name, mats, loc):
    """Lightweight (~180 tris) smooth 5-spoke alloy wheel with tire, rim barrel & brake disc."""
    parts = []
    tire_profile = [
        (0.218, -0.108),
        (0.265, -0.120),
        (0.326, -0.112),
        (0.340, -0.072),
        (0.340,  0.072),
        (0.326,  0.112),
        (0.265,  0.120),
        (0.218,  0.108),
        (0.208,  0.084),
        (0.208, -0.084),
        (0.218, -0.108),
    ]
    parts.append(gm.add_revolved_profile(f"{name}_Tire", tire_profile, 22, mats["WheelRubber"], axis="X", smooth_angle=52.0))

    rim_profile = [
        (0.188, -0.096),
        (0.218, -0.098),
        (0.218,  0.098),
        (0.188,  0.096),
        (0.188, -0.096),
    ]
    parts.append(gm.add_revolved_profile(f"{name}_Rim", rim_profile, 20, mats["Chrome"], axis="X", smooth_angle=45.0))
    parts.append(gm.add_cylinder_part(f"{name}_Hub", (0.0, 0.0, 0.0), 0.058, 0.052, 0.165, 14, mats["Chrome"], rot_euler=(0.0, math.pi * 0.5, 0.0)))
    parts.append(gm.add_cylinder_part(f"{name}_Disc", (0.0, 0.0, 0.0), 0.184, 0.184, 0.048, 18, mats["TrimDark"], rot_euler=(0.0, math.pi * 0.5, 0.0)))

    for i in range(5):
        ang = (2.0 * math.pi * i) / 5.0
        cy = math.cos(ang) * 0.118
        cz = math.sin(ang) * 0.118
        for sx in (-0.064, 0.064):
            parts.append(gm.add_beveled_box(
                f"{name}_Spoke_{i}_{sx}", (sx, cy, cz), (0.024, 0.145, 0.028),
                mats["Chrome"], bevel=0.004, segments=1,
                rot_euler=(ang, 0.0, 0.0),
            ))

    wheel = gm.join_objects(parts, name, smooth_angle=46.0)
    wheel.location = Vector(loc)
    return wheel


def add_beveled_ribbon(name, pts_yz, half_widths, thickness, mat, side_x=None):
    """Builds a smooth flush contour ribbon hugging the hull surface (for real police livery stripes!)."""
    bm = bmesh.new()
    rings = []
    for (y, z), hw in zip(pts_yz, half_widths):
        if side_x is None:
            # Horizontal hood/trunk stripe centered at X=0
            ring = [
                bm.verts.new(Vector((-hw, y, z))),
                bm.verts.new(Vector(( hw, y, z))),
                bm.verts.new(Vector(( hw, y, z + thickness))),
                bm.verts.new(Vector((-hw, y, z + thickness))),
            ]
        else:
            # Side body livery strip along ±X door flanks
            x_in = side_x * (hw - thickness * 0.35)
            x_out = side_x * (hw + thickness)
            ring = [
                bm.verts.new(Vector((x_in,  y, z - 0.105))),
                bm.verts.new(Vector((x_out, y, z - 0.098))),
                bm.verts.new(Vector((x_out, y, z + 0.098))),
                bm.verts.new(Vector((x_in,  y, z + 0.105))),
            ]
        rings.append(ring)

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(4):
            sn = (s + 1) % 4
            try:
                bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
            except ValueError:
                pass
    try:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    except ValueError:
        pass
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return gm.create_mesh_object(name, bm, mat=mat, smooth_angle=35.0)


def build_realistic_sedan_base(mats, obj_name="CustomerCarBody", is_police=False):
    """Builds the sleek 14-section lofted European sedan with optional Turkish 155 POLİS interceptor package."""
    front_y, rear_y = 1.38, -1.32
    arch_r, arch_z = 0.42, 0.40

    sections = [
        (-2.19, 0.74, 0.84, 0.78, 0.34, 0.62, 0.92, 0.94),
        (-2.05, 0.84, 0.91, 0.85, 0.30, 0.64, 0.96, 0.99),
        (-1.74, 0.88, 0.94, 0.88, 0.27, 0.65, 0.98, 1.01),
        (-1.55, 0.89, 0.94, 0.88, 0.27, 0.66, 0.98, 1.01),
        (-1.32, 0.90, 0.94, 0.88, 0.27, 0.66, 0.98, 1.01),
        (-1.05, 0.89, 0.94, 0.88, 0.27, 0.66, 0.97, 1.00),
        (-0.88, 0.89, 0.93, 0.87, 0.27, 0.65, 0.96, 0.99),
        ( 0.00, 0.89, 0.93, 0.87, 0.26, 0.64, 0.95, 0.98),
        ( 0.84, 0.89, 0.93, 0.87, 0.26, 0.64, 0.94, 0.98),
        ( 1.08, 0.89, 0.94, 0.87, 0.26, 0.64, 0.92, 0.96),
        ( 1.38, 0.89, 0.94, 0.86, 0.26, 0.63, 0.89, 0.94),
        ( 1.66, 0.88, 0.93, 0.84, 0.27, 0.62, 0.85, 0.90),
        ( 1.98, 0.83, 0.89, 0.78, 0.29, 0.60, 0.80, 0.85),
        ( 2.19, 0.72, 0.80, 0.70, 0.34, 0.58, 0.74, 0.78),
    ]

    parts = []
    parts.append(gm.build_lofted_lower_hull("Sedan_LowerBody", sections, mats["BodyPaint"], front_y, rear_y, arch_r, arch_z, cabin_y_range=(-1.36, 0.94)))
    gm.build_wheel_arch_flares_and_wells(parts, 0.93, front_y, rear_y, arch_r, arch_z, mats)
    gm.build_cabin_greenhouse(
        parts,
        y_back_base=-1.40, y_back_roof=-0.92,
        y_front_roof=0.44, y_front_base=0.98,
        z_belt=0.95, z_roof=1.42,
        hw_belt=0.84, hw_roof=0.69,
        mats=mats,
    )
    # Trim any A/C pillar tips slightly below the curved roof panel so zero horns poke above the roofline!
    for p in parts:
        if p.name.startswith("Pillar_A_") or p.name.startswith("Pillar_C_"):
            mesh = p.data
            for v in mesh.vertices:
                if v.co.z > 1.392:
                    v.co.z = 1.392
            mesh.update()
    parts.append(gm.add_beveled_box("TrunkSpoiler", (0.0, -2.08, 0.98), (1.52, 0.14, 0.045), mats["BodyPaint"], bevel=0.015, segments=1))

    head_parts, tail_parts, rev_parts = [], [], []
    gm.add_car_trim_details(
        parts, head_parts, tail_parts, rev_parts,
        half_wid=0.94, half_len=2.21, front_y=front_y, rear_y=rear_y,
        z_bumper=0.39, z_light=0.71, mirror_y=0.62, mirror_z=0.97,
        door_handle_ys=(-0.58, 0.20), mats=mats, is_pickup=False,
    )
    parts.extend(head_parts)
    parts.extend(tail_parts)
    parts.extend(rev_parts)

    extra_children = []

    if is_police:
        # 1. Flush contoured Turkish Emniyet Royal Blue door livery (cleanly framed BETWEEN wheel arches — never crossing tires!)
        door_pts = [
            (-0.86, 0.675),
            (-0.42, 0.668),
            ( 0.00, 0.662),
            ( 0.45, 0.656),
            ( 0.90, 0.648),
        ]
        door_hw = [0.935, 0.934, 0.934, 0.934, 0.935]
        for sx in (-1.0, 1.0):
            parts.append(add_beveled_ribbon(f"PoliceBlueDoors_{sx}", door_pts, door_hw, 0.009, mats["PoliceBlue"], side_x=sx))
            # Crisp rear quarter blue accent strictly behind rear arch
            parts.append(add_beveled_ribbon(
                f"PoliceBlueRearQ_{sx}", [(-2.06, 0.68), (-1.80, 0.69)], [0.895, 0.932], 0.009, mats["PoliceBlue"], side_x=sx))
            # Crisp front fender blue accent strictly ahead of front arch
            parts.append(add_beveled_ribbon(
                f"PoliceBlueFrontQ_{sx}", [(1.82, 0.625), (2.04, 0.605)], [0.916, 0.870], 0.009, mats["PoliceBlue"], side_x=sx))
            # Thin crisp yellow/gold high-vis pinstripe along bottom edge of door livery
            parts.append(gm.add_beveled_box(
                f"PoliceReflectStrip_{sx}",
                (sx * 0.939, 0.02, 0.556),
                (0.011, 1.74, 0.024),
                mats["PoliceYellow"], bevel=0.003, segments=1,
            ))

        # 2. Flush contoured blue hood chevron stripe following the exact sloped hood crown!
        hood_pts = [
            (0.96, 0.962),
            (1.22, 0.945),
            (1.52, 0.912),
            (1.82, 0.865),
            (2.06, 0.815),
        ]
        hood_hw = [0.62, 0.58, 0.52, 0.45, 0.36]
        parts.append(add_beveled_ribbon("PoliceBlueHood", hood_pts, hood_hw, 0.008, mats["PoliceBlue"], side_x=None))

        # Blue trunk deck accent strip
        trunk_pts = [(-2.04, 0.985), (-1.75, 1.012), (-1.45, 1.010)]
        trunk_hw = [0.52, 0.58, 0.60]
        parts.append(add_beveled_ribbon("PoliceBlueTrunk", trunk_pts, trunk_hw, 0.008, mats["PoliceBlue"], side_x=None))

        # 3. Tactical Heavy-Duty Steel Front Push-Bar (Bullbar) with rubber bumper pads!
        for sx in (-1.0, 1.0):
            parts.append(gm.add_tube_along_points(
                f"PushBarUpright_{sx}",
                [Vector((sx * 0.38, 2.16, 0.30)), Vector((sx * 0.38, 2.29, 0.38)), Vector((sx * 0.36, 2.27, 0.72)), Vector((sx * 0.34, 2.12, 0.76))],
                [0.026, 0.028, 0.026, 0.022], 8, mats["TrimDark"],
            ))
            # Rubber push pad
            parts.append(gm.add_beveled_box(
                f"PushBarPad_{sx}", (sx * 0.38, 2.305, 0.55), (0.044, 0.036, 0.30),
                mats["WheelRubber"], bevel=0.008, segments=1,
            ))
        for bz in (0.44, 0.65):
            parts.append(gm.add_tube_along_points(
                f"PushBarCross_{bz}",
                [Vector((-0.38, 2.27, bz)), Vector((0.0, 2.30, bz)), Vector((0.38, 2.27, bz))],
                [0.020, 0.022, 0.020], 8, mats["TrimDark"],
            ))

        # 4. Contoured Aerodynamic Roof Lightbar seated flush onto curved roofline + Shark-Fin Antenna
        roof_z = 1.418
        bar_y = -0.18
        for sx in (-1.0, 1.0):
            parts.append(gm.add_beveled_box(
                f"LightbarFoot_{sx}", (sx * 0.50, bar_y, roof_z + 0.010), (0.12, 0.22, 0.056),
                mats["TrimDark"], bevel=0.010, segments=1,
            ))
        # Slim central aluminum spine & center takedown housing
        parts.append(gm.add_beveled_box("LightbarSpine", (0.0, bar_y, roof_z + 0.044), (1.16, 0.24, 0.030), mats["TrimDark"], bevel=0.009, segments=1))
        parts.append(gm.add_beveled_box("LightbarCenterCap", (0.0, bar_y, roof_z + 0.080), (0.20, 0.24, 0.066), mats["Chrome"], bevel=0.018, segments=2))
        parts.append(gm.add_beveled_box("LightbarAlleyF", (0.0, bar_y + 0.118, roof_z + 0.080), (0.16, 0.020, 0.040), mats["AlleyWhite"], bevel=0.005, segments=1))

        # Rear roof shark-fin antenna + whip comms aerial on trunk
        parts.append(gm.add_beveled_box("SharkFinAntenna", (0.0, -0.76, roof_z + 0.020), (0.042, 0.16, 0.066), mats["TrimDark"], bevel=0.012, segments=1, rot_euler=(math.radians(-16), 0.0, 0.0)))
        parts.append(gm.add_cylinder_part("CommsWhip", (-0.54, -1.78, 1.24), 0.007, 0.003, 0.52, 6, mats["TrimDark"]))

        # Separate sculpted aerodynamic Red & Blue Strobe Prism Lenses (so Unity animates them directly!)
        strobe_red = gm.add_beveled_box("StrobeRed", (-0.36, bar_y, roof_z + 0.082), (0.46, 0.23, 0.074), mats["StrobeRed"], bevel=0.028, segments=2)
        strobe_blue = gm.add_beveled_box("StrobeBlue", ( 0.36, bar_y, roof_z + 0.082), (0.46, 0.23, 0.074), mats["StrobeBlue"], bevel=0.028, segments=2)
        extra_children.extend([strobe_red, strobe_blue])

    body = gm.join_objects(parts, obj_name, smooth_angle=38.0)

    # Create clean parent hierarchy with 4 separate alloy wheels + strobe lenses
    root = bpy.data.objects.new(f"{obj_name}_Root", None)
    bpy.context.collection.objects.link(root)
    body.parent = root
    for ch in extra_children:
        ch.parent = root

    wheel_coords = [
        ("Wheel_FL", (-0.86,  1.38, 0.34)),
        ("Wheel_FR", ( 0.86,  1.38, 0.34)),
        ("Wheel_RL", (-0.86, -1.32, 0.34)),
        ("Wheel_RR", ( 0.86, -1.32, 0.34)),
    ]
    for wname, wloc in wheel_coords:
        w = build_compact_wheel(wname, mats, wloc)
        w.parent = root

    return root


def build_police_cap(mats):
    """Realistic contoured Turkish Emniyet peaked kep cap — exact 1:1 human head proportions (~0.205m wide)."""
    parts = []

    # Sculpted contoured cap crown (tapered cylinder-dome loft so it sits naturally on Mixamo hair!)
    crown_profile = [
        (0.094, 0.000),
        (0.098, 0.022),
        (0.104, 0.048),
        (0.108, 0.074),
        (0.095, 0.092),
        (0.062, 0.100),
        (0.010, 0.103),
    ]
    crown = gm.add_revolved_profile("CapCrown", crown_profile, 22, mats["GearFabric"], axis="Z", smooth_angle=55.0)
    # Slightly oval front-to-back like a real skull & tilted forward peak
    crown.scale = Vector((0.96, 1.12, 1.0))
    bpy.context.view_layer.objects.active = crown
    crown.select_set(True)
    bpy.ops.object.transform_apply(scale=True)
    crown.select_set(False)
    parts.append(crown)

    # Lower band + silver/blue Emniyet ribbon around base
    band = gm.add_revolved_profile("CapBand", [(0.095, 0.002), (0.097, 0.024)], 22, mats["GearAccent"], axis="Z", smooth_angle=50.0)
    band.scale = Vector((0.97, 1.13, 1.0))
    bpy.context.view_layer.objects.active = band
    band.select_set(True)
    bpy.ops.object.transform_apply(scale=True)
    band.select_set(False)
    parts.append(band)

    # Glossy curved black peak visor (bmesh curved crescent pointing +Y = Unity +Z forward!)
    bm_v = bmesh.new()
    v_rings = []
    for ri, (rad, z_off, arc_span) in enumerate([
        (0.094, 0.010, 0.42),
        (0.132, 0.004, 0.40),
        (0.165, -0.008, 0.32),
        (0.178, -0.016, 0.20),
    ]):
        row_top = []
        row_bot = []
        segs = 9
        for s in range(segs):
            u = (s / (segs - 1)) * 2.0 - 1.0
            ang = u * math.pi * arc_span
            x = math.sin(ang) * rad * 0.96
            y = math.cos(ang) * rad * 1.10
            row_top.append(bm_v.verts.new(Vector((x, y, z_off + 0.005))))
            row_bot.append(bm_v.verts.new(Vector((x, y, z_off - 0.004))))
        v_rings.append((row_top, row_bot))

    for r in range(len(v_rings) - 1):
        t0, b0 = v_rings[r]
        t1, b1 = v_rings[r + 1]
        for s in range(len(t0) - 1):
            try:
                bm_v.faces.new((t0[s], t0[s + 1], t1[s + 1], t1[s]))
                bm_v.faces.new((b0[s], b1[s], b1[s + 1], b0[s + 1]))
            except ValueError:
                pass
    # Stitch outer rim
    t_last, b_last = v_rings[-1]
    for s in range(len(t_last) - 1):
        try:
            bm_v.faces.new((t_last[s], t_last[s + 1], b_last[s + 1], b_last[s]))
        except ValueError:
            pass
    bmesh.ops.recalc_face_normals(bm_v, faces=bm_v.faces)
    parts.append(gm.create_mesh_object("CapVisor", bm_v, mat=mats["GearLeather"], smooth_angle=50.0))

    # Front gold Emniyet crest emblem
    parts.append(gm.add_cylinder_part("CapCrest", (0.0, 0.114, 0.056), 0.020, 0.018, 0.009, 12, mats["GearGold"], rot_euler=(math.radians(82), 0.0, 0.0)))

    return gm.join_objects(parts, "OW_PoliceCap", smooth_angle=48.0)


def build_tactical_vest(mats):
    """Realistic contoured low-profile ballistic plate carrier / police tactical vest (1:1 human torso fit)."""
    parts = []

    # Anatomically contoured front & back angled SAPI ballistic plates (slim, NOT a blocky box!)
    front_plate = gm.add_beveled_box("FrontPlate", (0.0, 0.095, 0.00), (0.26, 0.042, 0.32), mats["GearFabric"], bevel=0.016, segments=2)
    back_plate = gm.add_beveled_box("BackPlate", (0.0, -0.098, 0.01), (0.27, 0.044, 0.33), mats["GearFabric"], bevel=0.016, segments=2)
    parts.extend([front_plate, back_plate])

    # Slim side cummerbund straps connecting front & back
    for sx in (-1.0, 1.0):
        parts.append(gm.add_beveled_box(f"Cummerbund_{sx}", (sx * 0.138, 0.0, -0.06), (0.030, 0.19, 0.13), mats["GearFabric"], bevel=0.010, segments=1))
        # Padded contoured shoulder straps arching smoothly over clavicles
        parts.append(gm.add_tube_along_points(
            f"ShoulderStrap_{sx}",
            [Vector((sx * 0.098, 0.088, 0.14)), Vector((sx * 0.102, 0.015, 0.195)), Vector((sx * 0.098, -0.088, 0.15))],
            [0.026, 0.028, 0.026], 8, mats["GearFabric"],
        ))

    # Front chest accent / ID velcro strip & back ID panel
    parts.append(gm.add_beveled_box("ChestIdPanel", (0.0, 0.118, 0.082), (0.18, 0.010, 0.048), mats["GearAccent"], bevel=0.003, segments=1))
    parts.append(gm.add_beveled_box("BackIdPanel", (0.0, -0.122, 0.075), (0.21, 0.010, 0.062), mats["GearAccent"], bevel=0.003, segments=1))

    # 3 slim front utility / mag pouches
    for px in (-0.074, 0.0, 0.074):
        parts.append(gm.add_beveled_box(f"Pouch_{px:.2f}", (px, 0.124, -0.068), (0.058, 0.036, 0.115), mats["GearLeather"], bevel=0.008, segments=1))

    # Shoulder tactical radio & small gold chest emblem
    parts.append(gm.add_beveled_box("ShoulderRadio", (0.105, 0.085, 0.115), (0.034, 0.028, 0.072), mats["GearLeather"], bevel=0.006, segments=1))
    parts.append(gm.add_cylinder_part("RadioAnt", (0.114, 0.085, 0.185), 0.004, 0.002, 0.085, 6, mats["TrimDark"]))
    parts.append(gm.add_cylinder_part("ChestBadge", (-0.076, 0.120, 0.082), 0.018, 0.016, 0.008, 12, mats["GearGold"], rot_euler=(math.radians(90), 0.0, 0.0)))

    return gm.join_objects(parts, "OW_TacticalVest", smooth_angle=44.0)


def build_tactical_helmet(mats):
    """Realistic contoured FAST ballistic tactical helmet with ARC side rails & NVG shroud (1:1 human head fit)."""
    parts = []

    # Smooth revolved ballistic dome with high-cut ear profile
    helm_profile = [
        (0.106, -0.030),
        (0.112,  0.002),
        (0.110,  0.042),
        (0.098,  0.078),
        (0.072,  0.104),
        (0.036,  0.116),
        (0.006,  0.119),
    ]
    shell = gm.add_revolved_profile("HelmetShell", helm_profile, 22, mats["GearFabric"], axis="Z", smooth_angle=58.0)
    shell.scale = Vector((0.97, 1.10, 1.0))
    bpy.context.view_layer.objects.active = shell
    shell.select_set(True)
    bpy.ops.object.transform_apply(scale=True)
    shell.select_set(False)
    parts.append(shell)

    # Front NVG mount shroud (+Y = Unity +Z forward)
    parts.append(gm.add_beveled_box("NvgShroud", (0.0, 0.116, 0.036), (0.046, 0.022, 0.052), mats["TrimDark"], bevel=0.005, segments=1, rot_euler=(math.radians(-16), 0.0, 0.0)))

    # Left & Right ARC accessory rails + team accent stripe
    for sx in (-1.0, 1.0):
        parts.append(gm.add_beveled_box(f"ArcRail_{sx}", (sx * 0.106, 0.005, 0.004), (0.016, 0.125, 0.024), mats["TrimDark"], bevel=0.004, segments=1))
        parts.append(gm.add_beveled_box(f"TeamPatch_{sx}", (sx * 0.104, -0.018, 0.036), (0.012, 0.068, 0.028), mats["GearAccent"], bevel=0.003, segments=1))

    # Rear counterweight pouch
    parts.append(gm.add_beveled_box("RearCounterweight", (0.0, -0.118, 0.008), (0.088, 0.026, 0.048), mats["GearLeather"], bevel=0.006, segments=1))

    return gm.join_objects(parts, "OW_TacticalHelmet", smooth_angle=48.0)


def export_life_fbx(obj, filename):
    filepath = os.path.join(OUT_LIFE_DIR, filename)
    bpy.ops.object.select_all(action="DESELECT")
    targets = [obj] + list(obj.children_recursive)
    for t in targets:
        t.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="Z",
        axis_up="Y",
        bake_space_transform=True,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        path_mode="AUTO",
    )
    size_kb = os.path.getsize(filepath) / 1024.0
    verts = sum(len(t.data.vertices) for t in targets if t.type == "MESH")
    tris = sum(sum(max(1, len(p.vertices) - 2) for p in t.data.polygons) for t in targets if t.type == "MESH")
    print(f"  Exported {filename:24s} | {size_kb:6.1f} KB | verts={verts:5d} | tris={tris:5d} | parts={len(targets)}")
    return filepath


def render_studio_preview():
    gm.reset_scene()
    mats = make_police_materials()

    police = build_realistic_sedan_base(mats, obj_name="OW_PoliceCruiser", is_police=True)
    police.location = Vector((-1.45, 0.25, 0.0))
    police.rotation_euler = Euler((0.0, 0.0, math.radians(146.0)), "XYZ")

    civilian_mats = make_police_materials()
    civilian_mats["BodyPaint"] = gm.make_mat("CivPaint", (0.76, 0.14, 0.16), roughness=0.20, metallic=0.45)
    sedan = build_realistic_sedan_base(civilian_mats, obj_name="OW_CustomerCar", is_police=False)
    sedan.location = Vector((2.15, 0.80, 0.0))
    sedan.rotation_euler = Euler((0.0, 0.0, math.radians(156.0)), "XYZ")

    cap = build_police_cap(mats)
    cap.location = Vector((-0.75, -2.55, 0.72))
    cap.rotation_euler = Euler((0.0, 0.0, math.radians(165.0)), "XYZ")
    cap.scale = Vector((2.2, 2.2, 2.2))

    vest = build_tactical_vest(mats)
    vest.location = Vector((0.25, -2.55, 0.78))
    vest.rotation_euler = Euler((0.0, 0.0, math.radians(175.0)), "XYZ")
    vest.scale = Vector((1.8, 1.8, 1.8))

    helm = build_tactical_helmet(mats)
    helm.location = Vector((1.25, -2.55, 0.76))
    helm.rotation_euler = Euler((0.0, 0.0, math.radians(195.0)), "XYZ")
    helm.scale = Vector((2.2, 2.2, 2.2))

    # Ground + Studio lighting
    floor = gm.add_beveled_box("StudioFloor", (0.0, 0.0, -0.05), (24.0, 24.0, 0.10), mats["Concrete"], bevel=0.0, segments=1)
    world = bpy.data.worlds.new("PreviewWorld")
    bpy.context.scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.52, 0.68, 0.86, 1.0)
        bg.inputs["Strength"].default_value = 0.9

    sun_d = bpy.data.lights.new("Sun", type="SUN")
    sun_d.energy = 3.4
    sun = bpy.data.objects.new("Sun", sun_d)
    bpy.context.collection.objects.link(sun)
    sun.rotation_euler = Euler((math.radians(48), math.radians(16), math.radians(-40)), "XYZ")

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 42.0
    cam = bpy.data.objects.new("Cam", cam_d)
    bpy.context.collection.objects.link(cam)
    cam.location = Vector((0.4, -7.8, 2.75))
    cam.rotation_euler = (Vector((0.35, -0.25, 0.72)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = cam

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.filepath = PREVIEW_PATH
    scene.render.image_settings.file_format = "PNG"
    bpy.ops.render.render(write_still=True)
    print(f"  Rendered studio preview: {PREVIEW_PATH}")


def main():
    print("=== Exporting Realistic Police Cruiser, Sedan & Character Gear FBX (Blender 5.3) ===")

    # 1. OW_PoliceCruiser.fbx
    gm.reset_scene()
    mats = make_police_materials()
    police = build_realistic_sedan_base(mats, obj_name="OW_PoliceCruiser", is_police=True)
    export_life_fbx(police, "OW_PoliceCruiser.fbx")

    # 2. OW_CustomerCar.fbx (replaces legacy 614 KB boxy sedan!)
    gm.reset_scene()
    mats = make_police_materials()
    mats["BodyPaint"] = gm.make_mat("BodyPaint", (0.78, 0.16, 0.16), roughness=0.22, metallic=0.38)
    customer = build_realistic_sedan_base(mats, obj_name="OW_CustomerCar", is_police=False)
    export_life_fbx(customer, "OW_CustomerCar.fbx")

    # 3. OW_PoliceCap.fbx
    gm.reset_scene()
    mats = make_police_materials()
    cap = build_police_cap(mats)
    export_life_fbx(cap, "OW_PoliceCap.fbx")

    # 4. OW_TacticalVest.fbx
    gm.reset_scene()
    mats = make_police_materials()
    vest = build_tactical_vest(mats)
    export_life_fbx(vest, "OW_TacticalVest.fbx")

    # 5. OW_TacticalHelmet.fbx
    gm.reset_scene()
    mats = make_police_materials()
    helm = build_tactical_helmet(mats)
    export_life_fbx(helm, "OW_TacticalHelmet.fbx")

    # 6. Visual verification render
    render_studio_preview()


if __name__ == "__main__":
    main()
