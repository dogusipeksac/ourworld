"""Tur 5 Vehicle Overhaul 2/2 (Full-Suspension Trail Mountain Bike): Bike_Mountain.

Implements the 6-Pillar GRIDROAM Gameplay-Camera Art Direction Standard on the untouched
mountain bike chassis (CycleStyle.Mountain — Park/Farm/Trail MTB fleet):
  - Preserves exact CycleSpec("Mountain", 0) pivots & BicycleController.CrankRadius = 0.15 m:
      * Frame:   pivot (0, 0, 0)         -> VehicleRig 'Chassis'
      * Fork:    pivot (0, 0.367, 0.649) -> VehicleRig 'Fork' (steers around head axis)
      * Crank:   pivot (0, 0.317, -0.084)-> VehicleRig 'Crank' (left pedal @ -0.16,0,-0.15; right @ +0.16,0,+0.15!)
      * Luggage: optional rear trail bikepacking rack/pack
  - Distinct Trail MTB Silhouette & Real Mechanical Details (3 strict LODs, LOD0 <= 5,600 tris):
      * Fork: Long-travel Kashima-gold anodized 36mm stanchions + matte-black outer sliders +
        arched fork bridge + CNC tapered crown + short trail stem + wide 652mm riser MTB bars +
        lock-on waffle grips + hydraulic brake levers + left hydraulic disc caliper clamping the
        180mm rotor + aggressive stubby front trail mudguard,
      * Frame: Hydroformed sloped aluminum MTB main frame (sloping top tube, gusseted downtube,
        frame water-bottle cage) + articulated 4-bar rear suspension triangle (chainstays,
        seatstays & CNC rocker linkage) + coil-over piggyback rear shock with BremboRed spring,
        dropper seatpost + slim trail saddle + rear hydraulic disc caliper + wide-range 11-speed
        rear cassette + rear derailleur cage + tensioned chain + compact rear LED tail lamp,
      * Crank: Forged Hollowtech 150mm MTB crank arms + 1x narrow-wide CNC open-spider chainring +
        wide flat concave MTB platform pedals with chrome grip pins!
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
from build_pilot_twowheelers import _crisp_part_builder, _assign_preview_mats, build_upgraded_bike_wheel
import asset_qa
import export_fbx
import studio_qa_render

WIP_DIR = os.path.join(REPO_ROOT, "Art", "_WIP", "Vehicles", "veh_bikeMountain")
EXPORT_FBX = os.path.join(REPO_ROOT, "Art", "_Exports", "Vehicles", "Bike_Mountain.fbx")
COLLECTION_NAME = "Tur5_Bike_Mountain"


def build_tur5_mtb_fork(lod):
    """Long-travel Kashima-gold suspension fork, wide riser trail handlebars, hydraulic disc caliper & MTB mudguard."""
    c = tw.CycleSpec("Mountain", 0)
    pb = _crisp_part_builder(lod, pivot=c.front)
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)

    leg_x = 0.064
    crown = c.crown
    mid_seal = c.front.lerp(crown, 0.56)
    f_segs = 10 if pb.hi else (6 if pb.mid else 5)

    # 1. Tapered CNC Fork Crown + Steerer Tube + Short 45mm Enduro Stem
    pb.box(crown - Vector((0.0, 0.025, 0.0)), (leg_x * 2.55, 0.032, 0.056), M.SatinBlack, rot_deg=(-18, 0, 0), bevel=0.005 if pb.hi else 0.0)
    stem_top = crown + Vector((0.0, 0.142, -0.044))
    pb.cyl(crown - Vector((0.0, 0.02, 0.0)), stem_top, 0.017, M.DarkMetal, segs=f_segs)
    stem_clamp = Vector((0.0, c.grip.y - 0.015, c.grip.z + 0.038))
    pb.cyl(stem_top, stem_clamp, 0.022, M.Gunmetal, segs=8 if pb.hi else 6)
    if pb.mid:
        pb.box(stem_clamp, (0.050, 0.046, 0.046), M.SatinBlack, bevel=0.005 if pb.hi else 0.0)

    # 2. Kashima-Gold 36mm Upper Stanchions + Matte-Black Lower Sliders + Arched Fork Brace + Axle Clamps
    for s in (-1.0, 1.0):
        ax = c.front + Vector((s * leg_x, 0.0, 0.0))
        seal = mid_seal + Vector((s * leg_x, 0.0, 0.0))
        top = crown + Vector((s * leg_x, -0.020, 0.0))
        # Matte-black outer lower slider (bottom half) + dust wiper collar
        pb.cyl(ax, seal, 0.022, M.SatinBlack, r1=0.024, segs=f_segs)
        if pb.mid:
            pb.cyl(seal - Vector((0, 0.008, 0)), seal + Vector((0, 0.012, 0)), 0.026, M.Rubber, segs=8 if pb.hi else 6)
        # Signature Kashima-gold anodized suspension stanchion (upper half)
        pb.cyl(seal, top, 0.0185, M.OhlinsGold, segs=f_segs)
        if pb.hi:
            # Blue/red compression damping dial cap on top of fork crown
            pb.cyl(top, top + Vector((0.0, 0.016, -0.004)), 0.015, M.BremboRed if s > 0 else M.PlateBlue, segs=6)

    # Thru-axle skewer + arched trail fork bridge connecting left/right lower sliders
    pb.cyl(c.front - Vector((leg_x + 0.014, 0, 0)), c.front + Vector((leg_x + 0.014, 0, 0)), 0.012, M.DarkMetal, segs=6)
    if pb.mid:
        br_y = mid_seal.y + 0.012
        br_z = mid_seal.z + 0.022
        pb.tube([
            (-leg_x, br_y - 0.028, br_z - 0.012),
            (-leg_x * 0.62, br_y + 0.026, br_z + 0.014),
            ( 0.0,          br_y + 0.044, br_z + 0.020),
            ( leg_x * 0.62, br_y + 0.026, br_z + 0.014),
            ( leg_x, br_y - 0.028, br_z - 0.012),
        ], 0.013, M.SatinBlack, segs=6, smooth_path=False)

        # Left-side hydraulic 4-piston MTB front disc brake caliper (aligned with WheelBikeSpoke 160-180mm rotor!)
        pb.box(c.front + Vector((-0.044, 0.045, -0.068)), (0.030, 0.056, 0.042), M.Gunmetal, rot_deg=(-28, 0, 0), bevel=0.004 if pb.hi else 0.0)
        if pb.hi:
            pb.box(c.front + Vector((-0.056, 0.045, -0.068)), (0.010, 0.024, 0.022), M.BremboRed, rot_deg=(-28, 0, 0), bevel=0.0)

    # 3. Wide 652mm Trail Riser Handlebars, Lock-On Grips, Hydraulic Brake Levers & Trail Headlight
    bar_pts = [
        (-c.grip.x,       c.grip.y + 0.010, c.grip.z - 0.018),
        (-c.grip.x * 0.45, c.grip.y + 0.008, c.grip.z + 0.022),
        ( 0.0,            stem_clamp.y,     stem_clamp.z),
        ( c.grip.x * 0.45, c.grip.y + 0.008, c.grip.z + 0.022),
        ( c.grip.x,       c.grip.y + 0.010, c.grip.z - 0.018),
    ]
    pb.tube(bar_pts, 0.0135, M.SatinBlack, segs=8 if pb.hi else 5, smooth_path=False)
    for s in (-1.0, 1.0):
        g_out = Vector((s * (c.grip.x + 0.014), c.grip.y + 0.010, c.grip.z - 0.020))
        g_in = Vector((s * (c.grip.x - 0.115), c.grip.y + 0.009, c.grip.z + 0.002))
        pb.cyl(g_in, g_out, 0.0185, M.Rubber, segs=8 if pb.hi else 6)
        if pb.mid:
            # Anodized lock-on grip collar + 2-finger hydraulic brake lever & reservoir
            pb.cyl(g_in - Vector((s * 0.008, 0, 0)), g_in + Vector((s * 0.008, 0, 0)), 0.020, M.BremboRed, segs=6)
            pb.box(g_in + Vector((-s * 0.028, -0.014, 0.032)), (0.062, 0.018, 0.024), M.Gunmetal, rot_deg=(12, -16 * s, 0), bevel=0.003 if pb.hi else 0.0)
            pb.cyl(g_in + Vector((-s * 0.018, -0.018, 0.044)), g_out + Vector((-s * 0.055, -0.022, 0.042)), 0.0055, M.Alloy, segs=4)

    # Compact handlebar-mounted high-lumen trail LED headlight (M.Head)
    hl_pos = stem_clamp + Vector((0.0, 0.038, 0.036))
    pb.box(hl_pos, (0.054, 0.036, 0.066), M.SatinBlack, bevel=0.006 if pb.hi else 0.0)
    pb.cyl(hl_pos + Vector((0, 0, 0.028)), hl_pos + Vector((0, 0, 0.038)), 0.015, M.Head, segs=8 if pb.hi else 6)

    # 4. Short Aggressive Front Trail Fender/Mudguard Mounted Under Fork Crown
    tw._fender_arc(pb, c.front, c.radius + 0.038, c.width * 0.92, -16.0, 42.0, M.SatinBlack, steps=7 if pb.hi else 4, drop_lip=0.014)

    return pb


def build_tur5_mtb_crank(lod):
    """Forged Hollowtech 150mm MTB crankset matching BicycleController.CrankRadius=0.15m + 1x narrow-wide ring + flat spiked pedals."""
    c = tw.CycleSpec("Mountain", 0)
    pb = _crisp_part_builder(lod, pivot=c.crank)
    b = c.crank
    crank_len = 0.150  # Exact match to BicycleController.CrankRadius = 0.15f!
    ring_r = 0.076     # 1x 32T trail chainring (compact for ground clearance over rocks!)

    # Bottom bracket hollow spindle
    pb.cyl(b - Vector((0.080, 0, 0)), b + Vector((0.086, 0, 0)), 0.0165, M.DarkMetal, segs=10 if pb.hi else 6)

    # 1x Narrow-Wide Open-Spider CNC Chainring on right (+X)
    ring_x = b.x + 0.064
    if pb.mid:
        pb.lathe_x((0.0, b.y, b.z), [
            (ring_r * 0.72, ring_x - 0.0032),
            (ring_r,        ring_x - 0.0032),
            (ring_r,        ring_x + 0.0032),
            (ring_r * 0.72, ring_x + 0.0032),
        ], M.SatinBlack, segs=22 if pb.hi else 12, auto_angle=35.0)
        for j in range(4):
            a = math.pi * 0.25 + 2.0 * math.pi * j / 4.0
            pb.cyl((ring_x, b.y + math.cos(a) * 0.018, b.z + math.sin(a) * 0.018),
                   (ring_x, b.y + math.cos(a) * (ring_r * 0.78), b.z + math.sin(a) * (ring_r * 0.78)),
                   0.0085, M.Gunmetal, r1=0.0068, segs=4)
    else:
        pb.cyl((ring_x - 0.003, b.y, b.z), (ring_x + 0.003, b.y, b.z), ring_r, M.SatinBlack, segs=8)

    # Forged MTB Crank Arms & Wide Concave Flat Trail Pedals (spindle center at X = +-0.16, Z = +-0.15!)
    for s in (-1.0, 1.0):
        ax_end = b + Vector((s * 0.082, 0.0, 0.0))
        ped_in = b + Vector((s * 0.096, 0.0, s * crank_len))
        arm_mid = (ax_end + ped_in) * 0.5
        pb.box(arm_mid, (0.018, 0.032, crank_len + 0.026), M.SatinBlack, bevel=0.004 if pb.hi else 0.0)
        # Wide concave flat MTB platform pedal centered at X = s * 0.160, Z = s * 0.150!
        ped_center = b + Vector((s * 0.158, 0.0, s * crank_len))
        pb.cyl(ped_in, ped_center + Vector((s * 0.048, 0, 0)), 0.007, M.Steel, segs=6)
        if pb.mid:
            # Open-window CNC alloy MTB flat pedal frame
            pb.box(ped_center, (0.098, 0.016, 0.028), M.Gunmetal, bevel=0.003 if pb.hi else 0.0)
            for pz in (-0.042, 0.042):
                pb.box(ped_center + Vector((0, 0, pz)), (0.104, 0.015, 0.012), M.Gunmetal, bevel=0.002 if pb.hi else 0.0)
            for px_off in (-0.046, 0.046):
                pb.box(ped_center + Vector((px_off, 0, 0)), (0.012, 0.015, 0.092), M.Gunmetal, bevel=0.0)
            if pb.hi:
                # 4 metallic traction grip pins on top/bottom edges
                for px_off in (-0.036, 0.036):
                    for pz_off in (-0.040, 0.040):
                        pb.cyl(ped_center + Vector((px_off, -0.011, pz_off)),
                               ped_center + Vector((px_off,  0.011, pz_off)), 0.0026, M.Chrome, segs=4)
        else:
            pb.box(ped_center, (0.100, 0.016, 0.090), M.Gunmetal, bevel=0.0)

    return pb


def build_tur5_mtb_frame(lod):
    """Hydroformed Full-Suspension Trail MTB Frame + Coil-Over Piggyback Rear Shock + 11-Speed Drivetrain + Rear Disc."""
    c = tw.CycleSpec("Mountain", 0)
    pb = _crisp_part_builder(lod, pivot=(0.0, 0.0, 0.0))
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)
    pb.add_ao_proxy_cylinder_x(c.rear, c.radius, c.width)

    b = c.crank
    ht_top = c.crown + Vector((0.0, 0.042, -0.015))
    ht_bot = c.crown - Vector((0.0, 0.092, -0.025))
    seat_cluster = Vector((0.0, 0.725, -0.175))
    saddle = Vector((0.0, 0.925, -0.225))
    fr_segs = 10 if pb.hi else (6 if pb.mid else 5)

    # 1. Tapered Headtube, Bottom Bracket Shell & Hydroformed Sloping MTB Main Triangle (M.Paint)
    pb.cyl(ht_bot, ht_top, 0.029, M.Paint, r1=0.025, segs=fr_segs)
    pb.cyl(b - Vector((0.048, 0, 0)), b + Vector((0.048, 0, 0)), 0.028, M.Paint, segs=fr_segs)
    # Thick hydroformed downtube (angled steeply from headtube lower cup to bottom bracket)
    pb.cyl(ht_bot + Vector((0, 0.010, -0.012)), b + Vector((0, 0.012, 0.015)), 0.032, M.Paint, r1=0.030, segs=fr_segs)
    # Sloping trail MTB top tube with kinked gusset near seat tube (iconic modern MTB silhouette!)
    tt_mid = ht_top.lerp(seat_cluster, 0.62) + Vector((0.0, 0.016, 0.0))
    pb.tube([ht_top - Vector((0, 0.014, 0.008)), tt_mid, seat_cluster - Vector((0, 0.022, 0.0))], 0.022, M.Paint, segs=fr_segs, smooth_path=False)
    # Seat tube + lower gusset strut
    pb.cyl(b, seat_cluster, 0.022, M.Paint, segs=fr_segs)
    if pb.mid:
        pb.cyl(tt_mid - Vector((0, 0.012, 0.0)), seat_cluster - Vector((0, 0.095, 0.0)), 0.014, M.Paint, segs=6)

    # 2. Full-Suspension 4-Bar Rear Triangle + CNC Rocker Linkage + Piggyback Coil Rear Shock (M.BremboRed)!
    drop_x = 0.072
    rocker_piv = seat_cluster - Vector((0.0, 0.145, -0.022))
    shock_top = rocker_piv + Vector((0.0, 0.042, 0.095))
    shock_bot = b.lerp(ht_bot, 0.36) + Vector((0.0, 0.045, -0.010))

    for s in (-1.0, 1.0):
        rear_ax = c.rear + Vector((s * drop_x, 0.0, 0.0))
        bb_piv = b + Vector((s * 0.042, 0.028, -0.012))
        rk_end = rocker_piv + Vector((s * 0.042, 0.020, -0.068))
        # Beefy hydroformed chainstays & seatstays
        pb.cyl(bb_piv, rear_ax, 0.016, M.Paint, r1=0.012, segs=6 if pb.hi else 5)
        pb.cyl(rk_end, rear_ax + Vector((0, 0.016, 0.010)), 0.0135, M.Paint, r1=0.0105, segs=6 if pb.hi else 5)
        # Rear CNC dropout plate
        pb.box(rear_ax, (0.014, 0.046, 0.056), M.Gunmetal, bevel=0.003 if pb.hi else 0.0)
        # CNC Gunmetal Rocker Link arms bridging seatstay -> seat tube -> rear shock!
        if pb.mid:
            pb.box((rk_end + shock_top + Vector((s * 0.032, 0, 0))) * 0.5, (0.012, 0.034, 0.175), M.Gunmetal, rot_deg=(12, 0, 0), bevel=0.003 if pb.hi else 0.0)
            pb.cyl(rocker_piv + Vector((s * 0.048, 0, 0)), rocker_piv + Vector((-s * 0.048, 0, 0)), 0.014, M.SatinBlack, segs=6)

    # Real Rear Coil-Over Suspension Shock (dark damper body + gold shaft + coiled BremboRed spring!)
    pb.cyl(shock_bot, shock_top, 0.015, M.SatinBlack, segs=8 if pb.hi else 6)
    if pb.mid:
        pb.cyl(shock_bot.lerp(shock_top, 0.55), shock_top, 0.010, M.OhlinsGold, segs=6)
        pb.cyl(shock_bot.lerp(shock_top, 0.14), shock_bot.lerp(shock_top, 0.68), 0.028, M.BremboRed, segs=10 if pb.hi else 6)
        if pb.hi:
            # Piggyback compression reservoir canister parallel to main shock
            res_off = Vector((0.0, 0.036, 0.015))
            pb.cyl(shock_bot.lerp(shock_top, 0.06) + res_off, shock_bot.lerp(shock_top, 0.44) + res_off, 0.014, M.Gunmetal, segs=8)
            # Frame water-bottle cage & hydration bottle on downtube
            bot_p0 = b.lerp(ht_bot, 0.42) + Vector((0.0, 0.058, -0.020))
            bot_p1 = b.lerp(ht_bot, 0.72) + Vector((0.0, 0.058, -0.020))
            pb.cyl(bot_p0, bot_p1, 0.034, M.SatinBlack, segs=8)
            pb.cyl(bot_p1, bot_p1 + (bot_p1 - bot_p0).normalized() * 0.024, 0.024, M.Alloy, segs=8)

    # 3. Dropper Seatpost + Slim Aggressive Trail MTB Saddle + Under-Saddle LED Tail Lamp
    pb.cyl(seat_cluster, seat_cluster + Vector((0, 0.018, 0)), 0.026, M.BremboRed, segs=8 if pb.hi else 6)
    pb.cyl(seat_cluster, saddle - Vector((0, 0.020, 0)), 0.015, M.SatinBlack, segs=8 if pb.hi else 6)
    if pb.mid:
        # Slim ergonomic sculpted trail saddle
        pb.box(saddle + Vector((0, 0.0, -0.025)), (0.142, 0.034, 0.145), M.LeatherBlack, bevel=0.010 if pb.hi else 0.0)
        pb.box(saddle + Vector((0, 0.002, 0.075)), (0.064, 0.028, 0.115), M.LeatherBlack, bevel=0.008 if pb.hi else 0.0)
        for s in (-1.0, 1.0):
            pb.cyl(saddle + Vector((s * 0.024, -0.024, -0.075)), saddle + Vector((s * 0.016, -0.018, 0.065)), 0.004, M.Chrome, segs=4)
    else:
        pb.box(saddle, (0.13, 0.036, 0.25), M.LeatherBlack, bevel=0.0)
    # Compact red LED tail lamp under saddle rails (visible at night!)
    pb.box(saddle + Vector((0.0, -0.038, -0.105)), (0.044, 0.024, 0.024), M.Tail, bevel=0.003 if pb.hi else 0.0)

    # 4. Rear Hydraulic Disc Caliper + Wide-Range 11-Speed Cassette + Rear Derailleur + Tensioned Chain + Kickstand
    if pb.mid:
        # Rear hydraulic caliper aligned with left (-X) WheelBikeSpoke disc rotor
        pb.box(c.rear + Vector((-0.044, 0.052, 0.048)), (0.028, 0.054, 0.040), M.Gunmetal, rot_deg=(28, 0, 0), bevel=0.004 if pb.hi else 0.0)
        # Wide-range 11-speed eagle climbing cassette on right (+X)
        cas_x = 0.052
        cas_r = 0.076
        pb.cyl((cas_x - 0.016, c.rear.y, c.rear.z), (cas_x + 0.004, c.rear.y, c.rear.z), cas_r, M.DarkMetal, r1=0.026, segs=14 if pb.hi else 8)
        if pb.hi:
            pb.cyl((cas_x - 0.018, c.rear.y, c.rear.z), (cas_x - 0.013, c.rear.y, c.rear.z), cas_r * 1.03, M.SatinBlack, segs=14)
        # Shadow rear derailleur cage + pulley wheels
        jock = Vector((cas_x + 0.008, c.rear.y - cas_r - 0.042, c.rear.z + 0.015))
        pb.box((Vector((cas_x + 0.008, c.rear.y, c.rear.z)) + jock) * 0.5, (0.016, 0.095, 0.028), M.SatinBlack, rot_deg=(18, 0, 0), bevel=0.0)
        pb.cyl(jock - Vector((0.006, 0, 0)), jock + Vector((0.006, 0, 0)), 0.018, M.Gunmetal, segs=6)

        ring_r = 0.076
        fr_top = Vector((0.062, b.y + ring_r * 0.94, b.z))
        rr_top = Vector((cas_x, c.rear.y + cas_r * 0.86, c.rear.z))
        fr_bot = Vector((0.062, b.y - ring_r * 0.94, b.z))
        rr_bot = Vector((cas_x, c.rear.y - cas_r - 0.042, c.rear.z))
        pb.tube([fr_top, rr_top], 0.0048, M.Steel, segs=4, smooth_path=False)
        pb.tube([fr_bot, rr_bot, Vector((cas_x, c.rear.y - cas_r * 0.84, c.rear.z - 0.015))], 0.0048, M.Steel, segs=4, smooth_path=False)

    # Short rear trail fender clip behind seatstays (kept on LOD2 to preserve AABB silhouette!)
    tw._fender_arc(pb, c.rear, c.radius + 0.036, c.width * 0.88, -28.0, 26.0, M.SatinBlack, steps=6 if pb.hi else (4 if pb.mid else 3), drop_lip=0.014)

    return pb


def main():
    os.makedirs(WIP_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(EXPORT_FBX), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    col = bpy.data.collections.new(COLLECTION_NAME)
    bpy.context.scene.collection.children.link(col)

    c = tw.CycleSpec("Mountain", 0)
    groups = {
        "Frame":   [build_tur5_mtb_frame(l) for l in range(3)],
        "Fork":    [build_tur5_mtb_fork(l) for l in range(3)],
        "Crank":   [build_tur5_mtb_crank(l) for l in range(3)],
        "Luggage": [tw.build_cycle_luggage("Mountain", l) for l in range(3)],
    }
    group_summary = bake_fleet_groups_to_collection(groups, col, ao_dist=0.95, ground_ao=True)

    blend_path = os.path.join(WIP_DIR, "veh_bikeMountain.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    # Temporary studio preview assembly with knobby MTB wheels at exact runtime pivots!
    prev_col = bpy.data.collections.new("_StudioPreview")
    bpy.context.scene.collection.children.link(prev_col)
    w_col = bpy.data.collections.new("_PrevWheelTmp")
    bpy.context.scene.collection.children.link(w_col)
    w_pb = build_upgraded_bike_wheel(0, aero=False, knobby=True)
    bake_fleet_groups_to_collection({"PrevWheel": [w_pb]}, w_col, ao_dist=0.45, ground_ao=False)

    paint_rgb = (0.14, 0.34, 0.24)  # Alpine pine metallic MTB frame preview
    assigned_main, tmp_mats_main = _assign_preview_mats(col, paint_rgb)
    assigned_w, tmp_mats_w = _assign_preview_mats(w_col, paint_rgb)

    def u2b(v):
        return Vector((v.x, -v.z, v.y))

    for ob in col.all_objects:
        if ob.type != "MESH" or "_L0_" not in ob.name or ob.name.startswith("Luggage_"):
            continue
        dup = ob.copy()
        if ob.name.startswith("Fork_"):
            dup.location = u2b(c.front)
        elif ob.name.startswith("Crank_"):
            dup.location = u2b(c.crank)
        prev_col.objects.link(dup)

    for ax in (c.front, c.rear):
        for ob in w_col.all_objects:
            if ob.type != "MESH":
                continue
            dup = ob.copy()
            dup.location = u2b(ax)
            prev_col.objects.link(dup)

    col.hide_render = True
    w_col.hide_render = True
    try:
        render_info = studio_qa_render.render_qa_sheets(
            out_dir=WIP_DIR,
            front_axis="-Y",
            target_collection="_StudioPreview",
            gameplay_distance_m=3.6,
        )
    finally:
        col.hide_render = False
        for tmp_c in (prev_col, w_col):
            for ob in list(tmp_c.objects):
                me = ob.data if tmp_c == w_col else None
                bpy.data.objects.remove(ob, do_unlink=True)
                if me and me.users == 0:
                    bpy.data.meshes.remove(me)
            bpy.data.collections.remove(tmp_c)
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
        raise RuntimeError(f"Bike_Mountain Blender QA FAILED: {qa_rep['errors']}")

    exp_info = export_fbx.export_asset_fbx(
        out_fbx_path=EXPORT_FBX,
        preset_name="fleet",
        target_collection=COLLECTION_NAME,
    )

    manifest = {
        "asset_id": "veh_bikeMountain",
        "target_unity_name": "Bike_Mountain",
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

    print("[TUR5 MTB COMPLETE] Bike_Mountain:", json.dumps({
        "status": qa_rep["status"],
        "lods": qa_rep["metrics"]["lod_triangles"],
        "dims": qa_rep["metrics"]["dimensions_m"],
        "warnings": qa_rep["warnings"],
    }, indent=2))


if __name__ == "__main__":
    main()
