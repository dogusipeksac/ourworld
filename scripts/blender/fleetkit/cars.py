"""Blender 5.3 High-Craft 3D Automotive & Commercial Models for GRIDROAM.

Replaces procedural C# CoachMesh car patches with continuous 3D sculpted unibody shells,
flared 3D wheel-arch blisters, rolled fender lips, recessed glazed greenhouses, 3D cabins,
multi-projector headlamps, beveled grilles, and full-assembly BVHTree Ray-Cast Ambient Occlusion.
"""
import math
from mathutils import Vector
from fk import (
    FIN_GLASS,
    FIN_HEAD,
    FIN_PAINT,
    FIN_REVERSE,
    FIN_TAIL,
    FIN_TRIM,
    M,
    PartBuilder,
    clear_scene,
    evaluate_and_export_fbx,
    lerp,
    smooth01,
)

# Exact physics & wheel-hub dimensions matching Chassis.Of(CoachStyle) in CoachMesh.Cars.cs
CHASSIS = {
    "Classic":   dict(L=4.42, W=1.88, H=1.46, belt=0.940, rear=-1.58, front=0.99, roofRear=-0.99, roofFront=0.31, track=0.84, backAxle=-1.32, axle=1.38, radius=0.34, tyre=0.210),
    "Compact":   dict(L=3.90, W=1.79, H=1.51, belt=0.940, rear=-1.87, front=1.14, roofRear=-1.48, roofFront=0.40, track=0.80, backAxle=-1.22, axle=1.22, radius=0.32, tyre=0.192),
    "Executive": dict(L=4.91, W=1.93, H=1.45, belt=0.950, rear=-1.94, front=1.09, roofRear=-1.12, roofFront=0.23, track=0.85, backAxle=-1.46, axle=1.47, radius=0.35, tyre=0.235),
    "Coupe":     dict(L=4.36, W=1.96, H=1.32, belt=0.880, rear=-1.94, front=0.99, roofRear=-0.89, roofFront=0.06, track=0.87, backAxle=-1.30, axle=1.34, radius=0.34, tyre=0.240),
    "GT":        dict(L=4.58, W=2.03, H=1.22, belt=0.855, rear=-1.74, front=1.52, roofRear=-0.72, roofFront=0.44, track=0.89, backAxle=-1.39, axle=1.42, radius=0.34, tyre=0.270),
    "Utility":   dict(L=4.62, W=1.98, H=1.79, belt=1.090, rear=-2.22, front=1.23, roofRear=-1.85, roofFront=0.54, track=0.88, backAxle=-1.38, axle=1.42, radius=0.38, tyre=0.248),
    "Pickup":    dict(L=5.00, W=1.98, H=1.82, belt=1.140, rear=-0.68, front=1.34, roofRear=-0.53, roofFront=0.63, track=0.87, backAxle=-1.56, axle=1.56, radius=0.37, tyre=0.256),
    "Van":       dict(L=5.04, W=1.99, H=2.22, belt=1.180, rear=-2.47, front=1.96, roofRear=-2.33, roofFront=1.33, track=0.88, backAxle=-1.56, axle=1.58, radius=0.36, tyre=0.226),
    "Patrol":    dict(L=4.42, W=1.88, H=1.46, belt=0.940, rear=-1.58, front=0.99, roofRear=-0.99, roofFront=0.31, track=0.84, backAxle=-1.32, axle=1.38, radius=0.34, tyre=0.210),
}


def _sorted_stations(hl, back_z, front_z, r_arch, lod):
    """Generates longitudinal Z stations with exact wheel-arch endpoints & smooth arch curvature."""
    arch_segs = 16 if lod == 0 else (10 if lod == 1 else 6)
    mid_segs = 10 if lod == 0 else (6 if lod == 1 else 3)
    end_segs = 7 if lod == 0 else (4 if lod == 1 else 2)

    pts = set()

    def span(a, b, n):
        if b <= a + 1e-4:
            return
        for i in range(n + 1):
            pts.add(round(lerp(a, b, i / float(n)), 5))

    r0, r1 = back_z - r_arch, back_z + r_arch
    f0, f1 = front_z - r_arch, front_z + r_arch
    span(-hl, r0, end_segs)
    for i in range(arch_segs + 1):
        # Cosine spacing concentrates vertices near steep arch legs!
        ang = math.pi * i / float(arch_segs)
        pts.add(round(back_z - math.cos(ang) * r_arch, 5))
        pts.add(round(front_z - math.cos(ang) * r_arch, 5))
    span(r1, f0, mid_segs)
    span(f1, hl, end_segs)
    return sorted(pts)


class CarArchitect:
    """Parametric & feature-rich Blender 3D unibody car builder."""

    def __init__(self, style, lod):
        self.style = style
        self.lod = lod
        self.pb = PartBuilder(lod)
        self.c = CHASSIS[style]

        self.gt = style == "GT"
        self.coupe = style == "Coupe"
        self.sport = self.gt or self.coupe
        self.van = style == "Van"
        self.pickup = style == "Pickup"
        self.utility = style == "Utility"
        self.tall = self.van or self.pickup or self.utility
        self.classic = style == "Classic"
        self.compact = style == "Compact"
        self.exec_ = style == "Executive"
        self.patrol = style == "Patrol"

        self.hl = self.c["L"] * 0.5
        self.hw = self.c["W"] * 0.5
        self.H = self.c["H"]
        self.r = self.c["radius"]
        self.tyre = self.c["tyre"]
        self.track = self.c["track"]
        self.axle_f = self.c["axle"]
        self.axle_r = self.c["backAxle"]
        self.r_arch = self.r + (0.092 if self.tall else (0.062 if self.sport else 0.068))
        self.floor_y = 0.225 if self.tall else (0.118 if self.gt else (0.132 if self.coupe else 0.158))
        self.nose_sweep = 0.175 if self.gt else (0.145 if self.coupe else (0.088 if self.tall else (0.095 if self.classic else 0.128)))
        self.tail_sweep = 0.130 if self.sport else (0.058 if (self.van or self.pickup) else 0.096)
        self.interior_stage = 3
        self.interior_named_parts = None
        self.include_steering_wheel_in_body = True

    def plan_hw(self, z):
        """Half-width plan curve: subtle Coke-bottle waist tuck between axles + aerodynamic nose/tail taper."""
        u = abs(z) / self.hl
        end_taper = (0.135 if self.gt else (0.105 if self.coupe else (0.048 if self.tall else 0.082))) * (u ** 5.2)
        waist = (0.036 if self.sport else (0.008 if self.van else 0.018)) * math.exp(-(z * 1.15) ** 2)
        rear_haunch = (0.028 if self.sport else 0.010) * math.exp(-((z - self.axle_r * 0.92) / 0.65) ** 2)
        return self.hw * (1.0 - end_taper - waist) + rear_haunch

    def sweep_dz(self, x_norm, z):
        """Plan-view wraparound curvature at front nose & rear bumper so fascias are never flat boxes."""
        u2 = min(1.0, x_norm * x_norm)
        if z > 0.0:
            f = smooth01((z - (self.hl - 0.55)) / 0.55)
            return -self.nose_sweep * u2 * f
        else:
            f = smooth01((-z - (self.hl - 0.48)) / 0.48)
            return self.tail_sweep * u2 * f

    def belt_y(self, z):
        """Side shoulder / beltline height from tail (-hl) to nose (+hl)."""
        b = self.c["belt"]
        # Gentle dynamic rake (slightly higher at rear haunch, dipping smoothly down the hood)
        rake = -0.018 * z
        if z > self.c["front"]:
            t = smooth01((z - self.c["front"]) / max(0.25, self.hl - self.c["front"]))
            drop = (0.172 if self.gt else (0.185 if self.coupe else (0.205 if self.van else (0.105 if self.classic else 0.148)))) * (t ** 1.45)
        else:
            drop = 0.0
        if z < self.c["rear"] and not (self.van or self.utility or self.compact):
            tr = smooth01((self.c["rear"] - z) / max(0.25, self.hl + self.c["rear"]))
            rear_drop = (0.035 if self.pickup else (0.065 if self.sport else 0.082)) * (tr ** 1.55)
        else:
            rear_drop = 0.0
        haunch_kick = (0.034 if self.sport else 0.012) * math.exp(-((z - self.axle_r) / 0.58) ** 2)
        return b + rake - drop - rear_drop + haunch_kick

    def bottom_y(self, z):
        """Lower body edge: rises smoothly at front/rear bumper approach angles AND carves semicircular wheel arches."""
        y = self.floor_y
        # Approach & departure rocker kick-up at extreme ends
        if z > self.axle_f + self.r_arch:
            tf = smooth01((z - (self.axle_f + self.r_arch)) / max(0.15, self.hl - (self.axle_f + self.r_arch)))
            y += (0.016 if self.sport else (0.065 if self.tall else 0.034)) * (tf ** 1.8)
        elif z < self.axle_r - self.r_arch:
            tr = smooth01(((self.axle_r - self.r_arch) - z) / max(0.15, self.hl + (self.axle_r - self.r_arch)))
            y += (0.045 if self.sport else (0.082 if self.tall else 0.052)) * (tr ** 1.7)

        for ax in (self.axle_r, self.axle_f):
            dz = abs(z - ax)
            if dz < self.r_arch - 1e-5:
                arch_y = self.r + math.sqrt(max(0.0, self.r_arch * self.r_arch - dz * dz))
                y = max(y, arch_y)
        return y

    def fender_blister(self, z, y):
        """3D concentric muscular wheel-arch blister flare covering outer tire shoulders cleanly."""
        target_outer = self.track + self.tyre * (0.55 if self.tall else 0.535)
        base_w = self.plan_hw(z)
        need = max(0.022, target_outer - base_w + (0.024 if self.sport else (0.020 if self.tall else 0.014)))
        flare = 0.0
        for ax in (self.axle_r, self.axle_f):
            dz = (z - ax) / (self.r_arch * 1.34)
            dy = max(0.0, (y - self.r)) / (self.r_arch * 1.42)
            rad2 = dz * dz + dy * dy * 0.88
            if rad2 < 1.85:
                # Concentric ring peak right around the wheel arch lip, fading smoothly into fender & door!
                ring = math.exp(-((math.sqrt(max(0.0, rad2)) - 0.76) / 0.36) ** 2)
                cap = math.exp(-rad2 * 1.35)
                flare = max(flare, need * (0.72 * ring + 0.42 * cap))
        return flare

    def side_point(self, side, z, v):
        """Evaluates 3D car flank cross-section at longitudinal z and vertical parameter v in [0..1].
        v=0: inner rolled arch/rocker lip; v=0.10: bottom edge; v=0.55: door belly; v=0.82: crisp shoulder crease; v=1.0: top fender/sill seam."""
        yb = self.bottom_y(z)
        yt = self.belt_y(z)
        span = max(0.08, yt - yb)
        bw = self.plan_hw(z)

        # In-arch factor (1 over wheel arch, 0 on doors/bumpers)
        in_arch = 0.0
        for ax in (self.axle_r, self.axle_f):
            in_arch = max(in_arch, 1.0 - smooth01((abs(z - ax) - self.r_arch * 0.92) / 0.18))
        end_fade = 1.0 - (abs(z) / self.hl) ** 6.0

        if v <= 0.10:
            # Rolled 3.2cm inner fender-arch / rocker return lip so arches have tangible 3D metal thickness!
            t = v / 0.10
            y = yb + (1.0 - t) * 0.006
            x_base = bw - (1.0 - t) * (0.042 if in_arch > 0.5 else 0.065)
            blister = self.fender_blister(z, yb) * (0.65 + 0.35 * t)
            x = x_base + blister - (1.0 - in_arch) * 0.036 * end_fade
        else:
            h = (v - 0.10) / 0.90  # 0 at lower rocker/arch lip -> 1 at upper beltline/fender crown
            y = lerp(yb, yt, h)
            # Automotive S-section door profile: tucked rocker -> lower door hollow -> full mid-body -> crisp shoulder bone -> curved top crown!
            rocker_tuck = -0.042 * ((1.0 - h) ** 1.7) * (1.0 - in_arch)
            door_hollow = -(0.020 if self.sport else 0.013) * math.exp(-((h - 0.28) / 0.16) ** 2) * (1.0 - in_arch) * end_fade
            mid_barrel = 0.018 * math.sin(math.pi * min(1.0, h * 1.08))
            shoulder_bone = (0.020 if self.sport else 0.015) * math.exp(-((h - 0.78) / 0.09) ** 2) * end_fade
            top_crown_tuck = -0.062 * (max(0.0, (h - 0.80) / 0.20) ** 1.65)
            blister = self.fender_blister(z, y) * (1.0 - 0.45 * max(0.0, (h - 0.75) / 0.25))
            x = bw + rocker_tuck + door_hollow + mid_barrel + shoulder_bone + top_crown_tuck + blister

        dz = self.sweep_dz(x / max(0.3, self.hw), z)
        return Vector((side * x, y, z + dz))

    def hood_deck_y(self, x_norm, z):
        """Top height of hood (z >= front) or rear trunk deck (z <= rear) at normalized lateral x_norm in [-1..1]."""
        u = abs(x_norm)
        base = self.belt_y(z)
        # Match side_point(v=1.0) at u=1.0, and rise smoothly into a sculpted hood/trunk crown toward u=0!
        crown = (0.044 if not self.gt else -0.028) * (1.0 - u * u)
        if z > self.c["front"]:
            # Sculpted hood power-dome / twin character lines!
            t_hood = smooth01((z - self.c["front"]) / max(0.25, self.hl - self.c["front"]))
            if self.gt:
                # Exotic GT fender crests + sunken aero center hood channel
                fender_crest = 0.056 * math.exp(-((u - 0.72) / 0.17) ** 2) * (1.0 - 0.35 * t_hood)
                crown += fender_crest
            elif self.pickup or self.coupe:
                dome = 0.036 * (1.0 - smooth01((u - 0.38) / 0.14)) * math.sin(math.pi * min(1.0, t_hood * 1.1 + 0.12))
                crease = 0.012 * math.exp(-((u - 0.62) / 0.08) ** 2)
                crown += dome + crease
            else:
                crease = 0.014 * math.exp(-((u - 0.64) / 0.09) ** 2) * (1.0 - 0.4 * t_hood)
                crown += crease
        return base + crown

    def deck_point(self, x_norm, z):
        edge_r = self.side_point(1.0, z, 1.0)
        x = x_norm * edge_r.x
        y = self.hood_deck_y(x_norm, z)
        # Force exact stitch at |x_norm| == 1.0 with side_point(v=1.0)!
        u = abs(x_norm)
        y = lerp(y, edge_r.y, u ** 6)
        dz = self.sweep_dz(x / max(0.3, self.hw), z)
        z_out = lerp(z + dz, edge_r.z, u ** 6)
        return Vector((x, y, z_out))

    def roof_hw_factor(self):
        return 0.855 if self.tall else (0.710 if self.gt else (0.735 if self.coupe else 0.790))

    def roof_point(self, x_norm, t):
        """Roof surface for x_norm in [-1..1], t in [0 (roofRear) .. 1 (roofFront)]."""
        z = lerp(self.c["roofRear"], self.c["roofFront"], t)
        top_f = self.roof_hw_factor()
        plan_taper = 1.0 - (0.055 if not self.van else 0.022) * ((2.0 * t - 1.0) ** 2)
        x = x_norm * self.hw * top_f * plan_taper
        u = abs(x_norm)
        double_bubble = (-0.016 * math.exp(-(u / 0.24) ** 2)) if self.coupe or self.gt else 0.0
        y = (
            self.H
            - (0.050 if not self.van else 0.036) * (u ** 2.1)
            - (0.028 if not self.van else 0.016) * ((2.0 * t - 1.0) ** 2)
            + double_bubble
        )
        dz = -0.038 * (u * u) if t > 0.5 else 0.022 * (u * u)
        return Vector((x, y, z + dz * abs(2.0 * t - 1.0)))

    def build_all(self):
        self.pb.compact_bevels = True
        pb = self.pb
        z_stats = _sorted_stations(self.hl, self.axle_r, self.axle_f, self.r_arch, self.lod)

        # 1. AO Tire Blockers so wheel arches & underbody bake rich realistic tire shadows
        for side in (-1.0, 1.0):
            for ax in (self.axle_r, self.axle_f):
                pb.add_ao_proxy_cylinder_x((side * self.track, self.r, ax), self.r, self.tyre)

        # 2. Continuous 3D Left & Right Sculpted Body Flanks (with real semicircular wheel openings & fender flares)
        v_samples = [0.0, 0.10, 0.20, 0.34, 0.48, 0.63, 0.76, 0.84, 0.93, 1.0] if pb.hi else (
            [0.0, 0.10, 0.30, 0.56, 0.80, 0.92, 1.0] if pb.mid else [0, 0.16, 0.45, 0.74, 0.9, 1.0]
        )
        for side in (-1.0, 1.0):
            flank_rings = []
            for z in z_stats:
                flank_rings.append([self.side_point(side, z, v) for v in v_samples])
            pb.loft(flank_rings, M.Paint, auto_angle=46.0, outward_hint=(side, 0.12, 0.0))

        # 3. Sculpted Hood & Front Wraparound Fascia
        nx = 14 if pb.hi else (8 if pb.mid else 8)
        xs = [-1.0 + 2.0 * i / float(nx) for i in range(nx + 1)]
        hood_nz = 10 if pb.hi else (6 if pb.mid else 3)
        hood_rings = []
        for j in range(hood_nz + 1):
            z = lerp(self.c["front"], self.hl, j / float(hood_nz))
            hood_rings.append([self.deck_point(xn, z) for xn in xs])
        pb.loft(hood_rings, M.Paint, auto_angle=46.0, outward_hint=(0.0, 1.0, 0.15))

        # Curved 3D Front Bumper Skin (watertight zero-gap stitch onto flank_rings[-1] at |xn|==1 and hood[-1] at t==1!)
        fb_rows = 7 if pb.hi else (4 if pb.mid else 3)
        front_rings = []
        for j in range(fb_rows + 1):
            t = j / float(fb_rows)  # 0 = lower chin underbody -> 1 = hood leading edge
            v_flank = 0.10 + 0.90 * t
            row = []
            for xn in xs:
                u = abs(xn)
                s_xn = 1.0 if xn >= 0.0 else -1.0
                top_p = self.deck_point(xn, self.hl)
                flank_p = self.side_point(s_xn, self.hl, v_flank)
                if t == 1.0:
                    row.append(top_p)
                    continue
                center_y = lerp(self.bottom_y(self.hl) - 0.008, top_p.y, t)
                y = lerp(center_y, flank_p.y, u ** 4)
                x = s_xn * lerp(u * flank_p.x * s_xn, flank_p.x * s_xn, u ** 4)
                # Forward bumper protrusion fades cleanly to 0 at |xn|==1 so corners stitch seamlessly into fenders!
                protrude = (0.052 * math.sin(math.pi * min(1.0, t * 1.05)) + (0.016 if t < 0.32 else 0.0) - (0.024 if t < 0.08 else 0.0)) * (1.0 - u * u)
                z_base = lerp(top_p.z, flank_p.z, u ** 4)
                row.append(Vector((x, y, z_base + protrude)))
            front_rings.append(row)
        pb.loft(front_rings, M.Paint, auto_angle=48.0, outward_hint=(0.0, 0.05, 1.0))

        # 4. Rear Trunk Deck OR Open 3D Pickup Cargo Bed + Wraparound Rear Bumper
        if self.pickup:
            self._build_pickup_bed(xs)
        else:
            rear_z0 = -self.hl
            rear_z1 = self.c["rear"]
            if rear_z1 > rear_z0 + 0.04:
                rdeck_nz = 7 if pb.hi else (4 if pb.mid else 2)
                rdeck_rings = []
                for j in range(rdeck_nz + 1):
                    t = j / float(rdeck_nz)
                    z = lerp(rear_z0, rear_z1, t)
                    row = []
                    for xn in xs:
                        p = self.deck_point(xn, z)
                        # Integrated Coupe ducktail lip spoiler at trunk trailing edge!
                        if self.coupe and t < 0.28:
                            lip = (1.0 - t / 0.28) ** 1.4
                            p = p + Vector((0.0, 0.038 * lip * (1.0 - 0.35 * xn * xn), -0.022 * lip))
                        row.append(p)
                    rdeck_rings.append(row)
                pb.loft(rdeck_rings, M.Paint, auto_angle=44.0, outward_hint=(0.0, 1.0, -0.15))

        # Curved 3D Rear Bumper Skin (watertight zero-gap stitch onto flank_rings[0] at |xn|==1!)
        rb_rows = 6 if pb.hi else (4 if pb.mid else 3)
        rear_rings = []
        for j in range(rb_rows + 1):
            t = j / float(rb_rows)
            v_flank = 0.10 + (0.28 if self.pickup else 0.90) * t
            row = []
            for xn in xs:
                u = abs(xn)
                s_xn = 1.0 if xn >= 0.0 else -1.0
                top_p = self.deck_point(xn, -self.hl)
                if self.pickup:
                    fl_top = self.side_point(s_xn, -self.hl, 0.38)
                    top_p = Vector((xn * abs(fl_top.x), self.floor_y + 0.26, top_p.z))
                if t == 1.0:
                    row.append(top_p)
                    continue
                flank_p = self.side_point(s_xn, -self.hl, v_flank)
                center_y = lerp(self.bottom_y(-self.hl) - 0.008, top_p.y, t)
                y = lerp(center_y, flank_p.y, u ** 4)
                x = s_xn * lerp(u * abs(flank_p.x), abs(flank_p.x), u ** 4)
                protrude = (0.046 * math.sin(math.pi * min(1.0, t * 1.1)) - (0.022 if t < 0.10 else 0.0)) * (1.0 - u * u)
                z_base = lerp(top_p.z, flank_p.z, u ** 4)
                row.append(Vector((x, y, z_base - protrude)))
            rear_rings.append(row)
        pb.loft(rear_rings, M.Paint, auto_angle=48.0, outward_hint=(0.0, -0.05, -1.0))

        # 5. Deep Dark Wheel Wells, Underbody Pan & Coilover Struts
        self._build_underbody_and_wheel_wells()

        # 6. Greenhouse: Double-Curved Roof, A/B/C/D Pillars & Recessed Curved Glass
        self._build_greenhouse(xs)

        # 7. Interior 3D Cabin (Dashboard, Steering Wheel, Seats, Console)
        if pb.mid:
            self._build_interior()

        # 8. Signature Front Grille, Multi-Projector Headlamps, Taillamps, Mirrors, Handles, Exhausts & Trim
        self._build_front_face()
        self._build_rear_face()
        if pb.mid:
            self._build_side_hardware()
        self._build_style_signatures()

        return pb

    def _build_pickup_bed(self, xs):
        pb = self.pb
        z_back = -self.hl + 0.04
        z_cab = self.c["rear"] - 0.03
        bed_floor_y = self.floor_y + 0.32
        inner_hw = self.hw * 0.74

        # Stamped exterior tailgate (M.Paint)
        tg_rings = []
        for t in (0.0, 0.45, 0.88, 1.0):
            y = lerp(self.floor_y + 0.25, self.belt_y(-self.hl), t)
            row = []
            for xn in xs:
                edge = self.side_point(1.0, -self.hl, 0.25 + 0.75 * t)
                dz = self.sweep_dz(xn, -self.hl) - (0.014 if 0.35 < t < 0.82 and abs(xn) < 0.72 else 0.0)
                row.append(Vector((xn * edge.x, y, -self.hl + dz)))
            tg_rings.append(row)
        pb.loft(tg_rings, M.Paint, auto_angle=38.0, outward_hint=(0.0, 0.0, -1.0))

        # Inner cargo bedliner walls, bed rail caps, and ribbed steel cargo floor!
        pb.box((0.0, bed_floor_y - 0.03, (z_back + z_cab) * 0.5), (inner_hw * 2.04, 0.06, z_cab - z_back + 0.06), M.DarkMetal, bevel=0.005)
        if pb.hi:
            for r_i in range(-5, 6):
                pb.box((r_i * 0.125, bed_floor_y + 0.008, (z_back + z_cab) * 0.5), (0.055, 0.016, z_cab - z_back - 0.10), M.SatinBlack, bevel=0.003)
        # Inner bedside walls + top black bedrail caps + inner wheel tubs
        for side in (-1.0, 1.0):
            top_y = self.belt_y(-1.5)
            pb.box((side * (inner_hw + 0.02), (bed_floor_y + top_y) * 0.5, (z_back + z_cab) * 0.5),
                   (0.05, top_y - bed_floor_y, z_cab - z_back), M.SatinBlack, bevel=0.005)
            pb.box((side * (self.hw * 0.85), top_y + 0.014, (z_back + z_cab) * 0.5),
                   (0.16, 0.032, z_cab - z_back + 0.04), M.SatinBlack, bevel=0.008)
            # Inner cargo wheel-arch tub
            pb.cyl((side * (inner_hw - 0.14), bed_floor_y + 0.02, self.axle_r),
                   (side * (inner_hw + 0.03), bed_floor_y + 0.02, self.axle_r), 0.34, M.SatinBlack, segs=16 if pb.hi else 10)
        # Cab rear bulkhead wall & tailgate inner liner
        pb.box((0.0, (bed_floor_y + self.belt_y(z_cab)) * 0.5, z_cab), (self.hw * 1.76, self.belt_y(z_cab) - bed_floor_y + 0.04, 0.07), M.Paint, bevel=0.008)
        pb.box((0.0, (bed_floor_y + self.belt_y(-self.hl)) * 0.5, z_back + 0.03), (inner_hw * 2.0, self.belt_y(-self.hl) - bed_floor_y, 0.05), M.SatinBlack, bevel=0.005)
        # Tubular black off-road sports roll-bar / chase rack behind the cab!
        if pb.mid:
            rb_y0 = self.belt_y(z_cab) + 0.02
            rb_y1 = self.H - 0.03
            pb.tube([
                (-inner_hw * 0.90, rb_y0, z_cab - 0.10),
                (-self.hw * 0.70, rb_y1, z_cab - 0.06),
                (self.hw * 0.70, rb_y1, z_cab - 0.06),
                (inner_hw * 0.90, rb_y0, z_cab - 0.10),
            ], 0.034, M.SatinBlack, smooth_path=False)
            for side in (-1.0, 1.0):
                pb.tube([
                    (side * self.hw * 0.66, rb_y1 - 0.03, z_cab - 0.08),
                    (side * inner_hw * 0.88, rb_y0, z_cab - 0.88),
                ], 0.028, M.SatinBlack, smooth_path=False)

    def _build_underbody_and_wheel_wells(self):
        pb = self.pb
        # Solid dark underbody chassis tray so zero daylight leaks underneath
        pb.box((0.0, self.floor_y + 0.04, 0.0), (self.hw * 1.44, 0.08, self.c["L"] * 0.90), M.DeepWell, bevel=0.0)

        arch_n = 16 if pb.hi else (10 if pb.mid else 6)
        well_depth = 0.34
        for side in (-1.0, 1.0):
            for ax in (self.axle_r, self.axle_f):
                outer_ring = []
                inner_ring = []
                inner_x = side * max(0.32, self.track - self.tyre * 0.72)
                for i in range(arch_n + 1):
                    ang = math.pi * i / float(arch_n)
                    z = ax - math.cos(ang) * self.r_arch
                    y = self.r + math.sin(ang) * self.r_arch
                    p_lip = self.side_point(side, z, 0.0)
                    outer_ring.append(Vector((p_lip.x, max(self.floor_y, y - 0.004), z)))
                    inner_ring.append(Vector((inner_x, max(self.floor_y, y - 0.015), z)))
                pb.loft([outer_ring, inner_ring], M.DeepWell, auto_angle=50.0, outward_hint=(0.0, -1.0, 0.0))
                # Inner vertical wheel-house splash wall blocking cross-car daylight!
                pb.box((inner_x, self.r + self.r_arch * 0.32, ax), (0.03, self.r_arch * 1.35, self.r_arch * 2.04), M.DeepWell, bevel=0.0)

                # Visible lower control arm + coilover strut inside wheel arch
                if pb.mid:
                    pb.cyl((side * 0.44, self.r - 0.05, ax), (side * self.track, self.r - 0.02, ax), 0.026, M.Gunmetal, segs=8)
                    top_strut = (side * (self.track - 0.16), self.r + self.r_arch * 0.88, ax - 0.03)
                    bot_strut = (side * (self.track - 0.09), self.r + 0.04, ax)
                    pb.cyl(bot_strut, top_strut, 0.024, M.Steel, segs=8)
                    if pb.hi:
                        spring_mat = M.BremboRed if (self.sport or self.pickup) else M.DarkMetal
                        for k in range(5):
                            u = 0.22 + 0.13 * k
                            p0 = Vector(bot_strut).lerp(Vector(top_strut), u)
                            p1 = Vector(bot_strut).lerp(Vector(top_strut), u + 0.065)
                            pb.cyl(p0, p1, 0.042, spring_mat, segs=10)

    def _build_greenhouse(self, xs):
        pb = self.pb
        nt = 10 if pb.hi else (6 if pb.mid else 3)

        # 1. Double-Curved 3D Roof Panel
        roof_rings = []
        for j in range(nt + 1):
            t = j / float(nt)
            roof_rings.append([self.roof_point(xn, t) for xn in xs])
        pb.loft(roof_rings, M.Paint, auto_angle=45.0, outward_hint=(0.0, 1.0, 0.0))

        # Subtle dark roof ditch moldings along roof cant-rails
        if pb.mid and not self.van:
            for side in (-1.0, 1.0):
                pts = [self.roof_point(side * 0.90, j / 6.0) + Vector((0.0, 0.003, 0.0)) for j in range(7)]
                pb.tube(pts, 0.009, M.SatinBlack, segs=6, smooth_path=False)

        # 2. Curved Recessed Front Windshield (M.Glass) + Black Ceramic Frit Border
        ws_rows = 5 if pb.hi else 3
        ws_rings = []
        for j in range(ws_rows + 1):
            h = j / float(ws_rows)
            row = []
            for xn in xs:
                u = abs(xn)
                sill = self.deck_point(xn * 0.91, self.c["front"])
                top = self.roof_point(xn * 0.93, 1.0)
                bow = 0.042 * math.sin(math.pi * h) * (1.0 - 0.55 * u * u)
                p = sill.lerp(top, h) + Vector((0.0, 0.006 * math.sin(math.pi * h), bow - 0.012))
                row.append(p)
            ws_rings.append(row)
        pb.loft(ws_rings, M.Glass, auto_angle=48.0, outward_hint=(0.0, 0.45, 1.0))
        # Cowl black wiper plenum tray at base of windshield
        if pb.mid:
            cowl_a = [self.deck_point(xn * 0.92, self.c["front"] + 0.05) + Vector((0, 0.002, 0)) for xn in xs]
            cowl_b = [self.deck_point(xn * 0.92, self.c["front"] - 0.04) - Vector((0, 0.008, 0)) for xn in xs]
            pb.loft([cowl_b, cowl_a], M.SatinBlack, outward_hint=(0.0, 1.0, 0.2))

        # 3. Rear Window (M.Glass) OR Louvered GT Mid-Engine Deck + Glass Engine Window OR Van Barn-Door Glass
        if self.van:
            self._build_van_rear_doors()
        elif self.gt:
            self._build_gt_engine_deck(xs)
        else:
            rw_rows = 4 if pb.hi else 2
            rw_rings = []
            for j in range(rw_rows + 1):
                h = j / float(rw_rows)
                row = []
                for xn in xs:
                    u = abs(xn)
                    sill = self.deck_point(xn * 0.89, self.c["rear"])
                    if self.pickup:
                        sill = Vector((xn * self.hw * 0.80, self.belt_y(self.c["rear"]), self.c["rear"]))
                    top = self.roof_point(xn * 0.92, 0.0)
                    bow = -0.032 * math.sin(math.pi * h) * (1.0 - 0.5 * u * u)
                    row.append(sill.lerp(top, h) + Vector((0.0, 0.0, bow + 0.012)))
                rw_rings.append(row)
            pb.loft(rw_rings, M.Glass, auto_angle=48.0, outward_hint=(0.0, 0.35, -1.0))

        # 4. Sculpted 3D A-Pillars, C/D-Pillars, Window Surrounds & Tumbled-In Side Glass
        frame_mat = M.Chrome if (self.classic or self.exec_) else M.SatinBlack
        for side in (-1.0, 1.0):
            def side_pane(t_long, h_vert, inset=0.0):
                z_sill = lerp(self.c["rear"], self.c["front"], t_long)
                sill = self.side_point(side, z_sill, 1.0)
                top = self.roof_point(side, t_long)
                bulge = side * (0.030 * math.sin(math.pi * h_vert) - inset)
                return sill.lerp(top, h_vert) + Vector((bulge, 0.0, 0.0))

            # Painted 3D A-pillar (tapers cleanly from front fender cowl up to front roof corner)
            ap_rings = []
            for h in (0.0, 0.33, 0.67, 1.0):
                w_t = lerp(0.068, 0.042, h)
                p_front = self.deck_point(side * 0.93, self.c["front"]).lerp(self.roof_point(side * 0.96, 1.0), h)
                p_outer = side_pane(1.0, h, inset=-0.005)
                p_back = side_pane(1.0 - w_t, h, inset=0.002)
                ap_rings.append([p_front, p_outer, p_back])
            pb.loft(ap_rings, M.Paint, auto_angle=42.0, outward_hint=(side, 0.35, 0.5))

            # Painted 3D C-pillar / Rear Quarter Sail Buttress (OR full vertical Euro cargo box sides on Van!)
            c_span = 0.68 if self.van else (0.28 if self.gt else (0.19 if self.coupe else (0.11 if self.pickup else 0.14)))
            cp_steps = 5 if pb.hi else 3
            if self.van:
                # Full vertical painted cargo van body wall from rear D-pillar (t=0) straight to cab B-pillar (t=0.68)!
                van_cols = 8 if pb.hi else 4
                van_rings = []
                for ci in range(van_cols + 1):
                    tl = lerp(0.0, c_span, ci / float(van_cols))
                    row = []
                    for j in range(cp_steps + 1):
                        h = j / float(cp_steps)
                        # Pressed panel stamping recess along cargo van flank!
                        panel_recess = 0.014 if (0.14 < h < 0.84 and 0.05 < tl < c_span - 0.04) else -0.004
                        if ci == 0:
                            p_base = self.deck_point(side * 0.94, self.c["rear"]).lerp(self.roof_point(side * 0.96, 0.0), h)
                            row.append(p_base)
                        else:
                            row.append(side_pane(tl, h, inset=panel_recess))
                    van_rings.append(row)
                pb.loft(van_rings, M.Paint, auto_angle=38.0, outward_hint=(side, 0.15, 0.0))
            else:
                cp_rings = []
                for j in range(cp_steps + 1):
                    h = j / float(cp_steps)
                    # Hofmeister taper: wider at beltline haunch, narrower at roof corner!
                    t_inner = c_span * lerp(1.15, 0.68, h)
                    p_rear = (
                        Vector((side * self.hw * 0.84, lerp(self.belt_y(self.c["rear"]), self.H - 0.03, h), lerp(self.c["rear"], self.c["roofRear"], h)))
                        if self.pickup else
                        self.deck_point(side * 0.92, self.c["rear"]).lerp(self.roof_point(side * 0.96, 0.0), h)
                    )
                    p_outer = side_pane(t_inner * 0.35, h, inset=-0.005)
                    p_front = side_pane(t_inner, h, inset=0.003)
                    cp_rings.append([p_rear, p_outer, p_front])
                pb.loft(cp_rings, M.Paint, auto_angle=42.0, outward_hint=(side, 0.25, -0.35))

            # Recessed Curved Side Window Glass (DLO)
            g_t0 = c_span * (1.01 if self.van else 0.92)
            g_t1 = 0.955
            gt_n = 8 if pb.hi else (5 if pb.mid else 3)
            gh_n = 4 if pb.hi else 2
            glass_rings = []
            for i in range(gt_n + 1):
                tl = lerp(g_t0, g_t1, i / float(gt_n))
                glass_rings.append([side_pane(tl, j / float(gh_n), inset=0.014) for j in range(gh_n + 1)])
            pb.loft(glass_rings, M.Glass, auto_angle=48.0, outward_hint=(side, 0.15, 0.0))

            # Gloss-black B-pillar divider & lower chrome/black beltline sill molding
            if pb.mid:
                if not (self.sport or self.van):
                    b_t = 0.56 if self.pickup else 0.49
                    bp_rings = [
                        [side_pane(b_t - 0.024, h, inset=0.008), side_pane(b_t + 0.024, h, inset=0.008)]
                        for h in (0.02, 0.5, 0.98)
                    ]
                    pb.loft(bp_rings, M.SatinBlack, outward_hint=(side, 0.15, 0.0))
                if self.utility:
                    d_t = 0.27
                    dp_rings = [
                        [side_pane(d_t - 0.018, h, inset=0.008), side_pane(d_t + 0.018, h, inset=0.008)]
                        for h in (0.02, 0.5, 0.98)
                    ]
                    pb.loft(dp_rings, M.SatinBlack, outward_hint=(side, 0.15, 0.0))

                # Crisp window beltline & upper cant-rail trim strip
                sill_pts = [side_pane(lerp(g_t0 * 0.85, 0.97, k / 7.0), 0.015, inset=-0.004) for k in range(8)]
                pb.tube(sill_pts, 0.010, frame_mat, segs=6, smooth_path=False)
                top_pts = [side_pane(lerp(g_t0 * 0.75, 0.97, k / 7.0), 0.985, inset=-0.003) for k in range(8)]
                pb.tube(top_pts, 0.009, frame_mat, segs=6, smooth_path=False)

    def _build_van_rear_doors(self):
        pb = self.pb
        z_bot = self.c["rear"]
        z_top = self.c["roofRear"]
        y0 = self.belt_y(z_bot) + 0.02
        y1 = self.H - 0.05
        # Solid painted outer rear D-pillar frames + upper header + twin recessed barn-door windows!
        for side in (-1.0, 1.0):
            sill_edge = self.deck_point(side * 0.94, z_bot)
            roof_edge = self.roof_point(side * 0.96, 0.0)
            in_bot = Vector((side * (self.hw * 0.68), y0, z_bot))
            in_top = Vector((side * (self.hw * 0.64), y1, z_top))
            xa_b, xb_b = (sill_edge, in_bot) if side < 0 else (in_bot, sill_edge)
            xa_t, xb_t = (roof_edge, in_top) if side < 0 else (in_top, roof_edge)
            pb.loft([[xa_b, xb_b], [xa_t, xb_t]], M.Paint, outward_hint=(0.0, 0.1, -1.0))

            gx_in = side * 0.052
            gxa_b, gxb_b = (in_bot.x, gx_in) if side < 0 else (gx_in, in_bot.x)
            gxa_t, gxb_t = (in_top.x, gx_in) if side < 0 else (gx_in, in_top.x)
            pb.loft([
                [Vector((gxa_b, y0, z_bot + 0.012)), Vector((gxb_b, y0, z_bot + 0.012))],
                [Vector((gxa_t, y1 - 0.03, z_top + 0.012)), Vector((gxb_t, y1 - 0.03, z_top + 0.012))],
            ], M.Glass, outward_hint=(0.0, 0.1, -1.0))
            if pb.mid:
                for hy, hz in ((0.64, -self.hl - 0.018), (1.52, lerp(z_bot, z_top, 0.35) - 0.018)):
                    pb.box((side * (self.hw * 0.84), hy, hz), (0.042, 0.075, 0.032), M.SatinBlack, bevel=0.005)
        # Central barn-door painted mullion & top roof header
        pb.loft([
            [Vector((-0.058, y0 - 0.02, z_bot)), Vector((0.058, y0 - 0.02, z_bot))],
            [Vector((-0.058, y1 + 0.02, z_top)), Vector((0.058, y1 + 0.02, z_top))],
        ], M.Paint, outward_hint=(0.0, 0.1, -1.0))
        if pb.mid:
            pb.cyl((0.0, self.floor_y + 0.25, -self.hl - 0.014), (0.0, y1, z_top - 0.008), 0.009, M.SatinBlack, segs=6)
            pb.box((-0.11, 1.04, -self.hl - 0.022), (0.035, 0.15, 0.030), M.SatinBlack, bevel=0.004)

    def _build_gt_engine_deck(self, xs):
        pb = self.pb
        # Glass central mid-engine showcase pane + stepped carbon engine louvers + twin flying buttresses
        z0, z1 = self.c["rear"], self.c["roofRear"]
        g_rings = []
        for h in (0.0, 0.5, 1.0):
            z = lerp(z0 + 0.12, z1, h)
            y = lerp(self.belt_y(z0) + 0.04, self.H - 0.04, h)
            hw_g = lerp(0.32, 0.42, h)
            g_rings.append([Vector((-hw_g, y - 0.012, z)), Vector((hw_g, y - 0.012, z))])
        pb.loft(g_rings, M.Glass, outward_hint=(0.0, 0.85, -0.5))

        if pb.mid:
            for k in range(5):
                t = (k + 0.5) / 5.0
                z = lerp(z0 + 0.08, z1 - 0.06, t)
                y = lerp(self.belt_y(z0) + 0.045, self.H - 0.045, t)
                for side in (-1.0, 1.0):
                    pb.box((side * 0.46, y, z), (0.20, 0.018, 0.075), M.Carbon, rot_deg=(18.0, 0, -8.0 * side), bevel=0.003)

    def _build_interior(self):
        from interior import build_car_interior
        build_car_interior(
            self,
            stage=self.interior_stage,
            named_parts=self.interior_named_parts,
            include_steering_wheel=self.include_steering_wheel_in_body,
        )

    def _build_front_face(self):
        pb = self.pb
        z_nose = self.hl + 0.032
        y_top = self.belt_y(self.hl)

        # 1. Recessed Front Radiator Grille
        gw = self.hw * (0.94 if self.exec_ else (1.08 if self.pickup else (0.98 if self.sport else 0.84)))
        gh = 0.18 if self.sport else (0.31 if (self.exec_ or self.pickup or self.utility) else 0.22)
        gy = (self.floor_y + 0.16) if self.gt else (y_top - gh * 0.5 - (0.04 if self.exec_ else 0.06))
        gz = z_nose + (0.014 if not self.gt else 0.008)

        frame_mat = M.Chrome if (self.classic or self.exec_) else (M.Carbon if self.sport else M.SatinBlack)
        pb.box((0.0, gy, gz - 0.012), (gw + 0.05, gh + 0.045, 0.055), frame_mat, bevel=0.014)
        pb.box((0.0, gy, gz + 0.002), (gw, gh, 0.042), M.DeepWell, bevel=0.008)

        if pb.mid:
            if self.exec_:
                # Luxury S-Class / Rolls vertical chrome waterfall slats + hood crest
                slats = 13 if pb.hi else 7
                for i in range(slats):
                    sx = lerp(-gw * 0.45, gw * 0.45, i / float(slats - 1))
                    pb.box((sx, gy, gz + 0.020 - 0.018 * (sx / (gw * 0.5)) ** 2), (0.013, gh * 0.90, 0.018), M.Chrome, bevel=0.002)
                if pb.hi:
                    pb.cyl((0.0, y_top + 0.01, self.hl - 0.04), (0.0, y_top + 0.052, self.hl - 0.04), 0.006, M.Chrome, segs=6)
                    pb.cyl((0.0, y_top + 0.062, self.hl - 0.04), (0.0, y_top + 0.062, self.hl - 0.034), 0.020, M.Chrome, segs=12)
            elif self.classic:
                # Vintage chrome horizontal bars + central iconic twin-kidney/shield chrome motif
                for k in (-1, 0, 1):
                    pb.box((0.0, gy + k * 0.052, gz + 0.018), (gw * 0.94, 0.014, 0.018), M.Chrome, bevel=0.003)
                pb.box((0.0, gy, gz + 0.022), (0.19, gh + 0.05, 0.028), M.Chrome, bevel=0.012)
                pb.box((0.0, gy, gz + 0.028), (0.13, gh - 0.01, 0.022), M.DeepWell, bevel=0.006)
            elif self.pickup:
                # Raptor bold twin crossbar + 3 glowing amber pre-runner marker LEDs!
                pb.box((0.0, gy, gz + 0.022), (gw * 0.96, 0.078, 0.026), M.Gunmetal, bevel=0.008)
                for mx in (-0.18, 0.0, 0.18):
                    pb.box((mx, gy + gh * 0.36, gz + 0.024), (0.052, 0.022, 0.018), M.Amber, bevel=0.003)
            elif self.compact:
                # Hot-hatch GTI red accent stripe + twin gloss bars
                pb.box((0.0, gy - gh * 0.32, gz + 0.022), (gw * 1.12, 0.018, 0.018), M.BremboRed, bevel=0.003)
                pb.box((0.0, gy + 0.02, gz + 0.020), (gw * 0.95, 0.022, 0.018), M.Alloy, bevel=0.003)
            else:
                for k in (-1, 0, 1):
                    pb.box((0.0, gy + k * (gh * 0.28), gz + 0.018), (gw * 0.94, 0.018, 0.018), M.Gunmetal if self.patrol else M.Alloy, bevel=0.003)

        # Lower front bumper air dam & side brake cooling intakes
        if pb.mid and not self.classic:
            low_y = self.floor_y + (0.13 if self.tall else 0.085)
            pb.box((0.0, low_y, z_nose - 0.010), (gw * 1.10, 0.10, 0.045), M.DeepWell, bevel=0.008)
            for side in (-1.0, 1.0):
                ix = side * self.hw * 0.64
                iz = self.hl + self.sweep_dz(0.64, self.hl) + 0.012
                pb.box((ix, low_y + 0.035, iz), (0.28, 0.12 if not self.tall else 0.15, 0.048), M.Carbon if self.sport else M.SatinBlack, rot_deg=(0, 16.0 * side, 0), bevel=0.010)
                if self.tall and pb.hi:
                    pb.cyl((ix, low_y + 0.035, iz + 0.008), (ix, low_y + 0.035, iz + 0.026), 0.035, M.Head, segs=12)

        # 2. Flush Wraparound Multi-Projector Jewel Headlamps (M.Head) — +yaw sweeps outer corner backward along nose!
        for side in (-1.0, 1.0):
            hx = side * self.hw * (0.68 if self.sport else 0.66)
            hy = y_top - (0.068 if self.sport else (0.115 if self.classic else 0.095))
            hz = self.hl + self.sweep_dz(abs(hx) / self.hw, self.hl) + 0.016
            hz += .028 if self.sport else .012
            yaw = 18.0 * side

            if self.classic:
                # Iconic Quad Round Jewel Headlamps in Chrome Bezels + Corner Amber Indicators!
                pb.box((side * self.hw * 0.64, hy, hz - 0.004), (0.42, 0.165, 0.048), M.SatinBlack, rot_deg=(0, 10.0 * side, 0), bevel=0.012)
                for k, ox in enumerate((-0.092, 0.092)):
                    lx = side * (self.hw * 0.63 + ox)
                    lz = self.hl + self.sweep_dz(abs(lx) / self.hw, self.hl) + 0.024
                    rad = 0.068 if k == 1 else 0.058
                    pb.cyl((lx, hy, lz - 0.018), (lx, hy, lz + 0.016), rad + 0.010, M.Chrome, segs=18 if pb.hi else 10)
                    pb.cyl((lx, hy, lz + 0.004), (lx, hy, lz + 0.022), rad, M.Head, r1=rad * 0.86, segs=18 if pb.hi else 10)
                if pb.mid:
                    ax_x = side * (self.hw * 0.86)
                    az = self.hl + self.sweep_dz(0.86, self.hl) + 0.006
                    pb.box((ax_x, hy, az), (0.072, 0.11, 0.055), M.Amber, rot_deg=(0, 28.0 * side, 0), bevel=0.008)
            else:
                lw = 0.39 if not self.gt else 0.37
                lh = 0.092 if self.gt else (0.110 if self.coupe else (0.168 if (self.pickup or self.utility) else 0.128))
                tilt_z = -6.0 * side if self.sport else -2.5 * side
                # Flush dark headlamp housing + bright chrome inner reflector shelf
                pb.box((hx, hy, hz - 0.012), (lw, lh, 0.068), M.SatinBlack, rot_deg=(6.0, yaw, tilt_z), bevel=0.014)
                if pb.mid:
                    pb.box((hx, hy - lh * 0.06, hz + 0.004), (lw * 0.88, lh * 0.62, 0.042), M.Chrome, rot_deg=(6.0, yaw, tilt_z), bevel=0.008)
                # Glowing Wraparound LED DRL Signature Light-Tube + Main LED Projector Lenses!
                pb.box((hx, hy + lh * 0.30, hz + 0.018), (lw * 0.90, lh * 0.24, 0.026), M.Head, rot_deg=(6.0, yaw, tilt_z), bevel=0.005)
                pb.box((hx - side * lw * 0.12, hy - lh * 0.06, hz + 0.016), (lw * 0.56, lh * 0.44, 0.026), M.Head, rot_deg=(6.0, yaw, tilt_z), bevel=0.008)
                if pb.mid:
                    for p_off in (-0.085, 0.075):
                        px = hx + side * p_off * math.cos(math.radians(18.0))
                        pz = hz + 0.016 - side * p_off * math.sin(math.radians(18.0)) * side
                        pb.cyl((px, hy - lh * 0.06, pz - 0.012), (px, hy - lh * 0.06, pz + 0.018), 0.032, M.Chrome, segs=12)
                        pb.cyl((px, hy - lh * 0.06, pz + 0.008), (px, hy - lh * 0.06, pz + 0.025), 0.025, M.Head, segs=12)
                    ax_p = Vector((hx + side * lw * 0.38 * math.cos(math.radians(18.0)), hy - lh * 0.24, hz + 0.008 - lw * 0.38 * math.sin(math.radians(18.0))))
                    pb.box(ax_p, (0.068, 0.024, 0.024), M.Amber, rot_deg=(6.0, yaw, tilt_z), bevel=0.003)

        # Classic Chrome Front Bumper Blade / SUV Alloy Skid Plate / Front TR License Plate
        if self.classic and pb.mid:
            self._chrome_bumper_blade(front=True)
        elif self.utility and pb.mid:
            pb.box((0.0, self.floor_y + 0.075, z_nose + 0.015), (gw * 1.05, 0.13, 0.09), M.Alloy, rot_deg=(-18, 0, 0), bevel=0.012)
        elif self.pickup and pb.mid:
            pb.box((0.0, self.floor_y + 0.08, z_nose + 0.020), (self.hw * 1.75, 0.16, 0.11), M.Gunmetal, bevel=0.016)
            pb.box((0.0, self.floor_y + 0.03, z_nose + 0.010), (0.86, 0.12, 0.12), M.Alloy, rot_deg=(-22, 0, 0), bevel=0.010)
            if pb.hi:
                for side in (-1.0, 1.0):
                    pb.box((side * 0.42, self.floor_y + 0.07, z_nose + 0.075), (0.038, 0.055, 0.065), M.BremboRed, bevel=0.008)

        if pb.mid:
            plate_y = self.floor_y + (0.20 if self.tall else (0.12 if self.gt else 0.155))
            self._license_plate((0.0, plate_y, z_nose + 0.032), front=True)

    def _build_rear_face(self):
        pb = self.pb
        z_tail = -self.hl - 0.028
        y_top = self.belt_y(-self.hl)

        # 1. Sculpted 3D Taillamps (M.Tail) + Backup Reverse Lamps (M.Reverse on LOD0 & LOD1 for exact slot parity!)
        for side in (-1.0, 1.0):
            if self.van or self.pickup:
                # Tall vertical commercial / pickup stacked LED taillight towers!
                tx = side * (self.hw * 0.87)
                ty = y_top - (0.24 if self.pickup else 0.34)
                tz = -self.hl + self.sweep_dz(0.87, -self.hl) - 0.010
                th = 0.38 if self.pickup else 0.52
                pb.box((tx, ty, tz + 0.012), (0.13, th, 0.055), M.SatinBlack, rot_deg=(0, -12.0 * side, 0), bevel=0.012)
                pb.box((tx, ty + 0.03, tz - 0.012), (0.105, th * 0.72, 0.026), M.Tail, rot_deg=(0, -12.0 * side, 0), bevel=0.008)
                if pb.mid:
                    pb.box((tx, ty - th * 0.32, tz - 0.013), (0.092, 0.058, 0.024), M.Reverse, rot_deg=(0, -12.0 * side, 0), bevel=0.004)
            else:
                tx = side * self.hw * 0.65
                ty = y_top - (0.105 if self.sport else 0.145)
                tz = -self.hl + self.sweep_dz(0.65, -self.hl) - 0.014
                tw = 0.44 if not self.compact else 0.38
                th = 0.088 if self.sport else 0.135
                yaw = -15.0 * side
                pb.box((tx, ty, tz + 0.014), (tw, th, 0.058), M.SatinBlack, rot_deg=(0, yaw, 0), bevel=0.012)
                if self.sport:
                    for bar_y in (-0.022, 0.022):
                        pb.box((tx, ty + bar_y, tz - 0.012), (tw * 0.92, 0.024, 0.026), M.Tail, rot_deg=(0, yaw, 0), bevel=0.004)
                else:
                    pb.box((tx, ty + 0.015, tz - 0.012), (tw * 0.90, th * 0.62, 0.028), M.Tail, rot_deg=(0, yaw, 0), bevel=0.008)
                if pb.mid:
                    pb.box((tx - side * tw * 0.22, ty - th * 0.28, tz - 0.014), (0.125, 0.026, 0.024), M.Reverse, rot_deg=(0, yaw, 0), bevel=0.003)
                    if self.classic:
                        pb.box((tx + side * tw * 0.26, ty - th * 0.26, tz - 0.012), (0.10, 0.032, 0.024), M.Amber, rot_deg=(0, yaw, 0), bevel=0.003)

        # Full-width rear LED lightbar on Coupe / GT, or chrome trunk garnish bar on Executive
        if pb.mid:
            if self.sport:
                ly = y_top - 0.095
                pb.box((0.0, ly, z_tail - 0.006), (self.hw * 1.05, 0.022, 0.024), M.Tail, bevel=0.003)
            elif self.exec_:
                pb.box((0.0, y_top - 0.12, z_tail - 0.006), (self.hw * 1.02, 0.024, 0.022), M.Chrome, bevel=0.004)

        # 2. Rear Lower Valance / Carbon Diffuser + Hollow Exhaust Tips (matching VehicleRig.Exhaust position!)
        if pb.mid:
            if self.classic:
                self._chrome_bumper_blade(front=False)
            elif self.pickup or self.van:
                pb.box((0.0, self.floor_y + 0.07, z_tail - 0.015), (self.hw * 1.78, 0.13, 0.11), M.Gunmetal, bevel=0.014)
            else:
                val_mat = M.Carbon if self.sport else M.SatinBlack
                pb.box((0.0, self.floor_y + 0.075, z_tail + 0.008), (self.hw * 1.56, 0.15, 0.075), val_mat, bevel=0.014)
                if self.sport and pb.hi:
                    for fi in (-2, -1, 1, 2):
                        pb.box((fi * 0.18, self.floor_y + 0.055, z_tail - 0.015), (0.018, 0.11, 0.14), M.Carbon, rot_deg=(10, 0, 0), bevel=0.003)
                elif self.utility:
                    pb.box((0.0, self.floor_y + 0.06, z_tail - 0.004), (self.hw * 1.04, 0.11, 0.08), M.Alloy, rot_deg=(16, 0, 0), bevel=0.010)

            # Hollow double-wall exhaust tailpipes!
            ex_y = self.floor_y + (0.095 if self.gt else 0.065)
            ex_xs = (-0.24, 0.24) if self.gt else ((-0.658, -0.555, 0.555, 0.658) if self.coupe else ((-0.658,) if (self.van or self.compact) else (-0.658, 0.658)))
            r_ex = 0.052 if self.gt else (0.040 if self.coupe else 0.038)
            for ex in ex_xs:
                ez = -self.hl + self.sweep_dz(abs(ex) / self.hw, -self.hl) - 0.055
                pb.cyl((ex, ex_y, ez + 0.18), (ex, ex_y, ez), r_ex, M.Titanium if self.sport else M.Chrome, segs=16 if pb.hi else 10)
                if pb.hi:
                    pb.cyl((ex, ex_y, ez + 0.02), (ex, ex_y, ez - 0.003), r_ex * 0.78, M.DeepWell, segs=14)

            plate_y = (y_top - 0.24) if not (self.sport or self.pickup) else (self.floor_y + 0.19)
            self._license_plate((0.0, plate_y, z_tail - 0.012), front=False)

    def _chrome_bumper_blade(self, front=True):
        pb = self.pb
        s = 1.0 if front else -1.0
        y = self.floor_y + 0.185
        pts = []
        for i in range(9):
            xn = -1.0 + 2.0 * i / 8.0
            x = xn * (self.hw * 0.98)
            z = s * (self.hl + 0.055) + self.sweep_dz(xn, s * self.hl)
            pts.append((x, y, z))
        pb.tube(pts, 0.038, M.Chrome, segs=10 if pb.hi else 6, smooth_path=False)
        for side in (-1.0, 1.0):
            z_ov = s * (self.hl + 0.072) + self.sweep_dz(0.42, s * self.hl)
            pb.box((side * self.hw * 0.42, y + 0.01, z_ov), (0.052, 0.115, 0.058), M.Rubber, bevel=0.008)

    def _license_plate(self, pos, front=True):
        pb = self.pb
        s = 1.0 if front else -1.0
        p = Vector(pos)
        pb.box(p, (0.53, 0.125, 0.020), M.SatinBlack, bevel=0.004)
        pb.box(p + Vector((0.022 * (-s), 0.0, s * 0.008)), (0.46, 0.102, 0.010), M.PlateWhite, bevel=0.0)
        pb.box(p + Vector((-0.228 * (-s), 0.0, s * 0.009)), (0.044, 0.102, 0.010), M.PlateBlue, bevel=0.0)

    def _build_side_hardware(self):
        pb = self.pb
        # 1. Aerodynamic Dual-Stalk Wing Mirrors + Chrome Mirror Glass
        mir_z = self.c["front"] - (0.24 if not self.van else 0.34)
        mir_y = self.belt_y(mir_z) + (0.14 if not self.tall else 0.18)
        cap_mat = M.Chrome if self.classic else (M.Carbon if self.sport else (M.SatinBlack if (self.van or self.pickup) else M.Paint))
        for side in (-1.0, 1.0):
            # Follow the skin rather than cutting planar lines across the fender bulge.
            if pb.hi:
                seams = [self.c["front"]-.08, (-.25 if self.sport else .025)]
                if not self.sport:
                    seams.append(-1.66 if self.van else (-.65 if self.pickup else -.84))
                for z in seams:
                    path = [self.side_point(side, z+.045*(v-.6)**2, v)
                            + Vector((side*.0015,0,0)) for v in (.08,.2,.34,.48,.63,.76,.84,.93,1)]
                    pb.tube(path,.004,M.DeepWell,segs=4,smooth_path=False)
                for start,end in [(self.c["front"],self.hl),(-self.hl,self.c["rear"])]:
                    if start<0 and (self.van or self.pickup):
                        continue
                    path = [self.deck_point(side*(.64+.12*i/8),lerp(start,end,i/8))
                            + Vector((0,.002,0)) for i in range(9)]
                    pb.tube(path,.004,M.DeepWell,segs=4,smooth_path=False)
            sill = self.side_point(side, mir_z, 0.96)
            mc = Vector((side * (self.hw + 0.085), mir_y, mir_z - 0.04))
            if pb.hi:
                pb.box(mc+Vector((side*.016,0,.056 if self.tall else .064)),(.11,.009,.009),M.Amber,
                       rot_deg=(0,-12*side,0),bevel=0)
            pb.cyl(sill, mc - Vector((side * 0.03, 0.02, -0.02)), 0.018, M.SatinBlack, segs=8)
            if self.van or self.pickup:
                pb.box(mc, (0.15, 0.24, 0.10), cap_mat, rot_deg=(0, -10 * side, 0), bevel=0.020)
                if pb.hi:
                    pb.box(mc - Vector((0, 0, 0.046)), (0.125, 0.20, 0.014), M.Chrome, rot_deg=(0, -10 * side, 0), bevel=0.004)
            else:
                pb.box(mc, (0.19, 0.105, 0.125), cap_mat, rot_deg=(4, -14 * side, 5 * side), bevel=0.024)
                if pb.hi:
                    pb.box(mc - Vector((side * 0.005, 0, 0.056)), (0.155, 0.078, 0.014), M.Chrome, rot_deg=(4, -14 * side, 5 * side), bevel=0.004)

        # 2. Recessed Door Handle Cups, Pull Handles & Crisp Door Shut-Lines
        two_door = self.sport or self.van
        handle_zs = [0.05] if self.van else ([-0.12] if two_door else ([0.26, -0.52] if self.pickup else [0.16, -0.66]))
        handle_mat = M.Chrome if (self.classic or self.exec_) else (M.SatinBlack if (self.pickup or self.van) else M.Paint)
        for side in (-1.0, 1.0):
            for hz in handle_zs:
                hp = self.side_point(side, hz, 0.80)
                pb.box(hp + Vector((side * 0.003, 0, 0)), (0.018, 0.048, 0.175), M.DeepWell, bevel=0.006)
                pb.box(hp + Vector((side * 0.016, 0, 0)), (0.020, 0.026, 0.165), handle_mat, bevel=0.006)

            # Side rocker skirt / SUV running board step
            sk_z0 = self.axle_r + self.r_arch + 0.04
            sk_z1 = self.axle_f - self.r_arch - 0.04
            if sk_z1 > sk_z0 + 0.2:
                if self.utility or self.pickup:
                    pb.box((side * (self.hw * 0.93), self.floor_y + 0.03, (sk_z0 + sk_z1) * 0.5),
                           (0.11, 0.045, sk_z1 - sk_z0), M.DarkMetal, bevel=0.008)
                elif self.sport or self.exec_:
                    sk_mat = M.Carbon if self.sport else M.Chrome
                    pb.box((side * (self.hw * 0.93), self.floor_y + 0.035, (sk_z0 + sk_z1) * 0.5),
                           (0.055, 0.038, sk_z1 - sk_z0), sk_mat, bevel=0.006)

            # Van sliding side door track on right (+X) side
            if self.van and side > 0:
                pb.box((self.hw * 0.96, self.c["belt"] - 0.06, -0.82), (0.022, 0.026, 1.55), M.DarkMetal, bevel=0.003)

        # 3. Front Windshield Wipers & Roof Shark-Fin Antenna
        if pb.hi:
            for wx in (-0.42, 0.12):
                p0 = self.deck_point(wx, self.c["front"] - 0.01) + Vector((0, 0.015, 0.01))
                p1 = p0 + Vector((0.46, 0.045, -0.05))
                pb.cyl(p0, p1, 0.007, M.SatinBlack, segs=6)
            if not (self.classic or self.van or self.patrol or self.gt):
                rp = self.roof_point(0.0, 0.12)
                pb.box(rp + Vector((0, 0.026, 0)), (0.042, 0.058, 0.155), M.Paint, taper_top=0.25, bevel=0.008)

    def _build_style_signatures(self):
        pb = self.pb
        if self.gt:
            # Deep Carbon Side-Pod Mid-Engine Air Scoops + Active Swan-Neck Carbon GT Wing + Flush Front Carbon Splitter!
            if pb.mid:
                pb.box((0.0, self.floor_y + 0.006, self.hl - 0.055), (self.hw * 1.72, 0.026, 0.26), M.Carbon, bevel=0.005)
                for side in (-1.0, 1.0):
                    sp = self.side_point(side, -0.68, 0.56)
                    pb.box(sp + Vector((side * 0.008, 0.0, 0.0)), (0.065, 0.34, 0.44), M.DeepWell, rot_deg=(0, -8 * side, -8 * side), bevel=0.012)
                    pb.box(sp + Vector((side * 0.022, 0.02, 0.08)), (0.028, 0.32, 0.09), M.Carbon, rot_deg=(0, -14 * side, -8 * side), bevel=0.006)
                # Swan-neck active carbon rear GT wing
                wy = self.belt_y(-self.hl) + 0.19
                wz = -self.hl + 0.14
                pb.box((0.0, wy, wz), (self.hw * 1.54, 0.026, 0.23), M.Carbon, rot_deg=(8.0, 0, 0), bevel=0.006)
                for side in (-1.0, 1.0):
                    pb.box((side * self.hw * 0.77, wy - 0.01, wz), (0.018, 0.11, 0.26), M.Carbon, bevel=0.004)
                    pb.tube([
                        (side * 0.30, self.belt_y(wz + 0.12), wz + 0.12),
                        (side * 0.30, wy + 0.035, wz + 0.06),
                        (side * 0.30, wy + 0.01, wz - 0.02),
                    ], 0.015, M.DarkMetal, smooth_path=True)

        elif self.utility and pb.mid:
            # Satin-alloy SUV roof rails + tailgate roof spoiler
            for side in (-1.0, 1.0):
                p_r = self.roof_point(side * 0.80, 0.06)
                p_f = self.roof_point(side * 0.80, 0.90)
                pb.tube([p_r, p_r + Vector((0, 0.055, 0.08)), p_f + Vector((0, 0.055, -0.08)), p_f], 0.018, M.Alloy, smooth_path=False)
            rp = self.roof_point(0.0, 0.0)
            pb.box(rp + Vector((0, -0.012, -0.09)), (self.hw * 1.42, 0.036, 0.20), M.Paint, rot_deg=(-6, 0, 0), bevel=0.008)

        elif self.compact and pb.mid:
            # Hot-hatch GTI roof spoiler
            rp = self.roof_point(0.0, 0.0)
            pb.box(rp + Vector((0, -0.008, -0.08)), (self.hw * 1.32, 0.034, 0.19), M.SatinBlack, rot_deg=(-8, 0, 0), bevel=0.008)

        elif (self.exec_ or self.coupe) and pb.mid:
            # Flush dark-tinted panoramic glass roof panel
            pb.loft([[self.roof_point(x/9, .32+j*.09)+Vector((0,.005,0))
                      for x in range(-6,7)] for j in range(7)], M.SatinBlack,
                    outward_hint=(0,1,0))

        elif self.patrol:
            # Highway Patrol Interceptor PIT Push-Bar + Aerodynamic Roof LED Lightbar (StrobeRed + StrobeBlue on L0!)
            if pb.mid:
                pb_z = self.hl + 0.105
                for side in (-1.0, 1.0):
                    pb.box((side * 0.31, self.floor_y + 0.33, pb_z), (0.045, 0.52, 0.09), M.SatinBlack, bevel=0.008)
                for by in (self.floor_y + 0.22, self.floor_y + 0.46):
                    pb.cyl((-0.31, by, pb_z + 0.03), (0.31, by, pb_z + 0.03), 0.022, M.SatinBlack, segs=10)
                # Police blue door stripe
                for side in (-1.0, 1.0):
                    pb.box((side * (self.hw * 0.985), self.floor_y + 0.43, -0.05), (0.022, 0.14, 1.52), M.PlateBlue, bevel=0.004)
                # A-pillar takedown spotlight on driver side
                pb.cyl((-self.hw * 0.84, self.c["belt"] + 0.19, self.c["front"] - 0.14),
                       (-self.hw * 0.84, self.c["belt"] + 0.19, self.c["front"] - 0.06), 0.044, M.SatinBlack, segs=10)

            if pb.mid:
                base = self.roof_point(.42,.12)
                pb.cyl(base,base+Vector((0,.38,-.12)),.009,M.SatinBlack,r1=.003,segs=6)
            # Roof lightbar mounting bar + Red/Blue LED pods (Red & Blue emitted on LOD0; VehicleRig shares them to LOD1/2!)
            ry = self.H + 0.045
            rz = -0.18
            pb.box((0.0, ry - 0.022, rz), (1.14, 0.032, 0.18), M.SatinBlack, bevel=0.006 if pb.mid else 0.0)
            if pb.hi:
                for side in (-1.0, 1.0):
                    pb.box((side * 0.52, ry - 0.05, rz), (0.06, 0.055, 0.14), M.SatinBlack, bevel=0.004)
                pb.box((0.0, ry + 0.018, rz), (0.14, 0.056, 0.16), M.Alloy, bevel=0.008)
                pb.box((-0.32, ry + 0.018, rz), (0.48, 0.054, 0.155), M.StrobeRed, rot_deg=(0, 6, 0), bevel=0.010, bevel_segs=1)
                pb.box((0.32, ry + 0.018, rz), (0.48, 0.054, 0.155), M.StrobeBlue, rot_deg=(0, -6, 0), bevel=0.010, bevel_segs=1)


def build_aero_kit(style, lod, level=1):
    """Bolt-on carbon aero upgrade kit for bumper=1 (Sport Lip) and bumper=2 (Track Splitter & Canards).
    Uses M.Carbon / M.Alloy (FIN_TRIM) so VehicleRig merges it cleanly into Trim with 0 extra draw calls!"""
    ar = CarArchitect(style, lod)
    pb = ar.pb
    ext = 0.045 * level
    # Front carbon chin splitter
    pb.box((0.0, ar.floor_y + 0.004, ar.hl + 0.04 + ext * 0.5), (ar.hw * (1.76 + 0.06 * level), 0.024, 0.18 + ext), M.Carbon, bevel=0.005 if pb.mid else 0.0)
    # Carbon side-skirt extensions
    sk_len = max(0.8, (ar.axle_f - ar.r_arch) - (ar.axle_r + ar.r_arch) - 0.08)
    sk_cz = (ar.axle_f + ar.axle_r) * 0.5
    for side in (-1.0, 1.0):
        pb.box((side * (ar.hw * 0.96 + 0.012 * level), ar.floor_y + 0.012, sk_cz), (0.06 + 0.015 * level, 0.022, sk_len), M.Carbon, bevel=0.004 if pb.mid else 0.0)
        if level >= 2 and pb.mid:
            # Track dive-plane front bumper canards + stainless splitter tie-rods + rear corner spats
            cz_can = ar.hl + ar.sweep_dz(0.88, ar.hl) + 0.02
            pb.box((side * (ar.hw * 0.92), ar.floor_y + 0.18, cz_can), (0.11, 0.020, 0.19), M.Carbon, rot_deg=(-16, -18 * side, 12 * side), bevel=0.004)
            pb.cyl((side * 0.34, ar.floor_y + 0.14, ar.hl + 0.05), (side * 0.36, ar.floor_y + 0.016, ar.hl + 0.11), 0.007, M.Alloy, segs=6)
            pb.box((side * (ar.hw * 0.90), ar.floor_y + 0.03, -ar.hl + 0.10), (0.08, 0.045, 0.24), M.Carbon, bevel=0.004)
    return pb


# ==============================================================================
# COMMERCIAL & AGRICULTURAL VEHICLES (Transit Bus Glazing, Farm Tractor, Combine)
# ==============================================================================

def build_transit_bus_glazing(lod):
    """Panoramic curved front screen, side passenger glazing (clearing right-side sliding doors), & LED tail towers."""
    pb = PartBuilder(lod)
    nx = 12 if pb.hi else (6 if pb.mid else 4)
    xs = [-1.0 + 2.0 * i / float(nx) for i in range(nx + 1)]
    # Panoramic curved front windshield
    ws_rings = []
    for h in (0.0, 0.33, 0.67, 1.0) if pb.hi else (0.0, 0.5, 1.0):
        row = []
        for xn in xs:
            row.append(Vector((1.19 * xn, 1.56 + 1.29 * h, 5.04 - 0.20 * h - 0.105 * xn * xn)))
        ws_rings.append(row)
    pb.loft(ws_rings, M.Glass, outward_hint=(0.0, 0.2, 1.0))
    # Rear upper bus window
    pb.loft([
        [Vector((-1.13, 2.14, -5.06)), Vector((1.13, 2.14, -5.06))],
        [Vector((-1.13, 2.78, -5.06)), Vector((1.13, 2.78, -5.06))],
    ], M.Glass, outward_hint=(0.0, 0.0, -1.0))

    def side_windows(sign, z0, z1, panes):
        for i in range(panes):
            a = lerp(z0, z1, i / float(panes))
            b = lerp(z0, z1, (i + 1.0) / float(panes))
            rings = []
            for h in (0.0, 0.5, 1.0):
                x = sign * (1.26 + 0.026 * math.sin(math.pi * h))
                y = 1.62 + 1.20 * h
                rings.append([Vector((x, y, a)), Vector((x, y, b))])
            pb.loft(rings, M.Glass, outward_hint=(sign, 0.0, 0.0))
            if i > 0 and pb.mid:
                pb.box((sign * 1.282, 2.22, a), (0.036, 1.20, 0.048), M.SatinBlack, bevel=0.005)

    side_windows(-1.0, -4.94, 4.76, 7)
    side_windows(1.0, -4.94, -0.99, 3)
    side_windows(1.0, 0.29, 3.05, 2)

    # Bus_Body supplies the poles and straps. Close each strap with a moulded hand loop.
    if pb.mid:
        for side in (-1,1):
            for z in (-2.8,-2,-.6,.1,1.4,2.1):
                pb.tube([(side*.48,y,z+dz) for y,dz in [(2.46,0),(2.34,-.084),(2.32,-.064),
                         (2.32,.064),(2.34,.084)]],.012,M.OhlinsGold,segs=6 if pb.hi else 4,
                         closed=True,smooth_path=False)
        for x in (-.68,.36):
            pb.tube([(x,1.57,5.03-.08*x*x),(x+.2,1.66,5.04),(x+.64,1.68,5.03-.08*(x+.64)**2)],
                    .013,M.SatinBlack,segs=6,smooth_path=False)
        pb.box((0,2.69,4.67),(1.74,.236,.12),M.DeepWell,bevel=.012)
        if pb.hi:
            for x in range(-14,15):
                pb.box((x*.053,2.69,4.733),(.036,.058 if x%4 else .094,.009),M.Amber,bevel=0)
            for side in (-1,1):
                for z in (-4.1,-3.1,-2.1,-1.1,.7,1.7,2.7):
                    if side>0 and z==-1.1:
                        continue
                    pb.box((side*.82,1.64,z-.318),(.39,.12,.044),M.IntMattePlastic,bevel=.014)
                    pb.box((side*.82,1.64,z-.34),(.28,.03,.01),M.IntBrushedAlu,bevel=0)
    # Rear triple LED taillight pods (keep Tail & Trim across all 3 LODs for clean LOD hierarchy)
    for s in (-1.0, 1.0):
        pb.box((1.026 * s, 1.226, -5.129), (0.29, 0.75, 0.09), M.Gunmetal, bevel=0.014 if pb.mid else 0.0)
        for j in range(3 if pb.mid else 1):
            pb.box((1.026 * s, 1.014 + 0.155 * j, -5.176), (0.21, 0.105 if pb.mid else 0.36, 0.048), M.Tail, bevel=0.008 if pb.mid else 0.0)
        if pb.mid:
            pb.box((1.026 * s, 1.498, -5.176), (0.22, 0.082, 0.048), M.Amber, bevel=0.008)
            pb.cyl((1.19 * s, 1.56, 4.935), (1.19 * s, 2.85, 4.735), 0.026, M.Gunmetal, segs=8)

    if pb.hi:
        for j in range(7):
            pb.cyl((-0.74, 1.02 + 0.067 * j, -5.141), (0.74, 1.02 + 0.067 * j, -5.141), 0.019, M.Gunmetal, segs=6)
    return pb


def build_tractor_or_combine(lod, combine=False):
    """Realistic 3D Modern Farm Tractor (John Deere 6R / Massey Ferguson 8S silhouette) & Combine Harvester."""
    pb = PartBuilder(lod)
    cy = 1.61 if combine else 0.98
    cz = 1.98 if combine else -0.51
    cx = 0.77 if combine else 0.68
    top = 3.23 if combine else 2.64

    # 1. Panoramic 4-Post Glass Operator Cab + Sculpted Overhanging Roof + LED Worklights
    pb.box((0.0, cy, cz), (cx * 2.04, 0.16, 1.44), M.DarkMetal, bevel=0.020 if pb.mid else 0.0)
    pb.box((0.0, top, cz), (cx * 2.0 + 0.24, 0.17, 1.64), M.Paint, taper_top=0.90, bevel=0.032 if pb.mid else 0.0)
    if pb.mid:
        pb.box((0.0, top + 0.075, cz - 0.04), (cx * 1.65, 0.05, 1.25), M.SatinBlack, bevel=0.012)

    def cab_corner(s, t, h):
        return Vector((s * (cx - 0.065 * h), lerp(cy + 0.06, top - 0.06, h), cz + (t - 0.5) * (1.34 - 0.18 * h)))

    # 4 Curved/Raked Glass Cab Panes
    for s in (-1.0, 1.0):
        pb.loft([[cab_corner(s, 0.0, 0.0), cab_corner(s, 1.0, 0.0)], [cab_corner(s, 0.0, 1.0), cab_corner(s, 1.0, 1.0)]],
                M.Glass, outward_hint=(s, 0.1, 0.0))
        t_fb = 1.0 if s > 0 else 0.0
        pb.loft([[cab_corner(-1.0, t_fb, 0.0), cab_corner(1.0, t_fb, 0.0)], [cab_corner(-1.0, t_fb, 1.0), cab_corner(1.0, t_fb, 1.0)]],
                M.Glass, outward_hint=(0.0, 0.1, s))
        # ROPS steel cab pillars
        for j in (0.0, 1.0):
            pb.cyl(cab_corner(s, j, 0.0), cab_corner(s, j, 1.0), 0.042, M.SatinBlack, segs=8 if pb.hi else 6)
        # Roof LED worklamps + rear safety taillights
        pb.box((s * 0.52, top - 0.015, cz + 0.80), (0.19, 0.075, 0.065), M.Head, bevel=0.008 if pb.mid else 0.0)
        pb.box((s * 0.51, cy + 0.18, cz - 0.70), (0.15, 0.088, 0.050), M.Tail, bevel=0.008 if pb.mid else 0.0)
        if pb.mid:
            # Wide telescoping agricultural mirrors + side boarding ladder
            mp = cab_corner(s, 1.0, 0.80) + Vector((s * 0.28, 0.0, 0.04))
            pb.tube([cab_corner(s, 1.0, 0.88), mp + Vector((0, 0.10, 0)), mp], 0.018, M.SatinBlack, smooth_path=False)
            pb.box(mp, (0.08, 0.32, 0.16), M.SatinBlack, rot_deg=(0, -18 * s, 0), bevel=0.012)
            step_x = s * (cx + 0.11)
            for si in range(3):
                sy = cy - 0.18 - si * 0.22
                pb.box((step_x, sy, cz + 0.16), (0.14, 0.028, 0.34), M.Alloy, bevel=0.004)
            pb.cyl((step_x + s * 0.05, cy, cz + 0.32), (step_x + s * 0.05, cy - 0.66, cz + 0.32), 0.016, M.DarkMetal, segs=6)
            pb.cyl((step_x + s * 0.05, cy, cz - 0.01), (step_x + s * 0.05, cy - 0.66, cz - 0.01), 0.016, M.DarkMetal, segs=6)

    if pb.mid:
        # Right-hand hydraulic console, joystick, and pillar-mounted field computer.
        pb.box((.405,cy+.29,cz),(.22,.44,.55),M.IntLowerPlastic,bevel=.026)
        for j in range(3):
            x=.333+.068*j
            pb.cyl((x,cy+.49,cz+.1),(x,cy+.65+j*.04,cz+.056),.012,M.Steel,segs=6)
            pb.box((x,cy+.66+j*.04,cz+.056),(.048,.071,.061),
                   M.OhlinsGold if j==2 else M.Rubber,bevel=.014)
        pb.cyl(cab_corner(1,1,.61),(.445,cy+.94,cz+.448),.02,M.Gunmetal,segs=6)
        pb.box((.445,cy+.94,cz+.438),(.29,.213,.049),M.SatinBlack,bevel=.012)
        pb.box((.445,cy+.94,cz+.411),(.26,.184,.01),M.IntScreenBase,bevel=0)
        if pb.hi:
            for i in range(7):
                pb.box((.36+.027*i,cy+.932,cz+.404),(.012,.13-.014*(i%4),.006),M.DashGlow,bevel=0)
            for sign in (-1,1):
                pb.box((sign*.213,cy+.37,cz-.107),(.093,.135,.398),M.LeatherBlack,bevel=.03)
                pb.cyl((sign*.213,cy+.38,cz-.25),(sign*.213,cy+.14,cz-.25),.024,M.Steel,segs=8)
    if combine:
        # Bolster the runtime seat and grain tank without duplicating the animated feeder.
        if pb.mid:
            pb.box((0,2.39,1.59),(.35,.16,.124),M.Rubber,bevel=.03)
            for side in (-1,1):
                pb.box((side*.228,2.06,1.65),(.078,.55,.16),M.LeatherBlack,bevel=.032)
                pb.box((side*1.15,2.92,-.7),(.068,.12,2.44),M.Gunmetal,bevel=.012)
                for z in (-1.84,-1.12,-.34,.44):
                    pb.cyl((side*1.19,2.3,z),(side*1.15,2.93,z),.037,M.Steel,segs=6)
                for j in range(10):
                    pb.box((side*1.171,2.07,-2.33+j*.115),(.086,.46,.057),M.Gunmetal,
                           rot_deg=(17,0,0),bevel=.008)
        # Access gallery over the rear wheels, clear of the runtime grain tank and lift.
        for sign in (-1,1):
            pb.box((sign*1.21,2.07,.45),(.36,.08,1.9),M.DarkMetal,bevel=.012)
            if pb.mid:
                for z in (-.45,.43,1.34):
                    pb.cyl((sign*1.34,2.10,z),(sign*1.34,2.91,z),.023,M.Alloy,segs=6)
                for y in (2.52,2.91):
                    pb.cyl((sign*1.34,y,-.45),(sign*1.34,y,1.34),.023,M.Alloy,segs=6)
        # Combine Harvester Sculpted Rear Engine House & Radiator Cooling Grille
        pb.box((0.0, 1.77, -0.52), (2.40, 1.58, 4.22), M.Paint, taper_top=0.93, bevel=0.065 if pb.mid else 0.0)
        pb.box((0.0, 1.78, -2.62), (1.88, 1.04, 0.12), M.DarkMetal, bevel=0.018 if pb.mid else 0.0)
        if pb.mid:
            for j in range(9 if pb.hi else 5):
                pb.box((0.0, 1.38 + j * (0.10 if pb.hi else 0.19), -2.68), (1.72, 0.028, 0.04), M.Alloy, bevel=0.004)
        return pb

    # 2. Modern Tractor Heavy Cast-Iron Chassis, Front Counterweight, Axles & 3-Point Rear Hydraulic Hitch
    pb.box((0.0, 0.66, 0.22), (0.82, 0.48, 3.05), M.DarkMetal, bevel=0.024 if pb.mid else 0.0)
    # Front cast-iron suitcase weight rack (z = +2.02)
    pb.box((0.0, 0.66, 2.02), (0.72, 0.36, 0.34), M.Gunmetal, bevel=0.024 if pb.mid else 0.0)
    if pb.hi:
        for wi in range(-3, 4):
            pb.box((wi * 0.095, 0.67, 2.06), (0.072, 0.39, 0.32), M.DarkMetal, bevel=0.008)

    # Sloped Aerodynamic Sculpted Tractor Engine Hood (closed down to y=0.78 onto chassis with flush front radiator nose!)
    hood_profiles = [
        (0.14, 0.80, 0.56, 1.56),
        (0.72, 0.78, 0.53, 1.52),
        (1.36, 0.76, 0.48, 1.44),
        (1.80, 0.76, 0.44, 1.34),
        (1.94, 0.78, 0.39, 1.24),
    ]
    h_rings = []
    for z, y_bot, hw_h, y_top in hood_profiles:
        ym = lerp(y_bot, y_top, 0.62)
        h_rings.append([
            Vector((-hw_h * 0.94, y_bot, z)),
            Vector((-hw_h, ym, z)),
            Vector((-hw_h * 0.76, y_top - 0.03, z)),
            Vector((0.0, y_top, z)),
            Vector((hw_h * 0.76, y_top - 0.03, z)),
            Vector((hw_h, ym, z)),
            Vector((hw_h * 0.94, y_bot, z)),
        ])
    pb.loft(h_rings, M.Paint, auto_angle=42.0, outward_hint=(0.0, 0.7, 0.3))
    # Painted tractor nose cap closing the hood front around the recessed black radiator grille!
    pb.box((0.0, 1.01, 1.88), (0.76, 0.44, 0.14), M.Paint, rot_deg=(8, 0, 0), bevel=0.028 if pb.mid else 0.0)
    pb.box((0.0, 1.00, 1.915), (0.64, 0.36, 0.09), M.SatinBlack, rot_deg=(8, 0, 0), bevel=0.016 if pb.mid else 0.0)
    for s in (-1.0, 1.0):
        pb.box((s * 0.24, 1.15, 1.93), (0.19, 0.082, 0.07), M.Head, rot_deg=(8, 14.0 * s, 0), bevel=0.008 if pb.mid else 0.0)
        # Flush dark side engine cooling mesh panels on hood
        if pb.mid:
            pb.box((s * 0.475, 1.12, 1.05), (0.04, 0.24, 0.96), M.SatinBlack, rot_deg=(4, 2.0 * s, 0), bevel=0.008)

        # Curved 3D Sculpted Rear Agricultural Mudguard Fenders (wrapping over r=0.724 rear tires at z=-0.85!)
        fend_rings = []
        f_steps = 10 if pb.hi else (6 if pb.mid else 4)
        for fi in range(f_steps + 1):
            ang = lerp(0.18 * math.pi, 0.86 * math.pi, fi / float(f_steps))
            fz = -0.85 + math.cos(ang) * 0.86
            fy = 0.724 + math.sin(ang) * 0.86
            x_in = s * 0.56
            x_out = s * 1.13
            xa, xb = (x_out, x_in) if s < 0 else (x_in, x_out)
            fend_rings.append([
                Vector((xa, fy - 0.035, fz)),
                Vector((lerp(xa, xb, 0.12), fy, fz)),
                Vector((xb, fy + 0.01, fz)),
            ])
        pb.loft(fend_rings, M.Paint, auto_angle=44.0, outward_hint=(0.0, 1.0, 0.0))

        # Heavy front & rear axle housings
        pb.cyl((0.0, 0.498, 1.177), (s * 0.84, 0.498, 1.177), 0.088, M.DarkMetal, segs=12 if pb.hi else 8)
        pb.cyl((0.0, 0.724, -0.85), (s * 0.85, 0.724, -0.85), 0.128, M.Gunmetal, segs=14 if pb.hi else 8)

    # Tall Vertical Diesel Exhaust Stack with Perforated Heat Shield & Curved Top Pipe!
    pb.cyl((0.46, 1.24, 0.76), (0.46, 2.28, 0.76), 0.046, M.DarkMetal, segs=12 if pb.hi else 8)
    if pb.mid:
        pb.cyl((0.46, 1.34, 0.76), (0.46, 2.04, 0.76), 0.072, M.Steel, segs=14 if pb.hi else 8)
        pb.tube([(0.46, 2.25, 0.76), (0.47, 2.48, 0.75), (0.54, 2.58, 0.70)], 0.042, M.DarkMetal, smooth_path=True)
        # Rear 3-point hydraulic hitch arms & PTO housing
        pb.box((0.0, 0.66, -1.42), (0.42, 0.36, 0.24), M.Gunmetal, bevel=0.016)
        for s in (-1.0, 1.0):
            pb.box((s * 0.34, 0.52, -1.66), (0.045, 0.085, 0.68), M.Steel, rot_deg=(12, 6 * s, 0), bevel=0.006)

        # Tractor cab seat & steering wheel
        pb.box((0.0, 1.36, -0.56), (0.50, 0.16, 0.50), M.LeatherBlack, bevel=0.024)
        pb.box((0.0, 1.66, -0.78), (0.48, 0.56, 0.14), M.LeatherBlack, rot_deg=(-10, 0, 0), bevel=0.024)
        pb.cyl((0.0, 1.12, -0.05), (0.0, 1.56, -0.22), 0.036, M.SatinBlack, segs=8)
        hub = Vector((0,1.56,-.22))
        ring = [hub+Vector((.18*math.cos(a),.064*math.sin(a),.168*math.sin(a)))
                for a in (math.tau*i/18 for i in range(18))]
        pb.tube(ring,.016,M.Rubber,segs=6,closed=True,smooth_path=False)
        for pt in ring[::6]:
            pb.cyl(hub,pt,.018,M.Gunmetal,segs=6)
        for i in range(5):
            pb.box((0,1.087+i*.047,-.56),(.32,.046,.32),M.Rubber,bevel=.012)

    # AO Wheel Blockers for tractor's 4 huge agricultural tires
    for s in (-1.0, 1.0):
        pb.add_ao_proxy_cylinder_x((s * 0.85, 0.498, 1.177), 0.498, 0.32)
        pb.add_ao_proxy_cylinder_x((s * 0.85, 0.724, -0.85), 0.724, 0.49)

    return pb


def export_car_style(style, out_folder):
    clear_scene()
    from interior import build_steering_wheel_part
    arches = [CarArchitect(style,l) for l in range(3)]
    for arch in arches:
        arch.include_steering_wheel_in_body = False
    groups = {
        "Body": [arch.build_all() for arch in arches],
        "Steer": [build_steering_wheel_part(arch) for arch in arches],
    }
    if style != "Patrol":
        groups["Aero1"] = [build_aero_kit(style, l, level=1) for l in range(3)]
        groups["Aero2"] = [build_aero_kit(style, l, level=2) for l in range(3)]
    return evaluate_and_export_fbx(groups, f"{out_folder}/Coach_{style}.fbx", ao_dist=1.45, ground_ao=True)


def export_all_cars_and_commercial(out_folder):
    report = {}
    for style in CHASSIS.keys():
        report[f"Coach_{style}"] = export_car_style(style, out_folder)

    clear_scene()
    report["Comm_Transit"] = evaluate_and_export_fbx(
        {"Body": [build_transit_bus_glazing(l) for l in range(3)]},
        f"{out_folder}/Comm_Transit.fbx",
        ao_dist=0.9,
        ground_ao=False,
    )
    clear_scene()
    report["Comm_Tractor"] = evaluate_and_export_fbx(
        {"Body": [build_tractor_or_combine(l, combine=False) for l in range(3)]},
        f"{out_folder}/Comm_Tractor.fbx",
        ao_dist=1.6,
        ground_ao=True,
    )
    clear_scene()
    report["Comm_Combine"] = evaluate_and_export_fbx(
        {"Body": [build_tractor_or_combine(l, combine=True) for l in range(3)]},
        f"{out_folder}/Comm_Combine.fbx",
        ao_dist=1.6,
        ground_ao=False,
    )
    return report
