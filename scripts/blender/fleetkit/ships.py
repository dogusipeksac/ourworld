"""Blender 5.3 High-Craft 3D Maritime Fleet for GRIDROAM (Unified Nautical Art Standard).

Models all 8 realistic ships & boats with multi-station spline-lofted naval hulls, flared bows,
anti-fouling underbodies, flush waterline boot-topping stripes, planked teak/mahogany decks,
recessed glazed 3D wheelhouses & warm-lit cabins, brass portholes (lomboz), anchors & windlasses,
authentic rigging/sails/derricks, shielded port/starboard nav lamps, lifeboats/liferafts, and
26-ray BVHTree Ray-Cast Ambient Occlusion across strict 3-LOD mobile budgets:

  - Marine_Speedboat : 5.8m Riva/Chris-Craft luxury mahogany & gelcoat sport runabout
  - Marine_Skiff     : 4.9m Istanbul coastal fishing sandal w/ ribs, floor grating, oars & outboard
  - Marine_Sailboat  : 8.8m marina cruising sloop w/ battened 3D sails, pulpit, winches & binnacle
  - Marine_Trawler   : 14.4m Marmara/Black Sea commercial fishing gırgır trawler (bridge-safe <=7.45m)
  - Marine_Yacht     : 17.4m Italian flybridge luxury motor yacht w/ glazed hull portlights & nav lamps
  - Marine_Gulet     : 23.2m traditional Bodrum wooden 2-mast gulet schooner w/ lomboz & curved lounge
  - Marine_Ferry     : 27.2m iconic İstanbul Şehir Hatları ferry (bridge-safe <=7.52m, warm saloon glow)
  - Marine_Cargo     : 52.0m Bosphorus container coaster (clean native 3-LODs, zero decimation artifacts)

Coordinate convention (Unity local space):
  +X = Starboard (Right), +Y = Up (0.0 = Waterline), +Z = Bow (Forward).
"""
import math
from mathutils import Vector
from fk import (
    FIN_TRIM,
    M,
    MatSpec,
    PartBuilder,
    clear_scene,
    evaluate_and_export_fbx,
    lerp,
    smooth01,
)

# Marine-specific PBR Trim materials (encoded into Coachwork.shader vertex attributes — 0 extra draw calls!)
M_ANTIFOUL = MatSpec(FIN_TRIM, "#782019", metal=0.06, gloss=0.42)
M_NAVY = MatSpec(FIN_TRIM, "#172536", metal=0.20, gloss=0.68)
M_CREAM = MatSpec(FIN_TRIM, "#EFEBE0", metal=0.08, gloss=0.72)
M_TEAK = MatSpec(FIN_TRIM, "#98663B", metal=0.04, gloss=0.40)
M_TEAK_DARK = MatSpec(FIN_TRIM, "#6B4324", metal=0.04, gloss=0.38)
M_MAHOGANY = MatSpec(FIN_TRIM, "#5C2716", metal=0.08, gloss=0.80)
M_SAIL = MatSpec(FIN_TRIM, "#F4EFE2", metal=0.02, gloss=0.24)
M_SAIL_ACCENT = MatSpec(FIN_TRIM, "#263B52", metal=0.04, gloss=0.28)
M_ORANGE = MatSpec(FIN_TRIM, "#DF591C", metal=0.10, gloss=0.62)
M_FUNNEL_YELLOW = MatSpec(FIN_TRIM, "#E4A728", metal=0.16, gloss=0.72)
M_BRASS = MatSpec(FIN_TRIM, "#CFA03E", metal=0.92, gloss=0.86)
M_BRONZE = MatSpec(FIN_TRIM, "#8B6938", metal=0.86, gloss=0.66)
M_ROPE = MatSpec(FIN_TRIM, "#B8A074", metal=0.02, gloss=0.18)
M_NET_GREEN = MatSpec(FIN_TRIM, "#22684B", metal=0.03, gloss=0.26)
M_COOLER_BLUE = MatSpec(FIN_TRIM, "#2A6B94", metal=0.06, gloss=0.58)
M_FUEL_RED = MatSpec(FIN_TRIM, "#B8241C", metal=0.08, gloss=0.56)
M_CABIN_WARM = MatSpec(FIN_TRIM, "#FFE0A3", metal=0.04, gloss=0.42, emit=0.55, no_ao=True)
M_NAV_GREEN = MatSpec(FIN_TRIM, "#20EE68", metal=0.10, gloss=0.88, emit=0.85, no_ao=True)
M_NAV_RED = MatSpec(FIN_TRIM, "#F62B22", metal=0.10, gloss=0.88, emit=0.85, no_ao=True)

CONTAINER_MATS = [
    MatSpec(FIN_TRIM, "#AC3C28", metal=0.34, gloss=0.50),
    MatSpec(FIN_TRIM, "#225B7E", metal=0.34, gloss=0.50),
    MatSpec(FIN_TRIM, "#2C6B4B", metal=0.34, gloss=0.50),
    MatSpec(FIN_TRIM, "#C68E26", metal=0.34, gloss=0.50),
    MatSpec(FIN_TRIM, "#58606A", metal=0.38, gloss=0.50),
]

MARINE_STYLES = (
    "Speedboat",
    "Skiff",
    "Sailboat",
    "Trawler",
    "Yacht",
    "Gulet",
    "Ferry",
    "Cargo",
)


def _interp_stations(stations, n_sub=3):
    """Catmull-Rom upsampling of [(z, half_beam, deck_y, keel_y, flare), ...] naval hull stations."""
    m = len(stations)
    if m < 2 or n_sub <= 1:
        return [tuple(s) for s in stations]
    out = []
    for i in range(m - 1):
        p0 = stations[max(0, i - 1)]
        p1 = stations[i]
        p2 = stations[i + 1]
        p3 = stations[min(m - 1, i + 2)]
        for s in range(n_sub):
            t = s / float(n_sub)
            t2 = t * t
            t3 = t2 * t
            vals = []
            for k in range(len(p1)):
                v = 0.5 * (
                    2.0 * p1[k]
                    + (-p0[k] + p2[k]) * t
                    + (2.0 * p0[k] - 5.0 * p1[k] + 4.0 * p2[k] - p3[k]) * t2
                    + (-p0[k] + 3.0 * p1[k] - 3.0 * p2[k] + p3[k]) * t3
                )
                vals.append(v)
            vals[1] = max(0.02, vals[1])
            out.append(tuple(vals))
    out.append(tuple(stations[-1]))
    return out


def build_naval_hull(
    pb,
    stations,
    topside_mat,
    deck_mat=M_TEAK,
    lower_mat=M_ANTIFOUL,
    boot_mat=M_CREAM,
    gunwale_mat=M_TEAK,
    waterline_y=0.04,
    boot_h=0.14,
    bilge_exp=0.52,
    bulwark_h=0.18,
    open_cockpit=None,
    rub_rail_r=0.045,
    sub_override=None,
):
    """Builds a watertight multi-band 3D naval hull:
      - Lower anti-fouling hull (keel -> waterline)
      - Crisp waterline boot-topping band
      - Flared topsides (waterline -> sheer gunwale) + optional raised bulwark
      - Cambered weather deck (or recessed open cockpit tub!)
      - Closed transom stern & sharp stem post
    stations: list of (z, half_beam, sheer_y, keel_y, bow_flare) from stern (-Z) to bow (+Z).
    """
    if sub_override is not None:
        sub = sub_override[0 if pb.hi else (1 if pb.mid else 2)]
    else:
        sub = 3 if pb.hi else (2 if pb.mid else 1)
    st = _interp_stations(stations, sub)

    def section_pt(s_row, side, u):
        """u in [0=keel .. 1=sheer]."""
        z, hb, sy, ky, fl = s_row
        shape = (math.sin(min(1.0, u) * math.pi * 0.5) ** bilge_exp)
        flare_push = fl * (max(0.0, u - 0.55) / 0.45) ** 1.6
        x = side * hb * (shape + flare_push)
        y = lerp(ky, sy, u)
        z_rake = z + (fl * 0.45 * (u - 0.5) if z > stations[-2][0] else 0.0)
        return Vector((x, y, z_rake))

    def u_at_y(s_row, y_target):
        _, _, sy, ky, _ = s_row
        span = max(0.05, sy - ky)
        return max(0.04, min(0.92, (y_target - ky) / span))

    # Build Port (-X) and Starboard (+X) multi-band hull skins
    for side in (-1.0, 1.0):
        low_rings = []
        boot_rings = []
        top_rings = []
        gunwale_pts = []

        for s_row in st:
            u_wl = u_at_y(s_row, waterline_y)
            u_bt = max(u_wl + 0.03, u_at_y(s_row, waterline_y + boot_h))

            if pb.hi:
                low_u = [0.0, u_wl * 0.38, u_wl * 0.74, u_wl]
                top_u = [u_bt, lerp(u_bt, 1.0, 0.35), lerp(u_bt, 1.0, 0.70), 1.0]
            elif pb.mid:
                low_u = [0.0, u_wl * 0.5, u_wl]
                top_u = [u_bt, lerp(u_bt, 1.0, 0.5), 1.0]
            else:
                low_u = [0.0, u_wl]
                top_u = [u_bt, 1.0]

            low_rings.append([section_pt(s_row, side, u) for u in low_u])
            boot_rings.append([section_pt(s_row, side, u_wl), section_pt(s_row, side, u_bt)])
            top_rings.append([section_pt(s_row, side, u) for u in top_u])
            gunwale_pts.append(section_pt(s_row, side, 1.0))

        pb.loft(low_rings, lower_mat, auto_angle=52.0, outward_hint=(side, -0.35, 0.0))
        pb.loft(boot_rings, boot_mat, auto_angle=52.0, outward_hint=(side, -0.05, 0.0))
        pb.loft(top_rings, topside_mat, auto_angle=52.0, outward_hint=(side, 0.08, 0.0))

        if rub_rail_r > 0.0 and pb.mid:
            pb.tube(gunwale_pts, rub_rail_r, gunwale_mat, segs=6 if pb.hi else 5, smooth_path=False)

    # Close both ends with exactly the same stations as the side skins.
    for row,normal in [(st[0],-1),(st[-1],1)]:
        wl = u_at_y(row,waterline_y)
        boot = max(wl+.03,u_at_y(row,waterline_y+boot_h))
        for start,end,mat in [(0,wl,lower_mat),(wl,boot,boot_mat),(boot,1,topside_mat)]:
            samples = [0,1]
            if mat is not boot_mat:
                samples = ([0,.38,.74,1] if start==0 else [0,.35,.70,1]) if pb.hi else ([0,.5,1] if pb.mid else samples)
            pb.loft([[section_pt(row,side,lerp(start,end,t)) for side in (-1,1)] for t in samples],
                    mat,outward_hint=(0,0,normal))

    # Weather Deck / Recessed Open Cockpit Sole
    deck_rings = []
    for s_row in st:
        z = s_row[0]
        p_l = section_pt(s_row, -1.0, 1.0)
        p_r = section_pt(s_row, 1.0, 1.0)
        in_cockpit = open_cockpit is not None and (open_cockpit[0] <= z <= open_cockpit[1])
        drop = open_cockpit[2] if in_cockpit else bulwark_h
        camber = 0.0 if in_cockpit else min(0.09, s_row[1] * 0.025)
        u_deck = u_at_y(s_row, p_l.y - drop)
        p_in_l = section_pt(s_row, -1.0, u_deck)
        p_in_r = section_pt(s_row, 1.0, u_deck)
        w_in = 0.80 if in_cockpit else 0.92
        deck_rings.append([
            p_l,
            Vector((p_in_l.x * w_in, p_l.y - drop, p_l.z)),
            Vector((0.0, p_l.y - drop + camber, p_l.z)),
            Vector((p_in_r.x * w_in, p_r.y - drop, p_r.z)),
            p_r,
        ])
    pb.loft(deck_rings, deck_mat, auto_angle=44.0, outward_hint=(0.0, 1.0, 0.0))


    length = st[-1][0]-st[0][0]
    if pb.hi:
        # Caulking follows camber and cockpit depth. Keep a clear margin at the gunwale.
        for index in (1,3):
            for j in range(1,7):
                path = [row[2].lerp(row[index], j/7)+Vector((0,.002,0)) for row in deck_rings]
                pb.tube(path,min(.009,.002+length*.00016),M_TEAK_DARK if deck_mat!=M_TEAK_DARK else M_TEAK,
                        segs=3,smooth_path=False)
        for side in (1,-1):
            for fraction in (.15,.76):
                row = deck_rings[int(fraction*(len(st)-1))]
                _add_cleat(pb,row[2].lerp(row[1 if side<0 else 3],.94),scale=min(1.65,length*.095))
        # Split windlass with a central chain gypsy.
        pos = deck_rings[-3][2]
        scale = min(2,length*.078)
        pb.cyl(pos-Vector((0,.035,0)),pos+Vector((0,.12*scale,0)),.095*scale,M.DarkMetal,segs=10)
        for side in (-1,1):
            for x,r in [(.066,.082),(.115,.108)]:
                pb.cyl(pos+Vector((side*x,.113,0))*scale,pos+Vector((side*(x+.055),.113,0))*scale,
                       r*scale,M.Chrome if x>.1 else M_BRASS,segs=10)
        if length<10:
            _add_lifebuoy(pb,deck_rings[len(st)//3][0]+Vector((-.04,-.14,0)),radius=.155)
        elif length>14:
            if length>30 or 15<length<20:
                for sign in (-1,1):
                    _add_lifebuoy(pb,deck_rings[len(st)//3][0 if sign<0 else 4]+Vector((sign*.05,-.24,0)),radius=.23)
            for side in (-1,1):
                rail=[row[0 if side<0 else 4] for row in deck_rings[-6:-1]]
                _add_stanchion_railing(pb,rail,.68,M.Chrome,post_every=2)


def _add_propeller_and_rudder(pb, pos, r_prop=0.28, rudder_h=0.65, twin=False):
    """Adds bronze marine propeller(s), shaft(s) & rudder blade(s) under the stern."""
    if not pb.mid:
        return
    xs = (-pos[0], pos[0]) if twin else (0.0,)
    for x in xs:
        p = Vector((x, pos[1], pos[2]))
        pb.cyl(p + Vector((0, 0.12, 0.55)), p, r_prop * 0.18, M_BRONZE, segs=6)
        if pb.hi:
            for i in range(4):
                a = math.degrees(2.0 * math.pi * i / 4.0)
                rad = math.radians(a)
                bp = p + Vector((math.cos(rad) * r_prop * 0.55, math.sin(rad) * r_prop * 0.55, -0.02))
                pb.box(bp, (r_prop * 0.85, r_prop * 0.34, 0.025), M_BRASS, rot_deg=(0, 22, a), bevel=0.004)
        if rudder_h < .3:
            # Steerable lower units carry a skeg directly below the gearcase.
            pb.box(p+Vector((0,-.085,.102)),(.032,.18,.135),M.Gunmetal,bevel=.005)
            continue
        pb.cyl(p+Vector((0,0,-.28)),p+Vector((0,-p.y+.15,-.28)),.042,M_BRONZE,segs=6)
        pb.box(p + Vector((0, 0.05, -0.28)), (0.05, rudder_h, rudder_h * 0.58), M_ANTIFOUL, bevel=0.008)


def _add_ships_wheel(pb, center, radius=0.28, tilt_deg=24.0, wooden=True):
    """3D spoked captain's helm wheel (wooden with brass hub or stainless sport wheel)."""
    if not pb.mid:
        return
    c = Vector(center)
    rim_mat = M_MAHOGANY if wooden else M.Chrome
    hub_mat = M_BRASS if wooden else M.SatinBlack
    tilt = math.radians(tilt_deg)
    pts = []
    n = 14 if pb.hi else 8
    for i in range(n):
        a = 2.0 * math.pi * i / float(n)
        dx = math.sin(a) * radius
        dy = math.cos(a) * radius
        pts.append(c + Vector((dx, dy * math.cos(tilt), dy * math.sin(tilt))))
    pb.tube(pts, radius * 0.085, rim_mat, segs=6, closed=True, smooth_path=False)
    pb.cyl(c - Vector((0, 0.04, 0.08)), c + Vector((0, 0.01, 0.02)), radius * 0.22, hub_mat, segs=8)
    if pb.hi:
        spokes = 6 if wooden else 3
        for i in range(spokes):
            a = 2.0 * math.pi * i / float(spokes)
            r_end = radius * (1.22 if wooden else 0.96)
            dx = math.sin(a) * r_end
            dy = math.cos(a) * r_end
            pb.cyl(c, c + Vector((dx, dy * math.cos(tilt), dy * math.sin(tilt))), radius * 0.045, rim_mat, segs=5)


def _add_lifebuoy(pb, center, radius=0.28, face_x=True):
    """Classic orange SOLAS lifebuoy ring mounted on deckhouses/railings."""
    if not pb.hi:
        return
    c = Vector(center)
    pts = []
    for i in range(10):
        a = 2.0 * math.pi * i / 10.0
        if face_x:
            pts.append(c + Vector((0.0, math.cos(a) * radius, math.sin(a) * radius)))
        else:
            pts.append(c + Vector((math.sin(a) * radius, math.cos(a) * radius, 0.0)))
    pb.tube(pts, radius * 0.23, M_ORANGE, segs=5, closed=True, smooth_path=False)


def _add_nav_lamp_pair(pb, x_abs, y, z, scale=1.0, hood_mat=M.SatinBlack):
    """Realistic shielded port (red) & starboard (green) maritime navigation light housings."""
    if not pb.mid:
        return
    w = 0.11 * scale
    h = 0.16 * scale
    d = 0.18 * scale
    for s, lens_mat in ((-1.0, M_NAV_RED), (1.0, M_NAV_GREEN)):
        # Shielded dark housing box (open forward & outboard!)
        pb.box((s * x_abs, y, z - d * 0.12), (w, h, d), hood_mat, bevel=0.008 * scale if pb.hi else 0.0)
        # Crisp glowing maritime Fresnel lens
        pb.box((s * (x_abs + w * 0.26), y, z + d * 0.24), (w * 0.72, h * 0.68, d * 0.62), lens_mat, bevel=0.005 * scale if pb.hi else 0.0)


def _add_porthole(pb, x, y, z, radius=0.14, warm_lit=True):
    """Brass-ringed circular marine porthole (lomboz) with recessed warm cabin glass."""
    if not pb.mid:
        return
    s = 1.0 if x >= 0.0 else -1.0
    pb.cyl((x - s * 0.02, y, z), (x + s * 0.035, y, z), radius, M_BRASS, segs=10 if pb.hi else 6)
    pb.cyl((x - s * 0.01, y, z), (x + s * 0.042, y, z), radius * 0.72, M_CABIN_WARM if warm_lit else M.SatinBlack, segs=10 if pb.hi else 6)


def _add_anchor_hawse(pb, x_abs, y, z, scale=1.0):
    """Recessed steel hawsepipe + stockless marine anchor flukes on port & starboard bow."""
    if not pb.mid:
        return
    for s in (-1.0, 1.0):
        pb.cyl((s * (x_abs - 0.04), y, z), (s * (x_abs + 0.05), y, z), 0.14 * scale, M.DarkMetal, segs=8 if pb.hi else 6)
        pb.box((s * (x_abs + 0.06), y - 0.18 * scale, z), (0.09 * scale, 0.42 * scale, 0.16 * scale), M.Gunmetal, rot_deg=(10, 0, -8 * s), bevel=0.008 * scale if pb.hi else 0.0)
        if pb.hi:
            pb.box((s * (x_abs + 0.08), y - 0.36 * scale, z), (0.11 * scale, 0.14 * scale, 0.42 * scale), M.Gunmetal, rot_deg=(0, 0, -10 * s), bevel=0.008 * scale)


def _add_cleat(pb, pos, yaw_deg=0.0, scale=1.0, mat=M.Chrome):
    """Nautical horn mooring cleat."""
    if not pb.hi:
        return
    c = Vector(pos)
    pb.box(c + Vector((0, 0.025 * scale, 0)), (0.05 * scale, 0.05 * scale, 0.10 * scale), mat, rot_deg=(0, yaw_deg, 0), bevel=0.004 * scale)
    pb.box(c + Vector((0, 0.062 * scale, 0)), (0.04 * scale, 0.03 * scale, 0.28 * scale), mat, rot_deg=(0, yaw_deg, 0), bevel=0.005 * scale)


def _add_stanchion_railing(pb, pts_3d, height=0.88, mat=M.Chrome, post_every=1):
    """Deck safety railing with top handrail, mid-wire & vertical stanchion posts."""
    if not pb.mid or len(pts_3d) < 2:
        return
    vecs = [Vector(p) for p in pts_3d]
    top_pts = [v + Vector((0, height, 0)) for v in vecs]
    pb.tube(top_pts, 0.020, mat, segs=5, smooth_path=False)
    if pb.hi:
        mid_pts = [v + Vector((0, height * 0.52, 0)) for v in vecs]
        pb.tube(mid_pts, 0.011, mat, segs=4, smooth_path=False)
    for i, v in enumerate(vecs):
        if i % post_every == 0 or i == len(vecs) - 1:
            pb.cyl(v, v + Vector((0, height, 0)), 0.016, mat, segs=5)


def _build_glazed_deckhouse(
    pb,
    hw,
    z0,
    z1,
    y0,
    y1,
    wall_mat,
    roof_mat=None,
    rake_front=0.35,
    win_y=(0.42, 0.84),
    mullions=4,
    open_back=False,
    warm_interior=False,
):
    """Builds a 3D marine deckhouse / bridge with solid lower coaming, upper header, corner mullions,
    overhanging roof brow, optional recessed warm cabin glow strip, and semi-transparent M.Glass windows!"""
    rmat = roof_mat or wall_mat
    wy0 = lerp(y0, y1, win_y[0])
    wy1 = lerp(y0, y1, win_y[1])

    def z_at_y(z_base, is_front, y):
        if not is_front:
            return z_base
        t = (y - y0) / max(0.05, y1 - y0)
        return z_base - rake_front * t

    for s in (-1.0, 1.0):
        pb.loft([
            [Vector((s * hw, y0, z0)), Vector((s * hw, y0, z_at_y(z1, True, y0)))],
            [Vector((s * hw, wy0, z0)), Vector((s * hw, wy0, z_at_y(z1, True, wy0)))],
        ], wall_mat, outward_hint=(s, 0.0, 0.0))
        pb.loft([
            [Vector((s * hw, wy1, z0)), Vector((s * hw, wy1, z_at_y(z1, True, wy1)))],
            [Vector((s * hw, y1, z0)), Vector((s * hw, y1, z_at_y(z1, True, y1)))],
        ], wall_mat, outward_hint=(s, 0.0, 0.0))
        inset = s * 0.025
        pb.loft([
            [Vector((s * hw - inset, wy0, z0 + 0.14)), Vector((s * hw - inset, wy0, z_at_y(z1, True, wy0) - 0.14))],
            [Vector((s * hw - inset, wy1, z0 + 0.14)), Vector((s * hw - inset, wy1, z_at_y(z1, True, wy1) - 0.14))],
        ], M.Glass, outward_hint=(s, 0.0, 0.0))
        n_m = mullions if pb.mid else 1
        for k in range(n_m + 1):
            tk = k / float(max(1, n_m))
            zb = lerp(z0 + 0.07, z_at_y(z1, True, wy0) - 0.07, tk)
            zt = lerp(z0 + 0.07, z_at_y(z1, True, wy1) - 0.07, tk)
            w_post = 0.16 if (k == 0 or k == n_m) else 0.075
            pb.box((s * hw, (wy0 + wy1) * 0.5, (zb + zt) * 0.5),
                   (0.06, math.hypot(wy1-wy0,zt-zb)+.04, w_post), wall_mat,
                   rot_deg=(math.degrees(math.atan2(zt - zb, wy1 - wy0)), 0, 0), bevel=0.0)

    # Front Bridge / Saloon Wall (+Z)
    zf0, zf_w0, zf_w1, zf1 = z1, z_at_y(z1, True, wy0), z_at_y(z1, True, wy1), z_at_y(z1, True, y1)
    pb.loft([[Vector((-hw, y0, zf0)), Vector((hw, y0, zf0))], [Vector((-hw, wy0, zf_w0)), Vector((hw, wy0, zf_w0))]],
            wall_mat, outward_hint=(0.0, 0.1, 1.0))
    pb.loft([[Vector((-hw, wy1, zf_w1)), Vector((hw, wy1, zf_w1))], [Vector((-hw, y1, zf1)), Vector((hw, y1, zf1))]],
            wall_mat, outward_hint=(0.0, 0.1, 1.0))
    pb.loft([
        [Vector((-hw, wy0, zf_w0)), Vector((hw, wy0, zf_w0))],
        [Vector((-hw, wy1, zf_w1)), Vector((hw, wy1, zf_w1))],
    ], M.Glass, outward_hint=(0.0, 0.15, 1.0))
    if pb.mid:
        for fx in (-hw + 0.07, -hw * 0.33, hw * 0.33, hw - 0.07):
            pb.cyl((fx, wy0, zf_w0), (fx, wy1, zf_w1), 0.032, wall_mat, segs=5)

    # Aft Bulkhead Wall (-Z)
    if not open_back:
        pb.loft([[Vector((-hw, y0, z0)), Vector((hw, y0, z0))], [Vector((-hw, wy0, z0)), Vector((hw, wy0, z0))]],
                wall_mat, outward_hint=(0.0, 0.0, -1.0))
        pb.loft([[Vector((-hw, wy1, z0)), Vector((hw, wy1, z0))], [Vector((-hw, y1, z0)), Vector((hw, y1, z0))]],
                wall_mat, outward_hint=(0.0, 0.0, -1.0))
        pb.loft([
            [Vector((-hw, wy0, z0)), Vector((hw, wy0, z0))],
            [Vector((-hw, wy1, z0)), Vector((hw, wy1, z0))],
        ], M.Glass, outward_hint=(0.0, 0.0, -1.0))

    # Recessed Warm Interior Ceiling Light Core (visible through M.Glass at night without overpowering daylight!)
    if warm_interior and pb.mid:
        inner_hw = max(0.25, hw - 0.24)
        inner_z0 = z0 + 0.35
        inner_z1 = min(zf_w0, zf_w1) - 0.35
        if inner_z1 > inner_z0 + 0.3:
            pb.box((0.0, y1-.054, (inner_z0 + inner_z1) * 0.5),
                   (inner_hw * .28, 0.055, inner_z1 - inner_z0), M_CABIN_WARM, bevel=0.0)
            pb.box((0.0, y0-.035, (inner_z0 + inner_z1) * 0.5),
                   (hw*2, 0.08, inner_z1 - inner_z0+.68), M_TEAK_DARK, bevel=0.0)

    # Overhanging Cambered Roof Cap with Sun-Visor Brow
    over = 0.16
    pb.box((0.0, y1 + 0.055, (z0 - over + zf1 + over * 1.4) * 0.5),
           ((hw + over) * 2.0, 0.11, (zf1 + over * 1.4) - (z0 - over)),
           rmat, bevel=0.024 if pb.mid else 0.0)


# ==============================================================================
# 1. MARINE_SPEEDBOAT (5.8m Riva Aquarama / Chris-Craft Sport Runabout)
# ==============================================================================

def _bridge(pb,x,y,z,floor,wood=False):
    if not pb.mid:
        return
    leather = M.LeatherBrown if wood else M.LeatherBlack
    seat_z = z-.67
    pb.cyl((x,floor-.05,seat_z),(x,y-.29,seat_z),.078,M.Steel,segs=10)
    pb.box((x,y-.252,seat_z),(.51,.103,.48),leather,bevel=.03)
    pb.box((x,y+.014,seat_z-.216),(.49,.54,.12),leather,rot_deg=(-9,0,0),bevel=.032)
    pb.cyl((x,y,z),(x,y-.07,z+.33),.048,M_BRASS if wood else M.Gunmetal,segs=8)
    pb.box((x,y-.12,z+.33),(1.31,.17,.31),M_MAHOGANY if wood else M.DarkMetal,bevel=.015)
    pb.box((x,(floor+y-.17)/2,z+.35),(.68,y-floor-.13,.28),M_NAVY,bevel=.01)
    for side in (-1,1):
        pb.box((x+side*.233,y-.067,seat_z),(.065,.062,.43),leather,bevel=.015)
        pb.cyl((x+side*.233,y-.26,seat_z),(x+side*.233,y-.07,seat_z),.018,M.Alloy,segs=6)
        # Throttle and reversing lever on quadrant.
        tx=x+.49+side*.045
        pb.cyl((tx,y-.056,z+.214),(tx,y+.112,z+.115),.012,M.Chrome,segs=6)
        pb.cyl((tx-.032,y+.112,z+.115),(tx+.032,y+.112,z+.115),.023,M.BremboRed if side>0 else M.SatinBlack,segs=8)
    cx=x-.422
    pb.box((cx,y+.085,z+.24),(.363,.26,.074),M.SatinBlack,bevel=.012)
    pb.box((cx,y+.085,z+.201),(.318,.218,.009),M.IntScreenBase,bevel=0)
    if pb.hi:
        for r in (.045,.088):
            pb.tube([(cx+r*math.sin(i*math.pi/8),y+.085+r*math.cos(i*math.pi/8),z+.194)
                     for i in range(16)],.003,M_NAV_GREEN,segs=3,closed=True,smooth_path=False)
        pb.cyl((cx,y+.085,z+.193),(cx+.055,y+.15,z+.193),.004,M.DashGlow,segs=4)
        for j in range(6):
            pb.box((cx-.125+j*.05,y-.012,z+.19),(.026,.009,.009),M_CABIN_WARM,bevel=0)


def _salon(pb,y,z,leather):
    if not pb.mid:
        return
    for sign in (-1,1):
        pb.box((sign*1.21,y+.21,z),(.62,.4,2.54),leather,bevel=.045)
        pb.box((sign*1.49,y+.64,z),(.16,.58,2.54),leather,bevel=.036)
        if pb.hi:
            for i in (-1,0,1):
                pb.box((sign*1.14,y+.43,z+i*.819),(.55,.1,.80),leather,bevel=.028)
    pb.box((.71,y+.24,z-1.02),(.55,.43,.51),leather,bevel=.03)
    pb.box((0,y+.62,z),(.87,.074,1.54),M_TEAK,bevel=.022)
    for offset in (-.51,.51):
        pb.cyl((0,y-.05,z+offset),(0,y+.61,z+offset),.055,M.Chrome,segs=8)


def build_speedboat(lod):
    pb = PartBuilder(lod)
    stations = [
        (-2.75, 0.86, 0.58, -0.26, 0.02),
        (-1.60, 1.04, 0.58, -0.34, 0.03),
        (-0.20, 1.08, 0.62, -0.36, 0.05),
        (1.15,  0.94, 0.68, -0.32, 0.09),
        (2.15,  0.54, 0.75, -0.20, 0.14),
        (2.90,  0.04, 0.84, -0.02, 0.16),
    ]
    build_naval_hull(
        pb, stations, topside_mat=M.Paint, deck_mat=M_MAHOGANY, lower_mat=M_ANTIFOUL,
        boot_mat=M_CREAM, gunwale_mat=M.Chrome, waterline_y=0.02, boot_h=0.09,
        bilge_exp=0.68, bulwark_h=0.05, open_cockpit=(-1.75, 0.85, 0.38), rub_rail_r=0.028,
    )
    # Bow docking headlamp (M.Head) & transom stern running lamp (M.Tail) + Riva Chrome Cutwater & King-Plank
    pb.box((0.0, 0.86, 2.80), (0.09, 0.05, 0.11), M.Head, bevel=0.008 if pb.mid else 0.0)
    pb.box((0.52, 0.62, -2.74), (0.08, 0.05, 0.07), M.Tail, bevel=0.008 if pb.mid else 0.0)
    if pb.mid:
        pb.box((0.0, 0.73, 1.88), (0.075, 0.025, 1.92), M_CREAM, rot_deg=(-4.5, 0, 0), bevel=0.004)
        for sx in (-0.28, 0.28):
            pb.box((sx, 0.71, 1.72), (0.022, 0.018, 1.65), M_CREAM, rot_deg=(-4.5, 0, 0), bevel=0.0)
        pb.cyl((0.0, 0.85, 2.68), (0.0, 0.85, 2.78), 0.035, M.Chrome, segs=8)
        _add_nav_lamp_pair(pb, 0.055, 0.87, 2.62, scale=0.45, hood_mat=M.Chrome)
        _add_cleat(pb, (0.0, 0.79, 2.40), yaw_deg=0.0, scale=0.75)
        for s in (-1.0, 1.0):
            _add_cleat(pb, (s * 0.86, 0.60, -2.42), yaw_deg=0.0, scale=0.75)
        # Chrome stern ski-tow eye
        pb.cyl((0.0, 0.60, -2.68), (0.0, 0.74, -2.68), 0.016, M.Chrome, segs=6)

    # Frameless Curved Wraparound Glass Sport Windshield + Chrome Frame
    ws_nx = 10 if pb.hi else (6 if pb.mid else 4)
    ws_rings = []
    for h in (0.0, 0.5, 1.0) if pb.hi else (0.0, 1.0):
        row = []
        for i in range(ws_nx + 1):
            xn = -1.0 + 2.0 * i / float(ws_nx)
            u = abs(xn)
            x = xn * lerp(0.92, 0.82, h)
            z = 0.88 - 0.52 * (u ** 2.2) - 0.24 * h
            y = 0.62 + 0.31 * h + 0.03 * (1.0 - u * u)
            row.append(Vector((x, y, z)))
        ws_rings.append(row)
    pb.loft(ws_rings, M.Glass, auto_angle=50.0, outward_hint=(0.0, 0.4, 1.0))
    if pb.mid:
        pb.tube(ws_rings[-1], 0.015, M.Chrome, segs=6, smooth_path=False)

    # Cockpit Dashboard, Glowing Marine Gauges, 3D Steering Wheel & Bolstered Leather Seats + Aft Sunpad
    pb.box((0.0, 0.54, 0.68), (1.48, 0.18, 0.32), M_MAHOGANY, bevel=0.020 if pb.mid else 0.0)
    if pb.mid:
        for hx in (-.47,-.36,-.25):
            pb.cyl((hx,.58,.525),(hx,.58,.493),.046,M.Chrome,segs=14)
            pb.cyl((hx,.58,.494),(hx,.58,.489),.038,M.IntPianoBlack,segs=14)
            pb.cyl((hx,.58,.488),(hx+.013,.605,.488),.003,M_CABIN_WARM,segs=4)
        pb.cyl((-.36,.56,.44),(-.36,.535,.545),.031,M.Chrome,segs=8)
        pb.cyl((-.06,.59,.57),(-.06,.70,.452),.011,M.Chrome,segs=8)
        pb.box((-.06,.70,.452),(.078,.035,.033),M.LeatherBrown,bevel=.009)
        pb.box((0,.49,-1.19),(1.34,.28,.115),M_CREAM,bevel=.03)
        for side in (-1,1):
            pb.box((side*.608,.43,-.65),(.175,.24,.68),M_CREAM,bevel=.035)
        _add_ships_wheel(pb, (-0.36, 0.56, 0.44), radius=0.17, tilt_deg=26.0, wooden=False)
        for s in (-1.0, 1.0):
            pb.box((s * 0.38, 0.34, 0.05), (0.50, 0.14, 0.48), M_CREAM, bevel=0.026)
            pb.box((s * 0.38, 0.56, -0.16), (0.48, 0.38, 0.13), M_CREAM, rot_deg=(-12, 0, 0), bevel=0.026)
            pb.box((s * 0.38, 0.52, -0.18), (0.38, 0.18, 0.04), M_MAHOGANY, rot_deg=(-12, 0, 0), bevel=0.008)
        pb.box((0.0, 0.35, -0.98), (1.36, 0.14, 0.48), M_CREAM, bevel=0.026)
        pb.box((0.0, 0.60, -2.05), (1.48, 0.12, 1.15), M_CREAM, bevel=0.030)

    # Sculpted Sterndrive Unit & Twin Chrome Transom Exhausts
    pb.box((0.0, 0.36, -2.92), (0.40, 0.52, 0.44), M.SatinBlack, bevel=0.028 if pb.mid else 0.0)
    pb.box((0.0, -0.08, -2.90), (0.14, 0.52, 0.30), M.Gunmetal, bevel=0.012 if pb.mid else 0.0)
    if pb.hi:
        for sx in (-0.42, 0.42):
            pb.cyl((sx, 0.24, -2.72), (sx, 0.24, -2.84), 0.048, M.Chrome, segs=8)
    _add_propeller_and_rudder(pb, (0.0, -0.24, -3.02), r_prop=0.16, rudder_h=0.28)
    return pb


# ==============================================================================
# 2. MARINE_SKIFF (4.9m Authentic Turkish Coastal Fishing Sandal)
# ==============================================================================

def build_skiff(lod):
    pb = PartBuilder(lod)
    stations = [
        (-2.30, 0.68, 0.54, -0.20, 0.03),
        (-1.20, 0.90, 0.50, -0.28, 0.06),
        (0.20,  0.94, 0.52, -0.30, 0.08),
        (1.40,  0.66, 0.60, -0.22, 0.12),
        (2.45,  0.04, 0.74, -0.02, 0.16),
    ]
    build_naval_hull(
        pb, stations, topside_mat=M.Paint, deck_mat=M_TEAK, lower_mat=M_ANTIFOUL,
        boot_mat=M_CREAM, gunwale_mat=M_TEAK_DARK, waterline_y=0.01, boot_h=0.085,
        bilge_exp=0.58, bulwark_h=0.04, open_cockpit=(-2.05, 1.50, 0.35), rub_rail_r=0.032,
    )

    # Sculpted Bow Foredeck Locker + Brass Mooring Cleat + Coiled Hemp Painter Rope!
    pb.box((0.0, 0.58, 1.88), (0.92, 0.12, 0.94), M_TEAK, taper_front=0.14, rot_deg=(-5.0, 0, 0), bevel=0.014 if pb.mid else 0.0)
    pb.box((0.0, 0.42, 1.44), (1.02, 0.32, 0.06), M_CREAM, bevel=0.008 if pb.mid else 0.0)  # Locker hatch face
    # Neat curved acrylic bow compass windscreen visor (M.Glass — replaces floating glass square!)
    pb.box((0.0, 0.68, 1.56), (0.48, 0.12, 0.025), M.Glass, rot_deg=(-28.0, 0, 0), bevel=0.0)
    if pb.mid:
        _add_cleat(pb, (0.0, 0.65, 2.08), yaw_deg=0.0, scale=0.80, mat=M_BRASS)
        # Coiled hemp bow line on foredeck (lean mobile torus!)
        if pb.hi:
            pts = [Vector((-0.14 + math.cos(2 * math.pi * k / 8) * 0.14, 0.655, 1.80 + math.sin(2 * math.pi * k / 8) * 0.14)) for k in range(8)]
            pb.tube(pts, 0.022, M_ROPE, segs=4, closed=True, smooth_path=False)

    # Internal Wooden Hull Ribs (Kaburga) & Slatted Floorboard Grating (Farş Tahtası)!
    if pb.mid:
        for rz, rw in ((-1.75, 0.68), (-1.10, 0.80), (-0.45, 0.84), (0.20, 0.84), (0.85, 0.72)):
            for s in (-1.0, 1.0):
                pb.box((s * rw * 0.90, 0.31, rz), (0.045, 0.30, 0.042), M_TEAK_DARK, rot_deg=(0, 0, -14 * s), bevel=0.0)
        # Slatted teak floorboard grating along cockpit sole
        n_slats = 5 if pb.hi else 3
        for si in range(n_slats):
            sx = lerp(-0.42, 0.42, si / float(max(1, n_slats - 1)))
            pb.box((sx, 0.185, -0.25), (0.095, 0.022, 2.95), M_TEAK_DARK, bevel=0.0)

    if pb.hi:
        # Overlapping plank laps follow the same frames as the topsides.
        for side in (-1,1):
            for h in (.52,.69,.86):
                points=[]
                for z,w,sy,ky,flare in _interp_stations(stations,3):
                    u=(sy*h-ky)/(sy-ky)
                    x=w*(math.sin(u*math.pi/2)**.58+flare*(max(0,u-.55)/.45)**1.6)
                    points.append((side*x,sy*h,z))
                pb.tube(points,.011,M_TEAK_DARK,segs=4,smooth_path=False)
    # 3 Cambered Teak Thwart Benches with Side Knees + Oarlocks (Iskarmoz) + Contoured Wooden Oars
    for bz, bw in ((-1.42, 1.24), (-0.22, 1.48), (0.90, 1.18)):
        pb.box((0.0, 0.40, bz), (bw, 0.055, 0.31), M_TEAK, bevel=0.008 if pb.hi else 0.0)
        if pb.hi:
            for s in (-1.0, 1.0):
                pb.box((s * (bw * 0.48), 0.34, bz), (0.10, 0.10, 0.06), M_TEAK_DARK, bevel=0.0)
    if pb.mid:
        for s in (-1.0, 1.0):
            # Bronze oarlock socket & horns (ıskarmoz)
            pb.cyl((s * 0.90, 0.49, 0.06), (s * 0.90, 0.59, 0.06), 0.016, M_BRASS, segs=6)
            # Stowed wooden oars with shaped flat blades
            pb.cyl((s * 0.68, 0.46, -1.25), (s * 0.50, 0.51, 1.08), 0.022, M_TEAK, segs=6)
            pb.box((s * 0.48, 0.52, 1.26), (0.125, 0.018, 0.48), M_CREAM, rot_deg=(-3, -5 * s, 0), bevel=0.004)
            # Angled stainless fishing rod holders
            pb.cyl((s * 0.78, 0.42, -0.78), (s * 0.88, 0.72, -0.92), 0.024, M.Chrome, segs=6)
        # Insulated Coastal Fish Cooler Box (mid-forward) + Coiled Green Fishing Net + Portable Red Fuel Tank!
        pb.box((0.26, 0.32, 0.34), (0.44, 0.28, 0.32), M_COOLER_BLUE, bevel=0.018 if pb.hi else 0.0)
        pb.box((0.26, 0.465, 0.34), (0.46, 0.045, 0.34), M_CREAM, bevel=0.010 if pb.hi else 0.0)
        pb.cyl((-0.34, 0.27, 0.32), (-0.12, 0.27, 0.52), 0.14, M_NET_GREEN, segs=8 if pb.hi else 6)
        pb.box((-0.32, 0.28, -1.78), (0.30, 0.20, 0.36), M_FUEL_RED, bevel=0.016 if pb.hi else 0.0)

    # Realistic Marine Navigation Lights: Brass Bow Lantern (M.Head), Bi-Color Nav Lamps, Raised Stern Staff (M.Tail)!
    pb.cyl((0.0, 0.70, 2.34), (0.0, 0.79, 2.34), 0.048, M_BRASS, segs=8 if pb.hi else 6)
    pb.cyl((0.0, 0.74, 2.34), (0.0, 0.78, 2.34), 0.040, M.Head, segs=8 if pb.hi else 6)
    _add_nav_lamp_pair(pb, 0.28, 0.64, 2.12, scale=0.42, hood_mat=M.SatinBlack)
    # Stainless stern navigation light staff (cleanly mounted on port transom corner, not on outboard cowl!)
    pb.cyl((-0.52, 0.52, -2.24), (-0.52, 0.92, -2.26), 0.016, M.Chrome, segs=6)
    pb.cyl((-0.52, 0.92, -2.26), (-0.52, 0.99, -2.26), 0.042, M.Tail, segs=8 if pb.hi else 6)

    # Detailed 4-Stroke Transom Outboard Engine + Clamp Bracket + Anti-Cavitation Fin + Tiller Handle
    pb.box((0.0, 0.64, -2.44), (0.34, 0.38, 0.44), M.SatinBlack, taper_top=0.84, bevel=0.036 if pb.mid else 0.0)
    pb.box((0.0, 0.75, -2.44), (0.35, 0.055, 0.45), M_CREAM, bevel=0.010 if pb.mid else 0.0)
    pb.box((0.0, 0.52, -2.30), (0.24, 0.24, 0.14), M.Alloy, bevel=0.010 if pb.mid else 0.0)  # Transom clamp bracket
    pb.box((0.0, 0.14, -2.42), (0.10, 0.68, 0.24), M.Gunmetal, bevel=0.010 if pb.mid else 0.0)
    if pb.mid:
        pb.box((0.0, -0.06, -2.46), (0.28, 0.025, 0.26), M.Gunmetal, bevel=0.004)  # Anti-cavitation plate
        pb.cyl((-0.10, 0.58, -2.24), (-0.22, 0.64, -1.68), 0.022, M.Rubber, segs=6)  # Steering tiller
    _add_propeller_and_rudder(pb, (0.0, -0.18, -2.52), r_prop=0.14, rudder_h=0.22)
    return pb


# ==============================================================================
# 3. MARINE_SAILBOAT (8.8m Marina Cruising Sloop w/ Battened 3D Sails & Pulpit)
# ==============================================================================

def build_sailboat(lod):
    pb = PartBuilder(lod)
    stations = [
        (-4.20, 1.06, 0.76, -0.26, 0.02),
        (-2.40, 1.40, 0.74, -0.48, 0.04),
        (-0.20, 1.46, 0.80, -0.54, 0.05),
        (2.10,  1.06, 0.92, -0.44, 0.09),
        (3.60,  0.44, 1.04, -0.22, 0.12),
        (4.40,  0.04, 1.14, -0.04, 0.14),
    ]
    build_naval_hull(
        pb, stations, topside_mat=M.Paint, deck_mat=M_TEAK, lower_mat=M_ANTIFOUL,
        boot_mat=M_CREAM, gunwale_mat=M_TEAK, waterline_y=0.02, boot_h=0.10,
        bilge_exp=0.55, bulwark_h=0.08, open_cockpit=(-3.65, -1.05, 0.42), rub_rail_r=0.032,
    )
    # Deep Hydrodynamic Fin Keel + Lead Torpedo Ballast Bulb + Spade Rudder
    pb.box((0.0, -1.05, -0.15), (0.14, 1.15, 1.15), M_ANTIFOUL, bevel=0.020 if pb.mid else 0.0)
    if pb.mid:
        pb.cyl((0.0, -1.62, -0.55), (0.0, -1.62, 0.45), 0.18, M_ANTIFOUL, r1=0.12, segs=10)
        pb.box((0.0, -0.62, -3.85), (0.08, 0.95, 0.46), M_ANTIFOUL, bevel=0.012)

    # Sculpted Teardrop Coachroof + Smoked M.Glass Panoramic Windows + Warm Cabin Interior + Deck Hatch!
    _build_glazed_deckhouse(
        pb, hw=0.88, z0=-0.95, z1=1.95, y0=0.72, y1=1.34,
        wall_mat=M_CREAM, roof_mat=M_CREAM, rake_front=0.72, win_y=(0.36, 0.80), mullions=3, warm_interior=True,
    )
    if pb.mid:
        for side in (-1,1):
            pb.box((side*.605,.862,.17),(.37,.20,1.79),M_CREAM,bevel=.023)
            pb.box((side*.35,1.02,-.978),(.046,.59,.058),M_TEAK,bevel=0)
        pb.box((0,.94,-.973),(.65,.413,.037),M_MAHOGANY,bevel=.008)
        pb.box((.218,1.08,-1.01),(.14,.025,.042),M_BRASS,bevel=.004)
        # Forward smoked deck hatch + coachroof stainless grab rails
        pb.box((0.0, 1.12, 2.52), (0.58, 0.08, 0.56), M.SatinBlack, rot_deg=(-4, 0, 0), bevel=0.010)
        pb.box((0.0, 1.155, 2.52), (0.48, 0.02, 0.46), M.Glass, rot_deg=(-4, 0, 0), bevel=0.0)
        for s in (-1.0, 1.0):
            pb.cyl((s * 0.68, 1.43, -0.65), (s * 0.68, 1.43, 0.95), 0.016, M.Chrome, segs=5)
            # Hull-side recessed oval portlights (2 per side)
            for pz, px in ((0.85, 1.30), (-0.45, 1.44)):
                _add_porthole(pb, s * px, 0.54, pz, radius=0.095, warm_lit=True)
            # Cockpit teak coaming benches + chrome sheet winches!
            pb.box((s * 0.88, 0.58, -2.35), (0.34, 0.14, 2.15), M_TEAK, bevel=0.012)
            pb.cyl((s * 1.02, 0.78, -2.05), (s * 1.02, 0.94, -2.05), 0.082, M.Chrome, r1=0.072, segs=8 if pb.hi else 6)
            _add_cleat(pb, (s * 0.88, 0.79, -3.75), yaw_deg=0.0, scale=0.85)
        # Bow stainless anchor roller + folded anchor + bow cleat
        pb.box((0.0, 1.14, 4.42), (0.14, 0.06, 0.42), M.Chrome, bevel=0.008)
        pb.box((0.0, 1.10, 4.60), (0.28, 0.08, 0.14), M.Alloy, bevel=0.008)
        _add_cleat(pb, (0.0, 1.12, 3.85), yaw_deg=0.0, scale=0.90)
        # Stern stainless swim ladder
        for s in (-1.0, 1.0):
            pb.cyl((s * 0.24, 0.76, -4.22), (s * 0.24, 0.08, -4.26), 0.016, M.Chrome, segs=5)
        for ly in (0.24, 0.48, 0.68):
            pb.cyl((-0.24, ly, -4.24), (0.24, ly, -4.24), 0.014, M.Chrome, segs=5)

    # Cockpit Helm Binnacle Pedestal + Glowing Chartplotter + Compass Dome + Stainless Wheel!
    pb.box((0.0, 0.68, -2.74), (0.26, 0.66, 0.22), M_CREAM, bevel=0.018 if pb.mid else 0.0)
    if pb.mid:
        pb.box((0.0, 1.02, -2.70), (0.22, 0.12, 0.04), M.DashGlow, rot_deg=(-25, 0, 0), bevel=0.0)
        pb.cyl((0.0, 1.05, -2.78), (0.0, 1.12, -2.78), 0.075, M.SatinBlack, r1=0.045, segs=8)
    _add_ships_wheel(pb, (0.0, 0.94, -2.90), radius=0.38, tilt_deg=8.0, wooden=False)

    # Navigation Lights: Bi-Color Bow Pulpit Nav Lamps + Masthead Steaming Lamp (M.Head) + Transom Stern Light (M.Tail)
    _add_nav_lamp_pair(pb, 0.14, 1.48, 4.24, scale=0.58, hood_mat=M.SatinBlack)
    pb.box((0.0, 9.42, 0.55), (0.12, 0.12, 0.16), M.Head, bevel=0.01)
    pb.box((0.0, 0.84, -4.20), (0.14, 0.09, 0.08), M.Tail, bevel=0.01)

    # Anodized Alloy Mast (9.4m), Boom, Rigid Vang, Double Spreaders, Rigging & 3D Battened Sails!
    mast_base = Vector((0.0, 1.34, 0.55))
    mast_top = Vector((0.0, 9.40, 0.45))
    pb.cyl(mast_base, mast_top, 0.075, M.Alloy, r1=0.046, segs=10 if pb.hi else 6)
    pb.cyl((0.0, 1.98, 0.52), (0.0, 1.90, -3.25), 0.056, M.Alloy, segs=8 if pb.hi else 6)  # Boom
    if pb.mid:
        pb.cyl((0.0, 1.42, 0.52), (0.0, 1.94, -0.65), 0.024, M.Chrome, segs=6)  # Rigid boom vang!
        pb.box((0.0, 0.84, -1.18), (1.32, 0.045, 0.055), M.SatinBlack, bevel=0.005)  # Mainsheet traveler track

    def build_cambered_sail(luff_bot, luff_top, clew, camber_x=0.38, add_battens=False):
        rows = 7 if pb.hi else (4 if pb.mid else 2)
        cols = 5 if pb.hi else 3
        rings_front = []
        rings_back = []
        for r_i in range(rows + 1):
            th = r_i / float(rows)
            th_eff = min(0.97, th)
            p_lead = luff_bot.lerp(luff_top, th_eff)
            p_trail = clew.lerp(luff_top, th_eff)
            row_f, row_b = [], []
            for c_i in range(cols + 1):
                u = c_i / float(cols)
                p = p_lead.lerp(p_trail, u)
                belly = camber_x * math.sin(math.pi * u) * (1.0 - 0.78 * th_eff)
                row_f.append(p + Vector((belly + 0.008, 0.0, 0.0)))
                row_b.append(p + Vector((belly - 0.008, 0.0, 0.0)))
            rings_front.append(row_f)
            rings_back.append(row_b)
        pb.loft(rings_front, M_SAIL, auto_angle=60.0, outward_hint=(1.0, 0.0, 0.0))
        pb.loft(rings_back, M_SAIL, auto_angle=60.0, outward_hint=(-1.0, 0.0, 0.0))
        if add_battens and pb.mid:
            # 3 horizontal dark fiberglass sail battens + crisp headboard accent!
            for bh in (0.28, 0.54, 0.76):
                p0 = luff_bot.lerp(luff_top, bh)
                p1 = clew.lerp(luff_top, bh)
                pts_bat = []
                for bi in range(5):
                    u = bi / 4.0
                    p = p0.lerp(p1, u)
                    belly = camber_x * math.sin(math.pi * u) * (1.0 - 0.78 * bh)
                    pts_bat.append(p + Vector((belly, 0.0, 0.0)))
                pb.tube(pts_bat, 0.014, M_SAIL_ACCENT, segs=4, smooth_path=False)

    build_cambered_sail(Vector((0.0, 2.04, 0.46)), Vector((0.0, 9.10, 0.45)), Vector((0.0, 1.98, -3.15)), camber_x=0.36, add_battens=True)
    build_cambered_sail(Vector((0.0, 1.24, 4.22)), Vector((0.0, 8.35, 0.48)), Vector((0.0, 1.45, 0.78)), camber_x=0.30, add_battens=False)

    if pb.mid:
        pb.cyl((-0.95, 4.90, 0.51), (0.95, 4.90, 0.51), 0.024, M.Alloy, segs=6)  # Lower spreaders
        pb.cyl((-0.62, 7.15, 0.48), (0.62, 7.15, 0.48), 0.020, M.Alloy, segs=6)  # Upper spreaders
        pb.cyl((0.0, 1.15, 4.30), mast_top - Vector((0, 0.4, 0)), 0.012, M.Steel, segs=4)  # Forestay
        pb.cyl((0.0, 0.82, -4.15), mast_top, 0.012, M.Steel, segs=4)  # Backstay
        for s in (-1.0, 1.0):
            pb.cyl((s * 1.32, 0.82, 0.50), mast_top - Vector((0, 0.25, 0)), 0.012, M.Steel, segs=4)
            _add_stanchion_railing(pb, [
                (s * 0.10, 1.12, 4.28), (s * 0.65, 1.00, 3.20), (s * 1.26, 0.84, 1.20),
                (s * 1.32, 0.78, -1.20), (s * 1.16, 0.76, -3.65), (s * 0.60, 0.76, -4.14),
            ], height=0.56, mat=M.Chrome, post_every=1)
        # Wrap-around bow pulpit & stern pushpit top bar
        pb.cyl((-0.12, 1.68, 4.28), (0.12, 1.68, 4.28), 0.020, M.Chrome, segs=5)
    return pb


# ==============================================================================
# 4. MARINE_TRAWLER (14.4m Marmara / Black Sea Commercial Gırgır Trawler — Bridge-Safe <=7.45m)
# ==============================================================================

def build_trawler(lod):
    pb = PartBuilder(lod)
    stations = [
        (-6.80, 1.72, 1.42, -0.68, 0.03),
        (-4.60, 2.18, 1.32, -1.06, 0.04),
        (-0.40, 2.28, 1.34, -1.22, 0.06),
        (3.40,  1.95, 1.74, -1.10, 0.14),
        (5.80,  0.96, 2.28, -0.65, 0.22),
        (7.20,  0.08, 2.70, -0.02, 0.26),
    ]
    build_naval_hull(
        pb, stations, topside_mat=M.Paint, deck_mat=M_TEAK_DARK, lower_mat=M_ANTIFOUL,
        boot_mat=M_CREAM, gunwale_mat=M_CREAM, waterline_y=0.06, boot_h=0.16,
        bilge_exp=0.44, bulwark_h=0.42, rub_rail_r=0.055,
    )
    _add_propeller_and_rudder(pb, (0.0, -0.78, -6.55), r_prop=0.42, rudder_h=0.88)
    _add_anchor_hawse(pb, 0.92, 1.65, 5.45, scale=0.88)

    # Whaleback Forecastle Breakwater + Hydraulic Anchor Windlass + Twin Mooring Bitts + Aft Bulwark Stanchions
    pb.box((0.0, 1.84, 4.78), (2.42, 0.54, 2.86), M.Paint, taper_front=0.42, bevel=0.036 if pb.mid else 0.0)
    pb.box((0.0, 2.18, 3.65), (2.28, 0.26, 0.14), M_CREAM, bevel=0.015 if pb.mid else 0.0)  # Steel breakwater coaming
    if pb.mid:
        pb.cyl((-0.48, 2.26, 5.42), (0.48, 2.26, 5.42), 0.18, M.DarkMetal, segs=8)  # Anchor windlass drum
        for s in (-1.0, 1.0):
            pb.box((s * 0.56, 2.22, 5.42), (0.14, 0.34, 0.36), M.Gunmetal, bevel=0.012)
            # Steel twin mooring bitts fore & aft
            for bz, bx, by in ((6.15, 0.42, 2.38), (-5.90, 1.62, 1.18)):
                pb.cyl((s * bx, by, bz), (s * bx, by + 0.30, bz), 0.055, M.DarkMetal, segs=6)
                pb.cyl((s * bx, by + 0.18, bz - 0.14), (s * bx, by + 0.18, bz + 0.14), 0.032, M.DarkMetal, segs=6)
            # Aft working-deck inner bulwark knee ribs
            if pb.hi:
                for kz in (-5.0, -3.5, -2.0, -0.5):
                    pb.box((s * 1.98, 1.12, kz), (0.14, 0.40, 0.06), M_CREAM, bevel=0.004)

    # Forward Commercial Steel Wheelhouse (raked anti-glare storm windows + warm interior + roof rails + liferafts!)
    _build_glazed_deckhouse(
        pb, hw=1.38, z0=0.05, z1=3.08, y0=1.18, y1=3.58,
        wall_mat=M_CREAM, roof_mat=M.Paint, rake_front=-0.26, win_y=(0.48, 0.84), mullions=3, warm_interior=True,
    )
    _bridge(pb,0,2.38,2.45,1.18,True)
    _add_ships_wheel(pb, (0.0, 2.38, 2.45), radius=0.30, tilt_deg=18.0, wooden=True)
    if pb.mid:
        pb.box((0.0, 2.28, 2.74), (1.88, 0.22, 0.42), M.DarkMetal, bevel=0.014)
        pb.box((0.36, 2.42, 2.66), (0.40, 0.18, 0.04), M.DashGlow, rot_deg=(-22, -12, 0), bevel=0.0)
        # Roof safety handrails around wheelhouse top + steel access ladder on aft bulkhead!
        for s in (-1.0, 1.0):
            _add_stanchion_railing(pb, [
                (s * 1.34, 3.68, 0.15), (s * 1.34, 3.68, 2.65),
            ], height=0.68, mat=M_CREAM, post_every=1)
            # White SOLAS cylindrical life-raft canisters mounted on roof chocks
            pb.cyl((s * 1.04, 3.84, 0.55), (s * 1.04, 3.84, 1.35), 0.19, M_CREAM, segs=10 if pb.hi else 6)
            pb.cyl((s * 1.04, 3.84, 0.88), (s * 1.04, 3.84, 1.02), 0.20, M_ORANGE, segs=8 if pb.hi else 6)
            # VHF whip antennas
            pb.cyl((s * 1.24, 3.68, 2.55), (s * 1.34, 5.45, 2.35), 0.014, M_CREAM, segs=4)
        # Side steel vertical ladder up to wheelhouse roof
        for lx in (-1.08, -0.78):
            pb.cyl((lx, 1.15, -0.02), (lx, 3.72, -0.02), 0.018, M.Steel, segs=5)
        if pb.hi:
            for ly in (1.55, 1.95, 2.35, 2.75, 3.15, 3.50):
                pb.cyl((-1.08, ly, -0.02), (-0.78, ly, -0.02), 0.014, M.Steel, segs=4)

    # Bridge Searchlight (M.Head), Stern Light (M.Tail), Proper Shielded Nav Lamps, Radar Dome & Silenced Diesel Exhaust!
    pb.cyl((0.0, 3.66, 2.86), (0.0, 3.92, 2.96), 0.15, M.Chrome, segs=10 if pb.hi else 6)
    pb.cyl((0.0, 3.82, 2.94), (0.0, 3.82, 3.08), 0.14, M.Head, segs=10 if pb.hi else 6)
    pb.box((0.0, 1.54, -6.82), (0.24, 0.14, 0.10), M.Tail, bevel=0.01)
    _add_nav_lamp_pair(pb, 1.44, 3.36, 2.40, scale=0.82, hood_mat=M.DarkMetal)
    if pb.mid:
        pb.cyl((0.0, 3.66, 1.72), (0.0, 3.98, 1.72), 0.26, M_CREAM, r1=0.22, segs=10 if pb.hi else 6)  # Radome
        pb.box((0.0, 4.10, 1.72), (1.12, 0.10, 0.16), M_CREAM, bevel=0.01)  # Open-array radar scanner
        pb.cyl((-0.98, 3.55, 0.35), (-0.98, 5.15, 0.12), 0.13, M.DarkMetal, segs=8)  # Diesel exhaust stack
        pb.cyl((-0.98, 3.85, 0.30), (-0.98, 4.55, 0.20), 0.20, M.Gunmetal, segs=8)  # Silencer muffler drum

    # Bridge-Safe Stayed Mast (<= 7.25 m!) + Angled Cargo Derrick Boom + Deck Work Floodlights!
    pb.cyl((0.0, 3.55, 1.18), (0.0, 7.15, 0.92), 0.11, M_CREAM, r1=0.06, segs=8)
    pb.cyl((0.0, 4.15, 1.12), (0.0, 5.55, -2.65), 0.085, M_ORANGE, r1=0.06, segs=8)  # Cargo derrick boom
    if pb.mid:
        pb.cyl((0.0, 6.95, 0.94), (0.0, 5.55, -2.65), 0.020, M.DarkMetal, segs=4)  # Topping lift wire
        pb.cyl((0.0, 5.55, -2.65), (0.0, 3.45, -2.65), 0.016, M.Steel, segs=4)  # Hoist cable
        pb.box((0.0, 3.38, -2.65), (0.14, 0.22, 0.14), M.DarkMetal, bevel=0.01)  # Pulley hook block
        for s in (-1.0, 1.0):
            pb.cyl((s * 1.28, 3.68, 1.10), (0.0, 6.45, 0.96), 0.020, M.Steel, segs=4)  # Mast side stays
            pb.box((s * 0.42, 5.35, 1.02), (0.20, 0.11, 0.08), M_CABIN_WARM, bevel=0.006)  # Mast deck floodlights!

    # Safety-Orange Aft A-Frame Trawl Gantry + Stern Slipway Roller + Hydraulic Net Winch + Layered Net & Fish Crates!
    for s in (-1.0, 1.0):
        pb.cyl((s * 1.52, 1.18, -5.45), (s * 1.18, 4.52, -5.75), 0.13, M_ORANGE, segs=8 if pb.hi else 6)
        if pb.mid:
            pb.cyl((s * 1.48, 1.18, -4.35), (s * 1.24, 3.85, -5.65), 0.075, M_ORANGE, segs=6)  # Diagonal A-frame braces
            # Black rubber tire fenders suspended cleanly by dark rope lanyards from gunwale!
            for fz, fx_out in ((-3.8, 2.26), (-1.1, 2.35), (1.6, 2.22)):
                pb.cyl((s * (fx_out - 0.06), 1.38, fz), (s * fx_out, 1.08, fz), 0.020, M_ROPE, segs=4)
                pts_t = [Vector((s * fx_out, 0.86 + math.cos(2 * math.pi * k / 10) * 0.28, fz + math.sin(2 * math.pi * k / 10) * 0.28)) for k in range(10)]
                pb.tube(pts_t, 0.095, M.Rubber, segs=5, closed=True, smooth_path=False)
            _add_lifebuoy(pb, (s * 1.42, 2.15, 1.40), radius=0.28, face_x=True)
    pb.cyl((-1.28, 4.52, -5.75), (1.28, 4.52, -5.75), 0.13, M_ORANGE, segs=8 if pb.hi else 6)
    pb.cyl((-1.32, 1.38, -6.58), (1.32, 1.38, -6.58), 0.14, M.Steel, segs=8 if pb.hi else 6)  # Stern net slipway roller

    # Hydraulic Net Winch Gearbox + Wound Green Net Drum + Coiled Aft Purse-Seine Net Mound + Fish Crates
    pb.cyl((-1.02, 1.82, -3.35), (1.02, 1.82, -3.35), 0.52, M_NET_GREEN, segs=12 if pb.hi else 8)
    for s in (-1.0, 1.0):
        pb.cyl((s * 1.04, 1.82, -3.35), (s * 1.14, 1.82, -3.35), 0.68, M.Steel, segs=12 if pb.hi else 8)
        pb.box((s * 1.24, 1.48, -3.35), (0.24, 0.72, 0.68), M.Gunmetal, bevel=0.015 if pb.mid else 0.0)
    # Layered folded purse-seine net mound on stern deck
    pb.box((0.0, 1.28, -4.95), (2.15, 0.56, 1.45), M_NET_GREEN, taper_top=0.76, bevel=0.08 if pb.mid else 0.0)
    if pb.hi:
        pb.cyl((0.0, 6.85, 0.94), (0.0, 4.52, -5.75), 0.022, M.DarkMetal, segs=4)
        for idx, (cx, cz, cy) in enumerate(((-1.12, -1.25, 1.18), (-1.12, -1.88, 1.18), (-1.12, -1.56, 1.50), (1.12, -1.35, 1.18), (1.12, -1.96, 1.18))):
            pb.box((cx, cy, cz), (0.64, 0.30, 0.46), CONTAINER_MATS[idx % len(CONTAINER_MATS)], bevel=0.014)
    return pb


# ==============================================================================
# 5. MARINE_YACHT (17.4m Italian Flybridge Luxury Superyacht)
# ==============================================================================

def build_yacht(lod):
    pb = PartBuilder(lod)
    stations = [
        (-8.10, 2.02, 1.32, -0.52, 0.02),
        (-5.20, 2.34, 1.40, -0.84, 0.04),
        (-0.50, 2.40, 1.62, -0.94, 0.07),
        (4.10,  1.88, 1.96, -0.74, 0.14),
        (6.90,  0.88, 2.22, -0.32, 0.20),
        (8.70,  0.06, 2.42,  0.18, 0.22),
    ]
    build_naval_hull(
        pb, stations, topside_mat=M.Paint, deck_mat=M_TEAK, lower_mat=M_NAVY,
        boot_mat=M_CREAM, gunwale_mat=M.Chrome, waterline_y=0.05, boot_h=0.14,
        bilge_exp=0.50, bulwark_h=0.12, rub_rail_r=0.042,
    )
    _add_propeller_and_rudder(pb, (0.78, -0.68, -7.65), r_prop=0.34, rudder_h=0.58, twin=True)
    _add_anchor_hawse(pb, 0.88, 1.68, 6.70, scale=0.72)

    # Wide Teak Aft Swim Platform + Transom Steps + Real Glazed Hull-Side Cabin Portlights w/ Warm Glow!
    pb.box((0.0, 0.34, -8.65), (3.85, 0.16, 1.32), M_TEAK, bevel=0.025 if pb.mid else 0.0)
    if pb.mid:
        for s in (-1.0, 1.0):
            pb.box((s * 1.55, 0.78, -8.15), (0.58, 0.75, 0.65), M_CREAM, rot_deg=(28, 0, 0), bevel=0.018)
            # Sleek flush hull-side panoramic glazed cabin window strip + recessed warm interior glow
            pb.box((s * 2.24, 0.96, -0.85), (0.06, 0.28, 3.60), M.SatinBlack, rot_deg=(0, 3.5 * s, -5 * s), bevel=0.008)
            pb.box((s * 2.272, 0.96, -0.85), (0.015, 0.20, 3.38), M_CABIN_WARM, rot_deg=(0, 3.5 * s, -5 * s), bevel=0.0)

    # Swept Main Deck Saloon Superstructure + Warm Interior + Curved Front Windshield
    _build_glazed_deckhouse(
        pb, hw=1.78, z0=-4.25, z1=3.55, y0=1.42, y1=3.08,
        wall_mat=M_CREAM, roof_mat=M_CREAM, rake_front=1.75, win_y=(0.34, 0.84), mullions=4, warm_interior=True,
    )
    _salon(pb,1.44,-1.87,M_CREAM)
    _bridge(pb,-.52,2.25,1.85,1.42)
    _add_ships_wheel(pb, (-0.52, 2.25, 1.85), radius=0.22, tilt_deg=26.0, wooden=False)
    if pb.mid:
        pb.box((0.0, 2.15, 2.35), (2.80, 0.26, 0.58), M.SatinBlack, bevel=0.018)
        pb.box((-0.52, 2.34, 2.22), (0.68, 0.18, 0.03), M.DashGlow, rot_deg=(-24, 0, 0), bevel=0.0)
        pb.box((0.0, 1.56, -7.15), (2.95, 0.42, 0.68), M_CREAM, bevel=0.036)
        pb.box((0.0, 1.68, -6.15), (1.45, 0.07, 0.88), M_TEAK, bevel=0.014)
        pb.box((0.0, 1.98, 5.15), (2.10, 0.18, 2.25), M_CREAM, taper_front=0.62, rot_deg=(-4, 0, 0), bevel=0.032)

    # Upper Flybridge Deck + Tinted Windscreen + Swept Radar Arch + Missing Port/Starboard Nav Lamps FIXED!
    pb.box((0.0, 3.16, -1.05), (2.95, 0.16, 4.75), M_TEAK, bevel=0.022 if pb.mid else 0.0)
    pb.box((0.0, 3.45, -1.05), (3.05, 0.46, 4.85), M_CREAM, taper_front=0.88, bevel=0.030 if pb.mid else 0.0)
    pb.loft([
        [Vector((-1.32, 3.68, 0.85)), Vector((0.0, 3.68, 1.35)), Vector((1.32, 3.68, 0.85))],
        [Vector((-1.22, 4.10, 0.48)), Vector((0.0, 4.12, 0.96)), Vector((1.22, 4.10, 0.48))],
    ], M.Glass, outward_hint=(0.0, 0.4, 1.0))
    _add_ships_wheel(pb, (-0.45, 3.82, 0.55), radius=0.20, tilt_deg=32.0, wooden=False)
    _add_nav_lamp_pair(pb, 1.62, 3.55, 0.72, scale=0.82, hood_mat=M.SatinBlack)

    for s in (-1.0, 1.0):
        pb.box((s * 1.38, 4.18, -2.55), (0.18, 1.35, 0.62), M_CREAM, rot_deg=(-18, 0, -6 * s), bevel=0.018 if pb.mid else 0.0)
    pb.box((0.0, 4.84, -2.32), (2.98, 0.14, 0.86), M_CREAM, bevel=0.022 if pb.mid else 0.0)
    pb.box((0.0, 4.96, -1.92), (0.34, 0.14, 0.18), M.Head, bevel=0.014 if pb.mid else 0.0)
    pb.box((0.0, 1.44, -8.12), (0.55, 0.10, 0.08), M.Tail, bevel=0.01 if pb.mid else 0.0)

    if pb.mid:
        for sx in (-0.68, 0.68):
            pb.cyl((sx, 4.90, -2.32), (sx, 5.24, -2.32), 0.30, M_CREAM, r1=0.18, segs=12 if pb.hi else 8)
        for s in (-1.0, 1.0):
            _add_stanchion_railing(pb, [
                (s * 0.15, 2.38, 8.35), (s * 1.15, 2.15, 6.40), (s * 1.85, 1.90, 3.80), (s * 2.22, 1.62, 0.80),
            ], height=0.68, mat=M.Chrome, post_every=1)
    return pb


# ==============================================================================
# 6. MARINE_GULET (23.2m Traditional Bodrum Wooden 2-Mast Gulet Schooner)
# ==============================================================================

def build_gulet(lod):
    pb = PartBuilder(lod)
    stations = [
        (-10.4, 1.88, 2.08, -0.32, 0.06),  # Iconic raised rounded Bodrum spoon stern!
        (-8.2,  2.66, 1.78, -0.96, 0.05),
        (-3.2,  3.00, 1.54, -1.28, 0.05),
        (3.2,   2.88, 1.58, -1.28, 0.07),
        (7.4,   1.94, 1.94, -1.02, 0.15),
        (10.8,  0.10, 2.68, -0.02, 0.24),
    ]
    build_naval_hull(
        pb, stations, topside_mat=M_MAHOGANY, deck_mat=M_TEAK, lower_mat=M_ANTIFOUL,
        boot_mat=M_CREAM, gunwale_mat=M_MAHOGANY, waterline_y=0.04, boot_h=0.16,
        bilge_exp=0.56, bulwark_h=0.26, rub_rail_r=0.068,
    )
    _add_propeller_and_rudder(pb, (0.0, -0.78, -8.90), r_prop=0.40, rudder_h=0.85)
    _add_anchor_hawse(pb, 1.28, 1.62, 8.55, scale=0.95)

    # Authentic Bodrum Brass Hull Portholes (Lomboz) flush along Both Flared Mahogany Topsides!
    if pb.mid:
        porthole_specs = (
            ((-5.6, 2.86, 1.18), (-3.2, 3.04, 1.08), (-0.8, 3.04, 1.06), (1.6, 2.98, 1.08), (4.0, 2.78, 1.14), (6.0, 2.38, 1.24))
            if pb.hi else
            ((-4.8, 2.94, 1.14), (-1.0, 3.04, 1.06), (2.4, 2.94, 1.10), (5.4, 2.52, 1.20))
        )
        for pz, hx, py in porthole_specs:
            for s in (-1.0, 1.0):
                _add_porthole(pb, s * hx, py, pz, radius=0.145, warm_lit=True)

    # Varnished Mahogany Saloon Deckhouse + Raised Aft Wheelhouse Cabin w/ Warm Interior Glow & Skylights!
    _build_glazed_deckhouse(
        pb, hw=1.80, z0=-3.60, z1=3.65, y0=1.36, y1=2.56,
        wall_mat=M_MAHOGANY, roof_mat=M_TEAK, rake_front=0.38, win_y=(0.38, 0.80), mullions=5, warm_interior=True,
    )
    _build_glazed_deckhouse(
        pb, hw=1.40, z0=-6.65, z1=-3.75, y0=1.40, y1=3.24,
        wall_mat=M_MAHOGANY, roof_mat=M_CREAM, rake_front=0.25, win_y=(0.44, 0.84), mullions=2, warm_interior=True,
    )
    _salon(pb,1.38,0,M.LeatherBrown)
    _add_ships_wheel(pb,(0,2.34,-4.42),.26,wooden=True)
    _bridge(pb,0,2.34,-4.42,1.40,True)
    _add_ships_wheel(pb, (0.0, 2.34, -6.95), radius=0.38, tilt_deg=14.0, wooden=True)
    # Missing Port/Starboard Nav Lamps FIXED on Gulet Wheelhouse Wings!
    _add_nav_lamp_pair(pb, 1.46, 2.96, -4.45, scale=0.85, hood_mat=M_MAHOGANY)

    # Aft Shaded Canvas Bimini Canopy on Curved Stainless Bows + Crescent Lounge + Foredeck Sunbeds & Skylights!
    pb.box((0.0, 3.74, -8.15), (3.92, 0.08, 3.50), M_SAIL, bevel=0.025 if pb.mid else 0.0)
    if pb.mid:
        for sx in (-1.82, 1.82):
            for sz in (-9.65, -8.15, -6.58):
                pb.cyl((sx, 1.75, sz), (sx, 3.74, sz), 0.036, M.Chrome, segs=6)
        # Crescent aft lounge banquette + varnished mahogany dining table + helm console
        pb.box((0.0, 1.94, -9.35), (2.75, 0.44, 0.82), M.Paint, bevel=0.04)
        for s in (-1.0, 1.0):
            pb.box((s * 1.42, 1.94, -8.50), (0.68, 0.44, 1.45), M.Paint, bevel=0.036)
        pb.box((0.0, 2.04, -8.15), (1.38, 0.08, 1.25), M_MAHOGANY, bevel=0.015)
        pb.box((0.0, 2.15, -6.78), (0.88, 0.28, 0.36), M_MAHOGANY, bevel=0.018)
        pb.box((0.0, 2.31, -6.76), (0.34, 0.12, 0.03), M.DashGlow, rot_deg=(-22, 0, 0), bevel=0.0)
        # Foredeck framed skylight hatches (brass-trimmed) & cushioned cream sun-mattresses with bolsters
        for sz_sk in (-1.85, 2.40):
            pb.box((0.0, 2.66, sz_sk), (1.18, 0.14, 0.88), M_MAHOGANY, bevel=0.015)
            pb.box((0.0, 2.74, sz_sk), (0.98, 0.02, 0.70), M.Glass, bevel=0.0)
        for mx in (-1.08, 0.0, 1.08):
            pb.box((mx, 2.66, 0.28), (0.84, 0.14, 2.20), M_SAIL, bevel=0.03)
            pb.box((mx, 2.75, 1.22), (0.78, 0.12, 0.28), M.Paint, bevel=0.03)  # Bolster headrest pillows!
        # Bow hydraulic anchor windlass + brass bollards
        pb.cyl((-0.42, 2.34, 8.85), (0.42, 2.34, 8.85), 0.18, M_BRASS, segs=8)
        for s in (-1.0, 1.0):
            _add_lifebuoy(pb, (s * 1.46, 2.18, -5.20), radius=0.30, face_x=True)
            _add_stanchion_railing(pb, [
                (s * 1.72, 1.98, -9.6), (s * 2.54, 1.68, -7.2), (s * 2.88, 1.50, -2.0),
                (s * 2.76, 1.56, 3.5), (s * 1.84, 1.90, 7.4), (s * 0.25, 2.50, 10.3),
            ], height=0.72, mat=M.Chrome, post_every=1)

    # Bowsprit + Dolphin Striker + Two Tall Tapered Wooden Schooner Masts + Properly Anchored Furled Sails!
    bowsprit_tip = Vector((0.0, 3.45, 13.60))
    pb.cyl((0.0, 2.42, 9.50), bowsprit_tip, 0.13, M_MAHOGANY, r1=0.08, segs=8)
    if pb.mid:
        pb.cyl((0.0, 2.68, 10.75), (0.0, 2.02, 10.70), 0.045, M_BRASS, segs=6)  # Dolphin striker
        pb.cyl((0.0, 2.02, 10.70), bowsprit_tip, 0.018, M.DarkMetal, segs=4)   # Bobstay

    fore_top = Vector((0.0, 13.80, 4.18))
    mizzen_top = Vector((0.0, 11.60, -3.87))
    for mz, mh, boom_len in ((4.40, 13.80, 4.65), (-3.65, 11.60, 4.45)):
        pb.cyl((0.0, 1.50, mz), (0.0, mh, mz - 0.22), 0.16, M_TEAK, r1=0.082, segs=10 if pb.hi else 6)
        pb.cyl((0.0, 3.88, mz - 0.08), (0.0, 3.98, mz - boom_len), 0.095, M_TEAK, segs=8 if pb.hi else 6)
        pb.cyl((0.0, 4.08, mz - 0.25), (0.0, 4.16, mz - boom_len + 0.15), 0.20, M_SAIL, r1=0.14, segs=8 if pb.hi else 6)
        if pb.mid:
            # Double cross-trees / spreaders + shrouds + topping lifts!
            pb.cyl((-1.20, mh * 0.54, mz - 0.12), (1.20, mh * 0.54, mz - 0.12), 0.045, M_TEAK, segs=5)
            pb.cyl((-0.82, mh * 0.78, mz - 0.17), (0.82, mh * 0.78, mz - 0.17), 0.036, M_TEAK, segs=5)
            pb.cyl((0.0, mh - 0.55, mz - 0.20), (0.0, 4.02, mz - boom_len + 0.15), 0.015, M_ROPE, segs=4)  # Topping lift
            for s in (-1.0, 1.0):
                pb.cyl((s * 2.74, 1.58, mz - 0.35), (0.0, mh - 0.45, mz - 0.20), 0.018, M.DarkMetal, segs=4)
                pb.cyl((s * 2.74, 1.58, mz + 0.25), (0.0, mh * 0.78, mz - 0.17), 0.015, M.DarkMetal, segs=4)
    if pb.mid:
        # Inter-mast triatic stay + taut forestay & inner jibstay with furled jib WRAPPED DIRECTLY ON THE STAY (zero floating stick!)
        pb.cyl(fore_top - Vector((0, 0.35, 0)), mizzen_top - Vector((0, 0.25, 0)), 0.016, M.DarkMetal, segs=4)
        stay_bot = bowsprit_tip - Vector((0, 0.02, 0.15))
        stay_top = fore_top - Vector((0, 0.40, 0.02))
        pb.cyl(stay_bot, stay_top, 0.018, M.DarkMetal, segs=4)
        pb.cyl(stay_bot.lerp(stay_top, 0.03), stay_bot.lerp(stay_top, 0.94), 0.125, M_SAIL, r1=0.055, segs=8 if pb.hi else 6)
        # Stern flagpole + gently wind-rippled Turkish maritime ensign (2-segment waving cloth, not a stiff slab!)
        pb.cyl((0.0, 2.04, -10.30), (0.0, 4.18, -11.20), 0.034, M_CREAM, segs=6)
        pb.loft([
            [Vector((0.0, 3.30, -10.85)), Vector((0.05, 3.25, -11.45)), Vector((-0.04, 3.18, -12.08))],
            [Vector((0.0, 4.08, -11.16)), Vector((0.06, 4.02, -11.76)), Vector((-0.04, 3.95, -12.38))],
        ], M.BremboRed, auto_angle=50.0, outward_hint=(1.0, 0.0, 0.0))
        pb.loft([
            [Vector((0.0, 3.30, -10.85)), Vector((0.05, 3.25, -11.45)), Vector((-0.04, 3.18, -12.08))],
            [Vector((0.0, 4.08, -11.16)), Vector((0.06, 4.02, -11.76)), Vector((-0.04, 3.95, -12.38))],
        ], M.BremboRed, auto_angle=50.0, outward_hint=(-1.0, 0.0, 0.0))

    # Masthead Steaming Lamp (M.Head) & Brass Stern Lantern (M.Tail)
    pb.box((0.0, 13.86, 4.18), (0.18, 0.18, 0.22), M.Head, bevel=0.01)
    pb.box((0.0, 2.18, -10.42), (0.24, 0.14, 0.10), M.Tail, bevel=0.01)
    return pb


# ==============================================================================
# 7. MARINE_FERRY (27.2m Iconic İstanbul Şehir Hatları Ferry — Native Clean 3-LODs, Bridge-Safe <=7.52m)
# ==============================================================================

def build_ferry(lod):
    pb = PartBuilder(lod)
    stations = [
        (-13.0, 1.65, 1.42, -0.85, 0.04),
        (-11.2, 2.75, 1.38, -1.15, 0.05),
        (-7.5,  3.28, 1.34, -1.30, 0.05),
        (0.0,   3.36, 1.34, -1.32, 0.05),
        (6.8,   3.08, 1.40, -1.25, 0.09),
        (10.4,  2.05, 1.68, -0.95, 0.16),
        (12.6,  0.88, 1.98, -0.45, 0.22),
        (13.6,  0.08, 2.22,  0.02, 0.24),
    ]
    # Native mobile subdivision (2, 1, 1) -> razor-sharp smooth hull at ~8,800 LOD0 tris with ZERO decimation!
    build_naval_hull(
        pb, stations, topside_mat=M.Paint, deck_mat=M_TEAK, lower_mat=M_ANTIFOUL,
        boot_mat=M_CREAM, gunwale_mat=M_TEAK, waterline_y=0.06, boot_h=0.18,
        bilge_exp=0.42, bulwark_h=0.12, rub_rail_r=0.10, sub_override=(2, 1, 1),
    )
    _add_propeller_and_rudder(pb, (0.95, -0.88, -12.10), r_prop=0.46, rudder_h=0.86, twin=True)
    _add_anchor_hawse(pb, 1.35, 1.35, 11.45, scale=0.95)

    # 1. Main Passenger Saloon Deckhouse (crisp Şehir Hatları white superstructure + WARM NIGHT SALOON GLOW!)
    _build_glazed_deckhouse(
        pb, hw=2.76, z0=-9.80, z1=7.20, y0=1.28, y1=3.42,
        wall_mat=M_CREAM, roof_mat=M_TEAK, rake_front=0.55, win_y=(0.38, 0.80), mullions=9, warm_interior=True,
    )
    if pb.mid:
        for deck_y, z_span in ((1.48, (-8.0, 5.2)), (3.65, (-5.8, 3.2))):
            for bz in range(int(z_span[0]), int(z_span[1]), 1):
                for sx in (-1.65, 1.65):
                    for leg in (-.44,.44):
                        pb.box((sx+leg,deck_y+.12,bz),(.049,.56,.385),M_NAVY,bevel=0)
                    for j in range(3 if pb.hi else 1):
                        pb.box((sx,deck_y+.417,bz+.158*(j-1) if pb.hi else bz),
                               (1.17,.046,.146 if pb.hi else .46),M_TEAK,bevel=0)
                        pb.box((sx,deck_y+.52+j*.124,bz-.232-.02*j),
                               (1.17,.116 if pb.hi else .35,.049),M_MAHOGANY,rot_deg=(-9,0,0),bevel=0)

    # 2. Upper Promenade Deck Saloon + Open Aft Sundeck Benches + Warm Night Glow
    pb.box((0.0, 3.48, -1.20), (6.15, 0.14, 18.80), M_TEAK, bevel=0.020 if pb.mid else 0.0)
    _build_glazed_deckhouse(
        pb, hw=2.36, z0=-7.20, z1=4.80, y0=3.54, y1=5.42,
        wall_mat=M_CREAM, roof_mat=M_CREAM, rake_front=0.48, win_y=(0.38, 0.80), mullions=7, warm_interior=True,
    )

    # 3. Elevated 3rd-Tier Captain's Wheelhouse Bridge + Bridge Wings + Shielded Nav Lamps + Brass Wheel & Radar!
    _build_glazed_deckhouse(
        pb, hw=1.72, z0=1.55, z1=4.45, y0=5.50, y1=6.78,
        wall_mat=M_CREAM, roof_mat=M.Paint, rake_front=0.38, win_y=(0.38, 0.84), mullions=3, warm_interior=True,
    )
    pb.box((0.0, 5.54, 3.10), (5.20, 0.12, 1.65), M_CREAM, bevel=0.018 if pb.mid else 0.0)
    _bridge(pb,0,6.08,3.72,5.58,True)
    _add_ships_wheel(pb, (0.0, 6.08, 3.72), radius=0.30, tilt_deg=18.0, wooden=True)
    _add_nav_lamp_pair(pb, 2.52, 5.88, 3.20, scale=1.05, hood_mat=M_NAVY)
    if pb.mid:
        pb.box((0.0, 5.96, 4.02), (2.55, 0.26, 0.45), M.DarkMetal, bevel=0.012)
        pb.box((0.45, 6.14, 3.92), (0.48, 0.18, 0.04), M.DashGlow, rot_deg=(-22, -10, 0), bevel=0.0)

    # 4. Iconic Raked Yellow-and-Black Şehir Hatları Funnel (Baca) + Brass Whistle + Bridge-Safe Mast (<= 7.50m!)
    fun_base = Vector((0.0, 5.45, -1.10))
    pb.cyl(fun_base, fun_base + Vector((0.0, 1.38, -0.22)), 0.78, M_FUNNEL_YELLOW, r1=0.73, segs=14 if pb.hi else 8)
    pb.cyl(fun_base + Vector((0.0, 1.35, -0.21)), fun_base + Vector((0.0, 1.88, -0.30)), 0.74, M.SatinBlack, r1=0.70, segs=14 if pb.hi else 8)
    if pb.mid:
        pb.cyl((0.0, 6.35, -0.42), (0.0, 6.78, -0.48), 0.055, M_BRASS, segs=6)
        pb.cyl((0.0, 6.82, 2.85), (0.0, 7.50, 2.75), 0.08, M_CREAM, r1=0.05, segs=8)
        pb.box((0.0, 7.28, 2.78), (1.35, 0.12, 0.18), M_CREAM, bevel=0.01)

    # Forward Bridge Searchlight (M.Head) & Stern Navigation Lamps (M.Tail)
    pb.cyl((0.0, 6.88, 4.25), (0.0, 7.08, 4.38), 0.17, M.Chrome, segs=10 if pb.hi else 6)
    pb.cyl((0.0, 6.98, 4.35), (0.0, 6.98, 4.48), 0.15, M.Head, segs=10 if pb.hi else 6)
    pb.box((0.0, 3.62, -10.55), (0.48, 0.14, 0.12), M.Tail, bevel=0.01)

    # 5. Four Davit-Mounted Orange Lifeboats, Lifebuoys, Open-Deck Benches & Promenade Railings
    if pb.mid:
        for s in (-1.0, 1.0):
            for lz in (-5.80, -2.50):
                pb.box((s * 2.35, 5.86, lz), (0.76, 0.42, 2.15), M_ORANGE, taper_front=0.45, bevel=0.04)
                pb.box((s * 2.35, 6.06, lz), (0.70, 0.08, 2.05), M_CREAM, bevel=0.012)
                if pb.hi:
                    for dz in (-0.85, 0.85):
                        pb.tube([(s * 1.95, 5.48, lz + dz), (s * 2.35, 6.32, lz + dz)], 0.04, M_CREAM, segs=5, smooth_path=False)
            for bz in (-8.4, -3.5, 1.5, 6.2):
                _add_lifebuoy(pb, (s * 3.06, 3.95, bz), radius=0.30, face_x=True)
            _add_stanchion_railing(pb, [
                (s * 2.98, 3.55, -10.2), (s * 2.98, 3.55, 6.2), (s * 2.05, 3.55, 8.0),
            ], height=0.86, mat=M_CREAM, post_every=1)
        for bz in (-9.4, -8.2):
            pb.box((0.0, 3.74, bz), (2.80, 0.42, 0.48), M_TEAK, bevel=0.012)
    return pb


# ==============================================================================
# 8. MARINE_CARGO (52.0m Bosphorus Container Coaster — Native Clean 3-LODs, Zero Shading Smudges!)
# ==============================================================================

def build_cargo(lod):
    pb = PartBuilder(lod)
    stations = [
        (-25.2, 3.35, 3.65, -1.35, 0.03),
        (-21.8, 4.58, 3.42, -2.05, 0.04),
        (-12.0, 4.92, 3.16, -2.28, 0.03),
        (4.5,   4.92, 3.16, -2.28, 0.03),
        (15.2,  4.48, 3.38, -2.22, 0.10),
        (21.4,  2.82, 4.18, -2.05, 0.22),
        (26.0,  0.14, 5.22, -0.45, 0.28),
    ]
    # Native mobile subdivision (2, 1, 1) + flush waterline_y=0.10 (fixes high bow boot stripe & decimation smudges!)
    build_naval_hull(
        pb, stations, topside_mat=M.Paint, deck_mat=M_ANTIFOUL, lower_mat=M_ANTIFOUL,
        boot_mat=M_CREAM, gunwale_mat=M_CREAM, waterline_y=0.10, boot_h=0.30,
        bilge_exp=0.30, bulwark_h=0.35, rub_rail_r=0.10, sub_override=(2, 1, 1),
    )
    if pb.mid:
        pb.cyl((0.0, -1.35, 22.8), (0.0, -1.25, 27.1), 0.92, M_ANTIFOUL, r1=0.52, segs=10 if pb.hi else 6)
    _add_propeller_and_rudder(pb, (0.0, -1.45, -24.4), r_prop=0.95, rudder_h=1.75)
    _add_anchor_hawse(pb, 2.35, 2.75, 21.80, scale=1.85)

    # Cargo Hold Coaming + Multi-Colored Stacked 3D ISO Shipping Containers (clean mobile rib budget!)
    pb.box((0.0, 3.45, 3.20), (7.40, 0.95, 25.40), M.Gunmetal, bevel=0.03 if pb.mid else 0.0)
    bay_zs = (-6.2, 0.1, 6.4, 12.7)
    stack_heights = (3, 2, 3, 2)
    for b_idx, bz in enumerate(bay_zs):
        for col in (-1, 0, 1):
            # Keep the centre sightline from the bridge clear.
            h_count = min(stack_heights[b_idx],2 if col==0 else 3)
            for row_h in range(h_count):
                cmat = CONTAINER_MATS[(b_idx * 5 + (col + 1) * 3 + row_h * 2) % len(CONTAINER_MATS)]
                cx = col * 2.46
                cy = 3.92 + (row_h + 0.5) * 2.44
                long_box = row_h==0 and col!=0
                if long_box and b_idx%2:
                    continue
                mid_z = bz+3.15 if long_box else bz
                pb.box((cx,cy,mid_z),(2.36,2.40,12.19 if long_box else 5.98),cmat,bevel=0)
                if pb.hi and col != 0:
                    for rib in (range(-19,20) if long_box else range(-9,10)):
                        pb.box((cx + col * 1.18, cy, mid_z + rib * 0.303), (0.08, 2.28, 0.12), cmat, bevel=0.0)

                if pb.hi and b_idx==3:
                    for dx in (-.92,-.28,.28,.92):
                        pb.cyl((cx+dx,cy-1.08,bz+3.01),(cx+dx,cy+1.08,bz+3.01),.028,M.Alloy,segs=5)
    # Twin Port-Side Pedestal Luffing Cargo Cranes
    for cz in (-2.6, 9.8):
        pb.cyl((-3.95, 3.10, cz), (-3.95, 11.40, cz), 0.42, M_ORANGE, r1=0.32, segs=10 if pb.hi else 6)
        pb.box((-3.95, 9.40, cz - 0.55), (1.05, 1.25, 1.05), M_CREAM, bevel=0.015 if pb.mid else 0.0)
        pb.cyl((-3.95, 10.65, cz), (2.35, 13.85, cz + 0.20), 0.20, M_ORANGE, r1=0.14, segs=8 if pb.hi else 6)
        if pb.mid:
            pb.cyl((-3.95, 11.40, cz), (2.25, 13.90, cz + 0.20), 0.035, M.DarkMetal, segs=4)

    # 4-Tier Aft White Accommodation Superstructure & Panoramic Navigation Bridge w/ Warm Night Glow!
    _build_glazed_deckhouse(
        pb, hw=4.10, z0=-22.2, z1=-11.2, y0=3.30, y1=5.95,
        wall_mat=M_CREAM, roof_mat=M_CREAM, rake_front=0.0, win_y=(0.45, 0.76), mullions=4, warm_interior=True,
    )
    _build_glazed_deckhouse(
        pb, hw=3.68, z0=-21.2, z1=-11.8, y0=6.00, y1=8.55,
        wall_mat=M_CREAM, roof_mat=M_CREAM, rake_front=0.0, win_y=(0.45, 0.76), mullions=4, warm_interior=True,
    )
    _build_glazed_deckhouse(
        pb, hw=3.42, z0=-19.6, z1=-12.1, y0=8.60, y1=11.15,
        wall_mat=M_CREAM, roof_mat=M_CREAM, rake_front=-0.32, win_y=(0.42, 0.84), mullions=5, warm_interior=True,
    )
    pb.box((0.0, 8.62, -13.5), (9.50, 0.18, 2.45), M_CREAM, bevel=0.020 if pb.mid else 0.0)
    _bridge(pb,0,9.75,-13.1,8.70)
    _add_ships_wheel(pb, (0.0, 9.75, -13.1), radius=0.34, tilt_deg=16.0, wooden=False)
    _add_nav_lamp_pair(pb, 4.68, 9.18, -13.2, scale=1.35, hood_mat=M_NAVY)
    if pb.mid:
        pb.box((0.0, 9.55, -12.6), (4.60, 0.34, 0.58), M.DarkMetal, bevel=0.015)
        pb.box((-0.75, 9.80, -12.7), (0.85, 0.22, 0.04), M.DashGlow, rot_deg=(-20, 0, 0), bevel=0.0)
        for s in (-1.0, 1.0):
            pb.box((s * 4.35, 7.35, -17.0), (1.18, 1.05, 3.45), M_ORANGE, taper_front=0.52, bevel=0.05)

    # Raked Merchant Funnel + Radar Mast + Foremast + High-Power Masthead Searchlights
    pb.cyl((0.0, 8.55, -20.2), (0.0, 10.65, -20.5), 1.15, M_NAVY, r1=1.06, segs=12 if pb.hi else 8)
    pb.cyl((0.0, 10.65, -20.5), (0.0, 11.55, -20.65), 1.06, M_ORANGE, r1=1.02, segs=12 if pb.hi else 8)
    pb.cyl((0.0, 11.55, -20.65), (0.0, 12.10, -20.75), 1.02, M.SatinBlack, r1=0.95, segs=12 if pb.hi else 8)

    pb.cyl((0.0, 11.15, -15.0), (0.0, 15.20, -15.3), 0.14, M_CREAM, r1=0.08, segs=8)
    pb.cyl((0.0, 4.10, 21.6), (0.0, 9.15, 21.4), 0.13, M_CREAM, r1=0.08, segs=8)
    pb.box((0.0, 15.25, -15.2), (0.36, 0.30, 0.36), M.Head, bevel=0.01)
    pb.box((0.0, 9.20, 21.45), (0.30, 0.24, 0.28), M.Head, bevel=0.01)
    pb.box((0.0, 4.15, -25.1), (0.52, 0.18, 0.14), M.Tail, bevel=0.01)
    if pb.mid:
        pb.box((0.0, 13.85, -15.2), (2.10, 0.18, 0.26), M_CREAM, bevel=0.012)
    return pb


MARINE_BUILDERS = {
    "Speedboat": (build_speedboat, 1.4),
    "Skiff":     (build_skiff,     1.2),
    "Sailboat":  (build_sailboat,  1.8),
    "Trawler":   (build_trawler,   2.4),
    "Yacht":     (build_yacht,     2.5),
    "Gulet":     (build_gulet,     2.8),
    "Ferry":     (build_ferry,     3.2),
    "Cargo":     (build_cargo,     4.2),
}


def export_marine_style(style, out_folder):
    clear_scene()
    fn, ao_d = MARINE_BUILDERS[style]
    groups = {
        "Body": [fn(l) for l in range(3)],
    }
    return evaluate_and_export_fbx(groups, f"{out_folder}/Marine_{style}.fbx", ao_dist=ao_d, ground_ao=False)


def export_all_ships(out_folder):
    report = {}
    for style in MARINE_STYLES:
        report[f"Marine_{style}"] = export_marine_style(style, out_folder)
    return report
