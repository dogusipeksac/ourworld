"""Tur 6 Asset 2/3 (450cc Enduro / Off-Road Dirt Motorcycle): Moto_Dirt.

Implements the 6-Pillar GRIDROAM Gameplay-Camera Art Direction Standard on the untouched
off-road dirt motorcycle chassis (CycleStyle.Dirt — Eyyubi_Motosiklet):
  - Preserves exact CycleSpec("Dirt", 0) pivots & VehicleRig hierarchy:
      * Frame:   pivot (0, 0, 0)         -> VehicleRig 'Chassis'
      * Fork:    pivot (0, 0.367, 0.727) -> VehicleRig 'Fork' (steers around head axis)
      * Luggage: optional soft rally tail rack / drybag
  - Strict 3-LOD mobile budgets (LOD0 <= 5,800, LOD1 <= 2,600, LOD2 <= 950 tris,
    0 exclusive texture VRAM, Coachwork vertex-attribute shader, LOD2 AABB drift <= 6%):
      * Fork: Long-travel 48mm OhlinsGold inverted USD fork tubes + chrome inner stanchions +
        wraparound painted lower fork guards + CNC triple clamps + high-clearance sculpted MX
        beak front fender + Enduro rally number-plate mask with stacked LED headlamp + wide
        tapered MX bars with Renthal crossbar pad, wraparound barkbuster handguards, brake/clutch
        levers & left radial hydraulic disc caliper,
      * Frame: Twin-spar aluminum perimeter frame + steel lower cradle + heavy aluminum engine
        skid/bash plate + liquid-cooled 450cc single-cylinder DOHC engine with finned head,
        magnesium side cases & twin louvered side radiators + slim high-clearance MX fuel tank
        with sharp swept radiator shrouds + long grippy MX bench seat + pointed upswept MX rear
        fender with LED tail lamp & plate bracket + high-routed titanium exhaust header & upswept
        enduro muffler canister + cast aluminum swingarm with Pro-Link linkage, BremboRed coil
        monoshock, large rear sprocket, chain, rear caliper, toothed footpegs & kickstand.
"""
import json
import math
import os
import sys
import bpy
from mathutils import Vector

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", ".."))
FK_DIR = os.path.join(REPO_ROOT, "scripts", "blender", "fleetkit")
PIPE_SCRIPTS = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "scripts"))
PILOTS_DIR = os.path.dirname(os.path.abspath(__file__))
for p in (FK_DIR, PIPE_SCRIPTS, PILOTS_DIR):
    if p not in sys.path:
        sys.path.insert(0, p)

from fk import M, lerp
import twowheelers as tw
from build_pilot_coach_classic import bake_fleet_groups_to_collection
from build_pilot_twowheelers import _crisp_part_builder, _assign_preview_mats, build_upgraded_moto_wheel
import asset_qa
import export_fbx
import studio_qa_render

WIP_DIR = os.path.join(REPO_ROOT, "Art", "_WIP", "Vehicles", "veh_motoDirt_enduro")
EXPORT_FBX = os.path.join(REPO_ROOT, "Art", "_Exports", "Vehicles", "Moto_Dirt.fbx")
COLLECTION_NAME = "Tur6_Moto_Dirt"


def build_tur6_dirt_fork(lod):
    """Long-travel 48mm USD OhlinsGold Enduro fork, high MX beak fender, LED rally mask & barkbusters."""
    c = tw.CycleSpec("Dirt", 0)
    pb = _crisp_part_builder(lod, pivot=c.front)
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)

    leg_x = 0.098
    upper_y = c.crown
    lower_clamp = c.crown - Vector((0.0, 0.145, -0.044))
    f_segs = 10 if pb.hi else (6 if pb.mid else 5)

    # 1. CNC Billet Upper & Lower Triple Clamps + Steering Stem
    pb.box(upper_y, (leg_x * 2.40, 0.026, 0.088), M.Alloy, rot_deg=(-20, 0, 0), bevel=0.005 if pb.hi else 0.0)
    pb.box(lower_clamp, (leg_x * 2.45, 0.038, 0.096), M.Gunmetal, rot_deg=(-20, 0, 0), bevel=0.005 if pb.hi else 0.0)
    pb.cyl(lower_clamp - Vector((0, 0.02, 0)), upper_y + Vector((0, 0.03, 0)), 0.022, M.Steel, segs=8 if pb.hi else 6)

    # 2. Long-Travel 48mm Inverted USD Forks (OhlinsGold upper outer + Chrome lower stanchion + MX Fork Guards)
    for s in (-1.0, 1.0):
        ax_p = c.front + Vector((s * leg_x, 0.0, 0.0))
        top_p = upper_y + Vector((s * leg_x, 0.020, 0.0))
        split_p = ax_p.lerp(top_p, 0.42)
        pb.cyl(ax_p, split_p, 0.023, M.Chrome, segs=f_segs)
        pb.cyl(split_p - Vector((0, 0.012, 0)), top_p, 0.032, M.OhlinsGold, segs=f_segs)
        pb.box(ax_p + Vector((0, 0.012, -0.012)), (0.048, 0.072, 0.066), M.Gunmetal, bevel=0.005 if pb.hi else 0.0)
        if pb.mid:
            # Wraparound painted lower MX fork guards shielding chrome inner tubes from rocks
            pb.box(ax_p.lerp(split_p, 0.50) + Vector((0, 0, 0.030)), (0.052, 0.25, 0.028), M.Paint, rot_deg=(-18, 0, 0), bevel=0.005 if pb.hi else 0.0)
            if pb.hi:
                # Anodized preload adjuster cap on fork tops
                pb.cyl(top_p, top_p + Vector((0, 0.016, -0.005)), 0.022, M.BremboRed, segs=6)

    # Front Thru-Axle + Left Radial Hydraulic Front Brake Caliper
    pb.cyl(c.front - Vector((leg_x + 0.018, 0, 0)), c.front + Vector((leg_x + 0.018, 0, 0)), 0.015, M.Alloy, segs=6)
    if pb.mid:
        pb.box(c.front + Vector((-0.062, 0.068, -0.102)), (0.040, 0.098, 0.056), M.BremboRed, rot_deg=(-30, 0, 0), bevel=0.006 if pb.hi else 0.0)

    # 3. High-Mounted Sculpted MX Beak Front Fender (kept on LOD2 to preserve AABB silhouette!)
    hi_c = c.front + Vector((0.0, 0.145, -0.045))
    tw._fender_arc(pb, hi_c, c.radius + 0.035, 0.078, -20.0, 38.0, M.Paint, steps=9 if pb.hi else (6 if pb.mid else 4), drop_lip=0.020)

    # 4. Wide Tapered MX Handlebars, Risers, Crossbar Pad, Barkbuster Handguards & Levers
    stem_top = upper_y + Vector((0.0, 0.032, -0.010))
    for s in (-1.0, 1.0):
        g = Vector((s * c.grip.x, c.grip.y, c.grip.z))
        riser_p = stem_top + Vector((s * 0.055, 0.042, -0.008))
        pb.tube([stem_top, riser_p, Vector((s * c.grip.x * 0.56, g.y - 0.012, lerp(riser_p.z, g.z, 0.55))), g],
                0.0145, M.Alloy, segs=6 if pb.hi else 5, smooth_path=False)
        g_in = g - Vector((s * 0.062, -0.006, -0.012))
        g_out = g + Vector((s * 0.062, -0.006, -0.012))
        pb.cyl(g_in, g_out, 0.019, M.Rubber, segs=8 if pb.hi else 5)
        if pb.mid:
            # Wraparound aluminum-backed Enduro barkbuster handguards!
            pb.box(g + Vector((0, 0.006, 0.060)), (0.145, 0.072, 0.022), M.Paint, rot_deg=(0, -14 * s, 0), bevel=0.005 if pb.hi else 0.0)
            pb.cyl(g_out, g + Vector((s * 0.060, 0.006, 0.058)), 0.007, M.Alloy, segs=4)
            # Brake & clutch levers + master cylinder
            lev_base = g_in + Vector((0, 0.005, 0.020))
            pb.box(lev_base, (0.032, 0.028, 0.032), M.SatinBlack, bevel=0.003 if pb.hi else 0.0)
            pb.cyl(lev_base + Vector((0, 0, 0.016)), g_out + Vector((-s * 0.015, -0.014, 0.036)), 0.0055, M.Alloy, segs=4)

    if pb.mid:
        # Crossbar & foam Renthal pad
        pb.cyl((-0.145, c.grip.y - 0.008, c.grip.z + 0.012), (0.145, c.grip.y - 0.008, c.grip.z + 0.012), 0.022, M.SatinBlack, segs=8 if pb.hi else 6)

    # 5. Enduro Rally Front Number-Plate Cowl + Stacked LED Headlight + Trail Digital Dash
    lp = lower_clamp.lerp(upper_y, 0.54) + Vector((0.0, 0.015, 0.080))
    pb.box(lp + Vector((0, 0.032, 0)), (0.23, 0.24, 0.048), M.Paint, taper_top=0.80, rot_deg=(-14, 0, 0), bevel=0.010 if pb.hi else 0.0)
    pb.box(lp + Vector((0, -0.030, 0.026)), (0.145, 0.068, 0.032), M.SatinBlack, rot_deg=(-14, 0, 0), bevel=0.005 if pb.hi else 0.0)
    pb.box(lp + Vector((0, -0.030, 0.034)), (0.125, 0.050, 0.022), M.Head, rot_deg=(-14, 0, 0), bevel=0.003 if pb.hi else 0.0)
    if pb.mid:
        dp = upper_y + Vector((0.0, 0.058, 0.042))
        pb.box(dp, (0.115, 0.024, 0.072), M.SatinBlack, rot_deg=(-36, 0, 0), bevel=0.004 if pb.hi else 0.0)
        if pb.hi:
            pb.box(dp + Vector((0, 0.010, -0.004)), (0.095, 0.008, 0.052), M.DashGlow, rot_deg=(-36, 0, 0), bevel=0.0)

    return pb


def build_tur6_dirt_frame(lod):
    """450cc Enduro Twin-Spar Frame, Skid Plate, Radiators, MX Tank/Shrouds, Upswept Exhaust & Pro-Link Rear."""
    c = tw.CycleSpec("Dirt", 0)
    pb = _crisp_part_builder(lod, pivot=(0.0, 0.0, 0.0))
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)
    pb.add_ao_proxy_cylinder_x(c.rear, c.radius, c.width)

    f_segs = 8 if pb.hi else 5
    head_top = c.crown - Vector((0.0, 0.035, 0.025))
    head_bot = c.crown - Vector((0.0, 0.165, -0.005))
    piv = Vector((0.0, 0.44, -0.19))

    # 1. Aluminum Perimeter Twin-Spar Main Frame + Steel Lower Engine Cradle + Rear Subframe + Bash Plate
    pb.cyl(head_bot, head_top, 0.034, M.Alloy, segs=f_segs)
    for s in (-1.0, 1.0):
        # Forged aluminum perimeter twin spars
        pb.tube([
            head_top + Vector((s * 0.030, -0.020, -0.015)),
            Vector((s * 0.135, 0.72, 0.18)),
            Vector((s * 0.135, 0.56, -0.06)),
            piv + Vector((s * 0.120, 0.0, 0.0)),
        ], 0.024, M.Alloy, segs=6 if pb.hi else 5, smooth_path=False)
        # Steel downtube & lower engine cradle rails
        pb.tube([
            head_bot + Vector((s * 0.022, 0.0, -0.010)),
            Vector((s * 0.095, 0.34, 0.25)),
            Vector((s * 0.105, 0.30, -0.16)),
            piv + Vector((s * 0.115, -0.02, 0.0)),
        ], 0.016, M.Steel, segs=5, smooth_path=False)
        # Bolted aluminum rear subframe struts
        pb.cyl(piv + Vector((s * 0.115, 0.16, 0.02)), Vector((s * 0.095, 0.82, -0.66)), 0.015, M.Alloy, segs=5)
        pb.cyl(piv + Vector((s * 0.115, -0.02, 0.0)), Vector((s * 0.090, 0.78, -0.58)), 0.013, M.Alloy, segs=5)

    # Heavy Aluminum Skid / Bash Plate protecting lower engine cradle
    pb.box((0.0, 0.295, 0.05), (0.21, 0.022, 0.42), M.Alloy, bevel=0.005 if pb.hi else 0.0)
    pb.box((0.0, 0.355, 0.27), (0.19, 0.13, 0.022), M.Alloy, rot_deg=(-36, 0, 0), bevel=0.004 if pb.hi else 0.0)

    # 2. Liquid-Cooled 450cc Single-Cylinder DOHC Engine + Twin Aluminum Side Radiators
    pb.box((0.0, 0.44, 0.01), (0.22, 0.24, 0.31), M.Gunmetal, bevel=0.014 if pb.hi else 0.0)
    # Tall forward-canted single cylinder barrel & DOHC valve cover
    pb.cyl((0.0, 0.50, 0.06), (0.0, 0.72, 0.12), 0.072, M.Alloy, r1=0.078, segs=10 if pb.hi else 6)
    pb.box((0.0, 0.735, 0.125), (0.135, 0.048, 0.145), M.SatinBlack, rot_deg=(16, 0, 0), bevel=0.008 if pb.hi else 0.0)
    if pb.mid:
        # Magnesium clutch (right) & stator (left) crankcase covers
        pb.cyl((-0.115, 0.41, 0.02), (-0.145, 0.41, 0.02), 0.088, M.Titanium, segs=10 if pb.hi else 6)
        pb.cyl(( 0.115, 0.41, -0.01), ( 0.150, 0.41, -0.01), 0.092, M.Titanium, segs=10 if pb.hi else 6)
        # Twin side aluminum radiators + louvered guards
        for s in (-1.0, 1.0):
            pb.box((s * 0.135, 0.67, 0.29), (0.044, 0.21, 0.11), M.Alloy, rot_deg=(14, -12 * s, 0), bevel=0.004 if pb.hi else 0.0)
            pb.box((s * 0.148, 0.67, 0.32), (0.016, 0.19, 0.085), M.SatinBlack, rot_deg=(14, -12 * s, 0), bevel=0.0)

    # 3. Slim High-Clearance MX Fuel Tank + Sleek Tapered Radiator Shrouds + Grippy MX Bench Seat + High Tail
    tw._sculpted_moto_tank(pb, c)
    if pb.mid:
        # Sleek tapered diagonal MX radiator shrouds hugging tank & twin radiators (sculpted loft, zero boxy slab!)
        for s in (-1.0, 1.0):
            shroud_rings = [
                [Vector((s * 0.115, 0.84, 0.36)), Vector((s * 0.145, 0.72, 0.38)), Vector((s * 0.125, 0.59, 0.34))],
                [Vector((s * 0.132, 0.87, 0.22)), Vector((s * 0.155, 0.74, 0.24)), Vector((s * 0.128, 0.61, 0.20))],
                [Vector((s * 0.105, 0.84, 0.04)), Vector((s * 0.125, 0.74, 0.05)), Vector((s * 0.105, 0.65, 0.06))],
            ]
            pb.loft(shroud_rings, M.Paint, auto_angle=45.0, outward_hint=(s, 0.2, 0.1))
            pb.box((s * 0.128, 0.64, 0.04), (0.022, 0.11, 0.19), M.SatinBlack, rot_deg=(10, -6 * s, 0), bevel=0.004 if pb.hi else 0.0)

    # Long grippy MX bench seat flowing smoothly from tank to upswept pointed MX rear fender (kept on LOD2!)
    pb.box((0.0, 0.855, -0.22), (0.178, 0.088, 0.62), M.LeatherBlack, rot_deg=(6, 0, 0), bevel=0.022 if pb.hi else 0.0)
    tail_rings = [
        [Vector((-0.112, 0.82, -0.44)), Vector((0.0, 0.85, -0.44)), Vector((0.112, 0.82, -0.44))],
        [Vector((-0.098, 0.87, -0.68)), Vector((0.0, 0.90, -0.68)), Vector((0.098, 0.87, -0.68))],
        [Vector((-0.068, 0.91, -0.95)), Vector((0.0, 0.93, -0.95)), Vector((0.068, 0.91, -0.95))],
    ]
    pb.loft(tail_rings, M.Paint, outward_hint=(0.0, 1.0, 0.0))
    # Rear LED Enduro tail lamp + slim tail-tidy license plate bracket
    pb.box((0.0, 0.895, -0.90), (0.098, 0.032, 0.046), M.Tail, bevel=0.004 if pb.hi else 0.0)
    pb.box((0.0, 0.79, -0.91), (0.145, 0.115, 0.014), M.SatinBlack, rot_deg=(-36, 0, 0), bevel=0.002 if pb.hi else 0.0)
    if pb.mid:
        pb.box((0.0, 0.785, -0.922), (0.125, 0.092, 0.008), M.PlateWhite, rot_deg=(-36, 0, 0), bevel=0.0)
        # Side MX oval race number plates
        for s in (-1.0, 1.0):
            pb.box((s * 0.138, 0.77, -0.48), (0.032, 0.165, 0.35), M.Paint, rot_deg=(8, -6 * s, 0), bevel=0.008 if pb.hi else 0.0)

    # 4. Cast Aluminum Long-Travel Swingarm, Pro-Link Linkage, BremboRed Coil Monoshock & Drivetrain
    sw_x = 0.118
    for s in (-1.0, 1.0):
        pb.tube([
            piv + Vector((s * 0.110, 0.0, 0.0)),
            Vector((s * sw_x, 0.39, -0.46)),
            c.rear + Vector((s * sw_x, 0.0, 0.0)),
        ], 0.026, M.Alloy, segs=6 if pb.hi else 5, smooth_path=False)
        pb.box(c.rear + Vector((s * sw_x, 0.0, 0.0)), (0.030, 0.066, 0.095), M.Gunmetal, bevel=0.004 if pb.hi else 0.0)
    # Rear thru-axle
    pb.cyl(c.rear - Vector((sw_x + 0.020, 0, 0)), c.rear + Vector((sw_x + 0.020, 0, 0)), 0.015, M.Alloy, segs=6)

    # Progressive BremboRed Coil-Over Rear Monoshock + Piggyback Reservoir
    sh_top = Vector((0.0, 0.74, -0.25))
    sh_bot = Vector((0.0, 0.42, -0.35))
    pb.cyl(sh_bot, sh_top, 0.022, M.SatinBlack, segs=8 if pb.hi else 6)
    pb.cyl(sh_bot.lerp(sh_top, 0.16), sh_bot.lerp(sh_top, 0.80), 0.044, M.BremboRed, segs=10 if pb.hi else 6)
    if pb.mid:
        # Large off-road 48T rear sprocket, chain & rear disc brake caliper
        sp_x = -0.092
        pb.cyl((sp_x - 0.007, c.rear.y, c.rear.z), (sp_x + 0.007, c.rear.y, c.rear.z), 0.125, M.Gunmetal, segs=14 if pb.hi else 8)
        pb.tube([Vector((sp_x, 0.44, -0.14)), Vector((sp_x, c.rear.y + 0.118, c.rear.z))], 0.007, M.Steel, segs=4, smooth_path=False)
        pb.tube([Vector((sp_x, 0.36, -0.14)), Vector((sp_x, c.rear.y - 0.118, c.rear.z))], 0.007, M.Steel, segs=4, smooth_path=False)
        # Right-side rear hydraulic disc caliper
        pb.box(c.rear + Vector((0.088, 0.062, 0.060)), (0.038, 0.072, 0.056), M.BremboRed, rot_deg=(24, 0, 0), bevel=0.005 if pb.hi else 0.0)
        # Toothed wide steel MX footpegs + rear brake/shifter levers + kickstand
        for s in (-1.0, 1.0):
            pb.box((s * 0.20, 0.37, -0.12), (0.095, 0.022, 0.052), M.Steel, bevel=0.003 if pb.hi else 0.0)
        pb.cyl((-0.115, 0.35, -0.16), (-0.185, 0.11, -0.34), 0.012, M.SatinBlack, segs=5)

    # 5. High-Routed Titanium Exhaust Header & Upswept Enduro Silencer Canister (+X Right Side)
    pb.tube([
        Vector((0.03, 0.62, 0.17)),
        Vector((0.155, 0.60, 0.16)),
        Vector((0.165, 0.56, -0.12)),
        Vector((0.152, 0.68, -0.44)),
    ], 0.022, M.Titanium, segs=7 if pb.hi else 5, smooth_path=False)
    pb.cyl((0.152, 0.68, -0.44), (0.142, 0.78, -0.78), 0.048, M.Alloy, r1=0.042, segs=10 if pb.hi else 6)
    pb.cyl((0.142, 0.78, -0.78), (0.140, 0.795, -0.83), 0.038, M.Carbon, r1=0.026, segs=8 if pb.hi else 6)

    return pb


def main():
    os.makedirs(WIP_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(EXPORT_FBX), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    col = bpy.data.collections.new(COLLECTION_NAME)
    bpy.context.scene.collection.children.link(col)

    c = tw.CycleSpec("Dirt", 0)
    groups = {
        "Frame":   [build_tur6_dirt_frame(l) for l in range(3)],
        "Fork":    [build_tur6_dirt_fork(l) for l in range(3)],
        "Luggage": [tw.build_cycle_luggage("Dirt", l) for l in range(3)],
    }
    group_summary = bake_fleet_groups_to_collection(groups, col, ao_dist=1.15, ground_ao=True)

    blend_path = os.path.join(WIP_DIR, "veh_motoDirt_enduro.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    # Studio QA render WITH Wheels_Fleet knobby dirt wheels mounted & Fork positioned at steering pivot!
    prev_col = bpy.data.collections.new("QA_Preview_Dirt")
    bpy.context.scene.collection.children.link(prev_col)
    moved_forks = []
    for ob in list(col.objects):
        if ob.name.startswith(("Frame_L0_", "Fork_L0_")):
            prev_col.objects.link(ob)
            if ob.name.startswith("Fork_L0_"):
                ob.location = (c.front.x, -c.front.z, c.front.y)
                moved_forks.append(ob)

    w_col = bpy.data.collections.new("QA_Temp_DirtWheels")
    bpy.context.scene.collection.children.link(w_col)
    w_groups = {
        "WheelF": [build_upgraded_moto_wheel(0, spoked=True, knobby=True)],
        "WheelR": [build_upgraded_moto_wheel(0, spoked=True, knobby=True)],
    }
    bake_fleet_groups_to_collection(w_groups, w_col, ao_dist=0.45, ground_ao=False)
    for ob in list(w_col.objects):
        r_sc = c.radius / 0.324
        if ob.name.startswith("WheelF_"):
            ob.location = (c.front.x, -c.front.z, c.front.y)
            ob.scale = (c.width / 0.147, r_sc, r_sc)
        else:
            ob.location = (c.rear.x, -c.rear.z, c.rear.y)
            ob.scale = ((c.width * 1.29) / 0.147, r_sc, r_sc)
        prev_col.objects.link(ob)

    assigned_main, tmp_mats_main = _assign_preview_mats(col, paint_rgb=(0.14, 0.40, 0.22))
    _, tmp_mats_w = _assign_preview_mats(w_col, paint_rgb=(0.14, 0.40, 0.22))
    col.hide_render = True
    try:
        render_info = studio_qa_render.render_qa_sheets(
            out_dir=WIP_DIR,
            front_axis="-Y",
            target_collection="QA_Preview_Dirt",
            gameplay_distance_m=4.6,
        )
    finally:
        col.hide_render = False
        for ob in moved_forks:
            ob.location = (0.0, 0.0, 0.0)
        for ob in list(prev_col.objects):
            prev_col.objects.unlink(ob)
        bpy.data.collections.remove(prev_col)
        for ob in list(w_col.objects):
            me = ob.data
            bpy.data.objects.remove(ob, do_unlink=True)
            if me and me.users == 0:
                bpy.data.meshes.remove(me)
        bpy.data.collections.remove(w_col)
        for ob in assigned_main:
            ob.data.materials.clear()
        for pm in tmp_mats_main + tmp_mats_w:
            if pm.name in bpy.data.materials:
                bpy.data.materials.remove(pm)

    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    qa_json_path = os.path.join(WIP_DIR, "blender_qa.json")
    qa_rep = asset_qa.run_asset_qa(
        category="vehicles",
        subtier="two_wheeler",
        preset_name="fleet",
        target_collection=COLLECTION_NAME,
        allow_chassis_ground_clearance=True,
        output_json_path=qa_json_path,
    )
    if qa_rep["status"] != "PASSED":
        raise RuntimeError(f"Moto_Dirt Blender QA FAILED: {qa_rep['errors']}")

    exp_info = export_fbx.export_asset_fbx(
        out_fbx_path=EXPORT_FBX,
        preset_name="fleet",
        target_collection=COLLECTION_NAME,
    )

    manifest = {
        "asset_id": "veh_motoDirt_enduro",
        "target_unity_name": "Moto_Dirt",
        "category": "vehicles",
        "subtier": "two_wheeler",
        "export_preset": "fleet",
        "shader_family": "GRIDROAM/Coachwork",
        "blend_file": blend_path,
        "fbx_file": EXPORT_FBX,
        "lod_triangles": qa_rep["metrics"]["lod_triangles"],
        "optional_attachment_triangles": qa_rep["metrics"]["optional_attachment_triangles"],
        "group_summary": group_summary,
        "dimensions_m": qa_rep["metrics"]["dimensions_m"],
        "lod0_draw_calls": qa_rep["metrics"]["lod0_draw_calls"],
        "render_sheets": render_info,
        "export_info": exp_info,
        "qa_status": qa_rep["status"],
        "warnings": qa_rep["warnings"],
    }
    with open(os.path.join(WIP_DIR, "asset_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)

    print("[TUR6 DIRT MOTO COMPLETE] Moto_Dirt:", json.dumps({
        "status": qa_rep["status"],
        "lods": qa_rep["metrics"]["lod_triangles"],
        "dims": qa_rep["metrics"]["dimensions_m"],
        "warnings": qa_rep["warnings"],
    }, indent=2))


if __name__ == "__main__":
    main()
