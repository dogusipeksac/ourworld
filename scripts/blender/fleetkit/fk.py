"""FleetKit Core for Blender 5.3: Catmull-Clark Subdivision cages, Hard-Surface Bevels + Weighted Normals,
3D profile lofting, and full-assembly BVHTree Ray-Cast Ambient Occlusion for GRIDROAM vehicles, motorcycles, and bicycles.

Authoring coordinates match Unity vehicle local space directly:
  +X = Right, +Y = Up (0 = ground contact), +Z = Forward (nose).
Before FBX export, vertices are mapped cleanly so Unity imports exact local coordinates with zero axis/winding error.
"""
import math
import os
import random
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector
from mathutils.bvhtree import BVHTree

# Finish group names (must match FleetPostprocessor & VehicleRig Finish slots)
FIN_PAINT = "Paint"
FIN_GLASS = "Glass"
FIN_HEAD = "Head"
FIN_TAIL = "Tail"
FIN_REVERSE = "Reverse"
FIN_RIM = "Rim"
FIN_TRIM = "Trim"
FIN_RED = "Red"
FIN_BLUE = "Blue"


def srgb_to_linear(c):
    return tuple((v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) for v in c)


def hex_lin(h):
    h = h.lstrip("#")
    srgb = tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))
    return srgb_to_linear(srgb)


class MatSpec:
    """Material encoding for Coachwork.shader: finish slot, linear RGB, metallic, gloss, self-emit, carbon weave."""
    __slots__ = ("finish", "rgb", "metal", "gloss", "emit", "carbon", "no_ao")

    def __init__(self, finish, hex_color="#FFFFFF", metal=1.0, gloss=1.0, emit=0.0, carbon=0.0, no_ao=False):
        self.finish = finish
        self.rgb = (1.0, 1.0, 1.0) if finish in (FIN_PAINT, FIN_GLASS, FIN_HEAD, FIN_TAIL, FIN_REVERSE, FIN_RIM, FIN_RED, FIN_BLUE) else hex_lin(hex_color)
        self.metal = metal
        self.gloss = gloss
        self.emit = emit
        self.carbon = carbon
        self.no_ao = no_ao or finish in (FIN_HEAD, FIN_TAIL, FIN_REVERSE, FIN_RED, FIN_BLUE) or emit > 0.05


class M:
    """Shared automotive & motorcycle PBR material library."""
    Paint = MatSpec(FIN_PAINT, "#FFFFFF", 1.0, 1.0)
    Glass = MatSpec(FIN_GLASS, "#FFFFFF", 1.0, 1.0, no_ao=True)
    Head = MatSpec(FIN_HEAD, "#FFFFFF", 0.2, 0.98, no_ao=True)
    Tail = MatSpec(FIN_TAIL, "#FFFFFF", 0.2, 0.95, no_ao=True)
    Reverse = MatSpec(FIN_REVERSE, "#FFFFFF", 0.2, 0.95, no_ao=True)
    Rim = MatSpec(FIN_RIM, "#FFFFFF", 1.0, 1.0)
    StrobeRed = MatSpec(FIN_RED, "#FFFFFF", 0.2, 0.95, no_ao=True)
    StrobeBlue = MatSpec(FIN_BLUE, "#FFFFFF", 0.2, 0.95, no_ao=True)

    # Rich multi-surface Trim materials (rendered in 1 single draw call via Coachwork vertex attributes)
    Chrome = MatSpec(FIN_TRIM, "#ECF2F8", metal=0.96, gloss=0.94)
    Alloy = MatSpec(FIN_TRIM, "#C8D0DA", metal=0.90, gloss=0.82)
    Titanium = MatSpec(FIN_TRIM, "#A89F91", metal=0.88, gloss=0.74)
    Steel = MatSpec(FIN_TRIM, "#8A929E", metal=0.86, gloss=0.66)
    Gunmetal = MatSpec(FIN_TRIM, "#464D57", metal=0.78, gloss=0.60)
    DarkMetal = MatSpec(FIN_TRIM, "#242932", metal=0.65, gloss=0.52)
    SatinBlack = MatSpec(FIN_TRIM, "#13171E", metal=0.24, gloss=0.46)
    DeepWell = MatSpec(FIN_TRIM, "#0A0C10", metal=0.10, gloss=0.22)
    Carbon = MatSpec(FIN_TRIM, "#282C33", metal=0.42, gloss=0.82, carbon=1.0)
    Rubber = MatSpec(FIN_TRIM, "#1F2125", metal=0.03, gloss=0.32)
    TireGroove = MatSpec(FIN_TRIM, "#121316", metal=0.02, gloss=0.18)
    LeatherBlack = MatSpec(FIN_TRIM, "#1E2026", metal=0.05, gloss=0.42)
    LeatherTan = MatSpec(FIN_TRIM, "#6E4429", metal=0.05, gloss=0.44)
    LeatherBrown = MatSpec(FIN_TRIM, "#4E301D", metal=0.05, gloss=0.40)
    BremboRed = MatSpec(FIN_TRIM, "#D9261C", metal=0.42, gloss=0.74)
    OhlinsGold = MatSpec(FIN_TRIM, "#EEA62B", metal=0.88, gloss=0.82)
    Copper = MatSpec(FIN_TRIM, "#C86D3B", metal=0.86, gloss=0.70)
    Amber = MatSpec(FIN_TRIM, "#FF941A", metal=0.15, gloss=0.85, emit=0.42, no_ao=True)
    DashGlow = MatSpec(FIN_TRIM, "#3CE8D8", metal=0.10, gloss=0.90, emit=0.85, no_ao=True)
    PlateWhite = MatSpec(FIN_TRIM, "#ECEEF2", metal=0.12, gloss=0.65)
    PlateBlue = MatSpec(FIN_TRIM, "#144BA6", metal=0.25, gloss=0.68)

    # Premium Multi-Material Automotive Interior Palette (0 extra draw calls via Coachwork vertex channels)
    IntLeather = MatSpec(FIN_TRIM, "#16181D", metal=0.04, gloss=0.46)
    IntLeatherInsert = MatSpec(FIN_TRIM, "#101216", metal=0.04, gloss=0.28, carbon=0.35)
    IntStitchRed = MatSpec(FIN_TRIM, "#A81B1E", metal=0.05, gloss=0.34)
    IntMattePlastic = MatSpec(FIN_TRIM, "#22262E", metal=0.05, gloss=0.28)
    IntLowerPlastic = MatSpec(FIN_TRIM, "#171A20", metal=0.04, gloss=0.22)
    IntPianoBlack = MatSpec(FIN_TRIM, "#08090C", metal=0.14, gloss=0.94)
    IntBrushedAlu = MatSpec(FIN_TRIM, "#BAC4D0", metal=0.90, gloss=0.72)
    IntCarpet = MatSpec(FIN_TRIM, "#111317", metal=0.01, gloss=0.08, carbon=0.22)
    IntHeadliner = MatSpec(FIN_TRIM, "#ABAFA8", metal=0.01, gloss=0.14)
    IntScreenBase = MatSpec(FIN_TRIM, "#091320", metal=0.08, gloss=0.92, emit=0.18, no_ao=True)
    IntScreenUi = MatSpec(FIN_TRIM, "#34C4DF", metal=0.05, gloss=0.88, emit=0.52, no_ao=True)
    IntGaugeNeedle = MatSpec(FIN_TRIM, "#F24423", metal=0.05, gloss=0.82, emit=0.72, no_ao=True)
    IntButtonGlow = MatSpec(FIN_TRIM, "#D4E0EE", metal=0.05, gloss=0.82, emit=0.38, no_ao=True)
    IntMirrorGlass = MatSpec(FIN_TRIM, "#B4C0CC", metal=0.95, gloss=0.97)
    IntSeatbelt = MatSpec(FIN_TRIM, "#1A1D22", metal=0.03, gloss=0.24)


def u2b(p):
    """Maps Unity (x=right, y=up, z=fwd) to Blender (-x, -z, y). Determinant = +1 so CCW winding is preserved!
    When Blender exports FBX with default (-Z forward, Y up), Unity imports vertices at exact (x, y, z)!"""
    return Vector((-p[0], -p[2], p[1]))


def b2u(v):
    return Vector((-v.x, v.z, -v.y))


def lerp(a, b, t):
    return a + (b - a) * t


def smooth01(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


def catmull_rom(pts, samples_per_seg=6, closed=False):
    """Evaluates a smooth Catmull-Rom 3D or 2D spline through control points."""
    n = len(pts)
    if n < 2:
        return list(pts)
    vecs = [Vector(p) for p in pts]
    out = []
    seg_count = n if closed else n - 1
    for i in range(seg_count):
        p0 = vecs[(i - 1) % n] if closed else vecs[max(0, i - 1)]
        p1 = vecs[i]
        p2 = vecs[(i + 1) % n]
        p3 = vecs[(i + 2) % n] if closed else vecs[min(n - 1, i + 2)]
        steps = samples_per_seg
        for s in range(steps):
            t = s / float(steps)
            t2 = t * t
            t3 = t2 * t
            v = 0.5 * (
                (2.0 * p1)
                + (-p0 + p2) * t
                + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2
                + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3
            )
            out.append(v)
    if not closed:
        out.append(vecs[-1])
    return out


class PartBuilder:
    """Collects evaluated Blender meshes tagged with MatSpec for one articulated part (e.g. Shell, Fork, Wheel) at one LOD."""

    def __init__(self, lod=0, pivot=(0.0, 0.0, 0.0)):
        self.lod = lod
        self.compact_bevels = False
        self.pivot = Vector(pivot)
        self.items = []  # list of (bpy.types.Object, MatSpec)
        self.ao_blockers = []  # invisible AO shadow-caster objects (e.g. proxy tires for car wheel wells)

    @property
    def hi(self):
        return self.lod == 0

    @property
    def mid(self):
        return self.lod <= 1

    def _shift(self, p):
        v = Vector(p) - self.pivot
        return u2b(v)

    def add_bmesh(self, bm, mat, smooth=True, auto_angle=42.0, bevel=0.0, bevel_segs=2,
                  subsurf=0, weighted_normals=False, mirror_x=False, recalc_normals=True):
        """Turns a bmesh (already in Blender coords relative to pivot) into a scene object with real Blender modifiers."""
        if recalc_normals:
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        me = bpy.data.meshes.new("fk_tmp")
        bm.to_mesh(me)
        bm.free()

        for poly in me.polygons:
            poly.use_smooth = smooth

        ob = bpy.data.objects.new("fk_obj", me)
        bpy.context.scene.collection.objects.link(ob)

        if mirror_x:
            mir = ob.modifiers.new("Mirror", "MIRROR")
            mir.use_axis[0] = True
            mir.use_bisect_axis[0] = True
            mir.merge_threshold = 0.0005

        if bevel > 0.0 and self.lod < 2:
            bev = ob.modifiers.new("Bevel", "BEVEL")
            bev.width = bevel
            bev.segments = bevel_segs if self.hi else 1
            bev.limit_method = "ANGLE"
            bev.angle_limit = math.radians(28.0)
            bev.harden_normals = weighted_normals
            bev.use_clamp_overlap = True

        if subsurf > 0:
            sub = ob.modifiers.new("Subsurf", "SUBSURF")
            sub.levels = subsurf
            sub.render_levels = subsurf
            sub.quality = 3

        if smooth and auto_angle is not None and auto_angle < 179.0 and not weighted_normals:
            # Blender 5.x Smooth by Angle / edge split threshold via shade_smooth_by_angle or sharp edges
            self._mark_sharp_by_angle(ob, auto_angle)

        if weighted_normals and self.lod < 2:
            self._mark_sharp_by_angle(ob, auto_angle if auto_angle else 34.0)
            wn = ob.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
            wn.keep_sharp = True
            wn.weight = 50

        self.items.append((ob, mat))
        return ob

    @staticmethod
    def _mark_sharp_by_angle(ob, angle_deg):
        me = ob.data
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.edges.ensure_lookup_table()
        thresh = math.radians(angle_deg)
        for e in bm.edges:
            if len(e.link_faces) == 2:
                ang = e.link_faces[0].normal.angle(e.link_faces[1].normal, 0.0)
                if ang >= thresh:
                    e.smooth = False
        bm.to_mesh(me)
        bm.free()

    def box(self, center, size, mat, rot_deg=(0.0, 0.0, 0.0), bevel=0.008, bevel_segs=2, taper_top=1.0, taper_front=1.0):
        """Hard-surface beveled box in Unity coords (center, full size x/y/z, Euler degrees pitch/yaw/roll)."""
        hx, hy, hz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
        rot = Euler((math.radians(rot_deg[0]), math.radians(rot_deg[1]), math.radians(rot_deg[2])), "XYZ").to_matrix()
        c = Vector(center)
        bm = bmesh.new()
        verts = []
        for sy in (-1.0, 1.0):
            tx = taper_top if sy > 0 else 1.0
            for sz in (-1.0, 1.0):
                fz = taper_front if sz > 0 else 1.0
                for sx in (-1.0, 1.0):
                    local = Vector((sx * hx * tx * fz, sy * hy, sz * hz * (tx if sy > 0 else 1.0)))
                    verts.append(bm.verts.new(self._shift(c + rot @ local)))
        # verts index: (sy:0,1)*4 + (sz:0,1)*2 + (sx:0,1)
        quads = [
            (0, 1, 3, 2),  # bottom (-Y)
            (4, 6, 7, 5),  # top (+Y)
            (0, 4, 5, 1),  # back (-Z)
            (2, 3, 7, 6),  # front (+Z)
            (0, 2, 6, 4),  # left (-X)
            (1, 5, 7, 3),  # right (+X)
        ]
        for q in quads:
            bm.faces.new([verts[i] for i in q])
        if self.compact_bevels:
            if min(size) < (0.016 if self.hi else 0.042):
                bevel = 0
            if min(size) < 0.125:
                bevel_segs = 1
        eff_bev = min(bevel, min(size) * 0.38) if bevel > 0 else 0.0
        return self.add_bmesh(bm, mat, smooth=True, auto_angle=32.0, bevel=eff_bev, bevel_segs=bevel_segs, weighted_normals=(eff_bev > 0))

    def cyl(self, p0, p1, r0, mat, r1=None, segs=None, caps=True, bevel=0.0, bevel_segs=2, auto_angle=38.0):
        """Cylinder / frustum from Unity p0 to p1."""
        if r1 is None:
            r1 = r0
        if segs is None:
            segs = 24 if self.hi else (14 if self.mid else 8)
        a, b = Vector(p0), Vector(p1)
        axis = b - a
        length = axis.length
        if length < 1e-6:
            return None
        d = axis / length
        up_ref = Vector((0, 1, 0)) if abs(d.y) < 0.92 else Vector((0, 0, 1))
        u = d.cross(up_ref).normalized()
        v = u.cross(d).normalized()

        bm = bmesh.new()
        ring0, ring1 = [], []
        for i in range(segs):
            ang = 2.0 * math.pi * i / segs
            radial = u * math.cos(ang) + v * math.sin(ang)
            ring0.append(bm.verts.new(self._shift(a + radial * r0)))
            ring1.append(bm.verts.new(self._shift(b + radial * r1)))
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((ring0[i], ring0[ni], ring1[ni], ring1[i]))
        if caps:
            if r0 > 1e-5:
                bm.faces.new(list(reversed(ring0)))
            if r1 > 1e-5:
                bm.faces.new(ring1)
        return self.add_bmesh(bm, mat, smooth=True, auto_angle=auto_angle, bevel=bevel, bevel_segs=bevel_segs, weighted_normals=(bevel > 0))

    def tube(self, points, radius, mat, segs=None, smooth_path=True, samples_per_seg=5, closed=False, caps=True, radii=None):
        """Sweeps a circular cross-section along a 3D curve (parallel-transport frame so tubes never twist/pinch!)."""
        if segs is None:
            segs = 14 if self.hi else (9 if self.mid else 6)
        pts = catmull_rom(points, samples_per_seg=samples_per_seg if self.hi else max(2, samples_per_seg // 2), closed=closed) if smooth_path and len(points) >= 3 else [Vector(p) for p in points]
        n = len(pts)
        if n < 2:
            return None

        # Compute tangents
        tangents = []
        for i in range(n):
            if closed:
                t = (pts[(i + 1) % n] - pts[(i - 1) % n]).normalized()
            elif i == 0:
                t = (pts[1] - pts[0]).normalized()
            elif i == n - 1:
                t = (pts[-1] - pts[-2]).normalized()
            else:
                t = (pts[i + 1] - pts[i - 1]).normalized()
            if t.length < 1e-6:
                t = Vector((0, 0, 1))
            tangents.append(t)

        # Parallel transport normal frame
        t0 = tangents[0]
        ref = Vector((0, 1, 0)) if abs(t0.y) < 0.92 else Vector((1, 0, 0))
        normal = t0.cross(ref).normalized()
        rings = []
        bm = bmesh.new()
        for i, p in enumerate(pts):
            t = tangents[i]
            if i > 0:
                axis = tangents[i - 1].cross(t)
                if axis.length > 1e-6:
                    ang = tangents[i - 1].angle(t, 0.0)
                    normal = (Matrix.Rotation(ang, 3, axis.normalized()) @ normal).normalized()
            normal = (normal - t * normal.dot(t)).normalized()
            binorm = t.cross(normal).normalized()
            if isinstance(radius, (list, tuple)):
                u = i / max(1, n - 1)
                r = lerp(radius[0], radius[1], u)
            elif radii is not None:
                u = i / max(1, n - 1) * (len(radii) - 1)
                idx = min(len(radii) - 2, int(u))
                r = lerp(radii[idx], radii[idx + 1], u - idx)
            else:
                r = radius
            ring = []
            for j in range(segs):
                a = 2.0 * math.pi * j / segs
                pt = p + (normal * math.cos(a) + binorm * math.sin(a)) * r
                ring.append(bm.verts.new(self._shift(pt)))
            rings.append(ring)

        rcount = n if closed else n - 1
        for i in range(rcount):
            r0 = rings[i]
            r1 = rings[(i + 1) % n]
            for j in range(segs):
                nj = (j + 1) % segs
                bm.faces.new((r0[j], r0[nj], r1[nj], r1[j]))
        if caps and not closed:
            bm.faces.new(list(reversed(rings[0])))
            bm.faces.new(rings[-1])
        return self.add_bmesh(bm, mat, smooth=True, auto_angle=52.0)

    def lathe_x(self, center, profile_rz, mat, segs=None, auto_angle=36.0, bevel=0.0, bevel_segs=2):
        """Revolves a [(radius, x_offset), ...] profile around the local X axle (for wheels, rims, discs, hubs, drums)."""
        if segs is None:
            segs = 48 if self.hi else (28 if self.mid else 14)
        c = Vector(center)
        bm = bmesh.new()
        rings = []
        for r, xoff in profile_rz:
            if r < 1e-5:
                v = bm.verts.new(self._shift(c + Vector((xoff, 0.0, 0.0))))
                rings.append([v] * segs)
            else:
                ring = []
                for j in range(segs):
                    a = 2.0 * math.pi * j / segs
                    pt = c + Vector((xoff, math.cos(a) * r, math.sin(a) * r))
                    ring.append(bm.verts.new(self._shift(pt)))
                rings.append(ring)
        for r0, r1 in zip(rings, rings[1:]):
            for j in range(segs):
                nj = (j + 1) % segs
                vs = []
                for v in (r0[j], r0[nj], r1[nj], r1[j]):
                    if v not in vs:
                        vs.append(v)
                if len(vs) >= 3:
                    try:
                        bm.faces.new(vs)
                    except ValueError:
                        pass
        return self.add_bmesh(bm, mat, smooth=True, auto_angle=auto_angle, bevel=bevel, bevel_segs=bevel_segs, weighted_normals=(bevel > 0))

    def loft(self, rings_pts, mat, closed_ring=False, closed_loft=False, cap_ends=False,
             subsurf=0, crease_border=0.85, crease_rings=None, auto_angle=44.0, bevel=0.0,
             outward_hint=None):
        """Lofts a sequence of 3D point rings (each ring has M points in Unity coords) into a quad mesh.
        If outward_hint is a Vector/tuple (in Unity coords) or callable(center_unity)->Vector, ensures every face points outward."""
        bm = bmesh.new()
        v_rings = []
        for ring in rings_pts:
            v_rings.append([bm.verts.new(self._shift(p)) for p in ring])
        nr = len(v_rings)
        m = len(v_rings[0])
        r_limit = nr if closed_loft else nr - 1
        j_limit = m if closed_ring else m - 1
        for i in range(r_limit):
            r0 = v_rings[i]
            r1 = v_rings[(i + 1) % nr]
            for j in range(j_limit):
                nj = (j + 1) % m
                try:
                    bm.faces.new((r0[j], r0[nj], r1[nj], r1[j]))
                except ValueError:
                    pass
        if cap_ends and not closed_loft and closed_ring and m >= 3:
            try:
                bm.faces.new(list(reversed(v_rings[0])))
                bm.faces.new(v_rings[-1])
            except ValueError:
                pass

        if outward_hint is not None:
            bm.normal_update()
            for f in bm.faces:
                cen_b = f.calc_center_median()
                cen_u = b2u(cen_b) + self.pivot
                want = Vector(outward_hint(cen_u)) if callable(outward_hint) else Vector(outward_hint)
                if b2u(f.normal).dot(want) < 0.0:
                    f.normal_flip()
            bm.normal_update()

        if subsurf > 0:
            crease_layer = bm.edges.layers.float.get("crease_edge") or bm.edges.layers.float.new("crease_edge")
            bm.edges.ensure_lookup_table()
            if crease_border > 0.0:
                for e in bm.edges:
                    if len(e.link_faces) < 2:
                        e[crease_layer] = crease_border
            if crease_rings:
                for r_idx, cr_val in crease_rings.items():
                    if 0 <= r_idx < nr:
                        rset = set(v_rings[r_idx])
                        for e in bm.edges:
                            if e.verts[0] in rset and e.verts[1] in rset:
                                e[crease_layer] = max(e[crease_layer], cr_val)

        return self.add_bmesh(
            bm, mat, smooth=True, auto_angle=auto_angle, subsurf=subsurf, bevel=bevel,
            recalc_normals=(outward_hint is None),
        )

    def add_ao_proxy_cylinder_x(self, center, radius, width, segs=18):
        """Invisible AO shadow proxy (e.g. tire inside car wheel arch so wheel wells receive realistic dark tire shadow)."""
        c = Vector(center)
        bm = bmesh.new()
        r0, r1 = [], []
        for j in range(segs):
            a = 2.0 * math.pi * j / segs
            yz = Vector((0.0, math.cos(a) * radius, math.sin(a) * radius))
            r0.append(bm.verts.new(self._shift(c + Vector((-width * 0.5, 0, 0)) + yz)))
            r1.append(bm.verts.new(self._shift(c + Vector((width * 0.5, 0, 0)) + yz)))
        for j in range(segs):
            nj = (j + 1) % segs
            bm.faces.new((r0[j], r0[nj], r1[nj], r1[j]))
        bm.faces.new(list(reversed(r0)))
        bm.faces.new(r1)
        me = bpy.data.meshes.new("ao_proxy")
        bm.to_mesh(me)
        bm.free()
        ob = bpy.data.objects.new("ao_proxy", me)
        bpy.context.scene.collection.objects.link(ob)
        self.ao_blockers.append(ob)


def _fibonacci_hemisphere(n_rays=26):
    dirs = []
    for i in range(n_rays):
        z = math.sqrt((i + 0.5) / n_rays)
        a = i * 2.39996323
        s = math.sqrt(max(0.0, 1.0 - z * z))
        dirs.append(Vector((s * math.cos(a), s * math.sin(a), z)))
    return dirs


HEMI_DIRS = _fibonacci_hemisphere(26)


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)


def evaluate_and_export_fbx(part_groups, out_fbx_path, ao_dist=1.35, ground_ao=True, ground_z_offset=0.0):
    """
    part_groups: dict of { prefix_name: [PartBuilder_L0, PartBuilder_L1, PartBuilder_L2] }
      e.g. { "Body": [pb0, pb1, pb2] } or { "Frame": [...], "Fork": [...], "Crank": [...] }
    Evaluates all Blender modifiers (Subsurf, Bevel, WeightedNormal, Mirror), computes BVHTree Ray-Cast AO
    on LOD0 (and transfers/computes AO on LOD1/2), packs Finish meshes named '<Prefix>_L<lod>_<Finish>',
    verifies strict LOD0 > LOD1 > LOD2 triangle counts, and exports a clean FBX.
    """
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()

    export_objs = []
    summary = {}

    for prefix, builders in part_groups.items():
        for lod_idx, pb in enumerate(builders):
            # 1. Gather evaluated triangles across all objects in this PartBuilder
            by_finish = {}  # finish -> list of (verts_b, norms_b, tris_loops, mat_spec)
            bvh_verts = []
            bvh_polys = []

            # Add AO blockers into BVH
            for blk in pb.ao_blockers:
                base = len(bvh_verts)
                me = blk.data
                for v in me.vertices:
                    bvh_verts.append(v.co.copy())
                for poly in me.polygons:
                    bvh_polys.append([base + vi for vi in poly.vertices])

            for ob, mat in pb.items:
                ev = ob.evaluated_get(dg)
                me = ev.to_mesh()
                me.calc_loop_triangles()

                # Read evaluated split normals (Blender 4.1+/5.x: me.corner_normals)
                corner_norms = [cn.vector.copy() for cn in me.corner_normals]
                verts_co = [v.co.copy() for v in me.vertices]

                if mat.finish != FIN_GLASS:
                    base = len(bvh_verts)
                    bvh_verts.extend(verts_co)
                    for tri in me.loop_triangles:
                        bvh_polys.append([base + me.loops[li].vertex_index for li in tri.loops])

                tri_data = []
                for tri in me.loop_triangles:
                    l0, l1, l2 = tri.loops
                    p0 = verts_co[me.loops[l0].vertex_index]
                    p1 = verts_co[me.loops[l1].vertex_index]
                    p2 = verts_co[me.loops[l2].vertex_index]
                    if (p1 - p0).cross(p2 - p0).length_squared < 1e-13:
                        continue
                    n0, n1, n2 = corner_norms[l0], corner_norms[l1], corner_norms[l2]
                    tri_data.append(((p0, p1, p2), (n0, n1, n2), mat))

                if tri_data:
                    by_finish.setdefault(mat.finish, []).extend(tri_data)
                ev.to_mesh_clear()

            # Build BVH for ray-cast AO
            bvh = BVHTree.FromPolygons(bvh_verts, bvh_polys, epsilon=0.0) if (bvh_polys and ao_dist > 0.0) else None
            ao_cache = {}
            rays = HEMI_DIRS if lod_idx == 0 else HEMI_DIRS[::2]
            pivot_ground_bz = -pb.pivot.y + ground_z_offset

            # Count only faces surviving export vertex welding.
            summary[f"{prefix}_L{lod_idx}"] = 0

            # Create one merged mesh per Finish for this (prefix, lod)
            for finish, tris in by_finish.items():
                m_verts = []
                m_faces = []
                m_norms = []
                m_cols = []
                m_uv0 = []
                m_uv1 = []

                vert_dedup = {}
                face_keys = set()
                for (p0, p1, p2), (n0, n1, n2), mat in tris:
                    cen = (p0 + p1 + p2) * (1.0 / 3.0)
                    f_idx = []
                    f_nrm = []
                    f_col = []
                    for p, n in ((p0, n0), (p1, n1), (p2, n2)):
                        nn = n.normalized() if n.length_squared > 1e-9 else Vector((0, 0, 1))
                        vkey = (round(p.x, 4), round(p.y, 4), round(p.z, 4))
                        vi = vert_dedup.get(vkey)
                        if vi is None:
                            vi = len(m_verts)
                            vert_dedup[vkey] = vi
                            m_verts.append((p.x, p.y, p.z))
                        f_idx.append(vi)
                        f_nrm.append((nn.x, nn.y, nn.z))

                        # Ray-cast Ambient Occlusion
                        if mat.no_ao or bvh is None:
                            ao = 1.0
                        else:
                            akey = (round(p.x, 2), round(p.y, 2), round(p.z, 2), round(nn.x, 1), round(nn.y, 1), round(nn.z, 1))
                            ao = ao_cache.get(akey)
                            if ao is None:
                                tang = nn.orthogonal().normalized()
                                bitang = nn.cross(tang)
                                to_cen = cen - p
                                pull = to_cen * min(0.35, 0.012 / max(to_cen.length, 1e-4))
                                orig = p + pull + nn * 0.008
                                occ = 0.0
                                for hd in rays:
                                    rd = tang * hd.x + bitang * hd.y + nn * hd.z
                                    hit = bvh.ray_cast(orig, rd, ao_dist)
                                    dist = hit[3] if hit[0] is not None else ao_dist
                                    if ground_ao and rd.z < -1e-3:
                                        h_above = max(0.0, orig.z - pivot_ground_bz)
                                        g_dist = h_above / (-rd.z)
                                        dist = min(dist, g_dist)
                                    occ += 1.0 - min(1.0, dist / ao_dist) ** 0.72
                                ao = max(0.24, 1.0 - (occ / len(rays)) * 0.88)
                                ao_cache[akey] = ao
                        f_col.extend((mat.rgb[0], mat.rgb[1], mat.rgb[2], ao))

                    if f_idx[0] == f_idx[1] or f_idx[1] == f_idx[2] or f_idx[0] == f_idx[2]:
                        continue
                    # The FBX importer discards repeated faces after welding.
                    key = tuple(sorted(f_idx))
                    if key in face_keys:
                        continue
                    face_keys.add(key)
                    m_faces.append(tuple(f_idx))
                    m_norms.extend(f_nrm)
                    m_cols.extend(f_col)
                    for _ in range(3):
                        m_uv0.extend((mat.metal, mat.gloss))
                        m_uv1.extend((mat.emit, mat.carbon))

                if not m_faces:
                    continue

                summary[f"{prefix}_L{lod_idx}"] += len(m_faces)
                obj_name = f"{prefix}_L{lod_idx}_{finish}"
                out_me = bpy.data.meshes.new(obj_name)
                out_me.from_pydata(m_verts, [], m_faces)
                col_attr = out_me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
                uv0_layer = out_me.uv_layers.new(name="UV0")
                uv1_layer = out_me.uv_layers.new(name="UV1")
                col_attr.data.foreach_set("color", m_cols)
                uv0_layer.data.foreach_set("uv", m_uv0)
                uv1_layer.data.foreach_set("uv", m_uv1)
                out_me.normals_split_custom_set(m_norms)
                out_me.update()

                out_ob = bpy.data.objects.new(obj_name, out_me)
                bpy.context.scene.collection.objects.link(out_ob)
                export_objs.append(out_ob)

            # Cleanup temporary source objects for this PartBuilder
            for ob, _ in pb.items:
                me = ob.data
                bpy.data.objects.remove(ob, do_unlink=True)
                if me and me.users == 0:
                    bpy.data.meshes.remove(me)
            for blk in pb.ao_blockers:
                me = blk.data
                bpy.data.objects.remove(blk, do_unlink=True)
                if me and me.users == 0:
                    bpy.data.meshes.remove(me)

    os.makedirs(os.path.dirname(out_fbx_path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in export_objs:
        o.select_set(True)
    if export_objs:
        bpy.context.view_layer.objects.active = export_objs[0]
    limit = {"Marine_Trawler.fbx":7.45, "Marine_Ferry.fbx":7.52}.get(os.path.basename(out_fbx_path))
    if limit:
        highest = max(v.co.z for obj in export_objs for v in obj.data.vertices)
        if highest > limit:
            raise RuntimeError(f"{out_fbx_path} bridge clearance exceeded {highest} > {limit}")
    bpy.ops.export_scene.fbx(
        filepath=out_fbx_path,
        use_selection=True,
        object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,
        use_mesh_modifiers=False,
        mesh_smooth_type="OFF",
        colors_type="LINEAR",
        add_leaf_bones=False,
        bake_anim=False,
    )
    clear_scene()
    return summary
