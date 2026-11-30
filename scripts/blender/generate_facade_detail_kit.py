"""
Blender 5.3 headless script: Generates the GRIDROAM Neighborhood Facade Detail Kit
(9 low-poly Istanbul residential facade & rooftop props sharing 1 material + 1 4x4 palette atlas).

Outputs:
  - Assets/GRIDROAM/Resources/OurWorldFacadeKit/FK_PaletteAlbedo.png       (256x256, 4x4 sRGB)
  - Assets/GRIDROAM/Resources/OurWorldFacadeKit/FK_PaletteMetalSmooth.png  (256x256, 4x4 linear R=Metallic, A=Smoothness)
  - Assets/GRIDROAM/Resources/OurWorldFacadeKit/FK_*.fbx                   (9 parts, pivot & axis Unity-ready)
  - scripts/blender/blend_sources/facade_detail_kit.blend                  (source blend with all 9 parts)
  - scripts/blender/facade_kit_preview.png                                 (3/4 studio lineup render)

Coordinate mapping (matches generate_hamidiye_8_avenues.py export_fbx):
  axis_forward="Z", axis_up="Y", bake_space_transform=True
  Blender (+X, +Y, +Z) -> Unity (+X right, +Z forward/outward, +Y up)
  - Wall parts (FK_SplitAC, FK_Dish, FK_BoilerFlue, FK_Downpipe, FK_LaundryLine, FK_WindowGrille):
      Wall plane at Y=0, geometry extends into +Y (Unity local +Z outward from wall).
      FK_Downpipe pivot at bottom (Z=0..3.0); other wall parts centered on wall-touching face.
  - Roof parts (FK_SolarHeater, FK_TvAntenna, FK_WaterTank):
      Base at Z=0, geometry extends into +Z (Unity +Y up).
      FK_SolarHeater panels face +Y (Unity local +Z).
"""

import math
import os
import random
import struct
import zlib

import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "GRIDROAM", "Resources", "OurWorldFacadeKit")
BLEND_DIR = os.path.join(SCRIPT_DIR, "blend_sources")
BLEND_PATH = os.path.join(BLEND_DIR, "facade_detail_kit.blend")
PREVIEW_IMG = os.path.join(SCRIPT_DIR, "facade_kit_preview.png")

os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(BLEND_DIR, exist_ok=True)

# ---------------------------------------------------------------------------
# 1. 4x4 PALETTE ATLAS DEFINITION (16 tiles, 64x64 each -> 256x256)
#    Index i -> col = i % 4, row = i // 4 (row 0 = bottom, UV v in [0, 0.25])
#    Format: key: (idx, (r, g, b), metallic, smoothness)
# ---------------------------------------------------------------------------
PALETTE = {
    "dirty_white_plastic": (0,  (0.84, 0.83, 0.78), 0.00, 0.35),
    "cream_plastic":       (1,  (0.86, 0.80, 0.69), 0.00, 0.35),
    "galvanized_metal":    (2,  (0.62, 0.65, 0.68), 0.90, 0.55),
    "rusty_metal":         (3,  (0.41, 0.30, 0.24), 0.30, 0.15),
    "dark_rubber_black":   (4,  (0.11, 0.11, 0.12), 0.05, 0.25),
    "solar_glass_navy":    (5,  (0.06, 0.12, 0.26), 0.00, 0.85),
    "aluminum":            (6,  (0.76, 0.79, 0.82), 0.92, 0.62),
    "white_painted_sheet": (7,  (0.90, 0.90, 0.88), 0.25, 0.50),
    "pvc_grey_pipe":       (8,  (0.52, 0.54, 0.56), 0.00, 0.40),
    "orange_brown_rust":   (9,  (0.56, 0.27, 0.13), 0.25, 0.15),
    "copper":              (10, (0.72, 0.42, 0.25), 0.92, 0.60),
    "dark_brown_wood":     (11, (0.31, 0.20, 0.12), 0.00, 0.25),
    "blue_laundry":        (12, (0.21, 0.45, 0.75), 0.00, 0.15),
    "red_laundry":         (13, (0.75, 0.19, 0.21), 0.00, 0.15),
    "white_laundry":       (14, (0.91, 0.90, 0.87), 0.00, 0.15),
    "concrete_grey":       (15, (0.57, 0.56, 0.53), 0.00, 0.18),
}

# Triangle budgets per part (strictly enforced!)
TRI_BUDGETS = {
    "FK_SplitAC": 350,
    "FK_SolarHeater": 900,
    "FK_Dish": 260,
    "FK_TvAntenna": 160,
    "FK_BoilerFlue": 120,
    "FK_Downpipe": 70,
    "FK_LaundryLine": 220,
    "FK_WindowGrille": 200,
    "FK_WaterTank": 200,
}


def clamp01(v):
    return 0.0 if v < 0.0 else (1.0 if v > 1.0 else v)


def write_rgba_png(filepath, width, height, rows_top_to_bottom):
    """Write an exact bit-accurate 8-bit RGBA PNG using Python stdlib (no color-management shifts)."""
    def png_chunk(chunk_type, data):
        chunk = chunk_type + data
        return struct.pack(">I", len(data)) + chunk + struct.pack(">I", zlib.crc32(chunk) & 0xFFFFFFFF)

    raw = bytearray()
    for row in rows_top_to_bottom:
        raw.append(0)  # Filter type 0 (None)
        raw.extend(row)

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)  # 8-bit RGBA
    idat = zlib.compress(bytes(raw), level=9)
    png_bytes = b"\x89PNG\r\n\x1a\n" + png_chunk(b"IHDR", ihdr) + png_chunk(b"IDAT", idat) + png_chunk(b"IEND", b"")
    with open(filepath, "wb") as f:
        f.write(png_bytes)


def _value_noise_2d(seed, grid_n):
    rng = random.Random(seed)
    g = [[rng.random() for _ in range(grid_n)] for _ in range(grid_n)]

    def sample(u, v):
        gx = (u * grid_n) % grid_n
        gy = (v * grid_n) % grid_n
        x0, y0 = int(gx), int(gy)
        x1, y1 = (x0 + 1) % grid_n, (y0 + 1) % grid_n
        fx, fy = gx - x0, gy - y0
        fx = fx * fx * (3.0 - 2.0 * fx)
        fy = fy * fy * (3.0 - 2.0 * fy)
        return (g[y0][x0] * (1.0 - fx) + g[y0][x1] * fx) * (1.0 - fy) + (g[y1][x0] * (1.0 - fx) + g[y1][x1] * fx) * fy

    return sample


def generate_palette_atlases():
    """Generate 256x256 4x4 Albedo and MetalSmooth PNG atlases with micro-noise and 8% edge dirt darkening."""
    size = 256
    tile_sz = 64
    albedo_rows = [bytearray(size * 4) for _ in range(size)]
    ms_rows = [bytearray(size * 4) for _ in range(size)]

    for key, (idx, (br, bg, bb), metal, smooth) in PALETTE.items():
        col = idx % 4
        row = idx // 4  # row 0 = bottom (v in [0..0.25])

        n_coarse = _value_noise_2d(1000 + idx * 31, 8)
        n_fine = _value_noise_2d(2000 + idx * 53, 24)
        rng = random.Random(3000 + idx * 97)

        for ly in range(tile_sz):
            v_local = (ly + 0.5) / tile_sz
            y_from_bottom = row * tile_sz + ly
            y_png = (size - 1) - y_from_bottom
            a_row = albedo_rows[y_png]
            m_row = ms_rows[y_png]

            for lx in range(tile_sz):
                u_local = (lx + 0.5) / tile_sz
                x_png = col * tile_sz + lx

                # Edge dirt darkening: 0% at center -> 8% toward tile border
                dx = abs(u_local - 0.5) * 2.0
                dy = abs(v_local - 0.5) * 2.0
                edge = max(dx, dy)
                dirt_mul = 1.0 - 0.08 * (edge ** 1.6)

                # Subtle organic surface noise (~+-3.5%)
                nv = (n_coarse(u_local, v_local) - 0.5) * 0.05 + (n_fine(u_local, v_local) - 0.5) * 0.03
                grain = (rng.random() - 0.5) * 0.015
                shade = dirt_mul * (1.0 + nv + grain)

                # Slightly warmer grime tint near borders
                r = clamp01(br * shade)
                g = clamp01(bg * shade * (1.0 - 0.012 * edge))
                b = clamp01(bb * shade * (1.0 - 0.025 * edge))

                off = x_png * 4
                a_row[off + 0] = int(round(r * 255.0))
                a_row[off + 1] = int(round(g * 255.0))
                a_row[off + 2] = int(round(b * 255.0))
                a_row[off + 3] = 255

                # MetalSmooth: R=Metallic, G=Metallic, B=Metallic, A=Smoothness (linear)
                m_val = clamp01(metal * (1.0 - 0.05 * edge))
                s_val = clamp01(smooth + nv * 0.45 - 0.04 * edge)
                m_byte = int(round(m_val * 255.0))
                s_byte = int(round(s_val * 255.0))

                m_row[off + 0] = m_byte
                m_row[off + 1] = m_byte
                m_row[off + 2] = m_byte
                m_row[off + 3] = s_byte

    albedo_path = os.path.join(OUT_DIR, "FK_PaletteAlbedo.png")
    ms_path = os.path.join(OUT_DIR, "FK_PaletteMetalSmooth.png")
    write_rgba_png(albedo_path, size, size, albedo_rows)
    write_rgba_png(ms_path, size, size, ms_rows)
    print(f"Generated atlas textures:\n  {albedo_path}\n  {ms_path}")
    return albedo_path, ms_path


# ---------------------------------------------------------------------------
# 2. BLENDER SHARED MATERIAL (uses the generated atlas PNGs)
# ---------------------------------------------------------------------------
def get_or_create_kit_material(albedo_path, ms_path):
    mat_name = "FK_PaletteMat"
    if mat_name in bpy.data.materials:
        return bpy.data.materials[mat_name]

    mat = bpy.data.materials.new(name=mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nodes = nt.nodes
    links = nt.links

    bsdf = nodes.get("Principled BSDF")
    if bsdf is None:
        bsdf = nodes.new("ShaderNodeBsdfPrincipled")

    # Albedo texture node
    tex_alb = nodes.new("ShaderNodeTexImage")
    tex_alb.location = (-520, 260)
    img_alb = bpy.data.images.load(albedo_path, check_existing=True)
    try:
        img_alb.colorspace_settings.name = "sRGB"
    except Exception:
        pass
    tex_alb.image = img_alb
    if "Base Color" in bsdf.inputs:
        links.new(tex_alb.outputs["Color"], bsdf.inputs["Base Color"])

    # MetalSmooth texture node (R -> Metallic, 1 - A -> Roughness)
    tex_ms = nodes.new("ShaderNodeTexImage")
    tex_ms.location = (-520, -80)
    img_ms = bpy.data.images.load(ms_path, check_existing=True)
    try:
        img_ms.colorspace_settings.name = "Non-Color"
    except Exception:
        pass
    try:
        img_ms.alpha_mode = "CHANNEL_PACKED"
    except Exception:
        pass
    tex_ms.image = img_ms

    sep = None
    try:
        sep = nodes.new("ShaderNodeSeparateColor")
    except Exception:
        try:
            sep = nodes.new("ShaderNodeSeparateRGB")
        except Exception:
            sep = None

    if sep is not None and "Metallic" in bsdf.inputs:
        sep.location = (-260, -20)
        links.new(tex_ms.outputs["Color"], sep.inputs[0])
        links.new(sep.outputs[0], bsdf.inputs["Metallic"])

    if "Roughness" in bsdf.inputs:
        try:
            math_inv = nodes.new("ShaderNodeMath")
            math_inv.operation = "SUBTRACT"
            math_inv.use_clamp = True
            math_inv.location = (-260, -200)
            math_inv.inputs[0].default_value = 1.0
            links.new(tex_ms.outputs["Alpha"], math_inv.inputs[1])
            links.new(math_inv.outputs["Value"], bsdf.inputs["Roughness"])
        except Exception:
            bsdf.inputs["Roughness"].default_value = 0.55

    return mat


# ---------------------------------------------------------------------------
# 3. BMESH GEOMETRY HELPERS (exact poly control + middle-60% tile UVs)
# ---------------------------------------------------------------------------
class KitMeshBuilder:
    """Builds a single low-poly mesh with per-face palette tile assignments."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.tile_layer = self.bm.faces.layers.int.new("fk_tile")

    def _tag_faces(self, faces, tile_key, smooth=False):
        tile_idx = PALETTE[tile_key][0]
        for f in faces:
            f[self.tile_layer] = tile_idx
            f.smooth = smooth

    def add_box(self, center, size, tile_key, rot_deg=(0.0, 0.0, 0.0), skip_neg_y=False):
        sx, sy, sz = size
        mat = (
            Matrix.Translation(Vector(center))
            @ Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
            @ Matrix.Diagonal((sx, sy, sz, 1.0))
        )
        res = bmesh.ops.create_cube(self.bm, size=1.0, matrix=mat)
        verts = set(res["verts"])
        faces = [f for f in self.bm.faces if all(v in verts for v in f.verts)]
        if skip_neg_y:
            # Optional wall-flush back-face cull for tight poly budgets
            kept = []
            for f in faces:
                f.normal_update()
                if f.normal.y < -0.85:
                    self.bm.faces.remove(f)
                else:
                    kept.append(f)
            faces = kept
        self._tag_faces(faces, tile_key, smooth=False)
        return faces

    def add_cyl(self, center, radius, depth, segs, tile_key, rot_deg=(0.0, 0.0, 0.0),
                cap_ends=True, radius2=None, smooth=True):
        r1 = radius
        r2 = radius if radius2 is None else radius2
        mat = (
            Matrix.Translation(Vector(center))
            @ Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
        )
        res = bmesh.ops.create_cone(
            self.bm,
            cap_ends=cap_ends,
            cap_tris=False,
            segments=segs,
            radius1=r1,
            radius2=r2,
            depth=depth,
            matrix=mat,
        )
        verts = set(res["verts"])
        faces = [f for f in self.bm.faces if all(v in verts for v in f.verts)]
        for f in faces:
            # Keep flat caps crisp, side walls smooth
            f.normal_update()
            is_cap = len(f.verts) > 4
            f[self.tile_layer] = PALETTE[tile_key][0]
            f.smooth = smooth and not is_cap
        return faces

    def add_ring(self, center, r_outer, r_inner, thickness, segs, tile_key, rot_deg=(0.0, 0.0, 0.0), smooth=True):
        """Build a 3D hollow circular ring (e.g. AC fan grille ring) centered in XY, extruded along Z."""
        mat = (
            Matrix.Translation(Vector(center))
            @ Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
        )
        hz = thickness * 0.5
        fo_verts, fi_verts, bo_verts, bi_verts = [], [], [], []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            ca, sa = math.cos(a), math.sin(a)
            fo_verts.append(self.bm.verts.new(mat @ Vector((ca * r_outer, sa * r_outer, +hz))))
            fi_verts.append(self.bm.verts.new(mat @ Vector((ca * r_inner, sa * r_inner, +hz))))
            bo_verts.append(self.bm.verts.new(mat @ Vector((ca * r_outer, sa * r_outer, -hz))))
            bi_verts.append(self.bm.verts.new(mat @ Vector((ca * r_inner, sa * r_inner, -hz))))

        faces = []
        for i in range(segs):
            j = (i + 1) % segs
            # Front annulus, outer wall, inner wall (skip hidden back face against casing to save tris!)
            faces.append(self.bm.faces.new((fi_verts[i], fo_verts[i], fo_verts[j], fi_verts[j])))
            faces.append(self.bm.faces.new((bo_verts[i], bo_verts[j], fo_verts[j], fo_verts[i])))
            faces.append(self.bm.faces.new((fi_verts[i], fi_verts[j], bi_verts[j], bi_verts[i])))
        self._tag_faces(faces, tile_key, smooth=smooth)
        return faces

    def add_tube_path(self, points, radius, segs, tile_key, cap_ends=False, smooth=True):
        """Extrude a low-poly circular tube along a 3D polyline."""
        if len(points) < 2:
            return []
        rings = []
        pts = [Vector(p) for p in points]
        for idx, p in enumerate(pts):
            if idx == 0:
                tangent = (pts[1] - pts[0]).normalized()
            elif idx == len(pts) - 1:
                tangent = (pts[-1] - pts[-2]).normalized()
            else:
                t0 = (pts[idx] - pts[idx - 1]).normalized()
                t1 = (pts[idx + 1] - pts[idx]).normalized()
                tangent = (t0 + t1)
                tangent = tangent.normalized() if tangent.length > 1e-4 else t1
            ref = Vector((0, 0, 1)) if abs(tangent.z) < 0.9 else Vector((1, 0, 0))
            u = tangent.cross(ref).normalized()
            v = tangent.cross(u).normalized()
            ring = []
            for s in range(segs):
                a = 2.0 * math.pi * s / segs
                ring.append(self.bm.verts.new(p + (u * math.cos(a) + v * math.sin(a)) * radius))
            rings.append(ring)

        faces = []
        for r_idx in range(len(rings) - 1):
            r0, r1 = rings[r_idx], rings[r_idx + 1]
            for s in range(segs):
                sn = (s + 1) % segs
                faces.append(self.bm.faces.new((r0[s], r0[sn], r1[sn], r1[s])))
        if cap_ends:
            faces.append(self.bm.faces.new(list(reversed(rings[0]))))
            faces.append(self.bm.faces.new(list(rings[-1])))
        self._tag_faces(faces, tile_key, smooth=smooth)
        return faces

    def add_double_sided_quad(self, p0, p1, p2, p3, tile_key):
        """Two-sided quad (front + back separate triangles) for hanging laundry cloths."""
        v0 = self.bm.verts.new(Vector(p0))
        v1 = self.bm.verts.new(Vector(p1))
        v2 = self.bm.verts.new(Vector(p2))
        v3 = self.bm.verts.new(Vector(p3))
        f_front = self.bm.faces.new((v0, v1, v2, v3))

        # Offset back slightly by 0.002 along normal to avoid z-fighting in double-sided shadow maps
        f_front.normal_update()
        off = -f_front.normal * 0.0025
        b0 = self.bm.verts.new(Vector(p0) + off)
        b1 = self.bm.verts.new(Vector(p1) + off)
        b2 = self.bm.verts.new(Vector(p2) + off)
        b3 = self.bm.verts.new(Vector(p3) + off)
        f_back = self.bm.faces.new((b0, b3, b2, b1))

        self._tag_faces([f_front, f_back], tile_key, smooth=False)
        return [f_front, f_back]

    def add_parabolic_dish(self, center, radius, depth, segs, tile_front, tile_back, rot_deg=(0.0, 0.0, 0.0)):
        """Build a solid low-poly parabolic dish (front concave + back convex + rim)."""
        mat = (
            Matrix.Translation(Vector(center))
            @ Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
        )
        thick = 0.016
        # Local dish axis = +Y (bowl opens toward +Y, center at y=0, rim at y=+depth)
        f_center = self.bm.verts.new(mat @ Vector((0.0, 0.0, 0.0)))
        b_center = self.bm.verts.new(mat @ Vector((0.0, -thick, 0.0)))

        r_mid = radius * 0.52
        d_mid = depth * (0.52 ** 2)

        f_mid, f_rim = [], []
        b_mid, b_rim = [], []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            ca, sa = math.cos(a), math.sin(a)
            f_mid.append(self.bm.verts.new(mat @ Vector((ca * r_mid, d_mid, sa * r_mid))))
            f_rim.append(self.bm.verts.new(mat @ Vector((ca * radius, depth, sa * radius))))
            b_mid.append(self.bm.verts.new(mat @ Vector((ca * r_mid, d_mid - thick, sa * r_mid))))
            b_rim.append(self.bm.verts.new(mat @ Vector((ca * radius, depth - thick, sa * radius))))

        front_faces = []
        back_faces = []
        for i in range(segs):
            j = (i + 1) % segs
            front_faces.append(self.bm.faces.new((f_center, f_mid[j], f_mid[i])))
            front_faces.append(self.bm.faces.new((f_mid[i], f_mid[j], f_rim[j], f_rim[i])))
            back_faces.append(self.bm.faces.new((b_center, b_mid[i], b_mid[j])))
            back_faces.append(self.bm.faces.new((b_mid[i], b_rim[i], b_rim[j], b_mid[j])))
            # Rim cap
            front_faces.append(self.bm.faces.new((f_rim[i], f_rim[j], b_rim[j], b_rim[i])))

        self._tag_faces(front_faces, tile_front, smooth=True)
        self._tag_faces(back_faces, tile_back, smooth=True)
        return front_faces + back_faces

    def finalize(self, mat):
        """Recalc normals, triangulate cleanly, map every face UV into middle 60% of its tile, create Object."""
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        bmesh.ops.triangulate(self.bm, faces=self.bm.faces, quad_method="BEAUTY", ngon_method="BEAUTY")

        uv_layer = self.bm.loops.layers.uv.verify()
        for f in self.bm.faces:
            tile_idx = f[self.tile_layer]
            col = tile_idx % 4
            row = tile_idx // 4

            # Project face onto its own 2D tangent plane, normalize to [0, 1], then place in middle 60% [0.20, 0.80]
            n = f.normal
            if n.length < 1e-6:
                n = Vector((0, 0, 1))
            ref = Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((1, 0, 0))
            u_axis = n.cross(ref).normalized()
            v_axis = n.cross(u_axis).normalized()

            coords = [(loop.vert.co.dot(u_axis), loop.vert.co.dot(v_axis)) for loop in f.loops]
            us = [c[0] for c in coords]
            vs = [c[1] for c in coords]
            umin, umax = min(us), max(us)
            vmin, vmax = min(vs), max(vs)
            du = max(umax - umin, 1e-5)
            dv = max(vmax - vmin, 1e-5)

            for loop, (cu, cv) in zip(f.loops, coords):
                fu = (cu - umin) / du
                fv = (cv - vmin) / dv
                # Strictly inside middle 60% of tile: [0.20, 0.80] -> zero mipmap bleed!
                u = (col + 0.20 + 0.60 * fu) / 4.0
                v = (row + 0.20 + 0.60 * fv) / 4.0
                loop[uv_layer].uv = (u, v)

        mesh = bpy.data.meshes.new(self.name + "_Mesh")
        self.bm.to_mesh(mesh)
        self.bm.free()
        mesh.update()

        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(obj)
        obj.data.materials.append(mat)
        return obj


# ---------------------------------------------------------------------------
# 4. THE 9 FACADE & ROOFTOP PROP BUILDERS
# ---------------------------------------------------------------------------

def build_fk_split_ac(mat):
    """a. FK_SplitAC: 0.80x0.55x0.28 condenser, round fan grille ring, 2 L-brackets, drain pipe. <= 350 tris."""
    b = KitMeshBuilder("FK_SplitAC")
    # Wall at Y=0, protrudes into +Y. Center of wall-touching face at (0, 0, 0).
    # Main casing (0.80W x 0.28D x 0.55H), spaced 0.06m off wall on brackets
    b.add_box((0.0, 0.20, 0.0), (0.80, 0.28, 0.55), "dirty_white_plastic")
    # Top overhanging lid
    b.add_box((0.0, 0.205, 0.282), (0.82, 0.295, 0.024), "white_painted_sheet")
    # Right service panel & side louvers
    b.add_box((0.26, 0.344, 0.03), (0.20, 0.012, 0.36), "cream_plastic", skip_neg_y=True)
    # Dark circular recessed fan backing on left-center of front face (x=-0.12)
    b.add_cyl((-0.12, 0.343, 0.0), 0.205, 0.008, 12, "dark_rubber_black", rot_deg=(90.0, 0.0, 0.0), cap_ends=True)
    # Outer round fan grille ring (14 segs -> 14*6 = 84 tris)
    b.add_ring((-0.12, 0.354, 0.0), 0.215, 0.185, 0.018, 14, "galvanized_metal", rot_deg=(90.0, 0.0, 0.0))
    # Inner fan motor hub (8 segs)
    b.add_cyl((-0.12, 0.356, 0.0), 0.048, 0.014, 8, "dark_rubber_black", rot_deg=(90.0, 0.0, 0.0))
    # 3 protective grille cross-bars across fan opening
    b.add_box((-0.12, 0.358, 0.0), (0.40, 0.010, 0.016), "galvanized_metal", skip_neg_y=True)
    b.add_box((-0.12, 0.358, 0.0), (0.016, 0.010, 0.40), "galvanized_metal", skip_neg_y=True)
    b.add_box((-0.12, 0.358, 0.095), (0.34, 0.008, 0.012), "galvanized_metal", skip_neg_y=True)
    b.add_box((-0.12, 0.358, -0.095), (0.34, 0.008, 0.012), "galvanized_metal", skip_neg_y=True)

    # Two L-shaped wall mounting iron brackets (x = -0.26, +0.26)
    for sx in (-0.26, 0.26):
        # Vertical wall leg (touches Y=0)
        b.add_box((sx, 0.016, -0.14), (0.04, 0.032, 0.36), "rusty_metal", skip_neg_y=True)
        # Horizontal support arm under unit
        b.add_box((sx, 0.175, -0.292), (0.04, 0.35, 0.034), "galvanized_metal")

    # Right-side copper valve cover + PVC condensation drain hose curving back to wall
    b.add_box((0.425, 0.18, -0.15), (0.05, 0.09, 0.12), "copper")
    b.add_tube_path(
        [
            (0.42, 0.18, -0.20),
            (0.45, 0.15, -0.34),
            (0.43, 0.06, -0.46),
            (0.42, 0.02, -0.60),
        ],
        radius=0.016,
        segs=6,
        tile_key="pvc_grey_pipe",
        cap_ends=False,
    )
    return b.finalize(mat)


def build_fk_solar_heater(mat):
    """b. FK_SolarHeater: 2 tilted 1.0x1.9m (45 deg) panels, top Ø0.5x1.9m tank (16 seg), alu frame. <= 900 tris."""
    b = KitMeshBuilder("FK_SolarHeater")
    # Roof piece: base at Z=0, extends up (+Z), panels face +Y (Unity +Z).
    # Panel inclination: 45 degrees -> lower edge at front (+Y), upper edge at back (-Y).
    # Panel center around y=+0.18, z=0.82. Length 1.9m -> spans dy=1.344, dz=1.344.
    # Bottom edge at (y=+0.85, z=0.15), top edge at (y=-0.49, z=1.49).
    panel_y = 0.18
    panel_z = 0.82
    tilt_deg = 45.0  # local +Z rotated toward +Y when rot_x = -45? Let's check right-hand rule:
    # Rotating a box whose long axis is Z (height=1.9) and face normal is +Y around X by +45 deg:
    # y' = y*cos(45) - z*sin(45), z' = y*sin(45) + z*cos(45)
    # Wait: for +Z top to tilt toward -Y (back), y' should be negative when z > 0 -> rot_x = +45 deg!
    # And front normal (0, 1, 0) becomes (0, +0.707, +0.707) -> faces +Y and UP (+Z)! Perfect!
    for px in (-0.54, 0.54):
        # Aluminum collector frame (1.0W x 0.075D x 1.90L)
        b.add_box((px, panel_y, panel_z), (1.00, 0.075, 1.90), "aluminum", rot_deg=(tilt_deg, 0.0, 0.0))
        # Dark navy solar collector glass surface facing +Y/+Z
        off_n = 0.042
        ny = off_n * math.cos(math.radians(tilt_deg))
        nz = off_n * math.sin(math.radians(tilt_deg))
        b.add_box((px, panel_y + ny, panel_z + nz), (0.91, 0.016, 1.81), "solar_glass_navy", rot_deg=(tilt_deg, 0.0, 0.0))
        # 5 collector absorber tubes/ribs along panel length (6-sided cylinders)
        for ti in range(5):
            tx = px - 0.34 + ti * 0.17
            b.add_cyl(
                (tx, panel_y + ny * 1.25, panel_z + nz * 1.25),
                0.022,
                1.76,
                6,
                "solar_glass_navy",
                rot_deg=(tilt_deg, 0.0, 0.0),
                cap_ends=False,
            )

    # Top horizontal cylindrical storage tank: Ø0.5m (r=0.25) x 1.9m long along X, 16 segments
    tank_y = -0.58
    tank_z = 1.72
    b.add_cyl((0.0, tank_y, tank_z), 0.25, 1.90, 16, "white_painted_sheet", rot_deg=(0.0, 90.0, 0.0), cap_ends=True)
    # Tank end caps trim rings (aluminum) + 2 galvanized mounting straps
    for sx in (-0.955, 0.955):
        b.add_cyl((sx, tank_y, tank_z), 0.256, 0.025, 16, "aluminum", rot_deg=(0.0, 90.0, 0.0), cap_ends=False)
    for sx in (-0.62, 0.62):
        b.add_cyl((sx, tank_y, tank_z), 0.258, 0.045, 16, "galvanized_metal", rot_deg=(0.0, 90.0, 0.0), cap_ends=False)

    # Secondary small cold-water float tank on top right (classic Turkish solar heater silhouette!)
    b.add_cyl((0.55, tank_y - 0.04, tank_z + 0.35), 0.11, 0.36, 10, "galvanized_metal", rot_deg=(0.0, 90.0, 0.0), cap_ends=True)
    b.add_cyl((0.55, tank_y - 0.04, tank_z + 0.23), 0.022, 0.16, 6, "copper", cap_ends=False)

    # Copper collector-to-tank circulation pipes
    for sx in (-0.54, 0.54):
        b.add_cyl((sx, -0.52, 1.50), 0.020, 0.28, 6, "copper", rot_deg=(20.0, 0.0, 0.0), cap_ends=False)

    # Aluminum A-frame stand legs (3 frames at x = -0.88, 0.0, +0.88)
    for fx in (-0.88, 0.0, 0.88):
        # Ground base rail along Y (from y=-0.76 to y=+0.86, z=0.025)
        b.add_box((fx, 0.05, 0.025), (0.045, 1.64, 0.05), "aluminum")
        # Rear tall vertical post supporting tank cradle (y=-0.62, z=0.05..1.52)
        b.add_box((fx, -0.62, 0.78), (0.045, 0.045, 1.50), "aluminum")
        # Front low support riser under panel lower edge
        b.add_box((fx, 0.82, 0.10), (0.045, 0.045, 0.16), "aluminum")
        # Diagonal rear brace
        b.add_box((fx, -0.24, 0.44), (0.036, 0.036, 1.12), "galvanized_metal", rot_deg=(-42.0, 0.0, 0.0))

    # Horizontal crossbars tying the 3 frames together + tank cradle rail
    b.add_box((0.0, -0.62, 1.48), (1.84, 0.055, 0.055), "galvanized_metal")
    b.add_box((0.0, -0.62, 0.75), (1.84, 0.04, 0.04), "galvanized_metal")
    b.add_box((0.0, 0.82, 0.16), (1.96, 0.045, 0.045), "aluminum")

    # 4 concrete/rubber corner anchor feet on roof surface (Z=0..0.04)
    for fx in (-0.88, 0.88):
        for fy in (-0.64, 0.82):
            b.add_box((fx, fy, 0.02), (0.14, 0.14, 0.04), "concrete_grey")

    return b.finalize(mat)


def build_fk_dish(mat):
    """c. FK_Dish: Ø0.6m parabolic dish, LNB arm & head, wall bracket. <= 260 tris."""
    b = KitMeshBuilder("FK_Dish")
    # Wall at Y=0, extends into +Y.
    # Wall mounting plate (touches Y=0)
    b.add_box((0.0, 0.012, 0.0), (0.14, 0.024, 0.16), "galvanized_metal", skip_neg_y=True)
    # J-shaped wall stand-off pipe from wall to dish rear clamp
    b.add_tube_path(
        [
            (0.0, 0.02, 0.0),
            (0.0, 0.24, 0.0),
            (0.0, 0.26, 0.18),
        ],
        radius=0.020,
        segs=8,
        tile_key="galvanized_metal",
        cap_ends=False,
    )
    # Rear clamp bracket on pole
    b.add_box((0.0, 0.275, 0.16), (0.08, 0.06, 0.09), "rusty_metal")

    # Parabolic dish Ø0.6m (r=0.30, depth=0.08), elevated +22 deg toward sky & +Y
    dish_center = (0.0, 0.31, 0.20)
    b.add_parabolic_dish(
        dish_center,
        radius=0.30,
        depth=0.085,
        segs=12,
        tile_front="dirty_white_plastic",
        tile_back="galvanized_metal",
        rot_deg=(22.0, 0.0, 0.0),
    )

    # LNB feed arm extending out from bottom of dish toward focal point
    b.add_box((0.0, 0.45, 0.06), (0.022, 0.32, 0.024), "galvanized_metal", rot_deg=(12.0, 0.0, 0.0))
    b.add_box((0.0, 0.59, 0.14), (0.022, 0.022, 0.16), "galvanized_metal", rot_deg=(-18.0, 0.0, 0.0))
    # LNB receiver head (8-seg cylinder pointed back at dish center)
    b.add_cyl((0.0, 0.57, 0.22), 0.028, 0.085, 8, "dark_rubber_black", rot_deg=(68.0, 0.0, 0.0), cap_ends=True)

    return b.finalize(mat)


def build_fk_tv_antenna(mat):
    """d. FK_TvAntenna: 2.2m roof mast + 2 yagi booms with elements. <= 160 tris."""
    b = KitMeshBuilder("FK_TvAntenna")
    # Roof piece: base at Z=0, extends UP (+Z) to 2.2m.
    # Base flange plate
    b.add_box((0.0, 0.0, 0.012), (0.18, 0.18, 0.024), "rusty_metal")
    # 2.2m galvanized steel mast (6-sided cylinder)
    b.add_cyl((0.0, 0.0, 1.10), 0.018, 2.20, 6, "galvanized_metal", cap_ends=True)

    # Yagi boom #1 (UHF/VHF lower boom at z=1.62, oriented along Y)
    b.add_box((0.0, 0.05, 1.62), (0.022, 1.15, 0.022), "aluminum")
    # 3 transverse rods on boom #1 (reflector, dipole, director)
    b.add_box((0.0, -0.45, 1.62), (0.86, 0.014, 0.014), "aluminum")
    b.add_box((0.0, 0.02, 1.62), (0.72, 0.014, 0.014), "aluminum")
    b.add_box((0.0, 0.48, 1.62), (0.52, 0.014, 0.014), "aluminum")

    # Yagi boom #2 (upper boom at z=2.04, slightly angled 28 deg in yaw for organic silhouette)
    yaw = 28.0
    cy, sy = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    b.add_box((0.0, 0.0, 2.04), (0.020, 0.92, 0.020), "aluminum", rot_deg=(0.0, 0.0, yaw))
    for off_y, span_x in ((-0.36, 0.68), (0.04, 0.56), (0.38, 0.40)):
        px = -off_y * sy
        py = off_y * cy
        b.add_box((px, py, 2.04), (span_x, 0.013, 0.013), "aluminum", rot_deg=(0.0, 0.0, yaw))

    # Small black junction box on mast
    b.add_box((0.0, -0.025, 1.62), (0.05, 0.04, 0.06), "dark_rubber_black")

    return b.finalize(mat)


def build_fk_boiler_flue(mat):
    """e. FK_BoilerFlue: horizontal Ø0.1m flue protruding 0.35m from wall + terminal cap. <= 120 tris."""
    b = KitMeshBuilder("FK_BoilerFlue")
    # Wall at Y=0, protrudes into +Y to y=0.35m (+ cap tip).
    # Rubber wall seal gasket collar (Ø0.145m, 8-sided -> 28 tris)
    b.add_cyl((0.0, 0.012, 0.0), 0.072, 0.024, 8, "dark_rubber_black", rot_deg=(90.0, 0.0, 0.0), cap_ends=True)
    # Main white enameled coaxial flue pipe: Ø0.10m (r=0.05), length 0.35m (10-sided -> 36 tris)
    b.add_cyl((0.0, 0.175, 0.0), 0.050, 0.35, 10, "white_painted_sheet", rot_deg=(90.0, 0.0, 0.0), cap_ends=True)
    # Terminal exhaust sleeve (8-sided open -> 16 tris) + outer cap disc (8-sided -> 28 tris)
    b.add_cyl((0.0, 0.365, 0.0), 0.036, 0.055, 8, "dark_rubber_black", rot_deg=(90.0, 0.0, 0.0), cap_ends=False)
    b.add_cyl((0.0, 0.398, 0.0), 0.048, 0.014, 8, "dirty_white_plastic", rot_deg=(90.0, 0.0, 0.0), cap_ends=True)
    return b.finalize(mat)


def build_fk_downpipe(mat):
    """f. FK_Downpipe: 3.0m vertical Ø0.09m drainpipe + 2 wall clamps (stackable, pivot at bottom). <= 70 tris."""
    b = KitMeshBuilder("FK_Downpipe")
    # Wall at Y=0, pipe runs vertically Z=0..3.0m, centered at y=+0.062m (Ø0.09 -> r=0.045).
    # 8-sided open cylinder -> 16 tris (clean vertical stacking!)
    b.add_cyl((0.0, 0.062, 1.50), 0.045, 3.00, 8, "pvc_grey_pipe", cap_ends=False)
    # 2 wall clamps at z=0.75m and z=2.25m:
    # Each clamp = 6-sided open collar ring (12 tris) + wall stem box without back face (10 tris) = 22 tris x 2 = 44 tris
    # Total = 16 + 44 = 60 tris <= 70!
    for cz in (0.75, 2.25):
        b.add_cyl((0.0, 0.062, cz), 0.053, 0.040, 6, "galvanized_metal", cap_ends=False)
        b.add_box((0.0, 0.025, cz), (0.032, 0.050, 0.034), "rusty_metal", skip_neg_y=True)
    return b.finalize(mat)


def build_fk_laundry_line(mat):
    """g. FK_LaundryLine: 1.2m under-window rack, 2 iron arms + 3 lines + 4 hanging double-sided cloths. <= 220 tris."""
    b = KitMeshBuilder("FK_LaundryLine")
    # Wall at Y=0, extends into +Y. Centered horizontally at X=0, Z=0.
    # 2 iron cantilever wall arms at x = -0.60, +0.60
    for sx in (-0.60, 0.60):
        # Wall base plate
        b.add_box((sx, 0.012, -0.06), (0.045, 0.024, 0.24), "rusty_metal", skip_neg_y=True)
        # Main horizontal arm protruding 0.46m from wall
        b.add_box((sx, 0.23, 0.04), (0.024, 0.46, 0.026), "galvanized_metal")
        # Diagonal lower brace
        b.add_box((sx, 0.14, -0.06), (0.020, 0.30, 0.020), "galvanized_metal", rot_deg=(34.0, 0.0, 0.0))

    # 3 clotheslines spanning x=-0.60..+0.60 (3-sided thin prisms = 6 tris each -> 18 tris)
    line_ys = (0.16, 0.29, 0.42)
    for ly in line_ys:
        b.add_cyl((0.0, ly, 0.052), 0.005, 1.20, 3, "dirty_white_plastic", rot_deg=(0.0, 90.0, 0.0), cap_ends=False)

    # 4 hanging laundry pieces (double-sided quads with slight natural breeze drape & varied heights)
    # Format: (x_center, line_y, width, height, drape_dy, tile_key)
    cloths = [
        (-0.38, 0.42, 0.28, 0.46, 0.035, "blue_laundry"),
        (-0.08, 0.29, 0.24, 0.38, -0.025, "white_laundry"),
        ( 0.19, 0.42, 0.26, 0.44, 0.040, "red_laundry"),
        ( 0.42, 0.16, 0.22, 0.34, 0.020, "blue_laundry"),
    ]
    for cx, ly, w, h, drape, tile in cloths:
        hw = w * 0.5
        z_top = 0.050
        z_mid = z_top - h * 0.52
        z_bot = z_top - h
        # Upper segment (flat vertical)
        b.add_double_sided_quad(
            (cx - hw, ly, z_top),
            (cx + hw, ly, z_top),
            (cx + hw, ly + drape * 0.4, z_mid),
            (cx - hw, ly + drape * 0.4, z_mid),
            tile,
        )
        # Lower segment (slight breeze billow)
        b.add_double_sided_quad(
            (cx - hw, ly + drape * 0.4, z_mid),
            (cx + hw, ly + drape * 0.4, z_mid),
            (cx + hw * 0.96, ly + drape, z_bot),
            (cx - hw * 0.96, ly + drape, z_bot),
            tile,
        )
        # Wooden clothespin at top center
        b.add_box((cx, ly, z_top + 0.015), (0.018, 0.022, 0.042), "dark_brown_wood")

    return b.finalize(mat)


def build_fk_window_grille(mat):
    """h. FK_WindowGrille: ground-floor security grille 1.1x1.3m, 6 vertical bars. <= 200 tris."""
    b = KitMeshBuilder("FK_WindowGrille")
    # Wall at Y=0, protrudes into +Y by ~0.09m. Centered at (0, 0, 0).
    w = 1.10
    h = 1.30
    y_plane = 0.075
    bar = 0.024

    # Outer frame: left, right, top, bottom + middle horizontal security rail (5 boxes = 60 tris)
    b.add_box((-w * 0.5 + bar * 0.5, y_plane, 0.0), (bar, bar, h), "dark_rubber_black")
    b.add_box((+w * 0.5 - bar * 0.5, y_plane, 0.0), (bar, bar, h), "dark_rubber_black")
    b.add_box((0.0, y_plane, +h * 0.5 - bar * 0.5), (w, bar, bar), "dark_rubber_black")
    b.add_box((0.0, y_plane, -h * 0.5 + bar * 0.5), (w, bar, bar), "dark_rubber_black")
    b.add_box((0.0, y_plane, 0.0), (w - bar, bar * 0.85, bar * 0.85), "dark_rubber_black")

    # 6 evenly spaced vertical bars inside frame (6 boxes = 72 tris)
    inner_w = w - bar * 2.0
    for i in range(6):
        bx = -inner_w * 0.5 + inner_w * (i + 1) / 7.0
        b.add_box((bx, y_plane, 0.0), (0.018, 0.018, h - bar * 1.6), "dark_rubber_black")

    # 4 corner wall-anchoring mounting legs reaching back to wall Y=0 (4 boxes = 48 tris)
    for sx in (-w * 0.5 + bar * 0.5, +w * 0.5 - bar * 0.5):
        for sz in (-h * 0.5 + 0.14, +h * 0.5 - 0.14):
            b.add_box((sx, y_plane * 0.5, sz), (0.024, y_plane, 0.024), "rusty_metal", skip_neg_y=True)

    return b.finalize(mat)


def build_fk_water_tank(mat):
    """i. FK_WaterTank: rooftop cylindrical tank Ø0.9x1.2m, 12 segments, white plastic. <= 200 tris."""
    b = KitMeshBuilder("FK_WaterTank")
    # Roof piece: base at Z=0, extends UP (+Z) to ~1.20m.
    # Main cylindrical body: Ø0.90m (r=0.45), height 1.00m (z=0.0..1.00), 12 segs
    b.add_cyl((0.0, 0.0, 0.50), 0.45, 1.00, 12, "dirty_white_plastic", cap_ends=True)
    # Tapered top shoulder: r=0.45 -> 0.30, height 0.12m (z=1.00..1.12), 12 segs
    b.add_cyl((0.0, 0.0, 1.06), 0.45, 0.12, 12, "dirty_white_plastic", cap_ends=True, radius2=0.30)
    # Top inspection screw lid: Ø0.34m (r=0.17), height 0.08m (z=1.12..1.20), 10 segs
    b.add_cyl((0.0, 0.0, 1.16), 0.17, 0.08, 10, "cream_plastic", cap_ends=True)
    # 2 molded horizontal stiffening ribs around body (12-seg open bands -> 24 tris each)
    b.add_cyl((0.0, 0.0, 0.34), 0.466, 0.055, 12, "cream_plastic", cap_ends=False)
    b.add_cyl((0.0, 0.0, 0.70), 0.466, 0.055, 12, "cream_plastic", cap_ends=False)
    # Lower side PVC outlet pipe stub (6-seg)
    b.add_cyl((0.0, 0.49, 0.12), 0.028, 0.12, 6, "pvc_grey_pipe", rot_deg=(90.0, 0.0, 0.0), cap_ends=True)
    return b.finalize(mat)


# ---------------------------------------------------------------------------
# 5. EXPORT & STUDIO PREVIEW RENDER
# ---------------------------------------------------------------------------
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def count_tris(obj):
    return sum(max(0, len(p.vertices) - 2) for p in obj.data.polygons)


def export_part_fbx(obj, filename):
    """Export single kit part using exact generate_hamidiye_8_avenues.py FBX axis/scale settings."""
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    out_path = os.path.join(OUT_DIR, filename)
    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="Z",
        axis_up="Y",
        bake_space_transform=True,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        path_mode="AUTO",
    )
    return out_path


def pick_render_engine(scene):
    """Blender 5 safe engine picker (checks available enum items at runtime)."""
    try:
        enum_ids = [it.identifier for it in scene.render.bl_rna.properties["engine"].enum_items]
    except Exception:
        enum_ids = ["BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"]

    for preferred in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"):
        if preferred in enum_ids:
            scene.render.engine = preferred
            return preferred
    return scene.render.engine


def render_studio_preview(objs):
    """Render a 3/4 studio lineup of all 9 kit pieces to scripts/blender/facade_kit_preview.png."""
    scene = bpy.context.scene
    engine = pick_render_engine(scene)
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 720
    scene.render.filepath = PREVIEW_IMG
    scene.render.image_settings.file_format = "PNG"

    if engine == "CYCLES":
        try:
            scene.cycles.samples = 24
        except Exception:
            pass

    # Clean light sky studio background
    world = bpy.data.worlds.new("KitPreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg is not None:
        bg.inputs[0].default_value = (0.72, 0.78, 0.86, 1.0)
        bg.inputs[1].default_value = 0.85

    # Ground plinth & light grey backdrop wall behind wall-mounted items for visual clarity
    bpy.ops.mesh.primitive_plane_add(size=24.0, location=(0.0, 0.0, -0.005))
    ground = bpy.context.active_object
    ground.name = "_PreviewGround"
    gmat = bpy.data.materials.new("_PreviewGroundMat")
    gmat.use_nodes = True
    gbsdf = gmat.node_tree.nodes.get("Principled BSDF")
    if gbsdf and "Base Color" in gbsdf.inputs:
        gbsdf.inputs["Base Color"].default_value = (0.38, 0.40, 0.43, 1.0)
        if "Roughness" in gbsdf.inputs:
            gbsdf.inputs["Roughness"].default_value = 0.88
    ground.data.materials.append(gmat)

    # Key sun + soft fill
    bpy.ops.object.light_add(type="SUN", location=(6.0, 8.0, 10.0), rotation=(math.radians(48), math.radians(-12), math.radians(-145)))
    bpy.context.active_object.data.energy = 3.2
    bpy.ops.object.light_add(type="AREA", location=(-6.0, 6.0, 4.5), rotation=(math.radians(65), 0.0, math.radians(-145)))
    fill = bpy.context.active_object.data
    fill.energy = 140.0
    if hasattr(fill, "size"):
        fill.size = 4.0

    # Camera from +Y / +X 3/4 angle looking toward the full 9-piece lineup (so +Y front faces face camera!)
    cam_loc = Vector((3.2, 11.8, 4.3))
    target = Vector((0.35, 0.0, 1.25))
    bpy.ops.object.camera_add(location=cam_loc)
    cam = bpy.context.active_object
    direction = target - cam_loc
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 35.0
    scene.camera = cam

    bpy.ops.render.render(write_still=True)
    print(f"Preview rendered ({engine}): {PREVIEW_IMG}")


def main():
    albedo_path, ms_path = generate_palette_atlases()

    builders = [
        ("FK_SplitAC", build_fk_split_ac, True),
        ("FK_SolarHeater", build_fk_solar_heater, False),
        ("FK_Dish", build_fk_dish, True),
        ("FK_TvAntenna", build_fk_tv_antenna, False),
        ("FK_BoilerFlue", build_fk_boiler_flue, True),
        ("FK_Downpipe", build_fk_downpipe, True),
        ("FK_LaundryLine", build_fk_laundry_line, True),
        ("FK_WindowGrille", build_fk_window_grille, True),
        ("FK_WaterTank", build_fk_water_tank, False),
    ]

    tri_report = []
    budget_errors = []

    # Step 1: Build and export each part cleanly at origin (0, 0, 0)
    for name, fn, _is_wall in builders:
        clear_scene()
        mat = get_or_create_kit_material(albedo_path, ms_path)
        obj = fn(mat)
        tris = count_tris(obj)
        budget = TRI_BUDGETS[name]
        tri_report.append((name, tris, budget))
        if tris > budget:
            budget_errors.append(f"{name}: {tris} tris EXCEEDS budget {budget}!")
        export_part_fbx(obj, f"{name}.fbx")

    print("\n=== Facade Detail Kit Triangle Report ===")
    for name, tris, budget in tri_report:
        status = "OK" if tris <= budget else "OVER BUDGET!"
        print(f"  {name:16s}: {tris:4d} / {budget:4d} tris  [{status}]")

    if budget_errors:
        raise RuntimeError("Triangle budget exceeded:\n  " + "\n  ".join(budget_errors))

    # Step 2: Assemble all 9 parts into a clean studio lineup, save .blend & render 3/4 preview
    clear_scene()
    mat = get_or_create_kit_material(albedo_path, ms_path)
    # Lineup positions (x, y, z) so wall parts float at eye height & roof parts sit on z=0
    lineup_positions = {
        "FK_SolarHeater":  (-4.3, -0.3, 0.0),
        "FK_WaterTank":    (-2.3,  0.0, 0.0),
        "FK_TvAntenna":    (-1.1,  0.0, 0.0),
        "FK_Downpipe":     (-0.1,  0.0, 0.0),
        "FK_SplitAC":      ( 0.9,  0.0, 1.15),
        "FK_Dish":         ( 2.0,  0.0, 1.20),
        "FK_BoilerFlue":   ( 2.8,  0.0, 1.20),
        "FK_LaundryLine":  ( 3.9,  0.0, 1.25),
        "FK_WindowGrille": ( 5.3,  0.0, 1.10),
    }

    lineup_objs = []
    for name, fn, _is_wall in builders:
        obj = fn(mat)
        obj.location = lineup_positions[name]
        lineup_objs.append(obj)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"Saved source blend: {BLEND_PATH}")

    render_studio_preview(lineup_objs)
    print("DONE: All 9 FBX + 2 PNG + .blend + preview generated successfully.")


if __name__ == "__main__":
    main()
