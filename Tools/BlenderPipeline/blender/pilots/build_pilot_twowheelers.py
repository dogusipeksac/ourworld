"""Round 2 Two-Wheeler Visual Overhaul: Moto_Sport, Bike_City & Upgraded Wheels_Fleet (Disc-Brake Rotors).

Applies the 6-Pillar GRIDROAM Gameplay-Camera Art Direction Standard to:
  1. Moto_Sport.fbx   (Frame, Fork @ c.front, Luggage)         — 3 LODs, target LOD0 <= 6,800 tris
  2. Bike_City.fbx    (Frame, Fork @ c.front, Crank @ c.crank, Luggage) — 3 LODs, target LOD0 <= 5,800 tris
  3. Wheels_Fleet.fbx (all 16 FleetKit wheel & caliper groups) — upgrades WheelMotoCast (floating twin
     rotors + gold bobbins on LOD0 & LOD1) and WheelBikeSpoke (160mm 6-bolt open-spider disc rotor on
     LOD0 & LOD1 so Bike_City's calipers clamp real steel discs instead of empty air!).

Preserves 100% of FleetKit pivot coordinates, radius contracts (MOTO_R_REF=0.324, BIKE_R_REF=0.344,
CAR_R_REF=0.34), group prefixes, vertex-color/UV0/UV1 shader encoding, and FleetTests.cs assertions.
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

import fk
from fk import M, PartBuilder, lerp
import twowheelers as tw
import wheels as wh
from build_pilot_coach_classic import bake_fleet_groups_to_collection
import asset_qa
import export_fbx
import studio_qa_render


def _crisp_part_builder(lod, pivot=(0.0, 0.0, 0.0)):
    """PartBuilder using 1-segment chamfers (WORLD_ART_BIBLE Section 5) so triangles stay on silhouette."""
    pb = PartBuilder(lod, pivot=pivot)
    orig = pb.add_bmesh

    def _wrapped(bm, mat, smooth=True, auto_angle=42.0, bevel=0.0, bevel_segs=1,
                 subsurf=0, weighted_normals=False, mirror_x=False, recalc_normals=True):
        segs = 1 if bevel > 0.0 else bevel_segs
        if lod >= 1 and bevel < 0.012:
            bevel = 0.0
        return orig(bm, mat, smooth=smooth, auto_angle=auto_angle, bevel=bevel,
                    bevel_segs=segs, subsurf=subsurf, weighted_normals=weighted_normals,
                    mirror_x=mirror_x, recalc_normals=recalc_normals)

    pb.add_bmesh = _wrapped
    return pb


def _assign_preview_mats(col, paint_rgb):
    """Non-exported Blender preview PBR materials for studio_qa_render (stripped before FBX export)."""
    assigned = []

    def make_vc_mat(name, base_tint=(1.0, 1.0, 1.0), metallic=0.82, roughness=0.14):
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        vc = nt.nodes.new("ShaderNodeVertexColor")
        vc.layer_name = "Col"
        tint_mul = nt.nodes.new("ShaderNodeMix")
        tint_mul.data_type = "RGBA"
        tint_mul.blend_type = "MULTIPLY"
        tint_mul.inputs[0].default_value = 1.0
        t_in = [i for i in tint_mul.inputs if i.type == "RGBA"]
        t_out = next(o for o in tint_mul.outputs if o.type == "RGBA")
        t_in[1].default_value = (*base_tint, 1.0)
        ao_mul = nt.nodes.new("ShaderNodeMix")
        ao_mul.data_type = "RGBA"
        ao_mul.blend_type = "MULTIPLY"
        ao_mul.inputs[0].default_value = 1.0
        a_in = [i for i in ao_mul.inputs if i.type == "RGBA"]
        a_out = next(o for o in ao_mul.outputs if o.type == "RGBA")
        nt.links.new(vc.outputs["Color"], t_in[0])
        nt.links.new(t_out, a_in[0])
        nt.links.new(vc.outputs["Alpha"], a_in[1])
        nt.links.new(a_out, bsdf.inputs["Base Color"])
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if "Coat Weight" in bsdf.inputs and roughness < 0.22:
            bsdf.inputs["Coat Weight"].default_value = 0.80
        return mat

    mats = {
        "Paint": make_vc_mat("_Prev_Paint", base_tint=paint_rgb, metallic=0.78, roughness=0.14),
        "Glass": make_vc_mat("_Prev_Glass", base_tint=(0.07, 0.10, 0.14), metallic=0.12, roughness=0.06),
        "Head": make_vc_mat("_Prev_Head", base_tint=(0.96, 0.98, 1.00), metallic=0.22, roughness=0.08),
        "Tail": make_vc_mat("_Prev_Tail", base_tint=(0.78, 0.05, 0.05), metallic=0.18, roughness=0.12),
        "Reverse": make_vc_mat("_Prev_Rev", base_tint=(0.92, 0.94, 0.96), metallic=0.20, roughness=0.12),
        "Trim": make_vc_mat("_Prev_Trim", base_tint=(1.0, 1.0, 1.0), metallic=0.55, roughness=0.32),
    }
    for ob in col.all_objects:
        if ob.type == "MESH":
            fin = ob.name.split("_")[-1]
            if fin in mats:
                ob.data.materials.append(mats[fin])
                assigned.append(ob)
    return assigned, list(mats.values())


# ==============================================================================
# 1. UPGRADED WHEEL_MOTO_CAST & WHEEL_BIKE_SPOKE (for Wheels_Fleet.fbx)
# ==============================================================================

def build_upgraded_moto_wheel(lod, spoked=False, knobby=False):
    """High-lean sport motorcycle wheel with 5-Y-spoke forged rim & twin floating brake rotors on LOD0 & LOD1."""
    pb = _crisp_part_builder(lod)
    r = wh.MOTO_R_REF
    hw = wh.MOTO_W_REF * 0.5
    r_rim = r - 0.082
    segs = 36 if pb.hi else (22 if pb.mid else 14)

    # Rounded high-lean supersport tire profile (supports 30+ deg cornering lean without flat-block shoulder!)
    tire_pts = []
    k = 12 if pb.hi else 8
    for j in range(k + 1):
        a = -math.pi * 0.5 + math.pi * (j / float(k))
        # Slightly pointed sport crown for crisp lean silhouette
        y_r = r_rim + (r - r_rim) * (0.14 + 0.86 * (math.cos(a) ** 0.86))
        x_w = math.sin(a) * hw
        tire_pts.append((y_r, x_w))
    tire_pts.append((r_rim - 0.008, hw * 0.72))
    tire_pts.append((r_rim - 0.008, -hw * 0.72))
    pb.lathe_x((0, 0, 0), tire_pts, M.Rubber, segs=segs, auto_angle=62.0)

    if knobby and pb.hi:
        for i in range(24):
            a = 2.0 * math.pi * i / 24.0
            pb.box((0.0, math.cos(a) * (r - 0.0035), math.sin(a) * (r - 0.0035)),
                   (hw * 1.16, 0.008, 0.024), M.TireGroove, rot_deg=(math.degrees(a), 0, 0), bevel=0.0)

    # Drop-center alloy rim hoop + machined lip highlight
    hoop = [
        (r_rim + 0.007, -hw * 0.64),
        (r_rim - 0.011, -hw * 0.44),
        (r_rim - 0.017, 0.0),
        (r_rim - 0.011, hw * 0.44),
        (r_rim + 0.007, hw * 0.64),
        (r_rim - 0.007, hw * 0.64),
        (r_rim - 0.023, 0.0),
        (r_rim - 0.007, -hw * 0.64),
    ]
    pb.lathe_x((0, 0, 0), hoop, M.Rim, segs=segs, auto_angle=38.0)
    pb.cyl((-hw * 0.74, 0, 0), (hw * 0.74, 0, 0), 0.045, M.Gunmetal, segs=14 if pb.hi else 8)

    if lod == 2:
        # Keep simplified twin rotor silhouette ring on LOD2 so wheel density doesn't pop!
        for side in (-1.0, 1.0):
            dx = side * hw * 0.66
            pb.lathe_x((0, 0, 0), [(0.095, dx - 0.003), (0.150, dx - 0.003), (0.150, dx + 0.003), (0.095, dx + 0.003)],
                       M.Steel, segs=12)
        return pb

    if spoked:
        sp_n = 20 if pb.hi else 10
        for i in range(sp_n):
            a = 2.0 * math.pi * i / sp_n
            sx = 0.036 * (1 if i % 2 == 0 else -1)
            twist = 0.16 * (1 if i % 4 < 2 else -1)
            pb.cyl((sx, math.cos(a) * 0.038, math.sin(a) * 0.038),
                   (0.0, math.cos(a + twist) * (r_rim - 0.014), math.sin(a + twist) * (r_rim - 0.014)),
                   0.0028, M.Chrome, segs=4)
    else:
        # Forged 5-Y-Spoke Superbike Rim (sculpted tapered stem + split Y-arms into rim lip)
        for i in range(5):
            a = 2.0 * math.pi * i / 5.0
            p0 = (0.0, math.cos(a) * 0.042, math.sin(a) * 0.042)
            pm = (0.0, math.cos(a) * (r_rim * 0.46), math.sin(a) * (r_rim * 0.46))
            pb.cyl(p0, pm, 0.0145, M.Rim, r1=0.0115, segs=6 if pb.hi else 5)
            for branch in (-0.18, 0.18):
                p1 = (0.0, math.cos(a + branch) * (r_rim - 0.013), math.sin(a + branch) * (r_rim - 0.013))
                pb.cyl(pm, p1, 0.010, M.Rim, r1=0.0085, segs=6 if pb.hi else 5)

    # Twin Floating Stainless Brake Rotors + Gold Anodized Carrier Bobbins + Spider Arms (BOTH LOD0 & LOD1!)
    rotor_segs = 28 if pb.hi else 16
    bob_n = 8 if pb.hi else 5
    for side in (-1.0, 1.0):
        dx = side * hw * 0.68
        r_disc = 0.154
        # Brushed steel outer braking track
        pb.lathe_x((0, 0, 0), [
            (r_disc * 0.63, dx - 0.0032),
            (r_disc, dx - 0.0032),
            (r_disc, dx + 0.0032),
            (r_disc * 0.63, dx + 0.0032),
        ], M.Steel, segs=rotor_segs, auto_angle=35.0)
        # Inner dark anodized carrier ring
        pb.lathe_x((0, 0, 0), [
            (r_disc * 0.52, dx - 0.0025),
            (r_disc * 0.63, dx - 0.0025),
            (r_disc * 0.63, dx + 0.0025),
            (r_disc * 0.52, dx + 0.0025),
        ], M.DarkMetal, segs=rotor_segs, auto_angle=35.0)
        # Floating gold carrier bobbins + angled spider legs
        for b in range(bob_n):
            ba = 2.0 * math.pi * b / float(bob_n)
            pb.cyl((dx - 0.0048, math.cos(ba) * (r_disc * 0.625), math.sin(ba) * (r_disc * 0.625)),
                   (dx + 0.0048, math.cos(ba) * (r_disc * 0.625), math.sin(ba) * (r_disc * 0.625)),
                   0.0082, M.OhlinsGold, segs=6)
            pb.cyl((side * 0.022, math.cos(ba - 0.22) * 0.042, math.sin(ba - 0.22) * 0.042),
                   (dx, math.cos(ba) * (r_disc * 0.56), math.sin(ba) * (r_disc * 0.56)),
                   0.0058, M.DarkMetal, segs=4)
    return pb


def build_upgraded_bike_wheel(lod, aero=False, knobby=False):
    """Urban/commuter bicycle wheel with 24 tensioned spokes & 160mm 6-bolt open-spider disc rotor on LOD0 & LOD1!"""
    pb = _crisp_part_builder(lod)
    r = wh.BIKE_R_REF
    hw = wh.BIKE_W_REF * 0.5
    r_rim = r - wh.BIKE_W_REF * 0.82
    segs = 36 if pb.hi else (22 if pb.mid else 14)

    # Smooth urban commuter tire torus
    tire_pts = []
    k = 10 if pb.hi else 7
    r_tube = (r - r_rim) * 0.52
    r_mid = r - r_tube
    for j in range(k + 1):
        a = 2.0 * math.pi * j / k
        tire_pts.append((r_mid + math.cos(a) * r_tube, math.sin(a) * hw))
    pb.lathe_x((0, 0, 0), tire_pts, M.Rubber, segs=segs, auto_angle=60.0)

    if knobby and pb.hi:
        for i in range(24):
            a = 2.0 * math.pi * i / 24.0
            s = 1.0 if i % 2 == 0 else -1.0
            pb.box((s * hw * 0.38, math.cos(a) * (r - 0.002), math.sin(a) * (r - 0.002)),
                   (hw * 0.72, 0.005, 0.014), M.TireGroove, rot_deg=(math.degrees(a), 0, 0), bevel=0.0)

    # Double-wall machined aluminum rim (or deep aero carbon rim)
    rim_depth = 0.036 if aero else 0.018
    rim_prof = [
        (r_rim + 0.003, -hw * 0.78),
        (r_rim - rim_depth * 0.4, -hw * 0.62),
        (r_rim - rim_depth, 0.0),
        (r_rim - rim_depth * 0.4, hw * 0.62),
        (r_rim + 0.003, hw * 0.78),
        (r_rim + 0.003, -hw * 0.78),
    ]
    pb.lathe_x((0, 0, 0), rim_prof, M.Carbon if aero else M.Rim, segs=segs, auto_angle=38.0)

    # Machined aluminum hub barrel + high-flange spoke collars
    pb.cyl((-0.038, 0, 0), (0.038, 0, 0), 0.016, M.Alloy, segs=12 if pb.hi else 8)
    for s in (-1.0, 1.0):
        pb.cyl((s * 0.027, 0, 0), (s * 0.033, 0, 0), 0.026, M.Alloy, segs=12 if pb.hi else 8)

    if lod < 2:
        # 24 crossed stainless spokes (LOD0) / 12 (LOD1)
        sp_n = (20 if aero else 24) if pb.hi else 12
        for i in range(sp_n):
            a = 2.0 * math.pi * i / sp_n
            sx = 0.030 * (1 if i % 2 == 0 else -1)
            cross = 0.21 * (1 if (i // 2) % 2 == 0 else -1)
            pb.cyl((sx, math.cos(a) * 0.024, math.sin(a) * 0.024),
                   (0.0, math.cos(a + cross) * (r_rim - rim_depth + 0.003), math.sin(a + cross) * (r_rim - rim_depth + 0.003)),
                   0.0018 if pb.hi else 0.0024, M.Chrome, segs=4)

        # 160mm 6-Bolt Open-Spider Stainless Disc Brake Rotor on Left (-X) Hub Flange (NOW ENABLED FOR CITY BIKE TOO!)
        dx = -0.0365
        pb.lathe_x((0, 0, 0), [
            (0.060, dx - 0.0018),
            (0.080, dx - 0.0018),
            (0.080, dx + 0.0018),
            (0.060, dx + 0.0018),
        ], M.Steel, segs=24 if pb.hi else 14, auto_angle=35.0)
        # 6 swept carrier arms + 6 rotor mount bolts
        for i in range(6):
            a = 2.0 * math.pi * i / 6.0
            pb.cyl((-0.0335, math.cos(a) * 0.021, math.sin(a) * 0.021),
                   (dx, math.cos(a + 0.28) * 0.062, math.sin(a + 0.28) * 0.062),
                   0.0032, M.DarkMetal, segs=4)
            if pb.hi:
                pb.cyl((dx - 0.0028, math.cos(a) * 0.022, math.sin(a) * 0.022),
                       (dx + 0.0015, math.cos(a) * 0.022, math.sin(a) * 0.022),
                       0.0035, M.Chrome, segs=5)
    else:
        # Simplified disc ring on LOD2 so silhouette holds cleanly
        pb.lathe_x((0, 0, 0), [(0.056, -0.038), (0.080, -0.038), (0.080, -0.034), (0.056, -0.034)], M.Steel, segs=10)

    return pb


# ==============================================================================
# 2. HERO SUPERSPORT MOTORCYCLE: Moto_Sport.fbx
# ==============================================================================

def build_pilot_moto_sport_fork(lod):
    c = tw.CycleSpec("Sport", 0)
    pb = _crisp_part_builder(lod, pivot=c.front)
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)

    leg_x = 0.104
    upper_y = c.crown
    lower_clamp = c.crown - Vector((0.0, 0.135, -0.042))

    # CNC Upper & Lower Triple Clamps + Steering Stem + Fork Preload Adjusters
    pb.box(upper_y, (leg_x * 2.35, 0.025, 0.086), M.Alloy, rot_deg=(-18, 0, 0), bevel=0.005 if pb.hi else 0.0)
    pb.box(lower_clamp, (leg_x * 2.40, 0.034, 0.092), M.Gunmetal, rot_deg=(-18, 0, 0), bevel=0.005 if pb.hi else 0.0)
    pb.cyl(lower_clamp - Vector((0, 0.02, 0)), upper_y + Vector((0, 0.028, 0)), 0.021, M.Steel, segs=8)

    # Upside-Down (USD) Öhlins Gold Stanchions + Anodized SatinBlack Outer Tubes + CNC Axle Feet
    f_segs = 12 if pb.hi else (7 if pb.mid else 5)
    for s in (-1.0, 1.0):
        ax_p = c.front + Vector((s * leg_x, 0.0, 0.0))
        top_p = upper_y + Vector((s * leg_x, 0.016, 0.0))
        split_p = ax_p.lerp(top_p, 0.44)
        pb.cyl(ax_p, split_p, 0.0225, M.OhlinsGold, segs=f_segs)
        pb.cyl(split_p - Vector((0, 0.01, 0)), top_p, 0.0315, M.SatinBlack, segs=f_segs)
        pb.box(ax_p + Vector((0, 0.01, -0.012)), (0.046, 0.070, 0.066), M.Gunmetal, bevel=0.005 if pb.hi else 0.0)
        if pb.hi:
            # Gold anodized fork preload top cap
            pb.cyl(top_p, top_p + Vector((0, 0.014, -0.004)), 0.021, M.OhlinsGold, segs=8)

    # Front Axle + Dual Radial 4-Piston Brembo Red Brake Calipers (aligned directly over twin 154mm rotors!)
    pb.cyl(c.front - Vector((leg_x + 0.016, 0, 0)), c.front + Vector((leg_x + 0.016, 0, 0)), 0.015, M.Alloy, segs=8 if pb.mid else 5)
    if pb.mid:
        for cs in (-1.0, 1.0):
            # Radial mount caliper bracket + sculpted red 4-piston body straddling rotor at x = +-0.050
            cal_p = c.front + Vector((cs * 0.062, 0.068, -0.106))
            pb.box(cal_p, (0.044, 0.108, 0.062), M.BremboRed, rot_deg=(-32, 0, 0), bevel=0.007 if pb.hi else 0.0)
            if pb.hi:
                # Radial mount bridge
                pb.box(cal_p + Vector((cs * 0.018, 0.006, 0.008)), (0.016, 0.068, 0.032), M.Alloy, rot_deg=(-32, 0, 0), bevel=0.003)

    # Sculpted Carbon Tire-Hugger Front Mudguard Fender with Side Fork Wings
    tw._fender_arc(pb, c.front, c.radius + 0.025, c.width * 0.58, -44.0, 34.0, M.Carbon, steps=10 if pb.hi else (6 if pb.mid else 4), drop_lip=0.028)

    # Racing Clip-On Handlebars, Rubber Grips, Master Cylinder, Levers & Bar-End Weights
    for s in (-1.0, 1.0):
        g = Vector((s * c.grip.x, c.grip.y, c.grip.z))
        clamp_p = upper_y + Vector((s * leg_x, -0.020, 0.008))
        pb.cyl(clamp_p, g, 0.013, M.DarkMetal, segs=6 if pb.mid else 4)
        g_in = g - Vector((s * 0.058, -0.008, -0.012))
        g_out = g + Vector((s * 0.058, -0.008, -0.012))
        pb.cyl(g_in, g_out, 0.019, M.Rubber, segs=8 if pb.hi else 5)
        if pb.mid:
            pb.cyl(g_out, g_out + Vector((s * 0.018, 0, 0)), 0.017, M.Alloy, segs=6)
            lev_base = g_in + Vector((0, 0.005, 0.018))
            pb.box(lev_base, (0.032, 0.028, 0.032), M.SatinBlack, bevel=0.003 if pb.hi else 0.0)
            pb.tube([lev_base + Vector((0, 0, 0.015)), g + Vector((-s * 0.01, -0.012, 0.048)), g_out + Vector((0, -0.018, 0.036))],
                    0.0052, M.Alloy, segs=5, smooth_path=False)
            if pb.hi and s > 0:
                # Front brake fluid reservoir cup
                pb.cyl(lev_base + Vector((-0.025, 0.022, 0.012)), lev_base + Vector((-0.025, 0.052, 0.012)), 0.014, M.PlateWhite, segs=8)
                pb.cyl(lev_base + Vector((-0.025, 0.050, 0.012)), lev_base + Vector((-0.025, 0.058, 0.012)), 0.015, M.SatinBlack, segs=8)

    return pb


def build_pilot_moto_sport_frame(lod):
    c = tw.CycleSpec("Sport", 0)
    pb = _crisp_part_builder(lod, pivot=(0.0, 0.0, 0.0))
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)
    pb.add_ao_proxy_cylinder_x(c.rear, c.radius, c.width * 1.29)

    piv_z = -0.15
    piv_y = 0.42
    sw_w = 0.128
    head_top = c.crown - Vector((0.0, 0.015, 0.0))
    head_bot = c.crown - Vector((0.0, 0.145, -0.04))
    pb.cyl(head_bot, head_top, 0.034, M.DarkMetal, segs=8)

    # 1. Twin-Spar Brushed Alloy Perimeter Frame + Gullwing Swingarm + Rearsets
    for s in (-1.0, 1.0):
        pb.tube([
            c.crown - Vector((-s * 0.04, 0.075, 0.0)),
            Vector((s * 0.140, 0.69, 0.10)),
            Vector((s * sw_w, piv_y, piv_z)),
        ], 0.028, M.Alloy, segs=7 if pb.hi else 5, smooth_path=True)

        # Sculpted aluminum gullwing rear swingarm + chain adjuster blocks
        ax_r = c.rear + Vector((s * sw_w, 0.0, 0.0))
        piv_p = Vector((s * sw_w, piv_y, piv_z))
        mid_sw = ax_r.lerp(piv_p, 0.52) + Vector((0.0, 0.028, 0.0))
        pb.box(mid_sw, (0.038, 0.078, (piv_p - ax_r).length + 0.04), M.Gunmetal,
               rot_deg=(-math.degrees(math.atan2(piv_p.y - ax_r.y, piv_p.z - ax_r.z)), 0, 0),
               bevel=0.007 if pb.hi else 0.0)
        if pb.mid:
            # Machined billet rearset heel plate + rider footpeg
            pb.box((s * 0.145, 0.41, -0.20), (0.014, 0.075, 0.115), M.Alloy, rot_deg=(12, 0, 0), bevel=0.002 if pb.hi else 0.0)
            pb.cyl((s * 0.14, 0.39, -0.22), (s * 0.255, 0.39, -0.22), 0.0125, M.Alloy, segs=6)

    # Rear Axle + Gold Öhlins Monoshock + Left-Side Sprocket & Drive Chain + Right Rear Disc Caliper + Carbon Hugger
    pb.cyl(c.rear - Vector((sw_w + 0.02, 0, 0)), c.rear + Vector((sw_w + 0.02, 0, 0)), 0.015, M.Alloy, segs=8)
    if pb.mid:
        sh_bot = Vector((0.0, 0.38, -0.34))
        sh_top = Vector((0.0, 0.66, -0.20))
        pb.cyl(sh_bot, sh_top, 0.020, M.Alloy, segs=7)
        if pb.hi:
            for k in range(5):
                u = 0.16 + 0.13 * k
                pb.cyl(sh_bot.lerp(sh_top, u), sh_bot.lerp(sh_top, u + 0.065), 0.036, M.OhlinsGold, segs=8)
        # Rear sprocket (open hub + outer ring) + 520 drive chain
        sp_x = -0.102
        pb.lathe_x((0.0, c.rear.y, c.rear.z), [
            (0.072, sp_x - 0.004), (0.114, sp_x - 0.004), (0.114, sp_x + 0.004), (0.072, sp_x + 0.004)
        ], M.Alloy, segs=18 if pb.hi else 10)
        fr_sp = Vector((sp_x, piv_y, piv_z + 0.04))
        rr_sp = Vector((sp_x, c.rear.y, c.rear.z))
        pb.box((fr_sp + rr_sp) * 0.5 + Vector((0, 0.088, 0)), (0.016, 0.016, (fr_sp - rr_sp).length), M.DarkMetal, rot_deg=(7, 0, 0), bevel=0.0)
        pb.box((fr_sp + rr_sp) * 0.5 - Vector((0, 0.084, 0)), (0.016, 0.016, (fr_sp - rr_sp).length), M.DarkMetal, rot_deg=(-5, 0, 0), bevel=0.0)
        # Right rear Brembo brake caliper gripping rear rotor
        pb.box(c.rear + Vector((0.066, 0.068, 0.088)), (0.038, 0.074, 0.054), M.BremboRed, rot_deg=(28, 0, 0), bevel=0.005 if pb.hi else 0.0)
        tw._fender_arc(pb, c.rear, c.radius + 0.025, c.width * 0.72, 18.0, 74.0, M.Carbon, steps=7, drop_lip=0.018)

    # 2. Compact Mechanical Engine Core + Curved Radiator + 4-into-1 Titanium Headers + Carbon Hex Exhaust
    pb.box((0.0, 0.43, 0.05), (0.24, 0.27, 0.34), M.Gunmetal, bevel=0.018 if pb.hi else 0.0)
    pb.box((0.0, 0.58, 0.15), (0.22, 0.22, 0.20), M.DarkMetal, rot_deg=(20, 0, 0), bevel=0.012 if pb.hi else 0.0)
    if pb.mid:
        for s in (-1.0, 1.0):
            pb.cyl((s * 0.11, 0.40, 0.01), (s * 0.148, 0.40, 0.01), 0.092, M.Titanium, segs=12 if pb.hi else 8)
        pb.box((0.0, 0.55, 0.38), (0.33, 0.24, 0.040), M.DarkMetal, rot_deg=(18, 0, 0), bevel=0.004 if pb.hi else 0.0)
        # 4-into-1 Titanium Headers (4 on LOD0, 2 on LOD1) + Upswept Hexagonal Carbon Silencer
        hdr_n = 4 if pb.hi else 2
        for hi in range(hdr_n):
            hx = lerp(-0.105, 0.105, hi / max(1.0, float(hdr_n - 1)))
            pb.tube([(hx, 0.57, 0.24), (hx * 0.92, 0.41, 0.34), (hx * 0.45 + 0.04, 0.23, 0.18), (0.08, 0.22, -0.18)],
                    0.017, M.Titanium, segs=6 if pb.hi else 5, smooth_path=False)
        muf_a = Vector((0.15, 0.26, -0.22))
        muf_b = Vector((0.205, 0.48, -0.68))
        pb.tube([(0.08, 0.22, -0.18), muf_a, muf_a.lerp(muf_b, 0.32)], 0.026, M.Titanium, segs=6, smooth_path=False)
        pb.cyl(muf_a.lerp(muf_b, 0.30), muf_b, 0.044, M.Carbon, r1=0.056, segs=6)
        pb.cyl(muf_b, muf_b + (muf_b - muf_a).normalized() * 0.055, 0.048, M.Titanium, r1=0.032, segs=6)

    # 3. Sculpted 6-Station Knee-Indented Supersport Fuel Tank + CNC Filler Cap + Tank Pad
    tank_stations = [
        (-0.17, 0.75, 0.082, 0.825),
        (-0.04, 0.74, 0.132, 0.895),   # deep knee grip waist
        ( 0.08, 0.73, 0.215, 0.955),
        ( 0.20, 0.74, 0.232, 0.968),   # muscular tank shoulder
        ( 0.31, 0.77, 0.205, 0.945),
        ( 0.40, 0.81, 0.132, 0.895),
    ]
    tank_rings = []
    for z, yb, hw, yt in tank_stations:
        ym = lerp(yb, yt, 0.56)
        tank_rings.append([
            Vector((0.0, yb, z)),
            Vector((-hw * 0.78, yb + 0.020, z)),
            Vector((-hw, ym, z)),
            Vector((-hw * 0.74, yt - 0.018, z)),
            Vector((0.0, yt, z)),
            Vector((hw * 0.74, yt - 0.018, z)),
            Vector((hw, ym, z)),
            Vector((hw * 0.78, yb + 0.020, z)),
        ])
    pb.loft(tank_rings, M.Paint, closed_ring=True, cap_ends=True, subsurf=1 if pb.hi else 0, auto_angle=52.0)
    if pb.mid:
        pb.cyl((0.0, 0.945, 0.21), (0.0, 0.972, 0.21), 0.044, M.Alloy, segs=12 if pb.hi else 8)
        pb.cyl((0.0, 0.950, 0.21), (0.0, 0.976, 0.21), 0.026, M.SatinBlack, segs=10 if pb.hi else 6)
        # Textured black knee/chest tank pad
        pb.box((0.0, 0.865, -0.04), (0.072, 0.012, 0.16), M.Rubber, rot_deg=(28, 0, 0), bevel=0.003 if pb.hi else 0.0)

    # 4. ARTICULATED ITALIAN SUPERSPORT BODYWORK (Panigale/R1 Shark-Nose + Boomerang Fairing + Boat-Keel Bellypan)
    nose_z = c.front.z + 0.060   # z = 0.787
    nose_y = 0.855
    nose_w = 0.42

    # 4a. Sleek Swept V-Nose Upper Cowl flowing organically into side cheeks & windscreen collar
    n_rings = [
        [Vector((-0.055, nose_y - 0.092, nose_z + 0.088)), Vector((0.0, nose_y - 0.048, nose_z + 0.125)), Vector((0.055, nose_y - 0.092, nose_z + 0.088))],
        [Vector((-nose_w * 0.40, nose_y - 0.082, nose_z - 0.022)), Vector((0.0, nose_y + 0.032, nose_z + 0.008)), Vector((nose_w * 0.40, nose_y - 0.082, nose_z - 0.022))],
        [Vector((-nose_w * 0.52, nose_y - 0.048, nose_z - 0.175)), Vector((0.0, nose_y + 0.072, nose_z - 0.145)), Vector((nose_w * 0.52, nose_y - 0.048, nose_z - 0.175))],
        [Vector((-nose_w * 0.48, nose_y + 0.005, nose_z - 0.315)), Vector((0.0, nose_y + 0.088, nose_z - 0.285)), Vector((nose_w * 0.48, nose_y + 0.005, nose_z - 0.315))],
    ]
    pb.loft(n_rings, M.Paint, subsurf=1 if pb.hi else 0, auto_angle=52.0, outward_hint=(0.0, 0.52, 0.85))

    # Recessed Central Ram-Air Intake & Sculpted Under-Nose Optic Mask (angled back into cowl, zero flat front bar!)
    pb.box((0.0, nose_y - 0.092, nose_z + 0.042), (0.076, 0.044, 0.082), M.DeepWell, rot_deg=(16, 0, 0), bevel=0.004 if pb.hi else 0.0)
    for s in (-1.0, 1.0):
        # Swept-back optic socket integrated cleanly under the nose cowl cheek
        pb.box((s * 0.118, nose_y - 0.076, nose_z - 0.005), (0.118, 0.044, 0.055),
               M.DeepWell, rot_deg=(14, 30.0 * s, -14.0 * s), bevel=0.004 if pb.hi else 0.0)
        # Compact LED projector lens recessed inside dark optic pocket
        pb.box((s * 0.112, nose_y - 0.076, nose_z + 0.008), (0.052, 0.022, 0.018),
               M.Head, rot_deg=(14, 30.0 * s, -14.0 * s), bevel=0.002 if pb.hi else 0.0)
        # Razor-sharp swept V-DRL brow signature following nose contour
        if pb.mid:
            pb.box((s * 0.126, nose_y - 0.054, nose_z + 0.008), (0.112, 0.011, 0.014),
                   M.Head, rot_deg=(14, 30.0 * s, -16.0 * s), bevel=0.0)

    # 4b. Curved Double-Bubble Clear Windscreen (M.Glass)
    ws_top_y = 1.075
    ws_top_z = nose_z - 0.285
    ws_steps = (0.0, 0.35, 0.70, 1.0) if pb.mid else (0.0, 0.5, 1.0)
    ws_rings = []
    for h in ws_steps:
        z = lerp(nose_z - 0.005, ws_top_z, h)
        y = lerp(nose_y + 0.020, ws_top_y, h)
        hw_w = lerp(0.158, 0.128, h)
        bubble = 0.022 * math.sin(math.pi * h)
        if pb.mid:
            ws_rings.append([
                Vector((-hw_w, y - 0.022, z - 0.018)),
                Vector((-hw_w * 0.5, y + bubble * 0.55, z + 0.010)),
                Vector((0.0, y + bubble, z + 0.022)),
                Vector((hw_w * 0.5, y + bubble * 0.55, z + 0.010)),
                Vector((hw_w, y - 0.022, z - 0.018)),
            ])
        else:
            ws_rings.append([
                Vector((-hw_w, y - 0.022, z - 0.018)),
                Vector((0.0, y + bubble, z + 0.022)),
                Vector((hw_w, y - 0.022, z - 0.018)),
            ])
    pb.loft(ws_rings, M.Glass, auto_angle=52.0, outward_hint=(0.0, 0.62, 0.78))

    # 4c. Swept Boomerang Supersport Side Fairings (reveals twin-spar alloy frame, titanium clutch cover & USD forks!)
    for s in (-1.0, 1.0):
        # Swept diagonal boomerang fairing cheek: narrow shark leading edge at nose -> curved mid-wing -> tapered lower engine cowl!
        # Notice the rear upper cutout leaves the brushed alloy perimeter spar & titanium engine case visibly sculpted!
        f_rings = [
            # Station 0: forward cheek flowing seamlessly out of nose cowl (z = 0.72..0.60)
            [Vector((s * 0.105, 0.58, 0.56)), Vector((s * 0.175, 0.68, 0.64)), Vector((s * 0.212, 0.77, 0.68)), Vector((s * 0.185, 0.815, 0.66))],
            # Station 1: mid-forward aero shoulder (z = 0.52..0.44)
            [Vector((s * 0.115, 0.34, 0.38)), Vector((s * 0.212, 0.54, 0.46)), Vector((s * 0.238, 0.72, 0.50)), Vector((s * 0.195, 0.805, 0.46))],
            # Station 2: swept shark waist curving down below alloy frame beam (z = 0.34..0.24)
            [Vector((s * 0.125, 0.23, 0.20)), Vector((s * 0.215, 0.44, 0.28)), Vector((s * 0.222, 0.61, 0.30)), Vector((s * 0.165, 0.68, 0.26))],
            # Station 3: rear trailing taper hugging lower engine case & exposing titanium clutch cover!
            [Vector((s * 0.122, 0.21, 0.02)), Vector((s * 0.185, 0.36, 0.08)), Vector((s * 0.178, 0.49, 0.10)), Vector((s * 0.135, 0.53, 0.07))],
        ]
        pb.loft(f_rings, M.Paint, subsurf=1 if pb.hi else 0, auto_angle=52.0, outward_hint=(s, 0.12, 0.20))

        # Sculpted Boat-Keel Carbon Lower Bellypan (tucked cleanly inside fairing lower lip — zero poke-through!)
        bp_rings = [
            [Vector((0.0, 0.215, 0.40)), Vector((s * 0.088, 0.238, 0.36)), Vector((s * 0.105, 0.295, 0.33))],
            [Vector((0.0, 0.195, 0.16)), Vector((s * 0.118, 0.215, 0.16)), Vector((s * 0.125, 0.275, 0.14))],
            [Vector((0.0, 0.195, -0.08)), Vector((s * 0.115, 0.220, -0.08)), Vector((s * 0.122, 0.270, -0.06))],
            [Vector((0.0, 0.225, -0.24)), Vector((s * 0.092, 0.245, -0.22)), Vector((s * 0.100, 0.275, -0.20))],
        ]
        pb.loft(bp_rings, M.Carbon, auto_angle=48.0, outward_hint=(s * 0.7, -0.65, 0.0))

        if pb.mid:
            # Inner dark radiator shroud tucked 3cm inside fairing cheek (zero poke-through!)
            pb.box((s * 0.142, 0.54, 0.28), (0.036, 0.15, 0.14), M.DeepWell, rot_deg=(24, 6.0 * s, 0), bevel=0.0)
            # Compact MotoGP Carbon Downforce Winglets hugging cheek shoulder
            pb.box((s * 0.242, 0.71, 0.52), (0.098, 0.013, 0.115), M.Carbon, rot_deg=(12, 18.0 * s, -12.0 * s), bevel=0.003 if pb.hi else 0.0)
            # Fairing-mounted aero rearview mirrors
            mp = Vector((s * 0.280, 1.005, nose_z - 0.14))
            pb.tube([(s * 0.180, nose_y + 0.015, nose_z - 0.12), mp], 0.007, M.SatinBlack, segs=5, smooth_path=False)
            pb.box(mp, (0.122, 0.050, 0.034), M.Carbon, rot_deg=(0, 18.0 * s, 8.0 * s), bevel=0.005 if pb.hi else 0.0)

    # Full-Color TFT Cockpit Dash inside fairing
    if pb.mid:
        pb.box((0.0, nose_y + 0.02, nose_z - 0.18), (0.145, 0.085, 0.022), M.SatinBlack, rot_deg=(-28, 0, 0), bevel=0.003 if pb.hi else 0.0)
        if pb.hi:
            pb.box((0.0, nose_y + 0.022, nose_z - 0.194), (0.124, 0.066, 0.008), M.DashGlow, rot_deg=(-28, 0, 0), bevel=0.0)

    # 5. Subframe Covers + Stepped Rider Saddle + Upswept Aero Solo Tail + Twin LED Tail Blades
    for s in (-1.0, 1.0):
        pb.tube([Vector((s * 0.11, 0.46, -0.14)), Vector((s * 0.11, 0.75, -0.34)), Vector((s * 0.08, 0.86, -0.62))],
                0.014, M.Gunmetal, segs=5, smooth_path=False)
        sub_rings = [
            [Vector((s * 0.11, 0.56, -0.04)), Vector((s * 0.12, 0.74, -0.04))],
            [Vector((s * 0.11, 0.63, -0.22)), Vector((s * 0.125, 0.76, -0.22))],
            [Vector((s * 0.10, 0.74, -0.40)), Vector((s * 0.12, 0.80, -0.40))],
        ]
        pb.loft(sub_rings, M.SatinBlack, auto_angle=42.0, outward_hint=(s, 0.0, 0.0))

    # Contoured Rider Saddle
    pb.box((0.0, 0.79, -0.22), (0.27, 0.088, 0.36), M.LeatherBlack, rot_deg=(4, 0, 0), bevel=0.024 if pb.hi else 0.0)
    tail_stations = [
        (-0.36, 0.76, 0.155, 0.855),
        (-0.54, 0.82, 0.145, 0.925),
        (-0.74, 0.88, 0.105, 0.955),
        (-0.89, 0.925, 0.055, 0.965),
    ]
    t_rings = []
    for z, yb, hw, yt in tail_stations:
        t_rings.append([
            Vector((0, yb, z)), Vector((-hw, lerp(yb, yt, 0.55), z)), Vector((-hw * 0.7, yt, z)),
            Vector((0, yt + 0.008, z)), Vector((hw * 0.7, yt, z)), Vector((hw, lerp(yb, yt, 0.55), z)),
        ])
    pb.loft(t_rings, M.Paint, closed_ring=True, cap_ends=True, subsurf=1 if pb.hi else 0)
    pb.box((0.0, 0.928, -0.58), (0.20, 0.052, 0.25), M.Paint, rot_deg=(11, 0, 0), bevel=0.014 if pb.hi else 0.0)
    # Recessed twin LED taillight blades + license plate tail-tidy
    pb.box((0.0, 0.935, -0.885), (0.145, 0.040, 0.036), M.DeepWell, bevel=0.004 if pb.hi else 0.0)
    for s in (-1.0, 1.0):
        pb.box((s * 0.042, 0.938, -0.898), (0.056, 0.022, 0.018), M.Tail, rot_deg=(0, -14 * s, 10 * s), bevel=0.002 if pb.hi else 0.0)
    if pb.mid:
        pb.tube([(0.0, 0.87, -0.76), (0.0, 0.74, -0.88)], 0.012, M.SatinBlack, segs=5, smooth_path=False)
        pb.box((0.0, 0.70, -0.90), (0.17, 0.13, 0.014), M.PlateWhite, rot_deg=(-24, 0, 0), bevel=0.0)
        for s in (-1.0, 1.0):
            pb.box((s * 0.11, 0.75, -0.88), (0.044, 0.018, 0.018), M.Amber, bevel=0.0)

    return pb


# ==============================================================================
# 3. HERO URBAN COMMUTER BICYCLE: Bike_City.fbx
# ==============================================================================

def build_pilot_bike_city_fork(lod):
    c = tw.CycleSpec("City", 0)
    pb = _crisp_part_builder(lod, pivot=c.front)
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)

    leg_x = 0.050
    fork_crown = c.crown - Vector((0.0, 0.135, -0.032))
    stem_base = c.crown + Vector((0.0, 0.052, -0.010))

    # Steerer tube + Lugged Forged Fork Crown + Gracefully Raked Steel Fork Blades + Front Dropouts
    bk_segs = 8 if pb.hi else (5 if pb.mid else 4)
    pb.cyl(fork_crown, stem_base, 0.0155, M.Chrome, segs=bk_segs)
    pb.box(fork_crown, (leg_x * 2.32, 0.028, 0.048), M.Paint, bevel=0.006 if pb.hi else 0.0)
    if pb.hi:
        pb.box(fork_crown + Vector((0, 0.015, 0)), (leg_x * 2.10, 0.010, 0.044), M.Chrome, bevel=0.002)
    for s in (-1.0, 1.0):
        ax_p = c.front + Vector((s * leg_x, 0.0, 0.0))
        top_p = fork_crown + Vector((s * leg_x * 0.88, -0.008, 0.0))
        if pb.mid:
            mid1 = ax_p.lerp(top_p, 0.65) + Vector((0.0, -0.004, 0.006))
            mid2 = ax_p.lerp(top_p, 0.30) + Vector((0.0, -0.012, 0.018))
            pb.tube([top_p, mid1, mid2, ax_p], 0.0128, M.Paint, segs=bk_segs, smooth_path=True)
            pb.box(ax_p + Vector((0, 0.008, -0.006)), (0.010, 0.030, 0.026), M.Alloy, bevel=0.002 if pb.hi else 0.0)
        else:
            pb.cyl(top_p, ax_p, 0.013, M.Paint, segs=4)

    # Front Left Flat-Mount Disc Brake Caliper (aligned directly over 160mm rotor at x = -0.0365!)
    if pb.mid:
        pb.box(c.front + Vector((-0.038, 0.046, -0.056)), (0.028, 0.054, 0.038), M.Gunmetal, rot_deg=(-30, 0, 0), bevel=0.004 if pb.hi else 0.0)
        if pb.hi:
            pb.box(c.front + Vector((-0.046, 0.048, -0.054)), (0.010, 0.032, 0.024), M.Alloy, rot_deg=(-30, 0, 0), bevel=0.002)

    # Rolled-Lip Painted Front Mudguard Fender + Twin Exact-Angle Chrome V-Stays (flush with fender lip!)
    tw._fender_arc(pb, c.front, c.radius + 0.018, c.width * 0.80, -68.0, 32.0, M.Paint, steps=10 if pb.hi else (6 if pb.mid else 4), drop_lip=0.015)
    if pb.mid:
        r_stay = c.radius + 0.012
        for s in (-1.0, 1.0):
            ax_l = c.front + Vector((s * leg_x, 0.005, -0.005))
            a1 = math.radians(-62.0)
            pb.cyl(ax_l, c.front + Vector((s * c.width * 0.72, math.cos(a1) * r_stay, math.sin(a1) * r_stay)), 0.0032, M.Chrome, segs=4)
            if pb.hi:
                a2 = math.radians(-38.0)
                pb.cyl(ax_l, c.front + Vector((s * c.width * 0.72, math.cos(a2) * r_stay, math.sin(a2) * r_stay)), 0.0030, M.Chrome, segs=4)

    # Classic Gooseneck Quill Stem + Smooth 6-Point Swept North-Road Handlebar (ZERO V-stick kink!)
    bar_clamp = stem_base + Vector((0.0, 0.024, 0.068))
    if pb.mid:
        pb.tube([stem_base - Vector((0, 0.02, 0)), stem_base + Vector((0, 0.018, 0.008)), bar_clamp], 0.014, M.Chrome, segs=bk_segs, smooth_path=True)
        pb.cyl(bar_clamp - Vector((0.024, 0, 0)), bar_clamp + Vector((0.024, 0, 0)), 0.0185, M.Alloy, segs=6)
    else:
        pb.cyl(stem_base, bar_clamp, 0.014, M.Chrome, segs=4)

    for s in (-1.0, 1.0):
        g = Vector((s * c.grip.x, c.grip.y, c.grip.z))
        p0 = bar_clamp
        p1 = Vector((s * 0.085, bar_clamp.y + 0.006, bar_clamp.z + 0.004))
        p2 = Vector((s * (c.grip.x * 0.72), lerp(bar_clamp.y, g.y, 0.65) + 0.012, bar_clamp.z + 0.012))
        p3 = Vector((s * (c.grip.x * 0.96), g.y + 0.005, lerp(bar_clamp.z, g.z, 0.45)))
        p4 = g + Vector((s * 0.004, 0.0, 0.032))
        p5 = g - Vector((s * 0.008, 0.004, 0.068))
        if pb.mid:
            pb.tube([p0, p1, p2, p3, p4, p5], 0.0118, M.Chrome, segs=bk_segs, smooth_path=True)
            pb.cyl(p4, p5, 0.0168, M.LeatherBrown, segs=10 if pb.hi else 6)
        else:
            pb.tube([p0, p2, p5], 0.013, M.Chrome, segs=4, smooth_path=False)
        if pb.mid:
            g_dir = (p5 - p4).normalized()
            pb.cyl(p5, p5 + g_dir * 0.010, 0.0172, M.Chrome, segs=8 if pb.hi else 6)
            clamp_l = p3.lerp(p4, 0.65)
            pb.box(clamp_l, (0.024, 0.026, 0.028), M.SatinBlack, bevel=0.003 if pb.hi else 0.0)
            pb.tube([clamp_l + Vector((0, -0.004, 0.016)),
                     clamp_l + Vector((s * 0.016, -0.014, -0.032)),
                     p5 + Vector((s * 0.024, -0.016, 0.022))], 0.0048, M.Alloy, segs=4, smooth_path=False)

    # Classic Brass Handlebar Bell on Right Side (LOD0)
    if pb.hi:
        bell_p = bar_clamp + Vector((0.062, 0.026, 0.004))
        pb.cyl(bell_p - Vector((0, 0.012, 0)), bell_p + Vector((0, 0.010, 0)), 0.020, M.OhlinsGold, r1=0.012, segs=10)

    # Retro Chrome Bullet LED Dynamo Headlamp on Curved Fork Crown Bracket
    lp = fork_crown + Vector((0.0, 0.042, 0.068))
    if pb.mid:
        pb.tube([fork_crown + Vector((0, 0.008, 0.020)), fork_crown + Vector((0, 0.022, 0.056)), lp - Vector((0, 0.016, 0.008))],
                0.005, M.Chrome, segs=4, smooth_path=False)
    pb.cyl(lp - Vector((0, 0, 0.044)), lp + Vector((0, 0, 0.016)), 0.016, M.Chrome, r1=0.030, segs=12 if pb.hi else (8 if pb.mid else 5))
    pb.cyl(lp + Vector((0, 0, 0.012)), lp + Vector((0, 0, 0.024)), 0.028, M.Head, segs=12 if pb.hi else (8 if pb.mid else 5))

    return pb


def build_pilot_bike_city_crank(lod):
    """True 3D mechanical Crankset at pivot c.crank: open-ring toothed chainring + 5-arm spider +
    chamfered 168mm forged alloy crank arms + open-cage platform pedals with amber side reflectors!"""
    c = tw.CycleSpec("City", 0)
    pb = _crisp_part_builder(lod, pivot=c.crank)
    b = c.crank
    crank_len = 0.168
    ring_r = 0.088

    # Bottom-bracket steel spindle + alloy dust caps
    pb.cyl(b - Vector((0.074, 0, 0)), b + Vector((0.080, 0, 0)), 0.0155, M.DarkMetal, segs=10 if pb.hi else 6)

    # Open-Ring Machined Alloy Chainring (REAL hollow daylight ring instead of solid flat disc!)
    ring_x = b.x + 0.064
    if pb.mid:
        ring_segs = 24 if pb.hi else 14
        pb.lathe_x((0.0, b.y, b.z), [
            (ring_r * 0.77, ring_x - 0.0032),
            (ring_r,        ring_x - 0.0032),
            (ring_r,        ring_x + 0.0032),
            (ring_r * 0.77, ring_x + 0.0032),
        ], M.Alloy, segs=ring_segs, auto_angle=35.0)
        for j in range(5):
            a = 2.0 * math.pi * j / 5.0
            p0 = (ring_x, b.y + math.cos(a) * 0.018, b.z + math.sin(a) * 0.018)
            p1 = (ring_x, b.y + math.cos(a) * (ring_r * 0.82), b.z + math.sin(a) * (ring_r * 0.82))
            pb.cyl(p0, p1, 0.0078, M.Alloy, r1=0.0062, segs=5 if pb.hi else 4)
            if pb.hi:
                pb.cyl((ring_x - 0.005, b.y + math.cos(a) * (ring_r * 0.83), b.z + math.sin(a) * (ring_r * 0.83)),
                       (ring_x + 0.005, b.y + math.cos(a) * (ring_r * 0.83), b.z + math.sin(a) * (ring_r * 0.83)),
                       0.0055, M.Chrome, segs=5)
    else:
        pb.cyl((ring_x - 0.003, b.y, b.z), (ring_x + 0.003, b.y, b.z), ring_r, M.Alloy, segs=8)

    # Forged Left (-Z) & Right (+Z) 168mm Chamfered Alloy Crank Arms + Open-Cage Platform Pedals + Amber Reflectors!
    for s in (-1.0, 1.0):
        ax_end = b + Vector((s * 0.076, 0.0, 0.0))
        ped_in = ax_end + Vector((s * 0.010, 0.0, s * crank_len))
        arm_mid = (ax_end + ped_in) * 0.5
        # Chamfered forged alloy crank arm + rounded spindle boss
        pb.box(arm_mid, (0.015, 0.028, crank_len + 0.024), M.Alloy, bevel=0.0035 if pb.hi else 0.0)
        if pb.mid:
            pb.cyl(ax_end - Vector((s * 0.009, 0, 0)), ax_end + Vector((s * 0.009, 0, 0)), 0.017, M.Alloy, segs=8 if pb.hi else 6)

        # Pedal spindle + open-cage urban platform pedal (front/rear alloy grip bars + rubber center block + amber reflectors!)
        ped_center = ped_in + Vector((s * 0.056, 0.0, 0.0))
        pb.cyl(ped_in, ped_center + Vector((s * 0.042, 0, 0)), 0.0065, M.Steel, segs=6)
        if pb.mid:
            # Central rubberized pedal core
            pb.box(ped_center, (0.088, 0.018, 0.032), M.Rubber, bevel=0.003 if pb.hi else 0.0)
            # Front & rear machined alloy cage rails
            for pz in (-0.034, 0.034):
                pb.box(ped_center + Vector((0, 0, pz)), (0.092, 0.016, 0.011), M.Alloy, bevel=0.002 if pb.hi else 0.0)
            # Outer end bridge + front/rear amber safety reflectors (iconic readable pedal detail while spinning!)
            pb.box(ped_center + Vector((s * 0.044, 0, 0)), (0.010, 0.016, 0.078), M.Alloy, bevel=0.0)
            for pz in (-0.041, 0.041):
                pb.box(ped_center + Vector((0, 0, pz)), (0.054, 0.011, 0.006), M.Amber, bevel=0.0)
        else:
            pb.box(ped_center, (0.090, 0.018, 0.074), M.SatinBlack, bevel=0.0)

    return pb


def build_pilot_bike_city_frame(lod):
    c = tw.CycleSpec("City", 0)
    pb = _crisp_part_builder(lod, pivot=(0.0, 0.0, 0.0))
    pb.add_ao_proxy_cylinder_x(c.front, c.radius, c.width)
    pb.add_ao_proxy_cylinder_x(c.rear, c.radius, c.width)

    b = c.crank
    ht_top = c.crown + Vector((0.0, 0.012, -0.004))
    ht_bot = c.crown - Vector((0.0, 0.125, -0.030))
    saddle = Vector((0.0, 0.935, -0.228))
    seat_cluster = Vector((0.0, 0.77, -0.180))

    # 1. Headtube + Chrome Headset Cups + Bottom Bracket Shell + Seattube
    fr_segs = 10 if pb.hi else (6 if pb.mid else 4)
    pb.cyl(ht_bot, ht_top, 0.0225, M.Paint, segs=fr_segs)
    if pb.mid:
        pb.cyl(ht_top, ht_top + Vector((0, 0.012, 0)), 0.025, M.Chrome, segs=10 if pb.hi else 6)
        pb.cyl(ht_bot - Vector((0, 0.010, 0)), ht_bot, 0.025, M.Chrome, segs=10 if pb.hi else 6)
    pb.cyl(b - Vector((0.038, 0, 0)), b + Vector((0.038, 0, 0)), 0.024, M.Paint, segs=fr_segs)
    pb.cyl(b, seat_cluster, 0.0155, M.Paint, segs=fr_segs)

    # 2. Graceful Twin-Tube Mixte / Swan Step-Through Commuter Frame with Welded Bridge Gussets
    if pb.mid:
        pb.tube([ht_bot + Vector((0, 0.018, 0)), Vector((0.0, 0.56, 0.25)), Vector((0.0, 0.41, 0.12)), b + Vector((0, 0.018, 0))],
                0.018, M.Paint, segs=8 if pb.hi else 5, smooth_path=True)
        pb.tube([ht_top - Vector((0, 0.036, 0)), Vector((0.0, 0.65, 0.22)), Vector((0.0, 0.50, 0.09)), b + Vector((0, 0.115, -0.022))],
                0.0155, M.Paint, segs=8 if pb.hi else 5, smooth_path=True)
        pb.cyl((0.0, 0.44, 0.14), (0.0, 0.53, 0.12), 0.0085, M.Paint, segs=6)
        pb.cyl((0.0, 0.57, 0.25), (0.0, 0.65, 0.23), 0.0085, M.Paint, segs=6)
    else:
        pb.tube([ht_bot + Vector((0, 0.018, 0)), Vector((0.0, 0.44, 0.15)), b + Vector((0, 0.018, 0))], 0.018, M.Paint, segs=4, smooth_path=False)
        pb.tube([ht_top - Vector((0, 0.036, 0)), Vector((0.0, 0.53, 0.12)), b + Vector((0, 0.115, -0.022))], 0.0155, M.Paint, segs=4, smooth_path=False)

    # 3. Rear Triangle (Chainstays + Seatstays + Forged Dropouts + Kickstand Stub)
    drop_x = 0.062
    for s in (-1.0, 1.0):
        ax_r = c.rear + Vector((s * drop_x, 0.0, 0.0))
        if pb.mid:
            pb.tube([b + Vector((s * 0.036, 0, 0)), Vector((s * 0.056, lerp(b.y, ax_r.y, 0.5), lerp(b.z, ax_r.z, 0.5))), ax_r],
                    0.0125, M.Paint, segs=7 if pb.hi else 5, smooth_path=True)
            pb.tube([seat_cluster - Vector((-s * 0.015, 0.015, 0)), ax_r + Vector((0, 0.012, 0))],
                    0.0105, M.Paint, segs=7 if pb.hi else 5, smooth_path=False)
            pb.box(ax_r + Vector((0, 0.006, 0.006)), (0.010, 0.032, 0.032), M.Alloy, bevel=0.002 if pb.hi else 0.0)
        else:
            pb.cyl(b + Vector((s * 0.036, 0, 0)), ax_r, 0.0125, M.Paint, segs=4)
            pb.cyl(seat_cluster - Vector((-s * 0.015, 0.015, 0)), ax_r + Vector((0, 0.012, 0)), 0.0105, M.Paint, segs=4)

    # Rear left kickstand tucked cleanly beneath left chainstay (LOD0/LOD1)
    if pb.mid:
        pb.cyl((-0.056, b.y - 0.01, b.z - 0.08), (-0.082, 0.16, b.z - 0.32), 0.0075, M.SatinBlack, segs=5)

    # 4. Chrome Seatpost, Quick-Release Collar & Sprung Brooks-Style Leather Saddle
    if pb.mid:
        pb.cyl(seat_cluster - Vector((0, 0.008, 0)), seat_cluster + Vector((0, 0.016, 0)), 0.020, M.Chrome, segs=8)
    pb.cyl(seat_cluster, saddle - Vector((0, 0.018, 0)), 0.0135, M.Chrome, segs=fr_segs)

    sad_w = 0.106
    if pb.mid:
        sad_rings = [
            [Vector((0, saddle.y - 0.024, saddle.z - 0.130)), Vector((-sad_w, saddle.y + 0.004, saddle.z - 0.130)),
             Vector((0, saddle.y + 0.024, saddle.z - 0.130)), Vector((sad_w, saddle.y + 0.004, saddle.z - 0.130))],
            [Vector((0, saddle.y - 0.028, saddle.z - 0.045)), Vector((-sad_w * 0.80, saddle.y + 0.004, saddle.z - 0.045)),
             Vector((0, saddle.y + 0.020, saddle.z - 0.045)), Vector((sad_w * 0.80, saddle.y + 0.004, saddle.z - 0.045))],
            [Vector((0, saddle.y - 0.018, saddle.z + 0.065)), Vector((-0.028, saddle.y + 0.003, saddle.z + 0.065)),
             Vector((0, saddle.y + 0.016, saddle.z + 0.065)), Vector((0.028, saddle.y + 0.003, saddle.z + 0.065))],
            [Vector((0, saddle.y - 0.010, saddle.z + 0.140)), Vector((-0.018, saddle.y + 0.002, saddle.z + 0.140)),
             Vector((0, saddle.y + 0.012, saddle.z + 0.140)), Vector((0.018, saddle.y + 0.002, saddle.z + 0.140))],
        ]
        pb.loft(sad_rings, M.LeatherBrown, closed_ring=True, cap_ends=True, subsurf=1 if pb.hi else 0)
        for s in (-1.0, 1.0):
            pb.tube([saddle + Vector((s * 0.032, -0.020, -0.095)), saddle + Vector((s * 0.016, -0.024, -0.01)), saddle + Vector((s * 0.012, -0.012, 0.085))],
                    0.0036, M.Chrome, segs=4, smooth_path=False)
        if pb.hi:
            for s in (-1.0, 1.0):
                pb.cyl(saddle + Vector((s * 0.052, -0.048, -0.095)), saddle + Vector((s * 0.052, -0.008, -0.095)), 0.0155, M.Chrome, segs=8)
    else:
        pb.box(saddle, (sad_w * 1.6, 0.044, 0.25), M.LeatherBrown, bevel=0.0)

    # 5. Full Rolled-Lip Rear Fender + Twin Exact-Angle Chrome V-Stays + Tubular Rear Carrier Rack + LED Tail Lamp
    tw._fender_arc(pb, c.rear, c.radius + 0.018, c.width * 0.80, -76.0, 56.0, M.Paint, steps=10 if pb.hi else (6 if pb.mid else 4), drop_lip=0.015)
    if pb.mid:
        r_stay = c.radius + 0.012
        for s in (-1.0, 1.0):
            ax_l = c.rear + Vector((s * drop_x, 0.005, 0.0))
            a1 = math.radians(-70.0)
            pb.cyl(ax_l, c.rear + Vector((s * c.width * 0.72, math.cos(a1) * r_stay, math.sin(a1) * r_stay)), 0.0032, M.Chrome, segs=4)
            if pb.hi:
                a2 = math.radians(-44.0)
                pb.cyl(ax_l, c.rear + Vector((s * c.width * 0.72, math.cos(a2) * r_stay, math.sin(a2) * r_stay)), 0.0030, M.Chrome, segs=4)

    rk_y = c.rear.y + c.radius + 0.055
    if pb.mid:
        for s in (-1.0, 1.0):
            pb.cyl((s * 0.068, rk_y, c.rear.z - 0.145), (s * 0.068, rk_y, c.rear.z + 0.185), 0.0072, M.SatinBlack, segs=5)
            pb.cyl(c.rear + Vector((s * drop_x, 0.018, 0)), Vector((s * 0.068, rk_y, c.rear.z - 0.105)), 0.0068, M.SatinBlack, segs=5)
            pb.cyl(seat_cluster - Vector((0, 0.035, 0)), Vector((s * 0.068, rk_y, c.rear.z + 0.165)), 0.0068, M.SatinBlack, segs=5)
        for cz in (-0.142, -0.02, 0.10, 0.182):
            pb.cyl((-0.068, rk_y, c.rear.z + cz), (0.068, rk_y, c.rear.z + cz), 0.0062, M.SatinBlack, segs=5)
    else:
        pb.box((0.0, rk_y, c.rear.z + 0.02), (0.14, 0.014, 0.32), M.SatinBlack, bevel=0.0)
    pb.box((0.0, rk_y - 0.004, c.rear.z - 0.156), (0.058, 0.026, 0.022), M.Tail, bevel=0.003 if pb.hi else 0.0)

    # 6. Rear Flat-Mount Disc Brake Caliper (aligned with WheelBikeSpoke 160mm rotor!) + 8-Speed Cassette + Chain + Half-Guard
    if pb.mid:
        pb.box(c.rear + Vector((-0.038, 0.048, 0.052)), (0.028, 0.052, 0.038), M.Gunmetal, rot_deg=(28, 0, 0), bevel=0.004 if pb.hi else 0.0)
        cas_x = 0.052
        cas_r = 0.052
        pb.cyl((cas_x - 0.012, c.rear.y, c.rear.z), (cas_x + 0.004, c.rear.y, c.rear.z), cas_r, M.Steel, r1=0.024, segs=14 if pb.hi else 8)
        jock = Vector((cas_x + 0.008, c.rear.y - cas_r - 0.040, c.rear.z + 0.018))
        pb.box((Vector((cas_x + 0.008, c.rear.y, c.rear.z)) + jock) * 0.5, (0.014, 0.086, 0.026), M.SatinBlack, rot_deg=(18, 0, 0), bevel=0.0)
        pb.cyl(jock - Vector((0.006, 0, 0)), jock + Vector((0.006, 0, 0)), 0.017, M.DarkMetal, segs=6)

        ring_r = 0.088
        fr_top = Vector((0.062, b.y + ring_r * 0.94, b.z))
        rr_top = Vector((cas_x, c.rear.y + cas_r * 0.88, c.rear.z))
        fr_bot = Vector((0.062, b.y - ring_r * 0.94, b.z))
        rr_bot = Vector((cas_x, c.rear.y - cas_r - 0.040, c.rear.z))
        pb.tube([fr_top, rr_top], 0.0045, M.DarkMetal, segs=4, smooth_path=False)
        pb.tube([fr_bot, rr_bot, Vector((cas_x, c.rear.y - cas_r * 0.85, c.rear.z - 0.015))], 0.0045, M.DarkMetal, segs=4, smooth_path=False)
        # Sleek painted hockey-stick upper chain guard leaving lower half of open-ring crank visible!
        cg_mid = (fr_top + rr_top) * 0.5 + Vector((0.012, 0.012, 0.02))
        pb.box(cg_mid, (0.022, 0.036, (fr_top - rr_top).length + 0.06), M.Paint, rot_deg=(6, 0, 0), bevel=0.006 if pb.hi else 0.0)

    return pb


# ==============================================================================
# PIPELINE ORCHESTRATION (Bake -> Studio QA -> Asset QA -> Fleet FBX Export)
# ==============================================================================

def _build_and_validate_cycle(asset_id, prefix, style, wip_dir, export_path, paint_rgb, preview_wheel_kind):
    os.makedirs(wip_dir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    col_name = f"Pilot_{prefix}_{style}"
    col = bpy.data.collections.new(col_name)
    bpy.context.scene.collection.children.link(col)

    c = tw.CycleSpec(style, 0)
    if prefix == "Moto":
        groups = {
            "Frame": [build_pilot_moto_sport_frame(l) for l in range(3)],
            "Fork": [build_pilot_moto_sport_fork(l) for l in range(3)],
            "Luggage": [tw.build_cycle_luggage("Sport", l) for l in range(3)],
        }
    else:
        groups = {
            "Frame": [build_pilot_bike_city_frame(l) for l in range(3)],
            "Fork": [build_pilot_bike_city_fork(l) for l in range(3)],
            "Crank": [build_pilot_bike_city_crank(l) for l in range(3)],
            "Luggage": [tw.build_cycle_luggage("City", l) for l in range(3)],
        }

    tri_summary = bake_fleet_groups_to_collection(groups, col, ao_dist=0.95, ground_ao=True)

    # Save editable .blend
    blend_path = os.path.join(wip_dir, f"{asset_id}.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    # Temporary studio preview assembly (puts Fork at c.front, Crank at c.crank, and real upgraded wheels at front & rear!)
    prev_col = bpy.data.collections.new("_StudioPreview")
    bpy.context.scene.collection.children.link(prev_col)
    # Build preview wheel once
    w_col = bpy.data.collections.new("_PrevWheelTmp")
    bpy.context.scene.collection.children.link(w_col)
    w_pb = build_upgraded_moto_wheel(0, spoked=False, knobby=False) if preview_wheel_kind == "moto" else build_upgraded_bike_wheel(0, aero=False, knobby=False)
    bake_fleet_groups_to_collection({"PrevWheel": [w_pb]}, w_col, ao_dist=0.45, ground_ao=False)

    # Apply temporary preview PBR mats to both main col & wheel col
    assigned_main, tmp_mats_main = _assign_preview_mats(col, paint_rgb)
    assigned_w, tmp_mats_w = _assign_preview_mats(w_col, paint_rgb)

    # Link LOD0 parts into _StudioPreview at their exact runtime pivots (Blender coord: X=X, Y=-Z_unity, Z=Y_unity)
    def unity_to_blender(v):
        return Vector((v.x, -v.z, v.y))

    for ob in col.all_objects:
        if ob.type != "MESH" or "_L0_" not in ob.name or ob.name.startswith("Luggage_"):
            continue
        dup = ob.copy()
        if ob.name.startswith("Fork_"):
            dup.location = unity_to_blender(c.front)
        elif ob.name.startswith("Crank_"):
            dup.location = unity_to_blender(c.crank)
        prev_col.objects.link(dup)

    for ax in (c.front, c.rear):
        for ob in w_col.all_objects:
            if ob.type != "MESH":
                continue
            dup = ob.copy()
            dup.location = unity_to_blender(ax)
            prev_col.objects.link(dup)

    # Hide main export collection & temp wheel source during studio render
    col.hide_render = True
    w_col.hide_render = True
    render_info = studio_qa_render.render_qa_sheets(
        out_dir=wip_dir,
        front_axis="-Y",
        target_collection="_StudioPreview",
        gameplay_distance_m=3.8,
    )
    col.hide_render = False

    # Remove temporary studio preview objects & preview materials (keep FleetKit pure vertex-color/UV export!)
    for tmp_c in (prev_col, w_col):
        for ob in list(tmp_c.objects):
            me = ob.data if tmp_c == w_col else None
            bpy.data.objects.remove(ob, do_unlink=True)
            if me and me.users == 0:
                bpy.data.meshes.remove(me)
        bpy.data.collections.remove(tmp_c)

    for ob in assigned_main:
        ob.data.materials.clear()
    for m in tmp_mats_main + tmp_mats_w:
        if m and m.users == 0:
            bpy.data.materials.remove(m)

    # Run automated Blender QA on Frame + Fork (+ Crank) LOD0/LOD1/LOD2
    qa = asset_qa.run_asset_qa(
        category="vehicles",
        subtier="two_wheeler",
        preset_name="fleet",
        target_collection=col_name,
        allow_chassis_ground_clearance=True,
        output_json_path=os.path.join(wip_dir, "blender_qa.json"),
    )

    # Export production Fleet FBX
    os.makedirs(os.path.dirname(export_path), exist_ok=True)
    exp_info = export_fbx.export_asset_fbx(
        out_fbx_path=export_path,
        preset_name="fleet",
        target_collection=col_name,
    )

    manifest = {
        "asset_id": asset_id,
        "fbx_path": export_path,
        "blend_path": blend_path,
        "preset": "fleet",
        "category": "vehicles/two_wheeler",
        "tri_summary": tri_summary,
        "qa_status": qa.get("status"),
        "qa_errors": qa.get("errors", []),
        "qa_warnings": qa.get("warnings", []),
        "lod_triangles": qa.get("metrics", {}).get("lod_triangles", {}),
        "render_sheets": render_info,
        "export_info": exp_info,
    }
    with open(os.path.join(wip_dir, "asset_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)

    print(f"[TUR2] {asset_id}: status={qa.get('status')} lod_tris={manifest['lod_triangles']} errors={len(qa.get('errors', []))} warnings={len(qa.get('warnings', []))}")
    return manifest


def _build_and_export_wheels_fleet():
    wip_dir = os.path.join(REPO_ROOT, "Art", "_WIP", "Vehicles", "veh_wheelsFleet")
    export_path = os.path.join(REPO_ROOT, "Art", "_Exports", "Vehicles", "Wheels_Fleet.fbx")
    os.makedirs(wip_dir, exist_ok=True)
    os.makedirs(os.path.dirname(export_path), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0

    col = bpy.data.collections.new("Pilot_Wheels_Fleet")
    bpy.context.scene.collection.children.link(col)

    groups = {
        "WheelStock8": [wh.build_car_wheel(l, "stock8", offroad=False) for l in range(3)],
        "WheelSport5": [wh.build_car_wheel(l, "sport5", offroad=False) for l in range(3)],
        "WheelMulti12": [wh.build_car_wheel(l, "multi12", offroad=False) for l in range(3)],
        "WheelAero3": [wh.build_car_wheel(l, "aero3", offroad=False) for l in range(3)],
        "WheelOffroad": [wh.build_car_wheel(l, "stock8", offroad=True) for l in range(3)],
        "WheelHeavy": [wh.build_car_wheel(l, "stock8", offroad=False, heavy=True) for l in range(3)],
        "WheelTractor": [wh.build_car_wheel(l, "stock8", offroad=True, heavy=True) for l in range(3)],
        "WheelMotoCast": [build_upgraded_moto_wheel(l, spoked=False, knobby=False) for l in range(3)],
        "WheelMotoSpoke": [build_upgraded_moto_wheel(l, spoked=True, knobby=False) for l in range(3)],
        "WheelMotoDirt": [build_upgraded_moto_wheel(l, spoked=True, knobby=True) for l in range(3)],
        "WheelBikeSpoke": [build_upgraded_bike_wheel(l, aero=False, knobby=False) for l in range(3)],
        "WheelBikeMTB": [build_upgraded_bike_wheel(l, aero=False, knobby=True) for l in range(3)],
        "WheelBikeAero": [build_upgraded_bike_wheel(l, aero=True, knobby=False) for l in range(3)],
        "CaliperCar": [wh.build_brake_caliper(l, "car") for l in range(3)],
        "CaliperMoto": [wh.build_brake_caliper(l, "moto") for l in range(3)],
        "CaliperBike": [wh.build_brake_caliper(l, "bike") for l in range(3)],
    }

    tri_summary = bake_fleet_groups_to_collection(groups, col, ao_dist=0.45, ground_ao=False)
    blend_path = os.path.join(wip_dir, "veh_wheelsFleet.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    export_fbx.export_asset_fbx(
        out_fbx_path=export_path,
        preset_name="fleet",
        target_collection="Pilot_Wheels_Fleet",
    )

    manifest = {
        "asset_id": "veh_wheelsFleet",
        "fbx_path": export_path,
        "blend_path": blend_path,
        "groups": sorted(groups.keys()),
        "wheel_moto_cast_tris": {f"L{l}": tri_summary.get(f"WheelMotoCast_L{l}", 0) for l in range(3)},
        "wheel_bike_spoke_tris": {f"L{l}": tri_summary.get(f"WheelBikeSpoke_L{l}", 0) for l in range(3)},
    }
    with open(os.path.join(wip_dir, "asset_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    print(f"[TUR2] Wheels_Fleet exported ({len(groups)} groups): WheelMotoCast={manifest['wheel_moto_cast_tris']} WheelBikeSpoke={manifest['wheel_bike_spoke_tris']}")
    return manifest


def main():
    m_moto = _build_and_validate_cycle(
        asset_id="veh_motoSport",
        prefix="Moto",
        style="Sport",
        wip_dir=os.path.join(REPO_ROOT, "Art", "_WIP", "Vehicles", "veh_motoSport"),
        export_path=os.path.join(REPO_ROOT, "Art", "_Exports", "Vehicles", "Moto_Sport.fbx"),
        paint_rgb=(0.68, 0.08, 0.09),  # deep metallic crimson preview
        preview_wheel_kind="moto",
    )
    m_bike = _build_and_validate_cycle(
        asset_id="veh_bikeCity",
        prefix="Bike",
        style="City",
        wip_dir=os.path.join(REPO_ROOT, "Art", "_WIP", "Vehicles", "veh_bikeCity"),
        export_path=os.path.join(REPO_ROOT, "Art", "_Exports", "Vehicles", "Bike_City.fbx"),
        paint_rgb=(0.12, 0.34, 0.38),  # Aegean petrol-teal preview
        preview_wheel_kind="bike",
    )
    m_wheels = _build_and_export_wheels_fleet()
    print("[TUR2] All two-wheeler builds finished:", json.dumps({
        "Moto_Sport": m_moto["qa_status"],
        "Bike_City": m_bike["qa_status"],
        "Wheels_Fleet_groups": len(m_wheels["groups"]),
    }))


if __name__ == "__main__":
    main()
