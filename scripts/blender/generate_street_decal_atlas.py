#!/usr/bin/env python3
"""
Blender 5.3 headless script: Generates the GRIDROAM Street Surface Decal Atlas
(4x4 = 16 procedural tiles, 2048x2048 RGBA Albedo + 2048x2048 OpenGL +Y Normal).

Tile layout (row 0 = top of PNG / Unity UV v in [0.75, 1.0]; col 0 = left / u in [0, 0.25]):
  Row 0: [ 1] Crack_A         [ 2] Crack_B         [ 3] Crack_C        [ 4] Patch_A
  Row 1: [ 5] Patch_B         [ 6] Patch_C         [ 7] ManholeCover   [ 8] StormGrate
  Row 2: [ 9] OilStain_A      [10] OilStain_B      [11] TireSkid       [12] CurbDirtStrip
  Row 3: [13] DryLeaves       [14] PuddleStain     [15] PaintWear_A    [16] PaintWear_B

Every 512x512 tile reserves >= 16 px transparent border on all 4 edges to prevent atlas bleed.

Outputs:
  - Assets/GRIDROAM/Resources/OurWorldStreetDecals/SD_Atlas_Albedo.png  (2048x2048 RGBA sRGB)
  - Assets/GRIDROAM/Resources/OurWorldStreetDecals/SD_Atlas_Normal.png  (2048x2048 RGB OpenGL +Y linear)
  - scripts/blender/blend_sources/street_decal_atlas.blend              (procedural source scene)
  - scripts/blender/street_decals_preview.png                           (lit asphalt + normal preview)

Run:
  /Applications/Blender.app/Contents/MacOS/Blender -b -P scripts/blender/generate_street_decal_atlas.py
"""

import math
import os
import random

import bpy
import bmesh
import numpy as np
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "GRIDROAM", "Resources", "OurWorldStreetDecals")
BLEND_DIR = os.path.join(SCRIPT_DIR, "blend_sources")
BLEND_PATH = os.path.join(BLEND_DIR, "street_decal_atlas.blend")
ALBEDO_PATH = os.path.join(OUT_DIR, "SD_Atlas_Albedo.png")
NORMAL_PATH = os.path.join(OUT_DIR, "SD_Atlas_Normal.png")
PREVIEW_PATH = os.path.join(SCRIPT_DIR, "street_decals_preview.png")

ATLAS_RES = 2048
TILE_RES = 512
MARGIN_PX = 16
# Safe active half-extent inside a 1.0x1.0 unit tile: 18 px margin (> 16 px even after Cycles AA filter)
SAFE_HALF = 0.5 - (18.0 / float(TILE_RES))  # ~0.46484
SAMPLES = 16

os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(BLEND_DIR, exist_ok=True)


# ---------------------------------------------------------------------------
# DEFENSIVE BLENDER 5.x HELPERS
# ---------------------------------------------------------------------------
def safe_set_attr(obj, attr_name, value):
    if hasattr(obj, attr_name):
        try:
            setattr(obj, attr_name, value)
            return True
        except Exception as exc:
            print(f"[warn] Could not set {obj}.{attr_name} = {value}: {exc}")
    return False


def safe_set_enum(obj, prop_name, candidates):
    """Try each candidate directly (handles dynamic OCIO enums like view_transform in Blender 5.x)."""
    if not hasattr(obj, prop_name):
        return None
    for c in candidates:
        try:
            setattr(obj, prop_name, c)
            if getattr(obj, prop_name, None) == c:
                return c
        except Exception:
            continue
    return getattr(obj, prop_name, None)


def get_typed_socket(sockets, name, sock_type=None):
    for s in sockets:
        if s.name == name and (sock_type is None or s.type == sock_type):
            return s
    for s in sockets:
        if s.name == name:
            return s
    raise KeyError(f"Socket '{name}' (type={sock_type}) not found in {[s.name for s in sockets]}")


def srgb_ch_to_lin(c):
    c = max(0.0, min(1.0, float(c)))
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def srgb_to_lin(r, g, b, a=1.0):
    return (srgb_ch_to_lin(r), srgb_ch_to_lin(g), srgb_ch_to_lin(b), float(a))


def ensure_mat_nodes(mat):
    if mat.node_tree is None:
        mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    return nt


def tile_center(idx):
    """Return world (cx, cy) center for 0-based tile idx (0..15) in the 4x4 grid [-2..2]x[-2..2]."""
    col = idx % 4
    row = idx // 4  # 0 = top (+Y), 3 = bottom (-Y)
    cx = -1.5 + col * 1.0
    cy = 1.5 - row * 1.0
    return cx, cy


def make_mix_rgba(nodes, blend_type="MIX", factor=0.5, clamp_factor=True, clamp_result=True):
    m = nodes.new("ShaderNodeMix")
    m.data_type = "RGBA"
    m.blend_type = blend_type
    m.clamp_factor = clamp_factor
    m.clamp_result = clamp_result
    fac = get_typed_socket(m.inputs, "Factor", "VALUE")
    fac.default_value = factor
    a = get_typed_socket(m.inputs, "A", "RGBA")
    b = get_typed_socket(m.inputs, "B", "RGBA")
    out = get_typed_socket(m.outputs, "Result", "RGBA")
    return m, fac, a, b, out


def make_mix_vec(nodes, factor=0.5, clamp_factor=True):
    m = nodes.new("ShaderNodeMix")
    m.data_type = "VECTOR"
    m.clamp_factor = clamp_factor
    fac = get_typed_socket(m.inputs, "Factor", "VALUE")
    fac.default_value = factor
    a = get_typed_socket(m.inputs, "A", "VECTOR")
    b = get_typed_socket(m.inputs, "B", "VECTOR")
    out = get_typed_socket(m.outputs, "Result", "VECTOR")
    return m, fac, a, b, out


def make_math(nodes, op, v0=None, v1=None, clamp=False):
    n = nodes.new("ShaderNodeMath")
    n.operation = op
    n.use_clamp = clamp
    if v0 is not None:
        n.inputs[0].default_value = v0
    if v1 is not None and len(n.inputs) > 1:
        n.inputs[1].default_value = v1
    return n


def make_vec_math(nodes, op, v0=None, v1=None):
    n = nodes.new("ShaderNodeVectorMath")
    n.operation = op
    if v0 is not None:
        n.inputs[0].default_value = v0
    if v1 is not None and len(n.inputs) > 1:
        n.inputs[1].default_value = v1
    return n


def make_map_range(nodes, fmin, fmax, tmin=0.0, tmax=1.0, interp="SMOOTHSTEP", clamp=True):
    n = nodes.new("ShaderNodeMapRange")
    n.clamp = clamp
    safe_set_enum(n, "interpolation_type", [interp, "LINEAR"])
    n.inputs["From Min"].default_value = fmin
    n.inputs["From Max"].default_value = fmax
    n.inputs["To Min"].default_value = tmin
    n.inputs["To Max"].default_value = tmax
    return n


def make_noise(nodes, scale=12.0, detail=6.0, roughness=0.65, distortion=0.0):
    n = nodes.new("ShaderNodeTexNoise")
    if "Scale" in n.inputs:
        n.inputs["Scale"].default_value = scale
    if "Detail" in n.inputs:
        n.inputs["Detail"].default_value = detail
    if "Roughness" in n.inputs:
        n.inputs["Roughness"].default_value = roughness
    if "Distortion" in n.inputs:
        n.inputs["Distortion"].default_value = distortion
    return n


def make_voronoi(nodes, scale=18.0, feature="F1"):
    n = nodes.new("ShaderNodeTexVoronoi")
    safe_set_enum(n, "feature", [feature, "F1"])
    if "Scale" in n.inputs:
        n.inputs["Scale"].default_value = scale
    return n


def add_tile_margin_mask(nodes, links, uv_socket, margin_uv=0.045, feather=0.015):
    """Return a scalar socket that is strictly 0 within the outer margin_uv of [0,1]^2 and 1 inside."""
    sep = nodes.new("ShaderNodeSeparateXYZ")
    links.new(uv_socket, sep.inputs["Vector"])

    # Distance from nearest edge in U and V: min(u, 1-u)
    inv_u = make_math(nodes, "SUBTRACT", 1.0)
    links.new(sep.outputs["X"], inv_u.inputs[1])
    min_u = make_math(nodes, "MINIMUM")
    links.new(sep.outputs["X"], min_u.inputs[0])
    links.new(inv_u.outputs[0], min_u.inputs[1])

    inv_v = make_math(nodes, "SUBTRACT", 1.0)
    links.new(sep.outputs["Y"], inv_v.inputs[1])
    min_v = make_math(nodes, "MINIMUM")
    links.new(sep.outputs["Y"], min_v.inputs[0])
    links.new(inv_v.outputs[0], min_v.inputs[1])

    edge_d = make_math(nodes, "MINIMUM")
    links.new(min_u.outputs[0], edge_d.inputs[0])
    links.new(min_v.outputs[0], edge_d.inputs[1])

    mr = make_map_range(nodes, margin_uv, margin_uv + feather, 0.0, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(edge_d.outputs[0], mr.inputs["Value"])
    return mr.outputs["Result"]


def wire_dual_output(mat, albedo_col_sock, alpha_sock, height_sock=None,
                     bump_strength=0.6, bump_distance=0.02,
                     use_geo_normal=True, normal_blend_by_alpha=True):
    """
    Build standardized dual-mode material output:
      - Mode "ALBEDO": MixShader(alpha, TransparentBSDF, Emission(albedo_col))
      - Mode "NORMAL": Emission(normalize(lerp((0,0,1), N_bumped, mask)) * 0.5 + 0.5)
    Stores references on mat custom properties / named nodes so switch_render_mode() swaps cleanly.
    """
    nt = mat.node_tree
    nodes = nt.nodes
    links = nt.links

    out_node = nodes.new("ShaderNodeOutputMaterial")
    out_node.name = "ATLAS_OUTPUT"

    # --- ALBEDO SHADER ---
    emit_albedo = nodes.new("ShaderNodeEmission")
    emit_albedo.name = "ALBEDO_EMIT"
    emit_albedo.inputs["Strength"].default_value = 1.0
    if albedo_col_sock is not None:
        links.new(albedo_col_sock, emit_albedo.inputs["Color"])

    if alpha_sock is not None:
        transp = nodes.new("ShaderNodeBsdfTransparent")
        mix_sh = nodes.new("ShaderNodeMixShader")
        mix_sh.name = "ALBEDO_SHADER"
        links.new(alpha_sock, mix_sh.inputs["Fac"])
        links.new(transp.outputs["BSDF"], mix_sh.inputs[1])
        links.new(emit_albedo.outputs["Emission"], mix_sh.inputs[2])
        albedo_final_out = mix_sh.outputs["Shader"]
    else:
        emit_albedo.name = "ALBEDO_SHADER"
        albedo_final_out = emit_albedo.outputs["Emission"]

    # --- NORMAL SHADER (OpenGL +Y tangent space on XY plane) ---
    geo = nodes.new("ShaderNodeNewGeometry")
    base_normal_sock = geo.outputs["Normal"] if use_geo_normal else None

    if height_sock is not None and bump_strength > 0.0:
        bump = nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = bump_strength
        bump.inputs["Distance"].default_value = bump_distance
        links.new(height_sock, bump.inputs["Height"])
        if base_normal_sock is not None:
            links.new(base_normal_sock, bump.inputs["Normal"])
        surf_normal = bump.outputs["Normal"]
    else:
        if base_normal_sock is not None:
            surf_normal = base_normal_sock
        else:
            comb = nodes.new("ShaderNodeCombineXYZ")
            comb.inputs["X"].default_value = 0.0
            comb.inputs["Y"].default_value = 0.0
            comb.inputs["Z"].default_value = 1.0
            surf_normal = comb.outputs["Vector"]

    # Blend towards flat (0,0,1) where alpha is 0 so normal map has zero bleed
    if alpha_sock is not None and normal_blend_by_alpha:
        mask_norm = make_map_range(nodes, 0.02, 0.25, 0.0, 1.0, "SMOOTHSTEP", clamp=True)
        links.new(alpha_sock, mask_norm.inputs["Value"])
        flat_n = nodes.new("ShaderNodeCombineXYZ")
        flat_n.inputs["Z"].default_value = 1.0
        _, fac_n, a_n, b_n, blended_n = make_mix_vec(nodes, factor=1.0)
        links.new(mask_norm.outputs["Result"], fac_n)
        links.new(flat_n.outputs["Vector"], a_n)
        links.new(surf_normal, b_n)
        norm_vec = make_vec_math(nodes, "NORMALIZE")
        links.new(blended_n, norm_vec.inputs[0])
        final_n = norm_vec.outputs["Vector"]
    else:
        norm_vec = make_vec_math(nodes, "NORMALIZE")
        links.new(surf_normal, norm_vec.inputs[0])
        final_n = norm_vec.outputs["Vector"]

    # Encode N in [-1, 1] -> [0, 1]: N * 0.5 + 0.5
    scale_n = make_vec_math(nodes, "SCALE")
    scale_n.inputs["Scale"].default_value = 0.5
    links.new(final_n, scale_n.inputs[0])
    bias_n = make_vec_math(nodes, "ADD", v1=(0.5, 0.5, 0.5))
    links.new(scale_n.outputs["Vector"], bias_n.inputs[0])

    emit_normal = nodes.new("ShaderNodeEmission")
    emit_normal.name = "NORMAL_SHADER"
    emit_normal.inputs["Strength"].default_value = 1.0
    links.new(bias_n.outputs["Vector"], emit_normal.inputs["Color"])

    # Default connection: ALBEDO
    links.new(albedo_final_out, out_node.inputs["Surface"])


def switch_all_materials_mode(mode):
    """Switch every atlas material between 'ALBEDO' and 'NORMAL'."""
    target_name = "ALBEDO_SHADER" if mode == "ALBEDO" else "NORMAL_SHADER"
    for mat in bpy.data.materials:
        if not mat.node_tree:
            continue
        nodes = mat.node_tree.nodes
        links = mat.node_tree.links
        out_node = nodes.get("ATLAS_OUTPUT")
        src_node = nodes.get(target_name)
        if out_node and src_node:
            surf_in = out_node.inputs["Surface"]
            for lk in list(surf_in.links):
                links.remove(lk)
            links.new(src_node.outputs[0], surf_in)


# ---------------------------------------------------------------------------
# GEOMETRY HELPERS
# ---------------------------------------------------------------------------
def create_mesh_object(name, bm, location=(0.0, 0.0, 0.0), mat=None, collection=None):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = location
    if collection is None:
        bpy.context.scene.collection.objects.link(obj)
    else:
        collection.objects.link(obj)
    if mat is not None:
        if len(obj.data.materials) == 0:
            obj.data.materials.append(mat)
        else:
            obj.data.materials[0] = mat
    return obj


def create_tile_plane(idx, name, mat, z=0.0):
    cx, cy = tile_center(idx)
    bm = bmesh.new()
    h = SAFE_HALF
    v0 = bm.verts.new((-h, -h, 0.0))
    v1 = bm.verts.new((h, -h, 0.0))
    v2 = bm.verts.new((h, h, 0.0))
    v3 = bm.verts.new((-h, h, 0.0))
    f = bm.faces.new((v0, v1, v2, v3))
    uv_layer = bm.loops.layers.uv.new("UVMap")
    uvs = [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]
    for loop, uv in zip(f.loops, uvs):
        loop[uv_layer].uv = uv
    return create_mesh_object(name, bm, location=(cx, cy, z), mat=mat)


def add_beveled_cylinder(bm, radius, z0, z1, segs=48, bevel=0.004, center=(0.0, 0.0), wobble_rng=None, wobble_amp=0.0):
    """Add a closed cylinder with beveled top rim."""
    cx, cy = center
    r_top = max(0.001, radius - bevel)
    z_mid = max(z0, z1 - bevel)

    rings = []
    for z, r in ((z0, radius), (z_mid, radius), (z1, r_top)):
        ring = []
        for i in range(segs):
            a = (i / segs) * math.tau
            wob = 1.0
            if wobble_rng is not None and wobble_amp > 0.0:
                wob = 1.0 + wobble_amp * (
                    math.sin(a * 5.0 + 0.7) * 0.5 + math.cos(a * 11.0 + 1.9) * 0.35 + math.sin(a * 17.0) * 0.15
                )
            ring.append(bm.verts.new((cx + math.cos(a) * r * wob, cy + math.sin(a) * r * wob, z)))
        rings.append(ring)

    for r_i in range(len(rings) - 1):
        rA, rB = rings[r_i], rings[r_i + 1]
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((rA[i], rA[ni], rB[ni], rB[i]))

    # Top cap
    bm.faces.new(rings[-1])


def add_beveled_ring(bm, r_in, r_out, z0, z1, segs=48, bevel=0.004, center=(0.0, 0.0), wobble_amp=0.0):
    """Add a hollow ring (annulus) with beveled inner and outer top edges."""
    cx, cy = center
    b = min(bevel, (r_out - r_in) * 0.35, (z1 - z0) * 0.6)
    z_mid = z1 - b

    def make_loop(r, z, wob_scale):
        pts = []
        for i in range(segs):
            a = (i / segs) * math.tau
            w = 1.0 + wob_scale * (
                math.sin(a * 5.0 + 1.1) * 0.45 + math.cos(a * 13.0 + 2.3) * 0.35 + math.sin(a * 19.0) * 0.2
            )
            pts.append(bm.verts.new((cx + math.cos(a) * r * w, cy + math.sin(a) * r * w, z)))
        return pts

    o_bot = make_loop(r_out, z0, wobble_amp)
    o_mid = make_loop(r_out, z_mid, wobble_amp)
    o_top = make_loop(r_out - b, z1, wobble_amp * 0.8)
    i_top = make_loop(r_in + b, z1, wobble_amp * 0.2)
    i_mid = make_loop(r_in, z_mid, wobble_amp * 0.2)
    i_bot = make_loop(r_in, z0, wobble_amp * 0.2)

    pairs = [
        (o_bot, o_mid),
        (o_mid, o_top),
        (o_top, i_top),
        (i_top, i_mid),
        (i_mid, i_bot),
    ]
    for a_ring, b_ring in pairs:
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((a_ring[i], a_ring[ni], b_ring[ni], b_ring[i]))


def add_beveled_box(bm, cx, cy, sx, sy, z0, z1, bevel=0.004, rot_rad=0.0):
    """Add a rectangular prism with beveled top perimeter (crisp normal edges in top-down ortho)."""
    hx, hy = sx * 0.5, sy * 0.5
    b = min(bevel, hx * 0.45, hy * 0.45, (z1 - z0) * 0.7)
    z_mid = z1 - b
    ca, sa = math.cos(rot_rad), math.sin(rot_rad)

    def xform(x, y, z):
        return (cx + x * ca - y * sa, cy + x * sa + y * ca, z)

    def rect_loop(rx, ry, z):
        return [
            bm.verts.new(xform(-rx, -ry, z)),
            bm.verts.new(xform(rx, -ry, z)),
            bm.verts.new(xform(rx, ry, z)),
            bm.verts.new(xform(-rx, ry, z)),
        ]

    bot = rect_loop(hx, hy, z0)
    mid = rect_loop(hx, hy, z_mid)
    top = rect_loop(hx - b, hy - b, z1)

    for a, b_l in ((bot, mid), (mid, top)):
        for i in range(4):
            ni = (i + 1) % 4
            bm.faces.new((a[i], a[ni], b_l[ni], b_l[i]))
    bm.faces.new(top)


# ---------------------------------------------------------------------------
# TILES 1-3: ASPHALT CRACKS (3 BRANCHING VARIATIONS)
# ---------------------------------------------------------------------------
def build_crack_tile(idx, seed, style="meander"):
    """
    Build a procedural branching crack ribbon mesh with vertex-color core/edge gradient
    + Blender procedural Noise shader for chipped asphalt edges, grit noise & recessed bump.
    """
    cx, cy = tile_center(idx)
    rng = random.Random(seed)
    bm = bmesh.new()
    col_layer = bm.loops.layers.float_color.new("Col")
    uv_layer = bm.loops.layers.uv.new("UVMap")

    def clamp_pt(x, y):
        lim = SAFE_HALF - 0.045
        return (max(-lim, min(lim, x)), max(-lim, min(lim, y)))

    def generate_walk(start, angle, steps, step_len, turn_amp, base_width):
        pts = [start]
        widths = [base_width * 0.35]
        x, y = start
        ang = angle
        for s in range(1, steps + 1):
            t = s / float(steps)
            ang += rng.uniform(-turn_amp, turn_amp)
            nx = x + math.cos(ang) * step_len
            ny = y + math.sin(ang) * step_len
            nx, ny = clamp_pt(nx, ny)
            pts.append((nx, ny))
            # Taper at ends, thicker in middle
            env = math.sin(t * math.pi) ** 0.55
            w = base_width * (0.28 + 0.72 * env) * rng.uniform(0.82, 1.18)
            widths.append(w)
            x, y = nx, ny
        return pts, widths

    branches = []
    if style == "meander":
        # Long centered meandering thermal crack from left to right + 4 forks
        pts, ws = [], []
        y_cur = rng.uniform(-0.08, 0.06)
        for s in range(29):
            t = s / 28.0
            x_cur = -0.39 + t * 0.78
            y_cur = max(-0.28, min(0.28, y_cur + rng.uniform(-0.048, 0.048)))
            pts.append((x_cur, y_cur))
            env = math.sin(t * math.pi) ** 0.55
            ws.append(0.032 * (0.28 + 0.72 * env) * rng.uniform(0.82, 1.18))
        branches.append((pts, ws, 1.0))
        for frac, side in ((0.20, 1), (0.42, -1), (0.60, 1), (0.76, -1)):
            bi = max(2, min(len(pts) - 3, int(frac * len(pts))))
            p0, p1 = pts[bi], pts[bi + 1]
            base_ang = math.atan2(p1[1] - p0[1], p1[0] - p0[0]) + side * rng.uniform(0.65, 1.25)
            b_pts, b_w = generate_walk(p0, base_ang, rng.randint(9, 13), 0.026, 0.34, 0.023)
            branches.append((b_pts, b_w, 0.88))
            if len(b_pts) > 6:
                si = len(b_pts) // 2
                sp0, sp1 = b_pts[si], b_pts[si + 1]
                sang = math.atan2(sp1[1] - sp0[1], sp1[0] - sp0[0]) - side * rng.uniform(0.45, 0.90)
                s_pts, s_w = generate_walk(sp0, sang, 6, 0.020, 0.38, 0.016)
                branches.append((s_pts, s_w, 0.75))
    elif style == "alligator":
        # Radiating fatigue spiderweb cluster centered cleanly
        hub = (rng.uniform(-0.03, 0.03), rng.uniform(-0.03, 0.03))
        n_rays = 6
        ray_pts_list = []
        for k in range(n_rays):
            ang = (k / float(n_rays)) * math.tau + rng.uniform(-0.20, 0.20)
            pts, w = generate_walk(hub, ang, rng.randint(12, 15), 0.027, 0.28, 0.028)
            branches.append((pts, w, 1.0))
            ray_pts_list.append(pts)
        # Cross-connect adjacent rays for authentic alligator fatigue cells
        for k in range(n_rays):
            rA = ray_pts_list[k]
            rB = ray_pts_list[(k + 1) % n_rays]
            iA = rng.randint(4, min(9, len(rA) - 2))
            iB = rng.randint(4, min(9, len(rB) - 2))
            pA, pB = rA[iA], rB[iB]
            mid = ((pA[0] + pB[0]) * 0.5 + rng.uniform(-0.025, 0.025),
                   (pA[1] + pB[1]) * 0.5 + rng.uniform(-0.025, 0.025))
            c_pts = [pA,
                     ((pA[0] + mid[0]) * 0.5, (pA[1] + mid[1]) * 0.5),
                     mid,
                     ((mid[0] + pB[0]) * 0.5, (mid[1] + pB[1]) * 0.5),
                     pB]
            c_w = [0.016, 0.021, 0.023, 0.021, 0.016]
            branches.append((c_pts, c_w, 0.85))
    else:
        # Centered diagonal shear fracture from bottom-left to top-right + 3 jagged splits
        pts, ws = [], []
        off = 0.0
        for s in range(29):
            t = s / 28.0
            base_x = -0.35 + t * 0.70
            base_y = -0.34 + t * 0.68
            off = max(-0.10, min(0.10, off + rng.uniform(-0.032, 0.032)))
            pts.append(clamp_pt(base_x - off * 0.7, base_y + off * 0.7))
            env = math.sin(t * math.pi) ** 0.55
            ws.append(0.034 * (0.28 + 0.72 * env) * rng.uniform(0.84, 1.16))
        branches.append((pts, ws, 1.0))
        for frac, side in ((0.26, 1), (0.50, -1), (0.72, 1)):
            bi = max(2, min(len(pts) - 3, int(frac * len(pts))))
            p0, p1 = pts[bi], pts[bi + 1]
            ang = math.atan2(p1[1] - p0[1], p1[0] - p0[0]) + side * rng.uniform(0.55, 1.10)
            b_pts, b_w = generate_walk(p0, ang, rng.randint(8, 12), 0.025, 0.34, 0.024)
            branches.append((b_pts, b_w, 0.88))

    # Build 5-across quad ribbon per branch: outerL (0), shoulderL (0.5), core (1.0), shoulderR (0.5), outerR (0)
    z_layer = 0.001
    for b_idx, (pts, widths, strength) in enumerate(branches):
        if len(pts) < 2:
            continue
        rows = []
        n_pts = len(pts)
        for i, (px, py) in enumerate(pts):
            if i == 0:
                tx, ty = pts[1][0] - px, pts[1][1] - py
            elif i == n_pts - 1:
                tx, ty = px - pts[i - 1][0], py - pts[i - 1][1]
            else:
                tx, ty = pts[i + 1][0] - pts[i - 1][0], pts[i + 1][1] - pts[i - 1][1]
            tl = math.hypot(tx, ty) + 1e-6
            nx, ny = -ty / tl, tx / tl
            w = widths[i]
            end_fade = 1.0
            if i == 0 or i == n_pts - 1:
                end_fade = 0.0
            elif i == 1 or i == n_pts - 2:
                end_fade = 0.65

            offsets = (-1.9 * w, -0.55 * w, 0.0, 0.55 * w, 1.9 * w)
            core_vals = (0.0, 0.55 * strength * end_fade, 1.0 * strength * end_fade, 0.55 * strength * end_fade, 0.0)
            row_verts = []
            for off, cv in zip(offsets, core_vals):
                vx = max(-SAFE_HALF, min(SAFE_HALF, px + nx * off))
                vy = max(-SAFE_HALF, min(SAFE_HALF, py + ny * off))
                v = bm.verts.new((vx, vy, z_layer + b_idx * 0.0001))
                row_verts.append((v, cv, (vx + 0.5, vy + 0.5)))
            rows.append(row_verts)

        for i in range(len(rows) - 1):
            r0, r1 = rows[i], rows[i + 1]
            for j in range(4):
                v00, c00, uv00 = r0[j]
                v01, c01, uv01 = r0[j + 1]
                v11, c11, uv11 = r1[j + 1]
                v10, c10, uv10 = r1[j]
                try:
                    f = bm.faces.new((v00, v01, v11, v10))
                    cols = (c00, c01, c11, c10)
                    uvs = (uv00, uv01, uv11, uv10)
                    for lp, cval, uv in zip(f.loops, cols, uvs):
                        lp[col_layer] = (cval, cval, cval, 1.0)
                        lp[uv_layer].uv = uv
                except ValueError:
                    pass

    # Material: procedural asphalt crack with noise-eroded edges, dusty lip, recessed bump
    mat = bpy.data.materials.new(f"Mat_Tile{idx+1:02d}_Crack")
    nt = ensure_mat_nodes(mat)
    nodes, links = nt.nodes, nt.links

    attr = nodes.new("ShaderNodeAttribute")
    attr.attribute_name = "Col"
    tex_coord = nodes.new("ShaderNodeTexCoord")

    # Noise modulates crack silhouette & asphalt grit
    n_chip = make_noise(nodes, scale=32.0, detail=9.0, roughness=0.72, distortion=0.4)
    links.new(tex_coord.outputs["Object"], n_chip.inputs["Vector"])
    n_grit = make_noise(nodes, scale=95.0, detail=8.0, roughness=0.80)
    links.new(tex_coord.outputs["Object"], n_grit.inputs["Vector"])

    # Distort core intensity with chipping noise
    chip_off = make_map_range(nodes, 0.25, 0.75, -0.22, 0.18, "LINEAR", clamp=True)
    links.new(n_chip.outputs["Fac"], chip_off.inputs["Value"])
    eroded = make_math(nodes, "ADD", clamp=True)
    links.new(attr.outputs["Fac"], eroded.inputs[0])
    links.new(chip_off.outputs["Result"], eroded.inputs[1])

    # Soft feathered alpha (multiply by attr so outer vertices stay strictly 0!)
    soft_env = make_map_range(nodes, 0.0, 0.35, 0.0, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(attr.outputs["Fac"], soft_env.inputs["Value"])
    alpha_raw = make_map_range(nodes, 0.08, 0.72, 0.0, 0.94, "SMOOTHSTEP", clamp=True)
    links.new(eroded.outputs[0], alpha_raw.inputs["Value"])
    alpha_mul = make_math(nodes, "MULTIPLY", clamp=True)
    links.new(alpha_raw.outputs["Result"], alpha_mul.inputs[0])
    links.new(soft_env.outputs["Result"], alpha_mul.inputs[1])

    # Margin safety
    margin_m = add_tile_margin_mask(nodes, links, tex_coord.outputs["UV"], margin_uv=0.04, feather=0.015)
    alpha_final = make_math(nodes, "MULTIPLY", clamp=True)
    links.new(alpha_mul.outputs[0], alpha_final.inputs[0])
    links.new(margin_m, alpha_final.inputs[1])

    # Albedo: subtle weathered dark asphalt shoulder -> deep black crevice (no bright halo!)
    ramp = nodes.new("ShaderNodeValToRGB")
    cr = ramp.color_ramp
    cr.elements[0].position = 0.12
    cr.elements[0].color = srgb_to_lin(0.145, 0.142, 0.138, 1.0)  # subtle weathered rim
    e_mid = cr.elements.new(0.48)
    e_mid.color = srgb_to_lin(0.08, 0.08, 0.085, 1.0)
    cr.elements[1].position = 0.78
    cr.elements[1].color = srgb_to_lin(0.022, 0.022, 0.026, 1.0)  # deep black crevice
    links.new(eroded.outputs[0], ramp.inputs["Fac"])

    _, grit_fac, grit_a, grit_b, col_out = make_mix_rgba(nodes, "MULTIPLY", factor=0.35)
    links.new(ramp.outputs["Color"], grit_a)
    grit_remap = make_map_range(nodes, 0.2, 0.8, 0.65, 1.30, "LINEAR", clamp=True)
    links.new(n_grit.outputs["Fac"], grit_remap.inputs["Value"])
    links.new(grit_remap.outputs["Result"], grit_b)

    # Height: recessed crack crevice (negative depth) + micro asphalt grit
    crevice_depth = make_map_range(nodes, 0.20, 0.85, 0.65, 0.0, "SMOOTHSTEP", clamp=True)
    links.new(eroded.outputs[0], crevice_depth.inputs["Value"])
    grit_h = make_math(nodes, "MULTIPLY", v1=0.14)
    links.new(n_grit.outputs["Fac"], grit_h.inputs[0])
    height_out = make_math(nodes, "ADD")
    links.new(crevice_depth.outputs["Result"], height_out.inputs[0])
    links.new(grit_h.outputs[0], height_out.inputs[1])

    wire_dual_output(mat, col_out, alpha_final.outputs[0], height_out.outputs[0],
                     bump_strength=0.52, bump_distance=0.014, use_geo_normal=False)

    create_mesh_object(f"Tile{idx+1:02d}_Crack_{style}", bm, location=(cx, cy, 0.0), mat=mat)


# ---------------------------------------------------------------------------
# TILES 4-6: ASPHALT PATCHES (3 VARIATIONS)
# ---------------------------------------------------------------------------
def build_patch_tile(idx, seed, sx=0.72, sy=0.48, tone_shift=0.0):
    """Darker newer asphalt rectangular repair patch with jagged tar-sealed border & aggregate noise."""
    mat = bpy.data.materials.new(f"Mat_Tile{idx+1:02d}_Patch")
    nt = ensure_mat_nodes(mat)
    nodes, links = nt.nodes, nt.links

    tex_coord = nodes.new("ShaderNodeTexCoord")
    # Center UV at (0,0) in [-0.5, 0.5]
    uv_shift = make_vec_math(nodes, "ADD", v1=(-0.5, -0.5, 0.0))
    links.new(tex_coord.outputs["UV"], uv_shift.inputs[0])

    # Offset object space by seed so each variation has unique noise
    seed_off = make_vec_math(nodes, "ADD", v1=(seed * 3.17, seed * 7.31, 0.0))
    links.new(uv_shift.outputs["Vector"], seed_off.inputs[0])

    # Edge warp noise (organic irregular cut edge)
    n_warp = make_noise(nodes, scale=6.5, detail=5.0, roughness=0.65)
    links.new(seed_off.outputs["Vector"], n_warp.inputs["Vector"])
    warp_centered = make_vec_math(nodes, "ADD", v1=(-0.5, -0.5, 0.0))
    links.new(n_warp.outputs["Color"], warp_centered.inputs[0])
    warp_scaled = make_vec_math(nodes, "SCALE")
    warp_scaled.inputs["Scale"].default_value = 0.085
    links.new(warp_centered.outputs["Vector"], warp_scaled.inputs[0])

    p_warped = make_vec_math(nodes, "ADD")
    links.new(uv_shift.outputs["Vector"], p_warped.inputs[0])
    links.new(warp_scaled.outputs["Vector"], p_warped.inputs[1])

    # Rounded box SDF in 2D: max(|x| - hx, |y| - hy)
    sep = nodes.new("ShaderNodeSeparateXYZ")
    links.new(p_warped.outputs["Vector"], sep.inputs["Vector"])
    abs_x = make_math(nodes, "ABSOLUTE")
    links.new(sep.outputs["X"], abs_x.inputs[0])
    abs_y = make_math(nodes, "ABSOLUTE")
    links.new(sep.outputs["Y"], abs_y.inputs[0])

    dx = make_math(nodes, "SUBTRACT", v1=sx * 0.5)
    links.new(abs_x.outputs[0], dx.inputs[0])
    dy = make_math(nodes, "SUBTRACT", v1=sy * 0.5)
    links.new(abs_y.outputs[0], dy.inputs[0])

    sdf = make_math(nodes, "MAXIMUM")
    links.new(dx.outputs[0], sdf.inputs[0])
    links.new(dy.outputs[0], sdf.inputs[1])

    # Fine ragged edge noise
    n_edge = make_noise(nodes, scale=36.0, detail=8.0, roughness=0.72)
    links.new(seed_off.outputs["Vector"], n_edge.inputs["Vector"])
    edge_j = make_map_range(nodes, 0.0, 1.0, -0.022, 0.022, "LINEAR", clamp=True)
    links.new(n_edge.outputs["Fac"], edge_j.inputs["Value"])
    sdf_j = make_math(nodes, "ADD")
    links.new(sdf.outputs[0], sdf_j.inputs[0])
    links.new(edge_j.outputs["Result"], sdf_j.inputs[1])

    # Patch mask: 1 inside (sdf < 0), soft feathered border outside
    patch_alpha = make_map_range(nodes, 0.030, -0.025, 0.0, 0.90, "SMOOTHSTEP", clamp=True)
    links.new(sdf_j.outputs[0], patch_alpha.inputs["Value"])

    # Tar sealant bead band right around perimeter (sdf in [-0.032..+0.015])
    tar_abs = make_math(nodes, "ABSOLUTE")
    tar_shift = make_math(nodes, "ADD", v1=0.008)
    links.new(sdf_j.outputs[0], tar_shift.inputs[0])
    links.new(tar_shift.outputs[0], tar_abs.inputs[0])
    tar_band = make_map_range(nodes, 0.026, 0.004, 0.0, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(tar_abs.outputs[0], tar_band.inputs["Value"])

    # Asphalt mineral aggregate noise (2 scales + Voronoi pebbles)
    n_macro = make_noise(nodes, scale=14.0, detail=6.0, roughness=0.65)
    links.new(seed_off.outputs["Vector"], n_macro.inputs["Vector"])
    n_fine = make_noise(nodes, scale=110.0, detail=10.0, roughness=0.80)
    links.new(seed_off.outputs["Vector"], n_fine.inputs["Vector"])
    vor_agg = make_voronoi(nodes, scale=85.0, feature="F1")
    links.new(seed_off.outputs["Vector"], vor_agg.inputs["Vector"])

    # Base dark fresh asphalt color modulated by realistic mineral aggregate grain
    c_dark = srgb_to_lin(0.135 + tone_shift, 0.138 + tone_shift, 0.146 + tone_shift, 1.0)
    c_mid = srgb_to_lin(0.245 + tone_shift, 0.248 + tone_shift, 0.258 + tone_shift, 1.0)
    c_tar = srgb_to_lin(0.055, 0.055, 0.062, 1.0)

    _, fac1, a1, b1, base_col = make_mix_rgba(nodes, "MIX")
    links.new(n_macro.outputs["Fac"], fac1)
    a1.default_value = c_dark
    b1.default_value = c_mid

    # Crisp salt-and-pepper crushed stone aggregate speckles
    agg_ramp = nodes.new("ShaderNodeValToRGB")
    agg_ramp.color_ramp.elements[0].position = 0.28
    agg_ramp.color_ramp.elements[0].color = (0.62, 0.62, 0.64, 1.0)
    agg_ramp.color_ramp.elements[1].position = 0.74
    agg_ramp.color_ramp.elements[1].color = (1.55, 1.55, 1.55, 1.0)
    links.new(n_fine.outputs["Fac"], agg_ramp.inputs["Fac"])

    _, fac2, a2, b2, speckled_col = make_mix_rgba(nodes, "MULTIPLY", factor=0.68)
    links.new(base_col, a2)
    links.new(agg_ramp.outputs["Color"], b2)

    # Dark tar sealant ring on perimeter
    _, fac3, a3, b3, final_col = make_mix_rgba(nodes, "MIX")
    tar_w = make_math(nodes, "MULTIPLY", v1=0.72)
    links.new(tar_band.outputs["Result"], tar_w.inputs[0])
    links.new(tar_w.outputs[0], fac3)
    links.new(speckled_col, a3)
    b3.default_value = c_tar

    # Margin safety
    margin_m = add_tile_margin_mask(nodes, links, tex_coord.outputs["UV"], margin_uv=0.04, feather=0.015)
    alpha_final = make_math(nodes, "MULTIPLY", clamp=True)
    links.new(patch_alpha.outputs["Result"], alpha_final.inputs[0])
    links.new(margin_m, alpha_final.inputs[1])

    # Height: slightly raised patch slab + tar ridge + coarse aggregate bump
    slab_h = make_map_range(nodes, 0.025, -0.02, 0.0, 0.45, "SMOOTHSTEP", clamp=True)
    links.new(sdf_j.outputs[0], slab_h.inputs["Value"])
    tar_h = make_math(nodes, "MULTIPLY", v1=0.22)
    links.new(tar_band.outputs["Result"], tar_h.inputs[0])
    agg_h = make_math(nodes, "MULTIPLY", v1=0.25)
    links.new(vor_agg.outputs["Distance"], agg_h.inputs[0])
    h_sum1 = make_math(nodes, "ADD")
    links.new(slab_h.outputs["Result"], h_sum1.inputs[0])
    links.new(tar_h.outputs[0], h_sum1.inputs[1])
    h_total = make_math(nodes, "ADD")
    links.new(h_sum1.outputs[0], h_total.inputs[0])
    links.new(agg_h.outputs[0], h_total.inputs[1])

    wire_dual_output(mat, final_col, alpha_final.outputs[0], h_total.outputs[0],
                     bump_strength=0.72, bump_distance=0.025, use_geo_normal=False)

    create_tile_plane(idx, f"Tile{idx+1:02d}_Patch", mat, z=0.0)


# ---------------------------------------------------------------------------
# TILE 7: CAST-IRON ROUND MANHOLE COVER (Ø 0.7 m + 5 cm CONCRETE COLLAR)
# ---------------------------------------------------------------------------
def build_manhole_tile(idx):
    """
    Real 3D beveled cast-iron manhole cover (0.7m diameter + 5cm concrete collar)
    with concentric rings, radial ribs, diamond anti-slip embossing, pry keyholes,
    and procedural weathered concrete + rusted cast-iron shaders.
    """
    cx, cy = tile_center(idx)

    # --- Concrete Collar Material ---
    mat_conc = bpy.data.materials.new("Mat_Tile07_ManholeConcrete")
    nt = ensure_mat_nodes(mat_conc)
    nodes, links = nt.nodes, nt.links
    tc = nodes.new("ShaderNodeTexCoord")
    n1 = make_noise(nodes, scale=22.0, detail=8.0, roughness=0.72)
    links.new(tc.outputs["Object"], n1.inputs["Vector"])
    n2 = make_noise(nodes, scale=85.0, detail=8.0, roughness=0.80)
    links.new(tc.outputs["Object"], n2.inputs["Vector"])
    vor = make_voronoi(nodes, scale=60.0, feature="F1")
    links.new(tc.outputs["Object"], vor.inputs["Vector"])

    _, f1, a1, b1, c_base = make_mix_rgba(nodes, "MIX")
    links.new(n1.outputs["Fac"], f1)
    a1.default_value = srgb_to_lin(0.37, 0.36, 0.34, 1.0)
    b1.default_value = srgb_to_lin(0.55, 0.535, 0.505, 1.0)

    _, f2, a2, b2, c_conc = make_mix_rgba(nodes, "MULTIPLY", factor=0.35)
    links.new(c_base, a2)
    g_map = make_map_range(nodes, 0.15, 0.85, 0.72, 1.24, "LINEAR", clamp=True)
    links.new(n2.outputs["Fac"], g_map.inputs["Value"])
    links.new(g_map.outputs["Result"], b2)

    h_c = make_math(nodes, "ADD")
    h1 = make_math(nodes, "MULTIPLY", v1=0.6)
    links.new(n2.outputs["Fac"], h1.inputs[0])
    h2 = make_math(nodes, "MULTIPLY", v1=0.4)
    links.new(vor.outputs["Distance"], h2.inputs[0])
    links.new(h1.outputs[0], h_c.inputs[0])
    links.new(h2.outputs[0], h_c.inputs[1])
    wire_dual_output(mat_conc, c_conc, None, h_c.outputs[0],
                     bump_strength=0.65, bump_distance=0.018, use_geo_normal=True)

    # --- Cast-Iron Material (weathered dark iron + subtle rust patina) ---
    mat_iron = bpy.data.materials.new("Mat_Tile07_ManholeIron")
    nt = ensure_mat_nodes(mat_iron)
    nodes, links = nt.nodes, nt.links
    tc = nodes.new("ShaderNodeTexCoord")
    geo = nodes.new("ShaderNodeNewGeometry")
    n_rust = make_noise(nodes, scale=14.0, detail=7.0, roughness=0.68, distortion=0.3)
    links.new(tc.outputs["Object"], n_rust.inputs["Vector"])
    n_pit = make_noise(nodes, scale=95.0, detail=9.0, roughness=0.78)
    links.new(tc.outputs["Object"], n_pit.inputs["Vector"])

    # Height-based AO & polish: higher embossed bosses are slightly brighter worn metal
    sep_p = nodes.new("ShaderNodeSeparateXYZ")
    links.new(geo.outputs["Position"], sep_p.inputs["Vector"])
    wear_h = make_map_range(nodes, 0.010, 0.036, 0.0, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(sep_p.outputs["Z"], wear_h.inputs["Value"])

    _, fi1, ai1, bi1, iron_base = make_mix_rgba(nodes, "MIX")
    links.new(wear_h.outputs["Result"], fi1)
    ai1.default_value = srgb_to_lin(0.11, 0.11, 0.115, 1.0)  # recessed dark iron/grime
    bi1.default_value = srgb_to_lin(0.28, 0.285, 0.295, 1.0)  # traffic-polished raised iron

    rust_mask = make_map_range(nodes, 0.56, 0.78, 0.0, 0.55, "SMOOTHSTEP", clamp=True)
    links.new(n_rust.outputs["Fac"], rust_mask.inputs["Value"])
    _, fi2, ai2, bi2, iron_rust = make_mix_rgba(nodes, "MIX")
    links.new(rust_mask.outputs["Result"], fi2)
    links.new(iron_base, ai2)
    bi2.default_value = srgb_to_lin(0.32, 0.185, 0.105, 1.0)  # weathered iron oxide

    _, fi3, ai3, bi3, iron_final = make_mix_rgba(nodes, "MULTIPLY", factor=0.32)
    links.new(iron_rust, ai3)
    pit_c = make_map_range(nodes, 0.2, 0.8, 0.75, 1.25, "LINEAR", clamp=True)
    links.new(n_pit.outputs["Fac"], pit_c.inputs["Value"])
    links.new(pit_c.outputs["Result"], bi3)

    wire_dual_output(mat_iron, iron_final, None, n_pit.outputs["Fac"],
                     bump_strength=0.42, bump_distance=0.010, use_geo_normal=True)

    # --- Dark Recessed Gap / Keyhole Material ---
    mat_gap = bpy.data.materials.new("Mat_Tile07_ManholeGap")
    nt = ensure_mat_nodes(mat_gap)
    nodes, links = nt.nodes, nt.links
    rgb = nodes.new("ShaderNodeRGB")
    rgb.outputs[0].default_value = srgb_to_lin(0.03, 0.03, 0.035, 1.0)
    wire_dual_output(mat_gap, rgb.outputs[0], None, None, bump_strength=0.0, use_geo_normal=True)

    # Scale: cover Ø 0.70m + 5cm concrete collar on each side = 0.80m total mapped to radius 0.435
    # Collar outer radius = 0.435, inner = 0.378 (5.2cm equivalent)
    # Cast-iron frame = 0.345..0.382
    # Lid = 0.335
    bm_conc = bmesh.new()
    add_beveled_ring(bm_conc, 0.372, 0.436, 0.000, 0.020, segs=64, bevel=0.008, wobble_amp=0.014)
    create_mesh_object("Tile07_Manhole_ConcreteCollar", bm_conc, location=(cx, cy, 0.0), mat=mat_conc)

    # Dark groove & keyhole recess backdrop disc
    bm_gap = bmesh.new()
    add_beveled_cylinder(bm_gap, 0.380, 0.000, 0.005, segs=64, bevel=0.001)
    create_mesh_object("Tile07_Manhole_Recess", bm_gap, location=(cx, cy, 0.0), mat=mat_gap)

    # Cast-iron outer seat frame + main lid + embossed Istanbul-style pattern
    bm_iron = bmesh.new()
    # Seat frame ring
    add_beveled_ring(bm_iron, 0.345, 0.380, 0.004, 0.024, segs=64, bevel=0.005)
    # Main lid base disc
    add_beveled_cylinder(bm_iron, 0.336, 0.004, 0.018, segs=64, bevel=0.004)
    # Concentric raised relief rings
    add_beveled_ring(bm_iron, 0.305, 0.326, 0.017, 0.032, segs=64, bevel=0.004)
    add_beveled_ring(bm_iron, 0.205, 0.222, 0.017, 0.032, segs=56, bevel=0.004)
    add_beveled_ring(bm_iron, 0.105, 0.122, 0.017, 0.032, segs=48, bevel=0.004)
    # Center medallion boss
    add_beveled_cylinder(bm_iron, 0.072, 0.017, 0.033, segs=40, bevel=0.005)
    add_beveled_ring(bm_iron, 0.032, 0.048, 0.032, 0.039, segs=32, bevel=0.003)

    # 8 radial structural ribs
    for k in range(8):
        ang = k * (math.tau / 8.0)
        mx = math.cos(ang) * 0.215
        my = math.sin(ang) * 0.215
        add_beveled_box(bm_iron, mx, my, 0.195, 0.018, 0.017, 0.031, bevel=0.004, rot_rad=ang)

    # Concentric anti-slip raised diamond/lug studs (outer band & middle band)
    for ring_r, count, stud_sz in ((0.264, 24, 0.026), (0.162, 16, 0.024)):
        for k in range(count):
            ang = (k + 0.5) * (math.tau / count)
            # Skip angles colliding with radial ribs
            if abs(((ang % (math.tau / 8.0)) - math.tau / 16.0)) > (math.tau / 22.0):
                continue
            sx_p = math.cos(ang) * ring_r
            sy_p = math.sin(ang) * ring_r
            add_beveled_box(bm_iron, sx_p, sy_p, stud_sz, stud_sz, 0.017, 0.035, bevel=0.005, rot_rad=ang + math.pi * 0.25)

    create_mesh_object("Tile07_Manhole_CastIron", bm_iron, location=(cx, cy, 0.0), mat=mat_iron)

    # Two dark recessed pry/keyhole slots on opposite sides (sitting slightly above lid base)
    bm_slots = bmesh.new()
    for side in (-1.0, 1.0):
        add_beveled_box(bm_slots, side * 0.264, 0.0, 0.024, 0.052, 0.018, 0.023, bevel=0.002, rot_rad=0.0)
    create_mesh_object("Tile07_Manhole_Keyholes", bm_slots, location=(cx, cy, 0.0), mat=mat_gap)


# ---------------------------------------------------------------------------
# TILE 8: SQUARE STORM DRAIN GRATE (PARALLEL IRON BARS, BLACK INTERIORS)
# ---------------------------------------------------------------------------
def build_storm_grate_tile(idx):
    """Real 3D beveled cast-iron storm drain frame + parallel bars over black recess."""
    cx, cy = tile_center(idx)

    # Cast-iron grate material
    mat_iron = bpy.data.materials.new("Mat_Tile08_GrateIron")
    nt = ensure_mat_nodes(mat_iron)
    nodes, links = nt.nodes, nt.links
    tc = nodes.new("ShaderNodeTexCoord")
    geo = nodes.new("ShaderNodeNewGeometry")
    n_rust = make_noise(nodes, scale=18.0, detail=7.0, roughness=0.70)
    links.new(tc.outputs["Object"], n_rust.inputs["Vector"])
    n_grit = make_noise(nodes, scale=90.0, detail=8.0, roughness=0.78)
    links.new(tc.outputs["Object"], n_grit.inputs["Vector"])

    sep_p = nodes.new("ShaderNodeSeparateXYZ")
    links.new(geo.outputs["Position"], sep_p.inputs["Vector"])
    top_wear = make_map_range(nodes, 0.016, 0.036, 0.0, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(sep_p.outputs["Z"], top_wear.inputs["Value"])

    _, f1, a1, b1, iron_c = make_mix_rgba(nodes, "MIX")
    links.new(top_wear.outputs["Result"], f1)
    a1.default_value = srgb_to_lin(0.10, 0.10, 0.105, 1.0)
    b1.default_value = srgb_to_lin(0.25, 0.255, 0.265, 1.0)

    rust_m = make_map_range(nodes, 0.52, 0.76, 0.0, 0.58, "SMOOTHSTEP", clamp=True)
    links.new(n_rust.outputs["Fac"], rust_m.inputs["Value"])
    _, f2, a2, b2, rust_c = make_mix_rgba(nodes, "MIX")
    links.new(rust_m.outputs["Result"], f2)
    links.new(iron_c, a2)
    b2.default_value = srgb_to_lin(0.31, 0.18, 0.10, 1.0)

    _, f3, a3, b3, final_c = make_mix_rgba(nodes, "MULTIPLY", factor=0.30)
    links.new(rust_c, a3)
    gm = make_map_range(nodes, 0.2, 0.8, 0.76, 1.24, "LINEAR", clamp=True)
    links.new(n_grit.outputs["Fac"], gm.inputs["Value"])
    links.new(gm.outputs["Result"], b3)

    wire_dual_output(mat_iron, final_c, None, n_grit.outputs["Fac"],
                     bump_strength=0.40, bump_distance=0.010, use_geo_normal=True)

    # Deep black void between bars
    mat_void = bpy.data.materials.new("Mat_Tile08_GrateVoid")
    nt = ensure_mat_nodes(mat_void)
    nodes, links = nt.nodes, nt.links
    tc = nodes.new("ShaderNodeTexCoord")
    nv = make_noise(nodes, scale=30.0, detail=4.0, roughness=0.6)
    links.new(tc.outputs["Object"], nv.inputs["Vector"])
    _, fv, av, bv, vc = make_mix_rgba(nodes, "MIX")
    links.new(nv.outputs["Fac"], fv)
    av.default_value = srgb_to_lin(0.012, 0.012, 0.016, 1.0)
    bv.default_value = srgb_to_lin(0.032, 0.032, 0.038, 1.0)
    wire_dual_output(mat_void, vc, None, None, bump_strength=0.0, use_geo_normal=True)

    # Outer size inside safe margin (0.86 x 0.86)
    outer = 0.84
    frame_w = 0.068
    inner = outer - 2.0 * frame_w

    # Dark cavity plate
    bm_void = bmesh.new()
    add_beveled_box(bm_void, 0.0, 0.0, outer - 0.02, outer - 0.02, 0.000, 0.004, bevel=0.001)
    create_mesh_object("Tile08_Grate_Void", bm_void, location=(cx, cy, 0.0), mat=mat_void)

    # Cast-iron frame + 7 parallel sturdy bars + 1 central perpendicular brace
    bm_iron = bmesh.new()
    half_o = outer * 0.5
    # 4 frame sides
    add_beveled_box(bm_iron, 0.0, half_o - frame_w * 0.5, outer, frame_w, 0.004, 0.036, bevel=0.008)
    add_beveled_box(bm_iron, 0.0, -half_o + frame_w * 0.5, outer, frame_w, 0.004, 0.036, bevel=0.008)
    add_beveled_box(bm_iron, half_o - frame_w * 0.5, 0.0, frame_w, outer, 0.004, 0.036, bevel=0.008)
    add_beveled_box(bm_iron, -half_o + frame_w * 0.5, 0.0, frame_w, outer, 0.004, 0.036, bevel=0.008)

    # 7 parallel bars running along X (gaps clearly visible as black slots)
    n_bars = 7
    bar_thick = 0.044
    span = inner - bar_thick
    for i in range(n_bars):
        t = (i / float(n_bars - 1)) - 0.5
        by = t * (span - 0.06)
        add_beveled_box(bm_iron, 0.0, by, inner + 0.02, bar_thick, 0.006, 0.035, bevel=0.007)

    # Central structural cross-rib running along Y (slightly recessed below bar tops)
    add_beveled_box(bm_iron, 0.0, 0.0, 0.048, inner + 0.02, 0.006, 0.031, bevel=0.006)
    # 4 corner bolt bosses on outer frame
    b_off = half_o - frame_w * 0.5
    for sx in (-b_off, b_off):
        for sy in (-b_off, b_off):
            add_beveled_cylinder(bm_iron, 0.018, 0.034, 0.042, segs=12, bevel=0.004, center=(sx, sy))

    create_mesh_object("Tile08_Grate_CastIron", bm_iron, location=(cx, cy, 0.0), mat=mat_iron)


# ---------------------------------------------------------------------------
# TILES 9-10: OIL / ENGINE STAINS (2 VARIATIONS)
# ---------------------------------------------------------------------------
def build_oil_stain_tile(idx, seed, elongated=False):
    """Organic multi-lobed dark engine oil stain, low alpha, subtle oily sheen & asphalt noise."""
    mat = bpy.data.materials.new(f"Mat_Tile{idx+1:02d}_OilStain")
    nt = ensure_mat_nodes(mat)
    nodes, links = nt.nodes, nt.links

    tc = nodes.new("ShaderNodeTexCoord")
    uv_c = make_vec_math(nodes, "ADD", v1=(-0.5, -0.5, 0.0))
    links.new(tc.outputs["UV"], uv_c.inputs[0])

    seed_v = make_vec_math(nodes, "ADD", v1=(seed * 4.7, seed * 2.9, 0.0))
    links.new(uv_c.outputs["Vector"], seed_v.inputs[0])

    # Warp coordinates with multi-scale noise for organic drip outline
    n_w = make_noise(nodes, scale=4.2, detail=5.0, roughness=0.65)
    links.new(seed_v.outputs["Vector"], n_w.inputs["Vector"])
    w_c = make_vec_math(nodes, "ADD", v1=(-0.5, -0.5, 0.0))
    links.new(n_w.outputs["Color"], w_c.inputs[0])
    w_s = make_vec_math(nodes, "SCALE")
    w_s.inputs["Scale"].default_value = 0.22
    links.new(w_c.outputs["Vector"], w_s.inputs[0])

    p_w = make_vec_math(nodes, "ADD")
    links.new(uv_c.outputs["Vector"], p_w.inputs[0])
    links.new(w_s.outputs["Vector"], p_w.inputs[1])

    # Optional anisotropy for variation 2 (smeared drip)
    if elongated:
        p_aniso = make_vec_math(nodes, "MULTIPLY", v1=(0.78, 1.38, 1.0))
        links.new(p_w.outputs["Vector"], p_aniso.inputs[0])
        main_p = p_aniso.outputs["Vector"]
    else:
        main_p = p_w.outputs["Vector"]

    dist_main = make_vec_math(nodes, "LENGTH")
    links.new(main_p, dist_main.inputs[0])
    blob1 = make_map_range(nodes, 0.34, 0.06, 0.0, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(dist_main.outputs["Value"], blob1.inputs["Value"])

    # Satellite drip lobe
    sat_off = (-0.18, 0.14, 0.0) if not elongated else (0.20, -0.10, 0.0)
    p_sat = make_vec_math(nodes, "ADD", v1=sat_off)
    links.new(p_w.outputs["Vector"], p_sat.inputs[0])
    dist_sat = make_vec_math(nodes, "LENGTH")
    links.new(p_sat.outputs["Vector"], dist_sat.inputs[0])
    blob2 = make_map_range(nodes, 0.16, 0.03, 0.0, 0.80, "SMOOTHSTEP", clamp=True)
    links.new(dist_sat.outputs["Value"], blob2.inputs["Value"])

    blob_all = make_math(nodes, "MAXIMUM", clamp=True)
    links.new(blob1.outputs["Result"], blob_all.inputs[0])
    links.new(blob2.outputs["Result"], blob_all.inputs[1])

    # Fine asphalt pore breakup
    n_pore = make_noise(nodes, scale=65.0, detail=7.0, roughness=0.75)
    links.new(seed_v.outputs["Vector"], n_pore.inputs["Vector"])
    pore_mod = make_map_range(nodes, 0.15, 0.85, 0.72, 1.15, "LINEAR", clamp=True)
    links.new(n_pore.outputs["Fac"], pore_mod.inputs["Value"])

    alpha_pre = make_math(nodes, "MULTIPLY", clamp=True)
    links.new(blob_all.outputs[0], alpha_pre.inputs[0])
    links.new(pore_mod.outputs["Result"], alpha_pre.inputs[1])

    # Keep oil stain realistic semi-transparent (peak ~0.62)
    alpha_cap = make_math(nodes, "MULTIPLY", v1=0.62, clamp=True)
    links.new(alpha_pre.outputs[0], alpha_cap.inputs[0])

    margin_m = add_tile_margin_mask(nodes, links, tc.outputs["UV"], margin_uv=0.05, feather=0.025)
    alpha_final = make_math(nodes, "MULTIPLY", clamp=True)
    links.new(alpha_cap.outputs[0], alpha_final.inputs[0])
    links.new(margin_m, alpha_final.inputs[1])

    # Color: brownish-charcoal outer oil halo -> deep black motor oil core + faint glossy blue-olive sheen
    n_sheen = make_noise(nodes, scale=11.0, detail=4.0, roughness=0.55)
    links.new(seed_v.outputs["Vector"], n_sheen.inputs["Vector"])

    _, f1, a1, b1, oil_base = make_mix_rgba(nodes, "MIX")
    links.new(blob_all.outputs[0], f1)
    a1.default_value = srgb_to_lin(0.11, 0.095, 0.075, 1.0)
    b1.default_value = srgb_to_lin(0.025, 0.028, 0.036, 1.0)

    _, f2, a2, b2, oil_final = make_mix_rgba(nodes, "MIX")
    sheen_f = make_math(nodes, "MULTIPLY", v1=0.18)
    links.new(n_sheen.outputs["Fac"], sheen_f.inputs[0])
    links.new(sheen_f.outputs[0], f2)
    links.new(oil_base, a2)
    b2.default_value = srgb_to_lin(0.06, 0.09, 0.11, 1.0)  # subtle petrochemical sheen

    # Subtle asphalt grain normal (oil fills micro-pores so gentle bump)
    wire_dual_output(mat, oil_final, alpha_final.outputs[0], n_pore.outputs["Fac"],
                     bump_strength=0.18, bump_distance=0.008, use_geo_normal=False)

    create_tile_plane(idx, f"Tile{idx+1:02d}_OilStain", mat, z=0.0)


# ---------------------------------------------------------------------------
# TILE 11: SHORT TIRE SKID MARK
# ---------------------------------------------------------------------------
def build_tire_skid_tile(idx):
    """Short horizontal twin/multi-rib rubber tire skid mark with feathered ends & tread noise."""
    mat = bpy.data.materials.new("Mat_Tile11_TireSkid")
    nt = ensure_mat_nodes(mat)
    nodes, links = nt.nodes, nt.links

    tc = nodes.new("ShaderNodeTexCoord")
    sep = nodes.new("ShaderNodeSeparateXYZ")
    links.new(tc.outputs["UV"], sep.inputs["Vector"])

    # Longitudinal envelope along U (soft fade at left/right ends, within 16px margin)
    u_center = make_math(nodes, "SUBTRACT", v1=0.5)
    links.new(sep.outputs["X"], u_center.inputs[0])
    u_abs = make_math(nodes, "ABSOLUTE")
    links.new(u_center.outputs[0], u_abs.inputs[0])
    u_env = make_map_range(nodes, 0.44, 0.24, 0.0, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(u_abs.outputs[0], u_env.inputs["Value"])

    # Transverse tire band envelope along V (centered at V=0.5, width ~0.46)
    v_center = make_math(nodes, "SUBTRACT", v1=0.5)
    links.new(sep.outputs["Y"], v_center.inputs[0])
    v_abs = make_math(nodes, "ABSOLUTE")
    links.new(v_center.outputs[0], v_abs.inputs[0])
    v_env = make_map_range(nodes, 0.28, 0.18, 0.0, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(v_abs.outputs[0], v_env.inputs["Value"])

    # Parallel longitudinal tread ribs using cosine wave across V
    v_freq = make_math(nodes, "MULTIPLY", v1=math.tau * 7.5)
    links.new(v_center.outputs[0], v_freq.inputs[0])
    rib_cos = make_math(nodes, "COSINE")
    links.new(v_freq.outputs[0], rib_cos.inputs[0])
    ribs = make_map_range(nodes, -0.55, 0.45, 0.20, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(rib_cos.outputs[0], ribs.inputs["Value"])

    # Stretched streaking noise + fine asphalt grain skips
    uv_stretch = make_vec_math(nodes, "MULTIPLY", v1=(0.35, 3.8, 1.0))
    links.new(tc.outputs["UV"], uv_stretch.inputs[0])
    n_streak = make_noise(nodes, scale=18.0, detail=6.0, roughness=0.70)
    links.new(uv_stretch.outputs["Vector"], n_streak.inputs["Vector"])
    n_grain = make_noise(nodes, scale=90.0, detail=8.0, roughness=0.78)
    links.new(tc.outputs["UV"], n_grain.inputs["Vector"])

    # Combine envelopes & tread
    env_uv = make_math(nodes, "MULTIPLY")
    links.new(u_env.outputs["Result"], env_uv.inputs[0])
    links.new(v_env.outputs["Result"], env_uv.inputs[1])
    tread_mask = make_math(nodes, "MULTIPLY")
    links.new(env_uv.outputs[0], tread_mask.inputs[0])
    links.new(ribs.outputs["Result"], tread_mask.inputs[1])

    streak_m = make_map_range(nodes, 0.22, 0.78, 0.38, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(n_streak.outputs["Fac"], streak_m.inputs["Value"])
    alpha_raw = make_math(nodes, "MULTIPLY")
    links.new(tread_mask.outputs[0], alpha_raw.inputs[0])
    links.new(streak_m.outputs["Result"], alpha_raw.inputs[1])

    alpha_cap = make_math(nodes, "MULTIPLY", v1=0.68, clamp=True)
    links.new(alpha_raw.outputs[0], alpha_cap.inputs[0])

    margin_m = add_tile_margin_mask(nodes, links, tc.outputs["UV"], margin_uv=0.04, feather=0.015)
    alpha_final = make_math(nodes, "MULTIPLY", clamp=True)
    links.new(alpha_cap.outputs[0], alpha_final.inputs[0])
    links.new(margin_m, alpha_final.inputs[1])

    # Rubber albedo with fine grit variation
    _, f1, a1, b1, rub_col = make_mix_rgba(nodes, "MIX")
    links.new(n_grain.outputs["Fac"], f1)
    a1.default_value = srgb_to_lin(0.035, 0.035, 0.038, 1.0)
    b1.default_value = srgb_to_lin(0.11, 0.11, 0.115, 1.0)

    h_tread = make_math(nodes, "MULTIPLY")
    links.new(ribs.outputs["Result"], h_tread.inputs[0])
    links.new(n_grain.outputs["Fac"], h_tread.inputs[1])

    wire_dual_output(mat, rub_col, alpha_final.outputs[0], h_tread.outputs[0],
                     bump_strength=0.28, bump_distance=0.010, use_geo_normal=False)

    create_tile_plane(idx, "Tile11_TireSkid", mat, z=0.0)


# ---------------------------------------------------------------------------
# TILE 12: CURB-SIDE DIRT / DUST STRIP (HORIZONTAL, OPAQUE BOTTOM -> 0 TOP)
# ---------------------------------------------------------------------------
def build_curb_dirt_tile(idx):
    """
    Long horizontal curb-side silt/dust/gravel strip:
    Dense & opaque along bottom active edge (v ~ 0.06..0.22), fading organically with
    noise wisps to alpha = 0 toward top edge (v -> 0.85), while keeping 16px transparent margin.
    """
    mat = bpy.data.materials.new("Mat_Tile12_CurbDirt")
    nt = ensure_mat_nodes(mat)
    nodes, links = nt.nodes, nt.links

    tc = nodes.new("ShaderNodeTexCoord")
    sep = nodes.new("ShaderNodeSeparateXYZ")
    links.new(tc.outputs["UV"], sep.inputs["Vector"])

    # Organic wind-swept noise along strip
    uv_stretch = make_vec_math(nodes, "MULTIPLY", v1=(1.8, 1.0, 1.0))
    links.new(tc.outputs["UV"], uv_stretch.inputs[0])
    n_wisp = make_noise(nodes, scale=7.5, detail=7.0, roughness=0.68, distortion=0.35)
    links.new(uv_stretch.outputs["Vector"], n_wisp.inputs["Vector"])
    n_grit = make_noise(nodes, scale=90.0, detail=9.0, roughness=0.80)
    links.new(tc.outputs["UV"], n_grit.inputs["Vector"])
    vor_peb = make_voronoi(nodes, scale=65.0, feature="F1")
    links.new(tc.outputs["UV"], vor_peb.inputs["Vector"])

    # V gradient: opaque at bottom, smoothly zero near top, modulated by wisp noise
    wisp_off = make_map_range(nodes, 0.0, 1.0, -0.20, 0.24, "LINEAR", clamp=True)
    links.new(n_wisp.outputs["Fac"], wisp_off.inputs["Value"])
    v_noisy = make_math(nodes, "ADD")
    links.new(sep.outputs["Y"], v_noisy.inputs[0])
    links.new(wisp_off.outputs["Result"], v_noisy.inputs[1])

    grad_v = make_map_range(nodes, 0.82, 0.14, 0.0, 0.94, "SMOOTHSTEP", clamp=True)
    links.new(v_noisy.outputs[0], grad_v.inputs["Value"])

    # Soft horizontal end fade so adjacent strips overlap cleanly
    u_c = make_math(nodes, "SUBTRACT", v1=0.5)
    links.new(sep.outputs["X"], u_c.inputs[0])
    u_abs = make_math(nodes, "ABSOLUTE")
    links.new(u_c.outputs[0], u_abs.inputs[0])
    u_env = make_map_range(nodes, 0.455, 0.36, 0.0, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(u_abs.outputs[0], u_env.inputs["Value"])

    # Bottom edge safety fade (inside the 16 px margin, v in [0.038..0.075])
    v_bot = make_map_range(nodes, 0.038, 0.075, 0.0, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(sep.outputs["Y"], v_bot.inputs["Value"])

    a_tmp = make_math(nodes, "MULTIPLY")
    links.new(grad_v.outputs["Result"], a_tmp.inputs[0])
    links.new(u_env.outputs["Result"], a_tmp.inputs[1])
    alpha_final = make_math(nodes, "MULTIPLY", clamp=True)
    links.new(a_tmp.outputs[0], alpha_final.inputs[0])
    links.new(v_bot.outputs["Result"], alpha_final.inputs[1])

    # Color: warm Istanbul dusty silt, concrete dust & fine gravel pebbles
    _, f1, a1, b1, dust_base = make_mix_rgba(nodes, "MIX")
    links.new(n_wisp.outputs["Fac"], f1)
    a1.default_value = srgb_to_lin(0.32, 0.295, 0.255, 1.0)  # darker damp curb silt
    b1.default_value = srgb_to_lin(0.50, 0.465, 0.405, 1.0)  # dry road dust

    peb_mask = make_map_range(nodes, 0.18, 0.04, 0.0, 0.55, "SMOOTHSTEP", clamp=True)
    links.new(vor_peb.outputs["Distance"], peb_mask.inputs["Value"])
    _, f2, a2, b2, dust_peb = make_mix_rgba(nodes, "MIX")
    links.new(peb_mask.outputs["Result"], f2)
    links.new(dust_base, a2)
    b2.default_value = srgb_to_lin(0.60, 0.58, 0.54, 1.0)

    _, f3, a3, b3, dust_final = make_mix_rgba(nodes, "MULTIPLY", factor=0.32)
    links.new(dust_peb, a3)
    gm = make_map_range(nodes, 0.2, 0.8, 0.72, 1.25, "LINEAR", clamp=True)
    links.new(n_grit.outputs["Fac"], gm.inputs["Value"])
    links.new(gm.outputs["Result"], b3)

    # Gritty silt + pebble bump
    h_peb = make_math(nodes, "MULTIPLY", v1=0.65)
    links.new(peb_mask.outputs["Result"], h_peb.inputs[0])
    h_g = make_math(nodes, "MULTIPLY", v1=0.35)
    links.new(n_grit.outputs["Fac"], h_g.inputs[0])
    h_tot = make_math(nodes, "ADD")
    links.new(h_peb.outputs[0], h_tot.inputs[0])
    links.new(h_g.outputs[0], h_tot.inputs[1])

    wire_dual_output(mat, dust_final, alpha_final.outputs[0], h_tot.outputs[0],
                     bump_strength=0.65, bump_distance=0.018, use_geo_normal=False)

    create_tile_plane(idx, "Tile12_CurbDirtStrip", mat, z=0.0)


# ---------------------------------------------------------------------------
# TILE 13: DRY LEAVES & STREET LITTER SCATTER
# ---------------------------------------------------------------------------
def build_dry_leaves_tile(idx, seed=1307):
    """3D curled dry plane-tree leaves, twigs & tiny grit scattered organically."""
    cx, cy = tile_center(idx)
    rng = random.Random(seed)

    mat = bpy.data.materials.new("Mat_Tile13_DryLeaves")
    nt = ensure_mat_nodes(mat)
    nodes, links = nt.nodes, nt.links

    attr = nodes.new("ShaderNodeAttribute")
    attr.attribute_name = "Col"
    tc = nodes.new("ShaderNodeTexCoord")
    n_vein = make_noise(nodes, scale=42.0, detail=7.0, roughness=0.72)
    links.new(tc.outputs["Object"], n_vein.inputs["Vector"])

    _, f1, a1, b1, leaf_col = make_mix_rgba(nodes, "MULTIPLY", factor=0.38)
    links.new(attr.outputs["Color"], a1)
    vm = make_map_range(nodes, 0.2, 0.8, 0.65, 1.32, "LINEAR", clamp=True)
    links.new(n_vein.outputs["Fac"], vm.inputs["Value"])
    links.new(vm.outputs["Result"], b1)

    wire_dual_output(mat, leaf_col, None, n_vein.outputs["Fac"],
                     bump_strength=0.45, bump_distance=0.012, use_geo_normal=True)

    bm = bmesh.new()
    col_layer = bm.loops.layers.float_color.new("Col")

    palette = [
        srgb_to_lin(0.56, 0.37, 0.14),  # golden ochre leaf
        srgb_to_lin(0.42, 0.23, 0.10),  # russet brown leaf
        srgb_to_lin(0.52, 0.44, 0.24),  # dry faded yellow-tan
        srgb_to_lin(0.34, 0.32, 0.18),  # muted dead olive
        srgb_to_lin(0.30, 0.18, 0.09),  # deep dry bark brown
    ]

    # 32 scattered curled 5-lobe dry plane-tree leaves
    leaf_outline = [
        (0.0, -1.0),
        (0.45, -0.55),
        (0.95, -0.25),
        (0.55, 0.05),
        (0.75, 0.55),
        (0.28, 0.48),
        (0.0, 1.0),
        (-0.28, 0.48),
        (-0.75, 0.55),
        (-0.55, 0.05),
        (-0.95, -0.25),
        (-0.45, -0.55),
    ]

    for i in range(34):
        # Cluster slightly toward center while covering tile organically
        rad = (rng.random() ** 0.65) * (SAFE_HALF - 0.085)
        ang_p = rng.uniform(0.0, math.tau)
        lx = math.cos(ang_p) * rad
        ly = math.sin(ang_p) * rad
        sc = rng.uniform(0.042, 0.082)
        rot = rng.uniform(0.0, math.tau)
        ca, sa = math.cos(rot), math.sin(rot)
        curl = rng.uniform(0.008, 0.020)
        z_base = 0.002 + i * 0.0005

        c = palette[i % len(palette)]
        jit = rng.uniform(0.88, 1.12)
        c_var = (min(1.0, c[0] * jit), min(1.0, c[1] * jit), min(1.0, c[2] * jit), 1.0)

        vc = bm.verts.new((lx, ly, z_base + curl * 0.35))
        rim_verts = []
        for px, py in leaf_outline:
            rx = (px * ca - py * sa) * sc
            ry = (px * sa + py * ca) * sc
            edge_lift = curl * (px * px + py * py)
            rim_verts.append(bm.verts.new((lx + rx, ly + ry, z_base + edge_lift)))

        for k in range(len(rim_verts)):
            nk = (k + 1) % len(rim_verts)
            f = bm.faces.new((vc, rim_verts[k], rim_verts[nk]))
            for lp in f.loops:
                lp[col_layer] = c_var

    # 12 tiny twigs & street grit specks
    twig_col = srgb_to_lin(0.28, 0.21, 0.14)
    for i in range(12):
        rad = (rng.random() ** 0.7) * (SAFE_HALF - 0.06)
        ang_p = rng.uniform(0.0, math.tau)
        tx = math.cos(ang_p) * rad
        ty = math.sin(ang_p) * rad
        rot = rng.uniform(0.0, math.tau)
        l_tw = rng.uniform(0.045, 0.11)
        w_tw = rng.uniform(0.006, 0.011)
        prev_count = len(bm.faces)
        add_beveled_box(bm, tx, ty, l_tw, w_tw, 0.001, 0.008, bevel=0.002, rot_rad=rot)
        for f in bm.faces[prev_count:]:
            for lp in f.loops:
                lp[col_layer] = twig_col

    create_mesh_object("Tile13_DryLeaves", bm, location=(cx, cy, 0.0), mat=mat)


# ---------------------------------------------------------------------------
# TILE 14: PUDDLE / DAMP ASPHALT DARKENING STAIN
# ---------------------------------------------------------------------------
def build_puddle_stain_tile(idx, seed=1409):
    """Irregular damp puddle darkening stain with feathered wet rim & smooth flat center normal."""
    mat = bpy.data.materials.new("Mat_Tile14_PuddleStain")
    nt = ensure_mat_nodes(mat)
    nodes, links = nt.nodes, nt.links

    tc = nodes.new("ShaderNodeTexCoord")
    uv_c = make_vec_math(nodes, "ADD", v1=(-0.5, -0.5, 0.0))
    links.new(tc.outputs["UV"], uv_c.inputs[0])

    n_w1 = make_noise(nodes, scale=3.2, detail=5.0, roughness=0.60)
    links.new(uv_c.outputs["Vector"], n_w1.inputs["Vector"])
    w_c = make_vec_math(nodes, "ADD", v1=(-0.5, -0.5, 0.0))
    links.new(n_w1.outputs["Color"], w_c.inputs[0])
    w_s = make_vec_math(nodes, "SCALE")
    w_s.inputs["Scale"].default_value = 0.24
    links.new(w_c.outputs["Vector"], w_s.inputs[0])

    p_w = make_vec_math(nodes, "ADD")
    links.new(uv_c.outputs["Vector"], p_w.inputs[0])
    links.new(w_s.outputs["Vector"], p_w.inputs[1])

    # Slightly oval organic puddle
    p_oval = make_vec_math(nodes, "MULTIPLY", v1=(0.86, 1.15, 1.0))
    links.new(p_w.outputs["Vector"], p_oval.inputs[0])
    d_main = make_vec_math(nodes, "LENGTH")
    links.new(p_oval.outputs["Vector"], d_main.inputs[0])

    core = make_map_range(nodes, 0.36, 0.14, 0.0, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(d_main.outputs["Value"], core.inputs["Value"])

    # Damp asphalt grain at rim, smooth standing film in center
    n_rim = make_noise(nodes, scale=70.0, detail=7.0, roughness=0.72)
    links.new(tc.outputs["UV"], n_rim.inputs["Vector"])

    rim_factor = make_map_range(nodes, 0.10, 0.65, 1.0, 0.10, "SMOOTHSTEP", clamp=True)
    links.new(core.outputs["Result"], rim_factor.inputs["Value"])
    h_rim = make_math(nodes, "MULTIPLY")
    links.new(n_rim.outputs["Fac"], h_rim.inputs[0])
    links.new(rim_factor.outputs["Result"], h_rim.inputs[1])

    # Alpha: realistic translucent darkening (~0.52 peak)
    alpha_cap = make_math(nodes, "MULTIPLY", v1=0.52, clamp=True)
    links.new(core.outputs["Result"], alpha_cap.inputs[0])
    margin_m = add_tile_margin_mask(nodes, links, tc.outputs["UV"], margin_uv=0.05, feather=0.025)
    alpha_final = make_math(nodes, "MULTIPLY", clamp=True)
    links.new(alpha_cap.outputs[0], alpha_final.inputs[0])
    links.new(margin_m, alpha_final.inputs[1])

    # Color: dark wet-asphalt slate with subtle sky-cool tint in center
    _, f1, a1, b1, pud_col = make_mix_rgba(nodes, "MIX")
    links.new(core.outputs["Result"], f1)
    a1.default_value = srgb_to_lin(0.10, 0.105, 0.115, 1.0)
    b1.default_value = srgb_to_lin(0.035, 0.042, 0.055, 1.0)

    wire_dual_output(mat, pud_col, alpha_final.outputs[0], h_rim.outputs[0],
                     bump_strength=0.22, bump_distance=0.008, use_geo_normal=False)

    create_tile_plane(idx, "Tile14_PuddleStain", mat, z=0.0)


# ---------------------------------------------------------------------------
# TILES 15-16: ZEBRA / LANE PAINT WEAR MASKS (WHITE PAINT FLAKES / CRUMBS)
# ---------------------------------------------------------------------------
def build_paint_wear_tile(idx, seed, streaked=False):
    """Chipped/flaked weathered white traffic-paint remnants with raised thermoplastic edge bump."""
    mat = bpy.data.materials.new(f"Mat_Tile{idx+1:02d}_PaintWear")
    nt = ensure_mat_nodes(mat)
    nodes, links = nt.nodes, nt.links

    tc = nodes.new("ShaderNodeTexCoord")
    uv_c = make_vec_math(nodes, "ADD", v1=(-0.5, -0.5, 0.0))
    links.new(tc.outputs["UV"], uv_c.inputs[0])
    seed_v = make_vec_math(nodes, "ADD", v1=(seed * 5.1, seed * 3.7, 0.0))
    links.new(uv_c.outputs["Vector"], seed_v.inputs[0])

    # Soft rectangular stripe zone
    sep = nodes.new("ShaderNodeSeparateXYZ")
    links.new(uv_c.outputs["Vector"], sep.inputs["Vector"])
    ax = make_math(nodes, "ABSOLUTE")
    links.new(sep.outputs["X"], ax.inputs[0])
    ay = make_math(nodes, "ABSOLUTE")
    links.new(sep.outputs["Y"], ay.inputs[0])
    ex = make_map_range(nodes, 0.43, 0.28, 0.0, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(ax.outputs[0], ex.inputs["Value"])
    ey = make_map_range(nodes, 0.40 if not streaked else 0.28, 0.22 if not streaked else 0.14, 0.0, 1.0, "SMOOTHSTEP", clamp=True)
    links.new(ay.outputs[0], ey.inputs["Value"])
    zone = make_math(nodes, "MULTIPLY")
    links.new(ex.outputs["Result"], zone.inputs[0])
    links.new(ey.outputs["Result"], zone.inputs[1])

    # Scuffed thermoplastic traffic-paint wear: organic worn stripe islands + chipped flakes (no uniform cobble grid!)
    p_flake = seed_v.outputs["Vector"]
    if streaked:
        p_st = make_vec_math(nodes, "MULTIPLY", v1=(0.42, 2.8, 1.0))
        links.new(seed_v.outputs["Vector"], p_st.inputs[0])
        p_flake = p_st.outputs["Vector"]

    n_wear = make_noise(nodes, scale=6.5, detail=8.0, roughness=0.72, distortion=0.45)
    links.new(p_flake, n_wear.inputs["Vector"])
    n_scuff = make_noise(nodes, scale=22.0, detail=9.0, roughness=0.78, distortion=0.25)
    links.new(p_flake, n_scuff.inputs["Vector"])
    n_crumb = make_noise(nodes, scale=68.0, detail=8.0, roughness=0.82)
    links.new(seed_v.outputs["Vector"], n_crumb.inputs["Vector"])

    # Combine macro tire-wear erosion + medium flaking scuffs
    wear_blend = make_math(nodes, "MULTIPLY")
    links.new(n_wear.outputs["Fac"], wear_blend.inputs[0])
    links.new(n_scuff.outputs["Fac"], wear_blend.inputs[1])

    wear_sum = make_math(nodes, "MULTIPLY")
    links.new(zone.outputs[0], wear_sum.inputs[0])
    links.new(wear_blend.outputs[0], wear_sum.inputs[1])

    flakes = make_map_range(nodes, 0.16, 0.29, 0.0, 0.96, "SMOOTHSTEP", clamp=True)
    links.new(wear_sum.outputs[0], flakes.inputs["Value"])

    # Add fine chipped paint crumbs around worn boundaries
    crumb_dots = make_map_range(nodes, 0.66, 0.76, 0.0, 0.85, "SMOOTHSTEP", clamp=True)
    links.new(n_crumb.outputs["Fac"], crumb_dots.inputs["Value"])
    crumb_zone = make_math(nodes, "MULTIPLY")
    links.new(crumb_dots.outputs["Result"], crumb_zone.inputs[0])
    links.new(zone.outputs[0], crumb_zone.inputs[1])

    paint_mask = make_math(nodes, "MAXIMUM", clamp=True)
    links.new(flakes.outputs["Result"], paint_mask.inputs[0])
    links.new(crumb_zone.outputs[0], paint_mask.inputs[1])

    margin_m = add_tile_margin_mask(nodes, links, tc.outputs["UV"], margin_uv=0.045, feather=0.015)
    alpha_final = make_math(nodes, "MULTIPLY", clamp=True)
    links.new(paint_mask.outputs[0], alpha_final.inputs[0])
    links.new(margin_m, alpha_final.inputs[1])

    # Weathered off-white road paint with dirt/scuff noise
    _, f1, a1, b1, paint_col = make_mix_rgba(nodes, "MIX")
    links.new(n_crumb.outputs["Fac"], f1)
    a1.default_value = srgb_to_lin(0.68, 0.665, 0.625, 1.0)  # scuffed dusty paint
    b1.default_value = srgb_to_lin(0.88, 0.875, 0.845, 1.0)  # weathered traffic white

    # Raised thermoplastic paint thickness normal
    h_paint = make_math(nodes, "ADD")
    h1 = make_math(nodes, "MULTIPLY", v1=0.75)
    links.new(paint_mask.outputs[0], h1.inputs[0])
    h2 = make_math(nodes, "MULTIPLY", v1=0.25)
    links.new(n_crumb.outputs["Fac"], h2.inputs[0])
    links.new(h1.outputs[0], h_paint.inputs[0])
    links.new(h2.outputs[0], h_paint.inputs[1])

    wire_dual_output(mat, paint_col, alpha_final.outputs[0], h_paint.outputs[0],
                     bump_strength=0.65, bump_distance=0.016, use_geo_normal=False)

    create_tile_plane(idx, f"Tile{idx+1:02d}_PaintWear", mat, z=0.0)


# ---------------------------------------------------------------------------
# SCENE SETUP, RENDERING & PREVIEW GENERATION
# ---------------------------------------------------------------------------
def setup_atlas_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    safe_set_attr(scene.cycles, "device", "CPU")
    scene.cycles.samples = SAMPLES
    safe_set_attr(scene.cycles, "use_adaptive_sampling", False)
    safe_set_attr(scene.cycles, "use_denoising", False)
    safe_set_attr(scene.cycles, "max_bounces", 2)
    safe_set_attr(scene.cycles, "transparent_max_bounces", 8)
    safe_set_attr(scene.cycles, "diffuse_bounces", 0)
    safe_set_attr(scene.cycles, "glossy_bounces", 0)
    safe_set_attr(scene.cycles, "pixel_filter_type", "GAUSSIAN")
    safe_set_attr(scene.cycles, "filter_width", 1.1)

    scene.render.resolution_x = ATLAS_RES
    scene.render.resolution_y = ATLAS_RES
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_depth = "8"
    scene.render.image_settings.compression = 15

    # World node (flat neutral normal (0.5, 0.5, 1.0) when film_transparent is False)
    world = bpy.data.worlds.new("AtlasWorld")
    scene.world = world
    if world.node_tree is None:
        world.use_nodes = True
    wnt = world.node_tree
    wnt.nodes.clear()
    bg = wnt.nodes.new("ShaderNodeBackground")
    bg.inputs["Color"].default_value = (0.5, 0.5, 1.0, 1.0)
    bg.inputs["Strength"].default_value = 1.0
    wout = wnt.nodes.new("ShaderNodeOutputWorld")
    wnt.links.new(bg.outputs["Background"], wout.inputs["Surface"])

    # Top-down orthographic camera framing exact [-2..+2] x [-2..+2]
    cam_data = bpy.data.cameras.new("AtlasOrthoCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = 4.0
    cam_data.clip_start = 0.1
    cam_data.clip_end = 20.0
    cam_obj = bpy.data.objects.new("AtlasOrthoCam", cam_data)
    cam_obj.location = (0.0, 0.0, 5.0)
    cam_obj.rotation_euler = (0.0, 0.0, 0.0)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    return scene


def build_all_16_tiles():
    # Row 0 (1..4)
    build_crack_tile(0, seed=101, style="meander")
    build_crack_tile(1, seed=202, style="alligator")
    build_crack_tile(2, seed=303, style="shear")
    build_patch_tile(3, seed=404, sx=0.76, sy=0.52, tone_shift=-0.015)

    # Row 1 (5..8)
    build_patch_tile(4, seed=505, sx=0.80, sy=0.38, tone_shift=-0.025)
    build_patch_tile(5, seed=606, sx=0.66, sy=0.62, tone_shift=0.012)
    build_manhole_tile(6)
    build_storm_grate_tile(7)

    # Row 2 (9..12)
    build_oil_stain_tile(8, seed=909, elongated=False)
    build_oil_stain_tile(9, seed=1010, elongated=True)
    build_tire_skid_tile(10)
    build_curb_dirt_tile(11)

    # Row 3 (13..16)
    build_dry_leaves_tile(12, seed=1307)
    build_puddle_stain_tile(13, seed=1409)
    build_paint_wear_tile(14, seed=1511, streaked=False)
    build_paint_wear_tile(15, seed=1613, streaked=True)


def render_albedo_and_normal(scene):
    # 1) ALBEDO (2048x2048 RGBA sRGB, transparent film)
    switch_all_materials_mode("ALBEDO")
    scene.render.film_transparent = True
    scene.render.image_settings.color_mode = "RGBA"
    safe_set_attr(scene.display_settings, "display_device", "sRGB")
    safe_set_enum(scene.view_settings, "view_transform", ["Standard", "Filmic", "AgX"])
    safe_set_enum(scene.view_settings, "look", ["None"])
    safe_set_attr(scene.view_settings, "exposure", 0.0)
    safe_set_attr(scene.view_settings, "gamma", 1.0)
    scene.render.filepath = ALBEDO_PATH
    print(f"[info] Rendering Albedo atlas -> {ALBEDO_PATH}")
    bpy.ops.render.render(write_still=True)

    # 2) NORMAL (2048x2048 RGB linear OpenGL +Y, Raw view transform so (0.5, 0.5, 1.0) == (128, 128, 255))
    switch_all_materials_mode("NORMAL")
    scene.render.film_transparent = False
    scene.render.image_settings.color_mode = "RGB"
    safe_set_attr(scene.display_settings, "display_device", "sRGB")
    vt = safe_set_enum(scene.view_settings, "view_transform", ["Raw", "Standard"])
    safe_set_enum(scene.view_settings, "look", ["None"])
    safe_set_attr(scene.view_settings, "exposure", 0.0)
    safe_set_attr(scene.view_settings, "gamma", 1.0)
    print(f"[info] Rendering Normal atlas (view_transform={vt}) -> {NORMAL_PATH}")
    scene.render.filepath = NORMAL_PATH
    bpy.ops.render.render(write_still=True)

    # Restore ALBEDO view in saved .blend
    switch_all_materials_mode("ALBEDO")
    scene.render.film_transparent = True
    safe_set_enum(scene.view_settings, "view_transform", ["Standard", "Filmic"])


def verify_atlases():
    """Verify dimensions, 16px transparent margins, and OpenGL +Y normal map statistics."""
    alb_img = bpy.data.images.load(ALBEDO_PATH, check_existing=False)
    nrm_img = bpy.data.images.load(NORMAL_PATH, check_existing=False)

    aw, ah = alb_img.size[0], alb_img.size[1]
    nw, nh = nrm_img.size[0], nrm_img.size[1]
    assert (aw, ah) == (ATLAS_RES, ATLAS_RES), f"Unexpected albedo size: {aw}x{ah}"
    assert (nw, nh) == (ATLAS_RES, ATLAS_RES), f"Unexpected normal size: {nw}x{nh}"

    alb = np.array(alb_img.pixels[:], dtype=np.float32).reshape((ah, aw, 4))
    nrm = np.array(nrm_img.pixels[:], dtype=np.float32).reshape((nh, nw, 4))

    # Blender pixels are bottom-to-top; check 16px border on every 512x512 tile
    max_border_alpha = 0.0
    print("[verify] Tile-by-tile Albedo Alpha & Normal XY variation:")
    for idx in range(16):
        col = idx % 4
        row_from_top = idx // 4
        y0 = (3 - row_from_top) * TILE_RES
        y1 = y0 + TILE_RES
        x0 = col * TILE_RES
        x1 = x0 + TILE_RES
        tile_a = alb[y0:y1, x0:x1, 3]
        tile_n = nrm[y0:y1, x0:x1, :3]

        b_top = float(tile_a[-MARGIN_PX:, :].max())
        b_bot = float(tile_a[:MARGIN_PX, :].max())
        b_lft = float(tile_a[:, :MARGIN_PX].max())
        b_rgt = float(tile_a[:, -MARGIN_PX:].max())
        b_max = max(b_top, b_bot, b_lft, b_rgt)
        max_border_alpha = max(max_border_alpha, b_max)

        cov = float((tile_a > 0.05).mean()) * 100.0
        n_std = float(tile_n[:, :, :2].std())
        print(
            f"  Tile {idx+1:2d} (r{row_from_top}c{col}): coverage={cov:5.1f}%, "
            f"alphaMax={float(tile_a.max()):.2f}, borderAlphaMax={b_max:.4f}, "
            f"normalXY_std={n_std:.4f}"
        )

    border_nrm = nrm[0:MARGIN_PX, 0:MARGIN_PX, :3].mean(axis=(0, 1))
    print(
        f"[verify] Max 16px border alpha across all 16 tiles = {max_border_alpha:.5f}; "
        f"neutral border normal RGB = ({border_nrm[0]*255:.1f}, {border_nrm[1]*255:.1f}, {border_nrm[2]*255:.1f})"
    )

    bpy.data.images.remove(alb_img)
    bpy.data.images.remove(nrm_img)


def render_preview():
    """
    Render a side-by-side 2048x1024 inspection preview:
      - Left:  All 16 decals composited over procedural weathered asphalt & lit by raking sun
               with the generated Normal map applied (verifies alpha + albedo + normal relief!)
      - Right: Raw OpenGL +Y Normal atlas with subtle 4x4 grid dividers
    """
    prev_scene = bpy.data.scenes.new("PreviewScene")
    bpy.context.window.scene = prev_scene
    prev_scene.render.engine = "CYCLES"
    safe_set_attr(prev_scene.cycles, "device", "CPU")
    prev_scene.cycles.samples = 24
    safe_set_attr(prev_scene.cycles, "use_denoising", True)
    safe_set_attr(prev_scene.cycles, "max_bounces", 2)

    prev_scene.render.resolution_x = 2048
    prev_scene.render.resolution_y = 1024
    prev_scene.render.resolution_percentage = 100
    prev_scene.render.film_transparent = False
    prev_scene.render.image_settings.file_format = "PNG"
    prev_scene.render.image_settings.color_mode = "RGB"
    safe_set_attr(prev_scene.display_settings, "display_device", "sRGB")
    safe_set_enum(prev_scene.view_settings, "view_transform", ["Standard", "AgX"])

    # Soft sky fill world
    world = bpy.data.worlds.new("PreviewWorld")
    prev_scene.world = world
    if world.node_tree is None:
        world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.38, 0.42, 0.48, 1.0)
        bg.inputs["Strength"].default_value = 0.65

    # Raking sun light so normal relief pops clearly
    sun_data = bpy.data.lights.new("PreviewSun", type="SUN")
    sun_data.energy = 3.2
    sun_data.angle = math.radians(2.0)
    sun_obj = bpy.data.objects.new("PreviewSun", sun_data)
    sun_obj.rotation_euler = (math.radians(52.0), math.radians(15.0), math.radians(-38.0))
    prev_scene.collection.objects.link(sun_obj)

    # Ortho camera covering [-2..+2] x [-1..+1] (2:1 aspect)
    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = 4.0
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    cam_obj.location = (0.0, 0.0, 4.0)
    prev_scene.collection.objects.link(cam_obj)
    prev_scene.camera = cam_obj

    img_alb = bpy.data.images.load(ALBEDO_PATH, check_existing=False)
    img_nrm = bpy.data.images.load(NORMAL_PATH, check_existing=False)
    try:
        img_nrm.colorspace_settings.name = "Non-Color"
    except Exception:
        pass

    # Left panel: lit asphalt + decal atlas (BaseColor & NormalMap)
    mat_left = bpy.data.materials.new("Preview_LitAsphaltDecals")
    nt = ensure_mat_nodes(mat_left)
    nodes, links = nt.nodes, nt.links

    tc = nodes.new("ShaderNodeTexCoord")
    t_alb = nodes.new("ShaderNodeTexImage")
    t_alb.image = img_alb
    links.new(tc.outputs["UV"], t_alb.inputs["Vector"])

    t_nrm = nodes.new("ShaderNodeTexImage")
    t_nrm.image = img_nrm
    links.new(tc.outputs["UV"], t_nrm.inputs["Vector"])

    # Asphalt backdrop underneath decals (realistic sunlit weathered Istanbul grey asphalt)
    n_asph = make_noise(nodes, scale=75.0, detail=8.0, roughness=0.75)
    links.new(tc.outputs["UV"], n_asph.inputs["Vector"])
    _, fa, aa, ba, asph_col = make_mix_rgba(nodes, "MIX")
    links.new(n_asph.outputs["Fac"], fa)
    aa.default_value = srgb_to_lin(0.32, 0.328, 0.342, 1.0)
    ba.default_value = srgb_to_lin(0.41, 0.418, 0.432, 1.0)

    # Blend decal albedo over asphalt using decal alpha
    _, fb, ab, bb, blended_col = make_mix_rgba(nodes, "MIX")
    links.new(t_alb.outputs["Alpha"], fb)
    links.new(asph_col, ab)
    links.new(t_alb.outputs["Color"], bb)

    # Normal map node
    nrm_map = nodes.new("ShaderNodeNormalMap")
    nrm_map.inputs["Strength"].default_value = 1.35
    links.new(t_nrm.outputs["Color"], nrm_map.inputs["Color"])

    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    links.new(blended_col, bsdf.inputs["Base Color"])
    if "Roughness" in bsdf.inputs:
        bsdf.inputs["Roughness"].default_value = 0.62
    if "Normal" in bsdf.inputs:
        links.new(nrm_map.outputs["Normal"], bsdf.inputs["Normal"])

    out_l = nodes.new("ShaderNodeOutputMaterial")
    links.new(bsdf.outputs["BSDF"], out_l.inputs["Surface"])

    # Right panel: Normal atlas raw visual preview
    mat_right = bpy.data.materials.new("Preview_NormalDisplay")
    nt_r = ensure_mat_nodes(mat_right)
    nodes_r, links_r = nt_r.nodes, nt_r.links
    tc_r = nodes_r.new("ShaderNodeTexCoord")
    img_nrm_disp = bpy.data.images.load(NORMAL_PATH, check_existing=False)
    t_nr = nodes_r.new("ShaderNodeTexImage")
    t_nr.image = img_nrm_disp
    links_r.new(tc_r.outputs["UV"], t_nr.inputs["Vector"])
    em_r = nodes_r.new("ShaderNodeEmission")
    em_r.inputs["Strength"].default_value = 1.0
    links_r.new(t_nr.outputs["Color"], em_r.inputs["Color"])
    out_r = nodes_r.new("ShaderNodeOutputMaterial")
    links_r.new(em_r.outputs["Emission"], out_r.inputs["Surface"])

    def add_panel(name, cx, mat):
        bm = bmesh.new()
        v0 = bm.verts.new((-0.98, -0.98, 0.0))
        v1 = bm.verts.new((0.98, -0.98, 0.0))
        v2 = bm.verts.new((0.98, 0.98, 0.0))
        v3 = bm.verts.new((-0.98, 0.98, 0.0))
        f = bm.faces.new((v0, v1, v2, v3))
        uvl = bm.loops.layers.uv.new("UVMap")
        for lp, uv in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
            lp[uvl].uv = uv
        return create_mesh_object(name, bm, location=(cx, 0.0, 0.0), mat=mat, collection=prev_scene.collection)

    add_panel("PreviewLeft_LitDecals", -1.0, mat_left)
    add_panel("PreviewRight_NormalMap", 1.0, mat_right)

    # Subtle 4x4 grid divider lines on both panels
    mat_grid = bpy.data.materials.new("Preview_GridLines")
    nt_g = ensure_mat_nodes(mat_grid)
    em_g = nt_g.nodes.new("ShaderNodeEmission")
    em_g.inputs["Color"].default_value = srgb_to_lin(0.75, 0.78, 0.82, 1.0)
    em_g.inputs["Strength"].default_value = 0.65
    out_g = nt_g.nodes.new("ShaderNodeOutputMaterial")
    nt_g.links.new(em_g.outputs["Emission"], out_g.inputs["Surface"])

    bm_g = bmesh.new()
    for panel_cx in (-1.0, 1.0):
        for k in (1, 2, 3):
            pos = -0.98 + (k / 4.0) * 1.96
            add_beveled_box(bm_g, panel_cx + pos, 0.0, 0.005, 1.96, 0.004, 0.006, bevel=0.0005)
            add_beveled_box(bm_g, panel_cx, pos, 1.96, 0.005, 0.004, 0.006, bevel=0.0005)
    create_mesh_object("Preview_GridLines", bm_g, location=(0.0, 0.0, 0.0), mat=mat_grid, collection=prev_scene.collection)

    prev_scene.render.filepath = PREVIEW_PATH
    print(f"[info] Rendering Preview -> {PREVIEW_PATH}")
    bpy.ops.render.render(write_still=True)

    # Clean up preview scene before saving .blend
    bpy.data.scenes.remove(prev_scene)
    for img in (img_alb, img_nrm, img_nrm_disp):
        try:
            bpy.data.images.remove(img)
        except Exception:
            pass


def main():
    scene = setup_atlas_scene()
    build_all_16_tiles()
    render_albedo_and_normal(scene)
    verify_atlases()

    # Save clean procedural source .blend (without preview temporary scene)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"[info] Saved procedural source blend -> {BLEND_PATH}")

    # Render inspection preview
    render_preview()
    print("[done] Street decal atlas generation complete!")


if __name__ == "__main__":
    main()
