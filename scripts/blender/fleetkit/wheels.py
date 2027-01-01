"""High-craft Blender 3D wheels & brake calipers for cars, SUVs, trucks, tractors, motorcycles, and bicycles.
Every wheel is centered at (0, 0, 0) with axle along local X and canonical reference radius R_REF = 0.34m
(and canonical width W_REF = 0.22m for cars, 0.147m for motorcycles, 0.044m for bicycles),
so VehicleRig scales (width/W_REF, radius/R_REF, radius/R_REF) to match any vehicle's exact physics radius & width.
"""
import math
from mathutils import Vector
from fk import M, PartBuilder, clear_scene, evaluate_and_export_fbx

CAR_R_REF = 0.34
CAR_W_REF = 0.22
MOTO_R_REF = 0.324
MOTO_W_REF = 0.147
BIKE_R_REF = 0.344
BIKE_W_REF = 0.044


def _tire_profile(r_outer, r_rim, half_w, crown_drop=0.012, bulge=0.014, moto=False):
    """Realistic sculpted tire cross-section [(radius, x_offset)] from inner bead -> sidewall -> shoulder -> tread crown -> outer bead."""
    if moto:
        # Rounded sport/street motorcycle carcass profile for 37-degree lean angles!
        pts = [
            (r_rim - 0.004, -half_w * 0.68),
            (r_rim + (r_outer - r_rim) * 0.38, -half_w * 0.96),
            (r_outer - (r_outer - r_rim) * 0.28, -half_w),
            (r_outer - (r_outer - r_rim) * 0.08, -half_w * 0.62),
            (r_outer, 0.0),
            (r_outer - (r_outer - r_rim) * 0.08, half_w * 0.62),
            (r_outer - (r_outer - r_rim) * 0.28, half_w),
            (r_rim + (r_outer - r_rim) * 0.38, half_w * 0.96),
            (r_rim - 0.004, half_w * 0.68),
        ]
        return pts

    sh_r = r_outer - crown_drop
    mid_r = (r_outer + r_rim) * 0.5
    return [
        (r_rim - 0.004, -half_w * 0.86),
        (r_rim + 0.016, -half_w * 0.94),
        (mid_r, -(half_w + bulge)),
        (sh_r - 0.012, -half_w * 0.98),
        (sh_r, -half_w * 0.82),
        (r_outer - 0.0015, -half_w * 0.36),
        (r_outer, -half_w * 0.33),
        (r_outer - 0.0035, -half_w * 0.29),  # circumferential water groove
        (r_outer, -half_w * 0.25),
        (r_outer, -0.006),
        (r_outer - 0.0038, 0.0),             # center water channel
        (r_outer, 0.006),
        (r_outer, half_w * 0.25),
        (r_outer - 0.0035, half_w * 0.29),
        (r_outer, half_w * 0.33),
        (r_outer - 0.0015, half_w * 0.36),
        (sh_r, half_w * 0.82),
        (sh_r - 0.012, half_w * 0.98),
        (mid_r, half_w + bulge),
        (r_rim + 0.016, half_w * 0.94),
        (r_rim - 0.004, half_w * 0.86),
    ]


def radial(angle, radius):
    return math.cos(angle)*radius, math.sin(angle)*radius


def build_car_wheel(lod, design="stock8", offroad=False, heavy=False):
    pb = PartBuilder(lod)
    r = CAR_R_REF
    hw = CAR_W_REF * 0.5
    r_rim = r * (0.54 if heavy else (0.58 if offroad else 0.65))
    segs = 36 if pb.hi else (20 if pb.mid else 12)

    # 1. Realistic multi-zone tire carcass with circumferential grooves
    pb.lathe_x((0, 0, 0), _tire_profile(r, r_rim, hw, crown_drop=0.014 if offroad else 0.010, bulge=0.013 if offroad else 0.009), M.Rubber, segs=segs, auto_angle=48.0)

    # Offroad / Heavy 3D shoulder & tread lugs (kept flush within r so extents.y == CAR_R_REF!)
    if offroad and pb.mid:
        lug_n = (20 if heavy else 26) if pb.hi else 14
        for i in range(lug_n):
            a = 2.0 * math.pi * i / lug_n
            for s in (-1.0, 1.0):
                ang = a + (0.065 if s > 0 else 0.0)
                cy = math.cos(ang) * (r - 0.004)
                cz = math.sin(ang) * (r - 0.004)
                pb.box(
                    (s * hw * 0.52, cy, cz),
                    (hw * 0.72, 0.010, 0.036 if heavy else 0.026),
                    M.TireGroove if not heavy else M.Rubber,
                    rot_deg=(math.degrees(ang), 16.0 * s, 0.0),
                    bevel=0.0,
                )

    # 2. Deep stepped asymmetric alloy rim barrel (-X = outer street face, +X = deep inner barrel; mirrored in Unity for right-side wheels!)
    barrel_prof = [
        (r_rim + 0.008, -hw * 0.88),
        (r_rim + 0.008, -hw * 0.80),
        (r_rim - 0.013, -hw * 0.72),
        (r_rim - 0.019, -hw * 0.15),
        (r_rim - 0.015, hw * 0.72),
        (r_rim + 0.007, hw * 0.84),
        (r_rim - 0.009, hw * 0.86),
        (r_rim - 0.027, hw * 0.66),
        (r_rim - 0.027, -hw * 0.62),
        (r_rim - 0.009, -hw * 0.88),
    ]
    pb.lathe_x((0, 0, 0), barrel_prof, M.Rim, segs=segs, auto_angle=36.0)
    # Dark inner wheel hub & axle barrel
    pb.cyl((-hw * 0.52, 0, 0), (hw * 0.48, 0, 0), 0.060, M.Gunmetal, segs=16 if pb.hi else 10)

    if lod == 2:
        # Clean lightweight distant alloy disc on outer -X face
        pb.cyl((-hw * 0.82, 0, 0), (-hw * 0.58, 0, 0), r_rim * 0.90, M.Rim, segs=12)
        return pb

    # 3. Sculpted concave outer spoke face (-X side; VehicleRig mirrors X for right-hand +X wheels)
    side = -1.0
    face_x, dish_x = -0.088, -0.062
    pb.cyl((-0.084,0,0),(-0.042,0,0),0.075 if heavy else 0.061,M.Rim,segs=segs)
    pb.cyl((-0.095,0,0),(-0.082,0,0),0.038 if heavy else 0.025,M.Gunmetal,segs=segs//2)
    if pb.hi:
        count = 8 if heavy else 5
        for i in range(count):
            a = math.tau*(i+.5)/count
            y,z = radial(a,0.055 if heavy else 0.043)
            pb.cyl((-.084,y,z),(-.096,y,z),.008,M.Chrome,segs=6)
        # Machined outer lip and raised bead protector.
        for radius,x,mat in [(r_rim,-.097,M.Chrome),(r_rim+.032,-hw-.007,M.Rubber)]:
            pb.lathe_x((0,0,0),[(radius-.003,x+.005),(radius,x-.002),(radius+.003,x+.005)],mat,segs=segs)
    count = dict(sport5=5,multi12=12,aero3=5,stock8=8)[design]
    for i in range(count):
        a = math.tau*i/count
        # Cast trapezoid sections, broad pressed webs on commercial wheels.
        for branch in ((-1,1) if design=='sport5' else (1,)):
            sweep = dict(sport5=.125*branch,aero3=.34,multi12=.075*(-1)**i,stock8=0)[design]
            width = .34 if heavy else dict(sport5=.056,aero3=.29,multi12=.061,stock8=.105)[design]
            rings = []
            for t in ([0,.46,1] if pb.hi else [0,1]):
                radius = .052+(r_rim-.061)*t
                x = dish_x+(face_x-dish_x)*t+(.016 if heavy else .007)*math.sin(math.pi*t)
                rings.append([(x+d,*radial(a+sweep*t*t+w*width*(1.6-.6*t),radius))
                              for d,w in [(-.009,-.7),(-.009,.7),(-.005,1),(.009,1),(.009,-1),(-.005,-1)]])
            pb.loft(rings,M.Rim,closed_ring=True,cap_ends=True,auto_angle=32)
        if offroad and pb.hi:
            y,z = radial(a,r_rim)
            pb.cyl((-.096,y,z),(-.105,y,z),.005,M.Alloy,segs=6)
    if pb.hi:
        outer = r_rim*.76
        pb.cyl((-.045,0,0),(-.029,0,0),outer-.006,M.DarkMetal,segs=32)
        for x in (-.049,-.030):
            pb.lathe_x((0,0,0),[(.077,x),(outer,x),(outer,x+.005),(.077,x+.005)],M.Steel,segs=32)
        for i in range(24):
            y,z = radial(math.tau*i/24,outer-.004)
            pb.cyl((-.044,y,z),(-.030,y,z),.0035,M.Steel,segs=4)
    return pb


def build_moto_wheel(lod, spoked=False, knobby=False):
    pb = PartBuilder(lod)
    r = MOTO_R_REF
    hw = MOTO_W_REF * 0.5
    r_rim = r * 0.67
    segs = 44 if pb.hi else (24 if pb.mid else 14)

    # Rounded motorcycle sport/enduro tire carcass
    pb.lathe_x((0, 0, 0), _tire_profile(r, r_rim, hw, moto=True), M.Rubber, segs=segs, auto_angle=52.0)

    if knobby and pb.mid:
        lug_n = 26 if pb.hi else 14
        for i in range(lug_n):
            a = 2.0 * math.pi * i / lug_n
            pb.box((0.0, math.cos(a) * (r - 0.0035), math.sin(a) * (r - 0.0035)),
                   (hw * 1.18, 0.008, 0.025), M.TireGroove, rot_deg=(math.degrees(a), 0, 0), bevel=0.0)

    # Contoured motorcycle alloy drop-center rim hoop
    hoop = [
        (r_rim + 0.008, -hw * 0.62),
        (r_rim - 0.010, -hw * 0.44),
        (r_rim - 0.016, 0.0),
        (r_rim - 0.010, hw * 0.44),
        (r_rim + 0.008, hw * 0.62),
        (r_rim - 0.006, hw * 0.62),
        (r_rim - 0.022, 0.0),
        (r_rim - 0.006, -hw * 0.62),
    ]
    pb.lathe_x((0, 0, 0), hoop, M.Rim, segs=segs, auto_angle=38.0)
    pb.cyl((-hw * 0.72, 0, 0), (hw * 0.72, 0, 0), 0.044, M.Gunmetal, segs=18 if pb.hi else 10)

    if pb.hi:
        for side in (-1,1):
            pb.lathe_x((0,0,0),[(r_rim+.022,side*hw*.84),(r_rim+.028,side*hw*.91),(r_rim+.032,side*hw*.91)],M.TireGroove,segs=segs)
    if lod == 2:
        for i in range(5):
            pb.cyl((0,0,0),(0,*radial(i*math.tau/5,r_rim-.014)),.011,M.Rim,segs=4)
        return pb

    if spoked:
        sp_n = 24 if pb.hi else 12
        for i in range(sp_n):
            a = 2.0 * math.pi * i / sp_n
            sx = 0.036 * (1 if i % 2 == 0 else -1)
            twist = 0.16 * (1 if i % 4 < 2 else -1)
            pb.cyl((sx, math.cos(a) * 0.038, math.sin(a) * 0.038),
                   (0.0, math.cos(a + twist) * (r_rim - 0.014), math.sin(a + twist) * (r_rim - 0.014)),
                   0.0028, M.Chrome, segs=5)
    else:
        # 5-Y-spoke Marchesini superbike cast alloy wheel
        for i in range(5):
            a = 2.0 * math.pi * i / 5.0
            for branch in (-0.17, 0.17):
                p0 = (0.0, math.cos(a) * 0.042, math.sin(a) * 0.042)
                pm = (0.0, math.cos(a) * (r_rim * 0.48), math.sin(a) * (r_rim * 0.48))
                p1 = (0.0, math.cos(a + branch) * (r_rim - 0.014), math.sin(a + branch) * (r_rim - 0.014))
                if branch < 0:
                    pb.cyl(p0, pm, 0.014, M.Rim, segs=6)
                pb.cyl(pm, p1, 0.010, M.Rim, segs=6)

    # Twin floating front/rear stainless wave brake rotors with gold carrier bobbins
    if pb.hi:
        for side in (-1.0, 1.0):
            dx = side * hw * 0.68
            r_disc = 0.152
            pb.lathe_x((0, 0, 0), [
                (r_disc * 0.62, dx - 0.003),
                (r_disc, dx - 0.003),
                (r_disc, dx + 0.003),
                (r_disc * 0.62, dx + 0.003),
            ], M.Steel, segs=32)
            for b in range(8):
                ba = 2.0 * math.pi * b / 8.0
                pb.cyl((dx - 0.004, math.cos(ba) * (r_disc * 0.60), math.sin(ba) * (r_disc * 0.60)),
                       (dx + 0.004, math.cos(ba) * (r_disc * 0.60), math.sin(ba) * (r_disc * 0.60)),
                       0.008, M.OhlinsGold, segs=8)
                pb.cyl((0.0, math.cos(ba) * 0.040, math.sin(ba) * 0.040),
                       (dx, math.cos(ba) * (r_disc * 0.58), math.sin(ba) * (r_disc * 0.58)),
                       0.006, M.DarkMetal, segs=6)
    return pb


def build_bike_wheel(lod, aero=False, knobby=False):
    pb = PartBuilder(lod)
    r = BIKE_R_REF
    hw = BIKE_W_REF * 0.5
    r_rim = r - BIKE_W_REF * 0.82
    segs = 48 if pb.hi else (26 if pb.mid else 14)

    # Tire torus
    tire_pts = []
    k = 12 if pb.hi else 8
    r_tube = (r - r_rim) * 0.52
    r_mid = r - r_tube
    for j in range(k + 1):
        a = 2.0 * math.pi * j / k
        tire_pts.append((r_mid + math.cos(a) * r_tube, math.sin(a) * hw))
    pb.lathe_x((0, 0, 0), tire_pts, M.Rubber, segs=segs, auto_angle=60.0)

    if knobby and pb.hi:
        for i in range(28):
            a = 2.0 * math.pi * i / 28.0
            s = 1.0 if i % 2 == 0 else -1.0
            pb.box((s * hw * 0.38, math.cos(a) * (r - 0.002), math.sin(a) * (r - 0.002)),
                   (hw * 0.72, 0.005, 0.014), M.TireGroove, rot_deg=(math.degrees(a), 0, 0), bevel=0.0)

    # Deep-section carbon aero rim OR classic box-section aluminum rim
    rim_depth = 0.036 if aero else 0.015
    rim_prof = [
        (r_rim + 0.003, -hw * 0.76),
        (r_rim - rim_depth, 0.0),
        (r_rim + 0.003, hw * 0.76),
        (r_rim + 0.003, -hw * 0.76),
    ]
    pb.lathe_x((0, 0, 0), rim_prof, M.Carbon if aero else M.Rim, segs=segs, auto_angle=38.0)
    pb.cyl((-0.036, 0, 0), (0.036, 0, 0), 0.016, M.Alloy, segs=14 if pb.hi else 8)
    for s in (-1.0, 1.0):
        pb.cyl((s * 0.028, 0, 0), (s * 0.033, 0, 0), 0.025, M.Alloy, segs=16 if pb.hi else 8)

    if pb.hi:
        pb.cyl((0,r_rim-rim_depth+.004,0),(0,r_rim-rim_depth-.023,0),.003,M.Chrome,segs=6)
    if lod == 2:
        for i in range(8):
            pb.cyl((0,0,0),(0,*radial(i*math.tau/8,r_rim-rim_depth+.003)),.003,M.Chrome,segs=3)
    if lod < 2:
        sp_n = (20 if aero else 28) if pb.hi else 14
        for i in range(sp_n):
            a = 2.0 * math.pi * i / sp_n
            sx = 0.030 * (1 if i % 2 == 0 else -1)
            cross = 0.19 * (1 if (i // 2) % 2 == 0 else -1)
            pb.cyl((sx, math.cos(a) * 0.023, math.sin(a) * 0.023),
                   (0.0, math.cos(a + cross) * (r_rim - rim_depth + 0.003), math.sin(a + cross) * (r_rim - rim_depth + 0.003)),
                   0.0016 if pb.hi else 0.0022, M.Chrome, segs=4)

    if pb.hi:
        # Open-spider 160mm stainless disc brake rotor (airy outer ring + 6 slim carrier arms instead of solid disc!)
        pb.lathe_x((0, 0, 0), [
            (0.058, -0.037),
            (0.078, -0.037),
            (0.078, -0.034),
            (0.058, -0.034),
        ], M.Steel, segs=24)
        for i in range(6):
            a = 2.0 * math.pi * i / 6.0
            pb.cyl((-0.033, math.cos(a) * 0.020, math.sin(a) * 0.020),
                   (-0.0355, math.cos(a + 0.25) * 0.060, math.sin(a + 0.25) * 0.060),
                   0.003, M.DarkMetal, segs=4)

    return pb


def build_brake_caliper(lod, kind="car"):
    """Brembo-style radial brake caliper (stationary on steering knuckle / fork / rear stay)."""
    pb = PartBuilder(lod)
    if lod == 2:
        # Tiny minimal placeholder so LOD2 always has >= 1 tri if queried alone
        pb.box((0.0, 0.06, -0.09), (0.02, 0.04, 0.03), M.DarkMetal, bevel=0.0)
        return pb
    if kind == "car":
        # Curved 4-piston Brembo racing red caliper hugging upper-rear rotor quadrant
        pb.box((0.0, 0.082, -0.112), (0.056, 0.132, 0.072), M.BremboRed, rot_deg=(-32, 0, 0), bevel=0.010, bevel_segs=2)
        if pb.hi:
            pb.box((0.0, 0.096, -0.125), (0.060, 0.042, 0.028), M.Alloy, rot_deg=(-32, 0, 0), bevel=0.004)
            for p in (-0.028, 0.028):
                pb.cyl((0.026, 0.082 + p * 0.6, -0.112 - p * 0.4), (0.032, 0.082 + p * 0.6, -0.112 - p * 0.4), 0.011, M.Steel, segs=10)
    elif kind == "moto":
        pb.box((-0.054, 0.068, -0.098), (0.042, 0.095, 0.056), M.OhlinsGold, rot_deg=(-30, 0, 0), bevel=0.008)
    else:
        pb.box((-0.038, 0.048, -0.058), (0.028, 0.054, 0.038), M.Gunmetal, rot_deg=(-30, 0, 0), bevel=0.005)
    return pb


def export_all_wheels(out_folder):
    clear_scene()
    groups = {
        "WheelStock8": [build_car_wheel(l, "stock8", offroad=False) for l in range(3)],
        "WheelSport5": [build_car_wheel(l, "sport5", offroad=False) for l in range(3)],
        "WheelMulti12": [build_car_wheel(l, "multi12", offroad=False) for l in range(3)],
        "WheelAero3": [build_car_wheel(l, "aero3", offroad=False) for l in range(3)],
        "WheelOffroad": [build_car_wheel(l, "stock8", offroad=True) for l in range(3)],
        "WheelHeavy": [build_car_wheel(l, "stock8", offroad=False, heavy=True) for l in range(3)],
        "WheelTractor": [build_car_wheel(l, "stock8", offroad=True, heavy=True) for l in range(3)],
        "WheelMotoCast": [build_moto_wheel(l, spoked=False, knobby=False) for l in range(3)],
        "WheelMotoSpoke": [build_moto_wheel(l, spoked=True, knobby=False) for l in range(3)],
        "WheelMotoDirt": [build_moto_wheel(l, spoked=True, knobby=True) for l in range(3)],
        "WheelBikeSpoke": [build_bike_wheel(l, aero=False, knobby=False) for l in range(3)],
        "WheelBikeMTB": [build_bike_wheel(l, aero=False, knobby=True) for l in range(3)],
        "WheelBikeAero": [build_bike_wheel(l, aero=True, knobby=False) for l in range(3)],
        "CaliperCar": [build_brake_caliper(l, "car") for l in range(3)],
        "CaliperMoto": [build_brake_caliper(l, "moto") for l in range(3)],
        "CaliperBike": [build_brake_caliper(l, "bike") for l in range(3)],
    }
    return evaluate_and_export_fbx(groups, f"{out_folder}/Wheels_Fleet.fbx", ao_dist=0.45, ground_ao=False)
